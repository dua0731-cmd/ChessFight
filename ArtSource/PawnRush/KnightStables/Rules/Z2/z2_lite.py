"""R1072 (12-13, the user: "경량화 작업 시작하고 전 후 사진 비교해서 모델 외관이 변하지 않을 정도만 경량화"): zone 2's
models made lighter only as far as their look does not change.

Per FBX: the original is imported and drawn from fixed views (four round it, three close to its surface), textured,
back faces culled as URP draws them. Then, on copies: coplanar faces merged (limit dissolve, kept apart at UV and
material borders), triangulated, and collapsed to a ratio. Every ratio is drawn from the same views and compared with
the original (both images blurred a little, the share of pixels that differ by more than THRESH); the smallest ratio
whose every view stays under MAX_SHARE is kept and written over the FBX with the export settings of the zone's
scripts. Nothing changes when no ratio passes. A before | after sheet per asset goes to <sheets>.

blender -b --factory-startup --python z2_lite.py -- <asset folder> <sheets folder> [--ratios 0.2,0.3,...] [--write 0|1]
The originals are kept outside git (3d_out/ks_lite_backup/Z2/) before this runs.
"""
import bpy
import bmesh
import json
import math
import os
import random
import sys
import numpy as np
from mathutils import Vector

args = sys.argv[sys.argv.index('--') + 1:]
FOLDER, SHEETS = os.path.abspath(args[0]), os.path.abspath(args[1])


def opt(name, default):
    return args[args.index(name) + 1] if name in args else default


RATIOS = [float(r) for r in opt('--ratios', '0.3,0.5,0.7,0.8,0.9,0.95,1.0').split(',')]
ANGLES = [float(a) for a in opt('--angles', '0.5,1,2,4').split(',')]   # limit dissolve: faces this close to flat merge
WRITE = opt('--write', '1') == '1'
THRESH, MAX_SHARE = 0.07, float(opt("--max", "0.004"))       # a pixel "differs" over 7 % (after a 1.5 px blur); at most 0.4 % of a view may
RES = 640
ASSET = os.path.basename(os.path.normpath(FOLDER))
FBX = os.path.join(FOLDER, ASSET + '.fbx')
os.makedirs(SHEETS, exist_ok=True)


def tris(objs):
    return sum(len(p.vertices) - 2 for o in objs for p in o.data.polygons)


def textures(objs):
    """Each material its picture (as the dressing finds it: the picture named as the material, or the Tripo kit's
    _BaseColor), so UV damage shows in the drawings."""
    pngs = {f[:-4]: os.path.join(FOLDER, f) for f in os.listdir(FOLDER) if f.lower().endswith('.png')}
    for o in objs:
        for m in o.data.materials:
            if m is None or m.get('lite_tex'):
                continue
            key = m.name
            path = pngs.get(key)
            if path is None:
                base = [p for k, p in pngs.items() if k.endswith('_BaseColor')]
                path = base[0] if base else None
            if path is None:
                continue
            m.use_nodes = True
            nt = m.node_tree
            img = nt.nodes.new('ShaderNodeTexImage')
            img.image = bpy.data.images.load(path, check_existing=True)
            bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
            if bsdf:
                nt.links.new(img.outputs['Color'], bsdf.inputs['Base Color'])
            nt.nodes.active = img
            m['lite_tex'] = 1


def views(objs):
    pts = [o.matrix_world @ v.co for o in objs for v in o.data.vertices]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    c, diag = (lo + hi) / 2, (hi - lo).length
    out = []
    for az in (35, 125, 215, 305):
        a = math.radians(az)
        d = Vector((math.cos(a), math.sin(a), 0.55)).normalized()
        out.append((c + d * diag * 0.95, c, 40))
    rnd = random.Random(7)
    faces = [(o, p) for o in objs for p in o.data.polygons if p.area > 1e-4]
    close = min(3.0, diag * 0.6)
    for _ in range(3):
        o, p = faces[rnd.randrange(len(faces))]
        fc = o.matrix_world @ p.center
        n = (o.matrix_world.to_3x3() @ p.normal).normalized()
        d = (n + Vector((0, 0, 0.6))).normalized()
        out.append((fc + d * close, fc, 35))
    return out


def setup():
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sh = sc.display.shading
    sh.light = 'STUDIO'
    sh.color_type = 'TEXTURE'
    sh.show_backface_culling = True
    sh.show_specular_highlight = True
    sc.render.resolution_x = sc.render.resolution_y = RES
    sc.render.film_transparent = False
    sc.view_settings.view_transform = 'Standard'
    cam = bpy.data.cameras.new('lite_cam')
    cam.clip_start, cam.clip_end = 0.02, 1000
    co = bpy.data.objects.new('lite_cam', cam)
    sc.collection.objects.link(co)
    sc.camera = co
    return co


def shoot(cam, vs, tag):
    shots = []
    for i, (loc, tgt, lens) in enumerate(vs):
        cam.location = loc
        cam.rotation_euler = (tgt - loc).to_track_quat('-Z', 'Y').to_euler()
        cam.data.lens = lens
        path = os.path.join(bpy.app.tempdir, '%s_%s_%d.png' % (ASSET, tag, i))
        bpy.context.scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        im = bpy.data.images.load(path)
        a = np.empty(RES * RES * 4, np.float32)
        im.pixels.foreach_get(a)
        bpy.data.images.remove(im)
        shots.append(a.reshape(RES, RES, 4)[..., :3].copy())
    return shots


def blur(a):
    k = np.array([1, 4, 6, 4, 1], np.float32) / 16
    for ax in (0, 1):
        a = sum(np.roll(a, s - 2, axis=ax) * k[s] for s in range(5))
    return a


def score(ref, shot):
    d = np.abs(blur(ref) - blur(shot)).max(axis=2)
    return float((d > THRESH).mean())


def lighten(objs, ratio, src, angle=0.5):
    """src: the originals, one per copy - a smooth (Tripo) mesh takes its shading back from its original (custom
    normals carried over, nearest face interpolated), so the fewer triangles do not show as blotches."""
    for o, so in zip(objs, src):
        me = o.data
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(angle), use_dissolve_boundaries=False,
                                 verts=bm.verts[:], edges=bm.edges[:], delimit={'MATERIAL', 'UV', 'SEAM'})
        bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method='BEAUTY', ngon_method='BEAUTY')
        bm.to_mesh(me)
        bm.free()
        if ratio < 0.999:
            mod = o.modifiers.new('lite', 'DECIMATE')
            mod.decimate_type = 'COLLAPSE'
            mod.ratio = ratio
            mod.use_collapse_triangulate = True
            bpy.context.view_layer.objects.active = o
            with bpy.context.temp_override(object=o, active_object=o):
                bpy.ops.object.modifier_apply(modifier=mod.name)
        if '--transfer' in args and any(p.use_smooth for p in so.data.polygons):
            mod = o.modifiers.new('normals', 'DATA_TRANSFER')
            mod.object = so
            mod.use_loop_data = True
            mod.data_types_loops = {'CUSTOM_NORMAL'}
            mod.loop_mapping = 'POLYINTERP_NEAREST'
            with bpy.context.temp_override(object=o, active_object=o):
                bpy.ops.object.modifier_apply(modifier=mod.name)
        elif o.data.has_custom_normals:
            with bpy.context.temp_override(object=o, active_object=o):
                bpy.ops.mesh.customdata_custom_splitnormals_clear()


def copies(objs):
    out = []
    for o in objs:
        c = o.copy()
        c.data = o.data.copy()
        bpy.context.scene.collection.objects.link(c)
        out.append(c)
    return out


def hide(objs, h):
    for o in objs:
        o.hide_render = h


def sheet(ref, best, path):
    rows = []
    for r, b in zip(ref, best):
        rows.append(np.concatenate([r, np.ones((RES, 8, 3), np.float32), b], axis=1))
    both = np.concatenate([rows[0], rows[4]], axis=0) if len(rows) > 4 else rows[0]
    both = both[::-1] if False else both
    h, w, _ = both.shape
    im = bpy.data.images.new('sheet', w, h, alpha=False)
    rgba = np.concatenate([both, np.ones((h, w, 1), np.float32)], axis=2)
    im.pixels.foreach_set(rgba.reshape(-1))
    im.filepath_raw = path
    im.file_format = 'PNG'
    im.save()


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=FBX)
    objs = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    textures(objs)
    cam = setup()
    vs = views(objs)
    before = tris(objs)
    ref = shoot(cam, vs, 'ref')
    hide(objs, True)
    tried, best = [], None
    for ang, r in sorted(((a, r) for a in ANGLES for r in RATIOS), key=lambda c: (c[1], -c[0])):
        if best is not None and r * 0.999 > best[0][1]:
            break                                   # a lighter passing one is already found at a smaller ratio
        cs = copies(objs)
        hide(cs, False)
        lighten(cs, r, objs, ang)
        shots = shoot(cam, vs, 'a%d_r%03d' % (int(ang * 10), int(r * 100)))
        sc = [score(a, b) for a, b in zip(ref, shots)]
        t = tris(cs)
        tried.append({'angle': ang, 'ratio': r, 'tris': t, 'worst': round(max(sc), 5)})
        print('LITE %s angle %.1f ratio %.2f tris %d worst %.4f views %s' % (ASSET, ang, r, t, max(sc), ' '.join('%.4f' % x for x in sc)))
        if '--dump' in args:
            sheet([ref[sc.index(max(sc))]], [shots[sc.index(max(sc))]], os.path.join(SHEETS, '%s_worst_r%03d.png' % (ASSET, int(r * 100))))
        for c in cs:
            bpy.data.objects.remove(c, do_unlink=True)
        if max(sc) <= MAX_SHARE and (best is None or t < best[1]):
            best = ((ang, r), t, shots)
    result = {'asset': ASSET, 'before': before, 'tried': tried}
    if best is None:
        result.update(after=before, ratio=None)
        print('LITE %s no ratio passes - unchanged' % ASSET)
    else:
        (ang, r), t, shots = best
        sheet(ref, shots, os.path.join(SHEETS, ASSET + '_before_after.png'))
        result.update(after=t, ratio=r, angle=ang)
        if WRITE and t < before:
            cs = copies(objs)
            lighten(cs, r, objs, ang)
            names = [(o.name, o.data.name) for o in objs]
            for o in objs:
                bpy.data.objects.remove(o, do_unlink=True)
            for c, (on, mn) in zip(cs, names):
                c.name, c.data.name = on, mn
            bpy.ops.object.select_all(action='DESELECT')
            for c in cs:
                c.select_set(True)
            bpy.context.view_layer.objects.active = cs[0]
            bpy.ops.export_scene.fbx(filepath=FBX, use_selection=True, object_types={'MESH'},
                                     apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                                     axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', use_tspace=True,
                                     add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False)
            result['written'] = True
    with open(os.path.join(SHEETS, ASSET + '.json'), 'w', encoding='utf-8') as f:
        json.dump(result, f, indent=1)
    print('LITE_RESULT ' + json.dumps(result))


main()

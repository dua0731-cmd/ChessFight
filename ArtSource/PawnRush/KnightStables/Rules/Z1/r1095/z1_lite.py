"""R1072 Z1 lightening (12-13, the user: "경량화 작업 시작하고 전 후 사진 비교해서 모델 외관이 변하지 않을 정도만 경량화
진행"). Zone 1's heavy models, fewer triangles where it does not show:

  - always from the original (3d_out/ks_lite_backup/Z1/<asset>/<asset>.fbx, kept outside git before the first run), so a
    second run with another ratio starts again from it;
  - only the big connected pieces are decimated (collapse, triangulated, at RATIO[asset]): a bale's lumpy body, a Tripo
    model's shell. Small pieces stay exactly as they were - the loose straws, the straw cards and the twine ribbons on the
    bales (a decimate would crush a three-sided straw into nothing);
  - the same object name, mesh name, material slots, smoothing and FBX settings as r1095_common.export (ks_unity_export's),
    so Unity takes it in place of the old one (same .meta, same GUID); the written file is read back and its box compared;
  - a textured before | after close-up of each (Cycles), to Docs/.../Z1_gate_stalls_loft/r1095/lite/<asset>.png.

    blender -b --factory-startup --python z1_lite.py -- [<asset>[=<ratio>] ...]      (no asset: every one in RATIO)

Re-exporting a model with its r1095 b-script undoes this for it (run this again after).
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', '..', '..'))
MODELS = os.path.join(REPO, 'Assets', 'Resources', 'KnightStables', 'Models', 'Z1')
BACKUP = os.path.join(REPO, '3d_out', 'ks_lite_backup', 'Z1')
SHOTS = os.path.join(REPO, 'Docs', 'PawnRush', 'ConceptArt', 'KnightStablesAssets', 'Z1_gate_stalls_loft', 'r1095', 'lite')

# asset -> the share of its big pieces' triangles kept
RATIO = {
    'Z1_A01_hay_bale': .65,
    'Z1_A03_stall_half_door': .5,
    'Z1_A04_calm_horse': .5,
    'Z1_A05_stretching_neck': .5,
    'Z1_A12_loft_hay_door': .5,
    'Z1_A15_aisle_gateway': .5,
    'Z1_B06_loft_hay': .65,
}
BIG = 120          # faces in a connected piece for it to be decimated


def tris(me):
    return sum(len(p.vertices) - 2 for p in me.polygons)


def load(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    return [o for o in bpy.data.objects if o.type == 'MESH']


def box(objs):
    pts = [o.matrix_world @ v.co for o in objs for v in o.data.vertices]
    return [min(p[i] for p in pts) for i in range(3)], [max(p[i] for p in pts) for i in range(3)]


def big_faces(me):
    """Faces of the connected pieces of at least BIG faces."""
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.faces.ensure_lookup_table()
    seen = [False] * len(bm.faces)
    out = []
    for f in bm.faces:
        if seen[f.index]:
            continue
        piece, stack = [], [f]
        seen[f.index] = True
        while stack:
            g = stack.pop()
            piece.append(g.index)
            for e in g.edges:
                for h in e.link_faces:
                    if not seen[h.index]:
                        seen[h.index] = True
                        stack.append(h)
        if len(piece) >= BIG:
            out.extend(piece)
    bm.free()
    return out


def select_faces(me, faces):
    """Select exactly `faces` (and their vertices and edges) for edit mode: an imported mesh comes in all selected,
    and edit mode reads the vertices' selection."""
    for v in me.vertices:
        v.select = False
    for e in me.edges:
        e.select = False
    for p in me.polygons:
        p.select = p.index in faces
        if p.select:
            for i in p.vertices:
                me.vertices[i].select = True
    for e in me.edges:
        e.select = me.vertices[e.vertices[0]].select and me.vertices[e.vertices[1]].select


def lighten(o, ratio):
    """Decimate the big pieces of `o` in place; returns (before, after) triangles."""
    before = tris(o.data)
    name, mesh_name = o.name, o.data.name
    big = set(big_faces(o.data))
    if not big:
        return before, before
    custom = o.data.has_custom_normals
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    select_faces(o.data, big)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.separate(type='SELECTED')
    bpy.ops.object.mode_set(mode='OBJECT')
    parts = [x for x in bpy.context.selected_objects if x != o]
    whole = len(o.data.polygons) == 0
    for p in parts:
        mod = p.modifiers.new('lite', 'DECIMATE')
        mod.decimate_type = 'COLLAPSE'
        mod.ratio = ratio
        mod.use_collapse_triangulate = True
        bpy.context.view_layer.objects.active = p
        bpy.ops.object.modifier_apply(modifier=mod.name)
    keep = parts[0] if whole else o
    bpy.ops.object.select_all(action='DESELECT')
    for x in parts + ([] if whole else [o]):
        x.select_set(True)
    bpy.context.view_layer.objects.active = keep
    if len(parts) + (0 if whole else 1) > 1:
        bpy.ops.object.join()
    if whole:
        bpy.data.objects.remove(o)
    keep.name, keep.data.name = name, mesh_name
    if custom and keep.data.has_custom_normals:
        # Tripo shells: their own normals do not survive a decimate; smooth like the shell was
        bpy.context.view_layer.objects.active = keep
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
        for p in keep.data.polygons:
            p.use_smooth = True
    return before, tris(keep.data)


def export(objs, path):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'},
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                             axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', use_tspace=True,
                             add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False)


# ------------------------------------------------------------------ the comparison pictures

def texture(folder, mat_name):
    n = mat_name.split('.')[0]
    if n.startswith('MAT_'):
        n = n[4:]
    for f in (n + '_BaseColor.png', n + '.png'):
        if os.path.exists(os.path.join(folder, f)):
            return os.path.join(folder, f)
    return None


def paint(objs, folder):
    for o in objs:
        for slot in o.material_slots:
            m = slot.material
            if m is None:
                continue
            path = texture(folder, m.name)
            m.use_nodes = True
            nt = m.node_tree
            bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
            for l in list(bsdf.inputs['Base Color'].links):
                nt.links.remove(l)
            if path:
                tex = nt.nodes.new('ShaderNodeTexImage')
                tex.image = bpy.data.images.load(path, check_existing=True)
                nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
            bsdf.inputs['Roughness'].default_value = .7
            bsdf.inputs['Metallic'].default_value = 0.0


def shot(objs, folder, out, view):
    paint(objs, folder)
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.samples = 24
    sc.cycles.use_denoising = True
    sc.render.resolution_x = sc.render.resolution_y = 640
    w = bpy.data.worlds.new('w') if not sc.world else sc.world
    sc.world = w
    w.use_nodes = True
    w.node_tree.nodes['Background'].inputs['Color'].default_value = (.62, .7, .8, 1)
    w.node_tree.nodes['Background'].inputs['Strength'].default_value = .8
    sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN'))
    sun.data.energy = 3.5
    sun.rotation_euler = (math.radians(50), 0, math.radians(35))
    sc.collection.objects.link(sun)
    lo, hi = box(objs)
    c = Vector([(lo[i] + hi[i]) * .5 for i in range(3)])
    size = max(hi[i] - lo[i] for i in range(3))
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.data.lens = 50
    if len(view) == 2:                                 # (camera, target) in Blender metres: a stretch of a long model
        cam.location, c = Vector(view[0]), Vector(view[1])
    else:
        d = Vector(view).normalized()
        cam.location = c + d * size * 1.6
    cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Z').to_euler()
    sc.render.filepath = out
    bpy.ops.render.render(write_still=True)


def pair(a, b, out):
    import numpy as np
    ims = []
    for p in (a, b):
        im = bpy.data.images.load(p)
        w, h = im.size
        ims.append(np.array(im.pixels[:], np.float32).reshape(h, w, 4))
        bpy.data.images.remove(im)
    gap = np.ones((ims[0].shape[0], 10, 4), np.float32)
    c = np.concatenate([ims[0], gap, ims[1]], 1)
    img = bpy.data.images.new('pair', c.shape[1], c.shape[0], alpha=False)
    img.pixels.foreach_set(c.ravel())
    img.filepath_raw = out
    img.file_format = 'PNG'
    img.save()
    os.remove(a)
    os.remove(b)


VIEWS = {'Z1_B06_loft_hay': ((-26.0, 27.5, 9.3), (-30.0, 30.0, 9.1))}   # a stretch of the loft hay's face, from the walkway


def main():
    args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    jobs = {}
    for a in args or RATIO:
        n, _, r = a.partition('=')
        jobs[n] = float(r) if r else RATIO[n]
    os.makedirs(SHOTS, exist_ok=True)
    report = []
    for asset, ratio in jobs.items():
        src = os.path.join(BACKUP, asset, asset + '.fbx')
        dst = os.path.join(MODELS, asset, asset + '.fbx')
        folder = os.path.join(MODELS, asset)
        objs = load(src)
        lo0, hi0 = box(objs)
        b = a = 0
        for o in list(objs):
            x, y = lighten(o, ratio)
            b, a = b + x, a + y
        objs = [o for o in bpy.data.objects if o.type == 'MESH']
        export(objs, dst)
        back = load(dst)
        lo1, hi1 = box(back)
        drift = max(max(abs(lo0[i] - lo1[i]), abs(hi0[i] - hi1[i])) for i in range(3))
        line = '%s: %d -> %d triangles (%.0f %%), ratio %.2f on pieces of %d+ faces, box drift %.4f m' % (
            asset, b, a, 100.0 * a / max(b, 1), ratio, BIG, drift)
        print('LITE', line, flush=True)
        report.append(line)
        view = VIEWS.get(asset, (.8, -1.0, .55))
        tmp0, tmp1 = os.path.join(SHOTS, '_0.png'), os.path.join(SHOTS, '_1.png')
        shot(load(src), folder, tmp0, view)
        shot(load(dst), folder, tmp1, view)
        pair(tmp0, tmp1, os.path.join(SHOTS, asset + '.png'))
    path = os.path.join(HERE, 'z1_lite_report.txt')
    lines = {}
    if os.path.exists(path):
        for l in open(path, encoding='utf-8').read().splitlines():
            if ':' in l:
                lines[l.split(':')[0]] = l
    for l in report:
        lines[l.split(':')[0]] = l
    with open(path, 'w', encoding='utf-8', newline='\n') as f:
        f.write('\n'.join(lines[k] for k in sorted(lines)) + '\n')


main()

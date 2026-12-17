"""Knight stables zone 3, R1072 (12-13): lighten zone 3's models only as far as their look does not change.

    blender -b --factory-startup --python z3_r1072_lite.py -- [--only A02,A03] [--render 1] [--write 1]

The user: "경량화 작업 시작하고 전 후 사진 비교해서 모델 외관이 변하지 않을 정도만 경량화 진행 LOD 진행해줘". Always from the
originals kept outside git (3d_out/ks_lite_backup/Z3/<asset>/<asset>.fbx, copied there before the first run), so a re-run
never lightens twice. Per asset (PLAN):
  - "kit" (Tripo / trellis meshes, smooth, ~8,000 triangles): weld the vertices the FBX split at every UV seam (the UVs
    stay per corner; unwelded, the collapse opens cracks along the seams), then collapse-decimate to the ratio, then smooth
    smooth shading all over (as the kit's normals were). The ratio is the largest cut whose before | after
    pictures show no difference (see the NOTES table).
  - "boxes" (zone 3's own Blender rule models, flat shaded): coplanar triangles merged (planar dissolve 0.5 degree,
    delimited by UV, material and sharp edges) - nothing moves. 12-13: none of them got any lighter (already one quad
    a face), so none is rewritten.
  Ratios (12-13): the largest cut whose before | after pictures look the same and differ in under ~0.5 % of the pixels;
    at 0.5 the gate's rings turned octagonal and the arch's and tower's stones got light streaks (0.7 there), the stand's
    buckles went blocky (0.65); at 0.25 the lantern's rivets turned faceted.
The straw (A07, A19) is lightened in z3_r1072_straw.py (fewer strands), the flags and the horse masters are left as they
are. Exported as z3_r1095_models / ks_unity_export did (bake_space_transform, -Z forward, Y up, face smoothing), and each
result is re-imported and its bounds compared with the original's (the placement in ks_dressing.json stays right).
Prints per asset: triangles before -> after, the largest and the 95 % distance of the new surface from the old (mm), and
writes preview/lite/<asset>.jpg (two views close up: before | after) with --render 1.
"""
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', '..'))
SRC = os.path.join(ROOT, '3d_out', 'ks_lite_backup', 'Z3')
OUT = os.path.join(ROOT, 'Assets', 'Resources', 'KnightStables', 'Models', 'Z3')
PREVIEW = os.path.join(HERE, 'preview', 'lite')
SHARP = 50.0

# Z3_A01_saddled_horse (the bucking horse) is left out: three pieces in a chain (body -> neck_head -> ears, pivots the
# bucking code turns, ears it paints red); Blender reads that FBX's ears 2.5 m off and a re-export changes where they
# are (12-13: lightened at 0.6 it looked the same in Blender, but its bounds moved 2.5 m on reading back). The original
# stays; no LOD1 for it either (asked zone 1 to SKIP it in ks_lod.py).
PLAN = {
    'Z3_A02_mounting_block': ('kit', 0.5),
    'Z3_A03_harness_strap': ('kit', 0.5),
    'Z3_A05_harness_stand': ('kit', 0.65),
    'Z3_A08_gate_tower_top': ('kit', 0.7),
    'Z3_A09_timber_gate_frame': ('kit', 0.5),
    'Z3_A10_wall_lantern': ('kit', 0.5),
    'Z3_A11_exit_arch': ('kit', 0.7),
    'Z3_A12_gatehouse_gate': ('kit', 0.7),
    'Z3_A04_tack_rack_beam': ('boxes', 1.0),
    'Z3_A13_stall_divider': ('boxes', 1.0),
    'Z3_A14_stall_lining': ('boxes', 1.0),
    'Z3_A15_row_bars': ('boxes', 1.0),
    'Z3_A16_fence_post': ('boxes', 1.0),
    'Z3_A17_fence_end_post': ('boxes', 1.0),
    'Z3_A18_groom_pole': ('boxes', 1.0),
    'Z3_A07_straw_pile': ('straw', 1.0),
    'Z3_A19_stall_straw': ('straw', 1.0),
}


def args():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    o = {'only': '', 'render': '1', 'write': '1'}
    for i in range(0, len(a) - 1, 2):
        o[a[i].lstrip('-')] = a[i + 1]
    return o


def tris_of(obs):
    n = 0
    for o in obs:
        n += sum(len(p.vertices) - 2 for p in o.data.polygons)
    return n


def import_fbx(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    return [o for o in new if o.type == 'MESH']


def world_tris(obs):
    verts, faces = [], []
    for o in obs:
        me = o.data
        me.calc_loop_triangles()
        base = len(verts)
        verts += [o.matrix_world @ v.co for v in me.vertices]
        faces += [tuple(base + i for i in t.vertices) for t in me.loop_triangles]
    return verts, faces


def bounds(verts):
    a = np.array([tuple(v) for v in verts])
    return a.min(0), a.max(0)


def lighten(obs, kind, ratio, sources=None):
    for n, o in enumerate(obs):
        me = o.data
        diag = max(o.dimensions.length, 1e-3)
        smooth = sum(p.use_smooth for p in me.polygons) > len(me.polygons) / 2
        keep = smooth and me.has_custom_normals
        if keep:
            # the kit's own normals, per corner, as a plain attribute: Blender keeps custom normals as offsets from the
            # computed ones, so after the weld the same offsets point elsewhere (the plank edges changed with nothing
            # removed). A corner attribute rides through the weld and the collapse and is set back as the normals.
            at = me.attributes.new('lite_n', 'FLOAT_VECTOR', 'CORNER')
            at.data.foreach_set('vector', np.array([tuple(c.vector) for c in me.corner_normals], np.float32).ravel())
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=diag * 1e-5)
        if kind == 'boxes':
            bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(0.5), verts=bm.verts, edges=bm.edges,
                                     delimit={'UV', 'MATERIAL', 'SHARP'})
        bm.to_mesh(me)
        bm.free()
        if kind == 'kit' and ratio < 1.0:
            bpy.context.view_layer.objects.active = o
            dec = o.modifiers.new('lite', 'DECIMATE')
            dec.ratio = ratio
            dec.use_collapse_triangulate = True
            bpy.ops.object.select_all(action='DESELECT')
            o.select_set(True)
            bpy.ops.object.modifier_apply(modifier=dec.name)
        if keep:
            n = np.zeros(len(me.loops) * 3, np.float32)
            me.attributes['lite_n'].data.foreach_get('vector', n)
            n = n.reshape(-1, 3)
            n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-8)
            for p in me.polygons:
                p.use_smooth = True
            me.normals_split_custom_set([tuple(v) for v in n])
            me.attributes.remove(me.attributes['lite_n'])
        elif not smooth:
            for p in me.polygons:
                p.use_smooth = False


def deviation(orig, lite):
    """Millimetres: how far the lightened surface strays from the original - each side's vertices to the other surface
    (largest, 95 %)."""
    ov, of = world_tris(orig)
    lv, lf = world_tris(lite)
    to = BVHTree.FromPolygons(ov, of)
    tl = BVHTree.FromPolygons(lv, lf)
    d = []
    for v in lv:
        h = to.find_nearest(v)
        if h[0] is not None:
            d.append(h[3])
    for v in ov:
        h = tl.find_nearest(v)
        if h[0] is not None:
            d.append(h[3])
    d = np.array(d) * 1000.0
    return float(d.max()), float(np.percentile(d, 95))


def export(obs, path):
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'},
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                             axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', use_tspace=True,
                             add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False)


# ---------------------------------------------------------------- pictures

def paint(obs, folder):
    """The model's base colour pictures on its materials (the FBX keeps no paths): <material>_BaseColor or the picture
    whose name the material's starts with, as KnightStablesDressing does."""
    pngs = [f for f in os.listdir(folder) if f.lower().endswith('.png')]
    for o in obs:
        for slot in o.material_slots:
            m = slot.material
            if m is None:
                continue
            key = m.name.split('.')[0].replace('MAT_', '')
            pick = None
            for f in pngs:
                stem = f[:-4]
                if stem.endswith('_BaseColor') and (key.startswith(stem[:-10]) or stem[:-10].startswith(key)
                                                    or len([p for p in pngs if p.endswith('_BaseColor.png')]) == 1):
                    pick = f
                if m.name.startswith(stem):
                    pick = f
            if pick is None:
                continue
            m.use_nodes = True
            nt = m.node_tree
            bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
            if bsdf is None:
                continue
            t = nt.nodes.new('ShaderNodeTexImage')
            t.image = bpy.data.images.load(os.path.join(folder, pick), check_existing=True)
            nt.links.new(t.outputs['Color'], bsdf.inputs['Base Color'])
            bsdf.inputs['Roughness'].default_value = 0.6


def render_pair(orig, lite, out):
    sc = bpy.context.scene
    try:
        sc.render.engine = 'CYCLES'
        sc.cycles.device = 'CPU'
        sc.cycles.samples = 16
        sc.cycles.use_denoising = True
    except TypeError:
        pass
    sc.view_settings.view_transform = 'Standard'
    sc.render.resolution_x, sc.render.resolution_y = 640, 640
    w = bpy.data.worlds.new('W')
    w.use_nodes = True
    w.node_tree.nodes['Background'].inputs['Strength'].default_value = 1.2
    w.node_tree.nodes['Background'].inputs['Color'].default_value = (0.8, 0.82, 0.86, 1)
    sc.world = w
    sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN'))
    sun.data.energy = 3.0
    sun.rotation_euler = (math.radians(50), math.radians(10), math.radians(35))
    sc.collection.objects.link(sun)
    v, _ = world_tris(orig)
    lo, hi = bounds(v)
    c = Vector(((lo + hi) / 2).tolist())
    size = float(np.max(hi - lo))
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = size * 1.15
    sc.collection.objects.link(cam)
    sc.camera = cam
    shots = []
    for k, (az, el) in enumerate(((-35, 25), (145, 35))):
        for name, show, hide in (('a', orig, lite), ('b', lite, orig)):
            for o in show:
                o.hide_render = False
            for o in hide:
                o.hide_render = True
            d = Vector((math.sin(math.radians(az)) * math.cos(math.radians(el)), -math.cos(math.radians(az)) * math.cos(math.radians(el)),
                        math.sin(math.radians(el))))
            cam.location = c + d * size * 3
            cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
            p = out + '_%d%s.png' % (k, name)
            sc.render.filepath = p
            bpy.ops.render.render(write_still=True)
            shots.append(p)
    # 2 x 2: rows = views, columns = before | after
    rows = []
    for k in range(2):
        pair = []
        for name in ('a', 'b'):
            im = bpy.data.images.load(out + '_%d%s.png' % (k, name))
            pair.append(np.array(im.pixels[:], np.float32).reshape(640, 640, 4))
        rows.append(np.concatenate([pair[0], np.ones((640, 6, 4), np.float32), pair[1]], 1))
    # how much the pictures differ: mean of |before - after| (0-1 colour) and the share of pixels off by more than 0.1;
    # the same mesh rendered twice gives about 0.003 and 0 %
    diffs = []
    for row in rows:
        d = np.abs(row[:, :640, :3] - row[:, 646:, :3]).mean(-1)
        diffs.append((float(d.mean()), float((d > 0.1).mean() * 100)))
    big = np.concatenate([rows[1], np.ones((6, rows[0].shape[1], 4), np.float32), rows[0]], 0)
    h, w_ = big.shape[:2]
    img = bpy.data.images.new('pair', w_, h)
    img.pixels[:] = big.reshape(-1)
    img.filepath_raw = out + '.jpg'
    img.file_format = 'JPEG'
    img.save()
    for p in shots:
        os.remove(p)
    return max(d[0] for d in diffs), max(d[1] for d in diffs)


def main():
    o = args()
    only = [s.strip() for s in o['only'].split(',') if s.strip()]
    os.makedirs(PREVIEW, exist_ok=True)
    rows = []
    for asset, (kind, ratio) in PLAN.items():
        if only and not any(asset.startswith('Z3_' + s) or asset == s for s in only):
            continue
        src = os.path.join(SRC, asset, asset + '.fbx')
        if not os.path.isfile(src):
            print('z3_r1072_lite: no original for %s (%s)' % (asset, src))
            continue
        bpy.ops.wm.read_factory_settings(use_empty=True)
        orig = import_fbx(src)
        out_fbx = os.path.join(OUT, asset, asset + '.fbx')
        if kind == 'straw':          # made lighter by z3_r1072_straw.py: only compared here, never written
            lite = import_fbx(out_fbx)
        else:
            lite = import_fbx(src)
        before = tris_of(orig)
        if kind != 'straw':
            lighten(lite, kind, ratio)   # (sources=orig carries the old normals over: tried 12-13, black lines in the grooves)
        after = tris_of(lite)
        dmax, d95 = deviation(orig, lite)
        moved = ''
        if o['write'] != '0' and kind != 'straw' and after < before:   # nothing gained: the file stays as it was
            export(lite, out_fbx)
            back = import_fbx(out_fbx)
            a0, a1 = bounds(world_tris(orig)[0])
            b0, b1 = bounds(world_tris(back)[0])
            moved = ' bounds moved %.1f mm' % (1000 * float(max(np.abs(a0 - b0).max(), np.abs(a1 - b1).max())))
            for ob in back:
                bpy.data.objects.remove(ob)
        pic = ''
        if o['render'] != '0':
            paint(orig + lite, os.path.join(OUT, asset))
            pm, pp = render_pair(orig, lite, os.path.join(PREVIEW, asset))
            pic = '  picture off %.4f, %.2f %% px' % (pm, pp)
        rows.append((asset, before, after, dmax, d95))
        print('z3_r1072_lite: %-26s %-5s %6d -> %6d (%3.0f %%)  off max %.1f mm, 95 %% %.1f mm%s%s'
              % (asset, kind, before, after, 100.0 * after / max(before, 1), dmax, d95, pic, moved))


if __name__ == '__main__':
    main()

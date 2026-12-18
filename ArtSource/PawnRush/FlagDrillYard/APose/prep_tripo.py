"""R1080 (12-17): the user's Tripo A-pose people into the flag yard's rig folders.

User 12-17 (three Tripo zips, "이거 3개만 하고 4k로 할 수 있으면 해주고 애니메이션 넣어"): the hoister, the royal guard
and the drill instructor remade with the arms clear of the body (the sabre officer stays as it is). "4k" read as 4,000
triangles a figure (the old kit figures had 8,000; the textures stay Tripo's 2048).

    tripo/<zip name>/*.fbx (+ .fbm textures)  ->  ../Models/<zone>/<asset>/<asset>.fbx  (what Rig/fdy_rig.py rigs)
                                                  ../Models/<zone>/<asset>/<asset>_BaseColor.png, _Normal.png,
                                                  _MetallicSmoothness.png (R metallic, A smoothness = 1 - roughness)

Each figure: one mesh, real height (HEIGHT), its middle on x 0 / y 0, feet on z 0, front at -Y (Tripo's own), then
collapsed to TRIS triangles (UVs kept). The instructor gets his two drill staffs back (the A-pose picture had empty
fists): two 0.8 m round wooden staffs standing upright through the fists, their UVs on a patch of the colour map no
other face uses, painted wood brown there. --measure 1 also prints the body's slices (for the rig joints).
Run:
  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python prep_tripo.py [-- --measure 1]
      [--only <asset>] [--clean 1]   (--clean: bake_normals; the guard is made with it since 12-17)
"""
import glob
import math
import os
import sys

import bpy
import bmesh
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
MODELS = os.path.normpath(os.path.join(HERE, '..', 'Models'))
TRIS = 4000
# zip folder -> zone, asset, height (m, the floor to the top of the hat), staffs
PEOPLE = {
    'royal_guard': ('Z1', 'Z1_A14_hoister', 2.30, False),           # the navy hoister (Tripo named it "royal guard")
    'naval_officer': ('Z1', 'Z1_A15_drill_instructor', 1.75, True),
    'british_guard': ('Z3', 'Z3_A01_royal_guard', 2.30, False),     # the red royal guard
}
STAFF_LEN, STAFF_R, STAFF_BELOW = 0.80, 0.022, 0.16    # m; how far the staff runs below the fist's middle
WOOD = (0.55, 0.36, 0.20)                               # linear-ish sRGB 0..1 painted into the free patch


def opt(name, default):
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    return a[a.index('--' + name) + 1] if '--' + name in a else default


def load_tex(folder, key):
    p = glob.glob(os.path.join(folder, '*.fbm', '*_%s.jpg' % key))
    im = bpy.data.images.load(p[0])
    w, h = im.size
    px = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)
    bpy.data.images.remove(im)
    return px


def save_png(px, path, colour=True):
    h, w = px.shape[:2]
    im = bpy.data.images.new(os.path.basename(path), w, h, alpha=True, float_buffer=False)
    im.colorspace_settings.name = 'sRGB' if colour else 'Non-Color'
    im.pixels = px.ravel()
    im.filepath_raw = path
    im.file_format = 'PNG'
    im.save()
    bpy.data.images.remove(im)


def tris_of(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def free_patch(me, size_px, res):
    """A square of size_px texels no UV triangle touches (searched on a coarse grid). Returns (u0, v0, u1, v1)."""
    n = res // size_px
    used = np.zeros((n, n), bool)
    uv = me.uv_layers.active.data
    for p in me.polygons:
        us = [uv[i].uv for i in p.loop_indices]
        x0 = int(max(0, min(u.x for u in us)) * n) - 1
        x1 = int(min(0.9999, max(u.x for u in us)) * n) + 1
        y0 = int(max(0, min(u.y for u in us)) * n) - 1
        y1 = int(min(0.9999, max(u.y for u in us)) * n) + 1
        used[max(0, y0):y1 + 1, max(0, x0):x1 + 1] = True
    free = np.argwhere(~used)
    if not len(free):
        raise SystemExit('prep_tripo: no free texture patch for the staffs')
    y, x = free[0]
    return x / n, y / n, (x + 1) / n, (y + 1) / n


def fist(ob, side):
    """The middle of the fist on side +1 (the figure's left, +x) or -1: the hand's lowest third at the arm's far end."""
    vs = [ob.matrix_world @ v.co for v in ob.data.vertices]
    arm = [v for v in vs if v.x * side > 0]
    far = max(abs(v.x) for v in arm)
    hand = [v for v in arm if abs(v.x) > far - 0.12]
    return sum(hand, Vector()) / len(hand)


def add_staffs(ob, patch):
    """Two upright round staffs through the fists (their own faces, UVs on the painted patch)."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    uvl = bm.loops.layers.uv.active
    u = ((patch[0] + patch[2]) / 2, (patch[1] + patch[3]) / 2)
    made = []
    for side in (1, -1):
        c = fist(ob, side)
        made.append([round(x, 3) for x in c])
        ret = bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=STAFF_R, radius2=STAFF_R * 0.9,
                                    depth=STAFF_LEN)
        z = c.z - STAFF_BELOW + STAFF_LEN / 2
        bmesh.ops.translate(bm, verts=ret['verts'], vec=Vector((c.x, c.y, z)))
        faces = {f for v in ret['verts'] for f in v.link_faces}
        for f in faces:
            for lp in f.loops:
                lp[uvl].uv = u
    bm.to_mesh(ob.data)
    bm.free()
    return made


def slices(ob, H):
    """The body across, every 0.025 H: the runs of filled x (in H, 0.01 H bins) at that height, and the y depth."""
    vs = np.array([tuple(ob.matrix_world @ v.co) for v in ob.data.vertices]) / H
    for z in np.arange(0.0, 1.0, 0.025):
        sl = vs[(vs[:, 2] >= z) & (vs[:, 2] < z + 0.025)]
        if not len(sl):
            continue
        bins = np.unique(np.round(sl[:, 0] / 0.01).astype(int))
        runs, start = [], bins[0]
        for a, b in zip(bins, list(bins[1:]) + [None]):
            if b is None or b != a + 1:
                runs.append('%.2f..%.2f' % (start * 0.01, a * 0.01))
                start = b
        print('SLICE z %.3f  y %.2f..%.2f  x %s' % (z, sl[:, 1].min(), sl[:, 1].max(), '  '.join(runs)))


def bake_normals(hi, low, folder, res):
    """R1080 12-17 (the user: "기물을 좀 더 깔끔하게 다듬어줘 들어간 부분 펴주고"): Tripo's normal map belongs to its own
    ~30,000-face surface; laid on the 4,000-face mesh it showed the collapse's dents (the face, the chest, the trouser
    legs, the hem). The full surface - its own normal map on it - is baked into a new tangent normal map for the game
    mesh (Cycles, selected to active, a cage just outside), so the game mesh shades as the full one does."""
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 1
    img = bpy.data.images.new('baked_normal', res, res, alpha=False, float_buffer=False)
    img.colorspace_settings.name = 'Non-Color'
    # the full surface: its Tripo normal map on
    mh = bpy.data.materials.new('hi')
    mh.use_nodes = True
    nt = mh.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = bpy.data.images.load(glob.glob(os.path.join(folder, '*.fbm', '*_normal.jpg'))[0])
    tex.image.colorspace_settings.name = 'Non-Color'
    nm = nt.nodes.new('ShaderNodeNormalMap')
    nt.links.new(tex.outputs['Color'], nm.inputs['Color'])
    nt.links.new(nm.outputs['Normal'], bsdf.inputs['Normal'])
    hi.data.materials.clear()
    hi.data.materials.append(mh)
    # the game mesh: the new picture as the active image
    ml = bpy.data.materials.new('low')
    ml.use_nodes = True
    node = ml.node_tree.nodes.new('ShaderNodeTexImage')
    node.image = img
    ml.node_tree.nodes.active = node
    low.data.materials.clear()
    low.data.materials.append(ml)
    bpy.ops.object.select_all(action='DESELECT')
    hi.select_set(True)
    low.select_set(True)
    bpy.context.view_layer.objects.active = low
    bpy.ops.object.bake(type='NORMAL', normal_space='TANGENT', use_selected_to_active=True, cage_extrusion=0.012,
                        max_ray_distance=0.05, margin=16, use_clear=True)
    px = np.array(img.pixels[:], dtype=np.float32).reshape(res, res, 4)
    px[..., 3] = 1.0
    bpy.data.objects.remove(hi)
    low.data.materials.clear()
    return px


def prep(src_dir, zone, asset, height, staffs, measure, clean=False):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    fbx = glob.glob(os.path.join(src_dir, '*.fbx'))[0]
    bpy.ops.import_scene.fbx(filepath=fbx)
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    for o in list(bpy.data.objects):
        if o.type != 'MESH':
            bpy.data.objects.remove(o)
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    ob = meshes[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    vs = [v.co for v in ob.data.vertices]
    lo = Vector([min(v[i] for v in vs) for i in range(3)])
    hi = Vector([max(v[i] for v in vs) for i in range(3)])
    s = height / (hi.z - lo.z)
    ob.location = Vector((-(lo.x + hi.x) / 2 * s, -(lo.y + hi.y) / 2 * s, -lo.z * s))
    ob.scale = (s, s, s)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    before = tris_of(ob)
    hi = None
    if clean:                   # keep the full surface to bake from (bake_normals)
        hi = ob.copy()
        hi.data = ob.data.copy()
        bpy.context.collection.objects.link(hi)
        hi.hide_set(False)
    dec = ob.modifiers.new('dec', 'DECIMATE')
    if clean:                   # mirror the collapse's choices left / right: no lopsided dents
        dec.use_symmetry = True
        dec.symmetry_axis = 'X'

    dec.decimate_type = 'COLLAPSE'
    dec.ratio = TRIS / before
    dec.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier='dec')
    after = tris_of(ob)
    ob.name = asset
    ob.data.name = asset

    out = os.path.join(MODELS, zone, asset)
    os.makedirs(out, exist_ok=True)
    col = load_tex(src_dir, 'basecolor')
    nrm = load_tex(src_dir, 'normal')
    if clean:
        for p in ob.data.polygons:
            p.use_smooth = True
        nrm = bake_normals(hi, ob, src_dir, col.shape[0])
    met = load_tex(src_dir, 'metallic')
    rough = load_tex(src_dir, 'roughness')
    hands = None
    if staffs:
        res = col.shape[0]
        patch = free_patch(ob.data, 32, res)
        y0, y1 = int(patch[1] * res), int(patch[3] * res)
        x0, x1 = int(patch[0] * res), int(patch[2] * res)
        # an 8-bit picture's pixels are its stored (sRGB) values: the wood colour goes in as it is
        col[y0:y1, x0:x1, :3] = WOOD
        nrm[y0:y1, x0:x1, :3] = [0.5, 0.5, 1.0]
        met[y0:y1, x0:x1, :3] = 0.0
        rough[y0:y1, x0:x1, :3] = 0.65
        hands = add_staffs(ob, patch)
    ms = np.zeros_like(met)
    ms[..., 0] = ms[..., 1] = ms[..., 2] = met[..., 0]
    ms[..., 3] = 1.0 - rough[..., 0]
    col[..., 3] = 1.0
    nrm[..., 3] = 1.0
    save_png(col, os.path.join(out, asset + '_BaseColor.png'))
    save_png(nrm, os.path.join(out, asset + '_Normal.png'), colour=False)
    save_png(ms, os.path.join(out, asset + '_MetallicSmoothness.png'), colour=False)

    mat = bpy.data.materials.new(asset)
    ob.data.materials.clear()
    ob.data.materials.append(mat)
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, asset + '.fbx'), use_selection=True, object_types={'MESH'},
                             axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL',
                             mesh_smooth_type='FACE', path_mode='STRIP')
    vs = [v.co for v in ob.data.vertices]
    size = [round(max(v[i] for v in vs) - min(v[i] for v in vs), 3) for i in range(3)]
    print('PREP', asset, 'tris %d -> %d (+staffs %d)' % (before, after, tris_of(ob) - after), 'size', size,
          'fists', hands, 'met mean %.2f' % float(met[..., 0].mean()), 'rough mean %.2f' % float(rough[..., 0].mean()))
    if measure:
        slices(ob, height)


measure = opt('measure', '0') == '1'
only = opt('only', '')
clean = opt('clean', '0') == '1'      # 12-17: symmetric collapse + a normal map baked from the full surface
for folder, (zone, asset, height, staffs) in PEOPLE.items():
    if only and only != asset:
        continue
    prep(os.path.join(HERE, 'tripo', folder), zone, asset, height, staffs, measure, clean)

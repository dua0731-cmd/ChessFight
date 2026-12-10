"""Walls with a free stylized stone material, seen in the wall test's own scene and light (2026-12-03).

  blender -b --factory-startup --python rr_texwall_test.py -- <out dir> [textures a,b,c] [views] [segment metres] [height]

Each texture gets one stretch of wall (form by rule, see rr_texwall), a wall-test pier (Tripo, 11-26) on every boundary
and the wall-test parapet units (Tripo) along the top at twice their size (one merlon every 4 m, the level's pitch).
The first run builds the wall-test scene (study/modules_corner.py, final settings) and saves it; later runs open it.
"""
import math
import os
import runpy
import sys

import bpy

argv = sys.argv[sys.argv.index('--') + 1:]
out = argv[0]
texs = (argv[1] if len(argv) > 1 else 'stone_bricks_wall_05,stone_bricks_wall_04,white_bricks_wall_01').split(',')
views = (argv[2] if len(argv) > 2 else 'front,eye,near,seg0,seg1,seg2').split(',')
seg = float(argv[3]) if len(argv) > 3 else 12.0
H = float(argv[4]) if len(argv) > 4 else 6.0
os.makedirs(out, exist_ok=True)
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path += [HERE, r'C:\cf-art\blender']
BASE = 'C:/cf-art/gen/rampart/texwall/base_walltest.blend'
TEX_LONG = 'C:/cf-art/gen/study/paintdabs/tex_long'
if os.path.exists(BASE):
    bpy.ops.wm.open_mainfile(filepath=BASE)
else:
    os.makedirs(os.path.dirname(BASE), exist_ok=True)
    head = sys.argv[:sys.argv.index('--') + 1]
    sys.argv = head + ['--views', 'none', '--bays', 'A', '--pitch', '4.0', '--double', '0', '--pawns', '1', '--paint', TEX_LONG,
                       '--paint_n', '0.85', '--paint_r', '0.4', '--paint_ab', '0', '--out', out, '--size', '1600x900', '--samples', '96']
    runpy.run_path(r'C:\cf-art\blender\study\modules_corner.py', run_name='__main__')
    bpy.ops.wm.save_as_mainfile(filepath=BASE)
import common as C          # noqa: E402
import rr_texwall as TW     # noqa: E402

# the wall-test pieces we keep: the two parapet units and the pier (their meshes); the test's own short wall goes
c_units = [bpy.data.objects['SM_Wall_Parapet00'].data, bpy.data.objects['SM_Wall_Parapet01'].data]
pier = bpy.data.objects['SM_Wall_Pier0'].data
for o in [o for o in bpy.data.objects if o.name.startswith(('SM_Wall_', 'EMPTY_Wall'))]:
    bpy.data.objects.remove(o)
for c in bpy.data.collections:
    if c.name == 'COL_Props':
        for o in c.all_objects:
            o.hide_render = True
col = C.collection('COL_TexWall')
total = seg * len(texs)
x0, Y = -total / 2.0, 3.4
layer = (TEX_LONG, 2, 1.0, 0.85, 0.4)             # the same stone paint layer as on the modules, two paint tiles per wall tile
for k, tex in enumerate(texs):
    mat = TW.material(tex, paint_layer=layer)
    TW.build(col, 'Wall%d' % k, (x0 + k * seg, Y), (x0 + (k + 1) * seg, Y), H, tex, mat=mat, start=1.3 * k)
# the wall's mass behind the face (plain; its top is the walk)
bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, Y + 0.12 + 2.0, (H - 0.7) / 2.0 - 0.02))
body = bpy.context.active_object
body.scale = (total, 4.0, H + 0.7 - 0.04)
m = bpy.data.materials.new('RR_body')
m.use_nodes = True
m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = TW.STONE + (1.0,)
m.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value = 0.8
body.data.materials.append(m)
# parapet: wall-test units at twice their size (one merlon every 4 m), front flush with the wall face
jm = bpy.data.materials.new('RR_joint')
jm.use_nodes = True
jm.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = tuple(c * 0.22 for c in TW.STONE) + (1.0,)
jm.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value = 0.9
TW.parapet_run(col, 'Top', (x0, Y), (x0 + total, Y), H, c_units, 4.0, first=0.0, joint_mat=jm)
# piers on the boundaries, as tall as the wall
ys = [v.co.y for v in pier.vertices]
cy = (min(ys) + max(ys)) / 2.0
ks = H / 4.5
for j in range(len(texs) + 1):
    q = (0, 1, 3, 2)[j % 4]
    ang = q * math.pi / 2.0
    o = bpy.data.objects.new('SM_Pier_%d' % j, pier)
    col.objects.link(o)
    o.location = (x0 + j * seg + cy * ks * math.sin(ang), Y - 0.40 * ks + cy * ks - cy * ks * math.cos(ang), 0.0)
    o.rotation_euler = (0.0, 0.0, ang)
    o.scale = (ks, ks, ks)
bpy.context.view_layer.update()
cams = {
    'front': ((0.0, Y - (total / 2 + 1.5) / 0.60, 4.2), (0.0, Y, 4.0), 30.0),
    'eye': ((x0 + 2.6, Y - 5.2, 1.2), (x0 + total * 0.55, Y, 4.4), 24.0),
    'near': ((x0 + seg - 3.4, Y - 3.0, 1.5), (x0 + seg + 0.5, Y, 2.3), 35.0),
    'near2': ((x0 + 2 * seg - 3.4, Y - 3.0, 1.5), (x0 + 2 * seg + 0.5, Y, 2.3), 35.0),
    'pjoint': ((x0 + 8.0 - 2.4, Y - 3.6, H + 1.5), (x0 + 8.0, Y, H + 0.75), 40.0),          # where two parapet units meet
    'pwalk': ((x0 + 8.0 - 3.0, Y + 6.5, H + 1.15), (x0 + 8.0, Y + 1.3, H + 0.8), 30.0),       # the same place from the walk behind
}
for k in range(len(texs)):
    cx = x0 + (k + 0.5) * seg
    cams['seg%d' % k] = ((cx + 1.2, Y - 11.5, 2.6), (cx, Y, 3.9), 30.0)
    cams['close%d' % k] = ((cx - 2.6, Y - 2.6, 1.4), (cx - 0.4, Y, 2.0), 40.0)
sc = bpy.context.scene
for v in views:
    if v not in cams:
        continue
    for ob in [ob for ob in bpy.data.objects if ob.name.startswith(('CAM_', 'EMPTY_CamTarget'))]:
        bpy.data.objects.remove(ob)
    loc, tgt, lens = cams[v]
    C.camera('CAM_' + v.capitalize(), loc, tgt, lens=lens)
    C.render(os.path.join(out, v + '.png'))
    print('TEXWALL wrote', v)
tris = sum(len(o.data.polygons) * 2 for o in col.objects if o.type == 'MESH' and o.name.startswith('SM_Wall'))
print('TEXWALL done: %s, unique tile meshes %d, wall face triangles if not shared %d' % (
    texs, len([m_ for m_ in bpy.data.meshes if m_.name.startswith('RR_tile_')]), tris))

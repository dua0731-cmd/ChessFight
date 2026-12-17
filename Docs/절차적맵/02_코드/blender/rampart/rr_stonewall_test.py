"""The rule-laid stone wall beside the Tripo module bay it must match, in the wall test's own scene and light.

  blender -b --factory-startup --python rr_stonewall_test.py -- <out dir> [views] [side metres] [seed] [key=value ...]

Layout of the picture: [rule-laid wall] [one Tripo bay of the wall test, with its piers, plinth, cornice, parapet] [rule-laid wall].
The rule-laid walls use the wall test's own scale here (courses about 0.5 m, stones about 1.25 m, 4.5 m to the parapet),
the same stone tone and the same paint layer, and the wall-test parapet units on top.
"""
import math
import os
import sys

import bpy

argv = sys.argv[sys.argv.index('--') + 1:]
out = argv[0]
views = (argv[1] if len(argv) > 1 else 'ab,eye,near,close').split(',')
side = float(argv[2]) if len(argv) > 2 else 12.0
seed = int(argv[3]) if len(argv) > 3 else 5
over = dict(kv.split('=') for kv in argv[4:])
flat_right = over.pop('flat', '0') == '1'      # the right-hand stretch as a plain quad with pictures (the game's way)
stone_hex = over.pop('stone', '#d8d3cc')       # the Rook Rampart's stone: near white (JY 12-03 night); 'walltest' = the wall test's cream
os.makedirs(out, exist_ok=True)
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path += [HERE, r'C:\cf-art\blender']
BASE = 'C:/cf-art/gen/rampart/texwall/base_walltest.blend'
TEX_LONG = 'C:/cf-art/gen/study/paintdabs/tex_long'
bpy.ops.wm.open_mainfile(filepath=BASE)
import common as C            # noqa: E402
import rr_stonewall as SW     # noqa: E402
import rr_texwall as TW       # noqa: E402

c_units = [bpy.data.objects['SM_Wall_Parapet00'].data, bpy.data.objects['SM_Wall_Parapet01'].data]
for c in bpy.data.collections:
    if c.name == 'COL_Props':
        for o in c.all_objects:
            o.hide_render = True
for o in bpy.data.objects:                       # the scaffold's parts sit outside that collection
    if 'caffold' in o.name or 'Crate' in o.name:
        o.hide_render = True
        for ch in o.children_recursive:
            ch.hide_render = True
col = C.collection('COL_StoneWall')
Y, H, half = 3.4, 4.5, 2.0                        # the Tripo bay stands from x = -2 to 2 (pitch 4)
par = dict(band=1.05, cell=2.0, length=1.15, min_off=0.22, big_w=1.5, cope=0.40, plinth=0.12, plinth_h=0.8, band_out=0.09)
res = float(over.pop('res', 0.01))
for k, v in over.items():
    par[k] = float(v)
STONE = TW.STONE if stone_hex == 'walltest' else SW.srgb(stone_hex)
if stone_hex != 'walltest':                    # the Tripo bay, piers and parapet of the wall test in the same stone
    for m_ in bpy.data.materials:
        SW.retone(m_, STONE)
mat = SW.material(STONE, paint_layer=(TEX_LONG, 2.4, 1.0, 0.85, 0.4))
SW.build(col, 'Left', (-half - side, Y), (-half, Y), H, mat, seed=seed, res=res, par=par)
SW.build(col, 'Right', (half, Y), (half + side, Y), H, mat, seed=seed + 1, res=res, par=par,
         flat=dict(stone=STONE, paint_layer=(TEX_LONG, 2.4, 1.0, 0.85, 0.4), res=0.004) if flat_right else None)
# the mass behind, and the parapet units of the wall test along the tops
for x0 in (-half - side, half):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(x0 + side / 2.0, Y + 0.14 + 0.5, (H - 0.6) / 2.0))
    b = bpy.context.active_object
    b.scale = (side, 1.0, H + 0.6 - 0.02)
    m = bpy.data.materials.new('RR_body')
    m.use_nodes = True
    m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = tuple(c * 0.5 for c in STONE) + (1.0,)
    b.data.materials.append(m)
    jm = bpy.data.materials.new('RR_joint')
    jm.use_nodes = True
    jm.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = tuple(c * 0.22 for c in STONE) + (1.0,)
    TW.parapet_run(col, 'Top%d' % int(x0), (x0, Y), (x0 + side, Y), H, c_units, 2.0, first=0.0, gap=0.03, joint_mat=jm)
bpy.context.view_layer.update()
cams = {
    'ab': ((0.6, Y - 13.5, 2.5), (0.0, Y, 2.5), 30.0),                                   # rule-laid | Tripo bay | rule-laid
    'eye': ((-half - side + 1.8, Y - 2.6, 1.15), (4.0, Y, 2.6), 26.0),                   # a pawn's eye along the wall
    'near': ((-half - 3.9, Y - 2.6, 1.45), (-half - 0.3, Y, 2.1), 35.0),                 # rule-laid stones beside the Tripo pier
    'close': ((half + 5.0, Y - 2.1, 1.5), (half + 6.6, Y, 1.9), 40.0),                   # rule-laid stones alone, close
    'front': ((half + side / 2.0, Y - 9.5, 2.4), (half + side / 2.0, Y, 2.6), 30.0),     # one whole rule-laid stretch
    'near_r': ((half + 3.9, Y - 2.6, 1.45), (half + 0.3, Y, 2.1), 35.0),                 # the right-hand stretch beside the Tripo pier
    'eye_r': ((half + side - 1.8, Y - 2.6, 1.15), (-4.0, Y, 2.6), 26.0),                 # a pawn's eye along the right-hand stretch
}
for v in views:
    if v not in cams:
        continue
    for ob in [ob for ob in bpy.data.objects if ob.name.startswith(('CAM_', 'EMPTY_CamTarget'))]:
        bpy.data.objects.remove(ob)
    loc, tgt, lens = cams[v]
    C.camera('CAM_' + v.capitalize(), loc, tgt, lens=lens)
    C.render(os.path.join(out, v + '.png'))
    print('STONEWALL wrote', v, flush=True)

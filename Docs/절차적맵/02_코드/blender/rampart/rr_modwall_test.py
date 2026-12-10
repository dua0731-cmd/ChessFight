"""A straight wall from the wall-test modules (Tripo, 2026-11-26), built and lit exactly as the wall test was.

JY 2026-12-03: "제일 중요한 건 저 벽 시험때만큼의 벽 퀄리티가 나와야하고, 표면에 벽돌 패턴이 이상하거나 이어진 부분에 금이 보이거나
그런거 없이 자연스러웠으면 좋겠어". This runs the wall-test scene itself (study/modules_corner.py, the final settings of
gen/study/modules10/run_final.sh) with a longer run of bays at the Rook Rampart's 4 m ladder pitch, and adds views.

  blender -b --factory-startup --python rr_modwall_test.py -- <out dir> [bays=AAAAAA] [pitch=4.0] [views=front,eye,near]
"""
import os
import runpy
import sys

argv = sys.argv[sys.argv.index('--') + 1:]
out = argv[0]
bays = argv[1] if len(argv) > 1 else 'AAAAAA'
pitch = argv[2] if len(argv) > 2 else '4.0'
views = (argv[3] if len(argv) > 3 else 'front,eye,near').split(',')
os.makedirs(out, exist_ok=True)
head = sys.argv[:sys.argv.index('--') + 1]
sys.argv = head + ['--views', 'none', '--bays', bays, '--pitch', pitch, '--double', '0', '--pawns', '1',
                   '--paint', 'C:/cf-art/gen/study/paintdabs/tex_long', '--paint_n', '0.85', '--paint_r', '0.4', '--paint_ab', '0',
                   '--out', out, '--size', '1600x900', '--samples', '96']
g = runpy.run_path(r'C:\cf-art\blender\study\modules_corner.py', run_name='__main__')
C, scene, MK = g['C'], g['scene'], g['MK']
import bpy  # noqa: E402

P = MK._plan['P']
n = len(bays)
half = n * P / 2
cams = {
    'front': ((0.0, 3.4 - (half + 1.6) / 0.60, 3.0), (0.0, 3.4, 2.7), 30.0),          # the whole run, straight on
    'eye': ((-half + 2.6, -1.6, 1.15), (half * 0.35, 3.4, 2.7), 26.0),                 # from a pawn's height, along the wall
    'near': ((-P * 0.5 - 1.9, 0.5, 1.45), (-P * 0.5 + 0.9, 3.4, 2.2), 35.0),           # a pier and the stones either side
    'top': ((-half * 0.2, -3.2, 8.2), (half * 0.15, 4.2, 4.6), 30.0),                  # the parapet from above
}
for v in views:
    if v not in cams:
        continue
    for ob in [ob for ob in bpy.data.objects if ob.name.startswith(('CAM_', 'EMPTY_CamTarget'))]:
        bpy.data.objects.remove(ob)
    loc, tgt, lens = cams[v]
    C.camera('CAM_' + v.capitalize(), loc, tgt, lens=lens)
    C.render(os.path.join(out, v + '.png'))
    print('MODWALL wrote', v)
tris = {k: len(m.mesh.polygons) for k, m in MK._mods.items()}
print('MODWALL pitch %.3f, bays %s, triangles per module %s' % (P, bays, tris))

"""Fast loop for the masonry rules: cut the kit from one bay, build one straight wall, look at it.

  blender -b --factory-startup --python rr_masonry_test.py -- <bay.glb> <out dir> [length] [walk] [seed]
Writes front.png (straight on) and side.png (from a pawn's height, along the wall).
"""
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path += [HERE, r'C:\cf-art\blender\proc']
import rr_scene as S           # noqa: E402
import rr_masonry as M         # noqa: E402
import pg_render as R          # noqa: E402
import pg_mats                 # noqa: E402
import rr_layout as L          # noqa: E402

argv = sys.argv[sys.argv.index('--') + 1:]
glb, out = argv[0], argv[1]
length = float(argv[2]) if len(argv) > 2 else 30.0
walk = float(argv[3]) if len(argv) > 3 else L.W1
seed = int(argv[4]) if len(argv) > 4 else 7
os.makedirs(out, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
col = bpy.data.collections.new('T')
sc.collection.children.link(col)
srcs = bpy.data.collections.new('Sources')
sc.collection.children.link(srcs)
S.CALM, S.STONE_SAT = 0.15, 0.9
ob = S.load(glb, 'wall_bay', srcs)
dims = S.prepare(ob, 'wall_bay', -90.0, '')
S.thin(ob, S.TRIS['wall_bay'])
S.tone(ob, 'wall_bay')
S.finish(ob, rough=0.8)
kit = M.Kit(ob, dims)
srcs.hide_render = True
mortar = S.flat_mat('mortar', '#cbbba2', 0.9)
M.build_wall(kit, (0.0, 0.0), (length, 0.0), walk, col, 'test_wall', seed=seed, mortar=mortar, thick=3.0)
bpy.ops.mesh.primitive_plane_add(size=300.0, location=(length / 2, 0.0, 0.0))
bpy.context.active_object.data.materials.append(S.flat_mat('floor', '#e4d1ab', 0.9))
sc.world = pg_mats.world(top='#4f9cec', horizon='#cfe6fb', ground='#b9ad98', light=0.62, seen=1.0)
R.sun('Sun', 40.0, 55.0, 5.0, colour=(1.0, 0.95, 0.86), angle_deg=1.6)
tall = walk > 9.0
R.cycles(1800, 1000 if tall else 720, samples=64, exposure=0.0, bounces=3)
top = walk + 2.2
cam = R.camera('front', (length / 2, -(34.0 if tall else 24.0), top * 0.55), (length / 2, 0.0, top * 0.5), lens=32)
sc.camera = cam
R.render(os.path.join(out, 'front.png'))
R.cycles(1500, 1000, samples=64, exposure=0.0, bounces=3)
cam = R.camera('side', (3.0, -7.5, 1.6), (length * 0.55, 0.0, walk * 0.62), lens=24)
sc.camera = cam
R.render(os.path.join(out, 'side.png'))
R.cycles(1500, 700, samples=48, exposure=0.0, bounces=3)
cam = R.camera('top', (length * 0.42, -7.0, walk + 4.2), (length * 0.5, 0.6, walk + 0.8), lens=30)
sc.camera = cam
R.render(os.path.join(out, 'parapet.png'))
M.say('rendered', out)

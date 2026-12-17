"""Fast loop for the wall form and its shader: one straight wall, three views.

  blender -b --factory-startup --python rr_wallform_test.py -- <tex dir> <out dir> [length] [walk] [seed]
"""
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path += [HERE, r'C:\cf-art\blender\proc']
import rr_wallform as F        # noqa: E402
import pg_render as R          # noqa: E402
import pg_mats                 # noqa: E402

argv = sys.argv[sys.argv.index('--') + 1:]
tex, out = argv[0], argv[1]
length = float(argv[2]) if len(argv) > 2 else 30.0
walk = float(argv[3]) if len(argv) > 3 else 6.0
seed = int(argv[4]) if len(argv) > 4 else 7
os.makedirs(out, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
col = bpy.data.collections.new('T')
sc.collection.children.link(col)
mats = F.materials(tex)
F.build_wall((0.0, 0.0), (length, 0.0), walk, col, 'test_wall', mats, seed=seed, thick=3.0)
bpy.ops.mesh.primitive_plane_add(size=300.0, location=(length / 2, 0.0, 0.0))
fl = bpy.data.materials.new('floor')
fl.use_nodes = True
fl.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (0.76, 0.63, 0.41, 1.0)
fl.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value = 0.9
bpy.context.active_object.data.materials.append(fl)
sc.world = pg_mats.world(top='#4f9cec', horizon='#cfe6fb', ground='#b9ad98', light=0.62, seen=1.0)
R.sun('Sun', 40.0, 55.0, 5.0, colour=(1.0, 0.95, 0.86), angle_deg=1.6)
tall = walk > 9.0
top = walk + 2.0
R.cycles(1800, 1000 if tall else 720, samples=64, exposure=0.0, bounces=3)
sc.camera = R.camera('front', (length / 2, -(34.0 if tall else 24.0), top * 0.55), (length / 2, 0.0, top * 0.5), lens=32)
R.render(os.path.join(out, 'front.png'))
R.cycles(1500, 1000, samples=64, exposure=0.0, bounces=3)
sc.camera = R.camera('side', (3.0, -7.5, 1.6), (length * 0.55, 0.0, walk * 0.62), lens=24)
R.render(os.path.join(out, 'side.png'))
R.cycles(1500, 700, samples=48, exposure=0.0, bounces=3)
sc.camera = R.camera('top', (length * 0.42, -7.0, walk + 4.2), (length * 0.5, 0.6, walk + 0.8), lens=30)
R.render(os.path.join(out, 'parapet.png'))
print('FORM rendered', out, flush=True)

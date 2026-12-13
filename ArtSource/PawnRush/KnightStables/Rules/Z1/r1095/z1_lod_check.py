"""Knight stables zone 1, R1072 (12-13; zone 3's z3_r1072_lod_check.py on zone 1's models): does a far view (ks_lod.py's <asset>/LOD/<asset>_LOD1.fbx) pop where it takes over?

    blender -b --factory-startup --python z1_lod_check.py -- [--dist 20] [--only A02,A07]

Each zone 1 model with a LOD1 is drawn as the game would show it at the switch distance (LodSwitch 20 m at LOD bias 1, the
nearest it can switch; a 60 degree tall view on 1080 lines: 2.1 cm a pixel at 20 m), from two sides, near (LOD0) | far
(LOD1), and the pictures compared pixel by pixel. preview/lod/<asset>.jpg shows them four times enlarged.
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.normpath(os.path.join(HERE, '..', '..', 'Z3')))
import z3_r1072_lite as LT  # noqa: E402  (its helpers: import_fbx, paint, bounds, world_tris)

OUT = os.path.join(LT.ROOT, 'Assets', 'Resources', 'KnightStables', 'Models', 'Z1')
PREVIEW = os.path.join(HERE, 'preview', 'lod')


def shot(show, hide, cam, path):
    for o in show:
        o.hide_render = False
    for o in hide:
        o.hide_render = True
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(path)
    w, h = im.size
    a = np.array(im.pixels[:], np.float32).reshape(h, w, 4)
    bpy.data.images.remove(im)
    os.remove(path)
    return a


def main():
    o = LT.args()
    dist = float(o.get('dist', '20'))
    only = [s.strip() for s in o.get('only', '').split(',') if s.strip()]
    px = 2 * dist * math.tan(math.radians(30)) / 1080          # metres a pixel at the switch
    os.makedirs(PREVIEW, exist_ok=True)
    for asset in sorted(os.listdir(OUT)):
        lod = os.path.join(OUT, asset, 'LOD', asset + '_LOD1.fbx')
        if not os.path.isfile(lod) or (only and not any(asset.startswith('Z1_' + s) for s in only)):
            continue
        bpy.ops.wm.read_factory_settings(use_empty=True)
        near = LT.import_fbx(os.path.join(OUT, asset, asset + '.fbx'))
        far = LT.import_fbx(lod)
        for m in bpy.data.materials:        # the FBX's own picture links (a normal map the LOD folder lacks): out, both
            if m.node_tree:
                for nd in [nd for nd in m.node_tree.nodes if nd.type in ('TEX_IMAGE', 'NORMAL_MAP')]:
                    m.node_tree.nodes.remove(nd)
        LT.paint(near + far, os.path.join(OUT, asset))
        sc = bpy.context.scene
        sc.render.engine = 'CYCLES'
        sc.cycles.samples = 32
        sc.cycles.use_denoising = False
        sc.view_settings.view_transform = 'Standard'
        w = bpy.data.worlds.new('W')
        w.use_nodes = True
        w.node_tree.nodes['Background'].inputs['Strength'].default_value = 1.2
        sc.world = w
        sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN'))
        sun.data.energy = 3.0
        sun.rotation_euler = (math.radians(50), math.radians(10), math.radians(35))
        sc.collection.objects.link(sun)
        lo, hi = LT.bounds(LT.world_tris(near)[0])
        c = Vector(((lo + hi) / 2).tolist())
        size = float(np.linalg.norm(hi - lo)) * 1.1
        n = max(16, int(math.ceil(size / px)))
        sc.render.resolution_x = sc.render.resolution_y = n
        cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
        cam.data.type = 'ORTHO'
        cam.data.ortho_scale = n * px
        sc.collection.objects.link(cam)
        sc.camera = cam
        tiles, worst = [], (0.0, 0.0)
        for az, el in ((-35, 20), (145, 30)):
            d = Vector((math.sin(math.radians(az)) * math.cos(math.radians(el)), -math.cos(math.radians(az)) * math.cos(math.radians(el)),
                        math.sin(math.radians(el))))
            cam.location = c + d * size * 3
            cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
            a = shot(near, far, cam, os.path.join(PREVIEW, '_a.png'))
            b = shot(far, near, cam, os.path.join(PREVIEW, '_b.png'))
            diff = np.abs(a[..., :3] - b[..., :3]).mean(-1)
            worst = max(worst, (float(diff.mean()), float((diff > 0.1).mean() * 100)))
            tiles.append(np.concatenate([a, np.ones((n, 2, 4), np.float32), b], 1))
        big = np.concatenate([tiles[1], np.ones((2, tiles[0].shape[1], 4), np.float32), tiles[0]], 0)
        big = np.repeat(np.repeat(big, 4, 0), 4, 1)
        img = bpy.data.images.new('p', big.shape[1], big.shape[0])
        img.pixels[:] = big.ravel()
        img.filepath_raw = os.path.join(PREVIEW, asset + '.jpg')
        img.file_format = 'JPEG'
        img.save()
        print('z1_lod_check: %-24s %4d px across at %g m, near | far off %.4f, %.2f %% px'
              % (asset, n, dist, worst[0], worst[1]))


main()

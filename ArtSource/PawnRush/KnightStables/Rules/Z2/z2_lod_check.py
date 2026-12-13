"""Knight stables zone 2, R1072 (12-13): does a far view (ks_lod.py's <asset>/LOD/<asset>_LOD1.fbx) pop where it takes
over? Zone 3's check (z3_r1072_lod_check.py) for zone 2's models, on its own feet.

    blender -b --factory-startup --python z2_lod_check.py -- <out folder> [--dist 20]

Each zone 2 model with a LOD1 is drawn at the switch distance (LodSwitch 20 m at LOD bias 1, the nearest it can switch;
a 60 degree tall view on 1080 lines: 2.1 cm a pixel at 20 m), textured, from two sides, near (LOD0) | far (LOD1), and
the pictures compared pixel by pixel. <out>/<asset>_lod.png shows them four times enlarged.
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector

args = sys.argv[sys.argv.index('--') + 1:]
OUT = os.path.abspath(args[0])
DIST = float(args[args.index('--dist') + 1]) if '--dist' in args else 20.0
HERE = os.path.dirname(os.path.abspath(__file__))
MODELS = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', '..', 'Assets', 'Resources', 'KnightStables',
                                       'Models', 'Z2'))


def load(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    return [o for o in bpy.data.objects if o not in before and o.type == 'MESH']


def paint(objs, folder):
    pngs = {f[:-4]: os.path.join(folder, f) for f in os.listdir(folder) if f.lower().endswith('.png')}
    base = [p for k, p in pngs.items() if k.endswith('_BaseColor')]
    for o in objs:
        for m in o.data.materials:
            if m is None or m.get('lod_tex'):
                continue
            path = pngs.get(m.name) or (base[0] if base else None)
            if path is None:
                continue
            m.use_nodes = True
            nt = m.node_tree
            img = nt.nodes.new('ShaderNodeTexImage')
            img.image = bpy.data.images.load(path, check_existing=True)
            nt.nodes.active = img
            m['lod_tex'] = 1


def render(show, hide, path):
    for o in show:
        o.hide_render = False
    for o in hide:
        o.hide_render = True
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(path)
    w, h = im.size
    a = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(a)
    bpy.data.images.remove(im)
    os.remove(path)
    return a.reshape(h, w, 4)


def main():
    os.makedirs(OUT, exist_ok=True)
    px = 2 * DIST * math.tan(math.radians(30)) / 1080
    for asset in sorted(os.listdir(MODELS)):
        lod = os.path.join(MODELS, asset, 'LOD', asset + '_LOD1.fbx')
        if not os.path.isfile(lod):
            continue
        bpy.ops.wm.read_factory_settings(use_empty=True)
        near = load(os.path.join(MODELS, asset, asset + '.fbx'))
        far = load(lod)
        paint(near + far, os.path.join(MODELS, asset))
        sc = bpy.context.scene
        sc.render.engine = 'BLENDER_WORKBENCH'
        sh = sc.display.shading
        sh.light, sh.color_type, sh.show_backface_culling = 'STUDIO', 'TEXTURE', True
        sc.view_settings.view_transform = 'Standard'
        pts = [o.matrix_world @ v.co for o in near for v in o.data.vertices]
        lo = Vector([min(p[i] for p in pts) for i in range(3)])
        hi = Vector([max(p[i] for p in pts) for i in range(3)])
        c, size = (lo + hi) / 2, (hi - lo).length * 1.1
        n = max(16, int(math.ceil(size / px)))
        sc.render.resolution_x = sc.render.resolution_y = n
        cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
        cam.data.type, cam.data.ortho_scale = 'ORTHO', n * px
        sc.collection.objects.link(cam)
        sc.camera = cam
        rows, worst = [], 0.0
        for az in (40, 220):
            a = math.radians(az)
            d = Vector((math.cos(a), math.sin(a), 0.5)).normalized()
            cam.location = c + d * (size * 2)
            cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
            A = render(near, far, os.path.join(OUT, '_n.png'))
            B = render(far, near, os.path.join(OUT, '_f.png'))
            diff = np.abs(A[..., :3] - B[..., :3]).max(axis=2)
            share = float((diff > 0.1).mean())
            worst = max(worst, share)
            k = 4
            big = lambda x: np.repeat(np.repeat(x, k, 0), k, 1)
            rows.append(np.concatenate([big(A), np.ones((n * k, 8, 4), np.float32), big(B)], axis=1))
        sheet = np.concatenate(rows, axis=0)
        im = bpy.data.images.new('s', sheet.shape[1], sheet.shape[0])
        im.pixels.foreach_set(sheet.reshape(-1))
        im.filepath_raw = os.path.join(OUT, asset + '_lod.png')
        im.file_format = 'PNG'
        im.save()
        print('LODCHECK %s %d px a side, pixels over 10 %%: %.3f %%' % (asset, n, worst * 100))


main()

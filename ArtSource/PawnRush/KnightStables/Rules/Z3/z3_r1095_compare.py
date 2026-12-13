"""Knight stables zone 3, R1095 second pass (12-13): one picture per model - the sheet | the first pass | the second pass.

The user: "시트랑 비슷하게 하기 위해 한 번더 돌린다 특히 얇은 건 두툼하게 진행". The first pass's FBX and textures are read from
--first <folder> (a copy kept before the second pass: <folder>/<name>/<name>.fbx + _BaseColor.png), the second pass's from
Resources. Each model is rendered alone from the same camera; the sheet's crop is the exact concept's (KSX_6) or the asset
sheet's tile nearest to it. Writes Rules/Z3/preview/r1095_v2_<name>.png.

  blender -b --factory-startup --python z3_r1095_compare.py -- --first <folder> [--samples 32] [--only A13,A14]
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', '..'))
OUT = os.path.join(REPO, 'Assets', 'Resources', 'KnightStables', 'Models', 'Z3')
PREVIEW = os.path.join(HERE, 'preview')
KSX6 = os.path.join(REPO, 'Docs', 'PawnRush', 'ConceptArt', 'KnightStablesExact', 'KSX_6_bridge.png')
SHEET = os.path.join(REPO, 'Docs', 'PawnRush', 'ConceptArt', 'KnightStablesAssets', 'all_assets_sheet.jpg')

# name: (sheet picture, its crop x0, y0, x1, y1 from the top left; the camera: target (Blender), direction to the eye, distance)
ASSETS = {
    'Z3_A13_stall_divider': (KSX6, (470, 690, 770, 1010), (0, 0, 1.3), (1.0, -0.8, 0.45), 4.2),
    'Z3_A14_stall_lining': (KSX6, (1030, 660, 1330, 980), (8.0, 0, 0.8), (-0.35, -1.0, 0.45), 4.0),
    'Z3_A15_row_bars': (KSX6, (660, 500, 860, 1024), (0, 0, 1.5), (0.55, -1.0, 0.35), 4.6),
    'Z3_A16_fence_post': (KSX6, (660, 500, 860, 1024), (0, 0, 2.6), (0.6, -1.0, 0.3), 3.6),
    'Z3_A17_fence_end_post': (SHEET, (1200, 985, 1500, 1285), (0, 0, 2.3), (0.7, -1.0, 0.35), 5.0),
    'Z3_A18_groom_pole': (SHEET, (2100, 655, 2400, 955), (0, 0.9, 1.7), (1.0, -0.35, 0.2), 4.2),
    'Z3_A19_stall_straw': (KSX6, (800, 800, 1200, 1024), (8.5, 2.5, 0.8), (-0.5, -1.0, 0.6), 4.5),
}
SIZE = 640


def args():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    o = {'samples': '32', 'only': ''}
    for i in range(0, len(a) - 1, 2):
        o[a[i].lstrip('-')] = a[i + 1]
    return o


def read(path):
    img = bpy.data.images.load(path)
    w, h = img.size
    px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[..., :3]
    bpy.data.images.remove(img)
    return px                                               # row 0 = the bottom


def fit(px, size=SIZE):
    """Fit into size x size on white, aspect kept."""
    h, w = px.shape[:2]
    k = min(size / w, size / h)
    nw, nh = max(1, int(w * k)), max(1, int(h * k))
    ys = (np.arange(nh) / k).astype(int).clip(0, h - 1)
    xs = (np.arange(nw) / k).astype(int).clip(0, w - 1)
    out = np.ones((size, size, 3), np.float32)
    y0, x0 = (size - nh) // 2, (size - nw) // 2
    out[y0:y0 + nh, x0:x0 + nw] = px[ys][:, xs]
    return out


def crop(path, box):
    px = read(path)
    h = px.shape[0]
    x0, y0, x1, y1 = box
    return px[h - y1:h - y0, x0:x1]


def scene(samples):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    sc.view_settings.view_transform = 'Standard'
    sc.render.resolution_x = sc.render.resolution_y = SIZE
    w = bpy.data.worlds.new('W')
    w.use_nodes = True
    w.node_tree.nodes['Background'].inputs['Color'].default_value = (0.93, 0.93, 0.95, 1)
    w.node_tree.nodes['Background'].inputs['Strength'].default_value = 0.85
    sc.world = w
    sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN'))
    sun.data.energy = 3.2
    sun.data.angle = math.radians(8)
    sun.rotation_euler = (math.radians(45), math.radians(8), math.radians(150))
    sc.collection.objects.link(sun)
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    cam.data.lens = 50
    sc.collection.objects.link(cam)
    sc.camera = cam
    return sc, cam


def render(fbx, png, target, direction, dist, out, samples):
    sc, cam = scene(samples)
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=fbx)
    mat = bpy.data.materials.new('M')
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    bsdf.inputs['Roughness'].default_value = 0.7
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = bpy.data.images.load(png)
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    for o in bpy.data.objects:
        if o not in before and o.type == 'MESH':
            o.data.materials.clear()
            o.data.materials.append(mat)
    t = Vector(target)
    cam.location = t + Vector(direction).normalized() * dist
    cam.rotation_euler = (t - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = out
    bpy.ops.render.render(write_still=True)
    return read(out)


def save(name, rgb, path):
    h, w = rgb.shape[:2]
    img = bpy.data.images.new(name, w, h, alpha=False)
    img.pixels[:] = np.concatenate([np.clip(rgb, 0, 1), np.ones((h, w, 1), np.float32)], axis=2).reshape(-1)
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()


def main():
    o = args()
    first = o['first']
    only = [s for s in o['only'].split(',') if s]
    tmp = os.path.join(PREVIEW, '_tmp_render.png')
    for name, (pic, box, target, direction, dist) in ASSETS.items():
        if only and not any(name.startswith('Z3_' + s) for s in only):
            continue
        sheet = fit(crop(pic, box))
        a = render(os.path.join(first, name, name + '.fbx'), os.path.join(first, name, name + '_BaseColor.png'),
                   target, direction, dist, tmp, int(o['samples']))
        b = render(os.path.join(OUT, name, name + '.fbx'), os.path.join(OUT, name, name + '_BaseColor.png'),
                   target, direction, dist, tmp, int(o['samples']))
        gap = np.ones((SIZE, 10, 3), np.float32)
        out = os.path.join(PREVIEW, 'r1095_v2_%s.png' % name)
        save('cmp', np.concatenate([sheet, gap, a, gap, b], axis=1), out)
        print('z3_r1095_compare:', out)
    if os.path.isfile(tmp):
        os.remove(tmp)


main()

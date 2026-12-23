"""Takes a pale lining through the local 3D run (R1154). The kit first cuts the picture's white background away, and a pale inside
goes with it: the wardrobe's ivory back was missing from both models. So the lining is painted in a strong colour before the run
and given its own colour back afterwards.

    python lining.py paint <picture.png> <painted.png>       before make3d.py; needs numpy, scipy, pillow (the kit's own Python has them)
    python lining.py restore <model.glb> <out.glb>           after it; needs bpy as well

The paint is a deep teal, a hue that neither the wood nor the gold nor the crimson cloth comes near.
"""

import os
import sys
import tempfile

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

TEAL = np.array([0.13, 0.38, 0.44])
IVORY = np.array([0.886, 0.795, 0.70])
# where the lining is, as shares of the model's width, depth and height: half the width, from and to in depth, from and to in height
NICHE = (0.436, -0.46, 0.445, 0.34, 0.893)


def picture(path):
    return np.asarray(Image.open(path).convert("RGB")).astype("f4") / 255


def save(a, path):
    Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype("u1")).save(path)


def paint(source, target):
    a = picture(source)
    high, low = a.max(2), a.min(2)
    lab, _ = ndimage.label(low > 0.955)
    edge = np.unique(np.concatenate([lab[0], lab[-1], lab[:, 0], lab[:, -1]]))
    ground = ndimage.binary_dilation(np.isin(lab, edge[edge > 0]), iterations=3)  # the white around the object, not the pale inside
    saturation = (high - low) / np.maximum(high, 0.01)
    pale = ndimage.binary_opening((high > 0.40) & (saturation < 0.52) & ~ground, iterations=2)
    lab, n = ndimage.label(pale)
    size = ndimage.sum(pale, lab, range(1, n + 1))
    pale = np.isin(lab, 1 + np.flatnonzero(size > 0.0015 * pale.size))  # highlights on the gold are small
    pale = ndimage.binary_dilation(pale, iterations=2) & ~ground & (saturation < 0.6)
    if not pale.any():
        sys.exit("no pale lining in this picture")
    soft = ndimage.gaussian_filter(pale.astype("f4"), 1.2)[..., None]
    shade = a.mean(2) / np.median(a.mean(2)[pale])
    save(a * (1 - soft) + TEAL * np.clip(shade, 0.5, 1.2)[..., None] * soft, target)
    print("painted %.1f %% of the picture" % (100 * pale.mean()))


def niche(meshes, n):
    """the texels of the faces inside the niche, as a mask of n x n"""
    points = np.concatenate([np.array([o.matrix_world @ v.co for v in o.data.vertices]) for o in meshes])
    low, size = points.min(0), np.ptp(points, axis=0)
    middle = low + size / 2
    side, front, back, foot, top = NICHE
    mask = Image.new("L", (n, n), 0)
    draw = ImageDraw.Draw(mask)
    for o in meshes:
        uv = o.data.uv_layers.active.data
        turn = o.matrix_world.to_3x3()
        for p in o.data.polygons:
            x, y, z = (np.array(o.matrix_world @ p.center) - (middle[0], middle[1], low[2])) / size
            normal = turn @ p.normal
            if abs(x) < side and front < y < back and foot < z < top and normal.y < 0.4 and abs(normal.z) < 0.8:
                draw.polygon([(uv[i].uv.x * n, (1 - uv[i].uv.y) * n) for i in p.loop_indices], fill=255, outline=255)
    return ndimage.binary_dilation(np.asarray(mask) > 0, iterations=2)


def restored(a, inside):
    """the painted texels: ivory inside the niche, wood where a line of the paint shows on the outside"""
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    value = a.mean(2)
    painted = np.clip((np.minimum(g, b) - r) / np.maximum(a.max(2), 0.02) / 0.20, 0, 1)
    core = painted > 0.5
    rim = ndimage.gaussian_filter(ndimage.binary_dilation(core, iterations=3).astype("f4"), 1.0) * (r < g + 0.10)
    m = np.maximum(painted, rim)[..., None]
    wood = np.median(a[(r > g * 1.6) & (r > 0.3) & (g < 0.35)], 0)
    ivory = IVORY * np.clip(value / np.median(value[core & inside]), 0.7, 1.08)[..., None]
    plain = wood * np.clip(value / np.median(value), 0.6, 1.2)[..., None]
    print("lining %.1f %% of the texture, lines on the outside %.1f %%" % (100 * (core & inside).mean(), 100 * (core & ~inside).mean()))
    return a * (1 - m) + np.where(inside[..., None], ivory, plain) * m


def restore(source, target):
    import bpy

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=source)
    bpy.context.view_layer.update()
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    nodes = [k for m in bpy.data.materials if m.node_tree for k in m.node_tree.nodes if k.type == "TEX_IMAGE" and k.image]
    base = next(k for k in nodes if any(link.to_socket.name == "Base Color" for link in k.outputs["Color"].links))
    with tempfile.TemporaryDirectory() as folder:
        path = os.path.join(folder, "base.png")
        base.image.filepath_raw, base.image.file_format = path, "PNG"
        base.image.save()
        a = picture(path)
        path = os.path.join(folder, os.path.splitext(base.image.name)[0] + "_restored.png")
        save(restored(a, niche(meshes, a.shape[0])), path)
        base.image = bpy.data.images.load(path)
        bpy.ops.export_scene.gltf(filepath=target, export_format="GLB", export_image_format="JPEG", export_jpeg_quality=92)


if __name__ == "__main__":
    if len(sys.argv) != 4 or sys.argv[1] not in ("paint", "restore"):
        sys.exit(__doc__)
    {"paint": paint, "restore": restore}[sys.argv[1]](*sys.argv[2:])

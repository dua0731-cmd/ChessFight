"""The bird in the practice yard's evening light with the game's own grade (TutorialSunset.cs, GameLook.asset and its soft volume), as far as
Blender can: python yard.py out.jpg WxH pose/face:view ... (pose `main`: main's model as it was)."""

import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector
from PIL import Image

import work


def lin(h):
    """0xRRGGBB as linear light."""
    c = np.array([(h >> 16) & 255, (h >> 8) & 255, h & 255]) / 255
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def yard(res=(900, 900), samples=24, floor=None, azimuth=-38, elevation=26):
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    s.cycles.device = "CPU"
    s.cycles.samples = samples
    s.cycles.use_denoising = True
    s.cycles.denoiser = "OPENIMAGEDENOISE"
    s.cycles.max_bounces = 4
    s.cycles.diffuse_bounces = 2
    s.cycles.glossy_bounces = 2
    s.cycles.use_adaptive_sampling = True
    s.render.resolution_x, s.render.resolution_y = res
    s.render.resolution_percentage = 100
    s.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("yard")
    s.world = w
    w.use_nodes = True
    n = w.node_tree
    bg = n.nodes.get("Background") or n.nodes.new("ShaderNodeBackground")
    # trilight by height, as Unity blends it, a little sky glow round the horizon for the metal to reflect
    tc = n.nodes.new("ShaderNodeTexCoord")
    sep = n.nodes.new("ShaderNodeSeparateXYZ")
    r = n.nodes.new("ShaderNodeValToRGB")
    m = n.nodes.new("ShaderNodeMapRange")
    n.links.new(tc.outputs["Generated"], sep.inputs[0])
    n.links.new(sep.outputs[2], m.inputs[0])
    m.inputs[1].default_value = -1
    m.inputs[2].default_value = 1
    n.links.new(m.outputs[0], r.inputs[0])
    n.links.new(r.outputs[0], bg.inputs[0])
    bg.inputs[1].default_value = 1.0
    e = r.color_ramp
    e.elements[0].position = 0.0
    e.elements[0].color = (*lin(0x4E3E32), 1)
    e.elements[1].position = 1.0
    e.elements[1].color = (*lin(0x8C84B4), 1)
    q = e.elements.new(0.5)
    q.color = (*lin(0xD49C78), 1)
    out = n.nodes.get("World Output") or n.nodes.new("ShaderNodeOutputWorld")
    n.links.new(bg.outputs[0], out.inputs[0])
    l = bpy.data.lights.new("sun", "SUN")
    l.energy = 2.4 * math.pi
    l.angle = math.radians(1.2)
    l.color = tuple(lin(0xFFB070))
    o = bpy.data.objects.new("sun", l)
    s.collection.objects.link(o)
    a, el = math.radians(azimuth), math.radians(elevation)  # from the bird's front left, as in dy's pictures
    toward = Vector((math.sin(a) * math.cos(el), -math.cos(a) * math.cos(el), math.sin(el)))
    o.rotation_euler = (-toward).to_track_quat("-Z", "Y").to_euler()
    if floor is not None:
        me = bpy.data.meshes.new("floor")
        k = 30
        me.from_pydata([(-k, -k, floor), (k, -k, floor), (k, k, floor), (-k, k, floor)], [], [(0, 1, 2, 3)])
        mt = bpy.data.materials.new("floor")
        mt.use_nodes = True
        b = mt.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = (*lin(0xD8C8B0), 1)
        b.inputs["Roughness"].default_value = 0.6
        me.materials.append(mt)
        f = bpy.data.objects.new("floor", me)
        s.collection.objects.link(f)
    return s


def camera(eye, at, lens=50):
    s = bpy.context.scene
    c = bpy.data.cameras.get("cam") or bpy.data.cameras.new("cam")
    o = bpy.data.objects.get("cam")
    if o is None:
        o = bpy.data.objects.new("cam", c)
        s.collection.objects.link(o)
    c.lens = lens
    c.clip_end = 200
    o.location = eye
    o.rotation_euler = (Vector(at) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
    s.camera = o


def shoot():
    """Renders and returns the linear picture (h, w, 3)."""
    s = bpy.context.scene
    p = work.at(f"_shot{os.getpid()}.exr")
    s.render.filepath = p
    f = s.render.image_settings
    f.file_format = "OPEN_EXR"
    f.color_depth = "16"
    f.color_mode = "RGB"
    bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(p)
    im.colorspace_settings.name = "Non-Color"
    w, h = im.size
    a = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(a)
    bpy.data.images.remove(im)
    return a.reshape(h, w, 4)[::-1, :, :3]


# ---- URP's ACES grade (Color.hlsl, ACES.hlsl): exposure .6, contrast 4, saturation 5
R2A = np.array([[0.4397010, 0.3829780, 0.1773350], [0.0897923, 0.8134230, 0.0967616], [0.0175440, 0.1115440, 0.8707040]])
A0_1 = np.array(
    [[1.4514393161, -0.2365107469, -0.2149285693], [-0.0765537734, 1.1762296998, -0.0996759264], [0.0083161484, -0.0060324498, 0.9977163014]]
)
A1_0 = np.array([[0.6954522414, 0.1406786965, 0.1638690622], [0.0447945634, 0.8596711185, 0.0955343182], [-0.0055258826, 0.0040252103, 1.0015006723]])
Y1 = np.array([0.2722287168, 0.6740817658, 0.0536895174])
A1_XYZ = np.array(
    [[0.6624541811, 0.1340042065, 0.1561876870], [0.2722287168, 0.6740817658, 0.0536895174], [-0.0055746495, 0.0040607335, 1.0103391003]]
)
D60_65 = np.array([[0.987224, -0.00611327, 0.0159533], [-0.00759836, 1.00186, 0.00533002], [0.00307257, -0.00509595, 1.08168]])
XYZ_709 = np.array(
    [[3.2409699419, -1.5373831776, -0.4986107603], [-0.9692436363, 1.8759675015, 0.0415550574], [0.0556300797, -0.2039769589, 1.0569715142]]
)


def grade(x, exposure=0.6, contrast=4.0, saturation=5.0):
    x = np.maximum(x.astype(np.float32), 0) * 2**exposure
    a = np.maximum(x @ R2A.T, 0)
    log = np.where(a < 2**-15, (np.log2(2**-16 + a * 0.5) + 9.72) / 17.52, (np.log2(np.maximum(a, 1e-9)) + 9.72) / 17.52)
    log = (log - 0.4135884) * (1 + contrast / 100) + 0.4135884
    a = np.where(log < (9.72 - 15) / 17.52, (2 ** (log * 17.52 - 9.72) - 2**-16) * 2, 2 ** (log * 17.52 - 9.72))
    c = a @ A0_1.T
    y = (c @ Y1)[..., None]
    c = np.maximum(y + (1 + saturation / 100) * (c - y), 0)
    a = c @ A1_0.T
    # glow and the red modifier (RRT)
    mx, mn = a.max(-1), a.min(-1)
    sat = (np.maximum(mx, 1e-4) - np.maximum(mn, 1e-4)) / np.maximum(mx, 1e-2)
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    chroma = np.sqrt(np.maximum(b * (b - g) + g * (g - r) + r * (r - b), 0))
    yc = (b + g + r + 1.75 * chroma) / 3
    t = np.clip(1 - np.abs((sat - 0.4) / 0.2 * 0.5), 0, 1)
    sig = np.where(True, 0.5 * (1 + np.sign(sat - 0.4) * (1 - (1 - np.abs(np.clip((sat - 0.4) / 0.2, -1, 1))) ** 2)), 0)
    gg = 0.05 * sig
    added = np.where(yc <= 2 / 3 * 0.08, gg, np.where(yc >= 0.16, 0, gg * (0.08 / np.maximum(yc, 1e-6) - 0.5)))
    a = a * (1 + added[..., None])
    hue = np.degrees(np.arctan2(np.sqrt(3) * (a[..., 1] - a[..., 2]), 2 * a[..., 0] - a[..., 1] - a[..., 2]))
    hue = np.where(hue < -180, hue + 360, hue)
    hw = np.clip(1 - np.abs(2 * hue / 135), 0, 1)
    hw = hw * hw * (3 - 2 * hw)
    hw = hw * hw
    a = np.stack([a[..., 0] + hw * sat * (0.03 - a[..., 0]) * (1 - 0.82), a[..., 1], a[..., 2]], -1)
    c = np.maximum(a @ A0_1.T, 0)
    y = (c @ Y1)[..., None]
    c = y + 0.96 * (c - y)
    p = (c * (278.5085 * c + 10.7772)) / (c * (293.6045 * c + 88.7122) + 80.6889)
    X = p @ A1_XYZ.T
    Yv = np.clip(X[..., 1], 0, 65504)
    s = X.sum(-1)
    s = np.maximum(s, 1e-10)
    cx, cy = X[..., 0] / s, X[..., 1] / s
    Y2 = Yv**0.9811
    X = np.stack([cx * Y2 / np.maximum(cy, 1e-5), Y2, (1 - cx - cy) * Y2 / np.maximum(cy, 1e-5)], -1)
    XYZ_A1 = np.linalg.inv(A1_XYZ)
    p = X @ XYZ_A1.T
    y = (p @ Y1)[..., None]
    p = y + 0.93 * (p - y)
    o = np.clip(p @ A1_XYZ.T @ D60_65.T @ XYZ_709.T, 0, 1)
    o = np.where(o <= 0.0031308, o * 12.92, 1.055 * o ** (1 / 2.4) - 0.055)
    return (o * 255 + 0.5).astype(np.uint8)


HEAD = np.array((0, -0.80, 0.42))
VIEWS = {
    "cf": (HEAD + (0, -3.9, 0.10), HEAD + (0, 0, 0.02), 96),
    "cq": (HEAD + (-2.15, -3.1, 0.50), HEAD + (0, 0, 0.02), 96),
    "cql": (HEAD + (2.15, -3.1, 0.50), HEAD + (0, 0, 0.02), 96),
    "cs": (HEAD + (3.8, -0.4, 0.25), HEAD + (0, -0.1, 0.02), 96),
    "hero": ((3.6, -4.6, 1.5), (0.1, -0.1, 0.1), 50),
    "heroR": ((-3.6, -4.6, 1.2), (0.1, -0.1, 0.1), 50),
    "far": ((5.6, -6.6, 1.0), (0.1, -0.1, 0.15), 50),
    "below": ((3.4, -5.2, -1.6), (0.1, -0.1, 0.1), 48),
    "back": ((4.2, 5.2, 2.2), (0.1, 0.0, 0.1), 50),
}


def main():
    import pictures as P

    out, size, items = sys.argv[1], tuple(int(x) for x in sys.argv[2].split("x")), sys.argv[3:]
    P.reset()
    v, f, uv, nn, _, _, W = P.load()
    now, before, old = P.material(), P.material(work.SOURCE), np.load(work.at("v2.npz"))
    yard(size, 28, floor=-2.2)
    shots, last, o = [], None, None
    for it in items:
        pose, view = it.split(":")
        if pose != last:
            if o:
                bpy.data.objects.remove(o)
            if pose == "main":
                o = P.show(old["v"], old["f"], old["uv"], old["nn"], [before])
            else:
                v2, n2 = P.bend(v, f, nn, W, *P.posed(pose))
                o = P.show(v2, f, uv, n2, [now])
            last = pose
        camera(*VIEWS[view])
        shots.append(Image.fromarray(grade(shoot())))
    P.board(shots, min(2, len(shots)), out)


if __name__ == "__main__":
    main()

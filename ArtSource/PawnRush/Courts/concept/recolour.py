# The castle in front in another map's colours, on a finished picture: only its stone, its white trims and its roofs change, every
# shape stays (the user, 2027-01-01: the castle is the same building in every map, only its colours differ).
#   python recolour.py ids 1-2 side ids.png                       what is castle stone / trim / roof, in the grey box's own view (needs bpy)
#   python recolour.py paint picture.jpg ids.png 1-2 out.jpg      the picture in that map's colours (needs numpy, scipy, Pillow)
# A last "x0,y0,x1,y1" names a box where the picture has a stone wall but the grey box a roof; S12x: 1256,0,1452,110.
import sys

# wall, trim, roof (sRGB). The walls start from each map's own castle stone in the game; the game's roofs are blue in every map,
# so the red and the slate are new choices.
COLOURS = {
    "1-1": ((245, 206, 199), (251, 237, 229), (52, 92, 178)),
    "1-2": ((238, 198, 164), (245, 237, 231), (162, 66, 56)),
    "1-5": ((212, 215, 222), (237, 237, 236), (84, 97, 121)),
}
# stone in violet shade is evened out first by this much, or a warm colour turns it red
EVEN = {"1-2": .85}
SIZE = (1672, 941)


def ids(place, view, out):
    import importlib
    import bpy
    import greybox as g
    g.scene(place)
    style = importlib.import_module({"1-1": "c11_garden", "1-2": "c12_yard", "1-5": "c15_rampart"}[place]).STYLE
    colours = {"wall": (1, 0, 0), "trim": (1, .5, 0), "roof": (0, 0, 1), "other": (0, 1, 1),
               "side": (0, 1, 0), "side roof": (1, 0, 1), "floor": (.5, .5, .5), "rest": (0, 0, 0)}
    made = {}
    for k, c in colours.items():
        m = bpy.data.materials.new(k)
        m.use_nodes = True
        n = m.node_tree
        n.nodes.clear()
        e, o = n.nodes.new("ShaderNodeEmission"), n.nodes.new("ShaderNodeOutputMaterial")
        e.inputs[0].default_value = (*[((v + .055) / 1.055) ** 2.4 if v > .04 else 0 for v in c], 1)
        n.links.new(e.outputs[0], o.inputs[0])
        made[k] = m
    trims = {style.trim, style.plinth, style.band, style.accent, style.field, style.apron}
    for o in bpy.context.scene.objects:
        if o.type != "MESH":
            continue
        castle = o.name.startswith("PF_")
        for i, m in enumerate(o.data.materials):
            n = m.name.split(".")[0] if m else ""
            if o.name in ("Floor", "Runner"):
                k = "floor"
            elif o.name in ("Players", "Pennants"):
                k = "rest"
            elif n == style.roof:
                k = "roof" if castle else "side roof"
            elif n == style.wall:
                k = "wall" if castle else "side"
            elif n in trims:
                k = "trim" if castle else "side"
            else:
                k = "other" if castle else "rest"
            o.data.materials[i] = made[k]
    s = bpy.context.scene
    s.world = bpy.data.worlds.new("White")
    s.world.use_nodes = True
    s.world.node_tree.nodes["Background"].inputs[0].default_value = (1, 1, 1, 1)
    s.render.engine, s.cycles.device, s.cycles.use_denoising = "CYCLES", "CPU", False
    s.cycles.max_bounces, s.cycles.pixel_filter_type, s.cycles.filter_width = 0, "BOX", .01
    s.view_settings.view_transform, s.render.image_settings.file_format = "Standard", "PNG"
    g.shoot(view, out, *SIZE, 1)


def paint(picture, id_picture, place, out, box=None):
    import numpy as np
    from PIL import Image, ImageFilter
    from scipy.ndimage import label

    to_lin = lambda c: np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
    to_srgb = lambda c: np.where(c <= .0031308, c * 12.92, 1.055 * np.clip(c, 0, None) ** (1 / 2.4) - .055)
    M = np.array([[.4124564, .3575761, .1804375], [.2126729, .7151522, .0721750], [.0193339, .1191920, .9503041]])
    W = M.sum(1)
    LUMA = np.array([.2126, .7152, .0722])

    def lab(c):
        x = to_lin(c) @ M.T / W
        f = np.where(x > .008856, np.cbrt(x), 7.787 * x + 16 / 116)
        return np.stack([116 * f[..., 1] - 16, 500 * (f[..., 0] - f[..., 1]), 200 * (f[..., 1] - f[..., 2])], -1)

    def rgb(c):
        y = (c[..., 0] + 16) / 116
        f = np.stack([y + c[..., 1] / 500, y, y - c[..., 2] / 200], -1)
        x = np.where(f ** 3 > .008856, f ** 3, (f - 16 / 116) / 7.787) * W
        return np.clip(to_srgb(np.clip(x @ np.linalg.inv(M).T, 0, 1)), 0, 1)

    image = lambda m: Image.fromarray((np.clip(m, 0, 1) * 255).astype("uint8"))
    grow = lambda m, r: np.asarray(image(m).filter(ImageFilter.MaxFilter(2 * r + 1) if r > 0 else ImageFilter.MinFilter(1 - 2 * r)), float) / 255
    soft = lambda m, r: np.asarray(image(m).filter(ImageFilter.GaussianBlur(r)), float) / 255

    def step(v, lo, hi):
        t = np.clip((v - lo) / (hi - lo), 0, 1)
        return t * t * (3 - 2 * t)

    P = np.asarray(Image.open(picture).convert("RGB").resize(SIZE, Image.LANCZOS), float) / 255
    L = lab(P)
    light, C, h = L[..., 0], np.hypot(L[..., 1], L[..., 2]), np.degrees(np.arctan2(L[..., 2], L[..., 1])) % 360

    # what the grey box has there
    I = np.asarray(Image.open(id_picture).convert("RGB").resize(SIZE, Image.NEAREST), float)
    r, g, b = (I[..., i] > 90 for i in range(3))
    roof, wall, trim = (b & ~r & ~g).astype(float), (r & ~g & ~b).astype(float), (r & g & ~b).astype(float)
    side = ((g & ~r & ~b) | (r & b & ~g)).astype(float)
    floor = (np.abs(I - 128).max(-1) < 12).astype(float)

    # the open sky: sky-coloured and joined to the sky of the grey box (a blue gloss on a roof is an island)
    skyish = step(light, 47, 54) * step(C, 34, 42) * (h > 246) * (h < 293)
    parts, n = label(skyish > .35)
    far = grow((I.min(-1) > 200).astype(float), -6) > .5
    hit, size = np.bincount(parts[far], minlength=n + 1), np.bincount(parts.ravel(), minlength=n + 1)
    good = (hit > .25 * size) & (size > 60)
    good[0] = False
    sky = soft(good[parts].astype(float), .7)

    # the painted roofs: bluer and darker than the sky, near the grey box's roofs, without their gold
    blue = step(h, 235, 255) * (1 - step(h, 305, 318)) * step(C, 14, 24) * (1 - step(light, 62, 70))
    R = np.maximum(grow(grow(roof, 3), -10), grow(roof, 16) * blue)
    R = soft(grow(grow(R, 2), -2), .6) * (1 - np.clip(sky * 1.6, 0, 1))
    R = R * (1 - step(h, 55, 68) * (1 - step(h, 100, 110)) * step(C, 34, 46))
    R = R * np.maximum(blue, np.maximum(step(C, 13, 21) * (h > 200) * (h < 325), 1 - step(light, 16, 24)))

    # the painted stone: pale, near the grey box's walls, neither sky nor glass nor floor nor the map's own sides
    pale = (1 - step(C, 24, 33)) * step(light, 26, 40)
    glass = ((h > 225) & (h < 300)) * step(C, 12, 20) * step(light, 45, 60)
    S = grow(np.maximum(wall, trim), 9) * pale * (1 - glass) * (1 - soft(R, 1)) * (1 - soft(grow(floor, -1), 1.5)) * (1 - soft(side, 1.5))

    here = np.zeros(S.shape)
    if box:
        x0, y0, x1, y1 = box
        here[y0:y1, x0:x1] = 1
        here = soft(here * (1 - step(C, 24, 34)) * step(light, 34, 46), .8)
        S, R = np.maximum(S, here), R * (1 - here)

    to_wall, to_trim, to_roof = (np.array(c) / 255. for c in COLOURS[place])
    now = to_lin(np.median(P[(S > .8) & (light > 80)], axis=0))               # the lit stone as painted
    t = soft(trim, 3)[..., None]
    k = to_lin(to_wall) / now * (1 - t) + to_lin(to_trim) / now * t
    violet = np.maximum(step(h, 285, 305) * step(C, 5, 9) * EVEN.get(place, 0.), here * .92)[..., None]
    even = (to_lin(P) @ LUMA)[..., None] * now / (now @ LUMA)
    stone = to_srgb(np.clip((to_lin(P) * (1 - violet) + even * violet) * k, 0, 1))
    Q = P * (1 - S[..., None]) + stone * S[..., None]

    A = lab(to_roof[None, None])[0, 0]
    hue = np.arctan2(A[2], A[1])
    mid = np.median(L[R > .9], axis=0)
    c = np.clip(C / np.hypot(mid[1], mid[2]), 0, 1.35) * np.hypot(A[1], A[2])
    tiles = rgb(np.stack([np.clip(light - mid[0] + A[0], 0, 100), c * np.cos(hue), c * np.sin(hue)], -1))
    Q = Q * (1 - R[..., None]) + tiles * R[..., None]
    Image.fromarray((Q.clip(0, 1) * 255 + .5).astype("uint8")).save(out, quality=93)


if __name__ == "__main__":
    if sys.argv[1] == "ids":
        ids(*sys.argv[2:5])
    else:
        paint(*sys.argv[2:6], box=[int(v) for v in sys.argv[6].split(",")] if len(sys.argv) > 6 else None)

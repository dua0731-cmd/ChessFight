"""Royal jewel workshop: the tiles the twelve T1 swatches do not hold (R1123 modelling, 2026-12-22).

    blender -b --factory-startup --python jw_extra_textures.py

jw_textures.py (another chat's, the user's "T1e로 굽기 시작") is not touched: these go beside it in textures/library with
their own jw_extra.json. Colours are read off the asset sheets A03 - A06. Same layout: _Albedo.png (alpha = smoothness),
_Normal.png (OpenGL +Y). Kinds:
  - gem cuts (amethyst, sapphire, emerald, diamond, rose, aqua): JW_Ruby's own facets through another stone's colour ramp;
  - raw crystal (rose, amethyst, aqua, clear, citrine): JW_Crystal's own cracks through one stone's ramp;
  - bright saw steel: JW_Steel's brushing without its blue; belt leather, wool and the sieve's woven wire: drawn.
"""
import json, os
import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
LIB = os.path.join(HERE, "textures", "library")
N = 1024


def load(name):
    im = bpy.data.images.load(os.path.join(LIB, name))
    im.alpha_mode = "CHANNEL_PACKED"
    im.colorspace_settings.name = "Non-Color"
    w, h = im.size
    a = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(a)
    bpy.data.images.remove(im)
    return a.reshape(h, w, 4)


def save(name, a):
    h, w = a.shape[:2]
    im = bpy.data.images.new(name, w, h, alpha=True)
    im.alpha_mode = "CHANNEL_PACKED"
    im.colorspace_settings.name = "Non-Color"
    im.pixels.foreach_set(np.ascontiguousarray(np.clip(a, 0, 1).astype(np.float32)).ravel())
    im.filepath_raw = os.path.join(LIB, name)
    im.file_format = "PNG"
    im.save()
    bpy.data.images.remove(im)


def hexc(h):
    return np.array([int(h[i:i + 2], 16) / 255.0 for i in (1, 3, 5)], np.float32)


def ramp(l, stops):
    at = [s[0] for s in stops]
    cols = np.stack([hexc(s[1]) for s in stops])
    return np.stack([np.interp(l, at, cols[:, c]) for c in range(3)], -1)


def rank(l):
    """0..1 by brightness order: the ramp's stops are then shares of the area, whatever the source's own contrast."""
    lo, hi = np.percentile(l, 1), np.percentile(l, 99)
    x = np.clip((l - lo) / (hi - lo), 0, 1)
    hist, edges = np.histogram(x, 256, (0, 1))
    c = np.cumsum(hist) / x.size
    return .55 * np.interp(x, edges[1:], c) + .45 * x


def noise(n, cells, seed):
    """Tiling value noise."""
    r = np.random.default_rng(seed).random((cells, cells)).astype(np.float32)
    t = np.arange(n) / n * cells
    i = t.astype(int)
    f = t - i
    f = f * f * (3 - 2 * f)
    a, b = r[i % cells], r[(i + 1) % cells]
    rows = a * (1 - f)[:, None] + b * f[:, None]
    c, d = rows[:, i % cells], rows[:, (i + 1) % cells]
    return c * (1 - f)[None] + d * f[None]


def normal(h, strength):
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * strength
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * strength
    v = np.stack([-dx, -dy, np.ones_like(h)], -1)
    v /= np.linalg.norm(v, axis=-1, keepdims=True)
    return np.concatenate([v * .5 + .5, np.ones(h.shape + (1,), np.float32)], -1)


LUM = np.array([.299, .587, .114], np.float32)
info = {}


def put(name, rgb, smooth, nrm, tile, metal=0.0, cutout=False, source=""):
    a = np.concatenate([rgb, np.broadcast_to(np.asarray(smooth, np.float32), rgb.shape[:2])[..., None]], -1)
    save(name + "_Albedo.png", a)
    save(name + "_Normal.png", nrm)
    m = rgb.reshape(-1, 3).mean(0)
    info[name] = dict(tile=tile, metallic=metal, smoothness=float(np.mean(smooth)), size=rgb.shape[0], cutout=cutout,
                      mean="#%02X%02X%02X" % tuple(int(round(float(c) * 255)) for c in m), source=source)


ruby, rubyn = load("JW_Ruby_Albedo.png"), load("JW_Ruby_Normal.png")
l = rank(ruby[..., :3] @ LUM)
for name, stops in {
    "JW_Amethyst": [(0, "#33085C"), (.35, "#5F1C97"), (.7, "#8E3FC4"), (.93, "#C58AE8"), (1, "#F0DBFA")],
    "JW_Sapphire": [(0, "#0A1C52"), (.35, "#173C8E"), (.7, "#2F62BE"), (.93, "#7FA9E6"), (1, "#E0ECFC")],
    "JW_Emerald": [(0, "#04381F"), (.35, "#0B6239"), (.7, "#1F9058"), (.93, "#74CFA0"), (1, "#DDF7E8")],
    "JW_Diamond": [(0, "#8F98A6"), (.3, "#C3CBD6"), (.7, "#E9EEF4"), (.93, "#FBFDFF"), (1, "#FFFFFF")],
    "JW_RoseGem": [(0, "#A03A60"), (.35, "#D06C8E"), (.7, "#EE9DB6"), (.93, "#FBD0DC"), (1, "#FFF2F6")],
    "JW_AquaGem": [(0, "#1D7C92"), (.35, "#46A9BE"), (.7, "#86D0DD"), (.93, "#C6EEF3"), (1, "#F2FDFF")],
    "JW_Prism": [(0, "#A9C2D8"), (.3, "#CFE0EE"), (.7, "#EAF3FA"), (.93, "#FAFDFF"), (1, "#FFFFFF")],
}.items():
    put(name, ramp(l, stops), ruby[..., 3], rubyn, .8, source="JW_Ruby's facets, sheet A05 / A06 colours")

cry, cryn = load("JW_Crystal_Albedo.png"), load("JW_Crystal_Normal.png")
l = rank(cry[..., :3] @ LUM)
for name, stops in {
    "JW_RawRose": [(0, "#C07388"), (.3, "#DFA0B0"), (.7, "#F0C4CC"), (.95, "#FBE6E8"), (1, "#FFF7F6")],
    "JW_RawAmethyst": [(0, "#4B2A6E"), (.3, "#6E459A"), (.7, "#9A74C2"), (.95, "#CDB3E4"), (1, "#F1E6FA")],
    "JW_RawAqua": [(0, "#5E9DA0"), (.3, "#8FC4C3"), (.7, "#B6DEDA"), (.95, "#E0F3EF"), (1, "#F8FFFD")],
    "JW_RawClear": [(0, "#A9AFBC"), (.3, "#CFD3DC"), (.7, "#E8EAEF"), (.95, "#F8F9FB"), (1, "#FFFFFF")],
    "JW_RawCitrine": [(0, "#B9832E"), (.3, "#D9A84C"), (.7, "#EDCB82"), (.95, "#FAEBC2"), (1, "#FFFBEF")],
}.items():
    put(name, ramp(l, stops), cry[..., 3], cryn, 1.6, source="JW_Crystal's cracks, sheet A03 / A04 colours")

st, stn = load("JW_Steel_Albedo.png"), load("JW_Steel_Normal.png")
g = st[..., :3] @ LUM
g = (g - g.mean()) * .55 + .66
put("JW_SawSteel", np.stack([g * .99, g, g * 1.02], -1), .68, stn, .8, .95, source="JW_Steel's brushing, A04's blade grey")

h = .5 * noise(N, 24, 1) + .3 * noise(N, 64, 2) + .2 * noise(N, 180, 3)
put("JW_Wool", np.clip(ramp(h, [(0, "#CFC2A8"), (.45, "#EFE7D6"), (1, "#FCF8EE")]), 0, 1), .05, normal(h, 9), .5, source="A05's wool pad")
h = .6 * noise(N, 40, 4) + .4 * noise(N, 160, 5)
put("JW_Belt", ramp(h, [(0, "#6E4526"), (.5, "#8C5C34"), (1, "#A9764A")]), .35, normal(h, 5), .6, source="drive belts' leather")

# woven wire: eight wires to the tile, over and under; alpha is smoothness, the cut-out goes in _Mask (Unity: alpha clip)
k = 8
yy, xx = np.mgrid[0:N, 0:N] / N * k
fx, fy = xx % 1 - .5, yy % 1 - .5
sx, sy = np.where(np.floor(xx) % 2 == 0, 1, -1), np.where(np.floor(yy) % 2 == 0, 1, -1)
r = .17
wy = np.where(np.abs(fx) < r, np.sqrt(np.clip(r * r - fx ** 2, 0, None)) + .10 * np.cos(np.pi * (yy - .5)) * sx, -1)
wx = np.where(np.abs(fy) < r, np.sqrt(np.clip(r * r - fy ** 2, 0, None)) - .10 * np.cos(np.pi * (xx - .5)) * sy, -1)
h = np.maximum(wx, wy)
mask = h > -.5
hh = np.where(mask, h, -.12)
rgb = ramp(np.clip((hh + .12) / .42, 0, 1), [(0, "#6B6250"), (.5, "#A89F8A"), (1, "#DAD3C0")])
put("JW_Mesh", rgb, .55, normal(hh, 14), .4, .8, True, "A03's sieve net")
m = np.repeat(mask[..., None], 4, -1).astype(np.float32)
m[..., 3] = 1
save("JW_Mesh_Mask.png", m)

json.dump(info, open(os.path.join(LIB, "jw_extra.json"), "w", encoding="utf-8"), indent=1)
print("extra tiles:", ", ".join(info))

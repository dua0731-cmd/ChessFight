"""Royal kitchen K2 (rk-mid, R1097, 2026-12-13): the food's own materials - painted like the sheets (A05 leeks, A06 soup,
A09 ham, garlic, herbs, lavender, onions, cabbage, bread, flour) instead of rk_kit's one flat "food" colour. The user
asked for it in rk-mid's session (12-13: "음식 재질 살려서 시트처럼 다시 만들어").

    blender -b --factory-startup --python rk_k2_food.py          # writes textures/k2_food/*.png

rk_kit.py is the main chat's and stays unchanged: register() adds the "RK | k2 ..." slots to rk_kit.SLOTS in this Blender
process only (their flat colour is the fallback), and apply() gives each such material its albedo and normal map.
For Unity later: the main chat's rk_unity_materials.py does not know these slots yet (RESULTS.md says so).

Two kinds of texture:
  - "own UVs": a picture made for one shape's own unwrap - u round the shape (0 .. 1), v along it (0 at its foot): the
    onion's stripes, the garlic's veins, the cabbage's and the herbs' leaf veins, the bread's crust, the leek's white to
    green; or a disc picture laid flat on a cut face (the ham's cut, the leek slice). rk_k2_common.Mesh.lathe_uv makes
    those UVs.
  - "tile": a picture repeating every `tile` metres on rk_kit's metre UVs (ham skin, lavender, crumb, flour, soup,
    the leek's skin on the whole leeks).
"""
import math, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "textures", "k2_food")
N = 512

# key: (file name, fallback colour hex, roughness, tile metres or None (own UVs), normal strength)
FOOD = {
    "k2 ham skin": ("RK_K2_HamSkin", "#B0622C", .34, 1.1, .7),
    "k2 ham cut": ("RK_K2_HamCut", "#A23B35", .5, None, .5),
    "k2 onion": ("RK_K2_Onion", "#C8873A", .38, None, .6),
    "k2 garlic": ("RK_K2_Garlic", "#EEE5D2", .55, None, .5),
    "k2 cabbage": ("RK_K2_Cabbage", "#9CC25E", .68, None, .7),
    "k2 herb leaf": ("RK_K2_HerbLeaf", "#7C8C48", .75, None, .6),
    "k2 lavender": ("RK_K2_Lavender", "#7F6B9E", .8, .5, 1.0),
    "k2 crust": ("RK_K2_Crust", "#C98942", .6, None, .8),
    "k2 crumb": ("RK_K2_Crumb", "#E8C88E", .85, .6, .5),
    "k2 flour": ("RK_K2_Flour", "#F3EDE2", .95, .8, .4),
    "k2 soup": ("RK_K2_Soup", "#B5652E", .18, 2.4, .5),
    "k2 leek": ("RK_K2_Leek", "#C9DE9A", .5, None, .5),
    "k2 leek skin": ("RK_K2_LeekSkin", "#6E9A3A", .5, .7, .5),
    "k2 leek white": ("RK_K2_LeekWhite", "#D3E3A6", .5, .7, .5),
    "k2 leek cut": ("RK_K2_LeekCut", "#DDE8B8", .45, None, .5),
    # 12-13 second pass ("과일 전체 재질과 시트처럼 모양을 한 번 더 다듬어", "바구니 텍스쳐가 시트랑 달라"): A09's
    # golden wicker, the cabbage's wrapping and outer leaves, the cane of the rims, handles, braids and root tufts
    "k2 wicker": ("RK_K2_Wicker", "#C99A55", .7, None, 1.0),
    "k2 cane": ("RK_K2_Cane", "#C8984F", .65, .45, .6),
    "k2 cabbage leaf": ("RK_K2_CabbageLeaf", "#B4D27A", .68, None, .8),
    "k2 cabbage outer": ("RK_K2_CabbageOuter", "#5E8C45", .7, None, .8),
}

# A09's basket weave, shared by the wicker picture and the basket's wall (rk_k2_props.basket): STAKES upright canes
# round it, ROWS weavers up it, each weaver over one stake and under the next, the rows staggered.
STAKES, ROWS = 26, 8


def weave(uf, vf):
    """Heights 0 .. 1 of the weaver and of the stake at (uf round, vf up), both 0 .. 1 (numpy arrays or floats)."""
    x, y = np.asarray(uf) * STAKES, np.asarray(vf) * ROWS
    k = np.floor(y)
    fv = y - k
    fu = x - np.floor(x)
    s = np.floor(x)
    row = np.sin(np.pi * np.clip((fv - .07) / .86, 0, 1)) ** .6
    d = np.abs(np.mod(x - .5 + k, 2.0) - 1.0)              # how far (in stakes) from the stake it dives behind
    hw = row * np.clip((d - .2) / .3, 0, 1) ** .6          # long flat over-runs, short dives
    st = np.clip(1 - np.abs(fu - .5) / .16, 0, 1) ** .5
    hs = st * (.45 - .4 * np.cos(np.pi * (s + y - .5)))
    return hw, hs


def key(name):
    return "RK | " + name


def register():
    """The food slots in rk_kit.SLOTS (this process only): rk_kit.slot() then makes their materials."""
    import rk_kit as k
    for name, (lib, hexc, rough, tile, nstr) in FOOD.items():
        k.SLOTS.setdefault(key(name), (lib, k._lin(hexc), 0.0, rough))


# ------------------------------------------------------------------ painting

def _hex(h):
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)], np.float32)


def fbm(rng, beta=2.0, n=N, aniso=(1.0, 1.0)):
    """Tileable noise 0..1: white noise filtered 1 / f^beta (aniso stretches it along x / y)."""
    f = np.fft.fftfreq(n)
    fx, fy = np.meshgrid(f * aniso[0], f * aniso[1])
    r = np.sqrt(fx * fx + fy * fy)
    r[0, 0] = 1.0
    spec = (rng.normal(size=(n, n)) + 1j * rng.normal(size=(n, n))) / r ** beta
    spec[0, 0] = 0
    a = np.real(np.fft.ifft2(spec))
    a = (a - a.min()) / (a.max() - a.min())
    return a.astype(np.float32)


def mix(a, b, t):
    t = np.clip(t, 0, 1)[..., None]
    return a * (1 - t) + b * t


def grid(n=N):
    v, u = np.meshgrid((np.arange(n) + .5) / n, (np.arange(n) + .5) / n, indexing="ij")
    return u.astype(np.float32), v.astype(np.float32)   # u across (x), v up (y): rows are v


def line(d, w):
    """1 on a line (d the distance to it), soft over w."""
    return np.clip(1 - np.abs(d) / w, 0, 1)


def ham_skin(rng):
    a, b, c = fbm(rng, 1.9), fbm(rng, 2.6), fbm(rng, 1.2)
    col = mix(_hex("#7A3516"), _hex("#C9783A"), a * 1.3 - .1)
    col = mix(col, _hex("#E4A060"), (b - .62) * 5)        # glossy lighter blotches
    col = mix(col, _hex("#5A2410"), (.18 - c) * 6)        # dark crisp spots
    h = a * .5 + b * .35 - (c < .18) * .2
    return col, h


def ham_cut(rng):
    u, v = grid()
    x, y = u - .5, v - .5
    r = np.sqrt(x * x + y * y) * 2
    ang = np.arctan2(y, x)
    n1, n2 = fbm(rng, 2.0), fbm(rng, 1.4)
    meat = mix(_hex("#8A2B2A"), _hex("#BC4A44"), n1 * 1.4 - .2)
    # muscle seams: a few pale curving lines from the bone outwards
    seam = np.zeros_like(r)
    for k in range(5):
        a0 = k * 1.3 + rng.uniform(-.3, .3)
        d = np.sin(ang - a0 + (n2 - .5) * 1.6 + r * 1.2)
        seam = np.maximum(seam, line(d, .05) * (r > .2) * (r < .86))
    marb = line(n2 - .5, .015) * .8 + line(fbm(rng, 1.6) - .55, .01) * .6
    col = mix(meat, _hex("#EAD0BC"), np.maximum(seam * .9, marb))
    col = mix(col, _hex("#EBD6AC"), (r - .84) * 40)       # the fat rind
    col = mix(col, _hex("#C07A3A"), (r - .955) * 40)      # the skin's edge
    # the bone, off centre
    bx, by = x - .1, y + .05
    br = np.sqrt(bx * bx + by * by)
    col = mix(col, _hex("#F0E5CC"), (.075 - br) * 60)
    col = mix(col, _hex("#C9955E"), (.04 - br) * 60)
    h = .5 + (r > .84) * .15 - seam * .15 - (br < .04) * .3
    return col, h


def onion(rng):
    """A09's onion, root (v 0) to neck (v 1): warm gold, brighter and glossy round its belly, many fine lines from root
    to neck (thin light ones, fainter dark ones), the neck's dry papery brown, the root's pale scar."""
    u, v = grid()
    n1 = fbm(rng, 2.2, aniso=(1.0, .2))
    n2 = fbm(rng, 1.7)
    belly = np.exp(-((v - .42) / .22) ** 2)
    col = mix(_hex("#A65C22"), _hex("#D98C3C"), belly * 1.2 + (n2 - .5) * .5)
    col = mix(col, _hex("#F0B45E"), (n2 - .6) * 3 * belly)          # the glossy lighter skin
    s = np.sin((u * 44 + (n1 - .5) * 2.5) * 2 * np.pi)
    col = mix(col, _hex("#F4CE88"), np.clip((s - .86) * 7, 0, 1) * .55)
    col = mix(col, _hex("#8E4E1E"), np.clip((-.9 - s) * 10, 0, 1) * .35)
    col = mix(col, _hex("#B07A42"), (v - .8) * 5)                 # the dry neck
    col = mix(col, _hex("#7E5531"), (v - .93) * 14)
    col = mix(col, _hex("#D9C29A"), (.06 - v) * 30)               # the root's pale end
    h = .5 + s * .04 + n2 * .1
    return col, h


def garlic(rng):
    u, v = grid()
    n1 = fbm(rng, 2.4, aniso=(1.0, .3))
    s = np.sin((u * 8 + (n1 - .5)) * 2 * np.pi)
    col = mix(_hex("#F2EADA"), _hex("#E2D5BB"), (n1 - .3) * 1.2)
    col = mix(col, _hex("#B88C9F"), (s - .9) * 7 * np.clip(1 - v * 1.2, 0, 1))   # faint purple veins
    col = mix(col, _hex("#D3C3A2"), line((u * 8) % 1 - .5, .5) ** 6 * .0 + (np.abs(((u * 8) % 1) - .5) < .02) * .7)
    col = mix(col, _hex("#C9B48A"), (v - .82) * 8)        # the neck
    h = .5 + s * .05
    return col, h


def cabbage(rng):
    u, v = grid()
    n1 = fbm(rng, 2.0)
    col = mix(_hex("#86B14A"), _hex("#AACD68"), n1 * 1.2)
    col = mix(col, _hex("#C9E08E"), (v - .8) * 3)          # the heart pale on top
    f = (u * 6) % 1 - .5
    mid = line(f, .02)
    side = line(np.sin((v * 9 - np.abs(f) * 6) * 2 * np.pi), .12) * (np.abs(f) < .45)
    col = mix(col, _hex("#E3EEBD"), np.maximum(mid, side * .55))
    h = .5 + mid * .3 + side * .15 + n1 * .1
    return col, h


def herb_leaf(rng):
    u, v = grid()
    n1 = fbm(rng, 2.0)
    col = mix(_hex("#6A7A3C"), _hex("#8E9E58"), n1 * 1.3)
    col = mix(col, _hex("#55632F"), (n1 - .75) * 5)        # dry darker patches
    f = (u * 2) % 1 - .5                                   # the midrib on each face (u .25 / .75)
    mid = line(np.abs(f) - .25, .02)
    side = line(np.sin((v * 7 - np.abs(np.abs(f) - .25) * 10) * 2 * np.pi), .1) * (np.abs(np.abs(f) - .25) < .22)
    col = mix(col, _hex("#B9C189"), np.maximum(mid, side * .45))
    h = .5 + mid * .3 + side * .1
    return col, h


def lavender(rng):
    u, v = grid()
    n1 = fbm(rng, 1.0)
    col = mix(_hex("#6B5A8A"), _hex("#9C88BC"), n1 * 1.3)
    # florets: bright dots
    dots = np.zeros_like(u)
    for _ in range(700):
        cx, cy, rr = rng.uniform(0, 1), rng.uniform(0, 1), rng.uniform(.006, .014)
        dx = (u - cx + .5) % 1 - .5
        dy = (v - cy + .5) % 1 - .5
        dots = np.maximum(dots, np.clip(1 - np.sqrt(dx * dx + dy * dy) / rr, 0, 1))
    col = mix(col, _hex("#C3B2DB"), dots * 1.4)
    col = mix(col, _hex("#4A3D63"), (.25 - n1) * 4)
    return col, .4 + dots * .5 + n1 * .1


def score(uf, vf):
    """A09's loaf: its one long slash, a little across the loaf (u round it, v end to end, both 0 .. 1), on u .75.
    Returns x - across the slash, -1 .. 1 inside it - and its half width (0 past its ends); the loaf's shape
    (rk_k2_props.loaf) and its crust picture both read it."""
    uf, vf = np.asarray(uf, np.float64), np.asarray(vf, np.float64)
    uc = .75 + .26 * (vf - .5)
    w = .042 * np.clip(np.sin(np.pi * (vf - .2) / .6), 0, 1) ** .6
    d = np.mod(uf - uc + .5, 1.0) - .5
    return d / np.maximum(w, 1e-6), w


def crust(rng):
    """A09's bread crust round a loaf (own UVs): golden, browned blotches, soft flour dust thickest over the top (the
    slash's side), fine cracks; the slash open down its length - pale crumb inside, a crisp dark lip, the lifted ear
    golden on one side."""
    u, v = grid()
    n1, n2, n3, n4 = fbm(rng, 1.8), fbm(rng, 2.6), fbm(rng, 1.3), fbm(rng, .6)
    col = mix(_hex("#8A4618"), _hex("#C57A32"), n1 * 1.4 - .15)
    col = mix(col, _hex("#6E3A16"), (n2 - .7) * 4)                         # browned spots
    top = np.clip(1 - np.abs(np.mod(u - .75 + .5, 1) - .5) * 3, 0, 1)    # over the slash's side
    dots = (rng.uniform(0, 1, u.shape) > .97).astype(np.float32)
    col = mix(col, _hex("#EADFCB"), np.clip((n3 - .55) * 3, 0, 1) * (.35 + .55 * top))        # flour dust, thin
    col = mix(col, _hex("#F6F0E4"), dots * (.3 + .6 * top) * np.clip(n3 * 1.6, 0, 1))         # flour speckles
    crack = line(fbm(rng, 1.7) - .5, .006)
    col = mix(col, _hex("#6A3A18"), crack * .55)
    x, w = score(u, v)
    on = w > 1e-4
    ax = np.abs(x)
    crumb_c = mix(_hex("#EEC27A"), _hex("#B97A36"), ax ** 2)
    crumb_c = mix(crumb_c, _hex("#E0B878"), np.clip((n2 - .55) * 3, 0, 1) * .5)            # the pores
    col = np.where((on & (ax < 1))[..., None], crumb_c, col)
    ear = on & (x > 1) & (x < 1.7)
    col = np.where(ear[..., None], mix(_hex("#DDA050"), col, (x - 1) / .7), col)
    col = mix(col, _hex("#5E3010"), line(ax - 1, .14) * on * .9)                             # the crisp lip
    h = .5 + n1 * .25 - crack * .3 - np.where(on & (ax < 1), (1 - ax * ax) * .4, 0)
    return col, h


def crumb(rng):
    n1 = fbm(rng, 1.2)
    col = mix(_hex("#D9B276"), _hex("#F1D9A8"), n1 * 1.3)
    return col, n1


def flour(rng):
    n1, n2 = fbm(rng, 1.0), fbm(rng, 2.0)
    col = mix(_hex("#E9E1D2"), _hex("#FAF6EE"), n1 * .6 + n2 * .6)
    return col, n1 * .3 + n2 * .7


def soup(rng):
    u, v = grid()
    n1, n2 = fbm(rng, 2.2), fbm(rng, 1.5)
    col = mix(_hex("#9A4E22"), _hex("#C97A3A"), n1 * 1.3)
    col = mix(col, _hex("#E2A658"), (n2 - .7) * 5)         # oily light spots
    h = n1 * .4
    for colour, count, size in (("#6E9A3A", 26, .03), ("#D6702A", 22, .035), ("#EDE3C2", 14, .025)):
        bits = np.zeros_like(u)
        for _ in range(count):
            cx, cy = rng.uniform(0, 1), rng.uniform(0, 1)
            dx = (u - cx + .5) % 1 - .5
            dy = (v - cy + .5) % 1 - .5
            bits = np.maximum(bits, np.clip((size - np.maximum(np.abs(dx), np.abs(dy))) * 120, 0, 1))
        col = mix(col, _hex(colour), bits)
        h = h + bits * .4
    return col, h


def leek(rng):
    """A whole leek's own UVs: v 0 the root's white, through pale green, to the dark leaves at 1; fine lines along."""
    u, v = grid()
    n1 = fbm(rng, 2.0, aniso=(1.0, .15))
    col = mix(_hex("#ECEFD9"), _hex("#C9DE9A"), (v - .35) * 4)
    col = mix(col, _hex("#5E8C33"), (v - .55) * 3)
    lines = line(np.sin(u * 40 * 2 * np.pi + n1 * 3), .5) ** 8
    col = mix(col, _hex("#4F7A2A"), lines * .25 * np.clip(v * 2, 0, 1))
    return col, .5 + lines * .1


def leek_skin(rng):
    u, v = grid()
    n1 = fbm(rng, 2.0, aniso=(.15, 1.0))
    col = mix(_hex("#5E8C33"), _hex("#86B04E"), n1 * 1.3)
    lines = line(np.sin(v * 30 * 2 * np.pi + n1 * 3), .5) ** 8
    col = mix(col, _hex("#4B7428"), lines * .35)
    return col, .5 + lines * .1


def leek_white(rng):
    u, v = grid()
    n1 = fbm(rng, 2.0, aniso=(.15, 1.0))
    col = mix(_hex("#BFD88A"), _hex("#E3EDBE"), n1 * 1.3)
    lines = line(np.sin(v * 30 * 2 * np.pi + n1 * 3), .5) ** 8
    col = mix(col, _hex("#8DB45A"), lines * .5)
    return col, .5 + lines * .1


def leek_cut(rng):
    """A05's slice seen end on: concentric rings, pale green outside to cream at the heart."""
    u, v = grid()
    x, y = u - .5, v - .5
    r = np.sqrt(x * x + y * y) * 2
    n1 = fbm(rng, 2.0)
    rings = line(np.sin((r * 6.5 + (n1 - .5) * .25) * 2 * np.pi), .22)
    col = mix(_hex("#EDEBB8"), _hex("#B9D486"), r * 1.1)
    col = mix(col, _hex("#8DB45A"), rings * .7 * np.clip(r * 1.3, 0, 1))
    col = mix(col, _hex("#5E8C33"), (r - .9) * 15)
    return col, .5 - rings * .2


def leaf(rng, a, b, edge, vein):
    """A cabbage leaf laid over the shape's own UVs: u across it (the midrib at .5), v from its stalk to its tip; side
    veins branching up and out from the rib, its edges a deeper green."""
    u, v = grid()
    n1 = fbm(rng, 2.0)
    f = u - .5
    col = mix(_hex(a), _hex(b), n1 * 1.2)
    col = mix(col, _hex(edge), (np.abs(f) - .3) * 3 + (v - .85) * 3)
    mid = line(f, .016 + .02 * (1 - v))
    side = line(np.sin((v * 6.5 - np.abs(f) * 4.5) * 2 * np.pi), .09) * (np.abs(f) > .02) * np.clip(1 - np.abs(f) * 1.9, 0, 1)
    twig = line(np.sin((v * 19 - np.abs(f) * 9 + n1) * 2 * np.pi), .06) * .35 * np.clip(1 - np.abs(f) * 2, 0, 1)
    col = mix(col, _hex(vein), np.maximum(mid * .95, np.maximum(side * .65, twig)))
    h = .5 + mid * .35 + side * .15 + twig * .1 + n1 * .08
    return col, h


def cabbage_leaf(rng):
    return leaf(rng, "#7FAA45", "#A9CC6A", "#6A9A3C", "#DDEBB4")


def cabbage_outer(rng):
    return leaf(rng, "#3C6A30", "#5A8A42", "#2E5426", "#9CBF7C")


def wicker(rng):
    """A09's basket wall, the whole of it round (u) and up (v): golden flat weavers bulging over the stakes and diving
    under the next, the paler stakes showing between, dark gaps, each row a little different, fibres along the canes.
    2048 x 512: the wall is about four times as round as it is high."""
    W, Hh = 2048, 512
    v, u = np.meshgrid((np.arange(Hh) + .5) / Hh, (np.arange(W) + .5) / W, indexing="ij")
    hw, hs = weave(u, v)
    fib_w = fbm(rng, 1.6, n=W, aniso=(.08, 1.0))[:Hh]        # fibres along the weavers (round)
    fib_s = fbm(rng, 1.6, n=W, aniso=(1.0, .08))[:Hh]        # and up the stakes
    blot = fbm(rng, 2.2, n=W)[:Hh]
    tint = rng.uniform(-.12, .12, ROWS + 1)[np.floor(v * ROWS).astype(int)]
    wcol = mix(_hex("#8A5420"), _hex("#D69A4A"), hw * 1.1 + (fib_w - .5) * .5 + tint + (blot - .5) * .3)
    wcol = mix(wcol, _hex("#F4CC84"), np.clip(hw - .78, 0, 1) * 3 * (fib_w > .4))
    scol = mix(_hex("#7A4C1E"), _hex("#B98440"), hs * 1.1 + (fib_s - .5) * .5)
    top = np.maximum(hw, hs * .95)
    col = np.where((hw >= hs * .95)[..., None], wcol, scol)
    col = mix(col, _hex("#3A2210"), (.36 - top) * 3)          # the gaps, deep in
    h = top * .8 + np.where(hw >= hs * .95, fib_w, fib_s) * .08
    return col, h


def cane(rng):
    """The rims', handles', braids' and root tufts' cane and straw: golden, long fibres, darker streaks."""
    u, v = grid()
    n1 = fbm(rng, 1.8, aniso=(1.0, .1))
    n2 = fbm(rng, 2.2)
    s = np.sin((u * 26 + (n1 - .5) * 3) * 2 * np.pi)
    col = mix(_hex("#9A622A"), _hex("#D39B50"), n2 * 1.2)
    col = mix(col, _hex("#6E4520"), np.clip((s - .7) * 3, 0, 1) * .5)
    col = mix(col, _hex("#F0CC8A"), np.clip((-.8 - s) * 5, 0, 1) * .4)
    return col, .5 + s * .08 + n2 * .1


PAINT = {"RK_K2_HamSkin": ham_skin, "RK_K2_HamCut": ham_cut, "RK_K2_Onion": onion, "RK_K2_Garlic": garlic,
         "RK_K2_Cabbage": cabbage, "RK_K2_HerbLeaf": herb_leaf, "RK_K2_Lavender": lavender, "RK_K2_Crust": crust,
         "RK_K2_Crumb": crumb, "RK_K2_Flour": flour, "RK_K2_Soup": soup, "RK_K2_Leek": leek, "RK_K2_LeekSkin": leek_skin,
         "RK_K2_LeekWhite": leek_white, "RK_K2_LeekCut": leek_cut, "RK_K2_Wicker": wicker, "RK_K2_Cane": cane,
         "RK_K2_CabbageLeaf": cabbage_leaf, "RK_K2_CabbageOuter": cabbage_outer}


def _normal(h, strength=4.0):
    gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * strength
    gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * strength
    n = np.stack([-gx, -gy, np.ones_like(h)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return n * .5 + .5


def _save(path, rgb):
    import bpy
    h, w = rgb.shape[:2]
    a = np.ones((h, w, 4), np.float32)
    a[..., :3] = np.clip(rgb, 0, 1)
    im = bpy.data.images.new(os.path.basename(path), w, h)
    im.pixels.foreach_set(a.ravel())
    im.filepath_raw = path
    im.file_format = "PNG"
    im.save()
    bpy.data.images.remove(im)


def textures(force=False):
    os.makedirs(OUT, exist_ok=True)
    for i, (lib, fn) in enumerate(PAINT.items()):
        alb = os.path.join(OUT, lib + "_Albedo.png")
        if os.path.exists(alb) and not force:
            continue
        rng = np.random.default_rng(1097 + i)
        col, h = fn(rng)
        _save(alb, col)
        _save(os.path.join(OUT, lib + "_Normal.png"), _normal(np.asarray(h, np.float32)))
        print("[k2 food]", lib)


# ------------------------------------------------------------------ the Blender materials

def apply():
    """Give every food material in the file its albedo and normal map (tiles on the metre UVs, own pictures on the
    shapes' own UVs)."""
    import bpy
    textures()
    for name, (lib, hexc, rough, tile, nstr) in FOOD.items():
        m = bpy.data.materials.get(key(name))
        if m is None:
            continue
        m.use_nodes = True
        nt = m.node_tree
        for n in list(nt.nodes):
            if n.type not in ("BSDF_PRINCIPLED", "OUTPUT_MATERIAL"):
                nt.nodes.remove(n)
        p = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        p.inputs["Roughness"].default_value = rough
        p.inputs["Metallic"].default_value = 0.0
        uv = nt.nodes.new("ShaderNodeTexCoord")
        src = uv.outputs["UV"]
        if tile:
            mp = nt.nodes.new("ShaderNodeMapping")
            mp.inputs["Scale"].default_value = (1 / tile, 1 / tile, 1 / tile)
            nt.links.new(src, mp.inputs["Vector"])
            src = mp.outputs["Vector"]
        ia = nt.nodes.new("ShaderNodeTexImage")
        ia.image = bpy.data.images.load(os.path.join(OUT, lib + "_Albedo.png"), check_existing=True)
        nt.links.new(src, ia.inputs["Vector"])
        nt.links.new(ia.outputs["Color"], p.inputs["Base Color"])
        inn = nt.nodes.new("ShaderNodeTexImage")
        inn.image = bpy.data.images.load(os.path.join(OUT, lib + "_Normal.png"), check_existing=True)
        inn.image.colorspace_settings.name = "Non-Color"
        nt.links.new(src, inn.inputs["Vector"])
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nm.inputs["Strength"].default_value = nstr
        nt.links.new(inn.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], p.inputs["Normal"])


if __name__ == "__main__":
    sys.path.insert(0, HERE)
    textures(force=True)

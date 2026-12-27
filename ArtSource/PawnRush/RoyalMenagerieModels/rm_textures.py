"""Royal menagerie material library (R1121, 2026-12-21: sheets confirmed "확정, 다음 단계" after the playful light A2
look). The clock tower's baker (../RoyalClockTowerModels/ct_textures.py), on this map's swatch sheet.

    blender -b --factory-startup --python rm_textures.py -- [names] [stills]

Into textures/library (+ rm_textures.json): RM_<Name>_Albedo.png (sRGB colour, alpha = smoothness) and _Normal.png
(OpenGL +Y), one seamless tile a material, `tile` = metres one tile covers on the models' metre UVs.

Source: the Codex swatch sheet RM_T1 (Docs/PawnRush/ConceptArt/RoyalMenagerieAssets/AssetRefs/RM_T1_material_swatches.png,
4 x 4 on white, row-major: cream stone, pink paving, white iron, gold / honey wood, walnut, marble, candy stripes /
mint, lavender, grass, sand / lane earth, rope coil, pond water, bronze).

Kinds: "tile" (the swatch made to tile), "paint" (its inside as drawn, the clouds and brush streaks kept and
strengthened - the stone and the two pastel paints, 12-21), "exact" (its periodic component only - metal light bands and the paving's
own grid stay), "stripes" (drawn exactly periodic diagonal bands in the swatch's two colours - a periodic split of
the drawn swatch would break the diagonals; on a post's around-UV they become the spiral), "rope" (drawn twisted
strands in the coil's colours - the sheet shows a coil, not a length).
"""
import json, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "BanquetHall"))
sys.path.insert(0, os.path.join(HERE, "..", "PortraitGalleryModels"))
sys.path.insert(0, os.path.join(HERE, "..", "RoyalKitchenModels"))
import bh_textures as bt          # noqa: E402  (swatch boxes, crop, tile_from)
import rk_textures as rk          # noqa: E402  (noise, bilinear sampling, the still material)
rt = bt.rt                        # rcy_textures helpers

T1 = os.path.join(ROOT, "Docs", "PawnRush", "ConceptArt", "RoyalMenagerieAssets", "AssetRefs", "RM_T1_material_swatches.png")
LIB = os.path.join(HERE, "textures", "library")
N = 1024
LUM = rk.LUM

# swatch: T1 cell (row-major 0..11); tile: metres one tile covers; metal; normal: normal strength; smooth / svar:
# smoothness and its variation; inset: 0..0.5 of the swatch cut off each side first (its anti-aliased rim); rim: the
# rows cut off its top and bottom besides (the brass and bronze swatches are drawn as a cylinder with a lit rim at its
# top and foot - tiled, that rim made a line across every tile; their light bands run up and down and stay).
LIBRARY = {
    "RM_Stone": dict(swatch=0, kind="paint", tile=2.0, metal=0.0, normal=1.0, smooth=.20, svar=.05, inset=.08, gain=1.35),   # pale cream kerbs, panels
    "RM_Paving": dict(swatch=1, kind="exact", tile=2.0, metal=0.0, normal=.7, smooth=.30, svar=.05, inset=.03),  # pink-cream slabs, 4 x 4 a tile
    "RM_Iron": dict(swatch=2, kind="exact", tile=1.0, metal=.3, normal=.2, smooth=.80, svar=.04, inset=.04),     # white-painted iron
    "RM_Gold": dict(swatch=3, kind="tile", tile=1.2, metal=1.0, normal=.3, smooth=.80, svar=.04, inset=.04),
    "RM_Gilt": dict(swatch=3, kind="gilt", tile=2.0, metal=1.0, normal=.08, smooth=.82, svar=.02, inset=.04),  # big smooth gold: domes, caps (12-21)
    "RM_Wood": dict(swatch=4, kind="tile", tile=1.6, metal=0.0, normal=.8, smooth=.40, svar=.08, inset=.04),     # honey wood
    "RM_Walnut": dict(swatch=5, kind="tile", tile=1.6, metal=0.0, normal=.8, smooth=.45, svar=.08, inset=.04),
    "RM_Marble": dict(swatch=6, kind="tile", tile=2.1, metal=0.0, normal=.3, smooth=.75, svar=.05, inset=.04),
    "RM_Panel": dict(swatch=6, kind="tile", tile=2.1, metal=0.0, normal=.3, smooth=.7, svar=.05, inset=.04, tint=(.995, .975, 1.0)),  # A02's pink wall panels
    "RM_Stripes": dict(swatch=7, kind="stripes", tile=.6, metal=0.0, normal=.2, smooth=.70, svar=.02, inset=.06),  # candy posts
    "RM_Mint": dict(swatch=8, kind="paint", tile=1.0, metal=0.0, normal=.5, smooth=.50, svar=.05, inset=.08, gain=1.5),
    "RM_Lavender": dict(swatch=9, kind="paint", tile=1.0, metal=0.0, normal=.5, smooth=.50, svar=.05, inset=.08, gain=1.5),
    "RM_Grass": dict(swatch=10, kind="tile", tile=2.0, metal=0.0, normal=1.0, smooth=.10, svar=.04, inset=.04),
    "RM_Inset": dict(swatch=6, kind="tile", tile=1.6, metal=0.0, normal=.25, smooth=.72, svar=.04, inset=.04,
                     tint=(.99, .84, .82)),    # sheet A01's pink pillar panels: RM_Panel's marble, a stronger pink
    "RM_Rock": dict(swatch=0, kind="soft", tile=3.0, metal=0.0, normal=.12, smooth=.22, svar=.03, inset=.08,
                    tint=(.99, .885, .77)),   # sheet A07's peach sandstone boulders (12-21: RM_Stone warmed, fewer specks)
    "RM_Sand": dict(swatch=11, kind="tile", tile=2.0, metal=0.0, normal=1.0, smooth=.10, svar=.04, inset=.04),
    "RM_Earth": dict(swatch=12, kind="tile", tile=2.0, metal=0.0, normal=1.0, smooth=.12, svar=.04, inset=.04),   # the tigers' lane
    "RM_Rope": dict(swatch=13, kind="rope", tile=.3, metal=0.0, normal=1.0, smooth=.15, svar=.05),
    "RM_Water": dict(swatch=14, kind="tile", tile=4.0, metal=0.0, normal=.4, smooth=.92, svar=.02, inset=.04),   # still pictures only; Unity uses a water shader
    "RM_Bronze": dict(swatch=15, kind="tile", tile=1.2, metal=1.0, normal=.4, smooth=.65, svar=.06, inset=.04),  # the bell
    # (12-21 "고기 전용 재질을 입히고") not on T1: drawn muscle grain in the colours of sheet A03's meat lump
    "RM_Meat": dict(swatch=None, kind="meat", tile=.6, metal=0.0, normal=.7, smooth=.55, svar=.12, sheet="A03",
                    box=(940, 440, 1200, 610)),
    # (12-21, zone 2's hay rack, the giraffes' pen, the hay store) not on T1: drawn straw in the colours of sheet A04's hay
    "RM_Hay": dict(swatch=None, kind="hay", tile=.5, metal=0.0, normal=1.0, smooth=.2, svar=.1, sheet="A04",
                   box=(900, 470, 1095, 600)),
    # (12-27 night, the hay store's bales, rm_hay_store.py) the same straw dried paler, its stalks thicker: RM_Hay's yellow
    # turned olive over a whole wall in the shade, and its fine stalks ran together from 10 m
    "RM_Straw": dict(swatch=None, kind="hay", tile=1.0, metal=0.0, normal=1.0, smooth=.16, svar=.08, sheet="A04",
                     box=(900, 470, 1095, 600), wide=1.9, dry=((.60, .41, .20), (.88, .68, .39), (.98, .87, .62))),
}
MOSAIC = {}
NET = dict(period=100, at=(20, 40), periods=2)


def _cells(img):
    """The 4 x 4 swatch boxes, row-major: the grid of the rows and columns bh_textures.cells_on_white finds (a swatch
    as pale as the page - the white iron - may be missing from its list, never from its row or column)."""
    found = bt.cells_on_white(img, 4, 4)
    ys = sorted({(b[0], b[1]) for b in found})
    xs = sorted({(b[2], b[3]) for b in found})

    def merge(spans):                              # the same row / column found a pixel apart
        out = []
        for s in spans:
            if out and abs(s[0] - out[-1][0]) < 8:
                out[-1] = (min(out[-1][0], s[0]), max(out[-1][1], s[1]))
            else:
                out.append(s)
        return out
    ys, xs = merge(ys), merge(xs)
    assert len(ys) == 4 and len(xs) == 4, (ys, xs)
    return [(y0, y1, x0, x1) for (y0, y1) in ys for (x0, x1) in xs]


def _resize(a, h, w):
    """Bilinear resize of an (H, W, C) picture to (h, w)."""
    v, u = np.meshgrid((np.arange(h) + .5) / h, (np.arange(w) + .5) / w, indexing="ij")
    uu = (u * a.shape[1] - .5) / max(a.shape[1] - 1, 1)
    vv = (v * a.shape[0] - .5) / max(a.shape[0] - 1, 1)
    return rk._sample(a, uu, vv).astype(np.float32)


def view(name):
    """Metres of material the sheet's swatch shows (the compare still draws each slab at that size)."""
    s = LIBRARY[name]
    if s["kind"] == "mosaic":
        return 276 / (MOSAIC[name]["px"] / s["tile"])
    if s["kind"] == "net":
        return 274 / (NET["period"] * NET["periods"] / s["tile"])
    return s["tile"]


def _mosaic(name, img, box, size):
    """The sheet's own units laid again: course bands of `per_row` units (each one starting at its left joint), every
    other band shifted by half a unit, `rows` bands - the whole made `px` square, then `size`."""
    o, s = MOSAIC[name], LIBRARY[name]
    sw = img[box[0]:box[1], box[2]:box[3]].astype(np.float32)
    H = o["course"]
    units = []
    for (y0, y1, x0, x1, fix) in o["units"]:
        u = sw[y0:y1, x0:x1]
        if fix:
            side, rows = fix
            ref = units[0]
            if side == "bottom":                   # the swatch cut it at its foot: the whole unit's foot, fitted
                u = np.concatenate([u, _resize(ref[-rows:], rows, u.shape[1])], 0)
            else:                                  # cut at its head: the whole unit's head (the shadow line), fitted
                u = np.concatenate([_resize(ref[:rows], rows, u.shape[1]), u], 0)
        units.append(_resize(u, H, u.shape[1]))
    base = list(units)
    feather = 14
    for i, p in enumerate(base):                   # half and half: the left of one, the right of another
        for j, q in enumerate(base):
            if i == j:
                continue
            a, b = p[:, :p.shape[1] // 2 + feather // 2], q[:, q.shape[1] // 2 - feather // 2:]
            t = np.linspace(0, 1, feather)[None, :, None]
            mid = a[:, -feather:] * (1 - t) + b[:, :feather] * t
            units.append(np.concatenate([a[:, :-feather], mid, b[:, feather:]], 1))
    r = np.random.default_rng(o["seed"])
    W = o["px"]
    unit_w = W / o["per_row"]
    bands, last = [], None
    for k in range(o["rows"]):
        pick = []
        while len(pick) < o["per_row"]:
            c = int(r.integers(0, len(units)))
            if c != last and (not pick or c != pick[-1]):
                pick.append(c)
                last = c
        band = np.concatenate([units[c] * r.uniform(.97, 1.03) for c in pick], 1)
        band = _resize(band, H, W)
        shift = int(round((k % 2) * unit_w / 2 + r.uniform(-.08, .08) * unit_w))
        bands.append(np.roll(band, shift, 1))
    wall = np.concatenate(bands, 0)                # rows x H by W, then square
    wall = _resize(wall, W, W)
    col = np.clip(_resize(wall, size, size), 0, 1)
    lum = col @ LUM
    h = (lum - rt.blur(lum, size / 24.0)) * 5 + (rt.blur(lum, 1.5) - rt.blur(lum, 8.0)) * 3
    print("RM_MOSAIC", name, "units", len(units), "band px", H, "x", W)
    return col.astype(np.float32), h.astype(np.float32)


def _exact(box, img, inset, rim, size):
    """The swatch's periodic component only: its light bands and streaks stay. The whole swatch (less its rim rows),
    fitted to the square - not its middle square, which would cut its outer bands."""
    src = bt.crop(img, box, inset)
    cut = int(round(src.shape[0] * rim))
    src = _resize(src[cut:src.shape[0] - cut] if cut else src, size, size)
    return np.clip(np.stack([rt.periodic(src[..., c]) for c in range(3)], -1), 0, 1).astype(np.float32)


def _net(img, box, size):
    """Two by two meshes of the sheet's net (the window), periodic; opacity from how far a pixel is from the white page
    (rope is saturated or darker); the colour under the holes is the rope's, spread out (no white fringe when mipped)."""
    o = NET
    sw = img[box[0]:box[1], box[2]:box[3]].astype(np.float32)
    n = o["period"] * o["periods"]
    y0, x0 = o["at"]
    win = sw[y0:y0 + n, x0:x0 + n]
    assert win.shape[:2] == (n, n), win.shape
    win = np.stack([rt.periodic(win[..., c]) for c in range(3)], -1)
    win = _resize(np.clip(win, 0, 1), size, size)
    mn, sat = win.min(-1), win.max(-1) - win.min(-1)
    a = np.clip(np.maximum((.93 - mn) / .25, sat / .22), 0, 1)
    a = np.clip((rt.blur(a, .8) - .5) * 1.6 + .5, 0, 1)            # crisp, still anti-aliased
    rope = win * a[..., None]
    fill = np.stack([rt.blur(rope[..., c], 10.0) for c in range(3)], -1) / np.clip(rt.blur(a, 10.0), 1e-4, None)[..., None]
    far = np.stack([rt.blur(rope[..., c], 40.0) for c in range(3)], -1) / np.clip(rt.blur(a, 40.0), 1e-4, None)[..., None]
    fill = np.where((rt.blur(a, 10.0) > .02)[..., None], fill, far)
    col = np.clip(win * a[..., None] + fill * (1 - a[..., None]), 0, 1)
    lum = col @ LUM
    h = rt.blur(a, 2.0) * 2 + (lum - rt.blur(lum, 4.0)) * 3
    return col.astype(np.float32), h.astype(np.float32), a.astype(np.float32)


def _rope(img, box, size):
    """Twisted rope (not on the sheet): strands winding round, seen flat, in the net swatch's rope colours."""
    c = bt.crop(img, box, .02)
    px = c.reshape(-1, 3)
    rope = px[(px.min(-1) < .82) & ((px.max(-1) - px.min(-1)) > .12)]
    lo, mid, hi = (np.percentile(rope @ LUM, q) for q in (15, 50, 90))
    base = np.median(rope, 0)
    t = (np.arange(size) + .5) / size
    v, u = np.meshgrid(t, t, indexing="ij")
    s = (u + v) * 6 % 1.0                                         # diagonal strand bands (exactly periodic)
    prof = np.sin(np.pi * s)
    fib = rk._noise(size, 51, 1.2, 40)
    fib = fib * .6 + np.roll(fib, size // 7, 1) * .4
    lum = lo + (hi - lo) * prof ** .6 + (mid - lo) * .25 * fib
    col = base[None, None, :] * (lum / max(base @ LUM, 1e-3))[..., None]
    return np.clip(col, 0, 1).astype(np.float32), (prof + fib * .15).astype(np.float32)


def _meat_pixels(spec):
    """The red flesh pixels of the meat lump drawn on an asset sheet (not the fat, rope, bone or white ground)."""
    refs = os.path.dirname(T1)
    path = next(os.path.join(refs, f) for f in sorted(os.listdir(refs)) if f.startswith("RM_" + spec["sheet"]) and f.endswith(".png"))
    x0, y0, x1, y1 = spec["box"]
    px = rt.load_png(path)[y0:y1, x0:x1, :3].reshape(-1, 3)
    if spec["kind"] == "hay":                    # the straw: yellow, not the honey-wood rack (more orange) or the ground
        return px[(px[:, 0] > .55) & (px[:, 1] > px[:, 0] * .72) & (px[:, 2] < px[:, 1] * .62) & (px.max(-1) < .99)]
    return px[(px[:, 0] > .4) & (px[:, 0] > px[:, 1] * 1.45) & (px[:, 0] > px[:, 2] * 1.35)]


def _meat(spec, size):
    """Muscle grain: fine wavy fibres running along u (the ham's length on the body's UVs), in the sheet's flesh colours
    - its darkest, middle and lightest reds -, broad soft blotches, a few pale glints; exactly periodic."""
    red = _meat_pixels(spec)
    lum = red @ LUM
    lo, mid, hi = (np.median(red[(lum >= np.percentile(lum, a)) & (lum <= np.percentile(lum, b))], 0)
                   for a, b in ((0, 18), (40, 60), (88, 100)))
    rng = np.random.default_rng(73)
    f = np.fft.fftfreq(size) * size
    fy, fx = np.meshgrid(f, f, indexing="ij")                       # rows = v (across the fibres), columns = u (along)
    amp = np.exp(-(fx / 2.5) ** 2) * np.where(np.abs(fy) >= 8, 1.0 / np.maximum(np.abs(fy), 1) ** .75, 0.0)
    hay = spec["kind"] == "hay"
    amp *= np.abs(fy) <= (150 if hay else 90)                       # meat: broad soft fibres; hay: finer straws
    fib = np.real(np.fft.ifft2(amp * np.exp(2j * np.pi * rng.random((size, size)))))
    fib /= np.abs(fib).max()
    cols = np.arange(size) / size                                   # the fibres wave gently along their length
    wave = (.05, .02) if hay else (.018, .008)                      # straw lies crosswise in loose waves
    shift = (size * (wave[0] * np.sin(2 * np.pi * 2 * cols) + wave[1] * np.sin(2 * np.pi * 5 * cols + 1.3))).astype(int)
    fib = np.stack([np.roll(fib[:, c], shift[c]) for c in range(size)], 1)
    blot = rk._noise(size, 11, 2.2, 2)
    s = np.clip(fib * 1.6 + blot * .35, -1, 1)                       # -1 dark groove .. 0 middle .. 1 light fibre
    up, dn = np.clip(s, 0, 1) ** 1.3, np.clip(-s, 0, 1) ** 1.1
    gain = .9 if hay else .55
    col = mid[None, None, :] + (hi - mid)[None, None, :] * up[..., None] * gain + (lo - mid)[None, None, :] * dn[..., None] * gain
    h = fib * .8 + blot * .3
    return np.clip(col, 0, 1).astype(np.float32), h.astype(np.float32), red


def _paint(img, box, inset, gain, size):
    """The swatch's inside as drawn - its cloudy stain and brush streaks kept (tile_from flattens the broad drift, which
    left the stone's clouds faint and the pastel paints flat, 12-21 "이거 3개 더 시트같이 다듬어"): the periodic component of
    the inner crop, its variation scaled by `gain` (the sheet's inner swatch varies 2-3 x more than the plate it is
    drawn on shows once tiled, the rim's light gone)."""
    src = _resize(bt.crop(img, box, inset)[..., :3].astype(np.float32), size, size)
    col = np.stack([rt.periodic(src[..., c]) for c in range(3)], -1)
    m = col.reshape(-1, 3).mean(0)
    return np.clip(m + (col - m) * gain, 0, 1).astype(np.float32)


def _stripes(img, box, size, per_tile=2):
    """Diagonal bands, exactly periodic, in the swatch's two colours (its darkest and lightest halves), soft edges."""
    c = bt.crop(img, box, LIBRARY["RM_Stripes"]["inset"]).reshape(-1, 3)
    lum = c @ LUM
    pink, white = np.median(c[lum < np.median(lum)], 0), np.median(c[lum >= np.median(lum)], 0)
    t = (np.arange(size) + .5) / size
    v, u = np.meshgrid(t, t, indexing="ij")
    s = (u + v) * per_tile % 1.0
    w = np.clip((np.abs(s - .5) - .25) * size / per_tile / 3 + .5, 0, 1)          # 1 = pink band, 0 = white
    col = white[None, None, :] * (1 - w[..., None]) + pink[None, None, :] * w[..., None]
    col = col * (1 + .02 * rk._noise(size, 23, 1.6, 20)[..., None])
    return np.clip(col, 0, 1).astype(np.float32), (w * .3).astype(np.float32)


def _gilt(img, box, size):
    """Smooth satin gold for big surfaces (the sheets' domes read as one even sheen, not the swatch's blotches): the
    swatch's median gold, a faint broad cloud and a very fine brushed grain."""
    c = bt.crop(img, box, LIBRARY["RM_Gilt"]["inset"]).reshape(-1, 3)
    lum = c @ LUM
    gold = np.median(c[(lum > np.percentile(lum, 35)) & (lum < np.percentile(lum, 75))], 0)
    cloud = rk._noise(size, 31, 1.4, 4)
    grain = rk._noise(size, 37, .5, 64)
    gold = gold * np.array([.97, .9, .82], dtype=gold.dtype)      # the sheets' domes: a deeper, warmer gold than the swatch's
    col = gold[None, None, :] * (1 + .035 * cloud[..., None] + .01 * grain[..., None])
    return np.clip(col, 0, 1).astype(np.float32), (cloud * .05 + grain * .02).astype(np.float32)


def _soft(name, img, box, size):
    """A soft-toned stone for carved shapes (sheet A07's boulders): the swatch's median, broad clouds of +-6 % and a
    faint sand grain - no pits, so the model's facets do the work."""
    c = bt.crop(img, box, LIBRARY[name]["inset"]).reshape(-1, 3)
    lum = c @ LUM
    base = np.median(c[(lum > np.percentile(lum, 30)) & (lum < np.percentile(lum, 80))], 0)
    base = base * np.array(LIBRARY[name].get("tint", (1, 1, 1)), dtype=base.dtype)
    cloud = rk._noise(size, 41, 1.5, 3)
    grain = rk._noise(size, 43, .4, 96)
    col = base[None, None, :] * (1 + .06 * cloud[..., None] + .015 * grain[..., None])
    return np.clip(col, 0, 1).astype(np.float32), (cloud * .1 + grain * .03).astype(np.float32)


def _hay(spec, size):
    """Straw: a few thousand straight-ish straws, mostly lying across u within +-50 degrees, stacked in layers (each a
    round stalk, lit on its crown, darker in the gaps under it), in the sheet's straw colours; wraps exactly."""
    straw = _meat_pixels(spec)
    lum = straw @ LUM
    lo, mid, hi = (np.median(straw[(lum >= np.percentile(lum, a)) & (lum <= np.percentile(lum, b))], 0)
                   for a, b in ((0, 15), (40, 60), (85, 100)))
    if spec.get("dry"):
        lo, mid, hi = (np.array(c, np.float32) for c in spec["dry"])
    rng = np.random.default_rng(41)
    col = np.tile((lo * .8)[None, None, :], (size, size, 1)).astype(np.float32)
    zbuf = np.full((size, size), -1.0, np.float32)
    h = np.zeros((size, size), np.float32)
    n = 3200
    for i in range(n):
        ang = rng.normal(0, .55)
        ln = rng.uniform(.06, .3) * size
        wd = rng.uniform(1.6, 3.6) * size / 1024 * spec.get("wide", 1.0)
        x0, y0 = rng.uniform(0, size, 2)
        d = np.array([np.cos(ang), np.sin(ang)])
        nrm = np.array([-d[1], d[0]])
        bend = rng.normal(0, .04) * ln
        t = np.arange(0, ln, .6)
        off = np.arange(-wd, wd + .01, .5)
        tt, oo = np.meshgrid(t, off, indexing="ij")
        curve = bend * (1 - (2 * tt / ln - 1) ** 2)
        px = (x0 + tt * d[0] + (oo + curve) * nrm[0]) % size
        py = (y0 + tt * d[1] + (oo + curve) * nrm[1]) % size
        prof = np.sqrt(np.clip(1 - (oo / wd) ** 2, 0, 1))                  # the stalk's round section
        z = i / n + prof * .002
        ix, iy = px.astype(int).ravel(), py.astype(int).ravel()
        zz, pp = z.ravel(), prof.ravel()
        k_ = zz > zbuf[iy, ix]
        ix, iy, zz, pp = ix[k_], iy[k_], zz[k_], pp[k_]
        base = mid + (hi - mid) * rng.uniform(-.6, 1.0) if rng.random() < .8 else mid + (lo - mid) * rng.uniform(.3, 1.0)
        shade = (.72 + .38 * pp)[:, None]
        col[iy, ix] = np.clip(base[None, :] * shade, 0, 1)
        zbuf[iy, ix] = zz
        h[iy, ix] = zz * .6 + pp * .4
    return col, rt.blur(h, .8) if hasattr(rt, "blur") else h, straw


def build_material(name, img, boxes, size=N):
    s = LIBRARY[name]
    box = boxes[s["swatch"]] if s["swatch"] is not None else None
    kind, cutout = s["kind"], None
    if kind in ("meat", "hay"):
        col, h, red = (_hay if kind == "hay" else _meat)(s, size)
        source = "drawn %s, sheet RM_%s's colours" % ("muscle grain" if kind == "meat" else "straw", s["sheet"])
    elif kind == "mosaic":
        col, h = _mosaic(name, img, box, size)
        source = "the sheet's own units relaid, RM_T1 swatch %d" % (s["swatch"] + 1)
    elif kind == "net":
        col, h, cutout = _net(img, box, size)
        source = "RM_T1 swatch %d's lattice, two by two meshes, cutout" % (s["swatch"] + 1)
    elif kind == "stripes":
        col, h = _stripes(img, box, size)
        source = "drawn diagonal bands, RM_T1 swatch %d's colours" % (s["swatch"] + 1)
    elif kind == "soft":
        col, h = _soft(name, img, box, size)
        source = "drawn soft stone, RM_T1 swatch %d's median" % (s["swatch"] + 1)
    elif kind == "gilt":
        col, h = _gilt(img, box, size)
        source = "drawn satin gold, RM_T1 swatch %d's median gold" % (s["swatch"] + 1)
    elif kind == "rope":
        col, h = _rope(img, box, size)
        source = "drawn twisted strands, RM_T1 swatch %d's rope colours" % (s["swatch"] + 1)
    else:
        col = (_exact(box, img, s["inset"], s.get("rim", 0), size) if kind == "exact" else
               _paint(img, box, s["inset"], s["gain"], size) if kind == "paint" else bt.tile_from(bt.crop(img, box, s["inset"]), size))
        if s.get("tint"):
            col = np.clip(col * np.array(s["tint"], dtype=col.dtype), 0, 1)
        lum = col @ LUM
        h = (lum - rt.blur(lum, 12.0)) * 8 + (rt.blur(lum, 3.0) - rt.blur(lum, 24.0)) * 6
        source = "RM_T1 swatch %d (%s)" % (s["swatch"] + 1, kind)
    lum = col @ LUM
    detail = np.clip(.5 + (lum - rt.blur(lum, 8.0)) * 4, 0, 1)
    sm = np.clip(s["smooth"] + s["svar"] * (detail - .5) * 2, 0, 1)
    alpha = cutout if cutout is not None else sm
    rt.save_png(np.concatenate([col, alpha[..., None]], -1).astype(np.float32), os.path.join(LIB, name + "_Albedo.png"))
    rt.save_png(rt.normal_map(h, s["normal"]), os.path.join(LIB, name + "_Normal.png"))
    swatch = red if kind in ("meat", "hay") else bt.crop(img, box, .05).reshape(-1, 3)
    if kind in ("net", "rope"):
        swatch = swatch[(swatch.min(-1) < .82)]
    rgb = col.reshape(-1, 3).mean(0) if cutout is None else (col * cutout[..., None]).reshape(-1, 3).sum(0) / cutout.sum()
    hexs = lambda c: "#%02X%02X%02X" % tuple(int(round(min(max(v, 0), 1) * 255)) for v in c)
    return {"tile": s["tile"], "metallic": s["metal"], "smoothness": float(sm.mean()), "size": size, "kind": kind,
            "cutout": cutout is not None, "view": view(name), "mean": hexs(rgb), "sheet": hexs(np.median(swatch, 0)),
            "source": source}


# ------------------------------------------------------------------ stills

def _still_material(bpy, name, spec):
    m = rk._material(bpy, name, spec, spec["view"])
    if spec.get("cutout"):                          # the albedo's alpha is the opacity here, not the smoothness
        nt = m.node_tree
        p = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        inv = next(n for n in nt.nodes if n.type == "MATH")
        alb = next(n for n in nt.nodes if n.type == "TEX_IMAGE" and n.image.name.endswith("_Albedo.png"))
        nt.nodes.remove(inv)
        p.inputs["Roughness"].default_value = 1 - spec["smoothness"]
        nt.links.new(alb.outputs["Alpha"], p.inputs["Alpha"])
    return m


def _align(ob):
    """The tile's corner on the slab's lower-left front corner, so the slab shows the swatch's own part of the tile (the
    metre UVs start wherever the box projection puts them). Prints how u and v run on the front face."""
    me = ob.data
    uv = me.uv_layers[0].data
    pts = [(me.vertices[me.loops[li].vertex_index].co, uv[li].uv) for p in me.polygons if p.normal.y < -.9
           for li in p.loop_indices]
    left = min(pts, key=lambda t: (t[0].x, t[0].z))
    right = max(pts, key=lambda t: (t[0].x, -t[0].z))
    top = max(pts, key=lambda t: (t[0].z, -t[0].x))
    su = 1 if right[1][0] > left[1][0] else -1
    sv = 1 if top[1][1] > left[1][1] else -1
    mp = next(n for n in me.materials[0].node_tree.nodes if n.type == "MAPPING")
    s = mp.inputs["Scale"].default_value[0]
    mp.inputs["Scale"].default_value = (s * su, s * sv, s)
    mp.inputs["Location"].default_value = (-left[1][0] * s * su, -left[1][1] * s * sv, 0)
    return su, sv


def stills(info):
    """The sixteen sheet tiles on bevelled slabs in the sheet's 4 x 4 order, each showing as many metres as its swatch,
    beside RM_T1; then a 3 m stretch of each (the repeat)."""
    import bpy, bmesh
    import pg_kit as k                                          # shapes, metre UVs and the studio light only
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rk.LIB = LIB                                                # the still material reads this library
    names = sorted(LIBRARY, key=lambda n: LIBRARY[n]["swatch"])
    col = bpy.data.collections.new("RM T1 tiles")
    bpy.context.scene.collection.children.link(col)
    for i, name in enumerate(names):
        r, c = divmod(i, 4)
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.scale(bm, vec=(1.2, .12, 1.2), verts=bm.verts)
        ob = k.new_object(name, bm, col)
        ob.data.materials.append(_still_material(bpy, name, info[name]))
        k.surface_uvs(ob)
        print("RM_ALIGN", name, _align(ob))
        k.bevel(ob, .03, 3)
        ob.location = (c * 1.4, 0, -r * 1.4)
    sc, cam = k.still_setup(1100, 1100, lens=50)
    # The sheet's swatches sit in a neutral white studio; pg_kit's reflections are warm (its gilt), which turned the
    # white enamel, the ivory and the glass cream here. Neutral greys for this check only.
    ramp = next(n for n in sc.world.node_tree.nodes if n.type == "VALTORGB")
    ramp.color_ramp.elements[0].color = (.45, .45, .45, 1)
    ramp.color_ramp.elements[1].color = (1.0, 1.0, 1.0, 1)
    k.aim(cam, (2.1, 0, -2.1), 0, 0, 11.5)
    out_dir = os.path.join(HERE, "stills", "t0")
    os.makedirs(out_dir, exist_ok=True)
    tmp = os.path.join(out_dir, "_tmp.png")
    sc.render.filepath = tmp
    bpy.ops.render.render(write_still=True)
    k.compare(T1, tmp, os.path.join(out_dir, "textures_compare.png"))
    os.remove(tmp)
    for ob in col.objects:                                      # game scale: 3 m plates seen at an angle, the real tile
        mp = next(n for n in ob.data.materials[0].node_tree.nodes if n.type == "MAPPING")
        mp.inputs["Scale"].default_value = (1.0 / info[ob.name]["tile"],) * 3
        ob.scale = (2.5, 1, 2.5)
        r, c = divmod(names.index(ob.name), 4)
        ob.location = (c * 3.3, 0, -r * 3.3)
        k.surface_uvs(ob)
    sc.render.resolution_x, sc.render.resolution_y = 1400, 1100
    k.aim(cam, (4.95, 0, -4.95), -18, 10, 30)
    sc.render.filepath = os.path.join(out_dir, "textures_scale.png")
    bpy.ops.render.render(write_still=True)
    print("STILLS", out_dir)


def main(args):
    names = [a for a in (args[0].split(",") if args and args[0] != "stills" else []) if a] or list(LIBRARY)
    os.makedirs(LIB, exist_ok=True)
    path = os.path.join(LIB, "rm_textures.json")
    info = json.load(open(path, encoding="utf-8")) if os.path.exists(path) else {}
    info = {k_: v for k_, v in info.items() if k_ in LIBRARY}
    img = rt.load_png(T1)
    boxes = _cells(img)
    for nm in names:
        info[nm] = build_material(nm, img, boxes)
        print("RM_TEX", nm, info[nm])
    json.dump(info, open(path, "w", encoding="utf-8"), indent=1)
    if "stills" in args:
        stills(info)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])

"""IP_Sand, IP_Ginger, IP_Copper (R1120, 2026-12-21, asked by the zone sessions): three small tiles T1 has no swatch for.
  IP_Sand   - sheet A08's sand cart load (Z3): fine yellow grains, matt, about #E2B15A.
  IP_Ginger - sheet A10's gingerbread stall (Z4): a baked biscuit face, no board grain, about #C27A3E.
  IP_Copper - sheet A10's cocoa cart pot (Z4): hammered copper, about #B8643A.
  IP_Steel  - A06's saw blade, rails and wheels (bright brushed steel, about #B4B6BE): IP_Iron is a dark painted iron.
  Z4's dedicated set for sheets A10 / A11 (12-21, the user to Z4: "전용 텍스쳐를 만들어서 최대한 시트처럼"):
  IP_Holly (smooth green wrapping paper), IP_Knit / IP_KnitGreen (stockinette, V stitches ~2 cm in columns),
  IP_Carrot (crosswise wrinkles, fine cracks), IP_Satin (glossy red ribbon), IP_Lacquer (red painted wood, faint grain),
  IP_Twig (bark with fine lengthwise cracks), IP_Pine (smooth honey pine, soft grain, rare knots), IP_Wrap (cream paper).
  IP_Lilac  - the saw carts' panels (IPX_03 lilac, A06 pink) and A07's lavender drum (Z2): IP_Cranberry's painted
              boards re-coloured (ip_mint.py's way), about #D8B2CE.
Each is a periodic 512 tile made from noise (the carriage yard's rcy_textures helpers): a shade around 1 times the
sheet's colour, so the tile's mean is the sheet's colour; alpha = smoothness; a normal from the same height. Adds the
entries to ip_textures.json (ip_textures.py keeps them) and draws stills/materials/treats.png (tile | sheet colour).

    blender -b --factory-startup --python ip_treats.py
"""
import json, math, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "CarriageYardModels"))
import rcy_textures as rt   # noqa: E402

LIB = os.path.join(HERE, "textures", "library")
N = 512


def sand():
    fine = rt.fbm(301, 90, 256, .2, n=N)                  # the grains
    mid = rt.fbm(302, 8, 40, 1.0, n=N)                    # raked / heaped unevenness
    d1, _ = rt.worley(303, 900, n=N)
    pebble = rt.smooth(1 - d1 / 3.2)                      # a scatter of coarser grains
    h = .35 * fine + .6 * mid + 1.2 * pebble
    shade = 1 + .07 * fine + .06 * mid + .05 * pebble
    return shade, .1 + .03 * rt.s01(fine), h, 1.2


def ginger():
    big = rt.fbm(311, 1, 6, 1.0, n=N)                     # browned more here, less there
    mid = rt.fbm(312, 6, 30, 1.0, n=N)
    d1, _ = rt.worley(313, 260, n=N)
    pore = rt.smooth(1 - d1 / 4.0)                        # baked pores
    crack = rt.smooth(rt.s01(rt.fbm(314, 20, 120, .5, stretch=4.0, n=N), 1.8, 2.8))
    h = .5 * big + .4 * mid - 1.1 * pore - .6 * crack
    shade = 1 + .09 * big + .05 * mid - .12 * pore - .08 * crack
    return shade, .22 + .05 * rt.s01(mid), h, 1.6


def copper():
    big = rt.fbm(321, 1, 5, 1.0, n=N)
    d1, d2 = rt.worley(322, 140, n=N)
    dent = rt.smooth(1 - d1 / 26.0)                       # hammer facets
    ridge = rt.blur(rt.smooth(1 - (d2 - d1) / 8.0), 2.0)  # their rims: soft, in the light only (not drawn lines)
    scr = rt.smooth(rt.s01(rt.fbm(323, 30, 200, .4, stretch=10.0, n=N), 1.6, 3.0))
    h = -1.5 * dent + .3 * big
    shade = 1 + .08 * big - .07 * dent + .025 * ridge + .04 * scr
    return shade, .5 + .12 * ridge - .1 * dent, h, 2.2


def steel():
    brush = rt.fbm(331, 20, 240, .4, stretch=14.0, n=N)   # brushed along u
    big = rt.fbm(332, 1, 6, 1.0, n=N)
    d1, _ = rt.worley(333, 90, n=N)
    ding = rt.smooth(1 - d1 / 5.0)
    h = .3 * brush + .2 * big - .8 * ding
    shade = 1 + .05 * brush + .06 * big - .06 * ding
    return shade, .62 + .06 * rt.s01(brush) - .1 * ding, h, 1.0


def paper(seed, smooth=.5):
    def make():
        fibre = rt.fbm(seed, 60, 256, .3, n=N)
        mott = rt.fbm(seed + 1, 1, 8, 1.0, n=N)
        crease = rt.smooth(rt.s01(rt.fbm(seed + 2, 3, 14, 1.0, stretch=3.0, n=N), 1.7, 2.6))
        h = .25 * fibre + .3 * mott + .4 * crease
        return 1 + .015 * fibre + .012 * mott + .012 * crease, smooth + .04 * rt.s01(mott) - .05 * crease, h, .8
    return make


def knit():
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    cols, rows = 15, 18                       # 0.3 m tile: stitches 2 cm wide, 1.7 cm tall
    fx, fy = (xx * cols / N) % 1.0, (yy * rows / N) % 1.0
    h = np.zeros((N, N), np.float32)
    asp = rows / cols                         # a cell is wider than tall in pixels by this much
    for side in (-1, 1):                      # the V: two plump legs from the stitch's foot up and out
        ax, ay, bx, by = .5 + side * .05, .92, .5 + side * .33, .12
        px, py = fx - ax, (fy - ay) / asp
        dx, dy = bx - ax, (by - ay) / asp
        t = np.clip((px * dx + py * dy) / (dx * dx + dy * dy), 0, 1)
        d = np.hypot(px - t * dx, py - t * dy)
        h = np.maximum(h, np.clip(1 - (d / .17) ** 2, 0, 1) * (.75 + .25 * np.sin(t * math.pi)))
    h = np.sqrt(h)
    fuzz = rt.fbm(341, 80, 256, .2, n=N)
    h = h + .12 * fuzz
    return .62 + .45 * h / h.max() + .03 * fuzz, .1 + .02 * fuzz, 2.2 * h, 2.4


def carrot():
    ring = rt.fbm(351, 6, 40, 1.0, stretch=10.0, n=N)      # crosswise wrinkles (along u)
    cr = rt.smooth(rt.s01(rt.fbm(352, 30, 160, .5, stretch=6.0, n=N), 1.6, 2.6))
    mott = rt.fbm(353, 2, 10, 1.0, n=N) * .4
    h = .8 * ring - .9 * cr + .2 * mott
    return 1 + .06 * ring - .1 * cr + .05 * mott, .3 + .05 * rt.s01(ring) - .08 * cr, h, 1.6


def satin():
    sheen = rt.fbm(361, 1, 5, 1.0, stretch=6.0, n=N)
    weave = rt.fbm(362, 150, 256, .1, stretch=8.0, n=N)
    return 1 + .1 * sheen + .015 * weave, .75 + .05 * rt.s01(sheen), .2 * weave + .3 * sheen, .4


def lacquer():
    grain = rt.fbm(371, 4, 60, .8, stretch=12.0, n=N)
    drift = rt.fbm(372, 1, 4, 1.0, n=N)
    return 1 + .035 * grain + .04 * drift, .7 + .03 * rt.s01(grain), .25 * grain, .5


def twig():
    crack = rt.smooth(rt.s01(rt.fbm(381, 20, 120, .6, stretch=.06, n=N), 1.3, 2.4))   # lengthwise (along v)
    bark = rt.fbm(382, 6, 60, .8, stretch=.2, n=N)
    knot = rt.smooth(1 - rt.worley(383, 14, n=N)[0] / 9.0)
    h = .6 * bark - 1.2 * crack - .6 * knot
    return 1 + .1 * bark - .2 * crack - .15 * knot, .15 + .03 * rt.s01(bark), h, 1.8


def pine():
    keep = rt.N
    rt.N = N
    try:
        col, sm, h = rt.wood(391, [(0.0, "#B87430"), (.5, "#D08A3E"), (1.0, "#E2A45A")], "#A8692E", rings=22, knots=1,
                             figure=.6)
    finally:
        rt.N = keep
    lum = col @ np.array([.2126, .7152, .0722], np.float32)
    shade = 1 + .55 * (lum / float(lum.mean()) - 1)       # the sheet's wood is calmer than IP_Wood
    return shade, np.clip(sm + .15, 0, 1), .5 * h, 1.0


def snowclay():
    """Hand-packed snow like matte clay (A11's snowman): shallow dents 2 - 4 cm, a soft lumpiness, no sparkle."""
    d1 = rt.worley(421, 90, n=N)[0]                       # 0.8 m tile: ~9 cm cells, dents a third of that
    dent = rt.smooth(np.clip(1 - d1 / (N / 9.5 * .45), 0, 1))
    lump = rt.fbm(422, 3, 24, 1.0, n=N)
    fine = rt.fbm(423, 40, 200, .5, n=N)
    h = -1.0 * dent + .6 * lump + .12 * fine
    return 1 + .015 * lump - .02 * dent, .2 + .02 * rt.s01(lump), h, 1.4


def coal():
    mott = rt.fbm(431, 2, 14, 1.0, n=N)
    return 1 + .05 * mott, .75 + .03 * rt.s01(mott), .15 * mott, .3


def blush():
    mott = rt.fbm(441, 1, 6, 1.0, n=N)
    return 1 + .02 * mott, np.full((N, N), .3, np.float32), .05 * mott, .2


def lilac():
    a = rt.load_png(os.path.join(LIB, "IP_Cranberry_Albedo.png")).astype(np.float32)
    step = a.shape[0] // N
    a = a[::step, ::step][:N, :N]
    lum = a[..., :3] @ np.array([.2126, .7152, .0722], np.float32)
    nrm = rt.load_png(os.path.join(LIB, "IP_Cranberry_Normal.png"))[::step, ::step][:N, :N]
    return lum / float(lum.mean()), np.full((N, N), .4, np.float32), None, nrm


TILES = {
    # name: (maker, sheet colour, tile metres, metallic, what)
    "IP_Sand": (sand, "#E2B15A", .8, 0.0, "fine yellow sand: A08's sand cart (Z3)"),
    "IP_Ginger": (ginger, "#C27A3E", 1.0, 0.0, "baked gingerbread: A10's stall walls (Z4)"),
    "IP_Copper": (copper, "#B8643A", .6, 1.0, "hammered copper: A10's cocoa pot (Z4)"),
    "IP_Steel": (steel, "#B4B6BE", .8, 1.0, "bright brushed steel: A06's blade, rails and wheels (Z1)"),
    "IP_Holly": (paper(401), "#2F6B3A", 1.0, 0.0, "smooth deep green wrapping paper: A11's gift boxes (Z4)"),
    "IP_Knit": (knit, "#B3202C", .3, 0.0, "red stockinette wool: A11's snowman hat (Z4)"),
    "IP_KnitGreen": (knit, "#2E7D3A", .3, 0.0, "green stockinette wool: A11's snowman scarf (Z4)"),
    "IP_Carrot": (carrot, "#E8782A", .2, 0.0, "carrot skin, crosswise wrinkles: A11's snowman nose (Z4)"),
    "IP_Satin": (satin, "#C0182A", 1.0, 0.0, "glossy red satin: A10 / A11's ribbons (Z4)"),
    "IP_Lacquer": (lacquer, "#B01C26", 1.0, 0.0, "red lacquered wood, faint grain: A11's sled body, red gifts (Z4)"),
    "IP_Twig": (twig, "#6E4428", .3, 0.0, "twig bark, lengthwise cracks: A11's snowman arms (Z4)"),
    "IP_Pine": (pine, "#D08A3E", 1.2, 0.0, "smooth honey pine: A10 / A11's benches, fences, carts (Z4)"),
    "IP_Wrap": (paper(411, .4), "#F1E2C4", 1.0, 0.0, "cream wrapping paper: A11's gifts (Z4)"),
    "IP_SnowClay": (snowclay, "#F3F1F5", .8, 0.0, "matte hand-packed snow, shallow dents: A11's snowman balls (Z4)"),
    "IP_Coal": (coal, "#18181C", .3, 0.0, "glossy black coal: A11's snowman eyes, mouth, buttons (Z4)"),
    "IP_Blush": (blush, "#F4A7A0", 1.0, 0.0, "flat soft pink: A11's snowman cheeks (Z4)"),
    "IP_Lilac": (lilac, "#D8B2CE", 1.6, 0.0, "IP_Cranberry's painted boards in lilac: the saw carts' panels, A07's drum"),
}


def main():
    p = os.path.join(LIB, "ip_textures.json")
    info = json.load(open(p, encoding="utf-8"))
    strip = []
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for name, (make, hexs, tile, metal, what) in TILES.items():
        if args and name not in args:
            continue
        shade, sm, h, strength = make()
        shade = shade / float(shade.mean())
        col = np.clip(rt.hexc(hexs)[None, None, :] * shade[..., None], 0, 1).astype(np.float32)
        sm = np.clip(sm, 0, 1).astype(np.float32)
        rt.save_png(np.concatenate([col, sm[..., None]], -1), os.path.join(LIB, name + "_Albedo.png"))
        nmap = strength if h is None else rt.normal_map(h.astype(np.float32), strength)
        rt.save_png(np.asarray(nmap, np.float32), os.path.join(LIB, name + "_Normal.png"))
        mean = "#%02X%02X%02X" % tuple(int(round(v * 255)) for v in col.reshape(-1, 3).mean(0))
        info[name] = {"tile": tile, "metallic": metal, "smoothness": float(sm.mean()), "size": N, "kind": "tile",
                      "cutout": False, "view": tile, "mean": mean, "sheet": hexs, "source": what + " (ip_treats.py)"}
        swatch = np.ones((N, N // 3, 3), np.float32) * rt.hexc(hexs)[None, None, :]
        strip += [col, swatch, np.ones((N, 16, 3), np.float32)]
        print("IP_TREAT", name, mean, "sheet", hexs, "smooth %.2f" % sm.mean())
    json.dump(info, open(p, "w", encoding="utf-8"), indent=1, ensure_ascii=False)
    out = os.path.join(HERE, "stills", "materials")
    os.makedirs(out, exist_ok=True)
    rt.save_png(np.concatenate(strip, 1), os.path.join(out, "treats.png"))


if __name__ == "__main__":
    main()

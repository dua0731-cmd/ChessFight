"""The kingdom hall's surface textures (R1136): every map tiles, every size is in metres.

    python -I hall_textures.py OUT_DIR [blocks stone marble carpet velvet gold wood glass rose]

    HK_Blocks   the walls: mocha limestone ashlar, 4 x 4 m, courses of 0.5 m (R618's stone D: B29C89 / B9AB9F / A58971)
    HK_Stone    the same stone carved (mouldings, columns, stairs, rails), 2 x 2 m
    HK_Marble   the floor: polished slabs of 1.6 m, cream and brown, almost without a pattern (R578), 6.4 x 6.4 m
    HK_Carpet   the red carpets, 1 wide and 2 long: velvet, woven gold borders
    HK_Velvet   the drapes, 1 x 1 m
    HK_Gold     old gilding: crowns, rings, cords, the gate's fittings, 1 x 1 m
    HK_Wood     the gate's boards laid as diamonds, 1.273 x 1.273 m
    HK_Window   the side windows' glass with the evening sky behind it (two windows); HK_Rose the great rose's glass
Albedo.a holds the smoothness, Normal.b the cavity (the shader rebuilds z).
"""
import os
import sys
import time

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from texkit import blur, cavity, enc, lin, load, mix, noise, normal_map, rng, save, smooth, srgb, warp   # noqa: E402

REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", ".."))
OUT = sys.argv[1] if len(sys.argv) > 1 else "."
STONE_A, STONE_B, STONE_DARK = lin(srgb(0xB29C89)), lin(srgb(0xB9AB9F)), lin(srgb(0xA58971))


def pack(name, albedo_lin, smoothness, height, mpp, strength=1.0, cav=None, cav_dark=.6):
    n = normal_map(height, mpp, strength)
    c = cavity(height, mpp) if cav is None else cav
    a = albedo_lin * (1 - cav_dark * (1 - c))[..., None]
    save(os.path.join(OUT, name + "_Albedo.png"), np.concatenate([enc(a), smoothness[..., None]], -1))
    nm = np.stack([n[..., 0] * .5 + .5, n[..., 1] * .5 + .5, c], -1)
    save(os.path.join(OUT, name + "_Normal.png"), nm, seed=2)
    m = enc(a.reshape(-1, 3).mean(0)) * 255
    print(f"{name}: mean {m.astype(int)} smooth {smoothness.mean():.2f} slope {np.abs(n[..., :2]).mean():.3f} cavity {c.mean():.2f}")


# ---------------------------------------------------------------- limestone
def limestone(n, mpp, seed, soft=1.0):
    """The stone itself on an n x n field: (height m, colour, smoothness) without joints."""
    size = n * mpp                                                    # metres across
    cyc = lambda wave: size / wave                                   # cycles per image of a wave this long (m)
    k = lambda i: seed * 100 + i
    lump = noise(n, n, 2.6, cyc(.45), cyc(.06), k(0))
    mid = noise(n, n, 2.0, cyc(.09), cyc(.012), k(1))
    fine = noise(n, n, 1.0, cyc(.016), cyc(.004), k(2))
    bed = noise(n, n, 2.0, cyc(.16), cyc(.01), k(3), stretch=2.6, angle=2)       # the sediment's layers
    tool = noise(n, n, .9, cyc(.05), cyc(.007), k(4), stretch=9, angle=52) * smooth(noise(n, n, 2, cyc(1.2), cyc(.3), k(5)), -.2, 1.2)
    # pores and shell flecks
    p = noise(n, n, .5, cyc(.022), cyc(.005), k(6), stretch=1.6, angle=4)
    where = .25 + .75 * smooth(noise(n, n, 2.0, cyc(.6), cyc(.1), k(7)), -.3, 1.4)
    pits = smooth(p, 2.0, 2.9) * where
    fleck = smooth(noise(n, n, .6, cyc(.045), cyc(.009), k(8), stretch=2.2, angle=8), 1.35, 2.4)
    dark = smooth(noise(n, n, .6, cyc(.04), cyc(.008), k(9), stretch=1.8, angle=-10), 1.6, 2.6)
    # calcite veins: thin, bent, only here and there
    v = warp(noise(n, n, 2.4, cyc(1.0), cyc(.14), k(10)), mid * .003 / mpp, lump * .012 / mpp)
    vein = np.exp(-(v / .022) ** 2) * smooth(noise(n, n, 2, cyc(.8), cyc(.25), k(11)), .1, 1.3)
    h = (lump * .0006 + mid * .00030 + bed * .00022 + tool * .00016 + fine * .00007) * soft - pits * .0014 + vein * .00012
    cloud = noise(n, n, 2.4, cyc(1.1), cyc(.05), k(12))
    mottle = noise(n, n, 1.7, cyc(.13), cyc(.012), k(13))
    grain = noise(n, n, .3, cyc(.012), cyc(.004), k(14))
    c = mix(np.broadcast_to(STONE_A, (n, n, 3)), STONE_B, np.clip(.46 + .28 * cloud + .05 * bed, 0, 1))
    c = mix(c, STONE_DARK, np.clip(.10 + .13 * mottle - .04 * bed, 0, .8))
    c = c * (1 + .030 * cloud + .030 * mottle + .010 * bed + .020 * grain)[..., None]
    warm = smooth(noise(n, n, 2.2, cyc(.9), cyc(.07), k(15)) + .15 * bed, .6, 2.6)          # iron stain, thin
    c = c * (1 - warm[..., None] * np.array([.02, .055, .11], np.float32))
    c = c * (1 + fleck * .085 + vein * .13)[..., None] * (1 - dark * .07 - pits * .24)[..., None]
    s = np.clip(.27 + .02 * cloud - .02 * mottle + .05 * vein + .04 * fleck - .15 * pits, .08, .5)
    return h, c, s


def layout(size, courses, lo, hi, seed, apart=.16):
    """Running-bond courses of irregular stones that meet at the tile's edges: [(x0, x1, y0, y1)] in metres."""
    r = rng(seed)
    ch = size / courses
    rows, last, first = [], None, None
    gap = lambda a, b: np.abs((a[:, None] - b[None] + size / 2) % size - size / 2).min()
    for k in range(courses):
        for _ in range(4000):
            n = r.integers(int(np.ceil(size / hi)), int(np.floor(size / lo)) + 1)
            w = r.uniform(lo, hi, n)
            w *= size / w.sum()
            if w.min() < lo * .92 or w.max() > hi * 1.06:
                continue
            j = np.sort((np.cumsum(w) + r.uniform(0, size)) % size)
            if last is not None and gap(j, last) < apart:
                continue
            if k == courses - 1 and gap(j, first) < apart:
                continue
            break
        if first is None:
            first = j
        last = j
        for a, b in zip(j, np.roll(j, -1)):
            rows.append((a, b if b > a else b + size, k * ch, (k + 1) * ch))
    return rows


def blocks(n=2048, size=4.0, seed=11):
    """Ashlar: every stone is cut from its own part of the rock (its own place, turned over at random)."""
    mpp = size / n
    cyc = lambda wave: size / wave
    r = rng(seed)
    h, c, s = limestone(n, mpp, seed + 20)
    yy, xx = np.mgrid[0:n, 0:n]
    # the edges wander a little
    wx = noise(n, n, 2.0, cyc(.6), cyc(.05), seed + 1) * .0014 + noise(n, n, 1.4, cyc(.06), cyc(.012), seed + 2) * .0006
    wy = noise(n, n, 2.0, cyc(.6), cyc(.05), seed + 3) * .0014 + noise(n, n, 1.4, cyc(.06), cyc(.012), seed + 4) * .0006
    X, Y = ((xx + .5) * mpp + wx).astype(np.float32), ((yy + .5) * mpp + wy).astype(np.float32)
    d = np.full((n, n), -1.0, np.float32)
    H, C, SM = h.copy(), c.copy(), s.copy()
    for x0, x1, y0, y1 in layout(size, 8, .62, 1.22, seed):
        t = np.clip(1 + .070 * r.normal(), .85, 1.15) * (1 + np.array([.018, 0, -.028], np.float32) * np.clip(r.normal(), -1.5, 1.5))
        if r.random() < .12:                                       # now and then a greyer stone
            t = t * np.array([.93, .955, 1.0], np.float32)
        ta, tb, off = r.normal(0, .0013), r.normal(0, .0013), r.normal(0, .0008)
        ox, oy = int(r.integers(n)), int(r.integers(n))
        fx, fy = (1 if r.random() < .5 else -1), (1 if r.random() < .5 else -1)
        for sx in (0, size):
            for sy in (0, -size, size):
                a0, a1, b0, b1 = x0 - sx, x1 - sx, y0 + sy, y1 + sy
                ia, ib = max(int((a0 - .02) / mpp), 0), min(int((a1 + .02) / mpp) + 1, n)
                ja, jb = max(int((b0 - .02) / mpp), 0), min(int((b1 + .02) / mpp) + 1, n)
                if ia >= ib or ja >= jb:
                    continue
                sl = (slice(ja, jb), slice(ia, ib))
                px, py = X[sl], Y[sl]
                rr = .022                                          # the corners' round
                qx = np.abs(px - (a0 + a1) / 2) - ((a1 - a0) / 2 - rr)
                qy = np.abs(py - (b0 + b1) / 2) - ((b1 - b0) / 2 - rr)
                dd = -(np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - rr)
                m = dd > d[sl]
                d[sl] = np.where(m, dd, d[sl])
                # this stone's own piece of rock (counted from its corner, so a stone cut by the image's edge fits)
                gx = (ox + fx * (xx[sl] + round(sx / mpp))) % n
                gy = (oy + fy * (yy[sl] - round(sy / mpp))) % n
                u, v = (px - (a0 + a1) / 2) / ((a1 - a0) / 2), (py - (b0 + b1) / 2) / ((b1 - b0) / 2)
                H[sl] = np.where(m, h[gy, gx] + off + ta * u + tb * v, H[sl])
                C[sl] = np.where(m[..., None], c[gy, gx] * t, C[sl])
                SM[sl] = np.where(m, s[gy, gx], SM[sl])
    # wear along the arrises: rounded, chipped here and there
    chip = noise(n, n, 1.7, cyc(.11), cyc(.012), seed + 5)
    e = d - .0065 * smooth(chip, .8, 2.6) * np.exp(-np.maximum(d, 0) / .018)
    jw, arris = .0034, .0165                                       # half the joint; the arris's round
    t = np.clip((e - jw) / arris, 0, 1)
    edge = 1 - (1 - t) ** 2.4
    face = .0018 * (1 - np.exp(-np.maximum(e - jw, 0) / .06))      # the faces swell a hair
    joint = 1 - smooth(e, jw * .3, jw * 1.5)
    sand = noise(n, n, 1.0, cyc(.02), cyc(.004), seed + 6)
    H = (H + face) * (1 - joint) + (edge - 1) * .0052 + joint * sand * .0003
    mortar = STONE_B * .93 * (1 + .05 * sand)[..., None]           # lime mortar: pale, the shade does the drawing
    col = mix(C, mortar, joint * .85)
    wear = np.exp(-((e - jw - .012) / .009) ** 2) * (1 - joint)    # paler where hands and brooms have been
    col = col * (1 + .07 * wear)[..., None]
    s = np.clip(SM * (1 - joint) + .08 * joint + .05 * wear, 0, 1)
    cav = 1 - .34 * np.exp(-np.maximum(e, 0) / .0055) - .09 * np.exp(-np.maximum(e, 0) / .035)
    cav = cav * cavity(H, mpp, (.004, .012), (.002, .004))
    pack("HK_Blocks", col, s, H, mpp, .85, cav, .26)


def stone(n=1024, size=2.0, seed=51):
    mpp = size / n
    h, c, s = limestone(n, mpp, seed, .8)
    pack("HK_Stone", c, s + .05, h, mpp, .8)


def marble(n=2048, size=6.4, seed=81):
    """Polished slabs of 1.6 m, cream and brown in turn (R578: EADBC4, 7A4428 on the screen, so the stone itself is
    darker; no loud pattern). Each slab is its own piece, a hair out of level, so the hall's reflection breaks from slab
    to slab as on a real floor."""
    mpp = size / n
    cyc = lambda wave: size / wave
    r = rng(seed)
    k = lambda i: seed * 100 + i
    cloud = noise(n, n, 2.6, cyc(1.4), cyc(.05), k(0))
    fine = noise(n, n, 1.8, cyc(.18), cyc(.012), k(1))
    v = warp(noise(n, n, 2.5, cyc(1.5), cyc(.10), k(2)), fine * .004 / mpp, cloud * .03 / mpp)
    vein = np.exp(-(v / .016) ** 2) * smooth(noise(n, n, 2, cyc(1.2), cyc(.3), k(3)), -.1, 1.4)
    w = warp(noise(n, n, 2.3, cyc(.7), cyc(.05), k(4)), fine * .003 / mpp, cloud * .02 / mpp)
    web = np.exp(-(w / .03) ** 2) * smooth(noise(n, n, 2, cyc(.9), cyc(.2), k(5)), 0, 1.5)
    cream, brown = lin(srgb(0xE0D0B8)), lin(srgb(0x5C3726))
    A = cream * (1 + .035 * cloud + .018 * fine)[..., None] * (1 - vein[..., None] * np.array([.05, .08, .13], np.float32)) * (1 - web[..., None] * np.array([.012, .02, .035], np.float32))
    slow = noise(n, n, 3.0, cyc(1.6), cyc(.16), k(7))                # the brown: broad clouds, no grain (else it is leather)
    B = brown * (1 + .13 * slow + .03 * cloud + .012 * fine)[..., None] * (1 + web[..., None] * np.array([.18, .22, .26], np.float32)) * (1 + vein[..., None] * np.array([.30, .36, .42], np.float32))
    yy, xx = np.mgrid[0:n, 0:n]
    q = n // 4
    C, H, S = np.zeros((n, n, 3), np.float32), np.zeros((n, n), np.float32), np.zeros((n, n), np.float32)
    for i in range(4):
        for j in range(4):
            sl = (slice(j * q, j * q + q), slice(i * q, i * q + q))
            # row 0 is the image's top: the square at u 0, v 0 (the image's lower left) is cream
            light = (i + (3 - j)) % 2 == 0
            ox, oy, fx, fy = int(r.integers(n)), int(r.integers(n)), r.choice([-1, 1]), r.choice([-1, 1])
            gx, gy = (ox + fx * xx[sl]) % n, (oy + fy * yy[sl]) % n
            C[sl] = (A if light else B)[gy, gx] * (1 + .028 * r.normal()) * (1 + np.array([.010, 0, -.014], np.float32) * r.normal())
            S[sl] = 219 / 255                                        # one value: a step of the 8 bits already moves the mirror's soft copies
    dx = np.minimum(xx % q, q - 1 - xx % q) + .5
    dy = np.minimum(yy % q, q - 1 - yy % q) + .5
    d = np.minimum(dx, dy) * mpp
    joint = 1 - smooth(d, .0012, .0036)
    C = mix(C, lin(srgb(0x6B5442)), joint * .75)
    H = H - joint * .0009
    S = np.clip(S * (1 - .75 * joint), 0, 1)
    cav = 1 - .35 * joint
    save(os.path.join(OUT, "HK_Marble_Albedo.png"), np.concatenate([enc(C * (1 - .2 * (1 - cav))[..., None]), S[..., None]], -1))
    # its relief: the joints' two flanks, and every slab level or half a step of the 8 bits out of it, so that the mirror
    # breaks from slab to slab
    nm = normal_map(H, mpp, 1.0)
    lean = r.integers(127, 129, (4, 4, 2)).repeat(q, 0).repeat(q, 1).astype(np.float32) / 255
    flank = (d < .006)[..., None]
    nm = np.concatenate([np.where(flank, nm[..., :2] * .5 + .5, lean), cav[..., None]], -1)
    save(os.path.join(OUT, "HK_Marble_Normal.png"), nm, dither=False)
    print(f"HK_Marble: mean {(enc(C.reshape(-1, 3).mean(0)) * 255).astype(int)} smooth {S.mean():.2f}")


# ---------------------------------------------------------------- cloth
RED_A, RED_B = lin(srgb(0xA01222)), lin(srgb(0x760B18))          # the old runner's clear crimson: any green in it turns brown in the hall's air
THREAD = lin(srgb(0xD9A648))


def _crown(x, y):
    """A small five-point crown round the origin, about 1 wide and .8 high: 1 inside."""
    x = np.abs(x)
    base = smooth(-np.maximum(x - .42, np.abs(y + .30) - .075), -.012, .012)
    top = np.where(x < .21, .10 + (.40 - .10) * np.abs(1 - x / .105), .10 + (.30 - .10) * np.clip((x - .21) / .21, 0, 1))
    top = np.where(x < .105, .40 - (.40 - .10) * x / .105, np.where(x < .21, .10 + .22 * (x - .105) / .105, .32 - .22 * (x - .21) / .105))
    top = np.where(x > .315, .10 + .26 * (x - .315) / .105, top)
    body = smooth(np.minimum(top - y, np.minimum(y + .20, .42 + .06 * (y + .2) - x)), -.012, .012)
    ball = lambda cx, cy, r: smooth(r - np.hypot(x - cx, y - cy), -.012, .012)
    return np.clip(base + body + ball(0, .46, .055) + ball(.21, .38, .045) + ball(.44, .42, .05), 0, 1)


def carpet(w=1024, h=2048, seed=95):
    """Red velvet runner, 1 wide and 2 long: two woven gold borders, a tone-on-tone lattice with crowns in the field."""
    mpp = 1.7 / w
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    u, v = (xx + .5) / w, 1 - (yy + .5) / h
    k = lambda i: seed * 100 + i
    pile = noise(h, w, .5, 60, 400, k(0))
    brush = noise(h, w, 2.4, 2, 22, k(1))
    streak = noise(h, w, 1.6, 6, 120, k(2), stretch=5, angle=90)
    # the lattice: lozenges .25 wide, .25 long (of the width), a crown in each
    X, Y = (u - .5) / .25, v * 2 / .25
    a, b = X + Y, X - Y
    line = np.minimum(np.abs(a - np.round(a)), np.abs(b - np.round(b)))
    lattice = 1 - smooth(line, .012, .030)
    ia, ib = np.floor(a), np.floor(b)
    cx, cy = (ia + ib + 1) / 2, (ia - ib) / 2
    crown = _crown((X - cx) / .46, (Y - cy) / .46)
    field = np.clip(lattice * .8 + crown, 0, 1) * smooth(np.minimum(u, 1 - u), .175, .185)
    c = mix(np.broadcast_to(RED_A, (h, w, 3)) * 1.0, RED_B, np.clip(.42 + .09 * brush + .06 * streak, 0, 1))
    c = c * (1 + .10 * pile)[..., None] * (1 - .20 * field)[..., None]
    # the border (each side the same): hem, fine line, band of lozenges, fine line
    e = np.minimum(u, 1 - u)
    band = lambda lo, hi: smooth(e, lo - .0012, lo + .0012) * (1 - smooth(e, hi - .0012, hi + .0012))
    p = (v * 2 / .05) % 1
    loz = smooth(np.abs((e - .088) / .0225) + np.abs(p - .5) * 2, .80, .90)
    dot = 1 - smooth(np.hypot((e - .088) / .05, p - .5), .10, .14)
    gold = np.clip(band(.040, .049) + band(.060, .116) * np.clip(loz + dot, 0, 1) + band(.127, .136), 0, 1)
    weave = .5 + .5 * np.sin(xx * np.pi * .5) * np.sin(yy * np.pi * .5)
    thread = THREAD * (1 + .10 * noise(h, w, 1.0, 20, 300, k(3)) + .16 * (weave - .5))[..., None]
    c = mix(c, thread, gold)
    hem = 1 - smooth(e, .012, .020)
    c = c * (1 - .35 * hem)[..., None]
    H = pile * .00022 + brush * .00025 - field * .0005 + gold * (.0006 + .00025 * weave)
    s = .10 + .30 * gold + .02 * brush
    pack("HK_Carpet", c, np.clip(s, 0, 1), H, mpp, .8, None, .4)


def velvet(n=512, size=1.0, seed=97):
    mpp = size / n
    k = lambda i: seed * 100 + i
    pile = noise(n, n, .5, 60, 240, k(0))
    brush = noise(n, n, 2.2, 2, 20, k(1))
    streak = noise(n, n, 1.6, 5, 90, k(2), stretch=6, angle=90)
    c = mix(np.broadcast_to(RED_A, (n, n, 3)), RED_B, np.clip(.45 + .15 * brush + .12 * streak, 0, 1)) * (1 + .09 * pile)[..., None]
    pack("HK_Velvet", c, np.clip(.10 + .02 * brush, 0, 1), pile * .0002 + brush * .0002 + streak * .00012, mpp, .8, None, .4)


def gold(n=512, size=1.0, seed=98):
    """Old gilding: worn bright on what stands out, warmer and duller where it does not, a few fine scratches. Its relief is
    flat: dents this faint are less than a step of a normal map's 8 bits, and polished metal shows every step as a flake."""
    mpp = size / n
    cyc = lambda wave: size / wave
    k = lambda i: seed * 100 + i
    slow = noise(n, n, 2.4, cyc(.5), cyc(.04), k(0))
    mid = noise(n, n, 1.8, cyc(.10), cyc(.012), k(1))
    scratch = sum(smooth(noise(n, n, .5, cyc(.03), cyc(.005), k(3 + i), stretch=16, angle=a), 2.3, 3.2) for i, a in enumerate((12, 71, 140)))
    rub = np.clip(.62 + .13 * slow + .06 * mid, 0, 1)
    c = mix(np.broadcast_to(lin(srgb(0xCF9C48)), (n, n, 3)), lin(srgb(0xF2CC78)), rub)
    c = c * (1 + .015 * mid + .06 * scratch)[..., None]
    s = np.clip(.76 + .03 * slow + .015 * mid - .08 * scratch, .4, .9)
    save(os.path.join(OUT, "HK_Gold_Albedo.png"), np.concatenate([enc(c), s[..., None]], -1))
    save(os.path.join(OUT, "HK_Gold_Normal.png"), np.broadcast_to(np.array([.5, .5, 1], np.float32), (8, 8, 3)), dither=False)
    print(f"HK_Gold: mean {(enc(c.reshape(-1, 3).mean(0)) * 255).astype(int)} smooth {s.mean():.2f}")


def wood(n=1024, size=.9 * 2 ** .5, seed=99):
    """The gate's walnut: boards laid as diamonds (0.45 m squares turned 45 degrees), two tones, upright grain."""
    mpp = size / n
    cyc = lambda wave: size / wave
    k = lambda i: seed * 100 + i
    r = rng(seed)
    yy, xx = np.mgrid[0:n, 0:n]
    x, y = (xx + .5) * mpp, (yy + .5) * mpp
    q = .45 * 2 ** .5
    a, b = (x + y) / q, (x - y) / q
    ia, ib = np.floor(a).astype(int), np.floor(b).astype(int)
    d = np.minimum(np.minimum(a - ia, 1 - (a - ia)), np.minimum(b - ib, 1 - (b - ib))) * .45
    ring = noise(n, n, 2.2, cyc(.22), cyc(.012), k(0), stretch=11, angle=90)
    pore = noise(n, n, .8, cyc(.02), cyc(.003), k(1), stretch=14, angle=90)
    flame = noise(n, n, 2.4, cyc(.5), cyc(.05), k(2), stretch=3, angle=90)
    light, dark, grain = lin(srgb(0x7A4A2C)), lin(srgb(0x55301C)), lin(srgb(0x3E2213))
    C, H = np.zeros((n, n, 3), np.float32), np.zeros((n, n), np.float32)
    for m in range(2):
        for o in range(2):
            sel = (ia % 2 == m) & (ib % 2 == o)
            ox, oy = int(r.integers(n)), int(r.integers(n))
            gx, gy = (xx[sel] + ox) % n, (yy[sel] + oy) % n
            base = light if (m + o) % 2 == 0 else dark
            g = np.clip(.34 + .26 * ring[gy, gx] + .12 * flame[gy, gx], 0, 1)
            C[sel] = (base * (1 - g[:, None]) + grain * g[:, None]) * (1 + .07 * r.normal()) * (1 - .22 * smooth(pore[gy, gx], 1.0, 2.4))[:, None]
            H[sel] = ring[gy, gx] * .00012 - smooth(pore[gy, gx], 1.0, 2.4) * .0005
    joint = 1 - smooth(d, .0012, .0032)
    edge = np.exp(-np.maximum(d - .002, 0) / .005)
    C = C * (1 - .75 * joint)[..., None] * (1 + .10 * edge * (1 - joint))[..., None]
    H = H * (1 - joint) - joint * .0016 - edge * .0009
    pack("HK_Wood", C, np.clip(.52 + .04 * flame - .3 * joint, 0, 1), H, mpp, .9, None, .5)


# ---------------------------------------------------------------- the side windows' glass, lit from outside
def glass(w=1024, h=1792, seed=103):
    """Two windows side by side (each 1.378 x 4.874 m): hand-made panes between the leads with the evening sky behind
    them. RGB is what shines through (sRGB), alpha how strongly. The diamonds are stair_end.py's (0.689 x 0.870 m)."""
    k = lambda i: seed * 100 + i
    r = rng(seed)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    ww, hh, ai, dh = 1.378, 4.874, .689, .870
    half = w // 2
    side = (xx >= half).astype(int)
    x = ((xx % half) + .5) / half * ww - ww / 2                      # metres from the window's middle
    z = (1 - (yy + .5) / h) * hh                                    # metres over its sill
    # the sky: honey low down, cream, a pale cool blue high up
    t = z / hh
    stops = [(0.0, 0xF4B56C), (.16, 0xFBCF8E), (.36, 0xFFE6BF), (.58, 0xF6EBDC), (.80, 0xD5DEEC), (1.0, 0xB4C6E6)]
    sky = np.stack([np.interp(t, [s for s, _ in stops], [lin(srgb(c))[i] for _, c in stops]) for i in range(3)], -1).astype(np.float32)
    cloud = noise(h, w, 2.6, 1.5, 24, k(0), stretch=1.8, angle=6)
    sky = sky * (1 + .11 * cloud)[..., None] * (1 + np.maximum(cloud, 0)[..., None] * np.array([.05, .0, -.05], np.float32))
    # each pane its own glass
    u, v = x / ai, z / dh
    ia, ib = np.floor(u + v).astype(int), np.floor(u - v).astype(int)
    fa, fb = (u + v) - ia, (u - v) - ib
    pid = (ia + 40) * 97 + (ib + 40) * 13 + side * 5003
    table = rng(seed + 1).normal(0, 1, (12007, 3)).astype(np.float32)
    n1, n2, n3 = (table[pid % 12007, i] for i in range(3))
    tint = np.stack([1 + .035 * n2, 1 + .006 * n2, 1 - .055 * n2], -1) * (1 + .085 * n1)[..., None]
    amber = (n3 > 1.05)[..., None] * np.array([.02, -.10, -.30], np.float32)
    # thick and thin: slow ripples and a few seeds (bubbles), the pane bulging in the middle
    ripple = noise(h, w, 2.0, 10, 70, k(1), stretch=2.6, angle=70)
    edge = np.minimum(np.minimum(fa, 1 - fa), np.minimum(fb, 1 - fb))          # 0 at the lead, .5 in the middle
    seeds = smooth(noise(h, w, .4, 120, 420, k(2)), 2.7, 3.4)
    c = sky * tint * (1 + amber) * (1 + .055 * ripple)[..., None] * (.80 + .24 * smooth(edge, .02, .34))[..., None]
    c = c * (1 + .25 * seeds)[..., None]
    grime = np.exp(-np.maximum(edge - .045, 0) / .035)
    c = c * (1 - .42 * grime[..., None] * np.array([.7, .85, 1.0], np.float32))
    save(os.path.join(OUT, "HK_Window.png"), enc(c * .96))
    print("HK_Window mean", (enc(c.reshape(-1, 3).mean(0)) * 255).astype(int))


def rose(seed=107):
    """The great rose's glass seen from inside (4.997 m across). The panes and their colours are the tracery's own
    (RosePattern.png, Kit/rose_pattern.py; R621's honey and amber): the big ones are leaded into small quarries, each
    its own glass, darker towards the stone."""
    P = load(os.path.join(REPO, "Assets", "Resources", "Lobby", "KingdomHall", "RosePattern.png"))
    n = P.shape[0]
    half = 2.4984
    thru = P[..., 3]
    c = lin(P[..., :3])
    w = thru.copy()
    c = c * w[..., None]
    for r in (2, 4, 8, 16, 32):                                    # run the colours in under the stone
        bw = blur(w, r)
        bc = np.stack([blur(c[..., i], r) for i in range(3)], -1)
        new = w < .5
        c[new] = (bc / np.maximum(bw, 1e-4)[..., None])[new] * (bw[new] > 1e-3)[:, None]
        w = np.where(new, np.minimum(bw * 50, 1), w)
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    x, y = ((xx + .5) / n * 2 - 1) * half, (1 - (yy + .5) / n * 2) * half
    rad, ang = np.hypot(x, y), np.mod(np.arctan2(y, x), 2 * np.pi)
    table = rng(seed).normal(0, 1, (8192, 4)).astype(np.float32)
    # quarries: lozenges in (angle, radius), so they fan out with the petals
    m = np.where(rad > 1.45, 72, 24).astype(np.float32)
    u = ang / (2 * np.pi) * m
    v = np.where(rad > 1.45, (rad - 1.45) / .235, rad / .33)
    pa, pb = u + v, u - v
    ia, ib = np.floor(pa), np.floor(pb)
    fa, fb = pa - ia, pb - ib
    per = 2 * np.pi * rad / m                                      # metres a lozenge is wide
    d = np.minimum(np.minimum(fa, 1 - fa), np.minimum(fb, 1 - fb)) * per * .7
    pid = (np.mod(ia, m) * 31 + np.mod(ib, m) * 577 + (rad > 1.45) * 2741).astype(int) % 8192
    t = table[pid]
    c = c * (1 + .13 * t[..., :1]) * (1 + t[..., 1:2] * np.array([.03, .0, -.10], np.float32))
    amber = lin(srgb(0xF0A03C))
    c = np.where((t[..., 2:3] > 1.15) & (rad[..., None] > 1.45), mix(c, amber, .55), c)
    red = lin(srgb(0xE8902F))
    c = np.where((t[..., 2:3] > .9) & (rad[..., None] < 1.40), mix(c, red, .55), c)
    ripple = noise(n, n, 2.0, 12, 90, seed * 100 + 1)
    lead = 1 - smooth(d, .006, .013)
    near = np.exp(-np.maximum(d - .010, 0) / .025)
    inside = smooth(blur(thru, 9), .45, 1.0)                        # 0 at the stone, 1 well inside a pane
    glow = 1.10 - .22 * smooth(rad, .4, 2.5)
    c = c * (1 + .06 * ripple)[..., None] * glow[..., None] * (1 - .22 * near)[..., None] * (.62 + .38 * inside)[..., None]
    c = c * (1 - .80 * lead)[..., None]
    save(os.path.join(OUT, "HK_Rose.png"), enc(c))
    print("HK_Rose mean", (enc(c.reshape(-1, 3).mean(0)) * 255).astype(int))


MAKERS = {"blocks": blocks, "stone": stone, "marble": marble, "carpet": carpet, "velvet": velvet, "gold": gold, "wood": wood, "glass": glass, "rose": rose}

if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for name in sys.argv[2:] or list(MAKERS):
        t0 = time.time()
        MAKERS[name]()
        print(f"  {name} {time.time() - t0:.1f} s", flush=True)

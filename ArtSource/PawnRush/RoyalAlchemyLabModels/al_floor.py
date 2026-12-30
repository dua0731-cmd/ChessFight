"""Royal alchemy lab (R1122): the hall's floor, 2026-12-29, after concept C (the user, with its crop: "바닥도 이런식으로 만들어 줬으면 좋겠어 재질도").

    blender -b --factory-startup --python al_floor.py -- check | concept | game | near      (far_: the far model)

Split slabs, each a stone of its own, over a dark bed; the emblem in front of the still: a double gold ring with six discs of
metal, triangle, square, sun and moon; molten metal in the joints and in rivers where slabs are gone. Three quarters have a colour
each, the user's (12-29: "왼쪽이 흰색 오른쪽이 금색 북쪽이 초록색으로 해줘"): silver in the west, gold in the east, green in the north; dark
lead by the entry. The colours are the mesh's own on one stone (AL_FloorStone). All of it is a
picture: the builder's floor under it stays the collider, 9 m below the entry, and nobody stands on it for long.

x, y round the hall's middle (y = Unity z - 40), z = height; slab tops at FLOOR.
"""
import math, os, sys
import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
if "--" not in sys.argv:
    sys.argv += ["--", "none"]
import al_test_pieces as T        # noqa: E402
import al_stem as S               # noqa: E402

FLOOR, HALL, UP = -9.0, 39.7, (0, 0, 1)
OUT = os.path.join(HERE, "stills", "floor")
MEAN = np.array((.445, .386, .418))                               # AL_FloorStone's own mean, linear (al_mineral.py keeps the three floors near it)
MID, RING1, RING0 = np.array((0.0, -21.0)), 16.5, 14.9            # the emblem
# What stands on the floor: no slab wholly under it, shade round it (x, y, radius).
STANDS = [(0, 6, 9.9), (-29, 10, 7.9), (29, 2, 7.9), (-3.5, 26, 4.3), (0, 34.6, 3.3)]

SILVER, GREEN, GOLD, HOT = (.62, .78, 1.0), (.05, .80, .30), (1.0, .50, .07), (1.0, .72, .22)
# Rivers of melt: (points, widest, colour, colour at the end). The melt lies under the slabs and shows wherever there are none.
RIVERS = [
    ([(-34, 1.5), (-32, -3.5), (-28.2, -7), (-26.6, -11), (-22.4, -13.6), (-19.6, -17.2), (-18.4, -21)], 1.9, SILVER, SILVER),
    ([(-37.4, 6), (-37.2, 13), (-33, 19.6), (-26, 21.8), (-18.5, 20.6), (-13, 17)], 1.1, SILVER, SILVER),
    ([(-20.4, 7), (-16.4, 5), (-13.4, 1.5), (-12.6, -3)], .6, SILVER, SILVER),
    ([(33.4, -6.4), (30.4, -9.6), (26.4, -9.8), (23.8, -12.6), (20.6, -13.8), (18.6, -17.4), (16.4, -20.8), (15.2, -25), (11.4, -29.6)], 1.8, GOLD, HOT),
    ([(37.4, -2), (37.6, 5), (34, 12.4), (27.4, 15)], 1.0, GOLD, GOLD),
    ([(20.4, -1.6), (16.4, -4.6), (13.6, -9)], .6, GOLD, GOLD),
    ([(-20, 27.6), (-12.4, 30), (-5, 28.4), (4.6, 30.6), (11.6, 32.4), (19, 28.4), (25.4, 24.6), (29.4, 18.6)], 1.5, GREEN, GREEN),
    ([(4.4, 18.6), (10.6, 20.6), (17, 18.4), (23, 20)], .9, GREEN, GREEN),
    ([(-14.6, 23), (-9.4, 24.8), (-6.8, 19.6)], .7, GREEN, GREEN),
]
# Cracks with gold in them, along the emblem's outer sides.
CRACKS = [
    ([(-27.4, -13.4), (-23.4, -16.2), (-20.8, -20.4), (-18.8, -22.6), (-17.6, -27), (-14.4, -30.6), (-10.6, -34)], .20, HOT, GOLD),
    ([(-20.8, -20.4), (-24.4, -22.6), (-26.6, -26)], .13, GOLD, GOLD),
    ([(-14.4, -30.6), (-17.2, -33.8)], .11, GOLD, GOLD),
    ([(15.2, -25), (19.4, -26.6), (22.8, -30)], .15, HOT, GOLD),
    ([(18.6, -17.4), (23, -18.8), (27.4, -23)], .16, GOLD, HOT),
    ([(11.4, -29.6), (8.4, -33), (7.6, -36.6)], .16, HOT, GOLD),
    ([(26.4, 9.8), (22, 12.6), (16.6, 12)], .13, HOT, GOLD),
]
SECTORS = ("North", "NorthEast", "SouthEast", "South", "SouthWest", "NorthWest")
PARTS = {}


def step(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def wave(p, s, seed):
    """A smooth noise -1..1 of the position alone, so that neighbours agree."""
    x, y = np.asarray(p, float)[..., 0] / s, np.asarray(p, float)[..., 1] / s
    return (np.sin(x * 2.1 + seed) * np.cos(y * 1.7 - seed * 1.3) + np.sin(x * 4.3 - y * 3.1 + seed * 2.1) * .6 + np.cos(x * 7.7 + y * 8.9 + seed) * .4) / 2


def quarters(p):
    """How much of each quarter's colour lies at p: silver, gold, green. The same in Unity: AlchemyZone.hlsl."""
    x, y = np.asarray(p, float)[..., 0], np.asarray(p, float)[..., 1]
    north = step(10, 25, y)
    side = step(-29, -9, y) * (1 - north)
    return np.stack((step(5, 22, -x) * side, step(3, 19, x) * side, north), -1)


def tint(p):
    """The stone's colour there, over the tile's own."""
    p = np.asarray(p, float)
    w = quarters(p) * (1 + .35 * wave(p, 5.0, 2.0))[..., None]
    lead = np.array((.092, .080, .096)) / MEAN
    cols = np.array(((.52, .52, .60), (.56, .310, .080), (.075, .300, .155))) / MEAN
    out = lead * (1 - np.clip(w.sum(-1), 0, 1))[..., None] + (w[..., None] * cols).sum(-2)
    return np.clip(out * (1 + .16 * wave(p, 2.6, 5.0))[..., None], .02, 1.25)


def shade(p):
    """Darker close to what stands there, and out at the wall."""
    p, s = np.asarray(p, float), 1.0
    for x, y, r in STANDS:
        s = s * (1 - .55 * np.exp(-np.maximum(0, np.hypot(p[..., 0] - x, p[..., 1] - y) - r) / 1.1))
    return s * (1 - .5 * np.exp(-np.maximum(0, HALL - np.hypot(p[..., 0], p[..., 1])) / 1.3))


def curve(pts, every):
    """Catmull-Rom through pts, a point each `every` metres."""
    P = np.array(pts, float)
    P = np.vstack((2 * P[0] - P[1], P, 2 * P[-1] - P[-2]))
    out = []
    for a, b, c, d in zip(P[:-3], P[1:-2], P[2:-1], P[3:]):
        n = max(1, int(math.dist(b, c) / every))
        for t in np.arange(n) / n:
            out.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return np.array(out + [P[-2]])


def streams():
    """[(points, half widths, colours, river?)] each .45 m, wandering a little."""
    out = []
    for river, group in ((True, RIVERS), (False, CRACKS)):
        for k, (pts, wide, c0, c1) in enumerate(group):
            q = curve(pts, .45)
            d = np.gradient(q, axis=0)
            d /= np.linalg.norm(d, axis=1)[:, None]
            side = np.stack((-d[:, 1], d[:, 0]), 1)
            t = np.linspace(0, 1, len(q))
            q = q + side * (wave(q, 1.1 if river else .55, k) * (.40 if river else .22))[:, None]
            ends = step(0, .06, t) * (1 - step(.72, 1.0, t) * .92) if river else 1 - .7 * step(.6, 1, t)
            w = wide / 2 * ends * (1 + .45 * wave(q, 2.2, k + 7.0))
            col = np.array(c0) * (1 - step(.5, .92, t))[:, None] + np.array(c1) * step(.5, .92, t)[:, None]
            out.append((q, np.maximum(w, .03), col, river))
    return out


STREAMS = streams()
ALONG = np.vstack([q for q, *_ in STREAMS])
WIDE = np.concatenate([w for _, w, *_ in STREAMS])
KIND = np.concatenate([np.full(len(q), r) for q, _, _, r in STREAMS])


def melt(p):
    """Metres from the nearest melt's edge (under 0: in it) and how hot the joints are there, 0..1."""
    d = np.hypot(ALONG[:, 0] - p[0], ALONG[:, 1] - p[1]) - WIDE
    i = int(np.argmin(d))
    return d[i], KIND[i], math.exp(-max(0.0, d[i]) / (.95 if KIND[i] else .45))


# ------------------------------------------------------------------ the slabs

def seeds(rng):
    """Points no nearer than d(p) to one another: big slabs, small ones where the melt broke them."""
    cell, grid, pts = 1.0, {}, []
    tries = rng.uniform(-HALL - 1.2, HALL + 1.2, (15000, 2))
    tries = tries[np.hypot(tries[:, 0], tries[:, 1]) < HALL + 1.2]
    for p in tries:
        near = melt(p)[0]
        d = (.80 + 1.55 * float(step(.2, 2.8, near))) * float(np.clip(math.exp(rng.normal(0, .48)), .42, 1.9))
        gx, gy = int(p[0] // cell), int(p[1] // cell)
        if all(math.dist(p, q) >= (d + e) / 2 for i in range(gx - 5, gx + 6) for j in range(gy - 5, gy + 6) for q, e in grid.get((i, j), ())):
            grid.setdefault((gx, gy), []).append((p, d))
            pts.append(p)
    return np.array(pts)


def cells(pts):
    """Each point's Voronoi cell, counterclockwise."""
    for i, p in enumerate(pts):
        d = pts - p
        order = np.argsort((d ** 2).sum(1))[1:60]
        poly = [p + np.array(q) for q in ((-6, -6), (6, -6), (6, 6), (-6, 6))]
        for j in order:
            n, mid = d[j], (pts[j] + p) / 2
            if np.linalg.norm(n) / 2 > max(math.dist(p, q) for q in poly):
                break
            s = [float(np.dot(q - mid, n)) for q in poly]
            out = []
            for k in range(len(poly)):
                a, b, sa, sb = poly[k], poly[(k + 1) % len(poly)], s[k], s[(k + 1) % len(poly)]
                if sa <= 0:
                    out.append(a)
                if (sa < 0 < sb) or (sb < 0 < sa):
                    out.append(a + (b - a) * (sa / (sa - sb)))
            poly = out
        a0 = math.atan2(p[1], p[0])
        for a in (np.arange(-4, 5) * math.radians(4) + a0 if np.hypot(*p) > HALL - 8 else ()):      # none out through the wall
            u = np.array((math.cos(a), math.sin(a)))
            out, s = [], [float(q @ u) - HALL - .3 for q in poly]
            for k in range(len(poly)):
                x, y, sx, sy = poly[k], poly[(k + 1) % len(poly)], s[k], s[(k + 1) % len(poly)]
                if sx <= 0:
                    out.append(x)
                if (sx < 0 < sy) or (sy < 0 < sx):
                    out.append(x + (y - x) * (sx / (sx - sy)))
            poly = out
        q = [poly[k] for k in range(len(poly)) if math.dist(poly[k], poly[k - 1]) > .05]
        if len(q) > 2:
            yield i, np.array(q)


def ragged(poly, lo):
    """Long sides broken once or twice, the same way for both neighbours."""
    out = []
    for a, b in zip(poly, np.roll(poly, -1, 0)):
        out.append(a)
        long_, flip = math.dist(a, b), tuple(a) > tuple(b)
        if long_ < .55 or lo:
            continue
        a_, b_ = (b, a) if flip else (a, b)
        n = np.array((-(b_ - a_)[1], (b_ - a_)[0])) / long_
        ts = (.2, .4, .6, .8) if long_ > 2.2 else (.27, .5, .76) if long_ > 1.3 else (.5,)
        mids = [a_ + (b_ - a_) * t + n * float(np.clip(wave(a_ + (b_ - a_) * t, .31, 3.0), -1, 1)) * min(.17, long_ * .11) for t in ts]
        out += mids[::-1] if flip else mids
    return np.array(out)


def inset(poly, g):
    e = np.roll(poly, -1, 0) - poly
    e /= np.maximum(1e-6, np.linalg.norm(e, axis=1))[:, None]
    n = np.stack((-e[:, 1], e[:, 0]), 1)                          # inward: counterclockwise
    q = n + np.roll(n, 1, 0)
    return poly + q * (g / np.maximum(.35, (q * n).sum(1)))[:, None], -n


def slabs(lo):
    rng = np.random.default_rng(122)
    pts = seeds(rng)
    made = {}
    for i, poly in cells(pts):
        r2 = np.random.default_rng(9000 + i)
        c = poly.mean(0)
        if np.hypot(*c) > HALL + .2 or any(max(math.dist(q, s[:2]) for q in poly) < s[2] for s in STANDS):
            continue
        near, river, heat = melt(c)
        if river and near < -.02 or any(river and melt(q)[0] < -.55 for q in poly):
            continue                                              # gone: the melt lies open there
        inside = np.hypot(*(c - MID)) < RING1 + .3
        a = math.degrees(math.atan2(c[0], c[1])) % 360
        part = "Emblem" if inside else SECTORS[int(((a + 30) % 360) // 60)]
        m = made.setdefault(part, S.new(lo))
        w = quarters(c)
        mat = "AL_Floor" + ("Silver", "Gold", "Green")[int(np.argmax(w))] if w.max() > .12 else "AL_FloorGold"
        poly = ragged(poly, lo)
        gap, bev = .011 + .045 * heat, .024 + .02 * r2.random()
        rim, out = inset(poly, gap)
        top, _ = inset(poly, gap + bev)
        sink = r2.uniform(-.006, .006) - (r2.uniform(0, .05) if heat > .35 and not inside else 0)
        lean = r2.normal(0, .003 if inside else .010 + .035 * heat, 2)
        up = np.array((-lean[0], -lean[1], 1.0)) / math.hypot(1, *lean)
        z = lambda q: FLOOR + sink + float(np.dot(q - c, lean))
        off, turn = r2.uniform(-.12, .12, 2), .3                  # one bed of rock that split: the picture runs on over the joints
        cs, sn = math.cos(turn), math.sin(turn)
        uv = lambda q: (q[0] * cs - q[1] * sn + off[0], q[0] * sn + q[1] * cs + off[1])
        tone = r2.uniform(.93, 1.05)
        ink = lambda q, k: np.append(tint(q) * tone * k * shade(q), 0)

        def tri(p, n, u, col):
            m.poly(p, n, u, mat)
            cols.extend(col)
        cols = m.__dict__.setdefault("ink", [])
        n = len(top)
        mid = (*c, z(c))
        for k in range(n):
            j = (k + 1) % n
            if np.cross(np.append(top[k] - c, 0), np.append(top[j] - c, 0))[2] < 1e-4:
                continue                                          # the joint ate this corner
            hot = [.16 * heat ** 2] * 3
            p = [(*top[k], z(top[k])), (*top[j], z(top[j])), mid]
            g = [ink(top[k], .90), ink(top[j], .90), ink(c, 1.0)]
            g[0][3], g[1][3] = hot[0], hot[1]
            order(m, p, [up] * 3, [uv(top[k]), uv(top[j]), uv(c)], g, mat)
            if lo:
                continue
            ek = out[k] + out[k - 1]
            ej = out[j] + out[k]
            nk, nj = [np.array((*(e / np.linalg.norm(e)), .75)) for e in (ek, ej)]
            a, b = (*rim[k], z(rim[k]) - .024), (*rim[j], z(rim[j]) - .024)
            ca, cb = ink(rim[k], .50), ink(rim[j], .50)
            ca[3], cb[3] = .55 * heat, .55 * heat
            order(m, [a, b, p[1]], [nk, nj, up], [uv(rim[k]), uv(rim[j]), uv(top[j])], [ca, cb, g[1]], mat)
            order(m, [a, p[1], p[0]], [nk, up, up], [uv(rim[k]), uv(top[j]), uv(top[k])], [ca, g[1], g[0]], mat)
            if heat > .10:                                        # its side, lit by the melt
                a2, b2 = (*rim[k], FLOOR - .14), (*rim[j], FLOOR - .14)
                da, db = ink(rim[k], .30), ink(rim[j], .30)
                da[3], db[3] = heat, heat
                sk, sj = nk * (1, 1, .1), nj * (1, 1, .1)
                order(m, [a2, b2, b], [sk, sj, sj], [uv(rim[k]), uv(rim[j]), (uv(rim[j])[0], uv(rim[j])[1] + .1)], [da, db, cb], mat)
                order(m, [a2, b, a], [sk, sj, sk], [uv(rim[k]), (uv(rim[j])[0], uv(rim[j])[1] + .1), (uv(rim[k])[0], uv(rim[k])[1] + .1)], [da, cb, ca], mat)
    return made


def order(m, p, n, u, col, mat):
    """A triangle and its corners' colours (m.poly keeps the corners' own order)."""
    m.poly(p, n, u, mat)
    m.ink += [tuple(c) for c in col]


def finish(m, name):
    """Triangles, their colours as al_test_pieces.object writes them; not through al_light.py: the slabs are as light as they are meant."""
    f, u, k, i = [], [], [], 0
    for q, mt in zip(m.f, m.m):
        for t in range(1, len(q) - 1):
            f.append([q[0], q[t], q[t + 1]])
            u += [m.uv[i], m.uv[i + t], m.uv[i + t + 1]]
            k.append(mt)
        i += len(q)
    m.f, m.uv, m.m = f, u, k
    if getattr(m, "ink", None):
        c = np.array(m.ink, float)
        assert len(c) == len(m.v), (name, len(c), len(m.v))
        m.c, m.glow = c[:, :3].tolist(), c[:, 3].tolist()
    os.environ["AL_HEAVY"] = "1"
    try:
        return m.object(name)
    finally:
        del os.environ["AL_HEAVY"]


# ------------------------------------------------------------------ the emblem

def strip(m, pts, half, h, mat, closed=False):
    """A raised inlay with sloping sides along pts."""
    P = np.array(pts, float)
    d = (np.roll(P, -1, 0) - np.roll(P, 1, 0)) if closed else np.gradient(P, axis=0)
    d /= np.linalg.norm(d, axis=1)[:, None]
    n = np.stack((-d[:, 1], d[:, 0]), 1)
    s = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))))
    prof = [(-half, -.03), (-half + .035, h), (half - .035, h), (half, -.03)]
    for i in range(len(P) if closed else len(P) - 1):
        j = (i + 1) % len(P)
        si, sj = s[i], s[j] if j else s[i] + math.dist(P[i], P[0])
        for (a, za), (b, zb), lean in zip(prof[:-1], prof[1:], (-1, 0, 1)):
            ni, nj = [np.array((*(n[e] * lean), .9 if lean else 1)) for e in (i, j)]
            m.poly([(*(P[i] + n[i] * a), FLOOR + za), (*(P[j] + n[j] * a), FLOOR + za), (*(P[j] + n[j] * b), FLOOR + zb), (*(P[i] + n[i] * b), FLOOR + zb)],
                   [ni, nj, nj, ni], [(si, a), (sj, a), (sj, b), (si, b)], mat)


def bar(m, a, b, half, h, mat):
    """A straight inlay between two corners, run on so that corners close."""
    a, b = np.array(a, float), np.array(b, float)
    e = (b - a) / np.linalg.norm(b - a) * half * .98
    strip(m, [a - e, b + e], half, h, mat)


def ridge(m, foot, tip, half, h, mat, bend=0.0, n=1):
    """A ray: broad at the foot, to a point, a ridge along it; bend: it winds."""
    foot, tip = np.array(foot, float), np.array(tip, float)
    d = tip - foot
    s = np.array((-d[1], d[0])) / np.linalg.norm(d)
    ts = np.linspace(0, 1, n + 1)
    mid = [foot + d * t + s * bend * math.sin(t * 2 * math.pi) for t in ts]
    for i in range(n):
        for sg in (-1, 1):
            wa, wb = half * (1 - ts[i]) * sg, half * (1 - ts[i + 1]) * sg
            p = [(*(mid[i] + s * wa), FLOOR), (*(mid[i + 1] + s * wb), FLOOR), (*mid[i + 1], FLOOR + h * (1 - .6 * ts[i + 1])), (*mid[i], FLOOR + h * (1 - .6 * ts[i]))]
            m.poly(p, [np.array((*(s * sg * .55), 1.0))] * 4, [(q[0], q[1]) for q in p], mat)


def signs(lo):
    m = S.new(lo)
    G = "AL_GoldSheet"
    around = lambda r, n: [MID + r * np.array((math.cos(t), math.sin(t))) for t in np.linspace(0, 2 * math.pi, n, endpoint=False)]
    strip(m, around(RING1, 48 if lo else 132), .16, .035, G, True)
    strip(m, around(RING0, 48 if lo else 132), .13, .032, G, True)
    a, b, c = MID + (0, RING0 - .1), MID + (-12.6, -7.3), MID + (12.6, -7.3)
    for p, q in ((a, b), (b, c), (c, a)):
        bar(m, p, q, .12, .030, G)
    q = [MID + e for e in ((-5.2, -6.2), (5.2, -6.2), (5.2, 4.0), (-5.2, 4.0))]
    for i in range(4):
        bar(m, q[i], q[(i + 1) % 4], .10, .028, G)
    sun = MID + (-9.6, 3.2)
    S.lathe(m, (*sun, FLOOR), UP, [(1.16, -.02), (1.12, .05), (1.02, .06), (.97, .035), (.92, .04), (.6, .10), (.3, .125), (0, .13)], 18 if lo else 40, G)
    for i in range(16):
        t = 2 * math.pi * i / 16
        e = np.array((math.cos(t), math.sin(t)))
        long_ = i % 2 == 0
        ridge(m, sun + e * 1.22, sun + e * (2.75 if long_ else 2.2), .27 if long_ else .17, .075, G, 0 if long_ else .09, 1 if long_ or lo else 5)
    moon = MID + (11.0, 3.2)
    n = 8 if lo else 22
    R1, R2, dx = 1.95, 1.62, .78                                  # the crescent opens to the east, as in the picture
    half = math.acos((R1 * R1 + dx * dx - R2 * R2) / (2 * R1 * dx))
    outer = [moon + R1 * np.array((math.cos(t), math.sin(t))) for t in np.linspace(half, 2 * math.pi - half, n + 1)]
    h2 = math.atan2(R1 * math.sin(half), R1 * math.cos(half) - dx)
    inner = [moon + (dx, 0) + R2 * np.array((math.cos(t), math.sin(t))) for t in np.linspace(h2, 2 * math.pi - h2, n + 1)]
    for i in range(n):
        ca, cb = (outer[i] * .55 + inner[i] * .45), (outer[i + 1] * .55 + inner[i + 1] * .45)
        ha, hb = [.09 * min(1, math.dist(outer[k], inner[k]) / .6) for k in (i, i + 1)]
        for e in (outer, inner):
            sl = [np.append((e[k] - q_) / max(.05, np.linalg.norm(e[k] - q_)) * .5, 1.0) for k, q_ in ((i, ca), (i + 1, cb))]
            p = [(*e[i], FLOOR - .02), (*e[i + 1], FLOOR - .02), (*cb, FLOOR + hb), (*ca, FLOOR + ha)]
            m.poly(p, [sl[0], sl[1], (0, 0, 1), (0, 0, 1)], [(w[0], w[1]) for w in p], G)
    n = 22 if lo else 48                                          # the metals on the ring: top to bottom, west then east
    for deg, mat in ((128, G), (180, "AL_SilverSheet"), (232, "AL_LeadSheet"), (52, G), (0, "AL_Verdigris"), (-52, "AL_CopperSheet")):
        o = (*(MID + (RING0 + RING1) / 2 * np.array((math.cos(math.radians(deg)), math.sin(math.radians(deg))))), FLOOR)
        S.lathe(m, o, UP, [(1.86, -.03), (1.84, .10), (1.76, .17), (1.62, .19), (1.52, .15), (1.48, .09)], n, G)
        S.lathe(m, o, UP, [(1.49, .09), (1.38, .15), (1.10, .24), (.70, .32), (.30, .355), (0, .36)], n, mat)
    rng = np.random.default_rng(77)                               # nuggets, in the east and where the gold runs out
    spots = [(q, .22) for q, w, c, r in ((STREAMS[k]) for k in (3, 4, 5)) for q in q[::3]] + [(q, .13) for q, *_ in (STREAMS[9], STREAMS[14]) for q in q[len(q) // 2::7]]
    for q, size in spots:
        for _ in range(2 if size > .2 else 1):
            nugget(m, q + rng.normal(0, 1.7 if size > .2 else .9, 2), size * rng.uniform(.55, 1.7), rng)
    m.ink = [(*(np.ones(3) * float(shade(np.array(v[:2])))), 0.0) for v in m.v]
    return m


def nugget(m, at, r, rng):
    if any(math.dist(at, s[:2]) < s[2] + .5 for s in STANDS) or np.hypot(*at) > 37:
        return
    k, t0 = 5, rng.uniform(0, 6)
    ringp = lambda q, z, tw: [np.array((at[0] + r * q * rng.uniform(.75, 1.2) * math.cos(t0 + tw + 2 * math.pi * i / k), at[1] + r * q * rng.uniform(.75, 1.2) * math.sin(t0 + tw + 2 * math.pi * i / k), FLOOR + r * z * rng.uniform(.8, 1.2))) for i in range(k)]
    low, mid, top = ringp(.8, -.15, 0), ringp(1.0, .45, .3), np.array((*(at + rng.normal(0, .25 * r, 2)), FLOOR + r * 1.15))
    c = np.array((*at, FLOOR + .3 * r))
    for i in range(k):
        j = (i + 1) % k
        for p in ((low[i], low[j], mid[j]), (low[i], mid[j], mid[i]), (mid[i], mid[j], top)):
            n = np.cross(p[1] - p[0], p[2] - p[0])
            n = n if np.dot(n, sum(p) / 3 - c) > 0 else -n
            m.poly(p, [n] * 3, [(q[0] * 1.3, q[1] * 1.3 + q[2]) for q in p], "AL_GoldSheet")


# ------------------------------------------------------------------ the melt

def ribbon(m, q, w, col, z, power, spread):
    """Along q, w to each side and `spread` m beyond, fading out. uv: across -1..1, metres along; alpha: how much it covers."""
    d = np.gradient(q, axis=0)
    d /= np.linalg.norm(d, axis=1)[:, None]
    n = np.stack((-d[:, 1], d[:, 0]), 1)
    s = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))))
    ends = np.minimum(1, np.minimum(np.arange(len(q)), np.arange(len(q))[::-1]) / 3)
    rows = []
    for i in range(len(q)):
        full = w[i] + spread
        rows.append([(q[i] + n[i] * full * t, (t, s[i]), (*(col[i] * power * (1 if abs(t) < .9 else .5)), (0 if abs(t) > .9 else 1) * ends[i])) for t in (-1, -.5, 0, .5, 1)])
    for a, b in zip(rows[:-1], rows[1:]):
        for k in range(4):
            e = (a[k], a[k + 1], b[k + 1], b[k])
            for t in ((0, 1, 2), (0, 2, 3)):
                m.poly([(*e[v][0], z) for v in t], [UP] * 3, [e[v][1] for v in t], "AL_Flow")
                m.ink += [e[v][2] for v in t]


def flows(lo):
    """Under the slabs the melt itself; over them thin veils of it round the two athanors and on the way out (concept C's swirls)."""
    out = {}
    for q, w, col, river in STREAMS:
        c = q.mean(0)
        m = out.setdefault("FlowNorth" if c[1] > 14 else "FlowWest" if c[0] < 0 else "FlowEast", S.new(lo))
        m.__dict__.setdefault("ink", [])
        pick = np.unique(np.append(np.arange(0, len(q), 3 if lo else 1), len(q) - 1))
        ribbon(m, q[pick], w[pick], col[pick], FLOOR - .085, 1.0, 1.1 if river else .55)
    rng = np.random.default_rng(31)

    def veil(part, c, r, a0, a1, wide, col, drift):
        t = np.radians(np.linspace(a0, a1, 9))
        rr = r + drift * np.linspace(0, 1, 9) + rng.normal(0, .35, 9)
        q = curve(np.stack((c[0] + rr * np.cos(t), c[1] + rr * np.sin(t)), 1), 1.8 if lo else .7)
        if np.max(np.hypot(q[:, 0], q[:, 1])) > 38.2:
            q = q[np.hypot(q[:, 0], q[:, 1]) < 38.2]
        if len(q) < 6:
            return
        w = wide * (np.sin(np.linspace(.15, math.pi - .1, len(q))) ** .7) * (1 + .3 * wave(q, 2.5, r))
        m = out[part]
        n0 = len(m.ink)
        ribbon(m, q, w, np.tile(np.array(col), (len(q), 1)), FLOOR + .045 + .004 * rng.integers(0, 5), 1.0, .0)
        m.ink[n0:] = [(*e[:3], e[3] * .42) for e in m.ink[n0:]]
    for k in range(9):
        veil("FlowWest", (-29, 10), 9.4 + k * .85, (k * 67) % 360 - 60, (k * 67) % 360 + 60 + 9 * (k % 4), .30 + .10 * (k % 3), SILVER, 2.2)
        veil("FlowEast", (29, 2), 9.4 + k * .85, (k * 71) % 360 + 40, (k * 71) % 360 + 150 + 9 * (k % 4), .30 + .10 * (k % 3), GOLD, 2.0)
    for k in range(12):
        veil("FlowNorth", (-2 + 3 * (k % 3), 8), 13.5 + k * 1.55, 28 + (k * 23) % 62, 88 + (k * 23) % 62, .40 + .14 * (k % 3), GREEN, 2.6)
    return out


def bed(lo):
    m = S.new(lo)
    m.ink = []
    n = 24 if lo else 72
    ring = [(HALL + .4) * np.array((math.cos(2 * math.pi * i / n), math.sin(2 * math.pi * i / n))) for i in range(n)]
    for i in range(n):
        order(m, [(0, 0, FLOOR - .12), (*ring[i], FLOOR - .12), (*ring[(i + 1) % n], FLOOR - .12)], [UP] * 3, [(0, 0), tuple(ring[i]), tuple(ring[(i + 1) % n])], [(.10, .09, .10, 0)] * 3, "AL_FloorGold")
    return m


# ------------------------------------------------------------------ materials for the stills, build

def stones():
    if "AL_Flow" not in bpy.data.materials:
        m = bpy.data.materials.new("AL_Flow")
        m.use_nodes = True
        nt = m.node_tree
        out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
        at, em, cl, mix = [nt.nodes.new("ShaderNode" + k) for k in ("Attribute", "Emission", "BsdfTransparent", "MixShader")]
        at.attribute_name = "Color"
        nt.links.new(at.outputs["Color"], em.inputs[0])
        nt.links.new(at.outputs["Alpha"], mix.inputs[0])
        nt.links.new(cl.outputs[0], mix.inputs[1])
        nt.links.new(em.outputs[0], mix.inputs[2])
        nt.links.new(mix.outputs[0], out.inputs[0])


def build(lo=False):
    PARTS.clear()
    stones()
    tag = "_LOD1" if lo else ""
    for n, m in {**slabs(lo), "Signs": signs(lo), **flows(lo), "Bed": bed(lo)}.items():
        PARTS[n] = finish(m, "AL_Floor_" + n + tag)


def shoot(what):
    lo, what = what.startswith("far_"), what.replace("far_", "")
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    T.A.rk.LIB = T.A.LIB
    sc, cam = T.A.jw._studio(T.k, 1400, 1000)
    build(lo)
    V = T.k.Vector
    for o in [o for o in sc.objects if o.type == "LIGHT"]:
        bpy.data.objects.remove(o)
    for x, y, r in STANDS:                                        # stand-ins for what stands there
        bpy.ops.mesh.primitive_cylinder_add(radius=r, depth=12, location=(x, y, FLOOR + 5.9), vertices=48)
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, -21, -1), scale=(6, 26, .8))
    s = bpy.data.lights.new("sun", "SUN")
    s.energy, s.angle = 3.0, .2
    o = bpy.data.objects.new("sun", s)
    sc.collection.objects.link(o)
    o.rotation_euler = V((14, 20, -30)).to_track_quat("-Z", "Y").to_euler()
    eye, to, lens = {"concept": ((0, -58, 62), (0, 2, -9), 34), "game": ((-3, -34, 5), (-9, -14, -9), 26), "near": ((-22, -24, -3), (-19, -14, -9), 30), "east": ((8, -26, 6), (24, -6, -9), 26), "north": ((-6, 8, 21), (8, 26, -9), 24)}[what]
    cam.data.lens, cam.location, cam.data.clip_end = lens, eye, 400
    cam.rotation_euler = (V(to) - V(eye)).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, ("far_" if lo else "") + what + ".png")
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1]
    if a == "vitriol":                                            # the red crystal's picture in green, and in white
        import al_textures as X
        c = X.rt.load_png(os.path.join(HERE, "textures", "AL_Cinnabar.png"))
        lo_, hi_ = c.min(-1), c.max(-1)
        green = np.stack((lo_ * .85 + .10 * hi_, hi_ * .86, lo_ * .8 + .34 * hi_), -1)
        X.rt.save_png(np.clip(green, 0, 1).astype(np.float32), os.path.join(HERE, "textures", "AL_Vitriol.png"))
        ice = np.stack((hi_ * .86 + .06, hi_ * .92 + .07, hi_ * .96 + .10), -1)
        X.rt.save_png(np.clip(ice, 0, 1).astype(np.float32), os.path.join(HERE, "textures", "AL_Quartz.png"))
    elif a == "check":
        for lo in (False, True):
            bpy.ops.wm.read_factory_settings(use_empty=True)
            T.A.rk.LIB = T.A.LIB
            build(lo)
            print("AL_FLOOR", "far" if lo else "near", sum(len(o.data.polygons) for o in PARTS.values()), {n: len(o.data.polygons) for n, o in PARTS.items()})
    else:
        shoot(a)

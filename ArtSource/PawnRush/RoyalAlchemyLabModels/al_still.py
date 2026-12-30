"""Royal alchemy lab (R1122), the still in the hall's middle: cauldron, neck, helmet with its lid, the beak pipe, and the three
floors it carries (front plate, neck ring, top deck), 2026-12-29. Blender only, not in Unity yet.

    blender -b --factory-startup --python al_still.py -- check (or near, far) | whole | south | deck | high | under | ring | copper | swan | dome | seam (far_high ... = the far model)

Placed like al_hall.py (x, y = Unity z - 40, z = height). Walked faces, the neck's radius and the vents are the builder's
(RoyalAlchemyLabBuilder.TheStill). The lid is an object of its own, its pivot on the safety valve's rim (HelmetLid lifts it).
"""
import math, os, sys
import bpy
import numpy as np
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import al_test_pieces as T        # noqa: E402
import al_hall as H               # noqa: E402
import al_stem as S               # noqa: E402
import al_ao                      # noqa: E402
import al_crack                   # noqa: E402

IRON, LIGHT, BRASS, SLAB, LEAD, COPPER = "AL_Iron", "AL_IronLight", "AL_BrassSheet", "AL_Walkway", "AL_LeadSheet", "AL_CopperSheet"
CX, CY, FLOOR, CEIL = 0.0, 6.0, -9.0, 34.0
BODY, NECK = 10.0, 4.0
WAIST, RISE = -2.4, 8.0                                             # the dome: from the drum's rim up to under the neck's collar
L1, L2, L4 = 4.4, 8.8, 17.6
UP = (0, 0, 1)
OUT = os.path.join(HERE, "stills", "still")


def at(r, deg, z=None):
    a = math.radians(deg)
    p = (CX + r * math.cos(a), CY + r * math.sin(a))
    return p if z is None else (*p, z)


def curve(pts, n):
    """A smooth line through pts (Catmull-Rom), n steps a span."""
    p = np.array(pts, float)
    p = np.concatenate([[2 * p[0] - p[1]], p, [2 * p[-1] - p[-2]]])
    out = []
    for i in range(1, len(p) - 2):
        for t in np.linspace(0, 1, n, endpoint=False):
            a, b, c, d = p[i - 1:i + 3]
            out.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return out + [p[-2]]


def turned(m, prof, seg, mat, c=(CX, CY), z0=0.0):
    """prof [(radius, z)] turned round a standing axis, shaded smooth along it."""
    prof = [np.array(q, float) for q in prof]
    if m.lo:
        seg = max(12, seg // 2)
        prof = prof[::2] + ([prof[-1]] if len(prof) % 2 == 0 else [])
    tile = T.INFO[mat]["tile"]
    wrap = max(1, round(2 * math.pi * max(q[0] for q in prof) / tile)) * tile
    nr = []
    for i in range(len(prof)):
        d = prof[min(i + 1, len(prof) - 1)] - prof[max(i - 1, 0)]
        nr.append(np.array((d[1], -d[0])) / max(1e-9, np.linalg.norm(d)))
    s = 0.0
    for (q0, n0), (q1, n1) in zip(zip(prof[:-1], nr[:-1]), zip(prof[1:], nr[1:])):
        w = np.linalg.norm(q1 - q0)
        for i in range(seg):
            q, n, uv = [], [], []
            for p, k, v, t in ((q0, n0, 0, i), (q0, n0, 0, i + 1), (q1, n1, w, i + 1), (q1, n1, w, i)):
                a, r = 2 * math.pi * t / seg, p[0]
                q.append((c[0] + r * math.cos(a), c[1] + r * math.sin(a), z0 + p[1]))
                n.append((k[0] * math.cos(a), k[0] * math.sin(a), k[1]))
                uv.append((wrap * t / seg, s + v))
            keep = [j for j in range(4) if not (q0[0] < 1e-6 and j == 1) and not (q1[0] < 1e-6 and j == 3)]
            m.poly([q[j] for j in keep], [n[j] for j in keep], [uv[j] for j in keep], mat)
        s += w


def staves(m, rng, prof, count, mat, half=.035, deep=.07):
    """A drum of upright staves: prof [(radius, z)], a cut groove between each two, the picture on every stave its own."""
    if m.lo:
        deep, half = deep * .6, half * 1.6
    for i in range(count):
        a0, a1 = 2 * math.pi * i / count, 2 * math.pi * (i + 1) / count
        r = max(q[0] for q in prof)
        g, shift = half / r, rng.uniform(0, 7, 2)
        cols = [(a0, deep, -.75), (a0 + g, 0, -.2)] + [(a, 0, 0) for a in np.linspace(a0 + 2.2 * g, a1 - 2.2 * g, 3 if m.lo else 5)] + [(a1 - g, 0, .2), (a1, deep, .75)]
        s = 0.0
        for (r0, z0), (r1, z1) in zip(prof[:-1], prof[1:]):
            w = math.hypot(r1 - r0, z1 - z0)
            nr, nz = (z1 - z0) / w, (r0 - r1) / w
            for (a, d, t), (b, e, u) in zip(cols[:-1], cols[1:]):
                p = [at(r0 - d, math.degrees(a), z0), at(r0 - e, math.degrees(b), z0), at(r1 - e, math.degrees(b), z1), at(r1 - d, math.degrees(a), z1)]
                n = [np.array((math.cos(c + k) * nr, math.sin(c + k) * nr, nz)) for c, k in ((a, t), (b, u), (b, u), (a, t))]
                m.poly(p, n, [(a * r + shift[0], s + shift[1]), (b * r + shift[0], s + shift[1]), (b * r + shift[0], s + w + shift[1]), (a * r + shift[0], s + w + shift[1])], mat)
            s += w


def stud(m, o, axis, r, mat):
    """A round rivet head for what is seen from close by."""
    if not m.lo:
        S.lathe(m, o, axis, [(r * math.cos(t), r * .7 * math.sin(t)) for t in np.linspace(0, math.pi / 2, 5)], 16, mat, 1.0)


def band(m, z, r, half, up, mat, seg=48, rivets=0, c=(CX, CY)):
    S.lathe(m, (*c, z), UP, [(r - .03, -half), (r + up - .03, -half), (r + up, -half + .03), (r + up, half - .03), (r + up - .03, half), (r - .03, half)], seg, mat)
    for i in range(rivets):
        a = 2 * math.pi * (i + .5) / rivets
        stud(m, (c[0] + (r + up) * math.cos(a), c[1] + (r + up) * math.sin(a), z), (math.cos(a), math.sin(a), 0), min(.11, half * .62), mat)


# ------------------------------------------------------------------ the cauldron

def dome(r):
    return WAIST + RISE * math.sqrt(max(0.0, 1 - (r / BODY) ** 2))


PLUMB, AUREATE, HEART = "AL_LeadSheet", "AL_GoldSheet", 339.0      # the golden half's middle: its front runs past the plate and the neck ring

QUARTERS = ("AL_SilverSheet", AUREATE, "AL_Verdigris")           # west, east, north


def crack():
    return al_crack.Dome((CX, CY), BODY, WAIST, RISE, 5.2, HEART, 12)


def cauldron(lo=False):
    m, rng = S.new(lo), np.random.default_rng(12)
    staves(m, rng, [(9.3, FLOOR), (9.62, -7.8), (9.86, -6.6), (9.97, -5.2), (10, -3.8), (10, WAIST)], 30, PLUMB, .045, .09)
    S.lathe(m, (CX, CY, 0), UP, [(9.6, FLOOR), (9.6, FLOOR + .5), (9.45, FLOOR + .62), (9.0, FLOOR + .66)], 64, IRON)
    band(m, -6.0, 9.91, .28, .13, IRON, 64, 30)
    turned(m, [(r - .1, dome(r) - (.36 if m.lo else .16)) for r in BODY * np.cos(np.linspace(0, math.pi / 3, 17))], 64, IRON)
    crack().plates(m, QUARTERS)
    band(m, WAIST + .06, 10.02, .12, .10, BRASS, 72)
    # the brass collar the neck stands in
    S.lathe(m, (CX, CY, 0), UP, [(5.55, 3.95), (5.55, 4.42), (5.50, 4.50), (5.42, 4.54), (4.62, 4.54), (4.58, 4.60), (4.58, 5.20), (4.52, 5.28), (3.9, 5.30)], 56, BRASS)
    for i in range(20):
        S.rivet(m, at(5.02, 18 * i + 9, 4.54), UP, .13, BRASS)
        b = math.radians(18 * i)
        S.rivet(m, at(4.58, 18 * i, 4.90), (math.cos(b), math.sin(b), 0), .09, BRASS)
    # where the stem's lead pipe comes in: its last length, and a saddle round it on the cauldron's side
    S.lathe(m, (0, -3.3, L1 - 2.35), (0, 1, 0), [(2.15, 0), (2.15, 5.4)], 40, LEAD, 12.0)
    for y, half, up in ((-3.55, .30, .30), (-4.05, .20, .16)):
        S.ring(m, (0, 0, L1 - 2.35), (0, 1, 0), y, 2.12, half, up, BRASS if half > .25 else IRON, 40)
    return m


def rail(lo=False):
    """The cauldron's stone ledge with its brass rim and rail, on ten legs. Not walked: it lies 6.8 m under the plate."""
    m, rng = S.new(lo), np.random.default_rng(17)
    count = 40
    for i in range(count):
        a0, a1 = 360 * i / count + .10, 360 * (i + 1) / count - .10
        shift = rng.uniform(0, 4.8, 2)
        ds = np.linspace(a0, a1, 2 if lo else 3)
        for b, c in zip(ds[:-1], ds[1:]):
            q = [at(9.9, b, WAIST), at(11.2, b, WAIST), at(11.2, c, WAIST), at(9.9, c, WAIST)]
            m.poly(q, [UP] * 4, [np.array(p[:2]) + shift for p in q], PLUMB)
    S.lathe(m, (CX, CY, 0), UP, [(11.2, WAIST - .02), (9.9, WAIST - .02)][::-1], 80, IRON)
    S.lathe(m, (CX, CY, 0), UP, [(9.9, WAIST - .50), (11.15, WAIST - .50)], 80, IRON)
    S.lathe(m, (CX, CY, 0), UP, [(11.10, WAIST - .56), (11.34, WAIST - .56), (11.40, WAIST - .50), (11.40, WAIST - .02), (11.34, WAIST + .04), (11.14, WAIST + .04), (11.10, WAIST)], 80, BRASS)
    posts = 24
    S.lathe(m, (CX, CY, WAIST + .50), UP, [(11.24 + .105 * math.cos(t), .105 * math.sin(t)) for t in np.linspace(-math.pi, math.pi, 6 if lo else 11)], 120, BRASS)
    for i in range(posts):
        d = 360 * (i + .5) / posts
        o = at(11.24, d, WAIST + .04)
        S.lathe(m, o, UP, [(.23, 0), (.23, .09), (.17, .13), (.16, .60), (.20, .64), (.20, .70)], 14, BRASS)
        S.lathe(m, (*o[:2], WAIST + .96), UP, [(.27 * math.sin(t), -.27 * math.cos(t)) for t in np.linspace(.4, math.pi, 5 if lo else 9)], 16, BRASS)
    for i in range(10):
        d = 36 * i + 18
        foot(m, rng, 10.86, (FLOOR + WAIST - .5) / 2, d, (.46, .44, (WAIST - .5 - FLOOR) / 2), PLUMB)
        foot(m, rng, 10.86, FLOOR + .34, d, (.58, .54, .34), BRASS)
        foot(m, rng, 10.86, WAIST - .74, d, (.54, .50, .20), BRASS)
    return m


# ------------------------------------------------------------------ neck, helmet, lid, beak

STAVES = 18


def neck(lo=False):
    m, rng = S.new(lo), np.random.default_rng(13)
    staves(m, rng, [(NECK, z) for z in (5.0, 8.0, 11.4, 14.8, 17.1, 20.8, 23.8)], STAVES, LEAD)
    for z in (8.0, 11.4, 14.8, 20.75):
        band(m, z, NECK - .01, .22, .14, BRASS, 72, STAVES)
    vents(m, rng)
    # the helmet's foot
    S.lathe(m, (CX, CY, 0), UP, [(3.9, 23.35), (4.95, 23.40), (5.02, 23.47), (5.02, 23.88), (4.95, 23.95), (4.2, 23.97)], 56, BRASS)
    for i in range(20):
        a = math.radians(18 * i)
        stud(m, at(5.02, 18 * i, 23.67), (math.cos(a), math.sin(a), 0), .12, BRASS)
    return m


def vents(m, rng):
    """The builder's steam vents over the deck, and the brass shutter where they stay shut."""
    def polar(p, n):                                              # x along the wall, y out from it, z up
        a = math.radians(m.deg) - p[0] / NECK
        c, s, r = math.cos(a), math.sin(a), NECK + p[1]
        return np.array((CX + r * c, CY + r * s, p[2])), np.array((n[0] * s + n[1] * c, -n[0] * c + n[1] * s, n[2]))
    keep, m.place = m.place, polar
    z = L4 + 1.25
    for d in np.arange(161, 262, 12.0):
        if 200 < d < 224:
            continue
        m.deg = d
        for sg in (-1, 1):
            m.box((sg * .36, .03, z), (.06, .08, .32), BRASS, rng, .02)
            m.box((0, .03, z + sg * .29), (.42, .08, .06), BRASS, rng, .02, sub=2)
        m.box((0, -.02, z), (.32, .03, .25), IRON, rng, .0, sub=2)
        for h in (-.14, 0, .14):
            m.box((0, .03, z + h), (.32, .05, .025), IRON, rng, .01, sub=2)
    m.deg = 212.0
    half = NECK * math.radians(10)
    m.box((0, .05, z), (half, .07, .36), BRASS, rng, .025, sub=6)
    for sg in (-1, 1):
        m.box((0, .10, z + sg * .27), (half + .04, .055, .05), BRASS, rng, .02, sub=6)
    m.place = keep
    for x in np.linspace(-half + .12, half - .12, 6):
        for sg in (-1, 1):
            p, n = polar(np.array((x, .155, z + sg * .27)), np.array((0, 1.0, 0)))
            S.rivet(m, tuple(p), tuple(n), .035, BRASS)


BEAK = ((0, 6.0, 29.3, 2.42), (0, 6.08, 30.15, 2.02), (-.06, 6.75, 31.1, 1.70), (-.22, 8.2, 31.85, 1.50), (-.52, 10.4, 31.95, 1.37), (-1.2, 14.0, 31.1, 1.23),
        (-2.4, 19.8, 28.9, 1.08), (-3.3, 26.0, 26.4, .97), (-2.6, 31.5, 24.8, .86), (-1.0, 35.8, 23.9, .77), (-.12, 37.6, 23.0, .70), (0, 38.0, 21.78, .64))


def tube(m, pts, seg, mat, u=(1.0, 0, 0)):
    """pts [(x, y, z, radius)]: a pipe along them, its frame carried on so that it does not twist."""
    P = np.array(pts, float)
    d = np.gradient(P[:, :3], axis=0)
    d /= np.linalg.norm(d, axis=1)[:, None]
    u = np.array(u, float)
    tile = T.INFO[mat]["tile"]
    wrap, rows, turn, s = max(1, round(2 * math.pi * P[0, 3] / tile)) * tile, [], [], 0.0
    for i in range(len(P)):
        u = u - d[i] * np.dot(u, d[i])
        u /= np.linalg.norm(u)
        v = np.cross(d[i], u)
        turn.append((u, v))
        s += np.linalg.norm(P[i, :3] - P[i - 1, :3]) if i else 0
        rows.append([(P[i, :3] + e * P[i, 3], e, (wrap * t / seg, s)) for t in range(seg + 1)
                     for e in [u * math.cos(2 * math.pi * t / seg) + v * math.sin(2 * math.pi * t / seg)]])
    for a, b in zip(rows[:-1], rows[1:]):
        for t in range(seg):
            q = (a[t], a[t + 1], b[t + 1], b[t])
            m.poly([e[0] for e in q], [e[1] for e in q], [e[2] for e in q], mat)
    return P, d, turn


BULB = [(4.15, 23.95), (4.45, 24.2), (4.25, 24.45), (4.85, 24.85), (5.48, 25.5), (5.74, 26.2), (5.5, 27.0), (4.75, 27.75), (3.75, 28.35), (2.95, 28.9), (2.5, 29.5)]
VALVE = (4.1, 270.0, 29.05)                                       # the safety valve on the south shoulder: radius, bearing, its rim's height


def loop(x, y, r, a0=0, a1=360, n=16):
    return [(x + r * math.cos(math.radians(t)), y + r * math.sin(math.radians(t))) for t in np.linspace(a0, a1, n)]


# The seven metals of the alchemists by their planets, gold first: strokes on a disc of radius .5 or so.
SIGNS = {
    "gold": [loop(0, 0, .40, n=22), loop(0, 0, .05, n=8)],
    "copper": [loop(0, .17, .24), [(0, -.07), (0, -.5)], [(-.19, -.29), (.19, -.29)]],
    "iron": [loop(-.1, -.1, .27), [(.09, .09), (.42, .42)], [(.16, .42), (.42, .42), (.42, .16)]],
    "tin": [[(-.34, .2), (-.24, .4), (-.06, .4), (.02, .22), (-.08, 0), (-.34, -.18), (.42, -.18)], [(.22, .46), (.22, -.5)]],
    "lead": [[(-.14, .5), (-.14, -.32)], [(-.34, .3), (.1, .3)], [(-.14, .02), (.06, .15), (.24, .05), (.2, -.17), (.1, -.36), (.26, -.48)]],
    "mercury": [loop(0, .08, .2), [(0, -.12), (0, -.5)], [(-.17, -.32), (.17, -.32)], loop(0, .48, .2, 200, 340, 9)],
    "silver": [loop(0, 0, .45, 50, 310, 18) + loop(.36, 0, .352, 258.4, 101.6, 12)],
}


def medal(m, o, n, up, r, sign):
    """A brass-rimmed iron disc standing on the copper, the sign on it in brass wire."""
    S.lathe(m, o, n, [(r, -.35), (r, .12), (r - .05, .17), (r - .13, .17), (r - .17, .08)], 32, BRASS)
    S.lathe(m, o, n, [(r - .165, .085), (0, .085)], 32, IRON)
    n = np.array(n, float) / np.linalg.norm(n)
    up = up - n * np.dot(up, n)
    up /= np.linalg.norm(up)
    right = np.cross(up, n)
    for line in SIGNS[sign]:
        tube(m, [(*(np.array(o) + n * .10 + (right * x + up * y) * r * 1.22), .052 if len(line) != 8 else .07) for x, y in line], 5 if m.lo else 8, BRASS, n)


def helmet(lo=False):
    m = S.new(lo)
    prof = np.array(curve(BULB, 3))
    turned(m, prof, 56, COPPER)
    slope = np.gradient(prof, axis=0)
    slope /= np.linalg.norm(slope, axis=1)[:, None]
    skin = prof + np.stack((slope[:, 1], -slope[:, 0]), 1) * .055
    along = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(prof, axis=0), axis=1))])
    first = 7                                                     # above the foot's moulding
    # the sheets it is made of: fourteen lapped seams with their rivets
    for i in range(14):
        a = math.radians(270 + (i + .5) * 360 / 14)
        c, t = np.array((math.cos(a), math.sin(a), 0)), np.array((-math.sin(a), math.cos(a), 0))
        for k in range(first, len(prof) - 1, 2 if m.lo else 1):
            e = min(k + (2 if m.lo else 1), len(prof) - 1)
            q = []
            for j in (k, e):
                half = min(.17, prof[j][0] * .045)
                n = c * slope[j][1] + np.array((0, 0, -slope[j][0]))
                p, b = (np.array((CX, CY, w[j][1])) + c * w[j][0] for w in (skin, prof))
                q.append((p, b, half, n, along[j]))
            (p0, b0, h0, n0, s0), (p1, b1, h1, n1, s1) = q
            m.poly([p0 - t * h0, p0 + t * h0, p1 + t * h1, p1 - t * h1], [n0, n0, n1, n1], [(-h0, s0), (h0, s0), (h1, s1), (-h1, s1)], COPPER)
            for sg in (-1, 1):
                w = [b0 + t * sg * (h0 + .02), p0 + t * sg * h0, p1 + t * sg * h1, b1 + t * sg * (h1 + .02)]
                m.poly(w[::sg], [t * sg] * 4, [(0, s0), (.06, s0), (.06, s1), (0, s1)][::sg], COPPER)
        for d in np.arange(along[first] + .25, along[-1] - .25, .52):
            r, z = (np.interp(d, along, skin[:, k]) for k in (0, 1))
            g = [np.interp(d, along, slope[:, k]) for k in (0, 1)]
            S.rivet(m, np.array((CX, CY, z)) + c * r, c * g[1] + np.array((0, 0, -g[0])), .075, BRASS)
    band(m, 26.2, 5.74, .17, .12, BRASS, 56)
    for i, sign in enumerate(SIGNS):
        a = math.radians(270 + i * 360 / 7)
        n = np.array((math.cos(a), math.sin(a), .0))
        medal(m, np.array((CX, CY, 26.2)) + n * 5.83, n, np.array(UP, float), .84, sign)
    # the swan neck: out of the bulb's top, over and down to the flask
    pts = curve(BEAK, 2 if lo else 5)
    P, d, turn = tube(m, pts, 14 if lo else 28, COPPER)
    near = lambda y: int(np.argmin(np.abs(P[:, 1] - y) + (P[:, 2] < 21.7) * 9))
    S.lathe(m, (CX, CY, 0), UP, [(2.45, 29.18), (2.82, 29.22), (2.88, 29.28), (2.88, 29.58), (2.82, 29.64), (2.2, 29.68)], 40, BRASS)
    for i in range(14):
        a = math.radians(i * 360 / 14)
        S.rivet(m, at(2.88, i * 360 / 14, 29.43), (math.cos(a), math.sin(a), 0), .09, BRASS)
    for y, half, up in ((8.2, .24, .15), (13.2, .26, .15), (22.9, .22, .13), (29.4, .20, .12), (36.0, .15, .10)):
        i = near(y)
        S.ring(m, P[i, :3], d[i], 0, P[i, 3] - .02, half, up, BRASS, 28)
        for t in range(12 if y < 30 and not lo else 0):
            e = turn[i][0] * math.cos(math.pi * t / 6) + turn[i][1] * math.sin(math.pi * t / 6)
            S.rivet(m, P[i, :3] + e * (P[i, 3] - .02 + up), e, half * .4, BRASS)
    end = P[-1]                                                   # the open mouth over the flask
    S.ring(m, end[:3], d[-1], -.14, end[3] - .02, .15, .12, BRASS, 28)
    S.lathe(m, end[:3], d[-1], [(end[3], 0), (end[3] - .10, .02), (end[3] - .12, -.05), (end[3] - .14, -.9), (0, -.9)], 28, IRON)
    # the cooling coil: a thin pipe wound round the neck, in and out of it through brass bosses
    lo_y, hi_y, turns = 14.6, 21.6, 8
    coil = []
    for f in np.linspace(0, 1, turns * (8 if lo else 24) + 1):
        y = lo_y + (hi_y - lo_y) * f
        i = near(y)
        i = max(1, i if P[i, 1] >= y else i + 1)
        w = np.clip((y - P[i - 1, 1]) / max(1e-6, P[i, 1] - P[i - 1, 1]), 0, 1)
        c = P[i - 1] + (P[i] - P[i - 1]) * w
        a = 2 * math.pi * turns * f + math.pi / 2
        out = c[3] + (.21 if .012 < f < .988 else -.1)
        coil.append((*(c[:3] + (turn[i][0] * math.cos(a) + turn[i][1] * math.sin(a)) * out), .125))
    tube(m, coil, 5 if lo else 9, BRASS, (0, 0, 1.0))
    for q in (0, -1):
        i = near(lo_y if q == 0 else hi_y)
        e = np.array(coil[1 if q == 0 else -2][:3]) - P[i, :3]
        e -= d[i] * np.dot(e, d[i])
        e /= np.linalg.norm(e)
        S.lathe(m, np.array(coil[q][:3]), e, [(.30, -.05), (.30, .20), (.25, .25), (.12, .27)], 14, BRASS)
    # the safety valve's chimney; the lid rattles on it
    r, deg, z = VALVE
    S.lathe(m, at(r, deg, 0), UP, [(1.12, 26.9), (1.12, z - .30), (1.30, z - .26), (1.34, z - .2), (1.34, z - .05), (1.30, z), (1.0, z), (.98, z - .05), (.98, z - .8), (0, z - .8)], 32, COPPER)
    seam = []                                                     # a bead where it stands on the bulb
    for a in np.linspace(0, 2 * math.pi, 17 if lo else 41):
        p = np.array(at(r, deg)) + 1.13 * np.array((math.cos(a), math.sin(a)))
        out, top = np.hypot(*(p - (CX, CY))), int(np.argmax(prof[:, 0]))
        seam.append((*p, float(np.interp(-out, -prof[top:, 0], prof[top:, 1])), .11))
    tube(m, seam, 6 if lo else 10, BRASS, UP)
    S.ring(m, at(r, deg, 0), UP, z - .50, 1.10, .10, .10, BRASS, 32)
    return m


def lid(lo=False):
    """Its pivot is the middle of the valve's rim (z 0 there)."""
    m = S.new(lo)
    turned(m, curve([(.94, -.22), (.95, .0), (1.34, .01), (1.46, .07), (1.46, .20), (1.34, .28), (1.16, .32), (1.08, .44), (.80, .66), (.36, .78)], 3), 36, COPPER, (0, 0))
    S.lathe(m, (0, 0, 0), UP, [(.38, .74), (.38, .82), (.34, .86), (.17, .89), (.15, 1.0)], 20, BRASS)
    turned(m, [(.33 * math.sin(t), 1.27 - .33 * math.cos(t)) for t in np.linspace(.45, math.pi, 11)], 22, BRASS, (0, 0))
    return m


# ------------------------------------------------------------------ the floors

def offset(line, flags, d):
    """The outline moved out by d along its flagged edges (the others stay): line[i] -> line[i + 1] is edge i, turning left."""
    P, out = [np.array(p, float) for p in line], []
    for i in range(len(P)):
        a, b, c = P[i - 1], P[i], P[(i + 1) % len(P)]
        n0, n1 = (np.array((q[1], -q[0])) / np.linalg.norm(q) for q in (b - a, c - b))
        d0, d1 = d * flags[i - 1], d * flags[i]
        det = n0[0] * n1[1] - n0[1] * n1[0]
        out.append(b + n1 * d1 if abs(det) < 1e-4 else b + np.array(((d0 * n1[1] - d1 * n0[1]) / det, (d1 * n0[0] - d0 * n1[0]) / det)))
    return out


def sweep(m, line, flags, prof, mat):
    """prof [(out, z)] along the flagged edges."""
    rows = {o: offset(line, flags, o) for o, _ in prof}
    count, s = len(line), 0.0
    for i in range(count):
        j = (i + 1) % count
        a, b = np.array(line[i], float), np.array(line[j], float)
        l = np.linalg.norm(b - a)
        if flags[i] and l > 1e-6:
            n = np.array((b[1] - a[1], a[0] - b[0])) / l

            def soft(k, back):                                    # shaded round where the outline is an arc
                q, r = (np.array(line[(k + e) % count], float) for e in ((-1, 0) if back else (0, 1)))
                w = np.array((r[1] - q[1], q[0] - r[0])) / max(1e-9, np.linalg.norm(r - q))
                v = w + n
                return v / np.linalg.norm(v) if np.dot(w, n) > .95 else n
            na, nb, t = soft(i, True), soft(j, False), 0.0
            for (o0, z0), (o1, z1) in zip(prof[:-1], prof[1:]):
                e = math.hypot(o1 - o0, z1 - z0)
                up, side = (o1 - o0) / e, (z0 - z1) / e
                p = [(*rows[o0][i], z0), (*rows[o0][j], z0), (*rows[o1][j], z1), (*rows[o1][i], z1)]
                nn = [(*(k * side), up) for k in (na, nb, nb, na)]
                m.poly(p, nn, [(s, t), (s + l, t), (s + l, t + e), (s, t + e)], mat)
                t += e
        s += l


def floor(m, rng, line, flags, z, deep, ribs=1.0):
    """A walked floor: flat slabs, an iron rim flush with them, an iron beam round it and a sheet below."""
    inner = offset(line, flags, -.16)
    flat = [np.array(p, float) for p in inner]
    lo, hi = np.min(flat, 0), np.max(flat, 0)

    def inside(p, gap):
        c = False
        for a, b in zip(flat, flat[1:] + flat[:1]):
            if (a[1] > p[1]) != (b[1] > p[1]) and p[0] < (b[0] - a[0]) * (p[1] - a[1]) / (b[1] - a[1]) + a[0]:
                c = not c
            t = np.clip(np.dot(p - a, b - a) / max(1e-9, np.dot(b - a, b - a)), 0, 1)
            if np.linalg.norm(a + (b - a) * t - p) < gap:
                return False
        return c
    step = 3.0 if m.lo else 1.2
    grid = [np.array((x, y)) for x in np.arange(lo[0] + .3, hi[0], step) for y in np.arange(lo[1] + .3, hi[1], step)]
    pts = flat + [p for p in grid if inside(p, .35)]
    v, _, f, *_ = delaunay_2d_cdt([Vector(p) for p in pts], [], [list(range(len(flat)))], 1, 1e-5)
    for q in f:
        p = [tuple(v[i]) for i in q]
        m.poly([(*e, z) for e in p], [UP] * len(p), p, SLAB)
        m.poly([(*e, z - .20) for e in p], [(0, 0, -1)] * len(p), p, IRON)
    sweep(m, line, flags, [(-.16, z), (-.018, z), (0, z - .018), (0, z - .24), (-.012, z - .25), (-.07, z - .25)], LIGHT)
    sweep(m, line, flags, [(-.07, z - .25), (-.07, z - deep + .10), (0, z - deep + .10), (0, z - deep), (-.30, z - deep), (-.30, z - deep + .10), (-.17, z - deep + .10), (-.17, z - .19)], IRON)
    count = len(line)
    run = 0.0
    for i in range(count):
        a, b = (np.array(line[k % count], float) for k in (i, i + 1))
        l = np.linalg.norm(b - a)
        if not flags[i] or l < 1e-6:
            continue
        d, n = (b - a) / l, np.array((b[1] - a[1], a[0] - b[0])) / l
        fr = np.array(((d[0], -n[0], 0), (d[1], -n[1], 0), (0, 0, 1.0)))
        while run < l:
            p = a + d * run
            if min(run, l - run) > .02 or l < 2:
                m.box((*(p - n * .04), z - (.25 + deep - .10) / 2), (.045, .04, (deep - .10 - .25) / 2), IRON, rng, .01, frame=fr)
                S.rivet(m, (*p, z - .13), (*n, 0), .045, IRON)
            run += ribs
        run -= l


def sector(r0, r1, a0, a1, step=5.0, inner=True):
    """Outline (counter-clockwise from above) and which edges get a rim."""
    n = int(math.ceil((a1 - a0) / step))
    ds = np.linspace(a0, a1, n + 1)
    line = [at(r1, d) for d in ds] + [at(r0, d) for d in ds[::-1]]
    return line, [True] * n + [True] + [inner] * n + [True]


def strut(m, rng, r0, z0, r1, z1, deg, half=(.14, .17)):
    a, b = np.array(at(r0, deg, z0)), np.array(at(r1, deg, z1))
    d = (b - a) / np.linalg.norm(b - a)
    t = math.radians(deg)
    side = np.array((-math.sin(t), math.cos(t), 0))
    m.box((a + b) / 2, (half[0], half[1], np.linalg.norm(b - a) / 2), IRON, rng, .03, frame=np.stack((side, np.cross(d, side), d), 1))


def foot(m, rng, r, z, deg, half, mat=IRON):
    t = math.radians(deg)
    fr = np.array(((-math.sin(t), math.cos(t), 0), (math.cos(t), math.sin(t), 0), (0, 0, 1.0))).T
    m.box(at(r, deg, z), half, mat, rng, .035, frame=fr)


def plate(lo=False):
    """The front plate (4.4 m), cut out where the stem's walk already lies (x -3 .. 3 up to Unity z 32.5)."""
    m, rng = S.new(lo), np.random.default_rng(14)
    e = math.degrees(math.acos(3 / 16))
    left, right = np.linspace(235, 180 + e, 6), np.linspace(360 - e, 290, 4)
    ds = np.linspace(290, 235, 12)
    line = [at(16, d) for d in left] + [(-3, -7.5), (3, -7.5)] + [at(16, d) for d in right] + [at(11, d) for d in ds]
    flags = [True] * 5 + [False] * 3 + [True] * 3 + [True] + [True] * 11 + [True]
    floor(m, rng, line, flags, L1, .8)
    for d in (238.5, 252, 286):                                   # carried from the cauldron's side
        strut(m, rng, 10.75, WAIST + .02, 14.4, L1 - .92, d)
        foot(m, rng, 10.72, WAIST + .05, d, (.34, .34, .06))
        foot(m, rng, 13.35, L1 - .88, d, (.18, 2.35, .09))
    return m


RODS = (66.0, 79.0, 92.0)


def collar(lo=False):
    """The neck ring (8.8 m), on three arms from the neck and three rods."""
    m, rng = S.new(lo), np.random.default_rng(15)
    line, flags = sector(8.5, 13.5, 63, 95)
    floor(m, rng, line, flags, L2, .6)
    for d in RODS:
        a, b = np.array(at(13.2, d, L2 - .3)), np.array(at(4.1, d, L2 + 6.0))
        S.rod(m, a, b, .10, IRON, 12)
        n = (b - a) / np.linalg.norm(b - a)
        for p, h in ((a + n * .55, .10), (b - n * .5, .12)):
            S.ring(m, p, n, 0, .09, h, .07, LIGHT, 14)
        foot(m, rng, 4.16, L2 + 5.95, d, (.22, .16, .30))
        foot(m, rng, 8.65, L2 - .69, d, (.15, 4.55, .10))
        foot(m, rng, 4.18, L2 - .80, d, (.26, .16, .34))
    return m


def deck(lo=False):
    """The top deck (17.6 m), half a ring round the neck on brackets."""
    m, rng = S.new(lo), np.random.default_rng(16)
    line, flags = sector(3.93, 8.0, 112, 262, inner=False)
    floor(m, rng, line, flags, L4, .6)
    for d in np.linspace(118, 256, 8):
        strut(m, rng, 4.0, L4 - 3.4, 7.3, L4 - .72, d, (.11, .14))
        foot(m, rng, 5.9, L4 - .68, d, (.13, 1.85, .08))
        foot(m, rng, 4.08, L4 - 3.35, d, (.24, .13, .42))
    return m


MAKE = (("Cauldron", cauldron), ("Rail", rail), ("Neck", neck), ("Helmet", helmet), ("Lid", lid), ("Plate", plate), ("Ring", collar), ("Deck", deck))
PARTS = {}


def glowing():
    """AL_Melt: light only, its colour the mesh's own."""
    m = bpy.data.materials.new("AL_Melt")
    m.use_nodes = True
    nt = m.node_tree
    out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
    at_, em = nt.nodes.new("ShaderNodeAttribute"), nt.nodes.new("ShaderNodeEmission")
    at_.attribute_name = "Color"
    nt.links.new(at_.outputs["Color"], em.inputs[0])
    nt.links.new(em.outputs[0], out.inputs[0])


def build(lo=False):
    PARTS.clear()
    made = [(n, f(lo)) for n, f in MAKE]
    where = {"Lid": np.array(at(*VALVE))}
    al_ao.bake([(m, where.get(n, np.zeros(3)), 1.0) for n, m in made], "al_still_" + ("far" if lo else "near"), lo, (), 1.0, .30)
    d = crack()
    d.light(dict(made)["Cauldron"], QUARTERS)
    melt = S.new(lo)
    d.melt(melt)
    glowing()
    for n, m in made + [("Melt", melt)]:
        PARTS[n] = m.object("AL_Still_" + n + ("_LOD1" if lo else ""))
        if n in where:
            PARTS[n].location = where[n]


# ------------------------------------------------------------------ checks and stills

GREY = ((-.7, 9.9, 27), (-3.5, 26, 24.4), (0, 38, 22.6))          # the builder's beak pipe, whose underside the throws pass


def check(which):
    for lo in [q for q in (False, True) if which in ("check", "far" if q else "near")]:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        T.A.rk.LIB = T.A.LIB
        build(lo)
        tri = {n: (o.data.calc_loop_triangles(), len(o.data.loop_triangles))[1] for n, o in PARTS.items()}
        print("AL_STILL", "far" if lo else "near", sum(tri.values()), tri)
        over, tall, low = {}, 0.0, 99.0
        for n, o in PARTS.items():
            for v in o.data.vertices:
                w = o.location + v.co
                r, d = math.hypot(w.x - CX, w.y - CY), math.degrees(math.atan2(w.y - CY, w.x - CX)) % 360
                tall = max(tall, w.z if n in ("Lid",) else 0)
                for name, r0, r1, a0, a1, z in (("plate", 11, 16, 235, 290, L1), ("ring", 8.5, 13.5, 63, 95, L2), ("deck", 4.0, 8.0, 112, 262, L4)):
                    if r0 < r < r1 and a0 < d < a1 and z + .012 < w.z < z + 3:
                        k = (name, n)
                        c, far = over.get(k, (0, 0.0))
                        over[k] = (c + 1, round(max(far, r - r0), 2))
                if n == "Helmet" and w.y > 12:
                    a, b = (GREY[0], GREY[1]) if w.y < 26 else (GREY[1], GREY[2])
                    t = min(1, max(0, (w.y - a[1]) / (b[1] - a[1])))
                    low = min(low, w.z - (a[2] + (b[2] - a[2]) * t - (1.0 if w.y < 26 else .8)))
        print("AL_STILL over the floors (count, farthest from the inner edge)", over, "lid top", round(tall, 2), "beak's underside over the builder's", round(low, 2))


def shoot(what):
    lo, what = what.startswith("far_"), what.replace("far_", "")
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    T.A.rk.LIB = T.A.LIB
    sc, cam = T.A.jw._studio(T.k, 900, 1200) if what == "whole" else T.A.jw._studio(T.k, 1100, 900) if what == "dome" else T.A.jw._studio(T.k, 1400, 900)
    build(lo)
    V = T.k.Vector
    if what == "whole":
        S.build(True)
    if what == "dome":                                            # the sheet's own view of the cauldron
        for n, o in PARTS.items():
            o.hide_render = n not in ("Cauldron", "Rail", "Melt")
    if what in ("whole", "dome"):
        for l in bpy.data.lights:
            l.color = (1, 1, 1)
        for o in [o for o in sc.objects if o.type == "LIGHT"]:
            bpy.data.objects.remove(o)
        s = bpy.data.lights.new("sun", "SUN")
        s.energy, s.angle = 3.2, .15
        o = bpy.data.objects.new("sun", s)
        sc.collection.objects.link(o)
        o.rotation_euler = (V((14, 24, -26))).to_track_quat("-Z", "Y").to_euler()
        T.k.aim(cam, (0, 11, 11.5), -28, 24, 88)
        cam.data.lens = 60
        cam.data.clip_end = 400
        if what == "dome":
            o.rotation_euler = V((-3, 22, -30)).to_track_quat("-Z", "Y").to_euler()
            t = math.radians(236)
            cam.location = (CX + 62 * math.cos(t), CY + 62 * math.sin(t), 28)
            cam.data.lens = 74
            cam.rotation_euler = (V((CX, CY, -1.6)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    else:
        H.ring(True)
        S.build(True)
        T.mood(sc)
        for o in [o for o in sc.objects if o.type == "LIGHT"]:
            bpy.data.objects.remove(o)
        for p, to, colour, watts, size in (((-22, -18, 26), (0, 4, 6), (.80, .86, 1.0), 9000, 8), ((24, -8, 22), (2, 6, 8), (1.0, .50, .30), 6000, 8),
                                           ((4, 34, 31), (0, 12, 16), (1.0, .72, .34), 9000, 8), ((-18, 22, 30), (0, 6, 18), (1.0, .84, .60), 5000, 8),
                                           ((0, -28, 14), (0, 4, 8), (.72, .78, 1.0), 3500, 8), ((0, 36, 8), (0, 40, 22), (1.0, .72, .36), 1800, 6)):
            l = bpy.data.lights.new("zone", "AREA")
            l.color, l.energy, l.size = colour, watts, size
            o = bpy.data.objects.new("zone", l)
            sc.collection.objects.link(o)
            o.location = p
            o.rotation_euler = (V(to) - V(p)).to_track_quat("-Z", "Y").to_euler()
        bpy.ops.mesh.primitive_plane_add(size=86, location=(0, 0, FLOOR))
        ob = bpy.context.object
        for d in ob.data.uv_layers[0].data:
            d.uv = d.uv * 86
        ob.data.materials.append(T.A.rk._material(bpy, "AL_Slag", T.INFO["AL_Slag"]))
        eye, to, lens = {"south": ((-1.4, -19, 7.6), (.4, 8, 10.2), 20), "deck": ((-5.4, 2.0, 20.6), (-2.2, 24, 21.6), 20), "high": ((-21, -24, 30), (1, 9, 11), 22), "seam": ((-9.5, -7.2, 6.6), (-1.5, 3.0, 1.6), 24), "copper": ((-9, -8.5, 28.5), (-.1, 7.6, 28.4), 30), "swan": ((-17, 19, 24), (-.6, 12, 27.6), 24), "ring": ((15, 27, 14), (1.5, 14, 9.4), 24),
                         "under": ((-13, -12, -5), (0, 6, 8), 20)}[what]
        cam.data.lens, cam.location = lens, eye
        cam.rotation_euler = (V(to) - V(eye)).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, ("far_" if lo else "") + what + ".png")
    bpy.ops.render.render(write_still=True)
    if what == "high" and not lo:
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "al_still.blend"), compress=True)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1]
    check(a) if a in ("check", "near", "far") else shoot(a)

"""Royal alchemy lab (R1122), the entry plate, the stem walk with its pipe and posts, and the two bellows, 2026-12-28. Blender
only, not in Unity yet.

    blender -b --factory-startup --python al_stem.py -- check (or near, far) | bellows | nozzle | concept | side | under

Authored in x, y = Unity z, z = height (RoyalAlchemyLabBuilder.cs); placed like al_hall.py, the hall's middle at the origin. The
walked faces are the builder's: entry plate 12 x 7 m at 0, the walk 6 m wide from (z 7, 0) to (z 30, 4.4), flat to 32.5.
A bellows is five objects, so that Unity can work it on the device clock: Frame and Hangers (still), Leather (pivot at the front
plate, stretches along x), Back (slides), Crank (turns about its pin), Rod (up and down). pose(k, swell) sets them, swell 0..1.
"""
import math, os, sys
import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import al_test_pieces as T        # noqa: E402
import al_hall as H               # noqa: E402
import al_ao                      # noqa: E402

IRON, LIGHT, BRASS, SLAB, LEAD, SKIN = "AL_Iron", "AL_IronLight", "AL_Gold", "AL_Walkway", "AL_LeadGold", "AL_Leather"
Z0, Z1, Z2, RISE, CEIL = 7.0, 30.0, 32.5, 4.4, 15.0          # CEIL: the top of the iron gantry (12-29, the user: "지붕 없애주고"; the hall's ceiling at 34 before)
COLUMNS, COL_X, FLOOR = (8.2, 20.5, 32.6), 8.9, -9.0         # its columns from the store's floor, between and beyond the bellows
SLOPE = math.atan2(RISE, Z1 - Z0)
RUN = math.hypot(Z1 - Z0, RISE)
POSTS = (8.5, 12.5, 16.5, 20.5, 24.5, 28.5, 32.5)
POST_X, BELLOWS = 2.6, (14.5, 26.5)
AXIS, FRONT_X, REST, TRAVEL = 1.3, 5.2, 2.6, .8                   # the bellows' middle over the walk; its front plate; the leather's length, and how far it opens
ROD_X, SHAFT_Z, PIN, ARM = 7.0, 13.8, (3.7, 3.1), 2.5             # the crank's pin in the bellows' own x, z; its long arm
SWING = math.asin(TRAVEL / 2 / ARM)
OUT = os.path.join(HERE, "stills", "stem")


def height(z):
    return 0.0 if z <= Z0 else RISE if z >= Z1 else RISE * (z - Z0) / (Z1 - Z0)


def level(p, n):
    return np.array((p[0], p[1] - 40, p[2])), n


def sloped(p, n):
    """y along the walk from its foot, z square to it."""
    c, s = math.cos(SLOPE), math.sin(SLOPE)
    return np.array((p[0], Z0 - 40 + p[1] * c - p[2] * s, p[1] * s + p[2] * c)), np.array((n[0], n[1] * c - n[2] * s, n[1] * s + n[2] * c))


def new(lo, place=None):
    m = T.Mesh(place)
    m.lo = lo
    return m


def frame_of(axis):
    a = np.array(axis, float) / np.linalg.norm(axis)
    u = np.cross((0, 0, 1) if abs(a[2]) < .9 else (0, 1, 0), a)
    u /= np.linalg.norm(u)
    return a, u, np.cross(a, u)


def lathe(m, o, axis, prof, seg, mat, wrap=None):
    """prof [(radius, along)] turned round `axis` from o. wrap: metres of picture round it (whole tiles, so that it closes)."""
    a, u, v = frame_of(axis)
    o = np.array(o, float)
    seg = max(8, seg // 2) if m.lo else seg
    tile = T.INFO[mat]["tile"]
    wrap = wrap or max(1, round(2 * math.pi * max(r for r, _ in prof) / tile)) * tile
    s = 0.0
    for (r0, y0), (r1, y1) in zip(prof[:-1], prof[1:]):
        d = math.hypot(r1 - r0, y1 - y0)
        if d < 1e-6:
            continue
        nr, na = (y1 - y0) / d, (r0 - r1) / d
        for i in range(seg):
            q, n, uv = [], [], []
            for r, y, w, t in ((r0, y0, 0, i), (r0, y0, 0, i + 1), (r1, y1, d, i + 1), (r1, y1, d, i)):
                e = math.cos(2 * math.pi * t / seg) * u + math.sin(2 * math.pi * t / seg) * v
                q.append(o + a * y + e * r)
                n.append(e * nr + a * na)
                uv.append((wrap * t / seg, s + w))
            keep = [j for j in range(4) if not (r0 < 1e-6 and j == 1) and not (r1 < 1e-6 and j == 3)]
            m.poly([q[j] for j in keep], [n[j] for j in keep], [uv[j] for j in keep], mat)
        s += d


def rod(m, p0, p1, r, mat, seg=14):
    d = np.array(p1, float) - np.array(p0, float)
    lathe(m, p0, d, [(r, 0), (r, np.linalg.norm(d))], seg, mat)


def ring(m, o, axis, y, r, half, up, mat, seg=20):
    c = min(.03, half * .5)
    lathe(m, o, axis, [(r, y - half), (r + up - c, y - half), (r + up, y - half + c), (r + up, y + half - c), (r + up - c, y + half), (r, y + half)], seg, mat)


def rivet(m, o, axis, r, mat):
    if not m.lo:
        lathe(m, o, axis, [(r, 0), (r * .92, r * .35), (r * .55, r * .62), (0, r * .7)], 10, mat, 1.0)


def plate(m, x0, x1, hy, hz, r, mat, edge, c=.05, rings=(None, None)):
    """An upright plate with round corners, its faces toward -x and +x, a worn light bevel round both.
    rings: per face, how the outline shrinks toward what stands on it, [y, z -> y, z], so that the baked shade can follow."""
    k, along = (2, 1) if m.lo else (5, 5)

    def outline(d):
        pts = []
        for sy, sz, t0 in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)):
            for t in np.radians(np.linspace(t0, t0 + 90, k)):
                pts.append((sy * (hy - r) + (r - d) * math.cos(t), sz * (hz - r) + (r - d) * math.sin(t), math.cos(t), math.sin(t)))
            a, (sy, sz) = pts[-1], {0: (-1, 1), 90: (-1, -1), 180: (1, -1), 270: (1, 1)}[t0]
            e = math.radians(t0 + 90)
            b = (sy * (hy - r) + (r - d) * math.cos(e), sz * (hz - r) + (r - d) * math.sin(e), a[2], a[3])
            pts += [tuple(p + (q - p) * i / along for p, q in zip(a, b)) for i in range(1, along)]
        return pts
    big, small = outline(0), outline(c)
    for x, sg, shrink in ((x0, -1, rings[0]), (x1, 1, rings[1])):
        loops = [[(y, z) for y, z, _, _ in small]] + [[f(y, z) for y, z, _, _ in small] for f in shrink or ()]
        for o, i in zip(loops[:-1], loops[1:]):
            for j in range(len(o)):
                q = [o[j - 1], o[j], i[j], i[j - 1]]
                m.poly([(x, *e) for e in q], [(sg, 0, 0)] * 4, q, mat)
        m.poly([(x, *e) for e in loops[-1]], [(sg, 0, 0)] * len(small), loops[-1], mat)
        for i in range(len(big)):
            a, b, e, f = small[i - 1], small[i], big[i], big[i - 1]
            q = [(x, a[0], a[1]), (x, b[0], b[1]), (x - sg * c, e[0], e[1]), (x - sg * c, f[0], f[1])]
            m.poly(q, [(sg, .7 * g[2], .7 * g[3]) for g in (a, b, e, f)], [(p[1], p[2]) for p in q], edge)
    u = 0.0
    for i in range(len(big)):
        a, b = big[i - 1], big[i]
        w = math.dist(a[:2], b[:2])
        m.poly([(x0 + c, a[0], a[1]), (x0 + c, b[0], b[1]), (x1 - c, b[0], b[1]), (x1 - c, a[0], a[1])], [(0, a[2], a[3]), (0, b[2], b[3]), (0, b[2], b[3]), (0, a[2], a[3])],
               [(u, 0), (u + w, 0), (u + w, x1 - x0), (u, x1 - x0)], mat)
        u += w


# ------------------------------------------------------------------ the entry plate, the walk, the pipe

def slabs(m, x0, x1, y0, y1, off=(0.0, 0.0)):
    """The tile's own slabs, dead flat at 0, and an iron sheet that closes them from below."""
    for a, b, c, d in T.laid(SLAB, x0, x1, y0, y1, off):
        m.box(((a + b) / 2, (c + d) / 2, -.09), ((b - a) / 2, (d - c) / 2, .09), SLAB, ch=.012, uv=((a + b) / 2 + off[0], (c + d) / 2 + off[1]), skip=("z-",))
    m.poly([(x0, y0, -.19), (x1, y0, -.19), (x1, y1, -.19), (x0, y1, -.19)], [(0, 0, -1)] * 4, [(x0, y0), (x1, y0), (x1, y1), (x0, y1)], IRON)


def beam(m, rng, sg, half, y0, y1, ribs, joints):
    """One side: the light rim flush with the slabs, the web and foot of the beam under it, ribs, and rivets."""
    x, mid, l = sg * (half - .08), (y0 + y1) / 2, (y1 - y0) / 2
    for i in range(joints):
        m.box((x, y0 + 2 * l * (i + .5) / joints, -.13), (.08, l / joints - .004, .13), LIGHT, rng, .018)
    m.box((sg * (half - .10), mid, -.50), (.05, l, .26), IRON, rng, .012)
    m.box((sg * (half - .09), mid, -.75), (.16, l, .05), IRON, rng, .015)
    for i in range(ribs):
        m.box((sg * (half - .055), y0 + 2 * l * (i + .5) / ribs, -.49), (.055, .05, .215), IRON, rng, .012, skip=("x-" if sg > 0 else "x+",))
    for i in range(ribs * 2):
        rivet(m, (sg * half, y0 + 2 * l * (i + .5) / (ribs * 2), -.13), (sg, 0, 0), .045, IRON)


def entry(lo=False):
    m, rng = new(lo, level), np.random.default_rng(4)
    slabs(m, -5.84, 5.84, 0, Z0 - .16, (.6, 1.1))
    for sg in (-1, 1):
        beam(m, rng, sg, 6.0, 0, Z0, 7, 3)
        # held off the hall's wall by a raking strut each side
        a, b = np.array((sg * 4.6, 5.6, -.85)), np.array((sg * 4.6, 1.5, -4.6))
        d, u, v = frame_of(b - a)
        m.box((a + b) / 2, (.16, .20, np.linalg.norm(b - a) / 2), IRON, rng, .03, frame=np.stack((u, v, d), 1))
        m.box((sg * 4.6, 1.35, -4.6), (.42, .18, .55), IRON, rng, .04)
        m.box((sg * 4.6, 3.4, -.86), (.18, 3.3, .10), IRON, rng, .02)
        for i in range(2):                                        # the front edge, either side of the walk
            m.box((sg * (3.7 + 1.46 * i), Z0 - .08, -.13), (.725, .08, .13), LIGHT, rng, .018)
        m.box((sg * 4.4, Z0 - .10, -.50), (1.5, .05, .26), IRON, rng, .012)
        m.box((sg * 4.4, Z0 - .09, -.75), (1.5, .16, .05), IRON, rng, .015)
    m.box((0, Z0 - .08, -.09), (2.97, .08, .09), LIGHT, rng, .012)
    for y in (2.2, 4.6):
        m.box((0, y, -.86), (5.8, .14, .10), IRON, rng, .02)
    return m


def walk(lo=False):
    m, rng = new(lo, sloped), np.random.default_rng(8)
    slabs(m, -2.84, 2.84, 0, RUN)
    for sg in (-1, 1):
        beam(m, rng, sg, 3.0, 0, RUN, 25, 10)
    # the great lead pipe that carries it: closed under the entry plate, bent level at the top, into the still
    r, drop = 2.15, -2.35
    bend = RUN - math.tan(SLOPE / 2) * drop
    ys = [0, .02, .22, .45]
    lathe(m, (0, -1.0, drop), (0, 1, 0), [(0, 0), (1.5, .02), (r - .15, .22), (r, .45), (r, bend + .55)], 40, LEAD, 12.0)
    for i in range(6):
        y, big = -.35 + i * 4.7, i % 1 == 0
        ring(m, (0, 0, drop), (0, 1, 0), y, r - .02, .24, .17, IRON, 40)
        for j in range(20 if not lo else 0):
            t = 2 * math.pi * (j + .5) / 20
            m.box(((r + .15) * math.cos(t), y, drop + (r + .15) * math.sin(t)), (.055, .055, .05), IRON, rng, .015,
                  frame=np.stack([(-math.sin(t), 0, math.cos(t)), (0, 1, 0), (math.cos(t), 0, math.sin(t))], 1), skip=("z-",))
        if i < 5:
            ring(m, (0, 0, drop), (0, 1, 0), y + 2.35, r - .02, .13, .09, IRON, 40)
    for i in range(10):                                           # saddles between the beams and the pipe
        y = 1.2 + i * 2.35
        m.box((0, y, -.72), (2.8, .12, .10), IRON, rng, .02)
        for sg in (-1, 1):
            m.box((sg * 1.75, y, -1.12), (.32, .10, .38), IRON, rng, .02)
    m.place = lambda p, n: level((p[0], p[1], p[2] + RISE), n)
    slabs(m, -2.84, 2.84, Z1, Z2 - .16, (0, RUN - Z1))
    for sg in (-1, 1):
        beam(m, rng, sg, 3.0, Z1, Z2, 3, 1)
    m.box((0, Z2 - .08, -.13), (2.84, .08, .13), LIGHT, rng, .018)
    lathe(m, (0, Z1 + .1, drop), (0, 1, 0), [(r, -.55), (r, 7.0)], 40, LEAD, 12.0)
    ring(m, (0, Z1, drop), (0, 1, 0), .18, r - .02, .30, .19, IRON, 40)
    ring(m, (0, Z1, drop), (0, 1, 0), 3.2, r - .02, .24, .17, IRON, 40)
    return m


def posts(lo=False):
    m, rng = new(lo, level), np.random.default_rng(5)
    m.box((POST_X, 20.5, CEIL - .10), (.34, 13.2, .10), IRON, rng, .02)      # the beam they hang from
    m.box((POST_X, 20.5, CEIL - .45), (.09, 13.2, .26), IRON, rng, .012)
    m.box((POST_X, 20.5, CEIL - .80), (.34, 13.2, .09), IRON, rng, .02)
    for z in POSTS:
        y, up = height(z), (0, 0, 1)
        o, top = (POST_X, z, y), CEIL - 1.55 - y
        lathe(m, o, up, [(.36, -.12), (.36, .10), (.33, .13), (.25, .15), (.25, .34), (.20, .40), (.20, top)], 18, IRON)
        for h in [q for q in (2.55, 6, 10, 14, 18, 22, 26) if q < top - 1]:
            ring(m, o, up, h, .19, .11, .08, IRON, 18)
        lathe(m, (POST_X, z, y + top - .05), up, [(.20, 0), (.30, .06), (.33, .22), (.26, .38), (.12, .46)], 18, IRON)
        for sg in (-1, 1):                                        # the eye it swings from
            m.box((POST_X, z + sg * .13, CEIL - 1.15), (.15, .05, .36), IRON, rng, .03)
        rod(m, (POST_X, z - .24, CEIL - 1.02), (POST_X, z + .24, CEIL - 1.02), .08, LIGHT, 12)
        shield(m, z, y)
    return m


def shield(m, z, y):
    """The bent lead-grey plate behind which the wind does not reach (the builder's: x 2.05 .. 2.2, 1.4 m wide, 2.2 m high)."""
    n = 4 if m.lo else 10
    cut = lambda t, off: (2.05 + off + .28 * t * t, z + .7 * t)
    for z0, z1, grow, mat in ((y - .16, y + 2.2, 0.0, IRON), (y + 2.08, y + 2.23, .025, LIGHT), (y - .16, y + .02, .025, LIGHT)):
        e = 1.02 if grow else 1.0                                 # the rims stand proud at the ends too
        ts = np.linspace(-e, e, n + 1)
        for t0, t1 in zip(ts[:-1], ts[1:]):
            for off, sg in ((-grow, -1), (.13 + grow, 1)):
                a, b = cut(t0, off), cut(t1, off)
                nr = lambda t: (sg, -sg * .8 * t, 0)
                m.poly([(*a, z0), (*b, z0), (*b, z1), (*a, z1)], [nr(t0), nr(t1), nr(t1), nr(t0)], [(a[1], z0), (b[1], z0), (b[1], z1), (a[1], z1)], mat)
            q = [cut(t0, -grow), cut(t1, -grow), cut(t1, .13 + grow), cut(t0, .13 + grow)]
            for h, up in ((z1, 1), (z0, -1)):
                m.poly([(*c, h) for c in q], [(0, 0, up)] * 4, q, mat)
        for t in (-e, e):
            a, b = cut(t, -grow), cut(t, .13 + grow)
            m.poly([(*a, z0), (*b, z0), (*b, z1), (*a, z1)], [(0, t, 0)] * 4, [(a[0], z0), (b[0], z0), (b[0], z1), (a[0], z1)], LIGHT)
    for h in (.55, 1.65):                                         # two clamps to the post, their rivets on the plate
        m.box((2.40, z, y + h), (.24, .16, .07), IRON, None, .02, uv=(0, 0))
        ring(m, (POST_X, z, y), (0, 0, 1), h, .19, .09, .07, IRON, 18)
        for sg in (-1, 1):
            rivet(m, (2.05 + .28 * .16, z + sg * .28, y + h), (-1, 0, 0), .05, LIGHT)


# ------------------------------------------------------------------ a bellows, in its own axes: x away from the walk

def frame(lo=False):
    m, rng = new(lo), np.random.default_rng(6)
    plate(m, -.36, 0, 1.62, 1.62, .24, IRON, LIGHT, .07, (() if lo else [lambda y, z, t=t: tuple(q * (1 + t * (1.03 / math.hypot(y, z) - 1)) for q in (y, z)) for t in (.4, .75, 1.0)], None))
    for sy in (-1, 1):
        for sz in (-1, 1):
            rivet(m, (-.36, sy * 1.36, sz * 1.36), (-1, 0, 0), .13, LIGHT)
    # the brass nozzle as on the sheet: a thick flange, a short tube with a wall a third of its radius, dark inside
    lathe(m, (-.36, 0, 0), (-1, 0, 0), [(1.02, -.02), (1.02, .20), (1.00, .25), (.95, .28), (.80, .28), (.77, .31), (.76, .36), (.76, 1.08), (.74, 1.14), (.69, 1.17),
                                       (.55, 1.17), (.51, 1.15), (.49, 1.10), (.49, .78)], 36, BRASS)
    lathe(m, (-.36, 0, 0), (-1, 0, 0), [(.49, .78), (.44, -.85), (0, -.87)], 36, IRON)
    for i in range(10):
        t = 2 * math.pi * (i + .5) / 10
        rivet(m, (-.63, .885 * math.cos(t), .885 * math.sin(t)), (-1, 0, 0), .075, BRASS)
    for sg in (-1, 1):                                            # two rails from the walk's beam, the front plate's feet on them
        y = sg * 1.15
        for z, hw, hh in ((-2.45, .17, .05), (-2.62, .05, .13), (-2.79, .17, .05)):
            m.box((.90, y, z), (3.20, hw, hh), IRON, rng, .014)
        m.box((-.11, y, -1.88), (.11, .16, .54), IRON, rng, .03)
        m.box((-.11, y, -2.36), (.26, .22, .05), IRON, rng, .02)
        m.box((-2.21, y, -2.33), (.06, .24, .58), IRON, rng, .02)  # bolted to the walk
        for h in (-2.05, -1.9):
            rivet(m, (-2.15, y + .1, h), (1, 0, 0), .05, LIGHT)
        m.box((PIN[0], sg * 2.05, -2.95), (.14, 1.05, .11), IRON, rng, .02)
        m.box((PIN[0], sg * .30, PIN[1]), (.10, .06, .34), IRON, rng, .03)          # the crank's cheeks, under the cross beam
    m.box((PIN[0], 0, PIN[1] + .44), (.16, 3.0, .13), IRON, rng, .02)
    m.box((PIN[0], 0, -2.95), (.14, 1.2, .11), IRON, rng, .02)
    return m


def leather(lo=False):
    """A square bag with pleats that run from the small plate to the big one, as on the sheet; x 0 .. REST."""
    m = new(lo)
    folds, per, rings = 6, 2 if lo else 6, 3 if lo else 9
    n = 4 * folds * per

    def at(i, t):
        side, w = divmod((i % n) / (folds * per), 1.0)
        e = 2 * w - 1
        ph = (w * folds) % 1.0
        half = 1.34 + .80 * t - .07 * math.sin(math.pi * t)
        deep = (.10 + .15 * t) * (1 - .35 * t ** 4)
        r = half - deep * math.sin(math.pi * ph) ** .85               # broad hollows between sharp backs
        y, z = e * half * .985, r
        for _ in range(int(side)):
            y, z = z, -y
        return np.array((REST * t, y, z))
    grid = [[at(i, t) for i in range(n + 1)] for t in np.linspace(0, 1, rings)]

    def nrm(j, i, fwd):                                             # each side of a fold keeps its own shading at the back
        t = j / (rings - 1)
        du = at(i + 1, t) - at(i, t) if fwd else at(i, t) - at(i - 1, t)
        dv = at(i, min(1, t + .02)) - at(i, max(0, t - .02))
        return np.cross(dv, du)                                   # always outward: the outline runs one way round
    us = [0.0]
    for i in range(n):
        us.append(us[-1] + math.dist(grid[-1][i], grid[-1][i + 1]))
    fit = round(us[-1] / 2.6) * 2.6 / us[-1]
    for j in range(rings - 1):
        for i in range(n):
            ids = ((j, i), (j, i + 1), (j + 1, i + 1), (j + 1, i))
            m.poly([grid[a][b] for a, b in ids], [nrm(a, b, b == i) if b % per == 0 else nrm(a, b, True) + nrm(a, b, False) for a, b in ids], [(us[b] * fit, grid[a][b][0]) for a, b in ids], SKIN)
    return m


def back(lo=False):
    m, rng = new(lo), np.random.default_rng(7)
    plate(m, 0, .38, 2.35, 2.35, .30, IRON, LIGHT, .08, (() if lo else [lambda y, z, t=t: (y * t, z * t) for t in (.93, .87, .8)], None))
    for sy in (-1, 1):
        for sz in (-1, 1):
            for x, sg in ((0, -1), (.38, 1)):
                rivet(m, (x, sy * 2.08, sz * 2.08), (sg, 0, 0), .13, LIGHT)
        m.box((.44, sy * .95, 0), (.07, .11, 2.0), IRON, rng, .03)           # stiffening ribs behind
        m.box((.19, sy * 1.15, -2.36), (.36, .24, .045), LIGHT, rng, .015)   # its shoes on the rails
    m.box((.44, 0, .6), (.07, 1.05, .14), IRON, rng, .03)
    for sy in (-1, 1):
        m.box((.52, sy * .17, .6), (.30, .045, .12), IRON, rng, .03)         # the link to the crank
    rod(m, (.70, -.28, .6), (.70, .28, .6), .07, LIGHT, 12)
    return m


def crank(lo=False):
    """About its pin: the long arm down to the back plate's link, the short one out to the rod."""
    m, rng = new(lo), np.random.default_rng(9)
    m.box((0, 0, -ARM / 2), (.11, .09, ARM / 2 + .10), IRON, rng, .03)
    l = PIN[0] - (ROD_X - FRONT_X)
    m.box((-l / 2, 0, 0), (l / 2 + .10, .09, .12), IRON, rng, .03)
    lathe(m, (0, -.22, 0), (0, 1, 0), [(0, 0), (.24, .01), (.26, .04), (.26, .40), (.24, .43), (0, .44)], 20, IRON)
    lathe(m, (0, -.40, 0), (0, 1, 0), [(0, 0), (.09, .01), (.09, .79), (0, .80)], 12, LIGHT)
    for x, z in ((-l, 0), (0, -ARM)):
        lathe(m, (x, -.12, z), (0, 1, 0), [(0, 0), (.15, .01), (.17, .03), (.17, .21), (.15, .23), (0, .24)], 16, IRON)
    return m


def bar(k, lo=False):
    """The rod from the crank's short arm up to the shaft's eccentric; its foot at z 0."""
    m, rng = new(lo), np.random.default_rng(10)
    top = SHAFT_Z - (height(BELLOWS[k]) + AXIS + PIN[1])
    for sg in (-1, 1):
        m.box((0, sg * .15, .12), (.09, .035, .26), IRON, rng, .02)
    rod(m, (0, -.22, 0), (0, .22, 0), .065, LIGHT, 12)
    lathe(m, (0, 0, .34), (0, 0, 1), [(.18, 0), (.18, .10), (.12, .16), (.12, top - .85)], 14, IRON)
    for h in range(4, int(top) - 1, 4):
        ring(m, (0, 0, 0), (0, 0, 1), h, .11, .10, .06, BRASS, 14)
    lathe(m, (0, -.14, top), (0, 1, 0), [(.40, 0), (.64, .01), (.66, .03), (.66, .25), (.64, .27), (.40, .28)], 24, IRON)
    return m


def shaft(lo=False):
    m, rng = new(lo, level), np.random.default_rng(11)
    lathe(m, (ROD_X, Z0, SHAFT_Z), (0, 1, 0), [(0, 0), (.28, .01), (.30, .03), (.30, 26.47), (.28, 26.49), (0, 26.5)], 20, IRON)
    # the gantry's outer beam, over the bars the bellows hang on
    m.box((COL_X, 20.5, CEIL - .10), (.30, 13.2, .10), IRON, rng, .02)
    m.box((COL_X, 20.5, CEIL - .45), (.08, 13.2, .26), IRON, rng, .012)
    m.box((COL_X, 20.5, CEIL - .80), (.30, 13.2, .09), IRON, rng, .02)
    for z in COLUMNS:
        a, b = POST_X + .1, COL_X - .1                            # a cross beam, a column, two braces
        m.box(((a + b) / 2, z, CEIL - .13), ((b - a) / 2, .24, .062), IRON, rng, .02)
        m.box(((a + b) / 2, z, CEIL - .40), ((b - a) / 2, .07, .21), IRON, rng, .012)
        m.box(((a + b) / 2, z, CEIL - .66), ((b - a) / 2, .24, .07), IRON, rng, .02)
        top = CEIL - .88 - FLOOR
        lathe(m, (COL_X, z, FLOOR), (0, 0, 1), [(.62, -.05), (.62, .16), (.58, .20), (.42, .24), (.38, .50), (.30, .58), (.27, .62), (.27, top - .55), (.31, top - .50), (.33, top - .30), (.44, top - .10), (.44, top)], 22, IRON)
        for h in (5.6, 11.6, 17.6):
            ring(m, (COL_X, z, FLOOR), (0, 0, 1), h, .26, .12, .10, IRON, 22)
        rod(m, (COL_X, z, CEIL - 3.1), (COL_X - 1.7, z, CEIL - .74), .10, IRON, 12)
        for sg in (-1, 1):
            if 7.4 < z + sg * 1.7 < 33.6:
                rod(m, (COL_X, z, CEIL - 3.1), (COL_X, z + sg * 1.7, CEIL - .90), .10, IRON, 12)
    for z in COLUMNS:                                             # its bearings, hung from the cross beams
        ring(m, (ROD_X, z, SHAFT_Z), (0, 1, 0), 0, .28, .20, .18, BRASS, 20)
        m.box((ROD_X, z, CEIL - .42), (.34, .17, .44), IRON, rng, .03)
    for k, z in enumerate(BELLOWS):                               # the eccentrics inside the rods' rings
        lathe(m, (ROD_X, z - .10, SHAFT_Z), (0, 1, 0), [(0, 0), (.42, .01), (.42, .19), (0, .20)], 24, BRASS)
        y = height(z)
        for sg in (-1, 1):                                        # each bellows hangs on two bars
            o, h = (FRONT_X + PIN[0], z + sg * 2.85, y + AXIS - 3.0), CEIL - .84 - (y + AXIS - 3.0)
            lathe(m, o, (0, 0, 1), [(0, -.12), (.17, -.11), (.17, .0), (.10, .02), (.10, h)], 14, IRON)
            ring(m, o, (0, 0, 1), 3.0 + PIN[1] + .44, .09, .20, .08, IRON, 14)
            ring(m, o, (0, 0, 1), h - .06, .09, .06, .22, IRON, 14)
    return m


PARTS = {}


def build(lo=False, only=None):
    """The shade is always taken with everything in place and the leather half swollen (the crank then stands straight)."""
    PARTS.clear()
    tag = "_LOD1" if lo else ""
    still = [(n, f(lo)) for n, f in (("Entry", entry), ("Walk", walk), ("Posts", posts), ("Shaft", shaft))]
    moving = {n: f(lo) for n, f in (("Frame", frame), ("Leather", leather), ("Back", back), ("Crank", crank))}
    rods = [bar(k, lo) for k in range(2)]
    one, o = np.ones(3), np.array((FRONT_X, BELLOWS[0] - 40, height(BELLOWS[0]) + AXIS))
    at = {"Frame": (o, one), "Leather": (o, np.array((1 + TRAVEL / REST * .5, 1.025, 1.025))), "Back": (o + (REST + TRAVEL * .5, 0, 0), one),
          "Crank": (o + (PIN[0], 0, PIN[1]), one)}
    foot = [np.array((ROD_X, BELLOWS[k] - 40, height(BELLOWS[k]) + AXIS + PIN[1])) for k in range(2)]
    al_ao.bake([(m, np.zeros(3), one) for _, m in still] + [(m, *at[n]) for n, m in moving.items()] + [(m, p, one) for m, p in zip(rods, foot)],
               "al_stem_" + ("far" if lo else "near"), lo)
    if only is None:
        for n, m in still:
            PARTS[n] = m.object("AL_Stem_" + n + tag)
    meshes = {n: m.object("AL_Bellows_" + n + tag) for n, m in moving.items()}
    for k in range(2) if only is None else (0,):
        for n, first in meshes.items():
            ob = first if k == 0 else bpy.data.objects.new(first.name, first.data)
            if k:
                bpy.context.scene.collection.objects.link(ob)
            PARTS[n, k] = ob
        if only is None:
            PARTS["Rod", k] = rods[k].object("AL_Bellows_Rod%d%s" % (k + 1, tag))
        pose(k, 0.0)


def pose(k, swell):
    o = np.array((FRONT_X, BELLOWS[k] - 40, height(BELLOWS[k]) + AXIS))
    turn = SWING * (1 - 2 * swell)
    PARTS["Frame", k].location = o
    PARTS["Leather", k].location = o
    PARTS["Leather", k].scale = (1 + TRAVEL / REST * swell, 1 + .05 * swell, 1 + .05 * swell)
    PARTS["Back", k].location = o + (REST + TRAVEL * swell, 0, 0)
    PARTS["Crank", k].location = o + (PIN[0], 0, PIN[1])
    PARTS["Crank", k].rotation_euler = (0, turn, 0)
    l = PIN[0] - (ROD_X - FRONT_X)
    if ("Rod", k) in PARTS:
        PARTS["Rod", k].location = o + (PIN[0] - l * math.cos(turn), 0, PIN[1] + l * math.sin(turn))


# ------------------------------------------------------------------ checks and stills

def check(which):
    for lo in [q for q in (False, True) if which in ("check", "far" if q else "near")]:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        T.A.rk.LIB = T.A.LIB
        build(lo)
        tri = lambda o: (o.data.calc_loop_triangles(), len(o.data.loop_triangles))[1]
        print("AL_STEM", "far" if lo else "near", "drawn", sum(tri(o) for o in PARTS.values()), {str(n): tri(o) for n, o in PARTS.items()})
        for swell in (0.0, 1.0):
            for k in range(2):
                pose(k, swell)
            bpy.context.view_layer.update()
            over, near, far = [], 9.0, 0.0
            for n, o in PARTS.items():
                for v in o.data.vertices:
                    w = o.matrix_world @ v.co
                    z = w.y + 40
                    if abs(w.x) < (3.0 if z > Z0 else 6.0) and height(z) + .012 < w.z < height(z) + 3 and w.x < 2.02:
                        over.append((str(n), round(w.x, 2), round(z, 2), round(w.z - height(z), 3)))
                    if isinstance(n, tuple) and height(z) - .5 < w.z < height(z) + 4:
                        near, far = min(near, w.x), max(far, w.x)
            tips = []
            for k in range(2):
                a = PARTS["Crank", k].matrix_world @ T.k.Vector((0, 0, -ARM))
                b = PARTS["Back", k].matrix_world @ T.k.Vector((.70, 0, .6))
                tips.append(round((a - b).length, 3))
            print("AL_STEM swell", swell, "over the walk", len(over), over[:4], "bellows x", round(near, 2), "..", round(far, 2), "crank to link", tips)


def shoot(what):
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    T.A.rk.LIB = T.A.LIB
    sc, cam = T.A.jw._studio(T.k, 1400, 900) if what != "bellows" else T.A.jw._studio(T.k, 1000, 1000)
    if what == "bellows":
        build(only="bellows")
        pose(0, .5)
        for ob in PARTS.values():
            ob.location -= T.k.Vector((FRONT_X, BELLOWS[0] - 40, height(BELLOWS[0]) + AXIS))
        for l in bpy.data.lights:
            l.color = (1, 1, 1)
        for n in sc.world.node_tree.nodes:
            if n.type == "VALTORGB":
                n.color_ramp.elements[0].color, n.color_ramp.elements[1].color = (.4, .4, .4, 1), (.9, .9, .9, 1)
        T.k.aim(cam, (1.0, 0, -.1), -50, 21, 12.5)
        sc.render.filepath = os.path.join(OUT, "bellows.png")
        bpy.ops.render.render(write_still=True)
        src = os.path.join(T.A.jw.ROOT, "Docs", "PawnRush", "ConceptArt", "RoyalAlchemyLabAssets", "AssetRefs", "AL_A04_walkways_devices.png")
        ref = os.path.join(OUT, "_ref.png")
        T.crop(src, (290, 585, 565, 950), ref)
        T.k.compare(ref, sc.render.filepath, os.path.join(OUT, "bellows_compare.png"), 800)
        os.remove(ref)
        return
    H.ring(True)
    build()
    pose(1, 1.0)
    T.mood(sc)
    for o in [o for o in sc.objects if o.type == "LIGHT"]:
        bpy.data.objects.remove(o)
    V = T.k.Vector
    for at, to, colour, watts, size in (((-14, -22, 20), (3, -22, 1), (.80, .86, 1.0), 5200, 6), ((16, -36, 14), (4, -22, 2), (.62, .66, 1.0), 2200, 6),
                                        ((2, 6, 16), (2, -14, 3), (1.0, .66, .32), 2600, 5), ((0, -25, 31), (0, -25, 0), (.75, .8, 1.0), 3500, 8)):
        l = bpy.data.lights.new("lead", "AREA")
        l.color, l.energy, l.size = colour, watts, size
        o = bpy.data.objects.new("lead", l)
        sc.collection.objects.link(o)
        o.location = at
        o.rotation_euler = (V(to) - V(at)).to_track_quat("-Z", "Y").to_euler()
    bpy.ops.mesh.primitive_plane_add(size=86, location=(0, 0, H.CELLAR))     # a stand-in for the floor
    ob = bpy.context.object
    for d in ob.data.uv_layers[0].data:
        d.uv = d.uv * 86
    ob.data.materials.append(bpy.data.materials.get("AL_Slag") or T.A.rk._material(bpy, "AL_Slag", T.INFO["AL_Slag"]))
    eye, to, lens = {"concept": ((-6.8, -35.5, 8.6), (3.6, -19, .6), 23), "side": ((-15, -25, 6), (4, -21, 2.6), 28), "nozzle": ((-1.6, -29.6, 5.2), (4.6, -25.3, 2.6), 34), "under": ((-13, -37, -5.5), (2, -20, 1), 26),
                     "walker": ((-.8, -34.5, 2.9), (1.8, -14, 5.0), 24)}[what]
    cam.data.lens, cam.location = lens, eye
    cam.rotation_euler = (V(to) - V(eye)).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, what + ".png")
    bpy.ops.render.render(write_still=True)
    if what == "concept":
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "al_stem.blend"), compress=True)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1]
    check(a) if a in ("check", "near", "far") else shoot(a)

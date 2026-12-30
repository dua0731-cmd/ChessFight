"""Royal alchemy lab (R1122), the steam circles and the floors between the still and the towers: the west pipe bridge with its six
sliding joints, the west and east piers with their valve boards, the east pipe bridge, the forked-pipe landing and the cooling tank,
2026-12-29. Blender only, not in Unity yet.

    blender -b --factory-startup --python al_pier.py -- check (or near, far) | west | east | bridge | fork | gauge | whole | sheet_circle | sheet_gantry (far_west ...)

x, y = Unity x, z - 40. The floors are the builder's (RoyalAlchemyLabBuilder.Bridges, Landings), cut where they ran under a neighbour's
floor at the same height. Every circle is one mesh in a hole of its floor: Rim (its metal says plain, gold or burst) and Grate; its
triangle points the way it throws. Joint, needle, wheel and the fork's risers are objects of their own: the game moves or swaps them.
"""
import copy, math, os, sys
import bpy
import numpy as np
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import al_test_pieces as T        # noqa: E402
import al_hall as H               # noqa: E402
import al_stem as S               # noqa: E402
import al_still as X              # noqa: E402
import al_tower as W              # noqa: E402
import al_ao                      # noqa: E402

IRON, LIGHT, BRASS, COPPER, SLAB = "AL_IronSheet", X.LIGHT, X.BRASS, X.COPPER, X.SLAB
PLAIN, GOLD, BURST, DIAL, RED = X.LIGHT, "AL_GoldSheet", "AL_IronSheet", "AL_Dial", "AL_NeedleRed"
FLOOR, CEIL, UP = -9.0, 34.0, (0, 0, 1)
L1, L2, L3, L4 = 4.4, 8.8, 13.2, 17.6
STILL, TANK = np.array((0.0, 6.0)), np.array((-3.5, 26.0))
WEST, EAST = np.array(W.WEST[:2]), np.array(W.EAST[:2])
WIDE, DEEP, GAP = 2.6, .6, 1.4                                    # a bridge's width and depth, a joint's length
BA, BB, JOINTS = np.array((-5.21, -6.45)), np.array((-31.32, 4.46)), (4.0, 7.8, 11.6, 15.4, 19.2, 23.0)
PIERS = {"West": (np.array((-29.21, 16.0)), np.array((-19.87, 16.32)), L1, (1.95, 1.95, 3.75, 3.65), -1.8),      # from, to, height, the head (x-, x+, y-, y+), the board's x
         "East": (np.array((28.16, -3.94)), np.array((18.5, -2.6)), L3, (1.9, 1.9, 3.8, 3.8), 1.75)}
BOARD, SIDE, BIG, SMALL = .24, 1.8, 1.7, 1.1                                  # the pair's half distance, the circles' radii
EA, EB = np.array((3.34, 16.48)), np.array((26.54, 9.09))
TANK_R, BACK, F0, F1, F2, HALF, NECK, ROW, STEP = 4.1, 253.74, 10.3, 14.3, 17.2, 36.0, 14.0, 12.35, math.radians(16.76)
PIPE, LOW, ELOW = .95, 2.45, 1.80                                 # the bridges' copper pipe: radius, its middle under the walk (west: clear of an open joint)
OUT = os.path.join(HERE, "stills", "pier")
PARTS, FLOORS = {}, []


def on_axis(side, forward):
    return np.array((TANK[0] + .96 * side + .28 * forward, TANK[1] - .28 * side + .96 * forward))


FORK = [on_axis(ROW * math.sin(k * STEP), -ROW * math.cos(k * STEP)) for k in (-1.5, -.5, .5, 1.5)]
LID = [on_axis(-2.5, .9), on_axis(0, 2.2), on_axis(2.5, .9)]
TO_TANK, TO_FLASK = on_axis(0, -2.3), np.array((0.0, 38.0))
HOP = {"West": np.array(X.at(11, 84, 0)[:2]), "East": np.array(X.at(6.3, 240, 0)[:2])}


# ------------------------------------------------------------------ outlines

def arc(c, r, a0, a1, step=5.0):
    n = max(1, int(math.ceil(abs(a1 - a0) / step)))
    return [(c[0] + r * math.cos(t), c[1] + r * math.sin(t)) for t in np.radians(np.linspace(a0, a1, n + 1))]


def disc(c, r, n=72):
    return arc(c, r, 0, 360, 360 / n)[:-1]


def sector(c, r0, r1, a0, a1):
    return arc(c, r1, a0, a1) + arc(c, r0, a1, a0)


def strip(a, b, half):
    d = (b - a) / np.linalg.norm(b - a)
    n = np.array((-d[1], d[0])) * half
    return [tuple(a - n), tuple(b - n), tuple(b + n), tuple(a + n)]


def rect(x0, x1, y0, y1):
    return [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]


def within(p, poly):
    c = False
    for a, b in zip(poly, poly[1:] + poly[:1]):
        if (a[1] > p[1]) != (b[1] > p[1]) and p[0] < (b[0] - a[0]) * (p[1] - a[1]) / (b[1] - a[1]) + a[0]:
            c = not c
    return c


def far_from(p, poly):
    best = 99.0
    for a, b in zip(poly, poly[1:] + poly[:1]):
        a, b = np.array(a), np.array(b)
        t = np.clip(np.dot(p - a, b - a) / max(1e-12, np.dot(b - a, b - a)), 0, 1)
        best = min(best, np.linalg.norm(a + (b - a) * t - p))
    return best


def shape(add, sub=()):
    """The outline of all `add` together without `sub`, turning left, and which edges are open (not against a `sub`)."""
    pts, edges = [], []
    for p in [*add, *sub]:
        k = len(pts)
        pts += p
        edges += [(k + i, k + (i + 1) % len(p)) for i in range(len(p))]
    v, _, f, *_ = delaunay_2d_cdt([Vector(p) for p in pts], edges, [], 0, 1e-4)
    half = set()
    for q in f:
        p = [np.array(v[i]) for i in q]
        mid = sum(p) / len(p)
        if any(within(mid, a) for a in add) and not any(within(mid, s) for s in sub):
            if np.cross(p[1] - p[0], p[2] - p[0]) < 0:
                q = q[::-1]
            half |= {(q[i], q[(i + 1) % len(q)]) for i in range(len(q))}
    nxt, best = {a: b for a, b in half if (b, a) not in half}, []
    while nxt:
        a = start = next(iter(nxt))
        loop = []
        while a in nxt:
            loop.append(np.array(v[a]))
            a = nxt.pop(a)
        size = lambda l: abs(sum(np.cross(p, q) for p, q in zip(l, l[1:] + l[:1])))
        best = max(best, loop, key=size) if best else loop
    flag = lambda a, b: not any(far_from((a + b) / 2, s) < .02 for s in sub)
    line = [p for p, q in zip(best, best[1:] + best[:1]) if np.linalg.norm(p - q) > .004]
    keep = []
    for i, p in enumerate(line):                                  # drop points in the middle of a straight run
        a, b = line[i - 1], line[(i + 1) % len(line)]
        if abs(np.cross(p - a, b - p)) > 1e-5 * np.linalg.norm(p - a) * np.linalg.norm(b - p) or flag(a, p) != flag(p, b):
            keep.append(p)
    return [tuple(p) for p in keep], [flag(a, b) for a, b in zip(keep, keep[1:] + keep[:1])]


def floor(m, rng, line, flags, z, ribs=1.0, rim=LIGHT, holes=(), deep=DEEP):
    """al_still's floor (flat slabs, a rim flush with them, an iron beam round it, a sheet below), with round holes for the circles."""
    flat = [np.array(p, float) for p in X.offset(line, flags, -.16)]
    ring_ = [tuple(p) for p in flat]
    lo, hi = np.min(flat, 0), np.max(flat, 0)
    pts, edges, n = list(flat), [], 20 if m.lo else 56
    for c, r in holes:
        k = len(pts)
        pts += [np.array(p) for p in disc(c, r, n)]
        edges += [(k + i, k + (i + 1) % n) for i in range(n)]
    step = 3.0 if m.lo else 1.2
    for x in np.arange(lo[0] + .3, hi[0], step):
        for y in np.arange(lo[1] + .3, hi[1], step):
            p = np.array((x, y))
            if within(p, ring_) and far_from(p, ring_) > .35 and all(np.linalg.norm(p - c) > r + .25 for c, r in holes):
                pts.append(p)
    edges += [(i, (i + 1) % len(flat)) for i in range(len(flat))]
    v, _, f, *_ = delaunay_2d_cdt([Vector(p) for p in pts], edges, [], 0, 1e-5)
    for q in f:
        p = [tuple(v[i]) for i in q]
        mid = np.mean(p, 0)
        if not within(mid, ring_) or any(np.linalg.norm(mid - c) < r * math.cos(math.pi / n) - 1e-4 for c, r in holes):
            continue
        m.poly([(*e, z) for e in p], [UP] * len(p), p, SLAB)
        m.poly([(*e, z - .20) for e in p], [(0, 0, -1)] * len(p), p, IRON)
    X.sweep(m, line, flags, [(-.16, z), (-.018, z), (0, z - .018), (0, z - .24), (-.012, z - .25), (-.07, z - .25)], rim)
    X.sweep(m, line, flags, [(-.07, z - .25), (-.07, z - deep + .10), (0, z - deep + .10), (0, z - deep), (-.30, z - deep), (-.30, z - deep + .10), (-.17, z - deep + .10), (-.17, z - .19)], IRON)
    count, run = len(line), 0.0
    for i in range(count):
        a, b = (np.array(line[k % count], float) for k in (i, i + 1))
        l = np.linalg.norm(b - a)
        if not flags[i] or l < 1e-6:
            continue
        d, nn = (b - a) / l, np.array((b[1] - a[1], a[0] - b[0])) / l
        fr = np.array(((d[0], -nn[0], 0), (d[1], -nn[1], 0), (0, 0, 1.0)))
        run = ribs / 2 if l > 2 else run
        while run < l:
            p = a + d * run
            if min(run, l - run) > .02 or l < 2:
                m.box((*(p - nn * .04), z - (.25 + deep - .10) / 2), (.045, .04, (deep - .10 - .25) / 2), IRON, rng, .01, frame=fr)
                S.rivet(m, (*p, z - .13), (*nn, 0), .045, IRON)
            run += ribs
        run -= l


def prism(m, line, z, deep, mat):
    """A plain solid sill for the slivers between a joint and the floor it leads to."""
    p = [tuple(q) for q in line]
    v, _, f, *_ = delaunay_2d_cdt([Vector(q) for q in p], [], [list(range(len(p)))], 1, 1e-5)
    for q in f:
        e = [tuple(v[i]) for i in q]
        m.poly([(*a, z) for a in e], [UP] * len(e), e, mat)
        m.poly([(*a, z - deep) for a in e], [(0, 0, -1)] * len(e), e, mat)
    X.sweep(m, p, [True] * len(p), [(-.012, z), (0, z - .012), (0, z - deep)], mat)


# ------------------------------------------------------------------ the circle

def circle(r, lo=False):
    """(Rim, Grate) round 0, flat bars level with the floor; the rim and the triangle stand 4.5 cm over it."""
    rim, k, rng = S.new(lo), r / BIG, np.random.default_rng(50)
    r1, r0, n, high = r + .09, (r + .09) * .775, 8, .045
    W.curved(rim, r1)
    w = 2 * math.pi * r1 / n
    for i in range(n):
        rim.box((w * (i + .5), (r0 - r1) / 2, high - .06), (w / 2 - .004, (r1 - r0) / 2, .06), PLAIN, rng, .02, skip=("z-",), sub=3 if lo else 7)
    rim.place = W.still_place

    def tri(a, z):                                                # corners of a triangle `a` out from the middle, its tip on +x
        return [np.array((a * math.cos(t), a * math.sin(t), z)) for t in (0, 2 * math.pi / 3, 4 * math.pi / 3)]
    big, small, x0 = 1.10 * k, .60 * k, -.14 * k
    prof = [(small, .004), (small, high - .012), (small + .024, high), (big - .036, high), (big, high - .018), (big, -.004)]
    for (a, za), (b, zb) in zip(prof[:-1], prof[1:]):
        p, q = tri(a, za), tri(b, zb)
        for i in range(3):
            j, t = (i + 1) % 3, math.pi / 3 + 2 * math.pi * i / 3
            out = np.array((math.cos(t), math.sin(t), 0))
            tilt = 1.0 if abs(zb - za) < 1e-6 else 0.0 if abs(a - b) < 1e-6 else .7
            sg = -1 if a < big * .7 else 1
            e = [v + (x0, 0, 0) for v in (p[i], p[j], q[j], q[i])]
            rim.poly(e, [out * sg * (1 - tilt) + np.array((0, 0, tilt))] * 4, [v[:2] for v in e], PLAIN)
    e = [v + (x0, 0, 0) for v in tri(small + .01, .012)]
    rim.poly(e, [UP] * 3, [v[:2] for v in e], IRON)

    g, rng = S.new(lo), np.random.default_rng(51)
    hole = r0 + .03
    for x in np.array((-2, -1, 0, 1, 2)) * .455 * k:
        g.box((x, 0, -.075), (.115 * k, math.sqrt(hole ** 2 - (abs(x) + .1 * k) ** 2) + .01, .075), IRON, rng, .022)
    for y in (-.62 * k, .62 * k):
        g.box((0, y, -.20), (math.sqrt(hole ** 2 - y * y), .07, .05), IRON, rng, .015)
    S.lathe(g, (0, 0, 0), UP, [(hole, .0), (hole, -.42), (0, -.42)], 48, IRON)
    S.lathe(g, (0, 0, 0), UP, [(0, -.52), (hole + .06, -.52), (hole + .06, -.19)], 48, IRON)
    return rim, g


HOLE = lambda r: (r + .09) * .775 + .03


def riser(m, c, top, base, r=.55, foot=True, every=3.6):
    """A copper steam pipe up to a circle."""
    S.lathe(m, (*c, 0), UP, [(r, base), (r, top)], 32, COPPER)
    n = max(1, round((top - base) / every))
    for i in range(n):
        S.ring(m, (*c, 0), UP, base + (top - base) * (i + .5) / n, r - .01, .10, .07, BRASS, 32)
    S.lathe(m, (*c, 0), UP, [(r, top - .42), (r + .20, top - .30), (r + .26, top - .22), (r + .26, top + .01)], 32, IRON)
    if foot:
        S.lathe(m, (*c, 0), UP, [(r + .42, base), (r + .42, base + .22), (r + .36, base + .28), (r + .16, base + .30), (r + .12, base + .55), (r, base + .60)], 32, IRON)


# ------------------------------------------------------------------ the piers

def pier(which, lo=False):
    m, rng = S.new(lo), np.random.default_rng(52 if which == "West" else 53)
    a, b, z, (w, e, s, n), _ = PIERS[which]
    tower = WEST if which == "West" else EAST
    add, sub = [strip(a, b, WIDE / 2), rect(b[0] - w, b[0] + e, b[1] - s, b[1] + n)], [disc(tower, W.R + .004, 144)]
    line, flags = shape(add, sub)
    spots = [b + (0, sg * SIDE) for sg in (-1, 1)]
    floor(m, rng, line, flags, z, holes=[(c, HOLE(BIG)) for c in spots])
    FLOORS.append((which + "Pier", add, sub, z))
    for c in spots:
        riser(m, c, z - .52, FLOOR)
    top, count = z - 3.2, 1 if which == "West" else 3
    for h in np.linspace(top, FLOOR + 5.0, count) if count > 1 else (top,):         # ties between the two pipes
        m.box((b[0], b[1], h), (.11, SIDE - .5, .15), IRON, rng, .03)
        for sg in (-1, 1):
            S.ring(m, (b[0], b[1] + sg * SIDE, 0), UP, h, .54, .22, .11, IRON, 32)
    d = (b - tower) / np.linalg.norm(b - tower)                   # one raking arm out of the tower's wall
    q = b - np.array((math.copysign(3.6, (b - tower)[0]), 0))
    d = (q - tower) / np.linalg.norm(q - tower)
    p0, p1 = np.array((*(tower + d * (W.FACE - .1)), z - 3.6)), np.array((*(tower + d * (W.FACE + 2.2)), z - .70))
    ax = (p1 - p0) / np.linalg.norm(p1 - p0)
    side = np.array((-d[1], d[0], 0))
    m.box((p0 + p1) / 2, (.17, .20, np.linalg.norm(p1 - p0) / 2), IRON, rng, .035, frame=np.stack((side, np.cross(ax, side), ax), 1))
    fr = np.stack((side, (*d, 0), UP), 1)
    m.box((*(tower + d * (W.FACE + .04)), z - 3.5), (.36, .13, .55), IRON, rng, .04, frame=fr)
    m.box((*(tower + d * (W.FACE + 1.5)), z - .66), (.20, 1.3, .08), IRON, rng, .03, frame=fr)
    return m


def gantry(lo=False):
    """The valve board's frame (sheet A05): square posts in blocks, the beam, the board. Its floor point is 0, the board across x = 0."""
    m, rng = S.new(lo), np.random.default_rng(54)
    y, half, big = SIDE + 1.65, .28, .37
    for sg in (-1, 1):
        m.box((0, sg * y, 2.95), (half, half, 2.75), IRON, rng, .055)
        m.box((0, sg * y, .16), (big, big, .36), IRON, rng, .07)                      # the shoe, down over the floor's edge
        m.box((0, sg * y, 5.88), (big, big, .36), IRON, rng, .07)
        for sx in (-1, 1):
            S.rivet(m, (sx * big, sg * y, .24), (sx, 0, 0), .06, LIGHT)
            S.rivet(m, (sx * big, sg * y, 5.88), (sx, 0, 0), .06, LIGHT)
    m.box((0, 0, 5.93), (.23, y - .3, .23), IRON, rng, .06)
    m.box((0, 0, 4.60), (BOARD, 1.10, 1.20), IRON, rng, .06)
    for sy in (-.98, .98):
        for z in (3.54, 5.62):
            for sx in (-1, 1):
                S.rivet(m, (sx * BOARD, sy, z), (sx, 0, 0), .05, LIGHT)
    return m


def larger(p, n):
    """Dial, needle and wheel a tenth over the grey box, as big on the board as the sheet's."""
    return p * 1.11, n


def gauge(lo=False):
    """The dial on the board, read from -x: its middle is 0, the board's face x = 0."""
    m, rng, ax = S.new(lo, larger), np.random.default_rng(55), (-1, 0, 0)
    S.lathe(m, (0, 0, 0), ax, [(.67, -.02), (.67, .06), (.64, .10), (.59, .115), (.555, .10), (.545, .045)], 40, LIGHT)
    S.lathe(m, (0, 0, 0), ax, [(.56, .045), (0, .045)], 40, DIAL)
    at = lambda r, t: (-.05, -r * math.sin(math.radians(t)), r * math.cos(math.radians(t)))     # clockwise from the top, as it is read
    for t in np.linspace(-135, 135, 11):
        c = np.array(at(.47, t))
        rad = np.array((0, c[1], c[2])) / .47
        m.box(c, (.006, .012, .045), IRON, rng, .002, frame=np.stack(((1, 0, 0), np.cross(rad, (1, 0, 0)), rad), 1))
    ts = np.linspace(112, 143, 5)
    for a, b in zip(ts[:-1], ts[1:]):
        p = [at(.24, a), at(.50, a), at(.50, b), at(.24, b)]
        m.poly(p, [ax] * 4, [q[1:] for q in p], RED)
    return m


def needle(lo=False):
    """Pointing up; turns about its hub (x)."""
    m, rng = S.new(lo, larger), np.random.default_rng(56)
    out = [(-.085, y, z) for y, z in ((-.034, -.13), (.034, -.13), (.026, .36), (0, .46), (-.026, .36))]
    m.poly(out, [(-1, 0, 0)] * 5, [p[1:] for p in out], RED)
    for a, b in zip(out, out[1:] + out[:1]):
        n = np.array((0, b[2] - a[2], a[1] - b[1]))
        m.poly([a, b, (-.06, *b[1:]), (-.06, *a[1:])], [n] * 4, [(0, 0), (.1, 0), (.1, .1), (0, .1)], RED)
    S.lathe(m, (0, 0, 0), (-1, 0, 0), [(.075, .04), (.075, .10), (.05, .125), (0, .13)], 18, IRON)
    return m


def wheel(lo=False):
    """The valve's hand wheel, turned about its hub (x)."""
    m, ax = S.new(lo, larger), (-1, 0, 0)
    c = .055
    S.lathe(m, (0, 0, 0), ax, [(.39 + c * math.cos(t), .20 + c * math.sin(t)) for t in np.linspace(-math.pi, math.pi, 7 if lo else 13)], 36, IRON)
    S.lathe(m, (0, 0, 0), ax, [(.12, 0), (.12, .05), (.07, .07), (.07, .15), (.12, .16), (.12, .24), (.09, .27), (0, .28)], 20, LIGHT)
    for t in np.radians((45, 135, 225, 315)):
        S.rod(m, (-.20, .08 * math.cos(t), .08 * math.sin(t)), (-.20, .37 * math.cos(t), .37 * math.sin(t)), .035, IRON, 10)
    return m


# ------------------------------------------------------------------ the bridges

def column(m, rng, c, top):
    """What carries a bridge's pipe: an iron column with a cradle."""
    S.lathe(m, (*c, 0), UP, [(.85, FLOOR), (.85, FLOOR + .30), (.78, FLOOR + .38), (.52, FLOOR + .42), (.46, FLOOR + .75), (.42, FLOOR + .85), (.42, top - .8), (.50, top - .6), (.62, top - .5), (.62, top)], 28, IRON)
    n = max(1, round((top - FLOOR) / 4.5))
    for i in range(n):
        S.ring(m, (*c, 0), UP, FLOOR + 1.2 + (top - FLOOR - 2.4) * (i + .5) / n, .41, .13, .08, LIGHT, 28)


def pipe_rings(m, a, d, z, spots, seg=40):
    for s, h in spots:
        S.ring(m, (*(a + d * s), z), (*d, 0), 0, PIPE - .01, h, .11, BRASS if h < .15 else IRON, seg)


def bridge_west(lo=False):
    m, rng = S.new(lo), np.random.default_rng(57)
    d, length = (BB - BA) / np.linalg.norm(BB - BA), np.linalg.norm(BB - BA)
    plate = sector(STILL, 11, 16.004, 235, 290)
    tower = disc(WEST, W.R + .004, 144)
    ends = [0.0] + [q for s in JOINTS for q in (s - GAP / 2, s + GAP / 2)] + [length]
    for i, (s0, s1) in enumerate(zip(ends[::2], ends[1::2])):
        add, sub = [strip(BA + d * s0, BA + d * s1, WIDE / 2)], [plate] if i == 0 else [tower] if i == len(JOINTS) else []
        line, flags = shape(add, sub)
        FLOORS.append(("WestBridge", add, sub, L1))
        if sub:
            prism(m, line, L1, DEEP, LIGHT)
        else:
            floor(m, rng, line, flags, L1, .8)
    # the copper pipe under it, low enough that an open joint slides over it (1.4 m on, .7 m down)
    z, seg = L1 - LOW, 20 if lo else 40
    S.lathe(m, (*(BA + d * .5), z), (*d, 0), [(0, 0), (.62, .02), (PIPE - .08, .06), (PIPE, .16)], 40, COPPER)
    knee = next(s for s in np.arange(20, 24, .01) if np.linalg.norm(BA + d * s - WEST) < W.FACE + 1.62)      # there it turns square to the tower's wall
    k0 = BA + d * knee
    to = (WEST - k0) / np.linalg.norm(WEST - k0)
    bend, big = math.acos(np.dot(d, to)), 1.35
    cut = big * math.tan(bend / 2)
    n = np.array((-d[1], d[0])) * math.copysign(1, np.cross(d, to))
    pts = [(*(BA + d * s), z, PIPE) for s in np.linspace(.66, knee - cut, 9)]
    pts += [(*(k0 - d * cut + d * big * math.sin(t) + n * big * (1 - math.cos(t))), z, PIPE) for t in np.linspace(0, bend, 5 if lo else 9)[1:]]
    pts += [(*(k0 + to * 1.9), z, PIPE)]
    X.tube(m, pts, seg, COPPER, UP)
    pipe_rings(m, BA + d * .5, d, z, [(.24, .16)] + [(s + 2.6 - .5, .17 if k in (1, 4) else .10) for k, s in enumerate(JOINTS[:-1])] + [(s + .2 - .5, .08) for s in JOINTS[:-1]])
    side = np.array((-d[1], d[0], 0))
    fr = np.stack((side, (*d, 0), UP), 1)
    for k, s in enumerate(JOINTS[:-1]):                           # a saddle under the far end of every piece of floor: the joint slides in before it
        c = BA + d * (s + 2.6)
        m.box((*c, L1 - .68), (1.12, .16, .09), IRON, rng, .03, frame=fr)
        for sg in (-1, 1):
            m.box((*(c + side[:2] * sg * .72), L1 - 1.30), (.13, .12, .58), IRON, rng, .03, frame=fr)
        if k in (1, 4):
            column(m, rng, c, z - PIPE + .12)
    S.lathe(m, (*(WEST - to * (W.FACE - .1)), z), (*-to, 0), [(1.30, 0), (1.30, .56), (1.24, .64), (1.05, .66), (1.05, .76), (PIPE - .02, .78)], 40, IRON)      # its flange on the tower
    return m


def shrunk(line, flags, d):
    """al_still's offset, but an edge the move turns back is left out of it: the cut joint ends in a tip 13 cm wide, whose
    edges crossed over when moved 16 - 30 cm in, and the faces lay on each other (z-fighting)."""
    P = [np.array(p, float) for p in line]
    E = [P[(i + 1) % len(P)] - P[i] for i in range(len(P))]
    O = [p + np.array((e[1], -e[0])) / np.linalg.norm(e) * d * f for p, e, f in zip(P, E, flags)]   # edge i, moved

    def meet(i, j):
        det = E[i][0] * E[j][1] - E[i][1] * E[j][0]
        if abs(det) < 1e-4 * np.linalg.norm(E[i]) * np.linalg.norm(E[j]):
            return O[j]
        gap = O[j] - O[i]
        return O[i] + E[i] * ((gap[0] * E[j][1] - gap[1] * E[j][0]) / det)
    left = list(range(len(P)))
    while True:
        V = [meet(left[k - 1], i) for k, i in enumerate(left)]    # V[k]: where edge left[k] begins
        back = min((float((V[(k + 1) % len(left)] - V[k]) @ E[i] / np.linalg.norm(E[i])), k) for k, i in enumerate(left))
        if back[0] > -1e-6 or len(left) <= 3:
            break
        del left[back[1]]
    return [V[next((k for k, j in enumerate(left) if j >= i), 0)] for i in range(len(P))]


def joint(lo=False, tower=None):
    """One sliding piece, 1.4 m along y, 2.6 m wide, level with the walk at z = 0; a brass collar round it. `tower`: (middle,
    radius) of an athanor's walked top in the piece's own frame - the piece ends along its rim (12-29, the user: the square
    end of the last one lay over the round top)."""
    m, rng = S.new(lo), np.random.default_rng(58)
    l, w = GAP / 2 - .012, WIDE / 2 - .004

    def cut(x, y, more):
        line = rect(-x, x, -y, y)
        return shape([line], [disc(tower[0], tower[1] + more, 144)])[0] if tower else line
    line = cut(w, l, 0)
    plain, poly = X.offset, m.poly                                # (floor() and al_still's sweep both move edges by `offset`)

    def tidy(p, nn, uv, mat):                                     # shrunk leaves quads with two points in one place: triangles
        k = [i for i in range(len(p)) if math.dist(p[i], p[(i + 1) % len(p)]) > 1e-6]
        if len(k) > 2:                                            # (poly takes its winding from the first three: distinct)
            poly([p[i] for i in k], [nn[i] for i in k], [uv[i] for i in k], mat)
    if tower:
        X.offset, m.poly = shrunk, tidy
    try:
        floor(m, rng, line, [True] * len(line), 0.0, .5, BRASS)
    finally:
        X.offset = plain
        m.__dict__.pop("poly", None)
    if tower:
        prism(m, cut(w - .10, l - .10, .10), -.595, .08, BRASS)
    else:
        m.box((0, 0, -.635), (w - .10, l - .10, .04), BRASS, rng, .02)
    for sg in (-1, 1):
        x, far = sg * (w - .16), l - .02
        if tower:                                                 # the bar under that side stops short of the tower too
            beside = tower[0][0] - (x + .05)
            if abs(beside) < tower[1] + .10:
                far = min(far, tower[0][1] - math.sqrt((tower[1] + .10) ** 2 - beside ** 2))
        half = (far + l - .02) / 2
        if half > .03:
            m.box((x, far - half, -.40), (.05, half, .17), BRASS, rng, .02)
    return m


def bridge_east(lo=False):
    m, rng = S.new(lo), np.random.default_rng(59)
    d = (EB - EA) / np.linalg.norm(EB - EA)
    fr = W.facing(W.WORM)
    square = [tuple(EAST + (fr @ np.array((x, y, 0.0)))[:2]) for x, y in ((-1.404, W.R - 1), (-1.404, W.R + 2.804), (1.404, W.R + 2.804), (1.404, W.R - 1))]
    add, sub = [strip(EA, EB, WIDE / 2)], [sector(STILL, 8.5, 13.504, 63 - .02, 95), square]
    line, flags = shape(add, sub)
    floor(m, rng, line, flags, L2)
    FLOORS.append(("EastBridge", add, sub, L2))
    s = [np.dot(np.array(p) - EA, d) for p, on in zip(line, flags)]
    z, a, b = L2 - ELOW, min(s) + .9, max(s) - 2.6
    turn, pts, seg = 1.7, [], 20 if lo else 40                    # the pipe: shut at the ring, down to the floor before the worm's landing
    pts = [(*(EA + d * q), z, PIPE) for q in np.linspace(a + .1, b - turn, 6)]
    pts += [(*(EA + d * (b - turn + turn * math.sin(t))), z - turn * (1 - math.cos(t)), PIPE) for t in np.radians(np.linspace(0, 90, 5 if lo else 10))[1:]]
    pts += [(*(EA + d * b), q, PIPE) for q in np.linspace(z - turn, FLOOR, 5)[1:]]
    X.tube(m, pts, seg, COPPER, (-d[1], d[0], 0))
    S.lathe(m, (*(EA + d * a), z), (*d, 0), [(0, -.06), (.62, -.04), (PIPE - .08, 0), (PIPE, .11)], 40, COPPER)
    spots = np.arange(a + .4, b - turn, 3.3)
    pipe_rings(m, EA, d, z, [(q, .17 if i % 2 == 0 else .10) for i, q in enumerate(spots)] + [(b - turn, .17)])
    for h in (z - turn - .1, (z - turn + FLOOR) / 2, FLOOR + 1.6):
        S.ring(m, (*(EA + d * b), 0), UP, h, PIPE - .01, .17, .11, IRON, 40)
    S.lathe(m, (*(EA + d * b), 0), UP, [(1.45, FLOOR), (1.45, FLOOR + .28), (1.38, FLOOR + .35), (1.05, FLOOR + .38), (.95, FLOOR + .7)], 40, IRON)
    side = np.array((-d[1], d[0], 0))
    ax = np.stack((side, (*d, 0), UP), 1)
    for i, q in enumerate(spots):
        c = EA + d * q
        m.box((*c, L2 - .68), (1.12, .16, .09), IRON, rng, .03, frame=ax)
        for sg in (-1, 1):
            m.box((*(c + side[:2] * sg * .72), L2 - .98), (.13, .12, .26), IRON, rng, .03, frame=ax)
    column(m, rng, EA + d * spots[2], z - PIPE + .12)
    return m


# ------------------------------------------------------------------ the pressure fork: its landing, its pipes, the tank

def landing(lo=False):
    m, rng = S.new(lo), np.random.default_rng(60)
    add = [sector(TANK, F0, F1, BACK - HALF, BACK + HALF), sector(TANK, F1 - .1, F2, BACK - NECK, BACK + NECK)]
    sub = [sector(STILL, 3.5, 8.004, 112, 262)]
    line, flags = shape(add, sub)
    floor(m, rng, line, flags, L4, holes=[(c, HOLE(BIG)) for c in FORK])
    FLOORS.append(("Landing", add, sub, L4))
    for t in (BACK - 24, BACK, BACK + 24):                        # carried by three raking struts off the tank (12-29: no ceiling to hang from)
        d = np.array((math.cos(math.radians(t)), math.sin(math.radians(t))))
        lo_, hi_ = (*(TANK + (TANK_R - .05) * d), L4 - 4.6), (*(TANK + (F0 + 1.1) * d), L4 - .78)
        S.rod(m, lo_, hi_, .16, IRON, 14)
        e = np.array(hi_) - lo_
        S.ring(m, lo_, e / np.linalg.norm(e), .9, .15, .10, .16, BRASS, 18)
        S.lathe(m, lo_, (*d, 0), [(0, .02), (.42, .03), (.44, .06), (.44, .22), (.40, .26), (.20, .30)], 20, IRON)
    for r in (F0 + .9, F1 - .9):                                  # two bent beams under it
        for a, b in zip(arc(TANK, r, BACK - HALF + 2, BACK + HALF - 2, 8)[:-1], arc(TANK, r, BACK - HALF + 2, BACK + HALF - 2, 8)[1:]):
            a, b = np.array(a), np.array(b)
            e = (b - a) / np.linalg.norm(b - a)
            m.box((*(a + b) / 2, L4 - .68), (np.linalg.norm(b - a) / 2 + .02, .12, .09), IRON, rng, .02, frame=np.array(((e[0], -e[1], 0), (e[1], e[0], 0), (0, 0, 1.0))))
    return m


UNDER = L4 - 2.4


def trunk(lo=False):
    """The forked copper pipe under the landing: out of the still's neck to a hub, from there to the foot of every riser."""
    m = S.new(lo)
    hub, start = on_axis(0, -F1 - 1), np.array(X.at(3.9, 128, 0)[:2])
    X.tube(m, [(*(start + (hub - start) * t), UNDER, .55) for t in np.linspace(0, 1, 4)], 28, COPPER, UP)
    e = (hub - start) / np.linalg.norm(hub - start)
    for s, h in ((.35, .2), (np.linalg.norm(hub - start) * .55, .1)):
        S.ring(m, (*start, UNDER), (*e, 0), s, .54, h, .10, BRASS, 28)
    S.lathe(m, (*hub, UNDER), UP, [(.02, -.78), (.40, -.70), (.68, -.42), (.78, 0), (.68, .42), (.40, .70), (.02, .78)], 32, COPPER)
    S.ring(m, (*hub, UNDER), UP, 0, .765, .09, .07, BRASS, 32)
    for c in FORK:
        d = c - hub
        l = np.linalg.norm(d)
        d, turn = d / l, .75
        pts = [(*(hub + d * s), UNDER, .38) for s in np.linspace(.5, l - turn, 5)]
        pts += [(*(hub + d * (l - turn + turn * math.sin(t))), UNDER + turn * (1 - math.cos(t)), .38) for t in np.radians(np.linspace(0, 90, 4 if lo else 9))[1:]]
        X.tube(m, pts, 24, COPPER, (-d[1], d[0], 0))
        S.ring(m, (*(hub + d * l * .55), UNDER), (*d, 0), 0, .37, .09, .07, BRASS, 24)
    return m


def fork_riser(lo=False):
    """The last metre up into a circle (0 = the floor): the game turns it black once it has burst."""
    m = S.new(lo)
    riser(m, (0, 0), -.52, -2.4 + .72, .40, False, 1.0)
    return m


def tank(lo=False):
    """Iron drums on one another in light hoops (ALX_02, ALX_04), the lid's floor on top."""
    m, rng = S.new(lo), np.random.default_rng(61)
    line = disc(TANK, TANK_R, 32 if lo else 72)
    floor(m, rng, line, [True] * len(line), L4, 1.43, holes=[(c, HOLE(SMALL)) for c in LID])
    FLOORS.append(("Tank", [disc(TANK, TANK_R - .02, 72)], [], L4))
    o, r, n, top = (*TANK, 0), TANK_R - .08, 6, L4 - DEEP + .02
    S.lathe(m, o, UP, [(TANK_R + .35, FLOOR), (TANK_R + .35, FLOOR + .5), (TANK_R + .27, FLOOR + .6), (r, FLOOR + .62)], 72, IRON)
    h = (top - FLOOR - .6) / n
    for i in range(n):
        a, b = FLOOR + .6 + h * i, FLOOR + .6 + h * (i + 1)
        S.lathe(m, o, UP, [(r - .10, a), (r - .10, a + .04), (r - .03, a + .055), (r, a + .11), (r, (a + b) / 2), (r, b - .11), (r - .03, b - .055), (r - .10, b - .04), (r - .10, b)], 72, IRON)
        S.ring(m, o, UP, a + .52, r - .01, .15, .10, LIGHT, 72)
        for j in range(16):
            S.rivet(m, (*W.at(r + .09, 22.5 * j, 0)[:2] + TANK, a + .52), W.at(1, 22.5 * j, 0), .06, IRON)
    return m


# ------------------------------------------------------------------ the set

def build(lo=False):
    PARTS.clear()
    FLOORS.clear()
    zero, end, tag = np.zeros(3), "_LOD1" if lo else "", "far" if lo else "near"
    turn = lambda a, b: math.atan2(*(b - a)[::-1])
    west, east, wb, eb, land, trk, tub = pier("West", lo), pier("East", lo), bridge_west(lo), bridge_east(lo), landing(lo), trunk(lo), tank(lo)
    away = (BB - BA) / np.linalg.norm(BB - BA)                   # the west athanor from the last joint's middle, in its frame
    over = WEST - (BA + away * JOINTS[-1])
    frame_, dial, hand, whl, jt, ris = gantry(lo), gauge(lo), needle(lo), wheel(lo), joint(lo), fork_riser(lo)
    jend = joint(lo, (np.array((over @ np.array((away[1], -away[0])), over @ away)), W.R + .012))
    (rim, grate), (srim, sgrate) = circle(BIG, lo), circle(SMALL, lo)
    spots = [(PIERS[s][1] + (0, q * SIDE), PIERS[s][2], turn(PIERS[s][1], HOP[s])) for s in ("West", "East") for q in (-1, 1)]
    spots += [(c, L4, turn(c, TO_TANK)) for c in FORK]
    small = [(c, L4, turn(c, TO_FLASK)) for c in LID]
    on = lambda s: np.array((*s[0], s[1]))
    gates = [(np.array((PIERS[s][1][0] + PIERS[s][4], PIERS[s][1][1], PIERS[s][2])), PIERS[s][1]) for s in ("West", "East")]
    dials = [(g + (sx * BOARD, 0, 5.0), 0.0 if sx < 0 else math.pi) for g, _ in gates for sx in (-1, 1)]
    down = np.array((0, 0, 1.1))
    pose = -.9                                                    # the needle in the stills: early in its round
    still = lambda ms: [(copy.copy(q[0]), *q[1:]) for q in ms]
    circles = [(q, on(s), 1.0, s[2]) for s in spots for q in (rim, grate)]
    wrow = [(west, zero, 1.0), (frame_, gates[0][0], 1.0), (dial, *[dials[0][0]], 1.0, 0.0), (whl, dials[0][0] - down, 1.0, 0.0)]
    al_ao.bake(wrow + circles[:2], "al_pier_west_" + tag, lo, still(circles[2:4] + [(dial, dials[1][0], 1.0, math.pi)]), 1.0, .30)
    al_ao.bake([(east, zero, 1.0)], "al_pier_east_" + tag, lo, still(circles[4:8] + [(frame_, gates[1][0], 1.0)]), 1.0, .30)
    al_ao.bake([(jt, zero, 1.0)], "al_pier_joint_" + tag, lo, (), 1.0, .30)
    al_ao.bake([(jend, zero, 1.0)], "al_pier_jointend_" + tag, lo, (), 1.0, .30)
    al_ao.bake([(hand, zero, 1.0)], "al_pier_hand_" + tag, lo, (), 1.0, .30)
    al_ao.bake([(wb, zero, 1.0)], "al_pier_bridgewest_" + tag, lo, (), 1.0, .30)
    al_ao.bake([(eb, zero, 1.0)], "al_pier_bridgeeast_" + tag, lo, (), 1.0, .30)
    al_ao.bake([(land, zero, 1.0), (trk, zero, 1.0), (ris, np.array((*FORK[1], L4)), 1.0)], "al_pier_fork_" + tag, lo, still(circles[8:] + [(ris, np.array((*c, L4)), 1.0) for i, c in enumerate(FORK) if i != 1]), 1.0, .30)
    sm = [(q, on(s), 1.0, s[2]) for s in small for q in (srim, sgrate)]
    al_ao.bake([(tub, zero, 1.0)] + sm[:2], "al_pier_tank_" + tag, lo, still(sm[2:]), 1.0, .30)

    def put(key, m, at, turned=0.0, first=None):
        name = "AL_" + key + end
        if first is None:
            ob = m.object(name)
        else:
            ob = bpy.data.objects.new(name, PARTS[first].data)
            bpy.context.scene.collection.objects.link(ob)
        ob.location, ob.rotation_euler = at, (0, 0, turned)
        PARTS[key] = ob
        return ob
    for key, m in (("PierWest", west), ("PierEast", east), ("BridgeWest", wb), ("BridgeEast", eb), ("ForkLanding", land), ("ForkTrunk", trk), ("Tank", tub)):
        put(key, m, zero)
    d = (BB - BA) / np.linalg.norm(BB - BA)
    for i, s in enumerate(JOINTS):
        last = i == len(JOINTS) - 1                             # the last one ends along the athanor's rim
        put("Joint%d" % (i + 1), jend if last else jt, (*(BA + d * s), L1), math.atan2(d[1], d[0]) - math.pi / 2, "Joint1" if i and not last else None)
    for i, (g, _) in enumerate(gates):
        put("Gantry%d" % (i + 1), frame_, g, 0.0, "Gantry1" if i else None)
    for i, (p, a) in enumerate(dials):
        f = lambda n: n + "1" if i else None
        put("Gauge%d" % (i + 1), dial, p, a, f("Gauge"))
        put("Needle%d" % (i + 1), hand, p, a, f("Needle")).rotation_euler = (pose if a == 0 else pose, 0, a)
        put("Wheel%d" % (i + 1), whl, p - down, a, f("Wheel"))
    for i, s in enumerate(spots):
        put("Rim%d" % (i + 1), rim, on(s), s[2], "Rim1" if i else None)
        put("Grate%d" % (i + 1), grate, on(s), s[2], "Grate1" if i else None)
    for i, s in enumerate(small):
        put("SmallRim%d" % (i + 1), srim, on(s), s[2], "SmallRim1" if i else None)
        put("SmallGrate%d" % (i + 1), sgrate, on(s), s[2], "SmallGrate1" if i else None)
    for i, c in enumerate(FORK):
        put("Riser%d" % (i + 1), ris, (*c, L4), 0.0, "Riser1" if i else None)


# ------------------------------------------------------------------ checks and stills

def check(which):
    from mathutils.bvhtree import BVHTree
    for lo in [q for q in (False, True) if which in ("check", "far" if q else "near")]:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        T.A.rk.LIB = T.A.LIB
        build(lo)
        bpy.context.view_layer.update()
        tri = {n: (o.data.calc_loop_triangles(), len(o.data.loop_triangles))[1] for n, o in PARTS.items()}
        print("AL_PIER", "far" if lo else "near", sum(tri.values()), {n: t for n, t in tri.items() if not n[-1].isdigit() or n[-1] == "1"})
        verts, faces, owner = [], [], []
        for n, o in PARTS.items():
            if n.startswith("Joint"):
                continue
            k = len(verts)
            verts += [o.matrix_world @ v.co for v in o.data.vertices]
            faces += [[k + i for i in t.vertices] for t in o.data.loop_triangles]
            owner += [n.rstrip("0123456789")] * len(o.data.loop_triangles)
        tree = BVHTree.FromPolygons(verts, faces)
        sums = {}
        for name, add, sub, z in FLOORS:                          # straight down on every floor, every 10 cm, 2.6 m of room over it
            lo_, hi = np.min(sum(add, []), 0), np.max(sum(add, []), 0)
            row = sums.setdefault(name, [0, 0, 0.0, {}])
            for x in np.arange(lo_[0], hi[0], .10):
                for y in np.arange(lo_[1], hi[1], .10):
                    p = np.array((x, y))
                    if not any(within(p, a) for a in add) or any(within(p, s) or far_from(p, s) < .02 for s in sub) or min(far_from(p, a) for a in add if within(p, a)) < .01:
                        continue
                    row[0] += 1
                    q, _, f, _ = tree.ray_cast(Vector((x, y, z + 2.6)), Vector((0, 0, -1)), 4)
                    if q is None or q.z < z - .55:
                        row[1] += 1
                    elif q.z > z + .01:
                        c, h = row[3].get(owner[f], (0, 0.0))
                        row[3][owner[f]] = (c + 1, max(h, round(q.z - z, 3)))
                    else:
                        row[2] = min(row[2], q.z - z)
        for n, (c, holes, low, over) in sums.items():
            print("AL_PIER", n, "rays", c, "holes", holes, "deepest", round(low, 3), "over it", over)
        if not lo:                                                # an open joint against the bridge: 1.4 m on, .7 m down, in steps
            b = PARTS["BridgeWest"]
            still = BVHTree.FromPolygons([v.co for v in b.data.vertices], [list(t.vertices) for t in b.data.loop_triangles])
            j, hit = PARTS["Joint1"], {}
            for k in (0, .5, 1):
                for i, s in enumerate(JOINTS):
                    o = PARTS["Joint%d" % (i + 1)]
                    d = (BB - BA) / np.linalg.norm(BB - BA)
                    o.location = (*(BA + d * (s + (.2 + 1.2 * k))), L1 - .7 * k)
                    bpy.context.view_layer.update()
                    mv = BVHTree.FromPolygons([o.matrix_world @ v.co for v in o.data.vertices], [list(t.vertices) for t in o.data.loop_triangles])
                    n = len(still.overlap(mv))
                    if n:
                        hit.setdefault(round(float(k), 2), []).append(n)
            print("AL_PIER joints against the bridge while they slide (share of the way: cut faces per joint):", hit or "clear")


VIEWS = {  # eye, to, lens
    "wall": ((-20.5, -7.5, 4.6), (-27.4, 2.6, 2.2), 26),
    "west": ((-26.5, 5.0, 11.5), (-19.6, 17.0, 5.2), 22), "east": ((33.0, -17.0, 22.0), (19.2, -1.5, 13.4), 22), "bridge": ((-9.0, -17.5, 9.0), (-19.0, .5, 2.6), 24),
    "gauge": ((-25.6, 15.2, 7.6), (-21.6, 16.3, 8.4), 26), "fork": ((-9.5, 2.0, 24.5), (-3.2, 20.0, 16.6), 20), "ebridge": ((9.0, 27.5, 15.5), (15.5, 11.5, 6.6), 22)}


def shoot(what):
    lo, what = what.startswith("far_"), what.replace("far_", "")
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    T.A.rk.LIB = T.A.LIB
    V = Vector
    if what.startswith("sheet_"):
        sc, cam = T.A.jw._studio(T.k, 1200 if what == "sheet_circle" else 700, 500 if what == "sheet_circle" else 700)
        build(lo)
        for o in PARTS.values():
            o.hide_render = True
        if what == "sheet_circle":
            for i, metal in enumerate((None, GOLD, BURST)):
                for key in ("Rim1", "Grate1"):
                    o = PARTS[key].copy()
                    o.data = o.data.copy()
                    sc.collection.objects.link(o)
                    o.location, o.rotation_euler, o.hide_render = (-4.2 + 4.2 * i, 0, 0), (0, 0, math.pi / 2), False
                    if metal and key == "Rim1":
                        o.data.materials[0] = T.A.rk._material(bpy, metal, T.INFO[metal]) if metal not in bpy.data.materials else bpy.data.materials[metal]
            to, dist, yaw, up_, lens = V((0, 0, 0)), 40, 270, 42, 110
        else:
            for key in ("Gantry1", "Gauge1", "Needle1", "Wheel1"):
                PARTS[key].hide_render = False
            to, dist, yaw, up_, lens = PARTS["Gantry1"].location + V((0, 0, 3.0)), 45, 214, 20, 160
        W.lights(sc, ())
        for way, watts in (((9, 13, -26), 3.4), ((14, 8, -10), 1.0)):
            s = bpy.data.lights.new("sun", "SUN")
            s.energy, s.angle = watts, .2
            o = bpy.data.objects.new("sun", s)
            sc.collection.objects.link(o)
            o.rotation_euler = V(way).to_track_quat("-Z", "Y").to_euler()
        t, e = math.radians(yaw), math.radians(up_)
        cam.location = to + V((math.cos(t) * math.cos(e), math.sin(t) * math.cos(e), math.sin(e))) * dist
        cam.data.lens, cam.data.clip_end = lens, 400
    else:
        sc, cam = T.A.jw._studio(T.k, 1400, 900)
        build(lo)
        H.ring(True)
        X.build(True)
        S.build(True)
        W.build(True)
        T.mood(sc)
        W.lights(sc, (((-34, -8, 22), (-22, 12, 4), (.78, .85, 1.0), 9000, 8), ((-12, 28, 16), (-20, 14, 4), (.86, .88, 1.0), 4500, 8), ((-14, -14, 12), (-18, 0, 3), (.86, .88, 1.0), 3500, 6),
                      ((26, -20, 27), (20, -2, 12), (1.0, .74, .62), 9000, 8), ((18, 28, 22), (16, 12, 8), (1.0, .72, .52), 6000, 8),
                      ((-14, 6, 30), (-3, 20, 17), (1.0, .80, .52), 7000, 8), ((8, 34, 28), (-3, 22, 17), (1.0, .72, .38), 6000, 8)))
        bpy.ops.mesh.primitive_plane_add(size=86, location=(0, 0, FLOOR))
        ob = bpy.context.object
        for d in ob.data.uv_layers[0].data:
            d.uv = d.uv * 86
        ob.data.materials.append(T.A.rk._material(bpy, "AL_Slag", T.INFO["AL_Slag"]))
        if what == "whole":
            eye, to, lens = V((-14, -33, 26)), V((0, 8, 6)), 18
        else:
            eye, to, lens = V(VIEWS[what][0]), V(VIEWS[what][1]), VIEWS[what][2]
        cam.data.lens, cam.location = lens, eye
    cam.rotation_euler = (to - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, ("far_" if lo else "") + what + ".png")
    bpy.ops.render.render(write_still=True)
    if what == "fork" and not lo:
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "al_pier.blend"), compress=True)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1]
    check(a) if a in ("check", "near", "far") else shoot(a)

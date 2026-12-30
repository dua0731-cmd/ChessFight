"""Royal alchemy lab (R1122), the two athanors (furnace towers): west (top 4.4 m, a silver plate round its chimney) and east (top
13.2 m, a pan of red sand with three copper pots, the fire wall, the cooling worm and its landing), 2026-12-29. Blender only, not
in Unity yet.

    blender -b --factory-startup --python al_tower.py -- check (or near, far) | west | east | pots | worm | fire | whole | sheet_... (far_west ... = the far model)

Every part is built round its own tower's axis (z = the hall's height) and set at WEST / EAST; x, y = Unity z - 40. The walked top,
the worm's face and the pots' places are the builder's (RoyalAlchemyLabBuilder.Athanors, Worm, Pots), the shapes the sheet's (A03).
The pot is one mesh set three times; its lid is an object of its own, the pivot on the pot's rim (PotStill rattles it).
"""
import copy, math, os, sys
import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import al_test_pieces as T        # noqa: E402
import al_hall as H               # noqa: E402
import al_stem as S               # noqa: E402
import al_still as X              # noqa: E402
import al_ao                      # noqa: E402

IRON, LIGHT, BRASS, COPPER = "AL_IronSheet", X.LIGHT, X.BRASS, X.COPPER
SLAB = "AL_FurnaceStone"                                         # the sheet's: one smooth dark stone for body and walk
SILVER, SAND, BREW = "AL_SilverSheet", "AL_RedSand", "AL_Brew"
FLOOR, CEIL, UP = -9.0, 34.0, (0, 0, 1)
FLUE_H = 9.0
WEST, EAST, L2 = (-29.0, 10.0, 4.4), (29.0, 2.0, 13.2), 8.8       # x, y, the walked top
R, FACE, FLUE, BED = 7.5, 7.18, 2.2, 4.8                          # the collider's radius, the wall's, the chimney's, the plate's or the pan's
BAYS, WIDE = 8, 16                                                # fire openings, and stones in one course
FIRES, FIREH = FLOOR + 2.7, 5.2                                   # the ring of fire openings: its foot and height
HEAD = 2.3                                                        # the thick ring under the walk
WORM, WALL = 109.13, 126.0
POTS, POT_R, POT_H = (40.0, -25.0, -75.0), 3.6, 1.8
MOUTHS = {"West": (165, 318, 28), "East": (205, 322, 45)}         # the groups of three pipe mouths
OUT = os.path.join(HERE, "stills", "tower")
PARTS = {}


def at(r, deg, z):
    a = math.radians(deg)
    return r * math.cos(a), r * math.sin(a), z


def curved(m, r, deg=0.0):
    """Wall coordinates in true metres round radius r, x = 0 at `deg`."""
    def put(p, n):
        a = math.radians(deg) + p[0] / r
        c, s, q = math.cos(a), math.sin(a), r + p[1]
        return np.array((q * c, q * s, p[2])), np.array((n[1] * c - n[0] * s, n[1] * s + n[0] * c, n[2]))
    m.place = put


def facing(deg):
    """Axes of a box that looks out at `deg`: x along the wall, y out, z up."""
    a = math.radians(deg)
    return np.array(((math.sin(a), -math.cos(a), 0), (math.cos(a), math.sin(a), 0), (0, 0, 1.0))).T


def still_place(p, n):
    return p, n


def course(m, rng, r, y0, y1, za, zb, count, ch, turn=0.0, skip=("y-",)):
    """One course of big wedge stones, shut behind."""
    curved(m, r)
    w = 2 * math.pi * r / count
    for i in range(count):
        m.box((w * (i + .5 + turn), (y0 + y1) / 2, (za + zb) / 2), (w / 2, (y1 - y0) / 2, (zb - za) / 2), SLAB, rng, ch, skip=skip, sub=3 if m.lo else 4)
    m.place = still_place


# ------------------------------------------------------------------ the stone

def bricks(m, rng, z0, z1, rows, hole=None, first=0):
    """The wall's courses in half bond, big smooth stones with round edges. hole = (half width, foot, top(x)) at every fire opening."""
    curved(m, FACE)
    full = 2 * math.pi * FACE
    w, bay, h = full / WIDE, full / BAYS, (z1 - z0) / rows
    near = lambda x: (x % bay) - bay / 2                          # metres from the middle of the opening it is in

    def flat(xa, xb, ca, cb, da, db, y):
        if max(da - ca, db - cb) > 1e-3:
            q = [(xa, y, ca), (xb, y, cb), (xb, y, max(db, cb)), (xa, y, max(da, ca))]
            m.poly(q, [(0, 1, 0)] * 4, [(p[0] + off, p[2]) for p in q], SLAB)
    for j in range(rows):
        c, d = z0 + h * j, z0 + h * (j + 1)
        for i in range(WIDE):
            a = w * (i + .5 * ((j + first) % 2))
            off = float(rng.uniform(0, 4))
            if hole is None or c > hole[2](0):
                m.box((a + w / 2, -.15, (c + d) / 2), (w / 2, .15, h / 2), SLAB, rng, (.09, .06, .09), front=True, sub=3 if m.lo else 5)
                continue
            g, y, step = .028, float(rng.uniform(-.006, .006)), .45 if m.lo else .11
            edges = sorted({a + g, a + w - g, *[k * bay + bay / 2 + s * hole[0] for k in range(-1, BAYS + 2) for s in (-1, 1) if a + g < k * bay + bay / 2 + s * hole[0] < a + w - g],
                            *[x for x in np.arange(a + g, a + w - g, step)]})
            for xa, xb in zip(edges[:-1], edges[1:]):
                if xb - xa < 1e-4:
                    continue
                if abs(near((xa + xb) / 2)) > hole[0]:
                    flat(xa, xb, c + g, c + g, d - g, d - g, y)
                else:
                    ta, tb = hole[2](near(xa + 1e-6)), hole[2](near(xb - 1e-6))
                    if c + g < hole[1]:
                        flat(xa, xb, c + g, c + g, min(d - g, hole[1]), min(d - g, hole[1]), y)
                    if d - g > min(ta, tb):
                        flat(xa, xb, max(c + g, ta), max(c + g, tb), max(d - g, ta), max(d - g, tb), y)
    n = 32 if m.lo else 96                                        # shut behind the joints
    for i in range(n):
        xa, xb = full * i / n, full * (i + 1) / n
        lo_ = z0
        if hole and min(abs(near(xa + 1e-6)), abs(near(xb - 1e-6)), abs(near((xa + xb) / 2))) < hole[0]:
            m.poly([(xa, -.07, z0), (xb, -.07, z0), (xb, -.07, hole[1]), (xa, -.07, hole[1])], [(0, 1, 0)] * 4, [(1, 1), (1.1, 1), (1.1, 1.1), (1, 1.1)], SLAB)
            lo_ = hole[2](0) + .1
        m.poly([(xa, -.07, lo_), (xb, -.07, lo_), (xb, -.07, z1), (xa, -.07, z1)], [(0, 1, 0)] * 4, [(1, 1), (1.1, 1), (1.1, 1.1), (1, 1.1)], SLAB)
    m.place = still_place


def body(which, lo=False):
    top = (WEST if which == "West" else EAST)[2]
    m, rng = S.new(lo), np.random.default_rng(21 if which == "West" else 22)
    m.seams = (.06, .06)
    course(m, rng, 8.15, -1.2, 0, FLOOR - .1, FLOOR + 1.35, WIDE, .13)                  # the foot, two steps
    course(m, rng, 7.80, -1.2, 0, FLOOR + 1.35, FIRES, WIDE, .12, .5)
    wall0, wall1 = FIRES + FIREH, top - HEAD - .30
    # the ring of fire openings
    hw, spring, stones, sill, deep = 1.55, FIRES + 2.2, .62, FIRES + .16, 2.3
    hc = hw + .3
    bricks(m, rng, FIRES, wall0, 3, (hc, sill - .1, lambda x: spring + math.sqrt(max(0.0, hc * hc - x * x))), first=1)
    for i in range(BAYS):
        curved(m, FACE, 360 * (i + .5) / BAYS)
        for xa, xb in zip(np.linspace(-hw - .3, hw + .3, 5)[:-1], np.linspace(-hw - .3, hw + .3, 5)[1:]):                # its back, plain and dark
            m.poly([(xa, -deep, FIRES), (xb, -deep, FIRES), (xb, -deep, spring + hw + .3), (xa, -deep, spring + hw + .3)], [(0, 1, 0)] * 4,
                   [(xa, 0), (xb, 0), (xb, 4), (xa, 4)], SLAB)
        for sg in (-1, 1):
            m.box((sg * (hw + stones / 2), (.09 - deep) / 2, (FIRES - .08 + spring) / 2), (stones / 2, (deep + .09) / 2, (spring - FIRES + .08) / 2), SLAB, rng, (.07, .07, .025), sub=2)
        H.arch(m, rng, hw + stones / 2, stones, spring, math.pi / 2, 5, (.09 - deep) / 2, (deep + .09) / 2, 5)
        m.box((0, (.36 - deep) / 2, sill - .12), (hw + .02, (deep + .36) / 2, .12), SILVER, rng, .045, sub=4)            # the ledge of silver
    # the wall over it, and the thick ring
    bricks(m, rng, wall0, wall1 + .32, max(1, round((wall1 + .32 - wall0) / 1.62)))
    course(m, rng, FACE + .13, -.5, 0, wall1 - .02, wall1 + .32, WIDE, .08)
    cut = top - .27 - (HEAD - .27) / 2
    course(m, rng, R - .03, -.5, 0, top - HEAD, cut, WIDE, .13)
    course(m, rng, R - .03, -.5, 0, cut, top - .27, WIDE, .13, .5)
    return m


def mouths(which, lo=False):
    """Three short pipes side by side out of the wall under the ring (ALX_03): iron, open, dark inside."""
    m, rng = S.new(lo), np.random.default_rng(4)
    z = (WEST if which == "West" else EAST)[2] - HEAD - 1.25
    for d in MOUTHS[which]:
        out = np.array(at(1, d, 0))
        side = np.array((-out[1], out[0], 0))
        fr = facing(d)
        m.box(out * (FACE - .02) + (0, 0, z), (1.42, .13, .62), IRON, rng, .04, frame=fr)
        for sg in (-1, 0, 1):
            o = out * (FACE - .1) + side * sg * .86 + np.array((0, 0, z))
            S.lathe(m, o, out, [(.37, 0), (.37, .86), (.41, .88), (.41, 1.12), (.385, 1.145), (.30, 1.145), (.29, 1.12), (.29, .12), (0, .12)], 24, IRON)
            S.ring(m, o, out, .26, .37, .07, .05, LIGHT, 24)
        for sx in (-1.32, 1.32):
            for sz in (-.48, .48):
                S.rivet(m, out * (FACE + .11) + side * sx + np.array((0, 0, z + sz)), out, .06, LIGHT)
    return m


# ------------------------------------------------------------------ the walked top

def slab_ring(m, rng, r0, r1, z, count):
    """Radial slabs, dead flat at z, their edges rounded down into the joint."""
    n = 3 if m.lo else 6
    drop = [(0.0, -.05), (.018, -.018), (.045, 0.0)]
    for i in range(count):
        a0, a1 = 2 * math.pi * i / count, 2 * math.pi * (i + 1) / count
        mid, ou, ov = (a0 + a1) / 2, *rng.uniform(0, 4, 2)
        uv = lambda r, a: (ou + r * math.sin(a - mid), ov + r * math.cos(a - mid))
        rs = [(r0 + g, g, dz) for g, dz in drop] + [(r1 - g, g, dz) for g, dz in drop[::-1]] if not m.lo else [(r0, 0, 0), (r1, 0, 0)]
        rows = []
        for r, g, dz in rs:                                       # along each arc: the sides' own rounding, then the flat
            if m.lo:
                rows.append([(r, t, 0.0) for t in np.linspace(a0, a1, n + 1)])
                continue
            side = [(a0 + q / r, e) for q, e in drop]
            mids = [(t, 0.0) for t in np.linspace(a0 + .045 / r, a1 - .045 / r, n + 1)[1:-1]]
            end = [(a1 - q / r, e) for q, e in drop[::-1]]
            rows.append([(r, t, min(e, dz)) for t, e in side + mids + end])
        for p, q in zip(rows[:-1], rows[1:]):
            for j in range(len(p) - 1):
                e = (p[j], p[j + 1], q[j + 1], q[j])
                nr = []
                for r, t, dz in e:
                    tilt = 0.0 if dz == 0 else .45 if dz > -.03 else .9
                    rad = -1 if r < (r0 + r1) / 2 and r - r0 < .03 else 1 if r1 - r < .03 else 0
                    tan = -1 if (t - a0) * r < .03 else 1 if (a1 - t) * r < .03 else 0
                    nr.append((tilt * (rad * math.cos(t) - tan * math.sin(t)), tilt * (rad * math.sin(t) + tan * math.cos(t)), 1.0))
                m.poly([(r * math.cos(t), r * math.sin(t), z + dz) for r, t, dz in e], nr, [uv(r, t) for r, t, _ in e], SLAB)


def top(which, lo=False):
    z = (WEST if which == "West" else EAST)[2]
    m, rng = S.new(lo), np.random.default_rng(31)
    X.turned(m, [(R - .03, z - .08), (BED - .2, z - .08)], 48, IRON, (0, 0))              # shut under the joints
    slab_ring(m, rng, BED + .13, R - .17, z, WIDE)
    S.lathe(m, (0, 0, z), UP, [(R - .10, -.27), (R, -.255), (R, -.02), (R - .02, 0), (R - .16, 0), (R - .17, -.03)], 96, LIGHT)     # the rim, flush
    for i in range(28):
        S.rivet(m, at(R, 360 * (i + .5) / 28, z - .14), at(1, 360 * (i + .5) / 28, 0), .05, LIGHT)
    S.lathe(m, (0, 0, z), UP, [(BED + .12, -.03), (BED + .11, 0), (BED + .02, 0), (BED, -.03)], 72, LIGHT)                          # the bed's edge, flush too
    if which == "West":                                           # the brushed silver plate, a turned groove near its edge
        S.lathe(m, (0, 0, z), UP, [(BED - .02, -.04), (BED - .05, 0), (BED - .40, 0), (BED - .42, -.02), (BED - .46, -.02), (BED - .48, 0), (3.6, 0), (FLUE, 0)], 72, SILVER)
    else:                                                         # the pan: level where one walks, a little drift round chimney and pots
        rad = [BED - .01, 4.4, 4.0, 3.6, 3.2, 2.8, 2.5, FLUE] if not lo else [BED - .01, 3.6, FLUE]
        seg = 24 if lo else 96
        hold = [np.array(at(POT_R, d, 0)[:2]) for d in POTS]

        def height(p):
            near = min(np.linalg.norm(p - c) for c in hold)
            return .035 * math.exp(-max(0.0, near - .85) * 6) + .04 * max(0.0, 1 - (np.linalg.norm(p) - FLUE) / .35)
        for r1, r0 in zip(rad[:-1], rad[1:]):
            for i in range(seg):
                p = [np.array((r * math.cos(a), r * math.sin(a))) for r, a in ((r0, 2 * math.pi * i / seg), (r1, 2 * math.pi * i / seg), (r1, 2 * math.pi * (i + 1) / seg), (r0, 2 * math.pi * (i + 1) / seg))]
                m.poly([(*e, z + (0 if lo else height(e))) for e in p], [UP] * 4, p, SAND)
    return m


# ------------------------------------------------------------------ the chimney

def flue(which, lo=False):
    """Iron drums on one another, a riveted foot, a thick collar round its open mouth, 9 m over the top (sheet A03, concept C;
    12-29, the user: "관 낮춰줘"; it ran up into the ceiling at 34 before)."""
    z = (WEST if which == "West" else EAST)[2]
    m = S.new(lo)
    end, big = z + FLUE_H, 1.0 if which == "West" else .55         # the west one has the room for the sheet's wide foot
    tall = 1.3 if which == "West" else .75
    n = max(1, round((end - 2.3 - z - .55) / 3.2))
    h = (end - 2.3 - z - .55) / n
    S.lathe(m, (0, 0, z), UP, [(FLUE + a * big, b * tall) for a, b in ((.95, 0), (.98, .03), (.98, .30), (.94, .35), (.50, .52), (.30, .60), (.22, .68), (.20, .74), (.14, .78), (-.02, .78))], 64, LIGHT)
    for i in range(16):
        d = 360 * (i + .5) / 16
        a = math.radians(d)
        S.rivet(m, at(FLUE + .72 * big, d, z + .435 * tall), (math.cos(a) * .38, math.sin(a) * .38, .92), .05 + .04 * big, LIGHT)
    for i in range(n):
        a, b = z + .55 + h * i, z + .55 + h * (i + 1)
        S.lathe(m, (0, 0, 0), UP, [(FLUE - .10, a), (FLUE - .10, a + .035), (FLUE - .03, a + .05), (FLUE, a + .10), (FLUE, (a + b) / 2), (FLUE, b - .10), (FLUE - .03, b - .05), (FLUE - .10, b - .035), (FLUE - .10, b)], 56, IRON)
    c = end - 2.3
    S.lathe(m, (0, 0, 0), UP, [(FLUE - .02, c - .02), (FLUE + .27, c + .05), (FLUE + .34, c + .13), (FLUE + .34, end - .06), (FLUE + .28, end), (FLUE - .24, end), (FLUE - .30, end - .06), (FLUE - .30, end - 3.2), (0, end - 3.2)], 56, IRON)
    return m


# ------------------------------------------------------------------ the east athanor's own things

def fire_wall(lo=False):
    """Two posts in brass caps and feet, grey stones between them, a brass rail on top (sheet A03, the last piece); it stands on the top
    from the chimney out past the rim, the outer end on a bracket. 2.4 m (the builder's FireWallH): at 1.2 m a jump and a dive went
    over it (12-29, the user: "점프 다이빙으로 넘어가 지니깐 높게")."""
    m, rng = S.new(lo), np.random.default_rng(41)
    z, r0, r1, fr = EAST[2], FLUE + .06, R + 1.2, facing(WALL)
    fr = np.stack((fr[:, 1], -fr[:, 0], fr[:, 2]), 1)             # x runs out along the wall
    put = lambda x, y, h: fr @ np.array((x, y, h)) + (0, 0, z)
    box = lambda c, h, mat, ch=.03, **kw: m.box(put(*c), h, mat, rng, ch, frame=fr, **kw)
    post, top_ = .33, 2.4
    ends = (r0 + post, r1 - post)
    for x in ends:
        low = -.32 if x > R else 0.0
        box((x, 0, (low + top_ - .06) / 2), (post, post, (top_ - .06 - low) / 2), SLAB, .05)
        box((x, 0, top_ / 2), (post + .045, post + .045, .035), BRASS, .015)             # a band half way up
        box((x, 0, .14), (post + .05, post + .05, .045), BRASS, .02)
        box((x, 0, .05), (post + .035, post + .035, .055), SLAB, .02)
        box((x, 0, top_ - .05), (post + .05, post + .05, .045), BRASS, .02)
        box((x, 0, top_ + .10), (post + .03, post + .03, .11), SLAB, .05)
    a, b = ends[0] + post, ends[1] - post
    n, rows = 4, 7
    box(((a + b) / 2, 0, top_ / 2), ((b - a) / 2, .15, top_ / 2 - .1), SLAB, .01)        # a core behind the joints
    box(((a + b) / 2, 0, .07), ((b - a) / 2, .24, .07), SLAB, .03)
    for j in range(rows):
        edge = np.linspace(a, b, n + 1) if j % 2 == 0 else np.concatenate([[a], (np.linspace(a, b, n + 1)[:-1] + np.linspace(a, b, n + 1)[1:]) / 2, [b]])
        za, zb = .14 + (top_ - .28) * j / rows, .14 + (top_ - .28) * (j + 1) / rows
        for q0, q1 in zip(edge[:-1], edge[1:]):
            box(((q0 + q1) / 2, 0, (za + zb) / 2), ((q1 - q0) / 2, .20, (zb - za) / 2), SLAB, .035)
    box(((a + b) / 2, 0, top_ - .07), ((b - a) / 2 + .01, .25, .07), BRASS, .035)
    # the bracket under the end that hangs over
    for out, zb, zt, w in ((1.16, -.80, -.30, .34), (.62, -1.42, -.80, .29)):
        box((R + out / 2 - .1, 0, (zb + zt) / 2), (out / 2 + .1, w, (zt - zb) / 2), SLAB, .09)
    return m


def worm(lo=False):
    """The cooling worm: a copper pipe that runs up in turns between two brass posts. Its front is the builder's flat face
    (2.4 m wide, 4.4 m high, .5 m off the wall), the brass box on top level with the walk."""
    m, rng = S.new(lo), np.random.default_rng(42)
    fr, half, face_, z1 = facing(WORM), 1.2, R + .5, EAST[2]
    fr = np.stack((-fr[:, 0], fr[:, 1], fr[:, 2]), 1)
    put = lambda x, y, z: fr @ np.array((x, y, 0.0)) + np.array((0, 0, z))
    box = lambda c, h, mat, ch=.03, **kw: m.box(put(*c), h, mat, rng, ch, frame=fr, **kw)
    r, low, high, n = .185, L2 + .34, z1 - .34, 9
    pitch = (high - low - 2 * r) / (n - 1)
    box((0, (R - .55 + face_ - .40) / 2, (L2 - .3 + z1 - .02) / 2), (half - .04, (face_ - .40 - R + .55) / 2, (z1 - .02 - L2 + .3) / 2), IRON, .03)     # the plate behind
    y, end, seg = face_ - r, half - .30, 10 if lo else 18
    pts = [(-end + .1, y, L2 + .1)]
    for i in range(n):                                            # turn after turn, a half circle at each end
        z, sg = low + r + pitch * i, 1 if i % 2 == 0 else -1
        for x in np.linspace(-end + .30, end - .30, 2 if lo else 4):
            pts.append((sg * x, y, z))
        if i < n - 1:
            for t in np.linspace(-90, 90, 5 if lo else 9)[1:-1]:
                pts.append((sg * (end - .30 + pitch / 2 * math.cos(math.radians(t))), y, z + pitch / 2 + pitch / 2 * math.sin(math.radians(t))))
    pts = pts[1:]
    X.tube(m, [(*put(*p), r) for p in pts], seg, COPPER, fr[:, 1])
    for z, yy in ((low + r, 1), (high - r, 1)):                   # both ends turn back into the plate
        sg = -1 if z < z1 - 2 else (1 if n % 2 else -1)
        S.rod(m, put(sg * (end - .30), y, z), put(sg * (end - .30), y - .5, z), r, COPPER, seg)
        m_ = put(sg * (end - .30), y, z)
        S.lathe(m, m_, sg * fr[:, 0], [(r, 0), (r * .92, .07), (r * .6, .13), (0, .15)], seg, COPPER)
    for sg in (-1, 1):                                            # the posts
        box((sg * (half - .10), (R - .55 + face_ - .04) / 2, (L2 + z1) / 2 - .02), (.10, (face_ - .04 - R + .55) / 2, (z1 - L2) / 2 - .04), BRASS, .035)
        for z in np.linspace(low + r + pitch, high - r - pitch, 4):
            box((sg * (half - .105), face_ - .045, z), (.135, .045, .10), LIGHT, .02)
            S.rivet(m, put(sg * (half - .105), face_, z), fr[:, 1], .05, BRASS)
    for z, h in ((L2 + .15, .17), (z1 - .166, .16)):               # the boxes at foot and head; the upper one is stood on
        box((0, (R - .55 + face_) / 2, z), (half + .03 if z < z1 - 2 else half, (face_ - R + .55) / 2, h), BRASS, .03)
        for x in (-.8, 0, .8):
            S.rivet(m, put(x, face_, z), fr[:, 1], .055, BRASS)
    return m


def landing(lo=False):
    """The floor at the worm's foot (8.8 m), 2.8 m square, on two iron arms out of the wall."""
    m, rng = S.new(lo), np.random.default_rng(43)
    fr = facing(WORM)
    c = [tuple((fr @ np.array((x, y, 0.0)))[:2]) for x, y in ((-1.4, R + .02), (-1.4, R + 2.8), (1.4, R + 2.8), (1.4, R + .02))]
    area = sum(a[0] * b[1] - a[1] * b[0] for a, b in zip(c, c[1:] + c[:1]))
    X.floor(m, rng, c if area > 0 else c[::-1], [True] * 4, L2, .6, 1.4)
    for x in (-1.0, 1.0):
        a, b = fr @ np.array((x, FACE - .05, 0.0)) + (0, 0, L2 - 2.7), fr @ np.array((x, R + 2.3, 0.0)) + (0, 0, L2 - .72)
        d = (b - a) / np.linalg.norm(b - a)
        m.box((a + b) / 2, (.13, .16, np.linalg.norm(b - a) / 2), IRON, rng, .03, frame=np.stack((fr[:, 0], np.cross(d, fr[:, 0]), d), 1))
        m.box(fr @ np.array((x, R + 1.35, 0.0)) + (0, 0, L2 - .67), (.15, 1.35, .08), IRON, rng, .03, frame=fr)
        m.box(fr @ np.array((x, FACE + .03, 0.0)) + (0, 0, L2 - 2.55), (.24, .12, .42), IRON, rng, .035, frame=fr)
    return m


def pot(lo=False):
    """A round copper belly on three brass feet, wider than its mouth; brass belts at foot and neck, the brew in it (sheet A03)."""
    m, rng = S.new(lo), np.random.default_rng(44)
    belly = X.curve([(.0, .34), (.40, .345), (.80, .42), (1.10, .62), (1.27, .93), (1.25, 1.22), (1.07, 1.46), (1.02, 1.52)], 2 if lo else 4)
    X.turned(m, belly, 48, COPPER, (0, 0))
    seam = [q for q in belly if q[0] > .8]
    for d in () if lo else range(6):
        X.tube(m, [(*at(q[0], 30 + 60 * d, q[1]), .012) for q in seam], 6, COPPER)
    S.lathe(m, (0, 0, 0), UP, [(.84, .39), (.95, .40), (1.03, .46), (1.05, .51), (1.03, .55), (.98, .56)], 48, BRASS)                 # the belt over the feet
    S.lathe(m, (0, 0, 0), UP, [(1.02, 1.49), (1.09, 1.50), (1.12, 1.54), (1.12, 1.58), (1.09, 1.62), (1.03, 1.63)], 48, BRASS)         # the neck's
    S.lathe(m, (0, 0, 0), UP, [(1.03, 1.61), (1.08, 1.65), (1.15, 1.67), (1.19, 1.71), (1.19, 1.76), (1.16, 1.795), (1.12, 1.80), (1.00, 1.80), (.97, 1.77), (.95, 1.55)], 48, COPPER)
    S.lathe(m, (0, 0, 0), UP, [(.97, 1.64), (0, 1.64)], 24, BREW)
    for i in range(3):                                            # the feet, splayed
        d = 90 + 120 * i
        fr = facing(d)
        lean = np.array(at(1, d, 0)) * .26 - np.array((0, 0, .966))
        ax = np.stack((fr[:, 0], np.cross(lean, fr[:, 0]), lean), 1)
        m.box(at(.90, d, .27), (.23, .19, .25), BRASS, rng, .045, taper=.70, frame=ax)
        m.box(at(.98, d, .05), (.20, .19, .05), BRASS, rng, .03, frame=fr)
    for i in range(6):                                            # the bosses with their rings
        d = 60 * i
        o, axis = np.array(at(1.155, d, 1.345)), np.array(at(1, d, 0)) + (0, 0, .55)
        S.lathe(m, o, axis, [(.18, -.09), (.18, .035), (.16, .06), (.105, .065), (.095, .045)], 22, BRASS)
        S.lathe(m, o, axis, [(.095, .035), (.09, .085), (.055, .125), (0, .135)], 14, BRASS)
    return m


def pot_lid(lo=False):
    """Its foot at z = 0 on the pot's rim."""
    m = S.new(lo)
    S.lathe(m, (0, 0, 0), UP, [(.95, .0), (1.15, .0), (1.185, .03), (1.185, .075), (1.15, .115), (1.08, .13), (1.05, .16), (1.00, .17)], 48, BRASS)
    X.turned(m, X.curve([(1.02, .155), (.93, .29), (.70, .47), (.40, .59), (.14, .62)], 2 if lo else 4), 48, COPPER, (0, 0))
    S.lathe(m, (0, 0, 0), UP, [(.25, .59), (.265, .62), (.25, .66), (.16, .685), (.13, .72), (.14, .75)], 28, BRASS)
    ball = [(max(0.0, .215 * math.sin(math.radians(t))), .93 - .20 * math.cos(math.radians(t))) for t in np.linspace(34, 180, 5 if lo else 11)]
    S.lathe(m, (0, 0, 0), UP, ball[:0] + [(.12, .74), ball[0]], 28, BRASS)
    X.turned(m, ball, 28, BRASS, (0, 0))
    S.lathe(m, (0, 0, 0), UP, [(.95, .0), (.90, .12), (0, .36)], 32, COPPER)              # its hollow side, seen while it rattles
    return m


# ------------------------------------------------------------------ the set

def build(lo=False, only=None):
    PARTS.clear()
    keep, H.STONE = H.STONE, SLAB                                 # al_hall's arch stones in the furnace's stone
    try:
        sets = {"West": [("Body", body("West", lo)), ("Mouths", mouths("West", lo)), ("Top", top("West", lo)), ("Flue", flue("West", lo))],
                "East": [("Body", body("East", lo)), ("Mouths", mouths("East", lo)), ("Top", top("East", lo)), ("Flue", flue("East", lo)), ("FireWall", fire_wall(lo)),
                         ("Worm", worm(lo)), ("Landing", landing(lo))]}
    finally:
        H.STONE = keep
    zero = np.zeros(3)
    for side, parts in sets.items():
        if only and side != only:
            continue
        base = np.array(((WEST if side == "West" else EAST)[0], (WEST if side == "West" else EAST)[1], 0.0))
        rows, extra, spots = [(m, zero, 1.0) for _, m in parts], [], []
        if side == "East":
            p, l = pot(lo), pot_lid(lo)
            spots = [(np.array(at(POT_R, d, EAST[2])), math.radians(d)) for d in POTS]
            lift = np.array((0, 0, POT_H))
            rows += [(p, spots[0][0], 1.0, spots[0][1]), (l, spots[0][0] + lift, 1.0, spots[0][1])]
            extra = [(q, s + (lift if q is l else 0), 1.0, a) for s, a in spots[1:] for q in (p, l)]
        plain = [(copy.copy(q[0]), *q[1:]) for q in rows]         # each half baked against the other as it was made: less memory at once
        for name, mine, rest in (("body", rows[:1], plain[1:]), ("rest", rows[1:], plain[:1])):
            path = "al_tower_%s_%s_%s" % (side.lower(), name, "far" if lo else "near")
            try:
                al_ao.bake(mine, path, lo, rest + extra, 1.0, .30)
            except (MemoryError, EOFError):                       # never leave half a file behind
                if os.path.exists(os.path.join(al_ao.STORE, path + ".pkl")):
                    os.remove(os.path.join(al_ao.STORE, path + ".pkl"))
                raise
        end = "_LOD1" if lo else ""
        for n, m in parts:
            PARTS[side + n] = m.object("AL_Tower" + side + "_" + n + end)
            PARTS[side + n].location = base
        for i, (s, a) in enumerate(spots):
            for n, m, z in (("Pot", p, 0.0), ("PotLid", l, POT_H)):
                ob = m.object("AL_" + n + end) if i == 0 else bpy.data.objects.new("AL_%s_%d%s" % (n, i + 1, end), PARTS[n + "1"].data)
                if i:
                    bpy.context.scene.collection.objects.link(ob)
                ob.location, ob.rotation_euler = base + s + (0, 0, z), (0, 0, a)
                PARTS["%s%d" % (n, i + 1)] = ob


# ------------------------------------------------------------------ checks and stills

def check(which):
    from mathutils.bvhtree import BVHTree
    from mathutils import Vector as V
    for lo in [q for q in (False, True) if which in ("check", "far" if q else "near")]:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        T.A.rk.LIB = T.A.LIB
        build(lo)
        bpy.context.view_layer.update()
        tri = {n: (o.data.calc_loop_triangles(), len(o.data.loop_triangles))[1] for n, o in PARTS.items()}
        print("AL_TOWER", "far" if lo else "near", sum(tri.values()), tri)
        verts, faces, owner = [], [], []
        for n, o in PARTS.items():
            k = len(verts)
            verts += [o.matrix_world @ v.co for v in o.data.vertices]
            faces += [[k + i for i in t.vertices] for t in o.data.loop_triangles]
            owner += [n] * len(o.data.loop_triangles)
        tree = BVHTree.FromPolygons(verts, faces)
        for side, (x, y, z) in (("West", WEST), ("East", EAST)):
            worst, holes, lowest, count = {}, 0, 0.0, 0           # straight down on the walk, every 10 cm or so
            for r in np.arange(2.8, R - .01, .1):
                for d in np.arange(0, 360, 1.0):
                    p, _, f, _ = tree.ray_cast(V(at(r, d, z + 2.95)) + V((x, y, 0)), V((0, 0, -1)), 4)
                    count += 1
                    if p is None or p.z < z - .2:
                        holes += 1
                    elif p.z > z + .012:
                        n = owner[f]
                        c, h, a, b = worst.get(n, (0, 0.0, 99.0, 0.0))
                        worst[n] = (c + 1, max(h, round(p.z - z, 3)), min(a, round(r, 1)), max(b, round(r, 1)))
                    else:
                        lowest = min(lowest, p.z - z)
            wide = max(math.hypot(v.co.x, v.co.y) for n in ("Body", "Top") for v in PARTS[side + n].data.vertices if v.co.z > FLOOR + 3)
            print("AL_TOWER", side, "walk:", count, "rays, holes", holes, "deepest joint", round(lowest, 3), "over it (count, height, from r, to r)", worst, "widest over the foot", round(wide, 3))
        fr, hits = facing(WORM), []                               # the held face: how far the model stands behind or before it
        for u in np.arange(-1.15, 1.16, .05):
            for z in np.arange(L2 + .05, EAST[2], .05):
                o = fr @ np.array((u, R + 1.5, 0.0)) + (EAST[0], EAST[1], z)
                p, _, f, _ = tree.ray_cast(V(o), V(-fr[:, 1]), 3)
                hits.append(99 if p is None else 1.5 - (p - V(o)).length - .5)
        hits = np.array(hits)
        print("AL_TOWER worm's face: in front of the builder's by at most %.3f, behind it by %.3f on average, %.3f at most" % (hits.max(), -hits.mean(), -hits.min()))


def lights(sc, rows):
    V = T.k.Vector
    for o in [o for o in sc.objects if o.type == "LIGHT"]:
        bpy.data.objects.remove(o)
    for p, to, colour, watts, size in rows:
        l = bpy.data.lights.new("zone", "AREA")
        l.color, l.energy, l.size = colour, watts, size
        o = bpy.data.objects.new("zone", l)
        sc.collection.objects.link(o)
        o.location = p
        o.rotation_euler = (V(to) - V(p)).to_track_quat("-Z", "Y").to_euler()


VIEWS = {  # eye, to (metres from the tower's axis; z = the hall's), lens
    "west": ("West", (-2.0, -21, 14.5), (.3, 0, .6), 26), "east": ("East", (-13, -21, 21.5), (.3, .3, 8.6), 24),
    "pots": ("East", (4.6, -10.6, 19.6), (1.0, -.6, 13.6), 26), "worm": ("East", (-5.6, 17.5, 12.0), (-1.9, 6.0, 10.6), 30),
    "fire": ("West", (-3.4, -15.5, -4.4), (.2, -6, -3.6), 24), "wall": ("East", (-9.5, 8.6, 16.2), (-2.6, 3.4, 13.6), 26)}
SHEET = {"sheet_west": 80, "sheet_pot": 14, "sheet_flue": 60, "sheet_wall": 24}


def shoot(what):
    lo, what = what.startswith("far_"), what.replace("far_", "")
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    T.A.rk.LIB = T.A.LIB
    V = T.k.Vector
    if what in SHEET:                                             # one piece as the sheet shows it, white ground, from a little above
        sc, cam = T.A.jw._studio(T.k, 900, 900)
        build(lo, "West" if what in ("sheet_west", "sheet_flue") else "East")
        mine = {"sheet_west": ("WestBody", "WestTop", "WestMouths"), "sheet_pot": ("Pot1", "PotLid1"), "sheet_flue": ("WestFlue",), "sheet_wall": ("EastFireWall",)}[what]
        for n, o in PARTS.items():
            o.hide_render = n not in mine
        lights(sc, ())
        for way, watts in (((9, 13, -26), 3.4), ((-14, 10, -10), 1.0)):
            s = bpy.data.lights.new("sun", "SUN")
            s.energy, s.angle = watts, .2
            o = bpy.data.objects.new("sun", s)
            sc.collection.objects.link(o)
            o.rotation_euler = V(way).to_track_quat("-Z", "Y").to_euler()
        bpy.context.view_layer.update()
        to = {"sheet_west": V((WEST[0], WEST[1], -2.3)), "sheet_pot": (PARTS["Pot1"].location if "Pot1" in PARTS else V()) + V((0, 0, 1.25)), "sheet_flue": V((WEST[0], WEST[1], 7.4)),
              "sheet_wall": V((EAST[0], EAST[1], 0)) + V(at(5.4, WALL, EAST[2] + .3))}[what]
        yaw = {"sheet_wall": WALL + 62}.get(what, 262)
        dist = SHEET[what]
        t, e = math.radians(yaw), math.radians(28)
        cam.location = to + V((math.cos(t) * math.cos(e), math.sin(t) * math.cos(e), math.sin(e))) * dist
        cam.data.lens, cam.data.clip_end = {"sheet_west": 130, "sheet_pot": 130, "sheet_flue": 200, "sheet_wall": 105}[what], 400
        cam.rotation_euler = (to - cam.location).to_track_quat("-Z", "Y").to_euler()
    else:
        sc, cam = T.A.jw._studio(T.k, 1400, 900)
        build(lo)
        H.ring(True)
        T.mood(sc)
        lights(sc, (((-34, -12, 22), (-29, 10, 2), (.78, .85, 1.0), 9000, 8), ((-18, 24, 16), (-29, 10, 0), (.86, .88, 1.0), 5000, 8), ((-29, -6, -7), (-29, 10, -3), (1.0, .5, .2), 1500, 6),
                    ((20, -16, 27), (29, 2, 11), (1.0, .74, .62), 9500, 8), ((14, 16, 24), (29, 4, 11), (1.0, .60, .42), 6000, 8), ((30, -16, -7), (29, 2, 0), (1.0, .34, .12), 3500, 7),
                    ((0, 30, 31), (0, 8, 10), (1.0, .76, .46), 6000, 8)))
        bpy.ops.mesh.primitive_plane_add(size=86, location=(0, 0, FLOOR))
        ob = bpy.context.object
        for d in ob.data.uv_layers[0].data:
            d.uv = d.uv * 86
        ob.data.materials.append(T.A.rk._material(bpy, "AL_Slag", T.INFO["AL_Slag"]))
        if what == "whole":                                       # the two with the still between them
            S.build(True)
            X.build(True)
            eye, to, lens = V((0, -33, 25)), V((0, 6, 5.5)), 18
        else:
            side, eye, to, lens = VIEWS[what]
            base = V(((WEST if side == "West" else EAST)[0], (WEST if side == "West" else EAST)[1], 0))
            eye, to = base + V(eye), base + V(to)
        cam.data.lens, cam.location = lens, eye
        cam.rotation_euler = (to - eye).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, ("far_" if lo else "") + what + ".png")
    bpy.ops.render.render(write_still=True)
    if what == "east" and not lo:
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "al_tower.blend"), compress=True)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1]
    check(a) if a in ("check", "near", "far") else shoot(a)

# R1178: the court at the end of 1-5 the rooks' rampart walk: "성채 안마당", the ward behind the citadel's gate.
#   python c15_rampart.py
#
# The keep bridge runs into a gate between two towers that are rooks, and out into the last ward before the palace. Its
# walls are the garrison's: deep arches with the drill day's engines put away in them (scaling ladders, a ballista, the ram,
# shot, pavises), turrets like rooks growing out of the piers, a crenellated walk with a higher wall behind it, and over the
# middle of each side the cranes at their work - a giant rook on the one, a giant knight on the other, just set on its
# stand. Across the ward the palace.
#
# The section's own end (the keep's plain front, a grey box behind the exit) goes when this court stands there: its gate is
# built three metres nearer, so that the exit is the gate's inner side. The ward stands sixteen metres over the bailey.
#
# R1153 (12-26): the rampart has its models now (RookRampartDressing). Their last building, which stood where this gate does,
# goes too, the bridge's rails end with their posts before the gate, and the stone here has the colour of theirs.
import math

import numpy as np

import court_kit as K
import palace_front as P
from court_kit import Frame, Hole, Side, facing, norm

COURT = "C15_Rampart"
MODEL = "PawnRushCourts/%s/%s" % (COURT, COURT)
STONE, TRIM, DEEP = "PRC | FortStone", "PRC | FortTrim", "PRC | FortDeep"
FLAGS = "PRC | FortFlags"
TIMBER, BOARDS, PLANKS = ("PRC | Stable" + n for n in ("Timber", "Boards", "Planks"))
IRON, GOLD, WALNUT, ROPE, DARK, CREAM = ("RCY | " + n for n in ("Iron", "Gold", "Walnut", "Rope", "Oldiron", "Marble"))
NAVY, GLASS = "GC | royal blue", "GC | gate blue dark"
STYLE = P.Style(wall=STONE, trim=TRIM, plinth=DEEP, band=GOLD, accent=DEEP, roof="GC | gate blue", ridge=GOLD, gold=GOLD, wood=WALNUT, iron=IRON,
                glass=GLASS, dark=DARK, course=.86, block=1.25, r=.08, depth=.075, jitter=.022, puff=.34, tiles=7, lip=.05,
                field=CREAM, cloth=NAVY, candle=CREAM, runner=(NAVY, "GC | gold"), apron=DEEP)
BED = -16.                                     # the bailey's grass
FACE = 22.12
PIERS = [.60 + 4.72 * i for i in range(6)]
MID = [(a + b) / 2 for a, b in zip(PIERS, PIERS[1:])]
END = 24.75                                    # the palace's curtain wall
WALK = 7.4                                     # the wall walk
NICHE = 2.5                                    # the arches' depth
BACK, OUT = 5.1, 6.0                           # the high outer wall behind the walk: its two faces
HIGH = 11.2                                    # its walk's edge, under the merlons
SOUTH = -3.                                    # the gate's front
GATE = Hole(0., 2.96, 0., 3.1, rise=2.1)          # the bridge's rails (|x| 3 .. 3.3) end inside its jambs
STAND = (8.15, 1.02, .6)                       # the statues' stand: its top, their half, how far behind the front they stand
STEP = PIERS[1]                                # behind this pier the arches stand on the mini-game's raised floor
GATE_TOWER = (8.3, -3.42, 3.4, 9.9)            # x, z, radius, where its head begins
CORNER = (28.4, -.6, 3.3, 8.7)


def floor_at(z):
    return .4 if z > STEP else 0.


# ------------------------------------------------------------------------------------------------------------ small things
def rook(q, x, z, r, y, out=.72, n=9, high=.98, mat=STONE, rows=.5, ring=True):
    """The head of a tower that is a rook: a gold ring, the flare, the round parapet and its merlons."""
    R = r + out
    if ring:
        q.lathe(x, z, [(r - .02, -.13), (r + .09, -.11), (r + .09, .11), (r - .02, .13)], GOLD, y=y - .3, n=28 if r > 2 else 18)
    q.lathe(x, z, [(r - .3, -.1), (r - .02, -.1), (r + .07, 0), (r + out * .42, .3), (R - .08, .68), (R, .74), (R, .98)], TRIM, y=y, n=28 if r > 2 else 18, crease=30)
    q.drum(x, z, R - .06, y + .96, y + 1.9, mat, course=rows, block=.95 if r > 2 else .66, depth=.055, r=.05, jitter=.012, puff=.2)
    q.lathe(x, z, [(R - .1, 1.86), (R + .02, 1.86), (R + .08, 1.9), (R + .08, 2.02), (R - .56, 2.02), (R - .56, 1.3)], TRIM, y=y, n=28 if r > 2 else 18, crease=30)
    q.lathe(x, z, [(R - .5, 1.32), (.01, 1.32)], DEEP, y=y, n=18)
    q.round_merlons(x, z, R + .02, y + 2., mat, n=n, fill=.58, high=high, thick=.56)


def loop(q, F, u, v, k=1.):
    """An arrow loop: a slit with a round eye at its foot, in a frame of trim."""
    q.cbox(F, u - .3 * k, u + .3 * k, v - 1.02 * k, v + 1.02 * k, -.1, .1, TRIM, .04, skip="b")
    q.faces([[F.at(u + a * k, v + b * k, .108) for a, b in ((-.07, -.6), (.07, -.6), (.07, .84), (-.07, .84))]], DARK, out=F.w)
    t = np.linspace(0, 2 * math.pi, 9)[:-1]
    eye = [F.at(u + math.cos(a) * .15 * k, v - .66 * k + math.sin(a) * .15 * k, .11) for a in t]
    q.faces([[eye[0], eye[n], eye[n + 1]] for n in range(1, 7)], DARK, out=F.w)


ROOK = [((-.34, 0), (.34, 0), (.34, .12), (-.34, .12)), ((-.29, .12), (.29, .12), (.19, .26), (-.19, .26)), ((-.19, .26), (.19, .26), (.16, .66), (-.16, .66)),
        ((-.16, .66), (.16, .66), (.31, .78), (-.31, .78)), ((-.31, .78), (.31, .78), (.31, .9), (-.31, .9))] + \
       [((a, .9), (a + .15, .9), (a + .15, 1.06), (a, 1.06)) for a in (-.31, -.075, .16)]


def sign(q, F, u, v, k, w, mat=GOLD):
    """A rook in flat gold on a shield."""
    for quad in ROOK:
        q.faces([[F.at(u + a * k, v + b * k, w) for a, b in quad]], mat, out=F.w)


def ladders(q, S, z, y0):
    """Scaling ladders leant in a row on the back wall."""
    for i, (dz, d, h, tilt) in enumerate(((-.95, 1.35, 3.7, .02), (-.1, 1.0, 3.35, -.03), (.85, 1.3, 3.8, .05))):
        a = np.array([S.x(d), y0, z + dz])
        b = np.array([S.x(NICHE - .18), y0 + h, z + dz + tilt * h])
        for s in (-.27, .27):
            q.beam(a + (0, 0, s), b + (0, 0, s), .085, .11, TIMBER, .02)
        n = 9 if not q.low else 5
        for k in range(1, n + 1):
            p = a + (b - a) * k / (n + .8)
            q.tube([p + (0, 0, -.27), p + (0, 0, .27)], .034, WALNUT, n=5)
        for t in (.12, .93):
            p = a + (b - a) * t
            for s in (-.27, .27):
                q.box(p[0] - .075, p[0] + .075, p[1] - .06, p[1] + .06, p[2] + s - .06, p[2] + s + .06, IRON, .015)


def shot(q, S, z, y0):
    """Stone shot for the engines, piled in a frame; a barrel and a coil of rope beside it."""
    r, d = .27, 1.35
    S.box(d - .95, d + .85, y0, y0 + .16, z - 1.25, z - 1.12, TIMBER, .03, skip="d")
    S.box(d - .95, d + .85, y0, y0 + .16, z + .5, z + .63, TIMBER, .03, skip="d")
    S.box(d - .95, d - .82, y0, y0 + .16, z - 1.2, z + .58, TIMBER, .03, skip="d")
    for row, n in enumerate((3, 2, 1)):
        for i in range(n):
            for j in range(n):
                q.ball(S.x(d + (i - (n - 1) / 2) * 2 * r), y0 + r + row * r * 1.42, z - .32 + (j - (n - 1) / 2) * 2 * r, r * .985, TRIM, n=12)
    x, zz = S.x(1.55), z + 1.08
    q.lathe(x, zz, [(.3, 0), (.38, .14), (.4, .46), (.36, .78), (.32, .9), (.28, .9), (.27, .84), (.02, .82)], TIMBER, y=y0, n=14)
    for v in (.13, .43, .75):
        q.lathe(x, zz, [(.36, v - .04), (.412, v - .03), (.412, v + .03), (.36, v + .04)], IRON, y=y0, n=14)
    for k in range(4):
        t = np.linspace(0, 2 * math.pi, 15)
        q.tube(np.stack([S.x(.62) + np.cos(t) * (.3 - .012 * k), np.full(15, y0 + .05 + .075 * k), z + 1.05 + np.sin(t) * (.3 - .012 * k)], 1), .042, ROPE, n=5)


def pavises(q, S, z, y0):
    """The garrison's great shields stood against the wall: navy, rimmed in gold, a gold rook on each."""
    for i, (dz, d, turn) in enumerate(((-1.02, 1.7, .10), (0., 1.45, 0.), (1.02, 1.7, -.10))):
        lean = .16
        u = norm(np.array([S.side * turn, 0., 1.])) * (1 if S.side < 0 else -1)
        w0 = np.array([-S.side, 0., 0.])
        v = norm(np.array([S.side * lean, 1., 0.]))
        w = norm(np.cross(u, v))
        if np.dot(w, w0) < 0:
            w = -w
        F = Frame(np.array([S.x(d), y0 + .02, z + dz]), u, v, w)
        q.cbox(F, -.46, .46, 0., 1.78, -.05, .05, GOLD, .05, puff=.1)
        q.cbox(F, -.39, .39, .07, 1.71, .0, .075, NAVY, .03, skip="b", puff=.5)
        q.cbox(F, -.075, .075, .1, .5, .07, .11, GOLD, .02, skip="b")
        q.cbox(F, -.075, .075, 1.36, 1.68, .07, .11, GOLD, .02, skip="b")
        sign(q, F, 0., .56, .72, .112)
        q.beam(F.at(0, 1.2, -.05), np.array([S.x(NICHE - .1), y0 + 1.55, z + dz]), .06, .06, TIMBER, .01)


def wheel(q, S, d, z, y, r=.46, w=.12):
    """A cart wheel standing along the court's side (its axle across it)."""
    c = np.array([S.x(d), y + r, z])
    t = np.linspace(0, 2 * math.pi, 17 if not q.low else 9)
    ring = lambda k: np.stack([np.cos(t) * k, np.sin(t) * k], 1)
    for k, h, mat in ((r, w * .5 + .006, IRON), (r * .93, w * .5, TIMBER)):
        a, b = ring(k), ring(k * (.93 if mat == IRON else .74))
        for s in (-1, 1):
            P0 = np.stack([c[0] + a[:, 0], c[1] + a[:, 1], np.full(len(t), z + s * h)], 1)
            P1 = np.stack([c[0] + b[:, 0], c[1] + b[:, 1], np.full(len(t), z + s * h)], 1)
            q.faces(np.stack([P0[:-1], P0[1:], P1[1:], P1[:-1]], 1), mat, out=(0, 0, s))
        G = np.stack([np.stack([c[0] + a[:, 0], c[1] + a[:, 1], np.full(len(t), z + s * h)], 1) for s in (-1, 1)])
        q.grid(G, mat, N=np.stack([np.stack([np.cos(t), np.sin(t), 0 * t], 1)] * 2))
        if mat == TIMBER:
            G = np.stack([np.stack([c[0] + b[:, 0], c[1] + b[:, 1], np.full(len(t), z + s * h)], 1) for s in (-1, 1)])
            q.grid(G, mat, N=-np.stack([np.stack([np.cos(t), np.sin(t), 0 * t], 1)] * 2))
    n = 8 if not q.low else 6
    for i in range(n):
        a = 2 * math.pi * i / n
        q.beam(c + (math.cos(a) * .06, math.sin(a) * .06, 0), c + (math.cos(a) * r * .8, math.sin(a) * r * .8, 0), .055, .06, TIMBER, .012, skip="lr", up=(0, 0, 1.))
    q.tube([c + (0, 0, -w * .9), c + (0, 0, w * .9)], .09, IRON, n=8)


def ballista(q, S, z, y0):
    """A field ballista run in under the arch, its bolt laid, looking out into the court."""
    for s in (-1, 1):
        wheel(q, S, 1.35, z + s * .72, y0)
        S.box(1.0, 1.7, y0 + .44, y0 + .6, z + s * .42 - .07, z + s * .42 + .07, TIMBER, .025)
    q.tube([(S.x(1.35), y0 + .46, z - .72), (S.x(1.35), y0 + .46, z + .72)], .045, IRON, n=6)
    a, b = np.array([S.x(2.25), y0 + .86, z]), np.array([S.x(.34), y0 + 1.2, z])
    q.beam(a, b, .2, .2, TIMBER, .03)
    for s in (-1, 1):
        q.beam((S.x(1.55), y0 + .5, z + s * .42), (S.x(1.3), y0 + .96, z + s * .1), .11, .12, TIMBER, .02, skip="lr")
        q.beam((S.x(2.2), y0 + .03, z + s * .34), (S.x(1.95), y0 + .86, z + s * .08), .09, .1, TIMBER, .02, skip="lr")
    # the frame the arms turn in
    c = a + (b - a) * .74
    up = np.array([0, 1., 0])
    for v in (-.12, .44):
        q.beam(c + (0, v, -.52), c + (0, v, .52), .16, .12, TIMBER, .025)
    for s in (-.5, -.2, .2, .5):
        q.beam(c + (0, -.12, s), c + (0, .44, s), .12, .1, TIMBER, .02, skip="lr", up=(0, 0, 1.))
    tips = []
    for s in (-1, 1):
        root, tip = c + (0, .16, s * .34), c + (S.side * .34, .18, s * 1.22)
        bend = (root + tip) / 2 + np.array([-S.side * .1, .02, 0])
        t = np.linspace(0, 1, 6)[:, None]
        q.tube(root * (1 - t) ** 2 + 2 * bend * t * (1 - t) + tip * t ** 2, [.075, .072, .066, .056, .045, .03], WALNUT, n=6)
        q.tube([c + (0, -.1, s * .35), c + (0, .42, s * .35)], .085, ROPE, n=8)
        tips.append(tip)
    nock = a + (b - a) * .2 + up * .2
    q.tube([tips[0], nock, tips[1]], .014, ROPE, n=4)
    q.tube([nock, a + (b - a) * 1.04 + up * .2], .034, WALNUT, n=6)
    e = a + (b - a) * 1.04 + up * .2
    q.tube([e, e + (b - a) * .1], [.07, .004], IRON, n=6)


def ram(q, S, z, y0):
    """The ram on its chains in a timber frame, its iron head a ram's."""
    d = 1.4
    for s in (-1, 1):
        for a in (-1, 1):
            q.beam((S.x(d + a * .72), y0, z + s * 1.16), (S.x(d + a * .06), y0 + 2.5, z + s * 1.16), .14, .15, TIMBER, .025, skip="lr")
        S.box(d - .56, d + .56, y0 + .62, y0 + .75, z + s * 1.16 - .06, z + s * 1.16 + .06, TIMBER, .02, skip="no")
        q.tube([(S.x(d), y0 + 2.44, z + s * .78), (S.x(d), y0 + 1.42, z + s * .78)], .026, IRON, n=5)
        q.tube([(S.x(d), y0 + 1.16, z + s * .78 - .07), (S.x(d), y0 + 1.16, z + s * .78 + .07)], .29, IRON, n=12)
    q.beam((S.x(d), y0 + 2.5, z - 1.36), (S.x(d), y0 + 2.5, z + 1.36), .2, .2, TIMBER, .03)
    q.tube([(S.x(d), y0 + 1.16, z - 1.3), (S.x(d), y0 + 1.16, z + 1.05)], .26, WALNUT, n=12)
    q.tube([(S.x(d), y0 + 1.16, z + k) for k in (.98, 1.04, 1.3, 1.42, 1.44)], [.27, .3, .27, .17, .01], IRON, n=12)
    for s in (-1, 1):
        t = np.linspace(0, 1.75 * math.pi, 10)
        q.tube(np.stack([S.x(d) + s * (.24 + .05 * t / 3), y0 + 1.24 + np.sin(t) * .15, z + 1.2 - np.cos(t) * .15], 1), np.linspace(.055, .012, 10), IRON, n=5)
    for s in (-1, 1):                          # its little roof of hides
        A, B = np.array([S.x(d), y0 + 2.74, 0]), np.array([S.x(d + s * .84), y0 + 2.2, 0])
        q.faces([[A + (0, 0, z - 1.42), A + (0, 0, z + 1.42), B + (0, 0, z + 1.42), B + (0, 0, z - 1.42)]], BOARDS, out=(S.side * s, 1.4, 0))
        q.faces([[A + (0, -.05, z - 1.42), A + (0, -.05, z + 1.42), B + (0, -.05, z + 1.42), B + (0, -.05, z - 1.42)]], BOARDS, out=(-S.side * s, -1.4, 0))
        q.beam(B + (0, -.03, z - 1.42), B + (0, -.03, z + 1.42), .07, .09, TIMBER, .015)


# ------------------------------------------------------------------------------------------------------------ the ward's sides
def wall(q, side):
    """The wall round the ward: deep arches between piers, corbels, the walk's parapet, the stand in the middle of it."""
    S = Side(q, side, FACE)
    F = S.F
    S.foot(DEEP)
    arches = [Hole(z, 1.62, 0., 2.85, rise=1.42) for i, z in enumerate(MID) if i != 2]
    q.ashlar(F, .02, END, .7, 6.5, STONE, course=.83, block=1.38, depth=.075, r=.07, jitter=.022, holes=arches, puff=.34)
    edge = .02
    for h in arches + [None]:
        b = END if h is None else h.u - h.half
        q.cbox(F, edge - (.02 if edge > 1. else 0.), b + (.02 if h else 0.), 0., .7 + (floor_at((edge + b) / 2)), -1., .15, DEEP, .07, skip="d")
        edge = None if h is None else h.u + h.half
    for h in arches:
        q.arch(F, h, .6, TRIM, n=11, front=.105, reveal=NICHE, r=.055, course=.71, key=.1, key_mat=GOLD, soffit=STONE)
    for i, z in enumerate(PIERS):
        if z in (PIERS[2], PIERS[3]):
            for k in range(8):
                w, v = (.52, .38)[k % 2], .7 + floor_at(z) + k * (5.8 - floor_at(z)) / 8
                q.cbox(F, z - w, z + w, v + .008, v + (5.8 - floor_at(z)) / 8 - .008, -.1, .115, TRIM, .05, skip="b", puff=.25)
    # the walk on its corbels
    lo, hi = HOLD[0], HOLD[1]
    for a, b in ((.02, lo), (hi, END)):
        q.corbels(F, a + .06, b - .06, 6.52, TRIM, step=.92, wide=.36, high=.78, out=.5)
        q.cbox(F, a, b, 6.5, 6.8, -.3, .6, TRIM, .05, skip="")
        G = F.moved(w=.46)
        q.ashlar(G, a, b, 6.78, 8.06, STONE, course=.64, block=1.1, depth=.06, r=.055, jitter=.015, puff=.34)
        q.cbox(G, a, b, 8.02, 8.2, -.62, .12, TRIM, .045, skip="")
        q.merlons(G, a + .1, b - .1, 8.2, STONE, wide=1.0, gap=.78, high=.86, thick=.52, r=.07, w1=.03)
        q.panel(facing("w" if side < 0 else "e", S.x(.14)), a, b, WALK, 8.1, STONE)
        for way, z in (("s", a), ("n", b)):                         # its ends, at the stand and at the gate
            q.panel(facing(way, z), *sorted((S.x(-.46), S.x(.14))), 6.78, 8.06, STONE)
    q.panel(facing("up", WALK), *sorted((S.x(-.4), S.x(BACK))), .02, END, FLAGS)
    q.cbox(F, .02, END, 6.12, 6.24, -.1, .1, GOLD, .02, skip="b")


HOLD = (MID[2] - 1.62, MID[2] + 1.62)          # the stand, along the wall


def stand(q, side):
    """The stand over the middle of the side, on great brackets: the statue's (the layout sets it on); its banner's rod."""
    S = Side(q, side, FACE)
    F = S.F
    top, mid = STAND[0], MID[2]
    for u in (mid - 1.32, mid + 1.32):
        q.corbel(F, u, 6.05, .52, 1.5, .78, TRIM)
    q.cbox(F, *HOLD, 6.03, 6.4, -.6, .86, TRIM, .06)
    q.cbox(F, HOLD[0] + .1, HOLD[1] - .1, 6.38, 7.72, -2.2, .74, STONE, .07, skip="d", puff=.2)
    q.cbox(F, HOLD[0] + .06, HOLD[1] - .06, 7.42, 7.52, -2.2, .79, GOLD, .02, skip="b")
    q.cbox(F, *HOLD, 7.7, top, -2.3, .86, TRIM, .07)
    # the garrison's arms on its front
    q.cbox(F, mid - .62, mid + .62, 6.52, 7.32, .7, .8, GOLD, .05, skip="b")
    q.cbox(F, mid - .54, mid + .54, 6.59, 7.25, .7, .83, NAVY, .03, skip="b", puff=.5)
    sign(q, F, mid, 6.62, .56, .85)


def niches(q, side):
    """Behind the arches: the back wall with its loops, the floor, the engines."""
    S = Side(q, side, FACE)
    B = facing("w" if side > 0 else "e", S.x(NICHE))
    for a, b in ((.02, STEP), (STEP, END)):
        q.panel(facing("up", floor_at(b) - .012), *sorted((S.x(-.3), S.x(NICHE))), a, b, FLAGS)
    things = {0: ladders, 1: shot, 3: ballista, 4: pavises} if side < 0 else {0: pavises, 1: ram, 3: shot, 4: ladders}
    for i, thing in things.items():
        z, y = MID[i], floor_at(MID[i])
        q.ashlar(B, z - 1.66, z + 1.66, 0., 4.35, STONE, course=.71, block=1.1, depth=.05, r=.05, jitter=.015, puff=.34)
        loop(q, B.moved(w=.03), z, 2.75 + y * .5, .95)
        thing(q, S, z, y)


def turrets(q, side):
    """Rooks growing out of the piers next to the ends."""
    S = Side(q, side, FACE)
    for z in (PIERS[1], PIERS[4]):
        x = S.x(.42)
        q.lathe(x, z, [(.12, 3.62), (.3, 3.72), (.36, 3.9), (.32, 4.02), (.62, 4.3), (.7, 4.5), (.68, 4.62), (1.08, 5.0), (1.18, 5.22), (1.16, 5.34), (1.52, 5.78), (1.62, 6.0), (1.62, 6.24), (1.5, 6.32)],
                TRIM, y=0., n=22, crease=28)
        q.ball(x, 3.62, z, .17, GOLD, n=10)
        q.drum(x, z, 1.46, 6.3, 9.4, STONE, course=.62, block=.86, depth=.06, r=.055, jitter=.015, puff=.2)
        for a in (0, -62, 62):
            t = math.radians((180 if side > 0 else 0) + a)
            G = Frame((x + math.cos(t) * 1.45, 0, z + math.sin(t) * 1.45), (-math.sin(t), 0, math.cos(t)), (0, 1., 0), (math.cos(t), 0, math.sin(t)))
            loop(q, G, 0., 7.9, .62)
        rook(q, x, z, 1.5, 9.4, out=.5, n=8, high=.8, rows=.46)


def high_wall(q, side):
    """The higher wall behind the walk, its loops and merlons; its outer side down to the bailey."""
    S = Side(q, side, FACE)
    F = S.F.moved(w=-BACK)
    q.ashlar(F, .02, END, WALK, HIGH, STONE, course=.76, block=1.38, depth=.06, r=.065, jitter=.02, puff=.34)
    for z in (MID[0], MID[1], MID[3], MID[4]):
        loop(q, F.moved(w=.04), z, 9.3, .9)
    q.cbox(F, .02, END, HIGH - .06, HIGH + .16, -(OUT - BACK) - .08, .14, TRIM, .05, skip="")
    q.cbox(F, .02, END, 10.62, 10.72, -.1, .1, GOLD, .02, skip="blr")
    q.merlons(F, 1.0, END - .1, HIGH + .16, STONE, wide=1.12, gap=.86, high=1.05, thick=.62, r=.07, w1=.02)
    G = facing("e" if side > 0 else "w", S.x(OUT))
    q.ashlar(G, 0., 25., BED + 2.6, HIGH, STONE, course=1.02, block=1.6, depth=.06, r=.07, jitter=.02, puff=.34)
    q.faces([[G.at(0., BED - .2, .9), G.at(25., BED - .2, .9), G.at(25., BED + 2.64, .04), G.at(0., BED + 2.64, .04)]], DEEP, out=G.w + G.v * .3)
    for z in (10., 18.):
        q.cbox(G, z - .7, z + .7, BED, 4.2, -.1, .7, STONE, .09, skip="bd", puff=.2)
        q.faces([[G.at(z - .7, 4.2, .7), G.at(z + .7, 4.2, .7), G.at(z + .7, 5.3, .05), G.at(z - .7, 5.3, .05)]], TRIM, out=G.w + G.v)


def crane(q, side):
    """The crane that set the statue: a treadwheel on a trestle, a post, the jib over the stand, its ropes still round the stone."""
    S = Side(q, side, FACE)
    z0, y, d = MID[2], WALK, 3.4
    back = 1 if side < 0 else -1               # the wheel stands towards the palace on the one side, the gate on the other
    px, pz = S.x(d), z0 + back * 2.75
    top = y + 6.1
    q.box(px - .24, px + .24, y, top, pz - .24, pz + .24, TIMBER, .045, skip="d")
    for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        q.beam((px + a * 1.25, y + .1, pz + b * 1.25), (px + a * .1, y + 2., pz + b * .1), .17, .18, TIMBER, .03, skip="r", up=(0, 1., 0))
        q.box(px + min(a * 1.4, -.12 if b else 0), px + max(a * 1.4, .12 if b else 0), y, y + .2, pz + min(b * 1.4, -.12 if a else 0), pz + max(b * 1.4, .12 if a else 0), TIMBER, .03, skip="d")
    # the jib: from its tail over the post's head to over the statue
    tip = np.array([S.x(STAND[2]), y + 7.15, z0])
    head = np.array([px, top - .1, pz])
    tail = head - (tip - head) * .42
    q.beam(tail, tip + (tip - head) * .06, .3, .34, TIMBER, .04)
    q.beam((px, y + 3.7, pz), head + (tip - head) * .52, .2, .2, TIMBER, .03, skip="lr")
    q.box(px - .32, px + .32, top - .34, top - .1, pz - .32, pz + .32, IRON, .04)
    q.box(*sorted((tail[0] - .42, tail[0] + .42)), tail[1] - 1.05, tail[1] - .12, tail[2] - .42, tail[2] + .42, STONE, .08)
    for s in (-.3, .3):
        q.box(tail[0] + s - .05, tail[0] + s + .05, tail[1] - 1.1, tail[1] + .2, tail[2] - .45, tail[2] + .45, IRON, .015)
    # block, chain, sling
    crown = STAND[0] + 3.4
    q.tube([tip + (0, -.05, -.1), tip + (0, -.05, .1)], .24, IRON, n=12)
    q.tube([tip + (0, -.1, 0), (tip[0], crown + .52, tip[2])], .035, IRON, n=6)
    q.ball(tip[0], crown + .5, tip[2], .13, IRON, n=8)
    r = 1.0
    for a in range(4):
        t = math.pi / 4 + a * math.pi / 2
        cs, sn = math.cos(t), math.sin(t)
        q.tube([(tip[0], crown + .46, tip[2]), (tip[0] + cs * .92, crown - .12, tip[2] + sn * .92), (tip[0] + cs * .98, crown - .5, tip[2] + sn * .98)], .03, ROPE, n=5)
    # the treadwheel on its trestle
    c = np.array([S.x(3.2), y + 3.3, pz + back * 2.9])
    R, w = 1.75, .5
    t = np.linspace(0, 2 * math.pi, 21 if not q.low else 13)
    circle = np.stack([0 * t, np.sin(t), np.cos(t)], 1)
    for s in (-1, 1):
        o = c + (s * w, 0, 0)
        q.tube(o + circle * R, .075, TIMBER, n=6)
        q.tube(o + circle * R * .62, .05, TIMBER, n=5)
        for k in range(3):
            a = math.pi * k / 3 + .2
            v = np.array([0, math.sin(a), math.cos(a)])
            q.beam(o - v * R * .98, o + v * R * .98, .1, .1, TIMBER, .02, skip="lr", up=(1., 0, 0))
    n = 20 if not q.low else 10
    for k in range(n):
        a = 2 * math.pi * (k + .5) / n
        v, u = np.array([0, math.sin(a), math.cos(a)]), np.array([0, math.cos(a), -math.sin(a)])
        F = Frame(c + v * (R - .05), u, (1., 0, 0), v)
        q.cbox(F, -.24, .24, -w, w, -.035, .035, BOARDS, .01, along=1)
    q.tube([c + (-1.05, 0, 0), c + (1.05, 0, 0)], .12, WALNUT, n=8)
    for s in (-1, 1):
        for a in (-1, 1):
            q.beam((c[0] + s * .86, y, c[2] + a * 1.3), (c[0] + s * .86, c[1] + .1, c[2] + a * .05), .16, .17, TIMBER, .03, skip="lr")
        q.box(c[0] + s * .86 - .08, c[0] + s * .86 + .08, y + 1.1, y + 1.28, c[2] - .85, c[2] + .85, TIMBER, .02, skip="fb")
    drum = c + (-S.side * .82, 0, 0)
    q.tube([drum + (.2 * S.side, 0, 0), drum], .26, ROPE, n=10)
    q.tube([drum + (.1 * S.side, .25, 0), tail + (0, .24, 0), tip + (0, .24, 0)], .03, ROPE, n=5)


# ------------------------------------------------------------------------------------------------------------ the gate
def gate(q, front):
    """The citadel's front to the bailey and the keep bridge, the passage, the ward's side of it."""
    F, N = facing("s", SOUTH), facing("n", 0.)
    edge = FACE + OUT
    q.ashlar(F, -edge, edge, BED + 2.6, 0., STONE, course=1.0, block=1.62, depth=.07, r=.075, jitter=.022, puff=.34)
    q.faces([[F.at(-edge, BED - .2, .9), F.at(edge, BED - .2, .9), F.at(edge, BED + 2.64, .04), F.at(-edge, BED + 2.64, .04)]], DEEP, out=F.w + F.v * .3)
    q.ashlar(F, -edge, edge, 0., 6.6, STONE, course=.83, block=1.45, depth=.07, r=.07, jitter=.022, holes=[GATE], puff=.34)
    q.arch(F, GATE, .72, TRIM, n=13, front=.14, reveal=1.52, r=.07, course=.78, key=.2, key_mat=GOLD, soffit=STONE)
    q.arch(N, GATE, .66, TRIM, n=13, front=.1, reveal=1.52, r=.06, course=.78, key=.16, key_mat=GOLD, soffit=STONE)
    q.cbox(F, -edge, edge, -.62, -.52, -.1, .1, GOLD, .02, skip="blr")
    # the portcullis drawn up into its slot: the points under the crown
    for k in range(9):
        x = -2.4 + .6 * k
        top = GATE.spring + GATE.rise * math.sqrt(max(0., 1 - (x / 3.) ** 2)) + .3
        lo = 4.32
        if top - lo < .1:
            continue
        q.box(x - .05, x + .05, lo, top, -1.6, -1.5, IRON, .012, skip="td")
        q.lathe(x, -1.55, [(.001, -.24), (.07, .02)], IRON, y=lo, n=4, crease=10)
    q.box(-2.25, 2.25, 4.5, 4.6, -1.62, -1.48, IRON, .012, skip="lr")
    # corbels, parapet, merlons to the bailey
    for a, b in ((-edge + 2.6, -11.6), (-5.0, 5.0), (11.6, edge - 2.6)):
        q.corbels(F, a, b, 6.62, TRIM, step=.94, wide=.38, high=.85, out=.6)
        q.cbox(F, a, b, 6.6, 6.92, -.4, .7, TRIM, .05, skip="b")
        G = F.moved(w=.56)
        q.ashlar(G, a, b, 6.9, 8.3, STONE, course=.7, block=1.15, depth=.06, r=.06, jitter=.015, puff=.34)
        q.cbox(G, a, b, 8.26, 8.44, -.72, .12, TRIM, .045, skip="lr")
        q.merlons(G, a + .1, b - .1, 8.44, STONE, wide=1.05, gap=.82, high=.95, thick=.6, r=.07, w1=.03)
        q.panel(facing("n", SOUTH + .1), a, b, WALK, 8.3, STONE)
    front.crest(F.moved(w=.62), 0., 7.55, .95)
    q.panel(facing("up", WALK), -edge, edge, SOUTH - .6, 0., FLAGS)
    # the ward's side
    q.ashlar(N, -22.14, 22.14, .7, 7.0, STONE, course=.79, block=1.38, depth=.05, r=.06, jitter=.018, holes=[GATE], puff=.34)
    for a, b in ((-22.14, -2.98), (2.98, 22.14)):
        q.cbox(N, a, b, 0., .7, -1., .15, DEEP, .06, skip="bd")
    q.cbox(N, -22.14, 22.14, 6.12, 6.24, -.1, .1, GOLD, .02, skip="blr")
    q.cbox(N, -22.14, 22.14, 6.98, 7.5, -.5, .14, TRIM, .06, skip="blr")
    q.merlons(N, -21.7, 21.7, 7.5, STONE, wide=1.02, gap=.86, high=.8, thick=.5, r=.07, w1=.02)
    for s in (-1, 1):
        for x in (14.2, 18.8):
            loop(q, N.moved(w=.03), s * x, 4.0, .95)
            loop(q, F.moved(w=.05), s * x, 3.6, 1.)
            loop(q, F.moved(w=.05), s * x, -5.4, 1.)


def towers(q):
    """The rooks at the gate and at the front's corners."""
    for (x, z, r, top), n in ((GATE_TOWER, 11), (CORNER, 11)):
        for s in (-1, 1):
            q.drum(s * x, z, r - .06, BED + 1.7, top, STONE, course=.94, block=1.42, depth=.065, r=.07, jitter=.02, puff=.2)
            q.lathe(s * x, z, [(r + .75, -.2), (r + .7, .2), (r - .02, 1.75)], DEEP, y=BED, n=30, crease=30)
            q.lathe(s * x, z, [(r - .03, -.1), (r + .06, -.08), (r + .06, .08), (r - .03, .1)], GOLD, y=6.18, n=30)
            rook(q, s * x, z, r, top, out=.8, n=n, high=1.1)
            for a in (-90, -90 - s * 52, 90) if x < 20 else (-90, -90 + s * 52):
                t = math.radians(a)
                G = Frame((s * x + math.cos(t) * (r - .03), 0, z + math.sin(t) * (r - .03)), (-math.sin(t), 0, math.cos(t)), (0, 1., 0), (math.cos(t), 0, math.sin(t)))
                for v in ((3.4, 8.1) if a != 90 else (8.6,)):
                    loop(q, G, 0., v, .9)
            # a pole for the garrison's pennant
            q.lathe(s * x, z, [(.32, 1.3), (.32, 1.46), (.14, 1.6), (.085, 1.9), (.06, 7.6)], TIMBER, y=top, n=10)
            q.ball(s * x, top + 7.74, z, .17, GOLD, n=12)


def sign_post(q):
    """The name board between two timbers on stone feet, a small gold-ringed rook on each."""
    for x in (-2.9, 2.9):
        q.box(x - .33, x + .33, -3.9, -3.45, -.33, .33, TRIM, .07, skip="d")
        q.box(x - .17, x + .17, -3.5, .86, -.17, .17, TIMBER, .03, skip="d")
        for y in (-3.1, -1.3, .5):
            q.box(x - .19, x + .19, y - .06, y + .06, -.19, .19, IRON, .012)
        q.lathe(x, 0., [(.12, .84), (.26, .84), (.26, .94), (.17, 1.0), (.15, 1.3), (.27, 1.42), (.27, 1.56), (.01, 1.56)], TRIM, n=12, crease=30)
        q.lathe(x, 0., [(.15, 1.22), (.185, 1.24), (.185, 1.3), (.15, 1.32)], GOLD, n=12)
        q.round_merlons(x, 0., .27, 1.55, TRIM, n=5, fill=.56, high=.15, thick=.1)
    q.box(-2.76, 2.76, .5, .74, -.08, .08, TIMBER, .025, skip="lr")
    for s in (-1, 1):
        q.beam((s * 2.76, -.02, 0.), (s * 2.1, .56, 0.), .1, .12, TIMBER, .02, skip="lr")
    for x in (-1.9, 1.9):
        q.box(x - .03, x + .03, -.95, .54, -.03, .03, IRON, .01)
    q.tube([(-2.8, -.42, .03), (2.8, -.42, .03)], .03, IRON, n=6)


def lanterns(q, side):
    S = Side(q, side, FACE)
    for z in (PIERS[2], PIERS[3]):
        a = np.linspace(0, math.pi * .5, 6)
        q.tube(S.F.at(np.full(6, z), 4.66 + .26 * np.sin(a), .1 + .5 * (1 - np.cos(a))), .03, IRON, n=6)
        q.tube([S.F.at(z, 4.92, .6), S.F.at(z, 4.62, .6)], .013, IRON, n=4)
        q.cbox(S.F, z - .12, z + .12, 4.48, 4.8, .06, .15, IRON, .03, skip="b")
        q.lantern(S.F.at(z, 3.86, .6), 1., IRON, CREAM)


# ------------------------------------------------------------------------------------------------------------ all of it
def build(lod):
    q = K.Kit(lod)
    q.own = {STONE, TRIM, DEEP, TIMBER, BOARDS, PLANKS, FLAGS}
    q.grained = {TIMBER, BOARDS, PLANKS}
    front = P.Front(q, STYLE, foot=BED)
    front.build(outer=33.4, niches=((18.5,), (27.0,)))
    for side, name in ((-1, "W"), (1, "E")):
        q.ledges = [0., WALK]
        for part, make in (("Wall", wall), ("Stand", stand), ("Niches", niches), ("Turrets", turrets), ("Lanterns", lanterns), ("Crane", crane)):
            q.part(part + name)
            make(q, side)
        q.ledges = [BED, WALK]
        q.part("High" + name)
        high_wall(q, side)
    q.part("Gate")
    gate(q, front)
    q.part("Towers")
    towers(q)
    q.ledges = [-3.9]
    q.part("SignPost")
    sign_post(q)
    return q


def layout(parts):
    KS = "KnightStables/Models/Z3/"
    cloth = "PawnRushCourts/Materials/"
    pieces = []
    for p in parts:
        if p == "SignPost":
            continue
        piece = P.piece(MODEL, p)
        pieces.append(piece)
    lamps, flags, hung = P.gallery_lamps(), [], []
    for side in (-1, 1):
        face = -90. * side
        what = "Rook" if side < 0 else "Knight"
        # (the knight's head looks along -x as imported, MapLook.KnightYaw: here towards the palace, its profile to the ward)
        pieces.append({"name": "Giant " + what.lower(), "model": "Pieces/PR_Piece_" + what, "at": [round(side * (FACE + STAND[2]), 3), STAND[0], round(MID[2], 3)],
                       "yaw": -90. if side > 0 else face, "scale": [3.4], "cull": .02})
        pieces.append({"name": "King's banner", "model": KS + "Z3_B20_banner_gate/Z3_B20_banner_gate", "at": [round(side * (FACE - .16), 3), 5.3, round(MID[2], 3)], "yaw": -face, "sway": True, "cull": .02})
        for x in (14.6, 20.4):
            pieces.append({"name": "King's banner", "model": KS + "Z3_B20_banner_gate/Z3_B20_banner_gate", "at": [side * x, -1.2, SOUTH - .16], "yaw": 0., "scale": [1.25], "sway": True, "cull": .02})
        hung.append({"at": [side * 6.9, 5.75, .2], "yaw": 0., "width": 1.5, "height": 3.3, "fabric": cloth + "PRC_KingsBanner"})
        for i in (0, 1, 3, 4):
            lamps.append({"at": [round(side * (FACE + .9), 3), round(3.2 + floor_at(MID[i]) * .5, 2), round(MID[i], 3)], "range": 6., "light": .8, "flame": 0.})
        for z in (PIERS[2], PIERS[3]):
            lamps.append({"at": [round(side * (FACE - .6), 3), 4.2, round(z, 3)], "range": 7., "light": .8, "flame": .2})
        for (x, z, r, top), size in ((GATE_TOWER, (3.4, 2.0)), (CORNER, (3.4, 2.0))):
            flags.append({"at": [round(side * x + .08, 3), top + 6.4, z], "yaw": 0., "length": size[0], "height": size[1], "fabric": cloth + "PRC_KingsStandard"})
    floor = {"pattern": "running", "slab": [2.2, 1.32], "joint": .016, "bevel": .02, "sink": .03, "stones": [cloth + "PRC_FortFlags", cloth + "PRC_FortFlagsWarm"],
             "raised": [cloth + "PRC_FortFlags", cloth + "PRC_FortFlagsDeep"], "border": cloth + "PRC_FortFlagsWarm", "borderWidth": .5, "grout": cloth + "PRC_FortFlagsDeep",
             "curb": cloth + "PRC_FortFlagsWarm", "pit": cloth + "PRC_FortFlagsDeep", "uv": 1., "curbUv": 1.,
             "carpet": "PawnRushCourts/Materials/PRC_HallCarpet", "carpetEdge": "PawnRushGardenConcept/Materials/GC_gold", "carpetHalf": 1.3, "carpetEdgeWidth": .16}
    bodies = K.sign_posts(.2, 5.3)
    # the keep's plain front goes (opens): the gate three metres nearer in its place, the ward's foundation, the towers
    edge, low = FACE + OUT, BED - 1.
    # (shade: the sun behind the palace came through the joints between their stones and drew them on the bridge)
    bodies += [{"name": "Citadel gate W", "min": [-edge, low, SOUTH], "max": [-3., 8.3, 0.], "shade": .1}, {"name": "Citadel gate E", "min": [3., low, SOUTH], "max": [edge, 8.3, 0.], "shade": .1},
               {"name": "Citadel gate lintel", "min": [-3., 5.1, SOUTH], "max": [3., 8.3, 0.], "shade": .1}, {"name": "Citadel under the gate", "min": [-3., low, SOUTH], "max": [3., -1.5, 0.]},
               {"name": "Court foundation", "min": [-edge, low, 0.], "max": [edge, -.5, 36.]}]
    for x, z, r, top in (GATE_TOWER, CORNER):
        for s in (-1, 1):
            for a, b in ((.98, .42), (.42, .98), (.75, .75)):
                hi = min(z + r * b, 0.) if x < 20 else z + r * b
                bodies.append({"name": "Citadel tower", "min": [round(s * x - r * a, 2), low, round(z - r * b, 2)], "max": [round(s * x + r * a, 2), top + 2., round(hi, 2)], "shade": .25})
    stone = "PawnRushCourts/Materials/PRC_CastleStone"
    # (the castle stone's picture is peach; the rampart's is a whitish ivory grey, as JY asked: these make the one the other's
    # mean colour, linear .74 .68 .54, the trim a tenth lighter, the plinths six tenths of it. PRC_FortFlags*: court_materials.py)
    materials = [{"slot": "PRC_FortStone", "file": stone, "tint": [.98, 1.12, 1.27]}, {"slot": "PRC_FortTrim", "file": stone, "tint": [1.02, 1.16, 1.31]},
                 {"slot": "PRC_FortDeep", "file": stone, "tint": [.78, .885, 1.01]}, {"slot": "GC_gate_blue", "file": "PawnRushGardenConcept/Materials/GC_gate_blue", "tint": [1.0, .92, .84]},
                 {"slot": "PieceBody", "file": stone, "tile": [2.], "tint": [1.03, 1.18, 1.33]},
                 {"slot": "z3_flag_banner", "file": cloth + "PRC_StableBanner"}, {"slot": "z3_flag_gold", "file": "PawnRushCarriageYard/Materials/RCY_Gold"}]
    for i in range(1, 6):
        materials += [{"slot": "z3_flag_banner_%03d" % i, "file": cloth + "PRC_StableBanner"}, {"slot": "z3_flag_gold_%03d" % i, "file": "PawnRushCarriageYard/Materials/RCY_Gold"}]
    return {"id": COURT, "place": "성채 안마당", "indoor": False, "materials": materials, "pieces": pieces, "bodies": bodies, "lamps": lamps, "banners": hung, "flags": flags,
            "opens": ["RR keep W", "RR keep E", "RR keep door lintel", "RR keep under the door",
                      # the models' last building (castle/inner, castle/flat)
                      "keep", "keep arch", "keep rear", "keep rear arch", "keep way", "keep tower 1", "keep tower 2", "keep back", "keep rear back", "keep walk"],
            "trims": [{"name": "keep bridge walk", "to": 0.}, {"name": "keep bridge", "to": -2.6}],
            "pennant": {"at": [12., 14.05, 23.2], "width": 2.6, "height": 1.7}, "floor": floor, "signPost": {"model": MODEL, "part": "SignPost"}, "shade": P.SHADE, "skies": P.SKIES}


if __name__ == "__main__":
    kits = [build(0), build(1)]
    count = K.save_fbx("%s/%s/%s.fbx" % (K.OUT, COURT, COURT), kits, colours=False)
    print("  ".join("%s %d" % i for i in count.items()))
    K.save_layout(COURT, layout(list(kits[0].parts)))

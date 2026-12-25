# R1178: the court at the end of 2-2 the royal clock tower: "톱니 기계 홀", the hall of the great wheels.
#   python c22_clocktower.py
#
# The tower's bridge ends in the palace, in the hall its clock drives: the same sandstone, varnished oak and brass, and on
# either side, from the floor to the roof, the clockwork itself. Everything in it goes one tooth on with every tick of the
# tower's clock (SectionCourtWorks): the crown wheel under the skylight, the shafts across the hall, the wheels before the
# windows, the hands of the dial over the royal door; the pendulums pass the middle on the tick. The wheels mesh: their
# steps and their phases are worked out here from their teeth (Train).
import math

import numpy as np

import court_kit as K
import palace_front as P
import rough as R
import upper_gate as U
from court_kit import Frame, Hole, facing, norm

COURT = "C22_ClockTower"
MODEL = "PawnRushCourts/%s/%s" % (COURT, COURT)
MORTAR, WOOD, WALNUT, BRASS, GOLD, IRON, IVORY, INK, SLATE = ("CT_" + n for n in ("Mortar", "Wood", "Walnut", "Brass", "Gold", "Iron", "Ivory", "Ink", "Slate"))
STONE = "PRC_TowerStone"                     # the tower's stone without its drawn joints (plain_stone.py): the blocks are modelled
SKY = "PRC_SkyPane"
STYLE = U.Style(wall=STONE, trim=STONE, plinth=STONE, band=STONE, accent=STONE, roof=SLATE, ridge=GOLD, gold=GOLD, wood=WOOD, iron=IRON, glass=SKY, dark="PR_Cor_ShadeBrown",
                ceiling=WOOD, cloth=U.NAVY, candle="BH_Wax", runner=("PRC_HallCarpet", GOLD), field=IVORY, course=.98, block=2.1, depth=.05, r=.045, jitter=.012, puff=.2)
SIDE, BACK, ENTRY = 22.02, 26.2, .64
TOP = 16.7                                   # where the walls meet the planks
POSTS = (.8, 8.0, 16.6, 23.8)                # the oak posts of the two sides
BEAM, TIE = (13.2, 14.2), (15.3, 16.2)       # the beam over the clockwork; the beams across the hall
MID = 12.3                                   # the shafts' line across the hall
SHAFT, CROWN = 12.9, 14.35                   # the shafts' height; the crown wheel's
DIAL = (12.4, 2.2)                           # the dial over the royal door: its middle, its radius
DOOR = Hole(-.2, 4.75, 0., 5.2, rise=4.55)   # round the bridge's own gate
OUT = -.28                                   # the wall's outer face, on the bridge's side
WINDOWS = (15.2, 1.45, 7.5, 10.9)            # the entry wall's: middle, half, sill, spring


# ----------------------------------------------------------------------------------------------------- clockwork
AXES = {"x": ((0, 1, 0), (0, 0, 1), (1, 0, 0)), "y": ((0, 0, 1), (1, 0, 0), (0, 1, 0)), "z": ((1, 0, 0), (0, 1, 0), (0, 0, 1))}


def about(axis, at):
    """The frame of a thing that turns: its angles run from u to v, the way the game's positive turn about the axis goes."""
    u, v, w = AXES[axis]
    return Frame(at, u, v, w)


def turned(q, F, profile, mat, n=20, crease=38.):
    """Turned work about the frame's axis: profile [(radius, along)]."""
    if q.low:
        n = max(6, n * 3 // 5)
    a = np.linspace(0, 2 * math.pi, n + 1)[:-1]
    d = np.cos(a)[:, None] * F.u + np.sin(a)[:, None] * F.v
    run = 0.
    for p, nn in q._profile(profile, crease):
        rows = np.array([F.o + d * r + F.w * h for r, h in p])
        normals = np.array([d * a_ + F.w * b_ for a_, b_ in nn])
        lens = run + np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))])
        run = lens[-1]
        around = np.linspace(0, 1, n + 1) * 2 * math.pi * max(.1, p[:, 0].max())
        uv = np.stack([np.broadcast_to(around, (len(p), n + 1)), np.broadcast_to(lens[:, None], (len(p), n + 1))], -1)
        q.grid(rows, mat, N=normals, closed=True, uv=uv)


def ringed(q, F, r0, r1, w, mat, way=1, n=48):
    """A flat ring in the wheel's plane."""
    n = n if not q.low else n // 2
    a = np.linspace(0, 2 * math.pi, n + 1)
    G = np.stack([F.at(np.cos(a) * r, np.sin(a) * r, np.full(n + 1, w)) for r in (r0, r1)])
    uv = np.stack([np.stack([a * (r0 + r1) / 2, np.full(n + 1, r)], -1) for r in (r0, r1)])
    q.grid(G, mat, out=F.w * way, uv=uv)


def wheel(q, F, teeth, r, wide, phase, mat=BRASS, gold=GOLD, spokes=6, rim=None, hub=None, ring=None, slant=0.):
    """A toothed wheel: r its pitch circle, phase where its first tooth stands (radians)."""
    m = 2 * r / teeth
    foot, tip = r - 1.05 * m, r + .85 * m
    rim = rim or max(.18, min(.55, r * .13))
    inner, hub = foot - rim, hub or max(.16, r * .13)
    p, h = 2 * math.pi / teeth, wide / 2
    c = phase + np.arange(teeth) * p
    edge = np.stack([c - p * .29, c - p * .16 + slant * p, c + p * .16 + slant * p, c + p * .29], -1)       # foot, tip, tip, foot
    rr = np.array([foot, tip, tip, foot])
    line = np.stack([np.cos(edge) * rr, np.sin(edge) * rr], -1)                             # teeth, 4, 2
    at = lambda uv, w: F.at(uv[..., 0], uv[..., 1], np.full(uv.shape[:-1], w))
    nxt = np.roll(line, -1, axis=0)
    # the teeth: their three sides, the gap between two, and both faces
    for a, b in ((line[:, 0], line[:, 1]), (line[:, 1], line[:, 2]), (line[:, 2], line[:, 3]), (line[:, 3], nxt[:, 0])):
        quad = np.stack([at(a, -h), at(b, -h), at(b, h), at(a, h)], axis=1)
        d = b - a
        out = d[:, 1][:, None] * F.u - d[:, 0][:, None] * F.v
        mid = quad.mean(axis=1) - F.o
        flip = np.sign((out * mid).sum(-1))[:, None]
        q.faces(quad, mat, out=out * np.where(flip == 0, 1, flip))
    for way in (-1, 1):
        q.faces(at(line, h * way), mat, out=F.w * way)
        if foot - inner > .01:
            # the rim: from the teeth's feet to its inner edge
            keep = np.stack([line[:, 0], line[:, 3]], axis=1).reshape(-1, 2)
            t = np.arctan2(keep[:, 1], keep[:, 0])
            inn = np.stack([np.cos(t), np.sin(t)], -1) * inner
            q.grid(np.stack([at(np.vstack([inn, inn[:1]]), h * way), at(np.vstack([keep, keep[:1]]), h * way)]), mat, out=F.w * way)
    n = max(24, min(72, teeth * 2)) if not q.low else max(12, teeth)
    a = np.linspace(0, 2 * math.pi, n + 1)
    G = np.stack([F.at(np.cos(a) * inner, np.sin(a) * inner, np.full(n + 1, w)) for w in (-h, h)])
    q.grid(G, mat, N=np.stack([-(np.cos(a)[:, None] * F.u + np.sin(a)[:, None] * F.v)] * 2))
    if gold and r > .9:
        for way in (-1, 1) if not q.low else (-1,) if F.w[0] > 0 and F.o[0] > 0 else (1,):
            turned(q, Frame(F.o, F.u, F.v * way, F.w * way), [(inner + rim * .62, h - .01), (inner + rim * .62, h + .035), (inner + rim * .25, h + .035), (inner + rim * .25, h - .01)], gold, n=n // 2 * 2)
    # the spokes, wide at both ends, a ring through them
    for i in range(spokes):
        t = phase + 2 * math.pi * (i + .5) / spokes
        d = np.array([math.cos(t), math.sin(t)])
        s = np.array([-d[1], d[0]])
        w0, w1 = hub * .62, max(.07, r * .055)
        L = [(hub * .7, w0), (hub * .7 + (inner - hub) * .3, w1), (inner - (inner - hub) * .16, w1), (inner + .02, w1 * 2.1)]
        pts = np.array([[d * a_ - s * b_, d * a_ + s * b_] for a_, b_ in L])                 # 4, 2, 2
        e = h * .62
        for way in (-1, 1):
            q.grid(at(pts, e * way), mat, out=F.w * way)
        for k, way in ((0, -1), (1, 1)):
            G = np.stack([at(pts[:, k], -e), at(pts[:, k], e)])
            q.grid(G, mat, out=way * (s[0] * F.u + s[1] * F.v))
    if ring and not (q.low and r < 2):
        for way in (-1, 1):
            turned(q, Frame(F.o, F.u, F.v * way, F.w * way), [(ring + .1, h * .5), (ring + .1, h * .8), (ring - .1, h * .8), (ring - .1, h * .5)], gold, n=36)
        for rr_, sgn in ((ring - .1, -1), (ring + .1, 1)):
            G = np.stack([F.at(np.cos(a) * rr_, np.sin(a) * rr_, np.full(n + 1, w)) for w in (-h * .6, h * .6)])
            q.grid(G, gold, N=np.stack([sgn * (np.cos(a)[:, None] * F.u + np.sin(a)[:, None] * F.v)] * 2))
    for way in (-1, 1):
        turned(q, Frame(F.o, F.u, F.v * way, F.w * way), [(hub * 1.15, 0.), (hub * 1.15, h * 1.0), (hub * 1.0, h * 1.25), (hub * .62, h * 1.3), (hub * .56, h * 1.9), (hub * .3, h * 2.15), (0., h * 2.2)], gold or mat, n=20)


def lantern(q, F, staves, r, long, phase):
    """A lantern pinion: staves between two discs."""
    for w in (-long / 2, long / 2):
        turned(q, Frame(F.o + F.w * w, F.u, F.v, F.w), [(0., -.09), (r + .24, -.09), (r + .24, .09), (0., .09)], WOOD, n=28)
        turned(q, Frame(F.o + F.w * w, F.u, F.v, F.w), [(r + .2, -.06), (r + .28, -.06), (r + .28, .06), (r + .2, .06)], BRASS, n=28)
    for i in range(staves):
        t = phase + 2 * math.pi * i / staves
        a = F.at(math.cos(t) * r, math.sin(t) * r, -long / 2)
        q.tube([a, a + F.w * long], .11, BRASS, n=8)


class Train:
    """Wheels that mesh: each knows its middle, teeth and pitch circle; what drives it gives its step and its phase."""

    MODULE = .2                 # metres of diameter a tooth

    def __init__(self, side):
        self.side, self.wheels = side, {}

    def first(self, name, y, z, teeth, step, **k):
        self.wheels[name] = dict(y=y, z=z, n=teeth, r=teeth * self.MODULE / 2, step=step, phase=0., **k)

    def mesh(self, name, by, teeth, dy, way, **k):
        """`name` driven by `by`: dy its middle's height over that one's, way the side of z it lies on."""
        a = self.wheels[by]
        r = teeth * self.MODULE / 2
        d = a["r"] + r
        dz = way * math.sqrt(d * d - dy * dy)
        line = math.atan2(dz, dy)                       # from the driver's middle to this one's (angles from y to z)
        pa, pb = 2 * math.pi / a["n"], 2 * math.pi / teeth
        f = ((line - a["phase"]) / pa) % 1.
        self.wheels[name] = dict(y=a["y"] + dy, z=a["z"] + dz, n=teeth, r=r, step=-a["step"] * a["n"] / teeth, phase=line + math.pi - (.5 - f) * pb, **k)

    def x(self, w):
        return self.side * (24.0 + w.get("back", 0.))

    def draw(self, q):
        for name, w in self.wheels.items():
            q.part(name)
            F = about("x", (self.x(w), w["y"], w["z"]))
            wheel(q, F, w["n"], w["r"], w.get("wide", .42), w["phase"], mat=w.get("mat", BRASS), spokes=w.get("spokes", 6), ring=w.get("ring"))
            if w.get("extra"):
                w["extra"](q, F, w)

    def pieces(self):
        return [work(name, (self.x(w), w["y"], w["z"]), (1., 0., 0.), step=w["step"]) for name, w in self.wheels.items()]


def work(name, at, axis, step=0., swing=0., lod=.25):
    at = [round(float(c), 4) for c in at]
    return {"name": name, "model": MODEL, "part": name, "at": at, "pivot": at, "axis": list(axis), "step": round(step, 6), "swing": swing, "lod": lod, "cull": .01}


CROWN_STEP = 5.                              # degrees of the crown wheel (48 pegs) on a tick
PEGS, STAVES, PEG_R = 48, 8, 6.0
STAVE_R = PEG_R * STAVES / PEGS


def shaft(q, F, w):
    """What stands on the top pinion's axle: the shaft across the hall and its lantern under the crown wheel."""
    s = 1 if F.o[0] > 0 else -1
    x0, x1 = PEG_R - .75, 25.9
    turned(q, Frame((0., F.o[1], F.o[2]), F.u, F.v * s, F.w * s), [(0., x0), (.15, x0), (.15, x1), (0., x1)], IRON, n=14)
    L = about("x", (s * PEG_R, F.o[1], F.o[2]))
    lantern(q, L, STAVES, STAVE_R, .8, math.pi / STAVES)
    for x in (8.2, 13.6, 14.4, 19.8, 22.9):
        turned(q, Frame(np.array([s * x, F.o[1], F.o[2]]), F.u, F.v, F.w), [(.15, -.16), (.24, -.12), (.24, .12), (.15, .16)], GOLD, n=16)


def trains():
    east, west = Train(1), Train(-1)
    east.first("WheelE0", SHAFT, MID, 12, -CROWN_STEP * PEGS / STAVES, extra=shaft, spokes=4, wide=.5)
    east.mesh("WheelE1", "WheelE0", 44, -5.6, 1, ring=2.55, spokes=8, wide=.46)
    east.mesh("WheelE2", "WheelE1", 28, -2.3, 1, ring=1.55)
    east.mesh("WheelE3", "WheelE1", 22, 1.6, -1, spokes=5)
    east.mesh("WheelE4", "WheelE2", 14, 3.9, 1, spokes=5)
    east.mesh("WheelE5", "WheelE4", 20, 2.9, -1, spokes=5)
    east.mesh("WheelE6", "WheelE3", 16, -3.5, -1, spokes=5)
    east.mesh("WheelE7", "WheelE6", 10, -2.5, 1, spokes=4)
    west.first("WheelW0", SHAFT, MID, 12, CROWN_STEP * PEGS / STAVES, extra=shaft, spokes=4, wide=.5)
    west.mesh("WheelW1", "WheelW0", 20, -1.0, -1, spokes=5)
    west.mesh("WheelW2", "WheelW0", 20, -1.0, 1, spokes=5)
    west.mesh("WheelW3", "WheelW1", 30, -3.4, -1, ring=1.75, spokes=8)
    west.mesh("WheelW4", "WheelW2", 24, -2.9, 1, spokes=6)
    west.mesh("WheelW5", "WheelW3", 14, -4.2, -1, spokes=5)
    west.mesh("WheelW6", "WheelW4", 26, -4.4, 1, ring=1.5)
    return east, west


def crown_wheel(q):
    """Oak felloes shod with brass, pegs under them, eight oak arms to a brass hub that hangs from the roof's beam."""
    F = about("y", (0., CROWN, MID))
    r0, r1, h = PEG_R - .42, PEG_R + .5, .26
    n = 64
    turned(q, F, [(r0, -h), (r1, -h)], WOOD, n=n)
    turned(q, F, [(r1, h), (r0, h)], WOOD, n=n)
    turned(q, F, [(r0, h), (r0, -h)], WOOD, n=n)
    turned(q, F, [(r1 - .02, -h - .03), (r1 + .06, -h - .03), (r1 + .06, h + .03), (r1 - .02, h + .03)], BRASS, n=n)
    turned(q, F, [(r0 + .02, h), (r0 - .05, h), (r0 - .05, -h - .03), (r0 + .06, -h - .03)], BRASS, n=n)
    for i in range(PEGS):
        t = 2 * math.pi * i / PEGS
        a = F.at(math.cos(t) * PEG_R, math.sin(t) * PEG_R, -h + .02)
        q.tube([a, a - F.w * .56], .12, BRASS, n=8)
    for i in range(16 if not q.low else 0):
        t = 2 * math.pi * (i + .5) / 16
        G = Frame(F.at(math.cos(t) * (r1 + .05), math.sin(t) * (r1 + .05), 0.), F.v * math.cos(t) - F.u * math.sin(t), F.w, F.u * math.cos(t) + F.v * math.sin(t))
        q.stud(G, 0., 0., 0., .09, GOLD)
    for i in range(8):
        t = 2 * math.pi * (i + .5) / 8
        d, s = math.cos(t) * F.u + math.sin(t) * F.v, -math.sin(t) * F.u + math.cos(t) * F.v
        A = Frame(F.o, d, F.w, np.cross(d, F.w))
        q.cbox(A, .5, r0 + .05, -.2, .2, -.17, .17, WOOD, .04, skip="lr")
        for a in (2.4, 4.6):
            q.cbox(A, a - .1, a + .1, -.23, .23, -.2, .2, BRASS, .02, skip="lr")
    turned(q, F, [(2.95, .1), (3.25, .1), (3.25, .3), (2.95, .3), (2.95, .1)], WOOD, n=40)
    turned(q, F, [(0., -.95), (.12, -.9), (.2, -.72), (.12, -.55), (.34, -.45), (.72, -.32), (.8, -.2), (.8, .24), (.6, .34), (.34, .42), (.3, .95)], GOLD, n=26)


def pendulum(q, F, rod, r, top=True):
    """Hung at the frame's origin, swinging in its u-v plane (v up): a rod, a brass lens."""
    q.cbox(F, -.075, .075, -rod, .15, -.05, .05, WOOD, .02)
    for v in (-rod * .3, -rod * .62):
        q.cbox(F, -.1, .1, v - .06, v + .06, -.075, .075, GOLD, .015)
    L = Frame(F.at(0., -rod, 0.), F.u, F.v, F.w)
    turned(q, L, [(0., -.26), (r * .5, -.22), (r * .86, -.1), (r, 0.), (r * .86, .1), (r * .5, .22), (0., .26)], BRASS, n=40, crease=30)
    for way in (-1, 1):
        turned(q, Frame(L.o, L.u, L.v * way, L.w * way), [(r * .74, .13), (r * .74, .2), (r * .64, .225), (r * .64, .16)], GOLD, n=36)
        turned(q, Frame(L.o, L.u, L.v * way, L.w * way), [(r * .2, .2), (r * .18, .32), (0., .36)], GOLD, n=16)
    q.tube([L.at(0, -r - .3, 0), L.at(0, -r + .05, 0)], .05, GOLD, n=6)
    turned(q, Frame(F.o, F.u, F.v, F.w), [(0., -.16), (.2, -.16), (.2, .16), (0., .16)], GOLD, n=16)


PENDULUM = (-23.45, 11.35, MID)


def great_pendulum(q):
    F = Frame(PENDULUM, (0, 0, -1), (0, 1, 0), (1, 0, 0))
    pendulum(q, F, 6.9, 1.35)
    # its anchor, astride the top pinion
    G = F.moved(w=-.55)
    q.tube([F.at(0, 0, .1), F.at(0, 0, -.8)], .1, IRON, n=8)
    for a in (-1, 1):
        t = np.linspace(0, 1, 7)
        arm = G.at(a * (1.62 * np.sin(t * math.pi / 2)), 1.75 * (1 - np.cos(t * math.pi / 2)), np.zeros(7))
        q.tube(arm, np.linspace(.13, .09, 7), BRASS, n=7)
        q.cbox(G, *sorted((a * 1.7, a * 1.38)), 1.66, 1.9, -.2, .2, GOLD, .03)


def little_pendulum(q, side):
    pendulum(q, facing("s", 25.02).moved(u=side * 19.35, v=6.75), 4.15, .56)


def dial_hand(q, long, wide, w):
    """A hand of the dial, pointing up from the middle."""
    F = facing("s", U.FACE).moved(v=DIAL[0], w=w)
    poly = [(-wide, -long * .18), (wide, -long * .18), (wide * .55, long * .62), (-wide * .55, long * .62)]
    q._stone(F, np.array(poly), .05, 0., INK, .012)
    s = long * .19
    q._stone(F, np.array([(-s * .7, long * .7), (0., long * .56), (s * .7, long * .7), (0., long)]), .055, 0., INK, .012)
    turned(q, F, [(wide * 2.2, 0.), (wide * 2.2, .08), (wide * 1.2, .13), (0., .14)], GOLD, n=16)


# ----------------------------------------------------------------------------------------------------- the hall
class Works(U.Upper):
    def over(self, F, v):
        """Over the royal door the clock is the sun: a gold rim in blades, an ivory face, the king's crown on its head."""
        q = self.q
        c, r = DIAL
        G = F.moved(v=c)
        self.rays(F, 0., c, r + .3, r + .95, .05, GOLD, n=40, arc=(0., 360.))
        turned(q, G, [(r + .42, -.05), (r + .42, .16), (r + .3, .26), (r + .1, .26), (r + .02, .14), (r - .06, .1)], GOLD, n=64)
        turned(q, G, [(r, .09), (0., .09)], IVORY, n=64)
        for a, b in ((r * .62, .02), (r * .95, .025)):
            turned(q, G, [(a + b, .095), (a + b, .11), (a, .11), (a, .095)], GOLD, n=48)
        for i in range(60 if not q.low else 12):
            t = 2 * math.pi * i / (60 if not q.low else 12)
            hour = q.low or i % 5 == 0
            d = np.array([math.sin(t), math.cos(t)])
            s = np.array([d[1], -d[0]])
            w0, r0, r1 = (.075, r * .66, r * .9) if hour else (.018, r * .84, r * .9)
            if hour:
                for k in ((-1, 1) if i % 15 == 0 and not q.low else (0,)):
                    e = s * k * .12
                    q._stone(G, np.array([d * r0 - s * w0 * .8 + e, d * r1 - s * w0 + e, d * r1 + s * w0 + e, d * r0 + s * w0 * .8 + e]), .13, .08, INK, .012)
            else:
                quad = [d * r0 - s * w0, d * r1 - s * w0, d * r1 + s * w0, d * r0 + s * w0]
                q.faces([[G.at(p[0], p[1], .1) for p in quad]], INK, out=G.w)
        self.crown(F, 0., v - .3, .95, w=.2)


def ends(up, side, lo, hi):
    """Beside the teams' doors a clock case in the wall: a niche lined with walnut, a pendulum behind a brass rail."""
    q, F = up.q, up.F
    u = side * 19.35
    h = Hole(u, 1.5, 1.35, 5.9)
    up.wall(F, lo, hi, 0., U.CORNICE, [h])
    up.wall(F, lo, hi, U.CORNICE, up.top)
    q.arch(F, h, .46, STONE, n=11, front=.12, reveal=1.15, r=.045, course=.8, key=.12, key_mat=GOLD, soffit=WALNUT)
    U.lights(q, F, h, -1.13, WALNUT)
    q.cbox(F, u - 2.0, u + 2.0, 1.05, 1.37, -1.15, .1, STONE, .045, skip="b")
    c = (h.curve(17 if not q.low else 9) - (h.u, h.spring)) * .955 + (h.u, h.spring)
    q.tube(F.at(*np.vstack([[(u - 1.43, 1.37)], c, [(u + 1.43, 1.37)]]).T, np.full(len(c) + 2, -.1)), .05, GOLD, n=6)
    q.tube([F.at(u - 1.45, 2.05, -.1), F.at(u + 1.45, 2.05, -.1)], .035, GOLD, n=6)
    q.tube([F.at(u - .5, 6.75, -.5), F.at(u + .5, 6.75, -.5)], .09, IRON, n=8)
    if not q.low:
        for i in range(9):
            x = u + (i - 4) * .3
            q.tube([F.at(x, 1.37, -.1), F.at(x, 2.05, -.1)], .022, GOLD, n=5)


def brace(q, a, b, c, thick, deep, mat, n=9):
    """A curved timber from a to b, bowed towards c; `thick` in its plane, `deep` across it."""
    a, b, c = (np.asarray(p, float) for p in (a, b, c))
    n = n if not q.low else 5
    t = np.linspace(0, 1, n)[:, None]
    mid = (1 - t) ** 2 * a + 2 * t * (1 - t) * c + t ** 2 * b
    tan = norm(np.gradient(mid, axis=0))
    side = norm(np.cross(b - a, c - a))
    nrm = np.cross(tan, side)
    grow = 1 + .35 * (np.abs(2 * t - 1)) ** 2
    A, B = mid - nrm * thick / 2 * grow, mid + nrm * thick / 2 * grow
    run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(mid, axis=0), axis=1))])
    strip = lambda p, r, out, w: q.grid(np.stack([p, r]), mat, N=np.stack([out, out]), uv=np.stack([np.stack([np.zeros(n), run], -1), np.stack([np.full(n, w), run], -1)]))
    d = side * deep / 2
    strip(A - d, B - d, np.broadcast_to(-side, A.shape), thick)
    strip(A + d, B + d, np.broadcast_to(side, A.shape), thick)
    strip(A - d, A + d, -nrm, deep)
    strip(B - d, B + d, nrm, deep)
    for k, way in ((0, -1), (n - 1, 1)):                    # its ends, which do not always go right into what they hold
        q.faces([[A[k] - d, A[k] + d, B[k] + d, B[k] - d]], mat, out=tan[k] * way)


def machine_wall(q, side):
    """One side of the hall: oak posts and a beam before the clockwork, the stone wall with its windows behind."""
    X = lambda a, b: sorted((side * a, side * b))
    F = facing("w" if side > 0 else "e", side * SIDE)
    for z in POSTS:
        q.box(*X(21.94, 23.1), 0., .75, z - .62, z + .62, STONE, .07, skip="d", puff=.3)
        q.box(*X(21.96, 23.05), .73, .95, z - .55, z + .55, STONE, .06, skip="d")
        q.box(*X(SIDE + .02, SIDE + .9), .9, BEAM[0] + .05, z - .42, z + .42, WOOD, .05, skip="dt")
        for y0, y1, g in ((.93, 1.45, .035), (1.5, 1.6, .06), (9.75, 9.9, .05), (BEAM[0] - .5, BEAM[0] - .3, .05)):
            q.box(*X(SIDE + .02 - g, SIDE + .9 + g), y0, y1, z - .42 - g, z + .42 + g, GOLD, .02, skip="")
    q.box(*X(SIDE, SIDE + .92), BEAM[0], BEAM[1], ENTRY - .1, U.FACE + .1, WOOD, .06)
    for y in (BEAM[0] + .12, BEAM[1] - .2):
        q.box(*X(SIDE - .03, SIDE + .1), y, y + .08, ENTRY, U.FACE, GOLD, .02)
    for z in np.arange(1.6, 24., 1.52) if not q.low else ():
        q.stud(F, z, (BEAM[0] + BEAM[1]) / 2, -.01, .13, GOLD)
    # the braces of the posts, along the beam and out into the hall
    for i, z in enumerate(POSTS):
        for way in (-1, 1):
            if 0 <= i + way <= 3:
                brace(q, (side * (SIDE + .46), 10.0, z + way * .35), (side * (SIDE + .46), BEAM[0] + .05, z + way * 2.5), (side * (SIDE + .46), BEAM[0] - .5, z + way * .55), .34, .46, WOOD)
        if 0 < i < 3:
            brace(q, (side * (SIDE + .1), 11.2, z), (side * 17.2, TIE[0] + .05, z), (side * (SIDE - .7), TIE[0] - .55, z), .42, .5, WOOD)
    # over the beam: a frieze of oak panels up to the roof
    q.panel(F.moved(w=-.3), ENTRY - .1, U.FACE + .1, BEAM[1] - .05, TOP + .05, WALNUT, cut=3.)
    for i in range(14):
        a = ENTRY + (U.FACE - ENTRY) * i / 14 + .12
        b = ENTRY + (U.FACE - ENTRY) * (i + 1) / 14 - .12
        for u0, u1, v0, v1 in ((a, b, BEAM[1] + .2, BEAM[1] + .32), (a, b, TOP - .3, TOP - .18), (a, a + .12, BEAM[1] + .2, TOP - .18), (b - .12, b, BEAM[1] + .2, TOP - .18)):
            q.cbox(F, u0, u1, v0, v1, -.35, -.22, WOOD, .02, skip="b")
    # behind: the wall, its windows, planks above and below
    B = facing("w" if side > 0 else "e", side * BACK)
    holes = [Hole(z, 1.45, 2.7, 8.3) for z in (4.35, 20.25)]
    # a tall window behind the pendulum; a round one behind the great wheel (its ring covers the corners under it)
    middle = Hole(MID, 3.3, 3.99, 7.3, rise=3.3) if side > 0 else Hole(MID, 2.4, 1.9, 7.6)
    q.ashlar(B, -.2, 25., 0., 14.75, STONE, course=.98, block=2.1, depth=.05, r=.045, holes=holes + [middle], puff=.2)
    for h in holes + ([] if side > 0 else [middle]):
        q.arch(B, h, .5, STONE, n=11, front=.12, reveal=.6, r=.05, course=.8, key=.1)
        q.cbox(B, h.u - h.half - .6, h.u + h.half + .6, h.v0 - .36, h.v0 + .02, -.6, .2, STONE, .05, skip="b", puff=.3)
        casement(q, B, h, -.35)
    if side > 0:
        round_window(q, B, MID, 7.3, 3.3)
    q.panel(facing("up", -.0), *X(SIDE + .3, BACK + .1), -.1, 24.9, WOOD, cut=3.)
    q.panel(facing("down", 14.72), *X(SIDE + .3, BACK + .1), -.1, 24.9, WOOD, cut=3.)
    for way, z in (("n", .3), ("s", 24.75)):
        q.panel(facing(way, z), *X(SIDE - .3, BACK + .1), -.1, 14.8, STONE, cut=3.)
    # the rail before it
    for a, b in zip(POSTS, POSTS[1:]):
        balusters(q, side * (SIDE + .3), a + .45, b - .45)


def casement(q, F, h, w, glass=SKY):
    """An oak frame with a cross of bars and leaded lights."""
    U.lights(q, F, h, w, glass)
    c = h.curve(17 if not q.low else 9)
    rim = np.vstack([[(h.u - h.half, h.v0)], c, [(h.u + h.half, h.v0)]])
    inn = (rim - (h.u, h.spring)) * ((h.half - .2) / h.half) + (h.u, h.spring)
    inn[0], inn[-1] = (h.u - h.half + .2, h.v0 + .2), (h.u + h.half - .2, h.v0 + .2)
    outer, inner = F.at(rim[:, 0], rim[:, 1], w + .12), F.at(inn[:, 0], inn[:, 1], w + .12)
    q.grid(np.stack([outer, inner]), WOOD, out=F.w)
    q.grid(np.stack([inner, F.at(inn[:, 0], inn[:, 1], w)]), WOOD, out=None, N=np.stack([norm(np.stack([h.u - inn[:, 0], h.spring - inn[:, 1]], -1) @ np.stack([F.u, F.v]))] * 2))
    q.cbox(F, h.u - h.half, h.u + h.half, h.v0, h.v0 + .2, w - .02, w + .12, WOOD, .02, skip="blr")
    q.cbox(F, h.u - .09, h.u + .09, h.v0, h.crown - .05, w - .02, w + .1, WOOD, .02, skip="btd")
    q.cbox(F, h.u - h.half, h.u + h.half, h.spring - .09, h.spring + .09, w - .02, w + .11, WOOD, .02, skip="blr")
    if not q.low:
        n = max(2, int((h.spring - h.v0) / .8))
        for i in range(1, n):
            v = h.v0 + (h.spring - h.v0) * i / n
            q.cbox(F, h.u - h.half, h.u + h.half, v - .025, v + .025, w - .02, w + .05, WOOD, .01, skip="blr")
        for a in (-1, 1):
            q.cbox(F, h.u + a * h.half * .5 - .025, h.u + a * h.half * .5 + .025, h.v0, h.spring, w - .02, w + .05, WOOD, .01, skip="btd")


def round_window(q, F, u, v, r):
    """A wheel of light behind the great wheel."""
    G = Frame(F.at(u, v, 0.), F.u, F.v, F.w)
    n = 30 if not q.low else 15
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n + .006, 2 * math.pi * (i + 1) / n - .006
        R1 = r + (.62 if i % 2 else .52)
        q._stone(G, np.array([(math.cos(a) * k, math.sin(a) * k) for a, k in ((a0, r), (a0, R1), (a1, R1), (a1, r))]), .13, -.2, STONE, .045)
    # the wall's hole is square below its middle: stone in its two corners, behind the ring
    a = np.linspace(math.pi, 2 * math.pi, 33)
    c, s = np.cos(a), np.sin(a)
    k = (r + .06) / np.maximum(np.abs(c), np.abs(s))
    rows = [F.at(u + c * r, v + s * r, np.zeros(33)), F.at(u + c * k, v + s * k, np.zeros(33))]
    q.grid(np.stack(rows), STONE, out=F.w)
    turned(q, G, [(r, .12), (r, -.6)], STONE, n=48)
    ringed(q, G, 0., r, -.45, SKY)
    for i in range(12):
        t = 2 * math.pi * (i + .5) / 12
        d = math.cos(t) * F.u + math.sin(t) * F.v
        A = Frame(G.o, d, np.cross(F.w, d), F.w)
        q.cbox(A, .5, r, -.06, .06, -.47, -.34, WOOD, .02, skip="blr")
    for a in (.55, 1.9, r - .14):
        turned(q, G, [(a + .09, -.46), (a + .09, -.32), (a - .09, -.32), (a - .09, -.46)], WOOD, n=40)


def balusters(q, x, z0, z1):
    """The tower's rail: turned oak under a flat hand rail, brass knobs."""
    q.box(x - .14, x + .14, .0, .14, z0, z1, WOOD, .03, skip="d")
    q.box(x - .13, x + .13, .98, 1.12, z0, z1, WOOD, .04, skip="")
    n = int((z1 - z0) / .42)
    for i in range(n):
        z = z0 + (z1 - z0) * (i + .5) / n
        q.lathe(x, z, [(.06, 0), (.06, .08), (.035, .12), (.065, .3), (.05, .42), (.03, .56), (.06, .66), (.06, .85)], WOOD, y=.14, n=8 if not q.low else 5, crease=60)
    for z in (z0 + .1, (z0 + z1) / 2, z1 - .1):
        q.box(x - .16, x + .16, 0., 1.2, z - .16, z + .16, WOOD, .03, skip="d")
        q.lathe(x, z, [(.12, 0), (.07, .05), (.06, .1), (.16, .22), (.13, .36), (.04, .44), (.03, .52), (0., .54)], GOLD, y=1.2, n=12)


def roof(q):
    """Beams across the hall, joists, planks, a round skylight over the crown wheel; the beams the shafts hang from."""
    r = 4.0
    for z in (1.15, POSTS[1], POSTS[2], 23.95):
        q.box(-SIDE - .6, SIDE + .6, TIE[0], TIE[1], z - .4, z + .4, WOOD, .06, skip="lr")
        for x in np.arange(-19.5, 20., 6.5):
            q.box(x - .12, x + .12, TIE[0] - .04, TIE[1] + .02, z - .44, z + .44, GOLD, .02, skip="t")
    for x in (-17.0, -11.0, 11.0, 17.0):
        q.box(x - .28, x + .28, TIE[0] + .1, TIE[1] - .05, POSTS[1] + .3, POSTS[2] - .3, WOOD, .05, skip="fb")
        # the hangers
        q.box(x - .2, x + .2, SHAFT + .28, TIE[0] + .2, MID - .2, MID + .2, WOOD, .03, skip="td")
        q.box(x - .21, x + .21, SHAFT - .34, SHAFT + .42, MID - .36, MID + .36, BRASS, .06)
        turned(q, Frame((x, SHAFT, MID), (0, 1, 0), (0, 0, 1), (1, 0, 0)), [(.3, -.27), (.3, .27)], GOLD, n=16)
    q.box(-.42, .42, TIE[0] + .02, TIE[1] - .02, POSTS[1] + .3, POSTS[2] - .3, WOOD, .06, skip="fb")
    q.box(-.55, .55, CROWN + .82, TIE[0] + .3, MID - .55, MID + .55, BRASS, .08, skip="t")
    # the joists, cut round the skylight
    n = 26
    for i in range(n):
        x = -22.0 + 44.0 * (i + .5) / n
        if abs(x) < r + .4:
            e = math.sqrt(max(0., (r + .42) ** 2 - x * x))
            for z0, z1 in ((ENTRY - .1, MID - e), (MID + e, U.FACE + .1)):
                q.box(x - .13, x + .13, TIE[1] + .02, TOP + .02, z0, z1, WOOD, .02, skip="t")
        else:
            q.box(x - .13, x + .13, TIE[1] + .02, TOP + .02, ENTRY - .1, U.FACE + .1, WOOD, .02, skip="t")
    D = facing("down", TOP)
    for x0, x1, z0, z1 in ((-22.6, -6., ENTRY - .1, 24.6), (6., 22.6, ENTRY - .1, 24.6), (-6., 6., ENTRY - .1, MID - 6.), (-6., 6., MID + 6., 24.6)):
        q.panel(D, x0, x1, z0, z1, WALNUT, cut=4.)
    a = np.linspace(0, 2 * math.pi, 49 if not q.low else 25)
    c, s = np.cos(a), np.sin(a)
    k = 6. / np.maximum(np.abs(c), np.abs(s))
    rows = [np.stack([c * q_, np.full(len(a), TOP), MID + s * q_], -1) for q_ in (np.full(len(a), r + .3), k)]
    q.grid(np.array(rows), WALNUT, out=(0, -1, 0), uv=np.array([[(p[0], p[2]) for p in row] for row in rows]))
    F = about("y", (0., 0., MID))
    turned(q, F, [(r, TOP + 1.3), (r, TOP - .35), (r + .1, TOP - .45), (r + .34, TOP - .45), (r + .42, TOP - .3), (r + .42, TOP + .05)], WOOD, n=48)
    turned(q, F, [(r + .02, TOP - .38), (r + .1, TOP - .5), (r + .2, TOP - .5), (r + .26, TOP - .43)], GOLD, n=48)
    ringed(q, about("y", (0., TOP + 1.2, MID)), 0., r, 0., SKY, way=-1)
    for i in range(12):
        t = 2 * math.pi * i / 12
        d = np.array([math.cos(t), 0., math.sin(t)])
        A = Frame((0., TOP + 1.1, MID), d, np.cross((0, -1, 0), d), (0, -1, 0))
        q.cbox(A, .3, r, -.07, .07, -.1, .12, BRASS, .02, skip="blr")
    for b in (.5, 2.2):
        turned(q, about("y", (0., TOP + 1.1, MID)), [(b - .12, .1), (b - .12, -.14), (b + .12, -.14), (b + .12, .1)], BRASS, n=36)


def entry_wall(q, up):
    """Round the bridge's gate: inside, an arch of stone in an oak frame, windows over the games' boards, the noon bells."""
    F = facing("n", ENTRY)
    x, half, sill, spring = WINDOWS
    wins = [Hole(a * x, half, sill, spring) for a in (-1, 1)]
    up.wall(F, -SIDE - .4, SIDE + .4, 0., TOP, [DOOR] + wins)
    q.arch(F, DOOR, .72, STONE, n=17, front=.16, reveal=.5, r=.05, course=.95, key=.2, key_mat=GOLD)
    # the back of the bridge's gate, which was made to be seen from the bridge: a hand and a half narrower than this arch,
    # and between the two one saw the sky
    gate, wide = Hole(DOOR.u, 4.28, 0., DOOR.spring, rise=3.93), DOOR.grown(.06)
    n = 33 if not q.low else 17
    ring = [np.vstack([[(h.u - h.half, 0.)], h.curve(n), [(h.u + h.half, 0.)]]) for h in (gate, wide)]
    q.grid(np.stack([facing("n", .425).at(c[:, 0], c[:, 1], 0.) for c in ring]), STONE, out=(0, 0, 1))
    for h in wins:
        q.arch(F, h, .44, STONE, n=11, front=.12, reveal=.45, r=.045, course=.75, key=.1)
        q.cbox(F, h.u - h.half - .55, h.u + h.half + .55, h.v0 - .34, h.v0 + .02, -.45, .2, STONE, .05, skip="b", puff=.3)
        casement(q, F, h, -.3)
    for a in (-1, 1):
        for u in (6.9, 21.55):
            q.cbox(F, a * u - .34, a * u + .34, .0, .8, -.1, .1, STONE, .05, skip="bd", puff=.3)
            q.cbox(F, a * u - .3, a * u + .3, .78, TIE[0], -.1, .32 if u > 7 else .24, WOOD, .04, skip="btd")
            for v in (.82, 9.8):
                q.cbox(F, a * u - .34, a * u + .34, v, v + .34, -.1, .37 if u > 7 else .28, GOLD, .02, skip="b")
    q.cbox(F, -SIDE, SIDE, 11.6, 12.3, -.1, .3, WOOD, .05, skip="blr")
    q.cbox(F, -SIDE, SIDE, 11.7, 11.78, .2, .33, GOLD, .015, skip="blr")
    for a in (-1, 1):
        brace(q, F.at(a * 7.2, 9.0, .1), F.at(a * 10.2, 11.65, .1), F.at(a * 7.5, 11.2, .1), .34, .3, WOOD)
        brace(q, F.at(a * 21.2, 9.0, .1), F.at(a * 18.6, 11.65, .1), F.at(a * 21.0, 11.2, .1), .34, .3, WOOD)
    # the oak bar the noon bells hang from
    q.box(-5.4, 5.4, 14.2, 14.6, ENTRY + .85, ENTRY + 1.25, WOOD, .05)
    for a in (-1, 1):
        q.box(a * 5.0 - .18, a * 5.0 + .18, 13.9, 14.25, ENTRY - .05, ENTRY + 1.35, WOOD, .04, skip="b")
        brace(q, (a * 5.0, 12.4, ENTRY + .1), (a * 5.0, 13.95, ENTRY + 1.1), (a * 5.0, 13.75, ENTRY + .3), .26, .26, WOOD)


def facade(q):
    """What the bridge looks at: the palace's wall of the tower's own stone, its feet far below, slates over its crest."""
    F = facing("s", OUT)
    x, half, sill, spring = WINDOWS
    wins = [Hole(a * x, half, sill, spring) for a in (-1, 1)]
    blind = [Hole(a * x, 1.9, .6, 3.6) for a in (-1, 1)]
    edge, low, crest = 24.6, -17., 16.6
    for a in (-1, 1):
        lo, hi = sorted((a * edge, 6.2 if a > 0 else -6.6))
        q.ashlar(F, lo, hi, -.9, crest, STONE, course=1.05, block=2.4, depth=.06, r=.05, jitter=.015, holes=[h for h in wins + blind if h.u * a > 0], puff=.25)
        q.ashlar(F.moved(w=.16), lo, hi, low, -.9, STONE, course=1.5, block=3.4, depth=.07, r=.06, jitter=.02, puff=.3) if not q.low else q.panel(F.moved(w=.2), lo, hi, low, -.9, STONE, cut=6.)
    q.ashlar(F, -6.6, 6.2, 10.2, crest, STONE, course=1.05, block=2.4, depth=.06, r=.05, puff=.25)
    q.cbox(F, -edge, -6.6, -1.05, -.6, -.1, .42, STONE, .08, skip="b", puff=.3)
    q.cbox(F, 6.2, edge, -1.05, -.6, -.1, .42, STONE, .08, skip="b", puff=.3)
    for h in wins:
        q.arch(F, h, .5, STONE, n=11, front=.2, reveal=.45, r=.05, course=.8, key=.12)
        q.cbox(F, h.u - h.half - .7, h.u + h.half + .7, h.v0 - .42, h.v0 + .02, -.4, .34, STONE, .06, skip="b", puff=.3)
        casement(q, F, h, -.4, glass="PRC_WindowSilver")
    for h in blind:
        q.arch(F, h, .55, STONE, n=11, front=.2, reveal=.3, r=.05, course=.8, key=.12)
        U.lights(q, F, h, -.28, STONE)
    # corner towers, a crest on corbels, merlons
    for a in (-1, 1):
        for y0, y1, g in ((low, -.9, .3), (-.9, 19.2, 0.)):
            u0, u1 = sorted((a * (edge - .4 - g), a * (edge + 3.4 + g)))
            C = F.moved(w=.9 + g)
            q.ashlar(C, u0, u1, y0, y1, STONE, course=1.05, block=1.9, depth=.08, r=.06, jitter=.02, puff=.3) if not (q.low and y0 < -2) else q.panel(C, u0, u1, y0, y1, STONE, cut=6.)
            for way, at in (("e", u1), ("w", u0)):
                G = facing(way, at)
                q.panel(G, *sorted((OUT - .9 - g, OUT + 4.)), y0, y1, STONE, cut=5.)
        u = a * (edge + 1.5)
        q.box(u - 2.25, u + 2.25, 19.1, 19.6, OUT - 1.25, OUT + 3.4, STONE, .08)
        q.hip(u - 2.1, u + 2.1, OUT - 1.1, OUT + 3.2, 19.6, 5.2, SLATE, inset=2.1, over=.3, rows=9)
        q.finial(u, 24.7, OUT + 1.05, 1.2, GOLD)
    q.cbox(F, -edge, edge, crest, crest + .42, -.4, .5, STONE, .07, skip="blr", puff=.3)
    q.corbels(F, -edge + .2, edge - .2, crest - .62, STONE, step=1.05, wide=.42, high=.62, out=.48)
    q.merlons(F.moved(w=.4), -edge, edge, crest + .42, STONE, wide=1.3, gap=.85, high=1.35, thick=.7)
    q.slope((-edge, crest + .4, .9), (edge, crest + .4, .9), (edge - 7., 26., 12.4), (-edge + 7., 26., 12.4), SLATE, rows=18, lip=.07)
    for a in (-1, 1):
        e = (a * edge, crest + .4, .9), (a * edge, crest + .4, 24.)
        q.slope(e[0], e[1], (a * (edge - 7.), 26., 12.4), (a * (edge - 7.), 26., 12.4), SLATE, rows=18, lip=.07)
        q.tube([(a * edge, crest + .45, .9), (a * (edge - 7.), 26.08, 12.4)], .13, GOLD, n=6)
        q.finial(a * (edge - 7.), 26., 12.4, 1.4, GOLD)
    q.slope((edge, crest + .4, 24.), (-edge, crest + .4, 24.), (-edge + 7., 26., 12.4), (edge - 7., 26., 12.4), SLATE, rows=6, lip=.07)
    q.tube([(-edge + 7., 26.08, 12.4), (edge - 7., 26.08, 12.4)], .14, GOLD, n=6)


def weights(q, side):
    """The weights that drive it, on their chains."""
    x = side * 23.35
    for z, y in (((1.95, 5.2), (22.6, 9.2)) if side > 0 else ((1.95, 7.6), (15.75, 2.4))):
        q.lathe(x, z, [(0., -.2), (.06, -.18), (.12, -.06), (.3, 0.), (.42, .06), (.42, .2), (.38, .24), (.38, 1.7), (.42, 1.74), (.42, 1.88), (.3, 1.96), (.1, 2.06), (.06, 2.3), (0., 2.32)], BRASS, y=y, n=18)
        q.tube([(x, y + 2.25, z), (x, BEAM[0] + .1, z)], .035, IRON, n=5)


def sign_post(q):
    """The game's board between two oak posts in brass shoes."""
    for x in (-2.9, 2.9):
        q.box(x - .34, x + .34, -3.9, -3.55, -.34, .34, STONE, .06, skip="d")
        q.box(x - .16, x + .16, -3.57, 1.0, -.16, .16, WOOD, .03, skip="d")
        for y, h in ((-3.55, .3), (.6, .1), (.98, .12)):
            q.box(x - .2, x + .2, y, y + h, -.2, .2, GOLD, .02)
        q.lathe(x, 0., [(.14, 0), (.07, .05), (.06, .1), (.17, .24), (.13, .4), (.04, .48), (0., .56)], GOLD, y=1.1, n=12)
    q.box(-2.9, 2.9, .26, .46, -.09, .09, WOOD, .025, skip="lr")
    for x in (-1.9, 1.9):
        q.box(x - .03, x + .03, -.95, .3, -.03, .03, GOLD, .008)


SCONCES = [(a * (SIDE - .02), 4.3, z, "w" if a > 0 else "e") for a in (-1, 1) for z in POSTS[1:3]] + [(a * 6.9, 4.3, ENTRY + .24, "n") for a in (-1, 1)]


def sconces(q):
    for x, y, z, way in SCONCES:
        F = facing(way, x if way in "ew" else z)
        U.sconce(q, F, z if way in "ew" else x, y, 0., GOLD, "BH_Wax", k=1.35)


def build(lod):
    q = K.Kit(lod)
    q.own = {STONE}
    up = Works(q, STYLE, top=TOP + .1)
    up.build(ends)
    for side, name in ((-1, "W"), (1, "E")):
        q.part("Machine" + name)
        machine_wall(q, side)
        weights(q, side)
    q.part("Roof")
    roof(q)
    q.part("Entry")
    entry_wall(q, up)
    q.part("Facade")
    facade(q)
    q.part("Sconces")
    sconces(q)
    for t in trains():
        t.draw(q)
    q.part("CrownWheel")
    crown_wheel(q)
    q.part("Pendulum")
    great_pendulum(q)
    for side, name in ((-1, "W"), (1, "E")):
        q.part("Little" + name)
        little_pendulum(q, side)
    q.part("HandMinute")
    dial_hand(q, 1.85, .075, .24)
    q.part("HandHour")
    dial_hand(q, 1.25, .095, .15)
    q.part("SignPost")
    sign_post(q)
    return q


def moving():
    out = [work("CrownWheel", (0., CROWN, MID), (0., 1., 0.), step=CROWN_STEP)]
    for t in trains():
        out += t.pieces()
    out.append(work("Pendulum", PENDULUM, (1., 0., 0.), swing=13.))
    for side, name in ((-1, "W"), (1, "E")):
        out.append(work("Little" + name, (side * 19.35, 6.75, 25.02), (0., 0., 1.), swing=9.))
    for name, step in (("HandMinute", -30.), ("HandHour", -2.5)):
        out.append(work(name, (0., DIAL[0], U.FACE), (0., 0., 1.), step=step))
    return out


def layout(parts):
    works = moving()
    names = {p["name"] for p in works}
    pieces = []
    for p in parts:
        if p == "SignPost" or p in names:
            continue
        piece = {"name": p, "model": MODEL, "part": p, "lod": .3, "cull": .01}
        if p in ("Roof", "Entry", "Facade"):
            piece["still"] = True
        pieces.append(piece)
    pieces += works
    # the noon chime, the tower's own bells
    for i, x in enumerate((-3.6, -1.8, 0., 1.8, 3.6)):
        pieces.append({"name": "Noon bell %d" % i, "model": "RoyalClockTower/Models/z3/z3_chime_bell", "part": "", "at": [x, 13.9, ENTRY + 1.05], "yaw": 0., "scale": [1.5 - .14 * i] * 3, "cull": .02})
    lamps = P.gallery_lamps()
    for x, y, z, way in SCONCES:
        F = facing(way, x if way in "ew" else z)
        lamps += U.sconce_flames(F, z if way in "ew" else x, y, 0., k=1.35, light=1.7, reach=11.)
    lamps.append({"at": [0., 11.8, MID], "range": 24., "light": 2.6, "flame": 0., "color": [1., .95, .86]})
    for a in (-1, 1):
        lamps.append({"at": [a * 14.5, 10.5, MID], "range": 19., "light": 2.2, "flame": 0., "color": [1., .92, .8]})
        lamps.append({"at": [a * 25., 7.4, MID], "range": 13., "light": 2.4, "flame": 0., "color": [.95, .97, 1.]})
        for z in (4.4, 20.2):
            lamps.append({"at": [a * 24.9, 5.5, z], "range": 10., "light": 1.7, "flame": 0., "color": [.95, .97, 1.]})
    M, S = "RoyalClockTower/Materials/", "PawnRushCourts/Materials/" + STONE
    floor = {"pattern": "running", "slab": [2.0, 1.33], "joint": .018, "bevel": .014, "sink": .02, "stones": [S], "border": S, "borderWidth": .6, "grout": M + MORTAR, "curb": S,
             "pit": M + "CT_Stone", "uv": 1., "curbUv": 1., "carpet": "PawnRushCourts/Materials/PRC_HallCarpet", "carpetEdge": M + GOLD, "carpetHalf": 1.5, "carpetEdgeWidth": .12, "carpetUv": .5}
    bodies = [{"name": "Court entry", "min": [a, -1., -.9], "max": [b, 12., ENTRY], "when": 1} for a, b in ((-22.9, -4.62), (4.22, 22.9))]
    bodies += K.sign_posts(.2, 5.1)
    slots = [{"slot": s, "file": M + s} for s in (MORTAR, WOOD, WALNUT, BRASS, GOLD, IRON, IVORY, INK, SLATE)]
    slots += [{"slot": "CT | " + n.lower(), "file": M + "CT_" + n} for n in ("Stone", "Mortar", "Wood", "Walnut", "Brass", "Gold", "Iron", "Ivory", "Ink", "Slate", "Bronze", "Rope", "Glass", "Lens", "Enamel")]
    return {"id": COURT, "place": "톱니 기계 홀", "indoor": True, "opens": [], "materials": slots, "pieces": pieces, "bodies": bodies, "lamps": lamps, "banners": [],
            "pennant": {"at": [12., 12.4, 24.24], "width": 2.6, "height": 3.6}, "floor": floor, "signPost": {"model": MODEL, "part": "SignPost"}}


if __name__ == "__main__":
    kits = [build(0), build(1)]
    count = K.save_fbx("%s/%s/%s.fbx" % (K.OUT, COURT, COURT), kits, colours=False)
    print("  ".join("%s %d" % i for i in count.items()))
    K.save_layout(COURT, layout(list(kits[0].parts)))

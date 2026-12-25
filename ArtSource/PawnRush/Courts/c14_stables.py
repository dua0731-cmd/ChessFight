# R1178: the court at the end of 1-4 the knight stables: "출정 마장", where the knights mount before the palace gate.
#   python c14_stables.py
#
# Off the gatehouse's roof, through its arch, onto the sally yard: the way in the gatehouse's flags, the teams' floors a
# riding ground's sand behind timber boards. On both sides a range of loose boxes built as the stables' own aisle is (posts
# with knee braces, a great lintel, red half-doors, boarded partitions, straw, horses), the hay loft over it, blue slates,
# and in the middle a hoist gable with a bale on its rope and a knight's head for a weathervane. Over the far side the
# palace. The yard lies twelve metres under all this: the court is the top of a mass of the stables' wall stone, which
# stands behind the gatehouse as the castle's inner wall, with the palace over it in view from the yard.
import math

import numpy as np

import court_kit as K
import palace_front as P
from court_kit import Frame, Hole, Side, facing, norm

COURT = "C14_Stables"
MODEL = "PawnRushCourts/%s/%s" % (COURT, COURT)
STONE, TRIM, DEEP = "PRC | CastleStone", "PRC | CastleTrim", "PRC | CastleDeep"
TIMBER, BOARDS, PLANKS, RED = ("PRC | Stable" + n for n in ("Timber", "Boards", "Planks", "Red"))
SLATE, STRAW, STRAW_END, BEDDING = "PRC | StableSlate", "PRC | Straw", "PRC | StrawEnd", "PRC | Bedding"
IRON, GOLD, WALNUT, ROPE, DARK, CREAM, TWINE = ("RCY | " + n for n in ("Iron", "Gold", "Walnut", "Rope", "Oldiron", "Marble", "Leather"))
NAVY = "GC | royal blue"
STYLE = P.Style(wall=STONE, trim=TRIM, plinth=DEEP, band=GOLD, accent=DEEP, roof="GC | gate blue", ridge=GOLD, gold=GOLD, wood=WALNUT, iron=IRON,
                glass="GC | gate blue dark", dark=DARK, course=.82, block=1.12, r=.075, depth=.06, jitter=.018, puff=.34, tiles=7, lip=.05,
                field=CREAM, cloth=NAVY, candle=CREAM, runner=(NAVY, "GC | gold"), apron=DEEP)
BED = -11.5                                    # the yard's ground
FACE = 22.12                                   # the ranges' front line on the mini-game's side wall
PIERS = [.60 + 4.72 * i for i in range(6)]
MID = [(a + b) / 2 for a, b in zip(PIERS, PIERS[1:])]
START, END = -.35, 24.75                       # the ranges' south gable, the palace's curtain wall
LOFT = 3.62                                    # its floor
PLATE = 5.72                                   # the top of the loft's front beam
EAVE, RIDGE, BACK = (-1.0, 5.12), (2.95, 8.4), (6.35, 5.62)      # the roof across: (how far out of the front, height)
DEEPNESS = 5.2                                 # a box's back wall
OUT = 6.95                                     # the castle wall behind it
STEP = PIERS[1]                                # behind this post the boxes stand on the mini-game's raised floor
HOIST = MID[2]
TOWER = (30.0, 2.2, 3.0, 7.5)                  # x, z, radius, top: the gatehouse's own towers, at the mass's corners


def floor_at(z):
    return .4 if z > STEP else 0.


# ------------------------------------------------------------------------------------------------------------ small things
def slates(q, a, b, c, d, wide=.62, high=.5):
    """A slope of separate slates from its eave a-b to its ridge d-c, each one of the eight drawn in the stables' picture."""
    a, b, c, d = (np.asarray(p, float) for p in (a, b, c, d))
    if q.low:
        wide, high = wide * 4, high * 2
    rise = np.linalg.norm((c + d) / 2 - (a + b) / 2)
    rows, up = max(1, int(round(rise / high))), norm(np.cross(b - a, (c + d) / 2 - a))
    up = up if up[1] > 0 else -up
    if not q.low:       # the roof under them: between two slates one saw the sky
        q.faces([[p - up * .012 for p in (a, b, c, d)]], "GC | gate blue dark", out=up, tint=.4)
    for r in range(rows):
        t0, t1 = r / rows, (r + 1.16) / rows if r < rows - 1 else 1.
        p0, p1, q0, q1 = a + (d - a) * t0, b + (c - b) * t0, a + (d - a) * t1, b + (c - b) * t1
        long = np.linalg.norm(p1 - p0)
        n = max(1, int(round(long / wide)))
        e = (np.arange(n + 2) - (.5 if r & 1 else 0.)) / n
        e = np.unique(np.clip(e, 0, 1))
        for s0, s1 in zip(e, e[1:]):
            if s1 - s0 < .02:
                continue
            g = .008 / max(long, .1) * (0 if q.low else 1)
            u0, u1 = s0 + g, s1 - g
            lift = .05 + .022 * q.rng.random()
            F0, F1 = p0 + (p1 - p0) * u0, p0 + (p1 - p0) * u1
            G0, G1 = q0 + (q1 - q0) * u0, q0 + (q1 - q0) * u1
            k, j = q.rng.integers(4), q.rng.integers(2)
            if q.low:
                x0, x1, y0, y1 = 0., (s1 - s0) * n, j * .5, j * .5 + .5
            else:
                x0, x1, y0, y1 = k / 4 + .01, (k + 1) / 4 - .01, j * .5 + .01, (j + 1) * .5 - .01
            uv = np.array([[(x0, y0), (x1, y0), (x1, y1), (x0, y1)]])
            q.faces([[F0 + up * lift, F1 + up * lift, G1 + up * .012, G0 + up * .012]], SLATE, out=up, uv=uv)
            low = norm(np.cross(b - a, up))
            low = low if low[1] < 0 else -low
            q.faces([[F0 - up * .01, F1 - up * .01, F1 + up * lift, F0 + up * lift]], SLATE, out=low, uv=np.array([[(x0, y0), (x1, y0), (x1, y0 + .04), (x0, y0 + .04)]]))


def bale(q, x, y, z, along=(0, 0, 1.), size=(1.45, .62, .82), hung=False):
    """A hay bale lying on y (or hung there, its underside in view): rounded straw, cut ends, two twines."""
    u, v = norm(np.asarray(along, float)), np.array([0, 1., 0])
    F = Frame((x, y, z), u, v, np.cross(u, v))
    l, h, w = size
    l *= .96 + .08 * q.rng.random()
    r = .09
    q.cbox(F, -l / 2, l / 2, 0., h, -w / 2, w / 2, STRAW, r, skip="lr" if hung else "lrd", puff=.5)
    rim = [(h - r, w / 2), (h, w / 2 - r), (h, -w / 2 + r), (h - r, -w / 2)] + ([(r, -w / 2), (0., -w / 2 + r), (0., w / 2 - r), (r, w / 2)] if hung else [(0., -w / 2), (0., w / 2)])
    for s in (-1, 1):
        q.faces([[F.at(s * l / 2, a, b) for a, b in rim]], STRAW_END, out=F.u * s)
    if not q.low:
        for s in (-.27, .27):
            q.cbox(F, s * l - .018, s * l + .018, -.005, h + .012, -w / 2 - .012, w / 2 + .012, TWINE, .02, skip="lrd")


def half_door(q, F, u, wide, y0, high=1.04, flip=1):
    """One of the aisle's red stall doors: boards, a timber frame and its brace, iron straps, a ring."""
    a, b, w = u - wide / 2 + .015, u + wide / 2 - .015, 0.
    n = 5
    for i in range(n if not q.low else 1):
        k = n if not q.low else 1
        lo, hi = a + .1 + (b - a - .2) * i / k, a + .1 + (b - a - .2) * (i + 1) / k
        q.cbox(F, lo + .006, hi - .006, y0 + .1, y0 + high - .08, w - .03, w + .02, RED, .01, skip="b", along=1)
    for lo, hi, v0, v1 in ((a, a + .13, y0, y0 + high), (b - .13, b, y0, y0 + high), (a + .1, b - .1, y0 + high - .13, y0 + high), (a + .1, b - .1, y0 + .02, y0 + .15)):
        q.cbox(F, lo, hi, v0, v1, w - .05, w + .055, TIMBER, .016, skip="b")
    lo, hi = (a + .15, b - .15) if flip > 0 else (b - .15, a + .15)
    q.beam(F.at(lo, y0 + .17, w + .035), F.at(hi, y0 + high - .15, w + .035), .03, .1, TIMBER, .012, up=F.v)
    hinge = a if flip > 0 else b
    for v in (y0 + .3, y0 + high - .27):
        e = sorted((hinge + flip * .02, hinge + flip * .5))
        q.cbox(F, e[0], e[1], v - .035, v + .035, w + .05, w + .075, IRON, .01, skip="b")
    if not q.low:
        t = np.linspace(0, 2 * math.pi, 11)
        c = F.at(b - .3 if flip > 0 else a + .3, y0 + .55, w + .06)
        q.tube(c + np.cos(t)[:, None] * F.u * .07 + np.sin(t)[:, None] * F.v * .07, .014, IRON, n=5)


def knee(q, F, u, way, v, reach=.78, w=.2, wide=.15):
    """A knee brace from a post at u up to the beam over it, its iron shoe."""
    q.beam(F.at(u + way * .12, v - reach, -w), F.at(u + way * (reach + .08), v + .03, -w), wide, .15, TIMBER, .02, skip="lr", up=F.v)
    if not q.low:
        q.cbox(F, *sorted((u + way * (reach - .1), u + way * (reach + .16))), v - .05, v + .02, -w - wide / 2 - .02, -w + wide / 2 + .02, IRON, .012)


def horseshoe(q, F, u, v, k=1.):
    """A gold horseshoe nailed up over a door."""
    t = np.radians(np.linspace(-52, 232, 15 if not q.low else 9))
    path = F.at(u + np.cos(t) * .34 * k, v + np.sin(t) * .4 * k, .05)
    q.tube(path, np.interp(np.linspace(0, 1, len(path)), (0, .2, .5, .8, 1), (.05, .062, .075, .062, .05)) * k, GOLD, n=6)
    for t0 in (-52, 232):
        p = F.at(u + math.cos(math.radians(t0)) * .34 * k, v + math.sin(math.radians(t0)) * .4 * k, .05)
        q.ball(*p, .075 * k, GOLD, n=8)


KNIGHT = [(-.42, 0), (.44, 0), (.46, .14), (.34, .22), (.40, .52), (.36, .86), (.22, 1.12), (.16, 1.34), (.04, 1.18), (-.10, 1.12), (-.30, .94), (-.58, .72), (-.62, .56), (-.52, .46), (-.36, .50),
          (-.14, .60), (-.12, .48), (-.30, .26), (-.34, .16)]


def vane(q, x, y, z, k=1., way=(0, 0, 1.)):
    """The knight's head on a spindle over an arrow, all of gold."""
    q.lathe(x, z, [(.2 * k, 0), (.22 * k, .06 * k), (.1 * k, .2 * k), (.06 * k, .3 * k), (.13 * k, .42 * k), (.06 * k, .54 * k), (.035 * k, .6 * k), (.03 * k, 1.5 * k)], GOLD, y=y, n=10)
    u, v = norm(np.asarray(way, float)), np.array([0, 1., 0])
    F = Frame((x, y + 1.42 * k, z), u, v, np.cross(u, v))
    q.beam(F.at(-.95 * k, .02, 0), F.at(.9 * k, .02, 0), .05 * k, .05 * k, GOLD, .01)
    q.faces([[F.at(-1.25 * k, .02, 0), F.at(-.9 * k, .17 * k, 0), F.at(-.9 * k, -.13 * k, 0)]] * 1, GOLD, out=F.w)
    q.faces([[F.at(-1.25 * k, .02, 0), F.at(-.9 * k, .17 * k, 0), F.at(-.9 * k, -.13 * k, 0)]] * 1, GOLD, out=-F.w)
    p = np.array(KNIGHT) * k * .98 + (0, .06 * k)
    n, half, mid = len(p), .07 * k, p.mean(0) + (.1 * k, 0)
    for s in (-1, 1):
        rim = F.at(p[:, 0], p[:, 1], s * half)
        c = F.at(mid[0], mid[1], s * (half + .05 * k))
        q.faces(np.array([[c, rim[i], rim[(i + 1) % n]] for i in range(n)]), GOLD, out=F.w * s)
    A, B = F.at(p[:, 0], p[:, 1], -half), F.at(p[:, 0], p[:, 1], half)
    out = np.array([(p[i] + p[(i + 1) % n]) / 2 - mid for i in range(n)])
    q.faces(np.array([[A[i], A[(i + 1) % n], B[(i + 1) % n], B[i]] for i in range(n)]), GOLD, out=out @ np.stack([F.u, F.v]))


# ------------------------------------------------------------------------------------------------------------ the ranges
def frame(q, side):
    """The range's timber face: posts on stones, the lintel and its joists, the loft's crossed rail, the plate under the eave."""
    S = Side(q, side, FACE)
    F = S.F
    S.foot(STONE)
    for i, z in enumerate(PIERS):
        y = floor_at(z + .1) if i else 0.
        q.box(*sorted((S.x(.0), S.x(.56))), y - .02, y + .34, z - .3, z + .3, TRIM, .07, skip="d")
        S.box(.04, .44, y + .3, PLATE, z - .2, z + .2, TIMBER, .035, skip="dt")
        S.box(.02, .46, y + .42, y + .54, z - .22, z + .22, IRON, .015, skip="td")
        for way in (-1, 1):
            if (i == 0 and way < 0) or (i == len(PIERS) - 1 and way > 0):
                continue
            knee(q, F, z, way, 3.2)
            knee(q, F, z, way, PLATE - .28, reach=.5, wide=.12)
    # the lintel, its joists' ends, the loft's sill
    q.cbox(F, START, END, 3.2, LOFT, -.46, -.02, TIMBER, .04, skip="")
    for z in np.arange(PIERS[0] + .47, 24.4, .944):
        if abs(z - HOIST) < 1.9:
            continue
        S.box(-.24, .06, 3.3, 3.54, z - .11, z + .11, TIMBER, .03, skip="o")
    q.cbox(F, START, END, LOFT - .01, LOFT + .14, -.44, .1, TIMBER, .03)
    # the plate
    q.cbox(F, START - .5, END, PLATE - .28, PLATE, -.42, -.04, TIMBER, .035)
    # crossed rails in front of dark boards, open to the hay above
    for a, b in zip(PIERS, PIERS[1:]):
        if a < HOIST < b:
            continue
        a, b = a + .2, b - .2
        m = (a + b) / 2
        q.cbox(F, a, b, LOFT + .1, 4.52, -.36, -.3, PLANKS, .01, skip="blrd", along=1)
        q.cbox(F, a, b, 4.46, 4.62, -.34, -.12, TIMBER, .025, skip="lr")
        q.cbox(F, m - .08, m + .08, LOFT + .1, 4.5, -.32, -.14, TIMBER, .02, skip="tdb")
        for c, e in ((a, m - .08), (m + .08, b)):
            for s in (0, 1):
                v0, v1 = (LOFT + .16, 4.46)[:: 1 if s else -1]
                q.beam(F.at(c, v0, -.27 + .035 * s), F.at(e, v1, -.27 + .035 * s), .07, .11, TIMBER, .015, skip="lrb" if q.low else "lr", up=F.v)
    # lanterns over the posts beside the hoist
    for z in (PIERS[1], PIERS[4]):
        a = np.linspace(0, math.pi * .5, 6)
        q.tube(F.at(np.full(6, z), 4.98 + .26 * np.sin(a), -.04 + .5 * (1 - np.cos(a))), .028, IRON, n=6)
        q.tube([F.at(z, 5.24, .46), F.at(z, 4.98, .46)], .012, IRON, n=4)
        q.lantern(F.at(z, 4.3, .46), .9, IRON, CREAM)


def boxes(q, side):
    """Behind the posts: loose boxes with red half-doors, one bay of tack, the wide way under the hoist."""
    S = Side(q, side, FACE)
    F = S.F
    back = facing("w" if side > 0 else "e", S.x(DEEPNESS))
    q.ashlar(back, START, END, 0., 3.4, STONE, course=.62, block=.86, depth=.04, r=.045, jitter=.012, puff=.34)
    q.panel(facing("down", 3.34), *sorted((S.x(.3), S.x(DEEPNESS))), START, END, BOARDS, cut=6.)
    for z in np.arange(1.1, 24.6, 1.18):
        S.box(.4, DEEPNESS, 3.08, 3.36, z - .1, z + .1, TIMBER, .025, skip="to")
    for way, z, d in (("n", START + .02, .02), ("s", END - .25, .42)):     # the palace's gold band runs behind the north one
        q.ashlar(facing(way, z), *sorted((S.x(d), S.x(DEEPNESS))), 0., 3.4, STONE, course=.62, block=.86, depth=.04, r=.045, puff=.34)
    for a, b in ((START, STEP), (STEP, END)):
        q.panel(facing("up", floor_at(b) - .02), *sorted((S.x(-.3), S.x(DEEPNESS))), a, b, BEDDING)     # under the palace's apron (.388), not on it
    q.cbox(facing("s", STEP - .22), *sorted((S.x(.44), S.x(DEEPNESS))), -.02, .39, -.3, .02, DEEP, .04, skip="bd")
    for a, b in zip(PIERS, PIERS[1:]):
        y = floor_at((a + b) / 2)
        q.cbox(F, a + .28, b - .28, y - .02, y + .045, -.36, -.0, TRIM, .02, skip="dlr")
    # partitions, boarded, with their rails
    for i, z in enumerate(PIERS[1:-1]):
        y = floor_at(z + .1)
        S.box(.46, DEEPNESS, 0., y + 2.25, z - .055, z + .055, PLANKS, .012, skip="dno", along=1)
        for v in (y + 1.08, y + 2.25):
            S.box(.44, DEEPNESS, v - .08, v + .08, z - .1, z + .1, TIMBER, .025, skip="o")
    doors, tack = (0, 1, 3, 4), 1 if side < 0 else 3
    for i in doors:
        z, y = MID[i], floor_at(MID[i])
        wide = (4.72 - .4) / 3
        D = F.moved(w=-.2)
        for k in (-1, 0, 1):
            half_door(q, D, z + k * wide, wide, y + .05, flip=-1 if k > 0 else 1)
        for u in (z - wide / 2, z + wide / 2):
            q.cbox(D, u - .05, u + .05, y, y + 1.16, -.06, .05, TIMBER, .02, skip="d")
    # racks of hay on the back wall
    for i in doors:
        if i == tack:
            continue
        z, y = MID[i], floor_at(MID[i])
        B = back.moved(w=.04)
        q.cbox(B, z - .72, z + .72, y + 1.15, y + 1.62, .0, .42, TIMBER, .03, skip="b")
        q.cbox(B, z - .66, z + .66, y + 1.5, y + 1.86, .04, .38, STRAW, .12, skip="bd", puff=.6)
        for u in (-.5, .5):
            q.cbox(B, z + u - .04, z + u + .04, y + 1.55, y + 2.1, .0, .05, IRON, .01, skip="b")
    # the way under the hoist: a great double door behind, the grooming post's rings
    z, y = HOIST, .4
    q.cbox(back, z - 1.62, z + 1.62, y, 3.14, -.05, .05, PLANKS, .02, skip="b")
    door = Hole(z, 1.45, y, 2.95, shape="square")
    q.doors(back.moved(w=.03), door, BOARDS, IRON, thick=.08, planks=4, straps=2, ring=IRON)
    for u in (-1.62, 1.62):
        q.cbox(back, z + u - .13, z + u + .13, y, 3.1, 0., .16, TIMBER, .03, skip="bd")
    q.cbox(back, z - 1.75, z + 1.75, 2.93, 3.12, 0., .2, TIMBER, .03, skip="b")
    for d, dz in ((1.1, 1.75), (1.0, -1.8)):
        q.lathe(S.x(d + .3), z + dz, [(.34, 0), (.42, .16), (.44, .5), (.4, .84), (.36, .96), (.31, .96), (.3, .9), (.02, .88)], TIMBER, y=y, n=14)
        for v in (.14, .46, .8):
            q.lathe(S.x(d + .3), z + dz, [(.40, v - .04), (.455, v - .03), (.455, v + .03), (.40, v + .04)], IRON, y=y, n=14)


def loft(q, side):
    """The hay in the loft, seen over its rail, and what closes it behind."""
    S = Side(q, side, FACE)
    rng = np.random.default_rng(40 + side)
    q.panel(facing("w" if side > 0 else "e", S.x(1.95)), START + .1, END, LOFT, 7.2, PLANKS, cut=6.)
    q.panel(facing("up", LOFT + .02), *sorted((S.x(.3), S.x(1.95))), START, END, BOARDS)
    for row, y in enumerate((LOFT + .02, LOFT + .64, LOFT + 1.26)):
        z = PIERS[0] + .75 + .5 * (row % 2)
        while z < 23.9:
            if abs(z - HOIST) > 2.6 and not (row == 2 and rng.random() < .45):
                bale(q, S.x(1.05 + .22 * rng.random() + .12 * row), y, z, along=(.05 * (rng.random() - .5), 0, 1.))
            z += 1.5
    # the roof's boards from below, its rafters' tails under the eave
    up = np.array([S.x(RIDGE[0]) - S.x(EAVE[0]), RIDGE[1] - EAVE[1]])
    def under(z0, z1, lo, hi, t=0.):
        """The boards under a slope from its eave lo (t: from how far up) to its ridge."""
        d, y = lo[0] + (hi[0] - lo[0]) * t, lo[1] + (hi[1] - lo[1]) * t - .03
        P = [(S.x(d), y, z0), (S.x(d), y, z1), (S.x(hi[0]), hi[1] - .03, z1), (S.x(hi[0]), hi[1] - .03, z0)]
        q.faces([P], BOARDS, out=(0, -1., 0), uv=np.array([[(z0, 5. * t), (z1, 5. * t), (z1, 5.), (z0, 5.)]]))
    under(START - .5, HOIST - 2.3, EAVE, RIDGE)
    under(HOIST - 2.3, HOIST + 2.3, EAVE, RIDGE, .62)       # the hoist's gable comes through under this
    under(HOIST + 2.3, END, EAVE, RIDGE)
    under(START - .5, START + .05, BACK, RIDGE)
    # the loft's south end from within, up to the roof
    top = lambda d: EAVE[1] + (RIDGE[1] - EAVE[1]) * (d - EAVE[0]) / (RIDGE[0] - EAVE[0]) - .03
    q.faces([[(S.x(.03), LOFT, START + .03), (S.x(1.97), LOFT, START + .03), (S.x(1.97), top(1.97), START + .03), (S.x(.03), top(.03), START + .03)]], PLANKS, out=(0, 0, 1.), along=(0, 1., 0))
    slope = norm(np.array([up[0], up[1], 0.]))
    for z in np.arange(.0, 24.6, 1.18):
        if abs(z - HOIST) < 2.1:
            continue
        a = np.array([S.x(EAVE[0] + .07), EAVE[1] - .06, z])
        q.beam(a, a + slope * 1.75, .13, .2, TIMBER, .025, skip="r", up=(0, 1., 0))


def roof(q, side):
    """The slates, the ridge, the verge over the south gable."""
    S = Side(q, side, FACE)
    z0, z1 = START - .55, END
    E0, E1 = (S.x(EAVE[0]), EAVE[1], z0), (S.x(EAVE[0]), EAVE[1], z1)
    R0, R1 = (S.x(RIDGE[0]), RIDGE[1], z0), (S.x(RIDGE[0]), RIDGE[1], z1)
    B0, B1 = (S.x(BACK[0]), BACK[1], z0), (S.x(BACK[0]), BACK[1], z1)
    # the front slope, open where the hoist's gable comes through
    def at(z, t):
        return (S.x(EAVE[0] + (RIDGE[0] - EAVE[0]) * t), EAVE[1] + (RIDGE[1] - EAVE[1]) * t, z)
    a, b = HOIST - 2.3, HOIST + 2.3
    slates(q, E0, at(a, 0), at(a, 1), R0)
    slates(q, at(b, 0), E1, R1, at(b, 1))
    slates(q, at(a, .62), at(b, .62), at(b, 1), at(a, 1))
    slates(q, B0, B1, R1, R0)
    q.ridge(np.array(R0) + (0, .05, 0), np.array(R1) + (0, .05, 0), "GC | gate blue dark", r=.13, n=8)
    # bargeboards
    for lo in (E0, B0):
        q.beam(np.array(lo) + (0, -.12, -.04), np.array(R0) + (0, -.12, -.04), .09, .3, TIMBER, .02, skip="")
    q.cbox(S.F, z0 + .02, z1, EAVE[1] - .13, EAVE[1] + .02, -EAVE[0] - .06, -EAVE[0] + .03, TIMBER, .015)
    q.ball(R0[0], RIDGE[1] + .12, z0 - .02, .2, GOLD, n=12)


def gable(q, side):
    """The range's south end, over the gatehouse's yard: stone, a tie beam, boards between the struts, a hay door."""
    S = Side(q, side, FACE)
    F = facing("s", START)
    lo, hi = sorted((S.x(.02), S.x(OUT)))
    q.ashlar(F, lo, hi, -.45, 3.3, STONE, course=.62, block=.86, depth=.05, r=.045, jitter=.012, puff=.34)
    for i in range(6):
        w = (.8, .55)[i % 2]
        q.cbox(F, *sorted((S.x(-.02), S.x(w))), -.45 + i * .62, -.45 + (i + 1) * .62, -.3, .1, TRIM, .055)
    q.cbox(F, *sorted((S.x(-.1), S.x(BACK[0]))), 3.26, 3.6, -.3, .1, TIMBER, .035)
    def top(d):
        lo_, hi_ = (EAVE, RIDGE) if d < RIDGE[0] else (RIDGE, BACK)
        return lo_[1] + (hi_[1] - lo_[1]) * (d - lo_[0]) / (hi_[0] - lo_[0]) - .1
    # the boards behind, then posts, a collar and struts
    d = np.arange(.05, BACK[0], .42)
    for a in d:
        b = min(a + .41, BACK[0] - .05)
        y0, y1 = top(a), top(b)
        pts = [(S.x(a + .008), 3.55), (S.x(b - .008), 3.55), (S.x(b - .008), y1), (S.x(a + .008), y0)]
        if a < RIDGE[0] < b:
            pts = [(S.x(a), 3.55), (S.x(b), 3.55), (S.x(b), y1), (S.x(RIDGE[0]), top(RIDGE[0] - .001)), (S.x(a), y0)]
        p = [F.at(x, y, .0) for x, y in pts]
        q.faces([[p[0], p[i], p[i + 1]] for i in range(1, len(p) - 1)], PLANKS, out=F.w, along=(0, 1., 0), shift=q.rng.random((1, 2)) * 4)
    for x in (.12, 1.55, RIDGE[0], 4.35, BACK[0] - .2):
        q.cbox(F, S.x(x) - .13, S.x(x) + .13, 3.55, top(x) - (.12 if x != RIDGE[0] else .02), .0, .12, TIMBER, .025, skip="bdt")
    q.cbox(F, *sorted((S.x(.3), S.x(5.9))), 5.36, 5.6, .0, .14, TIMBER, .025, skip="b")
    # the loft's door in the middle of it, a shoe over it
    q.cbox(F, *sorted((S.x(RIDGE[0] - .82), S.x(RIDGE[0] + .82))), 3.62, 5.36, .02, .1, TIMBER, .02, skip="b")
    half_door(q, F.moved(w=.12), S.x(RIDGE[0] - .4 * side) if False else S.x(RIDGE[0]) - .4, .78, 3.72, high=1.5, flip=1)
    half_door(q, F.moved(w=.12), S.x(RIDGE[0]) + .4, .78, 3.72, high=1.5, flip=-1)
    horseshoe(q, F.moved(w=.12), S.x(RIDGE[0]), 6.32, 1.05)


def hoist(q, side):
    """The gable in the middle of the range, jettied over the way under it: open loft doors, the hoist's beam, the vane."""
    S = Side(q, side, FACE)
    out = .32                                  # how far it stands out of the front
    F = S.F.moved(w=out)
    w, y1, apex, z = 2.06, 7.2, 9.55, HOIST
    # brackets under it, its sill
    for dz in (-1.75, -.6, .6, 1.75):
        S.box(-out - .16, .2, 3.28, 3.56, z + dz - .13, z + dz + .13, TIMBER, .035, skip="o")
        q.beam(S.F.at(z + dz, 2.98, .0) if False else (S.x(.06), 3.02, z + dz), (S.x(-out - .06), 3.34, z + dz), .14, .14, TIMBER, .02, skip="lr")
    q.cbox(F, z - w - .1, z + w + .1, LOFT - .1, LOFT + .16, -out - .3, .06, TIMBER, .035, skip="b")
    # posts, rails, the head
    for u in (-w, -1.02, 1.02, w):
        q.cbox(F, z + u - .13, z + u + .13, LOFT + .1, y1, -.26, .0, TIMBER, .03, skip="db")
    q.cbox(F, z - w - .13, z + w + .13, y1 - .06, y1 + .22, -.3, .05, TIMBER, .035, skip="b")
    q.cbox(F, z - 1.1, z + 1.1, 6.22, 6.44, -.2, .03, TIMBER, .025, skip="b")
    for a, b in ((-w + .1, -1.1), (1.1, w - .1)):
        for k in range(3):
            lo, hi = z + a + (b - a) * k / 3, z + a + (b - a) * (k + 1) / 3
            q.cbox(F, lo + .006, hi - .006, LOFT + .12, y1 - .04, -.2, -.1, PLANKS, .012, skip="bd", along=1)
    q.cbox(F, z - 1., z + 1., 6.4, y1 - .04, -.2, -.1, PLANKS, .012, skip="b", along=0)
    # what is behind the open doors: hay to the lintel
    q.panel(F.moved(w=-1.5), z - 1.9, z + 1.9, LOFT, y1, PLANKS)
    q.panel(facing("up", LOFT + .1), *sorted((S.x(-out), S.x(1.6))), z - 1.95, z + 1.95, BOARDS)
    for y, dz in ((LOFT + .12, -.05), (LOFT + .75, .1), (LOFT + 1.38, -.12)):
        bale(q, S.x(.45), y, z + dz, along=(0, 0, 1.), size=(1.75, .62, .8))
    # its two doors folded back on the boards
    for s in (-1, 1):
        half_door(q, F.moved(w=.03), z + s * 1.58, .86, LOFT + .24, high=2.3, flip=-s)
    # the gable's triangle, boarded; the shoe on it
    G = F.moved(w=-.14)
    for k in range(10):
        a, b = -w + 2 * w * k / 10, -w + 2 * w * (k + 1) / 10
        def h(u):
            return y1 + .1 + (apex - y1 - .1) * (1 - abs(u) / (w + .3))
        p = [G.at(z + a + .006, y1 + .1), G.at(z + b - .006, y1 + .1), G.at(z + b - .006, h(b)), G.at(z + a + .006, h(a))]
        q.faces([p], PLANKS, out=G.w, along=(0, 1., 0), shift=q.rng.random((1, 2)) * 4)
    q.cbox(F, z - .11, z + .11, y1 + .15, apex - .25, -.16, .0, TIMBER, .025, skip="bdt")
    horseshoe(q, F.moved(w=.0), z, 8.0, 1.0)
    # its little roof running back into the big one
    for s in (-1, 1):
        e0, e1 = F.at(z + s * (w + .5), y1 - .28, .55), F.at(z + s * (w + .5), y1 - .28, -2.6)
        r0, r1 = F.at(z, apex + .1, .55), F.at(z, apex + .1, -3.6)
        slates(q, e0, e1, r1, r0, wide=.55, high=.46)
        q.faces([[np.array(e0) - (0, .03, 0), np.array(e1) - (0, .03, 0), np.array(r1) - (0, .03, 0), np.array(r0) - (0, .03, 0)]], BOARDS, out=(0, -1., 0), uv=np.array([[(0, 0), (3, 0), (3, 3), (0, 3)]]))
        q.beam(np.array(e0) - (0, .13, 0), np.array(r0) - (0, .13, 0), .09, .28, TIMBER, .02)
        # its cheek beside the big roof
        H = facing("n" if s > 0 else "s", z + s * (w + .1))
        lo, hi = sorted((S.x(-out + .1), S.x(3.2)))
        q.panel(H, lo, hi, 5.2, y1, PLANKS)
    q.ridge(F.at(z, apex + .16, .58), F.at(z, apex + .16, -3.4), "GC | gate blue dark", r=.11, n=8)
    t = F.at(z, apex + .16, .3)
    vane(q, t[0], t[1], t[2], .92)
    # the beam and its wheel
    q.beam(F.at(z, 6.86, -.3), F.at(z, 6.86, 1.75), .2, .26, TIMBER, .03)
    q.beam(F.at(z, 6.3, .0), F.at(z, 6.76, .85), .12, .13, TIMBER, .02, skip="lr")
    p = F.at(z, 0, 1.5)
    q.tube([(p[0], 6.62, z - .07), (p[0], 6.62, z + .07)], .17, IRON, n=12)
    for s in (-1, 1):
        q.box(p[0] - .05, p[0] + .05, 6.5, 6.8, z + s * .1 - .015, z + s * .1 + .015, IRON, .008)


def load(q, side):
    """A bale on the hoist's rope: its own part, its origin at the wheel (it swings a little)."""
    drop = 1.05
    q.tube([(0, -.1, 0), (0, -drop, 0)], .02, ROPE, n=5)
    y = -drop - 1.1
    bale(q, 0, y, 0, along=(0, 0, 1.), hung=True)
    for s in (-.39, .39):
        q.tube([(0, -drop, 0), (0, y + .63, s)], .017, ROPE, n=4)
        q.box(-.43, .43, y - .012, y + .634, s - .022, s + .022, ROPE, .008)


# ------------------------------------------------------------------------------------------------------------ what it stands on
def buttress(q, F, u, half, y0, y1, out):
    """A buttress of the wall's own stones in two steps, each with a weathered head."""
    q.cbox(F, u - half - .16, u + half + .16, y0, y0 + .8, -.2, out + .22, DEEP, .1, skip="bd")
    top = y0 + (y1 - y0) * .62
    for lo, hi, h, w in ((y0 + .8, top, half, out), (top + .55, y1, half - .12, out - .26)):
        n = max(1, int(round((hi - lo) / .9)))
        c = (hi - lo) / n
        for i in range(n):
            a, b = lo + i * c, lo + (i + 1) * c
            m = u + (.26 if i % 2 else -.26) * h
            q.cbox(F, u - h, m, a, b, -.1, w + .02 * q.rng.random(), STONE, .06, skip="bdr", puff=.3)
            q.cbox(F, m, u + h, a, b, -.1, w + .02 * q.rng.random(), STONE, .06, skip="bdl", puff=.3)
        # its head: a slab, then the slope back into the wall
        q.cbox(F, u - h - .09, u + h + .09, hi, hi + .2, -.1, w + .1, TRIM, .04, skip="b")
        w1 = out - .26 if hi == top else 0.
        p = lambda x, y, z: F.at(x, y, z)
        for x in (u - h, u + h):
            q.faces([[p(x, hi + .2, w), p(x, hi + .2, w1 - .1), p(x, hi + .72, w1 - .1)]], TRIM, out=F.u * np.sign(x - u))
        q.faces([[p(u - h, hi + .2, w), p(u + h, hi + .2, w), p(u + h, hi + .72, w1 - .02), p(u - h, hi + .72, w1 - .02)]], TRIM, out=F.v + F.w)


def mass(q, side):
    """The castle's inner wall under the court: from the yard's ground, its coach arches, the parapet on it; the outer sides."""
    S = Side(q, side, FACE)
    out = side * (FACE + OUT)
    F = facing("s", -.8)
    lo, hi = sorted((side * 8.0, out))
    arches = [Hole(side * x, 2.15, BED, BED + 3.6) for x in (13.3, 21.6)]
    q.ashlar(F, lo, hi, BED, -.35, STONE, course=.9, block=1.22, depth=.05, r=.06, jitter=.015, holes=arches, puff=.34)
    q.cbox(F, lo, hi, -.5, -.42, -.1, .09, GOLD, .02, skip="blr")
    for h in arches:
        q.arch(F, h, .55, TRIM, n=13, front=.12, reveal=.6, r=.06, course=.62, key=.12, key_mat=TRIM)
        q.doors(F.moved(w=-.62), h, BOARDS, IRON, thick=.1, planks=6, straps=3, ring=IRON)
    edge = lo
    for h in sorted(arches, key=lambda h: h.u) + [None]:
        b = hi if h is None else h.u - 2.7
        if b - edge > .1:
            q.cbox(F, edge, b, BED, BED + .8, -.2, .2, DEEP, .1, skip="bd")
        edge = None if h is None else h.u + 2.7
    buttress(q, F, side * 17.45, .72, BED, -4.4, .62)
    # the parapet on it, as the gatehouse's, from the gatehouse's corner to the range
    a, b = sorted((side * 8.62, side * 21.95))
    q.ashlar(F, a, b, -.36, 1.24, STONE, course=.53, block=.86, depth=.05, r=.05, jitter=.012, puff=.34)
    N = facing("n", -.12)
    q.ashlar(N, a, b, -.02, 1.24, STONE, course=.42, block=.86, depth=.05, r=.05, jitter=.012, puff=.34)
    q.cbox(F, a, b, 1.2, 1.36, -.8, .06, TRIM, .04, skip="r" if side > 0 else "l")
    q.panel(facing("w" if side > 0 else "e", side * 8.62), -.8, -.12, -.36, 1.24, STONE)         # its end to the way in
    q.panel(facing("up", -.015), a, b, -.13, .1, DEEP)                                          # its foot, in under the court's floor
    q.merlons(F, a + .1, b - .1, 1.36, STONE, wide=1.0, gap=.98, high=.72, thick=.72, r=.07, w1=.02)
    # the outer side
    G = facing("e" if side > 0 else "w", out)
    q.ashlar(G, -.8, 25., BED, 6.1, STONE, course=.9, block=1.22, depth=.05, r=.06, jitter=.015, puff=.34)
    q.cbox(G, -.8, 25., BED, BED + .8, -.2, .2, DEEP, .1, skip="bdlr")
    q.cbox(G, -.8, 25., 5.86, 5.95, -.1, .09, GOLD, .02, skip="blr")
    q.cbox(G, -.8, 25., 6.06, 6.26, -.72, .08, TRIM, .05, skip="lr")
    q.panel(facing("w" if side > 0 else "e", out - side * .7), -.8, 25., BACK[1] - .3, 6.1, STONE)
    q.merlons(G, 3.8, 24.4, 6.26, STONE, wide=1.0, gap=.98, high=.72, thick=.6, r=.07, w1=.02)
    for z in (10., 18.):
        buttress(q, G, z, .72, BED, 1.2, .62)
    # the tower on the corner: the gatehouse's, whose own top the layout sets on it
    x, z, r, top = side * TOWER[0], TOWER[1], TOWER[2], TOWER[3]
    q.drum(x, z, r - .05, BED + .7, top, STONE, course=.62, block=.9, depth=.05, r=.05, jitter=.012, puff=.2)
    q.lathe(x, z, [(r + .28, 0), (r + .28, .55), (r + .2, .7), (r - .05, .78)], DEEP, y=BED, n=28, crease=30)
    q.lathe(x, z, [(r - .02, -.09), (r + .05, -.07), (r + .05, .07), (r - .02, .09)], GOLD, y=5.9, n=28)
    q.lathe(x, z, [(r, 0), (.01, 0)], STONE, y=top - .05, n=28)


def sign_post(q):
    """The name board between two of the ring fence's posts grown tall: timber, iron bands, a gold shoe over the board."""
    for x in (-2.9, 2.9):
        q.box(x - .32, x + .32, -3.9, -3.52, -.32, .32, TRIM, .07, skip="d")
        q.box(x - .16, x + .16, -3.56, 1.02, -.16, .16, TIMBER, .03, skip="d")
        for y in (-3.2, -1.3, .55):
            q.box(x - .18, x + .18, y - .06, y + .06, -.18, .18, IRON, .012)
        q.box(x - .23, x + .23, 1.0, 1.12, -.23, .23, TIMBER, .025)
        q.ball(x, 1.24, 0., .15, GOLD, n=10)
    q.box(-2.76, 2.76, .5, .72, -.07, .07, TIMBER, .025, skip="lr")
    for s in (-1, 1):
        q.beam((s * 2.76, -.02, 0.), (s * 2.1, .54, 0.), .1, .12, TIMBER, .02, skip="lr")
    for x in (-1.9, 1.9):
        q.box(x - .03, x + .03, -.95, .52, -.03, .03, IRON, .01)
    q.tube([(-2.8, -.42, .03), (2.8, -.42, .03)], .03, IRON, n=6)


# ------------------------------------------------------------------------------------------------------------ all of it
def build(lod):
    q = K.Kit(lod)
    q.own = {STONE, TRIM, DEEP, TIMBER, BOARDS, PLANKS, RED, STRAW}
    q.grained = {TIMBER, BOARDS, PLANKS, RED}
    P.Front(q, STYLE, foot=BED).build(outer=33.4, niches=((18.5,), (27.0,)))
    for side, name in ((-1, "W"), (1, "E")):
        q.ledges = [0., LOFT]
        q.part("Frame" + name)
        frame(q, side)
        gable(q, side)
        q.part("Boxes" + name)
        boxes(q, side)
        q.part("Loft" + name)
        loft(q, side)
        q.part("Roof" + name)
        roof(q, side)
        q.part("Hoist" + name)
        hoist(q, side)
        q.part("Load" + name)
        load(q, side)
        q.ledges = [BED, 0.]
        q.part("Mass" + name)
        mass(q, side)
    q.ledges = [-3.9]
    q.part("SignPost")
    sign_post(q)
    return q


def layout(parts):
    KS = "KnightStables/Models/"
    pieces = []
    for p in parts:
        if p == "SignPost":
            continue
        piece = P.piece(MODEL, p)
        if p.startswith("Load"):
            side = -1 if p.endswith("W") else 1
            piece.update({"at": [round(side * (FACE - .32 - 1.5), 3), 6.62, round(HOIST, 3)], "axis": [0., 0., 1.], "swing": 2.2, "cull": .01})
        pieces.append(piece)
    people, lamps = [], P.gallery_lamps()
    for side, name in ((-1, "W"), (1, "E")):
        face = -90. * side                      # looking into the court
        # the tower's top is the gatehouse towers' own
        top = KS + "Z3/Z3_A08_gate_tower_top/Z3_A08_gate_tower_top"
        pieces.append({"name": "Corner tower top " + name, "model": top, "skin": top, "at": [side * TOWER[0], TOWER[3] - .05, TOWER[1]], "yaw": 0., "cull": .02})
        for z in (PIERS[2], PIERS[3]):
            pieces.append({"name": "Banner", "model": KS + "Z3/Z3_B20_banner_lining/Z3_B20_banner_lining", "at": [round(side * (FACE - .1), 3), 4.1, round(z, 3)], "yaw": -face, "sway": True, "cull": .02})
        for x in (17.45, 25.4):
            pieces.append({"name": "Great banner", "model": KS + "Z3/Z3_B20_banner_gate/Z3_B20_banner_gate", "at": [side * x, -3.0, -.95 if x > 20 else -1.5], "yaw": 0., "sway": True, "cull": .02})
        calm, saddled = KS + "Z1/Z1_A04_calm_horse/Z1_A04_calm_horse_rigged", KS + "Z3/Z3_A01_saddled_horse/Z3_A01_saddled_horse"
        for i, bay in enumerate((0, 3, 4) if side < 0 else (0, 1, 4)):
            z = MID[bay]
            people.append({"model": calm, "skin": calm, "clip": "idle", "at": [round(side * (FACE + 1.95), 3), floor_at(z), round(z + (.35, -.3, .2)[i], 3)], "yaw": face, "time": round(1.7 * i + (.9 if side > 0 else 0.), 2)})
        people.append({"model": saddled + "_rigged", "skin": saddled, "clip": "idle", "at": [round(side * (FACE + 1.9), 3), .4, round(HOIST - .3, 3)], "yaw": face, "time": .6 + side * .5})
        z = MID[1 if side < 0 else 3]
        for what, d, y, k in (("Z3_A05_harness_stand", 2.7, 0., 1.), ("Z3_A04_tack_rack_beam", DEEPNESS - .12, 1.75, .86)):
            model = KS + "Z3/%s/%s" % (what, what)
            pieces.append({"name": what, "model": model, "skin": model, "at": [round(side * (FACE + d), 3), .4 + y, round(z, 3)], "yaw": face, "scale": [k], "cull": .02})
        who = KS + "Z3/" + ("Z3_A21_master_man_rigged/Z3_A21_master_man_rigged" if side < 0 else "Z3_A22_master_woman_rigged/Z3_A22_master_woman_rigged")
        people.append({"model": who, "skin": who, "clip": "idle", "at": [round(side * (FACE + .75), 3), .4, round(HOIST + 1.05, 3)], "yaw": face, "time": .4})
        for z in (PIERS[1], PIERS[4]):
            lamps.append({"at": [round(side * (FACE - .46), 3), 4.62, round(z, 3)], "range": 7., "light": .8, "flame": .2})
        lamps.append({"at": [round(side * (FACE + 2.4), 3), 2.9, round(HOIST, 3)], "range": 7., "light": .9, "flame": 0.})
    floor = {"pattern": "grid", "slab": [88., 88.], "joint": 0., "bevel": .012, "sink": .02, "stones": ["PR_KS_Floor_Z3GateFlags"],
             "raised": ["PawnRushCourts/Materials/PRC_RidingSand"], "grout": "PawnRushCourts/Materials/PRC_CastleStone",
             "curb": "PawnRushCourts/Materials/PRC_StableTimber", "pit": "PawnRushCourts/Materials/PRC_CastleStone", "uv": 1., "curbUv": 1., "curbLength": 2.4,
             "carpet": "PawnRushGardenConcept/Materials/GC_royal_blue", "carpetEdge": "PawnRushGardenConcept/Materials/GC_gold", "carpetHalf": 1.3, "carpetEdgeWidth": .16}
    bodies = K.sign_posts(.2, 5.3)
    # the yard under it can be walked: the mass and its towers are solid
    edge = FACE + OUT
    bodies.append({"name": "Court foundation", "min": [-edge, BED - .1, 0.], "max": [edge, -.5, 36.]})
    for side in (-1, 1):
        bodies.append({"name": "Court foundation wall", "min": [min(side * 8., side * edge), BED - .1, -.8], "max": [max(side * 8., side * edge), -.5, 0.]})
        x, z, r, top = side * TOWER[0], TOWER[1], TOWER[2], TOWER[3]
        for a, b in ((.98, .42), (.42, .98), (.75, .75)):
            bodies.append({"name": "Corner tower", "min": [round(x - r * a, 2), BED - .1, round(z - r * b, 2)], "max": [round(x + r * a, 2), top, round(z + r * b, 2)]})
    materials = [
        {"slot": "PRC_CastleTrim", "file": "PawnRushCourts/Materials/PRC_CastleStone", "tint": [1.03, 1.0, .97]},
        {"slot": "PRC_Bedding", "file": "PR_KS_Floor_AisleStraw"},
        {"slot": "PRC_CastleDeep", "file": "PawnRushCourts/Materials/PRC_CastleStone", "tint": [.80, .74, .66]},
        {"slot": "GC_gate_blue", "file": "PawnRushGardenConcept/Materials/GC_gate_blue", "tint": [1.15, .95, .78]},
        {"slot": "z3_flag_banner", "file": "PawnRushCourts/Materials/PRC_StableBanner"},
        {"slot": "z3_flag_gold", "file": "PawnRushCarriageYard/Materials/RCY_Gold"}]
    for i in range(1, 6):
        materials += [{"slot": "z3_flag_banner_%03d" % i, "file": "PawnRushCourts/Materials/PRC_StableBanner"}, {"slot": "z3_flag_gold_%03d" % i, "file": "PawnRushCarriageYard/Materials/RCY_Gold"}]
    return {"id": COURT, "place": "출정 마장", "indoor": False, "materials": materials, "pieces": pieces, "bodies": bodies, "lamps": lamps, "banners": [], "people": people,
            "pennant": {"at": [12., 14.05, 23.45], "width": 2.6, "height": 1.7}, "floor": floor, "signPost": {"model": MODEL, "part": "SignPost"}, "shade": P.SHADE, "skies": P.SKIES}


if __name__ == "__main__":
    kits = [build(0), build(1)]
    count = K.save_fbx("%s/%s/%s.fbx" % (K.OUT, COURT, COURT), kits, colours=False)
    print("  ".join("%s %d" % i for i in count.items()))
    K.save_layout(COURT, layout(list(kits[0].parts)))

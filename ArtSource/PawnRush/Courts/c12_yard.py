# R1178: the court at the end of 1-2 the royal carriage yard: "왕궁 마차 회차장", where the carriages turn before the palace.
#   python c12_yard.py
#
# Out of the yard's last gate the causeway goes on over the palace's moat. Its wheel tracks part left and right on a court
# between the two royal mews: coach houses and stalls under the palace's blue roofs, a clock turret on each. The palace stands
# over the far side, the same one as at the end of the garden, in the yard's own warm stone.
import math

import numpy as np

import court_kit as K
import palace_front as P
from court_kit import Frame, Hole, Side, facing

COURT = "C12_CarriageYard"
RCY = "PawnRushCarriageYard/Materials/"
YARD = "PawnRushCarriageYard/"
MODEL = "PawnRushCourts/%s/%s" % (COURT, COURT)
STYLE = P.Style(wall="RCY | Stone", trim="RCY | Marble", plinth="RCY | Shade", band="RCY | Marble", accent="RCY | Shade", roof="GC | gate blue",
                ridge="RCY | Gold", gold="RCY | Gold", wood="RCY | Walnut", iron="RCY | Iron", glass="GC | gate blue dark", dark="RCY | Oldiron",
                course=.92, block=1.5, r=.085, depth=.08, jitter=.022, puff=.32, tiles=7, lip=.05,
                field="RCY | Marble", cloth="GC | royal blue", candle="RCY | Marble", runner=("GC | royal blue", "GC | gold"), apron="RCY | Shade")
STONE, MARBLE, SHADE, FLAG, OAK, TIMBER, STRAW, SACK, ROPE, IRON, BRASS, WALNUT = ("RCY | " + n for n in (
    "Stone", "Marble", "Shade", "Flag", "Oak", "Timber", "Straw", "Sack", "Rope", "Iron", "Brass", "Walnut"))
WATER, BED = -4.6, -10.2                # the moat under the causeway (the yard's own walls go down to -10)
FACE_X, BACK_X = 22.09, 31.0            # the mews: its front on the mini-game's side wall, its back in the castle wall
BAYS = (2.95, 7.45, 11.95, 16.45, 20.95)
COACHES, STALL, LOFT = (0, 2, 4), 1, 3
EAVE, RIDGE = 7.15, 11.7


def cartwheel(q, c, axis, r, mat=WALNUT, tyre=IRON, hub=BRASS, spokes=10):
    """A wheel at c turning about `axis` (a unit vector along the ground)."""
    c, axis = np.asarray(c, float), np.asarray(axis, float)
    up = np.array([0, 1., 0])
    along = np.cross(axis, up)
    n = 20 if not q.low else 10
    a = np.arange(n) * 2 * math.pi / n
    ring = np.cos(a)[:, None] * along + np.sin(a)[:, None] * up
    for rad, half, mat_ in ((r, .05, tyre), (r - .06, .042, mat)):
        w = .035 if mat_ == tyre else .07
        out, inn = c + ring * rad, c + ring * (rad - w)
        for s in (-1, 1):
            q.grid(np.stack([inn + axis * half * s, out + axis * half * s]), mat_, out=axis * s, closed=True)
        for p, N in ((out, ring), (inn, -ring)):
            q.grid(np.stack([p - axis * half, p + axis * half]), mat_, N=np.stack([N, N]), closed=True)
    for i in range(spokes if not q.low else spokes // 2):
        t = 2 * math.pi * i / spokes * (1 if not q.low else 2)
        d = math.cos(t) * along + math.sin(t) * up
        q.tube([c + d * .08, c + d * (r - .1)], .026, mat, n=5)
    q.tube([c - axis * .12, c + axis * .12], .095, mat, n=10)
    q.tube([c - axis * .15, c + axis * .15], .05, hub, n=8)


def gate_leaves(q, F, u, half, high, w=-.34):
    """A pair of low plank leaves with a brace and iron straps, in an opening."""
    for s in (-1, 1):
        lo, hi = sorted((u + s * .02, u + s * (half - .03)))
        n = 6
        for i in range(n):
            a, b = lo + (hi - lo) * i / n, lo + (hi - lo) * (i + 1) / n
            q.cbox(F, a + .008, b - .008, .08, high - .1, w - .03, w + .03, WALNUT, .012, skip="b")
        for v in (.26, high - .3):
            q.cbox(F, lo, hi, v - .08, v + .08, w + .02, w + .085, WALNUT, .015, skip="b")
            q.cbox(F, lo, hi - .1 if s < 0 else hi, v - .03, v + .03, w + .08, w + .105, IRON, .01, skip="b")
            if not q.low:
                for k in range(4):
                    q.stud(F, lo + (hi - lo) * (k + .5) / 4, v, w + .105, .03, IRON)
        q.cbox(F, lo - .01, hi + .01, high - .12, high, w - .07, w + .09, WALNUT, .025, skip="")
        a, b = np.array(F.at(lo + .06, .34, w + .055)), np.array(F.at(hi - .06, high - .4, w + .055))
        if s > 0:
            a, b = np.array(F.at(hi - .06, .34, w + .055)), np.array(F.at(lo + .06, high - .4, w + .055))
        q.tube([a, b], .045, WALNUT, n=4)


def front(q, side):
    """The mews' face to the court: five coach arches, windows and loft doors over them, lanterns between."""
    s, S = STYLE, Side(q, side, FACE_X)
    F = S.F
    base, z1 = .95, 24.6
    with q.aside(40 + side):
        S.foot(s.wall)
    arches = [Hole(z, 1.55, 0., 2.55) for z in BAYS]
    lights = [Hole(z, .55, 5.3, 5.85) for i, z in enumerate(BAYS) if i in COACHES]
    q.ashlar(F, -.35, z1, base, EAVE - .3, s.wall, course=.86, block=1.35, depth=s.depth, r=s.r, jitter=s.jitter, holes=arches + lights, puff=s.puff)
    edge = -.35
    for z in BAYS + (z1 + 2.15,):
        a, b = edge, min(z1, z - 2.0)
        if b - a > .15:
            q.cbox(F, a, b, 0., base, -.25, .13, s.plinth, .09, skip="bd")
            q.cbox(F, a, b, base - .02, base + .2, -.25, .16, s.trim, .05, skip="b")
        edge = z + 2.0
    for h in arches:
        q.arch(F, h, .43, s.trim, n=11, front=.12, reveal=.85, r=.06, course=.64, key=.12, key_mat=s.gold)
    for h in lights:
        q.window(F, h, s.trim, s.glass, ring=.2, front=.12, deep=.35, bars=(1, 1), n=7)
    q.mould([(S.x(0), -.35), (S.x(0), z1)], [(0, 0), (.08, .03), (.17, .13), (.17, .22), (.1, .3), (0, .32)], s.trim, y=4.78, side=-side)
    # long and short stones at the free end, the eave's brackets and its board
    for i in range(7):
        w = (.95, .65)[i % 2]
        q.cbox(F, -.42, -.42 + w, base + .2 + i * .8, base + .2 + (i + 1) * .8, -.3, .15, s.trim, .07, skip="b")
    q.corbels(F, 0., z1 - .1, EAVE - .3, s.trim, step=.9, wide=.3, high=.5, out=.42)
    S.box(-.62, .3, EAVE - .32, EAVE - .02, -1., z1 + .2, s.trim, .05, skip="o")
    # the piers' lanterns, above anybody's head
    for i in range(4):
        z = (BAYS[i] + BAYS[i + 1]) / 2
        q.cbox(F, z - .12, z + .12, 3.15, 3.75, .06, .14, IRON, .02, skip="b")
        a = np.linspace(0, math.pi * .5, 6)
        q.tube(F.at(np.full(6, z), 3.2 + .36 * (1 - np.cos(a)), .12 + .42 * np.sin(a)), .035, IRON, n=6)
        q.lantern(F.at(z, 3.54, .54), .95, IRON, MARBLE)
    # loft doors with their hoists
    for i in (STALL, LOFT):
        loft(q, S, BAYS[i], i)


def loft(q, S, z, i):
    """A gabled loft door standing on the eave, a hoist beam out of its gable with a load of hay."""
    s, F, side = STYLE, S.F, S.side
    w, y0, y1, apex = 1.2, 4.95, 9.0, 10.5
    door = Hole(z, .68, 7.3, 8.25)
    q.ashlar(F.moved(w=.02), z - w, z + w, y0 + .2, y1, s.wall, course=.68, block=.9, depth=.07, r=.07, holes=[door], puff=.3)
    for a in (-1, 1):
        G = facing("n" if a > 0 else "s", z + a * w)
        lo, hi = sorted((S.x(-.02), S.x(3.6)))
        q.panel(G, lo, hi, EAVE - .4, y1, s.wall)
        for k in range(5):
            m = (.42, .3)[k % 2]
            u0, u1 = sorted((z + a * (w + .05), z + a * (w - m)))
            q.cbox(F, u0, u1, y0 + .25 + k * .8, y0 + .25 + (k + 1) * .8, -.2, .16, s.trim, .05, skip="b")
    q.arch(F.moved(w=.05), door, .24, s.trim, n=7, front=.12, reveal=.4, r=.035, course=.5)
    q.doors(F.moved(w=-.45), door, s.wood, s.iron, thick=.1, planks=3, straps=2)
    q.cbox(F, z - 1., z + 1., 7.08, 7.3, -.1, .32, s.trim, .04, skip="b")
    # the gable and its little roof across the big one's
    f = [F.at(z - w - .1, y1, .1), F.at(z + w + .1, y1, .1), F.at(z, apex, .1)]
    q.faces([f], s.wall, out=F.w)
    for a in (-1, 1):
        e0, e1 = F.at(z + a * (w + .35), y1 - .22, .42), F.at(z + a * (w + .35), y1 - .22, -4.2)
        r0, r1 = F.at(z, apex + .12, .42), F.at(z, apex + .12, -4.2)
        q.slope(e0, e1, r1, r0, s.roof, rows=5, lip=.05, under=s.trim)
        q.tube([F.at(z + a * (w + .34), y1 - .26, .4), F.at(z, apex + .1, .4)], .075, s.trim, n=5)
    q.tube([F.at(z, apex + .2, .46), F.at(z, apex + .2, -3.4)], .08, s.ridge, n=6)
    t = F.at(z, apex + .16, .4)
    q.finial(t[0], t[1], t[2], .85, s.gold, n=8)
    # the hoist
    q.cbox(F, z - .1, z + .1, 9.16, 9.4, -.3, 1.75, s.wood, .03)
    q.tube([F.at(z, 8.75, .12), F.at(z, 9.18, .95)], .06, s.wood, n=5)
    p = F.at(z, 0, 1.5)
    q.tube([(p[0] - .1, 9.02, p[2]), (p[0] + .1, 9.02, p[2])], .16, IRON, n=10)
    q.tube([(p[0], 9.18, p[2]), (p[0], 7.35 if i == LOFT else 7.7, p[2])], .022, ROPE, n=5)
    y = 6.45 if i == LOFT else 6.95
    if i == LOFT:
        q.box(p[0] - .48, p[0] + .48, y - .3, y + .32, p[2] - .62, p[2] + .62, STRAW, .12)
        for dz in (-.3, .3):
            q.box(p[0] - .5, p[0] + .5, y - .32, y + .34, p[2] + dz - .025, p[2] + dz + .025, ROPE, .01)
        for dz in (-.55, .55):
            q.tube([(p[0], y + .92, p[2]), (p[0], y + .3, p[2] + dz)], .02, ROPE, n=4)
    else:
        q.lathe(p[0], p[2], [(.02, -.42), (.3, -.38), (.4, -.12), (.38, .16), (.24, .4), (.08, .52), (.16, .66), (.02, .68)], SACK, y=y, n=12, crease=70)


def roof(q, side):
    """The mews' long roof: hipped over the moat, run into the palace's wall; a clock turret on its ridge."""
    s, S = STYLE, Side(q, side, FACE_X)
    d0, d1, dm = -.75, BACK_X - FACE_X + .1, (BACK_X - FACE_X - .65) / 2
    z0, z1, hip = -1.15, 24.75, 3.7
    A, B = (S.x(d0), EAVE - .02, z0), (S.x(d0), EAVE - .02, z1)
    C, D = (S.x(d1), EAVE - .02, z0), (S.x(d1), EAVE - .02, z1)
    R0, R1 = (S.x(dm), RIDGE, z0 + hip), (S.x(dm), RIDGE, z1)
    q.slope(A, B, R1, R0, s.roof, rows=9, lip=.055)
    q.slope(C, D, R1, R0, s.roof, rows=9, lip=.055)
    q.slope(A, C, R0, R0, s.roof, rows=9, lip=.055)
    q.faces([[A, B, D, C]], s.trim, out=(0, -1, 0))
    for a, b in ((A, R0), (C, R0), (R0, R1)):
        q.ridge(np.array(a) + (0, .05, 0), np.array(b) + (0, .05, 0), s.ridge, r=.1)
    q.finial(R0[0], RIDGE + .05, R0[2] - .02, 1.5, s.gold)
    # the turret: a square foot, a clock to the court, an open lantern with its bell, a blue cap
    x, z, h = S.x(dm), 11.95, .98
    y = RIDGE - 1.5
    for way, at, c in (("s", z - h, x), ("n", z + h, x), ("e", x + h, z), ("w", x - h, z)):
        G = facing(way, at)
        q.ashlar(G, c - h, c + h, y, y + 2.7, s.wall, course=.68, block=.95, depth=.05, r=.05, puff=.3)
        P.Front(q, s).rose(G, c, y + 2.0, .5)
    q.box(x - h - .16, x + h + .16, y + 2.68, y + 2.92, z - h - .16, z + h + .16, s.trim, .05)
    for a in (-1, 1):
        for b in (-1, 1):
            q.lathe(x + a * .72, z + b * .72, [(.16, 0), (.16, .1), (.1, .15), (.1, 1.1), (.16, 1.18), (.16, 1.3)], s.trim, y=y + 2.9, n=10)
    q.lathe(x, z, [(.4, .32), (.36, .42), (.26, .62), (.2, .9), (.08, 1.0), (.05, 1.25)], s.gold, y=y + 2.95, n=14)
    q.box(x - h - .1, x + h + .1, y + 4.18, y + 4.4, z - h - .1, z + h + .1, s.trim, .05)
    q.hip(x - h, x + h, z - h, z + h, y + 4.38, 2.5, s.roof, inset=h + .1, over=.16, rows=6, ridge=s.ridge, lip=.04)
    q.finial(x, y + 6.8, z, 1.5, s.gold)


def rooms(q, side):
    """Behind the arches: coaches between boarded walls, two horses in their stalls, a loft-man's store."""
    s, S = STYLE, Side(q, side, FACE_X)
    depth, ceil = 6.7, 4.55
    q.panel(facing("up", .0), *sorted((S.x(-.05), S.x(depth))), .3, 24., FLAG, cut=3.)
    q.panel(facing("down", ceil), *sorted((S.x(.2), S.x(depth))), .3, 24., TIMBER, cut=6.)
    q.ashlar(facing("w" if side > 0 else "e", S.x(depth)), .3, 24., 0., ceil, s.wall, course=.9, block=1.6, depth=.03, r=.04)
    walls = [.5] + [(BAYS[i] + BAYS[i + 1]) / 2 for i in range(4)] + [23.4]
    for z in walls:
        S.box(.6, depth, 0., ceil, z - .14, z + .14, s.wall, .03, skip="dtno")
        for way in ("s", "n"):
            G = facing(way, z - .14 if way == "s" else z + .14)
            lo, hi = sorted((S.x(.7), S.x(depth)))
            q.cbox(G, lo, hi, 0., 1.5, 0., .06, OAK, .02, skip="bdlr")
            q.cbox(G, lo, hi, 1.45, 1.6, 0., .11, WALNUT, .02, skip="blr")
    for z in np.arange(1.7, 23.6, 2.25):
        S.box(.3, depth, ceil - .34, ceil + .02, z - .13, z + .13, WALNUT, .03, skip="tno")
    for i in COACHES:
        z = BAYS[i]
        gate_leaves(q, S.F, z, 1.55, 1.25)
        for dz in (-.97, .97):
            for d in (3.25 - 1.17, 3.25 + 1.17):
                cartwheel(q, (S.x(d), .5, z + dz), (0, 0, 1.), .5)
        # harness on the back wall
        for dz in (-1.2, 1.2):
            S.box(depth - .12, depth, 2.5, 2.7, z + dz - .3, z + dz + .3, WALNUT, .02)
            a = np.linspace(math.pi * .12, math.pi * 1.88, 12)
            q.tube(np.stack([np.full(12, S.x(depth - .2)), 2.3 + .42 * np.cos(a) * -1 - .1, z + dz + .26 * np.sin(a)], -1), .05, "RCY | Leather", n=6)
    # the stalls
    z = BAYS[STALL]
    S.box(.9, depth, .0, 1.75, z - .06, z + .06, OAK, .03, skip="do")
    S.box(.85, depth, 1.72, 1.86, z - .1, z + .1, WALNUT, .03, skip="o")
    q.lathe(S.x(.82), z, [(.1, 0), (.1, 2.1), (.15, 2.14), (.15, 2.22), (.03, 2.3)], WALNUT, n=10)
    gate_leaves(q, S.F, z, 1.55, 1.3)
    q.panel(facing("up", .03), *sorted((S.x(.75), S.x(depth))), z - 2., z + 2., STRAW, cut=1.5)
    # the store
    z = BAYS[LOFT]
    gate_leaves(q, S.F, z, 1.55, 1.05)
    rng = np.random.default_rng(3 + side)
    for d, y, dz, turn in ((4.6, 0., -1.35, 0), (4.6, 0., -.05, 0), (4.6, 0., 1.25, 0), (4.7, .62, -.75, 0), (4.7, .62, .6, 0), (4.8, 1.24, -.1, 0), (3.3, 0., -1.5, 1)):
        a, b = (.95, .6) if turn else (.6, .95)
        S.box(d - a / 1.6, d + a / 1.6, y, y + .6, z + dz - b * .62, z + dz + b * .62, STRAW, .1, skip="d")
        for t in (-.25, .25):
            S.box(d - a / 1.6 - .012, d + a / 1.6 + .012, y, y + .612, z + dz + t - .02, z + dz + t + .02, ROPE, .008, skip="d")
    for d, dz, k in ((2.5, 1.2, 1.), (2.1, .55, .9), (2.95, .75, 1.05)):
        q.lathe(S.x(d), z + dz, [(.02, 0), (.32 * k, .03), (.42 * k, .3), (.36 * k, .62), (.16 * k, .84), (.22 * k, .98), (.02, 1.)], SACK, n=12, crease=70)
    cartwheel(q, (S.x(1.6), .56, z - 1.72), (0, .0, 1.), .54)
    cartwheel(q, (S.x(2.1), .56, z - 1.58), (0, .0, 1.), .54)


def back(q, side):
    """The castle wall behind the mews, from the yard's corner tower to the palace's."""
    s = STYLE
    a, b = np.array([side * 30.6, -20.6]), np.array([side * (BACK_X + .35), 25.])
    d = (b - a) / np.linalg.norm(b - a)
    L = np.linalg.norm(b - a)
    inward = np.array([-d[1], d[0]]) * side
    F = Frame((a[0], 0, a[1]), (d[0], 0, d[1]), (0, 1, 0), (inward[0], 0, inward[1]))
    top = 7.0
    cut = 20.
    q.ashlar(F, 0., cut, BED, top, s.wall, course=.92, block=1.6, depth=.07, r=.08, puff=.32)
    with q.aside(60 + side):                    # up to the mews' end, a hand further on
        q.ashlar(F, cut, cut + .42, BED, top, s.wall, course=.92, block=1.6, depth=.07, r=.08, puff=.32)
    q.cbox(F, 0., cut, BED, WATER + .75, -.2, .3, s.plinth, .12, skip="bdlr")
    B = Frame(F.at(0, 0, -1.3), F.u, F.v, -F.w)
    q.ashlar(B, 0., L, BED, top, s.wall, course=1.15, block=2.2, depth=.06, r=.08, puff=.3)
    for u in np.arange(6., L - 3., 9.):
        q.cbox(B, u - .8, u + .8, BED, 3.2, -.1, .75, s.trim, .12, skip="bd")
        q.cbox(B, u - .7, u + .7, 3.1, 4.4, -.1, .4, s.trim, .2, skip="bd")
    q.cbox(F, 0., L, top, top + .34, -1.42, .16, s.trim, .06, skip="lr")
    q.merlons(F, .4, L - .4, top + .34, s.wall, wide=1.3, gap=.85, high=1.15, thick=.75, r=.09, w1=.05)


def moat(q, side):
    """The water the causeway crosses, the court's foot in it with a water gate, and the railing along its edge."""
    s = STYLE
    lo, hi = sorted((side * 6.6, side * 31.6))
    q.panel(facing("up", WATER), lo, hi, -21.9, -.9, "GC | tier water", cut=1.4 if not q.low else 3.5)
    q.panel(facing("up", BED), lo, hi, -21.9, -.9, SHADE)
    F = facing("s", -.92)
    gate = Hole(side * 16.9, 1.7, BED, -3.5, rise=1.15)
    lo, hi = sorted((side * 6.6, side * (BACK_X + .2)))
    q.ashlar(F, lo, hi, BED, -.42, s.wall, course=.92, block=1.55, depth=.07, r=.08, puff=.32, holes=[gate])
    q.arch(F, gate, .5, s.trim, n=9, front=.16, reveal=1.6, r=.07, course=.8, key=.12, key_mat=s.gold)
    q.panel(facing("s", .6), gate.u - 1.7, gate.u + 1.7, BED, -2.3, s.dark)
    for i in range(7):
        u = gate.u + (i - 3) * .48
        q.tube([(u, BED + .2, -.5), (u, -2.3, -.5)], .045, IRON, n=6)
    for y in (-3.2, -4.):
        q.tube([(gate.u - 1.7, y, -.5), (gate.u + 1.7, y, -.5)], .045, IRON, n=6)
    # the batter at the water and buttresses
    q.cbox(F, lo, gate.u - 2.3, BED, WATER + .75, -.2, .32, s.plinth, .12, skip="bdlr")
    q.cbox(F, gate.u + 2.3, hi, BED, WATER + .75, -.2, .32, s.plinth, .12, skip="bdlr")
    for u in (12.6, 21.2, 26.):
        q.cbox(F, side * u - .65, side * u + .65, BED, -2.4, -.1, .6, s.trim, .1, skip="bd")
        q.cbox(F, side * u - .55, side * u + .55, -2.5, -1.5, -.1, .34, s.trim, .16, skip="bd")
    # the court's edge (in under its floor, which begins at z 0)
    q.cbox(F, lo, hi, -.44, -.02, -1.05, .2, s.trim, .06, skip="blr")
    a, b = sorted((side * 6.95, side * 21.9))
    q.balustrade((a, -.56), (b, -.56), -.02, s.trim, high=1.02, step=.46, pier=3.0)
    for i in range(6):
        x = side * (6.95 + 14.95 * i / 5)
        if i in (1, 4):
            q.lathe(x, -.56, [(.2, 0), (.2, .12), (.1, .2), (.075, .3), (.06, 1.55), (.1, 1.62), (.1, 1.7), (.05, 1.76)], IRON, y=1.1, n=10)
            q.lantern((x, 2.84, -.56), 1.25, IRON, MARBLE)
        else:
            q.lathe(x, -.56, [(.13, 0), (.09, .04), (.07, .08)], s.gold, y=1.12, n=10)
            q.ball(x, 1.37, -.56, .19, s.gold, n=12)


def gable(q, side):
    """The mews' end over the moat, seen from the causeway."""
    s = STYLE
    F = facing("s", -.35)
    lo, hi = sorted((side * 22.0, side * (BACK_X + .1)))
    c = side * 26.6
    big = Hole(c, 1.7, 1.5, 3.6)
    q.ashlar(F, lo, hi, 0., EAVE - .3, s.wall, course=.86, block=1.35, depth=s.depth, r=s.r, jitter=s.jitter, holes=[big], puff=s.puff)
    q.window(F, big, s.trim, s.glass, ring=.42, front=.14, deep=.4, bars=(3, 3), n=11)
    q.mould([(lo, -.35), (hi, -.35)], [(0, 0), (.08, .03), (.17, .13), (.17, .22), (.1, .3), (0, .32)], s.trim, y=.02, side=1)
    q.corbels(F, lo + .2, hi - .2, EAVE - .3, s.trim, step=.9, wide=.3, high=.5, out=.42)
    q.box(lo - .1, hi + .1, EAVE - .32, EAVE - .02, -1.05, 0., s.trim, .05, skip="f")
    # a horse-shoe over the light: the mews' sign
    a = np.linspace(-.72 * math.pi, .72 * math.pi, 15)
    q.tube(F.at(c + .4 * np.sin(a), 6.0 + .46 * np.cos(a), np.full(15, .16)), [.075 + .02 * math.cos(t) for t in a], s.gold, n=8)


def tracks(q):
    """Dark setts where the wheels run: off the causeway, round to both mews."""
    y, r0 = .016, 3.0
    for side in (-1, 1):
        for r, w in ((r0, .3), (r0 + 1.75, .3)):
            # the turn's middle is off the causeway's edge
            cx, cz = side * 7.0, -1.6
            a = np.linspace(math.pi, math.pi / 2, 17)
            pts = [(cx + side * r * math.cos(t), cz + r * math.sin(t)) for t in a]
            pts = [(pts[0][0], -21.6), (pts[0][0], -12.)] + pts + [(side * 14., pts[-1][1]), (side * 21.9, pts[-1][1])]
            pts = np.array(pts)
            d = K.norm(np.gradient(pts, axis=0))
            d[1] = (0, 1)
            m = np.stack([-d[:, 1], d[:, 0]], -1)
            A, B = pts - m * w / 2, pts + m * w / 2
            G = np.stack([np.stack([A[:, 0], np.full(len(A), y), A[:, 1]], -1), np.stack([B[:, 0], np.full(len(B), y), B[:, 1]], -1)])
            q.grid(G, SHADE, out=(0, 1, 0))


def sign_post(q):
    """An inn yard's sign: the board hangs from an arm between two walnut posts on stone feet, a coach lamp on each."""
    for x in (-2.9, 2.9):
        q.box(x - .3, x + .3, -3.9, -3.3, -.3, .3, STYLE.trim, .06, skip="d")
        q.box(x - .15, x + .15, -3.32, .78, -.15, .15, WALNUT, .04, skip="d")
        for y in (-2.9, .5):
            q.box(x - .175, x + .175, y - .06, y + .06, -.175, .175, IRON, .015)
        q.lantern((x, .78, 0.), .9, IRON, MARBLE)
    q.box(-2.78, 2.78, .3, .52, -.09, .09, WALNUT, .03)
    for a in (-1, 1):
        q.tube([(a * 2.75, -.35, 0), (a * 2.05, .33, 0)], .06, WALNUT, n=6)
        q.box(a * 1.9 - .03, a * 1.9 + .03, -.95, .34, -.03, .03, IRON, .01)


def build(lod):
    q = K.Kit(lod)
    P.Front(q, STYLE, foot=BED).build(outer=33.2, niches=((18.5,), ()))
    for side, name in ((-1, "W"), (1, "E")):
        q.ledges = [0., EAVE]
        q.part("Mews" + name)
        front(q, side)
        roof(q, side)
        gable(q, side)
        q.part("Rooms" + name)
        rooms(q, side)
        q.ledges = [WATER, 0.]
        q.part("Castle" + name)
        back(q, side)
        q.part("Moat" + name)
        moat(q, side)
    q.part("Tracks")
    tracks(q)
    q.ledges = [-3.9]
    q.part("SignPost")
    sign_post(q)
    return q


def layout(parts):
    pieces = []
    for p in parts:
        if p == "SignPost":
            continue
        piece = P.piece(MODEL, p)
        if p.startswith("Tracks"):
            piece["still"] = True
        pieces.append(piece)
    horses = []
    for side in (-1, 1):
        for i in COACHES:
            pieces.append({"name": "Royal coach", "model": YARD + "RcyCoach", "at": [side * (FACE_X + 3.25), 0., BAYS[i]], "yaw": -90. * side, "scale": [.9], "cull": .02})
        for k, dz in enumerate((-.95, .95)):
            horses.append({"at": [round(side * (FACE_X + 1.62), 3), .03, BAYS[STALL] + dz], "yaw": -90. * side, "coat": (k + (1 if side > 0 else 0)) % 3, "seed": k + (4 if side > 0 else 9)})
        pieces.append({"name": "Cargo raft", "model": YARD + "RcyCraneRaft", "pivot": [6.2, 0., 0.], "at": [side * 17.2, WATER + .02, -3.3], "yaw": 4. * side, "cull": .02})
        for dx, dz, k, turn in ((-1.9, 0., .5, 8.), (-.6, .1, .42, -14.), (1.7, -.05, .5, 3.)):
            pieces.append({"name": "Crate", "model": YARD + "RcyStackCrate", "at": [side * 17.2 + dx, WATER + .3, -3.3 + dz], "yaw": turn, "scale": [k], "cull": .02})
    floor = {"pattern": "running", "slab": [1.5, 1.0], "joint": .025, "bevel": .02, "sink": .025, "stones": [RCY + "RCY_Flag"],
             "border": RCY + "RCY_Shade", "borderWidth": .45, "grout": RCY + "RCY_Shade", "curb": RCY + "RCY_Marble", "pit": RCY + "RCY_Stone",
             "uv": 1., "curbUv": 1., "carpet": "PawnRushGardenConcept/Materials/GC_royal_blue", "carpetEdge": "PawnRushGardenConcept/Materials/GC_gold", "carpetHalf": 1.3, "carpetEdgeWidth": .16}
    posts = K.sign_posts(.18, 5.2)
    lamps = P.gallery_lamps()
    for side in (-1, 1):
        for i in range(4):
            z = (BAYS[i] + BAYS[i + 1]) / 2
            lamps.append({"at": [round(side * (FACE_X - .54), 2), 3.8, z], "range": 7., "light": 0., "flame": .2})
    return {"id": COURT, "place": "왕궁 마차 회차장", "indoor": False, "materials": [], "pieces": pieces, "bodies": posts, "lamps": lamps, "banners": [], "horses": horses,
            "pennant": {"at": [12., 14.05, 23.34], "width": 2.6, "height": 1.7}, "floor": floor, "signPost": {"model": MODEL, "part": "SignPost"}, "shade": P.SHADE, "skies": P.SKIES}


if __name__ == "__main__":
    kits = [build(0), build(1)]
    count = K.save_fbx("%s/%s/%s.fbx" % (K.OUT, COURT, COURT), kits, colours=False)
    print("  ".join("%s %d" % i for i in count.items()))
    K.save_layout(COURT, layout(list(kits[0].parts)))

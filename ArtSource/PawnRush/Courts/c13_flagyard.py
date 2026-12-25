# R1178: the court at the end of 1-3 the flag drill yard: "의장대 앞뜰", where the king's guard is drawn up before the palace.
#   python c13_flagyard.py
#
# Out of the reviewing stand's gateway the terrace opens onto the guard's forecourt. The yard's honey arcade goes on along
# both sides: behind its arches the guard's armoury (halberds, shields, drums, furled colours), a guard in every arch, the
# king's banners on its piers, and on its walk an avenue of masts with the king's standard. Over the far side stands the
# palace, in the yard's pale stone with honey trims. The court is the top of the same mass as the yard's terrace.
import math

import numpy as np

import court_kit as K
import palace_front as P
from court_kit import Frame, Hole, Side, facing

COURT = "C13_FlagYard"
MODEL = "PawnRushCourts/%s/%s" % (COURT, COURT)
STONE = "PRC | DrillStone"
HONEY = ("PRC | DrillHoneyWarm", "PRC | DrillHoney", "PRC | DrillHoneyDeep")
DEEP = "PRC | DrillHoneyDeep"
GOLD, OAK, WALNUT, TIMBER, IRON, DARK, BRASS, STRAW, ROPE, CREAM = ("RCY | " + n for n in (
    "Gold", "Oak", "Walnut", "Timber", "Iron", "Oldiron", "Brass", "Straw", "Rope", "Marble"))
NAVY = "GC | royal blue"
PAVING = "PR_KS_Floor_YardPaving"
STYLE = P.Style(wall=STONE, trim=HONEY, plinth=DEEP, band=GOLD, accent=DEEP, roof="GC | gate blue", ridge=GOLD, gold=GOLD, wood=WALNUT, iron=IRON,
                glass="GC | gate blue dark", dark=DARK, course=1., block=1.45, r=.075, depth=.075, jitter=.02, puff=.32, tiles=7, lip=.05,
                field=CREAM, cloth=NAVY, candle=CREAM, runner=(NAVY, "GC | gold"), apron=HONEY[1])
BED = -12.6                                    # the foot of the yard's own walls (its ground, 12 m under the exit)
FACE, DEEPNESS = 22.12, 6.4                    # the arcade's front on the mini-game's side wall, its back
PIERS = [.60 + 4.72 * i for i in range(6)]
MID = [(a + b) / 2 for a, b in zip(PIERS, PIERS[1:])]
END = 24.7                                     # the palace's curtain wall
TOP, WALK = 5.1, 5.62                          # the arcade's wall, the walk on it
MAST = 1.35                                    # the masts' line behind its front
STEP = PIERS[1]                                # behind this pier the room rises with the mini-game's own floor


def floor_at(z):
    return .4 if z > STEP else 0.


def coping(q, F, u0, u1, v0, v1, w0, w1, length=1.2, r=.11, mat=STONE):
    """The yard's rounded cap stones along a wall's top (FlagDrillYardStones)."""
    n = max(1, int(round((u1 - u0) / length)))
    w = .7 + .6 * q.rng.random(n)
    e = u0 + np.concatenate([[0], np.cumsum(w / w.sum())]) * (u1 - u0)
    for a, b in zip(e, e[1:]):
        q.cbox(F, a + .012, b - .012, v0, v1 + (q.rng.random() - .5) * .03, w0, w1, mat, r, skip="", puff=.3)


def big_wall(q, F, u0, u1, v0, v1, corners=(), holes=()):
    """The yard's outer walls: metre courses of pale stone, long and short rounded stones up the free corners."""
    q.ashlar(F, u0, u1, v0, v1, STONE, course=1., block=1.45, depth=.07, r=.075, jitter=.02, puff=.32, holes=holes)
    n = int(round(v1 - v0))
    for u in corners:
        s = 1 if abs(u - u0) < .01 else -1
        for i in range(n):
            a = (1.05, .65)[i % 2]
            lo, hi = sorted((u - s * .12, u + s * a))
            q.cbox(F, lo, hi, v0 + i * (v1 - v0) / n + .015, v0 + (i + 1) * (v1 - v0) / n - .015, -.3, .17, STONE, .1, skip="b", puff=.3)


def arcade(q, side):
    """The front to the court: piers of long and short honey stones, round arches, the coping and the balustrade of the walk."""
    S = Side(q, side, FACE)
    F = S.F
    z0, base = PIERS[0] - .95, .5
    S.foot(STONE)
    arches = [Hole(z, 1.62, 0., 2.35) for z in MID]
    q.ashlar(F, z0, END, base, TOP, HONEY, course=.657, block=1.05, depth=.07, r=.05, jitter=.02, holes=arches, puff=.3)
    edge = z0
    for z in MID + [END + 2.2]:
        a, b = edge, min(END, z - 1.62)
        if b - a > .1:
            q.cbox(F, a - (.02 if a > z0 else 0.), b + .02, 0., base + floor_at(b), -.97, .14, DEEP, .07, skip="d")
        edge = z + 1.62
    for h in arches:
        q.arch(F, h, .46, HONEY, n=11, front=.11, reveal=.95, r=.055, course=.62, key=.1, key_mat=STONE)
        q.arch(F.moved(w=-.95), h, .3, HONEY, n=9, front=.02, reveal=0., r=.03, course=.62, jamb=False)
    for i, z in enumerate(PIERS):
        for k in range(8):
            w, v = (.52, .40)[k % 2], base + k * (TOP - .55 - base) / 8
            q.cbox(F, z - w, z + w, v + .008, v + (TOP - .55 - base) / 8 - .008, -.1, .15, HONEY, .045, skip="b", puff=.25)
        q.cbox(F, z - .62, z + .62, TOP - .56, TOP - .28, -.1, .24, STONE, .06, skip="b")
    q.mould([(S.x(0), z0), (S.x(0), END)], [(0, 0), (.08, .03), (.16, .12), (.16, .2), (.1, .28), (0, .3)], STONE, y=TOP - .3, side=-side)
    coping(q, F, z0 - .1, END, TOP, WALK, -.7, .34)
    q.balustrade((S.x(.12), z0 + .2), (S.x(.12), END - .1), WALK - .02, HONEY, high=1.02, step=.45, pier=4.72 / 2, ends=(True, False))
    # a gold ball on the piers the masts do not stand behind
    for i in range(5):
        q.ball(S.x(.12), WALK + 1.32, MID[i] + .05, .17, GOLD, n=12)
    q.panel(facing("up", WALK - .03), *sorted((S.x(.5), S.x(DEEPNESS))), z0, END, PAVING)


def banners(q, side):
    """The rods and rings of the banners on the inner piers (their cloth is the layout's)."""
    S = Side(q, side, FACE)
    for z in PIERS[1:5]:
        q.tube([S.F.at(z - .62, 4.74, .3), S.F.at(z + .62, 4.74, .3)], .035, IRON, n=8)
        for a in (-1, 1):
            p = S.F.at(z + a * .66, 4.74, .3)
            q.ball(p[0], p[1], p[2], .07, GOLD, n=10)
            q.tube([S.F.at(z + a * .4, 4.74, .3), S.F.at(z + a * .4, 4.74, .1)], .025, IRON, n=6)


def masts(q, side):
    """An avenue of masts behind the balustrade, over the piers: a stone, an iron shoe, the yard's timber and bands, a gold top."""
    S = Side(q, side, FACE)
    for z in PIERS:
        x, y = S.x(MAST), WALK - .03
        q.box(x - .5, x + .5, y, y + .42, z - .5, z + .5, STONE, .07, skip="d")
        q.box(x - .38, x + .38, y + .40, y + .66, z - .38, z + .38, HONEY, .05, skip="d")
        q.lathe(x, z, [(.3, .64), (.3, .72), (.24, .78), (.22, 1.3), (.25, 1.34), (.25, 1.42), (.2, 1.46)], IRON, y=y, n=14)
        q.lathe(x, z, [(.185, 1.4), (.17, 5.), (.145, 8.6), (.125, 10.35)], TIMBER, y=y, n=12)
        for h, r in ((3.4, .19), (6.0, .175), (8.4, .16)):
            q.lathe(x, z, [(r - .02, h - .09), (r + .012, h - .08), (r + .012, h + .08), (r - .02, h + .09)], IRON, y=y, n=12)
        q.lathe(x, z, [(.12, 10.3), (.19, 10.34), (.2, 10.44), (.12, 10.5), (.08, 10.58)], IRON, y=y, n=12)
        q.ball(x, y + 10.78, z, .23, GOLD, n=14)
        q.lathe(x, z, [(.09, 10.94), (.05, 11.02), (.09, 11.1), (.02, 11.5)], GOLD, y=y, n=8)


def halberds(q, S, z0, z1, y0=0., n=7):
    """A row of halberds in a rack against the back wall."""
    d = DEEPNESS - .75
    for y in (y0 + .42, y0 + 1.62):
        S.box(d - .11, d + .11, y - .06, y + .06, z0, z1, OAK, .02)
    for z in (z0 + .08, z1 - .08):
        S.box(d - .3, d + .3, y0, y0 + .14, z - .09, z + .09, OAK, .03, skip="d")
        S.box(d - .07, d + .07, y0 + .1, y0 + 1.78, z - .07, z + .07, OAK, .025, skip="d")
    for i in range(n):
        z = z0 + .3 + (z1 - z0 - .6) * i / (n - 1)
        x, lean = S.x(d - .02), .02 * (-1) ** i
        q.tube([(x, y0 + .05, z - lean), (x, y0 + 2.62, z + lean)], .027, WALNUT, n=6)
        F = Frame((x, y0, z + lean), (0, 0, 1.), (0, 1., 0), (-S.side, 0, 0))
        spike = [(-.045, 2.6), (0, 3.12), (.045, 2.6)]
        axe = [(.02, 2.34), (.16, 2.22), (.27, 2.42), (.24, 2.68), (.1, 2.66), (.02, 2.56)]
        hook = [(-.02, 2.52), (-.2, 2.44), (-.02, 2.4)]
        for shape in (spike, axe, hook):
            for w, out in ((.012, 1), (-.012, -1)):
                q.faces([[F.at(u, v, w) for u, v in ([shape[0], shape[i], shape[i + 1]])] for i in range(1, len(shape) - 1)], "PRC | WindowSilver", out=F.w * out)
        q.lathe(x, z + lean, [(.035, 2.28), (.05, 2.3), (.05, 2.36), (.035, 2.4)], GOLD, y=y0, n=8)


def shield(q, F, u, v, k=1.):
    """The guard's shield on a wall: a gold rim, a navy field, a gold crown's band and boss."""
    out = [(-.5, .56), (-.5, 0), (-.4, -.34), (-.2, -.62), (0, -.76), (.2, -.62), (.4, -.34), (.5, 0), (.5, .56), (0, .64)]
    for scale, front, mat in ((1., .10, GOLD), (.86, .13, NAVY)):
        p = np.array(out) * k * scale + (u, v)
        T, B = F.at(p[:, 0], p[:, 1], front), F.at(p[:, 0], p[:, 1], 0.)
        mid, n = F.at(u, v, front + .06 * k), len(p)
        q.faces(np.array([[mid, T[i], T[(i + 1) % n]] for i in range(n)]), mat, out=F.w)
        if mat == GOLD:
            q.faces(np.array([[B[i], B[(i + 1) % n], T[(i + 1) % n], T[i]] for i in range(n)]), mat,
                    out=np.array([(p[i] + p[(i + 1) % n]) / 2 - (u, v) for i in range(n)]) @ np.stack([F.u, F.v]))
    q.stud(F, u, v + .02, .17, .11 * k, GOLD)
    q.cbox(F, u - .34 * k, u + .34 * k, v + .26 * k, v + .34 * k, .1, .18, GOLD, .015, skip="b")


def swords(q, F, u, v, k=1.):
    """Two crossed sabres."""
    for s in (-1, 1):
        a = np.linspace(0, 1, 6)
        path = [F.at(u + s * (-.62 + 1.24 * t) * k, v + (-.52 + 1.04 * t + .12 * math.sin(t * math.pi)) * k, .07 + .02 * s) for t in a]
        q.tube(path[1:], [.03, .03, .028, .022, .008], "PRC | WindowSilver", n=5)
        q.tube(path[:2], .032, WALNUT, n=6)
        q.ball(*path[0], .05, GOLD, n=8)
        q.ball(*path[1], .06, GOLD, n=8)


def drum(q, x, y, z, r=.42, h=.62):
    """A guard's drum: a navy shell with corded brass hoops, a pale skin."""
    q.lathe(x, z, [(r * .96, .06), (r * .96, h - .06)], NAVY, y=y, n=18)
    q.lathe(x, z, [(r * .2, .0), (r, .0), (r * 1.05, .03), (r * 1.05, .1), (r * .97, .12)], GOLD, y=y, n=18)
    q.lathe(x, z, [(r * .97, h - .12), (r * 1.05, h - .1), (r * 1.05, h - .02), (r * .98, h)], GOLD, y=y, n=18)
    q.lathe(x, z, [(r * .98, h - .005), (.01, h + .005)], CREAM, y=y, n=18)
    if q.low:
        return
    n = 9
    for i in range(n):
        for s in (0, .5):
            a, b = 2 * math.pi * (i + s) / n, 2 * math.pi * (i + s + .5) / n
            y0, y1 = (y + .1, y + h - .1) if s == 0 else (y + h - .1, y + .1)
            q.tube([(x + math.cos(a) * r, y0, z + math.sin(a) * r), (x + math.cos(b) * r, y1, z + math.sin(b) * r)], .012, ROPE, n=4)


def furled(q, S, z, y0=0., n=4):
    """The regiment's colours furled in a stand."""
    d = DEEPNESS - .8
    S.box(d - .3, d + .3, y0, y0 + .5, z - .85, z + .85, OAK, .04, skip="d")
    S.box(d - .34, d + .34, y0 + .46, y0 + .56, z - .9, z + .9, WALNUT, .03)
    for i in range(n):
        u = z - .6 + 1.2 * i / (n - 1)
        a, b = np.array([S.x(d - .05), y0 + .5, u]), np.array([S.x(d + .32), y0 + 3.4, u + (i - (n - 1) / 2) * .16])
        q.tube([a, b], .026, WALNUT, n=6)
        t = np.linspace(.36, .97, 7)
        q.tube([a + (b - a) * v for v in t], [.03, .08, .11, .12, .11, .08, .035], NAVY if i % 2 == 0 else CREAM, n=7)
        for v in (.47, .72):
            q.tube([a + (b - a) * (v - .01), a + (b - a) * (v + .01)], .125, GOLD, n=8)
        q.ball(*b, .06, GOLD, n=8)
        q.tube([b, b + (b - a) * .055], [.045, .004], GOLD, n=6)


def chest(q, S, d, z, y0=0., w=1.15):
    S.box(d - .34, d + .34, y0 + .06, y0 + .56, z - w / 2, z + w / 2, OAK, .03)
    S.box(d - .37, d + .37, y0 + .55, y0 + .74, z - w / 2 - .03, z + w / 2 + .03, OAK, .08)
    for u in (-w * .36, 0., w * .36):
        S.box(d - .385, d + .385, y0 + .04, y0 + .755, z + u - .035, z + u + .035, IRON, .012)
    S.box(d - .42, d - .36, y0 + .48, y0 + .64, z - .07, z + .07, GOLD, .015)


def armoury(q, side):
    """One long room behind the arches: a boarded floor, beams on corbels, the guard's things along its back wall."""
    S = Side(q, side, FACE)
    z0, back = PIERS[0] - .95, DEEPNESS
    for a, b in ((z0, STEP), (STEP, END)):
        q.panel(facing("up", floor_at(b) - .012), *sorted((S.x(-.3), S.x(back))), a, b, PAVING)
    q.cbox(facing("s", STEP - .2), *sorted((S.x(.9), S.x(back))), -.02, .4, -.3, .1, HONEY, .05, skip="bd")
    B = facing("w" if side > 0 else "e", S.x(back))
    q.ashlar(B, z0, END, 0., 4.75, STONE, course=.95, block=1.5, depth=.05, r=.06, puff=.3)
    q.cbox(B, z0, END, 0., .82, -.1, .12, DEEP, .05, skip="bdlr")
    for way, z in (("n", z0 + .45), ("s", END - .2)):               # before the blind arch of the end's outside; the palace's gold band runs behind the north one
        q.ashlar(facing(way, z), *sorted((S.x(.3), S.x(back))), 0., 4.75, STONE, course=.95, block=1.3, depth=.05, r=.06, puff=.3)
    q.panel(facing("down", 4.75), *sorted((S.x(.2), S.x(back))), z0, END, OAK, cut=6.)
    for i, z in enumerate(sorted(PIERS + MID)):
        S.box(.3, back, 4.36, 4.78, z - .17, z + .17, WALNUT, .035, skip="tno")
        if z in PIERS:
            q.corbel(B, z, 4.36, .4, .55, .5, HONEY)
            q.cbox(B, z - .36, z + .36, 0., 3.82, -.1, .16, HONEY, .05, skip="bd")
    # bay by bay
    order = (0, 1, 2, 3, 4) if side < 0 else (3, 2, 4, 1, 0)
    for bay, what in zip(MID, order):
        y = floor_at(bay)
        if what in (0, 3):
            halberds(q, S, bay - 1.35, bay + 1.35, y)
            if what == 0:
                chest(q, S, back - 1.9, bay + .9, y)
        elif what == 1:
            for d, up, z in ((1.1, 0., -.95), (1.05, 0., .05), (1.1, 0., 1.05), (1.05, .64, -.45), (1.05, .64, .55)):
                drum(q, S.x(back - d), y + up, bay + z)
            shield(q, B.moved(w=.07), bay - .95, y + 2.7, .9)
            shield(q, B.moved(w=.07), bay + .95, y + 2.7, .9)
        elif what == 2:
            for u in (-1.05, 0., 1.05):
                shield(q, B.moved(w=.07), bay + u, y + (2.5 if u else 2.7), 1.05)
            for u in (-.53, .53):
                swords(q, B.moved(w=.08), bay + u, y + 1.4, .8)
            S.box(back - .85, back - .25, y + .44, y + .54, bay - 1.5, bay + 1.5, OAK, .03)
            for u in (-1.3, 1.3):
                S.box(back - .78, back - .32, y, y + .46, bay + u - .06, bay + u + .06, OAK, .03, skip="d")
        else:
            furled(q, S, bay, y)
            chest(q, S, back - 2.1, bay - 1.1, y)
            drum(q, S.x(back - 1.9), y, bay + 1.15)
    # a lantern in every bay
    for z in MID:
        q.tube([(S.x(2.6), 4.4, z), (S.x(2.6), 3.86, z)], .018, IRON, n=5)
        q.lantern((S.x(2.6), 3.12, z), 1.0, IRON, CREAM)


def mass(q, side):
    """What the court stands on: the yard's terrace wall goes on round it, twelve metres down to the yard's own ground."""
    s = STYLE
    S = Side(q, side, FACE)
    out = S.x(DEEPNESS + .55)
    # toward the yard: from the terrace's side out to the corner
    F = facing("s", -.93)
    lo, hi = sorted((side * 12.05, out))
    big_wall(q, F, lo, hi, BED, -.42, corners=(out,))
    q.cbox(F, lo, hi, BED, BED + .8, -.2, .34, STONE, .12, skip="bdlr")
    n = 3
    for i in range(n):
        x = side * (14.6 + 4.7 * i)
        q.cbox(F, x - .62, x + .62, BED, -3.2, -.1, .62, STONE, .12, skip="bd")
        q.cbox(F, x - .5, x + .5, -3.3, -2.3, -.1, .34, STONE, .2, skip="bd")
    coping(q, F, *sorted((side * 12.18, out + side * .1)), -.45, -.03, -.98, .12)
    q.balustrade(*[(x, -.5) for x in sorted((side * 12.35, side * 21.85))], -.05, HONEY, high=1.06, step=.45, pier=2.37, ball=GOLD)
    # the outer side
    G = facing("e" if side > 0 else "w", out)
    z0, z1 = -.93, 25.
    q.ashlar(G, z0, z1, BED, TOP - .1, STONE, course=1., block=1.5, depth=.07, r=.075, puff=.32)
    q.cbox(G, z0, z1, BED, BED + .8, -.2, .34, STONE, .12, skip="bdlr")
    for z in PIERS[1:]:
        q.cbox(G, z - .6, z + .6, BED, .6, -.1, .6, STONE, .12, skip="bd")
        q.cbox(G, z - .48, z + .48, .5, 1.6, -.1, .32, STONE, .2, skip="bd")
    coping(q, G, z0 - .1, z1, TOP - .1, WALK + .5, -.75, .22)
    q.panel(facing("w" if side > 0 else "e", S.x(DEEPNESS - .15)), z0, z1, WALK - .1, WALK + .45, STONE)


def end(q, side):
    """The arcade's end over the terrace, seen from the yard: a blind arch with the king's arms, and the corner's turret."""
    s = STYLE
    S = Side(q, side, FACE)
    z = PIERS[0] - .95
    F = facing("s", z)
    lo, hi = sorted((S.x(-.14), S.x(DEEPNESS + .55)))
    c = (lo + hi) / 2 - side * .35
    h = Hole(c, 1.45, .9, 2.75)
    q.ashlar(F, lo, hi, -.45, TOP, HONEY, course=.66, block=1.1, depth=.07, r=.05, jitter=.02, holes=[h], puff=.3)
    q.panel(facing("n", z + .02), *sorted((S.x(-.14), S.x(.03))), -.45, TOP, HONEY[1])      # (where it stands out past the arcade's front: its back to the court)
    q.arch(F, h, .46, HONEY, n=11, front=.12, reveal=.4, r=.055, course=.62, key=.12, key_mat=STONE)
    I = F.moved(w=-.4)
    curve = h.curve(9)
    poly = np.vstack([[(c - 1.45, .9)], curve, [(c + 1.45, .9)]])
    p = I.at(poly[:, 0], poly[:, 1])
    q.faces(np.array([[I.at(c, 2.4), p[i], p[(i + 1) % len(p)]] for i in range(len(p))]), NAVY, out=F.w)
    P.Front(q, s).crest(I.moved(w=-.05), c, 2.55, 1.25)
    q.cbox(F, c - 2.0, c + 2.0, .66, .92, -.42, .2, STONE, .05, skip="b")
    q.mould([(lo, z), (hi, z)], [(0, 0), (.08, .03), (.16, .12), (.16, .2), (.1, .28), (0, .3)], STONE, y=TOP - .3, side=1)
    coping(q, F, lo - .06, hi, TOP, WALK, -.7, .3)
    q.balustrade(*[(x, z + .32) for x in sorted((S.x(.12), S.x(DEEPNESS - 1.2)))], WALK - .02, HONEY, high=1.02, step=.45, pier=1.8, ends=(side < 0, side > 0))
    # the turret on the outer corner
    x, y = S.x(DEEPNESS + .1), -.45
    f = P.Front(q, s)
    f.tower(x, y, 1.45, 1.0, 7.3, 4.6, plinth=False, windows=[(270 - 30 * side, 3.4, .28, 1.3)], n=8, head=1.55, flare=.32)
    q.lathe(x, y, [(.05, -1.6), (.55, -1.0), (1.2, .1), (1.52, .62), (1.62, .7), (1.62, .95), (1.45, 1.02)], HONEY, n=18)


def sign_post(q):
    """The name board between two of the yard's masts: iron-shod timber on honey stones, a gold ball on each."""
    for x in (-2.9, 2.9):
        q.box(x - .32, x + .32, -3.9, -3.5, -.32, .32, STONE, .06, skip="d")
        q.box(x - .25, x + .25, -3.52, -3.3, -.25, .25, HONEY, .04, skip="d")
        q.lathe(x, 0., [(.2, -3.32), (.2, -3.2), (.165, -3.14), (.16, -2.8), (.18, -2.77), (.18, -2.7), (.14, -2.67)], IRON, n=12)
        q.lathe(x, 0., [(.135, -2.8), (.115, .95)], TIMBER, n=12)
        for y in (-1.2, .3):
            q.lathe(x, 0., [(.12, y - .06), (.145, y - .055), (.145, y + .055), (.12, y + .06)], IRON, n=12)
        q.lathe(x, 0., [(.11, .92), (.16, .95), (.16, 1.03), (.07, 1.08)], IRON, n=12)
        q.ball(x, 1.24, 0., .19, GOLD, n=12)
    for y in (.42, -.36):
        q.tube([(-2.8, y, .03), (2.8, y, .03)], .035, IRON, n=6)
    for x in (-1.9, 1.9):
        q.box(x - .03, x + .03, -.95, -.34, -.03, .03, IRON, .01)


def build(lod):
    q = K.Kit(lod)
    q.own = {STONE, *HONEY}
    P.Front(q, STYLE, foot=BED).build(outer=32.2, niches=((18.5,), ()))
    for side, name in ((-1, "W"), (1, "E")):
        q.ledges = [0., WALK]
        q.part("Arcade" + name)
        arcade(q, side)
        banners(q, side)
        q.part("Masts" + name)
        masts(q, side)
        q.ledges = [0.]
        q.part("Armoury" + name)
        armoury(q, side)
        q.ledges = [BED, 0.]
        q.part("Mass" + name)
        mass(q, side)
        q.part("End" + name)
        end(q, side)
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
        pieces.append(piece)
    guard = "FlagDrillYard/Models/Z3/Z3_A01_royal_guard/Z3_A01_royal_guard"
    cloth = "PawnRushCourts/Materials/"
    people, hung, flags, lamps = [], [], [], P.gallery_lamps()
    for side in (-1, 1):
        face = -90. * side                      # looking into the court
        for i, z in enumerate(MID):
            people.append({"model": guard + "_rigged", "skin": guard, "clip": "attention_idle", "at": [round(side * (FACE + .62), 3), floor_at(z), round(z, 3)], "yaw": face, "time": round(.37 * i + (1.1 if side > 0 else 0.), 2)})
            lamps.append({"at": [round(side * (FACE + 2.6), 3), 3.38, round(z, 3)], "range": 7., "light": .9 if i % 2 == 0 else 0., "flame": .2})
        for z in PIERS[1:5]:
            hung.append({"at": [round(side * (FACE - .31), 3), 4.72, round(z, 3)], "yaw": face, "width": .98, "height": 2.2, "fabric": cloth + "PRC_KingsBanner"})
        for z in PIERS:
            flags.append({"at": [round(side * (FACE + MAST) + .16, 3), 15.75, round(z, 3)], "yaw": 0., "length": 3.7, "height": 2.3, "fabric": cloth + "PRC_KingsStandard"})
    floor = {"pattern": "grid", "slab": [88., 88.], "joint": 0., "bevel": .012, "sink": .02, "stones": [PAVING],
             "border": cloth + "PRC_DrillHoney", "borderWidth": .5, "grout": cloth + "PRC_DrillHoneyDeep", "curb": cloth + "PRC_DrillHoney", "pit": cloth + "PRC_DrillStone",
             "uv": 1., "curbUv": 1., "carpet": "PawnRushGardenConcept/Materials/GC_royal_blue", "carpetEdge": "PawnRushGardenConcept/Materials/GC_gold", "carpetHalf": 1.3, "carpetEdgeWidth": .16}
    posts = K.sign_posts(.18, 5.3)
    return {"id": COURT, "place": "의장대 앞뜰", "indoor": False, "opens": ["Label 사열대 뒤 → 출구"], "materials": [], "pieces": pieces, "bodies": posts, "lamps": lamps, "banners": hung, "flags": flags, "people": people,
            "blinds": [{"under": "Content", "min": [-12.6, -12.6, 0.], "max": [12.6, -.02, 1.]}],
            "pennant": {"at": [12., 14.05, 23.45], "width": 2.6, "height": 1.7}, "floor": floor, "signPost": {"model": MODEL, "part": "SignPost"}, "shade": P.SHADE, "skies": P.SKIES}


if __name__ == "__main__":
    kits = [build(0), build(1)]
    count = K.save_fbx("%s/%s/%s.fbx" % (K.OUT, COURT, COURT), kits, colours=False)
    print("  ".join("%s %d" % i for i in count.items()))
    K.save_layout(COURT, layout(list(kits[0].parts)))

"""rm_orang_acts.py - what the orangutan does at home, all over and silly, and its silly ways back there (R1121, 12-22).

The user: "평소에 가만히 있는게 아니라 제자리에서 다리 손 몸 웃기게 움직이면서", "갈때도 웃기게 되돌아가게", "손가락 움직임도 다 계산해서 자연스럽게 해".
Every move starts and ends in R (rm_orang_moves.py), the ways back 2.6 m behind where they start. See there for the axes.
"""
import math

from rm_orang_move import BASE, ELBOW, Move, flat
from rm_orang_moves import (ARR_BODY, ARR_ELBOW, ARR_ELBOW_R, ARR_FIST, ARR_FOOT, GAP, HOME_R, NEAR, R_FIST, R_FOOT, STAND_R, knuckle, offer, rest, stand)
from rm_orang_rig import SIDES, smooth5

FAR = HOME_R - STAND_R


def begin(rig, name, T, R0=HOME_R):
    m = Move(rig, name, T, R0=R0)
    rest(m)
    return m


def up(m, t=.50, **kv):
    """Off its fists: down a little first, then up onto its two feet."""
    m.k(.15, pu=1.40, pb=23, sb=15, hb=8)
    m.k(t, **dict(dict(pu=1.66, pb=2, sb=1, hb=-4, pf=-.10), **kv))


def down(m, d=.62, first="l", feet=""):
    """Back onto its fists by the end, giving a little as they land. feet: the ones that have to step back to where they stand."""
    T = m.T
    for n, s in enumerate(feet):
        m.foot(s, T - d - .04 + .30 * n, .30, *R_FOOT, h=.16)
    a, b = (first, "r" if first == "l" else "l")
    knuckle(m, a, T - d - .12, d - .06, *R_FIST[a], at=T, via=(.10, .20, .12))
    knuckle(m, b, T - d, d - .06, *R_FIST[b], at=T, via=(.10, .20, .12))
    m.k(T - .17, pu=1.42, pb=22, sb=16, hb=9, pf=-.10, pl=0, pr=0, pt=0, sl=0, st=0)


def step(m, s, t, d, o=None, f=None, h=.26, **kw):
    m.foot(s, t, d, R_FOOT[0] if o is None else o, R_FOOT[1] if f is None else f, h=h, **kw)


# ------------------------------------------------------------------------------------------------ at home

def breathe(rig):
    """Between two acts: breathes, shifts its weight, looks left and right, drums a finger."""
    m = begin(rig, "Rest", 3.0)
    m.k(.55, pu=1.49, sb=14, pr=-.07, pl=-2)
    m.k(1.15, pu=1.54, sb=10, ht=-26, hb=2, hl=-5)
    m.k(1.60, pu=1.50, sb=13, pr=.07, pl=2, ht=-22)
    m.k(2.15, pu=1.54, sb=10, ht=24, hb=3, hl=6)
    m.k(2.60, pu=1.50, sb=13, ht=8, pr=.02, pl=0)
    k, n = flat(rig, "r", -.22, 1)
    m.hand("r", .12, .70, "W", (.60, 2.05, 0), k, n, ref="flat", via=(0, .05, .34))
    m.fing("r", .20, "relax", d=.28)
    m.fing("r", .52, "flat", d=.28)
    m.ripple("r", .96, "tap", "flat", step=.09, d=.11, hold=.08, rounds=3, every=.40)
    knuckle(m, "r", 2.12, .70, *R_FIST["r"], via=(0, .05, .34))
    return m


def drum(rig):
    """Up on two feet, both fists drumming its chest, stamping; fists up; down."""
    m = begin(rig, "Drum", 4.1)
    up(m, .50, pu=1.66, pb=-3, sb=-4, hb=-10)
    t0, beat, n = .72, .165, 8
    for s, off in (("l", 0), ("r", beat)):
        gap = [(0, 1.3), (t0 + off - beat, 1.3)]                          # of the palm: its folded fingers lie between
        for q in range(n // 2):
            t = t0 + off + q * 2 * beat
            gap += [(t, .84), (t + .035, .84), (t + beat, 1.3 if q < n // 2 - 1 else 1.0)]
        m.hand(s, .04, .66, "C", (1.75, .80, -.15), (-.82, .42, .38), (-.45, -.89, 0), ref="palm", touch="body", gap=gap, via=(.15, .40, 0))
        m.fing(s, .10, "relax", d=.2)
        m.fing(s, .30, "fist", d=.3)
    for q in range(n):
        t, z = t0 + q * beat, 1 if q % 2 else -1
        m.k(t, pu=1.62, pl=3.5 * z, sl=-5 * z, hl=4 * z, ht=7 * z, sb=-1)
        m.k(t + beat * .5, pu=1.68, sb=-6)
    for q, s in enumerate("rlrl"):
        step(m, s, t0 + (q * 2 + .1) * beat, 1.8 * beat, o=.98, h=.36)
    a = t0 + n * beat + .02
    m.k(a + .16, pu=1.50, pb=6, sb=6, hb=6, pl=0, sl=0, hl=0, ht=0)
    m.k(a + .62, pu=1.71, pb=-8, sb=-10, hb=-22)
    for n_, s in enumerate(SIDES):
        m.hand(s, a - .02 + .04 * n_, .76, "S", (.02, .60, 1.62), (0, .12, .99), (-.92, .38, 0), via=(.05, .60, 0))
        m.elbow(s, 0, ELBOW).elbow(s, .55, (.60, -.70, -.40)).elbow(s, a, (.60, -.70, -.40)).elbow(s, a + .5, (.5, .86, .1))
        m.elbow(s, 3.1, (.5, .86, .1)).elbow(s, 3.8, ELBOW)
    for q in range(4):
        m.k(a + .70 + q * .10, st=5 if q % 2 else -5, hl=3 if q % 2 else -3)
    m.k(a + 1.14, st=0, hl=0, pu=1.70, pb=-8, sb=-9, hb=-20)
    down(m, .88, feet="rl")
    return m


def disco(rig):
    """One hand on its hip, the other pointing up and across, the hips on the beat; then at whoever is watching."""
    m = begin(rig, "Disco", 5.5)
    up(m, .52)
    m.hand("l", .06, .58, "P", (1.26, .30, .62), (-.62, .55, -.55), (-.62, -.75, .10), via=(.12, .25, 0))
    m.elbow("l", 0, ELBOW).elbow("l", .5, (.40, -.90, .15)).elbow("l", 4.8, (.40, -.90, .15)).elbow("l", 5.4, ELBOW)
    m.fing("l", .10, "relax", d=.2)
    m.fing("l", .42, "cup", d=.15)
    m.elbow("r", 0, ELBOW).elbow("r", .5, (.45, .85, -.25)).elbow("r", 4.8, (.45, .30, -.80)).elbow("r", 5.4, ELBOW)
    m.fing("r", .06, "relax", d=.2)
    m.fing("r", .40, "point", d=.22)
    t, half = .08, .68
    high = ((.12, .90, 1.55), (.12, .24, .963), (-.50, .84, -.15))
    low = ((-1.15, 1.60, -1.20), (-.62, .50, -.60), (-.35, -.80, -.30))
    for q in range(5):
        a = t + q * half
        pos, k, n = high if q % 2 == 0 else low
        m.hand("r", a if q else .02, half - .04 if q else half + .02, "S", pos, k, n, via=(.10, .55, 0) if q else (-.10, .55, .1))
        z = 1 if q % 2 == 0 else -1
        m.k(a + half - .08, pr=.13 * z, pl=-7 * z, pt=11 * z, st=10 * z, sl=6 * z, ht=26 * z, hb=-16 if z > 0 else 14, pu=1.66 if z > 0 else 1.52,
            kl=26 + (14 if z > 0 else 0), kr=26 + (14 if z < 0 else 0))
        step(m, "l" if z > 0 else "r", a + .14, half - .26, o=1.02, h=.20)
    b = t + 5 * half
    m.hand("r", b, .50, "S", (.0, 2.05, .12), (-.04, 1, .02), (-1, 0, .25), via=(.05, .15, .55))
    m.k(b + .46, pr=0, pl=0, pt=-8, st=-10, sl=0, ht=0, hb=4, pu=1.60, pb=7, sb=6, kl=26, kr=26)
    m.k(b + .66, hb=15)
    m.k(b + .84, hb=-3)
    m.k(b + 1.02, hb=13)
    m.k(b + 1.20, hb=0, pu=1.62)
    for q in range(2):                                                  # you, and you
        m.fing("r", b + .54 + q * .30, "claw", d=.13, only="index", amount=.75)
        m.fing("r", b + .69 + q * .30, "point", d=.14, only="index")
    down(m, .76, first="r", feet="lr")
    return m


def hula(rig):
    """Both hands waving to one side and the other, one up, one low, the fingers one after the other, the hips the other way."""
    m = begin(rig, "Hula", 5.4)
    up(m, .50)
    half, t = .72, .14
    for q in range(6):
        a, z = t + q * half, 1 if q % 2 == 0 else -1
        early = .08 if q == 0 else 0.0                    # (the first from the floor: sooner)
        for s in SIDES:
            own = z if s == "r" else -z                  # the hand on the side they go to is up, the other low and across
            wave = .18 if q % 4 < 2 else -.12
            if own > 0:
                m.hand(s, a - early, half - .02 + early, "S", (.10, 1.40, .45 + wave), (.08, .55, .83), (0, .83, -.55), via=(.05, .45, .10))
            else:
                m.hand(s, a - early, half - .02 + early, "S", (-1.05, 2.00, -.95 + wave), (-.42, .74, .52), (0, .57, -.82), via=(0, .40, -.30))
            m.ripple(s, a + (.10 if q else .18), "claw", "open", step=.085, d=.19, hold=.06)
        m.k(a + half * .5, pu=1.55)
        m.k(a + half - .04, pr=-.17 * z, pl=9 * z, sl=-12 * z, pt=-10 * z, st=14 * z, ht=22 * z, hl=8 * z, hb=-4, pu=1.65,
            kl=26 + (16 if z < 0 else 0), kr=26 + (16 if z > 0 else 0))
        step(m, "l" if z < 0 else "r", a + .14, half - .22, o=1.0, h=.16)
    down(m, .80, feet="rl")
    return m


def sit(rig):
    """Plumps down on its bottom, claps and kicks its legs, then tips forward onto its fists."""
    m = begin(rig, "Sit", 5.0)
    m.k(.14, pu=1.44, pb=20)
    m.k(.42, pu=1.06, pb=6, sb=14, pf=-.46, hb=5, gnd=0)
    m.k(.74, pu=.22, pb=-15, sb=17, pf=-.62, hb=4, gnd=1)
    m.k(.88, pu=.20, sb=22, hb=12, gnd=1)
    m.k(1.02, pu=.24, sb=12, hb=0, gnd=1, kl=34, kr=34)
    for n, s in enumerate(SIDES):
        m.foot(s, .16 + .05 * n, .64, .80, .95, .10, p=-42, h=.24)
        for q in range(5 - n):                           # the last kick is over before the foot goes back to where it stands
            a = 1.00 + .29 * (2 * q + n)
            m.foot(s, a, .20, .78, .98, .72, p=-34, h=0, peel=0, land=0)
            m.foot(s, a + .22, .20, .82, 1.02, .12, p=-46, h=0, peel=0, land=0)
        opened, shut = 1.14, .74
        keys = [(0, 1.30), (.60, 1.30), (.88, opened)]
        for q in range(9):
            c = 1.02 + q * .29
            keys += [(c, shut), (c + .145, opened)]
        keys.append((3.7, opened))
        z = [(o, 1.95, -.66 if _t < 1.1 else -1.0) for _t, o in keys]
        m.hand(s, .15, .66, "C", [(t, p) for (t, _o), p in zip(keys, z)], (-.02, .74, .67), (-1, .05, .05), via=(.10, .25, .50))
        m.fing(s, .19, "relax", d=.25)
        m.fing(s, .70, "flat", d=.22)
    for q in range(9):
        c = 1.02 + q * .29
        m.k(c, hb=5, sb=13, sl=3 if q % 2 else -3, hl=5 if q % 2 else -5, gnd=1)
        m.k(c + .145, hb=-3, sb=9, gnd=1)
    m.k(3.72, gnd=1, pu=.24, pb=-20, sb=8, hb=-4, sl=0, hl=0)
    m.k(4.12, gnd=0, pu=.86, pb=8, sb=24, pf=-.40, hb=8)
    m.k(4.44, gnd=0, pu=1.24, pb=30, sb=24, pf=-.18, hb=12, kl=30, kr=30)
    m.k(4.74, pu=1.46, pb=22, sb=15, hb=8)
    for n, s in enumerate(SIDES):
        m.foot(s, 3.64 + .08 * n, .60, *R_FOOT, h=.22)
        knuckle(m, s, 3.66 + .06 * n, .70, *R_FIST[s], via=(.08, .15, .60))
    return m


ASIDE = .30


def onback(rig):
    """Rolls onto its back, takes hold of its feet and rocks from side to side; rocks up again."""
    m = begin(rig, "Roll", 6.2)
    m.k(.14, pu=1.42, pb=20)
    m.k(.45, pu=1.00, pb=-4, sb=22, pf=-.52, hb=8, gnd=0)
    m.k(.78, pu=.22, pb=-26, sb=30, pf=-.60, hb=2, gnd=1)
    m.k(1.18, pu=.60, pb=-74, sb=34, hb=-26, pf=-.52, gnd=1, kl=40, kr=40)
    m.k(1.48, pu=.68, pb=-80, sb=26, hb=-40, gnd=1)
    for n, s in enumerate(SIDES):
        m.foot(s, .16 + .04 * n, .62, .86, .95, .10, p=-40, h=.22)
        m.foot(s, .82 + .04 * n, .58, 0, 0, path=[(0, (.84, 1.40, .10)), (1.7, (.84, 1.40, .10)), (2.2, (.86, 1.46 if n else 1.26, .08)), (2.8, (.86, 1.26 if n else 1.46, .08)),
                                       (3.4, (.86, 1.46 if n else 1.26, .08)), (4.0, (.86, 1.26 if n else 1.46, .08)), (4.4, (.84, 1.40, .10))],
               p=-78, space="P", h=0, peel=0, land=0, yaw_=10)
        m.hand(s, .16, .80, "C", (1.12, 1.65, -.60), (.05, .6, .75), (-.7, .1, -.3), via=(.10, .2, 0))
        m.fing(s, .22, "relax", d=.3)
        # over its toes onto the soles
        m.hand(s, .90, .68, "F", (.05, .35, -.62), (-.10, -.82, -.55), (-.05, -.50, .86), ref="palm", touch="foot", gap=[(0, .4), (1.58, .02)], via=(.08, 0, .60))
        m.fing(s, 1.06, "open", d=.26)
        m.fing(s, 1.46, "cup", d=.26, amount=1.2)
        m.elbow(s, 0, ELBOW).elbow(s, 1.0, (.60, -.75, 0)).elbow(s, 4.6, (.60, -.75, 0)).elbow(s, 5.4, ELBOW)
    for q in range(4):
        z = 1 if q % 2 == 0 else -1
        t = 2.05 + q * .60
        m.k(t, pl=13 * z, sl=5 * z, rr=.15 * z - ASIDE, hl=12 * z, ht=20 * z, gnd=1, pb=-80, sb=26, hb=-36)
    m.k(.42, rr=0)
    m.k(.98, rr=-ASIDE)
    m.k(4.32, pu=.68, pl=0, sl=0, rr=-ASIDE, hl=0, ht=0, pb=-85, sb=22, hb=-40, gnd=1)
    m.k(5.36, rr=0)
    m.k(5.00, pu=.26, pb=-20, sb=30, hb=-20, pf=-.50, gnd=1)
    m.k(5.42, pu=.92, pb=16, sb=28, hb=8, pf=-.34, gnd=0)
    m.k(5.66, pu=1.26, pb=30, sb=22, hb=12, pf=-.18, gnd=0, kl=30, kr=30)
    m.k(5.94, pu=1.47, pb=21, sb=15, hb=8)
    for n, s in enumerate(SIDES):
        m.foot(s, 4.50 + .05 * n, .52, .90, .55, .06, p=-20, h=.05, peel=0)
        m.foot(s, 4.98 + .07 * n, .44, *R_FOOT, h=.12)
        m.hand(s, 4.36 + .04 * n, .62, "S", (.02, 1.95, .25), (.02, .95, .28), (-1, 0, .1), via=(.10, 0, .25))
        m.fing(s, 4.40, "open", d=.26)
        knuckle(m, s, 5.02 + .05 * n, .62, *R_FIST[s], via=(.12, .1, .10))
    return m


def nose(rig):
    """A finger up its nose, a good turn, a look at what it found - and flicks it away."""
    m = begin(rig, "Nose", 5.0)
    m.k(.50, pu=1.58, pb=10, sb=8, pr=-.10, pl=-3, hb=4, hl=6, st=4)
    tip, long = (.04, 1.28, .10), 2.62

    def at(k, tip=tip):
        return tuple(tip[a] - long * k[a] for a in range(3))

    def turn(t):
        w = 0.0 if t < .85 or t > 2.0 else math.sin((t - .85) * 2 * math.pi * 2.6)
        k = (-.55 + .05 * w, -.10, .83 + .03 * w)
        n = math.sqrt(sum(a * a for a in k))
        return tuple(a / n for a in k)
    m.hand("r", .04, .70, "H", lambda t: at(turn(t)), turn, (-.25, -.95, -.2), via=(.10, .60, 0), exact=True)
    m.elbow("r", 0, ELBOW).elbow("r", .6, (.55, .10, -.83)).elbow("r", 3.9, (.60, -.20, -.70)).elbow("r", 4.8, ELBOW)
    m.fing("r", .08, "relax", d=.2)
    m.fing("r", .36, "point", d=.2)
    for q in range(5):
        m.k(.90 + q * .22, hl=11 if q % 2 else 2, ht=-5 if q % 2 else 4)
    m.k(2.02, hb=-4, hl=6, ht=0)
    k = (-.40, .02, .915)                                              # out with it, before its eyes
    m.hand("r", 2.04, .26, "H", at(k, (.12, 2.02, .40)), k, (-.35, -.93, 0), exact=True)
    m.k(2.24, hb=-12, hl=0, sb=2)
    m.k(2.55, hb=9, hl=-12, ht=-4, sb=9)
    m.k(2.95, hb=6, hl=13, ht=5)
    m.fing("r", 2.45, "pinch", d=.25)
    m.ripple("r", 2.66, "cup", "pinch", step=.0, d=.13, hold=.04, rounds=2, every=.29, order=("index",))
    m.hand("r", 2.94, .52, "S", (.06, 1.78, .10), (-.05, .85, .52), (-.75, .1, -.65), via=(.08, .1, .1))
    m.k(3.36, hb=0, hl=0, ht=6, st=10, pb=8)
    m.fing("r", 3.49, "wide", d=.13)                                   # flick
    m.k(3.58, st=-8, hb=-8, pb=12, ht=0)
    m.k(3.95, st=0, hb=2, hl=5)
    m.hand("r", 3.64, .54, "B", (.92, 1.72, .0), (-.62, 0, -.78), (0, -1, 0), ref="palm", touch="body", gap=[(0, .3), (4.12, 0), (4.32, 0), (4.46, .3)])
    m.fing("r", 3.74, "flat", d=.3)
    knuckle(m, "r", 4.30, .66, *R_FIST["r"], at=5.0, via=(.1, .25, .1))
    m.k(4.75, pu=1.48, pb=19, sb=14, hb=8, hl=0, st=0, pr=0, pl=0)
    return m


def peek(rig):
    """Hides behind both hands, looks through its fingers, and out it comes, its face in its hands like a flower - twice."""
    m = begin(rig, "Peek", 5.0)
    up(m, .52, pu=1.60, pb=7, sb=9, hb=14)

    def hide(t, d):
        for n, s in enumerate(SIDES):
            m.hand(s, t + .02 * n, d, "H", (.98, 1.60, .22), (-.02, .0, 1), (-.10, -.99, 0), ref="palm", touch="head", gap=[(0, .02)], via=(.05, .55, 0))
            m.fing(s, t + .04, "relax", d=d * .5)
            m.fing(s, t + d * .7, "flat", d=d * .4)

    def boo(t, lean):                                                   # the hands open like two shutters, its face between them
        for s in SIDES:
            m.hand(s, t, .52, "S", (-.35, 1.65, -.95), (.42, .12, .90), (-.80, -.45, .40), via=(.10, .15, -.05))
            m.fing(s, t + .06, "wide", d=.18)
            m.ripple(s, t + .40, "relax", "wide", step=.055, d=.12, hold=.05, rounds=1)
        m.k(t + .20, pu=1.68, pb=9, sb=6, hb=-8, hl=lean, sl=lean * .4, pr=lean * .012, pf=.02)
        m.k(t + .75, pu=1.64, pb=7, sb=6, hb=-5, hl=lean)
    for s in SIDES:
        m.elbow(s, 0, ELBOW).elbow(s, .5, (.60, .30, -.70)).elbow(s, 4.2, (.60, .30, -.70)).elbow(s, 4.9, ELBOW)
    hide(.04, .68)
    m.k(1.05, pu=1.52, sb=13, hb=17, hl=-5)
    for s in SIDES:                                                     # the fingers apart: one eye, then the other
        m.fing(s, 1.02 if s == "r" else 1.24, "wide", d=.18, amount=.6, only="thumb,index,middle")
    m.k(1.42, hl=6, ht=5)
    for s in SIDES:
        m.fing(s, 1.56, "flat", d=.12)
    m.k(1.78, pu=1.48, sb=15, hb=18, hl=0, ht=0)
    boo(1.84, 8)
    hide(2.50, .66)
    m.k(3.05, pu=1.50, pb=8, sb=14, hb=18, hl=0, sl=0, pr=0, pf=-.10)
    boo(3.26, -14)
    down(m, .88)
    return m


def bum(rig):
    """Turns round, wags its bottom at whoever is watching, slaps it, looks back over its shoulder; turns on round."""
    m = begin(rig, "Bum", 5.7)
    up(m, .46, pu=1.60, pb=8, sb=8)
    m.k(.06, ry=0)
    m.k(1.30, ry=-180)
    m.k(3.82, ry=-180)
    m.k(5.12, ry=-360)
    for t, s in ((.20, "l"), (.49, "r"), (.78, "l"), (1.06, "r")):
        step(m, s, t, .30, h=.24)

    def akimbo(s, t, d, via):                                           # its hands on its hips as it turns: close by, the neighbours stand near
        m.hand(s, t, d, "P", (1.30, .30, .62), (-.30, .55, -.78), (-.80, -.60, .0), via=via)
    for s in SIDES:
        akimbo(s, .04, .84, (.12, .25, 0))
        m.fing(s, .10, "relax", d=.2)
        m.fing(s, 1.14, "cup", d=.2)
    # the hands on its knees
    m.hand("l", 1.12, .34, "W", (1.24, .52, 1.74), (-.25, .80, -.52), (-.2, -.62, -.75), at=1.54)
    m.hand("r", 1.12, .34, "W", (1.24, .52, 1.74), (-.25, .80, -.52), (-.2, -.62, -.75), at=1.54)
    m.k(1.44, pu=1.52, pb=38, sb=10, hb=2, pf=-.42)
    for q in range(9):
        z = 1 if q % 2 == 0 else -1
        m.k(1.56 + q * .25, pl=9 * z, pr=.14 * z, pt=10 * z, sl=-8 * z, st=-12 * z + (16 if q > 2 else 0), pu=1.55 if q % 2 else 1.50,
            kl=26 + (14 if z < 0 else 0), kr=26 + (14 if z > 0 else 0))
    m.k(1.94, ht=0, hb=4)
    m.k(2.50, ht=58, hb=-2, hl=8)
    m.k(3.54, ht=58, hb=-2, hl=8)
    # two slaps
    for s in SIDES:
        m.elbow(s, 0, ELBOW).elbow(s, .75, (.40, -.90, .15)).elbow(s, 1.1, (.40, -.90, .15)).elbow(s, 1.5, ELBOW)
    m.elbow("r", 1.76, ELBOW).elbow("r", 2.66, (.50, -.70, .50))
    for s in SIDES:
        m.elbow(s, 3.54, (.50, -.70, .50) if s == "r" else ELBOW).elbow(s, 4.0, (.40, -.90, .15)).elbow(s, 4.95, (.40, -.90, .15)).elbow(s, 5.5, ELBOW)
    m.hand("r", 1.78, .92, "P", (.95, -1.45, .20), (-.30, -.25, -.92), (-.35, .94, 0), ref="palm", touch="body",
           gap=[(0, .7), (2.60, .75), (2.76, 0), (2.82, 0), (3.04, .7), (3.22, 0), (3.28, 0), (3.50, .6)], via=(.25, -.1, .10))
    m.fing("r", 2.12, "open", d=.36)
    m.k(3.84, pu=1.60, pb=8, sb=8, pl=0, pr=0, pt=0, sl=0, st=0, ht=-20, hl=0, pf=-.10, kl=26, kr=26)
    for s in SIDES:
        akimbo(s, 3.54, .56, (.45, 0, .1) if s == "r" else (.12, .25, 0))
        m.fing(s, 3.64, "relax", d=.25)
    for t, s in ((3.90, "l"), (4.21, "r"), (4.52, "l"), (4.81, "r")):
        step(m, s, t, .30, h=.24)
    m.k(4.76, ht=0)
    down(m, .64, feet="l")
    return m


def scratch(rig):
    """Scratches its head and its bottom at once, hopping from foot to foot."""
    m = begin(rig, "Scratch", 4.2)
    up(m, .50, pu=1.60, pb=6, sb=8, hb=2)
    hz = 4.6

    def rub(t, a, b):
        w = math.sin(2 * math.pi * hz * t) if a < t < b else 0.0
        return w * smooth5((t - a) / .15) * smooth5((b - t) / .15)
    m.hand("r", .04, .80, "H", lambda t: (.46 + .10 * rub(t, .75, 3.1), .10, 1.12), (-.78, .22, .30), (-.36, -.10, -.93), ref="palm", touch="head", gap=.26, via=(.35, .75, 0))
    m.elbow("r", 0, ELBOW).elbow("r", .5, (.50, .85, .10)).elbow("r", 3.3, (.50, .85, .10)).elbow("r", 4.0, ELBOW)
    m.hand("l", .06, .92, "P", lambda t: (.92, -1.42, .24 + .11 * rub(t, .80, 2.8)), (-.30, -.25, -.92), (-.35, .94, 0), ref="palm", touch="body", gap=.05, via=(.55, -.1, .30))
    m.hand("l", 2.86, .50, "S", (.30, .95, -.85), (.05, .60, -.78), (-.95, -.1, -.1), via=(.40, .0, .15)).past("l", "l", 2.8, 3.5, .5)
    m.elbow("l", 0, ELBOW).elbow("l", .75, (.45, -.80, .35)).elbow("l", 2.9, (.45, -.80, .35)).elbow("l", 3.5, ELBOW)
    for s in SIDES:
        m.fing(s, .10, "relax", d=.25)
        m.fing(s, .52, "claw", d=.32, amount=.7)
        t = .84
        while t < (2.95 if s == "r" else 2.66):
            m.fing(s, t, "claw", d=.08, amount=1.4 if s == "r" else 1.0)           # in, and out again: tips on the skin
            m.fing(s, t + .11, "claw", d=.08, amount=.75 if s == "r" else .45)
            t += .217
    for q in range(6):
        t, z = .58 + q * .44, 1 if q % 2 == 0 else -1
        step(m, "l" if z > 0 else "r", t, .36, o=1.05, h=.42, yaw_=26)
        m.k(t + .18, pr=.13 * z, pl=8 * z, sl=-6 * z, pu=1.66, hl=-9 * z, ht=8 * z)
        m.k(t + .40, pu=1.54)
    m.k(3.22, pr=0, pl=0, sl=0, hl=0, ht=0, pu=1.60)
    down(m, 1.0, feet="lr")
    return m


def hey(rig):
    """To whoever is on its step: come, come - with its fingers - and pats the floor before it."""
    m = begin(rig, "Hey", 3.4)
    m.k(.46, pu=1.56, pb=14, sb=9, hb=6, pr=-.08, pt=-6, st=-8)
    m.look(.05, .4, (0, 6.0, .4))
    m.hand("r", .03, .76, "S", (.05, 1.80, -.42), (-.05, .66, .75), (-.10, -.74, .66), via=(.10, .1, .2))
    m.fing("r", .08, "relax", d=.30)
    m.fing("r", .46, "open", d=.22)
    m.ripple("r", .68, "come", "open", step=.045, d=.16, hold=.08, rounds=3, every=.40)
    for q in range(3):
        m.k(.80 + q * .40, hb=11)
        m.k(1.00 + q * .40, hb=3)
    k, n = flat(m.rig, "r", -.10, 1)
    a = 1.76
    m.hand("r", a, .50, "W", (.55, 2.30, 0), k, n, ref="flat", via=(0, .1, .35), at=3.4)
    m.hand("r", a + .52, .17, "W", (.55, 2.30, .45), k, n, ref="flat", at=3.4)
    m.hand("r", a + .69, .15, "W", (.55, 2.30, 0), k, n, ref="flat", at=3.4)
    m.fing("r", a + .14, "flat", d=.28)
    m.k(a + .46, pu=1.34, pb=27, sb=20, hb=14, pt=-8, st=-10)
    m.k(a + .67, pu=1.40, pb=25, sb=17, hb=6)
    m.k(a + .83, pu=1.34, pb=27, sb=20, hb=13)
    knuckle(m, "r", 2.66, .66, *R_FIST["r"], via=(.05, .0, .25))
    m.look(2.55, .5, None)
    return m


# ------------------------------------------------------------------------------------------------ back home

def waddle(m, t0, t1, n, feet=.95, roll_=8, shift=.13, h=.26, first="r", dist=FAR, bounce=.07, pu=1.62):
    """n steps backward from t0 to t1, its weight from side to side over the foot that stands."""
    P = (t1 - t0) / n
    m.k(t0, rf=0)
    for q in range(n):
        s = first if q % 2 == 0 else ("l" if first == "r" else "r")
        z = -1 if s == "r" else 1                        # the weight on the other foot: to the left while the right one is off
        a = t0 + q * P
        go = (q + 1) / n
        m.k(a + P, rf=-dist * go)
        aim = -dist * min(1.0, (q + 1.5) / n) if q < n - 1 else -dist
        m.foot(s, a, P * .86, feet if q < n - 2 else R_FOOT[0], R_FOOT[1] + aim, at=0.0, h=h)
        m.k(a + P * .45, pr=shift * z, pl=roll_ * z, pu=pu + bounce * .5)
        m.k(a + P * .95, pu=pu - bounce)
    s = first if n % 2 == 0 else ("l" if first == "r" else "r")
    m.foot(s, t1, P * .8, *R_FOOT, h=h * .8, at=m.T)
    m.k(t1 + P * .4, pr=0, pl=0, pu=pu)


def back_wave(rig):
    """Backwards on two feet, both arms up and waving goodbye."""
    m = begin(rig, "BackWave", 3.1, R0=STAND_R)
    up(m, .52, pu=1.62, pb=0, sb=0, hb=2)
    waddle(m, .26, 2.16, 5)
    for n, s in enumerate(SIDES):
        def sway(t, z=1 if n else -1):                                   # both to one side, both to the other
            return .27 * math.sin(2 * math.pi * 1.10 * (t - .4)) * z * smooth5((t - .50) / .45)
        m.hand(s, .02, .86, "S", lambda t, w=sway: (.24 + w(t), .62, 1.55), lambda t, w=sway: (.10 + .75 * w(t), .12, .98), (0, 1, -.05), via=(.05, .60, 0))
        m.past(s, s, .45, 2.35, .7)                                     # (high over whoever is beside it)
        m.elbow(s, 0, ELBOW).elbow(s, .5, (.55, .80, -.2)).elbow(s, 2.3, (.55, .80, -.2)).elbow(s, 2.9, ELBOW)
        m.fing(s, .06, "relax", d=.28)
        m.fing(s, .50, "open", d=.26)
        m.ripple(s, .80 + .1 * n, "wave", "open", step=.065, d=.18, hold=.07, rounds=3, every=.49)
    m.k(1.2, hl=9, ht=8)
    m.k(1.9, hl=-9, ht=-6)
    down(m, .86)
    return m


def back_moon(rig):
    """Slides home on its toes and heels, one hand on its hat, the other at its belt."""
    m = begin(rig, "BackMoon", 3.6, R0=STAND_R)
    up(m, .44, pu=1.56, pb=8, sb=10, hb=16)
    n, t0, P = 4, .46, .52
    L = FAR / n
    m.k(t0, rf=0)
    for q in range(n):
        s, o = ("r", "l") if q % 2 == 0 else ("l", "r")
        a = t0 + q * P
        m.k(a + P, rf=-L * (q + 1))

        def to(k):                                       # where a foot has slid to at the end of the k-th slide
            return R_FOOT[1] - L * min(n, k + 1.5) if k >= 0 else R_FOOT[1]
        # one foot up on its toes and still, the other flat, sliding back past it; then they change
        m.foot(o, a - (.10 if q else .24), .16 if q else .28, .62, to(q - 1), p=44, at=0.0, h=.02, peel=0, land=0, yaw_=6)
        m.foot(s, a + .02, P - .06, .62, to(q), at=0.0, h=.02, peel=0, land=0, yaw_=6)
        z = 1 if s == "r" else -1
        m.k(a + P * .5, pr=.08 * z, pt=8 * z, st=-10 * z, pl=3 * z, hb=18)
        m.k(a + P, pu=1.55, hb=11)
    m.foot("r" if n % 2 == 0 else "l", t0 + n * P + .04, .30, *R_FOOT, h=.10, at=m.T)
    m.foot("l" if n % 2 == 0 else "r", t0 + n * P + .18, .30, *R_FOOT, h=.10, at=m.T)
    m.hand("r", .04, .74, "H", (.42, .62, 1.28), (-.90, .32, .10), (.05, -.35, -1), ref="palm", touch="head", gap=.03, via=(.15, .60, 0))
    m.elbow("r", 0, ELBOW).elbow("r", .5, (.50, .85, -.1)).elbow("r", 2.8, (.50, .85, -.1)).elbow("r", 3.4, ELBOW)
    m.fing("r", .08, "relax", d=.2)
    m.fing("r", .46, "cup", d=.25)
    m.hand("l", .06, .60, "B", (.55, 1.75, -.55), (-.85, .05, -.52), (0, -1, 0), ref="palm", touch="body", gap=.03, via=(.10, .35, 0))
    m.elbow("l", 0, ELBOW).elbow("l", .5, (.45, -.88, .1)).elbow("l", 2.8, (.45, -.88, .1)).elbow("l", 3.4, ELBOW)
    m.fing("l", .08, "relax", d=.2)
    m.fing("l", .36, "cup", d=.2, amount=.6)
    m.k(t0 + n * P + .2, pr=0, pt=0, st=0, pl=0, pu=1.60, hb=2)
    down(m, .92)
    return m


def back_turn(rig):
    """Turns about and struts home wagging its bottom, a wave over its shoulder; turns about again."""
    m = begin(rig, "BackTurn", 4.65, R0=STAND_R)
    up(m, .44, pu=1.62, pb=4, sb=2, hb=-4)
    m.k(.06, ry=0, rf=0)
    m.k(1.26, ry=-180, rf=-.20)
    m.k(2.82, ry=-180, rf=-2.40)
    m.k(4.08, ry=-360, rf=-FAR)
    for t, d, s in ((.12, .32, "l"), (.41, .32, "r"), (.70, .32, "l"), (.97, .30, "r")):
        m.foot(s, t, d, *R_FOOT, h=.26)
    n, t0, P = 4, 1.26, .39
    for q in range(n):
        s = "l" if q % 2 == 0 else "r"
        z = 1 if s == "l" else -1
        a = t0 + q * P
        m.foot(s, a, P * .9, .88, .12, h=.30, at=a + P * 1.05)
        m.k(a + P * .5, pr=.14 * z, pl=10 * z, pt=-12 * z, sl=-8 * z, st=11 * z, pu=1.66, hl=6 * z)
        m.k(a + P, pu=1.56)
    for t, s in ((2.82, "l"), (3.10, "r"), (3.38, "l"), (3.66, "r"), (3.94, "l")):
        m.foot(s, t, .31, *R_FOOT, h=.24, at=m.T if t > 3.6 else None)
    for k_, s in enumerate(SIDES):
        def swing(t, z=1 if k_ else -1):
            w = min(1.0, max(0.0, (t - 1.2) / .3)) * min(1.0, max(0.0, (3.02 - t) / .3))
            return .75 * math.sin(math.pi * (t - t0) / P + .4) * z * w

        def hips(t, d, via):                                            # on its hips as it spins, a dancer: a step stands beside it
            m.hand(s, t, d, "P", (1.30, .30, .62), (-.30, .55, -.78), (-.80, -.60, .0), via=via)
        hips(.04, .88, (.12, .25, 0))
        m.hand(s, 1.02 if s == "l" else 1.10, .50, "S", lambda t, w=swing: (.35, .42 + w(t), -1.15 + .30 * abs(w(t))), lambda t, w=swing: (.05, .20 + .8 * w(t), -.9), (-.85, .1, -.2), via=(.15, .10, 0))
        m.fing(s, .08, "relax", d=.2, amount=.8)
        if s == "r":                                                    # down from the wave before it, palm up, or its wrist turns over at once
            m.hand("r", 2.36, .66, "S", (.20, 1.05, -.30), (.05, .92, -.38), (-.55, -.35, .75), via=(.05, .35, .0))
        hips(2.50 if s == "l" else 3.02, .56 if s == "l" else .66, (.12, .10, 0))
    m.hand("r", 1.36, .74, "S", (.14, .30, 1.48), (.06, -.10, .99), (-.35, -.94, 0), via=(.08, .60, 0))
    for s in SIDES:
        m.elbow(s, 0, ELBOW).elbow(s, .7, (.40, -.90, .15)).elbow(s, 1.05, (.40, -.90, .15))
    m.elbow("l", 1.5, ELBOW).elbow("l", 2.5, ELBOW).elbow("r", 1.52, (.95, -.15, -.25)).elbow("r", 2.06, (.55, .80, -.1)).elbow("r", 2.32, (.55, .80, -.1)).elbow("r", 2.92, (.40, -.55, -.75))
    for s in SIDES:
        m.elbow(s, 3.2 if s == "l" else 3.45, (.40, -.90, .15)).elbow(s, 3.8, (.40, -.90, .15)).elbow(s, 4.45, ELBOW)
    m.fing("r", 1.74, "open", d=.24)
    m.ripple("r", 1.99, "wave", "open", step=.065, d=.18, hold=.07)
    m.fing("r", 2.74, "relax", d=.2)
    m.k(1.67, ht=0)
    m.k(2.07, ht=50, hb=-6)
    m.k(2.66, ht=50, hb=-6)
    m.k(3.10, ht=-10, hb=0, pr=0, pl=0, pt=0, sl=0, st=0, hl=0, pu=1.60)
    m.k(3.66, ht=0)
    down(m, .72)
    return m


def back_laugh(rig):
    """After the wrong hand: backwards, a hand over its mouth, the other on its belly, shaking with laughter."""
    m = begin(rig, "BackLaugh", 3.7, R0=STAND_R)
    up(m, .44, pu=1.60, pb=4, sb=8, hb=10)
    waddle(m, .62, 2.70, 5, roll_=7, shift=.13)
    m.hand("r", .04, .64, "H", (.12, 1.75, -.22), (-.72, .0, .69), (0, -1, 0), ref="palm", touch="head", gap=.12, via=(.10, .60, 0))
    m.elbow("r", 0, ELBOW).elbow("r", .5, (.50, .30, -.80)).elbow("r", 2.9, (.50, .30, -.80)).elbow("r", 3.5, ELBOW)
    m.hand("l", .10, .56, "B", (.66, 1.78, -.62), (-.84, .10, -.25), (0, -1, 0), ref="palm", touch="body", gap=.10, via=(.10, .35, 0))
    for s in SIDES:
        m.fing(s, .08, "relax", d=.2)
        m.fing(s, .42, "cup", d=.25, amount=.8)
    m.lagged = {}
    q = 0
    t = .56
    while t < 2.9:
        m.k(t, sb=13, hb=15, cul=9, cur=9)
        m.k(t + .085, sb=6, hb=5, cul=0, cur=0)
        t += .17 if q % 6 != 5 else .34
        q += 1
    m.k(3.0, cul=0, cur=0, sb=8, hb=6)
    down(m, .74)
    return m


def miss(rig, back=0.0):
    """ARR -> R: nobody in its hand. It looks into it, tips it (turned right over, its fingers swept through the left hand), looks round and shrugs."""
    T = 3.0
    m = Move(rig, "Miss" + ("0" if back else "1"), T, base=ARR_BODY, R0=STAND_R - back)
    m.k(T, **{n: BASE[n] for n in ARR_BODY})
    stand(m, ARR_FOOT)
    knuckle(m, "l", 0, 0, *ARR_FIST)
    offer(m, 0, 0, NEAR)
    m.fing("r", 0, "slip", d=0)
    m.k(.50, pu=1.56, pb=8, sb=8, pf=-.14, pt=0, st=-6, hb=16)
    m.hand("r", .04, .48, "C", (.62, 2.05, -.75), (-.55, .55, .55), (.10, -.55, .80), via=(.1, .1, .1))
    m.fing("r", .20, "hold", d=.3)
    m.look(0, 0, (0, NEAR, .5))
    m.look(.10, .3, None)
    m.k(.75, hb=22, hl=-8, ht=8)
    m.hand("r", .58, .60, "C", (.78, 2.10, -.60), (-.10, .88, .46), (-.50, -.38, .78))
    m.k(1.15, hb=16, hl=9)
    if back:
        m.k(.55, rf=0)
        m.k(2.45, rf=-back)
        for q in range(4):
            m.foot("r" if q % 2 == 0 else "l", .62 + q * .42, .36, .93, R_FOOT[1] - back * (.5 if q < 2 else 1.0), at=0.0, h=.22)
    else:
        for n, s in enumerate(SIDES):
            m.foot(s, .30 + .34 * n, .32, *R_FOOT, h=.2)
    m.hand("l", .74, .40, "S", (.42, .85, -1.05), (.20, .45, -.87), (-.80, -.45, -.40), via=(.15, .0, .05))
    for n, s in enumerate(SIDES):                                       # a shrug
        m.hand(s, 1.18 if s == "r" else 1.14, .58 if s == "r" else .60, "S", (-.12, 1.30, -.70), (.12, .96, .22), (-.05, -.22, .97), via=(.05 if s == "r" else .20, .1, .15))
        m.past(s, s, .80, 2.75, .6)                                     # (kept in its lane, palms up, its thumbs out, its wrists crossed)
        a = 1.18 if s == "r" else .92
        m.elbow(s, 0, ARR_ELBOW_R if s == "r" else ARR_ELBOW).elbow(s, .80, ARR_ELBOW_R if s == "r" else ELBOW).elbow(s, a, (.55, -.30, -.60) if s == "r" else ELBOW).elbow(s, a + .45, (.40, -.55, -.75)).elbow(s, 2.30, (.40, -.55, -.75)).elbow(s, 2.85, ELBOW)
        m.fing(s, 1.1, "open", d=.25)
    m.fing("l", .86, "relax", d=.22)
    m.k(1.60, cul=16, cur=16, hb=2, hl=14, ht=-14, sb=2, pu=1.62)
    m.k(2.05, cul=15, cur=15, hl=13, ht=12)
    m.k(2.30, cul=0, cur=0, hl=0, ht=0)
    down(m, .80)
    return m


ACTS = {"Rest": breathe, "Drum": drum, "Disco": disco, "Hula": hula, "Sit": sit, "Roll": onback, "Nose": nose, "Peek": peek, "Bum": bum,
        "Scratch": scratch, "Hey": hey, "BackWave": back_wave, "BackMoon": back_moon, "BackTurn": back_turn, "BackLaugh": back_laugh,
        "Miss1": lambda rig: miss(rig), "Miss0": lambda rig: miss(rig, GAP)}

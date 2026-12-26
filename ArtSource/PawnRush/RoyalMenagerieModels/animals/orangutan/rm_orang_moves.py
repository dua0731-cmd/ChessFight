"""rm_orang_moves.py - the orangutan's moves (왕실 동물원 ⑥ "어느 손?", R1121, 12-22), each made of tracks (rm_orang_move.Move).

The user: "오랑우탄 시작할건데 평소에 가만히 있는게 아니라 제자리에서 다리 손 몸 웃기게 움직이면서 타겟 구역까지 다가갈 떄 자연스러운 움직임으로 ...
타겟 구역까지 가면 오랑우탄이 가까이 가면서 올려주고 다시 되돌아가 갈때도 웃기게 되돌아가게", "손가락 움직임도 다 계산해서 자연스럽게 해".

Every move starts and ends in one of two poses, at rest there, so any can follow any:
  R    on its feet and both fists, as an orangutan stands and walks;
  ARR  bent down before its target on its feet and its left fist, its open right hand lying on its back with the fingertips at the
       target's near edge.
Ways are metres from where the move starts: (right, ahead, up). The pawn is 0.86 m tall, the orangutan 5.3, its hand 2.9 long and
2 wide: one hand carries. A lane is narrow: 1.9 m to the next step up (1.1 m) on its right, the same to its own step's left edge -
and there its neighbours stand (rm_orang_move.ROOM_R, ROOM_L): the elbows go back rather than out, the big gestures up and ahead.
"""
import math

import numpy as np

from rm_orang_move import BASE, ELBOW, FPS, STEP, Move, bump, flat
from rm_orang_rig import B, SIDES, SX, Track, smooth5, unit

# ---------------------------------------------------------------- the numbers the device uses too (RoyalMenagerieTimes ⑥)

HOME_R, STAND_R = 50.9, 48.3            # from the cage's axis: where it lives, where it stands to lift
NEAR = 4.2                              # from where it stands to the middle of its target
GAP = 1.7                               # the farther target is this much nearer the cage's middle
COME1_T, COME0_T, FWD_T, DIP_T = 1.45, 2.20, 1.25, .75
FREE = .70                              # the pawns' floor over the floor its hand lies on
# The carried floor's middle in the frame of where it stands (right, ahead, up), its turn to the right: seconds after the hand
# starts in. Each on a monotone cubic of its own.
RISE_F = [(.25, NEAR), (1.45, 2.70)]
RISE_U = [(.07, 0.0), (.17, .15), (.27, .36), (.40, .58), (1.10, 1.86), (1.45, 2.30), (1.70, 2.30)]
# out: the hand goes out from under them; open: when their floor goes (they drop off its fingertips); land: onto what
WAYS = {
    "Up": dict(r=[(1.25, 0), (2.70, 2.55)], f=RISE_F + [(2.70, 3.50)], u=RISE_U + [(2.70, STEP + FREE), (3.00, STEP + FREE - .06)],
               a=[(1.25, 0), (2.70, 38)], T=4.60, out=2.68, open=2.98, land=STEP),
    # (down over its own step's edge: the wrist by the edge, the fingers hanging down to the lower step like a slide)
    "Down": dict(r=[(1.25, 0), (2.60, -2.95), (3.08, -3.40)], f=RISE_F + [(3.08, 2.70)],
                 u=RISE_U[:6] + [(1.62, 2.30), (2.20, 1.66), (2.70, .62), (3.00, 0.0), (3.12, -.10)], a=[(1.25, 0), (3.00, -66)],
                 T=4.80, out=3.08, open=3.36, land=-STEP),
    "Flat": dict(r=[(1.25, 0), (2.80, -3.40)], f=RISE_F + [(2.80, 2.20)], u=RISE_U + [(2.80, FREE), (3.10, FREE - .06)], a=[(1.25, 0), (2.75, -64)],
                 T=4.50, out=2.78, open=3.08, land=0.0),
}

R_FOOT, R_FIST = (.92, -.25), {"l": (1.15, 1.70), "r": (.86, 1.71)}      # (so far ahead that the thumbs' balls have room before its belly; the right
                                                                                  # one clear of the step beside it)
ARR_BODY = dict(pf=-.16, pu=1.22, pb=27, pt=-7, sb=21, st=-9, hb=16, kl=38, kr=38)
ARR_FOOT, ARR_FIST = (.95, .0), (1.17, 2.36)     # (the fist ahead of its chin: bent down so far, under it it would stand in its chest)
ARR_ELBOW = (.28, .10, -.95)            # its left elbow there
ARR_ELBOW_R = (.48, -.62, -.63)         # its right one, that hand held out (not as at home: HOME_ELBOW)
OFF = .15                               # its hand's hollow lies this far to the ring finger's side of the middle finger's line
IN = 14.0                               # its fingers' line points this much to its left
ARR_DIP, ARR_BACK, HOLD = 9.0, 2.95, 1.70   # fingers down to the floor; the wrist behind the target; behind the hollow once it holds
FIST_K, FIST_M = (-.08, .19, -1.0), (.47, -.89, -.20)      # its palms back and a little out, as apes stand on them
THIGH_ELBOW = (.50, -.65, -.55)         # its left elbow with that hand on its thigh
TELL = 1.40                             # from here on it shows which way they go (they are lifted straight up till 1.25 s)
CLEAR = {"thumb": (-4, -2, -2)}         # the hand spread to be laid down: its thumb not into the step beside the lane


class Way:
    """Several numbers over time, each on its own monotone cubic (the device's Mono)."""
    def __init__(self, *keys):
        self.q = [Track([(float(t), float(v)) for t, v in k]) for k in keys]

    def __call__(self, t):
        return tuple(q(t) for q in self.q)


# ------------------------------------------------------------------------------------------------ pieces of a move

def stand(m, foot=R_FOOT, only="lr"):
    for s in only:
        m.foot(s, 0, 0, *foot)




def knuckle(m, s, t, d, o, f, via=(.06, 0, .42), at=None, u=0.0):
    """The fist goes to stand on the floor at (o, f): the fingers let go, hang on the way and close again to land."""
    m.hand(s, t, d, "W", (o, f, u), FIST_K, FIST_M, ref="fist", via=via, at=at)
    if d <= 0:
        m.fing(s, t, "fist", d=0)
    else:
        m.fing(s, t + d * .02, "relax" if d > .45 else "loose", d=d * .44, amount=1.5 if d > .45 else 1.0)      # a short hop: half shut
        m.fing(s, t + d * .42, "fist", d=d * .48)            # shut before it is down


def rest(m):
    """R at the start."""
    stand(m)
    for s in SIDES:
        knuckle(m, s, 0, 0, *R_FIST[s])


def home(m, t, d=.50, gap=.08, first="l", foot=True):
    """Back into R by the end: the hands down onto their fists, one after the other."""
    for n, s in enumerate((first, "r" if first == "l" else "l")):
        knuckle(m, s, t + gap * n, d, *R_FIST[s], at=m.T)


def cradle(m, t, d, way, turn, back, dip, lean, drop=lambda t: 0.0, ref_t=0.0, own=lambda t: -IN):
    """The right hand, palm up, under the carried floor wherever that is: back(t) from the wrist to its middle along the fingers'
    line, that dipping by dip(t), the palm leaning in by lean(t). Its height comes from its own skin (Move.carry)."""
    def axes(tt):
        h, q, l = math.radians(turn(tt) + own(tt)), math.radians(dip(tt)), math.radians(lean(tt))
        k = np.array((math.sin(h) * math.cos(q), math.cos(h) * math.cos(q), -math.sin(q)))
        side = np.array((math.cos(h), -math.sin(h), 0))
        return k, unit(np.cross(side, k) * math.cos(l) - side * math.sin(l)), side, h

    def pos(tt):
        c = way(tt)
        k, _m, side, h = axes(tt)
        w = np.array((c[0], c[1], 0)) - back(tt) * np.array((math.sin(h), math.cos(h), 0)) + OFF * side
        return w[0], w[1], c[2] - .36 + back(tt) * math.tan(math.radians(dip(tt))) + drop(tt)
    m.hand("r", t, d, "W", pos, lambda tt: tuple(axes(tt)[0]), lambda tt: tuple(axes(tt)[1]), at=ref_t)


def offer(m, t, d, ahead, via=(0, 0, 0), at=None):
    """The open right hand laid on its back, its fingertips on the floor toward the target: ARR's hand."""
    h, q = math.radians(-IN), math.radians(ARR_DIP)
    k = (math.sin(h) * math.cos(q), math.cos(h) * math.cos(q), -math.sin(q))
    side = np.array((math.cos(h), -math.sin(h), 0))
    n = unit(np.cross(side, np.array(k)))
    w = np.array((0, ahead, 0)) - ARR_BACK * np.array((math.sin(h), math.cos(h), 0)) + OFF * side
    m.hand("r", t, d, "W", (w[0], w[1], 0), k, tuple(n), ref="back", via=via, at=at)


# ------------------------------------------------------------------------------------------------ coming to a target

def come(rig, name, dist, T, cycles, R0=HOME_R):
    """R -> ARR, dist ahead, as orangutans go: both fists down ahead, the body swung through between them, the feet landed at the
    fists; then the left fist down again and the right hand turned over and laid open before the target."""
    m = Move(rig, name, T, R0=R0)
    rest(m)
    tail = .52                                         # the last hands' way to the target
    P = (T - tail) / cycles
    step = dist / cycles
    m.k(0, rf=0)
    m.k(.15, pu=1.38, pf=-.16, pb=23, sb=16, hb=1)
    for c in range(cycles):
        t0, f0 = c * P, c * step
        last = c == cycles - 1
        lift, plant, off, land = t0 + (.04 if c == 0 else -.03) * P, t0 + .43 * P, t0 + .45 * P, t0 + .97 * P
        m.k(plant, rf=f0 + min(.50, step * .22), pu=1.40, pf=-.08, pb=32, sb=19, hb=2)
        m.k(plant - .04, kl=22, kr=22)
        m.k(t0 + .70 * P, rf=f0 + step * .58, pu=1.62, pf=0, pb=12, sb=12, hb=-4, kl=2, kr=2)
        m.k(land, rf=f0 + step * .90, pu=1.36, pf=-.04, pb=17, sb=20, hb=5, kl=26, kr=26)
        for n, s in enumerate(SIDES):
            # the fist comes from behind the shoulder after the first: by under it, low, the hand trailing from the wrist
            knuckle(m, s, lift + .03 * n, plant - lift, R_FIST[s][0] + (.05 if n else .16), f0 + .30 + step * .88 + (.05 if n else 0.0), at=0.0,
                    via=(-.06 if n else .04, 0, .30) if c == 0 else (.10, 0, -.18))
            m.foot(s, off - .03 + .04 * n, land - off - .02 + .02 * n, ARR_FOOT[0] if last else .95, f0 + step + (ARR_FOOT[1] if last else -.10), at=0.0,
                   h=.55, peel=38, land=-16, via=(-.50, 0, .55))
    end = cycles * P
    m.k(end + .10, pr=-.12, pl=-2)                     # a little to its left: the right arm comes by between it and the step
    m.k(end + .30, rf=dist + .02, pu=1.15, pf=-.08, pb=30, pt=-6, sb=22, st=-7, hb=17, pr=-.10)
    m.k(T, rf=dist, **ARR_BODY)
    # the left fist on again, by under its shoulder, the hand hanging from the wrist, its palm in as an arm swings
    m.past("l", "l", end - .25, end + .35, .5)
    m.hand("l", end - .14, .36, "W", (1.75, .95, 1.55), (.05, -.55, -.83), (-.93, -.28, .22), at=T, via=(.15, 0, -.05))
    knuckle(m, "l", end + .03, .35, *ARR_FIST, at=T, via=(.04, 0, .06))
    m.elbow("l", 0, ELBOW).elbow("l", end - .14, ELBOW).elbow("l", T, ARR_ELBOW)
    m.elbow("r", 0, ELBOW).elbow("r", end - .14, ELBOW).elbow("r", T, ARR_ELBOW_R)
    t = end - .06
    offer(m, t, T - t - .02, NEAR, via=(.10, .0, .30), at=T)
    m.fing("r", t + .02, "relax", d=.18, amount=1.2)
    m.fing("r", t + .26, "wide", d=.18, over=CLEAR)
    m.fing("r", T - .20, "slip", d=.20)
    m.look(.10, .45, (0, dist + NEAR, .5))
    return m


def dip_down(rig):
    """R -> ARR where it stands: down to the next one."""
    m = Move(rig, "Dip", DIP_T, R0=STAND_R)
    rest(m)
    m.k(.16, pu=1.52, pb=17, sb=11)
    m.k(.54, pu=1.15, pb=30, pt=-6, sb=22, st=-7, hb=17)
    m.k(DIP_T, **ARR_BODY)
    knuckle(m, "l", .04, .36, *ARR_FIST)
    m.elbow("l", 0, ELBOW).elbow("l", DIP_T, ARR_ELBOW).elbow("r", 0, ELBOW).elbow("r", DIP_T, ARR_ELBOW_R)
    for n, s in enumerate(SIDES):
        m.foot(s, .10 + .13 * n, .30, *ARR_FOOT, h=.2)
    offer(m, .05, .64, NEAR, via=(.15, .0, .70))
    m.fing("r", .06, "relax", d=.18, amount=1.2)
    m.fing("r", .32, "wide", d=.18, over=CLEAR)
    m.fing("r", .55, "slip", d=.20)
    m.look(.05, .4, (0, NEAR, .5))
    return m


# ------------------------------------------------------------------------------------------------ lifting, setting down

def carry(rig, kind, back=0.0):
    """ARR -> R: the open hand in under whoever stands there, up to its chin, a look at who that is, and round: onto the next step
    up on its right, or down over its own step's edge on its left. back: from the farther target, walking back to where it stands
    for the nearer one meanwhile (it ends there)."""
    W = WAYS[kind]
    T, out = W["T"], W["out"]
    m = Move(rig, kind + ("0" if back else "1"), T, base=ARR_BODY, R0=STAND_R - back, left=-STEP if kind == "Down" else 0.0)
    m.k(T, **{n: BASE[n] for n in ARR_BODY})
    stand(m, ARR_FOOT)
    knuckle(m, "l", 0, 0, *ARR_FIST)
    # the way in this move's own frame: from the farther target it starts `back` further ahead, and the root comes back by it
    f = [(t, v - (back if t > 2 else back * .55 if t > 1 else 0.0)) for t, v in W["f"]]
    way, turn = Way(W["r"], f, W["u"]), Track(W["a"])
    if back:
        m.k(.75, rf=0)
        m.k(2.35, rf=-back)
    # how far under them the hand is: in, further in as it lifts, and out again
    ks = [(0, ARR_BACK), (.22, 2.30), (.36, 2.02), (.90, HOLD), (out, HOLD)]
    dp = [(0, ARR_DIP), (.30, 8), (.95, 7), (1.45, 4), (1.80, 4)]
    if kind == "Down":
        ks[-1:] = [(2.50, HOLD), (out, 1.80), (out + .46, 3.00)]
        dp += [(2.45, 7), (out - .04, 33), (out + .40, 33)]
    else:
        ks += [(out + .46, 3.05)]
        dp += [(out - .05, 11), (out + .40, 17)]
    ln = Track([(0, 0), (1.2, 3), (out - .3, 3), (out, 0)])
    offer(m, 0, 0, NEAR)
    cradle(m, 0, .28, way, turn, Track(ks), Track(dp), ln)
    m.fing("r", 0, "slip", d=0)
    m.fing("r", .30, "tray", d=.24)
    m.fing("r", .56, "hold", d=.50)
    m.look(0, 0, (0, NEAR, .5))
    m.look(.35, .5, lambda t: (way(t)[0], way(t)[1], way(t)[2] + .55))
    m.pawn = [lambda t: way(t) if t < W["open"] else (way(t)[0], way(t)[1], max(W["land"], way(W["open"])[2] - 4.9 * (t - W["open"]) ** 2))]
    m.bowl = (way, turn, .10, W["open"])
    # the lift: the legs first, then the back
    m.k(.18, pu=1.15, pb=30, sb=22, pf=-.10)
    m.k(.80, pu=1.42, pb=20, sb=14, pf=-.16, pt=-4, st=-5)
    m.k(1.45, pu=1.60, pb=4, sb=5, pf=-.24, pt=2, st=3, pl=0, pr=0)
    (up_tail if kind == "Up" else left_tail)(m, kind, W, out, T, back)
    return m


def steps_back(m, back, t0=.80, n=4, d=.34):
    """The feet's way back while it carries: small steps, right first; the left fist hops along between them."""
    t, gap = t0, (2.35 - t0) / n
    for q in range(n):
        s = "r" if q % 2 == 0 else "l"
        f = ARR_FOOT[1] - back * (.5 if q < 2 else 1.0)
        m.foot(s, t + q * gap, d, .93, f, at=0.0, h=.22)
    return t


def left_away(m, t, off, wrong=False):
    """The left hand off the floor and on its left thigh, its fingers down, from t on; onto its fist again from off. All in front of it
    and low: on its belly (12-23) its fingers were in the right hand as that holds them before its chin. wrong: that one goes on across
    its left, so from TELL on it is on the small of its back instead. Till then every way looks the same: nobody can tell which."""
    m.hand("l", t, .60, "B", (.95, 1.62, -.80), (-.22, .15, -.96), (-.35, -.93, 0), ref="palm", touch="body", gap=.08, via=(.30, -.12, .12))
    m.elbow("l", 0, ARR_ELBOW).elbow("l", t + .12, ELBOW).elbow("l", t + .60, THIGH_ELBOW)
    m.fing("l", t + .04, "relax", d=.2)
    m.fing("l", t + .36, "cup", d=.25, amount=.6)
    if wrong:                                                           # round by the hip both ways, hanging
        hip = "P", (1.56, .10, .50), (-.05, -.10, -.99), (-.97, -.24, 0)
        m.hand("l", TELL, .40, *hip, via=(.15, .0, .10))
        m.hand("l", TELL + .34, .50, "P", (.82, -1.42, .42), (-.52, -.20, -.83), (-.30, .95, 0), ref="palm", touch="body", gap=.05, via=(.30, -.1, .10))
        m.hand("l", off - .34, .50, *hip, via=(.30, -.1, .10))
        m.elbow("l", TELL, THIGH_ELBOW).elbow("l", TELL + .12, ELBOW).elbow("l", TELL + .78, (.45, -.75, .45)).elbow("l", off - .28, (.45, -.75, .45))
    else:
        m.elbow("l", off, THIGH_ELBOW)
    knuckle(m, "l", off, m.T - off - .04, *R_FIST["l"], at=m.T, via=(.10, .22, .12))
    m.elbow("l", m.T - .1, ELBOW)


def up_tail(m, kind, W, out, T, back):
    if back:
        steps_back(m, back)
    left_away(m, .36 if back else .55, T - .92)
    m.past("r", "r", 1.30, out + 1.0)
    # the weight onto the left foot, the shoulders round to the right: it reaches over the edge with its arm, its trunk stays over its
    # own step (bowed 50 degrees, 12-22, its head and its left arm were in the next one's)
    m.k(1.62, pu=1.57, pb=5, sb=6, pr=-.05, pl=-2)
    m.k(2.20, pu=1.50, pb=12, sb=9, pf=.02, pr=-.12, pt=12, st=20, pl=-2)
    m.k(out, pu=1.42, pb=20, sb=13, pf=.18, pr=-.14, pt=17, st=27, pl=-2)
    if not back:
        m.foot("r", 1.55, .44, .92, .42, yaw_=15, h=.24, at=0.0)
    # the hand out from under them, up, and a little wave of its fingers
    m.k(out + .46, pu=1.52, pb=11, sb=8, pr=-.08, pt=9, st=12, pl=-1, pf=.0)
    m.fing("r", out - .22, "slip", d=.24)
    m.fing("r", out + .40, "relax", d=.24)
    m.look(out + .1, .3, (2.4, 3.05 - back, 1.6))
    a = out + .36
    m.hand("r", a, .68, "S", (-.12, 1.55, .45), (.0, .20, .98), (0, 1, -.1), via=(-.22, .30, .0))
    m.elbow("r", 0, ARR_ELBOW_R).elbow("r", a, ARR_ELBOW_R).elbow("r", a + .6, (.30, .15, -.90))
    m.elbow("r", T - .80, (.30, .15, -.90)).elbow("r", T - .1, ELBOW)
    m.fing("r", a + .30, "wide", d=.20)
    m.ripple("r", a + .42, "wave", "open", step=.065, d=.18, hold=.07)
    m.look(T - .60, .5, None)
    m.k(T - .46, pu=1.50, pb=15, sb=11, pt=7, st=4, pr=.04)
    knuckle(m, "r", T - .86, .84, *R_FIST["r"], at=T, via=(.0, .35, .10))
    for n, s in enumerate(("r", "l")):
        m.foot(s, T - .74 + .24 * n, .34, *R_FOOT, h=.2, at=T)


def left_tail(m, kind, W, out, T, back):
    if back:
        steps_back(m, back)
    flat_ = kind == "Flat"
    m.k(1.62, pu=1.57, pb=5, sb=6, pr=.10, pl=3)                        # the weight onto the right foot
    m.k(2.15, pu=1.44, pb=11, sb=9, pf=.06, pr=-.08, pt=-20, st=-12, pl=-3)
    m.k(out - .03, pu=1.16, pb=22, sb=18, pf=.20, pr=-0.20, pt=-30, st=-17, pl=-5)
    m.foot("l", 1.40, .44, 1.20, .22, yaw_=46, h=.24, at=0.0 if not back else out)
    m.foot("r", 2.20, .36, .72, .16, yaw_=-16, h=.18, at=0.0 if not back else out)
    left_away(m, .36 if back else .55, T - .92, wrong=True)
    m.past("r", "l", 1.30, out + 1.0)
    m.fing("r", out - .22, "slip", d=.24)
    m.fing("r", out + .42, "relax", d=.24)
    m.look(out + .12, .25, (W["r"][-1][1], W["f"][-1][1] - back, -.6 if not flat_ else .4))
    m.k(out + .40, pu=1.24, pb=19, sb=16, pf=.12, pr=-.17, pt=-27, st=-15, pl=-4)
    # the hand up and back by its chest, the body round to the front, the fists down
    a = out + .40
    m.hand("r", a, .52, "C", (.85, 1.70, -1.30), (-.05, .60, -.80), (-.2, -.75, -.6), via=(0, 0, .35))
    m.elbow("r", 0, ARR_ELBOW_R).elbow("r", a, ARR_ELBOW_R).elbow("r", T - .1, ELBOW)
    m.k(a + .52, pu=1.48, pb=13, sb=11, pr=-.12, pt=-14, st=-7, pl=-1)
    m.look(T - .64, .5, None)
    for n, s in enumerate(("l", "r")):
        m.foot(s, a + .34 + .28 * n, .34, *R_FOOT, h=.2, at=T)
    knuckle(m, "r", T - .64, .62, *R_FIST["r"], at=T, via=(0, .1, .1))


ALL = {
    "Come1": lambda rig: come(rig, "Come1", HOME_R - STAND_R, COME1_T, 1),
    "Come0": lambda rig: come(rig, "Come0", HOME_R - STAND_R + GAP, COME0_T, 2),
    "Fwd": lambda rig: come(rig, "Fwd", GAP, FWD_T, 1, R0=STAND_R),
    "Dip": dip_down,
    "Up1": lambda rig: carry(rig, "Up"),
    "Up0": lambda rig: carry(rig, "Up", GAP),
    "Down1": lambda rig: carry(rig, "Down"),
    "Down0": lambda rig: carry(rig, "Down", GAP),
    "Flat1": lambda rig: carry(rig, "Flat"),
    "Flat0": lambda rig: carry(rig, "Flat", GAP),
}

"""rm_orang_move.py - one move of the orangutan made of tracks, solved frame by frame (R1121, 12-22). The moves themselves are in
rm_orang_moves.py; the skeleton in rm_orang_rig.py.

A move gives, over its time: the body's channels (keys on a monotone cubic: still at its peaks, no overshoot), the feet and the
hands as layers (each in a space of its own - the ground, the body, the chest, the head, the other foot - faded in over the one
before, so what is planted stays planted), and the fingers' shapes. Then, frame by frame:
  1. the trunk, the legs and the arms (rm_orang_rig.Rig.solve); no foot or palm goes under the floor (the steps' too); a palm
     that touches the body is set on its skin; hands that carry are set so that their own skin is under the pawns' feet;
  2. the fingers (the user, 12-22: "손가락 움직임도 다 계산해서 자연스럽게 해"): every joint of every finger on its own - the shape asked
     for (each finger a little after the one before it), what the hand's own movement does to them (loose fingers trail and swing
     on: a damped spring driven by the hand's turning and pushing), and what they touch: a finger closes joint by joint until it
     rests on the floor, the body or what it holds, and is pushed back by it, never through it.
Places are (o, f, u): out (from its middle, to that hand's side), ahead, up. Degrees.
"""
import math
import os

import numpy as np

from rm_orang_body import Body
from rm_orang_rig import B, FINGERS, SIDES, SX, THUMB, Track, euler, glide, pitch, rot, slerp3, smooth5, unit, yaw

FPS = 30

# the steps round a lane (RoyalMenagerieTimes ⑥): the next one up begins EDGE_R degrees to its right, its own ends EDGE_L to its
# left; the first orangutan's own goes on much further there
EDGE_R, EDGE_L, STEP = 2.25, 2.25, 1.1
# Its neighbours stand a step up on its right and a step down on its left, 4 m away, and it is over 4 m from elbow to elbow: it keeps
# to its own room. How far out from its middle that goes at each height: on its right its own elbow is by the other's shins, higher up
# the other's elbow by its shoulder; on its left the same seen from the other's floor. (Metres at LANE_R from the cage's axis; it is the
# angle that counts.)
LANE_R, APART = 50.9, 3.97
ROOM_R = ((0, 1.95), (1.0, 1.95), (1.3, 2.05), (2.0, 2.15), (2.75, 2.2), (3.0, 2.05), (3.3, 1.8), (3.6, 1.68), (4.1, 1.68), (4.4, 1.9), (4.8, 2.2))
ROOM_L = tuple((z - STEP, APART - x) for z, x in ROOM_R if z > 1.0)
ELBOW = (.48, -.62, -.62)               # how an elbow points when nothing else is asked
# ... on either side: where its own way through a move (Move.swung) has it by the pose every move begins and ends in. Asked to point
# elsewhere there, it jumped .4 m within three frames at every join (12-23); its right fist stands nearer its middle than its left.
HOME_ELBOW = {"l": ELBOW, "r": (.07, -.44, -.90)}

# finger shapes: thumb, index, middle, ring - each joint's fold toward the palm; and each finger's spread (+ away from the
# middle; the thumb's: up and back out of the palm, - before it: over the folded fingers of a fist)
SHAPES = {
    "relax": ([[4, 12, 10], [10, 20, 14], [14, 24, 17], [18, 28, 20]], [-8, 4, 0, 4]),
    "open": ([[-18, -4, 0], [-4, 5, 4], [-3, 6, 4], [-2, 8, 5]], [0, 14, 0, 12]),
    "wide": ([[-30, -8, -4], [-10, 2, 0], [-8, 2, 0], [-10, 2, 0]], [10, 22, 0, 20]),
    "flat": ([[-10, 0, 0], [0, 4, 3], [0, 4, 3], [0, 5, 4]], [0, 7, 0, 6]),
    "fist": ([[-2, 36, 26], [72, 88, 62], [74, 90, 64], [76, 92, 66]], [-43, 0, 0, 0]),
    "loose": ([[0, 20, 12], [46, 58, 42], [48, 60, 44], [50, 62, 46]], [-43, 2, 0, 2]),
    "cup": ([[-2, 14, 10], [20, 26, 20], [24, 30, 24], [28, 32, 26]], [-4, 2, 0, 0]),
    "slip": ([[-6, -2, -2], [-10, -8, -8], [-10, -8, -8], [-10, -8, -8]], [0, 5, 0, 4]),          # straight, to go in under feet
    "tray": ([[-6, 4, 2], [2, 5, 4], [2, 5, 4], [3, 6, 5]], [0, 5, 0, 4]),
    "hold": ([[0, 14, 10], [4, 18, 24], [4, 18, 26], [6, 20, 26]], [-4, 3, 0, 3]),
    "point": ([[2, 42, 32], [-2, 6, 4], [70, 88, 62], [74, 90, 64]], [-50, 0, 0, 0]),
    "claw": ([[2, 26, 24], [-4, 44, 40], [-2, 46, 42], [0, 48, 44]], [-10, 8, 0, 7]),
    "pinch": ([[14, 20, 12], [46, 40, 22], [30, 34, 24], [22, 30, 22]], [-28, 0, 0, 4]),
    "wave": ([[-10, 4, 4], [46, 58, 40], [48, 60, 42], [50, 62, 44]], [0, 4, 0, 4]),
    "tap": ([[-16, 0, 0], [-34, 16, 10], [-34, 18, 12], [-34, 18, 12]], [0, 7, 0, 6]),
    "come": ([[-4, 10, 8], [48, 52, 34], [50, 54, 36], [52, 56, 38]], [0, 6, 0, 5]),
}
LO = np.array([[-42, -14, -8], [-38, -12, -10], [-38, -12, -10], [-38, -12, -10]], float)       # as far back as a joint goes
HI = np.array([[40, 50, 40], [84, 92, 66], [84, 92, 66], [84, 92, 66]], float)                 # and as far in
THUMB_UP = 52.0                                                                               # and the thumb, up and back from the palm
THICK = .30                                                                                   # a finger's flesh off its bones, but for its pads
LAG = np.array([-.02, 0.0, .025, .05])                                                        # each finger's shape this much later
OVER = -36.0                                                                                  # a thumb this far before the palm lies over folded fingers
ROUND = np.array([-42.0, 0.0, 0.0, -20.0])                                                   # and swings out this much on its way there, round them


def bump(x):
    """0 at 0 and 1, 1 in the middle, still at both ends."""
    return math.sin(math.pi * min(max(x, 0.0), 1.0)) ** 2


def still(q, ker=(1, 4, 6, 4, 1)):
    """A row (n or n x k) smoothed, its ends kept."""
    ker = np.array(ker, float) / sum(ker)
    h = len(ker) // 2
    q = np.asarray(q, float)
    one = q.ndim == 1
    q = q[:, None] if one else q
    pad = np.concatenate((np.repeat(q[:1], h, 0), q, np.repeat(q[-1:], h, 0)))
    out = np.stack([np.convolve(pad[:, a], ker, "valid") for a in range(q.shape[1])], 1)
    return out[:, 0] if one else out


def early(q, rate):
    """At every frame at least q, begun early and let go late: changing by no more than `rate` a frame."""
    q = np.asarray(q, float)
    gap = np.abs(np.arange(len(q))[:, None] - np.arange(len(q))[None]) * rate
    return (q[None] - gap).max(1)


def over(q, rate, ker=(1, 2, 3, 4, 4, 4, 3, 2, 1)):
    """Early, and smooth: at no frame less than q all the same."""
    h = len(ker) // 2
    q = early(q, rate)
    pad = np.concatenate((np.repeat(q[:1], h), q, np.repeat(q[-1:], h)))
    return still(np.stack([pad[a:a + len(q)] for a in range(2 * h + 1)]).max(0), ker)


class Layer:
    def __init__(self, t, d, space, pos, a, b, ref, via, extra):
        self.t, self.d, self.space, self.ref, self.via, self.x = float(t), float(d), space, ref, via, extra
        self.pos, self.a, self.b = (q if callable(q) else Track(q if isinstance(q, list) else [(0.0, q)]) for q in (pos, a, b))


BASE = dict(rr=0, rf=0, ry=0, pr=0, pf=-.12, pu=1.52, pb=17, pl=0, pt=0, sb=12, sl=0, st=0, hb=4, hl=0, ht=0,
            cul=0, cfl=0, cur=0, cfr=0, toel=0, toer=0, kl=26, kr=26, softl=1, softr=1, gnd=0)


class Move:
    def __init__(self, rig, name, length, base=None, R0=None, left=0.0):
        """R0: how far from the cage's axis it starts (the steps round it; None: a flat floor). left: the floor to the left's height
        (a step lower, but the first orangutan's own goes on there: only a move down there may count on that)."""
        self.rig, self.name, self.T, self.R0, self.left = rig, name, float(length), R0, left
        self.base = dict(BASE)
        self.base.update(base or {})
        self.keys = {}
        self.feet = {"l": [], "r": []}
        self.hands = {"l": [], "r": []}
        self.shape = {"l": [], "r": []}
        self.elbows = {"l": [], "r": []}
        self.head_to = []
        self.lagged = {"sb": .05, "sl": .06, "st": .05, "hb": .10, "hl": .11, "ht": .06}
        self.pawn = None
        self.bowl = None
        self.fixed = {}
        self.low, self.raw, self.way, self.bow = {}, {}, {}, {}
        self.beyond = {"l": [], "r": []}
        self.arms = {}

    # ------------------------------------------------------------------ writing a move

    def k(self, t, **kv):
        for n, v in kv.items():
            assert n in self.base, n
            self.keys.setdefault(n, []).append((float(t), float(v)))
        return self

    def foot(self, s, t, d, o, f, u=0.0, yaw_=13.0, p=0.0, l=0.0, space="W", h=.32, at=None, peel=28.0, land=-9.0, via=None, path=None):
        """The foot goes (from t, for d seconds) to stand at (o, f) - in "W" counted from the root as it is at `at` (default: t + d).
        p: heel up (or toes up, -), l: its outer edge down; path: keys of (o, f, u) instead of one place."""
        self.feet[s].append(Layer(t, d, space, path or (o, f, u), (p, l, yaw_), (0.0,), "sole",
                                  via or (0, 0, h), dict(at=at if at is not None else t + d, peel=peel, land=land)))
        return self

    def hand(self, s, t, d, space, pos, k, m, ref="wrist", via=(0, 0, 0), at=None, gap=None, touch=None, exact=False):
        """The hand goes (from t, for d seconds) to pos, its fingers' line k and its palm facing m. ref: what stands at pos -
        "wrist", "palm" (the palm's face), "flat" (the open palm planted on the floor), "fist" (planted on its knuckles), "back"
        (the back of the open hand on the floor: the wrist's place, its height from the skin).
        touch: the skin it is set on ("body", "head"), gap: how far off it (a track: 0 is on it). exact: it is to be in there (a finger
        up a nose): never pushed out. On its way it is turned by its forearm and its wrist, the way round they can (flights)."""
        g = None if gap is None else (gap if callable(gap) else Track(gap if isinstance(gap, list) else [(0.0, gap)]))
        self.hands[s].append(Layer(t, d, space, pos, k, m, ref, via, dict(at=at if at is not None else t + d, gap=g, touch=touch, exact=exact)))
        return self

    def both(self, t, d, space, pos, k, m, **kw):
        for s in SIDES:
            self.hand(s, t, d, space, pos, k, m, **kw)
        return self

    def fing(self, s, t, shape, d=.22, amount=1.0, over=None, only=None):
        """The fingers' shape from t on (taken in d seconds). over: {finger: (three angles)} on top of the shape; only: these fingers."""
        for q in (SIDES if s == "b" else (s,)):
            a, sp = SHAPES[shape]
            a, sp = np.array(a, float) * amount, np.array(sp, float)
            for f, v in (over or {}).items():
                a[FINGERS.index(f)] = v
            who = None if only is None else [FINGERS.index(x) for x in only.split(",")]
            self.shape[q].append((float(t), float(d), a, sp, who))
        return self

    def ripple(self, s, t, shape, back, step=.07, d=.12, hold=.10, rounds=1, every=.42, order=("ring", "middle", "index")):
        """The fingers one after the other into a shape and back: a drumming, a beckoning, a wave."""
        for r in range(rounds):
            for n, f in enumerate(order):
                a = t + r * every + n * step
                self.fing(s, a, shape, d=d, only=f)
                self.fing(s, a + hold, back, d=d * 1.15, only=f)
        return self

    def elbow(self, s, t, v):
        for q in (SIDES if s == "b" else (s,)):
            self.elbows[q].append((float(t), tuple(float(x) for x in (HOME_ELBOW[q] if v is ELBOW else v))))
        return self

    def past(self, s, side, t0, t1, much=3.5):
        """From t0 to t1 that hand (and its arm) may go out over the lane's edge on that side ("l", "r"): somebody is set down there."""
        self.beyond[s].append((side, float(t0), float(t1), float(much)))
        return self

    def look(self, t, d, v):
        """The head turned to a place (right, ahead, up) of the ground from t, taken in d (None: back to its own channels)."""
        self.head_to.append((float(t), float(d), v))
        return self

    # ------------------------------------------------------------------ reading it

    def tracks(self):
        self.tr = {}
        for n, b in self.base.items():
            ks = list(self.keys.get(n, []))
            if not any(abs(t) < 1e-6 for t, _ in ks):
                ks.append((0.0, b))
            if not any(abs(t - self.T) < 1e-6 for t, _ in ks) and n not in ("rr", "rf", "ry"):
                ks.append((self.T, b))
            self.tr[n] = Track(ks)
        self.el = {s: Track(self.elbows[s] or [(0.0, HOME_ELBOW[s])]) for s in SIDES}
        for s in SIDES:
            self.feet[s].sort(key=lambda L: L.t)
            self.hands[s].sort(key=lambda L: L.t)
            self.shape[s].sort(key=lambda q: q[0])

    def ch(self, n, t):
        lag = self.lagged.get(n)
        if lag:
            w = min(1.0, max(0.0, min(t, self.T - t) / .35))
            t = t - lag * smooth5(w)
        return self.tr[n](t)

    def root(self, t):
        return self.tr["rr"](t), self.tr["rf"](t), self.tr["ry"](t)

    def floor(self, q):
        """The floor's height under places (rig axes, .. x 3)."""
        q = np.asarray(q, float)
        if self.R0 is None:
            return np.zeros(q.shape[:-1])
        a = np.degrees(np.arctan2(-q[..., 0], self.R0 + q[..., 1]))
        return np.where(a > EDGE_R, STEP, np.where(a < -EDGE_L, self.left, 0.0))

    def under(self, q, near=.5):
        """How far the lowest of these places is under the floor (what is far down beside a step is not under it)."""
        d = self.floor(q) - q[..., 2]
        d = np.where(d > near, 0.0, d)
        return float(d.max())

    def push(self, q, near=1.2, slack=0.0):
        """The way a hand with these places has to go to be over the floor and out of the step beside it: (toward its left, 0, up).
        Its middle over the lane: aside from the step's face; over the step: up onto it. slack: so far in is let be."""
        up = self.under(q, near)
        if self.R0 is not None and up > 0:
            a = np.arctan2(-q[:, 0], self.R0 + q[:, 1]) - math.radians(EDGE_R)
            if a.mean() < 0:
                into = np.where(q[:, 2] < STEP, a * np.hypot(q[:, 0], self.R0 + q[:, 1]), 0.0)
                return np.array((max(0.0, float(into.max()) - slack), 0.0, max(0.0, float(-q[:, 2].min()) - slack)))
        return np.array((0.0, 0.0, max(0.0, up - slack)))

    def aside(self, q, t, s, r=0.0):
        """How far places (.. x 3, flesh r round them) are out over the lane's edges: (on its left, on its right), m."""
        far = np.hypot(q[..., 0], self.R0 + q[..., 1])
        a = np.arctan2(-q[..., 0], self.R0 + q[..., 1]) * far
        out = []
        for side, way, room in (("l", -a, ROOM_L), ("r", a, ROOM_R)):
            lim = np.interp(q[..., 2], *zip(*room)) * far / LANE_R
            for on, t0, t1, much in self.beyond[s]:
                if on == side:
                    lim = lim + much * smooth5((t - t0) / .35) * smooth5((t1 - t) / .35)
            out.append(np.maximum(way + r - lim, 0.0))
        return out

    def wants(self, t):
        c = {"root": self.root(t), "pelvis": (self.ch("pr", t), self.ch("pf", t), self.ch("pu", t) + self.lift(t)),
             "prot": (self.ch("pb", t), self.ch("pl", t), self.ch("pt", t)),
             "spine": (self.ch("sb", t), self.ch("sl", t), self.ch("st", t)),
             "head": (self.ch("hb", t), self.ch("hl", t), self.ch("ht", t))}
        for s in SIDES:
            c["clav_" + s] = (self.ch("cu" + s, t), self.ch("cf" + s, t))
        return c

    def at_frame(self, q, t):
        """A row's value between its frames."""
        x = min(max(t * FPS, 0.0), len(q) - 1.0)
        a = int(x)
        b = min(a + 1, len(q) - 1)
        return q[a] + (q[b] - q[a]) * (x - a)

    def lift(self, t):
        q = getattr(self, "_lift", None)
        return 0.0 if q is None else float(self.at_frame(q, t))

    # ------------------------------------------------------------------ solving a frame

    def rounds(self):
        """Each hand's way from one place to the next, by its palm about the forearm: where it goes round the way no arm goes."""
        out = []
        for s in SIDES:
            a = self.palms(s)[0]
            jump = np.nonzero(np.abs(np.diff(a)) > 180)[0]
            if len(jump):
                out.append("%s: %s" % (s, ", ".join("%.2f s (%.0f -> %.0f)" % (self.ts[k], a[k], a[k + 1]) for k in jump)))
        return " / ".join(out)

    def frame(self, t, fingers=None):
        rig = self.rig
        i, h = rig.i, rig.h
        c = self.wants(t)
        G = np.tile(np.eye(3), (rig.n, 1, 1))
        p = np.zeros((rig.n, 3))
        rr, rf, ry = c["root"]
        G[0], p[0] = yaw(ry), B(rr, rf, 0)
        c["headG"] = self.head_turn(t, c, G, p)
        rig.trunk(c, G, p)
        spaces = {"P": (G[i["hips"]], p[i["hips"]]), "B": (G[i["spine_02"]], p[i["spine_02"]]),
                  "C": (G[i["spine_03"]], p[i["spine_03"]]), "H": (G[i["head"]], p[i["head"]]), "R": (G[0], p[0])}
        for s in SIDES:
            q = i["clavicle_" + s]
            # (the left shoulder's place on either side: the right joint lies further ahead, the model is not its own mirror image)
            spaces["S" + s] = (G[0], p[q] + G[i["spine_03"]] @ (h[i["upperarm_l"]] * (SX[s], 1, 1) - h[q]))
        for s in SIDES:
            T, Gf, toe = self.foot_at(s, t, spaces)
            c["foot_" + s] = (T, Gf, toe)
            # the knee: ahead under a standing leg, up under one stretched ahead, back over one held up - and out by its channel
            a = math.radians(self.ch("k" + s, t))
            g = G[i["hips"]]
            d = g.T @ (T - p[i["hips"]]) - (h[i["thigh_" + s]] - h[i["hips"]])
            q = math.atan2(-d[1], -d[2]) if d[1] ** 2 + d[2] ** 2 > .04 else 0.0
            if q < -1.2:
                q = -1.2
            c["kneeask_" + s] = g @ np.array((SX[s] * math.sin(a), -math.cos(a) * math.cos(q), math.cos(a) * math.sin(q) + .05))
            c["knee_" + s] = c["kneeask_" + s] if self.bow.get(s) is None else self.at_frame(self.bow[s], t)
            spaces["F" + s] = (Gf, T)
        c["spaces"] = spaces
        for s in SIDES:
            at, Gh = self.hand_at(s, t, spaces)
            if self.fixed.get(s) is not None:
                at = at + self.at_frame(self.fixed[s], t)
            if self.low.get(s) is None:                                                # one that stands has its height
                self.raw[s] = low = self.push(at + rig.stand["flat"][s] @ Gh.T, .5) * self.loose(s, t)
            else:
                low = self.at_frame(self.low[s], t)
            at = at + low
            c["hand_" + s] = (at, Gh)
            c["elbow_" + s] = self.pole(s, t, G[i["spine_03"]]) if self.way.get(s) is None else self.at_frame(self.way[s], t)
            # the shoulder goes with the arm: up as it reaches over the shoulder's height, forward as it reaches ahead
            S = spaces["S" + s][1]
            d = G[i["spine_03"]].T @ (at - S)
            far = np.linalg.norm(d)
            up = math.degrees(math.asin(np.clip(d[2] / max(far, 1e-6), -1, 1)))
            fw = -d[1] / max(far, 1e-6)
            cu, cf = c["clav_" + s]
            c["clav_" + s] = (cu + 26 * smooth5((up + 25) / 105), cf + 17 * smooth5((fw - .1) / .9) * smooth5((far - 1.2) / 1.4))
            c["curl_" + s] = fingers[s] if fingers is not None else self.shape_at(s, t)
        return c

    def pole(self, s, t, chest):
        """The way its elbow is asked to point."""
        e = self.el[s](t)
        return chest @ np.array((SX[s] * e[0], -e[1], e[2]))

    def bends_round(self, ts):
        """The elbow's swing about the line from the shoulder to the wrist, the knee's about the hip's to the ankle. Where that line comes
        to point the way the joint is asked to, the asking says nothing and it would whip round: it is taken there from the frames
        before and after instead."""
        i = self.rig.i
        for s in SIDES:
            asked = [self.pole(s, t, self.G[k, i["spine_03"]]) for k, t in enumerate(ts)]
            self.way[s] = self.swung(ts, s, asked)
            self.bow[s] = self.round(ts, self.p[:, i["thigh_" + s]], self.p[:, i["foot_" + s]], self.knees[s], 2.2)

    def round(self, ts, S, T, asked, wide):
        n = len(ts)
        u = (T - S) / np.linalg.norm(T - S, axis=1, keepdims=True)
        ang, much, E = np.zeros(n), np.zeros(n), np.zeros((n, 3))
        e = None
        for k in range(n):
            q = unit(asked[k])
            d = q - u[k] * q.dot(u[k])
            much[k] = np.linalg.norm(d)
            if e is None:
                e = unit(d)
            else:                                     # the frame before's, carried along with the limb
                ax = np.cross(u[k - 1], u[k])
                e = rot(ax, math.degrees(math.asin(min(1.0, np.linalg.norm(ax))))) @ e
                e = unit(e - u[k] * e.dot(u[k]))
            E[k] = e
            ang[k] = math.atan2(d.dot(np.cross(u[k], e)), d.dot(e))
        ang = np.unwrap(ang)
        K = np.exp(-.5 * ((np.arange(n)[:, None] - np.arange(n)[None]) / wide) ** 2) * (much[None] ** 2 + 1e-4)
        soft = (K @ ang) / K.sum(1)
        end = np.array([smooth5(min(t, ts[-1] - t) / .22) for t in ts])
        ang = ang + (soft - ang) * end
        return np.array([E[k] * math.cos(a) + np.cross(u[k], E[k]) * math.sin(a) for k, a in enumerate(ang)])

    def swung(self, ts, s, asked):
        """The elbow's swing about the line from the shoulder to the wrist, the whole move at once: near the way it is asked to point,
        but inside its own lane, out of its own trunk and head and over the floor, with the hand (as it is turned) no further round
        its forearm than an arm goes - palm up the elbow comes in under it, palm down it goes out - and never whipping round: the
        cheapest way through all frames. At its two ends just as asked: there every move is in the same pose."""
        rig, i, n = self.rig, self.rig.i, len(ts)
        S, T = self.p[:, i["upperarm_" + s]], self.p[:, i["hand_" + s]]
        l1, l2 = rig.len_["arm_" + s]
        D = np.clip(np.linalg.norm(T - S, axis=1), abs(l1 - l2) + .05, (l1 + l2) * .9985)
        u = (T - S) / np.linalg.norm(T - S, axis=1, keepdims=True)
        along = (l1 * l1 - l2 * l2 + D * D) / (2 * D)
        rho = np.sqrt(np.maximum(l1 * l1 - along * along, 1e-4))
        th = np.radians(np.arange(-180, 180, 6.0))
        E, want, much, cost = np.zeros((n, 3)), np.zeros(n), np.zeros(n), np.zeros((n, len(th)))
        e = None
        for k in range(n):
            q = unit(asked[k])
            d = q - u[k] * q.dot(u[k])
            much[k] = np.linalg.norm(d)
            if e is None:
                e = unit(d)
            else:                                     # the frame before's, carried along with the arm
                ax = np.cross(u[k - 1], u[k])
                e = rot(ax, math.degrees(math.asin(min(1.0, np.linalg.norm(ax))))) @ e
                e = unit(e - u[k] * e.dot(u[k]))
            E[k] = e
            f = np.cross(u[k], e)
            want[k] = math.atan2(d.dot(f), d.dot(e))
            at = S[k] + u[k] * along[k] + rho[k] * (np.cos(th)[:, None] * e + np.sin(th)[:, None] * f)
            c = .10 * much[k] ** 2 * ((th - want[k] + math.pi) % (2 * math.pi) - math.pi) ** 2
            cost[k] = c + sum(self.elbow_cost(s, k, ts[k], S[k], at, T[k]).values())
        m = len(th)
        ends = (0, 1, n - 2, n - 1)
        for k in ends:
            cost[k] = 1e4 * ((th - want[k] + math.pi) % (2 * math.pi) - math.pi) ** 2
        steps = np.arange(-5, 6)                       # at most 30 degrees a frame
        best, back = cost[0].copy(), np.zeros((n, m), int)
        for k in range(1, n):
            come = np.stack([np.roll(best, q) + 3.0 * (q * th[1] - q * th[0]) ** 2 for q in steps])
            back[k] = come.argmin(0)
            best = come.min(0) + cost[k]
        ang, j = np.zeros(n), int(best.argmin())
        way = 0.0
        for k in range(n - 1, -1, -1):
            ang[k] = th[j] + way
            q = steps[back[k, j]]
            if k:
                if j - q < 0:
                    way -= 2 * math.pi
                elif j - q >= m:
                    way += 2 * math.pi
                j = (j - q) % m
        for k in ends:                                 # (between two of the ways tried)
            ang[k] += (want[k] - ang[k] + math.pi) % (2 * math.pi) - math.pi
        ker = np.array((1, 3, 6, 9, 10, 9, 6, 3, 1)) / 48.0
        ang = np.convolve(np.concatenate((2 * ang[0] - ang[4:0:-1], ang, 2 * ang[-1] - ang[-2:-6:-1])), ker, "valid")
        return np.array([E[k] * math.cos(a) + np.cross(u[k], E[k]) * math.sin(a) for k, a in enumerate(ang)])

    def elbow_cost(self, s, k, t, S, at, T):
        """What an elbow at each of these places costs at frame k: {hand, lane, body, floor}."""
        F, Gh = self.forearm(S, at, T), self.G[k, self.rig.i["hand_" + s]]
        q = self.palm_turn(s, F, Gh)
        bend = np.degrees(np.arccos(np.clip(F[..., 2] @ (Gh @ self.rig.hand_k[s]), -1, 1)))
        out = {"hand": .8 * self.held_true(s, t) * (np.radians(np.maximum(np.abs(q - 90) - 75, 0)) ** 2 + np.radians(np.maximum(bend - 60, 0)) ** 2)}
        # the elbow, along the forearm, along the upper arm (that lies by its side)
        xs = np.concatenate((at, at * .67 + T * .33, at * .33 + T * .67, at * .5 + S * .5))
        near = np.repeat((.28, .30, .26, -.10), len(at))
        far = self.rig.body.far(self.G[k], self.p[k], xs)[0]
        both = lambda v: v.reshape(4, -1).sum(0)
        out["body"] = 25 * both(np.maximum(near - far, 0) ** 2)
        out["floor"] = 40 * both(np.maximum(self.floor(xs) + .34 - xs[:, 2], 0) ** 2)
        if self.R0 is not None:
            a, b = self.aside(xs, t, s, .28)
            out["lane"] = 20 * both((a + b) ** 2)
        return out

    # ------------------------------------------------------------------ the hand on its arm

    @staticmethod
    def forearm(S, E, T):
        """The forearm's own frame (columns; or a row of them): the way it folds, across that, along it. From shoulder, elbow, wrist."""
        up, f = E - S, T - E
        up, f = (v / np.linalg.norm(v, axis=-1, keepdims=True) for v in (up, f))
        fold = f * (f * up).sum(-1, keepdims=True) - up
        fold = fold / np.maximum(np.linalg.norm(fold, axis=-1, keepdims=True), 1e-9)
        return np.stack((fold, np.cross(f, fold), f), -1)

    def palm_turn(self, s, F, Gh):
        """How far a forearm (or each of a row of them) is turned for a hand so turned: 0 the palm up (toward the way the elbow folds), 90
        the thumb up, 180 the palm down; -90 .. 270: half a turn from thumb up is where no arm goes."""
        D = np.einsum("...ji,jk->...ik", F, Gh @ self.rig.hand_0[s].T)
        a = 2 * np.degrees(np.arctan2(D[..., 1, 0] - D[..., 0, 1], 1 + np.trace(D, axis1=-2, axis2=-1)))
        return (a * SX[s] + 90) % 360 - 90

    def on_arm(self, s, F, Gh):
        """The hand's turn as an arm makes it: the forearm's turn, and the wrist's bend from there (3x3)."""
        a = float(self.palm_turn(s, F, Gh))
        return a, rot((0, 0, 1), -a * SX[s]) @ F.T @ Gh @ self.rig.hand_0[s].T

    def by_arm(self, s, F, a, bend):
        return F @ rot((0, 0, 1), a * SX[s]) @ bend @ self.rig.hand_0[s]

    def palms(self, s):
        """Every frame's forearm turn and wrist bend (degrees)."""
        i = self.rig.i
        F = self.forearm(self.p[:, i["upperarm_" + s]], self.p[:, i["lowerarm_" + s]], self.p[:, i["hand_" + s]])
        q = [self.on_arm(s, F[k], self.G[k, i["hand_" + s]]) for k in range(len(F))]
        return np.array([a for a, _b in q]), np.array([math.degrees(math.acos(np.clip((np.trace(b) - 1) / 2, -1, 1))) for _a, b in q])

    def flights(self, ts):
        """How every hand is turned on its way from one place to the next: by its forearm and its wrist, from how they are as it leaves to
        how they are to be as it comes there - as an arm does it: the hand goes along with the arm and turns the way round a forearm
        can. (Between the two ways it is turned in the world, the shortest way would often be round the back.)"""
        i = self.rig.i
        for s in SIDES:
            F = self.arms[s] = self.forearm(self.p[:, i["upperarm_" + s]], self.p[:, i["lowerarm_" + s]], self.p[:, i["hand_" + s]])
            for L in self.hands[s][1:]:
                if L.d <= 0:
                    continue
                k0 = min(max(int(round(L.t * FPS)), 0), len(ts) - 1)
                k1 = min(max(int(round((L.t + L.d) * FPS)), 0), len(ts) - 1)
                L.x["arm"] = (self.on_arm(s, F[k0], self.G[k0, i["hand_" + s]]),
                              self.on_arm(s, F[k1], self.hand_layer(L, s, ts[k1], self.around[k1])[1]))

    GO, COME = .34, .66                       # held to where it leaves until this much of the way .. to where it comes from there on

    def held_true(self, s, t):
        """How much the hand's turn is given by a place in the world now (1), not by its arm (0)."""
        out = 1.0
        for L in self.hands[s]:
            if t < L.t:
                break
            x = (t - L.t) / L.d if L.d > 0 else 1.0
            out = max(out * (1 - smooth5(x / self.GO)), smooth5((x - self.COME) / (1 - self.COME))) if x < 1 else 1.0
        return out

    def head_turn(self, t, c, G, p):
        """The head's turn: its own channels, or toward what it looks at (never more than its neck allows)."""
        own = G[0] @ euler(*c["head"])
        cur = own
        for t0, d, v in self.head_to:
            if t < t0 or (t == t0 and d > 0):
                break
            w = smooth5((t - t0) / d) if d > 0 else 1.0
            if v is None:
                want = own
            else:
                if callable(v):
                    v = v(t)
                eye = p[0] + G[0] @ B(c["pelvis"][0], c["pelvis"][1] + .9, c["pelvis"][2] + 2.6)
                g = G[0].T @ (B(*v) - eye)
                flat_ = math.hypot(g[0], g[1])
                y = math.degrees(math.atan2(-g[0], -g[1]))
                b = math.degrees(math.atan2(-g[2], flat_))
                y, b = max(-62, min(62, y)), max(-30, min(52, b))
                want = G[0] @ euler(b, c["head"][1], y)
            cur = slerp3(cur, want, w)
        return cur

    def foot_at(self, s, t, spaces):
        out = None
        for L in self.feet[s]:
            if out is not None and t <= L.t:
                break
            P, Gf, pi = self.foot_layer(L, s, t, spaces)
            x = (t - L.t) / L.d if L.d > 0 else 1.0
            if out is None or x >= 1:
                out = (P, Gf, pi)
                continue
            w = glide(x)
            P0, G0, p0 = out
            swing = L.x["peel"] * bump(min(1.0, x * 1.65)) + L.x["land"] * bump(max(0.0, (x - .45) / .55))
            via = spaces["R"][0] @ np.array((SX[s] * L.via[0], -L.via[1], L.via[2]))
            out = (P0 + (P - P0) * w + via * bump(x ** .88), slerp3(G0, Gf, w) @ pitch(swing), p0 + (pi - p0) * w + swing)
        P, Gf, pi = out
        toe = self.ch("toe" + s, t) + max(0.0, min(38.0, pi)) * .9
        # never under the floor: the sole's and the toes' own skin
        heel, toes, ball = self.rig.sole[s]
        q = np.concatenate((heel @ Gf.T, (ball + toes @ pitch(-toe).T) @ Gf.T)) + P
        low = self.under(q)
        if low > .02:
            P = P + np.array((0, 0, low - .02))
        return P, Gf, toe

    def foot_layer(self, L, s, t, spaces):
        o, f, u = L.pos(t)
        p_, l_, y_ = L.a(t)
        E = euler(p_, -SX[s] * l_, -SX[s] * y_)
        ank = self.rig.h[self.rig.i["foot_" + s]][2]
        if L.space == "W":
            r, ff, y = self.root(L.x["at"])
            Gr = yaw(y)
            # heel up: it turns on the ball; toes up: on the heel - the sole's place stays
            piv = np.array((0, -.62, 0.0)) if p_ > 0 else np.array((0, .26, 0.0))
            Ey, Ep = euler(0, 0, -SX[s] * y_), euler(p_, -SX[s] * l_, 0)
            P = B(r, ff, 0) + Gr @ (np.array((SX[s] * o, -f, u)) + Ey @ (piv + Ep @ (np.array((0, 0, ank)) - piv)))
            return P, Gr @ E, p_
        Gs, ps = spaces[L.space]
        return ps + Gs @ np.array((SX[s] * o, -f, u)), Gs @ E, 0.0

    def hand_at(self, s, t, spaces):
        out = None
        for L in self.hands[s]:
            if out is not None and t <= L.t:
                break
            P, Gh = self.hand_layer(L, s, t, spaces)
            x = (t - L.t) / L.d if L.d > 0 else 1.0
            if out is None or x >= 1:
                out = (P, Gh)
                continue
            w = glide(x)
            via = spaces["R"][0] @ np.array((SX[s] * L.via[0], -L.via[1], L.via[2]))
            if L.x.get("arm") is None:
                turn = slerp3(out[1], Gh, w)
            else:
                (a0, b0), (a1, b1) = L.x["arm"]
                F = self.at_frame(self.arms[s], t)
                F = np.stack((unit(F[:, 0]), unit(F[:, 1]), unit(F[:, 2])), 1)
                turn = self.by_arm(s, F, a0 + (a1 - a0) * w, slerp3(b0, b1, w))
                turn = slerp3(slerp3(out[1], turn, smooth5(x / self.GO)), Gh, smooth5((x - self.COME) / (1 - self.COME)))
            out = (out[0] + (P - out[0]) * w + via * bump(x), turn)
        return out

    def hand_layer(self, L, s, t, spaces):
        rig = self.rig
        o, f, u = L.pos(t)
        kd, md = (np.array((SX[s] * v[0], -v[1], v[2])) for v in (L.a(t), L.b(t)))
        if L.space == "W":
            r, ff, y = self.root(L.x["at"])
            Gs, ps = yaw(y), B(r, ff, 0)
        else:
            Gs, ps = spaces["S" + s] if L.space == "S" else spaces["F" + s] if L.space == "F" else spaces[L.space]
        Gh = Gs @ rig.hand_turn(s, kd, md)
        P = ps + Gs @ np.array((SX[s] * o, -f, u))
        if L.ref == "palm":
            P = P - Gh @ rig.palm_c[s]
        elif L.ref == "back":
            P[2] -= float((rig.stand["back"][s] @ Gh[2]).min())
        elif L.ref in ("flat", "fist"):
            # planted: the middle of what stands on the floor at pos, and its lowest skin just on it
            z = P[2]
            P = P - Gh @ rig.plant[L.ref][s]
            P[2] = z - float((rig.stand[L.ref][s] @ Gh[2]).min())
        return P, Gh

    def touching(self, s, t):
        """The layer that is on some skin now and how much (0 .. 1)."""
        best = (None, 0.0)
        for L in self.hands[s]:
            if t < L.t:
                break
            x = smooth5((t - L.t) / L.d) if L.d > 0 else 1.0
            best = (L, x) if L.x["touch"] else (best[0], best[1] * (1 - x))
        return best

    def stands(self, s, t):
        """What the hand stands on now ("fist", "flat", "wrist" ..): its last layer half in."""
        out = None
        for L in self.hands[s]:
            if out is None or t >= L.t + L.d * .5:
                out = L.ref
        return out

    def shape_at(self, s, t):
        """The shape asked of the fingers (each finger LAG later, but together at the move's ends): 4 x 3 angles, 4 spreads."""
        w = smooth5(min(1.0, max(0.0, min(t, self.T - t) / .3)))
        out = np.zeros(16)
        for f in range(4):
            tt = t - LAG[f] * w
            cur, over = None, 0.0
            for t0, d, a, sp, who in self.shape[s]:
                if who is not None and f not in who:
                    continue
                if cur is not None and tt <= t0:
                    break
                v = np.append(a[f], sp[f])
                x = 1.0 if cur is None or d <= 0 else (tt - t0) / d
                way = 0.0
                if cur is not None and d > 0 and who is None and (sp[0] < OVER) != (over < OVER):
                    way = bump(x) if f == 0 else 0.0     # a fist: the fingers fold first, the thumb round and over them; and it is off them first
                    if sp[0] < OVER:
                        x = (x - .42) / .58 if f == 0 else x / .72
                    else:
                        x = x / .58 if f == 0 else (x - .28) / .72
                k = smooth5(x)
                cur = v if cur is None else cur + (v - cur) * k + ROUND * way
                over = sp[0] if who is None else over
            out[f * 3:f * 3 + 3] = cur[:3]
            out[12 + f] = cur[3]
        return out

    # ------------------------------------------------------------------ the whole move

    def run(self):
        """Solves every frame: G, p (n frames x bones), the fingers' angles and the notes."""
        self.tracks()
        n = int(math.ceil(self.T * FPS - 1e-6)) + 1           # the last frame at or past its end, where it rests
        self.ts = ts = [k / FPS for k in range(n)]
        if self.keys.get("gnd"):
            self.settle(ts)
        # hands on the body's skin: the palm brought to its gap off the skin (one pass more for what that moves)
        if any(L.x["touch"] for s in SIDES for L in self.hands[s]):
            for _ in range(2):
                self.to_skin(ts)
        # over the floor and the step beside it: up in time, down again after
        raw = []
        for t in ts:
            self.frame(t)
            raw.append((self.raw["l"], self.raw["r"]))
        raw = np.array(raw)
        self.low = {s: still(np.stack([early(raw[:, k, c], .085) for c in range(3)], 1), (1, 2, 3, 2, 1)) for k, s in enumerate(SIDES)}
        # where the hands go and where the elbows do, turn about: each of them seen with the other as it is now
        self.solve_all(ts, "ask")
        self.bends_round(ts)
        self.solve_all(ts, "ask")
        self.flights(ts)
        for n in range(3):
            self.solve_all(ts, None if n else "ask")                       # (the fingers as they give way take their own room)
            if self.bowl is not None:
                self.carry(ts)
            self.clear(ts)
            self.solve_all(ts, self.fingers)
            self.bends_round(ts)
            self.solve_all(ts, self.fingers)
            self.flights(ts)
        self.solve_all(ts)
        for s in SIDES:                              # what is still in the floor: the hand as it is, its fingers let be
            self.fixed[s] += self.out_of_floor(s, ts)
        self.solve_all(ts, self.fingers)
        return self

    def solve_all(self, ts, fingers=None):
        """fingers: as they are to be (None: as asked for, but for what they give way to; "ask": just as asked for)."""
        rig, i = self.rig, self.rig.i
        cs = [self.frame(t) for t in ts]
        self.knees = {s: [c["kneeask_" + s] for c in cs] for s in SIDES}
        self.around = [c["spaces"] for c in cs]
        asked = fingers == "ask"
        ask = {s: self.swing(s, ts, [c["hand_" + s] for c in cs]) for s in SIDES} if asked or fingers is None else fingers
        fingers = ask if asked else fingers
        got = {s: [] for s in SIDES}
        self.G, self.p, self.notes = [], [], []
        for k, t in enumerate(ts):
            for s in SIDES:
                cs[k]["curl_" + s] = ask[s][k]
            G, p, note = rig.solve(cs[k])
            self.G.append(G)
            self.p.append(p)
            self.notes.append(note)
            for s in SIDES if fingers is None else ():
                L, w = self.touching(s, t)
                on = L is not None and w > .02
                skin = rig.skin(G, p, rig.touch[L.x["touch"]]) if on else None
                got[s].append(ask[s][k] if ask[s][k][3:12].mean() > 70 else                                     # a fist stays shut
                              self.close(s, ask[s][k], G[i["hand_" + s]], p[i["hand_" + s]], skin, w if on else 0.0))
        self.fingers = fingers or {s: self.give(ask[s], np.array(got[s])) for s in SIDES}
        for k in range(len(ts)):
            for s in SIDES:
                rig.curl(self.G[k], self.p[k], s, self.fingers[s][k])
        self.G, self.p = np.array(self.G), np.array(self.p)

    def give(self, ask, got, rate=7.5):
        """What the fingers gave way to (floor, skin), begun early and let go late, so no joint has to snap: at every frame at least
        as much as the contact asked, changing no faster than `rate` degrees a frame (three joints at once: a fingertip some 12 m/s).
        At its two ends no more than the contact asks: there it is in the pose the move before ends in and the next begins in."""
        d = got - ask
        n = len(d)
        gap = np.abs(np.arange(n)[:, None] - np.arange(n)[None])[:, :, None] * rate
        back = (np.minimum(d, 0)[None] + gap).min(1)
        fore = (np.maximum(d, 0)[None] - gap).max(1)
        end = np.array([smooth5(min(1.0, min(k, n - 1 - k) / 7)) for k in range(n)])[:, None]
        return ask + d + (still(np.minimum(back, 0) + np.maximum(fore, 0), (1, 2, 1)) - d) * end

    def loose(self, s, t, stands=("flat", "fist", "back")):
        """How free the hand is to go round things: 0 while it is planted (stands: on what) or carries, 1 on its way."""
        held = lambda L: L.x["exact"] or L.space == "W" and (L.ref in stands or callable(L.pos) and not isinstance(L.pos, Track))
        prev, out = None, 1.0
        for L in self.hands[s]:
            if prev is not None and t < L.t:
                break
            x = (t - L.t) / L.d if L.d > 0 else 1.0
            if x >= 1:
                out = 0.0 if held(L) else 1.0
            else:
                out = (smooth5(x / .4) if prev is None or held(prev) else 1.0) * (smooth5((1 - x) / .4) if held(L) else 1.0)
            prev = L
        return out

    def clear(self, ts):
        """A hand on its way kept out of the body: where it would go through, it goes round, over the floor and in its own lane (but one
        on its back or carrying: offer and carry have set its skin where it is). Its path is a springy band: pushed out where it is in
        something, held where the hand is planted, and bending as little as it can between - so it sets out on its way round early."""
        rig, n = self.rig, len(ts)
        bend = np.diff(np.eye(n), 2, axis=0)
        bend = 40.0 * bend.T @ bend
        for s in SIDES:
            mine = rig.bare[s][::5]
            if self.fixed.get(s) is None:
                self.fixed[s] = np.zeros((n, 3))
            free = np.array([self.loose(s, t) for t in ts])
            on = np.array([self.touching(s, t)[1] for t in ts])
            Q = {k: rig.skin(self.G[k], self.p[k], mine) for k in np.nonzero(free > 0)[0]}
            v, want, hold = np.zeros((n, 3)), np.zeros((n, 3)), np.where(free <= .02, 1e4, .002 + .5 * on)
            for _ in range(10):
                for k, q in Q.items():
                    q, d = q + v[k], np.zeros(3)
                    if on[k] < .98:
                        far, out = rig.body.far(self.G[k], self.p[k], q)
                        z = far < -.03
                        if z.any():
                            d = unit((out[z] * -far[z][:, None]).sum(0)) * np.percentile(-far[z], 92) * (1 - on[k])
                    if self.R0 is not None:
                        a, b = (float(np.percentile(x, 95)) for x in self.aside(q, ts[k], s))
                        d[0] += (b - a) * .6                                     # (rig axes: + is to its left)
                    d += self.push(q, slack=.01)
                    d *= free[k]
                    if np.linalg.norm(d) > .01:
                        want[k], hold[k] = v[k] + d, max(hold[k], 1.0)
                v = np.linalg.solve(np.diag(hold) + bend, hold[:, None] * want)
            self.fixed[s] += v + self.out_of_floor(s, ts, v)

    def out_of_floor(self, s, ts, moved=None):
        """How far this hand (moved so far) is to go to be out of the floor and of the step beside it, every frame, begun early."""
        free = np.array([self.loose(s, t, ("back",)) * smooth5(min(1.0, min(k, len(ts) - 1 - k) / 4)) for k, t in enumerate(ts)])
        q = np.zeros((len(ts), 3))
        for k in np.nonzero(free > 0)[0]:
            v = self.rig.skin(self.G[k], self.p[k], self.rig.bare[s][::2])
            q[k] = self.push(v if moved is None else v + moved[k], slack=.01)
        return np.stack([over(q[:, c], .085) for c in range(3)], 1) * free[:, None]

    def settle(self, ts):
        """Lying, sitting, rolling (channel gnd 1): the body let down or up until its trunk is just on the floor (its legs kick free
        of it: with them it would bob on every kick)."""
        rig = self.rig
        mask = rig.part["trunk"] | rig.part["head"]
        self._lift = np.zeros(len(ts))
        for _ in range(3):
            d = np.zeros(len(ts))
            for k, t in enumerate(ts):
                w = self.tr["gnd"](t)
                if w > 0:
                    G, p, _n = rig.solve(self.frame(t))
                    d[k] = -rig.skin(G, p, mask)[:, 2].min() * w
            self._lift = still(self._lift + d)
        if self.tr["gnd"](0) <= 0:
            self._lift[0] = 0.0

    def to_skin(self, ts):
        """The palms that lie on some skin set at their gap off it. Measured while they are there; on the way there that comes in with
        the hand, on the way off it goes out with it (measured then too, it would hold the hand back)."""
        for s in SIDES:
            Ls = self.hands[s]
            if not any(L.x["touch"] for L in Ls):
                continue
            add = np.zeros((len(ts), 3))
            for a, L in enumerate(Ls):
                if not L.x["touch"]:
                    continue
                on, nx = L.t + L.d, Ls[a + 1] if a + 1 < len(Ls) else None
                ks = [k for k, t in enumerate(ts) if t >= on - 1e-6 and (nx is None or t <= nx.t + 1e-6)] or [min(len(ts) - 1, int(round(on * FPS)))]
                V = np.array([self.off_skin(s, L, ts[k]) for k in ks])
                ok = np.nonzero(~np.isnan(V[:, 0]))[0]
                if len(ok) == 0:
                    continue
                V = still(np.stack([np.interp(np.arange(len(ks)), ok, V[ok, c]) for c in range(3)], 1), (1, 2, 1))
                for k, t in enumerate(ts):
                    w = 0.0 if t <= L.t else 1.0 if k >= ks[0] else glide((t - L.t) / L.d)
                    if nx is not None and t > nx.t:
                        w *= 1 - (glide((t - nx.t) / nx.d) if nx.d > 0 else 1.0)
                    if w > 0:
                        add[k] += V[min(max(k - ks[0], 0), len(ks) - 1)] * w
            self.fixed[s] = add if self.fixed.get(s) is None else self.fixed[s] + add

    def off_skin(self, s, L, t):
        """How far this palm is to be moved now to be at its gap off the skin before it (NaN: none there)."""
        rig, i = self.rig, self.rig.i
        G, p, _n = rig.solve(self.frame(t))
        Gh = G[i["hand_" + s]]
        free = self.palm_gap(s, Gh, p[i["hand_" + s]], rig.skin(G, p, rig.touch[L.x["touch"]]))
        if free is None:
            return np.full(3, np.nan)
        return Gh @ rig.hand_m[s] * (free - (L.x["gap"](t) if L.x["gap"] is not None else 0.0))

    def carry(self, ts):
        """The hands under a bowl's floor (way: its middle; turn): each brought up or down until its own skin is at that floor."""
        rig = self.rig
        way, turn, t0, t1 = self.bowl
        n = len(ts)
        for s in ("r",):
            if self.fixed.get(s) is None:
                self.fixed[s] = np.zeros((n, 3))
            d = np.full(n, np.nan)
            for k, t in enumerate(ts):
                if t0 <= t <= t1:
                    d[k] = self.gap(s, k, t, way, turn)
                    if way(t)[2] < .7:               # never down under the floor it slides over (past its step's edge that is a step lower)
                        q = self.hand_skin(s, k)     # (its cuff of hair may brush it)
                        hair = .30 * np.clip((.55 - np.linalg.norm(q - self.p[k][rig.i["hand_" + s]], axis=1)) / .25, 0, 1)
                        d[k] = np.fmax(d[k], float((self.floor(q) - q[:, 2] - hair).max()))
            ok = np.nonzero(~np.isnan(d))[0]
            if len(ok) == 0:
                continue
            q = np.interp(np.arange(n), ok, d[ok])
            w = np.array([smooth5((t - t0) / .12 + .02) * smooth5((t1 - t) / .12 + .02) if t0 <= t <= t1 else 0.0 for t in ts])
            end = np.array([smooth5(min(k, n - 1 - k) / 4) for k in range(n)])                  # (the ends as every move's)
            self.fixed[s][:, 2] += (still(self.fixed[s][:, 2] + q * w) - self.fixed[s][:, 2]) * end

    def gap(self, s, k, t, way, turn, off=(0.0, 0.0), side=0.0, rad=.42):
        """The bowl's floor over this hand's own skin there (+: the skin is too low). NaN: no skin under it."""
        c, a = way(t), turn(t)
        Y = yaw(a)
        mid = B(c[0], c[1], 0) + Y @ B(-SX[s] * side + off[0], off[1], 0)
        q = self.hand_skin(s, k)
        z = np.hypot(q[:, 0] - mid[0], q[:, 1] - mid[1]) < rad
        return c[2] - float(np.percentile(q[z, 2], 85)) if z.sum() >= 5 else np.nan

    def hand_skin(self, s, k):
        return self.rig.skin(self.G[k], self.p[k], self.rig.part["hand_" + s])

    def palm_gap(self, s, Gh, wrist, skin):
        """How far the palm's face is from the skin before it (along the palm's normal)."""
        rig = self.rig
        q = self.near(s, Gh, wrist, skin)
        if q is None:
            return None
        best = None
        for a in (.45, .75, 1.05, 1.35):
            for b in (-.3, 0.0, .3):
                z = (np.abs(q[:, 0] - a) < .2) & (np.abs(q[:, 1] - b) < .2)
                if z.any():
                    d = np.percentile(q[z, 2], 12) - rig.palm_m(s, a)
                    best = d if best is None else min(best, d)
        return best

    def near(self, s, Gh, wrist, skin):
        """The skin before the palm, in the hand's own coordinates (along its fingers, toward its ring finger, out of the palm)."""
        q = (skin - wrist) @ Gh @ self.rig.hand_axes[s]
        z = (q[:, 0] > -.3) & (q[:, 0] < 3.0) & (np.abs(q[:, 1]) < 1.6) & (q[:, 2] > -1.2) & (q[:, 2] < 2.6)
        return q[z] if z.sum() > 6 else None

    # ------------------------------------------------------------------ fingers

    def swing(self, s, ts, hand):
        """The shape asked for plus what the hand's own movement does to loose fingers: they trail behind it and swing on."""
        n = len(ts)
        ask = np.array([self.shape_at(s, t) for t in ts])
        if n < 5:
            return ask
        rig, dt = self.rig, 1.0 / FPS
        P = np.array([a + G @ rig.hand_k[s] * 1.5 for a, G in hand])                # the knuckles
        m = np.array([G @ rig.hand_m[s] for _a, G in hand])
        side = np.array([G @ np.cross(rig.hand_k[s], rig.hand_m[s]) for _a, G in hand])
        A = np.gradient(np.gradient(P, dt, axis=0), dt, axis=0)
        push = np.einsum("ij,ij->i", A, m)                                          # the knuckles pushed toward the palm's side
        W = np.zeros((n, 3))
        for k in range(1, n - 1):
            D = hand[k + 1][1] @ hand[k - 1][1].T
            W[k] = np.array((D[2, 1] - D[1, 2], D[0, 2] - D[2, 0], D[1, 0] - D[0, 1])) / 2 / (2 * dt)
        spin = np.gradient(np.einsum("ij,ij->i", W, side), dt)                       # turning toward the palm's side, its change
        push, spin = still(push), still(spin)
        out = ask.copy()
        soft = np.array([self.ch("soft" + s, t) for t in ts])
        for f in range(4):
            w0 = 2 * math.pi * (3.1, 2.9, 2.6, 2.35)[f]
            z = .55
            x = v = 0.0
            sub = 8
            h = dt / sub
            for k in range(n):
                force = -(push[k] / 1.0 + spin[k] * .8) * 57.3 * (.55 if f == 0 else 1.0)
                for _ in range(sub):
                    a = force - 2 * z * w0 * v - w0 * w0 * x
                    v += a * h
                    x += v * h
                e = min(1.0, max(0.0, min(ts[k], self.T - ts[k]) / .25))
                d = 26 * math.tanh(x / 26) * soft[k] * smooth5(e)
                out[k, f * 3:f * 3 + 3] += np.array((.55, .3, .2)) * d
        return out

    def chain(self, s, f, A, sp):
        """The points along a finger (the middle and the end of each joint's bone) from the wrist, in the hand's rest axes, for a
        batch of angles A (n x 3)."""
        rig = self.rig
        c = rig.chain[s][f]
        n = len(A)
        R1 = c["K"][0].turns(A[:, 0])
        if f == 0:
            R1 = c["up"].turns(np.broadcast_to(np.asarray(sp, float), (n,))) @ R1
        elif sp:
            R1 = rot(rig.hand_m[s], sp) @ R1
        R2 = R1 @ c["K"][1].turns(A[:, 1])
        R3 = R2 @ c["K"][2].turns(A[:, 2])
        q1 = c["at"]
        q2 = q1 + R1 @ c["d"][0]
        q3 = q2 + R2 @ c["d"][1]
        q4 = q3 + R3 @ c["d"][2]
        return np.stack((np.broadcast_to(q1, (n, 3)) * .5 + q2 * .5, q2, (q2 + q3) * .5, q3, (q3 + q4) * .5, q4), 1)

    def close(self, s, ask, Gh, wrist, skin, on=0.0):
        """Closes each finger from flat back (or, on its back on the floor, from curled in) to the shape asked for, until it touches:
        joints before the touch stay, the ones after go on. The floor always; a body's skin when the hand is on it."""
        rig = self.rig
        out = ask.copy()
        near = self.near(s, Gh, wrist, skin) if skin is not None else None
        ax = rig.hand_axes[s]
        up = Gh[2] @ rig.hand_m[s] > .15             # the palm up: the floor is behind the fingers
        hang = on < .6 and Gh[2] @ rig.hand_k[s] < -.5           # hanging: they open only as far as there is room under them
        for f, name in enumerate(FINGERS):
            thumb = f == 0
            sp = ask[12] if thumb else SX[s] * ask[12 + f] * (0, 1, 0, -1)[f]
            r = rig.pad[name]
            deep = r + (THICK - r) * smooth5((Gh[2] @ rig.hand_m[s] + .8) / .5)      # over the floor: not palm down, it is thicker
            want = ask[f * 3:f * 3 + 3]
            hi = want.copy()
            lo = np.minimum(np.maximum(want + np.array((48, 40, 28)), want), np.maximum(HI[f], want)) if up else np.minimum(LO[f], want)
            if hang:
                lo = np.maximum(HI[f] * (.5 if thumb else .9), want)
            if thumb:                                # its fourth angle: up and back from the palm
                lo, hi = np.append(lo, sp if hang else min(0.0, sp) if up else max(THUMB_UP, sp)), np.append(hi, sp)

            def free(A):
                q = self.chain(s, f, A[:, :3], A[:, 3] if thumb else sp)
                w = wrist + q @ Gh.T
                g = w[..., 2] - deep - self.floor(w)
                g = np.where(g < -.6, 9.0, g)        # beside a step, not under it
                if near is not None:
                    x = q @ ax
                    d = np.full(x.shape[:2], 9.0)
                    for b in range(6):
                        aa, bb = x[:, b, 0], x[:, b, 1]
                        dist = (near[None, :, 0] - aa[:, None]) ** 2 + (near[None, :, 1] - bb[:, None]) ** 2
                        mm = np.where(dist < .15 ** 2, near[None, :, 2], 9.0)
                        d[:, b] = np.partition(mm, 2, axis=1)[:, 2] - x[:, b, 2] - r
                    d = np.where(d < -1.1, 9.0, d)      # skin well behind the finger is not before it
                    g = np.minimum(g, d)
                return g

            if free(hi[None])[0].min() >= 0:
                continue
            a = lo.copy()
            start = 0
            while start < 3:
                def at(lam):
                    A = np.tile(a, (len(lam), 1))
                    A[:, start:3] = lo[start:3] + (hi[start:3] - lo[start:3]) * lam[:, None]
                    if thumb and start == 0:
                        A[:, 3] = lo[3] + (hi[3] - lo[3]) * lam
                    return A
                lam = np.linspace(0, 1, 13)
                g = free(at(lam))[:, start * 2:].min(1)
                bad = np.nonzero(g < 0)[0]
                if len(bad) == 0:
                    a = at(np.array([1.0]))[0]
                    break
                if bad[0] == 0:
                    a = at(np.array([0.0]))[0]
                    break
                l0, l1 = lam[bad[0] - 1], lam[bad[0]]
                for _ in range(2):
                    q = np.linspace(l0, l1, 7)
                    g = free(at(q))[:, start * 2:].min(1)
                    b = np.nonzero(g < 0)[0]
                    j = b[0] if len(b) else 6
                    l0, l1 = q[max(j - 1, 0)], q[j]
                a = at(np.array([l0]))[0]
                seg = int(np.argmin(free(at(np.array([l1])))[0][start * 2:])) // 2 + start
                start = seg + 1
            out[f * 3:f * 3 + 3] = a[:3]
            if thumb:
                out[12] = a[3]
        return out

    # ------------------------------------------------------------------ measuring it

    def report(self):
        """One line of numbers: what falls short, what is under the floor or in the body, what goes too fast."""
        rig, i, G, p, ts = self.rig, self.rig.i, self.G, self.p, self.ts
        n = len(ts)
        out = ["%-7s %4.2fs" % (self.name, self.T)]
        def worst(name, v, lim, unit_="", best=max):
            v = np.asarray(v, float)
            k = int(np.nanargmax(v)) if best is max else int(np.nanargmin(v))
            return "%s %.2f%s@%.2f" % (name, v[k], unit_, ts[min(k, n - 1)]) if (v[k] > lim if best is max else v[k] < lim) else None
        rows = [worst("short " + q, [x[q] for x in self.notes], .012) for q in ("leg_l", "leg_r", "arm_l", "arm_r")]
        rows += ["WRONG WAY ROUND " + self.rounds()] if self.rounds() else []
        turns = {s: self.palms(s) for s in SIDES}
        rows += [worst("palm beyond up/down " + s, np.abs(turns[s][0] - 90), 120) for s in SIDES]
        rows += [worst("wrist bent " + s, turns[s][1], 100) for s in SIDES]
        V = [rig.skin(G[k], p[k]) for k in range(n)]
        for q in ("hand_l", "hand_r", "foot_l", "foot_r", "trunk", "head", "leg_l", "leg_r", "arm_l", "arm_r"):
            m = rig.part[q]
            d = []
            for v in V:
                v = v[m]
                g = self.floor(v) - v[:, 2]
                if self.R0 is not None:              # in a riser: how far in from its face counts too
                    a = np.arctan2(-v[:, 0], self.R0 + v[:, 1])
                    R = np.hypot(v[:, 0], self.R0 + v[:, 1])
                    into = np.where(self.floor(v) > 0, (a - math.radians(EDGE_R)) * R, 9.0)
                    # its own floor beside the lower step: how far in from the edge
                    into = np.where((self.floor(v) == 0) & (self.left < 0), np.minimum(into, (a + math.radians(EDGE_L)) * R), into)
                    g = np.minimum(g, np.maximum(into, 0))
                d.append(g.max())
            rows.append(worst("under " + q, d, .045))
        rows += [worst("in body hand_" + s, self.inside(V, rig.bare[s]), .10) for s in SIDES]
        rows += [worst("in body forearm_" + s, self.inside(V, np.nonzero(rig.W[:, i["lowerarm_" + s]] > .8)[0]), .16) for s in SIDES]
        dt = 1.0 / FPS
        for q, lim in (("hand_l", 9.5), ("hand_r", 9.5), ("foot_l", 9), ("foot_r", 9), ("head", 6.5), ("hips", 4.5)):
            v = np.linalg.norm(np.diff(p[:, i[q]], axis=0), axis=1) / dt
            rows.append(worst("speed " + q, v, lim))
        D = np.einsum("kbij,kblj->kbil", G[1:], G[:-1])
        ang = np.degrees(np.arccos(np.clip((np.trace(D, axis1=2, axis2=3) - 1) / 2, -1, 1))) / dt
        for q, lim in (("hand_l", 900), ("hand_r", 900), ("foot_l", 900), ("foot_r", 900), ("head", 420), ("hips", 330), ("lowerarm_l", 900),
                       ("lowerarm_r", 900), ("calf_l", 900), ("calf_r", 900)):
            rows.append(worst("turn " + q, ang[:, i[q]], lim))
        for s in SIDES:
            F = np.array(self.fingers[s])[:, :12]
            rows.append(worst("finger turn " + s, np.abs(np.diff(F, axis=0)).max(1) / dt, 950))
        if self.bowl is not None:
            way, turn, t0, t1 = self.bowl
            for nm, off in (("mid", (0, 0)), ("ahead", (0, .45)), ("behind", (0, -.45)), ("right", (.45, 0)), ("left", (-.45, 0))):
                g = np.array([self.gap("r", k, t, way, turn, off, rad=.2) if t0 + .5 <= t <= t1 - .03 else np.nan for k, t in enumerate(ts)])
                with np.errstate(all="ignore"):
                    rows.append("bowl %s %.2f..%.2f" % (nm, np.nanmin(g), np.nanmax(g)))
        return "  |  ".join(out + [r for r in rows if r])

    def where(self, s, t):
        """What of the body this hand is in at t: (how many of its points, the deepest by bone)."""
        rig, k = self.rig, int(round(t * FPS))
        mine = rig.bare[s][::3]
        far = rig.body.far(self.G[k], self.p[k], rig.skin(self.G[k], self.p[k], mine))[0]
        out = {}
        for n in np.nonzero(far < -.05)[0]:
            b = rig.names[rig.dom[mine[n]]]
            out[b] = max(out.get(b, 0), round(-float(far[n]), 2))
        return int((far < -.05).sum()), sorted(out.items(), key=lambda q: -q[1])[:6]

    def inside(self, V, mine, step=5):
        """How deep these places of its skin are in its own body (trunk, head, legs), frame by frame."""
        return [-float(self.rig.body.far(self.G[k], self.p[k], v[mine[::step]])[0].min()) for k, v in enumerate(V)]


class Turner:
    """Turns about one fixed axis for a batch of angles."""
    def __init__(self, axis):
        x, y, z = unit(axis)
        self.K = np.array(((0, -z, y), (z, 0, -x), (-y, x, 0)))
        self.K2 = self.K @ self.K

    def turns(self, deg):
        t = np.radians(deg)[:, None, None]
        return np.eye(3) + np.sin(t) * self.K + (1 - np.cos(t)) * self.K2


def hull(q, n=220):
    """The points of q that stick out furthest, seen from n directions."""
    k = np.arange(n) + .5
    phi, th = np.arccos(1 - 2 * k / n), math.pi * (1 + 5 ** .5) * k
    D = np.stack((np.cos(th) * np.sin(phi), np.sin(th) * np.sin(phi), np.cos(phi)), 1)
    return q[np.unique((q @ D.T).argmax(0))]


def hand_points(rig, s, shape):
    """The hand's own skin (not what goes with the forearm) with its fingers in a shape, from the wrist, in the hand's rest axes: (the
    palm's, the fingers')."""
    G, p = np.tile(np.eye(3), (rig.n, 1, 1)), rig.h.copy()
    A, sp = SHAPES[shape]
    rig.curl(G, p, s, np.append(np.array(A, float).ravel(), sp))
    own = [rig.i["hand_" + s]] + [rig.i["%s_0%d_%s" % (f, j, s)] for f in FINGERS for j in (1, 2, 3)]
    w = rig.W[:, own]
    use = np.nonzero(w.sum(1) > .95)[0]
    v, palm = rig.skin(G, p, use) - rig.h[own[0]], w[use].argmax(1) == 0
    return v[palm], v[~palm]


def prepare(rig):
    """What the moves need of the rig besides its bones: the hands' own axes, the fingers' chains, how a flat palm and a fist stand."""
    i, h = rig.i, rig.h
    rig.body = Body(rig, os.path.join(os.path.dirname(rig.path), "orangutan_body.npz"))
    rig.pad = {"thumb": .20, "index": .22, "middle": .24, "ring": .22}
    # the hand at rest to a hand straight on its forearm, its palm to the way that folds (Move.forearm's axes)
    rig.hand_0 = {s: np.stack((np.array((0, 0, 1.0)), np.array((1.0, 0, 0)), np.array((0, 1.0, 0))), 1)
                  @ np.stack((rig.hand_k[s], rig.hand_m[s], np.cross(rig.hand_k[s], rig.hand_m[s])), 1).T for s in SIDES}
    rig.hand_axes, rig.chain, rig.bare = {}, {}, {}
    for s in SIDES:
        # the hand without its cuff of hair (that may lie in the body's own hair)
        far = (rig.v - h[i["hand_" + s]]) @ rig.hand_k[s]
        rig.bare[s] = np.nonzero(rig.part["fingers_" + s] | rig.part["hand_" + s] & (far > .4))[0]
        k, m = rig.hand_k[s], rig.hand_m[s]
        side = np.cross(k, m) * SX[s]                    # toward the ring finger
        ring = h[i["ring_01_" + s]] - h[i["index_01_" + s]]
        if np.dot(side, ring) < 0:
            side = -side
        rig.hand_axes[s] = np.stack((k, side, m), 1)
        rig.chain[s] = []
        for f in FINGERS:
            b = [i["%s_0%d_%s" % (f, j, s)] for j in (1, 2, 3)]
            tip = h[b[2]] + rig.R0[b[2]][:, 1] * (rig.length[b[2]] - .05)
            rig.chain[s].append({"at": h[b[0]] - h[i["hand_" + s]], "d": [h[b[1]] - h[b[0]], h[b[2]] - h[b[1]], tip - h[b[2]]],
                                 "K": [Turner(rig.fold["%s_0%d_%s" % (f, j, s)]) for j in (1, 2, 3)]})
        rig.chain[s][0]["up"] = Turner(rig.thumb_up[s])
    face = [(.2, .72), (.6, .56), (.9, .46), (1.3, .36), (1.6, .30)]
    rig.palm_m = lambda s, a: float(np.interp(a, [q[0] for q in face], [q[1] for q in face]))
    # What a hand stands on: its palm's skin when it lies open (the fingers find the floor on their own, close()), the skin of
    # the closed fist when it stands on its knuckles, all of the open hand's when it lies on its back; and the middle of that on
    # the floor, from the wrist.
    rig.plant, rig.stand, rig.flat, rig.sole = {"flat": {}, "fist": {}}, {"flat": {}, "fist": {}, "back": {}}, {}, {}
    for s in SIDES:
        rig.palm_c[s] = rig.hand_k[s] * .95 + rig.hand_m[s] * .45
        def of(shape):
            palm, fingers = hand_points(rig, s, shape)
            a = palm @ rig.hand_axes[s]
            return palm[(a[:, 0] > .1) & (a[:, 1] > -.62)], fingers
        rig.stand["flat"][s] = hull(of("flat")[0])
        rig.flat[s] = FLAT_LIES
        rig.plant["flat"][s] = rig.hand_k[s] * .95 + rig.hand_m[s] * .45
        q = np.concatenate(of("fist"))
        rig.stand["fist"][s] = hull(q)
        n = rig.hand_axes[s] @ unit(np.array((1.0, 0.0, -.25)))
        d = q @ n
        rig.plant["fist"][s] = q[d > d.max() - .10].mean(0)
        rig.stand["back"][s] = hull(np.concatenate(of("slip")))
        # the sole: the foot's skin from the ankle, the toes' from the ball
        f, b = i["foot_" + s], i["ball_" + s]
        rig.sole[s] = (hull(rig.v[rig.dom == f] - h[f], 90), hull(rig.v[rig.dom == b] - h[b], 90), h[b] - h[f])
    # what a hand may be set on: every second point of that skin
    rig.touch = {}
    for what, parts in (("body", ("trunk", "leg_l", "leg_r")), ("head", ("head", "trunk")), ("foot", ("foot_l", "foot_r", "leg_l", "leg_r"))):
        rig.touch[what] = np.nonzero(np.any([rig.part[n] for n in parts], 0))[0][::2]
    # the skin's own way out, at rest
    a, b, c = (rig.v[rig.tri[:, k]] for k in range(3))
    N = np.cross(b - a, c - a)
    q = np.zeros_like(rig.v)
    for k in range(3):
        np.add.at(q, rig.tri[:, k], N)
    rig.normal = q / np.maximum(np.linalg.norm(q, axis=1, keepdims=True), 1e-9)
    return rig


# how an open palm lies on the floor: its fingers' line dipping this much, leaning this much to its ring finger's side (its heel and
# the thumb's ball are the thickest: laid level it would stand on them alone)
FLAT_LIES = (12.0, 10.0)


def _down(dip, lean):
    """The way down, in the hand's own axes (fingers, toward the ring finger, out of the palm), for a palm lying dip, lean."""
    d, l = math.radians(dip), math.radians(lean)
    return np.array((math.sin(d), math.cos(d) * math.sin(l), math.cos(d) * math.cos(l)))


def flat(rig, s, o, f, lies=None):
    """(k, m) of a palm lying open on the floor, its fingers' line pointing (out, ahead), as its own flesh lets it lie."""
    n = _down(*(lies or rig.flat[s]))                     # down in the hand's axes
    x = unit(np.array((1.0, 0, 0)) - n * n[0])            # the fingers' line over the floor
    y = np.cross(n, x)
    g = unit(np.array((SX[s] * o, -f, 0.0)))
    d = np.array((0, 0, -1.0))
    # one hand's axes are left-handed (its ring finger is on the other side): the floor's third axis goes the same way round
    side = np.cross(d, g)
    if np.linalg.det(rig.hand_axes[s]) < 0:
        side = -side
    M = np.stack((g, side, d), 1) @ np.stack((x, y, n), 1).T
    k, m = M @ np.array((1.0, 0, 0)), M @ np.array((0, 0, 1.0))
    return (SX[s] * k[0], -k[1], k[2]), (SX[s] * m[0], -m[1], m[2])

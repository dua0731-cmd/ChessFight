"""orang_over.py - an orangutan's move left off half way for the next one (R1121, 12-22; the user: "이 모든 것 지금방식대로 자연스럽게 연출 해",
"손가락 움직임도 다 계산해서 자연스럽게 해"): what Unity draws then (RoyalMenagerieDressing.Orangutans.cs, OrangutanMotion.LetOf and
Carry - the same constants under the same names: change both), worked out in numpy for every act at every step of its time.

    python orang_over.py [moves.npz] [--step=.2] [--kind=come,rise,other,near,late] [--only=Sit,Roll] [--worst=3]
        every way a move is left off, measured against LIMITS: the hands in each other, the speeds, the feet, the wrists
        come: an act for a square; rise: a lying act for its own getting up; other: changing its mind about the square within .5 s;
        near: the same from by its squares; late: somebody steps into its empty hand after all
    python orang_over.py --dump=<orang_dump.bin> [moves.npz] [--worst=8]
        Unity's own drawing (a Play check with RM_ORANG_DUMP=1) against this, every bone of every frame, let-gos and all

moves.npz: rm_bake_orangutan_moves.py's (default: the last one it made, %TEMP%/ChessFight_RM_anim/orangutan_moves.npz).

A leg is a move, the clock its clip is counted from (since) and the clock the ape was seen to turn to it (seen: up to .15 s earlier, while
it makes up its mind). What it was let go of in - how far each part was off the new move at that moment, and how fast that changed -
dies away on top of the new clip, carried round with the clip's own root:
  - the trunk joint by joint;
  - a foot, or a hand that is about there, from where it is;
  - a hand far off as one arm: the line from the shoulder and the way the elbow bends, to where the new move first puts it down
    (coming) or to where the new move has it (getting up), the fingers round in front, the wrist never wound up.
"""
import os
import sys
import tempfile
from multiprocessing import Pool

os.environ.setdefault("OMP_NUM_THREADS", "1")
os.environ.setdefault("OPENBLAS_NUM_THREADS", "1")
sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.dirname(HERE))
import numpy as np                                                # noqa: E402

import rm_orang_move as M                                         # noqa: E402
import rm_orang_rig as R                                          # noqa: E402

OPT = dict(a[2:].partition("=")[::2] for a in sys.argv[1:] if a.startswith("--"))
WORK = os.path.join(tempfile.gettempdir(), "ChessFight_RM_anim")
MOVES = next((a for a in sys.argv[1:] if a.endswith(".npz")), os.path.join(WORK, "orangutan_moves.npz"))
rig = M.prepare(R.Rig(os.path.join(WORK, "orangutan_rig.npz")))
names, idx, N = rig.names, rig.i, rig.n
D = dict(np.load(MOVES).items())
FPS = float(D["fps"])
HZ = 60.0

# ------------------------------------------------------------------ the game's (C#: OrangutanMotion, OrangutanOver, OrangutanBody)

FAST_TURN, FAST_LINE, FAST_PLACE, FAST_BODY, FAST_ROLL = 10.0, 6.0, 8.0, 6.0, 8.0   # the most of its speed that is taken along
FAR_PLACE, FAR_TURN = .5, .8                                      # a hand further off than this goes as one arm
LONGEST, SHORTER = 2.7, .4
LEAD_OUT, ROUND_OUT = {"l": .25, "r": 0.0}, {"l": .5, "r": 0.0}                 # its right goes by the side of the next step up
ROUND_AHEAD, WRIST_MOST, WRIST_MUCH = .6, 1.75, .6
SPEED_OVER = .25                                                  # the speed is gone by then
SWING_MOST = .9
ROUND, THICK = 8, .30                                             # its right hand's way round the step beside it, looked at so often; its fingers' flesh
SOONEST, BEAT = .42, .15                                          # no hand is down sooner; before it sets off
OVER = {"Come": dict(body=.50, head=.55, arms=.65, fingers=.45), "Swap": dict(body=.40, head=.40, arms=.45, fingers=.40),
        "Rise": dict(body=.40, head=.40, arms=.45, fingers=.45), "Late": dict(body=.30, head=.30, arms=.30, fingers=.25)}
LANDS = {"Come1": (.56, .60), "Come0": (.54, .58), "Fwd": (.48, .52), "Dip": (.52, .69)}   # T.OrangLands: its left, its right hand
AHEAD = (0.0, 2.6, 4.3)                                           # T.OrangAt: how far from home a move starts


def rise(act, u):
    """T.OrangRise: where a lying act goes on from when it is left off at u (-1: it may set off as it is, 0: not now)."""
    if act == "Sit":
        return -1 if u < .35 or u >= 4.45 else 3.96 if u < .55 else 3.54 if u < 3.45 else 0
    if act == "Roll":
        return -1 if u < .35 or u >= 5.65 else 4.48 if u < .85 else 4.36 if u < 4.25 else 0
    if act == "Bum":
        return -1 if u < .3 or u >= 5.25 else 5.1 if u < .5 else 0 if u < .8 else 3.55 if u < 3.45 else 0
    return -1


# what is let through (a move by itself, at its hardest: tips 26 m/s, a hand 11, an elbow 12, a calf 11)
LIMITS = {"hands in each other (m)": .31, "fingertips (m/s)": 31.5, "hand (m/s)": 15.5, "elbow (m/s)": 13.0, "calf, foot (m/s)": 12.5,
          "head (m/s)": 10.0, "hips (m/s)": 6.0, "a foot sliding (m)": .30, "wrist twisted (deg)": 125.0,
          "a hand in the floor (m)": .12, "a hand in the step (m)": .20, "a hand in itself (%)": 14.0}

# ------------------------------------------------------------------ turns

DT = 1 / HZ
T3 = lambda m: np.swapaxes(m, -1, -2)
unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)
conj = lambda q: q * np.array((1, -1, -1, -1.0))
wrap = lambda a: (a + np.pi) % (2 * np.pi) - np.pi


def mat(q):
    w, x, y, z = (q[..., k] for k in range(4))
    return np.stack((np.stack((1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)), -1),
                     np.stack((2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)), -1),
                     np.stack((2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)), -1)), -2)


def quat(m):
    a = np.stack((m[..., 0, 0] + m[..., 1, 1] + m[..., 2, 2], m[..., 0, 0] - m[..., 1, 1] - m[..., 2, 2],
                  m[..., 1, 1] - m[..., 0, 0] - m[..., 2, 2], m[..., 2, 2] - m[..., 0, 0] - m[..., 1, 1]), -1)
    p, q, r = m[..., 2, 1] - m[..., 1, 2], m[..., 0, 2] - m[..., 2, 0], m[..., 1, 0] - m[..., 0, 1]
    xy, yz, zx = m[..., 0, 1] + m[..., 1, 0], m[..., 1, 2] + m[..., 2, 1], m[..., 2, 0] + m[..., 0, 2]
    rows = np.stack((np.stack((1 + a[..., 0], p, q, r), -1), np.stack((p, 1 + a[..., 1], xy, zx), -1),
                     np.stack((q, xy, 1 + a[..., 2], yz), -1), np.stack((r, zx, yz, 1 + a[..., 3]), -1)), -2)
    return unit(np.take_along_axis(rows, a.argmax(-1)[..., None, None], -2)[..., 0, :])


def mul(a, b):
    w, x, y, z = (a[..., k] for k in range(4))
    W, X, Y, Z = (b[..., k] for k in range(4))
    return np.stack((w * W - x * X - y * Y - z * Z, w * X + x * W + y * Z - z * Y, w * Y - x * Z + y * W + z * X, w * Z + x * Y - y * X + z * W), -1)


def slerp(a, b, k):
    d = (a * b).sum(-1, keepdims=True)
    b = np.where(d < 0, -b, b)
    k = np.broadcast_to(k, d.shape)
    th = np.arccos(np.clip(np.abs(d), 0, 1))
    s = np.sin(th)
    small = s < 1e-5
    return unit(np.where(small, 1 - k, np.sin((1 - k) * th) / np.maximum(s, 1e-9)) * a + np.where(small, k, np.sin(k * th) / np.maximum(s, 1e-9)) * b)


def log(q):
    """A turn as a vector along its axis, as long as it turns."""
    q = np.where(q[..., :1] < 0, -q, q)
    s = np.linalg.norm(q[..., 1:], axis=-1, keepdims=True)
    return np.where(s > 1e-7, q[..., 1:] / np.maximum(s, 1e-9) * 2 * np.arctan2(s, q[..., :1]), 0)


def exp(v):
    a = np.linalg.norm(v, axis=-1, keepdims=True)
    return np.concatenate((np.cos(a / 2), np.where(a > 1e-7, v / np.maximum(a, 1e-9) * np.sin(a / 2), 0)), -1)


off = lambda q, frm: log(mul(q, conj(frm)))
other = lambda x: x - 2 * np.pi * x / max(np.linalg.norm(x), 1e-9)          # the same turn, said the other way round


def near(x, to):
    y = other(x)
    return y if np.linalg.norm(y - to) < np.linalg.norm(x - to) else x


def twist(m, ax):
    """How far turns go about an axis (within half a turn)."""
    q = quat(m)
    q = np.where(q[..., :1] < 0, -q, q)
    return 2 * np.arctan2((q[..., 1:] * ax).sum(-1), q[..., 0])


def about(ax, a):
    """The turn by a about an axis."""
    return mat(exp(ax * np.asarray(a, float)[..., None]))


def basis(a, b):
    a = unit(a)
    b = unit(b - a * (a * b).sum(-1, keepdims=True))
    return np.stack((a, b, np.cross(a, b)), -1)


def between(a, b):
    """The least turn from one direction to another, as a vector."""
    c = np.cross(a, b)
    s = np.linalg.norm(c)
    return c / max(s, 1e-9) * np.arctan2(s, a @ b)


def fall(s):
    s = np.clip(s, 0, 1)
    return (2 * s - 3) * s * s + 1


def bump(s):
    s = np.clip(s, 0, 1)
    return 16 * s * s * (1 - s) * (1 - s)


class Dying:
    """Something off by x at a moment and moving by v a second (no more than `most`): it dies away within `over`, the speed first."""

    def __init__(self, x, v, most, over):
        n = np.linalg.norm(v)
        self.x, self.v, self.over, self.q = np.asarray(x, float), np.asarray(v, float) * min(1.0, most / max(n, 1e-9)), over, min(over, SPEED_OVER)

    def __call__(self, u):
        s = np.clip(u / self.q, 0, 1)
        return self.x * fall(u / self.over)[:, None] + self.v * (self.q * s * (1 - s) * (1 - s))[:, None]


turning = lambda x, x0, most, over: Dying(x, (x - near(x0, x)) / DT, most, over)
placing = lambda x, x0, most, over: Dying(x, (np.asarray(x, float) - x0) / DT, most, over)

# ------------------------------------------------------------------ its bones

TRUNK = [idx[n] for n in ("root", "hips", "spine_01", "spine_02", "spine_03", "neck_01", "head", "clavicle_l", "clavicle_r")]
SIDES = ("l", "r")
LEG = {s: [idx[n + s] for n in ("thigh_", "calf_", "foot_")] for s in SIDES}
ARM = {s: [idx[n + s] for n in ("upperarm_", "lowerarm_", "hand_")] for s in SIDES}
BALL = {s: idx["ball_" + s] for s in SIDES}
FING = {s: [idx["%s_0%d_%s" % (f, j, s)] for f in R.FINGERS for j in (1, 2, 3)] for s in SIDES}
AWAY = {"arm": np.array((0.0, -1, 0)), "leg": np.array((0.0, 1, 0))}
KNUCKLES = {s: unit(rig.h[idx["middle_01_" + s]] - rig.h[idx["hand_" + s]]) for s in SIDES}
long = lambda move: float(len(D[move + "/Q"]) - 1) / FPS


def at(move, t):
    """A move's own turns and places at its seconds t (30 frames a second, slerped between them)."""
    Q, L = D[move + "/Q"], D[move + "/L"]
    x = np.clip(t * FPS, 0, len(Q) - 1.0001)
    k = x.astype(int)
    a = (x - k)[:, None, None]
    return slerp(Q[k], Q[k + 1], a), L[k] * (1 - a) + L[k + 1] * a


def fk(Q, L):
    n = len(Q)
    G, p, m = np.zeros((n, N, 3, 3)), np.zeros((n, N, 3)), mat(Q)
    for b in range(N):
        q, R0 = rig.parent[b], rig.R0[b]
        own, shift = R0 @ m[:, b] @ R0.T, L[:, b] @ R0.T
        if q < 0:
            G[:, b], p[:, b] = own, rig.h[b] + shift
        else:
            G[:, b] = G[:, q] @ own
            p[:, b] = p[:, q] + np.einsum("nij,nj->ni", G[:, q], rig.h[b] - rig.h[q] + shift)
    return G, p


def kids(G, p, m, L, bs):
    for b in bs:
        q, R0 = rig.parent[b], rig.R0[b]
        G[:, b] = G[:, q] @ (R0 @ m[:, b] @ R0.T)
        p[:, b] = p[:, q] + np.einsum("nij,nj->ni", G[:, q], rig.h[b] - rig.h[q] + L[:, b] @ R0.T)


def set_limb(G, p, limb, away, W, pole):
    """Two bones from where the first is to W, bending toward pole, their own roll as the bend has it."""
    u, l, e = limb
    a, b = np.linalg.norm(rig.h[l] - rig.h[u]), np.linalg.norm(rig.h[e] - rig.h[l])
    S = p[:, u].copy()
    d = W - S
    r = np.linalg.norm(d, axis=1)
    d = d / np.maximum(r, 1e-9)[:, None]
    r = np.clip(r, abs(a - b) + .05, (a + b) * .9985)
    along = (a * a - b * b + r * r) / (2 * r)
    bend = unit(pole - d * (pole * d).sum(1, keepdims=True))
    E = S + d * along[:, None] + bend * np.sqrt(np.maximum(a * a - along * along, 0))[:, None]
    W = S + d * r[:, None]
    n = unit(np.cross(d, -bend))
    u0, l0 = unit(rig.h[l] - rig.h[u]), unit(rig.h[e] - rig.h[l])
    n0 = np.cross(u0, away)
    G[:, u], p[:, l], G[:, l], p[:, e] = basis(E - S, n) @ R.basis(u0, n0).T, E, basis(W - E, n) @ R.basis(l0, n0).T, W


def bends(p, limb):
    u, l, e = limb
    d, k = unit(p[:, e] - p[:, u]), p[:, l] - p[:, u]
    return unit(k - d * (k * d).sum(1, keepdims=True))


line = lambda p, limb: basis(p[:, limb[2]] - p[:, limb[0]], bends(p, limb))
reach = lambda p, limb: np.linalg.norm(p[:, limb[2]] - p[:, limb[0]], axis=1)


def rolled(G, p, arm):
    """How far the forearms are rolled from how the bend alone would lay them."""
    u, l, e = arm
    n = unit(np.cross(unit(p[:, e] - p[:, u]), -bends(p, arm)))
    bare = basis(p[:, e] - p[:, l], n) @ R.basis(unit(rig.h[e] - rig.h[l]), np.cross(unit(rig.h[l] - rig.h[u]), AWAY["arm"])).T
    return twist(G[:, l] @ T3(bare), unit(p[:, e] - p[:, l]))


def lowest(G, p, s):
    """The lowest any finger of a hand comes (the pads under the fists count from where they press)."""
    z = []
    for f in R.FINGERS:
        a, b = (idx["%s_0%d_%s" % (f, j, s)] for j in (2, 3))
        tip = p[:, b] + G[:, b] @ (rig.R0[b][:, 1] * (rig.length[b] - .05))
        z += [p[:, a, 2] - rig.pad[f], p[:, b, 2] - rig.pad[f] + .03, tip[:, 2] - rig.pad[f] + .06]
    return np.stack(z, 1).min(1)


def beside(G, p, r0):
    """How far its right hand is in the step beside its lane: how far it is to be further in, or higher (one of them is 0)."""
    q = [p[:, idx["hand_r"]]]
    for f in R.FINGERS:
        a, b, c = (idx["%s_0%d_r" % (f, j)] for j in (1, 2, 3))
        q += [p[:, a], p[:, b], p[:, c], p[:, c] + G[:, c] @ (rig.R0[c][:, 1] * (rig.length[c] - .05))]
    q = np.stack(q, 1)
    y = r0 + q[..., 1]
    in_ = (np.arctan2(-q[..., 0], y) - np.radians(M.EDGE_R)) * np.hypot(q[..., 0], y) + THICK
    in_, up = (np.where(q[..., 2] - THICK < M.STEP, in_, 0).max(1).clip(0), np.where(in_ > 0, M.STEP + THICK - q[..., 2], 0).max(1).clip(0))
    return np.where(in_ < up, in_, 0), np.where(in_ < up, 0, up)


def spline(c, x):
    """A smooth curve (a uniform cubic B-spline) by the points c at 0, 1, 2 ..."""
    c = np.concatenate(((0.0,), c, (0.0, 0.0)))
    k = np.clip(np.floor(x).astype(int), 0, len(c) - 4)
    a = np.clip(x - k, 0, 1)
    return ((1 - a) ** 3 * c[k] + (3 * a ** 3 - 6 * a * a + 4) * c[k + 1] + (-3 * a ** 3 + 3 * a * a + 3 * a + 1) * c[k + 2] + a ** 3 * c[k + 3]) / 6


# ------------------------------------------------------------------ a leg, and what is left of the one before on top of it

class Leg:
    def __init__(self, move, since, seen, over="", frm=0.0, before=None, pace=1.0, home=0.0):
        self.move, self.since, self.seen, self.over, self.frm, self.before, self.pace, self.home, self.let = move, since, seen, over, frm, before, pace, home, None

    def clip(self, t):
        return np.clip(self.frm + (np.asarray(t, float) - self.since) * self.pace, 0, long(self.move))

    def own(self, t):
        Q, L = at(self.move, self.clip(t))
        if self.home:
            L = L.copy()
            L[:, idx["root"]] += rig.R0[idx["root"]].T @ np.array((0, -self.home, 0.0))
        return Q, L

    def gone(self):
        """From then on after it was seen it shows nothing but its own move."""
        if not self.over:
            return 0.0
        most = max(OVER[self.over][k] for k in ("body", "head", "arms"))
        return most if self.over in ("Rise", "Late") else max(most, SOONEST, self.since - self.seen + max(LANDS[self.move]))


SHARE = np.array((0, .15, .3, .45, .6, .75, .9, 1.0))            # the hand's way at these shares still to go, and when that is
WHEN = np.interp(-SHARE, -fall(np.linspace(0, 1, 201)), np.linspace(0, 1, 201))


class Way:
    """An arm's way from where it was let go of: enough of it to tell how far the wrist is wound."""

    def __init__(self, arm, S, line1, W, end, own, x, roll, r):
        self.arm, self.S, self.line1, self.W, self.end, self.own, self.x, self.roll, self.r = arm, S, line1, W, end, own, x, roll, r

    def wrist(self, y, round_):
        """The most it is twisted if the hand's turn y dies away along the way, with the turn round in front half way."""
        n = len(SHARE)
        G, p = np.broadcast_to(np.eye(3), (n, N, 3, 3)).copy(), np.zeros((n, N, 3))
        p[:, self.arm[0]] = self.S
        F = mat(exp(self.x[None] * SHARE[:, None])) @ self.line1
        r1 = np.linalg.norm(self.W - self.S)
        set_limb(G, p, self.arm, AWAY["arm"], self.S + F[:, :, 0] * np.minimum(LONGEST, r1 + (self.r - r1) * SHARE)[:, None], F[:, :, 1])
        ax = unit(p[:, self.arm[2]] - p[:, self.arm[1]])
        hand = mat(exp(bump(WHEN)[:, None] * round_)) @ mat(exp(y[None] * SHARE[:, None])) @ self.end
        return np.abs(np.unwrap(twist(hand @ T3(about(ax, self.own + self.roll * SHARE) @ G[:, self.arm[1]]), ax))).max()

    def unwound(self, y):
        """The hand's short way round, unless that winds the wrist up."""
        z = other(y)
        return z if self.wrist(z, 0 * z) < self.wrist(y, 0 * y) - WRIST_MUCH else y


def outside(x, along, sx):
    """The arm's way round that does not take it in across the body (sx: +1 its left)."""
    def cost(v):
        return np.linalg.norm(v) + 5.0 * max(max(0.0, -sx * (mat(exp(v * k)) @ along)[0]) for k in (.25, .5, .75))
    y = other(x)
    return y if cost(y) < cost(x) else x


class Kept:
    pass


def let_of(leg):
    """What it was let go of in, once."""
    if leg.let is not None:
        return leg.let
    o, c, two = Kept(), OVER[leg.over], np.array((leg.seen - DT, leg.seen))
    Ga, pa, Qa, La = pose(leg.before, two)
    Qb, Lb = leg.own(two)
    Gb, pb = fk(Qb, Lb)
    root = idx["root"]
    o.root = Gb[1, root]
    back = (Gb[0, root] @ o.root.T).T                             # its own root's turn in that sixtieth taken off
    comes = leg.over in ("Come", "Swap")
    joint = lambda b, over: turning(off(Qa[1, b], Qb[1, b]), off(Qa[0, b], Qb[0, b]), FAST_TURN, over)
    o.trunk = {b: joint(b, c["head"] if names[b] in ("head", "neck_01") else c["body"]) for b in TRUNK}
    o.place = {b: placing(La[1, b] - Lb[1, b], La[0, b] - Lb[0, b], FAST_BODY, c["body"]) for b in (root, idx["hips"])}
    o.legs, o.arms = {}, {}
    ends = lambda e: (off(quat(Ga[1, e]), quat(Gb[1, e])), back @ off(quat(Ga[0, e]), quat(Gb[0, e])))
    for k, s in enumerate(SIDES):
        sx = 1.0 if s == "l" else -1.0
        x, e = Kept(), LEG[s][2]
        o.legs[s] = x
        A, B = quat(line(pa, LEG[s])), quat(line(pb, LEG[s]))
        x.line = turning(off(A[1], B[1]), back @ off(A[0], B[0]), FAST_LINE, c["body"])
        x.at = placing(pa[1, e] - pb[1, e], back @ (pa[0, e] - pb[0, e]), FAST_PLACE, c["body"])
        x.end = turning(*ends(e), FAST_TURN, c["body"])
        x.toes = joint(BALL[s], c["body"])
        x.flat = np.linalg.norm((pa[1, e] - pb[1, e])[:2])
        x, arm, e = Kept(), ARM[s], ARM[s][2]
        o.arms[s] = x
        A, B, ra, rb = quat(line(pa, arm)), quat(line(pb, arm)), reach(pa, arm), reach(pb, arm)
        x.far = np.linalg.norm(pa[1, e] - pb[1, e]) > FAR_PLACE or np.linalg.norm(off(quat(Ga[1, e]), quat(Gb[1, e]))) > FAR_TURN
        x.to, x.land = None, c["arms"]
        x.at = placing(pa[1, e] - pb[1, e], back @ (pa[0, e] - pb[0, e]), FAST_PLACE, c["arms"])
        roll = rolled(Ga, pa, arm)
        if x.far and comes:
            x.land = max(SOONEST, leg.since - leg.seen + LANDS[leg.move][k])
            Q1, L1 = leg.own(np.array((leg.seen + x.land,)))
            G1, p1 = fk(Q1, L1)
            x.to, x.bend = (Q1[0], G1[0], p1[0]), bends(p1, arm)[0]
            own = rolled(G1, p1, arm)[0]
            F1, H = basis(p1[0, e] - pa[1, arm[0]], x.bend), quat(G1[0, e])
            lx = outside(off(A[1], quat(F1)), F1[:, 0], sx)
            x.line = turning(lx, off(A[0], quat(F1)), FAST_LINE, x.land)
            way = Way(arm, pa[1, arm[0]], F1, p1[0, e], G1[0, e], own, lx, wrap(roll[1] - own), ra[1])
            y = way.unwound(off(quat(Ga[1, e]), H))
            x.end = turning(y, off(quat(Ga[0, e]), H), FAST_TURN, x.land)
            d = mat(exp(y * .5)) @ G1[0, e] @ KNUCKLES[s]           # the fingers half way: ahead and a little out, not in across the body
            r = between(d, unit(np.array((sx * max(sx * d[0], ROUND_OUT[s]), min(d[1], -ROUND_AHEAD), d[2]))))
            x.round = next((r * a for a in (1, .75, .5, .25) if way.wrist(y, r * a) < WRIST_MOST), 0 * r)
            x.reach = placing((ra[1],), (ra[0],), FAST_BODY, x.land)
            now = wrap(roll - own)
        else:
            own = rolled(Gb, pb, arm)
            lx = off(A[1], B[1])
            x.line = turning(lx, back @ off(A[0], B[0]), FAST_LINE, x.land)
            way = Way(arm, pb[1, arm[0]], line(pb, arm)[1], pb[1, e], Gb[1, e], own[1], lx, wrap(roll[1] - own[1]), ra[1])
            y, y0 = ends(e)
            x.end = turning(way.unwound(y) if x.far else y, y0, FAST_TURN, x.land)
            x.reach = placing((ra[1] - rb[1],), (ra[0] - rb[0],), FAST_BODY, x.land)
            now, own = wrap(roll - own), own[1]
        x.own, x.aside, x.over, x.swing = own, None, None, 0.0
        x.roll = placing((now[1],), (now[1] - wrap(now[1] - now[0]),), FAST_ROLL, x.land)
        x.fingers = {b: turning(off(Qa[1, b], x.to[0][b]), off(Qa[0, b], x.to[0][b]), FAST_TURN, x.land * .85) if x.to else joint(b, c["fingers"]) for b in FING[s]}
    leg.let = o
    # its right hand's way round the step beside it: how far it would be in it at so many moments, and the most of every three next to each other
    x, f = o.arms["r"], np.arange(1, ROUND) / ROUND
    r0 = D[leg.move + "/ground"][0] + leg.home
    if x.to:                                                       # it swings in ahead of its shoulder first
        G, p = pose(leg, leg.seen + x.land * f)[:2]
        n, d = np.maximum(*beside(G, p, r0)), p[:, idx["hand_r"]] - p[:, ARM["r"][0]]
        x.swing = min(SWING_MOST, float((n / np.maximum(np.hypot(d[:, 0], d[:, 1]), .8))[bump(f) > .4].max()))
    G, p = pose(leg, leg.seen + x.land * f)[:2]
    way = []
    for n in beside(G, p, r0):
        n = np.concatenate(((0.0,), n, (0.0,)))
        way.append(np.concatenate(((0.0,), np.maximum(np.maximum(n[:-2], n[1:-1]), n[2:]), (0.0,))))
    x.aside, x.over = way
    return o


def pose(leg, t):
    """What is drawn at the clocks t: every bone's turn and place, and the turns and places in their parents."""
    t = np.asarray(t, float)
    Q, L = leg.own(t)
    G, p = fk(Q, L)
    if not leg.over:
        return G, p, Q, L
    o, u = let_of(leg), np.clip(t - leg.seen, 0, None)
    body = OVER[leg.over]["body"]
    Gb, pb, Qb, Q, L = G, p, Q, Q.copy(), L.copy()
    Y = Gb[:, idx["root"]] @ o.root.T                             # carried round with the move's own root
    turned = lambda x, m: Y @ mat(exp(x(u))) @ T3(Y) @ m
    moved = lambda x: np.einsum("nij,nj->ni", Y, x(u))
    for b, x in o.trunk.items():
        Q[:, b] = mul(exp(x(u)), Qb[:, b])
    for s in SIDES:
        x = o.arms[s]
        Q[:, BALL[s]] = mul(exp(o.legs[s].toes(u)), Qb[:, BALL[s]])
        for b in FING[s]:
            own = np.where((u < x.land)[:, None], x.to[0][b][None], Qb[:, b]) if x.to else Qb[:, b]
            Q[:, b] = mul(exp(x.fingers[b](u)), own)
    for b, x in o.place.items():
        L[:, b] = L[:, b] + x(u)
    G, p = fk(Q, L)
    m = mat(Q)
    for s in SIDES:
        sx = 1.0 if s == "l" else -1.0
        x, e = o.legs[s], LEG[s][2]
        W = pb[:, e] + moved(x.at)
        if x.flat > .15:                                           # a foot is lifted over, not slid
            W[:, 2] += min(.35, x.flat * .5) * bump(u / body)
        set_limb(G, p, LEG[s], AWAY["leg"], W, turned(x.line, line(pb, LEG[s]))[:, :, 1])
        G[:, e] = turned(x.end, Gb[:, e])
        kids(G, p, m, L, [BALL[s]])

        x, arm, e = o.arms[s], ARM[s], ARM[s][2]
        S, f, h = p[:, arm[0]].copy(), u / x.land, bump(u / x.land)
        roll = rolled(Gb, pb, arm)
        if x.to:                                                   # as one arm to where the move first puts it down
            on = (u < x.land)[:, None]
            d = np.where(on, x.to[2][e][None], pb[:, e]) - S
            F = mat(exp(h[:, None] * np.array((0, -sx * LEAD_OUT[s], x.swing)))) @ mat(exp(x.line(u))) @ basis(d, np.where(on, x.bend[None], bends(pb, arm)))
            r = np.linalg.norm(d, axis=1)
            most = np.minimum(r, LONGEST)
            W = S + F[:, :, 0] * (most * (1 - fall(f)) + x.reach(u)[:, 0] - SHORTER * h + (r - most) * np.clip((f - .7) / .3, 0, 1))[:, None]
            end = mat(exp(h[:, None] * x.round)) @ mat(exp(x.end(u))) @ np.where(on[:, :, None], x.to[1][e][None], Gb[:, e])
            roll = np.where(on[:, 0], x.own, roll)
        else:
            F = turned(x.line, line(pb, arm))
            W = S + F[:, :, 0] * (reach(pb, arm) + x.reach(u)[:, 0])[:, None] if x.far else pb[:, e] + moved(x.at)
            end = turned(x.end, Gb[:, e])
        if x.aside is not None:
            soft = (1 - fall(f * ROUND)) * (1 - fall((1 - f) * ROUND))
            W = W + np.stack((spline(x.aside, f * ROUND) * soft, 0 * f, spline(x.over, f * ROUND) * soft), 1)
        for again in (False, True):
            set_limb(G, p, arm, AWAY["arm"], W, F[:, :, 1])
            G[:, arm[1]] = about(unit(p[:, e] - p[:, arm[1]]), roll + x.roll(u)[:, 0]) @ G[:, arm[1]]
            G[:, e] = end
            kids(G, p, m, L, FING[s])
            if not again:                                          # no finger further into the floor than the move itself has it
                W = W + np.maximum(0, -lowest(G, p, s) - np.maximum(0, -lowest(Gb, pb, s)))[:, None] * np.array((0, 0, 1.0))
    for s in SIDES:                                                # their turns in their parents, for whoever comes after this
        for b in (*LEG[s], *ARM[s]):
            R0 = rig.R0[b]
            Q[:, b] = quat(R0.T @ T3(G[:, rig.parent[b]]) @ G[:, b] @ R0)
    return G, p, Q, L


# ------------------------------------------------------------------ measuring

def in_each_other(G, p):
    """How deep the two hands are in each other: capsules round every finger's three bones and the back of the hand."""
    def hand(s):
        a, b, r = [], [], []
        w = p[:, idx["hand_" + s]]
        for f in R.FINGERS:
            q = [idx["%s_0%d_%s" % (f, j, s)] for j in (1, 2, 3)]
            z = [p[:, q[0]], p[:, q[1]], p[:, q[2]], p[:, q[2]] + G[:, q[2]] @ (rig.R0[q[2]][:, 1] * (rig.length[q[2]] - .05))]
            for j in range(3):
                a.append(z[j]), b.append(z[j + 1]), r.append(rig.pad[f] - .03 * j)
            a.append(w + .25 * (z[0] - w)), b.append(z[0]), r.append(.30)
        return np.stack(a, 1), np.stack(b, 1), np.array(r)
    (a, b, r), (c, d, q) = hand("l"), hand("r")
    a, b, c, d = a[:, :, None], b[:, :, None], c[:, None], d[:, None]
    u, v, w = b - a, d - c, a - c
    A, B, C, X, E = (u * u).sum(-1), (u * v).sum(-1), (v * v).sum(-1), (u * w).sum(-1), (v * w).sum(-1)
    s = np.clip((B * E - C * X) / np.maximum(A * C - B * B, 1e-9), 0, 1)
    t = np.clip((B * s + E) / C, 0, 1)
    s = np.clip((B * t - X) / A, 0, 1)
    return (r[None, :, None] + q[None, None] - np.linalg.norm(a + s[..., None] * u - c - t[..., None] * v, axis=-1)).max((1, 2))


SKIN = {}
for s_ in SIDES:                                                  # points of the hands' skin (without their cuffs of hair), each on its four bones
    k_ = rig.bare[s_][::12]
    b_ = np.argsort(-rig.W[k_], 1)[:, :4]
    w_ = np.take_along_axis(rig.W[k_], b_, 1)
    SKIN[s_] = (b_, w_ / w_.sum(1, keepdims=True), rig.v[k_][:, None] - rig.h[b_])


def skin(G, p, s):
    b, w, v = SKIN[s]
    return np.einsum("vb,nvbi->nvi", w, np.einsum("nvbij,vbj->nvbi", G[:, b], v) + p[:, b])


FLESH = np.nonzero(rig.part["trunk"] | rig.part["head"] | rig.part["leg_l"] | rig.part["leg_r"])[0][::11]
b_ = np.argsort(-rig.W[FLESH], 1)[:, :4]
w_ = np.take_along_axis(rig.W[FLESH], b_, 1)
FLESH = (b_, w_ / w_.sum(1, keepdims=True), rig.v[FLESH][:, None] - rig.h[b_], rig.dom[FLESH], rig.normal[FLESH])


def in_itself(G, p, every=3):
    """How much of a hand (%) is more than .35 m deep in its own trunk, head or legs (under its long hair)."""
    G, p = G[::every], p[::every]
    b, w, v, dom, normal = FLESH
    B = np.einsum("vb,nvbi->nvi", w, np.einsum("nvbij,vbj->nvbi", G[:, b], v) + p[:, b])
    nrm = np.einsum("nvij,vj->nvi", G[:, dom], normal)
    most = 0.0
    for s in SIDES:
        A = skin(G, p, s)[:, ::2]
        for a, c, m in zip(A, B, nrm):
            d2 = (a * a).sum(1)[:, None] + (c * c).sum(1)[None] - 2 * a @ c.T
            j = d2.argmin(1)
            far = np.sqrt(np.maximum(d2[np.arange(len(a)), j], 0))
            q = ((c[j] - a) * m[j]).sum(1)
            most = max(most, 100 * float(((far > .35) & (far < .8) & (q > .75 * far)).mean()))
    return most


def depths(leg, G, p):
    """How deep its hands are in the floor, and in the side of the step beside its lane, every frame."""
    r0, left = D[leg.move + "/ground"]
    floor, step = np.full(len(G), -9.0), np.full(len(G), -9.0)
    for s in SIDES:
        q = skin(G, p, s)
        y = r0 + leg.home + q[..., 1]
        a, r = np.arctan2(-q[..., 0], y), np.hypot(q[..., 0], y)
        in_ = (a - np.radians(M.EDGE_R)) * r
        floor = np.maximum(floor, np.where(in_ < 0, np.where(a < -np.radians(M.EDGE_L), left, 0.0) - q[..., 2], -9.0).max(1))
        step = np.maximum(step, np.minimum(in_, M.STEP - q[..., 2]).max(1))
    return floor, step


def measure(tau, G, p, leg):
    """The numbers LIMITS names, over a let-go (tau: seconds after it)."""
    tips = np.stack([p[:, b] + G[:, b] @ (rig.R0[b][:, 1] * rig.length[b]) for s in SIDES for b in FING[s][2::3]], 1)
    speed = lambda x: (np.linalg.norm(np.diff(x, axis=0), axis=2).max(1) * HZ)[tau[1:] > -.02].max()
    feet = p[:, [LEG[s][2] for s in SIDES]]
    low = feet[..., 2] < .36
    slid = (np.linalg.norm(np.diff(feet[..., :2], axis=0), axis=2) * (low[1:] & low[:-1]))[(tau[1:] > 0) & (tau[1:] < .33)].sum(0).max()
    floor, step = depths(leg, G, p)
    wrist = max(np.abs(twist(G[:, ARM[s][2]] @ T3(G[:, ARM[s][1]]), unit(p[:, ARM[s][2]] - p[:, ARM[s][1]]))).max() for s in SIDES)
    return {"hands in each other (m)": in_each_other(G, p)[tau >= 0].max(), "fingertips (m/s)": speed(tips), "hand (m/s)": speed(p[:, [ARM[s][2] for s in SIDES]]),
            "elbow (m/s)": speed(p[:, [ARM[s][1] for s in SIDES]]), "calf, foot (m/s)": speed(p[:, [LEG[s][k] for s in SIDES for k in (1, 2)]]),
            "a hand in the floor (m)": floor[tau >= 0].max(), "a hand in the step (m)": step[tau >= 0].max(),
            "a hand in itself (%)": in_itself(G[tau >= 0], p[tau >= 0]), "head (m/s)": speed(p[:, [idx["head"]]]), "hips (m/s)": speed(p[:, [idx["hips"]]]), "a foot sliding (m)": slid, "wrist twisted (deg)": np.degrees(wrist)}


HOME = ("Rest", "Drum", "Disco", "Hula", "Nose", "Peek", "Scratch", "Hey", "Sit", "Roll", "Bum")


def cases(kinds, step):
    times = lambda a, every=1: [float(t) for t in np.arange(.1, long(a) - .1, step)[::every]]
    out = []
    if "come" in kinds:
        out += [("come", a, t, m) for a in HOME for t in times(a) if rise(a, t) < 0 for m in ("Come1", "Come0")]
        out += [("come", a, t, m) for a in ("Rest", "Hey", "Scratch") for t in times(a) for m in ("Dip", "Fwd")]
    if "rise" in kinds:
        out += [("rise", a, t, rise(a, t)) for a in ("Sit", "Roll", "Bum") for t in times(a) if rise(a, t) > 0]
    if "other" in kinds:
        out += [("other", a, t, m, d) for a in HOME[:8] for t in times(a, 3) for m in ("Come1", "Come0") for d in (.1, .3, .5)]
    if "near" in kinds:
        out += [("near", a, t, m, d) for a in ("Rest", "Hey", "Scratch") for t in times(a, 2) for m in ("Fwd", "Dip") for d in (.1, .3)]
    if "late" in kinds:                                            # carried from that moment on, or as if it had been from the hand's first
        for h in "10":
            for m in ("Up", "Down", "Flat"):
                out += [("late", "Miss" + h, d, m + h, "then") for d in (.03, .08, .13, .18)]
                out += [("late", "Miss" + h, d, m + h, "first") for d in (.05, .1, .15, .3, .5, .7, .9)]
    return out


def leg_of(c):
    """The leg a case is about, and for how long to look."""
    kind, act, t = c[:3]
    if kind == "come":
        return Leg(c[3], t + BEAT, t, "Come", before=Leg(act, 0, 0)), BEAT + .9
    if kind == "rise":
        return Leg(act, t, t, "Rise", c[3], Leg(act, 0, 0)), .8
    if kind == "late":
        return Leg(c[3], t if c[4] == "then" else 0.0, t, "Late", before=Leg(act, 0, 0)), .6
    first = {"Come1": "Come0", "Come0": "Come1", "Dip": "Fwd", "Fwd": "Dip"}[c[3]]
    return Leg(c[3], t + BEAT, t + c[4], "Swap", before=Leg(first, t + BEAT, t, "Come", before=Leg(act, 0, 0))), .8


def one(c):
    leg, T = leg_of(c)
    tau = np.arange(-6, int(T * HZ)) / HZ
    G0, p0 = pose(leg.before, leg.seen + tau[tau < 0])[:2]
    G, p = pose(leg, leg.seen + tau[tau >= 0])[:2]
    return c, measure(tau, np.concatenate((G0, G)), np.concatenate((p0, p)), leg)


def simulate():
    kinds = OPT.get("kind", "come,rise,other,near,late").split(",")
    todo = [c for c in cases(kinds, float(OPT.get("step", .2))) if "only" not in OPT or c[1] in OPT["only"].split(",")]
    with Pool(max(1, min(6, (os.cpu_count() or 4) - 2))) as pool:
        got = pool.map(one, todo, chunksize=6)
    bad = 0
    say = lambda c: " ".join("%.2f" % q if isinstance(q, float) else str(q) for q in c[1:])
    for kind in kinds:
        r = [x for x in got if x[0][0] == kind]
        if not r:
            continue
        print("%-5s %d let-gos" % (kind, len(r)))
        for name, most in LIMITS.items():
            v = np.array([m[name] for _c, m in r])
            order = np.argsort(-v)[:int(OPT.get("worst", 3))]
            over = int((v > most).sum())
            bad += over
            print("   %s %-24s most %.2f (let through %.2f), 95 %% under %.2f: %s" % ("FAIL" if over else "ok  ", name, v.max(), most, np.percentile(v, 95),
                                                                                  "; ".join("%s %.2f" % (say(r[k][0]), v[k]) for k in order)))
    print("ALL PASS" if bad == 0 else "%d over a limit" % bad)
    return bad


# ------------------------------------------------------------------ Unity's own drawing against this

def against(path):
    import orang_dump as O
    O.ready()
    seen, apes, _pawns = O.read(path)
    still, all_ = ("Drum", "Disco", "Hula", "Nose", "Peek", "Scratch", "Hey"), []
    for who in sorted(apes):
        d = O.Drawn(rig, seen, apes[who], O.LEGS.get(who, ()))
        d.settle(D, FPS)
        legs, prev = [], None
        for _n, move, over, since, sn, frm, pace, home in O.LEGS.get(who, ()):
            prev = Leg(move, since, sn, over.capitalize() if prev is not None else "", frm, prev if over else None, pace, AHEAD[home])
            legs.append(prev)
        if not legs:
            raise SystemExit("no leg records in " + path)
        # where its home is: from an act by itself there
        fits = []
        for k in d.alone:
            l = next(l for l in reversed(legs) if d.t[k] >= l.seen - 1e-6)
            if not l.home and not l.over and l.move in still:
                p = fk(*l.own(d.t[k:k + 1]))[1]
                q, s = O.fit(p[0], d.p[k])
                fits.append((np.linalg.norm(p[0] @ q.T + s - d.p[k], axis=1).max(), q, s))
            if len(fits) > 30:
                break
        _e, q, s = min(fits, key=lambda f: f[0])
        rows = []
        for j, l in enumerate(legs):
            pick = np.nonzero((d.t >= l.seen - 1e-6) & (d.t < (legs[j + 1].seen if j + 1 < len(legs) else 1e18) - 1e-6))[0]
            if len(pick) == 0:
                continue
            G, p = pose(l, d.t[pick])[:2]
            e = np.linalg.norm(p @ q.T + s - d.p[pick], axis=2)
            a = np.degrees(np.arccos(np.clip((np.einsum("nbij,nbij->nb", np.einsum("ji,tbjk->tbik", q, d.G[pick]), G) - 1) / 2, -1, 1)))
            over = d.t[pick] - l.seen < l.gone()
            for z, name in ((over, "over"), (~over, "alone")):
                if z.any():
                    rows.append((name, float(e[z].max()), names[int(e[z].max(0).argmax())], float(a[z].max()), names[int(a[z].max(0).argmax())], l,
                                 float(d.t[pick][z][e[z].max(1).argmax()]), int(z.sum())))
        for name in ("alone", "over"):
            r = [x for x in rows if x[0] == name]
            if r:
                print("orangutan %d %-5s: %d legs, %d frames; at most %.4f m, %.2f deg off" % (who + 1, name, len(r), sum(x[7] for x in r), max(x[1] for x in r), max(x[3] for x in r)))
        all_ += [(who, *x) for x in rows]
    print("the farthest:")
    for who, name, e, b, a, ba, l, t, _n in sorted(all_, key=lambda x: -x[2])[:int(OPT.get("worst", 8))]:
        print("  orangutan %d %-5s %.4f m %s, %.2f deg %s: %s %s seen %.2f since %.2f from %.2f, at %.2f (+%.2f)%s" % (
            who + 1, name, e, b, a, ba, l.move, l.over, l.seen, l.since, l.frm, t, t - l.seen, ", after %s at %.2f" % (l.before.move, float(l.before.clip(l.seen))) if l.before else ""))
    most = max(x[2] for x in all_)
    print("PASS" if most < .15 else "FAIL", "Unity draws what is worked out here, at most %.3f m apart" % most)
    return most >= .15


if __name__ == "__main__":
    raise SystemExit(1 if (against(OPT["dump"]) if "dump" in OPT else simulate()) else 0)

"""crab_sim.py - the beach crab's shake and its feet, worked out without Unity (R1121, 12-22 night).

    python crab_sim.py hold [n]      n catches at random moments: where each one is set down, how fast, how the crab goes
    python crab_sim.py feet [n] [seed]   n strikes that miss and n that catch, until it walks on with its file: do its feet
                                     stay where they stand (about 9 s for 64)
    python crab_sim.py clear [n]     n catches: how near its claws pass whoever it has set down, once the jaws are open

Twins of the game's code: Hold is CrabGrip.Hold (RoyalMenagerieCrabGrip.cs), feet() is CrabMotion.Feet
(RoyalMenagerieDressing.Crabs.cs). Change a number there and here together. Reads claw_table.json and the walks from
RM_A_Crab.fbx (rm_crab_fbx.py). The frame is the beach's: x before the file, y up, z out along it.
"""
import json
import math
import os
import sys
import time

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
HOME = os.path.dirname(HERE)
REPO = os.path.abspath(os.path.join(HOME, "..", "..", "..", "..", ".."))
sys.dont_write_bytecode = True
sys.path.insert(0, HOME)
import rm_crab_fbx as F                                                                             # noqa: E402
import rm_crab_shake as K                                                                           # noqa: E402

FBX = os.path.join(REPO, "Assets", "Resources", "RoyalMenagerie", "Animals", "RM_A_Crab.fbx")
CLIPS = json.load(open(os.path.join(HOME, "claw_table.json"), encoding="utf-8"))["clips"]

# RoyalMenagerieTimes ⑤ and CrabGrip
FPS, DROP, BOB, TILT, WOBBLE, DUTY, BODY_HEAD = 30.0, -.09, .02, 3.0, 1.5, .57, .59445
SWING, V, STOP, CYCLE, R0, WIDTH, GAP = 4.5, 1.0, .5, 10.0, 33.5, 2.5, 2.0
ROCK_IN, ROCK_OUT, TIER0, TIER1 = 38.5, 51.0, 36.0, 53.8
GAIT_STEPS, GAIT_PHASE = np.array([7, 8, 8, 7]), [.03, .53, .03, .53]
SHOULDER = {0: np.array([.41693, .68421, .57729]), 1: np.array([.51675, .66882, -.49209])}
SNAP, LIFT, MISS, MISS_BACK, TURN_IN = 13 / 30, 14 / 30, 33 / 30, .4, .3
SHAKE_T, RATE, WIDE, SLANT = 2.5, .08, .12, .22
TURN_MOST, RAISE_MOST, RAISE_DOWN = 35, 30, 9
SET_H, STAND_T, BACK_T, AHEAD, EDGE, ALONG_MOST, YAW_MOST, GIRTH, LAG = .585, .25, 2.6, .25, .45, 1.0, 50.0, .35, .22
UP, RIGHT, FWD = np.array([0, 1.0, 0]), np.array([1.0, 0, 0]), np.array([0, 0, 1.0])


def ease(k):
    k = np.clip(k, 0, 1)
    return k * k * (3 - 2 * k)


def within(t, a, b): return ease((t - a) / (b - a))


def shift(t):
    u = np.mod(t, CYCLE)
    return np.where(u < 4.5, u, np.where(u < 5, 4.5, np.where(u < 9.5, 9.5 - u, 0.0)))


def rod(axis, deg):
    a = np.asarray(axis, float)
    a = a / np.linalg.norm(a)
    t = math.radians(deg)
    k = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]])
    return np.eye(3) + math.sin(t) * k + (1 - math.cos(t)) * k @ k


def turned(p, yaw):
    a = np.radians(-np.asarray(yaw, float))
    c, s = np.cos(a), np.sin(a)
    q = np.array(p, float)
    x, z = q[..., 0].copy(), q[..., 2].copy()
    q[..., 0], q[..., 2] = x * c + z * s, -x * s + z * c
    return q


def body(k, t):
    """The walk's sway: (behind its mover, bob, lean, wobble)."""
    u = t % CYCLE
    om, z = 6 * math.pi, .6
    wd = om * math.sqrt(1 - z * z)
    lag = 0.0
    for at, dv in zip([0, 4.5, 5.0, 9.5], [V, -V, -V, V]):
        for back in range(2):
            s = u - at + back * CYCLE
            if 0 <= s < 3: lag += -dv / wd * math.exp(-z * om * s) * math.sin(wd * s)
    walked = min(u, 4.5) + max(0, min(u - 5.0, 4.5))
    p = walked / (2 * SWING / GAIT_STEPS[k]) + GAIT_PHASE[k]
    v = (float(shift(t + .05)) - float(shift(t - .05))) / .1
    return lag, BOB * math.cos(4 * math.pi * (p - DUTY * .5)), -TILT * v, WOBBLE * math.sin(2 * math.pi * p) * min(1, abs(v))


def line(a, s):
    f = min(max(s * FPS, 0), len(a) - 1)
    i = min(int(f), len(a) - 2)
    return np.array(a[i], float) * (1 - f + i) + np.array(a[i + 1], float) * (f - i)


def curve(a, s):
    n = len(a)
    f = min(max(s * FPS, 0), n - 1)
    i = min(int(f), n - 2)
    x = f - i
    p0, p1, p2, p3 = [np.array(a[j], float) for j in (max(0, i - 1), i, i + 1, min(n - 1, i + 2))]
    return .5 * (2 * p1 + (-p0 + p2) * x + (2 * p0 - 5 * p1 + 4 * p2 - p3) * x * x + (-p0 + 3 * p1 - 3 * p2 + p3) * x ** 3)


def rise(d): return math.degrees(math.atan2(d[1], math.hypot(d[0], d[2])))


class Hold:
    """One catch, its whole course fixed as the jaws close (clock `at`): CrabGrip.Hold."""

    def __init__(s, crab, side, reach, at, yaw0, lunge0, raise0, dice):
        s.crab, s.side, s.at, s.y0, s.l0, s.r0 = crab, side, at, yaw0, np.asarray(lunge0, float), raise0
        letter, near = "LR"[side], "Near" if reach == 0 else "Far"
        s.count = 3 if dice[0] < .3 else 4 if dice[0] < .7 else 5
        s.length = SHAKE_T * (1 + RATE * (2 * dice[1] - 1))
        s.wide, s.slant = WIDE * (2 * dice[2] - 1), SLANT * (2 * dice[3] - 1)
        s.lift, s.clip = CLIPS["AN_Crab_Lift_%s_%s" % (letter, near)], CLIPS["AN_Crab_Shake_%s_%d" % (letter, s.count)]
        g = np.array(CLIPS["AN_Crab_Strike_%s_%s" % (letter, near)]["G"][13]) - SHOULDER[side]
        g[1] = 0
        s.axis = np.cross(g / np.linalg.norm(g), UP)
        s.shake = at + LIFT
        s.let = s.shake + s.length
        s.end = s.shake + s.length * 101 / 75
        s.back = s.let + STAND_T + BACK_T
        s.pivot = SHOULDER[side] + np.array([0, DROP, 0])
        s.rise0 = rise(np.array(s.clip["G"][0]) - s.pivot)
        s.yaw, s.set_raise, s.ahead, s.along, s.turn_t, s.up = 0.0, 0.0, 0.0, 0.0, .8, 0.0
        s.sole0 = min(s.sole(t) for t in np.arange(s.shake + .2, s.let - .35, 1 / FPS))
        if s.sole0 < .01: s.up = min(10, math.degrees(math.atan((.01 - s.sole0) / .85)))
        s.set_raise = s.solve(-15, 15, lambda v: s.local(s.let, raised=v)[1] < SET_H)
        s.along = float(shift(s.let - LAG))
        middle, lag = R0 + WIDTH / 2 + crab * (WIDTH + GAP), body(crab, s.let)[0]
        out = lambda: middle + s.along + s.local(s.let)[2] - lag * math.cos(math.radians(s.yaw))
        least = TIER0 + EDGE
        if out() < least:
            s.along = min(s.along + least - out(), float(shift(s.let)) + ALONG_MOST)
            if out() < least - 1e-3:
                def short(v):
                    s.yaw = v
                    return out() < least
                s.yaw = s.solve(0, YAW_MOST, short)
        s.r, x = out(), s.local(s.let)[0]
        s.ahead = AHEAD
        if s.r < ROCK_IN + GIRTH: s.ahead = max(s.ahead, ROCK_IN * math.tan(math.radians(1.5)) + .03 + GIRTH - x)
        if s.r > ROCK_OUT - GIRTH: s.ahead = max(s.ahead, TIER1 * math.tan(math.radians(1.5)) + .03 + GIRTH - x)
        s.x = x + s.ahead
        s.turn_t = min(max(abs(s.yaw - yaw0) / 35, .8), s.length - .3)

    @staticmethod
    def solve(lo, hi, low):
        for _ in range(24):
            mid = (lo + hi) / 2
            if low(mid): lo = mid
            else: hi = mid
        return hi

    def clip_at(s, t): return t - s.at if t < s.shake else (t - s.shake) * 2.5 / s.length

    def yaw_at(s, t):
        a = within(t, s.shake, s.shake + s.turn_t) if t > s.shake else 0
        return (s.y0 + (s.yaw - s.y0) * a) * (1 - within(t, s.let + .1, s.end))

    def raise_at(s, t):
        held = min(s.r0, RAISE_DOWN)                                # someone caught in the air: down with them as it lifts
        r = s.r0 + (held - s.r0) * within(t, s.at, s.shake) if t < s.shake else held + (s.up - held) * within(t, s.shake, s.shake + .5)
        return (r + (s.set_raise - r) * within(t, s.let - .5, s.let - .05)) * (1 - within(t, s.let + .1, s.end))

    def lunge(s, t): return s.l0 * (1 - within(t, s.shake, s.shake + 1))

    def push(s, t):
        return np.zeros(3) if t <= s.shake else curve(s.clip["extra"], s.clip_at(t))[:3] * (1 - within(t, s.let - .3, s.let - .1))

    def lean(s, t):
        return 0.0 if t <= s.shake else curve(s.clip["extra"], s.clip_at(t))[3] * (1 - within(t, s.let - .22, s.let - .02))

    def sole(s, t):
        a = math.radians(s.lean(t))
        return s.local(t)[1] - .555 * math.cos(a) - .264 * abs(math.sin(a))

    def arm(s, t):
        if t <= s.shake: return np.eye(3)
        g = curve(s.clip["G"], s.clip_at(t)) - s.pivot
        up = (rise(g) - s.rise0) * (1 - within(t, s.let + .1, s.end))
        level = np.array([g[0], 0, g[2]])
        return rod(UP, s.slant * up) @ rod(np.cross(level / np.linalg.norm(level), UP), s.wide * up)

    def local(s, t, part="G", raised=None):
        return s.carry(t, line(s.lift[part], s.clip_at(t)) if t < s.shake else curve(s.clip[part], s.clip_at(t)), raised)

    def carry(s, t, p, raised=None, on_arm=True):
        """Where a point of the clip's pose is (or rows of them; the body at the walk's mean height), on the arm that holds."""
        if on_arm:
            pivot = s.pivot - UP * (DROP * (1 - within(t, s.shake, s.shake + .5)))
            p = pivot + (p - pivot) @ rod(s.axis, s.raise_at(t) if raised is None else raised).T
            if t > s.shake: p = s.pivot + (p - s.pivot) @ s.arm(t).T
        lag, bob, lean, wobble = body(s.crab, t)
        q = 1 - .9 * (0.0 if t <= s.shake else within(t, s.let - .7, s.let - .15) * (1 - within(t, s.let + STAND_T, s.let + STAND_T + .8)))
        push, head = s.push(t), np.array([0, BODY_HEAD + DROP, 0])
        b = rod(FWD, -push[1]) @ rod(RIGHT, push[2] if s.side == 0 else -push[2]) @ rod(UP, -wobble * q) @ rod(RIGHT, lean * q)
        p = head + (p - head) @ b.T + np.array([0, bob * q + push[0], lag])
        return p @ rod(UP, -s.yaw_at(t)).T + s.lunge(t)

    def step(s, t):
        if t <= s.shake or t >= s.back: return np.zeros(3)
        x = s.ahead * within(t, s.shake, s.shake + 1.2) * (1 - within(t, s.let + .08, s.let + .98))
        w = within(t, s.shake, s.let - .05) * (1 - within(t, s.let + STAND_T, s.back))
        return np.array([x, 0, w * (s.along - float(shift(t)))]) - rod(UP, -s.yaw_at(t)) @ np.array([0, 0, w * body(s.crab, t)[0]])

    def world(s, t): return s.local(t) + s.step(t) + np.array([0, 0, float(shift(t)) + R0 + WIDTH / 2 + s.crab * (WIDTH + GAP)])


def reach_way(side, reach, by):
    a = math.radians(25 if reach == 0 else 50)
    return np.array([math.cos(a), 0, math.sin(a) * (1 if side == 0 else -1)]) * by


def catches(n, seed=3):
    rng = np.random.default_rng(seed)
    while n > 0:
        crab, side, reach, at = int(rng.integers(4)), int(rng.integers(2)), int(rng.integers(2)), float(rng.uniform(0, 40))
        h = Hold(crab, side, reach, at, float(rng.uniform(-TURN_MOST, TURN_MOST)), reach_way(side, reach, rng.uniform(-.15, .15)), float(rng.uniform(-RAISE_DOWN, RAISE_MOST)), rng.random(4))
        if not 36.05 < h.world(at)[2] < 53.5: continue              # nobody stands there
        n -= 1
        yield h


def hold(n, seed=3):
    rows, dt = [], 1 / 120
    for h in catches(n, seed):
        at = h.at
        ts = np.arange(at, h.let + .02, dt)
        g = np.array([h.world(t) for t in ts])
        v = np.linalg.norm(np.gradient(g, dt, axis=0), axis=1)
        j = int(np.searchsorted(ts, h.let))
        ts = np.arange(at, h.back + .3, dt)
        go = np.gradient(np.array([float(shift(t)) + h.step(t)[2] + body(h.crab, t)[0] for t in ts]), dt)
        rows.append((h.count, h.length, h.r, h.x, h.yaw, h.ahead, g[j, 1], v[j], v[8:j].max(), min(h.sole(t) for t in np.arange(h.shake + .2, h.let - .2, 1 / 60)), np.abs(go).max()))
    a = np.array(rows)
    for i, name in enumerate("strokes;shaken for (s);set down at r;before the file (m);the body turned (deg);stepped out (m);grip point's height (m);its speed (m/s);the claw's most (m/s);lowest sole (m);the crab walks (m/s)".split(";")):
        print("%-28s least %8.3f   mean %8.3f   most %8.3f" % (name, a[:, i].min(), a[:, i].mean(), a[:, i].max()))


# ---------------------------------------------------------------------- its opened claws past whoever it has set down

# a standing pawn's outline without its hands: how far out from its middle, by the height over the sand (m; NOTES.md)
OUT_AT = [0, .05, .24, .28, .36, .48, .516, .556, .596, .636, .676, .716, .836, .876, .95, .97]
OUT_BY = [.16, .25, .25, .22, .18, .14, .14, .16, .17, .19, .22, .235, .24, .22, .16, 0]
OPEN_T, CLEAR_LEAST = .2, .03                                       # by then the jaws are out from round its neck


def clear(n, seed=3):
    f = F.CrabFile(FBX)
    skins = {b: np.c_[v, np.ones(len(v))] for b in f.bones if b.startswith("claw_") for v in [f.skin(b)]}
    poses, taus, rows = {}, np.arange(0, 1.21, .1), []
    for h in catches(n, seed):
        clip, holds = "AN_Crab_Shake_%s_%d" % ("LR"[h.side], h.count), "lr"[h.side]
        if clip not in poses:
            worlds = [f.world(f.local(clip, k)) for k in range(K.RELEASE_F, K.END_F + 1)]
            poses[clip] = {b: np.array([(v @ w[b].T)[:, :3] for w in worlds]) for b, v in skins.items()}
        stands = h.world(h.let)
        row = []
        for tau in taus:
            t = h.let + tau
            x = min(max(h.clip_at(t) * FPS - K.RELEASE_F, 0), K.END_F - K.RELEASE_F)
            i = min(int(x), K.END_F - K.RELEASE_F - 1)
            near = 9.0
            for b, v in poses[clip].items():
                p = v[i] * (1 - x + i) + v[i + 1] * (x - i)
                p = h.carry(t, np.c_[-p[:, 1], p[:, 2] + DROP, p[:, 0]], on_arm=b.endswith(holds)) + h.world(t) - h.local(t)
                level = (p[:, 1] > 0) & (p[:, 1] < OUT_AT[-1])
                if level.any(): near = min(near, float((np.hypot(p[:, 0] - stands[0], p[:, 2] - stands[2]) - np.interp(p[:, 1], OUT_AT, OUT_BY))[level].min()))
            row.append(near)
        rows.append((h.side, row))
    print("s after the jaws open      " + " ".join("%5.1f" % x for x in taus))
    for side in (0, 1):
        a = np.array([r for s, r in rows if s == side])
        if len(a): print("%s claw, %3d catches, least " % (("left ", "right")[side], len(a)) + " ".join("%5.2f" % x for x in a.min(axis=0)))
    least = min(min(r[2:]) for _, r in rows)
    print("its claws keep at least %.3f m off whoever it has set down, from %.1f s on: %s" % (least, OPEN_T, "good" if least >= CLEAR_LEAST else "TOO NEAR"))


# ------------------------------------------------------------------------------------------- its feet (CrabMotion.Feet)

COMFORT, NEAR_LENGTH, LAND_LENGTH, ALL_LENGTH, STEP_AHEAD, MUST_AHEAD = .28, .93, .86, .985, .14, .035
STEP_MIN, STEP_MAX, STEP_SHARE, STEP_V, STEP_HIGH, UP_MOST, HURRY_UP, LANDS = .13, .30, .42, 7.0, .12, 4, 3, .7
LOOK, HURRY_V, SETTLED = .04, 9.0, .8
BESIDE = [(1, 4), (0, 2), (1, 3), (2, 7), (5, 0), (4, 6), (5, 7), (7 - 1, 3)]
DT = 1 / 60


def walks():
    f = F.CrabFile(FBX)
    spots, phases = K.feet(f)
    joints = np.zeros((4, 301, 8, 5, 3))
    for c in range(4):
        for k in range(301):
            w = f.world(f.local("AN_Crab_Walk%d" % c, k))
            for i, (name, _, _) in enumerate(spots):
                for j, part in enumerate(["merus", "carpus", "propodus", "dactyl", "tip"]): joints[c, k, i, j] = K.host(w[name % part][:3, 3])
    return joints, np.array([[x, 0, z] for _, x, z in spots]), np.array(phases)


def ease5(k): return k * k * k * (10 + k * (6 * k - 15))


def leg_at(k, t, phases):
    u = t % CYCLE
    stride = 2 * SWING / GAIT_STEPS[k]
    p = math.floor(t / CYCLE) * GAIT_STEPS[k] + (min(u, 4.5) + max(0, min(u - 5, 4.5))) / stride + phases[k]
    s = p - np.floor(p)
    return np.where(s < DUTY, 0.0, (s - DUTY) / (1 - DUTY)), (np.where(s < DUTY, 0.0, 1.0) + DUTY * .5 - s) * stride


def planted(k, t, phases, spots):
    """CrabGrip.StandsAt: where the walk has each foot on the sand at clock t (the beach's frame), None one in the air then."""
    stride = 2 * SWING / GAIT_STEPS[k]
    u = t % CYCLE
    p = math.floor(t / CYCLE) * GAIT_STEPS[k] + (min(u, 4.5) + max(0, min(u - 5, 4.5))) / stride + phases[k]
    mid = np.mod((np.floor(p) + DUTY * .5 - phases[k]) * stride, 2 * SWING)
    z = spots[:, 2] + np.where(mid <= SWING, mid, 2 * SWING - mid)
    return [[float(spots[i, 0]), 0.0, float(z[i])] if p[i] - math.floor(p[i]) < DUTY else None for i in range(8)]


def longest(j):
    a, b, e, f = j[1] - j[0], j[2] - j[1], j[3] - j[2], j[4] - j[3]
    n, most = np.cross(a, j[4] - j[0]), np.linalg.norm(j[4] - j[0])
    ends = lambda d: np.linalg.norm(a + rod(n, d * .6) @ b + rod(n, d * .75) @ e + rod(n, d) @ f)
    way = 1 if ends(1) > ends(-1) else -1
    for d in range(2, 72, 2):
        if ends(way * d) < most: break
        most = ends(way * d)
    return most


def feet(n, seed=1):
    joints, spots, phases = walks()
    long_ = []                                                        # from how each stands in the middle of a step
    for i in range(8):
        t = 1.0 + float(leg_at(0, 1.0, phases)[1][i])
        long_.append(longest(joints[0, int(round(t * 30)), i]))
    print("a leg reaches (m):", np.round(long_, 2))
    rng = np.random.default_rng(seed)
    for name in ("missed", "caught"):
        short, ups, dur, far, fast, slid, stood, count, t_ = [], [], [], [], [], [], [], 0, time.time()
        for q in range(n):
            k, t0, side, reach = q % 4, float(rng.uniform(0, 10)), int(rng.random() < .5), int(rng.random() < .5)
            yaw, lunge = float(rng.uniform(-TURN_MOST, TURN_MOST)), reach_way(side, reach, rng.uniform(-.15, .15))
            h = Hold(k, side, reach, t0 + SNAP, yaw, lunge, 0.0, rng.random(4)) if name == "caught" else None
            t = t0 + np.arange(int(9.2 / DT)) * DT
            u = t - t0
            on = ease(u / TURN_IN)
            if h is None: on = np.where(u < SNAP, on, 1 - ease((u - SNAP - MISS_BACK) / (MISS - MISS_BACK)))
            ys, at = yaw * on, lunge * on[:, None]
            end = SNAP + MISS if h is None else h.back - t0
            if h is not None:
                for i in range(len(t)):
                    if u[i] >= SNAP: ys[i], at[i] = (h.yaw_at(t[i]), h.lunge(t[i]) + h.step(t[i])) if u[i] < end else (0.0, np.zeros(3))
            at[:, 2] += shift(t)
            fr = np.minimum((t % CYCLE) * 30, 299.999)
            i0 = fr.astype(int)
            j = joints[k, i0] * (1 - fr + i0)[:, None, None, None] + joints[k, i0 + 1] * (fr - i0)[:, None, None, None]
            under = (turned(np.broadcast_to(spots, (len(t), 8, 3)), ys[:, None]) + at[:, None]).tolist()
            hips = (turned(j[:, :, 0], ys[:, None]) + at[:, None]).tolist()
            clip = j[:, :, 4] + np.stack([0 * t, 0 * t, shift(t)], 1)[:, None]
            air = np.array([leg_at(k, x, phases)[0] for x in t])
            st, up, sl, sd, sp, on = steps(under, hips, clip, air, long_, int((end + 2.4) / DT), end / DT, lambda at: planted(k, t0 + at * DT + .02, phases, spots))
            short.append(max(sl)); ups += up; count += len(st); dur += [x[0] for x in st]; far += [x[1] for x in st]; fast.append(sp); slid.append(sd); stood.append(on)
        ups = np.array(ups)
        print("%-6s %4d strikes: a leg at most %.3f m from as long as it gets (+: too short, the foot slides), %.3f m along the sand; at least %d feet on it; feet up %.1f on average, %d at most, over 4 in %.1f%% of the frames; %.1f steps a second, %.2f .. %.2f s, %.2f m on average, %.2f at most; a foot at most %.1f m/s   (%.0f s)"
              % (name, n, max(short), max(slid), min(stood), ups.mean(), ups.max(), 100 * (ups > 4).mean(), count / (len(ups) * DT), min(dur), max(dur), np.mean(far), max(far), max(fast), time.time() - t_))


def steps(under, hips, clip, air, long_, frames, over, stands):
    """A foot is a list (where it stands by itself), a dict (its own step) or None (the walk's, `left` off it: what is left
    of its own steps, `base` as it was lifted). From `over`, the frame its act ends, back on its file, each goes over to the
    walk: one that can wait until the walk lifts it goes up with it; one that cannot (its leg gets too short) steps to where
    the walk has it stand, landing with the walk's own foot or after it. None goes up while too many of the others are."""
    last, foot, left, base = len(under) - 1, [None] * 8, [(0.0, 0.0, 0.0)] * 8, [(0.0, 0.0, 0.0)] * 8
    dist = lambda a, b: math.dist(a, b)

    def land(i, at, mid):
        there = stands(at)[i] if at >= over else None               # on its file by then: onto the walk's own place
        if there: return there[0], there[2]
        at, mid = min(last, int(at)), min(last, int(mid))
        x, z = under[at][i][0], under[at][i][2]
        dx, dz = under[mid][i][0] - x, under[mid][i][2] - z
        d = math.hypot(dx, dz)
        s = min(1, COMFORT * .95 / d) if d > 0 else 1
        x, z = x + dx * s, z + dz * s
        for a in (at, min(last, at + int(.08 / DT))):
            hx, hy, hz = hips[a][i]
            most, d = math.sqrt(max(.01, (long_[i] * LAND_LENGTH) ** 2 - hy * hy)), math.hypot(x - hx, z - hz)
            if d > most: x, z = hx + (x - hx) * most / d, hz + (z - hz) * most / d
        return x, z

    def begin(i, q, p, v, share):
        a, b = under[q][i], under[min(last, q + 15)][i]
        stand = min(.8, 2 * COMFORT / max(dist(a, b) / .25, .05))
        takes = min(STEP_MAX, max(STEP_MIN, STEP_SHARE * stand))
        for _ in range(2):
            x, z = land(i, q + takes / DT, q + (takes + .5 * min(stand, .6)) / DT)
            takes = max(takes, 1.5 * math.hypot(x - p[0], z - p[2]) / STEP_V)
        takes = max(takes * share, STEP_MIN * .8)
        if q + takes / DT >= over:                                  # down with the walk's own foot, if that is in the air then
            takes += next((n * .02 for n in range(21) if stands(q + (takes + n * .02) / DT)[i]), 0)
        return dict(q=q, p=p, v=v, takes=takes, mid=q + (takes + .5 * min(stand, .6)) / DT)

    def hurry(i, q, f):
        """The same step in as little as it can take."""
        x, z = land(i, q + f["takes"] / DT, f["mid"])
        return dict(f, takes=min(f["takes"], max(STEP_MIN * .8, 1.5 * math.hypot(x - f["p"][0], z - f["p"][2]) / HURRY_V)))

    def busy(i, q, takes):
        """The most of the other feet that will be up at once in the `takes` s from frame q: in steps of their own, the walk's."""
        most = 0
        for n in range(int(math.ceil(takes / LOOK)) + 1):
            r = min(last, q + min(n * LOOK, takes) / DT)
            most = max(most, sum(1 for j in range(8) if j != i and (r < foot[j]["q"] + foot[j]["takes"] / DT if isinstance(foot[j], dict)
                                                                    else air[int(r), j] > 0 and (foot[j] is None or air[q, j] <= 0))))
        return most

    def waits(i, q):
        """Whether it can stand until the walk lifts it, and the s until its leg is too short (at most 1)."""
        for r in range(q, min(last, q + int(1 / DT)), int(.05 / DT)):
            if air[q, i] <= 0 < air[r, i]: return True, 1.0
            if dist(foot[i], hips[r][i]) > long_[i] * ALL_LENGTH: return False, (r - q) * DT
        return False, 1.0

    taken, ups, sand, short, was, fast, on_, slid = [], [], [], [], None, 0.0, [None] * 8, 0.0
    for q in range(frames):
        pos, high, own = [], ups[-1] if ups else 0, any(f is not None for f in foot)
        for i in range(8):
            f, k = foot[i], air[q, i]
            if q >= over and own and not isinstance(f, dict):
                off = [a - b for a, b in zip(f, clip[q, i])] if f else None
                if 0 < k < .15 and (f or air[q - 1, i] <= 0):       # the walk lifts it: it goes along, unless too many are up
                    if high < UP_MOST:
                        high += 1
                        if f: foot[i], left[i], base[i] = None, off, [x / (1 - ease5(k)) for x in off]
                    elif not f: foot[i] = [float(clip[q - 1, i][0] + left[i][0]), 0.0, float(clip[q - 1, i][2] + left[i][2])]
                elif f and k <= 0 and dist(off, (0, 0, 0)) < .01: foot[i], left[i], base[i] = None, off, off    # it has it there
                f = foot[i]
            if f is None:
                if k <= 0: base[i] = left[i]
                else: left[i] = [x * (1 - ease5(k)) for x in base[i]]
                p = (clip[q, i] + left[i]).tolist()
                if q < over and k <= LANDS:                         # where it stands, or on through the air as fast as it goes
                    foot[i] = f = begin(i, q, p, ((clip[q + 1, i] - clip[q, i]) / DT).tolist(), .75) if k > 0 else [p[0], 0.0, p[2]]
                else:
                    pos.append(p)
                    continue
            if isinstance(f, dict):
                s = (q - f["q"]) * DT / f["takes"]
                if s < SETTLED or "to" not in f: f["to"] = land(i, f["q"] + f["takes"] / DT, f["mid"])
                x, z = f["to"]                                      # (from SETTLED on where it lands stays put)
                if s >= 1: foot[i] = f = [x, 0.0, z]
                else:
                    go, run = 3 * s * s - 2 * s ** 3, (s ** 3 - 2 * s * s + s) * f["takes"]
                    p, v = f["p"], f["v"]
                    rise = STEP_HIGH * min(1, .35 + math.hypot(x - p[0], z - p[2]) / .6)
                    first = v[1] * f["takes"] if p[1] > .02 or p[1] > 0 > v[1] else 4 * rise
                    pos.append([p[0] + (x - p[0]) * go + v[0] * run, max(0, (1 - s) * (p[1] + (first + p[1]) * s + (4 * rise - 2 * p[1] - first) * s * s)), p[2] + (z - p[2]) * go + v[2] * run])
                    continue
            pos.append(f)
        up = [isinstance(f, dict) or f is None and air[q, i] > 0 for i, f in enumerate(foot)]
        a, b, urge = min(last, q + int(STEP_AHEAD / DT)), min(last, q + max(1, int(MUST_AHEAD / DT))), []
        for i in range(8):
            if up[i] or foot[i] is None: continue
            if q >= over:
                can, time_left = waits(i, q)
                urge.append((0 if can else 3 - time_left, i))
                continue
            far = dist(foot[i], hips[a][i]) / (long_[i] * NEAR_LENGTH)
            urge.append((max(math.hypot(foot[i][0] - under[a][i][0], foot[i][2] - under[a][i][2]) / COMFORT, 1 + (far - 1) * 5 if far > 1 else 0), i))
        for u, i in sorted(urge, reverse=True):
            if u <= 1: break
            near, p = sum(up[w] for w in BESIDE[i]), foot[i]
            must = sum(up) <= UP_MOST and dist(p, hips[b][i]) > long_[i] * ALL_LENGTH
            if not (must or q >= over or sum(up) < UP_MOST and near == 0 or u > 1.25 and sum(up) <= UP_MOST and near < 2): continue
            step = begin(i, q, p, [0.0, 0.0, 0.0], 1)
            if q < over and sum(up) >= HURRY_UP: step = hurry(i, q, step)
            if (q >= over or q + step["takes"] / DT >= over) and busy(i, q, step["takes"]) > UP_MOST:
                step = hurry(i, q, step)
                if not must and busy(i, q, step["takes"]) > UP_MOST: continue
            foot[i], up[i] = step, True
            x, z = land(i, q + step["takes"] / DT, step["mid"])
            taken.append((step["takes"], math.hypot(x - p[0], z - p[2])))
        ups.append(sum(up))
        sand.append(sum(p[1] <= .01 for p in pos))
        short.append(max((dist(pos[i], hips[q][i]) - long_[i] for i in range(8) if foot[i] is not None and not up[i]), default=-1))
        if was is not None: fast = max(fast, max(dist(a, b) for a, b in zip(was, pos)) / DT)
        for i in range(8):                                          # along the sand while no more than 1 cm over it (P16e)
            if pos[i][1] > .01: on_[i] = None
            elif on_[i] is None: on_[i] = pos[i]
            else: slid = max(slid, math.hypot(pos[i][0] - on_[i][0], pos[i][2] - on_[i][2]))
        was = pos
    return taken, ups, short, slid, fast, min(sand)


if __name__ == "__main__":
    what, n = (sys.argv + ["feet"])[1], int(sys.argv[2]) if len(sys.argv) > 2 else 64
    {"hold": hold, "clear": clear}.get(what, feet)(n, *map(int, sys.argv[3:4]))

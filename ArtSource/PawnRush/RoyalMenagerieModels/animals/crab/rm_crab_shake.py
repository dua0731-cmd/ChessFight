"""rm_crab_shake.py - the caught piece shaken up and down in the claw, then set down on the sand (R1121, 12-22; the user:
"게가 집게로 던지는 게 아니라 집게로 플레이어를 잡고 위 아래로 흔드는 애니메이션을 넣어").

    python rm_crab_shake.py [--dry]            (--dry: the numbers only, nothing written)

Makes the six clips AN_Crab_Shake_<L|R>_<3|4|5> (the side of the claw, the number of shakes), swaps them into
Assets/Resources/RoyalMenagerie/Animals/RM_A_Crab.fbx for the old AN_Crab_Toss_* ones (rm_crab_fbx.py: nothing else in
the file changes, the model and the other 27 clips stay as they were), and writes claw_table.json and
Assets/Scripts/PawnRush/RoyalMenagerieCrabGripTable.cs from the same poses. No Blender is needed.

A shake clip starts on the lift's last pose (the caught one held before the shell) and does three things:
  shake     n times down and up. The arm works from the shoulder: the merus leads, the propodus (the heavy hand) follows
            on a spring, late and a little past - so the claw's path is a loop, not a line. No two strokes are alike:
            each has its own height and time (BEATS), down quicker than up.
  set down  after the last stroke the claw comes down and forward to SET_H over the sand and stands there; the jaws open
            and the piece is let go at RELEASE_F.
  away      the claw draws back out from round the neck, its hand dropping, shuts, and folds down on guard - past whoever
            stands there now, not through them (check/crab_sim.py clear).
The rest of the crab answers it: the free claw swings the other way and snaps, the eye stalks whip a little late and
follow the piece, the mouth works. What the clip cannot hold, because it moves the whole body on the walk's legs, is
beside it in the table (EXTRA, per frame): how far the shell is pressed down and tipped by the arm's push (a damped
spring on eight legs), and how the hanging body leans and twists on the claw (a pendulum hung at the neck) - BeachCrab
and CrabMotion read both.

Frames are 30 to the second. "Host" is BeachCrab's frame: x the way its claws point, y up, z its left.
"""
import json
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rm_crab_fbx as F                                                                             # noqa: E402

FPS = 30
SUB = 16                        # the motion is worked out this many times a frame
RELEASE_F = 75                  # the jaws let go (2.5 s after the lift); CrabGrip.ShakeT stretches the whole clip
END_F = 101                     # on guard again
DROP = -0.09                    # the walk's mean body height under the bind pose (rm_anim_crab_walk.DROP): the table's
SET_H = 0.60                    # the grip point over the sand as the piece is set down: a standing pawn's neck is 0.555 -
                                # 0.577 over it, so its feet hang 2 - 5 cm over the sand

# The strokes: (seconds, height) one after another from the held pose (0); +1 the claw's highest pose, -1 its lowest.
# The first small one is the crab gathering itself; the last is the small lift before it sets the piece down.
BEATS = {
    ("l", 3): [(.13, -.16), (.31, .92), (.27, -.72), (.33, .80), (.27, -.62), (.31, .98), (.26, -.70), (.25, .30)],
    ("l", 4): [(.10, -.14), (.26, .80), (.21, -.62), (.26, .88), (.20, -.50), (.23, .64), (.21, -.68), (.26, .84), (.21, -.56), (.22, .24)],
    ("l", 5): [(.08, -.10), (.21, .62), (.175, -.48), (.21, .72), (.18, -.58), (.215, .58), (.17, -.44), (.205, .70), (.18, -.54), (.205, .54), (.17, -.46), (.20, .18)],
    ("r", 3): [(.14, -.18), (.30, .84), (.27, -.62), (.32, .96), (.27, -.72), (.32, .78), (.26, -.60), (.24, .26)],
    ("r", 4): [(.09, -.12), (.25, .88), (.22, -.56), (.24, .68), (.20, -.66), (.27, .84), (.21, -.52), (.24, .76), (.21, -.60), (.23, .26)],
    ("r", 5): [(.09, -.12), (.20, .56), (.175, -.54), (.215, .70), (.17, -.46), (.205, .60), (.18, -.58), (.215, .74), (.17, -.48), (.20, .56), (.175, -.50), (.19, .20)],
}
SET_T = .42                     # the last way down, onto SET_H
SETTLE = .07                    # stood still there before the jaws let go

# The arm's poses: the merus' rise over level and its bearing (0 ahead, + out to its own side), the propodus' pitch and
# bearing (degrees); `held` is the lift's last pose, read from the file.
UP = {"l": dict(el=77.0, az=72.0, pt=27.5, hd=-14.5), "r": dict(el=78.0, az=84.0, pt=30.0, hd=-9.0)}
DOWN = {"l": dict(el=9.0, az=44.0, pt=-3.5, hd=-20.5), "r": dict(el=11.0, az=46.0, pt=-3.5, hd=-15.5)}
AWAY = {"l": dict(el=50.0, az=125.0, pt=-22.0, hd=-25.0), "r": dict(el=50.0, az=125.0, pt=-22.0, hd=-25.0)}
HAND = (27.0, .55)              # the hand's spring on the arm: rad/s, damping (about 50 ms late, a tenth past)
ROLL = 7.0                      # deg the hand rolls about its own length, late, with the stroke's speed

GAPE_HELD, GAPE_OPEN, GAPE_GUARD = 40.0, 66.0, 10.0
SHUT, HOME = (8, 17), (12, 26)  # frames after RELEASE_F: the emptied jaws shut, the claw folds down on guard
GESTURE = ["claw_merus_l", "claw_merus_r", "claw_propodus_l", "claw_propodus_r", "claw_dactyl_l", "claw_dactyl_r",
           "eyestalk_l", "eyestalk_r", "mouth_l", "mouth_r"]

# The shell on its eight legs: the arm throwing its own weight and the piece's presses it down and tips it (metres and
# degrees for each metre a second squared of the grip point, through a spring): about 5 cm and 5 degrees at the hardest.
LEGS_W, LEGS_Z = 2 * math.pi * 3.4, .38
PRESS, TIP, SIDE = .078, 19.0, 8.0
STAND = (.012, 1.1, .5)         # and by the piece's weight alone while it hangs

# The piece: hung at the neck, HANG_L from there to its middle's swing point, the jaws' hold turning it with the claw.
HANG_L, HOLD_W, HOLD_C, LEAN_MOST = .42, 13.0, 5.5, 24.0


def host(v): return np.array([-v[1], v[2], v[0]])
def rig(v): return np.array([v[2], -v[0], v[1]])


def smooth(s):
    s = min(1.0, max(0.0, s))
    return s * s * s * (10 - 15 * s + 6 * s * s)


def turn(axis, deg):
    a = np.asarray(axis, float)
    a = a / np.linalg.norm(a)
    t = math.radians(deg)
    K = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]])
    return np.eye(3) + math.sin(t) * K + (1 - math.cos(t)) * K @ K


def turn_to(a, b):
    a, b = a / np.linalg.norm(a), b / np.linalg.norm(b)
    c = np.cross(a, b)
    n = np.linalg.norm(c)
    if n < 1e-9: return np.eye(3)
    return turn(c, math.degrees(math.atan2(n, float(a @ b))))


def quat(m):
    """(w, x, y, z) of a rotation matrix."""
    w = math.sqrt(max(0, 1 + m[0, 0] + m[1, 1] + m[2, 2])) / 2
    x = math.copysign(math.sqrt(max(0, 1 + m[0, 0] - m[1, 1] - m[2, 2])) / 2, m[2, 1] - m[1, 2])
    y = math.copysign(math.sqrt(max(0, 1 - m[0, 0] + m[1, 1] - m[2, 2])) / 2, m[0, 2] - m[2, 0])
    z = math.copysign(math.sqrt(max(0, 1 - m[0, 0] - m[1, 1] + m[2, 2])) / 2, m[1, 0] - m[0, 1])
    q = np.array([w, x, y, z])
    return q / np.linalg.norm(q)


def unquat(q):
    w, x, y, z = q / np.linalg.norm(q)
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def between(a, b, s):
    """A turn s of the way from matrix a to b."""
    p, q = quat(a), quat(b)
    d = float(p @ q)
    if d < 0: q, d = -q, -d
    if d > .99999: return unquat(p + (q - p) * s)
    t = math.acos(min(1.0, d))
    return unquat((math.sin((1 - s) * t) * p + math.sin(s * t) * q) / math.sin(t))


def direction(el, az, sx):
    """Host direction rising `el` over level, bearing `az` from ahead toward the claw's own side (sx +1 left, -1 right)."""
    e, a = math.radians(el), math.radians(az)
    return np.array([math.cos(e) * math.cos(a), math.sin(e), math.cos(e) * math.sin(a) * sx])


def angles(d, sx):
    d = d / np.linalg.norm(d)
    return math.degrees(math.asin(d[1])), math.degrees(math.atan2(d[2] * sx, d[0]))


class Crab:
    """What the clips are built on, read from the file."""

    def __init__(self, path, table):
        f = self.file = F.CrabFile(path)
        self.table = json.load(open(table, encoding="utf-8"))
        self.guard = f.local("AN_Crab_Miss_L_Near", 33)             # the claws, eyes and mouth as the walk holds them
        self.body = f.rest["body"]
        self.G, self.N, self.held, self.S = {}, {}, {}, {}
        for s in "lr":
            clip = "AN_Crab_Lift_%s_Near" % s.upper()
            k = f.frames(clip) - 1
            self.held[s] = f.local(clip, k)
            w = f.world(self.held[s])
            row = self.table["clips"][clip]
            P = w["claw_propodus_" + s]
            self.G[s] = (np.linalg.inv(P) @ np.append(rig(np.array(row["G"][k])) - [0, 0, DROP], 1))[:3]
            self.N[s] = P[:3, :3].T @ rig(np.array(row["N"][k]))
            self.S[s] = host(w["claw_merus_" + s][:3, 3]) + [0, DROP, 0]


def strokes(beats):
    """The arm's height u at SUB steps a frame up to RELEASE_F: the strokes (half a cosine each, their corners rounded),
    then the way down onto the sand (-1 stands for it, fitted to SET_H by the caller) and a short stand."""
    total = sum(t for t, _ in beats) + SET_T + SETTLE
    k = (RELEASE_F / FPS) / total
    n = RELEASE_F * SUB + 1
    ts = np.arange(n) / (FPS * SUB)
    u, w = np.zeros(n), np.zeros(n)                                 # w: how far the set-down has taken over (0..1)
    at, h = 0.0, 0.0
    marks = []
    for t, to in beats:
        t *= k
        m = (ts >= at) & (ts < at + t)
        u[m] = h + (to - h) * (1 - np.cos(np.pi * (ts[m] - at) / t)) / 2
        at += t; h = to
        marks.append((at, to))
    m = ts >= at
    w[m] = [smooth((x - at) / (SET_T * k)) for x in ts[m]]
    u[m] = h
    s = .016 * FPS * SUB                                            # round the corners (16 ms)
    r = int(3 * s)
    g = np.exp(-.5 * (np.arange(-r, r + 1) / s) ** 2); g /= g.sum()
    pad = np.concatenate([np.full(r, u[0]), u, np.full(r, u[-1])])
    u = np.convolve(pad, g, "valid")
    u -= u[0] * np.array([1 - smooth(x / .08) for x in ts])         # from the held pose itself
    return ts, u, w, marks


def follow(ts, u, omega, zeta):
    """A spring drawn along after u from rest."""
    dt = ts[1] - ts[0]
    y, v, out = u[0], 0.0, np.empty_like(u)
    for i, x in enumerate(u):
        out[i] = y
        for _ in range(4):
            a = omega * omega * (x - y) - 2 * zeta * omega * v
            v += a * dt / 4; y += v * dt / 4
    return out


def bend3(lo, mid, hi, u):
    """Through lo at -1, mid at 0, hi at +1."""
    return mid + (hi - lo) / 2 * u + ((hi + lo) / 2 - mid) * u * u


def make(crab, side, n, seed=0):
    """One shake clip: ({bone: 3x3 local turn} per frame, rows (G, J, E, N) per frame, extras per frame, report)."""
    f, sx = crab.file, 1 if side == "l" else -1
    held = crab.held[side]
    W = f.world(held)
    Mh, Ph = W["claw_merus_" + side][:3, :3], W["claw_propodus_" + side][:3, :3]
    S = crab.S[side]
    Eh = host(W["claw_propodus_" + side][:3, 3]) + [0, DROP, 0]
    Gh = host((W["claw_propodus_" + side] @ np.append(crab.G[side], 1))[:3]) + [0, DROP, 0]
    arm, hand = np.linalg.norm(Eh - S), np.linalg.norm(Gh - Eh)
    hel, haz = angles(Eh - S, sx)
    hpt, hhd = angles(Gh - Eh, sx)
    mid = dict(el=hel, az=haz, pt=hpt, hd=hhd)
    up, down, away = UP[side], DOWN[side], AWAY[side]

    def reach(um, up_, extra=None):
        """(E, G) for the arm at um and the hand at up_ (extra: a (pose, share) taken over to)."""
        a = {k: bend3(down[k], mid[k], up[k], um) for k in ("el", "az")}
        a.update({k: bend3(down[k], mid[k], up[k], up_) for k in ("pt", "hd")})
        if extra:
            for k in a: a[k] += (extra[0][k] - a[k]) * extra[1]
        dm, dp = direction(a["el"], a["az"], sx), direction(a["pt"], a["hd"], sx)
        E = S + arm * dm
        return dm, dp, E, E + hand * dp

    ts, um, w, marks = strokes(BEATS[side, n])
    uh = follow(ts, um, *HAND)
    # the set-down's own height: where the grip point stands SET_H over the sand
    lo, hi = -1.6, .5
    press = STAND[0]
    for _ in range(60):
        m = (lo + hi) / 2
        if reach(m, m)[3][1] - press < SET_H: lo = m
        else: hi = m
    usd = (lo + hi) / 2
    um = um + (usd - um) * w
    uh = uh + (usd - uh) * np.array([smooth(min(1.0, x * 1.0)) for x in np.clip(np.interp(ts - .03, ts, w), 0, 1)])
    # the hand's roll, late, by the stroke's speed
    roll = follow(ts, np.gradient(um, ts) / 14.0, 22.0, .6) * ROLL * (1 - w)

    # ---- the whole clip, at SUB steps
    N = END_F * SUB + 1
    R = RELEASE_F * SUB
    tt = np.arange(N) / (FPS * SUB)
    Gs, Es, dms, dps, rolls = np.zeros((N, 3)), np.zeros((N, 3)), [], [], np.zeros(N)
    back_from, back_to = (RELEASE_F + 1.5) / FPS, (RELEASE_F + 11) / FPS       # the claw draws back out from round the neck
    for i in range(N):
        j = min(i, R)
        s = smooth((tt[i] - back_from) / (back_to - back_from))
        dm, dp, E, G = reach(um[j], uh[j], (away, s) if s > 0 else None)
        dms.append(dm); dps.append(dp); Es[i], Gs[i] = E, G
        rolls[i] = roll[j]

    # ---- the shell's answer and the hanging piece, from the grip point's own path
    acc = np.gradient(np.gradient(Gs, tt, axis=0), tt, axis=0)
    k = np.ones(SUB + 1) / (SUB + 1)
    acc = np.stack([np.convolve(np.pad(acc[:, a], SUB // 2, mode="edge"), k, "valid") for a in range(3)], axis=1)
    load = np.array([smooth(tt[i] / .25) * (1 - smooth((tt[i] - RELEASE_F / FPS + .02) / .08)) for i in range(N)])
    lw = LEGS_W
    y, vy, p, vp, r, vr = 0., 0., 0., 0., 0., 0.
    th, om, tw, vt = 0., 0., 0., 0.
    extra = np.zeros((N, 5))
    dt = tt[1] - tt[0]
    for i in range(N):
        ay = acc[i, 1] * load[i]
        ax = acc[i, 0] * load[i]
        # down while the arm throws upward (its push goes into the legs), nose down with it, over to the arm's side
        fy = -(PRESS * ay) / 9.81 * .10 * lw * lw - STAND[0] * load[i] * lw * lw
        fp = TIP * ay / 9.81 * .02 * lw * lw + STAND[1] * load[i] * lw * lw
        fr = SIDE * ay / 9.81 * .02 * lw * lw + STAND[2] * load[i] * lw * lw
        extra[i, 0], extra[i, 1], extra[i, 2] = y, p, r
        vy += (-lw * lw * y - 2 * LEGS_Z * lw * vy + fy) * dt; y += vy * dt
        vp += (-lw * lw * p - 2 * LEGS_Z * lw * vp + fp) * dt; p += vp * dt
        vr += (-lw * lw * r - 2 * LEGS_Z * lw * vr + fr) * dt; r += vr * dt
        # the piece: + is its feet out from the crab (its head toward it)
        claw = math.degrees(math.asin(dps[i][1])) - hpt
        t = math.radians(th)
        a = (-(9.81 + ay) * math.sin(t) - ax * math.cos(t)) / HANG_L + HOLD_W ** 2 * math.radians(claw * .75 - th) - HOLD_C * om
        extra[i, 3], extra[i, 4] = LEAN_MOST * math.tanh(th / LEAN_MOST), tw
        om += a * dt; th += math.degrees(om * dt)
        vt += (-(2 * math.pi * 1.25) ** 2 * tw - 2 * .16 * (2 * math.pi * 1.25) * vt + (1 if (seed + n) % 2 else -1) * 10.0 * acc[i, 0] * load[i] * 6) * dt
        tw += vt * dt

    # ---- frame by frame: the bones
    rest = f.rest_local()
    guard = crab.guard
    frames, rows = [], []
    J_local = rest["claw_dactyl_" + side][:3, 3]
    other = "r" if side == "l" else "l"
    osx = -sx
    WO = f.world(held)
    uo = np.concatenate([um, np.full(N - len(um), um[-1])])
    uhs = np.concatenate([uh, np.full(N - len(uh), uh[-1])])
    slow = follow(tt, uo, 15.0, .5)                                 # what trails behind (the eyes, the free claw)
    axis_lat = rig(np.array([0, 0, 1.0]))                           # host z: a turn about it lifts what points ahead
    for k_ in range(END_F + 1):
        i = k_ * SUB
        local = {b: guard[b][:3, :3].copy() for b in GESTURE}
        # the claw that holds
        Bw = crab.body[:3, :3]
        M = turn_to(rig(direction(hel, haz, sx)), rig(dms[i])) @ Mh
        P = turn(rig(dps[i]), rolls[i] * sx) @ turn_to(rig(direction(hpt, hhd, sx)), rig(dps[i])) @ Ph
        gape = GAPE_HELD
        if k_ > RELEASE_F - 3: gape = GAPE_HELD + (GAPE_OPEN - GAPE_HELD) * smooth((k_ - (RELEASE_F - 3)) / 6.0)
        gape += (GAPE_GUARD - gape) * smooth((k_ - RELEASE_F - SHUT[0]) / (SHUT[1] - SHUT[0]))
        # home by the shell's frame, the hand too: in its arm's own it turns nearly half round, and which way is chance (the
        # right one went up and over, through the head of whoever it had set down: 12-22 night)
        home = smooth((k_ - RELEASE_F - HOME[0]) / (HOME[1] - HOME[0]))
        Mg = Bw @ guard["claw_merus_" + side][:3, :3]
        M, P = between(M, Mg, home), between(P, Mg @ guard["claw_propodus_" + side][:3, :3], home)
        local["claw_merus_" + side] = Bw.T @ M
        local["claw_propodus_" + side] = M.T @ P
        local["claw_dactyl_" + side] = rest["claw_dactyl_" + side][:3, :3] @ turn([-1, 0, 0], gape)
        # the free claw: the other way, less, and it snaps
        o = {b: held[b][:3, :3] for b in GESTURE}
        gone = smooth((k_ - (RELEASE_F - 4)) / (END_F - RELEASE_F + 0.0))
        lift = -7.5 * slow[i] * (1 - w[min(i, R)] * .6)
        Mo = turn(axis_lat, lift * .8) @ WO["claw_merus_" + other][:3, :3]
        Po = turn(axis_lat, lift * .8 - 9.0 * (uhs[i] - slow[i])) @ WO["claw_propodus_" + other][:3, :3]
        lmo, lpo = Bw.T @ Mo, Mo.T @ Po
        g = 20.0 + snaps(k_, seed + 7 * n)
        g += (GAPE_GUARD - g) * gone
        local["claw_merus_" + other] = between(lmo, guard["claw_merus_" + other][:3, :3], gone)
        local["claw_propodus_" + other] = between(lpo, guard["claw_propodus_" + other][:3, :3], gone)
        local["claw_dactyl_" + other] = rest["claw_dactyl_" + other][:3, :3] @ turn([-1, 0, 0], g)
        # the eyes: on the piece, up and down with it, a little late; the mouth works
        for s in "lr":
            e = "eyestalk_" + s
            look = 9.0 * slow[i] - 10.0 * (uhs[i] - slow[i])
            em = Bw.T @ turn(axis_lat, look) @ Bw @ held[e][:3, :3]
            local[e] = between(em, guard[e][:3, :3], smooth((k_ - (RELEASE_F + 4)) / 18.0))
            m = "mouth_" + s
            work = (.62 + .38 * math.sin(2 * math.pi * (2.6 * tt[i] + (0 if s == "l" else .31))) * math.cos(2 * math.pi * .7 * tt[i])) * (1 - smooth((k_ - RELEASE_F) / 14.0))
            if k_ < 5: work = 1 + (work - 1) * smooth(k_ / 5.0)
            local[m] = between(guard[m][:3, :3], held[m][:3, :3], work)
        frames.append(local)
        full = {b: rest[b].copy() for b in f.bones}
        for b in GESTURE: full[b][:3, :3] = local[b]
        w_ = f.world(full)
        P4 = w_["claw_propodus_" + side]
        up_ = np.array([0, DROP, 0])
        rows.append((host((P4 @ np.append(crab.G[side], 1))[:3]) + up_, host(w_["claw_dactyl_" + side][:3, 3]) + up_,
                     host(P4[:3, 3]) + up_, host(P4[:3, :3] @ crab.N[side])))
    rep = dict(marks=marks, G=Gs, t=tt, extra=extra, um=um, uh=uh, usd=usd, acc=acc)
    return frames, rows, extra[::SUB].copy(), rep


def snaps(k, seed):
    """The free claw's snaps: degrees added to its gape (a quick wide open and shut, two or three at uneven times)."""
    at = [(9, 26), (31, 22), (38, 28), (60, 24)] if seed % 2 else [(15, 27), (22, 20), (47, 28)]
    g = 0.0
    for a, w in at:
        d = k - a
        if 0 <= d < 3: g += w * smooth(d / 3.0)
        elif 3 <= d < 5: g += w + (-16.0 - w) * smooth((d - 3) / 2.0)
        elif 5 <= d < 11: g += -16.0 * (1 - smooth((d - 5) / 6.0))
    return g


# ------------------------------------------------------------------------------------------- the walk's feet

# rm_anim_crab_walk.py's own numbers (NEUTRAL, CRABS, JITTER, GROUP_A): where each foot stands under the body and when it
# does, so CrabMotion can keep the feet on the sand while the body turns, steps or is pressed down over them.
NEUTRAL = {("leg1", "l"): (0.35, 0.05), ("leg2", "l"): (0.30, 0.0), ("leg3", "l"): (0.35, 0.05), ("leg4", "l"): (0.0, -0.20),
           ("leg1", "r"): (0.30, 0.05), ("leg2", "r"): (0.35, -0.05), ("leg3", "r"): (0.30, 0.0), ("leg4", "r"): (0.0, -0.20)}
WALKERS = [dict(M=7, phi0=0.03, seed=11), dict(M=8, phi0=0.53, seed=23), dict(M=8, phi0=0.03, seed=37), dict(M=7, phi0=0.53, seed=51)]
JITTER, DUTY, WALKED = 0.022, 0.57, 9.0
LEGS = [(limb, side) for side in "lr" for limb in ("leg1", "leg2", "leg3", "leg4")]
GROUP_A = {("leg1", "l"), ("leg3", "l"), ("leg2", "r"), ("leg4", "r")}


def unit_hash(*k):
    h = 2166136261
    for x in k:
        for b in int(x).to_bytes(4, "little", signed=True): h = ((h ^ b) * 16777619) & 0xFFFFFFFF
    return (h >> 8) / float(1 << 24)


def feet(f):
    """([(name, x, z)] each leg's standing spot in the host frame, [[phase offset per leg] per crab])."""
    spots, phases = [], []
    for limb, side in LEGS:
        t = f.rest["%s_tip_%s" % (limb, side)][:3, 3]
        tuck, dy = NEUTRAL[limb, side]
        h = host([t[0] - (1 if side == "l" else -1) * tuck, t[1] + dy, 0.0])
        spots.append(("%s_%%s_%s" % (limb, side), h[0], h[2]))
    for c in WALKERS:
        phases.append([c["phi0"] + (0.0 if leg in GROUP_A else 0.5) + JITTER * (2 * unit_hash(c["seed"], i) - 1) for i, leg in enumerate(LEGS)])
    return spots, phases


def check_feet(f, spots, phases):
    """The walk clips' own feet against those numbers: the most any standing foot is off its spot (m)."""
    worst = 0.0
    for c, w in enumerate(WALKERS):
        stride = WALKED / w["M"]
        for k in range(0, f.frames("AN_Crab_Walk%d" % c), 7):
            u = (k / FPS) % 10.0
            d = min(u, 4.5) + max(0.0, min(u - 5.0, 4.5))
            x = d if d <= 4.5 else 9.0 - d
            world = f.world(f.local("AN_Crab_Walk%d" % c, k))
            for i, (name, hx, hz) in enumerate(spots):
                p = d / stride + phases[c][i]
                n = math.floor(p)
                if p - n >= DUTY: continue
                mid = (n + DUTY / 2 - phases[c][i]) * stride % WALKED
                mid = mid if mid <= 4.5 else 9.0 - mid
                tip = host(world[name % "tip"][:3, 3])
                worst = max(worst, float(np.linalg.norm(tip - np.array([hx, 0.0, hz + mid - x]))))
    return worst


# ------------------------------------------------------------------------------------------- the table

def write_table(table, shakes, spots, phases, json_path, cs_path):
    """claw_table.json and the C# table: the strike, lift and miss rows as they were, the shakes' new. shakes:
    [(clip, rows, extra)]."""
    data = dict(table)
    data["made_by"] = "rm_crab_shake.py (the shakes, the feet), rm_crab_grip.py (strike, lift, miss)"
    data["frames"] = {k: v for k, v in table["frames"].items() if k not in ("swing", "release", "toss")}
    data["frames"].update(shake_release=RELEASE_F, shake=END_F)
    clips = {k: v for k, v in table["clips"].items() if "_Toss_" not in k and "_Shake_" not in k}
    for name, rows, extra in shakes:
        clips[name] = dict((key, [[round(float(x), 5) for x in r[i]] for r in rows]) for i, key in enumerate("GJEN"))
        clips[name]["extra"] = [[round(float(x), 5) for x in e] for e in extra]
    data["clips"] = clips
    data["feet"] = dict(legs=[n for n, _, _ in spots], x=[round(x, 5) for _, x, _ in spots], z=[round(z, 5) for _, _, z in spots],
                        phase=[[round(p, 5) for p in row] for row in phases])
    with open(json_path, "w", encoding="utf-8", newline="\n") as fh: json.dump(data, fh, indent=1)
    I = "            "
    out = ["// <auto-generated> by ArtSource/PawnRush/RoyalMenagerieModels/animals/crab/rm_crab_shake.py (the strike, lift and",
           "// miss rows are rm_bake_crab_clips.py's): do not edit by hand - bake again. claw_table.json is the same table.",
           "namespace ChessFight.PawnRush", "{", "    static partial class CrabGrip", "    {",
           "        // the grip clips, in the order of TableStart; per frame (30 fps) the grip point G, the hinge J, the",
           "        // propodus head E (x, y, z in BeachCrab's frame, the body at the walk's mean height) and the jaws' normal N",
           "        static readonly string[] TableClips =", "        {"]
    out += [I + '"%s",' % n for n in clips]
    out += ["        };", "", "        static readonly int[] TableStart =", "        {"]
    at, starts = 0, []
    for c in clips.values():
        starts.append(at); at += len(c["G"])
    starts.append(at)
    out.append(I + ", ".join(str(x) for x in starts) + ",")
    out += ["        };", "", "        static readonly float[] TableData =", "        {"]
    for name, c in clips.items():
        out.append(I + "// %s" % name)
        for i in range(len(c["G"])):
            out.append(I + ", ".join("%.5ff" % x for key in "GJEN" for x in c[key][i]) + ",")
    out += ["        };", "",
            "        // the shake clips again, from the first in TableClips that has them: per frame what the clip cannot hold - how",
            "        // far the arm's push presses the shell down (m) and tips it (degrees: nose down, over to the claw's own side),",
            "        // and how the piece hangs (degrees: its feet out from the crab, twisted about its neck)",
            "        static readonly float[] ShakeData =", "        {"]
    for name, rows, extra in shakes:
        out.append(I + "// %s" % name)
        for e in extra: out.append(I + ", ".join("%.5ff" % x for x in e) + ",")
    out += ["        };", "",
            "        // the walk's feet: where each stands under the body (x, z in BeachCrab's frame) and where in its stride each",
            "        // crab's are at the cycle's start (strides; on the sand for the first Duty of each)",
            "        static readonly string[] LegNames =", "        {", I + ", ".join('"%s"' % (n % "{0}") for n, _, _ in spots) + ",", "        };", "",
            "        static readonly float[] LegSpots =", "        {", I + " ".join("%.5ff, %.5ff," % (x, z) for _, x, z in spots), "        };", "",
            "        static readonly double[] LegPhases =", "        {"]
    out += [I + " ".join("%.5f," % p for p in row) for row in phases]
    out += ["        };", "    }", "}", ""]
    with open(cs_path, "w", encoding="utf-8", newline="") as fh: fh.write("\r\n".join(out))
    return at


def tracks(f, frames):
    """The clip's curves for the file: {bone: (T, R)} of the ten bones that move, the angles running on without a jump."""
    out, rest = {}, f.rest_local()
    held = f.curves("AN_Crab_Lift_L_Near")
    for b in GESTURE:
        near, R = held[b][1][-1], []
        for fr in frames:
            near = F.matrix_euler(fr[b], near)
            R.append(near)
        out[b] = (np.tile(held[b][0][0], (len(frames), 1)), np.array(R))
    return out


def report(name, rows, extra, rep):
    G = np.array([r[0] for r in rows])
    v = np.gradient(rep["G"], rep["t"], axis=0)
    i = RELEASE_F * SUB
    low = (G[:RELEASE_F + 1, 1] + extra[:RELEASE_F + 1, 0]).min()
    ys = [rep["G"][int(a * FPS * SUB), 1] for a, _ in rep["marks"]]
    print("%s: the grip point %.2f .. %.2f m up (%.2f with the shell pressed), %.2f .. %.2f out; strokes %s m; at most %.1f m/s, %.0f m/s2; let go at %s" % (
        name, G[:RELEASE_F + 1, 1].min(), G[:RELEASE_F + 1, 1].max(), low, G[:RELEASE_F + 1, 0].min(), G[:RELEASE_F + 1, 0].max(),
        " ".join("%.2f" % x for x in np.abs(np.diff(ys))), np.linalg.norm(v[:i], axis=1).max(), np.abs(rep["acc"][:i]).max(), np.round(G[RELEASE_F], 3)))
    e = extra[:RELEASE_F + 1]
    print("    the shell %.3f .. %.3f m, tipped %.1f .. %.1f, over %.1f .. %.1f deg; the piece leans %.1f .. %.1f, twists %.1f .. %.1f deg" % (
        e[:, 0].min(), e[:, 0].max(), e[:, 1].min(), e[:, 1].max(), e[:, 2].min(), e[:, 2].max(), e[:, 3].min(), e[:, 3].max(), e[:, 4].min(), e[:, 4].max()))


def main():
    repo = os.environ.get("CRAB_REPO") or os.path.abspath(os.path.join(HERE, "..", "..", "..", "..", ".."))
    fbx = os.path.join(repo, "Assets", "Resources", "RoyalMenagerie", "Animals", "RM_A_Crab.fbx")
    table = os.path.join(repo, "ArtSource", "PawnRush", "RoyalMenagerieModels", "animals", "crab", "claw_table.json")
    cs = os.path.join(repo, "Assets", "Scripts", "PawnRush", "RoyalMenagerieCrabGripTable.cs")
    into = os.environ.get("CRAB_OUT")                               # a try: everything written there instead
    out = [os.path.join(into, os.path.basename(p)) if into else p for p in (fbx, table, cs)]
    crab = Crab(fbx, table)
    f = crab.file
    shakes, new = [], {}
    for side in "lr":
        for n in (3, 4, 5):
            name = "AN_Crab_Shake_%s_%d" % (side.upper(), n)
            frames, rows, extra, rep = make(crab, side, n, seed=(0 if side == "l" else 1))
            report(name, rows, extra, rep)
            shakes.append((name, rows, extra))
            new[name] = tracks(f, frames)
    spots, phases = feet(f)
    print("the walk clips' standing feet are where the table says within %.4f m" % check_feet(f, spots, phases))
    if "--dry" in sys.argv: return
    drop = [c for c in f.clips if "_Toss_" in c or "_Shake_" in c]
    n = write_table(crab.table, shakes, spots, phases, out[1], out[2])
    tmp = out[0] + ".new"
    f.swap(tmp, drop, new, "AN_Crab_Lift_L_Near")
    g = F.CrabFile(tmp)
    # nothing else moved: every node that is not of a clip dropped or made is the same
    kept = [c for c in f.clips if c not in drop]
    assert g.clips == kept + list(new), g.clips
    a = [e for e in f.objects if not e.id.startswith(b"Animation")]
    b = [e for e in g.objects if not e.id.startswith(b"Animation")]
    assert len(a) == len(b) and all(F.same_data(x, y) for x, y in zip(a, b)), "the model changed"
    for c in kept:
        for bone, (T, R) in f.curves(c).items():
            assert np.array_equal(T, g.curves(c)[bone][0]) and np.array_equal(R, g.curves(c)[bone][1]), c
    worst = 0.0
    for name, rows, _ in shakes:
        side = "l" if "_L_" in name else "r"
        for k in range(len(rows)):
            w = g.world(g.local(name, k))
            p = (w["claw_propodus_" + side] @ np.append(crab.G[side], 1))[:3]
            worst = max(worst, float(np.linalg.norm(host(p) + [0, DROP, 0] - rows[k][0])))
    os.replace(tmp, out[0])
    print("%s: %d clips (%d out, %d in); the grip point in the file and in the table within %.5f m; table %d frames" % (out[0], len(g.clips), len(drop), len(new), worst, n))


if __name__ == "__main__":
    main()

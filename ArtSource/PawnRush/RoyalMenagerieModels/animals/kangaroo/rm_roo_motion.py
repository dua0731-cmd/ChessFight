"""rm_roo_motion.py - the pouch kangaroos' hop, made anew (R1121, 2026-12-25, the user: "점프 뛰고 돌아서는 과정이 아직 많이
다듬어야 해"). Plain numpy: no Blender needed to work on it.

    "C:/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" rm_roo_motion.py [out folder]

One cycle of 6.9 s, 207 frames of 1/30 s, worked out in the zoo's own space for each of the three kangaroos from a list of
stances (a frame it lands, a frame it leaves, a place and a facing): it lands home, seats itself with one small hop, waits
with its pouch open, looks over its shoulder and stamps, turns round on the ground in small hops with its rider, loads,
leaps the ha-ha, tips the rider out ahead of its landing, turns back the same way and leaps home. Never more than some
10 degrees of turning is left to a leap.

 - the device's own transform (`root`, RoyalMenagerieTimes.Roo) stands still while the feet stand and goes from stance to
   stance on a thrown body's path (ROO_G); C# works it out from the same list (hops.json -> RoyalMenagerieKangarooTable.cs)
 - the hips: thrown while it is in the air, landing and leaving with the speed the throw has (no joints in the speed)
 - the feet: pinned to their places while they stand; two-bone legs
 - the turn: the head looks first (keys), the shoulders come some frames before the hips, the tail is dragged behind them
   and swings past (a chain simulated with the ground under it); ears, arms and the pouch swing after the body

Writes roo_motion.npz: for each kangaroo at 60 a second the pose of every bone in its device's frame, the device's path and
the pouch's frame.

Frames: the kangaroo's own +x its left (it faces -Y), z up. The world here: X = Unity x, Y = Unity z, Z = Unity y, which is
right-handed; a Unity yaw turns the other way about Z.
"""
import json
import math
import os
import sys

import numpy as np

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rm_pouch_shape as PS         # noqa: E402

FPS, SUB = 30, 8                    # keys are in frames of 1/30 s; worked out 8 times a frame
CYCLE, GAP = 207, 69
G = 14.7
CZ, L1, L2 = 54.0, 4.4, 8.8
RADIUS = (38.5, 42.5, 46.5)
HOME_B, LAND_B, EDGE_HOME, EDGE_LAND = 64.0, 48.0, 62.0, 52.0
AHEAD = .35                         # the model's origin ahead of the device's
N = CYCLE * SUB
T = np.arange(N) / SUB              # frames
DT = 1.0 / (FPS * SUB)

RIG = np.load(os.path.join(HERE, "roo_rig.npz"))
NAMES = [str(n) for n in RIG["names"]]
IX = {n: i for i, n in enumerate(NAMES)}
PARENT = [int(p) for p in RIG["parent"]]
REST = RIG["B"]
HEAD = REST[:, :3, 3]
TAILP = HEAD + REST[:, :3, 1] * RIG["L"][:, None]


# ------------------------------------------------------------------ small tools

GAPE = 20.0                      # how far the pouch's front lip is let down while it waits (degrees)

def P(bearing, r, y):
    b = math.radians(bearing)
    return np.array([r * math.sin(b), CZ + r * math.cos(b), y])


def yaw_m(deg):
    """Kangaroo frame -> world, facing the Unity yaw `deg` (an array: one each)."""
    a = np.radians(np.asarray(deg, float))
    c, s, o = np.cos(a), np.sin(a), np.zeros_like(a)
    return np.stack([np.stack([-c, -s, o], -1), np.stack([s, -c, o], -1), np.stack([o, o, o + 1], -1)], -2)


def rx(deg):
    a = np.radians(np.asarray(deg, float))
    c, s, o = np.cos(a), np.sin(a), np.zeros_like(a)
    return np.stack([np.stack([o + 1, o, o], -1), np.stack([o, c, -s], -1), np.stack([o, s, c], -1)], -2)


def ry(deg):
    a = np.radians(np.asarray(deg, float))
    c, s, o = np.cos(a), np.sin(a), np.zeros_like(a)
    return np.stack([np.stack([c, o, s], -1), np.stack([o, o + 1, o], -1), np.stack([-s, o, c], -1)], -2)


def rz(deg):
    a = np.radians(np.asarray(deg, float))
    c, s, o = np.cos(a), np.sin(a), np.zeros_like(a)
    return np.stack([np.stack([c, -s, o], -1), np.stack([s, c, o], -1), np.stack([o, o, o + 1], -1)], -2)


def mv(m, v):
    return np.einsum("...ij,...j->...i", m, v)


def rotvec(m):
    """Rotation matrices -> axis x angle (radians)."""
    w = np.stack([m[..., 2, 1] - m[..., 1, 2], m[..., 0, 2] - m[..., 2, 0], m[..., 1, 0] - m[..., 0, 1]], -1) * .5
    s = np.linalg.norm(w, axis=-1)
    c = np.clip((np.trace(m, axis1=-2, axis2=-1) - 1) * .5, -1, 1)
    a = np.arctan2(s, c)
    return w * np.where(s > 1e-9, a / np.maximum(s, 1e-9), 1.0)[..., None]


def from_rotvec(w):
    a = np.linalg.norm(w, axis=-1)
    u = w / np.maximum(a, 1e-12)[..., None]
    K = np.zeros(w.shape[:-1] + (3, 3))
    K[..., 0, 1], K[..., 0, 2], K[..., 1, 0] = -u[..., 2], u[..., 1], u[..., 2]
    K[..., 1, 2], K[..., 2, 0], K[..., 2, 1] = -u[..., 0], -u[..., 1], u[..., 0]
    s, c = np.sin(a)[..., None, None], np.cos(a)[..., None, None]
    return np.eye(3) + s * K + (1 - c) * (K @ K)


def blur(x, frames):
    """A periodic curve evened out over `frames` (a bell's width)."""
    if frames <= 0:
        return x
    f = np.fft.rfftfreq(N, 1.0 / SUB)         # per frame
    g = np.exp(-2 * (math.pi * f * frames) ** 2)
    return np.fft.irfft(np.fft.rfft(x, axis=0) * g.reshape((-1,) + (1,) * (x.ndim - 1)), N, axis=0)


def track(keys, soft=.9, wind=0.0):
    """A periodic channel through its keys (frame, value), without swinging past them (monotone slopes), evened out.
    `wind`: how much it has grown by the end of the cycle."""
    keys = sorted((float(t), np.atleast_1d(np.asarray(v, float))) for t, v in keys)
    t = np.array([k[0] for k in keys])
    v = np.array([k[1] for k in keys])
    t = np.concatenate([t[-2:] - CYCLE, t, t[:2] + CYCLE])
    v = np.concatenate([v[-2:] - wind, v, v[:2] + wind])
    h, d = np.diff(t), np.diff(v, axis=0) / np.maximum(np.diff(t), 1e-6)[:, None]
    m = np.zeros_like(v)
    for i in range(1, len(t) - 1):
        a, b = d[i - 1], d[i]
        w1, w2 = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]
        ok = a * b > 0
        m[i] = np.where(ok, (w1 + w2) / np.where(ok, w1 / np.where(a == 0, 1, a) + w2 / np.where(b == 0, 1, b), 1), 0)
    i = np.clip(np.searchsorted(t, T, "right") - 1, 0, len(t) - 2)
    s = ((T - t[i]) / h[i])[:, None]
    H = h[i][:, None]
    out = (v[i] * (1 + 2 * s) * (1 - s) ** 2 + m[i] * H * s * (1 - s) ** 2 + v[i + 1] * s * s * (3 - 2 * s) + m[i + 1] * H * s * s * (s - 1))
    ramp = (T / CYCLE)[:, None] * wind
    out = blur(out - ramp, soft) + ramp
    return out[:, 0] if out.shape[1] == 1 else out


def hermite(t, keys):
    """Through keys (frame, value, speed per second or None = a hold or an average) at frames t."""
    ts = np.array([k[0] for k in keys], float)
    vs = np.array([np.asarray(k[1], float) for k in keys])
    ms = []
    for i, k in enumerate(keys):
        if k[2] is not None:
            ms.append(np.asarray(k[2], float) / FPS)
        else:
            a = (vs[i] - vs[i - 1]) / (ts[i] - ts[i - 1])
            b = (vs[i + 1] - vs[i]) / (ts[i + 1] - ts[i])
            ms.append(np.where(a * b > 0, 2 * a * b / np.where(np.abs(a + b) < 1e-9, 1, a + b), 0))
    ms = np.array(ms)
    i = np.clip(np.searchsorted(ts, t, "right") - 1, 0, len(ts) - 2)
    H = (ts[i + 1] - ts[i])[:, None]
    s = ((t - ts[i])[:, None]) / H
    return (vs[i] * (1 + 2 * s) * (1 - s) ** 2 + ms[i] * H * s * (1 - s) ** 2 + vs[i + 1] * s * s * (3 - 2 * s) + ms[i + 1] * H * s * s * (s - 1))


def soft(x, most):
    """x, never past `most` (bent, not cut)."""
    return most * np.tanh(x / most)


def swing(drive, hz, damp, gain):
    """What hangs on a body and follows it late: x'' = -(2 pi hz)^2 x - 2 damp (2 pi hz) x' + gain * drive, periodic."""
    w0 = 2 * math.pi * hz
    w = 2 * math.pi * np.fft.rfftfreq(N, DT)
    r = gain / (w0 * w0 - w * w + 2j * damp * w0 * w)
    return np.fft.irfft(np.fft.rfft(drive, axis=0) * r.reshape((-1,) + (1,) * (drive.ndim - 1)), N, axis=0)


def rate(x):
    return (np.roll(x, -1, 0) - np.roll(x, 1, 0)) / (2 * DT)


def smooth(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2 * x)


def quick(x):
    """0 -> 1, still at both ends, its speed joined too."""
    x = np.clip(x, 0, 1)
    return x ** 3 * (10 - 15 * x + 6 * x * x)


# ------------------------------------------------------------------ what each kangaroo does

def heading(a, b):
    return math.degrees(math.atan2(b[0] - a[0], b[1] - a[1]))


def plan(i):
    """Kangaroo i's stances: (frame it lands, frame it leaves, the device's place, its yaw), the first at frame 0; the yaws
    run on past 360 (never wound back)."""
    home, land = P(HOME_B, RADIUS[i], L1), P(LAND_B, RADIUS[i], L2)
    out = heading(home, land) % 360                          # 326 or so: the way over the ha-ha
    back = heading(land, home) % 360                         # 146
    face = (160.0, 172.0, 182.0)[i]                          # at home: to those who come up the east tier

    def near(p, yaw, ahead, side=0.0):
        m = yaw_m(yaw)
        return p + m @ np.array([side, -ahead, 0.0])
    if i == 0:      # steady: two hops round to the right, back round to the left
        rows = [(0, 13, home, face - 16), (19, 73, home, face),
                (80, 84, near(home, face, .05, -.16), face + 76), (91, 101, near(home, face, -.05, -.22), out - 7),
                (133, 152, land, out - 3), (159, 163, near(land, out, -.05, .20), out - 3 - 84), (170, 177, near(land, out, -.25, .1), back - 360 + 360 - 0)]
        spin = -1
    elif i == 1:    # light on its feet: three quick hops round, back the other way round
        rows = [(0, 11, home, face - 20), (17, 72, home, face),
                (78, 81, near(home, face, .02, -.12), face + 46), (87, 90, near(home, face, -.02, -.2), face + 98),
                (96, 104, near(home, face, -.1, -.22), out - 5),
                (136, 154, land, out - 6), (161, 165, near(land, out, -.05, -.20), out - 6 + 92), (171, 178, near(land, out, -.22, -.08), back + 360)]
        spin = 1
    else:           # heavy: one small hop, one wide; back in one wide, one small
        rows = [(0, 14, home, face - 13), (21, 74, home, face),
                (80, 84, near(home, face, .05, -.12), face + 48), (92, 102, near(home, face, -.1, -.26), out - 9),
                (134, 153, land, out - 2), (161, 165, near(land, out, -.08, .24), out - 2 - 104), (171, 178, near(land, out, -.25, .1), back)]
        spin = -1
    # yaws in one run
    yaws = [r[3] for r in rows]
    if spin < 0:
        yaws[-1] = yaws[4 if len(rows) == 7 else 5] - (yaws[4 if len(rows) == 7 else 5] - back) % 360 - 2
    else:
        yaws[-1] = yaws[5] + (back - yaws[5]) % 360 - 4
    rows = [dict(land=a, off=b, at=np.asarray(p, float), yaw=float(y)) for (a, b, p, _), y in zip(rows, yaws)]
    return rows, 360.0 * (1 if spin > 0 else 0), dict(home=home, land=land, out=out, back=back, face=face)


# the hips over the device's own place: ahead of it, up
SIT = (-.42, 1.34)


def motion(i, note=print):
    rows, wind, info = plan(i)
    K = len(rows)
    far = next(k for k in range(K) if rows[k]["at"][2] > L2 - .1)        # the stance it pours in
    load, homeward = far - 1, K - 1
    nxt = [dict(rows[(k + 1) % K]) for k in range(K)]
    nxt[-1]["land"] += CYCLE
    nxt[-1]["yaw"] += wind
    big = [k in (load, homeward) for k in range(K)]          # the leap out, the leap home

    # -------------------------------------------------- the device: still in a stance, thrown between two
    root, ryaw, air = np.zeros((N, 3)), np.zeros(N), np.zeros(N, bool)
    which = np.zeros(N, int)
    for k, r in enumerate(rows):
        m = (T >= r["land"]) & (T < r["off"])
        root[m], ryaw[m], which[m] = r["at"], r["yaw"], k
        q = nxt[k]
        m = (T >= r["off"]) & (T < q["land"])
        sec = (q["land"] - r["off"]) / FPS
        s = (T[m] - r["off"]) / (q["land"] - r["off"])
        p = r["at"] + (q["at"] - r["at"]) * s[:, None]
        up = (q["at"][2] - r["at"][2] + .5 * G * sec * sec) / sec
        p[:, 2] = r["at"][2] + up * s * sec - .5 * G * (s * sec) ** 2
        root[m], ryaw[m], air[m], which[m] = p, r["yaw"] + (q["yaw"] - r["yaw"]) * smooth(s), True, k

    # -------------------------------------------------- the way the hips face: through the stances' own, never still between
    keys = []
    for k, r in enumerate(rows):
        a, b = r["land"], r["off"]
        if b - a > 30:                                       # the long wait at home
            keys += [(a + 3, r["yaw"]), (b - 7, r["yaw"]), (b - 1.5, r["yaw"] + 7)]
        elif k == far:
            d = np.sign(rows[k + 1]["yaw"] - r["yaw"])
            keys += [(a + 2, r["yaw"]), (b - 6, r["yaw"]), (b - 1, r["yaw"] + 8 * d)]
        elif big[k]:                                         # loading: it has stopped turning before it pushes
            keys += [(a + 1.5, r["yaw"] - 5 * np.sign(r["yaw"] - rows[k - 1]["yaw"])), (b - 3, r["yaw"]), (b, r["yaw"] + (nxt[k]["yaw"] - r["yaw"]) * .15)]
        elif k == 0:
            keys += [(a + 1, r["yaw"]), (b - 4, r["yaw"] + 1.5), (b, r["yaw"] + 5)]
        else:
            keys += [((a + b) * .5, r["yaw"])]
    body = track(keys, 1.3, wind)

    def ahead(yaw, f, h):                                    # a point over a place
        return yaw_m(yaw) @ np.array([0.0, -f, h])

    # -------------------------------------------------- the hips
    def at(frame):
        """The body's yaw at a frame (whole eighths), past the cycle's end too."""
        n = int(round(frame * SUB))
        return body[n % N] + wind * (n // N)
    OFF = {k: ((.22, 2.12) if k == load else (.34, 1.92) if k == homeward else (-.38, 1.56 if k < 2 else 1.66)) for k in range(K)}
    LAND = {k: ((-1.02, 1.88) if k == far else (-1.0, 1.95) if k == 0 else (-.45, 1.56 if k == 1 else 1.66)) for k in range(K)}
    away, to, v_off, v_land = {}, {}, {}, {}
    for k, r in enumerate(rows):
        q = nxt[k]
        j = (k + 1) % K
        away[k] = r["at"] + ahead(at(r["off"]), *OFF[k])
        to[j] = q["at"] + ahead(at(q["land"]), *LAND[j])
        sec = (q["land"] - r["off"]) / FPS
        v = (to[j] - away[k]) / sec
        v_off[k] = v + np.array([0, 0, .5 * G * sec])
        v_land[j] = v - np.array([0, 0, .5 * G * sec])
    hips = np.zeros((N, 3))
    for k, r in enumerate(rows):
        a, b, y = r["land"], r["off"], r["yaw"]
        o = [(a, to[k], v_land[k])]

        def key(t, f, h, v=None):
            o.append((t, r["at"] + ahead(at(t), f, h), v))
        if k == 0:                                           # home from the ha-ha: down deep, over its toes, up into the seat hop
            key(a + 4.4, -.22, 1.13, yaw_m(y) @ np.array([0, -3.0, 0]))
            key(a + 7.5, -.12, 1.24)
            key(b - 2.5, -.36, 1.30)
        elif k == 1:                                         # sits, waits, dips
            key(a + 3.5, -.41, 1.23, np.zeros(3))
            key(a + 9, SIT[0], SIT[1] + .015, np.zeros(3))
            for n, t in enumerate(np.linspace(a + 17, b - 15, 5)):
                key(t, SIT[0] - .004 * (n % 2), SIT[1] - .012 * (n % 2), np.zeros(3))
            key(b - 5, -.50, 1.20, np.zeros(3))
        elif k == far:                                       # over its toes into the bow, back up
            key(a + 4.5, -.16, 1.44)
            key(a + 10.5, -.12, 1.62, np.zeros(3))
            key(b - 4.0, -.42, 1.44)
            key(b - 2.5, -.44, 1.40)
        elif k == load:
            key(a + 3.0, -.54, 1.32)
            key(b - 5.6, -.64, 1.23, np.zeros(3))
        elif k == homeward:
            key(a + 2.2, -.56, 1.32)
            key(b - 4.0, -.68, 1.24, np.zeros(3))
        o.append((b, away[k], v_off[k]))
        m = (T >= a) & (T < b)
        hips[m] = hermite(T[m], o)
        sec = (nxt[k]["land"] - b) / FPS
        m = (T >= b) & (T < nxt[k]["land"])
        s = ((T[m] - b) / FPS)[:, None]
        hips[m] = away[k] + v_off[k] * s - np.array([0, 0, .5 * G]) * s * s
    hips = blur(hips, .55)
    v_hips = rate(hips)
    a_hips = blur(rate(v_hips), .8)

    # -------------------------------------------------- the lean, bone by bone
    def spread(vals):
        """Keys by moments every kangaroo has: (home) ..."""
        return vals
    F, LO, HO = rows[far], rows[load], rows[homeward]
    S1, S0 = rows[1], rows[0]
    turns = [r for k, r in enumerate(rows) if k not in (0, 1, load, far, homeward)]
    pitch_keys = [(S0["land"], 2), (S0["land"] + 4.5, 15), (S0["off"] - 3, 12), (S0["off"] + 3, 9), (S1["land"] + 3, 14), (S1["land"] + 10, 10),
                  (S1["off"] - 20, 10), (S1["off"] - 5, 13), (S1["off"] + 3, 9), (LO["land"] + 3, 11), (LO["off"] - 5, 12), (LO["off"], 38), (LO["off"] + 9, 44),
                  (F["land"] - 9, 20), (F["land"], 3), (F["land"] + 4, 13), (F["land"] + 10.5, 42), (F["land"] + 12.5, 37), (F["off"] - 2, 11), (F["off"] + 4, 10),
                  (HO["land"] + 2.5, 11), (HO["off"] - 4, 12), (HO["off"], 46), (HO["off"] + 9, 48), (CYCLE - 9, 20)]
    curl_keys = [(S0["land"], 10), (S0["land"] + 5, 40), (S0["off"] - 2, 14), (S1["land"] + 4, 24), (S1["land"] + 10, 18), (S1["off"] - 20, 17), (S1["off"] - 5, 31), (S1["off"] + 3, 12),
                 (LO["land"] + 3, 36), (LO["off"] - 5, 46), (LO["off"], 4), (LO["off"] + 10, 10), (F["land"] - 8, 18), (F["land"], 12), (F["land"] + 5, 30),
                 (F["land"] + 11, 24), (F["off"] - 2, 16), (F["off"] + 4, 12), (HO["land"] + 2.5, 38), (HO["off"] - 4, 48), (HO["off"], 2), (HO["off"] + 10, 12), (CYCLE - 8, 20)]
    for r in turns:
        pitch_keys.append(((r["land"] + r["off"]) / 2, 11))
        curl_keys.append(((r["land"] + r["off"]) / 2, 22))
    pitch, curl = track(pitch_keys, 1.0), track(curl_keys, 1.0)
    breath = np.sin(2 * math.pi * 5 * T / CYCLE + i * 2.1)
    curl = curl + 1.2 * breath
    turn_rate = blur(rate(body - T / CYCLE * wind) + wind / (CYCLE / FPS), 1.0)            # deg/s
    bank = np.clip(-turn_rate * .022, -9, 9)
    R_hips = yaw_m(body) @ ry(bank) @ rx(pitch)

    # shoulders before hips: what the hips will face some frames on
    def on(frames):
        n = int(frames * SUB)
        x = np.roll(body, -n)
        x[N - n:] += wind
        return x
    twist = np.clip(blur(on(4.5 + .5 * i) - body, 1.0), -34, 34)
    # the look: its own keys, unwound like the body
    look = look_track(i, rows, wind, info)
    nod = track([(S0["land"], -6), (S0["land"] + 5, 14), (S0["off"], 0), (S1["land"] + 8, 4 + 2 * i), (S1["off"] - 30, 9 - 3 * i), (S1["off"] - 19, -7), (S1["off"] - 6, 3), (S1["off"] + 4, -2),
                 (LO["land"] + 3, 2), (LO["off"] - 4, 6), (LO["off"] + 3, -8), (LO["off"] + 14, 4), (F["land"] - 5, 16), (F["land"] + 1, 8), (F["land"] + 7, 26), (F["land"] + 12, 34),
                 (F["off"] - 2, 10), (F["off"] + 5, -3), (HO["land"] + 3, 4), (HO["off"], -4), (HO["off"] + 12, 18), (CYCLE - 5, 14)], 1.3) + .8 * np.roll(breath, 40)

    # -------------------------------------------------- bones: turns from rest, all in the world
    R = {"hips": R_hips}
    pos = {"hips": hips}
    R["root"], pos["root"] = yaw_m(ryaw), root + mv(yaw_m(ryaw), np.array([0, -AHEAD, 0.0]))

    def join(n):
        """Where bone n's head is, hung on its parent."""
        p = NAMES[PARENT[IX[n]]]
        pos[n] = pos[p] + mv(R[p], HEAD[IX[n]] - HEAD[IX[p]])
        return pos[n]

    def child(n, m):
        p = NAMES[PARENT[IX[n]]]
        join(n)
        R[n] = R[p] @ m
    for n, w in (("spine_01", .42), ("spine_02", .36), ("spine_03", .22)):
        child(n, rz(-twist * w) @ rx(curl * w))
    # the head to where it looks, the neck sharing the way there
    face = yaw_m(look) @ ry(np.clip((look - body - twist) * .10, -7, 7)) @ rx(nod)
    part = rotvec(np.swapaxes(R["spine_03"], -1, -2) @ face)
    ang = np.linalg.norm(part, axis=1)
    part = part * np.minimum(1.0, np.radians(108) / np.maximum(ang, 1e-6))[:, None]
    for n, w in (("neck_01", .27), ("neck_02", .55), ("head", 1.0)):
        join(n)
        R[n] = R["spine_03"] @ from_rotvec(part * w)
    # ears: laid back by speed and by the head's own jerks, one a little later than the other
    v_head = rate(pos["head"])
    a_head = blur(rate(v_head), .8)
    fwd = -np.swapaxes(R["head"], -1, -2)[:, 1, :]           # its own -y in the world
    upw = np.swapaxes(R["head"], -1, -2)[:, 2, :]
    push = np.einsum("ij,ij->i", a_head, upw) * .7 + np.einsum("ij,ij->i", a_head, fwd) * .7
    side_a = np.einsum("ij,ij->i", a_head, np.swapaxes(R["head"], -1, -2)[:, 0, :])
    wind_back = np.clip(np.linalg.norm(v_head, axis=1) / 11, 0, 1)
    for s, e in ((1, "l"), (-1, "r")):
        late = swing(push, 3.1 + .35 * s, .34, 1.0)
        lat = swing(side_a, 3.0, .4, 1.0)
        a1 = -soft(late * 150, 30) - 24 * blur(wind_back, 3)
        child("ear_01_" + e, rx(a1) @ ry(soft(-lat * 120, 14)))
        child("ear_02_" + e, rx(blur(np.roll(a1, int(1.6 * SUB)), .8) * .75))
    # arms: paws by the pouch's rim while it waits, thrown up and back by the push, together ahead in the air
    up_a = np.einsum("ij,ij->i", a_hips, R_hips[:, :, 2])
    flap = swing(up_a, 2.7, .42, 1.0)
    arm = track([(S0["land"], -44), (S0["land"] + 5, -6), (S0["off"], -30), (S1["land"] + 8, -25), (S1["off"] - 18, -25), (S1["off"] - 5, -8), (S1["off"] + 4, -32),
                 (LO["land"] + 3, -4), (LO["off"] - 5, 18), (LO["off"], -30), (LO["off"] + 10, -16), (F["land"] - 6, -46), (F["land"] + 4, -26), (F["land"] + 11, -62), (F["off"] - 1, -28),
                 (HO["land"] + 2.5, -4), (HO["off"] - 4, 18), (HO["off"], -34), (HO["off"] + 10, -40), (CYCLE - 6, -56)], 1.2)
    fore = track([(S0["land"], 20), (S0["land"] + 5, -14), (S0["off"], 6), (S1["land"] + 8, 14), (S1["off"] - 18, 14), (S1["off"] - 5, -8), (S1["off"] + 4, 4),
                  (LO["land"] + 3, -12), (LO["off"] - 5, -30), (LO["off"], -2), (LO["off"] + 10, -26), (F["land"] - 6, 12), (F["land"] + 4, 0), (F["land"] + 11, 34), (F["off"] - 1, 8),
                  (HO["land"] + 2.5, -12), (HO["off"] - 4, -30), (HO["off"], -2), (HO["off"] + 10, -26), (CYCLE - 6, 14)], 1.2)
    wide = track([(S0["land"], 16), (S0["land"] + 6, 6), (S1["land"] + 8, 4), (S1["off"] - 8, 4), (LO["off"], 14), (LO["off"] + 9, 4), (F["land"], 14), (F["land"] + 11, 24), (F["off"], 5),
                  (HO["off"], 16), (HO["off"] + 9, 16), (CYCLE - 6, 18)], 1.3)
    # -------------------------------------------------- the legs
    feet = legs(i, rows, nxt, big, far, load, homeward, body, wind, hips, R, pos, note, root)
    # -------------------------------------------------- the pouch: level however the body leans, poured with the bow
    tip = track([(S0["land"], 12), (S0["land"] + 5, 2), (S0["off"], 10), (S1["land"] + 8, 8), (S1["off"] - 10, 8), (S1["off"] - 4, 9), (S1["off"] + 3, 3), (LO["land"] + 3, 9), (LO["off"] - 5, 11), (LO["off"], -2),
                 (LO["off"] + 9, -7), (F["land"] - 7, 2), (F["land"] + 2, 0), (F["land"] + 6, 16), (F["land"] + 10.5, 62), (F["land"] + 12.5, 58), (F["off"] - 1, 13), (F["off"] + 5, 5), (HO["land"] + 3, 9), (HO["off"] - 4, 11),
                 (HO["off"], 6), (HO["off"] + 10, 14), (CYCLE - 8, 16)], .9)
    sway = soft(swing(up_a, 3.2, .33, 1.0) * 100, 8)
    push = track([(S0["land"], 0), (S1["land"], 0), (LO["off"] + 9, 0), (F["land"] + 4, 0), (F["land"] + 10.5, 1), (F["land"] + 12.5, 1), (F["off"] - 1, 0), (HO["off"], 0)], .9)
    pos["pouch"] = pos["hips"] + mv(R_hips, HEAD[IX["pouch"]] - HEAD[IX["hips"]]) + mv(yaw_m(body), np.array([0, -.24, .35])) * push[:, None]
    R["pouch"] = yaw_m(body) @ ry(bank * .6) @ rx(tip + sway)
    bob = soft(swing(up_a, 3.6, .3, 1.0) * .8, .05)          # its bottom, late by its own weight: down is +
    heavy = soft(swing(up_a, 2.3, .26, 1.0) * 1.1, .09)      # how much more of it with someone in the pouch (the game adds it)
    # never into the ground: a soft sack is pushed up against the belly
    low = np.min([mv(R["pouch"], q - HEAD[IX["pouch"]])[:, 2] for q in UNDER], axis=0) + pos["pouch"][:, 2]
    floor = np.where(air, -99.0, root[:, 2])
    raise_ = blur(np.maximum(floor + .03 - low, 0), .8)
    raise_ = np.maximum(raise_, floor + .012 - low)
    raise_ = np.maximum(raise_, 0)
    pos["pouch"] = pos["pouch"] + raise_[:, None] * np.array([0, 0, 1.0])
    note("  pouch pushed up off the ground by %.3f m at frame %.1f" % (raise_.max(), T[raise_.argmax()]))
    # its mouth: held wide open to whoever is coming while it waits (GAPE; the judged pouch, KangarooPouchShape, is this one), shut as it sets off
    gape = track([(S0["land"] - 1, -8), (S0["land"] + 4, GAPE), (S1["land"] + 6, GAPE), (S1["off"] - 3, GAPE), (S1["off"] + 4, -9), (LO["off"], -13), (F["land"] - 4, -10), (F["land"] + 4, -4), (F["land"] + 9, 26), (F["land"] + 12.5, 24),
                  (F["off"], -6), (HO["off"], -15), (CYCLE - 7, -15)], 1.0)
    for n, m in (("pouch_lip", rx(gape)), ("pouch_l", ry(gape * .4)), ("pouch_r", ry(-gape * .4)), ("pouch_floor", rx(np.zeros(N)))):
        child(n, m)
    pos["pouch_floor"] = pos["pouch_floor"] - R["pouch"][:, :, 2] * bob[:, None]
    # -------------------------------------------------- the arms: as thrown (the keys above), or a paw on each side of the rim
    hold = track([(S0["land"], .1), (S0["land"] + 6, .5), (S1["land"] + 6, 1), (S1["off"] + 2, 1), (LO["off"] - 3, 1), (LO["off"] + 3, .8), (LO["off"] + 12, 1), (F["land"] - 6, .9), (F["land"] - 1, .25), (F["land"] + 6, 1),
                  (F["land"] + 12, 1), (HO["off"] - 3, 1), (HO["off"] + 3, .2), (CYCLE - 8, .2)], 1.4)
    for s, e in ((1, "l"), (-1, "r")):
        lead = blur(np.roll(arm, int((.7 if s > 0 else 0) * SUB)), .4)
        keep = 1 - .8 * hold
        child("upperarm_" + e, ry(-s * wide) @ rx(lead + soft(flap * 160, 20) * keep))
        child("forearm_" + e, rx(fore + soft(np.roll(flap, SUB) * 110, 15) * keep))
        join("hand_" + e)
        reach_arm(s, e, hold, R, pos)
        child("hand_" + e, rx(soft(np.roll(flap, 2 * SUB) * 180, 22) * keep - .25 * fore * (1 - hold) + 24 * hold))

    # -------------------------------------------------- the tail
    lift = track([(S0["land"], -4), (S0["land"] + 6, 10), (S1["land"] + 6, 4), (S1["off"] - 8, 3), (S1["off"] + 2, 17), (LO["land"] + 2, 16), (LO["off"] - 4, 14), (LO["off"] + 1, -14), (LO["off"] + 12, 6), (F["land"] - 5, 2),
                  (F["land"] + 2, 10), (F["land"] + 11, -14), (F["off"] - 2, 14), (F["off"] + 6, 20), (HO["land"] + 2, 16), (HO["off"] - 3, 13), (HO["off"] + 1, -16), (HO["off"] + 12, 4), (CYCLE - 5, 0)], 1.4)
    tail(i, R, pos, lift, info, note)
    # -------------------------------------------------- everything in the device's frame, at 60 a second
    M = np.zeros((N, len(NAMES), 4, 4))
    M[..., 3, 3] = 1
    toR = np.swapaxes(yaw_m(ryaw), -1, -2)
    o = root + mv(yaw_m(ryaw), np.array([0, -AHEAD, 0.0]))
    for n, j in IX.items():
        M[:, j, :3, :3] = toR @ R[n] @ REST[j, :3, :3]
        M[:, j, :3, 3] = mv(toR, pos[n] - o)
    return dict(M=M, root=root, yaw=ryaw, air=air, rows=rows, wind=wind, info=info, hips=hips, body=body, look=look, twist=twist, feet=feet, R=R, pos=pos, tip=tip + sway, bob=bob, gape=gape, heavy=heavy,
                far=far, load=load, homeward=homeward)


# the sack's underside, for the ground
UNDER = [np.array([x, y, PS.FLOOR - PS.WALL + z]) for x, y, z in ((0, PS.CY, 0), (.3, PS.CY, .01), (-.3, PS.CY, .01), (0, -.68, .02), (0, -.15, .02), (.5, PS.CY, .12), (-.5, PS.CY, .12), (0, -.85, .12), (0, -.97, .36))]


def reach_arm(s, e, hold, R, pos):
    """The wrist brought over the pouch's rim (as far as `hold` says), the elbow out and back."""
    u, f, h = "upperarm_" + e, "forearm_" + e, "hand_" + e
    phi = math.radians(74)
    x, y = PS.plan(phi)
    grip = np.array([s * (x + .03), y - .02, PS.rim_height(phi) + PS.RIM_R + .13])
    want = pos["pouch"] + mv(R["pouch"], grip - HEAD[IX["pouch"]])
    a, elbow, wrist = pos[u], pos[f], pos[h]
    goal = wrist + (want - wrist) * hold[:, None]
    l1, l2 = np.linalg.norm(HEAD[IX[f]] - HEAD[IX[u]]), np.linalg.norm(HEAD[IX[h]] - HEAD[IX[f]])
    d = goal - a
    r = np.linalg.norm(d, axis=1)
    top = (l1 + l2)
    reach = np.clip(np.minimum(r, .985 * top), abs(l1 - l2) + .02, None)
    reach = blur(reach, .4)
    d = d / r[:, None]
    pole = mv(R["spine_03"], np.array([s * .85, .45, -.35]))
    own = elbow - a
    own = own / np.linalg.norm(own, axis=1, keepdims=True)
    pole = own * (1 - hold)[:, None] + pole * hold[:, None]
    n = np.cross(d, pole)
    n /= np.linalg.norm(n, axis=1, keepdims=True)
    ca = np.clip((l1 * l1 + reach ** 2 - l2 * l2) / (2 * l1 * reach), -1, 1)
    e2 = a + d * (l1 * ca)[:, None] + np.cross(n, d) * (l1 * np.sqrt(1 - ca * ca))[:, None]
    w2 = a + d * reach[:, None]

    def bend(m, was, now):
        """m turned the least way that takes direction was to now."""
        was = was / np.linalg.norm(was, axis=1, keepdims=True)
        now = now / np.linalg.norm(now, axis=1, keepdims=True)
        ax = np.cross(was, now)
        sn = np.linalg.norm(ax, axis=1)
        an = np.arctan2(sn, np.einsum("ij,ij->i", was, now))
        return from_rotvec(ax / np.maximum(sn, 1e-9)[:, None] * an[:, None]) @ m
    R[u] = bend(R[u], elbow - a, e2 - a)
    R[f] = bend(R[f], wrist - elbow, w2 - e2)
    pos[f], pos[h] = e2, w2


def look_track(i, rows, wind, info):
    """Where the head faces (yaw), before the rest of it: at those who come; over its shoulder at the far bank as it stamps;
    ahead of each hop of the turn; at its landing; down after the one it tips out; home again."""
    S0, S1 = rows[0], rows[1]
    far = next(k for k in range(len(rows)) if rows[k]["at"][2] > L2 - .1)
    LO, F, HO = rows[far - 1], rows[far], rows[-1]
    a, b = S1["land"], S1["off"]
    y1, out, d = S1["yaw"], LO["yaw"], np.sign(rows[far + 1]["yaw"] - F["yaw"])
    peek = min(out - y1, 92.0)
    glance = ((10, -14), (-18, 16), (12, 4))[i]
    k = [(0, S0["yaw"] + 2), (6, S0["yaw"] + 8), (a - 2, y1 + 2), (a + 8, y1 + glance[0]), (a + 19, y1 + glance[0]), (a + 23, y1 + glance[1]), (b - 25 - i, y1 + glance[1]),
         (b - 19 - i, y1 + peek), (b - 9 - i, y1 + peek + 4), (b - 3, y1 + peek * .8 + 6), (b + 5, y1 + (out - y1) * .82), (LO["land"], out + 6), (LO["off"], out + 5),
         (F["land"] - 4, F["yaw"]), (F["land"] + 12, F["yaw"]), (F["off"] - 5, F["yaw"] + 10 * d), (F["off"] + 1, F["yaw"] + 84 * d), (F["off"] + 11, F["yaw"] + 150 * d),
         (HO["land"] + 1, HO["yaw"] + 2 * d), (HO["off"] + 4, HO["yaw"]), (CYCLE - 6, S0["yaw"] + wind + 1)]
    return track(k, 1.1, wind)


# ------------------------------------------------------------------ legs

def ground_under(p):
    b = np.degrees(np.arctan2(p[:, 0], p[:, 1] - CZ))
    return np.where(b >= EDGE_HOME, L1, np.where(b <= EDGE_LAND, L2, 0.0))


def legs(i, rows, nxt, big, far, load, homeward, body, wind, hips, R, pos, note, root):
    """The feet pinned to their stances, thrown between them; thigh and shin to them. Returns what was measured."""
    out = {}
    K = len(rows)
    for s, e in ((1, "l"), (-1, "r")):
        ank0, toe0 = HEAD[IX["foot_" + e]], HEAD[IX["toe_" + e]]
        splay = -s * 9.0                                     # toes a little out (a Unity yaw)
        turning = [k not in (0, 1, load, far, homeward) for k in range(K)]
        spot = [r["at"] + yaw_m(r["yaw"]) @ np.array([s * (.90 if turning[k] else .86 if k in (far, load, homeward) else .82), toe0[1] - AHEAD + (.06 if turning[k] else 0), toe0[2]]) for k, r in enumerate(rows)]
        inner = np.sign(rows[2]["yaw"] - rows[1]["yaw"]) == s          # the foot it turns round
        toe, yaw, heel = np.zeros((N, 3)), np.zeros(N), np.zeros(N)
        pinned = np.zeros(N, bool)

        def frames(a, b):
            """Samples of frames a .. b (past the cycle's end too) and their frames."""
            n = np.arange(int(math.ceil(a * SUB - 1e-9)), int(math.ceil(b * SUB - 1e-9)))
            return n % N, n / SUB
        hp = np.concatenate([hips, hips])
        bd = np.concatenate([body, body + wind])
        win = []
        for k, r in enumerate(rows):
            # one foot a frame before the other, by turns
            first = (k + (s > 0)) % 2
            a = r["land"] + (0.0 if first or big[k - 1] else .8)
            b = r["off"] - (0.0 if big[k] else (.8 if first else 0.0))
            win.append((a, b))
        for k, r in enumerate(rows):
            a, b = win[k]
            q = nxt[k]
            j = (k + 1) % K
            a2 = win[j][0] + (CYCLE if k == K - 1 else 0)
            n, t = frames(a, b)
            toe[n], yaw[n], pinned[n] = spot[k], r["yaw"] + splay, True
            n, t = frames(b, a2)
            u = (t - b) / (a2 - b)
            if not big[k]:
                p = spot[k] + (spot[j] - spot[k]) * quick(u)[:, None]
                p[:, 2] += .12 * np.sin(math.pi * u) ** 1.25
                toe[n], yaw[n] = p, r["yaw"] + splay + (q["yaw"] - r["yaw"]) * quick(u)
                heel[n] = 26 * np.sin(math.pi * u) ** 2 * (1 - u) + 12 * np.sin(math.pi * u)
            else:                                            # a leap: left behind, folded, brought through ahead
                def rel(frame, p):
                    return yaw_m(np.interp(frame, np.arange(2 * N) / SUB, bd)).T @ (p - np.array([np.interp(frame, np.arange(2 * N) / SUB, hp[:, c]) for c in range(3)]))
                r0, r1 = rel(b, spot[k]), rel(a2, spot[j])
                d0 = (rel(b, spot[k]) - rel(b - .5, spot[k])) / (.5 / FPS)
                d1 = (rel(a2 + .5, spot[j]) - rel(a2, spot[j])) / (.5 / FPS)
                w = a2 - b
                x = s * (.95 + .02 * i)                      # wide of the pouch as they pass it
                lag = .03 * s * (1 if k == load else -1)     # the two not quite together
                ks = [(b, r0, d0 * .85),
                      (b + w * (.16 + lag), (s * .70, 1.30, -1.72), None),
                      (b + w * (.42 + lag), (x * .95, .52, -1.05), None),
                      (b + w * (.68 + lag), (x, -.62, -1.02), None),
                      (b + w * (.88 + lag * .5), (s * .90, -1.36, -1.42), None),
                      (a2, r1, d1 * .9)]
                p = hermite(t, ks)
                toe[n] = hp[(t * SUB).round().astype(int)] + mv(yaw_m(bd[(t * SUB).round().astype(int)]), p)
                y0, y1 = r["yaw"] + splay, q["yaw"] + splay
                yaw[n] = y0 + (y1 - y0) * smooth(u)
                clear = root_z(rows, nxt, k, u) + .12 + .40 * np.maximum(np.sin(np.radians(np.interp(u, (0, .10, .30, .55, .80, .93, 1), (62, 80, 58, 26, -14, -10, 4)))), 0)
                over = blur1(np.maximum(clear - toe[n][:, 2], 0) * (toe[n][:, 2] > clear - 1.0), 6)
                toe[n, 2] += over * smooth(u / .06) * smooth((1 - u) / .06)
                heel[n] = np.interp(u, (0, .10, .30, .55, .80, .93, 1), (62, 80, 58, 26, -14, -10, 4))
        # the heel comes up before it leaves, and is still up as it lands on its toes
        for k, r in enumerate(rows):
            a, b = win[k]
            n, t = frames(a, b)
            if big[k]:
                heel[n] = np.maximum(heel[n], 62 * smooth((t - (b - 4.6)) / 4.6) ** 1.3)
            else:
                heel[n] = np.maximum(heel[n], 14 * smooth((t - (b - 1.6)) / 1.6))
            if big[k - 1]:
                heel[n] = 4 * (1 - smooth((t - a) / 2))
        # the tell: it stamps, one hind foot, then the other (the third with both heels)
        S1 = rows[1]
        beats = {0: ((-19, 1), (-13.5, -1)), 1: ((-20, -1), (-15.5, -1), (-11, 1)), 2: ((-18, -1), (-12, 1))}[i]
        lifted = np.zeros(N, bool)
        for t0, who in beats:
            if who == s:
                u = (T - (S1["off"] + t0)) / 5.0
                m = (u > 0) & (u < 1)
                up = np.where(u < .62, smooth(u / .62), 1 - smooth((u - .62) / .38) ** .6)
                toe[m] += up[m][:, None] * (yaw_m(S1["yaw"]) @ np.array([s * .15, 0, .16]))      # up and out: clear of the pouch beside it
                heel[m] += 9 * up[m]
                lifted |= m
        yaw = yaw_curve(yaw, wind)
        heel = blur(heel, .5)
        toe = np.where(pinned[:, None], toe, blur_wound(toe, .35))
        pinned &= ~lifted
        Rf = yaw_m(yaw) @ rx(heel)
        # what the leg cannot reach: the heel comes up further
        hipj = pos["hips"] + mv(R["hips"], HEAD[IX["thigh_" + e]] - HEAD[IX["hips"]])
        knee0, hip0 = HEAD[IX["shin_" + e]], HEAD[IX["thigh_" + e]]
        l1, l2 = np.linalg.norm(knee0 - hip0), np.linalg.norm(ank0 - knee0)
        ankle = toe + mv(Rf, ank0 - toe0)
        for _ in range(60):
            short = np.linalg.norm(ankle - hipj, axis=1) - .985 * (l1 + l2)
            if short.max() <= 0:
                break
            heel = heel + np.where(short > 0, 1.5, 0)
            Rf = yaw_m(yaw) @ rx(blur(heel, .4))
            ankle = toe + mv(Rf, ank0 - toe0)
        far_ = np.linalg.norm(ankle - hipj, axis=1)
        reach = np.minimum(far_, .995 * (l1 + l2))
        ankle = hipj + (ankle - hipj) * (reach / far_)[:, None]
        # the knee: ahead and out, round the pouch, more the more it is folded
        fold = 1 - smooth((reach - 1.0) / .95)
        out_ = np.radians(20 + 26 * fold)
        pole = mv(yaw_m(.6 * body + .4 * (yaw - splay)), np.stack([s * np.sin(out_), -np.cos(out_), np.full(N, .25)], -1))
        d = (ankle - hipj) / reach[:, None]
        n_ = np.cross(d, pole)
        n_ /= np.linalg.norm(n_, axis=1, keepdims=True)
        ca = np.clip((l1 * l1 + reach ** 2 - l2 * l2) / (2 * l1 * reach), -1, 1)
        up_ = np.cross(n_, d)                                 # across the leg, toward the pole
        knee = hipj + d * (l1 * ca)[:, None] + up_ * (l1 * np.sqrt(1 - ca * ca))[:, None]
        # rest frames
        dr = (ank0 - hip0) / np.linalg.norm(ank0 - hip0)
        kr = knee0 - hip0
        nr = np.cross(dr, kr - dr * (kr @ dr))
        nr /= np.linalg.norm(nr)

        def fr(a, n):
            a = a / np.linalg.norm(a, axis=-1, keepdims=True)
            return np.stack([a, n, np.cross(a, n)], -1)
        for bone, p, a, a0 in (("thigh_" + e, hipj, knee - hipj, knee0 - hip0), ("shin_" + e, knee, ankle - knee, ank0 - knee0)):
            R[bone] = fr(a, n_) @ fr(a0, nr).T
            pos[bone] = p
        R["foot_" + e], pos["foot_" + e] = Rf, ankle
        # the toes stay flat while it stands on them, trail in the air
        over = np.maximum(toe[:, 2] - np.where(root[:, 2] > 0, ground_under(toe), 0) - .1, 0)
        tw = blur(np.where(pinned, 1.0, 1 - .65 * smooth(over / .45)), .5)
        toe_real = ankle + mv(Rf, toe0 - ank0)
        R["toe_" + e], pos["toe_" + e] = Rf @ rx(-np.clip(heel, -30, 60) * tw), toe_real
        slip = np.linalg.norm(np.diff(toe_real[:, :2], axis=0), axis=1)
        ok = pinned[1:] & pinned[:-1]
        out[e] = dict(short=float((far_ - reach).max()), slip=float(slip[ok].max() / DT) if ok.any() else 0.0, pinned=pinned, toe=toe_real, heel=heel)
    note("  legs: out of reach by %.3f / %.3f m, a planted toe's fastest %.3f / %.3f m/s"
         % (out["l"]["short"], out["r"]["short"], out["l"]["slip"], out["r"]["slip"]))
    return out


def root_z(rows, nxt, k, u):
    """The ground a leap leaves (while it is over it) and comes to, else far below."""
    r, q = rows[k], nxt[k]
    p = r["at"] + (q["at"] - r["at"]) * u[:, None]
    b = np.degrees(np.arctan2(p[:, 0], p[:, 1] - CZ))
    return np.where(b >= EDGE_HOME - 1.5, L1, np.where(b <= EDGE_LAND + 1.5, L2, -9.0))


def blur1(x, n):
    k = np.hanning(2 * n + 3)
    return np.convolve(np.pad(x, n + 1, mode="edge"), k / k.sum(), "valid")


def yaw_curve(y, wind):
    ramp = T / CYCLE * wind
    return blur(y - ramp, .35) + ramp


def blur_wound(x, frames):
    return blur(x, frames)


# ------------------------------------------------------------------ the tail

def ground(p, info):
    """How high the ground is under p: the two tiers, the ha-ha between them (its floor far below)."""
    b = math.degrees(math.atan2(p[0], p[1] - CZ))
    return L1 if b >= EDGE_HOME else L2 if b <= EDGE_LAND else 0.0


def tail(i, R, pos, lift, info, note):
    """Six joints dragged by the hips: each wants to lie as it does at rest to the one before it (stiff at the root, soft at
    the tip), has its own weight and momentum, and rests on the ground. Worked through three cycles; the last is kept."""
    names = ["tail_%02d" % (k + 1) for k in range(6)]
    base = HEAD[IX["tail_01"]]
    rest = [TAILP[IX[n]] - HEAD[IX[n]] for n in names]
    ln = [float(np.linalg.norm(r)) for r in rest]
    thick = [.34, .27, .21, .16, .12, .09]
    bend = np.array([1.0, .5, .3, .5, .8, .9])               # how the lift is shared; the end curls up a little
    curl0 = np.array([4, 6, -2, -4, -2, 0.0])                # against the rest's droop: held off the ground
    stiff = np.array([.30, .20, .145, .11, .085, .07])
    keep = np.array([.955, .965, .970, .973, .976, .978])    # of the speed, a step
    Rh, ph = R["hips"], pos["hips"]
    a0 = ph + mv(Rh, base - HEAD[IX["hips"]])
    p = np.zeros((6, 3))
    out_p, out_R = np.zeros((N, 6, 3)), np.zeros((N, 6, 3, 3))
    # start as it lies at rest
    q = a0[0].copy()
    for k in range(6):
        q = q + Rh[0] @ rest[k]
        p[k] = q
    old = p.copy()
    g = np.array([0, 0, -9.0])
    bends = rx(lift[:, None] * bend[None] * .55 + curl0[None])
    prev = None
    for c in range(3):
        for t in range(N):
            v = (p - old) * keep[:, None]
            old = p.copy()
            p = p + v + g * DT * DT
            Rp, a = Rh[t], a0[t]
            for k in range(6):
                Rk = Rp @ bends[t, k]
                want = Rk @ rest[k]
                d = p[k] - a
                d = d + (want - d) * stiff[k]
                q = a + d * (ln[k] / math.sqrt(d @ d))
                h = ground(q, info) + thick[k]
                if q[2] < h and q[2] > h - .8:
                    q[2] += (h - q[2]) * .5
                    old[k][:2] += (q[:2] - old[k][:2]) * .12  # it drags
                p[k] = q
                d = q - a
                d /= math.sqrt(d @ d)
                w = want / ln[k]
                cr, dt = np.cross(w, d), float(w @ d)
                S = np.array([[0, -cr[2], cr[1]], [cr[2], 0, -cr[0]], [-cr[1], cr[0], 0]])
                Rp = (np.eye(3) + S + S @ S / (1 + max(dt, -.98))) @ Rk
                a = q
                if c == 2:
                    out_p[t, k], out_R[t, k] = q, Rp
        if c == 1:
            prev = p.copy()
    gap = float(np.linalg.norm(p - prev, axis=1).max())
    # evened out over a frame; lengths kept by turning the bones, not by moving them
    yaw0 = R["hips"]
    rel = rotvec(np.swapaxes(np.concatenate([yaw0[:, None], out_R[:, :-1]], 1), -1, -2) @ out_R)
    rel = blur(rel, .9)
    Rp, a = R["hips"], a0
    for k, n in enumerate(names):
        R[n], pos[n] = Rp @ from_rotvec(rel[:, k]), a
        a = a + mv(R[n], rest[k])
        Rp = R[n]
    note("  tail: joins its own beginning within %.4f m" % gap)


# ------------------------------------------------------------------ the skin, checks

def skin(M, which=slice(None)):
    """The skin's vertices for poses M (.., bones, 4, 4) in the device's frame, the model's origin at 0."""
    D = M[which] @ np.linalg.inv(REST)
    H = np.c_[RIG["P"], np.ones(len(RIG["P"]))]
    return np.einsum("vb,...bij,vj->...vi", RIG["W"], D[..., :3, :], H, optimize=True)


def main():
    folder = sys.argv[1] if len(sys.argv) > 1 else HERE
    keep = {}
    hops = []
    for i in range(3):
        print("kangaroo %d" % i)
        m = motion(i)
        every = SUB // 2                                      # 60 a second
        keep["M%d" % i] = m["M"][::every].astype(np.float32)
        keep["root%d" % i], keep["yaw%d" % i] = m["root"][::every], m["yaw"][::every]
        keep["body%d" % i], keep["look%d" % i], keep["twist%d" % i] = m["body"][::every], m["look"][::every], m["twist"][::every]
        keep["bob%d" % i], keep["gape%d" % i], keep["tip%d" % i] = m["bob"][::every], m["gape"][::every], m["tip"][::every]
        keep["heavy%d" % i] = m["heavy"][::every]
        keep["pin%d" % i] = np.stack([m["feet"][e]["pinned"][::every] for e in "lr"], 1)
        hops.append([dict(land=r["land"], off=r["off"], x=round(float(r["at"][0]), 4), z=round(float(r["at"][1]), 4), y=round(float(r["at"][2]), 4), yaw=round(r["yaw"], 3)) for r in m["rows"]])
        print("  out %.1f back %.1f; stances %s" % (m["info"]["out"], m["info"]["back"], [(r["land"], r["off"], round(r["yaw"])) for r in m["rows"]]))
    np.savez_compressed(os.path.join(folder, "roo_motion.npz"), **keep)
    json.dump(hops, open(os.path.join(folder, "roo_hops.json"), "w"), indent=1)


if __name__ == "__main__":
    main()

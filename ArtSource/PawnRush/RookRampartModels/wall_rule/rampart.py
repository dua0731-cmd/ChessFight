"""The test stretch: the outer wall west of the gate with its wing, round tower, gatehouse, siege mound and six ladders, dressed.
python3 rampart.py draft|final [level] view... ; level: calm, now (default), wild = how crooked."""

import math
import sys
import time

import numpy as np

from paths import out as outfile
from stage import FACE1, SILL, W1, F, Stage, h01, rot

WOOD = np.array([0.66, 1.02, 4.6])  # the stable's orange wood brought to honey brown
IRON = (0.06, 0.055, 0.05)
LEVELS = dict(
    calm=dict(jit=0.05, wander=0.012, lean=0.03, corner=0.008, stand=0.018, tall=0.02, split=0.02, wonk=0.3),
    now={},
    wild=dict(jit=0.21, wander=0.115, lean=0.27, corner=0.055, stand=0.075, tall=0.09, split=0.10, wonk=2.0),
)


def lump(x, z, k=1.0):
    """smooth -1..1 over the ground plan, metres"""
    return (np.sin(x * 1.7 * k + 1.3 * np.sin(z * 0.9 * k)) + np.sin(z * 2.3 * k + 1.1 * np.sin(x * 1.1 * k + 2))) / 2


def height(X, Z):
    """the glacis and the siege mound with its ramp (RookRampartBuilder)"""
    up = np.clip((Z - 2.5) / 5.0, 0, 1)
    up = up * up * (3 - 2 * up)
    sx = np.clip((X + 31.6) / 1.6, 0, 1) * np.clip((-0.6 - X) / 1.4, 0, 1)
    sx = sx * sx * (3 - 2 * sx)
    return 1.5 * up * sx * (Z < 16.6) + 0.05 * np.sin(X * 0.9 + 1.0) * np.sin(Z * 0.7) * (1 - 0.6 * up * sx)


def mud(X, Z):
    """where feet have worn the turf away: the way in, the way to the gate, a trodden strip before the ladders"""
    way = np.exp(-(((X + 19.5 + 2.2 * np.sin(Z * 0.21)) / 2.3) ** 2)) * np.clip((13.5 - Z) / 2, 0, 1)
    gate = np.exp(-(((X - 7.5 + 0.6 * np.sin(Z * 0.4)) / 3.6) ** 2)) * (Z < 6)
    on = (
        np.clip((X + 29.5) / 2.5, 0, 1)
        * np.clip((-2.0 - X) / 2.5, 0, 1)
        * np.clip((Z - 11.6 + 0.9 * np.sin(X * 0.62) + 0.5 * np.sin(X * 1.7)) / 1.5, 0, 1)
    )
    foot = np.exp(-(((Z - 16.4) / 0.7) ** 2)) * (X > -31) * (X < -1) * 0.45  # turf creeps back along the wall's foot
    w = np.maximum(np.maximum(way * 0.92, gate * 0.9), on * 0.95)
    return np.clip(w - foot + 0.10 * np.sin(X * 0.8) * np.sin(Z * 1.1 + 1) + 0.12 * lump(X, Z, 1.6), 0, 1.1)


def age(P, N):
    """what weather did, as a tint of the stones: damp and moss at the foot, streaks under the string course, sun-bleached tops"""
    x, y, z = P[:, 0], P[:, 1], P[:, 2]
    s = x + z * 0.8
    g = np.where((x > -31.5) & (x < -0.5) & (z > 10) & (z < 17), 1.5, 0.0) * 0.85
    n = lump(s, y * 1.4)
    foot = np.clip(1 - (y - g) / (1.25 + 0.45 * n), 0, 1) ** 1.4
    moss = foot * np.clip(0.35 + 0.9 * lump(s * 1.9 + 5, y * 2.6), 0, 1)
    run = np.clip(np.sin(s * 5.3 + 2.0 * np.sin(s * 1.7)) * np.sin(s * 2.1 + 1) - 0.25, 0, 1)
    drip = np.where(np.abs(P[:, 1] - 4.9) < 0.98, np.clip((y - 3.9) / 1.9, 0, 1) ** 1.5 * run, 0) * (y < 5.86)
    up = np.clip(N[:, 1], 0, 1)
    t = 1 - 0.20 * foot - 0.16 * drip + 0.05 * up
    return t[:, None] * (1 - moss[:, None] * np.array([0.22, 0.06, 0.30]))


def build(level="now", base=(0.92, 0.69, 0.475), seed=11, gags=True, pawn=True, props_=True, far=True):
    st = Stage(base, LEVELS[level], seed, age)
    B = st.base
    # the outer wall west of the gate, its wing, the round tower at the bend (RookRampartBuilder: Wall1, Towers)
    st.run((-36, FACE1), (0, FACE1), 0.0, W1 - 0.15, seed, foot=0.06)
    st.battlement((-36, FACE1), (0, FACE1), W1, 0.0, seed + 1, skip=((3,) if gags else ()))
    st.run((-66, 37.5), (-36, FACE1), 0.0, W1 - 0.15, seed + 2, lod=1, foot=0.06)
    st.battlement((-66, 37.5), (-36, FACE1), W1, 2.0, seed + 3)
    st.tower(-36.0, 21.75, 6.3, 0.0, 11.0, seed + 4)
    st.prop("pennant", (-36.0, 10.9, 21.75), (1.9, 2.1, 1.9), 8)
    # the gatehouse block beside it: long and short corner stones, a flat arch over the grate
    GH = 8.4
    st.run((0, FACE1), (0, 4.5), 0.0, GH - 0.95, seed + 5, foot=0.05)
    st.run((0, 4.5), (2.2, 4.5), 0.0, GH - 0.95, seed + 6)
    st.run((13.2, 4.5), (15, 4.5), 0.0, GH - 0.95, seed + 6)
    y, k = 0.0, 0
    while y < GH - 1.3:
        h = 0.62 + 0.14 * h01(seed, 71, k)
        a, b = (1.25, 0.72) if k % 2 else (0.72, 1.25)
        st.W.block(
            (a / 2 - 0.07, y + h / 2, 4.5 + b / 2 - 0.07),
            np.eye(3) * [1, 1, -1],
            (a, h - 0.02, b),
            (seed, 720 + k),
            B,
            wonk=0.02 * st.wk,
            r=0.06,
            faces="+x-x+z-z+y",
        )
        y += h
        k += 1
    for i in range(13):  # voussoirs
        t = math.radians((i - 6) * 3.2)
        R = np.array([[math.cos(t), -math.sin(t), 0], [math.sin(t), math.cos(t), 0], [0, 0, -1.0]])
        st.W.block(
            (7.7 + (i - 6) * 0.90, 6.12 + (0.10 if i == 6 else 0), 5.0 - (0.10 if i == 6 else 0)),
            R,
            (0.86, 1.42, 1.25),
            (seed, 740 + i),
            B * (1.06 if i == 6 else 1.0),
            r=0.05,
            wonk=0.016 * st.wk,
        )
    st.row(lambda s, o, y: (1.9 + s, y, 4.5 - o), np.array([[1, 0, 0], [0, 1, 0], [0, 0, -1.0]]), 11.6, 6.85, GH - 0.95 - 6.85, -0.8, 0.0, seed + 7)
    for a, b, k in (((0, FACE1), (0, 4.5), 8), ((0, 4.5), (15, 4.5), 19)):
        st.battlement(a, b, GH - 0.8, 1.4, seed + k, sill=0.8, mer=1.9, ml=1.9, pitch=3.05, depth=1.2)
    for i in range(3):
        st.prop("grate", (2.2 + 11 * (i + 0.5) / 3, 0, 5.4), (11 / 3 / 4.0, 1.18, 1.0), 0)
    P = np.array([(2.2, 0, 6.5), (13.2, 0, 6.5), (13.2, 5.6, 6.5), (2.2, 5.6, 6.5), (2.2, 0, 4.5), (2.2, 5.6, 4.5), (13.2, 0, 4.5), (13.2, 5.6, 4.5)])
    st.S.add(P * F, [(0, 1, 2), (0, 2, 3), (0, 4, 5), (0, 5, 3), (1, 6, 7), (1, 7, 2)], st.plain, color=(0.10, 0.085, 0.07))
    for q, h in (([(-36, FACE1), (15, FACE1), (15, 27), (-36, 27)], W1 - 0.02), ([(0, 4.5), (15, 4.5), (15, FACE1), (0, FACE1)], GH - 0.8)):
        st.S.add(np.array([(x, h, z) for x, z in q]) * F, [(0, 1, 2), (0, 2, 3)], st.plain, color=B * 0.8)
    if far:  # behind: the second wall, the great tower, the inner gatehouse with its roofs, the keep
        big = dict(lod=0)
        st.run((-66, 76.5), (-17.4, 69.0), 5.5, 14.0, seed + 30, **big)
        st.battlement((-66, 76.5), (-17.4, 69.0), 14.0, 2.0, seed + 31)
        st.run((-17.4, 87.9), (-17.4, 53.1), 5.5, 14.0, seed + 34, **big)
        st.run((-17.4, 53.1), (17.4, 53.1), 5.5, 14.0, seed + 32, **big)
        st.battlement((-17.4, 53.1), (17.4, 53.1), 14.0, 2.0, seed + 33)
        for s in (-1, 1):
            st.tower(s * 9.75, 105.0, 6.0, 14.0, 31.0, seed + 20 + s, crown=0.8, lod=0)
            st.prop("roof", (s * 9.75, 30.7, 105.0), (1.74, 1.25, 1.74), 20 * s, tint=(1.15, 1.10, 1.02))
        st.run((-21, 147), (21, 147), 14.0, 44.0, seed + 25, **big)
        st.battlement((-21, 147), (21, 147), 44.0, 2.0, seed + 26)
    st.ground(-75, 32, -34, 16.7, height, mud, px=0.03, step=0.3)
    st.S.add(
        np.array([(-400, -0.12, -300), (400, -0.12, -300), (400, -0.12, 400), (-400, -0.12, 400)]) * F,
        [(0, 1, 2), (0, 2, 3)],
        st.S.mat(rough=0.95, spec=0.1, plainb=0.8),
        color=(0.14, 0.235, 0.044),
    )
    rng = np.random.default_rng(3)
    # turf: a fringe along the wall's foot, tufts in clumps where the grass is whole, a few on the mound's rim
    pts = []
    for x in np.arange(-66, 0, 0.075):
        if -31 < x < -1.0 and lump(np.array(x), np.array(4.0), 0.9) + rng.normal(0, 0.35) < 0.15:
            continue
        z = FACE1 - 0.12 - abs(rng.normal(0, 0.16)) if x > -36 else 37.5 + (x + 66) * (FACE1 - 37.5) / 30 - 0.2 - abs(rng.normal(0, 0.3))
        pts.append((x + rng.normal(0, 0.1), float(height(np.array(x), np.array(min(z, 16.5)))), z))
    cc = rng.uniform((-60, -14), (22, 15), (1500, 2))
    q = np.concatenate([c + rng.normal(0, 0.30, (int(rng.integers(3, 15)), 2)) for c in cc])
    m = mud(q[:, 0], q[:, 1]) + rng.normal(0, 0.10, len(q))
    q = q[(m < 0.40) & ~((q[:, 0] > -0.6) & (q[:, 0] < 15.4) & (q[:, 1] > 4.2)) & (q[:, 1] < FACE1 - 0.1)]
    a = rng.uniform(0, 6.28, 420)
    a = a[(np.cos(a) < 0.3)]
    pts += [(x, float(height(np.array(x), np.array(z))), z) for x, z in q] + [(-36 + math.sin(t) * 6.68, 0.0, 21.75 + math.cos(t) * 6.68) for t in a]
    st.tufts(pts, size=(0.30, 0.22), seed=5)
    for i in range(90):  # what fell off: pebbles and chips, most of them at the wall's foot
        x = -31 + 30 * h01(77, i)
        z = (16.25 - 1.1 * h01(78, i) ** 2) if i % 3 else 3.0 + 12 * h01(79, i)
        w = 0.13 + (0.36 if i % 3 else 0.15) * h01(80, i) ** 3
        th = h01(81, i) * 3.14
        st.W.block(
            (x, float(height(np.array(x), np.array(z))) + w * 0.10, z),
            np.array([[math.cos(th), 0, math.sin(th)], [0, 1, 0], [math.sin(th), 0, -math.cos(th)]]),
            (w * 1.35, w * 0.7, w),
            (seed, 1700 + i),
            B * 0.80,
            r=w * 0.24,
            wonk=w * 0.10,
            fat=0.006,
            step=0.3,
            faces="+x-x+y+z-z",
        )
    ladders(st, gags)
    if gags:
        watch(st, seed)
    if props_:
        st.prop("barrel", (-1.3, 1.4, 14.6), 1.1, 20, tint=WOOD)
        st.prop("barrel", (-1.35, 0.9, 5.7), 1.05, 70, tint=WOOD * 0.85)
        st.prop("crate", (-1.5, 1.4, 15.7), 1.1, 12, tint=WOOD * 1.05)
        st.prop("lantern", (-0.10, 3.6, 10.6), 1.35, 90)
        hang(st, (-16.0, 2.55, 16.22), 0.82, 1)
        a = math.radians(203)
        hang(st, (-36 + math.sin(a) * 6.62, 4.0, 21.75 + math.cos(a) * 6.62), 1.0, -23)
        for x, z, s, w in ((-43.5, 13.5, 0.8, 30), (-47.5, 17.0, 1.0, 130), (-40.6, 14.2, 0.55, 70)):
            st.prop("bush", (x, -0.15, z), s, w, tint=(1.9, 1.6, 1.4))
        for n, x, z, s, w in (("treeA", -55, 8, 1.05, 40), ("treeC", -62, 17, 1.2, 200), ("treeA", -70, 27, 1.2, 100), ("treeC", -74, 6, 1.1, 10)):
            st.prop(n, (x, 0, z), s, w, tint=(1.9, 1.6, 1.4))
    if pawn:
        st.piece("pawn", pawn if isinstance(pawn, tuple) else (-20.6, 0.46, 4.3), 1.02, 176, arms=((25, 10), (-25, 10)))
    return st.finish()


def hang(st, at, scale, yaw):
    """the crown banner; a round pole over the ragged line where the model's cloth cuts through its own pole"""
    st.prop("banner", at, scale, yaw)
    R = rot("y", yaw)
    a, b = (np.array(at) + (R @ np.array([x, 3.90, 0.0]) * scale) * F for x in (-1.12, 1.12))
    st.rod(a, b, 0.135 * scale, (0.80, 0.42, 0.075), n=16, mat=st.tmat(None, rough=0.4, spec=0.5, metal=0.7))


LADDERS = (-26.0, -22.0, -18.0, -14.0, -10.0, -6.0)
FOOT = 14.94


def lean_of(i, gags=True):
    off = i == 1 and gags
    tip = 99 if off else 75 + (h01(9, i) - 0.5) * 1.2
    return rot("x", -(90 - tip)) @ rot("z", (h01(7, i) - 0.5) * 2.4 + (6 if off else 0))


def ladders(st, gags):
    """1. the siege ladders: two short ones tied into one"""
    for i, lx in enumerate(LADDERS):
        yaw, R = (h01(8, i) - 0.5) * 5, lean_of(i, gags)
        up = R @ np.array([0, 1.0, 0])
        at = np.array([lx, 1.48, FOOT])
        wood = WOOD * (0.88 + 0.24 * h01(6, i))
        st.prop("ladder", at, (0.85, 1.0, 1.7), yaw, R, tint=wood)
        o2 = R @ np.array([0.05 * (1 if i % 2 else -1), 6.35 - 4.2, 0.13])
        st.prop("ladder", at + o2 * F, (0.72, 1.0, 1.6), yaw - 1.5, R @ rot("z", 1.6 * (1 if i % 2 else -1)), tint=wood * 0.85)
        for t in (2.45, 3.9):
            for sx in (-0.27, 0.27):
                c = at + (R @ np.array([sx, t, 0.07])) * F
                for k in range(4):
                    a = c + up * F * (0.055 * (k - 1.5))
                    st.rod(a + np.array([-0.062, 0, 0]), a + np.array([0.062, 0.02 * (k % 2), 0]), 0.082, (0.30, 0.19, 0.09), n=8)
        if i == 1 and gags:  # someone is still on it
            st.piece("pawn", at + (R @ np.array([0.02, 3.55, 0.42])) * F, 1.02, 180, R, arms=((-15, 55), (-15, 55)))


def watch(st, seed):
    """the rook guards stand where the grey ones stand (LadderDefender): one has pushed, two still pass for teeth. One tooth is missing: crates
    stand in for it, the tooth itself lies at the wall's foot"""
    B, RK = st.base, 2.85
    for x, s, yw in ((-24.62, 1.32, 5), (-23.36, 1.24, -8)):
        st.prop("crate", (x, W1 + SILL, 17.28), s, yw, tint=WOOD * 1.05)
    G = rot("z", 9) @ rot("y", 9) @ np.array([[1, 0, 0], [0, 1, 0], [0, 0, -1.0]])
    for i, (dx, dy, w, h) in enumerate(((0.0, 0.33, 1.5, 0.56), (1.5, 0.27, 1.0, 0.5), (0.5, 0.80, 1.7, 0.27))):
        st.W.block(
            (-24.4 + dx, 1.47 + dy, 15.85 - 0.2 * (i == 1)),
            rot("z", 5 * i - 4) @ rot("y", 25 * (i == 1)) @ G,
            (w, h, 0.95),
            (seed, 950 + i),
            B,
            r=0.06,
            wonk=0.03,
            faces="+x-x+y-y+z-z",
        )
    # the pole is in the hand nearer the ladder, the other rests on the parapet
    lean, feet = rot("x", 13), np.array([-21.95, W1 + 0.02, 18.95])
    st.piece("rook", feet, RK, 3, lean, arms=((84, 8), (74, -2)))
    top = np.array([LADDERS[1], 1.48, FOOT]) + (lean_of(1) @ np.array([0.0, 5.9, 0.0])) * F
    hand = feet + (lean @ rot("y", 3) @ (np.array([-0.148 - 0.225 * math.cos(math.radians(84)), 0.449 + 0.05, 0.235]) * RK)) * F
    d = top - hand
    d /= np.linalg.norm(d)
    b = top - d * 0.33
    st.rod(hand - d * 1.5, b, 0.07, (0.33, 0.19, 0.08))
    for s in (-1, 1):
        st.rod(b, b + d * 0.33 + np.array([0.19 * s, 0.02, 0]), 0.045, IRON)
    st.piece("rook", (-9.35, W1 + 0.02, 18.95), RK, -20, rot("x", 3))
    st.piece("rook", (-0.35, W1 - 0.05, 18.95), RK, -30)


VIEWS = dict(
    hero=((-19.0, 1.9, -3.6), (-20.4, 5.55, 16.5), 50),
    gag=((-21.0, 7.15, 7.6), (-22.05, 7.0, 18.0), 44),
    wide=((14, 9.0, -26.0), (-19, 4.5, 16.5), 45),
    foot=((-3.6, 2.7, 9.2), (-20, 5.2, 16.4), 52),
    near=((-11.4, 2.75, 11.9), (-13.6, 3.7, 16.5), 50),
)
if __name__ == "__main__":
    t = time.time()
    q, arg = sys.argv[1], sys.argv[2:]
    level = arg.pop(0) if arg[0] in LEVELS else "now"
    st = build(level)
    print("stones", st.W.count, "stone tris", st.stone_tris, "all", st.S.tris(), "built", round(time.time() - t, 1))
    size, spp = ((960, 540), 10) if q == "draft" else ((1920, 1080), 12)
    for v in arg:
        st.shoot(outfile(v if level == "now" else v + "_" + level), *VIEWS[v], size, spp)
    print(round(time.time() - t, 1))

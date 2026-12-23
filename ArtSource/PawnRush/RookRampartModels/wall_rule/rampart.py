import math
import sys
import time

import numpy as np

from paths import out as outfile
from stage import FACE1, SILL, W1, F, Stage, h01, rot

WOOD = np.array([0.66, 1.02, 4.6])  # the stable's orange wood brought to honey brown


def build(rule=None, base=(0.93, 0.69, 0.475), seed=11, gags=True, pawn=True, props_=True):
    st = Stage(base, rule, seed)
    B = st.base
    # the outer wall west of the gate, its wing, the round tower at the bend (RookRampartBuilder: Wall1, Towers)
    st.run((-36, FACE1), (0, FACE1), 0.0, W1, seed)
    st.battlement((-36, FACE1), (0, FACE1), W1, 0.0, seed + 1, skip=((3,) if gags else ()))
    st.run((-66, 37.5), (-36, FACE1), 0.0, W1, seed + 2)
    st.battlement((-66, 37.5), (-36, FACE1), W1, 2.0, seed + 3)
    st.tower(-36.0, 21.75, 6.3, 0.0, 11.0, seed + 4)
    # the gatehouse block beside it
    GH = 8.4
    st.run((0, FACE1), (0, 4.5), 0.0, GH - 0.8, seed + 5)
    st.run((0, 4.5), (2.2, 4.5), 0.0, GH - 0.8, seed + 6)
    st.run((13.2, 4.5), (15, 4.5), 0.0, GH - 0.8, seed + 6)
    st.run((2.2, 4.5), (13.2, 4.5), 6.4, GH - 0.8, seed + 7, beds=[6.4, 7.6], mortar=True)
    st.W.block((7.7, 5.7, 5.0), np.array([[1, 0, 0], [0, 1, 0], [0, 0, -1.0]]), (12.4, 1.35, 1.3), (seed, 900), B, r=0.22, wonk=0.06, step=0.8)
    for a, b, k in (((0, FACE1), (0, 4.5), 8), ((0, 4.5), (15, 4.5), 9)):
        st.battlement(a, b, GH - 0.8, 1.4, seed + k, sill=0.8, mer=1.9, ml=1.9, pitch=3.05, depth=1.2)
    for i in range(10):
        st.rod((2.5 + 1.1 * i, 0, 5.2), (2.5 + 1.1 * i, 5.2, 5.2), 0.10, (0.06, 0.055, 0.05))
    for y in (1.2, 2.6, 4.0):
        st.rod((2.2, y, 5.25), (13.2, y, 5.25), 0.09, (0.06, 0.055, 0.05))
    P = np.array([(2.2, 0, 6.5), (13.2, 0, 6.5), (13.2, 5.6, 6.5), (2.2, 5.6, 6.5), (2.2, 0, 4.5), (2.2, 5.6, 4.5), (13.2, 0, 4.5), (13.2, 5.6, 4.5)])
    st.S.add(P * F, [(0, 1, 2), (0, 2, 3), (0, 4, 5), (0, 5, 3), (1, 6, 7), (1, 7, 2)], st.plain, color=(0.10, 0.085, 0.07))
    st.S.add(
        np.array([(-36, W1 - 0.02, FACE1), (15, W1 - 0.02, FACE1), (15, W1 - 0.02, 27), (-36, W1 - 0.02, 27)]) * F,
        [(0, 1, 2), (0, 2, 3)],
        st.plain,
        color=B * 0.8,
    )
    st.S.add(
        np.array([(0, GH - 0.8, 4.5), (15, GH - 0.8, 4.5), (15, GH - 0.8, FACE1), (0, GH - 0.8, FACE1)]) * F,
        [(0, 1, 2), (0, 2, 3)],
        st.plain,
        color=B * 0.8,
    )
    # behind: the inner gatehouse's towers and the keep, same stones
    for s in (-1, 1):
        st.tower(s * 9.75, 105.0, 6.0, 14.0, 33.5, seed + 20 + s, crown=0.8, taper=0.6)
    for s in (-1, 1):
        n = 28
        a = np.arange(n) * 2 * math.pi / n
        P = np.vstack([[s * 9.75, 41.5, 105], np.stack([s * 9.75 + np.sin(a) * 6.5, np.full(n, 34.7), 105 + np.cos(a) * 6.5], 1)])
        st.S.add(P * F, [(0, 1 + j, 1 + (j + 1) % n) for j in range(n)], st.plain, color=(0.075, 0.11, 0.20))
    st.run((-21, 147), (21, 147), 14.0, 44.0, seed + 25)
    st.battlement((-21, 147), (21, 147), 44.0, 2.0, seed + 26)
    # between them: the second wall and the great tower, whose tops show over the first
    st.run((-66, 76.5), (-17.4, 69.0), 5.5, 14.0, seed + 30)
    st.battlement((-66, 76.5), (-17.4, 69.0), 14.0, 2.0, seed + 31)
    st.run((-17.4, 87.9), (-17.4, 53.1), 5.5, 14.0, seed + 34)
    st.run((-17.4, 53.1), (17.4, 53.1), 5.5, 14.0, seed + 32)
    st.battlement((-17.4, 53.1), (17.4, 53.1), 14.0, 2.0, seed + 33)

    # the ground: glacis, the siege mound with its ramp
    def height(X, Z):
        up = np.clip((Z - 2.5) / 5.0, 0, 1)
        up = up * up * (3 - 2 * up)
        sx = np.clip((X + 31.6) / 1.6, 0, 1) * np.clip((-0.6 - X) / 1.4, 0, 1)
        sx = sx * sx * (3 - 2 * sx)
        return 1.5 * up * sx * (Z < 16.6) + 0.05 * np.sin(X * 0.9 + 1.0) * np.sin(Z * 0.7) * (1 - 0.6 * up * sx)

    def mud(X, Z):
        path = np.exp(-(((X + 8 + 4 * np.sin(Z * 0.12)) / 4.0) ** 2)) * (Z < 6) + np.exp(-(((X - 7.5) / 4.5) ** 2)) * (Z < 6)
        on = np.clip((X + 31) / 1.2, 0, 1) * np.clip((-1.2 - X) / 1.2, 0, 1) * np.clip((Z - 3.6) / 2.4, 0, 1)
        return np.clip(path * 0.75 + on * 0.95 + 0.12 * np.sin(X * 0.8) * np.sin(Z * 1.1 + 1), 0, 1.1)

    st.ground(-75, 32, -34, 16.7, height, mud, px=0.036, step=0.3)
    st.S.add(
        np.array([(-400, -0.12, -300), (400, -0.12, -300), (400, -0.12, 400), (-400, -0.12, 400)]) * F,
        [(0, 1, 2), (0, 2, 3)],
        st.S.mat(rough=0.95, spec=0.1, plainb=0.8),
        color=(0.075, 0.20, 0.03),
    )
    rng = np.random.default_rng(3)
    pts = []
    for x in np.arange(-66, 0, 0.11):
        if -31 < x < -1.5 and rng.random() < 0.82:
            continue
        z = FACE1 - 0.12 - abs(rng.normal(0, 0.22)) if x > -36 else 37.5 + (x + 66) * (FACE1 - 37.5) / 30 - 0.2 - abs(rng.normal(0, 0.3))
        pts.append((x + rng.normal(0, 0.1), float(height(np.array(x), np.array(min(z, 16.5)))), z))
    cc = rng.uniform((-60, -14), (22, 15), (620, 2))
    q = np.concatenate([c + rng.normal(0, 0.32, (int(rng.integers(5, 17)), 2)) for c in cc])
    m = mud(q[:, 0], q[:, 1]) + rng.normal(0, 0.12, len(q))
    q = q[(m < 0.33) & ~((q[:, 0] > -0.6) & (q[:, 0] < 15.4) & (q[:, 1] > 4.2))]
    a = rng.uniform(0, 6.28, 260)
    a = a[(np.cos(a) < 0.3)]
    pts += [(x, float(height(np.array(x), np.array(z))), z) for x, z in q] + [(-36 + math.sin(t) * 6.6, 0.0, 21.75 + math.cos(t) * 6.6) for t in a]
    for i in range(46):
        x = -30 + 28 * h01(77, i)
        z = (16.1 - 0.8 * h01(78, i) ** 2) if i % 3 else 3.5 + 11 * h01(79, i)
        w = 0.22 + 0.42 * h01(80, i) ** 2
        th = h01(81, i) * 3.14
        st.W.block(
            (x, float(height(np.array(x), np.array(z))) + w * 0.05, z),
            np.array([[math.cos(th), 0, math.sin(th)], [0, 1, 0], [math.sin(th), 0, -math.cos(th)]]),
            (w * 1.3, w * 0.55, w),
            (seed, 700 + i),
            B * 0.92,
            r=w * 0.2,
            wonk=w * 0.10,
            fat=0.01,
            step=0.4,
            faces="+x-x+y-y+z-z",
        )
    st.tufts(pts, size=(0.34, 0.27), seed=5)
    # 1. the siege ladders: two short ones tied into one
    foot = 14.94
    SX = (0.85, 1.0, 1.5)
    RK = 2.85
    for i, lx in enumerate((-26.0, -22.0, -18.0, -14.0, -10.0, -6.0)):
        off_ = i == 1 and gags
        lean = 99 if off_ else 75 + (h01(9, i) - 0.5) * 1.2
        yaw = (h01(8, i) - 0.5) * 5
        R = rot("x", -(90 - lean)) @ rot("z", (h01(7, i) - 0.5) * 2.4 + (6 if off_ else 0))
        up = R @ np.array([0, 1.0, 0])
        at = np.array([lx, 1.48, foot])
        wood = WOOD * (0.88 + 0.24 * h01(6, i))
        st.prop("ladder", at, SX, yaw, R, tint=wood)
        off = 6.35 - 4.2
        o2 = R @ np.array([0.05 * (1 if i % 2 else -1), off, 0.13])
        st.prop("ladder", at + o2 * F, (0.72, 1.0, 1.4), yaw - 1.5, R @ rot("z", 1.6 * (1 if i % 2 else -1)), tint=wood * 0.85)
        for t in (2.45, 3.9):
            for sx in (-0.27, 0.27):
                c = at + (R @ np.array([sx, t, 0.07])) * F
                for k in range(4):
                    u = up * F * (0.055 * (k - 1.5))
                    a_ = c + u
                    st.rod(a_ + np.array([-0.062, 0, 0]), a_ + np.array([0.062, 0.02 * (k % 2), 0]), 0.082, (0.24, 0.15, 0.07), n=8)
        if off_:  # someone is still on it
            q = at + (R @ np.array([0.02, 3.55, 0.42])) * F
            st.piece("pawn", q, 1.02, 180, R, arms=((-15, 55), (-15, 55)))
            top = at + (R @ np.array([0.0, 5.9, 0.0])) * F
    if gags:
        # one tooth is missing: crates stand in for it (merlon 3 at x -24, 2.4 x 1.3); the tooth lies below, against the wall, out of the way
        for x, s, yw in ((-24.62, 1.32, 5), (-23.36, 1.24, -8)):
            st.prop("crate", (x, W1 + SILL, 17.28), s, yw, tint=WOOD * 1.05)
        st.W.block(
            (-24.1, 1.5 + 0.36, 15.95),
            rot("z", 11) @ rot("y", 9) @ np.array([[1, 0, 0], [0, 1, 0], [0, 0, -1.0]]),
            (2.2, 1.15, 1.0),
            (seed, 950),
            B,
            r=0.26,
            wonk=0.10,
            fat=0.05,
            faces="+x-x+y-y+z-z",
        )
        # the rook guards stand where the grey ones stand: one has pushed, two still pass for teeth
        # the pole is in the hand nearer the ladder, the other rests on the parapet
        lean = rot("x", 13)
        feet = np.array([-21.95, W1 + 0.02, 18.95])
        st.piece("rook", feet, RK, 3, lean, arms=((84, 8), (74, -2)))
        hand = feet + (lean @ rot("y", 3) @ (np.array([-0.148 - 0.225 * math.cos(math.radians(84)), 0.449 + 0.05, 0.235]) * RK)) * F
        d = top - hand
        d /= np.linalg.norm(d)
        a = hand - d * 1.5
        b = top - d * 0.33
        st.rod(a, b, 0.07, (0.33, 0.19, 0.08))
        for s in (-1, 1):
            st.rod(b, b + d * 0.33 + np.array([0.19 * s, 0.02, 0]), 0.045, (0.08, 0.075, 0.07))
        st.piece("rook", (-9.35, W1 + 0.02, 18.95), RK, -20, rot("x", 3))
        st.piece("rook", (-0.35, W1 - 0.05, 18.95), RK, -30)
    if props_:
        st.prop("barrel", (-1.3, 0, 13.2), 1.15, 20, tint=WOOD)
        st.prop("barrel", (-1.5, 0, 11.6), 1.05, 70, tint=WOOD * 0.85)
        st.prop("crate", (-1.4, 0, 14.9), 1.2, 12, tint=WOOD * 1.05)
        st.prop("bush", (-43.5, -0.2, 13.5), 0.8, 30, tint=(1.5, 1.5, 1.3))
        st.prop("bush", (-47.5, -0.2, 17.0), 1.0, 130, tint=(1.5, 1.5, 1.3))
        st.prop("treeA", (-55.0, 0, 8.0), 1.05, 40, tint=(1.5, 1.5, 1.3))
        st.prop("treeC", (-62, 0, 17.0), 1.2, 200, tint=(1.5, 1.5, 1.3))
    if pawn:
        st.piece("pawn", pawn if isinstance(pawn, tuple) else (-20.6, 0.46, 4.3), 1.02, 176, arms=((25, 10), (-25, 10)))
    return st.finish()


VIEWS = dict(
    hero=((-19.0, 1.9, -3.6), (-20.4, 5.55, 16.5), 50),
    gag=((-21.0, 7.15, 7.6), (-22.05, 7.0, 18.0), 44),
    wide=((14, 9.0, -26.0), (-19, 4.5, 16.5), 45),
    foot=((-3.6, 2.7, 9.2), (-20, 5.2, 16.4), 52),
)
if __name__ == "__main__":
    t = time.time()
    q = sys.argv[1]
    st = build()
    print("stone tris", st.stone_tris, "stones", st.W.count, "all", st.S.tris(), "built", round(time.time() - t, 1))
    size, spp = ((960, 540), 10) if q == "draft" else ((1920, 1080), 24)
    for v in sys.argv[2:]:
        st.shoot(outfile(v), *VIEWS[v], size, spp)
    print(round(time.time() - t, 1))

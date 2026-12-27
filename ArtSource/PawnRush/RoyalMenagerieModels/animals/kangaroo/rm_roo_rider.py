"""rm_roo_rider.py - the rider's course from the leap to the floor it is tipped out on, tried against the kangaroo's own skin
before it is written into the game (RoyalMenagerieMovers.cs PouchKangaroo; R1121, 2026-12-25).

    python rm_roo_rider.py [folder of roo_motion.npz]

The rider sits in the pouch (feet on its floor, upright to it) until PourAt after the landing, then rolls out ahead over the
lip: its middle along a curve to RollTo ahead, its body once round, onto its feet RollT later. A pawn here is five balls
(feet, hips, chest, head and the two hands) of its real size; what is measured is how far any of them is inside the skin.
"""
import math
import os
import sys

import numpy as np

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rm_pouch_shape as PS          # noqa: E402
import rm_roo_check as C             # noqa: E402

HIPS, MIDDLE = .27, .20              # the hips over the feet, the body's middle over the hips
RIDE_UP, RIDE_AHEAD = .06, .05       # while carried: held off the floor (its legs hang out straight), and ahead
POUR, ROLL = 8.0, 16.0               # frames of 1/30 s: after the landing; the roll
TO = 2.4                               # where its feet come down: ahead of the kangaroo's place at the far tier
BALLS = ((0, -.12, .13), (0, .02, .16), (0, .27, .16), (0, .57, .19), (.30, .33, .06), (-.30, .33, .06))   # across, up, radius
FAR = (133, 136, 134)


def herm(s, a, b, va, vb):
    return a * (1 + 2 * s) * (1 - s) ** 2 + va * s * (1 - s) ** 2 + b * s * s * (3 - 2 * s) + vb * s * s * (s - 1)


def course(i, Z):
    """Per sample from the leap's load to the roll's end: hips (device frame's axes, but over the ground at the far tier once
    landed), lean, and the sample."""
    M = Z["M%d" % i].astype(float)
    inv = np.linalg.inv(C.RIG["B"])
    fl = M[:, C.IX["pouch_floor"]] @ inv[C.IX["pouch_floor"]]
    pour = int((FAR[i] + POUR) * 2)
    end = int((FAR[i] + POUR + ROLL) * 2)
    out = []

    def seat(n):
        up = fl[n][:3, 2]
        a = math.atan2(-up[1], up[2])
        feet = fl[n][:3, :3] @ (np.array(PS.SEAT) + (0, -RIDE_AHEAD, 0)) + fl[n][:3, 3]
        return feet + up * (HIPS + RIDE_UP), math.degrees(a)
    h0, a0 = seat(pour)
    h1, a1 = seat(pour - 1)
    for n in range(138, end + 1):
        if n <= pour:
            h, a = seat(n)
        else:
            s = (n - pour) / (end - pour)
            T = ROLL / 30
            ax = lambda d: np.array([0, -math.sin(math.radians(d)), math.cos(math.radians(d))])
            c0 = h0 + ax(a0) * MIDDLE
            v0 = np.array([0, -6.2, .9])
            c1 = np.array([0, -(TO - .35), HIPS + MIDDLE + .02])
            c = herm(s, c0, c1, v0 * T, np.array([0, -2.6, -1.4]) * T)
            a = herm(s, a0, 360.0, (a0 - a1) * 60 * T * .8, 160 * T)
            h = c - ax(a) * MIDDLE
        out.append((n, h, a))
    return out, pour, end


def main():
    Z = np.load(os.path.join(sys.argv[1] if len(sys.argv) > 1 else HERE, "roo_motion.npz"))
    for i in range(3):
        rows, pour, end = course(i, Z)
        M = Z["M%d" % i].astype(float)
        worst = {}
        low = (9, 0)
        for k in range(0, len(rows), 2):
            n, h, a = rows[k]
            V, _ = C.skins(M[n][None])
            V = V[0] - 0
            ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a))
            for b, (x, u, r) in enumerate(BALLS):
                p = h + np.array([x, -sa * u, ca * u])
                if n > int(FAR[i] * 2):
                    low = min(low, (p[2] - r, n / 2))
                d = r - np.linalg.norm(V - p, axis=1)
                for part, m in (("sack", C.SACK), ("body", ~C.SACK)):
                    j = np.where(m, d, -9).argmax()
                    key = (part, "riding" if n <= pour else "rolling")
                    if d[j] > worst.get(key, (0,))[0]:
                        worst[key] = (round(float(d[j]), 3), n / 2, "feet hips chest head hand hand".split()[b], C.NAMES[C.RIG["W"][j].argmax()])
        print("kangaroo %d: tips at %.1f, on its feet at %.1f; into the skin (m, frame, what, where): %s; its lowest %.3f m over the ground at %.1f"
              % (i, pour / 2, end / 2, worst, low[0], low[1]))
        if i == 0:
            for n, h, a in rows[::4]:
                print("   f%.0f hips ahead %.2f up %.2f lean %.0f" % (n / 2, -h[1], h[2], a), end=";")
            print()


if __name__ == "__main__":
    main()

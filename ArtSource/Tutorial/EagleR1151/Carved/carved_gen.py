"""Where the third royal eagle's joints are (R1151, dy 12-24: main's Tripo eagle as it is, with the night's rig on it), and what the pose
(../pose.py) asks for. Blender's axes: forward -Y, up +Z, the bird's left +X, metres; the left side, the right ones mirrored."""

import numpy as np
import work
from shapes import V, unit, turn

SHOULDER, ELBOW, WRIST, HANDEND = V(0.60, -0.50, 0.055), V(1.02, -0.64, 0.045), V(1.42, -0.80, 0.010), V(1.80, -0.80, -0.050)
# (the knee at the front of the shank's tube right under the feathers' hem: bent back the tube goes up into the trouser)
HIP, KNEE, ANKLE = V(0.340, 0.215, -0.110), V(0.322, 0.185, -0.300), V(0.335, 0.205, -0.643)
FOOT = V(0.335, 0.205, -0.80)
EYES = {"L": V(0.1652, -0.8800, 0.6258), "R": V(-0.1290, -0.9043, 0.6095)}  # the eyeballs' middles (the head looks 3 degrees to its left)
GAZE = unit(V(0.36, -0.93, 0.0))
TOES = (
    (0, 1.0),
    (-150, 0.82),
    (57, 0.9),
)  # which way each points (degrees from ahead, + outward): the two in front, the one behind, the one to the side
LID_REST = {"LidUp": 54.0, "LidLo": -62.0}
NECK = (0.36, 0.34, 0.22, 0.43)  # how much of a turn and of a bend the neck's two bones take (EagleBody.Apply)
TAIL_SHUT, TAIL_SIDE, TAIL_MOST = (
    -30.0,
    7.0,
    8.0,
)  # (this tail was carved as a full fan: shut it lies this far in, each side; every step of tailSpread draws it out)
LID_MORE, LID_GAIN, UNDER_GAIN = 0.0, 1.45, 1.6  # (the lids of these big eyes have further to go)
BONES = {  # name: (head, tail, parent)
    "Body": (V(0, -0.059, -0.013), V(0, 0.569, 0.048), None),
    "Chest": (V(0, -0.30, -0.10), V(0, -0.62, -0.14), "Body"),
    "Neck1": (V(0, -0.646, -0.157), V(0, -0.646, 0.119), "Body"),
    "Neck2": (V(0, -0.646, 0.119), V(0, -0.646, 0.394), "Neck1"),
    "Head": (V(0, -0.646, 0.394), V(0, -0.92, 0.42), "Neck2"),
    "Tail": (V(0, 0.558, 0.243), V(0, 1.188, 0.223), "Body"),
    "Medal": (V(0, -0.90, -0.16), V(0, -0.92, -0.34), "Chest"),
    "Jaw": (V(0.031, -0.997, 0.472), V(0.06, -1.26, 0.33), "Head"),
    "CrestMid": (V(0.01, -0.62, 0.84), V(0.0, -0.30, 0.88), "Head"),
}
# The wing's feathers from the hand's front in: line, the arm's bone it hangs on, its joint there, how it lies (0 straight out, 90 straight back), its quill's
# end as carved, its length from there
LINES = (
    ("P5", "Hand_L", (1.38, -0.765), -16.5, (1.36, -0.755), 0.75),
    ("P4", "Hand_L", (1.40, -0.74), -10.2, (1.33, -0.62), 0.96),
    ("P3", "Forearm_L", (1.33, -0.72), 3.5, (1.28, -0.54), 0.89),
    ("P2", "Forearm_L", (1.23, -0.69), 18.2, (1.18, -0.46), 0.81),
    ("P1", "Forearm_L", (1.12, -0.66), 30.7, (1.06, -0.39), 0.71),
    ("S1", "Forearm_L", (1.04, -0.63), 41.2, (0.94, -0.33), 0.60),
    ("S2", "Humerus_L", (0.84, -0.575), 52.7, (0.80, -0.28), 0.50),
    ("T1", "Humerus_L", (0.63, -0.50), 68.5, (0.67, -0.25), 0.43),
)
AT0, SPAN = 90.0, 106.5  # a line's share of the hand's turn: (AT0 - how it lies) / SPAN


def mid_z(x):
    return float(np.interp(x, [0.6, 1.0, 1.4, 2.0], [0.03, -0.02, -0.05, -0.12]))


def flights():
    return [(n, p, V(j[0], j[1], mid_z(j[0])), a, l, 0) for n, p, j, a, r, l in LINES]


def share(ang):
    return float(np.clip((AT0 - ang) / SPAN, 0, 1))


def plane_dir(deg):
    a = np.radians(deg)
    return V(np.cos(a), np.sin(a), 0)


def bones():
    b = dict(BONES)
    left = {
        "Humerus_L": (SHOULDER, ELBOW, "Body"),
        "Forearm_L": (ELBOW, WRIST, "Humerus_L"),
        "Hand_L": (WRIST, HANDEND, "Forearm_L"),
        "Thigh_L": (HIP, KNEE, "Body"),
        "Shank_L": (KNEE, ANKLE, "Thigh_L"),
        "Foot_L": (ANKLE, FOOT + V(0, -0.02, 0), "Shank_L"),
        "TailS_L": (V(0.36, 0.48, 0.25), V(0.72, 0.72, 0.24), "Tail"),
    }  # (its joint far out, so that a side that shuts is drawn in too: its feathers are the longest)
    for n, par, j, ang, r, ln in LINES:
        d = plane_dir(ang)
        j, r = V(j[0], j[1], mid_z(j[0])), V(r[0], r[1], mid_z(r[0]))
        if n[0] == "P":
            left[n + "_L"] = (j, r + d * ln * 0.5, par)
            left[n + "t_L"] = (r + d * ln * 0.5, r + d * ln, n + "_L")
        else:
            left[n + "_L"] = (j, r + d * ln, par)
    for i, (yaw, _) in enumerate(TOES):
        d = turn(V(0, 0, 1), yaw) @ V(0, -1, 0)
        r = FOOT + d * (0.19, 0.13, 0.18)[i] + V(0, 0, 0.055)
        k = FOOT + d * (0.27, 0.21, 0.255)[i] + V(0, 0, 0.045)
        left[f"Toe{i + 1}_L"] = (r, k, "Foot_L")
        left[f"Claw{i + 1}_L"] = (k, k + d * 0.10 + V(0, 0, -0.06), f"Toe{i + 1}_L")
    m = V(-1, 1, 1)
    for k, (h, t, p) in left.items():
        b[k] = (h, t, p)
        b[k[:-2] + "_R"] = (h * m, t * m, p[:-2] + "_R" if p.endswith("_L") else p)
    # the face, each side by itself as it was modelled
    for s, mx in (("L", 1.0), ("R", -1.0)):
        e, g = EYES[s], GAZE * V(mx, 1, 1)
        c = V(0.233, -0.979, 0.479) if s == "L" else V(-0.171, -1.014, 0.465)
        b["Eye_" + s] = (e, e + g * 0.14, "Head")
        b["LidUp_" + s] = (e, e + g * 0.10 + V(0, 0, 0.08), "Head")
        b["LidLo_" + s] = (e, e + g * 0.10 - V(0, 0, 0.08), "Head")
        r = e + V(0.06 * mx, -0.10, 0.10 if s == "L" else 0.085)
        b["Brow_" + s] = (r, r + V(0.10 * mx, 0.06, 0.03), "Head")
        b["Mouth_" + s] = (c, c + V(0.03 * mx, 0.05, 0), "Head")
    return b


def all_bones():
    return bones()

"""Which bone each point of main's eagle follows (R1151): the neck, wings, legs, tail and face anew."""

import numpy as np
import work
from shapes import smooth
from faces_cut import Eye, middle, corner


def s(a, b, t):
    return smooth(a, b, t) if a < b else 1 - smooth(b, a, t)


SIDES = (("L", 1.0), ("R", -1.0))


def frame(n):
    n = np.asarray(n, float) / np.linalg.norm(n)
    u = np.cross([0, 0, 1.0], n)
    u /= np.linalg.norm(u)
    return np.stack([u, np.cross(n, u), n])


FACE = frame((0.62, -0.78, 0.05))  # an eye seen square on (the left one; the right mirrored)
# The brow ridge's lower edge over each eye, measured from the eye's middle: (outward, up)
RIDGE = {
    "L": (
        (-0.173, -0.041),
        (-0.113, -0.028),
        (-0.093, -0.016),
        (-0.078, 0.004),
        (-0.053, 0.027),
        (-0.013, 0.053),
        (0.027, 0.068),
        (0.062, 0.0765),
        (0.092, 0.074),
        (0.147, 0.064),
    ),
    "R": (
        (-0.127, -0.0115),
        (-0.072, -0.0065),
        (-0.057, 0.011),
        (-0.022, 0.031),
        (0.018, 0.046),
        (0.048, 0.052),
        (0.073, 0.0585),
        (0.093, 0.061),
        (0.153, 0.0585),
    ),
}
LEG, NEAR_FOOT = (0.335, 0.215), (0.335, 0.205)
# The shank's tube, measured on the skin: (height, middle outward, middle back, radius)
TUBE = {
    "L": (
        (-0.64, 0.339, 0.205, 0.126),
        (-0.60, 0.334, 0.211, 0.115),
        (-0.50, 0.332, 0.221, 0.103),
        (-0.40, 0.330, 0.231, 0.095),
        (-0.33, 0.321, 0.250, 0.090),
        (-0.29, 0.320, 0.254, 0.085),
    ),
    "R": (
        (-0.64, 0.326, 0.183, 0.133),
        (-0.60, 0.327, 0.201, 0.119),
        (-0.50, 0.328, 0.211, 0.104),
        (-0.40, 0.326, 0.223, 0.096),
        (-0.33, 0.321, 0.242, 0.091),
        (-0.29, 0.320, 0.246, 0.085),
    ),
}
TAIL_FROM = (0.0, 0.45)  # the middle of the tail's fan


def brow(p, side):
    """0..1 how much a point goes with the brow."""
    e = Eye(side)
    q = ((p - e.c) * [e.mx, 1, 1]) @ FACE.T
    x, y, z = q.T
    d = y - np.interp(x, *np.array(RIDGE[side]).T)
    d = d + np.clip(-0.075 - x, 0, 1) * 0
    return s(-0.022, 0.002, d) * s(0.125, 0.030, d) * s(-0.165, -0.095, x) * s(0.215, 0.120, x) * s(0.0, 0.06, z)


def jaw(p, below):
    """0..1 how much a point goes with the lower beak (below: it is under the mouth's line)."""
    x, y, z = p.T
    t = s(-0.10, 0.10, x - middle(y))
    yc = corner("R")[0] * (1 - t) + corner("L")[0] * t
    return below * s(-0.004, 0.055, yc - y) * s(0.09, 0.27, z)


def mouth_corner(p, side):
    y, z = corner(side)
    x = 0.233 if side == "L" else -0.171
    r = np.linalg.norm((p - [x, y, z]) * [1.0, 0.8, 1.0], axis=1)
    return s(0.085, 0.012, r)


def face(p, head, below):
    """{bone: share} of the head's points: head is the head's own share there."""
    w = {}
    b = {q: brow(p, q) for q in "LR"}
    j = jaw(p, below)
    left = head * (1 - 0 * j)
    for q in "LR":
        m = mouth_corner(p, q) * (1 - j) * 0.85
        w["Brow_" + q] = left * b[q]
        w["Mouth_" + q] = left * m * (1 - b[q])
    x, y, z = p.T
    c = s(-0.64, -0.36, y) * s(0.52, 0.84, z) * 0.75
    w["CrestMid"] = left * c * (1 - b["L"]) * (1 - b["R"]) * (1 - j)
    w["Jaw"] = left * j
    w["Head"] = head - sum(w.values())
    return w


def neck(p):
    """(neck1, neck2, head): how far a point follows the head's turns. The hood's rim lies in a plane, low on the breast and high on the
    nape; the turn is taken up around it, evenly (main's shares jumped from one point to the next there, and the hood tore into slits)."""
    x, y, z = p.T
    h = (z + 0.10 - 0.70 * (y + 1.0)) * 0.82
    near = np.maximum(s(0.0, 0.12, h), s(0.60, 0.44, np.hypot(x, y + 0.62)))
    on = s(0.60, 0.50, np.abs(x))
    a, b, c = s(-0.10, 0.05, h) * near * on, s(0.02, 0.17, h) * on, s(0.12, 0.29, h) * on
    b = np.minimum(a, b)
    c = np.minimum(b, c)
    return a - b, b - c, c


def body(p, w, below=None):
    """{bone: share} of the skin's points but the feathers': w the shares as main had them."""
    n = len(p)
    g = lambda k: w.get(k, np.zeros(n))
    x, y, z = p.T
    below = np.zeros(n) if below is None else below
    out = {}
    n1, n2, hd = neck(p)
    nk = n1 + n2 + hd
    tail = g("Tail") / np.maximum(g("Tail") + g("Body") + g("Thigh_L") * 0 + g("Thigh_R") * 0 + 1e-9, 1e-9) * (g("Tail") > 0)
    tail = np.minimum(g("Tail") + (g("Thigh_L") + g("Thigh_R") + g("Humerus_L") + g("Humerus_R")) * s(0.52, 0.62, y) * s(-0.02, 0.06, z), 1.0)
    left = np.clip(1 - nk - tail, 0, 1)
    out["Neck1"], out["Neck2"] = n1, n2
    out.update(face(p, hd, below))
    # the tail: its sides on their own bones, so that it can close
    a = np.degrees(np.arctan2(x - TAIL_FROM[0], np.maximum(y - TAIL_FROM[1], 1e-6)))
    side = np.clip((np.abs(a) - 8) / 54, 0, 1) * s(0.0, 0.22, np.hypot(x, y - TAIL_FROM[1]) - 0.22) * s(0.75, 0.95, tail)
    out["Tail"] = tail * (1 - side)
    out["TailS_L"] = tail * side * (a > 0)
    out["TailS_R"] = tail * side * (a <= 0)
    rest = left.copy()
    for q, mx in SIDES:
        # (the leg: the feathered trouser from the belly's fold down goes with the thigh, the tube inside its hem with the shank)
        X = x * mx
        r = np.hypot(X - LEG[0], y - LEG[1])
        leg = np.maximum(s(-0.09, -0.27, z) * s(0.27, 0.20, r), s(-0.56, -0.61, z)) * (X > 0) * left
        c = np.stack([np.interp(z, *np.array(TUBE[q]).T[[0, k]]) for k in (1, 2, 3)])
        off = np.hypot(X - c[0], y - c[1]) - c[2]
        shank = np.maximum(s(-0.268, -0.300, z) * s(0.038, 0.014, off), s(-0.325, -0.350, z))
        foot = s(-0.53, -0.69, z + 0.16 * np.clip(NEAR_FOOT[1] - y, -0.12, 0.2))
        ft = leg * shank * foot
        X0, Y0 = X - NEAR_FOOT[0], y - NEAR_FOOT[1]
        f = np.hypot(X0, Y0)
        a = np.degrees(np.arctan2(X0, -Y0))
        low = s(-0.66, -0.70, z)
        out["Thigh_" + q] = leg * (1 - shank)
        out["Shank_" + q] = leg * shank * (1 - foot)
        own = np.zeros(n)
        # (the toes, each about its own joint: the two in front together, the one behind, the one to the side; a: 0 ahead, + outward)
        for k, on, (t0, t1), (c0, c1) in (
            (1, s(46, 36, a) * s(-80, -60, a), (0.14, 0.24), (0.245, 0.31)),
            (2, np.maximum(s(-108, -122, a), s(150, 165, a)), (0.10, 0.17), (0.18, 0.24)),
            (3, s(36, 46, a) * s(118, 100, a), (0.14, 0.23), (0.235, 0.295)),
        ):
            t = s(t0, t1, f) * on * low
            c = np.minimum(s(c0, c1, f) * on * low, t)
            out[f"Toe{k}_{q}"] = ft * (t - c)
            out[f"Claw{k}_{q}"] = ft * c
            own += t
        out["Foot_" + q] = ft * np.clip(1 - own, 0, 1)
        rest = rest - leg
        # the arm
        on = s(0.42, 0.36, y) * s(-0.36, -0.30, z) * (X > 0)
        near = s(0.84, 0.50, X + 0.10 * np.clip((y + 0.5) / 0.6, 0, 1))
        al = X + 0.35 * (y + 0.62)
        fore, hand = s(0.88, 1.14, al), s(1.30, 1.54, al)
        arm = left * (1 - near) * on * (1 - leg)
        out["Humerus_" + q] = arm * (1 - fore)
        out["Forearm_" + q] = arm * (fore - hand)
        out["Hand_" + q] = arm * hand
        rest = rest - arm
    # (the breast rises as it breathes, with the collar's front and the medal on it)
    rest = np.clip(rest, 0, 1)
    c = s(-0.40, -0.78, y) * s(0.24, 0.0, z) * s(0.50, 0.22, np.abs(x))
    out["Chest"] = rest * c
    out["Body"] = rest * (1 - c)
    return out


def patch(p, w):
    """The covert and the feather next to the body (as on the left wing): at the body exactly as the skin beside it, outward the innermost line's."""
    x = p[:, 0]
    own = body(p, w)
    t, line = s(0.555, 0.60, x), s(0.57, 0.72, x)
    new = {"Body": 1 - line, "T1_L": line}
    return {k: own.get(k, 0) * (1 - t) + new.get(k, 0) * t for k in set(own) | set(new)}

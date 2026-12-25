"""Where everything of the second royal eagle is (R1151, forms.py): its bones, the leaves carved into each solid, the few pieces
that are apart - five long feathers a wing, the eyes with their lids, the lower beak - and what the pose (../pose.py) asks for.
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import numpy as np
from shapes import V, unit, turn, lerp, smooth, curve, grid, tube, ball, blade, RING8, Part
import forms as F

HEAD, TRUNK, TAIL, WING, FOOT_ = range(5)

# ---------------------------------------------------------------- the skeleton (left side; right ones mirrored)

SHOULDER, ELBOW, WRIST, HANDEND = V(.35, -.30, .25), V(.87, -.14, .27), V(1.40, -.46, .27), V(1.80, -.42, .26)
HIP, KNEE, ANKLE = V(.33, .19, -.11), V(.34, .20, -.40), V(.35, .21, -.64)
EYE, EYE_R = V(.168, -.985, .628), .112
GAZE = unit(V(.44, -.90, .02))
FOOT = V(.35, .20, -.79)
TOES = ((0, 1.08), (180, .82))                     # (the three in front turn as one, the one behind by itself: yaw, length)
LID_REST = {"LidUp": 54.0, "LidLo": -62.0}
NECK = (.36, .34, .22, .43)                         # (the turn and the bend spread over the neck: its skin is one with the head's)
LID_MORE = 14.0                                    # (the open upper lid lies this much deeper than the first eagle's: pose.py)

BONES = {                                          # name: (head, tail, parent)
    "Body": (V(0, -.06, -.01), V(0, -.36, .02), None),
    "Chest": (V(0, -.30, -.05), V(0, -.62, -.10), "Body"),
    "Neck1": (V(0, -.52, -.08), V(0, -.58, .14), "Body"),
    "Neck2": (V(0, -.58, .14), V(0, -.62, .40), "Neck1"),
    "Head": (V(0, -.62, .40), V(0, -.72, .95), "Neck2"),
    "Tail": (V(0, .58, .25), V(0, .82, .23), "Body"),
    "Medal": (V(0, -.865, -.20), V(0, -.90, -.40), "Chest"),
    "Jaw": (V(0, -.955, .485), V(0, -1.24, .41), "Head"),
    "CrestMid": (V(0, -.56, .96), V(0, -.30, .97), "Head"),
}

# The feathers that move by themselves: five long ones on the hand, and the wing's hind edge in three stretches (T by the
# body, S2 and S1 on the forearm) that lag behind the arm as one skin. (bone, parent, root, angle: 0 straight out, 90 back, length)
LONG = ((9, .86, 1.0), (25, .98, .80), (41, .98, .58), (57, .91, .36), (72, .82, .14))
WIDE = (.235, .260, .265, .262, .255)


def flights():
    out, back = [], V(0, .035, 0)
    for i, (ang, ln, at) in enumerate(LONG):
        r = lerp(WRIST, HANDEND, at) + (V(-.02, .02, 0) if i == 0 else back)
        out.append((f"P{5 - i}", "Hand_L", r, ang, ln, WIDE[i]))
    out.append(("S1", "Forearm_L", lerp(ELBOW, WRIST, .82) + back, 85, .74, 0))
    out.append(("S2", "Forearm_L", lerp(ELBOW, WRIST, .30) + back, 90, .70, 0))
    out.append(("T1", "Humerus_L", lerp(SHOULDER, ELBOW, .62) + back, 97, .62, 0))
    return out


def plane_dir(deg):
    a = np.radians(deg)
    return V(np.cos(a), np.sin(a), 0)


TAIL_FAN = (0., 13.5, 27.)


def bones():
    b = dict(BONES)
    left = {
        "Humerus_L": (SHOULDER, ELBOW, "Body"), "Forearm_L": (ELBOW, WRIST, "Humerus_L"), "Hand_L": (WRIST, HANDEND, "Forearm_L"),
        "Thigh_L": (HIP, KNEE, "Body"), "Shank_L": (KNEE, ANKLE, "Thigh_L"), "Foot_L": (ANKLE, FOOT + V(0, -.02, 0), "Shank_L"),
        "Eye_L": (EYE, EYE + GAZE * .14, "Head"),
        "LidUp_L": (EYE, EYE + GAZE * .10 + V(0, 0, .06), "Head"), "LidLo_L": (EYE, EYE + GAZE * .10 - V(0, 0, .06), "Head"),
        "Brow_L": (V(.20, -1.0, .735), V(.33, -.90, .80), "Head"),
        "Mouth_L": (V(.235, -.915, .485), V(.28, -.86, .49), "Head"),
        "TailS_L": (V(.06, .60, .245), V(.36, 1.20, .235), "Tail"),
    }
    for name, parent, root, ang, length, _ in flights():
        d = plane_dir(ang)
        if name[0] == "P":
            left[name + "_L"] = (root, root + d * length * .5, parent)
            left[name + "t_L"] = (root + d * length * .5, root + d * length, name + "_L")
        else:
            left[name + "_L"] = (root, root + d * length, parent)
    for i, (yaw, _) in enumerate(TOES):
        d = turn(V(0, 0, 1), yaw) @ V(0, -1, 0)
        r = FOOT + d * .06
        k = FOOT + d * .205 + V(0, 0, .004)
        left[f"Toe{i + 1}_L"] = (r, k, "Foot_L")
        left[f"Claw{i + 1}_L"] = (k, k + d * .16 + V(0, 0, -.05), f"Toe{i + 1}_L")
    for k, (h, t, p) in left.items():
        b[k] = (h, t, p)
        m = V(-1, 1, 1)
        b[k[:-2] + "_R"] = (h * m, t * m, p[:-2] + "_R" if p.endswith("_L") else p)
    return b


BONES_AT = {}


def all_bones():
    b = bones()
    for k, (h, t) in BONES_AT.items():
        b[k] = (h, t, b[k][2])
    return b


# ---------------------------------------------------------------- the leaves

def row(root, along, out, length, width, kind="scallop", lift0=-.010, lift1=.032, dome=.010, thick=.09, soft=.016, camber=0., free=0., tilt=0., bow=0., twin=None, skin=0, seed=0, sink=None):
    """One leaf's numbers (forms.py): its frame is made square from `along` and `out`. sink: how deep a plank's root goes
    down (free; its own thickness and a little if not said)."""
    if free:
        lift1 = thick * 1.1 if sink is None else sink
    a = unit(along)
    n = unit(np.asarray(out, dtype=float) - a * np.dot(out, a))
    s = np.cross(a, n)
    q = np.zeros(F.N)
    q[F.RX:F.RZ + 1], q[F.SX:F.SZ + 1], q[F.AX:F.AZ + 1], q[F.NX:F.NZ + 1] = root, s, a, n
    q[F.LONG], q[F.HALF], q[F.LIFT0], q[F.LIFT1], q[F.DOME], q[F.THICK] = length, width * .5, lift0, lift1, dome, thick
    q[F.W0], q[F.T1], q[F.T2], q[F.POW], q[F.ROOT] = F.KINDS[kind]
    q[F.SOFT], q[F.CAMBER], q[F.TILT], q[F.BOW], q[F.FREE] = soft, camber, tilt, bow, free
    q[F.TWIN] = float(abs(root[0]) > 1e-6 and abs(root[0]) < width * 1.2) if twin is None else twin
    q[F.KIND], q[F.SKIN], q[F.SEED] = list(F.KINDS).index(kind), skin, seed
    return q


def grad(f, p, e=2e-3):
    return unit(V(*[f(*(p + d)) - f(*(p - d)) for d in np.eye(3) * e]))


def hit(f, o, d, far=2.0):
    """Where the ray from o (inside) along d leaves the form."""
    ts = np.linspace(0, far, 161)
    k = next(i for i, t in enumerate(ts) if f(*(o + d * t)) > 0)
    lo, hi = ts[k - 1], ts[k]
    for _ in range(30):
        m = (lo + hi) / 2
        lo, hi = (m, hi) if f(*(o + d * m)) < 0 else (lo, m)
    return o + d * lo


def on_skin(f, root, along, length, width, **k):
    """A leaf laid on the form f: from `root` along the skin toward `along`; its frame is the chord's, its out the skin's at
    its middle."""
    p = np.asarray(root, dtype=float)
    d = np.asarray(along, dtype=float)
    mid = None
    for i in range(24):
        n = grad(f, p)
        d = unit(d - n * np.dot(d, n))
        if i == 12:
            mid = n
        p = p + d * length / 24
        p = p - grad(f, p) * f(*p)
    chord = p - root
    return row(root, chord, mid, float(np.linalg.norm(chord)), width, **k)


def head_leaves():
    f = lambda x, y, z: F.everything(x, y, z)
    g = lambda x, y, z: F.face(x, y, z)
    out = []

    def at(az, z, form=f):
        q = np.radians(az)
        c = V(0, float(np.interp(z, [-.2, .3, .62], [-.55, -.60, -.665])), z)
        return hit(form, c, V(np.sin(q), -np.cos(q), 0)) * (V(0, 1, 1) if az in (0, 180) else V(1, 1, 1))
    # the ruff's rim, nine broad ones round the neck: over the chest in front, down on the back behind
    for j, (az, z, dy, ln, w, l) in enumerate([(0, .18, .02, .42, .330, .046), (41, .19, .0, .41, .325, .046), (80, .30, .16, .38, .320, .044), (118, .45, .62, .38, .320, .040), (156, .52, .90, .42, .330, .034)]):
        q = np.radians(az)
        out.append(on_skin(f, at(az, z), V(np.sin(q) * .12, dy - .05 * np.cos(q), -1.0), ln, w, kind="scallop", lift1=l, soft=.020, dome=.014, skin=1, seed=j))
    # over it the cheeks' and the nape's, only at the sides and behind: the throat stays smooth
    for j, (az, z, dy, ln, w, l) in enumerate([(64, .47, .30, .37, .285, .042), (99, .56, .45, .36, .285, .042), (137, .62, .62, .38, .290, .040), (180, .64, .75, .42, .310, .038)]):
        q = np.radians(az)
        out.append(on_skin(f, at(az, z), V(np.sin(q) * .05, dy, -1.0), ln, w, kind="scallop", lift1=l, soft=.020, dome=.012, skin=1, seed=10 + j))
    # swept back from the brow over the temple
    for j, (az, z, dy, dz, ln, w, l) in enumerate([(84, .73, 1.0, -.46, .42, .235, .044), (122, .78, .85, -.75, .38, .240, .042)]):
        out.append(on_skin(g, at(az, z, g), V(.05, dy, dz), ln, w, kind="lock", lift1=l, soft=.020, dome=.012, skin=1, seed=20 + j))
    # the crown: one broad tuft in the middle and one on each side of it, their tips standing off behind
    out.append(on_skin(g, V(.225, -.90, .915), V(.10, 1, .02), .58, .285, kind="lock", lift1=.062, soft=.024, dome=.014, skin=2, seed=30))
    out.append(on_skin(g, V(0, -.985, .905), V(0, 1, .25), .70, .330, kind="lock", lift1=.082, soft=.026, dome=.018, skin=2, seed=31))
    return np.array(out)


def trunk_leaves():
    f = lambda x, y, z: F.body(x, y, z)
    out = []

    def at(y, psi):
        z = float(np.interp(y, [-.8, -.2, .3, .85], [-.02, .0, .11, .17]))
        q = np.radians(psi)
        return hit(f, V(0, y, z), V(np.sin(q), 0, -np.cos(q))) * (V(0, 1, 1) if psi in (0, 180) else V(1, 1, 1))
    # breast and belly: three rows of broad scallops, shallow
    for k, (y, odd, step, ln, w) in enumerate([(-.50, 0, 46, .40, .400), (-.22, 1, 46, .40, .400), (.08, 0, 46, .37, .360)]):
        for psi in ([0, step] if not odd else [step * .5, step * 1.5]):
            out.append(on_skin(f, at(y, psi), V(0, 1, -.25 if y < -.4 else 0), ln, w, lift1=.034, soft=.018, dome=.010, skin=3, seed=40 + len(out)))
    # the back: two rows, broader still; the last ones over the tail's root
    for k, (y, odd, step, ln, w) in enumerate([(-.12, 1, 44, .42, .380), (.18, 0, 44, .40, .350), (.44, 1, 40, .34, .270)]):
        for off in ([0, step] if not odd else [step * .5, step * 1.4]):
            out.append(on_skin(f, at(y, 180 - off), V(0, 1, 0), ln, w, lift1=.026, soft=.018, dome=.008, skin=4, seed=60 + len(out)))
    # over the wing's root, on each side of the back
    out.append(on_skin(f, hit(f, V(0, -.40, .05), unit(V(.80, 0, .62))), V(.16, 1, .02), .56, .36, kind="covert", lift1=.050, soft=.020, dome=.012, skin=4, seed=75))
    # the trousers' hem over the gold shin
    a, b = V(.342, .195, -.40), V(.35, .208, -.54)
    ax = unit(b - a)
    for i in range(6):
        g = np.radians(60 * i)
        x = V(1, 0, 0)
        yy = unit(np.cross(ax, x))
        d = np.cos(g) * x + np.sin(g) * yy
        o = V(.340, .180, -.345)
        r = hit(lambda *p: F.thigh(*p), o, d, .6)
        out.append(row(r, ax * 1.0 - d * .30, d, .235, .165, lift1=.020, soft=.014, dome=.006, thick=.05, twin=0., skin=3, seed=80 + i))
    return np.array(out)


def tail_leaves():
    out = []
    for i, k in enumerate(TAIL_FAN[::-1]):
        d = plane_dir(90 - k)
        r = V(k * .0030, .58, .25 - k * .0004)
        ln = .84 - .00016 * k * k
        # (each outer one a little lower: the middle one lies on top)
        out.append(row(r, d, V(np.sin(np.radians(6 * np.sign(k))), 0, 1), ln, .285, kind="flight", free=1., thick=.056, soft=.020, camber=.045, dome=.006, twin=1. if k else 0., skin=5, seed=90 + i))
    # their coverts, one broad piece above and below
    for i, (k, zz, ln) in enumerate([(12, .030, .44), (0, .046, .50), (12, -.034, .36), (0, -.040, .40)]):
        up = 1 if zz > 0 else -1
        out.append(row(V(k * .004, .50, .25 + zz), plane_dir(90 - k), V(0, 0, up), ln, .300, kind="covert", free=1., thick=.055, soft=.020, camber=.02, dome=.006, twin=1. if k else 0., skin=5, seed=95 + i))
    return np.array(out)


def wing_leaves():
    """Six broad feathers along the hind edge from the body to the wrist, grown together, under two rows of coverts; the hand's
    own coverts over the long feathers' roots."""
    out, back = [], V(0, .02, 0)

    def plank(root, ang, ln, w, th, kind, tilt, dip, up, seed, soft=.018, bow=0., sink=None):
        d = plane_dir(ang)
        n = turn(np.cross(V(0, 0, 1), d), dip) @ V(0, 0, up)                # its tip dips toward the sheet
        out.append(row(root, d + V(0, 0, -np.sin(np.radians(dip)) * up), n, ln, w, kind=kind, free=1., thick=th, soft=soft, camber=.030, dome=.005, tilt=tilt * up, bow=bow * up, twin=0., skin=6, seed=seed, sink=sink))
    hind = [(lerp(SHOULDER, ELBOW, .20), 99.5, .60), (lerp(SHOULDER, ELBOW, .58), 97, .64), (lerp(SHOULDER, ELBOW, .97), 94, .68),
            (lerp(ELBOW, WRIST, .34), 91, .715), (lerp(ELBOW, WRIST, .69), 88, .745), (lerp(ELBOW, WRIST, .99), 83.5, .755)]
    for i, (r, ang, ln) in enumerate(hind):
        plank(r + back, ang, ln, .285, .050, "flight", .10, 0., 1, 100 + i)
    # above: the great coverts, then the small ones up on the arm; the hand's over the long feathers
    great = [(lerp(SHOULDER, ELBOW, .36), 98, .42), (lerp(SHOULDER, ELBOW, .78), 95.5, .45), (lerp(ELBOW, WRIST, .16), 92.5, .48), (lerp(ELBOW, WRIST, .52), 89.5, .49), (lerp(ELBOW, WRIST, .86), 85, .50)]
    small = [(lerp(SHOULDER, ELBOW, .16), 99, .27), (lerp(SHOULDER, ELBOW, .56), 97, .285), (lerp(SHOULDER, ELBOW, .97), 94, .295), (lerp(ELBOW, WRIST, .34), 91, .305), (lerp(ELBOW, WRIST, .70), 86, .305)]
    hand = [(lerp(WRIST, HANDEND, .02), 76, .50), (lerp(WRIST, HANDEND, .28), 59, .51), (lerp(WRIST, HANDEND, .56), 40, .50), (lerp(WRIST, HANDEND, .80), 20, .47)]
    for up in (1, -1):
        for i, (r, ang, ln) in enumerate(great):
            # (their roots well behind the arm's front: broad as they are, a corner would stand out of it)
            plank(r + back + plane_dir(ang) * .075 + V(0, 0, up * .036), ang, ln - .075, .300, .052, "covert", .09, 3.0, up, 110 + i + (20 if up < 0 else 0))
        for i, (r, ang, ln) in enumerate(hand):
            # (drawn in from the wing's front, over which their broad roots would stand)
            r = r - V(np.sin(np.radians(ang)), -np.cos(np.radians(ang)), 0) * (.0, .045, .085, .085)[i]
            plank(r + plane_dir(ang) * (.055 if up > 0 else .10) + V(0, 0, up * .034), ang, ln * (.90 if up > 0 else .68), .295, .050, "covert", .09, 2.5, up, 120 + i + (20 if up < 0 else 0))
        if up > 0:
            # (between the hand's upper and lower ones, where their roots would gape in front; laid level: a root that went
            # down like the others' came out underneath)
            for i, (r, ang, ln) in enumerate(hand[1:]):
                r = r - V(np.sin(np.radians(ang)), -np.cos(np.radians(ang)), 0) * (.045, .085, .085)[i]
                plank(r + plane_dir(ang) * .02, ang, ln * .80, .275, .058, "covert", 0., 0., up, 150 + i, sink=0.)
            for i, (r, ang, ln) in enumerate(small):
                plank(r + back * .5 + V(0, 0, .086), ang, ln, .300, .054, "covert", .09, 9.0, up, 140 + i)
    return np.array(out)


LEAVES = {}


def leaves(which):
    if which not in LEAVES:
        LEAVES[which] = (head_leaves, trunk_leaves, tail_leaves, wing_leaves, lambda: np.zeros((0, F.N)))[which]()
    return LEAVES[which]


BOX = {HEAD: ((0, .58), (-1.24, .30), (-.36, 1.12)), TRUNK: ((0, .66), (-.86, .98), (-.66, .62)), TAIL: ((0, .60), (.44, 1.50), (.05, .42)),
       WING: ((.12, 2.32), (-.70, .72), (.02, .50)), FOOT_: ((.02, .68), (-.36, .64), (-.92, -.44))}
CELL = {HEAD: .0065, TRUNK: .0085, TAIL: .0065, WING: .0065, FOOT_: .0050}


# ---------------------------------------------------------------- the pieces that are apart

def swap(b):
    return b[:-2] + "_R" if b.endswith("_L") else b


def fold_round(off, reach, n):
    """The fold between the ruff and the breast, `off` metres from both, from the right side round the front to the left one
    (reach: that many degrees each way), as n points evenly apart."""
    head, chest = (lambda q: F.look(HEAD, q, leaves(HEAD))[:, 0]), (lambda q: F.look(TRUNK, q, leaves(TRUNK))[:, 0])
    pts = []
    for g in np.radians(np.arange(0, reach + 1, 4)):
        d, at, size = V(np.sin(g), -np.cos(g), 0), (.33, .05), (.21, .45)
        for step in (.006, .0008):
            r, z = np.meshgrid(np.arange(at[0] - size[0], at[0] + size[0], step), np.arange(at[1] - size[1], at[1] + size[1], step), indexing="ij")
            q = V(0, -.45, 0) + r.reshape(-1, 1) * d + z.reshape(-1, 1) * V(0, 0, 1)
            a, b = head(q), chest(q)
            e = np.where((a < 0) | (b < 0), 9., (a - off) ** 2 + (b - off) ** 2)
            k = int(np.argmin(e))
            at, size = (r.flat[k], z.flat[k]), (.012, .012)
        pts.append(q[k])
    half = np.array(pts)
    both = np.concatenate([half[:0:-1] * V(-1, 1, 1), half])
    for _ in range(6):                             # (over the feathers' steps)
        both[1:-1] = both[1:-1] * .5 + (both[2:] + both[:-2]) * .25
    long = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(both, axis=0), axis=1))])
    want = np.linspace(0, long[-1], n)
    return np.stack([np.interp(want, long, both[:, i]) for i in range(3)], -1)


def pieces():
    """The long feathers, the face and the gold: Parts (shapes.py) with their bones."""
    parts = []

    def add(name, vfu, island, weights, group, both=False):
        p = Part(name, vfu[0], vfu[1], vfu[2], island, weights, group)
        parts.append(p)
        if both:
            parts.append(p.mirrored(name + "_R", swap))

    # ---- five long feathers on the hand
    k = 0
    for name, parent, root, ang, length, width in flights():
        if name[0] != "P":
            continue
        d_ = plane_dir(ang)
        v, f, t = blade("flight", length, width, .056, n=10, camber=.052, bow=(-.10, -.085, -.065, -.045, -.03)[k])
        along = v[:, 1] / length
        quill = smooth(0, .26, along)                                      # (thin at the root: it turns in the hand and never shows an end)
        v[:, 0] *= lerp(.35, 1, quill)
        v[:, 2] *= lerp(.40, 1, quill)
        x = np.cross(d_, V(0, 0, 1))
        m = turn(d_, -9) @ np.stack([x, d_, V(0, 0, 1)], 1)                # its outer edge up: each inner one lies over the next
        tip = smooth(.34, .68, along)
        add("Long_" + name, (v @ m.T + root + V(0, 0, -.006 + .004 * k), f, t), f"long{k % 3}", {name + "_L": 1 - tip, name + "t_L": tip}, "wing", both=True)
        k += 1

    # ---- the eyes and their lids
    def amber(u, v):
        out = max(1.0, np.hypot(u - .5, v - .5) / .35)
        return .5 + (u - .5) / out, .5 + (v - .5) / out

    ey = unit(V(0, 0, 1) - GAZE * GAZE[2])
    add("Eye", ball(EYE, EYE_R, rows=8, seg=18, m=np.stack([np.cross(ey, GAZE), ey, GAZE], 1), flat=True), "eye", {"Eye_L": 1.0}, "face")
    # (past the iris its amber goes on, so that an eye turned toward the beak shows no dark rim behind)
    parts[-1].uv = [tuple(amber(1 - c[0], c[1]) for c in q) for q in parts[-1].uv]
    parts.append(parts[-1].mirrored("Eye_R", swap))
    hinge = unit(np.cross(GAZE, V(0, 0, 1)))
    up = np.cross(hinge, GAZE)

    def lid(name, a0, a1, bone, thick):                             # (thickest in the middle, thin at the corners of the eye)
        als, bes = np.linspace(a0, a1, 6), np.linspace(-86, 86, 11)
        pts, uv = [], []
        for j, al in enumerate(np.radians(als)):
            for_ = np.cos(al) * GAZE + np.sin(al) * up
            pts.append([EYE + (np.cos(b) * for_ + np.sin(b) * hinge) * (EYE_R + thick * (.3 + .7 * float(smooth(.55, 1, np.cos(b))))) for b in np.radians(bes)])
            uv.append([(i / 10, j / 5 * .8) for i in range(11)])
        al = np.radians(a0)
        for_ = np.cos(al) * GAZE + np.sin(al) * up
        pts.insert(0, [EYE + (np.cos(b) * for_ + np.sin(b) * hinge) * (EYE_R * .99) for b in np.radians(bes)])
        uv.insert(0, [(i / 10, 1.0) for i in range(11)])
        m = turn(hinge, LID_REST[name])
        add(name, grid((np.array(pts) - EYE) @ m.T + EYE, uv, flip=a1 > a0), "lid", {bone: 1.0}, "face", both=True)
    lid("LidUp", 0, 118, "LidUp_L", .012)
    lid("LidLo", 0, -118, "LidLo_L", .010)

    # ---- the beak: the upper one whole, its root set in the face; the lower one shuts up inside its edge
    # (along it: the ridge, the cutting edge, half its width - y forward, z)
    ridge = curve([(0, 1.00, .716), (.16, 1.115, .716), (.36, 1.240, .674), (.55, 1.328, .584), (.72, 1.362, .478), (.87, 1.352, .382), (1, 1.318, .306)])
    edge = curve([(0, .93, .498), (.16, 1.03, .470), (.36, 1.135, .452), (.55, 1.216, .446), (.72, 1.270, .424), (.87, 1.302, .372), (1, 1.318, .306)])
    wid = curve([(0, .205), (.10, .203), (.22, .186), (.38, .158), (.55, .124), (.72, .084), (.87, .047), (1, .012)])
    out = np.linspace(0, 1, 7)[1:] * 116.
    pts, uv = [], []
    for q in np.array([0, .09, .19, .30, .41, .52, .63, .73, .82, .90, .96]):
        t, l, w = ridge(q), edge(q), float(wid(q))
        mid = l + (t - l) * .32
        half = [(0., 0.)]
        for g in np.radians(out):                  # the outer side, down to the edge
            half.append((w * np.sin(g) ** .82, np.cos(g) if g < np.pi / 2 else np.cos(g) / np.cos(np.radians(116.)) * -1.))
        ring = []

        def at(x, c):
            p = mid + (t - mid) * c if c >= 0 else mid + (mid - l) * c
            return V(x, -p[0], p[1])
        side = [at(x, 1. if i == 0 else c) for i, (x, c) in enumerate(half)]
        up_ = unit(V(0, -(t - l)[0], (t - l)[1]))
        inner = V(w * .50, -l[0], l[1]) + up_ * .030 * (1 - q * .8)                  # (the roof of the mouth)
        roof = V(0, -l[0], l[1]) + up_ * .042 * (1 - q * .8)
        ring = side + [inner, roof, inner * V(-1, 1, 1)] + [p * V(-1, 1, 1) for p in side[:0:-1]]
        n_ = len(ring)
        pts.append(ring)
        # (u: 0..0.8 the outer side, over .8 the inside)
        us = list(np.linspace(0, .40, 7)) + [.44, .50, .56] + list(np.linspace(.60, 1.0, 7))
        uv.append([(u, float(q)) for u in us])
    e = ridge(1.0)
    add("BeakTop", grid(np.array(pts), uv, close_u=True, cap1=V(0, -e[0], e[1] - .004), flip=False), "beak", {"Head": 1.0}, "face")
    # the lower one: its rim inside the upper one's edge, a trough above
    rim = curve([(0, .94, .505), (.3, 1.055, .480), (.6, 1.155, .468), (.85, 1.225, .456), (1, 1.258, .440)])
    keel = curve([(0, .95, .372), (.3, 1.06, .342), (.6, 1.160, .352), (.85, 1.235, .386), (1, 1.262, .418)])
    lw = curve([(0, .184), (.3, .162), (.6, .120), (.85, .070), (1, .020)])
    pts, uv = [], []
    for q in [0, .18, .36, .54, .72, .88, .98]:
        t, l, w = rim(q), keel(q), float(lw(q))
        side = []
        for g in np.linspace(0, 90, 6):            # from the rim round to the keel
            c_, s_ = np.cos(np.radians(g)), np.sin(np.radians(g))
            p = t + (l - t) * s_ ** 1.15
            side.append(V(w * c_ ** .62, -p[0], p[1]))
        half = side[::-1]                          # keel .. rim
        inner = V(w * .55, -t[0], t[1] - .030 * (1 - q * .7))
        floor_ = V(0, -t[0], t[1] - .040 * (1 - q * .7))
        ring = half + [inner, floor_, inner * V(-1, 1, 1)] + [p * V(-1, 1, 1) for p in half[:0:-1]]
        pts.append(ring)
        us = list(np.linspace(0, .40, 6)) + [.44, .50, .56] + list(np.linspace(.60, 1.0, 6))
        uv.append([(u, float(q)) for u in us])
    e = (rim(1.0) + keel(1.0)) * .5
    add("BeakLow", grid(np.array(pts), uv, close_u=True, cap1=V(0, -e[0] - .004, e[1]), flip=False), "jaw", {"Jaw": 1.0}, "face")
    add("Throat", ball(V(0, -1.030, .482), (.150, .105, .034), rows=4, seg=12), "mouth", {"Head": .5, "Jaw": .5}, "face")
    add("Tongue", ball(V(0, -1.09, .447), (.058, .105, .016), rows=4, seg=10), "mouth", {"Jaw": 1.0}, "face")
    # the corner of the mouth: a low ridge that comes out of the beak's edge and runs on round the cheek until it is flat in it
    # (nothing of it stands off: seen from the front it would be a thorn); it goes up in a smile
    s_ = np.linspace(0, 1, 11)
    path = []
    for s in s_:
        y, z = np.interp(s, [0, .2, 1], [-1.088, -1.054, -.922]), np.interp(s, [0, .2, .6, 1], [.482, .471, .473, .482])
        p = hit(lambda *q: F.face(*q), V(0, y, z), V(1, 0, 0))
        p = p + grad(lambda *q: F.face(*q), p) * np.interp(s, [0, .2, .4, .7, 1], [-.02, -.011, -.003, -.004, -.013])
        path.append(lerp(V(.150, y, z), p, float(smooth(.0, .2, s))))      # (its root inside the beak)
    path = np.array(path)
    v = tube(path, np.interp(s_, [0, .2, .55, 1], [.010, .017, .016, .009]), seg=8, upward=(0, 0, 1), squash=1.15, caps=(path[0], path[-1]))
    along = np.concatenate([np.repeat(s_, 8), [0, 1]])
    mw = smooth(.25, .85, along)
    add("Lip", v, "lip", {"Head": 1 - mw, "Mouth_L": mw}, "face", both=True)
    add("Nostril", ball(V(.108, -1.155, .612), (.012, .030, .017), rows=4, seg=8), "dark", {"Head": 1.0}, "face", both=True)

    # ---- the collar and its medal: the ring lies in the fold where the ruff meets the breast, and the medal on the breast
    breast = lambda q: F.look(TRUNK, np.atleast_2d(q).astype(float), leaves(TRUNK))[:, 0]
    ring = fold_round(.013, 100, 25)
    ins = V(.395, -.315, .195), V(.335, -.255, .235)                  # (its ends go in under the wings)
    ring = np.concatenate([[q * V(-1, 1, 1) for q in ins[::-1]], ring, ins])
    v = tube(ring, .031, seg=7, upward=unit(V(0, -.60, .80)), caps=(ring[0], ring[-1]))
    add("Collar", v, "collar", {"Chest": .5, "Body": .5}, "gold")
    front = ring[len(ring) // 2]
    out = unit(grad(lambda *q: F.trunk(*q), front + V(0, .10, -.12)) * V(0, 1, 1))
    down = unit(np.cross(V(1, 0, 0), out))
    down = down if down[2] < 0 else -down
    hang = front + out * .012 + down * .026
    loop = np.array([hang + down * .012 + (np.cos(g) * out * .9 + np.sin(g) * down) * .034 for g in np.linspace(0, 2 * np.pi, 10, endpoint=False)])
    add("MedalLoop", tube(loop, .011, seg=5, close=True, upward=V(1, 0, 0)), "gold", {"Medal": 1.0}, "gold")
    # (as close as its back lies on the breast's feathers)
    back = np.array([r * (np.cos(g) * V(1, 0, 0) + np.sin(g) * down) for r in (0., .06, .108) for g in np.linspace(0, 2 * np.pi, 12, endpoint=False)])
    mc = hang + down * .158
    mc = mc + out * next(k for k in np.arange(-.04, .12, .002) if breast(mc + out * (k - .020) + back).min() > .003)
    prof = [(.0, .024), (.074, .024), (.088, .034), (.106, .034), (.118, .022), (.118, -.012), (.104, -.020)]
    pts, uv, seg = [], [], 26
    for r_, h_ in prof[1:]:
        k_ = r_ / .118 if h_ > -.01 else .98
        pts.append([mc + (np.cos(g) * V(1, 0, 0) + np.sin(g) * down) * r_ + out * h_ for g in np.linspace(0, 2 * np.pi, seg, endpoint=False)])
        uv.append([(.5 + .5 * np.cos(2 * np.pi * i / seg) * k_, .5 + .5 * np.sin(2 * np.pi * i / seg) * k_) for i in range(seg + 1)])
    v, f, t = grid(np.array(pts), uv, close_u=True, cap0=mc + out * prof[0][1], cap1=mc - out * .02)
    t = [tuple((.5, .5) if (b in (0.0, 1.0) and len(q) == 3 and i == 2) else (a_, b) for i, (a_, b) in enumerate(q)) for q in t]
    add("Medallion", (v, f, t), "medal", {"Medal": 1.0}, "gold")
    BONES_AT["Medal"] = (hang.copy(), mc.copy())
    return parts

"""The royal eagle, made part by part from numbers (R1151): the carved eagle's own look (concept TU_Eagle_01/02, the R1105 model),
with every flight feather, head lock, brow, lid, eye, jaw and toe a piece of its own on a bone of its own.

build() gives the parts and the bones; mesh, rig and export are in eagle_build.py. Rest pose: wings spread level, legs
straight down, as the R1105 model (the code turns each bone about the model's axes from there).
"""
import numpy as np
from shapes import *

# ---------------------------------------------------------------- the skeleton (left side; right ones mirrored)

SHOULDER, ELBOW, WRIST, HANDEND = V(.35, -.30, .25), V(.87, -.14, .27), V(1.40, -.46, .27), V(1.80, -.42, .26)
HIP, KNEE, ANKLE = V(.33, .19, -.11), V(.34, .20, -.40), V(.35, .21, -.64)
EYE, EYE_R = V(.168, -.985, .628), .108
GAZE = unit(V(.44, -.90, .02))
FOOT = V(.35, .20, -.79)

BONES = {                                    # name: (head, tail, parent)
    "Body": (V(0, -.06, -.01), V(0, -.36, .02), None),
    "Chest": (V(0, -.30, -.05), V(0, -.62, -.10), "Body"),
    "Neck1": (V(0, -.52, -.08), V(0, -.58, .14), "Body"),
    "Neck2": (V(0, -.58, .14), V(0, -.62, .40), "Neck1"),
    "Head": (V(0, -.62, .40), V(0, -.72, .95), "Neck2"),
    "Tail": (V(0, .58, .25), V(0, .82, .23), "Body"),
    "Medal": (V(0, -.865, -.20), V(0, -.90, -.40), "Chest"),
    "Jaw": (V(0, -.955, .485), V(0, -1.24, .41), "Head"),
}

PRIMARIES, SECONDARIES, TERTIALS = 6, 6, 3
# Each flight feather: its place on the arm, its angle (0 straight out, 90 straight back), length, width. From the tip in.
P_ANG = [9, 23, 37.5, 52, 66, 78]
P_LEN = [.82, .95, .99, .94, .86, .79]
P_AT = [1.0, .84, .67, .50, .32, .14]
P_WID = [.205, .225, .235, .235, .225, .215]
S_ANG = [84.5, 87.5, 89.5, 91, 92.5, 94]
S_LEN = [.755, .735, .715, .695, .675, .655]
S_AT = [.95, .79, .62, .45, .28, .11]
T_ANG = [95.5, 97.5, 100]
T_LEN = [.63, .60, .56]
T_AT = [.92, .66, .38]


def flights():
    """Every flight feather of the left wing, from the tip in: (bone, parent, root, angle, length, width)."""
    out = []
    back = V(0, .035, 0)
    for i in range(PRIMARIES):
        r = lerp(WRIST, HANDEND, P_AT[i]) + (V(-.02, .02, 0) if i == 0 else back)
        out.append((f"P{PRIMARIES - i}", "Hand_L", r, P_ANG[i], P_LEN[i], P_WID[i]))
    for i in range(SECONDARIES):
        out.append((f"S{i + 1}", "Forearm_L", lerp(ELBOW, WRIST, S_AT[i]) + back, S_ANG[i], S_LEN[i], .205))
    for i in range(TERTIALS):
        out.append((f"T{i + 1}", "Humerus_L", lerp(SHOULDER, ELBOW, T_AT[i]) + back, T_ANG[i], T_LEN[i], .215))
    return out


def plane_dir(deg):
    a = np.radians(deg)
    return V(np.cos(a), np.sin(a), 0)


def bones():
    b = dict(BONES)
    left = {
        "Humerus_L": (SHOULDER, ELBOW, "Body"), "Forearm_L": (ELBOW, WRIST, "Humerus_L"), "Hand_L": (WRIST, HANDEND, "Forearm_L"),
        "Thigh_L": (HIP, KNEE, "Body"), "Shank_L": (KNEE, ANKLE, "Thigh_L"), "Foot_L": (ANKLE, FOOT + V(0, -.02, 0), "Shank_L"),
        "Eye_L": (EYE, EYE + GAZE * .14, "Head"),
        "LidUp_L": (EYE, EYE + GAZE * .10 + V(0, 0, .06), "Head"), "LidLo_L": (EYE, EYE + GAZE * .10 - V(0, 0, .06), "Head"),
        "Brow_L": (V(.20, -1.0, .735), V(.33, -.90, .80), "Head"),
        "Mouth_L": (V(.235, -.915, .485), V(.28, -.86, .49), "Head"),
        "Crest_L": (V(.15, -.52, .93), V(.17, -.34, .93), "Head"),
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
        r = FOOT + d * .05
        k = FOOT + d * .215 + V(0, 0, -.012)
        left[f"Toe{i + 1}_L"] = (r, k, "Foot_L")
        left[f"Claw{i + 1}_L"] = (k, k + d * .16 + V(0, 0, -.05), f"Toe{i + 1}_L")
    for k, (h, t, p) in left.items():
        b[k] = (h, t, p)
        m = V(-1, 1, 1)
        b[k[:-2] + "_R"] = (h * m, t * m, p[:-2] + "_R" if p.endswith("_L") else p)
    b["CrestMid"] = (V(0, -.55, .98), V(0, -.33, .99), "Head")
    for k in range(-3, 4):
        d = plane_dir(90 - k * 9.5)
        r = V(k * .036, .60, .25 - abs(k) * .006)
        b[f"TailF{k + 4}"] = (r, r + d * .7, "Tail")
    return b


TOES = [(34, 1.0), (0, 1.08), (-34, 1.0), (180, .82)]        # (yaw about up from straight ahead, length): inner, middle, outer, behind


def under(vfu, sgn):
    """The same piece for the wing's under side (sgn < 0): turned over, its faces the other way."""
    if sgn > 0:
        return vfu
    v, f, t = vfu
    return v * V(1, 1, -1), [tuple(reversed(q)) for q in f], [tuple(reversed(q)) for q in t]


def swap(b):
    return b[:-2] + "_R" if b.endswith("_L") else b


# ---------------------------------------------------------------- the inner forms

def body_form(p):
    return blend(ellipsoid(p, (0, -.16, .00), (.465, .63, .50)), ellipsoid(p, (0, .27, .15), (.36, .58, .35)), .25)


def head_form(p):
    skull = ellipsoid(p, (0, -.655, .615), (.385, .42, .365))
    face = ellipsoid(p, (0, -.84, .60), (.30, .265, .28))
    neck = ellipsoid(p, (0, -.555, .14), (.335, .315, .52))
    return blend(blend(skull, face, .12), neck, .24)


def whole_form(p):
    return blend(body_form(p), head_form(p), .16)


def thigh_form(p):
    # a drumstick: hip to knee
    p = np.asarray(p, dtype=float)
    a, b, ra, rb = V(.31, .13, -.08), V(.34, .20, -.42), .225, .125
    ab = b - a
    t = np.clip(((p - a) @ ab) / np.dot(ab, ab), -.2, 1.2)
    r = lerp(ra, rb, smooth(0, 1, t))
    return np.linalg.norm(p - (a + t[..., None] * ab), axis=-1) - r


def shank_form(p):
    p = np.asarray(p, dtype=float)
    a, b, ra, rb = V(.34, .20, -.36), V(.35, .21, -.58), .150, .080
    ab = b - a
    t = np.clip(((p - a) @ ab) / np.dot(ab, ab), 0, 1)
    r = lerp(ra, rb, t)
    return np.linalg.norm(p - (a + t[..., None] * ab), axis=-1) - r


# ---------------------------------------------------------------- the parts

def neck_weights(p):
    """How much of the head, the two neck bones and the body a point on the neck follows, by its height along the neck."""
    p = np.atleast_2d(p)
    h = (p[:, 2] - .02) - (p[:, 1] + .60) * .35          # (the neck leans forward: higher behind for the same share)
    head = smooth(.30, .52, h)
    n2 = smooth(.10, .32, h) * (1 - head)
    n1 = smooth(-.12, .12, h) * (1 - head - n2)
    return {"Head": head, "Neck2": n2, "Neck1": n1, "Body": 1 - head - n2 - n1}


def one_weight(p):
    w = neck_weights(p)
    return {k: float(v[0]) for k, v in w.items() if v[0] > .01}


def build():
    parts = []
    rng = np.random.default_rng(1151)

    def add(name, vfu, island, weights, group="body", both=False):
        p = Part(name, vfu[0], vfu[1], vfu[2], island, weights, group)
        parts.append(p)
        if both:
            parts.append(p.mirrored(name + "_R", swap))
        return p

    # ---- the body under the plates
    ys = -.79 + 1.63 * (1 - np.cos(np.linspace(.10, np.pi - .10, 15))) / 2
    seg = 20
    a = np.linspace(0, 2 * np.pi, seg, endpoint=False)
    zc = np.interp(ys, [-.8, -.2, .3, .85], [-.02, .0, .11, .17])
    o = np.stack([np.zeros((15, seg)), np.repeat(ys[:, None], seg, 1), np.repeat(zc[:, None], seg, 1)], -1)
    d = np.stack([np.repeat(np.sin(a)[None], 15, 0), np.zeros((15, seg)), -np.repeat(np.cos(a)[None], 15, 0)], -1)
    r = ray(body_form, o, d)
    pts = o + d * r[..., None]
    uv = [[(i / seg, j / 14) for i in range(seg + 1)] for j in range(15)]
    tailw = smooth(.52, .80, np.concatenate([pts.reshape(-1, 3)[:, 1], [-.8, .85]]))
    add("Body", grid(pts, uv, close_u=True, cap0=V(0, -.785, -.02), cap1=V(0, .845, .165), flip=False), "body",
        {"Body": 1 - .5 * tailw, "Tail": .5 * tailw})

    # ---- chest and belly plates, back plates
    def at(y, psi):
        z = float(np.interp(y, [-.8, -.2, .3, .85], [-.02, .0, .11, .17]))
        q = np.radians(psi)
        dd = V(np.sin(q), 0, -np.cos(q))
        return V(0, y, z) + dd * float(ray(body_form, V(0, y, z)[None], dd[None])[0])
    rows = [(-.60, 0), (-.40, 1), (-.18, 0), (.04, 1), (.26, 0), (.46, 1)]
    for k, (y, odd) in enumerate(rows):
        step = [40, 38, 37, 37, 40, 44][k]
        psis = [0, step, 2 * step] if not odd else [step * .5, step * 1.5, step * 2.5]
        for j, psi in enumerate(psis):
            if psi > 112:
                continue
            wide = [.33, .35, .36, .345, .315, .27][k]
            long_ = [.36, .37, .38, .37, .35, .31][k]
            lift = .030
            args = dict(length=long_, width=wide, thick=.055, kind="scallop", n=6, lift0=-.012, lift1=lift)
            along = V(0, 1, -.35 if y < -.5 else 0)
            v = lay(whole_form, at(y, psi), along, **args)
            isl = f"chest{(k * 2 + j) % 4}"
            near_tail = float(smooth(.45, .75, y + long_ * .6)) * .4
            w = {"Body": 1 - near_tail, "Tail": near_tail} if near_tail > .02 else ({"Chest": .5, "Body": .5} if y < -.3 else {"Body": 1.0})
            if psi == 0:
                add(f"Chest{k}_{j}", v[:3], isl, w)
            else:
                add(f"Chest{k}_{j}", v[:3], isl, w, both=True)
    for j, az in enumerate([0, 44, 88]):
        q = np.radians(az)
        dd = unit(V(np.sin(q), -np.cos(q) * .86, -.40 * np.cos(q) - .10))
        c_ = V(0, -.44, -.03)
        v = lay(whole_form, c_ + dd * float(ray(whole_form, c_[None], dd[None])[0]), V(np.sin(q) * .2, .35, -1), length=.36, width=.33, thick=.055, kind="scallop", n=6, lift0=-.012, lift1=.03)
        add(f"ChestF_{j}", v[:3], f"chest{(j + 1) % 4}", {"Chest": .5, "Body": .5}, both=(az != 0))
    rows = [(-.40, 0), (-.20, 1), (.00, 0), (.20, 1), (.40, 0), (.57, 1)]
    for k, (y, odd) in enumerate(rows):
        step = 31
        psis = [0, step, 2 * step] if not odd else [step * .5, step * 1.5]
        for j, off in enumerate(psis):
            wide, long_ = [.30, .31, .31, .30, .27, .23][k], [.34, .35, .35, .34, .31, .27][k]
            v = lay(whole_form, at(y, 180 - off), V(0, 1, 0), length=long_, width=wide, thick=.05, kind="scallop", n=6, lift0=-.012, lift1=.026)
            near_tail = float(smooth(.40, .75, y + long_ * .6)) * .5
            w = {"Body": 1 - near_tail, "Tail": near_tail} if near_tail > .02 else {"Body": 1.0}
            isl = f"back{(k + j) % 3}"
            add(f"Back{k}_{j}", v[:3], isl, w, both=(off != 0))

    for j, (y, off, L_, W_) in enumerate([(-.36, 74, .46, .31), (-.10, 80, .42, .29)]):
        v = lay(whole_form, at(y, 180 - off), V(.42, 1, 0), length=L_, width=W_, thick=.055, kind="scallop", n=6, lift0=.0, lift1=.075)
        add(f"Scapular{j}", v[:3], f"back{(j + 1) % 3}", {"Body": 1.0}, both=True)

    # ---- head and neck
    n_top, n_neck, seg = 11, 9, 30
    # (columns closer together over the face)
    u = np.linspace(0, 1, seg, endpoint=False)
    th = np.pi + 2 * np.pi * (u + .055 * np.sin(2 * np.pi * u))
    c = V(0, -.665, .56)
    rows_, vs = [], []
    for ph in np.linspace(12, 90, n_top):
        q = np.radians(ph)
        dd = np.stack([np.sin(q) * np.sin(th), -np.sin(q) * np.cos(th), np.full(seg, np.cos(q))], -1)
        rows_.append(c + dd * ray(head_form, np.repeat(c[None], seg, 0), dd)[:, None])
        vs.append(ph / 90 * .55)
    for z in np.linspace(.50, -.16, n_neck):
        cc = V(0, float(np.interp(z, [-.2, .56], [-.54, -.665])), z)
        dd = np.stack([np.sin(th), -np.cos(th), np.zeros(seg)], -1)
        rows_.append(cc + dd * ray(head_form, np.repeat(cc[None], seg, 0), dd)[:, None])
        vs.append(.55 + (.56 - z) / .72 * .45)
    pts = np.array(rows_)
    uu = np.concatenate([u, [1.0]])
    uv = [[(float(x), float(v_)) for x in uu] for v_ in vs]
    top = c + V(0, 0, 1) * float(ray(head_form, c[None], V(0, 0, 1)[None])[0])
    v = grid(pts, uv, close_u=True, cap0=top, flip=False)
    add("HeadCore", v, "head", neck_weights(v[0]), "head")

    def on_head(az, z):
        """A point of the head's skin: az degrees round from straight ahead (+ left), at height z."""
        q = np.radians(az)
        cc = V(0, float(np.interp(z, [-.2, .56], [-.54, -.665])), z)
        dd = V(np.sin(q), -np.cos(q), 0)
        return cc + dd * float(ray(head_form, cc[None], dd[None])[0])

    def lock(name, root, along, length, width, thick=.062, lift0=-.012, lift1=.035, curl=0.0, fan=0.0, n=6, isl=None, w=None, form=whole_form, ring=RING5):
        v = lay(form, root, along, length, width, thick, "lock", n=n, lift0=lift0, lift1=lift1, curl=curl, fan=fan, ring=ring)
        both = abs(root[0]) > 1e-6
        return add(name, v[:3], isl or f"lock{int(rng.integers(0, 5))}", w or one_weight(v[3] + v[4] * length * .35), "head", both=both)

    # the bib and the collar of locks round the neck, lowest first (each row lies over the one below)
    for j, az in enumerate([0, 33, 66, 100, 136, 180]):
        front = np.cos(np.radians(az))
        w = {"Body": .75, "Neck1": .25} if az > 120 else None
        lock(f"Bib{j}", on_head(az, .13 + (.10 if az > 120 else .02) * (1 - front)) * (V(0, 1, 1) if az in (0, 180) else V(1, 1, 1)), V(np.sin(np.radians(az)) * .25, -.1 * front + (.5 if az > 120 else 0), -1),
             .40 + .05 * max(front, 0), .285, lift1=.030 if az > 120 else .045, w=w)
    for j, az in enumerate([17, 50, 84, 119, 157]):
        w = {"Body": .30, "Neck1": .45, "Neck2": .25} if az > 130 else None
        lock(f"Throat{j}", on_head(az, .31 + (.08 if az > 130 else 0)), V(np.sin(np.radians(az)) * .1, .12 - .1 * np.cos(np.radians(az)), -1), .37 + (.08 if az > 130 else 0), .265 + (.03 if az > 130 else 0), lift1=.045, w=w)
    for j, az in enumerate([72, 104, 138, 180]):
        w = {"Neck1": .30, "Neck2": .45, "Head": .25} if az > 130 else None
        lock(f"Hood{j}", on_head(az, .50 + (.06 if az > 130 else 0)) * (V(0, 1, 1) if az == 180 else V(1, 1, 1)), V(0, .55 if az < 120 else .1, -1), .36 + (.13 if az > 130 else 0), .27 + (.03 if az > 130 else 0), lift1=.05, curl=.01, w=w)
    # (the nape stretches when the bird sits up straight: a row of its own over the seam, on the neck's bones)
    for j, (az, z, w) in enumerate([(159, .37, {"Neck1": .35, "Body": .65}), (163, .52, {"Neck1": .45, "Neck2": .40, "Body": .15})]):
        lock(f"Seam{j}", on_head(az, z), V(.05, .30, -1), .46, .30, lift0=-.02, lift1=.030, w=w)
    for j, (az, z, dy, dz, l) in enumerate([(66, .66, 1.0, -.70, .40), (98, .70, .9, -.75, .38), (134, .71, .5, -1.0, .36)]):
        lock(f"Temple{j}", on_head(az, z), V(.1, dy, dz), l, .25, lift1=.05, curl=.015)
    for j, (az, z, l) in enumerate([(163, .72, .37), (146, .86, .36)]):
        lock(f"Nape{j}", on_head(az, z), V(-.05, .35, -1), l, .26, lift1=.05, curl=.015)
    lock("Nape2", on_head(180, .86) * V(0, 1, 1), V(0, .4, -1), .38, .27, lift1=.055, curl=.02)
    # the crown, swept back, its tips standing off
    lock("Crown2", V(.29, -.83, .82), V(.14, 1, .05), .56, .26, lift1=.045, curl=.030, w={"Head": 1.0}, ring=RING8)
    lock("Crown1", V(.155, -.94, .89), V(.05, 1, .2), .62, .27, lift1=.055, curl=.045, w={"Head": .55, "Crest_L": .45}, ring=RING8)
    lock("Crown0", V(0, -1.0, .885), V(0, 1, .4), .68, .28, lift1=.070, curl=.055, w={"Head": .5, "CrestMid": .5}, ring=RING8)

    # ---- the face
    ey = unit(V(0, 0, 1) - GAZE * GAZE[2])
    e_ = ball(EYE, EYE_R, rows=9, seg=20, m=np.stack([np.cross(ey, GAZE), ey, GAZE], 1), flat=True)
    p_ = add("Eye", e_, "eye", {"Eye_L": 1.0}, "face", both=True)
    parts[-1].uv = [tuple((1 - c[0], c[1]) for c in q) for q in parts[-1].uv]
    hinge = unit(np.cross(GAZE, V(0, 0, 1)))               # the lids' axis: across the eye
    up = np.cross(hinge, GAZE)

    def lid(name, a0, a1, bone, r):
        als, bes = np.linspace(a0, a1, 7), np.linspace(-84, 84, 11)
        pts, uv = [], []
        for j, al in enumerate(np.radians(als)):
            for_ = np.cos(al) * GAZE + np.sin(al) * up
            pts.append([EYE + (np.cos(b) * for_ + np.sin(b) * hinge) * r for b in np.radians(bes)])
            uv.append([(i / 10, j / 6 * .8) for i in range(11)])
        # its rim: folded in to the eye
        al = np.radians(a0)
        for_ = np.cos(al) * GAZE + np.sin(al) * up
        rim = [EYE + (np.cos(b) * for_ + np.sin(b) * hinge) * (EYE_R * .99) for b in np.radians(bes)]
        pts.insert(0, rim)
        uv.insert(0, [(i / 10, 1.0) for i in range(11)])
        flip = a1 > a0
        m = turn(hinge, LID_REST[name])
        pts = (np.array(pts) - EYE) @ m.T + EYE
        add(name, grid(pts, uv, flip=flip), "lid", {bone: 1.0}, "face", both=True)
    # (made shut, then turned open: the rest pose looks at you)
    lid("LidUp", 0, 118, "LidUp_L", EYE_R + .012)
    lid("LidLo", 0, -118, "LidLo_L", EYE_R + .009)

    # the brow: a carved ridge from the beak's root out over the eye
    v = lay(head_form, V(.030, -1.095, .672), V(1, .34, .27), .46, .150, .105, "lock", n=9, lift0=.004, lift1=.016, ring=RING8, sink=.42, fan=10)
    add("Brow", v[:3], "brow", {"Brow_L": 1.0}, "face", both=True)

    # the beak: top line, mouth line and half width, root to hook
    top = curve([(0, 1.02, .700), (.16, 1.12, .692), (.36, 1.232, .648), (.55, 1.312, .566), (.72, 1.346, .470), (.87, 1.340, .378), (1, 1.314, .300)])
    low = curve([(0, .945, .505), (.16, 1.03, .470), (.36, 1.135, .450), (.55, 1.218, .440), (.72, 1.270, .408), (.87, 1.298, .354), (1, 1.314, .300)])
    wid = curve([(0, .186), (.10, .182), (.22, .160), (.38, .134), (.55, .106), (.72, .073), (.87, .040), (1, .012)])
    seg = 18
    an = np.linspace(0, 2 * np.pi, seg, endpoint=False)
    pts, uv = [], []
    us = np.array([0, .08, .18, .29, .40, .51, .62, .72, .81, .89, .955])
    for q in us:
        t, l, w = top(q), low(q), float(wid(q))
        mid, half = (t + l) * .5, (t - l) * .5
        ring = []
        for g in an:                                       # (0 at the top, round by the left side)
            s_, c_ = np.sin(g), np.cos(g)
            x = w * np.sign(s_) * np.abs(s_) ** .80 * (1.0 - lerp(.34, .10, float(smooth(0, .6, q))) * c_)        # fuller low down: the mouth's edge
            yz = mid + half * (c_ if c_ > 0 else -np.abs(c_) ** .72)
            ring.append(V(x, -yz[0], yz[1]))
        pts.append(ring)
        uv.append([(i / seg, float(q)) for i in range(seg + 1)])
    e = top(1.0)
    add("BeakTop", grid(np.array(pts), uv, close_u=True, cap1=V(0, -e[0], e[1]), flip=False), "beak", {"Head": 1.0}, "face")
    # the lower beak, hinged under it
    top = curve([(0, .955, .548), (.3, 1.045, .515), (.6, 1.145, .486), (1, 1.262, .428)])
    low = curve([(0, .965, .395), (.3, 1.06, .355), (.6, 1.16, .352), (1, 1.262, .398)])
    wid = curve([(0, .185), (.3, .150), (.6, .108), (1, .020)])
    pts, uv = [], []
    for q in [0, .16, .34, .52, .70, .86, .97]:
        t, l, w = top(q), low(q), float(wid(q))
        ring = []
        for g in an:
            s_, c_ = np.sin(g), np.cos(g)
            x = w * np.sign(s_) * np.abs(s_) ** .78 * (1.0 + .10 * c_)
            f_ = (c_ * .5 + .5) if c_ < .55 else .775 + (c_ - .55) * -.35     # its upper face hollow
            yz = l + (t - l) * f_
            ring.append(V(x, -yz[0], yz[1]))
        pts.append(ring)
        uv.append([(i / seg, q) for i in range(seg + 1)])
    e = top(1.0)
    add("BeakLow", grid(np.array(pts), uv, close_u=True, cap1=V(0, -e[0], e[1]), flip=False), "jaw", {"Jaw": 1.0}, "face")
    # tongue
    add("Tongue", ball(V(0, -1.06, .425), (.062, .115, .022), rows=5, seg=10), "mouth", {"Jaw": 1.0}, "face")
    # the corner of the mouth: a gold lip run back into the cheek
    path = curve([(0, .140, 1.055, .468), (.35, .178, 1.012, .474), (.7, .204, .972, .485), (1, .220, .936, .501)])(np.linspace(0, 1, 8))
    path = np.stack([path[:, 0], -path[:, 1], path[:, 2]], -1)
    path = onto(lambda p: head_form(p) - .010, path, 4) * smooth(.1, .4, np.linspace(0, 1, 8))[:, None] + path * (1 - smooth(.1, .4, np.linspace(0, 1, 8)))[:, None]
    v = tube(path, np.interp(np.linspace(0, 1, 8), [0, .4, 1], [.034, .027, .010]), seg=7, upward=(0, 0, 1), caps=(path[0], path[-1] + (path[-1] - path[-2]) * .4))
    along = np.concatenate([np.repeat(np.linspace(0, 1, 8), 7), [0, 1]])
    mw = smooth(.25, .85, along)
    add("Lip", v, "lip", {"Head": 1 - mw, "Mouth_L": mw}, "face", both=True)
    # nostrils
    add("Nostril", ball(V(.098, -1.145, .600), (.012, .028, .016), rows=4, seg=8), "dark", {"Head": 1.0}, "face", both=True)

    # ---- the collar and the medallion
    n = 40
    cc, ax, side, fwd = V(0, -.44, -.03), unit(V(0, -.50, .86)), V(1, 0, 0), None
    fwd = unit(np.cross(ax, side))
    ring = []
    for g in np.linspace(0, 2 * np.pi, n, endpoint=False):
        dd = np.cos(g) * side + np.sin(g) * fwd
        ring.append(cc + dd * (float(ray(whole_form, cc[None], dd[None])[0]) + lerp(.030, -.06, float(smooth(.1, .75, np.sin(g) * (1 if fwd[1] > 0 else -1))))))
    ring = np.array(ring)
    v = tube(ring, .030, seg=8, close=True, upward=ax)
    add("Collar", v, "collar", {"Chest": .5, "Body": .5}, "gold")
    f0 = ring[np.argmin(ring[:, 1] - ring[:, 2] * -.6)]
    front = ring[np.argmin(np.abs(ring[:, 0]) + (ring[:, 1] > -.5) * 9)]
    hang = front + V(0, -.028, -.022)
    # (it hangs along the chest: its face forward and a little down)
    face = unit(normal(whole_form, (hang + V(0, 0, -.13))[None])[0] * V(0, 1, 1))
    down = unit(np.cross(V(1, 0, 0), face))
    down = down if down[2] < 0 else -down
    loop = np.array([hang + down * .012 + (np.cos(g) * V(0, 1, 0) * .9 + np.sin(g) * down) * .034 for g in np.linspace(0, 2 * np.pi, 12, endpoint=False)])
    add("MedalLoop", tube(loop, .010, seg=6, close=True, upward=V(1, 0, 0)), "gold", {"Medal": 1.0}, "gold")
    mc = hang + down * .165 + face * .018
    prof = [(.0, .022), (.070, .022), (.082, .030), (.100, .030), (.112, .020), (.112, -.012), (.100, -.020)]
    pts, uv = [], []
    for k, (r_, h_) in enumerate(prof[1:]):
        pts.append([mc + (np.cos(g) * V(1, 0, 0) + np.sin(g) * down) * r_ + face * h_ for g in np.linspace(0, 2 * np.pi, 28, endpoint=False)])
        uv.append([(.5 + .5 * np.cos(2 * np.pi * i / 28) * (r_ / .112 if h_ > -.01 else .98), .5 + .5 * np.sin(2 * np.pi * i / 28) * (r_ / .112 if h_ > -.01 else .98)) for i in range(29)])
    v, f, t = grid(np.array(pts), uv, close_u=True, cap0=mc + face * prof[0][1], cap1=mc - face * .02)
    t = [tuple((.5, .5) if (b in (0.0, 1.0) and len(q) == 3 and i == 2) else (a_, b) for i, (a_, b) in enumerate(q)) for q in t]
    add("Medallion", (v, f, t), "medal", {"Medal": 1.0}, "gold")
    BONES_AT["Medal"] = (hang.copy(), mc.copy())

    # ---- the wings
    for idx, (name, parent, root, ang, length, width) in enumerate(flights()):
        d_ = plane_dir(ang)

        def lay_blade(vfu, root_, ang_, tilt, dip, lift_):
            v, f, t = vfu
            dd = plane_dir(ang_)
            x = np.cross(dd, V(0, 0, 1))
            m = np.stack([x, dd, V(0, 0, 1)], 1)
            m = turn(dd, -tilt) @ m                                        # its outer edge up (roof tiles: each inner one over the next)
            m = turn(np.cross(V(0, 0, 1), dd), dip) @ m                    # its tip down
            return (v @ m.T + root_ + V(0, 0, lift_), f, t)
        prim = name[0] == "P"
        bow = {"P6": -.10, "P5": -.085, "P4": -.07, "P3": -.055, "P2": -.04, "P1": -.03}.get(name, -.02)
        blade_ = blade("flight", length, width, .052, n=9, camber=.050 if prim else .040, bow=bow)
        v, f, t = lay_blade(blade_, root, ang, 11, 0, -.012)
        if prim:
            along = blade_[0][:, 1] / length
            tip = smooth(.36, .66, along)
            w = {name + "_L": 1 - tip, name + "t_L": tip}
        else:
            w = {name + "_L": 1.0}
        isl = f"prim{idx % 3}" if prim else f"sec{idx % 3}"
        add("Fl_" + name, (v, f, t), isl, w, "wing", both=True)
        # its coverts: a long and a short one above, the same below; each half a feather in from its own
        nxt = flights()[idx + 1] if idx + 1 < len(flights()) else None
        mid_r = (root + nxt[2]) * .5 if nxt else root - V(.05, .0, 0)
        mid_a = (ang + nxt[3]) * .5 if nxt else ang + 2
        # (as high as the arm is thick where they grow: over the hand's thin end they lie low)
        n_ = int(name[1:])
        thick_ = lerp(.092, .045, P_AT[PRIMARIES - n_]) if prim else lerp(.118, .092, S_AT[n_ - 1]) if name[0] == "S" else lerp(.150, .118, T_AT[n_ - 1])
        l1, l2 = .36 * thick_ + .005, .62 * thick_
        for side_, sgn in (("U", 1), ("D", -1)):
            c1l = (.50 if prim else .435) * (1.0 - .04 * (idx % 2)) * (1.06 if name in ("P4", "P3") else 1.0)
            c1 = under(blade("covert", c1l, .205, .046, n=5, camber=.030 + .01 * sgn, bow=bow * .4, ring=RING4), sgn)
            add(f"Cv1{side_}_{name}", lay_blade(c1, mid_r + V(0, -.02, 0), mid_a, 10, 3.0 if sgn > 0 else -1.0, sgn * l1), f"cov{(idx + (sgn < 0)) % 4}", {name + "_L": 1.0}, "wing", both=True)
            c2l = (.30 if prim else .285) * (1.0 + .05 * (idx % 2))
            c2 = under(blade("covert", c2l, .195, .042, n=4, camber=.030 + .008 * sgn, ring=RING4), sgn)
            add(f"Cv2{side_}_{name}", lay_blade(c2, root + V(0, .005 if prim else -.02, 0), ang + (4 if prim else 0), 9, 6.0 * sgn, sgn * l2), f"cov{(idx + 2 + (sgn < 0)) % 4}", {name + "_L": 1.0}, "wing", both=True)

    # the arm: three carved sleeves on ball joints, wing-shaped across: a full round leading edge, thin over the feathers' roots
    def sleeve(name, a_, b_, sa, sb, bone, isl, cap_a=1.0, cap_b=1.0, seg=18):
        """sa, sb: (reach forward, reach back, half thickness) at the two joints."""
        ax_ = b_ - a_
        L = np.linalg.norm(ax_)
        ax_ = ax_ / L
        fr = np.cross(V(0, 0, 1), ax_)                    # toward the back
        ga = np.linspace(0, 2 * np.pi, seg, endpoint=False)
        rows_, uv_ = [], []
        st = [(-np.cos(q), np.sin(q)) for q in np.linspace(.28, np.pi / 2, 4)] + [(x, None) for x in (.25, .5, .75)] + [(np.sin(q), np.cos(q)) for q in np.linspace(0, np.pi / 2 - .28, 4)]
        k = 0
        for j, (x, sc) in enumerate(st):
            if sc is None:
                o_, s_, sc = a_ + ax_ * L * x, np.array([lerp(p_, q_, x) for p_, q_ in zip(sa, sb)]), 1.0
            elif j < 4:
                o_, s_ = a_ + ax_ * x * sa[0] * cap_a, np.array(sa)
            else:
                o_, s_ = b_ + ax_ * x * sb[0] * cap_b, np.array(sb)
            c_, z_ = np.cos(ga), np.sin(ga)
            along_ = np.where(c_ < 0, c_ * s_[0], c_ * s_[1]) * sc                       # - forward, + back
            thin = 1 - .62 * np.maximum(c_, 0) ** 1.5
            rows_.append(o_ + fr[None] * along_[:, None] + V(0, 0, 1)[None] * (z_ * s_[2] * thin * sc)[:, None])
            uv_.append([(i / seg, j / (len(st) - 1)) for i in range(seg + 1)])
        v = grid(np.array(rows_), uv_, close_u=True, cap0=a_ - ax_ * sa[0] * cap_a, cap1=b_ + ax_ * sb[0] * cap_b)
        add(name, v, isl, {bone: 1.0}, "wing", both=True)
    s0, s1, s2, s3 = (.165, .24, .150), (.125, .235, .118), (.095, .19, .092), (.045, .09, .045)
    sleeve("ArmUpper", SHOULDER, ELBOW, s0, s1, "Humerus_L", "arm0")
    sleeve("ArmFore", ELBOW, WRIST, s1, s2, "Forearm_L", "arm1")
    sleeve("ArmHand", WRIST, HANDEND, s2, s3, "Hand_L", "arm2", cap_b=1.6)
    ax_ = unit(ELBOW - SHOULDER)
    for i, (x, ang_, L_, W_) in enumerate([(-.10, 0, .36, .27), (.02, 62, .34, .25), (.02, -58, .34, .25), (.42, 22, .34, .22), (.42, -36, .32, .22)]):
        # ang_: round the arm from straight ahead (0) up over its top (90)
        q = np.radians(ang_)
        r_ = lerp(SHOULDER, ELBOW, x)
        up_ = unit(-np.cross(V(0, 0, 1), ax_) * np.cos(q) + V(0, 0, 1) * np.sin(q))
        reach_ = lerp(lerp(s0[0], s1[0], x), lerp(s0[2], s1[2], x), abs(np.sin(q)))
        e_ = blade("scallop", L_, W_, .05, n=5, camber=.02, ring=RING4)
        m = np.stack([np.cross(ax_, up_), ax_, up_], 1)
        m = turn(np.cross(up_, ax_), -4) @ m
        add(f"Shoulder{i}", (e_[0] @ m.T + r_ + up_ * (reach_ - .004), e_[1], e_[2]), f"arm{i % 3}", {"Humerus_L": 1.0}, "wing", both=True)
    # the thumb feather at the wrist, lying along the leading edge
    al = blade("covert", .40, .15, .05, n=6, camber=.0, bow=-.02)
    d0 = plane_dir(-4)
    m = np.stack([np.cross(d0, V(0, 0, 1)), d0, V(0, 0, 1)], 1)
    add("Alula", (al[0] @ (turn(d0, -14) @ m).T + WRIST + V(-.06, -.028, .030), al[1], al[2]), "cov1", {"Hand_L": 1.0}, "wing", both=True)

    # ---- the tail
    for k in range(-3, 4):
        d_ = plane_dir(90 - k * 9.5)
        L_ = .80 - .018 * k * k
        tl = blade("flight", L_, .235, .050, n=8, camber=.045)
        x = np.cross(d_, V(0, 0, 1))
        m = np.stack([x, d_, V(0, 0, 1)], 1)
        tilt = 9 * np.sign(k)
        m = turn(d_, -tilt) @ m
        r_ = V(k * .036, .60, .25 - abs(k) * .006)
        add(f"Tail{k + 4}", (tl[0] @ m.T + r_, tl[1], tl[2]), f"tail{(k + 3) % 3}", {f"TailF{k + 4}": 1.0}, "tail")
    for j, (k, zz, up_) in enumerate([(-1.6, .050, 1), (1.6, .050, 1), (0, .075, 1), (-1.4, -.055, 0), (1.4, -.055, 0), (0, -.075, 0)]):
        d_ = plane_dir(90 - k * 11)
        tl = blade("covert", .42 if up_ else .36, .25, .05, n=6, camber=.045 if up_ else -.03)
        x = np.cross(d_, V(0, 0, 1))
        m = turn(d_, -8 * np.sign(k)) @ np.stack([x, d_, V(0, 0, 1)], 1)
        add(f"TailCv{j}", (tl[0] @ m.T + V(k * .055, .53, .25 + zz), tl[1], tl[2]), f"back{j % 3}", {"Tail": 1.0}, "tail")

    # ---- the legs
    def limb(name, form, a_, b_, isl, bone, n=8, seg=12, over=(.2, .15)):
        ax_ = unit(b_ - a_)
        L = np.linalg.norm(b_ - a_)
        x = unit(np.cross(ax_, V(0, 1, 0)))
        y = np.cross(ax_, x)
        pts, uv = [], []
        ts = np.linspace(-over[0], L + over[1], n)
        for j, t in enumerate(ts):
            o_ = a_ + ax_ * np.clip(t, 0, L)
            row = []
            for g in np.linspace(0, 2 * np.pi, seg, endpoint=False):
                dd = np.cos(g) * x + np.sin(g) * y
                off = (t - np.clip(t, 0, L))
                dd = unit(dd + ax_ * off / .16)
                row.append(o_ + dd * float(ray(form, o_[None], dd[None], far=.6)[0]))
            pts.append(row)
            uv.append([(i / seg, j / (n - 1)) for i in range(seg + 1)])
        e0 = a_ - ax_ * float(ray(form, a_[None], -ax_[None], far=.6)[0])
        e1 = b_ + ax_ * float(ray(form, b_[None], ax_[None], far=.6)[0])
        add(name, grid(np.array(pts), uv, close_u=True, cap0=e0, cap1=e1, flip=True), isl, {bone: 1.0}, "leg", both=True)
    limb("Thigh", thigh_form, V(.31, .13, -.08), V(.34, .20, -.42), "thigh", "Thigh_L")
    limb("Shank", shank_form, V(.34, .20, -.36), V(.35, .21, -.58), "thigh", "Shank_L", n=6, over=(.12, .06))

    def round_leg(form, t, a_, b_, g):
        o_ = lerp(a_, b_, t)
        ax_ = unit(b_ - a_)
        x = V(1, 0, 0)
        y = unit(np.cross(ax_, x))
        dd = np.cos(np.radians(g)) * x + np.sin(np.radians(g)) * y
        return o_ + dd * float(ray(form, o_[None], dd[None], far=.6)[0]), ax_
    for row, (t, L_, W_, n_, off, bone, form, a_, b_) in enumerate([
            (.12, .26, .20, 6, 0, "Thigh_L", thigh_form, V(.31, .13, -.08), V(.34, .20, -.42)),
            (.60, .24, .165, 6, 30, "Thigh_L", thigh_form, V(.31, .13, -.08), V(.34, .20, -.42)),
            (.28, .215, .125, 6, 0, "Shank_L", shank_form, V(.34, .20, -.36), V(.35, .21, -.58))]):
        for i in range(n_):
            p_, ax_ = round_leg(form, t, a_, b_, off + 360 / n_ * i)
            v = lay(form, p_, ax_, length=L_, width=W_, thick=.045, kind="scallop", n=5, lift0=-.010, lift1=.022)
            add(f"Trouser{row}_{i}", v[:3], f"chest{(i + row) % 4}", {bone: 1.0}, "leg", both=True)
    # the gold leg: a shin with two rings, the ankle, the toes
    add("Shin", tube(np.array([V(.349, .209, z) for z in (-.50, -.56, -.61, -.645)]), np.array([.070, .066, .064, .066]), seg=12, upward=V(0, 1, 0), uv1=.4), "gold", {"Shank_L": 1.0}, "gold", both=True)
    for z, r_ in ((-.575, .080), (-.625, .082)):
        a_ = np.linspace(0, 2 * np.pi, 16, endpoint=False)
        add(f"Ring{int(-z * 1000)}", tube(np.stack([.349 + np.cos(a_) * (r_ - .016), .209 + np.sin(a_) * (r_ - .016), np.full(16, z)], -1), .020, seg=6, close=True, upward=V(0, 0, 1)), "gold", {"Shank_L": 1.0}, "gold", both=True)
    add("Ankle", ball(V(.35, .21, -.665), (.078, .078, .066), rows=6, seg=12), "gold", {"Foot_L": 1.0}, "gold", both=True)
    add("Instep", ball(FOOT + V(0, .0, .015), (.108, .118, .078), rows=7, seg=14), "gold", {"Foot_L": 1.0}, "gold", both=True)
    for i, (yaw, ln) in enumerate(TOES):
        d_ = turn(V(0, 0, 1), yaw) @ V(0, -1, 0)
        r0 = FOOT + d_ * .05
        k1 = FOOT + d_ * .215 * (ln if ln < 1 else 1) + V(0, 0, -.012)
        # two rounded joints like armour plates, then the claw
        p1 = np.array([lerp(r0, k1, s_) + V(0, 0, .016 * np.sin(np.pi * s_)) for s_ in (-.1, .15, .5, .85, 1.08)])
        add(f"ToeA{i}", tube(p1, np.array([.050, .064, .067, .062, .046]), seg=10, squash=.92, caps=(p1[0] - d_ * .02, p1[-1] + d_ * .02), uv0=.45, uv1=.75), "gold", {f"Toe{i + 1}_L": 1.0}, "gold", both=True)
        k2 = k1 + d_ * .105 * ln + V(0, 0, -.020)
        p2 = np.array([lerp(k1, k2, s_) + V(0, 0, .010 * np.sin(np.pi * s_)) for s_ in (-.12, .2, .6, 1.0, 1.2)])
        add(f"ToeB{i}", tube(p2, np.array([.044, .058, .058, .050, .034]), seg=10, squash=.92, caps=(p2[0] - d_ * .015, p2[-1] + d_ * .015), uv0=.45, uv1=.75), "gold", {f"Claw{i + 1}_L": 1.0}, "gold", both=True)
        cl = curve([(0, 0, .008), (.3, .050, .004), (.6, .095, -.018), (.85, .118, -.046), (1, .122, -.068)])(np.linspace(0, 1, 7))
        p3 = np.array([k2 + d_ * (q[0] + .012) + V(0, 0, q[1]) for q in cl])
        add(f"Claw{i}", tube(p3, np.array([.036, .037, .033, .026, .018, .010, .004]), seg=8, caps=(p3[0] - d_ * .02, p3[-1] + V(0, 0, -.006)), uv0=.78, uv1=1.0), "gold", {f"Claw{i + 1}_L": 1.0}, "gold", both=True)
    return parts


BONES_AT = {}
LID_REST = {"LidUp": 40.0, "LidLo": -62.0}          # degrees from shut to the rest pose, about the lids' hinge


def all_bones():
    b = bones()
    for k, (h, t) in BONES_AT.items():
        b[k] = (h, t, b[k][2])
    return b


if __name__ == "__main__":
    ps = build()
    tri = sum(sum(len(q) - 2 for q in p.f) for p in ps)
    print("parts", len(ps), "vertices", sum(len(p.v) for p in ps), "triangles", tri, "bones", len(all_bones()))
    by = {}
    for p in ps:
        by[p.group] = by.get(p.group, 0) + sum(len(q) - 2 for q in p.f)
    print(by)

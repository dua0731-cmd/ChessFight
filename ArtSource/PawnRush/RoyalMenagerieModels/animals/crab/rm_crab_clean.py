"""rm_crab_clean.py - the crab's skin drawn anew, clean up close (R1121, 12-26, the user: "호랑이 게 기린 모델링을 좀더
깔끔하게 다듬어줘").

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_crab_clean.py
        -- [--out=<folder>]          (default: next_1226/Assets/Resources/RoyalMenagerie/Animals)

The crab in the game was Tripo's 93,000 triangles collapsed to 10,000: every colour border ran along whatever edges the
collapse had left (torn bands, a saw-toothed pupil, spikes at the fingers' roots). Its colours are material slots, not a
texture, so a border can only be as clean as the edges under it. So the skin is laid afresh over the same crab: the shape
is measured on Crab_high (rm_anim_crab.blend) by rays from inside each part, smoothed, and drawn with rings that lie ON
the colour borders. Nothing else changes: bones, bind pose, clips and materials are the game file's own, byte for byte -
only the mesh inside RM_A_Crab.fbx is exchanged (rm_crab_fbx.py), and the far copy (LOD1) is the same drawing with fewer
rings, not a collapse of it.

The parts, each closed in itself and pushed a little into its neighbour, as the sheet RM_N06_crab.png shows them:
  legs     a cream coxa out of the body, three orange segments with rolled ends, narrower cream bands between, a cream foot
  claws    the same down to the wrist, an orange palm that ends in a rolled lip, two cream fingers coming out of it
  shell    a dome over a rim of even scallops with an even cream border; the notches the eyes stand in; the front lip
  face     a sweep across, its rows bent along the smile
  belly    long plates with grooves between; the two front ones are the mouth plates (their own bones)
  eyes     cream stalk and ball, a black pupil with a small highlight, a hood in the shell's colour (the sheet's)
Weights follow the rig's own rule: a hard part hangs on one bone, a joint's band goes from one bone to the next over the
joint's half-width (crab_joints.json), a foot's last 22 % on its tip.
"""
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
REPO = os.path.normpath(os.path.join(HERE, "..", "..", "..", "..", ".."))
BLEND = os.path.join(HERE, "rm_anim_crab.blend")
JOINTS = os.path.join(HERE, "crab_joints.json")
GAME = os.path.join(REPO, "Assets", "Resources", "RoyalMenagerie", "Animals")
OPT = {}
for _a in sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []:
    _k, _, _v = _a.lstrip("-").partition("=")
    OPT[_k] = _v or True
OUT = OPT.get("out") or os.path.join(HERE, "next_1226", "Assets", "Resources", "RoyalMenagerie", "Animals")

SHELL, CREAM, EYE, PUPIL, MOUTH = range(5)      # the game file's material slots, in their order
HOOD = SHELL                                    # the eyes' hoods: the sheet has them orange (EYE: white as before 12-26)

# how finely each part is drawn: the near crab, and the far one (LOD1)
NEAR = dict(leg=12, claw=16, palm=22, palm_n=7, finger=14, finger_n=8, lobe=5, eye=16, pupil=20, fine=True)
FAR = dict(leg=8, claw=12, palm=16, palm_n=4, finger=10, finger_n=6, lobe=3, eye=10, pupil=12, fine=False)

LEG_PIECES = {("leg1", "l"): [[39], [43], [30], [63]], ("leg2", "l"): [[14], [21], [27], [62]],
              ("leg3", "l"): [[6], [34], [45], [65, 88]], ("leg4", "l"): [[8], [108], [15], [115]],
              ("leg1", "r"): [[18], [44], [57], [58]], ("leg2", "r"): [[9], [20], [26], [64]],
              ("leg3", "r"): [[40], [22], [46], [52]], ("leg4", "r"): [[50], [42], [35], [61]]}
BANDS = {("leg1", "l"): [], ("leg2", "l"): [78, 77], ("leg3", "l"): [90, 91, 69], ("leg4", "l"): [], ("leg1", "r"): [73, 71],
         ("leg2", "r"): [76], ("leg3", "r"): [75, 72], ("leg4", "r"): []}
CLAW_PIECES = {"l": dict(merus=19, band=29, palm=2, low=10, up=13), "r": dict(merus=17, band=47, palm=3, low=4, up=12)}


def unit(x):
    x = np.asarray(x, float)
    return x / np.linalg.norm(x)


def smooth(x):
    x = np.clip(x, 0.0, 1.0)
    return x * x * (3 - 2 * x)


# ------------------------------------------------------------------------------------------------ the measured crab

class High:
    def __init__(self):
        with bpy.data.libraries.load(BLEND) as (src, dst):
            dst.objects = ["Crab_high"]
        me = dst.objects[0].data
        self.v = np.array([x.co[:] for x in me.vertices])
        self.f = np.array([p.vertices[:] for p in me.polygons])
        self.p = np.array([a.value for a in me.attributes["piece"].data])
        self._b = {}

    def bvh(self, pieces):
        k = tuple(sorted(pieces))
        if k not in self._b:
            on = np.isin(self.p, k)
            self._b[k] = (BVHTree.FromPolygons([Vector(x) for x in self.v], [tuple(x) for x in self.f[on].tolist()]), self.p[on])
        return self._b[k]

    def points(self, *pieces):
        return self.v[np.unique(self.f[np.isin(self.p, pieces)])]

    def out(self, pieces, o, d, far=1.0):
        """From inside out: how far the skin is from o along d (nan: nothing there)."""
        h = self.bvh(pieces)[0].ray_cast(Vector(o), Vector(d), far)
        return h[3] if h[0] else np.nan

    def into(self, pieces, o, d, far=0.6):
        """From outside in: the outermost skin's distance from o along d, and the piece it is of."""
        b, p = self.bvh(pieces)
        h = b.ray_cast(Vector(np.asarray(o) + np.asarray(d) * far), Vector(-np.asarray(d)), far)
        return (far - h[3], int(p[h[2]])) if h[0] else (np.nan, -1)


H = None
J = None


# ------------------------------------------------------------------------------------------------ the new skin

class Skin:
    """Parts gathered: vertices, triangles, a slot for each triangle, weights by bone name, corner normals by part."""

    def __init__(self):
        self.v, self.f, self.m, self.w, self.part = [], [], [], [], []
        self.names = []

    def add(self, name, v, f, m, w):
        """v (n, 3), f triangles (k, 3), m a slot for each triangle, w a {bone: weight} for each vertex. Vertices of one place
        are made one, so that the light runs on over them."""
        v, f, m = np.asarray(v, float), np.asarray(f, int), np.asarray(m, int)
        at = {}
        one = np.array([at.setdefault(tuple(np.round(p * 1e5).astype(int)), i) for i, p in enumerate(v)])
        f = one[f]
        n = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
        keep = np.linalg.norm(n, axis=1) > 1e-9
        f, m, n = f[keep], m[keep], n[keep]
        base = len(self.v)
        self.v += v.tolist()
        self.f += (f + base).tolist()
        self.m += m.tolist()
        self.w += w
        self.part += [len(self.names)] * len(f)
        self.names.append((name, len(f)))

    def arrays(self):
        """Unused vertices dropped; normals smooth over each part (weighted by the corner's angle)."""
        v, f, m = np.array(self.v), np.array(self.f), np.array(self.m)
        used = np.unique(f)
        back = np.full(len(v), -1)
        back[used] = np.arange(len(used))
        v, f, w = v[used], back[f], [self.w[i] for i in used]
        a, b, c = v[f[:, 0]], v[f[:, 1]], v[f[:, 2]]
        fn = np.cross(b - a, c - a)
        fn /= np.maximum(np.linalg.norm(fn, axis=1), 1e-12)[:, None]
        n = np.zeros_like(v)
        for i, (p, q, r) in enumerate(((a, b, c), (b, c, a), (c, a, b))):
            x, y = q - p, r - p
            ang = np.arccos(np.clip((x * y).sum(1) / np.maximum(np.linalg.norm(x, axis=1) * np.linalg.norm(y, axis=1), 1e-12), -1, 1))
            np.add.at(n, f[:, i], fn * ang[:, None])
        n /= np.maximum(np.linalg.norm(n, axis=1), 1e-12)[:, None]
        return v, f, m, w, n


def quads(A, B, v, slot, F, M, closed=True):
    """The strip between two rows of vertex numbers of one length, each quad cut along its shorter way."""
    k = len(A)
    for i in range(k if closed else k - 1):
        j = (i + 1) % k
        a, b, c, d = A[i], A[j], B[j], B[i]
        s = slot[i] if hasattr(slot, "__len__") else slot
        if np.linalg.norm(v[a] - v[c]) <= np.linalg.norm(v[b] - v[d]): F += [(a, b, c), (a, c, d)]
        else: F += [(a, b, d), (b, c, d)]
        M += [s, s]


def tube(rings, slots, weights, start=None, end=None):
    """Rings (n, S, 3) joined up, a slot for each band; start / end: (point, slot, weight) closes that end with a fan."""
    v = [p for r in rings for p in r]
    w = [x for r, ws in zip(rings, weights) for x in (ws if isinstance(ws, list) else [ws] * len(r))]
    S, F, M = len(rings[0]), [], []
    rows = [list(range(i * S, i * S + S)) for i in range(len(rings))]
    va = np.array(v)
    for i in range(len(rings) - 1): quads(rows[i], rows[i + 1], va, slots[i], F, M)
    for at, row, flip in ((start, rows[0], True), (end, rows[-1], False)):
        if at is None: continue
        v.append(np.asarray(at[0], float))
        w.append(at[2])
        c = len(v) - 1
        for i in range(S):
            a, b = row[i], row[(i + 1) % S]
            F.append((b, a, c) if flip else (a, b, c))
            M.append(at[1])
    return np.array(v), F, M, w


def stitch(A, ta, B, tb, F):
    """Two closed rows of different lengths, by their places ta, tb (0..1 round, rising) joined with triangles."""
    i, j, na, nb = 0, 0, len(A), len(B)
    ta, tb = list(ta) + [ta[0] + 1], list(tb) + [tb[0] + 1]
    while i < na or j < nb:
        if j >= nb or (i < na and ta[i + 1] <= tb[j + 1]):
            F.append((A[i % na], A[(i + 1) % na], B[j % nb]))
            i += 1
        else:
            F.append((A[i % na], B[(j + 1) % nb], B[j % nb]))
            j += 1


def rise(joint, p):
    """A joint's own rule: how much of the bone after it a point carries (0 .. 1 over the band's half-widths)."""
    j = J[joint]
    return float(smooth(((np.asarray(p) - np.array(j["c"])) @ np.array(j["n"]) + j["h"]) / (2 * j["h"])))


def between(joint, p):
    t = rise(joint, p)
    w = {J[joint]["parent"]: 1 - t, joint: t}
    return {b: x for b, x in w.items() if x > 1e-4}


# ------------------------------------------------------------------------------------------------ a limb's sections

def hermite(c0, n0, c1, n1, t):
    L = np.linalg.norm(np.asarray(c1) - c0)
    a, b, c, d = 2 * t ** 3 - 3 * t ** 2 + 1, t ** 3 - 2 * t ** 2 + t, -2 * t ** 3 + 3 * t ** 2, t ** 3 - t ** 2
    q = a * c0 + b * L * n0 + c * c1 + d * L * n1
    g = (6 * t * t - 6 * t) * c0 + (3 * t * t - 4 * t + 1) * L * n0 + (-6 * t * t + 6 * t) * c1 + (3 * t * t - 2 * t) * L * n1
    return q, unit(g)


def frame(g, ax):
    """The section's own directions: e1 along the limb's hinge, e2 square to it and to the way g."""
    e1 = unit(ax - g * (g @ ax))
    return e1, np.cross(g, e1)


def section(pieces, c, g, ax, rounds=3, N=40, far=0.3):
    """The skin's outline round c in the plane square to g: its middle (along e1, e2) and the ellipse through it
    (mean radius, cos 2a, sin 2a). Ripples of the pieces' seams are left out by the fit."""
    e1, e2 = frame(g, ax)
    a = np.arange(N) * 2 * np.pi / N
    o = np.zeros(2)
    for _ in range(rounds):
        p = c + e1 * o[0] + e2 * o[1]
        r = np.array([H.out(pieces, p, e1 * math.cos(x) + e2 * math.sin(x), far) for x in a])
        on = np.isfinite(r)
        if on.sum() < N * 0.6: return None
        A = np.stack([np.ones(N), np.cos(a), np.sin(a), np.cos(2 * a), np.sin(2 * a)], 1)
        x = np.linalg.lstsq(A[on], r[on], rcond=None)[0]
        for _ in range(4):                                    # robust: a seam's groove or a burr weighs little
            res = np.abs(A @ x - r)
            wt = 1 / (1 + (np.where(on, res, 0) / 0.004) ** 2) * on
            x = np.linalg.lstsq(A * wt[:, None], np.where(on, r, 0) * wt, rcond=None)[0]
        o = o + x[1:3]
    return np.array([o[0], o[1], x[0], x[3], x[4]])


def ring(c, g, ax, s, S, scale=1.0, grow=0.0):
    e1, e2 = frame(g, ax)
    a = np.arange(S) * 2 * np.pi / S
    r = (s[2] + s[3] * np.cos(2 * a) + s[4] * np.sin(2 * a)) * scale + grow
    return c + e1 * s[0] + e2 * s[1] + np.outer(np.cos(a) * r, e1) + np.outer(np.sin(a) * r, e2)


class Segment:
    """One stiff segment between two joints: its curved middle line, and its outline along it, a cubic through sections
    measured clear of the seams. Under the bands at its ends (x0, x1) the outline holds, and the bands take it from there, so
    that the ends sit one in the other."""

    def __init__(self, pieces, j0, j1, ax, spots=(0.0, 0.12, 0.25, 0.4, 0.5, 0.6, 0.75, 0.88, 1.0)):
        self.c0, self.n0, self.c1, self.n1, self.ax = np.array(j0["c"]), unit(j0["n"]), np.array(j1["c"]), unit(j1["n"]), ax
        self.L = np.linalg.norm(self.c1 - self.c0)
        self.a, self.b = (j0["h"] + 0.014) / self.L, 1 - (j1["h"] + 0.014) / self.L
        T, X = [], []
        for t in spots:
            c, g = self.line(self.a + (self.b - self.a) * t)
            s = section(pieces, c, g, ax)
            if s is not None and np.hypot(s[0], s[1]) < 0.06:
                T.append(t)
                X.append(s)
        T, X = np.array(T), np.array(X)
        w = np.ones(len(T))
        for _ in range(6):                                                         # a section across a burr weighs little
            self.fit = np.polyfit(T, X, 3, w=np.sqrt(w))
            off = np.abs(np.array([np.polyval(self.fit[:, k], T) for k in range(5)]).T - X)[:, :3].max(1)
            w = 1 / (1 + (off / 0.004) ** 2)
        self.x0, self.x1 = self.values(0), self.values(1)

    def line(self, t):
        return hermite(self.c0, self.n0, self.c1, self.n1, t)

    def values(self, t):
        t = min(max((t - self.a) / (self.b - self.a), 0.0), 1.0)
        return np.array([np.polyval(self.fit[:, k], t) for k in range(5)])

    def ring(self, t, S, scale=1.0, over=None):
        c, g = self.line(t)
        return ring(c, g, self.ax, self.values(t) if over is None else over, S, scale)


BAND = 0.90                 # a cream band against the orange segments beside it
LIP = ((-0.001, 0.82), (0.0, 0.955), (0.009, 1.0))       # an orange segment's end: a flat step the band comes out of, then rounded


def hard_part(skin, name, seg, bone, h0, h1, S, mid, slot=SHELL, lip=LIP):
    """An orange segment from h0 past its first joint to h1 before its second, both ends rolled in under the bands."""
    a, b = h0 / seg.L, 1 - h1 / seg.L
    T = [(a + d / seg.L, k) for d, k in lip] + [(a + lip[-1][0] / seg.L + (b - a - 2 * lip[-1][0] / seg.L) * (i + 1) / (mid + 1), 1.0) for i in range(mid)] \
        + [(b - d / seg.L, k) for d, k in reversed(lip)]
    rings = [seg.ring(t, S, k) for t, k in T]
    v, F, M, w = tube(rings, [slot] * (len(rings) - 1), [{bone: 1.0}] * len(rings))
    skin.add(name, v, F, M, w)


def band_part(skin, name, joint, s0, s1, S, n=3, over=0.012):
    """The cream band at a joint: from inside the segment before to inside the one after."""
    j = J[joint]
    c, g, h = np.array(j["c"]), unit(j["n"]), j["h"]
    rings, W = [], []
    for u in np.linspace(-1, 1, n):
        d = u * (h + over)
        q, k = (s0.line(1 + d / s0.L) if d < 0 else s1.line(d / s1.L))
        rings.append(ring(q, k, s0.ax, s0.x1 * (0.5 - u / 2) + s1.x0 * (0.5 + u / 2), S, BAND))
        W.append([between(joint, c + g * d)] * S)
    v, F, M, w = tube(rings, [CREAM] * (n - 1), W)
    skin.add(name, v, F, M, w)


def legs(skin, q):
    S = q["leg"]
    for (limb, side), pieces in LEG_PIECES.items():
        names = ["%s_%s_%s" % (limb, s, side) for s in ("merus", "carpus", "propodus", "dactyl")]
        j = [J[n] for n in names]
        c0 = np.array(j[0]["c"])
        foot = H.points(*pieces[3])
        P = foot[np.argmax(np.linalg.norm(foot - np.array(j[3]["c"]), axis=1))]        # the rig's own tip (rm_anim_crab.py)
        d = P - c0
        d[2] = 0
        ax = np.cross(unit(d), [0, 0, 1.0])
        every = [p for x in pieces for p in x] + BANDS[(limb, side)]
        seg = [Segment(every, j[i], j[i + 1], ax) for i in range(3)]
        # the coxa: out of the body to the first joint, blending over it into the merus
        x0, h = seg[0].x0, j[0]["h"]
        n0 = unit(j[0]["n"])
        rings, W = [], []
        for d, k in ((-0.23, 0.96), (-h, 0.99), (h + 0.012, BAND)):
            c, g = (c0 + n0 * d, n0) if d < 0 else seg[0].line(d / seg[0].L)
            rings.append(ring(c, g, ax, x0, S, k))
            W.append([between(names[0], c0 + n0 * d)] * S)
        v, F, M, w = tube(rings, [CREAM] * 2, W)
        skin.add("%s coxa %s" % (limb, side), v, F, M, w)
        for i in range(3):
            hard_part(skin, "%s %s" % (names[i], "hard"), seg[i], names[i], j[i]["h"], j[i + 1]["h"], S, int(q["fine"]))
        for i in (1, 2): band_part(skin, names[i] + " band", names[i], seg[i - 1], seg[i], S)
        legs_foot(skin, names[3], seg[2], j[3], foot, P, ax, S, every, q)


def legs_foot(skin, name, seg, j, foot, P, ax, S, pieces, q):
    """The cream foot: out of the last orange segment, its flat sole where it was."""
    c0, n0, h = np.array(j["c"]), unit(j["n"]), j["h"]
    z0 = foot[:, 2].min()
    low = foot[foot[:, 2] < z0 + 0.02]
    sole = np.array([(low[:, 0].min() + low[:, 0].max()) / 2, (low[:, 1].min() + low[:, 1].max()) / 2, z0])
    down = np.array([0, 0, -1.0])
    L = np.linalg.norm(sole - c0)
    spots, X = (0.35, 0.45, 0.55, 0.65, 0.75, 0.85, 0.90), []
    for t in spots:
        c, g = hermite(c0, n0, sole, down, t)
        s = section(pieces, c, g, ax)
        X.append(s if s is not None else [np.nan] * 5)
    X = np.array(X)
    on = np.isfinite(X[:, 0])
    fit = np.polyfit(np.array(spots)[on], X[on], 3 if on.sum() > 5 else 2)
    val = lambda t: np.array([np.polyval(fit[:, k], t) for k in range(5)])
    x1 = seg.x1
    tip, tipl = "%s_tip_%s" % (name.split("_")[0], name[-1]), np.linalg.norm(P - c0) * 0.22
    rings, W = [], []
    spec = [(-(h + 0.012) / L, x1, BAND), (h / L, x1 * 0.5 + val(0.35) * 0.5, 0.97)]
    spec += [(t, val(t), 1.0) for t in ((0.36, 0.58, 0.76, 0.89) if q["fine"] else (0.40, 0.66, 0.87))]
    for t, x, k in spec:
        c, g = hermite(c0, n0, sole, down, t) if t > 0 else seg.line(1 + t * L / seg.L)
        rings.append(ring(c, g, ax, x, S, k))
        own = {name: 1.0} if np.linalg.norm(c - P) > tipl else {tip: 1.0}
        W.append([between(name, c)] * S if t < 0.35 else [own] * S)
    x = val(0.90)
    for up, k in ((0.010, 0.99), (0.0, 0.86)):                                   # the sole's rounded edge, flat on the ground
        rings.append(ring(sole + np.array([0, 0, up]), down, ax, x, S, k))
        W.append([{tip: 1.0}] * S)
    e1, e2 = frame(down, ax)
    v, F, M, w = tube(rings, [CREAM] * (len(rings) - 1), W, end=(sole + e1 * x[0] + e2 * x[1], CREAM, {tip: 1.0}))
    skin.add(name + " foot", v, F, M, w)


# ------------------------------------------------------------------------------------------------ the claws

def claws(skin, q):
    for side, k in CLAW_PIECES.items():
        mer, pro, dac = ("claw_%s_%s" % (s, side) for s in ("merus", "propodus", "dactyl"))
        jm, jp, jd = J[mer], J[pro], J[dac]
        S = q["claw"]
        up_f, low_f = H.points(k["up"]), H.points(k["low"])
        cd = np.array(jd["c"])
        tip_u = up_f[np.argmax(np.linalg.norm(up_f - cd, axis=1))]
        tip_l = low_f[np.argmax(np.linalg.norm(low_f - cd, axis=1))]
        ax = unit(np.cross(tip_u - cd, tip_l - cd))                              # the fingers' hinge, as the rig has it
        up = np.array([0, 0, 1.0])
        seg = Segment([k["merus"], k["band"]], jm, jp, up)
        x0, h, c0, n0 = seg.x0, jm["h"], np.array(jm["c"]), unit(jm["n"])
        rings, W = [], []
        for d, s in ((-0.18, 0.97), (-h, 0.99), (h + 0.012, BAND)):
            c, g = (c0 + n0 * d, n0) if d < 0 else seg.line(d / seg.L)
            rings.append(ring(c, g, seg.ax, x0, S, s))
            W.append([between(mer, c0 + n0 * d)] * S)
        v, F, M, w = tube(rings, [CREAM] * 2, W)
        skin.add("claw coxa " + side, v, F, M, w)
        hard_part(skin, mer, seg, mer, h, jp["h"], S, int(q["fine"]), lip=((-0.001, 0.82), (0.0, 0.955), (0.012, 1.0)))
        palm = Palm(k, jp, jd, side)
        # the wrist's band, between the two outlines it joins
        S2 = q["palm"]
        rings, W = [], []
        a = np.arange(S2) * 2 * np.pi / S2
        before = palm.as_ring(seg, a)
        for u in np.linspace(-1, 1, 4):
            d = u * (jp["h"] + 0.014)
            c, g = (seg.line(1 + d / seg.L) if d < 0 else palm.line(d / palm.L))
            r = (before * (0.5 - u / 2) + palm.radius(palm.start, a) * (0.5 + u / 2)) * 0.91
            rings.append(palm.around(c, g, a, r))
            W.append([between(pro, np.array(jp["c"]) + unit(jp["n"]) * d)] * S2)
        v, F, M, w = tube(rings, [CREAM] * 3, W)
        skin.add("claw wrist " + side, v, F, M, w)
        palm.draw(skin, "claw palm " + side, a, q["palm_n"], pro)
        Finger(k["up"], cd, unit(jd["n"]), tip_u, ax, 0.07).draw(skin, "claw finger up " + side, q, dac)
        root = palm.low_root
        Finger(k["low"], root, unit(jd["n"]), tip_l, ax, 0.05).draw(skin, "claw finger low " + side, q, pro, TEETH)


class Palm:
    """The palm's skin by its way along (0 the wrist .. the lip) and round (0 up): the radius from a curved middle line,
    smoothed; its end E(a) is where Tripo's palm piece stops being the outermost one (the fingers begin)."""

    def __init__(self, k, jp, jd, side):
        self.c0, self.n0 = np.array(jp["c"]), unit(jp["n"])
        cj, self.n1 = np.array(jd["c"]), unit(jd["n"])
        seam = np.intersect1d(np.unique(H.f[H.p == k["palm"]]), np.unique(H.f[H.p == k["low"]]))
        self.low_root = H.v[seam].mean(0)
        self.c1 = (cj + self.low_root) / 2
        self.L = np.linalg.norm(self.c1 - self.c0) * 1.05
        T, A = np.linspace(0.10, 1.2, 111), np.arange(96) * 2 * np.pi / 96
        rad, own = np.full((len(T), len(A)), np.nan), np.zeros((len(T), len(A)), int)
        pieces = [k["palm"], k["low"], k["up"], k["band"]]
        for i, t in enumerate(T):
            c, g = self.line(t)
            e1, e2 = self.sides(g)
            for m, a in enumerate(A): rad[i, m], own[i, m] = H.into(pieces, c, e2 * math.cos(a) + e1 * math.sin(a), 0.5)
        end = np.zeros(len(A))
        for m in range(len(A)):
            on = np.where((own[:, m] == k["palm"]) & (T > 0.5))[0]
            end[m] = T[on[-1]]
        self.end = self.fourier(A, end, 5)
        first = [T[np.where(own[:, m] == k["palm"])[0][0]] for m in range(len(A))]
        self.start = jp["h"] / self.L
        # radius: a smooth surface in (share of the way, angle): cubic along, Fourier round; only the palm's own skin
        X, Y, Wt = [], [], []
        for m, a in enumerate(A):
            for i, t in enumerate(T):
                if own[i, m] != k["palm"] or t < first[m] + 0.04 or t > self.end(a) - 0.03: continue
                X.append(self.basis((t - self.start) / (self.end(a) - self.start), a))
                Y.append(rad[i, m])
        X, Y = np.array(X), np.array(Y)
        w = np.ones(len(Y))
        for _ in range(5):
            self.x = np.linalg.lstsq(X * w[:, None], Y * w, rcond=None)[0]
            w = 1 / (1 + ((X @ self.x - Y) / 0.006) ** 2)
        log("palm %s: fitted to %.1f mm (mean), %.1f mm (95 %%)" % (side, 1e3 * np.abs(X @ self.x - Y).mean(), 1e3 * np.percentile(np.abs(X @ self.x - Y), 95)))

    @staticmethod
    def basis(u, a):
        t = [1.0] + [f(n * a) for n in range(1, 6) for f in (math.cos, math.sin)]
        return np.outer([1, u, u * u, u ** 3, u ** 4], t).ravel()

    @staticmethod
    def fourier(A, y, n):
        X = np.stack([np.ones(len(A))] + [f(k * A) for k in range(1, n + 1) for f in (np.cos, np.sin)], 1)
        x = np.linalg.lstsq(X, y, rcond=None)[0]
        return lambda a: float(x[0] + sum(x[2 * k - 1] * math.cos(k * a) + x[2 * k] * math.sin(k * a) for k in range(1, n + 1)))

    def line(self, t):
        if t > 1: return self.c1 + (t - 1) * self.L * self.n1, self.n1
        L = self.L
        a, b, c, d = 2 * t ** 3 - 3 * t ** 2 + 1, t ** 3 - 2 * t ** 2 + t, -2 * t ** 3 + 3 * t ** 2, t ** 3 - t ** 2
        g = (6 * t * t - 6 * t) * self.c0 + (3 * t * t - 4 * t + 1) * L * self.n0 + (6 * t - 6 * t * t) * self.c1 + (3 * t * t - 2 * t) * L * self.n1
        return a * self.c0 + b * L * self.n0 + c * self.c1 + d * L * self.n1, unit(g)

    @staticmethod
    def sides(g):
        e2 = unit(np.array([0, 0, 1.0]) - g * g[2])
        return np.cross(e2, g), e2

    def around(self, c, g, a, r):
        e1, e2 = self.sides(g)
        return c + np.outer(np.cos(a) * r, e2) + np.outer(np.sin(a) * r, e1)

    def share(self, t, a):
        return (t - self.start) / (self.end(a) - self.start)

    def radius(self, t, A):
        return np.array([self.basis(self.share(t, a), a) @ self.x for a in A])

    def as_ring(self, seg, A):
        """The merus' end outline, by this palm's angles."""
        c, g = seg.line(1.0)
        pts = seg.ring(1.0, 72)
        e1, e2 = self.sides(g)
        x, y = (pts - c) @ e2, (pts - c) @ e1
        an = np.mod(np.arctan2(y, x), 2 * np.pi)
        o = np.argsort(an)
        return np.interp(A, an[o], np.hypot(x, y)[o], period=2 * np.pi)

    def place(self, u, k, grow, A, back=0.0):
        """The ring a share u of the way to the lip (each angle to its own end), its radius times k plus grow."""
        out = []
        for a in A:
            c, g = self.line(self.start + u * (self.end(a) - self.start) - back / self.L)
            e1, e2 = self.sides(g)
            r = self.basis(min(u, 1.0), a) @ self.x * k + grow
            out.append(c + (e2 * math.cos(a) + e1 * math.sin(a)) * r)
        return np.array(out)

    def draw(self, skin, name, A, n, bone):
        own = {bone: 1.0}
        rings = [self.place(-0.003, 0.84, 0, A), self.place(0, 0.96, 0, A), self.place(0.035, 1.0, 0, A)]
        rings += [self.place(u, 1.0, 0, A) for u in np.linspace(0.035, 0.955, n + 1)[1:]]
        # the lip: a little proud, rolled over the fingers' roots, then the dark hollow they come out of
        rings += [self.place(0.985, 1.0, -0.001, A), self.place(1.0, 1.0, -0.008, A), self.place(1.0, 1.0, -0.017, A, 0.005),
                  self.place(1.0, 0.84, -0.014, A, 0.024)]
        c = self.place(1.0, 0.0, 0.0, A, 0.034).mean(0)
        v, F, M, w = tube(rings, [SHELL] * (len(rings) - 1), [own] * len(rings), end=(c, SHELL, own))
        skin.add(name, v, F, M, w)


TEETH = (0.08, 0.22, 0.38, 0.51, 0.62, 0.70, 0.80, 0.87)      # the low finger's three teeth: a ring on each crest and in each valley


class Finger:
    """A finger from its root to its tip: a middle line laid through its sections, outlines close to the measured ones (the
    grip table and BeachCrab's catch know these faces), a rounded tip."""
    N = 28

    def __init__(self, piece, root, n0, tip, ax, deep):
        self.ax, self.deep = ax, deep
        P = [piece]
        end = unit(tip - root)
        # the middle line: sections square to it, their middles, and again
        A = np.arange(self.N) * 2 * np.pi / self.N
        line = np.array([root + (tip - root) * t for t in np.linspace(0, 1, 13)])
        for it in range(4):
            new = [line[0]]
            for i in range(1, 12):
                g = unit(line[min(i + 1, 12)] - line[i - 1])
                e1, e2 = frame(g, ax)
                r = np.array([H.out(P, line[i], e1 * math.cos(a) + e2 * math.sin(a), 0.3) for a in A])
                if np.isfinite(r).mean() < 0.7:
                    new.append(line[i])
                    continue
                r = np.where(np.isfinite(r), r, np.nanmedian(r))
                pts = np.outer(np.cos(A) * r, e1) + np.outer(np.sin(A) * r, e2)
                o = (pts.max(0) + pts.min(0)) / 2 * 0 + np.average(pts, axis=0, weights=np.linalg.norm(np.roll(pts, -1, 0) - np.roll(pts, 1, 0), axis=1))
                new.append(line[i] + o * 0.8)
            new.append(tip)
            new = np.array(new)
            t = np.linspace(0, 1, 13)
            w = np.array([3.0] + [1.0] * 11 + [3.0])
            fit = np.polyfit(t[:12], new[:12], 3, w=w[:12])
            line = np.array([[np.polyval(fit[:, k], x) for k in range(3)] for x in t])
        self.fit = fit
        self.piece = P
        # where the tip's round end begins: its half-thickness before the end
        g = self.way(1.0)
        reach = max((q - self.at(0.8)) @ g for q in H.points(piece))
        self.last = 0.86
        T = np.linspace(0.12, 0.90, 27)
        R = np.array([self.measure(t, A) for t in T])
        # along: a curve of the fourth degree through each angle's radii (the low finger's teeth are laid on after)
        self.A = A
        self.along = np.array([np.polyfit(T, R[:, m], 4) for m in range(self.N)])
        fitR = np.array([np.polyval(self.along[m], T) for m in range(self.N)]).T
        self.off = (R - fitR, T)
        log("finger %d: off the measured skin %.1f mm (mean), %.1f (95 %%), %.1f (most)" % (piece, *(1e3 * x for x in (np.abs(R - fitR).mean(), np.percentile(np.abs(R - fitR), 95), np.abs(R - fitR).max()))))

    def at(self, t):
        return np.array([np.polyval(self.fit[:, k], t) for k in range(3)])

    def way(self, t):
        return unit(np.array([np.polyval(np.polyder(self.fit[:, k]), t) for k in range(3)]))

    def measure(self, t, A):
        c = self.at(t)
        e1, e2 = frame(self.way(t), self.ax)
        r = np.array([H.out(self.piece, c, e1 * math.cos(a) + e2 * math.sin(a), 0.3) for a in A])
        bad = ~np.isfinite(r)
        if bad.any() and not bad.all(): r[bad] = np.interp(A[bad], A[~bad], r[~bad], period=2 * np.pi)
        return r

    def outline(self, t, A, teeth=False):
        r = np.array([np.polyval(self.along[m], t) for m in range(self.N)])
        if teeth and t > 0.18:
            off, T = self.off
            d = np.array([np.interp(t, T, off[:, m]) for m in range(self.N)])
            r = r + (np.roll(d, 1) + 2 * d + np.roll(d, -1)) / 4
        r = np.interp(A, np.r_[self.A, 2 * np.pi], np.r_[r, r[0]])
        return r

    def draw(self, skin, name, q, bone, teeth=None):
        S = q["finger"]
        A = np.arange(S) * 2 * np.pi / S
        own = {bone: 1.0}
        rings = []
        r0 = self.outline(0.10, A)
        L = np.linalg.norm(self.at(1) - self.at(0))
        for back, k in ((self.deep, 0.42), (self.deep * 0.78, 0.74), (self.deep * 0.36, 0.95)) if q["fine"] else ((self.deep, 0.55), (self.deep * 0.5, 0.86)):
            c, g = self.at(0) - self.way(0) * back, self.way(0)
            e1, e2 = frame(g, self.ax)
            rings.append(c + np.outer(np.cos(A) * r0 * k, e1) + np.outer(np.sin(A) * r0 * k, e2))
        for t in teeth if teeth and q["fine"] else np.linspace(0.06, self.last, q["finger_n"]):
            c = self.at(t)
            e1, e2 = frame(self.way(t), self.ax)
            r = self.outline(max(t, 0.10), A, teeth)
            rings.append(c + np.outer(np.cos(A) * r, e1) + np.outer(np.sin(A) * r, e2))
        # the round tip: rays from inside its end, leaning forward
        c, g = self.at(self.last), self.way(self.last)
        e1, e2 = frame(g, self.ax)
        ends = []
        for lean in (28, 56) if q["fine"] else (42,):
            x = math.radians(lean)
            r = np.array([H.out(self.piece, c, (e1 * math.cos(a) + e2 * math.sin(a)) * math.cos(x) + g * math.sin(x), 0.3) for a in self.A])
            r = np.where(np.isfinite(r), r, np.nanmedian(r))
            r = self.round_(r, 3)
            r = np.interp(A, np.r_[self.A, 2 * np.pi], np.r_[r, r[0]])
            ends.append(c + (np.outer(np.cos(A), e1) + np.outer(np.sin(A), e2)) * (r * math.cos(x))[:, None] + np.outer(r * math.sin(x), g))
        rings += ends
        top = c + g * H.out(self.piece, c, g, 0.3)
        v, F, M, w = tube(rings, [CREAM] * (len(rings) - 1), [own] * len(rings), start=(rings[0].mean(0), CREAM, own), end=(top, CREAM, own))
        skin.add(name, v, F, M, w)

    def round_(self, r, n):
        X = np.stack([np.ones(self.N)] + [f(k * self.A) for k in range(1, n + 1) for f in (np.cos, np.sin)], 1)
        return X @ np.linalg.lstsq(X, r, rcond=None)[0]


# ------------------------------------------------------------------------------------------------ shell, face, belly, eyes

FACE = math.radians(9.5)                                    # the face looks this far to the crab's left (its eyes, its smile)
FW = np.array([math.sin(FACE), -math.cos(FACE), 0.0])       # ahead of the face, across it
SD = np.array([math.cos(FACE), math.sin(FACE), 0.0])
UP = np.array([0, 0, 1.0])


def place(s, f, z):
    return SD * s + FW * f + UP * z


class Shell:
    """The dome as a height over the ground plan (a smooth one through the measured), its rim by the angle about the middle
    (0 = straight ahead, + to the crab's left): even scallops, two notches for the eyes, a two-lobed lip between them."""
    NOTCH, HALF, DEEP = 16.2, 6.4, 0.648                    # degrees off the face's middle, half-width; the rim's radius there

    def __init__(self):
        P = [0, 1]
        self.b = H.bvh(P)[0]
        top = lambda x, y: self.b.ray_cast(Vector((x, y, 2)), Vector((0, 0, -1)))[0]
        th, R = np.radians(np.arange(0, 360, 0.5)), []
        for a in th:
            last, r = None, 0.3
            while r < 1.1:
                h = top(math.sin(a) * r, -math.cos(a) * r)
                if h is None or (last is not None and h.z < last - 0.02): break
                last = h.z
                r += 0.002
            R.append(r - 0.002)
        self.th, R = th, np.array(R)
        deg = np.degrees(th)
        rel = np.mod(deg - 9.5 + 180, 360) - 180                                 # degrees off the face's middle
        out = np.abs(rel) > self.NOTCH + self.HALF + 2
        # the scallops' valleys as Tripo has them, drawn half-way to even spacing
        low = [i for i in range(len(R)) if out[i] and R[i] == R[np.arange(i - 9, i + 10) % len(R)].min() and R[np.arange(i - 14, i + 15) % len(R)].max() > R[i] + 0.008]
        val = sorted({round(float(np.mod(rel[i], 360)), 1) for i in low})
        val = [v for i, v in enumerate(val) if i == 0 or v - val[i - 1] > 5]
        a0, a1 = self.NOTCH + self.HALF + 0.8, 360 - (self.NOTCH + self.HALF + 0.8)
        val = [v for v in val if a0 + 7 < v < a1 - 7]
        n = len(val) + 1
        even = a0 + (a1 - a0) * np.arange(1, n) / n
        self.cusps = np.r_[a0, 0.35 * np.array(val) + 0.65 * even, a1]
        log("shell: %d scallops, %.1f .. %.1f degrees wide" % (n, np.diff(self.cusps).min(), np.diff(self.cusps).max()))
        # the outline through the scallops' bellies
        belly = np.array([R[k] if out[k] else np.nan for k in range(len(R))])
        big = np.array([np.nanmax(belly[np.arange(i - 16, i + 17) % len(R)]) if np.isfinite(belly[np.arange(i - 16, i + 17) % len(R)]).any() else np.nan for i in range(len(R))])
        front = np.abs(rel) < 8
        big[front] = np.nanmax(R[front])
        on = np.isfinite(big)
        X = np.stack([np.ones(len(th))] + [f(k * th) for k in range(1, 5) for f in (np.cos, np.sin)], 1)
        self.rx = np.linalg.lstsq(X[on], big[on], rcond=None)[0]
        # the dome's height: straight-line fits in a soft window over the measured heights
        pts = []
        for x in np.arange(-0.8, 0.81, 0.02):
            for y in np.arange(-0.8, 0.81, 0.02):
                r, a = math.hypot(x, y), math.atan2(x, -y)
                if r > np.interp(np.mod(a, 2 * np.pi), np.r_[th, 2 * np.pi], np.r_[R, R[0]]) - 0.03: continue
                h = top(x, y)
                if h is not None: pts.append((x, y, h.z))
        self.pts = np.array(pts)
        self.lift = 0.0
        self.lift = 1.2 - max(self.height(x, y) for x in np.arange(-0.2, 0.21, 0.05) for y in np.arange(-0.2, 0.21, 0.05))
        log("shell: dome lifted %.1f mm to stand 1.2 m" % (1e3 * self.lift))

    def height(self, x, y, s=0.055):
        d = self.pts[:, :2] - (x, y)
        r = math.hypot(x, y)
        s = s + 0.02 * float(smooth((r - 0.55) / 0.2))
        w = np.exp(-(d ** 2).sum(1) / (2 * s * s)) + 1e-12
        X = np.c_[np.ones(len(d)), d, d ** 2, d[:, :1] * d[:, 1:]]
        XtW = X.T * w
        return float(np.linalg.solve(XtW @ X + np.eye(6) * 1e-9, XtW @ self.pts[:, 2])[0]) + self.lift

    def base(self, a):
        return self.rx[0] + sum(self.rx[2 * k - 1] * math.cos(k * a) + self.rx[2 * k] * math.sin(k * a) for k in range(1, 5))

    def columns(self, per):
        """[(angle off the face's middle, how far the scallop's edge is drawn in 0..1, share in the notch 0..1, kind)]"""
        c = []
        for a, b in zip(self.cusps[:-1], self.cusps[1:]):
            for k in range(per):
                t = k / per
                last = (a == self.cusps[0] and t < 0.5) or (b == self.cusps[-1] and t > 0.5)      # beside an eye: a round corner
                c.append((a + (b - a) * t, abs(2 * t - 1) ** 2.6 * (0.4 if last else 1), 0.0, "rim"))
        c.append((self.cusps[-1], 0.4, 0.0, "end"))
        fine = per > 3
        edge = lambda at, way: [(at + way * d, 0.0, n, "notch") for d, n in (((0.0, 0.10), (0.9, 0.40), (2.1, 0.80), (3.8, 1.0)) if fine else ((0.4, 0.25), (2.2, 0.9)))]
        for side in (-1, 1):                                                     # -1: the notch on the crab's right
            mid, h = side * self.NOTCH, self.HALF
            lefts = edge(mid - h, 1) + ([(mid, 0.0, 1.0, "notch")] if fine else []) + edge(mid + h, -1)
            c += [(np.mod(a, 360), v, n, k) for a, v, n, k in lefts]
        lip = [-8.9, -7.4, -5.0, -2.6, -0.9, 0.0, 0.9, 2.6, 5.0, 7.4, 8.9] if fine else [-8.0, -4.0, 0.0, 4.0, 8.0]
        c += [(np.mod(a, 360), 0.6 if a == 0 else 0.22 if abs(a) < 1 else (abs(a) / 9) ** 5 * 0.9, 0.0, "lip") for a in lip]
        return sorted(c)

    def draw(self, skin, q):
        cols = self.columns(q["lobe"])
        n = len(cols)
        ang = np.radians([a + 9.5 for a, *_ in cols])
        dip, notch = np.array([x[1] for x in cols]), np.array([x[2] for x in cols])
        kind = [x[3] for x in cols]
        base = np.array([self.base(a) for a in ang])
        depth = np.array([0.026 if k == "rim" else 0.020 for k in kind])
        R = base * (1 - notch) + self.DEEP * notch
        dirs = np.stack([np.sin(ang), -np.cos(ang), np.zeros(n)], 1)

        lip = np.array([1.0 if k == "lip" else 0.0 for k in kind])
        # the cream border: as wide all round, running out to a point beside the eyes
        deg = np.array([x[0] for x in cols])
        wide = np.array([float(smooth((min(d - self.cusps[0], self.cusps[-1] - d) + 1.0) / 13.0)) if k in ("rim", "end") else 1.0 for d, k in zip(deg, kind)])
        border_in = 0.004 + 0.036 * wide

        def row(inward, fade, dz, crease=0.0):
            """The rim's outline drawn in by `inward` (less in the notches), its scallops faded, dz over the dome there."""
            r = R - depth * dip * (1 - fade) - inward * (1 - 0.6 * notch)
            p = dirs * r[:, None]
            p[:, 2] = [self.height(x, y) for x, y, _ in p]
            p[:, 2] += dz * (1 + 0.5 * lip) - crease * dip * (depth / 0.026)
            return p
        fine = q["fine"]
        first = dirs * np.minimum(base * 0.80, R - 0.052)[:, None]
        first[:, 2] = [self.height(x, y) for x, y, _ in first]
        outer = [first, row(border_in + 0.030, 0.45, 0.000, 0.004), row(border_in, 0.15, 0.0, 0.007), row(np.minimum(0.010, border_in * 0.4), 0, -0.006, 0.008),
                 row(0.0, 0, -0.020, 0.008), row(0.012, 0, -0.035, 0.006)]
        p = row(0.24, 1, 0)
        p[:, 2] = outer[4][:, 2] + 0.02                                            # underneath: level inward from the rim, into the body
        outer.append(p)
        if not fine: outer = [outer[0], outer[2], outer[4], outer[6]]
        border = 2 if fine else 1
        v, F, M = [p for r in outer for p in r], [], []
        va = np.array(v)
        rows = [list(range(i * n, i * n + n)) for i in range(len(outer))]
        for i in range(len(outer) - 1):
            if i < border: slot = SHELL
            else: slot = [CREAM if kind[k] == "rim" else SHELL for k in range(n)]
            quads(rows[i], rows[i + 1], va, slot, F, M)
        # the dome inward: fewer and fewer round
        prev, tp = rows[0], ang / (2 * np.pi)
        o = np.argsort(np.mod(tp, 1))
        prev, tp = [prev[i] for i in o], np.mod(tp, 1)[o]
        for frac, m in ((0.655, 54), (0.51, 44), (0.36, 32), (0.21, 20), (0.09, 9)) if fine else ((0.55, 24), (0.28, 12)):
            t = np.arange(m) / m
            pts = []
            for x in t:
                a = 2 * np.pi * x
                r = self.base(a) * frac
                px, py = math.sin(a) * r, -math.cos(a) * r
                pts.append((px, py, self.height(px, py)))
            at = len(v)
            v += [np.array(p) for p in pts]
            mine = list(range(at, at + m))
            G = []
            stitch(prev, tp, mine, t, G)
            F += [(a, c, b) for a, b, c in G]
            M += [SHELL] * len(G)
            prev, tp = mine, t
        v.append(np.array([0, 0, self.height(0, 0)]))
        for i in range(len(prev)):
            F.append((prev[i], len(v) - 1, prev[(i + 1) % len(prev)]))
            M.append(SHELL)
        v = np.array(v)
        n_ = np.cross(v[[f[1] for f in F]] - v[[f[0] for f in F]], v[[f[2] for f in F]] - v[[f[0] for f in F]])
        top = [i for i in range(len(F)) if i >= 2 * n * (len(outer) - 1)]
        if n_[top][:, 2].mean() < 0: F = F[:top[0]] + [(a, c, b) for a, b, c in F[top[0]:]]
        if n_[:2 * n][:, 2].mean() < 0: F = [(a, c, b) for a, b, c in F[:top[0]]] + F[top[0]:]
        skin.add("shell", v, F, M, [{"body": 1.0}] * len(v))


class Face:
    """The face: outlines in upright planes across it, from under the shell's lip down round the chin. The rows near the
    mouth bend along the smile, so the smile is a groove between two rows and not a scar across them."""
    F0, Z0 = 0.42, 0.80
    SMILE_S, SMILE_LOW, SMILE_UP = 0.128, 1.2, 6.6            # half-width (m), the angle at its middle and its corners

    def __init__(self):
        S, A = np.linspace(-0.46, 0.46, 47), np.radians(np.linspace(24, -36, 61))
        X, Y = [], []
        for s in S:
            for a in A:
                if math.degrees(a) > self.top(s): continue
                if abs(math.degrees(a) - self.smile(s)) < 3.0 and abs(s) < self.SMILE_S + 0.03: continue
                o, d = place(s, self.F0, self.Z0), FW * math.cos(a) + UP * math.sin(a)
                h = H.bvh([0])[0].ray_cast(Vector(o), Vector(d), 0.6)
                if not h[0] or h[3] < 0.05: continue
                X.append(self.basis(s, a))
                Y.append(h[3])
        X, Y = np.array(X), np.array(Y)
        w = np.ones(len(Y))
        for _ in range(8):
            self.x = np.linalg.lstsq(np.r_[X * w[:, None], np.eye(X.shape[1]) * 1e-3], np.r_[Y * w, np.zeros(X.shape[1])], rcond=None)[0]
            w = 1 / (1 + ((X @ self.x - Y) / 0.008) ** 2)
        e = np.abs(X @ self.x - Y)
        log("face: fitted to %.1f mm (median), %.1f mm (90 %%)" % (1e3 * np.median(e), 1e3 * np.percentile(e, 90)))

    @staticmethod
    def basis(s, a):
        s, b = s / 0.46, a / math.radians(36)
        # even in s: the face is drawn the same on both sides
        return np.outer([1, s * s, s ** 4, s ** 6], [1, b, b * b, b ** 3, b ** 4]).ravel()

    @staticmethod
    def top(s):
        """How high the face shows under the shell's edge (degrees), by the way across."""
        return 17.0 - 11.0 * float(smooth((abs(s) - 0.16) / 0.16))

    def smile(self, s):
        k = min(1.0, abs(s) / self.SMILE_S)
        return self.SMILE_LOW + (self.SMILE_UP - self.SMILE_LOW) * k * k

    def radius(self, s, a):
        return max(0.02, float(self.basis(s, a) @ self.x))

    def draw(self, skin, q):
        fine = q["fine"]
        # across: closer together under the smile and at its corners
        half = [0, 0.036, 0.072, 0.102, 0.120, 0.133, 0.17, 0.22, 0.28, 0.34, 0.40, 0.45] if fine else [0, 0.05, 0.095, 0.128, 0.18, 0.26, 0.35, 0.45]
        S = [-s for s in reversed(half[1:])] + half
        below = [-8, -16, -25, -36] if fine else [-12, -36]
        groove = [(1.0, 0.0), (0.30, 0.55), (0.0, 1.0), (-0.30, 0.55), (-1.0, 0.0)] if fine else [(0.7, 0.0), (0.0, 1.0), (-0.7, 0.0)]
        above = [0.5] if fine else []
        rows = 3 + len(above) + len(groove) + len(below) + 1
        v, F, M = [], [], []
        for s in S:
            at = self.smile(s) if abs(s) <= self.SMILE_S else self.SMILE_UP - (abs(s) - self.SMILE_S) * 16
            deep = 0.012 * float(smooth((self.SMILE_S + 0.004 - abs(s)) / 0.03))
            top = self.top(s)

            def on(a, g=0.0):
                a = math.radians(a)
                r = self.radius(s, a) - deep * g
                return place(s, self.F0 + math.cos(a) * r, self.Z0 + math.sin(a) * r)
            edge = on(top)
            v += [edge - FW * 0.22 + UP * 0.03, edge - FW * 0.05 + UP * 0.022, edge]        # back in under the shell
            v += [on(at + 1.0 + (top - at - 1.0) * k) for k in above]
            v += [on(at + d, g) for d, g in groove]
            v += [on(x) for x in below]
            chin = on(below[-1])
            v.append(chin - FW * 0.12 + UP * 0.02)
        v = np.array(v)
        g0 = 3 + len(above)
        dark = (g0 + 1, g0 + 2) if fine else (g0,)              # the far crab keeps a line of it too: no slot may be empty
        for i in range(len(S) - 1):
            A, B = list(range(i * rows, i * rows + rows)), list(range((i + 1) * rows, (i + 2) * rows))
            mouth = abs(S[i]) < self.SMILE_S and abs(S[i + 1]) < self.SMILE_S
            slot = [MOUTH if mouth and k in dark else CREAM for k in range(rows - 1)]
            quads(A, B, v, slot, F, M, closed=False)
        skin.add("face", v, F, M, [{"body": 1.0}] * len(v))


class Belly:
    """The underside: a barrel across, long plates front to back with grooves between them. The two middle plates' front
    ends are the mouth plates."""
    Y0, Z0 = 0.10, 0.78
    PLATE, SIDE, WALL = 0.215, 0.40, 0.645                     # across: the middle plates' outer edge, the side plates', the wall
    HINGE, TOP = -46.0, 6.0                                    # degrees: the mouth plates' back edge (their joint) and their top

    def __init__(self):
        P = [5, 7, 105, 107, 28, 49, 54, 66, 67, 68]
        X, Y = [], []
        for a in np.radians(np.arange(-4, -200, -4.0)):
            for s in np.linspace(-0.40, 0.40, 41):
                if min(abs(s - self.seam(a)), abs(abs(s - self.seam(a)) - self.PLATE)) < 0.03: continue
                o = self.mid(s)
                r, k = H.into(P, o, self.way(a), 1.2)
                if not np.isfinite(r) or r < 0.15: continue
                X.append(self.basis(s, a))
                Y.append(r)
        X, Y = np.array(X), np.array(Y)
        w = np.ones(len(Y))
        for _ in range(8):
            self.x = np.linalg.lstsq(np.r_[X * w[:, None], np.eye(X.shape[1]) * 1e-3], np.r_[Y * w, np.zeros(X.shape[1])], rcond=None)[0]
            w = 1 / (1 + ((X @ self.x - Y) / 0.012) ** 2)
        e = np.abs(X @ self.x - Y)
        log("belly: fitted to %.1f mm (median), %.1f mm (90 %%)" % (1e3 * np.median(e), 1e3 * np.percentile(e, 90)))

    @staticmethod
    def basis(s, a):
        b = (a + math.radians(100)) / math.radians(100)
        s = s / 0.40
        return np.outer([1, s, s * s, s ** 4], [1, b, b * b, b ** 3, b ** 4, b ** 5, b ** 6]).ravel()

    def seam(self, a):
        return -0.008 + 0.05 * float(smooth((-math.degrees(a) - 20) / 160))

    def mid(self, s):
        return SD * s + np.array([0, self.Y0, self.Z0]) - SD * (SD @ np.array([0, self.Y0, 0]))

    @staticmethod
    def way(a):
        return FW * math.cos(a) + UP * math.sin(a)

    def point(self, s, a, inset=0.0):
        k = min(abs(s), 0.40) * (1 if s >= 0 else -1)
        a_ = min(max(a, math.radians(-198)), math.radians(-2))
        r = float(self.basis(k, a_) @ self.x)
        return self.mid(s) + self.way(a) * (r * self.close(s) - inset)

    def close(self, s):
        """1 across the plates, closing to nothing at the body's side wall."""
        return max(0.0, 1 - (max(0.0, abs(s) - 0.38) / (self.WALL - 0.38)) ** 2.3) ** (1 / 2.3)

    def draw(self, skin, q):
        fine = q["fine"]
        g = 0.022
        deep = 0.017
        # across, from the crab's right to its left: (place, how deep in a groove 0..1)
        def across(a):
            m, P, D = self.seam(a), self.PLATE, self.SIDE
            c = [(-self.WALL, 0), (-0.635, 0), (-0.595, 0), (-0.52, 0)] if fine else [(-self.WALL, 0), (-0.56, 0)]
            for at, edge in ((-D, 1), (m - P, 0), (m, 0), (m + P, 0), (D, 1)):
                c += [(at - g, 0), (at, 1), (at + g, 0)] if fine else [(at, 1)]
                if fine and at != D: c += [(at + (0.10 if edge or at == m + P else P / 2), 0)]
                elif at != D: c += [(at + 0.1, 0)]
            return c + ([(0.52, 0), (0.595, 0), (0.635, 0), (self.WALL, 0)] if fine else [(0.56, 0), (self.WALL, 0)])
        rows = [None, self.TOP, -14, -30, self.HINGE, -66, -90, -115, -140, -165, -188, None] if fine else [None, self.TOP, -20, self.HINGE, -80, -115, -150, -182, None]
        cols = across(0.0)
        v = []
        for i, d in enumerate(rows):
            brim = d is None                                                      # the edge up under the shell's lid
            a = math.radians(d if not brim else rows[1] if i == 0 else rows[-2])
            for s, k in across(a):
                # a plate swells a little between its grooves
                m = self.seam(a)
                edges = [-self.SIDE, m - self.PLATE, m, m + self.PLATE, self.SIDE]
                near = min(abs(s - e) for e in edges)
                swell = 0.009 * float(smooth(near / 0.09)) if abs(s) < self.SIDE else 0.0
                p = self.point(s, a, k * deep - swell)
                if brim:
                    p = p - (FW if i == 0 else -FW) * 0.02 * self.close(s)
                    p[2] = 1.0
                p[2] = min(p[2], Shell_.height(p[0], p[1]) - 0.045)
                v.append(p)
        v = np.array(v)
        n = len(cols)
        mids = [i for i, (s, k) in enumerate(cols) if k and abs(s) < self.SIDE - 0.05]        # the grooves left, middle, right
        r0, r1 = rows.index(self.TOP), rows.index(self.HINGE)
        F, M = [], []
        for i in range(len(rows) - 1):
            for c in range(n - 1):
                if r0 <= i < r1 and mids[0] <= c < mids[2]: continue
                quads([i * n + c, i * n + c + 1], [(i + 1) * n + c, (i + 1) * n + c + 1], v, CREAM, F, M, closed=False)
        skin.add("belly", v, F, M, [{"body": 1.0}] * len(v))
        for side, c0, c1 in (("r", mids[0], mids[1]), ("l", mids[1], mids[2])):
            # a mouth plate: its face, and its edges folded in, hung on its own bone past the joint
            bone = "mouth_" + side
            pick = [[i * n + c for c in range(c0, c1 + 1)] for i in range(r0, r1 + 1)]
            pv, idx = [], {}
            for r in pick:
                for k in r:
                    idx[k] = len(pv)
                    pv.append(v[k])
            F, M = [], []
            pva = np.array(pv)
            for A, B in zip(pick[:-1], pick[1:]): quads([idx[k] for k in A], [idx[k] for k in B], pva, CREAM, F, M, closed=False)
            loop = [r[0] for r in reversed(pick)] + pick[0][1:] + [r[-1] for r in pick[1:]]
            c = pva.mean(0)
            inner = []
            for k in loop:
                p = v[k]
                d = unit(self.mid(SD @ p) - p)
                inner.append(len(pv))
                pv.append(p + d * 0.03 + (c - p) * 0.08)
            pva = np.array(pv)
            quads([idx[k] for k in loop], inner, pva, CREAM, F, M, closed=False)
            W = [between(bone, p) for p in pva]
            for i, k in enumerate(loop):                                          # its back edge stays on the belly's own
                if k in pick[-1]: W[idx[k]] = W[inner[i]] = {"body": 1.0}
            for k in pick[-1]: W[idx[k]] = {"body": 1.0}
            skin.add("mouth plate " + side, pva, F, M, W)
        # behind them: cream too, so that what opens when they eat is a soft groove (as it was before 12-26)
        cv, F, M = [], [], []
        spots = [24.0] + rows[r0:r1] + [self.HINGE - 3]
        for d in spots:
            a = math.radians(d)
            m = self.seam(a)
            for s in (m - self.PLATE - 0.02, m - 0.07, m + 0.07, m + self.PLATE + 0.02): cv.append(self.point(s, a, 0.036))
        cv = np.array(cv)
        for i in range(len(spots) - 1): quads(list(range(i * 4, i * 4 + 4)), list(range(i * 4 + 4, i * 4 + 8)), cv, CREAM, F, M, closed=False)
        skin.add("mouth cavity", cv, F, M, [{"body": 1.0}] * len(cv))


EYE_AT = (0.198, 0.776, 1.014)                               # the pupil's middle: across the face, ahead, up (both the same)
EYE_LEAN = 8.5                                               # degrees each eye leans outward
STALK_AT = (0.175, 0.712)                                    # where the stalk leaves the face: across, ahead


def ball(c, ex, ey, ez, r, S, spots):
    """An ellipsoid about ez: rings at the angles `spots` (degrees from the pole +ez)."""
    a = np.arange(S) * 2 * np.pi / S
    return [c + np.outer(np.cos(a) * r[0] * math.sin(math.radians(k)), ex) + np.outer(np.sin(a) * r[1] * math.sin(math.radians(k)), ey)
            + ez * r[2] * math.cos(math.radians(k)) for k in spots]


def eyes(skin, q):
    S = q["eye"]
    fine = S > 12
    for side, k in (("l", 1), ("r", -1)):
        bone = "eyestalk_" + side
        own, body = {bone: 1.0}, {"body": 1.0}
        c = place(EYE_AT[0] * k, EYE_AT[1], EYE_AT[2])
        x = math.radians(EYE_LEAN) * k
        u = UP * math.cos(x) + SD * math.sin(x)              # up in the eye, leaning outward
        s = SD * math.cos(x) - UP * math.sin(x)              # across, + to the crab's left
        f = FW
        at = lambda a, b, d: c + s * a + u * b + f * d
        # the cream ball
        o = at(0, -0.004, -0.066)
        r = ball(o, s, u, f, (0.067, 0.082, 0.064), S, (24, 50, 76, 104, 140) if fine else (35, 75, 130))
        v, F, M, w = tube(r, [CREAM] * (len(r) - 1), [own] * len(r), start=(o + f * 0.064, CREAM, own), end=(o - f * 0.064, CREAM, own))
        skin.add("eye ball " + side, v, [(a, c_, b) for a, b, c_ in F], M, w)
        # the pupil: the front of an egg standing out of the ball, its edge inside it
        o = at(0, 0, -0.022)
        r = ball(o, s, u, f, (0.047, 0.066, 0.042), q["pupil"], (30, 60, 92) if fine else (40, 90))
        v, F, M, w = tube(r, [PUPIL] * (len(r) - 1), [own] * len(r), start=(o + f * 0.042, PUPIL, own))
        skin.add("pupil " + side, v, [(a, c_, b) for a, b, c_ in F], M, w)
        # its highlight, up on the crab's left in both (the sheet's light comes from one side)
        def on(a, b, out): return o + s * a + u * b + f * (0.042 * math.sqrt(max(0.0, 1 - (a / 0.047) ** 2 - (b / 0.066) ** 2)) + out)
        T = 10 if fine else 6
        R = [np.array([on(0.013 + 0.0095 * m * math.cos(t), 0.027 + 0.0125 * m * math.sin(t), h) for t in np.arange(T) * 2 * np.pi / T]) for m, h in ((0.75, 0.0016), (1.0, -0.0006))]
        v, F, M, w = tube(R, [EYE], [own] * 2, start=(on(0.013, 0.027, 0.0022), EYE, own))
        skin.add("highlight " + side, v, [(a, c_, b) for a, b, c_ in F], M, w)
        # the hood: half a ball over the eye's top and back, its edge rolled
        o, m = at(0, 0.024, -0.076), unit(u * 0.73 - f * 0.68)
        y = np.cross(m, s)
        rr = 0.086
        prof = [(28, None), (56, None), (80, None)] if fine else [(45, None), (82, None)]
        an = np.arange(S) * 2 * np.pi / S
        circ = lambda rad, up: o + np.outer(np.cos(an) * rad, s) + np.outer(np.sin(an) * rad, y) + m * up
        r = [circ(rr * math.sin(math.radians(d)), rr * math.cos(math.radians(d))) for d, _ in prof]
        r += [circ(0.0905, -0.004), circ(0.0875, -0.017), circ(0.0765, -0.019), circ(0.062, -0.002)] if fine else [circ(0.090, -0.008), circ(0.064, -0.012)]
        v, F, M, w = tube(r, [HOOD] * (len(r) - 1), [own] * len(r), start=(o + m * rr, HOOD, own))
        skin.add("eye hood " + side, v, F, M, w)
        # the stalk: out of the face, bending up into the ball
        b = at(0, -0.055, -0.062)
        way = [place(STALK_AT[0] * k * g, STALK_AT[1] + d, z) for g, d, z in ((0.94, -0.15, 0.825), (1.0, -0.022, 0.825))] + [b + (b - at(0, -0.10, -0.066)) * 0.3]
        T = 12 if fine else 8
        an = np.arange(T) * 2 * np.pi / T
        r, W = [], []
        for t, rad, x in ((0.0, 0.056, 0), (0.30, 0.057, 0), (0.48, 0.054, 0), (0.64, 0.049, 0.3), (0.80, 0.046, 0.8), (1.0, 0.050, 1)) if fine else ((0.0, 0.056, 0), (0.45, 0.054, 0), (0.75, 0.047, 0.6), (1.0, 0.050, 1)):
            p = way[0] * (1 - t) ** 2 + way[1] * 2 * t * (1 - t) + way[2] * t * t
            g = unit((way[1] - way[0]) * (1 - t) + (way[2] - way[1]) * t)
            e1, e2 = frame(g, SD)
            r.append(p + np.outer(np.cos(an) * rad, e1) + np.outer(np.sin(an) * rad, e2))
            W.append([body if x == 0 else own if x == 1 else {"body": 1 - x, bone: x}] * T)
        v, F, M, w = tube(r, [CREAM] * (len(r) - 1), W)
        skin.add("eye stalk " + side, v, F, M, w)


def log(*a):
    print("[crab clean]", *a, flush=True)


def outward(skin):
    """Every part's triangles turned to look outward, judged against the measured crab's own skin (its nearest normal)."""
    b = H.bvh(np.unique(H.p).tolist())[0]
    v, f, part = np.array(skin.v), np.array(skin.f), np.array(skin.part)
    for i, (name, _) in enumerate(skin.names):
        on = np.where(part == i)[0]
        t = v[f[on]]
        n = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0])
        mid = t.mean(1)
        near = [b.find_nearest(Vector(p)) for p in mid]
        near_n = np.array([x[1][:] for x in near])
        far = np.array([x[3] for x in near])
        s = ((n * near_n).sum(1) * (far < 0.02)).sum()
        if name.startswith("mouth cavity"): s = (n @ np.array([0, -1.0, -0.6])).sum()
        if s < 0: f[on] = f[on][:, ::-1]
    skin.f = f.tolist()


def build(q):
    s = Skin()
    Shell_.draw(s, q)
    Face_.draw(s, q)
    Belly_.draw(s, q)
    eyes(s, q)
    claws(s, q)
    legs(s, q)
    outward(s)
    v, f, m, w, n = s.arrays()
    log("%d triangles, %d vertices; slots %s" % (len(f), len(v), np.bincount(m, minlength=5).tolist()))
    tot = {}
    for name, k in s.names:
        key = " ".join(x for x in name.replace("_", " ").split() if x not in ("l", "r"))[:14]
        tot[key] = tot.get(key, 0) + k
    log("  ".join("%s %d" % x for x in tot.items()))
    return v, f, m, w, n


def save(path, v, f, m, w, n):
    bones = sorted({b for x in w for b in x})
    W = np.zeros((len(v), len(bones)))
    for i, x in enumerate(w):
        for b, y in x.items(): W[i, bones.index(b)] = y
    np.savez(path, v=v, f=f, m=m, w=W, names=bones, n=n[f].reshape(-1, 3))


if __name__ == "__main__":
    H = High()
    J = json.load(open(JOINTS))["joints"]
    Shell_, Face_, Belly_ = Shell(), Face(), Belly()
    near = build(NEAR)
    far = build(FAR)
    if OPT.get("npz"):
        save(OPT["npz"] + "_near.npz", *near)
        save(OPT["npz"] + "_far.npz", *far)
    if not OPT.get("noexport"):
        import rm_crab_fbx as X
        os.makedirs(os.path.join(OUT, "LOD"), exist_ok=True)
        for name, skin in (("RM_A_Crab.fbx", near), (os.path.join("LOD", "RM_A_Crab_LOD1.fbx"), far)):
            X.CrabFile(os.path.join(GAME, name)).reskin(os.path.join(OUT, name), *skin)
            log("written", os.path.join(OUT, name))

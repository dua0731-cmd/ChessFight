"""Shapes for the royal eagle (R1151): everything is made from numbers, no sculpt and no imported mesh.

A part is a closed or open grid of points with its faces, its place in the texture (island + u, v a corner) and its bone
weights. Model space is Blender's: forward -Y, up +Z, the bird's left +X, metres.
"""
import numpy as np


# ---------------------------------------------------------------- small vector helpers

def V(*a):
    return np.array(a, dtype=float)


def unit(v):
    v = np.asarray(v, dtype=float)
    n = np.linalg.norm(v, axis=-1, keepdims=True)
    return v / np.maximum(n, 1e-12)


def smooth(a, b, x):
    t = np.clip((np.asarray(x, dtype=float) - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def lerp(a, b, t):
    return a + (b - a) * t


def turn(axis, degrees):
    """The matrix that turns by `degrees` about `axis` (right hand)."""
    a = unit(axis)
    r = np.radians(degrees)
    c, s = np.cos(r), np.sin(r)
    x, y, z = a
    return np.array([[c + x * x * (1 - c), x * y * (1 - c) - z * s, x * z * (1 - c) + y * s],
                     [y * x * (1 - c) + z * s, c + y * y * (1 - c), y * z * (1 - c) - x * s],
                     [z * x * (1 - c) - y * s, z * y * (1 - c) + x * s, c + z * z * (1 - c)]])


def curve(keys):
    """A smooth curve through (x, y...) keys: monotone cubic a column (no overshoot)."""
    k = np.asarray(keys, dtype=float)
    x, y = k[:, 0], k[:, 1:]
    h = np.diff(x)
    d = np.diff(y, axis=0) / h[:, None]
    m = np.zeros_like(y)
    m[1:-1] = np.where(d[:-1] * d[1:] > 0, 2 * d[:-1] * d[1:] / np.where(np.abs(d[:-1] + d[1:]) < 1e-12, 1, d[:-1] + d[1:]), 0)
    m[0], m[-1] = d[0], d[-1]

    def f(q):
        q = np.clip(np.asarray(q, dtype=float), x[0], x[-1])
        i = np.clip(np.searchsorted(x, q, side="right") - 1, 0, len(h) - 1)
        t = ((q - x[i]) / h[i])[..., None]
        hh = h[i][..., None]
        t2, t3 = t * t, t * t * t
        r = (2 * t3 - 3 * t2 + 1) * y[i] + (t3 - 2 * t2 + t) * hh * m[i] + (-2 * t3 + 3 * t2) * y[i + 1] + (t3 - t2) * hh * m[i + 1]
        return r[..., 0] if y.shape[1] == 1 else r
    return f


# ---------------------------------------------------------------- distance fields: the bird's inner form

def ellipsoid(p, c, r, m=None):
    q = np.asarray(p, dtype=float) - np.asarray(c, dtype=float)
    if m is not None:
        q = q @ m                                      # (into the ellipsoid's own axes: the columns of m)
    r = np.asarray(r, dtype=float)
    k0 = np.linalg.norm(q / r, axis=-1)
    k1 = np.linalg.norm(q / (r * r), axis=-1)
    return k0 * (k0 - 1.0) / np.maximum(k1, 1e-9)


def blend(a, b, k):
    """The two forms as one, melted over k metres where they meet."""
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0.0, 1.0)
    return b + (a - b) * h - k * h * (1 - h)


def normal(f, p, e=2e-3):
    p = np.asarray(p, dtype=float)
    g = np.stack([f(p + V(e, 0, 0)) - f(p - V(e, 0, 0)), f(p + V(0, e, 0)) - f(p - V(0, e, 0)), f(p + V(0, 0, e)) - f(p - V(0, 0, e))], axis=-1)
    return unit(g)


def onto(f, p, steps=6):
    """The points moved onto the form's skin."""
    p = np.array(p, dtype=float)
    for _ in range(steps):
        p = p - normal(f, p) * f(p)[..., None]
    return p


def ray(f, o, d, far=2.0, n=40):
    """How far from o (inside) along d the skin is."""
    o, d = np.broadcast_arrays(np.asarray(o, dtype=float), np.asarray(d, dtype=float))
    lo, hi = np.zeros(o.shape[:-1]), np.full(o.shape[:-1], far)
    # from inside out: the last place still inside, on a fixed march, then halved
    ts = np.linspace(0, far, 81)
    inside = np.stack([f(o + d * t) < 0 for t in ts], axis=0)
    first_out = np.argmax(~inside, axis=0)
    lo = ts[np.maximum(first_out - 1, 0)]
    hi = ts[first_out]
    for _ in range(n):
        mid = (lo + hi) * 0.5
        isin = f(o + d * mid[..., None]) < 0
        lo, hi = np.where(isin, mid, lo), np.where(isin, hi, mid)
    return (lo + hi) * 0.5


# ---------------------------------------------------------------- parts

class Part:
    def __init__(self, name, verts, faces, uvs, island, weights, group="body"):
        self.name, self.v, self.f, self.uv, self.island = name, np.asarray(verts, dtype=float), faces, uvs, island
        self.w = weights                               # {bone: number or an array a vertex}
        self.group = group
        if self.inside_out():                          # (the game draws one side only)
            self.f = [tuple(reversed(q)) for q in self.f]
            self.uv = [tuple(reversed(q)) for q in self.uv]

    def inside_out(self):
        """Its faces look inward: seen from its middle, their fronts."""
        tri = [(q[0], q[i], q[i + 1]) for q in self.f for i in range(1, len(q) - 1)]
        a, b, c = (self.v[[t[k] for t in tri]] for k in range(3))
        n = np.cross(b - a, c - a)
        return float(np.sum(((a + b + c) / 3 - self.v.mean(axis=0)) * n)) < 0

    def mirrored(self, name, swap):
        """The other side's: x turned round, faces the other way, left bones to right ones."""
        v = self.v.copy()
        v[:, 0] *= -1
        f = [tuple(reversed(q)) for q in self.f]
        uv = [tuple(reversed(q)) for q in self.uv]
        return Part(name, v, f, uv, self.island, {swap(b): w for b, w in self.w.items()}, self.group)


def grid(pts, uv, close_u=False, cap0=None, cap1=None, flip=False):
    """Faces over rows of points: pts[j][i] (rows along v, columns round u). close_u joins the last column to the first.
    cap0 / cap1: a point that closes the first / last row (its uv's v is the row's end)."""
    nr, nc = pts.shape[0], pts.shape[1]
    verts = pts.reshape(-1, 3)
    faces, uvs = [], []
    cols = nc if close_u else nc - 1

    def at(j, i):
        return j * nc + i % nc

    def t(j, i):
        return tuple(uv[j][i])
    for j in range(nr - 1):
        for i in range(cols):
            q = (at(j, i), at(j, i + 1), at(j + 1, i + 1), at(j + 1, i))
            c = (t(j, i), t(j, i + 1), t(j + 1, i + 1), t(j + 1, i))
            faces.append(q)
            uvs.append(c)
    extra = []
    for cap, j, first in ((cap0, 0, True), (cap1, nr - 1, False)):
        if cap is None:
            continue
        k = len(verts) + len(extra)
        extra.append(cap)
        for i in range(cols):
            u = (uv[j][i][0] + uv[j][i + 1][0]) * 0.5
            v = 0.0 if first else 1.0
            if first:
                faces.append((at(j, i + 1), at(j, i), k))
                uvs.append((t(j, i + 1), t(j, i), (u, v)))
            else:
                faces.append((at(j, i), at(j, i + 1), k))
                uvs.append((t(j, i), t(j, i + 1), (u, v)))
    if extra:
        verts = np.concatenate([verts, np.asarray(extra, dtype=float)], axis=0)
    if flip:
        faces = [tuple(reversed(q)) for q in faces]
        uvs = [tuple(reversed(q)) for q in uvs]
    return verts, faces, uvs


# A feather's or a lock's outline: half its width along its length s (0 root, 1 tip), of its greatest.
def outline(kind, s):
    s = np.asarray(s, dtype=float)
    if kind == "flight":            # a long quill: narrow root, widest past the middle, a full round tip
        body = lerp(0.52, 1.0, smooth(0.0, 0.55, s))
        u = np.clip((s - 0.74) / 0.26, 0, 1)
        return body * np.sqrt(np.maximum(0.0, 1 - u ** 2.3))
    if kind == "covert":            # short, broad, round
        body = lerp(0.66, 1.0, smooth(0.0, 0.5, s))
        u = np.clip((s - 0.55) / 0.45, 0, 1)
        return body * np.sqrt(np.maximum(0.0, 1 - u ** 2.0))
    if kind == "scallop":           # a chest plate: broad, with a soft point
        body = lerp(0.80, 1.0, smooth(0.0, 0.4, s))
        u = np.clip((s - 0.42) / 0.58, 0, 1)
        return body * np.maximum(0.0, 1 - u ** 1.9) ** 0.78
    if kind == "lock":              # a head lock: a carved leaf with a point
        body = lerp(0.70, 1.0, smooth(0.0, 0.42, s))
        u = np.clip((s - 0.40) / 0.60, 0, 1)
        return body * np.maximum(0.0, 1 - u ** 1.55) ** 0.92
    raise KeyError(kind)


# Round the blade: (across, up) of its half width and half thickness. Eight points: a plank with its edges rounded off and a
# low ridge down the middle.
RING8 = np.array([(-1.0, 0.0), (-0.80, 0.78), (0.0, 1.0), (0.80, 0.78), (1.0, 0.0), (0.80, -0.78), (0.0, -1.0), (-0.80, -0.78)])
# the same without its underside, for plates that lie on the body
RING5 = np.array([(-1.0, -0.9), (-0.90, 0.45), (-0.45, 0.93), (0.0, 1.0), (0.45, 0.93), (0.90, 0.45), (1.0, -0.9)])


# a covert: only its outer side and its rounded edges (its underside lies on the feathers)
RING4 = np.array([(-1.0, -0.75), (-0.84, 0.55), (0.0, 1.0), (0.84, 0.55), (1.0, -0.75)])


def stations(n, kind):
    """Where along its length the rings lie: closer together toward the tip."""
    t = np.linspace(0, 1, n)
    k = {"flight": 1.5, "covert": 1.35, "scallop": 1.25, "lock": 1.25}[kind]
    s = 1 - (1 - t) ** k
    return s[:-1] * 0.985 / s[-2] if n > 1 else s        # (the last ring just short of the tip; the tip itself is one point)


def blade(kind, length, width, thick, n=8, camber=0.0, bow=0.0, twist=0.0, ring=RING8):
    """A feather lying along +Y from its root at the origin, its upper side +Z, its outer edge +X. camber: how far its tip
    dips below the root's plane (m); bow: how far the tip curves aside (+X, m); twist: the tip's turn (degrees)."""
    s = stations(n + 1, kind)
    w = outline(kind, s) * width * 0.5
    h = thick * 0.5 * lerp(1.0, 0.55, s ** 2)
    pts, uv = [], []
    m = len(ring)
    closed = ring is RING8
    out = np.ones(len(s)) if closed else np.sqrt(np.clip(s / .20, 0, 1))       # (an open piece's root goes down into the arm)
    w, sunk = w * lerp(0.6, 1.0, out), (1 - out) * thick * 1.3
    for j in range(len(s)):
        a = np.radians(twist * s[j])
        x, z = ring[:, 0] * w[j], ring[:, 1] * h[j]
        x, z = x * np.cos(a) + z * np.sin(a), z * np.cos(a) - x * np.sin(a)
        y = np.full(m, s[j] * length)
        pts.append(np.stack([x + bow * s[j] ** 2, y, z - camber * s[j] ** 2 - sunk[j]], axis=-1))
        uv.append([((ring[i % m][0] * 0.5 * w[j] / (width * 0.5) + 0.5), s[j]) for i in range(m + 1)])
    tip = V(bow, length, -camber)
    root = V(0, -0.01, 0) if closed else V(0, -0.02, -thick * 1.9)       # (an open piece's front edge closed too)
    pts = np.array(pts)
    v, f, t = grid(pts, uv, close_u=closed, cap0=root, cap1=tip)
    return v, f, t


def lay(skin, root, along, length, width, thick, kind, n=6, lift0=0.0, lift1=0.03, ring=RING5, fan=0.0, curl=0.0, sink=0.18):
    """A plate laid on the form `skin`: from `root` along the skin toward `along`, bent with it, its tip standing off by
    lift1. fan: turns it a little on the way (degrees); curl: the tip's extra lift, on the last third. Its root comes up
    out of the skin over the first `sink` of its length, narrower there: no cut edge shows."""
    s = stations(n + 1, kind)
    s_all = np.concatenate([s, [1.0]])
    p = onto(skin, np.asarray(root, dtype=float)[None])[0]
    d = np.asarray(along, dtype=float)
    spine, dirs, norms = [], [], []
    prev = 0.0
    sub = 6
    for j, sj in enumerate(s_all):
        step = (sj - prev) * length
        for _ in range(sub if step > 0 else 0):
            nn = normal(skin, p[None])[0]
            d = unit(d - nn * np.dot(d, nn))
            if fan:
                d = turn(nn, fan * step / sub / length) @ d
            p = onto(skin, (p + d * step / sub)[None], 3)[0]
        nn = normal(skin, p[None])[0]
        d = unit(d - nn * np.dot(d, nn))
        spine.append(p.copy())
        dirs.append(d.copy())
        norms.append(nn.copy())
        prev = sj
    out = np.sqrt(np.clip(s / sink, 0.0, 1.0)) if sink > 0 else np.ones(len(s))
    w = outline(kind, s) * width * 0.5 * lerp(0.62, 1.0, out)
    h = thick * 0.5 * lerp(1.0, 0.6, s ** 2)
    pts, uv = [], []
    m = len(ring)

    def lift(x):
        up_ = np.sqrt(np.clip(x / sink, 0.0, 1.0)) if sink > 0 else 1.0
        return lift0 + (lift1 - lift0) * x + curl * smooth(0.6, 1.0, x) - (1 - up_) * thick * 1.05
    for j in range(len(s)):
        side = np.cross(dirs[j], norms[j])
        base = spine[j][None] + side[None] * (ring[:, 0:1] * w[j])
        q = onto(skin, base, 3)
        nq = normal(skin, q)
        nq = unit(nq * 0.6 + norms[j][None] * 0.4)
        pts.append(q + nq * (lift(s[j]) + h[j] + ring[:, 1:2] * h[j]))
        uv.append([((ring[i % m][0] * 0.5 * w[j] / (width * 0.5) + 0.5), s[j]) for i in range(m + 1)])
    tip = spine[-1] + norms[-1] * (lift(1.0) + h[-1])
    v, f, t = grid(np.array(pts), uv, close_u=(ring is RING8), cap1=tip, cap0=(spine[0] if ring is RING8 else None), flip=True)
    return v, f, t, spine[0], dirs[0], norms[0]


def tube(path, radius, seg=8, uv0=0.0, uv1=1.0, close=False, squash=None, upward=None, caps=(None, None)):
    """A round bar along a path; radius a number or one a point; squash: its height over its width."""
    path = np.asarray(path, dtype=float)
    n = len(path)
    r = np.broadcast_to(np.asarray(radius, dtype=float), (n,)) if np.ndim(radius) else np.full(n, float(radius))
    q = np.ones(n) if squash is None else np.broadcast_to(np.asarray(squash, dtype=float), (n,))
    if close:
        tan = unit(np.roll(path, -1, axis=0) - np.roll(path, 1, axis=0))
    else:
        tan = unit(np.gradient(path, axis=0))
    up = V(0, 0, 1) if upward is None else np.asarray(upward, dtype=float)
    ups = np.broadcast_to(up, path.shape)
    side = unit(np.cross(tan, ups))
    top = np.cross(side, tan)
    a = np.linspace(0, 2 * np.pi, seg, endpoint=False)
    pts = path[:, None] + side[:, None] * (np.cos(a) * r[:, None])[..., None] + top[:, None] * (np.sin(a) * (r * q)[:, None])[..., None]
    if close:
        pts = np.concatenate([pts, pts[:1]], axis=0)
    rows = pts.shape[0]
    uv = [[(i / seg, lerp(uv0, uv1, j / (rows - 1))) for i in range(seg + 1)] for j in range(rows)]
    v, f, t = grid(pts, uv, close_u=True, cap0=caps[0], cap1=caps[1])
    if close:                                              # (weld the last ring onto the first)
        k = (rows - 1) * seg
        f = [tuple(i - k if i >= k else i for i in q) for q in f]
        v = v[:k]
    return v, f, t


def ball(c, r, rows=8, seg=12, axis=None, m=None, flat=False):
    """A sphere or an ellipsoid; its poles along `axis` (default up). flat: mapped as seen from its first pole (an eye:
    its rings stay true circles)."""
    r = np.broadcast_to(np.asarray(r, dtype=float), (3,))
    if m is None:
        z = unit(V(0, 0, 1) if axis is None else np.asarray(axis, dtype=float))
        x = unit(np.cross(V(0, 1, 0) if abs(z[1]) < 0.9 else V(1, 0, 0), z))
        m = np.stack([x, np.cross(z, x), z], axis=1)
    th = np.linspace(0, np.pi, rows + 1)[1:-1]
    a = np.linspace(0, 2 * np.pi, seg, endpoint=False)
    pts = np.stack([np.stack([np.sin(t) * np.cos(a) * r[0], np.sin(t) * np.sin(a) * r[1], np.full(seg, np.cos(t) * r[2])], axis=-1) for t in th])
    pts = pts @ m.T + np.asarray(c, dtype=float)
    if flat:
        uv = [[(.5 + .5 * min(1.0, np.sin(t) if t < np.pi / 2 else 1.0) * np.cos(2 * np.pi * i / seg) * .98,
                .5 + .5 * min(1.0, np.sin(t) if t < np.pi / 2 else 1.0) * np.sin(2 * np.pi * i / seg) * .98) for i in range(seg + 1)] for t in th]
    else:
        uv = [[(i / seg, t / np.pi) for i in range(seg + 1)] for t in th]
    top, bottom = np.asarray(c, dtype=float) + m[:, 2] * r[2], np.asarray(c, dtype=float) - m[:, 2] * r[2]
    v, f, t = grid(pts, uv, close_u=True, cap0=top, cap1=bottom, flip=True)
    if flat:
        k = len(v)
        t = [tuple((.5, .5) if i == k - 2 else ((.99, .5) if i == k - 1 else c) for i, c in zip(q, w)) for q, w in zip(f, t)]
    return v, f, t

"""What the Tripo wing never had: the hidden part of each feather. A plain blade inside each one, a little under its carved skin, that goes on
under the feather over it and under the coverts, so that nothing opens when they slide over each other. Worked out on the wing's maps
(wings.py: 2 mm a point, seen from above): where the blade lies, how high its top and its bottom are; then made into a mesh."""

import numpy as np
from scipy import ndimage as nd
from scipy.spatial import Delaunay
from skimage.measure import find_contours, approximate_polygon
from matplotlib.path import Path
from wings import LO, ST

FLIGHT, COVERT, ARM = [1, 2, 3, 4, 5, 6, 7, 8], [11, 12, 13, 14], 20
# where each one's hidden root is, and how wide the blade is there and at its widest (m)
ROOT = {
    1: ((1.36, -0.755), 0.10, 0.24),
    2: ((1.33, -0.62), 0.10, 0.25),
    3: ((1.28, -0.54), 0.10, 0.24),
    4: ((1.18, -0.46), 0.10, 0.24),
    5: ((1.06, -0.39), 0.10, 0.23),
    6: ((0.94, -0.33), 0.10, 0.22),
    7: ((0.80, -0.28), 0.10, 0.20),
    8: ((0.67, -0.25), 0.10, 0.19),
    11: ((1.30, -0.72), 0.16, 0.22),
    12: ((1.09, -0.58), 0.16, 0.22),
    13: ((0.88, -0.47), 0.16, 0.21),
    14: ((0.70, -0.42), 0.14, 0.19),
}
INSET = 0.006


def grid(maps):
    h, w = maps.side["top"][3].shape
    return np.stack(np.meshgrid((np.arange(w) + 0.5) * ST + LO[0], (np.arange(h) + 0.5) * ST + LO[1]), -1)


def px(p):
    return (np.asarray(p) - LO) / ST - 0.5


def visible(maps, k):
    return ((maps.side["top"][3] == k) & maps.side["top"][2]) | ((maps.side["bot"][3] == k) & maps.side["bot"][2])


def low(maps, sg, r=9):
    """The wing's carved skin let down to the lowest within r points (its hollows): nothing hidden may stand out of it."""
    key = ("low", sg)
    if key not in maps.side:
        _, Z, ok, _ = maps.side["top" if sg > 0 else "bot"]
        q = nd.grey_erosion(np.where(ok, Z * sg, -0.3), size=(r, r))
        maps.side[key] = nd.gaussian_filter(q, 2.0)
    return maps.side[key] * sg


def tip(maps, k, G):
    P = G[visible(maps, k)]
    d = P - np.array(ROOT[k][0])
    r = np.hypot(*d.T)
    return P[r > np.percentile(r, 97)].mean(0), r.max()


def lies(maps, k):
    """Where the blade lies (a mask), and its top's and its bottom's heights."""
    G = grid(maps)
    V = visible(maps, k)
    plan = maps.side["top"][2] | maps.side["bot"][2]
    r0 = np.array(ROOT[k][0])
    t, L = tip(maps, k, G)
    w0, w1 = ROOT[k][1:]
    e = (t - r0) / np.linalg.norm(t - r0)
    n = np.array([-e[1], e[0]])
    s, y = (G - r0) @ e / L, (G - r0) @ n
    # bowed as the visible part is
    m = V & (s > 0.35)
    bow = (
        np.median(
            [
                np.mean([y[m & (np.abs(s - q) < 0.02)].min(), y[m & (np.abs(s - q) < 0.02)].max()]) / max(4 * q * (1 - q), 0.2)
                for q in (0.5, 0.6, 0.7, 0.8)
            ]
        )
        if k in FLIGHT
        else 0.0
    )
    yy = y - bow * 4 * np.clip(s, 0, 1) * (1 - np.clip(s, 0, 1))
    hw = 0.5 * np.interp(s, [0, 0.30, 0.72, 0.90, 1.0], [w0, w1, w1, w1 * 0.72, w1 * 0.25])
    strip = (np.abs(yy) < hw) & (s > -0.02) & (s < 0.97)
    if k == 1:
        strip &= y > -0.075  # (nothing of it before the wing's front)
    deep = nd.distance_transform_edt(plan) * ST
    R = (V | strip) & (deep > 0.020)
    # its own side of the open air between the tips
    lab, c = nd.label(R)
    ids = np.bincount(lab[V & R], minlength=c + 1)
    ids[0] = 0
    R = lab == ids.argmax()
    R = nd.gaussian_filter(R.astype(float), 7.0) > 0.5
    R &= deep > 0.019
    lab, c = nd.label(R)
    R = lab == 1 + np.argmax(np.bincount(lab.ravel())[1:])
    H = []
    for side, sg in (("top", 1), ("bot", -1)):
        S, Z, ok, lb = maps.side[side]
        own = (lb == k) & ok
        env = low(maps, sg) * sg
        own_in = nd.binary_erosion(own, iterations=5) & (deep > 0.026)
        a, b = nd.gaussian_filter(np.where(own_in, env, 0.0), 14.0), nd.gaussian_filter(own_in.astype(float), 14.0)
        i = nd.distance_transform_edt(b < 1e-3, return_distances=False, return_indices=True)
        q = a / np.maximum(b, 1e-6)
        q[b < 1e-3] = 0
        q = q[tuple(i)]
        away = nd.distance_transform_edt(~own) * ST
        q = np.where(own_in & (deep > 0.03), np.minimum(env, q + 0.01), q)
        q = nd.gaussian_filter(q, 5.0) - 0.13 * np.minimum(away, 0.25)
        H.append(np.minimum(q, env) * sg - INSET * sg)
    T, B = H
    m, h = (T + B) / 2, np.maximum((T - B) / 2, 0.010)
    return R, m + h, m - h, (r0, e, n, L)


def blade(maps, k, long=0.085, inner=0.095, round_=0.012):
    R, T, B, ax = lies(maps, k)
    c = max(find_contours(nd.gaussian_filter(R.astype(float), 3.0), 0.5), key=len)[:, ::-1]
    c = approximate_polygon(c, 2.2)[:-1]
    P = []
    for a, b in zip(c, np.roll(c, -1, 0)):  # no side longer than `long`
        q = max(1, int(np.ceil(np.linalg.norm(b - a) * ST / long)))
        P += [a + (b - a) * i / q for i in range(q)]
    P = np.array(P)
    N = len(P)
    area = 0.5 * np.sum(P[:, 0] * np.roll(P[:, 1], -1) - P[:, 1] * np.roll(P[:, 0], -1))
    P = P if area > 0 else P[::-1]
    t = np.roll(P, -1, 0) - np.roll(P, 1, 0)
    t /= np.linalg.norm(t, axis=1, keepdims=True)
    nout = np.stack([t[:, 1], -t[:, 0]], 1)
    I = P - nout * round_ / ST
    d = nd.distance_transform_edt(R) * ST
    g = inner / ST
    yy, xx = np.meshgrid(np.arange(g / 2, R.shape[0], g), np.arange(g / 2, R.shape[1], g), indexing="ij")
    Q = np.stack([xx.ravel() + (np.arange(yy.size) // xx.shape[1] % 2) * g / 2, yy.ravel()], 1)
    Q = Q[(Q[:, 0] < R.shape[1] - 1)]
    Q = Q[d[Q[:, 1].astype(int), Q[:, 0].astype(int)] > 0.048]
    A = np.concatenate([I, Q])
    D = Delaunay(A).simplices
    cen = A[D].mean(1)
    D = D[Path(I).contains_points(cen)]
    x = A[D]
    sg = (x[:, 1, 0] - x[:, 0, 0]) * (x[:, 2, 1] - x[:, 0, 1]) - (x[:, 1, 1] - x[:, 0, 1]) * (x[:, 2, 0] - x[:, 0, 0])
    D = D[np.abs(sg) > 1.0]
    sg = sg[np.abs(sg) > 1.0]
    D[sg < 0] = D[sg < 0][:, ::-1]
    z = lambda M, p: nd.map_coordinates(M, p[:, ::-1].T, order=1, mode="nearest")
    xy = lambda p: (p + 0.5) * ST + LO
    n = len(A)
    zt, zb = z(T, A), z(B, A)
    ot, ob = z(T, P), z(B, P)
    h = np.minimum(round_, (ot - ob) * 0.3)
    V = np.concatenate(
        [np.column_stack([xy(A), zt]), np.column_stack([xy(P), ot - h]), np.column_stack([xy(P), ob + h]), np.column_stack([xy(A), zb])]
    )
    F = [D, D[:, ::-1] + n + 2 * N]
    kind = [np.zeros(len(D), int), np.zeros(len(D), int)]
    i = np.arange(N)
    j = (i + 1) % N
    for a, b, kd in ((0, n, 0), (n, n + N, 1), (n + N, n + 2 * N, 0)):
        F += [np.stack([a + i, b + j, a + j], 1), np.stack([a + i, b + i, b + j], 1)]
        kind += [np.full(2 * N, kd)]
    F = np.concatenate(F)
    o = V.mean(0)
    if np.einsum("ij,ij->", V[F[:, 0]] - o, np.cross(V[F[:, 1]] - o, V[F[:, 2]] - o)) < 0:
        F = F[:, ::-1]
    return V, F, np.concatenate(kind), ax, (R, T, B)


def normals(V, F, flat=50):
    """By corner: smooth, but sharp over edges steeper than `flat` degrees."""
    fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
    a = np.linalg.norm(fn, axis=1, keepdims=True)
    un = fn / np.maximum(a, 1e-12)
    out = np.zeros((len(F), 3, 3))
    at = [[] for _ in V]
    for i, f in enumerate(F):
        for j in range(3):
            at[f[j]].append(i)
    co = np.cos(np.radians(flat))
    for i, f in enumerate(F):
        for j in range(3):
            q = np.array(at[f[j]])
            q = q[un[q] @ un[i] > co]
            s = fn[q].sum(0) if len(q) else un[i]
            out[i, j] = s / max(np.linalg.norm(s), 1e-12)
    return out

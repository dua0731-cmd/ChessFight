"""Takes the slow bends out of a generated box-like piece: the 3D generator lets long straight edges wander by a centimetre or two in a metre (../PLAN.md 3).

Every flat face of the piece belongs in one plane. Along each axis a smooth field (a low polynomial of the two other coordinates) is found under which the
flat faces come as near to that as they can, and the whole piece follows it: relief, mouldings and rounded edges stay as they were generated.
Frame: x to the viewer's right, y up, z toward the viewer.
"""

import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components


def weld(P, tol=2e-5):
    """(points, triangles as indices) of a soup's corners (n, 3, 3)"""
    p = P.reshape(-1, 3).astype(np.float64)
    size = np.ptp(p, axis=0).max()
    _, first, idx = np.unique(np.round(p / (size * tol)).astype(np.int64), axis=0, return_index=True, return_inverse=True)
    return p[first], idx.reshape(-1, 3)


def flats(V, F, lean, least):
    """the flat faces: (axis, sign, triangles, area) of every connected patch that looks along an axis within `lean` degrees; least: the smallest, in the
    piece's own unit of area"""
    f = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
    area = np.linalg.norm(f, axis=1) / 2
    n = f / np.maximum(2 * area[:, None], 1e-30)
    e = np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), axis=1)
    t = np.tile(np.arange(len(F)), 3)
    o = np.lexsort((e[:, 1], e[:, 0]))
    e, t = e[o], t[o]
    same = (e[1:] == e[:-1]).all(1)
    a, b = t[:-1][same], t[1:][same]
    out = []
    for axis in range(3):
        for sign in (1, -1):
            g = sign * n[:, axis] > np.cos(np.radians(lean))
            k = g[a] & g[b]
            _, lab = connected_components(coo_matrix((np.ones(k.sum()), (a[k], b[k])), shape=(len(F), len(F))), directed=False)
            big = np.bincount(lab[g], area[g], lab.max() + 1)
            out += [(axis, sign, np.where((lab == c) & g)[0], big[c]) for c in np.where(big > least)[0]]
    return out


def _terms(p, axis):
    b, c = [p[:, i] for i in range(3) if i != axis]
    a = p[:, axis]
    return np.stack([b, c, b * b, b * c, c * c, b**3, b * b * c, b * c * c, c**3, a * b, a * c], 1)


def unbend(V, F, lean=16, least=4e-4, rounds=3, ridge=1e-3, say=None):
    """V (n, 3) points, F (m, 3) triangles -> the points, straightened; the box they fill stays the same.
    least: the smallest flat face that counts, as a share of the whole surface. say(axis, before, after): root mean square distance from the planes"""
    V = np.asarray(V, np.float64).copy()
    lo, hi = V.min(0), V.max(0)
    mid, half = (lo + hi) / 2, (hi - lo).max() / 2
    for _ in range(rounds):
        whole = np.linalg.norm(np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]), axis=1) / 2
        patches = flats(V, F, lean, least * whole.sum())
        C, W = V[F].mean(1), V.copy()
        for axis in range(3):
            mine = [p for p in patches if p[0] == axis]
            if not mine:
                continue
            t = np.concatenate([p[2] for p in mine])
            who = np.concatenate([np.full(len(p[2]), i) for i, p in enumerate(mine)])
            own = np.sqrt(whole[t] / whole.sum())
            B = _terms((C[t] - mid) / half, axis)
            y = (C[t, axis] - mid[axis]) / half
            w = own
            for _ in range(4):  # what lies far off its plane (a knob, a step taken for a face) counts less and less
                m = np.bincount(who, w * w, len(mine))
                yb = y - (np.bincount(who, w * w * y, len(mine)) / m)[who]
                Bb = B - np.stack([np.bincount(who, w * w * B[:, k], len(mine)) / m for k in range(B.shape[1])], 1)[who]
                A = np.concatenate([Bb * w[:, None], ridge * np.eye(B.shape[1])])
                k = np.linalg.lstsq(A, np.concatenate([-yb * w, np.zeros(B.shape[1])]), rcond=None)[0]
                off = np.abs(yb + Bb @ k)
                w = own / np.sqrt(1 + (off / (np.median(off) * 3 + 1e-6)) ** 2)
            W[:, axis] += half * _terms((V - mid) / half, axis) @ k
            if say:
                say(axis, half * np.sqrt(np.average(yb**2, weights=w * w)), half * np.sqrt(np.average(off**2, weights=w * w)))
        a, b = W.min(0), W.max(0)
        V = lo + (W - a) / (b - a) * (hi - lo)
    return V


def straight(soup, **k):
    """a soup (soup.py) made straight; its normals turn with it"""
    V, F = weld(soup.P)
    W = unbend(V, F, **k)
    # the change is smooth, so a corner's normal turns by the inverse transpose of its triangle's own change
    a, b = V[F], W[F]
    frame = lambda t: np.stack([t[:, 1] - t[:, 0], t[:, 2] - t[:, 0], np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0])], 1)  # noqa: E731
    A, B = frame(a), frame(b)
    A[:, 2] /= np.maximum(np.linalg.norm(A[:, 2], axis=1, keepdims=True), 1e-12)
    B[:, 2] /= np.maximum(np.linalg.norm(B[:, 2], axis=1, keepdims=True), 1e-12)
    ok = np.abs(np.linalg.det(A)) > 1e-14
    N = soup.N.astype(np.float64).copy()
    M = np.linalg.solve(A[ok], B[ok])  # rows: p' = p M
    N[ok] = np.einsum("nij,nkj->nki", np.linalg.inv(M), N[ok])
    N /= np.maximum(np.linalg.norm(N, axis=2, keepdims=True), 1e-12)
    return type(soup)(b.astype(np.float32), N.astype(np.float32), soup.UV)

"""What the rules need to know about the four generated pieces, and the piece-wise changes of size that leave their stones alone."""

import numpy as np
import soup as S


def spread(s, axis, at, to):
    """a piece-wise change of size along one axis: the planes `at` go to `to`, what lies between two planes is stretched evenly"""

    def f(p):
        q = p.copy()
        v = p[:, axis]
        k = np.clip(np.searchsorted(at, v, side="right") - 1, 0, len(at) - 2)
        a, b = np.asarray(at, float), np.asarray(to, float)
        q[:, axis] = b[k] + (v - a[k]) / (a[k + 1] - a[k]) * (b[k + 1] - b[k])
        return q

    return s.moved(f)


def shorter(s, axis, a, b, lap=0.04):
    """take away what lies between the planes a and b and close the gap: what lies below a comes up to it (the middle of a wall that is too thick).
    lap: how far the two halves reach into each other, so that no crack opens between them when they are lightened"""
    lo = s.cut(axis, a + lap, -1)
    step = np.zeros(3, np.float32)
    step[axis] = b - a
    return S.Soup(lo.P + step, lo.N, lo.UV) + s.cut(axis, b, 1)


def longer(s, axis, a, b, times):
    """repeat what lies between the planes a and b, so many times in all (a ladder's middle, a beam's)"""
    lo, mid, hi = s.cut(axis, a, -1), s.slab(axis, a, b), s.cut(axis, b, 1)
    step = np.zeros(3, np.float32)
    step[axis] = b - a
    out = lo
    for i in range(times):
        m = mid
        if i % 2:  # every other one turned over, end for end
            P, N = mid.P.copy(), mid.N.copy()
            P[:, :, axis] = a + b - P[:, :, axis]
            N[:, :, axis] *= -1
            m = S.Soup(P[:, ::-1], N[:, ::-1], mid.UV[:, ::-1])
        out = out + S.Soup(m.P + step * i, m.N, m.UV)
    return out + S.Soup(hi.P + step * (times - 1), hi.N, hi.UV)


def sized(s, box, keep=None):
    """fit into a box ((x0, y0, z0), (x1, y1, z1)); keep: which axis' scale to use for all three (None: each its own)"""
    lo, hi = s.box()
    a, b = np.asarray(box[0], float), np.asarray(box[1], float)
    k = (b - a) / (hi - lo)
    if keep is not None:
        k = np.full(3, k[keep])
    return s.moved(lambda p: (p - (lo + hi) / 2) * k + (a + b) / 2)


def seen(s, pitch=4.0, lift=2e-3, n=48, low=-0.35):
    """a merlon with its piece of sill, `pitch` long and open at both ends and below, without the triangles that no eye can reach when it stands between
    its like: what two halves pushed into each other hide inside. low: from how far below one may look"""
    i = np.arange(n) + 0.5
    y = 1 - i / n * (1 - low)
    a = np.pi * (1 + 5**0.5) * i
    d = np.stack([np.cos(a) * np.sqrt(1 - y * y), y, np.sin(a) * np.sqrt(1 - y * y)], 1)
    g = np.cross((s.P[:, 1] - s.P[:, 0]).astype(np.float64), (s.P[:, 2] - s.P[:, 0]).astype(np.float64))
    floor = np.array([[(-20, 0, -20), (20, 0, -20), (20, 0, 20)], [(-20, 0, -20), (20, 0, 20), (-20, 0, 20)]], np.float64) + [0, 1e-3, 0]
    B = np.concatenate([s.P + np.array([k * pitch, 0, 0]) for k in (-2, -1, 0, 1, 2)] + [floor])
    A, e1, e2 = B[:, 0], B[:, 1] - B[:, 0], B[:, 2] - B[:, 0]
    g /= np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-12)
    ok = np.zeros(len(s), bool)
    for b in ((1 / 3, 1 / 3, 1 / 3), (0.7, 0.15, 0.15), (0.15, 0.7, 0.15), (0.15, 0.15, 0.7)):
        o = (s.P * np.array(b)[None, :, None]).sum(1)
        for v in d:
            k = ~ok & (g @ v > 0.02)
            if not k.any():
                continue
            q = o[k] + g[k] * lift + [0, 2e-3, 0]
            h = np.cross(v, e2)
            det = np.where(np.abs((e1 * h).sum(1)) < 1e-12, 1e-12, (e1 * h).sum(1))
            t = q[:, None] - A[None]
            u = np.einsum("rtk,tk->rt", t, h) / det
            w = np.cross(t, e1[None])
            m = np.einsum("rtk,k->rt", w, v) / det
            r = np.einsum("rtk,tk->rt", w, e2) / det
            hit = ((u > 0) & (m > 0) & (u + m < 1) & (r > 1e-4)).any(1)
            ok[np.flatnonzero(k)[~hit]] = True
    return s.pick(ok)

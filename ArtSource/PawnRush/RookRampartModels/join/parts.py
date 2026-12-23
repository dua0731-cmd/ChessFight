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

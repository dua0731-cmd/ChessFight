"""Orthographic z-buffer of the triangle model: height, triangle, barycentrics; colour sampled from a sheet."""

import numpy as np
from PIL import Image


def raster(P, F, lo, hi, step, sign=1, mask=None):
    """P (n,3) with P[:,2] the height; sign +1 seen from above, -1 from below. Returns tri (h,w) -1 none, bary (h,w,3), z."""
    w, h = int((hi[0] - lo[0]) / step), int((hi[1] - lo[1]) / step)
    T = np.full((h, w), -1, np.int32)
    Z = np.full((h, w), -1e9)
    B = np.zeros((h, w, 3))
    X = (P[:, 0] - lo[0]) / step - 0.5
    Y = (P[:, 1] - lo[1]) / step - 0.5
    H = P[:, 2] * sign
    for i, (a, b, c) in enumerate(F):
        if mask is not None and not mask[i]:
            continue
        xa, xb, xc, ya, yb, yc = X[a], X[b], X[c], Y[a], Y[b], Y[c]
        x0, x1 = max(0, int(np.ceil(min(xa, xb, xc)))), min(w - 1, int(np.floor(max(xa, xb, xc))))
        y0, y1 = max(0, int(np.ceil(min(ya, yb, yc)))), min(h - 1, int(np.floor(max(ya, yb, yc))))
        if x1 < x0 or y1 < y0:
            continue
        d = (yb - yc) * (xa - xc) + (xc - xb) * (ya - yc)
        if abs(d) < 1e-9:
            continue
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
        u = ((yb - yc) * (gx - xc) + (xc - xb) * (gy - yc)) / d
        v = ((yc - ya) * (gx - xc) + (xa - xc) * (gy - yc)) / d
        q = 1 - u - v
        ok = (u >= -1e-6) & (v >= -1e-6) & (q >= -1e-6)
        if not ok.any():
            continue
        z = u * H[a] + v * H[b] + q * H[c]
        s = (slice(y0, y1 + 1), slice(x0, x1 + 1))
        ok &= z > Z[s]
        Z[s] = np.where(ok, z, Z[s])
        T[s] = np.where(ok, i, T[s])
        B[s] = np.where(ok[..., None], np.stack([u, v, q], -1), B[s])
    return T, B, Z * sign


def sample(T, B, UV, img):
    h, w = img.shape[:2]
    out = np.zeros(T.shape + (img.shape[2],), img.dtype)
    ok = T >= 0
    uv = (UV[T[ok]] * B[ok][..., None]).sum(1)
    x = np.clip((uv[:, 0] * w).astype(int), 0, w - 1)
    y = np.clip(((1 - uv[:, 1]) * h).astype(int), 0, h - 1)
    out[ok] = img[y, x]
    return out

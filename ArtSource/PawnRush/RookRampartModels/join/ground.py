"""Ground out of small ordered pictures without a repeat to be seen: every spot mixes three randomly shifted and turned looks at the picture."""

import numpy as np


def linear(im):
    c = np.asarray(im, np.float32) / 255
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def srgb8(c):
    c = np.maximum(c, 0)
    return (np.where(c <= 0.0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - 0.055) * 255 + 0.5).clip(0, 255).astype(np.uint8)


def scattered(pic, X, Z, size, cell=0.45, sharp=6, seed=1):
    """pic: linear (h, w, 3), `size` metres across; X, Z: where to look (metres, any shape) -> colours. cell: how large one look is, part of `size`"""
    h, w = pic.shape[:2]
    mean = pic.reshape(-1, 3).mean(0)
    s = 1 / (size * cell)
    u, v = X * s, Z * s
    a, b = u - v / np.sqrt(3), v * 2 / np.sqrt(3)  # a grid of triangles
    ia, ib = np.floor(a).astype(np.int64), np.floor(b).astype(np.int64)
    fa, fb = a - ia, b - ib
    up = fa + fb < 1
    out, W2, W = 0, 0, 0
    for k in range(3):
        if k == 0:
            i, j, t = np.where(up, ia, ia + 1), np.where(up, ib, ib + 1), np.where(up, 1 - fa - fb, fa + fb - 1)
        elif k == 1:
            i, j, t = np.where(up, ia + 1, ia), np.where(up, ib, ib + 1), np.where(up, fa, 1 - fa)
        else:
            i, j, t = np.where(up, ia, ia + 1), np.where(up, ib + 1, ib), np.where(up, fb, 1 - fb)
        q = (i * 73856093 ^ j * 19349663 ^ seed * 83492791) & 0x7FFFFFFF
        r = [((q * m) % 1000003) / 1000003 for m in (48271, 69621, 40692)]
        an = r[2] * 2 * np.pi
        c, d = np.cos(an), np.sin(an)
        # looks stay clear of the picture's own edge: the piece shown lies inside it
        x, z = X - (i + j / 2) / s, Z - (j * np.sqrt(3) / 2) / s
        px, pz = (c * x - d * z) / size + 0.5 + (r[0] - 0.5) * (1 - 2 * cell), (d * x + c * z) / size + 0.5 + (r[1] - 0.5) * (1 - 2 * cell)
        n = np.clip(t, 0, 1).astype(np.float32) ** sharp
        out = out + n[..., None] * (pic[(pz * h).astype(int).clip(0, h - 1), (px * w).astype(int).clip(0, w - 1)] - mean)
        W, W2 = W + n, W2 + n * n
    return mean + out / np.sqrt(np.maximum(W2, 1e-12))[..., None]

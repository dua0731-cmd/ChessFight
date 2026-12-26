"""Ground out of small ordered pictures without a repeat to be seen: every spot mixes three randomly shifted and turned looks at the picture. The game does
this for every pixel (Assets/Art/RookRampart/Shaders/RR_Ground.shader); here it is for the look pictures."""

import numpy as np


def linear(im):
    c = np.asarray(im, np.float32) / 255
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def srgb8(c):
    c = np.maximum(c, 0)
    return (np.where(c <= 0.0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - 0.055) * 255 + 0.5).clip(0, 255).astype(np.uint8)


def shrunk(pic, n):
    """a picture (h, w, 3) that repeats, n texels wide: each the mean of what it covers"""
    from PIL import Image

    if n >= pic.shape[1]:
        return pic
    m = max(int(round(n)), 1)
    return np.stack([np.asarray(Image.fromarray(pic[..., k]).resize((m, m), Image.BOX)) for k in range(3)], -1)


def scattered(pic, X, Z, size, turn=np.pi, px=0.0, cell=0.6, sharp=6, seed=1):
    """pic: linear (h, w, 3), it repeats and is `size` metres across, its upper edge looks north; X, Z: where to look (metres, any shape) -> colours.
    turn: how far a look may be turned (radians); px: metres between two spots, so that nothing finer than that flickers; cell: how large one look is, part
    of `size`"""
    pic = shrunk(np.asarray(pic, np.float32), size / px) if px else pic
    h, w = pic.shape[:2]
    mean = pic.reshape(-1, 3).mean(0)
    s = 1 / (size * cell)
    u, v = X * s, Z * s
    a, b = u - v / np.sqrt(3), v * 2 / np.sqrt(3)  # a grid of triangles
    ia, ib = np.floor(a).astype(np.int64), np.floor(b).astype(np.int64)
    fa, fb = a - ia, b - ib
    up = fa + fb < 1
    out, W2 = 0, 0
    for k in range(3):
        if k == 0:
            i, j, t = np.where(up, ia, ia + 1), np.where(up, ib, ib + 1), np.where(up, 1 - fa - fb, fa + fb - 1)
        elif k == 1:
            i, j, t = np.where(up, ia + 1, ia), np.where(up, ib, ib + 1), np.where(up, fa, 1 - fa)
        else:
            i, j, t = np.where(up, ia, ia + 1), np.where(up, ib + 1, ib), np.where(up, fb, 1 - fb)
        q = (i * 73856093 ^ j * 19349663 ^ seed * 83492791) & 0x7FFFFFFF
        r = [((q * m) % 1000003) / 1000003 for m in (48271, 69621, 40692)]
        an = (r[2] * 2 - 1) * turn
        c, d = np.cos(an), np.sin(an)
        px_, pz = (c * X - d * Z) / size + r[0], (d * X + c * Z) / size + r[1]
        n = np.clip(t, 0, 1).astype(np.float32) ** sharp
        out = out + n[..., None] * (pic[((1 - pz % 1) * h).astype(int).clip(0, h - 1), (px_ % 1 * w).astype(int).clip(0, w - 1)] - mean)
        W2 = W2 + n * n
    return mean + out / np.sqrt(np.maximum(W2, 1e-12))[..., None]

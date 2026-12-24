"""The six material sheets (../concept/pieces.py, `sheets`) made into pictures that repeat without a seam, for what no single piece covers: panels, coves,
the walls' ivory, the floor, the carpet, linings. Every point of a tile is the painted sheet's own; nothing is drawn here.

A sheet is laid over itself by a strip at its edges, and the strip is cut along the way where the two layers differ least (as when wallpaper is cut double).
Its slow drift of light is taken out before that, so that a wall of many tiles shows no pattern of light and dark.

    python tiles.py            writes <work>/tiles/<name>.npz and a sheet of 3 x 3 repeats to look at
"""

import os
import sys

import numpy as np
import tone as C
from PIL import Image
from scipy.ndimage import gaussian_filter, zoom
from where import OUT, SHEETS, VIEWS, out

SIZE = 1024
#            metres one tile covers, what its middle becomes (sRGB; None: as painted), how much of its own light and dark stays, how deep its relief
TILES = {
    "mahogany": (3.2, C.STUFF["wood"], 0.55, 0.30),
    "velvet": (1.6, C.STUFF["crimson"], 0.8, 0.30),
    "satin": (2.4, C.STUFF["ivory"], 1.0, 0.30),
    "plaster": (4.0, (246, 226, 206), 1.0, 0.15),
    "marble_cream": (4.0, (236, 222, 205), 1.0, 0.0),
    "marble_red": (4.0, (138, 48, 46), 1.0, 0.0),
}


def _cheapest(cost):
    """for every row the column of the cheapest way down through cost (rows, columns)"""
    h, w = cost.shape
    best, came = cost[0].copy(), np.zeros((h, w), int)
    for y in range(1, h):
        three = np.stack([np.r_[np.inf, best[:-1]], best, np.r_[best[1:], np.inf]])
        k = three.argmin(0)
        came[y] = np.arange(w) + k - 1
        best = cost[y] + three[k, np.arange(w)]
    x = np.empty(h, int)
    x[-1] = best.argmin()
    for y in range(h - 1, 0, -1):
        x[y - 1] = came[y, x[y]]
    return x


def closed(a, lap, soft=3.0):
    """a (h, w, 3) floats -> (h, w - lap, 3) that runs on from its right edge to its left one without a seam"""
    w = a.shape[1]
    here, there = a[:, :lap], a[:, w - lap :]  # the strip's two layers: the left edge's and what lies past the right edge
    d = gaussian_filter(((here - there) ** 2).sum(2), 1.5)
    d[:, : lap // 8] += d.max()
    d[:, -(lap // 8) :] += d.max()
    x = _cheapest(np.concatenate([d, d[: d.shape[0] // 4]]))[: d.shape[0]]
    mask = (np.arange(lap)[None] >= x[:, None]).astype(np.float32)
    mask = gaussian_filter(mask, (soft / 2, soft))[..., None]
    return np.concatenate([there * (1 - mask) + here * mask, a[:, lap : w - lap]], 1)


def flat(c, wide):
    """the slow drift of light and colour taken out of a picture (linear); found on a small copy of it"""
    small = c[::8, ::8]
    mid = np.stack([zoom(gaussian_filter(small[..., i], wide / 8, mode="reflect"), np.array(c.shape[:2]) / small.shape[:2], order=1) for i in range(3)], -1)
    return c * np.median(small, (0, 1)) / np.maximum(mid, 1e-5)


def resized(pic, size):
    """a tile made smaller so that its edges still meet"""
    n, rim = pic.shape[0], 32
    wide = Image.fromarray(np.pad(pic, ((rim, rim), (rim, rim), (0, 0)), mode="wrap"))
    return np.asarray(wide.resize((size, size), Image.LANCZOS, box=(rim, rim, rim + n, rim + n)))


def relief(lum, deep):
    """a normal picture (OpenGL, tangent space) from the painted light and dark of a seamless tile: the weave, the grain, the pits"""
    h = gaussian_filter(lum, 0.7, mode="wrap") - gaussian_filter(lum, 12, mode="wrap")
    h = h / max(h.std(), 1e-6) * deep
    gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / 2
    gy = (np.roll(h, 1, 0) - np.roll(h, -1, 0)) / 2  # rows run down, the picture's v up
    n = np.stack([-gx, -gy, np.ones_like(h)], -1)
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return ((n * 0.5 + 0.5) * 255 + 0.5).astype(np.uint8)


def tile(name):
    """(colour, relief or None) of a sheet, SIZE square, bytes"""
    metres, to, contrast, deep = TILES[name]
    pic = np.asarray(Image.open(os.path.join(SHEETS, name + ".jpg")).convert("RGB"))
    rim = pic.shape[0] // 60
    c = flat(C.linear(pic[rim:-rim, rim:-rim]), pic.shape[0] / 7)
    lap = c.shape[0] // 6
    c = closed(c, lap)
    c = closed(c.transpose(1, 0, 2), lap).transpose(1, 0, 2)
    mid = np.median(c, (0, 1))
    if to is not None:
        c = C.linear(np.array(to)) * (c / mid) ** contrast
    pic = resized(C.srgb8(c), SIZE)
    small = resized(pic, SIZE // 2)
    return pic, relief(C.linear(small) @ np.array([0.2126, 0.7152, 0.0722], np.float32), deep) if deep else None


def checker(squares=4, seed=5):
    """the hall's floor: squares of cream and red marble by turns, each cut from another spot of its sheet, with a fine joint; SIZE * 2 wide, eight metres"""
    size = 2 * SIZE // squares
    r = np.random.default_rng(seed)
    sheets = [np.asarray(Image.fromarray(load(n)[0])) for n in ("marble_cream", "marble_red")]
    out = np.empty((size * squares, size * squares, 3), np.uint8)
    rim = np.minimum(np.arange(size), np.arange(size)[::-1])
    rim = np.minimum(rim[:, None], rim[None])
    k = np.interp(rim, [0, 2, 4, 7], [0.62, 0.70, 1.05, 1.0])[..., None]
    for y in range(squares):
        for x in range(squares):
            m = np.roll(sheets[(x + y) % 2], r.integers(0, SIZE, 2), (0, 1))[:size, :size]
            m = np.rot90(m, 2 * r.integers(0, 2))
            out[y * size : (y + 1) * size, x * size : (x + 1) * size] = C.srgb8(C.linear(m) * k * r.uniform(0.93, 1.06))
    h = np.interp(rim, [0, 3, 6], [0.0, 0.4, 1.0])
    h = np.tile(h, (squares, squares))
    gy, gx = np.gradient(h)
    n = np.stack([-gx, gy, np.ones_like(h)], -1)
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return out, ((n * 0.5 + 0.5) * 255 + 0.5).astype(np.uint8)[::2, ::2]


def views():
    """the four painted views through the windows in one picture, two by two (hall.sky cuts them up)"""
    out = np.empty((2 * SIZE, 2 * SIZE, 3), np.uint8)
    for i, n in enumerate(("park_a", "lake_a", "park_b", "lake_b")):
        im = Image.open(os.path.join(VIEWS, "view_" + n + ".jpg")).convert("RGB").resize((SIZE, SIZE), Image.LANCZOS)
        out[i // 2 * SIZE : (i // 2 + 1) * SIZE, i % 2 * SIZE : (i % 2 + 1) * SIZE] = np.asarray(im)
    return out


def load(name):
    z = np.load(os.path.join(OUT, "tiles", name + ".npz"))
    return z["base"], (z["normal"] if "normal" in z.files else None)


def main(names):
    os.makedirs(out("tiles"), exist_ok=True)
    row = []
    for n in names or TILES:
        base, normal = tile(n)
        np.savez(out("tiles/" + n + ".npz"), base=base, **({} if normal is None else {"normal": normal}))
        row.append(np.tile(np.asarray(Image.fromarray(base).resize((256, 256), Image.LANCZOS)), (3, 3, 1)))
        edge = np.abs(base[:, 0].astype(int) - base[:, -1]).mean(), np.abs(base[0].astype(int) - base[-1]).mean()
        inner = np.abs(np.diff(base.astype(int), axis=1)).mean(), np.abs(np.diff(base.astype(int), axis=0)).mean()
        print("%-13s across the seam %.1f and %.1f, inside %.1f and %.1f" % (n, *edge, *inner))
    if not names:
        base, normal = checker()
        np.savez(out("tiles/marble.npz"), base=base, normal=normal)
        Image.fromarray(base).resize((768, 768), Image.LANCZOS).save(out("tiles/floor.jpg"), quality=90)
        np.savez(out("tiles/sky.npz"), base=views())
    k = (len(row) + 2) // 3
    row += [np.zeros_like(row[0])] * (3 * k - len(row))
    Image.fromarray(np.concatenate([np.concatenate(row[3 * i : 3 * i + 3], 1) for i in range(k)])).save(out("tiles/look.jpg"), quality=90)


if __name__ == "__main__":
    main(sys.argv[1:])

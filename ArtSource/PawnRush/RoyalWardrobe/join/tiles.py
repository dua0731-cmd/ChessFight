"""The material sheets of the approved concept art's stuffs (walnut, ink-blue paint, crimson and claret velvet, two marbles, the ceiling's cream) made into pictures
that repeat without a seam, for what no single piece covers: boards, walls, the floor, the ceiling. Every point of a tile is the painted sheet's own; nothing is
drawn here.

A sheet is laid over itself by a strip at its edges, and the strip is cut along the way where the two layers differ least (as when wallpaper is cut double).
Its slow drift of light is taken out before that, so that a wall of many tiles shows no pattern of light and dark.

    python tiles.py            writes <work>/game/tiles/<name>.npz and a sheet of 3 x 3 repeats to look at
"""

import os
import sys

import numpy as np
import tone as C
from PIL import Image
from scipy.ndimage import gaussian_filter, zoom
from where import OUT, SHEETS, out

SIZE = 1024
#            its sheet, what its middle becomes (sRGB), how much of its own light and dark stays, how deep its relief
TILES = {
    "walnut": ("walnut", (102, 55, 36), 1.15, 0.25),
    "ink": ("ink", (43, 58, 96), 1.6, 0.18),
    "crimson": ("crimson", (98, 21, 33), 1.0, 0.30),
    "claret": ("crimson", (91, 27, 62), 1.0, 0.30),
    "marble_cream": ("marble_cream", (230, 217, 198), 2.4, 0.0),
    "marble_ink": ("marble_ink", (42, 51, 80), 1.6, 0.0),
    "plaster": ("marble_cream", (233, 220, 198), 0.35, 0.10),
}

# the same sheet in another tone (linear, what its colour is multiplied with): the closets' dark insides, the fields between the vault's beams
TINTED = {"walnut_dark": ("walnut", (0.26, 0.27, 0.34)), "plaster_deep": ("plaster", (0.78, 0.72, 0.68))}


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
    sheet, to, contrast, deep = TILES[name]
    pic = np.asarray(Image.open(os.path.join(SHEETS, "sheet_" + sheet + ".png")).convert("RGB"))
    rim = pic.shape[0] // 60
    c = flat(C.linear(pic[rim:-rim, rim:-rim]), pic.shape[0] / 7)
    lap = c.shape[0] // 6
    soft = 40.0 if "marble" in name else 3.0  # stone's clouds would show a sharp cut, the thread of a cloth or the grain of wood a wide one
    c = closed(c, lap, soft)
    c = closed(c.transpose(1, 0, 2), lap, soft).transpose(1, 0, 2)
    c = C.linear(np.array(to)) * (c / np.median(c, (0, 1))) ** contrast
    pic = resized(C.srgb8(c), SIZE)
    small = resized(pic, SIZE // 2)
    return pic, relief(C.linear(small) @ np.array([0.2126, 0.7152, 0.0722], np.float32), deep) if deep else None


def checker(squares=8, seed=5):
    """the hall's floor: squares of cream and ink-blue marble by turns, each cut from another spot of its sheet, with a fine joint; SIZE * 2 wide. Both
    darker than the sheets are, as in the concept: a floor for people to be seen on"""
    size = 2 * SIZE // squares
    r = np.random.default_rng(seed)
    sheets = [load(n)[0] for n in ("marble_cream", "marble_ink")]
    out = np.empty((size * squares, size * squares, 3), np.uint8)
    rim = np.minimum(np.arange(size), np.arange(size)[::-1])
    rim = np.minimum(rim[:, None], rim[None])
    k = np.interp(rim, [0, 1, 3, 5], [0.45, 0.55, 1.03, 1.0])[..., None]
    for y in range(squares):
        for x in range(squares):
            m = np.roll(sheets[(x + y) % 2], r.integers(0, SIZE, 2), (0, 1))[:size, :size]
            m = np.rot90(m, r.integers(0, 4))
            to = (np.array((180, 168, 158)), np.array((60, 77, 112)))[(x + y) % 2]
            c = C.linear(m)
            c = C.linear(to) * (c / np.median(c, (0, 1))) * k * r.uniform(0.94, 1.05)
            out[y * size : (y + 1) * size, x * size : (x + 1) * size] = C.srgb8(c)
    return out


def load(name):
    if name in TINTED:
        of, tint = TINTED[name]
        base, normal = load(of)
        return C.srgb8(C.linear(base) * np.float32(tint)), normal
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
        base = checker()
        np.savez(out("tiles/floor.npz"), base=base)
        row.append(np.asarray(Image.fromarray(base).resize((768, 768), Image.LANCZOS)))
    k = (len(row) + 3) // 4
    row += [np.zeros_like(row[0])] * (4 * k - len(row))
    Image.fromarray(np.concatenate([np.concatenate(row[4 * i : 4 * i + 4], 1) for i in range(k)])).save(out("tiles/look.jpg"), quality=90)


if __name__ == "__main__":
    main(sys.argv[1:])

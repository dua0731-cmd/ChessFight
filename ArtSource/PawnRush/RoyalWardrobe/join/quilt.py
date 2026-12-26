"""The quilting in the chests' open lids. The generated chest, drawn out to the grey box's 17 m, has pillows of 3 x 3.5 m; the concept art's are half as wide. So one of its
own pillows is measured (the one between four buttons in the middle of its lid) and laid over the lid again in the size the concept art has, with a gold button where the
seams cross. Its shape is the generated one: nothing is modelled here.

    python quilt.py           <work>/game/quilt.npz (the pillow), <work>/game/tiles/quilt.npz (one period of it as a picture: crimson velvet, its folds)
"""

import kit as K
import numpy as np
import stuff as T
import tone as C
from numba import njit
from PIL import Image
from scipy.ndimage import gaussian_filter, map_coordinates
from shapes import METRES, ball, fine, near, tube
from where import out

import soup as S

WIDE, TALL, DEEP = 1.5, 1.66, 0.40  # a pillow from button to button along the lid and up it, how deep its seams lie (metres)
EDGE = 0.67  # how far the velvet ends before the chest's end
CORD = (0.085, 0.05, 0.20)  # the corded seam all round it: its half thickness, how far inside the velvet's edge it lies, how far behind the pillows' crest
FOOT, HEAD, CORNER = 8.67, 14.45, 0.9  # the velvet's lower and upper edge, its upper corners' radius, at a chest whose walls' top lies at 8.4
BUTTON = 0.085
CORNERS = ((1.60, 11.95), (3.18, 13.55), (3.18, 9.98), (4.80, 11.95))  # the buttons round the measured pillow: left, top, bottom, right (z along the lid, y)
N = 65
_cell = []


@njit(cache=True)
def _seen(Z, Y, X, z0, y0, px, w, h):
    """the lid as seen from the lane: how far off (x) its surface is, on a grid of px a metre"""
    d = np.full((h, w), 1e9, np.float32)
    for t in range(len(Z)):
        a, b = (Z[t] - z0) * px, (Y[t] - y0) * px
        area = (a[1] - a[0]) * (b[2] - b[0]) - (a[2] - a[0]) * (b[1] - b[0])
        if abs(area) < 1e-12:
            continue
        for y in range(max(int(np.ceil(b.min())), 0), min(int(np.floor(b.max())), h - 1) + 1):
            for x in range(max(int(np.ceil(a.min())), 0), min(int(np.floor(a.max())), w - 1) + 1):
                p = ((x - a[0]) * (b[2] - b[0]) - (a[2] - a[0]) * (y - b[0])) / area
                q = ((a[1] - a[0]) * (y - b[0]) - (x - a[0]) * (b[1] - b[0])) / area
                if p >= -1e-6 and q >= -1e-6 and p + q <= 1 + 1e-6:
                    d[y, x] = min(d[y, x], (1 - p - q) * X[t, 0] + p * X[t, 1] + q * X[t, 2])
    return d


def measure():
    """the pillow: N x N heights, 0 in its four corners .. 1, along its two pairs of seams; its edges are made alike, so that one lies against the next"""
    s = K.MAKERS["chest"](T.raw("chest").soup)
    P = s.P.astype(np.float64)
    P = P[(P[..., 0].min(1) > 0.8) & (P[..., 1].max(1) > 8.0)]
    px = 100
    d = _seen(P[..., 2], P[..., 1], P[..., 0], 0.0, 8.0, px, 600, 700)
    a, b = np.meshgrid(np.linspace(0, 1, N), np.linspace(0, 1, N), indexing="ij")
    left, top, bottom, right = (np.array(q)[:, None, None] for q in CORNERS)
    z, y = left * (1 - a) * (1 - b) + top * a * (1 - b) + bottom * (1 - a) * b + right * a * b
    x = map_coordinates(d, [(y - 8.0) * px, z * px], order=1)
    f = -x
    f = (f + f.T) / 2  # above and below alike: the pillow the kit made hangs a little
    f = f - (f[0, 0] * (1 - a) * (1 - b) + f[-1, 0] * a * (1 - b) + f[0, -1] * (1 - a) * b + f[-1, -1] * a * b)
    e = np.mean([q for r in (f[0], f[-1], f[:, 0], f[:, -1]) for q in (r, r[::-1])], 0)
    down = f[0] - e, f[-1] - e, f[:, 0] - e, f[:, -1] - e
    f = f - ((1 - a) * down[0][None] + a * down[1][None] + (1 - b) * down[2][:, None] + b * down[3][:, None])
    f = gaussian_filter(np.minimum(f, f[::-1, ::-1]), 1.0, mode="nearest")  # the kit set a stray button or two on it
    return np.clip(f / f.max(), 0, 1).astype(np.float32)


def cell():
    if not _cell:
        _cell.append(np.load(out("quilt.npz"))["cell"])
    return _cell[0]


def pillow(u, v):
    """how high the quilting stands at u pillows along and v up: 0 at a button .. 1"""
    a, b = u + v, u - v
    return map_coordinates(cell(), [(a % 1.0) * (N - 1), (b % 1.0) * (N - 1)], order=1, mode="nearest")


def sheet(size=1024):
    """one period of it: (colour: the crimson tile, darker down in the seams; its folds and the velvet's own grain as a normal picture)"""
    base, grain = (np.load(out("tiles/crimson.npz"))[k] for k in ("base", "normal"))
    u = (np.arange(size) + 0.5) / size
    U, V = np.meshgrid(u, u[::-1])
    e = 1.0 / size
    h = pillow(U, V)
    n = np.stack([-(pillow(U + e, V) - pillow(U - e, V)) / (2 * e * WIDE) * DEEP, -(pillow(U, V + e) - pillow(U, V - e)) / (2 * e * TALL) * DEEP, np.ones_like(h)], -1)
    small = np.asarray(Image.fromarray(grain).resize((size, size), Image.LANCZOS)).astype(np.float32) / 127.5 - 1
    n[..., :2] += small[..., :2] / np.maximum(small[..., 2:], 0.3)
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    pic = C.linear(np.asarray(Image.fromarray(base).resize((size, size), Image.LANCZOS)))
    shade = 0.2 + 0.8 * np.clip(h / 0.65, 0, 1) ** 0.75
    return C.srgb8(pic * shade[..., None]), ((n * 0.5 + 0.5) * 255 + 0.5).astype(np.uint8)


def inward(z, y, half):
    """how far inside the velvet's edge a point of the lid lies (metres; below 0: outside)"""
    a, b = np.abs(z) - (half - 0.33 * np.clip((11.0 - y) / 2.3, 0, 1) ** 1.5 - CORNER), y - (HEAD - CORNER)
    return np.minimum(CORNER - np.hypot(np.maximum(a, 0), np.maximum(b, 0)) - np.minimum(np.maximum(a, b), 0), y - FOOT)


def cord(half, lift):
    """a round cord of the same velvet laid along the quilting's edge, as upholsterers end it: pillows and border meet under it"""
    r, e, deep = CORD
    right = edge(half, e, (fine(24, 10), fine(9, 5)))
    n = int(2 * half / fine(0.5, 1.5))
    over, under = (np.stack([np.linspace(s * q[0], -s * q[0], n + 1)[1:-1], np.full(n - 1, q[1])], 1) for s, q in ((1, right[-1]), (-1, right[0])))
    z, y = np.concatenate([right, over, right[::-1] * (-1, 1), under]).T
    return tube(np.stack([2.85 - 0.03 * np.clip(y - 12.0, 0, 3) ** 1.5 + deep, y + lift, z], 1), r, "crimson", closed=True, n=fine(8, 5))


def edge(half, inside, m):
    """the velvet's outline, `inside` metres within it: (z, y) from its lower end on the one side up, over and down to the other; m: points along a side and round a corner"""
    y = np.linspace(FOOT + max(inside, 0), HEAD - CORNER, m[0])
    up = np.stack([half - 0.33 * np.clip((11.0 - y) / 2.3, 0, 1) ** 1.5 - inside, y], 1)
    a = np.radians(np.linspace(0, 90, m[1]))[1:]
    bow = np.stack([half - CORNER + (CORNER - inside) * np.cos(a), HEAD - CORNER + (CORNER - inside) * np.sin(a)], 1)
    return np.concatenate([up, bow])


def reveal(half, lift):
    """the short velvet wall all round the quilting, from the wooden border back to behind it. The generated chest has one, too, but where that chest was cut and drawn out it is
    torn, and one looked through it into the hall"""
    right = edge(half, 0.012, (fine(20, 8), fine(9, 5)))
    z, y = np.concatenate([right, right[::-1] * (-1, 1)]).T
    front, back = 3.05 - 0.17 * (y - 8.4) + 0.03, np.full_like(y, 3.8)  # the border's face leans out over the lane
    along = np.concatenate([[0], np.cumsum(np.hypot(np.diff(z), np.diff(y)))])
    way = np.stack([np.zeros_like(y), -np.gradient(z), np.gradient(y)], 1)  # toward the velvet's middle
    mid = np.stack([np.zeros_like(y), 11.5 - y, -z], 1)
    way *= np.where((way * mid).sum(1) < 0, -1, 1)[:, None]
    way /= np.linalg.norm(way, axis=1, keepdims=True)
    a, b = np.stack([front, y + lift, z], 1), np.stack([back, y + lift, z], 1)
    ta, tb = np.stack([along, front], 1), np.stack([along, back], 1)
    P = np.concatenate([np.stack([a[:-1], a[1:], b[1:]], 1), np.stack([a[:-1], b[1:], b[:-1]], 1)])
    N = np.concatenate([np.stack([way[:-1], way[1:], way[1:]], 1), np.stack([way[:-1], way[1:], way[:-1]], 1)])
    t = np.concatenate([np.stack([ta[:-1], ta[1:], tb[1:]], 1), np.stack([ta[:-1], tb[1:], tb[:-1]], 1)])
    wrong = (np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]) * N[:, 0]).sum(1) < 0
    P[wrong], N[wrong], t[wrong] = P[wrong][:, ::-1], N[wrong][:, ::-1], t[wrong][:, ::-1]
    return [("crimson", S.Soup(P.astype(np.float32), N.astype(np.float32), (t / METRES["crimson"]).astype(np.float32)))]


def backing(half, lift):
    """plain velvet close behind the quilting: where its seams run out under the border one would look through the lid and out of its open back"""
    x, y0, y1, z = 3.75, FOOT - 0.35 + lift, HEAD + 0.4 + lift, half + 0.3
    P = np.float32([(x, y0, -z), (x, y0, z), (x, y1, z), (x, y1, -z)])[[[0, 1, 2], [0, 2, 3]]]
    return [("crimson", S.Soup(P, np.broadcast_to(np.float32([-1, 0, 0]), P.shape).copy(), P[..., [2, 1]] / METRES["crimson"]))]


def lid(long, lift):
    """the velvet of a whole lid, about the middle of a chest `long` metres long whose lid is at +x; lift: how much higher its walls end than 8.4"""
    half = long / 2 - EDGE
    n = max(1, int(round(2 * half / WIDE)))
    wide, cut = 2 * half / n, fine(10, 4)
    i, j = np.arange(-(n * cut) // 2 - 1, (n * cut + 1) // 2 + 2), np.arange(-1, int((HEAD - FOOT) / TALL * cut) + 3)
    odd = 0.5 * (n % 2)  # a button or the middle of a pillow in the lid's middle: either way both ends alike
    u, v = np.meshgrid(i / cut + (odd if cut % 2 == 0 else 0), j / cut, indexing="ij")
    z, y = (u - odd) * wide, FOOT + v * TALL
    into = inward(z, y, half)
    round_ = np.clip(1 - into / 0.4, 0, 1)
    crest = 2.85 - 0.03 * np.clip(y - 12.0, 0, 3) ** 1.5
    x = crest + DEEP * (1 - pillow(u, v)) + 0.35 * (1 - np.sqrt(1 - round_**2)) + 0.6 * np.clip(-into, 0, 0.3)
    P = np.stack([x, y + lift, z], -1)
    # the smooth lid's normal: the folds are in the picture
    slope = np.where(y > 12.0, -0.045 * np.sqrt(np.clip(y - 12.0, 0, 3)), 0.0)
    m = np.stack([-np.ones_like(x), slope, 0 * x], -1)
    m /= np.linalg.norm(m, axis=-1, keepdims=True)
    t = np.stack([u, v], -1)
    a, b, c, d = (tuple(np.s_[k : k + x.shape[0] - 1] for k in (p,)) + (np.s_[q : q + x.shape[1] - 1],) for p, q in ((0, 0), (1, 0), (1, 1), (0, 1)))
    rising = (np.floor(2 * (u[a] + 1e-6)) + np.floor(2 * (v[a] + 1e-6))) % 2 < 1  # every quad is cut along the seam that is nearest to it
    out_ = []
    for on, faces in ((rising, ((a, b, c), (a, c, d))), (~rising, ((a, b, d), (b, c, d)))):
        for f in faces:
            k = on & (np.stack([into[q] for q in f]).max(0) > -0.12)
            out_.append([np.stack([w[q][k] for q in f], 1) for w in (P, m, t)])
    P, m, t = (np.concatenate([o[k] for o in out_]).astype(np.float32) for k in range(3))
    back = (np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]) * m[:, 0]).sum(1) < 0
    P[back], m[back], t[back] = P[back][:, ::-1], m[back][:, ::-1], t[back][:, ::-1]
    parts = [("quilt", S.Soup(P, m, t).clip(inward(P[..., 2], P[..., 1] - lift, half) - 0.02))] + cord(half, lift) + reveal(half, lift) + backing(half, lift)
    for a in range(-2 * n - 12, 2 * n + 13):
        for b in range(-2 * n - 12, 2 * n + 13):
            bu, bv = (a + b) / 2, (a - b) / 2
            zz, yy = (bu - odd) * wide, FOOT + bv * TALL
            if inward(np.float64(zz), np.float64(yy), half) > 0.22:
                parts += ball(BUTTON, (2.85 - 0.03 * max(yy - 12.0, 0) ** 1.5 + DEEP - 0.03, yy + lift, zz), "brass", fine(10, 5))
    return parts


if __name__ == "__main__":
    np.savez(out("quilt.npz"), cell=measure())
    base, normal = sheet()
    np.savez(out("tiles/quilt.npz"), base=base, normal=normal)
    Image.fromarray(np.concatenate([np.tile(base[::2, ::2], (1, 2, 1)), np.tile(normal[::2, ::2], (1, 2, 1))])).save(out("tiles/quilt.jpg"), quality=90)
    parts = lid(17.0, 0.0)
    print(sum(len(s) for _, s in parts), "triangles, velvet", len(parts[0][1]), "in", near())

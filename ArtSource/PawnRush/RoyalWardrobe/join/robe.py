"""The king's robe that covers the ironing board: one garment of 18 x 23 m. Its long folds are the rows the grey box raises and lowers (RoyalWardrobeRules.Irons.cs): they
stand up, lie flat under an iron and come back after it, in the game as a function of the course's clock. So the cloth is no model but a sheet the game moves
(RoyalWardrobeRobe.cs); this file lays the sheet out, makes its pictures and writes both. What does not move (the fur along the edge, the collar, the sleeves, the
buttons) is a model like the others.

    python robe.py            <work>/game/atlas/robe.npz, <work>/game/robe.bytes, and a picture to look at

heights(t) is the game's own calculation once more, for the previews.
"""

import math
import struct

import kit as K
import numpy as np
import tiles
import tone as C
from PIL import Image
from scipy.ndimage import gaussian_filter, map_coordinates
from scipy.spatial import cKDTree
from shapes import METRES, fine
from where import OUT, out

import soup as S

# ---- the board and its rules (RoyalWardrobeRules.Irons.cs); x east, z north
BOARD_Z0, HALF, BOARD_Y = 138.8, 9.0, 12.0
FIELD_Z0, NOSE_Z0 = BOARD_Z0 + 3.5, BOARD_Z0 + 26.8 - 6
ROWS, COLS, PITCH, CELL, TALL, THICK = 6, 9, 2.9, 2.0, 0.45, 0.8
RIDGE_Z0 = FIELD_Z0 + 1.2
DOWN, HOLD, UP, LEAD, SAMPLE, PERIOD = 0.1, 0.6, 0.6, 1.0, 0.05, 24.0
WIDE, LONG = 2.6, 4.0
SHUTTLE_X, OVAL_Z, OVAL_WIDE, OVAL_DEEP, OVAL_TURN = 6.4, FIELD_Z0 + 8.7, 5.2, 1.6, PERIOD / 2
SHUTTLE_Z = (FIELD_Z0 + 3.0, 0, NOSE_Z0 - 3.0)
SLIDE, DWELL, LAG = (3.0, 0, 2.2), (1.0, 0, 0.8), (0, 0, 3.0)

# ---- the garment
X, Z0, Z1 = 8.95, 140.75, 163.6  # its edge on the board
NEAR, FAR = 3.4, 4.6  # its corners' radii
LIES = 0.05  # how high the pressed cloth lies over the board
STEP = (0.30, 0.15)  # the sheet's grid: along a fold, across it
GRID = (-9.3, 140.4, 63, 157)  # its first point (x, z), how many points
CREST = 0.43  # how wide a fold is
KEEP, GONE = 1.1, 3.0  # pressed cloth stays smooth so long, and has its small wrinkles back then

# ---- its picture: three strips one over the other, each 2048 wide: the hem with the crown (12 m), the running vine (twice 6 m), the fur (10.5 m)
SIZE = 2048
STRIP, ROW, CORD, CORD_AT = 12.0, 724, 545, 0.66  # the strips as they were cut from the hem's sheet: metres wide, rows, the cord's row, its way in from the edge
MPP = STRIP / 2172  # metres of one of their pixels
DEEP = CORD_AT + CORD * MPP  # how far in from the edge the gold reaches
PX = SIZE / STRIP
TALL_PX = int(round(ROW * 2172 / 2172 * SIZE / 2172))  # a strip's height in the book
BANDS = {"edge": 40, "run": 40 + TALL_PX + 80, "fur": 40 + 2 * (TALL_PX + 80)}  # their first rows
FUR_PX = 320

# ---- the fur's locks: how long and wide one is, how far apart their roots are (along the roll, round it), how far a tip strays along the roll (parts of its length)
LONG_LOCK, WIDE_LOCK, APART, LEAN = 0.46, 0.10, (0.062, 0.125), 0.30


def outline(step=0.05):
    """the garment's edge from the middle of the near side to the east and once round: points (x, z), arc length, normals pointing inward, its whole length"""
    q = [(0.0, Z0)]

    def corner(cx, cz, r, a0, a1):
        q.extend((cx + r * math.cos(a), cz + r * math.sin(a)) for a in np.linspace(a0, a1, int(abs(a1 - a0) * r / step) + 1))

    h = math.pi / 2
    corner(X - NEAR, Z0 + NEAR, NEAR, -h, 0)
    corner(X - FAR, Z1 - FAR, FAR, 0, h)
    corner(-X + FAR, Z1 - FAR, FAR, h, 2 * h)
    corner(-X + NEAR, Z0 + NEAR, NEAR, 2 * h, 3 * h)
    q = np.array(q + [(0.0, Z0)])

    def even(q):
        d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]
        keep = np.r_[True, np.diff(d) > 1e-6]
        q, d = q[keep], d[keep]
        s = np.arange(0, d[-1], step)
        p = np.stack([np.interp(s, d, q[:, 0]), np.interp(s, d, q[:, 1])], 1)
        t = np.roll(p, -1, 0) - np.roll(p, 1, 0)
        t /= np.linalg.norm(t, axis=1, keepdims=True)
        return p, s, np.stack([-t[:, 1], t[:, 0]], 1), d[-1]

    p, s, n, whole = even(q)
    k = 2 * math.pi / whole
    p = p + n * (0.10 * np.sin(9 * k * s + 0.7) + 0.07 * np.sin(16 * k * s + 2.1))[:, None]  # cloth, not a board: the long sides wave a little
    return p, s, even(p)[2] if len(even(p)[2]) == len(p) else n, whole


_lie = {}


def lie():
    """what does not change with the clock: the grid's points, how much each may move, its small wrinkle"""
    if not _lie:
        p, s, n, whole = outline()
        x = GRID[0] + STEP[0] * np.arange(GRID[2])
        z = GRID[1] + STEP[1] * np.arange(GRID[3])
        x, z = np.meshgrid(x, z)
        d, arc = inset(x, z, p, s, n)
        calm = np.clip((d - 0.1) / 2.6, 0, 1)
        q = np.load(OUT + "/../cloth/crumple.npy")  # the small wrinkles, from Blender's own cloth: 19.2 x 24 m round the garment's middle
        i, j = ((z - (Z0 + Z1) / 2) / 24.0 + 0.5) * (q.shape[0] - 1), (x / 19.2 + 0.5) * (q.shape[1] - 1)
        small = np.maximum(map_coordinates(q, [i, j], order=3, mode="nearest"), 0) * 1.7 * 1.25
        r = np.random.default_rng(11)
        waves = np.array([r.uniform(0, 6.3, 3) for _ in range(ROWS)])
        _lie.update(x=x, z=z, d=d, arc=arc, calm=0.25 + 0.75 * calm * calm * (3 - 2 * calm), small=small, waves=waves, p=p, s=s, n=n, whole=whole)
    return _lie


def inset(x, z, p, s, n):
    """how far in from the edge a point lies, and where along it (- to the west of the near side's middle)"""
    q = np.stack([np.ravel(x), np.ravel(z)], 1)
    d, k = cKDTree(p).query(q)
    a = s[k]
    whole = s[-1] + s[1]
    return np.where(((q - p[k]) * n[k]).sum(1) >= 0, d, -d).reshape(np.shape(x)), np.where(a > whole / 2, a - whole, a).reshape(np.shape(x))


# ---------------------------------------------------------------- the clock


def ease(u):
    return u * u * (3 - 2 * u)


def iron(i, t):
    """(x, z, yaw in degrees from north toward east)"""
    if i == 1:
        a = 2 * math.pi * ((t % OVAL_TURN) / OVAL_TURN)
        return OVAL_WIDE * math.cos(a), OVAL_Z - OVAL_DEEP * math.sin(a), math.degrees(math.atan2(-OVAL_WIDE * math.sin(a), -OVAL_DEEP * math.cos(a)))
    half = SLIDE[i] + DWELL[i]
    w = (t - LAG[i]) % (2 * half)
    back = w >= half
    u = ease(min(1, (w - half if back else w) / SLIDE[i]))
    return -SHUTTLE_X + 2 * SHUTTLE_X * (1 - u if back else u), SHUTTLE_Z[i], 90.0


def _over(i, t, grow, x0, x1, z0, z1):
    cx, cz, yaw = iron(i, t)
    a = math.radians(yaw)
    hw, hl = WIDE / 2 + grow, LONG / 2 + grow
    ax, az, lx, lz = math.cos(a), -math.sin(a), math.sin(a), math.cos(a)
    bw, bd, dx, dz = (x1 - x0) / 2, (z1 - z0) / 2, (x0 + x1) / 2 - cx, (z0 + z1) / 2 - cz
    return not (abs(dx) > bw + abs(ax) * hw + abs(lx) * hl or abs(dz) > bd + abs(az) * hw + abs(lz) * hl
                or abs(dx * ax + dz * az) > hw + bw * abs(ax) + bd * abs(az) or abs(dx * lx + dz * lz) > hl + bw * abs(lx) + bd * abs(lz))  # fmt: skip


_spans = {}


def _pressed(row, col):
    if (row, col) not in _spans:
        n = round(PERIOD / SAMPLE)
        x0, z0 = -HALF + CELL * col, RIDGE_Z0 + PITCH * row - THICK / 2
        c = [any(_over(i, s * SAMPLE, LEAD, x0, x0 + CELL, z0, z0 + THICK) for i in range(3)) for s in range(n)]
        spans = [(-PERIOD, 2 * PERIOD)] if all(c) else []
        if any(c) and not all(c):
            for s in range(n):
                if c[s] and not c[s - 1]:
                    e = s
                    while c[(e + 1) % n]:
                        e = (e + 1) % n
                    a, b = s * SAMPLE, (e + 1) * SAMPLE
                    spans.append((a, b + PERIOD if b <= a else b))
        _spans[row, col] = spans
    return _spans[row, col]


def standing(t):
    """rows x columns: how high every fold stands, 1 its full height (1 - RidgeFlat)"""
    out_ = np.ones((ROWS, COLS))
    w = t % PERIOD
    for r in range(ROWS):
        for c in range(COLS):
            for a, b in _pressed(r, c):
                for k in (-PERIOD, 0, PERIOD):
                    s, e = a + k, b + k
                    f = 0.0 if w < s else (w - s) / DOWN if w < s + DOWN else 1.0 if w <= e + HOLD else max(0.0, 1 - (w - e - HOLD) / UP)
                    out_[r, c] = min(out_[r, c], 1 - min(1, f))
    return out_


def smoothed(x, z, t):
    """1 where an iron stands or has just passed: no small wrinkles there"""
    f = np.zeros_like(x)
    for back in np.arange(0, GONE, 0.1):
        k = ease(1 - np.clip((back - KEEP) / (GONE - KEEP), 0, 1))
        for i in range(3):
            cx, cz, yaw = iron(i, t - back)
            a = math.radians(yaw)
            u, v = (x - cx) * math.sin(a) + (z - cz) * math.cos(a), (x - cx) * math.cos(a) - (z - cz) * math.sin(a)
            f = np.maximum(f, k * np.clip((1.25 - np.maximum(np.abs(u) / (LONG / 2), np.abs(v) / (WIDE / 2))) / 0.25, 0, 1))
    return f


def heights(t):
    """how high every point of the grid lies over the pressed cloth at a second of the course's clock"""
    k = lie()
    x, z = k["x"], k["z"]
    S_ = standing(t)
    f = (x[0] + HALF) / CELL - 0.5  # which two cells a point lies between, and how far
    c = np.clip(np.floor(f).astype(int), 0, COLS - 2)
    u = ease(np.clip((x[0] - (-HALF + CELL * (c + 1))) + 0.5, 0, 1))
    H = np.zeros_like(x)
    for i, (a, b, w) in enumerate(k["waves"]):
        s = (S_[i, c] * (1 - u) + S_[i, c + 1] * u)[None]
        line = RIDGE_Z0 + PITCH * i + 0.17 * np.sin(0.42 * x + a) + 0.09 * np.sin(1.1 * x + b)
        d = z - line
        wide = CREST * (1 + 0.8 * (1 - s)) * np.where(d < 0, 1.25, 0.8)  # steeper on one side
        H = np.maximum(H, 1.14 * TALL * (0.93 + 0.10 * np.sin(0.7 * x + w)) * s * np.exp(-(np.abs(d) / wide) ** 1.7))
    return np.cbrt(H**3 + (k["small"] * (1 - smoothed(x, z, t))) ** 3) * k["calm"]


# ---------------------------------------------------------------- the sheet


def sheet():
    """{"claret": soup, "robe": soup}: the garment laid out flat: P = (x, 0, z north), UV"""
    k = lie()
    x, z, d, a = (k[n].ravel() for n in ("x", "z", "d", "arc"))
    i = np.arange(len(x)).reshape(k["x"].shape)
    F = np.stack([i[:-1, :-1], i[1:, :-1], i[1:, 1:], i[:-1, :-1], i[1:, 1:], i[:-1, 1:]], -1).reshape(-1, 3)
    F = F[(d[F] > -0.12).any(1)]
    P = np.stack([x, np.zeros_like(x), z], 1)[F].astype(np.float32)
    A, D = a[F], d[F]
    N = np.stack([A, D, np.zeros_like(A)], -1).astype(np.float32)  # carried along through the cuts
    s = S.Soup(P, N, np.zeros((len(F), 3, 2), np.float32))
    far = np.abs(np.ptp(A, 1)) > 6  # where the edge's two ends meet (the far side's middle), and deep in the corners
    field = s.pick(far & (D.min(1) > 2)) + s.pick(~far | (D.min(1) <= 2)).clip((s.N[:, :, 1] - DEEP)[~far | (D.min(1) <= 2)])
    hem = s.pick(~far | (D.min(1) <= 2))
    hem = hem.clip(DEEP - hem.N[:, :, 1])
    side = np.abs(hem.N[:, :, 0])
    crown, vine = hem.clip(STRIP / 2 - side), hem.clip(side - STRIP / 2)
    half = k["whole"] / 2 - STRIP / 2
    times = round(half / (STRIP / 2)) / half  # the vine's repeats both ways from the crown's strip
    out_ = []
    for name, c in (("edge", crown), ("run", vine)):
        u = c.N[:, :, 0] / STRIP + 0.5 if name == "edge" else (np.abs(c.N[:, :, 0]) - STRIP / 2) * times / 2
        row = (CORD - (c.N[:, :, 1] - CORD_AT) / MPP) * TALL_PX / ROW
        v = 1 - (BANDS[name] + np.clip(row, -30, TALL_PX + 30)) / SIZE
        out_.append(S.Soup(c.P, c.N, np.stack([u, v], -1).astype(np.float32)))
    field.UV = (field.P[:, :, [0, 2]] / METRES["claret"]).astype(np.float32)
    big = lambda q: q.pick(np.linalg.norm(np.cross(q.P[:, 1] - q.P[:, 0], q.P[:, 2] - q.P[:, 0]), axis=1) > 2e-6)  # noqa: E731
    return {"claret": big(field), "robe": big(out_[0] + out_[1])}


def at(t, parts=None):
    """the sheet at a second of the clock, in the models' frame (z toward the viewer): [(material, soup)]"""
    H = heights(t)
    gz, gx = np.gradient(H, STEP[1], STEP[0])
    out_ = []
    for m, s in (parts or sheet()).items():
        j, i = (s.P[..., 0] - GRID[0]) / STEP[0], (s.P[..., 2] - GRID[1]) / STEP[1]
        take = lambda a: map_coordinates(a, [i.ravel(), j.ravel()], order=1, mode="nearest").reshape(i.shape)  # noqa: E731
        P = np.stack([s.P[..., 0], BOARD_Y + LIES + take(H), -s.P[..., 2]], -1)
        n = np.stack([-take(gx), np.ones_like(i), take(gz)], -1)
        n /= np.linalg.norm(n, axis=-1, keepdims=True)
        up = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])[:, 1] > 0
        flip = lambda a: np.where(up[:, None, None], a, a[:, ::-1]).astype(np.float32)  # noqa: E731
        out_.append((m, S.Soup(flip(P), flip(n), flip(s.UV))))
    return out_


# ---------------------------------------------------------------- its picture


def pictures():
    """(colour, relief, what it is: metal, velvet, jewel, polish as in atlas.kinds) of the hem and the fur; the gold lies on the claret velvet itself"""
    from unity import TILES as IN_GAME

    tile, bump = tiles.load("claret")[:2]
    polish, _, pile, tint = IN_GAME["claret"]  # the cloth inside the hem is that repeating picture: the same colour, pile and polish here, or its edge shows
    px = int(round(METRES["claret"] * PX))
    velvet = np.asarray(Image.fromarray(tile).resize((px, px), Image.LANCZOS))
    velvet = np.tile(velvet, (SIZE // px + 1, SIZE // px + 1, 1))[:SIZE, :SIZE]
    base = C.srgb8(C.linear(velvet) * np.float32(tint)).astype(np.float32)
    nb = np.asarray(Image.fromarray(bump).resize((px, px), Image.LANCZOS)).astype(np.float32) / 127.5 - 1
    n = np.tile(nb, (SIZE // px + 1, SIZE // px + 1, 1))[:SIZE, :SIZE]
    how = np.zeros((SIZE, SIZE, 4), np.float32)
    how[:] = (0, pile, 0, polish)
    pics = OUT + "/../hem/"
    for name, times in (("edge", 1), ("run", 2)):
        a = np.tile(np.asarray(Image.open(pics + name + ".png").convert("RGBA")), (1, times, 1))
        h = np.tile(np.asarray(Image.open(pics + name + "_h.png").convert("L")), (1, times))
        c = np.asarray(Image.fromarray(a).resize((SIZE, TALL_PX), Image.LANCZOS)).astype(np.float32)
        h = np.asarray(Image.fromarray(h).resize((SIZE, TALL_PX), Image.LANCZOS)).astype(np.float32) / 255
        r, g = BANDS[name], c[..., 3:] / 255
        base[r : r + TALL_PX] = base[r : r + TALL_PX] * (1 - g) + c[..., :3] * g
        gold = g[..., 0]
        how[r : r + TALL_PX] = np.stack([0.55 * gold, pile * (1 - gold), 0 * gold, polish * (1 - gold) + 0.62 * gold], -1)
        h = gaussian_filter(h, 0.8, mode=("nearest", "wrap")) * 0.030 * PX  # three centimetres thick
        dx, dy = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / 2, np.gradient(h, axis=0)
        k = np.stack([-dx, dy, np.ones_like(h)], -1)
        n[r : r + TALL_PX] = n[r : r + TALL_PX] * (1 - g) + k / np.linalg.norm(k, axis=-1, keepdims=True) * g
    r = BANDS["fur"]
    fur = np.asarray(Image.open(pics + "fur.png").convert("RGB").resize((SIZE, FUR_PX), Image.LANCZOS))
    fn = np.asarray(Image.open(pics + "fur_n.png").convert("RGB").resize((SIZE, FUR_PX), Image.LANCZOS)).astype(np.float32) / 127.5 - 1
    pad = 40
    for a, b, src in ((r - pad, r, 0), (r, r + FUR_PX, None), (r + FUR_PX, r + FUR_PX + pad, -1)):
        base[a:b] = fur if src is None else fur[src]
        n[a:b] = fn * (1.5, 1.5, 1) if src is None else fn[src]
        how[a:b] = (0, 0.5, 0, 0.05)
    n /= np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-6)
    small = lambda a: a.reshape(SIZE // 2, 2, SIZE // 2, 2, -1).mean((1, 3))  # noqa: E731
    n2 = small(n)
    n2 /= np.maximum(np.linalg.norm(n2, axis=-1, keepdims=True), 1e-6)
    return (base + 0.5).clip(0, 255).astype(np.uint8), ((n2 + 1) * 127.5 + 0.5).clip(0, 255).astype(np.uint8), (small(how) * 255 + 0.5).astype(np.uint8)


# ---------------------------------------------------------------- what does not move


def fur_edge():
    """the roll of fur along the garment's edge; only what shows of it (its underside lies on the board)"""
    p, s, n, whole = (lie()[k] for k in ("p", "s", "n", "whole"))
    step = fine(6, 16)
    p, s, n = p[::step], s[::step], n[::step]
    deg = np.linspace(-62, 206, fine(11, 6))  # from the outside, low, over the top to the inside, under the gold cord
    a = np.radians(deg)
    # local: outward = -n; the picture's rows run from the outside to the inside
    ring = lambda q, m: np.stack([q[:, None, 0] - m[:, None, 0] * 0.46 * np.cos(a), BOARD_Y + 0.03 + 0.20 + 0.33 * np.sin(a) + 0 * q[:, None, 0], -(q[:, None, 1] - m[:, None, 1] * 0.46 * np.cos(a))], -1)  # noqa: E731
    P = ring(p, n)
    out_ = np.stack([-n[:, None, 0] * np.cos(a) / 0.46, np.sin(a) / 0.33 + 0 * n[:, None, 0], n[:, None, 1] * np.cos(a) / 0.46], -1)
    out_ /= np.linalg.norm(out_, axis=-1, keepdims=True)
    u = np.r_[s, whole] / whole * round(whole / 10.5)
    v = 1 - (BANDS["fur"] + FUR_PX * (1 - np.clip((deg + 70) / 275, 0.01, 0.99))) / SIZE
    m, k = len(p), len(a)
    i, j = np.meshgrid(np.arange(m), np.arange(k - 1), indexing="ij")
    i, j = i.ravel(), j.ravel()
    q = np.stack([np.stack([i, j], 1), np.stack([i, j + 1], 1), np.stack([i + 1, j + 1], 1), np.stack([i, j], 1), np.stack([i + 1, j + 1], 1), np.stack([i + 1, j], 1)], 1).reshape(-1, 3, 2)
    Pq, Nq = P[q[..., 0] % m, q[..., 1]], out_[q[..., 0] % m, q[..., 1]]
    face = np.cross(Pq[:, 1] - Pq[:, 0], Pq[:, 2] - Pq[:, 0])
    if (face * Nq.mean(1)).sum() < 0:
        q, Pq, Nq = q[:, ::-1], Pq[:, ::-1], Nq[:, ::-1]
    roll = [("robe", S.Soup(Pq.astype(np.float32), Nq.astype(np.float32), np.stack([u[q[..., 0]], v[q[..., 1]]], -1).astype(np.float32)))]

    def place(at, a, h):
        at = at % whole
        c, m = (np.stack([np.interp(at, np.r_[s, whole], np.r_[w[:, i], w[0, i]]) for i in range(2)], 1) for w in (p, n))
        m /= np.linalg.norm(m, axis=1, keepdims=True)
        up = np.stack([-m[:, 0] * np.cos(a) / 0.46, np.sin(a) / 0.33, m[:, 1] * np.cos(a) / 0.46], 1)
        up /= np.linalg.norm(up, axis=1, keepdims=True)
        q = np.stack([c[:, 0] - m[:, 0] * 0.46 * np.cos(a), BOARD_Y + 0.23 + 0.33 * np.sin(a), -(c[:, 1] - m[:, 1] * 0.46 * np.cos(a))], 1)
        return q + up * h[:, None], up, np.stack([m[:, 1], 0 * a, m[:, 0]], 1)

    return roll + fine(locks(place, whole, (-40, 200), 0.40, 3), [])


def locks(place, length, angles, radius, seed, size=1.0):
    """fur as the concept art has it: locks on a roll, every one a leaf of five triangles that lies round the roll from the inside over the top to the outside, its root
    under the locks before it, its tip a little in the air; their picture runs from the dark of the root to the light of the tip. place(at, angle, h): the point h metres
    over the roll, the roll's normal there and the roll's own way; angles: from, to (degrees)"""
    r = np.random.default_rng(seed)
    a0, a1 = np.radians(angles)
    n, k = int(length / (APART[0] * size)), int((a1 - a0) * radius / (APART[1] * size))
    i, j = np.meshgrid(np.arange(n), np.arange(k), indexing="ij")
    at = ((i + 0.5 * (j % 2) + r.uniform(-0.3, 0.3, i.shape)) * length / n).ravel()
    a = (a0 + (j + r.uniform(-0.35, 0.35, i.shape)) / k * (a1 - a0)).ravel()
    m = len(a)
    # neighbours stray the same way: the fur lies in waves
    w = 2 * np.pi * at / length
    stray = LEAN * (np.sin(w * round(length / 1.7) + 1.3 * a) + 0.6 * np.sin(w * round(length / 0.63) + 2.1 - 2 * a)) + r.uniform(-0.25, 0.25, m)
    long, wide = LONG_LOCK * size * r.uniform(0.75, 1.25, m), WIDE_LOCK * size * r.uniform(0.8, 1.3, m)
    tip = long * (0.07 + 0.2 * r.random(m) ** 3)  # few of them stand up
    strand = r.random(m)
    P, N, UV = [], [], []
    #               across (widths), along (lengths), over the roll, row of the fur's picture
    for x, y, h, row in ((-0.38, 0, -0.02 * wide, 0.8), (0.38, 0, -0.02 * wide, 0.8), (-0.5, 0.5, 0.1 * wide, 0.5), (0.5, 0.5, 0.1 * wide, 0.5), (0, 0.42, 0.26 * wide, 0.42), (0, 1, tip, 0.1)):
        q, up, way = place(at + x * wide + y * long * stray, a - y * long / radius, h)
        up = up + 0.7 * x * way
        P.append(q)
        N.append(up / np.linalg.norm(up, axis=1, keepdims=True))
        UV.append(np.stack([strand + x * wide / 10.5, np.full(m, 1 - (BANDS["fur"] + FUR_PX * row) / SIZE)], 1))
    leaf = np.array([(0, 2, 4), (0, 4, 1), (1, 4, 3), (2, 5, 4), (4, 5, 3)])
    P, N, UV = (np.stack(q, 1)[:, leaf].reshape(-1, 3, q[0].shape[1]).astype(np.float32) for q in (P, N, UV))
    back = (np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]) * N.mean(1)).sum(1) < 0
    P[back], N[back], UV[back] = P[back][:, ::-1], N[back][:, ::-1], UV[back][:, ::-1]
    return [("robe", S.Soup(P, N, UV))]


def _along(path, n=80):
    """a smooth line through the points: places, arc length"""
    from scipy.interpolate import make_interp_spline

    q = np.array(path, float)
    d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]
    p = make_interp_spline(d, q, k=3)(np.linspace(0, d[-1], n))
    return p, np.r_[0, np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]


def collar():
    """a broad horseshoe of ermine at the far end, open toward the viewer"""
    from hall import use

    return use("collar", at=(-0.4, BOARD_Y + LIES - 0.02, -161.0))


#        a sleeve's middle line, from the shoulder over the board's side down to the cuff: (x to the east, y over the board, z north)
SLEEVE = [(2.6, 0.25, 161.3), (5.2, 0.42, 162.1), (7.6, 0.72, 162.2), (9.1, 0.92, 161.4), (10.1, 0.42, 159.9), (10.45, -0.45, 158.3), (10.5, -1.35, 156.9)]


def sleeves():
    """the two sleeves: the generated one is straight, its cuff toward +x; here it follows the line"""
    from hall import use

    p, d = _along(SLEEVE)
    p = p * (1, 1, -1) + (0, BOARD_Y, 0)
    t = np.gradient(p, axis=0)
    t /= np.linalg.norm(t, axis=1, keepdims=True)
    side = np.cross(t, (0, 1.0, 0))
    side /= np.linalg.norm(side, axis=1, keepdims=True)
    rise = np.cross(side, t)
    out_ = []
    for m, s in use("sleeve"):
        lo, hi = s.box()

        def bent(q):
            u = np.clip((q[:, 0] - lo[0]) / (hi[0] - lo[0]), 0, 1) * d[-1]
            at_, a, b = (np.stack([np.interp(u, d, w[:, i]) for i in range(3)], 1) for w in (p, side, rise))
            return at_ + a * q[:, 2:3] + b * (q[:, 1:2])

        s = s.moved(bent)
        out_ += [(m, s), (m, s.mirrored())]
    for m, s in fur_ring(p[-1], side[-1] * 0.80, rise[-1] * 0.44, 0.24):
        out_ += [(m, s), (m, s.mirrored())]
    return out_


def fur_ring(centre, a, b, thick):
    """a cuff: the same fur, a roll `thick` metres in radius on the oval that a and b span about a point"""
    n, k = fine(36, 16), fine(12, 6)
    i, j = np.meshgrid(np.arange(n + 1) * 2 * np.pi / n, np.arange(k + 1) * 2 * np.pi / k, indexing="ij")
    axis = np.cross(a, b) / (np.linalg.norm(a) * np.linalg.norm(b))
    line = np.cos(i)[..., None] * a + np.sin(i)[..., None] * b
    e = np.cos(i)[..., None] * a / (a @ a) + np.sin(i)[..., None] * b / (b @ b)  # outward, square to the oval
    e /= np.linalg.norm(e, axis=-1, keepdims=True)
    N = np.cos(j)[..., None] * e + np.sin(j)[..., None] * axis
    P = centre + line + thick * N
    round_ = np.pi * (np.linalg.norm(a) + np.linalg.norm(b))
    UV = np.stack([i / (2 * np.pi) * round_ / 10.5, 1 - (BANDS["fur"] + FUR_PX * (0.02 + 0.96 * np.abs(j / np.pi - 1))) / SIZE], -1)
    c = np.stack(np.meshgrid(np.arange(n), np.arange(k), indexing="ij"), -1).reshape(-1, 2)
    q = np.concatenate([np.stack([c, c + (1, 0), c + (1, 1)], 1), np.stack([c, c + (1, 1), c + (0, 1)], 1)])
    q = q[..., 0], q[..., 1]
    s = S.Soup(P[q].astype(np.float32), N[q].astype(np.float32), UV[q].astype(np.float32))
    if (np.cross(s.P[:, 1] - s.P[:, 0], s.P[:, 2] - s.P[:, 0]) * s.N.mean(1)).sum() < 0:
        s = S.Soup(s.P[:, ::-1], s.N[:, ::-1], s.UV[:, ::-1])

    def place(at, turn, h):
        w = (at / round_ * 2 * np.pi)[:, None]
        e = np.cos(w) * a / (a @ a) + np.sin(w) * b / (b @ b)
        e /= np.linalg.norm(e, axis=1, keepdims=True)
        way = np.cos(w) * b - np.sin(w) * a
        up = np.cos(turn)[:, None] * e + np.sin(turn)[:, None] * axis
        return centre + np.cos(w) * a + np.sin(w) * b + (thick + h[:, None]) * up, up, way / np.linalg.norm(way, axis=1, keepdims=True)

    return [("robe", s)] + fine(locks(place, round_, (-150, 170), thick, 5, 0.7), [])


def buttons():
    """three gold buttons down the front, below the collar"""
    from hall import use

    return [q for z in (159.55, 158.75, 157.95) for q in use("gold_button", at=(-0.4, BOARD_Y + LIES, -z))]


def write():
    """the sheet for the game: little endian; what the numbers are is told in RoyalWardrobeRobe.cs"""
    k, parts = lie(), sheet()
    b = [struct.pack("<4sii4f", b"ROBE", GRID[2], GRID[3], GRID[0], GRID[1], *STEP)]
    b.append(k["waves"].astype("<f4").tobytes())
    b.append((k["calm"] * 65535 + 0.5).astype("<u2").tobytes())
    b.append((k["small"].clip(0, 1) * 65535 + 0.5).astype("<u2").tobytes())
    count = []
    for m in ("claret", "robe"):
        s = parts[m]
        A = np.concatenate([s.P[..., [0, 2]], s.UV], -1).reshape(-1, 4)
        key, first, idx = np.unique(np.round(A * 4096).astype(np.int64), axis=0, return_index=True, return_inverse=True)
        idx = idx.reshape(-1, 3)[:, ::1]
        idx = idx[(idx[:, 0] != idx[:, 1]) & (idx[:, 1] != idx[:, 2]) & (idx[:, 2] != idx[:, 0])]
        V = A[first]
        e, f = V[idx[:, 1], :2] - V[idx[:, 0], :2], V[idx[:, 2], :2] - V[idx[:, 0], :2]
        up = e[:, 1] * f[:, 0] - e[:, 0] * f[:, 1] < 0  # Unity: clockwise as seen from above
        idx = np.where(up[:, None], idx[:, ::-1], idx)
        b += [struct.pack("<ii", len(V), 3 * len(idx)), V.astype("<f4").tobytes(), idx.astype("<u2").tobytes()]
        count.append((len(V), len(idx)))
    with open(out("robe.bytes"), "wb") as f:
        f.write(b"".join(b))
    print("robe.bytes %.0f kB, %s points and triangles" % (sum(map(len, b)) / 1024, count))


def main():
    base, normal, metal = pictures()
    np.savez(out("atlas/robe.npz"), base=base, normal=normal, metal=metal, names=np.array([]), cells=np.zeros((0, 4)))
    Image.fromarray(base).resize((SIZE // 2, SIZE // 2)).save(out("atlas/robe.jpg"), quality=88)
    write()


if __name__ == "__main__":
    main()

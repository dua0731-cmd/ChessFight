# Bakes the board's cracks for the ultimates of Sword Fight (R1028, 2027-01-01; the user: the board splits along its own seams,
# the piece's light leaking out of the gaps, as 왕명's does): one picture of the whole 8 x 8 board for the shader
# ChessFight/Sword Ult Floor (PawnRushSkillFx.UltBreak.cs).
#   "<Blender>/5.2/python/bin/python.exe" -I Tools/make-sword-ult-cracks.py <project root> [preview folder]
# Picture (2048, linear), 8 squares of 2 m a side:
#   R  signed distance to the nearest crack's edge: 0.5 on the edge, 1 = SPREAD m inside, 0 = SPREAD m outside
#   G  how hard the board must be struck for that crack to open (0 the seams between the squares .. 1 the finest splits)
#   B  the plates of wood between the cracks: 0.5 flat, darker / lighter = tilted away / toward the light
#   A  a number of each plate's own (0..1)
import math
import os
import struct
import sys
import zlib

import numpy as np

N, CELL, CELLS, SPREAD = 2048, 2.0, 8, 0.10
SIDE = CELL * CELLS
rng = np.random.default_rng(20270101)


def save_png(path, a):
    a = np.ascontiguousarray(a)
    h, w = a.shape[:2]
    deep = 1 if a.ndim == 2 else a.shape[2]
    raw = np.zeros((h, w * deep + 1), np.uint8)
    raw[:, 1:] = a.reshape(h, -1)

    def chunk(t, d):
        return struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d) & 0xffffffff)
    with open(path, 'wb') as f:
        f.write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, {1: 0, 3: 2, 4: 6}[deep], 0, 0, 0))
                + chunk(b'IDAT', zlib.compress(raw.tobytes(), 9)) + chunk(b'IEND', b''))


def noise(n, cell, seed):
    """Smooth value noise, about -1..1."""
    r = np.random.default_rng(seed)
    g = r.uniform(-1, 1, (int(n // cell) + 3,) * 2).astype(np.float32)
    x = np.arange(n, dtype=np.float32) / cell
    i = x.astype(int)
    f = x - i
    f = f * f * (3 - 2 * f)
    a, b = g[np.ix_(i, i)], g[np.ix_(i, i + 1)]
    c, d = g[np.ix_(i + 1, i)], g[np.ix_(i + 1, i + 1)]
    return (a * (1 - f) + b * f) * (1 - f[:, None]) + (c * (1 - f) + d * f) * f[:, None]


# ---- the lines: each a list of (x, y, half width, level) in metres from the board's corner
cracks = []


def branch(x, y, head, length, w0, level, box):
    """A split running off a seam into a square: straight runs, small kinks, now and then a sharp jog; it stays in its square."""
    pts = [(x, y, w0, level)]
    gone, way = 0.0, head
    while gone < length:
        step = min(rng.uniform(0.10, 0.30), max(0.05, length - gone + 0.02))
        jog = rng.random() < 0.26
        way = head + (rng.choice([-1, 1]) * rng.uniform(0.35, 0.7) if jog else rng.normal(0, 0.16))
        step *= 0.5 if jog else 1.0
        nx, ny = x + math.cos(way) * step, y + math.sin(way) * step
        if not (box[0] + 0.03 < nx < box[2] - 0.03 and box[1] + 0.03 < ny < box[3] - 0.03):
            break
        x, y = nx, ny
        gone += step
        k = max(0.0, 1.0 - gone / length)
        pts.append((x, y, max(0.0022, w0 * k ** 0.8 * rng.uniform(0.75, 1.2)), min(1.0, level + 0.22 * gone / length)))
        if level < 0.55 and gone > 0.15 and rng.random() < 0.34:
            branch(x, y, way + rng.choice([-1, 1]) * rng.uniform(0.5, 1.0), (length - gone) * rng.uniform(0.4, 0.9), w0 * 0.55, level + 0.18, box)
    if len(pts) > 1:
        cracks.append(pts)


def seam(x0, y0, x1, y1):
    """One square's side: the split keeps to the seam, wandering a finger off it, wider here and there, its ends meeting the next's."""
    pts = [(x0, y0, rng.uniform(0.009, 0.014), 0.0)]
    n = 9
    wide = rng.uniform(0.7, 1.35)
    px, py = -(y1 - y0) / CELL, (x1 - x0) / CELL
    for i in range(1, n):
        t = (i + rng.uniform(-0.28, 0.28)) / n
        off = rng.normal(0, 0.010) + (rng.choice([-1, 1]) * rng.uniform(0.015, 0.032) if rng.random() < 0.22 else 0.0)
        pts.append((x0 + (x1 - x0) * t + px * off, y0 + (y1 - y0) * t + py * off, rng.uniform(0.006, 0.017) * wide, rng.uniform(0.0, 0.08)))
        # A splinter or a split off it, into the square on either side.
        if rng.random() < 0.55:
            s = rng.choice([-1, 1])
            head = math.atan2(py * s, px * s) + rng.uniform(-0.75, 0.75)
            cx, cy = pts[-1][0] + px * s * 0.05, pts[-1][1] + py * s * 0.05
            bx, by = math.floor(cx / CELL) * CELL, math.floor(cy / CELL) * CELL
            if 0 <= bx < SIDE and 0 <= by < SIDE:
                deep = rng.random() < 0.4
                branch(pts[-1][0] + px * s * 0.036, pts[-1][1] + py * s * 0.036, head, rng.uniform(0.5, 1.25) if deep else rng.uniform(0.08, 0.3),
                       rng.uniform(0.007, 0.013), rng.uniform(0.16, 0.42) if deep else rng.uniform(0.05, 0.2), (bx, by, bx + CELL, by + CELL))
    pts.append((x1, y1, rng.uniform(0.009, 0.014), 0.0))
    cracks.append(pts)


for i in range(CELLS + 1):
    for j in range(CELLS):
        e = 0.012 if i == 0 else -0.012 if i == CELLS else 0.0      # (the board's own rim: just inside it)
        seam(i * CELL + e, j * CELL, i * CELL + e, (j + 1) * CELL)
        seam(j * CELL, i * CELL + e, (j + 1) * CELL, i * CELL + e)

# ---- the picture
px = SIDE / N
axis = ((np.arange(N) + 0.5) * px).astype(np.float32)
X, Y = np.meshgrid(axis, axis)          # row 0 = y at 0 (turned over when written: a texture's v goes up)
# The edges are torn, not ruled.
wx = X + noise(N, 9, 1) * 0.009 + noise(N, 3.3, 2) * 0.0045
wy = Y + noise(N, 9, 3) * 0.009 + noise(N, 3.3, 4) * 0.0045
sdf = np.full((N, N), 9.0, np.float32)
lev = np.full((N, N), 1.0, np.float32)
PAD = 0.2
for pts in cracks:
    for p, q in zip(pts, pts[1:]):
        i0 = max(0, int((min(p[0], q[0]) - PAD) / px)); i1 = min(N, int((max(p[0], q[0]) + PAD) / px) + 1)
        j0 = max(0, int((min(p[1], q[1]) - PAD) / px)); j1 = min(N, int((max(p[1], q[1]) + PAD) / px) + 1)
        if i0 >= i1 or j0 >= j1:
            continue
        s = np.s_[j0:j1, i0:i1]
        dx, dy = q[0] - p[0], q[1] - p[1]
        t = np.clip(((wx[s] - p[0]) * dx + (wy[s] - p[1]) * dy) / max(1e-9, dx * dx + dy * dy), 0, 1)
        e = np.hypot(wx[s] - p[0] - dx * t, wy[s] - p[1] - dy * t) - (p[2] + (q[2] - p[2]) * t)
        near = e < sdf[s]
        sdf[s] = np.where(near, e, sdf[s])
        lev[s] = np.where(near, p[3] + (q[3] - p[3]) * t, lev[s])

# The plates a square breaks into when it is struck hard: 9-13 to a square, their seams each opening at their own strength.
tilt = np.zeros((N, N), np.float32)
own = np.zeros((N, N), np.float32)
M = N // CELLS
for cy in range(CELLS):
    for cx in range(CELLS):
        s = np.s_[cy * M:(cy + 1) * M, cx * M:(cx + 1) * M]
        n = int(rng.integers(9, 14))
        q = np.stack([rng.uniform(0.06, 0.94, n), rng.uniform(0.06, 0.94, n)], -1) * CELL + np.array([cx * CELL, cy * CELL])
        for _ in range(3):      # pushed apart a little, so no plate is a sliver
            for a in range(n):
                d = q[a] - q
                r = np.hypot(d[:, 0], d[:, 1]) + 1e-6
                q[a] += (d / r[:, None] * np.clip(0.5 - r, 0, None)[:, None] * 0.35).sum(0)
            q = np.clip(q, np.array([cx, cy]) * CELL + 0.05, np.array([cx + 1, cy + 1]) * CELL - 0.05)
        gx, gy = wx[s], wy[s]
        d = np.stack([np.hypot(gx - a[0], gy - a[1]) for a in q])
        o = np.argpartition(d, 1, axis=0)[:2]
        d2 = np.take_along_axis(d, o, 0)
        sw = d2[0] > d2[1]
        ia = np.where(sw, o[1], o[0]); ib = np.where(sw, o[0], o[1])
        da = np.minimum(d2[0], d2[1]); db = np.maximum(d2[0], d2[1])
        apart = np.hypot(q[ia, 0] - q[ib, 0], q[ia, 1] - q[ib, 1])
        gap = (db ** 2 - da ** 2) / (2 * np.maximum(apart, 1e-3))
        lo, hi = np.minimum(ia, ib), np.maximum(ia, ib)
        dice = rng.random((n, n)); wide = rng.uniform(0.6, 1.4, (n, n))
        cut = gap - 0.0055 * wide[lo, hi]
        l = 0.52 + 0.46 * dice[lo, hi]
        near = cut < sdf[s]
        lev[s] = np.where(near, l, lev[s])
        sdf[s] = np.minimum(sdf[s], cut)
        side = rng.uniform(-1, 1, n); lean = rng.uniform(0, 2 * math.pi, n); num = rng.random(n)
        tilt[s] = 0.6 * side[ia] + 0.7 * ((X[s] - q[ia, 0]) * np.cos(lean[ia]) + (Y[s] - q[ia, 1]) * np.sin(lean[ia])) / 0.45
        own[s] = num[ia]

R = np.clip(0.5 - sdf / (2 * SPREAD), 0, 1)
img = (np.stack([R, np.clip(lev, 0, 1), np.clip(0.5 + 0.5 * tilt, 0, 1), own], -1) * 255 + 0.5).astype(np.uint8)[::-1]
root = sys.argv[1]
save_png(os.path.join(root, 'Assets/Resources/SwordFightSkillFx/SwordUltCracks.png'), img)
print('cracks', len(cracks), 'covered %.2f%% (seams %.2f%%)' % (100 * (sdf < 0).mean(), 100 * ((sdf < 0) & (lev < 0.12)).mean()))
if len(sys.argv) > 2:
    for name, hard in (('seams', 0.12), ('half', 0.5), ('all', 1.0)):
        dark = (img[..., 0] > 127) & (img[..., 1] <= hard * 255)
        flat = np.clip(150 + (img[..., 2].astype(int) - 128) // 3, 0, 255)
        save_png(os.path.join(sys.argv[2], 'ultcracks_%s.png' % name), np.where(dark, 20, flat).astype(np.uint8))

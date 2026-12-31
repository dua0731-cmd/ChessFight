# Bakes the cracks of the king's third skill (Sword Fight, SwordVariant.Trio): the board's wood splitting from where his
# sword struck it. One picture for the shader ChessFight/Sword Decree, and the main cracks' own lines for the light that
# stands up out of them (SwordFightSkillFx.KingDecree.cs).
#   "<Blender>/5.2/python/bin/python.exe" Tools/make-sword-decree-cracks.py <project root> [preview folder]
# Picture (1024, linear): the middle is where the sword struck, the half side HALF metres.
#   R  signed distance to the nearest crack's edge: 0.5 on the edge, 1 = SPREAD m inside, 0 = SPREAD m outside
#   G  how far along the cracks this place is from the middle (0..1 of FAR m): when the crack gets here
#   B  hairlines (0..1)
#   A  the plates of wood between the cracks: 0.5 flat, darker / lighter = tilted away / toward the light
import math
import os
import struct
import sys
import zlib

import numpy as np

N, HALF, SPREAD, FAR = 1024, 4.25, 0.10, 4.6
rng = np.random.default_rng(41)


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
    g = r.uniform(-1, 1, (int(n // cell) + 3,) * 2)
    x = np.arange(n) / cell
    i = x.astype(int)
    f = x - i
    f = f * f * (3 - 2 * f)
    a, b = g[np.ix_(i, i)], g[np.ix_(i, i + 1)]
    c, d = g[np.ix_(i + 1, i)], g[np.ix_(i + 1, i + 1)]
    return (a * (1 - f) + b * f) * (1 - f[:, None]) + (c * (1 - f) + d * f) * f[:, None]


# ---- the lines: each a list of (x, y, along, half width) in metres
cracks, hairs, mains = [], [], []


def grow(x, y, head, along, length, w0, level):
    """One crack: long straight runs with small kinks and now and then a sharp jog, as a hard floor splits."""
    pts = [(x, y, along, w0)]
    gone, way = 0.0, head
    while gone < length:
        step = min(rng.uniform(0.22, 0.62) * (1.0 if level == 0 else 0.6), max(0.06, length - gone + 0.02))
        aim = head
        if level == 0 and x * x + y * y > 0.04:
            aim = head + 0.6 * math.remainder(math.atan2(y, x) - head, 2 * math.pi)
        jog = rng.random() < 0.28
        way = aim + (rng.choice([-1, 1]) * rng.uniform(0.35, 0.62) if jog else rng.normal(0, 0.11))
        step *= 0.45 if jog else 1.0
        x += math.cos(way) * step
        y += math.sin(way) * step
        gone += step
        k = max(0.0, 1.0 - gone / length)
        w = w0 * (k ** 0.8) * rng.uniform(0.75, 1.15)
        pts.append((x, y, along + gone, max(0.0025, w)))
        side = 1 if rng.random() < 0.5 else -1
        if level < 2 and (0.35 if level == 0 else 0.15) < gone < length * 0.92 and rng.random() < (0.62 if level == 0 else 0.35):
            left = (length - gone) * rng.uniform(0.35, 0.75)
            grow(x, y, way + side * rng.uniform(0.45, 0.85), along + gone, max(0.2, min(left, 1.5)),
                 max(0.0045, w * rng.uniform(0.45, 0.7)), level + 1)
        if gone > 0.2 and rng.random() < 0.3:
            hair(x, y, way - side * rng.uniform(0.5, 1.1), along + gone, rng.uniform(0.15, 0.55))
    cracks.append(pts)
    return pts


def hair(x, y, head, along, length):
    pts = [(x, y, along, 0.0)]
    gone, way = 0.0, head
    while gone < length:
        step = rng.uniform(0.1, 0.25)
        way = head + rng.normal(0, 0.16)
        x += math.cos(way) * step
        y += math.sin(way) * step
        gone += step
        pts.append((x, y, along + gone, 0.0))
    hairs.append(pts)


COUNT = 11
for i in range(COUNT):
    a = 2 * math.pi * (i + rng.uniform(-0.2, 0.2)) / COUNT
    long = 4.2 if i % 3 != 2 else rng.uniform(3.0, 3.7)
    mains.append(grow(math.cos(a) * 0.02, math.sin(a) * 0.02, a, 0.02, long * rng.uniform(0.92, 1.0), rng.uniform(0.026, 0.040), 0))


# ---- the picture
px = 2 * HALF / N
axis = (np.arange(N) + 0.5) * px - HALF
X, Y = np.meshgrid(axis, axis)          # row 0 = y at -HALF (turned over when written: a texture's v goes up)
# The edges are torn, not ruled.
wx = X + noise(N, 9, 1) * 0.010 + noise(N, 3.3, 2) * 0.005
wy = Y + noise(N, 9, 3) * 0.010 + noise(N, 3.3, 4) * 0.005
sdf = np.full((N, N), 9.0)
when = np.full((N, N), 1.0)
line = np.zeros((N, N))


def segment(p, q, pad, hairline):
    i0 = max(0, int((min(p[0], q[0]) - pad + HALF) / px))
    i1 = min(N, int((max(p[0], q[0]) + pad + HALF) / px) + 1)
    j0 = max(0, int((min(p[1], q[1]) - pad + HALF) / px))
    j1 = min(N, int((max(p[1], q[1]) + pad + HALF) / px) + 1)
    if i0 >= i1 or j0 >= j1:
        return
    s = np.s_[j0:j1, i0:i1]
    dx, dy = q[0] - p[0], q[1] - p[1]
    t = np.clip(((wx[s] - p[0]) * dx + (wy[s] - p[1]) * dy) / max(1e-9, dx * dx + dy * dy), 0, 1)
    d = np.hypot(wx[s] - p[0] - dx * t, wy[s] - p[1] - dy * t)
    if hairline:
        line[s] = np.maximum(line[s], np.clip(1.25 - d / 0.0062, 0, 1) * hairline)
        return
    e = d - (p[3] + (q[3] - p[3]) * t)
    near = e < sdf[s]
    sdf[s] = np.where(near, e, sdf[s])
    when[s] = np.where(near, p[2] + (q[2] - p[2]) * t, when[s])


for pts in cracks:
    for p, q in zip(pts, pts[1:]):
        segment(p, q, 0.26, 0)
for pts in hairs:
    for i, (p, q) in enumerate(zip(pts, pts[1:])):
        segment(p, q, 0.03, 0.95 * (1 - 0.7 * i / len(pts)))
r = np.hypot(X, Y)
# The plates the floor breaks into round the blow: cells laid out in rings that widen outward, every seam open close to it
# and fewer and fewer further out.
seeds = []
ring = 0.13
k = 0
while ring < 3.6:
    n = 7 if ring < 0.2 else 9
    for i in range(n):
        a = 2 * math.pi * (i + 0.5 * (k % 2) + rng.uniform(-0.33, 0.33)) / n
        q = ring * rng.uniform(0.86, 1.16)
        seeds.append((q * math.cos(a), q * math.sin(a)))
    ring *= 1.5
    k += 1
seeds = np.array(seeds, np.float32)
gx, gy = wx.astype(np.float32), wy.astype(np.float32)
first = np.full((N, N), 1e9, np.float32)
second = np.full((N, N), 1e9, np.float32)
ia = np.zeros((N, N), np.int16)
ib = np.zeros((N, N), np.int16)
for i, (qx, qy) in enumerate(seeds):
    d = (gx - qx) ** 2 + (gy - qy) ** 2
    c1 = d < first
    c2 = ~c1 & (d < second)
    second = np.where(c1, first, np.where(c2, d, second))
    ib = np.where(c1, ia, np.where(c2, i, ib))
    first = np.where(c1, d, first)
    ia = np.where(c1, i, ia)
lo, hi = np.minimum(ia, ib), np.maximum(ia, ib)
apart = np.hypot(seeds[ia, 0] - seeds[ib, 0], seeds[ia, 1] - seeds[ib, 1])
seam = (second - first) / (2 * np.maximum(apart, 1e-4))
mid = np.hypot(seeds[ia, 0] + seeds[ib, 0], seeds[ia, 1] + seeds[ib, 1]) / 2
C = len(seeds)
dice = rng.random((C, C))
wide = rng.uniform(0.6, 1.3, (C, C))
opened = dice[lo, hi] < np.clip(1.12 - mid / 1.45, 0.0, 1.0)
cut = seam - np.maximum(0.0028, 0.0125 * np.clip(1 - mid / 1.9, 0, 1)) * wide[lo, hi]
cut = np.where(opened, cut, 9.0)
when = np.where(cut < sdf, r * 1.04, when)
sdf = np.minimum(sdf, cut)
faint = ~opened & (dice[hi, lo] < np.clip(0.75 - mid / 4.2, 0, 1))
line = np.maximum(line, np.where(faint, np.clip(1.2 - seam / 0.006, 0, 1) * 0.6, 0))
when = np.where(sdf > 0.25, r * 1.06, when)
# Each plate tipped its own way: the light falls on it a little more or less, and across it.
side = rng.uniform(-1, 1, C)
lean = rng.uniform(0, 2 * math.pi, C)
size = np.maximum(0.06, np.hypot(seeds[:, 0], seeds[:, 1]) * 0.45)
up = np.clip(1 - r / 1.35, 0, 1) ** 0.8 * (0.62 * side[ia] + 0.75 * ((X - seeds[ia, 0]) * np.cos(lean[ia]) + (Y - seeds[ia, 1]) * np.sin(lean[ia])) / size[ia])
# The blow itself: a splintered hole a hand wide.
ang = np.arctan2(Y, X)
hole = r - (0.060 + 0.018 * np.sin(ang * 7 + 1.3) + 0.013 * np.sin(ang * 13 + 0.4) + noise(N, 4, 9) * 0.008)
when = np.where(hole < sdf, r, when)
sdf = np.minimum(sdf, hole)

edge = np.clip((HALF - np.maximum(abs(X), abs(Y))) / 0.1, 0, 1)
R = np.clip(0.5 - sdf / (2 * SPREAD), 0, 1) * edge
G = np.clip(when / FAR, 0, 1)
B = line * edge
A = np.clip(0.5 + 0.5 * up, 0, 1)
img = (np.stack([R, G, B, A], -1) * 255 + 0.5).astype(np.uint8)[::-1]
root = sys.argv[1]
save_png(os.path.join(root, 'Assets/Resources/SwordFightSkillFx/SwordDecreeCracks.png'), img)

# ---- the main cracks' lines, for the light that stands up out of them: x,y,along (m) a point, a crack a row
with open(os.path.join(root, 'Assets/Resources/SwordFightSkillFx/SwordDecreeLines.txt'), 'w', newline='\n') as fh:
    for pts in mains:
        fh.write(' '.join('%.3f,%.3f,%.3f' % (q[0], q[1], q[2]) for q in pts) + '\n')
print('cracks', len(cracks), 'hairlines', len(hairs), 'plates', C, 'covered %.2f%%' % (100 * (sdf < 0).mean()),
      'line points', sum(len(m) for m in mains))
if len(sys.argv) > 2:
    flat = np.clip(150 + (img[..., 3:4].astype(int) - 128) - img[..., 2:3] // 3, 0, 255)
    save_png(os.path.join(sys.argv[2], 'cracks_flat.png'), np.where(img[..., 0:1] > 127, 20, flat).astype(np.uint8).repeat(3, -1))

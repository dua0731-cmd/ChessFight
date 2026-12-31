# Bakes what a sword's point leaves in the board as it is dragged over it (Sword Fight, SwordVariant.Trio, the queen's 왕관
# 검진; the user, 2026-12-31: "칼이 바닥에 긁히면서 지나가야 해 그에따른 체스 바닥에 잔 금"): the fine cracks either side of the
# groove. One picture for the shader ChessFight/Sword Crown (CROWN_SCRAPE), laid along the groove again and again.
#   python Tools/make-sword-crown-cracks.py <project root> [preview file]      (needs numpy only)
# Picture (1024 x 512, linear): u = LONG metres along the groove (it repeats), the way the point went; v = WIDE metres
# across, the groove down the middle (the groove itself is the shader's).
#   R  signed distance to the nearest crack's edge: 0.5 on the edge, 1 = SPREAD m inside, 0 = SPREAD m outside
#   G  how far along the cracks this place is from the groove (0..1 of FAR m): when the crack gets here
#   B  hairlines (0..1)
#   A  the flakes between the cracks: 0.5 flat, darker / lighter = tilted away from / toward the light
import math
import os
import struct
import sys
import zlib

import numpy as np

W, H, LONG, WIDE, SPREAD, FAR = 1024, 512, 1.6, 0.8, 0.03, 0.5
rng = np.random.default_rng(20261231)


def save_png(path, a):
    a = np.ascontiguousarray(a)
    h, w, deep = a.shape
    raw = np.zeros((h, w * deep + 1), np.uint8)
    raw[:, 1:] = a.reshape(h, -1)

    def chunk(t, d):
        return struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d) & 0xffffffff)
    with open(path, 'wb') as f:
        f.write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, {3: 2, 4: 6}[deep], 0, 0, 0))
                + chunk(b'IDAT', zlib.compress(raw.tobytes(), 9)) + chunk(b'IEND', b''))


def noise(cell, seed):
    """Smooth value noise, about -1..1, repeating along u."""
    r = np.random.default_rng(seed)
    nx, ny = max(2, round(W / cell)), int(H / cell) + 3
    g = r.uniform(-1, 1, (ny, nx))
    x, y = np.arange(W) * nx / W, np.arange(H) / cell
    i, j = x.astype(int), y.astype(int)
    f, k = x - i, y - j
    f, k = f * f * (3 - 2 * f), k * k * (3 - 2 * k)
    i1 = (i + 1) % nx
    a, b = g[np.ix_(j, i)], g[np.ix_(j, i1)]
    c, d = g[np.ix_(j + 1, i)], g[np.ix_(j + 1, i1)]
    return (a * (1 - f) + b * f) * (1 - k[:, None]) + (c * (1 - f) + d * f) * k[:, None]


# ---- the lines: each a list of (u, v, along, half width) in metres, v from the groove
cracks, hairs = [], []


def grow(u, v, head, along, length, w0, level):
    """One crack: short straight runs, small kinks, a sharp jog now and then - as a hard floor splits."""
    pts = [(u, v, along, w0)]
    gone, way = 0.0, head
    out = 1 if v > 0 or (v == 0 and math.sin(head) > 0) else -1
    while gone < length:
        step = min(rng.uniform(0.018, 0.055), max(0.008, length - gone + 0.002))
        jog = rng.random() < 0.26
        way = head + (rng.choice([-1, 1]) * rng.uniform(0.4, 0.8) if jog else rng.normal(0, 0.16))
        step *= 0.5 if jog else 1.0
        u += math.cos(way) * step
        v += math.sin(way) * step
        gone += step
        k = max(0.0, 1.0 - gone / length)
        w = w0 * k ** 0.8 * rng.uniform(0.7, 1.2)
        pts.append((u, v, along + gone, max(0.0005, w)))
        if level < 2 and 0.02 < gone < length * 0.9 and rng.random() < (0.5 if level == 0 else 0.25):
            side = 1 if rng.random() < 0.5 else -1
            grow(u, v, way + side * rng.uniform(0.5, 1.0), along + gone, max(0.025, (length - gone) * rng.uniform(0.35, 0.8)),
                 max(0.0008, w * rng.uniform(0.5, 0.75)), level + 1)
        if rng.random() < 0.3:
            hair(u, v, way + rng.choice([-1, 1]) * rng.uniform(0.5, 1.2), along + gone, rng.uniform(0.02, 0.09))
        if abs(v) > WIDE * 0.49:
            break
    cracks.append(pts)


def hair(u, v, head, along, length):
    pts = [(u, v, along, 0.0)]
    gone, way = 0.0, head
    while gone < length:
        step = rng.uniform(0.012, 0.03)
        way = head + rng.normal(0, 0.22)
        u += math.cos(way) * step
        v += math.sin(way) * step
        gone += step
        pts.append((u, v, along + gone, 0.0))
    hairs.append(pts)


# Off either side, leaning back the way the point came (it drags the floor's skin along with it), some long, most short.
for side in (1, -1):
    u = rng.uniform(0, 0.05)
    n = 0
    while u < LONG - 0.02:
        long = rng.uniform(0.27, 0.40) if n % 4 == 1 else rng.uniform(0.05, 0.19)
        grow(u, side * 0.004, side * math.radians(rng.uniform(98, 146)), 0.0, long, rng.uniform(0.0022, 0.0036) if long > 0.2 else rng.uniform(0.0014, 0.0024), 0)
        u += rng.uniform(0.035, 0.095)
        n += 1

# ---- the picture
du, dv = LONG / W, WIDE / H
X, Y = np.meshgrid((np.arange(W) + 0.5) * du, (np.arange(H) + 0.5) * dv - WIDE / 2)
wx = X + noise(9, 1) * 0.0022 + noise(4, 2) * 0.0010
wy = Y + noise(9, 3) * 0.0022 + noise(4, 4) * 0.0010
sdf = np.full((H, W), 9.0)
when = np.full((H, W), 1.0)
line = np.zeros((H, W))


def segment(p, q, pad, hairline):
    for shift in (-LONG, 0.0, LONG):
        a, b = p[0] + shift, q[0] + shift
        i0, i1 = max(0, int((min(a, b) - pad) / du)), min(W, int((max(a, b) + pad) / du) + 1)
        j0 = max(0, int((min(p[1], q[1]) - pad + WIDE / 2) / dv))
        j1 = min(H, int((max(p[1], q[1]) + pad + WIDE / 2) / dv) + 1)
        if i0 >= i1 or j0 >= j1:
            continue
        s = np.s_[j0:j1, i0:i1]
        dx, dy = b - a, q[1] - p[1]
        t = np.clip(((wx[s] - a) * dx + (wy[s] - p[1]) * dy) / max(1e-9, dx * dx + dy * dy), 0, 1)
        d = np.hypot(wx[s] - a - dx * t, wy[s] - p[1] - dy * t)
        if hairline:
            line[s] = np.maximum(line[s], np.clip(1.3 - d / 0.0016, 0, 1) * hairline)
            continue
        e = d - (p[3] + (q[3] - p[3]) * t)
        near = e < sdf[s]
        sdf[s] = np.where(near, e, sdf[s])
        when[s] = np.where(near, p[2] + (q[2] - p[2]) * t, when[s])


for pts in cracks:
    for p, q in zip(pts, pts[1:]):
        segment(p, q, 0.045, 0)
for pts in hairs:
    for i, (p, q) in enumerate(zip(pts, pts[1:])):
        segment(p, q, 0.006, 0.9 * (1 - 0.6 * i / len(pts)))

# The floor's skin close to the groove, crazed: small flakes, fewer and larger the further out.
seeds = []
for side in (1, -1):
    v, gap = 0.012, 0.024
    while v < 0.30:
        n = max(4, round(LONG / (gap * 1.35)))
        off = rng.uniform(0, 1)
        for i in range(n):
            seeds.append((((i + off + rng.uniform(-0.36, 0.36)) / n * LONG) % LONG, side * (v + rng.uniform(-0.36, 0.36) * gap)))
        v += gap
        gap *= 1.32
seeds = np.array(seeds, np.float32)
gx, gy = wx.astype(np.float32), wy.astype(np.float32)
first = np.full((H, W), 1e9, np.float32)
second = np.full((H, W), 1e9, np.float32)
ia = np.zeros((H, W), np.int32)
ib = np.zeros((H, W), np.int32)
for i, (qx, qy) in enumerate(seeds):
    ddx = np.abs(gx - qx)
    ddx = np.minimum(ddx, LONG - ddx)
    d = ddx ** 2 + (gy - qy) ** 2
    c1 = d < first
    c2 = ~c1 & (d < second)
    second = np.where(c1, first, np.where(c2, d, second))
    ib = np.where(c1, ia, np.where(c2, i, ib))
    first = np.where(c1, d, first)
    ia = np.where(c1, i, ia)
lo, hi = np.minimum(ia, ib), np.maximum(ia, ib)
adx = np.abs(seeds[ia, 0] - seeds[ib, 0])
adx = np.minimum(adx, LONG - adx)
apart = np.hypot(adx, seeds[ia, 1] - seeds[ib, 1])
seam = (second - first) / (2 * np.maximum(apart, 1e-4))
mid = np.abs(seeds[ia, 1] + seeds[ib, 1]) / 2
C = len(seeds)
dice = rng.random((C, C))
opened = dice[lo, hi] < np.clip(0.92 - mid / 0.105, 0, 1)
cut = np.where(opened, seam - 0.0011 * np.clip(1.2 - mid / 0.12, 0.35, 1.2), 9.0)
when = np.where(cut < sdf, np.abs(Y) * 1.15, when)
sdf = np.minimum(sdf, cut)
faint = ~opened & (dice[hi, lo] < np.clip(0.8 - mid / 0.24, 0, 1))
line = np.maximum(line, np.where(faint, np.clip(1.3 - seam / 0.0015, 0, 1) * 0.65, 0))
when = np.where(sdf > 0.05, np.abs(Y) * 1.15, when)
side = rng.uniform(-1, 1, C)
lean = rng.uniform(0, 2 * math.pi, C)
ox = gx - seeds[ia, 0]
ox = ox - LONG * np.round(ox / LONG)
up = np.clip(1 - np.abs(Y) / 0.17, 0, 1) ** 0.9 * (0.6 * side[ia] + 0.8 * (ox * np.cos(lean[ia]) + (Y - seeds[ia, 1]) * np.sin(lean[ia])) / 0.035)

edge = np.clip((WIDE / 2 - np.abs(Y)) / 0.03, 0, 1)
R = np.clip(0.5 - sdf / (2 * SPREAD), 0, 1) * edge
G = np.clip(when / FAR, 0, 1)
B = line * edge
A = np.clip(0.5 + 0.5 * up, 0, 1)
img = (np.stack([R, G, B, A], -1) * 255 + 0.5).astype(np.uint8)[::-1]
save_png(os.path.join(sys.argv[1], 'Assets/Resources/SwordFightSkillFx/SwordCrownCracks.png'), img)
print('cracks', len(cracks), 'hairlines', len(hairs), 'flakes', C, 'covered %.2f%%' % (100 * (sdf < 0).mean()))
if len(sys.argv) > 2:
    flat = 175 + (img[..., 3].astype(float) - 128) * 0.35 - img[..., 2] * 0.35
    flat = np.where(img[..., 0] > 127, 40, flat)
    flat[np.abs(Y[::-1]) < 0.010] = 25
    save_png(sys.argv[2], np.repeat(np.clip(flat, 0, 255).astype(np.uint8)[..., None], 3, 2))

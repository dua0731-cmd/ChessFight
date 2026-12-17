"""A castle wall's surface as textures made by rules (2026-12-03).

JY: "쭉 이어진 벽 같은건 너가 적당히 형태만 절차적 기법으로 모델링하고, 그 외부의 질감은 텍스처로 구현하는게 나을거같은데?
쉐이더(=텍스처)에도 절차적 기법을 잘만 적용하면 벽돌 패턴도 성벽같고, 너무 타일링이 아니라 군데군데 얼룩지거나 그런 느낌을
잘 줄수 있을거같은데". The method is the usual one for stylized stone (Substance Designer walls; Polyhart's Stylized
Stone Wall Material Generator): lay the stones out first, give every stone its own random value, shape a height
picture with rounded bevels and a few chipped corners, and take the other maps from it.

  blender -b --factory-startup --python rr_walltex.py -- <out dir> [--ppm 384] [--seed 3]

Writes two seamless sets (they wrap left to right; the tile also wraps bottom to top):
  wall_*   16 m x 4 m of wall face: courses of differing height, stones of differing length, no joint over a joint,
           now and then one big stone that takes two courses.
  trim_*   16 m x 4 m sheet of bands for the parts that are not plain wall: base stones, the proud band, the parapet's
           sill, single blocks for merlons, plain stone.
Maps of each set: color (sRGB), normal (OpenGL, as Blender and Unity read it), height, rough, and mask with
R = edge (bevels, for a highlight), G = cavity (joints and next to them), B = moss order (0 = first to grow),
A = one random value per stone (a shader turns it into a different tone at every place the tile repeats).
"""
import math
import os
import sys

import numpy as np

STONE_HEX, JOINT_MUL = '#dccfbd', (0.47, 0.435, 0.40)           # the stone of JY's sheets; mortar as a darker, warmer stone
TILE_W, TILE_H = 16.0, 4.0
TRIM_ROWS = (('base', 0.0, 1.0), ('band', 1.0, 1.5), ('sill', 1.5, 2.4), ('block', 2.4, 3.4), ('plain', 3.4, 4.0))


def lin(hexcol):
    v = np.array([int(hexcol[i:i + 2], 16) / 255.0 for i in (1, 3, 5)], np.float32)
    return np.where(v <= 0.04045, v / 12.92, ((v + 0.055) / 1.055) ** 2.4).astype(np.float32)


def to_srgb(a):
    a = np.clip(a, 0.0, 1.0)
    return np.where(a <= 0.0031308, a * 12.92, 1.055 * np.power(a, 1 / 2.4) - 0.055)


def vnoise(h, w, cell, rng, octaves=1, wrap=True):
    """Smooth value noise in 0..1; cell in pixels. Wraps, so the texture stays seamless."""
    out = np.zeros((h, w), np.float32)
    amp, tot = 1.0, 0.0
    for o in range(octaves):
        c = max(2.0, cell / (2 ** o))
        gh, gw = max(2, int(round(h / c))), max(2, int(round(w / c)))
        g = rng.random((gh, gw)).astype(np.float32)
        ys = np.arange(h, dtype=np.float32) * gh / h
        xs = np.arange(w, dtype=np.float32) * gw / w
        y0, x0 = ys.astype(int), xs.astype(int)
        fy, fx = ys - y0, xs - x0
        fy, fx = fy * fy * (3 - 2 * fy), fx * fx * (3 - 2 * fx)
        y1, x1 = (y0 + 1) % gh, (x0 + 1) % gw
        top = g[y0][:, x0] * (1 - fx)[None, :] + g[y0][:, x1] * fx[None, :]
        bot = g[y1][:, x0] * (1 - fx)[None, :] + g[y1][:, x1] * fx[None, :]
        out += amp * (top * (1 - fy)[:, None] + bot * fy[:, None])
        tot += amp
        amp *= 0.5
    return out / tot


def blur(a, r, wrap_y=True):
    """Box blur three times (close to a Gaussian), wrapping."""
    r = max(1, int(r))
    for _ in range(3):
        for ax in (0, 1):
            pad = np.concatenate([np.take(a, range(-r, 0), axis=ax), a, np.take(a, range(0, r + 1), axis=ax)], axis=ax)
            c = np.cumsum(pad, axis=ax, dtype=np.float64)
            n = a.shape[ax]
            hi = np.take(c, range(2 * r + 1, 2 * r + 1 + n), axis=ax)
            lo = np.take(c, range(0, n), axis=ax)
            a = ((hi - lo) / (2 * r + 1)).astype(np.float32)
    return a


# ------------------------------------------------------------------ the layout: stones as rectangles
def circ(a, b, w):
    d = abs(a - b) % w
    return min(d, w - d)


def course(width, h, rng, avoid, lengths=(1.0, 2.6), fixed=None, min_bond=0.26):
    """Joints of one course that wraps round `width`: sorted positions in 0..width. avoid: joints of the course below
    (and above, for the tile's last course). fixed: (a, b) of a tall stone from the course below: joints there, none inside."""
    best = None
    for _ in range(80):
        if fixed:
            a, b = fixed
            span = (width - ((b - a) % width)) if (b - a) % width > 1e-6 else width
            start = b
        else:
            span, start = width, rng.uniform(0.0, width)
        ls = []
        while sum(ls) < span - 0.6:
            ls.append(rng.uniform(*lengths) * max(0.8, h / 0.85) ** 0.5)
        f = span / sum(ls)
        if not all(lengths[0] * 0.8 <= l * f <= lengths[1] * 1.25 for l in ls):
            continue
        cuts = np.cumsum([l * f for l in ls])
        joints = [(start + c) % width for c in cuts]
        if fixed:
            joints.append(fixed[1] % width)
            inner = [j for j in joints if circ(j, fixed[0], width) > 1e-4 and circ(j, fixed[1], width) > 1e-4]
        else:
            inner = joints
        gap = min([circ(j, a_, width) for j in inner for a_ in avoid] or [9.9])
        if best is None or gap > best[0]:
            best = (gap, sorted(set(round(j, 5) for j in joints)))
        if gap >= min_bond:
            break
    return best[1]


def tile_layout(rng, width=TILE_W, height=TILE_H, n=5, tall_p=0.45):
    """Stones of the wrapping wall tile: [(x0, x1, z0, z1)] with x1 > x0 (x1 may pass the tile's right edge: it wraps)."""
    hs = np.array([rng.uniform(0.86, 1.14) for _ in range(n)])
    hs = hs * height / hs.sum()
    z = np.concatenate([[0.0], np.cumsum(hs)])
    stones, courses, tall, tall_at = [], [], {}, []
    for i in range(n):
        avoid = list(courses[i - 1]) if i else []
        if i == n - 1:
            avoid += list(courses[0])                                   # the tile repeats upward: mind the first course too
        j = course(width, hs[i], rng, avoid, fixed=tall.get(i))
        courses.append(j)
        spans = [(j[k], j[(k + 1) % len(j)] if k + 1 < len(j) else j[0] + width) for k in range(len(j))]
        t = tall.get(i)
        cand = [s for s in spans if 1.2 <= (s[1] - s[0]) <= 1.9] if (i < n - 1 and i not in tall and rng.random() < tall_p) else []
        cand = [s for s in cand if all(circ((s[0] + s[1]) / 2 % width, c0, width) > 3.0 for c0 in tall_at)]
        pick = cand[int(rng.integers(len(cand)))] if cand else None
        for (a, b) in spans:
            if t and circ(a, t[0], width) < 1e-4 and circ(b % width, t[1] % width, width) < 1e-4:
                continue                                                # the tall stone from below fills this place
            if pick and (a, b) == pick:
                stones.append((a, b, z[i], z[i + 2]))
                tall[i + 1] = (a % width, b % width)
                tall_at.append((a + b) / 2 % width)
            else:
                stones.append((a, b, z[i], z[i + 1]))
    return stones, list(z)


def row_layout(rng, z0, z1, width=TILE_W, lengths=(1.4, 2.6)):
    j = course(width, z1 - z0, rng, [], lengths=lengths)
    return [(j[k], j[k + 1] if k + 1 < len(j) else j[0] + width, z0, z1) for k in range(len(j))]


# ------------------------------------------------------------------ painting the maps
def paint(stones, width, height, ppm, rng, joint=0.019, relief=0.065, plain_rows=(), chip_p=0.3):
    W, H = int(round(width * ppm)), int(round(height * ppm))
    hgt = np.zeros((H, W), np.float32)             # metres above the joint
    sid = np.zeros((H, W), np.float32)             # one random value per stone
    edge = np.zeros((H, W), np.float32)
    stone = np.zeros((H, W), np.float32)           # 1 on stones, 0 in joints
    grad = np.zeros((H, W), np.float32)            # a soft light-to-dark sweep across each stone
    for (x0, x1, z0, z1) in stones:
        for shift in (0.0, -width, width):         # a stone that passes the edge is painted on both sides
            a0, a1 = x0 + shift, x1 + shift
            px0, px1 = max(0, int(math.floor(a0 * ppm))), min(W, int(math.ceil(a1 * ppm)))
            pz0, pz1 = max(0, int(math.floor(z0 * ppm))), min(H, int(math.ceil(z1 * ppm)))
            if px1 <= px0 or pz1 <= pz0:
                continue
            xs = (np.arange(px0, px1) + 0.5) / ppm
            zs = (np.arange(pz0, pz1) + 0.5) / ppm
            cx, cz = (a0 + a1) / 2, (z0 + z1) / 2
            hx, hz = (a1 - a0) / 2 - joint, (z1 - z0) / 2 - joint
            key = (round(x0 % width, 4), round(z0, 4))
            srng = np.random.default_rng(abs(hash(key)) % (2 ** 32))    # the same stone gets the same looks on both sides
            r = min(0.045 + 0.035 * srng.random(), hx * 0.5, hz * 0.5)
            qx = np.abs(xs - cx)[None, :] - (hx - r)
            qz = np.abs(zs - cz)[:, None] - (hz - r)
            sd = np.sqrt(np.maximum(qx, 0) ** 2 + np.maximum(qz, 0) ** 2) + np.minimum(np.maximum(qx, qz), 0) - r
            if srng.random() < chip_p:             # a chipped corner: one corner cut away on a slant
                sx, sz = (1 if srng.random() < 0.5 else -1), (1 if srng.random() < 0.5 else -1)
                c = 0.05 + 0.09 * srng.random()
                d = ((xs - cx)[None, :] * sx / max(hx, 1e-3) * hx + (zs - cz)[:, None] * sz / max(hz, 1e-3) * hz - (hx + hz - c)) / math.sqrt(2)
                sd = np.maximum(sd, d)
            bev = 0.062 + 0.03 * srng.random() + 0.014 * min(2.0, (z1 - z0))
            t = np.clip(-sd / bev, 0.0, 1.0)
            prof = np.sin(t * (math.pi / 2))
            top = relief * (0.82 + 0.3 * srng.random())                 # some stones stand prouder
            tx, tz = srng.uniform(-1, 1) * 0.022, srng.uniform(-1, 1) * 0.022
            tilt = tx * (xs - cx)[None, :] + tz * (zs - cz)[:, None]    # every stone's face leans its own way a little
            hh = prof * (top + tilt)
            inside = sd < 0
            reg = (slice(pz0, pz1), slice(px0, px1))
            hgt[reg] = np.where(inside, hh, hgt[reg])
            sid[reg] = np.where(inside, 0.04 + 0.92 * srng.random(), sid[reg])
            edge[reg] = np.where(inside, (1 - t) ** 1.6, edge[reg])
            stone[reg] = np.where(inside, 1.0, stone[reg])
            ang = srng.uniform(0, 2 * math.pi)
            g = (math.cos(ang) * (xs - cx)[None, :] / max(hx, 1e-3) + math.sin(ang) * (zs - cz)[:, None] / max(hz, 1e-3)) * 0.5
            grad[reg] = np.where(inside, g, grad[reg])
    for (z0, z1) in plain_rows:                    # plain stone without joints (tops and cheeks of blocks)
        r0, r1 = int(z0 * ppm), int(z1 * ppm)
        hgt[r0:r1] = relief
        stone[r0:r1] = 1.0
        sid[r0:r1] = 0.5
        edge[r0:r1] = 0.0
        grad[r0:r1] = 0.0
    # normal from the height (true to the relief)
    gz, gx = np.gradient(hgt, 1.0 / ppm)
    gx = (np.roll(hgt, -1, axis=1) - np.roll(hgt, 1, axis=1)) * ppm / 2      # wrap left to right
    nx, nz = -gx, -gz
    inv = 1.0 / np.sqrt(nx * nx + nz * nz + 1.0)
    normal = np.stack([nx * inv * 0.5 + 0.5, nz * inv * 0.5 + 0.5, inv * 0.5 + 0.5], axis=-1)
    # cavity: the joints and the stone right beside them
    cav = np.clip(blur(1.0 - stone, 0.02 * ppm) * 1.6, 0.0, 1.0)
    cav = np.maximum(cav, 1.0 - stone)
    # colour: clean stone, painted in broad soft planes; nothing gritty
    base = lin(STONE_HEX)
    m1 = vnoise(H, W, 0.75 * ppm, rng, 2) - 0.5
    m2 = vnoise(H, W, 0.22 * ppm, rng, 1) - 0.5
    val = 1.0 + 0.045 * m1 * 2 + 0.018 * m2 * 2 + 0.05 * grad
    col = base[None, None, :] * val[..., None]
    jcol = base * np.array(JOINT_MUL, np.float32)
    col = col * stone[..., None] + jcol[None, None, :] * (1 - stone[..., None])
    # moss order: joints and the foot of each stone first, then by a soft noise
    near = np.clip(blur(1.0 - stone, 0.09 * ppm) * 3.0, 0, 1)            # 1 at a joint, fading over the stone beside it
    blobs = vnoise(H, W, 0.55 * ppm, rng, 2)
    moss = np.clip(0.42 * (1 - near) + 0.58 * blobs, 0, 1)
    rough = np.clip(0.80 + 0.06 * (sid - 0.5) + 0.12 * (1 - stone), 0, 1)
    hn = np.clip(hgt / (relief * 1.15), 0, 1)
    return dict(color=to_srgb(col), normal=normal, height=hn, rough=rough,
                mask=np.stack([edge, cav, moss, sid], axis=-1))


def save(arr, path, alpha=None):
    import bpy
    h, w = arr.shape[:2]
    if arr.ndim == 2:
        arr = np.stack([arr, arr, arr], axis=-1)
    a = np.ones((h, w, 1), np.float32) if arr.shape[2] == 3 else arr[..., 3:4]
    rgba = np.concatenate([arr[..., :3], a], axis=-1).astype(np.float32)
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    img.alpha_mode = 'CHANNEL_PACKED'                               # the alpha is data: never multiply the colour by it
    img.pixels.foreach_set(rgba.ravel())
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)


def make(out, ppm=384, seed=3):
    os.makedirs(out, exist_ok=True)
    rng = np.random.default_rng(seed)
    stones, z = tile_layout(rng)
    maps = paint(stones, TILE_W, TILE_H, ppm, rng)
    for k, v in maps.items():
        save(v, os.path.join(out, 'wall_%s.png' % k))
    print('WALLTEX wall: %d stones, courses %s, %d x %d px' % (len(stones), ' '.join('%.2f' % (b - a) for a, b in zip(z[:-1], z[1:])),
                                                               int(TILE_W * ppm), int(TILE_H * ppm)), flush=True)
    rng = np.random.default_rng(seed + 100)
    rows = dict((n, (a, b)) for n, a, b in TRIM_ROWS)
    st = row_layout(rng, *rows['base'], lengths=(1.6, 2.8)) + row_layout(rng, *rows['band'], lengths=(1.8, 3.0))
    st += row_layout(rng, *rows['sill'], lengths=(1.1, 2.0))
    a, b = rows['block']
    st += [(k * 1.2, min((k + 1) * 1.2, TILE_W), a, b) for k in range(14)]   # single blocks 1.2 m long (two make a merlon), and a short one
    maps = paint(st, TILE_W, TILE_H, ppm, rng, plain_rows=(rows['plain'],))
    for k, v in maps.items():
        save(v, os.path.join(out, 'trim_%s.png' % k))
    print('WALLTEX trim: %d stones' % len(st), flush=True)


if __name__ == '__main__':
    argv = sys.argv[sys.argv.index('--') + 1:]
    opt = dict(zip(argv[1::2], argv[2::2]))
    make(argv[0], int(opt.get('--ppm', '384')), int(opt.get('--seed', '3')))

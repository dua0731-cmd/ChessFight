"""The light in the air of the grand stair hall, for whatever moves in it (JY, 2026-12-28): what arrives at a point from each of the six sides,
reckoned from the half metre cubes of light the floor's mirror already uses (Hall3_Field.cffield, look3/field.py) and the game's sky over the
glass roof.   python around.py LOOK3_FOLDER SKY.exr OUT.cffield

OUT has the field's own form (HallFieldImporter): 3 x int size, 3 x float low corner, float cell, then RGBA8, x fastest. Six slabs one after
the other along z: the light on a surface that looks to +x, -x, +y, -y, +z, -z (rgb = sqrt(light / 4); times a surface's colour it is what
leaves it, as in the hall's light pictures), a = how much of the baked sun comes through there.
"""
import os, struct, sys, time
from concurrent.futures import ProcessPoolExecutor
import numpy as np
import exr

LOW, CELL, SIZE = np.array([-37., -5., -15.], 'f4'), 2.0, (40, 24, 88)             # the field's low corner; cells of 2 m; x y z
RAYS, REACH = 112, 170.0
SUN = np.array([.441, .792, .421], 'f4'); SUN /= np.linalg.norm(SUN)
BRIGHT, COLOUR, PANE = 3.2, .74, np.array([.955, .985, 1.], 'f4') * .90           # Look3Sky's numbers; a pane lets nine tenths through
ROOF = (float(os.environ.get('ROOF', '.4')), 25.0)                                      # the glazing bars' four sides count for more than the share they cover: from this height on, that much of it


def field(path):
    d = open(path, 'rb').read(); n = struct.unpack('<3i', d[:12]); low = np.array(struct.unpack('<3f', d[12:24]), 'f4'); cell = struct.unpack('<f', d[24:28])[0]
    a = np.frombuffer(d, 'u1', offset=28).reshape(n[2], n[1], n[0], 4).astype('f4') / 255
    sizes = [np.concatenate([(a[..., :3] ** 2) * 4, a[..., 3:]], -1)]
    for _ in range(4):                                                              # the smaller sizes, light weighed by what is covered
        b = sizes[-1]; z, y, x = [max(1, s // 2) for s in b.shape[:3]]; b = b[:z * 2, :y * 2, :x * 2].reshape(z, 2, y, 2, x, 2, 4)
        w = b[..., 3:] + .002; light = (b[..., :3] * w).sum((1, 3, 5)) / w.sum((1, 3, 5)); cover = np.minimum(b[..., 3:].mean((1, 3, 5)) * 1.6, 1)
        sizes.append(np.concatenate([light, cover], -1))
    return sizes, low, cell


def sky(path):
    e = exr.read(path); p = np.stack([e['R'], e['G'], e['B']], -1)[::-1]                # rows from below, as the texture has them
    p = p.reshape(128, 16, 256, 16, 3).mean((1, 3))
    def look(way):
        low = np.clip((.05 - way[:, 1]) / .13, 0, 1)[:, None]; y = np.maximum(way[:, 1], .035)
        u = .5 - np.arctan2(way[:, 2], way[:, 0]) / (2 * np.pi); v = np.arctan2(y, np.hypot(way[:, 0], way[:, 2])) / np.pi + .5
        c = p[np.clip((v * 128).astype(int), 0, 127), (u * 256).astype(int) % 256] * BRIGHT; g = c @ np.array([.2126, .7152, .0722], 'f4')
        c = g[:, None] + (c - g[:, None]) * COLOUR
        return (c + (np.array([.86, .92, 1.], 'f4') * 1.05 - c) * low * .85) * PANE
    return look


def sphere(n):
    k = np.arange(n) + .5; y = 1 - 2 * k / n; a = np.pi * (1 + 5 ** .5) * k; r = np.sqrt(1 - y * y)
    return np.stack([np.cos(a) * r, y, np.sin(a) * r], -1).astype('f4')


def march(F, low, cell, p, d, spread, rng):
    """light coming to p from the way d, seen as a cone; what is left open at the end"""
    n = len(p); t = np.full(n, .55, 'f4'); left = np.ones(n, 'f4'); c = np.zeros((n, 3), 'f4'); on = np.arange(n)
    while len(on):
        hop = np.maximum(.38, t[on] * .10); wide = np.maximum(cell, 2 * spread * t[on]); k = np.minimum(np.log2(wide / cell), 4); lv = np.minimum((k + rng.random(len(on))).astype(int), 4)
        q = p[on] + d[on] * (t[on] + hop * .5)[:, None]; s = np.zeros((len(on), 4), 'f4'); inside = np.zeros(len(on), bool)
        for L in range(5):
            m = np.nonzero(lv == L)[0]
            if not len(m): continue
            f = F[L]; i = ((q[m] - low) / (cell * 2 ** L) + rng.random((len(m), 3)) - .5); i = np.floor(i).astype(int); ok = ((q[m] >= low) & (q[m] < low + np.array(F[0].shape[2::-1]) * cell)).all(1)
            i = np.clip(i, 0, np.array(f.shape[2::-1]) - 1); s[m] = f[i[:, 2], i[:, 1], i[:, 0]]; inside[m] = ok
        s[:, 3] *= np.where(q[:, 1] > ROOF[1], ROOF[0], 1)
        a = 1 - np.clip(1 - s[:, 3], 0, 1) ** (hop / (cell * .55 * 2. ** (.5 * lv))); a[~inside] = 0
        c[on] += (left[on] * a)[:, None] * s[:, :3]; left[on] *= 1 - a; t[on] += hop
        on = on[inside & (left[on] > .02) & (t[on] < REACH)]
    return c, left


def some(job):
    look3, skyfile, points, seed = job
    F, low, cell = field(look3 + '/Hall3_Field.cffield'); look = sky(skyfile); rng = np.random.default_rng(seed); D = sphere(RAYS); spread = np.sqrt(4 / RAYS); sides = np.concatenate([np.eye(3), -np.eye(3)])[[0, 3, 1, 4, 2, 5]].astype('f4')
    W = np.maximum(D @ sides.T, 0) * (4 / RAYS)                                      # light on each side = sum of L cos dw / pi
    out = np.zeros((len(points), 6, 3), 'f4'); sun = np.zeros(len(points), 'f4'); block = 600
    for k in range(0, len(points), block):
        p = points[k:k + block]; n = len(p); o = np.repeat(p, RAYS, 0) + (rng.random((n * RAYS, 3)) - .5).astype('f4') * .5; d = np.tile(D, (n, 1))
        c, left = march(F, low, cell, o, d, spread, rng); c += left[:, None] * look(d)
        out[k:k + block] = np.einsum('prc,rs->psc', c.reshape(n, RAYS, 3), W)
        m = 24; o = np.repeat(p, m, 0) + (rng.random((n * m, 3)) - .5).astype('f4') * CELL; sun[k:k + block] = march(F, low, cell, o, np.tile(SUN, (n * m, 1)) , .02, rng)[1].reshape(n, m).mean(1)
    return out, sun


def light_at(look3, skyfile, points, workers=14):
    parts = np.array_split(np.asarray(points, 'f4'), workers * 3)
    with ProcessPoolExecutor(workers) as pool: got = list(pool.map(some, [(look3, skyfile, p, 7 + k) for k, p in enumerate(parts)]))
    return np.concatenate([g[0] for g in got]), np.concatenate([g[1] for g in got])


def main(look3, skyfile, to):
    t0 = time.time(); nx, ny, nz = SIZE; z, y, x = np.meshgrid(np.arange(nz), np.arange(ny), np.arange(nx), indexing='ij'); P = LOW + (np.stack([x, y, z], -1).reshape(-1, 3) + .5) * CELL
    F, low, cell = field(look3 + '/Hall3_Field.cffield'); f = F[1][..., 3]; i = np.floor((P - low) / 1.0).astype(int); ok = ((i >= 0) & (i < np.array(f.shape[::-1]))).all(1); i = np.clip(i, 0, np.array(f.shape[::-1]) - 1)
    # a point in a wall knows nothing: it takes what its neighbours in the open have
    solid = np.where(ok, f[i[:, 2], i[:, 1], i[:, 0]], 1) > .55
    out, sun = np.zeros((len(P), 6, 3), 'f4'), np.zeros(len(P), 'f4'); out[~solid], sun[~solid] = light_at(look3, skyfile, P[~solid]); print('%.0f s, %d points, %d in walls' % (time.time() - t0, len(P), solid.sum()), flush=True)
    a = np.concatenate([out.reshape(len(P), 18), sun[:, None]], 1).reshape(nz, ny, nx, 19); m = (~solid).reshape(nz, ny, nx, 1).astype('f4'); a *= m
    for _ in range(6):
        s, w = np.zeros_like(a), np.zeros_like(m)
        for ax in range(3):
            for by in (-1, 1):
                r = np.roll(a, by, ax); v = np.roll(m, by, ax); edge = [slice(None)] * 4; edge[ax] = 0 if by == 1 else -1; r[tuple(edge)] = 0; v[tuple(edge)] = 0; s += r * v; w += v
        new = (m == 0) & (w > 0); n3 = new[..., 0]; a[n3] = s[n3] / w[n3]; m[n3] = 1
    slabs = [np.concatenate([np.sqrt(np.clip(a[..., k * 3:k * 3 + 3] / 4, 0, 1)), a[..., 18:]], -1) for k in range(6)]
    data = np.round(np.concatenate(slabs, 0) * 255).astype('u1')
    with open(to, 'wb') as g: g.write(struct.pack('<3i4f', nx, ny, nz * 6, *LOW, CELL) + data.tobytes())
    print('%.0f s' % (time.time() - t0), to, data.shape, 'mean light', a[m[..., 0] > 0][:, :18].mean(0).reshape(6, 3).round(3).tolist())


if __name__ == '__main__': main(*sys.argv[1:4])

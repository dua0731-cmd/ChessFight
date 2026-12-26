# R1121 12-22: the menagerie's waterfall's water (RM_Waterfall.shader _Water): how the falling water gathers and tears, worked
# out by dropping it. One tile is 4.8 m of the brink (u) by 2.4 s of water (v = when it left the brink). 40 million parcels
# leave the brink evenly, each with the turbulence it had there (eddies 0.1 - 1 m, up to ~0.5 m/s across), and fly on
# freely: neighbours that converge heap into strands, those that part leave gaps - the longer the fall the more. A share of
# it is torn to fine spray by the air, which slows it: it trails behind the heavy clumps (a comet's tail, up the fall) and
# spreads. What is written is how much water there is at each point, at four moments of the fall:
#   R G B A   at 0.12, 0.38, 0.68, 1.0 of the time to the pool, each 0..1 (its own mean 0.5)
#   python.exe rm_fall_water.py ../../../Assets/Resources/RoyalMenagerie/Water/RM_FallWater.png
# (Blender's own python: numpy; a count of parcels may follow, and -look for each moment by itself; some 5 minutes)
import struct, sys, zlib
import numpy as np

N = 1024
LS, LT = 4.8, 2.4               # metres, seconds a tile
FALL, V0, VD, G = 1.259, 2.452, .3, 9.81
STAGES = (.12, .38, .68, 1.0)

def smooth(t): return t * t * t * (t * (t * 6 - 15) + 10)

def noise_at(u, v, nu, nv, seed):
    """periodic value noise (nu x nv cells over the tile), -1..1, at tile coordinates u, v"""
    r = np.random.default_rng(seed).random((nv, nu)).astype(np.float32) * 2 - 1
    x, y = u * nu, v * nv
    iu, iv = np.floor(x).astype(np.int32), np.floor(y).astype(np.int32)
    fu, fv = smooth(x - iu), smooth(y - iv)
    a, b = r[iv % nv, iu % nu], r[iv % nv, (iu + 1) % nu]
    c, d = r[(iv + 1) % nv, iu % nu], r[(iv + 1) % nv, (iu + 1) % nu]
    return (a * (1 - fu) + b * fu) * (1 - fv) + (c * (1 - fu) + d * fu) * fv

# the turbulence at the brink: cells across the tile, along it, speed (m/s)
ACROSS = ((5, 5, .30), (11, 11, .34), (25, 22, .26), (56, 44, .17), (120, 80, .09))
DOWN = ((6, 7, .5), (14, 16, .5), (34, 34, .35))

STICK = .34
def drop(stage_list, count, seed, fine, lag, spread, soft=.012):
    """the water at each stage: `count` parcels; a share `fine` of them spray, lagging `lag` s (mean, at the pool) behind
    and spreading `spread` m (sigma, at the pool)"""
    out = [np.zeros(N * N, np.float64) for _ in stage_list]
    g = np.random.default_rng(seed)
    left = count
    while left > 0:
        n = min(left, 4_000_000); left -= n
        u, v = g.random(n, np.float32), g.random(n, np.float32)
        us = [noise_at(u, v, nu, nv, 100 + i) for i, (nu, nv, a) in enumerate(ACROSS)]
        ws = [noise_at(u, v, nu, nv, 200 + i) for i, (nu, nv, a) in enumerate(DOWN)]
        spray = g.random(n) < fine
        e = g.exponential(1.0, n).astype(np.float32) * spray
        r1 = g.standard_normal(n).astype(np.float32) * spray
        r2, r3 = g.standard_normal(n).astype(np.float32), g.standard_normal(n).astype(np.float32)
        for k, f in enumerate(stage_list):
            tau = f * FALL
            speed = np.hypot(V0, VD + G * tau)
            # water that meets does not pass through: a heap no wider than its own eddies
            ds = sum(a * tau / (1 + abs(a) * tau / (STICK * LS / nu)) * w for (nu, nv, a), w in zip(ACROSS, us)) + r1 * spread * f ** 1.5 + r2 * soft * (.4 + f)
            dt = -sum(a * tau / speed / (1 + a * tau / speed / (STICK * LT / nv)) * w for (nu, nv, a), w in zip(DOWN, ws)) + e * lag * f ** 2 + r3 * soft * .35 * (.4 + f)
            iu = np.floor((u + ds / LS) * N).astype(np.int64) % N
            iv = np.floor((v + dt / LT) * N).astype(np.int64) % N
            out[k] += np.bincount(iv * N + iu, minlength=N * N)
    return [o.reshape(N, N) / (count / (N * N)) for o in out]

F = np.fft.fftfreq(N)
def blur(a, su, sv=None):
    sv = su if sv is None else sv
    k = np.exp(-2 * np.pi ** 2 * ((F[None, :] * su) ** 2 + (F[:, None] * sv) ** 2))
    return np.real(np.fft.ifft2(np.fft.fft2(a) * k))

def tone(d):
    """how much water -> 0..1 with its own mean at one half"""
    h = 1 - np.exp(-np.maximum(d, 0) * .95)
    h = (h - h.mean()) / (h.std() * 4.6) + .5
    return np.clip(h, 0, 1)

def write_png(path, a):
    a = np.asarray(a)
    if a.dtype != np.uint8:
        a = np.clip(a * 255.0 + 0.5, 0, 255).astype(np.uint8)
    if a.ndim == 2: a = a[..., None]
    h, w, c = a.shape
    ct = {1: 0, 2: 4, 3: 2, 4: 6}[c]
    raw = np.concatenate([np.zeros((h, 1), np.uint8), a.reshape(h, w * c)], axis=1).tobytes()
    def chunk(t, d):
        return struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d) & 0xffffffff)
    with open(path, 'wb') as f:
        f.write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, ct, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))

if __name__ == '__main__':
    out = sys.argv[1]
    count = int(float(sys.argv[2])) if len(sys.argv) > 2 and sys.argv[2][0] != '-' else 40_000_000
    fields = drop(STAGES, count, 7, .45, .13, .07)
    fields = [blur(f, .8) for f in fields]
    for f, s in zip(fields, STAGES):
        print('%.2f: sd %.3f max %.1f  empty %.3f' % (s, f.std(), f.max(), (f < .15).mean()))
    img = np.stack([tone(f) for f in fields], -1)
    write_png(out, img[::-1])
    if '-look' in sys.argv:
        for k in range(4): write_png(out.replace('.png', '_%d.png' % k), img[::-1, :, k])
        np.save(out.replace('.png', '.npy'), img.astype(np.float32))

"""R02 for zone 3's sabre-arch stand: the parade sand of the concept sheet FD_C3 (warm golden sand between the officers'
seats, no straw, no lines) as a seamless world-tiled picture for ChessFight/WorldTiled (one tile = 4 x 4 m). Made from
periodic noise (filtered in Fourier space, so it wraps) plus scattered grains that wrap round the edges; the normal
picture is plain RGB (normal * .5 + .5), as the shader wants. The terrace's and gallery's flagstones and the seats'
planks reuse the knight stables' world-tiled floors (PR_KS_Floor_YardPaving, PR_KS_Floor_LoftPlanks).

  "C:/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" -I z3_floor_textures.py
"""
import os
import struct
import zlib
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, '..', '..', '..', '..', '..'))
OUT = os.path.join(REPO, 'Assets', 'Resources', 'FlagDrillYard', 'Z3')
N = 1024                      # pixels per 4 m tile (4 mm a pixel)
rng = np.random.default_rng(1213)


def png(path, rgb):
    """An 8-bit RGB PNG of rgb (h, w, 3 floats 0..1, row 0 at the top)."""
    a = (np.clip(rgb, 0, 1) * 255 + 0.5).astype(np.uint8)
    h, w = a.shape[:2]
    raw = b''.join(b'\x00' + a[y].tobytes() for y in range(h))
    chunk = lambda t, d: struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d) & 0xffffffff)
    with open(path, 'wb') as f:
        f.write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 2, 0, 0, 0))
                + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))


def noise(cells):
    """Periodic noise with features about N / cells pixels across, -1..1."""
    f = np.fft.fftfreq(N) * N
    r = np.sqrt(f[:, None] ** 2 + f[None, :] ** 2)
    spec = np.fft.fft2(rng.standard_normal((N, N))) * np.exp(-(r / cells) ** 2)
    n = np.real(np.fft.ifft2(spec))
    return n / np.abs(n).max()


def grains(count, r0, r1):
    """Wrapped round bumps (a height field 0..1) and their per-grain tone (-1..1)."""
    h = np.zeros((N, N))
    tone = np.zeros((N, N))
    yy, xx = np.mgrid[0:N, 0:N]
    for _ in range(count):
        cx, cy, r = rng.uniform(0, N), rng.uniform(0, N), rng.uniform(r0, r1)
        t = rng.uniform(-1, 1)
        x0, x1, y0, y1 = int(cx - r - 1), int(cx + r + 2), int(cy - r - 1), int(cy + r + 2)
        ys, xs = np.arange(y0, y1) % N, np.arange(x0, x1) % N
        dx = (np.arange(x0, x1) - cx)[None, :]
        dy = (np.arange(y0, y1) - cy)[:, None]
        d = np.sqrt(dx ** 2 + dy ** 2) / r
        bump = np.clip(1 - d ** 2, 0, None)
        sub = np.ix_(ys, xs)
        h[sub] = np.maximum(h[sub], bump)
        tone[sub] = np.where(bump > 0.05, t, tone[sub])
    return h, tone


def main():
    os.makedirs(OUT, exist_ok=True)
    base = np.array([0.882, 0.737, 0.522])          # FD_C3's sand, sRGB (#e1bc85)
    broad = noise(6)                                  # trodden / raked patches, about 0.7 m
    mid = noise(40)                                   # clumps, about 0.1 m
    fine = noise(300)                                 # grain
    pebble_h, pebble_t = grains(900, 2.0, 5.5)        # coarse grains and small pebbles, 8 - 22 mm
    light = 1 + 0.07 * broad + 0.05 * mid + 0.06 * fine
    rgb = base[None, None, :] * light[..., None]
    # the grains: a touch lighter or darker and a little warmer or greyer each
    g = pebble_h[..., None] > 0.05
    shade = np.stack([1 + 0.16 * pebble_t, 1 + 0.13 * pebble_t, 1 + 0.06 * pebble_t], -1) * (0.97 + 0.06 * pebble_h[..., None])
    rgb = np.where(g, rgb * shade, rgb)
    png(os.path.join(OUT, 'FDY_Z3_Sand_Albedo.png'), rgb)
    # the normal: height from the clumps, the grain and the pebbles, slopes wrapped round the edges
    h = 0.35 * mid + 0.25 * fine + 1.2 * pebble_h
    k = 2.2
    du = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * k
    dv = (np.roll(h, 1, 0) - np.roll(h, -1, 0)) * 0.5 * k     # row 0 is the top: v grows upward
    n = np.stack([-du, -dv, np.ones_like(h)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    png(os.path.join(OUT, 'FDY_Z3_Sand_Normal.png'), n * 0.5 + 0.5)
    print('z3_floor_textures: wrote', OUT)


main()

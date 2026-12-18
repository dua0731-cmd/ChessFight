"""R1080 (12-18, the user: "바닥을 입자로 만들어서 행진하게 만들어 바닥 재질 입혀주고"): the parade ground's sand as a
seamless world-tiled picture for ChessFight/WorldTiled (one tile = 6 x 6 m, 2048 px, about 3 mm a pixel), replacing the
grey box's flat M_DrillSand on "FDY parade sand". A drill ground, not a beach: packed sand trodden flat by the blocks,
dense with grains (every pixel its own grain of sand), coarse grains and small pebbles, and boot prints everywhere - the
blocks march east and west, so most prints point along x, some turned (the about turns), older ones half trodden out.

Made from periodic noise (filtered in Fourier space, so it wraps) plus prints and pebbles stamped with wrap-around; the
normal picture is plain RGB (normal * .5 + .5), as the shader wants. Same conventions as Rules/Z3/z3_floor_textures.py.

  "C:/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" -I z1_parade_sand.py
"""
import os
import struct
import zlib
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, '..', '..', '..', '..', '..'))
OUT = os.path.join(REPO, 'Assets', 'Resources', 'FlagDrillYard', 'Z1')
N = 2048                      # pixels per tile
TILE = 6.0                    # metres per tile
PX = N / TILE                 # pixels a metre
rng = np.random.default_rng(1218)


def png(path, rgb):
    """An 8-bit RGB PNG of rgb (h, w, 3 floats 0..1, row 0 at the top)."""
    a = (np.clip(rgb, 0, 1) * 255 + 0.5).astype(np.uint8)
    h, w = a.shape[:2]
    raw = b''.join(b'\x00' + a[y].tobytes() for y in range(h))
    chunk = lambda t, d: struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d) & 0xffffffff)
    with open(path, 'wb') as f:
        f.write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 2, 0, 0, 0))
                + chunk(b'IDAT', zlib.compress(raw, 6)) + chunk(b'IEND', b''))


def noise(cells):
    """Periodic noise with features about N / cells pixels across, -1..1."""
    f = np.fft.fftfreq(N) * N
    r = np.sqrt(f[:, None] ** 2 + f[None, :] ** 2)
    spec = np.fft.fft2(rng.standard_normal((N, N))) * np.exp(-(r / cells) ** 2)
    n = np.real(np.fft.ifft2(spec))
    return n / np.abs(n).max()


def stamp(field, cx, cy, patch, mode):
    """Lays `patch` (h, w) centred on (cx, cy) into `field`, wrapping round the edges; mode 'max', 'min' or 'add'."""
    h, w = patch.shape
    x0, y0 = int(round(cx - w / 2)), int(round(cy - h / 2))
    ys, xs = np.arange(y0, y0 + h) % N, np.arange(x0, x0 + w) % N
    sub = np.ix_(ys, xs)
    if mode == 'max':
        field[sub] = np.maximum(field[sub], patch)
    elif mode == 'min':
        field[sub] = np.minimum(field[sub], patch)
    else:
        field[sub] += patch


def pebbles(count, r0, r1, height, tone):
    """Round bumps r0..r1 px into `height` (max) with a tone each into `tone`."""
    for _ in range(count):
        r = rng.uniform(r0, r1)
        s = int(np.ceil(r)) * 2 + 3
        yy, xx = np.mgrid[0:s, 0:s] - (s - 1) / 2
        # a little out of round, turned at random
        a = rng.uniform(0, np.pi)
        u, v = xx * np.cos(a) + yy * np.sin(a), -xx * np.sin(a) + yy * np.cos(a)
        d = np.sqrt((u / (r * rng.uniform(.75, 1.0))) ** 2 + (v / r) ** 2)
        bump = np.clip(1 - d ** 2, 0, None) ** .7
        cx, cy = rng.uniform(0, N), rng.uniform(0, N)
        stamp(height, cx, cy, bump, 'max')
        t = rng.uniform(-1, 1)
        stamp(tone, cx, cy, np.where(bump > .05, t * bump, 0.0), 'add')


def sole(length_m, width_m, angle, depth):
    """A boot print: a sole (ball and toe) and a heel with a gap, rounded ends, as a dent (negative) with a small
    pushed-up rim. Returns the height patch (dent < 0, rim > 0)."""
    L, W = length_m * PX, width_m * PX
    s = int(L * 1.3) + 6
    yy, xx = np.mgrid[0:s, 0:s] - (s - 1) / 2
    u = xx * np.cos(angle) + yy * np.sin(angle)          # along the foot, toe at +u
    v = -xx * np.sin(angle) + yy * np.cos(angle)
    # the sole: from 0.05 L behind the middle to the toe, widest at the ball; the heel: the back 30 %
    fore = (u > -0.08 * L) & (u < 0.5 * L)
    half_w = np.where(u > 0.25 * L, W * .5 * np.sqrt(np.clip(1 - ((u - 0.25 * L) / (0.25 * L)) ** 2, 0, 1)), W * .5)
    in_fore = fore & (np.abs(v) < half_w * np.where(u < 0.05 * L, .85, 1.0))
    heel_c = -0.36 * L
    in_heel = ((u - heel_c) / (0.14 * L)) ** 2 + (v / (W * .42)) ** 2 < 1
    inside = (in_fore | in_heel).astype(float)
    # soften the edge a little (two pixels) so the dent has walls, not cliffs
    soft = inside.copy()
    for _ in range(2):
        soft = (soft + np.roll(soft, 1, 0) + np.roll(soft, -1, 0) + np.roll(soft, 1, 1) + np.roll(soft, -1, 1)) / 5
    # tread: bars across the sole and the heel, pressed deeper
    tread = (np.sin(u / (0.03 * PX) * 2 * np.pi) > .2) * inside
    dent = -(soft * .65 + tread * .35) * depth
    # the rim the boot pushed up: a ring just outside the print
    ring = soft.copy()
    for _ in range(3):
        ring = (ring + np.roll(ring, 2, 0) + np.roll(ring, -2, 0) + np.roll(ring, 2, 1) + np.roll(ring, -2, 1)) / 5
    rim = np.clip(ring - soft, 0, None)
    return dent + rim * depth * 1.2


def main():
    os.makedirs(OUT, exist_ok=True)
    base = np.array([0.835, 0.725, 0.540])           # the grey box's #D9C08E sand, a touch warmer and greyer
    broad = noise(4)                                   # 1.5 m: wetter / drier, more and less trodden
    mid = noise(30)                                    # 0.2 m clumps
    fine = noise(400)                                  # the grain, 1.5 cm
    speck = rng.standard_normal((N, N))                # every pixel a grain of its own (3 mm)
    speck = (speck + np.roll(speck, 1, 0) * .35 + np.roll(speck, 1, 1) * .35) / 1.5
    height = np.zeros((N, N))
    tone = np.zeros((N, N))
    pebbles(5200, 1.2, 2.6, height, tone)              # coarse grains 4 - 8 mm
    pebbles(700, 2.6, 6.0, height, tone)               # small pebbles 8 - 18 mm
    pebbles(60, 6.0, 10.0, height, tone)               # a few stones to 3 cm

    # boot prints: the blocks march along x (angle 0 or pi), the about turns leave them turned; older prints fainter
    prints = np.zeros((N, N))
    for i in range(360):
        if rng.random() < .78:
            ang = (0.0 if rng.random() < .5 else np.pi) + rng.normal(0, .12)
        else:
            ang = rng.uniform(0, 2 * np.pi)
        age = rng.uniform(.25, 1.0)
        patch = sole(rng.uniform(.27, .31), rng.uniform(.10, .12), ang, age)
        stamp(prints, rng.uniform(0, N), rng.uniform(0, N), patch, 'add')
    prints = np.clip(prints, -1.2, .6)

    light = 1 + 0.06 * broad + 0.045 * mid + 0.05 * fine + 0.055 * speck
    rgb = base[None, None, :] * light[..., None]
    # inside a print the sand is pressed (a little darker and greyer); the rim it pushed up is loose and lighter
    press = np.clip(-prints, 0, None)
    rim = np.clip(prints, 0, None)
    rgb *= (1 - 0.045 * press)[..., None] * np.array([1.0, 0.99, 0.975])[None, None, :] ** press[..., None]
    rgb *= (1 + 0.10 * rim)[..., None]
    # the grains and pebbles: each lighter or darker, warmer or greyer
    g = height > .05
    shade = np.stack([1 + 0.20 * tone, 1 + 0.17 * tone, 1 + 0.08 * tone], -1) * (0.96 + 0.08 * height[..., None])
    rgb = np.where(g[..., None], rgb * shade, rgb)
    # a pebble's own shadow side (the light from the north-west of the picture), for the far mip levels
    shadow = np.clip(height - np.roll(np.roll(height, -2, 0), -2, 1), -1, 0)
    rgb *= (1 + 0.25 * shadow)[..., None]
    png(os.path.join(OUT, 'FDY_Z1_ParadeSand_Albedo.png'), rgb)

    h = 0.28 * mid + 0.22 * fine + 0.06 * speck + 1.4 * height + 2.2 * prints
    k = 1.6
    du = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * k
    dv = (np.roll(h, 1, 0) - np.roll(h, -1, 0)) * 0.5 * k     # row 0 is the top: v grows upward
    n = np.stack([-du, -dv, np.ones_like(h)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    png(os.path.join(OUT, 'FDY_Z1_ParadeSand_Normal.png'), n * 0.5 + 0.5)
    print('z1_parade_sand: wrote', OUT)


main()

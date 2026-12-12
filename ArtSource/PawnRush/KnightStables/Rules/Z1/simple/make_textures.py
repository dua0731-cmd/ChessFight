"""Tiling base-colour textures for the hand-built zone-1 assets (A09 crate, A11 ladder, A13 knee brace, A14 merlon).

Plain Python with Pillow (not Blender). Colours are sampled from the asset pictures in
Docs/PawnRush/ConceptArt/KnightStablesAssets/Z1_gate_stalls_loft/ and toned down a little so they sit beside the
TRELLIS models' baked colours. Each texture tiles and covers 1 m x 1 m (build_simple.py gives metre UVs).

    python make_textures.py            -> writes simple/textures/*.png  (python make_textures.py wood_in: just that one)
"""
import math
import os
import random
import sys

from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, 'textures')
N = 512

# Sampled from the pictures (10% / 50% / 90% brightness), scaled by about 0.88.
WOOD = (214, 137, 39)       # crate planks / brace / ladder, honey timber
WOOD_DARK = (170, 96, 24)
STONE = (222, 200, 182)     # merlon, cream stone
STONE_DARK = (180, 156, 138)
WOOD_IN = (128, 70, 32)     # the trough's inside boards (picture A06: dark brown)
WOOD_IN_DARK = (92, 48, 22)
IRON = (96, 86, 86)         # corner plates, straps
IRON_DARK = (60, 54, 52)


def mix(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(3))


def noise_grid(seed, cells):
    rnd = random.Random(seed)
    return [[rnd.random() for _ in range(cells)] for _ in range(cells)]


def smooth_noise(grid, u, v):
    """Tiling value noise, u and v in 0..1."""
    c = len(grid)
    x, y = u * c, v * c
    x0, y0 = int(math.floor(x)) % c, int(math.floor(y)) % c
    x1, y1 = (x0 + 1) % c, (y0 + 1) % c
    fx, fy = x - math.floor(x), y - math.floor(y)
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    a = grid[y0][x0] + (grid[y0][x1] - grid[y0][x0]) * fx
    b = grid[y1][x0] + (grid[y1][x1] - grid[y1][x0]) * fx
    return a + (b - a) * fy


def wood():
    """Grain runs along U (build_simple.py puts U along each board's long side)."""
    g1, g2 = noise_grid(1, 4), noise_grid(2, 16)
    im = Image.new('RGB', (N, N))
    px = im.load()
    for y in range(N):
        for x in range(N):
            u, v = x / N, y / N
            wob = smooth_noise(g1, u, v) * .35
            stripes = .5 + .5 * math.sin((v * 18 + wob * 6) * math.pi * 2)
            t = .25 * stripes + .25 * smooth_noise(g2, u, v)
            px[x, y] = mix(WOOD, WOOD_DARK, t)
    return im.filter(ImageFilter.GaussianBlur(1.2))


def wood_in():
    """The trough's inside: the same grain as wood(), darker."""
    g1, g2 = noise_grid(6, 4), noise_grid(7, 16)
    im = Image.new('RGB', (N, N))
    px = im.load()
    for y in range(N):
        for x in range(N):
            u, v = x / N, y / N
            wob = smooth_noise(g1, u, v) * .35
            stripes = .5 + .5 * math.sin((v * 18 + wob * 6) * math.pi * 2)
            t = .3 * stripes + .25 * smooth_noise(g2, u, v)
            px[x, y] = mix(WOOD_IN, WOOD_IN_DARK, t)
    return im.filter(ImageFilter.GaussianBlur(1.2))


def stone():
    g1, g2 = noise_grid(3, 5), noise_grid(4, 24)
    im = Image.new('RGB', (N, N))
    px = im.load()
    for y in range(N):
        for x in range(N):
            u, v = x / N, y / N
            t = .55 * smooth_noise(g1, u, v) + .45 * smooth_noise(g2, u, v)
            px[x, y] = mix(STONE, STONE_DARK, max(0.0, t - .35) * .9)
    return im.filter(ImageFilter.GaussianBlur(1.5))


def iron():
    g = noise_grid(5, 20)
    im = Image.new('RGB', (N, N))
    px = im.load()
    for y in range(N):
        for x in range(N):
            px[x, y] = mix(IRON, IRON_DARK, .5 * smooth_noise(g, x / N, y / N))
    return im.filter(ImageFilter.GaussianBlur(1.0))


A01_BASE = os.path.normpath(os.path.join(HERE, '..', '..', '..', 'Models', 'Z1', 'Z1_A01_hay_bale', 'textures',
                                         'Z1_A01_hay_bale_trellis_BaseColor.png'))
HAY_CROP = (461, 427, 887, 819)   # a clean straw patch of the A01 hay bale's TRELLIS atlas (2048 px)


def hay():
    """Borrowed from the A01 hay bale so the A02 rack's hay matches it: one straw patch, mirror-tiled 2 x 2."""
    patch = Image.open(A01_BASE).convert('RGB').crop(HAY_CROP).resize((N // 2, N // 2), Image.LANCZOS)
    im = Image.new('RGB', (N, N))
    im.paste(patch, (0, 0))
    im.paste(patch.transpose(Image.FLIP_LEFT_RIGHT), (N // 2, 0))
    im.paste(patch.transpose(Image.FLIP_TOP_BOTTOM), (0, N // 2))
    im.paste(patch.transpose(Image.ROTATE_180), (N // 2, N // 2))
    return im


def main():
    os.makedirs(OUT, exist_ok=True)
    only = sys.argv[1].split(',') if len(sys.argv) > 1 else None      # e.g. python make_textures.py wood_in
    for name, fn in (('wood', wood), ('wood_in', wood_in), ('stone', stone), ('iron', iron), ('hay', hay)):
        if only and name not in only:
            continue
        p = os.path.join(OUT, 'z1_simple_%s.png' % name)
        fn().save(p)
        print('wrote', p)


if __name__ == '__main__':
    main()

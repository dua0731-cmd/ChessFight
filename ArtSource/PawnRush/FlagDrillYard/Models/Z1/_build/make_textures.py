"""Tiling base-colour textures for the Blender-built zone-1 assets of the flag drill yard (build_z1.py).

Plain Python with Pillow (not Blender); the local 3D kit's python has it:
    C:\\local3d\\ComfyUI_windows_portable\\python_embeded\\python.exe make_textures.py   -> _build/textures/*.png

Colours are sampled from the asset pictures (Docs/PawnRush/ConceptArt/FlagDrillYardAssets/Z1_parade_forest/Z1_A*.png)
and toned down a little, like the knight stables' make_textures.py. Each texture tiles; build_z1.py's UVs are in metres
divided by the tile size (stone blocks 2 m, the rest 1 m; the target face is one 0..1 square).
"""
import math
import os
import random
import sys

from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, 'textures')
N = 512

STONE = (226, 204, 178)       # cream blocks (A01, A02, A03, A04, A08 plinth, A12 post)
STONE_DARK = (196, 172, 146)
MORTAR = (176, 154, 132)
WOOD = (204, 128, 52)         # honey timber (A05 easel, A06 rack, A12 rails)
WOOD_DARK = (160, 92, 34)
MAST = (122, 68, 40)          # the masts' copper-brown (A08, A09; the rules' mast pole uses MAST too)
MAST_DARK = (92, 50, 30)
GOLD = (222, 172, 56)
GOLD_DARK = (176, 128, 36)
IRON = (92, 86, 88)
IRON_DARK = (58, 54, 56)
CREAM = (236, 222, 190)       # the target's face
RED = (214, 64, 52)


def mix(a, b, t):
    t = max(0.0, min(1.0, t))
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


STONE_TONES = [(234, 190, 140), (226, 178, 128), (238, 200, 154), (228, 180, 146), (232, 188, 150), (220, 170, 122),
               (236, 196, 160), (230, 184, 136)]     # the pictures' warm peach sandstone, some pinker, some paler


def stone():
    """2 m tile of soft tone patches (each stone samples one patch through its own random UV offset, masonry.py) with a
    faint marble mottle, as the asset pictures' stones. No painted joints: the joints are real gaps between stones."""
    rnd = random.Random(11)
    cells = 6
    tone = [[STONE_TONES[rnd.randrange(len(STONE_TONES))] for _ in range(cells)] for _ in range(cells)]
    g1, g2 = noise_grid(3, 10), noise_grid(4, 40)
    im = Image.new('RGB', (N, N))
    px = im.load()
    c = N / cells
    for y in range(N):
        for x in range(N):
            base = tone[int(y // c)][int(x // c)]
            t = .55 * smooth_noise(g1, x / N, y / N) + .45 * smooth_noise(g2, x / N, y / N)
            px[x, y] = mix(base, (206, 158, 112), max(0.0, t - .45) * .7)
    return im.filter(ImageFilter.GaussianBlur(2.0))


def grain(c0, c1, seed, rings=18, strength=.3):
    """Grain along U (build_z1.py puts U along each board's long side)."""
    g1, g2 = noise_grid(seed, 4), noise_grid(seed + 1, 16)
    im = Image.new('RGB', (N, N))
    px = im.load()
    for y in range(N):
        for x in range(N):
            u, v = x / N, y / N
            wob = smooth_noise(g1, u, v) * .35
            stripes = .5 + .5 * math.sin((v * rings + wob * 6) * math.pi * 2)
            px[x, y] = mix(c0, c1, strength * stripes + .25 * smooth_noise(g2, u, v))
    return im.filter(ImageFilter.GaussianBlur(1.2))


def flat(c0, c1, seed, cells=20, k=.5):
    g = noise_grid(seed, cells)
    im = Image.new('RGB', (N, N))
    px = im.load()
    for y in range(N):
        for x in range(N):
            px[x, y] = mix(c0, c1, k * smooth_noise(g, x / N, y / N))
    return im.filter(ImageFilter.GaussianBlur(1.0))


def target():
    """The butt's face (picture A05): red bull, cream, red ring, cream to the edge; a faint straw mottle."""
    im = flat(CREAM, (214, 198, 160), 9, 30, .35)
    d = ImageDraw.Draw(im)
    c = N / 2
    for r, col in ((.62, RED), (.44, CREAM), (.24, RED)):
        d.ellipse((c - r * c, c - r * c, c + r * c, c + r * c), fill=col)
    return im.filter(ImageFilter.GaussianBlur(1.0))


TEXTURES = {
    'stone': stone,
    'mortar': lambda: flat((178, 140, 104), (156, 120, 88), 12, 16, .6),
    'wood': lambda: grain(WOOD, WOOD_DARK, 1),
    'mast': lambda: grain(MAST, MAST_DARK, 5, rings=10, strength=.25),
    'gold': lambda: flat(GOLD, GOLD_DARK, 7, 12, .45),
    'iron': lambda: flat(IRON, IRON_DARK, 8, 20, .5),
    'target': target,
    'shadow': lambda: flat((60, 52, 46), (44, 38, 34), 10, 8, .6),
}


def main():
    os.makedirs(OUT, exist_ok=True)
    only = sys.argv[1].split(',') if len(sys.argv) > 1 else None
    for name, fn in TEXTURES.items():
        if only and name not in only:
            continue
        p = os.path.join(OUT, 'fdy_z1_%s.png' % name)
        fn().save(p)
        print('wrote', p)


if __name__ == '__main__':
    main()

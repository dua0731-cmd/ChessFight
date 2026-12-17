"""Zone 2's wall skins cut from its own concept (peer request 12-12: the walls in the sheet's mood, CPU only, as zone 1).

The stone walls (R01: the gallery, the colour store's foot, the yard's west wall) use zone 1's tiles - the same stone in
every zone (R01) - from Models/Z1/_build/textures (fdy_z1_wall / _wallbase, wall_tiles.json, made by wall_from_sheet.py).
This script makes the net tower's planked sides (R02): honey planks standing up, cut from the beam under the upper net in
ref2_FDX_06_net_tower.png (x 560..720, y 472..500, square-on), turned upright, four planks a tile, with R02's dark iron
band (its colour from the beam's iron plates) at the tile's foot - one band every 1.4 m.

Run with any python that has Pillow + numpy:  python z2_textures.py
Writes Rules/Z2/textures/fdy_z2_plank.png, fdy_z2_plank_n.png and plank_tile.json {"plank": [w_m, h_m], "source": str}.
"""
import json
import os

import numpy as np
from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', '..'))
SRC = os.path.join(REPO, 'Docs', 'PawnRush', 'ConceptArt', 'FlagDrillYardAssets', 'Z2_tower_gallery_bridge', 'ref2_FDX_06_net_tower.png')
OUT = os.path.join(HERE, 'textures')

WOOD = (560, 720, 472, 500)     # x0, x1, y0, y1: the beam's two planks between its iron plates
IRON = (733, 748, 478, 496)     # a plate on the beam, for the band's colour
PLANK_M, PLANKS, TILE_H_M = 0.3, 4, 1.4
PX_M = 400                      # texture pixels a metre


def normal_map(rgb, strength=3.0):
    lum = rgb.mean(2)
    big = np.asarray(Image.fromarray(lum.clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(40)), dtype=np.float32)
    h = np.asarray(Image.fromarray((lum - big + 128).clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.5)),
                   dtype=np.float32) / 255.0
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * strength
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * strength
    n = np.dstack([-dx, dy, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return Image.fromarray(((n * .5 + .5) * 255).astype(np.uint8))


def main():
    src = Image.open(SRC).convert('RGB')
    x0, x1, y0, y1 = WOOD
    strip = src.crop((x0, y0, x1, y0 + (y1 - y0) // 2))           # one plank of the beam, grain along x
    pw, ph = int(PLANK_M * PX_M), int(TILE_H_M * PX_M)
    plank = strip.rotate(90, expand=True).resize((pw, ph), Image.LANCZOS)   # stood up: grain along the height
    iron = np.asarray(src.crop((IRON[0], IRON[2], IRON[1], IRON[3])), dtype=np.float32).reshape(-1, 3).mean(0)
    tile = np.zeros((ph, pw * PLANKS, 3), dtype=np.float32)
    rnd = np.random.default_rng(12)
    for i in range(PLANKS):
        p = np.asarray(plank.transpose(Image.FLIP_TOP_BOTTOM) if i % 2 else plank, dtype=np.float32)
        p = np.roll(p, int(rnd.integers(0, ph)), axis=0) * rnd.uniform(0.92, 1.06)   # each plank its own length and shade
        p[:, :4] *= 0.55                                                                # the dark joint between planks
        p[:, -3:] *= 0.7
        tile[:, i * pw:(i + 1) * pw] = p
    band = int(0.12 * PX_M)                                    # R02's iron band, 0.12 high, at the tile's foot
    tile[ph - band:, :] = iron
    tile[ph - band:ph - band + 4, :] *= 0.6
    tile[ph - 4:, :] *= 0.6
    yy, xx = np.ogrid[:ph, :tile.shape[1]]
    for i in range(PLANKS):                                    # a rivet on the band over each plank
        cx, cy = i * pw + pw // 2, ph - band // 2
        d = (xx - cx) ** 2 + (yy - cy) ** 2
        tile[d < 81] = iron * 1.45
        tile[(d < 81) & (yy > cy + 3)] = iron * 0.8
    im = Image.fromarray(tile.clip(0, 255).astype(np.uint8)).filter(ImageFilter.UnsharpMask(2, 50, 2))
    os.makedirs(OUT, exist_ok=True)
    im.save(os.path.join(OUT, 'fdy_z2_plank.png'))
    normal_map(np.asarray(im, dtype=np.float32)).save(os.path.join(OUT, 'fdy_z2_plank_n.png'))
    info = {'plank': [PLANK_M * PLANKS, TILE_H_M], 'source': os.path.relpath(SRC, REPO).replace('\\', '/')}
    with open(os.path.join(OUT, 'plank_tile.json'), 'w', encoding='utf-8') as f:
        json.dump(info, f, indent=1)
    print('wrote fdy_z2_plank (+_n) %dx%d px, one tile = %.2f x %.2f m' % (im.width, im.height, *info['plank']))


if __name__ == '__main__':
    main()

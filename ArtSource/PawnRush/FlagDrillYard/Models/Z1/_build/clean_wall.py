"""The walls' texture in the asset pictures' look (user 12-12, showing Z1_A01 / A02 / A03: "지금 벽은 좀 거친 느낌
전체적인 벽을 이런 분위기로 해줘"): clean smooth peach blocks with soft rounded edges, a light joint, each block a little
different in tone. Replaces the sheet cut-out of wall_from_sheet.py (too rough) under the same names, so the rules
(z1_rules.py) and the stone assets (build_z1.py) take it as they are.

Run with the kit's python (Pillow + numpy): python clean_wall.py
Writes textures/fdy_z1_wall.png (+_n), fdy_z1_wallbase.png (+_n) and wall_tiles.json
{"wall": [w_m, h_m], "wallbase": [w_m, h_m], "source": str}.
"""
import json
import os
import random

import numpy as np
from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, 'textures')
PX = 256                       # pixels a metre
JOINT = .025                   # m, the light joint
BEVEL = .06                    # m, the rounded edge
TONES = [(242, 198, 150), (238, 192, 144), (245, 206, 162), (234, 188, 142), (240, 202, 158), (236, 196, 152),
         (243, 201, 154)]      # the pictures' peach, some paler, some warmer
JOINT_RGB = (214, 168, 122)


def smooth(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def make(name, w_m, h_m, course, lo, hi, seed):
    rnd = random.Random(seed)
    W, H = int(w_m * PX), int(h_m * PX)
    rgb = np.zeros((H, W, 3), np.float32)
    rgb[:] = JOINT_RGB
    height = np.zeros((H, W), np.float32)
    xs = np.arange(W, dtype=np.float32)
    rows = round(h_m / course)
    ch = H / rows
    j, bv = JOINT * PX / 2, BEVEL * PX
    for r in range(rows):
        y0, y1 = int(r * ch), int((r + 1) * ch)
        # block lengths around the tile, then a random start: the row wraps sideways without a seam
        cuts, x = [], 0.0
        while x < w_m - lo * .5:
            cuts.append(x)
            x += rnd.uniform(lo, hi)
        shift = rnd.uniform(0, w_m)
        cuts = sorted((c + shift) % w_m for c in cuts)
        ys = np.arange(y0, y1, dtype=np.float32)
        dt, db = (ys - y0)[:, None], (y1 - ys)[:, None]
        for i, c0 in enumerate(cuts):
            c1 = cuts[i + 1] if i + 1 < len(cuts) else cuts[0] + w_m
            a, b = c0 * PX, c1 * PX
            u = (xs - a) % W                       # pixels from the block's left edge, wrapping
            inside = (u < (b - a))[None, :]
            dl, dr = u[None, :], ((b - a) - u)[None, :]
            d = np.minimum(np.minimum(dl, dr), np.minimum(dt, db))
            hgt = smooth((d - j) / bv)            # 0 at the joint, 1 on the face
            mask = inside & (d > j)
            tone = np.array(TONES[rnd.randrange(len(TONES))], np.float32) * rnd.uniform(.97, 1.03)
            grad = 1.02 - .05 * (dt / max(1.0, y1 - y0))       # a soft light from above on each face
            # the rounded edge lit from the top left: the top / left edge brighter, the bottom / right darker
            near_lit = np.minimum(dt, dl) <= np.minimum(db, dr)
            shade = np.where(near_lit, .7, -1.0) * (1 - hgt)
            col = tone[None, None, :] * (grad * (1 + .10 * shade))[..., None]
            rgb[y0:y1] = np.where(mask[..., None], col, rgb[y0:y1])
            height[y0:y1] = np.where(mask, hgt, height[y0:y1])
    # a faint large-scale mottle, the pictures' soft surface
    noise = np.random.default_rng(seed).normal(0, 1, (H // 32 + 2, W // 32 + 2)).astype(np.float32)
    nimg = Image.fromarray(((noise * 20) + 128).clip(0, 255).astype(np.uint8), 'L').resize((W, H), Image.BICUBIC)
    rgb *= (1 + (np.asarray(nimg, np.float32) - 128) / 128 * .025)[..., None]
    Image.fromarray(rgb.clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(.8)).save(
        os.path.join(OUT, 'fdy_z1_%s.png' % name))
    # normal map from the rounded edges (wraps both ways)
    s = 2.0
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * s
    dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * s
    n = np.dstack([-dx, dy, np.ones_like(height)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    Image.fromarray(((n * .5 + .5) * 255).astype(np.uint8)).save(os.path.join(OUT, 'fdy_z1_%s_n.png' % name))
    print('wrote fdy_z1_%s (+_n) %dx%d px, one tile = %.2f x %.2f m' % (name, W, H, w_m, h_m))
    return [w_m, h_m]


def main():
    os.makedirs(OUT, exist_ok=True)
    tiles = {'wall': make('wall', 6.0, 2.0, .5, .6, 1.25, 7),
             'wallbase': make('wallbase', 6.0, .6, .6, .9, 1.4, 8),
             'source': 'Models/Z1/_build/clean_wall.py (drawn to the Z1_A01/A02/A03 pictures)'}
    with open(os.path.join(HERE, 'wall_tiles.json'), 'w', encoding='utf-8') as f:
        json.dump(tiles, f, indent=1)


if __name__ == '__main__':
    main()

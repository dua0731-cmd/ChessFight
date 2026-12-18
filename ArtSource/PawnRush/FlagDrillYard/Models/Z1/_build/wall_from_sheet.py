"""SUPERSEDED 12-17 by Rules/wall_from_swatch.py (it writes the Unity wall pictures; this one only its own textures/).

Wall textures cut from the concept itself (user 12-12: "벽은 시트처럼 할 수 있는 분위기로"): the parade picture
ref2_FDX_Z1_3_parade_from_above.png shows the yard's front wall almost square-on: small marbled ashlar courses over a
plinth of taller blocks. This script cuts both out, makes them tile and writes an albedo and a normal map for each, so
the walls can stay flat boxes (cheap in the game) and still read as the sheet.

Run with the kit's python (Pillow + numpy): python wall_from_sheet.py
Writes textures/fdy_z1_wall.png, fdy_z1_wall_n.png, fdy_z1_wallbase.png, fdy_z1_wallbase_n.png and wall_tiles.json
{"wall": [w_m, h_m], "wallbase": [w_m, h_m], "source": str} (the metres one tile covers, read by Rules/Z1/z1_rules.py).

Crop rows come from the picture's mortar-joint profile (row means over x 1010..1520): joints at y 815, 842.5, 871,
899.5, 928.5, 957 (28.4 px a course); the plinth runs y 958..1010 under the last joint.
"""
import json
import os

import numpy as np
from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', '..', '..'))
SRC = os.path.join(REPO, 'Docs', 'PawnRush', 'ConceptArt', 'FlagDrillYardAssets', 'Z1_parade_forest',
                   'ref2_FDX_Z1_3_parade_from_above.png')
OUT = os.path.join(HERE, 'textures')

X0, X1 = 1000, 1532          # the wall right of the gate's lantern, square-on
BODY = (814, 928)            # four courses, a joint at the top: repeats down without a seam
BASE = (958, 998)            # the plinth course (above the grass tufts, which start at y 999)
SEAM = 56                    # px cross-faded to make the strip repeat sideways
COURSE_M = .5                # one course is half a metre in the game (the sheet's merlon = 1 m gives ~0.38 m; scaled up)
UP = 4                       # upscale
SOFTEN, SOFTEN_PX = .3, 3     # how much of a blurred copy is mixed in (a slight softening), and its blur in px


def tile_x(a):
    """Cross-fade the strip's last SEAM columns into its first so it repeats sideways."""
    w = a.shape[1] - SEAM
    out = a[:, :w].copy()
    t = np.linspace(0, 1, SEAM)[None, :, None]
    out[:, :SEAM] = a[:, w:] * (1 - t) + a[:, :SEAM] * t
    return out


def blur(a, r, off=0.0):
    """Gaussian blur of a 0..255 array (through an 8-bit image: Pillow does not blur float images)."""
    im = Image.fromarray((a + off).clip(0, 255).astype(np.uint8), mode='L').filter(ImageFilter.GaussianBlur(r))
    return np.asarray(im, dtype=np.float32) - off


def normal_map(rgb, strength=2.4):
    """Height from the picture's light (dark joints = grooves, the marbling a little), then its slopes."""
    lum = rgb.mean(2)
    h = blur(lum - blur(lum, 40), 1.5, off=128.0) / 255.0
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * strength
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * strength
    n = np.dstack([-dx, dy, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return Image.fromarray(((n * .5 + .5) * 255).astype(np.uint8))


def make(name, rows, courses):
    src = np.asarray(Image.open(SRC).convert('RGB'), dtype=np.float32)
    a = tile_x(src[rows[0]:rows[1], X0:X1])
    im = Image.fromarray(a.clip(0, 255).astype(np.uint8))
    im = im.resize((im.width * UP, im.height * UP), Image.LANCZOS).filter(ImageFilter.UnsharpMask(3, 35, 2))
    # user 12-12 "살짝만 거친 부분 아주 약간만 부드럽게": a light smoothing of the marbling (the joints stay)
    im = Image.blend(im, im.filter(ImageFilter.GaussianBlur(SOFTEN_PX)), SOFTEN)
    im.save(os.path.join(OUT, 'fdy_z1_%s.png' % name))
    normal_map(np.asarray(im, dtype=np.float32)).save(os.path.join(OUT, 'fdy_z1_%s_n.png' % name))
    px_per_m = (rows[1] - rows[0]) / (courses * COURSE_M)
    size = [round(a.shape[1] / px_per_m, 3), round(a.shape[0] / px_per_m, 3)]
    print('wrote fdy_z1_%s (+_n) %dx%d px, one tile = %.2f x %.2f m' % (name, im.width, im.height, *size))
    return size


def main():
    os.makedirs(OUT, exist_ok=True)
    tiles = {'wall': make('wall', BODY, 4), 'wallbase': make('wallbase', BASE, 1.55)}
    tiles['source'] = os.path.relpath(SRC, REPO).replace('\\', '/')
    with open(os.path.join(HERE, 'wall_tiles.json'), 'w', encoding='utf-8') as f:
        json.dump(tiles, f, indent=1)


if __name__ == '__main__':
    main()

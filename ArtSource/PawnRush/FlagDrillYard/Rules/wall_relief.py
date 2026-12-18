"""SUPERSEDED 12-17 by wall_from_swatch.py (the walls now wear Codex's sheet-stone swatch, its relief built from where the
blocks were laid). Running this rebuilds the OLD relief from the new picture's painted light - do not run it.

R1080: the flag drill yard's grey-box stone walls (FDY_Wall, ChessFight/WorldTiled) given real relief.

User 12-15, seeing the walls in Unity: "깃발 연무들 벽 재질이 그냥 뭔가 텍스쳐를 붙여 놓은 느낌이야". The wall picture
(Models/Z1/_build/wall_from_sheet.py) is a strip of the concept sheet blown up four times, and its normal map was worked
out AFTER the blow-up from the picture's light, so every slope came out a quarter as steep: the blocks read flat, the
joints as drawn lines, and nothing but the painted light shapes the stone.

This script keeps the picture (the walls still match the Z1 models that wear the same stone) and rebuilds only the
relief from the picture's own block layout:
  1. joints = the thin dark lines that run straight (a line filter along x and along y keeps the long, straight joints
     and drops the marbling's short curly strokes);
  2. height = joint grooves DEPTH deep, arrises eased over about BEVEL, each block a little domed, a trace of the faces'
     marbling;
  3. normal = the height's true slopes at the tile's true size (one tile = TILE_W x TILE_H metres).
Writes Assets/Art/PawnRushMap/Textures/FDY_Wall_Normal.png as RGBA: RGB = normal * .5 + .5 (plain, the shader decodes
it), A = height (0 = joint bottom, 1 = block face) for the shader's joint shade and parallax (_HeightAO, _Parallax).
The stone models that carry their own copy of the picture (every fdy_z1_wall.png under Assets/Resources/FlagDrillYard/
Models: Z1 A01 A02 A03 A12, Z2 A05 A06 A16) get the same relief in their fdy_z1_wall_n.png, RGB only (alpha 1: their
imported URP Lit materials read the picture as it is). The plinth picture (fdy_z1_wallbase) is left as it was.
Running wall_from_sheet.py again only rewrites its own textures/ folder; run this one after it.

Run (numpy is all it needs; Blender reads and writes the PNGs):
  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python wall_relief.py
"""
import os

import numpy as np

try:
    import bpy
except ImportError:          # run inside Blender: it reads and writes the PNGs
    bpy = None

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))
TEX = os.path.join(REPO, 'Assets', 'Art', 'PawnRushMap', 'Textures')
ALBEDO = os.path.join(TEX, 'FDY_Wall_Albedo.png')
NORMAL = os.path.join(TEX, 'FDY_Wall_Normal.png')

TILE_W, TILE_H = 8.351, 2.0   # metres one tile covers (FDY_Wall.mat _TileSize, wall_tiles.json)
DEPTH = 0.028                 # joint groove below the block faces, metres (12-15: 0.018 -> 0.028, "좀 더 입체감")
BEVEL = 0.05                  # the arris eased over about this much, metres
DOME = 0.35                   # how much of the height is each block's bulge (12-15: 0.25 -> 0.35)
GRAIN = 0.06                  # how much of the height is the marbling (a trace: polished stone is nearly flat)
BED_REACH = 14                # px: a bed joint is the darkest line along x within this reach (a course is ~114 px)


def gblur(a, s):
    """Gaussian blur with wrap-around edges (the tile repeats both ways), done in Fourier space."""
    if s <= 0:
        return a.copy()
    h, w = a.shape
    fy = np.fft.fftfreq(h)[:, None]
    fx = np.fft.fftfreq(w)[None, :]
    return np.real(np.fft.ifft2(np.fft.fft2(a) * np.exp(-2 * (np.pi * s) ** 2 * (fx ** 2 + fy ** 2))))


def line_avg(m, axis, n):
    """Mean over n pixels along one axis (wrapping): long straight lines keep their strength, short strokes fade."""
    acc = np.zeros_like(m)
    for k in range(-(n // 2), n // 2 + 1):
        acc += np.roll(m, k, axis)
    return acc / n


def joints(lum):
    """0..1: where the joints run. A joint is a thin dark line that runs straight: a head joint (along y) for most of
    a course, a bed joint (along x) for several blocks. The painted shadow a little under a block's top arris is a
    fainter dark line beside a bed joint, so of the lines running along x only the darkest within a course's reach
    (BED_REACH px up and down) counts."""
    dark = np.clip((gblur(lum, 5) - lum) * 10, 0, 1)
    head = np.clip((line_avg(dark, 0, 41) - .22) / .12, 0, 1)
    run = line_avg(dark, 1, 121)
    top = np.max([np.roll(run, k, 0) for k in range(-BED_REACH, BED_REACH + 1)], axis=0)
    bed = (run >= top - .02) & (run > .22)
    bed = np.clip(gblur(bed.astype(np.float64), 2.5) * 4, 0, 1)
    gate = np.clip(gblur(np.maximum(bed, head), 1.5) * 1.3, 0, 1)
    # Where the painting fades a head joint for a few pixels, the line's mean along the course fills it back in.
    fill = np.clip((line_avg(dark, 0, 41) - .3) / .15, 0, 1) * .8
    return np.clip(np.maximum(dark * gate * 1.8, fill), 0, 1)


def height(lum, px_per_m):
    j = np.clip(gblur(joints(lum), 1.0) * 1.6, 0, 1)
    near = np.clip(gblur(j, BEVEL * px_per_m * .5) * 3.5, 0, 1)        # 1 at the joint, 0 inside the block
    face = 1 - near * near * (3 - 2 * near)                               # 0 in the joint, eased up to 1 on the face
    dome = gblur(face, .1 * px_per_m)                                     # higher in a block's middle
    dome = (dome - dome.min()) / (np.ptp(dome) + 1e-9)
    grain = gblur(lum, 1.5) - gblur(lum, 8)
    grain = grain / (np.abs(grain).max() + 1e-9) * .5 + .5
    h = face * ((1 - DOME - GRAIN) + dome * DOME + grain * GRAIN) - .15 * j
    return (h - h.min()) / (np.ptp(h) + 1e-9)


def normal_of(h, px_per_m):
    """Plain tangent normal of a height field (0..1 = DEPTH metres); rows run down, so +v (up) is -row."""
    slope = DEPTH * px_per_m * .5                                         # central difference over two pixels
    du = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * slope
    dv = -(np.roll(h, -1, 0) - np.roll(h, 1, 0)) * slope
    n = np.dstack([-du, -dv, np.ones_like(h)])
    return n / np.linalg.norm(n, axis=2, keepdims=True)


def read(path):
    im = bpy.data.images.load(path)
    im.colorspace_settings.name = 'Non-Color'
    w, h = im.size
    a = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(a)
    bpy.data.images.remove(im)
    return a.reshape(h, w, 4)[::-1]                                       # top row first


def write(path, rgba):
    h, w = rgba.shape[:2]
    im = bpy.data.images.new('fdy_wall_relief', w, h, alpha=True)
    im.colorspace_settings.name = 'Non-Color'
    im.alpha_mode = 'STRAIGHT'
    im.pixels.foreach_set(np.ascontiguousarray(rgba[::-1], dtype=np.float32).ravel())
    im.filepath_raw = path
    im.file_format = 'PNG'
    im.save()
    bpy.data.images.remove(im)


def main():
    rgb = read(ALBEDO)[..., :3]
    lum = rgb.mean(2)
    px_per_m = lum.shape[1] / TILE_W
    print('[wall_relief] %d x %d px, %.1f px a metre (%.1f up)' % (lum.shape[1], lum.shape[0], px_per_m,
                                                                      lum.shape[0] / TILE_H))
    h = height(lum, px_per_m)
    n = normal_of(h, px_per_m)
    write(NORMAL, np.dstack([n * .5 + .5, h]))
    print('[wall_relief] wrote', NORMAL, '- joints %.1f%% of the wall, mean height %.2f' % ((h < .3).mean() * 100, h.mean()))
    models = os.path.join(REPO, 'Assets', 'Resources', 'FlagDrillYard', 'Models')
    rgb1 = np.dstack([n * .5 + .5, np.ones_like(h)])
    for folder, _, files in os.walk(models):
        if 'fdy_z1_wall.png' in files and 'fdy_z1_wall_n.png' in files:
            write(os.path.join(folder, 'fdy_z1_wall_n.png'), rgb1)
            print('[wall_relief] wrote', os.path.relpath(os.path.join(folder, 'fdy_z1_wall_n.png'), REPO))


if __name__ == '__main__':
    main()

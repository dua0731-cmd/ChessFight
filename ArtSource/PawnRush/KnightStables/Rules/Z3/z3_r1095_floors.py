"""Knight stables zone 3, R1095 (12-13): the Codex floor pictures (Docs/.../KnightStablesAssets/Floors/Z3) made into game
textures. The user: "네 장 다 입혀".

  F1 tower walk     -> Assets/Art/PawnRushMap/Textures/PR_KS_Floor_Z3TowerWalk_{Albedo,Normal}.png  (3 m a tile)
  F2 gatehouse flags-> .../PR_KS_Floor_Z3GateFlags_{Albedo,Normal}.png                             (3 m)
  F4 step slab      -> .../PR_KS_Floor_Z3StepSlab_{Albedo,Normal}.png                              (2 m)
  F3 stall straw    -> straw_bed(), read by z3_r1072_straw.py (12-13 user fixes: darker, under loose strands); until
                       then it was Z3_A19_stall_straw_BaseColor.png

Each picture is scaled to 1024 x 1024; the normal picture (plain RGB, normal * .5 + .5, as ChessFight/WorldTiled reads
it) comes from the albedo's brightness: the joints, darker, sink. The straw's first (Blender-drawn) texture is kept as
Rules/Z3/preview/Z3_A19_stall_straw_BaseColor_blender.png (KEEP) the first time. The straw has no joints to hide a seam
in, so its edges are healed (heal).

  blender -b --factory-startup --python z3_r1095_floors.py
"""
import os

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', '..'))
SRC = os.path.join(REPO, 'Docs', 'PawnRush', 'ConceptArt', 'KnightStablesAssets', 'Floors', 'Z3')
TEX = os.path.join(REPO, 'Assets', 'Art', 'PawnRushMap', 'Textures')
STRAW = os.path.join(REPO, 'Assets', 'Resources', 'KnightStables', 'Models', 'Z3', 'Z3_A19_stall_straw')
KEEP = os.path.join(HERE, 'preview', 'Z3_A19_stall_straw_BaseColor_blender.png')
SIZE = 1024
STONES = (('Z3_F1_tower_walk.png', 'PR_KS_Floor_Z3TowerWalk', 2.0),
          ('Z3_F2_gatehouse_flags.png', 'PR_KS_Floor_Z3GateFlags', 1.5),
          ('Z3_F4_step_slab.png', 'PR_KS_Floor_Z3StepSlab', 2.0))


def read(path):
    img = bpy.data.images.load(path)
    w, h = img.size
    px = np.array(img.pixels[:], np.float32).reshape(h, w, 4)[..., :3]
    bpy.data.images.remove(img)
    return px


def save(rgb, path):
    h, w = rgb.shape[:2]
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=False)
    img.pixels[:] = np.concatenate([np.clip(rgb, 0, 1), np.ones((h, w, 1), np.float32)], axis=2).reshape(-1)
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)


def resize(px, n=SIZE):
    """Bilinear, wrapping (the picture tiles)."""
    h, w = px.shape[:2]
    y = (np.arange(n) + 0.5) * h / n - 0.5
    x = (np.arange(n) + 0.5) * w / n - 0.5
    y0, x0 = np.floor(y).astype(int), np.floor(x).astype(int)
    fy, fx = (y - y0)[:, None, None], (x - x0)[None, :, None]
    y0, x0, y1, x1 = y0 % h, x0 % w, (y0 + 1) % h, (x0 + 1) % w
    a, b = px[y0][:, x0], px[y0][:, x1]
    c, d = px[y1][:, x0], px[y1][:, x1]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def seam(px):
    """How far the picture's opposite edges are from each other, against neighbouring rows (1 = as any two rows)."""
    lr = np.abs(px[:, 0] - px[:, -1]).mean() / max(np.abs(px[:, 0] - px[:, 1]).mean(), 1e-6)
    tb = np.abs(px[0] - px[-1]).mean() / max(np.abs(px[0] - px[1]).mean(), 1e-6)
    return round(float(lr), 2), round(float(tb), 2)


def heal(px, band=0.18):
    """Seamless for a picture without joints (the straw): near its edges it gives way to itself shifted by half, whose
    edges are the picture's middle (continuous across the wrap); the shifted copy's own seam stays under the middle."""
    n = px.shape[0]
    t = (np.arange(n) + 0.5) / n
    edge = np.clip(np.minimum(t, 1 - t) / band, 0, 1)
    edge = edge * edge * (3 - 2 * edge)
    m = np.minimum(edge[:, None], edge[None, :])[..., None]
    shifted = np.roll(np.roll(px, n // 2, 0), n // 2, 1)
    return px * m + shifted * (1 - m)


def blur(a, r):
    for ax in (0, 1):
        a = sum(np.roll(a, k, axis=ax) for k in range(-r, r + 1)) / (2 * r + 1)
    return a


def normal(albedo, strength):
    lum = albedo @ np.array([0.2126, 0.7152, 0.0722], np.float32)
    hgt = blur(lum, 2)
    dx = (np.roll(hgt, -1, 1) - np.roll(hgt, 1, 1)) * 0.5 * strength * SIZE / 64.0
    dy = (np.roll(hgt, -1, 0) - np.roll(hgt, 1, 0)) * 0.5 * strength * SIZE / 64.0
    n = np.stack([-dx, -dy, np.ones_like(dx)], axis=2)
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return n * 0.5 + 0.5


def main():
    for src, name, strength in STONES:
        px = read(os.path.join(SRC, src))
        print('z3_r1095_floors: %s %s, seams (left-right, top-bottom) %s' % (src, px.shape[:2], seam(px)))
        a = resize(px)
        save(a, os.path.join(TEX, name + '_Albedo.png'))
        save(normal(a, strength), os.path.join(TEX, name + '_Normal.png'))
    print('z3_r1095_floors: done')


def straw_bed():
    """F3 at 1024, its seam healed: the straw bed under z3_r1072_straw.py's strands (which darkens it)."""
    px = read(os.path.join(SRC, 'Z3_F3_stall_straw.png'))
    healed = heal(resize(px))
    print('z3_r1095_floors: straw %s, seams %s -> healed %s' % (px.shape[:2], seam(px), seam(healed)))
    return healed


if __name__ == '__main__':
    main()

"""Knight stables: the clock tower's stone picture without its little pits (R1072, 12-16 4th).

The user, 12-16: "나이트 마구간 벽이 시트랑 얼마나 비슷한지 생각 해보고 점수를 매겨서 계속 다듬어봐". The stables' walls wear
the clock tower's stone (KnightStablesDressing.Walls.cs, each stone one whole stone of CT_Stone_Albedo); its stones carry
one or two small round pits each, which repeat on every wall and read as dents from close by - the sheets' stones (KSX_1,
the clock tower's A01) have a fine even grain and no pits. This copies CT_Stone_Albedo / _Normal to the stables' own
KS_CastleStone_Albedo / _Normal (Assets/Art/PawnRushMap/Textures; material Resources/KnightStables/Materials/KS_CastleStone)
with the pits filled: inside each whole stone (ct_walls.STONE_RECTS, kept INSET px from its rim, so the chipped edges stay)
a pixel darker than its neighbourhood by more than THRESHOLD is a pit; the pits, grown by GROW px, are filled from the
pixels round them (normalized box blur). The clock tower's own files are not touched.

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python castle_stone_clean.py
"""
import os

import bpy
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', '..', '..'))
SRC = os.path.join(ROOT, 'Assets', 'Art', 'RoyalClockTower', 'Textures')
OUT = os.path.join(ROOT, 'Assets', 'Art', 'PawnRushMap', 'Textures')
THRESHOLD, GROW, INSET = .03, 3, 22
# ct_walls.STONE_RECTS (= KnightStablesDressing.Walls.cs StoneRects): x0, y0, x1, y1 from the picture's top left
RECTS = [(30, 12, 354, 248), (372, 12, 694, 248), (714, 12, 1014, 248), (166, 268, 506, 504), (524, 268, 832, 504),
         (26, 524, 354, 760), (370, 524, 686, 760), (704, 524, 1016, 760), (156, 778, 476, 1014), (494, 778, 826, 1014)]


def load(name):
    im = bpy.data.images.load(os.path.join(SRC, name))
    w, h = im.size
    return im, np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1].copy()


def box(x, r):
    """Mean over a (2r+1) square, edges clamped."""
    pad = ((r + 1, r), (r + 1, r)) + ((0, 0),) * (x.ndim - 2)
    c = np.cumsum(np.cumsum(np.pad(x, pad, mode='edge'), 0), 1)
    k = 2 * r + 1
    return (c[k:, k:] - c[:-k, k:] - c[k:, :-k] + c[:-k, :-k]) / (k * k)


def fill(img, hole, r=6, rounds=4):
    """The hole's pixels from the mean of the pixels round them that are not hole (grown inwards over a few rounds)."""
    out, known = img.copy(), (~hole).astype(np.float32)
    for _ in range(rounds):
        num, den = box(out * known[..., None], r), box(known, r)[..., None]
        out = np.where(known[..., None] > 0, out, num / np.maximum(den, 1e-6))
        known = np.maximum(known, (den[..., 0] > .2).astype(np.float32))
    return out


def save(src_im, px, name):
    h, w = px.shape[:2]
    im = bpy.data.images.new(name, w, h, alpha=True)
    im.colorspace_settings.name = src_im.colorspace_settings.name
    im.pixels[:] = px[::-1].ravel()
    im.filepath_raw = os.path.join(OUT, name + '.png')
    im.file_format = 'PNG'
    im.save()


alb_im, alb = load('CT_Stone_Albedo.png')
nrm_im, nrm = load('CT_Stone_Normal.png')
h, w = alb.shape[:2]
L = alb[..., :3] @ np.array([.3, .59, .11], np.float32)
inner = np.zeros((h, w), bool)
for x0, y0, x1, y1 in RECTS:
    inner[y0 + INSET:y1 - INSET, x0 + INSET:x1 - INSET] = True
pits = ((box(box(L, 6), 6) - L) > THRESHOLD) & inner
pits = box(pits.astype(np.float32), GROW) > 0
print('pits: %d px (%.2f %% of the stones)' % (pits.sum(), 100. * pits.sum() / inner.sum()))
save(alb_im, fill(alb, pits), 'KS_CastleStone_Albedo')
n = fill(nrm, pits)
v = n[..., :3] * 2 - 1
v /= np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-6)
n[..., :3] = v * .5 + .5
save(nrm_im, n, 'KS_CastleStone_Normal')
print('written', OUT)

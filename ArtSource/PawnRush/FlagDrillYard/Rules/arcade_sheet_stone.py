"""R1080: zone 2's arcade (Z2_A19_arcade_bay, Z2_A20_arcade_pier, Z2_A21_gallery_north_end) in the walls' stone.

User 12-15, looking down the gallery with the yard's sheet walls beyond: "여기 구간도 똑같이 재질 맞춰줘". The arcade's
blocks are modelled stones (Models/Z2/z2_stone.py) in five cream sandstone shades of their own, so beside the sheet
walls (FDY_Wall, the concept's peach marbled ashlar) they read as another stone. This keeps every modelled block and
joint and only repaints them with the walls' stone:
  - the wall picture with its joints filled in (where wall_relief.py's height says joint, the stone around flows in),
  - its marbling as detail (the picture over its own blurred self), five block colours picked from the picture's
    blocks (k-means over block middles), each stone texture = one colour x a different 2 m square of the marbling,
  - the mortar = the picture's joint colour with the same marbling, a little.
Each texture covers 2 x 2 m (the kit's box UVs: uv_scale 0.5), 512 px. Writes <model>_stone0..4.png and <model>_mortar.png
in the three models' folders under Assets/Resources/FlagDrillYard/Models/Z2 (Unity's imported FBX materials show them as
they are). Running z2_stone.py / the models' make scripts again puts the cream sandstone back: run this after them.

Needs FDY_Wall_Normal.png with its height in the alpha (wall_from_swatch.py since 12-17; wall_relief.py before). Run:
  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python arcade_sheet_stone.py
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import wall_relief as W   # noqa: E402  (its gblur, read, write and paths)

MODELS = ['Z2_A19_arcade_bay', 'Z2_A20_arcade_pier', 'Z2_A21_gallery_north_end']
OUT = 512                   # px a texture
SQUARE = 2.0                # metres a texture covers
SHADES = 5
SEAM = 48                   # px cross-faded so a square repeats sideways
DETAIL = 10                 # px: the blur the faces' mottle is measured against (12-17: 25 -> 10 - the wall picture is
                            # now Codex's cushion blocks (wall_from_swatch.py), whose painted rims must stay out of it)


def fill_joints(rgb, face):
    """Joints filled from the stone around them: normalised blurs at growing sizes, the smallest that reaches wins."""
    out = rgb.copy()
    todo = face < .5
    for s in (2, 4, 8, 16):
        wsum = W.gblur(face, s)
        est = np.dstack([W.gblur(rgb[..., c] * face, s) for c in range(3)]) / np.maximum(wsum, 1e-6)[..., None]
        take = todo & (wsum > .15)
        out[take] = est[take]
        todo &= ~take
    return out


def kmeans(x, k, seed=1080, rounds=30):
    rng = np.random.default_rng(seed)
    c = x[rng.choice(len(x), k, replace=False)]
    for _ in range(rounds):
        lab = np.argmin(((x[:, None, :] - c[None]) ** 2).sum(2), 1)
        c = np.array([x[lab == i].mean(0) if (lab == i).any() else c[i] for i in range(k)])
    return c[np.argsort(c.mean(1))]


def square(img, x0, size):
    """A size x size crop starting at column x0 (wrapping), made to repeat sideways (its last SEAM columns fade into
    its first); the picture already repeats up and down every TILE_H, which is SQUARE metres."""
    h, w = img.shape[:2]
    cols = (np.arange(size + SEAM) + x0) % w
    a = img[:, cols][:size]
    out = a[:, :size].copy()
    t = np.linspace(0, 1, SEAM)[None, :, None]
    out[:, :SEAM] = a[:, size:] * (1 - t) + a[:, :SEAM] * t
    return out


def resize(img, n):
    """Bilinear resize of a repeating picture to n x n (wrapping at the edges)."""
    h, w = img.shape[:2]
    ys = (np.arange(n) + .5) * h / n - .5
    xs = (np.arange(n) + .5) * w / n - .5
    y0, x0 = np.floor(ys).astype(int), np.floor(xs).astype(int)
    fy, fx = (ys - y0)[:, None, None], (xs - x0)[None, :, None]
    y1, x1 = (y0 + 1) % h, (x0 + 1) % w
    y0, x0 = y0 % h, x0 % w
    a = img[y0][:, x0] * (1 - fx) + img[y0][:, x1] * fx
    b = img[y1][:, x0] * (1 - fx) + img[y1][:, x1] * fx
    return a * (1 - fy) + b * fy


def main():
    rgb = W.read(W.ALBEDO)[..., :3].astype(np.float64)
    hgt = W.read(W.NORMAL)[..., 3].astype(np.float64)
    if hgt.min() > .99:
        raise SystemExit('[arcade_sheet_stone] FDY_Wall_Normal.png has no height in its alpha: run wall_relief.py first')
    face = np.clip((hgt - .8) / .15, 0, 1)
    stone = fill_joints(rgb, face)
    local = np.dstack([W.gblur(stone[..., c], DETAIL) for c in range(3)])
    detail = np.clip(stone / np.maximum(local, 1e-3), .88, 1.12)
    joint = rgb[hgt < .12].mean(0)

    mids = local[hgt > .97]
    picks = mids[np.random.default_rng(7).choice(len(mids), min(4000, len(mids)), replace=False)]
    shades = kmeans(picks, SHADES)
    print('[arcade_sheet_stone] shades (sRGB 0-255):', [tuple(int(v * 255) for v in s) for s in shades],
          'mortar', tuple(int(v * 255) for v in joint))

    tex = {}
    # 12-17: the faces' mottle comes from the middles of the swatch's own blocks (wall_from_swatch.py cuts them), mirrored
    # out to a 2 m square - a crop of the laid wall would carry its cushions' painted rims across the modelled stones.
    import wall_from_swatch as S
    blocks, _ = S.cut_blocks(S.read(S.SWATCH))
    blocks = sorted(blocks, key=lambda b: -b.shape[1])
    px = blocks[0].shape[0]                         # one course = 1 m since 12-17 (S.ROW_PX over TILE_H / COURSES)
    m_per_px = S.TILE_H / S.COURSES / px
    def mottle(b):
        h, w = b.shape[:2]
        mid = b[int(h * .22):int(h * .78), int(w * .14):int(w * .86)]
        reps = (int(np.ceil(SQUARE / m_per_px / mid.shape[0])) + 1, int(np.ceil(SQUARE / m_per_px / mid.shape[1])) + 1)
        row = np.concatenate([mid if k % 2 == 0 else mid[:, ::-1] for k in range(reps[1])], 1)
        tile = np.concatenate([row if k % 2 == 0 else row[::-1] for k in range(reps[0])], 0)
        n = int(round(SQUARE / m_per_px))
        tile = tile[:n, :n]
        loc = np.dstack([W.gblur(tile[..., c], DETAIL) for c in range(3)])
        return resize(np.clip(tile / np.maximum(loc, 1e-3), .88, 1.12), OUT)
    for i, s in enumerate(shades):
        tex['stone%d' % i] = np.clip(s * mottle(blocks[i % len(blocks)]), 0, 1)
    tex['mortar'] = np.clip(joint * (1 + .5 * (mottle(blocks[-1]) - 1)), 0, 1)

    root = os.path.join(W.REPO, 'Assets', 'Resources', 'FlagDrillYard', 'Models', 'Z2')
    for model in MODELS:
        for key, img in tex.items():
            path = os.path.join(root, model, '%s_%s.png' % (model, key))
            if not os.path.exists(path):
                raise SystemExit('[arcade_sheet_stone] missing ' + path)
            W.write(path, np.dstack([img, np.ones(img.shape[:2])]))
        print('[arcade_sheet_stone] wrote', model, sorted(tex))


if __name__ == '__main__':
    main()

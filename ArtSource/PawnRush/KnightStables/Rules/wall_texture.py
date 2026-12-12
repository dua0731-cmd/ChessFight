"""SUPERSEDED 12-12 by wall_from_swatch.py (R1087 ⑦): the wall now wears Codex's painted wall swatch, re-laid. Both write
the same PR_CreamAshlar_Albedo / _Normal.png - running this one puts the code-drawn stone back. Kept as the fallback
and for its WS_1 face-detail experiment (DETAIL), which read as cracked crust and was not used.

Knight stables: the stone walls (R01 of the zone notes) baked to one seamless texture for Unity.

Quality bar (user, 12-12, after seeing it in Unity: "더 시트처럼", then "아직은 시트 처럼 안보여 더 다듬어"): the stables'
concept sheet (Docs/PawnRush/ConceptArt/KnightStablesExact/KSX_1_stall_aisle.png). Its stone is PAINTED: pale warm
cream blocks about 0.8 x 0.6 m (near square), each lit like a soft pillow from above - a bright rim along the top and left arrises,
a warm shadow band along the bottom - thin soft grey-pink joints, faint soft veins on the faces. Light in Unity only shows the
normal map where the sun falls, so that painted light is baked into the albedo too (a wall in shade still reads as stones).

Unity's grey box builds the walls from code as plain boxes, so the surface goes there as a picture laid in WORLD space by
the shader ChessFight/WorldTiled: one tile = 4.8 m wide x 2.4 m high (four courses of 0.6 m, each course cut into blocks
0.6 - 1.0 m wide), seamless both ways.

Writes, next to the Unity shader's other textures:
  Assets/Art/PawnRushMap/Textures/PR_CreamAshlar_Albedo.png   2048 x 1024, sRGB
  Assets/Art/PawnRushMap/Textures/PR_CreamAshlar_Normal.png   2048 x 1024, linear, plain RGB = normal * .5 + .5 (not
                                                              Unity's packed normal map; the shader decodes it itself)
and, when the environment variable WALL_HEIGHT_OUT names a file, the height as a 16-bit PNG (for a Blender preview).
Run: <ComfyUI embedded python> wall_texture.py   (needs numpy, scipy, Pillow)
"""
import os
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter
from scipy.spatial import cKDTree

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', '..', '..'))
OUT = os.path.join(ROOT, 'Assets', 'Art', 'PawnRushMap', 'Textures')

W, H = 2048, 1024                 # the tile in pixels
TILE_W, TILE_H = 4.8, 2.4         # the tile in metres
ROW_H = 0.6                       # one course
GAP = 0.014                       # the joint, metres: a thin warm line
BEVEL = 0.05                      # the eased arris, metres
CORNER = 0.07                     # the corners' radius, metres (a touch rounder than the arris: the sheet's soft blocks)
PX = W / TILE_W                   # pixels a metre (426.7)

# The sheet's stone (its sunlit faces measure about 241, 206, 181): warm cream (pink comes from the warm light), little shade between blocks.
SHADES = np.array([[0xF0, 0xD4, 0xC0], [0xEB, 0xCD, 0xB8], [0xF4, 0xDC, 0xCA], [0xE8, 0xC8, 0xB0], [0xEE, 0xD2, 0xBD],
                   [0xF2, 0xCF, 0xC0], [0xF6, 0xE4, 0xD4]], float) / 255
JOINT = np.array([0xC9, 0xAF, 0xA5], float) / 255
RIM = np.array([1.0, 0.95, 0.91])                 # the painted highlight on the lit arrises
SHADE_BAND = np.array([0.84, 0.77, 0.75])         # the painted shadow under the lower arris (multiplied)
PAINT_LIGHT = np.array([-0.35, 0.80, 0.50])       # the painted light: from above, a little from the left
PAINT_LIGHT /= np.linalg.norm(PAINT_LIGHT)

rng = np.random.default_rng(1087)


def wrap_noise(sigma, amp=1.0):
    """Seamless noise: white noise blurred with wrap-around edges, scaled to -amp .. amp."""
    n = gaussian_filter(rng.standard_normal((H, W)), sigma, mode='wrap')
    return n / (np.abs(n).max() + 1e-9) * amp


# ---- the bond: each course cut into blocks 0.6 - 1.0 m wide (the sheet's blocks are near square: about 1.3 : 1) that add up to the tile, with its own start offset
n_rows = int(round(TILE_H / ROW_H))
courses = []
for r in range(n_rows):
    while True:
        widths = rng.choice([0.6, 0.7, 0.8, 0.9, 1.0], size=12, p=[.15, .3, .3, .2, .05])
        cum = np.cumsum(widths)
        k = np.searchsorted(cum, TILE_W - 0.59)
        rest = TILE_W - (cum[k - 1] if k else 0)
        if 0.6 <= rest <= 1.0:
            courses.append((np.append(widths[:k], rest), rng.uniform(0, 1.2)))
            break

x = (np.arange(W) + .5) / PX
y = (np.arange(H) + .5) / PX
X, Y = np.meshgrid(x, y)
V = TILE_H - Y                                    # up
row = np.minimum((V / ROW_H).astype(int), n_rows - 1)

du = np.zeros((H, W)); su = np.zeros((H, W)); block_id = np.zeros((H, W), int)
for r, (widths, off) in enumerate(courses):
    m = row == r
    edges = np.concatenate([[0], np.cumsum(widths)])
    u = np.mod(X[m] - off, TILE_W)
    k = np.clip(np.searchsorted(edges, u, side='right') - 1, 0, len(widths) - 1)
    du[m] = np.minimum(u - edges[k], edges[k + 1] - u)
    su[m] = (u - edges[k]) / widths[k]            # 0 .. 1 across the block, left to right
    block_id[m] = r * 16 + k
dv = np.minimum(np.mod(V, ROW_H), ROW_H - np.mod(V, ROW_H))
sv = np.mod(V, ROW_H) / ROW_H                     # 0 .. 1 up the block

# ---- the stone's face (R1087, user "응, Codex로 해"): Codex's picture of the sheet's chiselled sandstone
# (Docs/PawnRush/ConceptArt/KnightStablesAssets/WallStone/WS_1_stone_face.png, 1 m square), made seamless here and laid on
# each block at its own offset, some turned half round, so no two neighbours show the same patch. Its colour gives the
# face's mottling, its brightness the chisel facets' relief.
DETAIL = os.path.join(ROOT, 'Docs', 'PawnRush', 'ConceptArt', 'KnightStablesAssets', 'WallStone', 'WS_1_stone_face.png')
DETAIL_M = 1.0                    # the picture's side in metres
DETAIL_COLOUR = 1.0               # how much of the picture's colour variation the faces take (0 none, 1 all)


def tileable(img, frac=.18):
    """Cross-fade a picture's far margin into its near one (both ways) so it wraps without a seam; the band's contrast is
    lifted back where two copies average out."""
    for axis in (1, 0):
        n_ = img.shape[axis]
        m = int(n_ * frac)
        a_ = np.linspace(0, 1, m)
        a_ = a_[None, :, None] if axis == 1 else a_[:, None, None]
        head = np.take(img, range(m), axis=axis)
        tail = np.take(img, range(n_ - m, n_), axis=axis)
        mean = img.mean((0, 1))
        blend = head * a_ + tail * (1 - a_)
        blend = mean + (blend - mean) / np.sqrt(a_ ** 2 + (1 - a_) ** 2)
        body = np.take(img, range(m, n_ - m), axis=axis)
        img = np.concatenate([blend, body], axis=axis)
    return img


detail = None
if os.path.exists(DETAIL):
    d = np.asarray(Image.open(DETAIL).convert('RGB'), float) / 255
    d = tileable(d)
    N = int(round(DETAIL_M * PX))
    d = np.asarray(Image.fromarray((np.clip(d, 0, 1) * 255).astype(np.uint8)).resize((N, N), Image.LANCZOS), float) / 255
    lum = d @ np.array([.3, .59, .11])
    mid = gaussian_filter(lum, 2, mode='wrap') - gaussian_filter(lum, 16, mode='wrap')     # the chisel facets
    fine = lum - gaussian_filter(lum, 2, mode='wrap')                                       # the grain and pits
    mid /= mid.std() + 1e-9
    fine /= fine.std() + 1e-9
    n_blocks = block_id.max() + 1
    ox, oy = rng.integers(0, N, n_blocks), rng.integers(0, N, n_blocks)
    turn = rng.random(n_blocks) < .5
    ix = (np.arange(W)[None, :] + ox[block_id]) % N
    iy = (np.arange(H)[:, None] + oy[block_id]) % N
    ix = np.where(turn[block_id], N - 1 - ix, ix)
    iy = np.where(turn[block_id], N - 1 - iy, iy)
    detail = d[iy, ix] / d.reshape(-1, 3).mean(0)                # colour relative to the picture's mean
    detail_mid, detail_fine = mid[iy, ix], fine[iy, ix]
    print('detail', DETAIL, '->', N, 'px a metre-square')

# A rounded-rectangle distance to the block's outline, metres inside (<0: the joint); hand-cut, so it wanders a little,
# and here and there an arris has lost a chip (the sheet's eased, slightly broken edges).
half_gap = GAP * .5
a, b = np.maximum(CORNER - (du - half_gap), 0), np.maximum(CORNER - (dv - half_gap), 0)
edge = CORNER - np.sqrt(a * a + b * b)
edge += wrap_noise(14, .010) + wrap_noise(4, .0015)
chips = gaussian_filter((rng.random((H, W)) > .9996).astype(float), 5, mode='wrap')
chips = np.clip(chips / (chips.max() + 1e-9) * 1.6, 0, 1)
edge -= chips * .035 * (edge < .07)
inside = edge > 0

# ---- height (metres): a quarter-round arris, a low dome over the face, the picture's chisel facets and grain
t = np.clip(edge / BEVEL, 0, 1)
arris = np.sqrt(1 - (1 - t) ** 2)
dome = np.clip(edge / 0.25, 0, 1) ** .5
waves = wrap_noise(30, 1.0)
veins = np.zeros((H, W))
if detail is not None:
    relief = detail_mid * .0035 + detail_fine * .0008
else:   # no picture: the earlier painted veins
    ridge = gaussian_filter(rng.standard_normal((H, W)), (10, 30), mode='wrap')
    ridge = 1 - np.abs(ridge / np.abs(ridge).max())
    veins = gaussian_filter(np.clip((ridge - .955) / .045, 0, 1) ** 2, 1.5, mode='wrap')
    relief = -veins * .0025
height = (arris * BEVEL + dome * .012 + waves * .004 + relief * t) * inside

# ---- the normal of that height (wrap-around differences so the tile stays seamless). +x right, +y up the wall, +z out.
h_s = gaussian_filter(height, .8, mode='wrap')
hx = (np.roll(h_s, -1, 1) - np.roll(h_s, 1, 1)) * .5 * PX
hy = (np.roll(h_s, 1, 0) - np.roll(h_s, -1, 0)) * .5 * PX
n = np.stack([-hx, -hy, np.ones_like(h_s)], -1)
n /= np.linalg.norm(n, axis=-1, keepdims=True)

# ---- colour
lut = rng.integers(0, len(SHADES), block_id.max() + 1)
base = SHADES[lut[block_id]]
# Soft painted mottling: large cloudy patches (the picture brings the fine ones), and each block a hair lighter at its top.
mottle = wrap_noise(45, .03) + (wrap_noise(12, .02) + wrap_noise(2, .004) if detail is None else 0)
# Each block painted as a pillow lit from above-left: lighter at its top and its left, darker towards its foot.
rgb = base * (1 + mottle + (sv - .5) * .10 + (.5 - su) * .04)[..., None]
rgb *= (.95 + .05 * dome)[..., None]
if detail is not None:
    rgb *= 1 + (detail - 1) * DETAIL_COLOUR
# Veins a touch lighter with a darker hairline beside them (painted strokes, low contrast; only without the picture).
rgb *= (1 + veins * .025 - np.roll(veins, 2, 0) * .015)[..., None]

# The painted light: how much each point of the arris faces the painter's light, against a flat face.
lit = np.clip((n * PAINT_LIGHT).sum(-1), 0, 1) - PAINT_LIGHT[2]
edge_zone = np.clip(1 - edge / (BEVEL * 1.5), 0, 1) * inside
rim = np.clip(lit * 4, 0, 1) * edge_zone                       # bright where the arris turns to the light
band = np.clip(-lit * 3, 0, 1) * edge_zone                     # dark where it turns away
rgb = rgb * (1 - rim[..., None] * .75) + RIM * rim[..., None] * .75
rgb = rgb * (1 - band[..., None] * (1 - SHADE_BAND))
# Cavity: the stone darkens a little as it nears a joint (the joint's own shade on its neighbours).
cavity = np.clip(1 - np.clip(edge, 0, None) / .03, 0, 1) * inside
rgb *= (1 - cavity * .06)[..., None]
# The joint: warm, darker at its middle.
jt = np.clip(-edge / half_gap, 0, 1)
rgb = np.where(inside[..., None], rgb, JOINT * (1 - .2 * jt)[..., None])
# The sheet's joints are soft lines, not inked outlines: blend the joint into its neighbours over a few pixels.
soft = gaussian_filter((~inside).astype(float), 1.6, mode='wrap')[..., None]
rgb = rgb * (1 - soft * .5) + gaussian_filter(rgb, (1.6, 1.6, 0), mode='wrap') * soft * .5
albedo = np.clip(rgb, 0, 1)

os.makedirs(OUT, exist_ok=True)
Image.fromarray((albedo * 255 + .5).astype(np.uint8)).save(os.path.join(OUT, 'PR_CreamAshlar_Albedo.png'))
Image.fromarray(((n * .5 + .5) * 255 + .5).astype(np.uint8)).save(os.path.join(OUT, 'PR_CreamAshlar_Normal.png'))
if os.environ.get('WALL_HEIGHT_OUT'):
    hmax = BEVEL + .02
    Image.fromarray((np.clip((height + .005) / hmax, 0, 1) * 65535).astype(np.uint16)).save(os.environ['WALL_HEIGHT_OUT'])
print('wrote', OUT, 'tile', TILE_W, 'x', TILE_H, 'm,', W, 'x', H, 'px')

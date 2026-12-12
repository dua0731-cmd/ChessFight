"""Knight stables: the stone-wall texture made from Codex's painted wall swatch (R1087).

User, 12-12: "시트는 뭔가 진짜 돌 같은 느낌인데 이건 왤케 달라 보여" -> "응, Codex로 해". The swatch
(Docs/PawnRush/ConceptArt/KnightStablesAssets/WallStone/WS_2_wall_swatch.png, made from the concept sheet KSX_1) already
has what the code-drawn texture (wall_texture.py) lacked: chiselled faces, a mottle of many tints, arrises that are softly
eased and a little broken, the sheet's painted light. Used whole it repeats every 3 m with every course's end joint in one
straight line (12-12 Blender check), so its blocks are taken apart and laid again:

- the swatch's five courses (0.6 m each) are cut at the cores of their joints into 20 blocks, each keeping its own half
  of the joint round it (the blocks at the picture's edges get the missing half copied from a joint of their course);
- they are laid again at random in running bond into one tile of 4.8 x 2.4 m (4 courses; the shader's _TileSize), each
  course rolled to its own offset with its end joints at least JOINT_CLEAR from those of the courses above and below;
- the joints' dark cores are lifted JOINT_LIFT of the way to a soft grey-pink (the sheet's joints are soft lines), the
  colour eased a little (saturation x SATURATION); each laid block gets its own small tone (BLOCK_TONE) so the far
  wall is not one flat cream;
- the normal comes from the picture's brightness before that lift (faces stand out, joints and lower arrises sink).

Writes Assets/Art/PawnRushMap/Textures/PR_CreamAshlar_Albedo / _Normal.png (the same files wall_texture.py wrote) and
the height as a 16-bit PNG to WALL_HEIGHT_OUT if that is set (for wall_preview.py; it prints the range in metres).
Run: <ComfyUI embedded python> wall_from_swatch.py   (needs numpy, scipy, Pillow)
"""
import os

import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, gaussian_filter1d

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', '..', '..'))
SWATCH = os.path.join(ROOT, 'Docs', 'PawnRush', 'ConceptArt', 'KnightStablesAssets', 'WallStone', 'WS_2_wall_swatch.png')
OUT = os.path.join(ROOT, 'Assets', 'Art', 'PawnRushMap', 'Textures')

W, H = 2048, 1024                 # the tile in pixels
TILE_W, TILE_H = 4.8, 2.4         # the tile in metres (the material's _TileSize)
ROW_PX = H // 4                   # one 0.6 m course
SWATCH_COURSE = 249               # the swatch's course in its own pixels (0.6 m)
SCALE = ROW_PX / SWATCH_COURSE    # swatch pixels -> tile pixels
JOINT_CLEAR = 0.15                # metres between end joints of neighbouring courses
JOINT_LIFT = 0.5
BLOCK_TONE = 0.035             # each laid block a little lighter or darker (and warmer or cooler) than the next
JOINT_SOFT = np.array([0xC9, 0xAF, 0xA5], float) / 255
SATURATION = 0.85
rng = np.random.default_rng(1087)

src = np.asarray(Image.open(SWATCH).convert('RGB'), float) / 255
L = src @ np.array([.3, .59, .11])


def minima(profile, near, span=12):
    """The darkest point of a profile within span of each guess."""
    return [int(g - span + np.argmin(profile[g - span:g + span + 1])) for g in near]


# ---- the courses: cut at the cores of the bed joints (the swatch's courses are 249 px; its picture starts at the top
# course's upper arris, so that course gets 3 rows of a bed joint's core on top)
rows = gaussian_filter1d(L[:, 40:1210].mean(1), 1)
beds = minima(rows, [250, 499, 748, 997, 1245])
bands = [np.concatenate([src[beds[1]:beds[1] + 3], src[0:beds[0]]], 0)]
bands += [src[beds[i]:beds[i + 1]] for i in range(len(beds) - 1)]

# ---- the blocks: cut each course at the cores of its head joints
blocks = []
for band in bands:
    lb = gaussian_filter1d((band @ np.array([.3, .59, .11]))[8:-8].mean(0), 1.5)
    med = np.median(lb)
    cores = [i for i in range(4, len(lb) - 4) if lb[i] == lb[i - 4:i + 5].min() and lb[i] < med - .1]
    cuts = [0] + cores + [band.shape[1]]
    c0 = cores[len(cores) // 2]
    for k in range(len(cuts) - 1):
        b = band[:, cuts[k]:cuts[k + 1]]
        if k == 0:                                     # the picture's left edge: add the right half of a joint
            b = np.concatenate([band[:, c0:c0 + 4], b], 1)
        if k == len(cuts) - 2:                         # its right edge: the left half of a joint
            b = np.concatenate([b, band[:, c0 - 4:c0]], 1)
        w = int(round(b.shape[1] * SCALE))
        img = Image.fromarray((np.clip(b, 0, 1) * 255 + .5).astype(np.uint8)).resize((w, ROW_PX), Image.LANCZOS)
        blocks.append(np.asarray(img, float) / 255)
print(len(blocks), 'blocks from', len(bands), 'courses; widths m', sorted(round(b.shape[1] / (W / TILE_W), 2) for b in blocks))


# ---- lay them: four courses, each a random run of whole blocks about one tile long, squeezed to fit, rolled to its own offset
def course(used):
    for _ in range(2000):
        order, total = [], 0
        while total < W * .95:
            cands = [i for i in range(len(blocks)) if used[i] < 2 and (not order or i != order[-1])]
            i = cands[rng.integers(len(cands))]
            order.append(i); total += blocks[i].shape[1]
        if total <= W * 1.05:
            return order, total
    raise RuntimeError('no course fits')


def joints_of(order, total, off):
    x = np.cumsum([0] + [blocks[i].shape[1] for i in order[:-1]]) * W / total
    return (x + off) % W


clear = JOINT_CLEAR * W / TILE_W
for attempt in range(500):
    used = np.zeros(len(blocks), int)
    laid = []
    for r in range(4):
        order, total = course(used)
        for i in order:
            used[i] += 1
        laid.append([order, total, 0])
    ok = True
    for r in range(4):
        for _ in range(400):
            laid[r][2] = int(rng.integers(W))
            j = joints_of(*laid[r])
            near = [joints_of(*laid[r - 1])] if r else []
            if r == 3:
                near.append(joints_of(*laid[0]))
            if all(np.min(np.abs((j[:, None] - q[None, :] + W / 2) % W - W / 2)) >= clear for q in near):
                break
        else:
            ok = False
            break
    if ok:
        break
else:
    raise RuntimeError('no bond keeps the joints apart')

tile = np.zeros((H, W, 3))
mask = np.zeros((H, W))
for r, (order, total, off) in enumerate(laid):
    tones = [1 + rng.uniform(-BLOCK_TONE, BLOCK_TONE) + np.array([1, 0, -1]) * rng.uniform(-.012, .012) for _ in order]
    row = np.concatenate([blocks[i] * t for i, t in zip(order, tones)], 1)
    row = np.asarray(Image.fromarray((np.clip(row, 0, 1) * 255 + .5).astype(np.uint8)).resize((W, ROW_PX), Image.LANCZOS), float) / 255
    tile[r * ROW_PX:(r + 1) * ROW_PX] = np.roll(row, off, 1)
    for x in joints_of(order, total, off).astype(int):
        mask[r * ROW_PX:(r + 1) * ROW_PX, x % W] = 1
    mask[r * ROW_PX] = 1
print('courses', [len(o) for o, _, _ in laid], 'blocks; each block used', np.bincount(sum([o for o, _, _ in laid], []), minlength=len(blocks)))

# Where two blocks meet, a hair of blur hides the cut.
cut = gaussian_filter(mask, .7, mode='wrap')[..., None]
cut = np.clip(cut / cut.max(), 0, 1)
tile = tile * (1 - cut) + gaussian_filter(tile, (1.2, 1.2, 0), mode='wrap') * cut

# ---- height from brightness, in metres (before the joints are lifted, so they stay recessed)
lum = tile @ np.array([.3, .59, .11])
broad = gaussian_filter(lum, 1.5, mode='wrap') - gaussian_filter(lum, 40, mode='wrap')
fine = gaussian_filter(lum, .8, mode='wrap') - gaussian_filter(lum, 6, mode='wrap')
height = broad / (broad.std() + 1e-9) * .010 + fine / (fine.std() + 1e-9) * .0012
px_m = W / TILE_W
hx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * .5 * px_m
hy = (np.roll(height, 1, 0) - np.roll(height, -1, 0)) * .5 * px_m
n = np.stack([-hx, -hy, np.ones_like(height)], -1)
n /= np.linalg.norm(n, axis=-1, keepdims=True)

# ---- colour: the joints' cores lifted towards a soft grey-pink, the whole eased a little towards its own grey
core = gaussian_filter(mask, 2.2, mode='wrap')
core = np.clip(core / core.max() * 1.3, 0, 1)
dark = np.clip((gaussian_filter(lum, 6, mode='wrap') - lum) / .25, 0, 1)      # only where it is darker than round it
lift = (core * dark * JOINT_LIFT)[..., None]
tile = tile * (1 - lift) + JOINT_SOFT * lift
g = (tile @ np.array([.3, .59, .11]))[..., None]
albedo = np.clip(g + (tile - g) * SATURATION, 0, 1)

Image.fromarray((albedo * 255 + .5).astype(np.uint8)).save(os.path.join(OUT, 'PR_CreamAshlar_Albedo.png'))
Image.fromarray(((n * .5 + .5) * 255 + .5).astype(np.uint8)).save(os.path.join(OUT, 'PR_CreamAshlar_Normal.png'))
if os.environ.get('WALL_HEIGHT_OUT'):
    hn = (height - height.min()) / (height.max() - height.min())
    Image.fromarray((hn * 65535).astype(np.uint16)).save(os.environ['WALL_HEIGHT_OUT'])
    print('height range m', round(float(height.max() - height.min()), 4))
print('wrote', OUT, 'tile', TILE_W, 'x', TILE_H, 'm,', W, 'x', H, 'px')

"""R1080: the flag drill yard's stone walls made from Codex's painted wall swatch (12-17).

User 12-17: "깃발 연무뜰 벽 시트랑 얼마나 비슷 한지 자체 점수해서 평가 내리고 계속 다듬어". Measured against the yard's
approved concept panel (FlagDrillYardAssets/WallStone/ref1_FD_C1_overview_v2.png) and stone sheet (Z2_S2), the old wall
picture (a strip of the FDX_Z1_3 panel blown up four times, Models/Z1/_build/wall_from_sheet.py + wall_relief.py) read in
Unity as small mauve-grey bricks: courses of 0.5 m, strong marbling, a quarter of the sheet's light-to-shade range. The
sheet's stone is pale warm cream, in chunky cushion blocks about 0.67 m high with broad rounded arrises and painted light.

So, as the knight stables did (KnightStables/Rules/wall_from_swatch.py, R1087 7): Codex paints a straight-on wall of
that stone (WallStone/WS_2_wall_swatch.png, six courses), this script cuts its courses into blocks at the cores of the
joints and lays them again at random in running bond into the yard's tile, 8.351 x 2.0 m (the size every user of the
picture already maps: FDY_Wall.mat _TileSize and the stone models' metre UVs from wall_tiles.json), two courses of
1.0 m. Each course is rolled to its own offset with its head joints at least JOINT_CLEAR from those of the courses
above and below; each laid block gets a small tone of its own.

The height is built, not guessed: the joints are where the blocks were laid, so each block is a cushion (eased over
BEVEL, domed by DOME) with the swatch's own soft modelling (brightness) on top, the joint DEPTH deep.

Writes
  Assets/Art/PawnRushMap/Textures/FDY_Wall_Albedo.png    sRGB
  Assets/Art/PawnRushMap/Textures/FDY_Wall_Normal.png    RGB = plain normal * .5 + .5, A = height (0 joint, 1 face)
  every fdy_z1_wall.png / fdy_z1_wall_n.png under Assets/Resources/FlagDrillYard/Models (the same albedo; normal RGB,
  alpha 1) - wall_relief.py is no longer run after this (it would rebuild the old relief from this picture's light);
  every fdy_z1_wallbase.png / _n.png there (plinths, merlons: one course of BASE_W x BASE_H m from the same blocks).
Run: "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python wall_from_swatch.py
"""
import os

import numpy as np

try:
    import bpy
except ImportError:
    bpy = None

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))
# 12-17 round 7: the user's crop of the overview panel's outer wall (WallStone/ref0_user_target_stone.jpg) is the target:
# pale limestone, real-stone mottle, uneven worn arrises, barely-there joints. WS_2 (smooth peach, after the Z2 stone
# sheet) was replaced by WS_3, painted from that crop.
SWATCH = os.path.join(REPO, 'Docs', 'PawnRush', 'ConceptArt', 'FlagDrillYardAssets', 'WallStone', 'WS_3_wall_swatch.png')
TEX = os.path.join(REPO, 'Assets', 'Art', 'PawnRushMap', 'Textures')
MODELS = os.path.join(REPO, 'Assets', 'Resources', 'FlagDrillYard', 'Models')

TILE_W, TILE_H = 8.351, 2.0      # metres (FDY_Wall.mat _TileSize, wall_tiles.json)
COURSES = 2                      # 1.0 m each: the sheet's courses measure about 0.6 of a 1.8 m guard (12-17 round 2;
                                 # 0.667 m still read as brick on the 8 m walls; the old picture had four of 0.5 m)
SW_COURSES = 4                   # courses in the swatch (WS_2 had 6)
ROW_PX = 246
W, H = 2048, ROW_PX * COURSES    # 245 px a metre (the texture's import limit is 2048)
BASE_W, BASE_H = 9.223, 0.775    # the plinth picture's tile (wall_tiles.json 'wallbase'): one course of bigger blocks
JOINT_CLEAR = 0.2                # metres between head joints of neighbouring courses
BLOCK_TONE = 0.04                # each laid block a little lighter or darker, warmer or cooler
DEPTH = 0.03                     # metres from a face down to the joint's bottom (FDY_Wall.mat _Parallax)
BEVEL = 0.14                     # metres over which an arris eases down
WOBBLE = 0.18                    # share of BEVEL by which an arris wanders in and out
DOME = 0.25                      # share of the height that is the block's bulge
MODEL = 0.25                     # share of the height that is the swatch's own painted modelling
# Colour of the result (tuned against the sheet in Unity): a gain on each channel and a saturation.
GAIN = np.array([1.04, 0.97, 0.85])  # round 8: Unity's sky light greys WS_3 (R-B 8-10 vs the target's 42-77)
SATURATION = 1.1                 # WS_3 is already painted at the target's low saturation
JOINT_LIFT = 0.5                 # 0..1: how far the joints' dark cores are lifted towards the face colour (the sheet's
                                 # joints are soft beige shadows, Codex's a sharper brown line)
RES = os.path.join(REPO, 'Assets', 'Resources', 'FlagDrillYard')
TOP_W, TOP_COURSES, TOP_PX = 6.4, 4, 2048  # the wall tops' slabs: 1.6 m rows over a 6.4 m square tile
STONE_CELLS, STONE_PX = (4, 2), 512        # the laid stones' atlas (FlagDrillYardDressing.Stones reads the same 4 x 2)
MIN_BLOCK = 0.8                  # metres: narrower cut blocks are left out
BLOCK_EVEN = 0.15                # 0..1: how far each cut block's own colour is pulled to the swatch's mean (Codex paints
                                 # its blocks in two tints, ivory and peach, further apart than the sheet's)
rng = np.random.default_rng(1217)


# ---------------------------------------------------------------- picture tools (numpy only)
def gblur(a, s, wrap=True):
    """Gaussian blur over the first two axes, wrapping (Fourier); s in px."""
    if s <= 0:
        return a.copy()
    h, w = a.shape[:2]
    fy = np.fft.fftfreq(h)[:, None]
    fx = np.fft.fftfreq(w)[None, :]
    k = np.exp(-2 * (np.pi * s) ** 2 * (fx ** 2 + fy ** 2))
    if a.ndim == 3:
        k = k[..., None]
    return np.real(np.fft.ifft2(np.fft.fft2(a, axes=(0, 1)) * k, axes=(0, 1)))


def blur1(v, s):
    n = len(v)
    f = np.fft.fftfreq(n)
    return np.real(np.fft.ifft(np.fft.fft(v) * np.exp(-2 * (np.pi * s) ** 2 * f ** 2)))


def resize(a, w, h):
    """Area-average down / bilinear up to w x h."""
    h0, w0 = a.shape[:2]
    if w < w0 or h < h0:                       # box-filter first so a shrink does not alias
        fx, fy = max(1, w0 // max(w, 1)), max(1, h0 // max(h, 1))
        if fx > 1 or fy > 1:
            a = gblur(a, 0.42 * max(fx, fy), wrap=False)
    h0, w0 = a.shape[:2]
    ys = (np.arange(h) + .5) * h0 / h - .5
    xs = (np.arange(w) + .5) * w0 / w - .5
    y0 = np.clip(np.floor(ys).astype(int), 0, h0 - 1); y1 = np.clip(y0 + 1, 0, h0 - 1)
    x0 = np.clip(np.floor(xs).astype(int), 0, w0 - 1); x1 = np.clip(x0 + 1, 0, w0 - 1)
    ty = np.clip(ys - y0, 0, 1)[:, None, None]; tx = np.clip(xs - x0, 0, 1)[None, :, None]
    return (a[y0][:, x0] * (1 - ty) * (1 - tx) + a[y0][:, x1] * (1 - ty) * tx
            + a[y1][:, x0] * ty * (1 - tx) + a[y1][:, x1] * ty * tx)


def read(path):
    im = bpy.data.images.load(path)
    im.colorspace_settings.name = 'Non-Color'
    w, h = im.size
    a = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(a)
    bpy.data.images.remove(im)
    return a.reshape(h, w, 4)[::-1][..., :3].astype(np.float64)


def write(path, rgba):
    h, w = rgba.shape[:2]
    if rgba.shape[2] == 3:
        rgba = np.dstack([rgba, np.ones((h, w))])
    im = bpy.data.images.new('fdy_wall', w, h, alpha=True)
    im.colorspace_settings.name = 'Non-Color'
    im.alpha_mode = 'STRAIGHT'
    im.pixels.foreach_set(np.ascontiguousarray(np.clip(rgba[::-1], 0, 1), dtype=np.float32).ravel())
    im.filepath_raw = path
    im.file_format = 'PNG'
    im.save()
    bpy.data.images.remove(im)


LUMA = np.array([.3, .59, .11])


def minima(profile, near, span):
    return [int(g - span + np.argmin(profile[g - span:g + span + 1])) for g in near]


# ---------------------------------------------------------------- cut the swatch into blocks
def cut_blocks(src):
    sh, sw = src.shape[:2]
    L = src @ LUMA
    course = sh / SW_COURSES
    rows = blur1(L[:, int(sw * .03):int(sw * .97)].mean(1), 1.5)
    guesses = [int(round(course * k)) for k in range(1, SW_COURSES)]
    beds = minima(rows, guesses, int(course * .2))
    # The swatch's top and bottom courses end at the picture's edges (Codex paints them whole): they get the missing half
    # of a bed joint copied from an inner joint, so every course is used.
    hj = max(3, int(course * .03))
    bands = [np.concatenate([src[beds[1]:beds[1] + hj], src[:beds[0]]], 0)]
    bands += [src[beds[i]:beds[i + 1]] for i in range(len(beds) - 1)]
    bands += [np.concatenate([src[beds[-1]:], src[beds[-2] - hj:beds[-2]]], 0)]
    blocks = []
    for band in bands:
        bh = band.shape[0]
        lb = blur1((band @ LUMA)[int(bh * .2):int(bh * .8)].mean(0), 2.0)
        med = np.median(lb)
        r = max(6, int(course * .25))
        cores = [i for i in range(r, len(lb) - r) if lb[i] == lb[i - r:i + r + 1].min() and lb[i] < med - .08]
        # Every block from one head joint's core to the next; the swatch's edge blocks (Codex paints them whole, their
        # outer arris at the picture's edge) get the missing half of a joint copied from a joint of their course.
        cuts = [0] + cores + [band.shape[1]]
        c0, hj = cores[len(cores) // 2], max(3, int(course * .03))
        for k in range(len(cuts) - 1):
            b = band[:, cuts[k]:cuts[k + 1]]
            if k == 0:
                b = np.concatenate([band[:, c0:c0 + hj], b], 1)
            if k == len(cuts) - 2:
                b = np.concatenate([b, band[:, c0 - hj:c0]], 1)
            w = int(round(b.shape[1] * ROW_PX / bh))
            blocks.append(resize(b, w, ROW_PX))
    # Slivers (an edge block the picture's border cut short) read as odd narrow stones: drop them.
    keep = [b for b in blocks if b.shape[1] / (W / TILE_W) >= MIN_BLOCK]
    blocks = keep if len(keep) >= 6 else blocks
    # Pull every block's own tint towards the mean of all blocks (measured on its middle, away from the light rims).
    mids = [b[ROW_PX // 4:-ROW_PX // 4, b.shape[1] // 6:-b.shape[1] // 6].reshape(-1, 3).mean(0) for b in blocks]
    mean = np.mean(mids, 0)
    blocks = [b * ((m + (mean - m) * BLOCK_EVEN) / m) for b, m in zip(blocks, mids)]
    return blocks, beds


def lay(blocks, W, courses, tile_w):
    """Courses of whole blocks, each about W px, rolled so head joints keep JOINT_CLEAR from the course above / below."""
    def course(used):
        for _ in range(4000):
            order, total = [], 0
            while total < W * .96:
                cands = [i for i in range(len(blocks)) if used[i] < 3 and (not order or i != order[-1])]
                if not cands:
                    cands = [i for i in range(len(blocks)) if not order or i != order[-1]]
                i = cands[rng.integers(len(cands))]
                order.append(i)
                total += blocks[i].shape[1]
            if total <= W * 1.04:
                return order, total
        raise RuntimeError('no course fits')

    def joints_of(order, total, off):
        x = np.cumsum([0] + [blocks[i].shape[1] for i in order[:-1]]) * W / total
        return (x + off) % W

    clear = JOINT_CLEAR * W / tile_w
    for _ in range(800):
        used = np.zeros(len(blocks), int)
        laid = []
        for r in range(courses):
            order, total = course(used)
            for i in order:
                used[i] += 1
            laid.append([order, total, 0])
        ok = True
        for r in range(courses):
            for _ in range(600):
                laid[r][2] = int(rng.integers(W))
                j = joints_of(*laid[r])
                near = [joints_of(*laid[r - 1])] if r else []
                if r == courses - 1 and courses > 1:
                    near.append(joints_of(*laid[0]))         # the tile repeats upwards
                if all(np.min(np.abs((j[:, None] - q[None, :] + W / 2) % W - W / 2)) >= clear for q in near):
                    break
            else:
                ok = False
                break
        if ok:
            return laid, joints_of
    raise RuntimeError('no bond keeps the joints apart')


def build(blocks, W, row_px, courses, tile_w, heads=True):
    """Lay the blocks into a tile of courses x row_px by W px covering tile_w metres; returns albedo, normal, height, face.
    heads=False: the merlons' stone - no joints at all (the model's own box edges are the stone's ends and arrises; a
    painted rim would lie across its top face as a dark stripe): the middle of the longest block, mirrored both ways."""
    H = row_px * courses
    blocks = [resize(b, max(8, int(round(b.shape[1] * row_px / b.shape[0]))), row_px) for b in blocks]
    if not heads:
        b = max(blocks, key=lambda b: b.shape[1])
        mid = b[int(b.shape[0] * .25):int(b.shape[0] * .75), int(b.shape[1] * .15):int(b.shape[1] * .85)]
        k = max(1, int(round(W / mid.shape[1] / 2)))
        mid = resize(mid, W // (2 * k), row_px // 2)
        mid = np.concatenate([mid, mid[::-1]], 0)
        blocks = [resize(np.concatenate([mid, mid[:, ::-1]] * k, 1), W, row_px)]
    laid, joints_of = lay(blocks, W, courses, tile_w)
    tile = np.zeros((H, W, 3))
    face = np.zeros((H, W))          # 0 on a block's outline rising to 1 one BEVEL inside (for the cushion)
    seams = np.zeros((H, W))
    px_m = W / tile_w
    # Worn arrises (round 9, the user's target crop): each block's outline wobbles a little and its corners are round.
    # The wobble is a sum of sines with whole periods across the tile, so the tile still repeats seamlessly.
    yy, xx = np.mgrid[0:H, 0:W] / np.array([H, W])[:, None, None]
    wob = np.zeros((H, W))
    for _ in range(6):
        kx, ky = rng.integers(3, 14), rng.integers(1, 5)
        wob += np.sin(2 * np.pi * (kx * xx + ky * yy) + rng.uniform(0, 2 * np.pi)) / 6
    wob *= WOBBLE * 2.4
    for r, (order, total, off) in enumerate(laid):
        row = []
        for i in order:
            t = 1 + rng.uniform(-BLOCK_TONE, BLOCK_TONE) + np.array([1, 0, -1]) * rng.uniform(-.01, .01)
            row.append(blocks[i] * t)
        row = resize(np.concatenate(row, 1), W, row_px)
        tile[r * row_px:(r + 1) * row_px] = np.roll(row, off, 1)
        xs = joints_of(order, total, off)
        x = np.arange(W)[None, :]
        dx = np.min(np.abs((x - xs[:, None] + W / 2) % W - W / 2), 0) / px_m
        if not heads:
            dx = np.full(W, 1e3)
        y = np.arange(row_px)[:, None]
        dy = np.minimum(y + .5, row_px - y - .5) / px_m
        if not heads:
            dy = np.full_like(dy, 1e3)
        a = np.clip(BEVEL - dx[None, :], 0, None)
        b = np.clip(BEVEL - dy, 0, None)
        d = BEVEL - np.sqrt(a * a + b * b)
        face[r * row_px:(r + 1) * row_px] = np.clip(d / BEVEL + wob[r * row_px:(r + 1) * row_px], 0, 1)
        for jx in (xs.astype(int) if heads else []):
            seams[r * row_px:(r + 1) * row_px, jx % W] = 1
        if heads:
            seams[r * row_px] = 1

    # Where two laid blocks meet, a hair of blur hides the cut.
    sb = gblur(seams, .8)
    cut = np.clip(sb / max(sb.max(), 1e-9), 0, 1)[..., None]
    tile = tile * (1 - cut) + gblur(tile, 1.3) * cut

    # ---- height: cushion + dome + the swatch's own soft modelling
    ease = face * face * (3 - 2 * face)
    dome = gblur(ease, .12 * px_m)
    dome = (dome - dome.min()) / (np.ptp(dome) + 1e-9)
    lum = tile @ LUMA
    model = gblur(lum, 2.0) - gblur(lum, .35 * px_m)
    model = np.clip(model / (3 * model.std() + 1e-9), -1, 1) * .5 + .5
    h = ease * ((1 - DOME - MODEL) + DOME * dome + MODEL * model)
    h = (h - h.min()) / (np.ptp(h) + 1e-9)
    slope = DEPTH * px_m * .5
    du = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * slope
    dv = -(np.roll(h, -1, 0) - np.roll(h, 1, 0)) * slope
    n = np.dstack([-du, -dv, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)

    # ---- colour
    if JOINT_LIFT > 0:
        core = np.clip(1 - face * 2, 0, 1)[..., None]
        tile = tile * (1 - core * JOINT_LIFT) + gblur(tile, 4.0) * core * JOINT_LIFT
    tile = tile * GAIN
    g = (tile @ LUMA)[..., None]
    albedo = np.clip(g + (tile - g) * SATURATION, 0, 1)
    return albedo, n, h, face


def main():
    src = read(SWATCH)
    blocks, beds = cut_blocks(src)
    print('[fdy wall] swatch %dx%d, beds %s, %d blocks, widths m %s' % (
        src.shape[1], src.shape[0], beds, len(blocks),
        sorted(round(b.shape[1] / (W / TILE_W), 2) for b in blocks)))

    albedo, n, h, face = build(blocks, W, ROW_PX, COURSES, TILE_W)
    write(os.path.join(TEX, 'FDY_Wall_Albedo.png'), albedo)
    write(os.path.join(TEX, 'FDY_Wall_Normal.png'), np.dstack([n * .5 + .5, h]))
    # The plinth / merlon picture (fdy_z1_wallbase, one course of BASE_W x BASE_H m): the same stone, one taller course.
    b_albedo, b_n, _, _ = build(blocks, W, int(round(W * BASE_H / BASE_W)), 1, BASE_W)
    # The merlons (Z1_merlon_sheet, 1.0 m wide, one every 2 m) are single cushion stones in the sheet: their copy of the
    # plinth picture has no head joints (the model's own box edges are the block's ends).
    m_albedo, m_n, _, _ = build(blocks, W, int(round(W * BASE_H / BASE_W)), 1, BASE_W, heads=False)
    # Smooth, as the sheet's: a flat normal (the swatch's modelling, mirrored, read as crumpled chisel marks on them) and
    # half of the mottle.
    m_albedo = (m_albedo + gblur(m_albedo, 6.0)) * .5
    m_n = np.dstack([np.zeros(m_n.shape[:2]), np.zeros(m_n.shape[:2]), np.ones(m_n.shape[:2])])
    walls = bases = 0
    for folder, _, files in os.walk(MODELS):
        if 'fdy_z1_wall.png' in files:
            write(os.path.join(folder, 'fdy_z1_wall.png'), albedo)
            if 'fdy_z1_wall_n.png' in files:
                write(os.path.join(folder, 'fdy_z1_wall_n.png'), n * .5 + .5)
            walls += 1
        if 'fdy_z1_wallbase.png' in files:
            merlon = os.path.basename(folder) == 'Z1_merlon_sheet'
            write(os.path.join(folder, 'fdy_z1_wallbase.png'), m_albedo if merlon else b_albedo)
            if 'fdy_z1_wallbase_n.png' in files:
                write(os.path.join(folder, 'fdy_z1_wallbase_n.png'), (m_n if merlon else b_n) * .5 + .5)
            bases += 1
    # Round 12 (the user, on the panel crop: "갓돌도 해주고 ... 모서리 부분"): FlagDrillYardDressing.Stones lays rounded
    # coping and corner stones over the grey box's walls, and the wall tops take the panel's big slabs.
    #  - FDY_WallTop_*: square-ish slabs TOP_W m a side, TOP_COURSES rows (the material's _TopMap / _TopNormalMap).
    #  - FDY_Stone_Albedo: jointless stone faces for the laid stones (their own mesh is the block).
    t_albedo, t_n, t_h, _ = build(blocks, TOP_PX, TOP_PX // TOP_COURSES, TOP_COURSES, TOP_W)
    write(os.path.join(RES, 'FDY_WallTop_Albedo.png'), t_albedo)
    write(os.path.join(RES, 'FDY_WallTop_Normal.png'), np.dstack([t_n * .5 + .5, t_h]))
    #    An atlas of STONE_CELLS[0] x STONE_CELLS[1] squares, each the middle of one cut block (away from its painted
    #    arrises), graded as the wall is: each laid stone takes one cell on its UVs, so no two neighbours repeat a pattern.
    cells = []
    for b in sorted(blocks, key=lambda b: -b.shape[1])[:STONE_CELLS[0] * STONE_CELLS[1]]:
        side = int(min(b.shape[:2]) * .7)
        y0, x0 = (b.shape[0] - side) // 2, (b.shape[1] - side) // 2
        c = resize(b[y0:y0 + side, x0:x0 + side], STONE_PX, STONE_PX) * GAIN
        g = (c @ LUMA)[..., None]
        cells.append(np.clip(g + (c - g) * SATURATION, 0, 1))
    while len(cells) < STONE_CELLS[0] * STONE_CELLS[1]:
        cells.append(cells[len(cells) % len(blocks)][:, ::-1])
    atlas = np.concatenate([np.concatenate(cells[r * STONE_CELLS[0]:(r + 1) * STONE_CELLS[0]], 1)
                            for r in range(STONE_CELLS[1])], 0)
    write(os.path.join(RES, 'FDY_Stone_Albedo.png'), atlas)
    mean = albedo.reshape(-1, 3)[(face.ravel() > .9)].mean(0) * 255
    print('[fdy wall] wrote %dx%d tile (%d courses), plinth %dx%d; %d wall and %d plinth model copies; face mean sRGB %s'
          % (W, H, COURSES, W, b_albedo.shape[0], walls, bases, np.round(mean).astype(int)))


if __name__ == '__main__':
    main()

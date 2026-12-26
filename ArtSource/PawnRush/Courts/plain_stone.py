# R1178: a stone without joints out of a section's own wall stone. The sections' stone pictures have their blocks drawn in
# them; a court's blocks are modelled (court_kit.ashlar), so on them the drawn joints would run across the real ones. This
# grows one unbroken face from the insides of the drawn blocks (the same colour, grain, chips and shine), and writes it with
# a copy of the section's material (or, with no material named, for court_materials.py's).   python plain_stone.py [name ...]
import os
import re
import sys

import numpy as np
from PIL import Image

import court_kit as K
import court_materials as M

FOLDER = "Assets/Art/PawnRushCourts/Textures"

# name: (the material it is a copy of, its albedo, its normal map, the drawn courses: (top, bottom) and their joints in
# pixels - or the blocks themselves, (from, to) -, how far to stay off a joint)
TABLE = {
    "PRC_TowerStone": ("Assets/Resources/RoyalClockTower/Materials/CT_Stone.mat",
                       "Assets/Art/RoyalClockTower/Textures/CT_Stone_Albedo.png", "Assets/Art/RoyalClockTower/Textures/CT_Stone_Normal.png",
                       [((0, 254), (21, 364, 704)), ((254, 510), (159, 515, 841)), ((510, 766), (17, 365, 694)), ((766, 1021), (150, 485, 834))], 30),
    # the knight stables' walls (the clock tower's stone lit up, KnightStablesDressing.Walls)
    "PRC_CastleStone": ("Assets/Resources/KnightStables/Materials/KS_CastleStone.mat",
                        "Assets/Art/PawnRushMap/Textures/KS_CastleStone_Albedo.png", "Assets/Art/PawnRushMap/Textures/KS_CastleStone_Normal.png",
                        [((0, 254), (21, 364, 704)), ((254, 510), (159, 515, 841)), ((510, 766), (17, 365, 694)), ((766, 1021), (150, 485, 834))], 30),
    # the flag drill yard's wall stones: an atlas of eight painted faces, no joints but their edges
    "PRC_DrillStone": (None, "Assets/Resources/FlagDrillYard/FDY_Stone_Albedo.png", None,
                       [((0, 512), (0, 512, 1024, 1536)), ((512, 1024), (0, 512, 1024, 1536))], 26, 1024),
    # the royal wardrobe's blue marble (R1192): the blue tiles of its chequered floor's picture, eight by eight
    "PRC_WardrobeSlate": (None, "Assets/Art/RoyalWardrobe/Textures/RW_Floor_Albedo.png", None,
                          [((r * 256, r * 256 + 256), [(c * 256, c * 256 + 256) for c in range(8) if (r + c) % 2]) for r in range(8)], 14, 512),
}


def grow(layers, courses, margin, seed=1178, size=None, tone=.13):
    """Patches from the insides of the blocks, laid over each other with ragged soft edges, on a picture that wraps."""
    rng = np.random.default_rng(seed)
    src = np.concatenate([l.astype(np.float32) for l in layers], axis=2)
    H, W = src.shape[:2]
    size = size or W
    cells = []
    for (y0, y1), xs in courses:
        for i, x0 in enumerate(xs):
            x0, x1 = x0 if isinstance(x0, tuple) else (x0, xs[(i + 1) % len(xs)] + (W if i + 1 == len(xs) else 0))
            cells.append((x0 + margin, x1 - margin, y0 + margin, y1 - margin))
    # every block to the same mean: the blocks' own colours come from their vertices' tint in the model
    flat = np.concatenate([src[y0:y1][:, np.arange(x0, x1) % W].reshape(-1, src.shape[2]) for x0, x1, y0, y1 in cells])
    mean = flat.mean(0)
    p = min(min(x1 - x0, y1 - y0) for x0, x1, y0, y1 in cells)
    step = int(p * .52)
    n = int(np.ceil(size / step))
    out = np.zeros((size, size, src.shape[2]), np.float32)
    seen = np.zeros((size, size, 1), np.float32)
    e = np.linspace(0, 1, p)
    ramp = np.clip(np.minimum(e, 1 - e) / .3, 0, 1)
    order = rng.permutation(n * n)
    for k in list(order) + list(order[: n * n // 2]):
        cy, cx = divmod(int(k), n)
        x = int((cx + rng.random() * .5) * size / n)
        y = int((cy + rng.random() * .5) * size / n)
        x0, x1, y0, y1 = cells[rng.integers(len(cells))]
        sx, sy = x0 + rng.integers(max(1, x1 - x0 - p + 1)), y0 + rng.integers(max(1, y1 - y0 - p + 1))
        patch = src[sy:sy + p][:, np.arange(sx, sx + p) % W]
        block = src[y0:y1][:, np.arange(x0, x1) % W]
        patch = patch - (block.mean((0, 1)) - mean) * .75
        # a ragged edge: the ramp shifted by a coarse noise
        coarse = np.asarray(Image.fromarray((rng.random((9, 9)) * 255).astype(np.uint8)).resize((p, p), Image.BICUBIC), np.float32) / 255
        m = np.clip((np.minimum.outer(ramp, ramp) - .55 * coarse) / .4, 0, 1)
        m = (m * m * (3 - 2 * m))[..., None]
        yy, xx = np.ix_((np.arange(p) + y) % size, (np.arange(p) + x) % size)
        a = np.where(seen[yy, xx] < 1e-3, 1., m) * (m > 0)
        out[yy, xx] = out[yy, xx] * (1 - a) + patch * a
        seen[yy, xx] = np.maximum(seen[yy, xx], a)
    hole = seen[..., 0] < 1e-3
    if hole.any():
        out[hole] = mean
    # clouds, so that two stones cut from it are not of one tone
    cloud = np.zeros((size, size), np.float32)
    for waves, high in ((3, .5), (7, .32), (17, .18)):
        grid = rng.random((waves, waves)).astype(np.float32)
        wide = np.pad(grid, 2, mode="wrap")
        k = size / waves
        im = Image.fromarray(wide).resize((int(round(k * (waves + 4))),) * 2, Image.BICUBIC)
        a = int(round(k * 2))
        cloud += (np.asarray(im)[a:a + size, a:a + size] - .5) * 2 * high
    warm = np.array([1., .985, .95])
    out[..., :3] *= 1 + tone * cloud[..., None] * (1.1 - .1 * warm)
    res, at = [], 0
    for l in layers:
        c = l.shape[2]
        res.append(np.clip(out[..., at:at + c] + .5, 0, 255).astype(np.uint8))
        at += c
    return res


def picture(rel, data, like):
    """A PNG and its importer settings (a copy of the picture's it came from)."""
    path = os.path.join(K.ROOT, rel)
    Image.fromarray(data).save(path)
    meta = open(os.path.join(K.ROOT, like + ".meta"), encoding="utf8").read()
    K.write(rel + ".meta", re.sub(r"guid: [0-9a-f]+", "guid: " + K.guid(rel), meta, count=1))


def make(name):
    mat, albedo, normal, courses, margin = TABLE[name][:5]
    layers = [np.asarray(Image.open(os.path.join(K.ROOT, f))) for f in (albedo, normal) if f]
    layers = [l if l.ndim == 3 else l[..., None] for l in layers]
    if mat is None:
        layers = [l[..., :3] for l in layers]
    grown = grow(layers, courses, margin, size=TABLE[name][5] if len(TABLE[name]) > 5 else None)
    files = ["%s/%s_%s.png" % (FOLDER, name, k) for k in ("Albedo", "Normal")]
    for f, data, like in zip(files, grown, (albedo, normal)):
        picture(f, data, like)
    if mat is None:
        print(files[0], [d.shape for d in grown])
        return
    t = open(os.path.join(K.ROOT, mat), encoding="utf8").read()
    old = os.path.basename(mat)[:-4]
    t = t.replace("m_Name: " + old, "m_Name: " + name)
    for like, f in zip((albedo, normal), files):
        g = re.search("guid: ([0-9a-f]+)", open(os.path.join(K.ROOT, like + ".meta"), encoding="utf8").read()).group(1)
        assert g in t, "%s does not use %s" % (mat, like)
        t = t.replace(g, K.guid(f))
    rel = "%s/%s.mat" % (M.FOLDER, name)
    K.write(rel, t)
    K.write(rel + ".meta", M.META % K.guid(rel))
    print(rel, [d.shape for d in grown])


if __name__ == "__main__":
    for f in ("Assets/Art/PawnRushCourts", FOLDER, M.FOLDER):
        K.folder(f)
    for name in sys.argv[1:] or TABLE:
        make(name)

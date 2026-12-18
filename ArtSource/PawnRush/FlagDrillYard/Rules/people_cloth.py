"""R1080: the flag drill yard's people (and their props) dressed in cloth, not shiny smeared film.

User 12-15, close to a royal guard and the colour party: "기물 택스쳐가 뭔가 번져 보이고 발광이 있어 ... 옷을 입은 것
같고 그런 느낌이여야 해". The local 3D kit's TRELLIS sets (<model>_trellis_BaseColor / _Normal / _MetallicSmoothness
beside each FBX under Assets/Resources/FlagDrillYard/Models) made the look:
  - the metallic map is about 0.56 over every cloth, skin and fur (only the background is 0): the tunics reflect the
    sky like metal - the glow;
  - the colour is smeared (streaks across trims, mixed edges) and every island ends in a ragged edge on black, which
    the mipmaps and the filtering pull onto the model - the smudge;
  - the normal and metallic maps were imported as colour (sRGB) pictures: the normals came out bent (the faceted,
    streaked bearskins and caps).
This repaints each set (FlagDrillYardDressing.Library makes one URP Lit material of it):
  - which pixels count: those the model's UV triangles cover (the FBX beside the pictures, rasterised). Black inside
    them is paint (the guards' eyes, the sabre officer's boots are pure black, 0: they get a black cloth of their own);
    only black near a UV island's edge is a torn seam;
  - colour: those pixels clustered into the set's few cloth colours (k-means++, near ones merged). A colour found only
    in thin bands, lying between two others and covering under 5 % of the UVs (and not near-black: boots, eyes) is the mixed edge between two cloths
    (red into white trim) and gives its pixels to the cloths beside it. Each pixel = its cloth colour + a quarter of
    the painted broad shading + half of the fine weave (as light and dark); everything outside the UVs filled with the
    islands' own colours, bleeding outwards (no dark seams in the mipmaps);
  - metallic / smoothness from the cloth colour: gold = bright saturated yellow (hue 28-62, saturation 0.55+, value
    0.68+: brown leather and pale skin stay out) metal 0.9 / 0.6. The people's kit maps are no use (0.6 on red cloth,
    all 0 on the drill instructor); on the props they are about right, so there gold also needs the kit's metallic at
    least 0.55 over the colour and, pixel by pixel, under it (the drum's painted chevrons share the rim's colour; they
    get 0 / 0.3). Skin 0 / 0.38, near-black (bearskin, black wool) 0 / 0.12, white (belts, gloves) 0 / 0.28, other
    cloth 0 / 0.18;
  - the normal map kept (buttons, folds), its islands bled outwards too;
  - the .meta files: normal maps as Normal map, metallic maps linear.
The kit's own pictures are kept in ArtSource/PawnRush/FlagDrillYard/Models/TrellisRaw/<zone>/<model>/ (copied there the
first time) and every run starts from them. Run:
  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python people_cloth.py [-- model ...]
"""
import colorsys
import os
import shutil
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import wall_relief as W   # noqa: E402  (its gblur, read, write and paths)

MODELS = os.path.join(W.REPO, 'Assets', 'Resources', 'FlagDrillYard', 'Models')
RAW = os.path.join(W.REPO, 'ArtSource', 'PawnRush', 'FlagDrillYard', 'Models', 'TrellisRaw')
SUFFIX = ('_trellis_BaseColor.png', '_trellis_Normal.png', '_trellis_MetallicSmoothness.png')
INK = 0.035            # the colour given to the kit's pure black inside the UVs (boots, eyes)
CLOTHS = 12            # k-means colours before merging
MERGE = 0.07           # colours closer than this (0..1 RGB distance) are one cloth
GOLD_KIT = 0.55        # a yellow colour is gold only where the kit's metallic map is at least this
THIN = 0.3             # a colour with less of its pixels than this inside its own patches is a mixed edge ...
MIX = 0.08             # ... when it also lies this near the line between two other colours ...
WIDE = 0.05            # ... and covers less of the UVs than this (more is a cloth, however speckled its pixels)
BROAD, FINE = .25, .5  # how much of the painted broad shading and of the fine weave stays


def put(path, rgba):
    """Writes outside Assets first, then moves it in - retrying while Unity still holds the file it is importing."""
    import tempfile
    import time
    tmp = os.path.join(tempfile.gettempdir(), 'people_cloth_' + os.path.basename(path))
    W.write(tmp, rgba)
    for _ in range(120):
        try:
            shutil.move(tmp, path)
            return
        except OSError:
            time.sleep(1)
    raise OSError('could not replace ' + path)


def sets():
    for zone in sorted(os.listdir(MODELS)):
        zdir = os.path.join(MODELS, zone)
        if not os.path.isdir(zdir):
            continue
        for model in sorted(os.listdir(zdir)):
            if os.path.exists(os.path.join(zdir, model, model + SUFFIX[0])):
                yield zone, model


def raw(zone, model):
    """The kit's own three pictures (copied aside the first time)."""
    src, keep = os.path.join(MODELS, zone, model), os.path.join(RAW, zone, model)
    os.makedirs(keep, exist_ok=True)
    out = []
    for s in SUFFIX:
        if not os.path.exists(os.path.join(keep, model + s)):
            shutil.copy2(os.path.join(src, model + s), os.path.join(keep, model + s))
        out.append(os.path.join(keep, model + s))
    return out


def soft(a, m, s):
    """Blur of a inside the mask m only (normalised)."""
    return W.gblur(a * m, s) / np.maximum(W.gblur(m, s), 1e-4)


def bleed(img, m):
    """Fills outside the mask with the colours inside it, growing outwards (wider and wider masked blurs)."""
    out, have = img * m[..., None], m.copy()
    for s in (1, 2, 4, 8, 16, 32, 64, 128):
        w = W.gblur(have, s)
        fill = np.dstack([W.gblur(out[..., c] * have, s) for c in range(img.shape[2])]) / np.maximum(w, 1e-6)[..., None]
        add = (have < .5) & (w > 1e-3)
        out[add] = fill[add]
        have = np.where(add, 1., have)
    return out


def kmeans(x, k, seed=1080, rounds=25):
    rng = np.random.default_rng(seed)
    c = [x[rng.integers(len(x))]]                              # k-means++: small cloths (white belts) get a centre
    for _ in range(k - 1):
        d = ((x[:, None, :] - np.array(c)[None]) ** 2).sum(2).min(1)
        c.append(x[rng.choice(len(x), p=d / d.sum())])
    c = np.array(c)
    for _ in range(rounds):
        lab = np.argmin(((x[:, None, :] - c[None]) ** 2).sum(2), 1)
        c = np.array([x[lab == i].mean(0) if (lab == i).any() else c[i] for i in range(k)])
    # merge near colours (weighted by their share)
    n = np.bincount(lab, minlength=k).astype(float)
    c, n = list(c), list(n)
    while True:
        best = None
        for i in range(len(c)):
            for j in range(i + 1, len(c)):
                d = np.linalg.norm(c[i] - c[j])
                if d < MERGE and (best is None or d < best[0]):
                    best = (d, i, j)
        if best is None:
            break
        _, i, j = best
        c[i] = (c[i] * n[i] + c[j] * n[j]) / (n[i] + n[j])
        n[i] += n[j]
        del c[j], n[j]
    return np.array(c)


def between(c, i):
    """True when colour i lies near the line between two other colours (a mix of them)."""
    for a in range(len(c)):
        for b in range(len(c)):
            if len({i, a, b}) < 3:
                continue
            ab = c[b] - c[a]
            t = np.dot(c[i] - c[a], ab) / max(np.dot(ab, ab), 1e-9)
            if .12 < t < .88 and np.linalg.norm(c[a] + t * ab - c[i]) < MIX:
                return True
    return False


def assign(x, c):
    lab = np.empty(len(x), np.int32)
    for a in range(0, len(x), 500000):
        lab[a:a + 500000] = np.argmin(((x[a:a + 500000, None, :] - c[None]) ** 2).sum(2), 1)
    return lab


def kind(rgb, kit_metal):
    """(metallic, smoothness) of a cloth colour (sRGB 0..1). kit_metal: the kit's metallic over that colour (its map
    is no use on the people - 0.6 on red cloth, 0.65 on gold - but it does keep brass apart from orange wood)."""
    h, s, v = colorsys.rgb_to_hsv(*np.clip(rgb, 0, 1))
    hue = h * 360
    if 28 <= hue <= 62 and s >= .55 and v >= .68 and kit_metal >= GOLD_KIT:
        return .9, .6            # gold: buttons, epaulettes, lace, brass
    if v < .2:
        return 0., .12           # bearskin, black wool
    if s < .2 and v > .7:
        return 0., .28           # white belts, gloves (the kit paints them a little pink)
    if 10 <= hue <= 45 and s <= .45 and v > .7:
        return 0., .38           # skin
    return 0., .18               # cloth


def uv_cover(zone, model, n):
    """The pixels the model's UV triangles cover (n x n, top row first); None without an FBX."""
    folder = os.path.join(MODELS, zone, model)
    fbx = [f for f in os.listdir(folder) if f.lower().endswith('.fbx')]
    if not fbx or W.bpy is None:
        return None, False
    person = any('rigged' in f for f in fbx)
    bpy = W.bpy
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(folder, sorted(fbx, key=lambda f: 'rigged' not in f)[0]))
    cover = np.zeros((n, n), bool)
    for o in bpy.data.objects:
        if o.type != 'MESH' or not o.data.uv_layers:
            continue
        me = o.data
        me.calc_loop_triangles()
        uv = np.empty(len(me.loops) * 2, np.float32)
        me.uv_layers.active.data.foreach_get('uv', uv)
        uv = uv.reshape(-1, 2) * n
        uv[:, 1] = n - uv[:, 1]                                 # top row first
        tri = np.empty(len(me.loop_triangles) * 3, np.int32)
        me.loop_triangles.foreach_get('loops', tri)
        for a, b, c in uv[tri.reshape(-1, 3)]:
            x0, y0 = np.floor(np.minimum(np.minimum(a, b), c)).astype(int) - 1
            x1, y1 = np.ceil(np.maximum(np.maximum(a, b), c)).astype(int) + 1
            x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, n), min(y1, n)
            if x1 <= x0 or y1 <= y0:
                continue
            gx, gy = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
            d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
            if abs(d) < 1e-9:
                continue
            l1 = ((b[1] - c[1]) * (gx - c[0]) + (c[0] - b[0]) * (gy - c[1])) / d
            l2 = ((c[1] - a[1]) * (gx - c[0]) + (a[0] - c[0]) * (gy - c[1])) / d
            e = .5 / max(np.linalg.norm(b - a), np.linalg.norm(c - b), np.linalg.norm(a - c), 1)   # half a pixel slack
            cover[y0:y1, x0:x1] |= (l1 > -e) & (l2 > -e) & (1 - l1 - l2 > -e)
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    return cover, person


def dress(zone, model):
    bc_path, nm_path, ms_path = raw(zone, model)
    bc = W.read(bc_path)[..., :3].astype(np.float64)
    cover, person = uv_cover(zone, model, bc.shape[0])
    bc = W.read(bc_path)[..., :3].astype(np.float64)            # (the FBX import reset the scene)
    nm = W.read(nm_path)[..., :3].astype(np.float64)
    ms = W.read(ms_path).astype(np.float64)
    painted = bc.sum(2) > .02
    if cover is None:
        cover = painted
    # Inside the UVs black is paint (the guards' eyes are pure black), except near a UV island's edge, where the kit's
    # painting stops short of the island: the torn dark seams. Those and everything outside the UVs get filled.
    torn = cover & ~painted & (W.gblur(cover.astype(np.float64), 2) < .97)
    keep = cover & ~torn
    m = keep.astype(np.float64)
    core = keep & painted & (W.gblur(painted.astype(np.float64), 1.5) > .97)   # clean pixels to pick the colours from
    rng = np.random.default_rng(7)
    x = bc[core]
    cloth = kmeans(x[rng.choice(len(x), min(len(x), 60000), replace=False)], CLOTHS)
    ink = keep & ~painted                                       # pure black inside the UVs: boots, eyes
    if ink.sum() > .002 * keep.sum():
        cloth = np.vstack([cloth, [INK] * 3])
    lab = np.full(m.shape, -1, np.int32)
    lab[keep] = assign(bc[keep], cloth)
    if ink.sum() > .002 * keep.sum():
        lab[ink] = len(cloth) - 1
    # A colour found only in thin bands (few pixels inside patches of its own) that also lies between two other
    # colours is their mixed edge (red into white trim): its pixels go to the cloth around them. Every other pixel keeps its colour (eyes and brows are thin
    # lines too, but of the black that fills the bearskins).
    votes = np.stack([W.gblur((lab == i).astype(np.float64), 2.5) for i in range(len(cloth))])
    thin = np.zeros(m.shape, bool)
    for i in range(len(cloth)):
        own = lab == i
        if own.any() and own.sum() < WIDE * keep.sum() and ((votes[i] > .75) & own).sum() < THIN * own.sum() \
                and between(cloth, i) and cloth[i].max() > .25:     # (black boots, eyes: never a mix)
            votes[i] = 0
            thin |= own
    lab = np.where(thin, votes.argmax(0), lab)
    used = np.unique(lab[keep])
    kit = ms[..., 0]
    # the people's kit maps are no use (0.6 on red cloth, all 0 on the drill instructor): their gold is the colour alone
    kit_of = {i: (kit[keep & (lab == i)].mean() if (keep & (lab == i)).any() else 0.) if not person else 1.
              for i in range(len(cloth))}
    kinds_of = {i: kind(cloth[i], kit_of[i]) for i in used}
    flat = np.zeros_like(bc)
    flat[keep] = cloth[lab[keep]]
    cm = m
    lum = lambda a: a @ np.array([.3, .59, .11])
    broad = np.dstack([soft(bc[..., c], cm, 6) - soft(flat[..., c], cm, 6) for c in range(3)])
    fine = np.dstack([bc[..., c] - soft(bc[..., c], cm, 1.2) for c in range(3)])
    fine = lum(fine)[..., None] * np.ones(3)                    # the weave as light and dark, not colour
    col = np.clip(flat + BROAD * broad + FINE * fine, 0, 1) * cm[..., None]
    col = bleed(col, cm)
    kinds = np.array([kind(c, kit_of[i]) for i, c in enumerate(cloth)])
    cloth_used = ', '.join('#%02x%02x%02x %s' % (*(np.clip(cloth[i], 0, 1) * 255).astype(int),
                                                  'gold' if kinds_of[i][0] > 0 else '%.2f' % kinds_of[i][1]) for i in used)
    msk = np.zeros(m.shape + (2,))
    msk[keep] = kinds[lab[keep]]
    if not person:
        # a prop's gold colour also paints the drum's chevrons: metal only where the kit's map says metal there too
        plain = keep & (msk[..., 0] > 0) & (W.gblur(kit, 2) < GOLD_KIT)
        msk[plain] = (0., .3)
    msk = bleed(msk, cm)
    msk = np.dstack([W.gblur(msk[..., c], .8) for c in range(2)])
    nmb = bleed(nm, m)
    one = np.ones(m.shape)
    dst = os.path.join(MODELS, zone, model, model)
    put(dst + SUFFIX[0], np.dstack([col, one]))
    put(dst + SUFFIX[1], np.dstack([nmb, one]))
    put(dst + SUFFIX[2], np.dstack([msk[..., 0], msk[..., 0], msk[..., 0], msk[..., 1]]))
    for s, linear, normal in ((SUFFIX[1], True, True), (SUFFIX[2], True, False)):
        meta = dst + s + '.meta'
        t = open(meta, encoding='utf-8', newline='').read()
        t2 = t.replace('    sRGBTexture: 1', '    sRGBTexture: 0')
        if normal:
            t2 = t2.replace('\n  textureType: 0', '\n  textureType: 1')
        if t2 != t:
            open(meta, 'w', encoding='utf-8', newline='').write(t2)
    print('[people_cloth] %s/%s: %d of %d colours kept: %s; metallic before %.2f; UV %.0f%%, torn seams %.1f%%' % (
        zone, model, len(used), len(cloth), cloth_used, ms[..., 0][core].mean(), 100 * cover.mean(), 100 * torn.mean()))


def main():
    only = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    for zone, model in sets():
        if not only or model in only:
            dress(zone, model)


if __name__ == '__main__':
    main()

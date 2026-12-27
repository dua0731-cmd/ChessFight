"""The pictures left for the user: each asset sheet over its cells (sheet | model), each exact concept beside the map.

    blender -b --factory-startup --python jw_final.py        -> stills/final/*.png  (needs stills/cells, stills/map)
"""
import glob, os, shutil
import bpy
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
ART = os.path.join(HERE, "..", "..", "..", "Docs", "PawnRush", "ConceptArt")
OUT = os.path.join(HERE, "stills", "final")
os.makedirs(OUT, exist_ok=True)


def load(f, width=None, trim=False):
    im = bpy.data.images.load(os.path.abspath(f))
    im.alpha_mode = "CHANNEL_PACKED"
    w, h = im.size
    if width:
        im.scale(width, round(h * width / w))
        w, h = im.size
    p = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(p)
    p = p.reshape(h, w, 4)[::-1, :, :3].copy()
    bpy.data.images.remove(im)
    if trim:
        r = np.where((p.min(2) < .9).any(1))[0]
        p = p[max(0, r[0] - 20):r[-1] + 20]
    return p


def save(name, p):
    h, w = p.shape[:2]
    a = np.ones((h, w, 4), np.float32)
    a[..., :3] = p[::-1]
    o = bpy.data.images.new("o", w, h)
    o.pixels.foreach_set(a.ravel())
    o.filepath_raw = os.path.join(OUT, name)
    o.file_format = "PNG"
    o.save()
    bpy.data.images.remove(o)


W, G = 2400, 12
for q in range(1, 7):
    top = load(glob.glob(os.path.join(ART, "RoyalJewelWorkshopAssets", "AssetRefs", "JW_A0%d_*.png" % q))[0], W, True)
    rows, line = [top], []
    for f in sorted(glob.glob(os.path.join(HERE, "stills", "cells", "a0%d_[0-9]_cmp.png" % q))) + [None]:
        x = None
        if f:                                              # every pair as tall as the next, as many as fit in a row
            im = bpy.data.images.load(f)
            w, h = im.size
            bpy.data.images.remove(im)
            x = load(f, min(W, round(w * 620 / h)))
        if line and (x is None or sum(c.shape[1] + 3 * G for c in line) + x.shape[1] > W):
            r, at = np.ones((max(c.shape[0] for c in line), W, 3), np.float32), 0
            for c in line:
                r[:c.shape[0], at:at + c.shape[1]] = c
                at += c.shape[1] + 3 * G
            rows += [np.full((4, W, 3), .55, np.float32), r]
            line = []
        line.append(x)
    save("sheet_A0%d.png" % q, np.concatenate(rows))
rows = []                                                       # the ornaments large: sheet | model
for f in sorted(glob.glob(os.path.join(HERE, "stills", "cells", "a0[12]d_[0-9]_cmp.png"))):
    p = load(f, 1200)
    h = max(620, p.shape[0])
    r = np.ones((h, 1200, 3), np.float32)
    r[:p.shape[0]] = p
    rows.append(r)
line = []
for a in range(0, len(rows), 2):
    pr = rows[a:a + 2] + [np.ones_like(rows[a])] * (2 - len(rows[a:a + 2]))
    h = max(x.shape[0] for x in pr)
    line.append(np.concatenate([np.concatenate([x, np.ones((h - x.shape[0], 1200, 3), np.float32)]) for x in pr], 1))
    line.append(np.full((4, 2400, 3), .55, np.float32))
save("sheet_ornaments.png", np.concatenate(line))
for f in sorted(glob.glob(os.path.join(ART, "RoyalJewelWorkshopConcept", "Exact", "JWX_0*.png"))):
    n = os.path.basename(f)[4:6]
    a, b = load(f, 1200), load(os.path.join(HERE, "stills", "map", "jwx%s.png" % n), 1200)
    h = min(a.shape[0], b.shape[0])
    save("concept_JWX_%s.png" % n, np.concatenate([a[:h], np.ones((h, G, 3), np.float32), b[:h]], 1))
for i, n in enumerate("start yard claws jwx01 saws jwx02 hall_south hall_north jwx03 arms mirror polish east_wall jwx04 crown sky".split(), 1):
    shutil.copyfile(os.path.join(HERE, "stills", "map", n + ".png"), os.path.join(OUT, "map_%02d_%s.png" % (i, n)))
print("FINAL", len(os.listdir(OUT)))

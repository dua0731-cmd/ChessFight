"""R1080 (12-17): a Codex A-pose picture made bigger for Tripo - the figure cropped to fill the frame (a 5 % white margin,
square) and scaled to SIZE px. The user re-makes the royal guard in Tripo from these.

    blender -b --factory-startup --python enlarge_refs.py -- <out folder> <picture.png> [...]
"""
import os
import sys

import bpy
import numpy as np

SIZE, MARGIN = 2048, 0.05
a = sys.argv[sys.argv.index('--') + 1:]
out = a[0]
for src in a[1:]:
    im = bpy.data.images.load(src)
    w, h = im.size
    p = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)
    ink = p[:, :, :3].min(axis=2) < 0.93
    ys, xs = np.nonzero(ink)
    y0, y1, x0, x1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
    side = int(max(y1 - y0, x1 - x0) * (1 + 2 * MARGIN))
    cy, cx = (y0 + y1) // 2, (x0 + x1) // 2
    sq = np.ones((side, side, 4), dtype=np.float32)
    sy0, sx0 = cy - side // 2, cx - side // 2
    for yy in range(side):                                   # copy what lies inside the picture, white elsewhere
        sy = sy0 + yy
        if 0 <= sy < h:
            lo, hi = max(0, sx0), min(w, sx0 + side)
            sq[yy, lo - sx0:hi - sx0] = p[sy, lo:hi]
    o = bpy.data.images.new('o', side, side, alpha=True)
    o.pixels = sq.ravel()
    o.scale(SIZE, SIZE)
    o.filepath_raw = os.path.join(out, os.path.basename(src).replace('.png', '_big.png'))
    o.file_format = 'PNG'
    o.save()
    print('BIG', o.filepath_raw, 'crop', side)
    bpy.data.images.remove(o)
    bpy.data.images.remove(im)

# blender -b --python tools/crop.py -- <Piece> x0 x1 y0 y1 scale out.png : a piece of the sheet enlarged (pixels from the top)
import sys, os, bpy
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sheetlib import *
a = sys.argv[sys.argv.index("--") + 1:]; im = load(os.path.join(HERE, SHEET[a[0]])); h = im.shape[0]
if a[1] == "hilt":                                         # the lowest 47 % of the sword, x2
    S = Sheet(a[0]); y1 = h - S.rb + 10; y0 = int(h - S.rb - S.sc * .47); c = np.nonzero((im[h - y1:h - y0].min(2) < .86).any(0))[0]; x0, x1 = max(c.min() - 6, 0), min(c.max() + 7, im.shape[1]); s = 2; a = a[:2] + [0] * 4 + a[2:]
    print("SHEET", a[0], im.shape[1], h, "x0 x1", x0, x1, "rows", y0, y1, "foot", h - S.rb, "tip", h - S.rt)
else: x0, x1, y0, y1, s = map(int, a[1:6])
q = np.kron(im[h - y1:h - y0, x0:x1], np.ones((s, s, 1), np.float32)); g = q[::1].copy()
for x in range((x0 // 50 + 1) * 50, x1, 50): g[:, (x - x0) * s] = (1, 0, 0)
for y in range((y0 // 50 + 1) * 50, y1, 50): g[(y1 - y) * s] = (1, 0, 0)
o = bpy.data.images.new("c", g.shape[1], g.shape[0]); o.pixels[:] = np.dstack([g, np.ones(g.shape[:2])]).astype(np.float32).ravel(); o.filepath_raw = a[6]; o.file_format = 'PNG'; o.save()

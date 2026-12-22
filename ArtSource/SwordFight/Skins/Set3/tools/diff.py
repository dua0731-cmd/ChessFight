# blender -b --python tools/diff.py -- out.png <Pieces>: where the front of the model differs from the sheet (check/hilt.png
# above check/blade.png): red = the model is too bright, blue = too dark, green = the colour is off; white = the same
import bpy, sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sheetlib import *
a_ = sys.argv[sys.argv.index("--") + 1:]; cols = []
for P in a_[1:]:
    parts = []
    for v in ("hilt", "blade"):
        im = load(os.path.join(HERE, P, "check", v + ".png"))[::-1]; w = im.shape[1] // 2; b3 = lambda q: np.dstack([blur(q[..., i], 2) for i in range(3)]); a, b = b3(im[:, :w]), b3(im[:, w:2 * w])
        d = b.mean(2) - a.mean(2); hue = np.abs((b - b.mean(2, keepdims=True)) - (a - a.mean(2, keepdims=True))).max(2); g = np.ones(a.shape, np.float32); r = np.clip(d / .3, 0, 1); u = np.clip(-d / .3, 0, 1); h_ = np.clip((hue - .03) / .15, 0, 1)
        g[..., 1] -= np.maximum(r, u); g[..., 2] -= r; g[..., 0] -= u; g[..., 0] -= h_ * (1 - np.maximum(r, u)); g[..., 2] -= h_ * (1 - np.maximum(r, u)); g = np.clip(g, 0, 1); n = 2 if v == "hilt" else 2; g = g[:g.shape[0] // n * n, :g.shape[1] // n * n].reshape(g.shape[0] // n, n, g.shape[1] // n, n, 3).mean((1, 3)); parts.append(g)
    W = max(p.shape[1] for p in parts); cols.append(np.concatenate([np.pad(p, ((0, 6), (0, W + 8 - p.shape[1]), (0, 0)), constant_values=.8) for p in parts]))
o = np.concatenate(cols, 1); h, w = o.shape[:2]; q = bpy.data.images.new("d", w, h); q.pixels[:] = np.dstack([o, np.ones((h, w))])[::-1].astype(np.float32).ravel(); q.filepath_raw = a_[0]; q.file_format = 'PNG'; q.save(); print("DIFFMAP", w, h)

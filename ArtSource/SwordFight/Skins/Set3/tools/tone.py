# blender-python tools/tone.py <Piece>: how bright the silver of check/<view>.png is beside the sheet (pixel by pixel)
import bpy, sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sheetlib import *
for P in sys.argv[sys.argv.index("--") + 1:]:
    for v in ("hilt", "blade"):
        im = load(os.path.join(HERE, P, "check", v + ".png")); w = im.shape[1] // 2; a, b = im[:, :w], im[:, w:2 * w]; L, M = blur(a.mean(2), 4), blur(b.mean(2), 4); sat = a.max(2) - a.min(2)
        o = []
        for lo, hi in ((.05, .2), (.2, .35), (.35, .5), (.5, .65), (.65, .8), (.8, .9), (.9, .96)):
            q = (sat < .06) & (L > lo) & (L < hi) & (M < .97); o.append(f"{lo:.2f}-{hi:.2f}: {np.median(M[q]):.2f}" if q.sum() > 200 else "-")
        ink = (a.min(2) < .9) & (b.min(2) < .97); d = np.abs(blur(a, 2) - blur(b, 2)).mean(2) if a.ndim == 2 else np.abs(np.dstack([blur(a[..., i], 2) - blur(b[..., i], 2) for i in range(3)])).mean(2)
        print("DIFF", P, v, f"mean {d[ink].mean():.3f}  over .15: {100 * (d[ink] > .15).mean():.1f}%")
        q = sat > .15; print("TONE", P, v, "silver", " | ".join(o), "| shell sheet", np.round(a[q].mean(0), 2), "model", np.round(b[q].mean(0), 2))

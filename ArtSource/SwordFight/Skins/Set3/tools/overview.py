"""check/overview.png: for every piece its sheet and the painted model side by side.  blender -b --python tools/overview.py"""
import bpy, numpy as np
R = __file__.replace("\\", "/").rsplit("/tools/", 1)[0]; cols = []
for P in ("King", "Queen", "Rook", "Bishop", "Knight"):
    im = bpy.data.images.load(f"{R}/{P}/check/full.png"); w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); a = a.reshape(h, w, 4)[::-1]
    x = np.nonzero((a[..., :3].min(2) < .8).any(0))[0]; g = np.nonzero(np.diff(x) > 8)[0]; s0, s1 = [0, *(g + 1)], [*g, len(x) - 1]        # sheet | model front | side view (left out)
    for k in (0, 1): cols.append(a[:, max(x[s0[k]] - 14, 0):x[s1[k]] + 14])
    cols.append(np.ones((h, 26, 4), np.float32))
o = np.concatenate(cols[:-1], 1); h, w = o.shape[:2]; g = bpy.data.images.new("o", w, h, alpha=True); g.pixels.foreach_set(np.ascontiguousarray(o[::-1]).ravel()); g.filepath_raw = f"{R}/overview.png"; g.file_format = "PNG"; g.save(); print("OVERVIEW", w, h)

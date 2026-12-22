"""one picture of the five blade tips, sheet beside model, cut from check/blade.png: python tips.py out.png (Blender's python has no PIL: run with blender -b --python)"""
import bpy, sys, numpy as np
out = sys.argv[-1]; rows = []
for P in ("King", "Queen", "Rook", "Bishop"):
    im = bpy.data.images.load(f"//../{P}/check/blade.png" if bpy.data.filepath else __file__.replace("\\", "/").rsplit("/tools/", 1)[0] + f"/{P}/check/blade.png")
    w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); a = a.reshape(h, w, 4)[::-1]
    c = a[:110]; hw = w // 2
    for k in (0, 1):
        q = c[:, k * hw + hw // 2 - 60: k * hw + hw // 2 + 60]; q = np.pad(q, ((0, 0), (0, 120 - q.shape[1]), (0, 0)), constant_values=1); rows.append(np.kron(q, np.ones((3, 3, 1), np.float32)))
a = np.concatenate([np.concatenate(rows[:4], 1), np.concatenate(rows[4:], 1)], 0); h, w = a.shape[:2]
o = bpy.data.images.new("o", w, h, alpha=True); o.pixels.foreach_set(a[::-1].ravel()); o.filepath_raw = out; o.file_format = "PNG"; o.save()

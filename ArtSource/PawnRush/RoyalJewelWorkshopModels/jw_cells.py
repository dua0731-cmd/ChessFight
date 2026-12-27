"""One picture per sheet cell: the sheet's drawing | the model, from the same side (stills/cells/<sheet>_<n>_cmp.png).

    blender -b --factory-startup --python jw_cells.py -- a01 [1,2,...] [size]
"""
import importlib, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import jw_kit as k
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
name = args[0]
only = [int(v) for v in args[1].split(",")] if len(args) > 1 and args[1] != "all" else None
size = int(args[2]) if len(args) > 2 else 760
mod = importlib.import_module("jw_" + name[:3])
CELLS = mod.DETAILS if name.endswith("d") else mod.CELLS      # a01d: the ornaments alone, large
out = os.path.join(k.STILLS, "cells")
os.makedirs(out, exist_ok=True)

for o in list(bpy.data.objects):
    bpy.data.objects.remove(o)
sc, cam = k.still_setup(size, size, 85)
k.neutral_light(sc)
try:
    sc.eevee.taa_render_samples = 24
except AttributeError:
    pass
sc.eevee.use_raytracing = False
for i, (label, box, build, view) in enumerate(CELLS, 1):
    if only and i not in only:
        continue
    b = k.B()
    build(b)
    ob = b.object("%s_%d" % (name, i))
    k.preview_materials()
    ref = k.crop(k.sheet(name[:3].upper()), box, os.path.join(out, "%s_%d_ref.png" % (name, i)))
    w, h = box[2] - box[0], box[3] - box[1]
    s = size / max(w, h)
    sc.render.resolution_x, sc.render.resolution_y = int(w * s), int(h * s)
    pts = [Vector(c) for c in ob.bound_box]
    mid = sum(pts, Vector()) / 8
    k.aim(cam, mid, view[0], view[1], 60)
    bpy.context.view_layer.update()
    # fit: the drawing fills its crop; so does the model
    inv = cam.matrix_world.inverted()
    pr = [inv @ v.co for v in ob.data.vertices]
    xs, ys = [p.x / -p.z for p in pr], [p.y / -p.z for p in pr]
    cam.data.lens_unit = "MILLIMETERS"
    aspect = w / h
    cam.data.sensor_width = 36
    cam.data.sensor_fit = "HORIZONTAL"
    half = max((max(xs) - min(xs)) / 2, (max(ys) - min(ys)) / 2 * aspect) * 1.06
    cam.data.lens = 18 / half
    cx, cy = (max(xs) + min(xs)) / 2, (max(ys) + min(ys)) / 2
    cam.data.shift_x = cx / (2 * half)
    cam.data.shift_y = cy / (2 * half)
    png = os.path.join(out, "%s_%d.png" % (name, i))
    sc.render.filepath = png
    bpy.ops.render.render(write_still=True)
    k.compare(ref, png, os.path.join(out, "%s_%d_cmp.png" % (name, i)), 620)
    print("CELL", name, i, label, "tris", k.tri_count(ob.data))
    bpy.data.objects.remove(ob)

# the sheet's row in one strip
import numpy as np
rows = []
for i in range(1, len(CELLS) + 1):
    p = os.path.join(out, "%s_%d_cmp.png" % (name, i))
    if os.path.exists(p):
        rows.append(k._pg._img(p)[::-1][::2, ::2])
if rows:
    W = max(r.shape[1] for r in rows)
    lines, cur, cw = [], [], 0
    for r in rows:
        if cur and cw + r.shape[1] > 1900:
            lines.append(cur); cur, cw = [], 0
        cur.append(r); cw += r.shape[1] + 16
    lines.append(cur)
    W = max(sum(r.shape[1] + 16 for r in l) for l in lines)
    H = sum(max(r.shape[0] for r in l) + 16 for l in lines)
    c = np.ones((H, W, 4), np.float32)
    y = 0
    for l in lines:
        x = 0
        for r in l:
            c[y:y + r.shape[0], x:x + r.shape[1]] = r
            x += r.shape[1] + 16
        y += max(r.shape[0] for r in l) + 16
    o = bpy.data.images.new("strip", W, H)
    o.pixels.foreach_set(np.ascontiguousarray(c[::-1]).ravel())
    o.filepath_raw = os.path.join(out, "%s_all.png" % name)
    o.file_format = "PNG"
    o.save()

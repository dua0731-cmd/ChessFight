"""The sheet's drawing | the model as compared with it | the same lightened (R1123, 12-22): stills/final/light_<sheet>.png.

    blender -b --factory-startup --python jw_light_cells.py -- a02 1,3,8
Each cell is built twice, with all its sides and with the share its mesh has in jw_light.json (PART; the rest .65, ONE_OFF).
"""
import importlib, json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import numpy as np
import jw_kit as k
from mathutils import Vector

PART = {("a02", 3): "rail 43", ("a02", 4): "stand scroll", ("a02", 6): "crown cushion",
        ("a01d", 1): "claw wall bracket", ("a01d", 2): "half column", ("a02d", 1): "stand scroll", ("a02d", 2): "loft capital", ("a03", 1): "sieve", ("a03", 3): "claw hub", ("a03", 6): "rail 43", ("a04", 1): "saw cart", ("a04", 4): "grindstone against",
        ("a04", 8): "saw housing", ("a05", 1): "light 1 stand", ("a05", 2): "end hoop", ("a05", 3): "mirror", ("a05", 4): "prism stand", ("a05", 7): "arm",
        ("a06", 1): "display case", ("a06", 4): "tumbling barrel", ("a06", 5): "balance"}
LIGHT = json.load(open(os.path.join(k.HERE, "jw_light.json")))

args = sys.argv[sys.argv.index("--") + 1:]
name = args[0]
only = [int(v) for v in args[1].split(",")] if len(args) > 1 and args[1] != "all" else None
size = 620
mod = importlib.import_module("jw_" + name[:3])
CELLS = mod.DETAILS if name.endswith("d") else mod.CELLS      # a01d: the ornaments alone, large
out = os.path.join(k.STILLS, "light_cells")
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
rows = []
for i, (label, box, build, view) in enumerate(CELLS, 1):
  if only and i not in only:
    continue
  pair = []
  for step in ("full", "light"):
    b = k.B()
    b_d = 1.0 if step == "full" else LIGHT.get(PART.get((name, i)), {"near": [1.0 if (name, i) in PART else .65]})["near"][0]
    k.DETAIL = b_d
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
    png = os.path.join(out, "%s_%d_%s.png" % (name, i, step))
    sc.render.filepath = png
    bpy.ops.render.render(write_still=True)
    pair.append(png)
    tri = k.tri_count(ob.data)
    print("CELL", name, i, label, step, b_d, "tris", k.tri_count(ob.data))
    bpy.data.objects.remove(ob)
  a = [k._pg._img(ref)] + [k._pg._img(p) for p in pair]
  H = max(q.shape[0] for q in a)
  row = np.ones((H, sum(q.shape[1] for q in a) + 24, 4), np.float32)
  x = 0
  for q in a:
      row[:q.shape[0], x:x + q.shape[1]] = q
      x += q.shape[1] + 12
  rows.append(row)
W = max(r.shape[1] for r in rows)
c = np.ones((sum(r.shape[0] + 16 for r in rows), W, 4), np.float32)
y = 0
for r in rows[::-1]:
    c[y:y + r.shape[0], :r.shape[1]] = r
    y += r.shape[0] + 16
o = bpy.data.images.new("strip", W, c.shape[0])
o.pixels.foreach_set(c.ravel())
o.filepath_raw = os.path.join(k.STILLS, "final", "light_%s.png" % name)
o.file_format = "PNG"
o.save()

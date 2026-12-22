# Sword skins Set2: the first step of the part -> material map. For every Tripo part, the colour the concept sheets
# draw where that part is seen (front sheet for what faces the front camera, back sheet for the back), plus
# orthographic renders with one random colour per part and the label positions, for labelling in PowerShell
# (tools/label_parts.ps1), and a render with every part painted its measured sheet colour, to check the map at a glance.
# Run: blender -b --python tools/part_map.py -- <fbx> <sheet front png> <sheet back png> <out dir>
# Out: parts.tsv, labels_<view>.tsv, random_<view>.png, sheetcol_<view>.png (views: front, back, hilt_front, hilt_back).
# Model frame (Tripo FBX after import): z 0 pommel .. 1 tip, x width, y thickness; the front camera sits on -y.
import bpy, sys, os, math, mathutils, random
import numpy as np
from mathutils.bvhtree import BVHTree
args = sys.argv[sys.argv.index("--") + 1:]
FBX, SF, SB, OUT = args[:4]
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=FBX)
for o in [o for o in bpy.data.objects if o.type == 'MESH']:
    mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw
for o in [o for o in bpy.data.objects if o.type != 'MESH']: bpy.data.objects.remove(o)
meshes = sorted([o for o in bpy.data.objects if o.type == 'MESH'], key=lambda o: int(o.name.split("_")[-1].split(".")[0]) if o.name.split("_")[-1].split(".")[0].isdigit() else 9999)
for o in meshes:
    o.data.transform(o.matrix_world); o.matrix_world = mathutils.Matrix()
def key(o): return o.name.replace("tripo_part_", "")

# All triangles in one BVH, for the visibility test.
VS, TS, owner = [], [], []
off = 0
for pi, o in enumerate(meshes):
    me = o.data; me.calc_loop_triangles()
    V = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", V); V = V.reshape(-1, 3)
    T = np.empty(len(me.loop_triangles) * 3, np.int64); me.loop_triangles.foreach_get("vertices", T); T = T.reshape(-1, 3)
    VS.append(V); TS.append(T + off); off += len(V)
allV = np.vstack(VS); allT = np.vstack(TS)
bvh = BVHTree.FromPolygons(allV.tolist(), allT.tolist(), all_triangles=True)
lo3, hi3 = allV.min(axis=0), allV.max(axis=0)
print("MODEL bounds", lo3.round(4), hi3.round(4))

def sheet(path):
    im = bpy.data.images.load(path); w, h = im.size
    px = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)[..., :3]; bpy.data.images.remove(im)
    m = px.min(axis=2) < 0.93; ys = np.nonzero(m.any(axis=1))[0]; xs = np.nonzero(m.any(axis=0))[0]
    return dict(px=px, rb=int(ys.min()), rt=int(ys.max()), cl=int(xs.min()), cr=int(xs.max()), w=w, h=h)
SH = {"front": sheet(SF), "back": sheet(SB)}
for n, s in SH.items():
    print(f"SHEET {n} {s['w']}x{s['h']} rows {s['rb']}..{s['rt']} cols {s['cl']}..{s['cr']}")

def to_sheet(s, x, z, flip):
    """Model (x, z) -> sheet pixel (col, row from bottom). Height by the silhouette's rows, width by its columns."""
    zs = s["rb"] + z * (s["rt"] - s["rb"])
    u = (x - lo3[0]) / (hi3[0] - lo3[0])
    if flip: u = 1.0 - u
    xs = s["cl"] + u * (s["cr"] - s["cl"])
    return xs, zs

kx = ((hi3[0] - lo3[0]) / (hi3[2] - lo3[2])) / ((SH["front"]["cr"] - SH["front"]["cl"]) / (SH["front"]["rt"] - SH["front"]["rb"]))
print(f"WIDTH model/sheet (per height) {kx:.3f}")

def hexs(c): c = np.clip(np.asarray(c), 0, 1); return "#%02x%02x%02x" % tuple(int(round(v * 255)) for v in c)
rng = np.random.default_rng(7)
rows = []; part_col = {}
for pi, o in enumerate(meshes):
    me = o.data
    V = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", V); V = V.reshape(-1, 3)
    N = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("normal", N); N = N.reshape(-1, 3)
    rec = dict(k=key(o), faces=len(me.polygons), z0=V[:, 2].min(), z1=V[:, 2].max(), x0=V[:, 0].min(), x1=V[:, 0].max(),
               y0=V[:, 1].min(), y1=V[:, 1].max())
    for view, sgn, flip in (("front", -1.0, False), ("back", 1.0, True)):
        cand = np.nonzero(N[:, 1] * sgn > 0.25)[0]
        if len(cand) > 700: cand = rng.choice(cand, 700, replace=False)
        d = mathutils.Vector((0, sgn, 0)); cols = []; pts = []
        for i in cand:
            p = mathutils.Vector(V[i]) + d * 2e-4 + mathutils.Vector(N[i]) * 1e-4
            if bvh.ray_cast(p, d, 5.0)[0] is not None: continue
            xs, zs = to_sheet(SH[view], V[i, 0], V[i, 2], flip)
            r, c = int(round(zs)), int(round(xs)); s = SH[view]
            if 0 <= r < s["h"] and 0 <= c < s["w"]:
                cols.append(s["px"][r, c]); pts.append(V[i])
        rec[view + "_vis"] = len(cols) / max(1, len(cand))
        rec[view + "_n"] = len(cols)
        if len(cols) >= 5:
            C = np.array(cols); med = np.median(C, axis=0)
            rec[view + "_col"] = hexs(med); rec[view + "_spread"] = float(np.median(np.abs(C - med).sum(axis=1)))
            # two-colour split (2-means on brightness + hue), reported when the halves differ
            c1, c2 = C[np.argmin(C.sum(1))], C[np.argmax(C.sum(1))]
            for _ in range(8):
                a = ((C - c1) ** 2).sum(1) < ((C - c2) ** 2).sum(1)
                if a.all() or (~a).all(): break
                c1, c2 = C[a].mean(0), C[~a].mean(0)
            frac = a.mean()
            rec[view + "_split"] = f"{hexs(c1)} {frac:.0%} / {hexs(c2)} {1 - frac:.0%}" if np.abs(c1 - c2).sum() > 0.35 and 0.12 < frac < 0.88 else ""
            if view == "front" or o.name not in part_col: part_col[o.name] = med
        else:
            rec[view + "_col"] = ""; rec[view + "_spread"] = 0.0; rec[view + "_split"] = ""
    rows.append(rec)
    print("PART", rec["k"], rec["faces"], rec.get("front_col"), rec.get("back_col"))
hdr = ["part", "faces", "z0", "z1", "x0", "x1", "y0", "y1", "front_vis", "front_col", "front_spread", "front_split",
       "back_vis", "back_col", "back_spread", "back_split"]
with open(os.path.join(OUT, "parts.tsv"), "w", encoding="utf-8") as f:
    f.write("\t".join(hdr) + "\n")
    for r in sorted(rows, key=lambda r: (-r["z1"], r["k"])):
        f.write("\t".join([r["k"], str(r["faces"])] + [f"{r[k]:.4f}" for k in ("z0", "z1", "x0", "x1", "y0", "y1")] +
                [f"{r['front_vis']:.2f}", r["front_col"], f"{r['front_spread']:.2f}", r["front_split"],
                 f"{r['back_vis']:.2f}", r["back_col"], f"{r['back_spread']:.2f}", r["back_split"]]) + "\n")

# ---- renders ----------------------------------------------------------------------------------------------------
sc = bpy.context.scene
try: sc.render.engine = 'BLENDER_WORKBENCH'
except TypeError as e: print(e)
sh = sc.display.shading; sh.light = 'FLAT'
sc.display_settings.display_device = 'sRGB'; sc.view_settings.view_transform = 'Standard'
sc.render.film_transparent = False
cam_data = bpy.data.cameras.new("cam"); cam_data.type = 'ORTHO'; cam_data.clip_end = 20
cam = bpy.data.objects.new("cam", cam_data); sc.collection.objects.link(cam); sc.camera = cam
random.seed(3)
for o in meshes:
    h = random.random(); s_ = 0.45 + 0.4 * random.random(); v = 0.55 + 0.4 * random.random()
    import colorsys; o["rc"] = colorsys.hsv_to_rgb(h, s_, v)
# framings: (name, view, z range)
hz = 0.0, 0.5
FR = [("front", "front", (lo3[2], hi3[2]), (700, 1400)), ("back", "back", (lo3[2], hi3[2]), (700, 1400)),
      ("hilt_front", "front", hz, (1400, 1400)), ("hilt_back", "back", hz, (1400, 1400))]
sxy = (hi3[0] - lo3[0])
for name, view, (za, zb), (W, H) in FR:
    sc.render.resolution_x, sc.render.resolution_y = W, H
    span_z = (zb - za) * 1.04; span = max(span_z, sxy * 1.04 * H / W)
    cam_data.ortho_scale = span * max(W, H) / H if W > H else span
    zc = (za + zb) / 2; xc = (lo3[0] + hi3[0]) / 2
    sgn = -1.0 if view == "front" else 1.0
    cam.location = (xc, sgn * 3.0, zc)
    look = mathutils.Vector((0, -sgn, 0))
    cam.rotation_euler = look.to_track_quat('-Z', 'Y').to_euler()
    # pixel scale: ortho_scale spans the larger render side
    ppu = max(W, H) / cam_data.ortho_scale
    def px(x, z):
        u = (x - xc) * (1 if view == "front" else -1)
        return W / 2 + u * ppu, H / 2 - (z - zc) * ppu
    with open(os.path.join(OUT, f"labels_{name}.tsv"), "w", encoding="utf-8") as f:
        for o in meshes:
            me = o.data
            V = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", V); V = V.reshape(-1, 3)
            N = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("normal", N); N = N.reshape(-1, 3)
            cand = np.nonzero(N[:, 1] * sgn > 0.25)[0]
            if len(cand) > 300: cand = rng.choice(cand, 300, replace=False)
            d = mathutils.Vector((0, sgn, 0)); vis = []
            for i in cand:
                p = mathutils.Vector(V[i]) + d * 2e-4 + mathutils.Vector(N[i]) * 1e-4
                if bvh.ray_cast(p, d, 5.0)[0] is None: vis.append(V[i])
            if len(vis) < 4: continue
            P = np.array(vis); c = P.mean(0); best = P[np.argmin(((P - c) ** 2).sum(1))]
            X, Y = px(best[0], best[2])
            if 0 <= X < W and 0 <= Y < H: f.write(f"{key(o)}\t{X:.1f}\t{Y:.1f}\t{len(vis)}\n")
    for mode in ("random", "sheetcol"):
        sh.color_type = 'OBJECT'
        for o in meshes:
            c = o["rc"] if mode == "random" else tuple(float(v) for v in part_col.get(o.name, (1, 0, 1)))
            # object colour is linear in Workbench; the sheet colour was read as sRGB values
            if mode == "sheetcol": c = tuple(((v + 0.055) / 1.055) ** 2.4 if v > 0.04045 else v / 12.92 for v in c)
            o.color = (*c, 1)
        sh.light = 'FLAT' if mode == "sheetcol" else 'STUDIO'
        sc.render.filepath = os.path.join(OUT, f"{mode}_{name}.png")
        bpy.ops.render.render(write_still=True)
print("DONE", OUT)

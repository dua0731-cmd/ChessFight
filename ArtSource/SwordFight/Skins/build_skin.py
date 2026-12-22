# Sword skins Set1: the game model of a piece from its painted model (paint_skin.py). The way of Set3/build_skin3.py.
# Run: blender -b --python-exit-code 1 --python build_skin.py -- <King|Queen|Rook|Bishop|Knight>
# Out (<Piece>/Export/): <Name>.fbx + _Albedo.png + _MetalSmooth.png (metal in RGB, smoothness in A) + _Normal.png (tangent
# space, OpenGL Y+), the painted values turned into Unity's Lit by tools/gamecolor.py, 2048, one mesh, one material, standing along +Y like Assets/Resources/SwordFightSwords/<Piece>.fbx; and
# <piece>_skin_game.blend (the low mesh only). tools/to_unity.py puts them into Assets, tools/game_check.py compares them.
# (The builder of the old Tripo models is in git, commit 79d2085fc.)
#
# Fit to the piece's default sword: the blade tip on the default's tip, the lower end of the grip where
# SwordFightPawn.UpdateSwordModel puts the hand on the default. The pommel then hangs lower than the default's, so the skin
# table needs the printed KNOB (hand above the lowest point). Looks only: BladeLength (the rules) is not touched.
import bpy, bmesh, math, mathutils, os, sys, time
import numpy as np
from mathutils.bvhtree import BVHTree
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(HERE, "tools"))
import uvpack, gamecolor
PIECE = sys.argv[sys.argv.index("--") + 1]; L = PIECE.lower(); T0 = time.time()
NAME = {"King": "KingSkin_JadeSeal", "Queen": "QueenSkin_Constellation", "Rook": "RookSkin_FrostCitadel",
        "Bishop": "BishopSkin_StainedGlass", "Knight": "KnightSkin_ForkedLightning"}[PIECE]
OUT = os.path.join(HERE, PIECE, "Export"); os.makedirs(OUT, exist_ok=True)
TEX, SS = 2048, 2
TARGET = int(os.environ.get("TARGET_FACES", "50000"))
# default sword: (lowest y, tip y, knob), the same as in Set3/build_skin3.py
DEFAULT = {"King": (-0.2904, 0.8800, 0.095), "Queen": (-0.3097, 1.016, 0.095), "Rook": (-0.4477, 0.8800, 0.14),
           "Bishop": (-0.1429, 0.9185, 0.095), "Knight": (-0.1804, 0.8800, 0.095)}[PIECE]
# the grip's lower end, height 0 pommel foot .. 1 tip: (foot row - first row of the ring under the grip) / sword rows of the front sheet
GRIP_LOW = {"King": (1503 - 1301) / 1469, "Queen": (1523 - 1312) / 1496, "Rook": (1512 - 1246.5) / 1502,
            "Bishop": (1512 - 1350.5) / 1466, "Knight": (1492 - 1253.5) / 1479}[PIECE]

bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, PIECE, f"{L}_skin_painted.blend"))
sc = bpy.context.scene
high = [o for o in sc.objects if o.type == 'MESH' and not o.hide_render]
for o in high:
    if o.matrix_world != mathutils.Matrix.Identity(4): sys.exit(f"{o.name} is not built in place")
def points(o): a = np.empty(len(o.data.vertices) * 3, np.float32); o.data.vertices.foreach_get("co", a); return a.reshape(-1, 3)
# Two flaws of the painted models, put right here: the walls of the knight's blade and guard were striped (their normals jump
# from one row to the next, and every other row took the side sheet): they get even normals and the walls' own silver; and a
# flake that lay under the bishop's pommel tip goes.
def even_normals(o):
    me = o.data; n = len(me.vertices); e = np.empty(len(me.edges) * 2, np.int32); me.edges.foreach_get("vertices", e); e = e.reshape(-1, 2); a, b = np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]]
    N = np.empty(n * 3, np.float32); me.vertices.foreach_get("normal", N); N = N.reshape(-1, 3).astype(np.float64); side = np.abs(N[:, 1])
    for rounds, lim, near in ((40, .6, .75), (3, 2, .8)):          # along the walls, then a little everywhere; never over a crease
        k = (side[a] < lim) & (side[b] < lim); i, j = a[k], b[k]
        for _ in range(rounds): m = ((N[i] * N[j]).sum(1) > near)[:, None]; t = N.copy(); np.add.at(t, i, N[j] * m); N = t / np.linalg.norm(t, axis=1)[:, None]
    me.normals_split_custom_set_from_vertices(N.astype(np.float32))
if PIECE == "Knight":
    for o in high:
        if o.name.startswith(("Knight_blade", "Knight_guard")):
            d = o.data.attributes["skinw_b"].data; a = np.empty(len(d) * 4, np.float32); d.foreach_get("color", a); a[1::4] = 0; d.foreach_set("color", a); even_normals(o)
for o in high:
    z = points(o)[:, 2]
    if z.min() < -.0004: bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[bm.verts[int(i)] for i in np.nonzero(z < -.0004)[0]], context='VERTS'); bm.to_mesh(o.data); bm.free(); print("FLAKE", o.name, int((z < -.0004).sum()), "points, now from", round(float(points(o)[:, 2].min()), 4))
def tris(me): return sum(len(p.vertices) - 2 for p in me.polygons)
P = np.concatenate([points(o) for o in high]); print("HIGH", PIECE, len(high), "objects", P.min(0).round(4), P.max(0).round(4), flush=True)
g = points(next(o for o in high if o.name == f"{PIECE}_grip")); g = g[(g[:, 2] >= GRIP_LOW + .02) & (g[:, 2] <= GRIP_LOW + .08)]      # the grip alone: the rook's crystals stand out of one side of it
gx, gy = (g[:, 0].min() + g[:, 0].max()) / 2, (g[:, 1].min() + g[:, 1].max()) / 2

# The low mesh: every part copied, joined, decimated; the faces nobody can see (parts run on inside each other) are dropped
# half way, so that the budget and the texture go to what shows.
copies = []
for o in high: c = o.copy(); c.data = o.data.copy(); sc.collection.objects.link(c); copies.append(c)
for o in bpy.data.objects: o.select_set(False)
bpy.context.view_layer.objects.active = copies[0]
for c in copies: c.select_set(True)
bpy.ops.object.join()
low = bpy.context.view_layer.objects.active; low.name = low.data.name = NAME
if low.data.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
for a in [a.name for a in low.data.attributes if not a.is_internal and not a.is_required]:
    if a in low.data.attributes and a not in low.data.uv_layers: low.data.attributes.remove(low.data.attributes[a])
while low.data.uv_layers: low.data.uv_layers.remove(low.data.uv_layers[0])      # else the decimation keeps to the seams of the painted sheets
def decimate(n):
    a = tris(low.data)
    if a > n: mod = low.modifiers.new("dec", 'DECIMATE'); mod.ratio = n / a; bpy.ops.object.modifier_apply(modifier=mod.name)
    print(f"triangles {a} -> {tris(low.data)}  {time.time() - T0:.0f}s", flush=True)
def hidden(me, n=96):
    """faces from which no ray gets away (n directions over the half ball, from the middle and near each corner), as large
    patches without their outer two rings: single faces deep in a crevice left pinholes along the cords and frets"""
    vs = [v.co.copy() for v in me.vertices]; bvh = BVHTree.FromPolygons(vs, [tuple(p.vertices) for p in me.polygons]); k = np.arange(n) + .5; z = 1 - k / n; r = np.sqrt(1 - z * z); f = k * np.pi * (1 + 5 ** .5)
    order = np.random.default_rng(1).permutation(n); ball = [mathutils.Vector(q) for q in np.stack([r * np.cos(f), r * np.sin(f), z], 1)[order]]; out = []
    for p in me.polygons:
        q = p.normal.to_track_quat('Z', 'Y'); c = p.center; at = [c] + [c.lerp(vs[i], .7) for i in p.vertices]; at = [x + p.normal * 2e-5 for x in at]
        if all(bvh.ray_cast(at[i % len(at)], q @ d)[0] is not None for i, d in enumerate(ball)) and all(bvh.ray_cast(x, q @ d)[0] is not None for d in ball[:24] for x in at): out.append(p.index)
    c, _, _, a, b, _ = uvpack.geometry(me); q = np.empty(len(me.loops), np.int32); me.loops.foreach_get("vertex_index", q); q = q.reshape(-1, 3); hid = np.zeros(len(q), bool); hid[out] = True
    for _ in range(2): seen = np.zeros(len(vs), bool); seen[q[~hid]] = True; hid &= ~seen[q].any(1)
    k = hid[a] & hid[b]; g_ = uvpack.groups(len(q), a[k], b[k]); return np.nonzero(hid & (np.bincount(g_)[g_] >= 30))[0].tolist()
decimate(int(TARGET * 2.6))
bm = bmesh.new(); bm.from_mesh(low.data); bmesh.ops.triangulate(bm, faces=bm.faces); bm.to_mesh(low.data); bm.free(); h = hidden(low.data); area = sum(p.area for p in low.data.polygons)
bm = bmesh.new(); bm.from_mesh(low.data); bm.faces.ensure_lookup_table(); gone = [bm.faces[i] for i in h]; print(f"HIDDEN {len(gone)} faces, {100 * sum(f.calc_area() for f in gone) / area:.0f}% of the surface  {time.time() - T0:.0f}s", flush=True)
bmesh.ops.delete(bm, geom=gone, context='FACES'); bm.to_mesh(low.data); bm.free(); decimate(TARGET)
bm = bmesh.new(); bm.from_mesh(low.data); bmesh.ops.triangulate(bm, faces=bm.faces); bmesh.ops.dissolve_degenerate(bm, dist=1e-6, edges=bm.edges); bmesh.ops.triangulate(bm, faces=bm.faces); bm.to_mesh(low.data); bm.free()
low.data.shade_smooth(); low.data.set_sharp_from_angle(angle=math.radians(40))

low.data.materials.clear()                                # first: the packing stretches its islands to the shape of a material's picture
uvpack.unwrap(low)

bake_mat = bpy.data.materials.new(NAME); bake_mat.use_nodes = True; low.data.materials.append(bake_mat)
img_node = bake_mat.node_tree.nodes.new("ShaderNodeTexImage"); bake_mat.node_tree.nodes.active = img_node
for o in bpy.data.objects: o.select_set(False)            # one high object: Blender casts every texel's ray at each selected object in turn
bpy.context.view_layer.objects.active = high[0]
for o in high: o.select_set(True)
bpy.ops.object.join(); high = [bpy.context.view_layer.objects.active]
sc.render.engine = 'CYCLES'; sc.cycles.samples = 2; sc.cycles.use_denoising = False
b_ = sc.render.bake; b_.use_selected_to_active = True; b_.cage_extrusion = 0.0010; b_.max_ray_distance = 0.008; b_.margin = 8 * SS

def principled(m): return next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
def sock(n, ident): return next(x for x in list(n.inputs) + list(n.outputs) if x.identifier == ident)
def new_img(label, noncolor, res):
    img = bpy.data.images.new(f"{NAME}_{label}", res, res, alpha=True, float_buffer=False)
    if noncolor: img.colorspace_settings.name = "Non-Color"
    img_node.image = img; return img
def px(img):
    a = np.empty(img.size[0] * img.size[1] * 4, np.float32); img.pixels.foreach_get(a)
    bpy.data.images.remove(img); return a.reshape(TEX * SS, TEX * SS, 4)

# The material ends in OUT_ALB / OUT_MET / OUT_RGH / OUT_SPC; each pass feeds one of them into Base Color of a surface with no
# metal (the colour bake reads Base Color only then). Third channel of the second pass: the hit + the reflection, 0.5 + level / 2.
mats = {m.name: m for o in high for m in o.data.materials if m}
for m in mats.values():
    nt = m.node_tree; b = principled(m); lv = next(i for i in b.inputs if i.name.startswith("Specular IOR")); lv_from = lv.links[0].from_socket
    for sk in ("Base Color", "Metallic", "Roughness", "Normal"):
        for l in list(b.inputs[sk].links): nt.links.remove(l)
    b.inputs["Metallic"].default_value = 0.0
    n = nt.nodes.new("ShaderNodeMath"); n.operation = 'SUBTRACT'; n.inputs[0].default_value = 1.0; nt.links.new(nt.nodes["OUT_RGH"].outputs[0], n.inputs[1])
    c_ = nt.nodes.new("ShaderNodeCombineColor"); c_.name = "MSC"; h_ = nt.nodes.new("ShaderNodeMath"); h_.operation = 'MULTIPLY_ADD'; h_.inputs[1].default_value = h_.inputs[2].default_value = 0.5
    nt.links.new(lv_from, h_.inputs[0]); nt.links.new(h_.outputs[0], c_.inputs[2]); nt.links.new(nt.nodes["OUT_MET"].outputs[0], c_.inputs[0]); nt.links.new(n.outputs[0], c_.inputs[1])
def feed(label):
    for m in mats.values():
        N = m.node_tree.nodes; m.node_tree.links.new(sock(N["OUT_ALB"], "Result_Color") if label == "Albedo" else N["MSC"].outputs[0], principled(m).inputs["Base Color"])
def select_for_bake():
    for o in bpy.data.objects: o.select_set(False)
    for o in high: o.select_set(True)
    low.select_set(True); bpy.context.view_layer.objects.active = low
def bake(label):
    feed(label); img = new_img(label, label != "Albedo", TEX * SS); select_for_bake()
    bpy.ops.object.bake(type='DIFFUSE', pass_filter={'COLOR'}); print(f"baked {label} {time.time() - T0:.0f}s", flush=True); return px(img)
msc = bake("MSC"); hit = msc[..., 2] >= 0.25
b_.normal_space = 'TANGENT'; b_.normal_r, b_.normal_g, b_.normal_b = 'POS_X', 'POS_Y', 'POS_Z'
img = new_img("NormalBake", True, TEX * SS); select_for_bake()
bpy.ops.object.bake(type='NORMAL'); normal = px(img); print(f"baked Normal {time.time() - T0:.0f}s", flush=True)
# A step of the painted model (glass down to lead, field down to frame) stands upright and does not show from the front; on the
# low mesh it may lie flat, a texel wide, as a line of the wall's colour. What stands that steep on the low mesh is left out, and
# a narrow line of it is filled from both sides (below).
v = normal[..., :3] * 2 - 1; flat = hit & (v[..., 2] > .6 * np.maximum(np.linalg.norm(v, axis=-1), 1e-6)); del v
def cells(a): return a.reshape(TEX, SS, TEX, SS, -1)
some = cells(flat).any((1, 3), keepdims=True); cov = np.where(some, cells(flat), cells(hit)); kw = cov.sum((1, 3)); some = some[:, 0, :, 0, 0]
def down(a): return ((cells(a) * cov).sum((1, 3)) / np.maximum(kw, 1)).astype(np.float32)
msc, normal = down(msc), down(normal); metal, smooth, level = msc[..., :1].copy(), msc[..., 1:2].copy(), np.clip(msc[..., 2:3] * 2 - 1, 0, 1); albedo = down(bake("Albedo"))
v = normal[..., :3] * 2 - 1; v /= np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-6); normal[..., :3] = (v + 1) / 2
near = some.copy()
for _ in range(3): near = near | np.roll(near, 1, 0) | np.roll(near, -1, 0) | np.roll(near, 1, 1) | np.roll(near, -1, 1)
known = (kw[..., 0] > 0) & (some | ~near); print(f"STEEP {((kw[..., 0] > 0) & ~known).sum()} texels filled from their sides, {(known & ~some).sum()} kept")
albedo[..., :3], metal, smooth = gamecolor.lit(albedo[..., :3], metal, smooth, level)

# Texels the rays missed inside the islands, and the margin round them: from their neighbours.
maps = [albedo, metal, smooth, normal]; print(f"COVER {100 * known.mean():.1f}% of the texture")
for _ in range(24):
    k = known.astype(np.float32); R = ((1, 0), (-1, 0), (0, 1), (0, -1)); cnt = sum(np.roll(np.roll(k, dy, 0), dx, 1) for dy, dx in R); new = (~known) & (cnt > 0)
    if not new.any(): break
    for a_ in maps: acc = sum(np.roll(np.roll(a_ * k[..., None], dy, 0), dx, 1) for dy, dx in R); a_[new] = acc[new] / cnt[new][:, None]
    known |= new
mean = albedo[known][:, :3].mean(0)
for a_, flat in ((albedo, (*mean, 1)), (metal, 0), (smooth, .5), (normal, (.5, .5, 1, 1))): a_[~known] = flat
def save(name, arr, noncolor=False):
    img = bpy.data.images.new(name, TEX, TEX, alpha=True)
    if noncolor: img.colorspace_settings.name = 'Non-Color'
    img.pixels.foreach_set(np.ascontiguousarray(arr, np.float32).ravel()); img.filepath_raw = os.path.join(OUT, name + ".png"); img.file_format = 'PNG'; img.save(); return img
albedo[..., 3] = 1; normal[..., 3] = 1
alb_img = save(f"{NAME}_Albedo", albedo); ms_img = save(f"{NAME}_MetalSmooth", np.concatenate([metal, metal, metal, smooth], -1), True); nrm_img = save(f"{NAME}_Normal", normal, True)

# Fit: only now is the low mesh moved. The grip's axis goes on the origin.
lo, tip, knob = DEFAULT; hand = lo + knob; s = (tip - hand) / (P[:, 2].max() - GRIP_LOW)
low.data.transform(mathutils.Matrix.Translation((0, 0, hand)) @ mathutils.Matrix.Scale(s, 4) @ mathutils.Matrix.Translation((-gx, -gy, -GRIP_LOW)))
Q = points(low); KNOB = hand - Q[:, 2].min()
print(f"FIT {PIECE} grip low {GRIP_LOW:.4f} axis ({gx:.4f},{gy:.4f}) scale {s:.4f} height {Q[:, 2].min():.4f}..{Q[:, 2].max():.4f} width {np.ptp(Q[:, 0]):.3f} depth {np.ptp(Q[:, 1]):.3f}")

# Preview material on the low mesh, then export only it.
nt = bake_mat.node_tree; b = principled(bake_mat); K = nt.links.new
img_node.image = alb_img; K(img_node.outputs["Color"], b.inputs["Base Color"])
t2 = nt.nodes.new("ShaderNodeTexImage"); t2.image = ms_img; t2.name = "METALSMOOTH"; K(t2.outputs["Color"], b.inputs["Metallic"])
iv = nt.nodes.new("ShaderNodeMath"); iv.operation = 'SUBTRACT'; iv.inputs[0].default_value = 1.0; K(t2.outputs["Alpha"], iv.inputs[1]); K(iv.outputs[0], b.inputs["Roughness"])
t3 = nt.nodes.new("ShaderNodeTexImage"); t3.image = nrm_img; nm = nt.nodes.new("ShaderNodeNormalMap"); nm.uv_map = "UVMap"; K(t3.outputs["Color"], nm.inputs["Color"]); K(nm.outputs["Normal"], b.inputs["Normal"])
for o in bpy.data.objects: o.select_set(False)
low.select_set(True); bpy.context.view_layer.objects.active = low
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, NAME + ".fbx"), use_selection=True, object_types={'MESH'}, mesh_smooth_type='FACE',
                         path_mode='STRIP', bake_anim=False, bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL')
for o in high: bpy.data.objects.remove(o)
bpy.ops.outliner.orphans_purge(do_recursive=True); bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, PIECE, f"{L}_skin_game.blend"))
print(f"BUILT {NAME} {len(low.data.polygons)} triangles KNOB {KNOB:.4f}  {time.time() - T0:.0f}s")

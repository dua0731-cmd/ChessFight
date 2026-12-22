# Sword skins Set2: game model from the painted parts of 12-22 (paint_sheet2.py), the way of ../Set3/build_skin3.py.
# Run: blender -b --python-exit-code 1 --python build_game2.py -- <King|Queen|Rook|Bishop|Knight>
# Out (<Piece>/Export/): <Name>.fbx + _Albedo.png + _MetalSmooth.png (metal in RGB, smoothness in A) + _Normal.png
# (tangent space, OpenGL Y+), 2048, one mesh, one material, standing along +Y; and <piece>_skin2_game.blend (low mesh only).
# tools/to_unity2.py then writes the game's copy (softer silver, grips the mitten can hold) into Assets/Art/SwordFightSkins.
#
# Fit to the piece's default sword (as Set1 / Set3): blade tip on the default's tip, lower end of the grip at the hand.
# Differences from Set3: a painted sword is 2.4 - 3.9 million triangles, so each part is thinned on its own first, and what
# no ray from outside reaches (ends of rings inside each other) is dropped before the last decimation. build_skin2.py is
# the 12-17 recipe for the old models.
import bpy, bmesh, math, mathutils, mathutils.bvhtree, os, sys, time
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(HERE, "tools"))
import uvpack, ctypes
def mem():
    """memory of this process in GB: now, highest (working set) and highest committed"""
    a = (ctypes.c_size_t * 10)(); k = ctypes.windll.kernel32; k.GetCurrentProcess.restype = ctypes.c_void_p
    k.K32GetProcessMemoryInfo(ctypes.c_void_p(k.GetCurrentProcess()), ctypes.byref(a), 72)      # cb + faults share a[0]; peak WS, WS, ..., pagefile, peak pagefile
    return f"[mem {a[2] / 2 ** 30:.1f} peak {a[1] / 2 ** 30:.1f} committed peak {a[8] / 2 ** 30:.1f} GB]"
bpy.context.preferences.edit.use_global_undo = False      # no undo copies of the big meshes
PIECE = sys.argv[sys.argv.index("--") + 1]; L = PIECE.lower(); T0 = time.time()
NAME = {"King": "KingSkin_WhiteLion", "Queen": "QueenSkin_MorphoWing", "Rook": "RookSkin_PorcelainCitadel",
        "Bishop": "BishopSkin_AmethystMitre", "Knight": "KnightSkin_PegasusWing"}[PIECE]
OUT = os.path.join(HERE, PIECE, "Export"); os.makedirs(OUT, exist_ok=True)
TEX, SS = 2048, 2
TARGET_FACES = int(os.environ.get("TARGET_FACES", "50000"))
# default sword: (lowest y, tip y, knob), as ../Set2/build_skin2.py
DEFAULT = {"King": (-0.2904, 0.8800, 0.095), "Queen": (-0.3097, 1.016, 0.095), "Rook": (-0.4477, 0.8800, 0.14),
           "Bishop": (-0.1429, 0.9185, 0.095), "Knight": (-0.1804, 0.8800, 0.095)}[PIECE]
# the grip's lower end on the painted model (paint_sheet2.py puts it there: HAND in tools/sheetlib.py; checked by GRIP below)
GRIP_LOW = {"King": .128, "Queen": .121, "Rook": .122, "Bishop": .082, "Knight": .136}[PIECE]

bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, PIECE, f"{L}_skin2_painted.blend"))
sc = bpy.context.scene
high = [o for o in sc.objects if o.type == 'MESH' and not o.hide_render]
for o in high:
    if o.matrix_world != mathutils.Matrix.Identity(4): sys.exit(f"{o.name} is not built in place")
def bounds(obs):
    a = [np.empty(len(o.data.vertices) * 3, np.float32) for o in obs]
    for o, b in zip(obs, a): o.data.vertices.foreach_get("co", b)
    return np.concatenate(a).reshape(-1, 3)
P = bounds(high); print("HIGH", mem(), PIECE, len(high), "objects", P.min(0).round(3), P.max(0).round(3), flush=True)

prof = [(z, max((np.ptp(P[(P[:, 2] >= z) & (P[:, 2] < z + .01)][:, k]) if ((P[:, 2] >= z) & (P[:, 2] < z + .01)).any() else 0) for k in (0, 1))) for z in np.arange(GRIP_LOW - .04, GRIP_LOW + .12, .01)]
print("GRIP", PIECE, " ".join(f"{z:.3f}:{w:.3f}" for z, w in prof), flush=True)

# The low mesh: every part copied, thinned, joined, the unseen inside dropped, decimated to the budget.
def tris(me): return sum(len(p.vertices) - 2 for p in me.polygons)
def decimate(o, n):
    k = tris(o.data)
    if k <= n: return
    for x in bpy.data.objects: x.select_set(x == o)
    bpy.context.view_layer.objects.active = o; mod = o.modifiers.new("dec", 'DECIMATE'); mod.ratio = n / k; bpy.ops.object.modifier_apply(modifier=mod.name)
src = sum(len(o.data.polygons) for o in high); copies = []
for o in high:
    c = o.copy(); c.data = o.data.copy(); sc.collection.objects.link(c); copies.append(c)
    if c.data.has_custom_normals: c.data.attributes.remove(c.data.attributes["custom_normal"])
    for a in [a.name for a in c.data.attributes if not a.is_internal and not a.is_required]: c.data.attributes.remove(c.data.attributes[a])
    decimate(c, max(int(len(c.data.polygons) * 360000 / src), 500)); print(f"thinned {o.name} {len(o.data.polygons)} -> {tris(c.data)}  {time.time() - T0:.0f}s", flush=True)
for o in bpy.data.objects: o.select_set(o in copies)
bpy.context.view_layer.objects.active = copies[0]
bpy.ops.object.join(); low = bpy.context.view_layer.objects.active; low.name = low.data.name = NAME
bm = bmesh.new(); bm.from_mesh(low.data); bmesh.ops.triangulate(bm, faces=bm.faces); bm.normal_update(); bm.faces.ensure_lookup_table()
tree = mathutils.bvhtree.BVHTree.FromBMesh(bm); V3 = mathutils.Vector; k_ = np.arange(64) + .5; ph, th = np.arccos(1 - 2 * k_ / 64), np.pi * (1 + 5 ** .5) * k_
dirs = [V3(d) for d in np.stack([np.cos(th) * np.sin(ph), np.sin(th) * np.sin(ph), np.cos(ph)], 1)]
def seen(f):
    n = f.normal; c = f.calc_center_median() + n * 2e-5
    return any(tree.ray_cast(c, d, 2.0)[0] is None for d in dirs if d.dot(n) > .05)
vis = {f.index for f in bm.faces if seen(f)}; keep = {g.index for i in vis for v in bm.faces[i].verts for g in v.link_faces}; n0 = len(bm.faces)
bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.index not in keep], context='FACES'); print(f"inside dropped {n0} -> {len(bm.faces)}  {time.time() - T0:.0f}s", flush=True)
bm.to_mesh(low.data); bm.free(); del tree
decimate(low, TARGET_FACES); print(f"triangles {src} -> {tris(low.data)}  {time.time() - T0:.0f}s", mem(), flush=True)
bm = bmesh.new(); bm.from_mesh(low.data); bmesh.ops.triangulate(bm, faces=bm.faces); bm.to_mesh(low.data); bm.free()
low.data.shade_smooth(); low.data.set_sharp_from_angle(angle=math.radians(40))

# UV: one fresh set, on triangles (the quads the decimation leaves fold over in it: the rook's grip then showed a piece of
# its roof; and Unity would cut them its own way), no texel used twice.
low.data.materials.clear()                                # first: the unwrap stretches its islands to the shape of a material's picture (the tall sheet)
uvpack.unwrap(low, 2)

bake_mat = bpy.data.materials.new(NAME); bake_mat.use_nodes = True; low.data.materials.append(bake_mat)
img_node = bake_mat.node_tree.nodes.new("ShaderNodeTexImage"); bake_mat.node_tree.nodes.active = img_node
# One high object: Blender casts every texel's ray at each selected object in turn (25 of them took 4 minutes a pass).
for o in bpy.data.objects: o.select_set(False)
bpy.context.view_layer.objects.active = high[0]
for o in high: o.select_set(True)
bpy.ops.object.join(); high = [bpy.context.view_layer.objects.active]
sc.render.engine = 'CYCLES'; sc.cycles.samples = 2; sc.cycles.use_denoising = False
b_ = sc.render.bake; b_.use_selected_to_active = True; b_.cage_extrusion = 0.0025; b_.max_ray_distance = 0.010; b_.margin = 8

def principled(m): return next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
def sock(n, ident): return next(x for x in list(n.inputs) + list(n.outputs) if x.identifier == ident)
def new_img(label, noncolor, res):
    img = bpy.data.images.new(f"{NAME}_{label}", res, res, alpha=True, float_buffer=False)
    if noncolor: img.colorspace_settings.name = "Non-Color"
    img_node.image = img; return img
def px(img):
    a = np.empty(img.size[0] * img.size[1] * 4, np.float32); img.pixels.foreach_get(a)
    bpy.data.images.remove(img); return a.reshape(TEX, TEX, 4)
def fine(label, noncolor, **how):
    """SS x SS bakes of the 2048 picture, the UV moved by a part of a texel each time, laid together: the same samples as
    one bake at 4096 in a fraction of its memory (that one took 5 GB)"""
    me = low.data; uv = np.empty(len(me.loops) * 2, np.float32); me.uv_layers[0].uv.foreach_get("vector", uv); uv = uv.reshape(-1, 2); out = np.empty((TEX * SS, TEX * SS, 4), np.float32)
    for j in range(SS):
        for i in range(SS):
            me.uv_layers[0].uv.foreach_set("vector", (uv - (((i + .5) / SS - .5) / TEX, ((j + .5) / SS - .5) / TEX)).astype(np.float32).ravel()); me.update()
            img = new_img(label, noncolor, TEX); select_for_bake(); bpy.ops.object.bake(**how); out[j::SS, i::SS] = px(img)
    me.uv_layers[0].uv.foreach_set("vector", uv.ravel()); me.update(); print(f"baked {label} {time.time() - T0:.0f}s", mem(), flush=True); return out

# Every material ends in OUT_ALB / OUT_MET / OUT_RGH; each pass feeds one of them into Base Color of a surface with no
# metal (the colour bake reads Base Color only then).
mats = {m.name: m for o in high for m in o.data.materials if m}
# The painted material also sets how much a surface that is no metal reflects (lacquer 0.2 - 0.8 %, Unity's Lit always
# 4 %: the black came out grey): baked in the third channel with the hit, 0.5 + level / 2.
for m in mats.values():
    nt = m.node_tree; b = principled(m); lv = next(i for i in b.inputs if i.name.startswith("Specular IOR")); lv_from = lv.links[0].from_socket
    for sk in ("Base Color", "Metallic", "Roughness", "Normal"):
        for l in list(b.inputs[sk].links): nt.links.remove(l)
    b.inputs["Metallic"].default_value = 0.0
    n = nt.nodes.new("ShaderNodeMath"); n.name = "INV"; n.operation = 'SUBTRACT'; n.inputs[0].default_value = 1.0
    nt.links.new(nt.nodes["OUT_RGH"].outputs[0], n.inputs[1])
    c_ = nt.nodes.new("ShaderNodeCombineColor"); c_.name = "MSC"      # metal, smoothness, hit + reflection
    h_ = nt.nodes.new("ShaderNodeMath"); h_.operation = 'MULTIPLY_ADD'; h_.inputs[1].default_value = h_.inputs[2].default_value = 0.5
    nt.links.new(lv_from, h_.inputs[0]); nt.links.new(h_.outputs[0], c_.inputs[2])
    nt.links.new(nt.nodes["OUT_MET"].outputs[0], c_.inputs[0]); nt.links.new(n.outputs[0], c_.inputs[1])
def feed(label):
    for m in mats.values():
        N = m.node_tree.nodes
        s_ = sock(N["OUT_ALB"], "Result_Color") if label == "Albedo" else N["MSC"].outputs[0]
        m.node_tree.links.new(s_, principled(m).inputs["Base Color"])
def select_for_bake():
    for o in bpy.data.objects: o.select_set(False)
    for o in high: o.select_set(True)
    low.select_set(True); bpy.context.view_layer.objects.active = low
def bake(label): feed(label); return fine(label, label != "Albedo", type='DIFFUSE', pass_filter={'COLOR'})
msc = bake("MSC"); cov = (msc[..., 2] >= 0.25).reshape(TEX, SS, TEX, SS, 1); kw = cov.sum((1, 3))
def down(a): return ((a.reshape(TEX, SS, TEX, SS, -1) * cov).sum((1, 3)) / np.maximum(kw, 1)).astype(np.float32)
msc = down(msc); metal, smooth, level = msc[..., :1].copy(), msc[..., 1:2].copy(), np.clip(msc[..., 2:3] * 2 - 1, 0, 1); albedo = down(bake("Albedo"))
# The sheet's highlights are already in the colours, and a surface that should reflect nothing still reflects 4 % in the
# game: enamel and glaze become satin, stones keep a small sparkle.
quiet = np.clip((.10 - level) / .08, 0, 1) * (1 - metal); smooth = smooth * (1 - quiet) + np.minimum(smooth, np.where(smooth > .88, .74, .52)) * quiet
# Lit's metallic workflow (kept: the skills' blade tints multiply the base colour, which only colours a metal's reflection)
# cannot reflect less than 4 % - except a metal, which reflects its base colour. So the lacquer becomes a nearly black
# metal: base colour = its colour + its own small reflection.
lin = np.where(albedo[..., :3] <= .04045, albedo[..., :3] / 12.92, ((albedo[..., :3] + .055) / 1.055) ** 2.4)
D_ = lin * (1 - metal); t_ = np.clip((.5 - level) / .4, 0, 1) * np.clip((.16 - D_.max(-1, keepdims=True)) / .10, 0, 1) * (1 - metal)
lin = lin * (1 - t_) + np.minimum(D_ + .08 * level, 1) * t_; metal = metal * (1 - t_) + .92 * t_
albedo[..., :3] = np.where(lin <= .0031308, lin * 12.92, 1.055 * np.maximum(lin, 1e-9) ** (1 / 2.4) - .055)
b_.normal_space = 'TANGENT'; b_.normal_r, b_.normal_g, b_.normal_b = 'POS_X', 'POS_Y', 'POS_Z'
normal = down(fine("NormalBake", True, type='NORMAL'))
v = normal[..., :3] * 2 - 1; v /= np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-6); normal[..., :3] = (v + 1) / 2

# Texels the rays missed inside the islands, and the margin round them: from their neighbours.
known = kw[..., 0] > 0; maps = [albedo, metal, smooth, normal]
uvs = np.empty(len(low.data.uv_layers[0].uv) * 2, np.float32); low.data.uv_layers[0].uv.foreach_get("vector", uvs)
print(f"COVER {100 * known.mean():.1f}% of the texture")
for _ in range(24):
    k = known.astype(np.float32); R = ((1, 0), (-1, 0), (0, 1), (0, -1))
    cnt = sum(np.roll(np.roll(k, dy, 0), dx, 1) for dy, dx in R); new = (~known) & (cnt > 0)
    if not new.any(): break
    for a_ in maps:
        acc = sum(np.roll(np.roll(a_ * k[..., None], dy, 0), dx, 1) for dy, dx in R); a_[new] = acc[new] / cnt[new][:, None]
    known |= new
for a_, flat in ((albedo, (.03, .03, .035, 1)), (metal, 0), (smooth, .5), (normal, (.5, .5, 1, 1))): a_[~known] = flat

def save(name, arr, noncolor=False):
    img = bpy.data.images.new(name, TEX, TEX, alpha=True)
    if noncolor: img.colorspace_settings.name = 'Non-Color'
    img.pixels.foreach_set(np.ascontiguousarray(arr, np.float32).ravel()); img.filepath_raw = os.path.join(OUT, name + ".png"); img.file_format = 'PNG'; img.save(); return img
albedo[..., 3] = 1; normal[..., 3] = 1
alb_img = save(f"{NAME}_Albedo", albedo); ms_img = save(f"{NAME}_MetalSmooth", np.concatenate([metal, metal, metal, smooth], -1), True)
nrm_img = save(f"{NAME}_Normal", normal, True)

# Fit: only now is the low mesh moved. The grip's axis goes on the origin.
g = P[(P[:, 2] >= GRIP_LOW + .02) & (P[:, 2] <= GRIP_LOW + .08)]; gx, gy = (g[:, 0].min() + g[:, 0].max()) / 2, (g[:, 1].min() + g[:, 1].max()) / 2
lo, tip, knob = DEFAULT; hand = lo + knob; s = (tip - hand) / (P[:, 2].max() - GRIP_LOW)
low.data.transform(mathutils.Matrix.Translation((0, 0, hand)) @ mathutils.Matrix.Scale(s, 4) @ mathutils.Matrix.Translation((-gx, -gy, -GRIP_LOW)))
Q = bounds([low]); KNOB = hand - Q[:, 2].min()
print(f"FIT {PIECE} axis ({gx:.4f},{gy:.4f}) scale {s:.4f} height {Q[:, 2].min():.4f}..{Q[:, 2].max():.4f} width {np.ptp(Q[:, 0]):.3f} depth {np.ptp(Q[:, 1]):.3f}")

# Preview material on the low mesh, then export only it.
nt = bake_mat.node_tree; b = principled(bake_mat); K = nt.links.new
img_node.image = alb_img; K(img_node.outputs["Color"], b.inputs["Base Color"])
t2 = nt.nodes.new("ShaderNodeTexImage"); t2.image = ms_img; K(t2.outputs["Color"], b.inputs["Metallic"])
iv = nt.nodes.new("ShaderNodeMath"); iv.operation = 'SUBTRACT'; iv.inputs[0].default_value = 1.0; K(t2.outputs["Alpha"], iv.inputs[1]); K(iv.outputs[0], b.inputs["Roughness"])
t3 = nt.nodes.new("ShaderNodeTexImage"); t3.image = nrm_img; nm = nt.nodes.new("ShaderNodeNormalMap"); nm.uv_map = "UVMap"
K(t3.outputs["Color"], nm.inputs["Color"]); K(nm.outputs["Normal"], b.inputs["Normal"])
for o in bpy.data.objects: o.select_set(False)
low.select_set(True); bpy.context.view_layer.objects.active = low
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, NAME + ".fbx"), use_selection=True, object_types={'MESH'}, mesh_smooth_type='FACE',
                         path_mode='STRIP', bake_anim=False, bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL')
for o in high: bpy.data.objects.remove(o)
bpy.ops.outliner.orphans_purge(do_recursive=True)
bpy.context.preferences.filepaths.save_version = 0; bpy.ops.wm.save_as_mainfile(compress=True, filepath=os.path.join(HERE, PIECE, f"{L}_skin2_game.blend"))
print(f"BUILT {NAME} {len(low.data.polygons)} faces KNOB {KNOB:.4f}  {time.time() - T0:.0f}s", mem())

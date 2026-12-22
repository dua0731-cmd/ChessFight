# Sword skins Set3 (Joseon najeonchilgi): game model from the painted parts (paint_skin3.py), as ../Set2/build_skin2.py.
# Run: blender -b --python-exit-code 1 --python build_skin3.py -- <King|Queen|Rook|Bishop|Knight>
# Out (<Piece>/Export/): <Name>.fbx + _Albedo.png + _MetalSmooth.png (metal in RGB, smoothness in A) + _Normal.png
# (tangent space, OpenGL Y+), 2048, one mesh, one material, standing along +Y like
# Assets/Resources/SwordFightSwords/<Piece>.fbx; and <piece>_skin3_game.blend (the low mesh only).
#
# Fit to the piece's default sword (as Set1 / Set2): the blade tip on the default's tip, the lower end of the grip where
# SwordFightPawn.UpdateSwordModel puts the hand on the default. The pommel then hangs lower than the default's, so the
# skin table needs the printed KNOB (hand above the lowest point). Looks only: BladeLength (the rules) is not touched.
#
# Unlike Set2 everything is baked where it was painted (the material reads positions and distances: noise, AO); only the
# finished low mesh is moved and scaled.
import bpy, bmesh, math, mathutils, os, sys, time
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(HERE, "tools"))
import uvpack
PIECE = sys.argv[sys.argv.index("--") + 1]; L = PIECE.lower(); T0 = time.time()
NAME = {"King": "KingSkin_SunMoonPeaks", "Queen": "QueenSkin_PhoenixPeony", "Rook": "RookSkin_HaetaeGate",
        "Bishop": "BishopSkin_CraneCloud", "Knight": "KnightSkin_Cheollima"}[PIECE]
OUT = os.path.join(HERE, PIECE, "Export"); os.makedirs(OUT, exist_ok=True)
TEX, SS = 2048, 2
TARGET_FACES = int(os.environ.get("TARGET_FACES", "50000"))
# default sword: (lowest y, tip y, knob), as ../Set2/build_skin2.py
DEFAULT = {"King": (-0.2904, 0.8800, 0.095), "Queen": (-0.3097, 1.016, 0.095), "Rook": (-0.4477, 0.8800, 0.14),
           "Bishop": (-0.1429, 0.9185, 0.095), "Knight": (-0.1804, 0.8800, 0.095)}[PIECE]
# the grip's lower end (last lacquer row of the sheet, tools/pieces.py `lac`), height 0 pommel .. 1 tip = (h - rb - row) / sc
GRIP_LOW = {"King": (1572 - 91 - 1309) / 1461, "Queen": (1774 - 20 - 1647) / 1745, "Rook": (1774 - 64 - 1543) / 1697,
            "Bishop": (1572 - 96 - 1308) / 1459, "Knight": (1572 - 80 - 1318) / 1448}[PIECE]

bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, PIECE, f"{L}_skin3_painted.blend"))
sc = bpy.context.scene
high = [o for o in sc.objects if o.type == 'MESH' and not o.hide_render]
for o in high:
    if o.matrix_world != mathutils.Matrix.Identity(4): sys.exit(f"{o.name} is not built in place")
def bounds(obs):
    a = [np.empty(len(o.data.vertices) * 3, np.float32) for o in obs]
    for o, b in zip(obs, a): o.data.vertices.foreach_get("co", b)
    return np.concatenate(a).reshape(-1, 3)
P = bounds(high); print("HIGH", PIECE, len(high), "objects", P.min(0).round(3), P.max(0).round(3), flush=True)

# The low mesh: every part copied, joined, decimated to the budget.
copies = []
for o in high:
    c = o.copy(); c.data = o.data.copy(); sc.collection.objects.link(c); copies.append(c)
for o in bpy.data.objects: o.select_set(False)
bpy.context.view_layer.objects.active = copies[0]
for c in copies: c.select_set(True)
bpy.ops.object.join()
low = bpy.context.view_layer.objects.active; low.name = low.data.name = NAME
if low.data.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
for a in [a.name for a in low.data.attributes if not a.is_internal and not a.is_required]:
    if a in low.data.attributes and a not in low.data.uv_layers: low.data.attributes.remove(low.data.attributes[a])
src = sum(len(p.vertices) - 2 for p in low.data.polygons)
mod = low.modifiers.new("dec", 'DECIMATE'); mod.ratio = min(1.0, TARGET_FACES / src)
bpy.ops.object.modifier_apply(modifier=mod.name)
print(f"triangles {src} -> {sum(len(p.vertices) - 2 for p in low.data.polygons)}  {time.time() - T0:.0f}s", flush=True)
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
b_ = sc.render.bake; b_.use_selected_to_active = True; b_.cage_extrusion = 0.0025; b_.max_ray_distance = 0.010; b_.margin = 8 * SS

def principled(m): return next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
def sock(n, ident): return next(x for x in list(n.inputs) + list(n.outputs) if x.identifier == ident)
def new_img(label, noncolor, res):
    img = bpy.data.images.new(f"{NAME}_{label}", res, res, alpha=True, float_buffer=False)
    if noncolor: img.colorspace_settings.name = "Non-Color"
    img_node.image = img; return img
def px(img):
    a = np.empty(img.size[0] * img.size[1] * 4, np.float32); img.pixels.foreach_get(a)
    bpy.data.images.remove(img); return a.reshape(TEX * SS, TEX * SS, 4)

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
def bake(label):
    feed(label); img = new_img(label, label != "Albedo", TEX * SS); select_for_bake()
    bpy.ops.object.bake(type='DIFFUSE', pass_filter={'COLOR'}); print(f"baked {label} {time.time() - T0:.0f}s", flush=True)
    return px(img)
msc = bake("MSC"); cov = (msc[..., 2] >= 0.25).reshape(TEX, SS, TEX, SS, 1); kw = cov.sum((1, 3))
def down(a): return ((a.reshape(TEX, SS, TEX, SS, -1) * cov).sum((1, 3)) / np.maximum(kw, 1)).astype(np.float32)
msc = down(msc); metal, smooth, level = msc[..., :1].copy(), msc[..., 1:2].copy(), np.clip(msc[..., 2:3] * 2 - 1, 0, 1); albedo = down(bake("Albedo"))
# Lit's metallic workflow (kept: the skills' blade tints multiply the base colour, which only colours a metal's reflection)
# cannot reflect less than 4 % - except a metal, which reflects its base colour. So the lacquer becomes a nearly black
# metal: base colour = its colour + its own small reflection.
lin = np.where(albedo[..., :3] <= .04045, albedo[..., :3] / 12.92, ((albedo[..., :3] + .055) / 1.055) ** 2.4)
D_ = lin * (1 - metal); t_ = np.clip((.5 - level) / .4, 0, 1) * np.clip((.16 - D_.max(-1, keepdims=True)) / .10, 0, 1) * (1 - metal)
lin = lin * (1 - t_) + np.minimum(D_ + .08 * level, 1) * t_; metal = metal * (1 - t_) + .92 * t_
albedo[..., :3] = np.where(lin <= .0031308, lin * 12.92, 1.055 * np.maximum(lin, 1e-9) ** (1 / 2.4) - .055)
b_.normal_space = 'TANGENT'; b_.normal_r, b_.normal_g, b_.normal_b = 'POS_X', 'POS_Y', 'POS_Z'
img = new_img("NormalBake", True, TEX * SS); select_for_bake()
bpy.ops.object.bake(type='NORMAL'); normal = down(px(img)); print(f"baked Normal {time.time() - T0:.0f}s", flush=True)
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
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, PIECE, f"{L}_skin3_game.blend"))
print(f"BUILT {NAME} {len(low.data.polygons)} faces KNOB {KNOB:.4f}  {time.time() - T0:.0f}s")

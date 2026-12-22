# Sword skins Set2: game model from the painted parts (paint_skin2.py), as ../build_skin.py does for Set1 (its
# painted path; Set2 has no sheet-projected piece: every blade was cut anew from the sheets in paint_skin2.py).
# Run: blender -b --python build_skin2.py -- <King|Queen|Rook|Bishop|Knight>
# Out (<Piece>/Export/): <Name>.fbx + _Albedo.png + _MetalSmooth.png (metal in RGB, smoothness in A) + _Normal.png
# (tangent space, OpenGL Y+; Unity: texture type Normal map, URP Lit _BumpMap), one mesh, one material, one UV set,
# standing along +Y like Assets/Resources/SwordFightSwords/<Piece>.fbx; and <piece>_skin2_game.blend.
#
# Fit to the piece's default sword (mesh-local Y, measured from its FBX, as Set1): the blade tip on the default's tip,
# and the skin's grip lower end where SwordFightPawn.UpdateSwordModel puts the hand on the default (its lowest point +
# the knob, 0.095, or 0.14 for the rook). The skin's pommel then hangs lower than the default's: the hand sits KNOB
# (printed) above the skin's own lowest point, which the skin's equip code has to use in place of the default's knob.
# The grip's axis goes on the origin.
#
# Lessons kept from Set1 (12-05): a coverage pass fills bake misses (no black specks); UV islands packed with a fixed
# FRACTION margin (else a tenth of the texture is used); baked at SS x the size and averaged down (thin lines smooth);
# the normal map baked from the full detail onto the decimated mesh.
import bpy, math, mathutils, os, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
PIECE = sys.argv[sys.argv.index("--") + 1]
L = PIECE.lower()
NAME = {"King": "KingSkin_WhiteLion", "Queen": "QueenSkin_MorphoWing", "Rook": "RookSkin_PorcelainCitadel",
        "Bishop": "BishopSkin_AmethystMitre", "Knight": "KnightSkin_PegasusWing"}[PIECE]
OUT = os.path.join(HERE, PIECE, "Export"); os.makedirs(OUT, exist_ok=True)
TEX = 2048
SS = 2
TARGET_FACES = int(os.environ.get("TARGET_FACES", "50000"))
# default sword: (lowest y, tip y, knob) - Set1's measurements (../build_skin.py; the queen's from
# ../Queen/build_queen_skin.py: pommel -0.3097, tip 1.016)
DEFAULT = {"King": (-0.2904, 0.8800, 0.095), "Queen": (-0.3097, 1.016, 0.095), "Rook": (-0.4477, 0.8800, 0.14),
           "Bishop": (-0.1429, 0.9185, 0.095), "Knight": (-0.1804, 0.8800, 0.095)}[PIECE]
# the skin's grip lower end (top of the pommel / its collar) in the model's height, 0 pommel .. 1 tip
# (from <Piece>/partmap/parts.tsv: king collar 35 tops 0.128, queen collar 5 0.121, rook collar 17 0.122,
# bishop pommel ring 9 0.082, knight horse-head ring 25 0.136)
GRIP_LOW = {"King": 0.128, "Queen": 0.121, "Rook": 0.122, "Bishop": 0.082, "Knight": 0.136}[PIECE]

bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, PIECE, f"{L}_skin2_painted.blend"))
sc = bpy.context.scene
high = [o for o in bpy.data.objects if o.type == 'MESH']
for o in high:                                            # parts are built in place: fold any object transform in
    if o.matrix_world != mathutils.Matrix.Identity(4):
        o.data.transform(o.matrix_world); o.matrix_world = mathutils.Matrix.Identity(4)

# Grip axis: the middle of the grip's cross-section just above its lower end.
g = [v.co for o in high for v in o.data.vertices if GRIP_LOW + 0.02 <= v.co.z <= GRIP_LOW + 0.08]
gx = (min(p.x for p in g) + max(p.x for p in g)) / 2; gy = (min(p.y for p in g) + max(p.y for p in g)) / 2
lo, tip, knob = DEFAULT
hand = lo + knob
s = (tip - hand) / (1.0 - GRIP_LOW)
place = mathutils.Matrix.Translation((0, 0, hand)) @ mathutils.Matrix.Scale(s, 4) @ mathutils.Matrix.Translation((-gx, -gy, -GRIP_LOW))
for o in high: o.data.transform(place)
zmin = min(min(v.co.z for v in o.data.vertices) for o in high)
zmax = max(max(v.co.z for v in o.data.vertices) for o in high)
xs = [v.co.x for o in high for v in o.data.vertices]
print(f"FIT {PIECE} grip axis ({gx:.4f},{gy:.4f}) scale {s:.4f} y {zmin:.4f}..{zmax:.4f} "
      f"width {max(xs) - min(xs):.3f} KNOB {hand - zmin:.4f}")

# The low mesh: every part copied, joined, decimated to the budget.
copies = []
for o in high:
    c = o.copy(); c.data = o.data.copy(); sc.collection.objects.link(c); copies.append(c)
for o in bpy.data.objects: o.select_set(False)
bpy.context.view_layer.objects.active = copies[0]
for c in copies: c.select_set(True)
bpy.ops.object.join()
low = bpy.context.view_layer.objects.active; low.name = NAME; low.data.name = NAME
for a in [a for a in low.data.attributes if a.name.startswith("skinw") or a.name == "glow"]: low.data.attributes.remove(a)
src = sum(len(p.vertices) - 2 for p in low.data.polygons)
mod = low.modifiers.new("dec", 'DECIMATE'); mod.ratio = min(1.0, TARGET_FACES / src)
bpy.ops.object.modifier_apply(modifier=mod.name)
print("triangles", src, "->", len(low.data.polygons), "faces")
low.data.shade_smooth()
try: low.data.set_sharp_from_angle(angle=math.radians(40))
except AttributeError: bpy.ops.object.shade_smooth_by_angle(angle=math.radians(40))

# UV: one fresh set, smart projected and packed.
while low.data.uv_layers: low.data.uv_layers.remove(low.data.uv_layers[0])
low.data.uv_layers.new(name="UVMap")
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.001)
bpy.ops.uv.pack_islands(margin_method='FRACTION', margin=0.001)
bpy.ops.object.mode_set(mode='OBJECT')

low.data.materials.clear()
bake_mat = bpy.data.materials.new(NAME); bake_mat.use_nodes = True
low.data.materials.append(bake_mat)
img_node = bake_mat.node_tree.nodes.new("ShaderNodeTexImage")
bake_mat.node_tree.nodes.active = img_node

try: sc.render.engine = 'CYCLES'
except TypeError: pass
sc.cycles.samples = max(1, 8 // (SS * SS))
sc.render.bake.use_selected_to_active = True
sc.render.bake.cage_extrusion = 0.003
sc.render.bake.max_ray_distance = 0.012
sc.render.bake.margin = 8 * SS

def principled(m): return next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
def sock(n, ident): return next(x for x in list(n.inputs) + list(n.outputs) if x.identifier == ident)
def new_img(label, noncolor, res=TEX):
    img = bpy.data.images.new(f"{NAME}_{label}", res, res, alpha=True, float_buffer=False)
    if noncolor: img.colorspace_settings.name = "Non-Color"
    img_node.image = img; return img
def px(img):
    a = np.empty(img.size[0] * img.size[1] * 4, np.float32); img.pixels.foreach_get(a)
    return a.reshape(img.size[1], img.size[0], 4)

mats = {m.name: m for o in high for m in o.data.materials if m}
# paint_skin2.py ends every material in OUT_ALB / OUT_MET / OUT_RGH; each pass feeds one of them into Base Color
# of a surface with no metal (the colour bake reads Base Color only then).
inv = {}; white = {}
for m in mats.values():
    nt = m.node_tree; b = principled(m)
    for sk in ("Base Color", "Metallic", "Roughness"):
        for l in list(b.inputs[sk].links): nt.links.remove(l)
    b.inputs["Metallic"].default_value = 0.0
    n = nt.nodes.new("ShaderNodeMath"); n.operation = 'SUBTRACT'; n.inputs[0].default_value = 1.0
    nt.links.new(nt.nodes["OUT_RGH"].outputs[0], n.inputs[1]); inv[m.name] = n
    w_ = nt.nodes.new("ShaderNodeRGB"); w_.outputs[0].default_value = (1, 1, 1, 1); white[m.name] = w_
def feed(label):
    for m in mats.values():
        nt = m.node_tree
        src_ = {"Albedo": sock(nt.nodes["OUT_ALB"], "Result_Color"), "Cover": white[m.name].outputs[0],
                "Metal": nt.nodes["OUT_MET"].outputs[0], "Smooth": inv[m.name].outputs[0]}[label]
        nt.links.new(src_, principled(m).inputs["Base Color"])
def select_for_bake():
    for o in bpy.data.objects: o.select_set(False)
    for o in high: o.select_set(True)
    low.select_set(True); bpy.context.view_layer.objects.active = low
def bake(label):
    feed(label); img = new_img(label, label != "Albedo", TEX * SS); select_for_bake()
    bpy.ops.object.bake(type='DIFFUSE', pass_filter={'COLOR'})
    print("baked", label, flush=True)
    return px(img)
cov = (bake("Cover")[..., 0] >= 0.5).reshape(TEX, SS, TEX, SS, 1)
kw = cov.sum((1, 3))
def down(a): return (a.reshape(TEX, SS, TEX, SS, -1) * cov).sum((1, 3)) / np.maximum(kw, 1)
albedo = down(bake("Albedo")); metal = down(bake("Metal"))[..., 0]; smooth = down(bake("Smooth"))[..., 0]
sc.render.bake.normal_space = 'TANGENT'
sc.render.bake.normal_r, sc.render.bake.normal_g, sc.render.bake.normal_b = 'POS_X', 'POS_Y', 'POS_Z'
img = new_img("NormalBake", True, TEX * SS); select_for_bake()
bpy.ops.object.bake(type='NORMAL'); normal = down(px(img)); print("baked Normal", flush=True)
v = normal[..., :3] * 2 - 1; v /= np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-6)   # averaged: unit again
normal[..., :3] = (v + 1) / 2
hole = kw[..., 0] == 0
maps = [albedo, metal[..., None], smooth[..., None], normal]
known = ~hole; n_hole = int(hole.sum())
for _ in range(16):
    k = known.astype(np.float32); cnt = sum(np.roll(np.roll(k, dy, 0), dx, 1) for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)))
    new = (~known) & (cnt > 0)
    if not new.any(): break
    for a_ in maps:
        acc = sum(np.roll(np.roll(a_ * k[..., None], dy, 0), dx, 1) for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)))
        a_[new] = acc[new] / cnt[new][:, None]
    known |= new
print("bake misses filled (texels, incl. outside the islands)", n_hole)

def save(name, arr, noncolor=False):
    img = bpy.data.images.new(name, TEX, TEX, alpha=True)
    if noncolor: img.colorspace_settings.name = 'Non-Color'
    img.pixels[:] = arr.ravel(); img.filepath_raw = os.path.join(OUT, name + ".png"); img.file_format = 'PNG'; img.save()
    return img
alb = albedo.copy(); alb[..., 3] = 1.0
alb_img = save(f"{NAME}_Albedo", alb)
ms = np.zeros_like(albedo); ms[..., 0] = ms[..., 1] = ms[..., 2] = metal; ms[..., 3] = smooth
ms_img = save(f"{NAME}_MetalSmooth", ms, True)
nn = normal.copy(); nn[..., 3] = 1.0
nrm_img = save(f"{NAME}_Normal", nn, True)

# Preview material on the low mesh, then export only it (Z-up data turned into the file's +Y by
# bake_space_transform, at scale 1, as Set1).
nt = bake_mat.node_tree; b = principled(bake_mat)
img_node.image = alb_img; nt.links.new(img_node.outputs["Color"], b.inputs["Base Color"])
outn = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL"); nt.links.new(b.outputs[0], outn.inputs["Surface"])
t2 = nt.nodes.new("ShaderNodeTexImage"); t2.image = ms_img
sep = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(t2.outputs["Color"], sep.inputs[0])
nt.links.new(sep.outputs[0], b.inputs["Metallic"])
iv = nt.nodes.new("ShaderNodeMath"); iv.operation = 'SUBTRACT'; iv.inputs[0].default_value = 1.0
nt.links.new(t2.outputs["Alpha"], iv.inputs[1]); nt.links.new(iv.outputs[0], b.inputs["Roughness"])
t3 = nt.nodes.new("ShaderNodeTexImage"); t3.image = nrm_img
nm = nt.nodes.new("ShaderNodeNormalMap"); nm.space = 'TANGENT'; nm.uv_map = "UVMap"
nt.links.new(t3.outputs["Color"], nm.inputs["Color"]); nt.links.new(nm.outputs["Normal"], b.inputs["Normal"])
for o in bpy.data.objects: o.select_set(False)
low.select_set(True); bpy.context.view_layer.objects.active = low
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, NAME + ".fbx"), use_selection=True, object_types={'MESH'},
                         mesh_smooth_type='FACE', path_mode='STRIP', bake_anim=False, bake_space_transform=True,
                         apply_scale_options='FBX_SCALE_ALL')
for o in high: bpy.data.objects.remove(o)                 # the game blend keeps only the low mesh
for img in list(bpy.data.images):
    if img.name.endswith("NormalBake") or img.name.split("_")[-1] in ("Cover", "Albedo", "Metal", "Smooth") and img.name.startswith(NAME + "_") and not img.filepath_raw:
        bpy.data.images.remove(img)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, PIECE, f"{L}_skin2_game.blend"))
print("done", len(low.data.polygons), "faces", f"KNOB {hand - zmin:.4f}")

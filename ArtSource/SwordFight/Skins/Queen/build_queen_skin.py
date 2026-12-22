# SUPERSEDED 2026-12-22: ../build_skin.py builds the queen too (this one expects the old Tripo parts).
# Queen sword skin "Constellation Strike": game model from the painted Tripo parts.
# Needs queen_skin_painted.blend (paint_queen_skin.py). Run: blender -b --python build_queen_skin.py
# Out (Export/): QueenSkin_Constellation.fbx + _Albedo.png + _MetalSmooth.png (metal in RGB, smoothness in A),
# laid out like Assets/Resources/SwordFightSwords/Queen.fbx: blade along +Z in Blender (+Y in Unity), the same
# overall length (pommel at -0.3097, tip at 1.016), one mesh, one material, one UV set.
import bpy, math, mathutils, os
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "Export"); os.makedirs(OUT, exist_ok=True)
NAME = "QueenSkin_Constellation"
TEX = 2048
TARGET_FACES = int(os.environ.get("TARGET_FACES", "50000"))
POMMEL_Z, TIP_Z = -0.3097, 1.016

bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, "queen_skin_painted.blend"))
sc = bpy.context.scene
high = [o for o in bpy.data.objects if o.type == 'MESH']

# Place: the Tripo sword stands z 0 (pommel) .. 1 (tip); scale and move it onto the default queen sword's length.
s = TIP_Z - POMMEL_Z
place = mathutils.Matrix.Translation((0, 0, POMMEL_Z)) @ mathutils.Matrix.Scale(s, 4)
for o in high: o.data.transform(place)

# Low: a joined copy, decimated.
for o in bpy.data.objects: o.select_set(False)
copies = []
for o in high:
    c = o.copy(); c.data = o.data.copy(); sc.collection.objects.link(c); copies.append(c)
bpy.context.view_layer.objects.active = copies[0]
for c in copies: c.select_set(True)
bpy.ops.object.join()
low = bpy.context.view_layer.objects.active; low.name = NAME; low.data.name = NAME
src = len(low.data.polygons)
mod = low.modifiers.new("dec", 'DECIMATE'); mod.ratio = TARGET_FACES / src
bpy.ops.object.modifier_apply(modifier=mod.name)
print("faces", src, "->", len(low.data.polygons))

# UV: one fresh set, smart projected and packed.
while low.data.uv_layers: low.data.uv_layers.remove(low.data.uv_layers[0])
low.data.uv_layers.new(name="UVMap")
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.001)
# 12-05: the margin is a fixed 2 texels between islands (FRACTION). The scaled default kept thousands of small Tripo
# islands so far apart that they filled a tenth of the texture (1.4 mm a texel; the jade line baked as a staircase);
# now about 0.42 of it (0.7 mm a texel).
bpy.ops.uv.pack_islands(margin_method='FRACTION', margin=0.001)
bpy.ops.object.mode_set(mode='OBJECT')

# Bake target: one material holding an image node (active) on the low mesh.
low.data.materials.clear()
bake_mat = bpy.data.materials.new(NAME); bake_mat.use_nodes = True
low.data.materials.append(bake_mat)
img_node = bake_mat.node_tree.nodes.new("ShaderNodeTexImage")
bake_mat.node_tree.nodes.active = img_node

try: sc.render.engine = 'CYCLES'
except TypeError: pass
sc.cycles.samples = 4
sc.render.bake.use_selected_to_active = True
sc.render.bake.cage_extrusion = 0.003
sc.render.bake.max_ray_distance = 0.012
sc.render.bake.margin = 8

def bake(label):
    img = bpy.data.images.new(f"{NAME}_{label}", TEX, TEX, alpha=True, float_buffer=False)
    if label != "Albedo": img.colorspace_settings.name = "Non-Color"
    img_node.image = img
    for o in bpy.data.objects: o.select_set(False)
    for o in high: o.select_set(True)
    low.select_set(True); bpy.context.view_layer.objects.active = low
    bpy.ops.object.bake(type='DIFFUSE', pass_filter={'COLOR'})
    return np.array(img.pixels[:]).reshape(TEX, TEX, 4)

def principled(m): return next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
def mix_input(m, node, ident):
    return next(i for i in m.node_tree.nodes[node].inputs if i.identifier == ident)
mats = {m.name: m for o in high for m in o.data.materials if m}
blends = {k: m for k, m in mats.items() if "BLEND" in m.node_tree.nodes}   # paint_queen_skin.py's blade
plain = {k: m for k, m in mats.items() if k not in blends}
saved = {k: (tuple(principled(m).inputs["Base Color"].default_value), principled(m).inputs["Metallic"].default_value,
             principled(m).inputs["Roughness"].default_value) for k, m in plain.items()}
# The colour bake reads Base Color only when the surface is not metallic (the blade's preview links come off too).
for m in mats.values():
    b = principled(m)
    for sock in ("Metallic", "Roughness"):
        for l in list(b.inputs[sock].links): m.node_tree.links.remove(l)
    b.inputs["Metallic"].default_value = 0.0
def set_blade(m, pick):
    # pick(rgb, metal, rough) -> rgba for each side of the blade's silver/navy blend.
    s, d, l = (tuple(m[k]) for k in ("silver", "navy_deep", "navy_light"))
    mix_input(m, "BLEND", "A_Color").default_value = pick(s[:3], s[3], s[4])
    mix_input(m, "NAVYGRAD", "A_Color").default_value = pick(d[:3], d[3], d[4])
    mix_input(m, "NAVYGRAD", "B_Color").default_value = pick(l[:3], l[3], l[4])
grey = lambda v: (v, v, v, 1)
albedo = bake("Albedo")
for k, m in plain.items(): principled(m).inputs["Base Color"].default_value = grey(saved[k][1])
for m in blends.values(): set_blade(m, lambda rgb, me_, ro: grey(me_))
metal = bake("Metal")
for k, m in plain.items(): principled(m).inputs["Base Color"].default_value = grey(1.0 - saved[k][2])
for m in blends.values(): set_blade(m, lambda rgb, me_, ro: grey(1.0 - ro))
smooth = bake("Smooth")
# 12-05: a coverage pass (white everywhere) finds the texels whose ray found no full-detail surface (gaps between
# Tripo parts); they stayed black in every map and read as black cracks. They take their neighbours' values below.
for k, m in plain.items(): principled(m).inputs["Base Color"].default_value = (1, 1, 1, 1)
for m in blends.values(): set_blade(m, lambda rgb, me_, ro: (1, 1, 1, 1))
hole = bake("Cover")[..., :3].max(axis=2) < 0.5
known = ~hole; n_hole = int(hole.sum())
for _ in range(16):
    k_ = known.astype(np.float32)
    nb = ((1, 0), (-1, 0), (0, 1), (0, -1))
    cnt = sum(np.roll(np.roll(k_, dy, 0), dx, 1) for dy, dx in nb)
    new = (~known) & (cnt > 0)
    if not new.any(): break
    for a_ in (albedo, metal, smooth):
        acc = sum(np.roll(np.roll(a_ * k_[..., None], dy, 0), dx, 1) for dy, dx in nb)
        a_[new] = acc[new] / cnt[new][:, None]
    known |= new
print("bake misses filled (texels, incl. outside the islands)", n_hole)
for k, m in plain.items():
    b = principled(m); b.inputs["Base Color"].default_value = saved[k][0]; b.inputs["Metallic"].default_value = saved[k][1]
for m in blends.values(): set_blade(m, lambda rgb, me_, ro: (*rgb, 1))

def save(name, px):
    img = bpy.data.images.new(name, TEX, TEX, alpha=True)
    img.pixels[:] = px.ravel(); img.filepath_raw = os.path.join(OUT, name + ".png"); img.file_format = 'PNG'; img.save()
    return img
# Baked colours come out linear; images are saved as sRGB bytes by Blender for byte images.
alb = albedo.copy(); alb[..., 3] = 1.0
alb_img = save(f"{NAME}_Albedo", alb)
ms = np.zeros_like(albedo); ms[..., 0] = ms[..., 1] = ms[..., 2] = metal[..., 0]; ms[..., 3] = smooth[..., 0]
ms_img = save(f"{NAME}_MetalSmooth", ms)
ms_img.colorspace_settings.name = 'Non-Color'

# Preview material on the low mesh, then export only it.
nt = bake_mat.node_tree; b = principled(bake_mat)
img_node.image = alb_img; nt.links.new(img_node.outputs["Color"], b.inputs["Base Color"])
t2 = nt.nodes.new("ShaderNodeTexImage"); t2.image = ms_img
sep = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(t2.outputs["Color"], sep.inputs[0])
nt.links.new(sep.outputs[0], b.inputs["Metallic"])
inv = nt.nodes.new("ShaderNodeMath"); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1.0
nt.links.new(t2.outputs["Alpha"], inv.inputs[1]); nt.links.new(inv.outputs[0], b.inputs["Roughness"])
# Axis conversion baked into the mesh at scale 1, so the file's mesh stands along +Y like Queen.fbx's (re-imported
# into Blender both read: object turned 90 deg about X, mesh y -0.31 .. 1.016). Unity then reads the blade along the
# mesh's +Y, which SwordFightPawn.UpdateSwordModel relies on (mesh bounds' min.y for the grip).
for o in bpy.data.objects: o.select_set(False)
low.select_set(True); bpy.context.view_layer.objects.active = low
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, NAME + ".fbx"), use_selection=True, object_types={'MESH'},
                         mesh_smooth_type='FACE', path_mode='STRIP', bake_anim=False, bake_space_transform=True,
                         apply_scale_options='FBX_SCALE_ALL')
for o in high: o.hide_render = True; o.hide_set(True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "queen_skin_game.blend"))
print("done", len(low.data.polygons), "faces")

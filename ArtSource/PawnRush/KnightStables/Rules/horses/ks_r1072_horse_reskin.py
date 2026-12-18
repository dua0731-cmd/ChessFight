# Blender: rebuild a rigged horse's skin clean from the raw high model (TRELLIS glb, 1.4 M triangles).
#  - the raw model is fitted onto the old skin at rest (scale, turn, place: ICP)
#  - its thin sheets (mane curls, tail) are thickened and fused into one solid (solidify + voxel remesh), smoothed, cut to
#    a triangle budget, laid out on new UVs
#  - colour and normal are baked from the raw model; metal / smoothness flat, the old picture's average
#  - bone weights carried over from the old skin; bones and clips kept; exported as the same rigged FBX (unit scale 100)
# blender -b -P rebuild2.py -- <rigged.fbx> <raw.glb> <old ms.png> <out rigged.fbx> <out tex prefix> <tris> <voxel> <thick> <smooth>
import bpy, bmesh, sys, os, math
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index("--") + 1:]
rigged, raw_path, old_ms, out_fbx, out_tex = argv[:5]
tris, voxel, thick, smooth_n = int(argv[5]), float(argv[6]), float(argv[7]), int(argv[8])
RES = 2048

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=rigged)
sc = bpy.context.scene
arm = next(o for o in sc.objects if o.type == 'ARMATURE')
old = next(o for o in sc.objects if o.type == 'MESH')
old_name, old_mats = old.name, [m for m in old.data.materials]
arm.data.pose_position = 'REST'
bpy.context.view_layer.update()

def deselect():
    for o in list(sc.objects): o.select_set(False)

def activate(o):
    deselect(); o.select_set(True); bpy.context.view_layer.objects.active = o

def frozen_copy(o, name):
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(o.evaluated_get(dg), depsgraph=dg)
    me.transform(o.matrix_world)
    c = bpy.data.objects.new(name, me); sc.collection.objects.link(c)
    return c

ref = frozen_copy(old, "oldrest")

# ---------------------------------------------------------------- the raw model, fitted onto the old skin
before = set(sc.objects)
bpy.ops.import_scene.gltf(filepath=raw_path)
raw = [o for o in sc.objects if o not in before and o.type == 'MESH'][0]
for o in [o for o in sc.objects if o not in before and o is not raw]: bpy.data.objects.remove(o)
activate(raw); raw.parent = None
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
rv = np.empty(len(raw.data.vertices) * 3); raw.data.vertices.foreach_get("co", rv); rv = rv.reshape(-1, 3)
tv = np.empty(len(ref.data.vertices) * 3); ref.data.vertices.foreach_get("co", tv); tv = tv.reshape(-1, 3)
bvh_raw = BVHTree.FromObject(raw, bpy.context.evaluated_depsgraph_get())

def umeyama(src, dst):
    ms, md = src.mean(0), dst.mean(0); a, b = src - ms, dst - md
    U, S, Vt = np.linalg.svd(b.T @ a / len(src))
    D = np.eye(3); D[2, 2] = np.sign(np.linalg.det(U @ Vt))
    R = U @ D @ Vt; s = np.trace(np.diag(S) @ D) / (a ** 2).sum(1).mean()
    return s, R, md - s * R @ ms

def fit(yaw):
    s = (tv.max(0) - tv.min(0)).max() / (rv.max(0) - rv.min(0)).max()
    c, sn = math.cos(yaw), math.sin(yaw)
    R = np.array([[c, -sn, 0], [sn, c, 0], [0, 0, 1]])
    t = np.zeros(3)
    p = (s * (R @ rv.T)).T
    t = np.array([(tv[:, 0].max() + tv[:, 0].min()) / 2 - (p[:, 0].max() + p[:, 0].min()) / 2,
                  (tv[:, 1].max() + tv[:, 1].min()) / 2 - (p[:, 1].max() + p[:, 1].min()) / 2,
                  tv[:, 2].min() - p[:, 2].min()])
    err = 1e9
    for it in range(25):
        inv = (R.T @ ((tv - t).T)).T / s           # targets in raw space
        q = np.array([bvh_raw.find_nearest(Vector(x))[0] for x in inv])
        d = np.linalg.norm((s * (R @ q.T)).T + t - tv, axis=1)
        keep = d <= np.quantile(d, .85)
        s, R, t = umeyama(q[keep], tv[keep])
        err = float(np.mean(d[keep]))
    return err, s, R, t

best = min((fit(y) for y in (0.0, math.pi)), key=lambda r: r[0])
err, s, R, t = best
print("FIT mean mm", round(err * 1000, 2), "scale", round(s, 4), "turn deg", round(math.degrees(math.atan2(R[1, 0], R[0, 0])), 2))
M = Matrix([[*(s * R[0]), t[0]], [*(s * R[1]), t[1]], [*(s * R[2]), t[2]], [0, 0, 0, 1]])
raw.data.transform(M); raw.data.update()

# ---------------------------------------------------------------- the new skin
low = frozen_copy(raw, "new"); low.data.materials.clear()
activate(low)
if thick > 0:
    m = low.modifiers.new("thick", 'SOLIDIFY'); m.thickness = thick; m.offset = -1.0; m.use_even_offset = False
    bpy.ops.object.modifier_apply(modifier=m.name)
m = low.modifiers.new("remesh", 'REMESH'); m.mode = 'VOXEL'; m.voxel_size = voxel; m.adaptivity = 0.0
bpy.ops.object.modifier_apply(modifier=m.name)
# loose crumbs the remesh leaves: keep the big pieces only
bm = bmesh.new(); bm.from_mesh(low.data)
seen = set(); parts = []
for v in bm.verts:
    if v in seen: continue
    st = [v]; seen.add(v); part = []
    while st:
        x = st.pop(); part.append(x)
        for e in x.link_edges:
            y = e.other_vert(x)
            if y not in seen: seen.add(y); st.append(y)
    parts.append(part)
parts.sort(key=len, reverse=True)
crumbs = [v for p in parts if len(p) < 0.01 * len(parts[0]) for v in p]
bmesh.ops.delete(bm, geom=crumbs, context='VERTS'); bm.to_mesh(low.data); bm.free()
print("PARTS", [len(p) for p in parts[:6]], "crumbs dropped", len(crumbs))
if smooth_n > 0:
    m = low.modifiers.new("smooth", 'LAPLACIANSMOOTH'); m.lambda_factor = .6; m.iterations = smooth_n; m.use_volume_preserve = True
    bpy.ops.object.modifier_apply(modifier=m.name)
mid = frozen_copy(low, "mid")     # the fused solid, full detail: the normal bake's source
activate(mid)
m = mid.modifiers.new("calm", 'LAPLACIANSMOOTH'); m.lambda_factor = .5; m.iterations = 6; m.use_volume_preserve = True
bpy.ops.object.modifier_apply(modifier=m.name)
activate(low)
n0 = len(low.data.polygons)
m = low.modifiers.new("cut", 'DECIMATE'); m.decimate_type = 'COLLAPSE'; m.ratio = min(1.0, tris / max(1, 2 * n0)); m.use_collapse_triangulate = True
bpy.ops.object.modifier_apply(modifier=m.name)
me = low.data
activate(low)
if me.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
for an in ('sharp_edge', 'sharp_face'):
    if an in me.attributes: me.attributes.remove(me.attributes[an])
for p in low.data.polygons: p.use_smooth = True
print("NEW TRIS", sum(len(p.vertices) - 2 for p in low.data.polygons))

# material slots as the old skin's nearest face (the saddled horse's ears)
for mt in old_mats: low.data.materials.append(mt)
bvh_ref = BVHTree.FromObject(ref, bpy.context.evaluated_depsgraph_get())
ref_mat = [p.material_index for p in ref.data.polygons]
for p in low.data.polygons:
    _, _, idx, _ = bvh_ref.find_nearest(p.center)
    p.material_index = ref_mat[idx] if idx is not None else 0

activate(low)
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=.003, area_weight=0.0, correct_aspect=True, scale_to_bounds=False)
bpy.ops.uv.pack_islands(margin=.003, rotate=True)
bpy.ops.object.mode_set(mode='OBJECT')

# ---------------------------------------------------------------- bakes: raw -> new
sc.render.engine = 'CYCLES'; sc.cycles.samples = 4; sc.cycles.device = 'CPU'
bk = sc.render.bake; bk.use_selected_to_active = True; bk.cage_extrusion = .03; bk.max_ray_distance = .08; bk.margin = 16
bake_mat = bpy.data.materials.new("bake"); bake_mat.use_nodes = True
bnt = bake_mat.node_tree; tgt = bnt.nodes.new("ShaderNodeTexImage"); bnt.nodes.active = tgt
for i in range(len(low.data.materials)): low.data.materials[i] = bake_mat

def target(name, colour):
    im = bpy.data.images.new(name, RES, RES, alpha=False); im.colorspace_settings.name = 'sRGB' if colour else 'Non-Color'
    tgt.image = im; return im

def run(kind, src=None, cage=.015, dist=.04, **kw):
    bk.cage_extrusion = cage; bk.max_ray_distance = dist
    deselect(); (src or raw).select_set(True); low.select_set(True); bpy.context.view_layer.objects.active = low
    bpy.ops.object.bake(type=kind, **kw)

def save(im, path):
    im.filepath_raw = path; im.file_format = 'PNG'; im.save()

col = target("col", True); run('DIFFUSE', cage=float(os.environ.get('CCAGE', '.015')), dist=float(os.environ.get('CDIST', '.04')), pass_filter={'COLOR'}); save(col, out_tex + "_BaseColor.png")
nrm = target("nrm", False); run('NORMAL', src=mid, cage=float(os.environ.get('NCAGE', '.006')), dist=float(os.environ.get('NDIST', '.015')), normal_space='TANGENT'); save(nrm, out_tex + "_Normal.png")
# metal / smoothness: flat, the old picture's average (R metal, A smoothness)
om = bpy.data.images.load(old_ms); px = np.array(om.pixels[:]).reshape(-1, 4)
metal, smooth = float(px[:, 0].mean()), float(px[:, 3].mean())
print("MS average", round(metal, 3), round(smooth, 3))
ms = bpy.data.images.new("ms", 64, 64, alpha=True); ms.colorspace_settings.name = 'Non-Color'; ms.alpha_mode = 'STRAIGHT'
ms.pixels[:] = np.tile([metal, metal, metal, smooth], 64 * 64)
ms.filepath_raw = out_tex + "_MetallicSmoothness.png"; ms.file_format = 'PNG'; ms.save()
for i, mt in enumerate(old_mats): low.data.materials[i] = mt

# ---------------------------------------------------------------- weights, skin swap, clips, export
for vg in old.vertex_groups: low.vertex_groups.new(name=vg.name)
for md in old.modifiers:
    if md.type == 'ARMATURE': md.show_viewport = False
activate(low)
dt = low.modifiers.new("weights", 'DATA_TRANSFER'); dt.object = old; dt.use_vert_data = True
dt.data_types_verts = {'VGROUP_WEIGHTS'}; dt.vert_mapping = 'POLYINTERP_NEAREST'
dt.layers_vgroup_select_src = 'ALL'; dt.layers_vgroup_select_dst = 'NAME'
bpy.ops.object.modifier_apply(modifier=dt.name)
bpy.ops.object.mode_set(mode='WEIGHT_PAINT')
bpy.ops.object.vertex_group_smooth(group_select_mode='ALL', factor=.5, repeat=2)
bpy.ops.object.mode_set(mode='OBJECT')
bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)

bpy.data.objects.remove(raw); bpy.data.objects.remove(ref); bpy.data.objects.remove(mid); bpy.data.objects.remove(old)
low.name = old_name; low.data.name = old_name
low.parent = arm; low.matrix_parent_inverse = arm.matrix_world.inverted()
am = low.modifiers.new("Armature", 'ARMATURE'); am.object = arm
arm.data.pose_position = 'POSE'
for a in bpy.data.actions:
    a.name = a.name.split("|")[-1]; a.use_fake_user = True
sc.render.fps = 30; sc.render.fps_base = 1.0
print("ACTIONS", [(a.name, a.frame_range[:]) for a in bpy.data.actions])
deselect()
bpy.ops.export_scene.fbx(filepath=out_fbx, use_selection=False, object_types={'ARMATURE', 'MESH'},
                         add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True,
                         bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
                         bake_anim_simplify_factor=0.0, path_mode='STRIP', mesh_smooth_type='FACE',
                         use_armature_deform_only=False, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL')
print("WROTE", out_fbx)

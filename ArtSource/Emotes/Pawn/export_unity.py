# Exports one emote preview scene (Preview/<name>.blend, made by build_<name>.py) to the FBX Unity plays.
#
#   blender -b Preview/pawn_basic_march.blend --python export_unity.py -- <out.fbx>
#
# The game wears its own team material on this model (stripe-atlas UVs: body, hands/feet, eye, glint, blush), so:
#   * the eyes (and their glints) get their own bones EyeL / EyeR under the head - Unity turns, squashes and widens
#     them for the paid effects (spinning, squeezed shut, startled);
#   * the added arm pieces (tubes, elbows, biceps) get the body stripe's UV;
#   * the stage (floor, lights, cameras, clip armatures, marks) is left behind.
import bpy, bmesh, sys
from mathutils import Matrix, Vector

out = sys.argv[sys.argv.index("--") + 1]
HEAD = "mixamorig:Head"
EYE_STRIPES = {2, 3}          # eye, glint
BODY_UV = (0.0625, 0.5)       # middle of stripe 0

scene = bpy.context.scene

# ---------------------------------------------------------------- strip the stage
for o in list(bpy.data.objects):
    if o.type in ('CAMERA', 'LIGHT') or o.name.startswith("clip_") or o.name.startswith("Plane") \
            or o.name.startswith("Circle") or (o.type == 'EMPTY' and o.name.startswith("Target")):
        bpy.data.objects.remove(o, do_unlink=True)

arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
pawn = next(o for o in bpy.data.objects if o.type == 'MESH' and o.name == "Pawn")

# ---------------------------------------------------------------- arm pieces: body colour
for o in bpy.data.objects:
    if o.type != 'MESH' or o is pawn:
        continue
    if not any(m and m.name.startswith("Pawn") for m in o.data.materials):
        continue
    uv = o.data.uv_layers.active or o.data.uv_layers.new(name=pawn.data.uv_layers.active.name)
    for d in uv.data:
        d.uv = BODY_UV
    uv.name = pawn.data.uv_layers.active.name

# ---------------------------------------------------------------- eye bones
me = pawn.data
uvl = me.uv_layers.active.data
eye_verts = set()
for poly in me.polygons:
    stripes = {int(min(uvl[li].uv.x, 0.9999) * 8) for li in poly.loop_indices}
    if stripes <= EYE_STRIPES:
        eye_verts.update(poly.vertices)
if not eye_verts:
    raise SystemExit("no eye vertices found")

# left / right by world X (the pawn faces -Y: its left is +X)
world = {i: pawn.matrix_world @ me.vertices[i].co for i in eye_verts}
mid = sum(p.x for p in world.values()) / len(world)
sides = {"EyeL": [i for i, p in world.items() if p.x >= mid], "EyeR": [i for i, p in world.items() if p.x < mid]}

to_arm = arm.matrix_world.inverted()
centres = {}
for name, ids in sides.items():
    pts = [world[i] for i in ids]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    centres[name] = (lo + hi) * 0.5
    print("EYE", name, len(ids), tuple(round(v, 3) for v in centres[name]))

# the bones are added with the armature at rest (pose and object animation are kept as they are)
scene.frame_set(1)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT')
forward = (to_arm.to_3x3() @ Vector((0, -1, 0))).normalized()     # bone Y = out of the face: spin about it
length = 0.05 / arm.matrix_world.to_scale().x
for name, c in centres.items():
    eb = arm.data.edit_bones.new(name)
    eb.head = to_arm @ c
    eb.tail = eb.head + forward * length
    eb.parent = arm.data.edit_bones[HEAD]
    eb.use_connect = False
bpy.ops.object.mode_set(mode='OBJECT')

head_group = pawn.vertex_groups.get(HEAD)
for name, ids in sides.items():
    vg = pawn.vertex_groups.new(name=name)
    vg.add(ids, 1.0, 'REPLACE')
    head_group.remove(ids)
for pb in arm.pose.bones:
    if pb.name in sides:
        pb.rotation_mode = 'QUATERNION'

# ---------------------------------------------------------------- export
for o in bpy.data.objects:
    o.hide_viewport = False
    o.hide_set(False)
bpy.ops.export_scene.fbx(
    filepath=out, use_selection=False, object_types={'ARMATURE', 'MESH', 'EMPTY'},
    apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y',
    use_mesh_modifiers=True, add_leaf_bones=False, mesh_smooth_type='FACE',
    bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False,
    bake_anim_force_startend_keying=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.0,
    path_mode='STRIP', embed_textures=False)
print("EXPORTED", out, "frames", scene.frame_start, scene.frame_end,
      "objects", sorted(o.name for o in bpy.data.objects))

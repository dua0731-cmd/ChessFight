# R1038 (2027-01-01, Sword Fight's 나이트메어): the great horse of smoke behind the knight. The carriage yard's own horse
# (Assets/Resources/PawnRushCarriageYard/RcyHorse.fbx) posed three ways, thinned out and baked still, one mesh a pose:
#   NH_Rear   rearing up behind him as the night falls     NH_Leap   stretched out in the air     NH_Stomp   coming down on its fore hooves
# Vertex colour: R mane and tail, G the eyes, B how high on the figure (0 hooves .. 1 the top). Feet on z = 0, facing +Y (Unity +Z).
#   blender -b --factory-startup -P Tools/make-sword-night-horse.py -- <out.fbx> [<preview folder>]
import bpy, sys, math, os
from mathutils import Matrix, Vector
out, prev = (sys.argv[sys.argv.index('--') + 1:] + [None])[:2]
here = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.join(here, 'Assets/Resources/PawnRushCarriageYard/RcyHorse.fbx'))
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
src = bpy.data.objects['Horse_LOD0']
# degrees about the body's own left-right axis, each on top of its parent's: + lifts what points forward
POSES = {
    'NH_Rear': {'Root': 50, 'Neck': -6, 'Head': -34, 'Tail1': -30, 'Tail2': -10, 'Tail3': 10,
                'UpperArm.L': 84, 'Forearm.L': -96, 'Cannon.L': -28, 'Pastern.L': -30, 'UpperArm.R': 54, 'Forearm.R': -84, 'Cannon.R': -42, 'Pastern.R': -30,
                'Thigh.L': -20, 'Gaskin.L': -16, 'HindCannon.L': -2, 'HindPastern.L': -6, 'Thigh.R': -34, 'Gaskin.R': -10, 'HindCannon.R': -4, 'HindPastern.R': -4},
    'NH_Leap': {'Root': 6, 'Neck': -26, 'Head': 22, 'Tail1': -62, 'Tail2': -6, 'Tail3': 8,
                'UpperArm.L': 84, 'Forearm.L': -14, 'Cannon.L': -12, 'Pastern.L': -28, 'UpperArm.R': 80, 'Forearm.R': -34, 'Cannon.R': -30, 'Pastern.R': -30,
                'Thigh.L': -62, 'Gaskin.L': -8, 'HindCannon.L': -8, 'HindPastern.L': -36, 'Thigh.R': -44, 'Gaskin.R': -18, 'HindCannon.R': -14, 'HindPastern.R': -36},
    'NH_Stomp': {'Root': -20, 'Neck': 6, 'Head': -30, 'Tail1': -74, 'Tail2': -20, 'Tail3': 6,
                 'UpperArm.L': 34, 'Forearm.L': -10, 'Cannon.L': -4, 'Pastern.L': 6, 'UpperArm.R': 22, 'Forearm.R': -4, 'Cannon.R': 0, 'Pastern.R': 6,
                 'Thigh.L': 34, 'Gaskin.L': -62, 'HindCannon.L': 40, 'HindPastern.L': -40, 'Thigh.R': 18, 'Gaskin.R': -58, 'HindCannon.R': 36, 'HindPastern.R': -40},
}
CREST = {}
made = []
for name, turns in POSES.items():
    for pb in arm.pose.bones:
        pb.rotation_mode = 'QUATERNION'
        b = pb.bone.matrix_local.to_3x3()
        pb.matrix_basis = (b.inverted() @ Matrix.Rotation(math.radians(turns.get(pb.name, 0)), 3, 'X') @ b).to_4x4()
    bpy.context.view_layer.update()
    ev = src.evaluated_get(bpy.context.evaluated_depsgraph_get())
    me = bpy.data.meshes.new_from_object(ev)
    me.transform(src.matrix_world)
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    kind = [m.name.split('|')[-1].strip() for m in me.materials]
    hair, eye = me.attributes.new('hair', 'FLOAT', 'POINT'), me.attributes.new('eye', 'FLOAT', 'POINT')
    for p in me.polygons:
        k = kind[p.material_index]
        for v in p.vertices:
            if k == 'hair': hair.data[v].value = 1.0
            if k == 'eye': eye.data[v].value = 1.0
        p.material_index = 0
    me.materials.clear()
    for a in [a.name for a in me.color_attributes]: me.color_attributes.remove(me.color_attributes[a])
    for u in [u.name for u in me.uv_layers]: me.uv_layers.remove(me.uv_layers[u])
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    w = o.modifiers.new('w', 'WELD'); w.merge_threshold = 0.004
    d = o.modifiers.new('d', 'DECIMATE'); d.ratio = 0.24
    for m in ('w', 'd'): bpy.ops.object.modifier_apply(modifier=m)
    o.select_set(False)
    zs = [v.co.z for v in me.vertices]
    lo, hi = min(zs), max(zs)
    # (stand the figure on z = 0, its middle over the origin where the weight is: rearing on the hind hooves, stomping on the fore)
    low = [v.co for v in me.vertices if v.co.z < lo + 0.12]
    mid = sum((v.y for v in low), 0.0) / len(low) if name != 'NH_Leap' else sum(v.co.y for v in me.vertices) / len(me.vertices)
    shift = Vector((0, -mid, -lo))
    me.transform(Matrix.Translation(shift))
    col = me.color_attributes.new('Col', 'FLOAT_COLOR', 'POINT')
    for i, v in enumerate(me.vertices):
        col.data[i].color = (me.attributes['hair'].data[i].value, me.attributes['eye'].data[i].value, (v.co.z) / (hi - lo), 1)
    for a in ('hair', 'eye'): me.attributes.remove(me.attributes[a])
    me.color_attributes.active_color_index = 0
    for p in me.polygons: p.use_smooth = True
    pts = []
    for bone, ts in (('Neck', (0.0, 0.35, 0.7, 1.0)), ('Tail1', (0.0,)), ('Tail3', (1.0,)), ('Root', (0.0, 1.0)), ('Head', (0.3,)), ('Pastern.L', (1.0,)), ('Pastern.R', (1.0,)), ('HindPastern.L', (1.0,)), ('HindPastern.R', (1.0,))):
        pb = arm.pose.bones[bone]
        for t in ts: pts.append((bone, arm.matrix_world @ (pb.head.lerp(pb.tail, t)) + shift))
    me.calc_loop_triangles()
    print('POSE', name, 'tris', len(me.loop_triangles), 'tall %.2f' % (hi - lo), 'long %.2f' % (max(v.co.y for v in me.vertices) - min(v.co.y for v in me.vertices)))
    print('  POINTS', name, ' '.join('%s(%.2f,%.2f,%.2f)' % (n, -p.x, p.z, p.y) for n, p in pts))   # as Unity has them
    made.append(o)
for o in list(bpy.data.objects):
    if o not in made: bpy.data.objects.remove(o)
for o in made: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={'MESH'}, axis_forward='Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, mesh_smooth_type='OFF', colors_type='LINEAR', use_mesh_modifiers=False)
print('EXPORTED', out)
if prev:
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'VERTEX'
    sc.render.resolution_x, sc.render.resolution_y = 1500, 620
    for i, o in enumerate(made): o.location.x = 0; o.rotation_euler.z = math.radians(-90); o.location.x = i * 3.4
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = 10.6
    cam.location = (3.4, -12, 2.6); cam.rotation_euler = (math.radians(84), 0, 0)
    sc.render.filepath = os.path.join(prev, 'horse_poses.png'); bpy.ops.render.render(write_still=True)

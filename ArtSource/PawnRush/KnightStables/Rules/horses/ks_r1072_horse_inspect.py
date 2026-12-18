# Blender: import a rigged horse FBX, report mesh defects, render close-ups.
# blender -b -P inspect.py -- <fbx> <basecolor.png> <outdir> <tag>
import bpy, bmesh, sys, os, math
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
fbx, tex, out, tag = argv[:4]
os.makedirs(out, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx)

meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
arm = next((o for o in bpy.context.scene.objects if o.type == 'ARMATURE'), None)
print("OBJECTS", [(o.name, o.type) for o in bpy.context.scene.objects])
if arm:
    print("BONES", len(arm.data.bones), [b.name for b in arm.data.bones][:60])
    print("ACTIONS", [(a.name, a.frame_range[:]) for a in bpy.data.actions])
    arm.animation_data_clear() if False else None
    # rest pose for the pictures
    arm.data.pose_position = 'REST'

def stats(o):
    bm = bmesh.new(); bm.from_mesh(o.data)
    bm.edges.ensure_lookup_table()
    nonman = sum(1 for e in bm.edges if not e.is_manifold)
    boundary = sum(1 for e in bm.edges if e.is_boundary)
    sharp = sum(1 for e in bm.edges if e.is_manifold and e.calc_face_angle(0) > math.radians(100))
    seen = set(); islands = []
    for v in bm.verts:
        if v.index in seen: continue
        stack = [v]; n = 0; seen.add(v.index)
        while stack:
            x = stack.pop(); n += 1
            for e in x.link_edges:
                y = e.other_vert(x)
                if y.index not in seen: seen.add(y.index); stack.append(y)
        islands.append(n)
    tiny = sum(1 for f in bm.faces if f.calc_area() < 1e-7)
    print("MESH", o.name, "v", len(bm.verts), "f", len(bm.faces), "nonmanifold", nonman, "boundary", boundary,
          "sharp>100", sharp, "islands", sorted(islands, reverse=True)[:12], "degenerate", tiny,
          "vgroups", len(o.vertex_groups), "mats", [m.name if m else None for m in o.data.materials],
          "uvs", [u.name for u in o.data.uv_layers])
    bm.free()

for o in meshes: stats(o)

# clean score (geometry): open edges, sharp creases, paper-thin sheets, loose pieces
from mathutils.bvhtree import BVHTree
def score(o):
    bm = bmesh.new(); bm.from_mesh(o.data); bm.transform(o.matrix_world)
    bm.faces.ensure_lookup_table(); bm.normal_update()
    openE = sum(1 for e in bm.edges if not e.is_manifold)
    sharp = sum(1 for e in bm.edges if e.is_manifold and e.calc_face_angle(0) > math.radians(100))
    tree = BVHTree.FromBMesh(bm)
    area = thin = 0.0
    for f in bm.faces:
        a = f.calc_area(); area += a
        c = f.calc_center_median(); n = f.normal
        hit = tree.ray_cast(c - n * 1e-4, -n, .006)
        if hit[0] is not None: thin += a
    seen = set(); isl = 0
    for v in bm.verts:
        if v.index in seen: continue
        isl += 1; st = [v]; seen.add(v.index)
        while st:
            x = st.pop()
            for e in x.link_edges:
                y = e.other_vert(x)
                if y.index not in seen: seen.add(y.index); st.append(y)
    bm.free()
    thin_pct = 100 * thin / area
    pen = min(3, openE / 10) + min(2, sharp / 50) + min(4, thin_pct / 1.5) + min(1, (isl - 1) * .5)
    print("SCORE", o.name, "open", openE, "sharp", sharp, "thin%", round(thin_pct, 2), "islands", isl, "geo score", round(10 - pen, 1))
for o in meshes: score(o)

img = bpy.data.images.load(tex)
nimg = bpy.data.images.load(tex.replace("_BaseColor", "_Normal")) if os.path.exists(tex.replace("_BaseColor", "_Normal")) else None
if nimg: nimg.colorspace_settings.name = 'Non-Color'
for o in meshes:
    for m in o.data.materials:
        if m is None: continue
        m.use_nodes = True
        nt = m.node_tree
        bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
        if bsdf is None: continue
        ti = nt.nodes.new("ShaderNodeTexImage"); ti.image = img
        nt.links.new(ti.outputs[0], bsdf.inputs["Base Color"])
        if nimg:
            tn = nt.nodes.new("ShaderNodeTexImage"); tn.image = nimg
            nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(tn.outputs[0], nm.inputs["Color"]); nt.links.new(nm.outputs[0], bsdf.inputs["Normal"])
        bsdf.inputs["Roughness"].default_value = .6

sc = bpy.context.scene
engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items]
sc.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in engines else engines[0]
sc.render.resolution_x = 800; sc.render.resolution_y = 600
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (.55, .6, .7, 1)
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", 'SUN')); sc.collection.objects.link(sun)
sun.data.energy = 3.5; sun.rotation_euler = (math.radians(50), 0, math.radians(35))

dg = bpy.context.evaluated_depsgraph_get()
pts = []
for o in meshes:
    e = o.evaluated_get(dg)
    pts += [o.matrix_world @ v.co for v in e.data.vertices]
lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
size = hi - lo; c = (lo + hi) / 2
print("BOUNDS", tuple(lo), tuple(hi))
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.lens = 50

def shot(name, target, direction, dist):
    d = Vector(direction).normalized()
    cam.location = target + d * dist
    cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = os.path.join(out, f"{tag}_{name}.png")
    bpy.ops.render.render(write_still=True)

pts.sort(key=lambda p: -p.z)
head = sum(pts[:300], Vector()) / 300
print("HEAD", tuple(head), "SIZE", tuple(size))
long_x = size.x > size.y
shot("full_side", c, (0, -1, .15) if long_x else (1, 0, .15), max(size) * 1.7)
shot("full_34", c, (.7, -.7, .3) if long_x else (.7, .7, .3), max(size) * 1.7)
for a in [0, 60, 120, 180, 240, 300]:
    r = math.radians(a)
    shot(f"head_{a}", head + Vector((0, 0, -.2)), (math.cos(r), math.sin(r), .25), 1.4)
neck = head + (c - head) * .5
for a in [0, 90, 180, 270]:
    r = math.radians(a)
    shot(f"neck_{a}", neck, (math.cos(r), math.sin(r), .1), 1.5)

# posed: the middle and a quarter of each clip, from the side
if arm and len(argv) > 4 and argv[4] == "pose":
    arm.data.pose_position = 'POSE'
    for a in bpy.data.actions:
        arm.animation_data.action = a
        f0, f1 = a.frame_range
        for k, f in enumerate([f0 + (f1 - f0) * .3, f0 + (f1 - f0) * .6]):
            sc.frame_set(int(f))
            shot(f"pose_{a.name.split('|')[-1]}_{k}", c, (.6, -.75, .25) if long_x else (.75, .6, .25), max(size) * 1.8)

# Sword skins Set2: first look at a Tripo FBX - parts, faces, materials, size - and orthographic renders
# (front / back / side, once with its own colours, once with one random colour per part) for the check against
# the sheets. Run: blender -b --python inspect_tripo.py -- <path to fbx> <out dir>
import bpy, sys, os, math, mathutils
args = sys.argv[sys.argv.index("--") + 1:]
FBX, OUT = args[0], args[1]
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=FBX)
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
lines = []
tot = 0
lo = mathutils.Vector((1e9,) * 3); hi = -lo
for o in meshes:
    f = len(o.data.polygons); tot += f
    for c in o.bound_box:
        w = o.matrix_world @ mathutils.Vector(c)
        lo = mathutils.Vector(map(min, lo, w)); hi = mathutils.Vector(map(max, hi, w))
    mats = [m.name for m in o.data.materials if m]
    imgs = sorted({n.image.name for m in o.data.materials if m and m.use_nodes for n in m.node_tree.nodes
                   if n.type == 'TEX_IMAGE' and n.image})
    lines.append(f"{o.name}: faces {f}, verts {len(o.data.vertices)}, mats {mats}, images {imgs}")
size = hi - lo
lines.insert(0, f"file {os.path.basename(FBX)}: mesh objects {len(meshes)}, faces {tot}, "
                f"size x {size.x:.4f} y {size.y:.4f} z {size.z:.4f}")
for img in bpy.data.images:
    if img.size[0]:
        lines.append(f"image {img.name}: {img.size[0]}x{img.size[1]}")
# loose pieces per object (Tripo parts may be one object with many islands)
import bmesh
isl_total = 0
for o in meshes:
    bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table()
    seen = set(); n = 0
    for v in bm.verts:
        if v.index in seen: continue
        n += 1; stack = [v]; seen.add(v.index)
        while stack:
            x = stack.pop()
            for e in x.link_edges:
                y = e.other_vert(x)
                if y.index not in seen: seen.add(y.index); stack.append(y)
    isl_total += n; bm.free()
lines.append(f"loose pieces in all objects: {isl_total}")
open(os.path.join(OUT, "inspect.txt"), "w", encoding="utf-8").write("\n".join(lines) + "\n")
print("\n".join(lines))

# axes: long = sword length, smallest = thickness (front camera looks along it)
ax = sorted(range(3), key=lambda i: size[i])
thin, mid, long_ = ax
ctr = (lo + hi) / 2
sc = bpy.context.scene
try:
    sc.render.engine = 'BLENDER_WORKBENCH'
except TypeError as e:
    print(e)
sh = sc.display.shading
sh.light = 'STUDIO'; sh.show_specular_highlight = True
sc.render.resolution_x = 700; sc.render.resolution_y = 1400
sc.render.film_transparent = False
sc.world = bpy.data.worlds.new("w") if not sc.world else sc.world
sc.display_settings.display_device = 'sRGB'
cam_data = bpy.data.cameras.new("cam"); cam_data.type = 'ORTHO'
cam_data.ortho_scale = size[long_] * 1.08
cam = bpy.data.objects.new("cam", cam_data); sc.collection.objects.link(cam); sc.camera = cam
def unit(i, s=1.0):
    v = mathutils.Vector((0, 0, 0)); v[i] = s; return v
up = unit(long_)
views = {"front": unit(thin, -1), "back": unit(thin, 1), "side": unit(mid, 1)}
for mode in ("TEXTURE", "RANDOM"):
    sh.color_type = mode
    for name, d in views.items():
        cam.location = ctr + d * (size.length * 2)
        look = (ctr - cam.location).normalized()
        cam.rotation_euler = look.to_track_quat('-Z', 'Y').to_euler()
        # roll so the sword's length runs up the picture
        q = look.to_track_quat('-Z', 'Y')
        cam_up = q @ mathutils.Vector((0, 1, 0))
        ang = cam_up.angle(up)
        cross = cam_up.cross(up)
        if cross.dot(look) > 0: ang = -ang
        cam.rotation_euler = (mathutils.Quaternion(look, -ang) @ q).to_euler() if ang else q.to_euler()
        cam_data.clip_end = size.length * 10
        sc.render.filepath = os.path.join(OUT, f"{mode.lower()}_{name}.png")
        bpy.ops.render.render(write_still=True)

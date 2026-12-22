# Sword skins Set2: front / back / side renders of a painted model (<Piece>/<piece>_skin2_painted.blend) under a
# plain sun + sky in Eevee, framed like the concept sheets (the sword's height fills the picture), for the side by
# side check against the sheet. Light kept modest: Set1's first preview lit about twice brighter than SwordFight.unity.
# Run: blender -b <blend> --python tools/preview_painted.py -- <out dir> [hilt]
import bpy, sys, os, math, mathutils
args = sys.argv[sys.argv.index("--") + 1:]
OUT = args[0]; MODE = args[1] if len(args) > 1 else ""; HILT = MODE == "hilt"; BLADE = MODE == "blade"
os.makedirs(OUT, exist_ok=True)
sc = bpy.context.scene
for eng in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
    try: sc.render.engine = eng; break
    except TypeError: pass
sc.view_settings.view_transform = 'Standard'
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
lo = mathutils.Vector((1e9,) * 3); hi = -lo
for o in meshes:
    for c in o.bound_box:
        w = o.matrix_world @ mathutils.Vector(c); lo = mathutils.Vector(map(min, lo, w)); hi = mathutils.Vector(map(max, hi, w))
world = bpy.data.worlds.new("sky"); sc.world = world; world.use_nodes = True
bg = next(n for n in world.node_tree.nodes if n.type == 'BACKGROUND')
bg.inputs[1].default_value = 0.55
# Sky over a darker ground, so polished metal shows a horizon line and reads apart from white porcelain.
nt = world.node_tree
tc = nt.nodes.new("ShaderNodeTexCoord"); sp = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(tc.outputs["Generated"], sp.inputs[0])
mr = nt.nodes.new("ShaderNodeMapRange"); mr.inputs["From Min"].default_value = -1.0; nt.links.new(sp.outputs["Z"], mr.inputs["Value"])
ramp = nt.nodes.new("ShaderNodeValToRGB"); nt.links.new(mr.outputs["Result"], ramp.inputs["Fac"])
ramp.color_ramp.elements[0].position = 0.40; ramp.color_ramp.elements[0].color = (0.16, 0.15, 0.14, 1)
ramp.color_ramp.elements[1].position = 0.75; ramp.color_ramp.elements[1].color = (0.70, 0.78, 0.92, 1)
e = ramp.color_ramp.elements.new(0.52); e.color = (0.85, 0.86, 0.88, 1)
nt.links.new(ramp.outputs["Color"], bg.inputs[0])
# The world's Generated coordinate is the view direction (-1..1), mapped to 0..1: 0.5 is the horizon.
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", 'SUN')); sc.collection.objects.link(sun)
sun.data.energy = 2.6; sun.data.angle = math.radians(3)
sun.rotation_euler = (math.radians(50), math.radians(-25), math.radians(-30))
cam_d = bpy.data.cameras.new("cam"); cam_d.type = 'ORTHO'; cam_d.clip_end = 20
cam = bpy.data.objects.new("cam", cam_d); sc.collection.objects.link(cam); sc.camera = cam
za, zb = (0.0, 0.5) if HILT else (0.47, 1.0) if BLADE else (0.62, 0.90) if MODE == "zoom" else (lo.z, hi.z)
W, H = (1000, 1000) if HILT else (760, 1300) if BLADE else (520, 1000) if MODE == "zoom" else (700, 1400)
sc.render.resolution_x, sc.render.resolution_y = W, H
sc.render.film_transparent = False
span = (zb - za) * 1.04 if MODE == "zoom" else max((zb - za) * 1.04, (hi.x - lo.x) * 1.04 * H / W)
if MODE[:1] == "z" and MODE[1:2].isdigit():                                          # "z<low>-<high>": a close-up of that height range
    za, zb = (float(v) for v in MODE[1:].split("-")); W, H = 800, 800
    sc.render.resolution_x, sc.render.resolution_y = W, H; span = (zb - za) * 1.04
cam_d.ortho_scale = span
zc = (za + zb) / 2; xc = (lo.x + hi.x) / 2; yc = (lo.y + hi.y) / 2
for name, d in (("front", (0, -1, 0)), ("back", (0, 1, 0)), ("side", (1, 0, 0))):
    d = mathutils.Vector(d)
    cam.location = mathutils.Vector((xc, yc, zc)) + d * 3.0
    cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = os.path.join(OUT, f"{MODE + '_' if MODE else ''}{name}.png")
    bpy.ops.render.render(write_still=True)
print("DONE", OUT)

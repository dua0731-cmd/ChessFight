# Sword skins Set2: the exported game models (<Piece>/Export/<Name>.fbx) each beside its piece's default sword
# (Assets/Resources/SwordFightSwords/<Piece>.fbx), both imported the same way, front view, with lines at the default's
# tip and at the hand (default's lowest point + knob) - to check the fit before Unity.
# Run: blender -b --python tools/lineup_game.py -- <out.png>
import bpy, sys, os, math, mathutils, glob
OUT = sys.argv[sys.argv.index("--") + 1]
HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
PIECES = ["King", "Queen", "Rook", "Bishop", "Knight"]
KNOB = {"Rook": 0.14}
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
for eng in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
    try: sc.render.engine = eng; break
    except TypeError: pass
sc.view_settings.view_transform = 'Standard'
def load(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    objs = [o for o in bpy.data.objects if o not in before and o.type == 'MESH']
    return objs
def bounds(objs):
    lo = mathutils.Vector((1e9,) * 3); hi = -lo
    for o in objs:
        for v in o.data.vertices:
            w = o.matrix_world @ v.co; lo = mathutils.Vector(map(min, lo, w)); hi = mathutils.Vector(map(max, hi, w))
    return lo, hi
def line(name, x0, x1, z, rgb):
    me = bpy.data.meshes.new(name); me.from_pydata([(x0, -0.5, z - 0.002), (x1, -0.5, z - 0.002), (x1, -0.5, z + 0.002), (x0, -0.5, z + 0.002)], [], [(0, 1, 2, 3)])
    m = bpy.data.materials.new(name); m.use_nodes = True
    e = m.node_tree.nodes.new("ShaderNodeEmission"); e.inputs[0].default_value = (*rgb, 1)
    out = next(n for n in m.node_tree.nodes if n.type == 'OUTPUT_MATERIAL'); m.node_tree.links.new(e.outputs[0], out.inputs[0])
    me.materials.append(m); o = bpy.data.objects.new(name, me); sc.collection.objects.link(o)
x = 0.0; allz = []
for p in PIECES:
    fbx = glob.glob(os.path.join(HERE, p, "Export", "*.fbx"))
    dflt = os.path.join(ROOT, "Assets", "Resources", "SwordFightSwords", f"{p}.fbx")
    if not fbx or not os.path.exists(dflt): print("skip", p); continue
    pair = []
    for path in (dflt, fbx[0]):
        objs = load(path); lo, hi = bounds(objs)
        for o in objs: o.location.x += x - (lo.x + hi.x) / 2
        pair.append((lo, hi)); x += (hi.x - lo.x) + 0.12
    (dlo, dhi), (slo, shi) = pair
    x0 = x - (shi.x - slo.x) - (dhi.x - dlo.x) - 0.30; x1 = x - 0.10
    line(f"{p}_tip", x0, x1, dhi.z, (0.1, 0.8, 0.2)); line(f"{p}_hand", x0, x1, dlo.z + KNOB.get(p, 0.095), (0.1, 0.5, 1.0))
    print(f"LINEUP {p}: default z {dlo.z:.4f}..{dhi.z:.4f}  skin z {slo.z:.4f}..{shi.z:.4f}")
    allz += [dlo.z, dhi.z, slo.z, shi.z]; x += 0.25
world = bpy.data.worlds.new("w"); sc.world = world; world.use_nodes = True
next(n for n in world.node_tree.nodes if n.type == 'BACKGROUND').inputs[1].default_value = 0.8
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", 'SUN')); sc.collection.objects.link(sun)
sun.data.energy = 2.4; sun.rotation_euler = (math.radians(50), math.radians(-25), math.radians(-30))
cam_d = bpy.data.cameras.new("cam"); cam_d.type = 'ORTHO'
cam = bpy.data.objects.new("cam", cam_d); sc.collection.objects.link(cam); sc.camera = cam
zlo, zhi = min(allz), max(allz); w = x; h = (zhi - zlo) * 1.08
sc.render.resolution_x = 2400; sc.render.resolution_y = max(400, int(2400 * h / w))
cam_d.ortho_scale = max(w, h * sc.render.resolution_x / sc.render.resolution_y) * 1.02
cam.location = (w / 2 - 0.12, -5, (zlo + zhi) / 2); cam.rotation_euler = (math.radians(90), 0, 0)
sc.render.filepath = OUT; bpy.ops.render.render(write_still=True); print("DONE", OUT)

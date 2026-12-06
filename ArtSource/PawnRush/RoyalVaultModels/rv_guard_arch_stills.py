# Stills of the guard treasure arch (rv_guard_arch_model.py) for the user to judge before it goes into Unity.
#   alone    the door on a stretch of navy wall over the coin floor, from the picture's angle, the front and the side
#   hall     the door in the hall (rv_v9_hall.blend1) under the first west guard's niche, from the coin towers
#   & "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b --factory-startup --python ArtSource/PawnRush/RoyalVaultModels/rv_guard_arch_stills.py -- <tag> [alone|hall|both]
# writes stills/guard_arch/<tag>_*.png. The lights here stand in for the ones Unity code will add.
import bpy, math, os, sys
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
TEX = os.path.join(ROOT, "Assets", "Art", "RoyalVault", "Textures")
ARCH = os.path.join(HERE, "rv_guard_arch.blend")
HALL = os.path.join(HERE, "rv_v9_hall.blend1")
OUTDIR = os.path.join(HERE, "stills", "guard_arch")
os.makedirs(OUTDIR, exist_ok=True)
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
TAG = argv[0] if argv else "v1"
MODE = argv[1] if len(argv) > 1 else "both"

# the first west guard's bay (between the pilasters at game z 24.0 and 33.8), the skirting's front at x -12.4, the floor at -9
BAY_Z, WALL_X, FLOOR_Y = 28.9, -12.4, -9.0
HALF, SPRING = 3.3, 6.2   # rv_guard_arch_model.py's opening


def engine(scene):
    for e in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
        try:
            scene.render.engine = e
            break
        except TypeError:
            pass
    scene.render.resolution_x, scene.render.resolution_y = 1600, 900
    ee = scene.eevee
    for attr, val in (("taa_render_samples", 64), ("use_shadows", True), ("use_raytracing", True)):
        if hasattr(ee, attr):
            setattr(ee, attr, val)
    scene.view_settings.view_transform = "AgX"


def tex_material(name, albedo, normal, metallic, rough, scale, glow=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Metallic"].default_value = metallic
    b.inputs["Roughness"].default_value = rough
    tc = nt.nodes.new("ShaderNodeTexCoord")
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (scale, scale, scale)
    nt.links.new(tc.outputs["Object"], mp.inputs["Vector"])
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = bpy.data.images.load(os.path.join(TEX, albedo), check_existing=True)
    t.projection = "BOX"
    nt.links.new(mp.outputs["Vector"], t.inputs["Vector"])
    nt.links.new(t.outputs["Color"], b.inputs["Base Color"])
    if glow:   # RV_CoinFloor's own emission (RoyalVaultGoldFloor.floorGlow)
        nt.links.new(t.outputs["Color"], b.inputs["Emission Color"])
        b.inputs["Emission Strength"].default_value = glow
    if normal:
        tn = nt.nodes.new("ShaderNodeTexImage")
        tn.image = bpy.data.images.load(os.path.join(TEX, normal), check_existing=True)
        tn.image.colorspace_settings.name = "Non-Color"
        tn.projection = "BOX"
        nt.links.new(mp.outputs["Vector"], tn.inputs["Vector"])
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(tn.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], b.inputs["Normal"])
    return m


def plane(name, corners, mat):
    me = bpy.data.meshes.new(name)
    me.from_pydata(corners, [], [list(range(len(corners)))])
    me.materials.append(mat)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def cutter(name, at, yaw, half, spring):
    """The hole the door needs in the hall's wall: its opening (a little wider, the jambs hide the edge) from just in front of
    the skirting to well behind the wall."""
    import bmesh
    bm = bmesh.new()
    n = 24
    prof = [(-half, -.05), (half, -.05)] + [(half * math.cos(math.pi * i / n), spring + half * math.sin(math.pi * i / n)) for i in range(n + 1)]
    front = [bm.verts.new((.08, y, z)) for y, z in prof]
    back = [bm.verts.new((-3.0, y, z)) for y, z in prof]
    bm.faces.new(front[::-1])
    bm.faces.new(back)
    k = len(prof)
    for i in range(k):
        j = (i + 1) % k
        bm.faces.new([front[i], front[j], back[j], back[i]])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    ob = bpy.data.objects.new(name, me)
    ob.location = at
    ob.rotation_euler = (0, 0, yaw)
    ob.display_type = "WIRE"
    ob.hide_render = True
    bpy.context.scene.collection.objects.link(ob)
    return ob


def cut(targets, cutters):
    for t in targets:
        for c in cutters:
            m = t.modifiers.new("hole " + c.name, "BOOLEAN")
            m.operation = "DIFFERENCE"
            m.solver = "EXACT"
            m.object = c
            if hasattr(m, "use_hole_tolerant"):
                m.use_hole_tolerant = True


def punch(ob, at, yaw, half, top, back=-1.6, front=.12):
    """Cut the door's hole out of a hall mesh: slice it on the opening's sides and top, then drop every face whose middle
    lies in the box (the skirting, its gold rails, the navy wall). The arch's ring and jambs cover the square corners."""
    import bmesh
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    to_local = (Matrix.Translation(at) @ Matrix.Rotation(yaw, 4, "Z")).inverted() @ ob.matrix_world
    to_mesh = to_local.inverted()
    planes = [((0, half, 0), (0, 1, 0)), ((0, -half, 0), (0, 1, 0)), ((0, 0, top), (0, 0, 1)), ((0, 0, .02), (0, 0, 1))]
    for co, no in planes:
        co_m = to_mesh @ Vector(co)
        no_m = (to_mesh.to_3x3() @ Vector(no)).normalized()
        geom = list(bm.verts) + list(bm.edges) + list(bm.faces)
        bmesh.ops.bisect_plane(bm, geom=geom, plane_co=co_m, plane_no=no_m)
    gone = []
    for f in bm.faces:
        c = to_local @ f.calc_center_median()
        if back < c.x < front and abs(c.y) < half and .02 < c.z < top:
            gone.append(f)
    bmesh.ops.delete(bm, geom=gone, context="FACES")
    bm.to_mesh(me)
    bm.free()
    print("[RVG punch]", ob.name, len(gone), "faces")


def append_arch():
    with bpy.data.libraries.load(ARCH, link=False) as (src, dst):
        dst.collections = [c for c in src.collections if c == "RVG guard arch"]
    return dst.collections[0]


def place(col, at, yaw):
    """A collection instance of the door at `at` (Blender coordinates), turned `yaw` about Z."""
    e = bpy.data.objects.new("RVG door", None)
    e.instance_type = "COLLECTION"
    e.instance_collection = col
    e.location = at
    e.rotation_euler = (0, 0, yaw)
    bpy.context.scene.collection.objects.link(e)
    return e


def light(name, kind, at, energy, colour, size=.3, rot=None):
    ld = bpy.data.lights.new(name, kind)
    ld.energy = energy
    ld.color = colour
    if kind in ("POINT", "SPOT"):
        ld.shadow_soft_size = size
    if kind == "AREA":
        ld.size = size
    ob = bpy.data.objects.new(name, ld)
    ob.location = at
    if rot:
        ob.rotation_euler = rot
    bpy.context.scene.collection.objects.link(ob)
    return ob


def world(colour, strength):
    w = bpy.data.worlds.new("dim") if bpy.context.scene.world is None else bpy.context.scene.world
    w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs["Color"].default_value = (*colour, 1)
    bg.inputs["Strength"].default_value = strength
    bpy.context.scene.world = w


cam = None


def shot(name, pos, target, lens=28):
    global cam
    scene = bpy.context.scene
    if cam is None:
        cd = bpy.data.cameras.new("still")
        cam = bpy.data.objects.new("still", cd)
        scene.collection.objects.link(cam)
    cam.data.lens = lens
    cam.location = Vector(pos)
    cam.rotation_euler = (Vector(target) - cam.location).to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam
    scene.render.filepath = os.path.join(OUTDIR, "%s_%s.png" % (TAG, name))
    bpy.ops.render.render(write_still=True)
    print("[RVG still]", scene.render.filepath)


def door_lights(origin, yaw):
    """The warm glow the door will get in Unity: one inside the mouth, one low over the spill."""
    c, s = math.cos(yaw), math.sin(yaw)
    def at(x, y, z): return (origin[0] + c * x - s * y, origin[1] + s * x + c * y, origin[2] + z)
    light("mouth glow", "POINT", at(.4, 0, 2.4), 150, (1, .62, .26), .5)
    light("spill glow", "POINT", at(4.2, 0, 1.6), 400, (1, .72, .36), .8)


def alone():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    engine(scene)
    col = append_arch()
    place(col, (0, 0, 0), 0)
    navy = tex_material("wall", "RV_WallNavy_Albedo.png", "RV_WallNavy_Normal.png", 0, .8, .25)
    coins = tex_material("floor", "RV_CoinFloor_Albedo.png", "RV_CoinFloor_Normal.png", .7, .25, .25, .35)
    bpy.ops.mesh.primitive_cube_add(size=1, location=(-.45, 0, 7))
    wall = bpy.context.active_object
    wall.name = "wall"
    wall.scale = (.9, 24, 14)
    wall.data.materials.append(navy)
    cut([wall], [cutter("hole", (0, 0, 0), 0, HALF + .05, SPRING)])
    wall.scale = (.9, 30, 18)
    wall.location.z = 9
    plane("floor", [(0, -12, .005), (0, 12, .005), (12, 12, .005), (12, -12, .005)][::-1], coins)
    world((.03, .035, .07), .6)
    door_lights((0, 0, 0), 0)
    light("pit gold", "AREA", (6, 0, .3), 500, (1, .7, .35), 8, rot=(math.radians(-90), 0, 0))
    light("cool top", "AREA", (8, 2, 12), 220, (.7, .78, 1), 6, rot=(math.radians(35), 0, math.radians(70)))
    shot("alone_picture", (13, 9.5, 7.6), (-.6, -.6, 3.8), 24)
    shot("alone_front", (19, 0, 5.4), (0, 0, 5.2), 30)
    shot("alone_side", (10.5, -13.5, 5.2), (0, 0, 4.2), 28)


def hall():
    global cam
    bpy.ops.wm.open_mainfile(filepath=HALL)
    cam = None   # the last file's camera is gone with it
    scene = bpy.context.scene
    engine(scene)
    col = append_arch()
    # Blender here: x = game x, y = game z, z = game y. The west wall faces +x.
    place(col, (WALL_X, BAY_Z, FLOOR_Y), 0)
    place(col, (-WALL_X, BAY_Z, FLOOR_Y), math.pi)
    for o in [o for o in bpy.data.objects if o.type == "MESH" and o.name.startswith("RV9 ")]:
        punch(o, (WALL_X, BAY_Z, FLOOR_Y), 0, HALF + .05, SPRING + HALF + .05)
        punch(o, (-WALL_X, BAY_Z, FLOOR_Y), math.pi, HALF + .05, SPRING + HALF + .05)
    coins = tex_material("floor", "RV_CoinFloor_Albedo.png", "RV_CoinFloor_Normal.png", .7, .25, .25, .35)
    plane("coin floor", [(-13, 0.6, FLOOR_Y + .03), (13, 0.6, FLOOR_Y + .03), (13, 70, FLOOR_Y + .03), (-13, 70, FLOOR_Y + .03)], coins)
    world((.03, .035, .07), .5)
    door_lights((WALL_X, BAY_Z, FLOOR_Y), 0)
    door_lights((-WALL_X, BAY_Z, FLOOR_Y), math.pi)
    for z in (12, 43):
        light("pit %d" % z, "POINT", (0, z, FLOOR_Y + 1.5), 2500, (1, .7, .34), 1.5)
    light("cool top", "SUN", (0, 0, 30), 1.2, (.7, .75, 1), rot=(math.radians(30), 0, math.radians(-60)))
    # from a coin tower in the middle (players stand about game y 0 .. 4)
    shot("hall_from_tower", (-1.5, 16.5, 2.5), (WALL_X + .5, BAY_Z + 1.5, FLOOR_Y + 2.6), 24)
    shot("hall_down", (-5.5, 20.5, 3.5), (WALL_X + 1, BAY_Z, FLOOR_Y + 2.0), 24)
    shot("hall_across", (9, BAY_Z, 1), (WALL_X, BAY_Z, FLOOR_Y + 4.6), 24)


if MODE in ("alone", "both"):
    alone()
if MODE in ("hall", "both"):
    hall()

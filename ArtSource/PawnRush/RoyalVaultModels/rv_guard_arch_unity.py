# The guard treasure arch into Unity (the user 12-02: "아치문 Unity에 넣어", after "이 크기로" and the navy stone v8).
#   hall   cuts the two doors' holes out of the hall's shell: Assets/Resources/RoyalVault/Models/Hall/RvHall.fbx is read
#          back from unity_src/RvHall_uncut.fbx (a copy of the shell as rv_v9_hall_model.py last exported it, kept the first
#          time this runs), every face whose middle lies in a door's hole goes (sliced first on the hole's sides and top,
#          only the faces round the door), and the shell is written again with rv_kit.export's settings. Whenever
#          rv_v9_hall_model.py exports RvHall again, copy that FBX to unity_src/RvHall_uncut.fbx and run this again.
#   arch   rv_guard_arch.blend's door as one model: Models/Hall/RvGuardArch.fbx with two LOD levels (RvGuardArch_LOD0/1),
#          its slots named "RV | <slot>" for RoyalVaultDressing's library (arch_stone, arch_stone_inside, chest_red,
#          chest_inside, sapphire, amethyst are new: RV_ArchStone*.mat ... ; the coins drawn with "gold").
# The doors (RoyalVaultDressing.GuardArch.cs, the same numbers; 12-02 (5) the user: "각 벽에 3개씩 해서 총 6개"): under each
# of the three guard bays on both walls, centred between the bay's pilasters (rv_v9_hall_model.py PILS 21.8, 36.0, 48.7,
# 59.5), the door's origin on the floor (CutY -9) at the skirting's front, x -+12.4, its +X into the pit. The pilasters'
# bases (1.83 m either side of their middles, 3 m over the floor) leave 10.5, 9.0 and 7.1 m: the first bay's door is the
# size the user chose ("이 크기로", 8.9 m over its stones), the others the same door scaled to keep its 0.8 m clear.
#   & "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b --factory-startup --python ArtSource/PawnRush/RoyalVaultModels/rv_guard_arch_unity.py -- hall arch
import bpy, bmesh, math, os, shutil, sys
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
HALL_DIR = os.path.join(ROOT, "Assets", "Resources", "RoyalVault", "Models", "Hall")
HALL_FBX = os.path.join(HALL_DIR, "RvHall.fbx")
UNCUT = os.path.join(HERE, "unity_src", "RvHall_uncut.fbx")
ARCH_BLEND = os.path.join(HERE, "rv_guard_arch.blend")
ARCH_FBX = os.path.join(HALL_DIR, "RvGuardArch.fbx")
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []

WALL_X, FLOOR_Y = -12.4, -9.0
BAYS = [(28.9, 1.0), (42.35, .93), (54.1, .71)]           # (section z, scale): RoyalVaultDressing.GuardArches
DOORS = [((sx * WALL_X, z, FLOOR_Y), yaw, k) for sx, yaw in ((1, 0.0), (-1, math.pi)) for z, k in BAYS]   # Blender: x, y = z, z = y
# rv_guard_arch_model.py's opening and its hole (hole_outline), in the door's own (unscaled) frame
HALF, SPRING = 3.3, 6.2
HOLE_HALF, HOLE_R, HOLE_ARC = HALF + .05, HALF + .6, 12
HOLE_BACK, HOLE_FRONT = -1.0, .12             # through the skirting and the wall's navy face, not its outer face
LOD1 = .3                                     # the far level: this share of the near one's triangles
RENAME = {"RVG | sleeve": "RV | wall_navy","RVG | arch_stone": "RV | arch_stone", "RVG | arch_stone_inside": "RV | arch_stone_inside",
          "RVG | chest_red": "RV | chest_red", "RVG | chest_inside": "RV | chest_inside",
          "RVG | sapphire": "RV | sapphire", "RVG | amethyst": "RV | amethyst", "RV | gold_coin": "RV | gold"}


def export(objs, path):
    """rv_kit.export's FBX: every face a triangle (Blender's own cut of the n-gons), -Z forward, Y up, flat faces."""
    mods = []
    for o in objs:
        m = o.modifiers.new("export triangulate", "TRIANGULATE")
        m.quad_method = m.ngon_method = "BEAUTY"
        mods.append((o, m))
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y", bake_anim=False,
                             use_mesh_modifiers=True, mesh_smooth_type="FACE", add_leaf_bones=False, path_mode="AUTO",
                             embed_textures=False, colors_type="LINEAR")
    for o, m in mods:
        o.modifiers.remove(m)
    print("[RVG unity] wrote", path, sum(len(o.data.loop_triangles) for o in objs if o.data.calc_loop_triangles() is None), "tris")


def flat(o):
    """Faces flat and no custom normals: the shell is all flat (rv_kit), so its normals come out as they went in."""
    with bpy.context.temp_override(object=o, active_object=o, selected_objects=[o], selected_editable_objects=[o]):
        if o.data.has_custom_normals:
            bpy.ops.mesh.customdata_custom_splitnormals_clear()
    for p in o.data.polygons:
        p.use_smooth = False


def hole_outline():
    arc = [(HOLE_R * math.cos(math.pi * i / HOLE_ARC), SPRING + HOLE_R * math.sin(math.pi * i / HOLE_ARC)) for i in range(HOLE_ARC + 1)]
    return [(HOLE_HALF, 0.0), (HOLE_HALF, SPRING)] + arc + [(-HOLE_HALF, SPRING), (-HOLE_HALF, 0.0)]


def inside(y, z, ol):
    """(y, z) in the outline (even-odd)."""
    hit = False
    for i in range(len(ol)):
        (y0, z0), (y1, z1) = ol[i], ol[(i + 1) % len(ol)]
        if (z0 > z) != (z1 > z) and y < y0 + (z - z0) * (y1 - y0) / (z1 - z0):
            hit = not hit
    return hit


def punch(ob, at, yaw, k):
    """The door's hole out of a shell mesh: the faces round it (their boxes reach the hole) sliced along every edge of
    the outline (its sides, the springing step, the arc's chords, its foot), then every face whose middle lies in it,
    between HOLE_BACK and HOLE_FRONT, dropped (the cream skirting, its gold rails and frames, the navy wall)."""
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    to_local = (Matrix.Translation(at) @ Matrix.Rotation(yaw, 4, "Z") @ Matrix.Scale(k, 4)).inverted() @ ob.matrix_world
    to_mesh = to_local.inverted()
    ol = hole_outline()
    lo, hi = Vector((HOLE_BACK - .3, -HOLE_R - .3, -.3)), Vector((HOLE_FRONT + .3, HOLE_R + .3, SPRING + HOLE_R + .3))

    def near(f):
        p = [to_local @ v.co for v in f.verts]
        return all(min(q[i] for q in p) <= hi[i] and max(q[i] for q in p) >= lo[i] for i in range(3))

    planes = [((0, 0, .02), (0, 0, 1))]
    for i in range(len(ol) - 1):
        (y0, z0), (y1, z1) = ol[i], ol[i + 1]
        planes.append(((0, y0, z0), (0, z1 - z0, -(y1 - y0))))
    for co, no in planes:
        faces = [f for f in bm.faces if near(f)]
        edges = list({e for f in faces for e in f.edges})
        verts = list({v for f in faces for v in f.verts})
        bmesh.ops.bisect_plane(bm, geom=verts + edges + faces, plane_co=to_mesh @ Vector(co),
                               plane_no=(to_mesh.to_3x3().inverted().transposed() @ Vector(no)).normalized())
    gone = []
    for f in bm.faces:
        c = to_local @ f.calc_center_median()
        if HOLE_BACK < c.x < HOLE_FRONT and c.z > .02 and inside(c.y, c.z, ol):
            gone.append(f)
    bmesh.ops.delete(bm, geom=gone, context="FACES")
    bm.to_mesh(me)
    bm.free()
    print("[RVG unity] hole in", ob.name, "at", tuple(round(c, 2) for c in at), "x%.2f" % k, len(gone), "faces out")
    return len(gone)


def hall():
    if not os.path.exists(UNCUT):
        os.makedirs(os.path.dirname(UNCUT), exist_ok=True)
        shutil.copyfile(HALL_FBX, UNCUT)
        print("[RVG unity] kept the uncut shell:", UNCUT)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=UNCUT, axis_forward="-Z", axis_up="Y", use_custom_normals=True)
    objs = [o for o in bpy.data.objects if o.type == "MESH"]
    for o in objs:
        off = max(abs(o.matrix_world[i][j] - (1.0 if i == j else 0.0)) for i in range(4) for j in range(4))
        assert o.parent is None and off < 1e-4, ("the shell's meshes sit in the section frame", o.name, off)
        flat(o)
    out = 0
    for o in objs:
        for at, yaw, k in DOORS:
            out += punch(o, at, yaw, k)
    assert out > 0, "no hole cut: is RvHall where the doors are?"
    export(objs, HALL_FBX)


def arch():
    bpy.ops.wm.open_mainfile(filepath=ARCH_BLEND)
    col = bpy.data.collections["RVG guard arch"]
    for m in bpy.data.materials:
        if m.name in RENAME:
            m.name = RENAME[m.name]
    meshes = [o for o in col.all_objects if o.type == "MESH"]
    for o in list(bpy.context.scene.objects):
        if o not in meshes:
            bpy.data.objects.remove(o)
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.join()
    lod0 = bpy.context.view_layer.objects.active
    lod0.name = lod0.data.name = "RvGuardArch_LOD0"
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    flat(lod0)
    # the far level: the same model decimated (the coins and the heap carry most of it)
    lod1 = lod0.copy()
    lod1.data = lod0.data.copy()
    lod1.name = lod1.data.name = "RvGuardArch_LOD1"
    bpy.context.scene.collection.objects.link(lod1)
    d = lod1.modifiers.new("lod", "DECIMATE")
    d.ratio = LOD1
    with bpy.context.temp_override(object=lod1, active_object=lod1):
        bpy.ops.object.modifier_apply(modifier=d.name)
    flat(lod1)
    names = sorted({m.name for m in lod0.data.materials if m})
    print("[RVG unity] slots", names)
    for o in (lod0, lod1):
        o.data.calc_loop_triangles()
        print("[RVG unity]", o.name, len(o.data.loop_triangles), "tris")
    export([lod0, lod1], ARCH_FBX)


if "hall" in ARGS:
    hall()
if "arch" in ARGS:
    arch()

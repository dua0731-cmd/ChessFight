"""Royal portrait gallery G2: the gallery keepers - a bishop keeper with his lantern on a tall wooden pedestal beside each
eye-hole portrait, on the gallery's side (main chat, 2026-12-12).

    blender -b --factory-startup --python pg_g2_keepers.py -- [stills] [export]

Target picture: PG_C3 (stills/g2/ref/C3_keeper_portraits.png): black-coated keepers with lanterns, each on a honey wood
pedestal with iron collars at its foot and head, standing beside a portrait and facing it.

The grey box (PortraitGalleryBuilder.EyeHoleKeepers): per eye (z, eye height ey) a stepladder box 0.8 x 0.6 at
x HallX - 1, z + 1, its top at max(0, ey - 1.55); the keeper on it; his lamp a ball at (HallX - .6, top + 1, z + 1.4)
(YardKit.Lamp: the light is code's - the Dressing puts that ball inside the lantern the model holds, smaller).

The person: the user's Tripo keeper (people_src/pg_people_split.blend "PG person bishop keeper", 1.86 m, slot
"PG | people"), never the banquet hall's dolls. He faces the wall (+x), his lantern hand towards his portrait.

Model frame: the section's (Blender x, y, z = Unity x, z, y), written to Resources/PortraitGallery/Models/g2/
pg_keepers.fbx. LANTERN (below) is where each lantern ends up, for the Dressing.
"""
import math, os, sys
import bpy
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
_keep = sys.argv
sys.argv = ["x", "--", "none", "x"]
import pg_g3_scaffold as G   # noqa: E402  (importing resets the scene)
sys.argv = _keep
import pg_kit as k           # noqa: E402

OUT_BLEND = os.path.join(HERE, "pg_g2_keepers.blend")
PEOPLE = os.path.join(HERE, "people_src", "pg_people_split.blend")
STILLS = os.path.join(HERE, "stills", "g2")
REF = os.path.join(STILLS, "ref")
COL = "PG G2 keepers"
VERSION = "v1"

HALL_X = 10.0
STAIR = (49.0, 67.0, 6.0)
EYES = [(z, 1.9 + min(max((z - STAIR[0]) / (STAIR[1] - STAIR[0]), 0), 1) * STAIR[2]) for z in (51.5, 55.5, 59.5, 63.5)]
EYES.append((69.2, 9.1))
PED = (.8, .6)                     # the pedestal (x, along)
LANTERN_LOCAL = Vector((-.40, -.20, .67))   # the keeper's lantern from his feet, as the Tripo model stands (faces -y)
TURN = Matrix.Rotation(math.radians(90), 4, "Z")   # to face +x: his lantern (right) hand then points -y, to his portrait


def keeper_source():
    with bpy.data.libraries.load(PEOPLE) as (a, b):
        b.objects = ["PG person bishop keeper"]
    src = b.objects[0]
    me = src.data.copy()
    me.materials.clear()
    me.materials.append(k.slot("people"))
    # the mesh is already about its feet (the object only sits beside the others in the source file)
    return me


def build():
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    col = bpy.data.collections.new(COL)
    bpy.context.scene.collection.children.link(col)
    wood, iron = k.slot("wood"), k.slot("iron")
    me = keeper_source()
    lanterns = []
    P = []
    for i, (z, ey) in enumerate(EYES):
        top = max(0.0, ey - 1.55)
        fx, fz = HALL_X - 1.0, z + 1.0
        # the pedestal: four honey boards round a core, iron collars at foot and head, bands every ~1.6 m between
        h = top
        cx, cy = fx, fz
        P.append(G.box("pedestal core", (PED[0] - .06, PED[1] - .06, h), (cx, cy, h / 2), .01, 1, wood, col))
        for sx, w, d in ((-1, PED[0], .04), (1, PED[0], .04)):
            P.append(G.box("pedestal board", (w - .1, d, h - .2), (cx, cy + sx * (PED[1] / 2 - d / 2), h / 2), .012, 2, wood, col))
        for sx in (-1, 1):
            P.append(G.box("pedestal board", (.04, PED[1] - .1, h - .2), (cx + sx * (PED[0] / 2 - .02), cy, h / 2), .012, 2, wood, col))
        P.append(G.box("pedestal top", (PED[0] + .04, PED[1] + .04, .06), (cx, cy, h - .03), .015, 2, wood, col))
        I = []
        for y0, y1 in ((0, .16), (h - .22, h - .06)):
            I.append(G.box("collar", (PED[0] + .05, PED[1] + .05, y1 - y0), (cx, cy, (y0 + y1) / 2), .01, 1, iron, col))
        nb = int(h // 1.6)
        for j in range(1, nb + 1):
            y = h * j / (nb + 1)
            if .5 < y < h - .5:
                I.append(G.box("band", (PED[0] + .03, PED[1] + .03, .07), (cx, cy, y), .006, 1, iron, col))
        for sx in (-1, 1):
            for sy in (-1, 1):
                for y in (.08, h - .14):
                    I.append(G.dome("rivet", (cx + sx * (PED[0] / 2 + .026), cy + sy * (PED[1] / 2 - .07), y), (sx, 0, 0), .018, iron, col))
        P.append(G.join(I, "pedestal iron %d" % (i + 1)))
        # the keeper on it
        ob = bpy.data.objects.new("PG gallery keeper %d" % (i + 1), me)
        col.objects.link(ob)
        ob.matrix_world = Matrix.Translation((fx, fz, top)) @ TURN
        lanterns.append(ob.matrix_world @ LANTERN_LOCAL)
    wood_ob = G.join([p for p in P if p.name.startswith("pedestal") and "iron" not in p.name], "PG keepers' pedestals")
    for ob in col.all_objects:
        if ob.type == "MESH" and not ob.name.startswith("PG gallery keeper"):
            k.surface_uvs(ob)
    for i, v in enumerate(lanterns):
        print("[pg_g2_keepers] lantern %d  Unity (%.2f, %.2f, %.2f)" % (i + 1, v.x, v.z, v.y))
    return col


def people_texture():
    """Preview only: the Tripo people's base colour on "PG | people" (as pg_g1_carried_frame does)."""
    m = k.slot("people")
    nt = m.node_tree
    p = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = bpy.data.images.load(os.path.join(HERE, "people_src", "pg_people_basecolor.png"))
    nt.links.new(t.outputs["Color"], p.inputs["Base Color"])


def stills(col):
    # the confirmed eye portraits and a plain wall and floor for context
    for f in ("pg_g2_eye_portraits.blend",):
        with bpy.data.libraries.load(os.path.join(HERE, f)) as (a, b):
            b.objects = [n for n in a.objects]
        for o in b.objects:
            if o is not None and o.type == "MESH":
                bpy.context.scene.collection.objects.link(o)
    import bmesh
    bm = bmesh.new()
    k.prism([(HALL_X, 48), (HALL_X + .5, 48), (HALL_X + .5, 72), (HALL_X, 72)], 0, 12, bm=bm)
    w = k.new_object("ctx wall", bm, None, ("fabric",))
    bm = bmesh.new()
    k.prism([(2, 46), (HALL_X, 46), (HALL_X, 73), (2, 73)], -.1, 0, bm=bm)
    f = k.new_object("ctx floor", bm, None, ("floor",))
    for o in (w, f):
        k.surface_uvs(o)
    try:
        import pg_canvas
        pg_canvas.canvas_material_preview()
    except Exception as e:      # noqa: BLE001
        print("[pg_g2_keepers] canvas preview:", e)
    k.preview_materials()
    people_texture()
    sc, cam = k.still_setup(1400, 1000, 30)
    os.makedirs(STILLS, exist_ok=True)
    out = []
    for tag, eye, tgt, lens in (("gallery", (4.0, 47.0, 3.0), (9.6, 58.5, 4.2), 22),
                                ("one", (6.6, 58.0, 4.4), (9.5, 59.8, 5.0), 32),
                                ("high", (5.2, 66.0, 8.0), (9.5, 69.8, 8.6), 28)):
        cam.location = Vector(eye)
        cam.rotation_euler = (Vector(tgt) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
        cam.data.lens = lens
        p = os.path.join(STILLS, "pg_g2_keepers_%s_%s.png" % (VERSION, tag))
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        out.append(p)
    k.compare(os.path.join(REF, "C3_keeper_portraits.png"), out[0], os.path.join(STILLS, "pg_g2_keepers_%s_cmp.png" % VERSION))


def main(args):
    col = build()
    meshes = [o for o in col.all_objects if o.type == "MESH"]
    print("[pg_g2_keepers] objects", len(meshes), "tris", k.tris(meshes))
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    if "export" in args:
        __import__("pg_lighten").lighten(COL, 3.0)   # lightening (pg-shell 12-13): see pg_lighten.py
        k.export(COL, "pg_keepers", "g2")
    if "stills" in args:
        stills(col)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])

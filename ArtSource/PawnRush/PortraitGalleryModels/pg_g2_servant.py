"""Royal portrait gallery G2: the servant who puts a caught pawn down at the stair's (the ladder's) foot - a black
knight in a dark coat with a rolled canvas, assembled from the user's Tripo people (the user, 12-12: "조각으로 조립")
(main chat, 2026-12-12).

    blender -b --factory-startup --python pg_g2_servant.py -- [stills] [export]

Target picture: PG_A13's right-hand cell (stills/g2/ref/A13_servant_rolled_canvas.png).

Assembly (people_src/pg_people_split.blend, never the banquet hall's dolls):
  - the body: "PG person bishop keeper" below his collar (his dark coat), his lantern cut away from his right hand;
  - the head: "PG person knight worker" above his collar (the horse's head), painted dark ("PG | people_dark");
  - a rolled canvas (a gallery picture, "PG | canvas" from the atlas) held in the keeper's outstretched right hand.

The grey box (PortraitGalleryBuilder.EyeHoleKeepers): servants[i] is a Person at the foot it sets pawns down at
+ (1.3, 0, -.3), yaw 0, hidden until a keeper sees someone. The model stands at the origin facing Unity +z; the
Dressing puts one under each of those (Resources/PortraitGallery/Models/g2/pg_servant.fbx).
"""
import math, os, sys
import bpy, bmesh
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_kit as k           # noqa: E402

OUT_BLEND = os.path.join(HERE, "pg_g2_servant.blend")
PEOPLE = os.path.join(HERE, "people_src", "pg_people_split.blend")
STILLS = os.path.join(HERE, "stills", "g2")
REF = os.path.join(STILLS, "ref")
COL = "PG G2 servant"
VERSION = "v3"

BODY_CUT = 1.12      # the keeper's collar: keep below
HEAD_CUT = 1.06      # the worker's collar: keep above
LANTERN = dict(x_max=-.27, z_max=.93)   # the keeper's lantern hangs out here (local, he faces -y)
HAND = Vector((-.15, -.36, 1.0))         # the roll: across his chest at his right hand


def load(name):
    with bpy.data.libraries.load(PEOPLE) as (a, b):
        b.objects = [name]
    return b.objects[0]


def cut(src, keep):
    """A bmesh of src's mesh (local coords, feet at the origin) keeping the loose parts (the Tripo model's islands:
    coat, collar, hands, hat ...) whose bounds keep(lo, hi) passes - whole parts, no ragged cuts."""
    bm = bmesh.new()
    bm.from_mesh(src.data)
    seen, drop = set(), []
    for v in bm.verts:
        if v in seen:
            continue
        part, stack = [], [v]
        seen.add(v)
        while stack:
            x = stack.pop()
            part.append(x)
            for e in x.link_edges:
                w = e.other_vert(x)
                if w not in seen:
                    seen.add(w)
                    stack.append(w)
        lo = Vector([min(q.co[i] for q in part) for i in range(3)])
        hi = Vector([max(q.co[i] for q in part) for i in range(3)])
        if not keep(lo, hi):
            drop += part
    bmesh.ops.delete(bm, geom=drop, context="VERTS")
    return bm


def centre(bm, z0, z1):
    vs = [v.co for v in bm.verts if z0 < v.co.z < z1]
    return sum(vs, Vector()) / max(1, len(vs))


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new(COL)
    bpy.context.scene.collection.children.link(col)
    keeper, worker = load("PG person bishop keeper"), load("PG person knight worker")
    def body_part(lo, hi):
        c = (lo + hi) / 2
        # the lantern hangs in front of his right side (y < -.2), under his hand (which starts at .93)
        lantern = c.y < -.2 and c.x < -.12 and hi.z < 1.12 and lo.z < .93
        return c.z < BODY_CUT and not lantern
    body = cut(keeper, body_part)
    head = cut(worker, lambda lo, hi: (lo.z + hi.z) / 2 > HEAD_CUT + .1)
    # the head over the collar: centred on the body's neck, its cut 3 cm into the collar
    nb, nh = centre(body, BODY_CUT - .08, BODY_CUT), centre(head, HEAD_CUT, HEAD_CUT + .08)
    bmesh.ops.translate(head, verts=head.verts, vec=(nb.x - nh.x, nb.y - nh.y, BODY_CUT - .09 - HEAD_CUT))
    bo = bpy.data.objects.new("PG servant body", bpy.data.meshes.new("PG servant body"))
    body.to_mesh(bo.data)
    ho = bpy.data.objects.new("PG servant head", bpy.data.meshes.new("PG servant head"))
    head.to_mesh(ho.data)
    for o in (bo, ho):
        col.objects.link(o)
    bo.data.materials.append(k.slot("people"))
    ho.data.materials.append(k.slot("people_dark"))
    # the rolled canvas: a roll in his hand along his arm (forward), a flap of the picture hanging from it
    bm = bmesh.new()
    r, L = .075, .62
    got = bmesh.ops.create_cone(bm, cap_ends=True, segments=20, radius1=r, radius2=r, depth=L)
    bmesh.ops.rotate(bm, verts=got["verts"], cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, "Y"))
    bmesh.ops.translate(bm, verts=got["verts"], vec=HAND + Vector((.08, 0, 0)))
    roll = k.new_object("PG servant canvas roll", bm, col, ("canvas",))
    # UVs: the roll shows a strip of a landscape cell (the crown still life's top)
    import pg_canvas
    uv = roll.data.uv_layers.new()
    for poly in roll.data.polygons:
        for li in poly.loop_indices:
            v = roll.data.vertices[roll.data.loops[li].vertex_index].co
            a = (math.atan2(v.z - HAND.z, v.y - HAND.y) / (2 * math.pi)) % 1
            s = (v.x - (HAND.x + .08 - L / 2)) / L
            uv.data[li].uv = pg_canvas.uv("palace", 1.5, s, .55 + .4 * a)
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
    try:
        import pg_canvas
        pg_canvas.canvas_material_preview()
    except Exception as e:      # noqa: BLE001
        print("[pg_g2_servant] canvas preview:", e)
    k.preview_materials()
    people_texture()
    d = next(n for n in k.slot("people_dark").node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    d.inputs["Base Color"].default_value = (.035, .026, .02, 1)    # preview: the dark-painted head
    sc, cam = k.still_setup(800, 1000, 30)
    os.makedirs(STILLS, exist_ok=True)
    out = []
    for tag, d in (("front", Vector((0, -3.2, 0))), ("side", Vector((-2.4, -2.2, 0)))):
        t = Vector((-.05, 0, .93))
        cam.location = t + d
        cam.rotation_euler = (t - cam.location).to_track_quat("-Z", "Y").to_euler()
        cam.data.lens = 50
        p = os.path.join(STILLS, "pg_g2_servant_%s_%s.png" % (VERSION, tag))
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        out.append(p)
    k.compare(os.path.join(REF, "A13_servant_rolled_canvas.png"), out[0], os.path.join(STILLS, "pg_g2_servant_%s_cmp.png" % VERSION))


def main(args):
    col = build()
    meshes = [o for o in col.all_objects if o.type == "MESH"]
    print("[pg_g2_servant] objects", len(meshes), "tris", k.tris(meshes))
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    if "stills" in args:
        stills(col)
    if "export" in args:
        # face Unity +z (Blender +y): the Tripo people face -y
        for o in col.all_objects:
            o.data.transform(Matrix.Rotation(math.pi, 4, "Z"))
        __import__("pg_lighten").lighten(COL, 3.0)   # lightening (pg-shell 12-13): see pg_lighten.py
        k.export(COL, "pg_servant", "g2")


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])

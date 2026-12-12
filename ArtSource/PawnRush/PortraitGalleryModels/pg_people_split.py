"""Royal portrait gallery people (G0, pg-floor, 2026-12-11): the user's Tripo model of four of PG_A13's people, split into
one object a person (the user: "네 명 나눠서 쓰기"). Not the banquet's people (the user: "대연회장 때 기물 다시 재사용 하지마").

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python pg_people_split.py -- [stills]

Source: people_src/pg_people_tripo_a13_four.glb (one mesh, 29,486 triangles, 1 m wide, 4K base colour / normal / rough-metal;
left to right from the front: the white knight worker, the black bishop keeper with the lamp, the white bishop restorer with
the paint pots, the black rook storekeeper with the hook pole). The two A13 people it lacks (the white rook frame worker,
the black knight servant) are not in it.

The mesh is 186 loose pieces; each piece goes to the person whose x band holds its centre (the bands' edges sit in the
three gaps of the vertex count along x). Each person: its own object, origin at the feet (the footprint's centre, the
floor), facing -Y (Blender front = Unity south... the zones turn them), uniformly scaled by SCALE (all four the same factor
so their heights stay as Tripo made them). Writes people_src/pg_people_split.blend; with "stills" also
stills/g0/people/<name>_compare.png (render beside the sheet's cell) and people_four.png.
"""
import math, os, sys
import bpy, bmesh
import numpy as np
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "people_src", "pg_people_tripo_a13_four.glb")
OUT = os.path.join(HERE, "people_src", "pg_people_split.blend")
REF = os.path.join(HERE, "stills", "g0", "ref")
STILLS = os.path.join(HERE, "stills", "g0", "people")

SCALE = 3.5   # Tripo's 0.49 .. 0.53 m -> about 1.7 .. 1.85 m (the grey box's people stand about 1.7 m); one factor for all
CUTS = (-.30, -.03, .22)   # x of the three gaps (source metres)
PEOPLE = [   # (object name, A13 cell)
    ("PG person knight worker", "A13_worker_knight"),
    ("PG person bishop keeper", "A13_keeper_bishop_black"),
    ("PG person bishop restorer", "A13_restorer_bishop"),
    ("PG person rook storekeeper", "A13_storekeeper_rook_black"),
]


def band(x):
    return sum(x > c for c in CUTS)


def split():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=SRC)
    src = next(o for o in bpy.context.scene.objects if o.type == "MESH")
    for o in list(bpy.context.scene.objects):
        if o is not src:
            bpy.data.objects.remove(o)
    src.parent = None
    me = src.data
    me.transform(src.matrix_world)
    src.matrix_world = Matrix()

    # Loose pieces -> person index.
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    owner = [-1] * len(bm.verts)
    for v in bm.verts:
        if owner[v.index] >= 0:
            continue
        piece, stack = [v.index], [v]
        owner[v.index] = 99
        while stack:
            a = stack.pop()
            for e in a.link_edges:
                b = e.other_vert(a)
                if owner[b.index] < 0:
                    owner[b.index] = 99
                    piece.append(b.index)
                    stack.append(b)
        cx = float(np.mean([bm.verts[i].co.x for i in piece]))
        k = band(cx)
        for i in piece:
            owner[i] = k
    bm.free()

    people = []
    for k, (name, _) in enumerate(PEOPLE):
        o = src.copy()
        o.data = me.copy()
        o.name = o.data.name = name
        bpy.context.scene.collection.objects.link(o)
        b2 = bmesh.new()
        b2.from_mesh(o.data)
        b2.verts.ensure_lookup_table()
        bmesh.ops.delete(b2, geom=[v for v in b2.verts if owner[v.index] != k], context="VERTS")
        co = np.array([v.co[:] for v in b2.verts])
        lo, hi = co.min(0), co.max(0)
        # Feet: the footprint's centre from the lowest 3 cm (the boots), not the whole bound (lamps and poles stick out).
        feet = co[co[:, 2] < lo[2] + .03]
        fx, fy = (feet[:, 0].min() + feet[:, 0].max()) / 2, (feet[:, 1].min() + feet[:, 1].max()) / 2
        bmesh.ops.translate(b2, verts=b2.verts, vec=Vector((-fx, -fy, -lo[2])))
        bmesh.ops.scale(b2, verts=b2.verts, vec=Vector((SCALE,) * 3))
        b2.to_mesh(o.data)
        tris = sum(len(f.verts) - 2 for f in b2.faces)
        b2.free()
        o.location = (1.4 * (k - 1.5), 0, 0)
        people.append(o)
        print(f"PERSON {name:30s} tris {tris:6d}  height {(hi[2] - lo[2]) * SCALE:.2f} m  "
              f"wide {(hi[0] - lo[0]) * SCALE:.2f}  deep {(hi[1] - lo[1]) * SCALE:.2f}")
    bpy.data.objects.remove(src)
    bpy.data.meshes.remove(me)
    for im in bpy.data.images:
        if not im.packed_file:
            im.pack()
    bpy.ops.wm.save_as_mainfile(filepath=OUT)
    return people


# ------------------------------------------------------------------ stills

def _render_setup():
    sc = bpy.context.scene
    engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    sc.render.film_transparent = False
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("pg white") if not sc.world else sc.world
    sc.world = w
    w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (1, 1, 1, 1)
    bg.inputs[1].default_value = .9
    for name, rot, e in (("key", (math.radians(50), 0, math.radians(-35)), 2.6), ("fill", (math.radians(65), 0, math.radians(150)), .8)):
        l = bpy.data.objects.new(name, bpy.data.lights.new(name, "SUN"))
        l.data.energy = e
        l.rotation_euler = rot
        sc.collection.objects.link(l)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.lens = 85
    sc.collection.objects.link(cam)
    sc.camera = cam
    return sc, cam


def _aim(cam, target, yaw_deg, pitch_deg, dist):
    a, p = math.radians(yaw_deg), math.radians(pitch_deg)
    d = Vector((math.sin(a) * math.cos(p), -math.cos(a) * math.cos(p), math.sin(p)))
    cam.location = target + d * dist
    cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()


def _paste(dst, src, x0, y0):
    h, w = src.shape[:2]
    dst[y0:y0 + h, x0:x0 + w] = src


def _load(path):
    im = bpy.data.images.load(path)
    w, h = im.size
    a = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(a)
    bpy.data.images.remove(im)
    return a.reshape(h, w, 4)


def _fit(a, H):
    h, w = a.shape[:2]
    s = H / h
    yi = np.minimum((np.arange(H) / s).astype(int), h - 1)
    xi = np.minimum((np.arange(int(w * s)) / s).astype(int), w - 1)
    return a[yi][:, xi]


def _save(a, path):
    h, w = a.shape[:2]
    o = bpy.data.images.new(os.path.basename(path), w, h)
    o.pixels.foreach_set(np.ascontiguousarray(a).ravel())
    o.filepath_raw = path
    o.file_format = "PNG"
    o.save()
    bpy.data.images.remove(o)


def stills(people):
    os.makedirs(STILLS, exist_ok=True)
    sc, cam = _render_setup()
    H = 700
    sc.render.resolution_x, sc.render.resolution_y = 520, H
    for o in people:
        o.hide_render = True
    for o, (name, cell) in zip(people, PEOPLE):
        o.hide_render = False
        top = max((o.matrix_world @ Vector(c)).z for c in o.bound_box)
        tgt = o.matrix_world.translation + Vector((0, 0, top * .5))
        _aim(cam, tgt, -12, 6, top * 2.75)   # the sheet's view: a little from the left, near eye height
        tmp = os.path.join(STILLS, "_tmp.png")
        sc.render.filepath = tmp
        bpy.ops.render.render(write_still=True)
        o.hide_render = True
        rend = _load(tmp)
        os.remove(tmp)
        ref = _fit(_load(os.path.join(REF, cell + ".png")), H)
        canvas = np.ones((H, ref.shape[1] + rend.shape[1] + 20, 4), np.float32)
        _paste(canvas, ref, 0, 0)
        _paste(canvas, rend, ref.shape[1] + 20, 0)
        out = os.path.join(STILLS, cell.replace("A13_", "") + "_compare.png")
        _save(canvas, out)
        print("STILL", out)
    for o in people:
        o.hide_render = False
    sc.render.resolution_x, sc.render.resolution_y = 1600, 800
    _aim(cam, Vector((0, 0, .9)), -12, 8, 14)
    sc.render.filepath = os.path.join(STILLS, "people_four.png")
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ps = split()
    if "stills" in args:
        stills(ps)

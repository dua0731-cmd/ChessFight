"""G5 the frame beam and the east upper floor (pg-air, 2026-12-12): the user-confirmed parts of pg_g5_beam.py out to Unity.

    blender -b --factory-startup --python pg_g5_export.py

Each model is built in the frame of the built object it hangs on (PortraitGalleryDressing.Air.cs), given metre UVs and
written by pg_kit.export to Assets/Resources/PortraitGallery/Models/G5/. Blender (x, y, z) = Unity (x, z, y) of that frame.

  pg_g5_frame_beam    on "PG frame beam" (the Crossing: z along, west to east, x the crews' side, y up, origin on the
                      beam's level): the iron girder with the crews' rail, the two chains at +-3.5 and the new king's
                      two-faced portrait hanging on them.
  pg_g5_beam_board    on each "PG beam board n" (the slot's board, its centre 0.065 under the beam's level: the model is
                      lifted that much) and on each "PG lifted board n" (the board the crew carries: the same centre).
  pg_g5_crew          on each "PG hanging crew n" (origin at the workers' feet): the cradle on the crews' rail, the white
                      rook worker (the user's Tripo, 12-12) and the white knight worker (pg_people_split), facing the beam.
  pg_g5_east_upper    in the section's frame: the passage's four A07 walls (the west one with its doorways and the three
                      open windows, and the gallery's face of that wall, x 10, cut the same), the floor, the ladder block's
                      face, the ramp, the ceiling, the windows' frames, the ladder.
  pg_g5_spare_boards  in the section's frame: both stacks (west on the store's 14 m landing, east on the upper floor).

Budgets (triangles) keep the repeated pieces light; a piece over its budget is decimated. Never run while Unity is in
Play (Editor.log).
"""
import math
import os
import sys

import bpy
from mathutils import Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
_src = open(os.path.join(HERE, "pg_g5_beam.py"), encoding="utf-8").read()
assert _src.rstrip().endswith("main()")
_src = _src.rstrip()[:-len("main()")]
B = {"__file__": os.path.join(HERE, "pg_g5_beam.py"), "__name__": "pg_g5_beam"}
exec(compile(_src, B["__file__"], "exec"), B)
G, k = B["G"], B["k"]

ZONE = "G5"
UP = (10.5, 108.0, 0.0)              # the east upper walls' frame origin (Unity x 10.5, z 108) in the section's frame
ROOK_SLOT = "PG | people_rook"       # the rook worker's own maps (asked of pg-floor: pg_kit slot + PG_PeopleRook)
if ROOK_SLOT not in k.SLOTS:
    k.SLOTS[ROOK_SLOT] = ("PG_PeopleRook", (.8, .7, .55, 1), 0.0, .5)   # this run only: the FBX keeps the slot's name
if ROOK_SLOT not in k.KEEP_UVS:
    k.KEEP_UVS = tuple(k.KEEP_UVS) + (ROOK_SLOT,)

BUDGET = {"board": 4000, "rook": 9000, "floor": 45000}


def fresh(name):
    col = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(col)
    return col


def remap(ob):
    """Every material to its pg_kit slot ("PG | iron (beam)" -> "PG | iron")."""
    for i, m in enumerate(ob.data.materials):
        if m is None:                                   # a boolean's cutter slot left empty (the plaster faces)
            ob.data.materials[i] = k.slot("plaster")
            continue
        if m.name in k.SLOTS:
            continue
        base = m.name.split(" (")[0].split(".")[0]
        if base not in k.SLOTS:
            raise RuntimeError("no slot for %s on %s" % (m.name, ob.name))
        ob.data.materials[i] = bpy.data.materials.get(base) or k.slot(base)


def decimate(ob, budget):
    have = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    if have <= budget:
        return
    d = ob.modifiers.new("budget", "DECIMATE")
    d.ratio = budget / have
    d.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier=d.name)


def finish(col, model, budgets=None):
    for ob in col.all_objects:
        if ob.type != "MESH":
            continue
        remap(ob)
        if any(m is not None and m.name not in k.KEEP_UVS for m in ob.data.materials):
            k.surface_uvs(ob)
        for key, b in (budgets or {}).items():
            if key in ob.name:
                decimate(ob, b)
    return k.export(col.name, model, ZONE)


def gallery_face(coll):
    """The gallery's face of the passage's west wall (Unity x 10, z 108 .. 131, y 0 .. 24): plaster, cut like the wall -
    the beam's doorway, the skylight's, the three arched windows - in the walls' frame."""
    import bmesh
    bm = bmesh.new()
    x0, x1 = -.5, -.48
    vs = [bm.verts.new(c) for c in ((x0, 0, 0), (x0, 23, 0), (x0, 23, 24), (x0, 0, 24),
                                     (x1, 0, 0), (x1, 23, 0), (x1, 23, 24), (x1, 0, 24))]
    for f in ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)):
        bm.faces.new([vs[i] for i in f])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    pl = k.new_object("pg_g5_gallery_face", bm, coll, ("plaster",))
    wood = k.slot("wood")
    cutters = []
    for y0, y1, z0, z1 in ((-.1, 4.0, 14.0, 17.5), (18.0, 22.0, 18.5, 22.0)):
        cutters.append(G.box("cut", (2, y1 - y0, z1 - z0), (0, (y0 + y1) / 2, (z0 + z1) / 2), 0, 1, wood, coll))
    for zc in B["WIN_ZC"]:
        hb = bmesh.new()
        pts = [hb.verts.new((-1, zc - UP[1] + x, z)) for x, z in B["arch_path"](B["WIN_W"] / 2, B["WIN_SILL"], B["WIN_SPRING"], 20)]
        f = hb.faces.new(pts)
        r = bmesh.ops.extrude_face_region(hb, geom=[f])
        for v in [e for e in r["geom"] if isinstance(e, bmesh.types.BMVert)]:
            v.co.x += 2
        bmesh.ops.recalc_face_normals(hb, faces=hb.faces)
        me = bpy.data.meshes.new("arch cut"); hb.to_mesh(me)
        c = bpy.data.objects.new("arch cut", me); coll.objects.link(c)
        cutters.append(c)
    for c in cutters:
        m = pl.modifiers.new("cut", "BOOLEAN"); m.object = c; m.operation = "DIFFERENCE"; m.solver = "EXACT"
    bpy.context.view_layer.objects.active = pl
    for m in list(pl.modifiers):
        bpy.ops.object.modifier_apply(modifier=m.name)
    for c in cutters:
        bpy.data.objects.remove(c)
    return pl


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)

    # the beam, its chains and the new king's portrait, in the beam's frame
    col = fresh("frame beam")
    B["make_beam"](col)
    for z in B["CHAIN_ZS"]:
        ch = B["make_chain"](col, "pg_g5_portrait_chain %+.0f" % z)
        ch.location = (0, z, B["GIRDER_BOT"])
    B["make_portrait"](col)
    finish(col, "pg_g5_frame_beam")

    # one board, its centre on the host's origin (the slot board's and the carried board's)
    col = fresh("board")
    bd = B["make_board"](col)
    bd.data.transform(Matrix.Translation((0, 0, .065)))
    finish(col, "pg_g5_beam_board", {"pg_g5_beam_board": BUDGET["board"]})

    # a crew: the cradle, the rook worker (west, -z) and the knight worker (east), facing the beam
    col = fresh("crew")
    B["make_cradle"](col)
    rook = B["load_rook_worker"](col)
    knight = B["load_worker"](col)
    for w, dy in ((rook, -.45), (knight, .45)):
        w.rotation_mode = "XYZ"
        w.rotation_euler = (0, 0, B["FACE_BEAM"])
        w.location = (0, dy, 0)
    finish(col, "pg_g5_crew", {"rook worker": BUDGET["rook"]})

    # the east upper floor, in the section's frame
    col = fresh("east upper")
    parts = list(B["make_up_walls"](col))
    parts.append(B["make_up_floor"](col))
    ce, cp, _ = B["make_up_ceiling"](col)
    parts.append(ce)
    parts.append(gallery_face(col))
    for o in parts:
        o.location = (o.location.x + UP[0], o.location.y + UP[1], o.location.z)
    win = B["make_windows"](col)
    win.location = (10.5, 120.0, 0)
    lad, _ = B["make_ladder"](col)
    lad.location = (12.5, 114.6, 0)
    finish(col, "pg_g5_east_upper", {"pg_g5_upper_floor": BUDGET["floor"]})

    # the spare boards: west against the store passage's west wall (x -14.5), east against the upper floor's (x 14.5)
    col = fresh("spare")
    w = B["make_spare_boards"](col, "pg_g5_spare_boards west", seed=1211)
    w.location = (-14.5, 104.7, 14.0)
    e = B["make_spare_boards"](col, "pg_g5_spare_boards east", seed=1212)
    e.rotation_euler = (0, 0, math.pi)
    e.location = (14.5, 108.8, 14.0)
    finish(col, "pg_g5_spare_boards")


main()

"""G7's grey places left after pg_g7_rooms.py (pg-top, 2026-12-12 night), part by part, the user's OK before the next.

    blender -b --factory-startup --python pg_g7_rest.py -- <part> [index] [tag]

pg_g7_rooms.py (partition, door, torn, hatch, rail: user-confirmed) is run here without its main(), so its helpers and
measures are this file's too; nothing in it changes.

Parts (the PLAN's 'G7 아직 회색인 곳' list, in its order):
  hatchrail [k]   the rails round room k's trapdoor hole ("PG hatch rail", 0.1 thick, 0.9 tall, cannot be held): PG_C8's
                  rail box - a square walnut frame round upright boards, iron caps over the posts' corners

Frame: Blender (x, y, z) = Unity section (x, z, y), metres - the section's own frame, the way all of G7 hangs on Content.
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

_src = open(os.path.join(HERE, "pg_g7_rooms.py"), encoding="utf-8").read().replace("\nmain()\n", "\n")
R = {"__file__": os.path.join(HERE, "pg_g7_rooms.py"), "__name__": "pg_g7_rooms"}
exec(compile(_src, R["__file__"], "exec"), R)
k, G6 = R["k"], R["G6"]
rounded_box, blob, mat = R["rounded_box"], R["blob"], R["mat"]
STILLS, REF = R["STILLS"], R["REF"]
CONCEPT = os.path.normpath(os.path.join(HERE, "..", "..", "..", "Docs", "PawnRush", "ConceptArt", "PortraitGalleryConcept"))

SKY = 18.5
RAIL_T, RAIL_TALL = 0.1, 0.9          # PortraitGalleryBuilder.RoomFloor's "PG hatch rail"


# ------------------------------------------------------------------ the hatch's rails

def hatch_rail_runs(kk):
    """The builder's rail blocks round room kk's hole as runs (axis, from, to, centre across): x runs go along x."""
    z0 = R["room_z0"](kk) + 0.3
    hx0, hx1 = R["HATCH_X0"], R["HATCH_X1"]
    runs = [("y", z0 - 0.1, z0 + 1.0, hx0 - RAIL_T / 2),          # west of the hole
            ("x", hx0, hx1, z0 - RAIL_T / 2)]                     # south of it (the lid leans on its north face)
    if kk == 0:                                                   # the apron goes on east of the hole: a third rail
        runs.append(("y", z0 - 0.1, z0 + 1.3, hx1 + RAIL_T / 2))
    return runs


def rail_run(name, L, coll, posts=(True, True)):
    """One rail in its own frame (PG_C8's rail box): along +x from 0 to L, across y -0.05 .. 0.05, up z 0 .. 0.9 (the floor
    at 0). A square frame flush with the grey box's faces - top and bottom rails, a post at each end that has one (a run
    that butts into another's corner post has none there) - round tongue-and-groove boards set 2 cm back on both faces;
    iron caps wrap the frame's corners over each post, two domed rivets a face."""
    wood, iron = mat("walnut"), mat("iron")
    obs = []
    F = 0.1                                            # the frame's square timber: the rail's whole thickness
    x0 = F if posts[0] else 0.0
    x1 = L - F if posts[1] else L
    for zc in (F / 2, RAIL_TALL - F / 2):
        obs.append(rounded_box(name + " frame rail", (x1 - x0 + 0.004, RAIL_T, F), ((x0 + x1) / 2, 0, zc), 0.014,
                               mat=wood, coll=coll))
    for end, u in ((0, F / 2), (1, L - F / 2)):
        if posts[end]:
            obs.append(rounded_box(name + " post", (F, RAIL_T, RAIL_TALL), (u, 0, RAIL_TALL / 2), 0.016, mat=wood, coll=coll))
    # the boards: upright, about 11 cm, a V between each, 6 cm thick (2 cm back from each face)
    n = max(2, round((x1 - x0) / 0.11))
    bw = (x1 - x0) / n
    for i in range(n):
        dz = (0.0, 0.004, -0.003, 0.002)[i % 4]
        obs.append(rounded_box(name + " board", (bw - 0.006, 0.06, RAIL_TALL - 2 * F + 0.02 + dz),
                               (x0 + bw * (i + 0.5), 0, RAIL_TALL / 2), 0.008, mat=wood, coll=coll))
    # the iron caps: over each post's top and foot, wrapping the post's three open faces and the rail's end
    for end, u in ((0, 0.0), (1, L)):
        if not posts[end]:
            continue
        s = 1 if end == 0 else -1
        for zc in (0.075, RAIL_TALL - 0.075):
            obs.append(rounded_box(name + " cap", (0.17, RAIL_T + 0.012, 0.15), (u + s * 0.079, 0, zc), 0.008, segs=2,
                                   mat=iron, coll=coll))
            if zc > RAIL_TALL / 2:                     # the top of the cap
                obs.append(rounded_box(name + " cap top", (0.17, RAIL_T + 0.012, 0.012), (u + s * 0.079, 0, RAIL_TALL + 0.002),
                                       0.005, segs=2, mat=iron, coll=coll))
            for sy in (-1, 1):
                for du, dzz in ((0.045, 0.03), (0.12, -0.03)):
                    obs.append(blob(name + " rivet", (u + s * du, sy * (RAIL_T / 2 + 0.006), zc + dzz * (1 if zc > .4 else -1)),
                                    (0.017, 0.01, 0.017), coll, slot="iron"))
            obs.append(blob(name + " rivet", (u - s * 0.006, 0, zc), (0.008, 0.017, 0.017), coll, slot="iron"))
    for ob in obs:
        for i, m in enumerate(ob.data.materials):
            if m is not None and m.name.startswith("PG | iron"):
                ob.data.materials[i] = k.slot("iron")
    return obs


def make_hatch_rails(coll, kk):
    """Room kk's rails in section coordinates."""
    obs = []
    runs = hatch_rail_runs(kk)
    for i, (axis, a0, a1, c) in enumerate(runs):
        L = a1 - a0
        if axis == "y":
            # the west (and room 0's east) rail: a post at both ends - the south one the corner the south rail butts into
            free = (True, True)
            pose = Matrix.Translation((c, a0, SKY)) @ Matrix.Rotation(math.radians(90), 4, 'Z')
        else:
            # the south rail: its west end butts into the west rail's corner post; its east end a post against the
            # side wall (room 0: butts into the east rail's post)
            free = (False, kk != 0)
            pose = Matrix.Translation((a0, c, SKY))
        for ob in rail_run("pg_g7_hatch rail %d" % i, L, coll, free):
            ob.matrix_world = pose @ ob.matrix_world
            obs.append(ob)
    return obs


def hatch_scene(coll, kk):
    """For the stills: room kk's hatch as it is in the game - the rails, the confirmed lid and rim, the grey floor round
    the hole, the side wall, the ladder's grey face under it."""
    z0 = R["room_z0"](kk) + 0.3
    rails = make_hatch_rails(coll, kk)
    placed = bpy.data.collections.new("placed")
    bpy.context.scene.collection.children.link(placed)
    pose = Matrix.Translation(((R["HATCH_X0"] + R["HATCH_X1"]) / 2, z0 + 0.02, SKY)) @ Matrix.Rotation(math.radians(90), 4, 'X')
    for ob in R["make_lid"](placed):
        ob.matrix_world = pose @ ob.matrix_world
    R["make_hatch_rim"](placed, kk)
    for size, at in (((4.0, 3.6, 0.5), (R["HATCH_X0"] - 2.0, z0 + 0.5, SKY - 0.25)),
                     ((1.2, 1.6, 0.5), (5.4, z0 + 1.8, SKY - 0.25)),
                     ((1.2, 0.6, 0.5), (5.4, z0 - 0.3, SKY - 0.25))):
        rounded_box("preview floor", size, at, 0.002, segs=1, mat=mat("floor"), coll=coll)
    rounded_box("preview side wall", (0.5, 3.6, 3.0), (R["ROOM_X"] + 0.25, z0 + 0.5, SKY + 1.5), 0.002, segs=1,
                mat=mat("plaster"), coll=coll)
    return rails


def look_hatchrail(kk, tag):
    sc = bpy.context.scene
    G6["setup_render"](sc)
    for ob in list(sc.objects):
        if ob.type == 'MESH':
            k.surface_uvs(ob)
    k.preview_materials()
    cd = bpy.data.cameras.new("cam")
    cam = bpy.data.objects.new("cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    z0 = R["room_z0"](kk) + 0.3
    # "": from the room like PG_C8 (a little above eye height, from the south-west); _top: from above the hole;
    # _close: the band and the cap
    for suffix, target, d3, scale, res in (("", Vector((5.3, z0 + 0.4, SKY + 0.5)), Vector((-1.0, -0.55, 0.32)), 2.6, (1000, 800)),
                                           ("_top", Vector((5.3, z0 + 0.45, SKY + 0.3)), Vector((-0.6, -0.35, 1.0)), 2.8, (1000, 900)),
                                           ("_close", Vector((4.75, z0 + 0.95, SKY + 0.6)), Vector((-0.8, 0.7, 0.35)), 0.9, (900, 900))):
        sc.render.resolution_x, sc.render.resolution_y = res
        dd = d3.normalized()
        cd.type = 'ORTHO'
        cd.ortho_scale = scale
        cam.location = target + dd * 30
        cam.rotation_euler = (-dd).to_track_quat('-Z', 'Y').to_euler()
        out = os.path.join(STILLS, "pg_g7_hatchrail_%s%s.png" % (tag, suffix))
        sc.render.filepath = out
        bpy.ops.render.render(write_still=True)
        if suffix == "":
            # PG_C8's rail box by the hatch (bottom right of the concept)
            G6["side_by_side"](os.path.join(CONCEPT, "PG_C8_portrait_rooms.png"), out, out.replace(".png", "_cmp.png"),
                               box=(1280, 560, 1536, 810))


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    part = argv[0] if argv else "hatchrail"
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new(part)
    bpy.context.scene.collection.children.link(coll)
    if part == "hatchrail":
        kk = int(argv[1]) if len(argv) > 1 else 1
        tag = argv[2] if len(argv) > 2 else "v1"
        rails = hatch_scene(coll, kk)
        bpy.context.view_layer.update()
        print("HATCH RAILS room %d: %d objects, %d tris" % (kk, len(rails), k.tris(rails)))
        look_hatchrail(kk, tag)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g7_rest.blend"))


main()

"""G7's grey places left after pg_g7_rooms.py (pg-top, 2026-12-12 night), part by part, the user's OK before the next.

    blender -b --factory-startup --python pg_g7_rest.py -- <part> [index] [tag]

pg_g7_rooms.py (partition, door, torn, hatch, rail: user-confirmed) is run here without its main(), so its helpers and
measures are this file's too; nothing in it changes.

Parts (the PLAN's 'G7 아직 회색인 곳' list, in its order):
  hatchrail [k]   the rails round room k's trapdoor hole ("PG hatch rail", 0.1 thick, 0.9 tall, cannot be held): PG_C8's
                  rail box - a square walnut frame round upright boards, iron caps over the posts' corners
                  - user "두툼하게" -> OK v4 (drawn 16 cm, 6 cm of it outward), 12-12
  boxfloor [p]    the floor of the box behind each portrait ("PG portrait box floor", 2.4 x 1.0, top 18.5): a cream stone
                  slab with a walnut threshold under the canvas and a dark inlaid square (PG_C8's doorway floor). One model
                  for all ten - the door's and the chute's alike; the chute's is hidden once its collider lets go
                  - user OK v2, 12-12
  chuteback [p]   the chute's back ("PG chute's back", 2.4 x 3.2 x 0.15 at the partition's north face, shown only behind
                  a chute): seen from the room through the torn canvas, rough dark backing boards on battens; from the
                  next room, the doorway's blind - two walnut fields like the partition's north face
                  - user OK v2, 12-13
  ladder [k]      the servants' way's ladder up through room k's hatch ("PG servants' way ladder k" + its rungs: the
                  climbing plate x 4.8 .. 6.0, z hatch's north edge + 0 .. 0.3, from the way's floor 15 m to 18.5 m):
                  G2's ladder (PG_A07, user-confirmed) standing upright - split square honey rails, board rungs on the
                  plate's south face, iron straps and bolts at every other rung
                  - user OK v1, 12-13
  floors          the balcony's apron, the four rooms' floors and the exit floor ("PG balcony apron", "PG portrait room N
                  floor", "PG exit floor": decks 0.5 thick, top 18.5): PG_C8's plain cream stone in 1 m slabs - the
                  library's floor_border (the G8 floor's light band), its joints on the section's whole metres
                  - user OK v2, 12-13

  balcony         the balcony's mass seen from the hall ("PG balcony mass" + W / E, "PG servants' way wall S": its front at
                  z 140.2 from 13.5 up under the apron, its underside at 13.5; the apron's underside z 138 .. 140.2 at 18):
                  PG_C8's face under the apron - the frames' doors' and the north end wall's cream blocks (plaster, soft
                  edges, uneven lengths), slabs across the undersides, a moulded band under the apron's edge
  sidewalls       the rooms' side walls ("PG portrait rooms wall W / E": inner faces x +-6, z 143 .. 159.6, 18.5 .. 24;
                  their south faces at z 143 by the apron): inside, C8's room through the open door - cream plaster over
                  the hall's walnut wainscot and cornice (pg_walls_tripo's sweep, the cloth swapped for plaster); on the
                  apron, the hall's own cloth wall (C8's back wall)
  way             the servants' way under the rooms (walls S + four cross walls, "PG servants' way floor", the mass's
                  inner faces x +-6 and its north end): seen through the hatches, rough walnut boards on battens like the
                  chute's back, a honey plank floor, joists under the rooms' floors
  landing         the west landing's top, ceiling and back ("PG west landing top / ceiling", "PG west wall by the landing"
                  face x -12): the apron's floor_border slabs (world metres) on its top, the north wall's blocks on its back,
                  plaster slabs over it

Frame: Blender (x, y, z) = Unity section (x, z, y), metres - the section's own frame, the way all of G7 hangs on Content.
"""
import math
import os
import sys

import bmesh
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

# The user's "두툼하게" (v4): the rails are drawn 16 cm thick, not the grey box's 10. The hole's face stays the grey
# box's (the lid leans there, climbers come up there); the 6 cm more goes outward into the room - a picture only, the
# collider stays 0.1 m (PLAN 3절).
RAIL_DRAWN = 0.16
RAIL_OUT = RAIL_DRAWN - RAIL_T


def hatch_rail_runs(kk):
    """The builder's rail blocks round room kk's hole as runs (axis, from, to, centre across, outward sign across the
    run's own frame): x runs go along x. y runs reach 6 cm further south, to the drawn south rail's outer face."""
    z0 = R["room_z0"](kk) + 0.3
    hx0, hx1 = R["HATCH_X0"], R["HATCH_X1"]
    # y runs are turned 90 degrees: their local +y is world -x; x runs are not turned: local +y is world +y
    runs = [("y", z0 - 0.1 - RAIL_OUT, z0 + 1.0, hx0 - RAIL_T / 2, +1),   # west of the hole, thicker to the west
            ("x", hx0, hx1, z0 - RAIL_T / 2, -1)]                         # south of it, thicker to the south
    if kk == 0:                                                           # the apron goes on east of the hole: a third rail
        runs.append(("y", z0 - 0.1 - RAIL_OUT, z0 + 1.3, hx1 + RAIL_T / 2, -1))
    return runs


def rail_run(name, L, coll, posts=(True, True), out=1):
    """One rail in its own frame (PG_C8's rail box): along +x from 0 to L, up z 0 .. 0.9 (the floor at 0); across, the
    grey box's y -0.05 .. 0.05 drawn RAIL_OUT thicker on the `out` side. A chunky square frame - top and bottom rails,
    a post at each end that has one (a run that butts into another's corner post has none there) - round
    tongue-and-groove boards set 3 cm back on both faces; iron caps wrap the frame's corners over each post, big domed
    rivets."""
    wood, iron = mat("walnut"), mat("iron")
    obs = []
    T = RAIL_DRAWN
    yc = out * RAIL_OUT / 2
    F = 0.15                                           # the frame's timber, rails as tall as posts are wide
    P = T                                              # posts square
    x0 = P if posts[0] else 0.0
    x1 = L - P if posts[1] else L
    for zc in (F / 2, RAIL_TALL - F / 2):
        obs.append(rounded_box(name + " frame rail", (x1 - x0 + 0.004, T, F), ((x0 + x1) / 2, yc, zc), 0.02,
                               mat=wood, coll=coll))
    for end, u in ((0, P / 2), (1, L - P / 2)):
        if posts[end]:
            obs.append(rounded_box(name + " post", (P, T, RAIL_TALL), (u, yc, RAIL_TALL / 2), 0.022, mat=wood, coll=coll))
    # the boards: upright, about 12 cm, a V between each, 3 cm back from each face
    n = max(2, round((x1 - x0) / 0.12))
    bw = (x1 - x0) / n
    for i in range(n):
        dz = (0.0, 0.004, -0.003, 0.002)[i % 4]
        obs.append(rounded_box(name + " board", (bw - 0.008, T - 0.06, RAIL_TALL - 2 * F + 0.02 + dz),
                               (x0 + bw * (i + 0.5), yc, RAIL_TALL / 2), 0.01, mat=wood, coll=coll))
    # the iron caps: over each post's top and foot, wrapping the post's three open faces and the rail's end
    cw, ch = P + 0.07, F + 0.06
    for end, u in ((0, 0.0), (1, L)):
        if not posts[end]:
            continue
        s = 1 if end == 0 else -1
        for zc in (ch / 2 - 0.004, RAIL_TALL - ch / 2 + 0.004):
            obs.append(rounded_box(name + " cap", (cw, T + 0.018, ch), (u + s * (cw / 2 - 0.006), yc, zc), 0.02, segs=3,
                                   mat=iron, coll=coll))
            if zc > RAIL_TALL / 2:                     # the top of the cap
                obs.append(rounded_box(name + " cap top", (cw, T + 0.018, 0.014), (u + s * (cw / 2 - 0.006), yc, RAIL_TALL + 0.003),
                                       0.007, segs=3, mat=iron, coll=coll))
            for sy in (-1, 1):
                for du, dzz in ((0.055, 0.05), (cw - 0.06, -0.05)):
                    obs.append(blob(name + " rivet", (u + s * du, yc + sy * (T / 2 + 0.009), zc + dzz * (1 if zc > .4 else -1)),
                                    (0.026, 0.014, 0.026), coll, slot="iron"))
            obs.append(blob(name + " rivet", (u - s * 0.009, yc, zc), (0.012, 0.026, 0.026), coll, slot="iron"))
    for ob in obs:
        for i, m in enumerate(ob.data.materials):
            if m is not None and m.name.startswith("PG | iron"):
                ob.data.materials[i] = k.slot("iron")
    return obs


def make_hatch_rails(coll, kk):
    """Room kk's rails in section coordinates."""
    obs = []
    runs = hatch_rail_runs(kk)
    for i, (axis, a0, a1, c, out) in enumerate(runs):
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
        for ob in rail_run("pg_g7_hatch rail %d" % i, L, coll, free, out):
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


# ------------------------------------------------------------------ the box floor behind each portrait

BOX_W, BOX_D, BOX_T = 2.4, 1.0, 0.3        # PortraitGalleryBuilder.RoomPortraits: V(DoorW, .3, PartT), centre SkyY - .15


def make_box_floor(coll):
    """In the floor's own frame (its centre; Blender y = Unity z, north +): the top at +0.15. A cream stone slab, a walnut
    threshold strip along the south edge under the canvas (the frame line, 0.15 m in, stays on it), a dark iron square
    with brass corners let into the stone - flush, nothing to trip on."""
    obs = []
    top = BOX_T / 2
    obs.append(rounded_box("pg_g7_box floor slab", (BOX_W, BOX_D, BOX_T), (0, 0, 0), 0.006, segs=2, mat=mat("floor"), coll=coll))
    th = (-BOX_D / 2, -BOX_D / 2 + 0.2)
    obs.append(rounded_box("pg_g7_box floor threshold", (BOX_W, th[1] - th[0], 0.05), (0, sum(th) / 2, top - 0.022), 0.012,
                           segs=3, mat=mat("walnut"), coll=coll))
    # the inlay: four dark iron strips, 4 cm (PG_C8's dark square), flush with the stone, brass corner squares
    x0, x1, y0, y1, w = -0.9, 0.9, th[1] + 0.12, BOX_D / 2 - 0.1, 0.04
    for size, at in (((x1 - x0, w, 0.01), (0, y0, top)), ((x1 - x0, w, 0.01), (0, y1, top)),
                     ((w, y1 - y0, 0.01), (x0, (y0 + y1) / 2, top)), ((w, y1 - y0, 0.01), (x1, (y0 + y1) / 2, top))):
        obs.append(rounded_box("pg_g7_box floor inlay", size, (at[0], at[1], at[2] - 0.0035), 0.003, segs=1, mat=mat("iron"), coll=coll))
    for cx in (x0, x1):
        for cy in (y0, y1):
            obs.append(rounded_box("pg_g7_box floor inlay corner", (0.07, 0.07, 0.01), (cx, cy, top - 0.002), 0.004, segs=1,
                                   mat=mat("brass"), coll=coll))
    return obs


def box_floor_scene(coll, p):
    """Partition p as the game shows it after one pass: its west portrait opened as a door (the leaf swung into the next
    room), its east one shut; both boxes' floors; the rooms' floors either side (grey)."""
    obs, doors = R["make_partition"](coll, p)
    R["floor_preview"](coll)
    rounded_box("preview floor N", (13.0, 4.0, 0.5), (0, R["PART_T"] + 2.0, -0.25), 0.002, segs=1, mat=mat("floor"), coll=coll)
    floors = []
    for cx in doors:
        for ob in make_box_floor(coll):
            ob.matrix_world = Matrix.Translation((cx, BOX_D / 2, -BOX_T / 2)) @ ob.matrix_world
            floors.append(ob)
    kk = 2 * p
    leaf_coll = bpy.data.collections.new("leaf")
    bpy.context.scene.collection.children.link(leaf_coll)
    leaf = R["make_leaf"](leaf_coll, kk)
    hinge = Matrix.Translation((doors[0] - R["DOOR_W"] / 2, R["PART_T"], 0)) @ Matrix.Rotation(math.radians(100), 4, 'Z')
    bpy.context.view_layer.update()
    for ob in leaf:
        if ob.parent is None:
            ob.matrix_world = hinge @ ob.matrix_world
    cv = R["make_canvas"](coll, kk + 1)
    cv.location = (doors[1], 0.06, 0.02 + R["CANVAS_H"] / 2)
    return floors, doors


def look_box_floor(doors, tag):
    sc = bpy.context.scene
    G6["setup_render"](sc)
    for ob in list(sc.objects):
        if ob.type == 'MESH' and not any(m is not None and m.name == "PG | canvas" for m in ob.data.materials):
            k.surface_uvs(ob)
    k.preview_materials()
    R["pg_canvas"].canvas_material_preview()
    cd = bpy.data.cameras.new("cam")
    cd.type = 'ORTHO'
    cam = bpy.data.objects.new("cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    # "": from the room like PG_C8 (the opened door, the box floor in it); _close: down onto both floors
    for suffix, target, d3, scale, res in (("", Vector((doors[0] + 0.3, 0.3, 1.4)), Vector((0.25, -1.0, 0.18)), 4.6, (1000, 900)),
                                           ("_close", Vector(((doors[0] + doors[1]) / 2, 0.5, 0.0)), Vector((0.2, -0.8, 0.9)), 6.2, (1200, 800))):
        sc.render.resolution_x, sc.render.resolution_y = res
        dd = d3.normalized()
        cd.ortho_scale = scale
        cam.location = target + dd * 30
        cam.rotation_euler = (-dd).to_track_quat('-Z', 'Y').to_euler()
        out = os.path.join(STILLS, "pg_g7_boxfloor_%s%s.png" % (tag, suffix))
        sc.render.filepath = out
        bpy.ops.render.render(write_still=True)
        if suffix == "":
            G6["side_by_side"](os.path.join(CONCEPT, "PG_C8_portrait_rooms.png"), out, out.replace(".png", "_cmp.png"),
                               box=(280, 230, 610, 700))


# ------------------------------------------------------------------ the chute's back

BACK_T = 0.15


def make_chute_back(coll):
    """In the back's own frame (its centre; Blender y = Unity z, north +): south face y -0.075 (into the box, behind the
    canvas), north face +0.075 (the next room). Built in the partition's frame at x 0 (floor z 0, the back y 0.85 .. 1.0)
    and moved to the centre at the end."""
    obs = []
    wood = mat("walnut")
    y0, y1 = R["PART_T"] - BACK_T, R["PART_T"]
    W, H = R["DOOR_W"], R["DOOR_TALL"]
    # the core: a board between the faces
    obs.append(rounded_box("pg_g7_chute back core", (W - 0.004, 0.07, H - 0.004), (0, (y0 + y1) / 2 - 0.01, H / 2), 0.004, segs=1, mat=wood, coll=coll))
    # the box side: rough upright boards on two battens, a hand-made backing nobody was meant to see
    n = 9
    bw = W / n
    for i in range(n):
        dy = (0.0, 0.006, -0.003, 0.004, -0.005)[i % 5]
        dz = (0.0, -0.01, 0.006, -0.004)[i % 4]
        obs.append(rounded_box("pg_g7_chute back board", (bw - 0.012, 0.035, H - 0.02 + dz), (-W / 2 + bw * (i + 0.5), y0 + 0.0175 + dy,
                               H / 2 + dz / 2), 0.008, segs=2, mat=wood, coll=coll))
    for zc in (0.55, H - 0.6):
        obs.append(rounded_box("pg_g7_chute back batten", (W - 0.1, 0.04, 0.16), (0, y0 - 0.0, zc), 0.01, segs=2, mat=wood, coll=coll))
        for i in range(n):
            obs.append(blob("pg_g7_chute back nail", (-W / 2 + bw * (i + 0.5), y0 - 0.021, zc), (0.011, 0.006, 0.011), coll, slot="iron"))
    # the next room's side: two fields like the partition's north face (built facing -y, turned a half turn onto +y)
    north = []
    R["field"]("pg_g7_chute back field low", -W / 2 + 0.16, 0.3, W / 2 - 0.16, 1.2, coll, north)
    R["field"]("pg_g7_chute back field high", -W / 2 + 0.16, 1.4, W / 2 - 0.16, H - 0.16, coll, north)
    north.append(rounded_box("pg_g7_chute back face", (W, 0.03, H), (0, 0.015, H / 2), 0.004, segs=1, mat=wood, coll=coll))
    for ob in north:
        ob.matrix_world = Matrix.Translation((0, y1 - 0.03, 0)) @ Matrix.Rotation(math.pi, 4, 'Z') @ ob.matrix_world
    obs += north
    centre = Matrix.Translation((0, -(y0 + y1) / 2, -H / 2))
    bpy.context.view_layer.update()
    for ob in obs:
        ob.matrix_world = centre @ ob.matrix_world
        for i, m in enumerate(ob.data.materials):
            if m is not None and m.name.startswith("PG | iron"):
                ob.data.materials[i] = k.slot("iron")
    return obs


def chute_back_scene(coll, p):
    """Partition p after one pass: west the door opened, east the chute torn, its back in place."""
    obs, doors = R["make_partition"](coll, p)
    R["floor_preview"](coll)
    rounded_box("preview floor N", (13.0, 4.0, 0.5), (0, R["PART_T"] + 2.0, -0.25), 0.002, segs=1, mat=mat("floor"), coll=coll)
    for cx in doors:
        for ob in make_box_floor(coll):
            ob.matrix_world = Matrix.Translation((cx, BOX_D / 2, -BOX_T / 2)) @ ob.matrix_world
    backs = make_chute_back(coll)
    for ob in backs:
        ob.matrix_world = Matrix.Translation((doors[1], R["PART_T"] - BACK_T / 2, R["DOOR_TALL"] / 2)) @ ob.matrix_world
    kk = 2 * p
    leaf_coll = bpy.data.collections.new("leaf")
    bpy.context.scene.collection.children.link(leaf_coll)
    leaf = R["make_leaf"](leaf_coll, kk)
    hinge = Matrix.Translation((doors[0] - R["DOOR_W"] / 2, R["PART_T"], 0)) @ Matrix.Rotation(math.radians(100), 4, 'Z')
    bpy.context.view_layer.update()
    for ob in leaf:
        if ob.parent is None:
            ob.matrix_world = hinge @ ob.matrix_world
    tc = R["make_torn"](coll, kk + 1)
    tc.location = (doors[1], 0.06, 0.02 + R["CANVAS_H"] / 2)
    return backs, doors


def look_chute_back(doors, tag):
    sc = bpy.context.scene
    G6["setup_render"](sc)
    for ob in list(sc.objects):
        if ob.type == 'MESH' and not any(m is not None and m.name == "PG | canvas" for m in ob.data.materials):
            k.surface_uvs(ob)
    k.preview_materials()
    R["pg_canvas"].canvas_material_preview()
    cd = bpy.data.cameras.new("cam")
    cd.type = 'ORTHO'
    cam = bpy.data.objects.new("cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    cx = doors[1]
    # "": through the torn canvas from the room (A12c's view); _north: from the next room, both doorways
    for suffix, target, d3, scale, res in (("", Vector((cx, 0, 1.75)), Vector((0.12, -1.0, 0.1)), 4.0, (1000, 1000)),
                                           ("_north", Vector(((doors[0] + doors[1]) / 2, 1.0, 1.7)), Vector((0.2, 1.0, 0.15)), 7.5, (1200, 900))):
        sc.render.resolution_x, sc.render.resolution_y = res
        dd = d3.normalized()
        cd.ortho_scale = scale
        cam.location = target + dd * 30
        cam.rotation_euler = (-dd).to_track_quat('-Z', 'Y').to_euler()
        out = os.path.join(STILLS, "pg_g7_chuteback_%s%s.png" % (tag, suffix))
        sc.render.filepath = out
        bpy.ops.render.render(write_still=True)
        if suffix == "":
            G6["side_by_side"](os.path.join(REF, "pg_g7_ref_A12c_torn_canvas.png"), out, out.replace(".png", "_cmp.png"))


# ------------------------------------------------------------------ the servants' way's ladders

POCKET_Y = 15.0
LAD_RW = 0.2                 # a rail's width across (two boards), as G2's 0.24 scaled to the 1.2 m plate
LAD_D = 0.2                  # the rails' depth, inside the plate's 0.3
RUNG_H, RUNG_T = 0.16, 0.08


def make_ladder(coll, kk):
    """Room kk's ladder in section coordinates: on the plate x HATCH_X0 .. HATCH_X1, its south face at the hole's north
    edge (y z0 + 1.0), from the way's floor to the room's floor (flush - nothing over the hole's rim to trip on)."""
    wood, iron = mat("wood"), mat("iron")
    z0 = R["room_z0"](kk) + 0.3
    yf = z0 + 1.0                                     # the plate's south face: the climbing face
    x0, x1 = R["HATCH_X0"], R["HATCH_X1"]
    obs = []
    for xr in (x0 + LAD_RW / 2, x1 - LAD_RW / 2):
        for dx in (-LAD_RW / 4, LAD_RW / 4):
            dz = 0.0 if dx < 0 else -0.004
            obs.append(rounded_box("pg_g7_ladder rail", (LAD_RW / 2 - 0.004, LAD_D, SKY - POCKET_Y + dz),
                                   (xr + dx, yf + LAD_D / 2, (SKY + POCKET_Y + dz) / 2), 0.012, segs=2, mat=wood, coll=coll))
    ys = []
    y = POCKET_Y + 0.3
    while y < SKY - 0.1:                              # the builder's rungs: every 0.35 m from 0.3 up
        ys.append(y)
        y += 0.35
    yr = yf - RUNG_T / 2 + 0.02
    for i, y in enumerate(ys):
        obs.append(rounded_box("pg_g7_ladder rung", (x1 - x0 - 0.06, RUNG_T, RUNG_H), ((x0 + x1) / 2, yr, y), 0.012, segs=2,
                               mat=wood, coll=coll))
    for i, y in enumerate(ys):
        if i % 2 and i != len(ys) - 1:
            continue
        for xr in (x0 + LAD_RW / 2, x1 - LAD_RW / 2):
            obs.append(rounded_box("pg_g7_ladder strap", (LAD_RW + 0.03, 0.015, 0.22), (xr, yf - RUNG_T + 0.012, y), 0.004,
                                   segs=1, mat=iron, coll=coll))
            for dy in (-0.06, 0.06):
                obs.append(blob("pg_g7_ladder bolt", (xr, yf - RUNG_T + 0.004, y + dy), (0.026, 0.012, 0.026), coll, slot="iron"))
    for ob in obs:
        for i, m in enumerate(ob.data.materials):
            if m is not None and m.name.startswith("PG | iron"):
                ob.data.materials[i] = k.slot("iron")
    return obs


def ladder_scene(coll, kk):
    """The ladder in its shaft: the way's floor, the room's floor round the hole (grey), the confirmed lid, rim and rails."""
    lad = make_ladder(coll, kk)
    z0 = R["room_z0"](kk) + 0.3
    make_hatch_rails(coll, kk)
    placed = bpy.data.collections.new("placed")
    bpy.context.scene.collection.children.link(placed)
    pose = Matrix.Translation(((R["HATCH_X0"] + R["HATCH_X1"]) / 2, z0 + 0.02, SKY)) @ Matrix.Rotation(math.radians(90), 4, 'X')
    for ob in R["make_lid"](placed):
        ob.matrix_world = pose @ ob.matrix_world
    R["make_hatch_rim"](placed, kk)
    for size, at in (((4.0, 3.6, 0.5), (R["HATCH_X0"] - 2.0, z0 + 0.5, SKY - 0.25)),
                     ((1.2, 1.6, 0.5), (5.4, z0 + 1.8, SKY - 0.25)),
                     ((1.2, 0.6, 0.5), (5.4, z0 - 0.3, SKY - 0.25)),
                     ((8.0, 6.0, 0.5), (3.0, z0 + 0.5, POCKET_Y - 0.25))):
        rounded_box("preview floor", size, at, 0.002, segs=1, mat=mat("floor"), coll=coll)
    rounded_box("preview side wall", (0.5, 6.0, 4.0), (R["ROOM_X"] + 0.25, z0 + 0.5, POCKET_Y + 2.0), 0.002, segs=1,
                mat=mat("plaster"), coll=coll)
    return lad


def look_ladder(kk, tag):
    sc = bpy.context.scene
    G6["setup_render"](sc)
    for ob in list(sc.objects):
        if ob.type == 'MESH':
            k.surface_uvs(ob)
    k.preview_materials()
    cd = bpy.data.cameras.new("cam")
    cd.type = 'ORTHO'
    cam = bpy.data.objects.new("cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    z0 = R["room_z0"](kk) + 0.3
    # "": in the way, from the south-west, the way a fallen runner sees it; _top: down the hole from the room
    for suffix, target, d3, scale, res in (("", Vector((5.4, z0 + 1.0, 16.9)), Vector((-0.45, -1.0, 0.15)), 4.4, (800, 1000)),
                                           ("_top", Vector((5.4, z0 + 0.8, 18.0)), Vector((-0.5, -0.6, 1.0)), 3.4, (1000, 1000))):
        sc.render.resolution_x, sc.render.resolution_y = res
        dd = d3.normalized()
        cd.ortho_scale = scale
        cam.location = target + dd * 30
        cam.rotation_euler = (-dd).to_track_quat('-Z', 'Y').to_euler()
        out = os.path.join(STILLS, "pg_g7_ladder_%s%s.png" % (tag, suffix))
        sc.render.filepath = out
        bpy.ops.render.render(write_still=True)
        if suffix == "":
            G6["side_by_side"](os.path.join(HERE, "stills", "g2", "ref", "A07_ladder.png"), out, out.replace(".png", "_cmp.png"))


# ------------------------------------------------------------------ the apron and the rooms' floors

FLOOR_DECKS = ["PG balcony apron"] + ["PG portrait room %d floor" % i for i in range(1, 5)] + ["PG exit floor"]


def deck_rects():
    """Every deck of FLOOR_DECKS as (x0, x1, z0, z1, y0, y1) in Unity section coordinates, off the blockout dump."""
    out = []
    for n in k.dump()["nodes"]:
        if n["name"] in FLOOR_DECKS:
            m = n["matrix"]
            out.append((m[3] - m[0] / 2, m[3] + m[0] / 2, m[11] - m[10] / 2, m[11] + m[10] / 2, m[7] - m[5] / 2, m[7] + m[5] / 2))
    return out


def make_floors(coll):
    """One object: a box per deck, exactly the deck (no lip over the hatch holes' edges or under the partitions), the top
    with world-metre UVs (x, z) so the library's 1 m slabs line up across the decks and with the rest of the hall; the
    sides with (along, down) metres."""
    bm = bmesh.new()
    for x0, x1, z0, z1, y0, y1 in deck_rects():
        r = bmesh.ops.create_cube(bm, size=1.0)
        for v in r["verts"]:
            v.co.x = (x0 + x1) / 2 + v.co.x * (x1 - x0)
            v.co.y = (z0 + z1) / 2 + v.co.y * (z1 - z0)
            v.co.z = (y0 + y1) / 2 + v.co.z * (y1 - y0)
    bm.normal_update()
    uv = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        n = f.normal
        for l in f.loops:
            c = l.vert.co
            if abs(n.z) > 0.5:
                l[uv].uv = (c.x, c.y)
            elif abs(n.x) > 0.5:
                l[uv].uv = (c.y, c.z)
            else:
                l[uv].uv = (c.x, c.z)
    ob = k.new_object("pg_g7_floors", bm, coll, ("floor_border",))
    return [ob]


def floors_scene(coll):
    """The floors with the confirmed balcony rail, the holes' rails, lids and ladders, partition 1 and grey walls."""
    floors = make_floors(coll)
    R["make_balustrade"](coll)
    for kk in range(5):
        make_hatch_rails(coll, kk)
        z0 = R["room_z0"](kk) + 0.3
        pose = Matrix.Translation(((R["HATCH_X0"] + R["HATCH_X1"]) / 2, z0 + 0.02, SKY)) @ Matrix.Rotation(math.radians(90), 4, 'X')
        for ob in R["make_lid"](coll):
            ob.matrix_world = pose @ ob.matrix_world
        R["make_hatch_rim"](coll, kk)
    pc = bpy.data.collections.new("partition")
    bpy.context.scene.collection.children.link(pc)
    obs, doors = R["make_partition"](pc, 0)
    bpy.context.view_layer.update()
    for ob in obs:
        if ob.parent is None:
            ob.matrix_world = Matrix.Translation((0, R["PARTITION_Z"][0], SKY)) @ ob.matrix_world
    R["preview_canvases"](pc, doors, 0)
    for ob in pc.objects:
        if ob.name.startswith("preview canvas"):
            ob.matrix_world = Matrix.Translation((0, R["PARTITION_Z"][0], SKY)) @ ob.matrix_world
    for size, at in (((4.0, 21.6, 6.0), (8.0, 148.8, 21.0)), ((4.0, 21.6, 6.0), (-8.0, 148.8, 21.0))):
        rounded_box("preview rooms wall", size, at, 0.002, segs=1, mat=mat("plaster"), coll=coll)
    rounded_box("preview balcony face", (20.0, 0.3, 4.5), (0, 138.0 - 0.15 + 0.0, 16.0), 0.002, segs=1, mat=mat("plaster"), coll=coll)
    return floors


def look_floors(tag):
    sc = bpy.context.scene
    G6["setup_render"](sc)
    for ob in list(sc.objects):
        if ob.type == 'MESH' and not ob.name.startswith("pg_g7_floors") and not any(
                m is not None and m.name == "PG | canvas" for m in ob.data.materials):
            k.surface_uvs(ob)
    k.preview_materials()
    R["pg_canvas"].canvas_material_preview()
    cd = bpy.data.cameras.new("cam")
    cd.type = 'ORTHO'
    cam = bpy.data.objects.new("cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    # "": PG_C8's view - across the apron to partition 1 from the rail, a little above; _wide: the whole balcony
    for suffix, target, d3, scale, res in (("", Vector((-1.5, 141.0, 19.4)), Vector((0.08, -1.0, 0.6)), 9.0, (1400, 900)),
                                           ("_wide", Vector((0.0, 145.0, 18.5)), Vector((-0.35, -1.0, 1.6)), 22.0, (1400, 1000))):
        sc.render.resolution_x, sc.render.resolution_y = res
        dd = d3.normalized()
        cd.ortho_scale = scale
        cam.location = target + dd * 40
        cam.rotation_euler = (-dd).to_track_quat('-Z', 'Y').to_euler()
        out = os.path.join(STILLS, "pg_g7_floors_%s%s.png" % (tag, suffix))
        sc.render.filepath = out
        bpy.ops.render.render(write_still=True)
        if suffix == "":
            G6["side_by_side"](os.path.join(CONCEPT, "PG_C8_portrait_rooms.png"), out, out.replace(".png", "_cmp.png"))



# ------------------------------------------------------------------ G7's last grey (pg-top, 12-13: the main session passing
# on the user's "응, 맡겨"): the frames' doors' / north end wall's stone (pg_g8_shell niche_linings, pg_g8_north_wall)

import random as _random

STONE = "plaster"                 # the doors' and the north end wall's cream (PG_T1 swatch 8)
ST_ROUND, ST_J = .045, .004       # pg_g8_shell.LINE_ROUND, its joint half-width
ST_COURSE = 2.3 / 3               # the doors' course
ST_P = .06                        # blocks proud of the grey face


def _cuts(rnd, a, b, lo, hi):
    out, at = [a], a
    while b - at > hi:
        at += rnd.uniform(lo, hi)
        out.append(at)
    if b - at < lo * .6 and len(out) > 1:
        out.pop()
    out.append(b)
    return list(zip(out, out[1:]))


ST_SEGS = 2                       # the blocks' rounding segments (12-13 lightening: 3 -> 2, the same at game distance)


def _box3(name, lo, hi, r, coll, slot=STONE, segs=None):
    """A rounded box between corners lo and hi (Blender xyz)."""
    size = tuple(abs(b - a) for a, b in zip(lo, hi))
    c = tuple((a + b) / 2 for a, b in zip(lo, hi))
    segs = ST_SEGS if segs is None else segs
    return rounded_box(name, size, c, min(r, min(size) / 2.05), segs=segs if r > .01 else 1, mat=mat(slot), coll=coll)


def block_face(name, coll, rnd, plane, a0, a1, v0, v1, course=ST_COURSE, lo=.9, hi=1.7, backing=True):
    """Cream blocks on a vertical face: plane = ('y', c, s) - Unity z = c facing s (Blender y), along x a0..a1;
    or ('x', c, s) - Unity x = c facing s, along Blender y; v0..v1 Unity height. A flat backing behind the joints."""
    ax, c, s = plane
    obs = []

    def put(u0, u1, w0, w1, proud, back):
        n0, n1 = sorted((c + s * proud, c - s * back))
        if ax == 'y':
            return _box3(name, (u0, n0, w0), (u1, n1, w1), ST_ROUND if proud > .02 else .002, coll)
        return _box3(name, (n0, u0, w0), (n1, u1, w1), ST_ROUND if proud > .02 else .002, coll)
    if backing:
        obs.append(put(a0, a1, v0, v1, .01, .03))
    v = v0
    while v < v1 - .05:
        w1 = min(v1, v + course)
        if v1 - w1 < course * .5:
            w1 = v1
        for u0, u1 in _cuts(rnd, a0, a1, lo, hi):
            obs.append(put(u0 + ST_J, u1 - ST_J, v + ST_J, w1 - ST_J, ST_P, .05))
        v = w1
    return obs


def slab_soffit(name, coll, rnd, x0, x1, z0, z1, y, lo=.8, hi=1.5, depth=.06):
    """Slabs on an underside at Unity height y (their faces `depth` below it), in rows across x, each row 1.2 .. 1.8 m
    along Unity z, every slab its own length; a flat backing above the joints."""
    obs = [_box3(name, (x0, z0, y - .01), (x1, z1, y + .03), .002, coll)]
    for r0, r1 in _cuts(rnd, z0, z1, 1.2, 1.8):
        for u0, u1 in _cuts(rnd, x0, x1, lo, hi):
            obs.append(_box3(name, (u0 + ST_J, r0 + ST_J, y - depth), (u1 - ST_J, r1 - ST_J, y + .05), ST_ROUND, coll))
    return obs


def make_balcony(coll):
    """The mass under the rooms from the hall: its front (z 140.2, x +-10, 13.5 .. 18) in blocks, a moulded band and a
    plinth course; the mass's underside (13.5) and the apron's (18, z 138 .. 140.2) in slabs; a moulding under the
    apron's front edge (z 138) and round the mass's foot."""
    rnd = _random.Random(1307)
    obs = []
    F = 140.2
    obs += block_face("pg_g7_balcony front", coll, rnd, ('y', F, -1), -10.0, 10.0, 13.5 + .3, 18.0 - .35)
    # a plinth course along the foot and a moulded band at the top (under the apron), like the doors' frame cap
    obs.append(_box3("pg_g7_balcony band", (-10.0, F - .16, 13.5), (10.0, F + .05, 13.5 + .3), .035, coll))
    obs.append(_box3("pg_g7_balcony band", (-10.0, F - .10, 18.0 - .35), (10.0, F + .05, 18.0 - .05), .015, coll))
    obs.append(_box3("pg_g7_balcony band", (-10.0, F - .18, 18.0 - .17), (10.0, F + .05, 18.0), .035, coll))
    # the undersides
    obs += slab_soffit("pg_g7_balcony soffit", coll, rnd, -10.0, 10.0, F - .2, 159.6, 13.5)
    obs += slab_soffit("pg_g7_balcony apron soffit", coll, rnd, -10.0, 10.0, 138.0, F, 18.0)
    # the apron's edge: a cornice under its front (z 138), a fillet and a cove
    obs.append(_box3("pg_g7_balcony edge", (-10.0, 138.0 - .06, 18.0 - .22), (10.0, 138.0 + .35, 18.0 + .01), .05, coll))
    obs.append(_box3("pg_g7_balcony edge", (-10.0, 138.0 - .02, 18.0 - .32), (10.0, 138.0 + .25, 18.0 - .2), .03, coll))
    return obs


def _plaster_sweep(name, path, coll, cloth=False):
    """pg_walls_tripo's sweep (walnut wainscot, stone cornice) along `path`, 5.5 m tall from 18.5; its cloth swapped for
    plaster unless `cloth`."""
    import pg_walls_tripo as W
    src = W.load_bay()
    sec = W.Section(src)
    bpy.data.objects.remove(src)
    wall = W.wall_run(sec, path, 24.0 - SKY, name, origin=0, collection=coll)
    W.wall_material()
    W.cloth_material()
    if not cloth:
        wall.data.materials[1] = k.slot("plaster")
    wall.location.z = SKY
    return wall


def make_sidewalls(coll):
    """The rooms' side walls inside (x +-6, the room between, z 143 .. 159.6) and their apron faces (z 143, x 6 .. 10)."""
    obs = []
    i = .05                                                    # the sweep's cloth/plaster this far into the room
    obs.append(_plaster_sweep("pg_g7_sidewall W", [(-6.0 + i, 143.0), (-6.0 + i, 159.6)], coll))
    obs.append(_plaster_sweep("pg_g7_sidewall E", [(6.0 - i, 159.6), (6.0 - i, 143.0)], coll))
    obs.append(_plaster_sweep("pg_g7_sidewall apron W", [(-9.9, 143.0 - .1), (-6.0, 143.0 - .1)], coll, cloth=True))
    obs.append(_plaster_sweep("pg_g7_sidewall apron E", [(6.0, 143.0 - .1), (9.9, 143.0 - .1)], coll, cloth=True))
    return obs


WAY_Y0, WAY_Y1 = 15.0, 18.0
WAY_WALLS = [140.5] + [z for z in (144.0, 147.5, 151.0, 154.5)]


def board_face(name, coll, rnd, plane, a0, a1, v0, v1):
    """Rough upright walnut boards on two battens (the chute's back), on a vertical face as block_face's plane."""
    ax, c, s = plane
    obs = []

    def put(u0, u1, w0, w1, proud, back, r=.008):
        n0, n1 = sorted((c + s * proud, c - s * back))
        if ax == 'y':
            return _box3(name, (u0, n0, w0), (u1, n1, w1), r, coll, slot="walnut", segs=2)
        return _box3(name, (n0, u0, w0), (n1, u1, w1), r, coll, slot="walnut", segs=2)
    obs.append(put(a0, a1, v0, v1, .005, .03, .002))
    n = max(1, round((a1 - a0) / .27))
    bw = (a1 - a0) / n
    for i in range(n):
        d = (0.0, .006, -.003, .004, -.005)[i % 5]
        obs.append(put(a0 + bw * i + .006, a0 + bw * (i + 1) - .006, v0 + .01, v1 - .01 + (0, -.02, .01)[i % 3], .035 + d, .0))
    for vc in (v0 + .5, v1 - .55):
        obs.append(put(a0 + .05, a1 - .05, vc - .08, vc + .08, .075, -.03))
    return obs


def make_way(coll):
    """The servants' way: boards on every wall face, a plank floor, joists under the rooms' floors."""
    rnd = _random.Random(1508)
    obs = []
    for z in WAY_WALLS:
        t = .3
        if z == 140.5:
            obs += board_face("pg_g7_way wall", coll, rnd, ('y', z, 1), -6.0, 6.0, WAY_Y0, WAY_Y1)      # S wall's north face
        else:
            obs += board_face("pg_g7_way wall", coll, rnd, ('y', z, -1), -6.0, 6.0, WAY_Y0, WAY_Y1)
            obs += board_face("pg_g7_way wall", coll, rnd, ('y', z + t, 1), -6.0, 6.0, WAY_Y0, WAY_Y1)
    obs += board_face("pg_g7_way wall", coll, rnd, ('y', 158.0, -1), -6.0, 6.0, WAY_Y0, WAY_Y1)        # the mass's N end
    for s in (-1, 1):                                                                                 # the mass's sides
        obs += board_face("pg_g7_way wall", coll, rnd, ('x', s * 6.0, -s), 140.5, 158.0, WAY_Y0, 18.5)
    # the floor: honey planks along z, 0.22 wide, butt joints staggered
    for i in range(int(12 / .22)):
        x0 = -6.0 + i * .22
        x1 = min(6.0, x0 + .22)
        for z0, z1 in _cuts(rnd, 140.5, 158.0, 2.0, 3.6):
            obs.append(_box3("pg_g7_way floor", (x0 + .004, z0 + .004, WAY_Y0 - .06), (x1 - .004, z1 - .004, WAY_Y0 + .005 + rnd.uniform(0, .006)),
                             .006, coll, slot="wood", segs=1))
    obs.append(_box3("pg_g7_way floor", (-6.0, 140.5, WAY_Y0 - .07), (6.0, 158.0, WAY_Y0 - .01), .002, coll, slot="wood"))
    # joists under the rooms' floors (18.0), across x, every 0.9 m
    z = 141.0
    while z < 157.8:
        obs.append(_box3("pg_g7_way joist", (-6.0, z - .08, 17.78), (6.0, z + .08, 18.0), .012, coll, slot="walnut", segs=2))
        z += .9
    return obs


def make_landing(coll):
    """The west landing: its top in floor_border slabs (world metres), the back wall (x -12) in blocks, a slab ceiling."""
    rnd = _random.Random(1131)
    obs = []
    bm = bmesh.new()
    r = bmesh.ops.create_cube(bm, size=1.0)
    for v in r["verts"]:
        v.co.x = -11.0 + v.co.x * 2.0
        v.co.y = 137.25 + v.co.y * 11.5
        v.co.z = 18.25 + v.co.z * .5
    bm.normal_update()
    uv = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        n = f.normal
        for l in f.loops:
            c = l.vert.co
            l[uv].uv = (c.x, c.y) if abs(n.z) > .5 else ((c.y, c.z) if abs(n.x) > .5 else (c.x, c.z))
    obs.append(k.new_object("pg_g7_landing top", bm, coll, ("floor_border",)))
    obs += block_face("pg_g7_landing back", coll, rnd, ('x', -12.0, 1), 131.5, 143.0, SKY, 22.5)
    # R1083 12-15 (the user's screenshot: grey left in the landing): the niche's two ends - the neighbouring wall blocks'
    # faces at z 131.5 (south, facing north) and z 143 (north, facing south), x -12 .. -10 - in the same blocks
    obs += block_face("pg_g7_landing end S", coll, rnd, ('y', 131.5, 1), -12.0, -10.0, SKY, 22.5)
    obs += block_face("pg_g7_landing end N", coll, rnd, ('y', 143.0, -1), -12.0, -10.0, SKY, 22.5)
    obs += slab_soffit("pg_g7_landing ceiling", coll, rnd, -12.0, -10.0, 131.5, 143.0, 22.5)
    return obs


def rest_scene(coll):
    """All four, with the confirmed neighbours for the stills (floors, rail, partition 1, ladders, north wall's grey)."""
    parts = {"balcony": make_balcony(coll), "sidewalls": make_sidewalls(coll), "way": make_way(coll), "landing": make_landing(coll)}
    ctx = bpy.data.collections.new("context")
    bpy.context.scene.collection.children.link(ctx)
    make_floors(ctx)
    R["make_balustrade"](ctx)
    for kk in range(5):
        make_hatch_rails(ctx, kk)
        make_ladder(ctx, kk)
    pc = bpy.data.collections.new("partition")
    bpy.context.scene.collection.children.link(pc)
    for p in range(5):
        obs, doors = R["make_partition"](pc, p)
        bpy.context.view_layer.update()
        for ob in obs:
            if ob.parent is None:
                ob.matrix_world = Matrix.Translation((0, R["PARTITION_Z"][p], SKY)) @ ob.matrix_world
        if p == 0:
            R["preview_canvases"](pc, doors, 0)
            for ob in pc.objects:
                if ob.name.startswith("preview canvas"):
                    ob.matrix_world = Matrix.Translation((0, R["PARTITION_Z"][0], SKY)) @ ob.matrix_world
    rounded_box("preview hall floor", (20.0, 30.0, .5), (0, 145.0, -.25), .002, segs=1, mat=mat("floor"), coll=ctx)
    return parts


def look_rest(tag):
    sc, cam = k.still_setup(1400, 900, lens=24)
    for ob in list(sc.objects):
        if ob.type == 'MESH' and ob.data.materials and all(
                m is not None and m.name.startswith("PG | ") and m.name not in k.KEEP_UVS and m.name not in ("PG | wall", "PG | wall_cloth")
                for m in ob.data.materials) and not ob.name.startswith(("pg_g7_floors", "pg_g7_landing top")):
            k.surface_uvs(ob)
    k.preview_materials()
    R["pg_canvas"].canvas_material_preview()
    shots = (("balcony", (0, 140.2, 15.5), 0, -12, 15.0),            # from the hall below, C8's front
             ("balcony_under", (0, 146.0, 13.5), 20, -35, 10.0),
             ("sidewalls", (-6.0, 145.2, 20.5), 70, 2, 4.5),           # in room 1, the west wall
             ("sidewalls_apron", (7.5, 143.0, 20.5), -10, 4, 7.0),
             ("way", (-1.5, 141.2, 16.2), 160, 8, 2.4),
             ("landing", (-11.0, 137.0, 19.5), 70, 25, 7.0))
    outs = []
    for suffix, t, yaw, pitch, d in shots:
        k.aim(cam, Vector(t), yaw, pitch, d)
        out = os.path.join(STILLS, "pg_g7_rest_%s_%s.png" % (tag, suffix))
        sc.render.filepath = out
        bpy.ops.render.render(write_still=True)
        outs.append(out)
    G6["side_by_side"](os.path.join(CONCEPT, "PG_C8_portrait_rooms.png"), outs[0], outs[0].replace(".png", "_cmp.png"))
    return outs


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
    elif part == "boxfloor":
        p = int(argv[1]) if len(argv) > 1 else 0
        tag = argv[2] if len(argv) > 2 else "v1"
        floors, doors = box_floor_scene(coll, p)
        bpy.context.view_layer.update()
        print("BOX FLOOR: %d objects, %d tris" % (len(floors) // 2, k.tris(floors) // 2))
        look_box_floor(doors, tag)
    elif part == "chuteback":
        p = int(argv[1]) if len(argv) > 1 else 0
        tag = argv[2] if len(argv) > 2 else "v1"
        backs, doors = chute_back_scene(coll, p)
        bpy.context.view_layer.update()
        print("CHUTE BACK: %d objects, %d tris" % (len(backs), k.tris(backs)))
        look_chute_back(doors, tag)
    elif part == "ladder":
        kk = int(argv[1]) if len(argv) > 1 else 1
        tag = argv[2] if len(argv) > 2 else "v1"
        lad = ladder_scene(coll, kk)
        bpy.context.view_layer.update()
        print("LADDER room %d: %d objects, %d tris" % (kk, len(lad), k.tris(lad)))
        look_ladder(kk, tag)
    elif part == "floors":
        tag = argv[1] if len(argv) > 1 else "v1"
        floors = floors_scene(coll)
        bpy.context.view_layer.update()
        print("FLOORS: %d decks, %d tris" % (len(deck_rects()), k.tris(floors)))
        look_floors(tag)
    elif part == "rest":
        tag = argv[1] if len(argv) > 1 else "v1"
        parts = rest_scene(coll)
        bpy.context.view_layer.update()
        for name, obs in parts.items():
            print("REST %s: %d objects, %d tris" % (name, len(obs), k.tris(obs)))
        look_rest(tag)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g7_rest.blend"))


main()

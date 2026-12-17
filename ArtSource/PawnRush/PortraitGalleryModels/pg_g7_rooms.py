"""G7 the end balcony, the portrait rooms and the equestrian portrait (pg-top, 2026-12-12), part by part like G6.

    blender -b --factory-startup --python pg_g7_rooms.py -- <part> [index]

Parts (each compared with its PG_A12 cell in stills/g7/ref/, the user's OK before the next):
  partition [k]   the walnut partition k (0..4) with its two portraits' gilt frames (A12a)  - user OK v4, 12-12
  door [k]        the portraits: the canvas (both alike, closed) and the hidden door's leaf swung open (A12b) - user OK v3
  torn [k]        the chute's canvas torn through: a ragged hole, its flaps peeled out and folded over (A12c) - user OK v9
  hatch [k]       the servants' way's trapdoor in room k's floor: the lid stood open against its rail, the hole's rim (A12d)
                  - user OK v4
  rail            the balcony's balustrade over the hall (A12e): cream stone posts, plinth and turned balusters, a walnut
                  handrail; on the grey box's "PG balcony rail" (x -10 .. 10, z 138 .. 138.2, 1.1 m tall)

Frame: Blender (x, y, z) = Unity (x, z - PartitionZ[k], y - SkyY): the partition's south face (where the portraits hang,
facing the player who comes from the balcony) is y = 0 and faces -y, its north face y = 1; the room's floor is z = 0.
Grey box (PortraitGalleryBuilder.Balcony / RoomPortraits): the partition runs x -6 .. 6, z -0.5 .. 5.5 (the ceiling),
1 m thick; two doorways 2.4 x 3.2 from the floor at DoorWest / DoorEast; the builder's canvas (y +0.06, 2.36 x 3.16)
and its torn / opened states stay the builder's - here only the wall and the frames round them.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_kit as k  # noqa: E402
import pg_parts  # noqa: E402
import pg_canvas  # noqa: E402

STILLS = os.path.join(HERE, "stills", "g7")
REF = os.path.join(STILLS, "ref")

# the G6 helpers (rounded_box, boolean_cut, setup_render, side_by_side) without running G6
_src = open(os.path.join(HERE, "pg_g6_louvers.py"), encoding="utf-8").read().replace("\nmain()\n", "\n")
G6 = {"__file__": os.path.join(HERE, "pg_g6_louvers.py"), "__name__": "pg_g6_louvers"}
exec(compile(_src, G6["__file__"], "exec"), G6)
rounded_box, boolean_cut = G6["rounded_box"], G6["boolean_cut"]

# PortraitGalleryTimes
PARTITION_Z = (143.0, 146.5, 150.0, 153.5, 157.0)
DOOR_WEST = (-3.0, 0.0, -3.0, 0.0, -1.5)
DOOR_EAST = (0.0, 3.0, 0.0, 3.0, 1.5)
DOOR_W, DOOR_TALL, PART_T = 2.4, 3.2, 1.0
ROOM_X, TOP, FOOT = 6.0, 5.5, -0.5

# the wall's dressing heights (floor z = 0), read off A12a: a plinth a sixth of the door, a rail over the frames, a
# frieze of panels, a deep cornice under the ceiling; the pilasters at the side walls.
PLINTH = 0.55
RAIL_Z = (3.66, 3.78)
CORNICE = 0.5
PIL_W, PIL_OUT = 0.55, 0.14
FRAME_RAIL, FRAME_DEPTH = 0.26, 0.15     # chunky like A12a (a tenth of the canvas wide)
CANVAS_W, CANVAS_H = DOOR_W - 0.04, DOOR_TALL - 0.04


def mat(name):
    return k.slot(name)


def closed(sec):
    return sec + [sec[0]]


def sweep_obj(name, section, path, slot, coll, loop=True):
    bm = k.sweep(closed(section), path, closed=loop, mat=0)
    if not loop:                                   # cap the ends of an open run
        pass
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return k.new_object(name, bm, coll, (slot,))


def rect(x0, z0, x1, z1):
    return [(x0, z0), (x1, z0), (x1, z1), (x0, z1)]


# a field panel: a small bolection moulding round the field, a pillowed raised panel, a gold inlay line on it
MOULD = [(0.0, 0.0), (0.0, 0.035), (-0.012, 0.062), (-0.035, 0.072), (-0.058, 0.058), (-0.07, 0.035), (-0.085, 0.022),
         (-0.095, 0.0)]
PANEL_OUT = 0.05
INLAY = [(0.014, PANEL_OUT - 0.004), (0.014, PANEL_OUT + 0.01), (0.006, PANEL_OUT + 0.016), (-0.006, PANEL_OUT + 0.016),
         (-0.014, PANEL_OUT + 0.01), (-0.014, PANEL_OUT - 0.004)]


def field(name, x0, z0, x1, z1, coll, out):
    out.append(sweep_obj(name + " moulding", MOULD, rect(x0, z0, x1, z1), "walnut", coll))
    i = 0.1
    w, h = x1 - x0 - 2 * i, z1 - z0 - 2 * i
    out.append(rounded_box(name + " panel", (w, PANEL_OUT, h), ((x0 + x1) / 2, -PANEL_OUT / 2, (z0 + z1) / 2), 0.035,
                           segs=3, mat=mat("walnut"), coll=coll))
    g = 0.2 if min(x1 - x0, z1 - z0) > 0.7 else 0.16
    if min(x1 - x0, z1 - z0) > 2 * g + 0.1:
        out.append(sweep_obj(name + " inlay", INLAY, rect(x0 + g, z0 + g, x1 - g, z1 - g), "gold", coll))


def split(x0, x1, most):
    n = max(1, math.ceil((x1 - x0) / most))
    w = (x1 - x0) / n
    return [(x0 + i * w, x0 + (i + 1) * w) for i in range(n)]


def arc_tube(name, c, R, r, a0, a1, coll, squash=0.75, segs=18, ring=10, taper=0.5):
    """A gilt C-scroll: a tube round an arc (centre c, radius R, from angle a0 to a1 in the wall's xz plane), standing
    proud (-y) and thinning to `taper` of r at its end; both ends capped."""
    bm = bmesh.new()
    rings = []
    for i in range(segs + 1):
        t = i / segs
        a = a0 + (a1 - a0) * t
        rr = r * (1 - (1 - taper) * t)
        radial = Vector((math.cos(a), 0, math.sin(a)))
        p = Vector(c) + radial * R
        rings.append([bm.verts.new(p + radial * rr * math.cos(b) + Vector((0, -rr * squash * math.sin(b) - rr * squash, 0)))
                      for b in (2 * math.pi * j / ring for j in range(ring))])
    for i in range(segs):
        for j in range(ring):
            bm.faces.new((rings[i][j], rings[i][(j + 1) % ring], rings[i + 1][(j + 1) % ring], rings[i + 1][j]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = k.new_object(name, bm, coll, ("gold",))
    for f in ob.data.polygons:
        f.use_smooth = True
    return ob


def blob(name, c, size, coll, rot=0.0, slot="gold"):
    """A smooth gilt boss / leaf: an ellipsoid (size = half axes x, y, z), its back on the frame, turned `rot` in xz."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=12, radius=1.0)
    m = Matrix.Translation(c) @ Matrix.Rotation(rot, 4, 'Y') @ Matrix.Diagonal((size[0], size[1], size[2], 1))
    bmesh.ops.transform(bm, matrix=m, verts=bm.verts)
    ob = k.new_object(name, bm, coll, (slot,))
    for f in ob.data.polygons:
        f.use_smooth = True
    return ob


def crest(name, x, z, coll, s=1.0):
    """A12a's top cartouche: a shell fan of seven petals over a round boss, a C-scroll curling out each side, little
    leaves down the rail. (x, z) = the middle of the frame's outer top edge; it stands on the rail's top."""
    y0 = -FRAME_DEPTH * 0.55
    obs = [blob(name + " boss", (x, y0 - 0.03 * s, z - 0.02 * s), (0.08 * s, 0.06 * s, 0.075 * s), coll)]
    for i in range(7):
        a = math.radians(-66 + 22 * i)
        L = (0.2 if i in (2, 3, 4) else 0.16) * s
        c = Vector((x + math.sin(a) * L * 0.62, y0 - 0.02 * s, z - 0.01 * s + math.cos(a) * L * 0.62))
        obs.append(blob("%s petal %d" % (name, i), c, (0.045 * s, 0.045 * s, L * 0.55), coll, rot=a))
    for sx in (-1, 1):
        obs.append(arc_tube(name + " scroll", (x + sx * 0.2 * s, y0 + 0.02, z - 0.02 * s), 0.075 * s, 0.032 * s,
                            math.radians(90 - sx * 90 if sx > 0 else 90), math.radians(-200 if sx > 0 else 380), coll))
        obs.append(blob(name + " leaf", (x + sx * 0.34 * s, y0, z - 0.06 * s), (0.11 * s, 0.035 * s, 0.035 * s), coll,
                        rot=sx * math.radians(-15)))
    return obs


def side_ornament(name, x, z, coll, sx, s=1.0):
    """A12a's mid-side ornament: an oval boss on the rail with a scroll curling out above and below it."""
    y0 = -FRAME_DEPTH * 0.55
    obs = [blob(name + " boss", (x, y0 - 0.03 * s, z), (0.06 * s, 0.06 * s, 0.11 * s), coll)]
    for sz in (-1, 1):                              # kept on the rail: the doorways' frames all but touch
        obs.append(blob(name + " collar", (x, y0 - 0.015 * s, z + sz * 0.13 * s), (0.045 * s, 0.04 * s, 0.025 * s), coll))
        obs.append(blob(name + " leaf", (x, y0, z + sz * 0.24 * s), (0.035 * s, 0.035 * s, 0.1 * s), coll))
        obs.append(blob(name + " bud", (x, y0 - 0.01 * s, z + sz * 0.37 * s), (0.03 * s, 0.03 * s, 0.03 * s), coll))
    return obs


def gilt_door_frame(name, cx, coll):
    """The builder's three-sided frame as a whole A03 gilt frame: its bottom rail (and corner scrolls) sunk under the
    room's floor, so the doorway is clear; a gilt foot block where each side meets the floor."""
    sunk = 0.45
    f = pg_parts.gilt_frame(name, CANVAS_W, CANVAS_H + sunk, rail=FRAME_RAIL, depth=FRAME_DEPTH, canvas=False,
                            collection=coll)
    f.location = (cx, 0.0, (CANVAS_H - sunk) / 2 + 0.02)
    obs = [f]
    top = (CANVAS_H - sunk) / 2 + 0.02 + (CANVAS_H + sunk) / 2 + FRAME_RAIL * 0.5
    obs += crest(name + " crest", cx, top + 0.02, coll, s=1.9)
    for s in (-1, 1):
        obs += side_ornament(name + " side", cx + s * (CANVAS_W / 2 + FRAME_RAIL / 2), 0.02 + CANVAS_H * 0.55, coll, s, s=1.7)
    for s in (-1, 1):
        x = cx + s * (CANVAS_W / 2 + FRAME_RAIL / 2)
        obs.append(rounded_box(name + " foot", (FRAME_RAIL + 0.08, FRAME_DEPTH + 0.06, 0.34), (x, -(FRAME_DEPTH + 0.06) / 2, 0.17),
                               0.025, mat=mat("gold"), coll=coll))
        obs.append(rounded_box(name + " foot cap", (FRAME_RAIL + 0.12, FRAME_DEPTH + 0.09, 0.06),
                               (x, -(FRAME_DEPTH + 0.09) / 2, 0.37), 0.02, mat=mat("gold"), coll=coll))
    return obs


def pilaster(name, cx, coll, out):
    w = PIL_W
    out.append(rounded_box(name + " shaft", (w, PIL_OUT, 4.3), (cx, -PIL_OUT / 2, 0.6 + 2.15), 0.03, mat=mat("walnut"), coll=coll))
    out.append(rounded_box(name + " base", (w + 0.12, PIL_OUT + 0.08, 0.62), (cx, -(PIL_OUT + 0.08) / 2, 0.31), 0.035,
                           mat=mat("walnut"), coll=coll))
    out.append(rounded_box(name + " base cap", (w + 0.16, PIL_OUT + 0.1, 0.07), (cx, -(PIL_OUT + 0.1) / 2, 0.64), 0.025,
                           mat=mat("walnut"), coll=coll))
    out.append(rounded_box(name + " capital", (w + 0.16, PIL_OUT + 0.1, 0.22), (cx, -(PIL_OUT + 0.1) / 2, 4.86), 0.035,
                           mat=mat("walnut"), coll=coll))
    out.append(rounded_box(name + " capital neck", (w + 0.06, PIL_OUT + 0.04, 0.08), (cx, -(PIL_OUT + 0.04) / 2, 4.72), 0.02,
                           mat=mat("walnut"), coll=coll))
    # a sunk panel line in gold down the shaft (A12a's pilasters)
    g = INLAY_P = [(0.012, PIL_OUT - 0.004), (0.012, PIL_OUT + 0.008), (-0.012, PIL_OUT + 0.008), (-0.012, PIL_OUT - 0.004)]
    out.append(sweep_obj(name + " inlay", g, rect(cx - w / 2 + 0.1, 0.85, cx + w / 2 - 0.1, 4.5), "gold", coll))


CORNICE_SEC = [(0.0, 0.0), (0.0, 0.08), (0.06, 0.08), (0.06, 0.1), (0.1, 0.12), (0.16, 0.13), (0.2, 0.17), (0.24, 0.25),
               (0.27, 0.3), (0.31, 0.32), (0.36, 0.32), (0.36, 0.36), (0.42, 0.36), (0.5, 0.36), (0.5, 0.0)]


def run_x(name, section, z, x0, x1, slot, coll, down=True):
    """A moulding along x at height z, its section's `out` going down (down=True: hung from z) or up."""
    bm = bmesh.new()
    sec = closed(section)
    rings = []
    for x in (x0, x1):
        rings.append([bm.verts.new((x, -u, z - o if down else z + o)) for o, u in sec])
    for j in range(len(sec) - 1):
        bm.faces.new((rings[0][j], rings[1][j], rings[1][j + 1], rings[0][j + 1]))
    bm.faces.new(rings[0][:-1])
    bm.faces.new(list(reversed(rings[1][:-1])))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = k.new_object(name, bm, coll, (slot,))
    for p in ob.data.polygons:
        p.use_smooth = False
    return ob


RAIL_SEC = [(0.0, 0.0), (0.0, 0.05), (0.02, 0.07), (0.05, 0.085), (0.08, 0.075), (0.1, 0.06), (0.12, 0.03), (0.12, 0.0)]
PLINTH_CAP = [(0.0, 0.0), (0.0, 0.11), (0.025, 0.13), (0.05, 0.13), (0.07, 0.115), (0.09, 0.1), (0.09, 0.0)]


def face_dressing(name, doors, coll, front=True):
    """Everything proud of one face (front: the portraits' side), built on y <= 0."""
    out = []
    edge = ROOM_X - PIL_W
    pilaster(name + " pilaster W", -ROOM_X + PIL_W / 2, coll, out)
    pilaster(name + " pilaster E", ROOM_X - PIL_W / 2, coll, out)
    out.append(run_x(name + " cornice", CORNICE_SEC, TOP, -ROOM_X, ROOM_X, "walnut", coll))
    out.append(run_x(name + " cornice bead", [(0.0, 0.0), (0.0, 0.33), (0.025, 0.345), (0.05, 0.33), (0.05, 0.0)],
                     TOP - 0.06, -ROOM_X, ROOM_X, "gold", coll))
    for sx in (-1, 1):                              # the cornice breaks forward over each pilaster (A12a)
        cx = sx * (ROOM_X - PIL_W / 2)
        out.append(rounded_box(name + " cornice block", (PIL_W + 0.2, 0.46, 0.3), (cx, -0.23, TOP - 0.17), 0.04,
                               mat=mat("walnut"), coll=coll))
        out.append(rounded_box(name + " cornice block cap", (PIL_W + 0.28, 0.52, 0.1), (cx, -0.26, TOP - 0.05), 0.03,
                               mat=mat("walnut"), coll=coll))
    out.append(run_x(name + " rail", RAIL_SEC, RAIL_Z[1], -edge, edge, "walnut", coll))
    half = DOOR_W / 2 + FRAME_RAIL + 0.04          # a frame's outer half width and a hair
    gaps = []                                      # the wall between the frames, along x, under the rail
    xs = sorted(doors)
    cur = -edge
    for cx in xs:
        gaps.append((cur, cx - half))
        cur = cx + half
    gaps.append((cur, edge))
    for gi, (a, b) in enumerate(gaps):
        if b - a < 0.25:
            continue
        # the plinth under this gap, its cap, a gold-lined panel in it
        out.append(rounded_box(name + " plinth", (b - a, 0.1, PLINTH), ((a + b) / 2, -0.05, PLINTH / 2), 0.02,
                               mat=mat("walnut"), coll=coll))
        out.append(run_x(name + " plinth cap", PLINTH_CAP, PLINTH, a, b, "walnut", coll))
        if b - a > 0.5:
            for i, (p0, p1) in enumerate(split(a + 0.08, b - 0.08, 1.6)):
                out.append(sweep_obj("%s plinth inlay %d %d" % (name, gi, i),
                                     [(0.012, 0.096), (0.012, 0.112), (-0.012, 0.112), (-0.012, 0.096)],
                                     rect(p0 + 0.06, 0.12, p1 - 0.06, PLINTH - 0.14), "gold", coll))
        if b - a > 0.45:
            for fi, (f0, f1) in enumerate(split(a, b, 2.5)):
                field("%s field %d %d" % (name, gi, fi), f0 + 0.06, PLINTH + 0.18, f1 - 0.06, RAIL_Z[0] - 0.12, coll, out)
    for i, (a, b) in enumerate(split(-edge + 0.08, edge - 0.08, 2.4)):
        field("%s frieze %d" % (name, i), a + 0.05, RAIL_Z[1] + 0.18, b - 0.05, TOP - CORNICE - 0.12, coll, out)
    for j, cx in enumerate(xs):
        if front:
            out += gilt_door_frame("%s frame %d" % (name, j), cx, coll)
        else:
            # the doorway's back: a plain walnut architrave
            out.append(sweep_obj("%s architrave %d" % (name, j), [(0.0, 0.0), (0.0, 0.06), (0.03, 0.08), (0.12, 0.08),
                                                                   (0.16, 0.05), (0.16, 0.0)],
                                 [(cx - DOOR_W / 2, -0.2), (cx + DOOR_W / 2, -0.2), (cx + DOOR_W / 2, DOOR_TALL),
                                  (cx - DOOR_W / 2, DOOR_TALL)], "walnut", coll))
    return out


def make_partition(coll, p):
    doors = (DOOR_WEST[p], DOOR_EAST[p])
    name = "pg_g7_partition_%d" % (p + 1)
    body = rounded_box(name + " body", (2 * ROOM_X, PART_T, TOP - FOOT), (0, PART_T / 2, (TOP + FOOT) / 2), 0.01,
                       segs=1, mat=mat("walnut"), coll=coll)
    cutters = [rounded_box("hole", (DOOR_W, PART_T + 1, DOOR_TALL - FOOT + 0.01), (cx, PART_T / 2, (DOOR_TALL + FOOT) / 2),
                           0.002, segs=1, coll=coll) for cx in doors]
    boolean_cut(body, cutters)
    obs = [body] + face_dressing(name, doors, coll, front=True)
    back = face_dressing(name + " back", tuple(-d for d in doors), coll, front=False)   # x turns over with the half turn
    for ob in back:                                 # turned round onto the north face (a half turn, never a mirror)
        ob.matrix_world = Matrix.Translation((0, PART_T, 0)) @ Matrix.Rotation(math.pi, 4, 'Z') @ ob.matrix_world
    return obs + back, doors


def preview_canvases(coll, doors, p):
    pics = ("royal_family", "king_throne", "queen", "bishop", "rook", "knight", "new_king", "crown", "palace", "royal_family")
    for d, cx in enumerate(doors):
        bm = bmesh.new()
        hw, hh = CANVAS_W / 2, CANVAS_H / 2
        vs = [bm.verts.new((cx + x, 0.06, 0.02 + hh + z)) for x, z in ((-hw, -hh), (hw, -hh), (hw, hh), (-hw, hh))]
        f = bm.faces.new(vs)
        uv = bm.loops.layers.uv.new("UVMap")
        for l in f.loops:
            s, t = (l.vert.co.x - cx + hw) / CANVAS_W, (l.vert.co.z - 0.02) / CANVAS_H
            l[uv].uv = pg_canvas.uv(pics[2 * p + d], CANVAS_W / CANVAS_H, s, t)
        k.new_object("preview canvas %d" % d, bm, coll, ("canvas",))


def floor_preview(coll):
    """For the still only: the room's floor and the ceiling line, so the sunk frame rail reads as under the floor."""
    return rounded_box("preview floor", (13.0, 3.0, 0.5), (0, -1.5, -0.25), 0.002, segs=1, mat=mat("floor"), coll=coll)


def look_partition(p, obs, tag):
    sc = bpy.context.scene
    G6["setup_render"](sc)
    sc.render.resolution_x, sc.render.resolution_y = 1400, 1000
    for ob in obs:
        if ob.type == 'MESH' and not ob.name.startswith("preview canvas"):
            k.surface_uvs(ob)
    k.preview_materials()
    pg_canvas.canvas_material_preview()
    cd = bpy.data.cameras.new("cam")
    cd.type = 'ORTHO'
    cam = bpy.data.objects.new("cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    d = Vector((-0.18, -1.0, 0.16)).normalized()
    shots = [("", Vector((0, 0, 2.75)), 13.2, (1400, 1000)),
             ("_close", Vector(((DOOR_WEST[p] + DOOR_EAST[p]) / 2 - 0.9, 0, 2.75)), 7.4, (1000, 1000)),
             ("_frame", Vector((DOOR_WEST[p], 0, 2.2)), 3.8, (1000, 1000))]
    for suffix, target, scale, res in shots:
        sc.render.resolution_x, sc.render.resolution_y = res
        cd.ortho_scale = scale
        cam.location = target + d * 30
        cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
        out = os.path.join(STILLS, "pg_g7_partition_%s%s.png" % (tag, suffix))
        sc.render.filepath = out
        bpy.ops.render.render(write_still=True)
        G6["side_by_side"](os.path.join(REF, "pg_g7_ref_A12a_partition_two_portraits.png"), out,
                           out.replace(".png", "_cmp.png"))
    # the back (north) face
    d2 = Vector((0.18, 1.0, 0.16)).normalized()
    sc.render.resolution_x, sc.render.resolution_y = 1400, 1000
    cd.ortho_scale = 13.2
    cam.location = Vector((0, 1, 2.75)) + d2 * 30
    cam.rotation_euler = (-d2).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = os.path.join(STILLS, "pg_g7_partition_%s_back.png" % tag)
    bpy.ops.render.render(write_still=True)


# the portraits of the ten doorways [partition * 2 + door]: both of a partition alike in kind (A12: no tell), the leaf of
# a door shows its own canvas' painting. Upright paintings only (the doorways are 2.36 x 3.16).
PICTURES = ("king_throne", "queen", "bishop", "knight", "rook", "new_king", "crown", "king_throne", "queen", "bishop")
LEAF_T = 0.12            # the leaf's walnut thickness (A12b: a real door), towards the next room
LEAF_W, LEAF_H = DOOR_W - 0.04, DOOR_TALL - 0.04
LEAF_RAIL = 0.22


def canvas_plane(name, w, h, y, picture, coll, back_linen=True):
    """A painted canvas in the wall's xz plane, facing -y, centred at x 0, z 0; its back (if any) the bare linen."""
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    hw, hh = w / 2, h / 2
    for side in ((0, 1) if back_linen else (0,)):
        pts = ((-hw, -hh), (hw, -hh), (hw, hh), (-hw, hh))
        vs = [bm.verts.new((x, y + side * 0.004, z)) for x, z in pts]
        f = bm.faces.new(vs if side == 0 else list(reversed(vs)))
        f.normal_update()
        for l in f.loops:
            s, t = (l.vert.co.x + hw) / w, (l.vert.co.z + hh) / h
            l[uv].uv = pg_canvas.uv(picture if side == 0 else "linen", w / h, s, t)
    ob = k.new_object(name, bm, coll, ("canvas",))
    return ob


def make_canvas(coll, kk):
    """The closed portrait kk where the builder's canvas is (Blender section coordinates)."""
    p, d = divmod(kk, 2)
    cx = (DOOR_WEST, DOOR_EAST)[d][p]
    ob = canvas_plane("pg_g7_canvas_%d" % kk, CANVAS_W + 0.04, CANVAS_H + 0.04, 0.0, PICTURES[kk], coll)
    ob.location = (cx, PARTITION_Z[p] + 0.06, 18.5 + 0.02 + CANVAS_H / 2)
    return ob


def make_leaf(coll, kk):
    """The hidden door's leaf in its hinge's frame (the builder's 'PG hidden door leaf' pivot: the doorway's west edge
    on the partition's north face, at the floor): x 0 .. 2.36 along the leaf, z up, the portrait's face to -y (to the
    doorway when shut), the walnut back to +y. A gilt A03 frame round the same painting as the canvas; three iron
    barrel hinges on the hinge edge; a raised walnut panel pair on the back."""
    name = "pg_g7_leaf_%d" % kk
    obs = []
    cx, cz = LEAF_W / 2 + 0.02, LEAF_H / 2 + 0.02
    obs.append(rounded_box(name + " body", (LEAF_W, LEAF_T, LEAF_H), (cx, LEAF_T / 2, cz), 0.02, mat=mat("walnut"), coll=coll))
    f = pg_parts.gilt_frame(name + " frame", LEAF_W - 2 * LEAF_RAIL, LEAF_H - 2 * LEAF_RAIL, rail=LEAF_RAIL, depth=0.13,
                            canvas=True, collection=coll, picture=PICTURES[kk])
    f.location = (cx, 0.0, cz)
    obs.append(f)
    top = cz + LEAF_H / 2 - LEAF_RAIL / 2
    obs += crest(name + " crest", cx, top + LEAF_RAIL * 0.15, coll, s=1.35)
    for s_ in (-1, 1):
        obs += side_ornament(name + " side", cx + s_ * (LEAF_W / 2 - LEAF_RAIL / 2), cz, coll, s_, s=1.3)
    obs.append(blob(name + " foot boss", (cx, -0.08, 0.02 + LEAF_RAIL / 2), (0.16, 0.05, 0.07), coll))
    # the back: two raised panels in a bolection moulding, the way the partition's are (turned to +y)
    back = []
    for z0, z1 in ((0.25, 1.35), (1.55, LEAF_H - 0.2)):
        field(name + " back", 0.24, z0, LEAF_W - 0.2, z1, coll, back)
    for ob in back:
        ob.matrix_world = Matrix.Translation((LEAF_W + 0.04, LEAF_T, 0)) @ Matrix.Rotation(math.pi, 4, 'Z') @ ob.matrix_world
    obs += back
    # hinges: an iron barrel on the edge, a strap onto the back
    for z in (0.4, LEAF_H / 2 + 0.02, LEAF_H - 0.35):
        obs.append(G6["cylinder"](name + " hinge", 'Z', 0.065, 0.32, (0.0, LEAF_T + 0.02, z), segs=18, bevel=0.012,
                                  mat=G6["mat_iron"](), coll=coll))
        for e in (-1, 1):                          # the barrel's finials
            obs.append(blob(name + " hinge finial", (0.0, LEAF_T + 0.02, z + e * 0.19), (0.05, 0.05, 0.035), coll, slot="iron"))
        obs.append(rounded_box(name + " hinge strap", (0.55, 0.024, 0.1), (0.3, LEAF_T + 0.012, z), 0.008, mat=G6["mat_iron"](),
                               coll=coll))
        for x in (0.16, 0.34, 0.5):
            obs.append(blob(name + " hinge rivet", (x, LEAF_T + 0.026, z), (0.024, 0.016, 0.024), coll, slot="iron"))
    for ob in obs:
        if ob.type == 'MESH':
            for i, m in enumerate(ob.data.materials):
                if m is not None and m.name.startswith("pg_iron"):
                    ob.data.materials[i] = k.slot("iron")
    return obs


def make_torn(coll, kk, seed=0):
    """The torn canvas kk in the canvas' own frame (centre of the canvas at the origin, the painting facing -y): the
    canvas with a ragged hole through which a runner fell - open down to the floor (the builder's hole runs from the
    floor), tongues of canvas reaching into it, every torn edge curled back into the box (+y) showing the linen behind.
    Two-sided: the painting in front, the linen at the back. The torn edges peel out towards the room and fold over, so
    their linen backs show like the sheet's white petals."""
    import random
    rnd = random.Random(1068 + kk * 7 + seed)
    W, H = CANVAS_W + 0.04, CANVAS_H + 0.04
    nx, nz = 80, 108
    ph = [rnd.uniform(0, 6.3) for _ in range(6)]
    hx, hz, cz = 0.52, 1.07, -0.42              # the hole: a rounded box shape, a touch low, open under the floor line

    def hole_r(a):
        # pointed tongues of canvas reaching into the hole (A12c's petals), a ragged tear between them
        f = (a * 7 / (2 * math.pi) + ph[0] / 6.3) % 1.0
        tri = 1 - abs(2 * f - 1)
        tongues = 0.34 * tri ** 2.2 * (0.7 + 0.3 * math.sin(3 * a + ph[1]))
        return 1.0 - tongues + 0.03 * math.sin(19 * a + ph[2]) + 0.02 * math.sin(41 * a + ph[3])

    def petal(a):
        """How far the canvas folds back at this angle, as a share of `band`: six petals (A12c's white triangles),
        a thin turned lip between them."""
        f = (a * 6 / (2 * math.pi) + ph[4] / 6.3) % 1.0
        tri = 1 - abs(2 * f - 1)
        return 0.06 + 0.94 * tri ** 1.4 * (0.75 + 0.25 * math.sin(5 * a + ph[1]))

    def norm(dx, dz):
        u, v = abs(dx) / hx, abs(dz) / hz
        return (u ** 3.2 + v ** 3.2) ** (1 / 3.2), math.atan2(dz / hz, dx / hx)

    band = 0.95
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    grid = {}
    for i in range(nx + 1):
        for j in range(nz + 1):
            x, z = -W / 2 + W * i / nx, -H / 2 + H * j / nz
            dx, dz = x, z - cz
            r, a = norm(dx, dz)
            R = hole_r(a)
            gone = r < R
            if gone and r > 1e-6:                   # snapped onto the tear (used only where a kept quad needs it)
                dx, dz, r = dx * R / r, dz * R / r, R
                x, z = dx, dz + cz
            pos = Vector((x, 0.0, z))
            bd = band * petal(a)
            sn = R + bd - r                          # how far into the folded flap, in hole units
            if sn > 0 and r > 1e-6:
                m = math.hypot(dx, dz) / r           # metres per hole unit along this ray
                L = bd * m
                sm = min(sn, bd) * m
                # folded right over at the hole's rim and laid back on the painting: A12c's white petals (the linen)
                rho = 0.03 * (0.8 + 0.4 * math.sin(7 * a + ph[5]) ** 2)
                d0 = (R + bd) * m                    # the fold line: the hole's real rim
                if sm < math.pi * rho:
                    dist = d0 - rho * math.sin(sm / rho)
                    back = -rho * (1 - math.cos(sm / rho))
                else:
                    dist = d0 + (sm - math.pi * rho)
                    back = -2 * rho - 0.01 * (sm - math.pi * rho) / L
                if sm > 0.85 * L:                    # the petals' tips curl up off the painting a little
                    back -= ((sm - 0.85 * L) / (0.15 * L)) ** 2 * 0.04
                ray = Vector((dx, 0, dz)).normalized()
                pos = Vector((0, 0, cz)) + ray * dist + Vector((0, back, 0))
            grid[i, j] = (pos, gone, x, z)
    verts = {}
    for key, (pos, gone, x, z) in grid.items():
        verts[key] = bm.verts.new(pos)
    for i in range(nx):
        for j in range(nz):
            q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
            if sum(grid[c][1] for c in q) > 1:      # a jagged edge: quads mostly inside the hole go
                continue
            f = bm.faces.new([verts[c] for c in q])
            for l, c in zip(f.loops, q):
                x, z = grid[c][2], grid[c][3]
                l[uv].uv = pg_canvas.uv(PICTURES[kk], W / H, (x + W / 2) / W, (z + H / 2) / H)
    # the edge column/row at the frame stays flat (the canvas is tacked under the frame's rabbet)
    # one winding for the whole sheet (the grid's), set by a flat corner quad: the painting faces -y - the folded petals
    # then face the room with their backs, as they should
    for f in bm.faces:
        f.normal_update()
    corner = min(bm.faces, key=lambda f: f.calc_center_median().x - f.calc_center_median().z)   # the top corner: flat
    if corner.normal.y > 0:
        bmesh.ops.reverse_faces(bm, faces=list(bm.faces))
    # the linen back: the same sheet a hair behind, facing +y
    bm.normal_update()
    front_n = {v: v.normal.copy() for v in bm.verts}
    back = bmesh.ops.duplicate(bm, geom=list(bm.faces))
    bf = [g for g in back["geom"] if isinstance(g, bmesh.types.BMFace)]
    vmap = back["vert_map"]
    for f in bf:
        for l in f.loops:
            l[uv].uv = pg_canvas.uv("linen", 1.0, (l.vert.co.x + W / 2) / W % 1.0, (l.vert.co.z + H / 2) / H % 1.0)
    bmesh.ops.reverse_faces(bm, faces=bf)
    for old, new in vmap.items():                # a hair behind the painting, along its own normal (folds too)
        if isinstance(old, bmesh.types.BMVert) and old in front_n:
            new.co -= front_n[old] * 0.006
    ob = k.new_object("pg_g7_torn_%d" % kk, bm, coll, ("canvas",))
    for p_ in ob.data.polygons:
        p_.use_smooth = True
    return ob


# The hatch (PortraitGalleryBuilder.RoomFloor): a 1.2 x 1.0 m hole in room k's floor in its east corner, x 4.8 .. 6.0,
# z RoomZ0(k) + 0.3 .. + 1.3; rails 0.9 m tall on its west and south sides; the ladder up from the servants' way on its
# north face. It is always open: the lid (A12d) stands on its hinges at the south edge, upright against the south rail.
HATCH_X0, HATCH_X1 = ROOM_X - 1.2, ROOM_X
LID_W, LID_D, LID_T = 1.16, 0.96, 0.11


def room_z0(kk):
    return 140.5 if kk == 0 else PARTITION_Z[kk - 1] + PART_T


def make_lid(coll):
    """A12d's trapdoor lid in its own frame: the hinge line along x at y 0 on the top face (z 0), the lid out to +y, its
    top up. A mitred border of four planks round four long boards, two iron strap hinges over the hinge edge with their
    knuckles and rivets, an iron ring on a square plate near the free edge; two battens and a brace underneath."""
    wood, iron = mat("walnut"), mat("iron")       # A12d's warm brown: the rooms' walnut
    obs = []
    hw, B = LID_W / 2, 0.13
    # the border: mitred planks (trapezoids), rounded
    outer = [(-hw, 0.0), (hw, 0.0), (hw, LID_D), (-hw, LID_D)]
    inner = [(-hw + B, B), (hw - B, B), (hw - B, LID_D - B), (-hw + B, LID_D - B)]
    for i in range(4):
        quad = [outer[i], outer[(i + 1) % 4], inner[(i + 1) % 4], inner[i]]
        dz = (0.0, -0.004, 0.002, -0.003)[i]
        bm = k.prism(quad, -LID_T, 0.016 + dz)
        ob = k.new_object("lid border", bm, coll, ("walnut",))
        k.bevel(ob, width=0.028, segments=4, angle=40)
        obs.append(ob)
    n = 4
    bw = (LID_D - 2 * B) / n
    for i in range(n):
        dz = (0.0, -0.005, 0.003, -0.002)[i]
        obs.append(rounded_box("lid board", (LID_W - 2 * B - 0.012, bw - 0.012, LID_T - 0.004 + dz),
                               (0, B + bw * (i + 0.5), -(LID_T - 0.004 + dz) / 2 + 0.004 + dz), 0.012, mat=wood, coll=coll))
    # T strap hinges (A12d): a short strap from the knuckle on the hinge edge, a long cross bar with pointed ends, domed
    # rivets; the knuckle's leaf goes on beyond the edge (onto the hole's rim)
    def pointed_bar(name, cx, cy, length, width):
        h = length / 2
        outline = [(cx - h, cy), (cx - h + width * 0.8, cy - width / 2), (cx + h - width * 0.8, cy - width / 2), (cx + h, cy),
                   (cx + h - width * 0.8, cy + width / 2), (cx - h + width * 0.8, cy + width / 2)]
        ob = k.new_object(name, k.prism(outline, 0.012, 0.03), coll, ("iron",))
        k.bevel(ob, width=0.006, segments=2, angle=40)
        return ob
    for sx in (-1, 1):
        x = sx * 0.3
        obs.append(rounded_box("lid strap", (0.11, 0.24, 0.026), (x, 0.11, 0.025), 0.008, mat=iron, coll=coll))   # proud of the bar
        obs.append(pointed_bar("lid strap bar", x, 0.13, 0.4, 0.085))
        obs.append(rounded_box("lid strap leaf", (0.2, 0.1, 0.016), (x, -0.07, 0.02), 0.01, mat=iron, coll=coll))
        obs.append(G6["cylinder"]("lid knuckle", 'X', 0.036, 0.2, (x, 0.0, 0.034), segs=16, bevel=0.007, mat=iron, coll=coll))
        for px, py in ((x, 0.06), (x, 0.2), (x - 0.13, 0.13), (x + 0.13, 0.13), (x - 0.05, -0.07), (x + 0.05, -0.07)):
            obs.append(blob("lid rivet", (px, py, 0.036), (0.019, 0.019, 0.012), coll, slot="iron"))
    # the ring pull: a shaped plate, a staple, a big ring lying on the boards
    ry = LID_D - 0.56
    plate = [(-0.11, ry - 0.05), (-0.07, ry + 0.06), (0.07, ry + 0.06), (0.11, ry - 0.05), (0.07, ry - 0.09), (-0.07, ry - 0.09)]
    pl = k.new_object("lid ring plate", k.prism(plate, 0.012, 0.03), coll, ("iron",))
    k.bevel(pl, width=0.008, segments=2, angle=40)
    obs.append(pl)
    for dx, dy in ((-0.075, -0.05), (0.075, -0.05), (-0.045, 0.035), (0.045, 0.035)):
        obs.append(blob("lid rivet", (dx, ry + dy, 0.036), (0.014, 0.014, 0.009), coll, slot="iron"))
    obs.append(rounded_box("lid ring staple", (0.075, 0.06, 0.05), (0, ry + 0.02, 0.05), 0.02, mat=iron, coll=coll))
    ring = G6["torus_ring"]("lid ring", 0.13, 0.032, (0, 0, 0), 1.0, iron, coll, segs=40, ring=12)
    ring.data.transform(Matrix.Rotation(math.radians(90), 4, 'Y'))           # lying on the boards, from the staple
    ring.data.transform(Matrix.Rotation(math.radians(-4), 4, 'X'))          # its far side lifted on the staple
    ring.data.transform(Matrix.Translation((0, ry + 0.22, 0.04)))            # towards the free edge, like the sheet
    obs.append(ring)
    # under the lid: two battens across the boards and a brace
    for sx in (-1, 1):
        obs.append(rounded_box("lid batten", (0.1, LID_D - 0.12, 0.045), (sx * 0.36, LID_D / 2, -LID_T - 0.022), 0.01,
                               mat=wood, coll=coll))
    a = Vector((-0.36, 0.12, 0)); b = Vector((0.36, LID_D - 0.12, 0))
    brace = rounded_box("lid brace", ((b - a).length - 0.08, 0.09, 0.04), (0, LID_D / 2, -LID_T - 0.02), 0.01, mat=wood, coll=coll)
    brace.data.transform(Matrix.Translation((0, LID_D / 2, 0)) @ Matrix.Rotation(math.atan2(b.y - a.y, b.x - a.x), 4, 'Z')
                         @ Matrix.Translation((0, -LID_D / 2, 0)))
    obs.append(brace)
    for ob in obs:                               # the G6 iron helpers' material is the slot's own
        for i, m in enumerate(ob.data.materials):
            if m is not None and m.name.startswith("PG | iron"):
                ob.data.materials[i] = k.slot("iron")
    return obs


def make_hatch_rim(coll, kk):
    """The hole's rim on the floor (section coordinates): oak-honey planks round the hole, a hair proud, iron corner plates."""
    z0 = room_z0(kk) + 0.3
    x0, x1, y0, y1 = HATCH_X0, HATCH_X1, z0, z0 + 1.0
    w, h = 0.1, 0.025
    obs = []
    for name, size, at in (("rim N", (x1 - x0 + 2 * w, w, h), ((x0 + x1) / 2, y1 + w / 2, 18.5 + h / 2)),
                           ("rim W", (w, y1 - y0, h), (x0 - w / 2, (y0 + y1) / 2, 18.5 + h / 2))):
        obs.append(rounded_box("pg_g7_hatch " + name, size, at, 0.01, mat=mat("walnut"), coll=coll))
    obs.append(rounded_box("pg_g7_hatch rim plate", (0.16, 0.16, 0.01), (x0 - w / 2 + 0.02, y1 + w / 2 - 0.02, 18.5 + h + 0.005),
                           0.006, mat=mat("iron"), coll=coll))
    for dx, dy in ((-0.04, -0.04), (0.04, 0.04), (-0.04, 0.04), (0.04, -0.04)):
        obs.append(blob("pg_g7_hatch rim rivet", (x0 - w / 2 + 0.02 + dx, y1 + w / 2 - 0.02 + dy, 18.5 + h + 0.012),
                        (0.014, 0.014, 0.008), coll, slot="iron"))
    return obs


def look_hatch(lid_flat, kk, tag):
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
    z0 = room_z0(kk) + 0.3
    for suffix, target, d3, scale in (("", Vector((100.0, 0.48, -0.02)), Vector((0.12, 1.0, 0.85)), 1.55),
                                      ("_place", Vector((5.2, z0 + 0.4, 18.9)), Vector((-0.8, 0.75, 0.6)), 3.6),
                                      ("_under", Vector((5.4, z0 + 0.3, 18.9)), Vector((-0.25, 1.0, 0.25)), 2.6)):
        sc.render.resolution_x, sc.render.resolution_y = 1000, 1000
        dd = d3.normalized()
        cd.ortho_scale = scale
        cam.location = target + dd * 30
        cam.rotation_euler = (-dd).to_track_quat('-Z', 'Y').to_euler()
        out = os.path.join(STILLS, "pg_g7_hatch_%s%s.png" % (tag, suffix))
        sc.render.filepath = out
        bpy.ops.render.render(write_still=True)
        if suffix == "":
            G6["side_by_side"](os.path.join(REF, "pg_g7_ref_A12d_trapdoor.png"), out, out.replace(".png", "_cmp.png"))


RAIL_Z0, RAIL_Z1, RAIL_H = 138.0, 138.2, 1.1
RAIL_POSTS = 15                    # posts every 1.43 m from wall to wall: three chunky balusters a bay (A12e)
POST_W = 0.38
PLINTH_H, PLINTH_D = 0.18, 0.36
CAP_H, CAP_D = 0.13, 0.36

# a vase baluster (A12e): (radius, height) from its square foot's top to its abacus' underside, 0.68 tall
BALUSTER = [(0.0, 0.0), (0.085, 0.0), (0.088, 0.02), (0.078, 0.035), (0.07, 0.05), (0.082, 0.07), (0.094, 0.11),
            (0.098, 0.16), (0.094, 0.22), (0.082, 0.28), (0.064, 0.34), (0.048, 0.4), (0.04, 0.45), (0.042, 0.48),
            (0.058, 0.5), (0.06, 0.52), (0.046, 0.54), (0.044, 0.57), (0.056, 0.61), (0.07, 0.645), (0.078, 0.66),
            (0.078, 0.68), (0.0, 0.68)]


def make_balustrade(coll):
    """The balcony rail in section coordinates (Blender x = Unity x, y = Unity z, z = up)."""
    stone, walnut = mat("stone"), mat("walnut")
    obs = []
    yc = (RAIL_Z0 + RAIL_Z1) / 2
    y0 = 18.5
    xs = [-10.0 + 20.0 * i / (RAIL_POSTS - 1) for i in range(RAIL_POSTS)]
    # the plinth (a long block with a chamfered top) and the walnut handrail, wall to wall
    obs.append(rounded_box("rail plinth", (20.0, PLINTH_D, PLINTH_H), (0, yc, y0 + PLINTH_H / 2), 0.03, mat=stone, coll=coll))
    obs.append(rounded_box("rail plinth fillet", (20.0, PLINTH_D - 0.08, 0.04), (0, yc, y0 + PLINTH_H + 0.02), 0.015,
                           mat=stone, coll=coll))
    top = y0 + RAIL_H
    obs.append(rounded_box("rail under rail", (20.0, 0.26, 0.06), (0, yc, top - CAP_H - 0.03), 0.015, mat=stone, coll=coll))
    cap = run_x("rail handrail", [(0.0, -CAP_D / 2), (0.0, CAP_D / 2), (0.03, CAP_D / 2 + 0.02), (0.07, CAP_D / 2 + 0.025),
                                  (0.1, CAP_D / 2 + 0.01), (0.12, CAP_D / 2 - 0.04), (0.13, CAP_D / 2 - 0.1), (0.13, -CAP_D / 2 + 0.1),
                                  (0.12, -CAP_D / 2 + 0.04), (0.1, -CAP_D / 2 - 0.01), (0.07, -CAP_D / 2 - 0.025),
                                  (0.03, -CAP_D / 2 - 0.02)], 0.0, -10.0, 10.0, "walnut", coll, down=False)
    # run_x lays (out, up) as (z offset, -y): turn it so `up` is across the rail and `out` is up
    cap.data.transform(Matrix.Translation((0, yc, top - CAP_H)))
    for p_ in cap.data.polygons:
        p_.use_smooth = True
    k.bevel(cap, width=0.012, segments=2, angle=35)
    obs.append(cap)
    for i, x in enumerate(xs):
        w = POST_W * (0.6 if i in (0, RAIL_POSTS - 1) else 1.0)       # half-posts against the walls
        xc = x + (w / 2 if i == 0 else -w / 2 if i == RAIL_POSTS - 1 else 0)
        obs.append(rounded_box("rail post base", (w + 0.08, POST_W + 0.08, 0.22), (xc, yc, y0 + 0.11), 0.03, mat=stone, coll=coll))
        obs.append(rounded_box("rail post", (w, POST_W, RAIL_H - CAP_H - 0.2), (xc, yc, y0 + 0.2 + (RAIL_H - CAP_H - 0.2) / 2),
                               0.025, mat=stone, coll=coll))
        obs.append(rounded_box("rail post cap", (w + 0.08, POST_W + 0.08, 0.07), (xc, yc, top - CAP_H - 0.035), 0.025,
                               mat=stone, coll=coll))
        # the handrail breaks up over each post: a walnut block a little higher and wider (A12e)
        obs.append(rounded_box("rail post handrail block", (w + 0.1, CAP_D + 0.08, CAP_H + 0.04), (xc, yc, top - CAP_H / 2 + 0.01),
                               0.03, mat=walnut, coll=coll))
        # a sunk panel on the two long faces (A12e's posts)
        for sy in (-1, 1):
            if w > 0.3:
                obs.append(sweep_obj("rail post panel", [(0.0, 0.0), (0.0, 0.012), (-0.02, 0.012), (-0.02, 0.0)],
                                     rect(xc - w / 2 + 0.07, y0 + 0.32, xc + w / 2 - 0.07, top - CAP_H - 0.16), "stone", coll))
                ob = obs[-1]
                if sy > 0:
                    ob.data.transform(Matrix.Translation((0, yc + POST_W / 2, 0)) @ Matrix.Rotation(math.pi, 4, 'Z')
                                      @ Matrix.Translation((-2 * xc * 0 , 0, 0)))
                    ob.data.transform(Matrix.Translation((2 * xc, 0, 0)))
                else:
                    ob.data.transform(Matrix.Translation((0, yc - POST_W / 2, 0)))
    # the balusters in each bay, each on its square foot under its square abacus
    bz0, bz1 = y0 + PLINTH_H + 0.04, top - CAP_H - 0.06
    for a, b in zip(xs[:-1], xs[1:]):
        a += POST_W * (0.6 if a == xs[0] else 0.5) + 0.04
        b -= POST_W * (0.6 if b == xs[-1] else 0.5) + 0.04
        n = max(1, round((b - a) / 0.32))
        for j in range(n):
            x = a + (b - a) * (j + 0.5) / n
            obs.append(rounded_box("baluster foot", (0.26, 0.26, 0.06), (x, yc, bz0 + 0.03), 0.016, mat=stone, coll=coll))
            span = bz1 - bz0 - 0.12
            prof = [(r * 1.42, 0.06 + h * span / 0.68) for r, h in BALUSTER]
            bm = k.lathe(prof, segments=20)
            ob = k.new_object("baluster", bm, coll, ("stone",))
            ob.data.transform(Matrix.Translation((x, yc, bz0)))
            obs.append(ob)
            obs.append(rounded_box("baluster abacus", (0.24, 0.24, 0.06), (x, yc, bz1 - 0.03), 0.016, mat=stone, coll=coll))
    return obs


def look_rail(tag):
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
    yc = (RAIL_Z0 + RAIL_Z1) / 2
    bay = 20.0 / (RAIL_POSTS - 1)
    for suffix, target, d3, scale, res in (("", Vector((-10.0 + 2.5 * bay, yc, 19.05)), Vector((-0.3, -1.0, 0.16)), 2.3, (1000, 700)),
                                           ("_hall", Vector((0, yc, 18.0)), Vector((0.25, -1.0, -0.35)), 21.0, (1400, 700)),
                                           ("_apron", Vector((-3.0, yc, 19.0)), Vector((0.4, 1.0, 0.45)), 7.5, (1000, 700))):
        sc.render.resolution_x, sc.render.resolution_y = res
        dd = d3.normalized()
        cd.ortho_scale = scale
        cam.location = target + dd * 40
        cam.rotation_euler = (-dd).to_track_quat('-Z', 'Y').to_euler()
        out = os.path.join(STILLS, "pg_g7_rail_%s%s.png" % (tag, suffix))
        sc.render.filepath = out
        bpy.ops.render.render(write_still=True)
        if suffix == "":
            G6["side_by_side"](os.path.join(REF, "pg_g7_ref_A12e_balcony_rail.png"), out, out.replace(".png", "_cmp.png"))


def look_door(obs_part, leaf, kk, tag):
    sc = bpy.context.scene
    G6["setup_render"](sc)
    for ob in list(bpy.context.scene.objects):
        if ob.type == 'MESH' and not ob.name.startswith("preview canvas") and not any(
                m is not None and m.name == "PG | canvas" for m in ob.data.materials):
            k.surface_uvs(ob)
    k.preview_materials()
    pg_canvas.canvas_material_preview()
    cd = bpy.data.cameras.new("cam")
    cd.type = 'ORTHO'
    cam = bpy.data.objects.new("cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    p, d = divmod(kk, 2)
    hx = (DOOR_WEST, DOOR_EAST)[d][p] - DOOR_W / 2
    u = Vector((math.cos(math.radians(100)), math.sin(math.radians(100)), 0))
    mid = Vector((hx, PART_T, 1.65)) + u * (LEAF_W / 2)
    shots = (("", mid + Vector((0.7, -0.2, 0)), Vector((0.8, 0.62, 0.22)), 4.8),            # the opened leaf, the sheet's view
             ("_front", Vector((0.0, 0.0, 2.2)), Vector((-0.15, -1.0, 0.12)), 9.0),            # from the room: one shut, one open
             ("_back", mid, Vector((-0.75, 0.66, 0.2)), 4.4))                                  # the leaf's back
    for suffix, target, d3, scale in shots:
        sc.render.resolution_x, sc.render.resolution_y = 1000, 1000
        dd = d3.normalized()
        cd.ortho_scale = scale
        cam.location = target + dd * 30
        cam.rotation_euler = (-dd).to_track_quat('-Z', 'Y').to_euler()
        out = os.path.join(STILLS, "pg_g7_door_%s%s.png" % (tag, suffix))
        sc.render.filepath = out
        bpy.ops.render.render(write_still=True)
        if suffix == "":
            G6["side_by_side"](os.path.join(REF, "pg_g7_ref_A12b_open_hidden_door.png"), out, out.replace(".png", "_cmp.png"))


def look_torn(kk, tag):
    sc = bpy.context.scene
    G6["setup_render"](sc)
    for ob in list(sc.objects):
        if ob.type == 'MESH' and not any(m is not None and m.name == "PG | canvas" for m in ob.data.materials):
            k.surface_uvs(ob)
    k.preview_materials()
    pg_canvas.canvas_material_preview()
    cd = bpy.data.cameras.new("cam")
    cd.type = 'ORTHO'
    cam = bpy.data.objects.new("cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    p, d = divmod(kk, 2)
    cx = (DOOR_WEST, DOOR_EAST)[d][p]
    for suffix, target, d3, scale in (("", Vector((cx, 0, 1.75)), Vector((0.12, -1.0, 0.1)), 4.0),
                                      ("_side", Vector((cx, 0.3, 1.6)), Vector((-0.75, -0.75, 0.25)), 4.2),
                                      ("_front", Vector((0, 0, 2.2)), Vector((-0.15, -1.0, 0.12)), 9.0)):
        sc.render.resolution_x, sc.render.resolution_y = 1000, 1000
        dd = d3.normalized()
        cd.ortho_scale = scale
        cam.location = target + dd * 30
        cam.rotation_euler = (-dd).to_track_quat('-Z', 'Y').to_euler()
        out = os.path.join(STILLS, "pg_g7_torn_%s%s.png" % (tag, suffix))
        sc.render.filepath = out
        bpy.ops.render.render(write_still=True)
        if suffix == "":
            G6["side_by_side"](os.path.join(REF, "pg_g7_ref_A12c_torn_canvas.png"), out, out.replace(".png", "_cmp.png"))


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    part = argv[0] if argv else "partition"
    os.makedirs(STILLS, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new(part)
    bpy.context.scene.collection.children.link(coll)
    if part == "partition":
        p = int(argv[1]) if len(argv) > 1 else 0
        tag = argv[2] if len(argv) > 2 else "v1"
        obs, doors = make_partition(coll, p)
        bpy.context.view_layer.update()
        tris = sum(sum(len(f.vertices) - 2 for f in o.data.polygons) for o in obs if o.type == 'MESH')
        print("PARTITION %d doors %s: %d objects, %d tris" % (p + 1, doors, len(obs), tris))
        preview_canvases(coll, doors, p)
        floor_preview(coll)
        look_partition(p, obs, tag)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g7_rooms.blend"))
    elif part == "torn":
        p = int(argv[1]) if len(argv) > 1 else 0
        tag = argv[2] if len(argv) > 2 else "v1"
        obs, doors = make_partition(coll, p)
        floor_preview(coll)
        kk = 2 * p + 1                                   # the east portrait torn, the west one shut
        cv = make_canvas(coll, kk - 1)
        cv.location = (doors[0], 0.06, 0.02 + CANVAS_H / 2)
        tc = make_torn(coll, kk)
        tc.location = (doors[1], 0.06, 0.02 + CANVAS_H / 2)
        # the chute behind it: the builder's dark box (its back 0.9 m in, its sides the partition's reveal)
        rounded_box("preview chute back", (DOOR_W, 0.15, DOOR_TALL), (doors[1], PART_T - 0.075, DOOR_TALL / 2), 0.002, segs=1,
                    mat=mat("ebony"), coll=coll)
        print("TORN %d: %d tris" % (kk, sum(len(f.vertices) - 2 for f in tc.data.polygons)))
        look_torn(kk, tag)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g7_rooms.blend"))
    elif part == "hatch":
        kk = int(argv[1]) if len(argv) > 1 else 1
        tag = argv[2] if len(argv) > 2 else "v1"
        # the lid on its own, flat, far off to the side (the sheet's view)
        flat = make_lid(coll)
        for ob in flat:
            ob.matrix_world = Matrix.Translation((100.0, 0, 0)) @ ob.matrix_world
        # in place: stood up on its hinges at the hole's south edge, its top against the south rail
        placed_coll = bpy.data.collections.new("placed")
        bpy.context.scene.collection.children.link(placed_coll)
        z0 = room_z0(kk) + 0.3
        placed = make_lid(placed_coll)
        pose = Matrix.Translation(((HATCH_X0 + HATCH_X1) / 2, z0 + 0.02, 18.5)) @ Matrix.Rotation(math.radians(90), 4, 'X')
        for ob in placed:
            ob.matrix_world = pose @ ob.matrix_world
        make_hatch_rim(placed_coll, kk)
        # the grey box round it, for the still: the floor round the hole, the rails, the side wall
        for size, at in (((3.0, 3.0, 0.5), (HATCH_X0 - 1.5, z0 + 0.5, 18.25)), ((1.2, 1.2, 0.5), (5.4, z0 + 1.6, 18.25)),
                         ((1.2, 0.3, 0.5), (5.4, z0 - 0.15, 18.25))):
            rounded_box("preview floor", size, at, 0.002, segs=1, mat=mat("floor"), coll=coll)
        for size, at in (((0.1, 1.1, 0.9), (HATCH_X0 - 0.05, z0 + 0.45, 18.95)), ((1.2, 0.1, 0.9), (5.4, z0 - 0.05, 18.95))):
            rounded_box("preview rail", size, at, 0.01, mat=mat("walnut"), coll=coll)
        rounded_box("preview side wall", (0.5, 3.0, 2.5), (ROOM_X + 0.25, z0 + 0.5, 19.75), 0.002, segs=1, mat=mat("plaster"), coll=coll)
        tris = sum(sum(len(f.vertices) - 2 for f in o.data.polygons) for o in placed_coll.objects)
        print("HATCH room %d: %d tris" % (kk, tris))
        look_hatch(flat, kk, tag)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g7_rooms.blend"))
    elif part == "rail":
        tag = argv[1] if len(argv) > 1 else "v1"
        obs = make_balustrade(coll)
        # for the still: the apron behind it and the balcony's face under it
        rounded_box("preview apron", (20.0, 5.0, 0.5), (0, 140.5, 18.25), 0.002, segs=1, mat=mat("floor"), coll=coll)
        rounded_box("preview balcony face", (20.0, 0.3, 4.0), (0, 137.85, 16.5), 0.002, segs=1, mat=mat("plaster"), coll=coll)
        bpy.context.view_layer.update()
        print("RAIL: %d objects, %d tris" % (len(obs), sum(sum(len(f.vertices) - 2 for f in o.data.polygons) for o in obs)))
        look_rail(tag)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g7_rooms.blend"))
    elif part == "door":
        p = int(argv[1]) if len(argv) > 1 else 0
        tag = argv[2] if len(argv) > 2 else "v1"
        obs, doors = make_partition(coll, p)
        floor_preview(coll)
        # the west portrait is the door (opened), the east one the shut canvas (in the partition's frame: y from its face)
        kk = 2 * p
        leaf_coll = bpy.data.collections.new("leaf")
        bpy.context.scene.collection.children.link(leaf_coll)
        leaf = make_leaf(leaf_coll, kk)
        hinge = Matrix.Translation((doors[0] - DOOR_W / 2, PART_T, 0)) @ Matrix.Rotation(math.radians(100), 4, 'Z')
        rounded_box("preview floor N", (13.0, 4.0, 0.5), (0, PART_T + 2.0, -0.25), 0.002, segs=1, mat=mat("floor"), coll=coll)
        bpy.context.view_layer.update()
        for ob in leaf:
            if ob.parent is None:
                ob.matrix_world = hinge @ ob.matrix_world
        cv = make_canvas(coll, kk + 1)
        cv.location = (doors[1], 0.06, 0.02 + CANVAS_H / 2)
        bpy.context.view_layer.update()
        tris = sum(sum(len(f.vertices) - 2 for f in o.data.polygons) for o in leaf if o.type == 'MESH')
        print("LEAF %d: %d objects, %d tris" % (kk, len(leaf), tris))
        look_door(obs, leaf, kk, tag)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g7_rooms.blend"))


main()

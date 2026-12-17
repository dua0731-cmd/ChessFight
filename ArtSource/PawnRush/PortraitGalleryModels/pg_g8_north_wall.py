"""G8 the north end wall (pg-top, 2026-12-13; R1094's split: the north end wall is pg-top's, the long walls pg-shell's).

    blender -b --factory-startup --python pg_g8_north_wall.py -- [stills [tag]] [export]

The grey box: "PG gallery wall N" (four blocks, its face z 159.6, x -15 .. 15, 0 .. 24 m, the exit's hole x -2.5 .. 2.5,
18.5 .. 22.5). What of it shows:
  - the hall's face under the balcony (x -10 .. 10, 0 .. 13.5; the balcony's mass is the ceiling there): the long walls'
    own sweep (pg_walls_tripo.wall_run - read, not changed: cloth bays, walnut wainscot) straight across, its cloth 10 cm
    off the grey face (z 159.5) like pg-shell's long walls, which end capped at z 159.50 (cloth x +-9.90, wainscot
    x +-9.845, 0 .. 1.2 m). Cut at 13.5 (the balcony's underside).
  - the exit room's face (x -6 .. 6, 18.5 .. 24): A01d's block wall and framed opening, in the frames' doors' stone and
    shape (v2, the user 12-13: "지금 액자문 하고 있는 재질과 텍스쳐 모양이랑 똑같이 맞춰"): big soft-edged blocks of
    uneven length in "PG | plaster", the hole in pg-shell's door frame. A01d's cornice and corbels are left out: the
    grey crest (x -2.15 .. 2.15, 22.87 .. 24.03, the user's "넘어가") hangs there.
The grey equestrian portrait and crest stay (the user 12-12: "이건 넘어가"). The portrait's face (z 159.55) would sit
behind the new cloth, so PortraitGalleryDressing.Top.cs brings it 10 cm forward (a picture: no collider).
Model frame: the section's (Blender x, y, z = Unity x, z, y); Models/G8/pg_g8_north_wall.fbx, hung on Content by
PortraitGalleryDressing.Top.cs over "PG gallery wall N" (renderers off, colliders kept).
"""
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_kit as k  # noqa: E402
import pg_top_lighten  # noqa: E402  (12-13: pg-top's lightening, pg_top_lighten.LIGHT, applied at k.export)
pg_top_lighten.install(k)

_src = open(os.path.join(HERE, "pg_g6_louvers.py"), encoding="utf-8").read().replace("\nmain()\n", "\n")
G6 = {"__file__": os.path.join(HERE, "pg_g6_louvers.py"), "__name__": "pg_g6_louvers"}
exec(compile(_src, G6["__file__"], "exec"), G6)
rounded_box = G6["rounded_box"]
mat = lambda name: k.slot(name)

STILLS = os.path.join(HERE, "stills", "g8")
REF = os.path.join(STILLS, "ref")
COL = "PG G8 north wall"

FACE = 159.6                       # the grey wall's face (PortraitGalleryBuilder.NorthZ0)
CLOTH = FACE - 0.10                # the long walls' cloth line (pg-shell, 12-12)
HALL_X, CLOTH_X = 10.0, 9.90
UNDER_BALCONY = 13.5               # "PG balcony mass" underside
SKY, CEIL = 18.5, 24.0
ROOM_X = 6.0                       # the exit room between the rooms' side walls
EXIT_X, EXIT_TOP = 2.5, 22.5       # the hole
# the frames' doors' stone and shape (pg_g8_shell, pg-shell's, read not changed; the user 12-13 "액자문 ... 똑같이")
DOOR_MAT = "plaster"               # pg_g8_shell.DOOR_MAT: the sheet's fine cream (PG_T1 swatch 8)
LINE_ROUND = .045                  # pg_g8_shell.LINE_ROUND
LINE_SEGS = 2                      # pg_g8_shell.LINE_SEGS (12-13 lightening: 3 -> 2): the blocks' soft rounded edges
FRAME_W, FRAME_P = .30, .12        # pg_g8_shell.FRAME_W / FRAME_P: the door frame
BLOCK_P = 0.06                     # the blocks' face proud of the grey face
JOINT = 0.004                      # pg_g8_shell niche_linings J


def sand():
    return k.slot("sandstone")


def block(name, x0, x1, y0, y1, proud, coll, bevel=0.025, back=0.05):
    """A stone block on the exit room's face: x0 .. x1, Unity y0 .. y1 (Blender z), `proud` out of the grey face
    (south, -Blender y), `back` into it."""
    return rounded_box(name, (x1 - x0, proud + back, y1 - y0), ((x0 + x1) / 2, FACE + (back - proud) / 2, (y0 + y1) / 2),
                       bevel, segs=2, mat=sand(), coll=coll)


def hall_face(coll):
    """The long walls' sweep straight across the north face, cut at the balcony's underside."""
    import pg_walls_tripo as W
    src = W.load_bay()
    sec = W.Section(src)
    bpy.data.objects.remove(src)
    wall = W.wall_run(sec, [(-CLOTH_X, CLOTH), (CLOTH_X, CLOTH)], CEIL, "pg_g8_north_wall hall", origin=0, collection=coll)
    bm = bmesh.new()
    bm.from_mesh(wall.data)
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, UNDER_BALCONY), plane_no=(0, 0, 1),
                           clear_outer=True)
    bm.to_mesh(wall.data)
    bm.free()
    W.wall_material()
    W.cloth_material()
    return wall


def hide_back(ob):
    """The stone's faces turned into the wall (north, never seen) taken off - as pg_g8_shell.niche_linings does (pg-shell
    12-13, the lightening)."""
    for md in list(ob.modifiers):
        with bpy.context.temp_override(object=ob, active_object=ob):
            bpy.ops.object.modifier_apply(modifier=md.name)
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    rot = ob.matrix_world.to_3x3()
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if (rot @ f.normal).normalized().y > .3], context='FACES')
    bm.to_mesh(ob.data)
    bm.free()


def exit_face(coll):
    """The exit room's face in the frames' doors' own stone and shape (the user 12-13: "지금 액자문 하고 있는 재질과
    텍스쳐 모양이랑 똑같이 맞춰" - pg-shell's pg_g8_shell.niche_linings / architraves): big blocks with soft rounded
    edges (LINE_ROUND), every one a different length, on a flat joint floor so no grey shows down a groove, all in
    DOOR_MAT ("PG | plaster", the sheet's fine cream); round the hole the same frame as theirs - plinth, a flat outer
    band, a rounded inner moulding proud of it, the head's band and moulding, a fillet and a cap."""
    rnd = random.Random(1213)
    obs = []
    m = mat(DOOR_MAT)

    def box(x0, x1, y0, y1, proud, back, bevel, segs=LINE_SEGS):
        x0, x1 = sorted((x0, x1))
        ob = rounded_box("pg_g8_north stone", (x1 - x0, proud + back, y1 - y0),
                         ((x0 + x1) / 2, FACE + (back - proud) / 2, (y0 + y1) / 2), bevel, segs=segs, mat=m, coll=coll)
        hide_back(ob)
        obs.append(ob)

    def cuts(a, b, lo, hi):
        out, at = [a], a
        while b - at > hi:
            at += rnd.uniform(lo, hi)
            out.append(at)
        if b - at < lo * .6 and len(out) > 1:
            out.pop()
        out.append(b)
        return list(zip(out, out[1:]))

    W, P = FRAME_W, FRAME_P
    band, mould = W - .12, .12
    ox = EXIT_X + W                                   # the frame's outer edge
    cap_top = EXIT_TOP + W + .15
    # the joint floor: one flat slab behind the blocks over the whole face (its grooves show plaster, not grey)
    for x0, x1, y0, y1 in ((-ROOM_X, -EXIT_X, SKY, CEIL), (EXIT_X, ROOM_X, SKY, CEIL), (-EXIT_X, EXIT_X, EXIT_TOP, CEIL)):
        box(x0, x1, y0, y1, BLOCK_P - .05, .03, .002, segs=1)
    # the blocks: courses as tall as the doors' (2.3 m / 3), lengths .9 .. 1.7 like their backs; off the frame
    h = 2.3 / 3
    y = SKY
    while y < CEIL - .05:
        y1 = min(CEIL, y + h)
        if CEIL - y1 < h * .5:
            y1 = CEIL
        spans = [(-ROOM_X, -ox - .02), (ox + .02, ROOM_X)] if y < cap_top - .01 else [(-ROOM_X, ROOM_X)]
        for a0, a1 in spans:
            for u0, u1 in cuts(a0, a1, .9, 1.7):
                box(u0 + JOINT, u1 - JOINT, y + JOINT, y1 - JOINT, BLOCK_P, .2, LINE_ROUND)
        y = y1
    # the frame round the hole (architraves(): plinth, band, moulding, head, fillet, cap)
    for q0, q1, m0, m1 in ((-ox, -EXIT_X, -EXIT_X - mould, -EXIT_X), (EXIT_X, ox, EXIT_X, EXIT_X + mould)):
        foot = SKY + .30
        box(q0 - .02, q1 + .02, SKY, foot, P + .03, .2, .025)                       # the plinth
        box(q0, q1, foot, EXIT_TOP + W, P - .05, .2, .015)                          # the flat band
        box(m0, m1, foot, EXIT_TOP + mould, P, .2, .05)                             # the rounded moulding
    box(-EXIT_X, EXIT_X, EXIT_TOP, EXIT_TOP + W, P - .05, .2, .015)                 # the head's band
    box(-EXIT_X - mould, EXIT_X + mould, EXIT_TOP, EXIT_TOP + mould, P, .2, .05)    # the head's moulding
    box(-ox - .06, ox + .06, EXIT_TOP + W, EXIT_TOP + W + .05, P - .02, .2, .015)   # the cap: a fillet
    box(-ox - .10, ox + .10, EXIT_TOP + W + .05, cap_top, P + .04, .2, .035)
    # the reveal: the hole's sides and soffit lined in the doors' blocks, to the wall's back (z 160), never into the way
    for sgn in (-1, 1):
        for u0, u1 in cuts(SKY, EXIT_TOP, .9, 1.4):
            obs.append(rounded_box("pg_g8_north reveal", (0.2, 0.4 + P, u1 - u0 - 2 * JOINT),
                                   (sgn * (EXIT_X + 0.1 - 0.01), FACE + (0.4 - P) / 2, (u0 + u1) / 2), LINE_ROUND, segs=LINE_SEGS, mat=m, coll=coll))
    obs.append(rounded_box("pg_g8_north soffit", (2 * EXIT_X, 0.4 + P, 0.2),
                           (0, FACE + (0.4 - P) / 2, EXIT_TOP + 0.1 - 0.01), LINE_ROUND, segs=LINE_SEGS, mat=m, coll=coll))
    return obs


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new(COL)
    bpy.context.scene.collection.children.link(col)
    hall = hall_face(col)
    stones = exit_face(col)
    return col, hall, stones


def context(coll):
    """For the stills: the grey box round it - the balcony's mass, the rooms' side walls, the
    exit floor, the equestrian portrait (10 cm forward, as the dressing hangs it) and the crest, the hall floor."""
    pmat = k.slot("plaster")
    for name, size, at in (("balcony mass", (20.0, 19.4, 1.0), (0, 149.9, 14.0)),
                           ("rooms wall W", (4.0, 16.6, 5.5), (-8.0, 151.3, 21.25)),
                           ("rooms wall E", (4.0, 16.6, 5.5), (8.0, 151.3, 21.25)),
                           ("exit floor", (12.0, 2.0, 0.5), (0, 159.0, 18.25)),
                           ("hall floor", (20.0, 20.0, 0.5), (0, 150.0, -0.25))):
        rounded_box("preview " + name, size, at, 0.002, segs=1, mat=k.slot("floor") if "floor" in name else pmat, coll=coll)
    can = k.slot("canvas")
    rounded_box("preview equestrian portrait", (14.0, 0.04, 10.0), (0, 159.45, 7.5), 0.002, segs=1, mat=can, coll=coll)
    rounded_box("preview equestrian frame", (14.3, 0.06, 10.26), (0, 159.47, 7.5), 0.002, segs=1, mat=k.slot("gold"), coll=coll)
    rounded_box("preview crest", (4.0, 0.04, 0.9), (0, 159.57, 23.45), 0.002, segs=1, mat=can, coll=coll)
    rounded_box("preview crest frame", (4.3, 0.06, 1.16), (0, 159.58, 23.45), 0.002, segs=1, mat=k.slot("gold"), coll=coll)


def stills(tag):
    """Lit and shot like pg-shell's niche stills (k.still_setup, lens 24, k.aim), so the stone reads the same."""
    sc, cam = k.still_setup(1100, 900, lens=24)
    for ob in list(sc.objects):
        if ob.type == 'MESH' and not ob.name.startswith("pg_g8_north_wall hall"):
            k.surface_uvs(ob)
    k.preview_materials()
    os.makedirs(STILLS, exist_ok=True)
    # "": the exit from partition 5's doorway, straight on; _angle: from the side; _in: close on the blocks; _hall: under the balcony
    for suffix, t, yaw, pitch, d in (("", (0, FACE, 21.0), 0, 4, 7.0), ("_angle", (0, FACE, 21.0), 35, 6, 6.0),
                                     ("_in", (-4.2, FACE, 20.6), 0, 2, 2.6), ("_hall", (0, FACE, 6.5), 10, 2, 16.0)):
        k.aim(cam, t, yaw, pitch, d)
        out = os.path.join(STILLS, "pg_g8_north_%s%s.png" % (tag, suffix))
        sc.render.filepath = out
        bpy.ops.render.render(write_still=True)


def main(args):
    col, hall, stones = build()
    print("[north] hall %d tris, exit face %d objects %d tris" % (k.tris([hall]), len(stones), k.tris(stones)))
    if "export" in args:
        for ob in stones:
            k.surface_uvs(ob)
        k.export(COL, "pg_g8_north_wall", "G8")
    if "stills" in args:
        ctx = bpy.data.collections.new("context")
        bpy.context.scene.collection.children.link(ctx)
        context(ctx)
        i = args.index("stills")
        stills(args[i + 1] if len(args) > i + 1 and args[i + 1] != "export" else "v1")
    try:
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g8_north_wall.blend"))
    except RuntimeError as e:
        print("[north] .blend not saved:", e)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])

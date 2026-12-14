"""Royal portrait gallery G8: the hall's south end wall round the foyer arch (pg-floor, 2026-12-12, R1094 split).

    blender -b --factory-startup --python pg_g8_south_wall.py -- [stills] [export]

The user (12-12): cream stone ("크림 돌"), not the long walls' red cloth. Target: PG_A01d's end wall - large dressed blocks,
courses staggered by half a block, fine sunk joints (stills/g8/ref/pg_g8_ref_A01d_north_end_wall.png).

The grey box: "PG gallery wall S" (three blocks, x -15 .. 15, z 7.5 .. 8.0, y 0 .. 24, the foyer's 12 x 6 m hole). Its
colliders stay; this model draws both its faces:
  - the gallery face at z 8.0 .. 8.06 (pg-shell's long walls' cloth stands at z 8.02; their sweep turns the corner with
    45 degree mitres: the wainscot (0 .. 1.2 m) comes along the south wall only from the corner x +-9.90 to the arch's
    plinth x +-9.25, the cornice (23.18 .. 24.0) crosses all of it). Blocks from 1.2 m to 23.18 m, x -9.90 .. 9.90
    (pg-shell 12-13: the cloth 10 cm off the grey face, its south wainscot panel z 8.03 .. 8.10).
  - the foyer face at z 7.44 .. 7.5, x -15 .. 15, 0 .. 24 m (seen over the foyer's 6 m walls).
The foyer arch (pg_g1_foyer.py, G1) stands proud on both faces: its piers x +-6 .. 9.25, its rings out to r 9.1 round
(0, 11 m), its tympanum filling the arch over the 6 m hole. A block is left out wherever a corner of it falls inside the
opening grown by 0.2 m (the piers' inner faces x +-6, the intrados r 6); the gap that leaves is under the arch's
stones (piers to x 8.98, rings to r 9.1). Slot: stone (PG_Stone: cream, its joints taken out - the blocks are modelled).

One model in the section's frame: Models/G8/pg_g8_south_wall.fbx, hung by PortraitGalleryDressing.Floor.cs (covers the
three "PG gallery wall S"; renderers off, colliders kept).
"""
import math
import os
import sys

import bmesh
import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_kit as k  # noqa: E402

WALL_S0, WALL_S1 = 7.5, 8.0          # the grey south wall's faces (foyer, gallery)
HALL_IN = 9.90                       # the long walls' cloth faces (pg-shell INSET 0.10, 12-13)
WALL_X = 15.0                        # PortraitGalleryBuilder.WallX: the grey wall's ends
CEIL = 24.0
CORNICE_FOOT = 23.18                 # pg-shell's cornice's lower edge
WAINSCOT_TOP = 1.2                   # pg-shell's wainscot top (pg_walls_tripo WAINSCOT_H)
JAMB, SPRING = 6.0, 11.0             # the arch's opening (pg_g1_foyer: JAMB, SPRING; the intrados r = JAMB)
CLEAR = .2                           # blocks keep out of the opening grown by this much

COURSE, BLOCK = .75, 1.5             # A01d: big blocks, about two to one
DEPTH = .06                          # a block's thickness off the grey face
JOINT = .012                         # the chamfer on each block's front edges (a joint about 2.4 cm wide, sunk)


def in_opening(x, y):
    r = JAMB + CLEAR
    if abs(x) < r and y < SPRING:
        return True
    return math.hypot(x, y - SPRING) < r


def face(bm, z_face, out, x0, x1, y0, y1, row0=0):
    """Staggered courses of blocks on the wall's face z_face, standing `out` (+1 to +z, -1 to -z) DEPTH thick."""
    zs = sorted((z_face, z_face + out * DEPTH))
    n = 0
    y, row = y0, row0
    while y < y1 - 1e-6:
        ya, yb = y, min(y + COURSE, y1)
        x = -WALL_X - (BLOCK / 2 if row % 2 else 0.0)     # the bond keyed to the wall's ends, the same both faces
        while x < x1 - 1e-6:
            xa, xb = max(x, x0), min(x + BLOCK, x1)
            x += BLOCK
            if xb - xa < 1e-3:
                continue
            if any(in_opening(px, py) for px in (xa, xb) for py in (ya, yb)):
                continue
            r = bmesh.ops.create_cube(bm, size=1.0)
            for v in r["verts"]:
                v.co.x = (xa + xb) / 2 + v.co.x * (xb - xa)
                v.co.y = (zs[0] + zs[1]) / 2 + v.co.y * (zs[1] - zs[0])
                v.co.z = (ya + yb) / 2 + v.co.z * (yb - ya)
            n += 1
        y, row = yb, row + 1
    return n


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    return make_wall()


def make_wall():
    col = bpy.data.collections.new("PG G8 south wall")
    bpy.context.scene.collection.children.link(col)
    bm = bmesh.new()
    # Blender y = Unity z: the gallery face looks +y (into the hall), the foyer face -y
    n1 = face(bm, WALL_S1, +1, -HALL_IN, HALL_IN, WAINSCOT_TOP, CORNICE_FOOT, row0=0)
    n2 = face(bm, WALL_S0, -1, -WALL_X, WALL_X, 0.0, CEIL, row0=0)
    ob = k.new_object("PG south wall model", bm, col, slots=("stone",))
    # the joints: a chamfer on the blocks' front edges only (the back faces are on the grey wall and go)
    k.bevel(ob, width=JOINT, segments=1, angle=60)
    k.apply_modifiers(ob)
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    back = [f for f in bm.faces
            if (abs(f.calc_center_median().y - WALL_S1) < 1e-4 and f.normal.y < -.9)
            or (abs(f.calc_center_median().y - WALL_S0) < 1e-4 and f.normal.y > .9)]
    bmesh.ops.delete(bm, geom=back, context="FACES")
    bm.to_mesh(me)
    bm.free()
    k.surface_uvs(ob)
    print("BLOCKS gallery %d, foyer %d; TRIS %d" % (n1, n2, k.tris([ob])))
    return col, ob


def stills(ob):
    out = os.path.join(HERE, "stills", "g8")
    ref = os.path.join(out, "ref", "pg_g8_ref_A01d_north_end_wall.png")
    # context: the foyer arch (G1, confirmed), the floor (G8), plain long walls
    import pg_g1_foyer as fy
    import tempfile
    fy.OUT_BLEND = os.path.join(tempfile.gettempdir(), "pg_g8_south_wall_ctx.blend")   # never over the foyer's own
    fy.build()                                  # resets the scene: the wall is made again after it
    make_wall()
    import pg_g8_floor as fl
    bm = bmesh.new()
    fl._bordered(bm, (-fl.HALL_X, fl.HALL_X, fl.HALL_Z0, 40.0), fl.HALL_FIELD[:3] + (39.0,))
    fl._bordered(bm, (-fl.FOYER_X, fl.FOYER_X, fl.FOYER_Z0, fl.HALL_Z0), fl.FOYER_FIELD)
    uv = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        for l in f.loops:
            l[uv].uv = (l.vert.co.x, l.vert.co.y)
    k.new_object("floor (still)", bm, None, slots=("floor", "floor_border", "gold"))
    bm = bmesh.new()
    for s in (-1, 1):
        r = bmesh.ops.create_cube(bm, size=1.0)
        for v in r["verts"]:
            v.co.x = s * 10.25 + v.co.x * .5
            v.co.y = 24 + v.co.y * 32
            v.co.z = 12 + v.co.z * 24
    walls = k.new_object("long walls (still)", bm, None, slots=("fabric",))
    k.surface_uvs(walls)
    k.preview_materials()
    sc, cam = k.still_setup(1000, 1200, lens=24)
    shots = (("pg_g8_south_wall_v1_gallery", (0.0, 8.0, 11.5), 180, 4, 26.0),     # from the hall, looking back south
             ("pg_g8_south_wall_v1_corner", (8.4, 8.2, 2.0), -155, 14, 6.0),       # the east corner: wainscot, plinth
             ("pg_g8_south_wall_v1_foyer", (0.0, 7.5, 11.0), 0, 8, 30.0))         # from the foyer side
    for name, target, yaw, pitch, dist in shots:
        k.aim(cam, target, yaw, pitch, dist)
        sc.render.filepath = os.path.join(out, name + ".png")
        bpy.ops.render.render(write_still=True)
    k.compare(ref, os.path.join(out, "pg_g8_south_wall_v1_gallery.png"), os.path.join(out, "pg_g8_south_wall_v1_cmp.png"))
    print("STILLS", out)


def main(args):
    col, ob = build()
    if "export" in args:
        __import__("pg_lighten").lighten(col.name, 3.0)   # lightening (pg-shell 12-13): see pg_lighten.py
        k.export(col.name, "pg_g8_south_wall", "G8")
    if "stills" in args:
        stills(ob)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])

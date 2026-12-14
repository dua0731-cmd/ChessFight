"""Royal portrait gallery G8: the hall's floor and the foyer's floor (pg-floor, 2026-12-12, R1094 split).

    blender -b --factory-startup --python pg_g8_floor.py -- [stills] [export]

Target: PG_A02e (stills/g8/ref/pg_g8_ref_A02e_floor_stone.png) - polished cream and grey stone in a square checker, a thin
gilt line inlaid round the field, a band of the light stone between the line and the walls.

The grey box (PortraitGalleryBuilder): "PG gallery floor" (x -15 .. 15.6, z 7.5 .. 160, top y 0) and "PG foyer floor"
(x -6 .. 6, z -1.5 .. 8, top y 0). Both keep their colliders; this model only draws, flush with their tops (y 0).
Drawn where the floor shows: the hall between its side walls (x -10 .. 10, z 8 .. 159.6), the frames' six doors in the
side walls (x 10 .. 11.8 deep, the three lanes) and the foyer with the arch's threshold (x -6 .. 6, z -1.5 .. 8). Under
the walls and the servants' passage (its own boards, G2) nothing is drawn.

Layout (metres, Blender x = Unity x, Blender y = Unity z):
  hall  field x -9 .. 9 (18 squares), z 9 .. 159 (150 squares); gilt line 8 cm outside it; light band to the walls
  foyer field x -5 .. 5, z -0.5 .. 6.5; gilt line 8 cm outside it; light band to its walls and over the threshold
The checker is the texture (PG_Floor: 1 m squares, 2 m a tile), its UVs the world metres so the joints fall on whole
metres - the field's edges. Slots: floor (the checker), floor_border (the band), gold (the line).

One model in the section's frame: Models/G8/pg_g8_floor.fbx, hung by PortraitGalleryDressing.Floor.cs (it covers
"PG gallery floor" and "PG foyer floor": renderers off, colliders kept).
"""
import os
import sys

import bmesh
import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_kit as k  # noqa: E402

HALL_X, HALL_Z0, HALL_Z1 = 10.0, 8.0, 159.6        # PortraitGalleryBuilder.HallX, HallZ0, NorthZ0
NICHE_D = 1.8                                      # PortraitGalleryBuilder.NicheD
LANES = ((15.0, 19.8), (22.8, 27.6), (30.6, 35.4))  # PortraitGalleryTimes.LaneZ0 / LaneZ1
FOYER_X, FOYER_Z0 = 6.0, -1.5                      # PortraitGalleryBuilder.FoyerX; the foyer floor's south end
LINE = .08                                         # the gilt line's width

HALL_FIELD = (-9.0, 9.0, 9.0, 159.0)
FOYER_FIELD = (-5.0, 5.0, -.5, 6.5)


def _rect(bm, x0, x1, y0, y1, mat):
    if x1 - x0 < 1e-6 or y1 - y0 < 1e-6:
        return
    vs = [bm.verts.new((x, y, 0.0)) for x, y in ((x0, y0), (x1, y0), (x1, y1), (x0, y1))]
    bm.faces.new(vs).material_index = mat


def _bordered(bm, outer, field):
    """outer (x0, x1, y0, y1) cut into the checker field, the gilt line round it and the light band round that."""
    ox0, ox1, oy0, oy1 = outer
    fx0, fx1, fy0, fy1 = field
    lx0, lx1, ly0, ly1 = fx0 - LINE, fx1 + LINE, fy0 - LINE, fy1 + LINE
    _rect(bm, fx0, fx1, fy0, fy1, 0)                                   # the field
    _rect(bm, lx0, lx1, ly0, fy0, 2)                                   # the line: south, north, west, east
    _rect(bm, lx0, lx1, fy1, ly1, 2)
    _rect(bm, lx0, fx0, fy0, fy1, 2)
    _rect(bm, fx1, lx1, fy0, fy1, 2)
    _rect(bm, ox0, ox1, oy0, ly0, 1)                                   # the band: south, north, west, east
    _rect(bm, ox0, ox1, ly1, oy1, 1)
    _rect(bm, ox0, lx0, ly0, ly1, 1)
    _rect(bm, lx1, ox1, ly0, ly1, 1)


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new("PG G8 floor")
    bpy.context.scene.collection.children.link(col)
    bm = bmesh.new()
    _bordered(bm, (-HALL_X, HALL_X, HALL_Z0, HALL_Z1), HALL_FIELD)
    _bordered(bm, (-FOYER_X, FOYER_X, FOYER_Z0, HALL_Z0), FOYER_FIELD)
    for z0, z1 in LANES:                                               # the frames' doors: the band's stone, both walls
        for s in (-1, 1):
            _rect(bm, *sorted((s * HALL_X, s * (HALL_X + NICHE_D))), z0, z1, 1)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    # world-metre UVs: the texture's joints on whole metres (the field's edges are whole metres)
    uv = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        for l in f.loops:
            l[uv].uv = (l.vert.co.x, l.vert.co.y)
    for f in bm.faces:
        if f.normal.z < 0:
            f.normal_flip()
    ob = k.new_object("PG gallery floor model", bm, col, slots=("floor", "floor_border", "gold"))
    print("TRIS floor %d" % k.tris([ob]))
    return col, ob


def _context(col_name="context (still only)"):
    """Plain walls for the stills: the side walls (with the frames' doors), the south wall round the arch's hole."""
    bm = bmesh.new()

    def box(x0, x1, y0, y1, z0, z1):
        r = bmesh.ops.create_cube(bm, size=1.0)
        for v in r["verts"]:
            v.co.x = (x0 + x1) / 2 + v.co.x * (x1 - x0)
            v.co.y = (y0 + y1) / 2 + v.co.y * (y1 - y0)
            v.co.z = (z0 + z1) / 2 + v.co.z * (z1 - z0)
    for s in (-1, 1):
        a = HALL_Z0
        for z0, z1 in LANES + ((60.0, 60.0),):
            box(*sorted((s * HALL_X, s * (HALL_X + .5))), a, z0, 0, 6)
            if z1 > z0:
                box(*sorted((s * HALL_X, s * (HALL_X + .5))), z0, z1, 2.3, 6)
                box(*sorted((s * (HALL_X + NICHE_D), s * (HALL_X + NICHE_D + .3))), z0, z1, 0, 2.3)
            a = z1
    box(-HALL_X, -FOYER_X, 7.5, 8.0, 0, 6)
    box(FOYER_X, HALL_X, 7.5, 8.0, 0, 6)
    box(-FOYER_X - .5, -FOYER_X, FOYER_Z0, 7.5, 0, 4)
    box(FOYER_X, FOYER_X + .5, FOYER_Z0, 7.5, 0, 4)
    ob = k.new_object(col_name, bm, None, slots=("plaster",))
    k.surface_uvs(ob)
    return ob


def stills():
    import math
    out = os.path.join(HERE, "stills", "g8")
    ref = os.path.join(out, "ref", "pg_g8_ref_A02e_floor_stone.png")
    _context()
    k.preview_materials()
    sc, cam = k.still_setup(1200, 900, lens=35)
    shots = (
        ("pg_g8_floor_v1_corner", (-8.6, 9.6, 0.0), 140, 42, 5.0),     # the hall's south-west corner: band, line, field
        ("pg_g8_floor_v1_hall", (0.0, 40.0, 0.0), 0, 14, 38.0),         # down the hall from the foyer
        ("pg_g8_floor_v1_foyer", (0.0, 3.0, 0.0), 0, 40, 14.0),         # the foyer and the threshold
        ("pg_g8_floor_v1_doors", (9.5, 25.2, 0.5), -70, 25, 9.0),       # the east wall's frame doors
    )
    for name, target, yaw, pitch, dist in shots:
        k.aim(cam, target, yaw, pitch, dist)
        sc.render.filepath = os.path.join(out, name + ".png")
        bpy.ops.render.render(write_still=True)
    k.compare(ref, os.path.join(out, "pg_g8_floor_v1_corner.png"), os.path.join(out, "pg_g8_floor_v1_cmp.png"))
    print("STILLS", out)


def main(args):
    col, ob = build()
    if "stills" in args:
        stills()
    if "export" in args:
        k.export(col.name, "pg_g8_floor", "G8")


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])

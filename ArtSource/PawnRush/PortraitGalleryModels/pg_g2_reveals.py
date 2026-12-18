"""G2 the revolving portrait door's two reveals and the servants' passage's south end (R1083, 2026-12-15): out to Unity as
pg_g2_reveals.

    blender -b --factory-startup --python pg_g2_reveals.py

The user saw grey left in the gallery (the west landing's floor, R1083 12-15); a sweep of the Play pictures then found two
more places by the door:
  - the door's opening through the east wall (z 41.2 .. 44.9, 0 .. 3.7, the wall 0.5 m: x 10.0 .. 10.5), unlined on both
    sides: the north reveal is "PG east passage wall W"'s end (open to the servants' stair, so seen from the hall), the
    south one "PG door jamb S"'s. Both now in the doors' cream blocks (pg_g7_rest.block_face, the slot "plaster" - the
    frames' doors' and the west landing's stone), 6 cm proud, clear of the wings' sweep (their tips pass x 10.5 at
    z 41.5 .. 44.5).
  - the passage's south end over the door's drum (z 44.9, x 10.5 .. 14.5, from the drum's lid at 3.7 to the ceiling at 13):
    "PG east wall over the door"'s face - pg_g2_passage.py lines the two long walls only. (12-15, the user's second
    picture: the north end too, z 77 over the bridge doorstep's top at 9.5, "PG east wall N of the passage"'s face.) Now its timber and plaster
    (pg_g2_passage's sizes: posts 0.3 standing 0.2 off the plaster, the upper girt at 10.4, the two-board top plate), with
    a sill on the lid and one post up the middle.
Hung on Content by PortraitGalleryDressing.G2.cs; pictures only, covering nothing (the grey blocks stay behind).
"""
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pg_g2_passage as PS   # noqa: E402  (its shapes and sizes; importing resets the scene, so before anything is built)
_src = open(os.path.join(HERE, "pg_g7_export.py"), encoding="utf-8").read()
assert _src.rstrip().endswith("main()")
X = {"__file__": os.path.join(HERE, "pg_g7_export.py"), "__name__": "pg_g7_export_lib"}
exec(compile(_src.rstrip()[:-len("main()")], X["__file__"], "exec"), X)
import bmesh  # noqa: E402
import bpy  # noqa: E402

Z_S, Z_N, X0, X1, TOP = 41.2, 44.9, 10.0, 10.5, 3.7


def passage_end(col, z, s, y0, tag):
    """One end of the passage (Blender y = Unity z, facing s along y into the passage): a plaster face from y0 to the
    ceiling, a sill on y0, a post up the middle, the upper girt and the top plate across."""
    G, k = PS.G, PS.k
    wood = k.slot("wood")
    x0, x1, y1 = PS.X0, PS.X1, PS.CEIL
    PT, PW, SH = PS.PT, PS.PW, PS.SH
    w = x1 - x0
    P = [G.box("sill", (w, PT * .9, SH), ((x0 + x1) / 2, z + s * PT * .45, y0 + SH / 2), .035, 3, wood, col),
         G.box("upper girt", (w, PT * .9, .28), ((x0 + x1) / 2, z + s * PT * .45, PS.UPPER), .04, 3, wood, col)]
    for hb in (0, 1):
        P.append(G.box("top plate", (w, PT * 1.1, .18), ((x0 + x1) / 2, z + s * PT * .55, y1 - .09 - .18 * hb), .035, 3, wood, col))
    for sb in (-1, 1):
        P.append(G.box("post", (PW / 2, PT, y1 - y0), ((x0 + x1) / 2 + sb * PW / 4, z + s * PT / 2, (y0 + y1) / 2), .03, 3, wood, col))
    G.join(P, "pg_g2_passage end %s timber" % tag)
    bm = bmesh.new()
    ys = z + s * .02
    vs = [bm.verts.new(v) for v in ((x0, ys, y0), (x1, ys, y0), (x1, ys, y1), (x0, ys, y1))]
    f = bm.faces.new(vs)
    f.normal_update()
    if f.normal.y * s < 0:
        f.normal_flip()
    k.new_object("pg_g2_passage end %s plaster" % tag, bm, col, ("plaster",))


def main():
    col = X["fresh"]("reveals")
    face = X["rest"]()["block_face"]
    rnd = random.Random(1215)
    face("pg_g2_reveal S", col, rnd, ('y', Z_S, 1), X0, X1, 0.0, TOP)
    face("pg_g2_reveal N", col, rnd, ('y', Z_N, -1), X0, X1, 0.0, TOP)
    # 12-15: the bridge doorway (z 72 .. 76.5, 9.5 .. 13) through the same wall: its sill was the wall block's grey top
    # between the hall's sandstone frame and the passage's boards, its north reveal the next block's grey end
    b0, b1, by0, by1 = PS.BRIDGE
    face("pg_g2_bridge reveal S", col, rnd, ('y', b0, 1), X0 - .05, X1, by0, by1)
    face("pg_g2_bridge reveal N", col, rnd, ('y', b1, -1), X0 - .05, X1, by0, by1)
    PS.G.box("pg_g2_bridge sill", (X1 - X0 + .05, b1 - b0, .04), ((X0 - .05 + X1) / 2, (b0 + b1) / 2, by0 + .02), .01, 3,
             PS.k.slot("wood"), col)
    passage_end(col, PS.Z0, 1, TOP, "S")
    passage_end(col, PS.Z1, -1, PS.STEP_Y, "N")   # 12-15 (the user's second picture): the north end over the doorstep
    X["ZONE"] = "g2"
    X["finish"](col, "pg_g2_reveals")


main()

"""G4 the picture store's two missing door casings (R1083, 2026-12-15): out to Unity as pg_g4_jambs.

    blender -b --factory-startup --python pg_g4_jambs.py

The user saw grey left in the gallery (the west landing's floor, R1083 12-15); a sweep of the Play pictures then found the
same in the store: pg_g4_rack.make_east_wall cases each of its two doorways' reveals (0.5 m, through the east wall to
the hall's face) on one side only - the bridge doorway's north jamb (z 82.5) and the frame beam doorway's south jamb
(z 102). The other two (the bridge doorway's south jamb at z 78, the beam doorway's north jamb at z 105.5) are the end
walls' grey blocks' faces, left navy. These are the same boards (pg_g4_rack's G.box, 5 cm, A07 wood), in a model of
their own so pg_g4_store (and its LOD1) need not go out again. Hung on Content by PortraitGalleryDressing.Air.cs; pictures
only, covering nothing.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
_src = open(os.path.join(HERE, "pg_g4_export.py"), encoding="utf-8").read()
assert _src.rstrip().endswith("main()")
X = {"__file__": os.path.join(HERE, "pg_g4_export.py"), "__name__": "pg_g4_export_lib"}
exec(compile(_src.rstrip()[:-len("main()")], X["__file__"], "exec"), X)
R, k = X["R"], X["k"]
import bpy


def make_missing_jambs(col):
    """pg_g4_rack.make_east_wall's casing jambs, the other side of each doorway. Its frame: x = Unity x + 10.5 (the
    passage face at 0, the hall's face at 0.5), y = Unity z - 78, z = Unity y."""
    G = R["G"]
    wood = k.slot("wood")
    RT = .05
    (b0, b1, by0, by1), (t0, t1, ty0, ty1) = R["EAST_DOORS"]
    yz = lambda z: z - R["PZ0"]
    return [
        G.box("door casing jamb", (.5, RT, by1 - by0), (.25, yz(b0) + RT / 2, (by0 + by1) / 2), .015, 3, wood, col),
        G.box("door casing jamb", (.5, RT, ty1 - ty0), (.25, yz(t1) - RT / 2, (ty0 + ty1) / 2), .015, 3, wood, col),
    ]


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = X["fresh"]("jambs")
    X["placed"](col, lambda: make_missing_jambs(col), X["EAST"])
    X["finish"](col, "pg_g4_jambs")


main()

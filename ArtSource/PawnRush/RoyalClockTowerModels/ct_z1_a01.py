"""Z1 (ct-shell): ct_walls' A01 pieces built alone, as the sheet draws them, rendered beside their cells (PLAN.md 3).

    blender -b --factory-startup --python ct_z1_a01.py [-- piece ...]   (bay pier battlement inner; default all)

Writes stills/z1/a01_<piece>.png and stills/z1/a01_<piece>_compare.png (A01 cell | render), and ct_z1_a01.blend.
"""
import os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ct_kit as k  # noqa: E402
import ct_walls as w  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix  # noqa: E402

OUT = os.path.join(HERE, "stills", "z1")
REF = os.path.join(OUT, "ref")
args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
pieces = args or ["bay", "pier", "battlement", "inner"]


def bay():
    """A01's first piece at the tower's size: an 8 m bay, plinth to cornice (23.2), one window; its side shows the
    wall's depth (a short return face)."""
    col = w.collection("Z1 A01 bay")
    W = 8.6    # A01: the bay 2.7 times as tall as wide, the window's casing 0.46 of its width
    # the tower's thick wall (2 m out of the collider) with its right end turned round, as the sheet's piece shows
    ob = w.facade("Z1 A01 bay", W, z0=0.0, windows=[W * .5], ext=2.0, returns=("right",), bays=[(0, W)], seed=3,
                  collection=col, foundation=False)
    return [ob], (W * .5, -1.0, 11.6), 26, 20, 105


def pier():
    col = w.collection("Z1 A01 pier")
    m = w.Mesh()
    rng = random.Random(5)
    w.corner_pier(m, rng, -.75, .75, -.75, .75, 0.0, 9.0)
    return [m.obj("Z1 A01 corner pier", col)], (0, 0, 5.2), 24, 8, 26


def battlement():
    col = w.collection("Z1 A01 battlement")
    m = w.Mesh()
    rng = random.Random(7)
    w.ashlar(m, rng, 0.0, 5.0, 0.0, 1.6, .8, .8, 1.3, front=0.0, back=.5)
    w.battlement(m, rng, 0.0, 5.0, 1.6, merlon=1.3, crenel=.95)
    return [m.obj("Z1 A01 battlement", col)], (2.5, .25, 2.0), 22, 12, 16


def inner():
    col = w.collection("Z1 A01 inner wall")
    m = w.Mesh()
    rng = random.Random(9)
    W, H = 4.4, 4.6
    w.ashlar(m, rng, -.45, W + .45, 0.0, H, .58, .9, 1.4, front=0.0, back=.3, proud=.005, bev=.035, joint=.025)
    w.frame_bay(m, 0.0, W, 0.0, H + .72)
    w.hook(m, W * .5, 3.0, s=1.7)
    w.core(m, -.45, W + .45, 0.0, H, y=.12)
    return [m.obj("Z1 A01 inner wall", col)], (2.2, 0.0, 2.5), 18, 6, 15


BUILD = {"bay": (bay, "a01_wall_bay"), "pier": (pier, "a01_corner_pier"), "battlement": (battlement, "a01_battlement"),
         "inner": (inner, "a01_inner_wall")}

if __name__ == "__main__":
    for p in pieces:
        w.clear_scene()
        fn, ref = BUILD[p]
        objs, target, yaw, pitch, dist = fn()
        print("Z1 A01", p, "tris", k.tris(objs))
        png = os.path.join(OUT, "a01_%s.png" % p)
        w.render(png, target, yaw, pitch, dist, size=(700, 900), lens=85 if p == "bay" else 50)
        w.compare2(os.path.join(REF, ref + ".png"), png, os.path.join(OUT, "a01_%s_compare.png" % p))
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "ct_z1_a01_%s.blend" % p))

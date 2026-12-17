"""Royal kitchen K1 (rk-west, R1097): RK_A01's wall pieces built from rk_walls.py, each beside its sheet cell and the
concept C wall, to tune the module (PLAN.md 0: the walls are compared most closely).

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python rk_k1_walls.py -- [bay arch corner door]

Writes rk_k1_walls.blend and stills/k1/: walls_<piece>.png (the render), walls_<piece>_compare.png (A01 cell | concept C
part | render).
"""
import os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rk_kit as k   # noqa: E402
import rk_walls as w   # noqa: E402
import bpy   # noqa: E402
from mathutils import Matrix   # noqa: E402

OUT = os.path.join(HERE, "stills", "k1")
REF = os.path.join(OUT, "ref")


def piece(name, build, target, yaw, pitch, dist, ref, concept, size=(700, 1000), lens=70):
    w.clear_scene()
    objs = build()
    path = w.render(os.path.join(OUT, "walls_%s.png" % name), target, yaw, pitch, dist, size=size, lens=lens)
    w.compare3(os.path.join(REF, ref), os.path.join(REF, concept), path, os.path.join(OUT, "walls_%s_compare.png" % name))
    print("[k1 walls] %s: %d objects, %d tris" % (name, len(objs), k.tris(objs)))
    return objs


def build_bay():
    m = w.bay(9.0, pier_left="edge", pier_right="edge", start=True, end=True, seed=3)
    return [m.obj("RK A01 wall bay")]


def build_arch():
    ob = w.arch("RK A01 brick arch", 4.0, pier_w=1.8, pier_h=4.8, depth=1.8, ring=1.3, legs=1.0, seed=2)
    return [ob]


def build_corner():
    return w.inner_corner("RK A01 inner corner", (0.0, 0.0), (0.0, -1.0), (1.0, 0.0), 8.0, 8.0, seed=4)


def build_door():
    return [w.door_bay("RK door bay", 16.0, 12.0, 10.0, 15.0, seed=1)]


PIECES = {
    "bay": (build_bay, (4.5, 0.0, 12.0), -28, 8, 62, "A01_wall_bay.png", "C_wall_north.png", (520, 1000)),
    "arch": (build_arch, (0.0, 0.0, 4.6), -24, 10, 30, "A01_brick_arch.png", "C_wall_east.png", (840, 1000)),
    "corner": (build_corner, (2.5, -2.5, 11.5), 40, 8, 64, "A01_inner_corner.png", "C_wall_north.png", (720, 1000)),
    "door": (build_door, (8.0, 0.0, 17.0), -10, 6, 46, "A01_brick_arch.png", "C_wall_east.png", (1000, 900)),
}


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for name in argv or list(PIECES):
        build, target, yaw, pitch, dist, ref, concept, size = PIECES[name]
        piece(name, build, target, yaw, pitch, dist, ref, concept, size=size)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "rk_k1_walls.blend"))


if __name__ == "__main__":
    main()

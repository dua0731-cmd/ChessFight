"""Royal kitchen K2 (rk-mid, R1097, 2026-12-13): the east wall (face x 52, y 0 .. 112) from rk-west's wall module
(rk_walls.py, used unchanged), with the south-east and north-east inside corners.

    blender -b --factory-startup --python rk_k2_east_wall.py -- [stills]

Target pictures: stills/k2/ref/A01_wall_bay (the bay: ashlar base, string course, brick, quoined piers, coping, the
round-headed window), A01_inner_corner, concept C's C_east_wall; the three-way compare is A01 | C | this wall.

Bays: the piers stand on rk-north's vault lines (rk_k3_vault YS: y 26, 52, 78), so the wall ribs spring from them:
y 78 -> 0 in nine bays (8.68 m, A01's bay about 9 m) and y 112 -> 78 in four (8.54 m). Walked with the room on the
right (north to south). The corners: rk-west's south wall stops square on x 52 and rk-north's north wall on y 112; this
wall's runs go 0.15 m past each corner line, behind the other wall's face, so the stones meet with no slit (A01's
inner corner: no quoin in the corner, the brick meeting the brick). The east cheek of the hearth (rk-north, x 38 .. 52,
y 96 .. 112, up to 14) stands in front of the north run's lower part.
Nothing over 24 (WallTop): the vault's lunettes are rk-north's.
"""
import os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rk_kit as k   # noqa: E402
import rk_walls as w   # noqa: E402
import bpy   # noqa: E402

STILLS = os.path.join(HERE, "stills", "k2")
REF = os.path.join(STILLS, "ref")
OUT_BLEND = os.path.join(HERE, "rk_k2_east_wall.blend")
X = 52.0
PAST = .15          # how far each run goes past its corner line, behind the other wall's face
PIER_Y = 78.0       # the two runs meet on this vault line (a pier on it)


def build(col=None):
    col = col or bpy.data.collections.new("RK K2 east wall")
    if col.name not in bpy.context.scene.collection.children:
        bpy.context.scene.collection.children.link(col)
    objs = []
    objs += w.wall_run("RK east wall N", (X, 112.0 + PAST), (X, PIER_Y), 4, first_pier=False, last_pier="centre", seed=40,
                       collection=col)
    objs += w.wall_run("RK east wall S", (X, PIER_Y), (X, -PAST), 9, first_pier=False, last_pier=False, seed=50,
                       collection=col)
    return objs


def bay_lines():
    """The east wall's pier lines (y), north to south - the props hang between them."""
    n = [112.0 + PAST - i * (112.0 + PAST - PIER_Y) / 4 for i in range(5)]
    s = [PIER_Y - i * (PIER_Y + PAST) / 9 for i in range(10)]
    return n[:-1] + s


def stills():
    k.preview_materials()
    bay = w.render(os.path.join(STILLS, "east_wall_bay.png"), (X, 47.6, 12.0), -75, 6, 60, size=(700, 1000), lens=50)
    w.compare3(os.path.join(REF, "A01_wall_bay.png"), os.path.join(REF, "C_east_wall.png"), bay,
               os.path.join(STILLS, "east_wall_compare.png"))
    se = w.render(os.path.join(STILLS, "east_wall_se_corner.png"), (X - 1.0, 1.0, 12.0), -135, 8, 48, size=(800, 1000), lens=40)
    w.compare2(os.path.join(REF, "A01_inner_corner.png"), se, os.path.join(STILLS, "east_wall_se_corner_compare.png"))
    w.render(os.path.join(STILLS, "east_wall_run.png"), (X, 56.0, 12.0), -60, 6, 120, size=(1600, 700), lens=40)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    w.clear_scene()
    objs = build()
    uniq = {o.data.name: o for o in objs}
    print("[k2 east wall] %d objects, %d unique meshes, %d tris (unique), lines %s"
          % (len(objs), len(uniq), k.tris(uniq.values()), ", ".join("%.2f" % y for y in bay_lines())))
    if "stills" in argv:
        stills()
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND, compress=True)


if __name__ == "__main__":
    main()

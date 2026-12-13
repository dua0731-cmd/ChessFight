"""Royal kitchen K3 (rk-north, R1097): the north wall (face y 112 in Blender = Unity z 112) and the north-west wall (face
x -38, y 96 .. 112), from rk-west's rk_walls.py so the three zones' walls read as one cellar (PLAN.md 2).

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python rk_k3_walls.py -- stills

What is wall here (the rest of the north side is the chimney breast, rk_k3_hearth.py):
  - north wall W, x -38 .. -22 over the serving gallery (16.2): the exit's wall. The exit arch, its jambs and the doors are
    rk_k3_serving.exit_arch (springing 18.6, 12 m span, rise 3.9, two rings 1.35: the extrados reaches 23.85, over the
    coping's bottom 22.6), so this wall is built from rk_walls' pieces round it: the brick (RK_Brick drawn x3, courses
    counted from rk_walls.BRICK_Z0 like every wall), the coping (only where the arch leaves room: x' 0 .. 3.2 and
    12.8 .. 16; over the arch's crown the brick runs on to 24), the dark core behind. No quoins: both ends are inside
    corners (the west wall, the breast's west return), RK_A01's corner piece.
  - north wall E, x 38 .. 52 over the hearth's east cheek (its coping top 14): one rk_walls bay, a window (sill 16.2).
    The string course stands hidden in the cheek (base_top 13), the brick runs from 14.
  - north-west wall, x -38, y 96 .. 112 over the gallery: two rk_walls bays standing on 16.2 (no ashlar, the string course
    hidden under the gallery's floor), no window (the serving lift backs onto it at y 106 .. 112). rk-west's west wall
    ends at y 96 with a centre pier, so this run has no first pier; the north-west corner is an inside corner.
The east wall over the cheek (x 52, y 96 .. 112) is the east wall's (rk-mid), not built here.
Writes rk_k3_walls.blend and stills/k3/walls_*.png (sheet A01 cell | concept C part | render).
"""
import math, os, random, sys

import bpy
from mathutils import Matrix

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rk_k3_common as k3   # noqa: E402
from rk_k3_common import *  # noqa: E402,F401,F403
import rk_walls as w   # noqa: E402

# the exit arch (rk_k3_serving.exit_arch): its outline in the wall
EXIT_SPRING, EXIT_RZ, EXIT_IN, EXIT_RING = ServeY + 2.4, 3.9, .5, 1.35   # rk_k3_serving: EXIT_RZ, EXIT_IN, + EXIT_OUT
JAMB_OUT = .92            # the jamb stones' narrow courses stand this far outside the opening


def north_wall_west(col):
    """The wall x -38 .. -22 at y 112 over the gallery, round the exit arch (bay frame: x' = x + 38)."""
    rng = random.Random(97)
    m = w.Mesh()
    width = ServeX1 - ServeX0                  # 16
    cx = ExitX - ServeX0                       # 8
    co_z = w.WALL_TOP - w.COPING_H
    z0 = ServeY
    hx = ExitHalf + JAMB_OUT                   # the hole's half width at the jambs (under the springing)
    # the hole's arc: just outside the opening, so brick stands behind both rings' joints
    rx, rz = ExitHalf + .05, EXIT_RZ + .05
    # the coping where the arch leaves room under it
    dz = co_z - EXIT_SPRING
    rxo, rzo = ExitHalf + EXIT_RING, EXIT_RZ + EXIT_RING          # the outer ring's back: the coping stops clear of it
    half_at_coping = rxo * math.sqrt(max(0.0, 1 - (dz / rzo) ** 2)) + .1
    c0, c1 = cx - half_at_coping, cx + half_at_coping
    polys = []
    # either side of the opening: to the springing beside the jambs, then beside the arc's ends
    polys.append([(0.0, z0), (cx - hx, z0), (cx - hx, EXIT_SPRING), (0.0, EXIT_SPRING)])
    polys.append([(0.0, EXIT_SPRING), (cx - rx, EXIT_SPRING), (cx - rx, co_z), (0.0, co_z)])
    polys.append([(cx + hx, z0), (width, z0), (width, EXIT_SPRING), (cx + hx, EXIT_SPRING)])
    polys.append([(cx + rx, EXIT_SPRING), (width, EXIT_SPRING), (width, co_z), (cx + rx, co_z)])
    # over the arc: one strip per arc segment, to the coping's bottom where it runs, to 24 over the crown
    n = 40
    arc = [(cx + rx * math.cos(math.pi - math.pi * i / n), EXIT_SPRING + rz * math.sin(math.pi - math.pi * i / n))
           for i in range(n + 1)]
    for (ax, az), (bx, bz) in zip(arc, arc[1:]):
        top = w.WALL_TOP if c0 - 1e-6 <= (ax + bx) * .5 <= c1 + 1e-6 else co_z
        if az >= top and bz >= top:
            continue
        polys.append([(ax, min(az, top)), (bx, min(bz, top)), (bx, top), (ax, top)])
    w.quads(m, polys, w.FRONT["brick"], w.BRICK, origin=(0.0, w.BRICK_Z0))
    # the coping's two runs: its ends square on the corners, on the arch's sides
    w.course_row(m, rng, 0.0, c0, co_z, w.WALL_TOP, w.FRONT["coping"], 1.3, 2.0, bev=.22)
    w.course_row(m, rng, c1, width, co_z, w.WALL_TOP, w.FRONT["coping"], 1.3, 2.0, bev=.22)
    # the wall's body behind the coping's joints (into the west wall's thickness at the corner)
    w.core(m, -w.THICK, cx - ExitHalf, z0, w.WALL_TOP)
    w.core(m, cx + ExitHalf, width, z0, w.WALL_TOP)
    w.core(m, cx - ExitHalf, c0, co_z, w.WALL_TOP)
    w.core(m, c1, cx + ExitHalf, co_z, w.WALL_TOP)
    ob = m.obj("K3 north wall W", col)
    ob.matrix_world = w.run_frame((ServeX0, RoomZ1), (ServeX1, RoomZ1))
    return [ob]


def build(col=None):
    col = col or k3.collection("K3 walls")
    objs = north_wall_west(col)
    objs += w.wall_run("K3 north wall E", (StripX1, RoomZ1), (RoomX1, RoomZ1), 1, z0=MantleY + 2.2,
                       base_top=MantleY + 1.2, windows=True, seed=70, collection=col)
    objs += w.wall_run("K3 west wall N", (RoomX0, ServeZ0), (RoomX0, RoomZ1), 2, z0=ServeY, base_top=ServeY - 1.0,
                       windows=False, seed=80, collection=col)
    return objs


def stills(objs):
    """Each wall with its neighbours (the breast, the gallery, the exit) for context: A01 cell | concept C | render."""
    import rk_k3_hearth as hearth
    import rk_k3_serving as serving
    hearth.build()
    serving.build()
    out = os.path.join(HERE, "stills", "k3")
    ref = os.path.join(out, "ref")
    shots = [
        ("walls_exit", (-30.0, 112.0, 19.5), 0, 6, 36, "wall_bay.png", "C_exit.png"),
        ("walls_north_east", (44.0, 110.0, 18.0), 32, 8, 34, "wall_bay.png", "C_north_wall.png"),
        ("walls_north_west", (-33.0, 106.0, 19.5), 58, 6, 34, "corner.png", "C_pot_stair_serving.png"),
    ]
    for name, target, yaw_, pitch, dist, sheet, concept in shots:
        png = k3.render(os.path.join(out, name + ".png"), target, yaw_, pitch, dist, lens=35, w=1200, h=900)
        w.compare3(os.path.join(ref, sheet), os.path.join(ref, concept), png, os.path.join(out, name + "_compare.png"))


if __name__ == "__main__":
    k3.fresh()
    objs = build()
    uniq = {o.data.name: o for o in objs}
    for o in uniq.values():
        print("[k3 walls] %s %d" % (o.data.name, k.tris([o])))
    print("[k3 walls] %d objects, %d tris (unique meshes)" % (len(objs), k.tris(uniq.values())))
    k3.save("rk_k3_walls")
    if "stills" in sys.argv:
        stills(objs)

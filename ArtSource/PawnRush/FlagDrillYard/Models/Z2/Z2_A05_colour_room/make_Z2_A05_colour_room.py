"""Z2_A05 colour room, made by hand in Blender (no AI 3D; peer request 12-12, user "간단한 건 블렌더 복잡한건 3d로").

Like the picture Z2_A05_colour_room.png: a small cream-stone house of laid blocks, a flat capstone roof with a moulded
cornice, an arched plank door with riveted iron hinges in the front, a gold plate over it. Size from the C#
(FlagDrillYardBuilder.cs NetTower()): 3.3 (x) x 3.2 (up) x 4.3 (depth); the door 1.6 x 2.4 on the south face; the gold
plate there is 1.0 x 0.7 at 2.75 in the C#, here 1.0 x 0.26 at 2.76 so it fits between the arch and the cornice (R11
says the plate is a plain gold board). Origin at the bottom centre, the door toward -y (south). "fit": "axes".

Rebuilt 12-12 (user "깨진 z2 군기실은 벽 텍스쳐로 해서 블렌더로 작업해"; the 3D candidate's texture came out broken and
stays in Models/Z2/_candidates for reference): the walls wear zone 1's sheet wall like zone 1's stone pieces
(z2_make_common.sheet_kit: 'wallbase' for the plinth course, jambs, arch and cornice, 'wall' for the ashlar courses)
instead of separate painted blocks. The arched plank door, its iron hinges and the gold plate stay as they were.

  blender -b --factory-startup --python make_Z2_A05_colour_room.py -- [--render 1]
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import z2_make_common as C  # noqa: E402

NAME = 'Z2_A05_colour_room'
W, H, D = 3.3, 3.2, 4.3
CORNICE = 2.9                  # the walls' top; the cornice and capstones above
DOOR_W, DOOR_H = 1.6, 2.4


def main():
    opt = C.args()
    C.reset()
    k = C.kit(HERE, NAME, dark_wood=True)
    s = C.sheet_kit(HERE)
    p = C.Parts()
    wall, base = s['wall'], s['wallbase']
    iron, gold, wood = k['iron'], k['gold'], k['wood']
    plinth = s['tiles']['wallbase'][1]          # one plinth course, the tile's own height
    hx, hy = W / 2 - 0.1, D / 2 - 0.1           # the wall faces sit inside the cornice's overhang
    # the plinth course (a little proud) and the ashlar walls over it
    p.box(base, (0.0, 0.0, plinth / 2), (2 * hx + 0.06, 2 * hy + 0.06, plinth), bevel=0.03)
    p.box(wall, (0.0, 0.0, (plinth + CORNICE) / 2), (2 * hx, 2 * hy, CORNICE - plinth), bevel=0.02)
    # the door on the south face: the plank leaf (its top following the arch), jamb stones and the arch round it
    fy = -hy
    r = DOOR_W / 2
    spring = DOOR_H - r
    n = 6
    pw = DOOR_W / n
    for i in range(n):
        x = -r + (i + 0.5) * pw
        top = spring + math.sqrt(max(0.0, r * r - x * x)) - 0.02
        p.box(wood, (x, fy - 0.04, top / 2), (pw - 0.015, 0.06, top), bevel=0.01)
    for sx in (-1, 1):
        for z0, z1 in ((0.0, plinth), (plinth, 1.4), (1.4, spring)):
            p.box(base, (sx * (r + 0.12), fy - 0.06, (z0 + z1) / 2), (0.26, 0.14, z1 - z0 - 0.02), bevel=0.03)
        p.box(base, (sx * (r + 0.14), fy - 0.08, spring + 0.06), (0.34, 0.18, 0.14), bevel=0.025)   # impost
    p.arch_voussoirs(base, 0.0, fy - 0.06, spring, r, 0.22, 0.14, n=5)
    for sx in (-1, 1):
        for z in (0.45, 1.6):
            p.box(iron, (sx * (r - 0.06), fy - 0.08, z), (0.07, 0.02, 0.36), bevel=0.005)
            for dz in (-0.11, 0.0, 0.11):
                p.rivet(iron, (sx * (r - 0.06), fy - 0.09, z + dz), (0, -1, 0), 0.014)
    # the gold plate over the door
    p.box(gold, (0.0, fy - 0.03, 2.76), (1.0, 0.05, 0.26), bevel=0.015)
    # the cornice: a moulding band and the capstones, overhanging
    p.box(base, (0.0, 0.0, CORNICE + 0.06), (2 * hx + 0.1, 2 * hy + 0.1, 0.12), bevel=0.03)
    cap0 = CORNICE + 0.12
    nx, ny = 3, 4
    for i in range(nx):
        for j in range(ny):
            cx = -W / 2 + (i + 0.5) * W / nx
            cy = -D / 2 + (j + 0.5) * D / ny
            p.box(base, (cx, cy, (cap0 + H) / 2), (W / nx - 0.025, D / ny - 0.025, H - cap0), bevel=0.04)
    ob = p.build(NAME)
    C.finish(ob, HERE, NAME, opt, view=(0.75, -1.0, 0.5))


main()

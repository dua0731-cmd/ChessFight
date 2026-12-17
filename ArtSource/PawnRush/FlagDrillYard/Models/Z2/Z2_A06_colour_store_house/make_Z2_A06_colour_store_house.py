"""Z2_A06 colour store house, made by hand in Blender (no AI 3D; peer request 12-12, user "간단한 건 블렌더 복잡한건 3d로").

Like the picture Z2_A06_colour_store_house.png: a low gatehouse of cream stone blocks with merlons along its front and
back, a round-arched opening with one plank door leaf swung inward (gold ring, iron hinges), dark inside, a riveted gold
plate over the arch. Size from the C# (FlagDrillYardBuilder.cs WestGallery()): 8.0 (x) x 4.0 (depth) over the walk, its
collider 3.0 high over the walk (GalSY + 3); the door 2.6 x 2.6 in the face toward the walk (north; z2_rules.py turns it
yaw 180). The walls are 3.2 high and the merlons stand 0.45 over that (art above the collider, as the stables' merlons),
the plate 1.0 x 0.34 between the arch and the parapet (the C#'s 1.2 x 0.8 at 2.9 would cover the arch). Origin at the
bottom centre (the walk's level), the door toward -y. "fit": "none" (made at its real size; its merlons are not squeezed
into the 3.0 collider).

Rebuilt 12-12 (the 3D run failed - no model; user "깨진 z2 군기실은 벽 텍스쳐로 해서 블렌더로 작업해", the same way as
A05): the walls wear zone 1's sheet wall (z2_make_common.sheet_kit: 'wallbase' for the plinth course, jambs, arch,
coping and merlons, 'wall' for the ashlar courses) instead of separate painted blocks. The dark recess, the open plank
leaf with its gold ring and iron straps, and the plate stay as they were.

  blender -b --factory-startup --python make_Z2_A06_colour_store_house.py -- [--render 1]
"""
import math
import os
import sys

from mathutils import Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import z2_make_common as C  # noqa: E402

NAME = 'Z2_A06_colour_store_house'
W, D = 8.0, 4.0
WALL_H, MERLON_H = 3.2, 0.45
DOOR = 2.6
BLOCK = 0.1                    # how far the jambs and the arch ring stand out


def main():
    opt = C.args()
    C.reset()
    k = C.kit(HERE, NAME, dark_wood=True)
    s = C.sheet_kit(HERE)
    p = C.Parts()
    wall, base = s['wall'], s['wallbase']
    iron, gold, wood, shadow = k['iron'], k['gold'], k['wood'], k['shadow']
    plinth = s['tiles']['wallbase'][1]          # one plinth course, the tile's own height

    def piece(x0, x1, y0, y1, z0, z1):
        """A block of the walls: the plinth course below `plinth` (a little proud), the ashlar above."""
        if z0 < plinth:
            p.box(base, ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + plinth) / 2), (x1 - x0 + 0.04, y1 - y0 + 0.04, plinth - z0), bevel=0.02)
        za = max(z0, plinth)
        p.box(wall, ((x0 + x1) / 2, (y0 + y1) / 2, (za + z1) / 2), (x1 - x0, y1 - y0, z1 - za), bevel=0.01)
    hx, hy = W / 2, D / 2
    r = DOOR / 2
    spring = DOOR - r
    # the walls, open where the doorway and its recess go: west and east of it, behind it, and over the recess
    rec = 1.9                  # behind the recess's back wall (fy + 0.22 + 1.6, 0.06 thick)
    piece(-hx, -r - 0.06, -hy, hy, 0.0, WALL_H)
    piece(r + 0.06, hx, -hy, hy, 0.0, WALL_H)
    piece(-r - 0.06, r + 0.06, -hy + rec, hy, 0.0, WALL_H)
    piece(-r - 0.06, r + 0.06, -hy + 0.1, -hy + rec, spring + 1.43, WALL_H)
    # the spandrels over the arch, in thin strips whose feet follow the arch (the voussoirs hide the steps)
    m = 24
    for i in range(m):
        xa, xb = -r - 0.06 + i * (2 * r + 0.12) / m, -r - 0.06 + (i + 1) * (2 * r + 0.12) / m
        xm = (xa + xb) / 2
        foot = spring + math.sqrt(max(0.0, r * r - xm * xm)) if abs(xm) < r else spring
        p.box(wall, (xm, -hy + 0.05, (foot + WALL_H) / 2), (xb - xa + 0.002, 0.1, WALL_H - foot))
    fy = -hy
    # the dark inside: a hollow recess behind the opening (back wall, sides, ceiling; the colours go down from here)
    depth, top = 1.6, spring + 1.4
    y0 = fy + 0.22             # behind the face and the spandrels
    p.box(shadow, (0.0, y0 + depth, top / 2), (DOOR + 0.1, 0.06, top))
    for sx in (-1, 1):
        p.box(shadow, (sx * (r + 0.03), y0 + depth / 2, top / 2), (0.06, depth, top))
    p.box(shadow, (0.0, y0 + depth / 2, top), (DOOR + 0.1, depth, 0.06))
    p.box(shadow, (0.0, fy + depth / 2, 0.01), (DOOR + 0.1, depth + 0.4, 0.02))
    # jambs, imposts, the arch ring and the stones round it
    for sx in (-1, 1):
        for i, (z0, z1) in enumerate(((0.0, 0.5), (0.5, 1.0), (1.0, spring))):
            p.box(base, (sx * (r + 0.12), fy - 0.02, (z0 + z1) / 2), (0.26, BLOCK + 0.1, z1 - z0 - 0.02), bevel=0.035)
        p.box(base, (sx * (r + 0.15), fy - 0.04, spring + 0.07), (0.36, BLOCK + 0.14, 0.16), bevel=0.03)
    p.arch_voussoirs(base, 0.0, fy - 0.02, spring, r, 0.24, BLOCK + 0.12, n=7)
    # one plank leaf swung in 65 degrees about the east jamb, a gold ring, iron hinges
    leaf_w, leaf_h = DOOR / 2 - 0.04, spring + 0.85
    ang = math.radians(65)
    turn = Matrix.Rotation(-ang, 3, 'Z')
    hx0, hy0 = r - 0.05, fy + 0.3

    def on_leaf(d):          # a point d metres from the hinge along the open leaf
        return hx0 - d * math.cos(ang), hy0 + d * math.sin(ang)
    n = 4
    for i in range(n):
        cx, cy = on_leaf((i + 0.5) * leaf_w / n)
        p.box(wood, (cx, cy, leaf_h / 2), (leaf_w / n - 0.015, 0.07, leaf_h), rot=turn, bevel=0.01)
    for z in (0.5, leaf_h - 0.5):
        cx, cy = on_leaf(leaf_w * 0.3)
        p.box(iron, (cx - 0.03 * math.sin(ang), cy - 0.03 * math.cos(ang), z), (leaf_w * 0.6, 0.03, 0.09), rot=turn, bevel=0.005)
    cx, cy = on_leaf(leaf_w * 0.75)
    p.cyl(gold, (cx - 0.05 * math.sin(ang), cy - 0.05 * math.cos(ang), 1.2), 0.07, 0.03, axis='z', seg=16)
    # the plate over the arch, riveted
    p.plate(gold, gold, (0.0, fy - 0.03, DOOR + 0.42), (1.0, 0.04, 0.32), (0, -1, 0), rivets=2, r=0.02)
    # a coping course and the merlons along front and back
    p.box(base, (0.0, 0.0, WALL_H + 0.05), (W + 0.06, D + 0.06, 0.1), bevel=0.03)
    for sy in (-1, 1):
        for i in range(5):
            x = -hx + 0.45 + i * (W - 0.9) / 4
            p.box(base, (x, sy * (hy - 0.27), WALL_H + 0.1 + MERLON_H / 2), (0.75, 0.55, MERLON_H), bevel=0.06)
    ob = p.build(NAME)
    C.finish(ob, HERE, NAME, opt, view=(0.6, -1.0, 0.45), note='(walls 3.2 + merlons; collider 3.0)')


main()

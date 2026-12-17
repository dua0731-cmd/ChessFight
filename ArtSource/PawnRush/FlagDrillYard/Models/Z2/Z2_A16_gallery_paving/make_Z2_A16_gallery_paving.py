"""Z2_A16 gallery paving, made by hand in Blender (R1080 12-13, the user "남은 모델링 작업 이어가" - "구조적 모델링"): the
west gallery's walk, its south end and the ramp up to it from the tower were plain grey slopes ("FDY west gallery walk",
"... walk south end", "FDY ramp up to the west gallery", FlagDrillYardBuilder.WestGallery / NetTower).

One 2 m bay of the walk as concept FD_C2 draws the galleries' tops: big pale flagstones of the zone's three stone shades
(about 0.95 m, four across each metre-wide course... two courses along the bay, joints offset), and down each side a
skirt of zone 1's sheet wall over the walk's 1 m deep edge (it showed as a grey band under the parapet). Made 7.6 m wide
(the walk: x -25.8 .. -18.2); the ramp from the tower (4.4 m wide, 2.5 long) takes it squeezed across.

Origin: the walk's top at the bay's middle; x along the walk (FlagDrillYardDressing.Z2Run lays and tilts the bays up its
slope), y across; the walked top 1 cm over the origin, the skirts 6 mm outside the walk's sides.

  blender -b --factory-startup --python make_Z2_A16_gallery_paving.py -- [--render 1]
"""
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import z2_make_common as C  # noqa: E402
import z2_floor as F  # noqa: E402

NAME = 'Z2_A16_gallery_paving'
L, W = 2.0, 7.6
SKIRT = 1.06            # the walk is 1 m deep under its top


def main():
    opt = C.args()
    C.reset()
    k = F.kit(HERE, NAME, stone=True, skirt=True)
    p = C.Parts()
    rnd = random.Random(4)
    top, half_w = F.TOP, W / 2 + F.OUT
    # the mortar bed under the flags (shows in the joints)
    p.box(k['stone'][1], (0.0, 0.0, top - 0.06), (L, 2 * half_w, 0.04))
    # two courses along the bay, eight flags across each, the second course's joints offset by half a flag
    across = 8
    fw = 2 * half_w / across
    for c in range(2):
        x = -L / 2 + (c + 0.5) * L / 2
        off = 0.0 if c == 0 else fw / 2
        edges = [-half_w] + [-half_w + off + fw * i for i in range(1, across + (1 if off else 0))] + [half_w]
        edges = sorted(set(e for e in edges if -half_w <= e <= half_w))
        for ya, yb in zip(edges[:-1], edges[1:]):
            if yb - ya < 0.05:
                continue
            p.box(k['stone'][rnd.randrange(3)], (x, (ya + yb) / 2, top - 0.03 - rnd.uniform(0, 0.004)),
                  (L / 2 - 0.02, yb - ya - 0.02, 0.06), bevel=0.012)
    # the skirts over the walk's sides: zone 1's sheet wall, a coping lip at the top
    for s in (-1, 1):
        p.box(k['wall'], (0.0, s * (half_w - 0.02), top - SKIRT / 2), (L, 0.04, SKIRT))
    ob = p.build(NAME)
    C.finish(ob, HERE, NAME, opt, view=(0.5, -1.0, 0.6))


main()

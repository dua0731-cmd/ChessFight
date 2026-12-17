"""Z2_A19 one bay of the west gallery's arcade, made by hand in Blender (R1080 12-13, the user "시트 요청해" then "직접
블렌더에서 만들어"; second make the same evening after the user saw it in Unity: "여기 벽을 실제 시트처럼 퀄리티를 훨씬
높여줘" - sheet Z2_S2's arch bay, piece by piece, at the gallery's size).

The builder's gallery ("FDY west gallery", FlagDrillYardBuilder.WestGallery) is a solid block x -26 .. -18, z 48 .. 94,
0 .. 9 that stays as it is (its collider, its stone); this dresses its east face in ten 4.6 m bays. As the sheet:
  - a plinth course of big blocks under a proud cap (0 .. 0.86),
  - a half pilaster at each side (two bays' halves make one pier) standing 10 cm proud of the wall, a capital breaking
    forward under the string course,
  - a tall round-headed arch 2.2 wide, 5.1 high: a dark recess 22 cm deep behind the wall face (not an opening: the block
    is behind it), lined by jamb stones of alternating width, impost blocks at the springing, nine wedge stones round its
    head and a big keystone,
  - a moulded string course at 7 m, a field of courses above it, corbels and a cornice of big blocks to 9.05 (under the
    walk's stone skirt),
  - a warm mortar bed behind it all that shows in the joints; stones of five sandstone shades with round edges (z2_stone).
Big stones as the sheet's (the user on the second make: "지금 너무 잘게 나눠져 있어"): about ten rows from the ground to
the top, blocks 0.9 .. 1.25 m high and 1.2 .. 1.8 m long, one stone per course beside the arch.
Nothing stands more than 0.52 m off its back (the model has no collider); FlagDrillYardDressing.Z2 stands it 8.5 cm off
the gallery's face (the grey block stays: its collider and the D1 check's 8 cm), and squeezes its depth over the safety net.

Origin: the wall face at the bay's middle, on the ground; x along the wall, front toward -y (FlagDrillYardDressing.Z2
places the east face's bays at yaw 270 - east).

  blender -b --factory-startup --python make_Z2_A19_arcade_bay.py -- [--render 1]
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import z2_make_common as C  # noqa: E402
import z2_stone as K  # noqa: E402

NAME = 'Z2_A19_arcade_bay'
HW = 2.3                    # half the bay
PIL = 0.42                  # a half pilaster's width (the pier is 0.84)
FX = HW - PIL               # the field between the pilasters: -FX .. FX
R, RING, SPRING = 1.1, 0.42, 4.9
PLINTH, CAP = 0.9, 1.05     # the plinth course's top, its cap's top
IMPOST0, IMPOST1 = 4.75, 5.0
STRING0, STRING1 = 6.9, 7.4
CORBEL, CORNICE, TOP = 8.2, 8.65, 9.05
# depths out of the back plane
D_BED, D_WALL, D_JAMB, D_RING, D_KEY, D_PIL = 0.08, 0.30, 0.33, 0.37, 0.42, 0.40
D_PLINTH, D_CAP, D_IMPOST, D_STRING, D_CORBEL, D_CORNICE = 0.43, 0.46, 0.40, 0.47, 0.47, 0.52


def courses(z0, z1, n):
    h = (z1 - z0) / n
    return [(z0 + i * h, z0 + (i + 1) * h) for i in range(n)]


def main():
    opt = C.args()
    C.reset()
    k = K.kit(HERE, NAME)
    p = C.Parts()
    m = K.Mason(p, k, seed=19)
    Y0 = K.Y0
    K.backing(p, k, -HW, HW, 0.0, TOP - 0.02)

    # the recess: a dark back just over the mortar bed, the arch's shape (the half disc a little behind the upright)
    p.box(k['shadow'], (0.0, Y0 - D_BED - 0.01, (CAP + SPRING) / 2), (2 * R + 0.06, 0.02, SPRING - CAP))
    p.cyl(k['shadow'], (0.0, Y0 - D_BED - 0.005, SPRING), R + 0.03, 0.02, axis='y', seg=32)

    # plinth and its cap, the whole width (the arch stands on it)
    m.course(-HW, HW, 0.0, PLINTH, D_BED, D_PLINTH, mean=1.6, first=0.7)
    m.course(-HW, HW, PLINTH, CAP, D_BED, D_CAP, mean=1.8, first=0.45)

    # below the springing, four courses: each side one stone from the opening to the bay's edge, stepping out where the
    # half pilaster stands (the pier between two arches is then two stones a course, as the sheet's)
    for z0, z1 in courses(CAP, IMPOST0, 4):
        for s in (-1, 1):
            m.stepped(s * R, s * FX, s * HW, z0, z1, D_BED, D_JAMB, D_PIL)
    # impost blocks at the springing, the pilasters beside them
    for s in (-1, 1):
        m.stepped(s * (R - 0.07), s * FX, s * HW, IMPOST0, IMPOST1, D_BED, D_IMPOST, D_PIL)

    # above the springing to the string course, two courses: the field cut round the arch's opening (the wedge stones
    # stand in front of the rest)
    def outside(za):
        def keep(xa, xb):
            dz = za - SPRING
            if dz >= R:
                return [(xa, xb)]
            c = math.sqrt(R * R - dz * dz)
            return [(a, b) for a, b in ((xa, min(xb, -c)), (max(xa, c), xb)) if b > a]
        return keep
    for i, (z0, z1) in enumerate(courses(IMPOST1, STRING0, 2)):
        keep = outside(z0)
        c = keep(-FX, FX)
        if len(c) == 2:                         # beside the arch's head: stepped stones out to the bay's edge
            for s, (a, b) in zip((-1, 1), c):
                m.stepped(b if s < 0 else a, s * FX, s * HW, z0, z1, D_BED, D_WALL, D_PIL)
        else:
            m.course(-FX, FX, z0, z1, D_BED, D_WALL, mean=1.5, first=0.62 if i % 2 else 1.0, keep=keep)
            for s in (-1, 1):
                m.stone(*sorted((s * HW, s * FX)), z0, z1, D_BED, D_PIL)
    # seven wedge stones round the head, the keystone bigger and prouder
    n = 7
    for i in range(n):
        a0, a1 = math.pi * i / n, math.pi * (i + 1) / n
        am = (a0 + a1) / 2
        key = i == n // 2
        w = RING + (0.18 if key else 0.0)
        rc = R + w / 2
        chord = 2 * rc * math.tan((a1 - a0) / 2) * (1.1 if key else 1.0) - K.GAP
        d1 = D_KEY if key else D_RING
        rot = C.Matrix.Rotation(-(am - math.pi / 2), 3, 'Y')
        p.box(m.shade(), (rc * math.cos(am), Y0 - (D_BED + d1) / 2, SPRING + rc * math.sin(am)), (chord, d1 - D_BED, w - 0.02),
              bevel=K.BEVEL + 0.01, rot=rot)

    # the string course (one band of long blocks), the field above (one course), corbels, the cornice
    m.course(-HW, HW, STRING0, STRING1, D_BED, D_STRING, mean=1.7, first=0.5)
    m.course(-FX + 0.5, FX - 0.5, STRING1, CORNICE, D_BED, D_WALL, mean=1.4, first=0.6)
    for s in (-1, 1):
        m.stepped(s * (FX - 0.5), s * FX, s * HW, STRING1, CORNICE, D_BED, D_WALL, D_PIL)
    for x in (-1.15, 0.0, 1.15):
        m.stone(x - 0.18, x + 0.18, CORBEL, CORBEL + 0.12, D_BED, D_CORBEL - 0.08, gap=0.0)
        m.stone(x - 0.26, x + 0.26, CORBEL + 0.12, CORNICE, D_BED, D_CORBEL, gap=0.0)
    m.course(-HW, HW, CORNICE, TOP, D_BED, D_CORNICE, mean=1.8, first=0.6)

    ob = p.build(NAME)
    K.soft(ob)
    C.finish(ob, HERE, NAME, opt, view=(0.5, -1.0, 0.3))


main()

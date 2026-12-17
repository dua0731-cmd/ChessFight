"""R1095 B08: the rail beside each ladder hole (KnightStablesBuilder.WestWing 'KS ladder hole rail', 0.8 x 1.0 x 0.1, a
slate block that stops a fall into the hole): two posts, a hand rail, a middle rail and a kick board in honey wood, the
block 1.5 cm inside (R10). Own frame: bottom centre, X along the rail; placed at the four holes.

    blender -b --factory-startup --python b08_ladder_hole_rail.py [-- --export 1 --preview 1]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import r1095_common as K  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

ASSET = 'Z1_B08_ladder_hole_rail'
C, T, P = K.C, K.T, K.PROUD
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))


def build():
    M = K.Mesh(ASSET, seed=108)
    L, H, t = C.LadderX - C.WalkX0, 1.0, .1 + 2 * P
    W = 'z1_simple_wood'
    for s in (-1, 1):
        M.obox(W, Vector((s * (L * .5 - .06 + P), 0, (H + P) * .5 - P * .5)), (X, Y, Z), (.12 + 2 * P, t + .02, H + 2 * P), bevel=.015, ulong=2)
    M.obox(W, Vector((0, 0, H + P - .06)), (X, Y, Z), (L + 2 * P + .04, t + .03, .12), bevel=.015, ulong=0)
    M.obox(W, Vector((0, 0, .55)), (X, Y, Z), (L + 2 * P, t, .1), bevel=.012, ulong=0)
    M.obox(W, Vector((0, 0, .09)), (X, Y, Z), (L + 2 * P, t, .2), bevel=.012, ulong=0)
    M.obox(W, Vector((0, 0, .31)), (X, Y, Z), (L + 2 * P, t * .6, .06), bevel=.01, ulong=0)
    M.obox(W, Vector((0, 0, .78)), (X, Y, Z), (L + 2 * P, t * .6, .06), bevel=.01, ulong=0)
    places = []
    for h in T.HatchZ:
        hole1 = h + T.HatchL * .5 + C.LadderHole
        places.append(Matrix.Translation(K.v((C.WalkX0 + C.LadderX) * .5, C.LoftY, hole1 + .05)))
    return [(ASSET, M.finish(), places)]


if __name__ == '__main__':
    import r1095_build
    r1095_build.run([build])

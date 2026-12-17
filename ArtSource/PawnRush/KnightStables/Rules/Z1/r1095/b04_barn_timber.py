"""R1095 B04: the west wing barn's timber (KnightStablesBuilder.WingBarn: ridge beam, wall plates, wall posts, rafters,
struts, tie beams, king posts, loft posts, the yard front's posts, the gallery beams) in honey wood, each 1.5 cm proud
of its grey-box piece (KSX_2). The yard front's braces are A13's. One mesh in the section's frame, placed once.

    blender -b --factory-startup --python b04_barn_timber.py [-- --export 1 --preview 1]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import r1095_common as K  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

ASSET = 'Z1_B04_barn_timber'
C, P = K.C, K.PROUD


def build():
    M = K.Mesh(ASSET, seed=104)
    W = 'z1_simple_wood'
    mid, half = (C.WestX0 + C.WestX1) * .5, (C.WestX1 - C.WestX0) * .5
    k = (C.WingRidge - C.WingEave) / half

    def at(x):
        return C.WingRidge - k * abs(x - mid)
    rt = C.WingRoofT * 1.1
    plate = at(C.WestX0 + C.Wall * .5) - C.WingRoofT * 1.15 - .15
    z0, z1 = C.WingZ0, C.WingZ1

    def piece(cx, cy, cz, sx, sy, sz):
        M.cbox(W, cx - sx * .5, cx + sx * .5, cy - sy * .5, cy + sy * .5, cz - sz * .5, cz + sz * .5, bevel=.03, proud=P)
    zm, length = (z0 + z1) * .5, z1 - z0
    piece(mid, C.WingRidge - rt - .18, zm, .3, .3, length)
    for s in (-1, 1):
        wx = mid + s * (half - C.Wall * .5)
        piece(wx, plate, zm, .32, .3, length)
        for z in C.WingTrussZ:
            piece(wx, (C.WingTop + plate - .15) * .5, z, .3, plate - .15 - C.WingTop, .3)
            M.slab(W, (wx, plate + .15, z), (mid, C.WingRidge - rt - .3, z), .2, .22, bevel=.02, proud=P)
            M.slab(W, (mid + s * .12, plate + .2, z), (mid + s * 2.4, at(mid + s * 2.4) - rt - .25, z), .16, .16, bevel=.02, proud=P)
    for z in C.WingTrussZ:
        piece(mid, plate, z, 2 * half, .3, .26)
        piece(mid, (plate + C.WingRidge - rt - .3) * .5, z, .26, C.WingRidge - rt - .3 - plate, .26)
        if C.StackZ0 < z < C.WingZ1 - C.Wall:
            piece(C.WalkX0 - .05, (C.LoftY + plate) * .5, z, .28, plate - C.LoftY, .28)
            if z < C.DoorZ0 or z > C.DoorZ1:
                piece(C.WalkX1 + .05, (C.LoftY + plate) * .5, z, .28, plate - C.LoftY, .28)
        if z < C.DoorZ0 or z > C.DoorZ1:
            piece(C.WestX1 + .12, C.WingTop * .5, z, .32, C.WingTop, .32)
            # KSX_2's iron plates and bolts on the front posts: at the gallery beam and under the eave (second pass).
            face = C.WestX1 + .12 + .16 + P + K.CHUNK
            for y in (C.LoftY - .2, C.WingTop - .45):
                K.iron_plate(M, K.v(face, y, z), Vector((1, 0, 0)), Vector((0, 0, 1)), size=.24, bolts=2)
    piece(C.WestX1 + .14, C.LoftY - .2, (z0 + C.DoorZ0) * .5, .36, .4, C.DoorZ0 - z0)
    piece(C.WestX1 + .14, C.LoftY - .2, (C.DoorZ1 + z1) * .5, .36, .4, z1 - C.DoorZ1)
    return [(ASSET, M.finish(), [Matrix()])]


if __name__ == '__main__':
    import r1095_build
    r1095_build.run([build])

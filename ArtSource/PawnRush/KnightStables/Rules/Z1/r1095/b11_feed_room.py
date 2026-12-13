"""R1095 B11: the feed room and east stalls' mass at the aisle's east end (KnightStablesBuilder.SouthBar 'KS feed room and
the east stalls', x 3.5 - 39.5, z 4.5 - 17.5, 7 m, a slate block) in the walls' cream ashlar, sides and top laid in world
metres like ChessFight/WorldTiled (KSX_0: a stone mass with a paved top; KSX_1: the stone end wall). 2 cm proud; slices
inside (never seen) so KnightStablesDressing's cover test finds surface near every point. One mesh, placed once.

    blender -b --factory-startup --python b11_feed_room.py [-- --export 1 --preview 1]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import r1095_common as K  # noqa: E402
from mathutils import Matrix  # noqa: E402

ASSET = 'Z1_B11_feed_room'
C = K.C


def build():
    M = K.Mesh(ASSET, seed=111)
    A = 'z1_r1095_ashlar'
    x0, x1, y0, y1 = C.AisleEndX, C.BarX1 - C.Wall, 0.0, C.BarEave
    z0, z1 = C.BarZ0 + C.Wall, C.BarZ1 - C.Wall
    d = .02
    M.cbox(A, x0, x1, y0, y1, z0, z1, bevel=.0, proud=d, world=True)
    # A coping of cream stone round the top's edge (KSX_0), 0.35 wide, 6 cm proud of the top.
    S = 'z1_simple_stone'
    top = y1 + d
    for a in ((x0 - d, x1 + d, z0 - d, z0 + .45), (x0 - d, x1 + d, z1 - .45, z1 + d), (x0 - d, x0 + .45, z0 - d, z1 + d)):
        # second pass: a chunkier coping, 14 cm thick, 7 cm over the faces, rounder
        M.cbox(S, a[0] - .07, a[1], top - .04, top + .10, a[2] - .07 if a[2] < z0 else a[2], a[3] + .07 if a[3] > z1 else a[3],
               bevel=.04)
    # The inside slices: across x every 4 m, one across z, one across y.
    x = x0 + 4.0
    while x < x1 - .5:
        M.quad(A, [(x, y0, z0), (x, y1, z0), (x, y1, z1), (x, y0, z1)])
        x += 4.0
    zm, ym = (z0 + z1) * .5, (y0 + y1) * .5
    M.quad(A, [(x0, y0, zm), (x1, y0, zm), (x1, y1, zm), (x0, y1, zm)])
    M.quad(A, [(x0, ym, z0), (x1, ym, z0), (x1, ym, z1), (x0, ym, z1)])
    return [(ASSET, M.finish(), [Matrix()])]


if __name__ == '__main__':
    import r1095_build
    r1095_build.run([build])

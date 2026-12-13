"""R1095 B13 (12-13, the user: "건초 모델링도 사실적으로 다시 모델링 해줘"): A01, the hay stair's bale, modelled again
in Blender as KSX_2's bales (K.straw_bale: rounded, bulging, cut ends, loose straws) in place of R1090's generated
mesh (flat-faced, brown bands). Same name, size and pivot as R1090's (1.5 long on x, 0.9 deep, 0.55 high, the pivot
at the bottom's middle), so its 282 places in ks_Z1.json (the stair's columns, the landing's top, the loose columns
HayPiles moves) stay as they are: the build returns no places (None) and r1095_build leaves A01's entries alone.

    blender -b --factory-startup --python b13_hay_bale.py [-- --export 1]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import r1095_common as K  # noqa: E402
from mathutils import Vector  # noqa: E402

ASSET = 'Z1_A01_hay_bale'
L, D, H = 1.5, .9, .55          # z1_dims.BALE_L, T.BaleD, T.BaleH


def build():
    M = K.Mesh(ASSET, seed=113)
    K.straw_bale(M, Vector((0, 0, H * .5)), (Vector((1, 0, 0)), Vector((0, 0, 1)), Vector((0, -1, 0))),
                 (L - .03, H - .02, D - .04), R=.08, bulge=.03, strands=40, detail=2)
    return [(ASSET, M.finish(), None)]


if __name__ == '__main__':
    import r1095_build
    r1095_build.run([build])

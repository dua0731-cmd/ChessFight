"""Royal kitchen K2 (R1097, 2026-12-17; the user, a picture of the range's south-west corner: "여기 벽이 없어"): the range's
south face under the front strip, x 34 .. 38.3 (Unity), from the floor up to the iron band under the hob.

rk_k2_range.py range_body() laid the south face's stone blocks and its iron band only from the burners' guard
(x 38.3) east, so under the strip's south end (its stone blocks and iron cap, x 34 .. 38.3, over the hob) the range was
open: from the cooks' floor you looked into the model's hollow inside (the grey box's mass under it is covered by the
dressing). The range's blends are gone (only .blend1 backups), so this patch is its own small model,
RK_K2_RangeSouthEnd (no far level: a few thousand triangles), hung by RoyalKitchenDressing.K2 next to RK_K2_Range:
  - the same stone blocks as the rest of that face (K.masonry "RK_Stone", depth .08, chamfer .07, seed 22), the tile
    shifted so its units meet the face's at x 38.3;
  - the same iron band under the hob's top (0.55 m) with brass rivets every metre, ending where that face's band
    begins (x 38.22), so nothing lies on top of anything.
If the range is ever built again from rk_k2_range.py, start its south masonry and band at PX1 there and drop this model
(and its hang).
Run: blender -b --factory-startup --python rk_k2_range_south_end.py
"""
import os, sys
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rk_kit   # noqa: E402
import rk_k2_common as K   # noqa: E402

COL = "RK K2 range south end"
MODEL = "RK_K2_RangeSouthEnd"
X0, X1 = K.PitX1, K.StripX1 + .3        # the strip's width, the range's west face .. the burners' guard
Y0 = K.HobZ0                            # the range's south face (Blender y = Unity z)
TOP = K.HobY
BAND_END = X1 - .08                     # where rk_k2_range.py's south band starts (its size runs .08 past its ends)


def build(col):
    m = K.Mesh()
    K.masonry(m, (X0, Y0, 0), (1, 0, 0), (0, 0, 1), X1 - X0, TOP - .55, "RK_Stone", "stone", depth=.08, chamfer=.07,
              seed=22, off=(-(X1 - X0), 0.0))
    a, b = X0 - .08, BAND_END
    m.box((b - a, .2, .55), ((a + b) * .5, Y0 - .08, TOP - .275), "iron", bevel=.04, segs=1)
    n = 4
    for i in range(n):
        x = X0 + (X1 - X0) * ((i + .5) / n)
        m.rivet((x, Y0 - .19, TOP - .275), Vector((0, -1, 0)), r=.06, segs=6, slot="brass")
    return m.obj("RK range body south end", col)


def stone_cells():
    """The stone tile's units (K.cells reads the albedo from the library folder; its pictures now live only in
    Assets/Art/RoyalKitchen/Textures): read them from there once, so K.masonry finds them cached."""
    keep = rk_kit.LIB
    rk_kit.LIB = os.path.normpath(os.path.join(HERE, "..", "..", "..", "Assets", "Art", "RoyalKitchen", "Textures"))
    try:
        K.cells("RK_Stone")
    finally:
        rk_kit.LIB = keep


def main():
    K.reset()
    stone_cells()
    col = K.coll(COL)
    ob = build(col)
    K.log("range south end", [ob])
    out = rk_kit.export(COL, MODEL, "K2", lod=False)
    print("[rk_k2_range_south_end] wrote", out)


if __name__ == "__main__":
    main()

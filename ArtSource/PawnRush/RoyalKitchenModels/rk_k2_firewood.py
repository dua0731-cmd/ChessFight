"""Royal kitchen K2 (rk-mid, R1097, 2026-12-13): the firewood stack - eight 0.55 m steps from the front strip up to
the mantel's landing (A07's firewood stair), and the board wall on its east side.

    blender -b --factory-startup --python rk_k2_firewood.py -- [stills]

Target picture: stills/k2/ref/A07_firewood_stair (logs laid across the stair, round ends on its side); concept C's
C_firewood.

The grey box (RoyalKitchenBuilder.Hearth): step k (0 .. 7) x 34 .. 38, z 90 + 1.2 k .. + 1.2 (Unity), its top
7.4 + 0.55 (k + 1) (11.8 at the eighth, the mantel); the stack stands on the range (z < 96) and on the floor beyond
(z 96 .. 99.6). Its east side x 38 .. 38.5, 7.4 .. 13, z 90 .. 96 (not held: an upright board wall). Every step's
walking face stays the grey box's: two logs across each tread, their tops at the step's height.
Model frame: the kitchen's (Blender x, y, z = Unity x, z, y).
"""
import math, os, random, sys
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rk_k2_common as K   # noqa: E402

OUT_BLEND = os.path.join(HERE, "rk_k2_firewood.blend")
COL = "RK K2 firewood"
X0, X1 = K.PitX1, K.StripX1


def log(m, x0, x1, y, z, r, rnd):
    """A log along x: bark round, a bevelled rim at each end, the cut ends (the tile's grain, lighter by the rim)."""
    segs = 11
    # a slightly out-of-round section, the ends a little ragged
    prof = []
    L = x1 - x0
    rim = min(.06, r * .2)
    prof = [(0, 0), (r - rim, 0), (r - rim * .3, rim * .3), (r, rim), (r * 1.01, L * .5), (r, L - rim), (r - rim * .3, L - rim * .3),
            (r - rim, L), (0, L)]
    m.lathe(prof, (x0, y, z), "oak", axis="x", segs=segs, start=rnd.uniform(0, 30))


def stack(m, rnd):
    for k in range(K.WoodSteps):
        y0 = K.WoodZ0 + k * K.StepD
        top = K.HobY + (k + 1) * K.StepH
        for c in range(2):
            yc = y0 + K.StepD * (.25 + .5 * c)
            base = K.HobY if yc < K.HobZ1 else 0.0
            n = max(1, round((top - base) / K.StepH))
            h = (top - base) / n
            for i in range(n):
                r = h * .5 * rnd.uniform(1.0, 1.08)
                r = min(r, K.StepD * .26)
                zc = top - h * .5 - i * h
                if i == 0:
                    zc = top - r          # the walking log's top on the step
                a = X0 + rnd.uniform(-.12, .05)
                b = X1 + rnd.uniform(-.05, .12)
                log(m, a, b, yc + rnd.uniform(-.03, .03), zc + rnd.uniform(-.02, 0) * (i > 0), r, rnd)


def east_wall(m, rnd):
    """The stack's east side (x 38 .. 38.5, 7.4 .. 13, z 90 .. 96): upright boards, two iron straps (A01's door
    language), a cap."""
    y0, y1, z0, z1 = K.WoodZ0, K.HobZ1, K.HobY, K.MantleY + 1.2
    m.planks((K.StripX1 + .05, y0, z0), (0, 1, 0), (0, 0, 1), y1 - y0, z1 - z0, .4, width=.55, rnd=rnd, out=(1, 0, 0))
    for zz in (z0 + 1.2, z1 - 1.4):
        for x, s in ((K.StripX1, -1), (K.StripX1 + .5, 1)):
            m.box((.04, y1 - y0 - .2, .26), (x + s * .03, (y0 + y1) * .5, zz), "iron", bevel=.015, segs=1)
            y = y0 + .4
            while y < y1 - .2:
                m.rivet((x + s * .05, y, zz), (s, 0, 0), r=.05, segs=6)
                y += 1.0
    m.box((.7, y1 - y0 + .1, .2), (K.StripX1 + .25, (y0 + y1) * .5, z1 + .1), "oak", bevel=.05, segs=2)


def build(col, rnd):
    m = K.Mesh()
    stack(m, rnd)
    a = m.obj("RK firewood stack", col)
    m = K.Mesh()
    east_wall(m, rnd)
    b = m.obj("RK firewood stack's east side", col)
    return [a, b]


def stills(col):
    S = K.STILLS
    K.preview()
    K.render(os.path.join(S, "firewood_stair_render.png"), (36, 95, 9.4), -32, 24, 25, w=800, h=760)
    K.compare("A07_firewood_stair", os.path.join(S, "firewood_stair_render.png"), os.path.join(S, "firewood_stair_compare.png"))


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    K.reset()
    col = K.coll(COL)
    objs = build(col, random.Random(808))
    for o in objs:
        K.log(o.name, [o])
    if "stills" in argv:
        stills(col)
    K.save(OUT_BLEND)


if __name__ == "__main__":
    main()

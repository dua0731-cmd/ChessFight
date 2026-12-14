"""Royal clock tower Z2 (ct-lower, R1098): the oil store, the oiler's two ladders, the casks on its roof, the loft stair
up the west wall to the bell frame (18.5) and its head.

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python ct_z2_oilstore.py

Every face the builder walks or holds is kept: the store's mass x -16..-10, y 44..54, -1.5..13.5 (its roof walked at
13.5, flush: an oak deck inside a coping whose top is the roof's), the two held ladder faces x -10..-9.85 at y 52 / 53.4
(+-0.4) from the drums' north platform (10) to the roof, the loft stair's slope (its steps +-0.1 about it), its rail
line, the head deck x -16..-14.6, y 37.5..39 at 18.5 and its south rail. The oiler's spots (ladder 1's foot, the roof
by ladder 1) stay empty. The store's north and west faces are against the tower walls (ct-shell's): not dressed.
Writes ct_z2_oilstore.blend, stills/z2/oilstore_*.png.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ct_kit as k   # noqa: E402
import ct_z2_common as z   # noqa: E402
import ct_z2_ref as R   # noqa: E402
import ct_z2_ground as g   # noqa: E402
import ct_z2_stair as st   # noqa: E402
import ct_z2_props as pr   # noqa: E402
import bpy   # noqa: E402
from mathutils import Matrix, Vector   # noqa: E402

CAP = .55     # the coping's depth on the roof
WINDOWS, W0, W1 = (46.4, 49.0), 10.5, 12.3     # the barred slits on the east face: centres, sill top, lintel bottom


def store(m):
    x0, x1, y0, y1, zb, zt = R.X0, R.StoreX1, R.StoreZ0, R.Z1, R.SandY, R.LoftY
    g.core(m, x0, x1 - .005, y0 + .005, y1, zb, zt - .32)
    # the courses: a deep plinth course, then 0.6 m courses, on the east (x -10) and south (y 44) faces
    win = [(yc - .44, yc + .44) for yc in WINDOWS]
    z.ashlar(m, "y", y0, y1, zb, W0, x1, +1, 61, course_h=.6)
    z.ashlar(m, "y", y0, y1, W0, W1, x1, +1, 66, course_h=.6, skip=win)
    z.ashlar(m, "y", y0, y1, W1, zt - .32, x1, +1, 67, course_h=.6)
    z.ashlar(m, "x", x0, x1, zb, zt - .32, y0, -1, 62, course_h=.6)
    # a string course at the machine room's floor (7.5): a projecting band with a chamfered top
    z.box(m, x1 - .02, x1 + .1, y0 - .1, y1, R.MachineY - .25, R.MachineY, "stone", bev=.04, seg=2, uv="stone")
    z.box(m, x0, x1 + .1, y0 - .1, y0 + .02, R.MachineY - .25, R.MachineY, "stone", bev=.04, seg=2, uv="stone")
    # the coping round the roof's two open edges, flush with the roof (13.5), its lip 0.05 over the faces
    g.coping(m, "y", y0 + CAP, y1, x1, +1, zt, 63, depth=CAP, h=.32)
    g.coping(m, "x", x0, x1 + .05, y0, -1, zt, 64, depth=CAP, h=.32)
    # the roof: oak boards inside the coping
    st.deck(m, x0, x1 - CAP, y0 + CAP, y1, zt, .3, 65, plank_dir="y", rivets=False, under=False)
    # two barred slits on the east face over the platform (picture only: the mass stays solid behind them)
    for yc in WINDOWS:
        z.box(m, x1 - .02, x1 + .1, yc - .46, yc + .46, W0 - .18, W0, "stone", bev=.04, seg=2, uv="stone")
        z.box(m, x1 - .02, x1 + .1, yc - .52, yc + .52, W1, W1 + .24, "stone", bev=.05, seg=2, uv="stone")
        for s in (-1, 1):
            z.box(m, x1 - .02, x1 + .08, yc + s * .36 - .08, yc + s * .36 + .08, W0, W1, "stone", bev=.03, seg=2,
                  uv="stone")
        z.box(m, x1 - .004, x1 + .012, yc - .3, yc + .3, W0, W1, "walnut", bev=.01, seg=1, grain=(0, 0, 1))
        for dy in (-.14, 0, .14):
            z.cyl(m, (x1 + .01, yc + dy, W0), (x1 + .01, yc + dy, W1), .022, "iron", seg=8)
        for dz in (.5, 1.3):
            z.box(m, x1 - .015, x1 + .035, yc - .29, yc + .29, W0 + dz - .025, W0 + dz + .025, "iron", bev=.008, seg=1)


def ladder(m, yc):
    """The oiler's oak ladder flat on the store's east face (the held face x -10..-9.85, yc +-0.4): two stiles, round
    rungs where the builder's are, iron wall brackets, the stiles running on 0.5 over the roof with gold caps."""
    x0 = R.StoreX1
    h = R.LadderHalf
    top = R.LoftY + .5
    for s in (-1, 1):
        y = yc + s * (h - .045)
        z.box(m, x0 + .01, x0 + .14, y - .045, y + .045, R.DeckY, top, "wood", bev=.02, seg=2, grain=(0, 0, 1))
        z.box(m, x0 + .005, x0 + .155, y - .055, y + .055, top - .02, top + .06, "gold", bev=.02, seg=2)
        z.box(m, x0 + .005, x0 + .155, y - .055, y + .055, R.DeckY, R.DeckY + .1, "gold", bev=.02, seg=2)
        for zz in (11.0, 13.0):
            z.box(m, x0 - .01, x0 + .16, y - .06, y + .06, zz - .05, zz + .05, "iron", bev=.012, seg=1)
            z.dome(m, (x0 + .16, y, zz), (1, 0, 0), .02, .012, "iron", seg=6)
    zz = R.DeckY + .3
    while zz < R.LoftY:
        z.cyl(m, (x0 + R.Ladder + .03, yc - h + .09, zz), (x0 + R.Ladder + .03, yc + h - .09, zz), .03, "wood", seg=8)
        zz += .4


def cask(m, x, y):
    """The builder's oil cask (d 1, h 1.2, standing on the roof): oak staves, brass hoops, a brass tap facing east, a
    bung on top."""
    mx = Matrix.Translation((x, y, R.LoftY))
    pr.cask(m, mx, h=1.2, r=.5)
    z.cyl(m, (x + .44, y, R.LoftY + .3), (x + .6, y, R.LoftY + .3), .035, "brass", seg=10)
    z.cyl(m, (x + .58, y, R.LoftY + .3), (x + .58, y, R.LoftY + .22), .02, "brass", seg=8)
    z.ball(m, (x + .6, y, R.LoftY + .36), .035, "brass", seg=8)
    z.cyl(m, (x + .15, y - .1, R.LoftY + 1.2), (x + .15, y - .1, R.LoftY + 1.25), .06, "wood", seg=10)


def loft_stair(m):
    xc = (R.X0 + R.LoftStairX1) / 2
    foot, head = (xc, R.Z1, R.LoftY), (xc, R.LoftStairHeadZ, R.BeamY)
    st.flight(m, foot, head, R.LoftStairX1 - R.X0, 71, stone_end=-1)
    # the rail along the builder's line (from 1.5 up the flight to the bell frame's north face, 40.6)
    slope = lambda y: R.LoftY + (R.Z1 - y) / 3.0
    st.balustrade(m, (R.LoftStairX1 - .075, R.Z1 - 1.5, slope(R.Z1 - 1.5)), (R.LoftStairX1 - .075, 40.6, slope(40.6)),
                  posts=(True, True))
    # the flight's free part (south of the store, y 39..44) on corbels out of the west wall
    for y in (40.4, 42.7):
        st.corbel(m, R.X0, y, slope(y) - .5, (1, 0, 0), depth=.9)
    # the head: a deck at 18.5 on a corbel, its south rail
    st.deck(m, R.X0, R.LoftStairX1, R.LoftHeadZ0, R.LoftStairHeadZ, R.BeamY, .4, 72, plank_dir="x")
    st.corbel(m, R.X0, (R.LoftHeadZ0 + R.LoftStairHeadZ) / 2, R.BeamY - .4, (1, 0, 0), depth=.9)
    st.balustrade(m, (R.X0 + .08, R.LoftHeadZ0 + .075, R.BeamY), (R.LoftStairX1, R.LoftHeadZ0 + .075, R.BeamY),
                  posts=(True, True))


def build():
    col = z.collection("oil store")
    objs = []
    m = z.Mesh()
    store(m)
    objs.append(m.obj("Z2 oil store", col))
    for i, yc in enumerate(R.LadderZ):
        m = z.Mesh()
        ladder(m, yc)
        objs.append(m.obj("Z2 oiler's ladder %d" % (i + 1), col))
    m = z.Mesh()
    for y in (46.0, 48.5):
        cask(m, -11.2, y)
    objs.append(m.obj("Z2 oil casks", col))
    m = z.Mesh()
    loft_stair(m)
    objs.append(m.obj("Z2 loft stair", col))
    return objs


def stills(objs):
    k.preview_materials()
    out = lambda n: os.path.join(z.OUT, "oilstore_%s.png" % n)
    # from the south-east, high (the concept's view), and the ladders close from the east
    z.still(out("all"), Vector((-12.5, 46.5, 12.0)), 35, 24, 30, size=(1200, 1000))
    z.still(out("windows"), Vector((-10, 47.7, 11.4)), 80, 8, 7, size=(900, 700))
    z.still(out("ladders"), Vector((-10, 52.7, 11.8)), 75, 12, 9, size=(900, 900))
    z.still(out("loft_stair"), Vector((-15.3, 44, 16.5)), 60, 18, 17, size=(1000, 900))
    z.compare(os.path.join(z.REF, "A02_stair.png"), out("loft_stair"), out("loft_stair_compare"))
    z.compare(os.path.join(z.REF, "A02_rail.png"), out("ladders"), out("ladders_compare"))


if __name__ == "__main__":
    z.clear_scene()
    objs = build()
    z.report(objs, "oil store")
    for o in objs:
        print("   ", o.name, k.tris([o]))
    stills(objs)
    z.save("ct_z2_oilstore.blend")

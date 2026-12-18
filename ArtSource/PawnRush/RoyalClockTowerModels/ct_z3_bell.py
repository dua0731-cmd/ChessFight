"""Z3 ③ the bell loft (R1098, ct-upper, 2026-12-14): the great bell (sheet A06 cell 1), its headstock and the bell
frame's trestle (A06 cell 2), the seven walked beams with their scarfed ends (A06 cell 3: two stacked timbers, gold
corner plates), the north and east beams under their riveted caps (A06 cell 4), the frame's struts, the louvres'
bracket, and the great bell's hammer and striking train (BellRing).

    blender -b --factory-startup --python ct_z3_bell.py [-- stills]

The builder (RoyalClockTowerBuilder.BellLoft, .Devices.Bell): the walked beams are the BEAMS list, 1.2 m wide, tops
at 18.5, 1 m deep, 1.2 m gaps between pieces - the pictures keep every top and side face (the scarfs are drawn inside
each piece, never into a gap). The north beam (x -13.4 .. -2.4, y 39.4 .. 40.6) and the east beam (x -3.6 .. -2.4,
y 22.6 .. 39.4) are not walked: their housings rise to 20.3 under a 45 degree cap. The bell: mouth 15.6 (D 5), head
20.6; the headstock 0.9 square at 20.65 .. 21.55 from y 22.6 to 39.4. The hammer: its pivot at (-3.95, 31, 19) on a
bracket off the east beam's housing (12-16: at (-3, 31, 19), inside the housing, its arm came out through the riveted
wall), its head at the bell's east lip (-5.55, 31, 17.2); the striking train over the east beam at (-3, 31, 20.9).
"""
import math, os, sys
import bpy, bmesh
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ct_z3_common as z3   # noqa: E402
from ct_z3_common import *  # noqa: E402,F401,F403

SLOTS = ["bronze", "wood", "brass", "gold", "iron", "walnut"]
BRONZE, WOOD, BRASS, GOLD, IRON, WALNUT = range(6)


# ------------------------------------------------------------------ the great bell (A06 cell 1)

def great_bell(col):
    """Lathe body: a thick rounded lip, the sound bow, straight-ish waist, shoulder bead, a crown dome; inside hollow;
    the canons (a centre loop across x, two side rolls), the clapper's ball under the mouth."""
    bm = bmesh.new()
    m0 = BellMouth
    # outside, lip to crown (radius, height above the mouth): the sheet's wide flat lip flange, a double bead over it,
    # straight walls drawn in to the shoulder band, a low crown dome
    out = [(2.28, 0.0), (2.55, .02), (2.65, .1), (2.68, .3), (2.62, .43), (2.42, .5), (2.18, .54), (2.12, .58), (2.17, .62),
           (2.17, .72), (2.11, .76), (2.08, .8), (2.13, .84), (2.13, .94), (2.06, .98), (1.98, 1.3), (1.86, 2.0),
           (1.74, 2.55), (1.68, 2.76), (1.74, 2.81), (1.74, 2.95), (1.66, 3.0), (1.6, 3.18), (1.46, 3.42), (1.2, 3.6),
           (.74, 3.72), (0, 3.76)]
    # inside, crown back down to the lip
    inner = [(0, 3.48), (1.1, 3.34), (1.46, 3.0), (1.6, 2.2), (1.78, 1.2), (1.98, .5), (2.16, .15), (2.28, 0.0)]
    prof = [(r, m0 + h) for r, h in out] + [(r, m0 + h) for r, h in inner]
    lathe_into(bm, prof, (BellX, BellZ, 0), 64, BRONZE, close_top=False, close_bottom=False)
    top = m0 + 3.76
    # the canons (A06): a tall centre loop - two cheeks with a hole, the bolt east-west into the headstock (20.65) -
    # and a turned roll each side ending in a disc and a knob
    lathe_into(bm, [(0, 0), (.62, 0), (.68, .1), (.6, .24), (.42, .32), (0, .32)], (BellX, BellZ, top - .06), 32, BRONZE)
    for dy in (-.2, .2):
        bm2 = bmesh.new()
        outer = [(math.cos(t) * .5, math.sin(t) * .5) for t in [2 * math.pi * i / 28 for i in range(28)]]
        k.prism(outer, -.09, .09, BRONZE, bm2)
        merge(bm, bm2, Matrix.Translation((BellX + dy, BellZ, top + .78)) @ Matrix.Rotation(math.pi / 2, 4, "Y"))
        box(bm, BellX + dy - .09, BellX + dy + .09, BellZ - .5, BellZ + .5, top + .16, top + .78, .05, 2, BRONZE)
    tube(bm, (BellX - .36, BellZ, top + .78), (BellX + .36, BellZ, top + .78), .24, 18, BRONZE)
    tube(bm, (BellX - .42, BellZ, top + .78), (BellX + .42, BellZ, top + .78), .11, 12, IRON)
    # the rolls run along the headstock (y), either side of the loop
    for sy in (-1, 1):
        y = BellZ + sy * .55
        tube(bm, (BellX, y, top + .42), (BellX, y + sy * .55, top + .42), .2, 18, BRONZE)
        lathe_into(bm, [(0, 0), (.3, 0), (.32, .05), (.3, .14), (0, .14)], (BellX, y + sy * .5, top + .42), 20, BRONZE, axis=(0, sy, 0))
        lathe_into(bm, [(0, 0), (.16, 0), (.18, .08), (.14, .18), (.06, .22), (0, .22)], (BellX, y + sy * .62, top + .42), 16, BRONZE, axis=(0, sy, 0))
        block(bm, (BellX, y - sy * .05, top + .2), (.3, .46, .42), .1, 2, BRONZE)
    # the clapper: rod from the crown inside, the ball under the mouth
    tube(bm, (BellX, BellZ, m0 + 3.4), (BellX, BellZ, m0 - .2), .1, 10, IRON)
    ball(bm, (BellX, BellZ, m0 - .5), .46, 24, 14, BRONZE)
    ball(bm, (BellX, BellZ, m0 - .98), .13, 12, 6, BRONZE)
    ob = z3.obj("Z3 great bell", bm, col, SLOTS)
    z3.metal_uvs(ob, "z", Vector((BellX, BellZ, 0)), turns=2.0)
    return [ob]


# ------------------------------------------------------------------ the headstock and the bell frame's trestle

def headstock(col):
    """The headstock along the bell (y 22.6 .. 39.4), two stacked timbers (A06 cell 2's top beam), gold straps with
    bolts at the canons and the ends; at the north end it rests in an A-frame trestle (A06 cell 2) standing on the north
    beam's cap; at the south end it hangs from the south walk's joists (the walk's underside at 21.5) by gold stirrups."""
    bm = bmesh.new()
    y0, y1 = FrameZ0 + BeamW, FrameZ1 - BeamW
    x0, x1 = BellX - .45, BellX + .45
    zb, zt = BellHead + .05, BellHead + .95          # 20.65 .. 21.55
    zm = (zb + zt) / 2
    box(bm, x0, x1, y0, y1, zb, zm - .02, .05, 2, WOOD)
    box(bm, x0, x1, y0, y1, zm + .02, zt, .05, 2, WOOD)
    # gold straps round it: at the canons and near each end
    for yy in (BellZ - .75, BellZ, BellZ + .75, y0 + .6, y1 - .6):
        w = .36 if yy == BellZ else .22
        box(bm, x0 - .04, x1 + .04, yy - w / 2, yy + w / 2, zb - .04, zt + .04, .02, 1, GOLD)
        rivets(bm, [(x1 + .05, yy, zb + .22), (x1 + .05, yy, zt - .22)], (1, 0, 0), .06, GOLD)
        rivets(bm, [(x0 - .05, yy, zb + .22), (x0 - .05, yy, zt - .22)], (-1, 0, 0), .06, GOLD)
    # end plates (A06: gold corner plates with bolts)
    for yy, sy in ((y0, -1), (y1, 1)):
        box(bm, x0 - .03, x1 + .03, yy - .02 * sy - .03, yy - .02 * sy + .03, zb - .03, zt + .03, .015, 1, GOLD)
        rivets(bm, [(BellX + dx, yy + sy * .03, zm + dz) for dx in (-.25, .25) for dz in (-.25, .25)], (0, sy, 0), .06, GOLD)
    # the south stirrups: from the south walk's underside (21.5) round the headstock's south end
    for dx in (-.55, .55):
        box(bm, BellX + dx - .06, BellX + dx + .06, y0 + .25, y0 + .55, zb - .12, TopY - .5, .02, 1, GOLD)
    box(bm, x0 - .1, x1 + .1, y0 + .25, y0 + .55, zb - .18, zb - .06, .02, 1, GOLD)
    rivets(bm, [(BellX + dx, y0 + .4, zb - .19) for dx in (-.3, 0, .3)], (0, 0, -1), .05, GOLD)
    # the north trestle (A06 cell 2): two legs splayed east-west standing on the north beam's cap (its ridge at 20.9),
    # a doubled top beam over the headstock (23.2 .. 23.9, under the west bell roof), a knee brace from each leg to the
    # top beam, a low tie between the feet; the headstock's north end hangs from the top beam by two gold stirrups
    yc = (y1 + FrameZ1) / 2                        # 40.0, over the north beam
    feet, tz0 = 20.9, 23.9
    tz1 = tz0 + .7
    half_top, half_foot = 1.45, 2.05
    for sx in (-1, 1):
        fx, hx = BellX + sx * half_foot, BellX + sx * (half_top - .25)
        a, b = Vector((fx, yc, feet)), Vector((hx, yc, tz0))
        d = b - a
        for dy in (-.3, .3):              # a pair of legs, front and back (A06: four legs)
            block(bm, (0, 0, 0), (.5, .44, d.length + .2), .06, 2, WOOD,
                  matrix=Matrix.Translation((a + b) / 2 + Vector((0, dy, 0))) @ Matrix.Rotation(math.atan2(d.x, d.z), 4, "Y"))
        # the foot: a block with a gold shoe, bolted
        box(bm, fx - .5, fx + .5, yc - .6, yc + .6, feet - .14, feet + .26, .05, 2, WOOD)
        box(bm, fx - .53, fx + .53, yc - .63, yc + .63, feet + .02, feet + .34, .02, 1, GOLD)
        rivets(bm, [(fx + dx, yc - .64, feet + .18) for dx in (-.25, .25)], (0, -1, 0), .08, GOLD)
        rivets(bm, [(fx + dx, yc + .64, feet + .18) for dx in (-.25, .25)], (0, 1, 0), .08, GOLD)
        # the knee brace: from the leg's middle in and up to the top beam
        p0 = a + d * .42
        p1 = Vector((BellX + sx * .55, yc, tz0 + .02))
        e = p1 - p0
        block(bm, (0, 0, 0), (.38, .36, e.length + .1), .05, 2, WOOD,
              matrix=Matrix.Translation((p0 + p1) / 2) @ Matrix.Rotation(math.atan2(e.x, e.z), 4, "Y"))
        # gold corner plates where the leg meets the top beam
        for side in (-1, 1):
            box(bm, hx - .32, hx + .32, yc + side * .52 - .02, yc + side * .52 + .02, tz0 - .45, tz1 - .05, .012, 1, GOLD)
            rivets(bm, [(hx, yc + side * .55, tz0 + .3)], (0, side, 0), .08, GOLD)
    # the low tie between the feet (on the cap's shoulders)
    box(bm, BellX - half_foot + .3, BellX + half_foot - .3, yc - .22, yc + .22, feet + .34, feet + .74, .05, 2, WOOD)
    # the top beam: two timbers, the middle gold strap with two bolts, a bolt near each end
    box(bm, BellX - half_top - .3, BellX + half_top + .3, yc - .5, yc + .5, tz0, tz0 + .33, .06, 2, WOOD)
    box(bm, BellX - half_top - .3, BellX + half_top + .3, yc - .5, yc + .5, tz0 + .37, tz1, .06, 2, WOOD)
    box(bm, BellX - .38, BellX + .38, yc - .56, yc + .56, tz0 - .05, tz1 + .08, .04, 2, GOLD)
    for side in (-1, 1):
        rivets(bm, [(BellX, yc + side * .57, tz0 + .17), (BellX, yc + side * .57, tz0 + .53)], (0, side, 0), .09, GOLD)
        rivets(bm, [(BellX + sx * (half_top + .02), yc + side * .51, tz0 + .35) for sx in (-1, 1)], (0, side, 0), .09, GOLD)
    # the stirrups: from the top beam down round the headstock's north end
    for dx in (-.55, .55):
        box(bm, BellX + dx - .06, BellX + dx + .06, yc - .75, yc - .55, zb - .12, tz0 + .1, .02, 1, GOLD)
    box(bm, x0 - .1, x1 + .1, yc - .75, yc - .55, zb - .18, zb - .06, .02, 1, GOLD)
    ob = z3.obj("Z3 headstock and trestle", bm, col, SLOTS)
    z3.auto_uvs(ob)
    return [ob]


# ------------------------------------------------------------------ the walked beams (A06 cell 3)

def _timber(bm, x0, x1, y0, y1, z0, z1, along, mat=WOOD, r=.05):
    """One beam as A06 draws it: two timbers stacked with a split between them, rounded edges."""
    zm = (z0 + z1) / 2
    box(bm, x0, x1, y0, y1, z0, zm - .015, r, 2, mat)
    box(bm, x0, x1, y0, y1, zm + .015, z1, r, 2, mat)


def _corner_plates(bm, x0, x1, y0, y1, z0, z1, along, end):
    """Gold L plates on an end of a beam (A06: on its two sides, a strip over the end), with bolts."""
    t = .025
    if along == "y":
        ye = y1 if end > 0 else y0
        s = 1 if end > 0 else -1
        for xs, sx in ((x0, -1), (x1, 1)):
            ya, yb = (ye - .42, ye) if s > 0 else (ye, ye + .42)
            box(bm, xs + (0 if sx > 0 else -t), xs + (t if sx > 0 else 0), ya, yb, z0 + .06, z1 - .06, .008, 1, GOLD)
            rivets(bm, [(xs + sx * t, (ya + yb) / 2, z) for z in (z0 + .25, z1 - .25)], (sx, 0, 0), .05, GOLD)
    else:
        xe = x1 if end > 0 else x0
        s = 1 if end > 0 else -1
        for ys, sy in ((y0, -1), (y1, 1)):
            xa, xb = (xe - .42, xe) if s > 0 else (xe, xe + .42)
            box(bm, xa, xb, ys + (0 if sy > 0 else -t), ys + (t if sy > 0 else 0), z0 + .06, z1 - .06, .008, 1, GOLD)
            rivets(bm, [((xa + xb) / 2, ys + sy * t, z) for z in (z0 + .25, z1 - .25)], (0, sy, 0), .05, GOLD)


def walked_beams(col):
    """The seven pieces: each two stacked timbers, gold corner plates at both ends; a splayed scarf drawn in the middle
    of the long pieces (a slanted joint through the side faces, two bolts); the top stays one flat face (the builder's
    walked top, grey in the game: BellRing paints it red while the frame rings)."""
    obs = []
    for i, (x0, x1, y0, y1) in enumerate(BEAMS):
        bm = bmesh.new()
        along = "y" if y1 - y0 > x1 - x0 else "x"
        z0, z1 = BeamY - BeamDeep, BeamY
        L = (y1 - y0) if along == "y" else (x1 - x0)
        if L > 3.0:
            # a scarf: the piece in two lengths meeting on a slanted joint (a 5 cm split down the sides), an iron
            # strap over the joint's sides and underside
            if along == "y":
                ym = (y0 + y1) / 2
                _timber(bm, x0, x1, y0, ym - .03, z0, z1, along)
                _timber(bm, x0, x1, ym + .03, y1, z0, z1, along)
                box(bm, x0 - .03, x1 + .03, ym - .25, ym + .25, z0 + .08, z1 - .1, .015, 1, GOLD)
                for xs, sx in ((x0, -1), (x1, 1)):
                    rivets(bm, [(xs + sx * .035, ym + dy, z) for dy in (-.12, .12) for z in (z0 + .25, z1 - .4)], (sx, 0, 0), .05, GOLD)
            else:
                xm = (x0 + x1) / 2
                _timber(bm, x0, xm - .03, y0, y1, z0, z1, along)
                _timber(bm, xm + .03, x1, y0, y1, z0, z1, along)
                box(bm, xm - .25, xm + .25, y0 - .03, y1 + .03, z0 + .08, z1 - .1, .015, 1, GOLD)
                for ys, sy in ((y0, -1), (y1, 1)):
                    rivets(bm, [(xm + dx, ys + sy * .035, z) for dx in (-.12, .12) for z in (z0 + .25, z1 - .4)], (0, sy, 0), .05, GOLD)
        else:
            _timber(bm, x0, x1, y0, y1, z0, z1, along)
        for end in (-1, 1):
            _corner_plates(bm, x0, x1, y0, y1, z0, z1, along, end)
        ob = z3.obj("Z3 bell frame " + BEAM_NAMES[i], bm, col, SLOTS)
        z3.auto_uvs(ob)
        obs.append(ob)
    return obs


# ------------------------------------------------------------------ the north and east beams under their caps (A06 cell 4)

def capped_beams(col):
    """Each: the beam (wood, 17.5 .. 18.5) under a riveted brass housing (18.5 .. 20.3) with a 45 degree ridge cap, rows of
    gold rivet heads along every edge, end plates. The cap's ridge: 20.3 + 0.6."""
    obs = []
    nz0, ex0 = FrameZ1 - BeamW, FrameX1 - BeamW
    for name, (x0, x1, y0, y1), along in (("north", (FrameX0 + BeamW, FrameX1, nz0, FrameZ1), "x"),
                                          ("east", (ex0, FrameX1, FrameZ0 + BeamW, nz0), "y")):
        bm = bmesh.new()
        _timber(bm, x0, x1, y0, y1, BeamY - BeamDeep, BeamY, along)
        hz0, hz1 = BeamY, BeamY + 1.8
        # the housing as A06 cell 4: a brass box with well rounded edges (its top rounded more: nothing to stand on),
        # gold rivets in rows on its sides and top, a raised border round each end with a rivet in each corner
        box(bm, x0, x1, y0, y1, hz0, hz1, .28, 4, BRASS)
        L0, L1 = (x0, x1) if along == "x" else (y0, y1)
        W0, W1 = (y0, y1) if along == "x" else (x0, x1)
        n = int((L1 - L0 - .5) / .55)

        def at(t, w, zz):
            return (t, w, zz) if along == "x" else (w, t, zz)

        def nrm(a_, b_, c_):
            return (a_, b_, c_) if along == "x" else (b_, a_, c_)
        for i in range(n + 1):
            t = L0 + .3 + (L1 - L0 - .6) * i / n
            for zz in (hz0 + .3, (hz0 + hz1) / 2 + (.12 if i % 2 else -.12), hz1 - .32):
                rivets(bm, [at(t, W0 - .005, zz)], nrm(0, -1, 0), .11, GOLD, 10)
                rivets(bm, [at(t, W1 + .005, zz)], nrm(0, 1, 0), .11, GOLD, 10)
            for w in (W0 + .32, W1 - .32):
                rivets(bm, [at(t, w, hz1 + .005)], (0, 0, 1), .11, GOLD, 10)
        for end, sgn in ((L0, -1), (L1, 1)):
            # the end's raised border: a thin brass frame proud of the end face
            e = end + sgn * .005
            if along == "x":
                box(bm, e - .03 if sgn > 0 else e, e if sgn > 0 else e + .03, W0 + .06, W1 - .06, hz0 + .06, hz1 - .06, .05, 2, BRASS)
            else:
                box(bm, W0 + .06, W1 - .06, e - .03 if sgn > 0 else e, e if sgn > 0 else e + .03, hz0 + .06, hz1 - .06, .05, 2, BRASS)
            for w in (W0 + .25, W1 - .25):
                for zz in (hz0 + .25, hz1 - .25):
                    rivets(bm, [at(end + sgn * .04, w, zz)], nrm(sgn, 0, 0), .09, GOLD)
        box(bm, x0 - .03, x1 + .03, y0 - .03, y1 + .03, hz0 - .02, hz0 + .08, .015, 1, GOLD)
        ob = z3.obj("Z3 bell frame %s beam (capped)" % name, bm, col, SLOTS)
        z3.auto_uvs(ob)
        obs.append(ob)
    return obs


# ------------------------------------------------------------------ the struts, the louvres' bracket

def struts_and_bracket(col):
    bm = bmesh.new()
    zc = BeamY - .5
    for y in (24.0, 31.0, 37.0):            # west struts: wall to the west beam
        box(bm, X0, FrameX0, y - .2, y + .2, zc - .2, zc + .2, .04, 2, WOOD)
        box(bm, FrameX0 - .35, FrameX0 - .02, y - .23, y + .23, zc - .23, zc + .23, .015, 1, GOLD)
        rivets(bm, [(FrameX0 - .18, y - .24, zc)], (0, -1, 0), .05, GOLD)
    for x in (-12.0, -6.0, 0.0):            # south struts: wall to the south / tie beam
        box(bm, x - .2, x + .2, Z0, FrameZ0, zc - .2, zc + .2, .04, 2, WOOD)
        box(bm, x - .23, x + .23, FrameZ0 - .35, FrameZ0 - .02, zc - .23, zc + .23, .015, 1, GOLD)
        rivets(bm, [(x - .24, FrameZ0 - .18, zc)], (-1, 0, 0), .05, GOLD)
    # the louvres' bracket: a plank deck (x 4.6 .. 7.4, y 18 .. 21.6, top 18.5, 0.5 deep) on two corbels to the wall
    planks(bm, BracketX0, BracketX1, Z0, BracketZ1, BeamY, .12, along="x", width=(.4, .5), length=(2.8, 2.8), mat=WOOD, seed=7)
    for x in (BracketX0 + .2, BracketX1 - .2):
        box(bm, x - .15, x + .15, Z0, BracketZ1, BeamY - .5, BeamY - .12, .04, 2, WOOD)            # joists
        a, b = Vector((x, Z0 + .05, BeamY - 2.1)), Vector((x, Z0 + 1.7, BeamY - .5))
        d = b - a
        block(bm, (0, 0, 0), (.3, .3, d.length), .04, 2, WOOD, matrix=Matrix.Translation((a + b) / 2) @ Matrix.Rotation(-math.atan2(d.y, d.z), 4, "X"))
        box(bm, x - .2, x + .2, Z0, Z0 + .12, BeamY - 2.35, BeamY - 1.85, .02, 1, GOLD)
    ob = z3.obj("Z3 bell frame struts and louvres' bracket", bm, col, SLOTS)
    z3.auto_uvs(ob)
    return [ob]


# ------------------------------------------------------------------ the great bell's hammer and striking train

# the builder's HammerOut: the pivot stands this far west of the east beam's housing
HAMMER_OUT = .35


def hammer(col):
    """Pivot at (-3.95, 31, 19) on its bracket (an empty; BellRing turns it about -y: Unity's -z is Blender's ... about the section's z,
    which is Blender's y); the arm (wood, gold straps) to the iron-and-gold head at the bell's east lip; the striking
    train (a brass case with a notch wheel) over the east beam."""
    piv = Vector((FrameX1 - BeamW - HAMMER_OUT, BellZ, BeamY + .5))
    head = Vector((BellX + BellD / 2 + .45, BellZ, BellMouth + 1.6))
    pv = empty("Z3 great bell's hammer (pivot)", col, piv)
    bm = bmesh.new()
    d = head - piv
    ang = math.atan2(d.z, d.x)
    L = d.length
    # in the pivot's frame, the arm along the direction to the head
    rot = Matrix.Rotation(-ang, 4, "Y")
    block(bm, (L / 2 - .05, 0, 0), (L - .2, .26, .3), .04, 2, WOOD, matrix=rot)
    for t in (.15, L * .5, L - .55):
        block(bm, (t, 0, 0), (.14, .3, .34), .015, 1, GOLD, matrix=rot)
    # the axle boss
    tube(bm, (0, -.3, 0), (0, .3, 0), .2, 18, GOLD)
    tube(bm, (0, -.5, 0), (0, .5, 0), .08, 10, IRON)          # the axle, through the bracket's cheeks
    # the head: an iron drum across the swing with gold bands (A07's hammer head, darker)
    hm = rot @ Matrix.Translation((L, 0, 0))
    part = k.lathe([(0, -.42), (.36, -.42), (.4, -.36), (.4, .36), (.36, .42), (0, .42)], 24, close_top=True, close_bottom=True, mat=IRON)
    merge(bm, part, hm @ Matrix.Rotation(math.pi / 2, 4, "Y"))
    for z in (-.3, .3):
        part = k.lathe([(0, -.05), (.43, -.05), (.43, .05), (0, .05)], 24, close_top=True, close_bottom=True, mat=GOLD)
        merge(bm, part, hm @ Matrix.Rotation(math.pi / 2, 4, "Y") @ Matrix.Translation((0, 0, z)))
    arm = z3.obj("Z3 great bell's hammer", bm, col, SLOTS)
    arm.parent = pv
    arm.matrix_parent_inverse = Matrix.Identity(4)
    z3.auto_uvs(arm)
    # the striking train: a brass case on the east beam's cap with a notched wheel on its west face
    bm = bmesh.new()
    cx, cz = FrameX1 - BeamW / 2, BeamY + 2.4
    box(bm, cx - .5, cx + .5, BellZ - 1.2, BellZ + 1.2, cz - .6, cz + .6, .06, 2, BRASS)
    for yy in (BellZ - 1.2, BellZ + 1.2):
        box(bm, cx - .53, cx + .53, yy - .06, yy + .06, cz - .63, cz + .63, .02, 1, GOLD)
    part = k.prism([(math.cos(a) * (.55 if (i % 2) else .45), math.sin(a) * (.55 if (i % 2) else .45))
                    for i, a in enumerate([2 * math.pi * j / 24 for j in range(24)])], -.06, .06, GOLD)
    merge(bm, part, Matrix.Translation((cx - .56, BellZ + .4, cz)) @ Matrix.Rotation(math.pi / 2, 4, "Y"))
    tube(bm, (cx - .7, BellZ + .4, cz), (cx - .45, BellZ + .4, cz), .12, 12, IRON)
    rivets(bm, [(cx - .51, BellZ + dy, cz + dz) for dy in (-1.0, -.4) for dz in (-.4, .4)], (-1, 0, 0), .06, GOLD)
    # the hammer's bracket (12-16): an iron plate riveted on the housing's west face, two cheeks out to the axle, gold caps
    hx = FrameX1 - BeamW
    box(bm, hx - .05, hx + .01, BellZ - .7, BellZ + .7, piv.z - .5, piv.z + .45, .015, 1, IRON)
    rivets(bm, [(hx - .05, BellZ + dy, piv.z + dz) for dy in (-.58, .58) for dz in (-.38, .33)], (-1, 0, 0), .05, GOLD)
    for s in (-1, 1):
        y = BellZ + s * .44
        box(bm, piv.x - .2, hx - .04, y - .04, y + .04, piv.z - .2, piv.z + .2, .02, 1, IRON)
        tube(bm, (piv.x, y + s * .04, piv.z), (piv.x, y + s * .08, piv.z), .13, 14, GOLD)
    train = z3.obj("Z3 striking train", bm, col, SLOTS)
    z3.auto_uvs(train)
    return [arm, train], pv


def build(col=None):
    col = col or collection("Z3 bell loft")
    parts = {}
    parts["great_bell"] = great_bell(col)
    parts["headstock"] = headstock(col)
    parts["walked_beams"] = walked_beams(col)
    parts["capped_beams"] = capped_beams(col)
    parts["struts"] = struts_and_bracket(col)
    parts["hammer"], _ = hammer(col)
    return col, parts


if __name__ == "__main__":
    fresh()
    col, parts = build()
    save("ct_z3_bell")
    a = args()
    if "stills" in a:
        S = z3.still
        only(parts["great_bell"], lambda: render(S("great_bell"), (BellX, BellZ, 17.4), 110, 4, 11, 50, 900, 900))
        compare(z3.ref("great_bell"), S("great_bell"), S("great_bell_compare"))
        only(parts["headstock"] + parts["great_bell"] + parts["capped_beams"][:1],
             lambda: render(S("bell_frame"), (BellX, 39.5, 21.5), 160, 6, 14, 50, 900, 900))
        compare(z3.ref("bell_frame"), S("bell_frame"), S("bell_frame_compare"))
        only(parts["walked_beams"][3:4], lambda: render(S("frame_beam"), (-11.25, 22.0, 18.0), 25, 22, 8.5, 50, 900, 700))
        compare(z3.ref("frame_beam"), S("frame_beam"), S("frame_beam_compare"))
        only(parts["capped_beams"][:1], lambda: render(S("capped_beam"), (-6.5, 40.0, 19.2), 25, 22, 14, 50, 900, 700))
        compare(z3.ref("capped_beam"), S("capped_beam"), S("capped_beam_compare"))
        all_ = [o for v in parts.values() for o in v]
        only(all_, lambda: render(S("bell_loft"), (-6.0, 30.0, 17.5), 145, 28, 40, 40, 1400, 1000))
        print("[ct_z3_bell] tris", {k_: tris_of(v) for k_, v in parts.items()})

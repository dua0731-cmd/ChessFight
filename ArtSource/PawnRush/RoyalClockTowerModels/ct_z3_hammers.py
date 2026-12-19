"""Z3 ④ the top and the noon chime hammers (R1098, ct-upper, 2026-12-14): the top's walks (A02's wood floor), the row
beams between the hammers' rows (A07 cell 5, the rope beam with its gold hinges), the well's kerbs and the walks' rails
by the roofs, the net under the hammers with its frame (A07 cell 6, slot `net`), and the ten chime levers with their
hammer heads, catches and chime bells (A07 cells 1 - 4).

    blender -b --factory-startup --python ct_z3_hammers.py [-- stills]

The builder (RoyalClockTowerBuilder.Top, .Devices.Hammers; RoyalClockTowerTimes): row r's levers from y 23.5 + 6 r to
+4 at x -1 and 1, 0.7 wide, 0.4 thick, their tops at 22 (walked), pivot at the south end (x, y0, 21.8) turning about x
down to 25 degrees when struck (Unity's +x is Blender's -x: the north end drops); hammer head under the north end; the
catch over the root (0.9 x 0.3 x 0.2 at 22 .. 22.2, iron - gold once crossed); the chime bell under the head (centre
19.75, D 1.1), its hanger by the beam ahead (y1 + 0.12). Row beams y 27.5 + 6 k .. +2, x -2 .. 2, 21.4 .. 22. Walks:
south y 18 .. 23.5 (the gap y 18 .. 19 over the louvres x 4 .. 8), north y 51.5 .. 54, tops 22, 0.5 deep. Kerbs x
-2.3 .. -2 and 2 .. 2.3, 21.4 .. 23.2; rails by the roofs 0.15 thick, 22 .. 23.2. Net x -2 .. 2 at 18.8 .. 19.
The people (the ringer, the clockmaker setting the hands, the ringer's boy) are left out: the user brings them.
"""
import math, os, sys
import bpy, bmesh
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ct_z3_common as z3   # noqa: E402
from ct_z3_common import *  # noqa: E402,F401,F403

SLOTS = ["wood", "brass", "gold", "iron", "bronze", "net", "rope", "walnut"]
WOOD, BRASS, GOLD, IRON, BRONZE, NET, ROPE, WALNUT = range(8)

# 12-19: the chime bell hangs on gudgeon pins this far either side of its centre line, at this height (0.2 over its centre
# 19.45); RoyalClockTowerBuilder.Devices puts the bell's turning frame "CT chime bell <row> <side>" there.
BellPin, BellPinZ = .55, 19.65


# ------------------------------------------------------------------ the walks (A02 cell 1)

def walk(bm, x0, x1, y0, y1, seed, along="x"):
    """A deck 0.5 deep, top 22: planks on a frame of edge beams, gold caps on its corners with a bolt (A02's floor)."""
    top = TopY
    planks(bm, x0 + .12, x1 - .12, y0 + .12, y1 - .12, top, .12, along=along, mat=WOOD, seed=seed)
    # the edge frame (a timber round the deck, its top flush)
    for (a0, a1, b0, b1) in ((x0, x1, y0, y0 + .14), (x0, x1, y1 - .14, y1), (x0, x0 + .14, y0, y1), (x1 - .14, x1, y0, y1)):
        box(bm, a0, a1, b0, b1, top - .5, top, .03, 1, WOOD)
    # joists under the planks
    n = max(1, int((x1 - x0) / 1.6))
    for i in range(1, n):
        x = x0 + (x1 - x0) * i / n
        box(bm, x - .12, x + .12, y0 + .14, y1 - .14, top - .5, top - .12, .03, 1, WOOD)
    for (cx, cy) in ((x0, y0), (x1, y0), (x0, y1), (x1, y1)):
        sx, sy = (1 if cx == x0 else -1), (1 if cy == y0 else -1)
        box(bm, min(cx, cx + sx * .32), max(cx, cx + sx * .32), min(cy, cy + sy * .32), max(cy, cy + sy * .32),
            top - .005, top + .012, .006, 1, GOLD)
        rivets(bm, [(cx + sx * .17, cy + sy * .17, top + .012)], (0, 0, 1), .055, GOLD)


def walks(col):
    bm = bmesh.new()
    walk(bm, X0, LouvreX0, Z0, WalkZ1, 11)
    walk(bm, LouvreX0, LouvreX1, TopGapZ1, WalkZ1, 12)
    walk(bm, LouvreX1, X1, Z0, WalkZ1, 13)
    walk(bm, X0, X1, NorthWalkZ0, Z1, 14)
    ob = z3.obj("Z3 top walks", bm, col, SLOTS)
    z3.auto_uvs(ob, salt=11)
    return [ob]


# ------------------------------------------------------------------ the row beams (A07 cell 5)

def row_beams(col):
    """Each: two stacked timbers (A06's beam) x -2 .. 2, 21.4 .. 22, gold hinge knuckles on its north face where the next
    row's levers turn (x -1, 1) and a gold bracket on its south face where the last row's bells hang; the levers'
    first hinges on the south walk's edge (23.5), the last bells' brackets on the north walk's edge (51.5)."""
    bm = bmesh.new()
    for kk in range(Rows - 1):
        y0 = row_start(kk) + LeverL
        y1 = y0 + RowBeam
        z0, z1 = TopY - .6, TopY
        zm = (z0 + z1) / 2
        box(bm, -WellHalf, WellHalf, y0, y1, z0, zm - .012, .045, 2, WOOD)
        box(bm, -WellHalf, WellHalf, y0, y1, zm + .012, z1, .045, 2, WOOD)
        for xe in (-WellHalf, WellHalf):           # gold end plates
            s = -1 if xe < 0 else 1
            box(bm, xe - (.02 if s < 0 else 0), xe + (.02 if s > 0 else 0), y0 + .1, y1 - .1, z0 + .05, z1 - .05, .01, 1, GOLD)
            rivets(bm, [(xe + s * .02, y0 + .4, zm), (xe + s * .02, y1 - .4, zm)], (s, 0, 0), .06, GOLD)
    # hinges and hangers on every beam edge the levers meet (the south walk's edge and the row beams' north faces) and
    # the bells hang from (the row beams' south faces and the north walk's edge)
    for row in range(Rows):
        yh = row_start(row)
        yb = yh + LeverL
        for x in LeverX:
            hinge(bm, x, yh)
            hanger(bm, x, yb)
    ob = z3.obj("Z3 row beams and hinges", bm, col, SLOTS)
    z3.auto_uvs(ob, salt=21)
    return [ob]


def hinge(bm, x, y):
    """A07 cell 5's knuckle: a gold plate on the beam's face with a round knuckle at the lever's axle (21.8)."""
    zc = TopY - LeverThick / 2
    for sx in (-1, 1):
        xx = x + sx * (LeverW / 2 + .07)
        box(bm, xx - .1, xx + .1, y - .04, y + .02, zc - .42, zc + .1, .03, 2, GOLD)      # the strap on the face
        tube(bm, (xx - .1, y + .08, zc), (xx + .1, y + .08, zc), .17, 18, GOLD)        # the knuckle
        rivets(bm, [(xx, y - .045, zc - .3)], (0, -1, 0), .06, GOLD)
        lathe_into(bm, [(0, 0), (.09, 0), (.09, .03), (.05, .06), (0, .06)], (xx + (.1 if sx > 0 else -.1), y + .08, zc), 12, GOLD, axis=(sx, 0, 0))
    tube(bm, (x - LeverW / 2 - .16, y + .05, zc), (x + LeverW / 2 + .16, y + .05, zc), .06, 10, IRON)


def hanger(bm, x, y):
    """The chime bell's yoke (12-19, the user: "정오 종 모델링이 이상해 연결부 제대로 연결해주고 상호 작용 할 수 있게 해"):
    two gold arms, each bolted to the beam's south face (y) with a plate beside the lever's tip (|dx| 0.45 .. 0.65,
    clear of the lever's 0.4 half width and of the struck lever's arc), straight down the face and then in to a bearing
    at the bell's gudgeon pins (x +- BellPin, y - 0.4, BellPinZ) - the bell hangs between them on its pins and can swing
    on them (RoyalClockTowerChimeBells); its crown stays free for the hammer. Was one strap to a lug on the bell's north
    shoulder, which read as the bell stuck to the beam's face."""
    zb = TopY - .6                      # the beam's underside
    yc = y - .4                         # the bell's centre line
    knee = BellPinZ + .5                # where an arm turns in from the beam's face
    for sx in (-1, 1):
        xa = x + sx * BellPin
        # the plate on the beam's face, two rivets
        box(bm, xa - .1, xa + .1, y - .045, y + .005, zb + .05, TopY - .08, .02, 1, GOLD)
        rivets(bm, [(xa, y - .05, zb + .17), (xa, y - .05, TopY - .2)], (0, -1, 0), .045, GOLD)
        # the arm: down the face, a knuckle, in to the bearing
        tube(bm, (xa, y - .085, zb + .3), (xa, y - .085, knee), .045, 10, GOLD)
        ball(bm, (xa, y - .085, knee), .07, 12, 8, GOLD)
        tube(bm, (xa, y - .085, knee), (xa, yc, BellPinZ + .06), .045, 10, GOLD)
        # the bearing: a ring round the pin, open below, its cap
        lathe_into(bm, [(.035, -.04), (.1, -.04), (.11, -.02), (.11, .02), (.1, .04), (.035, .04)],
                   (xa, yc, BellPinZ), 20, GOLD, axis=(1, 0, 0))
        rivets(bm, [(xa + sx * .045, yc, BellPinZ)], (sx, 0, 0), .035, GOLD)


# ------------------------------------------------------------------ the kerbs and rails (not held)

def panel_rail(bm, x0, x1, y0, y1, z0, z1, seed=0):
    """A wall-like rail that does not look held: honey panels between square posts, a rounded cap rail, gold knobs on
    the posts (A02's rail posts and knobs, its balusters closed into panels: these faces cannot be held)."""
    along = "x" if x1 - x0 > y1 - y0 else "y"
    L = (x1 - x0) if along == "x" else (y1 - y0)
    n = max(1, round(L / 2.2))
    for i in range(n + 1):
        t = (x0 if along == "x" else y0) + L * i / n
        if along == "x":
            px0, px1, py0, py1 = t - .13, t + .13, y0 - .04, y1 + .04
            px0, px1 = max(px0, x0 - .02), min(px1, x1 + .02)
        else:
            px0, px1, py0, py1 = x0 - .04, x1 + .04, t - .13, t + .13
            py0, py1 = max(py0, y0 - .02), min(py1, y1 + .02)
        box(bm, px0, px1, py0, py1, z0, z1 + .06, .03, 2, WOOD)
        box(bm, px0 - .02, px1 + .02, py0 - .02, py1 + .02, z1 + .03, z1 + .1, .02, 1, GOLD)
        knob(bm, ((px0 + px1) / 2, (py0 + py1) / 2, z1 + .1), .1, GOLD)
        if i < n:
            a, b = t, (x0 if along == "x" else y0) + L * (i + 1) / n
            if along == "x":
                box(bm, a + .13, b - .13, y0 + .02, y1 - .02, z0 + .12, z1 - .12, .02, 1, WOOD)              # the panel
                box(bm, a + .22, b - .22, y0 - .005, y1 + .005, z0 + .25, z1 - .25, .03, 2, WOOD)           # raised field
            else:
                box(bm, x0 + .02, x1 - .02, a + .13, b - .13, z0 + .12, z1 - .12, .02, 1, WOOD)
                box(bm, x0 - .005, x1 + .005, a + .22, b - .22, z0 + .25, z1 - .25, .03, 2, WOOD)
    # the cap rail and the bottom rail
    if along == "x":
        box(bm, x0, x1, y0 - .05, y1 + .05, z1 - .12, z1, .05, 2, WOOD)
        box(bm, x0, x1, y0 - .02, y1 + .02, z0, z0 + .12, .03, 1, WOOD)
    else:
        box(bm, x0 - .05, x1 + .05, y0, y1, z1 - .12, z1, .05, 2, WOOD)
        box(bm, x0 - .02, x1 + .02, y0, y1, z0, z0 + .12, .03, 1, WOOD)


def kerbs_and_rails(col):
    bm = bmesh.new()
    for s in (-1, 1):
        xa = -WellHalf - .3 if s < 0 else WellHalf
        far0, far1 = (X0, -WellHalf) if s < 0 else (WellHalf, X1)
        panel_rail(bm, xa, xa + .3, WalkZ1, NorthWalkZ0, TopY - .6, WallTop, 31 + s)
        panel_rail(bm, far0, far1, WalkZ1 - .15, WalkZ1, TopY, WallTop, 33 + s)
        panel_rail(bm, far0, far1, NorthWalkZ0, NorthWalkZ0 + .15, TopY, WallTop, 35 + s)
    ob = z3.obj("Z3 well kerbs and walks' rails", bm, col, SLOTS)
    z3.auto_uvs(ob, salt=31)
    return [ob]


# ------------------------------------------------------------------ the net and its frame (A07 cell 6)

def net(col):
    """The net's frame: timbers along the well's sides under the kerbs, gold corner posts with ball knobs, straps to the
    kerbs. (12-19) The net itself - its mesh and the frame's thick ropes across and along - is no longer modelled: Unity
    works it out as ropes that sag under whoever falls in (RopeNet, RoyalClockTowerNet.cs)."""
    bm = bmesh.new()
    zf = NetY - .1
    for sx in (-1, 1):
        x = sx * (WellHalf + .12)
        box(bm, x - .14, x + .14, WalkZ1, NorthWalkZ0, zf - .22, zf + .12, .03, 2, WOOD)
    for y in (WalkZ1 + .12, NorthWalkZ0 - .12):
        box(bm, -WellHalf - .26, WellHalf + .26, y - .14, y + .14, zf - .22, zf + .12, .03, 2, WOOD)
    for sx in (-1, 1):
        for y in (WalkZ1 + .12, NorthWalkZ0 - .12):
            x = sx * (WellHalf + .12)
            box(bm, x - .2, x + .2, y - .2, y + .2, zf - .3, zf + .4, .04, 2, GOLD)
            knob(bm, (x, y, zf + .4), .16, GOLD)
        # the frame's hanging straps to the kerbs above, every 4 m
        for y in [WalkZ1 + 4.0 * i for i in range(1, 7)]:
            x = sx * (WellHalf + .12)
            box(bm, x - .04, x + .04, y - .07, y + .07, zf + .12, TopY - .6, .01, 1, GOLD)
    frame = z3.obj("Z3 net frame", bm, col, SLOTS)
    z3.auto_uvs(frame, salt=41)
    return [frame]


# ------------------------------------------------------------------ the chime levers (A07 cells 1 - 4)

def lever_mesh():
    """One lever about its pivot (local: y along the lever, z up; top at +0.2): a timber 0.7 x 0.4 x 4 with rounded edges,
    a gold axle boss at the root, gold straps, a gold-banded hammer drum hung under its north end (A07 cell 2)."""
    bm = bmesh.new()
    hw, ht = LeverW / 2, LeverThick / 2
    box(bm, -hw, hw, .02, LeverL, -ht, ht, .06, 2, WOOD)
    # the root: round boss over the axle
    tube(bm, (-hw - .02, 0, 0), (hw + .02, 0, 0), ht, 24, GOLD)
    for sx in (-1, 1):          # A07: a big gold disc each side over the axle, a domed boss in it (8 cm over the top)
        lathe_into(bm, [(0, 0), (.28, 0), (.28, .05), (.24, .08), (.15, .09), (.13, .14), (.07, .18), (0, .19)],
                   (sx * (hw + .01), 0, 0), 28, GOLD, axis=(sx, 0, 0))
    for y in (.5, LeverL - .85):
        box(bm, -hw - .025, hw + .025, y - .1, y + .1, -ht - .02, ht - .005, .015, 1, GOLD)
        rivets(bm, [(sx * (hw + .03), y, 0) for sx in (-1, 1)], (1, 0, 0), .05, GOLD)
    # the hammer (A07 cell 2): a gold drum, upright, through the lever's north end - its top flush with the walked top,
    # its foot 0.45 under it, so that struck (25 degrees down) its foot lands on the chime bell's crown
    yh = LeverL - .4
    box(bm, -hw - .04, hw + .04, yh - .5, yh - .26, -ht - .03, ht - .005, .02, 1, GOLD)       # the socket strap
    rivets(bm, [(sx * (hw + .045), yh - .38, 0) for sx in (-1, 1)], (1, 0, 0), .05, GOLD)
    prof = [(0, -.45), (.25, -.45), (.31, -.42), (.33, -.36), (.3, -.33), (.3, -.27), (.34, -.25), (.34, -.2), (.31, -.18),
            (.31, .1), (.34, .12), (.34, .17), (.3, .2), (0, .2)]
    lathe_into(bm, [(r, z) for r, z in prof], (0, yh, 0), 32, GOLD)
    return bm


def catch_mesh():
    """The catch over a lever's root (0.9 x 0.3 x 0.2 at 22 .. 22.2): a latch block with a shackle (A07 cell 4) - one
    slot (iron), turned gold by ChimeHammers once the lever is crossed."""
    bm = bmesh.new()
    box(bm, -.45, .45, -.15, .15, 0, .14, .03, 2, IRON)
    for sx in (-1, 1):
        box(bm, sx * .38 - .05, sx * .38 + .05, -.15, .15, .1, .2, .02, 1, IRON)
    tube(bm, (-.38, 0, .16), (.38, 0, .16), .045, 10, IRON)
    # the shackle: a flattened ring lying over the lever
    part = k.lathe([(.11, -.03), (.17, -.03), (.17, .03), (.11, .03)], 20, mat=IRON)
    merge(bm, part, Matrix.Translation((0, .12, .17)) @ Matrix.Rotation(math.radians(70), 4, "X") @ Matrix.Diagonal((1, 1.4, 1, 1)))
    return bm


def chime_bell_mesh():
    """A07 cell 1's bell, gold as the sheet draws it: 1.1 across, 0.8 high (its foot 19.05 over the net at 19, its crown
    19.85 where a struck hammer's foot lands). Origin: the bell's centre (19.45; the builder's picture is at 19.75, 1.1
    high). 12-19 (the user: "연결부 제대로 연결해주고"): it hangs on two gudgeon pins through cast bosses on its east and
    west shoulders (into the yoke's bearings, `hanger`), not on a lug at its north shoulder; its crown is one cast boss
    with a worn strike pad on top, not a disc laid on it; its clapper hangs inside the mouth (its ball was under the
    net)."""
    bm = bmesh.new()
    prof = [(.4, -.4), (.47, -.39), (.5, -.35), (.5, -.3), (.46, -.27), (.41, -.24), (.38, -.12), (.35, .02), (.32, .16),
            (.31, .24), (.28, .31), (.2, .37), (0, .39), (0, .34), (.18, .32), (.25, .25), (.27, .1), (.31, -.1), (.36, -.3), (.4, -.4)]
    lathe_into(bm, prof, (0, 0, 0), 36, GOLD, close_top=False, close_bottom=False)
    for z in (-.22, .1):             # two raised bands (the upper one under the pins' bosses)
        rr = .4 if z < 0 else .335
        lathe_into(bm, [(0, 0), (rr, 0), (rr + .025, .025), (rr, .05), (0, .05)], (0, 0, z), 32, GOLD)
    # the crown: one cast boss rising out of the shoulder, its strike pad flush at 0.40 (19.85)
    lathe_into(bm, [(0, .3), (.23, .3), (.21, .34), (.17, .37), (.15, .385), (.14, .395), (.115, .4), (0, .4)],
               (0, 0, 0), 28, GOLD)
    # the gudgeon pins (BellPinZ - 19.45 = 0.2 over the centre): a cast boss on each shoulder, an iron pin through it
    zp = BellPinZ - 19.45
    for sx in (-1, 1):
        lathe_into(bm, [(0, -.27), (.075, -.27), (.09, -.29), (.09, -.36), (.07, -.38), (0, -.38)], (0, 0, zp), 16, GOLD,
                   axis=(-sx, 0, 0))
        tube(bm, (sx * .3, 0, zp), (sx * (BellPin + .07), 0, zp), .032, 10, IRON)
        lathe_into(bm, [(0, 0), (.045, 0), (.05, .02), (.04, .035), (0, .035)], (sx * (BellPin + .07), 0, zp), 12, IRON,
                   axis=(sx, 0, 0))
    # the clapper: an iron shank from the crown's underside, its ball inside the mouth (0.06 over the lip)
    tube(bm, (0, 0, .34), (0, 0, -.22), .028, 6, IRON)
    ball(bm, (0, 0, -.3), .1, 14, 8, GOLD)
    return bm


def levers(col):
    src = {}
    src["lever"] = z3.obj("Z3 chime lever (mesh)", lever_mesh(), col, SLOTS)
    src["catch"] = z3.obj("Z3 chime catch (mesh)", catch_mesh(), col, SLOTS)
    src["bell"] = z3.obj("Z3 chime bell (mesh)", chime_bell_mesh(), col, SLOTS)
    z3.auto_uvs(src["lever"], salt=51)
    z3.auto_uvs(src["catch"], salt=52)
    z3.metal_uvs(src["bell"], "z", Vector((0, 0, 0)), turns=2.0)
    for o in src.values():
        col.objects.unlink(o)
    out, pivots = [], []
    for row in range(Rows):
        for side, x in enumerate(LeverX):
            y0 = row_start(row)
            y1 = y0 + LeverL
            tag = "%d %s" % (row + 1, "west" if side == 0 else "east")
            piv = empty("Z3 chime lever %s (pivot)" % tag, col, (x, y0, TopY - LeverThick / 2))
            pivots.append(piv)
            lv = instance(src["lever"], "Z3 chime lever %s" % tag, col, Matrix.Identity(4))
            lv.parent = piv
            ct = instance(src["catch"], "Z3 chime lever %s catch" % tag, col, Matrix.Translation((x, y0 + .2, TopY)))
            # the bell turns on its pins (12-19): its frame on the pins' axis, the bell 0.2 under it
            bp = empty("Z3 chime bell %s (pivot)" % tag, col, (x, y1 - .4, BellPinZ))
            bl = instance(src["bell"], "Z3 chime bell %s" % tag, col, Matrix.Translation((0, 0, 19.45 - BellPinZ)))
            bl.parent = bp
            out += [lv, ct, bl]
    return out, pivots, src


def build(col=None):
    col = col or collection("Z3 top and hammers")
    parts = {"walks": walks(col), "row_beams": row_beams(col), "kerbs": kerbs_and_rails(col), "net": net(col)}
    parts["levers"], pivots, src = levers(col)
    return col, parts, pivots, src


def strike(pivots, which):
    """Pose: lever index `which` struck (its north end down LeverDrop)."""
    pivots[which].rotation_euler = (-math.radians(LeverDrop), 0, 0)


if __name__ == "__main__":
    a = args()
    fresh()
    col, parts, pivots, src = build()
    save("ct_z3_hammers")
    if "stills" in a:
        S = z3.still
        lv = parts["levers"]
        # cell crops: one lever (row 3 west) from the side, a struck one, the catches, a chime bell, a row beam, the net
        only([lv[6]], lambda: render(S("lever"), (-1.0, 31.5, 21.6), 270, 4, 6.6, 50, 1100, 500))
        compare(z3.ref("lever"), S("lever"), S("lever_compare"))
        strike(pivots, 4)
        only([lv[12], lv[14]], lambda: render(S("lever_struck"), (-1.0, 37.8, 20.6), 270, 6, 6.0, 50, 900, 700))
        compare(z3.ref("lever_struck"), S("lever_struck"), S("lever_struck_compare"))
        pivots[4].rotation_euler = (0, 0, 0)
        only([lv[1], lv[2]], lambda: render(S("chime_bell"), (-1.0, 27.2, 19.9), 290, 8, 3.6, 50, 700, 800))
        compare(z3.ref("chime_bell"), S("chime_bell"), S("chime_bell_compare"))
        only([lv[1]], lambda: render(S("catches"), (-1.0, 23.7, 22.1), 330, 25, 2.6, 50, 800, 700))
        compare(z3.ref("catches"), S("catches"), S("catches_compare"))
        only(parts["row_beams"] + [lv[6], lv[9]], lambda: render(S("rope_beam"), (0.0, 29.0, 21.3), 205, 20, 9.5, 50, 1100, 600))
        compare(z3.ref("rope_beam"), S("rope_beam"), S("rope_beam_compare"))
        only(parts["net"], lambda: render(S("net_frame"), (0.0, 27.0, 19.0), 320, 32, 9.0, 50, 1000, 700))
        compare(z3.ref("net_frame"), S("net_frame"), S("net_frame_compare"))
        only(parts["walks"], lambda: render(S("wood_floor"), (-12.0, 20.5, 22.0), 330, 30, 8.0, 50, 1000, 650))
        compare(z3.ref("wood_floor"), S("wood_floor"), S("wood_floor_compare"))
        only(parts["kerbs"], lambda: render(S("rail"), (-6.0, 23.4, 22.6), 340, 12, 6.0, 50, 1000, 650))
        compare(z3.ref("rail"), S("rail"), S("rail_compare"))
        strike(pivots, 2)
        all_ = [o for v in parts.values() for o in v]
        only(all_, lambda: render(S("top"), (0.0, 37.0, 21.0), 135, 32, 46, 40, 1400, 1000))
        print("[ct_z3_hammers] tris", {k_: tris_of(v) for k_, v in parts.items()},
              "one lever", tris_of([src["lever"]]), "catch", tris_of([src["catch"]]), "bell", tris_of([src["bell"]]))

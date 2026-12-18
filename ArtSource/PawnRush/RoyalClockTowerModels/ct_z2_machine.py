"""Royal clock tower Z2 (ct-lower, R1098): the machine room ② (RoyalClockTowerBuilder.MachineRoom, .Devices Drums,
RoyalClockTowerTimes, WindingDrum), A04 - with A05's clockwork placed in the escapement's frame.

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python ct_z2_machine.py

  - the winding drums (three, lying north-south over the weight shaft, axis (x -6, z 8.5), 3 m across, 8 m long; their
    round top is walked and ridden): "Z2 winding drum N" (still: the core round the arbor) and its child
    "Z2 winding drum N staves" (what WindingDrum turns about the drum's axis, Unity z = Blender y): A04's drum - oak staves
    with grooves, brass bands with rivets at the ends and inside, the rope wound in two lays between them. Nothing stands
    more than 0.06 m off the 1.5 m radius (the walked round face);
  - the bearing blocks between the drums (walked tops at 10): A04's bearing - a stone pedestal under a brass cap, brass
    bushings round the arbor - on their oak cross beams (iron straps) out to the shaft's side;
  - the arbor through the drums, its collars; the north platform (stone, its deck at 10);
  - the cranks (one a drum, off its south quarter): A04's crank shaft (brass, collars, the pinion by the drum) and crank
    wheel (brass rim, six spokes, rivets); the handle is its own object ("Z2 crank handle N": one slot, WindingDrum
    recolours it);
  - the clockmakers' floor (7.5) east of the shaft: oak boards, its edge band with gold rivets along the shaft, joists
    under it; the rail along the shaft (A02's rail, open where the crank shafts pass); A04's well rail round the
    pendulum's floor slot (stone kerb, brass posts, oak rails on its north and south sides, clear of the rod's swing);
  - the escapement's frame (the builder's four solid posts and its top) in oak, A05's escapement on the escape wheel,
    A05's centre wheel and striking wheel on theirs, A05's spring barrel and strike cluster beside them;
  - A04's clockmakers' benches along the east wall and by the north platform (A11's props go on them: ct_z2_props.py).
The people's spots (the three clockmakers at the cranks, the one at the escapement) are left empty.
Writes ct_z2_machine.blend, stills/z2/machine_*.png.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ct_kit as k   # noqa: E402
import ct_z2_common as z   # noqa: E402
import ct_z2_ref as R   # noqa: E402
import ct_z2_stair as st   # noqa: E402
import ct_z2_gears as gr   # noqa: E402
import bpy   # noqa: E402
import bmesh   # noqa: E402
from mathutils import Matrix, Vector   # noqa: E402

DR = R.DrumD * .5          # 1.5
AXIS_X, AXIS_Z = R.DrumX, R.DrumY
WEST = Matrix.Rotation(-math.pi / 2, 4, "Z")    # a gears' piece facing west (its axle along x)


# ------------------------------------------------------------------ the drums

def rope_lay(m, y0, y1, rc=R.RopeR, rt=.065, seg=20, rseg=8):
    """The weight's rope wound on the drum (12-16): one helix of rope from y0 to y1 at rc round the axis (y). Its coil is
    on the west side (-x, at the axis' height) at y = +-(L/2 - RopeEnd), where the drum's fall (z2_weight_rope) leaves it
    (drums 1, 2 at their north end, 3 at its south): the pitch puts a whole number of turns between the two. Turning with
    the staves, the coils travel along the drum as a rope being wound on does. The texture: rope_path's."""
    yt = R.DrumL / 2 - R.RopeEnd
    turns = round(2 * yt / .135)
    pitch = 2 * yt / turns
    th0 = math.pi - math.tau * (yt - y0) / pitch          # theta(y) = th0 + tau (y - y0) / pitch: pi at y = +-yt
    n = int(round((y1 - y0) / pitch * seg))
    pts = []
    for i in range(n + 1):
        y = y0 + (y1 - y0) * i / n
        th = th0 + math.tau * (y - y0) / pitch
        pts.append((rc * math.cos(th), y, rc * math.sin(th)))
    z.rope_path(m, pts, rt, rseg=rseg)


def crown(m, L=R.DrumL):
    """The crown wheel on the drum's south end (12-16): a brass ring on the flange and CrownTeeth teeth standing south
    off it, one at +x (the crank's pinion) at the clock's zero - the pinion's gap meets it there."""
    face = -(L / 2 + .08)                                # the flange's outer face
    z.tube(m, (0, face + .005, 0), (0, face - .06, 0), R.CrownR - .1, R.CrownR + .1, "brass", seg=96, bev=.01)
    pitch = math.tau * R.CrownR / R.CrownTeeth
    for kk in range(R.CrownTeeth):
        a = math.tau * kk / R.CrownTeeth
        z.obox(m, (R.CrownR * math.cos(a), face - .06 - .05 + .005, R.CrownR * math.sin(a)), (.2, .11, pitch * .5), "brass",
               mx_rot=Matrix.Rotation(-a, 4, "Y"), bev=.012, seg=1)


def drum_staves(m, L=R.DrumL, r=DR, seed=0):
    """In the drum's frame (origin its middle, axis along y): staves, bands, the rope's lay, the crown wheel."""
    rng = random.Random(seed)
    n = 18
    ya, yb = -L / 2, L / 2
    # staves: boards round the axis, a groove between each
    for i in range(n):
        a = math.tau * (i + .5) / n
        w = 2 * r * math.sin(math.pi / n) - .03
        c = Vector((math.cos(a) * (r - .06), 0, math.sin(a) * (r - .06)))
        rot = Matrix.Rotation(-a + math.pi / 2, 4, "Y")
        z.obox(m, c, (w, L - .02, .12), "wood", mx_rot=rot, bev=.025, seg=2, grain=(0, 1, 0))
    # the end faces (A04): brass flanges over the whole end, a rivet ring near the rim, a boss round the arbor
    for sg in (-1, 1):
        fr = z.frame((0, sg * (L / 2 - .02), 0), (0, sg, 0))
        z.lathe(m, [(0, 0), (r - .02, 0), (r + .03, .03), (r + .03, .07), (r - .05, .1), (0, .1)], "brass", fr, seg=48)
        z.lathe(m, [(0, 0), (.5, 0), (.5, .06), (.38, .13), (.22, .15), (0, .15)], "brass",
                z.frame((0, sg * (L / 2 + .07), 0), (0, sg, 0)), seg=32)
        for j in range(14):
            a = math.tau * j / 14
            z.dome(m, (math.cos(a) * (r - .22), sg * (L / 2 + .08), math.sin(a) * (r - .22)), (0, sg, 0), .06, .035,
                   "gold", seg=8)
    # brass bands at the ends; rivets round them (12-16: the middle band went - the weight's rope leaves the lay there)
    for yb_ in (ya + .18, yb - .18):
        z.tube(m, (0, yb_ - .17, 0), (0, yb_ + .17, 0), r - .1, r + .05, "brass", seg=48, bev=.02)
        for j in range(16):
            a = math.tau * (j + .5) / 16
            nrm = Vector((math.cos(a), 0, math.sin(a)))
            z.dome(m, nrm * (r + .05) + Vector((0, yb_, 0)), nrm, .035, .012, "gold", seg=6)
    # the rope's lay (A04: thick coils from band to band; 12-16: one helix, no longer rings - see rope_lay)
    rope_lay(m, ya + .45, yb - .45)
    crown(m, L)


def drum_core(m, L=R.DrumL, r=DR):
    """The still part: the oak core under the staves (what shows between them) round the arbor."""
    z.lathe(m, [(0, -L / 2 + .05), (r - .1, -L / 2 + .05), (r - .1, L / 2 - .05), (0, L / 2 - .05)], "walnut",
            Matrix.Rotation(-math.pi / 2, 4, "X"), seg=24, uv="planar")


def drums(col):
    out = []
    for i in range(R.Drums):
        m = z.Mesh()
        drum_core(m)
        root = m.obj("Z2 winding drum %d" % (i + 1), col)
        root.location = (AXIS_X, R.DrumMid(i), AXIS_Z)
        m = z.Mesh()
        drum_staves(m, seed=i)
        sv = m.obj("Z2 winding drum %d staves" % (i + 1), col)
        sv.parent = root
        out += [root, sv]
    return out


# ------------------------------------------------------------------ bearings, arbor, north platform

def bearing(m, x, y0, y1, top, bottom):
    """A04's bearing: a stone pedestal (relief courses), a brass cap (its top the walked face), brass bushings."""
    hw = R.BearingHalf
    z.box(m, x - hw + .04, x + hw - .04, y0 + .04, y1 - .04, bottom, top - .2, "stone", bev=0)
    for side in (-1, 1):
        z.ashlar(m, "x", x - hw + .04, x + hw - .04, bottom, top - .22, y0 + .04 if side < 0 else y1 - .04, side, 3 + side,
                 course_h=.42, lmin=.36, lmax=.62, depth=.05)
    for side in (-1, 1):
        z.ashlar(m, "y", y0 + .04, y1 - .04, bottom, top - .22, x + side * (hw - .04), side, 7 + side, course_h=.42,
                 lmin=.36, lmax=.62, depth=.05)
    # the cap: a brass plate with rounded edges and rivets, its top at `top`
    z.box(m, x - hw - .03, x + hw + .03, y0 - .03, y1 + .03, top - .22, top, "brass", bev=.06, seg=3)
    for xx in (x - hw + .08, x + hw - .08):
        for yy in (y0 + .08, y1 - .08):
            z.dome(m, (xx, yy, top), (0, 0, 1), .035, .012, "gold", seg=6)
    # bushings round the arbor on both faces
    for yy, s in ((y0, -1), (y1, 1)):
        z.tube(m, (x, yy, AXIS_Z), (x, yy + s * .1, AXIS_Z), .19, .34, "brass", seg=28, bev=.02)
        for j in range(8):
            a = math.tau * j / 8
            z.dome(m, (x + .27 * math.cos(a), yy + s * .1, AXIS_Z + .27 * math.sin(a)), (0, s, 0), .03, .02, "gold", seg=6)


def cross_beam(m, y):
    """The bearing's cross beam (the builder's picture: x -16 .. -2, z 8 .. 8.5): oak, iron straps."""
    z.box(m, R.X0, R.ShaftX1, y - .25, y + .25, AXIS_Z - .5, AXIS_Z, "wood", bev=.04, seg=2, grain=(1, 0, 0))
    for x in (R.X0 + .8, -11.0, -8.5, -3.6, R.ShaftX1 - .6):
        z.box(m, x - .09, x + .09, y - .28, y + .28, AXIS_Z - .53, AXIS_Z + .02, "iron", bev=.015)
        for yy in (y - .28, y + .28):
            z.dome(m, (x, yy, AXIS_Z - .25), (0, 1 if yy > y else -1, 0), .03, .02, "gold", seg=6)


def arbor(m):
    y0, y1 = R.DrumZ0 - .8, R.P1Z0 + .8
    z.cyl(m, (AXIS_X, y0, AXIS_Z), (AXIS_X, y1, AXIS_Z), .175, "iron", seg=16)
    for yy in (y0, y1):
        z.lathe(m, [(0, 0), (.28, 0), (.28, .1), (.2, .16), (0, .17)], "brass",
                z.frame((AXIS_X, yy, AXIS_Z), (0, -1 if yy < 30 else 1, 0)), seg=18)


def north_platform(m):
    x0, x1, y0, y1 = R.P1X0, R.P1X1, R.P1Z0, R.Z1
    z.box(m, x0 + .05, x1 - .05, y0 + .05, y1, 0, R.DeckY - .4, "stone", bev=0)
    z.ashlar(m, "x", x0, x1, 0, R.DeckY - .4, y0 + .05, -1, 61, course_h=.62, lmin=.8, lmax=1.4, depth=.06)
    z.ashlar(m, "y", y0, y1, 0, R.DeckY - .4, x1 - .05, +1, 62, course_h=.62, lmin=.8, lmax=1.4, depth=.06)
    st.deck(m, x0, x1, y0, y1, R.DeckY, .4, 63, plank_dir="x")


# ------------------------------------------------------------------ the cranks

def clock_barrel(m):
    """A clock barrel (12-16) in its frame (axis along y, the builder's "CT clock barrel N"): an oak core with the clock's
    fall wound on it (a helix at ClockR, its coil on the east side - +x, the axis' height - at y = 0, where the fall leaves
    it downwards), plain brass flanges (no teeth: nothing here for them to mesh with) with iron straps and gold rivets
    that show it turning."""
    rc, rt, half = R.ClockR, .055, .3
    z.lathe(m, [(0, -half + .04), (rc - rt, -half + .04), (rc - rt, half - .04), (0, half - .04)], "walnut",
            Matrix.Rotation(-math.pi / 2, 4, "X"), seg=24, uv="planar")
    pitch = .115
    y0, y1 = -half + .1, half - .1
    th0 = -math.tau * (0 - y0) / pitch
    n = int(round((y1 - y0) / pitch * 16))
    z.rope_path(m, [(rc * math.cos(th0 + math.tau * (y0 + (y1 - y0) * i / n - y0) / pitch), y0 + (y1 - y0) * i / n,
                     rc * math.sin(th0 + math.tau * (y0 + (y1 - y0) * i / n - y0) / pitch)) for i in range(n + 1)], rt)
    rf = rc + .15
    for sg in (-1, 1):
        y0 = half - .04 if sg > 0 else -half
        z.lathe(m, [(0, 0), (rf - .02, 0), (rf, .02), (rf - .02, .04), (0, .04)], "brass",
                Matrix.Translation((0, y0, 0)) @ Matrix.Rotation(-math.pi / 2, 4, "X"), seg=32)
        for j in range(6):
            a = math.tau * j / 6
            z.obox(m, (math.cos(a) * (rf - .02) / 2, sg * (half + .012), math.sin(a) * (rf - .02) / 2),
                   (rf - .06, .025, .05), "iron", mx_rot=Matrix.Rotation(-a, 4, "Y"), bev=.008, seg=1)
            z.dome(m, (.92 * rf * math.cos(a), sg * (half + .025), .92 * rf * math.sin(a)), (0, sg, 0), .028, .018,
                   "gold", seg=6)
    z.cyl(m, (0, -half - .08, 0), (0, half + .08, 0), .07, "iron", seg=12)


def clock_shafts(m):
    """The clock barrels' shafts (12-16): iron, from each barrel to its cross beam, in a brass plummer block on the beam
    (one block a beam: drums 2 and 3 share theirs)."""
    for i in range(R.Drums):
        za, zb = R.rope_z(i), R.clock_beam_z(i)
        sg = 1 if zb > za else -1
        z.cyl(m, (R.ClockX, za + sg * .38, R.ClockY), (R.ClockX, zb + sg * .1, R.ClockY), .06, "iron", seg=12)
    for zb in sorted({round(R.clock_beam_z(i), 3) for i in range(R.Drums)}):
        x, top = R.ClockX, AXIS_Z
        z.box(m, x - .2, x + .2, zb - .2, zb + .2, top, R.ClockY - .02, "brass", bev=.03, seg=2)
        z.lathe(m, [(0, -.2), (.13, -.2), (.13, .2), (0, .2)], "brass",
                Matrix.Translation((x, zb, R.ClockY)) @ Matrix.Rotation(-math.pi / 2, 4, "X"), seg=20)
        for xx in (x - .15, x + .15):
            z.dome(m, (xx, zb + .14, R.ClockY - .02), (0, 0, 1), .03, .015, "gold", seg=6)


def crank_wheel(m, c, r=.55):
    """A04's crank wheel, axis along x at c: brass rim with rivets, six spokes, hub."""
    z.gear(m, c, (1, 0, 0), r, 0, .09, "brass", rim=.09, hub=.1, spokes=6, spoke_w=.05)
    for j in range(12):
        a = math.tau * (j + .5) / 12
        z.dome(m, Vector(c) + Vector((.05, math.cos(a) * (r - .05), math.sin(a) * (r - .05))), (1, 0, 0), .025, .015, "gold",
               seg=6)
    z.ball(m, Vector(c) + Vector((.06, 0, 0)), .08, "brass", seg=12)


def crank_shaft(m, y, x0, x1, zc=AXIS_Z):
    """A04's crank shaft from its pinion (x0, on the drum's crown wheel) to the wheel (x1): brass, collars, the pinion
    (12-16: PinionTeeth on the crown's pitch, a gap facing the crown - north, +y - at the clock's zero)."""
    z.cyl(m, (x0 - .12, y, zc), (x1, y, zc), .1, "brass", seg=16)
    for xx in (x0 + .55, (x0 + x1) / 2, x1 - .3):
        z.tube(m, (xx - .06, y, zc), (xx + .06, y, zc), .08, .16, "brass", seg=18, bev=.02)
    rp = math.tau * R.CrownR / R.CrownTeeth * R.PinionTeeth / math.tau       # the pinion's pitch radius
    z.gear(m, (x0, y, zc), (1, 0, 0), rp + .045, R.PinionTeeth, .14, "brass", rim=.08, hub=.1, spokes=0, tooth_h=.09,
           boss=False, spin=math.pi / R.PinionTeeth)
    z.tube(m, (x0 - .12, y, zc), (x0 - .07, y, zc), .1, .15, "brass", seg=18, bev=.015)


def handle(c):
    """The crank's handle (WindingDrum recolours it): a turned grip on its pin, one slot."""
    m = z.Mesh()
    z.lathe(m, [(0, 0), (.08, 0), (.1, .06), (.1, .38), (.08, .44), (0, .45)], "wood", z.frame((-.225, 0, 0), (1, 0, 0)),
            seg=16)
    return m


# ------------------------------------------------------------------ the clockmakers' floor, its rail, the well

def clockmakers_floor(m, seed=71):
    x0, x1, y0, y1 = R.ShaftX1, R.X1, R.Z0, R.Z1
    top = R.MachineY
    sx0, sx1, sy0, sy1 = -R.FloorSlotX, R.FloorSlotX, R.FloorSlotZ0, R.FloorSlotZ1
    rng = random.Random(seed)
    # the edge band along the shaft (A02's border with gold rivets)
    z.box(m, x0, x0 + .2, y0, y1, top - .5, top, "wood", bev=.03, seg=2, grain=(0, 1, 0))
    n = int((y1 - y0) / .8)
    for i in range(n + 1):
        z.dome(m, (x0, y0 + .2 + (y1 - y0 - .4) * i / n, top - .25), (-1, 0, 0), .04, .025, "gold", seg=8)
    # boards running east-west
    pw = .42
    y = y0
    while y < y1 - .02:
        yb = min(y + pw, y1)
        x = x0 + .2 - rng.uniform(0, 1.4)
        while x < x1:
            L = rng.uniform(1.8, 3.0)
            xa, xb = max(x, x0 + .2), min(x + L, x1)
            spans = [(xa, xb)]
            if yb > sy0 - .12 and y < sy1 + .12:
                spans = [(a, b) for a, b in ((xa, min(xb, sx0 - .12)), (max(xa, sx1 + .12), xb)) if b - a > .1]
            for a, b in spans:
                z.relief(m, a + .006, b - .006, y + .008, yb - .008, top - .1, top, (0, 0, 1), "wood", bev=.014,
                         uv="planar", grain=(1, 0, 0))
            x += L
        y = yb
    # the underside (the ground floor's ceiling) and joists
    for (a, b, c_, d) in ((x0 + .2, x1, y0, sy0), (x0 + .2, x1, sy1, y1), (x0 + .2, sx0, sy0, sy1), (sx1, x1, sy0, sy1)):
        z.box(m, a, b, c_, d, top - .5, top - .1, "wood", bev=0, grain=(1, 0, 0))
    yj = y0 + 1.5
    while yj < y1 - 1:
        if not (sy0 - .4 < yj < sy1 + .4):
            z.box(m, x0 + .2, x1, yj - .15, yj + .15, top - .85, top - .5, "wood", bev=.03, seg=2, grain=(1, 0, 0))
        yj += 3.0
    # the slot's lining: a stone kerb round the hole, flush (A04's well)
    k_ = .12
    for (a, b, c_, d) in ((sx0 - k_, sx1 + k_, sy0 - k_, sy0), (sx0 - k_, sx1 + k_, sy1, sy1 + k_),
                          (sx0 - k_, sx0, sy0, sy1), (sx1, sx1 + k_, sy0, sy1)):
        z.box(m, a, b, c_, d, top - .5, top, "stone", bev=.03, seg=2, uv="stone")


def well_rail(m, h=1.0):
    """A04's well rail round the floor slot: brass posts at the corners, oak rails on the north and south sides only (the
    rod swings east-west in the slot)."""
    top = R.MachineY
    sx, sy0, sy1 = R.FloorSlotX + .14, R.FloorSlotZ0 - .2, R.FloorSlotZ1 + .2
    for x in (-sx, sx):
        for y in (sy0, sy1):
            z.box(m, x - .1, x + .1, y - .1, y + .1, top, top + .1, "brass", bev=.02)
            z.cyl(m, (x, y, top + .1), (x, y, top + h), .06, "brass", seg=14)
            z.tube(m, (x, y, top + .35), (x, y, top + .41), .055, .085, "brass", seg=14)
            z.box(m, x - .08, x + .08, y - .08, y + .08, top + h - .02, top + h + .06, "brass", bev=.02)
            z.ball(m, (x, y, top + h + .15), .1, "brass", seg=14)
    for y in (sy0, sy1):
        for zz, hh in ((top + h - .12, .12), (top + .45, .08)):
            z.box(m, -sx + .06, sx - .06, y - .05, y + .05, zz - hh / 2, zz + hh / 2, "wood", bev=.025, seg=2,
                  grain=(1, 0, 0))


def shaft_rail(m):
    """A02's rail along the shaft (the builder's block x -2 .. -1.7), open 0.8 m where each crank shaft passes."""
    xr = R.ShaftX1 + .15
    cuts = [R.crank_z(i) for i in range(R.Drums)]
    y = R.Z0 + .1
    for c in cuts + [R.Z1 - .1 + .4]:
        b = min(c - .4, R.Z1 - .1)
        st.balustrade(m, (xr, y, R.MachineY), (xr, b, R.MachineY))
        y = c + .4


# ------------------------------------------------------------------ the escapement's frame and the clockwork

def escapement_frame(m):
    top = R.MachineY + 4.0
    for x in (1.5, 9.6):
        for y in (28.0, 43.6):
            z.box(m, x, x + .4, y, y + .4, R.MachineY, top, "wood", bev=.05, seg=2, grain=(0, 0, 1))
            z.box(m, x - .06, x + .46, y - .06, y + .46, R.MachineY, R.MachineY + .25, "stone", bev=.05, seg=2, uv="stone")
            for (dx, dy, n) in ((.2, -.0, (0, -1, 0)), (.2, .4, (0, 1, 0)), (0, .2, (-1, 0, 0)), (.4, .2, (1, 0, 0))):
                for zz in (R.MachineY + .6, top - .4):
                    z.dome(m, (x + dx, y + dy, zz), n, .05, .03, "gold", seg=8)
    # the top: a timber frame (the builder's picture slab, x 1.3 .. 10.2, y 27.8 .. 44.2, 11.5 .. 11.75)
    x0, x1, y0, y1 = 1.3, 10.2, 27.8, 44.2
    z0, z1 = top, top + .25
    for (a, b, c_, d, g) in ((x0, x1, y0, y0 + .5, (1, 0, 0)), (x0, x1, y1 - .5, y1, (1, 0, 0)),
                             (x0, x0 + .5, y0 + .5, y1 - .5, (0, 1, 0)), (x1 - .5, x1, y0 + .5, y1 - .5, (0, 1, 0))):
        z.box(m, a, b, c_, d, z0, z1, "wood", bev=.04, seg=2, grain=g)
    for x in (5.2, 8.0):   # clear of the escapement's head (x 4) and the wheels' frames (x 6.4)
        z.box(m, x - .2, x + .2, y0 + .5, y1 - .5, z0 + .02, z1 - .02, "wood", bev=.03, seg=2, grain=(0, 1, 0))


def clockwork(m):
    gr.escapement(m, Matrix.Translation((4.0, 36.0, R.MachineY)) @ WEST, h=3.9, r=1.3, w=3.3)
    gr.centre_wheel(m, Matrix.Translation((6.4, 33.0, R.MachineY)) @ WEST, 1.8)
    gr.striking_wheel(m, Matrix.Translation((6.4, 40.0, R.MachineY)) @ WEST, 1.8)
    gr.spring_barrel(m, Matrix.Translation((8.7, 30.6, R.MachineY)) @ WEST, .9)
    gr.strike_cluster(m, Matrix.Translation((8.8, 41.4, R.MachineY)) @ WEST, 2.6)


# ------------------------------------------------------------------ the benches (A04)

def bench(m, mx, L=2.0, D=.9, H=1.0, props=True):
    """A04's clockmaker's bench in its frame (front towards -y, standing on z 0): a thick oak top, legs with gold shoes,
    a stretcher, a drawer under the top, a chest of three drawers on the right with brass pulls, a brass vise on the
    left front."""
    R3 = mx.to_3x3().to_4x4()
    P = lambda x, y, zz: mx @ Vector((x, y, zz))
    z.obox(m, P(0, 0, H - .09), (L + .06, D + .06, .18), "wood", mx_rot=R3, bev=.05, seg=2,
           grain=mx.to_3x3() @ Vector((1, 0, 0)))
    for x in (-L / 2 + .13, L / 2 - .13):
        for y in (-D / 2 + .12, D / 2 - .12):
            z.obox(m, P(x, y, (H - .18) / 2 + .07), (.2, .2, H - .24), "wood", mx_rot=R3, bev=.035, seg=2)
            z.obox(m, P(x, y, .07), (.27, .27, .14), "gold", mx_rot=R3, bev=.03, seg=2)
    z.obox(m, P(0, D / 2 - .1, .3), (L - .3, .08, .1), "wood", mx_rot=R3, bev=.02, seg=1)
    z.obox(m, P(-L / 2 + .12, 0, .3), (.08, D - .3, .1), "wood", mx_rot=R3, bev=.02, seg=1)
    # the apron's drawer
    z.obox(m, P(-.15, -D / 2 + .03, H - .23), (.8, .06, .16), "wood", mx_rot=R3, bev=.02, seg=2)
    z.obox(m, P(-.15, -D / 2 - .01, H - .23), (.16, .04, .05), "brass", mx_rot=R3, bev=.015, seg=1)
    # the chest of drawers
    cx = L / 2 - .45
    z.obox(m, P(cx, 0, (H - .18) / 2 + .12), (.75, D - .1, H - .4), "wood", mx_rot=R3, bev=.03, seg=2)
    for j in range(3):
        zz = .3 + j * .19
        z.obox(m, P(cx, -D / 2 + .03, zz), (.62, .05, .16), "wood", mx_rot=R3, bev=.02, seg=2)
        z.lathe(m, [(0, 0), (.06, 0), (.07, .03), (0, .04)], "brass", z.frame(P(cx, -D / 2 + .005, zz),
                                                                             mx.to_3x3() @ Vector((0, -1, 0))), seg=12)
    # the vise
    vx = -L / 2 + .3
    z.obox(m, P(vx, -D / 2 + .05, H + .1), (.26, .2, .2), "brass", mx_rot=R3, bev=.03, seg=2)
    z.obox(m, P(vx, -D / 2 - .08, H - .02), (.24, .1, .3), "brass", mx_rot=R3, bev=.03, seg=2)
    z.cyl(m, P(vx, -D / 2 - .13, H - .05), P(vx, -D / 2 - .4, H - .05), .025, "brass", seg=8)
    z.cyl(m, P(vx - .14, -D / 2 - .4, H - .05), P(vx + .14, -D / 2 - .4, H - .05), .02, "brass", seg=8)
    if props:
        # A04's bench top: two gears, a coil spring, a little ring
        for (x, y, r, n) in ((.25, .1, .22, 14), (.62, .02, .13, 10)):
            z.gear(m, P(x, y, H + .03), mx.to_3x3() @ Vector((0, 0, 1)), r, n, .05, "brass", rim=.04, hub=.04, spokes=4,
                   spoke_w=.035, tooth_h=.04)
        coil = [Vector((.12 * math.cos(t), .12 * math.sin(t), t / (math.tau) * .045)) for t in
                (math.tau * 6 * i / 96 for i in range(97))]
        for p0, p1 in zip(coil, coil[1:]):
            z.cyl(m, P(*(p0 + Vector((.7, .3, H)))), P(*(p1 + Vector((.7, .3, H)))), .012, "brass", seg=5, caps=False)
        z.tube(m, P(-.2, .15, H), P(-.2, .15, H + .03), .05, .09, "brass", seg=14)


def benches(m):
    """Along the east wall facing west, and by the north platform facing south."""
    face_west = Matrix.Rotation(-math.pi / 2, 4, "Z")      # front (-y) -> -x (west), towards the room
    for y in (22.6, 49.6):
        bench(m, Matrix.Translation((R.X1 - .55, y, R.MachineY)) @ face_west, L=2.2, D=1.0)
    bench(m, Matrix.Translation((9.4, R.Z1 - .6, R.MachineY)), L=2.2, D=1.0)   # front (-y): south


# ------------------------------------------------------------------ the whole room

def build():
    col = z.collection("machine room")
    objs = []
    objs += drums(col)
    m = z.Mesh()
    for i in range(R.Drums - 1):
        y0 = R.BearingStart(i)
        bearing(m, AXIS_X, y0, y0 + R.Bearing, R.DeckY, AXIS_Z - .5)
        cross_beam(m, y0 + R.Bearing / 2)
    arbor(m)
    objs.append(m.obj("Z2 drums' bearings and arbor", col))
    m = z.Mesh()
    north_platform(m)
    objs.append(m.obj("Z2 drums' north platform", col))
    # the weights' clock barrels (12-16: each its own object, the builder's "CT clock barrel N" - WindingDrum turns it) and
    # their shafts
    for i in range(R.Drums):
        m = z.Mesh()
        clock_barrel(m)
        cb = m.obj("Z2 clock barrel %d" % (i + 1), col)
        cb.location = (R.ClockX, R.rope_z(i), R.ClockY)
        objs.append(cb)
    m = z.Mesh()
    clock_shafts(m)
    objs.append(m.obj("Z2 clock shafts", col))
    # the cranks (12-16): each its own object, its origin on the shaft at the wheel (the builder's "CT crank N") -
    # WindingDrum turns it with the drum; the handle rides it
    for i in range(R.Drums):
        zc = R.crank_z(i)
        m = z.Mesh()
        crank_shaft(m, 0, AXIS_X + R.CrownR - (R.ShaftX1 + .9), 0, 0)
        crank_wheel(m, (0, 0, 0))
        cr = m.obj("Z2 crank %d" % (i + 1), col)
        cr.location = (R.ShaftX1 + .9, zc, AXIS_Z)
        objs.append(cr)
    for i in range(R.Drums):
        h = handle(None).obj("Z2 crank handle %d" % (i + 1), col)
        h.location = (R.ShaftX1 + 1.15, R.crank_z(i), AXIS_Z + .55)
        objs.append(h)
    m = z.Mesh()
    clockmakers_floor(m)
    objs.append(m.obj("Z2 clockmakers' floor", col))
    m = z.Mesh()
    shaft_rail(m)
    well_rail(m)
    objs.append(m.obj("Z2 clockmakers' rails", col))
    m = z.Mesh()
    escapement_frame(m)
    objs.append(m.obj("Z2 escapement frame", col))
    m = z.Mesh()
    clockwork(m)
    objs.append(m.obj("Z2 clockwork", col))
    m = z.Mesh()
    benches(m)
    objs.append(m.obj("Z2 clockmakers' benches", col))
    return objs


def samples():
    col = z.collection("sample drum")
    m = z.Mesh()
    drum_core(m, L=3.2, r=1.0)
    drum_staves(m, L=3.2, r=1.0)
    o = m.obj("Z2 sample drum", col)
    o.location = (300, 0, 1.3)
    m = z.Mesh()
    for x in (-1.2, 1.2):
        pass
    col = z.collection("sample bearing")
    m = z.Mesh()
    bearing(m, 310, -.6, .6, 1.5 + AXIS_Z - .5 + 0, AXIS_Z - .5)
    z.cyl(m, (310, -1.2, AXIS_Z), (310, 1.2, AXIS_Z), .175, "iron", seg=16)
    for o in m.bm.verts:
        o.co.z -= AXIS_Z - .5
    m.obj("Z2 sample bearing", col)
    col = z.collection("sample crank wheel")
    m = z.Mesh()
    crank_wheel(m, (320, 0, 0))
    z.cyl(m, (320, 0, 0), (319.4, 0, 0), .1, "brass", seg=16)
    m.obj("Z2 sample crank wheel", col)
    h = handle(None).obj("Z2 sample handle", col)
    h.location = (320.25, 0, .55)
    col = z.collection("sample crank shaft")
    m = z.Mesh()
    crank_shaft(m, 0, 330, 332.6, 0)
    m.obj("Z2 sample crank shaft", col)
    col = z.collection("sample well")
    m = z.Mesh()
    for o_ in ():
        pass
    sx, sy0, sy1 = R.FloorSlotX, R.FloorSlotZ0, R.FloorSlotZ1
    # a floor patch round the slot, brought beside the tower
    for (a, b, c_, d) in ((-2.2, 2.2, sy0 - 1, sy0 - .12), (-2.2, 2.2, sy1 + .12, sy1 + 1), (-2.2, -sx - .12, sy0 - .12, sy1 + .12),
                          (sx + .12, 2.2, sy0 - .12, sy1 + .12)):
        z.relief(m, a, b, c_, d, R.MachineY - .1, R.MachineY, (0, 0, 1), "wood", bev=.014, uv="planar", grain=(1, 0, 0))
        z.box(m, a, b, c_, d, R.MachineY - .5, R.MachineY - .1, "wood", bev=0)
    k_ = .12
    top = R.MachineY
    for (a, b, c_, d) in ((-sx - k_, sx + k_, sy0 - k_, sy0), (-sx - k_, sx + k_, sy1, sy1 + k_), (-sx - k_, -sx, sy0, sy1),
                          (sx, sx + k_, sy0, sy1)):
        z.box(m, a, b, c_, d, top - .5, top, "stone", bev=.03, seg=2, uv="stone")
    well_rail(m)
    for v in m.bm.verts:
        v.co += Vector((340, -36, -R.MachineY))
    m.obj("Z2 sample well", col)
    col = z.collection("sample bench")
    m = z.Mesh()
    bench(m, Matrix.Translation((350, 0, 0)), L=2.0, D=.9)
    m.obj("Z2 sample bench", col)


def stills():
    k.preview_materials()
    S = z.OUT
    shots = [("drum", (300, 0, 1.2), -62, 12, 9.0, (1000, 800), "A04_drum"),
             ("bearing", (310, 0, .85), 28, 14, 5.0, (800, 800), "A04_bearing"),
             ("crank_wheel", (319.9, 0, .1), 62, 12, 3.4, (800, 900), "A04_crank_wheel"),
             ("crank_shaft", (331.3, 0, 0), 15, 18, 7.5, (1000, 600), "A04_crank_shaft"),
             ("well", (340, 0, .3), 28, 32, 7.0, (900, 800), "A04_well"),
             ("bench", (350, 0, .7), 28, 18, 5.4, (1000, 800), "A04_bench")]
    for name, tgt, yaw, pitch, dist, size, ref in shots:
        z.only("sample " + name.replace("_", " "))
        png = os.path.join(S, "machine_%s.png" % name)
        z.still(png, tgt, yaw, pitch, dist, size=size)
        z.compare(os.path.join(z.REF, ref + ".png"), png, os.path.join(S, "machine_%s_compare.png" % name))
    z.only("machine room")
    png = os.path.join(S, "machine_all.png")
    z.still(png, (2.0, 36, 8.5), 35, 26, 50, size=(1500, 900), lens=45)
    z.compare(os.path.join(z.REF, "C_machine_room.png"), png, os.path.join(S, "machine_all_compare.png"))
    z.show_all()


if __name__ == "__main__":
    z.clear_scene()
    objs = build()
    samples()
    for o in objs:
        print("   ", o.name, k.tris([o]))
    z.report(objs, "machine room")
    stills()
    for c in list(bpy.data.collections):
        if c.name.startswith("Z2 sample"):
            for o in list(c.objects):
                bpy.data.objects.remove(o, do_unlink=True)
            bpy.data.collections.remove(c)
    z.save("ct_z2_machine.blend")

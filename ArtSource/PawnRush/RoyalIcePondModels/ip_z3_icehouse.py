"""The royal ice pond's ice house (빙고, R1120 step 6, zone 3, 2026-12-21): the vault in the east bank - its pond wall above
the bank's coping, the six stone ribs, the end walls' tops and faces, the side stair and the north-west steps down, the
tank's lining and its ice blocks (one static model), and the straw mats (two models, one a side, each riding its grey
mat: a mat that sags into its hatch takes its model with it) - from sheet IP_A02 and the exact concept IPX_08.

    blender -b --factory-startup --python ip_z3_icehouse.py [-- stills] [-- export]

Covers the builder's (RoyalIcePondBuilder.IceHouse) pond / drift / end walls, tank floor, ice blocks, ribs, side stair,
north-west steps (static, on the builder's frame) and every "IP straw mat <row> (pond side | drift side)" (riding it);
their colliders stay. Left grey: the tank's water (the game's water), the hatches' mist and the footprints (the device
switches them).

Numbers (RoyalIcePondTimes): the field VaultMid 44 deg, 5 rows of mats 2.6 m between 6 ribs 0.8 m at r 46.5 (17.8 m,
33.03 .. 54.97 deg), the strip r 43 .. 50, the roof 6.6 (ribs 6.35 .. 6.6, mats 6.44 .. 6.64), the tank floor 0.4 and
water 2.6, the bank's floors 4.4. Below 4.4 the pond side is Z1's bank wall (its face r 42.65, its coping 4.1 .. 4.4 out
to r 42.62): this model's pond wall starts on that coping. The drift behind (r 50 on) is Z1's snow.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ip_kit as k   # noqa: E402
import ip_walls as w   # noqa: E402
import ip_parts as p   # noqa: E402
import ip_z3_kit as z   # noqa: E402
import bpy, bmesh   # noqa: E402
from mathutils import Matrix, Vector   # noqa: E402

COL = "ip z3 ice house"
MAT_COLS = {"pond": "ip z3 mat pond", "drift": "ip z3 mat drift"}
p.DEFAULT = COL
OUT = os.path.join(HERE, "stills", "z3", "icehouse")
BLEND = os.path.join(HERE, "ip_z3_icehouse.blend")
BANK_FBX = os.path.join(HERE, "..", "..", "..", "Assets", "Resources", "RoyalIcePond", "Models", "Bank", "ip_bank.fbx")

C = (0.0, 64.0)
BANK, TOP, TANK_FLOOR, TANK_Y = 4.4, 6.6, .4, 2.6
R0, R1, RUN = 43.0, 50.0, 46.5
MID, MAT_D, RIB_D, ROWS = 44.0, 2.6, .8, 5
PITCH = MAT_D + RIB_D
FIELD = ROWS * PITCH + RIB_D
RIB_TOP = TOP + .08                      # the ribs' stones 8 cm over the walked 6.6 (crowned; their snow on top)
MAT_R = {"pond": R0 + 1.75, "drift": R0 + 5.25}
STAIR_RUN, STAIR_IN, STEPS = 5.0, 43.6, 9


def deg(metres):
    return math.degrees(metres / RUN)


A0, A1 = MID - deg(FIELD * .5), MID + deg(FIELD * .5)
END = deg(.3)


def rib_mid(i):
    return A0 + deg(i * PITCH + RIB_D * .5)


def row_mid(i):
    return A0 + deg(RIB_D + i * PITCH + MAT_D * .5)


def P(r, a, zz=0.0):
    t = math.radians(a)
    return Vector((C[0] + r * math.cos(t), C[1] + r * math.sin(t), zz))


def xy(r, a):
    v = P(r, a)
    return (v.x, v.y)


def ring_frame(r, a, zz=0.0):
    """The builder's Ring(a) at P(r, a): local x radial out, local y along the ring (counter-clockwise), z up."""
    t = math.radians(a)
    m = Matrix.Identity(4)
    m.col[0][:3] = (math.cos(t), math.sin(t), 0.0)
    m.col[1][:3] = (-math.sin(t), math.cos(t), 0.0)
    m.col[2][:3] = (0.0, 0.0, 1.0)
    m.col[3][:3] = P(r, a, zz)
    return m


TURN = Matrix.Rotation(math.radians(-90), 4, "Z")      # ring_frame @ TURN: x clockwise along the ring, y radial out
G = w.JOINT * .5


# ------------------------------------------------------------------ the pond wall and its pilasters

def pond_wall():
    """Above Z1's coping (4.4): the bays between the ribs in the map's tiled stone, a coping under the mats' pond edge,
    and under every rib a pilaster of whole stones standing 10 cm toward the pond (IPX_08)."""
    rng = random.Random(301)
    st = w.Stones()
    cope0 = 6.02
    for i in range(6):
        a = rib_mid(i)
        half = RIB_D * .5 + .06 + (.15 if i in (0, 5) else 0.0)
        shift = (.15 if i == 0 else -.15 if i == 5 else 0.0)      # the end pilasters run on over the end walls
        m = ring_frame(0.0, a) @ TURN
        for za, zb, _c in w.tile_courses(BANK, cope0):
            st.block(m, -half + shift + G, half + shift - G, za + G, zb - G, R0 - .12, R0 + .45, rng, tilt=.12, push=.004)
        if i < 5:
            a_hi, a_lo = rib_mid(i + 1) - deg(RIB_D * .5 + .06), rib_mid(i) + deg(RIB_D * .5 + .06)
            w.tiled_face(st, xy(R0, a_hi), xy(R0, a_lo), BANK, cope0, rng, u0=i * 1.7, v0=BANK)
            p.coping(st, xy(R0, a_hi), xy(R0, a_lo), cope0, 6.42, .05, .45, rng, lo=1.0, hi=1.4)
    return [st.obj("ip ice house pond wall", z.collection(COL), bev=w.TBEV)]


# ------------------------------------------------------------------ the ribs

def ribs():
    """Six ribs, each a band of long stones across the strip (r 42.88 .. 50.04), 0.9 m along the ring, 0.7 m deep (seen
    from inside an open hatch), well rounded on top, a snow cap along each (IPX_08)."""
    rng = random.Random(311)
    st = w.Stones()
    parts = []
    for i in range(6):
        a = rib_mid(i)
        m = ring_frame(0.0, a) @ TURN
        edges = [R0 - .12, 44.9, 46.7, 48.4, R1 + .04]
        hw = RIB_D * .5 + .05
        for j in range(4):
            st.block(m, -hw, hw, 5.95, RIB_TOP, edges[j] + (G if j else 0), edges[j + 1] - (G if j < 3 else 0), rng,
                     tilt=.15, push=.004)
        parts.append(p.snow("ip ice house rib %d snow" % (i + 1), xy(R0 + .02, a), xy(R1 - .1, a), .56, RIB_TOP - .02,
                            .17, 321 + i, droop=.1, over=.03, taper=(False, True), step=.2, flush=True))
    parts.insert(0, st.obj("ip ice house ribs", z.collection(COL), bev=.09, seg=3))
    return parts


# ------------------------------------------------------------------ the end walls

def end_walls():
    """The south-east end wall's face over the strip and the side stair (4.4 .. 6.32) under its top stones (flush with
    the walked 6.6), and the north-west end wall's top over the steps down."""
    rng = random.Random(331)
    st = w.Stones()
    a = A0 - END
    w.tiled_face(st, xy(R0 + .46, a), xy(R1, a), BANK, 6.32, rng, u0=.4, v0=BANK)
    p.span_blocks(st, xy(R0 - .1, a), xy(R1 + .02, a), 6.32, TOP, .03, .27, rng, pieces=5)
    b = A1 + END
    p.span_blocks(st, xy(R1 + .02, b), xy(R0 - .1, b), 6.32, TOP, .03, .27, rng, pieces=5)
    parts = [st.obj("ip ice house end walls", z.collection(COL), bev=w.TBEV)]
    parts.append(p.snow("ip ice house end wall snow", xy(R0 + .2, A0 - END * .5), xy(R1 - .2, A0 - END * .5), .22, TOP,
                        .08, 335, droop=.03, over=.02, flush=True))
    return parts


# ------------------------------------------------------------------ the stairs

def stairs():
    """The side stair up to rib 1 (nine steps outward from r 43.6, 3 m wide, 0.3 - 3.3 m in front of the end wall, the
    stones going down to the bank's floor) and the nine steps down at the north-west end (over 3 m of the ring, r 43 ..
    50), stone treads cut in long pieces, the pond-facing ends in stone."""
    rng = random.Random(341)
    st = w.Stones()
    run, rise = STAIR_RUN / STEPS, (TOP - BANK) / STEPS
    sa = A0 - deg(1.8)
    m = ring_frame(0.0, sa) @ TURN                         # x clockwise (along the stair's width), y outward (its run)
    for kk in range(STEPS):
        r0 = STAIR_IN + kk * run
        top = BANK + (kk + 1) * rise
        cuts = (-1.5, -.45, .6, 1.5) if kk % 2 else (-1.5, .1, 1.5)
        for c0, c1 in zip(cuts, cuts[1:]):
            st.block(m, c0 + G, c1 - G, top - rise + G, top, r0 + G, r0 + run + .03, rng, tilt=.12, push=.004)
        zz = BANK
        while zz < top - rise - .05:                    # the stair's side: its body below each tread
            zb = min(top - rise, zz + .75)
            for side in (-1.5, 1.5):
                lo, hi = (side - .02, side + .25) if side < 0 else (side - .25, side + .02)
                st.block(m, lo + G, hi - G, zz + G, zb - G, r0 + G, r0 + run + .03, rng, tilt=.1, push=.004)
            zz = zb
    snow = []
    for kk in range(1, STEPS, 2):                          # snow left at the back of every other tread (A02)
        r_ = STAIR_IN + (kk + 1) * STAIR_RUN / STEPS - .12
        y_ = BANK + (kk + 1) * rise
        snow.append(p.snow("ip ice house stair snow %d" % kk, xy(r_, sa + deg(1.2)), xy(r_, sa - deg(1.25)), .18, y_,
                           .05, 347 + kk, droop=.02, over=.0, step=.25, flush=True))
    # the north-west steps down, each its own ring piece
    s0, s1 = A1 + END, A1 + deg(3.0)
    drop = (TOP - BANK) / (STEPS + 1)
    for kk in range(STEPS):
        a_, b_ = s0 + (s1 - s0) * kk / STEPS, s0 + (s1 - s0) * (kk + 1) / STEPS
        top = TOP - (kk + 1) * drop
        mm = ring_frame(0.0, b_) @ Matrix.Rotation(math.radians(180), 4, "Z")   # front (-y) faces north-west, x inward
        depth = math.radians(b_ - a_) * R1 + .03
        edges = [R0 - .02, 44.8, 46.6, 48.3, R1]
        for j in range(4):
            st.block(mm, -edges[j + 1] + G, -edges[j] - G, top - drop + G, top, 0.0, depth, rng, tilt=.12, push=.004)
        pm = ring_frame(0.0, b_) @ TURN                    # the pond end of the step's body
        zz = BANK
        while zz < top - drop - .05:
            zb = min(top - drop, zz + .75)
            st.block(pm, 0.0 + G, depth - G, zz + G, zb - G, R0 - .02, R0 + .45, rng, tilt=.1, push=.004)
            zz = zb
    return [st.obj("ip ice house steps", z.collection(COL), bev=w.TBEV)] + snow


# ------------------------------------------------------------------ under the mats: the hatches and the tank

def hatches():
    """Under every row of mats: a timber beam along the ring at r 46.5 between the two mats and a frame along each
    hatch's rib sides (seen once a mat sags)."""
    t = z.Timber(seed=351)
    for row in range(ROWS):
        am = row_mid(row)
        half = MAT_D * .5
        m = ring_frame(RUN, am)
        t.box((-.16, -half - .1, 6.06), (.16, half + .1, 6.42), long=1, m=m)
        for side, r in MAT_R.items():
            mm = ring_frame(r, am)
            for y0 in (-half + .02, half - .2):
                t.box((-1.62, y0, 6.2), (1.62, y0 + .18, 6.42), long=0, m=mm)
    return [t.obj("ip ice house hatch timbers", z.collection(COL), bev=.012)]


def tank():
    """The tank seen down an open hatch, like sheet A02's ice pen: the walls' inner faces in the map's tiled stone from
    just under the water (2.4) to the roof's timbers (6.0), plain stone (world UVs, the same courses) below and on the
    floor; and four floating piles of long ice slabs with rounded edges - two side by side and one laid on them, or one
    with one across it - a few straw sticks crossed on their tops (12-21, the user "시트처럼 다듬어" on A02's ice pen)."""
    col = z.collection(COL)
    rng = random.Random(381)
    rin, rout = R0 + .5, R1 - .5
    wet, hi_z = 3.4, 6.0                                   # stones where a look down a hatch meets the walls
    st = w.Stones()
    n = 8
    for i in range(n):
        t0, t1 = A0 + (A1 - A0) * i / n, A0 + (A1 - A0) * (i + 1) / n
        w.tiled_face(st, xy(rin, t0), xy(rin, t1), wet, hi_z, rng, u0=i * 2.3, v0=TANK_FLOOR)       # viewer outward
        w.tiled_face(st, xy(rout, t1), xy(rout, t0), wet, hi_z, rng, u0=i * 2.5 + 1.1, v0=TANK_FLOOR)
    w.tiled_face(st, xy(rout, A0), xy(rin, A0), wet, hi_z, rng, u0=.7, v0=TANK_FLOOR)
    w.tiled_face(st, xy(rin, A1), xy(rout, A1), wet, hi_z, rng, u0=1.9, v0=TANK_FLOOR)
    parts = [st.obj("ip ice house tank walls", col, bev=w.TBEV)]
    bm = bmesh.new()
    seg = 16
    for r in (rin, rout):
        for i in range(seg):
            t0, t1 = A0 + (A1 - A0) * i / seg, A0 + (A1 - A0) * (i + 1) / seg
            bm.faces.new((bm.verts.new(P(r, t0, TANK_FLOOR)), bm.verts.new(P(r, t1, TANK_FLOOR)),
                          bm.verts.new(P(r, t1, wet + .05)), bm.verts.new(P(r, t0, wet + .05))))
    for a in (A0, A1):
        bm.faces.new((bm.verts.new(P(rin, a, TANK_FLOOR)), bm.verts.new(P(rout, a, TANK_FLOOR)),
                      bm.verts.new(P(rout, a, wet + .05)), bm.verts.new(P(rin, a, wet + .05))))
    for i in range(seg):
        t0, t1 = A0 + (A1 - A0) * i / seg, A0 + (A1 - A0) * (i + 1) / seg
        bm.faces.new((bm.verts.new(P(rin, t0, TANK_FLOOR)), bm.verts.new(P(rout, t0, TANK_FLOOR)),
                      bm.verts.new(P(rout, t1, TANK_FLOOR)), bm.verts.new(P(rin, t1, TANK_FLOOR))))
    inside = P(RUN, MID, 2.0)
    for f in bm.faces:                                     # every face toward the tank's inside
        f.normal_update()
        if f.normal.dot(inside - f.calc_center_median()) < 0:
            f.normal_flip()
    ob = k.new_object("ip ice house tank lining", bm, col, slots=("stone",))
    p.world_uvs(ob, TANK_FLOOR)
    parts.append(ob)

    def slab(bm_, m, c, size, yaw):
        r = bmesh.ops.create_cube(bm_, size=1.0)
        bmesh.ops.scale(bm_, vec=size, verts=r["verts"])
        bmesh.ops.transform(bm_, matrix=m @ Matrix.Translation(c) @ Matrix.Rotation(math.radians(yaw), 4, "Z"),
                            verts=r["verts"])

    sticks = bmesh.new()
    srng = random.Random(391)

    def stick(frame, pos, turn, length=.44, thick=.028):
        r = bmesh.ops.create_cube(sticks, size=1.0)
        bmesh.ops.scale(sticks, vec=(length, thick, thick * (.8 + .4 * srng.random())), verts=r["verts"])
        bmesh.ops.transform(sticks, matrix=frame @ Matrix.Translation(pos) @ turn, verts=r["verts"])

    def straw(frame, size, style):
        """(12-21, the user "어떤건 아예 없거나 어떤 건 박혀 보이는 거 까지") The straw left on a slab, in its own frame:
        none; an X frozen into the top (its sticks two-thirds under the ice); one or two sticks driven in aslant (half of
        each inside); an X frozen into the long side; a single stick lying loose."""
        L, W, H = size
        top, front = H * .5, -W * .5
        if style == "x_frozen":
            x0 = srng.uniform(-.3, .3)
            for t in (35, -35):
                stick(frame, (x0, srng.uniform(-.06, .06), top - .004), Matrix.Rotation(math.radians(t + srng.uniform(-6, 6)), 4, "Z"))
        elif style == "driven":
            for n in range(2):
                pitch = srng.uniform(42, 62)
                stick(frame, (srng.uniform(-.5, .5), srng.uniform(-.2, .2), top),
                      Matrix.Rotation(math.radians(srng.uniform(0, 180)), 4, "Z") @ Matrix.Rotation(math.radians(pitch), 4, "Y"),
                      length=srng.uniform(.6, .74))
        elif style == "side_frozen":
            x0 = srng.uniform(-.4, .4)
            for t in (40, -40):
                stick(frame, (x0, front + .004, srng.uniform(-.05, .08)), Matrix.Rotation(math.radians(t + srng.uniform(-6, 6)), 4, "Y"),
                      length=.36)
        elif style == "loose":
            stick(frame, (srng.uniform(-.4, .4), srng.uniform(-.2, .2), top + .012),
                  Matrix.Rotation(math.radians(srng.uniform(0, 180)), 4, "Z"), length=.5)

    piles = [
        [((-.05, -.45, .14), (1.62, .86, .66), 2), ((.07, .44, .14), (1.54, .84, .64), -3), ((-.14, .0, .79), (1.5, .82, .6), 5)],
        [((0.0, .1, .14), (1.6, .86, .66), 3), ((.12, -.05, .78), (1.44, .8, .58), -6)],
        [((.06, -.44, .14), (1.56, .84, .65), -4), ((-.06, .45, .14), (1.62, .86, .66), 3), ((.12, -.02, .78), (1.48, .8, .6), -6)],
        [((0.0, -.08, .14), (1.62, .86, .65), -2), ((-.1, .04, .77), (1.46, .8, .58), 7)],
    ]
    styles = [["side_frozen", "none", "x_frozen"], ["none", "driven"], ["none", "side_frozen", "loose"], ["x_frozen", "none"]]
    for kk, pile in enumerate(piles):
        a = A0 + deg(4.0 + 4.5 * kk)
        m = ring_frame(45.0 + .9 * (kk % 2), a, TANK_Y) @ Matrix.Rotation(math.radians(rng.uniform(-12, 12)), 4, "Z")
        bb = bmesh.new()
        for (c, size, yaw), style in zip(pile, styles[kk]):
            slab(bb, m, c, size, yaw)
            straw(m @ Matrix.Translation(c) @ Matrix.Rotation(math.radians(yaw), 4, "Z"), size, style)
        ice = k.new_object("ip ice block pile %d" % (kk + 1), bb, col, slots=("ice",))
        p.world_uvs(ice)
        for d in ice.data.uv_layers[0].data:               # the ice tile's cracks at 1.6 m, not 4 m
            d.uv = (d.uv[0] * 2.5, d.uv[1] * 2.5)
        k.bevel(ice, .09, 3)
        ice.data.shade_smooth() if hasattr(ice.data, "shade_smooth") else None
        parts.append(ice)
    tie = k.new_object("ip ice block straw", sticks, col, slots=("straw",))
    p.world_uvs(tie)
    k.bevel(tie, .008, 1)
    parts.append(tie)
    return parts


# ------------------------------------------------------------------ the straw mats (each rides its grey mat)

def mat(side):
    """A straw mat in its grey mat's own frame (x radial, y along the ring, z up; centred - the grey box 3.46 x 0.2 x
    MatD*r/46.5+.12): a thatch bundle whose top swells 3 cm in the middle and whose edges round down, the strands radial
    and the tile's ropes along the ring (IP_Straw, 1.75 m: ropes at x -1.33, -.42, .42, 1.33)."""
    r = MAT_R[side]
    half_x = (3.5 - .04) * .5
    half_y = (MAT_D * r / RUN + .12) * .5 - .03
    col = z.collection(MAT_COLS[side])
    nx, ny = 20, 12
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    grid = {}
    for i in range(nx + 1):
        for j in range(ny + 1):
            u, v = -1 + 2 * i / nx, -1 + 2 * j / ny
            x, y = u * half_x, v * half_y
            swell = .05 * (1 - u * u) ** .7 * (1 - v * v) ** .5
            edge = max(0.0, (abs(v) - .75) / .25) ** 2 * .09 + max(0.0, (abs(u) - .88) / .12) ** 2 * .08
            grid[i, j] = bm.verts.new((x, y, .1 + swell - edge + .005 * math.sin(y * 19.0 + x * 3.0)))
    for i in range(nx):
        for j in range(ny):
            bm.faces.new((grid[i, j], grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1])).smooth = True
    rim = [grid[i, 0] for i in range(nx + 1)] + [grid[nx, j] for j in range(1, ny + 1)] + \
          [grid[i, ny] for i in range(nx - 1, -1, -1)] + [grid[0, j] for j in range(ny - 1, 0, -1)]
    low = [bm.verts.new((v.co.x * .98, v.co.y * .97, -.1)) for v in rim]
    for a in range(len(rim)):
        b = (a + 1) % len(rim)
        bm.faces.new((rim[a], low[a], low[b], rim[b])).smooth = True
    bm.faces.new(list(reversed(low)))
    z.outward(bm)   # (12-21, Z1's audit) closed pieces outward by their volume (in doubles, ip_z3_kit)
    for f in bm.faces:
        n = f.normal
        for lp in f.loops:
            co = lp.vert.co
            if n.z > .35 or n.z < -.9:
                lp[uv].uv = (co.y + .3, co.x + 1.78)        # U along the ring, V radial (the strands)
            elif abs(n.x) > abs(n.y):
                lp[uv].uv = (co.y + .3, co.z + .1)          # the radial ends: the strands' cut ends
            else:
                lp[uv].uv = (co.z + .3, co.x + 1.78)
    return [k.new_object("ip straw mat (%s side)" % side, bm, col, slots=("straw",))]


def mat_snow(side, seed):
    """A few snow drifts lying in the mat's corners against the ribs (a picture on the mat, riding it)."""
    r = MAT_R[side]
    half_y = (MAT_D * r / RUN) * .5
    col = z.collection(MAT_COLS[side])
    rng = random.Random(seed)
    parts = []
    for n, s in enumerate((-1, 1)):
        x0 = rng.uniform(-1.4, -.2)
        # (12-21, "눈 둔덕도 적용 해") a small drift blown against the rib, not a 5 cm bar
        x1 = x0 + rng.uniform(.7, 1.3)
        parts.append(p.drift("ip straw mat (%s side) snow %d" % (side, n),
                             [((x0, s * half_y, .1), (x1, s * half_y, .1), (0, -s), (0.0, 0.0))],
                             .3, .08, seed + n, col=col, pieces=False))
    return parts


def build():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    parts = pond_wall() + ribs() + end_walls() + stairs() + hatches() + tank()
    mats = {s: mat(s) + mat_snow(s, 361 if s == "pond" else 371) for s in MAT_COLS}
    return parts, mats


# ------------------------------------------------------------------ stills and export

def context():
    """Z1's bank (its exported model, back in Blender's frame) and the mats on all ten places (stills only)."""
    c = z.collection("ip z3 context")
    if os.path.exists(BANK_FBX):
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=BANK_FBX, axis_forward="-Z", axis_up="Y")
        for o in set(bpy.data.objects) - before:
            for cc in list(o.users_collection):
                cc.objects.unlink(o)
            c.objects.link(o)
    p.box("ctx ice", -60, 60, 10.0, 118.0, -1.0, 0.0, slot="ice", bev=0, col=c)
    floor = bmesh.new()                                    # the east bank's floor round the vault (stand-in)
    for i in range(40):
        a, b = 20.0 + 1.6 * i, 21.6 + 1.6 * i
        if A0 - deg(3.4) < (a + b) * .5 < A1 + deg(3.1):
            continue
        floor.faces.new((floor.verts.new(P(42.9, a, BANK)), floor.verts.new(P(50.0, a, BANK)),
                         floor.verts.new(P(50.0, b, BANK)), floor.verts.new(P(42.9, b, BANK))))
    for i in range(6):
        a, b = A0 - deg(3.4) + i * deg(.6), A0 - deg(3.4) + (i + 1) * deg(.6)
        floor.faces.new((floor.verts.new(P(42.9, a, BANK)), floor.verts.new(P(50.0, a, BANK)),
                         floor.verts.new(P(50.0, b, BANK)), floor.verts.new(P(42.9, b, BANK))))
    fo = k.new_object("ctx bank floor", floor, c, slots=("stone",))
    p.world_uvs(fo)
    water = bmesh.new()                                    # the tank's water (the game's own water in Unity)
    for i in range(16):
        t0, t1 = A0 + (A1 - A0) * i / 16, A0 + (A1 - A0) * (i + 1) / 16
        water.faces.new((water.verts.new(P(R0 + .5, t0, TANK_Y)), water.verts.new(P(R1 - .5, t0, TANK_Y)),
                         water.verts.new(P(R1 - .5, t1, TANK_Y)), water.verts.new(P(R0 + .5, t1, TANK_Y))))
    wo = k.new_object("ctx tank water", water, c, slots=("ice",))
    p.world_uvs(wo)
    for row in range(ROWS):
        for side, r in MAT_R.items():
            for src in list(bpy.data.collections[MAT_COLS[side]].objects):
                o = src.copy()
                o.matrix_world = ring_frame(r, row_mid(row), TOP - .06)
                c.objects.link(o)


def stills():
    os.makedirs(os.path.join(OUT, "ref"), exist_ok=True)
    context()
    k.preview_materials()
    sc, cam = k.still_setup(1200, 800, 35)
    k.neutral_light(sc)
    a02 = k.sheet("A02")
    shots = [
        ("roof_ipx08", P(38.0, A0 - 4.0, 11.0), P(RUN, MID, TOP), 22, (k.exact("08"), None)),
        ("ribs_and_mats", P(40.5, A0 + 4.0, 9.0), P(47.0, A0 + 9.0, 6.4), 28, (a02, (270, 380, 530, 600))),
        ("end_wall_and_stair", P(40.0, A0 - 9.0, 6.6), P(46.5, A0 - 1.5, 5.4), 28, (a02, (530, 380, 805, 600))),
        ("pond_face", P(30.0, MID - 2.0, 3.0), P(43.0, MID, 5.0), 24, None),
        ("tank_blocks", P(44.3, A0 + deg(6.4), 5.0), P(45.9, A0 + deg(8.5), 2.9), 24, (a02, (1060, 380, 1530, 610))),
        ("tank_pile", P(47.4, A0 + deg(2.2), 4.5), P(45.0, A0 + deg(4.0), 3.0), 26, (a02, (1060, 380, 1530, 610))),
        ("nw_steps", P(39.5, A1 + 7.0, 7.6), P(46.5, A1 + 1.5, 5.2), 26, None),
    ]
    for name, e, t_, lens, ref in shots:
        z.shoot(sc, cam, OUT, name, tuple(e), tuple(t_), lens, ref)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parts, mats = build()
    print("IP_Z3_ICEHOUSE", len(parts), "objects", k.tris(parts), "tris; mat pond", k.tris(mats["pond"]),
          "drift", k.tris(mats["drift"]))
    for o in parts:
        print("   ", o.name, k.tris([o]))
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    if "export" in args:
        print("IP_EXPORT", k.export(COL, "ip_z3_icehouse", "Z3", lod=False))
        for side, c in MAT_COLS.items():
            print("IP_EXPORT", k.export(c, "ip_z3_mat_%s" % side, "Z3", pivot=Matrix.Identity(4), lod=False))
    if "stills" in args:
        stills()


if __name__ == "__main__":
    main()

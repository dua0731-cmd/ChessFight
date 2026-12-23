"""The glaze bridge's carts and rails (뿌리개 수레 · 모래 수레 · 레일, R1120 step 6, zone 3, 2026-12-21): the sprinkler
cart (a barrel on its side with a perforated spray pipe over the deck), the sand cart (a tapered hopper heaped with
sand), their two tracks on sleepers and stringers, carried beside the bridge by timber brackets fixed to its south
side wall, and buffer stops at both ends - from sheet IP_A08 (carts, track, buffer stop) and the exact concept IPX_07.

    blender -b --factory-startup --python ip_z3_glaze.py [-- stills] [-- export]

The builder (RoyalIcePondBuilder.Places, "IP glaze (sprinkler and sand cart)"): a frame at P(14, 14 deg, 3.8), local x
to the clockwise side, local z up the bridge, y up; the rails ("IP glaze cart rail") at x 2.55 and 3.35 beside the deck
(BridgeW 4), rising 1.4 m over 8 m with the deck; GlazeBridge puts the carts' groups at (x, rise*z/8 + .1, z) without a
pitch (their pictures 0.7 x 0.7 x 0.9 on that origin). So:
- ip_z3_glaze_rails: the tracks and their brackets, in the builder's frame (covers the two rail pictures);
- ip_z3_cart_sprinkler / ip_z3_cart_sand: the carts in their groups' own frame (Blender x = the group's x, y = its z,
  z = up), pitched with the rails so their wheels sit on them.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ip_kit as k   # noqa: E402
import ip_parts as p   # noqa: E402
import ip_z3_kit as z   # noqa: E402
import bpy, bmesh   # noqa: E402
from mathutils import Matrix, Vector   # noqa: E402

COL = "ip z3 glaze rails"
CART_COLS = {"sprinkler": "ip z3 cart sprinkler", "sand": "ip z3 cart sand"}
p.DEFAULT = COL
OUT = os.path.join(HERE, "stills", "z3", "glaze")
BLEND = os.path.join(HERE, "ip_z3_glaze.blend")
BRIDGE_BLEND = os.path.join(HERE, "ip_z3_bridge.blend")

A = 14.0
R0, Y0, LEN, RISE = 14.0, 3.8, 8.0, 1.4
PITCH = math.atan2(RISE, LEN)
TRACKS = {"sprinkler": 2.55, "sand": 3.35}
GAUGE = .5
WHEEL_R = .17
RAIL_TOP = .065
WALL = 2.03                     # the bridge's south kerb face (ip_z3_bridge: the fascia 3 cm proud of BridgeW / 2)

_t = math.radians(A)
DV = Vector((math.cos(_t), math.sin(_t), 0.0))
TV = Vector((-math.sin(_t), math.cos(_t), 0.0))
ZV = Vector((0.0, 0.0, 1.0))
ORIGIN = Vector((0.0, 64.0, 0.0)) + DV * R0 + ZV * Y0


def frame(c0, c1, c2, o):
    m = Matrix.Identity(4)
    m.col[0][:3] = c0
    m.col[1][:3] = c1
    m.col[2][:3] = c2
    m.col[3][:3] = o
    return m


GF = frame(-TV, DV, ZV, ORIGIN)                                 # the glaze group (Blender x, y, z = its x, z, y)
SF = GF @ Matrix.Rotation(PITCH, 4, "X")                        # the same, tilted with the rails: y along them, z off them
S_PER_Z = 1.0 / math.cos(PITCH)


def sf_at(x, s, h):
    return SF @ Vector((x, s, h))


def rot_y(theta):
    return Matrix.Rotation(theta, 4, "Y")


def strut(tb, m, a, b, half=.065, mat=z.WOOD):
    """A square timber from a to b ((x, h) in the plane y = a[2]) in frame m."""
    dx, dh = b[0] - a[0], b[1] - a[1]
    L = math.hypot(dx, dh)
    th = math.atan2(-dh, dx)
    mm = m @ Matrix.Translation((a[0], a[2], a[1])) @ rot_y(th)
    tb.box((0, -half, -half), (L, half, half), long=0, m=mm, mat=mat)


# ------------------------------------------------------------------ the tracks and brackets

def rails():
    tb = z.Timber(701)
    iron = z.Timber(702)
    s0, s1 = -.55 * S_PER_Z, 8.55 * S_PER_Z
    for c in TRACKS.values():
        for side in (-1, 1):                                    # the rails: a head on a foot
            x = c + side * GAUGE * .5
            iron.box((x - .03, s0, .025), (x + .03, s1, RAIL_TOP), long=1, m=SF, mat=z.IRON)
            iron.box((x - .012, s0, -.005), (x + .012, s1, .03), long=1, m=SF, mat=z.IRON)
            iron.box((x - .05, s0, -.02), (x + .05, s1, -.004), long=1, m=SF, mat=z.IRON)
        s = s0 + .12
        up = SF.to_3x3() @ Vector((0, 0, 1))
        while s < s1 - .05:                                     # the sleepers, a brass clip each side of each rail
            ds = tb.rng.uniform(-.015, .015)
            tb.box((c - .37, s - .08 + ds, -.095), (c + .37, s + .08 + ds, -.02), long=0, m=SF, tilt=.6)
            for side in (-1, 1):
                xr = c + side * GAUGE * .5
                for k_ in (-1, 1):
                    x = xr + k_ * .075
                    iron.box((x - .025, s + ds - .045, -.022), (x + .025, s + ds + .045, -.002), long=1, m=SF,
                             mat=z.GOLD)
            s += .62
    for x in (2.2, 2.95, 3.7):                                  # the stringers under the sleepers
        tb.box((x - .08, s0 - .08, -.3), (x + .08, s1 + .08, -.095), long=1, m=SF)
    brackets = [-.35, 1.45, 3.25, 5.05, 6.85, 8.5]
    for zz in brackets:                                         # cantilevers fixed to the wall, a knee brace under each
        s = zz * S_PER_Z
        tb.box((WALL - .12, s - .1, -.52), (3.88, s + .1, -.3), long=0, m=SF)
        tb.box((WALL + .005, s - .11, -1.45), (WALL + .14, s + .11, -.3), long=2, m=SF)
        strut(tb, SF, (3.4, -.52, s), (WALL + .14, -1.3, s))
        for h in (-.42, -.8, -1.25):                            # iron straps on the wall post, bolted
            iron.box((WALL + .14, s - .115, h - .035), (WALL + .155, s + .115, h + .035), long=1, m=SF, mat=z.IRON)
            tb.bolt(sf_at(WALL + .155, s, h), SF.to_3x3() @ Vector((1, 0, 0)), r=.028, h=.018, seg=6)
        iron.box((3.6, s - .105, -.53), (3.9, s + .105, -.515), long=0, m=SF, mat=z.IRON)
        tb.bolt(sf_at(3.75, s - .105, -.41), SF.to_3x3() @ Vector((0, -1, 0)), r=.03, h=.018, seg=6)
    for c in TRACKS.values():                                   # buffer stops at both ends of each track
        for end, s in ((-1, s0 - .02), (1, s1 + .02)):
            buffer(tb, iron, c, s, end)
    return [tb.obj("ip glaze rails timber", z.collection(COL), bev=.012),
            iron.obj("ip glaze rails iron", z.collection(COL), bev=.004)]


def buffer(tb, iron, c, s, end):
    """A08's buffer stop: a beam across the track on two A-frames standing outside the rails on a sill, an iron band
    round the beam, iron plates and brass bolts at its ends, end blocks over the legs."""
    tb.box((c - .44, s - .26, -.095), (c + .44, s + .26, -.02), long=0, m=SF)                # the sill
    for sx in (-1, 1):
        x = c + sx * .33
        for sy in (-1, 1):                                                                   # the legs, splayed along s
            m = SF @ Matrix.Translation((x, s, 0)) @ Matrix.Rotation(math.radians(-90), 4, "Z")
            a, b = (0.0, .2), (sy * .2, -.02)
            L = math.hypot(b[0] - a[0], b[1] - a[1])
            th = math.atan2(-(b[1] - a[1]), b[0] - a[0])
            tb.box((0, -.045, -.045), (L, .045, .045), long=0, m=m @ Matrix.Translation((a[0], 0, a[1])) @ rot_y(th))
            tb.box((x - .07, s + sy * .2 - .07, -.02), (x + .07, s + sy * .2 + .07, .03), long=0, m=SF)   # the feet
            tb.bolt(sf_at(x, s + sy * .2, .03), SF.to_3x3() @ Vector((0, 0, 1)), r=.03, h=.02, seg=8)
        tb.box((x - .07, s - .1, .34), (x + .07, s + .1, .42), long=1, m=SF)                  # the end block
        iron.box((x - .085, s - .105, .17), (x + .085, s + .105, .345), long=1, m=SF, mat=z.IRON)
        for h in (.21, .3):
            tb.bolt(sf_at(x, s - end * .105, h), SF.to_3x3() @ Vector((0, -end, 0)), r=.025, h=.016, seg=8)
    tb.box((c - .3, s - .09, .2), (c + .3, s + .09, .34), long=0, m=SF)                       # the beam
    iron.box((c - .3, s - .095, .17), (c + .3, s + .095, .22), long=0, m=SF, mat=z.IRON)       # its iron band


# ------------------------------------------------------------------ the carts

CART_FRAME = Matrix.Translation((0, 0, -.1)) @ Matrix.Rotation(PITCH, 4, "X")   # cart origin is .1 over the rail line


def chassis(tb, iron, rng):
    m = CART_FRAME
    axle_h = RAIL_TOP + WHEEL_R
    for sy in (-.28, .28):
        iron.log((-.3, sy, axle_h), (.3, sy, axle_h), .025, seg=8, m=m, mat=z.IRON)
        for sx in (-1, 1):
            x = sx * GAUGE * .5
            iron.log((x - .035, sy, axle_h), (x + .035, sy, axle_h), WHEEL_R, seg=20, m=m, mat=z.IRON)       # the tyre
            iron.log((x - .03, sy, axle_h), (x + .045, sy, axle_h), .085, seg=14, m=m, mat=z.IRON)    # its boss
            iron.log((x - sx * .035, sy, axle_h), (x - sx * .048, sy, axle_h), WHEEL_R + .018, seg=20, m=m,
                     mat=z.IRON)                                                                         # the flange
            iron.log((x + sx * .04, sy, axle_h), (x + sx * .062, sy, axle_h), .058, seg=12, m=m, mat=z.GOLD)  # the hub
            tb.bolt((x + sx * .062, sy, axle_h), (sx, 0, 0), r=.042, h=.032, m=m, seg=10)
            for i in range(5):                                                                   # its bolt ring
                a = 2 * math.pi * i / 5
                tb.bolt((x + sx * .036, sy + .11 * math.cos(a), axle_h + .11 * math.sin(a)), (sx, 0, 0), r=.014,
                        h=.01, m=m, seg=6)
    for sx in (-1, 1):                                          # the side frames inside the wheels
        tb.box((sx * .15 - .04, -.46, axle_h - .07), (sx * .15 + .04, .46, axle_h + .19), long=1, m=m)
        for sy in (-.28, .28):
            iron.box((sx * .15 - .045, sy - .055, axle_h - .08), (sx * .15 + .045, sy + .055, axle_h + .06), long=1,
                     m=m, mat=z.IRON)
    for sy in (-.43, .43):                                      # the end beams, over the wheels
        tb.box((-.36, sy - .045, axle_h + .08), (.36, sy + .045, axle_h + .19), long=0, m=m)
        for sx in (-.3, 0.0, .3):
            tb.bolt((sx, sy + math.copysign(.045, sy), axle_h + .135), (0, math.copysign(1, sy), 0), r=.026, h=.016,
                    m=m, seg=6)
    top = axle_h + .19
    for i in range(4):                                          # the bed: four boards along the cart
        x0 = -.34 + i * .17
        tb.box((x0 + .004, -.46, top), (x0 + .166, .46, top + .05), long=1, m=m, tilt=.4)
    return top + .05


def barrel(bm_t, iron, m, length=.7, r_end=.26, r_mid=.3, staves=14):
    """A barrel along y centred at m's origin: staves with one painted plank each, iron hoops, plank heads."""
    bm, uv = bm_t.bm, bm_t.uv
    rings = 7
    ys = [-length * .5 + length * i / (rings - 1) for i in range(rings)]

    def rad(y):
        t = y / (length * .5)
        return r_end + (r_mid - r_end) * (1 - t * t)

    for j in range(staves):
        a0, a1 = 2 * math.pi * j / staves, 2 * math.pi * (j + 1) / staves
        v0, v1 = bm_t.rng.choice(z.plank_windows())
        inset = .004
        uo = bm_t.rng.uniform(0, 1.6)
        prev = None
        for i, y in enumerate(ys):
            r = rad(y)
            q = [bm.verts.new(m @ Vector((r * math.cos(a + d), y, r * math.sin(a + d))))
                 for a, d in ((a0, inset / r), (a1, -inset / r))]
            if prev is not None:
                f = bm.faces.new((prev[0], prev[1], q[1], q[0]))
                f.material_index = z.WOOD
                f.smooth = True
                for lp, (uu, vv) in zip(f.loops, ((ys[i - 1], v0), (ys[i - 1], v1), (y, v1), (y, v0))):
                    lp[uv].uv = (uu + uo, vv)
            prev = q
    for sy in (-1, 1):                                          # the heads: planks across
        y = sy * length * .5
        r = rad(y) - .01
        n = 24
        ring = [bm.verts.new(m @ Vector((r * math.cos(2 * math.pi * i / n), y - sy * .02, r * math.sin(2 * math.pi * i / n))))
                for i in range(n)]
        twin = [bm.verts.new(v.co) for v in ring]          # both faces of the head: the staves leave the mesh open,
        v0, v1 = bm_t.rng.choice(z.plank_windows())        # so a normal recalc cannot be trusted to turn it outward
        for vs in (ring, list(reversed(twin))):
            f = bm.faces.new(vs)
            f.material_index = z.WOOD
            for lp in f.loops:
                co = m.inverted() @ lp.vert.co
                lp[uv].uv = (co.z * 1.0 + .3, v0 + (co.x + r) / (2 * r) * (v1 - v0) * 3)
    bm_t.log((0, -length * .5 + .025, 0), (0, length * .5 - .025, 0), r_end - .012, seg=staves, m=m, ends=False)
    # a core just inside the staves: no sky through their joints from under the cart (the user 12-21)
    for y in (-.3, -.14, .14, .3):                              # the hoops, riveted
        r = rad(y) + .012
        iron.log((0, y - .032, 0), (0, y + .032, 0), r, seg=staves * 2, m=m, mat=z.IRON, ends=False)
        for i in range(7):
            a = math.radians(-20 + 220 * i / 6)
            n = Vector((math.cos(a), 0, math.sin(a)))
            bm_t.bolt(Vector((0, y, 0)) + n * r, n, r=.012, h=.008, m=m, seg=6)


def sprinkler():
    tb, iron = z.Timber(711), z.Timber(712)
    rng = tb.rng
    top = chassis(tb, iron, rng)
    m = CART_FRAME
    c = top + .3
    for sy in (-.2, .2):                                        # the cradles
        tb.box((-.25, sy - .05, top), (.25, sy + .05, top + .12), long=0, m=m)
    bt, bi = z.Timber(713), z.Timber(714)                    # the barrel apart: its open staves need turning outward
    barrel(bt, bi, m @ Matrix.Translation((0, 0, c)))
    iron.log((0, 0, c + .27), (0, 0, c + .31), .085, seg=14, m=m, mat=z.GOLD)                # the filler: a collar,
    iron.log((0, 0, c + .31), (0, 0, c + .37), .05, seg=12, m=m, mat=z.GOLD)                 # a neck,
    tb.bolt((0, 0, c + .37), (0, 0, 1), r=.07, h=.045, m=m, seg=12)                           # a domed cap
    tb.bolt((0, 0, c + .41), (0, 0, 1), r=.025, h=.03, m=m, seg=8)
    pts = [(.05 + .13 * (1 - math.cos(a)), 0, c + .35 + .09 * math.sin(a)) for a in [math.pi * i / 6 for i in range(7)]]
    for a_, b_ in zip(pts, pts[1:]):                                                          # and a bent pipe handle
        iron.log(a_, b_, .013, seg=6, m=m, mat=z.GOLD)
    # the spray pipe: out of the barrel's deck side, across the kerb, holes toward the deck
    iron.log((-.27, 0, c - .05), (-.62, 0, c - .05), .04, seg=12, m=m, mat=z.IRON)
    tb.bolt((-.62, 0, c - .05), (-1, 0, 0), r=.04, h=.025, m=m, seg=8)
    tb.log((-.3, 0, c - .05), (-.34, 0, c - .05), .05, seg=10, m=m, mat=z.GOLD)                # its brass collar
    for i in range(5):
        x = -.38 - i * .05
        iron.bolt((x, 0, c - .085), (0, 0, -1), r=.009, h=.004, m=m, mat=z.GOLD, seg=6)        # the nozzles
    col = z.collection(CART_COLS["sprinkler"])
    staves, hoops = bt.obj("ip sprinkler barrel", col, bev=.012), bi.obj("ip sprinkler barrel hoops", col, bev=.004)
    for ob in (staves, hoops):
        face_out(ob, m @ Vector((0, 0, c)), m.to_3x3() @ Vector((0, 1, 0)), .36, .15)
    return [tb.obj("ip sprinkler cart timber", col, bev=.012), iron.obj("ip sprinkler cart iron", col, bev=.004), staves, hoops]


def face_out(ob, a, d, half, least):
    """Turn outward every face round the axis (a, d) within `half` of a along it and `least` off it: the barrel's staves
    and hoops are open strips, which the normal recalc may leave facing in (Unity culls them)."""
    me = ob.data
    d = d.normalized()
    flipped = 0
    for poly in me.polygons:
        ce = poly.center
        t = (ce - a).dot(d)
        radial = (ce - a) - d * t
        if abs(t) > half or radial.length < least or abs(poly.normal.dot(d)) > .5:
            continue
        if poly.normal.dot(radial) < 0:
            poly.flip()
            flipped += 1
    me.update()
    print("IP_Z3_FACE_OUT", ob.name, flipped)


def sand_cart():
    tb, iron = z.Timber(721), z.Timber(722)
    rng = tb.rng
    top = chassis(tb, iron, rng)
    m = CART_FRAME
    bot, rim = top, top + .4
    lo_x, lo_y, hi_x, hi_y = .22, .3, .34, .44
    walls = [("x", 1), ("x", -1), ("y", 1), ("y", -1)]
    for axis, sgn in walls:                                     # the hopper: three boards a side, leaning out
        lo_half, hi_half = (lo_x, hi_x) if axis == "x" else (lo_y, hi_y)
        span_lo, span_hi = (lo_y, hi_y) if axis == "x" else (lo_x, hi_x)
        lean = math.atan2(hi_half - lo_half, rim - bot)
        slant = math.hypot(hi_half - lo_half, rim - bot)
        for b_ in range(3):
            t0, t1 = b_ / 3, (b_ + 1) / 3
            w0 = span_lo + (span_hi - span_lo) * t0 + .01
            w1 = span_lo + (span_hi - span_lo) * t1 + .01
            half = (w0 + w1) * .5
            if axis == "x":
                mm = m @ Matrix.Translation((sgn * lo_half, 0, bot)) @ Matrix.Rotation(sgn * lean, 4, "Y")
                tb.box((-.02 if sgn > 0 else -.02, -half, slant * t0 + .004), (.02, half, slant * t1 - .004), long=1,
                       m=mm)
            else:
                mm = m @ Matrix.Translation((0, sgn * lo_half, bot)) @ Matrix.Rotation(-sgn * lean, 4, "X")
                tb.box((-half, -.02, slant * t0 + .004), (half, .02, slant * t1 - .004), long=0, m=mm)
    for sx in (-1, 1):                                          # iron corner straps and the rim
        for sy in (-1, 1):
            a = (sx * (lo_x + .02), sy * (lo_y + .02), bot)
            b = (sx * (hi_x + .02), sy * (hi_y + .02), rim)
            d = Vector(b) - Vector(a)
            mm = m @ Matrix.Translation(a) @ d.to_track_quat("Z", "Y").to_matrix().to_4x4()
            tb.box((-.032, -.032, -.02), (.032, .032, d.length + .03), long=2, m=mm)                # the corner posts
            iron.box((-.036, -.036, d.length * .55), (.036, .036, d.length * .55 + .05), long=2, m=mm, mat=z.IRON)
            tb.bolt((sx * (hi_x + .035), sy * (hi_y - .06), rim - .05), (sx, 0, 0), r=.025, h=.015, m=m, seg=6)
    for axis in ("x", "y"):
        for sgn in (-1, 1):
            if axis == "x":
                tb.box((sgn * (hi_x + .03) - .045, -hi_y - .075, rim - .02), (sgn * (hi_x + .03) + .045, hi_y + .075,
                                                                              rim + .06), long=1, m=m)
            else:
                tb.box((-hi_x - .03, sgn * (hi_y + .03) - .045, rim - .02), (hi_x + .03, sgn * (hi_y + .03) + .045,
                                                                              rim + .06), long=0, m=m)
    for sx in (-1, 1):                                          # the rim's brass corner bolts
        for sy in (-1, 1):
            tb.bolt((sx * (hi_x + .03), sy * (hi_y + .03), rim + .06), (0, 0, 1), r=.028, h=.018, m=m, seg=8)
    for sx in (-1, 1):                                          # the pivots the hopper tips on, in iron cheeks
        iron.box((sx * .345 - .012, -.08, bot - .02), (sx * .345 + .012, .08, bot + .2), long=2, m=m, mat=z.IRON)
        tb.log((sx * .27, 0, bot + .12), (sx * .37, 0, bot + .12), .045, seg=10, m=m, mat=z.IRON)
        tb.bolt((sx * .37, 0, bot + .12), (sx, 0, 0), r=.042, h=.028, m=m, seg=8)
        for sy in (-.05, .05):
            tb.bolt((sx * .357, sy, bot + .02), (sx, 0, 0), r=.016, h=.011, m=m, seg=6)
    col = z.collection(CART_COLS["sand"])
    load = heap(m, hi_x, hi_y, rim - .03, col)
    return [tb.obj("ip sand cart timber", col, bev=.012), iron.obj("ip sand cart iron", col, bev=.004), load]


def heap(m, hx, hy, base, col):
    """The sand heaped in the hopper: a lumpy mound (IP | sand, Z1 12-21)."""
    rng = random.Random(731)
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    nx, ny = 10, 12
    lumps = [(rng.uniform(-.2, .2), rng.uniform(-.3, .3), rng.uniform(.012, .025), rng.uniform(.06, .12)) for _ in range(9)]
    grid = {}
    for i in range(nx + 1):
        for j in range(ny + 1):
            u, v = -1 + 2 * i / nx, -1 + 2 * j / ny
            x, y = u * (hx - .01), v * (hy - .01)
            d = max(abs(u), abs(v))
            h = .3 * (1 - d ** 1.3) + sum(a * math.exp(-((x - lx) ** 2 + (y - ly) ** 2) / (s * s)) for lx, ly, a, s in lumps)
            h *= (1 - d ** 8)
            grid[i, j] = bm.verts.new(m @ Vector((x, y, base + max(0.0, h))))
    for i in range(nx):
        for j in range(ny):
            f = bm.faces.new((grid[i, j], grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1]))
            f.smooth = True
            for lp in f.loops:
                co = lp.vert.co
                lp[uv].uv = (co.x, co.y)
    return k.new_object("ip sand cart load", bm, col, slots=("sand",))


# ------------------------------------------------------------------ stills and export

def context(carts_at):
    c = z.collection("ip z3 context")
    if os.path.exists(BRIDGE_BLEND):
        with bpy.data.libraries.load(BRIDGE_BLEND) as (src, dst):
            dst.objects = [n for n in src.objects if n.startswith("ip bridge")]
        for o in dst.objects:
            if o is not None:
                c.objects.link(o)
    p.box("ctx water", -60, 60, 10.0, 118.0, -2.0, -.3, slot="ice", bev=0, col=c)
    # the glaze patch on the deck where the carts have been (a stand-in of the builder's picture)
    for name, zz in carts_at.items():
        col = bpy.data.collections[CART_COLS[name]]
        x = TRACKS[name]
        for o in col.objects:
            o.matrix_world = GF @ Matrix.Translation((x, zz, RISE * zz / LEN + .1)) @ o.matrix_world


def stills():
    os.makedirs(os.path.join(OUT, "ref"), exist_ok=True)
    context({"sprinkler": 5.0, "sand": 7.2})
    k.preview_materials()
    sc, cam = k.still_setup(1200, 700, 35)
    k.neutral_light(sc)
    a08 = k.sheet("A08")

    def G(x, zz, h):
        return tuple(GF @ Vector((x, zz, RISE * zz / LEN + h)))

    shots = [
        ("carts_a08", G(5.6, 3.2, 1.6), G(2.95, 5.8, .5), 30, (a08, (20, 380, 500, 650))),
        ("track_a08", G(4.8, -1.5, 1.4), G(3.0, 2.0, 0.0), 28, (a08, (470, 340, 850, 650))),
        ("buffer_a08", G(4.6, 9.9, .9), G(2.95, 8.6, .1), 30, (a08, (1050, 460, 1260, 650))),
        ("glaze_ipx07", G(-6.0, -6.5, 4.6), G(2.0, 4.0, .2), 24, (k.exact("07"), None)),
        ("brackets_below", G(7.5, 2.0, -2.6), G(2.6, 4.0, -.6), 26, None),
    ]
    for name, e, t_, lens, ref in shots:
        z.shoot(sc, cam, OUT, name, e, t_, lens, ref)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    track = rails()
    spr = sprinkler()
    sand = sand_cart()
    print("IP_Z3_GLAZE rails", k.tris(track), "sprinkler", k.tris(spr), "sand", k.tris(sand))
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    if "export" in args:
        print("IP_EXPORT", k.export(COL, "ip_z3_glaze_rails", "Z3", lod=False))
        for name, c in CART_COLS.items():
            print("IP_EXPORT", k.export(c, "ip_z3_cart_%s" % name, "Z3", pivot=Matrix.Identity(4), lod=False))
    if "stills" in args:
        stills()


if __name__ == "__main__":
    main()

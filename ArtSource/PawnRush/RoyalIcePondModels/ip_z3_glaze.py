"""The glaze bridge's carts and rails (뿌리개 수레 · 모래 수레 · 레일, R1120 step 6, zone 3, 2026-12-21; the carts on either side
of the bridge, the ice's mouth and the sand's spreader 2026-12-25, the user: "얼음은 오른쪽 모래는 왼쪽에 배치해주고 얼음이 나오는 구멍
모래가 덮히는 연출 디테일 살려서 만들어줘"):
- on the right (local +x, whoever walks up the bridge) the ice cart: a frosted barrel lying along the track, a brass flange,
  a valve with its hand wheel and a flared brass mouth that opens over the deck, iced up, icicles under its lip, a flap that
  lifts when it sprays;
- on the left (-x) the sand cart: a V hopper hung on two trestles, tipping sideways to the deck, a gate along its deck side, an
  iron chute under it and a brass spreader disc with vanes at the kerb;
- a track for each on sleepers and stringers, on timber brackets fixed to that side's wall, buffer stops at both ends.
From sheet IP_A08 (carts, track, buffer stop) and the exact concept IPX_07 (the perforated rose at the barrel's end).

    blender -b --factory-startup --python ip_z3_glaze.py [-- stills] [-- export]

The builder (RoyalIcePondBuilder.Places, "IP glaze (sprinkler and sand cart)"): a frame at P(14, 14 deg, 3.8), local x
to the clockwise side, local z up the bridge, y up; the rails ("IP glaze cart rail") at x 2.55 and -2.55 beside the deck
(BridgeW 4), rising 1.4 m over 8 m with the deck; GlazeBridge puts the carts' groups at (x, rise*z/8 + .1, z) without a
pitch (their pictures 0.7 x 0.7 x 0.9 on that origin). So:
- ip_z3_glaze_rails: the tracks and their brackets, in the builder's frame (covers the two rail pictures);
- ip_z3_cart_sprinkler / ip_z3_cart_sand: the carts in their groups' own frame (Blender x = the group's x, y = its z,
  z = up), pitched with the rails so their wheels sit on them;
- the parts GlazeBridge turns, each about its own origin in a frame already pitched with the rails, their places printed
  (IP_Z3_PIVOTS) and written in GlazeBridge: ip_z3_ice_flap, ip_z3_sand_hopper, ip_z3_sand_gate, ip_z3_sand_load (these two in
  the hopper), ip_z3_sand_disc.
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
CART_COLS = {"cart_sprinkler": "ip z3 cart sprinkler", "cart_sand": "ip z3 cart sand", "ice_flap": "ip z3 ice flap",
             "sand_hopper": "ip z3 sand hopper", "sand_gate": "ip z3 sand gate", "sand_load": "ip z3 sand load",
             "sand_disc": "ip z3 sand disc"}
z.SLOTS = ("wood", "gold", "iron", "snow", "ice", "sand")      # Timber's slots here: frost, icicles, sand as well
SNOW, ICE, SAND = 3, 4, 5
p.DEFAULT = COL
OUT = os.path.join(HERE, "stills", "z3", "glaze")
BLEND = os.path.join(HERE, "ip_z3_glaze.blend")
BRIDGE_BLEND = os.path.join(HERE, "ip_z3_bridge.blend")

A = 14.0
R0, Y0, LEN, RISE = 14.0, 3.8, 8.0, 1.4
PITCH = math.atan2(RISE, LEN)
TRACKS = {"sprinkler": 2.55, "sand": -2.55}      # + the right of whoever walks up the bridge, - the left
GAUGE = .5
WHEEL_R = .17
RAIL_TOP = .065
WALL = 2.03                     # the bridge's kerb faces, + and - (ip_z3_bridge: the fascia 3 cm proud of BridgeW / 2)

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
    up = SF.to_3x3() @ Vector((0, 0, 1))
    for c in TRACKS.values():
        sg = 1 if c > 0 else -1

        def bx(o, x0, x1, y0, y1, h0, h1, **kw):                # x counted out from the bridge's middle on this side
            a, b = sorted((sg * x0, sg * x1))
            o.box((a, y0, h0), (b, y1, h1), m=SF, **kw)

        for side in (-1, 1):                                    # the rails: a head on a foot
            x = c + side * GAUGE * .5
            iron.box((x - .03, s0, .025), (x + .03, s1, RAIL_TOP), long=1, m=SF, mat=z.IRON)
            iron.box((x - .012, s0, -.005), (x + .012, s1, .03), long=1, m=SF, mat=z.IRON)
            iron.box((x - .05, s0, -.02), (x + .05, s1, -.004), long=1, m=SF, mat=z.IRON)
        s = s0 + .12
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
        for x in (2.24, 2.86):                                  # the stringers under the sleepers
            bx(tb, x - .08, x + .08, s0 - .08, s1 + .08, -.3, -.095, long=1)
        for zz in (-.35, 1.45, 3.25, 5.05, 6.85, 8.5):          # cantilevers fixed to the wall, a knee brace under each
            s = zz * S_PER_Z
            bx(tb, WALL - .12, 3.06, s - .1, s + .1, -.52, -.3, long=0)
            bx(tb, WALL + .005, WALL + .14, s - .11, s + .11, -1.45, -.3, long=2)
            strut(tb, SF, (sg * 2.72, -.52, s), (sg * (WALL + .14), -1.22, s))
            for h in (-.42, -.8, -1.25):                        # iron straps on the wall post, bolted
                bx(iron, WALL + .14, WALL + .155, s - .115, s + .115, h - .035, h + .035, long=1, mat=z.IRON)
                tb.bolt(sf_at(sg * (WALL + .155), s, h), SF.to_3x3() @ Vector((sg, 0, 0)), r=.028, h=.018, seg=6)
            bx(iron, 2.8, 3.08, s - .105, s + .105, -.53, -.515, long=0, mat=z.IRON)
            tb.bolt(sf_at(sg * 2.94, s - .105, -.41), SF.to_3x3() @ Vector((0, -1, 0)), r=.03, h=.018, seg=6)
        for end, s in ((-1, s0 - .02), (1, s1 + .02)):          # a buffer stop at each end
            buffer(tb, iron, c, s, end)
    # the ice cart's track is iced where it stands and sprays; the sand cart's has sand spilt between its rails
    rime(tb, SF, 2.55, s1 - 1.35, .34, .55, SNOW, 741)
    for i, s in enumerate((.6, 2.2, 3.9, 5.4, 7.3)):
        rime(tb, SF, -2.55 + .06 * (-1) ** i, s, .2, .3, SAND, 750 + i, .035)
    return [tb.obj("ip glaze rails timber", z.collection(COL), bev=.012),
            iron.obj("ip glaze rails iron", z.collection(COL), bev=.004)]


def rime(tb, m, x, y, rx, ry, mat, seed, high=.045):
    """A low lumpy patch (frost, spilt sand) lying on the sleepers at (x, y)."""
    rng = random.Random(seed)
    bm, uv = tb.bm, tb.uv
    rings, seg = 4, 14
    wob = [rng.uniform(.75, 1.15) for _ in range(seg)]
    mid = bm.verts.new(m @ Vector((x, y, -.02 + high)))
    prev = None
    for r in range(1, rings + 1):
        t = r / rings
        ring = [bm.verts.new(m @ Vector((x + rx * t * wob[i] * math.cos(2 * math.pi * i / seg), y + ry * t * wob[i] *
                                         math.sin(2 * math.pi * i / seg),
                                         -.024 + high * (1 - t * t) * rng.uniform(.8, 1.15)))) for i in range(seg)]
        for i in range(seg):
            j = (i + 1) % seg
            f = bm.faces.new((mid, ring[i], ring[j]) if prev is None else (prev[i], ring[i], ring[j], prev[j]))
            f.material_index = mat
            f.smooth = True
            for lp in f.loops:
                co = m.inverted() @ lp.vert.co
                lp[uv].uv = (co.x, co.y)
        prev = ring
    f = bm.faces.new(list(reversed(prev)))
    f.material_index = mat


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


MOUTH = (-.66, 0.0)                                             # the ice mouth's lip: x out from the cart's middle


def loft(tb, m, rings, mat, smooth=True, close=False, flip=False):
    """Faces between rings of points (each the same number, going round)."""
    bm, uv = tb.bm, tb.uv
    vs = [[bm.verts.new(m @ Vector(q)) for q in ring] for ring in rings]
    n = len(rings[0])
    for r0, r1 in zip(range(len(vs) - 1), range(1, len(vs))):
        for i in range(n):
            j = (i + 1) % n
            q = (vs[r0][i], vs[r0][j], vs[r1][j], vs[r1][i])
            f = bm.faces.new(tuple(reversed(q)) if flip else q)
            f.material_index = mat
            f.smooth = smooth
            for lp in f.loops:
                co = m.inverted() @ lp.vert.co
                lp[uv].uv = (co.x * 1.3 + co.y, co.z * 1.3 + co.y * .3)
    if close:
        for ring in (vs[0], vs[-1]):
            f = bm.faces.new(ring)
            f.material_index = mat
    return vs


def slot_ring(x, zc, hy, hz, n=28, square=3.0):
    """A ring in the plane x: a circle for square 2, squarer above it."""
    out = []
    for i in range(n):
        a = 2 * math.pi * i / n
        ca, sa = math.cos(a), math.sin(a)
        out.append((x, hy * math.copysign(abs(ca) ** (2 / square), ca), zc + hz * math.copysign(abs(sa) ** (2 / square), sa)))
    return out


def icicle(tb, m, at, length, r, rng):
    bm, uv = tb.bm, tb.uv
    lean = Vector((rng.uniform(-.06, .06), rng.uniform(-.06, .06), 0))
    seg, prev = 6, None
    for t, k_ in ((0.0, 1.0), (.25, .72), (.6, .4), (1.0, .06)):
        c = Vector(at) + lean * t * length + Vector((0, 0, -length * t))
        rr = r * k_ * rng.uniform(.88, 1.12)
        ring = [bm.verts.new(m @ (c + Vector((math.cos(2 * math.pi * i / seg), math.sin(2 * math.pi * i / seg), 0)) * rr)) for i in range(seg)]
        if prev is not None:
            for i in range(seg):
                j = (i + 1) % seg
                f = bm.faces.new((prev[i], prev[j], ring[j], ring[i]))
                f.material_index = ICE
                f.smooth = True
                for lp in f.loops:
                    lp[uv].uv = (lp.vert.co.x + lp.vert.co.y, lp.vert.co.z)
        else:
            f = bm.faces.new(ring)
            f.material_index = ICE
        prev = ring
    f = bm.faces.new(prev)
    f.material_index = ICE


def frost(tb, m, at, n, r, h, seed, mat=SNOW):
    """A lump of frost standing r wide and h high off a face at `at` looking along n."""
    rng = random.Random(seed)
    n = Vector(n).normalized()
    a = n.orthogonal().normalized()
    b = n.cross(a)
    bm, uv = tb.bm, tb.uv
    seg = 10
    wob = [rng.uniform(.78, 1.2) for _ in range(seg)]
    prev = None
    for t, k_ in ((1.0, -.25), (.92, .35), (.62, .8), (.25, 1.0)):
        ring = [bm.verts.new(m @ (Vector(at) + (a * math.cos(2 * math.pi * i / seg) + b * math.sin(2 * math.pi * i / seg)) * r * t * wob[i] +
                                  n * h * k_ * rng.uniform(.9, 1.1))) for i in range(seg)]
        if prev is not None:
            for i in range(seg):
                j = (i + 1) % seg
                f = bm.faces.new((prev[i], prev[j], ring[j], ring[i]))
                f.material_index = mat
                f.smooth = True
                for lp in f.loops:
                    lp[uv].uv = (lp.vert.co.x + lp.vert.co.y, lp.vert.co.z)
        else:
            f = bm.faces.new(ring)
            f.material_index = mat
        prev = ring
    f = bm.faces.new(prev)
    f.material_index = mat
    f.smooth = True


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

    # the way out for the ice: a brass flange bolted on the staves, a short iron pipe, a valve, and the mouth
    h = c - .03
    iron.log((-.262, 0, h), (-.305, 0, h), .142, seg=24, m=m, mat=z.GOLD)
    for i in range(8):
        a = 2 * math.pi * (i + .5) / 8
        tb.bolt((-.305, .112 * math.cos(a), h + .112 * math.sin(a)), (-1, 0, 0), r=.017, h=.014, m=m, seg=6)
    iron.log((-.30, 0, h), (-.41, 0, h), .082, seg=18, m=m, mat=z.IRON)
    iron.log((-.325, 0, h), (-.385, 0, h), .104, seg=18, m=m, mat=z.IRON)                      # the valve's body,
    iron.log((-.355, 0, h + .08), (-.355, 0, h + .20), .030, seg=12, m=m, mat=z.IRON)        # its bonnet,
    iron.log((-.355, 0, h + .20), (-.355, 0, h + .30), .013, seg=8, m=m, mat=z.GOLD)         # its stem
    ring = [(-.355 + .085 * math.cos(2 * math.pi * i / 16), .085 * math.sin(2 * math.pi * i / 16), h + .285) for i in range(17)]
    for a_, b_ in zip(ring, ring[1:]):                                                        # and hand wheel
        iron.log(a_, b_, .012, seg=6, m=m, mat=z.GOLD)
    for i in range(4):
        a = math.pi * i / 2 + .4
        iron.log((-.355, 0, h + .285), (-.355 + .08 * math.cos(a), .08 * math.sin(a), h + .285), .009, seg=6, m=m, mat=z.GOLD)
    tb.bolt((-.355, 0, h + .29), (0, 0, 1), r=.022, h=.022, m=m, seg=8)

    # the mouth: brass, from the pipe's round to a slot .54 m long, drooping to the deck; dark inside, a rolled lip
    lip_x, lip_z = MOUTH[0], h - .085
    steps = []
    for i in range(9):
        t = i / 8
        e = t * t * (3 - 2 * t)
        steps.append((-.405 + (lip_x + .405) * t, h - .085 * e, .086 + (.262 - .086) * e ** 1.15, .086 + (.062 - .086) * e, 2 + 2.2 * e))
    sh = z.Timber(720)                                          # (open shells: apart, so no normal recalc turns them)
    loft(sh, m, [slot_ring(x, zc, hy, hz, square=q) for x, zc, hy, hz, q in steps], z.GOLD, flip=True)
    loft(sh, m, [slot_ring(x, zc, hy - .012, hz - .012, square=q) for x, zc, hy, hz, q in steps[2:]], z.IRON)
    f = sh.bm.faces.new([sh.bm.verts.new(m @ Vector(q)) for q in reversed(slot_ring(steps[2][0], steps[2][1], steps[2][2] - .012, steps[2][3] - .012, square=steps[2][4]))])
    f.material_index = z.IRON
    x, zc, hy, hz, q = steps[-1]                                # the lip: rolled over, thick enough to see from the deck
    prof = [(.012, -.012), (-.006, -.014), (-.020, -.004), (-.022, .010), (-.010, .021), (.012, .020), (.026, .006)]
    loft(sh, m, [slot_ring(x + dx, zc, hy + dr, hz + dr, square=q) for dx, dr in prof], z.GOLD)
    for i in range(3):                                          # stiffening bands round the horn
        k_ = (2, 4, 6)[i]
        x0, z0, hy0, hz0, q0 = steps[k_]
        loft(sh, m, [slot_ring(x0 + dx, z0, hy0 + dr, hz0 + dr, square=q0) for dx, dr in ((.014, -.004), (.012, .010), (-.012, .012), (-.014, -.004))], z.IRON, flip=True)
    for sy in (-1, 1):                                          # the ears the flap hangs in
        iron.box((lip_x - .012, sy * .285 - .010, zc + .03), (lip_x + .05, sy * .285 + .010, zc + .125), long=2, m=m, mat=z.IRON)
        tb.bolt((lip_x + .018, sy * .295, zc + .095), (0, sy, 0), r=.018, h=.014, m=m, seg=8)

    # iced up: frost over the flange, the horn and the staves about it, icicles under the lip and the horn
    ic = z.Timber(715)
    r2 = random.Random(716)
    for i in range(13):
        y = -.25 + .5 * (i + r2.uniform(-.25, .25)) / 12
        icicle(ic, m, (lip_x - .008 + r2.uniform(-.004, .012), y, zc - hz - .012), .05 + .12 * r2.random() ** 1.6 + .03 * (abs(y) > .2), .011 + .008 * r2.random(), r2)
    for i in range(6):
        t = .35 + .5 * i / 5
        icicle(ic, m, (-.405 + (lip_x + .405) * t, r2.uniform(-.10, .10), h - .085 * t - .085), .03 + .06 * r2.random(), .009, r2)
    for x_, y_, rr, hh in ((-.43, .03, .075, .030), (-.50, -.08, .085, .028), (-.53, .10, .09, .030), (-.59, .0, .10, .026), (-.60, -.17, .075, .022), (-.60, .19, .07, .022)):
        t = (x_ + .405) / (lip_x + .405)
        frost(ic, m, (x_, y_, h - .085 * t * t * (3 - 2 * t) + .086 - .024 * t - abs(y_) * .10), (-.15, y_ * .6, 1), rr, hh, 800 + int(1000 * abs(x_ + y_)))
    for i in range(9):                                          # round the flange, thickest below
        a = 2 * math.pi * i / 9 + .2
        d = .165 + .02 * r2.random()
        y_, z_ = d * math.cos(a), d * math.sin(a)
        rr = math.sqrt(max(0.0, .292 ** 2 - (z_ - .03) ** 2))
        frost(ic, m, (-rr + .004, y_, h + z_), (-rr, 0, z_ - .03), .055 + .03 * r2.random(), .014, 820 + i)
    for i in range(7):                                          # frost along the barrel's top
        frost(ic, m, (r2.uniform(-.06, .06), -.27 + .09 * i, c + .285 - .4 * abs(-.27 + .09 * i) ** 2), (0, 0, 1), .07 + .03 * r2.random(), .022, 840 + i)
    col = z.collection(CART_COLS["cart_sprinkler"])
    staves, hoops = bt.obj("ip sprinkler barrel", col, bev=.012), bi.obj("ip sprinkler barrel hoops", col, bev=.004)
    for ob in (staves, hoops):
        face_out(ob, m @ Vector((0, 0, c)), m.to_3x3() @ Vector((0, 1, 0)), .36, .15)
    iced = ic.obj("ip ice cart frost", col, bev=0)
    PIVOTS["ice_flap"] = (lip_x + .018, 0.0, zc + .095)
    PIVOTS["ice mouth"] = (lip_x - .022, 0.0, zc)
    return [tb.obj("ip sprinkler cart timber", col, bev=.012), iron.obj("ip sprinkler cart iron", col, bev=.003), raw(sh, "ip ice cart mouth", col), staves, hoops, iced]


PIVOTS = {}


def raw(tb, name, col, bev=0.0):
    """Timber.obj for open shells (the mouth): their faces as they were wound."""
    ob = k.new_object(name, tb.bm, col, slots=z.SLOTS)
    tb.bm = None
    if bev:
        k.bevel(ob, bev, 1, angle=50)
    return ob


def flap():
    """The brass flap over the mouth, about its hinge: shut it hangs over the slot, turned up it lets the ice out."""
    tb, iron = z.Timber(717), z.Timber(718)
    I = Matrix.Identity(4)
    iron.log((0, -.30, 0), (0, .30, 0), .011, seg=10, m=I, mat=z.IRON)
    iron.box((-.052, -.272, -.165), (-.042, .272, -.012), long=1, m=I, mat=z.GOLD)
    for y in (-.2, 0.0, .2):                                    # its straps and studs
        iron.box((-.060, y - .016, -.160), (-.050, y + .016, .006), long=2, m=I, mat=z.IRON)
        iron.box((-.055, y - .016, -.008), (.006, y + .016, .008), long=0, m=I, mat=z.IRON)
        for h in (-.045, -.12):
            tb.bolt((-.060, y, h), (-1, 0, 0), r=.011, h=.009, m=I, seg=6)
    iron.box((-.056, -.276, -.172), (-.038, .276, -.158), long=1, m=I, mat=z.IRON)
    iron.log((.0, .30, 0), (.10, .30, .06), .009, seg=6, m=I, mat=z.IRON)                       # a lever with its weight
    iron.log((.10, .285, .06), (.10, .315, .06), .035, seg=12, m=I, mat=z.IRON)
    # a crust of frost here and there (12-25: six even lumps along the edge read as a row of teeth once it hung shut)
    for i, (y, h, r) in enumerate(((-.225, -.030, .034), (-.10, -.140, .020), (.115, -.026, .042), (.225, -.120, .026))):
        frost(tb, I, (-.053, y, h), (-1, 0, .1), r, .006, 860 + i)
    col = z.collection(CART_COLS["ice_flap"])
    return [tb.obj("ip ice flap studs", col, bev=0), iron.obj("ip ice flap", col, bev=.003)]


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


HOP_AX = .335                                                   # the hopper's axle over the cart's bed
HOP = [(.085, -.235), (.345, .175)]                             # its half section about the axle: foot, rim (x, z)
HOP_L = .36                                                     # half its length along the track


def sand_cart():
    tb, iron = z.Timber(721), z.Timber(722)
    rng = tb.rng
    top = chassis(tb, iron, rng)
    m = CART_FRAME
    ax = top + HOP_AX
    for sy in (-1, 1):                                          # the trestles: two legs and a head at each end, iron cheeks
        y = sy * .435
        for sx in (-1, 1):
            strut(tb, m, (sx * .30, top, y), (sx * .055, ax - .02, y), half=.034)
        tb.box((-.33, y - .042, top), (.33, y + .042, top + .06), long=0, m=m)
        tb.box((-.19, y - .026, top + .15), (.19, y + .026, top + .205), long=0, m=m)
        iron.box((-.075, y - .040, ax - .085), (.075, y + .040, ax + .06), long=2, m=m, mat=z.IRON)
        iron.log((0, y - sy * .055, ax), (0, y + sy * .062, ax), .034, seg=14, m=m, mat=z.IRON)
        tb.bolt((0, y + sy * .062, ax), (0, sy, 0), r=.030, h=.024, m=m, seg=10)
        for dx, dz in ((-.05, -.06), (.05, -.06), (-.05, .035), (.05, .035)):
            tb.bolt((dx, y + sy * .040, ax + dz), (0, sy, 0), r=.011, h=.009, m=m, seg=6)
    # the chute under the gate: an iron tray down to the kerb, its cheeks drawing in to the disc
    a, b = Vector((.115, 0, top + .115)), Vector((.455, 0, top - .035))
    down = (b - a)
    slope = math.atan2(down.z, down.x)
    L = math.hypot(down.x, down.z)
    cm = m @ Matrix.Translation(a) @ Matrix.Rotation(-slope, 4, "Y")
    for i in range(6):                                          # the tray in strips, narrowing
        x0, x1 = L * i / 6, L * (i + 1) / 6
        w = .27 - .15 * (i + 1) / 6
        iron.box((x0, -w - .012, -.012), (x1 + .002, w + .012, 0), long=1, m=cm, mat=z.IRON)
    for sy in (-1, 1):
        w0, w1 = .27, .12
        ang = math.atan2(sy * (w1 - w0), L)
        mm = cm @ Matrix.Translation((0, sy * w0, 0)) @ Matrix.Rotation(ang, 4, "Z")
        iron.box((0, -.007, -.012), (math.hypot(L, w1 - w0), .007, .085), long=0, m=mm, mat=z.IRON)
        iron.box((0, -.012, .078), (math.hypot(L, w1 - w0), .012, .094), long=0, m=mm, mat=z.GOLD)
        for i in range(4):
            tb.bolt((.04 + .1 * i, sy * .007, .04), (0, sy, 0), r=.011, h=.008, m=mm, seg=6)
        strut(iron, m, (.30, top - .02, sy * .15), (.37, top + .02, sy * .13), half=.014, mat=z.IRON)
    # the disc's bearing: an arm from the frame, a gear case with a brass cap; a belt wheel driven off the axle
    dx, dz = .515, top - .145
    iron.box((.18, -.035, dz - .11), (dx + .02, .035, dz - .065), long=0, m=m, mat=z.IRON)
    iron.log((dx, 0, dz - .125), (dx, 0, dz - .03), .046, seg=14, m=m, mat=z.IRON)
    iron.log((dx, 0, dz - .060), (dx, 0, dz - .035), .058, seg=14, m=m, mat=z.GOLD)
    tb.bolt((dx, 0, dz - .125), (0, 0, -1), r=.036, h=.026, m=m, seg=10)
    # a prop that catches the hopper when it lies over, a coil of rope on the bed's far side
    for sy in (-.24, .24):
        strut(tb, m, (.29, top + .02, sy), (.235, top + .10, sy), half=.026)
    rope = random.Random(724)
    for i in range(4):
        n_ = 14
        pts = [(-.27 + (.055 + .004 * i) * math.cos(2 * math.pi * q / n_), -.30 + .055 * math.sin(2 * math.pi * q / n_), top + .012 + .02 * i + rope.uniform(-.003, .003)) for q in range(n_ + 1)]
        for a_, b_ in zip(pts, pts[1:]):
            tb.log(a_, b_, .011, seg=6, m=m)
    # sand caught on the bed and the tray
    for i, (x_, y_, rx, ry) in enumerate(((-.18, .12, .12, .2), (.02, -.2, .16, .18), (.10, .24, .12, .12))):
        rime(tb, m @ Matrix.Translation((0, 0, top + .024)), x_, y_, rx, ry, SAND, 760 + i, .03)
    rime(tb, cm @ Matrix.Translation((0, 0, .022)), L * .5, 0, L * .42, .11, SAND, 765, .012)
    col = z.collection(CART_COLS["cart_sand"])
    PIVOTS["sand_hopper"] = (0.0, 0.0, ax)
    PIVOTS["sand_disc"] = (dx, 0.0, dz)
    PIVOTS["chute top"] = tuple(a)
    PIVOTS["chute foot"] = tuple(b)
    return [tb.obj("ip sand cart timber", col, bev=.010), iron.obj("ip sand cart iron", col, bev=.003)]


GATE_T = (.02, .46)                                             # the gate's part of the deck side's slant (foot 0 - rim 1)


def hopper():
    """The V hopper about its axle (its deck side +x): boards along it, end boards, iron corner straps, a brass bound rim;
    the gate's gap low on the deck side."""
    tb, iron = z.Timber(731), z.Timber(732)
    I = Matrix.Identity(4)
    (fx, fz), (rx, rz) = HOP
    slant, lean = math.hypot(rx - fx, rz - fz), math.atan2(rx - fx, rz - fz)
    for sg in (-1, 1):
        mm = Matrix.Translation((sg * fx, 0, fz)) @ Matrix.Rotation(sg * lean, 4, "Y")
        rows = [(0, .25), (.25, .5), (.5, .75), (.75, 1)] if sg < 0 else [(GATE_T[1] + .02, .73), (.73, 1)]
        for t0, t1 in rows:
            tb.box((-.018, -HOP_L, slant * t0 + .003), (.018, HOP_L, slant * t1 - .003), long=1, m=mm)
        for y in (-HOP_L + .03, 0.0, HOP_L - .03) if sg < 0 else (-HOP_L + .02, HOP_L - .02):          # straps down the side
            iron.box((sg * .020 - .005, y - .022, 0), (sg * .020 + .005, y + .022, slant), long=2, m=mm, mat=z.IRON)
            for t in (.12, .4, .65, .9):
                tb.bolt((sg * .025, y, slant * t), (sg, 0, 0), r=.011, h=.008, m=mm, seg=6)
        tb.box((sg * (rx + .012) - .032, -HOP_L - .05, rz - .02), (sg * (rx + .012) + .032, HOP_L + .05, rz + .034), long=1, m=I)
        iron.box((sg * (rx + .012) - .036, -HOP_L - .054, rz + .008), (sg * (rx + .012) + .036, HOP_L + .054, rz + .020), long=1, m=I, mat=z.GOLD)
    tb.box((-fx - .02, -HOP_L, fz - .03), (fx + .02, HOP_L, fz + .004), long=1, m=I)               # the floor
    for sy in (-1, 1):                                          # the ends: boards cut to the V, an iron plate on the axle
        y = sy * (HOP_L + .004)
        for t0, t1 in ((0, .33), (.33, .66), (.66, 1.0)):
            x0, x1 = fx + (rx - fx) * t0, fx + (rx - fx) * t1
            z0, z1 = fz + (rz - fz) * t0 + .003, fz + (rz - fz) * t1 - .003
            v0, v1 = tb.rng.choice(z.plank_windows())
            pts = [(-x0, z0), (x0, z0), (x1, z1), (-x1, z1)]
            front = [tb.bm.verts.new(Vector((px, y + .016, pz))) for px, pz in pts]
            back = [tb.bm.verts.new(Vector((px, y - .016, pz))) for px, pz in pts]
            faces = [front, list(reversed(back))] + [[front[i], back[i], back[(i + 1) % 4], front[(i + 1) % 4]] for i in range(4)]
            for q in faces:
                f = tb.bm.faces.new(q)
                f.material_index = z.WOOD
                for lp in f.loops:
                    co = lp.vert.co
                    lp[tb.uv].uv = (co.x + .4, v0 + (co.z - z0) / max(z1 - z0, 1e-4) * (v1 - v0))
        tb.box((-rx - .04, y - .03, rz - .02), (rx + .04, y + .03, rz + .034), long=0, m=I)
        iron.box((-rx - .044, y - .034, rz + .008), (rx + .044, y + .034, rz + .020), long=0, m=I, mat=z.GOLD)
        iron.box((-.06, y + sy * .012 - .006, -.10), (.06, y + sy * .012 + .006, .10), long=2, m=I, mat=z.IRON)
        for dx, dz in ((-.04, -.075), (.04, -.075), (-.04, .075), (.04, .075)):
            tb.bolt((dx, y + sy * .018, dz), (0, sy, 0), r=.012, h=.009, m=I, seg=6)
        for sg in (-1, 1):
            tb.bolt((sg * (rx + .012), y, rz + .034), (0, 0, 1), r=.024, h=.016, m=I, seg=8)
    # the inside, dark with old sand
    col = z.collection(CART_COLS["sand_hopper"])
    g = GATE_T[1]
    PIVOTS["sand_gate in hopper"] = (fx + (rx - fx) * g + .024, 0.0, fz + (rz - fz) * g)
    return [tb.obj("ip sand hopper timber", col, bev=.008), iron.obj("ip sand hopper iron", col, bev=.003)]


def gate():
    """The gate about its hinge (its top edge): shut it lies in the hopper's deck side, hanging down it."""
    tb, iron = z.Timber(733), z.Timber(734)
    (fx, fz), (rx, rz) = HOP
    slant, lean = math.hypot(rx - fx, rz - fz), math.atan2(rx - fx, rz - fz)
    mm = Matrix.Rotation(lean, 4, "Y")
    long_ = slant * (GATE_T[1] - GATE_T[0])
    half = HOP_L - .045
    for t0, t1 in ((0, .5), (.5, 1)):
        tb.box((-.040, -half, -long_ * t1 + .003), (-.008, half, -long_ * t0 - .003), long=1, m=mm)
    iron.log((0, -HOP_L + .01, 0), (0, HOP_L - .01, 0), .011, seg=8, m=Matrix.Identity(4), mat=z.IRON)
    for y in (-.22, 0.0, .22):
        iron.box((-.010, y - .020, -long_ + .01), (.002, y + .020, .012), long=2, m=mm, mat=z.IRON)
        for t in (.3, .75):
            tb.bolt((.002, y, -long_ * t), (1, 0, 0), r=.011, h=.008, m=mm, seg=6)
    iron.box((-.044, -half, -long_ - .002), (-.004, half, -long_ + .016), long=1, m=mm, mat=z.GOLD)
    col = z.collection(CART_COLS["sand_gate"])
    return [tb.obj("ip sand gate timber", col, bev=.006), iron.obj("ip sand gate iron", col, bev=.002)]


def disc():
    """The spreader: a brass disc on its shaft with six curved vanes, about its own middle (it turns about z)."""
    iron, tb = z.Timber(735), z.Timber(736)
    I = Matrix.Identity(4)
    iron.log((0, 0, -.034), (0, 0, .012), .017, seg=10, m=I, mat=z.IRON)
    iron.log((0, 0, -.012), (0, 0, 0), .155, seg=36, m=I, mat=z.GOLD)
    iron.log((0, 0, -.018), (0, 0, .006), .162, seg=36, m=I, mat=z.IRON, ends=False)
    for i in range(6):
        a = 2 * math.pi * i / 6
        pts = [(r * math.cos(a + 1.1 * (r / .15) ** 1.4), r * math.sin(a + 1.1 * (r / .15) ** 1.4)) for r in (.03, .06, .09, .12, .148)]
        for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
            d = Vector((x1 - x0, y1 - y0, 0))
            mm = Matrix.Translation((x0, y0, 0)) @ Matrix.Rotation(math.atan2(d.y, d.x), 4, "Z")
            iron.box((0, -.005, -.002), (d.length + .003, .005, .040), long=0, m=mm, mat=z.GOLD)
    tb.bolt((0, 0, .004), (0, 0, 1), r=.032, h=.036, m=I, seg=12)
    col = z.collection(CART_COLS["sand_disc"])
    return [iron.obj("ip sand disc", col, bev=.002), tb.obj("ip sand disc cap", col, bev=0)]


def heap():
    """The sand in the hopper about its axle: it fills the V, heaped over the rim (GlazeBridge lets it sink as it runs out)."""
    rng = random.Random(731)
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    nx, ny = 12, 16
    (fx, fz), (rx, rz) = HOP
    hx, hy, base = rx - .025, HOP_L - .02, rz - .012
    lumps = [(rng.uniform(-.2, .2), rng.uniform(-.3, .3), rng.uniform(.008, .020), rng.uniform(.05, .11)) for _ in range(11)]
    grid = {}
    for i in range(nx + 1):
        for j in range(ny + 1):
            u, v = -1 + 2 * i / nx, -1 + 2 * j / ny
            x, y = u * hx, v * hy
            d = max(abs(u), abs(v))
            h = .17 * (1 - d ** 1.5) + sum(a * math.exp(-((x - lx) ** 2 + (y - ly) ** 2) / (s * s)) for lx, ly, a, s in lumps)
            grid[i, j] = bm.verts.new((x, y, base + max(0.0, h * (1 - d ** 8))))
    foot = {}
    for i in range(nx + 1):
        for j in (0, ny):
            foot[i, j] = bm.verts.new((grid[i, j].co.x * fx / rx, grid[i, j].co.y, fz + .02))
    for j in range(ny + 1):
        for i in (0, nx):
            if (i, j) not in foot:
                foot[i, j] = bm.verts.new((math.copysign(fx * .9, grid[i, j].co.x), grid[i, j].co.y, fz + .02))
    quads = [(grid[i, j], grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1]) for i in range(nx) for j in range(ny)]
    quads += [(foot[i, 0], foot[i + 1, 0], grid[i + 1, 0], grid[i, 0]) for i in range(nx)]
    quads += [(grid[i, ny], grid[i + 1, ny], foot[i + 1, ny], foot[i, ny]) for i in range(nx)]
    quads += [(grid[0, j], grid[0, j + 1], foot[0, j + 1], foot[0, j]) for j in range(ny)]
    quads += [(foot[nx, j], foot[nx, j + 1], grid[nx, j + 1], grid[nx, j]) for j in range(ny)]
    for q in quads:
        f = bm.faces.new(q)
        f.smooth = True
        for lp in f.loops:
            co = lp.vert.co
            lp[uv].uv = (co.x + co.z, co.y)
    return [k.new_object("ip sand cart load", bm, z.collection(CART_COLS["sand_load"]), slots=("sand",))]


# ------------------------------------------------------------------ stills and export

def placed(name, x, zz):
    """Where a cart's parts stand with its cart at zz up the bridge: matrices by collection."""
    cart = GF @ Matrix.Translation((x, zz, RISE * zz / LEN + .1))
    return cart


def context(ice_at, sand_at, tip, lift, open_):
    c = z.collection("ip z3 context")
    if os.path.exists(BRIDGE_BLEND):
        with bpy.data.libraries.load(BRIDGE_BLEND) as (src, dst):
            dst.objects = [n for n in src.objects if n.startswith("ip bridge")]
        for o in dst.objects:
            if o is not None:
                c.objects.link(o)
    p.box("ctx water", -60, 60, 10.0, 118.0, -2.0, -.3, slot="ice", bev=0, col=c)
    ice = GF @ Matrix.Translation((TRACKS["sprinkler"], ice_at, RISE * ice_at / LEN + .1))
    sand = GF @ Matrix.Translation((TRACKS["sand"], sand_at, RISE * sand_at / LEN + .1))

    def at(v):
        return CART_FRAME @ Matrix.Translation(v)

    hop = sand @ at(PIVOTS["sand_hopper"]) @ Matrix.Rotation(math.radians(tip), 4, "Y")
    where = {"cart_sprinkler": ice, "cart_sand": sand,
             "ice_flap": ice @ at(PIVOTS["ice_flap"]) @ Matrix.Rotation(math.radians(lift), 4, "Y"),
             "sand_hopper": hop, "sand_load": hop @ Matrix.Translation((0, 0, -.03)),
             "sand_gate": hop @ Matrix.Translation(PIVOTS["sand_gate in hopper"]) @ Matrix.Rotation(math.radians(-open_), 4, "Y"),
             "sand_disc": sand @ at(PIVOTS["sand_disc"])}
    for name, m in where.items():
        for o in bpy.data.collections[CART_COLS[name]].objects:
            o.matrix_world = m @ o.matrix_world


def stills():
    os.makedirs(os.path.join(OUT, "ref"), exist_ok=True)
    context(5.0, 5.0, 24, 100, 34)
    k.preview_materials()
    sc, cam = k.still_setup(1200, 700, 35)
    k.neutral_light(sc)
    a08 = k.sheet("A08")

    def G(x, zz, h):
        return tuple(GF @ Vector((x, zz, RISE * zz / LEN + h)))

    shots = [
        ("ice_mouth", G(.75, 4.0, 1.15), G(2.2, 5.0, .55), 38, (k.exact("07"), None)),
        ("ice_mouth_low", G(.4, 5.3, .35), G(2.3, 5.0, .62), 45, None),
        ("ice_cart_a08", G(5.2, 2.9, 1.7), G(2.55, 5.0, .55), 38, (a08, (20, 380, 500, 650))),
        ("sand_chute", G(-.7, 4.0, 1.15), G(-2.25, 5.0, .5), 38, None),
        ("sand_cart_a08", G(-4.6, 3.0, 1.6), G(-2.55, 5.0, .55), 38, (a08, (20, 380, 500, 650))),
        ("both_from_the_foot", G(-.2, -2.6, 2.3), G(0, 4.0, .3), 26, (k.exact("07"), None)),
        ("brackets_left_below", G(-7.5, 2.0, -2.6), G(-2.6, 4.0, -.6), 26, None),
    ]
    for name, e, t_, lens, ref in shots:
        z.shoot(sc, cam, OUT, name, e, t_, lens, ref)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    track = rails()
    parts = {"cart_sprinkler": sprinkler(), "ice_flap": flap(), "cart_sand": sand_cart(), "sand_hopper": hopper(),
             "sand_gate": gate(), "sand_load": heap(), "sand_disc": disc()}
    print("IP_Z3_GLAZE rails", k.tris(track), " ".join("%s %d" % (n, k.tris(o)) for n, o in parts.items()))
    for n, v in PIVOTS.items():
        if n == "sand_gate in hopper":
            print("IP_Z3_PIVOTS %s (in the hopper) unity %.3f %.3f %.3f" % (n, v[0], v[2], v[1]))
        else:
            w = CART_FRAME @ Vector(v)
            print("IP_Z3_PIVOTS %s cart unity %.3f %.3f %.3f" % (n, w.x, w.z, w.y))
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    if "export" in args:
        print("IP_EXPORT", k.export(COL, "ip_z3_glaze_rails", "Z3", lod=False))
        for name, c in CART_COLS.items():
            print("IP_EXPORT", k.export(c, "ip_z3_%s" % name, "Z3", pivot=Matrix.Identity(4), lod=False))
    if "stills" in args:
        stills()


if __name__ == "__main__":
    main()

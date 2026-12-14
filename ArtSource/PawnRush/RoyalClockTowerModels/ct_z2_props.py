"""Royal clock tower Z2 (ct-lower, R1098): the clockmakers' props (A11), and where they go - the benches of the machine
room, the wall over them, the oil store's roof.

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python ct_z2_props.py

Each prop is built in its own frame (front towards -y, standing on z = 0) and placed by a matrix:
  - oil_can: A11's brass oiler - a banded bell body, a shoulder, the pump cap and knob, a C handle, the long spout;
  - oil_shelf: A11's two-tier oak shelf with ball-topped posts and gold corner plates, two banded casks below, three
    oilers on top;
  - toolbox: A11's chest with gold corners, its lid open upright, spanners and screwdrivers leaning in it;
  - gear_pile: A11's heap of four brass wheels;
  - spring: A11's flat spiral spring lying down, its outer end hooked, a rivet;
  - key: A11's winding key hung from an oak plaque by a ring (the wall is ct-shell's, the plaque is ours);
  - clock: A11's mantel clock - stepped oak plinth on feet, brass columns, the white enamel dial (gold dots, no
    numerals), its hands, a gold cornice, the slate roof and the gold finial.
The oiler's own can goes with him (the user's Tripo figure); these are the room's. Writes ct_z2_props.blend,
stills/z2/props_*.png.
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ct_kit as k   # noqa: E402
import ct_z2_common as z   # noqa: E402
import ct_z2_ref as R   # noqa: E402
import bpy   # noqa: E402
import bmesh   # noqa: E402
from mathutils import Matrix, Vector   # noqa: E402

U3 = lambda mx: mx.to_3x3().to_4x4()


def _P(mx, x, y, zz):
    return mx @ Vector((x, y, zz))


def _N(mx, v):
    return (mx.to_3x3() @ Vector(v)).normalized()


def pipe(m, mx, pts, r0, r1, slot, seg=8):
    """A bent rod through local points, its radius going r0 -> r1."""
    n = len(pts) - 1
    for i in range(n):
        p0, p1 = Vector(pts[i]), Vector(pts[i + 1])
        d = (p1 - p0) * .08
        z.cyl(m, _P(mx, *(p0 - d)), _P(mx, *(p1 + d)), r0 + (r1 - r0) * i / n, slot, seg=seg,
              r1=r0 + (r1 - r0) * (i + 1) / n, caps=(i in (0, n - 1)))


def strip(m, mx, pts, w, t, slot):
    """A flat strip standing on z 0 (height w, thickness t) along local xy points."""
    for p0, p1 in zip(pts, pts[1:]):
        p0, p1 = Vector((*p0, 0)), Vector((*p1, 0))
        d = p1 - p0
        z.obox(m, mx @ ((p0 + p1) / 2 + Vector((0, 0, w / 2))), (d.length + t * .9, t, w), slot,
               mx_rot=U3(mx) @ Matrix.Rotation(math.atan2(d.y, d.x), 4, "Z"), bev=0, seg=1)


def _arc(cx, cy, r, a0, a1, n):
    """Points on a circle arc (degrees a0 -> a1), for rounded profile corners."""
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)), cy + r * math.sin(math.radians(a0 + (a1 - a0) * i / n)))
            for i in range(n + 1)]


def _bezier(p0, p1, p2, n):
    return [tuple((1 - t) ** 2 * a + 2 * (1 - t) * t * b + t * t * c for a, b, c in zip(p0, p1, p2))
            for t in (i / n for i in range(n + 1))]


def oil_can(m, mx, s=1.0, pump=True):
    """A11's oiler, ~0.45 m tall at s = 1, measured off the sheet cell in its pixels (640 px = 0.45 m, the axis at
    sheet x 265): a stepped foot with a rolled band, the bell body with a fine line, the rounded shoulder, a neck ring,
    the neck, a fat rounded collar, the pump head with its cross-yoke and pin bosses, the plunger rod with a collar, the
    knob disc; the C handle from the collar out and down into the body; the spout from the yoke's right boss up to the
    right, thinning, curving up at the tip. pump=False: the shelf's plain oilers - a domed cap with a small knob, the
    spout out of the shoulder."""
    K = .45 / 640 * s
    P = lambda pts: [(a * K, b * K) for a, b in pts]
    body = ([(0, 0), (176, 0)] + _arc(176, 10, 10, -90, 90, 4) + [(166, 22)] + _arc(164, 38, 16, -90, 90, 5)
            + [(158, 56), (153, 70), (150, 90), (148, 150), (150, 154), (150, 160), (147, 164), (144, 220)]
            + _arc(96, 225, 50, 0, 80, 6) + [(97, 282), (100, 284)] + _arc(100, 290, 6, -90, 90, 3)
            + [(84, 298), (82, 330)] + _arc(90, 348, 18, -110, 110, 6) + [(80, 366), (80, 415), (60, 422), (0, 424)])
    if not pump:
        body = body[:body.index((80, 366))] + _arc(0, 366, 80, 0, 90, 7)
        z.lathe(m, P(body), "brass", mx, seg=22)
        z.lathe(m, P([(0, 0), (26, 0), (18, 20)] + _arc(0, 52, 34, -70, 90, 7)), "brass",
                mx @ Matrix.Translation((0, 0, 440 * K)), seg=18)
        hp = (_bezier((-92, 345), (-205, 405), (-238, 300), 7) + _bezier((-238, 300), (-250, 165), (-146, 150), 7)[1:])
        pipe(m, mx, [(x * K, 0, y * K) for x, y in hp], 15 * K, 15 * K, "brass", seg=8)
        for x, y in (hp[0], hp[-1]):
            z.ball(m, _P(mx, x * K, 0, y * K), 17 * K, "brass", seg=8)
        sp = _bezier((110, 255), (260, 330), (330, 560), 12)
        pipe(m, mx, [(x * K, 0, y * K) for x, y in sp], 20 * K, 11 * K, "brass", seg=8)
        z.tube(m, _P(mx, 100 * K, 0, 250 * K), _P(mx, 135 * K, 0, 268 * K), 12 * K, 27 * K, "brass", seg=14)
        return
    z.lathe(m, P(body), "brass", mx, seg=24)
    # the plunger: a collar on the head, the rod, a collar under the knob, the knob disc (rounded rims)
    rod = ([(0, 0), (34, 0), (36, 8), (34, 22), (20, 26), (19, 120), (30, 124), (30, 136), (22, 140)]
           + [(66, 140)] + _arc(66, 158, 18, -90, 90, 5) + [(56, 178), (0, 180)])
    z.lathe(m, P(rod), "brass", mx @ Matrix.Translation((0, 0, 424 * K)), seg=16)
    # the cross-yoke over the head: a bar left-right, a round boss with a pin at each end
    yz = 405 * K
    ym = mx @ Matrix.Rotation(math.radians(-35), 4, "Z")
    z.obox(m, _P(ym, 0, 0, yz), (230 * K, 50 * K, 30 * K), "brass", mx_rot=U3(ym), bev=10 * K, seg=2)
    for sx in (-1, 1):
        c = _P(ym, sx * 112 * K, 0, yz)
        z.cyl(m, c + _N(ym, (0, -1, 0)) * 30 * K, c + _N(ym, (0, 1, 0)) * 30 * K, 25 * K, "brass", seg=12)
        z.dome(m, c + _N(ym, (0, -1, 0)) * 30 * K, _N(ym, (0, -1, 0)), 11 * K, 8 * K, "brass", seg=8)
        z.dome(m, c + _N(ym, (0, 1, 0)) * 30 * K, _N(ym, (0, 1, 0)), 11 * K, 8 * K, "brass", seg=8)
    boss = _P(ym, 112 * K, -30 * K, yz)
    for sx in (-1, 1):
        z.dome(m, _P(mx, sx * 62 * K, -40 * K, 395 * K), _N(mx, (0, -1, 0)), 6 * K, 4 * K, "brass", seg=6)
    # the C handle: off the collar (left), out and down, back into the body above the fine line
    hp = (_bezier((-92, 345), (-205, 405), (-238, 300), 7) + _bezier((-238, 300), (-250, 165), (-146, 150), 7)[1:])
    pipe(m, mx, [(x * K, 0, y * K) for x, y in hp], 15 * K, 15 * K, "brass", seg=8)
    for x, y in (hp[0], hp[-1]):
        z.ball(m, _P(mx, x * K, 0, y * K), 17 * K, "brass", seg=8)
    # the spout from the right boss, up and out, a little concave, thinning to the tip
    bl = mx.inverted() @ boss
    sp = _bezier((bl.x / K, bl.z / K), (230, 500), (300, 640), 12)
    pipe(m, mx, [(x * K, bl.y * (1 - i / 12), y * K) for i, (x, y) in enumerate(sp)], 17 * K, 10 * K, "brass", seg=8)
    z.dome(m, _P(mx, 300 * K, 0, 640 * K), _N(mx, (.45, 0, .9)), 10 * K, 4 * K, "brass", seg=8)


def cask(m, mx, h=.48, r=.16, staves=14, knob=True):
    """A11's little oil cask: oak staves (each its own turned sector, a hairline gap between), a dark core showing in
    the gaps, a lid sunk in the chime with a gold knob, two fat gold hoops with rivets and thin rims at the ends."""
    def rr(t):          # the bulge: r at the middle, 0.86 r at the ends
        return r * (.86 + .14 * math.sin(math.pi * t))
    prof = [(rr(i / 10), h * i / 10) for i in range(11)]
    z.lathe(m, [(0, .01)] + [(a - .006, b) for a, b in prof[:]] + [(0, h - .01)], "walnut", mx, seg=14)
    step = 360.0 / staves
    for i in range(staves):
        z.lathe(m, [(a * .965, b) for a, b in prof[:1]] + prof + [(prof[-1][0] * .965, h)], "wood", mx,
                seg=3, angle=step - 1.6, start=i * step + .8)
    # the lid, sunk 2 cm in the chime, and the knob
    z.lathe(m, [(0, h - .02), (rr(1) * .93, h - .02), (rr(1) * .93, h - .012), (0, h - .012)], "wood", mx, seg=20)
    if knob:
        z.lathe(m, [(0, 0), (r * .16, 0), (r * .1, r * .08), (r * .09, r * .16)] + _arc(0, r * .26, r * .14, -50, 90, 5),
                "gold", mx @ Matrix.Translation((0, 0, h - .012)), seg=14)
    # hoops: fat ones at a quarter from each end, thin rims at the chimes; rivets round the fat ones
    for t, w, th in ((.24, .11, .022), (.76, .11, .022), (.035, .05, .012), (.965, .05, .012)):
        a = rr(t)
        z.tube(m, _P(mx, 0, 0, h * (t - w / 2)), _P(mx, 0, 0, h * (t + w / 2)), a - .01, a + th, "gold", seg=18, bev=.004)
        if w > .1:
            for j in range(8):
                ang = math.tau * (j + .5) / 8
                z.dome(m, _P(mx, (a + th) * math.cos(ang), (a + th) * math.sin(ang), h * t),
                       _N(mx, (math.cos(ang), math.sin(ang), 0)), .011, .007, "gold", seg=6)


def oil_shelf(m, mx, W=1.0, D=.62, H=.97):
    """A11's two-tier oak shelf, measured off the sheet (W = the posts' outsides, 1 m = 485 sheet px): fat square posts
    with big balls on top and blocky feet, a deep top board with an apron (0.76..0.97), the bottom board (0.16..0.30),
    gold L plates on every front post at both boards with a boss on each face, two casks below, three oilers on top."""
    R3 = U3(mx)
    pw = .15
    xs, ys = (-W / 2 + pw / 2, W / 2 - pw / 2), (-D / 2 + pw / 2, D / 2 - pw / 2)
    for x in xs:
        for y in ys:
            z.obox(m, _P(mx, x, y, (H + .14) / 2), (pw, pw, H - .14), "wood", mx_rot=R3, bev=.025, seg=2,
                   grain=_N(mx, (0, 0, 1)))
            z.obox(m, _P(mx, x, y, .07), (pw + .04, pw + .04, .14), "wood", mx_rot=R3, bev=.03, seg=2)
            z.lathe(m, [(0, 0), (.05, 0), (.04, .02), (.035, .035)] + _arc(0, .1, .072, -65, 90, 8), "wood",
                    mx @ Matrix.Translation((x, y, H)), seg=18)
    # the boards: planks inside a frame of aprons
    for z0, z1, ap in ((.16, .30, .14), (.76, .97, .21)):
        z.obox(m, _P(mx, 0, 0, z1 - .025), (W - 2 * pw + .02, D - 2 * pw + .06, .05), "wood", mx_rot=R3, bev=.01, seg=1)
        for y, d in ((-D / 2 + .035, .07), (D / 2 - .035, .07)):
            z.obox(m, _P(mx, 0, y, z1 - ap / 2), (W - 2 * pw + .01, d, ap), "wood", mx_rot=R3, bev=.02, seg=2)
        for x in xs:
            z.obox(m, _P(mx, x, 0, z1 - ap / 2), (.07, D - 2 * pw + .01, ap), "wood", mx_rot=R3, bev=.02, seg=2)
        zc = (z0 + z1) / 2
        for sx, x in zip((-1, 1), xs):
            # the gold L plate round the front post's outer corner: a front leaf and a side leaf, a boss on each
            fy = -D / 2 - .006
            z.obox(m, _P(mx, x, fy, zc), (pw + .02, .012, .16), "gold", mx_rot=R3, bev=.006, seg=1)
            z.obox(m, _P(mx, x + sx * (pw / 2 + .006), -D / 2 + .08, zc), (.012, .16, .16), "gold", mx_rot=R3, bev=.006,
                   seg=1)
            z.dome(m, _P(mx, x, fy - .006, zc), _N(mx, (0, -1, 0)), .032, .02, "gold", seg=10)
            z.dome(m, _P(mx, x + sx * (pw / 2 + .012), -D / 2 + .08, zc), _N(mx, (sx, 0, 0)), .03, .018, "gold", seg=10)
            for dx in (-.055, .055):
                for dz in (-.055, .055):
                    z.dome(m, _P(mx, x + dx, fy - .006, zc + dz), _N(mx, (0, -1, 0)), .008, .005, "gold", seg=5)
    for x in (-.19, .19):
        cask(m, mx @ Matrix.Translation((x, -.04, .30)), h=.42, r=.165)
    for x, s, pmp in ((-.24, 1.3, True), (.12, 1.0, False), (.34, .85, False)):
        oil_can(m, mx @ Matrix.Translation((x, .02, H)), s=s, pump=pmp)


def spanner_outline(L, w, R1, R2, g1, g2, d1, d2, n=10):
    """A double open-ended spanner, flat, along local y (length L between the head centres): shaft width w, heads
    R1 (top) and R2 (bottom), their jaws g wide and d deep, opening up and down."""
    def arc(cy, R, a0, a1):
        return [(R * math.cos(a0 + (a1 - a0) * i / n), cy + R * math.sin(a0 + (a1 - a0) * i / n)) for i in range(n + 1)]
    t, b = L / 2, -L / 2
    aw1, ag1 = math.acos(w / (2 * R1)), math.acos(g1 / (2 * R1))
    aw2, ag2 = math.acos(w / (2 * R2)), math.acos(g2 / (2 * R2))
    pts = [(-g1 / 2, t + R1 - d1), (g1 / 2, t + R1 - d1)]
    pts += arc(t, R1, ag1, -aw1)
    pts += arc(b, R2, aw2, -ag2)
    pts += [(g2 / 2, b - R2 + d2), (-g2 / 2, b - R2 + d2)]
    pts += arc(b, R2, -math.pi + ag2, -math.pi - aw2)
    pts += arc(t, R1, math.pi + aw1, math.pi - ag1)
    return pts


def _corner_cap(m, mx, x, y, zz, sx, sy, sz, a=.1, slot="gold"):
    """A gold corner guard on a box corner (signs sx, sy, sz point out of the corner): three leaves, a rivet on each."""
    R3 = U3(mx)
    t = .012
    z.obox(m, _P(mx, x - sx * a / 2 + sx * t / 2, y + sy * t / 2, zz - sz * a / 2), (a, t, a), slot, mx_rot=R3, bev=.006, seg=1)
    z.obox(m, _P(mx, x + sx * t / 2, y - sy * a / 2 + sy * t / 2, zz - sz * a / 2), (t, a, a), slot, mx_rot=R3, bev=.006, seg=1)
    z.obox(m, _P(mx, x - sx * a / 2, y - sy * a / 2, zz + sz * t / 2), (a, a, t), slot, mx_rot=R3, bev=.006, seg=1)
    z.dome(m, _P(mx, x - sx * a * .5, y + sy * t, zz - sz * a * .5), _N(mx, (0, sy, 0)), .016, .01, slot, seg=8)
    z.dome(m, _P(mx, x + sx * t, y - sy * a * .5, zz - sz * a * .5), _N(mx, (sx, 0, 0)), .016, .01, slot, seg=8)
    z.dome(m, _P(mx, x - sx * a * .5, y - sy * a * .5, zz + sz * t), _N(mx, (0, 0, sz)), .016, .01, slot, seg=8)


def toolbox(m, mx, W=.8, D=.6, H=.44):
    """A11's tool chest: a plinth band, plank walls with a seam, a top rim, gold corner guards top and bottom with
    rivets, a gold lock plate; the lid open past upright on two gold hinges, a shallow tray with planks inside, its own
    guards and catch; inside a sloping rack with two open-ended spanners and three screwdrivers lying on it (handles
    to the front, heads up at the back) as the sheet shows them."""
    R3 = U3(mx)
    t = .04
    pb = .07                                    # the plinth band
    z.obox(m, _P(mx, 0, 0, pb / 2), (W + .03, D + .03, pb), "wood", mx_rot=R3, bev=.015, seg=2)
    z.obox(m, _P(mx, 0, 0, pb + .015), (W - .02, D - .02, .03), "wood", mx_rot=R3, bev=.005, seg=1)
    for (cx, cy, sx, sy, gr) in ((0, -D / 2 + t / 2, W, t, (1, 0, 0)), (0, D / 2 - t / 2, W, t, (1, 0, 0)),
                                 (-W / 2 + t / 2, 0, t, D - 2 * t, (0, 1, 0)), (W / 2 - t / 2, 0, t, D - 2 * t, (0, 1, 0))):
        hz = (H - pb - .05) / 2
        for k_ in range(2):          # two boards a wall, a seam between
            z.obox(m, _P(mx, cx, cy, pb + hz * (k_ + .5)), (sx, sy, hz - .006), "wood", mx_rot=R3, bev=.008, seg=1,
                   grain=_N(mx, gr))
    # the top rim
    for (cx, cy, sx, sy) in ((0, -D / 2 + t / 2, W + .012, t + .012), (0, D / 2 - t / 2, W + .012, t + .012),
                             (-W / 2 + t / 2, 0, t + .012, D), (W / 2 - t / 2, 0, t + .012, D)):
        z.obox(m, _P(mx, cx, cy, H - .025), (sx, sy, .05), "wood", mx_rot=R3, bev=.012, seg=2)
    for sx in (-1, 1):
        for sy in (-1, 1):
            _corner_cap(m, mx, sx * (W / 2 + .016), sy * (D / 2 + .016), H + .004, sx, sy, 1, a=.14)
            _corner_cap(m, mx, sx * (W / 2 + .016), sy * (D / 2 + .016), -.004, sx, sy, -1, a=.14)
    # the lock plate, its boss and a key hole ring
    z.obox(m, _P(mx, 0, -D / 2 - .012, H - .06), (.14, .016, .12), "gold", mx_rot=R3, bev=.008, seg=1)
    z.dome(m, _P(mx, 0, -D / 2 - .02, H - .06), _N(mx, (0, -1, 0)), .03, .018, "gold", seg=12)
    for dx in (-.055, .055):
        z.dome(m, _P(mx, dx, -D / 2 - .02, H - .025), _N(mx, (0, -1, 0)), .01, .006, "gold", seg=6)
    # the lid: open 100 degrees about the back top edge
    lid = mx @ Matrix.Translation((0, D / 2, H)) @ Matrix.Rotation(math.radians(-112), 4, "X")
    L3 = U3(lid)
    lt = .09
    z.obox(m, _P(lid, 0, -D / 2, .02), (W, D, .04), "wood", mx_rot=L3, bev=.01, seg=1)
    for k_ in range(2):
        z.obox(m, _P(lid, 0, -D / 2 + (k_ - .5) * D / 2.1, .045), (W - 2 * t, D / 2.1 - .01, .012), "wood", mx_rot=L3,
               bev=.004, seg=1)
    for (cx, cy, sx, sy) in ((0, -D + t / 2, W, t), (0, -t / 2, W, t), (-W / 2 + t / 2, -D / 2, t, D),
                             (W / 2 - t / 2, -D / 2, t, D)):
        z.obox(m, _P(lid, cx, cy, lt / 2), (sx, sy, lt), "wood", mx_rot=L3, bev=.012, seg=2)
    for sx in (-1, 1):
        _corner_cap(m, lid, sx * (W / 2 + .016), -D - .016, -.004, sx, -1, -1, a=.13)
        _corner_cap(m, lid, sx * (W / 2 + .016), -D - .016, lt + .004, sx, -1, 1, a=.13)
    z.obox(m, _P(lid, 0, -D - .01, lt * .5), (.12, .016, .07), "gold", mx_rot=L3, bev=.006, seg=1)
    z.dome(m, _P(lid, 0, -D - .018, lt * .5), _N(lid, (0, -1, 0)), .014, .008, "gold", seg=8)
    # two hinges: a leaf on the box's back rim and one on the lid, a knuckle between, rivets
    for hx in (-W / 3.2, W / 3.2):
        z.obox(m, _P(mx, hx, D / 2 + .01, H - .04), (.13, .01, .07), "gold", mx_rot=R3, bev=.004, seg=1)
        z.obox(m, _P(lid, hx, .01, lt * .55), (.13, .01, .07), "gold", mx_rot=L3, bev=.004, seg=1)
        # the leaves the sheet shows from the front: over the box's back rim and over the lid's back rim
        z.obox(m, _P(mx, hx, D / 2 - t / 2, H + .006), (.12, t + .03, .012), "gold", mx_rot=R3, bev=.004, seg=1)
        z.obox(m, _P(lid, hx, -t / 2, lt + .006), (.12, t + .03, .012), "gold", mx_rot=L3, bev=.004, seg=1)
        for dx in (-.04, .04):
            z.dome(m, _P(mx, hx + dx, D / 2 - t / 2, H + .012), _N(mx, (0, 0, 1)), .009, .006, "gold", seg=6)
            z.dome(m, _P(lid, hx + dx, -t / 2, lt + .012), _N(lid, (0, 0, 1)), .009, .006, "gold", seg=6)
        z.cyl(m, _P(mx, hx - .065, D / 2 + .018, H + .005), _P(mx, hx + .065, D / 2 + .018, H + .005), .016, "gold",
              seg=10)
        for dx in (-.04, .04):
            z.dome(m, _P(mx, hx + dx, D / 2 + .015, H - .045), _N(mx, (0, 1, 0)), .009, .006, "gold", seg=6)
    # the rack inside: a board sloping up to the back, low dividers
    y0, y1, z0, z1 = -D / 2 + t + .01, D / 2 - t - .01, H - .06, H + .1     # the tools ride high, as drawn
    ang = math.atan2(z1 - z0, y1 - y0)
    Ls = math.hypot(z1 - z0, y1 - y0)
    rack = mx @ Matrix.Translation((0, (y0 + y1) / 2, (z0 + z1) / 2)) @ Matrix.Rotation(ang, 4, "X")
    z.obox(m, _P(rack, 0, 0, -.012), (W - 2 * t, Ls, .024), "wood", mx_rot=U3(rack), bev=.005, seg=1,
           grain=_N(rack, (1, 0, 0)))
    for yy in (-Ls * .3, Ls * .1):
        z.obox(m, _P(rack, 0, yy, .006), (W - 2 * t, .03, .012), "wood", mx_rot=U3(rack), bev=.004, seg=1)
    # a dark well under the rack (the box's inside below it)
    z.obox(m, _P(mx, 0, 0, pb + .04), (W - 2 * t, D - 2 * t, .02), "walnut", mx_rot=R3, bev=0, seg=1)
    # the tools on the rack (rack frame: y up the slope, z off the board)
    for x in (-.25, -.12):
        so = spanner_outline(.33, .055, .072, .06, .066, .054, .08, .064)
        z.prism(m, so, 0, .02, "gold", rack @ Matrix.Translation((x, .02, .012)), bev=.007, seg=2)
    for x in (.02, .13, .24):
        f = rack @ Matrix.Translation((x, -Ls / 2 + .03, .045)) @ Matrix.Rotation(-math.pi / 2, 4, "X") \
            @ Matrix.Diagonal((1.35, 1.35, 1.35, 1))
        # f: local z up the slope; the handle (bulb, waist, flutes read by the turning), the gold ferrule, the shaft,
        # the flat tip
        hdl = [(0, 0), (.022, 0), (.03, .015), (.032, .05), (.028, .085), (.03, .11), (.024, .13), (.018, .14), (0, .14)]
        z.lathe(m, hdl, "wood", f, seg=12)
        z.lathe(m, [(0, 0), (.02, 0), (.02, .025), (.012, .03), (0, .03)], "gold", f @ Matrix.Translation((0, 0, .14)),
                seg=12)
        z.cyl(m, _P(f, 0, 0, .17), _P(f, 0, 0, .29), .009, "gold", seg=8)
        z.obox(m, _P(f, 0, 0, .3), (.022, .008, .03), "gold", mx_rot=U3(f), bev=.003, seg=1)


def gear_pile(m, mx, s=1.0):
    """A11's heap of four brass wheels standing up on their rims and leaning on each other, measured off the sheet:
    the big one behind (16 short square teeth, eight spokes), a middle one front left (12, seven), one front right
    (11, eight), a little one in front at the bottom (9, six). Chunky rims with a raised bead round the inside,
    hubs with a boss."""
    for (x, y, r, n, sp, tilt, lean, spin) in ((.06, .12, .32, 16, 8, -8, 6, 4), (-.2, -.04, .22, 12, 7, 12, 4, 10),
                                              (.21, -.07, .175, 11, 8, -14, 3, 0), (.0, -.17, .095, 9, 6, 6, 0, 8)):
        rs, th = r * s, (.03 + .1 * r) * s
        c = _P(mx, x * s, y * s, rs + .004 * s)
        nrm = _N(mx, Matrix.Rotation(math.radians(tilt), 3, "Z") @ Matrix.Rotation(math.radians(lean), 3, "X")
                 @ Vector((0, -1, 0)))
        rim, hub = .2 * rs, .27 * rs
        big = r > .3
        z.gear(m, c, nrm, rs, n, th, "gold", rim=rim, hub=hub, spokes=sp, spoke_w=.15 * rs, tooth_h=.17 * rs,
               bev=.014 * s, boss=big, spin=math.radians(spin))
        if not big:     # the front wheels' hubs are rings with a bore (the sheet), not bosses
            z.tube(m, c - nrm * th * .9, c + nrm * th * .9, hub * .38, hub * .62, "gold", seg=24, bev=.006 * s)
        # the bead on the rim's face (both faces) and a ring round the hub
        inner = rs - .17 * rs - rim
        for side in (-1, 1):
            z.torus(m, c + nrm * side * th * .5, nrm, inner + rim * .28, rim * .16, "gold", seg=28, rseg=5)
            z.torus(m, c + nrm * side * th * .62, nrm, hub * .95, hub * .14, "gold", seg=16, rseg=5)


def band(m, mx, pts, z0, z1, t, slot, caps=True):
    """A smooth flat strip (a spring's, a strap's) standing z0..z1, thickness t, along local xy points: one mesh with
    its own UVs (u = metres along it, v = height), mitred at every point."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    P = [Vector((x, y, 0)) for x, y in pts]
    n = len(P)
    rings, us = [], [0.0]
    for i in range(1, n):
        us.append(us[-1] + (P[i] - P[i - 1]).length)
    for i in range(n):
        d = (P[min(i + 1, n - 1)] - P[max(i - 1, 0)]).normalized()
        nn = Vector((-d.y, d.x, 0))
        o, q = P[i] + nn * t / 2, P[i] - nn * t / 2
        rings.append([bm.verts.new((o.x, o.y, z0)), bm.verts.new((o.x, o.y, z1)), bm.verts.new((q.x, q.y, z1)),
                      bm.verts.new((q.x, q.y, z0))])
    vv = [(0, 0), (0, 1), (1, 1), (1, 0)]
    for i in range(n - 1):
        a, b = rings[i], rings[i + 1]
        for k_ in range(4):
            j = (k_ + 1) % 4
            f = bm.faces.new((a[k_], b[k_], b[j], a[j]))
            for l in f.loops:
                ii = 0 if l.vert in a else 1
                co = l.vert.co
                side = k_ in (1, 3)       # top / bottom edges: v across the thickness
                l[uvl].uv = ((us[i + ii]), (co.z if not side else co.z + (l.vert in (a[2], a[3], b[2], b[3])) * t))
    if caps:
        for r in (rings[0], list(reversed(rings[-1]))):
            f = bm.faces.new(r)
            for l in f.loops:
                l[uvl].uv = (l.vert.co.x, l.vert.co.z)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.transform(mx)
    m.append(bm, slot, "keep", sharp=40.0)


def spring(m, mx, r=.3, r0=.075, turns=6, w=.11, t=.012):
    """A11's mainspring lying down: a broad strip in five close turns (brushed brass faces, bright gold edges), its
    inner end curled back into a little hook, its outer end running on and bent out into a U tab; a gold bridle band
    over the outer turn by the tab, riveted. Outer end at the front right (the sheet's view)."""
    end = math.radians(-55)                       # where the outer end comes out
    a0 = end - turns * math.tau
    N = turns * 40
    pts = []
    for i in range(N + 1):
        f = i / N
        a = a0 + turns * math.tau * f
        rr = r0 + (r - r0) * f
        pts.append((rr * math.cos(a), rr * math.sin(a)))
    # the inner hook: from the first point, a tight half turn the other way
    c0 = Vector(pts[0]) * ((r0 - .036) / r0)
    a_in = math.atan2(pts[0][1], pts[0][0])
    hook = [(c0.x + .036 * math.cos(a_in - math.pi * j / 8), c0.y + .036 * math.sin(a_in - math.pi * j / 8))
            for j in range(9, 0, -1)]
    # the outer end: on along the tangent, then a U outwards and back
    e = Vector(pts[-1])
    tg = Vector((-math.sin(end), math.cos(end)))
    rad = Vector((math.cos(end), math.sin(end)))
    run = [tuple(e + tg * .025 * j) for j in range(1, 4)]
    p1 = e + tg * .075
    u = [tuple(p1 + rad * .022 - tg * 0 + (rad * -math.cos(math.pi * j / 8) + tg * math.sin(math.pi * j / 8)) * .022)
         for j in range(1, 9)]
    back = [tuple(p1 + rad * .044 - tg * .03)]
    allp = hook + pts + run + u + back
    band(m, mx, allp, 0, w, t, "brass")
    for zz in (0, w - .006):
        band(m, mx, allp, zz, zz + .006, t + .004, "gold", caps=False)
    # the bridle band over the outer turn, by the tab, and its rivet
    bb = [((r + t) * math.cos(a), (r + t) * math.sin(a)) for a in
          (end - math.radians(70) + math.radians(70) * j / 14 for j in range(15))]
    band(m, mx, bb, -.008, w + .008, .012, "gold")
    am = end - math.radians(40)
    z.dome(m, _P(mx, (r + t + .006) * math.cos(am), (r + t + .006) * math.sin(am), w / 2),
           _N(mx, (math.cos(am), math.sin(am), 0)), .022, .014, "gold", seg=12)


def key(m, mx, plaque=True):
    """A11's winding key on its plaque. Frame: the plaque's back on y = 0 (the wall), the peg at z 0 standing out
    towards -y. The key, off the sheet: a gold ring over the peg, the key's eye through it, a flat butterfly bow (two
    round wings with bores joined by a waist) with a ball in its middle, a collar of rings, the shank, the square
    socket with its bore."""
    R3 = U3(mx)
    ky = -.165
    if plaque:
        pl = [(x * .2, zz * .1) for x, zz in
              [(-1, -1), (1, -1), (1, 1), (-1, 1)]]
        z.prism(m, pl, 0, .07, "wood", mx @ Matrix.Rotation(math.pi / 2, 4, "X"), bev=.03, seg=3)
        for x in (-.135, .135):
            z.dome(m, _P(mx, x, -.07, 0), _N(mx, (0, -1, 0)), .032, .022, "gold", seg=12)
    z.cyl(m, _P(mx, 0, -.065, .0), _P(mx, 0, -.215, .0), .034, "wood", seg=14)
    z.lathe(m, [(0, 0), (.036, 0), (.04, .01), (.036, .02), (0, .022)], "wood", z.frame(_P(mx, 0, -.215, 0),
                                                                                         _N(mx, (0, -1, 0))), seg=14)
    # the ring over the peg and the key's eye through it
    z.torus(m, _P(mx, 0, ky, -.004), _N(mx, (0, 1, 0)), .05, .01, "gold", seg=24, rseg=8)
    z.torus(m, _P(mx, 0, ky, -.086), _N(mx, (1, 0, 0)), .03, .009, "gold", seg=18, rseg=6)
    bz = -.215
    z.cyl(m, _P(mx, 0, ky, -.12), _P(mx, 0, ky, bz + .03), .016, "gold", seg=10)
    # the butterfly bow: two wings (rings with bores), the waist between, a ball in the middle
    for sx in (-1, 1):
        z.tube(m, _P(mx, sx * .11, ky - .017, bz), _P(mx, sx * .11, ky + .017, bz), .042, .086, "gold", seg=32,
               bev=.01)
    z.obox(m, _P(mx, 0, ky, bz - .01), (.15, .034, .13), "gold", mx_rot=R3, bev=.02, seg=2)
    z.ball(m, _P(mx, 0, ky - .022, bz), .05, "gold", seg=18)
    # the collar, the shank, the socket
    sh = [(0, 0), (.062, 0), (.07, .014), (.058, .028), (.07, .042), (.058, .056), (.066, .07), (.05, .085),
          (.048, .15), (.058, .158), (.058, .175), (.048, .183), (.048, .2), (0, .2)]
    z.lathe(m, sh, "gold", mx @ Matrix.Translation((0, ky, bz - .07)) @ Matrix.Rotation(math.pi, 4, "X"), seg=20)
    z.obox(m, _P(mx, 0, ky, bz - .32), (.115, .115, .11), "gold", mx_rot=R3, bev=.018, seg=2)
    z.obox(m, _P(mx, 0, ky, bz - .374), (.05, .05, .006), "iron", mx_rot=R3, bev=.002, seg=1)


def _rrect(w, d, rad, n=4):
    """A rounded rectangle outline (w x d, corner radius rad)."""
    pts = []
    for cx, cy, a0 in ((w / 2 - rad, d / 2 - rad, 0), (-w / 2 + rad, d / 2 - rad, 90), (-w / 2 + rad, -d / 2 + rad, 180),
                       (w / 2 - rad, -d / 2 + rad, 270)):
        for i in range(n + 1):
            a = math.radians(a0 + 90 * i / n)
            pts.append((cx + rad * math.cos(a), cy + rad * math.sin(a)))
    return pts


def clock(m, mx, s=1.0):
    """A11's mantel clock, measured off the sheet (the cornice 440 px = 0.62 m): block feet, a stepped base, cream
    stone pedestals under four gold columns, the oak case, a cornice with the arch rising over the dial, the white
    enamel dial nearly filling the front (gold bezel, twelve gold balls, spade and arrow hands), two gold bosses low
    on the front, the swelling slate roof in four courses, a gold plate and the urn finial."""
    u = .62 / 440 * s
    R3 = U3(mx)
    B = lambda cx, cy, cz, sx, sy, sz, slot, bev=6: z.obox(m, _P(mx, cx * u, cy * u, cz * u), (sx * u, sy * u, sz * u),
                                                            slot, mx_rot=R3, bev=bev * u, seg=2)
    D = 250                                     # the case's depth in px
    for x in (-185, 185):
        for y in (-95, 95):
            B(x, y, 25, 70, 70, 50, "wood", 8)
    B(0, 0, 80, 450, D + 40, 60, "wood", 10)
    B(0, 0, 120, 400, D + 10, 20, "wood", 5)
    # the case
    B(0, 5, 265, 330, D - 20, 270, "wood", 8)
    # pedestals and columns, front and back
    for x in (-180, 180):
        for y in (-110, 90):
            B(x, y, 157, 62, 62, 54, "stone", 6)
            col = [(0, 0), (26, 0), (26, 8), (20, 14), (24, 22), (17, 30), (16, 170), (24, 178), (20, 186), (26, 194),
                   (28, 205), (0, 205)]
            z.lathe(m, [(a * u, b * u) for a, b in col], "gold", mx @ Matrix.Translation((x * u, y * u, 184 * u)),
                    seg=18)
    # the cornice: side blocks over the columns, the front band, the top board
    for x in (-180, 180):
        B(x, -10, 410, 92, D + 30, 40, "wood", 8)
        B(x, -10, 395, 98, D + 36, 10, "gold", 3)
    B(0, 30, 432, 440, D - 30, 16, "wood", 6)       # the top board behind the arch
    # the arch over the dial: a half ring of oak with gold edges, rising off the cornice
    dc = 262                                    # the dial's centre height (px)
    # (the sheet's arch: a circle through the cornice blocks' inner tops and its crown, centred 52 px over the dial)
    ac = dc + 52
    arch = [(158 * math.cos(math.radians(a)), 158 * math.sin(math.radians(a))) for a in range(24, 157, 6)] + \
           [(104 * math.cos(math.radians(a)), 104 * math.sin(math.radians(a))) for a in range(156, 23, -6)]
    am = mx @ Matrix.Translation((0, -112 * u, ac * u)) @ Matrix.Rotation(math.pi / 2, 4, "X")
    z.prism(m, [(a * u, b * u) for a, b in arch], -14 * u, 14 * u, "gold", am, bev=8 * u, seg=2)   # gilt, as drawn
    for rr in (158, 104):
        pipe(m, mx, [(rr * u * math.cos(math.radians(a)), -127 * u, (ac + rr * math.sin(math.radians(a))) * u)
                     for a in range(24, 157, 6)], 8 * u, 8 * u, "gold", seg=8)
    # the dial
    c = _P(mx, 0, -122 * u, dc * u)
    nrm = _N(mx, (0, -1, 0))
    z.lathe(m, [(0, 0), (130 * u, 0), (130 * u, 6 * u), (0, 6 * u)], "enamel", z.frame(c, nrm), seg=48)
    z.torus(m, c + nrm * 6 * u, nrm, 136 * u, 11 * u, "gold", seg=48, rseg=8)
    for i in range(12):
        a = math.tau * i / 12
        z.ball(m, c + nrm * 8 * u + _N(mx, (math.cos(a), 0, math.sin(a))) * 106 * u, 9 * u, "gold", seg=10)
    for ang, L, tip in ((math.radians(150), 70, 16), (math.radians(40), 108, 14)):
        d = _N(mx, (math.cos(ang), 0, math.sin(ang)))
        z.cyl(m, c + nrm * 12 * u, c + nrm * 12 * u + d * (L - tip) * u, 4.5 * u, "gold", seg=6)
        # the tip: a flat diamond (spade / arrow)
        side = _N(mx, (-math.sin(ang), 0, math.cos(ang)))
        p0 = c + nrm * 12 * u + d * (L - tip * 1.6) * u
        bm = bmesh.new()
        q = [p0, p0 + d * tip * .8 * u + side * tip * .5 * u, p0 + d * tip * 1.6 * u, p0 + d * tip * .8 * u - side * tip * .5 * u]
        f0 = [bm.verts.new(v + nrm * 2 * u) for v in q]
        f1 = [bm.verts.new(v - nrm * 2 * u) for v in q]
        bm.faces.new(f0)
        bm.faces.new(list(reversed(f1)))
        for i in range(4):
            j = (i + 1) % 4
            bm.faces.new((f1[i], f1[j], f0[j], f0[i]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        m.append(bm, "gold", "planar")
    z.lathe(m, [(0, 0), (16 * u, 0), (16 * u, 6 * u), (9 * u, 12 * u), (0, 13 * u)], "gold", z.frame(c + nrm * 10 * u, nrm),
            seg=16)
    for x in (-128, 128):
        z.dome(m, _P(mx, x * u, -120 * u, 150 * u), nrm, 11 * u, 7 * u, "gold", seg=10)
    # the roof: four courses of slate, each swelling out at its foot (a scale row), up to a gold plate
    rows = [(.9, 440), (.76, 480), (.6, 515), (.42, 543), (.26, 563)]
    bm = bmesh.new()
    rings = []
    for f, h in rows:
        rings.append([bm.verts.new(_P(mx, x * u, y * u - 10 * u, h * u)) for x, y in _rrect(440 * f, (D + 30) * f, 30 * f)])
    # each course: from just over the last one's top, out, then up and in to the next
    allr = [rings[0]]
    for i in range(1, len(rings)):
        f0, h0 = rows[i - 1]
        f1, h1 = rows[i]
        mid = [bm.verts.new(_P(mx, x * u, y * u - 10 * u, (h0 + 4) * u)) for x, y in
               _rrect(440 * (f0 - .04), (D + 30) * (f0 - .04), 30 * f0)]
        allr += [mid, rings[i]]
    for r0, r1 in zip(allr, allr[1:]):
        n = len(r0)
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((r0[i], r0[j], r1[j], r1[i]))
    bm.faces.new(allr[-1])
    bm.faces.new(list(reversed(allr[0])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    m.append(bm, "slate", "planar")
    B(0, -10, 569, 130, 95, 14, "gold", 4)
    fin = [(0, 0), (45, 0), (45, 12), (30, 20), (28, 30), (42, 50), (45, 65), (35, 85), (18, 95), (15, 105), (25, 112),
           (12, 125), (6, 150), (0, 168)]
    z.lathe(m, [(a * u, b * u) for a, b in fin], "gold", mx @ Matrix.Translation((0, -10 * u, 576 * u)), seg=18)


# ------------------------------------------------------------------ where they go

def place(col):
    """The props in the machine room - on the benches' free left halves (ct_z2_machine.bench keeps its own gears and coil
    on the right half, the vise front left), the key over bench 1 - and on the oil store's roof."""
    face_west = Matrix.Rotation(-math.pi / 2, 4, "Z")
    top = R.MachineY + 1.0
    m = z.Mesh()
    b1 = Matrix.Translation((R.X1 - .55, 22.6, top)) @ face_west
    clock(m, b1 @ Matrix.Translation((-.6, .2, 0)), 1.0)
    b2 = Matrix.Translation((R.X1 - .55, 49.6, top)) @ face_west
    toolbox(m, b2 @ Matrix.Translation((-.6, .15, 0)))
    oil_can(m, b2 @ Matrix.Translation((-.05, -.25, 0)) @ Matrix.Rotation(-.5, 4, "Z"))
    b3 = Matrix.Translation((9.4, R.Z1 - .6, top))
    spring(m, b3 @ Matrix.Translation((-.6, .2, 0)))
    # the gear pile on the floor at bench 1's north end, against the wall
    gear_pile(m, Matrix.Translation((R.X1 - .5, 24.15, R.MachineY)) @ face_west, .9)
    # the key on its plaque on the east wall over bench 1 (the wall's face x 16)
    key(m, Matrix.Translation((R.X1, 22.0, top + 1.3)) @ face_west)
    machine = m.obj("Z2 clockmakers' props", col)
    # the oil store's roof (13.5): the oil shelf against the south edge, oilers by the casks; the way from the ladders
    # to the loft stair (x -14.6 .. -10, y 51 .. 54) left clear
    m = z.Mesh()
    oil_shelf(m, Matrix.Translation((-13.2, R.StoreZ0 + .4, R.LoftY)) @ Matrix.Rotation(math.pi, 4, "Z"))
    for (x, y, s) in ((-12.2, 47.2, 1.0), (-12.0, 47.6, .8)):
        oil_can(m, Matrix.Translation((x, y, R.LoftY)) @ Matrix.Rotation(.6, 4, "Z"), s)
    roof = m.obj("Z2 oil store props", col)
    return [machine, roof]


# name, builder, sheet cell, camera target, distance, pitch, yaw (each camera set to the sheet's view of the piece)
PIECES = [("oil_can", lambda m, mx: oil_can(m, mx), "A11_oil_can", (.05, 0, .23), 1.25, 10, 8),
          ("oil_shelf", lambda m, mx: oil_shelf(m, mx), "A11_oil_shelf", (0, 0, .7), 2.9, 11, 20),
          ("toolbox", lambda m, mx: toolbox(m, mx), "A11_toolbox", (0, .1, .4), 2.5, 50, 8),
          ("gear_pile", lambda m, mx: gear_pile(m, mx), "A11_gear_pile", (0, 0, .28), 1.75, 12, 4),
          ("spring", lambda m, mx: spring(m, mx), "A11_spring", (.02, 0, .04), 1.35, 34, 0),
          ("key", lambda m, mx: key(m, mx @ Matrix.Translation((0, .1, .6))), "A11_key", (0, 0, .4), 1.4, 12, 14),
          ("clock", lambda m, mx: clock(m, mx), "A11_clock", (0, 0, .5), 2.3, 9, 10)]
ONLY = [a for a in sys.argv[sys.argv.index("--") + 1:]] if "--" in sys.argv else []   # e.g. -- oil_can: that one only


def _pieces():
    return [(i, p) for i, p in enumerate(PIECES) if not ONLY or p[0] in ONLY]


def samples():
    objs = []
    for i, (name, fn, ref, tgt, dist, pitch, yaw) in _pieces():
        col = z.collection("sample " + name)
        m = z.Mesh()
        fn(m, Matrix.Translation((400 + 5 * i, 0, 0)))
        objs.append(m.obj("Z2 sample " + name, col))
    return objs


def stills():
    k.preview_materials()
    for i, (name, fn, ref, tgt, dist, pitch, yaw) in _pieces():
        z.only("sample " + name)
        png = os.path.join(z.OUT, "props_%s.png" % name)
        z.still(png, Vector(tgt) + Vector((400 + 5 * i, 0, 0)), yaw, pitch, dist * 1.3, size=(900, 900))
        z.compare(os.path.join(z.REF, ref + ".png"), png, os.path.join(z.OUT, "props_%s_compare.png" % name))
    z.show_all()


if __name__ == "__main__":
    z.clear_scene()
    objs = samples()
    for o in objs:
        print("   ", o.name, k.tris([o]))
    stills()
    if ONLY:
        sys.exit(0)
    for c in list(bpy.data.collections):
        if c.name.startswith("Z2 sample"):
            for o in list(c.objects):
                bpy.data.objects.remove(o, do_unlink=True)
            bpy.data.collections.remove(c)
    placed = place(z.collection("props"))
    z.report(placed, "props placed")
    z.save("ct_z2_props.blend")

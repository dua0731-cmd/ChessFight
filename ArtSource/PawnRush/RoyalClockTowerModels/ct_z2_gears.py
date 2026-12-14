"""Royal clock tower Z2 (ct-lower, R1098): the clockwork's decoration (A05) - the going train behind the escapement's
frame (RoyalClockTowerBuilder.MachineRoom: the escape wheel, the centre wheel, the striking wheel) and A05's other two
pieces beside them.

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python ct_z2_gears.py

Each piece is built in its own frame - the wheel's face towards -y (the sheet's front), standing on z = 0 - and placed by a
matrix (the machine room turns them to face west: their axles along the builder's x):
  - centre_wheel: A05's big wheel with six swept spokes, a toothed rim, its oak frame (two posts on a base rail, gold
    bosses, brass bearing caps and a brass bar across the hub);
  - escapement: A05's tall oak frame with an arched head, the anchor (its pallets) hung from a pin under the head, the
    escape wheel (pointed teeth, four spokes) under it;
  - strike_cluster: A05's frame of meshing wheels - a big wheel, two small, a fly star over the frame;
  - striking_wheel: A05's pinned wheel (eight spokes, the pins round its rim) and the hammer lever over it;
  - spring_barrel: A05's cast brass stand, the barrel with its toothed rim and the spring's coils on its open face.
All wheels are pictures (the builder's rings have no collider); the frame posts the builder makes solid are in
ct_z2_machine.py.
Writes ct_z2_gears.blend, stills/z2/gears_*.png.
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ct_kit as k   # noqa: E402
import ct_z2_common as z   # noqa: E402
import bpy   # noqa: E402
from mathutils import Matrix, Vector   # noqa: E402

FRONT = Vector((0, -1, 0))   # a wheel's face in its own frame


def _P(mx, x, y, zz):
    return mx @ Vector((x, y, zz))


def _N(mx, v):
    return (mx.to_3x3() @ Vector(v)).normalized()


def post(m, mx, x, y, z0, z1, w=.2, d=.22, cap=True):
    """An oak post (A05's frame) in the piece's frame, gold bosses at its ends."""
    c = _P(mx, x, y, (z0 + z1) / 2)
    z.obox(m, c, (w, d, z1 - z0), "wood", mx_rot=mx.to_3x3().to_4x4(), bev=.035, seg=2, grain=_N(mx, (0, 0, 1)))
    if cap:
        for zz in (z0 + .14, z1 - .14):
            z.dome(m, _P(mx, x, y - d / 2, zz), _N(mx, FRONT), .05, .03, "gold", seg=10)


def rail(m, mx, x0, x1, y, zc, h=.2, d=.26, slot="wood"):
    c = _P(mx, (x0 + x1) / 2, y, zc)
    z.obox(m, c, (x1 - x0, d, h), slot, mx_rot=mx.to_3x3().to_4x4(), bev=.035, seg=2, grain=_N(mx, (1, 0, 0)))


def foot(m, mx, x, y, w=.32, d=.34, h=.2):
    c = _P(mx, x, y, h / 2)
    z.obox(m, c, (w, d, h), "wood", mx_rot=mx.to_3x3().to_4x4(), bev=.04, seg=2)
    z.dome(m, _P(mx, x, y - d / 2, h / 2), _N(mx, FRONT), .05, .03, "gold", seg=10)


def axle(m, mx, x, y0, y1, zc, r=.06):
    z.cyl(m, _P(mx, x, y0, zc), _P(mx, x, y1, zc), r, "brass", seg=14)
    for yy in (y0, y1):
        z.lathe(m, [(0, 0), (r * 1.9, 0), (r * 1.9, .05), (r * 1.2, .09), (0, .1)], "brass",
                z.frame(_P(mx, x, yy, zc), _N(mx, (0, -1 if yy < (y0 + y1) / 2 else 1, 0))), seg=14)


def centre_wheel(m, mx, r=1.0):
    """A05 cell 1. r: the wheel's tip radius (the frame scales with it)."""
    hub = r + .22
    W = Vector((0, 0, 0))
    z.gear(m, _P(mx, 0, 0, hub), _N(mx, FRONT), r, max(24, int(r * 40)), .14 * r + .04, "brass", rim=.15 * r,
           hub=.22 * r, spokes=6, spoke_w=.11 * r, curved=1.0, tooth_h=.1 * r + .02)
    axle(m, mx, 0, -.12 * r - .1, .12 * r + .1, hub, r=.05 * r + .02)
    # the frame: posts at +-0.95 r on a base rail, a brass bar across the hub on the front, bearing caps on the posts
    for s in (-1, 1):
        post(m, mx, s * .95 * r, .16 * r, .15 * r, hub + .1 * r, w=.18 * r + .04, d=.2 * r + .04)
        foot(m, mx, s * .95 * r, .16 * r, w=.3 * r + .05, d=.34 * r + .05, h=.18 * r)
        z.lathe(m, [(0, 0), (.1 * r, 0), (.1 * r, .06 * r), (.06 * r, .1 * r), (0, .11 * r)], "brass",
                z.frame(_P(mx, s * .95 * r, .16 * r - .12 * r - .02, hub), _N(mx, FRONT)), seg=16)
    rail(m, mx, -.95 * r, .95 * r, .16 * r, .1 * r, h=.18 * r, d=.24 * r + .04)
    z.cyl(m, _P(mx, -.95 * r, .16 * r, hub), _P(mx, .95 * r, .16 * r, hub), .035 * r + .01, "brass", seg=10)


def escapement(m, mx, h=2.0, r=.45, w=None):
    """A05 cell 2: the tall frame (w ~ 0.62 h), the anchor, the escape wheel (radius r) low in it. The anchor's pallets
    reach the wheel's teeth 40 degrees either side of its top, whatever the wheel's size."""
    w = .62 * h if w is None else w
    kk = max(1.0, (r / .45) ** .6)
    for s in (-1, 1):
        post(m, mx, s * w / 2, 0, .1, h - .05, w=.2 * kk, d=.2 * kk)
        foot(m, mx, s * w / 2, 0, w=.3 * kk, d=.3 * kk, h=.14)
    rail(m, mx, -w / 2, w / 2, 0, .14, h=.16, d=.2)
    # the arched head: a rail bent up in the middle
    import bmesh
    pts = []
    for i in range(13):
        t = i / 12
        x = -w / 2 - .06 + (w + .12) * t
        zz = h - .1 + .12 * math.sin(math.pi * t)
        pts.append((x, zz))
    outline = [(x, zz) for x, zz in pts] + [(x, zz - .14) for x, zz in reversed(pts)]
    to_w = mx @ Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
    z.prism(m, outline, -.09, .09, "wood", to_w, bev=.03, seg=2, grain=(1, 0, 0))
    for s in (-1, 1):
        z.dome(m, _P(mx, s * w / 2, -.09, h - .14), _N(mx, FRONT), .045, .03, "gold", seg=10)
    # the anchor: a hub on a pin under the head, a crutch up, the arch of its arms, the pallets down to the teeth
    wz = .12 + .12 + r
    rt = r * 1.08 + .05
    tipx, tipz = rt * math.sin(math.radians(40)), wz + rt * math.cos(math.radians(40))
    claw = .3 * r
    ra = tipx / math.cos(math.radians(30))
    ac = tipz + claw - ra * .5
    pz = min(h - .3 * kk, ac + ra + .2 * kk)
    z.cyl(m, _P(mx, 0, -.12 * kk, pz), _P(mx, 0, .1 * kk, pz), .05 * kk, "brass", seg=12)
    z.lathe(m, [(0, 0), (.12 * kk, 0), (.12 * kk, .06 * kk), (.08 * kk, .1 * kk), (0, .1 * kk)], "brass",
            z.frame(_P(mx, 0, -.12 * kk, pz), _N(mx, FRONT)), seg=16)
    z.bar(m, mx, (0, -.06 * kk, pz), (0, -.06 * kk, min(h - .15, pz + .3 * kk)), .07 * kk, .05 * kk, "brass", bev=.012)
    pts = [(ra * math.cos(math.radians(a_)), ac + ra * math.sin(math.radians(a_))) for a_ in range(150, 25, -12)]
    for (x0, z0), (x1, z1) in zip(pts, pts[1:]):
        z.bar(m, mx, (x0, -.05 * kk, z0), (x1, -.05 * kk, z1), .1 * kk, .07 * kk, "brass", bev=.012 * kk)
    z.bar(m, mx, (0, -.05 * kk, pz), (0, -.05 * kk, ac + ra), .08 * kk, .07 * kk, "brass", bev=.012 * kk)
    for x0, z0 in (pts[0], pts[-1]):
        z.bar(m, mx, (x0, -.05 * kk, z0 + .02), (math.copysign(tipx, x0), -.05 * kk, tipz), .12 * kk, .07 * kk, "brass",
              bev=.015 * kk)
    # the escape wheel: pointed teeth, four spokes, on a bar between the posts
    z.gear(m, _P(mx, 0, 0, wz), _N(mx, FRONT), r, 20, .09 * kk, "brass", rim=.08 * kk, hub=.1 * kk, spokes=4,
           spoke_w=.07 * kk, tooth_h=.12 * kk)
    z.cyl(m, _P(mx, -w / 2, 0, wz), _P(mx, w / 2, 0, wz), .03, "brass", seg=10)
    for s in (-1, 1):
        z.lathe(m, [(0, 0), (.07, 0), (.07, .05), (0, .06)], "brass", z.frame(_P(mx, s * (w / 2 - .02), -.07, wz),
                                                                             _N(mx, FRONT)), seg=12)
    z.ball(m, _P(mx, 0, -.08, wz), .07, "brass", seg=12)


def strike_cluster(m, mx, h=2.0):
    """A05 cell 3: a frame w ~ 0.68 h with a big wheel low, two small above, a fly star over the frame's corner."""
    w = .68 * h
    for s in (-1, 1):
        post(m, mx, s * w / 2, 0, .1, h - .05, w=.2, d=.2)
        foot(m, mx, s * w / 2, 0, w=.3, d=.3, h=.14)
    rail(m, mx, -w / 2, w / 2, 0, .14, h=.16, d=.2)
    rail(m, mx, -w / 2 - .05, w / 2 + .05, 0, h - .08, h=.16, d=.22)
    big = (-.02 * h, .22 + .24 * h, .26 * h)
    small1 = (-.19 * h, .22 + .6 * h, .13 * h)
    small2 = (.1 * h, .22 + .62 * h, .17 * h)
    for (x, zz, r), n in ((big, 22), (small1, 14), (small2, 18)):
        z.gear(m, _P(mx, x, -.04, zz), _N(mx, FRONT), r, n, .09, "brass", rim=.06, hub=.07, spokes=4 if r < .3 else 5,
               spoke_w=.06, tooth_h=.06)
        z.ball(m, _P(mx, x, -.08, zz), .05, "brass", seg=10)
    # bars to the posts behind the wheels
    for zz in (big[1], small2[1]):
        z.cyl(m, _P(mx, -w / 2, .06, zz), _P(mx, w / 2, .06, zz), .03, "brass", seg=10)
    # the fly star over the right post
    fx, fz = w / 2 - .05, h + .06
    z.lathe(m, [(0, -.04), (.08, -.04), (.08, .04), (0, .04)], "brass", z.frame(_P(mx, fx, -.02, fz), _N(mx, FRONT)), seg=14)
    for i in range(10):
        a = math.tau * i / 10
        z.obox(m, _P(mx, fx + .14 * math.cos(a), -.02, fz + .14 * math.sin(a)), (.16, .03, .05), "brass",
               mx_rot=mx.to_3x3().to_4x4() @ Matrix.Rotation(-a, 4, "Y"), bev=.01, seg=1)
        z.ball(m, _P(mx, fx + .23 * math.cos(a), -.02, fz + .23 * math.sin(a)), .025, "brass", seg=8)


def striking_wheel(m, mx, r=.8):
    """A05 cell 4: the pinned wheel in its frame and the lever over it."""
    hub = .12 + r + .12
    w = 2.35 * r
    for s in (-1, 1):
        post(m, mx, s * w / 2, .05, .1, hub + .25 if s < 0 else hub + .9 * r, w=.18, d=.2)
        foot(m, mx, s * w / 2, .05, w=.26, d=.28, h=.14)
    rail(m, mx, -w / 2, w / 2, .05, .1, h=.14, d=.22)
    z.gear(m, _P(mx, 0, 0, hub), _N(mx, FRONT), r, 0, .1 * max(1, r / .8), "brass", rim=.12 * max(1, r / .8) ** .7,
           hub=.14 * max(1, r / .8) ** .7, spokes=8, spoke_w=.07 * max(1, r / .8) ** .7)
    # the pins round the rim
    for i in range(12):
        a = math.tau * (i + .5) / 12
        p = _P(mx, (r + .02) * math.cos(a), 0, hub + (r + .02) * math.sin(a))
        q = _P(mx, (r + .14) * math.cos(a), 0, hub + (r + .14) * math.sin(a))
        z.cyl(m, p, q, .035, "brass", seg=8)
        z.ball(m, q, .045, "brass", seg=8)
    z.ball(m, _P(mx, 0, -.08, hub), .09, "brass", seg=12)
    z.cyl(m, _P(mx, 0, -.06, hub), _P(mx, 0, .1, hub), .05, "brass", seg=10)
    # the lever: from the right post's top to a pivot over the left of the wheel
    p0, p1 = (w / 2, -.12, hub + .9 * r), (-.25 * r, -.12, hub + .45 * r)
    z.bar(m, mx, p0, p1, .14, .1, "brass", bev=.03)
    for p in (p0, p1):
        z.lathe(m, [(0, 0), (.1, 0), (.1, .06), (0, .08)], "brass", z.frame(_P(mx, p[0], -.17, p[2]), _N(mx, FRONT)), seg=14)


def spring_barrel(m, mx, r=.75):
    """A05 cell 5: the cast stand (two A-legs on a base), the barrel (a drum turned round the axle, teeth on its back
    rim) with the spring's coils on its open front."""
    cz = .2 + r + .15
    depth = .55 * r
    # the base
    z.obox(m, _P(mx, 0, 0, .08), (2.4 * r, .9 * r, .16), "brass", mx_rot=mx.to_3x3().to_4x4(), bev=.04, seg=2)
    for s in (-1, 1):
        z.dome(m, _P(mx, s * 1.05 * r, -.45 * r, .08), _N(mx, FRONT), .045, .03, "gold", seg=8)
        # an A-leg: a tapered upright from the base to the axle
        lp = [(s * 1.0 * r - .14, .16), (s * 1.0 * r + .14, .16), (s * 1.05 * r + .06, cz + .12), (s * 1.05 * r - .06, cz + .12)]
        to_w = mx @ Matrix.Translation((0, .1 * r, 0)) @ Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
        z.prism(m, lp, -.1, .1, "brass", to_w, bev=.02, seg=2)
        z.lathe(m, [(0, 0), (.1, 0), (.1, .08), (0, .1)], "brass",
                z.frame(_P(mx, s * 1.05 * r, .1 * r + .1 * s * 0, cz), _N(mx, (s, 0, 0))), seg=14)
    # the barrel: a turned drum along the frame's y (its open face to the front), teeth on its back rim
    fr = z.frame(_P(mx, 0, depth / 2, cz), _N(mx, FRONT))
    z.lathe(m, [(r - .08, -depth / 2 + .04), (r, -depth / 2 + .04), (r, depth / 2), (r - .06, depth / 2),
                (r - .06, -depth / 2 + .1), (0, -depth / 2 + .1)], "brass", fr, seg=40)
    z.gear(m, _P(mx, 0, depth - .02, cz), _N(mx, FRONT), r + .06, 36, .07, "brass", rim=.06, hub=0, spokes=0, tooth_h=.06,
           boss=False)
    # the spring: an Archimedean spiral of a brass strip on the barrel's floor
    turns, r0, r1 = 6, .12, r - .1
    N = turns * 24
    prev = None
    for i in range(N + 1):
        t = i / N
        a = turns * math.tau * t
        rr = r0 + (r1 - r0) * t
        p = _P(mx, rr * math.cos(a), depth * .25, cz + rr * math.sin(a))
        if prev is not None:
            d = p - prev
            li = mx.inverted()
            z.bar(m, mx, li @ prev, li @ p, .022, depth * .5, "brass", bev=0)
        prev = p
    # the arbor through the middle
    z.cyl(m, _P(mx, 0, -.25, cz), _P(mx, 0, depth, cz), .09, "brass", seg=14)
    z.lathe(m, [(0, 0), (.14, 0), (.14, .08), (.09, .14), (0, .15)], "brass", z.frame(_P(mx, 0, -.25, cz), _N(mx, FRONT)),
            seg=16)


# ------------------------------------------------------------------ samples and stills

PIECES = [("centre_wheel", lambda m, mx: centre_wheel(m, mx, 1.0), "A05_centre_wheel", (0, 0, 1.2), 4.6),
          ("escapement", lambda m, mx: escapement(m, mx, 2.0), "A05_escapement", (0, 0, 1.05), 4.3),
          ("strike_cluster", lambda m, mx: strike_cluster(m, mx, 2.0), "A05_strike_cluster", (0, 0, 1.15), 4.6),
          ("striking_wheel", lambda m, mx: striking_wheel(m, mx, .8), "A05_striking_wheel", (0, 0, 1.15), 4.6),
          ("spring_barrel", lambda m, mx: spring_barrel(m, mx, .75), "A05_spring_barrel", (0, .2, .95), 4.4)]


def samples():
    objs = []
    for i, (name, fn, ref, tgt, dist) in enumerate(PIECES):
        col = z.collection("sample " + name)
        m = z.Mesh()
        fn(m, Matrix.Translation((200 + 10 * i, 0, 0)))
        objs.append(m.obj("Z2 sample " + name, col))
    return objs


def stills():
    k.preview_materials()
    for i, (name, fn, ref, tgt, dist) in enumerate(PIECES):
        z.only("sample " + name)
        png = os.path.join(z.OUT, "gears_%s.png" % name)
        t = Vector(tgt) + Vector((200 + 10 * i, 0, 0))
        z.still(png, t, 22, 10, dist * 1.25, size=(900, 1000))
        z.compare(os.path.join(z.REF, ref + ".png"), png, os.path.join(z.OUT, "gears_%s_compare.png" % name))
    z.show_all()


if __name__ == "__main__":
    z.clear_scene()
    objs = samples()
    for o in objs:
        print("   ", o.name, k.tris([o]))
    stills()
    z.save("ct_z2_gears.blend")

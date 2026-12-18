"""Royal clock tower Z2 (ct-lower, R1098): the pendulum ① and the drums' weights (RoyalClockTowerBuilder.Devices
Pendulum / Drums, RoyalClockTowerTimes), A03 - the lens after the user's own picture AssetRefs/ref3_pendulum_lens.png.

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python ct_z2_pendulum.py

  - "Z2 pendulum suspension" (still): A03's hanging beam over the clockmakers' floor's slot - the builder's picture
    3.4 x 0.3 x 0.5 at y 8.1..8.4 - an oak beam with end blocks and gold bosses on two stone stools standing on the floor
    either side of the slot (x +-1.5), A03's brass saddle round its middle with the two cheeks down to the pivot pin;
  - "Z2 pendulum" (TowerPendulum: its origin the pivot (0, 8, 36), turned about Unity z = Blender y, +- 45 degrees):
    the knuckle on the pin, A03's spring, the rod (0.18 across, collars) down to the lens;
  - "Z2 pendulum lens" (its child; the builder's lens, origin at its middle (0, 1.6, 36), a disc 3.6 across and 0.5 thick
    facing north): the user's lens - a heavy rounded gold bezel, the clear glass bulging both ways (slot lens), a collar
    where the rod meets it, a little gold drop under it (kept inside 8.3 m of the pivot: the causeways' edges clear);
  - "Z2 weight 1..3" (WindingDrum's weights, origin the builder's (-7.5, 2.4, drum middle), lifted 1.5 m by the clock):
    A03's weight - a brass cylinder with domed ends, bands and an eye - on a short chain from the rope (Rope) up to the
    drum.
Writes ct_z2_pendulum.blend, stills/z2/pendulum_*.png.
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ct_kit as k   # noqa: E402
import ct_z2_common as z   # noqa: E402
import ct_z2_ref as R   # noqa: E402
import bpy   # noqa: E402
from mathutils import Matrix, Vector   # noqa: E402

PIVOT = z.U(R.PivotX, R.PivotY, R.PivotZ)          # Blender (0, 36, 8)
LENS_R = R.BobR                                      # 1.8
GLASS_R = 1.42
HALF_T = R.BobT * .5                                 # 0.25


def suspension(m, c):
    """In world coords round the pivot c."""
    cx, cy, cz = c
    y0, y1 = cy - .25, cy + .25
    zb0, zb1 = cz + .1, cz + .42
    # the beam, its end blocks, bosses
    z.box(m, cx - 1.7, cx + 1.7, y0 + .03, y1 - .03, zb0, zb1, "wood", bev=.04, grain=(1, 0, 0))
    for s in (-1, 1):
        z.box(m, cx + s * 1.7 - .28, cx + s * 1.7 + .28, y0 - .04, y1 + .04, zb0 - .05, zb1 + .05, "wood", bev=.06, seg=2,
              grain=(0, 0, 1))
        for yy in (y0 - .04, y1 + .04):
            z.dome(m, (cx + s * 1.62, yy, (zb0 + zb1) / 2), (0, 1 if yy > cy else -1, 0), .055, .035, "gold", seg=10)
        # the stools on the floor (7.5) beside the slot (|x| > 1.2)
        z.box(m, cx + s * 1.55 - .22, cx + s * 1.55 + .22, y0 + .02, y1 - .02, R.MachineY, zb0 - .05, "stone", bev=.05,
              seg=2, uv="stone")
        z.box(m, cx + s * 1.55 - .28, cx + s * 1.55 + .28, y0 - .03, y1 + .03, R.MachineY, R.MachineY + .1, "stone",
              bev=.03, uv="stone")
    # the saddle (A03): a hood over the beam - two plates with round tops, one each face, joined by a half-round strap
    # over the beam's top - a big domed boss and rivets on each plate, a foot plate under the beam
    zc = zb1 - .08
    rr = .36
    plate = [(-rr, cz - .16), (rr, cz - .16)] + [(rr * math.cos(a), zc + rr * math.sin(a)) for a in
                                                (math.pi * i / 12 for i in range(13))]
    plate = [(x + cx, zz) for x, zz in plate]
    for yy, s_ in ((y0 - .09, -1), (y1 + .03, 1)):
        # outline (x, z) -> world (x, yy + extrusion, z)
        z.prism(m, plate, 0, .06, "brass", Matrix(((1, 0, 0, 0), (0, 0, 1, yy), (0, 1, 0, 0), (0, 0, 0, 1))), bev=.02, seg=2)
        f = y1 + .09 if s_ > 0 else y0 - .09
        z.dome(m, (cx, f, zc), (0, s_, 0), .14, .1, "brass", seg=16)
        for sx, zz in ((-.24, cz - .07), (.24, cz - .07), (-.24, zc + .1), (.24, zc + .1)):
            z.dome(m, (cx + sx, f, zz), (0, s_, 0), .035, .025, "gold", seg=8)
    z.lathe(m, [(rr - .06, y0 - .06), (rr, y0 - .06), (rr, y1 + .06), (rr - .06, y1 + .06), (rr - .06, y0 - .06)], "brass",
            Matrix.Translation((cx, 0, zc)) @ Matrix.Rotation(-math.pi / 2, 4, "X"), seg=24, angle=180.0, start=180.0)
    z.box(m, cx - .42, cx + .42, y0 - .14, y1 + .14, cz - .2, cz - .14, "brass", bev=.02)
    for sx in (-.34, .34):
        for yy in (y0 - .1, y1 + .1):
            z.dome(m, (cx + sx, yy, cz - .14), (0, 0, 1), .03, .02, "gold", seg=8)
    # the pin through the cheeks
    z.cyl(m, (cx, y0 - .14, cz), (cx, y1 + .14, cz), .055, "brass", seg=14)
    for yy in (y0 - .14, y1 + .14):
        z.ball(m, (cx, yy, cz), .07, "brass", seg=12)


def swinging(m):
    """In the pivot's frame (origin = pivot): knuckle, spring, rod, collars down to the lens's top (-Rod + LENS_R)."""
    z.cyl(m, (0, -.17, 0), (0, .17, 0), .12, "brass", seg=20, bev=.02)          # the knuckle round the pin
    z.box(m, -.08, .08, -.1, .1, -.32, -.05, "brass", bev=.025)
    # A03's spring: a helix of brass from -0.32 down to -0.9
    import bmesh
    turns, r, wire, za, zb = 6, .15, .035, -.34, -.9
    pts = [Vector((r * math.cos(t), r * math.sin(t), za + (zb - za) * t / (turns * math.tau)))
           for t in (turns * math.tau * i / (turns * 16) for i in range(turns * 16 + 1))]
    for p0, p1 in zip(pts, pts[1:]):
        z.cyl(m, p0, p1 + (p1 - p0) * .15, wire, "brass", seg=6, caps=False)
    for zz in (za, zb):
        z.tube(m, (0, 0, zz - .04), (0, 0, zz + .04), .05, .19, "brass", seg=20)
    # the rod
    top_lens = -R.Rod + LENS_R
    z.cyl(m, (0, 0, -.9), (0, 0, top_lens + .1), .09, "brass", seg=16)
    for zz in (-1.05, top_lens + .55):
        z.lathe(m, [(.09, -.08), (.15, -.05), (.15, .05), (.09, .08)], "gold", Matrix.Translation((0, 0, zz)), seg=18)


def lens(m):
    """The lens in its own frame (origin = the lens's middle; its face towards +-y)."""
    # the bezel: a rounded ring section turned round y; r 1.42..1.8, y +-0.25 (A03 / ref3: thick gold with an inner lip)
    prof = [(GLASS_R - .02, -.17), (GLASS_R + .06, -.23), (GLASS_R + .2, -.25), (LENS_R - .1, -.25), (LENS_R - .02, -.2),
            (LENS_R, -.1), (LENS_R, .1), (LENS_R - .02, .2), (LENS_R - .1, .25), (GLASS_R + .2, .25), (GLASS_R + .06, .23),
            (GLASS_R - .02, .17), (GLASS_R - .02, -.17)]
    face_y = Matrix.Rotation(-math.pi / 2, 4, "X")     # local z (lathe axis) -> +y
    z.lathe(m, prof, "gold", face_y, seg=64)
    # a raised bead on each face of the bezel
    for s in (-1, 1):
        z.torus(m, (0, s * .25, 0), (0, 1, 0), (GLASS_R + LENS_R) / 2 + .03, .035, "gold", seg=64, rseg=8)
    # the glass: a double-convex lens, bulging 0.2 each way, set in the bezel
    gp = [(0, -.21)] + [(GLASS_R * math.sin(a), -(.21 - .06) * math.cos(a) - .06) for a in
                         (math.pi / 2 * i / 8 for i in range(1, 9))]
    gp += [(GLASS_R * math.sin(a), (.21 - .06) * math.cos(a) + .06) for a in (math.pi / 2 * i / 8 for i in range(8, 0, -1))]
    gp += [(0, .21)]
    z.lathe(m, gp, "lens", face_y, seg=48)
    # the collar where the rod meets it, and the little drop under it
    z.lathe(m, [(.2, 0), (.24, .06), (.24, .2), (.14, .26), (.12, .4), (.15, .45), (.09, .5)], "gold",
            Matrix.Translation((0, 0, LENS_R - .06)), seg=20)
    z.ball(m, (0, 0, -LENS_R - .05), .12, "gold", seg=16)
    z.lathe(m, [(.1, .0), (.16, .04), (.16, .1), (.08, .14)], "gold", Matrix.Translation((0, 0, -LENS_R - .02)) @
            Matrix.Rotation(math.pi, 4, "X"), seg=16)


def weight(m):
    """A03's weight in its frame (origin = the builder's weight centre: the iron's middle) and its running block (12-16:
    the sheave and both falls are their own objects - weight_sheave, fall)."""
    H, r = 2.6, .55
    prof = [(0, -H / 2 - .12), (.3, -H / 2 - .1), (.5, -H / 2 - .02), (r - .03, -H / 2 + .1), (r, -H / 2 + .22), (r, H / 2 - .22),
            (r - .03, H / 2 - .1), (.5, H / 2 + .02), (.3, H / 2 + .1), (.12, H / 2 + .14), (0, H / 2 + .15)]
    prof = [(0, -H / 2 - .1)] + [(r * math.sin(a), -H / 2 + .3 - .4 * math.cos(a)) for a in (math.pi / 2 * i / 6 for i in range(1, 7))] + [(r * math.sin(a), H / 2 - .3 + .4 * math.cos(a)) for a in (math.pi / 2 * i / 6 for i in range(6, 0, -1))] + [(0, H / 2 + .1)]
    z.lathe(m, prof, "brass", Matrix.Identity(4), seg=32)
    for zz in (-H / 2 + .3, H / 2 - .3):
        z.tube(m, (0, 0, zz - .06), (0, 0, zz + .06), r - .02, r + .04, "brass", seg=32)
    # the eye, and the running block over it (12-16): two iron cheeks up to the sheave's axle (SheaveUp), a pin through
    # the eye, gold caps; the rope's turn under the sheave (between the cheeks) - the sheave itself turns (weight_sheave)
    z.cyl(m, (0, 0, H / 2 + .1), (0, 0, H / 2 + .22), .07, "brass", seg=12)
    z.torus(m, (0, 0, H / 2 + .25), (0, 1, 0), .09, .035, "brass", seg=16, rseg=8)
    su = R.SheaveUp
    for s_ in (-1, 1):
        z.box(m, -.24, .24, s_ * .11 - .02, s_ * .11 + .02, H / 2 + .48, su + .3, "iron", bev=.015, seg=1)
        z.box(m, -.08, .08, s_ * .11 - .02, s_ * .11 + .02, H / 2 + .15, H / 2 + .56, "iron", bev=.015, seg=1)
        z.lathe(m, [(0, 0), (.08, 0), (.08, .03), (.05, .05), (0, .055)], "gold",
                z.frame((0, s_ * .13, su), (0, s_, 0)), seg=14)
    z.cyl(m, (0, -.15, H / 2 + .25), (0, .15, H / 2 + .25), .04, "iron", seg=10)
    z.cyl(m, (0, -.14, su), (0, .14, su), .05, "iron", seg=12)
    R_ = R.SheaveR
    z.rope_path(m, [(R_ * math.cos(-math.pi * k / 24), 0, su + R_ * math.sin(-math.pi * k / 24)) for k in range(25)], .055,
                caps=False)


def weight_sheave(m):
    """The running block's sheave (12-16) in its frame (axis along y, the builder's "CT weight N sheave"): a brass wheel
    grooved for the rope, six iron spokes, a hub - WindingDrum turns it as the two falls run."""
    R_ = R.SheaveR
    rim = [(R_ - .09, -.07), (R_ + .1, -.07), (R_ + .1, -.05), (R_ + .06, -.04), (R_ - .02, -.03), (R_ - .05, 0),
           (R_ - .02, .03), (R_ + .06, .04), (R_ + .1, .05), (R_ + .1, .07), (R_ - .09, .07)]
    z.lathe(m, rim, "brass", Matrix.Rotation(-math.pi / 2, 4, "X"), seg=32, close_top=False, close_bottom=False)
    z.tube(m, (0, -.07, 0), (0, .07, 0), R_ - .12, R_ - .09, "brass", seg=32)
    z.tube(m, (0, -.09, 0), (0, .09, 0), .05, .11, "iron", seg=16)
    for j in range(6):
        a = math.tau * j / 6
        z.obox(m, (math.cos(a) * (R_ - .02) / 2 + math.cos(a) * .05, 0, math.sin(a) * (R_ - .02) / 2 + math.sin(a) * .05),
               (R_ - .16, .04, .045), "iron", mx_rot=Matrix.Rotation(-a, 4, "Y"), bev=.01, seg=1)


def fall(m, length):
    """A running-block fall (12-16) in its frame (origin its top - where it leaves the drum's coils or the clock barrel -,
    the builder's "CT weight N rope" / "... clock rope"): `length` down to the sheave's middle at the weight's lowest, its
    v in metres down from the top (WindingDrum stretches it and slides the texture along)."""
    z.rope_path(m, [(0, 0, .03), (0, 0, -length / 2), (0, 0, -length)], .055, v0=-.03, rseg=10)


def build():
    col = z.collection("pendulum")
    m = z.Mesh()
    suspension(m, PIVOT)
    sus = m.obj("Z2 pendulum suspension", col)
    m = z.Mesh()
    swinging(m)
    pend = m.obj("Z2 pendulum", col)
    pend.location = PIVOT
    m = z.Mesh()
    lens(m)
    ln = m.obj("Z2 pendulum lens", col)
    ln.parent = pend
    ln.location = (0, 0, -R.Rod)
    objs = [sus, pend, ln]
    wcol = z.collection("weights")
    for i in range(R.Drums):
        za, low = R.rope_z(i), R.WeightY + R.SheaveUp
        m = z.Mesh()
        weight(m)
        w = m.obj("Z2 weight %d" % (i + 1), wcol)
        w.location = z.U(R.SheaveX, R.WeightY, za)
        objs.append(w)
        m = z.Mesh()
        weight_sheave(m)
        sv = m.obj("Z2 weight %d sheave" % (i + 1), wcol)
        sv.location = z.U(R.SheaveX, low, za)
        objs.append(sv)
        for name, x, top in (("rope", R.DrumX - R.RopeR, R.DrumY), ("clock rope", R.ClockRopeX, R.ClockY)):
            m = z.Mesh()
            fall(m, top - low)
            rp = m.obj("Z2 weight %d %s" % (i + 1, name), wcol)
            rp.location = z.U(x, top, za)
            objs.append(rp)
    return objs


def samples():
    """The sheet's pieces beside the tower (x 120..)."""
    col = z.collection("sample pendulum")
    m = z.Mesh()
    swinging(m)
    p = m.obj("Z2 sample pendulum", col)
    p.location = (120, 0, 8)
    m = z.Mesh()
    lens(m)
    l = m.obj("Z2 sample lens", col)
    l.parent = p
    l.location = (0, 0, -R.Rod)
    col2 = z.collection("sample lens")
    m = z.Mesh()
    lens(m)
    l2 = m.obj("Z2 sample lens close", col2)
    l2.location = (130, 0, 2)
    col3 = z.collection("sample suspension")
    m = z.Mesh()
    suspension(m, (140, 0, 8))
    m.obj("Z2 sample suspension", col3)
    m = z.Mesh()
    swinging(m)
    s = m.obj("Z2 sample suspension rod", col3)
    s.location = (140, 0, 8)
    col4 = z.collection("sample weight")
    m = z.Mesh()
    weight(m)
    w = m.obj("Z2 sample weight", col4)
    w.location = (150, 0, 2)


def stills():
    k.preview_materials()
    S = z.OUT
    shots = [("pendulum", "sample pendulum", (120, 0, 4.4), 8, 8, 22.0, (700, 1300), "A03_pendulum"),
             ("lens", "sample lens", (130, 0, 2.1), 22, 6, 9.5, (800, 1000), "A03_lens"),
             ("suspension", "sample suspension", (140, 0, 7.75), 25, 14, 6.4, (1000, 900), "A03_suspension"),
             ("weight", "sample weight", (150, 0, 2.6), 20, 8, 11.0, (600, 1200), "A03_weight")]
    for name, colname, tgt, yaw, pitch, dist, size, ref in shots:
        z.only(colname)
        png = os.path.join(S, "pendulum_%s.png" % name)
        z.still(png, tgt, yaw, pitch, dist, size=size)
        z.compare(os.path.join(z.REF, ref + ".png"), png, os.path.join(S, "pendulum_%s_compare.png" % name))
    z.show_all()


if __name__ == "__main__":
    z.clear_scene()
    objs = build()
    samples()
    for o in objs:
        print("   ", o.name, k.tris([o]))
    z.report(objs, "pendulum + weights")
    stills()
    for c in list(bpy.data.collections):
        if c.name.startswith("Z2 sample"):
            for o in list(c.objects):
                bpy.data.objects.remove(o, do_unlink=True)
            bpy.data.collections.remove(c)
    z.save("ct_z2_pendulum.blend")

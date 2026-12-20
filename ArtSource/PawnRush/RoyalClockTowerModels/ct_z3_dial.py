"""Z3 ⑤ the north dial (R1098, ct-upper, 2026-12-14): the enamel face, the gold rim with its clasps and the stone ring
round it (A08 cells 1 and 6), the twelve numeral marks (gold studs, no lettering, as the sheet draws them), the six
numeral ledges with their corbels (A08 cell 2), the hour hand at XII and the boss (A08 cell 5), the minute hand with
its spade on its arbor (A08 cells 3 - 4, MinuteHand).

    blender -b --factory-startup --python ct_z3_dial.py [-- stills]

The builder (RoyalClockTowerBuilder.Dial, .Devices.Hand; RoyalClockTowerTimes): the dial's centre (0, y, 14), R 8, its
face y 54.5 .. 54.8 on the north wall's outer face (seen from the north, +y). Numeral k at (-6.8 sin 30k, 14 + 6.8 cos
30k) (XII .. V down the west half); ledges k < 6: x n.x -/+ 1, n.y - 0.6 .. n.y, y 54.5 .. 56.5. The minute hand's arbor
(0, 55.0, 14), turning about y (MinuteHand: Unity +z = Blender +y, a turn takes it west), built pointing up at XII:
blade 0.45 x 7 from the arbor, tail 2 down, the spade over the ledge (r 6.85 .. 7.75, y 55 .. 56.5). The hour hand
stands at XII (14 .. 18.4). ct-shell leaves the north wall flat inside R 8.4 for this; the ring and rim stop either side
of XII (x -1.15 .. 1.15) where the way goes out over the wall's low part (22) onto XII's ledge.
"""
import math, os, random, sys
import bpy, bmesh
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ct_z3_common as z3   # noqa: E402
from ct_z3_common import *  # noqa: E402,F401,F403
import ct_walls as w  # noqa: E402

SLOTS = ["enamel", "gold", "stone", "ink", "iron", "ivory"]
ENAMEL, GOLD, STONE, INK, IRON, IVORY = range(6)
FACE = DialZ0 + DialFace            # 54.8: the enamel's front
ARBOR = (0.0, DialZ0 + DialFace + .2, DialY)
NOTCH = math.degrees(math.asin(1.15 / 8.3))      # the gap either side of XII (degrees)

# Blender: a dial-plane point at angle t (0 = XII, positive = clockwise as seen from the north = towards -x)
def dial_pt(r, t_deg, y):
    t = math.radians(t_deg)
    return Vector((-r * math.sin(t), y, DialY + r * math.cos(t)))


TO_DIAL = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))   # local z (a lathe's axis) -> +y


def face(col):
    """A08 cell 1: the cream face (the ivory slot: the sheet's face is cream, the enamel tile reads blue-white), a low
    dome with a soft step near its edge, a thin gold ring inside a thick rounded gold rim, the rim lying on a drum of
    cream wedge stones standing out of the wall (ct_walls' stones, the tower's). The drum and rim stop either side of
    XII (x -1.15 .. 1.15) where the way goes out over the wall onto XII's ledge; small gold caps end the rim there."""
    bm = bmesh.new()
    y0 = DialZ0 + .1                                                   # 54.6: the face's back
    prof = [(0, .24), (3.0, .235), (5.5, .215), (6.7, .19), (7.0, .16), (7.2, .12), (7.35, .105), (7.75, .1),
            (7.75, 0), (0, 0)]
    part = k.lathe(prof, 128, mat=IVORY)
    merge(bm, part, Matrix.Translation((0, y0, DialY)) @ Matrix.Rotation(-math.pi / 2, 4, "X"))
    ob = z3.obj("Z3 dial face", bm, col, SLOTS)
    # one clean part of the ivory tile over the whole face (no repeats of its glaze highlights)
    me = ob.data
    uvl = me.uv_layers.new(name="UVMap") if not me.uv_layers else me.uv_layers[0]
    for poly in me.polygons:
        for li in poly.loop_indices:
            v = me.vertices[me.loops[li].vertex_index].co
            uvl.data[li].uv = (.22 + .5 * (v.x + 8) / 16, .28 + .5 * (v.z - DialY + 8) / 16)
    # the drum: wedge stones R 8.05 .. 8.5 from the wall (54.45) out under the rim (55.2), joints radial - its side is
    # what A08 shows of it; the rim covers its front
    rng = random.Random(81)
    m = w.Mesh()
    n = 48
    gap = math.radians(.22)
    for i in range(n):
        a0 = math.radians(NOTCH) + (2 * math.pi - 2 * math.radians(NOTCH)) * i / n + gap
        a1 = math.radians(NOTCH) + (2 * math.pi - 2 * math.radians(NOTCH)) * (i + 1) / n - gap
        ro = 8.5 + rng.uniform(-.015, .015)
        pts = []
        for rr, aa in ((7.95, a0), (7.95, a1), (ro, a1), (ro, a0)):
            pts.append((-rr * math.sin(aa), DialY + rr * math.cos(aa)))
        am = (a0 + a1) * .5
        w.wedge(m, pts, DialZ0 - .05, FACE + .4 + rng.uniform(-.015, .015), rng=rng, bev=.05, back=False,
                axes=(Vector((-math.cos(am), 0, -math.sin(am))), Vector((0, 1, 0))))
    ring = m.obj("Z3 dial stone drum", col)
    # the rims: a thick rounded gold rim on the drum's inner front edge, a thin gold ring inside it
    bm = bmesh.new()
    span, st = 360 - 2 * NOTCH, -90 + NOTCH
    sec = [(8.12 + .28 * math.cos(t), .28 * math.sin(t)) for t in [2 * math.pi * i / 20 for i in range(21)]]
    part = k.lathe(sec, 140, angle=span, start=st, mat=GOLD)
    merge(bm, part, Matrix.Translation((0, FACE + .42, DialY)) @ Matrix.Rotation(-math.pi / 2, 4, "X"))
    # the rim's inner flank down to the face (A08: the rim reads as a deep gold band round the cream)
    sec3 = [(7.84, 0), (8.25, 0), (8.25, .42), (7.84, .42)]
    part = k.lathe(sec3, 140, angle=span, start=st, mat=GOLD)
    merge(bm, part, Matrix.Translation((0, FACE - .02, DialY)) @ Matrix.Rotation(-math.pi / 2, 4, "X"))
    sec2 = [(7.66 + .085 * math.cos(t), .085 * math.sin(t)) for t in [2 * math.pi * i / 12 for i in range(13)]]
    part = k.lathe(sec2, 140, angle=span, start=st, mat=GOLD)
    merge(bm, part, Matrix.Translation((0, FACE + .02, DialY)) @ Matrix.Rotation(-math.pi / 2, 4, "X"))
    for t in (NOTCH, -NOTCH):                     # the rim's ends at XII: domed caps
        c = dial_pt(8.12, -t, FACE + .42)
        ball(bm, (c.x, c.y, c.z), .3, 16, 10, GOLD)
        c2 = dial_pt(7.66, -t, FACE + .02)
        ball(bm, (c2.x, c2.y, c2.z), .1, 10, 6, GOLD)
    rim = z3.obj("Z3 dial rim", bm, col, SLOTS)
    z3.auto_uvs(rim, salt=3)
    return [ob, ring, rim]


def marks(col):
    """Twelve gold studs (A08: domed studs on a little collar, no numerals) on a ring at R 7.25 - over each ledge, and
    in the place of the numeral where there is none."""
    bm = bmesh.new()
    for kk in range(12):
        p = dial_pt(7.25, 30 * kk, FACE + .12)
        lathe_into(bm, [(0, 0), (.4, 0), (.4, .04), (.34, .07), (.37, .13), (.36, .22), (.28, .33), (.15, .4), (0, .42)],
                   (p.x, FACE + .1, p.z), 24, GOLD, axis=(0, 1, 0))
    ob = z3.obj("Z3 dial numeral marks", bm, col, SLOTS)
    z3.auto_uvs(ob, salt=4)
    return [ob]


def ledges(col):
    """A08 cell 2: each ledge a slab of cream stones (two rows of four, pillowed), 2 x 2 x 0.6, its top exactly the
    numeral's (the builder's walk), its front a rounded edge, two scrolled corbels under it on the face, a gold edging
    strip where it meets the dial."""
    obs = []
    for kk in range(Ledges):
        nx, ny = numeral(kk)
        bm = bmesh.new()
        x0, x1, y0, y1 = nx - LedgeHalf, nx + LedgeHalf, DialZ0, LedgeZ1
        z0, z1 = ny - LedgeThick, ny
        # the slab (12-20, the user: "그렇게 해" - laid as stones, not one block): two courses, joints broken
        rs = random.Random(70 + kk)
        prev = []
        for c in range(2):
            za, zb = z0 + (z1 - .1 - z0) * c / 2, z0 + (z1 - .1 - z0) * (c + 1) / 2
            xs = [x0 + .02]
            while x1 - .02 - xs[-1] > .85:
                xn = xs[-1] + rs.uniform(.5, .8)
                if any(abs(xn - q) < .18 for q in prev):
                    xn += .2
                xs.append(min(xn, x1 - .02))
            if x1 - .02 - xs[-1] > .05:
                xs.append(x1 - .02)
            else:
                xs[-1] = x1 - .02
            for a, b in zip(xs, xs[1:]):
                box(bm, a + .01, b - .01, y0, y1 - .02, za + .01, zb - .01, .045, 2, STONE)
            prev = xs[1:-1]
        for i in range(4):                                                               # the top stones
            for j in range(2):
                ya = FACE + .05 + (y1 - FACE - .05) * j / 2
                yb = FACE + .05 + (y1 - FACE - .05) * (j + 1) / 2
                block(bm, (x0 + (i + .5) * .5, (ya + yb) / 2, z1 - .07), (.47, yb - ya - .03, .14), .05, 2, STONE)
        for xs in (x0 + .32, x1 - .32):                                                  # corbels (A08: a scroll bracket)
            prof = [(0, 0), (1.45, 0), (1.45, -.16), (1.22, -.2), (.9, -.28), (.62, -.42), (.42, -.62), (.3, -.85),
                    (.22, -1.0), (0, -1.08)]
            part = k.prism([(FACE + yy, z0 + zz) for yy, zz in prof], xs - .2, xs + .2, STONE)
            bmesh.ops.triangulate(part, faces=[f for f in part.faces if len(f.verts) > 4])
            ob_tmp = merge(bm, part, Matrix(((0, 0, 1, 0), (1, 0, 0, 0), (0, 1, 0, 0), (0, 0, 0, 1))))
            # the scroll's roll at its foot, a step under the slab
            tube(bm, (xs - .21, FACE + .36, z0 - .9), (xs + .21, FACE + .36, z0 - .9), .16, 16, STONE)
            box(bm, xs - .22, xs + .22, FACE, FACE + 1.6, z0 - .12, z0 + .02, .04, 2, STONE)
        box(bm, x0 - .03, x1 + .03, FACE - .02, FACE + .06, z0 - .02, z1 + .02, .015, 1, GOLD)      # gold edging
        ob = z3.obj("Z3 numeral ledge %s" % ["XII", "I", "II", "III", "IV", "V"][kk], bm, col, SLOTS)
        z3.uvs(ob, salt=10 + kk)
        obs.append(ob)
    return obs


def _profile_plate(bm, outline, y0, y1, mat, holes=()):
    """An outline (x, z) in the dial plane extruded from y0 to y1, rounded off by a bevel."""
    part = k.prism(outline, y0, y1, mat)
    bmesh.ops.triangulate(part, faces=[f for f in part.faces if len(f.verts) > 4], quad_method="BEAUTY", ngon_method="EAR_CLIP")
    merge(bm, part, Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1))))


def hour_hand(col):
    """A08 cell 5: a spade tip (a pointed heart), a turned shaft, a ring round the boss with its hole, a ball tail;
    gold, standing at XII (14 .. 18.4) in front of the face (y 54.9 .. 55.0); and the boss over it (A08 cell 1's domed
    boss in a ring)."""
    bm = bmesh.new()
    y0, y1 = FACE + .1, FACE + .2
    z = DialY
    # spade: two lobes and a point
    pts = []
    for i in range(25):
        t = math.pi * i / 24
        pts.append((.62 * math.sin(t) * (1 - .25 * math.cos(t)), z + 3.6 + .55 * (1 - math.cos(t)) + .9 * math.sin(t / 2) ** 6))
    spade = [(0, z + 5.1)] + [(x, zz) for x, zz in pts[12:]][::-1] + [(.14, z + 3.35), (-.14, z + 3.35)] + \
            [(-x, zz) for x, zz in pts[12:]]
    spade = [(.0, z + 5.05), (.18, z + 4.75), (.5, z + 4.35), (.62, z + 4.0), (.5, z + 3.68), (.18, z + 3.55),
             (.12, z + 3.4), (-.12, z + 3.4), (-.18, z + 3.55), (-.5, z + 3.68), (-.62, z + 4.0), (-.5, z + 4.35),
             (-.18, z + 4.75)]
    _profile_plate(bm, spade, y0, y1, GOLD)
    # the spade's middle rib
    _profile_plate(bm, [(0, z + 4.95), (.08, z + 4.3), (0, z + 3.6), (-.08, z + 4.3)], y1, y1 + .05, GOLD)
    # the shaft: turned, with collars
    tube(bm, (0, y1 - .05, z + .9), (0, y1 - .05, z + 3.45), .12, 12, GOLD)
    for zc in (z + 1.4, z + 3.0, z + 3.35):
        lathe_into(bm, [(0, -.06), (.2, -.06), (.22, 0), (.2, .06), (0, .06)], (0, y1 - .05, zc), 16, GOLD)
    # the ring round the boss and the ball tail
    part = k.lathe([(.55, -.05), (.95, -.05), (.95, .05), (.55, .05)], 40, mat=GOLD)
    merge(bm, part, Matrix.Translation((0, y0 + .05, z)) @ Matrix.Rotation(-math.pi / 2, 4, "X"))
    tube(bm, (0, y1 - .05, z - .9), (0, y1 - .05, z - 1.5), .1, 10, GOLD)
    ball(bm, (0, y1 - .05, z - 1.7), .24, 16, 10, GOLD)
    ob = z3.obj("Z3 hour hand", bm, col, SLOTS)
    z3.auto_uvs(ob, salt=20)
    # the boss: a domed gold cap in a ring (in front of both hands: y up to 55.45)
    bm = bmesh.new()
    yb = ARBOR[1] + .2                                     # in front of the minute hand's hub
    lathe_into(bm, [(0, 0), (1.15, 0), (1.26, .04), (1.32, .11), (1.27, .19), (1.14, .22), (1.0, .16), (.82, .16),
                    (.78, .21), (.76, .3), (.68, .44), (.52, .56), (.29, .64), (0, .66)],
               (0, yb, DialY), 48, GOLD, axis=(0, 1, 0))
    tube(bm, (0, FACE, DialY), (0, yb + .02, DialY), .3, 20, GOLD)
    boss = z3.obj("Z3 dial boss", bm, col, SLOTS)
    z3.auto_uvs(boss, salt=21)
    return [ob, boss]


def minute_hand(col):
    """MinuteHand's arbor (an empty at (0, 55.0, 14)); under it the hand pointing up at XII: the lance (A08 cell 3: an
    arrow tip, a turned shaft, scrolled openwork near the boss, a ring, a ball tail) and the spade (A08 cell 4: a
    trapezoid shovel with a rolled edge and a riveted socket) lying over XII's ledge. Spade: its own object (MinuteHand
    paints it red for the last 0.6 s before the step)."""
    piv = empty("Z3 minute hand's arbor (pivot)", col, ARBOR)
    bm = bmesh.new()
    yc = 0.0                     # local: the arbor's plane
    t = .1
    # the lance (A08 cell 3): a turned shaft, a teardrop of openwork over the ring with a heart scroll in it, a chunky
    # ring round the arbor, a ball tail, collars, a flared arrow head under the spade's socket (0.45 wide at most below
    # the head, as the builder's blade)
    tube(bm, (0, yc, 2.9), (0, yc, 6.05), .1, 14, GOLD)
    for zc in (2.95, 4.3, 5.9):
        lathe_into(bm, [(0, -.07), (.17, -.07), (.2, 0), (.17, .07), (0, .07)], (0, yc, zc), 16, GOLD)
    # the teardrop: two bars from the ring's shoulders up to the shaft's foot
    for sx in (-1, 1):
        rod(bm, [(sx * .62, yc, .55), (sx * .62, yc, 1.2), (sx * .5, yc, 1.9), (sx * .28, yc, 2.5), (sx * .08, yc, 2.9)], .07, 10, GOLD)
    # the heart scroll inside
    for sx in (-1, 1):
        rod(bm, [(0, yc, 1.05), (sx * .18, yc, 1.2), (sx * .34, yc, 1.45), (sx * .3, yc, 1.7), (sx * .14, yc, 1.75),
                 (sx * .08, yc, 1.55)], .045, 8, GOLD)
    rod(bm, [(0, yc, 1.05), (0, yc, 2.2)], .05, 8, GOLD)
    lathe_into(bm, [(0, -.04), (.12, -.04), (.14, .02), (.07, .1), (0, .12)], (0, yc, 2.2), 12, GOLD)
    # the ring (a torus round the arbor's boss) and the tail
    sec = [(.66 + .16 * math.cos(tt), .1 * math.sin(tt)) for tt in [2 * math.pi * i / 12 for i in range(13)]]
    merge(bm, k.lathe(sec, 40, mat=GOLD), Matrix.Rotation(-math.pi / 2, 4, "X"))
    tube(bm, (0, yc, -.8), (0, yc, -1.55), .1, 12, GOLD)
    lathe_into(bm, [(0, -.06), (.16, -.06), (.18, 0), (.16, .06), (0, .06)], (0, yc, -1.5), 14, GOLD)
    ball(bm, (0, yc, -1.85), .3, 18, 10, GOLD)
    # the arrow head (A08: four flutes), its point into the spade's socket
    lathe_into(bm, [(0, 0), (.16, 0), (.42, .25), (.22, .45), (.12, .75), (0, .82)], (0, yc, 6.0), 4, GOLD)
    lance = z3.obj("Z3 minute hand", bm, col, SLOTS)
    z3.auto_uvs(lance, salt=30)
    lance.parent = piv
    lance.matrix_parent_inverse = Matrix.Identity(4)
    lance.location = (0, 0, 0)
    lance.matrix_basis = Matrix.Identity(4)
    # vertices were made in the arbor's local frame: offset by nothing (parented at the arbor)
    # the spade: the builder's box centre (0, 7.3, +0.75 out), 1.8 x 0.9 x 1.5
    bm = bmesh.new()
    # the blade: A08's trapezoid shovel, tilted up from the ledge like a dustpan (its near edge at r 6.95, its far edge
    # 7.65, 1.5 out), a rolled rim on its far edge; the neck: a flared riveted plate from the hand's tip to the blade,
    # a collar over the arrow's point - all inside the builder's box (r 6.85 .. 7.75, 0 .. 1.5 out, 1.8 wide)
    def tilt(x, yy, off=0.0):
        f = (yy - .45) / (1.5 - .45)
        return Vector((x, yy, 6.95 + .7 * max(0.0, f) + off))
    blade = [(-.55, .45), (.55, .45), (.88, 1.42), (-.88, 1.42)]
    vs_top = [bm.verts.new(tilt(x, yy, .07)) for x, yy in blade]
    vs_bot = [bm.verts.new(tilt(x, yy)) for x, yy in blade]
    fs = [bm.faces.new(vs_top), bm.faces.new(vs_bot[::-1])]
    for i in range(4):
        j = (i + 1) % 4
        fs.append(bm.faces.new((vs_top[j], vs_top[i], vs_bot[i], vs_bot[j])))
    for f in fs:
        f.material_index = GOLD
    bmesh.ops.recalc_face_normals(bm, faces=fs)
    # a slightly raised border (the sheet's bevelled frame round the blade)
    for (x0_, y0_), (x1_, y1_) in zip(blade, blade[1:] + blade[:1]):
        tube(bm, tilt(x0_, y0_, .08), tilt(x1_, y1_, .08), .04, 8, GOLD)
    tube(bm, tilt(-.92, 1.44, .05), tilt(.92, 1.44, .05), .075, 12, GOLD)       # the rolled far edge
    # the neck
    neck = [(-.14, .0), (.14, .0), (.55, .45), (-.55, .45)]
    part = k.prism(neck, 6.9, 6.98, GOLD)
    merge(bm, part)
    rivets(bm, [(sx * .2, .32, 6.99) for sx in (-1, 1)] + [(0, .16, 6.99)], (0, 0, 1), .06, GOLD)
    lathe_into(bm, [(0, 0), (.17, 0), (.2, .05), (.17, .12), (0, .12)], (0, 0, 6.72), 16, GOLD)
    tube(bm, (0, 0, 6.72), (0, .1, 6.94), .12, 12, GOLD)
    spade = z3.obj("Z3 minute hand spade", bm, col, SLOTS)
    z3.auto_uvs(spade, salt=31)
    spade.parent = piv
    spade.matrix_parent_inverse = Matrix.Identity(4)
    return [lance, spade], piv


def build(col=None):
    col = col or collection("Z3 north dial")
    parts = {"face": face(col), "marks": marks(col), "ledges": ledges(col), "hour_hand": hour_hand(col)}
    parts["minute_hand"], piv = minute_hand(col)
    return col, parts, piv


def set_hand(piv, numeral_k):
    """Pose: the minute hand on numeral k (30 degrees a numeral, towards -x: a turn about Blender +y by -30 k)."""
    piv.rotation_euler = (0, -math.radians(30 * numeral_k), 0)


if __name__ == "__main__":
    a = args()
    fresh()
    col, parts, piv = build()
    set_hand(piv, 1)
    save("ct_z3_dial")
    if "stills" in a:
        S = z3.still
        allp = [o for v in parts.values() for o in v]
        only(parts["face"] + parts["marks"] + parts["hour_hand"][1:],
             lambda: render(S("dial"), (0, 55, DialY), 140, 6, 31, 50, 1000, 1100))
        compare(z3.ref("dial"), S("dial"), S("dial_compare"))
        nx, ny = numeral(2)
        only(parts["ledges"][2:3] + parts["face"][:1], lambda: render(S("ledge"), (nx, 55.5, ny - .6), 210, 14, 6.5, 50, 900, 900))
        compare(z3.ref("ledge"), S("ledge"), S("ledge_compare"))
        set_hand(piv, 0)
        only(parts["minute_hand"], lambda: render(S("minute_hand"), (0, 55.2, DialY + 2.6), 180, 2, 15, 50, 400, 1000))
        compare(z3.ref("minute_hand"), S("minute_hand"), S("minute_hand_compare"))
        only(parts["minute_hand"][1:], lambda: render(S("spade"), (0, 55.9, DialY + 7.2), 180, -52, 3.6, 50, 800, 900))
        compare(z3.ref("spade"), S("spade"), S("spade_compare"))
        only(parts["hour_hand"][:1], lambda: render(S("hour_hand"), (0, 55.0, DialY + 1.7), 180, 2, 12, 50, 400, 1000))
        compare(z3.ref("hour_hand"), S("hour_hand"), S("hour_hand_compare"))
        set_hand(piv, 1)
        only(allp, lambda: render(S("dial_all"), (-2, 55, DialY), 155, 10, 34, 50, 1100, 1000))
        print("[ct_z3_dial] tris", {k_: tris_of(v) for k_, v in parts.items()})

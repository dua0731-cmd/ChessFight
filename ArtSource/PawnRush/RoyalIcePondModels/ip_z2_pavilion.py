"""Zone 2: the pavilion island in the pond's middle (R1120 step 6, 2026-12-21) - sheet IP_A03 (the pavilion base, the
lattice wall, the cone roof with its wind vane, the sweep cart on its ring rail) and the exact concept IPX_06.

    blender -b --factory-startup --python ip_z2_pavilion.py [-- stills] [-- export]

Covers the builder's "IP pavilion wall (lattice, held)", "IP pavilion roof" and the eave snow sweep's pictures ("IP finial",
"IP wind vane arrow", "IP sweep rail", "IP sweep cart" + "IP sweep cart's blade", "IP paddle"); their colliders stay.
"IP falling snow" (the curtain) is left: snow falling is a Unity effect. Builder numbers (RoyalIcePondTimes): the
pavilion's middle C (0, 64), RPav 5 (the lattice's held face), EaveY 3, RoofTop 4.1, SnowR 3.8, the finial 4.1 - 5.7, the
vane at 5.7, the paddle wheels at r 5.5, 200 and 0 degrees, y -0.1.

Models:
  ip_z2_pavilion      (frame)            the stone base, the lattice wall, the eave, the roof, the finial, the rail, the axles
  ip_z2_wind_vane     on "IP wind vane"   turns with the sweep (EaveSnow)
  ip_z2_sweep_cart    on "IP sweep cart"  goes round the ring rail
  ip_z2_paddle_wheel  on "IP paddle wheel" (both)

How far it stands off the grey box (RESULTS.md): the base's stones 5 cm out of r 5, its cap 20 cm (a ledge with snow);
the lattice's posts 7 cm, the eave's fascia 18 cm, the rafter ends 32 cm, the snow lip up to 45 cm out and 25 cm down
(pictures: a climber goes through them); the roof's shingles 3 cm over the walked cone, the tiers' steps 4.5 cm each
(the roof's middle 12 cm over the cone: feet sink into snow); no rafters or snow lip where the bridge arrives (-10 - 38
degrees: Z3's deck).
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ip_kit as k   # noqa: E402
import ip_walls as w   # noqa: E402
import ip_parts as p   # noqa: E402
import ip_z2_common as z   # noqa: E402
import bpy, bmesh   # noqa: E402
from mathutils import Matrix, Vector, noise   # noqa: E402

COL = "ip z2 pavilion"
COL_VANE, COL_CART, COL_PADDLE = "ip z2 wind vane", "ip z2 sweep cart", "ip z2 paddle wheel"
p.DEFAULT = COL
BLEND = os.path.join(HERE, "ip_z2_pavilion.blend")

RPAV, EAVE, TOP = 5.0, 3.0, 4.1
SNOWR = 3.8
POSTS = [20.0 + 18.0 * j for j in range(20)]
BRIDGE = (-10.0, 38.0)          # Z3's deck arrives here (14 degrees +- its half-width)
PADDLES = (200.0, 360.0)
BASE0, BASE1, CAP1 = -.75, .5, .72


def cone(r):
    return TOP - (TOP - EAVE) * r / RPAV


def in_bridge(deg):
    d = (deg - 14.0 + 180.0) % 360.0 - 180.0
    return BRIDGE[0] - 14.0 < d < BRIDGE[1] - 14.0


def pillows(seed, length, lo=.45, hi=.85):
    rng = random.Random(seed)
    marks = [-rng.uniform(0.0, .4)]
    while marks[-1] < length + 1.0:
        marks.append(marks[-1] + rng.uniform(lo, hi))

    def f(d):
        d %= length
        for a, b in zip(marks, marks[1:]):
            if a <= d < b:
                return math.sin(math.pi * (d - a) / (b - a)) ** .5
        return 1.0
    return f


# ------------------------------------------------------------------ the base and the lattice

def base():
    """The island's stone base under the lattice: two courses of round stones from under the water, cut at the tile's
    painted joints (the map's wall standard on a circle), and a cap of whole stones 20 cm proud with snow on it."""
    rng = random.Random(7)
    st = w.Stones()
    z.drum(st, RPAV, BASE0, BASE1, rng, a_start=200.0, v0=BASE0)
    z.ring_blocks(st, RPAV + .2, .62, BASE1, CAP1, rng, lo=1.4, hi=2.1, a_start=207.0)
    parts = [st.obj("ip z2 pavilion base", z.collection(COL), bev=w.TBEV)]
    # the snow on the cap's ledge, in four lengths (they taper where they meet)
    for i, (a0, a1) in enumerate(((212, 290), (296, 378), (384, 455), (462, 528))):
        n = int((a1 - a0) / 1.5)
        cs, ups, sides, along, ends = [], [], [], [], []
        for j in range(n + 1):
            a = a0 + (a1 - a0) * j / n
            cs.append(z.polar(RPAV + .125, a, CAP1))
            ups.append(Vector((0, 0, 1)))
            sides.append(Vector((math.cos(math.radians(a)), math.sin(math.radians(a)), 0)))
            d = math.radians(a - a0) * (RPAV + .125)
            along.append(d)
            L = math.radians(a1 - a0) * (RPAV + .125)
            ends.append(max(0.0, min(1.0, d / .4, (L - d) / .4)) ** .5)
        # (12-21, the user via Z1: "벽이랑 눈 라인을 맞춰") flush caps: they stand on their ledge, no overhang or curl under
        # - on the cap's 14 cm ledge between the lattice's band (RPAV + .06) and the stone's face (RPAV + .2), thinner
        parts.append(p._cap("ip z2 pavilion base snow %d" % i, cs, ups, sides, along, .16, .08, 300 + i, .05, .05, ends,
                            z.collection(COL), flush=True))
    return parts


def lattice():
    """The held wall: twenty posts, two curved rails, an X of curved boards in every bay (on the held face r 5) cut flush
    into the frame's corners, gold rosettes on the crossings; inside a stone floor and a plank ceiling."""
    col = COL
    parts = []
    bm = bmesh.new()
    for a in POSTS:
        z.radial_box(bm, RPAV - .17, RPAV + .07, a, .13, CAP1 - .05, EAVE - .02)
        for zz in (CAP1 + .11, 2.79):           # the sheet's square plates where the rails cross
            z.radial_box(bm, RPAV + .05, RPAV + .1, a, .17, zz - .15, zz + .15)
    parts.append(z.obj("ip z2 pavilion posts", bm, col, "wood", bev=.025))
    bm = bmesh.new()
    z.arc_band(bm, RPAV - .14, RPAV + .06, CAP1 - .02, CAP1 + .24, segs=160)
    z.arc_band(bm, RPAV - .14, RPAV + .06, 2.64, EAVE - .04, segs=160)
    parts.append(z.obj("ip z2 pavilion rails", bm, col, "wood", bev=.02))
    bm = bmesh.new()
    # (12-21, the user: "끝에 연결부랑 이어지게 다듬어") the boards fill the opening corner to corner, cut flush on the
    # posts' and rails' inner faces (the posts 0.13 m each side of their line, the rails' faces at 0.96 and 2.64)
    half = math.degrees(.13 / (RPAV + .03))
    for a, b in zip(POSTS, POSTS[1:] + [POSTS[0] + 360.0]):
        aL, aR = a + half, b - half
        zb, zt = CAP1 + .24, 2.64
        z.framed_board(bm, RPAV + .03, .07, .2, aL, aR, zb, zt, rising=True)
        z.framed_board(bm, RPAV + .01, .07, .2, aL, aR, zb, zt, rising=False)
    parts.append(z.obj("ip z2 pavilion braces", bm, col, "wood", bev=.012))
    bm = bmesh.new()
    for a in POSTS:
        d = Vector((math.cos(math.radians(a)), math.sin(math.radians(a)), 0))
        for zz in (CAP1 + .11, 2.79):
            z.stud(bm, z.polar(RPAV + .1, a, zz), d, r=.06)
        z.stud(bm, z.polar(RPAV + .07, a, (CAP1 + 2.64) * .5), d, r=.05)
    for a, b in zip(POSTS, POSTS[1:] + [POSTS[0] + 360.0]):
        m = (a + b) * .5
        z.stud(bm, z.polar(RPAV + .03, m, (CAP1 + .24 + 2.64) * .5), Vector((math.cos(math.radians(m)), math.sin(math.radians(m)), 0)), r=.12, h=.06)
    parts.append(z.obj("ip z2 pavilion rosettes", bm, col, "gold", uvs="world"))
    # inside (seen through the lattice, as IPX_06): a stone floor on the base and a plank ceiling under the roof
    bm = bmesh.new()
    fl = bmesh.ops.create_circle(bm, cap_ends=True, segments=48, radius=RPAV - .1)
    bmesh.ops.translate(bm, verts=fl["verts"], vec=Vector((z.CX, z.CY, CAP1 - .01)))
    bm.normal_update()                                   # face up (Unity culls the back: the first Play showed water)
    bmesh.ops.reverse_faces(bm, faces=[f for f in bm.faces if f.normal.z < 0])
    ob = k.new_object("ip z2 pavilion floor", bm, z.collection(col), slots=("stone",))   # not z.obj: its recalc turns a disc
    p.world_uvs(ob)
    parts.append(ob)
    bm = bmesh.new()
    ce = bmesh.ops.create_circle(bm, cap_ends=True, segments=48, radius=RPAV - .1)
    bmesh.ops.translate(bm, verts=ce["verts"], vec=Vector((z.CX, z.CY, EAVE - .06)))
    bm.normal_update()                                   # face down
    bmesh.ops.reverse_faces(bm, faces=[f for f in bm.faces if f.normal.z > 0])
    ob = k.new_object("ip z2 pavilion ceiling", bm, z.collection(col), slots=("wood",))
    p.world_uvs(ob)
    parts.append(ob)
    return parts


# ------------------------------------------------------------------ the eave and the roof

def eave():
    """The wooden eave ring over the wall and the rafter ends under it (none where the bridge arrives)."""
    bm = bmesh.new()
    z.arc_band(bm, RPAV - .06, RPAV + .18, 2.84, EAVE + .02, segs=120)
    ob = z.obj("ip z2 pavilion eave", bm, COL, "wood", bev=.02)
    bm = bmesh.new()
    for j in range(24):
        a = 20.0 + 15.0 * j
        if in_bridge(a):
            continue
        z.radial_box(bm, RPAV + .1, RPAV + .32, a, .065, 2.74, 2.9)
    tails = z.obj("ip z2 pavilion rafter ends", bm, COL, "wood", bev=.02)
    return [ob, tails]


# ---- the roof: an outer band (the sweep cart's lane, the walked cone of the grey box) and a raised crown inside it
# (the user 12-21: "가운데를 더 높게 ... 움직이는 제설차랑 레이어를 확실히 구분"); every shingle a real tile.
CROWNR, CROWNTOP = 3.0, 5.1          # the crown rises from the lane's inner edge to 5.1 (Z1 raises the walked cone to match)
CONE3 = TOP - (TOP - EAVE) * CROWNR / RPAV


def base_z(r):
    """The walked roof: the grey box's cone outside CROWNR, the crown's steeper cone inside."""
    if r >= CROWNR:
        return cone(r)
    return CROWNTOP - (CROWNTOP - CONE3) * r / CROWNR


def roof_z(r, a=0.0):
    """The shingles' top (what snow and sleepers sit on)."""
    return base_z(r) + (.08 if r >= CROWNR else .1)


# the painted tiles of IP_Shingle_Albedo (pixels: x0, x1, y top, y of the rounded bottom's lowest point)
TILE_PX = [(245, 625, 395, 648), (625, 1010, 395, 648), (75, 465, 655, 918), (465, 850, 655, 918),
           (40, 410, 150, 392), (410, 780, 150, 392)]
RIM_PX = (130, 330, 368, 382)


def _uv(px, py):
    return (px / 1024.0, 1.0 - py / 1024.0)


def shingle_rows(bm, uvl, r_lo, r_hi, slope, pitch, length, width, th, lift, sag, seed, r_clip):
    """Rows of rounded-bottom tiles over the roof between plan radii r_lo (top) and r_hi (eave), bottom row first. Each
    tile: a top face (one painted tile of the texture on it) and its rim, its underside lifted from 0 at its top to
    `lift` at its bottom, so every row's rounded edge stands proud of the row under it."""
    rng = random.Random(seed)
    rb = r_hi
    row = 0
    while rb > r_lo + .05:
        rt = max(rb - length / slope, r_clip)
        n = max(6, int(round(2 * math.pi * rb / width)))
        off = (row % 2) * .5 + rng.uniform(-.08, .08)
        dth = 2 * math.pi / n
        sg = min(sag, .3 * (rb - rt))
        for i in range(n):
            t0 = (i + off) * dth + .006 / rb
            t1 = (i + 1 + off) * dth - .006 / rb
            jit = rng.uniform(-.006, .006)
            tl = TILE_PX[rng.randrange(len(TILE_PX))]
            pts = []                                         # (theta, r, u 0..1 across, t 0 top .. 1 bottom)
            pts.append((t1, rt, 1.0, 0.0))
            pts.append((t0, rt, 0.0, 0.0))
            for kk in range(9):
                u = kk / 8
                bulge = math.sin(math.pi * u) ** .55
                r = rb - sg + sg * bulge
                pts.append((t0 + (t1 - t0) * u, r, u, 1.0 - (1.0 - bulge) * sg / max(rb - rt, 1e-3) * 0.0))
            lo, hi, uvs = [], [], []
            for th_, r, u, _ in pts:
                tt = (r - rt) / max(rb - rt, 1e-3)
                zb = base_z(r) + lift * tt + .004 + jit
                xy = (z.CX + r * math.cos(th_), z.CY + r * math.sin(th_))
                lo.append(bm.verts.new((xy[0], xy[1], zb)))
                hi.append(bm.verts.new((xy[0], xy[1], zb + th)))
                px = tl[0] + (tl[1] - tl[0]) * u
                py = tl[2] + (tl[3] - tl[2]) * tt
                uvs.append(_uv(px, py))
            # the top: wound so it faces up
            ring = list(range(len(pts)))
            xy = [(v.co.x, v.co.y) for v in hi]
            area = sum(xy[a][0] * xy[(a + 1) % len(xy)][1] - xy[(a + 1) % len(xy)][0] * xy[a][1] for a in ring)
            if area < 0:
                ring.reverse()
            f = bm.faces.new([hi[a] for a in ring])
            for lp, a in zip(f.loops, ring):
                lp[uvl].uv = uvs[a]
            # the rim (not along the hidden top edge)
            m = len(ring)
            for j in range(m):
                a, b = ring[j], ring[(j + 1) % m]
                if {a, b} == {0, 1}:
                    continue
                f = bm.faces.new((lo[a], lo[b], hi[b], hi[a]))
                for q, lp in enumerate(f.loops):
                    fu = (j + (1 if q in (1, 2) else 0)) / m
                    lp[uvl].uv = _uv(RIM_PX[0] + (RIM_PX[1] - RIM_PX[0]) * fu, RIM_PX[2] if q < 2 else RIM_PX[3])
        rb -= pitch / slope
        row += 1


def roof():
    """The roof in real tiles (IP | shingle, each tile carrying one painted tile): the lane outside CROWNR in low tiles
    (3 cm, 5 cm proud: the cart's rail runs over them), the crown in bigger ones (4 cm, 7 cm proud) whose last row
    overhangs the lane; a plain cone under them all (no holes between the rounded edges)."""
    bm = bmesh.new()
    rings = [(.0, CROWNTOP - .02)] + [(r, base_z(r) - .005) for r in (.5, 1.0, 1.5, 2.0, 2.5, 2.98, 3.0, 3.5, 4.0, 4.5, 5.12)]
    segs = 48
    vs = []
    for r, zz in rings:
        if r == 0.0:
            vs.append([bm.verts.new((z.CX, z.CY, zz))])
            continue
        vs.append([bm.verts.new((z.CX + r * math.cos(2 * math.pi * i / segs), z.CY + r * math.sin(2 * math.pi * i / segs), zz))
                   for i in range(segs)])
    for i in range(segs):
        j = (i + 1) % segs
        bm.faces.new((vs[0][0], vs[1][i], vs[1][j]))
    for A, Bq in zip(vs[1:], vs[2:]):
        for i in range(segs):
            j = (i + 1) % segs
            bm.faces.new((A[i], Bq[i], Bq[j], A[j]))
    for f in bm.faces:
        f.normal_update()
        if f.normal.z < 0:
            f.normal_flip()
    under = k.new_object("ip z2 pavilion roof under", bm, z.collection(COL), slots=("shingle",))
    p.world_uvs(under)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    s_lane = math.hypot(1.0, (TOP - EAVE) / RPAV)
    s_crown = math.hypot(1.0, (CROWNTOP - CONE3) / CROWNR)
    shingle_rows(bm, uvl, CROWNR, 5.12, s_lane, .34, .52, .44, .03, .05, .1, 71, r_clip=CROWNR - .02)
    shingle_rows(bm, uvl, .42, CROWNR + .1, s_crown, .3, .48, .4, .04, .07, .1, 73, r_clip=.3)
    tiles = k.new_object("ip z2 pavilion roof", bm, z.collection(COL), slots=("shingle",))
    return [under, tiles]


def crown_snow():
    """A snow rim on the crown's last row (the sheet's tier edge): pillow by pillow, it bulges out over the overhang and
    curls under onto it - the step between the crown and the lane the cart sweeps, read at a glance. It stays inside
    r 3.12 (the plough's inner end passes at 3.18)."""
    L = 2 * math.pi * CROWNR
    pil = pillows(91, L, .4, .7)
    n = 360
    bm = bmesh.new()
    rows = []
    for i in range(n):
        a = math.radians(360.0 * i / n)
        c, s = math.cos(a), math.sin(a)
        b = .3 + .7 * pil(a * CROWNR)
        lump = noise.noise(Vector((c * 3.0, s * 3.0, 4.0)) * 1.6)
        rh = (.04 + .05 * b) * (1 + .2 * lump)
        rv = (.05 + .1 * b) * (1 + .2 * lump)
        rf = 3.0 + .11 * b
        zt = roof_z(2.95) + .03 + .11 * b
        rc, zc = rf - rh, zt - rv
        pts = [(2.55, roof_z(2.55) + .004), (2.7, roof_z(2.7) + .03), (2.84, roof_z(2.84) + .05 + .03 * b),
               (rc - .04, zt - .005)]
        for t in range(1, 15):
            ph = math.radians(205.0 * t / 14)
            pts.append((rc + rh * math.sin(ph), zc + rv * math.cos(ph)))
        pts.append((3.0, base_z(3.05) + .06))
        row = []
        for r, zz in pts:
            v = Vector((z.CX + r * c, z.CY + r * s, zz))
            v.z += .012 * noise.noise(v * 6.0 + Vector((7, 0, 0)))
            row.append(bm.verts.new(v))
        rows.append(row)
    for ii in range(n):
        A, Bq = rows[ii], rows[(ii + 1) % n]
        for j in range(len(A) - 1):
            bm.faces.new((A[j], Bq[j], Bq[j + 1], A[j + 1]))
    for f in bm.faces:
        f.normal_update()
    # outward: the first strip (on the roof) faces up
    if sum(f.normal.z for f in bm.faces[:n]) < 0:
        for f in bm.faces:
            f.normal_flip()
    ob = k.new_object("ip z2 pavilion crown snow", bm, z.collection(COL), slots=("snow",))
    ob.data.shade_smooth()
    p.world_uvs(ob)
    return [ob]


def eave_snow():
    """(the confirmed snow: soft pillows that bulge out over the edge and curl under) The snow lip along the eave: a
    band of snow over the shingles' last 0.45 m rolling over the edge, 0.18 - 0.45 m out and down 0.2 - 0.35 m,
    pillow by pillow; none where the bridge arrives."""
    L = 2 * math.pi * 5.2
    pil = pillows(51, L, .5, .9)
    span = (BRIDGE[1] + 2.0, BRIDGE[0] + 360.0 - 2.0)
    n = 420
    bm = bmesh.new()
    rows = []
    for i in range(n + 1):
        deg = span[0] + (span[1] - span[0]) * i / n
        a = math.radians(deg)
        c, s = math.cos(a), math.sin(a)
        b = .3 + .7 * pil(a * 5.2)
        q0 = Vector((c * 5.2, s * 5.2, 0))
        lump = noise.noise(q0 * 1.4 + Vector((0, 0, 9)))
        O = (.18 + .2 * b) * (1 + .25 * lump)
        rh = .09 + .06 * b
        rv = rh * (1.1 + .5 * b)
        e = min(1.0, i / 6, (n - i) / 6) ** .5           # the ends taper into the bridge's gap
        O, rh, rv = O * e + .02, rh * (.4 + .6 * e), rv * (.4 + .6 * e)
        rc = RPAV + O - rh
        top = cone(rc) + .12
        zc = top - rv
        pts = [(RPAV - .5, roof_z(RPAV - .5, a) + .004), (RPAV - .34, roof_z(RPAV - .34, a) + .03),
               (RPAV - .16, roof_z(RPAV - .16) + .03), (rc - .02, top)]
        for t in range(1, 17):
            ph = math.radians(215.0 * t / 16)
            pts.append((rc + rh * math.sin(ph), zc + rv * math.cos(ph)))
        pts.append((RPAV + .05, 2.9))
        row = []
        for r, zz in pts:
            v = Vector((z.CX + r * c, z.CY + r * s, zz))
            v.z += .018 * e * noise.noise(v * 5.0 + Vector((3, 0, 0)))
            row.append(bm.verts.new(v))
        rows.append(row)
    for A, Bq in zip(rows, rows[1:]):
        for j in range(len(A) - 1):
            bm.faces.new((A[j], Bq[j], Bq[j + 1], A[j + 1]))
    z.outward(bm)
    ob = k.new_object("ip z2 pavilion eave snow", bm, z.collection(COL), slots=("snow",))
    ob.data.shade_smooth()
    p.world_uvs(ob)
    return [ob]


def finial():
    """The gold finial on the crown's top (covers "IP finial", now CROWNTOP .. +1.6): a turned piece, 48 sides, smooth -
    a stepped collar with a bead, a bell, a ball knop, a waist, a second knop, the spire; a fixed cross of four arms
    with collars and balled tips (the compass points under the turning vane)."""
    T = CROWNTOP
    prof = [(0.0, T - .14), (.56, T - .14), (.58, T - .1), (.58, T - .04), (.54, T - .02), (.5, T + .02),
            (.52, T + .05), (.5, T + .08), (.44, T + .1), (.36, T + .14), (.28, T + .2), (.21, T + .28),
            (.16, T + .38), (.13, T + .48), (.12, T + .54), (.16, T + .56), (.2, T + .6), (.22, T + .66),
            (.2, T + .72), (.15, T + .76), (.1, T + .79), (.085, T + .84), (.11, T + .86), (.13, T + .9),
            (.11, T + .94), (.08, T + .97), (.06, T + 1.05), (.075, T + 1.1), (.1, T + 1.15), (.11, T + 1.2),
            (.1, T + 1.25), (.07, T + 1.29), (.05, T + 1.34), (.04, T + 1.5), (.03, T + 1.6), (0.0, T + 1.6)]
    bm = k.lathe(prof, segments=48)
    bmesh.ops.translate(bm, verts=bm.verts, vec=Vector((z.CX, z.CY, 0)))
    zc = T + .9
    for d in range(4):
        a = math.radians(45.0 + 90.0 * d)
        dv = Vector((math.cos(a), math.sin(a), 0))
        rot = Vector((0, 0, 1)).rotation_difference(dv).to_matrix().to_4x4()
        arm = k.lathe([(0.0, .1), (.035, .1), (.03, .14), (.022, .18), (.022, .46), (.032, .48), (.032, .51),
                       (.024, .53), (0.0, .53)], segments=16)
        bmesh.ops.transform(arm, verts=arm.verts, matrix=Matrix.Translation(Vector((z.CX, z.CY, zc))) @ rot)
        me = bpy.data.meshes.new("tmp arm")
        arm.to_mesh(me)
        arm.free()
        bm.from_mesh(me)
        bpy.data.meshes.remove(me)
        ball = bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=12, radius=.065)
        bmesh.ops.translate(bm, verts=ball["verts"], vec=Vector((z.CX, z.CY, zc)) + dv * .6)
        tip = bmesh.ops.create_cone(bm, cap_ends=True, segments=12, radius1=.022, radius2=.0, depth=.1)
        bmesh.ops.transform(bm, verts=tip["verts"], matrix=Matrix.Translation(Vector((z.CX, z.CY, zc)) + dv * .7) @ rot)
    ob = k.new_object("ip z2 pavilion finial", bm, z.collection(COL), slots=("gold",))
    ob.data.shade_smooth()
    p.world_uvs(ob)
    return [ob]


def rail():
    """The sweep cart's ring rail: two iron strands (r 3.5 and 4.1) held level at 3.42 on short wooden sleepers."""
    bm = bmesh.new()
    for r in (SNOWR - .3, SNOWR + .3):
        z.arc_band(bm, r - .03, r + .03, 3.37, 3.42, segs=96)
    ob = z.obj("ip z2 pavilion sweep rail", bm, COL, "iron", bev=.008, uvs="world")
    bm = bmesh.new()
    for j in range(36):
        a = 10.0 * j
        z.radial_box(bm, SNOWR - .42, SNOWR + .42, a, .07, roof_z(SNOWR + .42, math.radians(a)) - .04, 3.37)
    sl = z.obj("ip z2 pavilion sweep sleepers", bm, COL, "wood", bev=.012)
    return [ob, sl]


def axle_stubs():
    """Fixed: an iron axle out of the base to each paddle wheel, on a plate."""
    bm = bmesh.new()
    for a in PADDLES:
        dv = Vector((math.cos(math.radians(a)), math.sin(math.radians(a)), 0))
        c = z.polar(RPAV + .02, a, -.1)
        cyl = bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=.05, radius2=.05, depth=.42)
        rot = Vector((0, 0, 1)).rotation_difference(dv).to_matrix().to_4x4()
        bmesh.ops.transform(bm, verts=cyl["verts"], matrix=Matrix.Translation(c + dv * .2) @ rot)
        z.radial_box(bm, RPAV + .03, RPAV + .07, a, .22, -.32, .12)
    return [z.obj("ip z2 pavilion paddle axles", bm, COL, "iron", bev=.01, uvs="world")]


# ------------------------------------------------------------------ the moving pieces (built in their hosts' frames)

VANEY = 5.1 + 1.6                  # CROWNTOP + the finial


def vane_frame():
    return z.host_frame((0.0, VANEY, 64.0))


def vane():
    """The wind vane in "IP wind vane"'s frame (Blender local: y = the arrow's way, the builder's local z): a turned
    pivot (a ball, a collar, a rod with a top ball), a round shaft, an arrowhead with barbs and a bead at its root, a
    swallowtail of three feathers on each side, a scroll ring over the pivot; all smooth gold, 3 cm plates bevelled."""
    parts = []
    bm = bmesh.new()
    piv = k.lathe([(0.0, -.12), (.05, -.12), (.07, -.08), (.075, -.03), (.06, .01), (.035, .03), (.028, .06),
                   (.028, .42), (.04, .44), (.05, .47), (.04, .5), (.028, .52), (.03, .55), (.06, .58), (.07, .63),
                   (.06, .68), (.035, .71), (0.0, .72)], segments=24)
    me = bpy.data.meshes.new("tmp pivot")
    piv.to_mesh(me)
    piv.free()
    bm.from_mesh(me)
    bpy.data.meshes.remove(me)
    shaft = k.lathe([(0.0, -.4), (.03, -.4), (.024, -.36), (.024, .6), (.034, .62), (.034, .66), (.024, .68),
                     (.024, .74), (0.0, .74)], segments=16)
    me = bpy.data.meshes.new("tmp shaft")
    shaft.to_mesh(me)
    shaft.free()
    sh = bmesh.new()
    sh.from_mesh(me)
    bpy.data.meshes.remove(me)
    bmesh.ops.rotate(sh, verts=sh.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(-90), 3, "X"))
    me = bpy.data.meshes.new("tmp shaft2")
    sh.to_mesh(me)
    sh.free()
    bm.from_mesh(me)
    bpy.data.meshes.remove(me)
    # the sheet's ball where the shaft crosses the rod
    ball = bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=12, radius=.05)
    ob = k.new_object("ip z2 wind vane turned", bm, z.collection(COL_VANE), slots=("gold",))
    ob.data.shade_smooth()
    parts.append(ob)

    def plate(name, outline, t=.016):
        b2 = bmesh.new()
        vs = [[b2.verts.new((x, y, zz)) for y, zz in outline] for x in (-t, t)]
        n = len(outline)
        b2.faces.new(vs[0][::-1])
        b2.faces.new(vs[1])
        for j in range(n):
            b2.faces.new((vs[0][j], vs[0][(j + 1) % n], vs[1][(j + 1) % n], vs[1][j]))
        return z.obj(name, b2, COL_VANE, "gold", bev=.008, seg=2, uvs="world")
    # the arrowhead: a diamond point with barbs back to the shaft
    parts.append(plate("ip z2 wind vane head", [(1.06, 0.0), (.76, .17), (.81, 0.0), (.76, -.17)]))
    # the sheet's fletching: one swept plate over and one under the shaft, notched at the back
    for s_ in (1, -1):
        ol = [(-.24, s_ * .02), (-.34, s_ * .15), (-.5, s_ * .15), (-.44, s_ * .07), (-.48, s_ * .02)]
        if s_ < 0:
            ol = ol[::-1]
        parts.append(plate("ip z2 wind vane feather %d" % s_, ol, t=.012))
    for ob in parts:
        ob.matrix_world = vane_frame() @ ob.matrix_world
    return parts


def cart_frame(deg):
    a = math.radians(deg)
    dv = (math.cos(a), 0.0, math.sin(a))
    origin = (dv[0] * SNOWR, TOP - (TOP - EAVE) * SNOWR / RPAV + .3, 64.0 + dv[2] * SNOWR)
    fwd = (math.sin(a), 0.0, -math.cos(a))
    return z.host_frame(origin, (-dv[0], 0.0, -dv[2]), (0, 1, 0), fwd)


def cart():
    """The snow sweep cart in "IP sweep cart"'s frame (Blender local: x in to the roof's middle, y forward round the
    rail clockwise, z up; its origin 0.3 m over the grey rail's middle): a wooden box with iron straps heaped with snow,
    four gold wheels on the strands (x +-0.3), a curved wooden plough blade in front with a gold edge."""
    parts = []

    def cube(bm, x0, x1, y0, y1, z0, z1):
        c = bmesh.ops.create_cube(bm, size=1.0)
        for v in c["verts"]:
            v.co = Vector((x0 if v.co.x < 0 else x1, y0 if v.co.y < 0 else y1, z0 if v.co.z < 0 else z1))
    bm = bmesh.new()
    cube(bm, -.25, .25, -.42, .42, .1, .48)                 # the box
    for y in (-.26, .26):                                   # the axle beams
        cube(bm, -.33, .33, y - .05, y + .05, .02, .1)
    parts.append(z.obj("ip z2 sweep cart body", bm, COL_CART, "wood", bev=.03))
    bm = bmesh.new()
    for zz in (.17, .41):                                   # two iron bands round the box, 1 cm proud
        cube(bm, -.26, .26, -.43, -.41, zz - .025, zz + .025)
        cube(bm, -.26, .26, .41, .43, zz - .025, zz + .025)
        cube(bm, -.26, -.24, -.43, .43, zz - .025, zz + .025)
        cube(bm, .24, .26, -.43, .43, zz - .025, zz + .025)
    for x in (-.255, .255):                                 # corner bars
        for y in (-.425, .425):
            cube(bm, x - .025, x + .025, y - .025, y + .025, .1, .5)
    parts.append(z.obj("ip z2 sweep cart iron", bm, COL_CART, "iron", bev=.008, uvs="world"))
    bm = bmesh.new()
    for x in (-.3, .3):                                     # the wheels on the strands (x +-0.3), gold like the sheet's
        for y in (-.26, .26):
            wh = k.lathe([(0.0, -.035), (.15, -.035), (.15, .035), (.11, .045), (.05, .06), (0.0, .07)], segments=16)
            bmesh.ops.transform(wh, verts=wh.verts, matrix=Matrix.Translation((x, y, .006)) @ Matrix.Rotation(math.radians(90 if x > 0 else -90), 4, "Y"))
            me = bpy.data.meshes.new("tmp wheel")
            wh.to_mesh(me)
            wh.free()
            bm.from_mesh(me)
            bpy.data.meshes.remove(me)
    for x in (-.255, .255):                                 # rivets on the bands
        for y in (-.3, 0.0, .3):
            for zz in (.17, .41):
                rv = bmesh.ops.create_uvsphere(bm, u_segments=6, v_segments=4, radius=.018)
                bmesh.ops.translate(bm, verts=rv["verts"], vec=Vector((x * 1.06, y, zz)))
    edge = bmesh.ops.create_cube(bm, size=1.0)            # the blade's edge
    for v in edge["verts"]:
        v.co = Vector((-.62 if v.co.x < 0 else .62, .64 if v.co.y < 0 else .69, -.2 if v.co.z < 0 else -.15))
    parts.append(z.obj("ip z2 sweep cart gold", bm, COL_CART, "gold", uvs="world"))
    # the plough blade: a curved board (concave forward) and two arms back to the box
    bm = bmesh.new()
    rows = []
    for i in range(9):
        t = i / 8
        zz = -.2 + .5 * t
        yy = .64 - .1 * math.sin(math.pi * t) + .1 * t
        rows.append([bm.verts.new((x, yy + dy, zz)) for x, dy in ((-.62, 0), (.62, 0), (.62, .05), (-.62, .05))])
    for A, Bq in zip(rows, rows[1:]):
        for j in range(4):
            jn = (j + 1) % 4
            bm.faces.new((A[j], A[jn], Bq[jn], Bq[j]))
    bm.faces.new(list(reversed(rows[0])))
    bm.faces.new(rows[-1])
    for x in (-.28, .28):
        arm = bmesh.ops.create_cube(bm, size=1.0)
        for v in arm["verts"]:
            v.co = Vector((x - .03 if v.co.x < 0 else x + .03, .4 if v.co.y < 0 else .6, .14 if v.co.z < 0 else .2))
    parts.append(z.obj("ip z2 sweep cart blade", bm, COL_CART, "wood", bev=.015))
    # the snow heaped in the box: the confirmed pillow cap along the box
    # (12-21, the user via Z1: "벽이랑 눈 라인을 맞춰") flush caps: they stand on their ledge, no overhang or curl under
    parts.append(p.snow("ip z2 sweep cart snow", (0.0, -.42), (0.0, .42), .5, .48, .26, 61, flush=True, step=.07,
                        col=z.collection(COL_CART)))
    m = cart_frame(300.0)
    for o in parts:
        o.matrix_world = m @ o.matrix_world
    return parts


def paddle_frame(deg):
    a = math.radians(deg)
    pos = (5.5 * math.cos(a), -.1, 64.0 + 5.5 * math.sin(a))
    return z.host_frame(pos, *z.yaw_axes(90.0 - deg))


def paddle():
    """A paddle wheel in "IP paddle wheel"'s frame (Blender local y = its axle, out from the pavilion): a hub, eight
    wooden paddles to r 0.45, two iron rims."""
    bm = bmesh.new()
    for i in range(8):
        a = 2 * math.pi * i / 8
        d = Vector((math.cos(a), 0, math.sin(a)))
        t = Vector((-math.sin(a), 0, math.cos(a)))
        c = d * .27
        cub = bmesh.ops.create_cube(bm, size=1.0)
        for v in cub["verts"]:
            v.co = c + d * (v.co.x * .36) + t * (v.co.z * .045) + Vector((0, v.co.y * .26, 0))
    hub = bmesh.ops.create_cone(bm, cap_ends=True, segments=12, radius1=.09, radius2=.09, depth=.3)
    bmesh.ops.rotate(bm, verts=hub["verts"], cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, "X"))
    wood = z.obj("ip z2 paddle wheel wood", bm, COL_PADDLE, "wood", bev=.012)
    bm = bmesh.new()
    for y in (-.1, .1):
        ring = z.arc_band(bmesh.new(), .3, .34, -.015, .015, segs=24, centre=(0, 0))
        me = bpy.data.meshes.new("tmp ring")
        ring.to_mesh(me)
        ring.free()
        mat = Matrix.Translation((0, y, 0)) @ Matrix.Rotation(math.radians(90), 4, "X")
        me.transform(mat)
        bm.from_mesh(me)
        bpy.data.meshes.remove(me)
    iron = z.obj("ip z2 paddle wheel rims", bm, COL_PADDLE, "iron", bev=.005, uvs="world")
    parts = [wood, iron]
    m = paddle_frame(PADDLES[0])
    for o in parts:
        o.matrix_world = m @ o.matrix_world
    return parts


def build():
    z.clear()
    parts = base() + lattice() + eave() + roof() + crown_snow() + eave_snow() + finial() + rail() + axle_stubs()
    moving = {"vane": vane(), "cart": cart(), "paddle": paddle()}
    return parts, moving


def stills():
    z.context()
    # a second paddle wheel at 0 degrees for the pictures (the model hangs on both)
    sc, cam = z.setup(1200, 900, 35)
    a03 = k.sheet("A03")
    C = Vector((z.CX, z.CY, 0))
    shots = [
        ("pavilion_sheet", z.polar(17.5, 290, 6.5), C + Vector((0, 0, 2.0)), 40, a03, (775, 380, 1315, 610)),
        ("lattice_close", z.polar(8.8, 110, 1.9), z.polar(5.0, 110, 1.75), 35, a03, (780, 440, 990, 580)),
        ("lattice_joint", z.polar(8.2, 101, 1.8), z.polar(5.0, 101, 1.8), 30, a03, (800, 440, 900, 580)),
        ("roof", z.polar(12.0, 250, 9.0), C + Vector((0, 0, 3.4)), 40, a03, (1000, 370, 1312, 605)),
        ("roof_tiles", z.polar(6.4, 200, 5.0), z.polar(2.6, 200, 3.9), 35, a03, (1000, 370, 1312, 605)),
        ("finial", z.polar(2.6, 250, 5.9), C + Vector((0, 0, 5.9)), 40, a03, (1100, 360, 1220, 480)),
        ("vane", z.polar(2.2, 200, 6.9), C + Vector((0, 0, 6.85)), 40, a03, (1100, 330, 1230, 420)),
        ("sweep_cart", z.polar(6.6, 330, 5.2), z.polar(SNOWR, 300, 3.5), 40, a03, (1320, 420, 1532, 615)),
        ("concept_06", Vector((3.0, 64 + 13.0, 3.6)), C + Vector((0, 0, 1.5)), 24, k.exact("06"), None),
    ]
    for name, eye, target, lens, ref, box in shots:
        z.shoot(sc, cam, name, eye, target, lens, ref, box)


def main():
    a = z.args()
    parts, moving = build()
    allp = parts + [o for v in moving.values() for o in v]
    print("IP_Z2_PAVILION", len(parts), "objects", k.tris(parts), "tris; vane", k.tris(moving["vane"]), "cart",
          k.tris(moving["cart"]), "paddle", k.tris(moving["paddle"]), "total", k.tris(allp))
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    if "export" in a:
        print("IP_EXPORT", k.export(COL, "ip_z2_pavilion", z.ZONE, lod=False))
        print("IP_EXPORT", k.export(COL_VANE, "ip_z2_wind_vane", z.ZONE, pivot=vane_frame(), lod=False))
        print("IP_EXPORT", k.export(COL_CART, "ip_z2_sweep_cart", z.ZONE, pivot=cart_frame(300.0), lod=False))
        print("IP_EXPORT", k.export(COL_PADDLE, "ip_z2_paddle_wheel", z.ZONE, pivot=paddle_frame(PADDLES[0]), lod=False))
    if "stills" in a:
        stills()


if __name__ == "__main__":
    main()

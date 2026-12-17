"""Royal kitchen K1 (rk-west, R1097): ② the scullery (RoyalKitchenBuilder.Scullery + .Devices DrumTunnel), RK_A04.

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python rk_k1_scullery.py

  - the five pot drums (RK_A04's first piece): 40 oak staves (inner radius 2.5, the builder's 0.2 shell), three iron hoops
    with rivets that ride on the cradle's rollers; one mesh, five instances, the pivot on the drum's axis (the builder's
    root: DrumX, DrumY, the drum's middle), the axis along Unity z;
  - each drum's six lengthwise bands (the builder's "bands", recoloured as the drums' warning): iron straps outside and
    flat inside (copper in the builder; Unity recolours them), one mesh, their own object under the same pivot;
  - the cradle (RK_A04's second): two oak rollers under every drum (x DrumX +- 1.6, axis 0.25 up), iron collars, axle
    pins and oak bearing blocks at the drums' gaps, kept off the brushes' path;
  - the four scrubbing brushes (RK_A04's fourth): the builder's head (2.4 x 0.5 x 0.6), its bristles on the south side
    and underneath, the stick up east at atan(5.2 / 5) with iron ferrule and bands; one mesh, the pivot the builder's;
  - the crank (RK_A04's third) beyond the screen: the spoked iron wheel (3.2 m), a gear pair up to the shaft over the
    screen, an iron frame on a stone pedestal; its handle its own object (the builder colours it);
  - the stone sinks (RK_A04's fifth): an ashlar front to the lane, coping, five basins with a wet floor (the water is
    Unity's picture), one basin mesh five times; the sink's end by the worktable;
  - the screen ("tiled screen" in the builder): rough stone like the sinks (concept C; RK_A04 has none), a frieze of
    glazed tiles under a rounded stone coping (not a hold); one bay mesh ten times.
No steam, no water surface, no glow: Unity adds them. Writes rk_k1_scullery.blend, stills/k1/scullery_*.png.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rk_kit as k   # noqa: E402
import rk_walls as w   # noqa: E402
import rk_k1_ref as ref   # noqa: E402
import bpy, bmesh   # noqa: E402
from mathutils import Matrix, Vector   # noqa: E402

OUT = os.path.join(HERE, "stills", "k1")
REF = os.path.join(OUT, "ref")
DX, DZ = ref.DrumX, ref.DrumY          # the drums' axis (Blender x, z); they run along y
R0 = ref.DrumD * .5                    # 2.5
R1 = R0 + ref.Shell                    # 2.7
L = ref.DrumL
STAVES = 40
HOOPS = (-2.2, 1.55, 2.2)
TAU = 2 * math.pi
ZC = ref.DrumStart(2) + L * .5         # the crank's middle (y)
SINK_X0, SINK_X1 = ref.RoomX0, ref.LaneX0
SCREEN_X0, SCREEN_X1 = ref.LaneX1, ref.ScreenX1


def sub(m, fn, mx):
    """Build with fn into a fresh Mesh, move it by mx, merge it into m."""
    t = w.Mesh()
    fn(t)
    t.bm.transform(mx)
    m.add(t.bm, t.uv)


def arc_solid(m, a0, a1, r0, r1, y0, y1, mat, seg, bev=0.0, plank=False):
    """A solid ring sector round the y axis (angles from +z towards +x), radii r0..r1, y0..y1, `seg` steps. plank: RK_Oak
    UVs with the grain along y and one drawn plank across the sector; else u along y, v round the arc (metres)."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    full = abs(a1 - a0 - TAU) < 1e-6
    n = seg if full else seg + 1
    rings = []
    for i in range(n):
        a = a0 + (a1 - a0) * i / seg
        s, c = math.sin(a), math.cos(a)
        rings.append([bm.verts.new((r * s, y, r * c)) for r, y in ((r0, y0), (r1, y0), (r1, y1), (r0, y1))])
    for i in range(seg):
        A, B = rings[i], rings[(i + 1) % n]
        for j in range(4):
            bm.faces.new((A[j], B[j], B[(j + 1) % 4], A[(j + 1) % 4]))
    if not full:
        bm.faces.new(rings[0])
        bm.faces.new(list(reversed(rings[-1])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        f.material_index = mat
        f.smooth = True
    if bev > 0:
        bm.normal_update()
        sharp = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > .6]
        bmesh.ops.bevel(bm, geom=sharp, offset=bev, offset_type="OFFSET", segments=1, profile=.5, affect="EDGES",
                        clamp_overlap=True)
        for f in bm.faces:   # the bevel's new faces come out as slot 0
            f.material_index = mat
            f.smooth = True
    bm.normal_update()
    span = a1 - a0
    t = w.TILE[w.OAK]
    h = int(abs(a0 * 13.7 + y0 * 3.1 + r0 * 5.3) * 10)
    band, du = w.OAK_BANDS[h % 4], (h % 97) / 97 * t
    kk = max(1.0, (r1 + r0) * .5 * span / ((band[1] - band[0]) * t))
    for f in bm.faces:
        end = abs(f.normal.y) > .7
        for l in f.loops:
            p = l.vert.co
            a = math.atan2(p.x, p.z)
            d = (a - a0) % TAU
            if d > span + .3:
                d -= TAU
            rr = math.hypot(p.x, p.z)
            if plank:
                sfr = min(max(d / span, 0.0), 1.0) if not full else d / TAU
                v = (band[0] + sfr * (band[1] - band[0])) * t
                l[uvl].uv = ((rr if end else p.y / kk) + du, v)
            else:
                l[uvl].uv = (rr if end else p.y, d * rr if not end else d * (r0 + r1) * .5)
    m.add(bm, uvl)


def along(axis, origin):
    """A matrix taking arc_solid's y axis onto world `axis` ('x' or 'y') at origin."""
    o = Matrix.Translation(origin)
    if axis == "x":
        return o @ Matrix.Rotation(-math.pi * .5, 4, "Z")
    return o


def rivets_round(m, r, y, count, size=.07, a_off=0.0):
    for i in range(count):
        a = a_off + TAU * i / count
        n = Vector((math.sin(a), 0, math.cos(a)))
        w.dome(m, n * r + Vector((0, y, 0)), n, size, size * .6, seg=6)


# ------------------------------------------------------------------ the drums

BULGE = .14   # the barrel's belly outside, from R1 - .06 at the mouths (the inside stays at R0; the rollers clear 2.845)


def r_out(y):
    """The drum's outer radius at y: R1 - .06 at the mouths, R1 - .06 + BULGE at the middle."""
    return R1 - .06 + BULGE * (1 - (y / (L * .5)) ** 2)


def swept(m, a0, a1, rin, rout, y0, y1, mat, na, ny, crown_o=0.0, crown_i=0.0, bev=0.0, bseg=1, plank=False):
    """A ring sector round the y axis like arc_solid, but its radii follow rin(y) / rout(y) and its faces are crowned
    across the sector (outer face out by crown_o at its middle, inner face in by crown_i): RK_A04's rounded staves."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    O, I = [], []
    for i in range(na + 1):
        u = 2 * i / na - 1
        a = a0 + (a1 - a0) * i / na
        s, c = math.sin(a), math.cos(a)
        ro, ri = [], []
        for j in range(ny + 1):
            y = y0 + (y1 - y0) * j / ny
            r = rout(y) + crown_o * (1 - u * u)
            ro.append(bm.verts.new((r * s, y, r * c)))
            r = rin(y) - crown_i * (1 - u * u)
            ri.append(bm.verts.new((r * s, y, r * c)))
        O.append(ro)
        I.append(ri)
    for i in range(na):
        for j in range(ny):
            bm.faces.new((O[i][j], O[i][j + 1], O[i + 1][j + 1], O[i + 1][j]))
            bm.faces.new((I[i][j], I[i + 1][j], I[i + 1][j + 1], I[i][j + 1]))
    for i in (0, na):
        for j in range(ny):
            bm.faces.new((O[i][j], I[i][j], I[i][j + 1], O[i][j + 1]))
    for j in (0, ny):
        for i in range(na):
            bm.faces.new((O[i][j], O[i + 1][j], I[i + 1][j], I[i][j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        f.material_index = mat
        f.smooth = True
    if bev > 0:
        bm.normal_update()
        sharp = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > .6]
        bmesh.ops.bevel(bm, geom=sharp, offset=bev, offset_type="OFFSET", segments=bseg, profile=.5, affect="EDGES",
                        clamp_overlap=True)
        for f in bm.faces:   # the bevel's new faces come out as slot 0
            f.material_index = mat
            f.smooth = True
    bm.normal_update()
    span = a1 - a0
    t = w.TILE[w.OAK]
    rm = (rin(0) + rout(0)) * .5
    h = int(abs(a0 * 13.7 + y0 * 3.1 + rm * 5.3) * 10)
    band, du = w.OAK_BANDS[h % 4], (h % 97) / 97 * t
    kk = max(1.0, rm * span / ((band[1] - band[0]) * t))
    for f in bm.faces:
        end = abs(f.normal.y) > .7
        for l in f.loops:
            p = l.vert.co
            d = (math.atan2(p.x, p.z) - a0) % TAU
            if d > span + .3:
                d -= TAU
            rr = math.hypot(p.x, p.z)
            if plank:
                v = (band[0] + min(max(d / span, 0.0), 1.0) * (band[1] - band[0])) * t
                l[uvl].uv = ((rr if end else p.y / kk) + du, v)
            else:
                l[uvl].uv = (rr if end else p.y, d * rr if not end else d * rm)
    m.add(bm, uvl)


def drum():
    """One pot drum round its own axis (local y), its middle at 0: RK_A04's barrel of rounded oak staves (crowned
    outside and in, round-edged, a little belly), three iron hoops riding the belly."""
    m = w.Mesh()
    rng = random.Random(11)
    da, gap = TAU / STAVES, math.radians(.35)
    rin = lambda y: R0
    for i in range(STAVES):
        e0, e1 = rng.uniform(-.04, .02), rng.uniform(-.02, .04)
        swept(m, i * da + gap, (i + 1) * da - gap, rin, r_out, -L * .5 + e0, L * .5 + e1, w.OAK, 4, 4,
              crown_o=.03, crown_i=.018, bev=.035, bseg=2, plank=True)
    arc_solid(m, 0, TAU, R0 + .05, R1 - .05, -L * .5 + .1, L * .5 - .1, w.SOOT, 48)   # no light between the staves
    for yc in HOOPS:
        rh = max(r_out(yc - .15), r_out(yc + .15)) + .01
        arc_solid(m, 0, TAU, rh - .03, rh + .1, yc - .15, yc + .15, w.IRON, 48, bev=.03)
        rivets_round(m, rh + .1, yc, 36, .07, math.radians(5))
    return m


def drum_bands():
    """The six lengthwise bands (the builder's: 0.5 wide outside at R1 + 0.03, 0.35 inside at R0 - 0.02), iron here
    (copper in the builder); the outer ones follow the belly."""
    m = w.Mesh()
    y0, y1 = -L * .5 + .1, L * .5 - .1
    for j in range(6):
        a = j * TAU / 6
        ho, hi = .25 / R1, .175 / R0
        swept(m, a - ho, a + ho, lambda y: r_out(y) + .02, lambda y: r_out(y) + .08, y0, y1, w.IRON, 3, 12, bev=.015)
        arc_solid(m, a - hi, a + hi, R0 - .04, R0 + .01, y0, y1, w.IRON, 4, bev=.012)
        n = Vector((math.sin(a), 0, math.cos(a)))
        t = Vector((math.cos(a), 0, -math.sin(a)))
        y = y0 + .25
        while y < y1:
            for side in (-1, 1):
                w.dome(m, n * (r_out(y) + .08) + t * side * .15 + Vector((0, y, 0)), n, .045, .03, seg=6)
            y += .9
    return m


# ------------------------------------------------------------------ the cradle

def cradle():
    """Two rollers under every drum (the builder's one long roller each side, in drum-long pieces), axle pins through
    oak bearing blocks at the gaps (clear of the brush: it stays within x DrumX +- 1.2, at the gap's middle)."""
    m = w.Mesh()
    rng = random.Random(12)
    starts = [ref.DrumStart(i) for i in range(ref.Drums)]
    for x in (DX - 1.6, DX + 1.6):
        for i, s in enumerate(starts):
            ya, yb = s + .15, s + L - .15
            sub(m, lambda t, ya=ya, yb=yb: arc_solid(t, 0, TAU, .06, .25, ya, yb, w.OAK, 16, bev=.02, plank=True),
                Matrix.Translation((x, 0, .25)))
            for yc in (ya + .06, yb - .06):
                sub(m, lambda t, yc=yc: arc_solid(t, 0, TAU, .2, .27, yc - .07, yc + .07, w.IRON, 16, bev=.012),
                    Matrix.Translation((x, 0, .25)))
        # bearings: before the first drum, at every gap, after the last
        seats = [starts[0] - .55] + [s + L + .05 for s in starts[:-1]] + [s - .4 for s in starts[1:]] + [starts[-1] + L + .05]
        for ys in seats:
            w.block(m, x - .25, x + .25, 0.0, .36, ys, ys + .35, mat=w.OAK, bev=.04, seg=2, back=False, tilt=0)
            w.block(m, x - .27, x + .27, .3, .4, ys + .05, ys + .3, mat=w.IRON, bev=.015, seg=1, back=False, tilt=0)
            for xx in (x - .19, x + .19):
                w.dome(m, (xx, ys + .175, .4), (0, 0, 1), .045, .03, seg=6)
        for s0, s1 in zip([starts[0] - .55] + [s + L for s in starts], starts + [starts[-1] + L + .4]):
            w.cylinder(m, (x, s0 - .05 if s0 < starts[0] else s0 - .15, .25), (x, s1 + .15, .25), .08, seg=8)
    # RK_A04's frame under each drum (beside the rollers, out of the gaps and under the drum's curve): two oak side beams on
    # trestle feet, iron straps, and iron brackets from the beams to the rollers' ends
    for s in starts:
        for sx in (-1, 1):
            xa, xb = sorted((DX + sx * 1.92, DX + sx * 2.26))
            w.block(m, xa, xb, .12, .5, s + .2, s + L - .2, mat=w.OAK, bev=.04, seg=2, back=False, tilt=0)
            for yf in (s + .25, s + L - .75):   # trestle feet
                w.block(m, xa - .06, xb + .06, 0.0, .14, yf, yf + .5, mat=w.OAK, bev=.04, seg=2, back=False, tilt=0)
            for yb in (s + .7, s + L * .5 - .12, s + L - .94):   # straps round the beam
                w.block(m, xa - .02, xb + .02, .1, .52, yb, yb + .24, mat=w.IRON, bev=.012, seg=1, back=False, tilt=0)
                xo = xb + .02 if sx > 0 else xa - .02
                w.dome(m, (xo, yb + .12, .31), (sx, 0, 0), .05, .035, seg=6)
            for yr in (s + .15, s + L - .29):   # roller brackets: beam to the roller's collar
                xi, xo2 = sorted((DX + sx * 1.5, DX + sx * 1.94))
                w.block(m, xi, xo2, .14, .42, yr, yr + .14, mat=w.IRON, bev=.015, seg=1, back=False, tilt=0)
    return m


# ------------------------------------------------------------------ the brushes

def brush():
    """One scrubbing brush, its pivot the builder's (DrumX, gap middle, DrumFloor + 0.25); +x east, -y the drum it
    scrubs into."""
    m = w.Mesh()
    rng = random.Random(13)
    hw = ref.BrushW * .5
    # the head (the builder's collider 2.4 x 0.5 x 0.6): an oak stock over the bristles, iron-cased edges
    w.block(m, -hw, hw, -.02, .25, -.3, .3, mat=w.OAK, bev=.05, seg=2, back=False, tilt=0)
    for (y0, y1) in ((-.32, -.27), (.27, .32)):
        w.block(m, -hw + .05, hw - .05, .0, .14, y0, y1, mat=w.IRON, bev=.01, seg=1, back=False, tilt=0)
        x = -hw + .2
        while x < hw - .1:
            w.dome(m, (x, y0 if y0 < 0 else y1, .07), (0, -1 if y0 < 0 else 1, 0), .035, .025, seg=6)
            x += .4
    for xe in (-hw - .02, hw - .03):
        w.block(m, xe, xe + .05, .0, .14, -.3, .3, mat=w.IRON, bev=.01, seg=1, back=False, tilt=0)
    # bristles: tufts underneath, the front rows leaning out south (the builder's bristle picture at y -0.55..-0.25)
    nx, ny = 24, 6
    for i in range(nx):
        for j in range(ny):
            x = -hw + .1 + (ref.BrushW - .2) * (i + .5 * (j % 2)) / nx
            y = -.25 + .5 * j / (ny - 1)
            lean = -.28 * (1 - j / (ny - 1))
            z0 = -.25 + rng.uniform(0, .04)
            sub(m, lambda t, z0=z0: w.block(t, -.06, .06, z0, .02, -.055, .055, mat=w.APRON, bev=0, seg=1,
                                             back=False, tilt=0),
                Matrix.Translation((x, y, 0)) @ Matrix(((1, 0, 0, 0), (0, 1, -lean / .27, 0), (0, 0, 1, 0), (0, 0, 0, 1))))
    # the stick: up east at the builder's angle, through an iron socket on the stock
    ang = math.atan2(5.2, 5.0)
    d = Vector((math.cos(ang), 0, math.sin(ang)))
    mid = Vector((2.9, 0, 2.8))
    a, b = mid - d * 3.6, mid + d * 3.6
    # arc_solid runs along local y: rotate y onto d
    q = Vector((0, 1, 0)).rotation_difference(d).to_matrix().to_4x4()
    for (y0, y1, r0, r1, mat, bev) in ((.0, 7.2, .02, .11, w.OAK, .0), (.0, .55, .1, .15, w.IRON, .02),
                                       (2.9, 3.05, .1, .135, w.IRON, .01), (5.1, 5.25, .1, .135, w.IRON, .01),
                                       (7.05, 7.25, .02, .13, w.IRON, .02)):
        sub(m, lambda t, y0=y0, y1=y1, r0=r0, r1=r1, mat=mat, bev=bev:
            arc_solid(t, 0, TAU, r0, r1, y0, y1, mat, 12, bev=bev, plank=(mat == w.OAK)), Matrix.Translation(a) @ q)
    w.block(m, a.x - .25, a.x + .25, .22, .27, -.22, .22, mat=w.IRON, bev=.015, seg=1, back=False, tilt=0)  # socket plate
    for xx in (a.x - .18, a.x + .18):
        for yy in (-.15, .15):
            w.dome(m, (xx, yy, .27), (0, 0, 1), .035, .025, seg=6)
    return m


# ------------------------------------------------------------------ the crank

def gear(m, x0, x1, wy, zc, r, teeth):
    """A spur gear in the y-z plane at (wy, zc), x0..x1 thick: a rim with teeth, six spokes, a hub - iron."""
    for j in range(teeth):
        a = TAU * j / teeth
        sub(m, lambda t: w.block(t, x0 + .01, x1 - .01, r - .24, r, -.1, .1, mat=w.IRON, bev=.02, seg=1, back=False,
                                 tilt=0),
            Matrix.Translation((0, wy, zc)) @ Matrix.Rotation(-a, 4, "X"))
    sub(m, lambda t: arc_solid(t, 0, TAU, r - .38, r - .18, 0, x1 - x0, w.IRON, 48, bev=.015), along("x", (x0, wy, zc)))
    for j in range(6):
        a = TAU * j / 6 + .2
        sub(m, lambda t: w.block(t, x0 + .03, x1 - .03, .2, r - .3, -.08, .08, mat=w.IRON, bev=.015, seg=1, back=False,
                                 tilt=0),
            Matrix.Translation((0, wy, zc)) @ Matrix.Rotation(-a, 4, "X"))
    sub(m, lambda t: arc_solid(t, 0, TAU, .1, .3, -.06, x1 - x0 + .06, w.IRON, 16, bev=.02), along("x", (x0, wy, zc)))


def crank(m):
    """The crank stand beyond the screen (RK_A04's third piece): a tapered stone pedestal, two iron cheeks round the
    wheel's axle, the gear behind the wheel, and a chain from a sprocket on the axle up to the shaft over the screen
    (the builder's picture at DrumY + 2.8) on an iron post."""
    rng = random.Random(14)
    wy, wz = ZC, DZ                       # the wheel's axle (y, z)
    sz = DZ + 2.8                         # the shaft over the screen
    MX = Matrix(((0, 1, 0, 0), (-1, 0, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1)))   # wedge (lx, lz) outlines -> world (y = -lx, z)
    # pedestal: four tapering courses of rough stone, x -27 .. -24.9
    px0, px1, py0, py1 = -27.0, -24.9, wy - 1.5, wy + 1.5
    zs = (0.0, .3, .58, .84, 1.05)
    for c in range(4):
        z0, z1 = zs[c], zs[c + 1]
        ins = .07 * c
        cuts = [py0 + ins, wy - .5 + .35 * (c % 2), wy + .45 - .35 * (c % 2), py1 - ins]
        for ya, yb in zip(cuts, cuts[1:]):
            w.block(m, px0 + ins * .6, px1 - ins * .6, z0, z1, ya + .01, yb - .01, mat=w.STONE, bev=.06, seg=2, rng=rng,
                    back=False, tilt=.8)
    top = zs[-1] + .1
    w.block(m, px0 + .1, px1 - .1, zs[-1], top, py0 + .3, py1 - .3, mat=w.IRON, bev=.02, seg=1, back=False, tilt=0)
    for yy in (py0 + .45, py1 - .45):
        for xx in (px0 + .25, px1 - .25):
            w.dome(m, (xx, yy, top), (0, 0, 1), .06, .04, seg=6)
    # the cheeks: tapered iron plates holding the wheel's axle (x -26.05..-25.9 and -26.65..-26.5)
    for cx0 in (-26.05, -26.65):
        outline = [(-(wy - 1.1), top), (-(wy + 1.1), top), (-(wy + .32), wz + .42), (-(wy - .32), wz + .42)]
        sub(m, lambda t, cx0=cx0: w.wedge(t, outline, cx0, cx0 + .15, mat=w.IRON, bev=.025, seg=1, back=False, tilt=0), MX)
        sub(m, lambda t, cx0=cx0: arc_solid(t, 0, TAU, .08, .27, -.03, .18, w.IRON, 16, bev=.02), along("x", (cx0, wy, wz)))
        for yy in (wy - .8, wy + .8):
            w.block(m, cx0 - .1, cx0 + .25, top, top + .12, yy - .2, yy + .2, mat=w.IRON, bev=.015, seg=1, back=False, tilt=0)
    # the wheel's axle, the gear behind the wheel, the sprocket at the axle's west end
    sub(m, lambda t: arc_solid(t, 0, TAU, .02, .13, 0, 1.85, w.IRON, 12), along("x", (-27.2, wy, wz)))
    gear(m, -26.42, -26.24, wy, wz, 1.18, 22)
    # the chain: sprockets (r 0.45) on the axle and on the shaft, two runs of links and their wraps
    rs, cx = .45, (-27.15, -26.98)
    for zc in (wz, sz):
        gear(m, cx[0], cx[1], wy, zc, rs + .06, 10)
    for side in (-1, 1):
        yy = wy + side * (rs + .03)
        z = wz
        while z < sz - .05:
            w.block(m, cx[0] - .015, cx[1] + .015, z, z + .2, yy - .045, yy + .045, mat=w.IRON, bev=.02, seg=1, back=False,
                    tilt=0)
            z += .24
    for zc, a0 in ((sz, -math.pi * .5), (wz, math.pi * .5)):
        sub(m, lambda t, a0=a0: arc_solid(t, a0, a0 + math.pi, rs - .02, rs + .07, 0, cx[1] - cx[0] + .03, w.IRON, 10,
                                          bev=.01),
            along("x", (cx[0] - .015, wy, zc)) @ Matrix.Rotation(0, 4, "Y"))
    # the post holding the shaft's bearing: up from the base plate beside the chain, an arm over to the bearing
    py = wy + 1.0
    w.block(m, -27.2, -26.95, top, sz + .3, py - .12, py + .12, mat=w.IRON, bev=.03, seg=1, back=False, tilt=0)
    w.block(m, -27.2, -26.95, sz + .3, sz + .5, wy - .2, py + .12, mat=w.IRON, bev=.03, seg=1, back=False, tilt=0)
    w.block(m, -27.2, -26.95, sz, sz + .32, wy - .2, wy + .2, mat=w.IRON, bev=.02, seg=1, back=False, tilt=0)
    for zz in (top + .3, sz - .5):
        w.dome(m, (-26.95, py, zz), (1, 0, 0), .05, .035, seg=6)
    # the shaft over the screen (the builder's 6 x 0.25 x 0.25 at x -31.5 .. -25.5) with collars
    w.block(m, -31.5, -25.5, sz - .125, sz + .125, wy - .125, wy + .125, mat=w.IRON, bev=.03, seg=1, back=False, tilt=0)
    for xc in (-31.4, -28.2, -27.3, -25.6):
        sub(m, lambda t: arc_solid(t, 0, TAU, .1, .2, -.08, .08, w.IRON, 12, bev=.015), along("x", (xc, wy, sz)))
    # the wheel (3.2 m, 0.3 thick at x -25.75 .. -25.45): rim, eight spokes, hub
    wx0 = -25.75
    sub(m, lambda t: arc_solid(t, 0, TAU, 1.36, 1.6, 0, .3, w.IRON, 48, bev=.04), along("x", (wx0, wy, wz)))
    sub(m, lambda t: arc_solid(t, 0, TAU, .05, .34, -.08, .4, w.IRON, 16, bev=.04), along("x", (wx0, wy, wz)))
    for j in range(8):
        a = TAU * j / 8
        sub(m, lambda t: w.block(t, wx0 + .07, wx0 + .23, .3, 1.4, -.07, .07, mat=w.IRON, bev=.02, seg=1, back=False,
                                 tilt=0),
            Matrix.Translation((0, wy, wz)) @ Matrix.Rotation(-a, 4, "X"))
    for j in range(16):
        a = TAU * (j + .5) / 16
        n = Vector((0, math.sin(a), math.cos(a)))
        w.dome(m, Vector((wx0 + .3, wy, wz)) + n * 1.48, (1, 0, 0), .05, .035, seg=6)


def crank_handle():
    """The crank's handle (the builder's renderer, red when the scrubber changes hands): an oak grip out east from the
    wheel's rim on an iron pin; its pivot the builder's box centre."""
    m = w.Mesh()
    prof = [(.06, 0), (.13, .02), (.17, .2), (.18, .45), (.16, .7), (.13, .82), (.06, .85)]
    w.add_bm(m, k.lathe(prof, segments=12), w.OAK, Matrix.Translation((-.05, 0, 0)) @
             Matrix.Rotation(math.pi * .5, 4, "Y"), smooth=True)
    w.cylinder(m, (-.3, 0, 0), (.0, 0, 0), .07, seg=8)
    return m


# ------------------------------------------------------------------ the sinks

BASINS = 5
BASIN_L = (ref.LaneZ1 - ref.LaneZ0) / BASINS     # 8.2
COPE = .6


def sink_bay(rng):
    """One basin of the stone sinks, y 0 .. BASIN_L in its own frame (x the kitchen's): the ashlar front to the lane
    (x -34, smooth tight joints, no ledges: the sinks are not held), the coping round the basin, the basin's wet floor."""
    m = w.Mesh()
    top = ref.TableY
    cz = top - .8                                  # the coping's foot = the basin's floor
    courses = (0.0, .72, 1.44, 2.16, 2.88, cz)
    for c in range(len(courses) - 1):
        z0, z1 = courses[c], courses[c + 1]
        y = 0.0 if c % 2 == 0 else -.5
        while y < BASIN_L - .01:
            yb = min(BASIN_L, y + rng.uniform(.95, 1.45))
            if BASIN_L - yb < .5:
                yb = BASIN_L
            sub(m, lambda t, y=y, yb=yb, z0=z0, z1=z1: w.block(t, max(y, 0.0), yb, z0, z1, 0.0, .5, mat=w.STONE, bev=.1,
                                                                    seg=2, rng=rng, tilt=.4),
                Matrix(((0, -1, 0, SINK_X1), (1, 0, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1))))
            y = yb
    # coping: the front run (flush with the face), the back run by the wall, the cross piece at the bay's south end
    for (xa, xb, ya, yb) in ((SINK_X1 - COPE, SINK_X1, 0.0, BASIN_L), (SINK_X0, SINK_X0 + COPE, 0.0, BASIN_L),
                             (SINK_X0 + COPE, SINK_X1 - COPE, 0.0, .5)):
        y = ya
        n = max(1, int(round((yb - ya) / 1.6)))
        for i in range(n):
            y0, y1 = ya + (yb - ya) * i / n, ya + (yb - ya) * (i + 1) / n
            sub(m, lambda t, y0=y0, y1=y1, xa=xa, xb=xb: w.block(t, y0 + .015, y1 - .015, cz, top, -(xb - SINK_X1),
                                                                    -(xa - SINK_X1), mat=w.STONE, bev=.12, seg=3, rng=rng,
                                                                    back=False, tilt=.3),
                Matrix(((0, -1, 0, SINK_X1), (1, 0, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1))))
    # the basin's floor
    nb = 4
    for i in range(nb):
        y0, y1 = .5 + (BASIN_L - .5) * i / nb, .5 + (BASIN_L - .5) * (i + 1) / nb
        w.block(m, SINK_X0 + COPE, SINK_X1 - COPE, cz - .3, cz, y0 + .01, y1 - .01, mat=w.WETSTONE, bev=.04, seg=1,
                back=False, tilt=0)
    # a drain grate in the floor's middle
    w.block(m, -36.3, -35.7, cz, cz + .02, BASIN_L * .5 - .3, BASIN_L * .5 + .3, mat=w.IRON, bev=.01, seg=1, back=False,
            tilt=0)
    return m


def sink_end(m, rng):
    """The sink's end by the worktable: x -38..-34, y 61..69, up to 8 - ashlar on its seen faces, a coping slab."""
    y0, y1, top = ref.LaneZ1, ref.TableZ1, 8.0
    hts = (0, .72, 1.44, 2.16, 2.88, 3.6, 4.32, 5.04, 5.76, 6.48, 7.5)
    for c in range(len(hts) - 1):
        z0, z1 = hts[c], hts[c + 1]
        st = .5 * (c % 2)
        # the north face (y 69, facing +y): along x
        x = SINK_X0
        cuts = [SINK_X0, SINK_X0 + 1.1 + st, SINK_X0 + 2.4 + st * .4, SINK_X1]
        for a, b in zip(cuts, cuts[1:]):
            w.block(m, a + .01, b - .01, z0, z1, y1 - .5, y1, mat=w.STONE, bev=.1, seg=2, rng=rng, back=False, tilt=.4)
        # the east face (x -34) and the south face above the sink (y 61): along y and x
        if z1 > ref.TableY - .5:
            cuts = [y0, y0 + 1.2 + st, y0 + 2.5, y0 + 3.7 + st, y0 + 5.0, y0 + 6.2 + st * .3, y1 - .5]
            for a, b in zip(cuts, cuts[1:]):
                sub(m, lambda t, a=a, b=b: w.block(t, a + .01, b - .01, z0, z1, 0.0, .5, mat=w.STONE, bev=.1, seg=2,
                                                   rng=rng, tilt=.4),
                    Matrix(((0, -1, 0, SINK_X1), (1, 0, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1))))
            cuts = [SINK_X0, SINK_X0 + 1.7 - st, SINK_X1 - .5]
            for a, b in zip(cuts, cuts[1:]):
                w.block(m, a + .01, b - .01, z0, z1, y0, y0 + .5, mat=w.STONE, bev=.1, seg=2, rng=rng, tilt=.4)
    for i in range(3):
        a, b = y0 + (y1 - y0) * i / 3, y0 + (y1 - y0) * (i + 1) / 3
        w.block(m, SINK_X0 - .02, SINK_X1 + .02, top - .5, top, a + .01, b - .01, mat=w.STONE, bev=.14, seg=3, rng=rng,
                back=False, tilt=.2)


# ------------------------------------------------------------------ the screen

SCREEN_BAYS = 10
SCREEN_BAY = (ref.LaneZ1 - ref.LaneZ0) / SCREEN_BAYS   # 4.1


def screen_bay(rng):
    """One bay of the screen between the drums' lane and the cooks, y 0 .. 4.1 in its frame: rough stone like the sinks
    (concept C's low wall; RK_A04 has no screen), a frieze of glazed tiles under the coping (the builder's "tiled
    screen"), a rounded stone coping that reads as a top, not a hold."""
    m = w.Mesh()
    x0, x1 = SCREEN_X0, SCREEN_X1
    hts = (0.0, .72, 1.44, 2.16, 2.88, 3.55)
    for c in range(len(hts) - 1):
        z0, z1 = hts[c], hts[c + 1]
        st = .45 * (c % 2)
        cuts = [0.0, .9 + st, 2.0, 3.1 + st * .5, SCREEN_BAY]
        for ya, yb in zip(cuts, cuts[1:]):
            w.block(m, x0, x1, z0, z1, ya + .01, yb - .01, mat=w.STONE, bev=.09, seg=2, rng=rng, back=False, tilt=.4)
    for (a, b) in ((x0 - .03, x0 + .1), (x1 - .1, x1 + .03)):
        y = .02
        while y < SCREEN_BAY - .1:
            w.block(m, a, b, 3.58, 3.96, y, min(y + .38, SCREEN_BAY - .02), mat=w.GLAZE, bev=.025, seg=1, back=False,
                    tilt=0)
            y += .41
    w.block(m, x0 + .08, x1 - .08, 3.55, 4.0, 0.0, SCREEN_BAY, mat=w.SOOT, bev=0, seg=1, back=False, tilt=0)
    for ya, yb in ((0.0, 2.0), (2.0, SCREEN_BAY)):
        w.block(m, x0 - .06, x1 + .06, 3.98, ref.TableY, ya + .015, yb - .015, mat=w.STONE, bev=.17, seg=3, rng=rng,
                back=False, tilt=.2)
    return m


# ------------------------------------------------------------------ build

def build(collection=None):
    col = collection or bpy.data.collections.new("K1 scullery")
    if col.name not in bpy.context.scene.collection.children:
        bpy.context.scene.collection.children.link(col)
    objs = []
    dm, bm_ = drum().mesh("RK pot drum"), drum_bands().mesh("RK pot drum bands")
    for i in range(ref.Drums):
        p = Matrix.Translation((DX, ref.DrumStart(i) + L * .5, DZ))
        for name, me in (("RK pot drum %d" % (i + 1), dm), ("RK pot drum %d bands" % (i + 1), bm_)):
            ob = bpy.data.objects.new(name, me)
            col.objects.link(ob)
            ob.matrix_world = p
            objs.append(ob)
    objs.append(cradle().obj("RK drum cradle", col))
    brm = brush().mesh("RK scrubbing brush")
    for kk in range(ref.Drums - 1):
        ob = bpy.data.objects.new("RK scrubbing brush (gap %d)" % (kk + 1), brm)
        col.objects.link(ob)
        ob.matrix_world = Matrix.Translation((DX, ref.GapZ(kk), ref.DrumFloor + ref.BrushH * .5))
        objs.append(ob)
    cm = w.Mesh()
    crank(cm)
    objs.append(cm.obj("RK crank stand (wheel, gears, frame, shaft)", col))
    h = crank_handle().obj("RK crank handle", col)
    h.matrix_world = Matrix.Translation((-25.2, ZC, DZ + 1.2))
    objs.append(h)
    sm = sink_bay(random.Random(15)).mesh("RK stone sink basin")
    for b in range(BASINS):
        ob = bpy.data.objects.new("RK stone sink basin %d" % (b + 1), sm)
        col.objects.link(ob)
        ob.matrix_world = Matrix.Translation((0, ref.LaneZ0 + b * BASIN_L, 0))
        objs.append(ob)
    em = w.Mesh()
    sink_end(em, random.Random(16))
    objs.append(em.obj("RK sink's end by the worktable", col))
    scm = screen_bay(random.Random(17)).mesh("RK tiled screen bay")
    for b in range(SCREEN_BAYS):
        ob = bpy.data.objects.new("RK tiled screen bay %d" % (b + 1), scm)
        col.objects.link(ob)
        ob.matrix_world = Matrix.Translation((0, ref.LaneZ0 + b * SCREEN_BAY, 0))
        objs.append(ob)
    for o in objs:
        w._weighted(o)
    return objs


def only(objs, keep):
    for o in objs:
        o.hide_render = not any(s in o.name for s in keep)


def main():
    import rk_k1_room_walls as walls, rk_k1_dresser as dresser
    w.clear_scene()
    objs = build()
    uniq = {o.data.name: o for o in objs}
    print("[k1 scullery] %d objects, %d tris (unique)" % (len(objs), k.tris(uniq.values())))
    for name, o in uniq.items():
        print("   %-46s %6d tris" % (name, k.tris([o])))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "rk_k1_scullery.blend"))
    d1 = ref.DrumStart(0) + L * .5
    only(objs, ["drum 1", "cradle"])
    r = w.render(os.path.join(OUT, "scullery_drum.png"), (DX, d1, DZ), -35, 14, 15, size=(900, 800), lens=50)
    w.compare2(os.path.join(REF, "A04_drum.png"), r, os.path.join(OUT, "scullery_drum_compare.png"))
    only(objs, ["cradle", "drum 2", "drum 3"])
    r = w.render(os.path.join(OUT, "scullery_cradle.png"), (DX, ref.GapZ(1), .5), 60, 28, 9, size=(900, 600), lens=50)
    w.compare2(os.path.join(REF, "A04_cradle.png"), r, os.path.join(OUT, "scullery_cradle_compare.png"))
    only(objs, ["crank", "screen bay 5", "screen bay 4"])
    r = w.render(os.path.join(OUT, "scullery_crank.png"), (-26.2, ZC, 3.5), 70, 10, 13, size=(800, 900), lens=50)
    w.compare2(os.path.join(REF, "A04_crank.png"), r, os.path.join(OUT, "scullery_crank_compare.png"))
    only(objs, ["brush (gap 2)"])
    r = w.render(os.path.join(OUT, "scullery_brush.png"), (DX + 2.5, ref.GapZ(1), 2.6), -20, 8, 12, size=(700, 900), lens=50)
    w.compare2(os.path.join(REF, "A04_brush.png"), r, os.path.join(OUT, "scullery_brush_compare.png"))
    only(objs, ["sink"])
    r = w.render(os.path.join(OUT, "scullery_sink.png"), (-36.0, 50.0, 3.0), 120, 25, 14, size=(900, 800), lens=50)
    w.compare2(os.path.join(REF, "A04_sink.png"), r, os.path.join(OUT, "scullery_sink_compare.png"))
    for o in objs:
        o.hide_render = False
    walls.build()
    dresser.build()
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "rk_k1_scullery.blend"))
    a = w.render(os.path.join(OUT, "scullery_all.png"), (-31.0, 40.0, 3.0), 120, 32, 30, size=(1200, 900), lens=40)
    w.compare_n((os.path.join(REF, "C_drums.png"), a), os.path.join(OUT, "scullery_concept_compare.png"), trim_last=False)


if __name__ == "__main__":
    main()

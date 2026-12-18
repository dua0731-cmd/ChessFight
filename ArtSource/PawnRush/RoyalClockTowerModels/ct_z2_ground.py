"""Royal clock tower Z2 (ct-lower, R1098): the ground floor - the pendulum pit (RoyalClockTowerBuilder.GroundFloor), A02.

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python ct_z2_ground.py

  - the floors south (z 18..24) and north (48..54) of the pit, top 0: cream flagstones (relief tiles, one drawn stone of
    CT_Stone each) on a stone core;
  - the pit's rim (A02's rim): cushion coping stones flush with the floor, their round lip over the pit's wall; the pit's
    walls down to the sand in relief ashlar;
  - the sand at -1.5 (CT_Sand, a few centimetres of ripple);
  - the causeways east and west (1.6 m wide, x +-3, top 0): A02's causeway - a paved middle in staggered stones between
    two rows of larger edge stones (the sheet's raised kerb, kept flush here: a kerb would trip the feet), ashlar sides;
  - the weight wall (x +-0.4, z 18..48, up to 7) in relief ashlar, its pendulum slot (z 35.5..36.5) lined with A03's
    brass guide rails;
  - the weights' channels on the wall's west face (the builder's three pictures): A03's weight frame - oak posts and rails
    with gold bosses, brass guide rods, three little weights on chains.
Writes ct_z2_ground.blend, stills/z2/ground_*.png.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ct_kit as k   # noqa: E402
import ct_z2_common as z   # noqa: E402
import ct_z2_ref as R   # noqa: E402
import bpy   # noqa: E402
from mathutils import Matrix, Vector   # noqa: E402

TILE_T = .12      # a flagstone's thickness over the core
RIM_W = .55       # the coping's width (Blender y for the south / north rims)
# Rounding steps (R1098 lightening, 12-14): the coping's and the causeway kerbs' rounded edges. The first pass had 3 / 4;
# fewer steps were kept only where same-place before / after stills (the ct_lighten pixel test) showed no difference.
COPING_SEG = 3       # 3 -> 2 showed at the fixed close views (.97 % > .4 %): kept
KERB_SEG = 4         # 4 -> 3 showed (.99 % > .4 %): kept


def flagstones(m, x0, x1, y0, y1, top, seed, row=.75, lmin=.9, lmax=1.3, skip=()):
    """Relief flagstones over x0..x1, y0..y1 (rows along x), their top at `top`; skip: rectangles left out."""
    rng = random.Random(seed)
    y = y0
    while y < y1 - .05:
        h = min(row, y1 - y)
        if y1 - (y + h) < row * .4:
            h = y1 - y
        x = x0 + rng.uniform(-.4, 0)
        while x < x1 - .02:
            L = rng.uniform(lmin, lmax)
            a, b = max(x, x0), min(x + L, x1)
            if x1 - b < .3:
                b = x1
            ok = all(b <= s[0] or a >= s[1] or y + h <= s[2] or y >= s[3] for s in skip)
            if ok and b - a > .1:
                z.relief(m, a + .015, b - .015, y + .015, y + h - .015, top - TILE_T, top, (0, 0, 1), bev=.03)
            x += L
        y += h


def core(m, x0, x1, y0, y1, z0, z1):
    z.box(m, x0, x1, y0, y1, z0, z1, "stone", bev=0)


def bed(m, x0, x1, y0, y1):
    """The flagstones' joint bed (12-16): the cream core's top showed in the joints as light lines - a dark mortar sheet
    1 cm over it, inside the flags (only the joints show it)."""
    z.box(m, x0, x1, y0, y1, -TILE_T + .02, -TILE_T + .03, "mortar", bev=0)


def coping(m, axis, a0, a1, face, out, top, seed, depth=RIM_W, h=.32, lmin=.8, lmax=1.1):
    """A02's rim: cushion stones along `axis` from a0 to a1, top flush at `top`, their lip `.05` over the pit wall at
    `face` towards out (+1 / -1)."""
    rng = random.Random(seed)
    a = a0
    while a < a1 - .05:
        L = rng.uniform(lmin, lmax)
        b = min(a + L, a1)
        if a1 - b < lmin * .5:
            b = a1
        f0, f1 = (face - depth, face + .05) if out > 0 else (face - .05, face + depth)
        if axis == "x":
            z.box(m, a + .02, b - .02, f0, f1, top - h, top, "stone", bev=.07, seg=COPING_SEG, uv="stone")
        else:
            z.box(m, f0, f1, a + .02, b - .02, top - h, top, "stone", bev=.07, seg=COPING_SEG, uv="stone")
        a = b


def floor_field(m, x0, x1, y0, y1, seed, rims=()):
    """A floor slab (Blender x0..x1, y0..y1) at 0 with flagstones; rims: (edge, ...) where the pit's coping runs:
    'n' / 's' edges (along x)."""
    core(m, x0, x1, y0, y1, R.Deep, -TILE_T + .02)
    bed(m, x0, x1, y0, y1)
    fy0 = y0 + (RIM_W if "s" in rims else 0)
    fy1 = y1 - (RIM_W if "n" in rims else 0)
    flagstones(m, x0, x1, fy0, fy1, 0.0, seed)
    if "n" in rims:
        coping(m, "x", x0, x1, y1, +1, 0.0, seed + 1)
    if "s" in rims:
        coping(m, "x", x0, x1, y0, -1, 0.0, seed + 2)


def pit_wall(m, axis, a0, a1, face, out, seed, top=-.32, bottom=None):
    """The pit's wall under the coping: relief ashlar from the sand to the coping."""
    bottom = R.SandY - .1 if bottom is None else bottom
    z.ashlar(m, axis, a0, a1, bottom, top, face, out, seed, course_h=.62, lmin=.7, lmax=1.3, depth=.05)


def causeway(m, xc, y0, y1, seed, ends=True):
    """A02's causeway: x xc +- 0.8, y0..y1, top 0: the paved middle between two rows of edge stones, ashlar sides down
    to the sand."""
    h = R.CausewayHalf
    core(m, xc - h + .05, xc + h - .05, y0, y1, R.SandY - .1, -TILE_T + .02)
    bed(m, xc - h + .36, xc + h - .36, y0, y1)
    rng = random.Random(seed)
    # edge stones (the sheet's kerb, flush)
    for side in (-1, 1):
        y = y0
        while y < y1 - .05:
            L = rng.uniform(.75, 1.05)
            b = min(y + L, y1)
            if y1 - b < .4:
                b = y1
            xa, xb = (xc - h, xc - h + .34) if side < 0 else (xc + h - .34, xc + h)
            z.box(m, xa + .01, xb - .01, y + .015, b - .015, -.36, 0.0, "stone", bev=.11, seg=KERB_SEG, uv="stone")
            y = b
    # the middle: two stones across, staggered
    flagstones_y(m, xc - h + .36, xc + h - .36, y0, y1, seed + 3)
    # the sides
    for side in (-1, 1):
        z.ashlar(m, "y", y0, y1, R.SandY - .1, -.36, xc + side * h, side, seed + 5 + side, course_h=.6, lmin=.7,
                 lmax=1.2, depth=.04)


def flagstones_y(m, x0, x1, y0, y1, seed):
    rng = random.Random(seed)
    xm = (x0 + x1) / 2
    for i, (a, b) in enumerate(((x0, xm), (xm, x1))):
        y = y0 + (.0 if i == 0 else -.35)
        while y < y1 - .02:
            L = rng.uniform(.55, .8)
            p, q = max(y, y0), min(y + L, y1)
            if q - p > .1:
                z.relief(m, a + .015, b - .015, p + .015, q - .015, -TILE_T, 0.0, (0, 0, 1), bev=.025)
            y += L


def sand(m, x0, x1, y0, y1, seed):
    """The pit's sand at SandY with a few centimetres of ripple (CT_Sand)."""
    import bmesh
    rng = random.Random(seed)
    bm = bmesh.new()
    nx, ny = max(2, int((x1 - x0) / .5)), max(2, int((y1 - y0) / .5))
    vs = []
    for j in range(ny + 1):
        row = []
        for i in range(nx + 1):
            x = x0 + (x1 - x0) * i / nx
            y = y0 + (y1 - y0) * j / ny
            edge = min(i, nx - i, j, ny - j)
            hz = 0.0 if edge == 0 else (.06 * math.sin(x * 1.3 + math.sin(y * .7) * 1.6) + .035 * math.sin(y * 2.1 + x * .6)
                                        + .02 * math.sin(x * 4.1 - y * 3.3) + rng.uniform(-.01, .01))
            row.append(bm.verts.new((x, y, R.SandY + hz)))
        vs.append(row)
    for j in range(ny):
        for i in range(nx):
            bm.faces.new((vs[j][i], vs[j][i + 1], vs[j + 1][i + 1], vs[j + 1][i]))
    z.planar_uvs(bm)
    m.append(bm, "sand", "keep")


# ------------------------------------------------------------------ the weight wall and its channels

def weight_wall(m, y0, y1, slot, z0, z1, seed):
    """x +-0.4, Blender y0..y1, z0..z1, the slot (s0, s1) open: a stone core, relief ashlar both faces, quoined ends at
    the slot and the north end, A03's brass guide rails up the slot's jambs."""
    hw = R.WeightWallHalf - .05
    s0, s1 = slot
    for a, b in ((y0, s0), (s1, y1)):
        core(m, -hw, hw, a, b, z0, z1)
    for side in (-1, 1):
        z.ashlar(m, "y", y0, y1, z0, z1, side * hw, side, seed + side, course_h=.6, lmin=.8, lmax=1.5, depth=.06,
                 skip=[(s0, s1)])
    # the jambs (the slot's faces) and the north end: quoins across the wall's thickness
    rng = random.Random(seed + 9)
    for yf, out in ((s0, +1), (s1, -1), (y1, +1)):
        zz = z0
        i = 0
        while zz < z1 - .05:
            h = min(.6, z1 - zz)
            if yf == s0:
                y_a, y_b = yf - .06, yf + .0
            elif yf == s1:
                y_a, y_b = yf - .0, yf + .06
            else:
                y_a, y_b = yf - .0, yf + .06
            ya, yb = (yf - .02, yf + .06) if out > 0 else (yf - .06, yf + .02)
            z.relief(m, -hw - .06, hw + .06, ya, yb, zz + .015, zz + h - .015, (0, out, 0), bev=.035)
            zz += h
            i += 1
    # A03's "weight slot": brass rails along the wall's top edges, both faces, each run held by brackets and capped
    for side in (-1, 1):
        x = side * (hw + .06)
        for a, b in ((y0 + .1, s0 - .1), (s1 + .1, y1 - .1)):
            z.cyl(m, (x, a, z1 - .12), (x, b, z1 - .12), .065, "brass", seg=14)
            for yy in (a, b):
                z.ball(m, (x, yy, z1 - .12), .085, "brass", seg=12)
            n = max(1, int((b - a) / 2.2))
            for i in range(n + 1):
                yy = a + .25 + (b - a - .5) * i / n
                z.box(m, x - side * .08, x + side * .03 if side > 0 else x + .08, yy - .07, yy + .07, z1 - .2, z1 - .04, "brass",
                      bev=.02) if side > 0 else z.box(m, x - .03, x + .08, yy - .07, yy + .07, z1 - .2, z1 - .04, "brass", bev=.02)
    # A03's brass guide rails up each jamb, on both faces, held by brackets
    for yf, d in ((s0, +1), (s1, -1)):
        for side in (-1, 1):
            x = side * (hw + .02)
            y = yf + d * .14
            z.cyl(m, (x, y, z0 + .2), (x, y, z1 - .1), .05, "brass", seg=12)
            for zb in (z0 + .5, (z0 + z1) / 2, z1 - .6):
                z.box(m, x - .06, x + .06, y - .09, y + .09, zb - .07, zb + .07, "brass", bev=.02)
                z.dome(m, (x + side * .06, y, zb), (side, 0, 0), .035, .025, "gold", seg=8)
            for zb in (z0 + .2, z1 - .1):
                z.ball(m, (x, y, zb), .07, "brass", seg=12)


def weight_frame(m, x_face, yc, z0, z1, width=1.2, seed=0, weights=True):
    """A03's weight frame standing on the wall's west face (x_face, out towards -x): oak posts and top / bottom rails,
    corner blocks with gold bosses, brass guide rods inside the posts, three little weights on brass chains."""
    rng = random.Random(seed)
    d0, d1 = x_face - .16, x_face + .02            # depth: out of the wall face
    hw = width / 2
    post = .16
    for s in (-1, 1):
        y_in, y_out = yc + s * (hw - post), yc + s * hw
        z.box(m, d0, d1, min(y_in, y_out), max(y_in, y_out), z0 + .12, z1 - .12, "wood", bev=.025, grain=(0, 0, 1))
    for zz in (z0, z1 - .2):
        z.box(m, d0 - .02, d1, yc - hw - .02, yc + hw + .02, zz, zz + .2, "wood", bev=.03, grain=(0, 1, 0))
    # corner blocks with bosses
    for s in (-1, 1):
        for zz in (z0 + .1, z1 - .1):
            z.box(m, d0 - .04, d1, yc + s * hw - .11, yc + s * hw + .11, zz - .12, zz + .12, "wood", bev=.035, seg=2)
            z.dome(m, (d0 - .04, yc + s * hw, zz), (-1, 0, 0), .045, .03, "gold", seg=10)
    # brass guide rods with collars
    for s in (-1, 1):
        y = yc + s * (hw - post - .05)
        z.cyl(m, (d0 + .06, y, z0 + .2), (d0 + .06, y, z1 - .2), .028, "brass", seg=10)
        for zz in (z0 + .45, z1 - .45):
            z.tube(m, (d0 + .06, y, zz - .04), (d0 + .06, y, zz + .04), .02, .045, "brass", seg=12)
    if not weights:
        return
    # three little weights on chains from the top rail
    for i, (dy, hang) in enumerate(((-.27, .42), (0.0, .58), (.27, .36))):
        y = yc + dy * width / 1.2
        ztop = z1 - .2
        zw = ztop - (z1 - z0) * hang
        x = d0 + .02
        z.chain(m, (x, y, ztop), (x, y, zw + .33), "gold", link=.11, wire=.016, seg=4, segs=8)
        z.torus(m, (x, y, zw + .3), (0, 1, 0), .04, .012, "brass", seg=12, rseg=6)
        z.lathe(m, [(0, -.24), (.05, -.24), (.08, -.22), (.085, -.18), (.085, .16), (.07, .2), (.04, .23), (.02, .26),
                    (0, .27)], "brass", Matrix.Translation((x, y, zw)), seg=16)
        for zr in (-.17, .14):
            z.tube(m, (x, y, zw + zr - .015), (x, y, zw + zr + .015), .08, .093, "brass", seg=16)


# ------------------------------------------------------------------ the whole floor

def build():
    col = z.collection("ground floor")
    objs = []
    # the floors
    m = z.Mesh()
    floor_field(m, R.X0, R.X1, R.Z0, R.PitZ0, 11, rims=("n",))
    floor_field(m, R.X0, R.X1, R.PitZ1, R.Z1, 12, rims=("s",))
    objs.append(m.obj("Z2 ground floor flagstones", col))
    # the pit's walls (south face at y 24 looking north, north face at 48 looking south)
    m = z.Mesh()
    pit_wall(m, "x", R.X0, R.X1, R.PitZ0, +1, 21)
    pit_wall(m, "x", R.X0, R.X1, R.PitZ1, -1, 22)
    objs.append(m.obj("Z2 pit walls", col))
    # the sand
    m = z.Mesh()
    sand(m, R.X0, R.X1, R.PitZ0 + .02, R.PitZ1 - .02, 5)
    objs.append(m.obj("Z2 sand pit", col))
    # the causeways
    for xc, name in ((R.CausewayX, "east"), (-R.CausewayX, "west")):
        m = z.Mesh()
        causeway(m, xc, R.PitZ0 + .05, R.PitZ1 - .05, 31 if xc > 0 else 32)
        objs.append(m.obj("Z2 causeway (%s)" % name, col))
    # the weight wall
    m = z.Mesh()
    weight_wall(m, R.Z0, R.PitZ1, (R.SlotZ0, R.SlotZ1), R.SandY, R.WeightWallTop, 41)
    objs.append(m.obj("Z2 weight wall", col))
    # the weights' channels (the builder: x -0.46, z = the drums' middles, 33.5 for the middle one, y 0..7)
    m = z.Mesh()
    for i in range(R.Drums):
        zm = R.DrumMid(i)
        zc = 33.5 if 35 < zm < 37 else zm
        weight_frame(m, -R.WeightWallHalf - .04, zc, 0.0, R.WeightWallTop, seed=i)
    objs.append(m.obj("Z2 weight channels", col))
    return objs


def samples():
    """The sheet's pieces on their own, beside the tower (x 60..), for the compare stills."""
    out = {}
    ox = 60.0
    # A02 rim, straight: a short run of the pit's edge - floor, coping, wall, sand
    col = z.collection("sample rim straight")
    m = z.Mesh()
    core(m, ox, ox + 3.4, 0, 1.0, -1.0, -TILE_T + .02)
    flagstones(m, ox, ox + 3.4, 0, 1.0 - RIM_W, 0.0, 3)
    coping(m, "x", ox, ox + 3.4, 1.0, +1, 0.0, 4)
    pit_wall(m, "x", ox, ox + 3.4, 1.0, +1, 5, bottom=-1.0)
    sand(m, ox, ox + 3.4, 1.0, 3.2, 1)
    out["rim_straight"] = (m.obj("Z2 sample rim", col), col)
    # A02 rim corner: the pit's corner (east end of the south rim meeting a causeway's side)
    col = z.collection("sample rim corner")
    m = z.Mesh()
    ox2 = 70.0
    core(m, ox2, ox2 + 3, 0, 1.0, -1.0, -TILE_T + .02)
    flagstones(m, ox2, ox2 + 3, 0, 1.0 - RIM_W, 0.0, 6)
    coping(m, "x", ox2, ox2 + 3, 1.0, +1, 0.0, 7)
    pit_wall(m, "x", ox2, ox2 + 1.4, 1.0, +1, 8, bottom=-1.0)
    causeway(m, ox2 + 2.2, 1.0, 3.6, 9)
    sand(m, ox2, ox2 + 1.4, 1.0, 3.6, 2)
    out["rim_corner"] = (m.obj("Z2 sample rim corner", col), col)
    # A02 causeway: a 4 m piece
    col = z.collection("sample causeway")
    m = z.Mesh()
    causeway(m, 80.0, 0, 4.5, 10)
    sand(m, 78.5, 81.5, 0, 4.5, 3)
    out["causeway"] = (m.obj("Z2 sample causeway", col), col)
    # A03 weight frame
    col = z.collection("sample weight frame")
    m = z.Mesh()
    weight_frame(m, 90.0, 0.0, 0.0, 1.9, width=1.3, seed=1)
    out["weight_frame"] = (m.obj("Z2 sample weight frame", col), col)
    # A03 weight slot: a short piece of the weight wall either side of its slot
    col = z.collection("sample weight slot")
    m = z.Mesh()
    weight_wall(m, -2.0, 2.4, (0.0, 1.0), 0.0, 1.8, 2)
    for o in m.bm.verts:
        o.co.x += 100.0
    out["weight_slot"] = (m.obj("Z2 sample weight slot", col), col)
    return out


def stills(objs, smp):
    k.preview_materials()
    S = z.OUT
    shots = [  # (name, collection, target, yaw, pitch, dist, ref)
        ("rim_straight", (61.7, 1.5, -.5), 25, 32, 8.5, "A02_rim_straight"),
        ("rim_corner", (71.6, 1.8, -.5), 30, 32, 8.5, "A02_rim_corner"),
        ("causeway", (80.0, 2.25, -.6), 35, 30, 9.0, "A02_causeway"),
        ("weight_frame", (89.9, 0.0, .95), -60, 8, 5.2, "A03_weight_frame"),
        ("weight_slot", (100.0, .3, .8), 55, 25, 7.0, "A03_weight_slot"),
    ]
    for name, tgt, yaw, pitch, dist, ref in shots:
        z.only("sample " + name.replace("_", " "))
        png = os.path.join(S, "ground_%s.png" % name)
        z.still(png, tgt, yaw, pitch, dist)
        z.compare(os.path.join(z.REF, ref + ".png"), png, os.path.join(S, "ground_%s_compare.png" % name))
    # the whole floor from the south-east, high (concept A's side)
    z.only("ground floor")
    png = os.path.join(S, "ground_all.png")
    z.still(png, (0, 34, 1), 0, 24, 58, size=(1500, 700), lens=50)
    z.compare(os.path.join(z.REF, "C_ground_floor.png"), png, os.path.join(S, "ground_all_compare.png"))
    z.show_all()


if __name__ == "__main__":
    z.clear_scene()
    objs = build()
    smp = samples()
    z.report(objs, "ground floor")
    for o in objs:
        print("   ", o.name, k.tris([o]))
    stills(objs, smp)
    for c in bpy.data.collections:
        if c.name.startswith("Z2 sample"):
            for o in list(c.objects):
                bpy.data.objects.remove(o, do_unlink=True)
            bpy.data.collections.remove(c)
    z.save("ct_z2_ground.blend")

"""Royal clock tower Z2 (ct-lower, R1098): the stair in three flights up the south wall (RoyalClockTowerBuilder.Stair),
A02 - and the shared pieces the oil store's loft stair and the machine room use (flight, deck, balustrade).

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python ct_z2_stair.py

The game walks a flight as a 1 : 3 slope (real risers trip the ragdoll's feet; A02 README): the steps here are a look
only - each step's top is the slope's height at its middle, so the step edges stand at most ~0.1 m off the walked slope.
  - a flight: A02's stair - cream stone steps under honey oak treads (the stone shows at the outer end), on a stone
    slab 0.5 under the slope (its soffit and stringer faces in CT_Stone);
  - the landings and the south platform: A02's landing / floor - an oak deck, its planks across, a border frame with gold
    rivets, on A02's stone corbels (landing A on two stone posts where the builder has its posts);
  - the rails (the builder's 0.15 rails, 1.2 high): A02's rail - oak newels with brass ball finials and gold shoes, an oak
    handrail and bottom rail, turned oak balusters;
  - the south platform's two iron hangers up to the bell frame (18.5), brass collars.
Writes ct_z2_stair.blend, stills/z2/stair_*.png.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ct_kit as k   # noqa: E402
import ct_z2_common as z   # noqa: E402
import ct_z2_ref as R   # noqa: E402
import bpy   # noqa: E402
from mathutils import Matrix, Vector   # noqa: E402

STEP_RISE = .2


def _frame(foot, head):
    F, H = Vector(foot), Vector(head)
    d = H - F
    a = Vector((d.x, d.y, 0)).normalized()
    s = a.cross(Vector((0, 0, 1)))
    rot = Matrix((a, s, Vector((0, 0, 1)))).transposed().to_4x4()
    return F, a, s, rot, Vector((d.x, d.y, 0)).length, d.z


def flight(m, foot, head, width, seed=0, stone_end=+1, slab=.5):
    """foot / head: Blender points on the walked slope (the middle of its foot and head). stone_end: which side (+1 / -1
    along s = a x up) shows the stone ends of the steps (the open side); the other is against a wall or the rail."""
    F, a, s, rot, L, rise = _frame(foot, head)
    n = max(2, round(rise / STEP_RISE))
    run, dr = L / n, rise / n
    hw = width / 2
    P = lambda t, u, h: F + a * t + s * u + Vector((0, 0, h))
    rng = random.Random(seed)
    # the slab under the steps: a sloped stone beam, its top 0.3 under the slope, its soffit `slab` under it. (12-20, the
    # user: "여기 뭔가 텍스쳐만 붙여 놓은 것 같아") laid as real stones along the slope, 0.8 - 1.1 m each with a joint,
    # each face on one drawn stone of CT_Stone - one beam under planar UVs showed the tile's drawn stones on the slant
    slab_stones(m, F, a, s, L, rise, hw, slab, seed)
    import bmesh
    # the steps: a stone block under each, an oak tread on it across the whole width (12-16: the open side's stone now
    # is the string below; the treads' ends stopping 0.24 short read as thin slivers over pillow-like step ends)
    for i in range(n):
        t0, t1 = i * run, (i + 1) * run
        top = (i + .5) * dr
        tc = (t0 + t1) / 2
        bot = i * dr - .3
        bm = bmesh.new()                     # (12-16) every face on the middle of a drawn stone: plain dressed stone,
        bmesh.ops.create_cube(bm, size=1.0)  # never the drawn rim (a whole drawn stone per face read as a pillow)
        size = (run - .015, width - .02, top - .055 - bot)
        bmesh.ops.scale(bm, vec=size, verts=bm.verts)
        z.bevel_bm(bm, .03, 1, edges=list(bm.edges))
        z.stone_uvs(bm, fill=.5)
        # (12-16, the user's second picture) rot's axes (a, s = a x up, up) are left-handed: a plain transform turned the
        # block inside out, Unity culled it and the slab's top showed between the treads - z.place keeps it outward
        z.place(bm, Matrix.Translation(P(tc, 0, (top - .055 + bot) / 2)) @ rot)
        m.append(bm, "stone", "keep")
        c = P(tc - .02, 0, top - .03)
        z.obox(m, c, (run + .03, width - .04, .06), "wood", mx_rot=rot, bev=.018, seg=2, grain=s)
    string(m, F, a, s, L, rise, hw, stone_end, slab, seed, dr)
    return F, a, s, L, rise


SLAB_JOINT = .02


def slab_stones(m, F, a, s, L, rise, hw, slab, seed):
    """The sloped slab under a flight as stones along it (local x = t along the run, y = up, z = across)."""
    import bmesh
    rng = random.Random(seed * 53 + 3)
    h = lambda t: t * rise / L
    to_world = Matrix.Translation(F) @ Matrix((a, Vector((0, 0, 1)), s)).transposed().to_4x4()
    cuts, t = [0.0], 0.0
    while t < L - .05:
        t = min(L, t + rng.uniform(.8, 1.1))
        if L - t < .45:
            t = L
        cuts.append(t)
    for ta, tb in zip(cuts, cuts[1:]):
        ta2, tb2 = ta + (SLAB_JOINT * .5 if ta > 0 else 0.0), tb - (SLAB_JOINT * .5 if tb < L else 0.0)
        outline = [(ta2, h(ta2) - slab), (tb2, h(tb2) - slab), (tb2, h(tb2) - .28), (ta2, h(ta2) - .28)]
        bm = k.prism(outline, -hw, hw)
        z.bevel_bm(bm, .035, 2, angle=30)
        uvl = bm.loops.layers.uv.get("UVMap") or bm.loops.layers.uv.new("UVMap")
        r = z.STONE_RECTS[rng.randrange(len(z.STONE_RECTS))]
        for f in bm.faces:
            nz, ny = abs(f.normal.z), abs(f.normal.y)
            for l in f.loops:
                p = l.vert.co
                su = (p.x - ta2) / max(tb2 - ta2, 1e-6)
                if nz > .7:                                   # the sides: along the slope, up the slab's depth
                    sv = (p.y - (h(p.x) - slab)) / max(slab - .28, 1e-6)
                elif ny > .5:                                 # the soffit and the top: along, across
                    sv = (p.z + hw) / max(2 * hw, 1e-6)
                else:                                         # the ends
                    su, sv = (p.z + hw) / max(2 * hw, 1e-6), (p.y - (h(p.x) - slab)) / max(slab - .28, 1e-6)
                su, sv = .5 + (su - .5) * .95, .5 + (sv - .5) * .95
                l[uvl].uv = (r[0] + su * (r[2] - r[0]), r[1] + sv * (r[3] - r[1]))
        bm.transform(to_world)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        m.append(bm, "stone", "keep")


STRING_T, STRING_JOINT = .05, .015


def string(m, F, a, s, L, rise, hw, side, slab, seed, dr):
    """The open side's cut string (12-16, the user: the stair looked odd - pillow-like step ends over a slab whose face
    cut the wall tile's drawn stones on the slant): long dressed stones along the slope from just under the slab's soffit
    up to the steps' inner corners (the line under the sawtooth, dr / 2 + 0.055 under the walked slope), 3 cm proud of
    the step ends on the open side; over it the steps' ends (plain stone) and the oak treads' ends read as the steps.
    Each stone takes one drawn stone of CT_Stone along its own slant (the rect sheared with it), so no drawn joint
    crosses it."""
    import bmesh
    rng = random.Random(seed * 31 + 7)
    h = lambda t: t * rise / L
    bot = lambda t: h(t) - slab - .02
    top = lambda t: h(t) - dr * .5 - .055
    u0, u1 = (hw - .03, hw + STRING_T - .03) if side > 0 else (-hw - STRING_T + .03, -hw + .03)
    to_world = Matrix.Translation(F) @ Matrix((a, Vector((0, 0, 1)), s)).transposed().to_4x4()
    cuts, t = [0.0], 0.0
    while t < L - .05:
        t = min(L, t + rng.uniform(.7, 1.0))
        if L - t < .4:
            t = L
        cuts.append(t)
    for ta, tb in zip(cuts, cuts[1:]):
        ta2, tb2 = ta + (STRING_JOINT * .5 if ta > 0 else 0.0), tb - (STRING_JOINT * .5 if tb < L else 0.0)
        outline = [(ta2, bot(ta2)), (tb2, bot(tb2)), (tb2, top(tb2)), (ta2, top(ta2))]
        bm = k.prism(outline, u0, u1)           # local x = t, y = up, z = u
        z.bevel_bm(bm, .04, 2, angle=30)
        uvl = bm.loops.layers.uv.get("UVMap") or bm.loops.layers.uv.new("UVMap")
        r = z.STONE_RECTS[rng.randrange(len(z.STONE_RECTS))]
        for f in bm.faces:
            for l in f.loops:
                p = l.vert.co
                su = (p.x - ta2) / max(tb2 - ta2, 1e-6)
                sv = (p.y - bot(p.x)) / max(top(p.x) - bot(p.x), 1e-6)
                su, sv = .5 + (su - .5) * .97, .5 + (sv - .5) * .97
                l[uvl].uv = (r[0] + su * (r[2] - r[0]), r[1] + sv * (r[3] - r[1]))
        bm.transform(to_world)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        m.append(bm, "stone", "keep")


def deck(m, x0, x1, y0, y1, top, thick, seed=0, plank_dir="x", rivets=True, under=True):
    """A02's deck: oak planks (running along plank_dir) in a border frame with gold rivets; the frame's band is the
    deck's thickness."""
    rng = random.Random(seed)
    b = .16                                  # the border frame's width
    # the frame
    for (a0, a1, c0, c1) in ((x0, x1, y0, y0 + b), (x0, x1, y1 - b, y1)):
        z.box(m, a0, a1, c0, c1, top - thick, top, "wood", bev=.03, seg=2, grain=(1, 0, 0))
    for (a0, a1, c0, c1) in ((x0, x0 + b, y0 + b, y1 - b), (x1 - b, x1, y0 + b, y1 - b)):
        z.box(m, a0, a1, c0, c1, top - thick, top, "wood", bev=.03, seg=2, grain=(0, 1, 0))
    # the planks
    pw = .3
    if plank_dir == "x":
        y = y0 + b
        while y < y1 - b - .02:
            yb = min(y + pw, y1 - b)
            x = x0 + b - rng.uniform(0, 1.2)
            while x < x1 - b:
                L = rng.uniform(1.4, 2.4)
                xa, xb = max(x, x0 + b), min(x + L, x1 - b)
                if xb - xa > .15:
                    z.relief(m, xa + .006, xb - .006, y + .008, yb - .008, top - .1, top - .005, (0, 0, 1), "wood",
                             bev=.014, uv="planar", grain=(1, 0, 0))
                x += L
            y = yb
    else:
        x = x0 + b
        while x < x1 - b - .02:
            xb = min(x + pw, x1 - b)
            y = y0 + b - rng.uniform(0, 1.2)
            while y < y1 - b:
                L = rng.uniform(1.4, 2.4)
                ya, yb = max(y, y0 + b), min(y + L, y1 - b)
                if yb - ya > .15:
                    z.relief(m, x + .008, xb - .008, ya + .006, yb - .006, top - .1, top - .005, (0, 0, 1), "wood",
                             bev=.014, uv="planar", grain=(0, 1, 0))
                y += L
            x = xb
    if under:
        z.box(m, x0 + .05, x1 - .05, y0 + .05, y1 - .05, top - thick + .02, top - .1, "wood", bev=0, grain=(1, 0, 0))
    if rivets:
        for x in (x0 + b / 2, x1 - b / 2):
            for y in (y0 + b / 2, y1 - b / 2):
                z.dome(m, (x, y, top), (0, 0, 1), .05, .028, "gold", seg=10)
        # rivets along the band's outer faces
        for y, nrm in ((y0, -1), (y1, 1)):
            n = max(1, int((x1 - x0) / .7))
            for i in range(n + 1):
                z.dome(m, (x0 + .2 + (x1 - x0 - .4) * i / n, y, top - thick / 2), (0, nrm, 0), .04, .025, "gold", seg=8)
        for x, nrm in ((x0, -1), (x1, 1)):
            n = max(1, int((y1 - y0) / .7))
            for i in range(n + 1):
                z.dome(m, (x, y0 + .2 + (y1 - y0 - .4) * i / n, top - thick / 2), (nrm, 0, 0), .04, .025, "gold", seg=8)


def corbel(m, x, y, z_top, out, depth=.7, width=.6, height=1.1):
    """A02's stone corbel under a deck: a scroll out of the wall (out: unit horizontal into the room) - a cap stone,
    the body's front curving in (a concave quarter round) down to a narrow foot - in two stones."""
    o = Vector(out).normalized()
    side = Vector((-o.y, o.x, 0))
    rot = Matrix((o, side, Vector((0, 0, 1)))).transposed().to_4x4()
    # local frame: x out of the wall, y across, z up; outline in (x, z), extruded across y
    to_world = Matrix.Translation((x, y, z_top)) @ rot @ Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
    cap = .2
    z.prism(m, [(0, -cap), (depth, -cap), (depth, 0), (0, 0)], -width / 2 - .04, width / 2 + .04, "stone", to_world,
            bev=.04, seg=2)
    curve = [(depth - .06, -cap - .02)]
    for i in range(1, 9):
        a_ = math.pi / 2 * i / 8
        curve.append((depth * .3 + (depth - .06 - depth * .3) * math.cos(a_), -cap - .02 - (height - cap - .3) * math.sin(a_)))
    outline = [(0, -cap - .02)] + curve + [(depth * .3, -height), (0, -height)]
    z.prism(m, outline, -width / 2, width / 2, "stone", to_world, bev=.035, seg=2, angle=40)
    # a joint line: the lower stone
    z.prism(m, [(0, -height - .02), (depth * .34, -height - .02), (depth * .34, -height + .32), (0, -height + .32)],
            -width / 2 - .01, width / 2 + .01, "stone", to_world, bev=.03, seg=2)


def newel(m, p, h=R.Rail, w=.16):
    x, y, zb = p
    z.box(m, x - w / 2, x + w / 2, y - w / 2, y + w / 2, zb, zb + h, "wood", bev=.025, seg=2, grain=(0, 0, 1))
    z.box(m, x - w / 2 - .03, x + w / 2 + .03, y - w / 2 - .03, y + w / 2 + .03, zb, zb + .12, "gold", bev=.02)
    z.box(m, x - w / 2 - .03, x + w / 2 + .03, y - w / 2 - .03, y + w / 2 + .03, zb + h - .07, zb + h + .02, "gold",
          bev=.02)
    z.lathe(m, [(0, 0), (.05, 0), (.05, .03)], "brass", Matrix.Translation((x, y, zb + h + .02)), seg=12)
    z.ball(m, (x, y, zb + h + .15), .12, "brass", seg=16)


def balustrade(m, p0, p1, h=R.Rail, spacing=.3, post_every=2.2, posts=(True, True)):
    """A02's rail from p0 to p1 (Blender points on the walked face under the rail's middle line)."""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    Lh = Vector((d.x, d.y, 0)).length
    a = Vector((d.x, d.y, 0)).normalized()
    nseg = max(1, math.ceil(Lh / post_every))
    pts = [p0 + d * (i / nseg) for i in range(nseg + 1)]
    for i, p in enumerate(pts):
        if (i == 0 and not posts[0]) or (i == nseg and not posts[1]):
            continue
        newel(m, p, h)
    # the handrail and bottom rail (along the slope)
    for zz, th, wd in ((h - .07, .12, .15), (.08, .1, .13)):
        q0 = p0 + Vector((0, 0, zz))
        q1 = p1 + Vector((0, 0, zz))
        c = (q0 + q1) / 2
        dd = q1 - q0
        ax = dd.normalized()
        side = a.cross(Vector((0, 0, 1)))
        up = side.cross(ax) * -1
        rot = Matrix((ax, side, up)).transposed().to_4x4()
        z.obox(m, c, (dd.length, wd, th), "wood", mx_rot=rot, bev=.03, seg=2, grain=ax)
    # balusters
    n = max(1, int(Lh / spacing))
    for i in range(n):
        t = (i + .5) / n
        p = p0 + d * t
        dist_post = min(abs(t * nseg - round(t * nseg)) * Lh / nseg, 9)
        if dist_post < .14:
            continue
        z.baluster(m, p.x, p.y, p.z + .14, h - .13 - .14, "wood", r=.042)


def hanger(m, x, y, z0, z1):
    z.cyl(m, (x, y, z0 - .1), (x, y, z1), .06, "iron", seg=10)
    for zz in (z0 + .05, (z0 + z1) / 2, z1 - .1):
        z.tube(m, (x, y, zz - .06), (x, y, zz + .06), .05, .1, "brass", seg=14)
    z.box(m, x - .14, x + .14, y - .14, y + .14, z0 - .14, z0 - .06, "iron", bev=.02)


# ------------------------------------------------------------------ the stair

def build():
    col = z.collection("stair")
    objs = []
    z1, z2, z3 = (R.Z0 + R.Flight1Z1) / 2, (R.Flight2Z0 + R.Flight2Z1) / 2, (R.Z0 + R.P0Z1) / 2
    # flights
    m = z.Mesh()
    flight(m, (R.FlightFootX, z1, 0), (R.LandingAX0, z1, R.LandingAY), R.Flight1Z1 - R.Z0, 1, stone_end=-1)
    objs.append(m.obj("Z2 stair flight 1", col))
    m = z.Mesh()
    flight(m, (R.LandingAX0, z2, R.LandingAY), (R.FlightFootX, z2, R.MachineY), R.Flight2Z1 - R.Flight2Z0, 2, stone_end=+1)
    balustrade(m, (R.LandingAX0, R.Flight2Z1 - .075, R.LandingAY), (R.FlightFootX, R.Flight2Z1 - .075, R.MachineY),
               posts=(False, False))
    objs.append(m.obj("Z2 stair flight 2", col))
    m = z.Mesh()
    flight(m, (R.FlightFootX, z3, R.MachineY), (R.P0X0, z3, R.DeckY), R.P0Z1 - R.Z0, 3, stone_end=-1)
    balustrade(m, (R.FlightFootX, R.P0Z1 - .075, R.MachineY), (R.P0X0, R.P0Z1 - .075, R.DeckY), posts=(False, False))
    objs.append(m.obj("Z2 stair flight 3", col))
    # landing A (on two stone posts where the builder's posts are) and its rail
    m = z.Mesh()
    deck(m, R.LandingAX0, R.LandingAX1, R.Z0, R.Flight2Z1, R.LandingAY, .4, 4, plank_dir="y")
    for yy in (R.Z0 + .3, R.Flight2Z1 - .3):
        x = R.LandingAX0 + .3
        z.box(m, x - .2, x + .2, yy - .2, yy + .2, 0, R.LandingAY - .7, "stone", bev=.05, seg=2, uv="stone")
        z.box(m, x - .26, x + .26, yy - .26, yy + .26, 0, .25, "stone", bev=.05, seg=2, uv="stone")
        z.box(m, x - .28, x + .28, yy - .28, yy + .28, R.LandingAY - .7, R.LandingAY - .4, "stone", bev=.06, seg=2,
              uv="stone")
    balustrade(m, (R.LandingAX0, R.Flight2Z1 - .075, R.LandingAY), (R.LandingAX1, R.Flight2Z1 - .075, R.LandingAY))
    objs.append(m.obj("Z2 stair landing A", col))
    # the machine room landing (the south-west corner) on corbels out of the two walls, its rail
    m = z.Mesh()
    deck(m, R.X0, R.FlightFootX, R.Z0, R.Flight2Z1, R.MachineY, .4, 5, plank_dir="y")
    for yy in (R.Z0 + 1.0, R.Z0 + 3.2):
        corbel(m, R.X0, yy, R.MachineY - .4, (1, 0, 0), depth=.9)
    corbel(m, R.X0 + 1.0, R.Z0, R.MachineY - .4, (0, 1, 0), depth=.9)
    balustrade(m, (R.X0 + .08, R.Flight2Z1 - .075, R.MachineY), (R.FlightFootX, R.Flight2Z1 - .075, R.MachineY),
               posts=(True, True))
    objs.append(m.obj("Z2 stair machine room landing", col))
    # the drums' south platform (10), its rails, its hangers
    m = z.Mesh()
    deck(m, R.P0X0, R.P0X1, R.Z0, R.P0Z1, R.DeckY, .5, 6, plank_dir="y")
    balustrade(m, (R.P0X1 - .075, R.Z0 + .08, R.DeckY), (R.P0X1 - .075, R.P0Z1, R.DeckY))
    balustrade(m, (R.DrumX + R.DrumD * .5, R.P0Z1 - .075, R.DeckY), (R.P0X1, R.P0Z1 - .075, R.DeckY), posts=(True, False))
    for x in (R.P0X0 + .3, R.P0X1 - .3):
        hanger(m, x, R.Z0 + .2, R.DeckY, R.BeamY)
    objs.append(m.obj("Z2 stair drums' south platform", col))
    return objs


def samples():
    ox = 160.0
    col = z.collection("sample stair")
    m = z.Mesh()
    flight(m, (ox, 0, 0), (ox + 4.5, 0, 1.5), 1.6, 7, stone_end=-1)
    balustrade(m, (ox, .725, 0), (ox + 4.5, .725, 1.5))
    m.obj("Z2 sample stair", col)
    col = z.collection("sample landing")
    m = z.Mesh()
    deck(m, 170, 172.4, 0, 2.4, 1.6, .4, 2)
    corbel(m, 170.6, 0.0, 1.2, (0, 1, 0), depth=.9)
    corbel(m, 171.8, 0.0, 1.2, (0, 1, 0), depth=.9)
    balustrade(m, (170.08, 2.32, 1.6), (172.4, 2.32, 1.6))
    balustrade(m, (170.08, 0, 1.6), (170.08, 2.32, 1.6), posts=(True, False))
    m.obj("Z2 sample landing", col)
    col = z.collection("sample rail")
    m = z.Mesh()
    balustrade(m, (180, 0, 0), (181.6, 0, 0))
    m.obj("Z2 sample rail", col)
    col = z.collection("sample floor")
    m = z.Mesh()
    deck(m, 190, 192.6, 0, 2.6, .6, .4, 3, plank_dir="x")
    for x in (190.4, 191.3, 192.2):
        for y in (.15,):
            z.box(m, x - .15, x + .15, y - .1, y + .1, -.15, .2, "wood", bev=.03)
    m.obj("Z2 sample floor", col)


def stills():
    k.preview_materials()
    S = z.OUT
    shots = [("stair", (162.2, 0, .9), 22, 22, 9.5, (1000, 800), "A02_stair"),
             ("landing", (171.2, 1.2, 1.1), -30, 26, 9.5, (900, 800), "A02_landing"),
             ("rail", (180.8, 0, .7), 18, 8, 4.4, (900, 700), "A02_rail"),
             ("floor", (191.3, 1.3, .3), 22, 28, 6.8, (1000, 700), "A02_floor")]
    for name, tgt, yaw, pitch, dist, size, ref in shots:
        z.only("sample " + name)
        png = os.path.join(S, "stair_%s.png" % name)
        z.still(png, tgt, yaw, pitch, dist, size=size)
        z.compare(os.path.join(z.REF, ref + ".png"), png, os.path.join(S, "stair_%s_compare.png" % name))
    z.only("stair")
    png = os.path.join(S, "stair_all.png")
    z.still(png, (-8.5, 20, 4.5), 20, 12, 26, size=(1300, 1000), lens=45)
    z.compare(os.path.join(z.REF, "C_stair.png"), png, os.path.join(S, "stair_all_compare.png"))
    z.show_all()


if __name__ == "__main__":
    z.clear_scene()
    objs = build()
    samples()
    for o in objs:
        print("   ", o.name, k.tris([o]))
    z.report(objs, "stair")
    stills()
    for c in list(bpy.data.collections):
        if c.name.startswith("Z2 sample"):
            for o in list(c.objects):
                bpy.data.objects.remove(o, do_unlink=True)
            bpy.data.collections.remove(c)
    z.save("ct_z2_stair.blend")

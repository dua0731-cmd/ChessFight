"""Royal menagerie zone 3, the east side: the kangaroos' ha-ha and the giraffes' pen (R1121 step 6, 12-21, the user
asleep: "동물 애니메이션 넣기전까지 다 진행해주고 시트랑 비교해가면서 계속 다듬어 유니티에는 넣지 말고"). Sheets RM_A02 (tier walls,
the ha-ha), RM_A06 (the lattice trough), RM_A01 (white bars with gold balls), RM_A04 (hay).

    blender -b --factory-startup --python rm_z3_east.py -- [stills] [export]

Models, all in the section's frame (not exported to Unity yet - the user's word):
  RM_Z3_Tiers  - the east tier (4.4), the north-east tier (8.8, a mint band), the giraffes' pen floor (3.2, straw on top)
                 and the hay store on the east tier (stacked bales, straw on top): rings rebuilt smooth (rm_rings), covering
                 "RM east tier", "RM north-east tier", "RM giraffe pen's floor", "RM hay store" and their "top"s.
  RM_Z3_Haha   - the ha-ha's floor between the two tiers: sand with tufts of grass along the walls (no graybox piece: it
                 lies on the cage floor; its kill volume stays).
  RM_Z3_Pens   - the camel's and the komodo's pen bars: white iron bars, a gold-balled post at every graybox bar; covers
                 "RM camel pen bars (bars)", "RM komodo pen bars (bars)", "RM komodo pen's north bars (bars)".
  RM_Z3_Props  - what the giraffes eat from (12-25, made again with them; until then sheet A06's lattice troughs): a hay rack
                 of wood and white iron bars hung under the beach's edge before each, the second one's wooden stand, the
                 plank steps from the north-east tier onto their rumps, and the ha-ha's sign post; covers "RM giraffe's rack",
                 "RM giraffe's stand", "RM giraffe's stand post", "RM giraffe's step", "RM ha-ha's sign post".
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bmesh, bpy                       # noqa: E402
from mathutils import Matrix, Vector, noise    # noqa: E402
import rm_kit as k                      # noqa: E402
import rm_t0_winch as w                 # noqa: E402
import rm_z1_tigers as z1               # noqa: E402
import rm_rings as rr                   # noqa: E402

HAHA_B0, HAHA_B1 = 52.0, 62.0
PEN_B0, PEN_B1, PEN_FLOOR = 28.0, 41.0, 3.2
HAY_B0, HAY_B1 = 96.0, 142.0
# the giraffes (RoyalMenagerieTimes.Giraffes.cs, .GiraffeRig.cs; metres): the rings they stand on, their hooves' middle from
# the north-east tier's edge, the nose of the lowered head from the hooves, the gap it leaves, the step, the stand, the rack
NECK_R = (40.0, 44.5)
GIR_STAND, GIR_NOSE, GIR_NOSE_GAP = 2.5, 6.122, .42
STEP, STEP_W, STAND_W, RACK_W = .42, 1.7, 3.0, 1.9
RACK = ((0, -.03), (.10, -.05), (.72, -.79), (.70, -.95), (.30, -1.45), (0, -1.55))      # out from the edge, up from it


def _nodes(name):
    return [n for n in k.dump()["nodes"] if n["name"] == name]


# ------------------------------------------------------------------ tiers

def bales(col, b0, b1, y0, y1, r=rr.TIER_R0):
    """The hay store's pit face: bales stacked in running bond, two twine bands round each (sheet A04's straw)."""
    parts = []
    rows = 3
    h = (y1 - y0) / rows
    arc = math.radians(b1 - b0) * r
    n = max(1, int(round(arc / 1.5)))
    step = (b1 - b0) / n
    for row in range(rows):
        z0, z1_ = y0 + row * h + .01, y0 + (row + 1) * h - .01
        shift = .5 * step if row % 2 else 0
        edges = [b0] + [b0 + shift + step * i for i in range(1, n + (1 if row % 2 else 0)) if b0 < b0 + shift + step * i < b1] + [b1]
        for a0, a1 in zip(edges, edges[1:]):
            parts.append(rr.block("RM hay bale", col, "hay", a0 + .02, a1 - .02, r - rr.PROUD - .1, r + .55, z0, z1_, seg=1.0, bev=.13))
            for f in (.27, .73):
                bb = a0 + (a1 - a0) * f
                band = [rr.P(bb, r - rr.PROUD - .115, z0 + .02), rr.P(bb, r - rr.PROUD - .115, z1_ - .02)]
                parts.append(z1._tube("RM hay bale twine", col, "rope", band, .016, 5))
    parts.append(rr.block("RM hay store top", col, "hay", b0, b1, r - rr.PROUD - .05, rr.TIER_R1 + rr.PROUD, y1 - .1, y1 + .03, seg=2.0, bev=.05))
    parts.append(rr.block("RM hay store back", col, "hay", b0, b1, rr.TIER_R1, rr.TIER_R1 + rr.PROUD, y0, y1, seg=3.0, bev=.01))
    for b, d in ((b0, -.08), (b1, .08)):
        parts.append(rr.block("RM hay store end", col, "hay", b, b + d, r - rr.PROUD - .1, rr.TIER_R1 + rr.PROUD, y0, y1, seg=1.0, bev=.03))
    return parts


def tiers(col):
    parts = []
    parts += rr.tier_face(col, HAHA_B1, 142.0, 0.0, rr.L1, ends=(True, False))           # the east tier (the camel pen's bars at 142)
    parts += rr.tier_face(col, PEN_B1, HAHA_B0, 0.0, rr.L2, band=.62, ends=(True, True))  # the north-east tier
    parts += rr.tier_face(col, PEN_B0, PEN_B1, 0.0, PEN_FLOOR, top_slot="hay", ends=(False, False))
    parts += bales(col, HAY_B0, HAY_B1, rr.L1, rr.L1 + 2.8)
    return parts


# ------------------------------------------------------------------ the ha-ha

def tuft(col, at, size, rnd, name="RM grass tuft"):
    """A tuft of grass (sheet A07): tapered blades fanning out of a point."""
    parts = []
    n = rnd.randint(9, 14)
    for i in range(n):
        ang = 2 * math.pi * i / n + rnd.uniform(-.3, .3)
        lean = rnd.uniform(.25, .7)
        ln = size * rnd.uniform(.6, 1.0)
        d = Vector((math.cos(ang) * lean, math.sin(ang) * lean, 1)).normalized()
        pts = [at + Vector((math.cos(ang), math.sin(ang), 0)) * .02]
        for s in range(1, 5):
            t = s / 4
            pts.append(pts[0] + d * ln * t + Vector((math.cos(ang), math.sin(ang), 0)) * ln * .35 * t * t - Vector((0, 0, ln * .25 * t * t)))
        parts.append(z1._tube(name, col, "grass", pts, .022 * size / .4, 4, taper=lambda t: 1 - .9 * t))
    return parts


def haha(col):
    parts = []
    parts.append(rr.block("RM ha-ha sand", col, "sand", HAHA_B0, HAHA_B1, rr.TIER_R0 - .2, rr.TIER_R1, -.02, .04, seg=1.0, bev=.02))
    # the far side a grass bank rising to the bars (sheet A02's ha-ha: sand floor, a grassy slope)
    bm = bmesh.new()
    nb, nr = 10, 8
    rows = []
    for i in range(nb + 1):
        b = HAHA_B0 + .05 + (HAHA_B1 - HAHA_B0 - .1) * i / nb
        row = []
        for j in range(nr + 1):
            t = j / nr
            r = 48.0 + (rr.TIER_R1 - 48.0) * t
            row.append(bm.verts.new(rr.P(b, r, .02 + 2.2 * (3 * t * t - 2 * t ** 3))))
        rows.append(row)
    for i in range(nb):
        for j in range(nr):
            bm.faces.new((rows[i][j], rows[i + 1][j], rows[i + 1][j + 1], rows[i][j + 1])).smooth = True
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=-.05)
    bank = k.new_object("RM ha-ha grass bank", bm, col, ("grass",))
    bpy.context.view_layer.update()
    k.surface_uvs(bank)
    parts.append(bank)
    rnd = random.Random(11)
    for i in range(16):
        side = i % 2
        b = (HAHA_B0 + .6) if side == 0 else (HAHA_B1 - .6)
        r = rnd.uniform(rr.TIER_R0 + 1.2, 47.5)
        parts += tuft(col, rr.P(b + rnd.uniform(-.3, .3) * (1 if side == 0 else -1), r, .03), rnd.uniform(.3, .5), rnd)
    for i in range(4):
        b = rnd.uniform(HAHA_B0 + 2, HAHA_B1 - 2)
        r = rnd.uniform(rr.TIER_R0 + 3, 47)
        parts += tuft(col, rr.P(b, r, .03), rnd.uniform(.25, .35), rnd)
    # a few pebbles (sheet A05's sand corner)
    for i in range(10):
        b = rnd.uniform(HAHA_B0 + .8, HAHA_B1 - .8)
        r = rnd.uniform(rr.TIER_R0 + 1, 47.5)
        s = rnd.uniform(.08, .2)
        ob = w._ball("RM ha-ha pebble", col, "stone", rr.P(b, r, .03), s, 10)
        ob.scale = (1.3, 1.0, .55)
        ob.rotation_euler = (0, 0, rnd.uniform(0, 3))
        parts.append(ob)
    return parts


# ------------------------------------------------------------------ pen bars

def pen_bars(col, prefix):
    """The pens' bars as sheet A01's rail made tall: a candy-striped post on a cream base with a gold ball at every
    second graybox bar, thick cream rails at the foot, the middle and the top, cream bars between them every 0.27 m."""
    parts = []
    for bars in z1._by_parent(prefix + " bar"):
        pts = []
        for n in bars:
            m = k.blender_matrix(n)
            c = m.to_translation()
            hgt = (m.to_3x3() @ Vector((0, 0, 1))).length
            pts.append((Vector((c.x, c.y, c.z - hgt / 2)), hgt))
        for z in (.16, None, -.12):
            line = [p + Vector((0, 0, (h * .52) if z is None else (z if z > 0 else h + z))) for p, h in pts]
            parts.append(z1._tube(prefix + " rail", col, "marble", line, .055, 10))
        for (p, h), (q, _) in zip(pts, pts[1:]):
            n = max(1, int(round((q - p).length / .27)))
            for j in range(1, n):
                f = p.lerp(q, j / n)
                parts.append(w._rod(prefix + " bar", col, "marble", f + Vector((0, 0, .16)), f + Vector((0, 0, h - .12)), .03, 8))
        for i, (p, h) in enumerate(pts):
            if i % 2 and i != len(pts) - 1:
                continue
            parts += z1.candy_post(col, p, h + .12, r=.11, base_r=.18, ball_r=.12, name=prefix + " post")
    return parts


def pens(col):
    parts = []
    for prefix in ("RM camel pen bars", "RM komodo pen bars", "RM komodo pen's north bars"):
        parts += pen_bars(col, prefix)
    return parts


# ------------------------------------------------------------------ props

class Edge:
    """A place on a tier's edge over the pen: P(s, o, z) = s along the edge, o out over the pen, z up from the walked top."""

    def __init__(self, bearing, radius, out):
        a = math.radians(bearing)
        self.at = rr.P(bearing, radius, rr.L2)
        self.o = Vector((math.cos(a), -math.sin(a), 0)) * out          # out = 1: to larger bearings
        self.s = Vector((0, 0, 1)).cross(self.o)

    def moved(self, o):
        e = Edge.__new__(Edge)
        e.at, e.o, e.s = self.at + self.o * o, self.o, self.s
        return e

    def P(self, s, o, z):
        return self.at + self.s * s + self.o * o + Vector((0, 0, z))


def deck_of(i):
    """How far before the beach's wall the feeding stand comes (none before the first giraffe)."""
    span = (rr.P(PEN_B0, NECK_R[i]) - rr.P(PEN_B1, NECK_R[i])).length
    return max(0.0, span - GIR_STAND - GIR_NOSE - GIR_NOSE_GAP)


def hay_rack(col, e, rnd):
    """A V of honey wood and curved white iron bars full of hay with green sprigs in it, hung under the edge `e` (its cut:
    RACK, the solid in the game). The hay slopes 50 degrees down from the edge: the giraffe eats from it, nobody stands there."""
    P, hw = e.P, RACK_W / 2
    parts = []
    B = lambda a, b, t: parts.append(w._beam("RM rack rail", col, "wood", a, b, t, .015))  # noqa: E731
    B(P(-hw - .07, .695, -.865), P(hw + .07, .695, -.865), .095)       # the front rail
    B(P(-hw, .115, -.13), P(hw, .115, -.13), .08)                      # on the wall, top and foot
    B(P(-hw, .10, -1.49), P(hw, .10, -1.49), .09)
    for z in (-.45, -.8, -1.15):
        parts.append(w._board("RM rack back", col, "wood", P(-hw, .095, z), P(hw, .095, z), .16, .035, e.o, .01))
    for s in (-1, 1):
        # the cheeks: three boards on the cut, and the frame's slanting edge
        inner = [(.09, -.11), (.66, -.80), (.65, -.92), (.28, -1.42), (.09, -1.50)]
        bm = bmesh.new()
        lo = [bm.verts.new(P(s * (hw - .045), o, z)) for o, z in inner]
        hi = [bm.verts.new(P(s * hw, o, z)) for o, z in inner]
        n = len(inner)
        for i in range(n):
            bm.faces.new((lo[i], lo[(i + 1) % n], hi[(i + 1) % n], hi[i]))
        bm.faces.new(lo)
        bm.faces.new(hi)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        parts.append(w._obj("RM rack cheek", bm, col, ("wood",), (0, 0, 0), .012))
        B(P(s * (hw - .02), .10, -.10), P(s * (hw - .02), .70, -.815), .07)
        parts.append(w._ball("RM rack ball", col, "gold", P(s * (hw + .115), .695, -.865), .065, 14))
    curve = ((.09, -1.49), (.26, -1.415), (.45, -1.225), (.61, -1.03), (.70, -.87))
    for i in range(9):
        s = -hw + .16 + (2 * hw - .32) * i / 8
        parts.append(z1._tube("RM rack bar", col, "iron", [P(s, o, z) for o, z in curve], .017, 8))
    # the hay: a heap from the wall over the front rail and down behind the bars
    prof = [(.10, -.075), (.20, -.165), (.32, -.315), (.45, -.475), (.57, -.625), (.655, -.735), (.665, -.83), (.60, -.98), (.43, -1.19), (.24, -1.385), (.11, -1.46)]
    fine = []
    for a, b in zip(prof, prof[1:]):
        fine += [(a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t) for t in (0, .5)]
    fine.append(prof[-1])
    seed = Vector((rnd.uniform(0, 50), rnd.uniform(0, 50), 0))
    ns = 40
    bm = bmesh.new()
    rows = []
    for i in range(ns + 1):
        s = (-hw + .05) + (2 * hw - .10) * i / ns
        row = []
        for j, (o, z) in enumerate(fine):
            a, b = fine[max(j - 1, 0)], fine[min(j + 1, len(fine) - 1)]
            nx, nz = b[1] - a[1], a[0] - b[0]                             # out of the heap
            ln = -math.hypot(nx, nz)
            q = Vector((s * 3.2, j * .33, 0)) + seed
            bump = .028 * noise.noise(q) + .014 * noise.noise(q * 3.1)
            if j > 12:
                bump = min(bump, 0) - .012                              # behind the bars
            row.append(bm.verts.new(P(s, o + nx / ln * bump, z + nz / ln * bump)))
        rows.append(row)
    for i in range(ns):
        for j in range(len(fine) - 1):
            bm.faces.new((rows[i][j], rows[i][j + 1], rows[i + 1][j + 1], rows[i + 1][j])).smooth = True
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    heap = k.new_object("RM rack hay", bm, col, ("hay",))
    bpy.context.view_layer.update()
    if (heap.matrix_world.to_3x3() @ heap.data.polygons[len(heap.data.polygons) // 2].normal).dot(e.o + Vector((0, 0, .5))) < 0:
        heap.data.flip_normals()
    k.surface_uvs(heap)
    parts.append(heap)

    def on(t):                                                          # a point on the slope: t 0 at the wall, 1 at the rail
        return .10 + .57 * t, -.075 - .69 * t
    slope = (e.o * .57 + Vector((0, 0, -.69))).normalized()
    up = (e.o * .69 + Vector((0, 0, .57))).normalized()
    # loose straws lying on it, some over the rail and out between the bars (one mesh: 600 objects took minutes to join)
    straws = bmesh.new()
    uv = straws.loops.layers.uv.new("UVMap")
    for i in range(300):
        ln = rnd.uniform(.16, .38)
        a = rnd.uniform(0, math.pi)
        d = (e.s * math.cos(a) + slope * math.sin(a) + up * rnd.uniform(-.12, .16)).normalized()
        if i < 220:
            t = rnd.uniform(.02, .98)
            o, z = on(t)
            base = P(rnd.uniform(-hw + .12, hw - .12), o, z) + up * rnd.uniform(.0, .022)
        else:
            o, z = rnd.choice(((.66, -.80), (.62, -.97), (.47, -1.16), (.30, -1.34)))
            base = P(rnd.uniform(-hw + .12, hw - .12), o, z)
            d = (e.o * rnd.uniform(.15, .55) + e.s * rnd.uniform(-.7, .7) + Vector((0, 0, rnd.uniform(-1.0, .1)))).normalized()
            ln *= .8
        bend = Vector((0, 0, -1)) * ln * rnd.uniform(.02, .10)
        side = d.cross(up) * ln * rnd.uniform(-.08, .08)
        thick, rings = rnd.uniform(.004, .0075), []
        a, b = d.cross(up).normalized(), up
        for p in (base - d * ln / 2 + bend, base + side, base + d * ln / 2 + bend):
            rings.append([straws.verts.new(p + (a * math.cos(t) + b * math.sin(t)) * thick) for t in (.5, 2.6, 4.7)])
        for r0, r1, v in ((rings[0], rings[1], 0.0), (rings[1], rings[2], ln / 2)):
            for j in range(3):
                f = straws.faces.new((r0[j], r1[j], r1[(j + 1) % 3], r0[(j + 1) % 3]))
                f.smooth = True
                for loop, (x, y) in zip(f.loops, ((v, j), (v + ln / 2, j), (v + ln / 2, j + 1), (v, j + 1))):
                    loop[uv].uv = (x, y * .02)
    bmesh.ops.recalc_face_normals(straws, faces=straws.faces[:])
    parts.append(k.new_object("RM rack straws", straws, col, ("hay",)))
    # green sprigs in the hay (the leaves it has in its mouth)
    for i in range(9):
        o, z = on(.12 + .8 * ((i * .618) % 1.0))
        base = P(-hw + .22 + (2 * hw - .44) * (i + rnd.uniform(.25, .75)) / 9, o, z)
        lie = (e.s * rnd.uniform(-.9, .9) + slope * rnd.uniform(-.2, .9)).normalized()
        tip = base + lie * .20 + up * .045
        parts.append(z1._tube("RM rack stem", col, "leaf", [base - lie * .06 - up * .02, base + lie * .08 + up * .03, tip], .011, 5, taper=lambda t: 1 - .35 * t))
        for j in range(5):
            f = .15 + .85 * j / 4
            q = base + lie * .20 * f + up * (.02 + .025 * f)
            across = lie.cross(up) * (1 if j % 2 else -1)
            parts.append(leaf(col, q, lie * (.5 if j < 4 else 1.0) + across * (.8 if j < 4 else 0) + up * rnd.uniform(.02, .22), rnd.uniform(.13, .2), rnd))
    # leafy branches standing up out of the hay to where the lowered mouth is (its lips 0.32 m under the edge, 0.71 out; as it
    # bites 0.57 under, 0.80 out): what it tears its sprig from. Pictures only: over the solid hay
    for i in range(11):
        mid = i < 7
        s0 = (i - 3) * .115 + rnd.uniform(-.04, .04) if mid else (-1 if i % 2 else 1) * rnd.uniform(.5, .82)
        o, z = on(rnd.uniform(.72, .98) if mid else rnd.uniform(.4, .9))
        high = (rnd.uniform(-.52, -.40) if mid else rnd.uniform(-.62, -.48)) - z
        foot = P(s0, o, z - .04)
        tip = P(s0 * (1.12 if mid else 1.05) + rnd.uniform(-.05, .05), (rnd.uniform(.66, .92) if mid else o + rnd.uniform(.02, .12)), z + max(high, .12))
        bow = (foot + tip) / 2 - e.o * rnd.uniform(.0, .05) + Vector((0, 0, .02))
        parts.append(z1._tube("RM rack branch", col, "walnut", [foot, bow, tip], .013, 6, taper=lambda t: 1 - .55 * t))
        for j in range(8 if mid else 6):
            f = .3 + .7 * j / (7 if mid else 5)
            q = foot.lerp(bow, f * 2) if f < .5 else bow.lerp(tip, f * 2 - 1)
            a_ = j * 2.4 + i
            d = e.s * math.cos(a_) + e.o * math.sin(a_) + Vector((0, 0, rnd.uniform(-.15, .35) if j < (7 if mid else 5) else .8))
            parts.append(leaf(col, q, d, rnd.uniform(.12, .185), rnd))
    return parts


def stand(col, e, deep):
    """The second giraffe's feeding stand: a deck of boards before the beach's edge on two tall posts in the pen (the pen is a
    metre wider there)."""
    P, hw, floor = e.P, STAND_W / 2, PEN_FLOOR - rr.L2
    parts = []
    n = 6
    for i in range(n):
        o = .02 + (deep - .02) * (i + .5) / n
        parts.append(w._board("RM stand board", col, "wood", P(-hw, o, -.012), P(hw, o, -.012), (deep - .02) / n - .012, .06, Vector((0, 0, 1)), .01))
    for o in (.16, deep - .15):
        parts.append(w._beam("RM stand joist", col, "wood", P(-hw + .04, o, -.115), P(hw - .04, o, -.115), .145, .015))
    for s in (-1, 1):
        x = s * (hw - .2)
        parts.append(w._beam("RM stand post", col, "wood", P(x, deep - .15, -.18), P(x, deep - .15, floor + .02), .17, .02))
        parts.append(w._box("RM stand foot", col, "stone", (.34, .34, .16), P(x, deep - .15, floor + .1), _rot_of(e.s, e.o), .025))
        parts.append(w._beam("RM stand brace", col, "wood", P(x, deep - .17, -1.15), P(x, .10, -.24), .1, .012))
        parts.append(w._beam("RM stand brace", col, "wood", P(x - s * .03, deep - .15, -.95), P(x - s * .72, deep - .15, -.2), .09, .012))
        parts.append(w._ball("RM stand ball", col, "gold", P(s * (hw + .02), deep - .06, -.09), .06, 14))
    parts.append(w._beam("RM stand rail", col, "wood", P(-hw + .2, deep - .15, floor + 1.7), P(hw - .2, deep - .15, floor + 1.7), .1, .012))
    return parts


def step(col, e):
    """The plank step from the tier's edge over the tail onto the rump, on two iron brackets."""
    P, hw = e.P, STEP_W / 2
    parts = []
    for o in (.13, .32):
        parts.append(w._board("RM step board", col, "wood", P(-hw, o, -.012), P(hw, o, -.012), .185, .06, Vector((0, 0, 1)), .012))
    for s in (-1, 1):
        parts.append(z1._tube("RM step bracket", col, "iron", [P(s * (hw - .12), .08, -.42), P(s * (hw - .12), .10, -.28), P(s * (hw - .12), .20, -.12), P(s * (hw - .12), .37, -.055)], .02, 8))
        parts.append(z1._tube("RM step bracket", col, "iron", [P(s * (hw - .12), .08, -.055), P(s * (hw - .12), .38, -.055)], .02, 8))
    return parts


def leaf(col, base, d, ln, rnd):
    """A leaf (sheet A06's greens), 12-21 made real (the user: "현실감을 살려"): an egg-shaped blade, widest a third of the
    way up, with a pointed tip and a little round at the stalk, folded along its midrib (a V), its halves arching down
    to the edges, the whole bending down toward the tip and twisting a little. Plain glossy leaf green
    (`leaf`), no painted noise."""
    d = d.normalized()
    side = d.cross(Vector((0, 0, 1)))
    side = side.normalized() if side.length > 1e-4 else Vector((1, 0, 0))
    up = side.cross(d).normalized()
    twist = rnd.uniform(-.35, .35)
    fold = rnd.uniform(.16, .26)
    droop = rnd.uniform(.18, .32)
    bm = bmesh.new()
    nu, nv = 8, 5
    grid = []
    for i in range(nu + 1):
        t = i / nu
        wdt = ln * .44 * (math.sin(math.pi * t ** .85) ** .75) * (1 - .1 * t)     # broad and round (sheet A06), the tip pointed
        a = twist * t
        sd = side * math.cos(a) + up * math.sin(a)
        uu = up * math.cos(a) - side * math.sin(a)
        row = []
        for j in range(nv + 1):
            s_ = (j / nv) * 2 - 1
            lift = fold * ln * abs(s_) * (1 - .6 * abs(s_)) - .05 * ln * s_ * s_      # V along the midrib, edges arching down
            row.append(bm.verts.new(base + d * (t * ln) + sd * (s_ * wdt) + uu * (lift - droop * ln * t * t)))
        grid.append(row)
    for i in range(nu):
        for j in range(nv):
            bm.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1])).smooth = True
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=.008)
    return w._obj("RM trough leaf", bm, col, ("leaf",), (0, 0, 0), .0)


def _rot_of(X, Y):
    return Matrix((X, Y, X.cross(Y))).transposed()


def sign_post(col):
    n = _nodes("RM ha-ha's sign post")[0]
    m = k.blender_matrix(n)
    c = m.to_translation()
    h = (m.to_3x3() @ Vector((0, 0, 1))).length
    foot = c - Vector((0, 0, h / 2))
    parts = [w._rod("RM sign post", col, "wood", foot, foot + Vector((0, 0, h + .15)), .07, 12),
             w._ball("RM sign post ball", col, "gold", foot + Vector((0, 0, h + .25)), .1, 14)]
    # the board faces the pit (toward the middle)
    out = Vector((c.x, c.y - rr.CZ, 0)).normalized()
    side = Vector((0, 0, 1)).cross(out)
    rot = _rot_of(side, out)
    parts.append(w._box("RM sign board", col, "marble", (.9, .05, .5), foot + Vector((0, 0, h - .25)) - out * .09, rot, .02))
    parts.append(w._box("RM sign frame", col, "gold", (.98, .03, .58), foot + Vector((0, 0, h - .25)) - out * .07, rot, .015))
    return parts


def props(col):
    parts = []
    for i, r in enumerate(NECK_R):
        rnd = random.Random(1225 + i)
        parts += step(col, Edge(PEN_B1, r, -1))
        beach, deep = Edge(PEN_B0, r, 1), deck_of(i)
        if deep > .05:
            parts += stand(col, beach, deep)
        parts += hay_rack(col, beach.moved(deep), rnd)
    parts += sign_post(col)
    return parts


# ------------------------------------------------------------------ build, stills, export

KEYS = ("tiers", "haha", "pens", "props")
MODELS = (("tiers", "RM_Z3_Tiers"), ("haha", "RM_Z3_Haha"), ("pens", "RM_Z3_Pens"), ("props", "RM_Z3_Props"))


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cols = {}
    for key in KEYS:
        cols[key] = bpy.data.collections.new("RM z3 " + key)
        bpy.context.scene.collection.children.link(cols[key])
    tiers(cols["tiers"])
    haha(cols["haha"])
    pens(cols["pens"])
    props(cols["props"])
    bpy.context.view_layer.update()
    for key, c in cols.items():
        k.join([o for o in c.all_objects if o.type == "MESH"], "RM z3 " + key)
    for key, c in cols.items():
        print("RM_Z3 tris", key, k.tris(c.all_objects), "objects", len(c.all_objects))
    return cols


def _cam(cam, target, frm):
    cam.location = Vector(frm)
    cam.rotation_euler = (Vector(target) - cam.location).to_track_quat("-Z", "Y").to_euler()


def stills(cols):
    k.preview_materials()
    out = os.path.join(HERE, "stills", "z3")
    os.makedirs(out, exist_ok=True)
    a02, a06, a01, a04 = (k.sheet(s) for s in ("A02", "A06", "A01", "A04"))
    rack0, rack1 = Edge(PEN_B0, NECK_R[0], 1), Edge(PEN_B0, NECK_R[1], 1).moved(deck_of(1))
    jobs = (
        # name, sheet, crop, collections shown, target, camera
        ("tiers", a02, (1320, 245, 1505, 700), ("tiers",), rr.P(46, rr.TIER_R0, 4.5), rr.P(44, 22, 6.0)),
        ("east_tier", a02, (270, 480, 455, 700), ("tiers", "haha"), rr.P(70, rr.TIER_R0, 2.5), rr.P(64, 26, 4.5)),
        ("hay_store", a04, (900, 470, 1095, 620), ("tiers",), rr.P(112, rr.TIER_R0, 5.5), rr.P(110, 27, 6.5)),
        ("haha", a02, (995, 535, 1300, 700), ("tiers", "haha"), rr.P(57, 44, .5), rr.P(57, 30, 7.5)),
        ("pens", a01, (1185, 600, 1505, 765), ("pens",), rr.P(150, rr.TIER_R0, 1.7), rr.P(147, 31.5, 1.9)),
        ("rack", a06, (1040, 460, 1335, 620), ("props",), rack0.P(0, .3, -.7), rack0.P(1.4, 3.0, .9)),
        ("stand", a06, (1040, 460, 1335, 620), ("props",), rack1.P(0, 0, -1.6), rack1.P(-3.4, 6.0, .8)),
        ("step", a06, (1040, 460, 1335, 620), ("props",), Edge(PEN_B1, NECK_R[0], -1).P(0, .2, -.2), Edge(PEN_B1, NECK_R[0], -1).P(1.2, 2.2, .8)),
    )
    for name, sheet, box, shown, target, frm in jobs:
        sc, cam = k.still_setup(900, 760, lens=40)
        k.neutral_light(sc)
        for c in bpy.data.collections:
            c.hide_render = not any(c.name == "RM z3 " + s for s in shown)
        _cam(cam, target, frm)
        ref = k.crop(sheet, box, os.path.join(out, "_ref_%s.png" % name))
        tmp = os.path.join(out, "_tmp.png")
        sc.render.filepath = tmp
        bpy.ops.render.render(write_still=True)
        k.compare(ref, tmp, os.path.join(out, "%s_compare.png" % name))
        os.remove(tmp)
    for c in bpy.data.collections:
        c.hide_render = False
    print("STILLS", out)


def export(cols):
    for key, model in MODELS:
        print("RM_EXPORT", k.export(cols[key].name, model, "Z3", None, lod=False))


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    cols = build()
    if "stills" in args:
        stills(cols)
    if "export" in args:
        export(cols)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "rm_z3_east.blend"))

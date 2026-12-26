"""Z1 of the royal ice pond (R1120 step 6, 2026-12-21, after the user's "확정, 다음" on the sled hill): the ice band, the
two ice saws on their rails and the strips they cut - from sheet IP_A06 (rail on sleepers, the saw cart, its blade, the
cut ice strip, ice chips) and the exact concept IPX_03 (the band's frosty top, the lilac-panelled carts, rails on the
ice with gold-bolted ties).

    blender -b --factory-startup --python ip_saws.py [-- stills] [-- export]

Judged on the grey box (RoyalIcePondBuilder.Band / Saws, RoyalIcePondTimes): the band r 20 - 35 from 90 to 272 degrees,
0.6 m thick with its top at 0, cut open along the lane (180 degrees, 11 m wide, parallel edges) and the two saw strips
(240 and 214 degrees, 2 m); the rails 1.3 m either side of a strip's middle, 16 m; a cart (its body 3 x 1.4 x 1.2 m on
the rail point at 0.05, the blade 1.1 m across 0.75 m ahead at 0.45) runs out and back; each strip is 15 one-metre
slabs that tilt into the water behind the cart. So:
- ip_ice (the builder's frame): the band as one slab with its cuts, a frost rim in tufts along the water edges, the
  rails on wooden ties with gold bolts, two heaps of ice chips at the rails' outer ends (covers "IP ice band" - the
  rings and the fillers beside the cuts - and "IP saw rail");
- ip_saw_cart (on "IP saw cart 1" and "2", local x to the rail's clockwise side, y out along it, z up): a low wheeled
  platform with a wooden crate (lilac panels in gold mouldings, posts with gold knobs, snow on top), a crank, and the
  blade on its hub in front; the blade ("ip saw blade" + "ip saw blade hub") is its own object, to be spun by code;
- ip_saw_strip (on every "IP saw strip ice", centred on the slab): the one-metre slab, its long top edges rounded and
  its ends square so the 15 read as one cut bar.
No spray, no light: the blade's ice spray is Unity's (code).
12-21 (the user: "얼음판 지형이 딱 매끄럽고 딱 각이 져 있는 느낌이야 ... 남극 빙판같은 느낌으로 ... 지금 있는 경로는 틀어지면
안돼", "재질이나 텍스쳐는 완벽해"): the band is polar sea ice in shape only (ip_ice_natural) - its top heaves within 2 cm, its
edges facing the water are broken (2 - 8 cm in from the grey box's, corners rounded off, a rounded lip, a waterline
notch, a foot under the water), sawn ones stay square; "ip ice brash" floats off the natural edges, and its waterlines go
to Resources/RoyalIcePond/brash.txt for the water's mask.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ip_kit as k   # noqa: E402
import ip_parts as p   # noqa: E402
import ip_z3_kit as z   # noqa: E402
import ip_ice_natural as ice   # noqa: E402
import bpy, bmesh   # noqa: E402
from mathutils import Matrix, Vector   # noqa: E402

C = Vector((0.0, 64.0, 0.0))
RIN, ROUT, A0, A1 = 20.0, 35.0, 90.0, 272.0
THICK = .6
RAILS = (240.0, 214.0)
STRIP, LANE_A, LANE_HW = 2.0, 180.0, 5.5
RAIL_X = STRIP * .5 + .3
RAIL_LEN, SEGS = ROUT - RIN, 15
BLADE_C, BLADE_R = Vector((0.0, .75, .45)), .55
CART_Z = .05
COL, CART_COL, STRIP_COL = "ip ice", "ip saw cart", "ip saw strip"
OUT = os.path.join(HERE, "stills", "z1", "saws")
BLEND = os.path.join(HERE, "ip_saws.blend")
p.DEFAULT = COL
ZV = Vector((0.0, 0.0, 1.0))


def D(a):
    t = math.radians(a)
    return Vector((math.cos(t), math.sin(t), 0.0))


def S(a):
    """The clockwise side of the radius at a (the builder's `across`)."""
    t = math.radians(a)
    return Vector((math.sin(t), -math.cos(t), 0.0))


def frame(a, r, zz=0.0):
    """x the clockwise side, y out along the radius, z up, at radius r."""
    m = Matrix.Identity(4)
    for i, v in enumerate((S(a), D(a), ZV, C + D(a) * r + ZV * zz)):
        m.col[i][:3] = v
    return m


def ang(v):
    return math.degrees(math.atan2(v.y - C.y, v.x - C.x)) % 360.0


def line_pt(a, s, r):
    t = math.sqrt(r * r - s * s)
    return C + D(a) * t + S(a) * s


def lerp(a, b, u):
    return a + (b - a) * u


# ------------------------------------------------------------------ the band (12-21: polar sea ice, ip_ice_natural)

GRID_DEG = .6                     # the top's columns: 0.21 - 0.37 m apart along the arcs
EDGE_ROWS = (.18, .22, .27, .33, .4, .5, .6, .7)   # the top's rows from each arc in (fine where the edge bends) ...
MID_ROW = .6                      # ... and about this far apart in the middle
JETTY = (88.0, 102.0)             # the inner arc's angles the jetty is built over: sawn there (no foot, no bites)
RMOAT, RBANK = 11.5, 43.0         # RoyalIcePondTimes: the island's ring, the bank wall
BRASH = os.path.normpath(os.path.join(HERE, "..", "..", "..", "Assets", "Resources", "RoyalIcePond", "brash.txt"))


def rows(span=ROUT - RIN):
    d, acc = [], 0.0
    for st in EDGE_ROWS:
        acc += st
        d.append(acc)
    mid = span - 2 * acc
    nm = max(1, round(mid / MID_ROW))
    ts = [0.0] + d + [acc + mid * q / nm for q in range(1, nm)] + [span - x for x in reversed(d)] + [span]
    return [x / span for x in ts]


def flat2(v):
    return Vector((v.x, v.y, 0.0))


def band():
    """The band, 0.6 m thick on the water with its cuts, as polar sea ice (12-21, the user's "남극 빙판", the material
    and texture kept): a top that heaves a centimetre or two over old plates frozen together, broken natural edges where
    it meets the water, square sawn ones along the saw strips and where the jetty is built on it, brash off the natural
    edges. Where anyone walks it stays the grey box's (ip_ice_natural). Returns the objects and the brash's waterlines."""
    bounds = [(A0, 0.0, "n"), (LANE_A, LANE_HW, "n"), (RAILS[1], STRIP * .5, "s"), (RAILS[0], STRIP * .5, "s"),
              (A1, 0.0, "n")]
    rng = random.Random(1207)
    seeds = []
    for gx in range(-40, 6, 3):
        for gy in range(24, 106, 3):
            q = Vector((gx + rng.uniform(0, 3), gy + rng.uniform(0, 3), 0.0))
            if RIN - 2 < (q - C).length < ROUT + 2:
                seeds.append((q.x, q.y))
    top = ice.Top(seeds, 1207)
    bm = bmesh.new()
    runs, spots = [], []
    for si, ((al, hl, kl), (au, hu, ku)) in enumerate(zip(bounds, bounds[1:])):
        r, s = segment(bm, top, al, hl, kl, au, hu, ku, 1300 + 17 * si)
        runs += r
        spots += s
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = k.new_object("ip ice band", bm, p.collection(COL), slots=("ice",))
    p.world_uvs(ob)
    pieces, prints = brash(spots)
    return [ob, frost(runs, top), pieces], prints


def segment(bm, top, al, hl, kl, au, hu, ku, seed):
    """One stretch of the band between two cuts (or its ends): the top as a grid - columns along the arcs, rows graded
    fine towards both arcs - moved in from the grey box's edges by each edge's inset (fading over ice.FALL), the rings
    under its boundary. Returns its natural stretches (the frost's) and the brash's spots."""
    ai0, ai1 = ang(line_pt(al, -hl, RIN)), ang(line_pt(au, hu, RIN))
    ao0, ao1 = ang(line_pt(al, -hl, ROUT)), ang(line_pt(au, hu, ROUT))
    n = max(4, int(math.ceil(max(ao1 - ao0, ai1 - ai0) / GRID_DEG)))
    ts = rows()
    R = len(ts) - 1
    pin = [C + D(lerp(ai0, ai1, i / n)) * RIN for i in range(n + 1)]
    pout = [C + D(lerp(ao0, ao1, i / n)) * ROUT for i in range(n + 1)]
    P = [[lerp(pin[i], pout[i], t) for t in ts] for i in range(n + 1)]
    loop = [(i, 0) for i in range(n + 1)] + [(n, j) for j in range(1, R + 1)] + \
           [(i, R) for i in range(n - 1, -1, -1)] + [(0, j) for j in range(R - 1, 0, -1)]
    at = {ij: q for q, ij in enumerate(loop)}

    def kind(i, j):
        ks = []
        if j == 0:
            ks.append("s" if JETTY[0] <= ang(P[i][0]) <= JETTY[1] else "n")
        if j == R:
            ks.append("n")
        if i == 0:
            ks.append(kl)
        if i == n:
            ks.append(ku)
        return "s" if "s" in ks else "n"

    kinds = [kind(i, j) for i, j in loop]
    corners = [at[c] for c in ((0, 0), (n, 0), (n, R), (0, R)) if kinds[at[c]] == "n"]
    edge = ice.Edge([P[i][j] for i, j in loop], kinds, seed, corners)
    ins = [edge.inset(q) for q in range(len(loop))]
    inb = [edge.inset_base(q) for q in range(len(loop))]
    nA = [flat2(C - P[i][0]).normalized() for i in range(n + 1)]        # the grey box's sides' outward normals
    nC = [flat2(P[i][R] - C).normalized() for i in range(n + 1)]

    def line_out(i0, i1):
        d = flat2(pout[i0] - pin[i0]).normalized()
        o = Vector((d.y, -d.x, 0.0))
        return o if o.dot(pin[i0] - pin[i1]) > 0 else -o

    nD, nB = line_out(0, 1), line_out(n, n - 1)

    def near(i, j):
        """The four sides seen from (i, j): the loop vertex it faces on each, that side's normal, how far."""
        pt = P[i][j]
        return ((at[(i, 0)], nA[i], (pt - P[i][0]).length), (at[(i, R)], nC[i], (pt - P[i][R]).length),
                (at[(0, j)], nD, (pt - P[0][j]).length), (at[(n, j)], nB, (pt - P[n][j]).length))

    def moved(i, j, inset):
        m = P[i][j].copy()
        for q, nrm, dist in near(i, j):
            if dist < ice.FALL:
                m -= nrm * inset[q] * (1.0 - dist / ice.FALL) ** 2
        return m

    def relief(i, j):
        """The top's heave, flat towards a sawn edge (the rails' ties sit there)."""
        w = 1.0
        for q, _, dist in near(i, j):
            w *= 1.0 - (1.0 - edge.nat[q]) * (1.0 - ice.smooth(.6, 2.5, dist))
        return w

    V = []
    for i in range(n + 1):
        col = []
        for j in range(R + 1):
            m = moved(i, j, ins)
            col.append(bm.verts.new((m.x, m.y, top.z(m.x, m.y) * relief(i, j))))
        V.append(col)
    for i in range(n):
        for j in range(R):
            bm.faces.new((V[i][j], V[i + 1][j], V[i + 1][j + 1], V[i][j + 1])).smooth = True
    tops = [V[i][j] for i, j in loop]
    bases = [moved(i, j, inb) for i, j in loop]
    nominal = []
    for i, j in loop:
        v = Vector((0.0, 0.0, 0.0))
        if j == 0:
            v += nA[i]
        if j == R:
            v += nC[i]
        if i == 0:
            v += nD
        if i == n:
            v += nB
        nominal.append(v)
    outs = ice.normals(bases, nominal)
    ice.hang(bm, edge, tops, bases, outs, seed)
    runs, cur, N = [], [], len(loop)
    start = next((q for q in range(N) if edge.nat[q] < .9), 0)
    for step in range(N + 1):
        q = (start + step) % N
        if step < N and edge.nat[q] >= .9:
            cur.append((tops[q].co.copy(), outs[q]))
            continue
        if len(cur) >= 4:
            runs.append(([c for c, _ in cur], [o for _, o in cur]))
        cur = []
    spots = [(bases[q], outs[q], edge.foot(q)) for q in range(N) if edge.nat[q] >= .95]
    return runs, spots


def open_water(c):
    """Where brash may float: in the moats, clear of the island's ring and the bank wall, of the band, the lane (the
    carousel's way and its shaft from the windmill), the saw strips' channels and the jetty."""
    v = c - C
    r = v.length
    if not RMOAT + 1.2 < r < RBANK - 1.5:
        return False
    if v.x < -8 and abs(v.y) < LANE_HW + 1.5:
        return False
    for a in RAILS:
        if abs(v.dot(S(a))) < STRIP * .5 + 2.5 and v.dot(D(a)) > RIN - 3:
            return False
    if abs(v.dot(S(95.0))) < 4.0 and v.dot(D(95.0)) > 0:
        return False
    return not (RIN - .5 < r < ROUT + .5 and A0 - 2 <= ang(c) <= A1 + 2)


def brash(spots):
    """Broken pieces off the natural edges (polar brash): every 2 - 4 m one to three, 0.25 - 1 m beyond the foot's tip,
    most 0.3 - 0.8 m across, a few up to 1.6 m. Returns the object and their waterlines (frame x, y, half sizes,
    the long axis) for the water's mask (brash.txt)."""
    rng = random.Random(641)
    bm = bmesh.new()
    prints, along, nxt, last = [], 0.0, rng.uniform(0, 3), None
    for base, out, foot in spots:
        if last is not None:
            along += (base - last).length
        last = base
        if along < nxt:
            continue
        nxt = along + rng.uniform(2.0, 4.2)
        side = Vector((-out.y, out.x, 0.0))
        for _ in range(rng.choice((1, 1, 1, 2, 2, 3))):
            big = rng.random() < .15
            rx = rng.uniform(.45, .8) if big else rng.uniform(.14, .4)
            ry = rx * rng.uniform(.55, .95)
            c = flat2(base) + out * (foot * .9 + .12 + rx * 1.15 + rng.uniform(.25, 1.0)) + side * rng.uniform(-.7, .7)
            if not open_water(c) or any((c - Vector((f[0], f[1], 0.0))).length < (rx + f[2]) * 1.15 + .1 for f in prints):
                continue
            prints.append(ice.piece(bm, c, rx, ry, rng.uniform(0, math.pi), rng))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = k.new_object("ip ice brash", bm, p.collection(COL), slots=("ice",))
    p.world_uvs(ob)
    return ob, prints


def write_brash(prints):
    with open(BRASH, "w", encoding="utf-8", newline="\n") as f:
        f.write("# ip_saws.py (R1120 12-21): the brash's waterlines for RoyalIcePondWater's mask - frame x, z, half sizes,"
                " the long axis (x, z)\n")
        for x, y, rx, ry, cx, cy in prints:
            f.write("%.3f %.3f %.3f %.3f %.4f %.4f\n" % (x, y, rx, ry, cx, cy))


def frost(runs, top):
    """IPX_03's white rim: soft frost in tufts (1.2 - 3.5 m, gaps 0.3 - 1.2 m) along the natural edges - 12-21 on their
    broken top line and the top's heave; none on the sawn cuts, none where the jetty is built on the band."""
    rng = random.Random(611)
    bm = bmesh.new()

    def patch(cs, outs):
        """One frost patch hugging the edge: rows from just over the edge (drooping) inwards to a ragged inner line that
        dips 1 cm into the ice, so it fades out with no hard rim; the ends close up over 0.4 m."""
        n = len(cs)
        along = [0.0]
        for a, b in zip(cs, cs[1:]):
            along.append(along[-1] + (b - a).xy.length)
        ph = [rng.uniform(0, 6.3) for _ in range(3)]
        base = rng.uniform(.35, .8)
        rws = []
        for i in range(n):
            u = along[i]
            e = min(1.0, u / .4, (along[-1] - u) / .4)
            e = max(0.0, e) ** .6
            dep = base * e * (.7 + .18 * math.sin(u * 2.1 + ph[0]) + .12 * math.sin(u * 5.3 + ph[1]))
            hgt = (.028 + .012 * math.sin(u * 3.7 + ph[2])) * e
            o = outs[i]
            row = []
            for off, zz in ((-.06 * e, -.03 * e), (0.0, hgt * .8), (.25 * dep, hgt), (.62 * dep, hgt * .55),
                            (dep, -.012)):
                q = flat2(cs[i]) - o * off
                row.append(bm.verts.new((q.x, q.y, top.z(q.x, q.y) + zz)))
            rws.append(row)
        for r0, r1 in zip(rws, rws[1:]):
            for j in range(4):
                f = bm.faces.new((r0[j], r1[j], r1[j + 1], r0[j + 1]))
                f.smooth = True

    for points, outs in runs:
        d = rng.uniform(0, 1.5)
        along = [0.0]
        for a, b in zip(points, points[1:]):
            along.append(along[-1] + (b - a).xy.length)
        while d < along[-1] - 1.0:
            ln = rng.uniform(1.2, 3.5)
            sel = [q for q in range(len(points)) if d <= along[q] <= d + ln]
            if len(sel) >= 4:
                patch([points[q] for q in sel], [outs[q] for q in sel])
            d += ln + rng.uniform(.3, 1.2)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:                                   # face up
        if f.normal.z < 0 and f.calc_area() > 0:
            f.normal_flip()
    ob = k.new_object("ip ice band frost", bm, p.collection(COL), slots=("snow",))
    p.world_uvs(ob)
    return ob


# ------------------------------------------------------------------ the rails (A06's first: iron rail on wooden ties)

def rails():
    t = z.Timber(902)
    for a in RAILS:
        m = frame(a, RIN)
        for x in (-RAIL_X, RAIL_X):
            y0, y1 = -.5, RAIL_LEN + .5
            t.box((x - .07, y0, .05), (x + .07, y1, .062), long=1, m=m, mat=z.IRON)       # foot, on the ties
            t.box((x - .02, y0, .062), (x + .02, y1, .085), long=1, m=m, mat=z.IRON)      # web
            t.box((x - .04, y0, .085), (x + .04, y1, .11), long=1, m=m, mat=z.IRON)       # head
            # A06's ties: chunky blocks bedded in the ice (5 cm show), a gold plate and dome bolt each side of the rail
            q = 0
            while q * .75 <= RAIL_LEN:
                y = min(max(q * .75, y0 + .15), y1 - .15)
                t.box((x - .27, y - .11, -.06), (x + .27, y + .11, .05), long=0, m=m, tilt=1.2)
                for bx in (-.11, .11):
                    t.box((x + bx - .045, y - .045, .05), (x + bx + .045, y + .045, .062), long=0, m=m, mat=z.GOLD)
                    t.bolt((x + bx, y, .062), (0, 0, 1), r=.026, h=.02, m=m)
                q += 1
    ob = t.obj("ip saw rails", p.collection(COL), bev=.008, seg=1)
    ob.data.materials[2] = k.slot("steel")
    return [ob, chips()]


def chips():
    """A06's heap of ice chips: two at each rail's outer end, outside the rails (no colliders, under 0.2 m)."""
    rng = random.Random(631)
    bm = bmesh.new()
    for a in RAILS:
        m = frame(a, RIN)
        for side in (-1, 1):
            c = Vector((side * (RAIL_X + .6), RAIL_LEN - .7, 0.0))
            for _ in range(16):
                rr = .3 * math.sqrt(rng.random())
                th = rng.uniform(0, 2 * math.pi)
                sz = rng.uniform(.06, .12)
                hz = max(0.0, .14 * (1 - rr / .32)) * rng.uniform(.5, 1.0)
                pos = c + Vector((rr * math.cos(th), rr * math.sin(th), hz + sz * .4))
                cube = bmesh.ops.create_cube(bm, size=sz)["verts"]
                rot = Matrix.Rotation(rng.uniform(0, 6.3), 3, "Z") @ Matrix.Rotation(rng.uniform(-.6, .6), 3, "X")
                for v in cube:
                    v.co = m @ (pos + rot @ v.co)
    ob = k.new_object("ip ice chips", bm, p.collection(COL), slots=("ice",))
    p.world_uvs(ob)
    k.bevel(ob, .012, 1, angle=30)
    return ob


# ------------------------------------------------------------------ the saw cart (its own frame)

def lathe_x(name, profile, x0, sign, y, zc, slot, col, seg=24, caps=True):
    """k.lathe's turned shape (round z, from h 0 up) laid along x: h 0 at x0, growing towards sign."""
    bm = k.lathe(profile, segments=seg, close_bottom=caps, close_top=caps)
    rot = Matrix.Rotation(math.radians(90 * sign), 3, "Y")
    for v in bm.verts:
        v.co = rot @ v.co + Vector((x0, y, zc))
    ob = k.new_object(name, bm, col, slots=(slot,))
    p.world_uvs(ob)
    return ob


def polar_uv(ob, cy, cz, ru=.55, rv=2.0):
    """UVs round a wheel or disc turning about x at (cy, cz): u round the circles, v out, so the brushed steel shows
    turned rings (A06)."""
    me = ob.data
    while me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        for li in poly.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            dy, dz = co.y - cy, co.z - cz
            me.uv_layers[0].data[li].uv = (math.atan2(dz, dy) * ru, math.hypot(dy, dz) * rv + co.x * .5)


def cart():
    """A06's cart, its depth in clear steps (the user 12-21: "나무 구조가 들어간 부분 나온 부분 입체감 살리기 위해서 확실히
    구별해서 시트처럼"): the lilac panels sunk 6 cm behind the rails, the rails' faces behind the posts, the posts behind
    the gold corner blocks; thick steel-tyred wheels with gold dished discs outside a wooden chassis (the user: "바퀴를
    시트 처럼")."""
    col = p.collection(CART_COL)
    t = z.Timber(911)
    objs = []
    X, Y, Z0, Z1 = .98, .55, .44, 1.34        # the crate's rail faces
    PO, PS = .03, .085                         # the posts: 3 cm proud of the rails, half size
    RECESS = .06                               # the panels behind the rails
    WZ, WX, WY = .28, 1.3, .38                 # the wheels' centre height, across, along
    # the chassis: two cross beams (split for the blade) carrying the axles, a sole under the crate
    for y in (-WY, WY):
        for s in (-1, 1):
            xa, xb = sorted((s * .05, s * (WX - .07)))
            t.box((xa, y - .08, WZ - .1), (xb, y + .08, WZ + .1), long=0)
    for s in (-1, 1):
        xa, xb = sorted((s * (X - .12), s * (X + .02)))
        t.box((xa, -Y + .02, WZ + .1), (xb, Y - .02, Z0), long=1)
    # the crate's core (behind the panels)
    t.box((-X + RECESS, -Y + RECESS, Z0), (X - RECESS, Y - RECESS, Z1), long=0)
    # rails: top and bottom bands round all four faces, 0.16 m tall, their faces on X / Y
    for za, zb in ((Z0, Z0 + .17), (Z1 - .17, Z1)):
        for sy in (-1, 1):
            lo, hi = sorted((sy * (Y - .1), sy * Y))
            t.box((-X + PS, lo, za), (X - PS, hi, zb), long=0)
        for sx in (-1, 1):
            lo, hi = sorted((sx * (X - .1), sx * X))
            t.box((lo, -Y + PS, za), (hi, Y - PS, zb), long=1)
    # posts at the corners, 3 cm proud of the rails, and a middle stile on the long faces' back
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = sx * (X + PO - PS), sy * (Y + PO - PS)
            t.box((cx - PS, cy - PS, Z0 - .02), (cx + PS, cy + PS, Z1), long=2)
    # panels sunk RECESS behind the rails: lilac, with A06's gold line (a rectangle with notched corners) on them
    PZ0, PZ1 = Z0 + .17, Z1 - .17

    def panel(i, frame_m, w0, w1):
        """A panel in a face frame (x along the face, y out of it, z up), from w0 to w1 along the face."""
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        for v in bm.verts:
            v.co = frame_m @ Vector((w0 if v.co.x < 0 else w1, -.01 if v.co.y < 0 else .015, PZ0 if v.co.z < 0 else PZ1))
        ob = k.new_object("ip saw cart panel %d" % i, bm, col, slots=("lilac",))
        p.world_uvs(ob)
        for d in ob.data.uv_layers[0].data:                 # A06's smooth paint: one plank's colour, no grain
            d.uv = (d.uv[0] * .06 + .3, d.uv[1] * .06 + .55)
        k.bevel(ob, .006, 1)
        objs.append(ob)
        ins, nt, wd, hh = .07, .05, .022, .012     # A06's gold line: inset, corner notch, width, height
        ga, gb, za, zb = w0 + ins, w1 - ins, PZ0 + ins, PZ1 - ins
        segs = [((ga + nt, za - wd * .5), (gb - nt, za + wd * .5)), ((ga + nt, zb - wd * .5), (gb - nt, zb + wd * .5)),
                ((ga - wd * .5, za + nt), (ga + wd * .5, zb - nt)), ((gb - wd * .5, za + nt), (gb + wd * .5, zb - nt))]
        for cx, cz, sx_, sz_ in ((ga, za, 1, 1), (gb, za, -1, 1), (ga, zb, 1, -1), (gb, zb, -1, -1)):
            segs.append(((min(cx, cx + sx_ * nt), cz + sz_ * nt - wd * .5), (max(cx, cx + sx_ * nt), cz + sz_ * nt + wd * .5)))
            segs.append(((cx + sx_ * nt - wd * .5, min(cz, cz + sz_ * nt)), (cx + sx_ * nt + wd * .5, max(cz, cz + sz_ * nt))))
        for (u0, v0), (u1, v1) in segs:
            t.box((u0, .01, v0), (u1, .015 + hh, v1), long=0 if u1 - u0 > v1 - v0 else 2, m=frame_m, mat=z.GOLD)

    def face(sx, sy):
        """The frame of a crate face sunk RECESS: x along it, y out, z up."""
        m = Matrix.Identity(4)
        if sy:
            xa, ya = Vector((sy, 0, 0)), Vector((0, sy, 0))
            o = Vector((0, sy * (Y - RECESS), 0))
        else:
            xa, ya = Vector((0, -sx, 0)), Vector((sx, 0, 0))
            o = Vector((sx * (X - RECESS), 0, 0))
        for i, v in enumerate((xa, ya, ZV, o)):
            m.col[i][:3] = v
        return m

    half_x, half_y = X - PS * 2 + PO, Y - PS * 2 + PO
    panel(0, face(0, 1), -half_x, -.06)                   # the front, split by the blade's slot
    panel(1, face(0, 1), .06, half_x)
    panel(2, face(0, -1), -half_x, half_x)
    panel(3, face(1, 0), -half_y, half_y)
    panel(4, face(-1, 0), -half_y, half_y)
    # gold corner blocks over the posts' tops with bolts, A06's domed knobs on them; gold plates at the posts' feet
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = sx * (X + PO - PS), sy * (Y + PO - PS)
            g = PS + .025
            t.box((cx - g, cy - g, Z1 - .13), (cx + g, cy + g, Z1 + .05), long=2, mat=z.GOLD)
            for zz in (Z1 - .04,):
                t.bolt((cx + sx * g, cy, zz), (sx, 0, 0), r=.022, h=.012)
                t.bolt((cx, cy + sy * g, zz), (0, sy, 0), r=.022, h=.012)
            for (n, off) in (((sx, 0, 0), Vector((sx * (PS + .004), 0, 0))), ((0, sy, 0), Vector((0, sy * (PS + .004), 0)))):
                lo = Vector((cx, cy, Z0 - .02)) + off
                d = Vector(n) * .014
                a_ = Vector((abs(n[1]), abs(n[0]), 0)) * (PS + .01)
                t.box(tuple(min(q) for q in zip(lo - a_, lo - a_ + d, lo + a_, lo + a_ + d)),
                      tuple(max(q) + (.2 if i == 2 else 0) for i, q in enumerate(zip(lo - a_, lo - a_ + d, lo + a_, lo + a_ + d))),
                      long=2, mat=z.GOLD)
                t.bolt(lo + d + Vector((0, 0, .1)), n, r=.02, h=.011)
            knob = k.lathe([(0.0, 0.0), (.075, 0.0), (.075, .015), (.06, .025), (.085, .045), (.09, .07), (.08, .1), (.06, .125),
                            (.03, .14), (0.0, .145)], segments=24, close_bottom=True)
            bmesh.ops.translate(knob, verts=knob.verts, vec=Vector((cx, cy, Z1 + .05)))
            kn = k.new_object("ip saw cart knob %d %d" % (sx, sy), knob, col, slots=("gold",))
            p.world_uvs(kn)
            objs.append(kn)
    # gold bolts along the rails near the posts
    for sy in (-1, 1):
        for xx in (-X + .25, X - .25):
            for zz in (Z0 + .085, Z1 - .085):
                t.bolt((xx, sy * Y, zz), (0, sy, 0), r=.022, h=.012)
    # the crank on the east end: a gold wheel with six spokes and a handle, proud of the sunk panel
    cx, cy, cz, rw = X + .05, 0.0, (PZ0 + PZ1) * .5, .14
    for q in range(16):
        a, b = 2 * math.pi * q / 16, 2 * math.pi * (q + 1) / 16
        t.log((cx, cy + rw * math.cos(a), cz + rw * math.sin(a)), (cx, cy + rw * math.cos(b), cz + rw * math.sin(b)), .018,
              mat=z.GOLD, seg=6, ends=False)
    for q in range(6):
        a = math.pi * q / 3 + .3
        t.log((cx, cy, cz), (cx, cy + rw * math.cos(a), cz + rw * math.sin(a)), .011, mat=z.GOLD, seg=6)
    t.log((X - RECESS, cy, cz), (cx + .03, cy, cz), .035, mat=z.GOLD, seg=10)
    hx, hz = cy + rw * math.cos(.3), cz + rw * math.sin(.3)
    t.log((cx, hx, hz), (cx + .06, hx, hz), .012, mat=z.GOLD, seg=6)
    t.log((cx + .06, hx, hz), (cx + .06, hx + .1, hz), .02, mat=z.GOLD, seg=8)
    # A06's shaft: round gold arms out of the crate to the bearings each side of the blade
    for sx in (-1, 1):
        t.log((sx * .2, Y - RECESS, BLADE_C.z), (sx * .2, BLADE_C.y, BLADE_C.z), .05, mat=z.GOLD, seg=12)
        t.log((sx * .14, BLADE_C.y, BLADE_C.z), (sx * .26, BLADE_C.y, BLADE_C.z), .08, mat=z.GOLD, seg=14)
    t.log((-.14, BLADE_C.y, BLADE_C.z), (.14, BLADE_C.y, BLADE_C.z), .035, mat=z.IRON)
    objs.append(t.obj("ip saw cart", col, bev=.014))
    # snow: cushions along the four top rails and a fill inside
    for (a, b, w) in (((-X, Y - .05), (X, Y - .05), .14), ((-X, -Y + .05), (X, -Y + .05), .14),
                      ((X - .05, -Y), (X - .05, Y), .14), ((-X + .05, -Y), (-X + .05, Y), .14)):
        objs.append(p.snow("ip saw cart snow %d" % len(objs), a, b, w, Z1, .06, 917 + len(objs), droop=.06, over=.04,
                           taper=(False, False), col=col))
    objs.append(p.snow("ip saw cart snow fill", (-X + .1, 0.0), (X - .1, 0.0), 2 * Y - .16, Z1 - .05, .09, 931,
                       droop=.02, over=.0, col=col))
    # the wheels (A06): a thick rounded steel tyre with a small flange on the rail's inside, a dished gold disc with a
    # raised ring and a stepped boss, outside the chassis
    for sx in (-1, 1):
        for y in (-WY, WY):
            x0 = sx * (WX - .05)
            objs.append(lathe_x("ip saw cart tyre %d %d" % (sx, int(y * 100)),
                                [(.17, 0.0), (.245, 0.0), (.245, .01), (.222, .018), (.222, .025), (.228, .045), (.228, .075),
                                 (.222, .092), (.205, .1), (.178, .1), (.17, .092)], x0, sx, y, WZ, "steel", col, seg=32, caps=False))
            polar_uv(objs[-1], y, WZ)
            objs.append(lathe_x("ip saw cart wheel %d %d" % (sx, int(y * 100)),
                                [(0.0, .02), (.178, .02), (.178, .075), (.165, .088), (.145, .09), (.13, .08), (.1, .072),
                                 (.078, .076), (.078, .1), (.07, .11), (.055, .115), (.055, .13), (.04, .142), (0.0, .147)],
                                x0, sx, y, WZ, "gold", col, seg=32))
    objs += blade(col)
    return objs


def blade(col):
    """A06's blade: 36 raked teeth, an iron disc 3 cm thick, a gold boss and a ring of bolts each side."""
    bm = bmesh.new()
    n, th = 36, .015
    ring = []
    for i in range(n):
        a = 2 * math.pi * i / n
        b = a + 2 * math.pi / n * .72
        ring += [(BLADE_R * math.cos(a), BLADE_R * math.sin(a)), (.49 * math.cos(b), .49 * math.sin(b))]
    faces = []
    for x in (th, -th):
        faces.append([bm.verts.new((x, BLADE_C.y + yy, BLADE_C.z + zz)) for yy, zz in ring])
    bm.faces.new(faces[0])
    bm.faces.new(list(reversed(faces[1])))
    for i in range(len(ring)):
        j = (i + 1) % len(ring)
        bm.faces.new((faces[0][i], faces[0][j], faces[1][j], faces[1][i]))
    for x in (th, -th):                                  # the centre plate, a little proud
        s = 1 if x > 0 else -1
        plate = k.lathe([(0.0, 0.0), (.22, 0.0), (.21, .008), (0.0, .008)], segments=28, close_bottom=True, close_top=True)
        rot = Matrix.Rotation(math.radians(90 * s), 3, "Y")
        for v in plate.verts:
            v.co = rot @ v.co + Vector((x, BLADE_C.y, BLADE_C.z))
        tmp = bpy.data.meshes.new("tmp plate")
        plate.to_mesh(tmp)
        bm.from_mesh(tmp)
        bpy.data.meshes.remove(tmp)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    disc = k.new_object("ip saw blade", bm, col, slots=("steel",))
    polar_uv(disc, BLADE_C.y, BLADE_C.z)
    k.bevel(disc, .004, 1, angle=40)
    t = z.Timber(921)
    for s in (-1, 1):
        for q in range(6):
            a = 2 * math.pi * q / 6
            t.bolt((s * (th + .026), BLADE_C.y + .145 * math.cos(a), BLADE_C.z + .145 * math.sin(a)), (s, 0, 0), r=.02, h=.013)
    hub = t.obj("ip saw blade hub", col, bev=0)
    bosses = [lathe_x("ip saw blade boss %d" % s, [(0.0, 0.0), (.19, 0.0), (.19, .012), (.175, .018), (.11, .02), (.1, .045),
                                                   (.065, .08), (0.0, .095)],
                      s * (th + .008), s, BLADE_C.y, BLADE_C.z, "gold", col, seg=20) for s in (-1, 1)]
    bm = bmesh.new()                                     # one hub object: the bosses with the bolts
    for o in [hub] + bosses:
        mats = [m.name for m in o.data.materials]
        tmp = o.data.copy()
        for poly in tmp.polygons:
            poly.material_index = 1 if mats[poly.material_index].lower().endswith("gold") else 0
        bm.from_mesh(tmp)
        bpy.data.meshes.remove(tmp)
    for o in [hub] + bosses:
        bpy.data.objects.remove(o, do_unlink=True)
    hub = k.new_object("ip saw blade hub", bm, col, slots=("steel", "gold"))
    return [disc, hub]


# ------------------------------------------------------------------ the strip (one metre, its own frame: the slab's centre)

def strip():
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    hx, hy, hz = (STRIP - .04) * .5, (RAIL_LEN / SEGS + .02) * .5, THICK * .5
    for v in bm.verts:
        v.co = Vector((hx if v.co.x > 0 else -hx, hy if v.co.y > 0 else -hy, hz if v.co.z > 0 else -hz))
    along = [e for e in bm.edges if abs((e.verts[0].co - e.verts[1].co).normalized().y) > .9]
    bmesh.ops.bevel(bm, geom=along, offset=.05, segments=3, affect="EDGES", profile=.5)
    ob = k.new_object("ip saw strip", bm, p.collection(STRIP_COL), slots=("ice",))
    p.world_uvs(ob)
    return [ob]


# ------------------------------------------------------------------ stills

def place(col_name, h, into):
    for o in bpy.data.collections[col_name].objects:
        c = o.copy()
        into.objects.link(c)
        c.matrix_world = h @ o.matrix_world


def stills(only=()):
    import ip_bank as bank
    os.makedirs(os.path.join(OUT, "ref"), exist_ok=True)
    bank.context()
    if "ctx band" in bpy.data.objects:
        bpy.data.objects.remove(bpy.data.objects["ctx band"], do_unlink=True)
    ctx = p.collection("ip context")
    carts = {0: 9.0, 1: 4.0}                            # metres out along each rail
    for i, a in enumerate(RAILS):
        hc = frame(a, RIN + carts[i], CART_Z)
        place(CART_COL, hc, ctx)
        for q in range(SEGS):
            s = q + .5
            since = (carts[i] - s) / 3.0
            f = 1.0 if .3 < since < 1.6 else 0.0
            h = frame(a, RIN + s) @ Matrix.Translation((0, 0, -.9 * f)) @ Matrix.Rotation(math.radians(22 * f), 4, "Y") \
                @ Matrix.Translation((0, 0, -THICK * .5))
            place(STRIP_COL, h, ctx)
    for name in (CART_COL, STRIP_COL):
        for o in bpy.data.collections[name].objects:
            o.hide_render = True
    k.preview_materials()
    sc, cam = k.still_setup(1200, 800, 35)
    k.neutral_light(sc)
    a06 = k.sheet("A06")
    hc = frame(RAILS[0], RIN + carts[0], CART_Z)
    hr = frame(RAILS[1], RIN)

    def H(m, v):
        return tuple(m @ Vector(v))

    shots = [
        ("saws_ipx03", tuple(C + D(252) * 21.0 + ZV * 3.2), tuple(C + D(226) * 30.0 + ZV * .2), 22, (k.exact("03"), None)),
        ("cart_a06", H(hc, (2.7, 2.6, 1.7)), H(hc, (0.0, .2, .65)), 34, (a06, (340, 370, 655, 615))),
        ("blade_a06", H(hc, (1.7, 1.9, .7)), H(hc, (0.0, .75, .45)), 40, (a06, (662, 400, 842, 615))),
        ("rail_a06", H(hr, (3.4, -1.8, 1.1)), H(hr, (1.3, 3.0, 0.0)), 32, (a06, (15, 410, 335, 610))),
        ("strip_open", H(hc, (3.0, -6.5, 2.0)), H(hc, (0.0, -2.0, -.2)), 30, (a06, (858, 415, 1105, 595))),
        ("band_edge", tuple(C + D(203) * 38.5 + ZV * 1.4), tuple(C + D(193) * 30.0), 26, None),
        # 12-21: the natural edges up close - the outer arc low along it, the inner arc from the moat, the lane
        ("band_outer", tuple(C + D(150) * 37.6 + ZV * .9), tuple(C + D(141) * 34.6 + ZV * -.25), 30, None),
        ("band_inner", tuple(C + D(128) * 17.4 + ZV * .8), tuple(C + D(137) * 20.3 + ZV * -.25), 30, None),
        ("band_lane", (-30.0, 61.0, 1.2), (-25.0, 69.6, -.1), 30, None),
        ("band_top", (-22.0, 70.0, 11.0), (-22.0, 70.01, 0.0), 30, None),
        ("u_i03", (-31.9, 55.46, 1.7), (-33.87, 66.96, 0.0), 17.5, None),       # Unity ip_i03's eye
    ]
    for name, e, t_, lens, ref in shots:
        if only and not any(o in name for o in only):
            continue
        z.shoot(sc, cam, OUT, name, e, t_, lens, ref)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    band_obs, prints = band()
    ice_obs = band_obs + rails()
    c = cart()
    s = strip()
    print("IP_SAWS ice", len(ice_obs), k.tris(ice_obs), "band", k.tris(band_obs[:1]), "frost", k.tris(band_obs[1:2]),
          "brash", len(prints), k.tris(band_obs[2:]), "cart", len(c), k.tris(c), "strip", k.tris(s))
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    if "export" in args:
        print("IP_EXPORT", k.export(COL, "ip_ice", "Ice", lod=False))
        print("IP_EXPORT", k.export(CART_COL, "ip_saw_cart", "Ice", pivot=Matrix.Identity(4), lod=False))
        print("IP_EXPORT", k.export(STRIP_COL, "ip_saw_strip", "Ice", pivot=Matrix.Identity(4), lod=False))
        write_brash(prints)
        print("IP_BRASH", len(prints), BRASH)
    if "stills" in args or any(a.startswith("stills=") for a in args):
        stills([a[7:] for a in args if a.startswith("stills=")])


if __name__ == "__main__":
    main()

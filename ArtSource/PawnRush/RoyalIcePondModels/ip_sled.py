"""Z1 of the royal ice pond (R1120 step 6, 2026-12-21, after the user's "확정, 다음" on the bank ring): the sled hill and
the chute, from sheet IP_A04 (the wooden platform with its ramp and snow-capped rails, the candy-striped slide, the
A-frame trestle, the long chute on trestles, the candy pole with the gold ball).

    blender -b --factory-startup --python ip_sled.py [-- stills] [-- export]

Judged on the grey box, so every piece sits where RoyalIcePondBuilder.Entry puts its collider (builder constants:
RampZ0 5, HillZ0 12, HillZ1 18, HillX 4.5, RampHalf 1.5, ChuteHalf 1.5, ChuteRail 1.2, ChuteRailZ1 29, BankY 4.4,
HillY 6.6, Gate (0, 6.6, 17.5), ChuteFoot (-1.6, 0, 31)):
- the walk up (3 m, 17.4 degrees): planks across with gold studs; its sides (the grey "walk's sides", 0.3 m thick, level
  top 7.5) a boarded balustrade along the slope and, above it, spindles up to a level top rail - the collider's height;
- the deck (9 x 6 m at 6.6): boards along it, a fascia, a board skirt behind proud posts and X braces down to the yard;
  1.2 m rails round it (spindles, snow on the top rail, gold balls on the corners); candy poles at the chute's gate and
  at the foot of the walk;
- the chute (3 m, 26 degrees, 15.1 m): a plank bed, candy-striped sides as high as the grey rails (1.2 m) with a round
  top roll, joists under it; over the yard the grey 3 m "trestle" block as a board skirt with posts; in the moat the
  three trestles (no colliders) as A-frames.
Covers: "IP sled hill*" (the walk, its sides, the deck, its top and rails) and "IP chute*" (the chute, its rails, the
trestle block and the three trestles).
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ip_kit as k   # noqa: E402
import ip_parts as p   # noqa: E402
import ip_z3_kit as z   # noqa: E402  (Timber: boards, logs, bolts on the wood tile's painted planks)
import ip_walls as w   # noqa: E402
import bpy, bmesh   # noqa: E402
from mathutils import Matrix, Vector   # noqa: E402

BANK, HILL = 4.4, 6.6
RZ0, HZ0, HZ1, HX = 5.0, 12.0, 18.0, 4.5
RH = 1.5                          # the walk's half width
SIDE0, SIDE1, SIDE_TOP = 1.5, 2.4, 7.5     # 12-21 "두껍게 해": 0.9 m (builder WalkSide), the piers 1.1 m (WalkPier)
PIER1 = 2.6
CH, CH_RAIL, CH_RAIL_Y = 1.5, 1.2, 29.0
GATE = Vector((0.0, 17.5, HILL))  # Blender (x, y = builder z, z = builder y)
FOOT = Vector((-1.6, 31.0, 0.0))
YARD_Y1 = 21.5                    # the grey trestle block's end (YardZ1 + 0.5)
RAIL_H = 1.2
COL = "ip sled"
OUT = os.path.join(HERE, "stills", "z1", "sled")
BLEND = os.path.join(HERE, "ip_sled.blend")
p.DEFAULT = COL

K_WALK = (HILL - BANK) / (HZ0 - RZ0)
AL = math.atan(K_WALK)


def walk_z(y):
    return BANK + (y - RZ0) * K_WALK


def cols(m, c0, c1, c2, o):
    m = Matrix.Identity(4)
    for i, v in enumerate((c0, c1, c2, o)):
        m.col[i][:3] = v
    return m


def mm(m, c, ang):
    """frame m, moved to local c, its x turned up by ang (radians) about its y."""
    return m @ Matrix.Translation(Vector(c)) @ Matrix.Rotation(-ang, 4, "Y")


def bar(t, m, a, b, w, d, mat=z.WOOD):
    """A board from local a to local b in the x-z plane of frame m, w wide across (local y), d thick."""
    a, b = Vector(a), Vector(b)
    ln = math.hypot(b.x - a.x, b.z - a.z)
    ang = math.atan2(b.z - a.z, b.x - a.x)
    t.box((-ln * .5, -w * .5, -d * .5), (ln * .5, w * .5, d * .5), long=0, m=mm(m, (a + b) * .5, ang), mat=mat)


# ------------------------------------------------------------------ meshes with a slot of their own (stripe, stone)

class Mesh:
    def __init__(self):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")

    def box(self, m, lo, hi, uvf):
        """A box lo..hi in frame m; uvf(local co, axis of the face's normal) -> (u, v)."""
        lo, hi = Vector(lo), Vector(hi)
        vs = {}
        for i in (0, 1):
            for j in (0, 1):
                for kk in (0, 1):
                    vs[(i, j, kk)] = self.bm.verts.new(m @ Vector(((lo.x, hi.x)[i], (lo.y, hi.y)[j], (lo.z, hi.z)[kk])))
        for a in range(3):
            b, c = [i for i in range(3) if i != a]
            for s in (0, 1):
                ids = []
                for i_, j_ in ((0, 0), (1, 0), (1, 1), (0, 1)):
                    idx = [0, 0, 0]
                    idx[a], idx[b], idx[c] = s, i_, j_
                    ids.append(tuple(idx))
                f = self.bm.faces.new([vs[i] for i in ids])
                for lp, idx in zip(f.loops, ids):
                    co = Vector([(lo, hi)[idx[i]][i] for i in range(3)])
                    lp[self.uv].uv = uvf(co, a)

    def tube(self, m, p0, p1, r, uvf, seg=12):
        """A closed round bar p0 -> p1 along local x of frame m; uvf(local x, angle) -> (u, v)."""
        rings = []
        for x in (p0, p1):
            rings.append([self.bm.verts.new(m @ Vector((x, r * math.cos(2 * math.pi * i / seg), r * math.sin(2 * math.pi * i / seg))))
                          for i in range(seg)])
        for i in range(seg):
            j = (i + 1) % seg
            f = self.bm.faces.new((rings[0][i], rings[0][j], rings[1][j], rings[1][i]))
            f.smooth = True
            for lp, (x, ii) in zip(f.loops, ((p0, i), (p0, i + 1), (p1, i + 1), (p1, i))):
                lp[self.uv].uv = uvf(x, 2 * math.pi * ii / seg)
        for ring, rev in ((rings[0], True), (rings[1], False)):
            f = self.bm.faces.new(list(reversed(ring)) if rev else ring)
            for lp in f.loops:
                lp[self.uv].uv = (0.0, 0.0)

    def obj(self, name, slot, bev=.02, seg=2):
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        ob = k.new_object(name, self.bm, p.collection(COL), slots=(slot,))
        if bev:
            k.bevel(ob, bev, seg, angle=40)
        return ob


STRIPE = .5         # stripe UV per metre: a band 0.6 m (the tile's band is 0.3), about the sheet's


def pole(name, x, y, z0, h, r=.14):
    """A06's candy pole: a stone base, a striped shaft (the helix: two periods round), a gold collar and ball."""
    base = k.lathe([(.0, 0.0), (.26, 0.0), (.26, .2), (.21, .26), (.19, .32), (0.0, .32)], segments=8, close_bottom=True)
    bmesh.ops.translate(base, verts=base.verts, vec=Vector((x, y, z0)))
    stone = k.new_object(name + " base", base, p.collection(COL), slots=("stone",))
    p.world_uvs(stone)
    k.bevel(stone, .02, 2, angle=30)
    seg = 20
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    rows = []
    zs = [z0 + .32 + (h - .32 - .12) * i / 12 for i in range(13)]
    for zz in zs:
        rows.append([bm.verts.new((x + r * math.cos(2 * math.pi * i / seg), y + r * math.sin(2 * math.pi * i / seg), zz))
                     for i in range(seg + 1)])
    for r0, r1, za, zb in zip(rows, rows[1:], zs, zs[1:]):
        for i in range(seg):
            f = bm.faces.new((r0[i], r0[i + 1], r1[i + 1], r1[i]))
            f.smooth = True
            for lp, (ii, zz) in zip(f.loops, ((i, za), (i + 1, za), (i + 1, zb), (i, zb))):
                lp[uv].uv = (1.2 * ii / seg + (zz - z0) * .55, zz)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    shaft = k.new_object(name + " shaft", bm, p.collection(COL), slots=("stripe",))
    collar = k.lathe([(0.0, 0.0), (r + .05, 0.0), (r + .05, .06), (r + .02, .12), (0.0, .12)], segments=16, close_bottom=True)
    bmesh.ops.translate(collar, verts=collar.verts, vec=Vector((x, y, z0 + h - .12)))
    gold = k.new_object(name + " collar", collar, p.collection(COL), slots=("gold",))
    p.world_uvs(gold)
    return [stone, shaft, gold, p.ball(name + " ball", x, y, z0 + h - .02, r=.2)]


# ------------------------------------------------------------------ the walk up

def walk():
    """IPX_01 (the exact concept from the entry): a ramp of stone slabs between two stone walls with level tops (the grey
    sides, 0.3 m thick, top 7.5) in the confirmed wall (ip_walls.tiled_face), coping and a snow pillow on them, a stone
    pier with the gold ball at the foot of each (the grey piers), snow along the ramp's edges and the walls' feet."""
    rng = random.Random(21)
    st = w.Stones()
    parts = []
    # the ramp's slabs: rows along the slope (local z), stones across (local x), faces 1.5 cm proud of the grey slope
    up = (0, -math.sin(AL), math.cos(AL))
    mf = cols(None, (1, 0, 0), (0, math.sin(AL), -math.cos(AL)), (0, math.cos(AL), math.sin(AL)), (0, RZ0, BANK))
    length = (HZ0 - RZ0) / math.cos(AL)
    s0 = 0.0
    while s0 < length - .05:
        s1 = min(s0 + rng.uniform(.62, .78), length)
        if length - s1 < .3:
            s1 = length
        st.course_run(mf, -RH, RH, s0 + w.JOINT * .5, s1 - w.JOINT * .5, rng, lo=.6, hi=1.15, yf=-.015, yb=.14)
        s0 = s1
    parts.append(st.obj("ip sled walk floor", p.collection(COL), bev=w.TBEV))
    # the walls: both faces of each, the coping through the 0.3 m, the bed behind the stones
    st = w.Stones()
    top = SIDE_TOP - .3
    for sx in (-1, 1):
        inner, outer = sx * SIDE0, sx * SIDE1
        runs = [((inner, HZ0), (inner, RZ0 + .9)), ((outer, RZ0 + .9), (outer, HZ0))] if sx > 0 else \
               [((inner, RZ0 + .9), (inner, HZ0)), ((outer, HZ0), (outer, RZ0 + .9))]
        for a, b in runs:
            w.tiled_face(st, a, b, BANK, top, rng, u0=a[1] * .37, v0=BANK)
        cm = w.frame((inner, HZ0), (inner, RZ0 + .9)) if sx > 0 else w.frame((inner, RZ0 + .9), (inner, HZ0))
        st.course_run(cm, -.02, HZ0 - RZ0 - .9 + .02, top, SIDE_TOP, rng, lo=1.1, hi=1.7, yf=-.05,
                      yb=SIDE1 - SIDE0 + .05, back=False)
    parts.append(st.obj("ip sled walk walls", p.collection(COL), bev=w.TBEV))
    # the piers at the foot: their stones' faces on the grey piers (RoyalIcePondBuilder WalkPier)
    for sx in (-1, 1):
        x0, x1 = sorted((sx * (SIDE0 + .05), sx * (PIER1 - .05)))
        pier = p.pier("ip sled walk pier %d" % sx, x0, x1, RZ0 - .2, RZ0 + .9, BANK, SIDE_TOP + .45, 61 + sx,
                      col=p.collection(COL), v0=BANK)
        # IPX_01: a thin snow layer on the cap, the ball sitting on it (the bank's mound is a third of the cap deep)
        base = SIDE_TOP + .45 + .32
        mound, ball = pier[1], pier[2]
        h = max(v.co.z for v in mound.data.vertices) - base
        for v in mound.data.vertices:
            if v.co.z > base:
                v.co.z = base + (v.co.z - base) * .3
        for v in ball.data.vertices:
            v.co.z -= h * .62 * .7
        parts += pier
    # snow: on the copings, along the ramp's edges, at the walls' feet in the yard
    for sx in (-1, 1):
        xm = sx * (SIDE0 + SIDE1) * .5
        parts.append(p.snow("ip sled walk wall snow", (xm, RZ0 + 1.05), (xm, HZ0 - .1), SIDE1 - SIDE0 - .05, SIDE_TOP, .2, 31 + sx,
                            droop=.07, over=.06, step=.16, flush=True))
        # (12-21, the user: "전체적인 눈 배치랑 눈 그래픽을 업그래이드 시켜 봐 사진같이 어색한 부분이 많아") the ramp's edge snow was a tube
        # 0.34 m across all the way up, the foot drift a bar: now snow blown against the walls' feet, broken into drifts,
        # feathered into the slabs (their tops 1.5 cm over the grey slope) and the yard's flags
        y0, y1 = RZ0 + .95, HZ0 - .2
        parts.append(p.drift("ip sled walk edge snow %d" % sx,
                             [((sx * SIDE0, y0, walk_z(y0) + .015), (sx * SIDE0, y1, walk_z(y1) + .015), (-sx, 0), (0, 0))],
                             .5, .19, 35 + sx))
        parts.append(p.drift("ip sled walk foot drift %d" % sx,
                             [((sx * SIDE1, RZ0 + .9, BANK), (sx * SIDE1, HZ0, BANK), (sx, 0), (1.2, 1.6))], .7, .24, 37 + sx))
    return parts


# ------------------------------------------------------------------ the deck on the hill

def rail_run(t, caps, p0, p1, posts_at, deck=HILL, top=HILL + RAIL_H):
    """A04's deck rail along p0 -> p1 (Blender xy, the grey rail's middle line): a bottom rail, posts at posts_at, square
    spindles every 0.26 m and a top rail, inside the grey rail's 0.2 m (the top rail 3 cm over each side)."""
    m = z.frame_xy(p0, p1)
    L = (Vector(p1) - Vector(p0)).length
    t.box((0.0, -.1, deck + .04), (L, .1, deck + .2), long=0, m=m)
    t.box((0.0, -.09, deck + .62), (L, .09, deck + .74), long=0, m=m)
    t.box((-.02, -.13, top - .22), (L + .02, .13, top - .04), long=0, m=m)
    stops = sorted(set([0.0, L] + list(posts_at)))
    for a in posts_at:
        t.box((a - .15, -.15, deck), (a + .15, .15, top + .04), long=2, m=m)
    for a, b in zip(stops, stops[1:]):
        a2, b2 = a + (.15 if a in posts_at else .02), b - (.15 if b in posts_at else .02)
        n = max(1, round((b2 - a2) / .5))
        for i in range(n):
            c = a2 + (b2 - a2) * (i + .5) / n
            for z0, z1 in ((deck + .2, deck + .62), (deck + .74, top - .22)):
                t.box((c - .06, -.06, z0), (c + .06, .06, z1), long=2, m=m)
    for a in posts_at:
        caps.append(m @ Vector((a, 0.0, top + .04)))


def deck():
    t = z.Timber(seed=13)
    parts = []
    # deck boards along the way (north), 25 cm
    x = -HX
    while x < HX - .05:
        t.box((x + .008, HZ0 + .02, HILL - .06), (min(x + .25, HX) - .008, HZ1 - .02, HILL + .015), long=1)
        x += .25
    # the fascia round it, under the rails
    for a, b in (((-HX - .06, HZ0 - .06), (-HX + .06, HZ1 + .06)), ((HX - .06, HZ0 - .06), (HX + .06, HZ1 + .06))):
        t.box((a[0], a[1], HILL - .3), (b[0], b[1], HILL - .04), long=1)
    for y in (HZ0, HZ1):
        for xa, xb in ((-HX, -SIDE1), (SIDE1, HX)) if y == HZ0 else ((-HX, -CH), (CH, HX)):
            t.box((xa, y - .06, HILL - .3), (xb, y + .06, HILL - .04), long=0)
    # the skirt: vertical boards set in the grey faces; posts and X braces 8 cm proud of them
    faces = [  # (p0, p1) along each face, the viewer on its right (outside)
        ((-HX, HZ1), (-HX, HZ0)), ((HX, HZ0), (HX, HZ1)),
        ((-HX, HZ0), (-SIDE1, HZ0)), ((SIDE1, HZ0), (HX, HZ0)),
        ((HX, HZ1), (CH, HZ1)), ((-CH, HZ1), (-HX, HZ1)),
    ]
    low, high = BANK, HILL - .3
    for p0, p1 in faces:
        m = z.frame_xy(p0, p1)
        L = (Vector(p1) - Vector(p0)).length
        n = max(1, round(L / .22))
        for i in range(n):
            t.box((L * i / n + .006, 0.0, low), (L * (i + 1) / n - .006, .06, high), long=2, m=m)
        posts = [.0, L] + ([L * .5] if L > 4 else [])
        for a in posts:
            a = min(max(a, .15), L - .15)
            t.box((a - .15, -.08, low), (a + .15, .1, high), long=2, m=m)
        posts = sorted(min(max(a, .15), L - .15) for a in posts)
        for a, b in zip(posts, posts[1:]):
            a2, b2 = a + .15, b - .15
            for (xa, za), (xb, zb) in (((a2, low + .1), (b2, high - .1)), ((a2, high - .1), (b2, low + .1))):
                bar(t, m, (xa, -.05, za), (xb, -.05, zb), .06, .12)
            t.bolt(((a2 + b2) * .5, -.08, (low + high) * .5), (0, -1, 0), r=.05, m=m)
    # 1.2 m rails round the deck (the grey rails' middle lines), corner posts on their own
    caps = []
    for sx in (-1, 1):
        x = sx * (HX - .1)
        rail_run(t, caps, (x, HZ0 + .2), (x, HZ1 - .2), [2.8])
        rail_run(t, caps, (sx * (HX - .2), HZ0 + .1), (sx * SIDE1, HZ0 + .1), [])
        rail_run(t, caps, (sx * (HX - .2), HZ1 - .1), (sx * (SIDE1 + .17), HZ1 - .1), [])
    corners = []
    for sx in (-1, 1):
        for y in (HZ0 + .1, HZ1 - .1):
            c = Vector((sx * (HX - .1), y, 0))
            t.box((c.x - .17, c.y - .17, HILL - .3), (c.x + .17, c.y + .17, HILL + RAIL_H + .04), long=2)
            corners.append(Vector((c.x, c.y, HILL + RAIL_H + .04)))
    parts.append(t.obj("ip sled deck", p.collection(COL), bev=.012))
    # A04's post caps: a pale stone block with a snow pillow; the gold balls on the corners
    for i, c in enumerate(corners + caps):
        hw = .23 if i < len(corners) else .2
        parts.append(p.box("ip sled deck cap %d" % i, c.x - hw, c.x + hw, c.y - hw, c.y + hw, c.z, c.z + .2, slot="stone",
                           bev=.03))
        if i >= len(corners):
            parts.append(p.snow("ip sled deck cap snow", (c.x - hw + .05, c.y), (c.x + hw - .05, c.y), 2 * hw - .04, c.z + .2,
                                .12, 50 + i, droop=.06, over=.05, step=.1))
    parts.append(k.join([p.ball("ip sled deck ball %d" % i, c.x, c.y, c.z + .2, r=.22) for i, c in enumerate(corners)],
                        "ip sled deck balls"))
    for sx in (-1, 1):
        parts += pole("ip sled gate pole %d" % sx, sx * (SIDE1 + .1), HZ1 - .1, HILL, 2.6)
    # snow on the top rails, and low drifts at the deck's foot on the yard (not on the walk)
    top = HILL + RAIL_H
    for sx in (-1, 1):
        x = sx * (HX - .1)
        parts.append(p.snow("ip sled deck rail snow", (x, HZ0 + .35), (x, HZ1 - .35), .32, top - .04, .17, 41 + sx, droop=.08,
                            over=.04, step=.16))
        parts.append(p.snow("ip sled deck rail snow", (sx * (HX - .35), HZ0 + .1), (sx * (SIDE1 + .3), HZ0 + .1), .32, top - .04, .17,
                            43 + sx, droop=.08, over=.04, step=.16))
        parts.append(p.snow("ip sled deck rail snow", (sx * (HX - .35), HZ1 - .1), (sx * (SIDE1 + .45), HZ1 - .1), .32, top - .04, .17,
                            45 + sx, droop=.08, over=.04, step=.16))
        # (12-21) the deck's skirt on the yard: drifts along its front (piled into the walk wall's corner), sides and back
        parts.append(p.drift("ip sled hill drift %d" % sx,
                             [((sx * SIDE1, HZ0, BANK), (sx * HX, HZ0, BANK), (0, -1), (1.6, 0)),
                              ((sx * HX, HZ0 + .15, BANK), (sx * HX, HZ1, BANK), (sx, 0), (0, 0)),
                              ((sx * HX, HZ1, BANK), (sx * (CH + .25), HZ1, BANK), (0, 1), (0, 0))], .7, .22, 47 + sx))
    return parts


# ------------------------------------------------------------------ the chute

def chute_frame():
    d = FOOT - GATE
    fwd = d.normalized()
    side = Vector((d.y, -d.x, 0.0)).normalized()          # builder (d.z, -d.x): to the east of the way down
    n = side.cross(fwd)
    if n.z < 0:
        n = -n
    return cols(None, fwd, side, n, GATE), d.length, side


def chute():
    m, L, side = chute_frame()
    fh = Vector((FOOT.x - GATE.x, FOOT.y - GATE.y, 0)).normalized()
    run_h = (Vector((FOOT.x, FOOT.y)) - Vector((GATE.x, GATE.y))).length
    drop = HILL / run_h
    t = z.Timber(seed=17)
    rng = random.Random(5)
    parts = []
    # the bed: boards along the run, a joint somewhere in the middle of each, on joists every 1.1 m
    s = -CH
    while s < CH - .05:
        cut = rng.uniform(.4, .6) * L
        for a0, a1 in ((0.0, cut), (cut, L)):
            t.box((a0 + .004, s + .006, -.08), (a1 - .004, s + .294, .012), long=0, m=m)
        s += .3
    a = .5
    while a < L - .3:
        t.box((a - .07, -CH + .02, -.4), (a + .07, CH - .02, -.08), long=1, m=m)
        a += 1.1
    ls = L * (CH_RAIL_Y - GATE.y) / (FOOT.y - GATE.y)          # where the grey rails end
    for sx in (-1, 1):                                          # the stringers under the striped sides, bolted
        s0, s1 = sorted((sx * (CH - .02), sx * (CH + .22)))
        t.box((0.0, s0, -.44), (L, s1, .0), long=0, m=m)
        a = .8
        while a < L - .3:
            t.bolt((a, sx * (CH + .22), -.22), (0, sx, 0), r=.05, m=m)
            a += 1.5
    # the trestle block over the yard: a board skirt in its sides, posts and a brace 10 cm proud
    a_y0 = (HZ1 - GATE.y) / (FOOT.y - GATE.y) * run_h
    a_y1 = (YARD_Y1 - GATE.y) / (FOOT.y - GATE.y) * run_h
    under = .45 / math.cos(math.atan(drop))
    g2 = Vector((GATE.x, GATE.y))
    for sx in (-1, 1):
        base = g2 + Vector((side.x, side.y)) * sx * CH
        fm = z.frame_xy(base, base + Vector((fh.x, fh.y)))
        inward = .06 if sx > 0 else -.06            # the run's left (local +y) is the west
        n = max(1, round((a_y1 - a_y0) / .2))
        for i in range(n):
            a0 = a_y0 + (a_y1 - a_y0) * i / n
            a1 = a_y0 + (a_y1 - a_y0) * (i + 1) / n
            top = HILL - (a0 + a1) * .5 * drop - under
            if top - BANK > .12:
                t.box((a0 + .006, min(0, inward), BANK - .2), (a1 - .006, max(0, inward), top), long=2, m=fm)
        for ap in (a_y0 + .9, a_y0 + 2.3):
            top = HILL - ap * drop - under
            t.box((ap - .1, -.1, BANK - .2), (ap + .1, .1, top), long=2, m=fm)
        bar(t, fm, (a_y0 + .25, -.08 * sx, HILL - (a_y0 + .25) * drop - under - .1), (a_y0 + 2.2, -.08 * sx, BANK + .15), .06, .14)
    # the three trestles in the moat (no colliders): A04's A-frame - two splayed legs, a cap beam, a tie, an X brace
    for yk in (23.5, 26.0, 28.5):
        ah = (yk - GATE.y) / (FOOT.y - GATE.y) * run_h
        c = g2 + Vector((fh.x, fh.y)) * ah
        zu = HILL - ah * drop - under
        mb = cols(None, (side.x, side.y, 0), (fh.x, fh.y, 0), (0, 0, 1), (c.x, c.y, 0))
        t.box((-1.8, -.14, zu - .26), (1.8, .14, zu), long=0, m=mb)
        for sx in (-1, 1):
            bar(t, mb, (sx * 1.85, 0, -.9), (sx * 1.4, 0, zu - .26), .24, .24)
        tie = min(zu - .9, max(.15, zu * .35))
        if zu - .26 - tie > .5:
            t.box((-1.75, -.1, tie - .1), (1.75, .1, tie + .1), long=0, m=mb)
        if zu - .26 - tie > 1.0:
            for (xa, za), (xb, zb) in (((-1.5, tie + .1), (1.4, zu - .3)), ((-1.4, zu - .3), (1.5, tie + .1))):
                bar(t, mb, (xa, -.16, za), (xb, -.16, zb), .06, .14)
        for sx in (-1, 1):
            t.bolt((sx * 1.4, -.15, zu - .13), (0, -1, 0), r=.05, m=mb)
    parts.append(t.obj("ip sled chute", p.collection(COL), bev=.012))
    # the striped sides: as high as the grey rails, a round roll on top, the stripes slanting down the run
    sm = Mesh()
    for sx in (-1, 1):
        s0, s1 = sorted((sx * CH, sx * (CH + .2)))
        sm.box(m, (0.0, s0, 0.0), (ls, s1, 1.08),
               lambda co, ax: ((co.x + co.z) * STRIPE, co.y if ax == 2 else co.z) if ax != 0 else (co.z * .5, co.y))
        rm = m @ Matrix.Translation(Vector((0, sx * (CH + .1), 1.08)))
        sm.tube(rm, 0.0, ls, .13, lambda x, ang: ((x + 1.08 + .13 * math.sin(ang)) * STRIPE, ang * .13))
    parts.append(sm.obj("ip sled chute sides", "stripe", bev=.03))
    return parts


# ------------------------------------------------------------------ build, stills, export

def build():
    return walk() + deck() + chute()


def append_context(blend, name):
    if not os.path.exists(blend):
        return
    with bpy.data.libraries.load(blend) as (src, dst):
        dst.collections = [c for c in src.collections if c == name]
    for c in dst.collections:
        bpy.context.scene.collection.children.link(c)


def stills():
    import ip_bank as bank
    os.makedirs(os.path.join(OUT, "ref"), exist_ok=True)
    bank.context()
    c = p.collection("ip context")
    p.box("ctx yard floor", -18, 18, -2, 21.3, BANK - 1, BANK, slot="stone", bev=0, col=c)
    k.preview_materials()
    sc, cam = k.still_setup(1200, 900, 35)
    k.neutral_light(sc)
    a04 = k.sheet("A04")
    shots = [
        ("hill_from_the_yard", (7.5, 1.0, 6.4), (0.0, 13.0, 6.0), 26, (a04, (60, 360, 400, 670))),
        ("walk_from_the_gate", (0.0, -3.0, 6.1), (0.0, 12.0, 6.3), 30, (k.exact("01"), (460, 256, 1075, 737))),
        ("chute_from_the_moat", (-11.0, 27.0, 1.4), (-0.6, 22.0, 3.5), 24, (a04, (880, 390, 1230, 640))),
        ("down_the_chute", (0.0, 14.6, 8.3), (-1.4, 30.0, 0.5), 26, (a04, (340, 330, 690, 680))),
        ("trestle_close", (-5.5, 27.5, .6), (-.9, 25.8, 1.6), 30, (a04, (640, 370, 880, 650))),
        ("gate_pole_close", (-4.0, 20.5, 7.4), (-1.9, 17.9, 7.8), 40, (a04, (1410, 350, 1520, 670))),
        ("hill_from_the_ice", (-6.0, 40.0, 4.0), (0.0, 15.0, 5.0), 24, (k.exact("01"), None)),
    ]
    for name, eye, target, lens, ref in shots:
        z.shoot(sc, cam, OUT, name, eye, target, lens, ref)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    if "stills" in args:
        append_context(os.path.join(HERE, "ip_entry.blend"), "ip entry")
        append_context(os.path.join(HERE, "ip_bank.blend"), "ip bank")
    parts = build()
    print("IP_SLED", len(parts), "objects", k.tris(parts), "tris")
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    if "export" in args:
        print("IP_EXPORT", k.export(COL, "ip_sled", "Sled", lod=False))
    if "stills" in args:
        stills()


if __name__ == "__main__":
    main()

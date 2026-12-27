"""Royal menagerie zone 6, the birdcage and the forecourt: the cage's bars, rings, dome ribs and crown cap, its kerb,
the main gate, the floor, the forecourt's flower beds and the red carpets (R1121 step 6, 12-21, the user asleep:
"시트랑 비교해가면서 계속 다듬어 유니티에는 넣지 말고"). Sheets RM_A01 (the kerb, the rib with gold knobs, the gold dome
cap, the gate), RM_A07 (the planter box with round bushes), the concept panel (the red carpet).

    blender -b --factory-startup --python rm_z6_cage.py -- [stills] [export]
    blender -b --factory-startup --python rm_z6_cage.py -- carpets      (only the carpets, in both blends)

Models, all in the section's frame (not exported - the user's word):
  RM_Z6_Cage    - 140 white bars on marble feet (the gate's gap open; at the north door only up to the bridge), three
                  rings, sixteen ribs to the crown, gold knobs, the gold crown cap and its finial; the curved kerb round
                  the foot; covers "RM cage bar", "RM cage ring", "RM dome rib", "RM crown".
  RM_Z6_Gate    - the main gate's two tall pillars and the gold overthrow (zone 2's arch, raised); covers "RM gate post",
                  "RM gate arch".
  RM_Z6_Floor   - the floor's pink-cream paving, the two planter boxes with round bushes; covers "RM cage floor",
                  "RM flower bed".
  RM_Z6_Carpets - the red carpets with gold borders on the way; covers "RM carpet", "RM red carpet".
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bmesh, bpy                       # noqa: E402
from mathutils import Matrix, Vector, noise    # noqa: E402
import rm_kit as k                      # noqa: E402
import rm_t0_winch as w                 # noqa: E402
import rm_z1_tigers as z1               # noqa: E402
import rm_z2_elephants as z2            # noqa: E402
import rm_rings as rr                   # noqa: E402

CAGE_R, CAGE_WALL, CAGE_TOP = 54.0, 18.0, 34.0
LOW = rr.L3 - .8
EXIT = Vector((-24.6, 102.5, rr.L3))


def _nodes(name):
    return [n for n in k.dump()["nodes"] if n["name"] == name]


def bearing(p):
    return math.degrees(math.atan2(p.x, p.y - rr.CZ)) % 360


# ------------------------------------------------------------------ the cage

def cage(col):
    parts = []
    gate = math.degrees(math.asin(3.2 / CAGE_R))
    exit_b = bearing(EXIT)
    exit_half = math.degrees(2.4 / CAGE_R)
    posts = 140
    for i in range(posts):
        b = 180 + 360 * i / posts
        if abs(((b - 180) + 180) % 360 - 180) < gate:
            continue
        top = CAGE_WALL
        if abs(((b - exit_b) + 180) % 360 - 180) < exit_half:
            top = LOW                                         # under the bridge's door
        foot = rr.P(b, CAGE_R, 0)
        parts.append(w._rod("RM cage bar", col, "iron", foot + Vector((0, 0, .2)), foot + Vector((0, 0, top)), .055, 8))
        parts.append(w._obj("RM cage bar foot", k.lathe([(0, 0), (.13, 0), (.13, .08), (.09, .14), (.07, .22), (0, .22)], 12), col, ("marble",), foot, .0))
        if i % 4 == 0:
            for y in (6.0, 12.0):
                if y < top:
                    parts.append(w._ball("RM cage knob", col, "gold", foot + Vector((0, 0, y)), .12, 10))
    for y in (6.0, 12.0, CAGE_WALL):
        parts.append(rr.hring("RM cage ring", col, "iron", CAGE_R, .08, Vector((0, rr.CZ, y)), 240, 8))
    # the crown cap (sheet A01): a thick rounded band with a knob row, a squat smooth gold dome with eight ribs and a
    # knob row at its foot, a flat stepped collar plate, the finial ball. Satin `gilt` (one even sheen, 12-21).
    # 12-21 (the user, from under it: "천장 구조물 밑에서 보면 이어지는 부분이 이상해 자연스럽게 이어지게 해"): the ribs used to
    # run on into the band's top edge and showed their cut ends from below. Now each stops 0.9 m off the band in a gold
    # bead and a flared gold socket that runs level into the band's side at the rib's own height (the crown sits that
    # 0.2 m higher), and the cap's flat underside is a gold bowl with eight ribs and a hanging drop.
    R = 2.1
    r_end = R + .9
    end_z = CAGE_WALL + (CAGE_TOP - CAGE_WALL) * math.sqrt(1 - (r_end / CAGE_R) ** 2)
    c = Vector((0, rr.CZ, end_z - .27))
    # sixteen ribs: a quarter ellipse from the wall's top to r_end by the crown, gold knobs along them
    for m in range(16):
        b = m * 22.5
        pts = []
        for s in range(41):
            phi = math.radians(s * 90 / 40)
            if CAGE_R * math.cos(phi) <= r_end:
                break
            pts.append(rr.P(b, CAGE_R * math.cos(phi), CAGE_WALL + (CAGE_TOP - CAGE_WALL) * math.sin(phi)))
        pts.append(rr.P(b, r_end, end_z))
        parts.append(z1._tube("RM dome rib", col, "iron", pts, .09, 8))
        for s in (8, 16, 24, 31):
            parts.append(w._ball("RM rib knob", col, "gold", pts[s], .2, 12))
        parts.append(w._ball("RM rib knob", col, "gold", pts[0], .22, 12))
        # the socket: a bead where the rib ends, then a gold sleeve flaring level into the band's side
        sock = [rr.P(b, r_end + .06 - (r_end + .06 - (R + .26)) * t / 6, end_z) for t in range(7)]
        parts.append(z1._tube("RM rib socket", col, "gilt", sock, .11, 12, taper=lambda t: 1 + .9 * t ** 2))
        parts.append(w._ball("RM rib socket bead", col, "gilt", rr.P(b, r_end + .05, end_z), .15, 14))
    H = 1.25
    band = [(R - .1, 0), (R + .18, 0), (R + .3, .05), (R + .36, .2), (R + .36, .34), (R + .3, .48), (R + .16, .54), (R - .1, .54)]
    parts.append(w._obj("RM crown band", k.lathe(band, 64, smooth=True), col, ("gilt",), c, .0))
    for i in range(20):
        a = 2 * math.pi * (i + .5) / 20
        parts.append(w._ball("RM crown band knob", col, "gilt", c + Vector((math.sin(a) * (R + .36), math.cos(a) * (R + .36), .27)), .1, 12))
    zb = .54
    prof = [(0, zb)] + [(R * math.cos(math.pi / 2 * t / 24), zb + H * math.sin(math.pi / 2 * t / 24)) for t in range(25)]
    prof[-1] = (0, prof[-1][1])
    parts.append(w._obj("RM crown cap", k.lathe(prof, 64, smooth=True), col, ("gilt",), c, .0))

    def shell(u, a, lift):
        ang = math.asin(min(1.0, u))
        return c + Vector((math.sin(a) * (R + lift) * math.cos(ang), math.cos(a) * (R + lift) * math.cos(ang), zb + (H + lift) * math.sin(ang)))
    for i in range(8):
        a = 2 * math.pi * i / 8
        parts.append(z1._tube("RM crown rib", col, "gilt", [shell(.94 * t / 16, a, .03) for t in range(17)], .055, 8))
        parts.append(w._ball("RM crown rib foot", col, "gilt", shell(.08, a, .07), .11, 12))
        parts.append(w._ball("RM crown knob", col, "gilt", shell(.08, a + math.pi / 8, .06), .11, 12))
    zt = zb + H * .94 - .04
    rt = R * math.cos(math.asin(.94)) + .12
    parts.append(w._obj("RM crown collar", k.lathe([(0, 0), (rt, 0), (rt + .05, .06), (rt + .07, .14), (rt, .2), (rt * .62, .23),
                                                    (rt * .55, .3), (.22, .34), (.16, .42), (.22, .48), (0, .5)], 32, smooth=True),
                        col, ("gilt",), c + Vector((0, 0, zt)), .0))
    parts.append(w._ball("RM crown finial", col, "gilt", c + Vector((0, 0, zt + .5 + .44)), .48, 24))
    parts.append(w._ball("RM crown finial tip", col, "gilt", c + Vector((0, 0, zt + .5 + .94)), .05, 8))
    # under the crown (seen from the floor): a shallow gold bowl from the band's lower lip, eight ribs on it, a collar
    # and a hanging drop at its middle
    bowl = [(0, -.66), (.25, -.655), (.55, -.63), (.9, -.58), (1.3, -.48), (1.7, -.32), (2.0, -.15), (R + .1, -.04), (R + .2, 0.0)]
    parts.append(w._obj("RM crown bowl", k.lathe(bowl, 64, smooth=True), col, ("gilt",), c, .0))

    def under(f, a, lift):
        rad = (R + .2) * (1 - f)
        z = -.66 + .66 * (rad / (R + .2)) ** 1.6
        return c + Vector((math.sin(a) * rad, math.cos(a) * rad, z - lift))
    for i in range(8):
        a = 2 * math.pi * (i + .5) / 8
        parts.append(z1._tube("RM crown bowl rib", col, "gilt", [under(.04 + .8 * t / 12, a, .035) for t in range(13)], .05, 8))
        parts.append(w._ball("RM crown bowl knob", col, "gilt", under(.3, a + math.pi / 8, .04), .09, 12))
    parts.append(w._obj("RM crown drop collar", k.lathe([(0, -.1), (.34, -.1), (.4, -.05), (.4, .0), (0, .0)], 32, smooth=True),
                        col, ("gilt",), c + Vector((0, 0, -.64)), .0))
    drop = [(0, -.9), (.05, -.86), (.12, -.76), (.19, -.6), (.22, -.44), (.2, -.3), (.14, -.18), (.1, -.08), (.16, 0.0), (0, .02)]
    parts.append(w._obj("RM crown drop", k.lathe(drop, 32, smooth=True), col, ("gilt",), c + Vector((0, 0, -.72)), .0))
    parts.append(w._ball("RM crown drop tip", col, "gilt", c + Vector((0, 0, -.72 - .92)), .06, 10))
    # the curved kerb round the foot (sheet A01): cream blocks with their joints, the gate's gap open
    n = 140
    for i in range(n):
        b0 = 180 + 360 * i / n + .04
        b1 = 180 + 360 * (i + 1) / n - .04
        mid = (b0 + b1) / 2
        if abs(((mid - 180) + 180) % 360 - 180) < gate + 1.2:
            continue
        parts.append(rr.block("RM kerb", col, "stone", b0, b1, CAGE_R - .3, CAGE_R + .3, 0, .3, seg=4.0, bev=.04))
    return parts


# ------------------------------------------------------------------ the gate

def gate_pillar(col, foot):
    """A tall gate pillar (sheet A01's gate posts, 6.5 m): a marble plinth, a cream shaft with pink panels, a cornice,
    a cap and a gold ball; slender so the 6.4 m gate stays open (its inner face 3.08 m from the middle)."""
    parts = []
    def bx(name, slot, size, z, bev=.03):
        parts.append(w._box(name, col, slot, size, foot + Vector((0, 0, z)), None, bev))
    bx("RM gate plinth", "marble", (.72, .72, .9), .45, .06)            # a thick base block (12-21, "문 하단 블록은 두툼하게")
    bx("RM gate plinth step", "marble", (.6, .6, .12), .96, .04)
    bx("RM gate shaft", "marble", (.44, .44, 4.78), 1.02 + 2.39)
    for d in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        dv = Vector((d[0], d[1], 0))
        parts += z2.pillar_panel(col, foot + dv * .22 + Vector((0, 0, 3.15)), dv, .26, 3.5)
    bx("RM gate cornice", "marble", (.58, .58, .22), 5.91, .04)
    bx("RM gate cap", "marble", (.5, .5, .25), 6.15, .04)
    parts.append(w._obj("RM gate neck", k.lathe([(0, 0), (.16, 0), (.12, .08), (.16, .14), (0, .14)], 20), col, ("gold",), foot + Vector((0, 0, 6.27)), .0))
    parts.append(w._ball("RM gate ball", col, "gold", foot + Vector((0, 0, 6.6)), .22, 20))
    return parts


def gate(col):
    parts = []
    feet = [k.blender_matrix(n).to_translation() for n in _nodes("RM gate post")]
    feet = sorted([Vector((f.x, f.y, 0)) for f in feet], key=lambda f: f.x)
    for f in feet:
        parts += gate_pillar(col, f)
    parts += z2._arch(col, feet[0], feet[1], z0=5.6, inset=.24, max_rise=1.6, foot_z=1.02)
    return parts


# ------------------------------------------------------------------ the floor and the flower beds

def bush(col, c, r, rnd, squash=(1.0, 1.0, .85)):
    """A clipped bush (sheet A07), 12-21 made less even (the user: "화단 부분이 규칙적으로 동그란 원형을 이루고 있어서 이질감이
    느껴져 좀더 자연스럽게"): a ball pushed out of round by a slow wobble (no two alike), squashed and leaning a little,
    big and small leaf lumps on it, a flat underside where it sits in the soil; then covered in leaves (below)."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=3, radius=r)
    seed = Vector((rnd.uniform(0, 40), rnd.uniform(0, 40), rnd.uniform(0, 40)))
    lean = Vector((rnd.uniform(-.12, .12), rnd.uniform(-.12, .12), 0))
    for v in bm.verts:
        d = v.co.normalized()
        wob = .16 * noise.noise(d * 1.3 + seed) + .07 * noise.noise(d * 2.7 + seed * 1.7)      # the outline: lopsided
        f1 = noise.voronoi(d * 4.2 + seed)[0][0]                 # the distance to the nearest cell: round lumps of leaves
        f2 = noise.voronoi(d * 9.0 + seed * .5)[0][0]            # and smaller ones on them
        rad = r * (1 + wob + .1 * (1 - min(1.0, f1 * 1.6)) ** 2 + .04 * (1 - min(1.0, f2 * 1.8)) ** 2 + .025 * noise.noise(d * 14 + seed))
        p = Vector((d.x * squash[0], d.y * squash[1], d.z * squash[2])) * rad
        p += lean * max(0.0, p.z)
        p.z = max(p.z, -r * .55)                                 # sat in the soil
        v.co = p * .86                                           # the leaves stand out of it
    # 12-21 (the user, on the lumpy bushes: "이 부분 잎이 그냥 텍스쳐 같은 느낌이야"): the shaded core is plain dark green
    # and real leaves cover it - small cupped ovals folded along the midrib, standing out of the surface at their own
    # angles, so the light catches each one (the sheet's bubbly clipped bush), no painted leaf texture.
    bm.normal_update()
    for f in bm.faces:
        f.smooth = True
    spots = [(v.co.copy(), v.normal.copy()) for v in bm.verts if v.normal.z > -.35]
    # small round leaves lying close over the surface like scales, tips lifted a little, at four depths so the gaps
    # show more leaves (not the core); two greens - the older leaf green and yellow-green new leaves at the top.
    # 12-21 2nd (the user: "아직 뭐 빵 꺳잎 같이 되어 있어 풍성하게 안에 초록색 이 안보이게 뺵뺵하게 해"): about twice
    # the leaves, bigger and flatter so they overlap two or three deep and the core never shows; a 6-point leaf (6 tris).
    sets = {"leaf": bmesh.new(), "leaf young": bmesh.new()}
    n_leaf = int(4200 * r * r)
    for i in range(n_leaf):
        base, nrm = spots[rnd.randrange(len(spots))]
        jit = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-1, 1))) * .05
        nrm = (nrm + jit * 4).normalized()
        depth = rnd.choice((-.05, -.03, -.012, .006, .02))
        tang = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-.3, 1))).cross(nrm)
        if tang.length < 1e-4:
            continue
        d = (tang.normalized() + nrm * rnd.uniform(.1, .38)).normalized()            # along the surface, tip lifted
        up = d.cross(nrm).cross(d).normalized()
        if up.dot(nrm) < 0:
            up = -up
        s = d.cross(up).normalized()
        L = rnd.uniform(.1, .145) * (r / .5) ** .3
        W = L * rnd.uniform(.42, .52)
        b = base + nrm * depth + jit * .3
        young = nrm.z > .45 and rnd.random() < .55
        lb = sets["leaf young" if young else "leaf"]
        outline = [(0, 0), (.3, .85), (.72, .8), (1.0, 0), (.72, -.8), (.3, -.85)]
        ring = [lb.verts.new(b + d * (L * u) + s * (W * v) - up * (L * .14 * v * v)) for u, v in outline]
        mid = lb.verts.new(b + d * (L * .5) + up * (L * .06))
        for a in range(len(ring)):
            f = lb.faces.new((mid, ring[a], ring[(a + 1) % len(ring)]))
            f.normal_update()
            if f.normal.dot(up) < 0:
                f.normal_flip()
            f.smooth = True
    out = [w._obj("RM bush", bm, col, ("foliage",), c, .0)]
    for slot, lb in sets.items():
        out.append(w._obj("RM bush leaves", lb, col, (slot,), c, .0))
    return out


def planter(col, n):
    m = k.blender_matrix(n)
    c = m.to_translation()
    R3 = m.to_3x3()
    sx, sy, sz = ((R3 @ Vector(v)).length for v in ((1, 0, 0), (0, 1, 0), (0, 0, 1)))
    foot = c - Vector((0, 0, sz / 2))
    parts = []
    parts.append(w._box("RM planter body", col, "marble", (sx, sy, sz - .08), foot + Vector((0, 0, (sz - .08) / 2 + .06)), None, .04))
    parts.append(w._box("RM planter foot", col, "gold", (sx + .12, sy + .12, .12), foot + Vector((0, 0, .06)), None, .04))
    for d in (-1, 1):
        parts.append(w._box("RM planter rim", col, "gold", (sx + .16, .18, .14), foot + Vector((0, d * (sy / 2 - .02), sz)), None, .06))
    for d in (-1, 1):
        parts.append(w._box("RM planter rim", col, "gold", (.18, sy + .16, .14), foot + Vector((d * (sx / 2 - .02), 0, sz)), None, .06))
    # arched panels on the long faces
    na = max(3, int(sx / .9))
    for d in (-1, 1):
        for i in range(na):
            x = -sx / 2 + sx * (i + .5) / na
            pts = [foot + Vector((x - .3, d * (sy / 2 + .005), .15))]
            for t in range(9):
                a = math.pi * t / 8
                pts.append(foot + Vector((x - .3 * math.cos(a), d * (sy / 2 + .005), sz - .3 + .18 * math.sin(a))))
            pts.append(foot + Vector((x + .3, d * (sy / 2 + .005), .15)))
            parts.append(z1._tube("RM planter arch", col, "stone", pts, .022, 6))
    # the soil: a low lumpy mound inside the rim, a little higher in the middle, crumbs of darker earth on it
    rnd = random.Random(int(abs(c.x) * 7))
    hx, hy = sx / 2 - .1, sy / 2 - .1
    nx, ny = max(8, int(sx / .12)), max(6, int(sy / .12))
    bm = bmesh.new()
    seed = Vector((rnd.uniform(0, 50), rnd.uniform(0, 50), 0))
    rows = []
    for i in range(nx + 1):
        row = []
        for j in range(ny + 1):
            u, v = -1 + 2 * i / nx, -1 + 2 * j / ny
            edge = min(1.0, (1 - abs(u)) * 6) * min(1.0, (1 - abs(v)) * 6)
            q = Vector((u * hx * 1.7, v * hy * 1.7, 0))
            h = .1 * edge * (1 - .35 * (u * u + v * v)) + .03 * edge * noise.noise(q * 2.2 + seed) + .012 * noise.noise(q * 9 + seed)
            row.append(bm.verts.new(foot + Vector((u * hx, v * hy, sz - .1 + h))))
        rows.append(row)
    for i in range(nx):
        for j in range(ny):
            bm.faces.new((rows[i][j], rows[i + 1][j], rows[i + 1][j + 1], rows[i][j + 1])).smooth = True
    soil = k.new_object("RM planter soil", bm, col, ("soil",))
    bpy.context.view_layer.update()
    k.surface_uvs(soil)
    parts.append(soil)
    for i in range(int(sx * sy * 6)):
        q = foot + Vector((rnd.uniform(-hx * .9, hx * .9), rnd.uniform(-hy * .8, hy * .8), sz - .02 + rnd.uniform(0, .04)))
        parts.append(w._ball("RM planter clod", col, rnd.choice(("soil", "walnut")), q, rnd.uniform(.018, .04), 6))
    # the bushes: a loose cluster, big and small, nudged off any grid, overlapping a little (none the same)
    placed = []
    target = sx * sy * 1.05
    tries = 0
    while sum(math.pi * r * r for _, r in placed) < target and tries < 400:
        tries += 1
        r = rnd.choice((rnd.uniform(.32, .45), rnd.uniform(.45, .62), rnd.uniform(.6, .72)))
        p = Vector((rnd.uniform(-hx + r * .6, hx - r * .6), rnd.uniform(-hy + r * .5, hy - r * .5), 0))
        if any((p - q).length < .78 * (r + rq) for q, rq in placed):
            continue
        placed.append((p, r))
    for p, r in placed:
        sq = (rnd.uniform(.88, 1.12), rnd.uniform(.88, 1.12), rnd.uniform(.88, 1.08))
        parts += bush(col, foot + Vector((p.x, p.y, sz - .08 + r * .5 * sq[2])), r, rnd, sq)
    return parts


# The waterfall pool sunk under the pit's floor (12-21; RoyalMenagerieBuilder.PoolCoping*, rm_z4_pond.basin): the paving
# stops under its coping - from the board's frame (z 71.4) round the coping's back edge (r 34.27 under the bank's rail, the
# tiers' faces (r 36, hidden under their plinths), r 36.27 under the ha-ha's rail).
POOL_COPING_Z, POOL_BACK_W, POOL_BACK_N, POOL_BACK_E, BANK_END_B, HAHA_B0 = 71.4, 34.27, 36.0, 36.27, 310.0, 52.0


def _pool_hole():
    """The hole's outline, west to east (Blender x, y): along z 71.4 it is open (the caller closes it)."""
    def P(b, r):
        a = math.radians(b)
        return (r * math.sin(a), 54.0 + r * math.cos(a))
    def meet(r):
        return math.degrees(math.acos((POOL_COPING_Z - 54.0) / r))
    pts = []
    bw, be = -meet(POOL_BACK_W), meet(POOL_BACK_E)
    n = 12
    for i in range(n + 1):
        pts.append(P(bw + (BANK_END_B - 360.0 - bw) * i / n, POOL_BACK_W))
    n = 100
    for i in range(n + 1):
        pts.append(P(BANK_END_B - 360.0 + (HAHA_B0 - BANK_END_B + 360.0) * i / n, POOL_BACK_N))
    n = 12
    for i in range(n + 1):
        pts.append(P(HAHA_B0 + (be - HAHA_B0) * i / n, POOL_BACK_E))
    pts[0] = (pts[0][0], POOL_COPING_Z)
    pts[-1] = (pts[-1][0], POOL_COPING_Z)
    return pts


def floor(col):
    parts = []
    x0, x1, y0, y1 = -56.0, 56.0, -8.0, 110.0
    bm = bmesh.new()
    v = [bm.verts.new((x, y, .012)) for x, y in ((x0, y0), (x1, y0), (x1, POOL_COPING_Z), (x0, POOL_COPING_Z))]
    bm.faces.new(v)
    hole = _pool_hole()
    ring = [(x0, POOL_COPING_Z)] + hole + [(x1, POOL_COPING_Z), (x1, y1), (x0, y1)]
    f = bm.faces.new([bm.verts.new((x, y, .012)) for x, y in reversed(ring)])
    bmesh.ops.triangulate(bm, faces=[f])
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.001)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        if f.normal.z < 0:
            f.normal_flip()
    parts.append(w._obj("RM floor paving", bm, col, ("paving",), (0, 0, 0), .0))
    for n in _nodes("RM flower bed"):
        parts += planter(col, n)
    return parts


# ------------------------------------------------------------------ carpets

# 12-26 (the user: "카펫 이 딱딱 끊어져 보여서 자연스럽게 이우 붙여"): until now every grey strip was a box of its own, so at each
# turn the outer corners stood open, the gold borders crossed, and the lane's carpet lay on the wide one of the gate. Now
# the strips that meet are one line, its corners rounded, and one ribbon is swept along it: no joints, borders that run on,
# the gate's 3 m narrowing into the lane's 1.3 m, a gold band across each end. One skin with no underside, so no two faces
# lie in one plane. The chevron decals round their line the same way (RoyalMenagerieWayDecals.Rounded).

ROUND = 3.0            # metres: how far before and after a corner its bend reaches (at most half of each stretch)
STEP_DEG = 2.5         # one cross-section every so many degrees of a bend
WIDE_TO, LANE_FROM = 4.5, 11.5     # metres from the gate: the 3 m carpet narrows to the lane's between these


def rounded(pts):
    """The line with each corner replaced by the arc that touches both stretches ROUND (or half a stretch) from it."""
    out = [pts[0].copy()]
    for p, c, n in zip(pts, pts[1:], pts[2:]):
        a, b = p - c, n - c
        t = min(ROUND, a.length / 2, b.length / 2)
        a.normalize()
        b.normalize()
        turn = math.pi - a.angle(b)
        if turn < 1e-3:
            out.append(c.copy())
            continue
        r = t / math.tan(turn / 2)
        mid = c + (a + b).normalized() * (r / math.cos(turn / 2))
        u, v = (c + a * t - mid) / r, (c + b * t - mid) / r
        steps = max(2, math.ceil(math.degrees(turn) / STEP_DEG))
        for i in range(steps + 1):
            f = i / steps
            out.append(mid + (u * math.sin((1 - f) * turn) + v * math.sin(f * turn)) / math.sin(turn) * r)
    out.append(pts[-1].copy())
    line = [out[0]]
    for q in out[1:]:
        if (q - line[-1]).length > .02:
            line.append(q)
    return line


def _lines():
    """The grey strips as lines: those that meet end to start are one. [(points, width)]; a point's z is the strip's top."""
    lines = []
    for n in _nodes("RM carpet"):
        m = k.blender_matrix(n)
        c, half = m.to_translation(), m.to_3x3() @ Vector((0, .5, 0))
        up = Vector((0, 0, (m.to_3x3() @ Vector((0, 0, 1))).length / 2 + .010))     # 10 mm: clear of the observatory's floor and its bridge's boards
        a, b = c - half + up, c + half + up
        if lines and (lines[-1][0][-1] - a).length < .02:
            lines[-1][0].append(b)
        else:
            lines.append(([a, b], (m.to_3x3() @ Vector((1, 0, 0))).length))
    # 12-28: the grey strip over the wall elephant starts half a metre out in the air before its saddle, where the climbing
    # ropes are tied: the carpet starts on the saddle, over the ends of the pole's straps (rm_z2_saddle.py)
    for pts, _ in lines:
        if abs(pts[0].x - 31.2) < .05 and pts[0].z > 4 and pts[1].x > 33:
            pts[0].x = 32.02
    return lines


def _smooth(x):
    x = min(1.0, max(0.0, x))
    return x * x * (3 - 2 * x)


def ribbon(col, pts, width):
    """One carpet along pts; width(metres from its start) wide. Across it: a side, red, the raised gold border, red, the
    border, red, a side; a gold band runs across just inside each end."""
    line = rounded(pts)
    far = [0.0]
    for p, q in zip(line, line[1:]):
        far.append(far[-1] + (q - p).length)
    total = far[-1]
    # the sections: the bends' own, the ends' bands, and every half metre where the width changes
    cuts = {0.0, total, .012, total - .012}
    band = (.09, .15)
    for e in band:
        for d in (e, e + .004):
            cuts |= {d, total - d}
    if abs(width(0) - width(total)) > .01:
        cuts |= {.5 * i for i in range(1, int(min(total, LANE_FROM + 1) * 2))}
    cuts |= set(far)
    cuts = sorted(cuts)
    cuts = [c for i, c in enumerate(cuts) if i == 0 or c - cuts[i - 1] > .0015]

    def at(d):
        i = max(0, min(len(far) - 2, next((j for j in range(len(far) - 1) if far[j + 1] >= d), len(far) - 2)))
        f = (d - far[i]) / (far[i + 1] - far[i])
        return line[i].lerp(line[i + 1], f)

    def across(d):
        a, b = at(max(0, d - .06)), at(min(total, d + .06))
        way = (b - a).normalized()
        return Vector((way.y, -way.x, 0))

    top, gold, soft, foot = .004, .0085, .01, -.03
    bm = bmesh.new()
    rows = []
    for d in cuts:
        half = width(d) / 2
        o = .112 if half < .66 else .112 + (half - .65) / .85 * .048         # the border's middle from the edge, as it was
        g = .019 if half < .66 else .019 + (half - .65) / .85 * .0085        # half the border's breadth
        end = min(d, total - d)
        inside = band[0] + .002 < end < band[1] + .002                 # on the band across an end
        z = top if end > .006 else top - soft
        lift = gold if inside else z
        xs = [(-half, foot), (-half, z - soft), (-half + soft, z), (-half + o - g - .002, z), (-half + o - g, gold), (-half + o + g, gold), (-half + o + g + .002, lift)]
        if end < band[0] + .002:                                       # the borders start at the band
            xs = [(x, min(h, z)) for x, h in xs]
        xs += [(-x, h) for x, h in reversed(xs)]
        p, r = at(d), across(d)
        rows.append([bm.verts.new(p + r * x + Vector((0, 0, h))) for x, h in xs])
    red, gilt = 0, 1
    for i, (a, b) in enumerate(zip(rows, rows[1:])):
        mid = (cuts[i] + cuts[i + 1]) / 2
        end = min(mid, total - mid)
        for j in range(len(a) - 1):
            f = bm.faces.new((a[j], a[j + 1], b[j + 1], b[j]))
            border = j in (3, 4, 5, 7, 8, 9) and end > band[0]
            across_end = j == 6 and band[0] < end < band[1] + .004
            f.material_index = gilt if border or across_end else red
    for row in (rows[0], rows[-1]):                                    # the ends' own faces, down to the floor
        low = [bm.verts.new((v.co.x, v.co.y, row[0].co.z)) for v in row[1:-1]]
        low = [row[0]] + low + [row[-1]]
        for j in range(len(row) - 1):
            vs = [row[j], row[j + 1], low[j + 1], low[j]]
            vs = [v for n, v in enumerate(vs) if v not in vs[:n]]
            if len(vs) > 2:
                bm.faces.new(vs)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    if sum(f.normal.z * f.calc_area() for f in bm.faces) < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    return w._obj("RM carpet", bm, col, ("carpet", "gold"), (0, 0, 0), None)


def carpets(col):
    wide = (k.blender_matrix(_nodes("RM red carpet")[0]).to_3x3() @ Vector((1, 0, 0))).length
    parts = []
    for i, (pts, lane) in enumerate(_lines()):
        if i == 0:                                                     # from the gate: the wide carpet runs into the lane's
            parts.append(ribbon(col, pts, lambda d, lane=lane: wide + (lane - wide) * _smooth((d - WIDE_TO) / (LANE_FROM - WIDE_TO))))
        else:
            parts.append(ribbon(col, pts, lambda d, lane=lane: lane))
    return parts


def carpets_only():
    """Only the carpets built anew, in rm_z6_cage.blend and in rm_z6_cage_lite.blend (whose carpets are the same: a swept
    ribbon has nothing to lighten, and thinned out its bends would show corners again). The other models stay as they are."""
    for name in ("rm_z6_cage.blend", "rm_z6_cage_lite.blend"):
        bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, name))
        col = bpy.data.collections["RM z6 carpets"]
        for o in list(col.all_objects):
            bpy.data.objects.remove(o)
        carpets(col)
        bpy.context.view_layer.update()
        k.join([o for o in col.all_objects if o.type == "MESH"], "RM z6 carpets")
        print("RM_Z6 tris carpets", k.tris(col.all_objects), name)
        bpy.ops.wm.save_mainfile()


# ------------------------------------------------------------------ build, stills, export

KEYS = ("cage", "gate", "floor", "carpets")
MODELS = (("cage", "RM_Z6_Cage"), ("gate", "RM_Z6_Gate"), ("floor", "RM_Z6_Floor"), ("carpets", "RM_Z6_Carpets"))


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cols = {}
    for key in KEYS:
        cols[key] = bpy.data.collections.new("RM z6 " + key)
        bpy.context.scene.collection.children.link(cols[key])
    cage(cols["cage"])
    gate(cols["gate"])
    floor(cols["floor"])
    carpets(cols["carpets"])
    bpy.context.view_layer.update()
    for key, c in cols.items():
        k.join([o for o in c.all_objects if o.type == "MESH"], "RM z6 " + key)
    for key, c in cols.items():
        print("RM_Z6 tris", key, k.tris(c.all_objects), "objects", len(c.all_objects))
    return cols


def stills(cols):
    k.preview_materials()
    out = os.path.join(HERE, "stills", "z6")
    os.makedirs(out, exist_ok=True)
    a01, a07 = k.sheet("A01"), k.sheet("A07")
    concept = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(HERE))), "Docs", "PawnRush", "ConceptArt",
                           "RoyalMenagerieConcept", "RM_A2_playful_feeding_day.png")
    bed = k.blender_matrix(_nodes("RM flower bed")[0]).to_translation()
    jobs = (
        ("cage", concept, None, ("cage", "gate", "floor", "carpets"), Vector((0, 54, 14)), Vector((60, -50, 30))),
        ("rib", a01, (300, 150, 800, 770), ("cage",), rr.P(30, 40, 26), rr.P(52, 20, 21)),
        ("crown", a01, (405, 625, 615, 770), ("cage",), Vector((0, 54, 34.3)), Vector((4.5, 49.5, 36))),
        ("kerb", a01, (15, 690, 280, 790), ("cage", "floor"), rr.P(200, 54, .3), rr.P(200, 50.5, 1.8)),
        ("gate", a01, (665, 500, 1010, 765), ("gate", "cage", "floor", "carpets"), Vector((0, 0, 4)), Vector((0, -12, 3.2))),
        ("flower_bed", a07, (30, 490, 265, 620), ("floor",), bed, bed + Vector((2.5, -5.5, 2.2))),
        ("carpet", concept, None, ("carpets", "floor", "gate"), Vector((0, 6, 0)), Vector((5, -6, 5))),
    )
    for name, sheet, box, shown, target, frm in jobs:
        sc, cam = k.still_setup(900, 760, lens=40 if name not in ("cage",) else 24)
        k.neutral_light(sc)
        for c in bpy.data.collections:
            c.hide_render = not any(c.name == "RM z6 " + s for s in shown)
        cam.location = Vector(frm)
        cam.rotation_euler = (Vector(target) - cam.location).to_track_quat("-Z", "Y").to_euler()
        ref = os.path.join(out, "_ref_%s.png" % name)
        if box:
            k.crop(sheet, box, ref)
        else:
            k.crop(sheet, (0, 0, 1536, 1024), ref)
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
        print("RM_EXPORT", k.export(cols[key].name, model, "Z6", None, lod=False))


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if "carpets" in args:
        carpets_only()
        sys.exit(0)
    cols = build()
    if "stills" in args:
        stills(cols)
    if "export" in args:
        export(cols)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "rm_z6_cage.blend"))

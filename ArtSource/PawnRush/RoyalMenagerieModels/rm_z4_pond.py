"""Royal menagerie zone 4, the north-east water: the crabs' beach, the crocodiles' pond and the C bridge over it, the
waterfall pool's rocks (R1121 step 6, 12-21, the user asleep: "시트랑 비교해가면서 계속 다듬어 유니티에는 넣지 말고"). Sheets
RM_A05 (the arched plank bridge, wooden piles, the pond's kerb, the sand corner, reeds and lily pads), RM_A07 (rocks),
RM_A02 (tier walls).

    blender -b --factory-startup --python rm_z4_pond.py -- [stills] [export]

Models, all in the section's frame (not exported - the user's word):
  RM_Z4_Beach  - the beach ring (8.8, sand on top, a mint band on its pit wall) the crabs' two rock dens
                 and the tower under the inner one (rm_crab_den.py); covers "RM beach", "RM beach top", "RM beach's rock
                 pile", "RM crab tower" (pictures only; colliders stay).
  RM_Z4_Pond   - the pond's bed (its pit wall, a mint-tiled floor under the water), the lip under the water as a cream
                 kerb, reeds and lily pads at its ends; covers "RM pond's bed", "... top", "RM pond's lip". The water and
                 the waterfall stay the graybox's (Unity's water).
  RM_Z4_Bridge - the C bridge: planks across two curved stringers with bolts, round wooden posts with caps, three piles
                 into the pond; covers "RM C bridge's deck", "... post", "... pillar".
  RM_Z4_Rocks  - the waterfall pool's two rock heaps; covers "RM waterfall pool's rocks".
  RM_Z4_Basin  - the waterfall pool sunk a step under the pit's floor (12-21, the user: "바리게이트랑 물이랑 만나지 않게 …
                 실제 건축학 상 이상이 있지 않게"): a marble coping with a rounded lip along its south, west and east rims
                 (the fence and the rails stand behind it), one course of ashlar under it and under the tiers' faces, a mint
                 tile band at the waterline, tiled walls and floor below, two bronze overflow grates in the south wall at the
                 water's level (the waterfall's water leaves there); covers "RM waterfall pool's coping", "... wall",
                 "... floor".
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
import rm_ashlar as ra                  # noqa: E402
import rm_crab_den as den               # noqa: E402
import rm_z3_east as z3                 # noqa: E402  (tuft)

BEACH_B0, BEACH_B1 = 20.0, 28.0
POOL_B0, POOL_B1 = -4.0, 20.0
POOL_WATER, POOL_FLOOR = rr.L2 - 1.0, rr.L2 - 3.2
BRIDGE_B0, BRIDGE_B1, BRIDGE_R, SAG, BW, DECK = 20.6, -4.6, 45.0, 1.2, 2.8, .5


def _nodes(name):
    return [n for n in k.dump()["nodes"] if n["name"] == name]


# ------------------------------------------------------------------ the C bridge's arc (RoyalMenagerieTimes.BridgeAt, in Blender)

A, B = rr.P(BRIDGE_B0, BRIDGE_R, rr.L2), rr.P(BRIDGE_B1, BRIDGE_R, rr.L2)
M = (A + B) * .5
U = (A - M).normalized()
_n = U.cross(Vector((0, 0, 1)))          # Blender's up is z (Unity: Cross(U, up) in a left-handed frame -> flip below)
_inward = Vector((0, rr.CZ, rr.L2)) - M
N = (_n if _n.dot(_inward) >= 0 else -_n).normalized()
CHORD = (A - B).length
BR = (CHORD * CHORD * .25 + SAG * SAG) / (2 * SAG)
O = M + N * (SAG - BR)
HALF = math.asin(CHORD * .5 / BR)
LEN = 2 * HALF * BR


def at(along, side=0.0):
    a = HALF - along / BR
    return O + (BR + side) * (math.cos(a) * N + math.sin(a) * U)


def side_dir(along):
    a = HALF - along / BR
    return (math.cos(a) * N + math.sin(a) * U).normalized()


# ------------------------------------------------------------------ boulders

def boulder(name, col, c, size, rnd, slot="rock"):
    """A chiselled boulder (sheet A07): the hull of a sphere cut by ~18 deep random planes, so it is all broad flat
    facets (merged into n-gons), then a soft round bevel on every facet edge with weighted normals - flat faces, round
    edges, like the sheet's carved sandstone. Squashed to `size`, a flat bottom sat in the sand."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=4, radius=1.0)
    planes = []
    for i in range(26):
        n = Vector((rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(0, 1) * .7 + .25)).normalized()
        planes.append((n, rnd.uniform(.76, .88)))
    planes.append((Vector((0, 0, -1)), .42))
    for v in bm.verts:
        d = v.co.normalized()
        r = 1.0
        for n, h in planes:
            dn = n.dot(d)
            if dn > 1e-3:
                r = min(r, h / dn)
        v.co = d * r
    hull = bmesh.new()
    for v in bm.verts:
        hull.verts.new(v.co)
    bm.free()
    bmesh.ops.convex_hull(hull, input=hull.verts[:])
    bmesh.ops.dissolve_limit(hull, angle_limit=math.radians(4), verts=hull.verts[:], edges=hull.edges[:])
    bmesh.ops.remove_doubles(hull, verts=hull.verts[:], dist=.01)
    for v in hull.verts:
        v.co.x *= size.x
        v.co.y *= size.y
        v.co.z *= size.z
    ob = w._obj(name, hull, col, (slot,), c, .0)
    ob.rotation_euler = (0, 0, rnd.uniform(0, 6.3))
    m = k.bevel(ob, min(size.x, size.y, size.z) * .22, 3)
    m.angle_limit = math.radians(8)
    m.profile = .6
    return ob


def rock_heap(col, n, rnd, name="RM rock", ground=None):
    """Boulders filling a graybox box with the sheet's chunky proportions (height ~0.8 of width, never pancakes): a
    row of big ones along the box's long side, one stacked on top where the box is tall, small ones at the foot."""
    m = k.blender_matrix(n)
    c = m.to_translation()
    R3 = m.to_3x3()
    X, Y, Z = (R3 @ Vector(v) for v in ((1, 0, 0), (0, 1, 0), (0, 0, 1)))
    sx, sy, sz = X.length, Y.length, Z.length
    X, Y = X.normalized(), Y.normalized()
    U, V, L, S = (X, Y, sx, sy) if sx >= sy else (Y, X, sy, sx)
    foot = c - Vector((0, 0, sz / 2))
    if ground is not None and ground > foot.z:      # rest on the ground, not sunk into the tier under the box
        sz -= ground - foot.z
        foot.z = ground
    span = 1.22                                    # a boulder's height over its zs (flat bottom at -.42, top ~.8)
    xs = S * .5
    zs = min(sz * 1.25 / span, xs * .85)          # a low box: the boulders may stand ~25 % over it (pictures only)
    xs = min(xs, zs / .8)
    nl = max(1, round(L / (2 * xs * .9)))
    parts = []
    for i in range(nl):
        u = 0.0 if nl == 1 else -(L / 2 - xs) + i * (L - 2 * xs) / (nl - 1)
        f = rnd.uniform(.88, 1.06)
        p = foot + U * u + V * (rnd.uniform(-.08, .08) * S) + Vector((0, 0, zs * f * .42))
        parts.append(boulder(name, col, p, Vector((xs * f, xs * f * rnd.uniform(.85, 1.0), zs * f)), rnd))
    if sz - span * zs > .45 * zs:                  # a tall box: one more boulder sat on the row
        f = .72
        p = foot + U * rnd.uniform(-.15, .15) * L + Vector((0, 0, zs * 1.05 + zs * f * .42))
        parts.append(boulder(name, col, p, Vector((xs * f, xs * f, zs * f)), rnd))
    for i in range(3):
        f = rnd.uniform(.3, .45)
        u = rnd.uniform(-1, 1) * (L / 2 - xs * f)
        v = rnd.choice((-1, 1)) * (S / 2 - xs * f)
        p = foot + U * u + V * v + Vector((0, 0, zs * f * .42))
        parts.append(boulder(name, col, p, Vector((xs * f, xs * f, zs * f)), rnd))
    return parts


# ------------------------------------------------------------------ the beach

def beach(col):
    parts = rr.tier_face(col, BEACH_B0, BEACH_B1, 0.0, rr.L2, top_slot="sand", coping=False, face=False)
    # (12-27 night: the crabs' two dens and the tower that carries the inner one, rm_crab_den.py)
    parts += den.coping(col, BEACH_B0, BEACH_B1) + den.tower(col) + den.dens(col)
    rnd = random.Random(5)
    # tufts of beach grass along the outer bars
    for i in range(8):
        b = rnd.uniform(BEACH_B0 + .6, BEACH_B1 - .6)
        p = rr.P(b, rr.TIER_R1 - rnd.uniform(.4, 1.2), rr.L2 + .02)
        if off_bridge(p, .5) and abs((p - den.O).dot(den.SIDE)) > 2.4:       # not in the crabs' den
            parts += z3.tuft(col, p, rnd.uniform(.3, .45), rnd)
    return parts


# ------------------------------------------------------------------ the pond

def blade(name, col, base, ang, h, w0, lean, bend, rnd, slot="leaf"):
    """One broad reed leaf (sheet A05): a creased ribbon, widest a little above the base, tapering to a point,
    leaning out from the clump and curling over near the tip."""
    out = Vector((math.cos(ang), math.sin(ang), 0))
    side = Vector((-out.y, out.x, 0))
    twist = rnd.uniform(-.5, .5)
    bm = bmesh.new()
    rows = []
    n = 14
    for i in range(n + 1):
        t = i / n
        c = base + Vector((0, 0, h * t)) + out * (lean * h * t + bend * h * t ** 2.4)
        c.z -= bend * h * .55 * t ** 3                        # the tip curls over
        wdt = w0 * (math.sin(math.pi * min(1.0, t * .9 + .1)) ** .6) * (1 - t) ** .35
        sd = (side * math.cos(twist * t) + out * math.sin(twist * t))
        crease = out * (wdt * .28)
        rows.append([bm.verts.new(c - sd * wdt), bm.verts.new(c - crease), bm.verts.new(c + sd * wdt)])
    for i in range(n):
        for j in range(2):
            bm.faces.new((rows[i][j], rows[i][j + 1], rows[i + 1][j + 1], rows[i + 1][j])).smooth = True
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=.012)
    return w._obj(name, bm, col, (slot,), (0, 0, 0), .0)


def reeds(col, c, rnd):
    """A clump of reeds (sheet A05): eight to eleven broad glossy blades fanning out of the water, the middle ones
    tallest, the outer ones leaning and curling over."""
    parts = []
    nb = rnd.randint(10, 13)
    for i in range(nb):
        ang = 2 * math.pi * i / nb + rnd.uniform(-.3, .3)
        mid = rnd.random() < .4
        h = rnd.uniform(1.4, 1.9) if mid else rnd.uniform(.9, 1.4)
        lean = rnd.uniform(.02, .1) if mid else rnd.uniform(.16, .32)
        bend = rnd.uniform(.03, .1) if mid else rnd.uniform(.3, .55)      # the outer blades arc out and droop (sheet A05)
        base = c + Vector((math.cos(ang), math.sin(ang), 0)) * rnd.uniform(.02, .1) - Vector((0, 0, .25))
        parts.append(blade("RM reed", col, base, ang, h + .25, rnd.uniform(.11, .15), lean, bend, rnd))
    return parts


def lily(col, c, r, rnd):
    """A lily pad on the water (sheet A05): a thick smooth disc with a V notch to the centre, the rim rolled up a
    little, the top gently domed, sunken radial veins from the notch's point; plain glossy leaf green."""
    bm = bmesh.new()
    notch = rnd.uniform(0, 2 * math.pi)
    gap = .55                                          # the notch's opening (radians)
    na, nr = 40, 6
    rows = []
    for j in range(nr + 1):
        rr_ = r * j / nr
        row = []
        for i in range(na + 1):
            a = notch + gap / 2 + (2 * math.pi - gap) * i / na
            vein = .006 * (1 - abs(math.cos((i / na) * math.pi * 11))) ** 6 * (j / nr)   # sunken lines between the lobes
            z = .028 * (1 - (j / nr) ** 2) + .02 * max(0.0, (j / nr - .82) / .18) ** 2 - vein
            row.append(bm.verts.new((math.cos(a) * max(rr_, .004), math.sin(a) * max(rr_, .004), z)))
        rows.append(row)
    for j in range(nr):
        for i in range(na):
            bm.faces.new((rows[j][i], rows[j + 1][i], rows[j + 1][i + 1], rows[j][i + 1])).smooth = True
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=.003)
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=.045)
    ob = w._obj("RM lily pad", bm, col, ("leaf",), c, .0)
    k.bevel(ob, .012, 2, 40)
    return ob


def pond(col):
    parts = []
    lo, hi = POOL_B0, POOL_B1
    rin = rr.TIER_R0 - rr.PROUD
    # the pit wall under the pond (behind the waterfall from 1.1 up; plain panels on a plinth)
    parts.append(rr.block("RM pond plinth", col, "marble", lo, hi, rin - .05, rin + .1, 0.0, .3))
    parts += rr.panels("RM pond wall", col, "panel", lo, hi, rin, .3, POOL_FLOOR)
    # the floor under the water: mint tiles, the lip a cream kerb (under the water too)
    parts.append(rr.block("RM pond floor", col, "mint", lo, hi, rr.TIER_R0 + .38, rr.TIER_R1 + rr.PROUD, POOL_FLOOR - .05, POOL_FLOOR + .025))
    parts.append(rr.block("RM pond lip", col, "marble", lo, hi, rin, rr.TIER_R0 + .43, POOL_FLOOR, POOL_WATER - .5 + .03, bev=.05))
    parts.append(rr.block("RM pond back", col, "stone", lo, hi, rr.TIER_R1, rr.TIER_R1 + rr.PROUD, 0.0, POOL_FLOOR))
    # the pond's side walls are the beach's and the north tier's ends: a kerb along their tops at the water
    for b, d in ((lo, .35), (hi, -.35)):
        parts.append(rr.block("RM pond kerb", col, "marble", b, b + d, rr.TIER_R0 + .4, rr.TIER_R1, POOL_FLOOR, POOL_WATER + .1, seg=1.0, bev=.04))
    # reeds and lily pads at the pond's ends - none under or through the bridge (12-21, the user: "악어 구간 계단에 풀이
    # 통과 되어 있어 배치 수정": a clump at r 44 stood up through the deck)
    rnd = random.Random(9)
    for b in (lo + .9, hi - .9):
        for r in (39.5, 44.0, 50.5):
            p = rr.P(b + rnd.uniform(-.3, .3), r + rnd.uniform(-.8, .8), POOL_WATER)
            if off_bridge(p, 1.0):
                parts += reeds(col, p, rnd)
    for i in range(14):
        b = rnd.choice((rnd.uniform(lo + 1.2, lo + 4), rnd.uniform(hi - 4, hi - 1.2)))
        r = rnd.uniform(38, 52)
        p = rr.P(b, r, POOL_WATER + .015)
        rad = rnd.uniform(.25, .42)
        if off_bridge(p, rad + .2):
            parts.append(lily(col, p, rad, rnd))
    return parts


def off_bridge(p, margin):
    """Whether a point is clear of the C bridge's deck (its width plus margin, seen from above)."""
    return (at(_along_of(p)).xy - p.xy).length > BW * .5 + margin


# ------------------------------------------------------------------ the C bridge

def bridge(col):
    parts = []
    top = rr.L2 + .02
    n = int(LEN / .34)
    rnd = random.Random(2)
    # two curved stringers along the edges, bolts along them
    for e in (-1, 1):
        off = e * (BW * .5 - .06)
        pts = [at(LEN * i / 40, off) for i in range(41)]
        a0 = [p + Vector((0, 0, -.3)) for p in pts]
        sd = [side_dir(LEN * i / 40) * e for i in range(41)]
        bm = bmesh.new()
        rows = []
        for p, s in zip(a0, sd):
            rows.append([bm.verts.new(p + s * dx + Vector((0, 0, dz))) for dx, dz in ((-.1, -.25), (.12, -.25), (.12, .44), (-.1, .44))])
        for i in range(len(rows) - 1):
            for j in range(4):
                bm.faces.new((rows[i][j], rows[i][(j + 1) % 4], rows[i + 1][(j + 1) % 4], rows[i + 1][j]))
        bm.faces.new(list(reversed(rows[0])))
        bm.faces.new(rows[-1])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        ob = k.new_object("RM bridge stringer", bm, col, ("wood",))
        bpy.context.view_layer.update()
        k.surface_uvs(ob)
        k.bevel(ob, .07, 3)
        parts.append(ob)
        for i in range(1, 20):
            p = at(LEN * i / 20, e * (BW * .5 + .07)) + Vector((0, 0, -.05))
            parts.append(w._rod("RM bridge bolt", col, "gold", p - side_dir(LEN * i / 20) * e * .02, p + side_dir(LEN * i / 20) * e * .025, .035, 10))
    # planks across, a little uneven
    for i in range(n):
        al = (i + .5) * LEN / n
        a, b = at(al, -BW * .5 - .02), at(al, BW * .5 + .02)
        a.z = b.z = top - .045 + rnd.uniform(-.006, .006)
        nrm = (at(min(LEN, al + .1)) - at(max(0, al - .1))).normalized()
        parts.append(w._board("RM bridge plank", col, "wood", a, b, LEN / n - .02, .09, Vector((0, 0, 1)), .02))
        for e in (-1, 1):
            bp = at(al, e * (BW * .5 - .35))
            parts.append(w._ball("RM bridge plank bolt", col, "gold", Vector((bp.x, bp.y, top - .005)), .035, 8))
    # cross beams under, every 2 m
    for i in range(int(LEN / 2) + 1):
        al = min(LEN - .2, max(.2, i * 2.0))
        a, b = at(al, -BW * .5 + .05), at(al, BW * .5 - .05)
        a.z = b.z = rr.L2 - .3
        parts.append(w._beam("RM bridge cross beam", col, "wood", a, b, .2, .02))
    # posts: round, capped, a gold band (sheet A05's piles), the graybox's 0.6 m
    for nn in _nodes("RM C bridge's post"):
        c = k.blender_matrix(nn).to_translation()
        foot = Vector((c.x, c.y, rr.L2 - .25))
        parts.append(w._rod("RM bridge post", col, "wood", foot, foot + Vector((0, 0, .82)), .1, 14))
        parts.append(w._ball("RM bridge post cap", col, "wood", foot + Vector((0, 0, .84)), .115, 14))
        parts.append(w._rod("RM bridge post band", col, "gold", foot + Vector((0, 0, .7)), foot + Vector((0, 0, .74)), .108, 14))
    # the piles from the pond's floor to under the deck, dark below the water line
    for nn in _nodes("RM C bridge's pillar"):
        c = k.blender_matrix(nn).to_translation()
        for e in (-1, 1):
            # two piles a pillar, either side of the middle (the graybox's one 0.6 m post sits between them)
            al = _along_of(c)
            p = at(al, e * .7)
            parts.append(w._rod("RM bridge pile wet", col, "walnut", Vector((p.x, p.y, POOL_FLOOR)), Vector((p.x, p.y, POOL_WATER + .05)), .17, 14))
            parts.append(w._rod("RM bridge pile", col, "wood", Vector((p.x, p.y, POOL_WATER + .05)), Vector((p.x, p.y, rr.L2 - .5)), .17, 14))
        a, b = at(_along_of(c), -.9), at(_along_of(c), .9)
        a.z = b.z = rr.L2 - .62
        parts.append(w._beam("RM bridge pile cap", col, "wood", a, b, .24, .02))
    return parts


def _along_of(p):
    """Metres along the bridge's middle line of a point (its nearest place)."""
    best, bd = 0.0, 1e9
    for i in range(401):
        al = LEN * i / 400
        d = (at(al).xy - p.xy).length
        if d < bd:
            best, bd = al, d
    return best


# ------------------------------------------------------------------ the waterfall pool's basin (12-21)

# RoyalMenagerieBuilder: WaterfallY, NorthPoolFloor, PoolCopingTop, PoolCopingOut, PoolFace*, BankEndB; T.HahaB0
BASIN_WATER, BASIN_FLOOR, COPING_TOP, COPING_OUT, COPING_OVER = -.6, -1.8, .06, .48, .04
FACE_Z, FACE_W, FACE_E, FACE_N, BANK_END_B, HAHA_B0 = 71.88, 33.79, 35.79, 35.905, 310.0, 52.0
ASHLAR_LO, BAND_LO = -.48, -.76          # the ashlar course's foot; the mint band's foot (the water in its middle)
GRATES_X = (-22.0, 24.0)                 # the overflow grates in the south wall
GRATE_W, GRATE_H = 1.6, .16


def _meet_b(r):
    """The bearing (east side, degrees) where the circle of radius r meets the south face's line z = FACE_Z."""
    return math.degrees(math.acos((FACE_Z - rr.CZ) / r))


def _arc(r, b0, b1, step=1.0):
    n = max(1, int(math.ceil(abs(b1 - b0) / step)))
    return [b0 + (b1 - b0) * i / n for i in range(n + 1)]


def basin_line(closed):
    """The walls' water face, Blender points at z 0 with a hint of the water's side: from the tiers' face in along the
    bank's end (b 310), round the west arc, along the south face, up the east arc to b 52 (the coping's line); closed: on
    round the tiers' faces (north) back to the start. [(point, water side)]"""
    line = []
    b = math.radians(BANK_END_B)
    side = Vector((math.cos(b), -math.sin(b), 0))   # toward a larger bearing: the pool's side of the bank's end
    for f in (1.0, .5):
        line.append((rr.P(BANK_END_B, FACE_W + (FACE_N - FACE_W) * f), side))
    bw, be = -_meet_b(FACE_W), _meet_b(FACE_E)
    for b in _arc(FACE_W, BANK_END_B - 360.0, bw):
        line.append((rr.P(b, FACE_W), -rr.out_dir(b)))
    xw, xe = line[-1][0].x, rr.P(be, FACE_E).x
    n = int(math.ceil((xe - xw) / 1.5))
    for i in range(1, n):
        line.append((Vector((xw + (xe - xw) * i / n, FACE_Z, 0)), Vector((0, 1, 0))))
    for b in _arc(FACE_E, be, HAHA_B0):
        line.append((rr.P(b, FACE_E), -rr.out_dir(b)))
    if closed:
        for b in _arc(FACE_N, HAHA_B0, BANK_END_B - 360.0)[1:-1]:   # (the first leaves the ha-ha's step on a slant)
            line.append((rr.P(b, FACE_N), -rr.out_dir(b)))
    return line


def _mitred(line, closed):
    """Each point's offset direction toward the water: the bisector of its two segments' normals, and the length factor
    that keeps the offset faces parallel. basin_line runs anticlockwise seen from above: the water is on its left."""
    m = len(line)
    seg = []
    for i in range(m if closed else m - 1):
        (p, h0), (q, h1) = line[i], line[(i + 1) % m]
        t = q - p
        t.z = 0
        if t.length < 1e-6:
            seg.append(h0.normalized())
            continue
        t.normalize()
        seg.append(Vector((-t.y, t.x, 0)))
    out = []
    for i, (p, _) in enumerate(line):
        if closed:
            a, b = seg[i - 1], seg[i]
        else:
            a, b = seg[max(0, i - 1)], seg[min(i, len(seg) - 1)]
        d = a + b
        d = d.normalized() if d.length > 1e-6 else a
        out.append((p, d, 1.0 / max(.35, d.dot(a))))
    return out


def sweep(name, col, slot, line, profile, closed=False, bev=None):
    """`profile` [(d, y)] - d out of the water, y up - swept along `line` (basin_line), mitred; open ends capped."""
    bm = bmesh.new()
    rings = [[bm.verts.new(p - d * (dd * m) + Vector((0, 0, y))) for dd, y in profile] for p, d, m in _mitred(line, closed)]
    for i in range(len(rings) if closed else len(rings) - 1):
        a, c = rings[i], rings[(i + 1) % len(rings)]
        for j in range(len(profile)):
            j1 = (j + 1) % len(profile)
            bm.faces.new((a[j], a[j1], c[j1], c[j]))
    if not closed:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return w._obj(name, bm, col, (slot,), (0, 0, 0), bev)


def _blocks(col, line, y0, y1, length=1.05, depth=.3):
    """Ashlar blocks along a stretch of the line (each its own bevelled piece, so the joints read)."""
    parts, run, start = [], [line[0]], 0.0
    acc = 0.0
    for i in range(1, len(line)):
        acc += (line[i][0] - line[i - 1][0]).length
        run.append(line[i])
        if acc >= length or i == len(line) - 1:
            if len(run) >= 2:
                parts.append(sweep("RM pool ashlar", col, "stone", run, [(0, y0), (depth, y0), (depth, y1), (0, y1)], bev=.014))
            run, acc = [line[i]], 0.0
    return parts


def _dense(line, step):
    """The line with points every `step` m or less (the straight south face has few)."""
    out = [line[0]]
    for i in range(1, len(line)):
        p0, n0 = line[i - 1]
        p1, n1 = line[i]
        k = max(1, int(math.ceil((p1 - p0).length / step)))
        for j in range(1, k + 1):
            t = j / k
            out.append((p0.lerp(p1, t), n1 if t > .999 else n0 if (n1 - n0).length > 1e-4 else n0))
    return out


def basin(col):
    parts = []
    rim = basin_line(False)
    loop = basin_line(True)
    # the coping: a marble lip rounded over the water, 6 cm over the walkway, 0.48 m back behind the walls' face
    lip = [(COPING_OUT, -.16), (COPING_OUT, .035), (COPING_OUT - .025, COPING_TOP), (-COPING_OVER + .035, COPING_TOP),
           (-COPING_OVER + .01, COPING_TOP - .012), (-COPING_OVER, COPING_TOP - .04), (-COPING_OVER, -.04),
           (-COPING_OVER + .012, -.062), (-COPING_OVER + .04, -.07), (0, -.07), (0, -.16)]
    parts.append(sweep("RM pool coping", col, "marble", _dense(rim, .7), lip))
    # one course of ashlar under the coping (to the band) and under the tiers' faces and the bank's end (from the pit's floor)
    parts += _blocks(col, _dense(rim, .35), ASHLAR_LO, -.16)
    north = loop[len(rim):]
    parts += _blocks(col, _dense([rim[-1]] + north + [rim[0]], .35), ASHLAR_LO, 0.0)
    # the waterline's band of mint tiles, a little proud; the tiled walls and floor under the water
    parts.append(sweep("RM pool band", col, "mint", _dense(loop, 1.0), [(-.012, BAND_LO), (.3, BAND_LO), (.3, ASHLAR_LO), (-.012, ASHLAR_LO)], closed=True, bev=.006))
    parts.append(sweep("RM pool wall", col, "mint", _dense(loop, 1.0), [(0, BASIN_FLOOR - .04), (.3, BASIN_FLOOR - .04), (.3, BAND_LO), (0, BAND_LO)], closed=True))
    bm = bmesh.new()
    vs = [bm.verts.new(p + Vector((0, 0, BASIN_FLOOR))) for p, _ in loop]
    bm.faces.new(vs)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        if f.normal.z < 0:
            f.normal_flip()
    parts.append(w._obj("RM pool floor", bm, col, ("mint",), (0, 0, 0)))
    # the overflow grates: an opening from the water's level (its crest) up 16 cm, dark inside, a bronze frame and bars
    for x in GRATES_X:
        c = Vector((x, FACE_Z, BASIN_WATER + GRATE_H * .5))
        parts.append(w._box("RM pool overflow", col, "foliage", (GRATE_W, .012, GRATE_H), c + Vector((0, .004, 0)), None, None))
        for dz in (-1, 1):
            parts.append(w._box("RM pool grate", col, "bronze", (GRATE_W + .1, .035, .035), c + Vector((0, .015, dz * (GRATE_H * .5 + .017))), None, .006))
        for dx in (-1, 1):
            parts.append(w._box("RM pool grate", col, "bronze", (.035, .035, GRATE_H + .1), c + Vector((dx * (GRATE_W * .5 + .017), .015, 0)), None, .006))
        for i in range(1, 9):
            parts.append(w._box("RM pool grate", col, "bronze", (.014, .02, GRATE_H), c + Vector((-GRATE_W * .5 + GRATE_W * i / 9, .012, 0)), None, None))
    return parts


# ------------------------------------------------------------------ the waterfall pool's rocks

def rocks(col):
    parts = []
    rnd = random.Random(13)
    for n in _nodes("RM waterfall pool's rocks"):
        parts += rock_heap(col, n, rnd, "RM pool rock")
    return parts


# ------------------------------------------------------------------ build, stills, export

KEYS = ("beach", "pond", "bridge", "rocks", "basin")
MODELS = (("beach", "RM_Z4_Beach"), ("pond", "RM_Z4_Pond"), ("bridge", "RM_Z4_Bridge"), ("rocks", "RM_Z4_Rocks"),
          ("basin", "RM_Z4_Basin"))


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cols = {}
    for key in KEYS:
        cols[key] = bpy.data.collections.new("RM z4 " + key)
        bpy.context.scene.collection.children.link(cols[key])
    beach(cols["beach"])
    pond(cols["pond"])
    bridge(cols["bridge"])
    rocks(cols["rocks"])
    basin(cols["basin"])
    bpy.context.view_layer.update()
    for key, c in cols.items():
        k.join([o for o in c.all_objects if o.type == "MESH"], "RM z4 " + key)
    # the tall walls: their own objects, the far meshes ready made (rm_ashlar.py, 12-27)
    hidden = bpy.data.collections.new("RM z4 far")
    bpy.context.scene.collection.children.link(hidden)
    ra.tier_wall(4, [(BEACH_B1, BEACH_B0, rr.L2, .14)], rr.TIER_R0 - rr.PROUD, rr.TIER_R1 + rr.PROUD, ends=(2.2, 5.5)).objects("RM z4 beach wall", cols["beach"], hidden)
    den.tower_wall().objects("RM z4 crab tower wall", cols["beach"], hidden)
    for key, c in cols.items():
        print("RM_Z4 tris", key, k.tris(c.all_objects), "objects", len(c.all_objects))
    return cols


def stills(cols):
    k.preview_materials()
    out = os.path.join(HERE, "stills", "z4")
    os.makedirs(out, exist_ok=True)
    a05, a07, a02 = (k.sheet(s) for s in ("A05", "A07", "A02"))
    water = k.graybox("RM z4 water", only=("RM pond's water", "RM waterfall"))
    wm = bpy.data.materials.new("still water")
    wm.use_nodes = True
    bs = next(nd for nd in wm.node_tree.nodes if nd.type == "BSDF_PRINCIPLED")
    bs.inputs["Base Color"].default_value = (.18, .52, .55, 1)
    bs.inputs["Roughness"].default_value = .08
    for o in water.all_objects:
        if o.type == "MESH":
            o.data.materials.clear()
            o.data.materials.append(wm)
    mid = at(LEN / 2)
    pile = k.blender_matrix(_nodes("RM beach's rock pile")[0]).to_translation()
    prock = k.blender_matrix(_nodes("RM waterfall pool's rocks")[0]).to_translation()
    jobs = (
        ("bridge", a05, (20, 410, 410, 600), ("bridge", "pond", "water"), mid, mid + N * 9 + Vector((0, 0, 4.5)) - U * 3),
        ("bridge_deck", a05, (20, 410, 410, 600), ("bridge",), at(LEN * .3), at(LEN * .3) - U * 5 + N * 1.5 + Vector((0, 0, 2.2))),
        ("piles", a05, (420, 400, 570, 580), ("bridge", "pond"), at(_along_of(k.blender_matrix(_nodes("RM C bridge's pillar")[1]).to_translation())) - Vector((0, 0, 1.4)),
         at(_along_of(k.blender_matrix(_nodes("RM C bridge's pillar")[1]).to_translation())) + N * 5.5 + Vector((0, 0, -.4))),
        ("beach", a05, (1140, 440, 1330, 560), ("beach",), rr.P(24, 42, rr.L2 + .5), rr.P(24, 30, rr.L2 + 7)),
        ("beach_rocks", a07, (440, 465, 690, 610), ("beach",), pile, pile + (pile - Vector((0, rr.CZ, pile.z))).normalized() * -7 + Vector((0, 0, 1.5))),
        ("pond_edge", a05, (1340, 400, 1500, 560), ("pond", "beach", "water"), rr.P(18, 44, POOL_WATER), rr.P(10, 38, POOL_WATER + 3.5)),
        ("reeds_close", a05, (1340, 400, 1500, 560), ("pond", "water"), rr.P(POOL_B1 - .9, 44, POOL_WATER + .55), rr.P(POOL_B1 - 3.2, 41.6, POOL_WATER + 1.5)),
        ("pool_rocks", a07, (440, 465, 690, 610), ("rocks",), prock, prock + Vector((5, -6, 3))),
        ("rock_close", a07, (440, 465, 690, 610), ("rocks",), prock + Vector((0, 0, .15)), prock + Vector((2.3, -3.0, 1.0))),
    )
    for name, sheet, box, shown, target, frm in jobs:
        sc, cam = k.still_setup(900, 760, lens=40)
        k.neutral_light(sc)
        for c in bpy.data.collections:
            c.hide_render = not any(c.name == "RM z4 " + s for s in shown)
        cam.location = Vector(frm)
        cam.rotation_euler = (Vector(target) - cam.location).to_track_quat("-Z", "Y").to_euler()
        ref = k.crop(sheet, box, os.path.join(out, "_ref_%s.png" % name))
        tmp = os.path.join(out, "_tmp.png")
        sc.render.filepath = tmp
        bpy.ops.render.render(write_still=True)
        k.compare(ref, tmp, os.path.join(out, "%s_compare.png" % name))
        os.remove(tmp)
    for c in bpy.data.collections:
        c.hide_render = False
    bpy.data.collections.remove(water)
    print("STILLS", out)


def export(cols):
    for key, model in MODELS:
        print("RM_EXPORT", k.export(cols[key].name, model, "Z4", None, lod=False))


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    cols = build()
    if "stills" in args:
        stills(cols)
    if "export" in args:
        export(cols)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "rm_z4_pond.blend"))

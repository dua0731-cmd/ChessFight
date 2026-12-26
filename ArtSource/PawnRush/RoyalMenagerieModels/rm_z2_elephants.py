"""Royal menagerie zone 2, the elephants' board and the wall elephant (R1121 map production step 6, 2026-12-21: the user
"봤어, 다음 구역" after zone 1 in Unity). Sheets RM_A04 (marble and walnut tiles, fence, hay rack, rope net) and RM_A01
(the gate).

    blender -b --factory-startup --python rm_z2_elephants.py -- [stills] [export]

Reads the graybox as built (rm_blockout.json). Five models, all in the section's frame:
  RM_Z2_Board   - the 8 x 8 board: cream marble and walnut slabs over "RM board square", a honey-wood frame with a gold
                  inlay over "RM board's frame" (the whole "RM chess board (pictures)" group).
  RM_Z2_Fence   - the paddock fence: zone 1's pit rail (cream rails, balusters, a striped post every second bar) along every
                  "RM paddock fence (bars)" group.
  RM_Z2_Gates   - the paddock's two gates and the pit's gate: cream pillars with a pink panel and a gold ball, a gold arch
                  with pickets, scrolls and a crest over the way (no leaves: the ways stay open); covers "RM paddock gates
                  (pictures)" and "RM pit gate (pictures)".
  RM_Z2_HayRack - the honey-wood manger on the tier's wall where the wall elephant eats, X lattice, two brackets into the
                  wall, a heap of hay; covers "RM hay rack (pictures)".
  RM_Z2_Net     - the rope net down the wall elephant's flank: a wooden bar under the saddle's edge, a knotted rope grid to
                  the ground; covers "RM net's rope" and the held span's picture (its collider stays).
The elephants themselves come from the user's Tripo later. Colliders and timing stay the builder's.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bmesh, bpy                       # noqa: E402
from mathutils import Matrix, Vector, noise    # noqa: E402
import rm_kit as k                      # noqa: E402
import rm_t0_winch as w                 # noqa: E402
import rm_z1_tigers as z1               # noqa: E402  (pit_rail, candy_post, _tube, _by_parent, _blender_ends)


def _nodes(name):
    return [n for n in k.dump()["nodes"] if n["name"] == name]


def _rot(n):
    """A graybox node's rotation (Blender), its scale taken out: columns = Unity local x, z, y."""
    m = k.blender_matrix(n).to_3x3()
    return Matrix([m.col[i].normalized() for i in range(3)]).transposed()


def _slab_bm(bm, centre, size):
    """A box into an existing bmesh."""
    r = bmesh.ops.create_cube(bm, size=1.0)
    vs = r["verts"]
    bmesh.ops.scale(bm, vec=size, verts=vs)
    bmesh.ops.translate(bm, vec=centre, verts=vs)


# ------------------------------------------------------------------ the board

def board(col):
    parts = []
    light, dark = bmesh.new(), bmesh.new()
    for n in _nodes("RM board square"):
        c = k.blender_matrix(n).to_translation()
        bm = light if n["material"].endswith("Light") else dark
        # the slab's top 2.5 cm over the floor, sunk 2 cm under it; 4.18 m so the bevels leave a thin seam
        _slab_bm(bm, Vector((c.x, c.y, .0025)), (4.18, 4.18, .045))
    for name, bm, slot in (("RM board light", light, "marble"), ("RM board dark", dark, "walnut")):
        ob = k.new_object(name, bm, col, (slot,))
        bpy.context.view_layer.update()
        k.surface_uvs(ob)
        k.bevel(ob, .018, 2)
        parts.append(ob)
    f = k.blender_matrix(_nodes("RM board's frame")[0])
    c = f.to_translation()
    half = 16.8                              # T.BoardX1 (4 x 4.2)
    rim = .6
    for sx, sy, lx, ly in ((0, 1, 2 * (half + rim), rim), (0, -1, 2 * (half + rim), rim), (1, 0, rim, 2 * half), (-1, 0, rim, 2 * half)):
        at = Vector((c.x + sx * (half + rim * .5), c.y + sy * (half + rim * .5), .007))
        parts.append(w._box("RM board frame", col, "wood", (lx, ly, .055), at, bev=.02))
    for sx, sy, lx, ly in ((0, 1, 2 * half + .1, .05), (0, -1, 2 * half + .1, .05), (1, 0, .05, 2 * half + .1), (-1, 0, .05, 2 * half + .1)):
        at = Vector((c.x + sx * (half + .025), c.y + sy * (half + .025), .016))
        parts.append(w._box("RM board inlay", col, "gold", (lx, ly, .05), at, bev=.008))
    return parts


# ------------------------------------------------------------------ the gates

def _pillar(col, foot, along):
    """A cream gate pillar (sheet A01): a thick base block with a stepped moulding (12-21, user: "문 하단 블록은
    두툼하게"), a shaft with a framed pink panel on every face, a neck band, a broad cornice, a cap, a gold ball."""
    rot = Matrix.Rotation(math.atan2(along.y, along.x), 3, "Z")
    parts = [
        w._box("RM gate plinth", col, "marble", (.68, .68, .5), foot + Vector((0, 0, .25)), rot, .045),
        w._box("RM gate plinth step", col, "marble", (.58, .58, .1), foot + Vector((0, 0, .55)), rot, .035),
        w._box("RM gate shaft", col, "marble", (.46, .46, 1.84), foot + Vector((0, 0, 1.52)), rot, .02),
        w._box("RM gate neck band", col, "marble", (.52, .52, .08), foot + Vector((0, 0, 2.38)), rot, .025),
        w._box("RM gate cornice", col, "marble", (.64, .64, .18), foot + Vector((0, 0, 2.53)), rot, .045),
        w._box("RM gate cap", col, "marble", (.54, .54, .1), foot + Vector((0, 0, 2.67)), rot, .03),
    ]
    for i in range(4):
        d = rot @ (Matrix.Rotation(i * math.pi / 2, 3, "Z") @ Vector((1, 0, 0)))
        parts += pillar_panel(col, foot + Vector((0, 0, 1.48)) + d * .23, d, .28, 1.3)
    parts.append(w._obj("RM gate neck", k.lathe([(0, 0), (.13, 0), (.1, .05), (.07, .09), (.11, .12), (0, .12)], 20, smooth=True),
                        col, ("gold",), foot + Vector((0, 0, 2.72)), .0))
    parts.append(w._ball("RM gate ball", col, "gold", foot + Vector((0, 0, 2.98)), .17, 24))
    return parts


def pillar_panel(col, centre, d, wdt, hgt, name="RM gate panel"):
    """A sheet-A01 inset on a pillar face (12-21, user: "그냥 분홍만 있는 텍스쳐"): one smooth pink-marble slab
    (`panel`, veined, no tile joints) sunk a little into the face, ringed by a raised rounded cream-marble moulding.
    `centre` is on the face, `d` the face's outward normal."""
    r2 = Matrix.Rotation(math.atan2(d.y, d.x), 3, "Z")
    side = Vector((-d.y, d.x, 0))
    parts = [w._box(name, col, "inset", (.02, wdt, hgt), centre + d * .002, r2, .006)]
    t = .045
    for s in (-1, 1):
        parts.append(w._box(name + " frame", col, "marble", (.035, t, hgt + 2 * t), centre + d * .012 + side * (s * (wdt / 2 + t / 2)), r2, .014))
        parts.append(w._box(name + " frame", col, "marble", (.035, wdt, t), centre + d * .012 + Vector((0, 0, s * (hgt / 2 + t / 2))), r2, .014))
    return parts


def _scroll(a, centre, u, v, r0, turns, flip, seg=40):
    """A flat spiral (the arch's C-scrolls): from radius r0 inward over `turns`, in the u/v plane round centre."""
    pts = []
    for i in range(seg + 1):
        t = i / seg
        ang = flip * (a + turns * 2 * math.pi * t)
        r = r0 * (1 - .72 * t)
        pts.append(centre + u * (math.cos(ang) * r) + v * (math.sin(ang) * r))
    return pts


def _ptube(name, col, slot, pts, r, sides=10, taper=None):
    """A round tube with a parallel-transported frame: no pinch where it runs vertical (z1._tube's frame flips there,
    which broke the scrolls' rings, 12-21). UVs along it in metres."""
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    n = len(pts)
    dirs = [(pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized() for i in range(n)]
    side = dirs[0].cross(Vector((0, 0, 1)))
    if side.length < 1e-4:
        side = dirs[0].cross(Vector((1, 0, 0)))
    side.normalize()
    rings, along = [], 0.0
    for i, p in enumerate(pts):
        if i:
            side = dirs[i - 1].rotation_difference(dirs[i]) @ side
            side = (side - dirs[i] * side.dot(dirs[i])).normalized()
            along += (p - pts[i - 1]).length
        up = dirs[i].cross(side).normalized()
        ri = r * (taper(i / (n - 1)) if taper else 1.0)
        rings.append(([bm.verts.new(p + (side * math.cos(2 * math.pi * j / sides) + up * math.sin(2 * math.pi * j / sides)) * ri)
                       for j in range(sides)], along))
    for i in range(n - 1):
        (r0, a0), (r1, a1) = rings[i], rings[i + 1]
        for j in range(sides):
            j1 = (j + 1) % sides
            f = bm.faces.new((r0[j], r1[j], r1[j1], r0[j1]))
            f.smooth = True
            for loop, (uu, vv) in zip(f.loops, ((a0, j), (a1, j), (a1, j + 1), (a0, j + 1))):
                loop[uv].uv = (uu, vv / sides * 2 * math.pi * r)
    for ring, _ in (rings[0], rings[-1]):                 # round caps: a bead-like close
        bm.faces.new(ring[::-1] if ring is rings[0][0] else ring)
    return k.new_object(name, bm, col, (slot,))


def _spiral(c, u, v, r0, a0, turns, d, seg=36, shrink=.7):
    """Points of a spiral in the u/v plane: from angle a0 at radius r0, turning `turns` times in direction d (+1 = from u
    toward v) and closing to (1 - shrink) r0 - a volute's line from its outer end to its eye."""
    out = []
    for i in range(seg + 1):
        t = i / seg
        ang = a0 + d * turns * 2 * math.pi * t
        r = r0 * (1 - shrink * t ** .9)
        out.append(c + u * (math.cos(ang) * r) + v * (math.sin(ang) * r))
    return out


def _s_scroll(col, c, u, v, w_, r, tube, name="RM gate scroll"):
    """An S-scroll (sheet A01's band between the arcs): two volutes turning the same way joined by a swept stem, a gold
    bead in each eye; `w_` wide, eyes of radius r."""
    left = _spiral(c - u * (w_ / 2 - r), u, v, r, math.pi / 2, .95, 1)
    right = _spiral(c + u * (w_ / 2 - r), u, v, r, -math.pi / 2, .95, 1)
    pts = list(reversed(left)) + right
    parts = [_ptube(name, col, "gold", pts, tube, 10, taper=lambda t: .75 + .5 * math.sin(math.pi * t))]
    for e in (left[-1], right[-1]):
        parts.append(w._ball(name + " eye", col, "gold", e, tube * 1.7, 12))
    return parts


def _arch(col, p0, p1, z0=2.8, inset=.25, max_rise=1.8, foot_z=.6):
    """The gold arch between two pillars (sheet A01's top): a straight bar at the cap's height, an inner and an outer arc
    with C-scrolls between them, pickets under the inner arc, and a crest of three curls and a ball at the crown."""
    parts = []
    u = (p1 - p0)
    u.z = 0
    u.normalize()
    v = Vector((0, 0, 1))
    a, b = p0 + u * inset, p1 - u * inset          # the pillars' inner faces
    L = (b - a).length
    H = min(max_rise, .3 * L)                      # the inner arc's rise: a round arch, not a flat truss
    a.z = b.z = z0
    sc = max(1.0, min(1.9, L / 4.0))               # wide gates get a bigger crest and band (the sheet's crest is ~1/3 of the gate)
    band = .26 * sc ** .6
    tr = .045

    Rr = (L * L / 4 + H * H) / (2 * H)             # a circle's arc through both ends and the crown

    def arc_at(t, extra=0.0):
        x = (t - .5) * L
        y = math.sqrt(max(0.0, Rr * Rr - x * x)) - (Rr - H)
        return a.lerp(b, t) + v * (.06 + extra * (.35 + .65 * y / H) + y)

    parts.append(_ptube("RM gate bar", col, "gold", [a - u * .12, b + u * .12], tr, 10))
    # the arch stands on the pillars (12-21, user: "문 연결부 부분 자연스럽게 이어지게"): a gold stile down each
    # pillar's inner face to the plinth, hinge straps into the stone, a curved corner bracket with a curl where the
    # bar meets the stile, and the arcs' feet sit on a gold shoe on the pillar's cornice
    for end, s in ((a, 1), (b, -1)):
        e = end + u * (s * .035)
        foot = Vector((e.x, e.y, foot_z))
        parts.append(_ptube("RM gate stile", col, "gold", [foot, Vector((e.x, e.y, z0 + .1))], .05, 10))
        parts.append(w._ball("RM gate stile knob", col, "gold", Vector((e.x, e.y, z0 + .14)), .07, 12))
        parts.append(w._rod("RM gate stile shoe", col, "gold", foot - v * .04, foot + v * .08, .075, 12))
        for hz in (foot_z + .55, (foot_z + z0) / 2, z0 - .45):
            h = Vector((e.x, e.y, hz))
            parts.append(w._box("RM gate hinge", col, "gold", (.2, .06, .1), h - u * (s * .08),
                                Matrix.Rotation(math.atan2(u.y, u.x), 3, "Z"), .015))
            parts.append(w._rod("RM gate hinge pin", col, "gold", h - v * .09, h + v * .09, .035, 10))
        R = min(.7, (z0 - foot_z) * .3)
        cc = e + u * (s * R) - v * R
        arc = [cc - u * (s * R * math.cos(t)) + v * (R * math.sin(t)) for t in (math.pi / 2 * i / 16 for i in range(17))]
        parts.append(_ptube("RM gate corner", col, "gold", arc, .03, 8))
        cs = e + u * (s * R * .32) - v * (R * .32)
        parts.append(_ptube("RM gate corner curl", col, "gold", _scroll(math.pi * .75, cs, u * s, v, R * .24, 1.1, 1), .022, 6))
        parts.append(w._ball("RM gate corner boss", col, "gold", cs, .035, 10))
    inner = [arc_at(i / 48) for i in range(49)]
    outer = [arc_at(i / 48, band) - u * 0 for i in range(49)]
    outer = [a + v * .1] + outer[1:-1] + [b + v * .1]
    parts.append(_ptube("RM gate arc", col, "gold", inner, tr, 10))
    parts.append(_ptube("RM gate arc", col, "gold", outer, .04, 10))
    # pickets under the inner arc, each with a collar
    n = max(5, int(L / .24))
    for i in range(1, n):
        t = i / n
        q = a.lerp(b, t)
        parts.append(w._rod("RM gate picket", col, "gold", q, arc_at(t), .024, 10))
        parts.append(w._ball("RM gate picket knob", col, "gold", q + v * .16, .042, 10))
    # S-scrolls along the band between the arcs (12-21, user: "소용돌이 모델링 신경 써줘"), each tilted to follow the
    # arc, mirrored either side of the crown, thick round stock with a bead in every eye
    m = max(2, int(L / .8))
    for i in range(m):
        t = (i + .5) / m
        if abs(t - .5) < .6 / m:
            continue
        c = arc_at(t, band * .5)
        tang = (arc_at(min(1, t + .01), band * .5) - arc_at(max(0, t - .01), band * .5)).normalized()
        nrm = v - tang * v.dot(tang)
        nrm.normalize()
        uu = tang if t < .5 else -tang
        parts += _s_scroll(col, c, uu, nrm, min(.42 * sc ** .6, L / m * .7), band * .36, .022 * sc ** .5)
    # the crest: two big volutes on stems from the crown, curling out and over into eyes with beads, a pointed
    # loop rising between them, the crown ball on top
    crown = arc_at(.5, band)
    s_ = sc
    rv = .2 * s_
    for side in (-1, 1):
        us = u * side
        c = crown + us * (.27 * s_) + v * (.24 * s_)
        vol = _spiral(c, us, v, rv, -math.pi / 2 - .5, 1.55, 1, 64, .58)
        stem = [crown + us * (.02 * s_), crown.lerp(vol[0], .5) - v * (.02 * s_)]
        parts.append(_ptube("RM gate crest volute", col, "gold", stem + vol, .045 * s_ ** .7, 12, taper=lambda t: 1.0 - .3 * t))
        parts.append(w._ball("RM gate crest eye", col, "gold", vol[-1], .06 * s_ ** .8, 14))
    loop = []
    for i in range(41):
        t = i / 40
        ang = 2 * math.pi * t
        x = .13 * math.sin(ang)
        y = .2 * (1 - math.cos(ang)) * (1 + .3 * (1 - math.cos(ang)) / 2)
        loop.append(crown + u * (x * (1 - .45 * (y / .65)) * s_) + v * ((.05 + y) * s_))
    parts.append(_ptube("RM gate crest loop", col, "gold", loop, .035 * s_ ** .7, 10))
    parts.append(w._ball("RM gate crest boss", col, "gold", crown + v * (.24 * s_), .06 * s_ ** .8, 12))
    parts.append(w._ball("RM gate crest ball", col, "gold", crown + v * (.66 * s_), .14 * s_ ** .8, 24))
    parts.append(w._ball("RM gate crown bead", col, "gold", crown + v * (.03 * s_), .06 * s_ ** .8, 12))
    return parts


def gates(col):
    parts = []
    for post, arch in (("RM paddock gate post", "RM paddock gate arch"), ("RM pit gate post", "RM pit gate arch")):
        posts = [k.blender_matrix(n).to_translation() for n in _nodes(post)]
        for an in _nodes(arch):
            c = k.blender_matrix(an).to_translation()
            two = sorted(posts, key=lambda p: (p.xy - c.xy).length)[:2]
            p0, p1 = (Vector((p.x, p.y, 0)) for p in two)
            along = (p1 - p0).normalized()
            for p in (p0, p1):
                parts += _pillar(col, p, along)
            parts += _arch(col, p0, p1)
    return parts


# ------------------------------------------------------------------ the hay rack

def hay_rack(col):
    n = _nodes("RM hay rack")[0]
    R = _rot(n)
    C = k.blender_matrix(n).to_translation()
    hay = k.blender_matrix(_nodes("RM hay")[0]).to_translation()
    out = (C - hay)
    out.z = 0
    out = out.normalized()                              # toward the wall
    X = out
    Y = R @ Vector((0, 1, 0))                           # Unity local z: the rack's length
    Y = (Y - X * Y.dot(X)).normalized()
    Z = Vector((0, 0, 1))
    base = Vector((C.x, C.y, 0))

    def P(x, y, z):                                     # x toward the wall, y along, z up (absolute height)
        return base + X * x + Y * y + Z * z

    parts = []
    # sheet A04's manger: a box that flares toward the top on the front and the ends, a thick rounded rim frame, a
    # broad bottom band, a diamond lattice of thick slats over the packed hay, corner posts running down into short
    # splayed legs; here it stands on a timber shelf braced to the wall (the graybox box is 2.8 m up).
    hl0, hl1 = 1.36, 1.5                                 # half length at the bottom, at the rim
    z0, z1t = 2.78, 3.86                                 # the bottom, the rim
    back, f0, f1 = .25, -.18, -.38                       # the wall, the front's foot and top (it flares out)
    B = lambda *a: parts.append(w._beam(*a))  # noqa: E731

    def fr(t):                                           # the front's x at height fraction t
        return f0 + (f1 - f0) * t

    def hl(t):
        return hl0 + (hl1 - hl0) * t

    def T(z):
        return (z - z0) / (z1t - z0)
    # the shelf it stands on: a ledge board on two cantilevers with diagonal braces into the wall
    zs = z0 - .42
    parts.append(w._board("RM hay rack shelf", col, "wood", P(back - .33, -hl0 - .22, zs), P(back - .33, hl0 + .22, zs),
                          .66, .1, Z, .02))
    for y in (-hl0 + .25, 0.0, hl0 - .25):
        B("RM hay rack cantilever", col, "wood", P(back, y, zs - .1), P(f0 - .2, y, zs - .1), .12, .02)
        B("RM hay rack brace", col, "wood", P(back - .02, y, zs - .95), P(f0 - .1, y, zs - .13), .1, .02)
    # legs: short and splayed outward (both ways), a flat foot pad on the shelf
    for sy in (-1, 1):
        for xb, xo in ((f0 + .02, -.1), (back - .08, 0.0)):
            top = P(xb, sy * (hl0 - .02), z0 + .02)
            foot = P(xb + xo, sy * (hl0 + .16), zs + .05)
            B("RM hay rack leg", col, "wood", foot, top, .13, .03)
            parts.append(w._box("RM hay rack foot", col, "wood", (.22, .26, .06), foot - Vector((0, 0, .02))))
    # the floor and the broad bottom band (front and ends), a lip standing proud
    parts.append(w._board("RM hay rack floor", col, "wood", P((back + f0) / 2, -hl0, z0 + .03), P((back + f0) / 2, hl0, z0 + .03),
                          back - f0, .06, Z, .015))
    zb0, zb1 = z0 - .02, z0 + .2
    tb = T((zb0 + zb1) / 2)
    parts.append(w._board("RM hay rack band", col, "wood", P(fr(tb) - .05, -hl(tb) - .08, (zb0 + zb1) / 2),
                          P(fr(tb) - .05, hl(tb) + .08, (zb0 + zb1) / 2), zb1 - zb0, .08, -X, .025))
    for sy in (-1, 1):
        parts.append(w._board("RM hay rack band", col, "wood", P(fr(tb) - .05, sy * (hl(tb) + .05), (zb0 + zb1) / 2),
                              P(back, sy * (hl(tb) + .05), (zb0 + zb1) / 2), zb1 - zb0, .08, Y * sy, .025))
    # corner posts (thick, leaning with the flare)
    for sy in (-1, 1):
        B("RM hay rack post", col, "wood", P(f0 - .02, sy * (hl0 + .02), z0), P(f1 - .02, sy * (hl1 + .02), z1t), .15, .035)
        B("RM hay rack post", col, "wood", P(back - .07, sy * (hl0 + .02), z0), P(back - .07, sy * (hl1 + .02), z1t), .15, .035)
    # the rim: a thick rounded frame overhanging all round
    zr = z1t + .02
    rf, rb, ry = f1 - .1, back + .02, hl1 + .1
    for a, b in ((P(rf, -ry, zr), P(rf, ry, zr)), (P(rb - .06, -ry, zr), P(rb - .06, ry, zr))):
        B("RM hay rack rim", col, "wood", a, b, .17, .06)
    for sy in (-1, 1):
        B("RM hay rack rim", col, "wood", P(rf - .02, sy * ry, zr), P(rb, sy * ry, zr), .17, .06)
    # the diamond lattice: two families of thick slats at +-50 deg, clipped to the panel between band and rim
    zl0, zl1 = zb1 + .01, z1t - .09

    def lattice(face, u0, u1, step, off):
        """face(u, z) -> point on the panel; slats along u+z and u-z, `step` apart along u."""
        h = zl1 - zl0
        k_ = .72                                         # du per dz of a slat (~55 deg, sheet A04)
        for sgn, lift in ((1, 0.0), (-1, .016)):          # nearly one plane: the front family must not shade the back one
            c = u0 - h * k_ + (step / 2 if sgn < 0 else 0.0)   # the two families half a step apart: diamonds
            while c < u1 + h * k_:
                # the slat u = c + sgn*k_*(z - zl0) for z in [zl0, zl1], clipped to [u0, u1]
                za, zb = zl0, zl1
                ua, ub = c + (0 if sgn > 0 else h * k_), c + (h * k_ if sgn > 0 else 0)
                # clip
                def clip(ua, za, ub, zb):
                    if ua > ub:
                        ua, za, ub, zb = ub, zb, ua, za
                    if ub < u0 or ua > u1:
                        return None
                    if ua < u0:
                        za = za + (zb - za) * (u0 - ua) / (ub - ua); ua = u0
                    if ub > u1:
                        zb = za + (zb - za) * (u1 - ua) / (ub - ua) if ub != ua else zb; ub = u1
                    return ua, za, ub, zb
                r = clip(ua, za, ub, zb)
                if r and math.hypot(r[2] - r[0], r[3] - r[1]) > .12:
                    pa, pb = face(r[0], r[1], lift), face(r[2], r[3], lift)
                    yield pa, pb
                c += step
    for pa, pb in lattice(lambda u, z, l: P(fr(T(z)) - .05 - l, u * hl(T(z)) / hl1, z), -hl1 + .06, hl1 - .06, .4, 0):
        parts.append(w._board("RM hay rack slat", col, "wood", pa, pb, .13, .06, -X, .025))
    for sy in (-1, 1):
        for pa, pb in lattice(lambda u, z, l, sy=sy: P(u, sy * (hl(T(z)) + .04 + l), z), fr(.5), back - .12, .4, 0):
            parts.append(w._board("RM hay rack slat", col, "wood", pa, pb, .13, .06, Y * sy, .025))
    # the hay packed behind the lattice: a lumpy hay sheet following the front, the ends filled
    rnd = random.Random(7)
    fill = bmesh.new()
    zb, zt = zb1 - .02, z1t - .02
    nu, nv = 110, 22
    gv = []
    for i in range(nu + 1):
        row = []
        u = -1 + 2 * i / nu
        for j in range(nv + 1):
            z = zb + (zt - zb) * j / nv
            t = T(z)
            y = u * (hl(t) - .02)
            bump = (.09 * (noise.noise(Vector((y * 3.4, z * 3.6, .4))) * .5 + .5) + .025 * noise.noise(Vector((y * 11, z * 11, 2.2)))
                    + .012 * math.sin((y * 1.3 + z * 3.0) * 38))                     # bundles and a combed strand ripple
            row.append(fill.verts.new(P(fr(t) + .15 - bump, y, z)))       # always behind both slat layers
        gv.append(row)
    for i in range(nu):
        for j in range(nv):
            fill.faces.new((gv[i][j], gv[i][j + 1], gv[i + 1][j + 1], gv[i + 1][j])).smooth = True
    fo = k.new_object("RM hay fill", fill, col, ("hay",))
    bpy.context.view_layer.update()
    k.surface_uvs(fo)
    parts.append(fo)
    for sy in (-1, 1):
        parts.append(w._board("RM hay fill end", col, "hay", P((fr(.5) + back) / 2, sy * (hl(.5) - .03), zb),
                              P((fr(.5) + back) / 2, sy * (hl(.5) - .03), zt), back - fr(.5) - .1, .04, Y, .01))
    # the heap: a high fluffy mound over the rim
    bm = bmesh.new()
    nx, ny = 14, 48
    x0h, x1h = f1 - .1, back - .02

    def top(x, y):
        sx = (x - x0h) / (x1h - x0h)
        sy = y / (2 * (hl1 + .08)) + .5
        if not (0 <= sx <= 1 and 0 <= sy <= 1):
            return z1t - .05
        dome = math.sin(math.pi * sx) ** .5 * math.sin(math.pi * sy) ** .22
        return z1t - .1 + .62 * dome + .1 * noise.noise(Vector((x * 3.1, y * 1.9, 1.7))) * dome
    grid = []
    for i in range(nx + 1):
        row = []
        for j in range(ny + 1):
            x = x0h + (x1h - x0h) * i / nx
            y = (j / ny - .5) * 2 * (hl1 + .08)
            row.append(bm.verts.new(P(x, y, top(x, y))))
        grid.append(row)
    for i in range(nx):
        for j in range(ny):
            bm.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1])).smooth = True
    heap = k.new_object("RM hay heap", bm, col, ("hay",))
    bpy.context.view_layer.update()
    k.surface_uvs(heap)
    parts.append(heap)
    # tufts: bunches of thick strands springing up and arching out over the heap (sheet: glossy noodle-like straw),
    # and a few long ones hanging over the front rim
    for tn in range(120):
        x = rnd.uniform(x0h + .05, x1h - .08)
        y = rnd.uniform(-hl1, hl1)
        root = P(x, y, top(x, y) - .02)
        for sn in range(rnd.randint(6, 8)):
            ang = rnd.uniform(0, 2 * math.pi)
            curl = rnd.uniform(-1.2, 1.2)                # each strand bends sideways as it goes: noodles, not sticks
            ln = rnd.uniform(.3, .5)
            rise = rnd.uniform(.06, .2)
            pts, q = [], Vector(root)
            for i in range(7):
                t = i / 6
                a_ = ang + curl * t
                if i:
                    q = q + (X * math.cos(a_) + Y * math.sin(a_)) * (ln / 6)
                qd = q - base
                hz = top(qd.dot(X), qd.dot(Y))
                pts.append(Vector((q.x, q.y, max(hz - .01, root.z - .05) + rise * math.sin(math.pi * t) * (1 - .4 * t))))
            parts.append(z1._tube("RM hay straw", col, "hay", pts, rnd.uniform(.018, .026), 5, taper=lambda t: 1 - .45 * t))
    for sn in range(5):
        y = rnd.uniform(-hl1 + .1, hl1 - .1)
        root = P(f1 - .02, y, top(f1, y) - .02)
        ln = rnd.uniform(.12, .3)
        pts = [root, root + X * -.08 + Z * .03, root + X * -.16 + Z * -.05, root + X * -.18 + Z * -ln]
        parts.append(z1._tube("RM hay straw", col, "hay", pts, rnd.uniform(.018, .026), 6, taper=lambda t: 1 - .5 * t))
    return parts


# ------------------------------------------------------------------ the rope net

def net(col):
    ropes = sorted((k.blender_matrix(n).to_translation() for n in _nodes("RM net's rope")), key=lambda p: p.y)
    x = ropes[0].x
    ys = [p.y for p in ropes]
    top = 4.42
    rows = [.22 + .45 * i for i in range(9)]           # 0.22 .. 3.82
    parts = []
    rnd = random.Random(3)
    jit = lambda: Vector((0, 0, rnd.uniform(-.012, .012)))   # up and down only: a sideways nudge twists the uprights' tubes  # noqa: E731
    knots = {(i, j): Vector((x, y, z)) + jit() for i, y in enumerate(ys) for j, z in enumerate(rows)}
    # the bar under the saddle's edge, the ropes looped round it
    parts.append(w._rod("RM net bar", col, "wood", Vector((x + .04, ys[0] - .3, top + .06)), Vector((x + .04, ys[-1] + .3, top + .06)), .065, 16))
    for y in (ys[0] - .3, ys[-1] + .3):
        parts.append(w._ball("RM net bar end", col, "wood", Vector((x + .04, y, top + .06)), .08, 12))
    for i, y in enumerate(ys):
        pts = [Vector((x, y, .02))] + [knots[(i, j)] for j in range(len(rows))] + [Vector((x, y, top - .06))]
        parts.append(z1._tube("RM net rope", col, "rope", pts, .046, 8))
        loop = [Vector((x + .04, y, top + .06)) + Vector((math.cos(2 * math.pi * t / 16), 0, math.sin(2 * math.pi * t / 16))) * .115
                for t in range(17)]
        parts.append(z1._tube("RM net loop", col, "rope", loop, .04, 8))
    for j, z in enumerate(rows):
        pts = []
        for i in range(len(ys) - 1):
            a, b = knots[(i, j)], knots[(i + 1, j)]
            for s in range(4):
                t = s / 4
                pts.append(a.lerp(b, t) - Vector((0, 0, .045 * math.sin(math.pi * t))))
        pts.append(knots[(len(ys) - 1, j)])
        parts.append(z1._tube("RM net rope", col, "rope", pts, .044, 8))
    for (i, j), p in knots.items():
        # a binding: a flattened knob and a wrap round the upright
        kb = w._ball("RM net knot", col, "rope", p, .075, 12)
        kb.scale = (.85, 1.15, 1.15)
        parts.append(kb)
        for tilt in (1, -1):        # two turns crossing over the knob, like the sheet's square knots
            ring = [p + Vector((.035 * math.sin(2 * math.pi * t / 16) + .0,
                                math.cos(2 * math.pi * t / 16) * .085,
                                tilt * math.cos(2 * math.pi * t / 16) * .06 + math.sin(2 * math.pi * t / 16) * .055))
                    for t in range(17)]
            parts.append(z1._tube("RM net wrap", col, "rope", ring, .028, 6))
    return parts


# ------------------------------------------------------------------ build, stills, export

KEYS = ("board", "fence", "gates", "hay", "net")


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cols = {}
    for key in KEYS:
        cols[key] = bpy.data.collections.new("RM z2 " + key)
        bpy.context.scene.collection.children.link(cols[key])
    board(cols["board"])
    z1.pit_rail(cols["fence"], "RM paddock fence")
    gates(cols["gates"])
    hay_rack(cols["hay"])
    net(cols["net"])
    bpy.context.view_layer.update()
    for key, c in cols.items():
        k.join([o for o in c.all_objects if o.type == "MESH"], "RM z2 " + key)
    for key, c in cols.items():
        print("RM_Z2 tris", key, k.tris(c.all_objects), "objects", len(c.all_objects))
    return cols


def stills(cols):
    k.preview_materials()
    out = os.path.join(HERE, "stills", "z2")
    os.makedirs(out, exist_ok=True)
    a04, a01 = k.sheet("A04"), k.sheet("A01")
    rack = k.blender_matrix(_nodes("RM hay rack")[0]).to_translation()
    hay = k.blender_matrix(_nodes("RM hay")[0]).to_translation()
    inward = (hay - rack)
    inward.z = 0
    inward.normalize()
    jobs = (
        ("board", a04, (20, 485, 470, 620)),
        ("fence", a04, (490, 455, 730, 622)),
        ("gate", a01, (665, 500, 1010, 765)),
        ("gate_crest", a01, (665, 500, 1010, 640)),
        ("hayrack", a04, (900, 475, 1095, 622)),
        ("net", a04, (1095, 395, 1345, 620)),
    )
    keymap = {"board": "board", "fence": "fence", "gate": "gates", "gate_crest": "gates", "hayrack": "hay", "net": "net"}
    for name, sheet, box in jobs:
        sc, cam = k.still_setup(900, 760, lens=50)
        k.neutral_light(sc)
        for c in bpy.data.collections:
            c.hide_render = c.name != "RM z2 " + keymap[name]
        if name == "board":
            corner = Vector(k.at((-16.8, 0, 37.2)))
            k.aim(cam, corner + Vector((3.5, 3.5, 0)), -35, 32, 11)
        elif name == "fence":
            bars = max(z1._by_parent("RM paddock fence bar"), key=len)
            p0 = k.blender_matrix(bars[4]).to_translation()
            d = k.blender_matrix(bars[6]).to_translation() - p0
            mid = p0 + d * .5
            cam_dir = Vector((d.y, -d.x, 0)).normalized()
            cam.location = mid + cam_dir * 4.2 - Vector((0, 0, .1))
            cam.rotation_euler = (mid - cam.location).to_track_quat("-Z", "Y").to_euler()
        elif name == "gate":
            t = Vector(k.at((-16.8, 2.0, 54)))
            cam.location = Vector(k.at((-6.5, 1.8, 54)))
            cam.rotation_euler = (t - cam.location).to_track_quat("-Z", "Y").to_euler()
        elif name == "gate_crest":
            t = Vector(k.at((-16.8, 5.2, 54)))
            cam.location = Vector(k.at((-12.6, 4.9, 54)))
            cam.rotation_euler = (t - cam.location).to_track_quat("-Z", "Y").to_euler()
        elif name == "hayrack":
            t = Vector((rack.x, rack.y, 3.45))
            cam.location = t + inward * 4.6 + Vector((0, 0, .6)) + inward.cross(Vector((0, 0, 1))) * 1.5
            cam.rotation_euler = (t - cam.location).to_track_quat("-Z", "Y").to_euler()
        else:
            t = Vector(k.at((31.5, 3.2, 58.65)))
            cam.location = Vector(k.at((25.8, 3.0, 57.2)))
            cam.rotation_euler = (t - cam.location).to_track_quat("-Z", "Y").to_euler()
        ref = k.crop(sheet, box, os.path.join(out, "_ref_%s.png" % name))
        tmp = os.path.join(out, "_tmp.png")
        sc.render.filepath = tmp
        bpy.ops.render.render(write_still=True)
        k.compare(ref, tmp, os.path.join(out, "%s_compare.png" % name))
        os.remove(tmp)
    for c in bpy.data.collections:
        c.hide_render = False
    print("STILLS", out)


MODELS = (("board", "RM_Z2_Board"), ("fence", "RM_Z2_Fence"), ("gates", "RM_Z2_Gates"), ("hay", "RM_Z2_HayRack"), ("net", "RM_Z2_Net"))


def export(cols):
    for key, model in MODELS:
        print("RM_EXPORT", k.export(cols[key].name, model, "Z2", None, lod=False))


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    cols = build()
    if "stills" in args:
        stills(cols)
    if "export" in args:
        export(cols)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "rm_z2_elephants.blend"))

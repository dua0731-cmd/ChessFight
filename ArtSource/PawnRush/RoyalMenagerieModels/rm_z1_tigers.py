"""Royal menagerie zone 1, the tigers' meat lines (R1121 map production step 6, 2026-12-21: the user "봤어, 다음 단계" after
the test piece). Sheet RM_A03 beside the winch: the candy-striped rope post, the rope lying in its sandy groove, the
meat lump, the roadside rail.

    blender -b --factory-startup --python rm_z1_tigers.py -- [stills] [export]

Reads the graybox as built (rm_blockout.json, Tools/Run-RoyalMenagerie.ps1 -Dump), so every piece sits where the builder
put its stand-in. Three models:
  RM_Z1_Lines    (the section's frame) - per meat line: the rope in its groove, from the winch down to the post by the
                 rail, laid along the graybox's half-metre pieces, and the striped rope post; covers "RM meat line's
                 rope" / "groove" / "post".
  RM_Z1_PitRail  (the section's frame) - the rail round the pit (every "RM pit rail (bars)" group): cream top and bottom
                 rails and balusters along the graybox rails, a striped post with a gold ball at every second bar.
  RM_Z1_Meat     (a lump's own frame: origin = the graybox ball's middle, 0.3 m above the ground; the bone along +x) -
                 hung on every "RM meat <k>", turned up its line by RoyalMenagerieDressing.Z1.cs.
Colliders, the lumps' path and timing stay the builder's.
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bmesh, bpy                       # noqa: E402
from mathutils import Matrix, Vector    # noqa: E402
import rm_kit as k                      # noqa: E402
import rm_t0_winch as w                 # noqa: E402  (shape helpers: _obj, _ball, _ring, _rod, _twisted_coil ...)

STRIPE_TURN = .6          # metres of the stripes tile round one turn of a post (two bands; seamless)


def _blender_ends(n):
    """A graybox box's two end points along its long horizontal axis (Unity local x or z), at its middle height, in Blender."""
    m = k.blender_matrix(n)
    c = m.to_translation()
    xaxis = m.to_3x3() @ Vector((1, 0, 0))      # Unity local x -> Blender x column
    zaxis = m.to_3x3() @ Vector((0, 1, 0))      # Unity local z -> Blender y column
    ax = zaxis if zaxis.length >= xaxis.length else xaxis
    return c - ax * .5, c + ax * .5


def _by_parent(name):
    """Graybox nodes of that name grouped by their parent, in build order."""
    groups = {}
    for i, n in enumerate(k.dump()["nodes"]):
        if n["name"] == name:
            groups.setdefault(n["parent"], []).append(n)
    return list(groups.values())


def _striped_uvs(ob):
    """Round UVs on a turned post (axis Blender z through the object's origin): around = STRIPE_TURN m a turn, up = m."""
    me = ob.data
    if not me.uv_layers:
        me.uv_layers.new(name="UVMap")
    uv = me.uv_layers[0].data
    for p in me.polygons:
        cx = sum(me.vertices[v].co.x for v in p.vertices) / len(p.vertices)
        cy = sum(me.vertices[v].co.y for v in p.vertices) / len(p.vertices)
        mid = math.atan2(cy, cx)
        for li in p.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            a = math.atan2(co.y, co.x)
            a += round((mid - a) / (2 * math.pi)) * 2 * math.pi     # no wrap inside a face
            uv[li].uv = (a / (2 * math.pi) * STRIPE_TURN, co.z)


def candy_post(col, at, height, r=.11, base_r=.17, ball_r=.12, name="RM candy post"):
    """A candy-striped post on a cream base with a gold collar and ball (sheet A03): its foot at `at` (Blender)."""
    parts = []
    base = [(0, 0), (base_r, 0), (base_r, .07), (base_r - .02, .1), (r + .03, .13), (0, .13)]
    parts.append(w._obj(name + " base", k.lathe(base, 24), col, ("marble",), at))
    shaft = k.lathe([(0, .12), (r, .12), (r, height - .1), (0, height - .1)], 24, smooth=True)
    ob = k.new_object(name, shaft, col, ("stripes",))
    ob.location = at
    _striped_uvs(ob)
    bpy.context.view_layer.update()
    k.surface_uvs(ob)                      # the stripes slot keeps the round UVs (KEEP_UVS)
    parts.append(ob)
    collar = [(0, 0), (r + .035, 0), (r + .045, .03), (r + .035, .06), (r * .7, .08), (0, .08)]
    parts.append(w._obj(name + " collar", k.lathe(collar, 24), col, ("gold",), Vector(at) + Vector((0, 0, height - .11))))
    parts.append(w._ball(name + " ball", col, "gold", Vector(at) + Vector((0, 0, height - .03 + ball_r)), ball_r, 20))
    return parts


def _tube(name, col, slot, pts, r, sides=6, uv_scale=1.0, taper=None):
    """A round tube through the points (Blender), UVs along it in metres (u) and round it (v). `taper(t)` scales the
    radius along it (t 0 -> 1)."""
    bm = bmesh.new()
    rings, along = [], 0.0
    for i, p in enumerate(pts):
        d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        side = d.cross(Vector((0, 0, 1)))
        side = side.normalized() if side.length > 1e-6 else Vector((1, 0, 0))
        up = side.cross(d).normalized()
        if i > 0:
            along += (p - pts[i - 1]).length
        ri = r * (taper(i / (len(pts) - 1)) if taper else 1.0)
        rings.append(([bm.verts.new(p + (side * math.cos(2 * math.pi * j / sides) + up * math.sin(2 * math.pi * j / sides)) * ri)
                       for j in range(sides)], along))
    uv = bm.loops.layers.uv.new("UVMap")
    for i in range(len(rings) - 1):
        (r0, a0), (r1, a1) = rings[i], rings[i + 1]
        for j in range(sides):
            j1 = (j + 1) % sides
            f = bm.faces.new((r0[j], r1[j], r1[j1], r0[j1]))
            f.smooth = True
            for loop, (u, v) in zip(f.loops, ((a0, j), (a1, j), (a1, j + 1), (a0, j + 1))):
                loop[uv].uv = (u * uv_scale, v / sides * 2 * math.pi * r)
    ob = k.new_object(name, bm, col, (slot,))
    return ob


def lines(col):
    """Per meat line: the rope and its sandy groove along the graybox pieces, the striped post by the rail."""
    nodes = k.dump()["nodes"]
    parts, rope, groove = [], [], []
    for n in nodes:
        if n["name"] == "RM meat line's rope":
            rope.append(n)
        elif n["name"] == "RM meat line's groove":
            groove.append(n)
        elif n["name"] == "RM meat line's post":
            if rope:
                parts += _line(col, rope, groove, len(parts))
            rope, groove = [], []
            m = k.blender_matrix(n)
            foot = m.to_translation() - Vector((0, 0, .6))
            parts += candy_post(col, foot, 1.25, name="RM line post")
            # the rope coiled three times round the post, half way up (sheet A03); as thick as the rope that comes up to it
            # (12-27: .045 before)
            for i in range(3):
                parts.append(w._twisted_coil("RM line post rope", col, .17, 0, .06, twists=5, seg=40, sides=6))
                ob = parts[-1]
                ob.rotation_euler = (math.radians(90), 0, 0)    # the coil turns round Blender z
                ob.location = foot + Vector((0, 0, .47 + i * .115))
    return parts


def _line(col, rope, groove, salt):
    """One line's rope and groove: through the pieces' ends, from the winch end down to the post."""
    pts = []
    for n in rope:
        a, b = _blender_ends(n)
        if not pts:
            pts.append(a)
        else:
            pts[-1] = (pts[-1] + a) * .5
        pts.append(b)
    # the rope lies in the groove: its middle 3 cm over the ground (the graybox strip's middle) - drop it a little in
    pts = [p - Vector((0, 0, .005)) for p in pts]
    # 12-21 (the user: "호랑이 구간에 줄이 고기랑 매달려 있지 않고 바닥에 줄이 따로 놀아 상호작용 시켜"): the rope is no
    # longer part of this model - Unity lays it along the groove every frame, rising to the lump's bone where it is tied
    # and running with it (RoyalMenagerieDressing.Z1Rope.cs). Only the groove stays here.
    out = []
    # the groove: a sandy ribbon a little wider than the graybox's, its edges sloping down into the grass
    g = []
    for n in groove:
        a, b = _blender_ends(n)
        if not g:
            g.append(a)
        else:
            g[-1] = (g[-1] + a) * .5
        g.append(b)
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    rows = []
    for i, p in enumerate(g):
        d = (g[min(i + 1, len(g) - 1)] - g[max(i - 1, 0)])
        d.z = 0
        d.normalize()
        side = d.cross(Vector((0, 0, 1)))
        rows.append([bm.verts.new(p + side * x + Vector((0, 0, z))) for x, z in ((-.26, -.03), (-.17, .004), (.17, .004), (.26, -.03))])
    along = 0.0
    for i in range(len(rows) - 1):
        step = (g[i + 1] - g[i]).length
        for j in range(3):
            f = bm.faces.new((rows[i][j], rows[i][j + 1], rows[i + 1][j + 1], rows[i + 1][j]))
            f.smooth = True
            xs = (-.26, -.17, .17, .26)
            for loop, (u, v) in zip(f.loops, ((xs[j], along), (xs[j + 1], along), (xs[j + 1], along + step), (xs[j], along + step))):
                loop[uv].uv = (u, v)
        along += step
    bm.normal_update()
    out.append(k.new_object("RM meat groove", bm, col, ("sand",)))
    return out


def pit_rail(col, prefix="RM pit rail"):
    """The rail round the pit along every graybox rail: cream rails and balusters, a striped post every second bar.
    `prefix` names the graybox BarsLine/BarsRing (zone 2's paddock fence is the same rail)."""
    parts = []
    for rails in _by_parent(prefix + " rail"):
        for n in rails:
            a, b = _blender_ends(n)                      # the top rail's ends, 1.2 m over the ground
            if (b - a).length < .3:
                continue
            for z in (0, -.95):
                parts.append(w._beam(prefix + " rail", col, "marble", a + Vector((0, 0, z - .05)), b + Vector((0, 0, z - .05)), .11, .025))
            count = max(1, int((b - a).length / .27))
            for i in range(count):
                t = (i + .5) / count
                p = a.lerp(b, t)
                parts.append(w._rod(prefix + " baluster", col, "marble", p + Vector((0, 0, -.95)), p + Vector((0, 0, -.05)), .038, 8))
    for bars in _by_parent(prefix + " bar"):
        for i, n in enumerate(bars):
            if i % 2 and i != len(bars) - 1:
                continue
            m = k.blender_matrix(n)
            foot = m.to_translation() - Vector((0, 0, .6))
            parts += candy_post(col, foot, 1.32, r=.1, base_r=.16, ball_r=.105, name=prefix + " post")
    return parts


MEAT_LEN, MEAT_RAD = 1.2, .92         # the sheet's ham is longer than it is wide: 0.68 m long, 0.59 m across
MEAT_PROF = [(r * MEAT_RAD, x * MEAT_LEN) for r, x in (
    (0, -.3), (.235, -.3), (.275, -.285), (.305, -.24), (.32, -.15), (.318, -.04), (.298, .07), (.255, .16),
    (.19, .225), (.12, .255), (.07, .265), (0, .27))]                   # (radius, along +x), the ham's side
MEAT_SQ = .9                                                            # a little flatter than round
FACE_X = -.3 * MEAT_LEN                                                 # the cut face


def _meat_r(x):
    """The ham's radius at x (before the flattening)."""
    pr = MEAT_PROF
    for (r0, x0), (r1, x1) in zip(pr, pr[1:]):
        if x0 <= x <= x1 and x1 > x0:
            return r0 + (r1 - r0) * (x - x0) / (x1 - x0)
    return 0.0


MEAT_SEAMS = ((8, 12, .14), (72, -10, .1), (130, 14, .17), (200, -12, .06), (285, 10, .11))   # (start angle, wander, end x) of the fat seams


def _seam_th(seam, x):
    """A side fat seam's angle at x (None past its end)."""
    th0, drift, x1 = seam
    x0, x1 = FACE_X + .02, x1 * MEAT_LEN          # starts under the cut face's fat rim
    t = (x - x0) / (x1 - x0)
    return None if t > 1.05 else th0 + drift * math.sin(max(t, 0) * math.pi)


def _bulge_muscles(bm):
    """Swell the ham's side between the fat seams (the muscles), a little sunk along them; not at the cut face's edge."""
    x0, x1 = FACE_X, MEAT_PROF[-1][1]
    for v in bm.verts:
        x, y, z = v.co
        r = math.hypot(y, z)
        if r < 1e-4:
            continue
        th = math.degrees(math.atan2(-y, z))
        d = 60.0
        for seam in MEAT_SEAMS:
            a = _seam_th(seam, x)
            if a is not None:
                d = min(d, abs((th - a + 180) % 360 - 180))
        g = (min(d, 30) / 30) ** .6 - .35
        wx = math.sin(math.pi * min(1, max(0, (x - x0) / (x1 - x0) * 1.15))) ** .6
        f = 1 + .09 * g * wx
        v.co.y, v.co.z = y * f, z * f


def _on_meat(x, th, lift=0.0):
    """A point on the ham's side at x, `th` degrees round from the top (+ toward -y), `lift` m off the skin."""
    r = _meat_r(x) + lift
    t = math.radians(th)
    return Vector((x, -r * math.sin(t), r * math.cos(t) * MEAT_SQ))


def _lobe_cells(seeds, radius, gap, n=40):
    """The cut face parted into lobes: each seed's cell (nearer to it than to any other seed, inside the face circle),
    shrunk by half the fat seam - outlines in (y, z), corners rounded."""
    cells = []
    for i, si in enumerate(seeds):
        si = Vector(si)
        rs = []
        for a in range(n):
            u = Vector((math.cos(2 * math.pi * a / n), math.sin(2 * math.pi * a / n)))
            b = u.dot(si)
            t = -b + math.sqrt(b * b - si.length_squared + radius * radius)     # to the face's edge
            for j, sj in enumerate(seeds):
                if j == i:
                    continue
                d = Vector(sj) - si
                c = u.dot(d) / d.length
                if c > 1e-4:
                    t = min(t, (d.length * .5 - gap * .5) / c)
            rs.append(t)
        for _ in range(2):                                                      # round the corners a little
            rs = [(rs[a - 1] + 2 * rs[a] + rs[(a + 1) % n]) / 4 for a in range(n)]
        cells.append([si + Vector((math.cos(2 * math.pi * a / n), math.sin(2 * math.pi * a / n))) * rs[a] for a in range(n)])
    return cells


def _lobe(col, outline, x_face, height):
    """A soft red cushion on the cut face over one cell: rings shrinking toward the middle, domed out along -x."""
    bm = bmesh.new()
    mid = sum(outline, Vector((0, 0))) / len(outline)
    rings = []
    for f, h in ((1.0, 0.0), (.92, .45), (.72, .8), (.4, .97)):
        rings.append([bm.verts.new((x_face - height * h, (mid + (p - mid) * f).x, (mid + (p - mid) * f).y * MEAT_SQ))
                      for p in outline])
    top = bm.verts.new((x_face - height, mid.x, mid.y * MEAT_SQ))
    n = len(outline)
    for r0, r1 in zip(rings, rings[1:]):
        for a in range(n):
            bm.faces.new((r0[a], r0[(a + 1) % n], r1[(a + 1) % n], r1[a]))
    for a in range(n):
        bm.faces.new((rings[-1][a], rings[-1][(a + 1) % n], top))
    for f in bm.faces:
        f.smooth = True
    bm.normal_update()
    if sum(f.normal.x for f in bm.faces) > 0:                                 # face out of the ham (-x)
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
    return w._obj("RM meat lobe", bm, col, ("meat",))


def _meat_body_uvs(ob):
    """The grain along the ham: u = metres along x, v = metres round (no wrap inside a face)."""
    me = ob.data
    uv = me.uv_layers[0].data
    for p in me.polygons:
        cy = sum(me.vertices[v].co.y for v in p.vertices) / len(p.vertices)
        cz = sum(me.vertices[v].co.z for v in p.vertices) / len(p.vertices)
        mid = math.atan2(cy, cz)
        for li in p.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            a = math.atan2(co.y, co.z)
            a += round((mid - a) / (2 * math.pi)) * 2 * math.pi
            uv[li].uv = (co.x, a * .29)


def _meat_lobe_uvs(ob, turn):
    """A cut-face lobe: flat UVs on the face, turned `turn` degrees, so each lobe's grain runs its own way (sheet A03)."""
    me = ob.data
    uv = me.uv_layers[0].data
    c, s_ = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    for p in me.polygons:
        for li in p.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            uv[li].uv = (co.y * c - co.z * s_, co.y * s_ + co.z * c)


def _laid_rope(name, col, pts, r, lay=.1, sides=6, closed=False, strands=3):
    """Laid rope along any path (Blender points, about a centimetre apart): `strands` strands twisted round its centre
    line, one full twist every `lay` m - the winch coil's rope (rm_t0_winch._twisted_coil) on a free path; frames carried
    along the path so the strands do not flip."""
    pts = [Vector(q) for q in pts]
    n = len(pts)
    tan = []
    for i in range(n):
        a = pts[(i - 1) % n] if closed or i > 0 else pts[i]
        b = pts[(i + 1) % n] if closed or i < n - 1 else pts[i]
        tan.append((b - a).normalized())
    ref = Vector((0, 0, 1)) if abs(tan[0].z) < .9 else Vector((1, 0, 0))
    nor = [(ref - tan[0] * ref.dot(tan[0])).normalized()]
    for i in range(1, n):
        v = nor[-1] - tan[i] * nor[-1].dot(tan[i])
        nor.append(v.normalized())
    along = [0.0]
    for i in range(1, n):
        along.append(along[-1] + (pts[i] - pts[i - 1]).length)
    off, sr = r * .48, r * .58
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    for k_ in range(strands):
        rings = []
        for i in range(n):
            b = tan[i].cross(nor[i])
            ph = 2 * math.pi * along[i] / lay + 2 * math.pi * k_ / strands
            c = pts[i] + (nor[i] * math.cos(ph) + b * math.sin(ph)) * off
            rings.append([bm.verts.new(c + (nor[i] * math.cos(2 * math.pi * j / sides) + b * math.sin(2 * math.pi * j / sides)) * sr)
                          for j in range(sides)])
        for i in range(n if closed else n - 1):
            r0, r1 = rings[i], rings[(i + 1) % n]
            for j in range(sides):
                f = bm.faces.new((r0[j], r0[(j + 1) % sides], r1[(j + 1) % sides], r1[j]))
                f.smooth = True
                a0, a1 = along[i] * .25, (along[i] + (pts[(i + 1) % n] - pts[i]).length) * .25
                for loop, (u, v) in zip(f.loops, ((a0, j), (a0, j + 1), (a1, j + 1), (a1, j))):
                    loop[uvl].uv = (u, v / sides * .06)
    bm.normal_update()
    ob = k.new_object(name, bm, col, ("rope",))
    return ob


def _on_ham_frame(x, th, around, up):
    """A point near the ham's side: at x, `around` m round the side from angle `th` (degrees from the top toward -y),
    `up` m off the rope ring's centre line (the ring sits a rope's half thickness off the skin) - flattened like the ham."""
    rr = _meat_r(x) + RING_UP
    t = math.radians(th) + around / rr
    q = Vector((x, -(rr + up) * math.sin(t), (rr + up) * math.cos(t)))
    q.z *= MEAT_SQ
    return q


# 12-27, the user: "고기 달린 줄이 ... 좀 더 두껍고 고기 줄 같은 느낌으로": the ropes on the meat half as thick again (.024, the
# lashing .02, the ends .022 before), to go with the 13 cm rope they hang on.
RING_R, RING_UP = .035, .032


def _overhand(rx, th, s=.041, sz=.060, seg=140):
    """An overhand knot tied in the ring rope on the ham's shoulder: the open trefoil (sin t + 2 sin 2t, cos t - 2 cos 2t,
    -sin 3t) laid round the ham (its first axis round the side, its second along the ham), its three crossings lifted
    over and under each other, its two ends running down into the ring on either side."""
    pts = []
    d = .32
    for i in range(seg + 1):
        t = d + (2 * math.pi - 2 * d) * i / seg
        cx = math.sin(t) + 2 * math.sin(2 * t)
        cy = math.cos(t) - 2 * math.cos(2 * t) + 1
        cz = -math.sin(3 * t)
        pts.append(_on_ham_frame(rx + s * cy * .85, th, s * cx, sz * cz + .012))
    # the ends: down into the ring, along it
    a0, a1 = s * (math.sin(d) + 2 * math.sin(2 * d)), -s * (math.sin(d) + 2 * math.sin(2 * d))
    head = [_on_ham_frame(rx, th, a0 + .035 * (4 - i), 0) for i in range(4)]
    tail = [_on_ham_frame(rx, th, a1 - .035 * (i + 1), 0) for i in range(4)]
    return head + pts + tail


def meat(col):
    """A meat lump (sheet A03): a plump red ham whose flat cut face is cream fat with five red lobes standing out of it,
    cream fat seams running back along its side between the muscles, a fat bone out the back, a rope tied round it with
    a knot and a loop on top and two loose ends hanging down. Origin = the graybox ball's middle (0.3 m up); the bone
    along +x."""
    parts = []
    prof = [MEAT_PROF[0]]                                     # more rings along it, for the muscles' swell
    for (r0, a0), (r1, a1) in zip(MEAT_PROF, MEAT_PROF[1:]):
        prof += [(r0 + (r1 - r0) * t, a0 + (a1 - a0) * t) for t in (.5, 1.0)]
    body = k.lathe(prof, 48)
    bmesh.ops.rotate(body, verts=body.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, "Y"))
    _bulge_muscles(body)
    bmesh.ops.scale(body, vec=(1, 1, MEAT_SQ), verts=body.verts)
    parts.append(w._obj("RM meat", body, col, ("meat",)))
    _meat_body_uvs(parts[-1])
    # the cut face: a cream fat disc with a rounded rim, the lobes standing out of it
    disc = k.lathe([(r * MEAT_RAD, d) for r, d in ((0, 0), (.25, 0), (.275, .012), (.286, .034), (.282, .058), (.268, .072),
                                                   (0, .072))], 40)      # a thick cream rim wrapping the edge
    bmesh.ops.rotate(disc, verts=disc.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(-90), 3, "Y"))
    bmesh.ops.scale(disc, vec=(1, 1, MEAT_SQ), verts=disc.verts)
    parts.append(w._obj("RM meat fat face", disc, col, ("marble",), (FACE_X + .046, 0, 0)))
    face_x = FACE_X + .046 - .072
    seeds = [(-.12, .09), (.09, .13), (.14, -.06), (-.1, -.12), (.03, -.03)]
    for i, outline in enumerate(_lobe_cells([(y * MEAT_RAD, z * MEAT_RAD) for y, z in seeds], .238 * MEAT_RAD, .022)):
        parts.append(_lobe(col, outline, face_x + .002, .024))
        _meat_lobe_uvs(parts[-1], (-35, 50, 10, 120, 75)[i % 5])
    # fat seams back along the side between the muscles, wandering a little, sunk half into the skin
    for seam in MEAT_SEAMS:
        pts = []
        for i in range(9):
            t = i / 8
            x = FACE_X + .02 + (seam[2] * MEAT_LEN - FACE_X - .02) * t
            pts.append(_on_meat(x, _seam_th(seam, x), -.004))
        parts.append(_tube("RM meat fat seam", col, "marble", pts, .024, 6, taper=lambda t: max(.08, 1 - t ** 1.6)))
    # the bone: a fat shaft, a double knuckle
    parts.append(w._rod("RM meat bone", col, "marble", (.25, 0, .03), (.6, 0, .08), .082, 16))
    for dy in (-.072, .072):
        parts.append(w._ball("RM meat bone knuckle", col, "marble", (.64, dy, .085), .1, 16))
    # the rope: one turn hugging the ham, a knot on top, a loop standing up, two ends hanging down the near side
    rx = .0                                                    # the ring just past the ham's middle (sheet A03)
    rr = _meat_r(rx) + RING_UP
    ob = w._twisted_coil("RM meat rope", col, rr, 0, RING_R, twists=14, seg=150, sides=6)
    ob.rotation_euler = (0, 0, math.radians(90))
    ob.location = (rx, 0, 0)
    ob.scale = (1, 1, MEAT_SQ)
    parts.append(ob)
    # the tow rope's lashing (12-21): two tight turns (three thinner ones before 12-27) round the bone's shaft where the line from the winch is tied
    # (Unity's rope comes up to the turns' underside: RoyalMenagerieDressing.Z1Rope.cs TieWinch)
    for x in (.388, .444):
        ob = w._twisted_coil("RM meat lashing", col, .106, 0, .028, twists=7, seg=48, sides=6)
        ob.rotation_euler = (0, 0, math.radians(90))          # round the bone (x)
        ob.location = (x, 0, .03 + .05 * (x - .25) / .35)
        parts.append(ob)
    th_k = 58                                                   # the knot on the near shoulder
    parts.append(_laid_rope("RM meat knot", col, _overhand(rx, th_k), RING_R * .96, lay=.14))
    # the two loose ends out of the knot, hanging down the near side, frayed tufts
    for dx, th1, a0 in ((-.1, 128, -.012), (.06, 114, .012)):
        pts = []
        for i in range(25):
            t = i / 24
            pts.append(_on_ham_frame(rx + .03 + dx * t, th_k + (th1 - th_k) * t, a0 * (1 - t), .026 * (1 - t) ** 2 + .003))
        parts.append(_laid_rope("RM meat rope end", col, pts, .031, lay=.13))
        tip = pts[-1] + (pts[-1] - pts[-2]).normalized() * .02
        parts.append(w._ball("RM meat rope tuft", col, "rope", tip, .042, 10))
    return parts


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cols = {}
    for key in ("lines", "rail", "meat"):
        cols[key] = bpy.data.collections.new("RM z1 " + key)
        bpy.context.scene.collection.children.link(cols[key])
    lines(cols["lines"])
    pit_rail(cols["rail"])
    meat(cols["meat"])
    bpy.context.view_layer.update()
    for key, c in cols.items():                  # one renderer a model (its slots become submeshes)
        k.join([o for o in c.all_objects if o.type == "MESH"], "RM z1 " + key)
    for key, c in cols.items():
        print("RM_Z1 tris", key, k.tris(c.all_objects), "objects", len(c.all_objects))
    return cols


def stills(cols):
    k.preview_materials()
    out = os.path.join(HERE, "stills", "z1")
    os.makedirs(out, exist_ok=True)
    sheet = k.sheet("A03")
    jobs = (
        ("post", (290, 370, 370, 625), "lines", None, 1),
        ("meat", (940, 440, 1200, 610), "meat", None, 0),
        ("rail", (1215, 405, 1520, 615), "rail", None, 0),
    )
    for name, box, key, _, _ in jobs:
        sc, cam = k.still_setup(900, 760, lens=60)
        k.neutral_light(sc)
        for c in bpy.data.collections:
            c.hide_render = c.name != "RM z1 " + key
        if key == "meat":
            k.aim(cam, (.08, 0, 0), -40, 24, 2.1)
        elif key == "lines":
            post = k.blender_matrix(k.node("RM meat line's post", 0)).to_translation()
            k.aim(cam, post + Vector((0, 0, .1)), 20, 6, 4.2)
            name = "post"
        else:
            bars = max(_by_parent("RM pit rail bar"), key=len)
            p0 = k.blender_matrix(bars[2]).to_translation()
            d = (k.blender_matrix(bars[4]).to_translation() - p0)
            mid = p0 + d * .5
            yaw = math.degrees(math.atan2(d.x, -d.y)) - 90
            cam_dir = Vector((d.y, -d.x, 0)).normalized()
            cam.location = mid + cam_dir * 4.2 - Vector((0, 0, .1))
            cam.rotation_euler = (mid - cam.location).to_track_quat("-Z", "Y").to_euler()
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
    for key, model in (("lines", "RM_Z1_Lines"), ("rail", "RM_Z1_PitRail"), ("meat", "RM_Z1_Meat")):
        print("RM_EXPORT", k.export(cols[key].name, model, "Z1", None, lod=False))


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    cols = build()
    if "stills" in args:
        stills(cols)
    if "export" in args:
        export(cols)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "rm_z1_tigers.blend"))

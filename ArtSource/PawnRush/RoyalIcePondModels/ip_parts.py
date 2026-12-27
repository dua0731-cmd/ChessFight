"""Shared parts of the royal ice pond (R1120 step 6, 2026-12-21): moved out of ip_entry.py, the trial piece the user
confirmed ("확정", "앞으로 벽은 이벽으로 진행"), so every zone's script builds the same snow, piers and copings.

    import ip_parts as p          # after sys.path.insert(0, HERE); p.DEFAULT = "<your collection>"

- world_uvs(ob, z0): metre UVs (tops xy, sides along the face, v from z0)
- box(...): a bevelled box of one slot
- snow(name, p0, p1, width, zb, height, seed, droop, over, taper): the confirmed snow cap - rows of soft pillows
  0.45 - 0.85 m that bulge out over the ledge's edges and curl under (the user 12-21: "눈이 지금 눈처럼 안보여" ->
  this). snow_along(...) the same along any path (the arch's ring). drips(...) small lumps over an edge.
- drift(name, runs, reach, height, seed): (12-21, the user: "전체적인 눈 배치랑 눈 그래픽을 업그래이드 시켜 봐 사진같이
  어색한 부분이 많아" over the ramp's snow tubes) snow blown against walls' feet - a rounded shoulder on the wall, a tail
  feathered into the floor, broken into drifts with bare gaps, piled up into corners. patch(name, spots, zb, seed): low
  irregular patches on a floor (corners, piers' feet). Both sink their edges under the floor, which cuts them where the
  noise puts it.
- outward(bm): every face of a closed body outward (recalc_face_normals alone turned about half the cushions inside out);
  outward_islands(bm) the same piece by piece for a mesh of many closed pieces
- ball(...): the gold ball on its turned foot
- span_blocks / coping: bands of whole stones (cap, base, impost) and long coping slabs
- pier(...): the gold-ball pier - interlocked tiled stones (ip_walls.tiled_pier), bands, cap, snow mound, ball

Walls themselves: ip_walls.tiled_face / tiled_pier (this map's wall standard, PLAN.md step 5). Only the base zone (Z1)
edits this file; other zones ask it for changes.
"""
import math, random

import ip_kit as k
import ip_walls as w
import bpy, bmesh
from mathutils import Vector, noise

DEFAULT = "ip parts"            # the collection used when a call passes no col


def collection(name):
    c = bpy.data.collections.get(name) or bpy.data.collections.new(name)
    if c.name not in bpy.context.scene.collection.children:
        bpy.context.scene.collection.children.link(c)
    return c


def world_uvs(ob, z0=0.0):
    """Metre UVs from the world: tops (u, v) = (x, y); sides run along the face with v = height - z0, so the stone tile's
    course joints (every 0.75 m from v 0) fall on z0 + 0.75 n."""
    me = ob.data
    while me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name="UVMap")
    uv = me.uv_layers[0].data
    for p in me.polygons:
        n = p.normal
        for li in p.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            if abs(n.z) > .7:
                u, v = co.x, co.y
            elif abs(n.x) >= abs(n.y):
                u, v = co.y * (1 if n.x > 0 else -1), co.z - z0
            else:
                u, v = co.x * (-1 if n.y > 0 else 1), co.z - z0
            uv[li].uv = (u, v)


def box(name, x0, x1, y0, y1, z0, z1, slot="stone", bev=.03, seg=2, uv0=0.0, col=None):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((x0 if v.co.x < 0 else x1, y0 if v.co.y < 0 else y1, z0 if v.co.z < 0 else z1))
    ob = k.new_object(name, bm, col or collection(DEFAULT), slots=(slot,))
    world_uvs(ob, uv0)
    if bev:
        k.bevel(ob, bev, seg)
    return ob


def signed_volume(faces):
    """Six times the signed volume of a closed body, about its own centre and in double precision (Python floats):
    mathutils vectors are single floats, and summed about the world's origin 60 - 100 m away a 3 - 10 cm bolt's volume
    drowned in the rounding and took any sign (Z3 found it 12-21: outward_islands turned rail irons the wrong way)."""
    pts = [(v.co.x, v.co.y, v.co.z) for f in faces for v in f.verts]
    n = max(1, len(pts))
    cx, cy, cz = sum(q[0] for q in pts) / n, sum(q[1] for q in pts) / n, sum(q[2] for q in pts) / n
    vol = 0.0
    for f in faces:
        vs = [(v.co.x - cx, v.co.y - cy, v.co.z - cz) for v in f.verts]
        a = vs[0]
        for b, c in zip(vs[1:-1], vs[2:]):
            vol += (a[0] * (b[1] * c[2] - b[2] * c[1]) + a[1] * (b[2] * c[0] - b[0] * c[2])
                    + a[2] * (b[0] * c[1] - b[1] * c[0]))
    return vol


def outward(bm):
    """Every face of a closed body outward. recalc_face_normals alone turned about half the snow cushions inside out
    (12-21, found after the user's "사진같이 어색한 부분이 많아": long low bodies with pinched ends - the piers' mounds read
    as glass domes, the drifts as hollow tubes, the far inside faces showing through the culled near ones). After it,
    the signed volume decides (signed_volume: about the body's centre, in double precision): negative is inside out."""
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    vol = signed_volume(bm.faces)
    if vol < 0.0:
        bmesh.ops.reverse_faces(bm, faces=list(bm.faces))
    return vol


def outward_islands(bm):
    """outward() for a mesh of many closed pieces (a kit's boxes, lathed rings, bolts): each connected piece on its own,
    by its own signed volume; open pieces keep what recalc_face_normals gave them. Returns the pieces turned. (12-21: the
    pond's FBXs had 1 - 70 inside-out pieces in many objects - windmill, rails, carts, the market's stalls.)"""
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.faces.index_update()
    seen, turned = set(), 0
    for f in bm.faces:
        if f.index in seen:
            continue
        stack, isl = [f], []
        seen.add(f.index)
        while stack:
            g = stack.pop()
            isl.append(g)
            for e in g.edges:
                for h in e.link_faces:
                    if h.index not in seen:
                        seen.add(h.index)
                        stack.append(h)
        if not all(len(e.link_faces) == 2 for g in isl for e in g.edges):
            continue
        if signed_volume(isl) < 0.0:
            bmesh.ops.reverse_faces(bm, faces=isl)
            turned += 1
    return turned


def _up(bm):
    """An open sheet lying on a floor: every face up (the rows' order can wind them down)."""
    bm.normal_update()
    for f in bm.faces:
        if f.normal.z < 0.0:
            f.normal_flip()
    bm.normal_update()


def _cap(name, cs, ups, sides, along, width, height, seed, droop, over, ends, col, flush=False):
    """(12-21, the user: "눈이 지금 눈처럼 안보여") A snow cushion along a path: cs the ledge's middle line (3D), ups / sides
    the cap's up and across there, along the metres walked, ends the taper 0..1. The sheet's caps are rows of soft
    round pillows (0.45 - 0.85 m) that bulge out over the edges and curl under: the cross-section is a squashed round
    (superellipse) from the top over the shoulder to a lip 125 degrees round, under the ledge's edge; the height, the
    overhang and the droop swell and shrink pillow by pillow, with broad and fine lumps on top. The underside is tucked
    in within the ledge (a wide flat bottom read as a grey shelf from below).
    `flush` (12-21, the user: "실제로 벽이위에 눈이 있는데 눈이 이렇게 두껍지도 않은데 지탱하는게 말이 안되잖아 벽이랑 눈 라인을
    맞춰"): no overhang and no curl - the cap's sides stand on the ledge's own edges, 1.6 cm in (clear of the stone's face),
    straight down from the shoulder; `over` and `droop` are not used."""
    rng = random.Random(seed)
    # (12-21, "사진같이 어색한 부분이 많아") the pillows' swell: the confirmed 0.28 on caps up to 0.2 m high, down to 0.14 on
    # 0.45 m ones, whose pillows grow to 0.75 - 1.35 m (the gate arch's ring was a row of marshmallows)
    tall = max(0.0, min(1.0, (height - .2) / .25))
    amp = .28 - .14 * tall
    marks = [-rng.uniform(0.0, .4)]
    while marks[-1] < along[-1] + 1.0:
        marks.append(marks[-1] + rng.uniform(.45 + .3 * tall, .85 + .5 * tall))

    def pillow(d):
        for a, b in zip(marks, marks[1:]):
            if a <= d < b:
                return math.sin(math.pi * (d - a) / (b - a)) ** .5
        return 1.0
    nt = 13
    W = width * .5
    bm = bmesh.new()
    top, bot = [], []
    for c, u, sd, d, e in zip(cs, ups, sides, along, ends):
        c, u, sd = Vector(c), Vector(u), Vector(sd)
        b = pillow(d)
        lump = noise.noise(c * 1.3 + Vector((0, 0, seed)))
        H = height * (1 - amp + amp * b) * (1 + .22 * lump) * e
        D = droop * ((1 - 1.6 * amp) + 2.15 * amp * b) * e
        row = []
        for jj in range(nt):
            t = -1 + 2 * jj / (nt - 1)
            sgn = 1 if t >= 0 else -1
            phi = abs(t) * math.radians(90 if flush else 125)
            O = over * ((1 - 1.6 * amp) + 2.3 * amp * b) * (1 + .35 * noise.noise(c * .9 + sd * sgn * 3 + Vector((seed, 0, 5)))) * e
            A = W + max(0.0, O)
            zc, bu, bd = H * .35, H * .65, H * .35 + D
            if flush:
                A, zc, bu = W - .016, H * .3, H * .7
            x = A * math.sin(phi) ** .75 * sgn
            z = zc + (bu if phi <= math.pi / 2 else bd) * math.cos(phi)
            q = c + sd * x + u * z
            z += .025 * e * noise.noise(q * 6.0 + Vector((seed, 7, 0)))
            row.append(bm.verts.new(c + sd * x + u * z))
        top.append(row)
        Wb = W - .016 if flush else W - .01
        bot.append((bm.verts.new(c - sd * Wb - u * .02), bm.verts.new(c + sd * Wb - u * .02)))
    n = len(top)
    for i in range(n - 1):
        for jj in range(nt - 1):
            bm.faces.new((top[i][jj], top[i + 1][jj], top[i + 1][jj + 1], top[i][jj + 1]))
        bm.faces.new((bot[i][0], bot[i][1], bot[i + 1][1], bot[i + 1][0]))
        bm.faces.new((top[i][0], bot[i][0], bot[i + 1][0], top[i + 1][0]))
        bm.faces.new((top[i][-1], top[i + 1][-1], bot[i + 1][1], bot[i][1]))
    bm.faces.new(list(top[0]) + [bot[0][1], bot[0][0]])
    bm.faces.new([bot[-1][0], bot[-1][1]] + list(reversed(top[-1])))
    outward(bm)
    ob = k.new_object(name, bm, col or collection(DEFAULT), slots=("snow",))
    ob.data.shade_smooth()
    world_uvs(ob)
    return ob


def snow(name, p0, p1, width, zb, height, seed, droop=.05, over=.05, taper=(True, True), step=.13, col=None, flush=False):
    """A snow cushion along p0 -> p1 (Blender xy), `width` across (the ledge it lies on), on zb (_cap); the ends rounded
    off over 0.3 m where `taper` says (an end against a pier stays full)."""
    p0, p1 = Vector(p0), Vector(p1)
    dv = p1 - p0
    length = dv.length
    dv.normalize()
    side = Vector((-dv.y, dv.x, 0.0))
    ns = max(2, int(length / step) + 1)
    cs, along, ends = [], [], []
    for i in range(ns):
        d = length * i / (ns - 1)
        e = 1.0
        if taper[0]:
            e = min(e, d / .3)
        if taper[1]:
            e = min(e, (length - d) / .3)
        cs.append(Vector((p0.x + dv.x * d, p0.y + dv.y * d, zb)))
        along.append(d)
        ends.append(max(0.0, e) ** .5)
    return _cap(name, cs, [Vector((0, 0, 1))] * ns, [side] * ns, along, width, height, seed, droop, over, ends, col, flush)


def snow_along(name, centres, ups, side, width, height, seed, droop=.05, over=.05, col=None, flush=False):
    """_cap along any path: centres[i] the path's points (3D), ups[i] the cap's up there, side the unit across (one
    vector, or a list: one per point, for a ring)."""
    cs = [Vector(c) for c in centres]
    along = [0.0]
    for a, b in zip(cs, cs[1:]):
        along.append(along[-1] + (b - a).length)
    n = len(cs)
    ends = [min(1.0, along[i] / .3, (along[-1] - along[i]) / .3) ** .5 for i in range(n)]
    ends = [max(.35, e) for e in ends]          # its ends sink into the piers' snow mounds
    sides = [Vector(v) for v in side] if hasattr(side[0], "__len__") else [Vector(side)] * n
    return _cap(name, cs, ups, sides, along, width, height, seed, droop, over, ends, col, flush)


def _end(x):
    """0 .. 1, a smooth step: a drift's end tapering along the wall (a round end read as a dollop of cream)."""
    x = max(0.0, min(1.0, x))
    return x * x * (3.0 - 2.0 * x)


def drift_into(bm, p0, p1, out, reach, height, seed, heap=(0.0, 0.0), pieces=True, step=.09, rows=8, sink=.015, tuck=.06):
    """Snow blown against a wall's foot into bm: p0 -> p1 the line where the wall meets the floor (3D: a sloping floor
    follows it), `out` the unit (x, y) from the wall over the floor. A run longer than 2.5 m breaks into drifts 1.8 - 4.5 m
    long with bare gaps 0.2 - 0.6 m (`pieces`; the first cut's 0.8 - 2.8 m pieces read as a row of cream dollops). Each leans on the wall at its height (its first row `tuck` inside the
    wall, behind the stones' relief) and runs out to its reach, the cross-section h (1 - s)^2 (1 + 1.2 s): a rounded
    shoulder leaning on the wall, a tail that feathers into the floor - it ends `sink` under the floor, so the floor cuts
    its edge where the noise puts it. Height and reach swell and shrink along it (two noises, 0.7 - 1.2 and 0.75 - 1.2),
    free ends taper off along the wall over 0.8 m; heap[i] >= 1 says the run's start / end is an inside corner: the drift stays full
    there and piles up by that factor (the wind's eddy), heap[i] = 0 a free end. Returns the drifts laid."""
    rng = random.Random(seed)
    p0, p1 = Vector(p0), Vector(p1)
    L = (p1 - p0).length
    if L < .2:
        return 0
    d = (p1 - p0) / L
    o = Vector((out[0], out[1], 0.0)).normalized()
    sv = Vector((seed * .37, seed * .11, 3.1))
    spans = []
    if not pieces or L < 2.5:
        spans.append((0.0, L))
    else:
        s0 = 0.0 if heap[0] > 0 else rng.uniform(0.0, .4)
        while s0 < L - .8:
            s1 = min(L, s0 + rng.uniform(1.8, 4.5))
            if L - s1 < (1.8 if heap[1] > 0 else 1.2):
                s1 = L
            spans.append((s0, s1))
            s0 = s1 + rng.uniform(.2, .6)
    for a, b in spans:
        full0 = a <= 1e-6 and heap[0] > 0
        full1 = b >= L - 1e-6 and heap[1] > 0
        n = max(3, int((b - a) / step) + 1)
        grid = []
        for i in range(n):
            t = a + (b - a) * i / (n - 1)
            c = p0 + d * t
            env = min(1.0 if full0 else _end((t - a) / .8), 1.0 if full1 else _end((b - t) / .8))
            boost = 1.0
            if full0:
                boost += (heap[0] - 1.0) * math.exp(-t / .9)
            if full1:
                boost += (heap[1] - 1.0) * math.exp(-(L - t) / .9)
            n1 = noise.noise(c * .8 + sv) * .5 + .5
            n2 = noise.noise(c * 1.7 + sv * 1.3 + Vector((0, 0, 7))) * .5 + .5
            H = height * boost * (.6 + .6 * n1) * env
            R = reach * boost ** .6 * (.75 + .45 * n2) * env ** .5
            row = []
            for j in range(rows + 1):
                f = j / rows
                x = -tuck if j == 0 else R * f
                q = c + o * x
                h = H * (1.0 - f) ** 2 * (1.0 + 1.2 * f)
                h += .012 * noise.noise(q * 5.0 + sv) * (1.0 - f) * env
                row.append(bm.verts.new(q + Vector((0.0, 0.0, h - sink))))
            grid.append(row)
        for r0, r1 in zip(grid, grid[1:]):
            for j in range(rows):
                bm.faces.new((r0[j], r0[j + 1], r1[j + 1], r1[j]))
    return len(spans)


def drift(name, runs, reach, height, seed, col=None, **kw):
    """drift_into for several walls' feet in one object: runs = [(p0, p1, out, heap), ...]."""
    bm = bmesh.new()
    for i, (p0, p1, out, heap) in enumerate(runs):
        drift_into(bm, p0, p1, out, reach, height, seed * 31 + i, heap=heap, **kw)
    _up(bm)
    ob = k.new_object(name, bm, col or collection(DEFAULT), slots=("snow",))
    ob.data.shade_smooth()
    world_uvs(ob)
    return ob


def patch_into(bm, cx, cy, zb, rx, ry, height, seed, angle=0.0, sink=.012):
    """A low snow patch on a floor into bm: an ellipse rx x ry turned by angle, its outline wavering in two octaves
    (+-25 % and +-15 %: one octave read as a flat polygon), a soft dome height (1 - r^2)^1.6 whose edge sinks `sink` under
    the floor."""
    sv = Vector((seed * .71, seed * .29, 1.7))
    segs, fr = 26, (.28, .5, .68, .82, .93, 1.0)
    ca, sa = math.cos(angle), math.sin(angle)
    dirs = [Vector((math.cos(2 * math.pi * i / segs), math.sin(2 * math.pi * i / segs), 0.0)) for i in range(segs)]
    rad = [1.0 + .25 * noise.noise(u * 1.4 + sv) + .15 * noise.noise(u * 3.6 + sv * 2.1) for u in dirs]
    centre = bm.verts.new((cx, cy, zb - sink + height))
    rings = []
    for f in fr:
        ring = []
        for i in range(segs):
            th = 2 * math.pi * i / segs
            lx, ly = math.cos(th) * rx * rad[i] * f, math.sin(th) * ry * rad[i] * f
            x, y = cx + lx * ca - ly * sa, cy + lx * sa + ly * ca
            hh = height * (1.0 - f * f) ** 1.6 + .006 * noise.noise(Vector((x * 4.0, y * 4.0, 0.0)) + sv) * (1.0 - f)
            ring.append(bm.verts.new((x, y, zb - sink + hh)))
        rings.append(ring)
    for i in range(segs):
        bm.faces.new((centre, rings[0][i], rings[0][(i + 1) % segs]))
    for r0, r1 in zip(rings, rings[1:]):
        for i in range(segs):
            bm.faces.new((r0[i], r1[i], r1[(i + 1) % segs], r0[(i + 1) % segs]))


def patch(name, spots, zb, seed, col=None):
    """patch_into for many spots in one object: spots = [(x, y, rx, ry, height, angle), ...] on a floor at zb."""
    bm = bmesh.new()
    for i, (x, y, rx, ry, hh, ang) in enumerate(spots):
        patch_into(bm, x, y, zb, rx, ry, hh, seed * 53 + i, angle=ang)
    _up(bm)
    ob = k.new_object(name, bm, col or collection(DEFAULT), slots=("snow",))
    ob.data.shade_smooth()
    world_uvs(ob)
    return ob


def drips(name, p0, p1, x_edge_side, zb, seed, every=1.4, col=None):
    """Small snow lumps hanging over an edge (p0 -> p1, the edge's line; x_edge_side: the unit vector out over it)."""
    rng = random.Random(seed)
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    n = max(1, int(d.length / every))
    bm = bmesh.new()
    for i in range(n):
        s = (i + .25 + .5 * rng.random()) / n
        c = p0 + d * s
        r = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1.0)
        sx, sy, sz = .16 + .1 * rng.random(), .07 + .03 * rng.random(), .07 + .05 * rng.random()
        out = Vector((x_edge_side[0], x_edge_side[1]))
        along = d.normalized()
        for v in r["verts"]:
            a, b, z = v.co.x, v.co.y, v.co.z
            w = along * (a * sx) + out * (b * sy + .02)
            v.co = Vector((c.x + w.x, c.y + w.y, zb + z * sz - .04))
    ob = k.new_object(name, bm, col or collection(DEFAULT), slots=("snow",))
    ob.data.shade_smooth()
    world_uvs(ob)
    return ob


def ball(name, x, y, z, r=.32, col=None):
    """The gold ball on its turned foot, standing at (x, y, z)."""
    zc = .16 + r * .92
    prof = [(0.0, 0.0), (.17, 0.0), (.17, .045), (.125, .075), (.085, .11), (.07, .15), (.09, .17)]
    for i in range(1, 15):
        a = math.radians(-62 + 152 * i / 14)
        prof.append((max(0.0, r * math.cos(a)), zc + r * math.sin(a)))
    prof.append((0.0, zc + r))
    bm = k.lathe(prof, segments=24, close_bottom=True)
    bmesh.ops.translate(bm, verts=bm.verts, vec=Vector((x, y, z)))
    ob = k.new_object(name, bm, col or collection(DEFAULT), slots=("gold",))
    world_uvs(ob)
    return ob


def span_blocks(st, p0, p1, z0, z1, over, depth, rng, pieces=1):
    """A band of `pieces` stones across a whole pier or wall top (a cap, a base, an impost, a coping): from p0 to p1 (the
    face the viewer sees on the run's right), standing `over` proud all round, `depth` the body behind that face."""
    m = w.frame(p0, p1)
    length = (Vector(p1) - Vector(p0)).length
    edges = [-over + (length + 2 * over) * i / pieces for i in range(pieces + 1)]
    g = w.JOINT * .5
    for i in range(pieces):
        st.block(m, edges[i] + (g if i else 0), edges[i + 1] - (g if i < pieces - 1 else 0), z0, z1, -over, depth + over,
                 rng, back=False)


def coping(st, p0, p1, z0, z1, over, depth, rng, lo=1.8, hi=2.8):
    """Long slabs along a wall top from p0 to p1, through its whole thickness, `over` proud each side."""
    st.course_run(w.frame(p0, p1), 0.0, (Vector(p1) - Vector(p0)).length, z0, z1, rng, lo, hi, yf=-over, yb=depth + over,
                  back=False)


def pier(name, x0, x1, y0, y1, z0, top, seed, col=None, bands=(), v0=None):
    """(12-21, the user: "약간 텍스쳐만 붙여 놓은 느낌") A pier of separate stones round a mortar core: interlocked courses
    z0..top (ip_walls.pier) except where `bands` (z0, z1, over) put a course of whole-width stones standing `over` proud
    (a base, an impost), a cap 0.32 m over it (8 cm over all round), a snow mound and the gold ball. The box x0..x1,
    y0..y1 is the stones' bed: their faces stand ip_walls.STAND in front of it."""
    rng = random.Random(seed)
    st = w.Stones()
    cuts = sorted(bands)
    z = z0
    for b0, b1, over in cuts + [(top, top, None)]:
        if b0 - z > .2:
            w.tiled_pier(st, x0, x1, y0, y1, z, b0, rng, v0=v0)
        if over is not None:
            span_blocks(st, (x0, y0), (x1, y0), b0, b1, over, y1 - y0, rng, pieces=2 if x1 - x0 > 1.5 else 1)
        z = b1
    for a, b in (((x0, y0), (x1, y0)), ((x1, y0), (x1, y1)), ((x1, y1), (x0, y1)), ((x0, y1), (x0, y0))):
        st.slab(w.frame(a, b), 0.0, (Vector(b) - Vector(a)).length, z0, top, -w.STAND + w.RECESS, .1, w.MORTAR)
    over = .08 + w.STAND
    span_blocks(st, (x0, y0), (x1, y0), top, top + .32, over, y1 - y0, rng, pieces=2 if x1 - x0 > 1.5 else 1)
    parts = [st.obj(name, col or collection(DEFAULT), bev=w.TBEV)]
    cx, cy = (x0 + x1) * .5, (y0 + y1) * .5
    wd, dpt = (x1 - x0) + 2 * over, (y1 - y0) + 2 * over
    # (12-21) the sheet's mound: a dome along the cap's longer side, about a third of its depth high, the ball's foot on it
    mound = max(.42, .62 * min(wd, dpt))
    if wd >= dpt:
        ends_ = (cx - wd * .5 + .06, cy), (cx + wd * .5 - .06, cy)
        across = dpt
    else:
        ends_ = (cx, cy - dpt * .5 + .06), (cx, cy + dpt * .5 - .06)
        across = wd
    parts.append(snow(name + " snow", ends_[0], ends_[1], across - .04, top + .32, mound, seed, droop=.16, over=.13,
                      step=.12, col=col, flush=True))
    parts.append(ball(name + " ball", cx, cy, top + .32 + mound * .62, r=.32 if x1 - x0 < 1.5 else .5, col=col))
    return parts

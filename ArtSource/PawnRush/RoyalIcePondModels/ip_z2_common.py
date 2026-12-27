"""Zone 2 of the royal ice pond (R1120 step 6, 2026-12-21: the middle and the west - the pavilion, the carousel, the
windmill, the mast, the floes and the jetty): what Z2's part scripts share. Not a common file of the map (ip_kit,
ip_walls, ip_parts are the base zone's); only Z2 uses this.

    import ip_z2_common as z     # after sys.path.insert(0, HERE)

- polar(r, deg, z): a point round the pond's middle (builder C (0, 64) -> Blender (0, 64)), 0 east, 90 north.
- host_frame(origin, ax, ay, az): the Blender matrix of a built Unity object (builder coordinates: its position and
  its local axes) - pg_kit's C @ M @ C - for ip_kit.export(pivot=...) of a model that rides that object.
- drum(...): a round stone face in this map's wall standard (ip_walls.tiled_face on a circle): stones cut at the
  painted joints of IP_Stone, continuous metre UVs round the circle, 5 mm gaps, the 1.8 cm round, +-5 mm push.
- ring_blocks(...): a band of whole stones round a circle (a cap, a coping), each showing one stone of the tile.
- arc_band / radial_box / curved_board / stud: wooden and gold pieces on a circle.
- context(...): stills only - water, the ice band, a far snow ground (never exported).
- shoot(...): a still with the sheet's white studio, beside its reference.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ip_kit as k   # noqa: E402
import ip_walls as w   # noqa: E402
import ip_parts as p   # noqa: E402
import bpy, bmesh   # noqa: E402
from mathutils import Matrix, Vector, noise   # noqa: E402

CX, CY = 0.0, 64.0
OUT = os.path.join(HERE, "stills", "z2")
ZONE = "Z2"


def polar(r, deg, z=0.0):
    a = math.radians(deg)
    return Vector((CX + r * math.cos(a), CY + r * math.sin(a), z))


def collection(name):
    return p.collection(name)


def B(v):
    """builder (x, y, z) -> Blender (x, z, y)"""
    return Vector((v[0], v[2], v[1]))


def host_frame(origin, ax=(1, 0, 0), ay=(0, 1, 0), az=(0, 0, 1)):
    """A built object's Blender matrix from its builder position and local axes (builder coordinates)."""
    m = Matrix.Identity(4)
    m.col[0][:3] = B(ax)
    m.col[1][:3] = B(az)
    m.col[2][:3] = B(ay)
    m.col[3][:3] = B(origin)
    return m


def yaw_axes(deg):
    """Local axes of Unity's Quaternion.Euler(0, deg, 0) (builder coordinates)."""
    a = math.radians(deg)
    return (math.cos(a), 0, -math.sin(a)), (0, 1, 0), (math.sin(a), 0, math.cos(a))


# ------------------------------------------------------------------ stone on a circle (the wall standard, round)

def _arc_block(st, r_front, depth, a0, s0, s1, za, zb, rng, uvw=None, win=None, back=True, seg_len=.3,
               centre=(CX, CY)):
    """One stone of a round face: arc length s0..s1 at r_front (angle = a0 + s / r_front), from r_front in to
    r_front - depth, za..zb. uvw (u0, v0): continuous UVs (u = s + u0, v = z - v0); win: one stone of the tile."""
    bm, uv = st.bm, st.uv
    rf = r_front + rng.uniform(-.005, .005)
    rb = rf - depth
    n = max(1, int(math.ceil((s1 - s0) / seg_len)))
    tilt = math.radians(rng.uniform(-.15, .15))
    cx, cy = centre

    def pt(s, r, z):
        a = a0 + s / r_front
        r2 = r + (z - (za + zb) * .5) * tilt
        return Vector((cx + r2 * math.cos(a), cy + r2 * math.sin(a), z))
    ss = [s0 + (s1 - s0) * i / n for i in range(n + 1)]
    V = {}
    for i, s in enumerate(ss):
        for j, r in enumerate((rf, rb)):
            for l, z in enumerate((za, zb)):
                V[i, j, l] = bm.verts.new(pt(s, r, z))
    if win is not None:
        u0, u1, v0, v1 = win
        if rng.random() < .5:
            u0, u1 = u1, u0

    def uv_of(i, j, l, kind):
        s, r, z = ss[i], (rf, rb)[j], (za, zb)[l]
        d = rf - r
        if win is not None:
            fs = (s - s0) / max(1e-6, s1 - s0)
            ft = (z - za) / max(1e-6, zb - za)
            if kind == "top":
                ft = 1 - d / w.COURSE
            elif kind == "bot":
                ft = d / w.COURSE
            elif kind == "end":
                fs = (d / 1.2) if i == 0 else 1 - d / 1.2
            return (u0 + fs * (u1 - u0), v0 + ft * (v1 - v0))
        u, v = s + uvw[0], z - uvw[1]
        if kind == "top":
            v += d
        elif kind == "bot":
            v -= d
        elif kind == "end":
            u += -d if i == 0 else d
        return (u, v)

    def face(keys, kind):
        f = bm.faces.new([V[q] for q in keys])
        f.material_index = w.STONE
        for lp, q in zip(f.loops, keys):
            lp[uv].uv = uv_of(*q, kind)
    for i in range(n):
        face(((i, 0, 0), (i + 1, 0, 0), (i + 1, 0, 1), (i, 0, 1)), "front")
        face(((i, 0, 1), (i + 1, 0, 1), (i + 1, 1, 1), (i, 1, 1)), "top")
        face(((i, 1, 0), (i + 1, 1, 0), (i + 1, 0, 0), (i, 0, 0)), "bot")
        if not back:
            face(((i + 1, 1, 0), (i, 1, 0), (i, 1, 1), (i + 1, 1, 1)), "back")
    face(((0, 1, 0), (0, 0, 0), (0, 0, 1), (0, 1, 1)), "end")
    face(((n, 0, 0), (n, 1, 0), (n, 1, 1), (n, 0, 1)), "end")


def mortar_band(st, r, a0, a1, z0, z1, segs=64, centre=(CX, CY)):
    """The joint bed behind round stones: a band at radius r facing out (IP | mortar)."""
    bm, uv = st.bm, st.uv
    cx, cy = centre
    n = max(3, int(segs * abs(a1 - a0) / (2 * math.pi)))
    vs = []
    for i in range(n + 1):
        a = a0 + (a1 - a0) * i / n
        vs.append((bm.verts.new((cx + r * math.cos(a), cy + r * math.sin(a), z0)),
                   bm.verts.new((cx + r * math.cos(a), cy + r * math.sin(a), z1)), r * (a - a0)))
    for (a, b, s), (c, d, t) in zip(vs, vs[1:]):
        f = bm.faces.new((a, c, d, b))
        f.material_index = w.MORTAR
        for lp, q in zip(f.loops, ((s, z0), (t, z0), (t, z1), (s, z1))):
            lp[uv].uv = q


def drum(st, r_face, z0, z1, rng, a_start=0.0, a_span=360.0, u0=0.0, v0=None, depth=.16, bed=True, centre=(CX, CY)):
    """A round face (the viewer outside) in the tile's courses and painted joints: like ip_walls.tiled_face, the
    stones' faces STAND in front of r_face (the collider's face) and the mortar bed RECESS behind them."""
    v0 = z0 if v0 is None else v0
    rf = r_face + w.STAND
    a0 = math.radians(a_start)
    length = rf * math.radians(a_span)
    g = w.TJOINT * .5
    for za, zb, c in w.tile_courses(v0 - 3.0 * math.ceil(max(0.0, v0 - z0) / 3.0), z1):
        if zb <= z0 + 1e-6:
            continue
        za = max(za, z0)
        xs = w.tile_cuts(0.0, length, u0, c)
        for a, b in zip(xs, xs[1:]):
            _arc_block(st, rf, depth, a0, a + g, b - g, za + g, zb - g, rng, uvw=(u0, v0), centre=centre)
    if bed:
        mortar_band(st, rf - w.RECESS, a0, a0 + math.radians(a_span), z0, z1, centre=centre)


def ring_blocks(st, r_front, depth, z0, z1, rng, lo=1.5, hi=2.4, a_start=0.0, centre=(CX, CY), back=False):
    """A band of whole stones round a circle (cap, coping): each 'lo'..'hi' long at r_front, showing one tile stone."""
    a0 = math.radians(a_start)
    length = 2 * math.pi * r_front
    n = max(3, int(round(length / ((lo + hi) * .5))))
    g = w.JOINT * .5
    wins = w.stone_windows()
    for i in range(n):
        s0, s1 = length * i / n + g, length * (i + 1) / n - g
        _arc_block(st, r_front, depth, a0, s0, s1, z0 + g, z1 - g, rng, win=rng.choice(wins), back=back, centre=centre)


# ------------------------------------------------------------------ wood and gold on a circle

def arc_band(bm, r0, r1, z0, z1, a0=0.0, a1=360.0, segs=96, mat=0, centre=(CX, CY)):
    """A closed (or partial) ring of rectangular section r0..r1 x z0..z1 into bm."""
    cx, cy = centre
    full = abs(a1 - a0 - 360.0) < 1e-6
    n = max(3, int(segs * (a1 - a0) / 360.0))
    rings = []
    for i in range(n if full else n + 1):
        a = math.radians(a0 + (a1 - a0) * i / n)
        c, s = math.cos(a), math.sin(a)
        rings.append([bm.verts.new((cx + r * c, cy + r * s, z)) for r, z in ((r1, z0), (r1, z1), (r0, z1), (r0, z0))])
    m = len(rings)
    for i in range(n):
        A, Bq = rings[i], rings[(i + 1) % m]
        for j in range(4):
            jn = (j + 1) % 4
            bm.faces.new((A[j], Bq[j], Bq[jn], A[jn])).material_index = mat
    if not full:
        bm.faces.new(list(reversed(rings[0]))).material_index = mat
        bm.faces.new(rings[-1]).material_index = mat
    return bm


def radial_box(bm, r0, r1, deg, half_w, z0, z1, mat=0, centre=(CX, CY)):
    """A box from radius r0 to r1 along the direction deg, half_w across, z0..z1 into bm."""
    cx, cy = centre
    a = math.radians(deg)
    d = Vector((math.cos(a), math.sin(a), 0))
    t = Vector((-math.sin(a), math.cos(a), 0))
    c0 = Vector((cx, cy, 0))
    vs = {}
    for i, r in enumerate((r0, r1)):
        for j, s in enumerate((-half_w, half_w)):
            for l, z in enumerate((z0, z1)):
                vs[i, j, l] = bm.verts.new(c0 + d * r + t * s + Vector((0, 0, z)))
    for q in (((0, 0, 0), (0, 1, 0), (1, 1, 0), (1, 0, 0)), ((0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1)),
              ((0, 0, 0), (1, 0, 0), (1, 0, 1), (0, 0, 1)), ((1, 1, 0), (0, 1, 0), (0, 1, 1), (1, 1, 1)),
              ((0, 1, 0), (0, 0, 0), (0, 0, 1), (0, 1, 1)), ((1, 0, 0), (1, 1, 0), (1, 1, 1), (1, 0, 1))):
        bm.faces.new([vs[c] for c in q]).material_index = mat
    return bm


def curved_board(bm, r_mid, thick, width, a0, z0, a1, z1, n=10, mat=0, centre=(CX, CY)):
    """A board lying on the cylinder r_mid (thick radially), its middle line from (a0 deg, z0) to (a1 deg, z1)."""
    cx, cy = centre
    pts = []
    for i in range(n + 1):
        t = i / n
        a = math.radians(a0 + (a1 - a0) * t)
        pts.append((Vector((cx + r_mid * math.cos(a), cy + r_mid * math.sin(a), z0 + (z1 - z0) * t)),
                    Vector((math.cos(a), math.sin(a), 0))))
    rings = []
    for i, (q, nr) in enumerate(pts):
        tg = (pts[min(i + 1, n)][0] - pts[max(i - 1, 0)][0]).normalized()
        b = nr.cross(tg).normalized()
        rings.append([bm.verts.new(q + b * bw + nr * tw) for bw, tw in
                      ((-width / 2, -thick / 2), (width / 2, -thick / 2), (width / 2, thick / 2), (-width / 2, thick / 2))])
    for i in range(n):
        A, Bq = rings[i], rings[i + 1]
        for j in range(4):
            jn = (j + 1) % 4
            bm.faces.new((A[j], A[jn], Bq[jn], Bq[j])).material_index = mat
    bm.faces.new(list(reversed(rings[0]))).material_index = mat
    bm.faces.new(rings[-1]).material_index = mat
    return bm


def stud(bm, pos, normal, r=.075, h=.035, segs=16, mat=0):
    """A round gold rosette on a face: a low dome along `normal`."""
    nrm = Vector(normal).normalized()
    up = Vector((0, 0, 1)) if abs(nrm.z) < .9 else Vector((1, 0, 0))
    u = nrm.cross(up).normalized()
    v = nrm.cross(u).normalized()
    prof = [(r, 0.0), (r, h * .45), (r * .72, h * .85), (r * .3, h), (0.0, h)]
    base = Vector(pos)
    rings = []
    for rr, hh in prof:
        rings.append([bm.verts.new(base + (u * math.cos(2 * math.pi * i / segs) + v * math.sin(2 * math.pi * i / segs)) * rr
                                   + nrm * hh) for i in range(segs)] if rr > 0 else [bm.verts.new(base + nrm * hh)])
    for A, Bq in zip(rings, rings[1:]):
        for i in range(segs):
            if len(Bq) == 1:
                bm.faces.new((A[i], A[(i + 1) % segs], Bq[0])).material_index = mat
            else:
                bm.faces.new((A[i], A[(i + 1) % segs], Bq[(i + 1) % segs], Bq[i])).material_index = mat
    bm.faces.new(list(reversed(rings[0]))).material_index = mat
    return bm


def outward(bm, recalc=True):
    """Each closed piece of bm faces out, by its signed volume taken about its own middle in doubles (p.outward_islands
    sums in mathutils' single floats about the world's origin: a 5 cm knob 60 m out got a random sign, 12-21); open
    pieces keep what recalc_face_normals gives them (recalc=False: their own winding). Returns the pieces turned."""
    if recalc:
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
        pts = [tuple(float(c) for c in v.co) for g in isl for v in g.verts]
        m = [sum(q[i] for q in pts) / len(pts) for i in range(3)]
        vol = 0.0
        for g in isl:
            vs = [[float(v.co[i]) - m[i] for i in range(3)] for v in g.verts]
            a = vs[0]
            for i in range(1, len(vs) - 1):
                b, c = vs[i], vs[i + 1]
                vol += a[0] * (b[1] * c[2] - b[2] * c[1]) + a[1] * (b[2] * c[0] - b[0] * c[2]) + a[2] * (b[0] * c[1] - b[1] * c[0])
        if vol < 0.0:
            bmesh.ops.reverse_faces(bm, faces=isl)
            turned += 1
    return turned


def obj(name, bm, col, slot, bev=None, seg=2, uvs="surface", angle=30):
    """A mesh object of one slot; uvs 'surface' (pg_kit: U along each part's long axis = the wood's grain) or 'world'."""
    outward(bm)                    # closed pieces by their signed volume (Z1 12-21: recalc turned some inside out)
    ob = k.new_object(name, bm, collection(col), slots=(slot,))
    if uvs == "surface":
        k.surface_uvs(ob)
    elif uvs == "world":
        p.world_uvs(ob)
    if bev:
        k.bevel(ob, bev, seg, angle=angle)
    return ob


# ------------------------------------------------------------------ stills

_CTX_MATS = {}


def _flat(name, rgb, rough=.3, metal=0.0):
    m = _CTX_MATS.get(name)
    if m is None:
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        b.inputs["Base Color"].default_value = rgb + (1,)
        b.inputs["Roughness"].default_value = rough
        b.inputs["Metallic"].default_value = metal
        _CTX_MATS[name] = m
    return m


def context(water=True, band=True, ground=True):
    """Stills only (collection 'ip z2 context', never exported): the pond's water at -0.3, the ice band (r 20 - 35,
    the west half), a far snow ground at the bank's height."""
    c = collection("ip z2 context")
    if water:
        bm = bmesh.new()
        bmesh.ops.create_circle(bm, cap_ends=True, segments=96, radius=43.0)
        bmesh.ops.translate(bm, verts=bm.verts, vec=Vector((CX, CY, -.3)))
        ob = k.new_object("ctx water", bm, c)
        ob.data.materials.append(_flat("ctx water", (.03, .2, .26), .08))
    if band:
        bm = bmesh.new()
        arc_band(bm, 20.0, 35.0, -.6, 0.0, 90.0, 272.0, segs=160)
        ob = k.new_object("ctx ice band", bm, c, slots=("ice",))
        p.world_uvs(ob)
    if ground:
        bm = bmesh.new()
        arc_band(bm, 43.0, 140.0, -1.0, 4.4, segs=96)
        ob = k.new_object("ctx bank", bm, c, slots=("snow",))
        p.world_uvs(ob)
    return c


def setup(width=1200, height=900, lens=35):
    k.preview_materials()
    sc, cam = k.still_setup(width, height, lens)
    k.neutral_light(sc)
    return sc, cam


def shoot(sc, cam, name, eye, target, lens, ref=None, crop_box=None):
    """A render from eye to target (Blender coordinates) into stills/z2/render_<name>.png and, with a reference
    (a png, cropped by crop_box), compare_<name>.png (reference | render)."""
    os.makedirs(OUT, exist_ok=True)
    cam.data.lens = lens
    cam.location = Vector(eye)
    cam.rotation_euler = (Vector(target) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
    render = os.path.join(OUT, "render_%s.png" % name)
    sc.render.filepath = render
    bpy.ops.render.render(write_still=True)
    if ref:
        png = ref
        if crop_box is not None:
            png = k.crop(ref, crop_box, os.path.join(OUT, "ref_%s.png" % name))
        k.compare(png, render, os.path.join(OUT, "compare_%s.png" % name))
    print("IP_Z2_STILL", name)
    return render


def args():
    return sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def clear():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)


def _clip(poly, edge_in):
    """Sutherland-Hodgman: keep the part of poly (list of (s, z)) where edge_in(p) >= 0 (a linear function)."""
    out = []
    for i in range(len(poly)):
        a, b = poly[i], poly[(i + 1) % len(poly)]
        fa, fb = edge_in(a), edge_in(b)
        if fa >= 0:
            out.append(a)
        if (fa >= 0) != (fb >= 0):
            t = fa / (fa - fb)
            out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    return out


def framed_board(bm, r_front, thick, width, a0, a1, z0, z1, rising=True, step=.12, mat=0, centre=(CX, CY)):
    """(12-21, the user: "끝에 연결부랑 이어지게 다듬어") A diagonal board of a frame's opening on a cylinder: the opening
    is a0..a1 degrees x z0..z1 (the posts' and rails' inner faces), the board `width` wide along the diagonal corner to
    corner (rising: from the bottom of a0 to the top of a1), cut flush where it meets the posts and rails - the sheet's
    X boards end in the frame's corners instead of running past them. Lies from r_front in by `thick`."""
    cx, cy = centre
    R = r_front
    s0, s1 = math.radians(a0) * R, math.radians(a1) * R
    p0, p1 = ((s0, z0), (s1, z1)) if rising else ((s1, z0), (s0, z1))
    d = Vector((p1[0] - p0[0], p1[1] - p0[1])).normalized()
    nrm = Vector((-d.y, d.x))
    L = 50.0
    h = width * .5
    poly = [(p0[0] - d.x * L + nrm.x * h, p0[1] - d.y * L + nrm.y * h), (p1[0] + d.x * L + nrm.x * h, p1[1] + d.y * L + nrm.y * h),
            (p1[0] + d.x * L - nrm.x * h, p1[1] + d.y * L - nrm.y * h), (p0[0] - d.x * L - nrm.x * h, p0[1] - d.y * L - nrm.y * h)]
    for f in (lambda q: q[0] - s0, lambda q: s1 - q[0], lambda q: q[1] - z0, lambda q: z1 - q[1]):
        poly = _clip(poly, f)
    xs = sorted(set([q[0] for q in poly]))
    lo, hi = xs[0], xs[-1]
    cuts = sorted(set(xs + [lo + (hi - lo) * i / max(1, int((hi - lo) / step)) for i in range(int((hi - lo) / step) + 1)]))

    def span(s):
        zs = []
        n = len(poly)
        for i in range(n):
            a, b = poly[i], poly[(i + 1) % n]
            if (a[0] - s) * (b[0] - s) <= 0 and abs(b[0] - a[0]) > 1e-9:
                zs.append(a[1] + (b[1] - a[1]) * (s - a[0]) / (b[0] - a[0]))
            elif abs(a[0] - s) < 1e-9:
                zs.append(a[1])
        return min(zs), max(zs)

    def pt(s, z, r):
        a = s / R
        return bm.verts.new((cx + r * math.cos(a), cy + r * math.sin(a), z))
    cols = []
    for s in cuts:
        zl, zh = span(s)
        cols.append([pt(s, zl, R), pt(s, zh, R), pt(s, zh, R - thick), pt(s, zl, R - thick)])
    for A, Bq in zip(cols, cols[1:]):
        for j in range(4):
            jn = (j + 1) % 4
            bm.faces.new((A[j], A[jn], Bq[jn], Bq[j])).material_index = mat
    for cap in (cols[0], cols[-1]):
        if (cap[1].co - cap[0].co).length > 1e-4:
            bm.faces.new(cap).material_index = mat
    return bm

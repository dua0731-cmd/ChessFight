"""Royal ice pond, zone Z4 (R1120 step 6, 2026-12-21): the Christmas market outside the bank's top (RRim 54 m) - a
picture with no colliders. The user picked the surround "A3 classic Christmas" ("A3 클래식"; "뒤에 있는 성은 없어도 돼").
Sheets IP_A10 (stalls), IP_A11 (props), IP_A09 (the firs only); reference ref2_IPS_A3_classic_christmas.png.

    blender -b --factory-startup --python ip_z4_market.py -- <part>[,<part>...] [stills] [export]

Parts are built one at a time, each at the origin, its front facing -y (Blender; it is turned towards the pond when it
is laid out), its foot on z 0: they are shared meshes - one FBX per part, laid round the ring many times by
RoyalIcePondDressing.Z4.cs. Light from the model: none - lamps and fairy lights are empty bodies (light comes from Unity
code later). Materials: ip_kit's slots only; flat cloth colours come from a small UV window on a tile's one colour
(window_uvs: the cream band of IP_Stripe, the middle of a plank of IP_Cranberry), so no new slot is needed for them.
Triangles are printed per part (IP_Z4_PART <name> <tris>) and kept in stills/z4/RESULTS.md.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ip_kit as k   # noqa: E402
import ip_parts as p   # noqa: E402
import bpy, bmesh   # noqa: E402
from mathutils import Vector, Matrix, noise   # noqa: E402

COL = "ip z4"
OUT = os.path.join(HERE, "stills", "z4")
BLEND = os.path.join(HERE, "ip_z4_market.blend")
p.DEFAULT = COL


def col():
    return p.collection(COL)


# ------------------------------------------------------------------ flat colours read off the tiles

_windows = {}


def _tile_profile(name, axis):
    """Mean brightness of a library tile along u (axis 0: per column) or v (axis 1: per row), 0..1 of the tile."""
    import numpy as np
    path = os.path.join(k.LIB, "%s_Albedo.png" % name)
    im = bpy.data.images.load(path, check_existing=True)
    w, h = im.size
    px = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(px)
    px = px.reshape(h, w, 4)[..., :3].mean(axis=2)
    return px.mean(axis=0) if axis == 0 else px.mean(axis=1)


def window(kind):
    """(u, v) in metres of a calm spot of one colour: 'cream' (IP_Stripe's cream band), 'berry' (a cranberry plank's
    middle), 'pink' (IP_Stripe's pink band), 'wood' (a honey plank's middle), 'ginger' (the darkest plank's middle)."""
    if kind in _windows:
        return _windows[kind]
    import numpy as np
    tiles = {"cream": ("IP_Stripe", 0.6), "pink": ("IP_Stripe", 0.6), "berry": ("IP_Cranberry", 1.6),
             "wood": ("IP_Wood", 1.6), "mint": ("IP_Mint", 1.6), "ginger": ("IP_Wood", 1.6),
             "crimson": ("IP_Cranberry", 1.6), "evergreen": ("IP_Mint", 1.6)}
    name, tile = tiles[kind]
    if name == "IP_Stripe":
        prof = _tile_profile(name, 0)
        n = len(prof)
        sm = np.convolve(prof, np.ones(31) / 31, mode="same")
        i = int(np.argmax(sm[20:-20]) + 20) if kind == "cream" else int(np.argmin(sm[20:-20]) + 20)
        uv = (tile * i / n, tile * .5)
    else:
        prof = _tile_profile(name, 1)          # rows: the planks' grooves are the dark rows
        n = len(prof)
        sm = np.convolve(prof, np.ones(41) / 41, mode="same")
        i = int(np.argmax(sm[30:-30]) + 30)
        if kind in ("ginger", "crimson", "evergreen"):       # the darkest plank's middle (a plank middle = a local peak of the rows)
            peaks = [j for j in range(30, n - 30) if sm[j] >= sm[j - 1] and sm[j] >= sm[j + 1]]
            i = min(peaks, key=lambda j: sm[j])
            if kind == "crimson":                 # a mid plank: the darkest one reads maroon, the lightest salmon
                peaks.sort(key=lambda j: sm[j])
                i = peaks[int(len(peaks) * .15)]
        uv = (tile * .37, tile * i / n)
    _windows[kind] = uv
    print("IP_Z4_WINDOW", kind, uv)
    return uv


def window_uvs(ob, mats, kind, spread=.008):
    """Faces of material index in `mats` draw one calm spot of a tile (window(kind)), a few cm wide - a flat colour."""
    u0, v0 = window(kind)
    me = ob.data
    if not me.uv_layers:
        me.uv_layers.new(name="UVMap")
    uv = me.uv_layers[0].data
    for poly in me.polygons:
        if poly.material_index not in mats:
            continue
        for li in poly.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            uv[li].uv = (u0 + spread * math.sin(co.x * 3.1 + co.z), v0 + spread * math.sin(co.y * 2.7 + co.z * 1.3))


def grain_uvs(ob, vertical=True):
    """Metre UVs with the wood's planks running along the piece: sides get u = height (vertical) so a post's grain runs
    up it; tops as world xy."""
    me = ob.data
    while me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name="UVMap")
    uv = me.uv_layers[0].data
    for poly in me.polygons:
        n = poly.normal
        for li in poly.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            if abs(n.z) > .7:
                a, b = co.x, co.y
            elif abs(n.x) >= abs(n.y):
                a, b = co.y, co.z
            else:
                a, b = co.x, co.z
            uv[li].uv = (b, a) if vertical else (a, b)


# ------------------------------------------------------------------ small shapes

def wbox(name, x0, x1, y0, y1, z0, z1, slot="wood", bev=.015, vertical=None, bm_only=False):
    """A wooden (or any slot) box with a small round bevel; the grain along its longest side."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((x0 if v.co.x < 0 else x1, y0 if v.co.y < 0 else y1, z0 if v.co.z < 0 else z1))
    ob = k.new_object(name, bm, col(), slots=(slot,))
    if vertical is None:
        vertical = (z1 - z0) >= max(x1 - x0, y1 - y0)
    grain_uvs(ob, vertical)
    if bev:
        k.bevel(ob, bev, 1)
    return ob


def beam(name, a, b, t, slot="wood", bev=.012):
    """A square beam t thick from a to b (3D), e.g. a brace."""
    a, b = Vector(a), Vector(b)
    d = b - a
    L = d.length
    ob = wbox(name, -t * .5, t * .5, -t * .5, t * .5, 0, L, slot, bev, vertical=True)
    ob.matrix_world = Matrix.Translation(a) @ d.to_track_quat("Z", "Y").to_matrix().to_4x4()
    _bake(ob)
    return ob


def _bake(ob):
    """Apply the object's transform to its mesh (the parts are joined and exported in the part's own frame)."""
    ob.data.transform(ob.matrix_world)
    ob.matrix_world = Matrix.Identity(4)


def tube(bm, path, r, sides=6, mat=0, wobble=0.0, seed=0, closed=False):
    """A round tube of radius r along a 3D path into bm (garlands, rails); wobble: a lumpy radius (needles)."""
    pts = [Vector(q) for q in path]
    n = len(pts)
    rings = []
    for i, q in enumerate(pts):
        a = pts[i - 1] if (closed or i > 0) else q
        b = pts[(i + 1) % n] if (closed or i < n - 1) else q
        t = (b - a).normalized()
        up = Vector((0, 0, 1)) if abs(t.z) < .9 else Vector((1, 0, 0))
        s1 = t.cross(up).normalized()
        s2 = s1.cross(t).normalized()
        ring = []
        for j in range(sides):
            ang = 2 * math.pi * j / sides + (i % 2) * math.pi / sides
            rr = r * (1 + wobble * noise.noise(q * 9.0 + Vector((j, seed, 0))))
            ring.append(bm.verts.new(q + (s1 * math.cos(ang) + s2 * math.sin(ang)) * rr))
        rings.append(ring)
    for i in range(n if closed else n - 1):
        r0, r1 = rings[i], rings[(i + 1) % n]
        for j in range(sides):
            f = bm.faces.new((r0[j], r0[(j + 1) % sides], r1[(j + 1) % sides], r1[j]))
            f.material_index = mat
            f.smooth = True
    if not closed:
        for ring, rev in ((rings[0], True), (rings[-1], False)):
            f = bm.faces.new(list(reversed(ring)) if rev else ring)
            f.material_index = mat
    return bm


def blob(bm, c, r, mat=0, sub=1, squash=(1, 1, 1)):
    """A small sphere (an ornament, a knot) into bm."""
    res = bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0)
    for v in res["verts"]:
        v.co = Vector((c[0] + v.co.x * r * squash[0], c[1] + v.co.y * r * squash[1], c[2] + v.co.z * r * squash[2]))
    for f in {f for v in res["verts"] for f in v.link_faces}:
        f.material_index = mat
        f.smooth = True


def clump(bm, c, r, mat=0, seed=0, squash=(1, 1, 1), seg=(6, 4)):
    """A low round tuft (a 6 x 4 sphere, 36 triangles) with a lumpy radius: garlands and wreaths are piles of these, so
    their outline is bushy like the sheet's and not a smooth tube."""
    res = bmesh.ops.create_uvsphere(bm, u_segments=seg[0], v_segments=seg[1], radius=1.0)
    for v in res["verts"]:
        q = v.co.copy()
        rr = r * (1 + .28 * noise.noise(q * 2.3 + Vector((seed, 0, 0))))
        v.co = Vector((c[0] + q.x * rr * squash[0], c[1] + q.y * rr * squash[1], c[2] + q.z * rr * squash[2]))
    for f in {f for v in res["verts"] for f in v.link_faces}:
        f.material_index = mat
        f.smooth = True


def _flat(bm, outline, depth, mat=0, y=0.0):
    """A flat piece (a ribbon's loop or tail): the outline in the xz plane, `depth` thick along y, centred on y."""
    tmp = k.prism([(x, z) for x, z in outline], -depth / 2, depth / 2)
    bmesh.ops.rotate(tmp, verts=tmp.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, "X"))
    bmesh.ops.translate(tmp, verts=tmp.verts, vec=Vector((0, y, 0)))
    me = bpy.data.meshes.new("tmp flat")
    tmp.to_mesh(me)
    tmp.free()
    for poly in me.polygons:
        poly.material_index = mat
    bm.from_mesh(me)
    bpy.data.meshes.remove(me)


def bow(name, c, size=1.0, facing=Vector((0, -1, 0))):
    """The sheet's red ribbon bow (cranberry), size 1 = 0.42 m across: two flat loops narrowing into the knot, a round
    knot, two tails falling apart with a notched foot; its face towards `facing` (horizontal). Rounded by a bevel."""
    bm = bmesh.new()
    s = size
    for sx in (-1, 1):
        cx, cz, rx, rz = sx * .12 * s, .025 * s, .11 * s, .075 * s
        loop = []
        for j in range(16):
            th = 2 * math.pi * j / 16
            pinch = .35 + .65 * (1 + sx * math.cos(th)) / 2       # narrow at the knot, full at the outer end
            loop.append((cx + rx * math.cos(th), cz + rz * math.sin(th) * pinch))
        if sx < 0:
            loop.reverse()
        _flat(bm, loop, .05 * s, 0, .0)
        # the tail: from under the knot down and out, a notch at its foot
        tw0, tw1, L = .03 * s, .045 * s, .3 * s
        ang = math.radians(18) * sx
        dx, dz = math.sin(ang), -math.cos(ang)
        nx, nz = -dz, dx
        top = Vector((sx * .02 * s, -.01 * s))
        foot = top + Vector((dx, dz)) * L
        tail = [top + Vector((nx, nz)) * tw0, top - Vector((nx, nz)) * tw0, foot - Vector((nx, nz)) * tw1,
                foot - Vector((dx, dz)) * .05 * s, foot + Vector((nx, nz)) * tw1]
        tail = [(q.x, q.y) for q in tail]
        _flat(bm, tail if sx > 0 else list(reversed(tail)), .025 * s, 0, -.01 * s)
    blob(bm, (0, -.03 * s, .01 * s), .05 * s, 0, 1, (1.0, .8, 1.0))
    rot = Vector((0, -1, 0)).rotation_difference(Vector(facing).normalized()).to_matrix().to_4x4()
    bm.transform(Matrix.Translation(Vector(c)) @ rot)
    ob = k.new_object(name, bm, col(), slots=("cranberry",))
    window_uvs(ob, {0}, "berry")
    k.bevel(ob, .012 * s, 1, angle=40)
    return ob


def _ribbon(bm, centres, wdirs, normals, widths, th, mat, bulge=.12, closed=False, notch=None, nk=5, crease=0.0):
    """A ribbon band with thickness th along a path: at each centre it spans widths[i] across wdirs[i], its face towards
    normals[i]; cupped by `bulge` (the middle of the width pushed out), so it catches the light like satin. notch: a
    V cut at the end (the tail's foot), metres."""
    n = len(centres)
    outer, inner = [], []
    for i in range(n):
        q, wd, nn, w = Vector(centres[i]), Vector(wdirs[i]), Vector(normals[i]), widths[i]
        t_ = (Vector(centres[min(n - 1, i + 1)]) - Vector(centres[max(0, i - 1)])).normalized()
        ro, ri = [], []
        for kk in range(nk):
            kv = -1 + 2 * kk / (nk - 1)
            b = q + wd * (kv * w / 2) + nn * (bulge * w * (1 - kv * kv) - crease * math.exp(-(kv * 3.2) ** 2))
            if notch and i == n - 1:
                b -= t_ * notch * (1 - abs(kv))
            ro.append(bm.verts.new(b + nn * th / 2))
            ri.append(bm.verts.new(b - nn * th / 2))
        outer.append(ro)
        inner.append(ri)
    faces = []
    for i in range(n if closed else n - 1):
        a, b = i, (i + 1) % n
        for kk in range(nk - 1):
            faces.append(bm.faces.new((outer[a][kk], outer[b][kk], outer[b][kk + 1], outer[a][kk + 1])))
            faces.append(bm.faces.new((inner[a][kk + 1], inner[b][kk + 1], inner[b][kk], inner[a][kk])))
        faces.append(bm.faces.new((inner[a][0], inner[b][0], outer[b][0], outer[a][0])))
        faces.append(bm.faces.new((outer[a][nk - 1], outer[b][nk - 1], inner[b][nk - 1], inner[a][nk - 1])))
    if not closed:
        for i, rev in ((0, True), (n - 1, False)):
            ring = outer[i] + list(reversed(inner[i]))
            faces.append(bm.faces.new(list(reversed(ring)) if rev else ring))
    for f_ in faces:
        f_.material_index = mat
        f_.smooth = True
    return faces


def bow3d(name, c, size=1.0, facing=Vector((0, -1, 0)), tail=1.0, seed=0, slot="cranberry"):
    """(12-21, the user: "리본 ... 신경 써", "리본 좀 더 시트 처럼") The sheet's satin bow in the round, size 1 = 0.5 m
    across, deep red: two loops (each a ribbon band out on the front and back on the rear, flattened, a crease along
    the middle, rising and widening to a rounded outer end where the loop's inside shows); a knot that is a short band
    wrapped round the middle; two tails narrow under the knot, widening, falling a little apart in a soft S with a
    twist, a V cut at the foot. Faces `facing` (horizontal)."""
    bm = bmesh.new()
    s = size
    L, d, H, th = .26 * s, .04 * s, .22 * s, .014 * s
    tilt = math.radians(24)
    np_ = 28
    for sx in (-1, 1):
        cs, wds, nns, ws = [], [], [], []
        for i in range(np_):
            ph = 2 * math.pi * i / np_
            out = (1 - math.cos(ph)) / 2
            x = sx * L * out
            y = -d * math.sin(ph) * (.25 + .75 * out ** .5)
            z = abs(x) * math.tan(tilt) + .02 * s * math.sin(ph)
            cs.append(Vector((x, y, z)))
            ws.append(H * (.24 + .76 * math.sin(math.pi * .5 * min(out * 1.3, 1.0))) * (1 - .5 * max(0.0, (out - .72) / .28) ** 2))
        for i in range(np_):
            t_ = (cs[(i + 1) % np_] - cs[i - 1]).normalized()
            wd = Vector((-sx * math.sin(tilt) * .6, 0, 1)).normalized()
            nn = t_.cross(wd).normalized()
            if nn.dot(cs[i] - Vector((sx * L * .55, 0, L * .55 * math.tan(tilt)))) < 0:
                nn = -nn
            wds.append(wd)
            nns.append(nn)
        _ribbon(bm, cs, wds, nns, ws, th, 0, bulge=.1, closed=True, crease=.018 * s, nk=7)
        # the tail
        cs, wds, nns, ws = [], [], [], []
        nt = 11
        for i in range(nt):
            t_ = i / (nt - 1)
            cs.append(Vector((sx * (.015 * s + .1 * s * t_ * tail + .025 * s * math.sin(math.pi * t_ * 1.6)),
                              -d - .02 * s - .015 * s * t_, -.035 * s - .34 * s * tail * t_)))
        for i in range(nt):
            t_ = i / (nt - 1)
            tg = (cs[min(nt - 1, i + 1)] - cs[max(0, i - 1)]).normalized()
            tw = sx * (.25 + .5 * math.sin(math.pi * t_ * 1.3))
            nn = (Matrix.Rotation(tw, 3, tg) @ Vector((0, -1, 0))).normalized()
            nns.append(nn)
            wds.append(tg.cross(nn).normalized())
            ws.append(.05 * s + .07 * s * t_ ** .7)
        _ribbon(bm, cs, wds, nns, ws, th, 0, bulge=.06, notch=.055 * s)
    # the knot: a short band wrapped round the middle, a little wider than tall
    cs, wds, nns, ws = [], [], [], []
    for i in range(16):
        a = 2 * math.pi * i / 16
        q = Vector((.042 * s * math.cos(a), -d * .55 + .03 * s * math.sin(a), 0))
        cs.append(q)
        wds.append(Vector((0, 0, 1)))
        nns.append(Vector((math.cos(a) / .042, math.sin(a) / .03, 0)).normalized())
        ws.append(.115 * s)
    _ribbon(bm, cs, wds, nns, ws, th * 1.2, 0, bulge=.12, closed=True, nk=5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    rot = Vector((0, -1, 0)).rotation_difference(Vector(facing).normalized()).to_matrix().to_4x4()
    bm.transform(Matrix.Translation(Vector(c)) @ rot)
    ob = k.new_object(name, bm, col(), slots=(slot,))
    if slot == "cranberry":
        window_uvs(ob, {0}, "crimson", spread=.002)
    else:
        p.world_uvs(ob)
    return ob


def baubles(name, pts, r=.06, seed=0, red="berry", seg=(8, 5)):
    """Gold and cranberry ornament balls at pts, alternating (gold first); seg = sphere segments. A11's parts pass
    red="crimson" (the sheet's deep red; the confirmed A10 parts keep "berry")."""
    bm = bmesh.new()
    rng = random.Random(seed)
    for i, q in enumerate(pts):
        rr = r * (.85 + .3 * rng.random())
        res = bmesh.ops.create_uvsphere(bm, u_segments=seg[0], v_segments=seg[1], radius=rr)
        for v in res["verts"]:
            v.co += Vector(q)
        for f_ in {f_ for v in res["verts"] for f_ in v.link_faces}:
            f_.material_index = 0 if i % 2 == 0 else 1
            f_.smooth = True
    ob = k.new_object(name, bm, col(), slots=("gold", "satin" if red == "satin" else "cranberry"))
    p.world_uvs(ob)
    if red != "satin":
        window_uvs(ob, {1}, red)
    return ob


def garland(name, a, b, sag, r=.085, n=28, seed=0):
    """A fir garland from a to b (3D) hanging `sag` in the middle: a rope of overlapping needle tufts (clump), bushy
    like the sheet's; returns (object, its middle line's points)."""
    a, b = Vector(a), Vector(b)
    pts = [a.lerp(b, i / (n - 1)) - Vector((0, 0, sag * math.sin(math.pi * i / (n - 1)))) for i in range(n)]
    bm = bmesh.new()
    rng = random.Random(seed)
    for i, q in enumerate(pts):
        off = Vector((0, -.25 * r * (i % 2), .3 * r * ((i % 3) - 1)))
        clump(bm, q + off, r * rng.uniform(.9, 1.2), 0, seed + i, (1.1, .85, .8))
    ob = k.new_object(name, bm, col(), slots=("needles",))
    p.world_uvs(ob)
    return ob, pts


def wreath(name, c, R=.32, r=.1, facing=Vector((0, -1, 0)), seed=0, bow_size=None):
    """A fir wreath standing on its edge at c, facing `facing`: a ring of needle tufts (clump) with its baubles and a
    bow at the top. bow_size: the round satin bow (bow3d) of that size and a fuller double ring of tufts (the 12-21
    pieces); without it the flat bow of the confirmed stalls."""
    bm = bmesh.new()
    rng = random.Random(seed)
    n = 16 if bow_size is None else 22
    for i in range(n):
        a = 2 * math.pi * i / n
        rr = R + r * .25 * ((i % 2) * 2 - 1)
        clump(bm, (rr * math.cos(a), 0, rr * math.sin(a)), r * rng.uniform(1.0, 1.25), 0, seed + i, (1, .7, 1))
    if bow_size is not None:
        for i in range(14):
            a = 2 * math.pi * (i + .5) / 14
            for rr, yy in ((R + r * .55, .02), (R - r * .5, -r * .25)):
                clump(bm, (rr * math.cos(a), yy, rr * math.sin(a)), r * rng.uniform(.75, .95), 0, seed + 40 + i,
                      (1, .7, 1))
    rot = Vector((0, -1, 0)).rotation_difference(Vector(facing).normalized()).to_matrix().to_4x4()
    m = Matrix.Translation(Vector(c)) @ rot
    bm.transform(m)
    ob = k.new_object(name, bm, col(), slots=("needles",))
    p.world_uvs(ob)
    bpts = [m @ Vector(((R + r * .1) * math.cos(a), -r * .75, (R + r * .1) * math.sin(a)))
            for a in (math.radians(d) for d in (205, 250, 295, 340, 15, 160))]
    parts = [ob, baubles(name + " baubles", bpts, r * .55, seed)]
    if bow_size is None:
        parts.append(bow(name + " bow", m @ Vector((0, -r * 1.2, R * .8)), R * 4.6, facing))
    else:
        parts.append(bow3d(name + " bow", m @ Vector((0, -r * 1.1, R * .62)), bow_size, facing, seed=seed))
    return parts


def snow_mass(name, elems, res=.06, keep=.3, seed=0, lump=.035):
    """(12-21, the user: "눈을 눈 처럼 해") A heap of snow as one soft body: metaball ellipsoids (elems = (centre, radius,
    (sx, sy, sz)); the surface stands at about 0.57 x radius) melt into each other like the sheet's pillows, with a
    little lumpiness along the normals; then thinned (Decimate, `keep` of the triangles) - a pile on a roof or a
    counter end, where separate balls read as cotton. Smooth shaded, the snow slot, metre UVs."""
    tag = name.replace(".", " ").replace(" ", "_")
    mb = bpy.data.metaballs.new(tag)
    mb.resolution = res
    mb.render_resolution = res
    mb.threshold = .6
    for e_ in elems:
        c, r, sq = e_[:3]
        el = mb.elements.new()
        if len(e_) > 3:
            el.rotation = e_[3]
        el.type = "ELLIPSOID"
        el.co = c
        el.radius = r
        el.size_x, el.size_y, el.size_z = sq
    tmp = bpy.data.objects.new(tag, mb)
    bpy.context.scene.collection.objects.link(tmp)
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(tmp.evaluated_get(dg))
    bpy.data.objects.remove(tmp, do_unlink=True)
    bpy.data.metaballs.remove(mb)
    me.name = name
    me.calc_normals() if hasattr(me, "calc_normals") else None
    for v in me.vertices:
        q = v.co.copy()
        v.co = q + v.normal * lump * (noise.noise(q * 2.6 + Vector((seed, 1, 2))) + .45 * noise.noise(q * 7.0 + Vector((2, seed, 0))))
    ob = k.new_object(name, me, col(), slots=("snow",))
    ob.data.shade_smooth()
    p.world_uvs(ob)
    if keep < 1:
        d = ob.modifiers.new("Decimate", "DECIMATE")
        d.ratio = keep
    return ob


def peppermint(bm, c, r=.075, h=.035, tilt=(0.0, 0.0), spin=0.0, cols=(0, 1), sides=8, face=None):
    """A round peppermint (or a swirl sweet): a flat disc whose faces alternate two colours like a pinwheel."""
    m = Matrix.Translation(Vector(c)) @ Matrix.Rotation(tilt[0], 4, "X") @ Matrix.Rotation(tilt[1], 4, "Y") @ \
        Matrix.Rotation(spin, 4, "Z")
    if face is not None:        # the disc's face looks out along the horizontal angle `face`, tilted by tilt[0]
        m = Matrix.Translation(Vector(c)) @ Matrix.Rotation(face + math.pi / 2, 4, "Z") @ \
            Matrix.Rotation(math.pi / 2 + tilt[0], 4, "X") @ Matrix.Rotation(spin, 4, "Z")
    top = [bm.verts.new(m @ Vector((r * math.cos(2 * math.pi * i / sides), r * math.sin(2 * math.pi * i / sides), h / 2)))
           for i in range(sides)]
    bot = [bm.verts.new(m @ Vector((r * math.cos(2 * math.pi * i / sides), r * math.sin(2 * math.pi * i / sides), -h / 2)))
           for i in range(sides)]
    ct, cb = bm.verts.new(m @ Vector((0, 0, h / 2 + .003))), bm.verts.new(m @ Vector((0, 0, -h / 2 - .003)))
    for i in range(sides):
        j = (i + 1) % sides
        mat = cols[i % 2]
        bm.faces.new((ct, top[i], top[j])).material_index = mat
        bm.faces.new((cb, bot[j], bot[i])).material_index = mat
        bm.faces.new((top[i], bot[i], bot[j], top[j])).material_index = cols[0]


def gumdrop(bm, c, r, mat):
    """A gumdrop: a sugared dome on a flat foot (6 x 4)."""
    res = bmesh.ops.create_uvsphere(bm, u_segments=6, v_segments=4, radius=1.0)
    for v in res["verts"]:
        q = v.co.copy()
        z = q.z * (1.15 if q.z > 0 else .35)
        v.co = Vector((c[0] + q.x * r, c[1] + q.y * r, c[2] + z * r))
    for f_ in {f_ for v in res["verts"] for f_ in v.link_faces}:
        f_.material_index = mat
        f_.smooth = True


def candy_cane(bm, base, height=.36, hook=.07, r=.022, turn=0.0, cols=(0, 1), sides=5):
    """A candy cane standing at base: a shaft with a hook, striped by alternating colour every 4 cm along it."""
    pts = [Vector((0, 0, height * i / 8)) for i in range(8)]
    for i in range(7):
        a = math.pi * i / 6
        pts.append(Vector((hook - hook * math.cos(a), 0, height + hook * math.sin(a))))
    m = Matrix.Translation(Vector(base)) @ Matrix.Rotation(turn, 4, "Z")
    pts = [m @ q for q in pts]
    rings = []
    for i, q in enumerate(pts):
        a = pts[max(0, i - 1)]
        b = pts[min(len(pts) - 1, i + 1)]
        t_ = (b - a).normalized()
        up = Vector((0, 0, 1)) if abs(t_.z) < .9 else Vector((1, 0, 0))
        s1 = t_.cross(up).normalized()
        s2 = s1.cross(t_).normalized()
        rings.append([bm.verts.new(q + (s1 * math.cos(2 * math.pi * j / sides) + s2 * math.sin(2 * math.pi * j / sides)) * r)
                      for j in range(sides)])
    for i in range(len(rings) - 1):
        for j in range(sides):
            f_ = bm.faces.new((rings[i][j], rings[i][(j + 1) % sides], rings[i + 1][(j + 1) % sides], rings[i + 1][j]))
            f_.material_index = cols[i % 2]
            f_.smooth = True
    bm.faces.new(list(reversed(rings[0]))).material_index = cols[0]
    bm.faces.new(rings[-1]).material_index = cols[0]


def gift(bm, x0, x1, y0, y1, z0, z1, mat, band):
    """A wrapped gift: a box and two ribbon bands crossing over its top (band = the gold's index)."""
    def cube(a, b, c_, d, e, f_, mt):
        res = bmesh.ops.create_cube(bm, size=1.0)
        for v in res["verts"]:
            v.co = Vector((a if v.co.x < 0 else b, c_ if v.co.y < 0 else d, e if v.co.z < 0 else f_))
        for fc in {fc for v in res["verts"] for fc in v.link_faces}:
            fc.material_index = mt
    cube(x0, x1, y0, y1, z0, z1, mat)
    cx, cy, w_ = (x0 + x1) / 2, (y0 + y1) / 2, .025
    cube(cx - w_, cx + w_, y0 - .006, y1 + .006, z0, z1 + .006, band)
    cube(x0 - .006, x1 + .006, cy - w_, cy + w_, z0, z1 + .006, band)


def join(objs, name):
    return k.join([o for o in objs if o is not None], name)


# ------------------------------------------------------------------ A10 #2: the cranberry-striped stall

def stall(kind="berry", seed=2):
    """A10's striped stall (#2 cranberry and cream; #1 the same frame in green when its slot comes): 3.2 m wide, 2.0 m
    deep, counter 1.15 m, eaves 2.8 m, the gable roof's ridge 3.45 m (the snow to 3.85 m) - the sheet's proportions
    (height 1.25 x width). Honey-wood frame: corner posts on feet, a counter with X-braced panels front and sides, a
    plank back wall up to the eaves, a gable roof of striped cloth whose front and back end in a scalloped valance, snow
    over both slopes curling past the eaves, a fir garland with baubles and a bow under the front eave, a wreath with a
    bow on the counter's front, three candy jars on the counter (glass drawn as pale ice, gold lids)."""
    rng = random.Random(seed)
    W, D = 2.9, 1.8
    x0, x1, y0, y1 = -W / 2, W / 2, -D / 2, D / 2
    CT, EAVE, RIDGE, RY = 1.2, 2.8, 3.75, .62
    t = .2
    wood = []
    # posts on small feet
    for x in (x0, x1 - t):
        for y in (y0, y1 - t):
            wood.append(wbox("post", x, x + t, y, y + t, 0, EAVE))
            wood.append(wbox("foot", x - .03, x + t + .03, y - .03, y + t + .03, 0, .1, bev=.01))
    # the counter: top slab, rails, X-braced panels front and sides
    wood.append(wbox("counter top", x0 - .08, x1 + .08, y0 - .1, y1 - .2, CT - .08, CT, vertical=False))
    for z in (.14, CT - .16):
        wood.append(wbox("front rail", x0 + t, x1 - t, y0 + .01, y0 + .1, z, z + .1, vertical=False))
        for x in (x0 + .01, x1 - .1):
            wood.append(wbox("side rail", x, x + .09, y0 + t, y1 - t, z, z + .1, vertical=False))
    # panel boards (vertical) behind the rails
    nb = 7
    for i in range(nb):
        bx0 = x0 + t + (W - 2 * t) * i / nb
        wood.append(wbox("front board", bx0 + .006, bx0 + (W - 2 * t) / nb - .006, y0 + .06, y0 + .1, .2, CT - .12,
                         bev=.006))
    # the X braces: front in two bays, sides in one
    zc0, zc1 = .24, CT - .16
    mid = 0.0
    for xa, xb in ((x0 + t, mid - .05), (mid + .05, x1 - t)):
        wood.append(beam("brace", (xa + .04, y0 + .03, zc0), (xb - .04, y0 + .03, zc1), .07))
        wood.append(beam("brace", (xb - .04, y0 + .03, zc0), (xa + .04, y0 + .03, zc1), .07))
    wood.append(wbox("front muntin", mid - .05, mid + .05, y0 + .01, y0 + .1, .2, CT - .1))
    for x in (x0 - .01, x1 + .01):
        wood.append(wbox("side board", x - .02 if x < 0 else x - .03, x + .03 if x < 0 else x + .02,
                         y0 + t, y1 - t, .2, CT - .12, bev=.006))
        wood.append(beam("side brace", (x, y0 + t + .04, zc0), (x, y1 - t - .04, zc1), .07))
        wood.append(beam("side brace", (x, y1 - t - .04, zc0), (x, y0 + t + .04, zc1), .07))
    # back wall (planks across), the eave beams and the gables
    nb = 9
    for i in range(nb):
        bx0 = x0 + t + (W - 2 * t) * i / nb
        wood.append(wbox("back board", bx0 + .006, bx0 + (W - 2 * t) / nb - .006, y1 - .09, y1 - .03, CT - .3, EAVE,
                         bev=.006))
    # knee braces under the eave beams (the sheet's brackets at the posts' heads), front and sides
    for x, sx in ((x0 + t, 1), (x1 - t, -1)):
        wood.append(beam("knee", (x - sx * .02, y0 + t / 2, EAVE - .5), (x + sx * .42, y0 + t / 2, EAVE + .02), .09))
    for x in (x0 + t / 2, x1 - t / 2):
        for y, sy in ((y0 + t, 1), (y1 - t, -1)):
            wood.append(beam("knee", (x, y - sy * .02, EAVE - .45), (x, y + sy * .38, EAVE + .02), .08))
    for y in (y0, y1 - t):
        wood.append(wbox("eave beam", x0 - .05, x1 + .05, y - .02, y + t + .02, EAVE - .02, EAVE + .14, vertical=False))
    for x in (x0, x1 - t):
        wood.append(wbox("tie beam", x, x + t, y0, y1, EAVE - .02, EAVE + .14, vertical=False))
        # the gable's rafters (the sheet's triangle on the side); the ridge stands towards the back (RY), so the front
        # slope - the one the pond sees - is the long one, as on the sheet
        wood.append(beam("rafter", (x + t / 2, y0 - .02, EAVE + .1), (x + t / 2, RY, RIDGE), .1))
        wood.append(beam("rafter", (x + t / 2, y1 + .02, EAVE + .1), (x + t / 2, RY, RIDGE), .1))
        wood.append(beam("king post", (x + t / 2, RY, EAVE + .1), (x + t / 2, RY, RIDGE - .05), .08))
    wood.append(wbox("ridge", x0 - .05, x1 + .05, RY - .06, RY + .06, RIDGE - .06, RIDGE + .06, vertical=False))
    parts = [join(wood, "ip z4 stall %s wood" % kind)]

    # the roof: striped cloth on both slopes, a scalloped valance at the eaves
    over_x, over_y = .14, .26
    rx0, rx1 = x0 - over_x, x1 + over_x
    stripes = 7
    bm = bmesh.new()
    top = Vector((0, RY, RIDGE + .1))
    slopes = {}
    for side in (-1, 1):
        dy = side * D / 2 - RY
        dz = (EAVE + .16) - (RIDGE + .1)
        e = (abs(dy) + (over_y if side < 0 else .04)) / abs(dy)
        low = top + Vector((0, dy, dz)) * e
        nrm = Vector((0, -dz * side, abs(dy))).normalized()
        slopes[side] = (low, nrm)
        for i in range(stripes):
            xa = rx0 + (rx1 - rx0) * i / stripes
            xb = rx0 + (rx1 - rx0) * (i + 1) / stripes
            mat = i % 2
            rows = 5
            pts = [top.lerp(low, r / rows) + nrm * .08 * math.sin(math.pi * r / rows) for r in range(rows + 1)]
            for r in range(rows):
                v = [bm.verts.new((xa, pts[r].y, pts[r].z)), bm.verts.new((xb, pts[r].y, pts[r].z)),
                     bm.verts.new((xb, pts[r + 1].y, pts[r + 1].z)), bm.verts.new((xa, pts[r + 1].y, pts[r + 1].z))]
                f = bm.faces.new(v if side < 0 else list(reversed(v)))
                f.material_index = mat
            # the valance: a tongue hanging under the front eave, its foot a half round (the sheet's scallops)
            if side > 0:
                continue
            hang = .13
            out = Vector((0, side * .01, 0))
            ring = [Vector((xa, low.y, low.z)) + out, Vector((xb, low.y, low.z)) + out]
            cx = (xa + xb) / 2
            hr = (xb - xa) / 2
            for j in range(7):
                a = math.pi * j / 6
                ring.append(Vector((cx + hr * math.cos(a), low.y, low.z - hang + .02 - hr * .55 * math.sin(a))) + out)
            vs = [bm.verts.new(q) for q in ring]
            f = bm.faces.new(vs if side > 0 else list(reversed(vs)))
            f.material_index = mat
    # the cloth's thickness: solidify
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)     # the rows' seams showed as thin lines
    cloth = {"berry": "cranberry", "mint": "mint"}[kind]
    roof = k.new_object("ip z4 stall %s roof" % kind, bm, col(), slots=(cloth, "stripe"))
    m = roof.modifiers.new("Solidify", "SOLIDIFY")
    m.thickness = .05
    m.offset = -1
    window_uvs(roof, {0}, kind)
    window_uvs(roof, {1}, "cream")
    parts.append(roof)

    # the snow (12-21, the user: "눈을 눈 처럼 해"): one soft heap along the ridge - melted pillows that sit on both
    # slopes, run out past the gable ends and hang a little over them, lumpy along the front - and two small heaps on
    # the counter's ends hanging over its front edge (snow_mass: metaballs, not separate balls)
    lr = random.Random(seed + 9)
    up_f = slopes[-1][1]
    down_f = (slopes[-1][0] - top).normalized()
    el = []
    nx = 9
    for i in range(nx):
        x = rx0 - .08 + (rx1 - rx0 + .16) * i / (nx - 1) + lr.uniform(-.06, .06)
        el.append(((x, RY - .05, RIDGE + .12 + lr.uniform(-.02, .05)), lr.uniform(.72, .8), (1.0, .95, .62)))
        q = top + down_f * lr.uniform(.32, .42) + up_f * .02
        el.append(((x + lr.uniform(-.1, .1), q.y, q.z), lr.uniform(.6, .7), (1.0, .9, .6)))
    for sx in (-1, 1):      # over the gable ends, sagging
        el.append(((sx * (rx1 + .02), RY - .2, RIDGE - .02), .62, (.8, 1.0, .75)))
    for i in range(4):      # a few deeper tongues down the front slope
        x = rx0 + .3 + (rx1 - rx0 - .6) * (i + lr.uniform(-.2, .2)) / 3
        q = top + down_f * lr.uniform(.58, .68) + up_f * .06
        el.append(((x, q.y, q.z), lr.uniform(.44, .52), (1.0, .85, .66)))
    parts.append(snow_mass("ip z4 stall %s roof snow" % kind, el, res=.07, keep=.4, seed=seed, lump=.06))
    el = []
    for sx in (-1, 1):
        xe = sx * (W / 2 - .02)
        el += [((xe - sx * .12, y0 - .02, CT + .02), .36, (1.1, .9, .5)),
               ((xe - sx * .32, y0 + .04, CT + .01), .3, (1.0, .9, .45)),
               ((xe - sx * .1, y0 - .1, CT - .04), .24, (.9, .7, .55))]
    parts.append(snow_mass("ip z4 stall %s counter snow" % kind, el, res=.05, keep=.3, seed=seed + 4, lump=.02))

    # the front garland under the eave with its baubles and bow
    g, gp = garland("ip z4 stall %s garland" % kind, (x0 - .06, y0 - .3, EAVE - .02), (x1 + .06, y0 - .3, EAVE - .02),
                    .1, r=.15, seed=seed)
    parts.append(g)
    parts.append(baubles("ip z4 stall %s garland baubles" % kind,
                         [q + Vector((0, -.13, -.08)) for q in gp[1:-1:2]], .1, seed))
    parts.append(bow("ip z4 stall %s garland bow" % kind, (0, y0 - .45, EAVE - .1), 2.4))
    # the wreath on the counter's front
    parts += wreath("ip z4 stall %s wreath" % kind, (0, y0 - .12, .62), .37, .13, seed=seed + 3)
    # (12-21, the user: "사탕이나 안의 내용물 까지 약간 세팅해") the goods. Both stalls: a shelf on the back wall with
    # three wrapped gifts. Slots of the goods: 0 cranberry, 1 cream, 2 gold, 3 mint, 4 pink (flat windows of the tiles).
    gb = bmesh.new()
    sy0, sy1, sz = y1 - .36, y1 - .09, 1.95
    shelf = wbox("ip z4 stall %s shelf" % kind, x0 + t, x1 - t, sy0, sy1, sz - .05, sz, vertical=False, bev=.008)
    for xa, w_, h_, mat in ((-.85, .3, .26, 0), (-.45, .24, .2, 3), (.55, .34, .3, 1)):
        gift(gb, xa, xa + w_, sy0 + .04, sy0 + .04 + w_ * .9, sz, sz + h_, mat, 2)
    jy = y0 + .45
    if kind != "berry":
        # the sheet's #1: two cream boxes with their lids, a gold cup of candy canes and a little tray of peppermints
        for x, w_, h_ in ((-.95, .6, .3), (-.25, .52, .26)):
            gift(gb, x, x + w_, jy - .2, jy + .2, CT, CT + h_ - .06, 1, 1)
            gift(gb, x - .015, x + w_ + .015, jy - .215, jy + .215, CT + h_ - .07, CT + h_, 1, 1)
        cup = k.lathe([(0, 0), (.1, 0), (.12, .03), (.13, .2), (.115, .2), (.1, .04), (0, .04)], segments=10,
                      close_bottom=True)
        bmesh.ops.translate(cup, verts=cup.verts, vec=Vector((.6, jy - .02, CT)))
        cm = bpy.data.meshes.new("cup")
        cup.to_mesh(cm)
        cup.free()
        for poly in cm.polygons:
            poly.material_index = 2
        gb.from_mesh(cm)
        bpy.data.meshes.remove(cm)
        for i in range(5):
            a = 2 * math.pi * i / 5
            candy_cane(gb, (.6 + .05 * math.cos(a), jy - .02 + .05 * math.sin(a), CT + .04), .32 + .03 * (i % 2), .065,
                       turn=a + .6, cols=(0, 1))
        tray = k.lathe([(0, 0), (.22, 0), (.24, .04), (.22, .045), (0, .02)], segments=10, close_bottom=True)
        bmesh.ops.translate(tray, verts=tray.verts, vec=Vector((1.02, jy - .12, CT)))
        tm = bpy.data.meshes.new("tray")
        tray.to_mesh(tm)
        tray.free()
        for poly in tm.polygons:
            poly.material_index = 2
        gb.from_mesh(tm)
        bpy.data.meshes.remove(tm)
        rr = random.Random(seed + 30)
        for i in range(7):
            a = 2 * math.pi * i / 6
            rad = 0 if i == 6 else .13
            peppermint(gb, (1.02 + rad * math.cos(a), jy - .12 + rad * math.sin(a), CT + .05 + (.02 if i == 6 else 0)),
                       .07, .03, (rr.uniform(-.2, .2), rr.uniform(-.2, .2)), rr.uniform(0, 1))
    else:
        # the sheet's #2: three candy jars. The glass cannot be seen through in the game's opaque slots, so a jar is its
        # glass foot, shoulder and neck (pale ice) round a heap of sweets that shows through the open sides: peppermints
        # (cranberry and cream), gumdrops (cranberry, cream, gold, mint, pink), pink swirls (pink and cream); gold lids.
        rr = random.Random(seed + 30)
        for i, x in enumerate((-.62, 0, .62)):
            g0 = k.lathe([(0, 0), (.23, 0), (.24, .04), (.22, .05), (0, .05)], segments=16, close_bottom=True)
            g1 = k.lathe([(.225, .44), (.19, .5), (.15, .52), (.15, .56), (.135, .56), (.135, .515), (.18, .49),
                          (.21, .44)], segments=16)
            for g in (g0, g1):
                bmesh.ops.translate(g, verts=g.verts, vec=Vector((x, jy, CT)))
                gm = bpy.data.meshes.new("glass")
                g.to_mesh(gm)
                g.free()
                for poly in gm.polygons:
                    poly.material_index = 5
                    poly.use_smooth = True
                gb.from_mesh(gm)
                bpy.data.meshes.remove(gm)
            lid = k.lathe([(0, 0), (.16, 0), (.17, .05), (.08, .08), (.08, .12), (.1, .15), (.06, .19), (0, .2)],
                          segments=12, close_bottom=True)
            bmesh.ops.translate(lid, verts=lid.verts, vec=Vector((x, jy, CT + .56)))
            lm = bpy.data.meshes.new("lid")
            lid.to_mesh(lm)
            lid.free()
            for poly in lm.polygons:
                poly.material_index = 2
                poly.use_smooth = True
            gb.from_mesh(lm)
            bpy.data.meshes.remove(lm)
            # the heap inside: an inner core (so nothing shows through between the sweets) and an outer shell of sweets
            core = k.lathe([(0, .06), (.12, .06), (.12, .4), (0, .4)], segments=6, close_bottom=True)
            bmesh.ops.translate(core, verts=core.verts, vec=Vector((x, jy, CT)))
            cm = bpy.data.meshes.new("core")
            core.to_mesh(cm)
            core.free()
            for poly in cm.polygons:
                poly.material_index = 1
            gb.from_mesh(cm)
            bpy.data.meshes.remove(cm)
            for layer in range(5):
                z = CT + .1 + .07 * layer
                n_ = 7 if layer < 4 else 3
                for j in range(n_):
                    a = 2 * math.pi * (j + .5 * (layer % 2)) / n_
                    rad = .15 if layer < 4 else .07
                    c = (x + rad * math.cos(a), jy + rad * math.sin(a), z)
                    if i == 1:
                        gumdrop(gb, c, .065, (0, 1, 2, 3, 4)[(j + layer) % 5])
                    else:
                        cols = (0, 1) if i == 0 else (4, 1)
                        peppermint(gb, c, .072, .03, (rr.uniform(-.25, .25), 0.0), rr.uniform(0, 3), cols, face=a)
    for poly in gb.faces:
        poly.smooth = True
    goods = k.new_object("ip z4 stall %s goods" % kind, gb, col(),
                         slots=("cranberry", "stripe", "gold", "mint", "stripe", "ice"))
    p.world_uvs(goods)
    window_uvs(goods, {0}, "berry")
    window_uvs(goods, {1}, "cream")
    window_uvs(goods, {3}, "mint")
    window_uvs(goods, {4}, "pink")
    parts += [shelf, goods]
    return parts


# ------------------------------------------------------------------ A09: the snowy fir (large; the small one is it scaled)

def skirt(bm, apex, z_edge, R, M, phase, mat, droop, seed, curl=0.0, under=True, valley=.78):
    """One tier of a fir (or its snow): a cone skirt from `apex` (z) down to an edge at z_edge, radius R, with M branch
    tips (the edge scalloped: tips out to R and drooping `droop` lower, valleys at valley x R). curl > 0 adds a lip ring
    that rolls over and down the edge (snow's pillowy rim). under: a shallow underside back to the trunk."""
    rng = random.Random(seed)
    top = bm.verts.new((0, 0, apex))
    fr = [.35, .7, 1.0] + ([1.06] if curl else [])
    rings = []
    n = 2 * M
    jit = [rng.uniform(-.08, .08) for _ in range(n)]
    for fi, fv in enumerate(fr):
        ring = []
        for kk in range(n):
            a = phase + math.pi * kk / M + jit[kk] * .3
            tip = kk % 2 == 0
            ff = min(fv, 1.0)
            rr = R * ff * (1.0 if tip else (1 - (1 - valley) * ff ** 2)) * (1 + jit[kk])
            z = apex - (apex - z_edge) * ff ** 1.15 - (droop * ff ** 3 if tip else 0.0)
            if fv > 1.0:            # the rolled lip: a little further out, well down
                rr *= 1.0 + (fv - 1.0) * .6
                z -= curl
            q = Vector((rr * math.cos(a), rr * math.sin(a), z))
            q += Vector((noise.noise(q * 1.7 + Vector((seed, 0, 0))), noise.noise(q * 1.7 + Vector((0, seed, 0))), 0)) * .06 * R
            ring.append(bm.verts.new(q))
        rings.append(ring)
    for kk in range(n):
        f_ = bm.faces.new((top, rings[0][kk], rings[0][(kk + 1) % n]))
        f_.material_index = mat
        f_.smooth = True
    for i in range(len(rings) - 1):
        for kk in range(n):
            f_ = bm.faces.new((rings[i][kk], rings[i + 1][kk], rings[i + 1][(kk + 1) % n], rings[i][(kk + 1) % n]))
            f_.material_index = mat
            f_.smooth = True
    if under:
        bot = bm.verts.new((0, 0, z_edge + .3 * (apex - z_edge)))
        for kk in range(n):
            f_ = bm.faces.new((bot, rings[-1][(kk + 1) % n], rings[-1][kk]))
            f_.material_index = mat
            f_.smooth = True


def fir(seed=7, H=8.0, tiers=8, R0=2.5):
    """A09's large fir, H tall: a short trunk, `tiers` drooping tiers of needles (scalloped branch tips) and, on every
    branch, a long paw of snow lying along it and bending down at its tip - the paws of a tier melt into one lobed
    cushion (snow_mass), the green showing at the tips, between the paws and underneath (the sheet). Laid round the ring
    at several scales (A09's small fir is this one at about half)."""
    from mathutils import Quaternion
    rng = random.Random(seed)
    bm = bmesh.new()
    trunk = k.lathe([(0, 0), (.34, 0), (.27, .2), (.23, .9), (.14, 2.2), (0, 2.2)], segments=7, close_bottom=True)
    tm = bpy.data.meshes.new("trunk")
    trunk.to_mesh(tm)
    trunk.free()
    for poly in tm.polygons:
        poly.material_index = 1
    bm.from_mesh(tm)
    bpy.data.meshes.remove(tm)
    z0 = 1.35
    step = (H - z0 - 1.0) / tiers
    paws = []
    for i in range(tiers):
        t_ = i / (tiers - 1)
        R = R0 * (1 - .8 * t_ ** .95) + .22
        z_edge = z0 + step * i
        # (the sheet's tiers are shelves: near-flat branches drooping at their tips, stacked with a gap between)
        apex = z_edge + .42 * R + (.7 if i == tiers - 1 else 0)
        M = max(5, int(round(10 - 5 * t_)))
        ph = rng.uniform(0, math.pi)
        skirt(bm, apex, z_edge, R, 2 * M, ph, 0, .22 * R / R0 + .08, seed + i, valley=.86)
        slope = math.atan2(apex - z_edge, R)
        for kk in range(M):
            a = ph + 2 * math.pi * kk / M + rng.uniform(-.12, .12)
            L = R * rng.uniform(.8, .92)
            for part, (f0, sc, tilt) in enumerate(((.55, 1.0, .1), (.86, .62, .55))):
                rr = L * f0
                size = R * .56 * sc
                half = .57 * size * .38
                # on the green: the cone's surface there, the paw's half thickness above it
                z = apex - (apex - z_edge) * (rr / R) ** 1.15 + half * .85 / math.cos(slope)
                q = Quaternion((0, 0, 1), a) @ Quaternion((0, 1, 0), slope + tilt)
                paws.append((i, ((rr * math.cos(a), rr * math.sin(a), z), size, (1.0, .9, .38), q)))
    # the dark core between the shelves
    core = k.lathe([(0, z0), (R0 * .38, z0 + .2), (.25, H - 1.2), (0, H - .6)], segments=6)
    cm = bpy.data.meshes.new("core")
    core.to_mesh(cm)
    core.free()
    bm.from_mesh(cm)
    bpy.data.meshes.remove(cm)
    # a cap of snow on the leader
    paws.append((tiers, ((0, 0, H - .75), .7, (.55, .55, 1.0))))
    ob = k.new_object("ip z4 fir green", bm, col(), slots=("needles", "wood"))
    p.world_uvs(ob)
    window_uvs(ob, {1}, "wood")
    # each shelf's snow is its own heap (metaballs of one heap melt together: one heap for the whole tree ran the
    # shelves into a single white mass)
    heaps = [snow_mass("ip z4 fir snow t%d" % i, [e for j, e in paws if j == i], res=.12, keep=.2, seed=seed + i,
                       lump=.04) for i in range(tiers + 1)]
    return [join([ob] + heaps, "ip z4 fir")]


# ------------------------------------------------------------------ A10 #3 - #6: gingerbread shop, cocoa cart, candy cane, lamp

def lathe_into(bm, prof, at, mat, segments=12, close_bottom=True, close_top=False, smooth=True, rot=None):
    """A turned piece (k.lathe) added to bm at `at` (optionally turned by the 4x4 `rot` first), all of material `mat`."""
    t_ = k.lathe(prof, segments=segments, close_bottom=close_bottom, close_top=close_top)
    if rot is not None:
        t_.transform(rot)
    bmesh.ops.translate(t_, verts=t_.verts, vec=Vector(at))
    me = bpy.data.meshes.new("lathe tmp")
    t_.to_mesh(me)
    t_.free()
    for poly in me.polygons:
        poly.material_index = mat
        poly.use_smooth = smooth
    bm.from_mesh(me)
    bpy.data.meshes.remove(me)


def cube_into(bm, x0, x1, y0, y1, z0, z1, mat, m=None):
    res = bmesh.ops.create_cube(bm, size=1.0)
    for v in res["verts"]:
        v.co = Vector((x0 if v.co.x < 0 else x1, y0 if v.co.y < 0 else y1, z0 if v.co.z < 0 else z1))
        if m is not None:
            v.co = m @ v.co
    for f_ in {f_ for v in res["verts"] for f_ in v.link_faces}:
        f_.material_index = mat


def wave(a, b, amp, n, up=Vector((0, 0, 1)), phase=0.0, steps=6):
    """Points of a scalloped line from a to b: n half-round waves of height amp towards -up (icing drips)."""
    a, b = Vector(a), Vector(b)
    pts = []
    tot = n * steps
    for i in range(tot + 1):
        t_ = i / tot
        pts.append(a.lerp(b, t_) - up * amp * abs(math.sin(math.pi * n * t_ + phase)))
    return pts


def squiggle(a, b, amp, n, side, steps=6):
    """A piped icing squiggle from a to b: n full waves of amplitude amp across `side`."""
    a, b, side = Vector(a), Vector(b), Vector(side)
    tot = n * steps
    return [a.lerp(b, i / tot) + side * amp * math.sin(2 * math.pi * n * i / tot) for i in range(tot + 1)]


def slab_xz(bm, outline, y, T, mat):
    """A slab of thickness T (y .. y+T) from an outline in the xz plane (a wall with an arched hole, a gable)."""
    g = k.prism(outline, 0, T)
    bmesh.ops.rotate(g, verts=g.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, "X"))
    bmesh.ops.translate(g, verts=g.verts, vec=Vector((0, y + T, 0)))
    me = bpy.data.meshes.new("slab tmp")
    g.to_mesh(me)
    g.free()
    for poly in me.polygons:
        poly.material_index = mat
    bm.from_mesh(me)
    bpy.data.meshes.remove(me)


def arch_pts(x0, x1, zs, rise, n=10):
    cx, hw = (x0 + x1) / 2, (x1 - x0) / 2
    return [(cx - hw * math.cos(math.pi * i / n), zs + rise * math.sin(math.pi * i / n)) for i in range(n + 1)]


def merge_slots(ob, keep):
    """After the UV windows are drawn: faces of the extra slots (same material, other window) go back to slot 0 and
    the extra slots are dropped (one draw call)."""
    for poly in ob.data.polygons:
        if poly.material_index >= keep:
            poly.material_index = 0
    while len(ob.data.materials) > keep:
        ob.data.materials.pop()


def gingerbread(seed=3):
    """A10 #3, the gingerbread shop: 2.4 x 2.0 m, walls 2.55 m, a steep gable to the front (ridge 4.35 m). Gingerbread
    walls (a deep honey brown), an arched serving hatch with a wooden counter and planked inside, white icing piped round
    the hatch (straight frame + squiggles), down the corners, along the foot and over the ledge, a panel with a scroll,
    the round gable window with its cross, an arched side window; the roof is rows of scalloped shingles each edged in
    icing, its front edges and eaves dripping with icing; a big wreath over the hatch; snow along the ridge."""
    W, D, WH, RID = 2.4, 2.0, 2.55, 4.35
    x0, x1, y0, y1 = -W / 2, W / 2, -D / 2, D / 2
    gb = bmesh.new()       # 0 gingerbread, 1 icing, 2 pane (ice), 3 planks inside, 4 shingles (light)
    T = .14
    hx, hz0, hz1, rise = .74, 1.1, 2.0, .34
    cube_into(gb, x0, x1, y1 - T, y1, 0, WH, 0)
    cube_into(gb, x0, x0 + T, y0, y1, 0, WH, 0)
    cube_into(gb, x1 - T, x1, y0, y1, 0, WH, 0)
    slab_xz(gb, [(x0, 0), (x1, 0), (x1, hz0), (x0, hz0)], y0, T, 0)
    slab_xz(gb, [(x0, hz0), (-hx, hz0), (-hx, WH), (x0, WH)], y0, T, 0)
    slab_xz(gb, [(hx, hz0), (x1, hz0), (x1, WH), (hx, WH)], y0, T, 0)
    slab_xz(gb, [(-hx, WH)] + list(reversed(arch_pts(-hx, hx, hz1, rise))) + [(hx, WH)], y0, T, 0)
    for yy in (y0, y1 - T):
        slab_xz(gb, [(x0 - .02, WH), (x1 + .02, WH), (0, RID - .05)], yy, T, 0)
    cube_into(gb, x0 + T, x1 - T, y0 + T, y1 - T, 0, hz0, 3)                 # the counter inside
    cube_into(gb, -hx - .02, hx + .02, y0 - .02, y0 + T + .25, hz0 - .05, hz0, 3)
    cube_into(gb, x0 + T, x1 - T, y1 - T - .02, y1 - T, hz0, WH, 3)          # planked back, inside
    for xx in (x0 + T, x1 - T - .02):
        cube_into(gb, xx, xx + .02, y0 + T, y1 - T, hz0, WH, 3)
    # the roof: a slab per side, scalloped shingle rows on it, each row edged in icing
    ov, ovb = .26, .12
    roof_el = []
    for sx in (-1, 1):
        a = Vector((0, 0, RID))
        e = Vector((sx * (W / 2 + ov), 0, WH - .18))
        d = (e - a).normalized()
        nrm = Vector((sx * abs(d.z), 0, abs(d.x))).normalized()
        ya, yb = y0 - ov, y1 + ovb
        quad = [a + Vector((0, ya, 0)), e + Vector((0, ya, 0)), e + Vector((0, yb, 0)), a + Vector((0, yb, 0))]
        vs = [gb.verts.new(q) for q in quad] + [gb.verts.new(q + nrm * .1) for q in quad]
        for f_ in ((0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)):
            fc = gb.faces.new([vs[i] for i in f_] if sx > 0 else [vs[i] for i in reversed(f_)])
            fc.material_index = 0
        rows, nsc, st = 5, 4, 8
        span = (e - a).length
        for r in range(rows):
            ta, tb = (r / rows) * span - .03, ((r + 1) / rows) * span + .02
            top, edge = [], []
            for j in range(nsc * st + 1):
                yy = ya + .03 + (yb - ya - .06) * j / (nsc * st)
                bulge = .24 * abs(math.sin(math.pi * (j / st + .5 * (r % 2)))) ** .6
                top.append(gb.verts.new(a + d * max(ta, 0) + Vector((0, yy, 0)) + nrm * .11))
                edge.append(a + d * (tb - .24 + bulge) + Vector((0, yy, 0)) + nrm * .17)
            ev = [gb.verts.new(q) for q in edge]
            lo = [gb.verts.new(q - nrm * .06) for q in edge]
            for j in range(len(top) - 1):
                for (p_, q_) in ((top, ev), (ev, lo)):
                    fc = gb.faces.new((p_[j], q_[j], q_[j + 1], p_[j + 1]) if sx > 0 else (p_[j + 1], q_[j + 1], q_[j], p_[j]))
                    fc.material_index = 4
            tube(gb, [q + nrm * .005 for q in edge], .035, 5, 1)
        # thick snow-icing along the front edge and the eave, dripping (one soft heap with the ridge's snow)
        for i in range(14):
            q = a.lerp(e, i / 13) + Vector((0, ya + .02, 0)) + nrm * .1
            roof_el.append((tuple(q), .24, (1.05, 1.0, .85)))
            if i % 2 == 1 and i < 13:
                roof_el.append((tuple(q + Vector((0, -.03, -.17))), .14, (.85, .85, 1.35)))
        for i in range(13):
            q = e + Vector((0, ya + (yb - ya) * i / 12, 0)) + nrm * .08
            roof_el.append((tuple(q), .2, (1.0, 1.05, .85)))
            if i % 2 == 0:
                roof_el.append((tuple(q + Vector((sx * .04, 0, -.16))), .12, (.85, .85, 1.35)))
    # icing on the walls
    yf = y0 - .025
    tube(gb, [(-hx, yf, hz0), (-hx, yf, hz1)] + [(x_, yf, z_) for x_, z_ in arch_pts(-hx, hx, hz1, rise)] +
         [(hx, yf, hz1), (hx, yf, hz0)], .065, 6, 1)
    for sx in (-1, 1):
        xx = sx * (hx + .17)
        tube(gb, squiggle((xx, yf, hz0 + .08), (xx, yf, hz1 + .25), .07, 4, (1, 0, 0)), .045, 5, 1)
        tube(gb, squiggle((sx * (W / 2 - .03), yf, .12), (sx * (W / 2 - .03), yf, WH - .05), .035, 9, (1, 0, 0)), .04, 4, 1)
        tube(gb, squiggle((sx * (W / 2 + .025), y0 + .03, .12), (sx * (W / 2 + .025), y0 + .03, WH - .05), .035, 9, (0, 1, 0)),
             .04, 4, 1)
    cube_into(gb, -hx - .14, hx + .14, y0 - .17, y0 + .02, hz0 - .12, hz0 - .04, 0)        # the ledge (iced below)
    tube(gb, wave((x0, y0 - .03, .1), (x1, y0 - .03, .1), .06, 9), .05, 5, 1)               # along the foot
    tube(gb, wave((x0 + .1, yf, hz0 - .2), (x1 - .1, yf, hz0 - .2), .04, 12), .025, 4, 1)   # under the ledge
    hz_ = .55                      # the panel: a heart between two S-scrolls curling out, dots between
    tube(gb, [(.014 * 16 * math.sin(t_) ** 3, yf, hz_ + .06 + .014 * (13 * math.cos(t_) - 5 * math.cos(2 * t_) -
               2 * math.cos(3 * t_) - math.cos(4 * t_))) for t_ in (2 * math.pi * i / 26 for i in range(26))],
         .035, 4, 1, closed=True)
    for sx in (-1, 1):
        sc_ = [(sx * (.3 + .5 * u), yf, hz_ - .04 + .16 * math.sin(2 * math.pi * u)) for u in (i / 16 for i in range(17))]
        cx_, cz_ = sx * .8, hz_ + .13
        for i in range(1, 15):
            th_ = -math.pi / 2 + 1.7 * math.pi * i / 14
            rr_ = .17 * (1 - .55 * i / 14)
            sc_.append((cx_ + sx * rr_ * math.cos(th_), yf, cz_ + rr_ * math.sin(th_)))
        tube(gb, sc_, .035, 4, 1)
        for (dx_, dz_) in ((.36, .3), (1.05, .32), (1.02, -.25)):
            res = bmesh.ops.create_uvsphere(gb, u_segments=6, v_segments=4, radius=.035)
            for v in res["verts"]:
                v.co += Vector((sx * dx_, yf, hz_ + dz_))
            for f_ in {f_ for v in res["verts"] for f_ in v.link_faces}:
                f_.material_index = 1
    cz = WH + .95
    tube(gb, [(.27 * math.cos(2 * math.pi * i / 16), yf, cz + .27 * math.sin(2 * math.pi * i / 16)) for i in range(16)],
         .055, 5, 1, closed=True)
    tube(gb, [(-.25, yf, cz), (.25, yf, cz)], .035, 4, 1)
    tube(gb, [(0, yf, cz - .25), (0, yf, cz + .25)], .035, 4, 1)
    cube_into(gb, -.25, .25, y0 - .005, y0 + .02, cz - .25, cz + .25, 2)
    for sx in (-1, 1):             # dots and curls on the gable
        res = bmesh.ops.create_uvsphere(gb, u_segments=6, v_segments=4, radius=.05)
        for v in res["verts"]:
            v.co += Vector((sx * .42, yf, cz - .05))
        for f_ in {f_ for v in res["verts"] for f_ in v.link_faces}:
            f_.material_index = 1
        tube(gb, [(sx * (.6 + .1 * math.cos(2.2 * math.pi * i / 10)), yf, cz - .5 + .1 * math.sin(2.2 * math.pi * i / 10) - .01 * i)
                  for i in range(11)], .022, 4, 1)
    # the side window (east wall): an arch, its cross and pane
    sy0, sy1, sz0, sz1 = -.4, .4, 1.05, 1.8
    xs = x1 + .02
    arch = [(xs, sy0, sz0), (xs, sy0, sz1)] + [(xs, -.4 * math.cos(math.pi * i / 8), sz1 + .4 * math.sin(math.pi * i / 8))
                                               for i in range(1, 8)] + [(xs, sy1, sz1), (xs, sy1, sz0)]
    tube(gb, arch, .05, 5, 1)
    tube(gb, [(xs + .01, 0, sz0), (xs + .01, 0, sz1 + .38)], .035, 4, 1)
    tube(gb, [(xs + .01, sy0, 1.55), (xs + .01, sy1, 1.55)], .035, 4, 1)
    cube_into(gb, xs - .14, xs + .04, sy0 - .08, sy1 + .08, sz0 - .1, sz0 - .03, 0)          # its sill (snow on it)
    cube_into(gb, x1 - .005, x1 + .015, sy0, sy1, sz0, sz1 + .2, 2)
    for f_ in gb.faces:
        f_.smooth = f_.material_index == 1
    ob = k.new_object("ip z4 gingerbread", gb, col(), slots=("ginger", "snow", "ice", "wood", "wood"))
    p.world_uvs(ob)
    window_uvs(ob, {4}, "wood")
    for poly in ob.data.polygons:       # the shingles' honey window and the planks inside share the wood slot
        if poly.material_index == 4:
            poly.material_index = 3
    ob.data.materials.pop()
    parts = [ob]
    parts += wreath("ip z4 gingerbread wreath", (0, y0 - .14, 2.5), .43, .14, seed=seed, bow_size=2.0)
    for i in range(9):
        yy = y0 - ov + (D + ov + ovb) * i / 8
        roof_el.append(((0, yy, RID - .02), .46, (.95, 1.0, .5)))
    roof_el.append(((0, y0 - ov + .02, RID - .1), .36, (1.0, .75, .85)))
    parts.append(snow_mass("ip z4 gingerbread snow", roof_el, res=.06, keep=.3, seed=seed, lump=.025))
    el = []
    for i in range(11):
        x_ = -hx - .1 + (2 * hx + .2) * i / 10
        el.append(((x_, y0 - .1, hz0 + .02), .3, (1.0, 1.0, .65)))
        if i % 2 == 1:
            el.append(((x_, y0 - .22, hz0 - .14), .13, (.9, .9, 1.3)))
    for i in range(6):
        el.append(((xs - .04, sy0 - .05 + (sy1 - sy0 + .1) * i / 5, sz0 - .01), .15, (1.2, 1.0, .5)))
    parts.append(snow_mass("ip z4 gingerbread ledge snow", el, res=.045, keep=.35, seed=seed + 1, lump=.015))
    return [join(parts, "ip z4 gingerbread")]


def wheel(bm, c, R, spokes=8, rim_mat=0, hub_mat=1):
    """A cart wheel standing in the xz plane at c: a wooden rim, spokes, a gold hub."""
    c = Vector(c)
    s = 1 if c.y > 0 else -1
    rot = Matrix.Rotation(math.radians(-90 * s), 4, "X")
    # a broad rim of square-ish section (the sheet's thick wooden tyre)
    lathe_into(bm, [(R - .08, -.05), (R - .01, -.055), (R + .02, -.035), (R + .025, 0), (R + .02, .035), (R - .01, .055),
                    (R - .08, .05), (R - .08, -.05)], c, rim_mat, 22, close_bottom=False, rot=rot)
    for i in range(spokes):
        a = 2 * math.pi * i / spokes + math.pi / spokes
        tube(bm, [c, c + Vector((R * .93 * math.cos(a), 0, R * .93 * math.sin(a)))], .035, 5, rim_mat)
    lathe_into(bm, [(0, -.05), (.13, -.05), (.14, -.01), (.12, .05), (.08, .1), (.03, .12), (0, .125)], c, hub_mat, 12,
               rot=rot)


def cocoa_cart(seed=4):
    """A10 #4, the cocoa cart: a wooden cart 1.7 x 0.9 m on four spoked wheels (radius 0.4) with gold hubs and a
    pulling handle, square posts with knee braces holding a striped cranberry-and-cream awning (scalloped front) under a
    thick pillow of snow; on the board a big pot (copper drawn in gold) with lid, knob and ring handles, four cream
    mugs with cranberry rims, snow heaped on the board's corners; a garland with baubles and a bow along its front."""
    gb = bmesh.new()      # 0 wood, 1 gold, 2 cream, 3 cranberry
    L, Wd = 1.7, .9
    x0, x1, y0, y1 = -L / 2, L / 2, -Wd / 2, Wd / 2
    zb0, zb1 = .55, 1.05
    cube_into(gb, x0, x1, y0, y1, zb0, zb1, 0)
    for zz in (zb0, zb1 - .08):
        cube_into(gb, x0 - .03, x1 + .03, y0 - .03, y1 + .03, zz, zz + .08, 0)
    for xx in (x0, x1):
        cube_into(gb, xx - .03, xx + .03, y0 - .04, y0 + .04, zb0, zb1, 0)
    cube_into(gb, x0 - .07, x1 + .07, y0 - .07, y1 + .07, zb1, zb1 + .06, 0)
    zt = zb1 + .06
    ptop = 2.05
    for xx in (x0 + .02, x1 - .02):
        for yy in (y0 + .02, y1 - .02):
            cube_into(gb, xx - .055, xx + .055, yy - .055, yy + .055, zt, ptop, 0)
        tube(gb, [(xx, y0 - .02, ptop - .3), (xx, y0 + .2, ptop - .04)], .03, 4, 0)
        sx = 1 if xx > 0 else -1
        tube(gb, [(xx, y0 + .02, ptop - .32), (xx - sx * .25, y0 + .02, ptop - .04)], .03, 4, 0)
    for yy in (y0 + .02, y1 - .02):
        cube_into(gb, x0 - .08, x1 + .08, yy - .05, yy + .05, ptop - .1, ptop, 0)
    for xx in (x0 + .02, x1 - .02):
        cube_into(gb, xx - .05, xx + .05, y0 - .08, y1 + .08, ptop - .1, ptop, 0)
    for xx in (x0 + .35, x1 - .35):
        for yy in (y0 - .08, y1 + .08):
            wheel(gb, (xx, yy, .4), .4, rim_mat=0, hub_mat=1)
    # the handle (east end): two arms and a turned grip
    for yy in (y0 + .18, y1 - .18):
        tube(gb, [(x1, yy, .8), (x1 + .6, yy, .9)], .035, 5, 0)
    tube(gb, [(x1 + .62, y0 + .1, .9), (x1 + .62, y1 - .1, .9)], .055, 8, 0)
    for yy in (y0 + .08, y1 - .08):
        res = bmesh.ops.create_uvsphere(gb, u_segments=8, v_segments=5, radius=.075)
        for v in res["verts"]:
            v.co += Vector((x1 + .62, yy, .9))
        for f_ in {f_ for v in res["verts"] for f_ in v.link_faces}:
            f_.material_index = 0
    # the pot, lid, knob and ring handles
    px, py = -.4, .03
    lathe_into(gb, [(0, 0), (.2, 0), (.3, .06), (.37, .2), (.36, .34), (.29, .45), (.31, .48), (.31, .51), (0, .51)],
               (px, py, zt), 4, 16)
    lathe_into(gb, [(0, 0), (.31, 0), (.28, .06), (.17, .14), (.06, .16), (.05, .19), (0, .19)], (px, py, zt + .51), 4, 16)
    res = bmesh.ops.create_uvsphere(gb, u_segments=8, v_segments=5, radius=.055)
    for v in res["verts"]:
        v.co += Vector((px, py, zt + .76))
    for f_ in {f_ for v in res["verts"] for f_ in v.link_faces}:
        f_.material_index = 4
    for sx in (-1, 1):
        tube(gb, [(px + sx * (.35 + .08 + .08 * math.cos(2 * math.pi * i / 10)), py, zt + .36 + .08 * math.sin(2 * math.pi * i / 10))
                  for i in range(10)], .018, 4, 4, closed=True)
    # mugs: three on the board, one on them
    for (mx, my, mz) in ((.18, -.12, 0), (.45, -.12, 0), (.42, .16, 0), (.33, -.1, .235)):
        z_ = zt + mz
        lathe_into(gb, [(0, 0), (.115, 0), (.12, .23), (.103, .23), (.098, .03), (0, .03)], (mx, my, z_), 2, 14)
        lathe_into(gb, [(.118, .18), (.128, .18), (.128, .236), (.118, .236), (.118, .18)], (mx, my, z_), 3, 14,
                   close_bottom=False)
        tube(gb, [(mx + .12 + .075 * math.sin(math.pi * j / 6), my, z_ + .12 + .06 * math.cos(math.pi * j / 6)) for j in range(7)],
             .02, 5, 2)
    # the awning: sloping down to the front, striped, scalloped along its front, a little edge at the back
    ax0, ax1, ay0, ay1 = x0 - .18, x1 + .18, y0 - .3, y1 + .14
    zf, zb_ = ptop + .02, ptop + .32
    stripes = 6
    for i in range(stripes):
        xa = ax0 + (ax1 - ax0) * i / stripes
        xb = ax0 + (ax1 - ax0) * (i + 1) / stripes
        mat = 3 if i % 2 == 0 else 2
        prev = None
        for j in range(6):
            t_ = j / 5
            yy = ay0 + (ay1 - ay0) * t_
            zz = zf + (zb_ - zf) * t_ + .05 * math.sin(math.pi * t_)
            row = (gb.verts.new((xa, yy, zz)), gb.verts.new((xb, yy, zz)))
            if prev:
                gb.faces.new((prev[0], prev[1], row[1], row[0])).material_index = mat
            prev = row
        cx, hr = (xa + xb) / 2, (xb - xa) / 2
        pts = [(xb, ay0, zf), (xa, ay0, zf)] + [(cx - hr * math.cos(math.pi * j / 6), ay0, zf - .08 - hr * .6 * math.sin(math.pi * j / 6))
                                              for j in range(7)]
        vs = [gb.verts.new(q) for q in pts]
        gb.faces.new(vs).material_index = mat
    for f_ in gb.faces:
        f_.smooth = f_.material_index in (1, 2, 4)
    ob = k.new_object("ip z4 cocoa cart", gb, col(), slots=("wood", "gold", "stripe", "cranberry", "copper"))
    sol = ob.modifiers.new("Solidify", "SOLIDIFY")
    sol.thickness = .025
    p.world_uvs(ob)
    window_uvs(ob, {2}, "cream")
    window_uvs(ob, {3}, "berry")
    # the awning's red stripes are the sheet's pinkish red: the stripe tile's pink band (slot 2, 'pink' window)
    me = ob.data
    pu, pv = window("pink")
    awn = [poly for poly in me.polygons if poly.material_index == 3 and poly.center.z > 1.9]
    for poly in awn:
        poly.material_index = 2
        for li in poly.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            me.uv_layers[0].data[li].uv = (pu + .004 * math.sin(co.x * 3.1), pv + .004 * math.sin(co.y * 2.7))
    parts = [ob]
    g, gp = garland("ip z4 cocoa cart garland", (x0 + .02, y0 - .1, zb1 - .04), (x1 - .02, y0 - .1, zb1 - .04), .1,
                    r=.12, n=18, seed=seed)
    parts.append(g)
    parts.append(baubles("ip z4 cocoa cart baubles", [q + Vector((0, -.1, -.07)) for q in gp[1:-1:2]], .075, seed))
    parts.append(bow3d("ip z4 cocoa cart bow", (0, y0 - .24, zb1 - .08), 1.05, seed=seed))
    el = []
    for i in range(6):
        xx = (ax0 + .2 + (ax1 - ax0 - .4) * i / 5) * .95
        for j, t_ in enumerate((.28, .74)):
            yy = ay0 + (ay1 - ay0) * t_
            zz = zf + (zb_ - zf) * t_ + .05 * math.sin(math.pi * t_) + .05
            el.append(((xx, yy, zz), .44, (1.0, 1.15, .75)))
        el.append(((xx, ay0 + .06, zf + .1), .34, (1.0, 1.0, .6)))
    parts.append(snow_mass("ip z4 cocoa cart snow", el, res=.06, keep=.35, seed=seed, lump=.035))
    el = [((sx * (L / 2 - .02), y0 - .02, zt + .03), .3, (1.0, 1.0, .55)) for sx in (-1, 1)]
    parts.append(snow_mass("ip z4 cocoa cart board snow", el, res=.04, keep=.4, seed=seed + 1, lump=.02))
    return [join(parts, "ip z4 cocoa cart")]


def candy_cane_post(seed=5):
    """A10 #5, the candy-cane post: a thick cane (radius 0.24) 3.5 m high, cranberry and cream in a wide spiral, its
    hook to the right, a cushion of snow on the hook, on an eight-sided stone plinth with snow round its foot."""
    gb = bmesh.new()       # 0 cranberry, 1 cream, 2 stone
    r, base, H, hook = .24, .45, 2.75, .5
    path = [Vector((0, 0, base - .02 + (H - base + .02) * i / 44)) for i in range(45)]
    for i in range(1, 29):
        a = math.pi * i / 28
        path.append(Vector((hook - hook * math.cos(a), 0, H + hook * math.sin(a))))
    for i in range(1, 4):
        path.append(Vector((2 * hook, 0, H - .07 * i)))
    for dz, f_ in ((.07, .85), (.05, .55)):
        path.append(path[-1] + Vector((0, 0, -dz)))
    rad = [r] * (len(path) - 2) + [r * .85, r * .55]
    along = [0.0]
    for a_, b_ in zip(path, path[1:]):
        along.append(along[-1] + (b_ - a_).length)
    sides, pitch = 16, 1.05
    rings = []
    for i, q in enumerate(path):
        t_ = (path[min(len(path) - 1, i + 1)] - path[max(0, i - 1)]).normalized()
        s1 = t_.cross(Vector((0, 1, 0))).normalized()
        s2 = s1.cross(t_).normalized()
        tw = -2 * math.pi * along[i] / pitch       # the rings turn along the cane: each column of faces is a helix
        rings.append([gb.verts.new(q + (s1 * math.cos(tw + 2 * math.pi * j / sides) +
                                        s2 * math.sin(tw + 2 * math.pi * j / sides)) * rad[i]) for j in range(sides)])
    for i in range(len(rings) - 1):
        for j in range(sides):
            f_ = gb.faces.new((rings[i][j], rings[i][(j + 1) % sides], rings[i + 1][(j + 1) % sides], rings[i + 1][j]))
            f_.material_index = 0 if j < sides // 2 else 1
            f_.smooth = True
    gb.faces.new(list(reversed(rings[0]))).material_index = 1
    end = gb.faces.new(rings[-1])
    end.material_index = 1
    lathe_into(gb, [(0, 0), (.5, 0), (.5, base - .05), (.46, base), (0, base)], (0, 0, 0), 2, 8, smooth=False,
               rot=Matrix.Rotation(math.radians(22.5), 4, "Z"))
    ob = k.new_object("ip z4 candy cane", gb, col(), slots=("cranberry", "stripe", "stone"))
    p.world_uvs(ob)
    window_uvs(ob, {0}, "berry")
    window_uvs(ob, {1}, "cream")
    parts = [ob]
    el = []
    for i in range(9):
        aa = math.pi * (.04 + .7 * i / 8)
        cc = Vector((hook - hook * math.cos(aa), 0, H + hook * math.sin(aa)))
        nn = Vector((-math.cos(aa), 0, math.sin(aa)))
        el.append((cc + nn * (r * .8), .42, (1.0, 1.15, .55)))
    parts.append(snow_mass("ip z4 candy cane snow", el, res=.045, keep=.4, seed=seed, lump=.025))
    el = [((.36 * math.cos(2 * math.pi * i / 7), .36 * math.sin(2 * math.pi * i / 7), base + .02), .36, (1.0, 1.0, .5))
          for i in range(7)]
    parts.append(snow_mass("ip z4 candy cane plinth snow", el, res=.05, keep=.4, seed=seed + 1, lump=.02))
    return [join(parts, "ip z4 candy cane")]


def lamp(seed=6):
    """A10 #6, the wreath lamp post, 3.7 m. (12-21, the user: "가로등은 하단부 리본 상단부 신경 써") The foot: a broad
    two-stepped plinth, a bell that narrows in a curve, collars and rings up to the post. The post: thick black iron with
    a double collar under the lantern. The lantern: six-sided, widening upward, banded top and bottom, frosted panes
    (no light: the light comes from Unity code later), on a turned cup; a broad six-sided roof with a lipped eave and a
    ball finial on a stepped seat. A big full wreath with the round satin bow (bow3d) and long tails. No snow (sheet)."""
    gb = bmesh.new()       # 0 iron, 1 pane (frosted: snow)
    lathe_into(gb, [(0, 0), (.36, 0), (.37, .03), (.37, .08), (.35, .1), (.31, .1), (.31, .16), (.28, .19), (.25, .19),
                    (.25, .24), (.22, .27), (.2, .34), (.175, .45), (.16, .58), (.18, .6), (.18, .67), (.15, .7),
                    (.13, .78), (.155, .8), (.155, .86), (.12, .9), (0, .9)], (0, 0, 0), 0, 16)
    lathe_into(gb, [(0, 0), (.095, 0), (.085, 1.32), (.125, 1.35), (.125, 1.42), (.1, 1.45), (.1, 1.5), (.135, 1.53),
                    (.135, 1.6), (.09, 1.64), (0, 1.64)], (0, 0, .9), 0, 14)
    zc = 2.54
    lathe_into(gb, [(0, 0), (.09, 0), (.09, .04), (.19, .11), (.25, .15), (.26, .18), (.23, .2), (0, .2)], (0, 0, zc), 0, 6,
               smooth=False)
    zb, zt, rb, rt = zc + .2, zc + .86, .22, .3
    corners = [(math.cos(2 * math.pi * i / 6), math.sin(2 * math.pi * i / 6)) for i in range(6)]
    for cx, cy in corners:
        tube(gb, [(cx * rb, cy * rb, zb), (cx * rt, cy * rt, zt)], .024, 4, 0)
    for i in range(6):
        (ax, ay), (bx, by) = corners[i], corners[(i + 1) % 6]
        q = [(ax * rb, ay * rb, zb + .03), (bx * rb, by * rb, zb + .03), (bx * rt, by * rt, zt - .03), (ax * rt, ay * rt, zt - .03)]
        vs = [gb.verts.new(c_) for c_ in q]
        gb.faces.new(vs).material_index = 1
        vs2 = [gb.verts.new(Vector(c_) * Vector((.96, .96, 1))) for c_ in q]
        gb.faces.new(list(reversed(vs2))).material_index = 1
    for r_, z_, h_ in ((rb, zb, .045), (rt, zt, .06)):
        lathe_into(gb, [(r_ - .025, -h_ / 2), (r_ + .03, -h_ / 2), (r_ + .03, h_ / 2), (r_ - .025, h_ / 2), (r_ - .025, -h_ / 2)],
                   (0, 0, z_), 0, 6, close_bottom=False, smooth=False)
    zr = zt + .03
    lathe_into(gb, [(0, 0), (rt + .1, 0), (rt + .13, .03), (rt + .11, .07), (rt - .02, .09), (.11, .3), (.08, .33),
                    (.09, .36), (.09, .39), (0, .39)], (0, 0, zr), 0, 6, smooth=False)
    ball = [(.075, 0), (.075, .025), (.045, .045)] + \
        [(.085 * math.sin(a), .045 + .085 - .085 * math.cos(a)) for a in (math.pi * j / 8 for j in range(1, 9))]
    lathe_into(gb, [(0, 0)] + ball, (0, 0, zr + .39), 0, 12)
    ob = k.new_object("ip z4 lamp", gb, col(), slots=("iron", "snow"))
    p.world_uvs(ob)
    parts = [ob]
    parts += wreath("ip z4 lamp wreath", (0, -.14, 1.8), .41, .15, seed=seed, bow_size=1.9)
    return [join(parts, "ip z4 lamp")]


# ------------------------------------------------------------------ A11: Christmas tree, snowman, sleigh, gifts, bench, fence

def sphere_into(bm, c, r, mat, seg=(10, 6), squash=(1, 1, 1), lump=0.0, seed=0):
    res = bmesh.ops.create_uvsphere(bm, u_segments=seg[0], v_segments=seg[1], radius=1.0)
    for v in res["verts"]:
        q = v.co.copy()
        rr = r * (1 + lump * noise.noise(q * 2.1 + Vector((seed, 0, 0))))
        v.co = Vector(c) + Vector((q.x * squash[0], q.y * squash[1], q.z * squash[2])) * rr
    for f_ in {f_ for v in res["verts"] for f_ in v.link_faces}:
        f_.material_index = mat
        f_.smooth = True


def gift2(bm, c, w, d, h, rz, mat, band):
    """A wrapped box standing at c (its foot's centre), w x d x h, turned rz about z, with two ribbon bands crossing
    over its top."""
    m = Matrix.Translation(Vector(c)) @ Matrix.Rotation(rz, 4, "Z")
    bw = .035 + .05 * min(w, d)
    gb = bm
    cube_into(gb, -w / 2, w / 2, -d / 2, d / 2, 0, h, mat, m=m)
    cube_into(gb, -bw, bw, -d / 2 - .007, d / 2 + .007, -.002, h + .007, band, m=m)
    cube_into(gb, -w / 2 - .007, w / 2 + .007, -bw, bw, -.002, h + .007, band, m=m)


def star_points(R, r, n=5):
    return [((R if i % 2 == 0 else r) * math.cos(math.pi / 2 + math.pi * i / n),
             (R if i % 2 == 0 else r) * math.sin(math.pi / 2 + math.pi * i / n)) for i in range(2 * n)]


def xmas_tree(seed=11, H=5.2, tiers=6, R0=2.3):
    """A11 #1, the decorated Christmas tree, about 5.3 m with its star: a short trunk, six drooping tiers of needles
    with snow lying on their branches (less than the wild firs: the green leads), gold and cranberry baubles hung
    between the branch tips round every tier, two big red satin bows on its front, a gold star on top."""
    from mathutils import Quaternion
    rng = random.Random(seed)
    bm = bmesh.new()       # 0 needles, 1 wood
    lathe_into(bm, [(0, 0), (.24, 0), (.19, .2), (.15, .8), (0, .8)], (0, 0, 0), 1, 8)
    z0 = .55
    step = (H - z0 - .9) / tiers
    sn = bmesh.new()
    bpts, tiers_ = [], []
    for i in range(tiers):
        t_ = i / (tiers - 1)
        R = R0 * (1 - .82 * t_) + .2
        z_edge = z0 + step * i
        apex = z_edge + .5 * R + (.5 if i == tiers - 1 else 0)
        M = max(5, int(round(11 - 5 * t_)))
        ph = rng.uniform(0, math.pi)
        skirt(bm, apex, z_edge, R, 2 * M, ph, 0, .25 * R / R0 + .08, seed + i, valley=.88)
        # the tier's snow: a second, shorter skirt with the same branch tips (same phase and seed), lying a little
        # above the needles and rolling over at its scalloped rim; the green tips stand out below it (the sheet's)
        gap = .05 + .03 * R            # the same cone as the needles' cut at .8 R, lifted by gap
        skirt(sn, apex + gap, apex - (apex - z_edge) * .78 ** 1.15 + gap, R * .78, 2 * M, ph, 0,
              (.25 * R / R0 + .08) * .7, seed + i, curl=.07 + .05 * R, under=False, valley=.93)
        tiers_.append((R, z_edge, apex))
        slope = math.atan2(apex - z_edge, R)
        for kk in range(M):
            a = ph + 2 * math.pi * kk / M + rng.uniform(-.1, .1)
            ab = a + math.pi / M
            for fr, dz in ((.92, -.1 - .04 * R), (.55, .02)):
                if fr < .6 and (kk + i) % 2:
                    continue
                rb_ = R * fr
                bpts.append((rb_ * math.cos(ab), rb_ * math.sin(ab), apex - (apex - z_edge) * fr ** 1.15 + dz))
    ob = k.new_object("ip z4 xmas tree green", bm, col(), slots=("needles", "wood"))
    p.world_uvs(ob)
    window_uvs(ob, {1}, "ginger")
    for _ in range(1):                 # round the scallops off (smooth subdivision)
        bmesh.ops.subdivide_edges(sn, edges=sn.edges[:], cuts=1, use_grid_fill=True, smooth=1.0)
    so = k.new_object("ip z4 xmas tree snow", sn, col(), slots=("snow",))
    p.world_uvs(so)
    parts = [ob, so]
    parts.append(baubles("ip z4 xmas tree baubles", bpts, .17, seed, red="satin", seg=(12, 8)))
    for ti, sz in ((1, 2.8), (3, 2.2)):
        R, z_edge, apex = tiers_[ti]
        rr = R * .8
        z = apex - (apex - z_edge) * (rr / R) ** 1.15 + .2
        parts.append(bow3d("ip z4 xmas tree bow %d" % ti, (0, -rr - .22, z), sz, seed=seed + ti, slot="satin"))
    # the star on a short gold stem
    R, z_edge, apex = tiers_[-1]
    sb = bmesh.new()
    tube(sb, [(0, 0, apex - .25), (0, 0, apex + .14)], .05, 6, 0)
    g = k.prism(star_points(.58, .26), -.09, .09)
    bmesh.ops.rotate(g, verts=g.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, "X"))
    bmesh.ops.translate(g, verts=g.verts, vec=Vector((0, 0, apex + .62)))
    gm = bpy.data.meshes.new("star tmp")
    g.to_mesh(gm)
    g.free()
    sb.from_mesh(gm)
    bpy.data.meshes.remove(gm)
    sob = k.new_object("ip z4 xmas tree star", sb, col(), slots=("gold",))
    p.world_uvs(sob)
    k.bevel(sob, .035, 2, angle=30)
    parts.append(sob)
    return [join(parts, "ip z4 xmas tree")]


def own(want, fallback):
    """A Z4 slot asked of Z1 (12-21, the user: "전용 텍스쳐를 만들어서 최대한 시트처럼") once it is in ip_kit.SLOTS,
    until then `fallback` = (slot, window kind or None)."""
    if "IP | " + want in k.SLOTS:
        return want, None
    return fallback


def snowman(seed=12):
    """A11 #2, the snowman, about 2.6 m with his hat (12-21, the user: "눈사람 특시 신경 써서", then "아직 그 특유의
    느낌이 없어"): the sheet's plump, soft-clay snowman - three wide balls squashed a little and pressed into each other
    (bottom 1.3 m across, middle 1.0, a big head 0.84); a red knitted beanie, its thick ribbed cuff turned up and the
    crown slouching back to one side, a round pompom; big glossy coal eyes with a white glint, soft rosy cheeks, a short
    carrot nose pointing a little aside, a wide smile of nine coals; a thick green knitted scarf wound twice, wider
    than the neck; two glossy coal buttons; short twig arms raised from the middle ball, each a three-twig hand."""
    rng = random.Random(seed)
    bm = bmesh.new()       # 0 snow, 1 hat, 2 scarf, 3 coal, 4 carrot, 5 twig, 6 cheeks
    # (centre z, radius across, height / across)
    balls = ((.47, .62, .76), (1.25, .55, .74), (1.97, .45, .86))
    for i, (z, r, sq) in enumerate(balls):
        sphere_into(bm, (0, 0, z), r, 0, (40, 24), (1, 1, sq), .012, seed + i)
    hz, hr, hq = balls[2]

    def on_head(az, el, out=0.0):
        d_ = Vector((math.sin(az) * math.cos(el), -math.cos(az) * math.cos(el), math.sin(el) * hq))
        return Vector((0, 0, hz)) + d_ * (hr + out)

    # the beanie, built upright on its own and then tipped back and to one side (the sheet's slouch)
    hb = set(bm.verts)
    zb = hz + .19
    cuff = []
    n_ = 56
    for zz, rr in ((-.03, .41), (-.01, .455), (.05, .48), (.12, .485), (.19, .47), (.23, .44)):
        cuff.append([bm.verts.new(((rr + (.01 if j % 2 else -.008)) * math.cos(2 * math.pi * j / n_),
                                   (rr + (.01 if j % 2 else -.008)) * math.sin(2 * math.pi * j / n_), zb + zz))
                     for j in range(n_)])
    for a_, b_ in zip(cuff, cuff[1:]):
        for j in range(n_):
            f_ = bm.faces.new((a_[j], a_[(j + 1) % n_], b_[(j + 1) % n_], b_[j]))
            f_.material_index = 1
            f_.smooth = True
    lathe_into(bm, [(.43, .21), (.435, .27), (.415, .34), (.37, .41), (.29, .47), (.18, .51), (.07, .53), (0, .535)],
               (0, 0, zb), 1, 40, close_bottom=False)
    hat_v = [v for v in bm.verts if v not in hb]
    for v in hat_v:                         # the crown slouches: higher up, further over to the side and back
        u = max(0.0, v.co.z - (zb + .23)) / .31
        v.co.x += .07 * u * u
        v.co.y += .05 * u * u
    sphere_into(bm, (.12, .08, zb + .6), .15, 1, (16, 10), lump=.05, seed=seed + 60)
    hat_v = [v for v in bm.verts if v not in hb]
    tilt = Matrix.Rotation(math.radians(-7), 4, "X") @ Matrix.Rotation(math.radians(6), 4, "Y")
    bmesh.ops.rotate(bm, verts=hat_v, cent=(0, 0, zb), matrix=tilt)

    for az in (-.3, .3):                     # eyes: big glossy coal ovals, each with a white glint
        e = on_head(az, .2, -.015)
        sphere_into(bm, e, .06, 3, (12, 8), (.85, .5, 1.1))
        sphere_into(bm, on_head(az - .035, .235, .03), .018, 0, (6, 4))
    for az in (-.6, .6):                     # rosy cheeks: a low dome, set into the snow
        sphere_into(bm, on_head(az, -.08, -.03), .07, 6, (10, 6), (1, .45, .8))
    for i in range(9):                       # the smile: a wide arc of coals
        t_ = i / 8
        az = -.52 + 1.04 * t_
        sphere_into(bm, on_head(az, -.2 - .16 * math.sin(math.pi * t_), -.008), .026, 3, (8, 5))
    nose = on_head(.0, .02, -.03)
    ndir = Vector((.62, -.78, .05)).normalized()
    rot = Vector((0, 0, 1)).rotation_difference(ndir).to_matrix().to_4x4()
    lathe_into(bm, [(0, 0), (.072, 0), (.068, .05), (.05, .13), (.026, .23), (0, .31)], nose, 4, 12, rot=rot)
    # the scarf: two thick knitted coils round the neck, a little wider than the head
    zn = 1.62
    for dz, rr, ph in ((.07, .37, 0.0), (-.06, .42, .7)):
        tube(bm, [(rr * math.cos(2 * math.pi * i / 28), rr * math.sin(2 * math.pi * i / 28),
                   zn + dz + .015 * math.sin(2 * math.pi * i / 28 * 3 + ph)) for i in range(28)], .085, 12, 2, closed=True)
    mz, mr, mq = balls[1]
    for z in (mz - .1, mz + .1):             # buttons on the middle ball, each with a glint
        el = math.asin((z - mz) / (mr * mq))
        y_ = -mr * math.cos(el)
        sphere_into(bm, (0, y_ - .01, z), .065, 3, (12, 8), (1, .55, 1))
        sphere_into(bm, (-.02, y_ - .045, z + .025), .014, 0, (6, 4))
    # short twig arms raised from the middle ball's sides, each a hand of three twigs
    for sx in (-1, 1):
        a0 = Vector((sx * .46, 0, 1.33))
        a1 = Vector((sx * .66, -.02, 1.42))
        a2 = Vector((sx * .8, -.03, 1.54))
        tube(bm, [a0, a1, a2], .035, 7, 5)
        for (dx, dz) in ((.0, .15), (.13, .1), (.15, -.01)):
            tube(bm, [a2, a2 + Vector((sx * dx, 0, dz))], .022, 5, 5)
    body, body_w = own("snowclay", ("snow", None))
    hat, hat_w = own("knit", ("cranberry", "crimson"))
    scarf, scarf_w = own("knit_green", ("mint", "evergreen"))
    coal, coal_w = own("coal", ("iron", None))
    carrot, carrot_w = own("carrot", ("copper", None))
    twig, twig_w = own("twig", ("ginger", None))
    blush, blush_w = own("blush", ("stripe", "pink"))
    ob = k.new_object("ip z4 snowman", bm, col(), slots=(body, hat, scarf, coal, carrot, twig, blush))
    p.world_uvs(ob)
    uv = ob.data.uv_layers.active.data          # the snow's hand-packed dents at half size: softer, like the sheet's
    for poly in ob.data.polygons:
        if poly.material_index == 0:
            for li in poly.loop_indices:
                uv[li].uv = uv[li].uv * 2.0
    for mi, w_ in ((1, hat_w), (2, scarf_w), (4, carrot_w), (5, twig_w), (6, blush_w)):
        if w_:
            window_uvs(ob, {mi}, w_)
    return [ob]


def sleigh(seed=13):
    """A11 #3, the gift sleigh: a cranberry sleigh 2.3 m long, its back high and its front curling over, edged in gold
    with a gold scroll on each side, on gold runners that curl up at the front; a pile of wrapped gifts (green, cream,
    cranberry, gold ribbons and bows) in it; snow on its back and front."""
    bm = bmesh.new()       # 0 cranberry, 1 gold, 2 mint (green gifts), 3 cream (stripe)
    out = [(-1.0, .28), (.55, .28), (.8, .33), (.98, .44), (1.08, .6), (1.1, .76), (1.04, .86), (.94, .88), (.86, .8),
           (.74, .7), (.3, .68), (-.3, .72), (-.62, .9), (-.8, 1.12), (-.86, 1.3), (-.8, 1.42), (-.68, 1.44),
           (-.62, 1.36), (-.7, 1.32), (-.98, 1.36), (-1.12, 1.2), (-1.14, .8), (-1.1, .4)]
    W = 1.1
    for yy in (-W / 2, W / 2 - .07):
        slab_xz(bm, out, yy, .07, 0)
    cube_into(bm, -1.06, .8, -W / 2 + .06, W / 2 - .06, .28, .5, 0)
    cube_into(bm, -1.12, -.9, -W / 2 + .06, W / 2 - .06, .5, 1.3, 0)
    cube_into(bm, .7, 1.05, -W / 2 + .06, W / 2 - .06, .5, .86, 0)
    for yy in (-W / 2 - .01, W / 2 + .01):
        tube(bm, [(x, yy, z) for x, z in out[3:21]], .06, 6, 1)
        tube(bm, [(-1.14, yy, .3), (.6, yy, .3), (.85, yy, .35), (1.02, yy, .48)], .04, 5, 1)
        sc_ = [(-.42 + .78 * u, yy * 1.01, .5 + .07 * math.sin(2 * math.pi * 1.5 * u)) for u in (i / 18 for i in range(19))]
        for cx_, sgn in ((-.42, -1), (.36, 1)):
            for i in range(1, 12):
                th_ = math.pi / 2 * (1 - sgn) + 1.6 * math.pi * i / 11 * sgn
                rr_ = .1 * (1 - .5 * i / 11)
                pt = (cx_ + sgn * .1 + rr_ * math.cos(th_) * -sgn, yy * 1.01, .5 + rr_ * math.sin(th_))
                if sgn < 0:
                    sc_.insert(0, pt)
                else:
                    sc_.append(pt)
        tube(bm, sc_, .026, 5, 1)
    # runners curling up at the front, on struts
    for yy in (-.42, .42):
        path = []
        for i in range(8, 0, -1):          # a small curl at the back
            a = -math.pi / 2 - 1.2 * math.pi * i / 8
            rr_ = .1 * (1 - .3 * i / 8)
            path.append(Vector((-1.1 + rr_ * math.cos(a), yy, .15 + rr_ * math.sin(a))))
        path += [Vector((-1.1, yy, .05)), Vector((.8, yy, .05))]
        for i in range(1, 17):
            a = -math.pi / 2 + 1.8 * math.pi * i / 16
            rr_ = .3 * (1 - .5 * i / 16)
            path.append(Vector((.82 + rr_ * math.cos(a), yy, .35 + rr_ * math.sin(a))))
        tube(bm, path, .055, 6, 1)
        for x in (-.8, -.15, .5):
            tube(bm, [(x - .05, yy, .07), (x + .05, yy, .3)], .04, 5, 1)
    # the gifts
    gifts = (((-.7, -.18, .5), .5, .46, .5, .15, 2), ((-.18, -.16, .5), .5, .46, .58, -.1, 3),
             ((.32, -.12, .5), .42, .4, .4, .2, 0), ((-.62, .24, .5), .46, .4, .46, -.25, 0),
             ((-.08, .24, .5), .46, .42, .5, .1, 2), ((-.55, -.08, 1.0), .42, .4, .42, .3, 0),
             ((-.12, .06, 1.08), .46, .42, .46, -.15, 3), ((.32, .16, .9), .34, .32, .32, .05, 2),
             ((-.4, .1, 1.42), .38, .34, .34, .4, 2))
    tops = []
    for (c_, w_, d_, h_, rz, mt) in gifts:
        gift2(bm, c_, w_, d_, h_, rz, mt, 1)
        tops.append((Vector(c_) + Vector((0, 0, h_)), min(w_, d_)))
    for f_ in bm.faces:
        f_.smooth = f_.material_index == 1 and f_.calc_area() < .02
    ob = k.new_object("ip z4 sleigh", bm, col(), slots=("lacquer", "gold", "holly", "wrap"))
    p.world_uvs(ob)
    k.bevel(ob, .015, 1, angle=40)
    parts = [ob]
    for i, (q, s_) in enumerate(tops):
        if i in (2, 4, 6, 7, 8):
            parts.append(bow3d("ip z4 sleigh bow %d" % i, q + Vector((0, -.02, .09 * s_ / .35)), s_ * 1.4, tail=.3,
                               seed=seed + i, slot="gold"))
    el = [((-1.0, 0, 1.34), .2, (.8, 2.4, .45)),
          ((.98, 0, .92), .34, (.85, 2.2, .55)), ((.85, -.45, .86), .26, (1.2, .8, .55)), ((.85, .45, .86), .26, (1.2, .8, .55)),
          ((.55, -.5, .76), .22, (1.6, .7, .5))]
    parts.append(snow_mass("ip z4 sleigh snow", el, res=.05, keep=.35, seed=seed, lump=.02))
    return [join(parts, "ip z4 sleigh")]


def gift_pile(seed=14):
    """A11 #4, a pile of gifts, 1.4 m high: big green and cranberry boxes below, cream and cranberry on them, a cream one
    on top; gold ribbons and gold bows; a little snow on the boxes' open tops."""
    bm = bmesh.new()       # 0 cranberry, 1 gold, 2 mint, 3 cream
    gifts = (((-.34, 0, 0), .66, .6, .6, .06, 2), ((.36, -.04, 0), .6, .56, .52, -.1, 0),
             ((-.3, .04, .6), .54, .5, .44, -.08, 3), ((.3, .06, .52), .5, .46, .46, .14, 0),
             ((-.18, .02, 1.04), .5, .46, .5, .18, 3), ((.5, -.42, 0), .34, .32, .3, .3, 0))
    tops = []
    for (c_, w_, d_, h_, rz, mt) in gifts:
        gift2(bm, c_, w_, d_, h_, rz, mt, 1)
        tops.append((Vector(c_) + Vector((0, 0, h_)), min(w_, d_)))
    ob = k.new_object("ip z4 gift pile", bm, col(), slots=("lacquer", "gold", "holly", "wrap"))
    p.world_uvs(ob)
    k.bevel(ob, .015, 1, angle=40)
    parts = [ob]
    for i in (0, 2, 3, 4):
        q, s_ = tops[i]
        if i == 0:
            q = q + Vector((-.15, -.2, 0))
        parts.append(bow3d("ip z4 gift pile bow %d" % i, q + Vector((0, -.02, .09 * s_ / .35)), s_ * 1.3, tail=.3,
                           seed=seed + i, slot="gold"))
    el = [((.52, -.42, .31), .22, (1.0, 1.0, .4)), ((.55, .1, .53), .16, (1.0, 1.2, .4)), ((-.62, .15, .61), .16, (1.0, 1.2, .4))]
    parts.append(snow_mass("ip z4 gift pile snow", el, res=.035, keep=.4, seed=seed, lump=.012))
    return [join(parts, "ip z4 gift pile")]


def garland_bench(seed=15):
    """A11 #5, the garland bench: a chunky honey-wood bench 1.9 m long, seat 0.5 m, its back posts rising to a back
    board 1.05 m high, gold bolt heads; a cushion of snow on the seat and along the back; a garland with baubles and a
    red satin bow along the back board."""
    bm = bmesh.new()       # 0 wood, 1 gold
    L, yf, yb = 1.9, -.26, .26
    for x in (-.78, .78):
        cube_into(bm, x - .09, x + .09, yf - .04, yf + .14, 0, .44, 0)
        cube_into(bm, x - .09, x + .09, yb - .14, yb + .02, 0, 1.08, 0)
        cube_into(bm, x - .06, x + .06, yf, yb, .12, .22, 0)
    cube_into(bm, -L / 2, L / 2, yf - .06, -.01, .42, .54, 0)
    cube_into(bm, -L / 2, L / 2, .01, yb - .12, .42, .54, 0)
    cube_into(bm, -L / 2, L / 2, yb - .14, yb - .02, .72, 1.02, 0)
    cube_into(bm, -L / 2 + .1, L / 2 - .1, yb - .1, yb - .03, .56, .64, 0)
    for x in (-.78, .78):
        for z in (.17, .47):
            sphere_into(bm, (x, yf - .055, z), .04, 1, (8, 5))
        for z in (.8, .94):
            sphere_into(bm, (x, yb - .145, z), .04, 1, (8, 5))
    ob = k.new_object("ip z4 garland bench", bm, col(), slots=("pine", "gold"))
    p.world_uvs(ob)
    k.bevel(ob, .022, 2, angle=40)
    parts = [ob]
    g, gp = garland("ip z4 garland bench garland", (-.86, yb - .2, .95), (.86, yb - .2, .95), .14, r=.085, n=22, seed=seed)
    parts.append(g)
    parts.append(baubles("ip z4 garland bench baubles", [q + Vector((0, -.08, -.05)) for q in gp[1:-1:2]], .065, seed, red="satin"))
    parts.append(bow3d("ip z4 garland bench bow", (0, yb - .32, .9), 1.0, tail=.6, seed=seed, slot="satin"))
    el = [((-L / 2 + .1 + (L - .2) * i / 8, -.03, .58), .3, (1.0, 1.15, .55)) for i in range(9)]
    el += [((-L / 2 + .06 + (L - .12) * i / 9, yb - .08, 1.05), .2, (1.0, .9, .65)) for i in range(10)]
    parts.append(snow_mass("ip z4 garland bench snow", el, res=.04, keep=.35, seed=seed, lump=.015))
    return [join(parts, "ip z4 garland bench")]


def garland_fence(seed=16):
    """A11 #6, the garland fence: two honey-wood posts 1.1 m with caps of snow, a top and a bottom rail fixed with gold
    bolts, snow along the top rail, a garland hanging from it with baubles and a red satin bow in the middle."""
    bm = bmesh.new()       # 0 wood, 1 gold
    for x in (-1.0, 1.0):
        cube_into(bm, x - .13, x + .13, -.13, .13, 0, 1.16, 0)
    cube_into(bm, -1.16, 1.16, -.09, .09, .78, .98, 0)
    cube_into(bm, -1.16, 1.16, -.08, .08, .18, .36, 0)
    for x in (-1.0, 1.0):
        for z in (.88, .27):
            sphere_into(bm, (x, -.135, z), .045, 1, (8, 5))
    for x in (-.62, .62):
        sphere_into(bm, (x, -.095, .27), .04, 1, (8, 5))
    ob = k.new_object("ip z4 garland fence", bm, col(), slots=("pine", "gold"))
    p.world_uvs(ob)
    k.bevel(ob, .022, 2, angle=40)
    parts = [ob]
    g, gp = garland("ip z4 garland fence garland", (-.85, -.16, .86), (.85, -.16, .86), .26, r=.095, n=24, seed=seed)
    parts.append(g)
    parts.append(baubles("ip z4 garland fence baubles", [q + Vector((0, -.09, -.05)) for q in gp[1:-1:2]], .07, seed, red="satin"))
    parts.append(bow3d("ip z4 garland fence bow", (0, -.3, .64), 1.15, tail=.6, seed=seed, slot="satin"))
    el = [((x, 0, 1.2), .4, (1.0, 1.0, .6)) for x in (-1.0, 1.0)]
    el += [((-.95 + 1.9 * i / 10, 0, 1.01), .22, (1.0, .95, .6)) for i in range(11)]
    parts.append(snow_mass("ip z4 garland fence snow", el, res=.04, keep=.35, seed=seed, lump=.015))
    return [join(parts, "ip z4 garland fence")]


PARTS = {
    "stall_berry": lambda: stall("berry", 2),
    "stall_mint": lambda: stall("mint", 1),
    "fir": lambda: fir(),
    "gingerbread": lambda: gingerbread(),
    "cocoa_cart": lambda: cocoa_cart(),
    "candy_cane": lambda: candy_cane_post(),
    "lamp": lambda: lamp(),
    "xmas_tree": lambda: xmas_tree(),
    "snowman": lambda: snowman(),
    "sleigh": lambda: sleigh(),
    "gift_pile": lambda: gift_pile(),
    "bench": lambda: garland_bench(),
    "fence": lambda: garland_fence(),
}

# sheet crops for the compare stills: (sheet, box) and the camera (target z, yaw, pitch, distance, lens)
SHOTS = {
    "stall_berry": (("A10", (340, 330, 650, 715)), (1.95, 26, 7, 8.2, 50)),
    "stall_mint": (("A10", (30, 330, 340, 715)), (1.95, 26, 7, 8.2, 50)),
    "fir": (("A09", (1060, 225, 1365, 700)), (4.1, 20, 5, 14.5, 50)),
    "gingerbread": (("A10", (650, 320, 930, 710)), (2.2, 25, 8, 9.8, 50)),
    "cocoa_cart": (("A10", (940, 365, 1215, 710)), (1.3, 22, 8, 6.2, 50)),
    "candy_cane": (("A10", (1200, 350, 1370, 705)), (1.85, 0, 5, 8.2, 50)),
    "lamp": (("A10", (1380, 310, 1515, 705)), (1.8, 12, 5, 7.6, 50)),
    "xmas_tree": (("A11", (10, 160, 310, 700)), (2.7, 15, 5, 10.5, 50)),
    "snowman": (("A11", (310, 435, 475, 705)), (1.35, 10, 5, 4.7, 50)),
    "sleigh": (("A11", (478, 440, 788, 705)), (.68, 208, 10, 4.4, 50)),
    "gift_pile": (("A11", (785, 485, 975, 700)), (.62, 20, 10, 2.9, 50)),
    "bench": (("A11", (990, 500, 1240, 705)), (.55, 22, 13, 3.3, 50)),
    "fence": (("A11", (1240, 515, 1532, 700)), (.6, 15, 9, 3.6, 50)),
}


def stills(name, parts):
    os.makedirs(OUT, exist_ok=True)
    k.preview_materials()
    sc, cam = k.still_setup(900, 1100, 50)
    k.neutral_light(sc)
    # the white studio clips the snow's top to paper white (no form): a third of a stop down keeps its soft shading
    sc.view_settings.exposure = -.35
    (sh, box_), (tz, yaw, pitch, dist, lens) = SHOTS[name]
    cam.data.lens = lens
    k.aim(cam, (0, 0, tz), yaw, pitch, dist)
    render = os.path.join(OUT, "render_%s.png" % name)
    sc.render.filepath = render
    bpy.ops.render.render(write_still=True)
    ref = k.crop(k.sheet(sh), box_, os.path.join(OUT, "ref_%s.png" % name))
    k.compare(ref, render, os.path.join(OUT, "compare_%s.png" % name))
    if name == "fir":
        # the far look: the same mesh at three sizes (A09's large and small), from 30 m, a little above
        extra = []
        for (x, y, sc_, rz) in ((-5.5, 3, .55, 1.0), (5, 2, .75, 2.0)):
            o = bpy.data.objects.new("fir copy", parts[0].data)
            o.location = (x, y, 0)
            o.scale = (sc_,) * 3
            o.rotation_euler = (0, 0, rz)
            col().objects.link(o)
            extra.append(o)
        k.aim(cam, (0, 0, 3.5), 15, 8, 32)
        sc.render.filepath = os.path.join(OUT, "far_%s.png" % name)
        bpy.ops.render.render(write_still=True)
        for o in extra:
            bpy.data.objects.remove(o, do_unlink=True)
    if "close" in sys.argv:
        for tag, tgt, yw, pt, ds in CLOSE.get(name, (("goods", (0, -.2, 1.55), 18, 14, 3.2), ("snow", (0, .2, 3.7), 22, 22, 4.2))):
            k.aim(cam, tgt, yw, pt, ds)
            sc.render.filepath = os.path.join(OUT, "close_%s_%s.png" % (name, tag))
            bpy.ops.render.render(write_still=True)
    print("IP_STILL", name)


CLOSE = {
    "lamp": (("bow", (0, -.2, 1.85), 8, 4, 2.4), ("top", (0, 0, 3.0), 15, 12, 2.0), ("foot", (0, 0, .5), 15, 8, 2.0)),
    "gingerbread": (("front", (0, -1, 1.4), 15, 6, 4.2), ("roof", (.4, 0, 3.5), 35, 30, 4.5)),
    "cocoa_cart": (("goods", (-.1, 0, 1.4), 15, 18, 3.2), ("wheel", (.3, -.5, .5), 25, 5, 2.6)),
    "snowman": (("face", (0, 0, 2.08), 8, 4, 2.2), ("side", (0, 0, 1.2), 60, 5, 4.2)),
}


# the far copy's share of the triangles (Decimate collapse), per part; the rest take LOD_DEFAULT
LOD_RATIO = {"fir": .2, "xmas_tree": .2, "stall_berry": .25, "stall_mint": .25, "gingerbread": .25, "cocoa_cart": .25,
             "sleigh": .25, "gift_pile": .3}
LOD_DEFAULT = .35
def fir_far(H=8.0, tiers=8, R0=2.5, seed=7):
    """fir()'s very low body for far away (about 600 triangles): its tiers at the same heights and radii, each a lumpy
    cushion of snow - lobes of uneven reach and height, a white lip hanging over the edge - with green tips poking out
    between the lobes and a green underside, on the dark core and the trunk. (Decimating the full fir to 300 triangles
    tore the snow into flakes; even 8-sided shelves read as a striped cone, Z1 12-21: "외형이 바뀌지 않을 정도만".)"""
    rng = random.Random(seed)
    bm = bmesh.new()
    n = 10
    z0 = 1.35
    step = (H - z0 - 1.0) / tiers
    faces = []

    def v(r, a, z):
        return bm.verts.new((r * math.cos(a), r * math.sin(a), z))

    for i in range(tiers):
        t_ = i / (tiers - 1)
        R = R0 * (1 - .8 * t_ ** .95) + .22
        z_edge = z0 + step * i
        apex = z_edge + .42 * R + (.7 if i == tiers - 1 else 0)
        ph = rng.uniform(0, 2 * math.pi)
        top = bm.verts.new((0, 0, apex + .12))
        lobe = [rng.uniform(.86, 1.08) for _ in range(n)]
        lift = [rng.uniform(.1, .32) for _ in range(n)]
        ang = [ph + 2 * math.pi * (j + rng.uniform(-.15, .15)) / n for j in range(n)]
        mid = [v(.55 * R * lobe[j] ** .5, ang[j], apex - (apex - z_edge) * .55 ** 1.15 + .2 + lift[j] * .6) for j in range(n)]
        crest = [v(.9 * R * lobe[j], ang[j], z_edge + .1 + lift[j]) for j in range(n)]
        lip = [v(.97 * R * lobe[j], ang[j], z_edge - .06 + lift[j] * .3) for j in range(n)]
        under = bm.verts.new((0, 0, z_edge + .2 * R))
        for j in range(n):
            j1 = (j + 1) % n
            faces.append((bm.faces.new((top, mid[j], mid[j1])), 2))
            faces.append((bm.faces.new((mid[j], crest[j], crest[j1], mid[j1])), 2))
            faces.append((bm.faces.new((crest[j], lip[j], lip[j1], crest[j1])), 2))
            faces.append((bm.faces.new((under, lip[j1], lip[j])), 0))
            # a green tip between two lobes, poking out under the lip
            am = (ang[j] + ang[j1] + (2 * math.pi if j1 == 0 else 0)) / 2
            tip = v(R * 1.06, am, z_edge - .22)
            faces.append((bm.faces.new((lip[j], tip, lip[j1])), 0))
            faces.append((bm.faces.new((under, lip[j1], tip)), 0))
            faces.append((bm.faces.new((under, tip, lip[j])), 0))
    # the dark core between the tiers and the trunk (fir()'s)
    cb = [v(R0 * .38, 2 * math.pi * j / 6, z0 + .2) for j in range(6)]
    ct = bm.verts.new((0, 0, H - .6))
    tb = [v(.3, 2 * math.pi * j / 6, 0.0) for j in range(6)]
    tt = [v(.18, 2 * math.pi * j / 6, z0 + .3) for j in range(6)]
    for j in range(6):
        j1 = (j + 1) % 6
        faces.append((bm.faces.new((cb[j], cb[j1], ct)), 0))
        faces.append((bm.faces.new((tb[j], tb[j1], tt[j1], tt[j])), 1))
    for f, mi in faces:
        f.material_index = mi
    bm.normal_update()
    ob = k.new_object("ip z4 fir far", bm, col(), slots=("needles", "wood", "snow"))
    p.world_uvs(ob)
    return ob


# a third, very low body for the parts laid in hundreds (12-21, Z1: the market's firs were the map's heaviest thing,
# 350,000 - 600,000 triangles on screen) -> Z4/LOD/ip_z4_<name>_LOD2.fbx
LOD2_BUILD = {"fir": fir_far}


def outward_part(ob):
    """Closed pieces turned outward by their own signed volume (Z1's audit, 12-21: 1 - 72 inside-out pieces per part, glass
    domes and hollow tubes in Unity); open pieces keep their winding, except open snow sheets facing down, which turn up."""
    k.apply_modifiers(ob)
    snow = {i for i, m in enumerate(ob.data.materials) if m is not None and m.name.endswith("snow")}
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bm.faces.ensure_lookup_table()
    bm.faces.index_update()
    seen, closed_turned, open_turned = set(), 0, 0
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
        if all(len(e.link_faces) == 2 for g in isl for e in g.edges):
            bmesh.ops.recalc_face_normals(bm, faces=isl)
            if p.signed_volume(isl) < 0.0:          # about the piece's own centre, in double precision
                bmesh.ops.reverse_faces(bm, faces=isl)
                closed_turned += 1
        elif all(g.material_index in snow for g in isl):
            nz = sum(g.normal.z * g.calc_area() for g in isl)
            if nz < 0.0:
                bmesh.ops.reverse_faces(bm, faces=isl)
                open_turned += 1
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.update()
    print("IP_Z4_OUTWARD", ob.name, closed_turned, "closed", open_turned, "open snow")


def export_part(name):
    """One part alone in the collection -> Resources/RoyalIcePond/Models/Z4/ip_z4_<name>.fbx (at the origin, its front -y)
    and its far copy (Decimate) -> Z4/LOD/ip_z4_<name>_LOD1.fbx; RoyalIcePondDressing.Z4.cs lays them out."""
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    parts = PARTS[name]()
    ob = parts[0] if len(parts) == 1 else join(parts, "ip z4 " + name)
    outward_part(ob)
    lodcol = bpy.data.collections.get("ip z4 lod") or bpy.data.collections.new("ip z4 lod")
    if lodcol.name not in bpy.context.scene.collection.children:
        bpy.context.scene.collection.children.link(lodcol)
    cp = ob.copy()
    cp.data = ob.data.copy()
    cp.name = ob.name + "_LOD1"
    lodcol.objects.link(cp)
    k.apply_modifiers(cp)
    dec = cp.modifiers.new("lod", "DECIMATE")
    dec.ratio = LOD_RATIO.get(name, LOD_DEFAULT)
    k.apply_modifiers(cp)
    cp.hide_render = True
    out = k.export(COL, "ip_z4_" + name, "Z4", lod=True)
    print("IP_Z4_EXPORT", name, k.tris([ob]), "tris, LOD1", k.tris([cp]), out)
    if name in LOD2_BUILD:
        col2 = p.collection("ip z4 lod2")
        far = LOD2_BUILD[name]()
        for c in far.users_collection:
            c.objects.unlink(far)
        col2.objects.link(far)
        far.name = ob.name + "_LOD2"
        outward_part(far)
        out2 = k.export(col2.name, "ip_z4_" + name + "_LOD2", "Z4/LOD", lod=False)
        print("IP_Z4_EXPORT", name, "LOD2", k.tris([far]), out2)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    names = args[0].split(",") if args else list(PARTS)
    if "export" in args:
        for name in names:
            export_part(name)
        return
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    built = {}
    for name in names:
        parts = PARTS[name]()
        built[name] = parts
        print("IP_Z4_PART", name, len(parts), "objects", k.tris(parts), "tris")
        if "detail" in args:
            for o in parts:
                print("   ", o.name, k.tris([o]))
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    for name, parts in built.items():
        if "stills" in args:
            others = [o for n, ps in built.items() if n != name for o in ps]
            for o in others:
                o.hide_render = True
            stills(name, parts)
            for o in others:
                o.hide_render = False


if __name__ == "__main__":
    main()

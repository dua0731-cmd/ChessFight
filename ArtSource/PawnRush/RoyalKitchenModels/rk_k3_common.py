"""K3 (rk-north: the great hearth, the pot stair, the serving gallery, the exit, the north walls, the vault, the cooks) -
what this zone's model scripts share (R1097, 2026-12-13). rk-north's own file; the kitchen kit (rk_kit.py) is read only.

    import rk_k3_common as k3     (from a script in this folder, under blender -b --factory-startup --python ...)

  - crop(sheet, box, out): a cell of a Codex sheet (or of concept C) cut into stills/k3/ref/.
  - block(bm, centre, size, ...): a chunky ashlar block - a box with rounded (bevelled) edges, the sheet's pillowed
    stone. courses(...) lays a face of them in running courses; voussoirs(...) an arch ring.
  - uvs(obj): metre UVs that keep brick courses level (u along the face, v up; tops in plan), each connected part with
    its own offset; cyl_uvs for turned parts (u round, v up).
  - fresh(), render(...), save(...): a clean scene, a still with the kit's preview materials, the .blend.

Frames: the builder's kitchen frame in Blender (rk_kit.at): x east, y north, z up, the kitchen floor at 0.
"""
import math, os, random, sys
import bpy, bmesh
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rk_kit as k   # noqa: E402

STILLS = os.path.join(HERE, "stills", "k3")
REF = os.path.join(STILLS, "ref")
FINAL = os.path.join(STILLS, "final")
for _d in (STILLS, REF, FINAL):
    os.makedirs(_d, exist_ok=True)

# ------------------------------------------------------------------ the builder's numbers (RoyalKitchenBuilder*.cs, read)
GalleryY, TableY, HobY, MantleY, ServeY = 10.0, 4.4, 7.4, 11.8, 16.2
ExitX, ExitZ, Rail, Wall, WallTop = -30.0, 112.0, 1.2, .5, 24.0
RoomX0, RoomX1, RoomZ1 = -38.0, 52.0, 112.0
StepH, StepD, WoodZ0, PotStepD, WoodSteps, PotSteps = .55, 1.2, 90.0, 1.25, 8, 8
MantleZ0, MantleZ1, LandingX0, LandingX1 = 100.0, 104.0, 30.0, 38.0
LandingZ0 = WoodZ0 + WoodSteps * StepD          # 99.6
WestX0, WestX1, BreastX0, BreastX1 = -12.0, -8.0, -22.0, 38.0
ServeX0, ServeX1, ServeZ0, ExitHalf = -38.0, -22.0, 96.0, 6.0
StripX1, HobZ1, PitX0, PitX1 = 38.0, 96.0, 28.0, 34.0
CookH = 9.0
TableZ1 = 69.0
ChopX0 = (-20.0, -8.0, 4.0, 16.0)
RoastGapX0 = (24.0, 16.0, 8.0, 0.0, -8.0)
RoastLaneZ = (101.0, 103.0)
RoastGap, Piece, RoastL, RoastD, SpitDrop = 6.0, 2.0, 5.0, 2.0, .7
SpitY = MantleY - SpitDrop                       # 11.1
SmokeTop = 8.8
# the cooks: (name, piece, feet (Unity x, z), facing (Unity yaw)) - RoyalKitchenBuilder.Cooks
COOKS = [("plate washer", "rook_plates", (-23.0, 15.0), 270.0),
         ("pot scrubber", "knight_brush", (-22.0, 40.0), 270.0),
         ("pump hand", "rook_lift", (-23.5, 55.5), 270.0)] + \
        [("chopper %d" % (i + 1), "bishop_cleaver", (x - .9, TableZ1 + 4.0), 180.0) for i, x in enumerate(ChopX0)] + \
        [("board chopper 1", "bishop_board", (21.5, TableZ1 + 4.0), 180.0),
         ("board chopper 2", "bishop_board", (26.5, TableZ1 + 5.5), 180.0),
         ("saucier", "queen_ladle", (24.0, 84.0), 90.0),
         ("hearth keeper", "king_poker", (20.0, 95.0), 0.0)]


def yaw(unity_facing):
    """Unity yaw (deg, 0 = +z north, clockwise from above) -> Blender rotation about z (a model faces +y)."""
    return -math.radians(unity_facing)


# ------------------------------------------------------------------ scene

def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.unit_settings.system = "METRIC"
    return sc


def collection(name):
    c = bpy.data.collections.get(name) or bpy.data.collections.new(name)
    if c.name not in bpy.context.scene.collection.children:
        bpy.context.scene.collection.children.link(c)
    return c


def obj(name, bm, col, slots, smooth_angle=True):
    """bmesh -> object in col with the given slots (material index = position in slots)."""
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    col.objects.link(ob)
    for s in slots:
        me.materials.append(k.slot(s))
    if smooth_angle is not None:
        try:
            ob.data.shade_smooth()
        except AttributeError:
            for p in me.polygons:
                p.smooth = True
        w = ob.modifiers.new("WeightedNormal", "WEIGHTED_NORMAL")
        w.keep_sharp = True
    return ob


def save(name):
    path = os.path.join(HERE, name + ".blend")
    bpy.ops.wm.save_as_mainfile(filepath=path, compress=True)
    return path


def render(out, target, yaw_deg, pitch_deg, dist, lens=50, w=1200, h=900, hide=()):
    sc, cam = k.still_setup(w, h, lens)
    k.preview_materials()
    cam.data.clip_end = 2000
    k.aim(cam, Vector(target), yaw_deg, pitch_deg, dist)
    saved = []
    for o in hide:
        saved.append((o, o.hide_render))
        o.hide_render = True
    try:
        sc.eevee.taa_render_samples = 32
    except AttributeError:
        pass
    sc.render.filepath = out
    bpy.ops.render.render(write_still=True)
    for o, v in saved:
        o.hide_render = v
    return out


compare = k.compare


def tris_of(col):
    return k.tris([o for o in col.all_objects if o.type == "MESH"])


# ------------------------------------------------------------------ crops

def crop(src, box, out, pad=8):
    """Cut box (x0, y0, x1, y1 in image pixels, top-left origin) out of src into out (PNG)."""
    import numpy as np
    im = bpy.data.images.load(src)
    w, h = im.size
    a = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(a)
    bpy.data.images.remove(im)
    a = a.reshape(h, w, 4)[::-1]          # top row first
    x0, y0, x1, y1 = box
    x0, y0, x1, y1 = max(0, x0 - pad), max(0, y0 - pad), min(w, x1 + pad), min(h, y1 + pad)
    c = np.ascontiguousarray(a[y0:y1, x0:x1][::-1])
    o = bpy.data.images.new(os.path.basename(out), c.shape[1], c.shape[0])
    o.pixels.foreach_set(c.ravel())
    o.filepath_raw = out
    o.file_format = "PNG"
    o.save()
    bpy.data.images.remove(o)
    return out


def compare3(a, b, c, out, height=700):
    """Three pictures side by side (A01 cell | concept C part | the final wall)."""
    import numpy as np

    def load(p):
        im = bpy.data.images.load(p)
        w, h = im.size
        arr = np.empty(w * h * 4, np.float32)
        im.pixels.foreach_get(arr)
        bpy.data.images.remove(im)
        arr = arr.reshape(h, w, 4)
        s = height / h
        yi = np.minimum((np.arange(height) / s).astype(int), h - 1)
        xi = np.minimum((np.arange(int(w * s)) / s).astype(int), w - 1)
        return arr[yi][:, xi]
    ps = [load(p) for p in (a, b, c)]
    W = sum(p.shape[1] for p in ps) + 40
    canvas = np.ones((height, W, 4), np.float32)
    x = 0
    for p in ps:
        canvas[:, x:x + p.shape[1]] = p
        x += p.shape[1] + 20
    o = bpy.data.images.new(os.path.basename(out), W, height)
    o.pixels.foreach_set(np.ascontiguousarray(canvas).ravel())
    o.filepath_raw = out
    o.file_format = "PNG"
    o.save()
    bpy.data.images.remove(o)
    return out


# ------------------------------------------------------------------ UVs

def uvs(ob, salt=0, spread=3.7):
    """Metre UVs: vertical faces u along the face (horizontal), v up - brick courses stay level; flat faces x, y. Each
    connected part gets its own offset so repeated blocks do not show the same grain."""
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    mw = ob.matrix_world
    uv = bm.loops.layers.uv.verify()
    bm.faces.ensure_lookup_table()
    seen = set()
    for f0 in bm.faces:
        if f0.index in seen:
            continue
        stack, part = [f0], []
        seen.add(f0.index)
        while stack:
            f = stack.pop()
            part.append(f)
            for e in f.edges:
                for g in e.link_faces:
                    if g.index not in seen:
                        seen.add(g.index)
                        stack.append(g)
        c = sum((mw @ f.calc_center_median() for f in part), Vector()) / len(part)
        r = random.Random(hash((round(c.x, 1), round(c.y, 1), round(c.z, 1), salt)))
        ou, ov = r.random() * spread, r.random() * spread
        for f in part:
            n = (mw.to_3x3() @ f.normal).normalized()
            if abs(n.z) > .72:
                for l in f.loops:
                    p = mw @ l.vert.co
                    l[uv].uv = (p.x + ou, p.y + ov)
            else:
                t = Vector((-n.y, n.x, 0.0))
                t = t.normalized() if t.length > 1e-6 else Vector((1, 0, 0))
                for l in f.loops:
                    p = mw @ l.vert.co
                    l[uv].uv = (p.dot(t) + ou, p.z + ov)
    bm.to_mesh(me)
    bm.free()
    if me.uv_layers:
        me.uv_layers.active_index = 0
    return ob


def cyl_uvs(ob, axis="z", centre=None, salt=0):
    """UVs for turned parts: u round the axis (metres of arc at each vertex's radius, unwrapped at the seam per face),
    v along it."""
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    uv = bm.loops.layers.uv.verify()
    mw = ob.matrix_world
    ax = {"x": 0, "y": 1, "z": 2}[axis]
    oth = [i for i in range(3) if i != ax]
    r = random.Random(salt)
    ou = r.random() * 3
    for f in bm.faces:
        pts = [mw @ l.vert.co for l in f.loops]
        c = centre or mw.translation
        angs = [math.atan2(p[oth[1]] - c[oth[1]], p[oth[0]] - c[oth[0]]) for p in pts]
        base = angs[0]
        angs = [base + ((a - base + math.pi) % (2 * math.pi) - math.pi) for a in angs]
        for l, p, a in zip(f.loops, pts, angs):
            rad = math.hypot(p[oth[0]] - c[oth[0]], p[oth[1]] - c[oth[1]])
            n = (mw.to_3x3() @ f.normal).normalized()
            if abs(n[ax]) > .8:       # caps: plan projection
                l[uv].uv = (p[oth[0]] + ou, p[oth[1]])
            else:
                l[uv].uv = (a * max(rad, .3) + ou, p[ax])
    bm.to_mesh(me)
    bm.free()
    return ob


# ------------------------------------------------------------------ shapes

def _bevel_new(bm, new_faces, r, seg):
    if r <= 0:
        return
    es = {e for f in new_faces for e in f.edges}
    mat = new_faces[0].material_index
    res = bmesh.ops.bevel(bm, geom=list(es) + list({v for e in es for v in e.verts}), offset=r, offset_type="OFFSET",
                          segments=seg, profile=.5, affect="EDGES", clamp_overlap=True)
    for f in res["faces"]:          # the bevel's new faces take the block's slot (not slot 0)
        f.material_index = mat


def block(bm, centre, size, r=.06, seg=2, mat=0, rot=0.0, jitter=None):
    """A rounded box (its edges bevelled r with seg segments) centred at centre, size (x, y, z), turned rot about z."""
    hx, hy, hz = size[0] / 2, size[1] / 2, size[2] / 2
    r = min(r, hx * .45, hy * .45, hz * .45)
    res = bmesh.ops.create_cube(bm, size=1.0)
    vs = res["verts"]
    m = Matrix.Translation(Vector(centre)) @ Matrix.Rotation(rot, 4, "Z") @ Matrix.Diagonal((size[0], size[1], size[2], 1))
    bmesh.ops.transform(bm, matrix=m, verts=vs)
    faces = list({f for v in vs for f in v.link_faces})
    for f in faces:
        f.material_index = mat
    if seg > 0 and r > 0:
        _bevel_new(bm, faces, r, seg)
    return vs


def plate(bm, x0, x1, y0, y1, z0, z1, mat=0):
    """A plain box (no bevel), corners x0..x1, y0..y1, z0..z1."""
    k.prism([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], z0, z1, mat, bm)


def courses(bm, origin, u, n, width, height, row_h, unit=(1.2, 2.2), depth=.6, gap=.05, r=.07, seg=2, mat=0,
            seed=0, proud=.04, start_row=0, quoin=None, backing=True, back_mat=None):
    """Ashlar courses on a face: origin = the face's lower left (world), u = along it (unit), n = out of it (unit); blocks
    `depth` deep behind the face (their fronts proud up to `proud`), rows of row_h (a number or a list), lengths drawn in
    unit; quoin = (left, right) True to end a row on a full block each side (corners)."""
    rnd = random.Random(seed)
    u, n = Vector(u).normalized(), Vector(n).normalized()
    up = Vector((0, 0, 1))
    rows = []
    z = 0.0
    i = 0
    while z < height - 1e-6:
        h = row_h[i % len(row_h)] if isinstance(row_h, (list, tuple)) else row_h
        h = min(h, height - z)
        rows.append((z, h))
        z += h
        i += 1
    for ri, (z, h) in enumerate(rows):
        x = 0.0
        first = True
        while x < width - 1e-6:
            L = rnd.uniform(*unit)
            if first and (ri + start_row) % 2:
                L *= .5
            first = False
            if width - x < unit[0] * .6:
                L = width - x
            L = min(L, width - x)
            if width - x - L < unit[0] * .45:
                L = width - x
            pr = rnd.uniform(0, proud)
            c = Vector(origin) + u * (x + L / 2) + up * (z + h / 2) - n * (depth / 2 - pr)
            ang = math.atan2(u.y, u.x)
            block(bm, c, (L - gap, depth, h - gap), r, seg, mat, rot=ang)
            x += L
    if backing:   # the mortar bed behind the joints (a thin slab 6 cm behind the face), so no joint shows through
        o = Vector(origin) + n * -.06
        pts = [o, o + u * width, o + u * width + up * height, o + up * height]
        vs = [bm.verts.new(p) for p in pts]
        f = bm.faces.new(vs)
        if f.normal.dot(n) < 0:
            f.normal_flip()
        f.material_index = mat if back_mat is None else back_mat


def ring_points(cx, cz, rx, rz, a0, a1, n):
    return [(cx + rx * math.cos(a0 + (a1 - a0) * i / n), cz + rz * math.sin(a0 + (a1 - a0) * i / n)) for i in range(n + 1)]


def voussoirs(bm, centre, axis_u, n_out, r_in, r_out, depth, count, a0=0.0, a1=math.pi, gap=.04, r=.05, seg=1, mat=0,
              squash=1.0, keystone=0.0):
    """An arch ring of wedge stones (or bricks) in the plane of axis_u and up: centre (world) the springing's middle,
    r_in / r_out radii (squash scales the height: a segmental or elliptic arch), depth along -n_out from the face."""
    u, n = Vector(axis_u).normalized(), Vector(n_out).normalized()
    up = Vector((0, 0, 1))
    c0 = Vector(centre)
    step = (a1 - a0) / count
    for i in range(count):
        t0, t1 = a0 + i * step + gap / (2 * r_in), a0 + (i + 1) * step - gap / (2 * r_in)
        ro = r_out + (keystone if i == count // 2 and count % 2 else 0.0)
        pts = []
        for rr, tt in ((r_in, t0), (ro, t0), (ro, t1), (r_in, t1)):
            pts.append(c0 + u * (rr * math.cos(tt)) + up * (rr * math.sin(tt) * squash))
        front = [bm.verts.new(p) for p in pts]
        back = [bm.verts.new(p - n * depth) for p in pts]
        fs = [bm.faces.new(front[::-1])]
        fs.append(bm.faces.new(back))
        for j in range(4):
            a, b = j, (j + 1) % 4
            fs.append(bm.faces.new((front[a], front[b], back[b], back[a])))
        for f in fs:
            f.material_index = mat
        bmesh.ops.recalc_face_normals(bm, faces=fs)
        if seg > 0 and r > 0:
            _bevel_new(bm, fs, r, seg)


def tube(bm, a, b, radius, seg=12, mat=0, cap=True):
    """A cylinder from a to b."""
    a, b = Vector(a), Vector(b)
    d = b - a
    L = d.length
    q = d.normalized().to_track_quat("Z", "Y")
    res = bmesh.ops.create_cone(bm, cap_ends=cap, cap_tris=False, segments=seg, radius1=radius, radius2=radius, depth=L)
    m = Matrix.Translation((a + b) / 2) @ q.to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=m, verts=res["verts"])
    for f in {f for v in res["verts"] for f in v.link_faces}:
        f.material_index = mat
        f.smooth = True
    return res["verts"]


def ball(bm, c, radius, seg=16, rings=10, mat=0, scale=(1, 1, 1)):
    res = bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=radius)
    m = Matrix.Translation(Vector(c)) @ Matrix.Diagonal((scale[0], scale[1], scale[2], 1))
    bmesh.ops.transform(bm, matrix=m, verts=res["verts"])
    for f in {f for v in res["verts"] for f in v.link_faces}:
        f.material_index = mat
        f.smooth = True
    return res["verts"]


def lathe_into(bm, profile, centre, segments=32, mat=0, close_top=True, close_bottom=True, axis="z", smooth=True):
    """k.lathe into an existing bmesh at centre; axis 'z' (up), 'x' or 'y'."""
    src = k.lathe(profile, segments, close_top=close_top, close_bottom=close_bottom, mat=mat, smooth=smooth)
    rot = {"z": Matrix.Identity(4), "x": Matrix.Rotation(math.pi / 2, 4, "Y"), "y": Matrix.Rotation(-math.pi / 2, 4, "X")}[axis]
    src.transform(Matrix.Translation(Vector(centre)) @ rot)
    me = bpy.data.meshes.new("_tmp")
    src.to_mesh(me)
    src.free()
    nv = len(bm.verts)
    bm.from_mesh(me)
    bpy.data.meshes.remove(me)
    bm.verts.ensure_lookup_table()
    return bm.verts[nv:]


def merge(bm, part, m=None):
    """Move everything of bmesh `part` (freed) into bm, through matrix m."""
    if m is not None:
        part.transform(m)
    me = bpy.data.meshes.new("_tmp")
    part.to_mesh(me)
    part.free()
    nv = len(bm.verts)
    bm.from_mesh(me)
    bpy.data.meshes.remove(me)
    bm.verts.ensure_lookup_table()
    return bm.verts[nv:]


def axis_frame(origin, axis):
    """A matrix taking local z to `axis` ('x', 'y', 'z' or a vector) at origin."""
    if isinstance(axis, str):
        axis = {"x": (1, 0, 0), "y": (0, 1, 0), "z": (0, 0, 1)}[axis]
    q = Vector(axis).normalized().to_track_quat("Z", "Y")
    return Matrix.Translation(Vector(origin)) @ q.to_matrix().to_4x4()


def gear(bm, centre, axis, r, thick, teeth, tooth=.16, mat=0, hub=.25):
    """A spur gear: a toothed outline extruded `thick` along axis, centred at centre."""
    pts = []
    for i in range(teeth):
        a0 = 2 * math.pi * i / teeth
        da = 2 * math.pi / teeth
        for f, rr in ((0, r), (.18, r), (.3, r + tooth), (.62, r + tooth), (.74, r), (1.0, r)):
            if f == 1.0:
                continue
            a = a0 + da * f
            pts.append((rr * math.cos(a), rr * math.sin(a)))
    part = k.prism(pts, -thick / 2, thick / 2, mat)
    bmesh.ops.triangulate(part, faces=[f for f in part.faces if len(f.verts) > 4], quad_method="BEAUTY",
                          ngon_method="EAR_CLIP")
    merge(bm, part, axis_frame(centre, axis))


def transform_verts(bm, verts, m):
    bmesh.ops.transform(bm, matrix=m, verts=list(verts))


def rivets(bm, pts, n_out, radius=.07, mat=0, seg=8):
    """Domed rivet heads at pts, facing n_out."""
    n = Vector(n_out).normalized()
    q = n.to_track_quat("Z", "Y").to_matrix().to_4x4()
    for p in pts:
        res = bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=4, radius=radius)
        m = Matrix.Translation(Vector(p)) @ q @ Matrix.Diagonal((1, 1, .55, 1))
        bmesh.ops.transform(bm, matrix=m, verts=res["verts"])
        for f in {f for v in res["verts"] for f in v.link_faces}:
            f.material_index = mat
            f.smooth = True

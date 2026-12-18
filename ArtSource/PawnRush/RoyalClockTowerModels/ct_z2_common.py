"""Royal clock tower Z2 (ct-lower, R1098): the shapes, UVs, stills and crops the zone's part scripts share.

    import ct_z2_common as z

Everything is built in Blender's frame of the builder's section (ct_kit.at: Blender (x, y, z) = Unity (x, z, y)), so the
three zones assemble in one scene without moving anything. A part script fills a Mesh (one object, one bmesh: real bevels
from bmesh.ops.bevel, not modifiers) and turns it into an object in a "Z2 <part>" collection.

UVs (metres, as ct_kit.preview_materials and Unity draw them):
  - planar per face, u along the piece's grain when the face holds it (CT_Wood's planks run along u);
  - turned pieces: u round the axis (metres of arc), v along it (CT_Brass's bright bands then run along the axis);
  - stone blocks ("stone" mode): every face of a block maps onto one drawn stone of CT_Stone (STONE_RECTS), so a modelled
    stone never shows the texture's joints through its middle.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ct_kit as k   # noqa: E402
import bmesh   # noqa: E402
import bpy   # noqa: E402
from mathutils import Matrix, Vector   # noqa: E402


def place(bm, mx):
    """bm.transform(mx), the faces kept outward when mx mirrors (12-16: frames built as (a, a x up, up) are left-handed;
    the boxes, turned pieces and plates placed by them came out inside out and Unity culled their outer faces - the stair's
    step blocks vanished, its treads and many props read as hollow trays)."""
    mx = mx.to_4x4() if len(mx) == 3 else mx
    bm.transform(mx)
    if mx.to_3x3().determinant() < 0:
        bmesh.ops.reverse_faces(bm, faces=list(bm.faces))

TAU = math.tau
OUT = os.path.join(HERE, "stills", "z2")
REF = os.path.join(OUT, "ref")
BLENDER = r"C:\Program Files\Blender Foundation\Blender 5.2\blender.exe"

# CT_Stone's drawn stones (pixels of the 1024 tile, top-left origin), the tile 3 m.
_STONE_PX = [(30, 12, 355, 246), (372, 12, 697, 246), (712, 12, 1016, 246), (166, 268, 508, 503), (522, 268, 835, 503),
             (24, 522, 355, 758), (368, 522, 690, 758), (702, 522, 1016, 758), (154, 778, 480, 1013),
             (494, 778, 828, 1013)]
STONE_TILE = 3.0
STONE_RECTS = [(x0 / 1024 * STONE_TILE, (1 - y1 / 1024) * STONE_TILE, x1 / 1024 * STONE_TILE, (1 - y0 / 1024) * STONE_TILE)
               for x0, y0, x1, y1 in _STONE_PX]


def U(x, y, z):
    """A builder (Unity) point -> Blender."""
    return Vector((x, z, y))


# ------------------------------------------------------------------ the scene

def clear_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
    for me in list(bpy.data.meshes):
        bpy.data.meshes.remove(me)


def collection(name):
    """The zone's collection "Z2 <name>" (made once), linked under the scene."""
    full = name if name.startswith("Z2 ") else "Z2 " + name
    c = bpy.data.collections.get(full)
    if c is None:
        c = bpy.data.collections.new(full)
        bpy.context.scene.collection.children.link(c)
    return c


def only(*names):
    """Render only these collections (others hidden from render)."""
    keep = {n if n.startswith("Z2 ") else "Z2 " + n for n in names}
    for c in bpy.data.collections:
        c.hide_render = c.name not in keep


def show_all():
    for c in bpy.data.collections:
        c.hide_render = False


# ------------------------------------------------------------------ the mesh accumulator

class Mesh:
    """One object's geometry: pieces are made in a scratch bmesh, bevelled, UV'd and appended here."""

    def __init__(self):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")
        self.slots = []

    def mi(self, slot):
        key = k.slot_key(slot)
        if key not in self.slots:
            self.slots.append(key)
        return self.slots.index(key)

    def append(self, src, slot, uvmode="planar", grain=None, rect=None, smooth=True, sharp=50.0):
        """src: a scratch bmesh (consumed). uvmode: planar (grain: a Vector or None), stone (rect: a STONE_RECTS
        index or None for random), keep (src has UVMap already)."""
        if uvmode == "planar":
            planar_uvs(src, grain)
        elif uvmode == "stone":
            stone_uvs(src, rect)
        suv = src.loops.layers.uv.get("UVMap") or src.loops.layers.uv.new("UVMap")
        mat = self.mi(slot) if slot is not None else None
        src.verts.index_update()
        vm = [self.bm.verts.new(v.co) for v in src.verts]
        for f in src.faces:
            try:
                nf = self.bm.faces.new([vm[v.index] for v in f.verts])
            except ValueError:
                continue
            nf.material_index = mat if mat is not None else f.material_index
            nf.smooth = smooth
            for l0, l1 in zip(f.loops, nf.loops):
                l1[self.uv].uv = l0[suv].uv
        # hard edges where faces meet sharply (the bevels carry the roundness)
        src.free()

    def obj(self, name, col, weighted=True):
        me = bpy.data.meshes.new(name)
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=1e-5)
        self.bm.normal_update()
        for e in self.bm.edges:
            if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(60):
                e.smooth = False
        self.bm.to_mesh(me)
        self.bm.free()
        ob = bpy.data.objects.new(name, me)
        col.objects.link(ob)
        for s in self.slots:
            me.materials.append(k.slot(s))
        if weighted:
            w = ob.modifiers.new("WeightedNormal", "WEIGHTED_NORMAL")
            w.keep_sharp = True
            w.mode = "FACE_AREA"
        return ob


# ------------------------------------------------------------------ UVs

def _basis(n, grain):
    n = n.normalized() if n.length > 1e-9 else Vector((0, 0, 1))
    if grain is not None:
        g = Vector(grain).normalized()
        if abs(n.dot(g)) < .85:
            u = (g - n * n.dot(g)).normalized()
            return u, n.cross(u)
    ax = max(range(3), key=lambda i: abs(n[i]))
    if ax == 2:
        u = Vector((1, 0, 0))
    elif ax == 1:
        u = Vector((1, 0, 0))
    else:
        u = Vector((0, 1, 0))
    u = (u - n * n.dot(u)).normalized()
    return u, n.cross(u)


def planar_uvs(bm, grain=None):
    uvl = bm.loops.layers.uv.get("UVMap") or bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        u, v = _basis(f.normal, grain)
        for l in f.loops:
            l[uvl].uv = (l.vert.co.dot(u), l.vert.co.dot(v))


def stone_uvs(bm, rect=None, fill=.97):
    """Every face onto one drawn stone of CT_Stone: the face's extent along its two axes fills the rect."""
    uvl = bm.loops.layers.uv.get("UVMap") or bm.loops.layers.uv.new("UVMap")
    lo = Vector([min(v.co[i] for v in bm.verts) for i in range(3)])
    hi = Vector([max(v.co[i] for v in bm.verts) for i in range(3)])
    rng = random.Random(int(abs(lo.x * 131 + lo.y * 71 + lo.z * 37) * 10))
    r = STONE_RECTS[rect if rect is not None else rng.randrange(len(STONE_RECTS))]
    flip = rng.random() < .5
    for f in bm.faces:
        n = f.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        a, b = [i for i in range(3) if i != ax]
        # the longer extent runs along the stone's width
        if (hi[a] - lo[a]) < (hi[b] - lo[b]):
            a, b = b, a
        for l in f.loops:
            p = l.vert.co
            s = (p[a] - lo[a]) / max(hi[a] - lo[a], 1e-6)
            t = (p[b] - lo[b]) / max(hi[b] - lo[b], 1e-6)
            if flip:
                s = 1 - s
            s = .5 + (s - .5) * fill
            t = .5 + (t - .5) * fill
            l[uvl].uv = (r[0] + s * (r[2] - r[0]), r[1] + t * (r[3] - r[1]))


def turned_uvs(bm, axis_origin, axis_dir):
    """u round the axis (metres of arc at each vertex's radius), v along it."""
    uvl = bm.loops.layers.uv.get("UVMap") or bm.loops.layers.uv.new("UVMap")
    a = Vector(axis_dir).normalized()
    o = Vector(axis_origin)
    ref = Vector((1, 0, 0)) if abs(a.x) < .9 else Vector((0, 1, 0))
    e1 = (ref - a * a.dot(ref)).normalized()
    e2 = a.cross(e1)
    for f in bm.faces:
        cen = f.calc_center_median() - o
        ac = math.atan2(cen.dot(e2), cen.dot(e1))
        if abs(f.normal.dot(a)) > .8:   # caps: planar
            for l in f.loops:
                d = l.vert.co - o
                l[uvl].uv = (d.dot(e1), d.dot(e2))
            continue
        for l in f.loops:
            d = l.vert.co - o
            ang = math.atan2(d.dot(e2), d.dot(e1))
            while ang - ac > math.pi:
                ang -= TAU
            while ac - ang > math.pi:
                ang += TAU
            rr = (d - a * d.dot(a)).length
            l[uvl].uv = (ang * max(rr, .05), d.dot(a))


# ------------------------------------------------------------------ bevel

def bevel_bm(bm, width, segments=2, angle=30.0, edges=None):
    if width <= 0:
        return
    bm.normal_update()
    if edges is None:
        edges = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(angle)]
    if not edges:
        return
    bmesh.ops.bevel(bm, geom=edges, offset=width, offset_type="OFFSET", segments=segments, profile=.5,
                    affect="EDGES", clamp_overlap=True)
    bm.normal_update()


def frame(p0, direction, up=None):
    """A matrix at p0 taking local +z onto `direction` (local x roughly towards `up` x direction)."""
    d = Vector(direction).normalized()
    q = d.to_track_quat("Z", "Y" if abs(d.y) < .9 else "X")
    return Matrix.Translation(Vector(p0)) @ q.to_matrix().to_4x4()


# ------------------------------------------------------------------ pieces

def box(m, x0, x1, y0, y1, z0, z1, slot, bev=.03, seg=2, uv="planar", grain=None, rect=None, mx=None, jitter=0.0,
        rng=None):
    """An axis box (Blender coords) with rounded edges; mx (optional) turns it about the world origin afterwards."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    sx, sy, sz = abs(x1 - x0), abs(y1 - y0), abs(z1 - z0)
    bmesh.ops.scale(bm, vec=(sx, sy, sz), verts=bm.verts)
    bmesh.ops.translate(bm, vec=((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), verts=bm.verts)
    if jitter and rng is not None:   # a hand-cut stone: its faces a touch off square
        for v in bm.verts:
            v.co += Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1))) * jitter
    bevel_bm(bm, min(bev, sx * .45, sy * .45, sz * .45), seg, edges=list(bm.edges))
    if uv == "stone":
        stone_uvs(bm, rect)
        uvmode = "keep"
    else:
        uvmode = "planar"
    if mx is not None:
        place(bm, mx)
        if uvmode == "planar":
            planar_uvs(bm, (mx.to_3x3() @ Vector(grain)) if grain is not None else None)
            uvmode = "keep"
    m.append(bm, slot, uvmode, grain=grain)


def relief(m, x0, x1, y0, y1, z0, z1, out, slot="stone", bev=.035, seg=1, rect=None, uv="stone", grain=None, rng=None,
           jitter=0.0):
    """A stone (or board) standing proud of a core: only the edges round its face towards `out` (a unit axis vector)
    are rounded, its back face (into the core) is left out - half the faces of a full block."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    sx, sy, sz = abs(x1 - x0), abs(y1 - y0), abs(z1 - z0)
    bmesh.ops.scale(bm, vec=(sx, sy, sz), verts=bm.verts)
    bmesh.ops.translate(bm, vec=((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), verts=bm.verts)
    if jitter and rng is not None:
        for v in bm.verts:
            v.co += Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1))) * jitter
    bm.normal_update()
    o = Vector(out)
    front = [f for f in bm.faces if f.normal.dot(o) > .9]
    back = [f for f in bm.faces if f.normal.dot(o) < -.9]
    edges = list({e for f in front for e in f.edges})
    lim = min(sx, sy, sz) * .45
    if bev > 0:
        bmesh.ops.bevel(bm, geom=edges, offset=min(bev, lim), offset_type="OFFSET", segments=seg, profile=.5,
                        affect="EDGES", clamp_overlap=True)
    bm.normal_update()
    back = [f for f in bm.faces if f.normal.dot(o) < -.9]
    bmesh.ops.delete(bm, geom=back, context="FACES_ONLY")
    if uv == "stone":
        stone_uvs(bm, rect)
        m.append(bm, slot, "keep")
    else:
        m.append(bm, slot, "planar", grain=grain)


def course(m, axis, a0, a1, z0, z1, face, out, rng, lmin=.8, lmax=1.4, depth=.06, bev=.035, joint=.03, slot="stone",
           skip=()):
    """One course of relief stones along `axis` ('x' or 'y', Blender) from a0 to a1, heights z0..z1, its face plane at
    `face` (the core's face coordinate on the other horizontal axis) standing `depth` out towards out (+1 / -1).
    skip: (b0, b1) spans left open (a slot)."""
    a = a0
    pieces = []
    while a < a1 - .05:
        L = rng.uniform(lmin, lmax)
        b = min(a + L, a1)
        if a1 - b < lmin * .5:
            b = a1
        pieces.append((a, b))
        a = b
    for (p, q) in pieces:
        segs = [(p, q)]
        for s0, s1 in skip:
            nxt = []
            for u, v in segs:
                if v <= s0 or u >= s1:
                    nxt.append((u, v))
                else:
                    if u < s0:
                        nxt.append((u, s0))
                    if v > s1:
                        nxt.append((s1, v))
            segs = nxt
        for u, v in segs:
            if v - u < .08:
                continue
            f0, f1 = (face - .02, face + depth) if out > 0 else (face - depth, face + .02)
            if axis == "x":
                relief(m, u + joint / 2, v - joint / 2, f0, f1, z0 + joint / 2, z1 - joint / 2, (0, out, 0), slot,
                       bev=bev)
            else:
                relief(m, f0, f1, u + joint / 2, v - joint / 2, z0 + joint / 2, z1 - joint / 2, (out, 0, 0), slot,
                       bev=bev)


def ashlar(m, axis, a0, a1, z0, z1, face, out, seed, course_h=.6, **kw):
    """Relief stone courses z0..z1 (bond staggered by the random lengths)."""
    rng = random.Random(seed)
    z = z0
    while z < z1 - .05:
        h = min(course_h, z1 - z)
        if z1 - (z + h) < course_h * .4:
            h = z1 - z
        course(m, axis, a0, a1, z, z + h, face, out, rng, **kw)
        z += h


def obox(m, centre, size, slot, mx_rot=None, bev=.03, seg=2, grain=(1, 0, 0), uv="planar"):
    """A box of `size` round `centre`, turned by mx_rot (a 3x3/4x4 rotation about its centre)."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    bevel_bm(bm, min(bev, *(s * .45 for s in size)), seg, edges=list(bm.edges))
    if uv == "stone":
        stone_uvs(bm)
    else:
        planar_uvs(bm, grain)
    r = (mx_rot.to_4x4() if mx_rot is not None else Matrix.Identity(4))
    place(bm, Matrix.Translation(Vector(centre)) @ r)
    m.append(bm, slot, "keep")


def lathe(m, profile, slot, mx, seg=32, close_top=False, close_bottom=False, bev=0.0, angle=360.0, start=0.0, uv="turned"):
    """A turned piece: profile [(r, z)] round local z, placed by mx."""
    bm = k.lathe(profile, segments=seg, close_top=close_top, close_bottom=close_bottom, angle=angle, start=start)
    if bev:
        bevel_bm(bm, bev, 2, angle=40)
    if uv == "turned":
        turned_uvs(bm, (0, 0, 0), (0, 0, 1))
    else:
        planar_uvs(bm, None)
    place(bm, mx)
    m.append(bm, slot, "keep")


def cyl(m, p0, p1, r, slot, seg=24, bev=0.0, r1=None, caps=True):
    p0, p1 = Vector(p0), Vector(p1)
    L = (p1 - p0).length
    r1 = r if r1 is None else r1
    prof = ([(0, 0)] if caps else []) + [(r, 0), (r1, L)] + ([(0, L)] if caps else [])
    lathe(m, prof, slot, frame(p0, p1 - p0), seg=seg, bev=bev)


def tube(m, p0, p1, r_in, r_out, slot, seg=32, bev=0.01):
    """A ring band / thick washer along p0 -> p1."""
    p0, p1 = Vector(p0), Vector(p1)
    L = (p1 - p0).length
    prof = [(r_in, 0), (r_out, 0), (r_out, L), (r_in, L), (r_in, 0)]
    lathe(m, prof, slot, frame(p0, p1 - p0), seg=seg, bev=bev)


def ball(m, c, r, slot, seg=16, squash=1.0):
    prof = [(0, -r * squash)] + [(r * math.sin(math.pi * i / 8), -r * squash * math.cos(math.pi * i / 8)) for i in range(1, 8)] \
        + [(0, r * squash)]
    lathe(m, prof, slot, Matrix.Translation(Vector(c)), seg=seg)


def dome(m, c, normal, r, h, slot, seg=10):
    """A rivet head / boss on a surface."""
    prof = [(r, 0)] + [(r * math.cos(math.pi * .5 * i / 4), h * math.sin(math.pi * .5 * i / 4)) for i in range(1, 4)] + [(0, h)]
    lathe(m, prof, slot, frame(c, normal), seg=seg, close_bottom=True)


def torus(m, c, normal, R, r, slot, seg=32, rseg=10, arc=TAU, start=0.0):
    bm = bmesh.new()
    full = abs(arc - TAU) < 1e-6
    n = seg if full else seg + 1
    rings = []
    for i in range(n):
        a = start + arc * i / seg
        ca, sa = math.cos(a), math.sin(a)
        rings.append([bm.verts.new(((R + r * math.cos(b)) * ca, (R + r * math.cos(b)) * sa, r * math.sin(b)))
                      for b in (TAU * j / rseg for j in range(rseg))])
    for i in range(seg):
        A, B = rings[i], rings[(i + 1) % n]
        for j in range(rseg):
            bm.faces.new((A[j], B[j], B[(j + 1) % rseg], A[(j + 1) % rseg]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    turned_uvs(bm, (0, 0, 0), (0, 0, 1))
    place(bm, frame(c, normal))
    m.append(bm, slot, "keep")


def prism(m, outline, z0, z1, slot, mx, bev=.02, seg=2, grain=None, angle=30.0):
    """An outline [(x, y)] extruded z0..z1 in local space, bevelled on its sharp edges, placed by mx."""
    bm = k.prism(outline, z0, z1)
    bevel_bm(bm, bev, seg, angle=angle)
    planar_uvs(bm, grain)
    place(bm, mx)
    m.append(bm, slot, "keep")


def gear_outline(r_root, r_tip, teeth, tooth=.5, steps=1):
    """A spur gear's outline: `teeth` flat-topped teeth, `tooth` = the tooth's share of its pitch at the tip."""
    pts = []
    for i in range(teeth):
        a = TAU * i / teeth
        p = TAU / teeth
        w_tip = p * tooth * .5
        w_root = p * (tooth + .18) * .5
        for aa, rr in ((a - w_root, r_root), (a - w_tip, r_tip), (a + w_tip, r_tip), (a + w_root, r_root)):
            pts.append((rr * math.cos(aa), rr * math.sin(aa)))
    return pts


def ring_outline(r, n=48):
    return [(r * math.cos(TAU * i / n), r * math.sin(TAU * i / n)) for i in range(n)]


def gear(m, centre, normal, r_tip, teeth, thick, slot, rim=.18, hub=.22, spokes=6, spoke_w=None, curved=0.0,
         tooth_h=None, bev=.015, boss=True, spin=0.0):
    """A clock wheel: toothed rim (a ring with teeth), spokes (straight or swept by `curved` radians), a hub and boss.
    In its own plane, axis = normal."""
    th = tooth_h if tooth_h is not None else max(.06, r_tip * .12)
    if teeth == 0:
        th = 0.0
    r_root = r_tip - th
    mx = frame(centre, normal) @ Matrix.Rotation(spin, 4, "Z")
    # the toothed rim: outer gear outline, inner circle (as a lathe-like ring: two prisms joined by bridging)
    bm = bmesh.new()
    outer = gear_outline(r_root, r_tip, teeth) if teeth else ring_outline(r_tip, 40)
    inner_r = r_root - rim
    n_out = len(outer)
    lo_o = [bm.verts.new((x, y, -thick / 2)) for x, y in outer]
    hi_o = [bm.verts.new((x, y, thick / 2)) for x, y in outer]
    inner = [(inner_r * math.cos(math.atan2(y, x)), inner_r * math.sin(math.atan2(y, x))) for x, y in outer]
    lo_i = [bm.verts.new((x, y, -thick / 2)) for x, y in inner]
    hi_i = [bm.verts.new((x, y, thick / 2)) for x, y in inner]
    for i in range(n_out):
        j = (i + 1) % n_out
        bm.faces.new((lo_o[i], lo_o[j], hi_o[j], hi_o[i]))
        bm.faces.new((hi_i[i], hi_i[j], lo_i[j], lo_i[i]))
        bm.faces.new((hi_o[i], hi_o[j], hi_i[j], hi_i[i]))
        bm.faces.new((lo_i[i], lo_i[j], lo_o[j], lo_o[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bevel_bm(bm, bev, 1, angle=40)
    turned_uvs(bm, (0, 0, 0), (0, 0, 1))
    place(bm, mx)
    m.append(bm, slot, "keep")
    # hub and boss
    if hub > 0:
        lathe(m, [(0, -thick * .7), (hub, -thick * .7), (hub, thick * .7), (0, thick * .7)], slot, mx, seg=24, bev=.01)
        if boss:
            lathe(m, [(0, 0), (hub * .55, 0), (hub * .55, thick * .9), (hub * .4, thick * 1.2), (0, thick * 1.25)], slot,
                  mx @ Matrix.Translation((0, 0, thick * .5)), seg=20)
    # spokes
    sw = spoke_w if spoke_w is not None else max(.05, r_tip * .09)
    for i in range(spokes):
        a = TAU * i / spokes
        if curved:
            N = 10
            cl = []
            for st in range(N + 1):
                t = st / N
                rr = hub * .7 + (inner_r + rim * .4 - hub * .7) * t
                aa = a + curved * math.sin(t * math.pi * .5)
                cl.append((Vector((rr * math.cos(aa), rr * math.sin(aa), 0)), sw * (1.7 - .8 * t)))
            ribbon(m, cl, thick * .8, slot, mx, bev=min(.02, sw * .3))
        else:
            rot = Matrix.Rotation(a, 4, "Z")
            L = inner_r + rim * .3 - hub * .8
            c = rot @ Vector((hub * .8 + L / 2, 0, 0))
            obox(m, mx @ c, (L, sw, thick * .75), slot, mx_rot=mx.to_3x3().to_4x4() @ rot, bev=.012, seg=1)


def ribbon(m, centreline, thick, slot, mx, bev=.01):
    """A flat bar along a centreline [(Vector in the local xy plane, width)], `thick` along local z, placed by mx."""
    bm = bmesh.new()
    rows = []
    n = len(centreline)
    for i, (p, w) in enumerate(centreline):
        q0 = centreline[max(0, i - 1)][0]
        q1 = centreline[min(n - 1, i + 1)][0]
        d = (q1 - q0).normalized()
        nn = Vector((-d.y, d.x, 0))
        rows.append([bm.verts.new(p + nn * (w / 2) * sx + Vector((0, 0, thick / 2 * sz))) for sx, sz in
                     ((-1, -1), (1, -1), (1, 1), (-1, 1))])
    for i in range(n - 1):
        A, B = rows[i], rows[i + 1]
        for j in range(4):
            bm.faces.new((A[j], A[(j + 1) % 4], B[(j + 1) % 4], B[j]))
    bm.faces.new(list(reversed(rows[0])))
    bm.faces.new(rows[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bevel_bm(bm, bev, 1, angle=50)
    planar_uvs(bm)
    place(bm, mx)
    m.append(bm, slot, "keep")


ROPE_TILE = .3   # CT_Rope's tile (ct_textures.json)


def rope_path(m, pts, rt, slot="rope", rseg=8, v0=0.0, caps=True):
    """A rope of radius rt along the points `pts` (12-16): round it the texture is exactly one tile (no seam - an uneven
    wrap left a thin dark line down every rope), along it v in metres from v0 (WindingDrum slides the falls' texture
    along v). Its rings follow the path without twisting."""
    pts = [Vector(p) for p in pts]
    n = len(pts)
    tans = []
    for i in range(n):
        a, b = pts[max(i - 1, 0)], pts[min(i + 1, n - 1)]
        tans.append((b - a).normalized())
    ref = Vector((0, 0, 1)) if abs(tans[0].z) < .9 else Vector((1, 0, 0))
    nrm = (ref - tans[0] * tans[0].dot(ref)).normalized()
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    rings, along, run = [], [], v0
    for i in range(n):
        t = tans[i]
        if i:
            nrm = (nrm - t * t.dot(nrm)).normalized()
            run += (pts[i] - pts[i - 1]).length
        b = t.cross(nrm)
        along.append(run)
        rings.append([bm.verts.new(pts[i] + (nrm * math.cos(q) + b * math.sin(q)) * rt)
                      for q in (TAU * j / rseg for j in range(rseg))])
    for i in range(n - 1):
        for j in range(rseg):
            jn = (j + 1) % rseg
            f = bm.faces.new((rings[i][j], rings[i + 1][j], rings[i + 1][jn], rings[i][jn]))
            for l, (ii, jj) in zip(f.loops, ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))):
                l[uvl].uv = (ROPE_TILE * jj / rseg, along[ii])
    if caps:
        for ring, flip in ((rings[0], True), (rings[-1], False)):
            f = bm.faces.new(list(reversed(ring)) if flip else ring)
            for l in f.loops:
                l[uvl].uv = (0.0, 0.0)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    m.append(bm, slot, "keep")


def bar(m, mx, p0, p1, w, t, slot, bev=.02):
    """A square bar from p0 to p1 (local points in the frame's xz plane), w across in that plane, t along local y."""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    rot = mx.to_3x3().to_4x4() @ Matrix.Rotation(-math.atan2(d.z, d.x), 4, "Y")
    obox(m, mx @ ((p0 + p1) / 2), (d.length, t, w), slot, mx_rot=rot, bev=bev, seg=2)


def chain(m, p_top, p_bot, slot, link=.12, wire=.022, seg=8, segs=14):
    """A chain of oval links between two points, alternate links turned 90 degrees."""
    p_top, p_bot = Vector(p_top), Vector(p_bot)
    d = p_bot - p_top
    L = d.length
    n = max(1, int(L / (link * .78)))
    base = frame(p_top, d)
    for i in range(n):
        t = (i + .5) * L / n
        bm = bmesh.new()
        # an oval: a stretched torus in local xz, long along z
        R, r = link * .3, wire
        rings = []
        for s in range(segs):
            a = TAU * s / segs
            cx, cz = R * math.cos(a), (link * .5 - R) * (1 if math.sin(a) >= 0 else -1) + R * math.sin(a)
            dirx, dirz = math.cos(a), math.sin(a)
            rings.append([bm.verts.new((cx + r * math.cos(b) * dirx, r * math.sin(b), cz + r * math.cos(b) * dirz))
                          for b in (TAU * j / seg for j in range(seg))])
        for s in range(segs):
            A, B = rings[s], rings[(s + 1) % segs]
            for j in range(seg):
                bm.faces.new((A[j], B[j], B[(j + 1) % seg], A[(j + 1) % seg]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        planar_uvs(bm)
        place(bm, base @ Matrix.Translation((0, 0, t)) @ Matrix.Rotation(math.pi / 2 * (i % 2), 4, "Z"))
        m.append(bm, slot, "keep")


def baluster(m, x, y, z0, h, slot, r=.07):
    """A02's baluster: a square foot and head, a plain turned shaft with a collar near each end."""
    q = r * 1.35
    box(m, x - q, x + q, y - q, y + q, z0, z0 + .07, slot, bev=.012, seg=1, grain=(0, 0, 1))
    box(m, x - q, x + q, y - q, y + q, z0 + h - .07, z0 + h, slot, bev=.012, seg=1, grain=(0, 0, 1))
    prof = [(r * .9, 0), (r * 1.15, .03), (r * 1.15, .07), (r * .8, .1), (r * .8, h - .24), (r * 1.15, h - .21),
            (r * 1.15, h - .17), (r * .9, h - .14)]
    lathe(m, prof, slot, Matrix.Translation((x, y, z0 + .07)), seg=6)


# ------------------------------------------------------------------ stills and crops

def still(path, target, yaw, pitch, dist, size=(900, 900), lens=70, ortho=None):
    sc, cam = k.still_setup(*size, lens=lens)
    k.neutral_light(sc)
    try:
        sc.eevee.taa_render_samples = 48
        sc.eevee.use_raytracing = True
    except AttributeError:
        pass
    lm = bpy.data.materials.get(k.slot_key("lens"))
    if lm is not None:   # the clear lens: refraction in the stills (Unity: a transparent material)
        p = next(n for n in lm.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        p.inputs["Roughness"].default_value = .02
        p.inputs["IOR"].default_value = 1.45
        for attr, val in (("use_raytrace_refraction", True), ("surface_render_method", "DITHERED")):
            try:
                setattr(lm, attr, val)
            except (AttributeError, TypeError):
                pass
    if ortho:
        cam.data.type = "ORTHO"
        cam.data.ortho_scale = ortho
    else:
        cam.data.type = "PERSP"
    cam.data.clip_end = 1000
    k.aim(cam, target, yaw, pitch, dist)
    sc.render.filepath = path
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.render.render(write_still=True)
    return path


def trim(png, margin=14, thr=.93):
    """Crop a png to its ink (pixels darker than thr) plus a margin, in place."""
    import numpy as np
    im = bpy.data.images.load(png)
    w, h = im.size
    a = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(a)
    a = a.reshape(h, w, 4)
    ink = a[:, :, :3].min(axis=2) < thr
    ys, xs = np.nonzero(ink)
    bpy.data.images.remove(im)
    if len(xs) == 0:
        return png
    x0, x1 = max(0, xs.min() - margin), min(w, xs.max() + margin)
    y0, y1 = max(0, ys.min() - margin), min(h, ys.max() + margin)
    c = np.ascontiguousarray(a[y0:y1, x0:x1])
    o = bpy.data.images.new(os.path.basename(png), x1 - x0, y1 - y0, alpha=True)
    o.pixels.foreach_set(c.ravel())
    o.filepath_raw = png
    o.file_format = "PNG"
    o.save()
    bpy.data.images.remove(o)
    return png


def crop(sheet, box, name, do_trim=True):
    out = os.path.join(REF, name + ".png")
    src = k.sheet(sheet) if not os.path.isabs(sheet) else sheet
    k.crop(src, box, out)
    if do_trim:
        trim(out)
    return out


def compare(ref_png, render_png, out_png, height=700):
    trim(render_png)
    return k.compare(ref_png, render_png, out_png, height)


def compare_n(pngs, out_png, height=700):
    """Several pictures side by side (each `height` tall)."""
    import numpy as np
    arrs = []
    for p in pngs:
        a = k._pg._img(p)
        h, w = a.shape[:2]
        s = height / h
        yi = np.minimum((np.arange(height) / s).astype(int), h - 1)
        xi = np.minimum((np.arange(int(w * s)) / s).astype(int), w - 1)
        arrs.append(a[yi][:, xi])
    W = sum(a.shape[1] for a in arrs) + 20 * (len(arrs) - 1)
    c = np.ones((height, W, 4), np.float32)
    x = 0
    for a in arrs:
        c[:, x:x + a.shape[1]] = a
        x += a.shape[1] + 20
    o = bpy.data.images.new(os.path.basename(out_png), W, height)
    o.pixels.foreach_set(np.ascontiguousarray(c).ravel())
    o.filepath_raw = out_png
    o.file_format = "PNG"
    o.save()
    bpy.data.images.remove(o)
    return out_png


def save(blend_name):
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, blend_name))


def report(objs, label):
    t = k.tris(objs)
    print("[ct_z2] %s: %d objects, %d tris" % (label, len(objs), t))
    return t

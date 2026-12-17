"""pg_core: the small geometry kernel of the procedural room system.

Everything in a room is a PIECE: a closed solid built from a few numbers, with its edges cut back (bevel) and
attributes that the materials read:
  tone  one random number per piece  -> one step of value, hue and roughness per block, plank or tile
  var   a variant index per piece    -> which of the material's colours the piece takes (0, 1, 2, 3)
  edge  1 on the cut-back outer edges -> pale, polished edges (computed from the finished mesh, never painted by hand)
  cav   1 on cut-back inner corners   -> a darker glaze where two faces meet
Pieces are collected in a Part (one mesh, one material, many pieces), finished once, then placed as instances.

Units are metres. Rooms use x across the hall, y along it (the camera looks toward +y), z up.
Wall parts are built in WALL SPACE: u (= x) runs along the wall, z is up, the wall face is the plane y = 0 and the
room is on the -y side. A matrix then stands the wall where the room needs it.
"""
import bpy
import bmesh
import math
import random
import hashlib
import numpy as np
from mathutils import Vector, Matrix

TAU = math.tau


# ------------------------------------------------------------------ scene
def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def collection(name, parent=None):
    col = bpy.data.collections.new(name)
    (parent or bpy.context.scene.collection).children.link(col)
    return col


class Rng:
    """A named random stream: the same name and seed always give the same numbers, whatever else was built."""

    def __init__(self, seed, name='root'):
        self.seed, self.name = seed, name
        h = hashlib.md5(('%s/%s' % (seed, name)).encode()).hexdigest()
        self.r = random.Random(int(h[:12], 16))

    def child(self, name):
        return Rng(self.seed, self.name + '/' + str(name))

    def u(self, a=0.0, b=1.0):
        return self.r.uniform(a, b)

    def pick(self, seq):
        return seq[self.r.randrange(len(seq))]

    def tone(self):
        return self.r.random()


# ------------------------------------------------------------------ pieces
class Part:
    """A mesh under construction: add pieces, then build() it into an object."""

    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.l_tone = self.bm.faces.layers.float.new('tone')
        self.l_var = self.bm.faces.layers.float.new('var')
        self.uv = self.bm.loops.layers.uv.new('UVMap')

    # -- low level
    def _stamp(self, faces, tone, var):
        for f in faces:
            f[self.l_tone] = tone
            f[self.l_var] = var

    def _add(self, verts, faces, tone=0.5, var=0.0, M=None, uvs=None, fix=False):
        """verts: list of 3D points; faces: lists of indices. Returns the new faces."""
        vs = [self.bm.verts.new((M @ Vector(v)) if M is not None else v) for v in verts]
        out = []
        for f in faces:
            try:
                face = self.bm.faces.new([vs[i] for i in f])
            except ValueError:
                continue
            out.append(face)
            if uvs is not None:
                for loop, i in zip(face.loops, f):
                    loop[self.uv].uv = uvs[i]
        self._stamp(out, tone, var)
        if fix and out:
            bmesh.ops.recalc_face_normals(self.bm, faces=out)
        return out

    def box(self, lo, hi, tone=0.5, var=0.0, M=None):
        (x0, y0, z0), (x1, y1, z1) = lo, hi
        x0, x1 = min(x0, x1), max(x0, x1)
        y0, y1 = min(y0, y1), max(y0, y1)
        z0, z1 = min(z0, z1), max(z0, z1)
        v = [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
        f = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
        return self._add(v, f, tone, var, M)

    def prism(self, poly, a0, a1, axis='y', tone=0.5, var=0.0, M=None):
        """A flat outline pushed through a depth. poly: [(u, v)].
        axis 'y': (u, v) = (x, z);  axis 'z': (u, v) = (x, y);  axis 'x': (u, v) = (y, z)."""
        n = len(poly)

        def p3(u, v, a):
            return {'y': (u, a, v), 'z': (u, v, a), 'x': (a, u, v)}[axis]
        verts = [p3(u, v, a0) for u, v in poly] + [p3(u, v, a1) for u, v in poly]
        faces = [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))]
        for i in range(n):
            j = (i + 1) % n
            faces.append((i, i + n, j + n, j))
        return self._add(verts, faces, tone, var, M, fix=True)

    def lathe(self, prof, seg=32, tone=0.5, var=0.0, M=None, arc=TAU, start=0.0):
        """A turned shape: prof = [(radius, z)] from the bottom of the axis to the top (a closed solid when both ends
        sit on the axis, radius 0)."""
        verts, faces = [], []
        closed = abs(arc - TAU) < 1e-6
        cols = seg if closed else seg + 1
        ring_of = []
        for (r, z) in prof:
            if r < 1e-6:
                ring_of.append([len(verts)])
                verts.append((0.0, 0.0, z))
            else:
                ids = []
                for s in range(cols):
                    a = start + arc * s / seg
                    ids.append(len(verts))
                    verts.append((r * math.cos(a), r * math.sin(a), z))
                ring_of.append(ids)
        for k in range(len(prof) - 1):
            A, B = ring_of[k], ring_of[k + 1]
            for s in range(seg):
                s2 = (s + 1) % cols if closed else s + 1
                if len(A) == 1 and len(B) == 1:
                    continue
                if len(A) == 1:
                    faces.append((A[0], B[s2], B[s]))
                elif len(B) == 1:
                    faces.append((A[s], A[s2], B[0]))
                else:
                    faces.append((A[s], A[s2], B[s2], B[s]))
        return self._add(verts, faces, tone, var, M, fix=True)

    def tube(self, path, radius, seg=10, tone=0.5, var=0.0, M=None, caps=True):
        """A round rod along a path of 3D points. radius: one number or one per point."""
        pts = [Vector(p) for p in path]
        n = len(pts)
        rad = list(radius) if isinstance(radius, (list, tuple)) else [radius] * n
        tang = []
        for i in range(n):
            a = pts[max(0, i - 1)]
            b = pts[min(n - 1, i + 1)]
            tang.append((b - a).normalized())
        ref = Vector((0, 0, 1)) if abs(tang[0].z) < 0.9 else Vector((1, 0, 0))
        nrm = (ref - tang[0] * ref.dot(tang[0])).normalized()
        verts, faces = [], []
        for i in range(n):
            if i > 0:
                q = tang[i - 1].rotation_difference(tang[i])
                nrm = (q @ nrm).normalized()
            bi = tang[i].cross(nrm).normalized()
            for s in range(seg):
                a = TAU * s / seg
                verts.append(tuple(pts[i] + (nrm * math.cos(a) + bi * math.sin(a)) * rad[i]))
        for i in range(n - 1):
            for s in range(seg):
                s2 = (s + 1) % seg
                faces.append((i * seg + s, i * seg + s2, (i + 1) * seg + s2, (i + 1) * seg + s))
        if caps:
            faces.append(tuple(range(seg - 1, -1, -1)))
            faces.append(tuple(range((n - 1) * seg, n * seg)))
        return self._add(verts, faces, tone, var, M, fix=True)

    def band(self, path, width, proj, tone=0.5, var=0.0, M=None, base=0.0, sink=0.0):
        """A flat moulding of rectangular section that follows an outline drawn on a wall (wall space: the wall is the
        plane y = base, the room on the -y side). path: [(u, z)]; the band lies on the LEFT of the direction of
        travel, `width` wide, and stands `proj` out of the wall; `sink` pushes its back into the wall.
        Each call makes one closed piece, so a long run cut into several calls becomes stones with joints."""
        pts = [Vector((p[0], p[1])) for p in path]
        n = len(pts)
        offs = []
        for i in range(n):
            d0 = (pts[i] - pts[i - 1]).normalized() if i > 0 else None
            d1 = (pts[i + 1] - pts[i]).normalized() if i < n - 1 else None
            if d0 is None:
                d0 = d1
            if d1 is None:
                d1 = d0
            n0 = Vector((-d0.y, d0.x))
            n1 = Vector((-d1.y, d1.x))
            m = n0 + n1
            if m.length < 1e-6:
                m = n0.copy()
            m.normalize()
            k = 1.0 / max(0.35, m.dot(n0))
            offs.append(pts[i] + m * width * k)
        verts = []
        for i in range(n):
            a, b = pts[i], offs[i]
            verts += [(a.x, base + sink, a.y), (a.x, base - proj, a.y), (b.x, base - proj, b.y), (b.x, base + sink, b.y)]
        faces = []
        for i in range(n - 1):
            a, b = i * 4, (i + 1) * 4
            for s in range(4):
                s2 = (s + 1) % 4
                faces.append((a + s, a + s2, b + s2, b + s))
        faces.append((0, 3, 2, 1))
        e = (n - 1) * 4
        faces.append((e, e + 1, e + 2, e + 3))
        return self._add(verts, faces, tone, var, M, fix=True)

    def sheet(self, grid, tone=0.5, var=0.0, M=None, uv_rect=None):
        """A sheet from a grid of points grid[i][j] (i across, j down). uv_rect (u0, v0, u1, v1) lays UVs over it."""
        ni, nj = len(grid), len(grid[0])
        verts = [grid[i][j] for i in range(ni) for j in range(nj)]
        uvs = None
        if uv_rect is not None:
            u0, v0, u1, v1 = uv_rect
            uvs = [(u0 + (u1 - u0) * i / (ni - 1), v0 + (v1 - v0) * j / (nj - 1)) for i in range(ni) for j in range(nj)]
        faces = []
        for i in range(ni - 1):
            for j in range(nj - 1):
                faces.append((i * nj + j, (i + 1) * nj + j, (i + 1) * nj + j + 1, i * nj + j + 1))
        return self._add(verts, faces, tone, var, M, uvs)

    def poly(self, pts, tone=0.5, var=0.0, M=None, uvs=None):
        """One flat face from 3D points."""
        return self._add(pts, [tuple(range(len(pts)))], tone, var, M, uvs)

    def merge(self, other, M=None):
        """Copy another Part's pieces into this one (optionally moved)."""
        me = bpy.data.meshes.new('tmp')
        other.bm.to_mesh(me)
        if M is not None:
            me.transform(M)
        self.bm.from_mesh(me)
        bpy.data.meshes.remove(me)

    def empty(self):
        return len(self.bm.faces) == 0

    # -- finish
    def build(self, col, mat=None, bevel=0.01, seg=2, angle=35.0, smooth=True, solidify=0.0, subsurf=0, weld=0.0,
              profile=0.6, sharp=62.0, loc=(0, 0, 0), rot_z=0.0, parent=None, edge_attr=True, M=None, mats=None):
        me = bpy.data.meshes.new(self.name)
        if weld > 0:
            bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=weld)
        self.bm.to_mesh(me)
        self.bm.free()
        obj = bpy.data.objects.new(self.name, me)
        col.objects.link(obj)
        if smooth:
            me.polygons.foreach_set('use_smooth', [True] * len(me.polygons))
            try:
                me.set_sharp_from_angle(angle=math.radians(sharp))
            except Exception:
                pass
        if solidify > 0:
            m = obj.modifiers.new('solid', 'SOLIDIFY')
            m.thickness = solidify
            m.offset = 0.0
        if bevel > 0:
            m = obj.modifiers.new('bevel', 'BEVEL')
            m.width = bevel
            m.segments = seg
            m.limit_method = 'ANGLE'
            m.angle_limit = math.radians(angle)
            m.profile = profile
            m.use_clamp_overlap = True
            m.harden_normals = True
            m.miter_outer = 'MITER_ARC' if seg > 1 else 'MITER_SHARP'
        if subsurf > 0:
            m = obj.modifiers.new('sub', 'SUBSURF')
            m.levels = subsurf
            m.render_levels = subsurf
        if smooth:
            m = obj.modifiers.new('wn', 'WEIGHTED_NORMAL')
            m.keep_sharp = True
            m.weight = 60
        bake(obj)
        mark_edges(obj.data, edge_attr)
        for mt in (mats or ([mat] if mat is not None else [])):
            obj.data.materials.append(mt)
        if M is not None:
            obj.matrix_world = M
        else:
            obj.location = loc
            obj.rotation_euler = (0, 0, rot_z)
        if parent is not None:
            obj.parent = parent
        return obj


def bake(obj):
    """Apply the object's modifiers into its mesh."""
    if not obj.modifiers:
        return
    dg = bpy.context.evaluated_depsgraph_get()
    dg.update()
    ev = obj.evaluated_get(dg)
    me = bpy.data.meshes.new_from_object(ev, preserve_all_data_layers=True, depsgraph=dg)
    old = obj.data
    name = old.name
    obj.modifiers.clear()
    obj.data = me
    if old.users == 0:
        bpy.data.meshes.remove(old)
    me.name = name


def mark_edges(me, edges=True):
    """edge = 1 on corners whose shading normal leans away from their face's own normal and outward: the cut-back
    outer edges; cav = the same on inner corners. tone and var move to the face-corner domain so that every renderer
    and exporter can read them."""
    nl = len(me.loops)
    npoly = len(me.polygons)
    if nl == 0:
        return
    tot = np.empty(npoly, dtype=np.int32)
    me.polygons.foreach_get('loop_total', tot)
    start = np.empty(npoly, dtype=np.int32)
    me.polygons.foreach_get('loop_start', start)
    rep = np.repeat(np.arange(npoly), tot)
    idx = np.repeat(start, tot) + (np.arange(nl) - np.repeat(np.cumsum(tot) - tot, tot))
    owner = np.empty(nl, dtype=np.int64)
    owner[idx] = rep
    for name in ('edge', 'cav'):
        if name in me.attributes:
            me.attributes.remove(me.attributes[name])
    if edges:
        try:
            cn = np.empty(nl * 3, dtype=np.float32)
            me.corner_normals.foreach_get('vector', cn)
            cn = cn.reshape(nl, 3)
            pn = np.empty(npoly * 3, dtype=np.float32)
            me.polygons.foreach_get('normal', pn)
            pn = pn.reshape(npoly, 3)
            pc = np.empty(npoly * 3, dtype=np.float32)
            me.polygons.foreach_get('center', pc)
            pc = pc.reshape(npoly, 3)
            vi = np.empty(nl, dtype=np.int32)
            me.loops.foreach_get('vertex_index', vi)
            co = np.empty(len(me.vertices) * 3, dtype=np.float32)
            me.vertices.foreach_get('co', co)
            co = co.reshape(-1, 3)
            fn = pn[owner]
            dot = np.clip((cn * fn).sum(axis=1), -1.0, 1.0)
            ang = np.degrees(np.arccos(dot))
            amount = np.clip((ang - 7.0) / 8.0, 0.0, 1.0)
            out = ((cn - fn) * (co[vi] - pc[owner])).sum(axis=1)
            edge = np.where(out >= 0.0, amount, 0.0).astype(np.float32)
            cav = np.where(out < 0.0, amount, 0.0).astype(np.float32)
            a = me.attributes.new('edge', 'FLOAT', 'CORNER')
            a.data.foreach_set('value', edge)
            a = me.attributes.new('cav', 'FLOAT', 'CORNER')
            a.data.foreach_set('value', cav)
        except Exception as exc:
            print('mark_edges skipped:', exc)
    for name in ('tone', 'var'):
        src = me.attributes.get(name)
        if src is None or src.domain != 'FACE':
            continue
        vals = np.empty(npoly, dtype=np.float32)
        src.data.foreach_get('value', vals)
        me.attributes.remove(src)
        dst = me.attributes.new(name, 'FLOAT', 'CORNER')
        dst.data.foreach_set('value', vals[owner].astype(np.float32))


def instance(src, col, loc=(0, 0, 0), rot_z=0.0, scale=1.0, parent=None, name=None):
    """Another copy of a finished object and its children (meshes are shared, not copied)."""
    obj = bpy.data.objects.new(name or src.name + '_i', src.data)
    col.objects.link(obj)
    obj.location = loc
    obj.rotation_euler = (0, 0, rot_z)
    obj.scale = (scale, scale, scale) if not isinstance(scale, (tuple, list)) else scale
    if parent is not None:
        obj.parent = parent
    for ch in src.children:
        c = instance(ch, col, tuple(ch.location), 0.0, tuple(ch.scale), obj, ch.name + '_i')
        c.rotation_euler = ch.rotation_euler
    return obj


def empty(name, col, loc=(0, 0, 0), rot_z=0.0, parent=None):
    e = bpy.data.objects.new(name, None)
    col.objects.link(e)
    e.location = loc
    e.rotation_euler = (0, 0, rot_z)
    e.empty_display_size = 0.2
    if parent is not None:
        e.parent = parent
    return e


# ------------------------------------------------------------------ curves and outlines
def smooth_profile(pts, per=6, closed=False):
    """Catmull-Rom through the points: turns a few design points into a soft outline. A point given twice keeps a
    crisp corner there."""
    P = [Vector(p) for p in pts]
    n = len(P)
    out = []
    last = n if closed else n - 1
    for i in range(last):
        p0 = P[(i - 1) % n] if (closed or i > 0) else P[i]
        p1, p2 = P[i], P[(i + 1) % n]
        p3 = P[(i + 2) % n] if (closed or i + 2 < n) else P[(i + 1) % n]
        if (p2 - p1).length < 1e-7:
            continue
        for s in range(per):
            t = s / per
            t2, t3 = t * t, t * t * t
            q = 0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3)
            out.append(tuple(q))
    if not closed:
        out.append(tuple(P[-1]))
    return out


def arch_points(cx, half, z_spring, rise, n=24):
    """Points of an arch from the right springing over the crown to the left one (counter-clockwise).
    rise = half gives a round arch; a smaller rise a segmental one."""
    if abs(rise - half) < 1e-6:
        return [(cx + half * math.cos(math.pi * i / n), z_spring + half * math.sin(math.pi * i / n)) for i in range(n + 1)]
    R = (half * half + rise * rise) / (2 * rise)
    zc = z_spring + rise - R
    a0 = math.asin(min(1.0, half / R))
    return [(cx + R * math.sin(a0 - 2 * a0 * i / n), zc + R * math.cos(a0 - 2 * a0 * i / n)) for i in range(n + 1)]


def arch_z(x, cx, half, z_spring, rise):
    """Height of the same arch above x."""
    dx = min(half, abs(x - cx))
    if abs(rise - half) < 1e-6:
        return z_spring + math.sqrt(max(0.0, half * half - dx * dx))
    R = (half * half + rise * rise) / (2 * rise)
    return z_spring + rise - R + math.sqrt(max(0.0, R * R - dx * dx))


def Rz(a):
    return Matrix.Rotation(a, 4, 'Z')


def Rx(a):
    return Matrix.Rotation(a, 4, 'X')


def Ry(a):
    return Matrix.Rotation(a, 4, 'Y')


def T(x, y, z):
    return Matrix.Translation((x, y, z))


def S(x, y=None, z=None):
    y = x if y is None else y
    z = x if z is None else z
    return Matrix.Diagonal((x, y, z, 1.0))


def srgb(hex_colour, alpha=1.0):
    h = hex_colour.lstrip('#')
    c = [int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]
    lin = [(v / 12.92) if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in c]
    return (lin[0], lin[1], lin[2], alpha)

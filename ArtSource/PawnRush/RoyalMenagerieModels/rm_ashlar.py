"""The menagerie's tall walls in laid stone (R1121, 2026-12-27; the user, a picture of the orangutans' and observatory's wall
over the pool: "벽 쪽에 중간에 푸른색으로 색칠 해진 부분 지워주고 사진 벽을 좀 더 업그레이드 시켜줘"). They were 1.3 m wide
panels the wall's whole height with a mint band across, and one plain slab for each end. The concept (RM_A2) has these
walls laid in big stones, twice as wide as high, in running bond, under a coping, on a projecting foot, with no band: so
here. The marble is the same (RM_Panel, RM_Marble): only the shape changes.

A wall is a list of spans [(b0, b1, top, edge)] on the ring face at rin, one bond right across them (every top is a multiple
of the course, 1.1 m), with quoins where the wall turns a corner. Every stone is its own face: chamfered with rounded
shading, a hair (+-3 mm) in or out, its own piece of the marble (moved, turned over at random, so no vein runs on through a
joint and the tile does not repeat); between them a matt joint 1 cm wide, 2.8 cm deep. The far mesh is made here as well: the
same stones, but flush, their joints a soft band as wide as joint and chamfers together and as dark as those are on average
(RM_JointSoft). A real joint is under a pixel wide from about 15 m on, and broke up into white and dark dashes.

    wall = Wall(seed); wall.field(...); wall.quoins(...); near, far = wall.objects(name, collection)
"""
import math
import random

import bpy
from mathutils import Vector

import rm_kit as k

CZ = 54.0
COURSE, STONE = 1.1, 2.0            # m: a course's height, a stone's length (the concept's 2 : 1)
GAP, SUNK, CHAMFER = .010, .028, .022
CREAM = .1                          # of the pink stones, how many are the cream marble
SLOTS = ("panel", "marble", "joint")
FAR_SLOTS = ("panel", "marble", "joint soft")
ROUND = .35                         # how far a chamfer's shading turns off the front (all the way, it mirrored the sky: blue lines)
BAND = .022                         # the far mesh: a stone's half of the soft band


def _p(b, r, z):
    a = math.radians(b)
    return Vector((r * math.sin(a), CZ + r * math.cos(a), z))


class Ring:
    """The ring face at radius r, looking at the middle: u metres along from bearing b, growing toward `way` (+-1)."""
    seg = 1.27                      # 2 degrees at r 36

    def __init__(self, r, b, way):
        self.r, self.b, self.way = r, b, way

    def bearing(self, u):
        return self.b + self.way * math.degrees(u / self.r)

    def at(self, u, z, out):
        return _p(self.bearing(u), self.r - out, z)

    def normal(self, u):
        a = math.radians(self.bearing(u))
        return Vector((-math.sin(a), -math.cos(a), 0))

    def along(self, u):
        a = math.radians(self.bearing(u))
        return Vector((math.cos(a), -math.sin(a), 0)) * self.way


class End:
    """An upright radial face at bearing b looking toward `way` (+-1 in bearing): u metres outward from radius r."""
    seg = 99.0

    def __init__(self, r, b, way, off=.0):
        self.r, self.b, self.way = r, b, way
        a = math.radians(b)
        self.n = Vector((math.cos(a), -math.sin(a), 0)) * way
        self.t = Vector((math.sin(a), math.cos(a), 0))
        self.o = _p(b, r, 0) + self.n * off

    def at(self, u, z, out):
        return self.o + self.t * u + self.n * out + Vector((0, 0, z))

    def normal(self, u):
        return self.n

    def along(self, u):
        return self.t


class Drum:
    """A round wall about (x, y), looking outward."""
    seg = .8

    def __init__(self, c, r):
        self.c, self.r = Vector((c[0], c[1], 0)), r

    def _d(self, u):
        a = u / self.r
        return Vector((math.sin(a), math.cos(a), 0))

    def at(self, u, z, out):
        return self.c + self._d(u) * (self.r + out) + Vector((0, 0, z))

    def normal(self, u):
        return self._d(u)

    def along(self, u):
        a = u / self.r
        return Vector((math.cos(a), -math.sin(a), 0))


class Mesh:
    def __init__(self, slots=SLOTS):
        self.slots = slots
        self.v, self.f, self.n, self.uv, self.m = [], [], [], [], []

    def quad(self, pts, normals, uvs, slot):
        """Corners in any turn: put the way round that faces along the normals."""
        c = (pts[1] - pts[0]).cross(pts[2] - pts[0])
        if c.length < 1e-9:
            c = (pts[2] - pts[0]).cross(pts[3] - pts[0])
        if c.dot(normals[0] + normals[2]) < 0:
            pts, normals, uvs = pts[::-1], normals[::-1], uvs[::-1]
        i = len(self.v)
        self.v += pts
        self.f.append((i, i + 1, i + 2, i + 3))
        self.n += normals
        self.uv += uvs
        self.m.append(slot)

    def tri(self, pts, normals, uvs, slot):
        if (pts[1] - pts[0]).cross(pts[2] - pts[0]).dot(normals[2]) < 0:
            pts, normals, uvs = pts[::-1], normals[::-1], uvs[::-1]
        i = len(self.v)
        self.v += pts
        self.f.append((i, i + 1, i + 2))
        self.n += normals
        self.uv += uvs
        self.m.append(slot)

    def object(self, name, col):
        me = bpy.data.meshes.new(name)
        me.from_pydata([tuple(p) for p in self.v], [], self.f)
        uv = me.uv_layers.new(name="UVMap").data
        for i, t in enumerate(self.uv):
            uv[i].uv = t
        for i, s in enumerate(self.m):
            me.polygons[i].material_index = s
        me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
        for s in self.slots:
            me.materials.append(k.slot(s))
        me.normals_split_custom_set([tuple(n.normalized()) for n in self.n])
        ob = bpy.data.objects.new(name, me)
        col.objects.link(ob)
        return ob


class Wall:
    def __init__(self, seed):
        self.near, self.far, self.rnd = Mesh(), Mesh(FAR_SLOTS), random.Random(seed)

    def stone(self, fr, u0, u1, z0, z1, out=0.0, slot=0, chamfer=CHAMFER, corner=None, open_ends=(False, False), true_out=None):
        """One stone's face from u0 to u1, z0 to z1 (its joints are already taken off), its front `out` before the wall's
        face. corner: "u0" / "u1" / "both" - that side turns a corner onto another face's stone (its chamfer goes over to that one's
        front, and no side behind it), the other face's normal in `corner_n`. open_ends: that end's stone comes to a corner whose chamfer the
        other face draws: no chamfer, no side there."""
        r, c = self.rnd, min(chamfer, (z1 - z0) * .3)
        du, dv = r.uniform(0, 2.1), r.uniform(0, 2.1)
        fu, fv = r.choice((-1, 1)), r.choice((-1, 1))
        depth = out + SUNK + .012                       # its sides run a little behind the joint's bed

        def uv(u, v):
            return (fu * u + du, fv * v + dv)
        n = max(1, int(math.ceil((u1 - u0) / fr.seg - .2)))
        up = Vector((0, 0, 1))
        self.far_stone(fr, u0, u1, z0, z1, out if true_out is None else true_out, slot, c, corner, open_ends, n, uv)
        for m, e in ((self.near, c),):
            a0 = u0 if open_ends[0] else u0 + (c if corner and corner[0] == 0 else e)
            a1 = u1 if open_ends[1] else u1 - (c if corner and corner[0] == 1 else e)
            us = [a0 + (a1 - a0) * i / n for i in range(n + 1)]
            o0 = us[0] if corner and corner[0] == 0 else u0          # the outer edge's (mitred at a corner)
            o1 = us[-1] if corner and corner[0] == 1 else u1
            os = [o0 + (o1 - o0) * i / n for i in range(n + 1)]
            lo, hi = z0 + e, z1 - e
            for i in range(n):
                s, t, so, to = us[i], us[i + 1], os[i], os[i + 1]
                ns, nt = fr.normal(s), fr.normal(t)
                m.quad([fr.at(s, lo, out), fr.at(t, lo, out), fr.at(t, hi, out), fr.at(s, hi, out)], [ns, nt, nt, ns],
                       [uv(s, lo), uv(t, lo), uv(t, hi), uv(s, hi)], slot)
                for zi, zo, w in ((lo, z0, -up), (hi, z1, up)):
                    if e:
                        m.quad([fr.at(s, zi, out), fr.at(t, zi, out), fr.at(to, zo, out - e), fr.at(so, zo, out - e)],
                               [ns, nt, nt + w * ROUND, ns + w * ROUND], [uv(s, zi), uv(t, zi), uv(to, zo), uv(so, zo)], slot)
                    a, b, inside = ns, nt, slot if out > .03 else 2
                    m.quad([fr.at(so, zo, out - e), fr.at(to, zo, out - e), fr.at(to, zo, out - depth), fr.at(so, zo, out - depth)],
                           [a, b, b, a], [uv(so, zo), uv(to, zo), uv(to, zo + depth * w.z), uv(so, zo + depth * w.z)], inside)
            for j, (ui, uo) in enumerate(((us[0], u0), (us[-1], u1))):
                if open_ends[j]:
                    continue
                ni = fr.normal(ui)
                turns = corner and corner[0] == j
                w = corner[1] if turns else fr.along(ui) * (-1 if j == 0 else 1)
                g = c if turns else e
                if g:
                    m.quad([fr.at(ui, lo, out), fr.at(ui, hi, out), fr.at(uo, z1 if not turns else hi, out - g), fr.at(uo, z0 if not turns else lo, out - g)],
                           [ni, ni, w if turns else ni + w * ROUND, w if turns else ni + w * ROUND],
                           [uv(ui, lo), uv(ui, hi), uv(uo, z1), uv(uo, z0)], slot)
                if turns:                               # the three chamfers' little triangle, above and below
                    for zi, zo, v in ((lo, z0, -up), (hi, z1, up)):
                        m.tri([fr.at(ui, zi, out), fr.at(uo, zi, out - g), fr.at(ui, zo, out - g)], [ni, w, ni + w + v], [uv(ui, zi), uv(uo, zi), uv(ui, zo)], slot)
                if not turns:
                    m.quad([fr.at(uo, z0, out - g), fr.at(uo, z1, out - g), fr.at(uo, z1, out - depth), fr.at(uo, z0, out - depth)],
                           [ni, ni, ni, ni], [uv(uo, z0), uv(uo, z1), uv(uo + depth, z1), uv(uo + depth, z0)], 2)

    def far_stone(self, fr, u0, u1, z0, z1, out, slot, c, corner, open_ends, n, uv):
        """The same for the far mesh: out to the joints' middles, flush, a soft band round it. Sides only where it stands
        before the wall's face, shaded as its front (a bright ledge a few cm deep would sparkle)."""
        m, h, up, depth = self.far, GAP * .5, Vector((0, 0, 1)), out + SUNK + .012
        turns = [bool(corner and corner[0] == j) for j in (0, 1)]
        plain = [not turns[j] and not open_ends[j] for j in (0, 1)]
        z0, z1 = z0 - h, z1 + h
        o0, o1 = u0 - h if plain[0] else u0, u1 + h if plain[1] else u1
        a0 = o0 + (BAND if plain[0] else c if turns[0] else 0)
        a1 = o1 - (BAND if plain[1] else c if turns[1] else 0)
        us = [a0 + (a1 - a0) * i / n for i in range(n + 1)]
        os = [o0 if plain[0] else us[0]] + us[1:-1] + [o1 if plain[1] else us[-1]]
        lo, hi = z0 + BAND, z1 - BAND
        for i in range(n):
            s, t, so, to = us[i], us[i + 1], os[i], os[i + 1]
            ns, nt = fr.normal(s), fr.normal(t)
            m.quad([fr.at(s, lo, out), fr.at(t, lo, out), fr.at(t, hi, out), fr.at(s, hi, out)], [ns, nt, nt, ns],
                   [uv(s, lo), uv(t, lo), uv(t, hi), uv(s, hi)], slot)
            for zi, zo, w in ((lo, z0, -up), (hi, z1, up)):
                m.quad([fr.at(s, zi, out), fr.at(t, zi, out), fr.at(to, zo, out), fr.at(so, zo, out)], [ns, nt, nt, ns],
                       [uv(s, zi), uv(t, zi), uv(to, zo), uv(so, zo)], 2)
                if out > 0:
                    m.quad([fr.at(so, zo, out), fr.at(to, zo, out), fr.at(to, zo, out - depth), fr.at(so, zo, out - depth)],
                           [ns, nt, nt, ns], [uv(so, zo), uv(to, zo), uv(to, zo + depth * w.z), uv(so, zo + depth * w.z)], slot)
        for j, (ui, uo) in enumerate(((us[0], o0), (us[-1], o1))):
            ni = fr.normal(ui)
            if turns[j]:
                w = corner[1]
                m.quad([fr.at(ui, z0, out), fr.at(ui, z1, out), fr.at(uo, z1, out - c), fr.at(uo, z0, out - c)], [ni, ni, w, w],
                       [uv(ui, z0), uv(ui, z1), uv(uo, z1), uv(uo, z0)], slot)
            elif plain[j]:
                m.quad([fr.at(ui, lo, out), fr.at(ui, hi, out), fr.at(uo, z1, out), fr.at(uo, z0, out)], [ni, ni, ni, ni],
                       [uv(ui, lo), uv(ui, hi), uv(uo, z1), uv(uo, z0)], 2)
                if out > 0:
                    m.quad([fr.at(uo, z0, out), fr.at(uo, z1, out), fr.at(uo, z1, out - depth), fr.at(uo, z0, out - depth)],
                           [ni, ni, ni, ni], [uv(uo, z0), uv(uo, z1), uv(uo + depth, z1), uv(uo + depth, z0)], slot)

    def bed(self, fr, u0, u1, z0, z1):
        """The joints' matt bed behind the stones (the far mesh's shows only through hairs between its flush faces)."""
        n = max(1, int(math.ceil((u1 - u0) / fr.seg - .2)))
        for i in range(n):
            s, t = u0 + (u1 - u0) * i / n, u0 + (u1 - u0) * (i + 1) / n
            for m in (self.near, self.far):
                m.quad([fr.at(s, z0, -SUNK), fr.at(t, z0, -SUNK), fr.at(t, z1, -SUNK), fr.at(s, z1, -SUNK)],
                       [fr.normal(s), fr.normal(t), fr.normal(t), fr.normal(s)], [(s, z0), (t, z0), (t, z1), (s, z1)], 2)

    def row(self, fr, i, u0, u1, z0, z1, length=STONE, out=0.0, slot=0, chamfer=CHAMFER, origin=0.0, wander=.1, bed=True, hair=.003, closed=False):
        """A course: stones about `length` long from u0 to u1, course i's joints half a stone from the next one's. A stone
        under .28 of a length at an end goes into its neighbour. closed: u0 and u1 are the same place (a drum)."""
        h = GAP * .5
        if closed:
            n = max(3, int(round((u1 - u0) / length)))
            step = (u1 - u0) / n
            cuts = [u0 + step * (j + .5 * (i % 2)) for j in range(n + 1)]
        else:
            cuts = [u0]
            j = math.floor((u0 - origin) / length) - 1
            while True:
                j += 1
                u = origin + length * (j + .5 * (i % 2)) + self.rnd.uniform(-wander, wander)
                if u <= u0 + .28 * length:
                    continue
                if u >= u1 - .28 * length:
                    break
                cuts.append(u)
            cuts.append(u1)
        for a, b in zip(cuts, cuts[1:]):
            of = 1 if slot == 0 and self.rnd.random() < CREAM else slot
            self.stone(fr, a + h, b - h, z0 + h, z1 - h, out + self.rnd.uniform(-hair, hair), of, chamfer, true_out=out)
        if bed:
            self.bed(fr, u0, u1, z0, z1)

    def quoin(self, fa, ua, sa, fb, ub, sb, la, lb, z0, z1, out=.024, slot=1, chamfer=.026):
        """A corner stone: la metres along face fa from its corner at ua (sa: the way into the wall, +-1), lb along fb from
        ub (sb). The two faces' fronts meet in one rounded edge, drawn by fa."""
        h = GAP * .5
        z0, z1 = z0 + h, z1 - h
        na, nb = fa.normal(ua), fb.normal(ub)
        a = sorted((ua - sa * out, ua + sa * (la - h)))
        self.stone(fa, a[0], a[1], z0, z1, out, slot, chamfer, corner=(0 if sa > 0 else 1, nb))
        c = min(chamfer, (z1 - z0) * .3)
        b0 = ub - sb * (out - c)
        b = sorted((b0, ub + sb * (lb - h)))
        self.stone(fb, b[0], b[1], z0, z1, out, slot, chamfer, open_ends=(sb > 0, sb < 0))
        self.bed(fa, *sorted((ua, ua + sa * la)), z0 - h, z1 + h)
        self.bed(fb, *sorted((ub, ub + sb * lb)), z0 - h, z1 + h)

    def objects(self, name, col, hidden):
        """<name> in col, <name> far in `hidden` (rm_lighten.py lite makes it <name>_LOD1)."""
        near = self.near.object(name, col)
        far = self.far.object(name + " far", hidden)
        far.hide_render = far.hide_viewport = True
        return near, far


QLONG, QSHORT = 1.35, .75
FOOT, CROWN = .55, .30          # the marble foot; the marble course under the coping


def tier_wall(seed, spans, rin, r1, y0=0.0, ends=(0.0, 0.0), end_off=.04):
    """The stones of tiers side by side: spans [(b0, b1, top, lip)] from the greatest bearing down (the orangutans' steps,
    then the observatory's tier) on the ring face at rin; `lip`: how far under the top the tier's own edge begins (a coping,
    the steps' gold edge). Each course runs right across them. ends: from which height up the wall's two ends show (None:
    they do not) - there, and wherever the top steps, the face turns onto an upright radial one with quoins. -> Wall"""
    w = Wall(seed)
    first = spans[0][0]
    ring = Ring(rin, first, -1)
    depth = r1 - rin

    def u_of(b):
        return math.radians(first - b) * rin

    # the corners: (the ring's u, the way into the wall along it, the radial face, how far that stands before the corner,
    # from which height, to which)
    corners = []

    def corner(b, way, off, low, span):
        corners.append((u_of(b), way, End(rin, b, way, off), off, low, span[2], span[3]))
    if ends[0] is not None:
        corner(first, 1, end_off, y0 + ends[0], spans[0])
    if ends[1] is not None:
        corner(spans[-1][1], -1, end_off, y0 + ends[1], spans[-1])
    def whole(z):
        """The foot of the course that ends at or over z: a tier need not end on one (the giraffes' floor)."""
        n = (z - y0) / COURSE
        return z if abs(n - round(n)) < 1e-6 else y0 + math.floor(n) * COURSE

    for a, b in zip(spans, spans[1:]):
        if b[2] > a[2]:
            corner(b[0], 1, .02, whole(a[2]), b)
        elif a[2] > b[2]:
            corner(a[1], -1, .02, whole(b[2]), a)

    def course(i, z0, z1, stretch, length, out, slot, chamfer, long, short, q_out, q_slot, q_chamfer, top=None):
        """One row of stones z0 .. z1 on the ring from stretch[0] to stretch[1], turned onto every radial face that shows
        there; the last one's own height range is `top` when that differs."""
        a, b = stretch
        for cu, way, face, off, low, high, lip in corners:
            if low > z0 + 1e-6 or high < z1 - 1e-6:
                continue
            if not (abs(cu - a) < 1e-4 and way == 1 or abs(cu - b) < 1e-4 and way == -1):
                continue
            la, lb = (long, short) if i % 2 == 0 else (short, long)
            la = min(la, (stretch[1] - stretch[0]) * .5)
            w.quoin(ring, cu - way * off, way, face, 0.0, 1, la + off, lb, z0, z1, out=q_out, slot=q_slot, chamfer=q_chamfer)
            w.row(face, i, lb, depth, z0, z1, length, out, slot, chamfer)
            if way == 1:
                a = cu + la
            else:
                b = cu - la
        w.row(ring, i, a, b, z0, z1, length, out, slot, chamfer)

    def stretches(keep):
        """The spans side by side that `keep` says yes to, as stretches of u."""
        out = []
        for s in spans:
            if not keep(s):
                continue
            if out and abs(out[-1][1] - u_of(s[0])) < 1e-4:
                out[-1][1] = u_of(s[1])
            else:
                out.append([u_of(s[0]), u_of(s[1])])
        return out

    n = int(math.ceil((max(s[2] for s in spans) - y0) / COURSE - 1e-6))
    body = dict(length=STONE, out=0.0, slot=0, chamfer=CHAMFER, long=QLONG, short=QSHORT, q_out=.022, q_slot=1, q_chamfer=.026)
    crown = dict(length=1.7, out=.04, slot=1, chamfer=.03, long=1.1, short=.8, q_out=.04, q_slot=1, q_chamfer=.03)
    foot = dict(length=2.4, out=.065, slot=1, chamfer=.035, long=1.6, short=1.1, q_out=.065, q_slot=1, q_chamfer=.035)
    course(0, y0, y0 + FOOT, (0.0, u_of(spans[-1][1])), **foot)
    for i in range(n):
        z0, z1 = y0 + (FOOT if i == 0 else i * COURSE), y0 + (i + 1) * COURSE
        for st in stretches(lambda s: s[2] > z1 + 1e-6):             # the course goes on over this
            course(i, z0, z1, st, **body)
        for top, lip in sorted({(s[2], s[3]) for s in spans if z1 - COURSE + 1e-6 < s[2] <= z1 + 1e-6}):
            for st in stretches(lambda s: abs(s[2] - top) < 1e-6 and s[3] == lip):   # a tier's top course: lower, the crown on it
                course(i, z0, top - lip - CROWN, st, **body)
                course(i + 1, top - lip - CROWN, top - lip, st, **crown)
    return w


def drum(seed, c, r, z0, z1, courses, length, out=0.0):
    """A round wall's stones, looking outward."""
    w = Wall(seed)
    f = Drum(c, r)
    h = (z1 - z0) / courses
    for i in range(courses):
        w.row(f, i, 0.0, 2 * math.pi * r, z0 + i * h, z0 + (i + 1) * h, length, out, closed=True)
    return w

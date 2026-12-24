# Closes the gaps between the pieces of the yard's castle wall (R1173): TU_Map.fbx in, TU_Map.fbx out.
#
#   "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python tu_castle_seams_v1.py -- [options]
#   python -I tu_castle_seams_v1.py [options]              (Blender as a Python module, bpy 5.2)
#     --map FILE        the model to start from (default: Assets/Art/Tutorial/Models/TU_Map.fbx)
#     --out FILE        where to write (default: the same file)
#     --check OLD NEW   writes nothing: compares two versions of the model; all but the wall pieces must be the same
#
# The wall is one 4 m piece of the castle kit set 99 times side by side. The pieces touch only in their gold band: the stones
# below fall 8 to 9 cm short at both ends, so every joint of two pieces was a slit of 17 cm right through the wall. Here only
# the end stones grow, until they meet. In two courses the end stones of both pieces become one stone; in the others a joint
# like the wall's own stands between them, never above another. The band runs through, and the hole between two pieces'
# battlements gets a low stone like the ones between a piece's own. Texture, material, height, depth, pilasters, towers and
# the gate stay as they are, and so do the game's colliders (they are boxes of their own).
import bpy, math, os, sys
import numpy as np
from mathutils import Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
MAP = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "Art", "Tutorial", "Models", "TU_Map.fbx"))
TURN = Matrix.Rotation(math.pi, 4, 'Z')                                         # as in tu_export_unity_v1.py
KIT, PIECES, TRIS = "TU_Kit_CastleKit", 99, 1400                                # the wall pieces: material, count, triangles of one

# A piece in its own frame: u along the wall (to the left seen from the yard), d towards the yard, z up; its ends at u = -H, +H.
# The heights of the open edge an end leaves: c = a course of stones (b bottom, t top), g = the groove between two, bu and
# b0 .. b2 the gold band, pb the foot of the parapet
Z = {"foot": .003, "foot2": .050, "c1t": .497, "g12": .653, "c2b": .677, "c2t": 1.256, "g23": 1.287, "c3b": 1.318, "c3t": 1.888,
     "g34": 1.912, "c4b": 1.942, "c4t": 2.434, "g45": 2.466, "c5b": 2.483, "c5t": 2.950, "bu": 2.962, "b0": 3.015, "b1": 3.156, "b2": 3.215, "pb": 3.230}
BAND = ("b0", "b1", "b2", "pb")
# by side (1 = the yard's): the courses that keep a joint between the two end stones: heights, the grooves under and over it,
# and where it stands (m from the pieces' border)
JOINTS = {1: ((("foot", "foot2", "c1t"), None, "g12", -.05), (("c4b", "c4t"), "g34", "g45", .16), (("c5b", "c5t"), "g45", "bu", -.10)),
          -1: ((("foot", "foot2", "c1t"), None, "g12", 0.), (("c5b", "c5t"), "g45", "bu", 0.))}
HALF, DEEP = .015, .028                                                          # half a joint's width at the stones' face, its depth
# by side and end: how much further in (m) a grown stone takes its picture at the border, where both pieces have the same tone
# (an end's own rim is lighter)
INWARD = {(1, 1): {"c2": .08, "c3": .04}, (1, -1): {"c2": .09, "c3": .13}, (-1, 1): {"c2": .06, "c3": .05, "c4": .04}, (-1, -1): {"c2": .07, "c3": .04, "c4": .06}}
JOINT_UV, JOINT_SCALE = np.array((.17350, .74583)), .0024                        # an even spot of the wall's own joints in the texture; UV per metre there
# the low stone between two pieces' battlements, by end and side: (from the border, depth) of its groove and of its face's end
LOW = {(1, 1): ((.132, .360), (.115, .384)), (-1, 1): ((.105, .325), (.088, .346)), (1, -1): ((.115, .330), (.098, .350)), (-1, -1): ((.122, .360), (.105, .378))}
LOW_MID, LOW_Z = {1: .365, -1: .364}, (3.205, 3.421)


def base(m): return m.name.split(".")[0]


def unit(v): return v / np.linalg.norm(v)


def load(path):
    """The model's meshes at the game's coordinates (Blender x, y, z = Unity x, z, y)."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    out = {}
    for o in [o for o in bpy.context.scene.objects if o.type == 'MESH']:
        o.data.transform(TURN @ o.matrix_world); o.parent = None; o.matrix_world = Matrix.Identity(4); out[base(o)] = o
    return out


class Faces:
    """A mesh as plain arrays: corner count and material of every face; vertex, UV and normal of every corner; vertex places."""
    def __init__(s, me):
        n, k = len(me.polygons), len(me.loops)
        def get(data, name, size, kind, width=0):
            a = np.empty(size * max(width, 1), kind); data.foreach_get(name, a); return a.reshape(-1, width) if width else a
        s.total, s.mat = get(me.polygons, "loop_total", n, np.int32), get(me.polygons, "material_index", n, np.int32)
        s.corner, s.co = get(me.loops, "vertex_index", k, np.int32), get(me.vertices, "co", len(me.vertices), np.float32, 3)
        s.uv, s.normal = get(me.uv_layers.active.data, "uv", k, np.float32, 2), get(me.corner_normals, "vector", k, np.float32, 3)
        s.start = np.r_[0, np.cumsum(s.total)[:-1]]


def wall_pieces(a, kit):
    """The faces of every wall piece: the kit's connected parts of the piece's triangle count, each in the same order of faces."""
    sel = np.flatnonzero(a.mat == kit); assert (a.total[sel] == 3).all()
    tri = a.corner[a.start[sel][:, None] + np.arange(3)]
    _, at = np.unique(np.round(a.co[tri.ravel()] / .002).astype(np.int64), axis=0, return_inverse=True); at = at.reshape(-1, 3)
    lab = np.arange(at.max() + 1)                                                 # labels sink to the least one of each face
    while True:
        new = lab.copy(); np.minimum.at(new, at.ravel(), np.repeat(lab[at].min(1), 3)); new = new[new]
        if (new == lab).all(): break
        lab = new
    _, part, size = np.unique(lab[at[:, 0]], return_inverse=True, return_counts=True)
    return [sel[part.ravel() == i] for i in np.flatnonzero(size == TRIS)]


class Piece:
    """One wall piece where it stands: its frame, its half length and its corners in that frame."""
    def __init__(s, a, faces):
        c = a.start[faces][:, None] + np.arange(3); p = a.co[a.corner[c]].astype(float); lo, hi = p.reshape(-1, 3).min(0), p.reshape(-1, 3).max(0)
        n = (0, -1, 0) if hi[1] > 47.9 else (0, 1, 0) if lo[1] < -52.9 else (1, 0, 0) if lo[0] < -57.9 else (-1, 0, 0)      # towards the yard
        s.frame = np.array((np.cross(n, (0, 0, 1)), n, (0, 0, 1)), float); s.centre = (lo + hi) / 2 * (1, 1, 0); s.faces = faces
        s.half = abs(((hi - lo) / 2) @ s.frame[0]); s.p, s.normal, s.uv = (p - s.centre) @ s.frame.T, a.normal[c] @ s.frame.T, a.uv[c].astype(float)

    def place(s, p, normal, half):
        """Corners and normals of a piece `half` long, brought to this one's length and place."""
        k = np.array((s.half / half, 1, 1)); n = normal / k
        return p * k @ s.frame + s.centre, n / np.linalg.norm(n, axis=-1, keepdims=True) @ s.frame


class Seams:
    """The piece as a mesh of its own that can be joined at either end."""
    def __init__(s, piece):
        q, at = np.unique(np.round(piece.p.reshape(-1, 3) / .0015).astype(int), axis=0, return_inverse=True); at = at.ravel()
        s.V = np.stack([np.bincount(at, piece.p.reshape(-1, 3)[:, i]) for i in range(3)], 1) / np.bincount(at)[:, None]
        s.F, s.U, s.N, s.H = at.reshape(-1, 3), piece.uv, piece.normal, piece.half
        s.vn = np.zeros_like(s.V); np.add.at(s.vn, s.F.ravel(), s.N.reshape(-1, 3)); s.vn /= np.linalg.norm(s.vn, axis=1, keepdims=True)
        s.ends = {e: s.end(e) for e in (1, -1)}; s.depth, s.light = {}, {}
        for side in (1, -1):                                                      # where the two ends meet: the middle of what each has there
            own = {e: s.ends[e][1][side] for e in (1, -1)}; both = [n for n in Z if n in own[1] and n in own[-1]]
            for n in both:
                i, j = own[1][n][0], own[-1][n][0]; s.depth[side, n] = (abs(s.V[i, 1]) + abs(s.V[j, 1])) / 2; s.light[side, n] = unit((s.vn[i] + s.vn[j]) * (0, 1, 1))
            for n in [n for n in Z if (n in own[1]) != (n in own[-1])]:           # a height only one end has: on the straight line between its neighbours
                s.depth[side, n] = np.interp(Z[n], [Z[m] for m in both], [s.depth[side, m] for m in both]); s.light[side, n] = np.array((0, side, 0.))
        s.low_face = {side: s.low_stone(lambda k, n, c: n[1] * side > .9 and 3.26 < c[2] < 3.40, (0, 2)) for side in (1, -1)}
        s.low_top = s.low_stone(lambda k, n, c: n[2] > .95 and 3.38 < c[2] < 3.46, (0, 1))

    def end(s, e):
        """The end's own faces up to the band's top (they go), and the corners of the edge that leaves open, by side and height."""
        gone = (s.H - e * s.V[:, 0][s.F] < .205).all(1) & (s.V[:, 2][s.F].max(1) < 3.232); keep = s.F[~gone]
        edges = {(int(a), int(b)) for i, j in ((0, 1), (1, 2), (2, 0)) for a, b in keep[:, (i, j)]}
        rim = {i for a, b in edges if (b, a) not in edges for i in (a, b)}; own = {1: {}, -1: {}}
        for i in rim:
            u, d, z = s.V[i]
            if z < 3.24 and abs(d) > .30: own[1 if d > 0 else -1].setdefault(min(Z, key=lambda n: abs(Z[n] - z)), []).append(i)
        for side in own:
            for n in own[side]: own[side][n].sort(key=lambda i: -abs(s.V[i, 1]))  # the outermost first: the stone's face
        return gone, own

    def low_stone(s, pick, axes):
        """Picture places of the low stone between the piece's middle battlements: an affine map over the two axes, and its middle."""
        P = s.V[s.F]; n = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]); a = np.linalg.norm(n, axis=1); n /= np.maximum(a, 1e-12)[:, None]; c = P.mean(1)
        k = max((k for k in range(len(P)) if abs(c[k, 0]) < .3 and pick(k, n[k], c[k])), key=lambda k: a[k])
        return np.linalg.solve(np.c_[P[k][:, axes], np.ones(3)], s.U[k]), P[k][:, axes[0]].mean(), axes

    def low_uv(s, m, p, e):
        """The place of corner p of a new low stone at end e in the picture of map m."""
        M, mid, (_, j) = m; return np.array((mid + .5 * (p[0] - e * s.H), np.clip(p[j], -.25, 9.), 1.)) @ M

    def slide(s, k, d):
        """How the picture place changes when one goes d metres along the wall in the plane of face k."""
        a, b = s.V[s.F[k][1]] - s.V[s.F[k][0]], s.V[s.F[k][2]] - s.V[s.F[k][0]]
        q = np.linalg.solve(((a @ a, a @ b), (a @ b, b @ b)), (a[0] * d, b[0] * d)); return q[0] * (s.U[k][1] - s.U[k][0]) + q[1] * (s.U[k][2] - s.U[k][0])

    def beside(s, gone, a, b):
        """(face, corner) of a and of b beside the open edge a-b: of one face if there is one, else of the two nearest in the picture."""
        fa, fb = (np.flatnonzero(~gone & (s.F == i).any(1)) for i in (a, b)); at = lambda k, i: (k, list(s.F[k]).index(i)); both = np.intersect1d(fa, fb)
        if len(both): return at(both[0], a), at(both[0], b)
        return min(((at(k, a), at(q, b)) for k in fa for q in fb), key=lambda t: np.linalg.norm(s.U[t[0]] - s.U[t[1]]))

    def joined(s, ends):
        """The piece made to meet a neighbour at the given ends (1, -1): corners, faces, UVs and normals of the faces."""
        s.out_v, s.out_f, s.out_u, s.out_n = [v.copy() for v in s.V], [], [], []; U, N = s.U.copy(), s.N.copy(); gone = np.zeros(len(s.F), bool)
        for e in ends:
            off, own = s.ends[e]; gone |= off; light, shift = {}, {}
            for side in (1, -1): s.stones(e, side, own[side], light, shift); s.band(e, side, off, own[side], light); s.low(e, side)
            s.low_floor(e); s.core(e)
            for k, j in zip(*np.nonzero(np.isin(s.F, list(light)) & ~off[:, None])):
                i = s.F[k][j]; N[k, j] = light[i]
                if i in shift: U[k, j] = s.U[k][j] + s.slide(k, shift[i])
        keep = np.flatnonzero(~gone); V = np.array(s.out_v); F = np.r_[s.F[keep], np.array(s.out_f, int).reshape(-1, 3)]
        U, N = np.r_[U[keep], np.array(s.out_u).reshape(-1, 3, 2)], np.r_[N[keep], np.array(s.out_n).reshape(-1, 3, 3)]
        area = np.linalg.norm(np.cross(V[F][:, 1] - V[F][:, 0], V[F][:, 2] - V[F][:, 0]), axis=1); ok = area > 1e-7      # corners that fell together
        return V, F[ok], U[ok], N[ok]

    def vert(s, p): s.out_v.append(np.array(p, float)); return len(s.out_v) - 1

    def tri(s, ids, uv, normals, out):
        """A new triangle that looks along `out`."""
        a, b, c = (s.out_v[i] for i in ids); o = 1 if np.cross(b - a, c - a) @ np.array(out, float) > 0 else -1
        s.out_f.append(ids[::o]); s.out_u.append(np.array(uv)[::o]); s.out_n.append(np.array([unit(np.array(n, float)) for n in normals])[::o])

    def plain(s, ids):
        """Picture places of one colour, that of the wall's joints (a tiny spot, not a point: the normal map needs a direction)."""
        return [JOINT_UV + JOINT_SCALE * np.array((s.out_v[i][0] + s.out_v[i][1], .5 * s.out_v[i][2])) for i in ids]

    def stones(s, e, side, own, light, shift):
        """The end stones grow to the border, or to their joint."""
        front = np.array((0, side, 0.)); at = {n: j for names, _, _, j in JOINTS[side] for n in names}
        for n in [n for n in own if n not in BAND]:
            for i in own[n]:
                s.out_v[i] = np.array((e * s.H + (at[n] - e * HALF if n in at else 0.), side * s.depth[side, n], Z[n]))
                light[i] = unit(s.vn[i] * (.35, 1, 1)) if n in at else s.light[side, n]      # at a joint the edge is a little rounded; one stone has none
                if n not in at and n != "bu": shift[i] = -e * INWARD[side, e]["c2" if Z[n] < 1.287 else "c3" if Z[n] < 1.95 or side > 0 else "c4"]
        for names, under, over, j in JOINTS[side]:
            col = [own[n][0] if n in own else own[under][0] for n in names]; deep = [s.vert((e * s.H + j, side * (s.depth[side, n] - DEEP), Z[n])) for n in names]
            lit = [s.vn[i] * (.8, 1, 1) for i in col]; out = (e * .8, side, 0)
            for q in range(len(col) - 1):
                for ids, nn in (((col[q], col[q + 1], deep[q + 1]), (lit[q], lit[q + 1], front)), ((col[q], deep[q + 1], deep[q]), (lit[q], front, front))): s.tri(ids, s.plain(ids), nn, out)
            for i, w, l, groove in ((col[0], deep[0], lit[0], under), (col[-1], deep[-1], lit[-1], over)):      # the joint's foot and head, to the
                if groove not in own: continue                                    # grooves: almost level, seen from above and from below
                ids = (i, w, own[groove][0])
                for out, at in ((front, ids), (-front, [s.vert(s.out_v[x]) for x in ids])): s.tri(at, s.plain(at), (l, front, front), out)

    def band(s, e, side, gone, own, light):
        """The gold band runs on from where its own end begins to round off; its picture goes back the way it came."""
        names = ("bu",) + BAND; old = [own[n][0] for n in names]; new = old[:1] + [s.vert((e * s.H, side * s.depth[side, n], Z[n])) for n in BAND]; lit = [s.light[side, n] for n in names]
        for i, n in zip(old[1:], lit[1:]): light[i] = n
        for q in range(len(old) - 1):
            out = (0, side, 1.) if q > 1 else (0, side, 0.); at = s.beside(gone, old[q], old[q + 1]); ta, tb = (s.U[k] for k in at)
            na, nb = (t + s.slide(k, -e * (s.H - e * s.V[i, 0])) for t, (k, _), i in zip((ta, tb), at, old[q:q + 2]))
            if q: s.tri((old[q], old[q + 1], new[q]), (ta, tb, na), (lit[q], lit[q + 1], lit[q]), out); s.tri((old[q + 1], new[q + 1], new[q]), (tb, nb, na), (lit[q + 1], lit[q + 1], lit[q]), out)
            else: s.tri((old[0], old[1], new[1]), (ta, tb, nb), (lit[0], lit[1], lit[1]), out)
        a, c = old[-1], new[-1]; back = [s.vert((x, side * .27, Z["pb"])) for x in (s.V[a, 0], e * s.H)]; up = (0, 0, 1)      # its top, under the low stone
        for ids in ((a, c, back[1]), (a, back[1], back[0])): s.tri(ids, [tb + .02 * (s.out_v[i] - s.out_v[a])[:2] for i in ids], (up,) * 3, up)

    def low(s, e, side):
        """The face of the low stone's half at this end, with a small slope down to the battlement beside it."""
        front, slope = np.array((0, side, 0.)), np.array((-e * .8, side, 0.)); q = [s.vert((e * (s.H - x), side * d, z)) for x, d in s.low_line(e, side) for z in LOW_Z]
        uv = [s.low_uv(s.low_face[side], s.out_v[i], e) for i in q]
        for a, b, c, n in ((0, 1, 3, (slope, slope, front)), (0, 3, 2, (slope, front, front)), (2, 3, 5, (front,) * 3), (2, 5, 4, (front,) * 3)): s.tri((q[a], q[b], q[c]), (uv[a], uv[b], uv[c]), n, front)

    def low_line(s, e, side): return LOW[e, side] + ((0., LOW_MID[side]),)

    def low_floor(s, e):
        line = list(s.low_line(e, 1)) + [(x, -d) for x, d in s.low_line(e, -1)[::-1]]; q = [s.vert((e * (s.H - x), d, LOW_Z[1])) for x, d in line]; up = (0, 0, 1)
        uv = [s.low_uv(s.low_top, s.out_v[i], e) for i in q]
        for i in range(1, len(q) - 1): s.tri((q[0], q[i], q[i + 1]), (uv[0], uv[i], uv[i + 1]), (up,) * 3, up)

    def core(s, e):
        """A plain block deep inside the seam: through a hair crack one sees a groove, not the meadow behind the wall."""
        for side in (1, -1):
            q = [s.vert((e * (s.H - x), side * .27, z)) for x in (.45, 0.) for z in (0., 3.2)]; front = (0, side, 0)
            for ids in ((q[0], q[1], q[3]), (q[0], q[3], q[2])): s.tri(ids, s.plain(ids), (front,) * 3, front)


def close_gaps(o):
    """Puts joined pieces in place of TU_Castle's 99 wall pieces; every other face stays as it is."""
    me = o.data; a = Faces(me); kit = [base(m) for m in me.materials].index(KIT); walls = [Piece(a, f) for f in wall_pieces(a, kit)]
    assert len(walls) == PIECES, "%d wall pieces instead of %d: is this model joined already?" % (len(walls), PIECES)
    first = walls[0]; far = 0.
    for w in walls:                                                               # one mesh, only stretched along the wall: then one joined piece fits all
        p, n = w.place(first.p, first.normal, first.half); far = max(far, np.abs(p - (w.p @ w.frame + w.centre)).max(), np.abs(w.uv - first.uv).max())
    assert far < 1e-4, "the wall pieces differ by %.5f" % far
    seams = Seams(first); made = {}; V, F, U, N = [], [], [], []; count = joints = 0
    for w in walls:
        near = lambda e: any(np.linalg.norm(v.centre - w.centre - 2 * e * w.half * w.frame[0]) < .05 for v in walls)
        ends = tuple(e for e in (1, -1) if near(e)); joints += 1 in ends
        if ends not in made: made[ends] = seams.joined(ends)
        v, f, u, n = made[ends]; p, n = w.place(v, n, first.half); V.append(p); F.append(f + count); U.append(u); N.append(n); count += len(p)
    V, F, U, N = (np.concatenate(x) for x in (V, F, U, N)); used = np.unique(F); V, F = V[used], np.searchsorted(used, F)

    keep = np.ones(len(a.total), bool); keep[np.concatenate([w.faces for w in walls])] = False; corner = np.repeat(keep, a.total)
    old = np.unique(a.corner[corner]); new = bpy.data.meshes.new("wall"); total = np.r_[a.total[keep], np.full(len(F), 3)]
    co = np.r_[a.co[old], V]; vi = np.r_[np.searchsorted(old, a.corner[corner]), F.ravel() + len(old)]; uv = np.r_[a.uv[corner], U.reshape(-1, 2)]; normal = np.r_[a.normal[corner], N.reshape(-1, 3)]
    new.vertices.add(len(co)); new.vertices.foreach_set("co", co.astype(np.float32).ravel()); new.loops.add(len(vi)); new.loops.foreach_set("vertex_index", vi.astype(np.int32))
    new.polygons.add(len(total)); new.polygons.foreach_set("loop_start", np.r_[0, np.cumsum(total)[:-1]].astype(np.int32))
    for m in me.materials: new.materials.append(m)
    new.polygons.foreach_set("material_index", np.r_[a.mat[keep], np.full(len(F), kit)].astype(np.int32))
    new.update(calc_edges=True); assert not new.validate(), "Blender found something wrong with the new mesh"
    new.uv_layers.new(name=me.uv_layers.active.name).data.foreach_set("uv", uv.astype(np.float32).ravel())
    new.attributes.new("custom_normal", 'FLOAT_VECTOR', 'CORNER').data.foreach_set("vector", normal.astype(np.float32).ravel())      # as they are: normals_split_custom_set would even them out
    name = me.name; o.data = new; bpy.data.meshes.remove(me); new.name = name
    print("WALL %d pieces, %d joints closed, %d -> %d triangles; TU_Castle now %d triangles" % (len(walls), joints, len(walls) * TRIS, len(F), (total - 2).sum()))


def save(obs, path):
    bpy.ops.object.select_all(action='DESELECT')
    for n, o in obs.items(): o.data.name = n; o.name = n; o.data.transform(TURN); o.select_set(True)
    bpy.context.view_layer.objects.active = next(iter(obs.values()))
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, axis_forward='-Z', axis_up='Y', apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
                             bake_space_transform=True, mesh_smooth_type='OFF', use_mesh_modifiers=True, path_mode='STRIP', add_leaf_bones=False)
    print("WROTE", path, os.path.getsize(path), "bytes")


def check(old, new):
    """Compares two versions of the model: order, materials, and every face that is not of a wall piece."""
    models = []
    for path in (old, new):
        obs = load(path); models.append({n: ([base(m) for m in o.data.materials], Faces(o.data)) for n, o in obs.items()})
    a, b = models; same = list(a) == list(b); print("OBJECTS", list(a), "the same" if same else "NOT THE SAME: %s" % list(b))
    for n in a:
        (ma, fa), (mb, fb) = a[n], b[n]; ka, kb = np.ones(len(fa.total), bool), np.ones(len(fb.total), bool)
        if n == "TU_Castle":                                                      # the wall pieces before; whatever comes after the rest now
            ka[np.concatenate(wall_pieces(fa, ma.index(KIT)))] = False; kb[ka.sum():] = False
        ca, cb = np.repeat(ka, fa.total), np.repeat(kb, fb.total); ok = ma == mb and (fa.total[ka] == fb.total[kb]).all() and (fa.mat[ka] == fb.mat[kb]).all()
        far = [np.abs(p - q).max() for p, q in ((fa.co[fa.corner[ca]], fb.co[fb.corner[cb]]), (fa.normal[ca], fb.normal[cb]), (fa.uv[ca], fb.uv[cb]))] if ok else [9, 9, 9]
        ok = ok and far[0] < 2e-4 and far[1] < .01 and far[2] < 1e-5; same = same and ok      # Blender's importer evens out normals half a degree apart
        print("%s %s: %d faces compared, %d before and %d now in all | materials %s | farthest: place %.6f m, normal %.5f, UV %.7f | bounds %s, were %s" % (
            "OK  " if ok else "BAD ", n, ka.sum(), len(ka), len(kb), "the same" if ma == mb else "NOT THE SAME", *far, *("%s .. %s" % (f.co.min(0).round(3), f.co.max(0).round(3)) for f in (fb, fa))))
    print("CHECK", "passed" if same else "FAILED"); return same


def main(argv):
    opt = lambda n, d: argv[argv.index(n) + 1] if n in argv else d
    if "--check" in argv:
        i = argv.index("--check"); sys.exit(0 if check(argv[i + 1], argv[i + 2]) else 1)
    src = opt("--map", MAP); obs = load(src); close_gaps(obs["TU_Castle"]); save(obs, opt("--out", src))


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:])

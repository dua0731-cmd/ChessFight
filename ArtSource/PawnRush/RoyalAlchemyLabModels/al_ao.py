"""Royal alchemy lab (R1122): the crevices' shade baked into the models as a vertex colour ("Color", linear, multiplies the
material's colour, like the carriage yard's RcyTintLit), 2026-12-28. The user chose the strong draft: the open share of the
sky within DISTANCE m, squared.

Edges are cut only where the shade bends, whole loops at a time, so that no T-joint opens. bake() keeps its result in
textures/ao until the geometry or this file changes.
"""
import hashlib, math, os, pickle
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
STORE = os.path.join(HERE, "textures", "ao")
DISTANCE, POWER = 1.0, 2.0


def _rays(n):
    """n directions over the hemisphere, more of them near the normal (cosine)."""
    out = []
    for i in range(n):
        r, t = math.sqrt((i + .5) / n), i * 2.39996323
        out.append((r * math.cos(t), r * math.sin(t), math.sqrt(1 - r * r)))
    return np.array(out)


FEW, MANY = _rays(16), _rays(48)


def _stand(off, scale=1.0, turn=0.0):
    """Where a part stands: scaled, turned about z, moved."""
    c, s = math.cos(turn), math.sin(turn)
    rot = np.array(((c, -s, 0), (s, c, 0), (0, 0, 1)))
    return (lambda p: (p * scale) @ rot.T + off), (lambda n: n @ rot.T)


class Sky:
    def __init__(self, parts):
        v, f = [], []
        for m, stand in parts:
            i = len(v)
            v += stand(np.array(m.v)).tolist()
            f += [[j + i for j in q] for q in m.f]
        self.tree = BVHTree.FromPolygons(v, f)

    def open(self, p, n, rays):
        """The open share at p, and whether p lies inside another part."""
        n = n / np.linalg.norm(n)
        u = np.cross((0, 0, 1) if abs(n[2]) < .9 else (0, 1, 0), n)
        u /= np.linalg.norm(u)
        d = rays @ np.stack((u, np.cross(n, u), n))
        o, cast, hits, inside = Vector(p + n * .006), self.tree.ray_cast, 0, 0
        for q in d.tolist():
            q = Vector(q)
            h = cast(o, q, DISTANCE)
            if h[0] is not None:
                hits += 1
                inside += h[1].dot(q) > 0
        return 1 - hits / len(d), inside * 2 > len(d)


def _refine(m, sky, world, turned, least, wrong):
    """Cuts the mesh's quads where a straight blend of the shade between two corners would be wrong."""
    root, cuts = {}, {}

    def find(k):
        flip = False
        while root.setdefault(k, (k, False))[0] != k:
            k, g = root[k]
            flip ^= g
        return k, flip
    V, N = [np.array(p) for p in m.v], [np.array(p) for p in m.n]
    name = [tuple(np.round(p, 3).tolist()) for p in V]

    def edge(f, i):
        a, b = f[i], f[(i + 1) % len(f)]
        return ((name[a], name[b]), False) if name[a] <= name[b] else ((name[b], name[a]), True)
    for f in m.f:
        if len(f) == 4:
            for i in (0, 1):
                (k0, g0), (k1, g1) = edge(f, i), edge(f, i + 2)
                if k0[0] != k0[1] and k1[0] != k1[1]:
                    (r0, s0), (r1, s1) = find(k0), find(k1)
                    if r0 != r1:
                        root[r1] = (r0, g0 ^ g1 ^ s0 ^ s1 ^ True)      # opposite sides of a quad run against each other
    for f in m.f:
        mid = sum(V[j] for j in f) / len(f)
        for i in range(len(f)):
            a, b = f[i], f[(i + 1) % len(f)]
            l = np.linalg.norm(world(V[b]) - world(V[a]))
            if l < least:
                continue
            k, g = edge(f, i)
            r, s = find(k)

            def at(t):
                p, n = V[a] * (1 - t) + V[b] * t, N[a] * (1 - t) + N[b] * t
                c = mid - p
                return sky.open(world(p + c * min(.3, .02 / max(1e-6, np.linalg.norm(c)))), turned(n), FEW)[0]

            def split(t0, t1, v0, v1):
                if (t1 - t0) * l < least:
                    return
                q = (.25, .5, .75) if (t1 - t0) * l > 4 * least else (.5,)
                got = [at(t0 + (t1 - t0) * e) for e in q]
                if max(abs(x - (v0 + (v1 - v0) * e)) for x, e in zip(got, q)) < wrong:
                    return
                t, vm = (t0 + t1) / 2, got[len(q) // 2]
                cuts.setdefault(r, set()).add(round(1 - t if g ^ s else t, 6))
                split(t0, t, v0, vm)
                split(t, t1, vm, v1)
            split(0.0, 1.0, at(0.0), at(1.0))
    v, n, uv, faces, mats, at = [], [], [], [], [], 0

    def ts(f, i):
        k, g = edge(f, i)
        if k[0] == k[1]:
            return []
        r, s = find(k)
        return sorted(round(1 - t, 6) if g ^ s else t for t in cuts.get(r, ()))
    for f, mt in zip(m.f, m.m):
        U = [np.array(q) for q in m.uv[at:at + len(f)]]
        at += len(f)
        P, M = [V[j] for j in f], [N[j] for j in f]

        def put(rows):
            faces.append(list(range(len(v), len(v) + len(rows))))
            for p, q, w in rows:
                v.append(tuple(p)), n.append(tuple(q / max(1e-9, np.linalg.norm(q)))), uv.append(tuple(w))
            mats.append(mt)
        cut = [ts(f, i) for i in range(len(f))]
        same = lambda a, b: len(a) == len(b) and all(abs(x + y - 1) < 1e-5 for x, y in zip(a, b[::-1]))
        if len(f) == 4 and same(cut[0], cut[2]) and same(cut[1], cut[3]):
            s, t = [0.0] + cut[0] + [1.0], [0.0] + cut[1] + [1.0]
            mix = lambda q, x, y: (q[0] * (1 - x) + q[1] * x) * (1 - y) + (q[3] * (1 - x) + q[2] * x) * y
            for x0, x1 in zip(s[:-1], s[1:]):
                for y0, y1 in zip(t[:-1], t[1:]):
                    put([[mix(q, x, y) for q in (P, M, U)] for x, y in ((x0, y0), (x1, y0), (x1, y1), (x0, y1))])
        else:
            rows = []
            for i in range(len(f)):
                j = (i + 1) % len(f)
                rows += [[q[i] * (1 - t) + q[j] * t for q in (P, M, U)] for t in [0.0] + cut[i]]
            put(rows)
    m.v, m.n, m.uv, m.f, m.m = v, n, uv, faces, mats


def bake(parts, name, lo=False, others=(), least=.5, wrong=.20):
    """parts [(Mesh, offset, scale, turn about z)], where they stand while the shade is taken; each Mesh gets its cuts and .c.
    others: more copies of them, that only cast. The far model is not cut: its corners carry the shade of the face's inside,
    shared between neighbours, so that a wide face does not go as dark as its corner."""
    key = hashlib.md5(open(__file__, "rb").read())
    for m, *at in list(parts) + list(others):
        for q in (m.v, m.uv, *at) if len(m.v) else ():
            key.update(np.round(np.array(q, float), 5).tobytes())
    path = os.path.join(STORE, name + ".pkl")
    if os.path.exists(path):
        old = pickle.load(open(path, "rb"))
        if old[0] == key.hexdigest():
            for (m, *_), (m.v, m.n, m.uv, m.f, m.m, m.c) in zip(parts, old[1]):
                pass
            return
    sky = Sky([(m, _stand(*at)[0]) for m, *at in list(parts) + list(others)])
    for m, *at in parts:
        world, turned = _stand(*at)
        if not lo:                                                # the far model only takes the shade its corners can hold
            _refine(m, sky, world, turned, least, wrong)
        m.c = [1.0] * len(m.v)
        for f in m.f:
            P = [np.array(m.v[j]) for j in f]
            mid, got = sum(P) / len(P), []
            for p, j in zip(P, f):
                c = mid - p
                got.append(sky.open(world(p + c * (.4 if lo else min(.3, .02 / max(1e-6, np.linalg.norm(c))))), turned(np.array(m.n[j])), MANY))
            seen = [a for a, inside in got if not inside]
            for j, (a, inside) in zip(f, got):                    # a corner sunk into its neighbour: the shade at the joint
                m.c[j] = max(.05, (min(seen + [.5]) if inside else a) ** POWER)
        if lo:
            same = {}
            for j in range(len(m.v)):
                same.setdefault((tuple(np.round(m.v[j], 2)), tuple(np.round(m.n[j], 1))), []).append(j)
            for js in same.values():
                q = sum(m.c[j] for j in js) / len(js)
                for j in js:
                    m.c[j] = q
    os.makedirs(STORE, exist_ok=True)
    pickle.dump((key.hexdigest(), [(m.v, m.n, m.uv, m.f, m.m, m.c) for m, *_ in parts]), open(path, "wb"))

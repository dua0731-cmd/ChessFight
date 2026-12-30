"""Royal alchemy lab (R1122): the models made lighter without a change to be seen, 2026-12-29.

lighten() joins the corners that are the same and takes out every vertex its neighbours can stand in for. Each vertex taken out is
remembered by the faces that took its place, and measured again at every later step: it may never lie further than the limits from
the surface, its normal, its place in the picture or its baked shade (LIMITS), so the errors do not add up.
"""
import hashlib, json, math, os, pickle
import numpy as np

# metres off the surface, degrees of the normal, share of a tile, of the shade
LIMITS = {"near": (.0015, 2.5, .003, .03), "far": (.010, 7.0, .012, .06)}


def cut(P):
    """The corners of a flat face as triangles; ears are cut one by one where it is not convex (a wall round a door)."""
    left = list(range(len(P)))
    if len(P) == 3:
        return [left]
    e = np.roll(P, -1, 0)
    n = np.cross(P, e).sum(0)
    if n @ n < 1e-18:
        return [(0, j, j + 1) for j in range(1, len(P) - 1)]
    n = n / np.linalg.norm(n)
    turns = [np.cross(P[i] - P[i - 1], P[(i + 1) % len(P)] - P[i]) @ n for i in left]
    if min(turns) > -1e-9:
        return [(0, j, j + 1) for j in range(1, len(P) - 1)]
    out = []
    while len(left) > 3:
        best = None
        for k in range(len(left)):
            i, j, l = left[k - 1], left[k], left[(k + 1) % len(left)]
            a, b, d = P[i], P[j], P[l]
            if np.cross(b - a, d - b) @ n <= 1e-10:
                continue
            if any(min(np.cross(b - a, P[q] - a) @ n, np.cross(d - b, P[q] - b) @ n, np.cross(a - d, P[q] - d) @ n) > -1e-9 for q in left if q not in (i, j, l)):
                continue
            s = np.linalg.norm(d - a)
            if best is None or s < best[0]:
                best = s, k
        k = best[1] if best else 0
        out.append((left[k - 1], left[k], left[(k + 1) % len(left)]))
        del left[k]
    return out + [tuple(left)]


def lighten(v, n, uv, faces, mats, c, limits):
    """Triangles in and out: (v, n, uv, faces, mats, c); c is (count, k)."""
    far, turn, slide, shade = limits
    v, n, uv, c = np.asarray(v, float), np.asarray(n, float), np.asarray(uv, float), np.asarray(c, float)
    n = n / np.linalg.norm(n, axis=1)[:, None]
    # triangles; the uv is by corner in the order of the faces
    at, tri, ts, tm = 0, [], [], []
    for f, mt in zip(faces, mats):
        for q in cut(v[f]):
            tri.append([f[j] for j in q])
            ts.append([at + j for j in q])
            tm.append(mt)
        at += len(f)
    tri, ts, tm = np.array(tri), np.array(ts), np.array(tm)
    corner = np.concatenate([v[tri.ravel()], n[tri.ravel()], uv[ts.ravel()], c[tri.ravel()]], 1)
    base = np.concatenate([np.round(corner[:, :3], 4), np.round(corner[:, 3:6] * 40), np.round(corner[:, 6:8], 3), np.repeat(tm, 3)[:, None]], 1) + 0.0
    _, same = np.unique(base, axis=0, return_inverse=True)        # one corner seen from several faces: their shades differ a little
    same = same.ravel()
    count = np.bincount(same)
    for k in range(8, corner.shape[1]):
        x = corner[:, k]
        lo, hi = np.full(len(count), np.inf), np.full(len(count), -np.inf)
        np.minimum.at(lo, same, x)
        np.maximum.at(hi, same, x)
        mean = np.bincount(same, x) / count
        corner[:, k] = np.where((hi - lo)[same] <= shade * 3, mean[same], x)
    key = np.concatenate([same[:, None], np.round(corner[:, 8:], 2)], 1) + 0.0
    _, first, wedge = np.unique(key, axis=0, return_index=True, return_inverse=True)
    A = corner[first]                                             # what a joined corner carries
    _, pfirst, place = np.unique(np.round(A[:, :3], 4) + 0.0, axis=0, return_index=True, return_inverse=True)
    place = place.ravel()
    P = A[pfirst, :3]
    A[:, :3] = P[place]
    T = wedge.reshape(-1, 3)
    good = (place[T[:, 0]] != place[T[:, 1]]) & (place[T[:, 1]] != place[T[:, 2]]) & (place[T[:, 0]] != place[T[:, 2]])
    T, tm = T[good], tm[good]
    before = len(T)
    place = place.tolist()
    T = [tuple(t) for t in T.tolist()]
    around = [set() for _ in range(len(P))]
    for i, t in enumerate(T):
        for w in t:
            around[place[w]].add(i)
    held = {}                                                     # triangle -> the corners it stands in for
    N = np.zeros((len(T), 3))
    area = np.zeros(len(T))

    def face(i):
        a, b, d = (A[w, :3] for w in T[i])
        x, y = b - a, d - a
        q = np.array((x[1] * y[2] - x[2] * y[1], x[2] * y[0] - x[0] * y[2], x[0] * y[1] - x[1] * y[0]))
        l = math.sqrt(q @ q)
        return (q / l if l > 1e-12 else q * 0), l
    for i in range(len(T)):
        N[i], area[i] = face(i)
    whole = area.sum()
    cos_turn = math.cos(math.radians(turn))
    cos_flip = math.cos(math.radians(max(8.0, turn * 3)))

    def fits(S, tris):
        """Do the corners S lie on the triangles tris [(3 wedges)] within the limits? The nearest triangle of each, or None."""
        W = A[np.array(tris)]
        a, e0, e1 = W[:, 0, :3], W[:, 1, :3] - W[:, 0, :3], W[:, 2, :3] - W[:, 0, :3]
        q = S[:, None, :3] - a[None]
        d00, d01, d11 = (e0 * e0).sum(1), (e0 * e1).sum(1), (e1 * e1).sum(1)
        d20, d21 = (q * e0[None]).sum(2), (q * e1[None]).sum(2)
        den = np.maximum(d00 * d11 - d01 * d01, 1e-18)
        y, z = (d11 * d20 - d01 * d21) / den, (d00 * d21 - d01 * d20) / den
        B = np.clip(np.stack((1 - y - z, y, z), 2), 0, None)
        B /= B.sum(2, keepdims=True)
        off = ((q - B[:, :, 1:2] * e0[None] - B[:, :, 2:3] * e1[None]) ** 2).sum(2)
        k = off.argmin(1)
        r = np.arange(len(S))
        if off[r, k].max() > far * far:
            return None
        got = (B[r, k][:, :, None] * W[k]).sum(1)
        m = got[:, 3:6]
        if ((m * S[:, 3:6]).sum(1) < cos_turn * np.sqrt((m * m).sum(1))).any():
            return None
        if np.abs(got[:, 6:8] - S[:, 6:8]).max() > slide or np.abs(got[:, 8:] - S[:, 8:]).max() > shade:
            return None
        return k

    def take(p):
        mine = around[p]
        if not mine:
            return False
        next_ = {}
        for i in mine:
            for w in T[i]:
                if place[w] != p:
                    next_.setdefault(place[w], []).append(i)
        own = {}
        for i in mine:
            w = next(w for w in T[i] if place[w] == p)
            own.setdefault(w, []).append(i)
        way = {u: [0, 0] for u in next_}                          # edges run out of p and into it: one of each on a closed one
        for i in mine:
            a, b, d = (place[w] for w in T[i])
            a, b, d = (a, b, d) if a == p else (b, d, a) if b == p else (d, a, b)
            way[b][0] += 1
            way[d][1] += 1
        if any(max(w) > 1 for w in way.values()):                 # two blocks meet in this edge: left as it is
            return False
        rim = [u for u, w in way.items() if sum(w) == 1]          # an open edge: only a corner on a straight one may go, along it,
        if rim:                                                   # or the face would spread over the hole beside it (a door)
            if len(rim) != 2:
                return False
            x, y = P[rim[0]] - P[p], P[rim[1]] - P[p]
            s = y - x
            t = min(1.0, max(0.0, -(x @ s) / max(s @ s, 1e-18)))
            if ((x + t * s) ** 2).sum() > far * far:
                return False
            next_ = {u: next_[u] for u in rim}
        for u in sorted(next_, key=lambda u: ((P[u] - P[p]) ** 2).sum()):
            swap = {}
            for i in next_[u]:
                a = next(w for w in T[i] if place[w] == p)
                b = next(w for w in T[i] if place[w] == u)
                if swap.setdefault(a, b) != b:
                    swap = None
                    break
            if not swap or len(swap) != len(own):
                continue
            gone = set(next_[u])
            stay = [i for i in mine if i not in gone]
            if not stay:
                continue
            made, ok = {}, True
            there = around[u]
            for i in stay:
                t = tuple(swap.get(w, w) for w in T[i])
                a, b, d = (A[w, :3] for w in t)
                x, y = b - a, d - a
                q = np.array((x[1] * y[2] - x[2] * y[1], x[2] * y[0] - x[0] * y[2], x[0] * y[1] - x[1] * y[0]))
                l = math.sqrt(q @ q)
                was = N[i] if area[i] > 1e-6 else A[t[0], 3:6]    # a sliver has no side of its own: its shading tells
                if l < 1e-7 or q @ was < cos_flip * l:
                    ok = False
                    break
                made[i] = t
            if not ok:
                continue
            sets = {frozenset(place[w] for w in T[j]) for j in there if j not in mine}
            if any(frozenset(place[w] for w in t) in sets for t in made.values()):
                continue
            put = []
            for w, fan in own.items():
                new = [i for i in fan if i in made]
                if not new:
                    ok = False
                    break
                S = [A[w]] + [s for i in fan for s in held.get(i, ())]
                k = fits(np.array(S), [made[i] for i in new])
                if k is None:
                    ok = False
                    break
                put.append((new, S, k))
            if not ok:
                continue
            for i in mine:
                held.pop(i, None)
            for new, S, k in put:
                for s, j in zip(S, k):
                    held.setdefault(new[j], []).append(s)
            for i in gone:
                for w in T[i]:
                    around[place[w]].discard(i)
                T[i] = None
            for i, t in made.items():
                T[i] = t
                around[u].add(i)
                N[i], area[i] = face(i)
            around[p] = set()
            return True
        return False
    todo = range(len(P))
    while True:
        near, done = set(), 0
        for p in todo:
            rim = {place[w] for i in around[p] for w in T[i]}
            if take(p):
                done += 1
                near |= rim
        if done < max(3, len(P) * .002):
            break
        todo = sorted(near)
    keep = [i for i, t in enumerate(T) if t]
    use, back = np.unique(np.array([T[i] for i in keep]).ravel(), return_inverse=True)
    f = back.reshape(-1, 3)
    B = A[use]
    grown = (sum(face(i)[1] for i in keep) - whole) / max(whole, 1e-9)
    if abs(grown) > .01 and whole > .5:
        print("AL_LIGHT the surface changed by %.1f %% (%.2f m2)" % (grown * 100, whole / 2))
    return B[:, :3], B[:, 3:6], B[f.ravel(), 6:8], f.tolist(), [int(tm[i]) for i in keep], B[:, 8:], before


STORE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "textures", "light")
ZFIX = os.path.join(os.path.dirname(os.path.abspath(__file__)), "al_zfix.json")


def apply(m, name):
    """lighten() on a Mesh with its baked shade (.c) and glow, kept in textures/light until either changes."""
    c = getattr(m, "c", None)
    c = np.array([1.0] * len(m.v) if c is None or not len(c) else c, float)
    wide = c.ndim == 2
    c = c if wide else c[:, None]
    glow = getattr(m, "glow", None)
    c = c if glow is None else np.concatenate([c, np.array(glow, float)[:, None]], 1)
    key = hashlib.md5(open(__file__, "rb").read().split(b"def groups(")[0] + repr((m.lo, m.f, m.m)).encode())
    for q in (m.v, m.n, m.uv, c):
        key.update(np.round(np.array(q, float), 5).tobytes())
    path = os.path.join(STORE, name + ".pkl")
    got = pickle.load(open(path, "rb")) if os.path.exists(path) else (None, None)
    if got[0] != key.hexdigest():
        got = (key.hexdigest(), lighten(m.v, m.n, m.uv, m.f, m.m, c, LIMITS["far" if m.lo else "near"]))
        os.makedirs(STORE, exist_ok=True)
        pickle.dump(got, open(path, "wb"))
    v, n, uv, f, mats, c, _ = got[1]
    m.v, m.n, m.uv, m.f, m.m = [tuple(p) for p in v.tolist()], [tuple(p) for p in n.tolist()], [tuple(p) for p in uv.tolist()], f, mats
    if glow is not None:
        m.glow, c = c[:, -1].copy(), c[:, :-1]
    m.c = c.copy() if wide else c[:, 0].tolist()
    push(m, name)


def groups(v, f):
    """Which block (corners joined by place) each face belongs to."""
    _, place = np.unique(np.round(np.array(v, float), 4) + 0.0, axis=0, return_inverse=True)
    place = place.ravel()
    up = list(range(place.max() + 1))

    def top(i):
        while up[i] != i:
            up[i] = up[up[i]]
            i = up[i]
        return i
    t = [[int(place[w]) for w in q] for q in f]
    for q in t:
        r = top(q[0])
        for w in q[1:]:
            up[top(w)] = r
    return place, np.array([top(q[0]) for q in t])


def push(m, name):
    """The faces al_zfight.py found lying in another one's plane, moved out by a few millimetres (al_zfix.json)."""
    if os.environ.get("AL_NOPUSH") or not os.path.exists(ZFIX):
        return
    rows = json.load(open(ZFIX)).get(name)
    if not rows:
        return
    v = np.array(m.v, float)
    place, _ = groups(v, m.f)
    from mathutils.kdtree import KDTree
    at = KDTree(len(v))
    for i, p in enumerate(v.tolist()):
        at.insert(p, i)
    at.balance()
    move = {}
    for x, y, z, dx, dy, dz in rows:
        _, i, d = at.find((x, y, z))
        if d < .0012:
            move[int(place[i])] = (dx, dy, dz)
    if len(move) < len(rows) * .98:
        print("AL_LIGHT", name, "zfix is old:", len(move), "of", len(rows), "places found; run al_zfight.py again")
    d = np.array([move.get(int(p), (0, 0, 0)) for p in place])
    m.v = [tuple(p) for p in (v + d).tolist()]

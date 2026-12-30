"""Royal alchemy lab (R1122): where two faces lie in one place and look the same way, so that the picture flickers (z-fighting),
2026-12-29 (the user: "다 되면 z-fighting검사도 실시 해").

    al_zfight.py -- scene                 build the whole hall and keep its triangles (textures/light/zf.npz)
    al_zfight.py -- near|far|both K/N     scan part K of N, side by side if you like; both: near parts beside far ones, as they stand
                                          where one takes over from the other
    al_zfight.py -- report [fix]          the table; fix: add the pushes to al_zfix.json (al_light.push moves the faces), then again

Every face gets sample points; another face within GAP of one of them, over it and turned the same way, is a pair. Points that no
camera in the hall can see (EYES, some 600 places) do not count. Parts stand as built: moving ones at rest.
A push: of two blocks the larger stays and the other's face stands LAYER further out, two layers where it meets two of them.
"""
import json, os, pickle, sys, time
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
ARG = sys.argv[sys.argv.index("--") + 1:]
import al_light                   # noqa: E402
KEEP = os.path.join(al_light.STORE, "zf")
GAP, LAYER, LEAST = .004, .005, 4e-4                              # metres; square metres a pair of blocks must share to be told


def world():
    """Every triangle of the hall, near and far: corners, object, mesh, its number in the mesh, the block it belongs to."""
    import al_lod as L
    t0 = time.time()
    parts = L.scene()
    got, meshes, blocks = {}, [], {}
    for side, obs in (("near", [p[0] for p in parts]), ("far", [p[1] for p in parts])):
        tris, own, mesh, num, blk = [], [], [], [], []
        for k, o in enumerate(obs):
            me = o.data
            me.calc_loop_triangles()
            v = np.empty(len(me.vertices) * 3)
            me.vertices.foreach_get("co", v)
            v = v.reshape(-1, 3)
            t = np.empty(len(me.loop_triangles) * 3, int)
            me.loop_triangles.foreach_get("vertices", t)
            t = t.reshape(-1, 3)
            if me.name not in blocks:
                blocks[me.name] = len(meshes), al_light.groups(v, t.tolist())[1]
                meshes.append((me.name, v, t))
            M = np.array(o.matrix_world)
            w = v @ M[:3, :3].T + M[:3, 3]
            tris.append(w[t[:, ::-1] if np.linalg.det(M[:3, :3]) < 0 else t])
            own.append(np.full(len(t), k))
            mesh.append(np.full(len(t), blocks[me.name][0]))
            num.append(np.arange(len(t)))
            blk.append(blocks[me.name][1])
        got[side] = [np.concatenate(q) for q in (tris, own, mesh, num, blk)]
    os.makedirs(al_light.STORE, exist_ok=True)
    eyes = [list(e) for e, _, _ in L.views().values()]
    pickle.dump((got, meshes, eyes), open(KEEP + ".pkl", "wb"))
    print("AL_Z scene", {k: len(q[0]) for k, q in got.items()}, "meshes", len(meshes), "%.0f s" % (time.time() - t0))


def eyes(more):
    """Where a camera can be: over every floor of the hall, close to the walls too."""
    out = [np.array(e) for e in more]
    for r, n in ((0, 1), (10, 6), (18, 10), (26, 14), (33, 18), (37.5, 24)):
        for z in (-5, 1, 6, 11, 16, 21, 27, 32):
            for i in range(n):
                a = 6.2832 * (i + .37 * (z % 3)) / n
                out.append(np.array((r * np.cos(a), r * np.sin(a), z)))
    return np.array(out + [np.array((x, y, z)) for x in (-4, 0, 4) for y, z in ((-45, 3), (-41, 5), (42, 20))])


def scan(what, part, of):
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    t0 = time.time()
    got, _, more = pickle.load(open(KEEP + ".pkl", "rb"))
    look = eyes(more)
    A, B = (got["far"], got["near"]) if what == "both" else (got[what], got[what])

    def tree(t):
        return BVHTree.FromPolygons(t.reshape(-1, 3).tolist(), np.arange(len(t) * 3).reshape(-1, 3).tolist())
    T = tree(B[0])

    def flat(t):
        n = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0])
        a = np.linalg.norm(n, axis=1)
        return n / np.maximum(a, 1e-12)[:, None], a / 2
    n, area = flat(A[0])
    m, _ = flat(B[0])
    long_ = np.max(np.linalg.norm(A[0] - np.roll(A[0], 1, 1), axis=2), 1)
    bary = {c: np.array([((i + 1 / 3) / c, (j + 1 / 3) / c) for i in range(c) for j in range(c - i)] +
                        [((i + 2 / 3) / c, (j + 2 / 3) / c) for i in range(c) for j in range(c - i - 1)]) for c in range(1, 9)}

    def seen(p, u):
        d = look - p
        far = np.linalg.norm(d, axis=1)
        ok = np.nonzero((d @ u > .05 * far) & (far > .3))[0]
        o = Vector(p + u * (GAP + .001))
        for k in ok[np.argsort(far[ok])].tolist():
            if T.ray_cast(o, Vector(d[k] / far[k]), far[k] - .05)[0] is None:
                return True
        return False
    out = []
    todo = np.nonzero(area > 1e-6)[0]
    for i in todo[part::of].tolist():
        w = bary[min(8, 1 + int(long_[i] / .35))]
        q0, q1, q2 = A[0][i]
        ni, hit = n[i], {}
        for p in q0 + w[:, :1] * (q1 - q0) + w[:, 1:] * (q2 - q0):
            sight = None
            for loc, _, j, d in T.find_nearest_range(p.tolist(), GAP):
                if (j == i and A is B) or (A is not B and A[1][i] == B[1][j]) or m[j] @ ni < .9995:
                    continue
                q = np.array(loc) - p
                if np.linalg.norm(q - (q @ ni) * ni) > 2e-5:
                    continue
                if sight is None:
                    sight = seen(p, ni)
                if not sight:
                    break
                hit[j] = hit.get(j, 0) + 1
        out += [(i, j, area[i] * c / len(w)) for j, c in hit.items()]
    pickle.dump(out, open("%s_%s_%d.pkl" % (KEEP, what, part), "wb"))
    print("AL_Z", what, "%d/%d" % (part, of), "pairs of faces", len(out), "%.0f s" % (time.time() - t0))


def report(fix):
    import glob
    got, meshes, _ = pickle.load(open(KEEP + ".pkl", "rb"))
    size, pairs, rows = {}, {}, {}
    planes = {}

    def node(s, i):
        """A face of a block: (mesh, block, normal, offset), the unit that is pushed."""
        k, t = int(s[2][i]), int(s[3][i])
        if (k, t) not in planes:
            _, v, f = meshes[k]
            a, b, c = v[f[t]]
            u = np.cross(b - a, c - a)
            u = u / max(np.linalg.norm(u), 1e-12)
            planes[k, t] = (k, int(s[4][i]), *(np.round(u, 1) + 0.0).tolist(), round(float(u @ a), 2))
        return planes[k, t]
    whole = {}
    for path in sorted(glob.glob(KEEP + "_*_*.pkl")):
        what = os.path.basename(path).split("_")[1]
        A, B = (got["far"], got["near"]) if what == "both" else (got[what], got[what])
        for i, j, a in pickle.load(open(path, "rb")):
            x, y = node(A, i), node(B, j)
            k = (what,) + tuple(sorted((meshes[x[0]][0][3:], meshes[y[0]][0][3:])))
            r = rows.setdefault(k, [0.0, 0, np.round(A[0][i].mean(0), 2).tolist(), x[2:5], 0.0])
            r[0] += a
            r[1] += 1
            r[4] += a if x == y else 0
            whole[what] = whole.get(what, 0) + a
            for q, s, t in ((x, A, i), (y, B, j)):
                size.setdefault(q, set()).add(int(s[3][t]))
            if x != y:
                pairs.setdefault(x, set()).add(y)
                pairs.setdefault(y, set()).add(x)
    print("AL_Z total m2", {k: round(v, 2) for k, v in whole.items()}, "pairs", len(rows))
    for k, r in sorted(rows.items(), key=lambda q: -q[1][0]):
        if r[0] > LEAST:
            print("AL_Z %-5s %-22s %-22s %7.3f m2 x%-5d of one face %.3f at %s n %s" % (*k, r[0], r[1], r[4], r[2], list(r[3])))
    if not fix:
        return
    full = {}                                                     # the whole flat face, not only where it meets the other
    need = {q[:2] for q in size}
    by = {}
    for s in got.values():
        for k in {q[0] for q in need}:
            on = np.nonzero(s[2] == k)[0]
            if len(on):
                first = on[s[1][on] == s[1][on[0]]]
                for i in first.tolist():
                    if (k, int(s[4][i])) in need:
                        by.setdefault((k, int(s[4][i])), []).append((s, i))
    for lst in by.values():
        for s, i in lst:
            full.setdefault(node(s, i), []).append(int(s[3][i]))

    def big(q):
        _, v, f = meshes[q[0]]
        t = v[f[full[q]]]
        return float(np.linalg.norm(np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]), axis=1).sum() / 2)
    block = {}
    for q in full:
        block[q[:2]] = block.get(q[:2], 0) + big(q)
    layer = {}
    for q in sorted(pairs, key=lambda q: (block[q[:2]], q[:2], big(q)), reverse=True):    # a round one gives way all round
        used = {layer.get(u) for u in pairs[q]}
        layer[q] = next(i for i in range(99) if i not in used)
    old = json.load(open(al_light.ZFIX)) if os.path.exists(al_light.ZFIX) else {}
    moves = {}
    for q, l in layer.items():
        if l:
            name, v, f = meshes[q[0]]
            t = v[f[full[q]]]
            u = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]).sum(0)
            u = np.append(u / np.linalg.norm(u), LAYER * l)
            for w in np.unique(f[full[q]]).tolist():
                d = moves.setdefault(name, {}).setdefault(tuple(np.round(v[w], 4).tolist()), [])
                d.append(u)
    for name, m in moves.items():
        rows = [list(r) for r in old.get(name, [])]               # kept by the place before any push
        now = np.array([[r[0] + r[3], r[1] + r[4], r[2] + r[5]] for r in rows]).reshape(-1, 3)
        for p, d in m.items():
            e = np.array(d)                                       # every face it belongs to moves out by its own layers
            s = np.linalg.pinv(e[:, :3], rcond=.15) @ e[:, 3]
            k = int(np.linalg.norm(now - p, axis=1).argmin()) if len(now) else -1
            if k >= 0 and np.linalg.norm(now[k] - p) < .0012:
                rows[k][3:] = (np.array(rows[k][3:]) + s).tolist()
            else:
                rows.append([*p, *s])
        old[name] = [[round(float(e), 4) for e in r] for r in rows]
    json.dump(old, open(al_light.ZFIX, "w", newline="\n"), separators=(",", ":"))
    print("AL_Z pushed blocks' faces", sum(1 for l in layer.values() if l), "layers", max(layer.values(), default=0), "meshes", len(moves), "places", sum(len(r) for r in old.values()))


if ARG[0] == "scene":
    world()
elif ARG[0] == "report":
    report("fix" in ARG)
else:
    scan(ARG[0], *[int(q) for q in (ARG[1] if len(ARG) > 1 else "0/1").split("/")])

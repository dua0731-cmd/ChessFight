"""A triangle mesh with what hangs on its corners (uv, normal) and points (weights), cut along lines without a change to its look."""

import numpy as np


class Mesh:
    """v (n,3) points; f (m,3) triangles; uv (m,3,2) and nn (m,3,3) by corner; w (n,b) weights; tag (m,) which piece."""

    def __init__(self, v, f, uv, nn, w, tag=None):
        self.v, self.f, self.uv, self.nn, self.w = v, f, uv, nn, w
        self.tag = np.zeros(len(f), int) if tag is None else tag

    def edges(self):
        e = np.sort(np.stack([self.f, np.roll(self.f, -1, 1)], -1), -1).reshape(-1, 2)  # corner i -> i+1
        key, inv = np.unique(e, axis=0, return_inverse=True)
        return key, inv.reshape(-1, 3)

    def split(self, at):
        """at: {edge index: place along it 0..1 from key[0]}: a new point on each of those edges, the triangles cut to fit."""
        key, inv = self.edges()
        ids = np.array(sorted(at))
        if not len(ids):
            return self
        t = np.array([at[i] for i in ids])[:, None]
        a, b = key[ids, 0], key[ids, 1]
        new = np.full(len(key), -1)
        new[ids] = len(self.v) + np.arange(len(ids))
        place = np.zeros(len(key))
        place[ids] = t[:, 0]
        v = np.concatenate([self.v, self.v[a] * (1 - t) + self.v[b] * t])
        w = np.concatenate([self.w, self.w[a] * (1 - t) + self.w[b] * t])
        m = new[inv] >= 0
        keep = ~m.any(1)
        F, U, N, T = [self.f[keep]], [self.uv[keep]], [self.nn[keep]], [self.tag[keep]]
        for i in np.nonzero(~keep)[0]:
            c = [(self.f[i, k], self.uv[i, k], self.nn[i, k]) for k in range(3)]
            mid = [None] * 3
            for k in range(3):
                e = inv[i, k]
                if new[e] >= 0:
                    p, q = c[k], c[(k + 1) % 3]
                    s = place[e] if key[e, 0] == p[0] else 1 - place[e]
                    n = p[2] * (1 - s) + q[2] * s
                    mid[k] = (new[e], p[1] * (1 - s) + q[1] * s, n / max(np.linalg.norm(n), 1e-9))
            k = sum(x is not None for x in mid)
            if k == 1:
                j = next(j for j in range(3) if mid[j] is not None)
                p, q, r = c[j], c[(j + 1) % 3], c[(j + 2) % 3]
                tri = [(p, mid[j], r), (mid[j], q, r)]
            elif k == 2:
                j = next(j for j in range(3) if mid[j] is None)  # the whole edge c[j] -> c[j+1]
                p, q, r = c[j], c[(j + 1) % 3], c[(j + 2) % 3]
                x, y = mid[(j + 1) % 3], mid[(j + 2) % 3]  # x on q-r, y on r-p
                tri = [(x, r, y)]
                if np.sum((v[p[0]] - v[x[0]]) ** 2) < np.sum((v[q[0]] - v[y[0]]) ** 2):
                    tri += [(p, q, x), (p, x, y)]
                else:
                    tri += [(p, q, y), (q, x, y)]
            else:
                tri = [(c[0], mid[0], mid[2]), (mid[0], c[1], mid[1]), (mid[2], mid[1], c[2]), (mid[0], mid[1], mid[2])]
            F.append(np.array([[q[0] for q in x] for x in tri]))
            U.append(np.array([[q[1] for q in x] for x in tri]))
            N.append(np.array([[q[2] for q in x] for x in tri]))
            T.append(np.full(len(tri), self.tag[i]))
        return Mesh(v, np.concatenate(F), np.concatenate(U), np.concatenate(N), w, np.concatenate(T))

    def cut(self, field, within, near=0.36, long=0.030):
        """Cuts the triangles `within` (m,) -> bool along where the biggest of field(points) -> (n,k) changes; tag: which is biggest.
        A point close to the line is moved onto it instead of a new one being made beside it: no slivers, few triangles more."""
        for _ in range(2):  # long edges that cross a narrow piece unseen
            key, inv = self.edges()
            touched = np.zeros(len(key), bool)
            touched[inv[within(self)].ravel()] = True
            a, b = key.T
            lab = field(self.v).argmax(1)
            mid = field((self.v[a] + self.v[b]) * 0.5).argmax(1)
            go = touched & (np.linalg.norm(self.v[a] - self.v[b], axis=1) > long) & (lab[a] == lab[b]) & (mid != lab[a])
            if not go.any():
                break
            self = self.split({i: 0.5 for i in np.nonzero(go)[0]})

        def crossings(skip=None):
            key, inv = self.edges()
            touched = np.zeros(len(key), bool)
            touched[inv[within(self)].ravel()] = True
            a, b = key.T
            lab = field(self.v).argmax(1)
            go = touched & (lab[a] != lab[b])
            if skip is not None:
                go &= ~(skip[a] | skip[b])
            go = np.nonzero(go)[0]
            lo, hi = np.zeros(len(go)), np.ones(len(go))
            la = lab[a[go]]
            for _ in range(14):
                m = (lo + hi) * 0.5
                same = field(self.v[a[go]] * (1 - m)[:, None] + self.v[b[go]] * m[:, None]).argmax(1) == la
                lo, hi = np.where(same, m, lo), np.where(same, hi, m)
            return key, go, (lo + hi) * 0.5, lab

        key, go, t, lab = crossings()
        a, b = key[go].T
        ln = np.linalg.norm(self.v[a] - self.v[b], axis=1)
        # each point's nearest crossing, the closest ones first
        cand = sorted(
            [(ti * li, ai, bi, ti) for ti, li, ai, bi in zip(t, ln, a, b) if ti < near]
            + [((1 - ti) * li, bi, ai, 1 - ti) for ti, li, ai, bi in zip(t, ln, a, b) if 1 - ti < near]
        )
        on = np.zeros(len(self.v), bool)
        v, uv, nn, w = self.v.copy(), self.uv.copy(), self.nn.copy(), self.w.copy()
        ring = [[] for _ in v]
        for i, f in enumerate(self.f):
            for j in range(3):
                ring[f[j]].append((i, j))
        pair = {}
        for _, i, o, ti in cand:
            if on[i]:
                continue
            p = self.v[i] * (1 - ti) + self.v[o] * ti
            ok = True
            new = []
            for f, j in ring[i]:
                q = v[self.f[f]].copy()
                n0 = np.cross(q[1] - q[0], q[2] - q[0])
                q2 = q.copy()
                q2[j] = p
                n1 = np.cross(q2[1] - q2[0], q2[2] - q2[0])
                if n0 @ n1 < 0.5 * np.linalg.norm(n0) * np.linalg.norm(n1) or np.linalg.norm(n1) < 0.15 * np.linalg.norm(n0):
                    ok = False
                    break
                # its place on the sheet by this triangle's own map
                e1, e2, d = q[1] - q[0], q[2] - q[0], p - q[0]
                A = np.array([[e1 @ e1, e1 @ e2], [e1 @ e2, e2 @ e2]])
                x = np.linalg.solve(A + np.eye(2) * 1e-14, [d @ e1, d @ e2])
                new.append((f, j, uv[f, 0] * (1 - x[0] - x[1]) + uv[f, 1] * x[0] + uv[f, 2] * x[1]))
            if not ok:
                continue
            for f, j, u in new:
                uv[f, j] = u
            v[i] = p
            on[i] = True
            w[i] = self.w[i] * (1 - ti) + self.w[o] * ti
        self = Mesh(v, self.f, uv, nn, w, self.tag)
        key, go, t, lab = crossings(on)
        self = self.split(dict(zip(go.tolist(), np.clip(t, 0.05, 0.95).tolist())))
        use = within(self)
        c = self.v[self.f].mean(1)
        self.tag = np.where(use, field(c).argmax(1), self.tag)
        return self

    def part(self, faces):
        ids, f = np.unique(self.f[faces], return_inverse=True)
        return Mesh(self.v[ids], f.reshape(-1, 3), self.uv[faces], self.nn[faces], self.w[ids], self.tag[faces])


def joined(ms):
    at, F = 0, []
    for m in ms:
        F.append(m.f + at)
        at += len(m.v)
    return Mesh(
        np.concatenate([m.v for m in ms]),
        np.concatenate(F),
        np.concatenate([m.uv for m in ms]),
        np.concatenate([m.nn for m in ms]),
        np.concatenate([m.w for m in ms]),
        np.concatenate([m.tag for m in ms]),
    )


def borders(m, tag, k):
    """The edges of piece k that face another piece: (point a, point b, the other piece, triangle), a -> b as in k's triangle."""
    key, inv = m.edges()
    own = tag == k
    cnt = np.zeros((len(key), 2), int)
    other = np.full(len(key), -1)
    for i in range(3):
        np.add.at(cnt[:, 0], inv[own, i], 1)
        np.add.at(cnt[:, 1], inv[~own, i], 1)
        other[inv[~own, i]] = tag[~own]
    r = []
    fi = np.nonzero(own)[0]
    for i in range(3):
        e = inv[fi, i]
        q = (cnt[e, 0] == 1) & (cnt[e, 1] == 1)
        for t, ed in zip(fi[q], e[q]):
            r.append((m.f[t, i], m.f[t, (i + 1) % 3], other[ed], t, i))
    return r


def loops(r):
    """The border edges strung into runs."""
    nxt = {}
    for j, (a, b, *_) in enumerate(r):
        nxt.setdefault(a, []).append(j)
    used = np.zeros(len(r), bool)
    out = []
    for s in range(len(r)):
        if used[s]:
            continue
        run = [s]
        used[s] = True
        b = r[s][1]
        while True:
            c = [j for j in nxt.get(b, []) if not used[j]]
            if not c:
                break
            run.append(c[0])
            used[c[0]] = True
            b = r[c[0]][1]
        # runs that begin in the middle of a line: put the piece before in front
        out.append(run)
    # join runs whose end is another's beginning
    merged = True
    while merged:
        merged = False
        for i in range(len(out)):
            for j in range(len(out)):
                if i != j and r[out[i][-1]][1] == r[out[j][0]][0]:
                    out[i] = out[i] + out[j]
                    out.pop(j)
                    merged = True
                    break
            if merged:
                break
    return out

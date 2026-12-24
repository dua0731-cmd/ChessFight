"""The wings' pieces ready for the bones: each feather's carved skin, its cut edges drawn down, its hidden blade, and what follows which bone."""

import numpy as np
from scipy import ndimage as nd
import work
from mesh import Mesh, borders, loops
from wings import Maps
import cores as C, carved_gen as G, sheet as S, weights as W
from shapes import smooth

LINE = {1: "P5", 2: "P4", 3: "P3", 4: "P2", 5: "P1", 6: "S1", 7: "S2", 8: "T1"}
UNDER = {11: (("P4", 0.5), ("P3", 0.5)), 12: (("P3", 0.3), ("P2", 0.7)), 13: (("P1", 0.5), ("S1", 0.5)), 14: (("S2", 0.6), ("T1", 0.4))}
SKIN, SKIRT, BLADE, WALL = 0, 1, 2, 3


def flip(m):
    """A piece as in a mirror (the right wing's worked on as if it were a left one)."""
    q = np.array([-1.0, 1, 1])
    return Mesh(m.v * q, m.f[:, ::-1], m.uv[:, ::-1], m.nn[:, ::-1] * q, m.w, m.tag[:])


def skirt(m, own, r, maps, B, deep=0.030, arm=0.05):
    """The cut edges r of a piece's carved skin drawn straight down into the wing, as far as its blade (B: where it lies, its top, its bottom)."""
    if not r:
        return own, np.zeros(len(own.f), bool)
    e = np.array([(x[0], x[1]) for x in r])
    P = np.unique(e)
    at = {g: i for i, g in enumerate(P)}
    back = {tuple(np.round(q, 7)): i for i, q in enumerate(own.v)}
    p = m.v[P]
    zt, zb = maps.at("top", p[:, :2], 1), maps.at("bot", p[:, :2], 1)
    up = np.abs(p[:, 2] - zt) < np.abs(p[:, 2] - zb)
    sg = np.where(up, 1.0, -1.0)
    if B is not None:
        R, T, Bo = B
        q = C.px(p[:, :2])[:, ::-1].T
        h = np.where(up, p[:, 2] - nd.map_coordinates(T, q, order=1, mode="nearest"), nd.map_coordinates(Bo, q, order=1, mode="nearest") - p[:, 2])
        on = nd.map_coordinates(R.astype(float), q, order=1) > 0.5
        h = np.where(on, np.clip(h + 0.014, 0.016, 0.055), deep)
    else:
        h = np.full(len(p), arm)
    h = np.minimum(h, np.maximum((zt - zb) * 0.45, 0.004))
    inn = np.zeros((len(P), 2))
    for a, b, _, t, i in r:
        c = m.v[m.f[t]].mean(0)[:2]
        d = m.v[b][:2] - m.v[a][:2]
        nr = np.array([-d[1], d[0]])
        nr = nr * (np.sign(nr @ (c - m.v[a][:2])) or 1.0)
        inn[at[a]] += nr
        inn[at[b]] += nr
    inn /= np.maximum(np.linalg.norm(inn, axis=1, keepdims=True), 1e-9)
    q = p.copy()
    q[:, :2] += inn * 0.003
    q[:, 2] -= sg * h
    n0 = len(own.v)
    F, U, N = [], [], []
    for a, b, _, t, i in r:
        a0, b0, a1, b1 = back[tuple(np.round(m.v[a], 7))], back[tuple(np.round(m.v[b], 7))], n0 + at[a], n0 + at[b]
        F += [(b0, a0, a1), (b0, a1, b1)]
        ua, ub = m.uv[t, i], m.uv[t, (i + 1) % 3]
        U += [(ub, ua, ua), (ub, ua, ub)]
        nr = np.cross(m.v[a] - m.v[b], q[at[a]] - m.v[b])
        nr /= max(np.linalg.norm(nr), 1e-12)
        N += [(nr, nr, nr)] * 2
    return Mesh(
        np.concatenate([own.v, q]),
        np.concatenate([own.f, np.array(F)]),
        np.concatenate([own.uv, np.array(U)]),
        np.concatenate([own.nn, np.array(N)]),
        np.concatenate([own.w, m.w[P]]),
        np.concatenate([own.tag, np.full(len(F), own.tag[0])]),
    ), np.concatenate([np.zeros(len(own.f), bool), np.ones(len(F), bool)])


def wall(m, own, r, maps):
    """The open side of a piece (the arm, the patch by the body) closed from its upper cut edge to its lower one: (points' numbers in m, triangles over them)."""
    out = []
    for run in loops(r):
        c = [r[j][0] for j in run] + [r[run[-1]][1]]
        closed = c[0] == c[-1]
        if closed:  # opened at the body
            i = int(np.argmin(m.v[c[:-1]][:, 0]))
            c = c[i:-1] + c[: i + 1]
        if len(c) < 9:
            continue
        p = m.v[c]
        up = np.abs(p[:, 2] - maps.at("top", p[:, :2], 1)) < np.abs(p[:, 2] - maps.at("bot", p[:, :2], 1))
        far = np.arange(len(c))
        turn = min(range(1, len(c) - 1), key=lambda j: (up[:j] != up[0]).sum() + (up[j:] == up[0]).sum() + 1e-3 * abs(p[j, 0] - p[:, 0].max()))
        A, B = c[: turn + 1], c[turn:][::-1]  # both from the body outward, meeting at the tip
        ua, ub = (np.maximum.accumulate(np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(m.v[q][:, :2], axis=0), axis=1))])) for q in (A, B))
        ua, ub = ua / ua[-1], ub / ub[-1]
        i = j = 0
        while i < len(A) - 1 or j < len(B) - 1:
            if j == len(B) - 1 or (i < len(A) - 1 and ua[i + 1] <= ub[j + 1]):
                t = (A[i + 1], A[i], B[j])
                i += 1
            else:
                t = (B[j], B[j + 1], A[i])
                j += 1
            if len(set(t)) == 3:
                out.append(t)
    return np.array(out).reshape(-1, 3)


def walled(m, own, r, maps):
    """The piece with its open side closed: (piece, which triangles are the wall's)."""
    t = wall(m, own, r, maps)
    if not len(t):
        return own, np.zeros(len(own.f), bool)
    P, f = np.unique(t, return_inverse=True)
    f = f.reshape(-1, 3) + len(own.v)
    p = m.v[t]
    n = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    # one smooth wall: the normals of the triangles round a point together
    g = np.zeros((len(P), 3))
    w = np.repeat(n, 3, 0)
    np.add.at(g, (f - len(own.v)).ravel(), w)
    g /= np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-9)
    nn = g[f - len(own.v)]
    return Mesh(
        np.concatenate([own.v, m.v[P]]),
        np.concatenate([own.f, f]),
        np.concatenate([own.uv, np.broadcast_to(S.at("brown", 0.34, np.array([0.2, 0.5, 0.8])), (len(f), 3, 2))]),
        np.concatenate([own.nn, nn]),
        np.concatenate([own.w, m.w[P]]),
        np.concatenate([own.tag, np.full(len(f), own.tag[0])]),
    ), np.concatenate([np.zeros(len(own.f), bool), np.ones(len(f), bool)])


def feather_w(k, p):
    """{bone: share} of a feather's or a covert's points (as on the left wing)."""
    if k > 10:
        return {n + "_L": np.full(len(p), w) for n, w in UNDER[k]}
    n = LINE[k]
    if n[0] != "P":
        return {n + "_L": np.ones(len(p))}
    _, _, _, a, r, ln = next(q for q in G.LINES if q[0] == n)
    x = (p[:, :2] - np.array(r)) @ G.plane_dir(a)[:2] / ln
    t = smooth(0.34, 0.68, x)
    return {n + "_L": 1 - t, n + "t_L": t}


def swap(b):
    return b[:-1] + {"L": "R", "R": "L"}[b[-1]] if b[-2:] in ("_L", "_R") else b


def build(M, names, below=lambda p: np.zeros(len(p))):
    """[(points, triangles, uv, normals, {bone: share}, kind of each triangle, piece)] of the mesh M cut along its wings (wings.both).
    below(points): 1 for the skin under the mouth's line (it goes with the lower beak)."""
    parts = []
    rest = M.part(M.tag == 20)
    v, f, uv, nn, w, kd = rest.v, rest.f, rest.uv, rest.nn, rest.w, np.zeros(len(rest.f), int)
    q1 = np.array([-1.0, 1, 1])
    old = lambda W_, side: {(swap(n) if side == "R" else n): W_[:, i] for i, n in enumerate(names)}
    for side, more in (("L", 0), ("R", 100)):
        maps = Maps(side)
        m = M if side == "L" else flip(M)

        def add(q, sk, w_, k):
            if side == "R":
                q = flip(q)
                w_ = {swap(a): c for a, c in w_.items()}
            parts.append((q.v, q.f, q.uv, q.nn, w_, sk, k + more))

        for k in C.FLIGHT + C.COVERT:
            bv, bf, _, _, B = C.blade(maps, k)
            q, sk = skirt(m, m.part(m.tag == k + more), borders(m, m.tag, k + more), maps, B)
            add(q, np.where(sk, SKIRT, SKIN), feather_w(k, q.v), k)
            # (a plain strip of the sheet, a little lighter to the feather's end)
            x = bv[:, 1]
            t = 0.60 + 0.22 * (x - x.min()) / max(np.ptp(x), 1e-6)
            add(
                Mesh(bv, bf, S.at("brown", t[bf], np.array([0.2, 0.5, 0.8])[None]), C.normals(bv, bf), None, np.full(len(bf), k)),
                np.full(len(bf), BLADE),
                feather_w(k, bv),
                k,
            )
        # (on the body itself nothing opens)
        off = lambda r: [x for x in r if max(m.v[x[0]][0], m.v[x[1]][0]) > 0.545 and x[2] % 100 <= 20]
        q, sk = walled(m, m.part(m.tag == 15 + more), off(borders(m, m.tag, 15 + more)), maps)
        add(q, np.where(sk, WALL, SKIN), W.patch(q.v, old(q.w, side)), 15)
        # the arm's own edge over them
        own = rest if side == "L" else flip(rest)
        q, sk = walled(m, own, [x for x in off(borders(m, m.tag, 20)) if (x[2] >= 100) == (side == "R")], maps)
        n0 = len(own.v)
        av, af, au, an, aw = q.v[n0:], q.f[sk], q.uv[sk], q.nn[sk], q.w[n0:]
        if side == "R":
            av, af, au, an = av * q1, af[:, ::-1], au[:, ::-1], an[:, ::-1] * q1
        af = np.where(af >= n0, af - n0 + len(v), af)
        v, f, uv, nn, w, kd = (
            np.concatenate([v, av]),
            np.concatenate([f, af]),
            np.concatenate([uv, au]),
            np.concatenate([nn, an]),
            np.concatenate([w, aw]),
            np.concatenate([kd, np.full(len(af), WALL)]),
        )
    parts.append((v, f, uv, nn, W.body(v, {n: w[:, i] for i, n in enumerate(names)}, below(v)), kd, 20))
    return parts

"""What moves in the face of main's eagle: the eyeballs in their openings, the lids, the inside of the beak, and which bone the skin follows."""

import numpy as np
import work
from mesh import borders, loops
from shapes import V, unit, smooth
from faces_cut import Eye, EYE_TAG, JAW_TAG, BALL, mouth, corner, MOUTH
import carved_gen as G, sheet as S, weights as W


def s(a, b, t):
    return smooth(a, b, t) if a < b else 1 - smooth(b, a, t)


UP = V(0, 0, 1)


def smooth_normals(v, f, flip=None):
    n = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    g = np.zeros_like(v)
    for i in range(3):
        np.add.at(g, f[:, i], n)
    g /= np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-12)
    return g[f]


def grid(P, U, closed=False, back=False):
    """A sheet of points (r, c, 3) with its places on the texture (r, c, 2) as triangles; closed: the last column joins the first (U has one column more)."""
    r, c = P.shape[:2]
    F, T = [], []
    cc = c if closed else c - 1
    for i in range(r - 1):
        for j in range(cc):
            k = (j + 1) % c
            a, b, d, e = i * c + j, i * c + k, (i + 1) * c + k, (i + 1) * c + j
            ua, ub, ud, ue = U[i, j], U[i, j + 1], U[i + 1, j + 1], U[i + 1, j]
            F += [(a, b, d), (a, d, e)]
            T += [(ua, ub, ud), (ua, ud, ue)]
    F, T = np.array(F), np.array(T)
    if back:
        F, T = F[:, ::-1], T[:, ::-1]
    v = P.reshape(-1, 3)
    p = v[F]
    ok = np.linalg.norm(np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]), axis=1) > 1e-12
    return v, F[ok], T[ok]


def ball(e):
    """The eyeball: the pupil towards where the painted one looked; its lower half's iris the lighter one."""
    g = e.look
    rt = unit(np.cross(UP, g))
    up = np.cross(g, rt)
    A = np.array([0, 9, 17, 23, 25.2, 28.5, 34, 42, 50, 58, 68, 80, 95.0])
    n = 24
    j = np.arange(n + 1) / n * 2 * np.pi
    j = j + np.pi / n * 0
    P = np.array([[e.c + BALL * (np.cos(a) * g + np.sin(a) * (np.cos(t) * up + np.sin(t) * rt)) for t in j[:-1]] for a in np.radians(A)])
    U = S.at("iris", (A / S.IRIS_TO)[:, None], 0.5 - 0.5 * np.cos(j)[None])
    v, f, u = grid(P, U, True)
    c = v[f].mean(1) - e.c
    nr = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    if (nr * c).sum(1).mean() < 0:
        f, u = f[:, ::-1], u[:, ::-1]
    return v, f, u, unit_rows(v[f] - e.c)


def unit_rows(x):
    return x / np.maximum(np.linalg.norm(x, axis=-1, keepdims=True), 1e-12)


# Where the lids' edges lie at rest, degrees over the eye's middle, and how far their shells go on from there
LID = {"up": (60.0, 158.0, 0.0036), "lo": (-50.0, -148.0, 0.0024)}


def lid(e, which):
    """A lid: part of a shell just over the ball that turns about the eye's own cross axis like a visor; its edge a dark line, turned in to the ball."""
    a0, a1, over = LID[which]
    g = unit(G.GAZE * V(e.mx, 1, 1))
    ax = unit(np.cross(UP, g))
    up = np.cross(g, ax)
    sg = 1 if a1 > a0 else -1
    L = np.radians(np.linspace(-84, 84, 19))
    E = np.array([a0 + 1.0 * sg, a0, a0 + 1.6 * sg, a0 + 6 * sg, a0 + 16 * sg, a0 + 30 * sg, a0 + 48 * sg, a0 + 72 * sg, a1])
    R = BALL + np.array([-0.002, over * 0.75, over + 0.0010, over + 0.0006, over, over, over, over, over])
    T = np.array([0, 0.01, 0.05, 0.16, 0.35, 0.55, 0.7, 0.85, 1.0])
    P = np.array([[e.c + r * (np.cos(l) * (np.cos(b) * g + np.sin(b) * up) + np.sin(l) * ax) for l in L] for b, r in zip(np.radians(E), R)])
    U = S.at("lid", T[:, None], np.linspace(0.1, 0.9, len(L))[None])
    v, f, u = grid(P, U)
    c = v[f].mean(1) - e.c
    nr = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    if (nr * c).sum(1)[len(f) // 2 :].mean() < 0:
        f, u = f[:, ::-1], u[:, ::-1]
    return v, f, u, smooth_normals(v, f)


def ring(m, e):
    """The dark line round the opening: from the skin's cut edge a little in, then down behind the ball. (points, triangles, uv, normals, each point's edge point)"""
    r = [x for x in borders(m, m.tag, EYE_TAG[e.side])]
    L = max(loops(r), key=len)
    ids = [r[j][0] for j in L]
    p = m.v[ids]
    n = len(p)
    if r[L[-1]][1] != r[L[0]][0]:
        print("the opening is not one loop", e.side)
    q = p - e.c
    flat = q - (q @ e.axis)[:, None] * e.axis
    w = unit_rows(flat)
    d = np.linalg.norm(q, axis=1)
    # the first row lies on the skin's edge itself, the second drawn in 3.5 mm and a little down, the third far under the ball
    a = p - w * 0.0025 - e.axis * 0.0030
    rr = np.linalg.norm(a - e.c, axis=1)
    h = a - e.c
    ang = np.arccos(np.clip(unit_rows(h) @ e.axis, -1, 1))
    b = e.c + (BALL - 0.010) * (np.cos(ang + 0.06)[:, None] * e.axis + np.sin(ang + 0.06)[:, None] * w)
    b = np.where((rr < BALL - 0.008)[:, None], a - e.axis * 0.012, b)
    P = np.stack([p, a, b])
    U = S.at("ring", np.array([0.0, 0.25, 1.0])[:, None], (np.arange(n + 1) / n * 6 % 1.0)[None])
    v, f, u = grid(P, U, True)
    nr = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    c = v[f].mean(1) - e.c
    if (nr @ e.axis).mean() < 0:
        f, u = f[:, ::-1], u[:, ::-1]
    return v, f, u, smooth_normals(v, f), np.tile(np.array(ids), 3), np.repeat([0, 1, 2], n)


def mouth_line(m):
    """The mouth's cut as two strings of points from the corners to under the hook: (left, right) numbers in m, ending at the same point."""
    r = [x for x in borders(m, m.tag, JAW_TAG)]
    back = np.array([corner("L")[0], corner("R")[0]])

    # (behind the corners the lower beak goes over into the throat: no cut there)
    def on(i):
        p = m.v[i]
        return abs(mouth(p[None])[0]) < 0.004 or p[1] < -1.22

    r = [x for x in r if on(x[0]) and on(x[1])]
    L = max(loops(r), key=len)
    c = [r[j][0] for j in L] + [r[L[-1]][1]]
    p = m.v[c]
    if p[0, 0] < p[-1, 0]:
        c = c[::-1]
        p = p[::-1]  # from the bird's left corner round to its right
    k = int(np.argmin(np.where(np.abs(p[:, 0] - 0.069) < 0.012, p[:, 1] * 0 + np.abs(p[:, 0] - 0.069), 9)))
    return c[: k + 1], c[k:][::-1]


def fan(Q, C, rows, U, up, under=None):
    """A closed string of points Q (n, 3) drawn in to its middle C in rows (how far in 0..1, how much lower or higher): a dish. U: each row's place on the sheet.
    under: a string right under Q that the dish's outside begins at."""
    P = np.array(([under] if under is not None else []) + [Q * (1 - t) + C * t + UP * h for t, h in rows])
    n = len(Q)
    side = (np.arange(n + 1) / n * 4) % 1.0
    v, f, u = grid(P, np.array([S.at(k, t, side) for k, t in U]), True)
    nr = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    if (nr[:, 2].sum() > 0) != up:
        f, u = f[:, ::-1], u[:, ::-1]
    return v, f, u, smooth_normals(v, f)


def inside(m, jaw_of, upper, lower):
    """The inside of the beak: a roof under the upper one, a floor in the lower one, the tongue. [(v, f, uv, nn, weights)]
    upper, lower(points' numbers): the shares of the skin's cut edge on either side, which the lips keep to."""
    A, B = mouth_line(m)
    a, b = m.v[A], m.v[B]
    back = np.array([b[0] + (a[0] - b[0]) * t for t in np.linspace(0, 1, 9)[1:-1]])
    Q = np.concatenate([a, b[::-1][1:], back])
    n = len(Q)
    C = np.array([0.046, -1.10, 0.0])
    C[2] = np.interp(C[1], *np.array(MOUTH["L"]).T) - 0.004
    out = []
    hinge = np.zeros(n)
    hinge[-len(back) :] = 1  # (at the back the two dishes hang together)
    for up in (False, True):
        sg = 1.0 if not up else -1.0
        d = np.linalg.norm((Q - C)[:, :2], axis=1).mean()
        lip = 0.011 / d
        # (under the hook the lower beak was one piece with it: it gets a front of its own, behind the hook)
        Qr = Q.copy()
        more_ = np.where(hinge < 1, np.maximum(0.334 - Q[:, 2], 0), 0)[:, None]
        if up:
            Qr += UP * more_ + unit_rows((C - Q) * [1, 1, 0]) * np.minimum(more_ * 0.5, 0.016)
        v, f, u, nn = (
            fan(
                Qr,
                C,
                ((0, 0), (lip, 0.002 * sg), (lip * 1.5, 0.012 * sg), (0.42, 0.024 * sg), (0.75, 0.030 * sg), (0.999, 0.031 * sg)),
                (("lip", 0.0), ("lip", 0.8), ("mouth", 0.0), ("mouth", 0.30), ("mouth", 0.55), ("mouth", 0.62)),
                up,
            )
            if not up
            else fan(
                Qr,
                C,
                ((0, 0), (lip, 0.002 * sg), (lip * 1.5, 0.012 * sg), (0.42, 0.024 * sg), (0.75, 0.030 * sg), (0.999, 0.031 * sg)),
                (("lip", 0.0), ("lip", 0.1), ("lip", 0.8), ("mouth", 0.0), ("mouth", 0.30), ("mouth", 0.55), ("mouth", 0.62)),
                up,
                Q,
            )
        )
        more = 1 if up else 0
        # (deep at the back it is dark)
        r = np.arange(len(v)) // n - more
        y = v[:, 1]
        t = s(-1.13, -0.99, y)
        q = np.arange(len(f))
        k = np.isin(r[f], (2, 3, 4, 5)).all(1)
        u = u.copy()
        u[k] = S.at("mouth", (0.05 + 0.10 * (r[f[k]] - 2) + 0.75 * t[f[k]]), np.array([0.2, 0.5, 0.8])[None])
        # (and at its very back, where the two hang together, there are no lips)
        h = np.tile(hinge, 6 + more) > 0
        k = np.isin(r[f], (-1, 0, 1, 2)).all(1) & h[f].any(1)
        u[k] = S.at("mouth", np.full((k.sum(), 3), 0.95), np.array([0.2, 0.5, 0.8])[None])
        j = jaw_of(v) if up else np.zeros(len(v))
        j = np.where((r <= 0) & h, 0, j)
        w = {"Jaw": j, "Head": 1 - j}
        edge = (lower if up else upper)(np.concatenate([A, B[::-1][1:]]))
        near = (r < 3) & ~h
        col = np.arange(len(v)) % n
        for b in set(edge) | {"Jaw", "Head"}:
            x = np.array(np.broadcast_to(w.get(b, 0.0), len(v)), float)
            x[near] = np.broadcast_to(edge.get(b, 0.0), n - len(back))[col[near]]
            w[b] = x
        out.append((v, f, u, nn, w))
    # the tongue
    L, wd, th = 0.125, 0.036, 0.014
    o = np.array([0.049, -1.05, 0.0])
    fw = unit(V(0.10, -1.0, -0.10))
    rt = unit(np.cross(UP, fw)) * -1
    upv = np.cross(rt, fw) * np.sign(np.cross(rt, fw)[2])
    T, K = np.linspace(0, 1, 9), np.arange(11) / 10 * 2 * np.pi
    P = np.zeros((9, 10, 3))
    for i, t in enumerate(T):
        c = o + fw * (L * t) + UP * (np.interp(o[1] + fw[1] * L * t, *np.array(MOUTH["L"]).T) - 0.024 + 0.012 * t * t)
        wide = wd * (1 - 0.25 * t) * np.sqrt(max(0, 1 - max(0, (t - 0.55) / 0.45) ** 2))
        thick = th * np.sqrt(max(0, 1 - max(0, (t - 0.70) / 0.30) ** 2))
        for q in range(10):
            x, z = np.cos(K[q]), np.sin(K[q])
            P[i, q] = c + rt * wide * x + upv * thick * (z - (0.35 * (1 - min(1, abs(x) * 2.2)) if z > 0.3 else 0))
    v, f, u = grid(P, np.array([[S.at("tongue", 0.15 + 0.75 * (1 - t), (0.5 + 0.5 * np.sin(k))) for k in K] for t in T]), True)
    nr = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    mid = np.repeat(P.mean(1), 10, 0)
    if ((v[f].mean(1) - mid[f].mean(1)) * nr).sum(1).mean() < 0:
        f, u = f[:, ::-1], u[:, ::-1]
    j = jaw_of(v)
    out.append((v, f, u, smooth_normals(v, f), {"Jaw": j, "Head": 1 - j}))
    return out


def build(m, names):
    """The face's parts beside the skin's: [(points, triangles, uv, normals, {bone: share}, kind, piece)]."""
    parts = []
    one = lambda n: np.ones(n)
    kind = lambda f, k: np.full(len(f), k)
    beak = m.part(m.tag == JAW_TAG)
    parts.append(
        (beak.v, beak.f, beak.uv, beak.nn, W.body(beak.v, {n: beak.w[:, i] for i, n in enumerate(names)}, np.ones(len(beak.v))), kind(beak.f, 0), 40)
    )
    for q in "LR":
        e = Eye(q)
        v, f, u, nn, ids, row = ring(m, e)
        w = W.body(m.v[ids], {n: m.w[ids][:, i] for i, n in enumerate(names)})
        parts.append((v, f, u, nn, w, kind(f, 4), 50))
        v, f, u, nn = ball(e)
        parts.append((v, f, u, nn, {"Eye_" + q: one(len(v))}, kind(f, 5), 51))
        for k, b in (("up", "LidUp_"), ("lo", "LidLo_")):
            v, f, u, nn = lid(e, k)
            parts.append((v, f, u, nn, {b + q: one(len(v))}, kind(f, 6), 52))
    old = lambda i: {n: m.w[i][:, k] for k, n in enumerate(names)}
    for i, (v, f, u, nn, w) in enumerate(
        inside(
            m,
            lambda p: W.jaw(np.where(np.arange(3) == 2, 0.35, p), np.ones(len(p))),
            lambda i: W.body(m.v[i], old(i), np.zeros(len(i))),
            lambda i: W.body(m.v[i], old(i), np.ones(len(i))),
        )
    ):
        parts.append((v, f, u, nn, w, kind(f, 7), 53 + i))
    return parts

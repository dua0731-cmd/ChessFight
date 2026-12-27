"""Towers of every height out of ONE generated tower: stand it upright and round, take it apart at its level seams, stack its courses again."""

import numpy as np
import seams as Q
import soup as S
import wall as W


def upright(s, rows=24):
    """axis of the tower to x = z = 0 and upright, its ground plan round. s: any soup that stands about upright"""
    lo, hi = s.box()
    p = s.P.reshape(-1, 3)
    ys, cs = [], []
    for y in np.linspace(lo[1] + 0.06 * (hi[1] - lo[1]), lo[1] + 0.62 * (hi[1] - lo[1]), rows):
        q = p[np.abs(p[:, 1] - y) < 0.012 * (hi[1] - lo[1])]
        c = (q.min(0) + q.max(0)) / 2
        for _ in range(8):  # the outermost point in every direction, then the circle through them
            a = np.arctan2(q[:, 0] - c[0], q[:, 2] - c[2])
            r = np.hypot(q[:, 0] - c[0], q[:, 2] - c[2])
            b = ((a + np.pi) / (2 * np.pi) * 90).astype(int).clip(0, 89)
            far = np.zeros(90)
            np.maximum.at(far, b, r)
            t = (np.arange(90) + 0.5) / 90 * 2 * np.pi - np.pi
            ok = far > 0.6 * np.median(far)
            A = np.stack([np.sin(t[ok]), np.cos(t[ok]), np.ones(ok.sum())], 1)
            d = np.linalg.lstsq(A, far[ok], rcond=None)[0]
            c = c + [d[0], 0, d[1]]
        ys.append(y)
        cs.append((c[0], c[2]))
    fit = [np.polyfit(ys, np.array(cs)[:, k], 1) for k in (0, 1)]

    def f(q):
        q = q.copy()
        q[:, 0] -= np.polyval(fit[0], q[:, 1])
        q[:, 2] -= np.polyval(fit[1], q[:, 1])
        q[:, 1] -= lo[1]
        return q

    return s.moved(f), fit


def unrolled(s, R):
    """the outside laid flat: x = angle * R (0 = the front), y, z = distance from the axis - R"""
    parts = []
    for side in (-1, 1):
        t = s.cut(0, 0.0, side)
        a = np.arctan2(t.P[:, :, 0], t.P[:, :, 2])
        a = np.where(a * side < 0, np.where(np.abs(a) < np.pi / 2, 0.0, side * np.pi), a)  # corners on the cut belong to this half
        r = np.hypot(t.P[:, :, 0], t.P[:, :, 2])
        parts.append(S.Soup(np.stack([a * R, t.P[:, :, 1], r - R], 2).astype(np.float32), t.N, t.UV))
    return parts[0] + parts[1]


def bend(s, R, seams, to):
    """seams: curves over the unrolled x; to: the heights they are pulled to"""

    def f(p):
        a = np.arctan2(p[:, 0], p[:, 2]) * R
        h = np.stack([c(a) for c in seams], 1)
        y, i = p[:, 1], np.arange(len(p))
        k = np.clip((y[:, None] >= h).sum(1) - 1, 0, len(seams) - 2)
        t = (y - h[i, k]) / (h[i, k + 1] - h[i, k])
        T = np.asarray(to, float)
        q = p.copy()
        q[:, 1] = T[k] + t * (T[k + 1] - T[k])
        return q

    return s.moved(f)


def rounded(s, R, D, x, y, rows):
    """an oval ground plan made round: the slow swell (up to three waves round the tower) of the body between two heights is taken off everywhere"""
    k = (y > rows[0]) & (y < rows[1])
    d = np.nanmedian(np.where(np.isfinite(D[k]), D[k], np.nan), 0)
    a, ok = x / R, np.isfinite(d)
    A = lambda a: np.stack([np.ones_like(a)] + [g(n * a) for n in (1, 2, 3) for g in (np.cos, np.sin)], 1)  # noqa: E731
    c = np.linalg.lstsq(A(a[ok]), d[ok], rcond=None)[0]

    def f(p):
        t, r = np.arctan2(p[:, 0], p[:, 2]), np.hypot(p[:, 0], p[:, 2])
        g = (R + c[0]) / (R + A(t) @ c)
        q = p.copy()
        q[:, 0], q[:, 2] = np.sin(t) * r * g, np.cos(t) * r * g
        return q

    return s.moved(f), c


def ring(s, y0, y1):
    t = s.slab(1, y0, y1)
    t.P = t.P - np.array([0, y0, 0], np.float32)
    return t


def joints(r, R, px=0.02, least=0.012, apart=0.7, reach=0.2):
    """angles of the upright seams of a course"""
    D, x, y = S.front(unrolled(r, R), px)
    m = max(2, int(0.15 * len(y)))
    n = D.shape[1] // 4
    W = np.concatenate([D[:, -n:], D, D[:, :n]], 1)[m:-m]
    J = Q.joints(W, int(reach / px), least, int(apart / px))[0]
    a = [x[0] + (j - n) * px for j in J if n <= j < n + D.shape[1]]
    return np.array(a) / R


def turned(s, a, mirror=False):
    s = s.mirrored() if mirror else s
    M = S.turn(np.degrees(a)).astype(np.float32)
    return S.Soup(s.P @ M.T, s.N @ M.T, s.UV)


INNER = 4.8  # the plain drum inside a stacked tower: behind the deepest joint
FACE, SEAM = 5.24, 5.12  # how far from the axis a stacked tower's stones have their faces, and the seams between its courses
SINK = 0.08  # so deep the crown's ring sits over the round upper edge of the course under it: no slit between them


def clean(s, J):
    """a point of the picture in the middle of a stone's face of a course, far from all its joints (their angles: J): nothing but stone"""
    c, n = s.P.mean(1), s.N.mean(1)
    a, r = np.arctan2(c[:, 0], c[:, 2]), np.hypot(c[:, 0], c[:, 2])
    out = (n[:, 0] * c[:, 0] + n[:, 2] * c[:, 2]) / np.maximum(r, 1e-6)
    big = np.linalg.norm(np.cross(s.P[:, 1] - s.P[:, 0], s.P[:, 2] - s.P[:, 0]), axis=1)
    away = np.abs(np.angle(np.exp(1j * (a[:, None] - J[None])))).min(1) * r if len(J) else np.ones(len(a))
    high = s.box()[1][1]
    good = (out > 0.97) & (np.abs(c[:, 1] - high / 2) < 0.25 * high) & (away > 0.4)
    return s.UV[int(np.argmax(np.where(good, big, -1)))].mean(0)


def drum(r, y0, y1, uv, n=40):
    """a plain drum of one stone's colour (one point of the picture) inside a stacked tower, so that a joint shows stone and not the sky behind it"""
    a = np.arange(n + 1) / n * 2 * np.pi
    P = np.stack([np.stack([np.sin(a) * r, np.full(n + 1, y), np.cos(a) * r], 1) for y in (y0, y1)]).astype(np.float32)
    N = np.stack([np.sin(a), np.zeros(n + 1), np.cos(a)], 1).astype(np.float32)
    i = np.arange(n)
    t = np.concatenate([np.stack([i, i + 1, i + n + 2], 1), np.stack([i, i + n + 2, i + n + 1], 1)])
    return S.Soup(P.reshape(-1, 3)[t], np.concatenate([N, N])[t], np.broadcast_to(np.float32(uv), (2 * n, 3, 2)).copy())


def trued(s, high, faces=True, reach=0.16):
    """a course: its open edges at y 0 and `high` two circles, SEAM from the axis, its stones' faces FACE from it. faces False: the tower's foot, of which
    only the upper edge is laid so. The generated tower grows narrower from course to course and its seams go down a hand or half a metre: stacked in
    another order one course stood out over the other like a shelf"""
    P = s.P.reshape(-1, 3).astype(np.float64)
    a, r, y = np.arctan2(P[:, 0], P[:, 2]), np.hypot(P[:, 0], P[:, 2]), P[:, 1]
    if faces:
        D, _, rows = S.front(unrolled(s, FACE), 0.03)
        k = (rows > 0.25 * high) & (rows < 0.75 * high)
        r = r - np.polyval(np.polyfit(rows[k], np.nanmedian(np.where(np.isfinite(D[k]), D[k], np.nan), 1), 1), y)
    edge, q, least = W.rim(s).reshape(-1), r.copy(), np.full(len(r), SEAM if faces else 0.0)
    for at in (0.0, high) if faces else (high,):
        e = np.flatnonzero(edge & (np.abs(y - at) < 0.05))
        e = e[np.argsort(a[e])]
        u = np.clip(np.abs(y - at) / reach, 0, 1)
        q += np.interp(a, a[e], SEAM - r[e], period=2 * np.pi) * (1 - u * u * (3 - 2 * u))
        least[u < 1] = SEAM
        q[e], y[e] = SEAM, at
    q = np.maximum(q, least)
    out = np.stack([np.sin(a), np.zeros(len(a)), np.cos(a)], 1)
    floor = ((q < SEAM + 1e-6) & (least > 0)).reshape(-1, 3).all(1)  # flat in a seam: it has the light of the face, as wall.seated's
    N = np.where(floor[:, None, None], out.reshape(-1, 3, 3).astype(np.float32), s.N)
    return S.Soup((out * q[:, None] + np.array([0, 1, 0]) * y[:, None]).reshape(-1, 3, 3).astype(np.float32), N, s.UV)


def evened(parts):
    """a tower's parts (prepare.tower) with every course and the foot's upper edge trued, so that they can be stacked in any order"""
    return {**parts, "foot": trued(parts["foot"], parts["foot"].box()[1][1], False), "courses": [(trued(s, h), h, j) for s, h, j in parts["courses"]]}


def stack(foot, courses, crown, height, seed=0, far=None, near=None, high=1.0):
    """foot, crown (None: a drum without one): soups from y 0; courses: [(soup, height, joint angles)], both evened. -> (soup, how much the courses were
    made higher).
    far: (foot, courses, crown) with fewer triangles, taken wherever near(height) is not true. high: about how much higher the courses are wanted"""
    rng = np.random.default_rng(seed)
    fh, ch = foot.box()[1][1], crown.box()[1][1] - SINK if crown else 0.0
    h = np.mean([c[1] for c in courses])
    n = max(1, int(round((height - fh - ch) / (h * high))))
    k = (height - fh - ch) / (n * h)
    low = lambda y: far is not None and not near(y)  # noqa: E731
    out, y, below, last = far[0] if low(fh / 2) else foot, fh, None, -1
    plain = clean(courses[0][0], np.asarray(courses[0][2]))
    for _ in range(n):
        i = int(rng.choice([j for j in range(len(courses)) if j != last or len(courses) == 1]))
        s, hh, J = courses[i]
        best = None
        for _ in range(200):
            a, m = rng.uniform(-np.pi, np.pi), bool(rng.integers(2))
            t = np.mod((-J if m else J) + a, 2 * np.pi)
            d = 9.0 if below is None else np.abs(np.angle(np.exp(1j * (t[:, None] - below[None])))).min()
            if best is None or d > best[0]:
                best = (d, a, m, t)
        _, a, m, below = best
        t = turned(far[1][i][0] if low(y + k * h / 2) else s, a, m)
        t.P = t.P * np.array([1, k * h / hh, 1], np.float32) + np.array([0, y, 0], np.float32)
        out, y, last = out + t, y + k * h, i
    out = out + drum(INNER, fh - 0.4, y + (0.9 if crown else -0.05), plain)
    if crown:
        crown = turned(far[2] if low(y) else crown, rng.uniform(-np.pi, np.pi))
        crown.P = crown.P + np.array([0, y - SINK, 0], np.float32)
        out = out + crown
    return out, k

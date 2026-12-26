"""The room's plain joinery by rule: mouldings, boards, arched boards, rails and turned shapes, as soups of triangles with the baked tiles (tiles.py) laid on in
metres. What has a shape or a surface of its own is a generated piece (kit.py); here is only what the concept art shows as straight work between them.

Frame: x to the viewer's right, y up, z out of the wall toward the viewer, metres. Every shape is a list of (tile, soup).
Two finenesses: near (softened edges, round arcs) and, inside `with far():`, far (plain edges, few steps).
"""

import hashlib
import math

import bpy  # noqa: F401  (brings mathutils with it)
import numpy as np
import where  # noqa: F401  (switches off __pycache__)
from mathutils import Vector
from mathutils.geometry import tessellate_polygon

import soup as S

# how many metres one tile covers; the plain materials have no picture
METRES = dict(walnut=3.2, walnut_dark=3.2, plaster_deep=4.0, ink=3.2, crimson=1.6, claret=2.4, marble_cream=4.0, marble_ink=4.0, plaster=4.0, floor=13.172, brass=1.0, night=1.0, glow=1.0, flame=1.0, dark=1.0)
_near = [True]


class far:
    """with far(): what is made in here is for a far copy"""

    def __init__(self, on=True):
        self.on = on

    def __enter__(self):
        self.before, _near[0] = _near[0], not self.on

    def __exit__(self, *_):
        _near[0] = self.before


def near():
    return _near[0]


def fine(a, b):
    """a in a near copy, b in a far one"""
    return a if _near[0] else b


def _shift(tile, *key):
    """every board its own piece of the sheet: a place on it that depends on where the board is"""
    h = hashlib.md5(repr([round(float(k), 2) for k in key]).encode()).digest()
    return np.array([h[0] * 256 + h[1], h[2] * 256 + h[3]]) / 65536 * METRES[tile]


def _soup(P, N, UV):
    s = S.Soup(np.asarray(P, np.float32), np.asarray(N, np.float32), np.asarray(UV, np.float32))
    return facing(s)


def facing(s):
    """turns over every triangle whose corners run the other way round than its normals say"""
    g = np.cross(s.P[:, 1] - s.P[:, 0], s.P[:, 2] - s.P[:, 0])
    k = (g * s.N.mean(1)).sum(1) < 0
    P, N, UV = s.P.copy(), s.N.copy(), s.UV.copy()
    P[k], N[k], UV[k] = P[k][:, ::-1], N[k][:, ::-1], UV[k][:, ::-1]
    return S.Soup(P, N, UV)


def joined(soups):
    soups = [s for s in soups if len(s)]
    return S.Soup(*(np.concatenate([getattr(s, k) for s in soups]) for k in ("P", "N", "UV")))


def total(parts):
    """[(tile, soup)] with one soup for every tile"""
    have = {}
    for m, s in parts:
        if len(s):
            have.setdefault(m, []).append(s)
    return [(m, joined(v)) for m, v in have.items()]


def quads(q, n, uv):
    """q (m, 4, 3) corners round a face, n their normals, uv (m, 4, 2) -> a soup"""
    i = np.array([[0, 1, 2], [0, 2, 3]])
    pick = lambda a, w: np.asarray(a, float)[:, i].reshape(-1, 3, w)  # noqa: E731
    P, N, UV = pick(q, 3), pick(n, 3), pick(uv, 2)
    k = np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1) > 1e-9
    return _soup(P[k], N[k], UV[k])


# ---------------------------------------------------------------- flat faces


def rect(corner, u, v, tile, turn=False, at=None):
    """a rectangle from a corner along u and v (metres), facing u x v; turn: the grain (it runs along the picture's u) goes along v"""
    corner, u, v = (np.asarray(a, float) for a in (corner, u, v))
    w, h, n = np.linalg.norm(u), np.linalg.norm(v), np.cross(u, v)
    q = np.stack([corner, corner + u, corner + u + v, corner + v])[None]
    a, b = at if at is not None else _shift(tile, *corner, *u, *v)
    st = np.array([[a, b], [a + w, b], [a + w, b + h], [a, b + h]])
    if turn:
        st = np.array([[a, b], [a, b + w], [a + h, b + w], [a + h, b]])
    return quads(q, np.broadcast_to(n / np.linalg.norm(n), q.shape), st[None] / METRES[tile])


def wall(x0, x1, y0, y1, z, tile, turn=False, at=None):
    """upright, facing the viewer"""
    return rect((x0, y0, z), (x1 - x0, 0, 0), (0, y1 - y0, 0), tile, turn, (x0, y0) if at is None else at)


def side(x, z0, z1, y0, y1, tile, toward, turn=False):
    """upright, across the wall, facing toward +x (1) or -x (-1)"""
    if toward > 0:
        return rect((x, y0, z1), (0, 0, z0 - z1), (0, y1 - y0, 0), tile, turn, (z0, y0))
    return rect((x, y0, z0), (0, 0, z1 - z0), (0, y1 - y0, 0), tile, turn, (z0, y0))


def level(x0, x1, z0, z1, y, tile, up=True, turn=False, at=None):
    """flat on the ground (up) or a ceiling"""
    at = (x0, z0) if at is None else at
    if up:
        return rect((x0, y, z1), (x1 - x0, 0, 0), (0, 0, z0 - z1), tile, turn, at)
    return rect((x0, y, z0), (x1 - x0, 0, 0), (0, 0, z1 - z0), tile, turn, at)


# ---------------------------------------------------------------- boards


FACES = {"l": (0, -1), "r": (0, 1), "d": (1, -1), "u": (1, 1), "b": (2, -1), "f": (2, 1)}  # letter: axis, side


def _softened(m, n, first):
    """the normals of an edge between two faces that look along m and n: they keep to the larger one's (the first or not) and turn only halfway toward the other's.
    Turned all the way, an edge that looks away from the lamps is so dark that from afar, thinner than a point of the screen, it lies there as a row of black dots"""
    half = (m + n) / math.sqrt(2)
    return [m, m, half, half] if first else [half, half, n, n]


def board(x0, x1, y0, y1, z0, z1, tile, bevel=0.04, upright=False, hide="b", grain=None):
    """a board with softened edges; hide: which faces nobody sees (l r left right, d u below above, b f back front); its grain runs along x, along y when it
    stands upright, or along the axis told (0, 1, 2)"""
    lo, hi = np.array([x0, y0, z0], float), np.array([x1, y1, z1], float)
    g = grain if grain is not None else 1 if upright else 0
    b = min(bevel, 0.45 * float((hi - lo).min())) if near() else 0.0
    gone = {FACES[c] for c in hide}
    mid, half = (lo + hi) / 2, (hi - lo) / 2
    off = _shift(tile, *mid, *half)
    eye = np.eye(3)

    def spot(c, a):
        """corner c (signs) on the face across axis a"""
        k = half - b
        p = mid + np.array(c) * k
        p[a] = mid[a] + c[a] * half[a]
        return p

    def uv(p, a):
        d = p - mid
        r = [i for i in range(3) if i != a]
        if a != g:
            r = [g, 3 - a - g]
        return (np.array([d[r[0]], d[r[1]]]) + off) / METRES[tile]

    Q, N, T, P3, N3, T3 = [], [], [], [], [], []
    for a in range(3):
        o1, o2 = [i for i in range(3) if i != a]
        for s in (-1, 1):
            if (a, s) in gone:
                continue
            c = []
            for u, v in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                k = [0, 0, 0]
                k[a], k[o1], k[o2] = s, u, v
                c.append(spot(k, a))
            Q.append(c)
            N.append([eye[a] * s] * 4)
            T.append([uv(p, a) for p in c])
    if b > 1e-4:
        for e in range(3):  # the edges along axis e
            a1, a2 = [i for i in range(3) if i != e]
            for s1 in (-1, 1):
                for s2 in (-1, 1):
                    if (a1, s1) in gone or (a2, s2) in gone:
                        continue
                    k0, k1 = [0, 0, 0], [0, 0, 0]
                    k0[a1] = k1[a1] = s1
                    k0[a2] = k1[a2] = s2
                    k0[e], k1[e] = -1, 1
                    c = [spot(k0, a1), spot(k1, a1), spot(k1, a2), spot(k0, a2)]
                    Q.append(c)
                    N.append(_softened(eye[a1] * s1, eye[a2] * s2, half[a2] >= half[a1]))
                    T.append([uv(p, a1) for p in c])
        for k in [(i, j, m) for i in (-1, 1) for j in (-1, 1) for m in (-1, 1)]:
            if any((a, k[a]) in gone for a in range(3)):
                continue
            c = [spot(k, a) for a in range(3)]
            P3.append(c)
            N3.append([eye[a] * k[a] for a in range(3)])
            T3.append([uv(p, 0) for p in c])
    out = [quads(np.array(Q), np.array(N), np.array(T))]
    if P3:
        out.append(_soup(P3, N3, T3))
    return [(tile, joined(out))]


# ---------------------------------------------------------------- mouldings


def arc(cz, cy, r, a0, a1, n=8):
    """points (z, y) on a circle; degrees, 0 = out of the wall, 90 = up"""
    return [(cz + r * math.cos(math.radians(a)), cy + r * math.sin(math.radians(a))) for a in np.linspace(a0, a1, n + 1)]


def ogee(p, q, n=10):
    t = np.linspace(0, 1, n + 1)
    s = t * t * (3 - 2 * t)
    return [(p[0] + (q[0] - p[0]) * a, p[1] + (q[1] - p[1]) * b) for a, b in zip(s, t)]


def fewer(pts, tol):
    """a line of points with only those that matter (Douglas-Peucker)"""
    pts = np.asarray(pts, float)
    if len(pts) < 3:
        return pts
    a, b = pts[0], pts[-1]
    d = b - a
    n = np.linalg.norm(d)
    off = np.abs(d[0] * (pts[:, 1] - a[1]) - d[1] * (pts[:, 0] - a[0])) / n if n > 1e-9 else np.linalg.norm(pts - a, axis=1)
    i = int(off.argmax())
    if off[i] < tol:
        return np.array([a, b])
    return np.concatenate([fewer(pts[: i + 1], tol)[:-1], fewer(pts[i:], tol)])


def _line(profile, loop):
    p = [profile[0]]
    for q in profile[1:]:
        if math.dist(q, p[-1]) > 1e-4:
            p.append(q)
    p = np.array(p, float)
    if loop and math.dist(p[0], p[-1]) < 1e-4:
        p = p[:-1]
    tol = fine(0.0035, 0.03)
    if loop:
        k = len(p) // 2
        return np.concatenate([fewer(p[: k + 1], tol)[:-1], fewer(np.concatenate([p[k:], p[:1]]), tol)[:-1]])
    return fewer(p, tol)


def _bent(d, crease, loop):
    """a normal at both ends of every piece of a line: d (n, 2) its pieces' normals"""
    n = len(d)
    a, b = d.copy(), d.copy()
    for i in range(n):
        j = (i + 1) % n
        if j == 0 and not loop:
            continue
        if d[i] @ d[j] > math.cos(math.radians(crease)):
            m = d[i] + d[j]
            b[i] = a[j] = m / np.linalg.norm(m)
    return a, b


def run(profile, x0, x1, tile, loop=False, crease=40, steps=1, bend=None):
    """a moulding: its profile (z, y) from below upwards, drawn along x; loop: the profile is closed and runs the same way round (up on the side toward the
    viewer). steps, bend: cut across into so many pieces and every point moved by bend(points)"""
    p = _line(profile, loop)
    q = np.concatenate([p, p[:1]]) if loop else p
    d = np.diff(q, axis=0)
    n = np.linalg.norm(d, axis=1)
    e = np.stack([d[:, 1], -d[:, 0]], 1) / n[:, None]
    a, b = _bent(e, crease, loop)
    along = np.concatenate([[0], np.cumsum(n)])
    off = _shift(tile, x0, x1, *p[0], *p[-1])
    Q, N, T = [], [], []
    xs = np.linspace(x0, x1, steps + 1)
    for u, v in zip(xs, xs[1:]):
        for i in range(len(d)):
            (z0, y0), (z1, y1) = q[i], q[i + 1]
            Q.append([(u, y0, z0), (v, y0, z0), (v, y1, z1), (u, y1, z1)])
            N.append([(0, a[i][1], a[i][0])] * 2 + [(0, b[i][1], b[i][0])] * 2)
            T.append([(u, along[i]), (v, along[i]), (v, along[i + 1]), (u, along[i + 1])])
    s = quads(np.array(Q), np.array(N), (np.array(T) + off) / METRES[tile])
    return [(tile, facing(s.moved(bend)) if bend else s)]


def caps(profile, x, tile, toward):
    """the end of a closed moulding"""
    p = _line(profile, True)
    t = np.array(tessellate_polygon([[Vector((z, y, 0)) for z, y in p]]))
    P = np.stack([np.full(len(p), x), p[:, 1], p[:, 0]], 1)[t]
    return [(tile, _soup(P, np.broadcast_to(np.float32([toward, 0, 0]), P.shape), p[t] / METRES[tile]))]


# ---------------------------------------------------------------- boards cut to an outline


def arch(half, foot, spring, n=None):
    """the outline (x, y) of an opening with a round head, anticlockwise from its left foot"""
    n = n or fine(24, 10)
    return [(-half, foot), (half, foot)] + [(half * math.cos(a), spring + half * math.sin(a)) for a in np.linspace(0, math.pi, n + 1)]


def _ring(pts):
    p = [pts[0]]
    for q in pts[1:]:
        if math.dist(p[-1], q) > 1e-4:
            p.append(q)
    if math.dist(p[0], p[-1]) < 1e-4:
        p.pop()
    p = np.array(p, float)
    area = 0.5 * np.sum(p[:, 0] * np.roll(p[:, 1], -1) - np.roll(p[:, 0], -1) * p[:, 1])
    return p if area > 0 else p[::-1]


def _inward(p, d):
    """a ring (anticlockwise) with every edge moved inward by its own d"""
    e = np.roll(p, -1, 0) - p
    n = np.stack([-e[:, 1], e[:, 0]], 1) / np.linalg.norm(e, axis=1)[:, None]
    m, c = np.roll(n, 1, 0), np.roll(d, 1)  # the edge before
    k = m[:, 0] * n[:, 1] - m[:, 1] * n[:, 0]
    level = np.abs(k) < 0.02  # the two edges lie in one line
    k = np.where(level, 1, k)
    cross = np.stack([c * n[:, 1] - d * m[:, 1], d * m[:, 0] - c * n[:, 0]], 1) / k[:, None]
    return p + np.where(level[:, None], n * np.maximum(c, d)[:, None], cross)


def flat(outline, holes, z, deep, tile, bevel=0.03, at=(0, 0), upright=False, back=False, bare=None):
    """a board cut to an outline (x, y) with holes, its front at z, `deep` thick, its edges softened; bare(a, b): which of its edges (from a to b) nobody sees: they
    stay sharp and get no side"""
    b = min(bevel, deep * 0.45) if near() else 0.0
    rings = [_ring(outline)] + [_ring(h)[::-1] for h in holes]  # the wood lies to the left of every ring
    seen = [np.array([not (bare and bare(p, q)) for p, q in zip(r, np.roll(r, -1, 0))]) for r in rings]
    off = _shift(tile, z, deep, *at, *rings[0][0])
    grain = lambda q: ((q[..., ::-1] if upright else q) + off) / METRES[tile]  # noqa: E731
    shift = np.array([at[0], at[1], 0.0])
    front = [_inward(r, b * k) for r, k in zip(rings, seen)]
    flat_ = np.concatenate(front)
    t = np.array(tessellate_polygon([[Vector((x, y, 0)) for x, y in r] for r in front]))
    P = np.concatenate([flat_, np.full((len(flat_), 1), z)], 1)[t]
    out = [_soup(P, np.broadcast_to(np.float32([0, 0, 1]), P.shape), grain(flat_)[t])]
    if back:
        P = P.copy()
        P[..., 2] = z - deep
        out.append(_soup(P, np.broadcast_to(np.float32([0, 0, -1]), P.shape), grain(flat_)[t]))
    for r, f, there in zip(rings, front, seen):
        e = np.roll(r, -1, 0) - r
        L = np.linalg.norm(e, axis=1)
        n = np.stack([e[:, 1], -e[:, 0]], 1) / L[:, None]  # out of the wood
        a0, a1 = _bent(n, 35, True)
        s = np.concatenate([[0], np.cumsum(L)])
        Q, N, T = [], [], []
        for k in np.flatnonzero(there):
            m = (k + 1) % len(r)
            p, q, pf, qf = r[k], r[m], f[k], f[m]
            na, nb = (*a0[k], 0.0), (*a1[k], 0.0)
            Q.append([(*p, z - deep), (*q, z - deep), (*q, z - b), (*p, z - b)])
            N.append([na, nb, nb, na])
            T.append([(s[k], 0), (s[k + 1], 0), (s[k + 1], deep), (s[k], deep)])
            if b:
                Q.append([(*p, z - b), (*q, z - b), (*qf, z), (*pf, z)])
                N.append([(q[0] / 2**0.5, q[1] / 2**0.5, 1 / 2**0.5) for q in (na, nb)] + [(0, 0, 1)] * 2)  # softened as a board's edges are
                T.append([(s[k], deep), (s[k + 1], deep), (s[k + 1], deep + b), (s[k], deep + b)])
        if Q:
            out.append(quads(np.array(Q), np.array(N), (np.array(T) + off) / METRES[tile]))
    s = joined(out)
    return [(tile, S.Soup(s.P + shift.astype(np.float32), s.N, s.UV))]


def band(inner, outer, foot, spring, n=None):
    """the outline of a border `outer - inner` wide round an arched opening, open at its foot"""
    t = np.linspace(0, math.pi, (n or fine(24, 10)) + 1)
    out = [(outer, foot)] + [(outer * math.cos(a), spring + outer * math.sin(a)) for a in t] + [(-outer, foot)]
    return out + [(-inner, foot)] + [(inner * math.cos(a), spring + inner * math.sin(a)) for a in t[::-1]] + [(inner, foot)]


def gateway(x0, x1, foot, top, half, spring, n=None):
    """the outline of a wall from x0 to x1 with an arched opening (round x = 0) that is open at its foot"""
    t = np.linspace(math.pi, 0, (n or fine(24, 10)) + 1)
    return [(x0, foot), (-half, foot)] + [(half * math.cos(a), spring + half * math.sin(a)) for a in t] + [(half, foot), (x1, foot), (x1, top), (x0, top)]


# ---------------------------------------------------------------- round things


def rod(a, b, r, tile, n=None, ends=False):
    """a round bar from a to b; r: its radius, or (at a, at b)"""
    n = n or fine(12, 6)
    a, b = np.asarray(a, float), np.asarray(b, float)
    ra, rb = r if isinstance(r, tuple) else (r, r)
    d = b - a
    h = np.linalg.norm(d)
    d /= h
    u = np.cross(d, (0, 1, 0) if abs(d[1]) < 0.9 else (1, 0, 0))
    u /= np.linalg.norm(u)
    v = np.cross(d, u)
    t = np.linspace(0, 2 * math.pi, n + 1)
    c = np.cos(t)[:, None] * u + np.sin(t)[:, None] * v
    A, B = a + ra * c, b + rb * c
    q = np.stack([A[:-1], A[1:], B[1:], B[:-1]], 1)
    m = np.stack([c[:-1], c[1:], c[1:], c[:-1]], 1)
    s = t * max(ra, rb)
    uv = np.stack([np.stack([np.zeros(n), s[:-1]], 1), np.stack([np.zeros(n), s[1:]], 1), np.stack([np.full(n, h), s[1:]], 1), np.stack([np.full(n, h), s[:-1]], 1)], 1)
    out = [quads(q, m, (uv + _shift(tile, *a, *b)) / METRES[tile])]
    if ends:
        for p, w, k in ((a, A, -d), (b, B, d)):
            P = np.stack([np.broadcast_to(p, (n, 3)), w[:-1], w[1:]], 1)
            out.append(_soup(P, np.broadcast_to(k, P.shape), np.zeros((n, 3, 2))))
    return [(tile, joined(out))]


def tube(line, r, tile, closed=False, n=None, ends=False):
    """a round bar along a line of points; ends: the bar's two ends are shut"""
    n = n or fine(14, 6)
    p = np.asarray(line, float)
    m = len(p)
    d = (np.roll(p, -1, 0) - np.roll(p, 1, 0)) if closed else np.gradient(p, axis=0)
    d /= np.linalg.norm(d, axis=1, keepdims=True)
    u = np.cross(d[0], (0, 1, 0) if abs(d[0][1]) < 0.9 else (1, 0, 0))
    U = []
    for k in d:  # the frame is carried along the line, so that it does not twist
        u = u - k * (u @ k)
        u /= np.linalg.norm(u)
        U.append(u)
    U = np.array(U)
    if closed:  # what is left over at the seam is spread over the whole ring
        last = U[-1] - d[0] * (U[-1] @ d[0])
        last /= np.linalg.norm(last)
        turn = math.atan2(np.cross(last, U[0]) @ d[0], last @ U[0])
        a = turn * np.arange(m) / m
        U = U * np.cos(a)[:, None] + np.cross(d, U) * np.sin(a)[:, None]
    V = np.cross(d, U)
    t = np.linspace(0, 2 * math.pi, n + 1)
    C = np.cos(t)[None, :, None] * U[:, None] + np.sin(t)[None, :, None] * V[:, None]
    P = p[:, None] + r * C
    i = np.arange(m if closed else m - 1)
    j = (i + 1) % m
    L = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(np.concatenate([p, p[:1]]), axis=0), axis=1))])
    grid = lambda A: np.stack([A[i][:, :-1], A[i][:, 1:], A[j][:, 1:], A[j][:, :-1]], 2).reshape(-1, 4, 3)  # noqa: E731
    s = t * r
    uv = np.stack(
        [
            np.stack([np.repeat(L[i][:, None], n, 1), np.repeat(s[None, :-1], len(i), 0)], -1),
            np.stack([np.repeat(L[i][:, None], n, 1), np.repeat(s[None, 1:], len(i), 0)], -1),
            np.stack([np.repeat(L[i + 1][:, None], n, 1), np.repeat(s[None, 1:], len(i), 0)], -1),
            np.stack([np.repeat(L[i + 1][:, None], n, 1), np.repeat(s[None, :-1], len(i), 0)], -1),
        ],
        2,
    ).reshape(-1, 4, 2)
    out = [quads(grid(P), grid(C), uv / METRES[tile])]
    if ends and not closed:
        for k, way in ((0, -1.0), (-1, 1.0)):
            q = np.stack([np.broadcast_to(p[k], (n, 3)), P[k][:-1], P[k][1:]], 1)
            out.append(_soup(q, np.broadcast_to(way * d[k], q.shape), np.zeros((n, 3, 2))))
    return [(tile, joined(out))]


def turned(profile, tile, at=(0, 0, 0), n=None, round_=True, crease=50):
    """a turned shape: (radius, height) from below upwards; round_: drawn as a soft line through the points"""
    from scipy.interpolate import PchipInterpolator

    n = n or fine(24, 10)
    q = np.array(profile, float)
    if round_:
        d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]
        s = np.linspace(0, d[-1], 12 * len(q))
        q = np.stack([PchipInterpolator(d, q[:, 0])(s), PchipInterpolator(d, q[:, 1])(s)], 1)
    size = np.ptp(q, axis=0).max()
    q = fewer(q, fine(0.0025, 0.02) * max(size, 0.4))
    d = np.diff(q, axis=0)
    L = np.linalg.norm(d, axis=1)
    e = np.stack([d[:, 1], -d[:, 0]], 1) / L[:, None]
    a0, a1 = _bent(e, crease, False)
    s = np.concatenate([[0], np.cumsum(L)])
    t = np.linspace(0, 2 * math.pi, n + 1)
    c = np.stack([np.sin(t), np.zeros(n + 1), np.cos(t)], 1)
    up, wide = np.array([0, 1.0, 0]), 2 * math.pi * float(np.median(q[:, 0]))
    Q, N, T = [], [], []
    for i in range(len(d)):
        (r0, y0), (r1, y1) = q[i], q[i + 1]
        A, B = c * r0 + up * y0, c * r1 + up * y1
        Q.append(np.stack([A[:-1], A[1:], B[1:], B[:-1]], 1))
        na, nb = c * a0[i][0] + up * a0[i][1], c * a1[i][0] + up * a1[i][1]
        N.append(np.stack([na[:-1], na[1:], nb[1:], nb[:-1]], 1))
        u = t / (2 * math.pi) * wide
        T.append(np.stack([np.stack([np.full(n, s[i]), u[:-1]], 1), np.stack([np.full(n, s[i]), u[1:]], 1), np.stack([np.full(n, s[i + 1]), u[1:]], 1), np.stack([np.full(n, s[i + 1]), u[:-1]], 1)], 1))
    o = quads(np.concatenate(Q), np.concatenate(N), (np.concatenate(T) + _shift(tile, *at)) / METRES[tile])
    return [(tile, S.Soup(o.P + np.asarray(at, np.float32), o.N, o.UV))]


def ball(r, at, tile, n=None):
    n = n or fine(16, 8)
    return turned([(max(r * math.sin(a), 0), -r * math.cos(a)) for a in np.linspace(0, math.pi, n // 2 + 1)], tile, at, n, False, 80)


# ---------------------------------------------------------------- moving parts about


def moved(s, at=(0, 0, 0), size=1.0, flip=False, turn=0.0):
    """flipped left for right, scaled, turned about y (degrees; its front toward +x at 90), moved"""
    if flip:
        s = s.mirrored()
    size = np.broadcast_to(np.asarray(size, float), 3)
    if np.any(size != 1.0):
        n = s.N / size
        n = n / np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-9)
        s = S.Soup((s.P * size).astype(np.float32), n.astype(np.float32), s.UV)
        if size.prod() < 0:
            s = S.Soup(s.P[:, ::-1], s.N[:, ::-1], s.UV[:, ::-1])
    if turn:
        r = S.turn(turn).astype(np.float32)
        s = S.Soup(s.P @ r.T, s.N @ r.T, s.UV)
    return S.Soup(s.P + np.asarray(at, np.float32), s.N, s.UV)


def put(parts, at=(0, 0, 0), size=1.0, flip=False, turn=0.0):
    return [(m, moved(s, at, size, flip, turn)) for m, s in parts]


def spun(parts, m, at=(0, 0, 0)):
    """parts turned by a rotation matrix and moved"""
    m = np.asarray(m, np.float32)
    return [(k, S.Soup(s.P @ m.T + np.asarray(at, np.float32), s.N @ m.T, s.UV)) for k, s in parts]


def about(axis, degrees):
    a = np.radians(degrees)
    c, s = np.cos(a), np.sin(a)
    return {"x": np.array([[1, 0, 0], [0, c, -s], [0, s, c]]), "y": np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]]), "z": np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])}[axis]

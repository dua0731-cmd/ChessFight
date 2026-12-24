"""The plain surfaces that no generated piece covers: the walls between the pieces, the coves, floor and ceiling. Each is only as big as the grey box says and
carries a repeating picture made from a painted sheet (tiles.py), laid on in metres; whatever has a shape of its own is a generated piece.

Every function gives a soup in a wall's own frame (x to the viewer's right, y up, z out of the wall) or where it is asked to stand, faces toward the viewer.
"""

import numpy as np

import where  # noqa: F401  (finds soup.py)

import soup as S

METRES = dict(mahogany=3.2, velvet=1.6, satin=2.4, plaster=4.0, niche=4.0, marble=8.0, marble_cream=4.0, sky=1.0, dress=1.0)  # what one tile covers (tiles.py)


def grid(P, UV, normals=None):
    """a net of points P (rows, columns, 3) with UV (rows, columns, 2) -> its soup; it faces the way columns x rows points"""
    P, UV = np.asarray(P, float), np.asarray(UV, float)
    m, n = P.shape[:2]
    if normals is None:
        a = np.gradient(P, axis=1)
        b = np.gradient(P, axis=0)
        normals = np.cross(a, b)
        normals /= np.maximum(np.linalg.norm(normals, axis=2, keepdims=True), 1e-12)
    i = (np.arange(m - 1)[:, None] * n + np.arange(n - 1)).ravel()
    t = np.concatenate([np.stack([i, i + 1, i + n + 1], 1), np.stack([i, i + n + 1, i + n], 1)])
    pick = lambda a, w: a.reshape(-1, w)[t].astype(np.float32)  # noqa: E731
    return S.Soup(pick(P, 3), pick(np.broadcast_to(normals, P.shape), 3), pick(UV, 2))


def rect(corner, u, v, tile, turn=False, at=(0.0, 0.0)):
    """a rectangle from a corner along u and v (metres), facing u x v. turn: the grain (which runs along the picture's u) goes along v; at: metres by which
    the picture is moved"""
    corner, u, v = (np.asarray(a, float) for a in (corner, u, v))
    w, h = np.linalg.norm(u), np.linalg.norm(v)
    P = np.stack([np.stack([corner, corner + u]), np.stack([corner + v, corner + u + v])])
    s, t = np.meshgrid([at[0], at[0] + w], [at[1], at[1] + h])
    UV = np.stack([t, s] if turn else [s, t], -1) / METRES[tile]
    n = np.cross(u, v)
    return grid(P, UV, np.broadcast_to(n / np.linalg.norm(n), P.shape))


def wall(x0, x1, y0, y1, z, tile, turn=False, at=None):
    """upright, facing the viewer; the picture hangs on x and y, so that neighbours run on"""
    return rect((x0, y0, z), (x1 - x0, 0, 0), (0, y1 - y0, 0), tile, turn, (x0, y0) if at is None else at)


def side(x, z0, z1, y0, y1, tile, toward, turn=False):
    """upright, across the wall, facing toward +x (1) or -x (-1)"""
    if toward > 0:
        return rect((x, y0, z1), (0, 0, z0 - z1), (0, y1 - y0, 0), tile, turn, (z0, y0))
    return rect((x, y0, z0), (0, 0, z1 - z0), (0, y1 - y0, 0), tile, turn, (z0, y0))


def level(x0, x1, z0, z1, y, tile, up=True, turn=False):
    """flat on the ground (up) or a ceiling"""
    if up:
        return rect((x0, y, z1), (x1 - x0, 0, 0), (0, 0, z0 - z1), tile, turn, (x0, z0))
    return rect((x0, y, z0), (x1 - x0, 0, 0), (0, 0, z1 - z0), tile, turn, (x0, z0))


def arch_points(half, y0, spring, n):
    """the outline of an arched opening from its lower right corner over its crown to its lower left one: (points (n + 3, 2))"""
    a = np.linspace(0, np.pi, n + 1)
    return np.concatenate([[[half, y0]], np.stack([half * np.cos(a), spring + half * np.sin(a)], 1), [[-half, y0]]])


def arched_wall(x0, x1, y0, y1, half, sill, spring, z, tile, n=16):
    """a wall with an arched opening round x = 0 from the height sill up; its crown is a half circle on spring"""
    out = [wall(x0, -half, y0, y1, z, tile), wall(half, x1, y0, y1, z, tile)]
    if sill > y0:
        out.append(wall(-half, half, y0, sill, z, tile))
    a = np.linspace(np.pi, 0, n + 1)
    x, y = half * np.cos(a), spring + half * np.sin(a)
    P = np.stack([np.stack([x, y, np.full(n + 1, z)], 1), np.stack([x, np.full(n + 1, y1), np.full(n + 1, z)], 1)])
    out.append(grid(P, P[..., :2] / METRES[tile], np.broadcast_to([0.0, 0, 1], P.shape)))
    return joined(out)


def reveal(half, sill, spring, z0, z1, tile, n=16, floor=True):
    """the thickness of the wall in an arched opening, from z0 (behind) to z1 (the wall's face), seen from inside the opening"""
    o = arch_points(half, sill, spring, n)
    run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(o, axis=0), axis=1))])
    P = np.stack([np.concatenate([o, np.full((len(o), 1), z)], 1) for z in (z0, z1)])
    UV = np.stack([np.stack([np.full(len(o), z), run], 1) for z in (z0, z1)]) / METRES[tile]
    mid = np.concatenate([np.zeros((len(o), 1)), np.minimum(o[:, 1:], spring)], 1) - o
    mid[0], mid[-1] = (-1, 0), (1, 0)
    mid /= np.linalg.norm(mid, axis=1, keepdims=True)
    N = np.broadcast_to(np.concatenate([mid, np.zeros((len(o), 1))], 1), P.shape)
    s = grid(P, UV, N)
    s = facing(s)
    return joined([s, level(-half, half, z0, z1, sill, tile)]) if floor else s


def arched_panel(half, y0, spring, z, uv, n=16):
    """what fills an arched opening at the depth z (a sky, a dark back): one fan of triangles; uv: a function of (x, y)"""
    o = arch_points(half, y0, spring, n)
    c = np.array([0, (y0 + spring) / 2])
    tri = np.stack([np.broadcast_to(c, (len(o) - 1, 2)), o[:-1], o[1:]], 1)
    tri = np.concatenate([tri, np.array([[c, o[-1], o[0]]])])
    P = np.concatenate([tri, np.full((*tri.shape[:2], 1), z)], 2)
    return facing(S.Soup(P.astype(np.float32), np.broadcast_to(np.float32([0, 0, 1]), P.shape).copy(), uv(tri[..., 0], tri[..., 1]).astype(np.float32)))


def disc(r, z, uv, n=24):
    a = np.linspace(0, 2 * np.pi, n + 1)
    o = np.stack([r * np.cos(a), r * np.sin(a)], 1)
    tri = np.stack([np.zeros((n, 2)), o[:-1], o[1:]], 1)
    P = np.concatenate([tri, np.full((n, 3, 1), z)], 2)
    return S.Soup(P.astype(np.float32), np.broadcast_to(np.float32([0, 0, 1]), P.shape).copy(), uv(tri[..., 0], tri[..., 1]).astype(np.float32))


def cove(x0, x1, foot, out, radius, tile, n=8, a0=0.0, a1=90.0):
    """a quarter round over a wall: from the height foot, `out` metres before the wall, up to the ceiling; seen from below"""
    a = np.radians(np.linspace(a0, a1, n + 1))
    y, z = foot + radius * np.sin(a), out + radius * (1 - np.cos(a))
    P = np.stack([np.stack([np.full(n + 1, x), y, z], 1) for x in (x0, x1)], 1)
    run = radius * a
    UV = np.stack([np.stack([np.full(n + 1, x), run], 1) for x in (x0, x1)], 1) / METRES[tile]
    N = np.stack([np.zeros(n + 1), -np.sin(a), np.cos(a)], 1)
    return facing(grid(P, UV, np.broadcast_to(N[:, None], P.shape)))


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

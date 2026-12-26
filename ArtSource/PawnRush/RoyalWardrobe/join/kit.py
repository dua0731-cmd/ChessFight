"""The generated pieces made ready for joining, one by one: cut to what can be seen, brought to their size in the game, and made light (light.py: fewer triangles, the
generated colour, shape and polish baked into pictures). Every piece gets two copies, a near and a far one, each with pictures of its own, so that a far copy
keeps its buttons and trims without the triangles for them.

    python kit.py [pieces]      the ones that changed (or are missing), a few at a time; <work>/game/kit/<piece>.npz

Frame of a piece: x to the viewer's right, y up, z toward the viewer, metres of the game. Where its zero lies is said at each maker below.
"""

import hashlib
import inspect
import os
import subprocess
import sys
import warnings

import numpy as np
import stuff as T
import tone as C
import where
from PIL import Image
from scipy.ndimage import binary_closing, binary_dilation, distance_transform_edt, gaussian_filter, map_coordinates
from where import GLB, out

import soup as S

MAKERS, SPEC = {}, {}
AT_ONCE = int(os.environ.get("RW_AT_ONCE", "2"))


class Part:
    """near, far: soups; near_base, near_normal, near_how and far_base, far_how: their pictures (colour; shape; metal, roughness)"""

    def __init__(self, z):
        soup = lambda k: S.Soup(z[k + "_P"], z[k + "_N"], z[k + "_UV"])  # noqa: E731
        self.near, self.far = soup("near"), soup("far")
        self.near_base, self.near_normal, self.near_how, self.far_base, self.far_how = (z[k] for k in ("near_base", "near_normal", "near_how", "far_base", "far_how"))


def piece(near, far, px=1024, far_px=256, source=None, **more):
    """registers a maker: near, far: triangles; px, far_px: how wide its colour pictures are; source: the generated piece it takes (its own name otherwise);
    coloured=True: the maker is given every triangle's colour, too; sheet: metres of the net that is laid over it from the front (sheet() below); skin: metres of the grain of its clean skin (closed_skin() below),
    front=True: only what is seen of that from the front; calm: over how many points of its relief picture that is smoothed (calmed() below); lacquer: over how many metres
    its lacquered body is evened out (lacquered() below); soft: metres over which hanging cloth is smoothed, its net and its outline (smoothed_cloth() below): its relief is then that net's own; clear=True: no
    spot shines half as wood and half as velvet, which breaks the highlight on a rail into blotches: it is wood; finer=(middle, half sizes, times): what lies in that
    ellipsoid gets a picture that many times as fine as the rest (light.enlarged)"""

    def take(f):
        MAKERS[f.__name__] = f
        SPEC[f.__name__] = dict(near=near, far=far, px=px, far_px=far_px, source=source or f.__name__, **more)
        return f

    return take


# ---------------------------------------------------------------- small tools for soups


def shift(s, d):
    return S.Soup(s.P + np.asarray(d, np.float32), s.N, s.UV)


def scaled(s, f):
    f = np.broadcast_to(np.asarray(f, float), 3)
    n = s.N / f
    n /= np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-9)
    s = S.Soup((s.P * f).astype(np.float32), n.astype(np.float32), s.UV)
    return s if f.prod() > 0 else S.Soup(s.P[:, ::-1], s.N[:, ::-1], s.UV[:, ::-1])


def size(s):
    lo, hi = s.box()
    return hi - lo


def fit(s, wide=None, tall=None, deep=None):
    """to these metres, about the middle of its foot; what is not given keeps the piece's own proportion to the first one that is"""
    w = size(s)
    k = next(t / v for t, v in ((tall, w[1]), (wide, w[0]), (deep, w[2])) if t)
    return scaled(s, [wide / w[0] if wide else k, tall / w[1] if tall else k, deep / w[2] if deep else k])


def spread(s, axis, before, after):
    """moved along one axis by a line through the points before -> after: only the plain stretches between them grow or shrink"""
    v = s.P[..., axis]
    P, N = s.P.copy(), s.N.copy()
    P[..., axis] = np.interp(v, before, after) + np.where(v < before[0], v - before[0], 0) + np.where(v > before[-1], v - before[-1], 0)
    a, b = np.asarray(before, float), np.asarray(after, float)
    i = np.clip(np.searchsorted(a, v, "right") - 1, 0, len(a) - 2)
    k = ((b[1:] - b[:-1]) / (a[1:] - a[:-1]))[i]
    N[..., axis] = N[..., axis] / np.where((v < a[0]) | (v > a[-1]), 1, np.maximum(k, 1e-3))
    N /= np.maximum(np.linalg.norm(N, axis=2, keepdims=True), 1e-9)
    return S.Soup(P, N.astype(np.float32), s.UV)


def stretched(s, tall, wide, lo, hi):
    """`wide` metres wide, `tall` high; only the plain stretch between lo and hi (shares of its height) grows"""
    s = fit(s, wide=wide)
    h = size(s)[1]
    return spread(s, 1, [0, lo * h, hi * h, h], [0, lo * h, hi * h + tall - h, tall])


# ---------------------------------------------------------------- the walls


@piece(420, 60, 1024, 128)
def door(s):
    """a cupboard door, 1.93 x 3.72 m; its zero: the foot's middle, its front .15 before it; without its back"""
    return fit(s, wide=1.93, tall=3.72, deep=0.30).cut(2, -0.10, 1)


@piece(1500, 300, 1024, 256)
def pillar(s):
    """the lower storey's turned pillar, 1.5 m wide and 14.95 high, its front half; its zero: the foot's middle, on its axis"""
    return stretched(s, 14.95, 1.5, 0.27, 0.68).cut(2, -0.12, 1)


@piece(1400, 300, 1024, 256, source="pillar")
def column(s):
    """the same pillar all round, 1.5 m wide and 6 m high: for what stands free (only its plain stretch is made longer or shorter: column_to)"""
    return stretched(s, 6.0, 1.5, 0.27, 0.68)


@piece(760, 150, 512, 128)
def newel(s):
    """the post of the balcony's balustrade with its gold ball, 2.75 m high"""
    return fit(s, tall=2.75)


@piece(280, 100, 256, 128)
def baluster(s):
    """1.40 m high"""
    return fit(s, tall=1.40)


@piece(1100, 260, 512, 128, skin=0.012)
def linen(s):
    """a stack of folded linen, 1.75 m wide and 1.0 high"""
    return fit(s, wide=1.75, tall=1.0)


@piece(800, 160, 512, 128)
def boxes(s):
    """three hat boxes on each other, 1.75 m high"""
    return fit(s, tall=1.75)


@piece(9000, 900, 2048, 256, sheet=0.025, soft=0.045)
def curtains(s):
    """drawn and tied claret curtains for an arch, 5.2 m wide and 7.0 high; without their backs"""
    return fit(s, wide=5.2, tall=7.0, deep=1.0)


@piece(5000, 500, 1024, 128, sheet=0.025, soft=0.045)
def drape(s):
    """the cream curtain in an alcove (3.4 m wide, 4.4 high), drawn to the left and tied there"""
    return fit(s, wide=3.5, tall=4.4, deep=0.6).cut(0, 0.02, -1)


@piece(700, 120, 512, 128)
def round_window(s):
    """a bull's eye in its cream frame, 2.5 m wide; its zero: its middle, its front looks out along z"""
    s = fit(s, wide=2.5, tall=2.5, deep=0.42)
    return shift(s, (0, -1.25, 0)).cut(2, -0.08, 1)


def about(s, deg):
    """what lies at this angle (seen from above, from x toward z) comes to the x axis"""
    c, n = np.cos(np.radians(deg)), np.sin(np.radians(deg))
    m = np.float32([[c, 0, n], [0, 1, 0], [-n, 0, c]])
    return S.Soup(s.P @ m.T, s.N @ m.T, s.UV)


def on_axis(s, lo, hi):
    """a turned thing with its axis at zero: the axis is the middle of its round part between two heights"""
    q = s.cut(1, lo, 1).cut(1, hi, -1).P.reshape(-1, 3)
    a, b = np.percentile(q, 1, axis=0), np.percentile(q, 99, axis=0)
    return shift(s, (-(a[0] + b[0]) / 2, 0, -(a[2] + b[2]) / 2))


def sheet(s, step, jump=0.4):
    """what one sees of a thing from the front as one clean cloth: a net of `step` metres laid on it along z, cut at its outline. For generated cloth, whose many thin
    layers would lose their folds in the reducing"""
    from mathutils.bvhtree import BVHTree

    tree = BVHTree.FromPolygons(s.P.reshape(-1, 3).tolist(), np.arange(3 * len(s)).reshape(-1, 3).tolist())
    lo, hi = s.box()
    top = float(hi[2]) + 1

    def deep(x, y):
        """the cloth's z there, None beside it"""
        p = tree.ray_cast((x, y, top), (0, 0, -1))[0]
        return None if p is None else p[2]

    X, Y = np.arange(lo[0] - step / 2, hi[0] + step, step), np.arange(lo[1] - step / 2, hi[1] + step, step)
    Z = [[deep(x, y) for x in X] for y in Y]

    def edge(a, b):
        """the outline between a point on the cloth and one beside it"""
        z = a[2]
        for _ in range(6):
            m = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
            w = deep(*m)
            a, b, z = ((*m, w), b, w) if w is not None else (a, m, z)
        return (a[0], a[1], z)

    T_ = []
    for j in range(len(Y) - 1):
        for i in range(len(X) - 1):
            c = [(float(X[u]), float(Y[v]), Z[v][u]) for u, v in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))]
            if all(q[2] is None for q in c):
                continue
            ring = []
            for a, b in zip(c, c[1:] + c[:1]):
                if a[2] is not None:
                    ring.append(a)
                if (a[2] is None) != (b[2] is None):
                    ring.append(edge(a, b) if b[2] is None else edge(b, a))
            T_ += [(ring[0], ring[k], ring[k + 1]) for k in range(1, len(ring) - 1)]
    P = np.array([t for t in T_ if max(q[2] for q in t) - min(q[2] for q in t) < jump], np.float32)
    return S.Soup(P, S.smooth_normals(P, 60), np.zeros((len(P), 3, 2), np.float32))


def smoothed_cloth(s, step, soft):
    """hanging cloth as sheet() sees it, but smooth: no slits where the generated cloth is torn, no steps down the sides of its folds, no frayed outline. step: metres of
    the net; soft: metres over which all that is evened out"""
    from mathutils.bvhtree import BVHTree

    tree = BVHTree.FromPolygons(s.P.reshape(-1, 3).tolist(), np.arange(3 * len(s)).reshape(-1, 3).tolist())
    lo, hi = s.box()
    X, Y = np.arange(lo[0] - 4 * step, hi[0] + 5 * step, step), np.arange(lo[1] - 4 * step, hi[1] + 5 * step, step)
    hit = lambda x, y: tree.ray_cast((x, y, float(hi[2]) + 1), (0, 0, -1))[0]  # noqa: E731
    Z = np.array([[p[2] if (p := hit(float(x), float(y))) is not None else np.nan for x in X] for y in Y])
    on = binary_closing(~np.isnan(Z), iterations=2)
    # what lies much deeper than most of the cloth round it was seen through a tear
    span = 2 * int(round(1.5 * soft / step)) + 1
    round_ = np.lib.stride_tricks.sliding_window_view(np.pad(Z, span // 2, constant_values=np.nan), (span, span)).reshape(*Z.shape, -1)
    with np.errstate(all="ignore"), warnings.catch_warnings():
        warnings.simplefilter("ignore")
        most = np.nanpercentile(round_, 65, axis=2)
    Z = np.where(np.isnan(Z) | (Z < most - soft), most, Z)
    near_by = distance_transform_edt(np.isnan(Z), return_distances=False, return_indices=True)
    Z = gaussian_filter(Z[tuple(near_by)], soft / step / 2)
    M = gaussian_filter(on.astype(np.float64), soft / step) - 0.5
    M[Y < lo[1] + 2 * step] = M[np.searchsorted(Y, lo[1] + 2 * step)]  # it ends on the floor in a straight line
    T_ = []
    for j, i in zip(*np.nonzero(sliding(M).max((2, 3)) > 0)):
        c = [(float(X[u]), max(float(Y[v]), float(lo[1])), float(Z[v, u]), M[v, u]) for u, v in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))]
        ring = []
        for a, b in zip(c, c[1:] + c[:1]):
            if a[3] > 0:
                ring.append(a[:3])
            if (a[3] > 0) != (b[3] > 0):
                k = a[3] / (a[3] - b[3])
                ring.append(tuple(p + (q - p) * k for p, q in zip(a[:3], b[:3])))
        T_ += [(ring[0], ring[k], ring[k + 1]) for k in range(1, len(ring) - 1)]
    P = np.array(T_, np.float32)
    P = P[np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1) > 1e-9]
    return S.Soup(P, S.smooth_normals(P, 80), np.zeros((len(P), 3, 2), np.float32))


def clean_cords(d, s, how, step, soft):
    """the gold cords round smoothed_cloth(), its two copies in d, with a clean edge: the generated picture (how, of the piece s) frays into the cloth there. What is cord
    is looked up on a net over its front and evened out; a spot on the wrong side of that edge takes the usual colour and polish of the right one"""
    from mathutils.bvhtree import BVHTree

    tree = BVHTree.FromPolygons(s.P.reshape(-1, 3).tolist(), np.arange(3 * len(s)).reshape(-1, 3).tolist())
    lo, hi = s.box()
    X, Y = np.arange(lo[0], hi[0] + step, step), np.arange(lo[1], hi[1] + step, step)
    on, uv = np.zeros((len(Y), len(X)), bool), np.zeros((len(Y), len(X), 2), np.float32)
    for j, y in enumerate(Y):
        for i, x in enumerate(X):
            p, _, k, _ = tree.ray_cast((float(x), float(y), float(hi[2]) + 1), (0, 0, -1))
            if p is not None:
                a, b, c = s.P[k].astype(np.float64)
                w = np.linalg.lstsq(np.stack([b - a, c - a], 1), np.array(p) - a, rcond=None)[0]
                on[j, i], uv[j, i] = True, s.UV[k, 0] + w[0] * (s.UV[k, 1] - s.UV[k, 0]) + w[1] * (s.UV[k, 2] - s.UV[k, 0])
    near_by = distance_transform_edt(~on, return_distances=False, return_indices=True)
    cord = gaussian_filter((T.at(how, uv.reshape(-1, 2)).reshape(*on.shape, -1)[..., 0] > 120).astype(np.float32)[tuple(near_by)], soft / step)
    for k in ("near", "far"):
        base, how_ = d[k + "_base"].copy(), d[k + "_how"].copy()
        soup = S.Soup(d[k + "_P"], d[k + "_N"], d[k + "_UV"])
        metal = np.asarray(Image.fromarray(how_).resize(base.shape[1::-1], Image.NEAREST))[..., 0] > 120
        for pic in (base, how_):
            at = T.where(soup, *pic.shape[:2])
            at = at[tuple(distance_transform_edt(np.isnan(at[..., 0]), return_distances=False, return_indices=True))]
            should = map_coordinates(cord, [(at[..., 1] - Y[0]) / step, (at[..., 0] - X[0]) / step], order=1, mode="nearest") > 0.5
            is_ = metal if pic is base else pic[..., 0] > 120
            usual = {side: np.median(pic[(should == side) & (is_ == side)], axis=0) for side in (True, False)}
            off = {side: np.abs(pic.astype(np.float32) - usual[side]).sum(-1) for side in usual}  # by the picture itself: the two pictures' edges are not the same to a point
            for side in usual:
                pic[(should == side) & (off[side] > off[not side])] = usual[side]
        d[k + "_base"], d[k + "_how"] = base, how_


def sliding(M):
    return np.lib.stride_tricks.sliding_window_view(M, (2, 2))


FRONT = [(np.sin(a) * np.cos(b), np.sin(b), np.cos(a) * np.cos(b)) for a in np.radians((-80, -60, -40, -20, 0, 20, 40, 60, 80)) for b in np.radians((-50, -25, 0, 25, 55))]


def closed_skin(s, grain, ways=None, least=0.07):
    """one clean skin round a thing, whatever its own is like (thin cloth in many layers, shreds inside, holes): what lies `grain` metres from it all round (distance
    field, marching cubes), drawn back onto it. Such a skin can be reduced evenly; the generated ones give way only in their smooth parts, which then shrink to spikes.
    ways: directions (x, y, z) it is looked at from; what hardly any of them sees (linings, hollows: a share below `least`) is left out -> (the skin, the
    same for the far copy: with still less of what lies hidden)"""
    from mathutils.bvhtree import BVHTree
    from scipy.spatial import cKDTree
    from skimage.measure import marching_cubes

    P = s.P.astype(np.float64)
    long = np.linalg.norm(P - np.roll(P, 1, 1), axis=2).max(1)
    dots = []
    for n in range(1, 65):  # points on every triangle, no farther from each other than half the grain
        t = P[(np.ceil(long / (0.5 * grain)).clip(1, 64) == n)]
        if len(t):
            i, j = np.nonzero(np.add.outer(np.arange(n + 1), np.arange(n + 1)) <= n)
            w = np.stack([i, j, n - i - j], 1) / n
            dots.append(np.einsum("wk,tkc->twc", w, t).reshape(-1, 3))
    dots = np.concatenate(dots)
    lo = dots.min(0) - 4 * grain
    cells = np.unique(np.round((dots - lo) / grain).astype(int), axis=0)
    shape = cells.max(0) + 5
    band = np.zeros(shape, bool)
    band[tuple(cells.T)] = True
    from scipy.ndimage import binary_dilation

    band = binary_dilation(band, np.ones((3, 3, 3), bool), iterations=2)
    field = np.full(shape, 3 * grain, np.float32)
    at_ = np.argwhere(band)
    near = cKDTree(dots)
    field[band] = near.query(at_ * grain + lo, distance_upper_bound=3 * grain)[0].clip(0, 3 * grain)
    v, f, _, _ = marching_cubes(field, grain, spacing=(grain,) * 3)
    v = v + lo
    if np.einsum("ij,ij->i", v[f[:, 0]], np.cross(v[f[:, 1]], v[f[:, 2]])).sum() < 0:
        f = f[:, ::-1]
    if len(P) < 200000:
        tree = BVHTree.FromPolygons(P.reshape(-1, 3).tolist(), np.arange(3 * len(P)).reshape(-1, 3).tolist())
        on = np.array([tree.find_nearest(q)[0][:] for q in v.tolist()])
    else:  # a full model: its points lie close enough
        on = dots[near.query(v)[1]]
    v = v + 0.85 * (on - v)
    f = f[np.linalg.norm(np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]]), axis=1) > 1e-10]
    if ways is None:
        i = np.arange(60) + 0.5  # all round
        up, turn = 1 - 2 * i / 60, np.pi * (1 + 5**0.5) * i
        ways = np.stack([np.sqrt(1 - up * up) * np.cos(turn), up, np.sqrt(1 - up * up) * np.sin(turn)], 1)
    ways = np.asarray(ways, float) / np.linalg.norm(ways, axis=1, keepdims=True)
    skin = BVHTree.FromPolygons(v.tolist(), f.tolist())

    def faces():
        g = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
        return v[f].mean(1), g / np.linalg.norm(g, axis=1, keepdims=True).clip(1e-12)

    c, g = faces()
    seen, turned = np.zeros(len(f), np.float32), np.zeros(len(f), np.float32)
    start = c + g * 0.02 * grain
    for w in ways:
        k = np.flatnonzero(g @ w > 0.05)
        turned[k] += 1
        way = w.tolist()
        seen[k] += [skin.ray_cast(q, way)[0] is None for q in start[k].tolist()]
    seen = seen / turned.clip(1)
    # cloth of a single layer: its two sides lie on each other here, and once reduced they would show through each other; the one that is seen less gives way
    n = S.smooth_normals(v[f].astype(np.float32), 180).reshape(-1, 3)
    N, share = np.zeros((len(v), 3)), np.zeros(len(v))
    np.add.at(N, f.ravel(), n)
    N /= np.linalg.norm(N, axis=1, keepdims=True).clip(1e-9)
    many = np.bincount(f.ravel(), minlength=len(v)).clip(1)
    np.add.at(share, f.ravel(), np.repeat(seen, 3))
    share /= many
    give = np.zeros(len(v))
    for k, (q, m) in enumerate(zip((v - N * 0.02 * grain).tolist(), N.tolist())):
        at_, _, face, far = skin.ray_cast(q, [-x for x in m], 1.4 * grain)
        if at_ is not None and g[face] @ N[k] < -0.3 and share[k] < seen[face] - 0.1:
            free = skin.ray_cast((v[k] + N[k] * 0.02 * grain).tolist(), m, 4 * grain)[3]
            give[k] = min(1.4 * grain - far, 0.4 * (free if free is not None else 4 * grain))
    e = np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]])
    for _ in range(3):
        t = np.zeros(len(v))
        np.add.at(t, e[:, 0], give[e[:, 1]])
        give = 0.5 * give + 0.5 * t / np.bincount(e[:, 0], minlength=len(v)).clip(1)
    v = v + N * give[:, None]

    def only(least):
        keep = seen > least
        corner = np.zeros(len(v), bool)  # the edge of what is seen: a triangle all of whose corners belong to seen ones stays, too
        corner[f[keep].ravel()] = True
        P = v[f[keep | corner[f].all(1)]].astype(np.float32)
        return S.Soup(P, S.smooth_normals(P), np.zeros((len(P), 3, 2), np.float32))

    return only(least), only(least + 0.12)


def lid(s, y, n=16):
    """a round lid on what was cut open at the height y, in the colour of its rim"""
    k = np.abs(s.P[..., 1] - y).min(1).argsort()[:200]
    rim = s.P[k].reshape(-1, 3)
    rim = rim[np.abs(rim[:, 1] - y) < 0.02]
    r = np.hypot(rim[:, 0], rim[:, 2]).max()
    t = 2 * np.pi * np.arange(n + 1) / n
    ring = np.stack([r * np.sin(t), np.full(n + 1, y), r * np.cos(t)], 1)
    P = np.stack([np.tile([[0, y, 0]], (n, 1)), ring[:-1], ring[1:]], 1).astype(np.float32)
    return S.Soup(P, np.tile(np.float32([0, 1, 0]), (n, 3, 1)), np.tile(s.UV[k[0]].mean(0), (n, 3, 1)).astype(np.float32))


def heap(parts):
    return S.Soup(*(np.concatenate([getattr(q, k) for q in parts]) for k in ("P", "N", "UV")))


def round_and_round(s, middle, times):
    """a round thing of `times` equal parts out of one good half of a part: from the plane at this angle back to the part's edge; mirrored at that plane, then turned"""
    s = about(s, middle).cut(2, 0.0, -1)
    s = about(about(s, -180.0 / times).cut(2, 0.0, 1), 180.0 / times)
    s = heap([s, scaled(s, [1, 1, -1])])
    return heap([about(s, 360.0 * i / times) for i in range(times)])


@piece(7000, 2000, 1024, 256)
def chandelier(s):
    """4.7 m wide, 5.2 high with its eye; its zero: the eye's top. One of its arms came without a candle and two without their cups: a good sixth goes round"""
    s = on_axis(s, 0.08, 0.16)
    s = s.moved(lambda q: np.stack([q[:, 0], q[:, 1], q[:, 2] - 0.03 * np.clip((q[:, 1] - 0.28) / 0.06, 0, 1)], 1))  # above its bowl the column stood beside its axis
    s = heap([round_and_round(s.cut(1, 0.62, -1), 90.0, 3), s.cut(1, 0.62, 1)])
    k = 2.45 / np.hypot(s.P[..., 0], s.P[..., 2]).max()
    return shift(scaled(s, [k, 5.2, k]), (0, -5.2, 0))


@piece(1500, 320, 512, 128)
def wall_light(s):
    """two candles on gold arms that go left and right from an oval plate, 1.76 m wide; its zero: on the wall, behind the knob. It came with its arms one behind the other, as
    its picture can be read, too: the whole one of them is taken twice, the plate is set flat against the wall"""
    arm = about(shift(s.cut(2, -0.25, 1).cut(1, 0.62, -1), (-0.02, -0.33, 0.17)), 98.7 - 20.0).cut(0, 0.0, 1)
    off = s.P[..., 2] + 0.467 + 0.21 * (s.P[..., 1] - 0.29)  # how far before the plate's back
    plate = s.pick((off < 0.094).all(1) & (s.P[..., 1] < 0.6).all(1))
    plate = heap([half := shift(plate, (0.012, 0, 0)).cut(0, 0.0, -1), half.mirrored()])  # the other arm grew out of its right half
    plate = plate.moved(lambda q: np.stack([q[:, 0], q[:, 1] - 0.29, q[:, 2] + 0.467 + 0.21 * (q[:, 1] - 0.29) - 0.17], 1))
    return shift(scaled(heap([arm, arm.mirrored(), plate]), 1.25), (0, 0, 0.17 * 1.25))


@piece(1300, 240, 512, 128)
def candelabra(s):
    """three candles on a gold foot, 2.4 m high"""
    return fit(s, tall=2.4)


# ---------------------------------------------------------------- clothes: hung on a rail before a niche, seen from the front. Zero: the foot's middle; the rail
# runs TALL metres above it

TALL = 3.88  # from a garment's foot up to the rail it hangs on
HUNG = dict(tall=4.0, wide=1.95, deep=1.15)


def hung(s, tall=4.0, wide=1.95, deep=1.15, rail=TALL):
    """a garment without the last bit that looks at the niche's back; its hook over the rail at the height TALL"""
    s = fit(s, wide=wide, tall=tall, deep=deep)
    return shift(s, (0, rail + 0.12 - tall, 0)).cut(2, -0.40 * deep, 1)


def _garment(name, source, folds=False, **k):
    def f(s):
        return hung(s, **{**HUNG, **k})

    f.__name__, f.__doc__ = name, "%s, hanging: %s" % (source, k)
    MAKERS[name] = f
    SPEC[name] = dict(near=2500, far=560, px=1024, far_px=512, source=source, args=repr(k), skin=0.025, front=True)  # the closets of the terraces hang full of the far copies
    if folds:
        SPEC[name].update(far=640, folds=True)


for _n, _s, _k in (
    ("mantle", "king_robe", dict(wide=2.35, deep=1.25, folds=True)),
    ("robe", "bishop_robe", {}),
    ("uniform", "knight_uniform", {}),
    ("coat", "rook_coat", {}),
    ("gown", "queen_gown", dict(wide=2.25, deep=1.35)),
    ("tabard", "herald", dict(tall=3.3, wide=1.85, deep=0.8)),
    ("robe_plum", "chancellor", {}),
    ("cloak", "hunt", {}),
):
    _garment(_n, _s, **_k)


def _riding(name, source, **k):
    """the same garments on the round rails, whole, in the box one climbs there: 1.6 m wide, 1.0 thick, 3.2 high; zero: the hem's middle, its front to the viewer"""

    def f(s):
        s = fit(s, wide=1.72, deep=1.06, tall=3.55)
        if source == "bishop_robe":  # the cap's tip stands where the others' hooks do
            return s
        x, y = s.P[..., 0].ravel(), s.P[..., 1].ravel()
        neck = next(h for h in np.arange(3.5, 2.5, -0.02) if np.ptp(np.append(x[np.abs(y - h) < 0.03], 0)) > 0.3)
        return s.cut(1, neck, -1)  # without its own small hook: one long hook runs from its hanger up to the rail (hanger)

    f.__name__, f.__doc__ = name, "%s, riding: %s" % (source, k)
    MAKERS[name] = f
    SPEC[name] = dict(near=3600, far=700, px=1024, far_px=512, source=source, args=repr(k), skin=0.025)


for _n, _s, _k in (
    ("ride_mantle", "king_robe", {}),
    ("ride_robe", "bishop_robe", {}),
    ("ride_uniform", "knight_uniform", {}),
    ("ride_coat", "rook_coat", {}),
    ("ride_plum", "chancellor", {}),
    ("ride_tabard", "herald", {}),
    ("ride_gown", "queen_gown", {}),
    ("ride_cloak", "hunt", {}),
):
    _riding(_n, _s, **_k)


# ---------------------------------------------------------------- the terraces


@piece(500, 120, 512, 128)
def ladder(s):
    """2.4 m high, 1.6 wide; its zero: the foot's middle. It came leaning: set upright"""
    q = s.P.reshape(-1, 3)
    k = np.polyfit(q[:, 1], q[:, 2], 1)[0]
    s = S.Soup(s.P - np.float32([0, 0, k]) * s.P[..., 1:2], s.N + np.float32([0, k, 0]) * s.N[..., 2:3], s.UV)
    s.N[:] /= np.linalg.norm(s.N, axis=2, keepdims=True)
    s = fit(s, wide=1.6, tall=2.4, deep=0.12)
    return shift(s, (0, 0, -float(s.box()[0][2] + s.box()[1][2]) / 2))


@piece(500, 90, 512, 128)
def hatch(s):
    """the trapdoor in a closet's ceiling, seen from below: 2.36 m (x) by .84, lying flat, its panelled side down at y -.2, y 0 its top"""
    return lying(s, 2.36, 0.84, 0.2)


@piece(400, 90, 256, 64)
def signal_lamp(s):
    """the gold neck of a closet's hanging lamp; its zero: its top. The ball of light under it is the grey box's own (it is the signal), the shade is a piece of its own"""
    return shift(scaled(s.cut(1, 0.674, 1), 0.70), (0, -0.70, 0))


@piece(700, 320, 256, 64, source="signal_lamp")
def signal_shade(s):
    """that lamp's glass shade without the bulb, as large as the signal's ball is 1 wide; its zero: the ball's middle. The game gives it the signal's colour"""
    s = s.cut(1, 0.668, -1)
    s = s.pick((np.hypot(s.P[..., 0], s.P[..., 2]).mean(1) > 0.25) | (s.P[..., 1].mean(1) > 0.60))
    return scaled(shift(s, (0, -0.20, 0)), 0.70 / 0.4)


@piece(900, 180, 512, 128)
def hatbox_cream(s):
    """.98 m wide, .6 high"""
    return fit(s, wide=0.98, deep=0.98, tall=0.6)


@piece(900, 180, 512, 128)
def hatbox_rose(s):
    """1.0 m wide, .68 high"""
    return fit(s, wide=1.0, deep=1.0, tall=0.68)


@piece(2600, 500, 1024, 256)
def linen_cart(s):
    """1.6 m long, .8 deep, 1.34 high"""
    return fit(s, wide=1.75, deep=0.85, tall=1.4)


# ---------------------------------------------------------------- the lanes of chests


@piece(9000, 1600, 2048, 512, calm=5.0, clear=True)
def chest(s):
    """the southern half of the first chest of the right lane's side, without its floor: x -3.5..7.0 (its box from -3.5 to 3.5 round the lane's middle, the lid leans out over the hinge at 3.5
    toward the wall), y 4.0..15.3 with the rim at 8.4, z 0 (the middle of a chest 17 m long) to 8.5"""
    k = 17.0 / 1.836

    def f(p):
        x = np.interp(p[:, 2], [-0.507, -0.209, 0.507], [7.0, 3.5, -3.5])
        y = np.interp(p[:, 1], [0.0, 0.29, 0.36, 1.0], [4.0, 7.2, 8.4, 15.3])
        return np.stack([x, y, p[:, 0] * k], 1)

    s = without_floor(s.cut(0, 0.0, 1))
    return s.moved(f)


def without_floor(s):
    """the chest without what lies flat between its walls: the floor is the course's own (there are holes in it)"""
    c, g = s.P.mean(1), np.cross(s.P[:, 1] - s.P[:, 0], s.P[:, 2] - s.P[:, 0])
    n = g[:, 1] / np.maximum(np.linalg.norm(g, axis=1), 1e-12)
    m = (n > 0.6) & (c[:, 1] < 0.312) & (c[:, 1] > 0.25) & (np.abs(c[:, 0]) < 0.862) & (c[:, 2] > -0.175) & (c[:, 2] < 0.455)
    return S.Soup(s.P[~m], s.N[~m], s.UV[~m])


@piece(5200, 600, 1024, 128, finer=((0, 0.74, 0), (0.46, 0.53, 1), 1.8))
def tiara(s):
    """4 m wide, 2.25 high; its zero: the foot's middle"""
    return tiara_size(s)


def tiara_size(s):
    """as in the concept art: 4 m wide and 2.2 m tall, only a little thicker than what stops a pawn (.35 m); the kit made its five pearls and its ruby a little too big, the pearls stay round"""
    k = 4.0 / np.ptp(s.P[..., 0])
    up, deep, small, stone = 0.96 * k, 0.50 / np.ptp(s.P[..., 2]), 0.86 * k, 0.84
    Q, N = s.P.astype(float), s.N.astype(float)
    foot, half = 0.155, (0.168, 0.206)  # the ruby in its setting: smaller toward the point where it stands on the foot, the plate around it follows less and less
    d = np.hypot(Q[..., 0] / half[0], (Q[..., 1] - foot - half[1]) / half[1])
    w = np.clip((1.45 - d) / 0.40, 0, 1) * (Q[..., 1] > foot)
    less = 1 - (1 - stone) * w
    out = np.stack([Q[..., 0] * less * k, (foot + (Q[..., 1] - foot) * less) * up, Q[..., 2] * deep], -1)
    N /= (k, up, deep)
    for r, x, y, z in T.PEARLS:
        v = Q - (x, y, z)
        m = np.linalg.norm(v, axis=-1) < 1.04 * r
        out[m] = np.array((x * k, (y - r) * up + r * small, 0)) + v[m] * small
        N[m] = v[m]
    return S.Soup(out.astype(np.float32), (N / np.maximum(np.linalg.norm(N, axis=2, keepdims=True), 1e-9)).astype(np.float32), s.UV)


@piece(900, 180, 512, 128)
def ring(s):
    """2.5 m wide, .42 deep; its zero: its middle"""
    return middle(fit(s, wide=2.5, tall=2.5, deep=0.42))


@piece(3600, 420, 1024, 256)
def pearl_wall(s):
    """the velvet board with its strings of pearls, 3.2 m wide, 2.3 high, .5 deep"""
    return fit(s, wide=3.2, tall=2.3, deep=0.5)


@piece(1100, 200, 512, 128)
def hatbox_post(s):
    """the hat boxes one jumps on: the lid 1.6 m wide, 1.02 high"""
    return fit(s, wide=1.6, deep=1.6, tall=1.02)


@piece(5000, 1700, 1024, 512, skin=0.04)
def scepter(s):
    """lies along z, its orb (2 m) to the north (- z), the rod 1.5 m thick to z = 11.6; its zero: the middle of the orb. It came with a thinner rod, a little below the orb's
    middle; pawns walk on it while it rolls, so its rings and the orb's studs stand out by no more than a hand"""

    def f(q):
        rod = np.clip((q[:, 2] + 1.24) / 0.16, 0, 1)
        x, y = q[:, 0], q[:, 1] - (0.43 + (0.295 - 0.43) * rod)
        r = np.maximum(np.hypot(x, y), 1e-6)
        z = np.interp(q[:, 2], [-1.953, -1.52, -1.09, 1.953], [-1.0, 0.0, 1.0, 11.6])
        a = 2.33 * r
        far = np.hypot(a, z)
        a = a * np.where(far > 1, (1 + 0.35 * (far - 1)) / far, 1)  # the orb
        a = a * (1 - rod) + np.interp(r, [0, 0.13, 0.15, 0.25, 0.5], [0, 0.70, 0.73, 0.85, 1.0]) * rod
        return np.stack([x / r * a, y / r * a, z], 1)

    return s.moved(f)


@piece(1700, 480, 512, 256, skin=0.03)
def staff(s):
    """along z, its jewelled orb to the north, 5.75 m long; its zero: the hub it turns on, in the shaft's axis. The orb came sitting on the shaft: it is let down onto the axis"""
    return s.moved(lambda q: np.stack([q[:, 0], q[:, 1] - 0.22 - 0.296 * np.clip((-1.0 - q[:, 2]) / 0.25, 0, 1), q[:, 2] - 0.05], 1) * 1.307)


@piece(1200, 220, 512, 128)
def staff_pivot(s):
    """the post under the staff, with its gold collar and red ball, .85 m wide, 3.58 high"""
    return fit(s, wide=0.85, deep=0.85, tall=3.58)


@piece(10000, 10000, 1024, 512, coloured=True)  # one in the whole course: its far copy only has a smaller picture
def crown(s, colour):
    """6.4 m wide, its band 5.95; its zero: the middle of its foot. Whoever it falls round stands inside and must be seen, so it is the open crown of the concept art:
    without the velvet that filled it, and with an inner side. One of its eight arches with the lilies beside it goes round (a few of the others came out torn)"""
    r, y = np.hypot(s.P[..., 0], s.P[..., 2]).mean(1), s.P[..., 1].mean(1)
    red, green, blue = colour.astype(float).T
    i, j = (y * 50).astype(int), (r * 50).astype(int)
    far = np.array([np.percentile(r[i == k], 99) if (i == k).any() else 0 for k in range(i.max() + 1)])[i]
    top = np.array([np.percentile(y[j == k], 99) if (j == k).any() else 0 for k in range(j.max() + 1)])[j]
    velvet = (red > 1.9 * green) & (blue > 0.8 * green) & (r < far - 0.05) & (y < np.minimum(top, 0.72) - 0.05)  # not what is set into the gold's own skin
    under = (s.P[..., 1].max(1) < 0.02) & (r < 0.40)
    s = s.pick(~(velvet | under))
    s = heap([round_and_round(s.cut(1, 0.70, -1), 135.0, 8), s.cut(1, 0.70, 1)])
    low = s.cut(1, 0.735, -1)
    out = np.cross(low.P[:, 1] - low.P[:, 0], low.P[:, 2] - low.P[:, 0]) * low.P.mean(1)
    low = low.pick(out[:, 0] + out[:, 2] > 0)  # only what looks out: what looks in is there already
    inner = low.moved(lambda q: np.stack([q[:, 0] * 0.95, q[:, 1], q[:, 2] * 0.95], 1))
    s = heap([s, S.Soup(inner.P[:, ::-1], -inner.N[:, ::-1], inner.UV[:, ::-1])])
    return scaled(s, 6.4)


@piece(900, 180, 256, 64)
def earring(s):
    """a pearl of 1 m with its gold cap, on which the chain ends at y 1.1; its zero: the pearl's middle"""
    r = float(np.ptp(s.P[..., 0])) / 2
    return scaled(shift(s.cut(1, 0.695, -1), (0, -r, 0)), 0.5 / r)


@piece(1500, 260, 512, 128)
def earring_post(s):
    """the post of the earrings, 5 m high, .7 thick, over it the gold neck to 5.57, on which the signal's ball stands; without its arms (they turn: course.py)"""
    r = np.hypot(s.P[..., 0], s.P[..., 2]).max(1)
    s = s.pick((r < 0.092) | (s.P[..., 1].mean(1) < 0.45)).cut(1, 0.824, -1)

    def f(p):
        r = np.maximum(np.hypot(p[:, 0], p[:, 2]), 1e-6)
        k = np.interp(r, [0, 0.05, 0.076, 0.145], [0, 0.27, 0.38, 0.47]) / r  # what stands wider than the post that stops a pawn stands in its way
        return np.stack([p[:, 0] * k, p[:, 1] * 5.0 / 0.74, p[:, 2] * k], 1)

    return s.moved(f)


@piece(1500, 240, 1024, 128)
def trunk_wall(s):
    """a long wall of the trunk, 12.5 m (x) by 2.2, .4 deep; its zero: the foot's middle"""
    return fit(s, wide=12.5, tall=2.2, deep=0.4)


@piece(900, 160, 512, 128)
def trunk_door(s):
    """the board that shuts the trunk's doorway, 2.94 m wide, 2.2 high, .2 deep"""
    return fit(s, wide=2.94, tall=2.2, deep=0.2)


# ---------------------------------------------------------------- the shears, the table


@piece(700, 140, 512, 128)
def shears_blade(s):
    """lies flat under y = 0 along z, its tip to the north (z -7.6), its root under the boss (z -2.3), x .03 to 1.3. It came tilted: laid level"""
    s = s.moved(lambda q: np.stack([-q[:, 0], q[:, 1] + 0.0333 * (q[:, 2] + 6.02), -q[:, 2]], 1))  # its tip came to the south
    lo, hi = s.box()
    return shift(scaled(shift(s, (0, -hi[1], -lo[2])), [1.27 / (hi[0] - lo[0]), 0.4 / (hi[1] - lo[1]), 5.3 / (hi[2] - lo[2])]), (0.665, 0, -7.6))


@piece(900, 180, 512, 128)
def shears_handle(s):
    """the right arm's: lies flat under y = 0, its loop to the south (z 5.2 to 8.6, x -2.65 to -.05), its shank running in under the boss"""
    s = scaled(s, [1, 1, -1])  # it came with its loop to the north
    lo, hi = s.box()
    s = scaled(shift(s, (0, -hi[1], -hi[2])), [2.6 / (hi[0] - lo[0]), 0.4 / (hi[1] - lo[1]), 0.537])
    return s.moved(lambda q: np.stack([q[:, 0] - 1.35 + 0.9 * np.clip((q[:, 2] + 1.7) / -4.35, 0, 1), q[:, 1], q[:, 2] + 8.6], 1))


@piece(2200, 420, 1024, 256)
def shears_foot(s):
    """the gold screw head, 6 m wide, on its walnut foot, 7.42 high"""
    return fit(s, wide=6.0, deep=6.0, tall=7.42)


@piece(700, 140, 256, 64)
def signal_post(s):
    """a gold post for a signal's light; its cup carries the game's own ball (.5 m, its middle at 1.95), so the generated ball is left out"""
    s = s.cut(1, 0.765, -1)
    s = s.moved(lambda q: np.stack([1.76 * q[:, 0], np.interp(q[:, 1], [0, 0.21, 0.66, 0.765], [0, 0.37, 1.60, 1.785]), 1.76 * q[:, 2]], 1))
    return s + lid(s, 1.775)


@piece(2600, 420, 1024, 256, crease=14, calm=2.0)
def table(s):
    """the cutting table, 14 x 5 m, 7.2 high"""
    return fit(s, wide=14.0, tall=7.2, deep=5.0)


# ---------------------------------------------------------------- the robe chamber


@piece(3000, 520, 1024, 256, calm=3.0, lacquer=0.45)
def iron(s):
    """its nose to the north (- z): 5.3 m long, 2.7 wide, 3.1 high; its zero: the sole's middle. It came with its ruby on one side of the handle: from the brass posts' necks
    upwards that side is taken twice"""
    s = fit(T.turned(s, -90), wide=2.7, deep=5.3, tall=3.1)
    half = s.cut(1, 1.65, 1).cut(0, 0.0, -1)
    return heap([s.cut(1, 1.65, -1), half, half.mirrored()])


BULB = 2.37  # how far behind the tip of its nozzle the middle of the scent bottle's squeeze bulb lies


def scent(s, bulb):
    """the scent bottle, 4 m high, about the tip of its nozzle, which looks to the north (- z): all of it but its squeeze bulb, or only that"""
    s = fit(T.turned(s, -90), tall=4.0)
    q = s.P.reshape(-1, 3)
    top = q[q[:, 1] > 0.62 * 4.0]
    tip = top[top[:, 2] < np.percentile(top[:, 2], 1.0) + 0.08]
    s = shift(s, (-tip[:, 0].mean(), -(tip[:, 1].min() + tip[:, 1].max()) / 2, -tip[:, 2].min()))
    c = s.P.mean(1)
    return s.pick(((c[:, 2] > 1.47) & (np.hypot(c[:, 0], c[:, 1]) < np.where(c[:, 2] < 1.8, 0.7, 0.95))) == bulb)


@piece(3400, 600, 1024, 256)
def bottle(s):
    """the scent bottle without its bulb; its zero: the tip of its nozzle"""
    return scent(s, False)


@piece(900, 160, 512, 128, source="bottle")
def bulb(s):
    """the bottle's squeeze bulb, about its middle: the game squeezes it before every puff"""
    return shift(scent(s, True), (0, 0, -BULB))


@piece(9000, 1600, 2048, 512)
def maid(s):
    """17.9 m tall; she looks toward the viewer"""
    return fit(s, tall=17.9)


@piece(7000, 900, 1024, 256, source="maid")
def small_maid(s):
    """the same, 1.02 m tall: who pushes the linen carts"""
    return fit(s, tall=1.02)


@piece(2200, 420, 1024, 256)
def maid_stool(s):
    """9.2 m wide, 4.8 high"""
    return fit(s, wide=9.2, deep=9.2, tall=4.8)


@piece(1500, 260, 512, 128)
def rail_head(s):
    """the gold ball on the round rail's hub"""
    return fit(s, wide=1.9)


@piece(420, 100, 256, 64)
def hanger(s):
    """only the gold hook and its stem: the garments on the round rails bring their own wooden hangers; its zero: the garment's hem, 3.2 m below its shoulders. From 3.1 up
    to the round eye on the rail (course.py), whose middle is at 4.72"""
    s = s.cut(1, 0.67, 1)
    x = np.median(s.P[..., 0][s.P[..., 1] < 0.74])
    return s.moved(lambda q: np.stack([1.25 * (q[:, 0] - x), np.interp(q[:, 1], [0.67, 0.79, 1.0], [3.1, 4.31, 4.57]), 1.25 * q[:, 2]], 1))


@piece(500, 90, 512, 128)
def board_legs(s):
    """one pair of the ironing board's crossed legs, 12.34 m wide, 11.57 high, .5 deep"""
    return fit(s, wide=12.34, tall=11.57, deep=0.5)


@piece(700, 140, 256, 64)
def end_post(s):
    """the cream block with its ball at the board's end, 1.5 m wide, 1.2 high to the ball's foot"""
    return s


@piece(3600, 700, 1024, 256)
def collar(s):
    """the horseshoe of ermine, 5.6 m wide, 4.3 deep, lying, its opening toward the viewer; its zero: its middle, on the cloth"""
    return fit(s, wide=5.6, tall=0.8, deep=4.3)


@piece(3000, 560, 1024, 256)
def sleeve(s):
    """straight along x, from the shoulder to where its cuff of fur begins (robe.py lays the fur of the garment's edge round it); lying flat, 2 m wide and 1 thick at the
    shoulder. It came with a flare on one side: the folds stay, its outline is drawn even"""
    lo, hi = s.box()
    s = s.cut(0, lo[0] + 0.85 * (hi[0] - lo[0]), -1)
    q = s.P.reshape(-1, 3)
    x = np.linspace(q[:, 0].min(), q[:, 0].max(), 15)
    rows = [q[np.abs(q[:, 0] - v) < (x[1] - x[0])] for v in x]
    a, b = (np.array([np.percentile(r[:, 1:], k, axis=0) for r in rows]) for k in (1, 99))
    u = (x - x[0]) / (x[-1] - x[0])
    want = np.stack([0.50 - 0.08 * u, 1.0 - 0.22 * u], 1)  # half its thickness, half its width

    def f(p):
        m, h, w = (np.stack([np.interp(p[:, 0], x, v[:, i]) for i in (0, 1)], 1) for v in ((a + b) / 2, (b - a) / 2, want))
        return np.concatenate([np.interp(p[:, 0], x, 9 * u)[:, None], (p[:, 1:] - m) / h * w], 1)

    return s.moved(f)


@piece(300, 60, 256, 64)
def gold_button(s):
    """1 m wide, lying"""
    return s


@piece(3600, 700, 1024, 256)
def gate_frame(s):
    """round the last gate: 6 m between its posts, the green glass over the opening where the gate's signal hangs (7.4 m up), 10 m high with its crown; its front half: the
    wall is behind it. Its zero: the sill's middle"""
    return scaled(s, [8.65, 10.0, 3.4]).cut(2, -0.05, 1)


# ---------------------------------------------------------------- what stands about


@piece(900, 180, 512, 128)
def cloth_rolls(s):
    return s


@piece(3600, 1500, 1024, 256)
def pincushion(s):
    return s


@piece(900, 180, 512, 128)
def spool(s):
    return s


@piece(900, 160, 512, 128)
def button(s):
    return s


@piece(1500, 260, 512, 128)
def mirror(s):
    return s


@piece(1400, 320, 512, 128, skin=0.011)
def hat(s):
    return s


@piece(1300, 300, 512, 128, skin=0.009)
def boots(s):
    return s


@piece(1300, 300, 512, 128, skin=0.011)
def mannequin(s):
    return s


# ---------------------------------------------------------------- more tools


def middle(s):
    lo, hi = s.box()
    return shift(s, -(lo + hi) / 2)


def lying(s, wide, deep, thick):
    """a board that stands (x, y, its front toward the viewer) laid down with its front to the ground; y 0 its upper side"""
    s = fit(s, wide=wide, tall=deep, deep=thick)
    lo, hi = s.box()
    s = shift(s, (0, -(lo[1] + hi[1]) / 2, -lo[2]))  # its back at z 0, its front at z = thick
    m = np.float32([[1, 0, 0], [0, 0, -1], [0, 1, 0]])  # z (its front) down: y' = -z, z' = y
    return S.Soup(s.P @ m.T, s.N @ m.T, s.UV)


# ---------------------------------------------------------------- making them


def _files(name):
    f = T.take(SPEC[name]["source"]) if SPEC[name]["source"] in T.PIECES else None
    return [os.path.join(GLB, f + ".glb")] if f else []


def _key(name):
    """changes whenever anything changes that this piece is made with"""
    h = hashlib.sha256()
    source = SPEC[name]["source"]
    for f in _files(name):
        h.update(("%s %d" % (os.path.basename(f), os.path.getsize(f))).encode())
        n = os.path.basename(f)[:-4]
        flecks = os.path.join(where.FLECKS, n + ".npz")
        if os.path.exists(flecks):
            h.update(open(flecks, "rb").read())
        if n in T.MEND:
            h.update(inspect.getsource(T.MEND[n]).encode())
    h.update(inspect.getsource(MAKERS[name]).encode())
    if source == "bottle":
        h.update(inspect.getsource(scent).encode())
        h.update(inspect.getsource(T.glass).encode())
    if source in T.RUBIES:
        h.update(repr((T.RUBIES[source], T.JEWEL["ruby"])).encode())
        for f in (T.rubies, T.aglow, T.across):
            h.update(inspect.getsource(f).encode())
    if source == "maid":
        h.update(inspect.getsource(T.rosy).encode())
    if source == "tiara":
        for f in (T.jewel, T.set_in):
            h.update(inspect.getsource(f).encode())
    h.update(repr(sorted(SPEC[name].items())).encode())
    h.update(repr(T.PIECES.get(source)).encode())
    h.update(repr([T.STUFF[k] for k in T.PIECES[source][1]]).encode())
    for f in (T.raw, T.dressed, T.patched, T.upright, T.share):
        h.update(inspect.getsource(f).encode())
    for k, f in (("sheet", sheet), ("skin", closed_skin), ("lacquer", lacquered), ("soft", smoothed_cloth), ("soft", clean_cords)):
        if k in SPEC[name]:
            h.update(inspect.getsource(f).encode())
    h.update(open(os.path.join(where.HERE, "light.py"), "rb").read())
    return h.hexdigest()


def calmed(n, wide):
    """a relief picture without the fine ripples the generator leaves on smooth things: on polish every one of them is a streak of light. Edges stay as they are"""
    v = n.astype(np.float32) / 127.5 - 1
    soft = gaussian_filter(v, (wide, wide, 0), mode="nearest")
    soft /= np.maximum(np.linalg.norm(soft, axis=2, keepdims=True), 1e-6)
    v += (soft - v) * np.clip(1.6 - np.linalg.norm(soft - v, axis=2, keepdims=True) / 0.2, 0, 1)
    return ((v / np.maximum(np.linalg.norm(v, axis=2, keepdims=True), 1e-6) * 0.5 + 0.5) * 255 + 0.5).astype(np.uint8)


SOLE, SOLE_TOP = (214, 197, 194), 0.42  # the iron's sole: pale steel, up to where
ENAMEL = 0.7  # how much of its light the iron's lacquer keeps: its broad top lies under all the lamps


def lacquered(d, wide):
    """the iron, its two copies in d: its lacquered body without the dents the generator left in it, for on that polish each of them is a star of light: every corner looks
    the way the body does on the average within `wide` metres round it, what lies beyond an edge left aside; and its sole in pale steel, as in the concept art, not brass"""
    unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)  # noqa: E731
    like = lambda a, b, deg: np.clip((a @ b.T - np.cos(np.radians(deg))) / (1 - np.cos(np.radians(deg))), 0, 1)  # noqa: E731
    for k in ("near", "far"):
        P, N, uv, base, how = (d[k + a] for a in ("_P", "_N", "_UV", "_base", "_how"))
        seen = T.at(base, uv.mean(1)).astype(int)
        body = (T.at(how, uv.mean(1))[:, 0] < 120) & (seen[:, 2] > seen[:, 0])
        q = P[body].astype(np.float64)
        f = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])
        area = np.linalg.norm(f, axis=1)
        f = unit(f) * np.where((f * N[body].sum(1)).sum(1) < 0, -1, 1)[:, None]
        mid = q.mean(1)
        round_ = lambda at: area * np.exp(-((at[:, None] - mid) ** 2).sum(-1) / (0.5 * wide * wide))  # noqa: E731
        even = unit((round_(mid) * like(f, f, 60)) @ f)
        even = unit((round_(mid) * like(even, even, 45)) @ f)
        at, own = q.reshape(-1, 3), np.repeat(even, 3, 0)
        n = unit((round_(at) * like(own, even, 45)) @ f)
        n = unit(((((at[:, None] - at) ** 2).sum(-1) < 1e-6) * like(n, n, 40)) @ n)  # faces that meet in a corner look the same way there
        N[body] = n.reshape(-1, 3, 3).astype(np.float32)
        wood = lambda a: np.asarray(Image.fromarray(a).resize(base.shape[1::-1], Image.NEAREST))  # noqa: E731  (a smaller picture's points at the colour's size)
        metal = wood(how)[..., 0] > 120
        blue = binary_dilation(~metal & (base[..., 2].astype(int) > base[..., 0]), iterations=3)
        if k == "near":
            flat = np.asarray(Image.fromarray(blue).resize(d["near_normal"].shape[1::-1], Image.NEAREST))
            d["near_normal"] = np.where(flat[..., None], np.uint8([128, 128, 255]), d["near_normal"])
        places = T.where(S.Soup(P, N, uv), *base.shape[:2])
        near_by = distance_transform_edt(np.isnan(places[..., 1]), return_distances=False, return_indices=True)
        on = metal & (places[..., 1][tuple(near_by)] < SOLE_TOP)
        light = C.linear(base)
        light = light @ np.float32([0.3, 0.6, 0.1]) / max(float(np.median(light[on] @ np.float32([0.3, 0.6, 0.1]))), 1e-4)
        new = base.copy()
        new[blue] = C.srgb8(C.linear(base[blue]) * ENAMEL)
        new[on] = C.srgb8(C.linear(np.array(SOLE)) * np.clip(light[on], 0.5, 1.15)[:, None] ** 0.6)
        d[k + "_base"] = new


def make(name):
    """one piece; runs Blender's baker, so in a process of its own"""
    p = T.raw(SPEC[name]["source"])
    import light as L

    spec = SPEC[name]
    s = MAKERS[name](p.soup, T.at(p.base, p.soup.UV.mean(1))) if spec.get("coloured") else MAKERS[name](p.soup)
    wide = float(size(s).max())
    net = smoothed_cloth(s, spec["sheet"], spec["soft"]) if "soft" in spec else sheet(s, spec["sheet"]) if "sheet" in spec else closed_skin(s, spec["skin"], *((FRONT, 0.09) if spec.get("front") else ())) if "skin" in spec else None
    net = net if isinstance(net, tuple) else (net, net)
    if spec.get("folds"):  # the depths of its folds are hardly seen, but without them it is torn open there: its far copy keeps them
        net = net[:1] * 2
    reach = spec.get("reach", 0.012 * wide)
    d = {}
    for which in ("near", "far"):
        px = spec["px"] if which == "near" else spec["far_px"]
        near = which == "near"
        soup, b, n, k = L.lighten(s, p.base, p.normal, p.how, spec[which], size=px, reach=reach * (1 if near else 1.6), crease=spec.get("crease", 40), angle=66 if near else 80, shape=near, light=net[0 if near else 1], relief_of=net[0] if "soft" in spec else None, finer=spec.get("finer"))
        if soup.UV.max() > 1.001:  # the packer lets its islands and the rims between them run over the edge when the picture is too small for them
            raise SystemExit("%s: its layout does not fit into %d x %d (%s)" % (name, px, px, which))
        d.update({which + "_" + a: getattr(soup, a) for a in ("P", "N", "UV")})
        d[which + "_base"], d[which + "_how"] = b, k
        if near:
            d["near_normal"] = calmed(n, spec["calm"]) if "calm" in spec else n
    if len(d["far_P"]) > 0.8 * len(d["near_P"]):  # it does not become lighter: the same once more, with a smaller picture
        d.update({"far_" + a: d["near_" + a] for a in ("P", "N", "UV")})
        for a, w in (("base", spec["far_px"]), ("how", spec["far_px"] // 2)):
            d["far_" + a] = np.asarray(Image.fromarray(d["near_" + a]).resize((w, w), Image.LANCZOS))
    if spec.get("clear"):
        for which in ("near", "far"):
            how = d[which + "_how"]
            wood = (how[..., 0] < 60) & (how[..., 1] < 75)
            how[(how[..., 0] < 100) & (how[..., 1] >= 75) & (how[..., 1] < 225)] = np.median(how[wood], axis=0)
    if "lacquer" in spec:
        lacquered(d, spec["lacquer"])
    if "soft" in spec:
        clean_cords(d, s, p.how, spec["sheet"], spec["soft"])
    part_ = out("kit/." + name + ".part.npz")
    np.savez(part_, key=_key(name), **d)
    os.replace(part_, out("kit/" + name + ".npz"))
    print("%-16s %7d -> %5d and %4d triangles, %.2f x %.2f x %.2f m" % (name, len(s), len(d["near_P"]), len(d["far_P"]), *size(s)), flush=True)


_have = {}


def part(name):
    if name not in _have:
        _have[name] = Part(np.load(out("kit/" + name + ".npz")))
    return _have[name]


def candles(name):
    """where the flames of a piece's candles stand: the middles of the flat tops of its wax, and how thick each is -> [(x, y, z, radius)]; kept beside the piece"""
    f, made = out("kit/" + name + "_wicks.npy"), out("kit/" + name + ".npz")
    if not os.path.exists(f) or os.path.getmtime(f) < os.path.getmtime(made):
        z = np.load(made)
        P = z["near_P"]
        n = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
        c = T.at(z["near_base"], z["near_UV"].mean(1)).astype(float)
        k = (n[:, 1] > 0.8 * np.linalg.norm(n, axis=1)) & (c.max(1) - c.min(1) < 0.3 * c.max(1))
        q, a, wide = P.mean(1)[k], n[k][:, 1] / 2, np.ptp(P.reshape(-1, 3), axis=0).max()
        spots = []
        for i in np.argsort(-q[:, 1]):  # from the highest down: whatever lies near a top that was found belongs to that candle
            top = next((t for t in spots if np.hypot(t[0][0] - q[i][0], t[0][2] - q[i][2]) < 0.07 * wide), None)
            if top is None:
                top = [q[i], []]
                spots.append(top)
            if q[i][1] > top[0][1] - 0.06:
                top[1].append(i)
        np.save(f, np.array([[*np.average(q[m], axis=0, weights=a[m])[[0]], t[1], np.average(q[m][:, 2], weights=a[m]), np.sqrt(a[m].sum() / np.pi)] for t, m in spots]))
    return np.load(f)


def ready(name):
    """True, False (to be made) or None (its model is not here)"""
    if not _files(name):
        return None
    f = out("kit/" + name + ".npz")
    return os.path.exists(f) and str(np.load(f)["key"]) == _key(name)


def main(names):
    if len(names) == 2 and names[0] == "one":
        return make(names[1])
    names = names or list(MAKERS)
    lacking = [n for n in names if ready(n) is None]
    todo = [n for n in names if ready(n) is False]
    if lacking:
        print("no model yet:", *lacking)
    running = []
    while todo or running:
        while todo and len(running) < AT_ONCE:
            running.append(subprocess.Popen([sys.executable, os.path.abspath(__file__), "one", todo.pop(0)], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True))
        p = running.pop(0)
        text = p.communicate()[0]
        lines = text.splitlines() if p.returncode else [line for line in text.splitlines() if "triangles," in line]
        print("\n".join(lines[-25:]), flush=True)


if __name__ == "__main__":
    main(sys.argv[1:])

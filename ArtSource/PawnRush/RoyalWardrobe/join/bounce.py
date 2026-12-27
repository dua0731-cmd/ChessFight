"""The light the room itself gives back, reckoned once for every metre of it: what comes from the walls, the floor, the cupboards and the vault after the lamps
(lamps.py) have shone on them and it went from one to the other a few times; from where most of it comes; and how much of the chandeliers can be seen from there.
The game reads it as a small 3D picture (RoyalWardrobeGlow.cs, RoyalWardrobeLit.shader): dark pits between the lanes, dark closets, a bright vault, velvet's red on
what lies beside it. Nothing is painted on a model, and lamps, shadows and reflections stay the game's own.

    python bounce.py [rays]          <work>/game/glow.npz, and <work>/game/look/glow.jpg to look at; about two minutes
                                     <work>/game/shown.npz: what every surface looks like in that light, for the polished floors to mirror (corners.py)

Rays go out from the middle of every cell in all directions; what they meet gives back the light that falls on it, first the lamps' (with shadows), then the lamps'
and what the round before found there. Kept apart for every kind of lamp (lamps.LAYERS), so that the game can be tried with one kind stronger or weaker,
and so that a change of a kind's strength or colour in lamps.py needs no new reckoning (unity.py glow).
"""

import multiprocessing as mp
import sys
import time

import lamps as Lamps
import numpy as np
import quicklook as Q
from embreex import rtcore_scene as rtcs
from embreex.mesh_construction import TriangleMesh
from grey import Grey
from numba import njit, prange
from where import out

CELL = 1.0
LOW, COUNT = np.array([-25.0, -1.5, -189.0]), (50, 34, 190)  # the first cell's corner; cells along x, y, z
KINDS = list(Lamps.LAYERS)
CHANDELIER = ("down", "shears", "high", "up")  # with those that shine up: without them nothing above the chandeliers sees any, and the shader takes their light off the vault
# How wide a chandelier's own candles shine, however narrow a cone lamps.py lends it: what is seen of it must not hang on that. With the cones of the light itself (80
# degrees) all that stands beside them had 0 there, and lost the room's shade, its reflections and every lamp the shader takes for a chandelier (seen on 2026-12-26).
CANDLES = (150.0, 95.0)
WIDE = dict(dict.fromkeys(KINDS, 0.7), door=1.5, board=1.5, closet=0.05, candle=0.05, shelf=0.05, niche=0.05)  # how wide a lamp is (radius): its shadows are that soft
CLEAR = dict(dict.fromkeys(KINDS, 0.5), up=1.0, candle=0.6, closet=0.3, shelf=0.3, niche=0.3)  # so near to a lamp nothing shades it: its own body
THROUGH = {"board": ((-9.0, 7.0, -169.0), (9.0, 16.0, -137.0))}  # lamps that shine through the walls, on what lies in this box alone
FINEST = 1.2  # a triangle longer than that is cut into four
MOST = 4.0  # no lamp gives a triangle more than that: right beside a lamp a finger of brass would blind the few cells whose rays happen to meet it
BOUNCES = 5
CORES = 4


def cut(P, UV, M):
    """long triangles cut up, so that light and dark lie on them as they fall"""
    done = []
    while len(P):
        side = np.linalg.norm(P - np.roll(P, -1, 1), axis=2).max(1)
        big = side > FINEST
        done.append((P[~big], UV[~big], M[~big]))
        P, UV, M = P[big], UV[big], M[big]
        mid = lambda a: (a + np.roll(a, -1, 1)) / 2  # noqa: E731  (of the sides 01, 12, 20)
        p, u = mid(P), mid(UV)
        four = lambda a, m: np.concatenate([np.stack(t, 1) for t in ((a[:, 0], m[:, 0], m[:, 2]), (m[:, 0], a[:, 1], m[:, 1]), (m[:, 2], m[:, 1], a[:, 2]), (m[:, 0], m[:, 1], m[:, 2]))])  # noqa: E731,E501
        P, UV, M = four(P, p), four(UV, u), np.tile(M, 4)
    return [np.concatenate(a) for a in zip(*done)]


class Surfaces:
    """the room as triangles: their middles, their faces' way, their colour"""

    def __init__(self, g):
        # without the chandeliers: their light comes from all of their candles, and one point under each would paint its arms on the vault as black smears
        P, N, UV, M, names = Q.scene(g, np.zeros(3), far=True, keep=lambda name, at: name != "chandelier")
        way = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
        turned = np.median(np.sign((way * N.mean(1)).sum(1)))
        ok = np.linalg.norm(way, axis=1) > 1e-9
        P, UV, M = cut(P[ok], UV[ok], M[ok])
        way = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]) * turned
        self.size = np.maximum(np.linalg.norm(way, axis=1), 1e-12)
        self.P, self.n, self.mid = P.astype(np.float32), (way / self.size[:, None]).astype(np.float32), P.mean(1).astype(np.float32)
        self.colour, uv = np.empty((len(P), 3), np.float32), UV.mean(1)
        h1, h2 = UV[:, 1] - UV[:, 0], UV[:, 2] - UV[:, 0]
        share = np.abs(h1[:, 0] * h2[:, 1] - h1[:, 1] * h2[:, 0]) / 2
        for k, name in enumerate(names):
            i = np.flatnonzero(M == k)
            pic = Q.picture(name)[0]
            self.colour[i] = Q.taken(pic, uv[i], 0.5 * np.log2(np.maximum(share[i] * pic[0].shape[0] * pic[0].shape[1], 1.0))) if isinstance(pic, list) else pic
        print("%d triangles after cutting" % len(P), flush=True)


_all = {}  # what the worker processes find when they start: the triangles, embree's tree


def _tree():
    if "tree" not in _all:
        _all["tree"] = rtcs.EmbreeScene()
        _all["mesh"] = TriangleMesh(_all["tree"], _all["P"])
    return _all["tree"]


def _free(job):
    """for rays from places to one lamp each: whether nothing stands between"""
    at, way, far = job
    return _tree().run(at, way, dists=far.astype(np.float32), query="OCCLUDED") == -1


def _met(job):
    """the triangle every ray of these cells meets first: its number, - 1 none, - 2 one seen from behind"""
    cells, seed = job
    ways = _all["ways"]
    turn = _all["turns"][np.random.default_rng(seed).integers(0, len(_all["turns"]), len(cells))]
    d = np.einsum("cij,rj->cri", turn, ways).astype(np.float32)
    o = np.repeat(cells[:, None], len(ways), 1).astype(np.float32)
    hit = _tree().run(o.reshape(-1, 3), d.reshape(-1, 3), query="INTERSECT").astype(np.int32)
    back = (hit >= 0) & (np.einsum("ri,ri->r", _all["n"][hit], d.reshape(-1, 3)) > 0)
    hit[back] = -2
    return hit.reshape(len(cells), -1), turn.astype(np.float32)


def shone(pool, s, rows, rng):
    """the light of the lamps on every triangle: (groups, triangles, 3)"""
    e = np.zeros((len(KINDS), len(s.mid), 3), np.float32)
    for layer, at, way in rows:
        reach = Lamps.LAYERS[layer][2]
        i = np.flatnonzero((np.abs(s.mid - np.float32(at)) < reach).all(1))
        if layer in THROUGH:
            i = i[((s.mid[i] > np.float32(THROUGH[layer][0])) & (s.mid[i] < np.float32(THROUGH[layer][1]))).all(1)]
        power, to = Lamps.falls(layer, at, way, s.mid[i])
        power = np.minimum(power, MOST) * np.maximum((to * s.n[i]).sum(1), 0)
        on = power > 2e-3
        i, power = i[on], power[on]
        if not len(i):
            continue
        from_, spot = s.mid[i] + s.n[i] * 0.02, np.float32(at) + WIDE[layer] * _ball(rng, len(i))
        v = spot - from_
        far = np.linalg.norm(v, axis=1)
        parts = np.array_split(np.arange(len(i)), max(1, len(i) // 60000))
        free = np.concatenate(pool.map(_free, [(from_[p], (v[p] / far[p, None]).astype(np.float32), np.maximum(far[p] - CLEAR[layer], 0.05)) for p in parts], 1)) if layer not in THROUGH else 1.0
        e[KINDS.index(layer), i] += (power * free)[:, None] * Lamps.linear(Lamps.LAYERS[layer][5]).astype(np.float32)
    return e


def _ball(rng, n):
    v = rng.normal(size=(n, 3))
    return (v / np.linalg.norm(v, axis=1, keepdims=True) * rng.random((n, 1)) ** (1 / 3)).astype(np.float32)


@njit(parallel=True, fastmath=True, cache=True)
def _gather(hit, turns, ways, light, glow, way):
    """glow: the light that comes to a cell from all round, on the average; way: from where on the whole, times how much of it"""
    for c in prange(len(hit)):
        r = g = b = x = y = z = 0.0
        for q in range(len(ways)):
            t = hit[c, q]
            if t < 0:
                continue
            l0, l1, l2 = light[t, 0], light[t, 1], light[t, 2]
            r, g, b = r + l0, g + l1, b + l2
            lum = 0.2126 * l0 + 0.7152 * l1 + 0.0722 * l2
            m = turns[c]
            for k in range(3):
                d = m[k, 0] * ways[q, 0] + m[k, 1] * ways[q, 1] + m[k, 2] * ways[q, 2]
                if k == 0:
                    x += lum * d
                elif k == 1:
                    y += lum * d
                else:
                    z += lum * d
        n, lum = len(ways), max(0.2126 * r + 0.7152 * g + 0.0722 * b, 1e-9)
        glow[c, 0], glow[c, 1], glow[c, 2] = r / n, g / n, b / n
        way[c, 0], way[c, 1], way[c, 2] = x / lum, y / lum, z / lum


@njit(parallel=True, fastmath=True, cache=True)
def read(glow, way, at, n, res):
    """the bounced light on surfaces: glow, way: (z, y, x, 3); at: places in cells (0 = the first cell's middle); the shader's RoomLight does the same"""
    D, H, W = glow.shape[:3]
    for i in prange(len(at)):
        x, y, z = min(max(at[i, 0], 0.0), W - 1.001), min(max(at[i, 1], 0.0), H - 1.001), min(max(at[i, 2], 0.0), D - 1.001)
        x0, y0, z0 = int(x), int(y), int(z)
        fx, fy, fz = x - x0, y - y0, z - z0
        c0 = c1 = c2 = w0 = w1 = w2 = 0.0
        for k in range(8):
            a, b, c = k & 1, (k >> 1) & 1, k >> 2
            u = (fx if a else 1 - fx) * (fy if b else 1 - fy) * (fz if c else 1 - fz)
            g, v = glow[z0 + c, y0 + b, x0 + a], way[z0 + c, y0 + b, x0 + a]
            c0, c1, c2, w0, w1, w2 = c0 + u * g[0], c1 + u * g[1], c2 + u * g[2], w0 + u * v[0], w1 + u * v[1], w2 + u * v[2]
        k = min(max((w0 * w0 + w1 * w1 + w2 * w2) ** 0.5, 1e-3), 0.98)
        q = min(max((w0 * n[i, 0] + w1 * n[i, 1] + w2 * n[i, 2]) / k * 0.5 + 0.5, 0.0), 1.0)
        p, a = 1 + 2 * k, (1 - k) / (1 + k)
        e = a + (1 - a) * (p + 1) * q**p
        res[i, 0], res[i, 1], res[i, 2] = c0 * e, c1 * e, c2 * e
    return res


def filled(a, ok, rounds=6):
    """cells that lie in a wall take their neighbours' light, so that no dark leaks out of it"""
    a, ok = a.copy(), ok.copy()
    for _ in range(rounds):
        s, n = np.zeros_like(a), np.zeros(ok.shape, np.float32)
        for ax in range(3):
            for d in (-1, 1):
                q, m = np.roll(a, d, ax), np.roll(ok, d, ax)
                edge = [slice(None)] * 3
                edge[ax] = 0 if d > 0 else -1
                m[tuple(edge)] = False
                s += q * m[..., None]
                n += m
        new = ~ok & (n > 0)
        a[new] = (s / np.maximum(n, 1)[..., None])[new]
        ok |= new
    return a


def main(rays=384):
    t, rng = time.time(), np.random.default_rng(3)
    g = Grey()
    s, rows = Surfaces(g), Lamps.table(g)
    i = np.arange(rays) + 0.5
    phi, high = i * np.pi * (1 + 5**0.5), 1 - 2 * i / rays
    ways = np.stack([np.cos(phi) * np.sqrt(1 - high**2), high, np.sin(phi) * np.sqrt(1 - high**2)], 1).astype(np.float32)
    q = np.linalg.qr(rng.normal(size=(256, 3, 3)))[0]
    q[np.linalg.det(q) < 0, :, 0] *= -1
    _all.update(P=s.P, n=s.n, ways=ways, turns=q.astype(np.float32))
    nx, ny, nz = COUNT
    zz, yy, xx = np.meshgrid(np.arange(nz), np.arange(ny), np.arange(nx), indexing="ij")
    cells = (LOW + (np.stack([xx, yy, zz], -1) + 0.5) * CELL).reshape(-1, 3).astype(np.float32)
    with mp.get_context("fork").Pool(CORES) as pool:
        lit = shone(pool, s, rows, rng)
        print("lamps on the walls: %.0f s" % (time.time() - t), flush=True)
        parts = np.array_split(cells, len(cells) // 1500)
        hit = np.empty((len(cells), rays), np.int32)
        turns, k = np.empty((len(cells), 3, 3), np.float32), 0
        for h, m in pool.imap(_met, [(p, j) for j, p in enumerate(parts)]):
            hit[k : k + len(h)], turns[k : k + len(h)], k = h, m, k + len(h)
        print("%.0f million rays: %.0f s" % (hit.size / 1e6, time.time() - t), flush=True)
        ok = ((hit == -2).mean(1) < 0.25) & ((hit >= 0).mean(1) > 0.3)
        seen, most = np.zeros(len(cells), np.float32), np.zeros(len(cells), np.float32)
        for layer, at, way in rows:
            if layer not in CHANDELIER:
                continue
            j = np.flatnonzero((np.abs(cells - np.float32(at)) < Lamps.LAYERS[layer][2]).all(1) & ok)
            power, _ = Lamps.falls(layer, at, way, cells[j], [max(a) for a in zip(Lamps.LAYERS[layer][3:5], CANDLES)])
            j, power = j[power > 1e-4], power[power > 1e-4]
            for _ in range(4):
                from_ = cells[j] + (rng.random((len(j), 3)) - 0.5).astype(np.float32) * CELL * 0.6
                v = np.float32(at) + WIDE[layer] * _ball(rng, len(j)) - from_
                far = np.linalg.norm(v, axis=1)
                chunks = np.array_split(np.arange(len(j)), max(1, len(j) // 60000))
                free = np.concatenate(pool.map(_free, [(from_[p], (v[p] / far[p, None]).astype(np.float32), np.maximum(far[p] - CLEAR[layer], 0.05)) for p in chunks], 1))
                seen[j] += power * free / 4
            most[j] += power
    print("what is seen of the chandeliers: %.0f s" % (time.time() - t), flush=True)
    shape = (nz, ny, nx)
    ok3 = ok.reshape(shape)
    open_ = filled((seen / np.maximum(most, 1e-6)).reshape(*shape, 1), ok3)[..., 0]
    glows, all_ways, looks = [], [], []
    before = (s.mid + s.n * CELL * 0.7 - LOW) / CELL - 0.5
    for k, name in enumerate(KINDS):
        glow, way, more = np.zeros((len(cells), 3), np.float32), np.zeros((len(cells), 3), np.float32), np.zeros_like(s.colour)
        for b in range(BOUNCES):
            _gather(hit, turns, ways, (s.colour * (lit[k] + more)).astype(np.float32), glow, way)
            a, w = filled(glow.reshape(*shape, 3), ok3), filled(way.reshape(*shape, 3), ok3)
            read(a, w, before.astype(np.float32), s.n, more)
        glows.append(a)
        all_ways.append(w)
        looks.append((s.colour * (lit[k] + more)).astype(np.float16))
        print("%-18s the lamps %.3f, given back %.3f (all triangles, by their size)" % (name, *(np.average(x.mean(1), weights=s.size) for x in (lit[k], more))), flush=True)
    np.savez(out("glow.npz"), glow=np.float32(glows), way=np.float32(all_ways), open=open_.astype(np.float32), ok=ok3, low=LOW, cell=CELL, kinds=np.array(KINDS), made=np.float32([Lamps.power(k) for k in KINDS]))
    np.savez(out("shown.npz"), mid=s.mid, n=np.float16(s.n), size=s.size.astype(np.float32), looks=np.stack(looks), kinds=np.array(KINDS), made=np.float32([Lamps.power(k) for k in KINDS]))
    print("glow.npz, shown.npz: %.0f s" % (time.time() - t), flush=True)
    look(np.sum(glows, 0), open_)


def look(glow, open_):
    """cuts through the room: along its middle and along the left lane, and level ones at the lanes' height"""
    from PIL import Image

    tone = lambda a: (np.clip(a * 3.0, 0, 1) ** (1 / 2.2) * 255).astype(np.uint8)  # noqa: E731
    grey = lambda a: np.repeat(a[..., None], 3, -1) / 3.0  # noqa: E731
    x, y = lambda v: int((v - LOW[0]) / CELL), lambda v: int((v - LOW[1]) / CELL)  # noqa: E731
    cuts = [glow[:, :, x(0)], glow[:, :, x(-7.5)], glow[:, :, x(7.5)], grey(open_[:, :, x(0)]), grey(open_[:, :, x(-7.5)])]
    rows = [tone(np.transpose(c[::-1], (1, 0, 2))[::-1]) for c in cuts]
    rows += [tone(np.transpose(c[::-1], (1, 0, 2))) for c in (glow[:, y(9)], glow[:, y(2)], grey(open_[:, y(9)]), grey(open_[:, y(2)]))]
    pad = lambda a: np.pad(a, ((0, 2), (0, 0), (0, 0)), constant_values=90)  # noqa: E731
    im = np.concatenate([pad(r) for r in rows])
    Image.fromarray(im).resize((im.shape[1] * 6, im.shape[0] * 6), Image.BICUBIC).save(out("look/glow.jpg"), quality=88)


if __name__ == "__main__":
    main(*map(int, sys.argv[1:]))

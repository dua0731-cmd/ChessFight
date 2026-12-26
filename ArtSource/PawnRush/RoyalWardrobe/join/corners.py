"""How near things stand to one another: for every quarter of a metre of the room how far away the nearest surface is, up to two metres. The room's shader
(RoyalWardrobeLit.shader) looks from every point a little out into the room and upward and sees whether something stands there: so a shelf's back, the corner of a chest, the
wall behind a pillar and what lies under a gallery are as dark as they are in the concept art. The lamps hang by the hundred and hardly any casts a shadow, and the bounced
light (bounce.py) knows whole metres only: without this everything is lit alike and the room looks flat.

A second picture leaves the polished floors themselves out: along it the shader follows what a floor mirrors until something stands there. Further away it goes on through
shown(): what every half metre looks like (from what bounce.py found) and how much of the way it stops, and the same for every metre, two, four and eight, because the
polish spreads what it mirrors the more the further away that is. So cupboards, clothes and candles come back from the floor, as in the concept art, not the vault
everywhere.

    python corners.py         <work>/game/corners.npz; half a minute

What moves (contact.DRIVEN) is left out: its shade would stay behind.
"""

import time

import numpy as np
import lamps as Lamps
import quicklook as Q
from contact import DRIVEN
from grey import Grey
from numba import njit, prange
from scipy.ndimage import distance_transform_edt, label
from where import out

CELL, FAR = 0.25, 2.04  # metres; FAR: 255 in the picture
LOW, COUNT = np.array([-24.5, -0.5, -188.0]), (196, 124, 756)  # the first cell's corner; cells along x, y, z
STEP = 0.08  # so close together points are strewn on the surfaces
MIRRORS = ("floor", "marble_cream")  # the tiles that mirror (unity.POLISHED), where they lie level
LEVELS = (0.0, 7.2, 12.0, 16.8, 25.0)  # so high they lie
WIDE = 2  # so many cells of the first picture one of shown() is wide
BOX, LEAST = (112, 64, 384), 5  # shown()'s cells along x, y, z, a little more than the room so that they halve evenly; so many pictures, each half as fine as the last
FLAME = np.float32([1.3, 0.8, 0.36])  # what a flame and the glow round it make of the half metre they burn in
BRASS = np.float32([0.34, 0.2, 0.07])  # and the arms that carry them (bounce.py leaves the chandeliers out)
SHADE = (0.9, 0.5)  # RoyalWardrobeLighting.cs: corners, overhead


@njit(cache=True)
def _strewn(P, step, low, cell, nx, ny, nz, sums, n):
    """points strewn evenly over the triangles, gathered by the cells they lie in"""
    for t in range(len(P)):
        a, u, v = P[t, 0], P[t, 1] - P[t, 0], P[t, 2] - P[t, 0]
        i, j = int(np.sqrt((u * u).sum()) / step) + 1, int(np.sqrt((v * v).sum()) / step) + 1
        for p in range(i):
            for q in range(j):
                s, r = (p + 0.5) / i, (q + 0.5) / j
                if s + r > 1:
                    continue
                x, y, z = a[0] + s * u[0] + r * v[0], a[1] + s * u[1] + r * v[1], a[2] + s * u[2] + r * v[2]
                k, l, m = int((x - low[0]) / cell), int((y - low[1]) / cell), int((z - low[2]) / cell)
                if 0 <= k < nx and 0 <= l < ny and 0 <= m < nz and x >= low[0] and y >= low[1] and z >= low[2]:
                    n[m, l, k] += 1
                    sums[m, l, k, 0] += x
                    sums[m, l, k, 1] += y
                    sums[m, l, k, 2] += z


@njit(cache=True)
def _marked(P, step, low, cell, full):
    """the cells that hold a surface"""
    nz, ny, nx = full.shape
    for t in range(len(P)):
        a, u, v = P[t, 0], P[t, 1] - P[t, 0], P[t, 2] - P[t, 0]
        i, j = int(np.sqrt((u * u).sum()) / step) + 1, int(np.sqrt((v * v).sum()) / step) + 1
        for p in range(i):
            for q in range(j):
                s, r = (p + 0.5) / i, (q + 0.5) / j
                if s + r > 1:
                    s, r = 1 - s, 1 - r
                k, l, m = [int(np.floor((a[c] + s * u[c] + r * v[c] - low[c]) / cell)) for c in range(3)]
                if 0 <= k < nx and 0 <= l < ny and 0 <= m < nz:
                    full[m, l, k] = True


@njit(parallel=False, cache=True)
def _apart(at, sums, n, low, cell, far):
    d = np.empty(n.shape, np.uint8)
    nz, ny, nx = n.shape
    for m in range(nz):
        for l in range(ny):
            for k in range(nx):
                q, r, s = at[0, m, l, k], at[1, m, l, k], at[2, m, l, k]
                e, w = 0.0, n[q, r, s]
                c = (low[0] + (k + 0.5) * cell, low[1] + (l + 0.5) * cell, low[2] + (m + 0.5) * cell)
                for i in range(3):
                    e += (c[i] - sums[q, r, s, i] / w) ** 2
                d[m, l, k] = np.uint8(min(np.sqrt(e) / far, 1.0) * 255 + 0.5)
    return d


@njit(parallel=True, fastmath=True, cache=True)
def _read(d, low, cell, at):
    """a picture of _apart's at these places, in metres"""
    out_ = np.empty(len(at), np.float32)
    for i in prange(len(at)):
        p, f = np.empty(3, np.int64), np.empty(3)
        for c in range(3):
            x = min(max((at[i, c] - low[c]) / cell - 0.5, 0.0), d.shape[2 - c] - 1.001)
            p[c] = int(x)
            f[c] = x - p[c]
        s = 0.0
        for k in range(8):
            a, b, c = k & 1, k >> 1 & 1, k >> 2
            s += (f[0] if a else 1 - f[0]) * (f[1] if b else 1 - f[1]) * (f[2] if c else 1 - f[2]) * d[p[2] + c, p[1] + b, p[0] + a]
        out_[i] = s * FAR / 255
    return out_


def free(at, n):
    """how much of the lamps' light comes past the things near by to these places: Free() of RoyalWardrobeLit.shader"""
    d, n = np.load(out("corners.npz"))["near"], n.astype(np.float32)
    read = lambda p, far: (_read(d, LOW, CELL, p.astype(np.float32)) / far).clip(0, 1)  # noqa: E731
    about = 1.0
    for go, far, much in ((0.34, 0.31, 0.45), (0.8, 0.75, 0.35), (1.9, 1.8, 0.25)):
        about = about * (1 - much * (1 - read(at + n * go, far)))
    up = n * (0.45 + 1.6 * (-n[:, 1:2]).clip(0, 1)) + np.float32([0, 1, 0])
    up /= np.linalg.norm(up, axis=1, keepdims=True)
    over = np.min([read(at + n * 0.1 + up * go, far) for go, far in ((0.45, 0.27), (1.0, 0.6), (2.0, 1.2))], 0)
    return (1 - SHADE[0] * (1 - about)) * (1 - SHADE[1] * (1 - over))


def _stops(P, near):
    """how much of the way straight through it every cell of shown() stops, seen from the side where it stops the most: 255 all of it"""
    wall = near < 0.18 / FAR * 255
    z = LOW[2] + (np.arange(COUNT[2]) + 0.5) * CELL
    wall[(z > 0) | (z < -187)] = True  # the doorways are open: outside is not the room's air
    part, _ = label(~wall)
    solid = ~wall & (part != part[tuple(((np.array([-60.0, 10.0, 0.0]) - LOW[::-1]) / CELL).astype(int))])
    solid[:, : int(-LOW[1] / CELL)] = False  # under the floors a mirror looks along nothing stands in its way
    fine = np.repeat(np.repeat(np.repeat(solid, 2, 0), 2, 1), 2, 2)
    _marked(P.astype(np.float64), STEP * 0.7, LOW, CELL / 2, fine)
    k = WIDE * 2
    fine = fine.reshape([n for m in fine.shape for n in (m // k, k)])  # z, its part, y, its part, x, its part
    ways = [fine.any(1).mean((2, 4)), fine.any(3).mean((1, 4)), fine.any(5).mean((1, 3))]
    return (np.max(ways, 0) * 255 + 0.5).astype(np.uint8)


def shown():
    """what every half metre of the room looks like in the lamps' light of now, the lit side of a board before its dark one, times how much of the way it stops; and that
    itself: (z, y, x, 4), z: north, then the same for cells twice as wide, and so on"""
    z, (nx, ny, nz) = np.load(out("shown.npz")), (n // WIDE for n in COUNT)
    c = 0.0
    for look, now, then in zip(z["looks"], z["kinds"], z["made"]):
        c = c + look.astype(np.float32) * (Lamps.power(str(now)) / then).astype(np.float32)
    c *= free(z["mid"], z["n"])[:, None]
    mid, size, floor = z["mid"], z["size"], (z["n"][:, 1] > 0.9) & (np.abs(z["mid"][:, 1:2] - np.float32(LEVELS)).min(1) < 0.06)
    lit = [(turn, at, dict(both)) for name, book, turn, at in Q.rows(Grey()) for both in [Q.copy(book, name, "far") or []] if any(k == "flame" for k, _ in both)]
    flames = np.concatenate([both["flame"].P @ turn.T + at for turn, at, both in lit]).mean(1) + (0, 0.1, 0)
    arms = np.concatenate([s.P @ turn.T + at for turn, at, both in lit for k, s in both.items() if k != "flame"]).mean(1)
    w = np.concatenate([size[~floor] * (0.02 + c[~floor].mean(1)), np.full(len(flames), 1e3), np.full(len(arms), 1e-6)])
    mid, c = np.concatenate([mid[~floor], flames, arms]), np.concatenate([c[~floor], np.tile(FLAME, (len(flames), 1)), np.tile(BRASS, (len(arms), 1))])
    i = np.floor((mid - LOW) / (CELL * WIDE)).astype(int)
    ok = ((i >= 0) & (i < (nx, ny, nz))).all(1)
    cell, c, w = ((i[:, 2] * ny + i[:, 1]) * nx + i[:, 0])[ok], c[ok], w[ok]
    much = np.bincount(cell, w, nx * ny * nz)
    a = np.stack([np.bincount(cell, w * c[:, k], nx * ny * nz) for k in range(3)], -1) / np.maximum(much, 1e-12)[:, None]
    # empty cells take the nearest full one's light: what is met may lie at a cell's edge
    a, full = a.reshape(nz, ny, nx, 3).astype(np.float32), much.reshape(nz, ny, nx) > 0
    at = distance_transform_edt(~full, return_distances=False, return_indices=True)
    stops = np.load(out("corners.npz"))["stops"].astype(np.float32) / 255
    stops = np.maximum(stops, 0.7 * (much.reshape(stops.shape) > 500))  # a flame with its glow
    a = np.concatenate([a[tuple(at)] * stops[..., None], stops[..., None]], -1)[::-1]
    a = [np.pad(a, [(0, m - n) for m, n in zip(BOX[::-1], a.shape)] + [(0, 0)], mode="edge")]
    while len(a) < LEAST:
        z, y, x = (n // 2 for n in a[-1].shape[:3])
        a.append(a[-1].reshape(z, 2, y, 2, x, 2, 4).mean((1, 3, 5)))
    return a


def main():
    t = time.time()
    P, N, _, M, names = Q.scene(Grey(), np.zeros(3), far=True, keep=lambda name, at: not name.startswith(DRIVEN))
    mirror = np.isin(M, [k for k, n in enumerate(names) if n in MIRRORS]) & (N[:, :, 1].min(1) > 0.9)
    nx, ny, nz = COUNT
    sums, n = np.zeros((nz, ny, nx, 3), np.float32), np.zeros((nz, ny, nx), np.int32)
    _strewn(P[~mirror].astype(np.float64), STEP, LOW, CELL, nx, ny, nz, sums, n)
    apart = lambda: _apart(distance_transform_edt(n == 0, return_distances=False, return_indices=True), sums, n, LOW, CELL, FAR)  # noqa: E731
    past = apart()
    _strewn(P[mirror].astype(np.float64), STEP, LOW, CELL, nx, ny, nz, sums, n)
    print("%d triangles, %.1f %% of the cells hold a surface: %.0f s" % (len(P), 100 * (n > 0).mean(), time.time() - t), flush=True)
    near = apart()
    np.savez(out("corners.npz"), near=near, past=past, stops=_stops(P[~mirror], near), low=LOW, cell=CELL, far=FAR)
    print("corners.npz: %.0f s" % (time.time() - t), flush=True)


if __name__ == "__main__":
    main()

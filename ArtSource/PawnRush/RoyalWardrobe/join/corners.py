"""How near things stand to one another: for every quarter of a metre of the room how far away the nearest surface is, up to two metres. The room's shader
(RoyalWardrobeLit.shader) looks from every point a little out into the room and upward and sees whether something stands there: so a shelf's back, the corner of a chest, the
wall behind a pillar and what lies under a gallery are as dark as they are in the concept art. The lamps hang by the hundred and hardly any casts a shadow, and the bounced
light (bounce.py) knows whole metres only: without this everything is lit alike and the room looks flat.

A second picture leaves the polished floors themselves out: along it the shader follows what a floor mirrors until something stands there, and shows that thing's own
light (shown(), from what bounce.py found): cupboards, clothes and candles come back from the polish, as in the concept art, not the vault everywhere.

    python corners.py         <work>/game/corners.npz, and <work>/game/look/corners.jpg to look at; half a minute

What moves (contact.DRIVEN) is left out: its shade would stay behind.
"""

import time

import numpy as np
import lamps as Lamps
import quicklook as Q
from contact import DRIVEN
from grey import Grey
from numba import njit
from scipy.ndimage import distance_transform_edt
from where import out

CELL, FAR = 0.25, 2.04  # metres; FAR: 255 in the picture
LOW, COUNT = np.array([-24.5, -0.5, -188.0]), (196, 124, 756)  # the first cell's corner; cells along x, y, z
STEP = 0.08  # so close together points are strewn on the surfaces
MIRRORS = ("floor", "marble_cream")  # the tiles that mirror (unity.POLISHED), where they lie level
LEVELS = (0.0, 7.2, 12.0, 16.8, 25.0)  # so high they lie
WIDE = 2  # so many cells of the first picture one of shown() is wide
FLAME = np.float32([1.3, 0.8, 0.36])  # what a flame and the glow round it make of the half metre they burn in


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


def shown():
    """what every half metre of the room looks like in the lamps' light of now, the lit side of a board before its dark one: (z, y, x, 3)"""
    z, (nx, ny, nz) = np.load(out("shown.npz")), (n // WIDE for n in COUNT)
    c = 0.0
    for look, now, then in zip(z["looks"], z["kinds"], z["made"]):
        c = c + look.astype(np.float32) * (Lamps.power(str(now)) / then).astype(np.float32)
    mid, size, floor = z["mid"], z["size"], (z["n"][:, 1] > 0.9) & (np.abs(z["mid"][:, 1:2] - np.float32(LEVELS)).min(1) < 0.06)
    flames = [s.P @ turn.T + at for name, book, turn, at in Q.rows(Grey()) for k, s in Q.copy(book, name, "far") or [] if k == "flame"]
    flames = np.concatenate(flames).mean(1) + (0, 0.1, 0)
    mid, c = np.concatenate([mid[~floor], flames]), np.concatenate([c[~floor], np.tile(FLAME, (len(flames), 1))])
    w = np.concatenate([size[~floor] * (0.02 + c[: len(c) - len(flames)].mean(1)), np.full(len(flames), 1e3)])
    i = np.floor((mid - LOW) / (CELL * WIDE)).astype(int)
    ok = ((i >= 0) & (i < (nx, ny, nz))).all(1)
    cell, c, w = ((i[:, 2] * ny + i[:, 1]) * nx + i[:, 0])[ok], c[ok], w[ok]
    much = np.bincount(cell, w, nx * ny * nz)
    a = np.stack([np.bincount(cell, w * c[:, k], nx * ny * nz) for k in range(3)], -1) / np.maximum(much, 1e-12)[:, None]
    # empty cells take the nearest full one's light: what is met may lie at a cell's edge
    a, full = a.reshape(nz, ny, nx, 3).astype(np.float32), much.reshape(nz, ny, nx) > 0
    far, at = distance_transform_edt(~full, return_indices=True)
    return a[tuple(at)] * (far < 3)[..., None]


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
    np.savez(out("corners.npz"), near=apart(), past=past, low=LOW, cell=CELL, far=FAR)
    print("corners.npz: %.0f s" % (time.time() - t), flush=True)


if __name__ == "__main__":
    main()

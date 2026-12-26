"""How near things stand to one another: for every quarter of a metre of the room how far away the nearest surface is, up to two metres. The room's shader
(RoyalWardrobeLit.shader) looks from every point a little out into the room and upward and sees whether something stands there: so a shelf's back, the corner of a chest, the
wall behind a pillar and what lies under a gallery are as dark as they are in the concept art. The lamps hang by the hundred and hardly any casts a shadow, and the bounced
light (bounce.py) knows whole metres only: without this everything is lit alike and the room looks flat.

    python corners.py         <work>/game/corners.npz, and <work>/game/look/corners.jpg to look at; half a minute

What moves (contact.DRIVEN) is left out: its shade would stay behind.
"""

import time

import numpy as np
import quicklook as Q
from contact import DRIVEN
from grey import Grey
from numba import njit
from scipy.ndimage import distance_transform_edt
from where import out

CELL, FAR = 0.25, 2.04  # metres; FAR: 255 in the picture
LOW, COUNT = np.array([-24.5, -0.5, -188.0]), (196, 124, 756)  # the first cell's corner; cells along x, y, z
STEP = 0.08  # so close together points are strewn on the surfaces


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


def main():
    t = time.time()
    P = Q.scene(Grey(), np.zeros(3), far=True, keep=lambda name, at: not name.startswith(DRIVEN))[0]
    nx, ny, nz = COUNT
    sums, n = np.zeros((nz, ny, nx, 3), np.float32), np.zeros((nz, ny, nx), np.int32)
    _strewn(P.astype(np.float64), STEP, LOW, CELL, nx, ny, nz, sums, n)
    print("%d triangles, %.1f %% of the cells hold a surface: %.0f s" % (len(P), 100 * (n > 0).mean(), time.time() - t), flush=True)
    at = distance_transform_edt(n == 0, return_distances=False, return_indices=True)
    d = _apart(at, sums, n, LOW, CELL, FAR)
    np.savez(out("corners.npz"), near=d, low=LOW, cell=CELL, far=FAR)
    print("corners.npz: %.0f s" % (time.time() - t), flush=True)


if __name__ == "__main__":
    main()

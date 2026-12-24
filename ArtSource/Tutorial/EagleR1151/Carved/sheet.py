"""The eagle's texture sheet (R1151): main's own (R1105) untouched, with the moving parts' colours in its free strip at the right edge."""

import os
import numpy as np
from PIL import Image
from scipy import ndimage as nd
from scipy.spatial import cKDTree
import numba
import work

N = 2048
X0, X1 = 2002, 2046  # the free strip, px
ROWS = {
    "iris": (8, 520),
    "lid": (540, 668),
    "ring": (690, 740),
    "mouth": (760, 890),
    "tongue": (905, 965),
    "lip": (985, 1045),
    "brown": (1065, 1321),
}  # px from the top
IRIS_TO = 100.0  # degrees from the pupil's middle at the iris strip's end


def at(name, t, side=0.5):
    """The sheet's (u, v) in a strip: t 0..1 along it, side 0..1 across."""
    a, b = ROWS[name]
    t, side = np.broadcast_arrays(np.asarray(t, float), np.asarray(side, float))
    return np.stack([(X0 + 3 + (X1 - X0 - 6) * np.clip(side, 0, 1)) / N, 1 - (a + 2 + (b - a - 4) * np.clip(t, 0, 1)) / N], -1)


@numba.njit(cache=True)
def texels(uv, n):
    """Which triangle covers each texel's middle, and where in it."""
    T = np.full((n, n), -1, np.int32)
    B = np.zeros((n, n, 3), np.float32)
    for i in range(len(uv)):
        xa, ya, xb, yb, xc, yc = (
            uv[i, 0, 0] * n - 0.5,
            (1 - uv[i, 0, 1]) * n - 0.5,
            uv[i, 1, 0] * n - 0.5,
            (1 - uv[i, 1, 1]) * n - 0.5,
            uv[i, 2, 0] * n - 0.5,
            (1 - uv[i, 2, 1]) * n - 0.5,
        )
        d = (yb - yc) * (xa - xc) + (xc - xb) * (ya - yc)
        if abs(d) < 1e-12:
            continue
        for y in range(max(0, int(np.floor(min(ya, yb, yc)) - 1)), min(n - 1, int(np.ceil(max(ya, yb, yc)) + 1)) + 1):
            for x in range(max(0, int(np.floor(min(xa, xb, xc)) - 1)), min(n - 1, int(np.ceil(max(xa, xb, xc)) + 1)) + 1):
                p = ((yb - yc) * (x - xc) + (xc - xb) * (y - yc)) / d
                q = ((yc - ya) * (x - xc) + (xa - xc) * (y - yc)) / d
                r = 1 - p - q
                m = min(p, q, r)
                if m >= -1e-6 or (T[y, x] < 0 and m > -0.25):
                    T[y, x] = i
                    B[y, x, 0] = p
                    B[y, x, 1] = q
                    B[y, x, 2] = r
    return T, B


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    return np.asarray(a) * (1 - t[..., None]) + np.asarray(b) * t[..., None]


def strips(C, Nm, M):
    """Paints the free strip: colour, normal (flat), metal and smoothness."""
    Nm[:1330, X0 - 2 :] = (128, 128, 255)

    def put(name, col, metal, smooth):
        a, b = ROWS[name]
        h, w = b - a, X1 - X0
        c = np.broadcast_to(col(np.linspace(0, 1, h)[:, None] * np.ones(w), np.linspace(0, 1, w)[None] * np.ones((h, 1))), (h, w, 3))
        C[a:b, X0:X1] = (np.clip(c, 0, 1) * 255 + 0.5).astype(np.uint8)
        C[a - 2 : a, X0:X1], C[b : b + 2, X0:X1] = C[a, X0:X1], C[b - 1, X0:X1]
        M[a - 2 : b + 2, X0 - 2 :, 0] = int(metal * 255)
        M[a - 2 : b + 2, X0 - 2 :, 3] = int(smooth * 255)
        C[a - 2 : b + 2, X1:] = C[a - 2 : b + 2, X1 - 1 : X1]
        C[a - 2 : b + 2, X0 - 2 : X0] = C[a - 2 : b + 2, X0 : X0 + 1]

    rng = np.random.default_rng(5)
    streak = np.interp(np.arange(X1 - X0), np.arange(0, X1 - X0, 2.0), rng.uniform(-1, 1, len(np.arange(0, X1 - X0, 2.0))))

    def iris(t, s):
        a = t * IRIS_TO
        st = streak[(s * (X1 - X0 - 1)).astype(int)]  # (s 0 above, 1 below)
        amber = mix((0.80, 0.43, 0.055), (0.97, 0.66, 0.13), smoothstep(0.15, 0.95, s) * (1 - smoothstep(38, 52, a) * 0.55))
        amber = amber * (1 + 0.07 * st * smoothstep(27, 34, a) * (1 - smoothstep(44, 56, a)))[..., None]
        amber = mix(amber, (0.47, 0.21, 0.035), smoothstep(44, 60, a) * 0.8)
        amber = mix((0.30, 0.13, 0.02), amber, smoothstep(25.5, 30.5, a))  # (darker to its edge, and close round the pupil)
        return mix((0.050, 0.026, 0.014), amber, smoothstep(24.6, 25.8, a))

    put("iris", iris, 0.0, 0.82)
    put(
        "lid",
        lambda t, s: mix((0.13, 0.065, 0.03), mix((0.80, 0.56, 0.34), (0.94, 0.72, 0.48), smoothstep(0.10, 0.6, t)), smoothstep(0.045, 0.075, t)),
        0.0,
        0.42,
    )
    put("ring", lambda t, s: mix((0.13, 0.065, 0.03), (0.05, 0.025, 0.012), t), 0.0, 0.35)
    put("mouth", lambda t, s: mix((0.50, 0.085, 0.055), (0.12, 0.015, 0.012), smoothstep(0.05, 0.9, t)), 0.0, 0.45)
    put("tongue", lambda t, s: mix((0.86, 0.30, 0.22), (0.55, 0.10, 0.08), smoothstep(0.2, 1, t)), 0.0, 0.55)
    put("lip", lambda t, s: mix((0.94, 0.62, 0.08), (0.62, 0.34, 0.03), t), 1.0, 0.62)
    put("brown", lambda t, s: np.array((0.49, 0.235, 0.075)) * (0.16 + 1.0 * t)[..., None], 0.0, 0.376)


def clean(C, M, eyes):
    """The smears of the painted eyes' outline left on the skin round them: the feathers' cream instead."""
    d = np.load(work.at("cut2.npz"))
    v, f, uv, tag = d["v"], d["f"], d["uv"], d["tag"]
    c = v[f].mean(1)
    near = np.zeros(len(f), bool)
    for e in eyes:
        near |= np.linalg.norm(c - (e.c + e.axis * 0.118), axis=1) < 0.20
    near &= ~np.isin(tag, (30, 31))
    T, B = texels(uv[near], N)
    ok = T >= 0
    ids = np.nonzero(near)[0]
    ys, xs = np.nonzero(ok)
    P = (v[f[ids[T[ok]]]] * B[ok][..., None]).sum(1)
    col = C[ys, xs].astype(float) / 255
    dist = np.full(len(P), 9.0)
    for e in eyes:
        q = P - e.c
        r = np.linalg.norm(q, axis=1)
        a = np.arccos(np.clip(q @ e.axis / r, -1, 1))
        dist = np.minimum(dist, np.where((r < 0.20) & (r > 0.09), np.maximum((a - e.half) * 0.118, 0), 9.0))
    hi, lo = col.max(1), col.min(1)
    sat = (hi - lo) / np.maximum(hi, 1e-6)
    gold = M[ys, xs, 0] > 60
    cream = (hi > 0.80) & (sat < 0.62) & (sat > 0.25) & ~gold
    zone = (dist < 0.024) & ~gold
    bad = zone & ~cream
    # a texel beside a bad one is half bad itself
    g = np.zeros((N, N), bool)
    g[ys[bad], xs[bad]] = True
    g = nd.binary_dilation(g, iterations=2)
    bad = zone & g[ys, xs]
    good = cream & ~g[ys, xs] & (dist < 0.06)
    t = cKDTree(P[good])
    dd, ii = t.query(P[bad], k=24)
    w = 1 / (dd + 0.004) ** 2
    new = (col[good][ii] * w[..., None]).sum(1) / w.sum(1)[:, None]
    C[ys[bad], xs[bad]] = (new * 255 + 0.5).astype(np.uint8)
    M[ys[bad], xs[bad], 0] = 0
    m = M[ys[good], xs[good], 3]
    M[ys[bad], xs[bad], 3] = np.median(m)
    print("smears", bad.sum(), "of", zone.sum(), "smoothness of the cream", np.median(m) / 255)


def main():
    from faces_cut import Eye

    I = {p: np.array(Image.open(os.path.join(work.SOURCE, f"TU_EagleCarved_{p}.png"))) for p in ("BaseColor", "Normal", "MetalSmooth")}
    C, Nm, M = I["BaseColor"], I["Normal"], I["MetalSmooth"]
    clean(C[..., :3], M, [Eye("L"), Eye("R")])
    strips(C[..., :3], Nm[..., :3], M)
    for p, x in I.items():
        Image.fromarray(x).save(os.path.join(work.SHEET, f"TU_EagleCarved_{p}.png"), compress_level=3)


if __name__ == "__main__":
    main()

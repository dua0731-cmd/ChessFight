"""The grain of the stone: the soft light and dark of the ordered picture of slabs, laid over the generated wall, towers and gate and over the floors.

The generated pieces are nearly plain. Measured on the same stones from the same place, a stone's face in the concept differs by one and a half to three
percent of its light from spot to spot, ours by a third of one: in the shade, where nothing else draws it, that looks like plaster (12-25). So every spot of
their pictures gets the clouds of the picture that was ordered as this castle's stone, at their true size on the stone, and every stone a shade of its own.
Nothing is painted here: the rules only say which spot of the ordered picture lies where. The pieces' own pictures stay as they were generated;
place.pictures lays the grain on them, and export.py takes it from there.
"""

import numpy as np
import paving
from ground import linear, srgb8

ACROSS = 5.0  # metres: how large the ordered picture lies on the stone
CELL = 0.46  # metres: one look at a cloudless piece of a slab reaches so far; three mix at every spot, so that no repeat shows
LIGHT, HUE = 1.3, 0.5  # how strong its light and dark and its turn to orange are against the ordered picture's own (tried beside the concept; with all of
# its orange a white stone looks stained, and dy wants it whiter and greyer than the concept)
SHADE = 0.03  # how far a whole stone is lighter or darker than its neighbours
LIES = {"wall": "wall", "tower": "tower", "rook": "tower", "gate": "gate", "floor": "floor", "board light": "board", "board dark": "board"}
EYE = np.array([0.2126, 0.7152, 0.0722], np.float32)


def clouds(slabs):
    """the slabs of the ordered picture without their edges: how far every spot is from the slab's mean, in logarithms, light and hue apart"""
    out = []
    for c in paving.CLOUDS:
        p, q, s, t = (np.array(c) * len(slabs) + (16, -16, 16, -16)).astype(int)
        c = np.log(linear(slabs[s:t, p:q]))
        light = np.log(np.exp(c) @ EYE)[..., None]
        hue = c - light
        out.append(((light - light.mean()) * LIGHT + (hue - hue.mean((0, 1))) * HUE).astype(np.float32))
    return out, len(slabs) / ACROSS


def field(looks, dots, u, v, seed):
    """the clouds over a plane (u, v in metres): a grid of triangles, at each of its corners a look at another place of another slab"""
    a, b = (u - v / np.sqrt(3)) / CELL, v * 2 / np.sqrt(3) / CELL
    ia, ib = np.floor(a).astype(np.int64), np.floor(b).astype(np.int64)
    fa, fb = a - ia, b - ib
    up = fa + fb < 1
    out, W = np.zeros((*u.shape, 3), np.float32), np.zeros(u.shape, np.float32)
    for i, j, t in (
        (np.where(up, ia, ia + 1), np.where(up, ib, ib + 1), np.where(up, 1 - fa - fb, fa + fb - 1)),
        (np.where(up, ia + 1, ia), np.where(up, ib, ib + 1), np.where(up, fa, 1 - fa)),
        (np.where(up, ia, ia + 1), np.where(up, ib + 1, ib), np.where(up, fb, 1 - fb)),
    ):
        q = (i * 73856093 ^ j * 19349663 ^ seed * 83492791) & 0x7FFFFFFF
        r = [((q * m) % 1000003) / 1000003 for m in (48271, 69621, 40692, 30011, 26641)]
        du, dv = u - (i + j / 2) * CELL, v - j * CELL * np.sqrt(3) / 2  # from the corner
        w = np.clip(t, 0, 1).astype(np.float32) ** 3
        of = (r[2] * len(looks)).astype(int)
        for k, pic in enumerate(looks):
            m = of == k
            if not m.any():
                continue
            h, l = pic.shape[:2]
            rx, ry = CELL * dots, CELL * dots * np.sqrt(3) / 2
            x = rx + r[0][m] * max(l - 1 - 2 * rx, 0) + du[m] * dots * np.where(r[3][m] < 0.5, -1, 1)
            y = ry + r[1][m] * max(h - 1 - 2 * ry, 0) + dv[m] * dots * np.where(r[4][m] < 0.5, -1, 1)
            out[m] += w[m, None] * pic[y.round().astype(int).clip(0, h - 1), x.round().astype(int).clip(0, l - 1)]
        W += w * w
    return out / np.sqrt(np.maximum(W, 1e-12))[..., None]


def told(soups, n):
    """where on the piece every dot of its picture (n x n) lies -> (points, normals, which stone, whether any triangle holds it); the first soup that has a
    dot tells. soups: [(soup, stone)], stone: a function of points -> whole numbers"""
    P, N = np.zeros((n, n, 3), np.float32), np.zeros((n, n, 3), np.float32)
    stone, done = np.zeros((n, n), np.int64), np.zeros((n, n), bool)
    for s, which in soups:
        uv = s.UV - np.floor(s.UV.mean(1, keepdims=True))
        q = np.stack([uv[..., 0], 1 - uv[..., 1]], -1) * n - 0.5
        new = np.zeros((n, n), bool)
        for t in range(len(s)):
            c = q[t]
            x0, y0 = np.floor(c.min(0)).astype(int).clip(0, n - 1)
            x1, y1 = np.ceil(c.max(0)).astype(int).clip(0, n - 1)
            (ax, ay), (bx, by) = c[1] - c[0], c[2] - c[0]
            d = ax * by - ay * bx
            if abs(d) < 1e-9:
                continue
            x, y = np.arange(x0, x1 + 1)[None] - c[0, 0], np.arange(y0, y1 + 1)[:, None] - c[0, 1]
            f, g = (x * by - y * bx) / d, (y * ax - x * ay) / d
            k = (f >= -0.01) & (g >= -0.01) & (f + g <= 1.01) & ~done[y0 : y1 + 1, x0 : x1 + 1]
            if not k.any():
                continue
            w = np.stack([1 - f - g, f, g], -1)[k]
            P[y0 : y1 + 1, x0 : x1 + 1][k], N[y0 : y1 + 1, x0 : x1 + 1][k] = w @ s.P[t], w @ s.N[t]
            new[y0 : y1 + 1, x0 : x1 + 1] |= k
        stone[new] = which(P[new])
        done |= new
    return P, N, stone, done


def stones(name, piece):
    """[(soup, stone)] (told) of a prepared piece, its near stones first; the floor's and the board's are the stones as large as they lie there"""
    out = []

    def add(s, which=lambda p: np.zeros(len(p), np.int64)):
        out.append((s, lambda p, k=64 * len(out): k + which(p)))

    if name == "floor":
        k, at = paving.WIDE / paving.COURSE, paving.PLACES
        for i, long in enumerate(paving.LONG):
            add(paving.quads(np.array([[0, long * k]]), np.array([[0, paving.WIDE]]), at[i : i + 1, [0, 2]], at[i : i + 1, [1, 3]], 0.0))
    elif name == "board":
        for look in range(4):
            add(paving.square(4.0 * look, 0.0, paving.SQUARE, 0.0, look))
    elif name == "gate":
        for s in (piece["soup"], piece["far"]):
            add(s)
    for parts in (piece["parts"], piece["far"]) if name in ("wall", "tower") else ():
        if name == "wall":
            for key in ("courses", "foot", "collar"):
                for r in parts[key]:
                    add(r.s, lambda p, j=r.joints: np.searchsorted(j, p[:, 0]))
            for m in parts["merlons"]:
                add(m)
        else:
            for s, _, j in parts["courses"]:
                j = np.sort(np.asarray(j) % (2 * np.pi))
                add(s, lambda p, j=j: np.searchsorted(j, np.arctan2(p[:, 0], p[:, 2]) % (2 * np.pi)) % len(j))
            add(parts["foot"])
            add(parts["crown"])
    return out


def grain(name, piece, n, looks, dots, seed):
    """-> by how much every dot of the piece's picture (n x n) is to be multiplied"""
    from scipy.ndimage import distance_transform_edt

    P, N, stone, done = told(stones(name, piece), n)
    p, m = P[done], np.abs(N[done])
    m = (m / np.maximum(np.linalg.norm(m, axis=1, keepdims=True), 1e-6)) ** 6
    m /= m.sum(1, keepdims=True)
    out = np.zeros((len(p), 3), np.float32)
    for axis, (u, v) in enumerate(((2, 1), (0, 2), (0, 1))):  # seen from the side, from above, from the front; round a corner they pass into each other
        k = m[:, axis] > 0.004
        off = stone[done][k] * 7.31  # every stone lies elsewhere on the clouds
        out[k] += m[k, axis, None] * field(looks, dots, p[k, u] + off, p[k, v] + off * 0.37, seed + axis)
    out /= np.sqrt((m**2).sum(1))[:, None]
    if name != "gate":  # its stones are not told apart
        out += (np.random.default_rng(seed).uniform(-1, 1, stone.max() + 1) * SHADE)[stone[done]][:, None]
    whole = np.zeros((n, n, 3), np.float32)
    whole[done] = out
    return np.exp(whole[tuple(distance_transform_edt(~done, return_distances=False, return_indices=True))])


def over(pics, have, slabs):
    """pics: material -> (colour, normal) -> the same with the grain on the stone. have: the prepared pieces, slabs: the ordered picture (h, w, 3), bytes"""
    looks, dots = clouds(slabs)
    size = {n: len(pics[m][0]) for m, n in LIES.items()}
    made = {n: grain(n, have.get(n), size[n], looks, dots, 11 + 3 * i) for i, n in enumerate(("wall", "tower", "gate", "floor", "board"))}
    return {n: (srgb8(linear(c) * made[LIES[n]]), k) if n in LIES else (c, k) for n, (c, k) in pics.items()}

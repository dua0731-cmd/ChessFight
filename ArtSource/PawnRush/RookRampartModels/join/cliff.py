"""The rocks along land.py's lines, out of three generated slices of cliff, and the bushes on the meadows, out of two generated groups.

    python3 cliff.py <folder of cliff1..3.glb and bush1..2.glb> <where the parts go>        writes rock.pkl and bush.pkl

A slice is some thirty metres of cliff, a row of five to eight columns with a flat top, foot, back and ends. Three of them and their mirror pictures are laid
end to end, never the same one twice running; each is bent along its line, stretched from the rock's foot to the turf, a little longer or shorter and a little
nearer or farther out than its neighbours, so that their ends read as one more column. Three columns of the third slice have a head hanging over them, which
from across the river read as a row of knobs: that slice is laid anew out of its other columns (anew). Nothing here is a shape of our own: the rules only cut,
bend and lay.
"""

import os
import pickle
import sys

import land as LA
import light as L
import numpy as np
import soup as S
from build import capped, joined

LONG, LAP, VARY = 30.0, 0.8, 0.14  # a slice's length; how far two of them run into each other; how much longer or shorter one is laid
OUT, DROP = 0.9, 0.25  # the columns' fronts stand so far out of the line, before the turf's edge; their flat tops lie so far under it
FRONT = 75  # three of four columns stand no farther out than that
TRIS, FAR = 4200, 0.36  # triangles of a slice; what is left of them in the far copy
BUSH = (9.0, 6.0)  # how long the two groups of bushes are
BUSH_TRIS = 900
SLOPES = 14  # so many clumps of bushes stand on the slopes beyond the river
ORDER = ((0, 0), (1, 0), (0, 1), (1, 1), (2, 0), (1, 0), (0, 0), (1, 1), (0, 1), (2, 1))  # which slice, mirrored
HEADS = 2  # the slice with the overhanging heads
# its columns without one, from cleft to cleft or to the slice's end, as they are laid anew: from, to (metres along it), mirrored, how much wider, how far back
PLAIN = ((-15.0, -7.6, 0, 1.08, 0.0), (-3.3, 3.2, 0, 0.95, 0.15), (12.05, 15.0, 1, 1.35, -0.2), (-3.3, 3.2, 1, 1.18, 0.0), (-15.0, -7.6, 1, 0.92, 0.2))


# ---------------------------------------------------------------- from the generated models


def turned(s, deg):
    M = S.turn(deg).astype(np.float32)
    return S.Soup(s.P @ M.T, s.N @ M.T, s.UV)


def lengthwise(s):
    """a long block turned so that it lies along x and its rough side, not its flat back, looks at the viewer"""
    q = s.P.reshape(-1, 3)[:, [0, 2]].astype(float)
    q -= q.mean(0)
    a = np.linalg.eigh(q.T @ q)[1][:, 1]
    s = turned(s, np.degrees(np.arctan2(a[1], a[0])))

    def back(t):
        """the side turned away from the viewer: (how rough it is, how far it is turned out of x)"""
        D, x, y = S.front(turned(t, 180), np.ptp(t.box(), 0)[0] / 200)
        k = np.isfinite(D) & (np.abs(x) < 0.4 * np.ptp(x))[None] & (np.abs(y - y.mean()) < 0.35 * np.ptp(y))[:, None]
        X, d = np.broadcast_to(x, D.shape)[k], D[k]
        for _ in range(4):
            f = np.polyfit(X, d, 1)
            off = np.abs(d - np.polyval(f, X))
            i = off <= np.percentile(off, 80)
            X, d = X[i], d[i]
        return np.std(D[k] - np.polyval(f, np.broadcast_to(x, D.shape)[k])), np.degrees(np.arctan(f[0]))

    s = min((s, turned(s, 180)), key=lambda t: back(t)[0])
    return turned(s, -back(s)[1]) if abs(back(turned(s, -back(s)[1]))[1]) < abs(back(turned(s, back(s)[1]))[1]) else turned(s, back(s)[1])


def smoothed(v, n):
    """a line without its outliers, its gaps filled"""
    k = np.isfinite(v)
    v = np.interp(np.arange(len(v)), np.flatnonzero(k), v[k])
    p = np.pad(v, n, "edge")
    v = np.median(np.lib.stride_tricks.sliding_window_view(p, 2 * n + 1), 1)
    p = np.pad(v, n, "edge")
    return np.lib.stride_tricks.sliding_window_view(p, 2 * n + 1).mean(1)


def held(v, n):
    """a line whose last n values at both ends are the ones just inside: where a slice's end slopes, its silhouette does not tell how level it stands"""
    v = v.copy()
    v[:n], v[-n:] = v[n], v[-n - 1]
    return v


def forward(s, D, x, front):
    """an end column that stands far behind the others is brought up to them, so that no gap opens beside the next slice"""

    def f(p):
        q = p.copy()
        for side in (-1, 1):
            d = D[:, side * x > x.max() - 2.5]
            back = min(0.0, float(np.median(d[np.isfinite(d)])) - front + 0.5)
            q[:, 2] -= back * (1 - LA.soft((x.max() - side * p[:, 0] - 2.5) / 3.5))
        return q

    return s.moved(f)


def level(s):
    """LONG metres long, its foot and its top level, the columns' fronts below the top at z = 0 -> (soup, how high it is, how deep the clefts go)"""
    lo, hi = s.box()
    k = LONG / (hi[0] - lo[0])
    s = S.Soup(((s.P - np.array([(lo[0] + hi[0]) / 2, lo[1], 0], np.float32)) * k).astype(np.float32), s.N, s.UV)
    px = 0.1
    D, x, y = S.front(s, px)
    k = np.isfinite(D)
    end = int(1.2 / px)
    top = smoothed(held(np.where(k.any(0), y[k.argmax(0)], np.nan), end), 9)
    foot = smoothed(held(np.where(k.any(0), y[len(y) - 1 - k[::-1].argmax(0)], np.nan), end), 9)
    high = float(np.median(top - foot))
    print("   top crooked by %.2f, foot by %.2f, %.1f m high" % (np.ptp(top), np.ptp(foot), high))

    def straight(p):
        q = p.copy()
        a, b = np.interp(p[:, 0], x, foot), np.interp(p[:, 0], x, top)
        q[:, 1] = (p[:, 1] - a) * high / (b - a)
        return q

    s = s.moved(straight)
    D, x, y = S.front(s, px)
    seen = lambda a, b: (lambda d: d[np.isfinite(d)])(D[(y > a * high) & (y < b * high)][:, end:-end])  # noqa: E731
    front = float(np.percentile(seen(0.75, 0.93), FRONT))
    s = forward(s, D[(y > 0.1 * high) & (y < 0.93 * high)], x, front)
    D, x, y = S.front(s, px)
    deep = float(seen(0.02, 0.985).min()) - front - 0.05
    print("   the fronts below the top within %.2f..%.2f of 0, the lower blocks out to %.2f, the clefts to %.2f" % (*(np.percentile(seen(0.75, 0.93), (5, 95)) - front), seen(0, 1).max() - front, deep))
    return S.Soup(s.P - np.array([0, 0, front], np.float32), s.N, s.UV), high, deep


def together(models, apart):
    """several models as one soup, one above the other, with one picture; `apart`: metres between two feet"""
    from PIL import Image

    size = max(max(m[1].size) for m in models)
    pic = Image.new("RGB", (size * len(models), size))
    out = []
    for i, (s, p) in enumerate(models):
        pic.paste(p.convert("RGB").resize((size, size), Image.LANCZOS), (i * size, 0))
        uv = np.stack([(s.UV[..., 0].clip(0, 1) + i) / len(models), s.UV[..., 1].clip(0, 1)], -1)
        out.append(S.Soup(s.P + np.array([0, i * apart, 0], np.float32), s.N, uv.astype(np.float32)))
    P, N, UV = (np.concatenate([getattr(s, a) for s in out]) for a in ("P", "N", "UV"))
    return S.Soup(P, N, UV), pic


def rocks(paths, size=2048):
    models, highs = [], []
    for p in paths:
        s, pic = S.load(p)
        print(os.path.basename(p), len(s), "triangles, picture", pic["base"].size)
        s, high, deep = level(lengthwise(s))
        models.append((s.cut(2, deep, 1).cut(1, 0.1, 1), pic["base"]))
        highs.append(high)
    apart = 2 * LONG
    s, *pics = L.lighten(*together(models, apart), TRIS * len(models), size, reach=0.25, again=1.0)
    part = lambda s, i: S.Soup(*(lambda q: (q.P - np.array([0, i * apart, 0], np.float32), q.N, q.UV))(s.pick(np.abs(s.P[:, :, 1].mean(1) - i * apart - LONG / 4) < LONG)))  # noqa: E731
    parts = [part(s, i) for i in range(len(models))]
    return dict(parts=parts, far=[L.half(p, FAR, weld=2e-3) for p in parts], high=highs, pics=pics, tris=len(s))


def bushes(paths, size=1024):
    models = []
    for p, long in zip(paths, BUSH):
        s, pic = S.load(p)
        q = s.P.reshape(-1, 3)[:, [0, 2]].astype(float)
        q -= q.mean(0)
        a = np.linalg.eigh(q.T @ q)[1][:, 1]
        s = turned(s, np.degrees(np.arctan2(a[1], a[0])))
        lo, hi = s.box()
        k = long / (hi[0] - lo[0])
        s = S.Soup(((s.P - np.array([(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2], np.float32)) * k).astype(np.float32), s.N, s.UV)
        print(os.path.basename(p), len(s), "triangles, %.1f x %.1f x %.1f m" % tuple(np.ptp(s.box(), 0)))
        models.append((s.cut(1, 0.12, 1), pic["base"]))
    apart = 20.0
    s, *pics = L.lighten(*together(models, apart), BUSH_TRIS * len(models), size, reach=0.12, again=0.5)
    low = s.P[:, :, 1].mean(1)
    parts = [S.Soup(q.P - np.array([0, i * apart, 0], np.float32), q.N, q.UV) for i in range(len(models)) for q in (s.pick((low > i * apart - 2) & (low < (i + 1) * apart - 2)),)]
    return dict(parts=parts, pics=pics, tris=len(s))


# ---------------------------------------------------------------- along the lines


def anew(s):
    """the slice with the heads out of its other columns, as long as before; they run 0.4 m into each other and are closed where they were cut out"""
    out, at = [], 0.0
    for a, b, mirror, wide, back in PLAIN:
        t = s.slab(0, a, b)
        c = t.P.mean(1)
        parts = [t]
        for x, side in ((a, -1), (b, 1)):
            if abs(x) < LONG / 2:
                near = np.argmin(np.abs(c[:, 0] - x) + 0.3 * np.abs(c[:, 1] - np.median(c[:, 1])))
                parts.append(capped(s, x, side, t.UV[near].mean(0)))
        t = joined(parts)
        t = S.Soup(t.P - np.array([(a + b) / 2, 0, 0], np.float32), t.N, t.UV)
        t = t.mirrored() if mirror else t
        w = (b - a) * wide
        out.append(t.moved(lambda p, m=at + w / 2, k=wide, z=back: p * [k, 1, 1] + [m, 0, -z]))
        at += w - 0.4
    long = at + 0.4
    return joined(out).moved(lambda p: (p - [long / 2, 0, 0]) * [LONG / long, 1, 1])


def lines(edges):
    """name -> (its line, how deep the rock goes, whether it is seen from close by)"""
    sides = lambda p, a, b: p[(p[:, 1] >= a) & (p[:, 1] <= b)]  # noqa: E731
    return {
        "lawn": (edges.lawn, LA.BED, True),
        "bailey west": (edges.bailey_west, LA.DITCH - 1.0, True),
        "bailey east": (edges.bailey_east, LA.DITCH - 1.0, True),
        "ridge": (edges.step, LA.BAILEY - 1.0, True),
        "ditch west": (sides(edges.west, 0, 160.0), LA.BED, True),
        "ditch east": (sides(edges.east, 0, 160.0), LA.BED, True),
        "river west": (sides(edges.west, 160.0, 999), LA.BED, False),
        "river east": (sides(edges.east, 160.0, 999), LA.BED, False),
        "far bank": (edges.far, LA.BED, False),
    }


def bent(s, high, line, a, b, low, out):
    """a slice laid from a to b (metres along the line), its foot at `low` or a metre under its top, its top DROP under the line's"""
    d, r = LA.length(line), LA.right(line)

    def f(p):
        u = a + (p[:, 0] / LONG + 0.5) * (b - a)
        x, z, top = (np.interp(u, d, line[:, i]) for i in range(3))
        n = np.stack([np.interp(u, d, r[:, i]) for i in (0, 1)], 1)
        n /= np.linalg.norm(n, axis=1, keepdims=True)
        on = u - u.clip(0, d[-1])  # beyond the line's ends straight on
        o = out + p[:, 2]
        t, foot = p[:, 1] / high, np.minimum(low, top - DROP - 1.0)
        return np.stack([x - n[:, 1] * on + n[:, 0] * o, foot + t * (top - DROP - foot), -(z + n[:, 0] * on + n[:, 1] * o)], 1)

    return s.moved(f)


def along(rock, name, line, low, near, seed):
    """-> {object: soup}, {object: soup of the far copy}"""
    r = np.random.default_rng(seed)
    line = LA.even(LA.rounded(line, 1.5), 0.5)
    long = LA.length(line)[-1]
    n = max(1, int(round(long / (LONG - LAP))))
    ends = np.concatenate([[0], np.cumsum(1 + r.uniform(-VARY, VARY, n))])
    ends *= long / ends[-1]
    start = [k for k in range(len(ORDER)) if 1 not in (ORDER[k][0], ORDER[(k + n - 1) % len(ORDER)][0])]  # the one with the deep clefts not at the ends
    at, whole, far = int(r.choice(start or [0])), {}, {}
    for i in range(n):
        which, mirror = ORDER[(at + i) % len(ORDER)]
        out = OUT + (0.35 if i % 2 else -0.2) + r.uniform(-0.15, 0.15)
        for src, into in ((rock["parts"], whole), (rock["far"], far)):
            if src is rock["parts"] and not near:
                continue
            s = src[which].mirrored() if mirror else src[which]
            into["rock %s %d" % (name, i + 1)] = bent(s, rock["high"][which], line, ends[i] - LAP / 2, ends[i + 1] + LAP / 2, low, out)
    return whole, far


def cliffs(rock, edges=None):
    """-> (near, far, always far): {object: [("rock", soup)]}. The first two have the same objects"""
    near, far, away = {}, {}, {}
    rock = dict(rock, **{k: [anew(s) if i == HEADS else s for i, s in enumerate(rock[k])] for k in ("parts", "far")})
    for k, (name, (line, low, close)) in enumerate(lines(edges or LA.Edges()).items()):
        a, b = along(rock, name, line, low, close, 100 + k)
        near.update(a)
        (far if close else away).update(b)
    packed = lambda d: {k: [("rock", s)] for k, s in d.items()}  # noqa: E731
    return packed(near), packed(far), packed(away)


def clump(r, x, z, size):
    """a large round group and one or two lower ones leaning on it, side by side as one sees them from the castle -> x, z, turn, size, which"""
    side = np.array([-(z - LA.CASTLE[1]), x - LA.CASTLE[0]])
    side /= np.linalg.norm(side)
    out = [(x, z, r.uniform(0, 2 * np.pi), size, 1)]
    first = r.choice((-1, 1))
    for way in (first, -first)[: 1 + (r.random() < 0.7)]:
        k, which = size * r.uniform(0.45, 0.65), int(r.random() < 0.5)
        a = r.uniform(-0.5, 0.5)
        go = np.array([[np.cos(a), -np.sin(a)], [np.sin(a), np.cos(a)]]) @ side * way
        d = BUSH[1] / 2 * size * 0.8 + BUSH[which] / 2 * k * 0.6
        # its long side lies along the row
        out.append((x + go[0] * d, z + go[1] * d, np.arctan2(go[1], go[0]) + r.uniform(-0.4, 0.4), k, which))
    return out


def places(edges, seed=8):
    """where the bushes stand, as in the concept: few clumps, large ones, on the slopes beyond the river and on the hills' crests -> x, z, turn, size, which"""
    r = np.random.default_rng(seed)
    line, away = edges.far, -LA.right(edges.far)
    spots = []
    for i in range(SLOPES):
        k = int((i + r.uniform(0.2, 0.8)) / SLOPES * len(line))
        spots.append((*(line[k, :2] + away[k] * r.uniform(*((24, 42), (70, 120))[i % 2])), r.uniform(1.9, 2.6)))
    for x, z, w, _ in LA.HILLS:
        far = np.hypot(x - LA.CASTLE[0], z - LA.CASTLE[1])
        if far < 750:
            a, d = r.uniform(0, 2 * np.pi), r.uniform(0.05, 0.3) * w
            spots.append((x + np.cos(a) * d, z + np.sin(a) * d, r.uniform(2.6, 3.4) if far < 350 else r.uniform(4.0, 5.5)))
    out, middles = [], []
    for x, z, size in spots:
        clear = LA.nearest(np.array([x]), np.array([z]), edges.banks())[0][0] > 6 + 6 * size and not LA.inside(np.array([[x, z]]), edges.hole())[0]
        if clear and not (z > 150 and abs(x) < 110) and all(np.hypot(x - a, z - b) > 45 for a, b in middles):
            middles.append((x, z))
            out += clump(r, x, z, size)
    return out


def bushland(bush, edges=None):
    """-> {object: [("bush", soup)]}: the bushes of every quarter of the meadows as one"""
    edges = edges or LA.Edges()
    out = {}
    round_ = np.linspace(0, 2 * np.pi, 8, endpoint=False)
    for x, z, a, k, which in places(edges):
        s = bush["parts"][which]
        c, q = np.cos(a), np.sin(a)
        M = np.array([[c, 0, q], [0, 1, 0], [-q, 0, c]], np.float32)
        y = LA.height(edges, x + np.cos(round_) * BUSH[which] * 0.4 * k, z + np.sin(round_) * BUSH[which] * 0.4 * k).min()  # no side of it hangs over the slope
        t = S.Soup((s.P * k) @ M.T + np.array([x, y - 0.3 * k, -z], np.float32), s.N @ M.T, s.UV)
        name = "bushes " + ("north" if z > 110 else "south" if z < 0 else "middle") + (" west" if x < 0 else " east")
        out[name] = out[name] + t if name in out else t
    return {k: [("bush", s)] for k, s in out.items()}


if __name__ == "__main__":
    src, to = sys.argv[1:3]
    for name, made in (("rock", lambda: rocks([os.path.join(src, "cliff%d.glb" % i) for i in (1, 2, 3)])), ("bush", lambda: bushes([os.path.join(src, "bush%d.glb" % i) for i in (1, 2)]))):
        made = made()
        with open(os.path.join(to, name + ".pkl"), "wb") as f:
            pickle.dump(made, f)
        print(name, made["tris"], "triangles")

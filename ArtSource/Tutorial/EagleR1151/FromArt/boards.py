"""Whole boards out of the spread wing: every long feather, covert and the arm as a closed solid with a front, a back and a rounded rim."""
import numpy as np
from scipy import ndimage as nd
import page as PG, feathers as FE

class Frame:
    """A piece's own axes on the page: a along it from its root, b across it (to the trailing side)."""
    def __init__(s, o, deg):
        s.o, s.deg = np.array(o, float), float(deg); r = np.radians(deg)
        s.t, s.n = np.array([np.cos(r), np.sin(r)]), np.array([-np.sin(r), np.cos(r)])
    def page(s, a, b): return s.o + np.asarray(a)[..., None] * s.t + np.asarray(b)[..., None] * s.n
    def local(s, p): d = np.asarray(p, float) - s.o; return d @ s.t, d @ s.n

def sample(img, p, order=1, mode="nearest"):
    q = [p[..., 1], p[..., 0]]
    if img.ndim == 2: return nd.map_coordinates(img.astype(float), q, order=order, mode=mode)
    return np.stack([nd.map_coordinates(img[..., k].astype(float), q, order=order, mode=mode) for k in range(img.shape[2])], -1)

def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

class Board:
    """name; frame; L its length; W half the sprite's width; lo, hi: the rim on both sides for every a (points); rgb, h: [front, back] sprites (L+1, 2W+1)."""
    def __init__(s, name, frame, L, W): s.name, s.frame, s.L, s.W = name, frame, int(np.ceil(L)), int(W); s.rgb, s.h = [None, None], [None, None]
    def grid(s): return np.meshgrid(np.arange(s.L + 1.0), np.arange(-s.W, s.W + 1.0), indexing="ij")
    def rim(s, mask):
        """The outline from a mask of the sprite: one stretch across for every a."""
        lo, hi = np.full(s.L + 1, np.nan), np.full(s.L + 1, np.nan)
        for i in range(s.L + 1):
            j = np.nonzero(mask[i])[0]
            if len(j): lo[i], hi[i] = j[0] - s.W - .5, j[-1] - s.W + .5
        ok = ~np.isnan(lo); x = np.arange(s.L + 1.0)
        s.lo, s.hi = np.interp(x, x[ok], lo[ok]), np.interp(x, x[ok], hi[ok])
    def edge(s):
        """How far a sprite's point lies inside the rim (0 on it)."""
        a, b = s.grid(); m = (b > s.lo[:, None]) & (b < s.hi[:, None]); m[-1] = False
        return nd.distance_transform_edt(np.pad(m, 1))[1:-1, 1:-1], m
    def at(s, img, a, b): return nd.map_coordinates(img, [np.asarray(a, float), np.asarray(b, float) + s.W], order=1, mode="nearest")

# ---------------------------------------------------------------------------------------------------- made-up heights, until the model is there
MIRROR = {0: 48.0}                                # how far past its last covered row a feather's wood is mirrored into its hidden root
THICK = {"F": 17.0, "C": 29.0, "A": 44.0}          # half a board's thickness (points)
ROUND = {"F": 15.0, "C": 20.0, "A": 30.0}          # how wide its rim is rounded

def pillow(d, r): return np.sqrt(np.clip(1 - np.clip(1 - d / r, 0, 1) ** 2, 0, 1))

def long_feathers(front, back, mask, deep=190.0):
    """The eleven, each with a hidden root `deep` points long added inward."""
    out = []
    for i, (m, tip, t, l, c) in enumerate(FE.free(mask)):
        deg = np.degrees(np.arctan2(t[1], t[0])); hid = deep + (110 if i == 0 else 0); fr = Frame(tip - t * (l + hid), deg)
        B = Board(f"F{i+1}", fr, l + hid, 100); a, b = B.grid(); P = fr.page(a, b)
        s = sample(m, P, 0, "constant") > .5
        off = 2 if i == 0 else 5      # (the leading feather's gap is a hair wide)
        bg = sample(~mask if i == 0 else nd.binary_erosion(~mask, iterations=1), P, 0, "constant") > .5
        B.rim(s); x = np.arange(B.L + 1.0); n0 = 0
        for w, sg in ((B.lo, -1), (B.hi, 1)):
            # (each side is its own from where the page is bare beside it)
            out_ = np.array([bg[i, int(np.clip(round(w[i]) + B.W + sg * off, 0, 2 * B.W))] for i in range(B.L + 1)])
            bad = np.nonzero(~out_[:B.L - 120])[0]; k = (bad.max() + 6) if len(bad) else 0
            q = slice(k + 2, k + 122); g = np.polyfit(x[q], w[q], 1); g[0] = np.clip(g[0], -.06, .06); y = w[k + 4]
            e = np.arange(B.L + 1) < k + 4; w[e] = (y + g[0] * (x[e] - k - 4)) * np.interp(x[e], [0, k + 4], [.74, 1.0]); n0 = max(n0, k)
        r = x < B.L - 60
        G = nd.gaussian_filter1d; B.lo, B.hi = np.where(r, G(B.lo, 6), B.lo), np.where(r, G(B.hi, 6), B.hi)
        d, inside = B.edge(); B.bare = n0
        # what cannot be seen on the page: its own picture, mirrored about the last row that can
        z = n0 + MIRROR.get(i, 14.0); per = (B.L - 90 - z)
        aa = np.where(a >= z, a, z + np.abs(np.mod(z - a + per, 2 * per) - per))
        # (and across, points on the very rim take their colour from a little further in)
        cen, half = (B.lo + B.hi) / 2, (B.hi - B.lo) / 2; ai = np.clip(aa, 0, B.L)
        c2, h2 = np.interp(ai, x, cen), np.interp(ai, x, half); u = (b - cen[:, None]) / np.maximum(half[:, None], 1); bb = c2 + np.clip(u, -1, 1) * np.maximum(h2 - 3.0, 0)
        Q = fr.page(aa, bb)
        for j, im in enumerate((front, back)): B.rgb[j] = sample(im, Q).astype(np.float32)
        h = THICK["F"] * pillow(d, ROUND["F"]) * np.interp(a, [0, deep], [.7, 1])
        B.h = [h.astype(np.float32)] * 2; B.kind = "F"; B.free = deep; out.append(B)
    return out

def coverts(front, back):
    out = []
    for name, (deg, o) in PG.COVERTS.items():
        o = np.array(o, float); fr = Frame((0, 0), deg); a, b = fr.local(o); a0, a1, bm = a.min(), a.max(), (b.min() + b.max()) / 2
        fr = Frame(fr.page(a0, bm), deg); B = Board(name, fr, a1 - a0, (b.max() - b.min()) / 2 + 8); a, b = B.grid(); P = fr.page(a, b)
        B.rim(sample(FE.poly(o), P, 0, "constant") > .5); x = np.arange(B.L + 1.0); r = x < B.L - 25
        B.lo, B.hi = np.where(r, nd.gaussian_filter1d(B.lo, 4), B.lo), np.where(r, nd.gaussian_filter1d(B.hi, 4), B.hi)
        d, inside = B.edge(); w = (B.hi - B.lo)[:, None]; u = np.clip((b - B.lo[:, None]) / np.maximum(w, 1), 0, 1)
        h = (THICK["C"] - 5 + 10 * u) * pillow(d, ROUND["C"])
        B.h = [h.astype(np.float32)] * 2; B.kind = "C"
        for j, im in enumerate((front, back)): B.rgb[j] = sample(im, P).astype(np.float32)
        out.append(B)
    return out

def fill(B, seen):
    """A sprite's colours where the page shows another piece: the row's own wood mirrored about the first point that can be seen (seen: the sprite's points that show this piece)."""
    n = B.L + 1; src = np.tile(np.arange(n), (2 * B.W + 1, 1)).T; run = np.zeros(2 * B.W + 1, int)
    for j in range(2 * B.W + 1):
        k = np.nonzero(seen[:, j])[0]
        if len(k) < 50: continue
        # (the longest stretch that is seen)
        cut = np.split(k, np.nonzero(np.diff(k) > 1)[0] + 1); k = max(cut, key=len)
        if len(k) < 50: continue
        z0, z1 = k[0], k[-1]; per = z1 - z0; x = np.arange(n); m = np.abs(np.mod(z0 - x + per, 2 * per) - per); src[:, j] = np.where((x < z0) | (x > z1), z0 + m, x); run[j] = len(k)
    good = np.nonzero(run)[0]; col = good[np.argmin(np.abs(np.arange(2 * B.W + 1)[:, None] - good[None]), 1)]
    # (rows beyond the last good one: its neighbours', mirrored too)
    g0, g1 = good[0], good[-1]; per = g1 - g0; j = np.arange(2 * B.W + 1); mj = g0 + np.abs(np.mod(g0 - j + per, 2 * per) - per); mj = np.where(run[mj] > 0, mj, col)
    for q in range(2):
        out = B.rgb[q].copy()
        for j in range(2 * B.W + 1):
            jj = j if run[j] else mj[j]; own = B.rgb[q][src[:, jj], jj]
            out[:, j] = own if not run[j] else np.where(seen[:, j][:, None], B.rgb[q][:, j], own)
        B.rgb[q] = out

def arm_mask(mask):
    return mask & FE.poly(PG.ARM_HEM + [(1262, 633), (1262, 560), (60, 560), (60, 838), (118, 838)])

def arm(front, back, mask):
    m = arm_mask(mask); y, x = np.nonzero(m); x0, x1 = x.min() - 1, x.max() + 1; fr = Frame((x0, 740), 0); B = Board("A", fr, x1 - x0, 200); a, b = B.grid(); P = fr.page(a, b)
    B.rim(sample(m, P, 0, "constant") > .5); d, inside = B.edge()
    w = (B.hi - B.lo)[:, None]; u = np.clip((b - B.lo[:, None]) / np.maximum(w, 1), 0, 1)
    h = THICK["A"] * pillow(d, ROUND["A"]) + 16 * np.exp(-((u - .33) / .26) ** 2) * np.clip(d / 40, 0, 1)
    B.h = [h.astype(np.float32)] * 2; B.kind = "A"
    for j, im in enumerate((front, back)): B.rgb[j] = sample(im, P).astype(np.float32)
    return B

def all_boards(front, back, mask):
    F, C, A = long_feathers(front, back, mask), coverts(front, back), arm(front, back, mask)
    am = nd.binary_dilation(arm_mask(mask), iterations=4)
    masks = [FE.poly(PG.COVERTS[c.name][1]) for c in C]
    for i, c in enumerate(C):
        hid = am.copy()
        # (the arm's painted shadow falls downward on the covert)
        hid |= np.roll(am, 26, 0) & (np.arange(2048)[:, None] > 600)
        if i + 1 < len(C): hid |= nd.binary_dilation(masks[i + 1], iterations=7)
        a, b = c.grid(); P = c.frame.page(a, b); d, inside = c.edge()
        fill(c, inside & (sample(hid | ~masks[i], P, 0, "constant") < .5) & (d > 2))
    # the rims' own colour a little inward everywhere
    return F, C, A

# ---------------------------------------------------------------------------------------------------- meshes

def rows_of(B, tol, most, start=0):
    """The rows a board needs: its outline within `tol` points, no further apart than `most`."""
    x = np.arange(start, B.L + 1); W = np.stack([B.lo, B.hi], 1)[start:]; keep = [0, len(x) - 1]
    while True:
        k = np.array(sorted(keep)); e = np.abs(np.stack([np.interp(np.arange(len(x)), k, W[k, j]) for j in (0, 1)], 1) - W).max(1)
        gap = np.diff(k); i = int(np.argmax(e))
        if e[i] > tol: keep.append(i); continue
        g = int(np.argmax(gap))
        if gap[g] > most: keep.append(int((k[g] + k[g + 1]) // 2)); continue
        return x[k].astype(float)

class Mesh:
    def __init__(s, v, f, uv, isl): s.v, s.f, s.uv, s.isl = v, f, uv, isl      # points; triangles; each corner's sprite place (a, b); each triangle's side (0 front, 1 back)

def board_mesh(B, rows, mids, inset):
    """(points (a, b, z), triangles, corners' (a, b), side of each triangle). mids: the columns between the rims (0..1 across); inset: the rim's two rings (points)."""
    m = len(mids) + 2 * len(inset) + 2; V, F, U, S = [], [], [], []
    lo, hi = np.interp(rows, np.arange(B.L + 1.0), B.lo), np.interp(rows, np.arange(B.L + 1.0), B.hi); wid = np.maximum(hi - lo, 0)
    r = np.minimum(np.array(inset)[None], wid[:, None] * .5 * np.array(inset)[None] / (max(inset) * 1.25))
    inner_lo, inner_hi = lo + r[:, -1], hi - r[:, -1]
    cols = np.concatenate([lo[:, None], lo[:, None] + r, inner_lo[:, None] + (inner_hi - inner_lo)[:, None] * np.array(mids)[None], (hi[:, None] - r)[:, ::-1], hi[:, None]], 1)
    n = len(rows); a = np.repeat(rows[:, None], m, 1)
    tip = wid[-1] < 6
    idx = [np.zeros((n, m), int), np.zeros((n, m), int)]; c = 0
    P = []
    for side, sg in ((0, 1.0), (1, -1.0)):
        z = sg * B.at(B.h[side], a, cols); z[:, 0] = z[:, -1] = 0
        for i in range(n):
            if tip and i == n - 1:
                if side == 0: P.append((rows[-1], (lo[-1] + hi[-1]) / 2, 0.0)); idx[0][i] = idx[1][i] = c; c += 1
                continue
            for j in range(m):
                if side == 1 and j in (0, m - 1): idx[1][i, j] = idx[0][i, j]; continue
                P.append((a[i, j], cols[i, j], z[i, j])); idx[side][i, j] = c; c += 1
    P = np.array(P); ab = np.stack([a, cols], -1)
    for side in (0, 1):
        for i in range(n - 1):
            for j in range(m - 1):
                q = [(i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j)]
                g = [idx[side][t] for t in q]
                t3 = [(0, 1, 2), (0, 2, 3)] if (j < m // 2) == (i % 2 == 0) or True else [(0, 1, 3), (1, 2, 3)]
                if j >= m // 2: t3 = [(0, 1, 3), (1, 2, 3)]
                for t in t3:
                    k = [g[x] for x in t]
                    if len(set(k)) < 3: continue
                    k_, q_ = k, [q[x] for x in t]
                    if side == 1: k_, q_ = k[::-1], q_[::-1]
                    F.append(k_); U.append([ab[x] if not (tip and x[0] == n - 1) else (rows[-1], (lo[-1] + hi[-1]) / 2) for x in q_]); S.append(side)
    # the root's end closed
    for j in range(m - 1):
        a0, a1, b0, b1 = idx[0][0, j], idx[0][0, j + 1], idx[1][0, j], idx[1][0, j + 1]
        for k in ((a0, b0, b1), (a0, b1, a1)):
            if len(set(k)) == 3: F.append(list(k)); U.append([ab[0, j], ab[0, j], ab[0, j + 1]] if k[1] == b0 else [ab[0, j], ab[0, j + 1], ab[0, j + 1]]); S.append(0)
    return Mesh(P, np.array(F), np.array(U, float), np.array(S))

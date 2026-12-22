# Sword skins Set2, step 4: the sheets' own colours laid on the vertices. A vertex takes the front (back) sheet where it
# faces the front (back) and that sheet sees it, the side sheet where it faces sideways; what no sheet shows is filled in
# from its neighbours on the surface.
#   python tools/colour.py <Piece>      work/fit.npz -> work/colour.npz
import sys, os, time
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from register import *
from fit import CLS
import pieces
from warp import Win, TOP
# metal, roughness, specular: drawn reflections are already in the colours, so metals are kept soft
MAT = {"silver": (1, .42, .5), "chrome": (1, .38, .5), "black": (0, .30, .05), "enamel": (.15, .16, .05), "pearl": (0, .22, .5), "nacre": (0, .30, .45), "sapphire": (0, .08, .06), "lion": (0, .38, .4), "marble": (0, .30, .45), "emerald": (0, .08, .06), "diamond": (0, .05, .5),
       "white": (0, .18, .5), "cobalt": (0, .14, .05), "ivory": (0, .30, .45), "amethyst": (0, .10, .06), "crystal": (0, .12, .2), "lilac": (0, .20, .5), "eye": (0, .12, .03), "glaze": (0, .16, .08)}
TINTED = {"enamel", "sapphire", "emerald", "cobalt", "amethyst", "crystal", "lilac", "eye"}
def fits(px, C):
    """1 where a sheet colour can belong to the vertex's material: plain materials take no blue, tinted ones no grey"""
    sat = px.max(1) - px.min(1); lum = px.mean(1); t = np.array([c in TINTED for c in CLS])[C]; k = np.array([c == "black" for c in CLS])[C]
    return np.where(C == CLS.index("glaze"), 1.0, np.where(k, 1 - step(lum, .30, .50), np.where(t, np.maximum(step(sat, .12, .28), 1 - step(lum, .12, .25)), 1 - step(sat, .16, .28))))
def even(T, W, vis, n=4):
    """weights evened out over neighbouring vertices, never onto what a view does not see"""
    E = np.concatenate([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]]); m = len(W); deg = np.bincount(E[:, 0], minlength=m) + np.bincount(E[:, 1], minlength=m)
    for _ in range(n): W = np.stack([(W[:, i] + np.bincount(E[:, 0], W[E[:, 1], i], m) + np.bincount(E[:, 1], W[E[:, 0], i], m)) / (deg + 1) for i in range(W.shape[1])], 1) * vis
    return W
WALL = {"Bishop": "amethyst", "Queen": "enamel", "Rook": "cobalt"}
GRIP = {"King": (.108, .300), "Queen": (.0985, .264), "Rook": (.128, .366), "Bishop": (.0775, .215), "Knight": (.142, .262)}      # the turned rings
def lin(a): return np.clip(a, 0, 1) ** 2.2
def step(x, a, b): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def spread(px, known, n=16):
    """colours inside carried outwards over the paper, so that nothing near an outline picks up white"""
    a, k = np.where(known[..., None], px, 0).astype(np.float32), known.astype(np.float32)
    for _ in range(n):
        A = sum(np.roll(a, d, x) for d in (1, -1) for x in (0, 1)); Q = sum(np.roll(k, d, x) for d in (1, -1) for x in (0, 1)); new = (k == 0) & (Q > 0); a[new] = A[new] / Q[new][:, None]; k[new] = 1
    return np.where(k[..., None] > 0, a, px)
def ring_rows(F, Q, top, M=26, x=0):
    """the grip's rings drawn on the side sheet stand a little higher or lower than on the front sheet: for every row of the front
    sheet up to height `top` the side row (offset) with the same ring, found by a monotone alignment of the two colour columns"""
    n = int(top * F.sc); f = lambda S, z, x=0: np.stack([S.px[np.clip((S.rb + z * S.sc).astype(int), 0, S.h - 1), int(S.cx + x) + k] for k in (range(-4, 5, 2) if x else range(-14, 15, 2))]).mean(0)
    z = (np.arange(n) + .5) / F.sc; a = f(F, z); K = np.arange(-M, M + 1); B = np.stack([f(Q, z + k / F.sc, x) for k in K], 1); da, dB = np.gradient(a, axis=0), np.gradient(B, axis=0)
    C = np.abs(B - a[:, None]).sum(2) + 3 * np.abs(dB - da[:, None]).sum(2) + .0015 * np.abs(K); D = C.copy(); back = np.zeros(C.shape, int); m = len(K)
    for i in range(1, n):
        o = np.stack([np.r_[np.inf, D[i - 1, :-1]] + .10, D[i - 1], np.r_[D[i - 1, 1:], np.inf] + .10]); j = o.argmin(0); D[i] += o[j, np.arange(m)]; back[i] = j - 1
    r = np.zeros(n, int); r[-1] = D[-1].argmin()
    for i in range(n - 1, 0, -1): r[i - 1] = r[i] + back[i][r[i]]
    return gb(K[r].astype(np.float32)[:, None], 1.5)[:, 0]
class Eye:
    """one view: where vertices land on its sheet and which of them it sees"""
    def __init__(s, S, V, T, N, mirror=False):
        U = V * np.array([-1, 1, 1]) if mirror else V; M = N * np.array([-1, 1, 1]) if mirror else N; Tr = T[:, ::-1] if mirror else T; s.S = S; s.c, s.r, d = project(S, U, (0, 0)); s.f = {"front": -M[:, 1], "back": M[:, 1], "side": M[:, 0]}[S.view]
        s.tri, s.dep = close(*raster(S, U, Tr, (0, 0))[:2]); Z = np.where(s.tri >= 0, s.dep, 9.0)
        for ax in (0, 1): Z = np.minimum.reduce([Z, np.roll(Z, 1, ax), np.roll(Z, -1, ax)])                   # nearest thing within a pixel: an occluder's edge hides its neighbours too
        i, j = np.clip(s.r.astype(int), 0, S.h - 1), np.clip(s.c.astype(int), 0, S.w - 1); f = np.clip(s.f, .16, 1); s.vis = (d - Z[i, j]) * S.sc < 2.5 + 1.6 * np.sqrt(1 - f * f) / f
def fill_in(V, T, col, w, K, rounds=36):
    """unknown vertices (w small) take their neighbours' colours, round after round; what stays far takes its part's median"""
    n = len(V); known = w > .3; med = np.zeros((K.max() + 1, 3), np.float32) + col[known].mean(0); o = np.argsort(K[known], kind="stable"); kk, cc = K[known][o], col[known][o]; u, i0 = np.unique(kk, return_index=True)
    for k, q in zip(u, np.split(cc, i0[1:])):
        if len(q) > 30: med[k] = np.median(q[::max(len(q) // 4000, 1)], 0)
    c = np.where(known[:, None], col, med[K]).astype(np.float32); E = np.concatenate([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]]); E = np.concatenate([E, E[:, ::-1]]); E = E[~known[E[:, 0]]]; live = known.copy()
    for _ in range(rounds):                                  # colours move in only from the known side
        q = live[E[:, 1]]; e = E[q]
        if not len(e): break
        g, inv = np.unique(e[:, 0], return_inverse=True); m = np.bincount(inv); c[g] = np.stack([np.bincount(inv, c[e[:, 1], i]) / m for i in range(3)], 1); live[g] = True; E = E[~live[E[:, 0]]]
    return c, known, ~live
GEM = ("sapphire", "emerald", "amethyst", "crystal", "eye")
def matte(M, C, K, col):
    """what is drawn in a colour carries its highlights in the drawing: hardly any white mirrored on top of it"""
    t = np.array([c in TINTED for c in CLS])[C]; g = np.array([c in GEM for c in CLS])[C]; flat = np.isin(K, (900, 901)) & t; M = M.copy(); M[flat, 1] = np.maximum(M[flat, 1], .24)      # wide panels: no milky glare at a low angle
    q = flat | (t & ~g) | ((C == CLS.index("glaze")) & (col.max(1) - col.min(1) > .12)); M[q, 2] = 0; M[g & ~q, 2] = .02; return M
def run(P):
    t0 = time.time(); D = np.load(os.path.join(HERE, P, "work", "fit.npz")); V, T, C, K, vw, src = D["V"].astype(np.float64), D["T"], D["C"], D["K"], D["vw"], D["src"]; N = vertex_normals(V, T); S = {v: Sheet(P, v) for v in VIEWS}
    ey = {v: Eye(S[v], V, T, N) for v in VIEWS}; ey["left"] = Eye(S["side"], V, T, N, True); print(f"{P} seen {time.time() - t0:.0f}s", flush=True)
    fl = {}; out = {}
    lowT = V[T][:, :, 2].min(1) < TOP[P] + .03
    for v in VIEWS:                                         # what still parts model and sheet (a pixel or two) goes into the lookup; the blade needs none
        Q = Win(P, v, TOP[P]); m, e, al, p, dep = features(Q, V, T[lowT], K, (0, 0)); Fm, Fs = stack(m, e, al), stack(Q.px, edges(Q.px, Q.ink), Q.ink); wgt = np.clip(gb((al | Q.ink).astype(np.float32), 4) * 2, 0, 1)
        d = flow(Fm, Fs, wgt, (2,), (3,), (6,), (7,)); h, w = d.shape[:2]
        if v == "side":                                     # rows only: the depth was already scaled to this sheet
            q = np.array([np.median(d[r][al[r], 0]) if al[r].any() else 0 for r in range(h)]); d = np.dstack([np.repeat(gb(q[:, None], 7), w, 1), np.zeros((h, w), np.float32)])
        d = np.clip(d, *{"front": (-2.5, 2.5), "back": (-9, 9), "side": (-7, 7)}[v]); d *= np.clip((h - 24 - np.arange(h)) / 30, 0, 1)[:, None, None]; fl[v] = np.zeros((S[v].h, S[v].w, 2), np.float32); fl[v][Q.off[0]:Q.off[0] + h, Q.off[1]:Q.off[1] + w] = d; al = (ey[v].tri >= 0); print(f"{P} {v}: outline off {(S[v].ink ^ al).sum()} of {al.sum()} px, residual shift 95% {np.percentile(np.hypot(*np.moveaxis(fl[v], 2, 0))[al], 95):.1f} px  {time.time() - t0:.0f}s", flush=True)
    lo_, hi_ = GRIP[P]; rows = ring_rows(S["front"], S["side"], hi_); zr = (np.arange(len(rows)) + .5) / S["front"].sc; q = zr > lo_; rows, zr = rows[q] * S["side"].sc / S["front"].sc, zr[q]; print(f"{P} rings of the side sheet off by {rows.min():.0f} .. {rows.max():.0f} px")
    # seen a little from above, a ring bends down (or up) towards the edges of the front and back sheets; the model's rings are level, so
    # the bend is taken out of the lookup before the side sheet takes over
    ring = (K >= 800) & (K < 860) & (V[:, 2] > lo_) & (V[:, 2] < hi_) & (D["tilt"][:, 0] == 0); Rg = np.median(np.hypot(V[ring, 0], V[ring, 1])) if ring.any() else 1; bend = {}
    for v in ("front", "back"): bend[v] = sum(ring_rows(S[v], S[v], hi_, 10, e_ * .85 * Rg * S[v].sc) for e_ in (-1, 1))[: len(q)][q] / 2; print(f"{P} {v}: rings bend {np.median(bend[v]):.1f} px at the edge")
    pearls = np.zeros((S["side"].h, S["side"].w), np.float32); Y, X_ = np.mgrid[0:S["side"].h, 0:S["side"].w]     # pearls drawn on the side sheet are for pearls only
    for y_, z_, r_ in pieces.SIDE_PEARLS.get(P, []): pearls = np.maximum(pearls, np.clip(r_ + 3 - np.hypot(X_ + .5 - S["side"].cx - y_ * S["side"].sc, Y + .5 - S["side"].rb - z_ * S["side"].sc), 0, 1))
    # the blade seen from the side: the sheet draws the inlay's colour on the outer walls of its rails and veins, not metal
    if P in WALL:
        for v in ("side", "left"):
            e = ey[v]; w = np.isin(K, (900, 901)) & (C == CLS.index("silver")) & (e.f > .3) & (np.abs(N[:, 1]) < .28) & (V[:, 2] > TOP[P]); p_ = sample(gb(S["side"].px, 1), e.r - .5, e.c - .5)
            m_ = even(T, ((p_.max(1) - p_.min(1) > .2) & w).astype(np.float64)[:, None], np.ones((len(V), 1)), 5)[:, 0]; w &= m_ > .4; C[w] = CLS.index(WALL[P]); print(f"{P} {v}: {w.sum()} wall vertices of the blade take the inlay's material")
    pxs = {v: lin(spread(S[v].px, edt(S[v].ink, 3) > 1.6)) for v in VIEWS}; W, X = {}, {}
    for v, e in ey.items():
        sv = "side" if v == "left" else v; c, r = e.c, e.r; d = sample(fl[sv], r - .5, c - .5); tk, tx, tr = D["tilt"].T; u = np.abs({"front": V[:, 1], "back": V[:, 1]}.get(v, V[:, 0] - tx)) / tr; d = np.where((tk != 0)[:, None], 0, d);
        if sv == "side": g_ = (V[:, 2] > lo_) & (V[:, 2] < hi_) & (tk == 0); d = np.where(g_[:, None], np.stack([np.interp(V[:, 2], zr, rows), np.zeros(len(V))], 1), d)
        if v in bend: a_ = np.abs(V[:, 0]) / np.maximum(np.hypot(V[:, 0], V[:, 1]), 1e-9); d[:, 0] += np.where(ring, np.interp(V[:, 2], zr, bend[v]) * step(a_, .55, .85), 0)
        r, c = r + d[:, 0] + tk * (1 - np.clip(u, 0, 1)), c + d[:, 1]
        if v in ("front", "back"): q = vw == (1 if v == "front" else 2); c, r = np.where(q, src[:, 0], c), np.where(q, src[:, 1], r)
        X[v] = np.stack([c, r], 1).astype(np.float32); lo, hi = (.34, .52) if v in ("front", "back") else (.15, .45); W[v] = step(e.f, lo, hi) * e.vis
        if P == "Knight": b_ = np.isin(K, (900, 901)); W[v] = np.where(b_, (step(e.f, .06, .16) * e.vis if v in ("front", "back") else 0), W[v])      # the feathers' walls lean: all of the relief is coloured from its own sheet
        if v in ("side", "left"): W[v] = W[v] * np.where((K >= 800) & (K < 860), 1, fits(sample(S["side"].px, r - .5, c - .5), C)) * np.where(np.isin(C, [CLS.index("pearl")]), 1, 1 - sample(pearls, r - .5, c - .5))
    Z = even(T, np.stack([W[v] for v in W], 1), np.stack([ey[v].vis * (W[v] > 0 if v in ("side", "left") else 1) for v in W], 1))
    for i, v in enumerate(W): W[v] = Z[:, i]
    if P in ("King", "Knight"):                              # the animals' coloured eyes: no white room mirrored in them
        for v in ("front", "back"):
            p_ = sample(gb(S[v].px, .7), X[v][:, 1] - .5, X[v][:, 0] - .5); w = np.isin(C, [CLS.index("white"), CLS.index("lion")]) & (K < 700) & (W[v] > .3) & (p_.max(1) - p_.min(1) > .16); C[w] = CLS.index("eye"); print(f"{P} {v}: {w.sum()} vertices of the eyes")
    fb = np.maximum(W["front"], W["back"]); W["side"] = W["side"] * (1 - fb); W["left"] = W["left"] * (1 - fb); tot = sum(W.values()); col = np.zeros((len(V), 3), np.float32)
    for v in W: col += (sample(pxs["side" if v == "left" else v], X[v][:, 1] - .5, X[v][:, 0] - .5) * W[v][:, None]).astype(np.float32)
    # the drawn lines pressed into the surface: a dark line narrower than a few pixels becomes a groove, a light one a ridge
    A = np.array([pieces.EMBOSS.get(c, 0.0) for c in CLS], np.float32)[C] * (vw == 0); hp = {v: np.clip((gb(S[v].lum, 1) - gb(S[v].lum, 4)) / .16, -1, .6) * (edt(S[v].ink, 6) > 5) for v in VIEWS}; g = np.zeros(len(V), np.float32)
    for v in W: g += sample(hp["side" if v == "left" else v], X[v][:, 1] - .5, X[v][:, 0] - .5).astype(np.float32) * W[v].astype(np.float32)
    bk = {v: gb((S[v].px.max(2) - S[v].px.min(2) > .3).astype(np.float32), 1) for v in VIEWS}; b = sum(sample(bk["side" if v == "left" else v], X[v][:, 1] - .5, X[v][:, 0] - .5) * W[v] for v in W) * ((C == CLS.index("glaze")) & (D["tilt"][:, 0] > 5)) * 2.2; g = g + b      # glazed bricks stand out of the white
    g = g / np.maximum(tot, .5) * np.where(C == CLS.index("glaze"), 1.0, A) / S["front"].sc; col /= np.maximum(tot, 1e-6)[:, None]; col, known, far = fill_in(V, T, col, tot, K); print(f"{P} known {known.mean():.2f} of the vertices, too far from any {far.mean():.3f}  {time.time() - t0:.0f}s", flush=True)
    under = (N[:, 2] < -.6) & ((D["tilt"][:, 0] != 0) | ((K >= 730) & (K < 734))); col[under] = np.where((C[under] == CLS.index("glaze"))[:, None], np.float32([.80, .79, .78]), np.float32([.42, .42, .43]))      # the feet's undersides: no sheet shows them
    M = np.array([MAT[c] for c in CLS], np.float32)[C]; M = matte(M, C, K, col)
    np.savez(os.path.join(HERE, P, "work", "colour.npz"), col=col, N=N.astype(np.float32), G=g.astype(np.float32), M=M, **{"w_" + v: (W[v] / np.maximum(tot, .3)).astype(np.float32) for v in W}, **{"x_" + v: X[v] for v in X}); print(f"{P} colour {time.time() - t0:.0f}s")
if __name__ == "__main__":
    for P in sys.argv[1:]: run(P)

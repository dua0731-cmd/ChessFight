# Sword skins Set2, step 2: the blades, cut anew from the sheets. The outline is the sheets' own, every inlay is a height
# field over the sheet's own material borders (front relief from the front sheet, back relief from the back sheet) and the
# side sheet says how far each row stands out. All numbers are sheet pixels.
#   python tools/blades.py <Piece> [preview.png]      -> work/blade.npz   (needs work/warp.npz: what the guard hides)
import sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from splat import *

# parts of the first pass that were its blade; z0 = where the new blade starts (inside the guard), clear = above this no
# guard part touches the outline; side = rows of the side sheet that show the blade alone; gap = rows where bright silver
# melts into the paper
PARTS = {"Queen": (1, 93, 94), "Rook": (18, 19, 3, 16, 93, 94), "Bishop": (21, 2, 22, 95, 96, 97, 98, 99, 100), "Knight": (0, 50, 51),
         "King": (5, 8, 93, 94, 78, 83, 25, 26, 71, 74, 53, 64, 11, 28, 60, 69, 51, 54, 24, 27, 61, 55, 88, 89, 82, 7, 9)}
SPEC = {"Queen": dict(z0=.405, clear=.462, side=.47), "Rook": dict(z0=.455, clear=.52, side=.60), "King": dict(z0=.44, clear=.50, side=.53),
        "Bishop": dict(z0=.42, clear=.50, side=.52), "Knight": dict(z0=.285, clear=.385, side=.385, gap=[(.60, .72)])}

EDGE = 3.2                                       # half thickness of the cutting edge (pixels of a 1500 pixel sword)
def up2(a):
    for ax in (0, 1):
        n = a.shape[ax]; i = (np.arange(2 * n) + 0.5) / 2 - 0.5; i0 = np.clip(np.floor(i).astype(int), 0, n - 1); i1 = np.minimum(i0 + 1, n - 1)
        f = np.clip(i - i0, 0, 1).astype(np.float32); f = f[:, None] if ax == 0 else f[None, :]
        if a.ndim == 3: f = f[..., None]
        a = np.take(a, i0, ax) * (1 - f) + np.take(a, i1, ax) * f
    return a.astype(np.float32)
SLOPE = {"Knight": 2.2}                                                       # steepest walls: pixels of height per pixel
def lay(h, k, n=18):
    """walls steeper than k laid back outwards, so that the front sheet still colours them evenly"""
    d = k / 2
    for _ in range(n): h = np.maximum.reduce([h] + [np.roll(h, i, x) - d for x in (0, 1) for i in (1, -1)] + [np.roll(h, (i, j), (0, 1)) - 1.414 * d for i in (1, -1) for j in (1, -1)])
    return h.astype(np.float32)
def ext(a, r, f):                                                            # running max / min over a disc-like window
    for i in range(r): a = f.reduce([a, np.roll(a, 1, 0), np.roll(a, -1, 0)] if i % 3 == 2 else [a, np.roll(a, 1, 0), np.roll(a, -1, 0), np.roll(a, 1, 1), np.roll(a, -1, 1)])
    return a
def soft(x, lo, hi): return np.clip((x - lo) / (hi - lo), 0, 1).astype(np.float32)
def grow(m, n=1): return ext(m.astype(np.float32), n, np.maximum) > .5
def fill(m):                                                                 # holes of a mask closed
    e = np.zeros_like(m); e[[0, -1]] = True; e[:, [0, -1]] = True; return ~flood(e & ~m, ~m)
def valley(l, r): return ext(ext(l, r, np.maximum), r, np.minimum) - l       # thin dark lines: what a closing would fill
def dome(d, w): t = np.clip(d / w, 0, 1); return np.sqrt(np.maximum(1 - (1 - t) ** 2, 0))
def sdf(v, D=80):
    """signed distance (positive where v > .5) to the .5 line of a soft mask, finer than its pixels: every pixel finds the
    nearest pixel of the border, whose own value and slope say where the line really runs"""
    v = v.astype(np.float32); ins = v > .5; w = blur(v, 1); gy, gx = np.gradient(w); g = np.maximum(np.hypot(gy, gx), 1e-6); ny, nx = gy / g, gx / g; de = np.clip((v - .5) / np.maximum(g, .2), -1.2, 1.2)
    B = np.zeros_like(ins)
    for ax in (0, 1):
        for d in (1, -1): B |= ins ^ np.roll(ins, d, ax)
    B[[0, -1]] = False; B[:, [0, -1]] = False; H, W = v.shape; X = np.arange(W)[None]
    l = np.maximum.accumulate(np.where(B, X, -10 ** 5), 1); r = np.minimum.accumulate(np.where(B, X, 10 ** 5)[:, ::-1], 1)[:, ::-1]; bx = np.where(X - l <= r - X, l, r); d2 = np.minimum(np.abs(X - bx), 2 * D).astype(np.int32) ** 2 * 1024
    key = np.full((H, W), 2 ** 31 - 1, np.int32)                                     # distance squared and row step in one number: a plain minimum finds both
    for k in range(-D, D + 1): a, c = max(k, 0), H + min(k, 0); np.minimum(key[a:c], d2[a - k:c - k] + (k * k * 1024 + k + D), out=key[a:c])
    best = key >> 10; by = np.clip(np.arange(H)[:, None] - ((key & 1023) - D), 0, H - 1); bbx = np.take_along_axis(bx, by, 0)
    far = (best > D * D) | (bbx < 0) | (bbx >= W); bbx = np.clip(bbx, 0, W - 1); Y = np.arange(H)[:, None]; n0, n1, d_ = ny[by, bbx], nx[by, bbx], de[by, bbx]
    py, px = Y - (by - n0 * d_), X - (bbx - n1 * d_); pr = py * n0 + px * n1; t = np.sqrt(np.maximum(py * py + px * px - pr * pr, 0)); o = np.sqrt(pr * pr + np.maximum(t - .8, 0) ** 2); o[far] = D
    near = ~far & (np.abs(pr) < 1.5) & (t < 1); return np.where(near, pr, np.where(ins, o, -o)).astype(np.float32)
def pick(m, big=0):
    """a mask without its connected pieces smaller than `big` pixels, and the piece number of every pixel"""
    d = np.diff(np.pad(m.astype(np.int8), ((0, 0), (1, 1))), axis=1); r0, c0 = np.nonzero(d == 1); _, c1 = np.nonzero(d == -1); par = list(range(len(r0))); st = np.searchsorted(r0, np.arange(m.shape[0] + 1)).tolist(); c0l, c1l = c0.tolist(), c1.tolist()
    def root(i):
        while par[i] != i: par[i] = par[par[i]]; i = par[i]
        return i
    for r in range(1, m.shape[0]):                                               # runs of neighbouring rows that touch belong together
        i, j = st[r - 1], st[r]; ie, je = st[r], st[r + 1]
        while i < ie and j < je:
            if c0l[i] < c1l[j] and c0l[j] < c1l[i]: par[root(j)] = root(i)
            if c1l[i] < c1l[j]: i += 1
            else: j += 1
    lab = np.unique([root(i) for i in range(len(par))], return_inverse=True)[1] + 1 if par else np.zeros(0, int); inv = np.zeros(m.shape, np.int32)
    for r, a, b, l in zip(r0.tolist(), c0l, c1l, lab.tolist()): inv[r, a:b] = l
    cnt = np.bincount(inv.ravel()); return m & (cnt[inv] >= big), inv

class Face:
    """one face of a blade in its own sheet: classes, distances and the height field"""
    def __init__(s, P, v, hilt):
        s.P, s.S = P, Sheet(P, v); S = s.S; c = SPEC[P]; s.r0 = int(S.rb + c["z0"] * S.sc); s.clear = int(S.rb + c["clear"] * S.sc); s.r1 = S.rt + 3
        L, R = np.full(s.r1 - s.r0, np.nan), np.full(s.r1 - s.r0, np.nan); mid = S.cx          # the run of ink that goes on from the row below (towers stand beside the rook's)
        for i, r in enumerate(range(s.r0, min(s.r1, S.h))):
            q = np.nonzero(np.diff(np.r_[0, S.ink[r].astype(int), 0]))[0].reshape(-1, 2) if r < S.rt else []
            if not len(q): continue
            k = np.argmin(np.maximum(np.maximum(q[:, 0] - mid, mid - q[:, 1]), 0)); L[i], R[i] = q[k]
            if r >= s.clear: mid = (L[i] + R[i]) / 2
        k = s.clear - s.r0; x = np.arange(len(L)); ok = np.isfinite(L) & (x >= k); n = int(.05 * S.sc)
        for g0, g1 in c.get("gap", []):
            i0, i1 = int(S.rb + g0 * S.sc) - s.r0, int(S.rb + g1 * S.sc) - s.r0; m = int(.05 * S.sc); y = np.arange(i0 - m, i1 + m)
            for a in (L, R):
                w = np.ones(len(y))
                for _ in range(12): p = np.polyfit(y - i0, a[y], 4, w=w); e = np.abs(a[y] - np.polyval(p, y - i0)); w = 1 / (1 + (e / .7) ** 4)
                a[i0:i1] = np.where(e[m:-m] > 1.0, np.polyval(p, y - i0)[m:-m], a[i0:i1])
        for a in (L, R):
            p = np.polyfit(x[ok][:n], a[ok][:n], 1); a[:k] = np.polyval(p, x[:k]) + (a[ok][:3].mean() - np.polyval(p, k)); a[~np.isfinite(a)] = np.interp(x[~np.isfinite(a)], x[ok], a[ok])
        t = np.nonzero(ok)[0].max(); pad = lambda a: np.r_[a[0] - (a[1:13][::-1] - a[0]), a, np.full(12, a[-1])]
        s.L, s.R = (gb(pad(a)[:, None], 1.6)[12:-12, 0] for a in (L, R)); s.top = t; m = (s.L + s.R)[t] / 2; e = np.clip((x - t + 7) / 7, 0, 1); s.L, s.R = s.L * (1 - e) + (m - .6) * e, s.R * (1 - e) + (m + .6) * e
        s.x0, s.x1 = max(int(np.floor(s.L.min())) - 14, 0), min(int(np.ceil(s.R.max())) + 14, S.w); w = slice(s.r0, min(s.r1, S.h)), slice(s.x0, s.x1)
        px = S.px[w].copy(); hid = hilt[w]; X = np.arange(s.x0, s.x1) + .5; s.inside = (X[None] > s.L[:px.shape[0], None]) & (X[None] < s.R[:px.shape[0], None])
        for r in range(px.shape[0] - 2, -1, -1): px[r] = np.where(hid[r][:, None], px[r + 1], px[r])      # what the guard hides goes on as above it
        s.hid, s.px = hid, px; s.lum = px.mean(2); s.sat = px.max(2) - px.min(2); s.h = getattr(s, P.lower())(); s.normalise(); s.h = lay(s.h, SLOPE[P]) if P in SLOPE else s.h
    # -- helpers; heights live on a grid twice as fine as the sheet, distances are in sheet pixels
    HB = {"Queen": 11.5, "Rook": 14.0, "King": 13.0, "Bishop": 9.0, "Knight": 11.0}      # top of the bevel (pixels)
    def rows(s): return (np.arange(2 * s.px.shape[0]) + .5) / 2
    def edge(s):
        """distance to the outline"""
        r, x = s.rows(), (np.arange(2 * s.px.shape[1]) + .5) / 2 + s.x0; L, R = (np.interp(r - .5, np.arange(len(a)), a) for a in (s.L, s.R))
        return blur(np.maximum(sdf(np.minimum(np.clip((x[None] - L[:, None]) * 2 + .5, 0, 1), np.clip((R[:, None] - x[None]) * 2 + .5, 0, 1)), 160) / 2, 0), 5)
    def sd(s, v, D=40, sm=1): return sdf(blur(up2(np.where(s.inside, v, 0)), sm), 2 * D) / 2
    def border(s, e, inlay, q=35, span=36, top=1.0):
        """the bevel's inner edge: how far from the outline the inlay begins on each row, left and right, steady along the blade"""
        H, W = e.shape; mid = ((np.interp(s.rows() - .5, np.arange(len(s.L)), s.L + s.R) / 2 - s.x0) * 2)[:, None]; X = np.arange(W)[None]; o = np.zeros((H, W), np.float32); z = (s.rows() + s.r0 - s.S.rb) / s.S.sc
        for sd_ in (X < mid, X >= mid):
            a = np.where(inlay & sd_, e, 99).min(1); ok = (a < 60) & (z < top); i = np.nonzero(ok)[0]
            m = np.array([np.percentile(a[max(j - span, 0):j + span + 1][ok[max(j - span, 0):j + span + 1]], q) for j in i]); m = np.interp(np.arange(H), i, m); o += gb(np.pad(m, 20, mode="edge")[:, None], 9)[20:-20] * sd_
        o[z > z[i.max()]] = 99; return o
    def side_rows(s):
        """half depth the side sheet draws at each of this window's (single) rows"""
        Q = Sheet(s.P, "side"); o = np.zeros(s.px.shape[0]); a = -1 if s.S.view == "front" else 1
        for i in range(len(o)):
            r = int(round(Q.rb + (s.r0 + i + .5 - s.S.rb) / s.S.sc * Q.sc)); c = np.nonzero(Q.ink[min(r, Q.h - 1)])[0]
            o[i] = ((c.max() + 1 - Q.cx) if a > 0 else (Q.cx - c.min())) / Q.sc * s.S.sc if len(c) else 0
        return o
    def normalise(s):
        """every row's relief (s.rel, above height s.floor) stands out as far as the side sheet draws it, smoothly along the blade"""
        T = s.side_rows(); g = np.where(s.rel, s.h, 0)[0::2]; q = np.arange(len(T)) + s.r0; z = (q - s.S.rb) / s.S.sc; mx = np.maximum(ext(g.max(1)[:, None], 3, np.maximum)[:, 0], .1); fl = s.floor
        T = ext(T[:, None], 2, np.maximum)[:, 0]; k = np.clip((T - fl) / np.maximum(mx - fl, 1), .55, 1.7); k[(z < SPEC[s.P]["side"]) | (mx < fl + 1.5)] = np.nan; ok = np.isfinite(k); k = np.interp(q, q[ok], k[ok]); k = gb(k[:, None], 5)[:, 0]
        s.k = k; kk = np.interp(s.rows() - .5, np.arange(len(k)), k)[:, None]; s.h = np.where(s.rel & (s.h > fl), fl + (s.h - fl) * kk, s.h).astype(np.float32)
        k2 = np.clip(T / np.maximum(s.h[0::2].max(1), 1), 0, 1); k2[z < SPEC[s.P]["side"]] = 1; k2 = np.where(z > .92, np.clip(T / np.maximum(s.h[0::2].max(1), .5), .4, 2.2), k2); k2 = gb(np.r_[k2, np.full(12, k2[-1])][:, None], 4)[:len(k2), 0]; k2 = np.where(z > .92, k2, np.minimum(k2, 1)); s.h *= np.interp(s.rows() - .5, np.arange(len(k2)), k2)[:, None].astype(np.float32)      # nothing thicker than the side sheet: the blade thins towards its tip
        s.row_err = (T - s.h[0::2].max(1))[z >= SPEC[s.P]["side"]]
    # -- the five reliefs: silver bevel up to the inlay, then what the sheet draws on it
    def queen(s):
        e = s.edge(); en, _ = pick((s.sat > .28), big=60); v = soft(s.sat, .16, .40) * grow(en, 2); z = (np.arange(len(v)) + s.r0 - s.S.rb) / s.S.sc; v = np.where((z > .72)[:, None], np.maximum(v, ext(ext(v, 3, np.maximum), 3, np.minimum)), v)
        d = s.sd(v); E = d > 0; w = s.border(e, E); mid = (np.interp(s.rows() - .5, np.arange(len(s.L)), s.L + s.R) / 2 - s.x0)[:, None]; roof = 1.6 * np.clip(1 - np.abs((np.arange(E.shape[1])[None] + .5) / 2 - mid) / 9, 0, 1) * np.clip(((s.rows() + s.r0 - s.S.rb) / s.S.sc - .735) / .03, 0, 1)[:, None]; b = np.minimum(e * 11.5 / np.clip(w, 7, 14), 11.5)
        s.floor = 17.5; g = np.clip((e - w * .55) / 9, 0, 1); gate = g * g * (3 - 2 * g); s.rel = ~E; q = np.maximum(-d, 0); vein = blur(gate * (6.0 * dome(q + .4, 3.0) + 9.5 * dome(np.maximum(q - 2.5, 0), 11)), 6)
        return np.where(E, b + 6.0 * dome(d, 12) + roof * dome(d, 6), b + vein)
    def rook(s):
        e = s.edge(); co, _ = pick(s.sat > .28, big=60); d = s.sd(soft(s.sat, .14, .42) * grow(co, 2)); w = s.border(e, d > 0); fr = e < w; W = (d < 0) & ~fr; s.rel = W
        b = np.minimum(e * 14.0 / np.clip(w, 12, 30), 14.0); l = blur(up2(s.lum), 10); cr = np.clip((gb(up2(s.lum), 22) - l) / .10, -.4, 1); s.floor = 17.0
        pan = np.where(fr, b, 12.5 + 4.5 * np.clip((e - w) / 8, 0, 1)); q = np.maximum(-d, 0); return np.where(W, pan + 21 * dome(q, 19) * (1 - .20 * blur(np.clip(cr, -.2, 1) * np.clip((q - 2) / 4, 0, 1), 8)), pan)
    def king(s):
        e = s.edge(); gr = s.px[..., 1] - np.maximum(s.px[..., 0], s.px[..., 2]); G, _ = pick(fill(blur((gr > .05).astype(np.float32), 1) > .45), big=80); bk, _ = pick(blur(((s.lum < .45) & (s.sat < .10)).astype(np.float32), 1) > .55, big=700)
        dB = s.sd(soft(.56 - s.lum, 0, .16) * grow(bk, 2), 40, 2); dg = s.sd(G.astype(np.float32), 30, 3); w = s.border(e, dB > 0, 30, 60); fr = e < w; Mi = ~(dB > 0) & ~fr; s.rel = Mi; s.floor = 8.0
        ds = blur(np.minimum(np.maximum(-dB, 0), np.maximum(e - w + 1.5, 0) + 60 * (dg > -4)), 2); pit = 8.0 + 5.0 * (1 - np.clip((e - w) / 3, 0, 1))
        # middle rail; round every stone a mitred frame that slopes outwards; the stone starts a little lower and rises to its edges
        g = blur(dg, 3); rail = 8 + 8.5 * dome(ds, 12); frame = 23.5 - .95 * np.maximum(-g - 7, 0); gem = np.minimum(19.0 + np.minimum(.95 * np.maximum(g, 0), 11), 23.5 + 0 * g + np.where(g > 2.2, 99, 0)); k = np.clip((g + 1.6) / 2.4, 0, 1)
        inner = np.where(dB > 0, pit, np.maximum(rail, frame)); inner = blur(inner, 4); s.rel = Mi | (dg > 0)
        return np.where(fr, np.minimum(e * 13.0 / np.clip(w, 10, 24), 13.0), inner * (1 - k) + gem * k)
    def bishop(s):
        e = s.edge(); pu, _ = pick(s.sat > .22, big=40); pu = fill(pu); d = s.sd(np.maximum(soft(s.sat, .12, .34) * grow(pu, 1), pu & ~grow(~pu, 2))); A = d > 0; w = s.border(e, A); fr = e < w; rail, _ = pick(~A & ~fr & (e < 99) & (e > w + 3), big=3000); H = A.shape[0]; col = np.zeros_like(A)
        for r in range(H):                                                                 # inside the rail: the column of stones
            q = np.nonzero(rail[r])[0]
            if len(q) > 1: col[r, q.min():q.max() + 1] = True
        gem = A & col; s.gem = gem; s.rel = gem | rail; b = np.minimum(e * 9.0 / np.clip(w, 6, 14), 9.0); base = 9.0 + 4.5 * np.clip((e - w) / 20, 0, 1); s.floor = 9.0; q = np.maximum(d, 0)
        return np.where(fr, b, np.where(gem, 13 + 1.15 * np.minimum(np.minimum(2.5 * q, 1.4 + .90 * q), 3.7 + .22 * q), np.where(rail, base + 1 + 4.6 * dome(np.maximum(-d, 0), 4), base)))
    def knight(s):
        e = s.edge(); en, _ = pick(s.sat > .20, big=40); en = fill(en); d = s.sd(np.maximum(soft(s.sat, .10, .32) * grow(en, 1), en & ~grow(~en, 2)), 60, 2); E = d > 0; do = np.maximum(-d, 0); w = 11.0; rope = ~E & (do < w)
        va = soft(valley(blur(up2(s.lum), 2), 6), .05, .11) * rope * (do > 2.5); dv = np.clip(-sdf(blur(va, 2), 24) / 2, 0, 12); b = np.minimum(e * .30, 11.0); s.floor = 11.0; s.rel = E | rope
        rim = blur(9.5 * dome(np.minimum(np.minimum(do + 1.0, dv + .6), np.maximum(w - do, 0) + .3), 4.6), 5); return np.where(E, np.maximum(b, 11) + 2 + 11 * dome(d, 17), np.where(rope, np.maximum(b, 11 * np.clip((w - do) / 3, 0, 1)) + rim, b)).astype(np.float32)

def mesh(P, hilt):
    """both faces on one grid that follows the outline: vertices (sword lengths), quads, and each vertex's place in its own sheet"""
    F = {v: Face(P, v, hilt[v]) for v in ("front", "back")}; A, B = F["front"], F["back"]; sc = A.S.sc
    n = min(A.top, B.top); z = np.linspace(SPEC[P]["z0"], 1.0, int(n * 1.35)); rf = [A.S.rb + z * A.S.sc - A.r0, B.S.rb + z * B.S.sc - B.r0]
    at = lambda a, r: np.interp(r - .5, np.arange(len(a)), a); LF, RF = at(A.L, rf[0]), at(A.R, rf[0]); LB, RB = at(B.L, rf[1]), at(B.R, rf[1])
    L, R = (LF - A.S.cx) / A.S.sc, (RF - A.S.cx) / A.S.sc                          # the front sheet's outline leads
    N = int((R - L).max() * sc * 1.45); u = np.linspace(0, 1, N); O = []
    for v, f, r, l_, r_ in (("front", A, rf[0], LF, RF), ("back", B, rf[1], LB, RB)):
        uu = u if v == "front" else 1 - u; c = l_[:, None] + (r_ - l_)[:, None] * uu; rr = np.repeat(r[:, None], N, 1); x = L[:, None] + (R - L)[:, None] * u
        gy, gx = rr * 2 - .5, (c - f.x0) * 2 - .5; i = np.clip(gy, 0, f.h.shape[0] - 1.001); j = np.clip(gx, 0, f.h.shape[1] - 1.001); a, b = i.astype(int), j.astype(int); p, q = i - a, j - b; H = f.h
        h = (H[a, b] * (1 - q) + H[a, b + 1] * q) * (1 - p) + (H[a + 1, b] * (1 - q) + H[a + 1, b + 1] * q) * p; h[:, 0] = h[:, -1] = 0; h[-1] = 0
        t = np.interp(z, [0, .90, .985, 1], [EDGE, EDGE, 1.2, .5])[:, None] * f.S.sc / 1500; hb = Face.HB[P]; h = np.where(h < hb, t + h * (1 - t / hb), h)     # the cutting edge has a little thickness of its own
        O.append((x, h / f.S.sc, np.repeat(z[:, None], N, 1), c, rr + f.r0))
    return F, O, z, u
def build(P, V, T, K):
    hilt = {}; q = ~np.isin(K, PARTS[P])
    for v in ("front", "back"): S = Sheet(P, v); tri, dep, _, _ = raster(S, V, T[q], (0, 0), cull=False); tri, _ = close(tri, dep); hilt[v] = grow(tri >= 0, 2)
    return mesh(P, hilt)
def shaded(f, d=(-.45, .5, .74)):                                                # a quick look at a relief, no renderer
    h = f.h; n = np.dstack([-(np.roll(h, -1, 1) - np.roll(h, 1, 1)), -(np.roll(h, -1, 0) - np.roll(h, 1, 0)), np.ones_like(h)]); n /= np.linalg.norm(n, axis=2, keepdims=True); L = np.array(d) / np.linalg.norm(d); s = np.clip(n @ L, 0, 1) * .85 + .1; return np.where(up2(f.inside.astype(np.float32)) > .5, s, 1)
if __name__ == "__main__":
    P = sys.argv[1]; D, W = np.load(os.path.join(HERE, P, "work", "stage1.npz")), np.load(os.path.join(HERE, P, "work", "warp.npz")); F, O, z, u = build(P, W["V"].astype(np.float64), D["T"], D["K"])
    for v in F: f = F[v]; print(P, v, "grid", O[0][0].shape, "row depth off (px): median", np.median(np.abs(f.row_err)).round(1), "90%", np.percentile(np.abs(f.row_err), 90).round(1), "stretch", f.k.min().round(2), f.k.max().round(2), "max h", f.h.max().round(1), flush=True)
    np.savez(os.path.join(HERE, P, "work", "blade.npz"), **{f"{a}{i}": x.astype(np.float32) for i, o in enumerate(O) for a, x in zip("xyzcr", o)})
    if len(sys.argv) > 2:
        L = []
        for v in F: f = F[v]; L += [np.transpose(f.px, (1, 0, 2)), np.repeat(np.transpose(shaded(f)[::2, ::2])[..., None], 3, 2)]
        w = min(a.shape[1] for a in L); o = np.concatenate([np.pad(a[:, :w], ((0, 6), (0, 0), (0, 0)), constant_values=1) for a in L], 0); save(sys.argv[2], o)

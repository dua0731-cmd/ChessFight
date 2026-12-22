# Sword skins Set1: things the five pieces share when a height picture is made from a sheet (all in sheet pixels, row 0 = top).
import numpy as np
from field import *

class Win:
    """a cut-out of a sheet: columns c0..c1, rows r0..r1; X, Y stay the sheet's own pixel coordinates"""
    def __init__(w, S, I, c0, c1, r0, r1, cls=None):
        w.x0, w.r0, w.at = c0, r0, (slice(r0, r1), slice(c0, c1)); w.h, w.w = r1 - r0, c1 - c0; w.X, w.Y = np.arange(c0, c1)[None] + .5, np.arange(r0, r1)[:, None] + .5
        w.I = I[w.at]; w.lum = w.I.mean(2); w.K = None if cls is None else cls[w.at]
    def cut(w, a): return a[w.at]
    def row(w, v): return np.asarray(v, float)[w.r0:w.r0 + w.h, None]

def side_edges(cov, lo=None, hi=None):
    """left and right outline per row, to a fraction of a pixel (nan where the row is empty); lo / hi: columns to look in"""
    h, w = cov.shape; a, b = lo or 0, hi or w; c = cov[:, a:b]; on = c > .5; ok = on.any(1); L = np.full(h, np.nan); R = np.full(h, np.nan); r = np.nonzero(ok)[0]
    i = np.argmax(on[r], 1); j = c.shape[1] - 1 - np.argmax(on[r][:, ::-1], 1); g = lambda y, x: c[y, np.clip(x, 0, c.shape[1] - 1)]
    p, q = g(r, i - 1), g(r, i); L[r] = a + i - .5 + (.5 - p) / np.maximum(q - p, 1e-3); p, q = g(r, j), g(r, j + 1); R[r] = a + j + .5 + (p - .5) / np.maximum(p - q, 1e-3); return L, R

def fill(v, i0=None, i1=None):
    """gaps of a per-row curve bridged straight; rows outside i0..i1 are taken as gaps"""
    v = np.array(v, float); i = np.arange(len(v)); ok = ~np.isnan(v)
    if i0 is not None: ok &= i >= i0
    if i1 is not None: ok &= i <= i1
    return np.interp(i, i[ok], v[ok])

def smooth_rows(v, corners, sig, k=2, r0=None, r1=None):
    """an edge as a function of the row, smoothed between its corners (rows)"""
    v = np.array(v, float); ok = ~np.isnan(v); i = np.arange(len(v)); v = np.interp(i, i[ok], v[ok]); r0 = i[ok][0] if r0 is None else r0; r1 = i[ok][-1] if r1 is None else r1; c = [r0] + [int(x) for x in corners if r0 < x < r1] + [r1]; o = v.copy()
    for a, b in zip(c[:-1], c[1:]):
        g = v[a:b + 1]
        if len(g) > 2 * k + 3: m = med(g, k); s = min(sig, len(g) / 5); o[a:b + 1] = gauss(m, s) if s > .5 else m
    for x in c[1:-1]: o[x] = (o[x - 1] + o[x + 1]) / 2                # the corner itself
    return o

def between(W, L, R, top=None, bot=None):
    """signed distance to a shape given by its left and right edge per row (whole-sheet arrays; inside > 0); top / bot: straight ends"""
    sl = lambda e: 1 / np.sqrt(1 + gauss(np.gradient(e), 2) ** 2); d = np.minimum((W.X - W.row(L)) * W.row(sl(L)), (W.row(R) - W.X) * W.row(sl(R)))
    if top is not None: d = np.minimum(d, W.Y - top)
    if bot is not None: d = np.minimum(d, bot - W.Y)
    return d.astype(np.float32)

def rect(X, Y, x0, x1, y0, y1, cut=0.0):
    """signed distance to a box with cut corners"""
    dx, dy = np.minimum(X - x0, x1 - X), np.minimum(Y - y0, y1 - Y); d = np.minimum(dx, dy); return (np.minimum(d, (dx + dy - cut) / np.sqrt(2)) if cut else d).astype(np.float32)

def crevice(lum, mask, sig=5, t=.10):
    """the dark drawn lines between raised shapes (inside mask)"""
    w = gb(mask.astype(np.float32), sig); m = gb(np.where(mask, lum, 0), sig) / np.maximum(w, 1e-3); return mask & (blur(lum, 1) < m - t)

def pillow(lum, mask, D=4.0, sig=5, t=.10, sm=1):
    """0 .. 1: every shape between dark lines swells to a round cushion, D pixels to full height"""
    k = mask & ~crevice(lum, mask, sig, t); d = sdf(k.astype(np.float32), int(D) + 3, 1); return blur(dome(np.maximum(d, 0) / D), sm)

def detail(lum, mask, s0=1, s1=8, lim=.25):
    """drawn light and shade as a small relief: finer than s1 pixels"""
    w = gb(mask.astype(np.float32), s1); m = gb(np.where(mask, lum, 0), s1) / np.maximum(w, 1e-3); return np.clip(np.where(mask, blur(lum, s0) - m, 0), -lim, lim)

def tones(I, K, q=(35, 68)):
    """one plain colour per class (linear): the mean of its pixels between two brightness percentiles"""
    l = I.mean(2); o = []
    for k in range(K.shape[2]):
        m = K[..., k] > .9
        if m.sum() < 50: o.append((.5, .5, .5)); continue
        a, b = np.percentile(l[m], q); m &= (l >= a) & (l <= b); o.append((np.clip(I[m], 0, 1) ** 2.2).mean(0))
    return np.array(o, np.float32)

def walls(K, tone, inside, sig=2):
    """wall colour and wall class of every pixel: the classes just inside the outline, in their plain tones"""
    w = K * inside[..., None]; g = lambda s: np.dstack([gb(w[..., k], s) for k in range(K.shape[2])]); o = g(sig)
    for s in (sig * 3, sig * 9): o = o + 1e-3 * g(s)
    n = o / np.maximum(o.sum(2, keepdims=True), 1e-9); return (n @ tone).astype(np.float32), n.astype(np.float32)

def ring_pillow(l, D, sig=5, t=.08, sm=1):
    """pillow() on a surface that closes round the axis: l = brightness (rows, angles)"""
    p = max(int(3 * sig), 8); a = np.concatenate([l[:, -p:], l, l[:, :p]], 1).astype(np.float32); return pillow(a, np.ones_like(a, bool), D, sig, t, sm)[:, p:-p]
def ring_detail(l, s0=1, s1=6, lim=.2):
    p = max(3 * s1, 8); a = np.concatenate([l[:, -p:], l, l[:, :p]], 1).astype(np.float32); return detail(a, np.ones_like(a, bool), s0, s1, lim)[:, p:-p]

def strand(G, cx, half, per, r0, r1, n=61, lim=.92):
    """a cord wound round a shaft: G = how much cord each pixel shows, per = rows between strands (r1 - r0 a multiple of it).
    Angles off the middle and the row of one strand there"""
    th = np.linspace(-np.arcsin(lim), np.arcsin(lim), n); x = cx + half * np.sin(th); r = np.arange(r0, r1) + .5; g = samp(G, np.broadcast_to(x, (len(r), n)), np.broadcast_to(r[:, None], (len(r), n)))
    z = (g * np.exp(2j * np.pi * r[:, None] / per)).sum(0); ph = np.unwrap(np.angle(z)); return th, ph * per / (2 * np.pi), np.abs(z) / np.maximum(g.sum(0), 1e-6)

class Wound:
    """the path of `starts` cords (rows per apart in one view) round a shaft, read off the front and back sheets and closed into
    a real helix; row(TH) = row of cord 0 at an angle; resheet() brings the cords of the side pictures S and L onto it"""
    def __init__(s, S, G, cx, half, depth, per, starts, r0, r1, order=4, stiff=.4):
        s.per, s.starts = per, starts; tf, pf, qf = strand(G["F"], cx, half, per, r0, r1); tb, pb, qb = strand(G["B"], cx, half, per, r0, r1); ts, ps, qs = strand(G["S"], S.sx, depth, per, r0, r1)
        sl = np.sign(np.polyfit(tf, pf, 1)[0]); s.lead = sl * per * starts; c = np.abs(tf) < 1.05; TF, TB = tf[c], np.pi - tb[c]; F, B = pf[c] - s.lead * TF / (2 * np.pi), pb[c] - s.lead * TB / (2 * np.pi)
        B = B + per * np.round((np.median(F) - np.median(B)) / per); th = np.r_[TF, TB]; y = np.r_[F, B]; f = lambda t: np.stack([np.ones_like(t)] + [g(k * t) for k in range(1, order + 1) for g in (np.sin, np.cos)], -1)
        s.c = np.linalg.solve(f(th).T @ f(th) + np.diag([1e-3] + [stiff * k ** 4 for k in range(1, order + 1) for _ in (0, 1)]), f(th).T @ y); s.f = f; e = f(th) @ s.c - y; print("WOUND per", round(per, 2), "lead", s.lead, "front - back", round(float(np.median(F) - np.median(B)), 2), "fit rms", round(float(np.sqrt((e ** 2).mean())), 2), "clear", [round(float(np.median(q)), 2) for q in (qf, qb, qs)])
        s.G, s.S, s.depth, s.rr = G, S, depth, (r0, r1)
    def row(s, TH): t = (TH + np.pi) % (2 * np.pi) - np.pi; k = np.round((TH - t) / (2 * np.pi)); return s.f(t) @ s.c + s.lead * t / (2 * np.pi) + s.lead * k
    def resheet(s, pics, lo, hi, extra=6):
        """the side pictures' rows lo..hi moved so that their cords lie on the model's; pics: dicts with S and L, changed in place"""
        S = s.S; c = np.arange(int(S.sx - s.depth - extra), int(S.sx + s.depth + extra) + 1); u = np.arcsin(np.clip((c + .5 - S.sx) / s.depth, -1, 1)); per = s.per; said = []
        for k in "SL":
            ts, ps, _ = strand(s.G[k], S.sx, s.depth, per, *s.rr); TH = np.pi / 2 + u if k == "S" else -np.pi / 2 - u; d = np.interp(np.clip(u, ts[0], ts[-1]), ts, ps) - s.row(TH); d = gauss(d - per * np.round(np.median(d) / per), 3); said.append(round(float(np.median(d)), 1))
            R = np.arange(lo, hi)[:, None] + .5 + d[None]; R = np.where(R > hi - 5, R - per, np.where(R < lo + 6, R + per, R)); X = np.broadcast_to(c[None] + .5, R.shape)
            for p in pics: p[k][lo:hi, c] = samp(p[k].copy(), X, R)
        print("side cords moved by", said)
    def off(s, r, TH): return (np.asarray(r, float)[:, None] - s.row(TH)[None] + s.per / 2) % s.per - s.per / 2

def flip_side(S, a, r0=None, r1=None):
    """a side picture for the left face: the same front and back edge, or (rows r0..r1) turned half round"""
    o = a.copy()
    if r0 is not None: Y, X = np.meshgrid(np.arange(r0, r1) + .5, 2 * S.sx - (np.arange(S.w) + .5), indexing='ij'); o[r0:r1] = samp(a, X, Y)
    return o
def bend_side(S, pics, k, lo, hi, front, back, y0, y1):
    """the side picture k (S or L) bent so that what crosses its two seams meets the front and back sheets: front, back = lists
    of (row on the model, row in the picture) at the depths y0 (front seam) and y1"""
    c = np.arange(int(S.sx - 60), int(S.sx + 60)); r = np.arange(lo, hi) + .5; g = [np.interp(r, [lo] + [p[0] for p in q] + [hi], [lo] + [p[1] for p in q] + [hi]) for q in (front, back)]; t = np.clip((c + .5 - S.sx - y0) / (y1 - y0), 0, 1); R = g[0][:, None] * (1 - t) + g[1][:, None] * t; X = np.broadcast_to(c + .5, R.shape)
    for p in pics: p[k][lo:hi, c] = samp(p[k].copy(), X, R)

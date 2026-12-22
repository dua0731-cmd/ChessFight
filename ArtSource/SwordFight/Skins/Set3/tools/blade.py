# Sword skins Set3: the blade, cut anew from the concept sheet. Outline, silver bevel, lacquer panel and every inlay are
# the sheet's own shapes (signed distances of its material classes); front and back carry the same relief.
import numpy as np
from sheetlib import *

def edt(mask, D):
    """distance (pixels, up to D) from every True pixel to the nearest False one"""
    h, w = mask.shape; idx = np.arange(w)[None, :]
    off = ~mask
    a = np.maximum.accumulate(np.where(off, idx, -10**6), 1); b = np.minimum.accumulate(np.where(off, idx, 10**6)[:, ::-1], 1)[:, ::-1]
    d = np.minimum(np.minimum(idx - a, b - idx), D).astype(np.float32) ** 2; o = np.full(d.shape, float(D * D), np.float32)
    for k in range(-D, D + 1):
        s = np.roll(d, k, 0)
        if k > 0: s[:k] = D * D
        elif k < 0: s[k:] = D * D
        np.minimum(o, s + k * k, out=o)
    return np.sqrt(o)
def signed(mask, D, sm): return blur(edt(mask, D) - edt(~mask, D) + np.where(mask, -0.5, 0.5), sm)
def up2(a):
    """bilinear x2 (pixel centres kept)"""
    for ax in (0, 1):
        n = a.shape[ax]; i = (np.arange(2 * n) + 0.5) / 2 - 0.5; i0 = np.clip(np.floor(i).astype(int), 0, n - 1); i1 = np.minimum(i0 + 1, n - 1)
        f = np.clip(i - i0, 0, 1).astype(np.float32); f = f[:, None] if ax == 0 else f[None, :]
        if a.ndim == 3: f = f[..., None]
        a = np.take(a, i0, ax) * (1 - f) + np.take(a, i1, ax) * f
    return a

def flood(seed, allow):
    """pixels of `allow` reached from `seed` (row / column sweeps until nothing changes)"""
    r = seed & allow
    while True:
        n0 = r.sum()
        for ax in (0, 1):
            for fl in (False, True):
                a = np.flip(r, ax) if fl else r; al = np.flip(allow, ax) if fl else allow
                i = np.arange(a.shape[ax]); i = i[:, None] if ax == 0 else i[None, :]
                last_no = np.maximum.accumulate(np.where(al, -1, i), ax); last_yes = np.maximum.accumulate(np.where(a, i, -1), ax)
                a = al & (last_yes > last_no); r = r | (np.flip(a, ax) if fl else a)
        if r.sum() == n0: return r

class Crop:
    def __init__(s, S, x0, x1, y0, y1):
        q = (slice(y0, y1), slice(x0, x1)); s.px, s.cls, s.lum = S.px[q], S.cls[q], S.lum[q]; s.h, s.w = s.lum.shape; s.x0, s.y0 = x0, y0

def gauss(a, sig, axis=0):
    n = int(3 * sig) + 1; k = np.exp(-0.5 * (np.arange(-n, n + 1) / sig) ** 2); k /= k.sum()
    return np.convolve(np.pad(a, n, mode='reflect', reflect_type='odd'), k, 'valid')

def robust_line(y, v, deg=3):
    """a smooth curve through an edge, rows where something hides the edge rejected"""
    q = np.ones(len(y), bool); t = (y - y.mean()) / max(np.ptp(y) / 2, 1)
    for lim in (12, 6, 3, 2, 1.5, 1.2):
        f = np.polyfit(t[q], v[q], 1 if lim > 3 else deg); r = np.abs(v - np.polyval(f, t)); n = r < max(lim, np.median(r) * 1.5)
        if n.sum() > 0.25 * len(y): q = n
    return lambda yy: np.polyval(f, (yy - y.mean()) / max(np.ptp(y) / 2, 1))

def gb(a, sig):
    """wide gaussian blur (three box passes), any radius at the same cost"""
    a = a.astype(np.float32); r = max(int(round(sig)), 1)
    for ax in (0, 1):
        for _ in range(3):
            c = np.cumsum(np.concatenate([np.repeat(np.take(a, [0], ax), r + 1, ax), a, np.repeat(np.take(a, [-1], ax), r, ax)], ax), ax, dtype=np.float64); n = a.shape[ax]
            a = ((np.take(c, np.arange(n) + 2 * r + 1, ax) - np.take(c, np.arange(n), ax)) / (2 * r + 1)).astype(np.float32)
    return a

def classify(px2, o):
    """(lacquer, shell) masks of an enlarged piece of the sheet. Lacquer is dark, neutral ground wider than a drawn line
    (o.open); an inlay keeps its dark strands and white glints. o.fw: the inlays are framed in silver this wide (tiles)."""
    lum2 = px2.mean(2); cool = np.maximum(px2[..., 1], px2[..., 2]) - px2[..., 0]; r = max(int(2 * o.get("open", 1.5)), 1)
    dark = (blur(lum2, 2) < o.get("lac_lum", 0.26)) & (blur(cool, 2) < o.get("lac_cool", 0.075))
    er = edt(dark, r + 2) > r; lac = dark & (edt(~er, r + 4) <= r + 1.8)
    sat = px2.max(2) - px2.min(2); cm = blur(((cool > o.get("cool", 0.10)) & (lum2 > 0.12)) | ((sat > 0.085) & (cool > 0.03) & (lum2 > 0.2)), 2) > 0.5
    if o.get("fw") is not None: shell = (signed(~lac, 30, 3) / 2 > o["fw"]) & (gb(cm, 9) > o.get("near", 0.22))
    else:
        if o.get("only_shell"): return lac, ~lac & (gb(cm, 10) > o.get("near", 0.06))    # shell lies straight on the lacquer
        shell = blur(cm, o.get("fill", 3)) > 0.45; e = np.zeros_like(shell); e[:2] = e[-2:] = e[:, :2] = e[:, -2:] = True
        holes = ~shell & ~flood(e, ~shell); shell |= holes & ~flood(edt(holes, 16) > 2 * o.get("hole", 4), holes)
    return lac, shell & ~lac

def contour(mask):
    """the longest boundary loop of a mask as points (x, y), one per pixel step"""
    a = np.pad(mask, 1); nx = {}
    def add(ys, xs, d0, d1):
        for y, x in zip(ys.tolist(), xs.tolist()): nx.setdefault((x + d0[0], y + d0[1]), []).append((x + d1[0], y + d1[1]))
    add(*np.nonzero(a & ~np.roll(a, 1, 0)), (0, 0), (1, 0)); add(*np.nonzero(a & ~np.roll(a, -1, 1)), (1, 0), (1, 1))
    add(*np.nonzero(a & ~np.roll(a, -1, 0)), (1, 1), (0, 1)); add(*np.nonzero(a & ~np.roll(a, 1, 1)), (0, 1), (0, 0)); best = []
    while nx:
        st = next(iter(nx)); c = st; loop = []
        while c in nx:
            loop.append(c); q = nx[c]; n = q.pop()
            if not q: del nx[c]
            c = n
        if len(loop) > len(best): best = loop
    return np.array(best, float) - 1

def smooth_loop(P, corners, sig):
    """a boundary loop smoothed along itself between its corners"""
    n = len(P); ids = sorted({int(np.argmin(np.hypot(P[:, 0] - x, P[:, 1] - y))) for x, y in corners}); out = []
    for i, a in enumerate(ids):
        b = ids[(i + 1) % len(ids)]; seg = P[np.arange(a, b + 1 if b > a else b + n + 1) % n]
        s_ = min(sig, (len(seg) - 2) / 3.2)
        if s_ > 0.7:
            q = np.stack([gauss(seg[:, 0], s_), gauss(seg[:, 1], s_)], 1); t = np.minimum(np.arange(len(seg)), np.arange(len(seg))[::-1])
            f = np.clip(t / (2 * s_), 0, 1)[:, None]; seg = seg[[0]] * (1 - np.linspace(0, 1, len(seg))[:, None]) * 0 + q * f + (seg * 0.5 + q * 0.5) * (1 - f); seg[0], seg[-1] = P[a], P[b % n]
        k = np.unique(np.r_[np.arange(0, len(seg) - 1, 5)]); out.append(seg[k])
    return np.vstack(out)

def poly_sd(P, X, Y):
    """exact signed distance (inside > 0) of points to a closed polyline"""
    A, B = P.astype(np.float32), np.roll(P, -1, 0).astype(np.float32); D = B - A; L = np.maximum((D ** 2).sum(1), 1e-9); o = np.empty(len(X), np.float32)
    for i in range(0, len(X), 16000):
        x, y = X[i:i + 16000, None].astype(np.float32), Y[i:i + 16000, None].astype(np.float32); dx, dy = x - A[:, 0], y - A[:, 1]
        t = np.clip((dx * D[:, 0] + dy * D[:, 1]) / L, 0, 1); d = np.sqrt(((dx - t * D[:, 0]) ** 2 + (dy - t * D[:, 1]) ** 2).min(1))
        c = ((A[:, 1] > y) != (B[:, 1] > y)) & (x < D[:, 0] * (y - A[:, 1]) / np.where(D[:, 1] == 0, 1, D[:, 1]) + A[:, 0]); o[i:i + 16000] = np.where(c.sum(1) % 2 == 1, d, -d)
    return o

def free_edge(val, ok, lo, top, sig):
    """a blade edge that follows the sheet's own curve, run on straight below row lo"""
    ys = np.arange(len(val)); i = np.nonzero(ok)[0]; lo = max(lo, int(i.min())); a = np.interp(ys, i, val[i]).astype(float); seg = a[lo:top + 1]
    seg = np.array([np.median(seg[max(0, j - 6):j + 7]) for j in range(len(seg))]); a[lo:top + 1] = gauss(seg, sig); k = np.polyfit(ys[lo:lo + 40], a[lo:lo + 40], 1); a[:lo] = np.polyval(k, ys[:lo]) + a[lo] - np.polyval(k, lo); return a

def rows_edge(val, ok, lo, sh, top, sig=(16, 4), med=20, deg=3):
    """a blade edge as a function of the row: robust and very smooth below the shoulder, lightly smoothed above it,
    run on straight below row lo"""
    ys = np.arange(len(val)); i = np.nonzero(ok)[0]; a = np.interp(ys, i, val[i]).astype(float)
    k = i[(i >= lo) & (i <= sh)]; low = robust_line(k, val[k].astype(float), deg)(ys)
    up = np.array(a); seg = a[sh:top + 1]; up[sh:top + 1] = gauss(np.array([np.median(seg[max(0, j - 3):j + 4]) for j in range(len(seg))]), sig[1]); up[sh:top + 1] += low[sh] - up[sh]
    t = np.clip((ys - sh) / max(top - sh, 1), 0, 1); up[sh:top + 1] -= (low[sh] - gauss(seg, sig[1])[0]) * t[sh:top + 1]
    return np.where(ys <= sh, low, up)

def build(S0, c):
    """c: cut (sheet row from the bottom where the guard begins), hide (circles (cx, cy, r) the guard covers), ext (rows the
    blade runs on below the cut), Hb, recess, roof, dome, x0/x1 crop. Returns the mesh arrays in sheet pixels (x, height,
    row) and the class images (whole sheet, x2)."""
    ox, oy = c["x0"], c["cut"] - c.get("ext", 60) - 4; S = Crop(S0, c["x0"], c["x1"], oy, min(S0.rt + 14, S0.h))
    h, w = S.h, S.w; Y, X = np.mgrid[0:h, 0:w]; lo = c["cut"] - oy; top = S0.rt - oy; sh = c["shoulder"] - oy; ys = np.arange(h)
    white = S.px.min(2) > 0.90; edge = np.zeros((h, w), bool); edge[:, :2] = edge[:, -2:] = edge[-2:] = True; edge[:lo] = False
    m = ~flood(edge, white); m[:lo] = False
    cls, lum = S.cls, S.lum; hidden = Y < lo + 2
    for cx, cy, r in c.get("hide", []): hidden |= (X + ox - cx) ** 2 + (Y + oy - cy) ** 2 < r * r
    straight = c.get("rows_panel", True); DD = 150
    if straight:
        ok = m.any(1); ok[:lo + 3] = False; l = np.where(ok, np.argmax(m, 1), 0.0); r = np.where(ok, w - np.argmax(m[:, ::-1], 1), 0.0)
        top = int(np.nonzero(ok)[0].max()); fr = c.get('free'); L, Rr = (free_edge(l, ok, lo + 3, top, fr), free_edge(r, ok, lo + 3, top, fr)) if fr else (rows_edge(l, ok, lo + 3, sh, top), rows_edge(r, ok, lo + 3, sh, top))
        inner = (lum < c.get('lac_lum', 0.34)) | (cls == SHELL); d = np.minimum(X - L[:, None], Rr[:, None] - X); inner &= (d > c.get("bev_min", 5)) & ~hidden
        okp = inner.sum(1) > 3; okp[:max(lo + 3, c.get('panel_from', 0) - oy)] = False; ptop = int(np.nonzero(okp)[0].max())
        pl, pr = np.where(okp, np.argmax(inner, 1), 0.0), np.where(okp, w - np.argmax(inner[:, ::-1], 1), 0.0)
        shp = min(c.get('panel_shoulder', c['shoulder']) - oy, ptop - 5); pl, pr = (free_edge(pl, okp, lo + 3, ptop, fr), free_edge(pr, okp, lo + 3, ptop, fr)) if fr else (rows_edge(pl, okp, lo + 3, shp, ptop), rows_edge(pr, okp, lo + 3, shp, ptop))
        if c.get("sym", True):
            mid = np.median((L + Rr)[lo + 5:sh] / 2); hw = (Rr - L) / 2; hp_ = (pr - pl) / 2; L, Rr, pl, pr = mid - hw, mid + hw, mid - hp_, mid + hp_
        yy = (np.arange(2 * h) + 0.5) / 2 - 0.5; xx = ((np.arange(2 * w) + 0.5) / 2)[None, :]; f = lambda a: np.interp(yy, ys, a)[:, None]
        m2 = (xx > f(L)) & (xx < f(Rr)) & (yy[:, None] <= top + 0.5); pn2 = (xx > f(pl)) & (xx < f(pr)) & (yy[:, None] <= ptop + 0.5) & m2
        
        def dist(a, b, t):                                  # signed distance to two smooth edges (no pixel steps)
            sl = lambda e: 1 / np.sqrt(1 + np.interp(yy, ys, gauss(np.gradient(e), 3)) ** 2)[:, None]
            return np.minimum((xx - f(a)) * sl(a), (f(b) - xx) * sl(b)).astype(np.float32) + np.where(yy[:, None] > t, -(yy[:, None] - t), 0)
        sd, sp = np.clip(dist(L, Rr, top + 0.5), -60, None), np.clip(dist(pl, pr, ptop + 0.5), -60, None)
        k_ = 2 * ptop - 5; q = (sd[k_] > 1) & (sp[k_] < -0.5); bw = float(np.median((sd - sp)[k_][q]))                       # above the panel the two bevels run on and meet in a ridge
        sp = np.where(yy[:, None] > ptop + 0.5, np.minimum(sd - bw, -0.3), sp).astype(np.float32)
        t_ = np.clip((yy[:, None] - ptop + 24) / 22, 0, 1); t_ = t_ * t_ * (3 - 2 * t_); sp = np.where((sp < 0) & (yy[:, None] <= ptop + 0.5), np.minimum(sp + (sd - bw - sp) * t_, -0.01), sp).astype(np.float32)    # and nothing jumps where they do
    else:
        rows = np.arange(lo + 3, lo + 70); l = np.argmax(m[rows], 1); r = w - np.argmax(m[rows][:, ::-1], 1); pl, pr = np.polyfit(rows, l, 1), np.polyfit(rows, r, 1)
        m = np.where(Y < lo + 3, (X > np.polyval(pl, Y)) & (X < np.polyval(pr, Y)), m); d_out = edt(m, 90)
        bev = flood(m & (d_out <= 2.5), ((cls == SILVER) & (lum > 0.40)) | (d_out <= 2.5)) & ~hidden; panel = m & ~bev & (d_out > 3)
        q = np.nonzero((panel & ~hidden).sum(1) > 5)[0]; q = q[(q > lo + 10) & (q < lo + 130)]
        pl, pr = np.polyfit(q, [np.nonzero(panel[y])[0].min() for y in q], 1), np.polyfit(q, [np.nonzero(panel[y])[0].max() + 1 for y in q], 1)
        hy = c.get("hide_top", lo + 60 + oy) - oy; panel = np.where(Y < hy, (X > np.polyval(pl, Y)) & (X < np.polyval(pr, Y)), panel) & m
        gy2, gx2 = np.mgrid[0:h, 0:w]; res = []; cor = [(px_ - ox, py_ - oy) for px_, py_ in c.get("corners", [])]
        for mk, lim in ((m, 1e9), (blur(up2(panel.astype(np.float32)), 6)[::2, ::2] > 0.5, 1e9)):
            ys_ = np.nonzero(mk.any(1))[0]; y0_ = ys_.min(); xs_ = np.nonzero(mk[y0_])[0]
            P = smooth_loop(contour(mk), cor + [(xs_.min(), y0_), (xs_.max() + 1, y0_)], c.get("sig", 14)); res.append(P)
        near = edt(m, 4) > 0; near |= edt(~m, 5) < 4.5; sd = np.full((h, w), -4.0, np.float32); sp = np.full((h, w), -60.0, np.float32)
        sd[near] = poly_sd(res[0], gx2[near] + 0.5, gy2[near] + 0.5); sp[near] = poly_sd(res[1], gx2[near] + 0.5, gy2[near] + 0.5); sd, sp = up2(sd), up2(sp)
    inside = up2((~hidden).astype(np.float32)) > 0.5
    px2 = up2(S.px); lum2 = px2.mean(2); shell, silv = np.zeros(sp.shape, bool), np.zeros(sp.shape, bool)
    for x0_, x1_, y0_, y1_, o in [(int(round(a)), int(round(b)), d, e, f) for a, b, d, e, f in c["inlay"]]:                # boxes of inlay work: only there anything lies on the panel
        q = (slice(2 * max(y0_ - oy, 0), 2 * min(y1_ - oy, h)), slice(2 * max(x0_ - ox, 0), 2 * min(x1_ - ox, w))); la, sh_ = classify(px2[q], o); ov = o.get("over", 0.5)
        on = (sp[q] > ov) & inside[q]; sh_ &= on; si = ~la & on & ~sh_ if not o.get("only_shell") else np.zeros_like(la)
        si &= (sp[q] > 1.5) | (blur(sh_, 6) > 0.12); si &= (sp[q] > o.get("sil_in", 1.0)) | (blur(sh_, 6) > 0.12); si &= blur(si | sh_, 14) > 0.3; shell[q] |= sh_; silv[q] |= si
    shell = blur(shell, 1) > 0.5; silv = (blur(silv, 1) > 0.5) & ~shell
    for cx, cy, ri, ro in c.get("sil_rings", []): q = np.hypot((np.arange(2 * w)[None, :] + 0.5) / 2 + ox - cx, (np.arange(2 * h)[:, None] + 0.5) / 2 + oy - cy); silv |= (q < ro) & (q >= ri); shell &= q >= ro
    if "ridge" in c:                                        # the polished line along the middle of the panel
        x_, a_, b_, r_ = c["ridge"]; xr = (np.arange(2 * w)[None, :] + 0.5) / 2 + ox; yr = (np.arange(2 * h)[:, None] + 0.5) / 2 + oy; silv |= (np.abs(xr - x_) < r_) & (yr > a_) & (yr < b_) & (sp > 0.5) & ~shell
    X2 = (np.arange(2 * w)[None, :] + 0.5) / 2 + ox; Y2 = (np.arange(2 * h)[:, None] + 0.5) / 2 + oy
    pearl = np.zeros_like(shell); pe = np.zeros(shell.shape, np.float32)
    for cx, cy, r in c.get("pearls", []):
        q = np.hypot(X2 - cx, Y2 - cy); pearl |= q < r; pe = np.maximum(pe, np.sqrt(np.maximum(r * r - q ** 2, 0)))
    shell &= ~pearl; silv &= ~pearl
    ssh, ssi, spe = signed(shell, 24, 1) / 2, signed(silv, 24, 1) / 2, signed(pearl, 24, 1) / 2; srel = signed(shell | silv, 30, 1) / 2
    tx, ty = c.get("tip", (None, S0.rt)); dt = (Y2 - ty if tx is None else -np.hypot(X2 - tx, Y2 - ty)); Hb = c["Hb"] * (0.18 + 0.82 * np.clip(-dt / c.get("taper", 190), 0, 1) ** 0.75)
    d = np.maximum(sd, 0); hb = Hb * np.clip(d / np.maximum(d - np.minimum(sp, 0), 1.0), 0, 1)
    rim = np.clip(sp / 2.0, 0, 1); rim = rim * rim * (3 - 2 * rim); hp = Hb - c["recess"] * rim
    if c.get("roof"):
        xm = np.array([np.nan if not q.any() else np.nonzero(q)[0].mean() for q in sp > 0]); xm = np.nanmedian(xm); hw_ = np.maximum((sp > 0).sum(1) / 2, 1)[:, None]
        hp = hp + c["roof"] * np.clip(1 - np.abs(np.arange(2 * w)[None, :] - xm) / hw_, 0, 1) * rim
    H = np.where(sp > 0, hp, hb); t = np.clip(srel / c.get("D", 6), 0, 1); dome = np.sqrt(1 - (1 - t) ** 2)
    det = np.clip(blur(lum2, 3) - blur(lum2, 24), -0.25, 0.25) * np.clip(ssh, 0, 1)
    H = H + dome * c["dome"] * (1 + c.get("carve", 1.0) * det) + pe * c.get("pearl_k", 0.8); H = np.where(sd > 0, H, 0)
    aa = lambda s_: np.clip(s_ * 2 + 0.5, 0, 1)
    fields = c['fields']; fields[2 * oy:2 * (oy + h), 2 * ox:2 * (ox + w)] = np.stack([aa(sp), aa(ssh), aa(spe), aa(ssi)], -1)
    q = (slice(2 * oy, 2 * (oy + h)), slice(2 * ox, 2 * (ox + w))); c["smask"][q] = np.where(sd > -3, shell | pearl, c["smask"][q])
    gs = sd[1::2, 1::2]; hh = blur(H, 1)[1::2, 1::2]
    gy, gx = np.gradient(gs); gn = np.maximum(np.hypot(gx, gy), 0.4)
    ysg, xsg = np.mgrid[0:h, 0:w]; Xp, Yp = xsg + 0.75, ysg + 0.75; g4 = [gs[:-1, :-1], gs[1:, :-1], gs[:-1, 1:], gs[1:, 1:]]
    cell = (np.maximum.reduce(g4) > 0.4) & (np.minimum.reduce(g4) > -1.7); out = gs < 0.4; k = np.clip(gs / gn ** 2, -2.2, 2.2)
    Xq, Yq, hh = np.where(out, Xp - k * gx, Xp), np.where(out, Yp - k * gy, Yp), np.where(out, 0.0, hh)
    r_, c_ = np.nonzero(cell); use = np.zeros((h, w), bool)
    for a_, b_ in ((0, 0), (0, 1), (1, 0), (1, 1)): use[r_ + a_, c_ + b_] = True
    idx = -np.ones((h, w), int); idx[use] = np.arange(use.sum())
    return np.stack([Xq[use] + ox, hh[use], Yq[use] + oy], 1), np.stack([idx[r_, c_], idx[r_, c_ + 1], idx[r_ + 1, c_ + 1], idx[r_ + 1, c_]], 1)

def poly_mask(h, w, pts, ox, oy):
    Y, X = np.mgrid[0:h, 0:w]; X, Y = X + 0.5 + ox, Y + 0.5 + oy; r = np.zeros((h, w), bool); n = len(pts)
    for i in range(n):
        (x0, y0), (x1, y1) = pts[i], pts[(i + 1) % n]
        if y0 != y1: r ^= ((y0 > Y) != (y1 > Y)) & (X < (x1 - x0) * (Y - y0) / (y1 - y0) + x0)
    return r

def patch(S0, c):
    """A relief cut from a part of the sheet. c: box (x0, x1, row0, row1), poly (list of polygons) / circ, kind 'plate' (the
    whole ink inside: rounded edge R, thickness Ht, silver proud of the lacquer by rec) or 'inlay' (only what is not
    lacquer, standing on a given surface), dome, D, carve / carve_s (relief drawn from the sheet's shading on shell /
    silver), pearls, sil (keep silver). Returns (x, height, row) and quads; class + shade images are filled in place."""
    x0, x1, y0, y1 = c["box"]; S = Crop(S0, x0, x1, y0, y1); h, w = S.h, S.w; X2 = (np.arange(2 * w)[None, :] + 0.5) / 2 + x0; Y2 = (np.arange(2 * h)[:, None] + 0.5) / 2 + y0
    white = S.px.min(2) > 0.90; edge = np.zeros((h, w), bool); edge[:, :2] = edge[:, -2:] = edge[:2] = edge[-2:] = True
    m = ~flood(edge, white) if c.get("ink", True) else np.ones((h, w), bool)
    if "poly" in c or "circ" in c:
        q = np.zeros((h, w), bool)
        for p in c.get("poly", []): q |= poly_mask(h, w, p, x0, y0)
        for cx, cy, r in c.get("circ", []): q |= np.hypot(np.arange(w)[None, :] + 0.5 + x0 - cx, np.arange(h)[:, None] + 0.5 + y0 - cy) < r
        m &= q
    if "tight" in c:                                         # the coloured petals themselves (and their thin pale rim), not the ground round them
        cool = np.maximum(S.px[..., 1], S.px[..., 2]) - S.px[..., 0]; k_ = blur(((cool > .05) & (S.px.mean(2) > .2) & m).astype(np.float32), 1) > .5; k_ &= gb(k_, 5) > .3
        e = np.zeros((h, w), bool); e[:2] = e[-2:] = e[:, :2] = e[:, -2:] = True; k_ = ~flood(e, ~(edt(~k_, 6) < 2.5)); k_ = edt(k_, 6) > 2.5; m &= edt(~k_, 6) < c["tight"] + .5
    px2 = up2(S.px); lum2 = px2.mean(2); m2 = blur(up2(m.astype(np.float32)), c.get("smooth", 5)) > 0.5
    lac, shell = classify(px2, c)
    if "hexa" in c: cx, cy, rx = c["hexa"]; ax, ay = np.abs(X2 - cx), np.abs(Y2 - cy); hx = np.maximum(ay, ax * 0.866 + ay * 0.5) / 0.866; shell = hx < rx; lac = hx > c["hex_out"]
    if "rects" in c:                                         # tiles measured on the sheet: clean rounded rectangles in a silver frame
        k_ = c.get("rad", 4.0); q = np.full(shell.shape, -99.0, np.float32)
        for xa, xb, ya, yb in c["rects"]: dx, dy = np.abs(X2 - (xa + xb) / 2) - (xb - xa) / 2 + k_, np.abs(Y2 - (ya + yb) / 2) - (yb - ya) / 2 + k_; q = np.maximum(q, k_ - np.hypot(np.maximum(dx, 0), np.maximum(dy, 0)) - np.minimum(np.maximum(dx, dy), 0))
        shell = q > 0; lac = q < -c.get("frame", 3.4)
    pearl = np.zeros_like(shell); pe = np.zeros(shell.shape, np.float32)
    for cx, cy, r in c.get("pearls", []):
        q = np.hypot(X2 - cx, Y2 - cy); pearl |= q < r; pe = np.maximum(pe, np.sqrt(np.maximum(r * r - q ** 2, 0)) * (0 if c.get("ball") else 1))
    for g in c.get("solid", []): shell |= (up2(poly_mask(h, w, g, x0, y0).astype(np.float32)) > 0.5) & ~lac    # all ornament in here is shell
    if c.get("drawn"): shell[:] = True; lac[:] = False       # the whole piece keeps the sheet's own colours
    if c.get("no_lac"): lac[:] = False
    if "pearl_cut" in c: q = Y2 > c["pearl_cut"][0] + c["pearl_cut"][1] * (X2 - c["pearls"][0][0]) ** 2; pearl &= q; pe = np.where(q, pe, 0)    # petals in front of it
    rim = np.zeros_like(shell)
    for cx, cy, r in c.get("ring", []): rim |= np.hypot(X2 - cx, Y2 - cy) > r
    for g in c.get("inner", []): rim |= ~(up2(poly_mask(h, w, g, x0, y0).astype(np.float32)) > 0.5)    # a silver frame all round this outline
    if "pearl_poly" in c: q = blur(up2(poly_mask(h, w, c["pearl_poly"], x0, y0).astype(np.float32)), 3) > 0.5; pearl &= q; pe = np.where(q, pe, 0)
    for g in c.get("lac_poly", []): q = up2(poly_mask(h, w, g, x0, y0).astype(np.float32)) > 0.5; lac |= q; shell &= ~q
    if c.get("no_sil"): lac |= ~shell & ~pearl               # nothing silver inside the frame
    lac &= ~rim; shell &= ~rim
    for cx, cy, r in c.get("sil_circ", []): lac &= ~(np.hypot(X2 - cx, Y2 - cy) < r)
    if c["kind"] == "inlay":
        keep = shell if not c.get("sil") else ~lac; keep = keep & m2; keep = blur(keep, 1) > 0.5
        big = blur(keep, 12) > c.get("speck", 0.10); keep &= big; m2 = keep
    shell &= m2 & ~pearl; lac &= m2 & ~pearl; pearl &= m2; silv = m2 & ~shell & ~lac & ~pearl
    sd = signed(m2, int(2 * c.get("Rp", 70)) if c.get("puff") else 60, c.get("sm_sd", 3)) / 2; aa = lambda a, n=24: np.clip(signed(a, n, 1) + 0.5, 0, 1)
    soft = c["kind"] == "plate" and ("vb" in c or "round" in c or c.get("puff")) and "cull" not in c and not callable(c.get("base"))      # a round body
    ssh = signed(shell, 40, 4) / 2; prof = lambda t: np.sqrt(1 - (1 - np.clip(t, 0, 1)) ** 2)
    hp = np.clip(blur(lum2, 2) - blur(lum2, c.get("hp", 60)), -0.35, 0.35)
    wr = 0.0
    if c["kind"] == "plate":                               # outline without pixel steps
        P = contour(m2[::2, ::2]); near = edt(~m2[::2, ::2], 5) < 4.5; near |= m2[::2, ::2]; gy_, gx_ = np.mgrid[0:h, 0:w]
        q = np.full((h, w), -4.0, np.float32); q[near] = poly_sd(smooth_loop(P, [(a - x0, b - y0) for a, b in c.get("corners", [])] or [tuple(P[0])], c.get("sig", 3.0)), gx_[near] + 0.5, gy_[near] + 0.5)
        if c.get("one", True): sd = up2(q)
        if soft:                                             # its shell runs round the side, straight on over the outline the sheet draws
            b_ = (sd < 4.5) & (sd > -3.9); iy, ix_ = np.nonzero(b_); g1, g0 = np.gradient(gb(sd, 3)); n_ = np.maximum(np.hypot(g1, g0), 1e-3); k_ = (4.5 - sd[b_]) * 2
            jy, jx = np.clip(np.round(iy + g1[b_] / n_[b_] * k_).astype(int), 0, 2 * h - 1), np.clip(np.round(ix_ + g0[b_] / n_[b_] * k_).astype(int), 0, 2 * w - 1); s_ = shell.copy(); s_[b_] = (shell & (gb(shell, 9) > .33))[jy, jx]; s_ = blur(s_, 2) > .5; shell = np.where(b_, s_ & ~pearl & ~lac, shell); silv &= ~shell; ssh = signed(shell, 40, 4) / 2
        sdh = np.maximum(sd, 0.35); P1 = 1 - prof(sdh / c["R"]); E_ = c["Ht"] - min(c["Ht"], c.get("bev", 1.3 * c["R"])) * P1; H = E_ + 0.0; ssl = signed(~lac, 40, 2) / 2; H = H + c["rec"] * prof(ssl / c.get("Rs", 4)) * prof(sd / 3)
        if "round" in c:                                     # tube-like body: as thick as it is wide, up to the cap
            a_ = np.maximum(sd[::2, ::2], 0)
            for _ in range(c.get("round_n", 12)): a_ = np.maximum.reduce([a_] + [np.roll(a_, q, x) for q in (1, -1) for x in (0, 1)])
            a_ = up2(np.clip(gb(a_, 4), 2, c["round"])); s_ = np.clip(sd, 0.04, a_); rd = c.get("round_k", 1.0) * np.sqrt(np.maximum(2 * a_ * s_ - s_ * s_, 0))
            if "round_rows" in c: ra, rb = c["round_rows"]; wr = np.interp(S0.h - Y2, [ra, rb], [1, 0]); H = H - E_ * wr + rd * wr    # the foot below stays a plain plinth
            elif "round_at" in c: cxr, xa, xb = c["round_at"]; wr = np.interp(np.abs(X2 - cxr), [xa, xb], [0, 1]); H = H - E_ * wr + rd * wr    # only the ends are round
            else: H = H + rd
        vl = up2(c["vol"]) * np.where(blur(pearl, 6) > 0.5, c.get("pearl_vol", 1.0), 1.0) if "vol" in c else 0; H = H + (vl - (vl * (1 - prof(sdh / c["vb"])) if "vb" in c else np.minimum(vl, max(6, 1.3 * c["R"])) * P1) if "vol" in c else 0) + c.get("puff", 0) * prof(sd / c.get("Rp", 70)) * (1 - wr) + c.get("carve_s", 0) * hp * np.clip(signed(silv, 24, 2) / 6, 0, 1)
    else: H = np.zeros(sd.shape, np.float32) - 0.6 + (1.8 * np.clip(sd / 1.5, 0, 1) if c.get("sil") else 0) + (c["dome"] * 0.8 * prof(sd / c["D"]) * np.clip(signed(silv, 24, 2) / 2, 0, 1) if c.get("sil") else 0)
    H = H + c["dome"] * (np.clip(ssh / c["D"], 0, 1) if c.get("pyr") else prof(ssh / c["D"]) * np.clip(ssh / 1.8, 0, 1)) * (1 + c.get("carve", 1.2) * hp) + pe * c.get("pearl_k", 0.8)
    if "over" in c: cx, hw_, ra, h_ = c["over"]; H = np.maximum(H, h_ * np.clip((hw_ - np.abs(X2 - cx)) / 14, 0, 1) * np.clip((Y2 - (S0.h - ra)) / 8, 0, 1) * prof(np.maximum(sd, .35) / 2.5))      # lies on the blade, never under it
    if "thin" in c: cx, xa, xb, k_ = c["thin"]; k_ = np.interp(np.abs(X2 - cx), [xa, xb], [1, k_]); H = H * (k_ + (1 - k_) * wr)    # thinner towards the ends
    if c.get("pearl_ctr"):
        for cx, cy, r in c["pearls"]:                       # nothing in front of its outer side
            u = (X2 - cx) * np.sign(cx - (x0 + x1) / 2) if abs(cx - (x0 + x1) / 2) > 30 else np.full_like(X2, -99); H = np.where((np.hypot(X2 - cx, Y2 - cy) < r + 9) & (u > 0.25 * r), 0, H)
        H = np.where(pearl, np.maximum(pe, 0), H)        # a whole ball in the middle of the piece, not one half on each face
    sl = (slice(2 * y0, 2 * y1), slice(2 * x0, 2 * x1)); F, G = c["fields"], c["shade"]; put = m2 if c["kind"] == "plate" else blur(m2, 4) > 0.02
    new = np.stack([aa(lac) if c["kind"] == "plate" else np.zeros(sd.shape), aa(shell) if c["kind"] == "plate" else np.maximum(aa(shell), ~silv & ~pearl), aa(pearl), np.zeros(sd.shape)], -1)
    put = blur(put, 3) > 0.02 if "tight" not in c else m2; F[sl][put] = new[put]      # (tight: what lies beside it keeps its own material)
    c["smask"][sl][put] = (shell | pearl)[put]; G[sl][rim & put] = np.maximum(G[sl][rim & put], c.get("rim_shade", 0.03))
    gs = sd[1::2, 1::2]; hh = blur(H, 1)[1::2, 1::2]; c["hm"] = (x0, y0, np.where(gs > 0, np.maximum(blur(H, 6)[1::2, 1::2], 0), 0)); gy, gx = np.gradient(gs); gn = np.maximum(np.hypot(gx, gy), 0.4); ysg, xsg = np.mgrid[0:h, 0:w]; Xp, Yp = xsg + 0.75, ysg + 0.75
    g4 = [gs[:-1, :-1], gs[1:, :-1], gs[:-1, 1:], gs[1:, 1:]]; cell = (np.maximum.reduce(g4) > 0.4) & (np.minimum.reduce(g4) > -1.7); out = gs < 0.4; k = np.clip(gs / gn ** 2, -2.2, 2.2)
    Xq, Yq, hh = np.where(out, Xp - k * gx, Xp), np.where(out, Yp - k * gy, Yp), hh
    r_, c_ = np.nonzero(cell); use = np.zeros((h, w), bool)
    for a_, b_ in ((0, 0), (0, 1), (1, 0), (1, 1)): use[r_ + a_, c_ + b_] = True
    idx = -np.ones((h, w), int); idx[use] = np.arange(use.sum())
    V, Q = np.stack([Xq[use] + x0, hh[use], Yq[use] + y0], 1), np.stack([idx[r_, c_], idx[r_, c_ + 1], idx[r_ + 1, c_ + 1], idx[r_ + 1, c_]], 1)
    c["nq"] = len(Q)
    # walls straight down from the outline, with corners of their own: from the front only the drawn face is seen
    e = np.concatenate([Q[:, [i, (i + 1) % 4]] for i in range(4)]); k = np.sort(e, 1); _, inv, cnt = np.unique(k[:, 0].astype(np.int64) * len(V) + k[:, 1], return_inverse=True, return_counts=True); e = e[cnt[inv.ravel()] == 1]
    ix, f = np.unique(e, return_inverse=True); f = f.reshape(-1, 2); n, b = len(V), len(ix); foot = V[ix].copy(); foot[:, 1] = -0.6 if c["kind"] == "inlay" else 0.0
    uv = V[:, [0, 2]].copy(); g_ = np.stack([gx[use], gy[use]], 1) / gn[use][:, None]; uv += g_ * np.clip(1.3 - np.maximum(gs[use], 0), 0, 1.3)[:, None] * ("tight" in c); c["uv"] = np.vstack([uv, uv[ix] + 1.6 * g_[ix], uv[ix] + 1.6 * g_[ix]])      # a wall takes its colour from just inside the outline, never from the paper
    by, bx = np.gradient(gb(gs.astype(np.float32), 2.0)); oa = np.stack([-bx[use], np.zeros(use.sum()), -by[use]], 1); oa /= np.maximum(np.linalg.norm(oa, axis=1, keepdims=True), 1e-6); o_ = oa[ix]; top = np.zeros((n, 3))
    if c["kind"] == "plate" and "cull" not in c and not callable(c.get("base")): hy, hx = np.gradient(gb(blur(H, 1)[1::2, 1::2], 1.0)); m_ = np.stack([-hx[use], -np.ones(n), -hy[use]], 1); m_ /= np.linalg.norm(m_, axis=1, keepdims=True); k = gs[use] < 3.0; top[k] = m_[k]
    if c["kind"] == "plate" and "cull" not in c and not callable(c.get("base")):
        t = np.clip(gs[use] / (c.get("edge_w", .7) * c.get("vb", 8) if soft else .4 * min(c["R"], 8)), 0, 1); t = (t * t * (3 - 2 * t))[:, None]; bd = ((gs > .4) & (gs < 3.2)).astype(np.float32); el = (gb(S.px.mean(2) ** 2.2 * bd, 4) / np.maximum(gb(bd, 4), 1e-3))[use]; el = np.clip(el / .47, .35, 1); c["edge"] = np.r_[t[:, 0] + (1 - t[:, 0]) * el, el[ix], el[ix]]      # as dark at its side as the sheet draws its outline
        top = m_ * t + oa * (1 - t); top /= np.maximum(np.linalg.norm(top, axis=1, keepdims=True), 1e-6)      # a round body: the light runs on over its side without a seam
    c["nrm"] = np.vstack([top, o_, o_])      # and shines like a smooth one
    return np.vstack([V, V[ix], foot]), np.vstack([Q, np.stack([f[:, 1] + n, f[:, 0] + n, f[:, 0] + n + b, f[:, 1] + n + b], 1)])

def shell_colour(S, cls_shell, n=60):
    """the sheet's shell colours spread over everything that is not shell (so a small mismatch never drags black or
    silver onto a shell piece)"""
    a = S.px.copy(); core = cls_shell > 0.95; w = core.astype(np.float32); acc = a * w[..., None]
    out = acc.copy(); known = core.copy(); 
    for r in (1, 2, 4, 8, 16, 32, 64):
        bw = blur(w, 1) if r == 1 else w
        A, B = acc, w
        for ax in (0, 1):
            k = 2 * r + 1
            for _ in range(2):
                pa = np.cumsum(np.pad(A, [(k, k) if i == ax else (0, 0) for i in range(3)]), ax); pb = np.cumsum(np.pad(B, [(k, k) if i == ax else (0, 0) for i in range(2)]), ax)
                n_ = A.shape[ax]; i = np.arange(n_) + k
                A = (np.take(pa, i + r, ax) - np.take(pa, i - r - 1, ax)) / k; B = (np.take(pb, i + r, ax) - np.take(pb, i - r - 1, ax)) / k
        q = ~known & (B > 1e-3); out[q] = A[q] / B[q][:, None]; known |= q
    out[~known] = (0.40, 0.66, 0.86); return out

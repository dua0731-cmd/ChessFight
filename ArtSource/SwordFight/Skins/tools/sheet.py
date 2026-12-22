# Sword skins Set1: the three concept sheets of a piece in one common frame, the front sheet's own pixels (row 0 = top).
#   F front | B back, mirrored and laid on the front (small local shifts found by block matching) | S side, its rows on
#   the front's rows, x = depth (its axis column sx is y 0; a point at depth y px behind the middle is column sx + y).
# A sheet pixel (x, r) is the model point x = (x - axis) / sc, z = (foot - r) / sc: z 0 pommel foot .. 1 blade tip.
import os
import numpy as np
from field import *
HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FILES = {"King": "king_skin_%s", "Queen": "queen_skin_A%s", "Rook": "rook_skin_%s", "Bishop": "bishop_skin_%s", "Knight": "knight_skin_%s"}
def path(P, k): return os.path.join(HERE, P, FILES[P] % (({"front": "", "back": "_back", "side": "_side"}[k]) if P == "Queen" else k) + ".png")
def load(p):
    import OpenImageIO as oiio
    a = oiio.ImageBuf(p).get_pixels(oiio.FLOAT); return a[..., :3].copy()
def save(p, a):
    import OpenImageIO as oiio
    a = np.clip(a, 0, 1).astype(np.float32); a = np.repeat(a[..., None], 3, 2) if a.ndim == 2 else a[..., :3]
    b = oiio.ImageBuf(oiio.ImageSpec(a.shape[1], a.shape[0], 3, oiio.UINT8)); b.set_pixels(oiio.ROI(0, a.shape[1], 0, a.shape[0], 0, 1, 0, 3), np.ascontiguousarray(a)); b.write(p)

def ends(a):
    """tip row and foot row (the soft contact shadow under the pommel does not count)"""
    m = a.min(2); return int(np.nonzero((m < .86).any(1))[0].min()), int(np.nonzero((m < .62).sum(1) >= 2)[0].max())
def background(a, thr=.93, holes=()):
    """paper reached from the picture's rim, plus the openings named by a point in them"""
    m = a.min(2) > thr; e = np.zeros_like(m); e[[0, -1]] = True; e[:, [0, -1]] = True
    for x, y in holes: e[int(y), int(x)] = True
    return flood(e, m)
def coverage(a, bg):
    """how much of each rim pixel the sword covers (0 paper .. 1): paper mixed with the colour just inside"""
    m = a.min(2); i = np.where(bg, 1.0, m)
    for _ in range(2): i = np.minimum.reduce([i] + [np.roll(i, d, x) for d in (1, -1) for x in (0, 1)])
    c = np.clip((.99 - m) / np.maximum(.99 - i, .04), 0, 1); inner = edt(~bg, 4) > 2.5; return np.where(inner, 1, np.where(edt(bg, 4) > 2.5, 0, c)).astype(np.float32)

def edge_pic(a):
    l = blur(a.mean(2), 1); g = np.hypot(np.gradient(l, axis=0), np.gradient(l, axis=1)); return np.minimum(g, .12).astype(np.float32)
def box(a, r):
    for ax in (0, 1):
        c = np.cumsum(np.concatenate([np.repeat(np.take(a, [0], ax), r + 1, ax), a, np.repeat(np.take(a, [-1], ax), r, ax)], ax), ax, dtype=np.float64); n = a.shape[ax]
        a = ((np.take(c, np.arange(n) + 2 * r + 1, ax) - np.take(c, np.arange(n), ax)) / (2 * r + 1)).astype(np.float32)
    return a
def match(F, B, w, R=4, win=11):
    """local shift (dx, dy) so that B[y + dy, x + dx] looks like F[y, x]; w = where to trust it. Works on half-size pictures"""
    f, b, wh = down2(edge_pic(F)), down2(edge_pic(B)), down2(w.astype(np.float32)); K = [(dy, dx) for dy in range(-R, R + 1) for dx in range(-R, R + 1)]; st = 4
    E = np.stack([box((f - np.roll(b, (-dy, -dx), (0, 1))) ** 2, win)[::st, ::st] * (1 + .02 * np.hypot(dx, dy)) for dy, dx in K]); i = E.argmin(0); K = np.array(K); d = K[i].astype(np.float32); n = len(K)
    for ax in (0, 1):                                       # sub-pixel by a parabola
        k = (2 * R + 1) if ax == 0 else 1; ok = np.abs(d[..., ax]) < R; j0, j1 = np.clip(i - k, 0, n - 1), np.clip(i + k, 0, n - 1); a_, m_, c_ = (np.take_along_axis(E, j[None], 0)[0] for j in (j0, i, j1))
        d[..., ax] += np.where(ok, np.clip((a_ - c_) / np.maximum(2 * (a_ - 2 * m_ + c_), 1e-9), -.5, .5), 0)
    t = (box(f, win) * box(wh, win))[::st, ::st]; t = np.where(np.abs(d).max(2) >= R, t * .05, t); g = lambda q: gb(q, 4)
    d = np.stack([g(d[..., k] * t) / np.maximum(g(t), 1e-6) for k in (0, 1)], -1) * 2
    X, Y = np.meshgrid(np.arange(F.shape[1]) / (2 * st) + .5, np.arange(F.shape[0]) / (2 * st) + .5); return samp(d[..., 1], X, Y), samp(d[..., 0], X, Y)

class Sheet:
    def __init__(s, P, cfg=None, cache=True):
        c = dict(noflow=[], side_map=[], back_twist=None, sx=None, holes=[], flow=True, raw=False); c.update(cfg or {}); s.P = P; c.update(dict(flow=False, side_map=[], back_twist=None) if c["raw"] else {}); cache = cache and not c["raw"];      # raw: ends and axis lined up, nothing else moved (scoring only, never cached)
        w = os.path.join(HERE, P, "work"); os.makedirs(w, exist_ok=True); s.work = w; q = os.path.join(w, "sheet.npz")
        F = load(path(P, "front")); s.h, s.w = F.shape[:2]; s.tip, s.foot = ends(F); s.sc = float(s.foot - s.tip); s.F = F; s.axis = c["axis"]
        if cache and os.path.exists(q): d = np.load(q); s.B, s.S, s.sx, s.warp = d["B"].astype(np.float32) / 65535, d["S"].astype(np.float32) / 65535, float(d["sx"]), d["warp"]; s.twist(c["back_twist"]); return
        B = load(path(P, "back"))[:, ::-1]; t, f = ends(B); X, Y = np.meshgrid(np.arange(s.w) + .5, np.arange(s.h) + .5); yb = t + (Y - s.tip) * (f - t) / s.sc
        ia = F.min(2) < .86; ib = B.min(2) < .86; y_ = np.arange(s.tip + 4, s.foot - 4, 5); jb = np.round(t + (y_ - s.tip) * (f - t) / s.sc).astype(int); e = [((np.roll(ib, dx, 1)[jb] != ia[y_]).mean(), dx) for dx in range(-90, 91)]; dx = min(e)[1]
        B0 = np.where(((yb >= 0) & (yb < B.shape[0]) & (X - dx > 0) & (X - dx < s.w))[..., None], samp(B, X - dx, yb), 1).astype(np.float32); mx = my = np.zeros((s.h, s.w), np.float32)
        if c["flow"]:
            x0, x1 = np.nonzero(ia.any(0))[0][[0, -1]]; sl = (slice(None), slice(max(x0 - 24, 0), x1 + 24)); w_ = (B0.min(2) < .93) | (F.min(2) < .93)
            for a, b, l, r in c["noflow"]: w_[a:b, l:r] = False
            mx, my = np.zeros((s.h, s.w), np.float32), np.zeros((s.h, s.w), np.float32); mx[sl], my[sl] = match(F[sl], B0[sl], w_[sl])
        s.B = np.where(((yb + my >= 0) & (yb + my < B.shape[0]))[..., None], samp(B, X - dx + mx, yb + my), 1).astype(np.float32); s.warp = np.stack([mx, my]).astype(np.float32)
        S = load(path(P, "side")); t, f = ends(S); rows = [(q, t + (v - s.tip) * (f - t) / s.sc) for q, v in c["side_map"]] or [(s.tip, t), (s.foot, f)]; a = np.array(sorted(rows), float); ys = np.interp(np.arange(s.h) + .5, a[:, 0], a[:, 1]); below = np.arange(s.h) > s.foot; ys = np.where(below, a[-1, 1] + (np.arange(s.h) + .5 - a[-1, 0]), ys); above = np.arange(s.h) < s.tip; ys = np.where(above, a[0, 1] + (np.arange(s.h) + .5 - a[0, 0]), ys)
        X, Y = np.meshgrid(np.arange(S.shape[1]) + .5, ys); s.S = samp(S, X, Y).astype(np.float32); i = S.min(2) < .8; mid = [(np.nonzero(r)[0][[0, -1]].sum() + 1) / 2 for r in i[t + 20:f - 40:7] if r.any()]; s.sx = c["sx"] or float(np.median(mid))
        u16 = lambda a: np.round(np.clip(a, 0, 1) * 65535).astype(np.uint16); c["raw"] or np.savez(q, B=u16(s.B), S=u16(s.S), sx=s.sx, warp=s.warp)
        print("SHEET", P, "tip", s.tip, "foot", s.foot, "axis", s.axis, "back shift", dx, "local shift max", round(float(np.abs(s.warp).max()), 1), "side axis", s.sx); s.twist(c["back_twist"])
    def twist(s, t):
        """a back sheet whose grip cords are wound the wrong way round (no real helix can show that): mirror its grip rows r0..r1
        about the axis and move them down by d rows (cords repeat every per rows)"""
        if t is None: return
        r0, r1, d, per = t; r = np.arange(r0, r1) + .5 - d; r = np.where(r < r0 + 1, r + per, np.where(r > r1 - 1, r - per, r)); x = 2 * s.axis - (np.arange(s.w) + .5); X, Y = np.meshgrid(x, r); s.B[r0:r1] = samp(s.B.copy(), X, Y)
    def side_ext(s, thr=.80):
        """front and back half depth per row, in pixels, from the side sheet"""
        i = s.S.min(2) < thr; o = np.zeros((s.h, 2)); r = np.nonzero(i.any(1))[0]
        for y in r: c = np.nonzero(i[y])[0]; o[y] = s.sx - c.min(), c.max() + 1 - s.sx
        return o

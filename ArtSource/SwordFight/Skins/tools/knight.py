# Knight "Forked Lightning": curved silver blade with a notched back, raised yellow lightning, bolt-shaped guard with a cut
# gem, white leather grip with a lightning inlay, horse-head pommel.
import numpy as np
from field import *
from carve import *
from relief import *
from sheet import coverage, background
import tripo
CFG = dict(axis=514.0)
PANELS = dict(F=(222, 724), B=(222, 724), S=(452, 572))
SILVER, YELLOW, GEM, LEATHER = range(4)
MATS = [(1, .19, .5), (0, .27, .16), (0, .12, .16), (0, .60, .12)]          # metal, rough, spec
CHECK = dict(half=205, side=62, hilt=868, bh=170)
OUT_, IN_ = [(514.8, 878.8), (572.5, 931.7), (516, 1003.4), (457.8, 932)], [(514.4, 891), (533, 906), (544.8, 921.8), (531, 950), (516, 976.5), (501, 950), (487, 921.8), (496, 906)]
EYE = (469, 1328)

def classes(S, I, k):
    R, G, B = (blur(I[..., i], 1) for i in range(3)); r = np.arange(S.h)[:, None] + .5; x = np.arange(S.w)[None] + .5; ye = (R - B > .27) & (R > .45)
    if k in "FB": gem = poly(S.h, S.w, IN_); ye &= ~gem & ~(np.hypot(x - EYE[0], r - EYE[1]) < 9); gem |= (np.hypot(x - EYE[0], r - EYE[1]) < 9) & (R - B > .2)
    else: gem = (r > 898) & (r < 962) & (np.abs(x - S.sx) > 21.5); ye &= ~gem
    lea = (r > 990) & (r < 1255) & ~ye & ~gem; return np.dstack([blur(q.astype(np.float32), 1) for q in (~ye & ~gem & ~lea, ye, gem, lea)])

def gauge(P, c, X, Y):
    """0 at the point c .. 1 on the outline of the convex polygon P"""
    P = np.array(P, float); Q = np.roll(P, -1, 0); g = np.full(np.broadcast(X, Y).shape, -np.inf)
    for (x0, y0), (x1, y1) in zip(P, Q): n = np.array([y1 - y0, x0 - x1]); d = n @ (np.array([x0, y0]) - c); g = np.maximum(g, ((X - c[0]) * n[0] + (Y - c[1]) * n[1]) / d)
    return g

def build(S):
    M = Model(S, PANELS, MATS); h = S.h; ax = S.axis; E = S.side_ext(); Es = med(E.mean(1), 2); yy = np.arange(h); r_ = yy + .5; ip = np.interp
    bg = background(S.F); bg[S.foot + 1:] = True; cov = coverage(S.F, bg); xx = np.arange(S.w) + .5; ft = slice(1466, S.foot + 1); rr = np.arange(S.h)[ft, None] + .5; cov[ft] = np.minimum(cov[ft], np.clip(np.minimum(xx - np.interp(rr, [1466, 1474, 1484, 1492], [458.6, 461, 466.2, 470]), np.interp(rr, [1466, 1474, 1484, 1492], [495, 489, 479, 470.8]) - xx) + .5, 0, 1)); cov[S.foot + 1:] = 0; L, R = side_edges(cov); K = {k: classes(S, getattr(S, k), k) for k in "FBS"}; S.L, K["L"] = S.S.copy(), K["S"].copy()
    # the side sheet repeats the front's lightning on the grip, where no bolt of the front or back can meet it: its rows are filled
    # with the plain leather drawn below, and the front's and the back's bolts (they reach both edges at the same rows) run on into each other
    for D in (S.S, S.L, K["S"], K["L"]):
        q = D.copy()
        for r in range(992, 1182): m = (r - 1182) % 68; w = np.clip((m - 60) / 8, 0, 1); D[r] = q[1182 + m] * (1 - w) + q[1114 + m] * w
    tone = tones(S.F, K["F"] * (cov > .98)[..., None]); I4 = np.eye(4)
    # ---- blade: the sheet's outline down to the guard, straight on under it
    bc = cov.copy(); lo = slice(896, 936); bc[lo] = np.clip(np.minimum(xx - 473.3, 555.8 - xx) + .5, 0, 1)[None]; bc[936:] = 0; mid = fill((L + R) / 2); mid[896:] = 514.5; left = xx[None] < mid[:, None]; b = bc < .5
    B_ = Win(S, S.F, 222, 600, 6, 934); D = 34; sil = outline(bc[B_.at], D, 1.5); dl, dr = (blur(edt(~(b & q)[B_.at], D) - .5, 2) for q in (left, ~left)); dl = dl + (sil - dl) * np.clip((dr - dl) / 4 + .5, 0, 1) * (B_.Y < 890); sil = np.minimum(sil, 931.5 - B_.Y); lev = np.clip(gauss(med(Es, 8), 8), 17.6, 22.5); ip2 = lambda v, a, b: ip(v, a, b)
    # guard: bolts and shoulders; diamond frame and gem on top
    G = Win(S, S.F, 300, 724, 872, 1010); cx = 515.0; ad = np.abs(G.X - cx); g = (cov[G.at] > .5) & (G.Y > 899) & (G.Y < 984) & ~((ad < 53) & (G.Y > 957)); sg = outline(np.where(blur(g.astype(np.float32), 1) > .01, np.minimum(cov[G.at], blur(g.astype(np.float32), 1) * 1.6), 0), 60); XX, YY = np.broadcast_to(G.X, g.shape), np.broadcast_to(G.Y, g.shape); so, si = poly_sd(OUT_, XX, YY), poly_sd(IN_, XX, YY); gg = gauge(IN_, (515.0, 927.0), G.X, G.Y)
    # horse head: its outline without the collar behind the ears; swollen, with the finer forms of the Tripo head on top
    N = Win(S, S.F, 412, 606, 1256, 1496); hide = (N.X > 486.5) & (N.Y < ip(N.X, [486, 492, 503, 516, 545, 562, 575], [1262, 1273, 1291, 1287, 1286, 1291, 1291])); hd = cov[N.at] * ~hide; hd[:6] = 0; sh = outline(hd, 46, 1.2); fx = (.8835, -56.3 + .8835 * 16 - 16 + 14.13); fd, bd = tripo.depth("Knight", S, N.r0, N.r0 + N.h, N.x0, N.x0 + N.w, (.8835, .8835 * ax + 5.44 - ax)); ok = np.isfinite(fd) & (sh > 1); td = spread(np.where(ok, -fd, 0), ok, 40); td = blur(td, 3); fine = np.clip(td - gb(td, 11), -7, 7)
    for f in "FB":
        W = Win(S, getattr(S, f), 222, 600, 6, 934, K[f]); ye = W.K[..., YELLOW] * (W.Y < 900); sy = outline(ye, 10); H = np.minimum(np.minimum(6.5 + 7.5 * np.clip(dr / 12, 0, 1), 2.0 + 12 * np.clip(dl / 27, 0, 1)), 14); lv = W.row(lev)
        near = np.clip(sil / 5, 0, 1); H = np.where(sy > -5, np.maximum(H, H + near * ((lv - 1.4 - H) * ss(sy, -4.3, -2.7) + 1.4 * ss(sy, -.6, 1.6))), H); kb = W.K.copy(); kb[sil < 5] = I4[SILVER]; wc, wk = walls(kb, tone, sil > 1.5); flat(M, "blade" + f, f, sil, H, W.x0, W.r0, wc, wk)
        W = Win(S, getattr(S, f), 300, 724, 872, 1010, K[f]); q = np.maximum(sg, 0); th = ip(ad, [52, 75, 110, 200], [15, 12.6, 10.8, 8.6]); sy = outline(W.K[..., YELLOW], 10); H = np.minimum(2.5 + q * .95, th) + .5 * ss(sy, -3.5, -1.5) - 1.6 * ss(sy, -.3, 1.2)
        t = np.clip(so / np.maximum(so - si, .1), 0, 1); Hf = ip(t, [0, .52, 1], [10, 23, 17]); Hg = np.minimum(40 - 24.5 * gg, 38.6); H = np.where(si > 0, Hg, np.where(so > 0, np.maximum(Hf, np.minimum(H, 10)), H)); s2 = np.maximum(sg, so); wc, wk = walls(W.K, tone, s2 > 1.5); flat(M, "guard" + f, f, s2, H, W.x0, W.r0, wc, wk)
        W = Win(S, getattr(S, f), 412, 606, 1256, 1496, K[f]); top = ip(W.Y, [1262, 1290, 1330, 1370, 1400, 1430, 1470, 1492], [26, 32, 37, 36, 31, 25, 13, 3]); d = np.maximum(sh, 0); sy = outline(W.K[..., YELLOW], 10); H = top * dome(d / ip(W.Y, [1262, 1300, 1400, 1492], [14, 30, 32, 14])) + np.clip(d / 8, 0, 1) * (fine + 3.0 * detail(W.lum, sh > 0, 2, 7, .2)); H = H + np.clip(d / 6, 0, 1) * (1.6 * ss(sy, -3.6, -1.8) - 1.2 * ss(sy, -.4, 1.4)); wc, wk = walls(W.K, tone, sh > 1.5); flat(M, "horse" + f, f, sh, np.maximum(H, .3), W.x0, W.r0, wc, wk)
    # ---- collars and grip: turned round the grip's axis
    hx = fill((R - L) / 2); gx = np.where(yy > 1000, fill((R + L) / 2, 992, 1250), 514.3); gx = gauss(med(gx, 12), 14); pics = {k: getattr(S, k).mean(2) for k in "FBSL"}
    def lathe(name, a, b, A, B, relief=None, T=160, wide=(43, 51), cx=None, plain=None):
        rr = np.arange(a, b + .01, 1.0); at = lambda v: ip(rr, r_, v) if np.ndim(v) == 1 and len(v) == h else ip(rr, *v); t = Turn(S, rr, at(gx) if cx is None else cx, at(A), at(B), T, wide)
        if relief: t.d = relief(t, t.pic(pics))
        c = np.broadcast_to(I4[plain], (*t.d.shape, 4)) if plain is not None else t.pic(K); c = c / np.maximum(c.sum(2, keepdims=True), 1e-6); t.add(M, name, wc=c @ tone, wk=c); return t
    lathe("collar", 955.5, 992, ([955, 957, 963, 969, 973, 976, 979, 981, 988, 990], [48, 51, 51, 46.5, 43.5, 42.6, 41, 42.6, 42.6, 39]), ([955, 957, 963, 969, 973, 976, 979, 981, 988, 990], [28, 30, 30, 27.5, 26.5, 26, 24.6, 25.6, 25.6, 23.6]), cx=514.8, plain=SILVER)
    def leather(t, l):
        x = t.cx + np.sign(t.sn) * np.minimum(np.abs(t.A * t.sn), t.A - 6); t.inset = 6.0; y = np.where(t.front, samp(K["F"][..., YELLOW], x, t.r), samp(K["B"][..., YELLOW], x, t.r)); t.t = t.t * (1 - ss(y, .08, .3)); l = t.pic(pics); c = t.pic(K); y = c[..., YELLOW]; return 5.0 * ring_detail(l, 1, 5, .22) * (1 - y) + .9 * ss(y, .2, .8)
    A = smooth_rows(hx, [], 4, r0=990, r1=1252); B = smooth_rows(Es, [], 5, r0=990, r1=1252); lathe("grip", 989, 1257, A, B, leather, T=176, wide=(58, 68))
    lathe("ring", 1253, 1300, ([1253, 1256, 1257.5, 1263, 1265, 1275, 1284, 1290, 1299], [37.5, 38.5, 40.6, 40.6, 38, 39.5, 45, 46, 40]), ([1253, 1256, 1257.5, 1263, 1265, 1275, 1284, 1290, 1299], [22.5, 23.5, 25.6, 25.6, 23.6, 26, 31, 31.5, 26]), cx=514.6, plain=SILVER)
    M.finish(K, trust=("blade", "guard"), own=(("blade", YELLOW), ("guard", YELLOW)))
    for p in M.parts:
        if p["name"].startswith("horse"): p["side"][:] = 0                 # the side sheet draws the head in profile again, which no solid head can show
    return M, cov, K

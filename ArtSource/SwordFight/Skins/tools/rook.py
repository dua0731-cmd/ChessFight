# Rook "Frost Citadel": ice panel with a crystal rib and frost leaves in a silver frame, a snowed-in castle for a guard, teal
# grip with two leaning silver bands and crystals, a round keep for a pommel.
import os
import numpy as np
from field import *
from carve import *
from relief import *
from sheet import coverage, background
AX = 511.5
CFG = dict(axis=AX)
PANELS = dict(F=(250, 774), B=(250, 774), S=(412, 612))
SILVER, STONE, ICE, TEAL, SNOW = range(5)
MATS = [(1, .30, .5), (0, .55, .14), (0, .18, .18), (0, .42, .12), (0, .75, .12)]          # metal, rough, spec
CHECK = dict(half=262, side=96, hilt=745, bh=100)
I5 = np.eye(5)
TOWER = 211.6                                                                             # tower axis off the sword's axis

def classes(S, I, k):
    R, G, B = (blur(I[..., i], 1) for i in range(3)); r = np.arange(S.h)[:, None] + .5; x = np.arange(S.w)[None] + .5; ad = np.abs(x - (AX if k in "FB" else S.sx)); sat, lum, lo = B - R, (R + G + B) / 3, np.minimum(np.minimum(R, G), B); grey = sat < .10; ones = np.ones_like(grey)
    grip = (r > 978) & (r < 1250); snow = (lo > .83) & (r > 740) & ~grip; bl = r < 745; silver = grey & ~snow & ~bl
    if k in "FB": silver |= bl & grey & (ad > np.interp(r, [10, 40, 200], [0, 3, 62])); inside = ones
    else: silver |= bl & grey & (ad < 15)
    ice = ((bl & ~silver) | (~grip & ~bl & (sat > .16) & (lum > .60)) | (grip & (lum > .52) & (sat > .1))) & ~snow; teal = grip & ~silver & ~ice; stone = ~(silver | ice | teal | snow); return np.dstack([blur(q.astype(np.float32), 1) for q in (silver, stone, ice, teal, snow)])

def leaves(W, body):
    """frost leaves and crystals on the panel: brighter than the panel round them"""
    l = blur(W.lum, 1); m = (body > 15) & (np.abs(W.X - AX) > 13.5); w = m.astype(np.float32); lo = -gb(np.where(m, -l, 0), 14) / np.maximum(gb(w, 14), .05); g = (l > lo + .035) & m; g = blur(g.astype(np.float32), 2) > .42; lab, area = label(g); g = g & (area[lab] > 90); hole, ar = label(~g); g |= ar[hole] < 60; return g

def build(S):
    only = os.environ.get("SKIN_ONLY", ""); on = lambda n: not only or n in only          # a preview may build some of the parts
    M = Model(S, PANELS, MATS); h = S.h; E = S.side_ext(); Es = med(E.mean(1), 2); yy = np.arange(h); r_ = yy + .5; ip = np.interp; K = {k: classes(S, getattr(S, k), k) for k in "FBS"}; S.L, K["L"] = S.S.copy(), K["S"].copy()
    bg = background(S.F); bg[S.foot + 1:] = True; cov = coverage(S.F, bg); cov[S.foot + 1:] = 0; L, R = side_edges(cov); tone = tones(S.F, K["F"] * (cov > .98)[..., None])
    # ---- the side sheet draws both crystal clusters of the grip; each face keeps the one that really sits there
    c = np.arange(int(S.sx) - 21, int(S.sx) + 22); sx2 = slice(c[0], c[-1] + 1); src = {"S": S.S.copy(), "L": S.S.copy()}; kk = K["S"].copy(); ic = (np.abs(c + .5 - S.sx) < 18.5)
    for r0, r1, get in ((982, 1072, lambda r: r + 93.5), (1172, 1252, lambda r: 1118 - np.abs((r - 1172) % 40 - 20))):
        for r in range(r0, r1):
            q = int(round(get(r))); k = "S" if r0 < 1100 else "L"; w = np.clip((19 - np.abs(c + .5 - S.sx)) / 3, 0, 1)[:, None]; keep = r > 1190 or k == "S"
            if k == "L" and r < 1186: continue
            getattr(S, k)[r, sx2] = src["S"][r, sx2] * (1 - w) + src["S"][q, sx2] * w; K[k][r, sx2] = kk[r, sx2] * (1 - w) + kk[q, sx2] * w
    # ---- blade: silver frame, panel, prism rib, leaves with crystal ridges
    B_ = Win(S, S.F, 398, 626, 4, 852); eL, eR = side_edges(cov, 360, 664); lo = yy > 811
    for e in (eL, eR): e[lo] = np.polyval(np.polyfit(yy[790:811], e[790:811], 1), yy[lo])
    eL, eR = (smooth_rows(e, [195], 4, r0=S.tip) for e in (eL, eR)); body = between(B_, eL, eR, top=S.tip - .3, bot=850); d2 = np.minimum(np.minimum(body, 40), 40)
    # castle silhouette in front of the blade (left half, mirrored), and the levels of its walls
    xl = lambda W: AX - np.abs(W.X - AX); CAS = [(600, 936.5), (451, 936.5), (441, 922.8), (408, 922.8), (396, 912.6), (326, 912.6), (326, 846.5), (342.8, 846.5), (342.8, 834.5), (345.6, 831.2), (361, 831.2), (364, 834.5), (364, 845.3), (379.4, 845.3), (379.4, 825.5), (383, 821.2), (401, 821.2), (404.5, 825.5), (405, 838), (410, 836.3), (417, 838), (417, 823), (421, 819), (439, 819), (442, 823), (443, 829), (455, 811), (453, 797), (460, 778), (466, 775), (477, 778), (480, 783), (479, 797), (483, 799), (494, 782), (494, 765), (495, 757), (503, 751), (511.6, 745.4), (600, 745.4)]
    G = Win(S, S.F, 326, 698, 740, 940); Xl = np.broadcast_to(xl(G), (G.h, G.w)); Y = np.broadcast_to(G.Y, Xl.shape); front = sg = poly_sd(CAS, Xl.copy(), Y.copy())
    box = lambda x0, x1, y0, y1: rect(Xl, Y, x0, x1, y0, y1); wr = ip(Y, [816, 817, 822, 830, 840, 863, 883, 905, 906], [-9, 6, 18, 28, 34, 42, 48, 50, -9]); wv = ip(Y, [797, 798, 805, 817, 833, 857, 890], [-9, 0, 18, 36, 50, 60, 62]); wb = ip(Y, [788, 789, 797, 811, 833, 851, 857, 866, 867], [-9, 0, 20, 37, 60, 72, 86, 76, -9]); xa = AX - Xl
    lev = np.full(Xl.shape, 21.0)
    for sd, v in ((box(330, 407, 847.5, 866), 29), (box(330, 366, 828, 849), 27), (box(378, 407, 816, 849), 27), (box(362, 380, 842, 849), 27), (box(416, 441, 862, 898), 40), (box(404, 446, 847, 863.5), 44), (box(416, 443, 817, 849), 38)): lev = np.where(sd > 0, v, lev)
    lev = np.where((front > 0) & (Xl > 443) & (Y < 858), 36, lev); lev = np.where((xa < wv) & (Y < 906), 38, lev); lev = np.where((xa < wb) & (xa > wv), 45, lev); lev = np.where(xa < wr, 22, lev); lev = np.where((Y > 905) & (Xl > 440), 52, lev); led = poly_sd([(326, 885), (397, 885), (410, 897), (441, 897), (456, 888), (457, 914), (441, 922.8), (408, 922.8), (396, 912.6), (326, 912.6)], Xl.copy(), Y.copy()); lev = np.where(led > 0, ip(Xl, [394, 409], [33, 53]) + 3.5 * np.clip(led / 5, 0, 1), lev)
    lev = np.minimum(lev, ip(Y, [745, 750, 755, 760, 766, 771, 777, 783, 790, 798, 806], [9, 10, 13, 16, 18.5, 21, 29, 35, 43, 49, 57]))              # no deeper than the side sheet's outline
    cas = np.clip(front / 2, 0, 1) * (G.Y < 858) + (G.Y >= 858)                                                            # what the castle hides of the blade
    # ---- the crystal cluster in front of (and behind) the arch
    ice, ki = tone[ICE], I5[ICE]; hidden = {}
    for sg_ in (-1, 1):
        f = "F" if sg_ < 0 else "B"; n0 = len(M.parts)
        for k, (b, t, rad, pf, sq, dip, skew) in enumerate((((512.1, 50, 893), (512.1, 55, 808.7), 16, ((0, .74), (.604, 1), (1, 0)), .53, 10, 0), ((501.6, 50, 893), (465.2, 64, 850.4), 9.9, ((0, .8), (.607, 1), (1, 0)), .75, 6.8, 3.7), ((498.2, 56, 912.5), (454.3, 63, 888.5), 9.9, ((0, .75), (.53, 1), (1, 0)), .7, 1.5, 1.8), ((512.2, 57, 936.2), (512.1, 62, 879.8), 15.8, ((0, 0), (.624, 1), (1, 0)), .58, 4, 0))):
            for mir in ((0,) if abs(t[0] - 512.1) < 1 else (0, 1)):
                fx = (lambda x: 1024.2 - x) if mir else (lambda x: x); crystal(M, f"arch{f}{k}{'r' * mir}", (fx(b[0]), sg_ * b[1], b[2]), (fx(t[0]), sg_ * t[1], t[2]), rad, ice, ki, prof=pf, panel=f, squash=sq, dip=dip, skew=-skew if mir else skew)
        hidden[f] = blur(edt(shadow(M.parts[n0:], f, G.x0, G.r0, G.h, G.w, S) < .5, 3) < 1.7, 1)
    for f in "FB":
        if on("blade"):
            K[f][4:852, 398:626][(body < 14) & (B_.Y > 735) & (B_.Y < 763)] = I5[SILVER]                                     # the bright flare just above the castle is steel, not snow
            W = Win(S, getattr(S, f), 398, 626, 4, 852, K[f]); X, Yb = W.X, W.Y; H = np.where(body < 14.4, 12.2 * np.clip(body / 11.5, 0, 1) ** .9, 8.2); H = np.where((body >= 13.2) & (body < 14.4), 12.2 - 4 * (body - 13.2) / 1.2, H)
            rw = ip(Yb, [163, 200, 728, 751], [0, 12.4, 12.4, 0]); rb = rw - np.abs(X - AX); H = np.where((rb > 0) & (Yb > 163) & (Yb < 751), np.maximum(H, 8.2 + np.minimum(10.5 * rb / 12.4, 10.5)), H); g = leaves(W, body); s_ = sdf(blur(g.astype(np.float32), 1), 16, 1); tall = W.row(np.clip(gauss(med(Es, 10), 8), 14, 34)); lf = 8.2 + np.minimum(np.maximum(s_, 0) * 3.2 + 1.2 * ss(s_, 0, 1.5), tall - 8.2); H = np.where((s_ > 0) & (Yb < 800), np.maximum(H, lf), H)
            kb = W.K.copy(); kb[body < 6] = I5[SILVER]; c_ = int(S.sx); tb = tone.copy(); tb[SILVER] = (np.clip(S.S[600:730, c_ - 4:c_ + 5], 0, 1) ** 2.2).mean((0, 1)); wc, wk = walls(kb, tb, body > 1.5); pl = np.zeros((W.h, W.w), np.float32); a, b = G.r0 - W.r0, G.x0 - W.x0; m = np.minimum(W.h - a, G.h); pl[a:a + m] = ss(cas[:m, -b:-b + W.w], .4, 1); big = body > 13; ez = (body < 14.2) & (Yb > 760); r2 = np.where(ez, 1520 - Yb, Yb + 0 * X); at_ = lambda e, r: ip(r, r_, e); x2 = np.where(ez, np.where(X > AX, at_(eR, r2) - at_(eR, Yb + 0 * X) + X, at_(eL, r2) - at_(eL, Yb + 0 * X) + X), X + 0 * Yb); pl = np.where(body < 12.6, 0, pl); wc = np.where((pl > 0)[..., None], np.where(big[..., None], (np.clip(S.F[700:735, 440:470], 0, 1) ** 2.2).mean((0, 1)), tb[SILVER]), wc); flat(M, "blade" + f, f, body, H, W.x0, W.r0, wc.astype(np.float32), wk, plain=pl, uvx=x2.astype(np.float32), uvr=r2.astype(np.float32))
        if on("castle"):
            W = Win(S, getattr(S, f), 326, 698, 740, 940, K[f]); rel = 3.2 * detail(W.lum, sg > 0, 1, 6, .22); H = blur(lev, 1) + rel * (led < 0) - 3 * (1 - ss(sg, 0, 3)); wc, wk = walls(W.K, tone, sg > 1.5); hd = hidden[f] * ss(sg, 0, 2); lit = np.clip(W.I, 0, 1) ** 2.2; ok = (hd < .02) & (sg > 2); bk = spread(lit, ok, 40); bk = np.dstack([gb(bk[..., j], 3) for j in range(3)]); mk = ss(hd, .02, .3)[..., None]; wc, wk = wc * (1 - mk) + bk * mk, wk * (1 - mk) + I5[STONE] * mk; flat(M, "castle" + f, f, sg, H, W.x0, W.r0, wc.astype(np.float32), wk.astype(np.float32), sm=0, plain=ss(hd, .02, .3))
            # icicles under the ledge and the towers: lenses hanging a little in front of / behind the middle plane
            W = Win(S, getattr(S, f), 250, 774, 911, 998, K[f]); XL = np.broadcast_to(xl(W), (W.h, W.w)); cw = cov[W.at]
            for x0, x1, y0, dep in ((250, 307.5, 913, -19), (307.5, 346.5, 913, 0), (346.5, 383, 911.5, -14), (383, 412, 911.5, -12), (412, 446, 921.5, -14)):
                if dep == 0 and f == "B": continue
                s_ = outline(cw * np.clip(np.minimum(XL - x0, x1 - XL) + .5, 0, 1) * np.clip(W.Y - y0 + .5, 0, 1), 16, .8); wc, wk = np.broadcast_to(tone[ICE], (W.h, W.w, 3)), np.broadcast_to(I5[ICE], (W.h, W.w, 5)); lens(M, f"icicle{f}{int(x0)}", s_, np.minimum(1.25 * np.maximum(s_, 0) + .4, 13), W.x0, W.r0, dep * (1 if f == "F" else -1), f, wc, wk)
    pics = {k: getattr(S, k).mean(2) for k in "FBSL"}
    def lathe(name, a, b, A, B, relief=None, T=144, cx=AX, caps=(False, False), wide=(43, 51), step=1.0, rows=None, plain=None, hid=SILVER):
        rr = np.arange(a, b + .01, step) if rows is None else rows; at = lambda v: ip(rr, *v) if isinstance(v, tuple) else np.full(len(rr), float(v)); t = Turn(S, rr, cx, at(A), at(B), T, wide)
        if relief: t.d = relief(t, t.pic(pics), t.pic(K))
        c = t.pic(K); c = c / np.maximum(c.sum(2, keepdims=True), 1e-6); pl = None if plain is None else plain(t, c).astype(np.float32); c = c if pl is None else c * (1 - pl[..., None]) + I5[hid] * pl[..., None]; t.add(M, name, caps, c @ tone, c, plain=pl); return t
    stone = lambda t, l, k: 4.0 * ring_detail(l, 1, 5, .2) * (1 - ss(k[..., SILVER], .3, .7) * .8)
    if on("towers"):
        # ---- two round towers: battered walls, crown, ring, snow cap with a dripping rim
        for sg_ in (-1, 1):
            cx = AX + sg_ * TOWER; n = "L" if sg_ < 0 else "R"
            def win(t, l, k): a = np.abs(((t.th[None] + np.pi / 4) % (np.pi / 2)) - np.pi / 4); near = np.minimum(np.abs(t.th[None]), np.pi - np.abs(t.th[None])); w = (np.abs(t.A * t.sn) < 7.4 * np.clip((t.r - 843) / 8, 0, 1) ** .5) | (np.abs(t.B * t.cs) < 7 * np.clip((t.r - 843) / 8, 0, 1) ** .5); return stone(t, l, k) - 5.5 * blur((w & (t.r > 844) & (t.r < 872)).astype(np.float32), 1)
            lathe("tower" + n, 794, 890, ([794, 811, 813, 829, 831, 834, 836, 840.5, 842, 884, 890], [40.6, 41, 41.8, 41.8, 41, 40.4, 38, 37, 36.5, 36.5, 37]), ([794, 811, 813, 829, 831, 834, 836, 840.5, 842, 884, 890], [47.4, 48, 48.8, 48.8, 48.4, 47.6, 45, 44, 43, 43, 43.5]), win, cx=cx, caps=(True, False))
            lathe("ledge" + n, 882.5, 926, ([882.5, 884.5, 887, 908, 911.5, 912.5, 926], [36, 41.5, 43.6, 43.6, 41.5, 38, 20]), ([882.5, 884.5, 887, 908, 911.5, 912.5, 926], [43, 47, 49, 49, 47, 41, 24]), lambda t, l, k: 3 * ring_detail(l, 1, 5, .2) * (t.r > 913), cx=cx, caps=(False, True))
            # snow: rows run from the peak to the rim, which hangs lower where the sheets show drips, and turn in under it
            ed_ = side_edges(cov, 240, 352) if sg_ < 0 else side_edges(cov, 671, 783); wa = fill((ed_[1] - ed_[0]) / 2, 760, 809); wa[:760] = 0; wa[810:] = 45.6; wa = gauss(wa, 1.2); ws = np.maximum(gauss(med(Es, 1), 1.2), 0); wb_ = np.where(yy < 806, np.clip(ws, wa * 1.12, wa * 1.42), wa * 1.18)
            t = Turn(S, np.zeros(64), cx, 1.0, 1.0, 180); bot = np.zeros(180)
            for j, q in enumerate(t.th):
                fr = abs(np.sin(q)) < .74; k = ("F" if np.cos(q) > 0 else "B") if fr else ("S" if np.sin(q) > 0 else "L"); col = cx + 45.6 * np.sin(q) if fr else S.sx - 53.5 * np.cos(q); v = getattr(S, k)[801:831, int(col) - 1:int(col) + 2].min(2).mean(1) > .62; bot[j] = 801 + (30 if v.all() else int(np.argmin(v)))
            bot = np.clip(np.convolve(np.r_[bot[-1:], bot, bot[:1]], [.22, .56, .22], 'valid'), 804, 827); u = np.linspace(0, 1, 60)[:, None]; t.r = np.vstack([759.8 + (bot[None] - 759.8) * u, bot[None] + .4, bot[None] - .8, bot[None] - 3, bot[None] - 6]); inn = np.r_[np.zeros(60), 1.6, 3.4, 4.6, 5][:, None]; rd_ = np.minimum(t.r, 822) + 0; t.A = np.maximum(ip(rd_, r_, wa) - inn, .3); t.B = np.maximum(ip(rd_, r_, wb_) - inn, .3); see = np.minimum(t.r, bot[None] - 2.2); see[60:] = bot[None] - 2.2; t.rows = {k: see.copy() for k in "FBS"}; t.d = 2.4 * ring_detail(t.pic(pics), 1, 7, .15) * np.r_[ss(np.arange(60.), 4, 20), 0, 0, 0, 0][:, None]; t.add(M, "snow" + n, (False, False), tone[SNOW], I5[SNOW])
    if on("grip"):
        # ---- neck, grip with its two leaning bands, crystals on the grip
        prof = [933, 935.5, 937, 956, 958, 961, 963, 966, 978, 981]; lathe("neck", 933, 981, (prof, [56, 59, 60.4, 60.4, 58.5, 54, 51.4, 50, 50, 46.5]), (prof, [44, 46.8, 47.8, 47.8, 46.4, 43.5, 41.5, 40.5, 40.5, 38.4]), lambda t, l, k: 2 * ring_detail(l, 1, 5, .15) * (1 - t.t), plain=lambda t, k: np.maximum(ss(blur(k[..., ICE] + k[..., STONE], 2), .05, .3) * t.t, t.t * (t.r < 960)))
        t = Turn(S, np.arange(978.0, 1250.6), 512.0, 46.8, 36.8, 176); th = t.th[None]; rc = {1: 1066.0, 2: 1159.6}; d = np.zeros_like(t.d); lean = lambda q: np.where(np.cos(q) >= 0, 1, 1) * -15.6 * np.sin(q) + 1.2 * np.cos(2 * q); q = [t.r - (v + lean(th)) for v in rc.values()]; bh = 16.6; o = np.min([np.abs(v) for v in q], 0); t.d = np.where(o < bh + 1.2, 6.2 * np.clip((bh + 1.2 - o) / 2.6, 0, 1) - 1.0 * ss(np.maximum(bh - 3.5 - o, 0), 0, 2), 0)
        # the side sheet leans the bands the other way at its seams: bent so that they meet the front's and the back's
        yb = 26.0
        for k, s_ in (("S", 1), ("L", -1)):
            g_ = K[k][..., SILVER]; md = []
            for col in (S.sx - yb, S.sx + yb): v = g_[1010:1210, int(col) - 1:int(col) + 2].mean(1) > .5; e = np.diff(np.r_[0, v.astype(int), 0]); run = [(int(a) + 1010, int(b) + 1010) for a, b in zip(np.nonzero(e == 1)[0], np.nonzero(e == -1)[0]) if b - a > 14]; md.append(run[:2])
            want = [v + float(lean(np.array(s_ * np.pi / 4))) for v in rc.values()]; pts = [[(w + z * bh, r[j]) for w, r in zip(want, m) for j, z in enumerate((-1, 1))] for m in md]; print("bands", k, md, "->", np.round(want, 1)); bend_side(S, (dict(S=S.S, L=S.L), K), k, 983, 1248, pts[0], pts[1], -yb, yb)
        pics = {k: getattr(S, k).mean(2) for k in "FBSL"}; kt = np.zeros((*t.d.shape, 5)); b_ = ss(bh + 1.2 - o, 0, 1.4); kt[..., SILVER], kt[..., TEAL] = b_, 1 - b_; t.d += 1.2 * ring_detail(t.pic(pics), 1, 4, .15); X, _ = t.place(); hid = np.zeros_like(t.d)
        for x0, y0, x1, y1, rad in ((478, 1066, 459, 993, 14), (481, 1066, 488, 1018, 9), (474, 1064, 450, 1037, 9), (550, 1250, 575, 1160, 14), (545, 1250, 538, 1201, 10), (554, 1250, 578, 1214, 9)): v = np.array([x1 - x0, y1 - y0], float); l_ = np.linalg.norm(v); a = ((X - x0) * v[0] + (t.r - y0) * v[1]) / l_ ** 2; e = np.hypot(X - x0 - np.clip(a, 0, 1) * v[0], t.r - y0 - np.clip(a, 0, 1) * v[1]); hid = np.maximum(hid, np.clip((rad - e) / 2, 0, 1))
        t.add(M, "grip", wc=kt @ tone, wk=kt, plain=(hid * (np.abs(t.cs) > .5)).astype(np.float32))
        for nm, items in (("up", ((482, 0, 1063, 453, 0, 991.5, 10.5, 2), (480, 27, 1064, 487.7, 33, 1018.5, 7.8, 0), (476, 6, 1066, 448, 9, 1037, 6.6, 1.5), (480, -27, 1064, 487.7, -33, 1018.5, 7.8, 0), (476, -6, 1066, 448, -9, 1037, 6.6, 1.5))), ("low", ((548, 0, 1250, 579, 0, 1157.8, 11.6, -3), (541.5, 27, 1250, 534.6, 33, 1198, 8.2, 0), (551, 6, 1250, 579, 9, 1211, 7, -1.5), (541.5, -27, 1250, 534.6, -33, 1198, 8.2, 0), (551, -6, 1250, 579, -9, 1211, 7, -1.5)))):
            for k, (bx, by, br, tx, ty, tr, rad, sk) in enumerate(items): crystal(M, f"grip{nm}{k}", (bx, by, br), (tx, ty, tr), rad, ice, ki, prof=((0, .3), (.2, .75), (.6, 1), (1, 0)), dip=3, skew=sk)
    if on("pommel"):
        # ---- pommel: silver ring, slate cone, round keep with ten battlements, windows, corbels, icicles, foot ring
        prof = [1246, 1248, 1251, 1266, 1269, 1276, 1279, 1284]; lathe("ring", 1246, 1284, (prof, [50, 54, 56.4, 56.4, 58.6, 58.6, 56, 52]), (prof, [39, 41, 42.4, 42.4, 43.6, 43.6, 41.6, 39]), lambda t, l, k: 2 * ring_detail(l, 1, 5, .15))
        lathe("cone", 1281, 1338, ([1281, 1284, 1288, 1296, 1338], [55, 61, 64, 70, 104]), ([1281, 1284, 1288, 1296, 1338], [41, 43.6, 45.4, 50, 76]), stone)
        T = 288; t = Turn(S, np.zeros(80), AX, 1.0, 1.0, T); th = t.th; tops = np.full(T, 1320.0); deg = np.degrees(th); mer = np.zeros(T)
        for c_, w_ in ((0, 9.2), (30.8, 9.2), (-30.8, 9.2), (69.5, 10.5), (-69.5, 10.5), (110.5, 10.5), (-110.5, 10.5), (149.2, 9.2), (-149.2, 9.2), (180, 9.2)): q = np.abs((deg - c_ + 180) % 360 - 180); mer = np.maximum(mer, ss(w_ + .8 - q, 0, 1.6)); tops = np.minimum(tops, 1320 - 19.5 * ss(w_ + .8 - q, 0, 1.6))
        tops = tops - 2.2 * (1 - mer) * np.sin(np.pi * np.clip(mer, 0, 1)); o_ = np.linspace(0, 1, 46)[:, None]; r1 = 1363.5 + (tops[None] - 1363.5) * o_; inn = np.linspace(0, 1, 34)[:, None]; r2 = np.where(inn < .4, tops[None] - 1.2 * np.sin(np.pi * inn / .4), tops[None] + (1334 - tops[None]) * (inn - .4) / .6); t.r = np.vstack([r1, r2]); up = (r1 - tops[None])
        a1 = ip(r1, [1298, 1303, 1330, 1352, 1355, 1361, 1363.5], [121.8, 123, 123.4, 123.4, 124.6, 124.6, 121]) - 3.2 * (1 - np.clip(up / 4, 0, 1)) ** 2; a2 = np.where(inn < .4, a1[-1:] - 17 * inn / .4, a1[-1:] - 17); t.A = np.vstack([a1, a2]); t.B = t.A * .742; see = t.r.copy(); see[46:] = tops[None] + 1.5; t.rows = {k: see.copy() for k in "FBS"}; l = t.pic(pics); t.d = 3 * ring_detail(l, 1, 5, .2); t.d[46:] = 0; c = t.pic(K); c = c / np.maximum(c.sum(2, keepdims=True), 1e-6)
        pl = np.zeros_like(t.r); pl[60:] = 1; dn = ss(inn, .45, .6); w_ = np.vstack([c[:46], np.broadcast_to(I5[SNOW] * (1 - dn[..., None]) + I5[STONE] * dn[..., None], (34, T, 5))]); t.add(M, "crown", (False, False), w_ @ tone, w_, plain=pl)
        ICI = [(432.8, -61.5, 1337, 1395, 8.6, 8.6), (590.4, -61.5, 1337, 1395, 8.6, 8.6), (466, -82.5, 1372, 1407, 5.4, 5), (556, -82.5, 1372, 1394, 4.4, 4.4), (433, 61.5, 1337, 1395.5, 8.6, 8.6), (590, 61.5, 1337, 1395, 8.6, 8.6), (558, 82.5, 1372, 1405, 5.4, 5), (467.7, 82.5, 1372, 1396, 4.4, 4.4), (396, 0, 1337, 1399, 7, 10), (627, 0, 1337, 1398.5, 7, 10)]; shape = ([0, .12, .3, .55, .8, .96, 1], [.2, .75, 1, .72, .36, .1, .02]); COR = (0, 23.6, -23.6, 60, -60, 74, -74, 106, -106, 120, -120, 156.4, -156.4, 180)
        def drum(t, l, k):
            w = np.zeros_like(l); g = np.zeros_like(l); q_ = lambda c_: np.radians(((np.degrees(t.th) - c_ + 180) % 360 - 180)[None]) * 94
            for c_ in (0, 53, -53, 127, -127, 180): w = np.maximum(w, np.clip(10.6 * np.clip((t.r - 1400.5) / 12, 0, 1) ** .55 - np.abs(q_(c_)), 0, 1) * (t.r > 1401) * (t.r < 1450))
            for c_ in COR: hw_ = ip(t.r, [1361, 1372, 1381, 1383], [10.2, 8.6, 7.2, 5]) * (.72 if abs(abs(c_) - 90) < 31 else 1); g = np.maximum(g, np.clip((hw_ - np.abs(q_(c_))) / 1.8, 0, 1) * np.clip((1383.5 - t.r) / 2, 0, 1) * ip(t.r, [1361, 1372, 1374, 1383], [13, 11, 8, 6]))
            return stone(t, l, k) * (g < .5) - 9 * blur(w.astype(np.float32), 1) + g
        def ghost(t, c):
            X, Y_ = t.place(); o = np.zeros_like(t.d)
            for x, y, r0, r1, ra, rb in ICI:
                k_ = (t.r - r0) / (r1 - r0); f = ip(k_, *shape) * (k_ > 0) * (k_ < 1); front_ = (np.sign(y) * t.cs < 0) | (y == 0); o = np.maximum(o, np.clip((ra * f + 2.4 - np.abs(X - x)) / 1.5, 0, 1) * (f > 0) * front_ * (1 - t.t)); o = np.maximum(o, np.clip((rb * f + 2.4 - np.abs(Y_ - y)) / 1.5, 0, 1) * (f > 0) * t.t * ((np.sign(x - AX) * t.sn > 0)))
            return o
        lathe("drum", 1361, 1469, ([1361, 1469], [108.4, 108.4]), ([1361, 1469], [76.6, 76.6]), drum, T=300, plain=ghost, hid=STONE)
        for n, (x, y, r0, r1, ra, rb) in enumerate(ICI): v = np.linspace(r0, r1, 24); f = ip((v - r0) / (r1 - r0), *shape); t = Turn(S, v, x, ra * f, rb * f, 20, (30, 46) if y == 0 else (43, 51), left=y == 0, right=y == 0, cy=y); t.add(M, f"icicleP{n}", wc=ice, wk=ki)
        prof = [1464, 1466.5, 1469, 1474, 1478, 1500, 1506, 1510.5]; lathe("foot", 1464, 1510.5, (prof, [107, 114, 116, 117, 119.4, 119.4, 116, 110]), (prof, [76, 82, 84, 85, 86.4, 86.4, 84, 79]), lambda t, l, k: 2 * ring_detail(l, 1, 5, .15) * (t.r < 1500), caps=(False, True))
    M.finish(K, trust=("blade",), hid={"blade": 738.0}); return M, cov, K

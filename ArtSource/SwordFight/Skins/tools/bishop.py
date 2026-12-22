# Bishop "Stained Glass": silver tracery over coloured glass on the blade, a gothic lantern and a pierced crossguard with rose
# discs, black leather grip under double silver wires, a pointed pommel with rose windows.
import os
import numpy as np
from field import *
from carve import *
from relief import *
from sheet import coverage, background
AX = 500.0
CFG = dict(axis=AX, back_twist=(1219, 1352, 7.8, 33.5), noflow=[(1218, 1352, 0, 1001)])
PANELS = dict(F=(256, 744), B=(256, 744), S=(454, 547))
SILVER, GLASS, LEATHER = range(3)
MATS = [(1, .26, .5), (0, .16, .12), (0, .46, .12)]                                        # metal, rough, spec
CHECK = dict(half=250, side=60, hilt=770, bh=66)
I3 = np.eye(3)

def classes(S, I, k):
    b = np.dstack([blur(I[..., i], 1) for i in range(3)]); r = np.arange(S.h)[:, None] + .5; sat, lum = b.max(2) - b.min(2), b.mean(2); grip = (r > 1218) & (r < 1353); leather = grip & (lum < .36); glass = ~grip & (sat > .17); silver = ~(leather | glass)
    return np.dstack([blur(q.astype(np.float32), 1) for q in (silver, glass, leather)])

def build(S):
    only = os.environ.get("SKIN_ONLY", ""); on = lambda n: not only or n in only          # a preview may build some of the parts
    M = Model(S, PANELS, MATS); h = S.h; yy = np.arange(h); r_ = yy + .5; ip = np.interp; K = {k: classes(S, getattr(S, k), k) for k in "FBS"}; S.L, K["L"] = (flip_side(S, a, 1219, 1352) for a in (S.S, K["S"]))
    bg = background(S.F); bg[S.foot + 1:] = True; cov = coverage(S.F, bg); xx = np.arange(S.w) + .5; ft = slice(1494, h); hw = ip(r_[ft], [1494, 1512.6], [13.0, .2])[:, None]; cov[ft] = np.clip(hw - np.abs(xx - AX) + .5, 0, 1) * (r_[ft, None] < 1512.6); L, R = side_edges(cov)
    sl, sr = side_edges(coverage(S.S, background(S.S))); Es = fill((sr - sl) / 2, 47, 1494); lo = yy > 1490; Es[lo] = ip(r_[lo], [1490, 1512.6], [11.6, .2]); l5, r5 = side_edges(cov, 430, 570); hx = np.where((yy > 1190) & (yy < 1350), fill((r5 - l5) / 2), fill((R - L) / 2)); tone = tones(S.F, K["F"] * (cov > .98)[..., None]); E0 = med(Es, 1)
    # ---- blade: silver frame, dark gap, panes under lead lines; three quatrefoils stand higher
    if on("blade"):
        eL, eR = side_edges(cov, 430, 570)
        for e, v in ((eL, 442.3), (eR, 557.8)): e[800:] = v
        eL, eR = (smooth_rows(e, [], 5, r0=S.tip) for e in (eL, eR)); Eb = np.minimum(gauss(med(Es, 26), 10), 19); Eb[:150] = np.minimum(Eb[:150], E0[:150])
        for f in "FB":
            W = Win(S, getattr(S, f), 436, 564, 40, 906, K[f]); X, Y = W.X, W.Y; xa = np.abs(X - AX); body = between(W, eL, eR, top=S.tip - .3, bot=905); half = W.row((eR - eL) / 2); lead = W.K[..., SILVER]
            g_ = blur((W.K[..., GLASS] > .5).astype(np.float32), 1) > .3; ring = ip(Y, [40, 70, 100, 190, 260, 906], [40, 30, 14, 12.5, 10.8, 10.8]); inside = body > ring; fr = 9.6 * np.clip(np.minimum(body, half) / 8.4, 0, 1) ** .85; fr = np.minimum(fr, W.row(np.maximum(E0 - .2, .4))) - 2.4 * ss(body, ring - 2.2, ring - .4) * (body > 5)
            t = np.clip(xa / np.maximum(half - ring, 1), 0, 1); base = np.minimum(10.6 + 2.0 * (1 - t ** 2), W.row(Eb) - 2.6); s = outline(np.where(inside, lead, 0), 12, .8); pane = np.maximum(-s, 0); top = np.maximum(W.row(Eb), base + 1.5)
            H = base - .6 + 1.5 * dome(pane / 5); med_ = np.zeros_like(H)
            for y0 in (276, 435, 637): med_ = np.maximum(med_, np.clip((25 - np.hypot(X - AX, Y - y0)) / 3, 0, 1))
            more = np.maximum(W.row(gauss(med(Es, 2), 3)) - W.row(Eb), 0) * med_; H = H + more * (.55 + .7 * dome(pane / 6)) + 1.2 * med_; top = top + more; top = base + (top - base) * (.22 + .78 * ss(body - ring, 1, 10)); H = np.where(inside, H, fr); kb = W.K.copy(); kb[body < ring - 2] = I3[SILVER]; wc, wk = walls(kb, tone, body > 1.5); flat(M, "blade" + f, f, body, H, W.x0, W.r0, wc, wk, keep=(s < 2.6) | (Y < 48)); flat(M, "lead" + f, f, s, top - np.minimum(2.2, .5 * (top - base)) * (1 - dome(s / 2.4)), W.x0, W.r0, *walls(np.broadcast_to(I3[SILVER], W.K.shape), tone, s > .5), foot=base - 1.2)
    # ---- lantern, band, waist, crossguard: one height picture on planes that turn away towards the corners
    G = Win(S, S.F, 256, 744, 780, 1202); X, Y = G.X, G.Y; xa = np.abs(X - AX); gable = (Y > 787 + 1.17 * xa) & (xa < 99); spire = np.abs(xa - 53) < ip(Y, [802, 806, 818, 824, 850], [0, 2, 4, 6.5, 10]); m = gable | ((Y > 802) & (xa > 57.2)) | (spire & (Y > 802) & (Y < 850)) | (Y > 905); m &= Y < 1200.5
    sg = outline(blur(m.astype(np.float32), 0) * cov[G.at], 40, .8); fall = lambda a, b, c, d: a - np.clip((xa - c) / (d - c), 0, 1) * (a - b); top = G.row(np.maximum(E0, 1)); z = lambda a, b: ss(Y, a - 2, a + 2) * (1 - ss(Y, b - 2, b + 2))
    PL = z(700, 988) * np.minimum(fall(24, 7, 38, 90), top - 3) + z(988, 1027) * fall(28, 9, 44, 86) + z(1027, 1103) * fall(22.5, 7, 28, 60) + z(1103, 1300) * np.where(xa < 40, np.minimum(top - 3, 32), 0); boss = ip(xa + 0 * Y, [22, 62, 95, 205, 245], [1, .35, .06, 0, 0]); gd = 11.5 + (np.minimum(top - 3, 32) - 11.5) * boss; mold = fall(23.5, 8, 34, 84)
    rail = 1108 + 14 * np.clip((60 - xa) / 60, 0, 1); q = ss(Y, rail - 3, rail + 3); PL = PL * (1 - ss(Y, 1101, 1105)) + (mold * (1 - q) + gd * q) * ss(Y, 1101, 1105)
    if on("guard"):
        for f in "FB":
            W = Win(S, getattr(S, f), 256, 744, 780, 1202, K[f]); s = outline(np.where(sg > 0, W.K[..., SILVER], 0), 12, .8); pane = np.maximum(-s, 0) * (sg > 0); board = np.clip((9 - np.abs(Y - 787 - 1.17 * xa - 8)) / 3, 0, 1) * (xa < 98) * (Y < 906)
            rim_ = lambda H, v: np.maximum(H - np.minimum(6, H * .55) * (1 - dome(np.maximum(sg, 0) / 6)), v); H = rim_(PL - 1.0 + 2.2 * dome(pane / 6), .5); Ht = rim_(PL + 3.0 + 1.2 * board, 1.2) - 1.5 * (1 - dome(s / 2.6)); wc, wk = walls(W.K, tone, sg > 1.5); flat(M, "guard" + f, f, sg, H, W.x0, W.r0, wc, wk, keep=(s < 2.6) | (sg < 2)); flat(M, "glead" + f, f, np.minimum(s, sg), np.maximum(Ht, .8), W.x0, W.r0, *walls(np.broadcast_to(I3[SILVER], W.K.shape), tone, s > .5), foot=np.maximum(H - 1.2, 0))
    pics = {k: getattr(S, k).mean(2) for k in "FBSL"}
    def lathe(name, a, b, relief=None, caps=(False, False), T=144):
        rr = np.arange(a, b + .01, 1.0); t = Turn(S, rr, AX, ip(rr, r_, gauss(med(hx, 1), .7)), ip(rr, r_, gauss(E0, .7)), T)
        if relief: t.d = relief(t, t.pic(pics))
        t.add(M, name, caps, tone[SILVER], I3[SILVER]); return t
    # ---- collars, leather grip with double wires (a real two-start helix), pommel
    if on("grip"):
        lathe("collar", 1197.5, 1219.5); lathe("collar2", 1350.5, 1401.5)
        gG = {k: K[k][..., SILVER].copy() for k in "FBSL"}; a0, b0, per = 35.0, 24.2, 33.5; wd = Wound(S, gG, AX, a0 + 1.2, b0 + 1.2, per, 2, 1222, 1222 + round(per * 3)); T = 192; rr = np.arange(1217.0, 1353.1, .5); t = Turn(S, rr, AX, a0, b0, T, wide=(40, 50)); d = wd.off(rr, t.TH) * .94; wd.resheet((dict(S=S.S, L=S.L), K), 1219, 1352)
        w = np.maximum(np.sqrt(np.clip(1 - ((d - 2.0) / 2.1) ** 2, 0, 1)), np.sqrt(np.clip(1 - ((d + 2.0) / 2.1) ** 2, 0, 1))); lum = t.pic({k: getattr(S, k).mean(2) for k in "FBSL"}); prof = [float(lum[(np.abs(d - v) < .4)].mean()) for v in np.arange(-8, 8.1, 1)]; print("wire profile", np.round(prof, 2)); t.d = np.where(w > 0, 2.7 * w, .5 * ring_detail(lum, 1, 4, .1))
        ck = np.zeros((*d.shape, 3)); g_ = 1 - ss(np.abs(d), 3.8, 4.8); ck[..., SILVER], ck[..., LEATHER] = g_, 1 - g_; t.add(M, "grip", wc=ck @ tone, wk=ck)
    if on("pommel"):
        P_ = Win(S, S.F, 436, 564, 1396, 1514); xa = np.abs(P_.X - AX); sp = outline(cov[P_.at], 40, .8); sp = np.minimum(sp, P_.Y - 1396.5); A, B = P_.row(np.maximum(gauss(med(hx, 1), .8), .5)), P_.row(np.maximum(gauss(med(Es, 2), 1.5), .5)); lens_ = 1 - np.clip(xa / A, 0, 1) ** 1.3; lens_ = lens_ / 1.0
        for f in "FB":
            W = Win(S, getattr(S, f), 436, 564, 1396, 1514, K[f]); s = outline(np.where(sp > 0, W.K[..., SILVER], 0), 10, .8); pane = np.maximum(-s, 0) * (sp > 0); k = np.clip(B / 12, 0, 1); H = np.maximum(B - 2.4 * k, .3) * lens_; Hg = np.maximum(H + k * 1.9 * dome(pane / 4) * np.clip(sp / 4, 0, 1), .15); Ht = np.maximum(H + k * (2.4 - 1.3 * (1 - dome(s / 2.4))) * np.clip(sp / 3, 0, 1), .3); wc, wk = walls(W.K, tone, sp > 1.5); flat(M, "pommel" + f, f, sp, Hg, W.x0, W.r0, wc, wk, keep=(s < 2.6) | (sp < 2) | (P_.Y > 1500)); flat(M, "plead" + f, f, np.minimum(s, sp), Ht, W.x0, W.r0, *walls(np.broadcast_to(I3[SILVER], W.K.shape), tone, s > .5), foot=np.maximum(Hg - 1.2, 0))
    M.finish(K, trust=("blade", "lead", "guard", "glead", "pommel", "plead")); return M, cov, K

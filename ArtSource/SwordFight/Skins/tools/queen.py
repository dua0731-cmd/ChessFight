# Queen "Night Sky": navy enamel with a constellation and a crescent in a silver frame, swept crescent guard with a sapphire in a
# wreath of stars, navy grip under two silver cords, a ring pommel with an eight-point star.
import os
import numpy as np
from field import *
from carve import *
from relief import *
from sheet import coverage, background
AX = 500.5
# the side sheet draws collars and pommel up to 28 rows higher than the front does: (front row, side row) of the same thing
CFG = dict(axis=AX, back_twist=(1143, 1312, 0.0, 44.5), noflow=[(200, 890, 0, 1001), (1130, 1320, 0, 1001)], side_map=[(27, 27), (774, 774), (891, 894), (971.5, 966), (1108.5, 1083), (1140, 1112), (1313, 1288), (1345, 1321), (1432.3, 1403.7), (1523, 1523)])
PANELS = dict(F=(228, 773), B=(228, 773), S=(448, 553))
SILVER, NAVY, GEM = range(3)
MATS = [(1, .25, .5), (0, .38, .10), (0, .12, .14)]                                        # metal, rough, spec
CHECK = dict(half=278, side=60, hilt=850, bh=72)
I3 = np.eye(3)
G0, G1 = (500.5, 971.6), (500.6, 1432.3)                                                  # sapphire, pommel gem
_h = [(436, 957), (565, 957), (410, 988), (589, 988), (437, 988), (564, 988), (293, 1012), (706, 1012), (394, 1029), (607, 1030), (346, 1037), (653, 1037), (431, 1032), (569, 1032), (474, 1385), (527, 1384), (544, 1409), (460, 1410)]
HOLES = dict(F=_h, B=[(435, 957), (565, 957), (411, 988), (589, 988), (437, 988), (564, 987), (294, 1012), (706, 1012), (393, 1030), (608, 1031), (346, 1037), (653, 1037), (431, 1032), (570, 1032), (474, 1384), (528, 1384), (545, 1409), (459, 1409)])

def classes(S, I, k):
    b = np.dstack([blur(I[..., i], 1) for i in range(3)]); r = np.arange(S.h)[:, None] + .5; x = np.arange(S.w)[None] + .5; blue = b[..., 2] - b[..., 0]; lum = b.mean(2)
    gem = (np.hypot(x - G0[0], r - G0[1]) < 36.8) | (np.hypot(x - G1[0], r - G1[1]) < 22.3) if k in "FB" else (blue > .10) & (((np.abs(r - G0[1]) < 40) & (np.abs(x - S.sx) > 27)) | ((np.abs(r - G1[1]) < 34) & (np.abs(x - S.sx) > 24)))
    navy = (blue > .075) & (lum < .40) & ~gem; silver = ~(gem | navy); return np.dstack([blur(q.astype(np.float32), 1) for q in (silver, navy, gem)])

def build(S):
    only = os.environ.get("SKIN_ONLY", ""); on = lambda n: not only or n in only          # a preview may build some of the parts
    M = Model(S, PANELS, MATS); h = S.h; yy = np.arange(h); r_ = yy + .5; ip = np.interp; K = {k: classes(S, getattr(S, k), k) for k in "FBS"}; S.L, K["L"] = (flip_side(S, a, 1141, 1312) for a in (S.S, K["S"]))
    bg = background(S.F, .93, HOLES["F"]); bg[S.foot + 1:] = True; cov = coverage(S.F, bg); xx = np.arange(S.w) + .5; ft = slice(1504, h); cov[ft] = np.clip(ip(r_[ft], [1504, 1523.6], [3.7, .1])[:, None] - np.abs(xx - G1[0]) + .5, 0, 1) * (r_[ft, None] < 1523.6); L, R = side_edges(cov)
    sl, sr = side_edges(coverage(S.S, background(S.S))); Es = fill((sr - sl) / 2, 28, 1506); lo = yy > 1500; Es[lo] = ip(r_[lo], [1500, 1523.6], [6.2, .1]); hx = fill((R - L) / 2); tone = tones(S.F, K["F"] * (cov > .98)[..., None]); E0 = med(Es, 1); pv = [np.broadcast_to(I3[SILVER], (1, 1, 3))]
    silver_walls = lambda W, s: walls(np.broadcast_to(I3[SILVER], W.K.shape), tone, s > .5)
    # ---- blade: silver bevel, the enamel plate standing on it, stars, thread and crescent as cut silver
    if on("blade"):
        eL, eR = side_edges(cov, 420, 580); eL[906:], eR[906:] = eL[905], eR[905]
        eL, eR = (smooth_rows(e, [], 6, r0=S.tip) for e in (eL, eR)); half = (eR - eL) / 2; Eb = gauss(ip(yy, [28, 60, 94, 120, 150, 200, 260, 300, 380, 500, 640, 720, 900], [.8, 4.6, 6.2, 7.6, 9.2, 11, 12.1, 13, 14, 15, 15.2, 16, 16.4]), 3); bv = np.minimum(Eb, ip(yy, [28, 60, 110, 160, 900], [.8, 4.6, 7.4, 8.7, 8.7]))
        for f in "FB":
            W = Win(S, getattr(S, f), 428, 573, 20, 960, K[f]); X, Y = W.X, W.Y; body = between(W, eL, eR, top=S.tip - .3, bot=958); nav = blur((W.K[..., SILVER] < .5).astype(np.float32), 1) > .5; nav &= (body > 6) & (Y < 880) & (np.abs(X - AX) < 60)
            pl, pr = side_edges(blur(nav.astype(np.float32), 1)); a = np.full(h, np.nan); b = a.copy(); a[20:960], b[20:960] = pl + 428, pr + 428; ok = slice(104, 800)
            for v, sg_ in ((a, -1), (b, 1)): w = np.nonzero(~np.isnan(v))[0]; v[:104] = np.nan; v[104:800] = rim(yy[104:800], fill(v, 104, 800)[104:800], sg_); v[800:] = np.polyval(np.polyfit(yy[640:800], v[640:800], 1), yy[800:]); v[:104] = ip(yy[:104], [96, 104], [AX, v[104]])
            pan = between(W, a, b, top=96, bot=958); hs = W.row(bv) * np.clip(np.maximum(body, 0) / np.maximum(np.maximum(body, 0) - np.minimum(pan, 0), .8), 0, 1); mid = W.row((eL + eR) / 2); rid = W.row(Eb) * np.clip(1 - np.abs(X - mid) / np.maximum(W.row(half), .5), 0, 1); hs = np.where(Y < 96, rid, np.where(Y < 130, np.maximum(hs, rid * (130 - Y) / 34), hs))
            P = W.row(np.maximum(Eb, bv + .5)); s = outline(np.where((pan > 1.5) & (Y < 884), W.K[..., SILVER], 0), 14, .7); wc, wk = silver_walls(W, body); flat(M, "blade" + f, f, body, hs, W.x0, W.r0, wc, wk, keep=pan < 2.6); flat(M, "plate" + f, f, pan, P - 1.0 * (1 - dome(np.maximum(pan, 0) / 1.8)), W.x0, W.r0, *walls(np.broadcast_to(I3[NAVY], W.K.shape), tone, pan > .5), foot=np.maximum(hs - 1.0, 0))
            pk = {}; Hs = P + .4 + np.minimum(1.55 * np.maximum(s, 0), np.maximum(W.row(gauss(med(Es, 1), 1)) - P - .4, 1.2)); flat(M, "star" + f, f, s, Hs, W.x0, W.r0, *silver_walls(W, s), foot=np.broadcast_to(P - 1.5, s.shape))
    # ---- guard: cut silver on three depths (arms, wreath, leaves), navy between, the sapphire in its ring
    G = Win(S, S.F, 228, 773, 852, 1112); X, Y = G.X, G.Y; xa = np.abs(X - AX); rho = np.hypot(X - G0[0], Y - G0[1]); out = side_edges(cov, 420, 580); edge = ip(Y, [852, 880, 908], [62.5, 66, 72.5]); m = (Y > 908) | (xa > edge) | ((rho < 86) & (Y > 884) & (xa < 50)); m &= Y < 1110.5
    if on("guard"):
        for f in "FB":
            W = Win(S, getattr(S, f), 228, 773, 852, 1112, K[f]); bgf = background(getattr(S, f), .93, HOLES[f]) if f == "B" else bg; cv = coverage(getattr(S, f), bgf)[G.at] if f == "B" else cov[G.at]; m2 = blur(m.astype(np.float32), 1) * cv; sg = outline(m2, 40, .8); s = outline(np.where(sg > -.5, W.K[..., SILVER] * m2, 0), 16, .8)
            core = 1 - ss(xa, 58, 84); low = ss(Y, 1024, 1044) * core; P = 3.0 + core * 9.5 + low * 1.0; star = np.clip((86 - rho) / 4, 0, 1) * np.clip((rho - 41) / 1.5, 0, 1) * (Y < 1034); sl_ = 1.15 + .55 * star; cap = 9.5 + 5.5 * star + 0 * low; Hs = P + np.minimum(sl_ * np.maximum(s, 0), cap); tipst = np.hypot(xa - 228.2, Y - 891) < 33; Hs = np.where(tipst & (Y < 924), 1 + 2.6 * np.maximum(s, 0), Hs)
            ring = np.minimum(rho - 36.6, 42.2 - rho); gemH = ip(rho, [0, 8, 16, 24, 32, 37.5], [45, 44.8, 43.6, 40.6, 34.6, 29.5]); wc, wk = walls(W.K, tone, sg > 1.5); H = np.where(rho < 41, 22.0, P - 1.0 - 1.0 * (1 - ss(sg, 0, 2)))
            flat(M, "guard" + f, f, sg, H, W.x0, W.r0, wc, wk, keep=(s < 2.6) | (sg < 2)); s2 = np.minimum(np.minimum(s, sg), rho - 39.5); flat(M, "silver" + f, f, s2, np.maximum(Hs, .8), W.x0, W.r0, *silver_walls(W, s2), foot=np.maximum(P - 2.2, 0))
            kb = np.broadcast_to(I3[SILVER], W.K.shape); flat(M, "bezel" + f, f, ring.astype(np.float32), 27.5 + 3.2 * dome(np.maximum(ring, 0) / 2.8), W.x0, W.r0, *silver_walls(W, ring), foot=12.0); flat(M, "gem" + f, f, (37.4 - rho).astype(np.float32), facet(X - G0[0], Y - G0[1], rho, gemH), W.x0, W.r0, *walls(np.broadcast_to(I3[GEM], W.K.shape), tone, rho < 34), foot=24.0)
    pics = {k: getattr(S, k).mean(2) for k in "FBSL"}
    def lathe(name, a, b, relief=None, caps=(False, False), T=192, A=None, B=None, cls=SILVER, step=.75):
        rr = np.arange(a, b + .01, step); t = Turn(S, rr, AX, ip(rr, r_, gauss(med(hx, 1), .7)) if A is None else ip(rr, *A), ip(rr, r_, gauss(E0, .7)) if B is None else ip(rr, *B), T)
        if relief: t.d = relief(t, t.pic(pics))
        t.add(M, name, caps, tone[cls], I3[cls]); return t
    if on("grip"):
        cr = lambda a, b: (lambda t, l: ss(t.r, a + 7, a + 9) * (1 - ss(t.r, b - 9, b - 7)) * (2.0 * ring_pillow(l, 3, 5, .05, 1) - 1.6))
        l5, r5 = side_edges(cov, 440, 561); hx5 = fill((r5 - l5) / 2); keep_ = hx.copy(); hx[1100:1350] = hx5[1100:1350]
        lathe("collar", 1107, 1142, cr(1107, 1142), (True, True)); lathe("collar2", 1311.5, 1346.5, cr(1311.5, 1346.5), (True, True))
        gG = {k: K[k][..., SILVER].copy() for k in "FBSL"}; a0, b0, per, cw = 35.4, 25.8, 44.5, 4.3; wd = Wound(S, gG, AX, a0 + 1.6, b0 + 1.6, per, 2, 1150, 1150 + round(per * 3)); T = 192; rr = np.arange(1139.0, 1314.1, .75); t = Turn(S, rr, AX, a0, b0, T, wide=(40, 50)); d = wd.off(rr, t.TH) * .92; wd.resheet((dict(S=S.S, L=S.L), K), 1143, 1312)
        lum = t.pic({k: getattr(S, k).mean(2) for k in "FBSL"}); print("cord profile", np.round([float(lum[(np.abs(d - v) < .4)].mean()) for v in np.arange(-9, 9.1, 1.5)], 2)); t.d = np.maximum(5.5 * np.sqrt(np.clip(1 - (d / cw) ** 2, 0, 1)), 1.7 * np.clip(1 - ((np.abs(d) - per * .46) / (per * .46)) ** 2, 0, 1))
        ck = np.zeros((*d.shape, 3)); g_ = 1 - ss(np.abs(d), cw - .5, cw + .5); ck[..., SILVER], ck[..., NAVY] = g_, 1 - g_; t.add(M, "grip", wc=ck @ tone, wk=ck)
    # ---- pommel: navy socket, ring, eight-point star with ridged arms, gem
    if on("pommel"):
        lathe("socket", 1344, 1408, None, (False, True), A=([1344, 1350, 1356, 1366, 1380, 1394, 1408], [34.6, 35.6, 34, 30, 24.6, 17, 8]), B=([1344, 1350, 1356, 1366, 1380, 1394, 1408], [15, 15, 14.5, 13, 11, 9, 5]), cls=NAVY); G = Win(S, S.F, 412, 590, 1340, 1526); X, Y = G.X, G.Y; dx, dy = X - G1[0], Y - G1[1]; rho = np.hypot(dx, dy); rr_ = np.hypot(X - 500.8, Y - 1407)
        tips = [(500.6, 1345.0), (549.4, 1381.7), (580.2, 1431.3), (550.6, 1479.2), (500.6, 1523.8), (450.8, 1479.0), (421.6, 1431.3), (450.2, 1381.7)]; inn = [(518.4, 1391.5), (536, 1414), (539, 1446), (519, 1466), (484.5, 1466), (463, 1446), (467, 1414), (483, 1392.5)]; star = poly_sd([p for t_, i_ in zip(tips, inn) for p in (t_, i_)], np.broadcast_to(X, rho.shape).copy(), np.broadcast_to(Y, rho.shape).copy()); up_ = arms(dx, dy, star, tips, inn)
        for f in "FB":
            W = Win(S, getattr(S, f), 412, 590, 1340, 1526, K[f]); rg = np.minimum(rr_ - 43.8, 65.4 - rr_); rg = np.where(Y < 1347, np.minimum(rg, Y - 1347), rg).astype(np.float32); flat(M, "ring" + f, f, rg, np.where(rr_ > 55.6, 6.4 + 1.8 * dome((65.4 - rr_) / 4.4) - .5 * ss(56.8 - rr_, 0, 1.2), 7.7 * (rr_ - 43.8) / 11.8 + .3), W.x0, W.r0, *silver_walls(W, rg))
            flat(M, "pstar" + f, f, np.minimum(star, rho - 24).astype(np.float32), up_, W.x0, W.r0, *silver_walls(W, star), sm=0); bz = np.minimum(rho - 21.8, 26.8 - rho).astype(np.float32); flat(M, "pbezel" + f, f, bz, 25.5 + 2.6 * dome(np.maximum(bz, 0) / 2.5), W.x0, W.r0, *silver_walls(W, bz)); flat(M, "pgem" + f, f, (22.6 - rho).astype(np.float32), facet(dx, dy, rho, ip(rho, [0, 6, 12, 18, 22.8], [40, 39.8, 38.4, 34.4, 27.5])), W.x0, W.r0, *walls(np.broadcast_to(I3[GEM], W.K.shape), tone, rho < 20), foot=18.0)
    M.finish(K, trust=("blade", "plate", "star", "guard", "silver", "bezel", "gem", "pstar", "pbezel", "pgem", "ring")); return M, cov, K

def rim(y, v, out):
    """the plate's edge as a smooth curve: star points that cover it are bites on the inner side and left out of the fit (out: -1 left edge, 1 right)"""
    t = (y - y.mean()) / 350; ok = np.ones(len(y), bool)
    for lim in (4, 2.5, 1.5, 1.0, .8, .8): c = np.polyfit(t[ok], v[ok], 6); e = (np.polyval(c, t) - v) * out; ok = (e < lim) & (e > -2 * lim)
    print("plate edge", "right" if out > 0 else "left", "rows used %d%%" % (100 * ok.mean()), "rms %.2f" % np.sqrt((e[ok] ** 2).mean())); return np.polyval(c, t)
def facet(x, y, rho, H):
    """a cut stone: the round height profile broken into flat facets, 16 round the girdle and 8 round the table"""
    a = np.arctan2(y, x); f = lambda n, o: rho * np.cos((a + o + np.pi / n) % (2 * np.pi / n) - np.pi / n); i = np.argsort(rho.ravel()); r_, h_ = rho.ravel()[i][::37], H.ravel()[i][::37]; g = lambda q: np.interp(q, r_, h_); return np.minimum(g(f(16, .1)), g(f(8, 0)) + .8)
def arms(dx, dy, sd, tips, inn):
    """height of the pommel star: eight ridged arms. They ride over the ring (floor 8.6) and run out to an edge beyond it; the
    top arm stays high because the socket lies behind it"""
    c = np.array(G1); a = np.arctan2(dy, dx); k = np.array([np.arctan2(y - c[1], x - c[0]) for x, y in inn]); H = np.zeros_like(sd); base = 26.0
    for i, t in enumerate(tips):
        q = np.array(t) - c; L = np.hypot(*q); e = q / L; u = dx * e[0] + dy * e[1]; c2 = [np.array(p) - c for p in (inn[i - 1], inn[i])]; sn = np.mean([abs(p[1] * e[0] - p[0] * e[1]) / np.hypot(*(p - q)) for p in c2])
        lo = np.interp(u, *{0: ([26, 60, 87], [9, 12.6, 14.8]), 1: ([26, 70], [8.6, 8.6]), 7: ([26, 70], [8.6, 8.6]), 2: ([66, L], [8.6, .4]), 6: ([66, L], [8.6, .4]), 3: ([48, L], [8.6, .4]), 5: ([48, L], [8.6, .4]), 4: ([42, L], [8.6, .1])}[i])
        run = np.clip((L - u) / (L - base), 0, 1.2); hi = 22.5 if i == 0 else np.maximum(19.5 * run, lo) if i == 4 else lo + 14 * run; h = lo + (hi - lo) * np.clip(sd / np.maximum((L - u) * sn, .3), 0, 1)
        lo_, hi_ = k[i - 1], k[i]; inside = ((a - lo_) % (2 * np.pi)) < ((hi_ - lo_) % (2 * np.pi)); H = np.where(inside, h, H)
    return H

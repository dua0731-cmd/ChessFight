# King "Jade Seal": green jade panel and silver bevel, gold rib and frets, two seal blocks, meander guard, rope-wound grip.
import numpy as np
from field import *
from carve import *
from relief import *
from sheet import coverage, background
CFG = dict(axis=500.7, noflow=[(1096, 1304, 0, 1001)])
PANELS = dict(F=(276, 726), B=(276, 726), S=(446, 556))
GOLD, JADE, SILVER, LACQUER = range(4)
#        metal rough spec
MATS = [(1, .27, .5), (0, .22, .14), (1, .20, .5), (0, .26, .10)]

def classes(S, I, k):
    R, G, B = (blur(I[..., i], 1) for i in range(3)); r = np.arange(S.h)[:, None]; x = np.arange(S.w)[None]; gold = (R - B > .13) & (R > G * 1.03); grip = (r > 1099) & (r < 1303) & ~gold
    ax = S.axis if k in "FB" else S.sx; ad = np.abs(x + .5 - ax); jade = (G > R + .025) & (G > B + .015) & ~grip & ~gold
    if k in "FB": silver = ~gold & ~jade & ~grip & (r < 936) & (ad < 66)
    else: silver = ~gold & ~jade & ~grip & (r < 960) & (ad < 9.2)
    gold = ~jade & ~silver & ~grip; return np.dstack([blur(q.astype(np.float32), 1) for q in (gold, jade, silver, grip)])

def build(S):
    M = Model(S, PANELS, MATS); h = S.h; ax = S.axis; sl, sr = side_edges(coverage(S.S, background(S.S))); Es = med(fill((sr - sl) / 2), 1); yy = np.arange(h); r_ = yy + .5; ip = lambda q, a, b: np.interp(q, a, b)
    bg = background(S.F); bg[S.foot + 1:] = True; cov = coverage(S.F, bg); cov[S.foot + 1:] = 0; L, R = side_edges(cov); K = {k: classes(S, getattr(S, k), k) for k in "FBS"}; S.L, K["L"] = (flip_side(S, a, 1099, 1303) for a in (S.S, K["S"])); tone = tones(S.F, K["F"] * (cov > .98)[..., None])
    # ---- blade: the sheet's outline down to row 885, straight on under the guard
    bot = 934.0; k = (yy > 640) & (yy < 885); eL, eR = L.copy(), R.copy(); lo = yy > 885
    for e in (eL, eR): f = np.polyfit(yy[k], e[k], 1); e[lo] = np.polyval(f, yy[lo])
    eL, eR = (smooth_rows(e, [210], 7, r0=S.tip) for e in (eL, eR)); mid = (eL + eR) / 2; hw = (eR - eL) / 2; mid = gauss(med(mid, 9), 12); eL, eR = mid - hw, mid + hw
    sD = ip(yy, [34, 46, 60, 78, 1000], [.8, 4.6, 7.2, 8.6, 8.6]); jD = ip(yy, [60, 74, 100, 212, 500, 900], [7.6, 9.4, 10.6, 12.6, 13.0, 13.4]); rD = ip(yy, [64, 74, 100, 134, 150, 212, 500, 650, 770, 900], [8.4, 10.6, 11.6, 13.9, 16, 17.8, 18.5, 19.4, 20.6, 24])
    # guard outline: everything between the blade and the collar that is not blade
    G = Win(S, S.F, 284, 718, 880, 1064); ad = np.abs(G.X - ax); gF = K["F"][G.at]; g = (cov[G.at] > .5) & (G.Y > 884) & (G.Y < 1060) & ~((G.Y < 934) & (ad > 41) & (gF[..., GOLD] < .5)); sg0 = outline(np.where(blur(g.astype(np.float32), 1) > .01, np.minimum(cov[G.at], blur(g.astype(np.float32), 1) * 1.6), 0), 44, 1.0); sg0 = np.minimum(sg0, np.minimum(G.Y - 884.5, 1059.5 - G.Y))
    EB = gauss(med(np.where(yy < 958, Es[962], np.where(yy > 1056, Es[1055], Es)), 1), .8); small, big = rect(G.X, G.Y, ax - 34.2, ax + 34.2, 886.5, 957.5, 3), rect(G.X, G.Y, ax - 51, ax + 51, 956.5, 1059.5, 7); sg = np.maximum(sg0, np.maximum(small, big))
    for f in "FB":
        W = Win(S, getattr(S, f), 436, 566, 30, 940, K[f]); X, Y = W.X, W.Y; body = between(W, eL, eR, top=S.tip - .3, bot=bot); gold = W.K[..., GOLD] > .5; pan = (W.K[..., SILVER] < .5) & (body > 5) & (Y < 890); pan[:36] = False
        pl, pr = side_edges(blur(pan.astype(np.float32), 1)); r0 = 70; hp = np.full(h, np.nan); hp[30:940] = (pr - pl) / 2; hp = smooth_rows(fill(hp, r0 + 1, 879), [210], 6, k=6, r0=r0, r1=880); hp = np.where(yy < r0 + 1, ip(yy, [58, r0 + 1], [0, hp[r0 + 1]]), hp); f_ = np.polyfit(yy[600:850], hp[600:850], 1); hp = np.where(yy > 850, np.polyval(f_, yy), hp)
        sp = between(W, mid - hp, mid + hp, top=64, bot=bot); cx, sd_, jd, rd = W.row(mid), W.row(sD), W.row(jD), W.row(rD)
        # silver: a bevel from the edge up to the panel; above the panel the two bevels meet in a ridge
        b0 = np.maximum(body, 0); hs = sd_ * np.clip(b0 / np.maximum(b0 - np.minimum(sp, 0), 1.0), 0, 1); ridge = sd_ * np.clip(1 - np.abs(X - cx) / np.maximum(W.row(hw), .5), 0, 1); hs = np.where(Y < 64, ridge, np.where(Y < 80, np.maximum(hs, ridge * (80 - Y) / 16), hs))
        H = np.where(sp > 0, jd - 1.2 * (1 - ss(sp, 0, 1.6)), hs); rw = ip(Y, [62, 76, 110, 212, 420, 700, 890], [.6, 2.2, 3.4, 4.8, 6.6, 8.2, 9.4]); rib = rw - np.abs(X - ax); H = np.where((rib > 0) & (Y > 60), np.maximum(H, jd + (rd - jd) * dome(rib / np.minimum(rw, 6.0))), H)
        # frets and scrolls lie on the jade, as high as the side sheet shows them in that row
        fr = gold & (np.abs(X - ax) > rw - .5) & (body > 2) & (Y > 120) & (Y < 900); sf = outline(np.where(fr, 1, 0) * W.K[..., GOLD] + np.where(fr, 0, .5) * np.minimum(W.K[..., GOLD], .9) * (blur(fr.astype(np.float32), 1) > .1), 24, 1.1); top = W.row(np.maximum(Es, rD + .6)); pil = pillow(W.lum, sf > -.5, 5, 6, .12, 2)
        up = np.where(Y < 750, np.clip(sf / 1.8, 0, 1) * .86 + .14 * pil, dome(np.maximum(sf, 0) / 5) * .62 + .38 * pil); up = up / np.maximum((up * (sf > 0)).max(1, keepdims=True), .55); H = np.where((sf > 0) & (Y < 900), np.maximum(H, jd + (top - jd) * up), H)
        kb = W.K.copy(); kb[body < 5] = np.eye(4)[SILVER]; wc, wk = walls(kb, tone, body > 1.5); flat(M, "blade" + f, f, body, H, W.x0, W.r0, wc, wk)
        # ---- guard: arms (bevel, meander band a step lower with its keys raised again), scroll clusters, the two seal blocks
        W = Win(S, getattr(S, f), 284, 718, 880, 1064, K[f]); X, Y = W.X, W.Y; q = np.maximum(sg, 0); jade = W.K[..., JADE] > .5; pil = pillow(W.lum, sg0 > -.5, 4, 7, .09, 2)
        inn = ss(q, 11.5, 14.5) * ss(ad, 56, 62) * (1 - ss(ad, 170, 178)); Ha = 12 + 7 * dome(q / 7) - inn * (4.2 - 4.2 * pil) - 1.3 * (1 - inn) * (1 - pil) * ss(q, 4, 8)
        cube = rect(X, Y, ax - 211, ax + 211, 953.5, 990.5); Ha = np.where((ad > 178) & (cube > 0), 18.6 - 1.5 * ss(sdf((jade & (ad > 180) & (cube > 2)).astype(np.float32), 8, 1), 0, 1.4), Ha)
        clus = (ad < ip(Y, [880, 930, 975, 985], [46, 70, 86, 60])) & (Y < 978); cl = blur(clus.astype(np.float32), 2); Hc = 16 + 11 * dome(q / 9) * (.45 + .55 * pil); Ha = Ha * (1 - cl) + np.maximum(Hc, Ha) * cl
        js, jb = (sdf((jade & (z > 4)).astype(np.float32), 8, 1) for z in (small, big)); cor = lambda z, j, x0, y0, y1: ss(j, -8, -3) * 0
        fretS, fretB = ((W.K[..., GOLD] > .5) & (z > a) for z, a in ((small, 7), (big, 13))); fs, fb = (sdf(blur(z.astype(np.float32), 1), 8, 1) for z in (fretS, fretB))
        Hs = ip(Y, [886, 893, 957], [30, 34, 33.4]) - 3.4 * (1 - ss(small, 0, 4.5)) - 2.6 * ss(js, 0, 1.4) + 1.2 * ss(fs, 0, 1.6); Hb = W.row(EB) - 6.4 * (1 - ss(np.minimum(51 - ad, big + 6), 0, 11)) - 2.8 * ss(jb, 0, 1.4) + 1.4 * ss(fb, 0, 1.6)
        Hg = np.where(small > 0, np.maximum(Hs, Ha), Ha); Hg = np.where(big > 0, np.maximum(Hb, Ha), Hg); wc, wk = walls(W.K, tone, sg > 1.5); flat(M, "guard" + f, f, sg, Hg, W.x0, W.r0, wc, wk)
        # ---- pommel block: chamfered box, its jade a little sunk, corner frets raised
        W = Win(S, getattr(S, f), 438, 564, 1334, 1446, K[f]); X, Y = W.X, W.Y; pw = ip(Y, [1338, 1348, 1431, 1442], [47, 55.6, 55.6, 45.5]); a_ = np.abs(X - ax); q = np.minimum(pw - a_, np.minimum(Y - 1338.5, 1441.5 - Y)); j2 = sdf((W.K[..., JADE] > .5).astype(np.float32), 8, 1); fr = sdf(blur(((W.K[..., GOLD] > .5) & (q > 10.5)).astype(np.float32), 1), 8, 1)
        Hp = ip(Y, [1338, 1349, 1430, 1442], [25.5, 33, 33, 25]) - 7.5 * (1 - np.clip((pw - a_) / 8, 0, 1)) - 2.2 * ss(j2, 0, 1.4) + 1.6 * ss(fr, 0, 1.6); wc, wk = walls(W.K, tone, q > 1.5); flat(M, "pommel" + f, f, q.astype(np.float32), Hp, W.x0, W.r0, wc, wk, walls=False)
    # ---- faces seen from the side: pommel panel, cube ends of the guard
    W = Win(S, S.S, 446, 556, 1334, 1446, K["S"]); ay = np.abs(W.X - S.sx); pd = ip(W.Y, [1338, 1349, 1430, 1442], [18, 25.5, 25.5, 17.5]); q = np.minimum(pd - ay, np.minimum(W.Y - 1338.5, 1441.5 - W.Y)); j2 = sdf((W.K[..., JADE] > .5).astype(np.float32), 8, 1); wc, wk = walls(W.K, tone, q > 1.5)
    Hp = ip(W.Y, [1338, 1348, 1431, 1442], [47, 55.6, 55.6, 45.5]) - 2.0 * ss(j2, 0, 1.4) * (q > 3)
    C = Win(S, S.S, 470, 532, 946, 998, K["S"]); q2 = rect(C.X, C.Y, S.sx - 18.5, S.sx + 18.5, 954.5, 990); j3 = sdf(((C.K[..., JADE] > .5) & (q2 > 2)).astype(np.float32), 8, 1); wc2, wk2 = walls(C.K, tone, q2 > 1.5); He = 209.6 - 1.2 * (1 - ss(q2, 0, 2.5)) - 1.4 * ss(j3, 0, 1.4)
    for v in "RL": flat(M, "pommel" + v, v, q.astype(np.float32), Hp, W.x0, W.r0, wc, wk, walls=False); flat(M, "end" + v, v, q2, He, C.x0, C.r0, wc2, wk2, foot=207.0)
    # ---- rings, grip and lotus: turned. Half widths from the front sheet, half depths from the side sheet
    hx = fill((R - L) / 2); bead = lambda v: np.where(yy > 1473, ip(r_, [1474, 1477, 1480, 1483, 1486.5, 1489.5, 1492, 1495, 1498, 1501, 1503.6], [17, 12.4, 10.2, 11.4, 12.4, 12.4, 11.2, 8, 5.2, 2.4, .3]), v); hx = bead(hx); Es = bead(Es); pics = {k: getattr(S, k).mean(2) for k in "FBSL"}
    def lathe(name, a, b, relief=None, caps=(False, False), cls=None, T=144, wide=(43, 51), A=None, B=None, step=1.0):
        rr = np.arange(a, b + .01, step); at = lambda v: np.interp(rr, r_, v); t = Turn(S, rr, ax, at(hx if A is None else A), at(Es if B is None else B), T, wide=wide)
        if relief: t.d = relief(t, t.pic(pics))
        if cls is None: w = np.eye(4)[GOLD]; t.add(M, name, caps, tone[GOLD], w)
        else: c = t.pic(K); c = c / np.maximum(c.sum(2, keepdims=True), 1e-6); t.add(M, name, caps, c @ tone, c)
        return t
    Es = np.where((yy > 1050) & (yy < 1061), Es[1063], np.where((yy > 1337) & (yy < 1345), Es[1335], Es)); hx = np.where((yy > 1050) & (yy < 1061), hx[1063], np.where((yy > 1337) & (yy < 1345), hx[1335], hx))
    band = lambda t, l: ss(t.r, 1072, 1075) * (1 - ss(t.r, 1086, 1089)) * (1.6 * ring_pillow(l, 3, 5, .06, 1) - 1.6)
    lathe("neck", 1056.5, 1099, lambda t, l: band(t, l)); band2 = lambda t, l: ss(t.r, 1312, 1315) * (1 - ss(t.r, 1326, 1329)) * (1.6 * ring_pillow(l, 3, 5, .06, 1) - 1.6); lathe("neck2", 1301, 1341, band2)
    # the grip: green-black lacquer swelling between two gold cords, one real two-start helix
    gG = {k: K[k][..., GOLD].copy() for k in "FBSL"}; a0, b0 = 31.9, 22.9; per = 37.9; wd = Wound(S, gG, ax, a0 + 1.2, b0 + 1.5, per, 2, 1112, 1112 + round(per * 4)); T = 192; rr = np.arange(1097.0, 1303.6, 1.0); t = Turn(S, rr, ax, a0, b0, T, wide=(40, 50)); d = wd.off(rr, t.TH) * .93; cw = 4.3
    u = np.arange(T) * 2 * np.pi / T; along = t.r * .39 + t.TH[None] * 29; cord = np.where(np.abs(d) < cw, 3.4 * np.sqrt(np.clip(1 - (d / cw) ** 2, 0, 1)) + .28 * np.sin(2 * np.pi * (along + d * .9) / 5.2) * (np.abs(d) < cw - .8), 0); t.d = np.maximum(cord, 1.5 * np.clip(1 - ((np.abs(d) - per * .465) / (per * .465)) ** 2, 0, 1)); wd.resheet((dict(S=S.S, L=S.L), K), 1099, 1303)
    ck = np.zeros((*d.shape, 4)); g_ = 1 - ss(np.abs(d), cw - .5, cw + .5); ck[..., GOLD], ck[..., LACQUER] = g_, 1 - g_; t.add(M, "grip", wc=ck @ tone, wk=ck)
    lathe("lotus", 1440, 1503.4, lambda t, l: (2.6 * ring_pillow(l, 5, 6, .07, 2) - 2.2) * ss(t.r, 1444, 1449) * (1 - ss(t.r, 1470, 1476)), caps=(False, True))
    M.finish(K, trust=("blade", "guard"), own=(("blade", GOLD),)); return M, cov, K

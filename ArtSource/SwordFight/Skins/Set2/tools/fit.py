# Sword skins Set2, step 3: the whole sword put together - the new blade, clean turned rings, pearls and stones measured
# off the sheets, and the registered Tripo ornaments split to about one sheet pixel per edge.
#   python tools/fit.py <Piece>      work/stage1.npz + warp.npz + blade.npz -> work/fit.npz
import sys, os, time
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from solids import *
from blades import PARTS
import pieces
CLS = ["silver", "chrome", "black", "enamel", "pearl", "sapphire", "lion", "marble", "emerald", "diamond", "white", "cobalt", "ivory", "amethyst", "crystal", "lilac", "eye", "nacre", "glaze"]

def calm(V, D, sc, cell=6.0, sig=2):
    """a displacement evened out in space, so that following the sheet leaves no dents in the carved parts"""
    p = (V - V.min(0)) * sc / cell + 6; n = np.ceil(p.max(0)).astype(int) + 8; i = p.astype(int); f = p - i; A = np.zeros((4, n.prod()))
    w8 = [(a, b, c, np.where(a, f[:, 0], 1 - f[:, 0]) * np.where(b, f[:, 1], 1 - f[:, 1]) * np.where(c, f[:, 2], 1 - f[:, 2])) for a in (0, 1) for b in (0, 1) for c in (0, 1)]; ix = lambda a, b, c: ((i[:, 0] + a) * n[1] + i[:, 1] + b) * n[2] + i[:, 2] + c
    for a, b, c, w in w8:
        j = ix(a, b, c); A[3] += np.bincount(j, w, n.prod())
        for k in range(3): A[k] += np.bincount(j, w * D[:, k], n.prod())
    A = A.reshape(4, *n)
    for ax in (1, 2, 3):
        for _ in range(3): A = (np.roll(A, 1, ax) + A + np.roll(A, -1, ax)) / 3 if sig < 2 else (np.roll(A, 1, ax) + A + np.roll(A, -1, ax) + np.roll(A, 2, ax) + np.roll(A, -2, ax)) / 5
    A = A.reshape(4, -1); o = np.zeros_like(D); q = np.zeros(len(V))
    for a, b, c, w in w8:
        j = ix(a, b, c); q += w * A[3][j]
        for k in range(3): o[:, k] += w * A[k][j]
    return o / q[:, None]

class Sword:
    """collects finished elements; every vertex carries its class and a part label (rows of the blade also their own sheet place)"""
    def __init__(s, P):
        W = lambda n: np.load(os.path.join(HERE, P, "work", n)); D = W("stage1.npz"); s.P, s.V0, s.T0, s.K0 = P, W("warp.npz")["V"].astype(np.float64), D["T"], D["K"]; g = W("warp.npz")["g"]
        nm = [str(x) for x in D["cls"]]; s.C0, s.cn = D["C"], nm; s.S = {v: Sheet(P, v) for v in VIEWS}; s.sc = s.S["front"].sc; s.E = []; s.n = 0; O = D["V"].astype(np.float64) - np.r_[g, 0]; s.V0 = O + calm(O, s.V0 - O, s.sc); s.sunk = []; s.depths()
    def point(s, z1=.022):
        """the pommel's lower end: the first pass closed it with a blunt knob, the sheets draw a point"""
        if s.P not in ("Bishop", "Queen"): return
        b = np.arange(-.006, z1 + .001, .001); lo = [e for e in s.E if e["V"][:, 2].min() < z1]; m = np.zeros(len(b))
        for e in lo: v = e["V"]; q = v[:, 2] < z1; np.maximum.at(m, np.clip(((v[q, 2] - b[0]) / .001).astype(int), 0, len(b) - 1), np.abs(v[q, 0]))
        c = b + .0005; F = s.S["front"]; t = np.array([np.diff(run(F, int(F.rb + q * F.sc), F.cx))[0] / 2 / F.sc if q > .012 else np.nan for q in c]); w = np.nanmedian(t[c > .012] / c[c > .012]); k = np.clip(np.maximum(c, .0004) * w / np.maximum(m, 1e-4), 0, 1); k = np.where(c > .016, 1 - (1 - k) * np.clip((z1 - c) / (z1 - .016), 0, 1), k); print(f"{s.P} point: slope {w:.2f}, narrowed to {k.min():.2f}")
        for e in lo: g = np.interp(e["V"][:, 2], c, k); e["V"][:, 0] *= g; e["V"][:, 1] *= g; e["V"][:, 2] = np.maximum(e["V"][:, 2], 0)
    def depths(s):
        """every row of the carved hilt brought to the depth the side sheet draws there, front and back by themselves"""
        from warp import silhouette, ink_sides, TOP
        Q = s.S["side"]; t = s.T0[~np.isin(s.K0, PARTS[s.P])]; lo, hi = silhouette(Q, s.V0, t); sl, sh = ink_sides(Q); r = np.arange(Q.h); rr = Q.rb + s.V0[:, 2] * Q.sc - .5; top = Q.rb + TOP[s.P] * Q.sc; h = np.zeros(len(s.V0), bool); h[np.unique(t)] = True
        for m, w, sg in ((lo, sl, -1), (hi, sh, 1)):
            ok = np.isfinite(m) & np.isfinite(w) & (np.abs(m) > .004) & (r < top); k = np.interp(r, r[ok], np.clip(w[ok] / m[ok], .2, 1.08)); k = gb(k[:, None], 7)[:, 0]; q = h & (s.V0[:, 1] * sg > 0); s.V0[q, 1] *= np.interp(rr[q], r, k)
    def part(s, k):
        q = np.isin(s.K0, np.atleast_1d(k)); i, t = np.unique(s.T0[q], return_inverse=True); return s.V0[i], t.reshape(-1, 3)
    def cls_of(s, k): return s.cn[np.bincount(s.C0[s.K0 == k]).argmax()].split(">")[0]
    def add(s, V, T, cls, label, flat=False, sharp=0.0, src=None, tilt=(0, 0, 1)):
        """tilt: (rows, axis x, radius) - the sheet draws this round part from a little above: its front stands that much lower than its
        sides; cls: one name or one per vertex; sharp: edges steeper than this many degrees stay hard; src: (view, columns, rows)"""
        c = np.full(len(V), CLS.index(cls)) if isinstance(cls, str) else np.asarray(cls); s.E.append(dict(V=V, T=T, C=c, K=np.full(len(V), label), flat=flat, sharp=sharp, src=src, tilt=tilt))
    def blade(s):
        B = np.load(os.path.join(HERE, s.P, "work", "blade.npz")); f = pieces.BLADE[s.P]
        for i, v in enumerate(("front", "back")):
            x, y, z, c, r = (B[a + str(i)].astype(np.float64) for a in "xyzcr"); H, W = x.shape; V = np.stack([x, y if i else -y, z], 2).reshape(-1, 3); g = np.arange(H * W).reshape(H, W); a, b, d, e = g[:-1, :-1].ravel(), g[:-1, 1:].ravel(), g[1:, 1:].ravel(), g[1:, :-1].ravel()
            T = np.concatenate([np.stack([a, b, d], 1), np.stack([a, d, e], 1)]); T = T[:, ::-1] if i else T; ar = np.linalg.norm(np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]]), axis=1); T = T[ar > 1e-13]
            c_, r_ = c.ravel(), r.ravel(); S = s.S[v]; px = sample(S.px, r_ - .5, c_ - .5); s.add(V, T, np.array([CLS.index(q) for q in f(px)]) if callable(f) else f, 900 + i, sharp=55, src=(v, c_, r_))
        # the cutting edge: a narrow strip that joins both faces
        for sd, j in ((-1, 0), (1, -1)):
            x, z, a, b = B["x0"][:, j].astype(np.float64), B["z0"][:, j].astype(np.float64), -B["y0"][:, j].astype(np.float64), B["y1"][:, j].astype(np.float64); f = np.linspace(0, 1, 6); H, W = len(x), len(f); V = np.stack([np.repeat(x[:, None], W, 1), a[:, None] * (1 - f) + b[:, None] * f, np.repeat(z[:, None], W, 1)], 2).reshape(-1, 3)
            g = np.arange(H * W).reshape(H, W); p, q, r, t = g[:-1, :-1].ravel(), g[:-1, 1:].ravel(), g[1:, 1:].ravel(), g[1:, :-1].ravel(); T = np.concatenate([np.stack([p, q, r], 1), np.stack([p, r, t], 1)]); s.add(V, T if sd > 0 else T[:, ::-1], "silver", 902 + (sd > 0))
    def lathe(s, z0, z1, parts, n=300, ratio=None, x0=0.0, side=0, tag=800, cls=None, **k):
        """rings between two heights: outline from the front and back sheets, depth from the side sheet, materials from the
        first pass's parts that stand outermost at each row"""
        F, B, Q = s.S["front"], s.S["back"], s.S["side"]; z, w = profile(F, B, z0, z1, x0, side)
        if ratio is None:
            d = [np.diff(run(Q, int(round(Q.rb + q * Q.sc)), Q.cx))[0] / 2 / Q.sc for q in z]; ratio = float(np.median(np.array(d) / w))
        V, T = turned(z, w, n, ratio, x0, sc=s.sc, **k); zz = V[:, 2]
        if cls is None:
            best, c, lab = np.full(len(z), -1.0), np.zeros(len(z), int), np.zeros(len(z), int); e = 1.2 / s.sc
            for i, p in enumerate(parts):
                v, _ = s.part(p); R = np.hypot(v[:, 0] - x0, v[:, 1] / ratio); o = np.argsort(v[:, 2]); a, b = np.searchsorted(v[o, 2], z - e), np.searchsorted(v[o, 2], z + e); R = R[o]
                m = np.array([R[i0:i1].max() if i1 > i0 else -1 for i0, i1 in zip(a, b)]); q = m > best; best[q] = m[q]; c[q] = CLS.index(s.cls_of(p)); lab[q] = i
            i = np.clip(np.searchsorted(z, zz - 1e-9), 0, len(z) - 1); C, L = c[i], lab[i]
        else: C, L = np.full(len(V), CLS.index(cls)), np.zeros(len(V), int)
        s.add(V, T, C, tag, sharp=38); s.E[-1]["K"] = tag + L; print(f"  rings {z0:.3f}..{z1:.3f}: {len(V)} vertices, depth / width {ratio:.2f}"); return ratio
    def half_depth(s, z, sg):
        """how far the side sheet reaches forward (sg -1) or back (+1) at height z"""
        Q = s.S["side"]; o = []
        for d in (-2, 0, 2): a, b = run(Q, int(round(Q.rb + z * Q.sc)) + d, Q.cx); o.append((Q.cx - a if sg < 0 else b - Q.cx) / Q.sc)
        return float(np.median(o))
    def cylinder(s, z0, z1, x0, side, cls, tag, ratio, n=220, sm=.8, k=0):
        """one turned band about a tower's own axis"""
        z, w = profile(s.S["front"], s.S["back"], z0, z1, x0, side); q = np.nonzero((w > .06) | (w <= 0))[0]; q = q[0] if len(q) else len(w); z, w = z[:q], w[:q]; V, T = turned(z, w, n, ratio, x0, sc=s.sc, caps=True, sm=sm); s.add(V, T, cls, tag, sharp=38, tilt=(k, x0, np.median(w)))
    def gem_ring(s, z0, z1, n, cls="amethyst", tag=770):
        """a ring cut from one stone: n flat sides, bevelled above and below"""
        z, w = profile(s.S["front"], s.S["back"], z0, z1); R = np.percentile(w, 90); Q = s.S["side"]; q = np.diff(run(Q, int(Q.rb + (z0 + z1) / 2 * Q.sc), Q.cx))[0] / 2 / Q.sc / R; h = z1 - z0; e = 1 / np.cos(np.pi / n) ** .5
        V, T = turned(np.array([z0, z0 + .28 * h, z1 - .28 * h, z1]), np.array([.86, 1, 1, .86]) * R * e, n, q, sc=s.sc, sm=.01, jump=1e9); V, T, _, _ = split(V, T, 1.6 / s.sc, rounds=8); s.add(V, T, cls, tag, flat=True)
    def drum(s, z, w, cls, tag, n=560, x0=0.0, ratio=1.0, k=0, sharp=38):
        """a turned body from a short list of (height, half width) in sword lengths, rows about a pixel apart"""
        z, w = np.array(z, float), np.array(w, float); L = np.r_[0, np.cumsum(np.hypot(np.diff(z), np.diff(w)))]; t = np.unique(np.r_[np.arange(0, L[-1], 1.2 / s.sc), L]); V, T = turned(np.interp(t, L, z), np.interp(t, L, w), n, ratio, x0, sc=s.sc, sm=.01, jump=1e9); s.add(V, T, cls, tag, sharp=sharp, tilt=(k, x0, w.max()))
    def crown(s, x0, z0, zn, z1, R, Ri, n, half, cls="silver", tag=760, k=0, r=1.6):
        """a battlement ring: n merlons `half` degrees to each side of their middle, one of them in front; notches down to zn; edges rounded by r pixels"""
        r = r / s.sc; per = 2 * np.pi / n; h = np.radians(half); e = r / R; m = max(int(R * per * s.sc / 1.3), 24); a = []; top = []
        for i in range(n):
            c = i * per; q = np.array([-h - e * .2, -h + e * .3, -h + e, -h + 2 * e]); u = np.array([0, .75, .95, 1.0]); a += list(c + q) + list(np.linspace(c - h + 3 * e, c + h - 3 * e, 14)) + list(c - q[::-1]) + list(np.linspace(c + h + 2 * e, c + per - h - 2 * e, 14)); top += list(u) + [1.0] * 14 + list(u[::-1]) + [0.0] * 14
        a, top = np.array(a), zn + (z1 - zn) * np.array(top); P = []                                                   # rings: outer wall, rounded rim, top, inner wall
        for f in np.linspace(0, 1, int((z1 - z0) * s.sc / 1.5)): P.append((np.full(len(a), R), z0 + (top - r - z0) * f))
        for f in (.35, .7, 1.0): P.append((np.full(len(a), R - r * (1 - np.cos(f * np.pi / 2))), top - r * (1 - np.sin(f * np.pi / 2))))
        for f in np.linspace(.12, 1, 8): P.append((np.full(len(a), R - r - (R - Ri - 2 * r) * f), top))
        for f in np.linspace(0, 1, 10): P.append((np.full(len(a), Ri), top - r - (top - r - z0) * f))
        P.append((np.full(len(a), R), np.full(len(a), float(z0))))                                                          # closed below
        H, W = len(P), len(a); V = np.concatenate([np.stack([x0 + q * np.sin(a), -q * np.cos(a), z], 1) for q, z in P]); i, j = (g.ravel() for g in np.meshgrid(np.arange(H - 1), np.arange(W), indexing="ij")); A, B, C, D = i * W + j, i * W + (j + 1) % W, (i + 1) * W + (j + 1) % W, (i + 1) * W + j
        s.add(V, np.concatenate([np.stack([A, B, C], 1), np.stack([A, C, D], 1)]), cls, tag, sharp=38, tilt=(k, x0, R))
    def box(s, x0, x1, y, z, cls, tag, step=1.4):
        """a slab in front of and behind the middle: x0..x1, half depth y, z = (bottom at each x as a function, top)"""
        n, m = int((x1 - x0) * s.sc / step), int((z[1] - .30) * s.sc / step); x = np.linspace(x0, x1, n); f = np.linspace(0, 1, int((z[1] - z[0](x).min()) * s.sc / step)); X, Z = np.repeat(x[None], len(f), 0), z[0](x)[None] + (z[1] - z[0](x)[None]) * f[:, None]; H, W = X.shape; g = np.arange(H * W).reshape(H, W)
        T = np.concatenate([np.stack([g[:-1, :-1].ravel(), g[:-1, 1:].ravel(), g[1:, 1:].ravel()], 1), np.stack([g[:-1, :-1].ravel(), g[1:, 1:].ravel(), g[1:, :-1].ravel()], 1)])
        for sg in (-1, 1): s.add(np.stack([X, np.full(X.shape, sg * y), Z], 2).reshape(-1, 3), T if sg < 0 else T[:, ::-1], cls, tag + (sg > 0))
        for q, e in ((g[0], 1), (g[-1], -1)):                                    # bottom and top
            a = np.stack([X.ravel()[q], np.full(W, -y), Z.ravel()[q]], 1); b = a * [1, -1, 1]; k = int(2 * y * s.sc / 2); R = np.concatenate([a + (b - a) * t for t in np.linspace(0, 1, k)]); h = np.arange(k * W).reshape(k, W); t = np.concatenate([np.stack([h[:-1, :-1].ravel(), h[1:, 1:].ravel(), h[:-1, 1:].ravel()], 1), np.stack([h[:-1, :-1].ravel(), h[1:, :-1].ravel(), h[1:, 1:].ravel()], 1)]); s.add(R, t if e > 0 else t[:, ::-1], cls, tag + 2 + (e < 0))
    def body(s, z0, z1, inset, cls="silver", tag=860, depth=None):
        """a plain body behind carved leaves: `inset` pixels inside the front and side outlines"""
        z, w = profile(s.S["front"], s.S["back"], z0, z1); y = np.array([(s.half_depth(q, -1) + s.half_depth(q, 1)) / 2 for q in z]); i = (depth if depth is not None else inset) / s.sc; w = np.maximum(gb(w[:, None], 3)[:, 0] - inset / s.sc, .004); y = np.maximum(gb(y[:, None], 3)[:, 0] - i, .004); V, T = turned(z, w, 220, y / w, sc=s.sc, caps=True, sm=2); s.add(V, T, cls, tag)
    def edge_pearls(s, L, tag=780):
        """pearls the side sheet draws on the outer edge of both wings: (y, z, radius in pixels); half sunk, on the front sheet's outline"""
        F, Q = s.S["front"], s.S["side"]
        for i, (y, z, r) in enumerate(L):
            c, q, rr = circle(Q, Q.cx + y * Q.sc, Q.rb + z * Q.sc, r); zz = (q - Q.rb) / Q.sc; v = s.V0; v = v[(np.abs(v[:, 1] - (c - Q.cx) / Q.sc) < 6 / Q.sc) & (np.abs(v[:, 2] - zz) < 5 / Q.sc)]
            for sg, x in ((-1, v[:, 0].min()), (1, v[:, 0].max())): V, T = ball((x - sg * (.55 * rr - 3.0) / F.sc, (c - Q.cx) / Q.sc, zz), rr / Q.sc, 40, (.55, 1, 1)); s.add(V, T, "pearl", tag + 2 * i + (sg > 0))
    def core(s, z0, z1, w, ratio=1.0, cls="silver", tag=850):
        """a plain hidden post, so that nothing is see-through between parts"""
        V, T = turned(np.linspace(z0, z1, 12), np.full(12, w), 48, ratio, sc=s.sc, caps=True); s.add(V, T, cls, tag)
    def core2(s, x0, z0, z1, w, cls, tag):
        V, T = turned(np.linspace(z0, z1, 10), np.full(10, w), 60, 1.0, x0, sc=s.sc, caps=True); s.add(V, T, cls, tag)
    def balls(s, L, tag=700, both=True, cls="pearl"):
        """pearls: (x, z, radius in sheet pixels, first-pass part that tells the depth)"""
        for i, (x, z, r, p) in enumerate(L):
            if isinstance(p, str): yc = -1.0                                    # "side": it touches the side sheet's outline
            else: v, _ = s.part(p); yc = (v[:, 1].min() + v[:, 1].max()) / 2
            for sg, vn in ((-1, "front"), (1, "back")) if both else ((np.sign(yc), "front" if yc < 0 else "back"),):
                S = s.S[vn]; c, q, rr = circle(S, S.cx - sg * x * S.sc, S.rb + z * S.sc, r); yy = abs(yc) if yc != -1 else s.half_depth(z, sg) - rr / S.sc; ctr = ((c - S.cx) / S.sc * -sg, sg * yy, (q - S.rb) / S.sc); V, T = ball(ctr, rr / S.sc); s.add(V, T, cls, tag + 2 * i + (sg > 0))
                V, T = ball(ctr, (rr + 4) / S.sc, 28, (1, .25, 1)); s.add(V, T, "silver", tag + 50 + 2 * i + (sg > 0))              # the cup it sits in
                if sg < 0: print(f"  pearl {i}: drawn at x {(c - S.cx) / S.sc:.4f} z {(q - S.rb) / S.sc:.4f} radius {rr:.1f} px, depth {yy:.4f}")
    def stones(s, L, tag=600):
        """cut stones: mask test on the sheet around (x, z), first-pass parts front / back for the depth"""
        for i, d in enumerate(L):
            for sg, vn, p in ((-1, "front", d["parts"][0]), (1, "back", d["parts"][1])):
                def lean(V):
                    if "lean" in d: z0, z1, k = d["lean"]; V[:, 1] -= sg * k * np.clip((z1 - V[:, 2]) / (z1 - z0), 0, 1) ** 1.4
                    return V
                S = s.S[vn]; v, _ = s.part(p); r0, r1 = int(S.rb + (d["z"][0]) * S.sc), int(S.rb + d["z"][1] * S.sc); x = d.get("x", 0) * -sg; c0, c1 = int(S.cx + (x - d["w"]) * S.sc), int(S.cx + (x + d["w"]) * S.sc)
                m = np.zeros((S.h, S.w), bool); m[r0:r1, c0:c1] = d["test"](S.px[r0:r1, c0:c1]); m, _ = pick(fill(m), big=60); y, xx = np.nonzero(m); c = ((xx.min() + xx.max() + 1) / 2, (y.min() + y.max() + 1) / 2) if "c" not in d else (S.cx + x * S.sc, S.rb + d["c"] * S.sc)
                yo = sg * (s.half_depth((c[1] - S.rb) / S.sc, sg) + d.get("dy", 0) if "h" in d else np.abs(v[:, 1]).max()); yi = yo - sg * d.get("h", .010); 
                if "rim" in d: q = outline_of(m, c, 720); q = np.convolve(np.r_[q[-9:], q, q[:9]], np.ones(19) / 19, "valid"); V, T = hoop(S, q, c, d["rim"], yi - sg * .009, yi + sg * d.get("lip", 2.5) / S.sc, sg); s.add(lean(V), T, d.get("socket", "silver"), tag + 50 + 2 * i + (sg > 0)); s.sunk.append((S, sg, c, q, abs(yi), d["rim"]))
                else: V, T = stone(S, m, c, yi + sg * -.0014, yi + sg * -.0008, "brilliant", sg, grow_=5); V, T, _, _ = split(V, T, 1.6 / S.sc); s.add(lean(V), T, d.get("socket", "silver"), tag + 50 + 2 * i + (sg > 0))
                V, T = stone(S, m, c, yi, yo, d.get("cut", "brilliant"), sg, grow_=d.get("grow", .6))
                V, T, _, _ = split(V, T, 1.3 / S.sc); s.add(lean(V), T, d["cls"], tag + 2 * i + (sg > 0), flat=True)
                if sg < 0: print(f"  stone {i}: {np.ptp(xx) + 1} x {np.ptp(y) + 1} px at z {(c[1] - S.rb) / S.sc:.4f}, y {yi:.4f} .. {yo:.4f}, {len(V)} vertices")
    def tripo(s, drop, cls={}, L=1.9, cut={}):
        for k in np.unique(s.K0):
            if k in drop or k in PARTS[s.P]: continue
            q = s.K0 == k; i, t = np.unique(s.T0[q], return_inverse=True); V, T = s.V0[i], t.reshape(-1, 3); keep = cut[k](V[T].mean(1)) if k in cut else np.ones(len(T), bool); T = T[keep]; names = [CLS.index(n.split(">")[0]) if n.split(">")[0] in CLS else 0 for n in s.cn]; V, T, _, src = split(V, T, L / s.sc); c = np.zeros(len(V), int); tc = np.array(names)[s.C0[q][keep]][src]
            for j in range(3): c[T[:, j]] = tc
            for S, sg, ctr, R, dep, w in s.sunk:                  # the first pass's own setting goes under the new band and stone
                q = V[:, 1] * sg > dep - .006; cc, rr = S.cx - sg * V[:, 0] * S.sc - ctr[0], S.rb + V[:, 2] * S.sc - ctr[1]; d = np.hypot(cc, rr); lim = np.interp(np.arctan2(rr, cc) % (2 * np.pi), np.arange(len(R) + 1) * 2 * np.pi / len(R), np.r_[R, R[0]]) + w - 1.5; q &= d < lim; V[q, 1] = sg * np.minimum(np.abs(V[q, 1]), dep - .0012)
            if k in cls: f = cls[k]; c = np.full(len(V), CLS.index(f)) if isinstance(f, str) else np.array([CLS.index(a) for a in f(V)])
            s.add(V, T, c, int(k))
    def save(s):
        n = np.cumsum([0] + [len(e["V"]) for e in s.E]); cat = lambda f: np.concatenate([f(i, e) for i, e in enumerate(s.E)]); m = lambda e, x: np.full(len(e["T"]), x)
        tilt = np.concatenate([np.tile(np.array(e["tilt"], np.float32), (len(e["V"]), 1)) for e in s.E]); src = np.full((n[-1], 2), np.nan, np.float32); vw = np.zeros(n[-1], np.int8)
        for i, e in enumerate(s.E):
            if e["src"]: vw[n[i]:n[i + 1]] = 1 + (e["src"][0] == "back"); src[n[i]:n[i + 1]] = np.stack(e["src"][1:], 1)
        np.savez(os.path.join(HERE, s.P, "work", "fit.npz"), V=cat(lambda i, e: e["V"]).astype(np.float32), T=cat(lambda i, e: e["T"] + n[i]).astype(np.int32), C=cat(lambda i, e: e["C"]).astype(np.int8), K=cat(lambda i, e: e["K"]).astype(np.int32), E=cat(lambda i, e: m(e, i)).astype(np.int16),
                 flat=np.array([e["flat"] for e in s.E]), sharp=np.array([e["sharp"] for e in s.E]), src=src, vw=vw, tilt=tilt); print(f"{s.P}: {len(s.E)} elements, {n[-1]} vertices, {sum(len(e['T']) for e in s.E)} triangles")
if __name__ == "__main__":
    for P in sys.argv[1:]: t = time.time(); s = Sword(P); s.blade(); getattr(pieces, P.lower())(s); s.point(); s.save(); print(f"{P} fit {time.time() - t:.0f}s")

# Sword skins Set1: meshes cut from the sheets. Everything here is in sheet pixels: x = column of the front sheet, y = depth
# (front negative, 0 = the blade's middle plane), r = row (0 = top). Two kinds of surface:
#   flat()  a height picture seen from the front / back / right / left (blade, guard plates, blocks, horse head)
#   Turn    rows of rings round an upright axis (grip, collars, round towers), relief along the ring's normal
# Colour of a point: the atlas (panels F, B, S = the three sheets) at uv1; on faces that turn away from that sheet the side
# sheet (S for the right face, L for the left) at uv2 (weight 'side', only where the side view really shows that place in the same material), else the plain wall
# colour wc (always where 'plain' is 1: what another part hides in the sheet). Materials are classes (gold, jade ..): stacks (h, w, K) of 0..1 per sheet, and a table metal / rough / spec.
import numpy as np
from field import *

class Model:
    def __init__(s, S, panels, mats):
        """panels: {"F": (col0, col1), "B": .., "S": ..}: the columns of each sheet the atlas keeps; mats: K x (metal, rough, spec)"""
        s.S = S; s.parts = []; s.off = {}; panels = dict(panels, L=panels["S"]); s.mats = np.asarray(mats, np.float32); x = 0
        for k, (a, b) in panels.items(): s.off[k] = (x, a, b); x += b - a
        s.W, s.H = x, S.h
    def uv(s, k, x, r): o, a, b = s.off[k]; return np.stack([(np.clip(x, a + 1, b - 1) - a + o) / s.W, 1 - np.asarray(r) / s.H], -1)
    def atlas(s, pics): return np.concatenate([pics[k][:, a:b] for k, (o, a, b) in s.off.items()], 1)
    def add(s, name, V, Q, uv1, uv2=None, t=None, flat=1.0, axis=(0.0, 1.0), wc=None, wk=None, wall=None, plain=None, **kw):
        n = len(V); f = lambda v, d=0.0: np.broadcast_to(np.asarray(d if v is None else v, np.float32), n).copy(); K = len(s.mats)
        s.parts.append(dict(name=name, V=V.astype(np.float64), Q=Q.astype(np.int32), uv1=uv1.astype(np.float32), uv2=(uv1 if uv2 is None else uv2).astype(np.float32), t=f(t), flat=f(flat), ax=f(axis[0]), ay=f(axis[1]),
                            wc=np.broadcast_to(np.asarray([.5, .5, .5] if wc is None else wc, np.float32), (n, 3)).copy(), wk=np.broadcast_to(np.asarray(np.eye(K)[0] if wk is None else wk, np.float32), (n, K)).copy(), side=f(None), wall=f(wall), plain=f(plain), **kw)); return s.parts[-1]
    def finish(s, cls, side_on=True, trust=(), own=(), hid=None):
        """after the last part: walls the side view shows take the side sheet's colours where the material agrees (parts whose
        depths follow that sheet row by row, named in trust, take them everywhere, except on the materials own = (part, class));
        hid {part: row}: below that row another part hides it in the side sheet, so its walls repeat what is drawn above, mirrored"""
        S = s.S; seen(s)
        for p in s.parts:
            p["wm"], p["wr"], p["ws"] = (p["wk"] @ s.mats).T; p["N"] = normals(p["V"], p["Q"])
            if p["flat"][0] < .5 or p["view"] in "RL" or not side_on: continue
            v = p["V"].copy(); see = p["seen"]; r0 = next((r for n, r in (hid or {}).items() if p["name"].startswith(n)), None)
            if r0 is not None: low = v[:, 2] > r0; see = np.where(low, 1, see); v[:, 2] = np.where(low, 2 * r0 - v[:, 2], v[:, 2])
            rt = (v[:, 0] > S.axis)[:, None]; u = S.sx + v[:, 1]; c = np.where(rt, samp(cls["S"], u, v[:, 2]), samp(cls["L"], u, v[:, 2])); m = 1 - .5 * np.abs(c - p["wk"]).sum(1) * np.maximum(float(not p["name"].startswith(tuple(trust) or ("-",))), sum([p["wk"][:, j] for n, j in own if p["name"].startswith(n)], np.zeros(len(v))))
            p["uv2"] = np.where(rt, s.uv("S", u, v[:, 2]), s.uv("L", u, v[:, 2])).astype(np.float32); p["side"] = (see * ss(np.abs(p["N"][:, 0]), .25, .6) * ss(m, .55, .9)).astype(np.float32)
            if r0 is not None: p["plain"] = p["plain"] * (1 - p["side"] * p["wall"])
    def quads(s): return sum(len(p["Q"]) for p in s.parts)

def grid(sd, keep=None, lim=.35):
    """which cells of a pixel grid to use for a picture with signed distance sd, and its points moved onto the outline"""
    h, w = sd.shape; g = blur(sd, 1); gy, gx = np.gradient(g); gn = np.maximum(np.hypot(gx, gy), .4); c4 = [sd[:-1, :-1], sd[1:, :-1], sd[:-1, 1:], sd[1:, 1:]]
    cell = (np.maximum.reduce(c4) > lim) & (np.minimum.reduce(c4) > -2.4)
    if keep is not None: cell &= (keep[:-1, :-1] & keep[1:, :-1] & keep[:-1, 1:] & keep[1:, 1:])
    out = sd < lim; k = np.clip(sd / gn ** 2, -2.8, 2.2); Y, X = np.mgrid[0:h, 0:w]; X = X + .5; Y = Y + .5
    X, Y = np.where(out, X - k * gx, X), np.where(out, Y - k * gy, Y); r, c = np.nonzero(cell); use = np.zeros((h, w), bool)
    for a, b in ((0, 0), (0, 1), (1, 0), (1, 1)): use[r + a, c + b] = True
    ix = -np.ones((h, w), int); ix[use] = np.arange(use.sum()); return use, X, Y, np.stack([ix[r, c], ix[r, c + 1], ix[r + 1, c + 1], ix[r + 1, c]], 1), (gx, gy, gn)

FLIP = np.array([1, 1, -1])                                                     # (x, y, row) -> (x, y, up)
VIEW = {"F": lambda u, h, r, S: (u, -h, r), "B": lambda u, h, r, S: (u, h, r), "R": lambda u, h, r, S: (S.axis + h, u - S.sx, r), "L": lambda u, h, r, S: (S.axis - h, u - S.sx, r)}
LOOK = {"F": (0, -1, 0), "B": (0, 1, 0), "R": (1, 0, 0), "L": (-1, 0, 0)}
def flat(M, name, view, sd, H, x0, r0, wc=None, wk=None, foot=0.0, keep=None, panel=None, walls=True, uvx=None, uvr=None, sm=1, plain=None):
    """a height picture (H = distance from the middle plane, or from the axis for the views R and L) inside the outline sd > 0,
    whose pixel (0, 0) is column x0, row r0; its walls drop to depth foot. uvx, uvr: read the sheet elsewhere (pictures)"""
    use, X, Y, Q, (gx, gy, gn) = grid(sd, keep); x_, y_ = X[use], Y[use]; h = samp(blur(H, sm) if sm else H, x_, y_); u, r = x_ + x0, y_ + r0; n = len(u); P = panel or {"F": "F", "B": "B", "R": "S", "L": "L"}[view]
    uv = np.stack([u if uvx is None else samp(uvx, x_, y_), r if uvr is None else samp(uvr, x_, y_)], 1); g = np.stack([gx[use], gy[use]], 1) / gn[use][:, None]; V = np.stack(VIEW[view](u, h, r, M.S), 1); W = np.zeros(n); at = [samp(q, x_, y_) if q is not None else None for q in (wc, wk, plain)]
    a, b_, c = (V[Q[:, i]] * FLIP for i in (0, 1, 2))
    if (np.cross(b_ - a, c - a) @ np.array(LOOK[view])).sum() < 0: Q = Q[:, ::-1]
    if walls:
        e = np.concatenate([Q[:, [i, (i + 1) % 4]] for i in range(4)]); k = np.sort(e, 1); _, inv, cnt = np.unique(k[:, 0].astype(np.int64) * n + k[:, 1], return_inverse=True, return_counts=True); e = e[cnt[inv.ravel()] == 1]
        ix, f = np.unique(e, return_inverse=True); f = f.reshape(-1, 2); b = len(ix); u, r = even(u, r, ix, f); V = np.stack(VIEW[view](u, h, r, M.S), 1); ft = foot if np.ndim(foot) == 0 else samp(foot, x_, y_)[ix]; hf = np.minimum(np.broadcast_to(ft, b), h[ix])
        steps = max(1, int(np.ceil(np.percentile(h[ix] - hf, 95) / 3))); a = [V]; q = [Q]
        for j in range(steps + 1): a.append(np.stack(VIEW[view](u[ix], h[ix] + (hf - h[ix]) * j / steps, r[ix], M.S), 1))
        for j in range(steps): p0, p1 = n + b * j, n + b * (j + 1); q.append(np.stack([f[:, 1] + p0, f[:, 0] + p0, f[:, 0] + p1, f[:, 1] + p1], 1))
        V, Q = np.vstack(a), np.vstack(q); k_ = steps + 1; uv = np.vstack([uv] + [uv[ix] + 1.6 * g[ix]] * k_); W = np.r_[W, np.ones(b * k_)]; at = [None if v is None else np.concatenate([v] + [v[ix]] * k_) for v in at]
    return M.add(name, V, Q, M.uv(P, uv[:, 0], uv[:, 1]), flat=1.0, axis=(1.0, 0.0) if view in "RL" else (0.0, 1.0), wc=at[0], wk=at[1], wall=W, plain=at[2], view=view)

def even(u, r, ix, f, n=6):
    """the outline's points (ix, edges f) freed of pixel jitter: Taubin smoothing, which keeps size and corners"""
    P0 = np.stack([u[ix], r[ix]], 1); P = P0.copy(); c = np.bincount(f.ravel(), minlength=len(ix)); two = (c == 2)[:, None]
    for i in range(2 * n):
        s = np.zeros_like(P)
        for k in (0, 1): np.add.at(s, f[:, k], P[f[:, 1 - k]])
        P = P + two * (.5 if i % 2 == 0 else -.53) * (s / np.maximum(c, 1)[:, None] - P)
    P = P0 + np.clip(P - P0, -.6, .6); u, r = u.copy(), r.copy(); u[ix], r[ix] = P.T; return u, r

class Turn:
    """rings round the axis (cx, y cy, 0 = the sword's): rows r (N), half width A and half depth B (N or N x T), T angles from the front (0) past
    the right (90). The front and back sheets colour the faces that look at them, the side pictures S and L the rest (blend
    between the angles wide off the front)"""
    def __init__(s, S, r, cx, A, B, T=144, wide=(43, 51), left=True, right=True, cy=0.0):
        N = len(r); w = lambda a: np.broadcast_to(np.asarray(a, float).reshape(-1, 1) if np.ndim(a) < 2 else a, (N, T)).copy()
        s.S, s.N, s.T, s.TH = S, N, T, np.arange(T) * 2 * np.pi / T; s.r, s.cx, s.A, s.B, s.cy = w(r), w(cx), w(A), w(B), w(cy); th = (s.TH + np.pi) % (2 * np.pi) - np.pi; s.th = th; s.sn, s.cs = np.sin(th)[None], np.cos(th)[None]
        s.d = np.zeros((N, T)); s.rows = dict(F=s.r.copy(), B=s.r.copy(), S=s.r.copy()); s.front = np.broadcast_to(np.abs(th)[None] <= np.pi / 2, (N, T)); s.rt = np.broadcast_to(s.sn >= 0, (N, T))
        off = np.degrees(np.arccos(np.clip(np.abs(s.cs), 0, 1))); t = np.broadcast_to(ss(off, *wide), (N, T)).copy(); s.t = np.where(s.rt, t * right, t * left)
    def place(s):
        nx, ny = s.sn / np.maximum(s.A, .5), -s.cs / np.maximum(s.B, .5); l = np.hypot(nx, ny); return s.cx + s.A * s.sn + s.d * nx / l, s.cy - s.B * s.cs + s.d * ny / l
    inset = 0.0                                     # the front / back pictures' outermost columns not used (their dark rim would be stretched round the side)
    def cols(s): X, Y = s.place(); w = np.maximum(s.A - s.inset, 1) if s.inset else 1e9; return s.cx + np.clip(X - s.cx, -w, w), s.S.sx + Y
    def pic(s, I):
        """a picture (or class stack) of the three sheets as this surface shows it: (N, T, ..)"""
        X, U = s.cols(); e = lambda q: q[..., None] if I["F"].ndim == 3 else q; f = np.where(e(s.front), samp(I["F"], X, s.rows["F"]), samp(I["B"], X, s.rows["B"])); return f * (1 - e(s.t)) + np.where(e(s.rt), samp(I["S"], U, s.rows["S"]), samp(I["L"], U, s.rows["S"])) * e(s.t)
    def add(s, M, name, caps=(False, False), wc=None, wk=None, plain=None):
        X, Y = s.place(); X_, U = s.cols(); V = np.stack([X, Y, s.r], -1).reshape(-1, 3); uv1 = np.where(s.front[..., None], M.uv("F", X_, s.rows["F"]), M.uv("B", X_, s.rows["B"])).reshape(-1, 2); uv2 = np.where(s.rt[..., None], M.uv("S", U, s.rows["S"]), M.uv("L", U, s.rows["S"])).reshape(-1, 2); t = s.t.ravel(); T = s.T
        i, j = np.meshgrid(np.arange(s.N - 1), np.arange(T), indexing='ij'); i, j = i.ravel(), j.ravel(); a, b = i * T + j, i * T + (j + 1) % T; Q = [np.stack([a, b, b + T, a + T], 1)]; n = len(V); more = []
        for k, (on, row) in enumerate(zip(caps, (0, s.N - 1))):
            if not on: continue
            c = np.stack([s.cx[row], s.cy[row], s.r[row]], 1); more.append((c, row)); a = np.arange(T); b = (a + 1) % T; q = np.stack([n + a, n + b, row * T + b, row * T + a], 1); Q.append(q if k == 0 else q[:, ::-1]); n += T
        for c, row in more: V = np.vstack([V, c]); uv1, uv2, t = np.vstack([uv1, uv1[row * T:row * T + T]]), np.vstack([uv2, uv2[row * T:row * T + T]]), np.r_[t, t[row * T:row * T + T]]
        Q = np.vstack(Q); k = (s.N - 1) * T; p, q, w = (V[Q[:k, m]] * FLIP for m in (0, 1, 2)); m = V[Q[:k]].mean(1) * FLIP; o = m - np.stack([np.repeat(s.cx[:-1, :1], T, 0).ravel(), np.repeat(s.cy[:-1, :1], T, 0).ravel(), m[:, 2]], 1)
        if (np.cross(q - p, w - p) * o).sum() < 0: Q = Q[:, ::-1]
        e = lambda a: None if a is None else (a if a.ndim == 1 else np.vstack([a.reshape(-1, a.shape[-1])] + [a[row] for c, row in more])); pl = None if plain is None else np.r_[plain.ravel(), np.zeros(len(V) - plain.size)]; p = M.add(name, V, Q, uv1, uv2, t=t, flat=0.0, wc=e(wc), wk=e(wk), plain=pl, view="T")
        fr = np.r_[s.front.ravel(), np.ones(len(V) - s.front.size, bool)]; k = np.nonzero(fr[Q].any(1) & ~fr[Q].all(1) & (Q < s.front.size).all(1))[0]; v = np.unique(Q[k][~fr[Q[k]]])      # quads across the front / back seam: their back points doubled with the front picture's place
        if len(v): new = -np.ones(len(V), int); new[v] = len(V) + np.arange(len(v)); q = p["Q"][k]; p["Q"][k] = np.where(new[q] >= 0, new[q], q); d = np.array(p["uv1"][v]); d[:] = M.uv("F", X_.ravel()[v], s.rows["F"].ravel()[v]); [p.__setitem__(n, np.concatenate([a, a[v]])) for n, a in list(p.items()) if isinstance(a, np.ndarray) and n != "Q" and len(a) == len(V)]; p["uv1"][len(V):] = d
        return p

def lens(M, name, sd, H, x0, r0, y0, panel="F", wc=None, wk=None):
    """a height picture on both sides of the plane y = y0 (icicles, feathers): the same sheet colours both"""
    n = len(M.parts); a = flat(M, name + "a", "F", sd, H, x0, r0, wc, wk, panel=panel); b = flat(M, name + "b", "B", sd, H, x0, r0, wc, wk, panel=panel)
    for p in (a, b): p["V"][:, 1] += y0
    return a, b
def crystal(M, name, base, tip, rad, wc, wk, n=6, prof=((0, .35), (.2, .78), (.62, 1.0), (1, 0)), squash=1.0, turn=np.pi / 6, panel=None, dip=0.0, skew=0.0):
    """a cut crystal from base to tip, points (x, depth y, row); rad: half width in the picture; dip: how far the
    shoulders' front and back corners lie nearer the base, skew: the same for the corner on the right. Every face keeps its own corners"""
    b, t = np.array(base, float), np.array(tip, float); u = (t - b) / np.linalg.norm(t - b); e2 = np.array([0, 1.0, 0]) - u * u[1]; e2 /= np.linalg.norm(e2); e1 = np.cross(e2, u); e1 = e1 if e1[0] >= 0 else -e1; a = np.arange(n) * 2 * np.pi / n + turn; g = np.cos(a) / np.abs(np.cos(a)).max(); lo = (dip * np.clip(np.abs(np.sin(a)) * 2 - 1, 0, 1) + skew * g)[:, None] * u; ring = lambda k, c: b + (t - b) * k - lo * min(c, 1) * (0 < k < 1) + rad * c * (g[:, None] * e1 + squash * np.sin(a)[:, None] * e2); R = [ring(k, c) for k, c in prof]; V = []
    for p, q in zip(R[:-1], R[1:]):
        for i in range(n): j = (i + 1) % n; V += [p[i], p[j], q[j], q[i]]
    V.extend(np.repeat([b], 0, 0)); V = np.array(V); Q = np.arange(len(V)).reshape(-1, 4); w = V * FLIP; f = np.cross(w[Q[:, 2]] - w[Q[:, 0]], w[Q[:, 3]] - w[Q[:, 1]]); c = w[Q].mean(1) - (b * FLIP + ((w[Q].mean(1) - b * FLIP) @ (u * FLIP))[:, None] * (u * FLIP)); bad = (f * c).sum(1) < 0; Q[bad] = Q[bad][:, ::-1]; f[bad] *= -1
    fr = np.repeat(f[:, 1] < 0, 4) if panel is None else np.full(len(V), panel == "F"); uv = np.where(fr[:, None], M.uv("F", V[:, 0], V[:, 2]), M.uv("B", V[:, 0], V[:, 2])); return M.add(name, V, Q, uv, wc=wc, wk=wk, view="C")

def shadow(parts, view, x0, r0, h, w, S):
    """where parts cover a window of a sheet (0..1), seen from the front / back or from the side"""
    o = np.zeros((h, w), bool)
    for p in parts:
        v = p["V"]; u = v[:, 0] if view in "FB" else S.sx + v[:, 1]; q = np.stack([u - x0, v[:, 2] - r0], 1)[p["Q"]]
        for a in q: o |= poly(h, w, a)
    return o.astype(np.float32)

def seen(M, tol=1.8):
    """marks the points that the side view really shows (nothing further out hides them)"""
    S = M.S; W = 260; pts = []
    for p in M.parts: q = p["Q"]; v = p["V"]; pts += [v, v[q].mean(1), (v[q[:, 0]] + v[q[:, 1]]) / 2, (v[q[:, 1]] + v[q[:, 2]]) / 2]
    key = lambda v: np.clip(v[:, 2].astype(int), 0, S.h - 1) * W + np.clip(v[:, 1] + W / 2, 0, W - 1).astype(int); P = np.vstack(pts); i = key(P); hi, lo = np.full(S.h * W, -1e9), np.full(S.h * W, 1e9); np.maximum.at(hi, i, P[:, 0]); np.minimum.at(lo, i, P[:, 0])
    for p in M.parts: v = p["V"]; k = key(v); p["seen"] = np.where(v[:, 0] > S.axis, v[:, 0] > hi[k] - tol, v[:, 0] < lo[k] + tol)

def normals(V, Q):
    """smooth normals in (x, y, up)"""
    v = V * FLIP; n = np.cross(v[Q[:, 2]] - v[Q[:, 0]], v[Q[:, 3]] - v[Q[:, 1]]); o = np.stack([sum(np.bincount(Q[:, i], n[:, k], len(v)) for i in range(4)) for k in range(3)], 1)
    return o / np.maximum(np.linalg.norm(o, axis=1, keepdims=True), 1e-12)

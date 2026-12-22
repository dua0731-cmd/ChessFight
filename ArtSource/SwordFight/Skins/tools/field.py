# Sword skins Set1: small numpy picture tools (blurs, distances, outlines). Pictures are float32, row 0 = top.
import numpy as np

def blur(a, n=1):
    """n passes of a 1 2 1 kernel on both axes"""
    a = a.astype(np.float32)
    for _ in range(n):
        for ax in (0, 1): a = (np.roll(a, 1, ax) + 2 * a + np.roll(a, -1, ax)) / 4
    return a

def gb(a, sig):
    """gaussian-like blur of any radius (three box passes), edges held"""
    a = a.astype(np.float32); r = max(int(round(sig)), 1)
    for ax in (0, 1):
        for _ in range(3):
            n = a.shape[ax]
            c = np.cumsum(np.concatenate([np.repeat(np.take(a, [0], ax), r + 1, ax), a, np.repeat(np.take(a, [-1], ax), r, ax)], ax), ax, dtype=np.float64)
            a = ((np.take(c, np.arange(n) + 2 * r + 1, ax) - np.take(c, np.arange(n), ax)) / (2 * r + 1)).astype(np.float32)
    return a

def gauss(a, sig):
    """1D gaussian, ends continued straight"""
    n = int(3 * sig) + 1; k = np.exp(-0.5 * (np.arange(-n, n + 1) / sig) ** 2); k /= k.sum()
    return np.convolve(np.pad(np.asarray(a, float), n, mode='reflect', reflect_type='odd'), k, 'valid')

def med(a, k):
    """1D running median, half width k"""
    p = np.pad(np.asarray(a, float), k, mode='edge'); return np.median(np.lib.stride_tricks.sliding_window_view(p, 2 * k + 1), 1)

def up2(a):
    """bilinear x2, pixel centres kept"""
    for ax in (0, 1):
        n = a.shape[ax]; i = (np.arange(2 * n) + 0.5) / 2 - 0.5; i0 = np.clip(np.floor(i).astype(int), 0, n - 1); i1 = np.minimum(i0 + 1, n - 1)
        f = np.clip(i - i0, 0, 1).astype(np.float32); f = f.reshape([-1 if k == ax else 1 for k in range(a.ndim)])
        a = np.take(a, i0, ax) * (1 - f) + np.take(a, i1, ax) * f
    return a

def down2(a): return a[:a.shape[0] // 2 * 2, :a.shape[1] // 2 * 2].reshape(a.shape[0] // 2, 2, a.shape[1] // 2, 2, *a.shape[2:]).mean((1, 3))

def edt(mask, D):
    """distance (pixels, up to D) from every True pixel to the nearest False one"""
    h, w = mask.shape; idx = np.arange(w)[None, :]; off = ~mask; D = int(D)
    a = np.maximum.accumulate(np.where(off, idx, -10**6), 1); b = np.minimum.accumulate(np.where(off, idx, 10**6)[:, ::-1], 1)[:, ::-1]
    d = np.minimum(np.minimum(idx - a, b - idx), D).astype(np.float32) ** 2; o = d.copy()
    for k in range(1, min(D, h - 1) + 1):
        np.minimum(o[k:], d[:-k] + k * k, out=o[k:]); np.minimum(o[:-k], d[k:] + k * k, out=o[:-k])
    return np.sqrt(np.minimum(o, D * D))

def signed(mask, D, sm=1):
    """signed distance to the edge of a mask (inside > 0), limited to D pixels, lightly smoothed"""
    return blur(edt(mask, D) - edt(~mask, D) + np.where(mask, -0.5, 0.5), sm)

def sdf(cov, D, sm=1):
    """signed distance (pixels of cov) of the 0.5 line of a soft coverage picture, measured on a x2 copy"""
    return down2(signed(up2(cov) > 0.5, 2 * D, sm) / 2)

def flood(seed, allow):
    """pixels of allow reached from seed (4-neighbours)"""
    lab = label(allow)[0]; hit = np.zeros(lab.max() + 1, bool); hit[lab[seed & allow]] = True; hit[0] = False
    return hit[lab]

def label(mask):
    """connected regions (4-neighbours): labels 1.. (0 = outside) and their areas"""
    h, w = mask.shape; lab = np.zeros((h, w), np.int32); par = [0]
    def find(i):
        while par[i] != i: par[i] = par[par[i]]; i = par[i]
        return i
    prev = []
    for y in range(h):
        d = np.diff(np.r_[False, mask[y], False].astype(np.int8)); a, b = np.nonzero(d == 1)[0], np.nonzero(d == -1)[0]; cur = []; k = 0
        for s, e in zip(a.tolist(), b.tolist()):
            l = 0
            while k < len(prev) and prev[k][1] <= s: k += 1
            q = k
            while q < len(prev) and prev[q][0] < e:
                r = find(prev[q][2])
                if not l: l = r
                elif r != l: par[max(l, r)] = min(l, r); l = min(l, r)
                q += 1
            if not l: l = len(par); par.append(l)
            lab[y, s:e] = l; cur.append((s, e, l))
        prev = cur
    m = np.array([find(i) for i in range(len(par))]); u, inv = np.unique(m, return_inverse=True); lab = inv.reshape(-1)[lab]
    return lab, np.bincount(lab.ravel(), minlength=len(u))

def poly(h, w, pts):
    """polygon mask; points are (x, y) in the array's own pixels"""
    Y, X = np.mgrid[0:h, 0:w]; X, Y = X + 0.5, Y + 0.5; r = np.zeros((h, w), bool); n = len(pts)
    for i in range(n):
        (x0, y0), (x1, y1) = pts[i], pts[(i + 1) % n]
        if y0 != y1: r ^= ((y0 > Y) != (y1 > Y)) & (X < (x1 - x0) * (Y - y0) / (y1 - y0) + x0)
    return r

def poly_sd(P, X, Y):
    """exact signed distance (inside > 0) of points to a closed polyline"""
    P = np.asarray(P, np.float32); A, B = P, np.roll(P, -1, 0); D = B - A; L = np.maximum((D ** 2).sum(1), 1e-9); sh = X.shape; X, Y = X.ravel(), Y.ravel(); o = np.empty(len(X), np.float32)
    n = max(4000, 4000000 // max(len(P), 1))
    for i in range(0, len(X), n):
        x, y = X[i:i + n, None].astype(np.float32), Y[i:i + n, None].astype(np.float32); dx, dy = x - A[:, 0], y - A[:, 1]
        t = np.clip((dx * D[:, 0] + dy * D[:, 1]) / L, 0, 1); d = np.sqrt(((dx - t * D[:, 0]) ** 2 + (dy - t * D[:, 1]) ** 2).min(1))
        c = ((A[:, 1] > y) != (B[:, 1] > y)) & (x < D[:, 0] * (y - A[:, 1]) / np.where(D[:, 1] == 0, 1, D[:, 1]) + A[:, 0]); o[i:i + n] = np.where(c.sum(1) % 2 == 1, d, -d)
    return o.reshape(sh)

def loops(mask, least=12):
    """every boundary loop of a mask as pixel corners (x, y), inside on one side all the way"""
    a = np.pad(mask, 1); nx = {}
    def add(ys, xs, d0, d1):
        for y, x in zip(ys.tolist(), xs.tolist()): nx.setdefault((x + d0[0], y + d0[1]), []).append((x + d1[0], y + d1[1]))
    add(*np.nonzero(a & ~np.roll(a, 1, 0)), (0, 0), (1, 0)); add(*np.nonzero(a & ~np.roll(a, -1, 1)), (1, 0), (1, 1)); add(*np.nonzero(a & ~np.roll(a, -1, 0)), (1, 1), (0, 1)); add(*np.nonzero(a & ~np.roll(a, 1, 1)), (0, 1), (0, 0)); out = []
    while nx:
        c = next(iter(nx)); q = []
        while c in nx:
            q.append(c); n = nx[c].pop()
            if not nx[c]: del nx[c]
            c = n
        if len(q) >= least: out.append(np.array(q) - 1)
    return out

def rim(cov, sm=.8, least=12):
    """the 0.5 line of a soft coverage picture: closed lines with sub-pixel points (x, y), lightly smoothed"""
    m = cov > .5; c = np.pad(cov, 1); out = []
    for P in loops(m, least):
        D = np.roll(P, -1, 0) - P; dx, dy = D.T; x, y = P.T; ix = np.where((dx == 1) | (dy == -1), x, x - 1); iy = np.where((dx == 1) | (dy == 1), y, y - 1); ox = np.where(dx != 0, ix, np.where(dy == 1, x, x - 1)); oy = np.where(dx == 1, y - 1, np.where(dx == -1, y, iy))
        i, o = c[iy + 1, ix + 1], c[oy + 1, ox + 1]; t = np.clip((i - .5) / np.maximum(i - o, 1e-3), 0, 1); p = np.stack([ix + .5 + t * (ox - ix), iy + .5 + t * (oy - iy)], 1)
        if sm: n = int(3 * sm) + 1; k = np.exp(-.5 * (np.arange(-n, n + 1) / sm) ** 2); k /= k.sum(); p = np.stack([np.convolve(np.r_[p[-n:, j], p[:, j], p[:n, j]], k, 'valid') for j in (0, 1)], 1)
        out.append(p)
    return out

def outline(cov, D, sm=.8, least=12):
    """signed distance (inside > 0, up to D) to the 0.5 line of a soft coverage picture, exact near the line: no pixel stairs"""
    cov = cov.astype(np.float32); m = cov > .5; sd = blur(edt(m, D) - edt(~m, D) + np.where(m, -.5, .5), 1); L = rim(cov, sm, least)
    if not L: return sd
    A = np.vstack(L).astype(np.float32); B = np.vstack([np.roll(p, -1, 0) for p in L]).astype(np.float32); d = B - A; q = np.maximum((d ** 2).sum(1), 1e-9); my = (A[:, 1] + B[:, 1]) / 2; ys, xs = np.nonzero(np.abs(sd) < 3.6); e = np.empty(len(ys), np.float32)
    for y0 in range(0, sd.shape[0], 12):
        i = np.nonzero((ys >= y0) & (ys < y0 + 12))[0]
        if not len(i): continue
        s = np.nonzero((my > y0 - 6) & (my < y0 + 18))[0]
        if not len(s): e[i] = np.abs(sd[ys[i], xs[i]]); continue
        for j in range(0, len(i), 4000): k = i[j:j + 4000]; ax, ay = xs[k, None] + .5 - A[s, 0], ys[k, None] + .5 - A[s, 1]; t = np.clip((ax * d[s, 0] + ay * d[s, 1]) / q[s], 0, 1); e[k] = np.sqrt(((ax - t * d[s, 0]) ** 2 + (ay - t * d[s, 1]) ** 2).min(1))
    e = np.where(m[ys, xs], e, -e); w = np.clip((3.6 - np.abs(sd[ys, xs])) / 1.6, 0, 1); o = sd.copy(); o[ys, xs] = e * w + o[ys, xs] * (1 - w); return o

def samp(img, x, y):
    """bilinear reading at pixel coordinates (pixel centres at .5)"""
    h, w = img.shape[:2]; x, y = np.clip(np.asarray(x) - 0.5, 0, w - 1.001), np.clip(np.asarray(y) - 0.5, 0, h - 1.001); i, j = y.astype(int), x.astype(int); f, g = y - i, x - j
    if img.ndim == 3: f, g = f[..., None], g[..., None]
    return (img[i, j] * (1 - g) + img[i, j + 1] * g) * (1 - f) + (img[i + 1, j] * (1 - g) + img[i + 1, j + 1] * g) * f

def spread(a, known, n=16):
    """what is known carried outward n pixels: no white fringe along an outline"""
    e = lambda q: q[..., None] if a.ndim == 3 else q
    a = np.where(e(known), a, 0).astype(np.float32); k = known.astype(np.float32)
    for _ in range(n):
        A = sum(np.roll(a, d, x) for d in (1, -1) for x in (0, 1)); Q = sum(np.roll(k, d, x) for d in (1, -1) for x in (0, 1)); new = (k == 0) & (Q > 0)
        a[new] = A[new] / e(Q[new]) if a.ndim == 2 else A[new] / Q[new][:, None]; k[new] = 1
    return a

def ss(x, a, b): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def dome(t): return np.sqrt(1 - (1 - np.clip(t, 0, 1)) ** 2)      # quarter circle: 0 at the edge .. 1

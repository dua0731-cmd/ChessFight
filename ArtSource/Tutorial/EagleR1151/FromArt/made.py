"""The new wing put together: the parts of real.py closed to the art's wing, on one picture sheet, with the soft shade a part gets from the one over it."""
import sys, os, time
sys.path[:0] = ['/tmp/w3', '/home/user/ChessFight/ArtSource/Tutorial/EagleR1151/Carved']
import work, numpy as np, quick as K, real as R, boards as B, wing as W, gen3, page as PG, tone as TN
from PIL import Image
from scipy import ndimage as nd

PT = .0010974                                     # metres a point of the wing's page (the art's own scale: 100 units of its height = 1.645 m)
ROOT = {0: 262, 8: 85, 7: 90}      # (the leading feather goes on under the arm's tip)

THIN = {0: 235, 7: 105, 8: 100}                   # over how long a stretch a hidden root grows to the feather's full thickness

def parts(M, tol=1.2, most=95.0):
    out = []
    for i, b in enumerate(R.long_feathers(M)[:9]):
        p = R.Part(); p.name, p.kind, p.b = b.name, "F", b; start = max(0, int(b.L - gen3.SEEN[i] - ROOT.get(i, 125))); p.start = start
        # narrower and thinner to its hidden end, like a quill, so that it stays inside the piece over it
        t = B.smooth(start - 5, start + 105, np.arange(b.L + 1.0)); q = .12 + .88 * B.smooth(start, start + THIN.get(i, 135), np.arange(b.L + 1.0)); b.h = [h * q[:, None] for h in b.h]; c, w = (b.lo + b.hi) / 2, (b.hi - b.lo) / 2 * (t * .5 + .5); b.lo, b.hi = c - w, c + w
        p.v, p.f, p.uv, p.side = R.feather(b, start); p.way = W.closed(b, i)
        p.a0, p.a1, p.b0, p.b1 = start - 3, b.L + 3, np.floor(b.lo[start:].min()) - 3, np.ceil(b.hi[start:].max()) + 3; out.append(p)
    s = R.sheet(M, tol, most); r = s.ring; s.a0, s.b0 = np.floor(r.min(0)) - 3; s.a1, s.b1 = np.ceil(r.max(0)) + 3; s.M = M; out.append(s); return out

def pack(P, size, gap=3):
    """The largest scale (points -> pixels) at which every part's front and back find a place on the sheet; p.at[side] = pixel of (a0, b0), p.turn."""
    items = [(p, s) for p in P for s in (0, 1)]
    def try_(d):
        x = y = h = 0; at = []; box = sorted(((int(np.ceil((p.b1 - p.b0) * d)) + gap, int(np.ceil((p.a1 - p.a0) * d)) + gap, k) for k, (p, s) in enumerate(items)), key=lambda q: -q[0]); free = []
        for hh, ww, k in box:
            # (a gap left at the end of an earlier shelf first)
            for q in free:
                if q[2] >= ww and q[3] >= hh: at.append((k, q[0], q[1])); q[0] += ww; q[2] -= ww; break
            else:
                if x + ww > size: free.append([x, y, size - x, h]); x, y, h = 0, y + h, 0
                if ww > size or y + hh > size: return None
                at.append((k, x, y)); x += ww; h = max(h, hh)
        return at
    lo, hi = .1, 3.0
    while hi - lo > .004:
        m = (lo + hi) / 2
        if try_(m): lo = m
        else: hi = m
    for k, x, y in try_(lo):
        p, s = items[k]
        if not hasattr(p, 'at'): p.at = {}
        p.at[s] = (x + 1, y + 1)
    return lo

def spots(p, s, d, size):
    """The sheet's pixels of one side of a part and their places on it (a, b)."""
    x0, y0 = p.at[s]; w, h = int(np.ceil((p.a1 - p.a0) * d)) + 1, int(np.ceil((p.b1 - p.b0) * d)) + 1; yy, xx = np.mgrid[y0:min(y0 + h, size), x0:min(x0 + w, size)]
    return yy, xx, (xx + .5 - x0) / d + p.a0, (yy + .5 - y0) / d + p.b0

def look(p, s, a, b, M, d):
    """Colour and height (points over the middle plane, on this side) of a part's side at (a, b); the rim's colour goes on outside it."""
    soft = .42 / d
    if p.kind == "F":
        q = p.b; ac = np.clip(a, p.start, q.L); l, u = np.interp(ac, np.arange(q.L + 1.0), q.lo), np.interp(ac, np.arange(q.L + 1.0), q.hi); bc = np.clip(b, l + 1.5, np.maximum(u - 1.5, l + 1.5))
        g = lambda im: nd.gaussian_filter(im, soft); return np.stack([q.at(g(q.rgb[s][..., k]), ac, bc) for k in range(3)], -1), q.at(q.h[s], ac, bc), ac, bc
    i = p.near if hasattr(p, 'near') else None
    if i is None:
        i = p.near = nd.distance_transform_edt(~nd.binary_erosion(p.mask, iterations=1), return_distances=False, return_indices=True); i_ = nd.distance_transform_edt(~nd.binary_erosion(p.mask, iterations=8), return_distances=False, return_indices=True); p.deep = i_      # (the picture is dark along the very edge)
    y, x = np.clip(b, 0, 2047), np.clip(a, 0, 2047); iy, ix = i[0][y.astype(int), x.astype(int)], i[1][y.astype(int), x.astype(int)]; out = ~p.mask[y.astype(int), x.astype(int)]; yc, xc = np.where(out, iy, y), np.where(out, ix, x)
    dy, dx = p.deep[0][y.astype(int), x.astype(int)], p.deep[1][y.astype(int), x.astype(int)]; far = (dy != y.astype(int)) | (dx != x.astype(int)); yk, xk = np.where(far, 2.0 * dy - yc, yc), np.where(far, 2.0 * dx - xc, xc)      # (there: the wood a little further in, mirrored)
    g = lambda im: nd.gaussian_filter(im, soft); col = np.stack([nd.map_coordinates(g(M.c[s][..., k]), [yk, xk], order=1, mode='nearest') for k in range(3)], -1)
    return col, nd.map_coordinates(p.H[s], [yc, xc], order=1, mode='nearest'), xc, yc

def tops(P, k=2):
    """The closed wing's height over every point of its page, seen from the front and from the back (halves of the page)."""
    out = []
    for s, sg in ((0, 1.0), (1, -1.0)):
        Z = np.full((1024, 1024), -1e9)
        for p in P: q = p.way(p.v); K.heights(np.stack([q[:, 0] / k, q[:, 1] / k, sg * q[:, 2]], 1), p.f, 1024, Z)
        out.append(np.where(Z < -1e8, -70.0, Z))
    return out

def shade(Z, q, s, k=2):
    """How much of the sky's light a point of the closed wing keeps: what stands over it within a hand's breadth."""
    z = q[..., 2] * (1 if s == 0 else -1); at = [q[..., 1] / k, q[..., 0] / k]; o = np.zeros(z.shape)
    for r, w, lim in ((2, .017, 12), (5, .008, 14)): o += w * np.clip(nd.map_coordinates(nd.gaussian_filter(Z[s], r), at, order=1, mode='nearest') - z, 0, lim)
    return np.clip(1 - o, .5, 1)

def soft(Z, q, s, d, k=2):
    """That shade where the closed wing shows the point, and a finger's breadth further in; what lies deeper under a neighbour comes to light only when the wing moves, and is bare then."""
    z = q[..., 2] * (1 if s == 0 else -1); seen = nd.map_coordinates(Z[s], [q[..., 1] / k, q[..., 0] / k], order=1, mode='nearest') - z < 3.0; o = shade(Z, q, s)
    if not seen.any(): return np.ones(z.shape)
    far = nd.distance_transform_edt(~seen) / d; return 1 - (1 - o) * np.clip(1 - far / 11.0, 0, 1)

def sheet(P, M, size, tone=lambda c: c):
    d = pack(P, size); Z = tops(P); C, N, H = np.zeros((size, size, 3), np.float32), np.zeros((size, size, 3), np.float32), np.zeros((size, size), bool)
    for p in P:
        for s in (0, 1):
            yy, xx, a, b = spots(p, s, d, size); col, z, ac, bc = look(p, s, a, b, M, d); q = p.way(np.stack([ac, bc, z if s == 0 else -z], -1)); C[yy, xx] = tone(col) * soft(Z, q, s, d)[..., None]; H[yy, xx] = True
    C[~H] = np.median(C[H], 0); return d, C

def uvs(P, d, size):
    for p in P:
        o = np.zeros((len(p.f), 3, 2))
        for s in (0, 1):
            k = p.side == s; x0, y0 = p.at[s]; o[k, :, 0] = (x0 + (p.uv[k][..., 0] - p.a0) * d) / size; o[k, :, 1] = (y0 + (p.uv[k][..., 1] - p.b0) * d) / size
        p.tuv = o

def gather(P):
    """All parts as one mesh on the closed wing's page: points, triangles (outward), corners' places on the sheet (v downward), corners' normals, each point's part."""
    v, f, u, n, w, c = [], [], [], [], [], 0
    for i, p in enumerate(P):
        q = p.way(p.v); a = q[p.f]; vol = np.einsum("ij,ij->i", a[:, 0], np.cross(a[:, 1], a[:, 2])).sum(); f_, t = (p.f, p.tuv) if vol > 0 else (p.f[:, ::-1], p.tuv[:, ::-1])
        v.append(q); f.append(f_ + c); u.append(t); n.append(W.normals(q, f_)); w.append(np.full(len(q), i)); c += len(q)
    return tuple(np.concatenate(x) for x in (v, f, u, n, w))

if __name__ == '__main__':
    t = time.time(); M = R.Maps(); P = parts(M); size = 2048; d, C = sheet(P, M, size, lambda c: TN.wood(c, 'wing')); uvs(P, d, size); v, f, u, n, w = gather(P); print('triangles', [len(p.f) for p in P], len(f), 'scale %.2f' % d, round(time.time() - t, 1))
    Image.fromarray(np.clip(C, 0, 255).astype(np.uint8)).save('/tmp/new/wing_sheet.jpg', quality=92); np.savez('/tmp/new/wing_made.npz', v=v, f=f, uv=u, nn=n, part=w, C=C.astype(np.uint8))

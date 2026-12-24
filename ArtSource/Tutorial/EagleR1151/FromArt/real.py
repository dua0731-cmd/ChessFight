"""The generated wing taken apart: the long feathers as whole boards of their own, the arm with its coverts as one closed piece.
Everything on the wing's page (points; x to the tip, y to the feathers' ends, z to the viewer of the front)."""
import sys
sys.path[:0] = ['/tmp/w3', '/home/user/ChessFight/ArtSource/Tutorial/EagleR1151/Carved']
import work, numpy as np, triangle as TR, contourpy
from scipy import ndimage as nd
import boards as B, feathers as FE, page as PG, quick as K

DEPTH = {"F1": .29, "F": .56, "A": .50}        # the generated wing is too thick to fly: how much of each piece's depth stays
RIM = (.42, 13.0)                              # the sheet's own edge: how much of its height stands there, and how far in it is round
FIRST = [(1142, 755), (1293, 776)]             # the groove between the leading feather and the last covert

class Maps:
    def __init__(s, path='/tmp/new/wing_maps.npz'):
        M = np.load(path); s.mask = M['s0'] & M['s1']; i = nd.distance_transform_edt(~s.mask, return_distances=False, return_indices=True)
        near = lambda a: a[tuple(i)]
        s.h = [near(np.nan_to_num(M[f'h{k}'])).astype(np.float32) for k in (0, 1)]
        s.c = [near(M[f'c{k}']).astype(np.float32) for k in (0, 1)]
        s.n = [near(M[f'n{k}']).astype(np.float32) for k in (0, 1)]
        s.seg = np.load('/tmp/new/seg.npz')
        # (the first two long feathers still hang together for a hand's breadth past the coverts)
        y, x = np.mgrid[0:2048, 0:2048]; s.apart = s.mask & ~((x > 1290) & (x < 1352) & (np.abs(y - 775.5) < 2.0))

class Part:
    """name; kind; v: points (a, b, z) on the piece's own axes; f; side of each triangle; uv: corners' (a, b); way(q): own axes -> page; sprites rgb, nrm [front, back] from (a0, b0)."""

# ------------------------------------------------------------------------------------------------ the long feathers

def long_feathers(M, deep=190.0):
    out = B.long_feathers(M.c[0], M.c[1], M.apart, deep)
    free = FE.free(M.apart)
    for i, b in enumerate(out):
        (m, tip, t, l, c) = free[i]; fr = b.frame; a, bb = b.grid(); x = np.arange(b.L + 1.0)
        # the same places as the colours were taken from: the hidden root mirrored about the last row that is bare on both sides
        n0 = b.bare
        z = n0 + B.MIRROR.get(i, 14.0); per = b.L - 90 - z; aa = np.where(a >= z, a, z + np.abs(np.mod(z - a + per, 2 * per) - per)); ai = np.clip(aa, 0, b.L)
        cen, half = (b.lo + b.hi) / 2, (b.hi - b.lo) / 2; u = (bb - cen[:, None]) / np.maximum(half[:, None], 1); c2, h2 = np.interp(ai, x, cen), np.interp(ai, x, half)
        Q = fr.page(aa, c2 + np.clip(u, -1, 1) * h2); f_, k_ = B.sample(M.h[0], Q), B.sample(M.h[1], Q)
        d, inside = b.edge(); s = inside & (d > 12) & (a > z); G = np.stack([aa[s], bb[s], np.ones(s.sum())], 1); co = np.linalg.lstsq(G, (f_[s] - k_[s]) / 2, rcond=None)[0]
        mid = co[0] * aa + co[1] * (c2 + np.clip(u, -1, 1) * h2) + co[2]; b.tilt = np.degrees(np.arctan(co[:2]))
        D = DEPTH["F1"] if i == 0 else DEPTH["F"]; cap = 60 * B.pillow(d, 16.0)
        b.h = [np.clip(np.minimum(nd.gaussian_filter(q, 1.2) * D, cap), 0, None).astype(np.float32) for q in (f_ - mid, k_ + mid)]
        b.free, b.last = l, n0
    return out

# ------------------------------------------------------------------------------------------------ the arm with its coverts

def sheet_mask(M):
    s = M.seg['sheet'].copy(); arm = nd.binary_opening((M.h[0] > 74) & (M.h[1] > 74) & M.mask, iterations=2)
    (x0, y0), (x1, y1) = FIRST; y, x = np.mgrid[0:2048, 0:2048]; line = np.where(x < x1, y0 + (x - x0) * (y1 - y0) / (x1 - x0), y1)
    # (the arm's own rounded upper edge at its tip, where it is as low as the feather beside it)
    arm |= FE.poly(PG.ARM_HEM + [(1238, 560), (60, 560), (60, 800)]) & (y < 668)
    first = (x > x0 - 8) & (y < line) & ~arm
    s &= ~first; s = nd.binary_opening(s, iterations=3); lab, k = nd.label(s); s = nd.binary_fill_holes(lab == 1 + np.argmax(np.bincount(lab.ravel())[1:]))
    # (without the little points where the gaps between the long feathers run into the coverts' edge)
    box = (slice(540, 1110), slice(40, 1360)); s[box] = nd.binary_opening(np.pad(s[box], 22), disc(18))[22:-22, 22:-22]; return s

def disc(r): y, x = np.mgrid[-r:r + 1, -r:r + 1]; return x * x + y * y <= r * r + .5

def slope(H, mask, steep=1.5, reach=14):
    """Every step of the relief as a slope no steeper than `steep`: what is high widens a little (a cliff would stretch the wood's grain over its wall)."""
    y, x = np.mgrid[-reach:reach + 1, -reach:reach + 1]; d = np.sqrt(x * x + y * y); e = np.where(mask, H, -1e3); o = H.copy(); box = (slice(540, 1110), slice(40, 1360))
    o[box] = nd.grey_dilation(e[box], footprint=d <= reach, structure=-steep * d); return np.where(mask, np.maximum(o, H), H)

def contour(mask, soft=1.6, tol=.7):
    """The outline as a ring of points, straightened within tol."""
    lines = contourpy.contour_generator(z=nd.gaussian_filter(mask.astype(float), soft)).lines(.5); r = max(lines, key=len)[:-1]
    def dp(p):
        keep = np.zeros(len(p), bool); keep[[0, -1]] = True; st = [(0, len(p) - 1)]
        while st:
            i, j = st.pop()
            if j - i < 2: continue
            a, b = p[i], p[j]; n = np.array([a[1] - b[1], b[0] - a[0]]); L = np.linalg.norm(n); q = p[i + 1:j]; e = np.abs((q - a) @ n) / L if L > 1e-6 else np.linalg.norm(q - a, axis=1); k = int(np.argmax(e))
            if e[k] > tol: keep[i + 1 + k] = True; st += [(i, i + 1 + k), (i + 1 + k, j)]
        return p[keep]
    h = len(r) // 2; return np.concatenate([dp(np.concatenate([r[:h + 1]]))[:-1], dp(np.concatenate([r[h:], r[:1]]))[:-1]])

def dense(ring, most):
    out = []
    for a, b in zip(ring, np.roll(ring, -1, 0)):
        n = max(1, int(np.ceil(np.linalg.norm(b - a) / most))); out += [a + (b - a) * k / n for k in range(n)]
    return np.array(out)

def interp(P, F, Zv, shape):
    """The triangles' heights on the grid, and which triangle."""
    h, w = shape; Z, T, Bc = np.zeros((h, w)), np.full((h, w), -1, np.int32), np.zeros((h, w, 2), np.float32)
    K.raster(np.stack([P[:, 0], P[:, 1], Zv + 4000], 1), F, w, h, Z, T, Bc, True); return np.where(T >= 0, Z - 4000, np.nan), T

def relief(ring, H, mask, tol, most, limit=9000, step=2):
    """Points inside the ring that carry the height picture H within tol (measured across the slope), by adding the worst again and again; triangles no wider than most."""
    x0, y0 = np.floor(ring.min(0)).astype(int) - 2; x1, y1 = np.ceil(ring.max(0)).astype(int) + 3; h = H[y0:y1, x0:x1].astype(float); m = nd.binary_erosion(mask, iterations=5)[y0:y1, x0:x1]
    gy, gx = np.gradient(nd.gaussian_filter(h, 1.0)); steep = np.sqrt(1 + gx ** 2 + gy ** 2); o = np.array([x0, y0], float); R = ring - o; n = len(R)
    seg = np.stack([np.arange(n), (np.arange(n) + 1) % n], 1); at = lambda p: nd.map_coordinates(h, [p[:, 1], p[:, 0]], order=1, mode='nearest')
    g = np.stack(np.meshgrid(np.arange(most / 2, h.shape[1], most), np.arange(most / 2, h.shape[0], most * .8)), -1).reshape(-1, 2); g = g[m[g[:, 1].astype(int), g[:, 0].astype(int)]]; P = np.concatenate([R, g])
    for it in range(60):
        t = TR.triangulate(dict(vertices=P, segments=seg), 'pQ'); F = t['triangles']; P = t['vertices']; Z, T = interp(P, F, at(P), h.shape); e = np.where(m & (T >= 0), np.abs(h - Z) / steep, 0)
        if len(P) > limit: break
        k = np.argsort(-e.ravel())[:60000]; k = k[e.ravel()[k] > tol]
        if len(k) == 0: break
        # (the worst point of each triangle, once)
        t_ = T.ravel()[k]; _, first = np.unique(t_, return_index=True); k = k[np.sort(first)][:max(40, len(P) // 3)]; new = np.stack([k % h.shape[1], k // h.shape[1]], 1).astype(float)
        # (none closer than 3 points to another one)
        keep = []
        for q in new:
            if all(np.abs(q - r).max() > 3 for r in keep[-40:]): keep.append(q)
        P = np.concatenate([P, np.array(keep)])
    return P + o, F, float(e.max())

def sheet(M, tol=1.2, most=95.0, edge=26.0):
    """The closed piece: a front and a back over one outline and a wall between them."""
    mask = sheet_mask(M); ring = dense(contour(mask), edge); d = nd.distance_transform_edt(mask); r = RIM[0] + (1 - RIM[0]) * B.pillow(d, RIM[1]); H = [nd.gaussian_filter(slope(np.clip(M.h[k], 0, None) * DEPTH["A"], mask), .8) * r for k in (0, 1)]
    # (at the outline the height just inside it)
    p = Part(); p.name, p.kind, p.mask = "A", "A", mask; V, F, S, U = [], [], [], []; n = len(ring)
    a = ring; b = np.roll(ring, -1, 0); area = np.sum(a[:, 0] * b[:, 1] - b[:, 0] * a[:, 1]); ring = ring if area > 0 else ring[::-1]
    t = np.roll(ring, -1, 0) - np.roll(ring, 1, 0); t /= np.linalg.norm(t, axis=1, keepdims=True); inn = ring + np.stack([-t[:, 1], t[:, 0]], 1) * 3.0
    errs = []; off = 0; rims = []
    for k, sg in ((0, 1.0), (1, -1.0)):
        P, T, e = relief(ring, H[k], mask, tol, most); errs.append(e); z = nd.map_coordinates(H[k], [P[:, 1], P[:, 0]], order=1, mode='nearest'); z[:n] = nd.map_coordinates(H[k], [inn[:, 1], inn[:, 0]], order=1, mode='nearest')
        V.append(np.concatenate([P, sg * z[:, None]], 1)); a, b, c = P[T[:, 0]], P[T[:, 1]], P[T[:, 2]]; ar = (b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (b[:, 1] - a[:, 1]) * (c[:, 0] - a[:, 0]); T = np.where((ar > 0)[:, None], T, T[:, ::-1])
        # (the front faces +z of the page, the back -z, like the boards of the long feathers)
        T = T if k == 0 else T[:, ::-1]; F.append(T + off); S.append(np.full(len(T), k)); rims.append(np.arange(n) + off); off += len(P)
    v = np.concatenate(V); thin = (v[rims[0], 2] - v[rims[1], 2]) < 3.0; v[rims[0][thin], 2] = v[rims[1][thin], 2] = (v[rims[0][thin], 2] + v[rims[1][thin], 2]) / 2
    same = np.arange(len(v)); same[rims[1][thin]] = rims[0][thin]; f = np.concatenate(F); s_ = np.concatenate(S); uv = v[f][:, :, :2].copy(); f = same[f]; wall, wu, ws = [], [], []
    # the wall between them bulges a little, like the edge of a carved plate; its wood is the plate's own, turned over the edge
    tall = v[rims[0], 2] - v[rims[1], 2]; out = (ring - inn) / 3.0; e = np.roll(ring, -1, 0) - ring; e /= np.linalg.norm(e, axis=1, keepdims=True); was = np.roll(e, 1, 0); turn = was[:, 0] * e[:, 1] - was[:, 1] * e[:, 0]
    # (not in the notches, where it would run into itself)
    ease = np.where(turn < -.15, 0.0, 1.0); ease = np.minimum(ease, np.minimum(np.roll(ease, 1) * .5 + .5, np.roll(ease, -1) * .5 + .5)); mid = np.concatenate([ring + out * (np.minimum(tall * .20, 5.0) * ease)[:, None], ((v[rims[0], 2] + v[rims[1], 2]) / 2)[:, None]], 1)
    k0 = len(v); v = np.concatenate([v, mid]); M_ = np.where(thin, same[rims[0]], np.arange(n) + k0); back = ring - out * (tall * .62)[:, None]
    for i in range(n):
        j = (i + 1) % n
        for side, r in ((0, rims[0]), (1, rims[1])):
            q = [same[r[i]], M_[i], M_[j], same[r[j]]]; pu = [ring[i], back[i], back[j], ring[j]]
            if side: q, pu = q[::-1], pu[::-1]
            for tri in ((0, 1, 2), (0, 2, 3)):
                g = [q[x] for x in tri]
                if len(set(g)) == 3: wall.append(g); wu.append([pu[x] for x in tri]); ws.append(side)
    if wall: f, uv, s_ = np.concatenate([f, np.array(wall)]), np.concatenate([uv, np.array(wu)]), np.concatenate([s_, np.array(ws)])
    used, inv = np.unique(f, return_inverse=True); p.v, p.f = v[used], inv.reshape(-1, 3); p.uv, p.side, p.err, p.ring, p.H = uv, s_, errs, ring, H; p.wall = len(wall)
    p.way = lambda q: q; return p

# ------------------------------------------------------------------------------------------------ a long feather's mesh

def outline(b, start, tol=.4, most=48.0):
    """A board's outline (a, b) from its hidden end round the tip and back, evenly round."""
    a = np.arange(start, b.L + 1.0); lo, hi = b.lo[start:], b.hi[start:]; w0 = (hi[0] - lo[0]) / 2; e = np.sqrt(np.clip(1 - np.clip((start + w0 - a) / w0, 0, 1) ** 2, 0, 1)); lo, hi = (lo + hi) / 2 - (hi - lo) / 2 * e, (lo + hi) / 2 + (hi - lo) / 2 * e      # (its hidden end is round too)
    p = np.concatenate([np.stack([a, lo], 1), np.stack([a, hi], 1)[::-1]]); p = np.concatenate([p, p[:1]]); s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]); n = int(s[-1])
    q = np.stack([np.interp(np.arange(n) * s[-1] / n, s, p[:, k]) for k in (0, 1)], 1); g = nd.gaussian_filter1d(q, 5.0, axis=0, mode='wrap'); far = np.clip((q[:, 0] - start) / 40, 0, 1)[:, None]; q = q * (1 - far) + g * far
    # (what the smoothing takes off the tip is given back)
    k = q[:, 0].max(); q[:, 0] += (b.L - .5 - k) * np.clip((q[:, 0] - (k - 60)) / 60, 0, 1); keep = simple(q, tol); return dense(q[keep], most)

def simple(p, tol):
    """Which points of a ring stay when it is straightened within tol."""
    n = len(p); i0 = int(np.argmin(p[:, 0])); j0 = int(np.argmax(p[:, 0])); i0, j0 = min(i0, j0), max(i0, j0); keep = {i0, j0}; st = [(i0, j0), (j0, i0 + n)]
    while st:
        i, j = st.pop()
        if j - i < 2: continue
        q = p[np.arange(i, j + 1) % n]; e = q[-1] - q[0]; L = np.linalg.norm(e); d = np.abs((q[:, 0] - q[0, 0]) * e[1] - (q[:, 1] - q[0, 1]) * e[0]) / max(L, 1e-9) if L > 1e-6 else np.linalg.norm(q - q[0], axis=1); k = int(np.argmax(d))
        if d[k] > tol: keep.add((i + k) % n); st += [(i, i + k), (i + k, j)]
    return np.array(sorted(keep))

def feather(b, start, rings=(3.2, 10.0), tol=1.1, most=95.0):
    """A long feather's board as a mesh: one outline, two rings of its rounded rim and its relief on either side. (v (a, b, z), f, corners' (a, b), side)."""
    R0 = outline(b, start); area = np.sum(R0[:, 0] * np.roll(R0[:, 1], -1) - np.roll(R0[:, 0], -1) * R0[:, 1]); R0 = R0 if area > 0 else R0[::-1]; n = len(R0)
    e = np.roll(R0, -1, 0) - R0; e /= np.linalg.norm(e, axis=1, keepdims=True); nn = np.stack([-e[:, 1], e[:, 0]], 1); m = nn + np.roll(nn, 1, 0); m /= np.maximum((m * nn).sum(1, keepdims=True), .5); W = np.interp(R0[:, 0], np.arange(b.L + 1.0), (b.hi - b.lo) / 2); W = np.minimum(W, 200)
    off = [np.minimum(r, .30 * (k + 1) * np.maximum(W, 14.0)) for k, r in enumerate(rings)]; R = [R0 + m * o[:, None] for o in off]
    mask = np.zeros((2 * b.W + 1, b.L + 1), bool); aa, bb = b.grid(); mask = ((bb > b.lo[:, None]) & (bb < b.hi[:, None]) & (aa >= start)).T; V, F, U, S = [np.concatenate([R0, np.zeros((n, 1))], 1)], [], [], []; c = n; o = np.array([0, b.W], float)
    for k, sg in ((0, 1.0), (1, -1.0)):
        H = b.h[k].T.astype(float); at = lambda p: nd.map_coordinates(H, [p[:, 1] + b.W, p[:, 0]], order=1, mode='nearest'); P, T, err = relief(R[-1] + o, H, mask, tol, most); P = P - o
        A = [np.arange(n)] + [np.arange(n) + c + n * j for j in range(len(R) - 1)]; pts = [np.concatenate([r, sg * at(r)[:, None]], 1) for r in R[:-1]]; c += n * (len(R) - 1); A.append(np.arange(n) + c); pts.append(np.concatenate([P, sg * at(P)[:, None]], 1)); V += pts; xy = np.concatenate([p[:, :2] for p in V])
        f = []
        for i0, i1 in zip(A[:-1], A[1:]): j0, j1 = np.roll(i0, -1), np.roll(i1, -1); f += [np.stack([i0, j0, j1], 1), np.stack([i0, j1, i1], 1)]
        a, b_, c_ = P[T[:, 0]], P[T[:, 1]], P[T[:, 2]]; ar = (b_[:, 0] - a[:, 0]) * (c_[:, 1] - a[:, 1]) - (b_[:, 1] - a[:, 1]) * (c_[:, 0] - a[:, 0]); T = np.where((ar > 0)[:, None], T, T[:, ::-1]); f.append(T + c); f = np.concatenate(f); c += len(P)
        f = f if k == 0 else f[:, ::-1]; F.append(f); U.append(xy[f]); S.append(np.full(len(f), k))
    return np.concatenate(V), np.concatenate(F), np.concatenate(U), np.concatenate(S)

if __name__ == '__main__':
    import time; t = time.time(); M = Maps(); print('maps', round(time.time() - t, 1)); L = long_feathers(M)
    for b in L: print(b.name, 'free %.0f' % b.free, 'len', b.L, 'bare from', b.last, 'tilt', np.round(b.tilt, 1), 'thick %.1f' % np.median((b.h[0] + b.h[1])[b.L - 250:b.L - 60, b.W - 20:b.W + 20]), 'width %.0f' % np.median((b.hi - b.lo)[b.L - 250:b.L - 60]))
    print(round(time.time() - t, 1)); p = sheet(M); print('sheet', len(p.v), len(p.f), 'wall', p.wall, 'worst', np.round(p.err, 2), round(time.time() - t, 1))
    e = np.sort(np.concatenate([p.f[:, [0, 1]], p.f[:, [1, 2]], p.f[:, [2, 0]]]), 1); _, c = np.unique(e, axis=0, return_counts=True); print('open edges', (c == 1).sum(), 'crowded', (c > 2).sum())

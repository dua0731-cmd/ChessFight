"""The spread wing's boards closed to the art's wing, on bones, with a sheet of their own; drawn the game's way in any pose."""
import sys, os, time
sys.path.insert(0, '/tmp/w3'); sys.path.insert(0, '/home/user/ChessFight/ArtSource/Tutorial/EagleR1151/Carved')
import work, numpy as np
from PIL import Image
from scipy import ndimage as nd
import boards as B, feathers as FE, page as PG

# The art's own (closed) wing on this page: each long feather's tip and the way it lies (degrees); the last is by the body
CLOSED = [((1918.7, 676.8), -2.1), ((1909.5, 805.3), .6), ((1818.2, 944.8), 8.6), ((1631.9, 1080.2), 16.1), ((1339.5, 1146.6), 23.6), ((1046.0, 1159.4), 30.1),
          ((789.1, 1159.1), 35.6), ((554.4, 1150.8), 40.1), ((352.0, 1140.4), 44.1)]
WIDE = 1.17
TILT = 5.5                                    # each long feather lies this much on its side (degrees): from below the outer one over the inner one
S = .001058                                   # metres a point
X0, Y0, ZW = .3537, -.62, .0                  # the page's (85, 700) on the bird
FLAT = .72                                    # the boards' thickness against the picture's

def place(P):
    """Page points (x, y, z to the front's viewer) on the bird (left wing spread level: out +x, back +y, up +z; the page's front is its underside)."""
    return np.stack([X0 + (P[..., 0] - 85) * S, Y0 + (P[..., 1] - 700) * S, ZW - P[..., 2] * S * FLAT], -1)

class Piece: pass

def closed(b, i):
    """A long feather's points (a, b, z) -> the page, lying as in the closed wing."""
    (tip, deg) = CLOSED[i]; fr = B.Frame((0, 0), deg); o = np.array(tip) - fr.t * b.L; fr = B.Frame(o, deg)
    cen = np.interp(np.arange(b.L + 1.0), np.arange(b.L + 1.0), (b.lo + b.hi) / 2)
    c0 = np.median(cen[-260:-60])
    def f(q):
        bb = (q[..., 1] - c0) * WIDE; p = fr.page(q[..., 0], bb); return np.concatenate([p, (q[..., 2] + np.tan(np.radians(TILT)) * bb)[..., None]], -1)
    f.frame = fr
    return f

def lying(b):
    def f(q): p = b.frame.page(q[..., 0], q[..., 1]); return np.concatenate([p, q[..., 2:3]], -1)
    f.frame = b.frame
    return f

ROOT = {0: 150, 8: 85, 7: 90}                       # how long a long feather goes on out of sight
ROWS = {"F": (2.0, 130), "C": (2.5, 110), "A": (2.5, 70)}
MIDS = {"F": [.5], "C": [.5], "A": [.15, .32, .5, .75]}
INSET = {"F": (4, 13), "C": (5, 17), "A": (8, 26)}

def pieces(dens=.62, size=1024):
    f, b, mf, mb = FE.load(); F, C, A = B.all_boards(f, b, mf); out = []
    for i, x in enumerate(F[:9] + C + [A]):
        p = Piece(); p.b, p.name, p.kind = x, x.name, x.kind
        p.way = closed(x, i) if x.kind == "F" else lying(x)
        start = 0
        if x.kind == "F":
            import gen3
            start = max(0, int(x.L - gen3.SEEN[i] - ROOT.get(i, 125)))
        if x.kind == "C":
            import gen3
            start = 0
        if x.kind != "A":      # (narrower and thinner to its hidden end, like a quill, so that it stays inside the piece over it)
            t = B.smooth(start - 5, start + (105 if x.kind == "F" else 75), np.arange(x.L + 1.0)); q = t * .8 + .2; x.h = [h * q[:, None] for h in x.h]
            c, w = (x.lo + x.hi) / 2, (x.hi - x.lo) / 2 * (t * .5 + .5 if x.kind == "F" else 1); x.lo, x.hi = c - w, c + w
        p.m = B.board_mesh(x, B.rows_of(x, *ROWS[x.kind], start), MIDS[x.kind], INSET[x.kind])
        p.start = start; p.v = place(p.way(p.m.v)); out.append(p)
    return out

def normals(v, f):
    n = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]]); g = np.zeros_like(v)
    for k in range(3): np.add.at(g, f[:, k], n)
    return (g / np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-12))[f]

def pack(P, dens, size):
    """Each side's sprite a place on the sheet (shelves, the longest first): p.at[side] = (x, y) of its (a 0, b lo)."""
    items = []
    for p in P:
        lo, hi = p.b.lo.min() - 4, p.b.hi.max() + 4; p.span = (lo, hi)
        for s in (0, 1): items.append((int((hi - lo) * dens) + 3, int((p.b.L + 8) * dens) + 3, p, s))
    items.sort(key=lambda q: -q[0]); x = y = h = 0
    for (hh, ww, p, s) in items:
        if x + ww > size: x, y, h = 0, y + h, 0
        if not hasattr(p, "at"): p.at = {}
        p.at[s] = (x + 1 + 4 * dens, y + 1); x += ww; h = max(h, hh)
    return y + h

def sheet(P, dens, size, folder):
    """The colours on the sheet with the closed wing's own soft shade under every edge; the normal map from the boards' relief; plain wood shine."""
    used = pack(P, dens, size); print("sheet", used, "of", size)
    C = np.zeros((size, size, 3), np.float32); N = np.zeros((size, size, 3), np.float32); N[..., 2] = 1; M = np.zeros((size, size), bool)
    top = shade_maps(P)
    for p in P:
        b = p.b
        for s in (0, 1):
            x0, y0 = p.at[s]; lo, hi = p.span; w, h = int((b.L + 8) * dens) + 3, int((hi - lo) * dens) + 3; ix, iy = int(np.floor(x0 - 1 - 4 * dens)), int(y0 - 1)
            yy, xx = np.mgrid[iy:min(iy + h, size), ix:min(ix + w, size)]; a = (xx + .5 - x0) / dens; bb = (yy + .5 - y0) / dens + lo
            ac = np.clip(a, 0, b.L); l, u = np.interp(ac, np.arange(b.L + 1.0), b.lo), np.interp(ac, np.arange(b.L + 1.0), b.hi); bc = np.clip(bb, l + 1.5, np.maximum(u - 1.5, l + 1.5))
            soft = lambda im: nd.gaussian_filter(im, .4 / dens)
            col = np.stack([b.at(soft(b.rgb[s][..., k]), ac, bc) for k in range(3)], -1)
            z = b.at(b.h[s], ac, bc); q = p.way(np.stack([ac, bc, z if s == 0 else -z], -1))
            col *= light(top, s, q)[..., None]
            C[iy:iy + h, ix:ix + w] = col[:max(0, size - iy)]; M[iy:iy + h, ix:ix + w] = True
    C[~M] = np.median(C[M], 0)
    Image.fromarray(np.clip(C, 0, 255).astype(np.uint8)).save(folder + "/TU_EagleCarved_BaseColor.png")
    Image.fromarray(np.clip((N * .5 + .5) * 255, 0, 255).astype(np.uint8)).save(folder + "/TU_EagleCarved_Normal.png")
    ms = np.zeros((size, size, 4), np.uint8); ms[..., 3] = int(.42 * 255); Image.fromarray(ms).save(folder + "/TU_EagleCarved_MetalSmooth.png")

def uv(p, dens, size):
    out = np.zeros((len(p.m.f), 3, 2))
    for s in (0, 1):
        k = p.m.isl == s; x0, y0 = p.at[s]; q = p.m.uv[k]; out[k, :, 0] = (x0 + q[..., 0] * dens) / size; out[k, :, 1] = 1 - (y0 + (q[..., 1] - p.span[0]) * dens) / size
    return out

def shade_maps(P, k=2):
    """What lies over a point on the front and on the back of the closed wing: the wing's own height there, in halves of the page, blurred twice."""
    import quick as K
    out = []
    for s, sg in ((0, 1.0), (1, -1.0)):
        Z = np.full((1024, 1024), -1e9)
        for p in P:
            q = p.way(p.m.v); K.heights(np.stack([q[:, 0] / k, q[:, 1] / k, sg * q[:, 2]], 1), p.m.f, 1024, Z)
        Z = np.where(Z < -1e8, -60.0, Z); out.append((Z, nd.gaussian_filter(Z, 5), nd.gaussian_filter(Z, 14)))
    return out

def light(maps, s, q, k=2):
    Z, A, D = maps[s]; z = q[..., 2] * (1 if s == 0 else -1); at = [q[..., 1] / k, q[..., 0] / k]
    a, d = (nd.map_coordinates(m, at, order=1, mode="nearest") for m in (A, D))
    return np.clip(1 - .028 * np.clip(a - z, 0, 14) - .012 * np.clip(d - z, 0, 16), .35, 1)

if __name__ == "__main__":
    import quick as K
    t = time.time(); D, SZ = .62, 1536; P = pieces(); print("pieces", round(time.time() - t, 1), sum(len(p.m.f) for p in P))
    os.makedirs("/tmp/w3/tex", exist_ok=True); sheet(P, D, SZ, "/tmp/w3/tex"); print("sheet", round(time.time() - t, 1))
    v, f, u, n, c = [], [], [], [], 0
    for p in P:
        f_ = p.m.f[:, ::-1] if False else p.m.f; v.append(p.v); f.append(f_ + c); u.append(uv(p, D, SZ)); n.append(normals(p.v, f_)); c += len(p.v)
    v, f, u, n = (np.concatenate(q) for q in (v, f, u, n))
    np.savez("/tmp/w3/rest.npz", v=v, f=f, uv=u, nn=n)
    a = v[f]; vol = np.einsum("ij,ij->i", a[:, 0], np.cross(a[:, 1], a[:, 2])).sum() / 6; print("volume", vol)
    if vol < 0: f, u, n = f[:, ::-1], u[:, ::-1], -n[:, ::-1]
    sh = K.Sheets("/tmp/w3/tex"); ims = []
    V = {"under": ((1.35, -.55, -4.4), (1.35, -.4, 0), 60), "top": ((1.35, -.25, 4.4), (1.35, -.4, 0), 60), "greet": ((1.0, -3.6, -1.6), (1.35, -.35, 0), 60), "back": ((2.2, 3.2, 1.5), (1.35, -.35, 0), 60)}
    for k, (az, el) in (("under", (20, -50)), ("top", (30, 48)), ("greet", (20, -30)), ("back", (30, 48))):
        ims.append(Image.fromarray(K.picture((1000, 640), V[k], v, f, u, n, sh, K.Light(azimuth=az, elevation=el))))
    I = Image.new("RGB", (2000, 1280)); [I.paste(m, ((i % 2) * 1000, i // 2 * 640)) for i, m in enumerate(ims)]; I.save("/tmp/w3/rest.jpg", quality=88); print(round(time.time() - t, 1))

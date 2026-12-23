"""Cut the single stones out of the unrolled towers: relief (m), colour, normal, each on its own rectangle, joint middle to joint middle."""

import pickle

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

from paths import out
from unroll import Model, shade, unroll

px = 0.0125
# the outer gate's two towers, front and back halves: name, axis x and z, bearings from left to right seen from outside
HALVES = (
    ("outerL", -7.89, -1.9, 178, 5),
    ("outerR", 7.87, -1.93, 175, 2),
    ("outerL_back", -7.89, -1.9, 355, 182),
    ("outerR_back", 7.87, -1.93, 358, 185),
)
FOOT, CROWN, MEAN_R = 1.35, 9.75, 3.1  # the plain part of the shaft, metres


def rank(a, k, fn):
    return np.asarray(Image.fromarray(a.astype(np.float32), "F").filter(fn(k)))


def blur(a, s):
    r = int(3 * s) + 1
    k = np.exp(-0.5 * (np.arange(-r, r + 1) / s) ** 2)
    k /= k.sum()
    p = np.pad(a, ((r, r), (0, 0)), "edge")
    a = sum(k[i] * p[i : i + a.shape[0]] for i in range(2 * r + 1))
    p = np.pad(a, ((0, 0), (r, r)), "edge")
    return sum(k[i] * p[:, i : i + a.shape[1]] for i in range(2 * r + 1))


def bilin(a, y, x):
    h, w = a.shape[:2]
    x = np.clip(x, 0, w - 1.001)
    y = np.clip(y, 0, h - 1.001)
    i = x.astype(int)
    j = y.astype(int)
    fx = x - i
    fy = y - j
    if a.ndim == 3:
        fx = fx[..., None]
        fy = fy[..., None]
    return (a[j, i] * (1 - fx) + a[j, i + 1] * fx) * (1 - fy) + (a[j + 1, i] * (1 - fx) + a[j + 1, i + 1] * fx) * fy


def hpath(J, y0, y1):
    """the strongest left-to-right line through J between rows y0 and y1"""
    A = J[y0:y1]
    h, w = A.shape
    cost = np.zeros((h, w))
    back = np.zeros((h, w), int)
    cost[:, 0] = A[:, 0]
    for x in range(1, w):
        c = cost[:, x - 1]
        opt = np.stack([np.r_[-1e9, c[:-1]] - 0.012, c, np.r_[c[1:], -1e9] - 0.012])
        k = opt.argmax(0)
        cost[:, x] = opt[k, np.arange(h)] + A[:, x]
        back[:, x] = k - 1
    y = np.zeros(w, int)
    y[-1] = cost[:, -1].argmax()
    for x in range(w - 1, 0, -1):
        y[x - 1] = y[x] + back[y[x], x]
    return y + y0


stones, debug = [], []
gate = Model("RcyCastleOuterGate.fbx")
for nm, cx, cz, a0, a1 in HALVES:
    r, c, n, _, ys = unroll(gate, cx, cz, FOOT, CROWN, a0, a1, MEAN_R, px)
    H, W = r.shape
    prof = np.nanmedian(np.where((r > 2.4) & (r < 3.75), r, np.nan), 1)
    yy = np.arange(H)
    q = np.isfinite(prof)
    base = np.polyval(np.polyfit(yy[q], prof[q], 2), yy)
    rel = np.nan_to_num(r - base[:, None], nan=9.0)
    ok = np.abs(rel) < 0.32
    okr = rank(ok.astype(float), 9, ImageFilter.MinFilter) > 0.5
    rr = np.where(ok, rel, 0.0)
    lum = c.mean(-1)
    bth = rank(rank(rr, 41, ImageFilter.MaxFilter), 41, ImageFilter.MinFilter) - rr
    blt = rank(rank(lum, 31, ImageFilter.MaxFilter), 31, ImageFilter.MinFilter) - lum
    J = np.clip(bth / 0.05, 0, 1.5) + np.clip(blt / 0.10, 0, 1.5)
    J = blur(J, 1.5) * okr
    prow = (J * okr).sum(1) / np.maximum(okr.sum(1), 1)
    beds = []
    for y in np.argsort(-prow):
        if prow[y] < 0.45:
            break
        if all(abs(y - b) > 45 for b in beds):
            beds.append(int(y))
    beds = sorted(beds)
    beds = [b for b in beds if 5 < b < H - 5]
    paths = [hpath(J, max(0, b - 14), min(H, b + 14)) for b in beds]
    paths = [blur(p[None].astype(float), 3)[0] for p in paths]
    print(nm, "beds at", [round(float(ys[b]), 2) for b in beds])
    im = Image.fromarray((np.dstack([shade(n) * 255] * 3)).astype(np.uint8))
    dr = ImageDraw.Draw(im)
    for p in paths:
        dr.line([(x, p[x]) for x in range(0, W, 4)], fill=(255, 60, 40), width=2)
    for a, b in zip(paths[:-1], paths[1:]):
        X = np.arange(W)
        T = np.linspace(0.1, 0.9, 33)[:, None]
        Jn = bilin(J, a[None] * (1 - T) + b[None] * T, np.repeat(X[None], 33, 0).astype(float))
        okn = bilin(okr.astype(float), a[None] * (1 - T) + b[None] * T, np.repeat(X[None], 33, 0).astype(float)) > 0.5
        best = []
        for lean in range(-26, 27, 2):
            xs = X[None] + (T - 0.5) * 2 * lean
            s = np.where((xs >= 0) & (xs < W - 1), bilin(Jn, np.repeat(np.arange(33.0)[:, None], W, 1), xs), 0).mean(0) - abs(lean) * 0.003
            best.append(s)
        best = np.array(best)
        lk = best.argmax(0)
        sc = best.max(0)
        cuts = []
        for x in np.argsort(-sc):
            if sc[x] < 0.42:
                break
            if all(abs(x - q0) > 52 for q0, _ in cuts):
                cuts.append((int(x), int(range(-26, 27, 2)[lk[x]])))
        cuts.sort()
        for (x0, l0), (x1, l1) in zip(cuts[:-1], cuts[1:]):
            w = (x1 - x0) * px
            m0, m1 = int((a[x0] + a[x1]) / 2), int((b[x0] + b[x1]) / 2)
            h = (m1 - m0) * px
            U, Vv = np.meshgrid(np.linspace(0, 1, max(8, int(w / px))), np.linspace(0, 1, max(8, int(h / px))))
            xl = x0 + (Vv - 0.5) * 2 * l0
            xr = x1 + (Vv - 0.5) * 2 * l1
            xx = xl * (1 - U) + xr * U
            xi = np.clip(xx, 0, W - 1).astype(int)
            yv = a[xi] * (1 - Vv) + b[xi] * Vv
            if bilin(okr.astype(float), yv, xx).mean() < 0.985 or w > 5.2:
                continue
            R = bilin(rr, yv, xx)
            f = R[int(0.25 * R.shape[0]) : int(0.75 * R.shape[0]) + 1, int(0.2 * R.shape[1]) : int(0.8 * R.shape[1]) + 1]
            # the face itself level: a plane and the leftover bow of the tower taken out
            u, v = U - 0.5, Vv - 0.5
            A = np.stack([np.ones_like(u), u, v, u * u], -1)
            s = (slice(int(0.18 * R.shape[0]), int(0.82 * R.shape[0])), slice(int(0.12 * R.shape[1]), int(0.88 * R.shape[1])))
            co = np.linalg.lstsq(A[s].reshape(-1, 4), R[s].ravel(), rcond=None)[0]
            Rl = R - A @ co
            stones.append(
                dict(
                    src=nm,
                    w=w,
                    h=h,
                    rel=Rl.astype(np.float32),
                    col=bilin(c, yv, xx).astype(np.float32),
                    nor=bilin(n, yv, xx).astype(np.float32),
                    at=(x0, m0),
                    y=float(ys[min(H - 1, (m0 + m1) // 2)]),
                )
            )
            dr.line([(x0 - l0, a[x0]), (x0 + l0, b[x0]), (x1 + l1, b[x1]), (x1 - l1, a[x1])], fill=(40, 130, 255), width=2)
            dr.text(((x0 + x1) / 2 - 8, (m0 + m1) / 2), str(len(stones) - 1), fill=(200, 0, 0))
    debug.append(im)
W = max(i.width for i in debug)
sh = Image.new("RGB", (W * 2, sum(i.height for i in debug[:2])), "white")
for i, im in enumerate(debug):
    sh.paste(im, (W * (i // 2), debug[0].height * (i % 2)))
sh.resize((sh.width // 2, sh.height // 2), Image.LANCZOS).save(out("cut_stones.jpg"), quality=88)
pickle.dump(stones, open(out("stones.pkl"), "wb"))
print(
    len(stones),
    "stones; widths",
    np.percentile([s["w"] for s in stones], [0, 25, 50, 75, 100]).round(2),
    "heights",
    np.percentile([s["h"] for s in stones], [0, 50, 100]).round(2),
    "joint depth",
    np.median([-s["rel"][:, :2].mean() for s in stones]).round(3),
)

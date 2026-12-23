"""The stone library, second make: every stone has the shape of one cut from the carriage yard's castle (harvest.py), the worn, chipped rim
of the game's castle stone (KS_CastleStone) and the face of the flag drill yard's limestone (FDY_WallTop). One sheet of colour (relative to
the stone's own tone, so the rule may tint it), one of normals; the relief is kept beside them for the mesh."""

import math
import pickle

import numpy as np
from PIL import Image

from paths import asset
from paths import out as outfile

KS = "Assets/Art/PawnRushMap/Textures/KS_CastleStone_"
FD = "Assets/Resources/FlagDrillYard/FDY_WallTop_"
KS_CUTS = ([21, 364, 704], [159, 515, 841], [17, 362, 694], [148, 485, 835])  # the uprights of each of the four courses, px
FD_CUTS = ([67, 762, 1552], [356, 862, 1653], [496, 1180, 1988], [284, 988, 1780])
BAD = (7, 8, 11, 15, 22, 24, 27, 28, 37, 39, 43, 52, 53, 56, 61)  # cut stones with a flaw
PPM = 440  # pixels of the sheet per metre of stone
SIZE = 0.56  # the cut stones stand this much smaller than in the castle
SX, SY, PAD = 4096, 2560, 4
RIM = 0.092  # radius of a rounded edge, metres
DOME = 0.026  # how far the middle of a face swells
s2l = lambda c: np.where(c <= 0.04045, c / 12.92, ((np.maximum(c, 0) + 0.055) / 1.055) ** 2.4)
l2s = lambda c: np.where(c <= 0.0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - 0.055)


def resize(a, w, h):
    f = lambda q: np.asarray(Image.fromarray(q.astype(np.float32), "F").resize((w, h), Image.BICUBIC if w > q.shape[1] else Image.LANCZOS))
    return f(a) if a.ndim == 2 else np.dstack([f(a[..., k]) for k in range(a.shape[2])])


def blur(a, s):
    r = max(1, int(3 * s))
    k = np.exp(-0.5 * (np.arange(-r, r + 1) / s) ** 2)
    k /= k.sum()
    for ax in (0, 1):
        p = np.pad(a, [(r, r) if i == ax else (0, 0) for i in range(a.ndim)], "edge")
        a = sum(k[i] * np.take(p, range(i, i + a.shape[ax]), ax) for i in range(2 * r + 1))
    return a


def tiles(name, cuts):
    """the single stones of a picture of courses: relative colour, relief (from its normals, 1 = the stone's height), fine slopes"""
    c = s2l(np.asarray(Image.open(asset(name + "Albedo.png")).convert("RGB"), np.float64) / 255)
    n = np.asarray(Image.open(asset(name + "Normal.png")).convert("RGB"), np.float64) / 255 * 2 - 1
    H, W = c.shape[:2]
    p, q = -n[..., 0] / np.maximum(n[..., 2], 0.2), n[..., 1] / np.maximum(n[..., 2], 0.2)  # rows run down
    fx, fy = np.meshgrid(np.fft.fftfreq(W) * 2 * np.pi, np.fft.fftfreq(H) * 2 * np.pi)
    d = fx * fx + fy * fy
    d[0, 0] = 1
    z = np.real(np.fft.ifft2((-1j * fx * np.fft.fft2(p) - 1j * fy * np.fft.fft2(q)) / d))  # the relief whose slopes these are (px)
    out = []
    row = H // len(cuts)
    for i, xs in enumerate(cuts):
        ys = (np.arange(row) + i * row) % H
        for a, b in zip(xs, xs[1:] + [xs[0] + W]):
            s = np.ix_(ys, np.arange(a, b) % W)
            col = c[s]
            h, w = col.shape[:2]
            m = (slice(int(0.25 * h), int(0.75 * h)), slice(int(0.2 * w), int(0.8 * w)))
            zz = z[s]
            zz = zz - np.median(zz[m])
            out.append(dict(col=col / np.median(col[m].reshape(-1, 3), 0), z=zz / row, sx=p[s], sy=q[s], tone=np.median(col[m].reshape(-1, 3), 0)))
    return out


def nine(a, w, h, e, E):
    """stretch a picture of a stone to w x h px: a rim of e px (of the picture) becomes E px, the middle takes up the rest"""
    H, W = a.shape[:2]

    def line(n, N, e, E):
        E = min(E, 0.45 * n)
        x = np.arange(n) + 0.5
        return np.where(x < E, x / E * e, np.where(x > n - E, N - (n - x) / E * e, e + (x - E) / max(n - 2 * E, 1e-6) * (N - 2 * e))) - 0.5

    x, y = np.clip(line(w, W, e, E), 0, W - 1.001), np.clip(line(h, H, e, E), 0, H - 1.001)
    i, j = x.astype(int), y.astype(int)
    fx, fy = x - i, (y - j)[:, None]
    if a.ndim == 3:
        fx, fy = fx[:, None], fy[..., None]
    r = lambda k: a[k][:, i] * (1 - fx) + a[k][:, i + 1] * fx
    return r(j) * (1 - fy) + r(j + 1) * fy


def make():
    cut = pickle.load(open(outfile("stones.pkl"), "rb"))
    ks, fd = tiles(KS, KS_CUTS), tiles(FD, FD_CUTS)
    rng = np.random.default_rng(1151)
    col = np.full((SY, SX, 3), 0.5, np.float32)
    nor = np.zeros((SY, SX, 3), np.float32)
    nor[..., 2] = 1
    grain = nor.copy()
    lib, x, y, row = [], 0, 0, 0
    good = [i for i in range(len(cut)) if i not in BAD]
    order = sorted(good, key=lambda i: -cut[i]["rel"].shape[0])
    for t, i in enumerate(order):
        s = cut[i]
        W, H = s["w"] * SIZE, s["h"] * SIZE
        w, h = int(W * PPM), int(H * PPM)
        px = 1.0 / PPM
        # 1. the castle's stone: its slow shape
        big = resize(s["rel"], w, h)
        m = (slice(int(0.2 * h), int(0.8 * h)), slice(int(0.2 * w), int(0.8 * w)))
        big = np.clip(big - np.median(big[m]), -0.05, 0.05) * 0.85
        X, Y = (np.arange(w) + 0.5) * px, ((np.arange(h) + 0.5) * px)[:, None]
        dx, dy = np.minimum(X, W - X), np.minimum(Y, H - Y)
        inn = np.clip((np.minimum(dx, dy) - 0.03) / 0.10, 0, 1)
        big = blur(big * inn, 5)
        # 2. the rim: rounded, its radius wandering; corners rounder than sides
        k = ks[(t * 5 + 3) % len(ks)]
        flip = rng.random() < 0.5
        pic = {a: (v[:, ::-1] if flip and hasattr(v, "ndim") and v.ndim > 1 else v) for a, v in k.items()}
        E = 0.20 * PPM
        rimz = nine(pic["z"], w, h, 52, E)
        ph = rng.uniform(0, 6.28, 8)
        ang = np.arctan2((Y - H / 2) / H, (X - W / 2) / W)
        R = RIM * (1 + 0.28 * np.sin(3 * ang + ph[0]) + 0.2 * np.sin(7 * ang + ph[1]) + 0.12 * np.sin(13 * ang + ph[2]))
        a, b = np.clip(R - dx, 0, None), np.clip(R - dy, 0, None)
        d = np.minimum(np.sqrt(a * a + b * b), R * 0.985)
        rim = -(R - np.sqrt(R * R - d * d))
        dome = lambda q, Q: np.abs(2 * q / Q - 1) ** 2.4
        z = big + rim + np.clip(rimz, -0.09, 0.03) * 0.9 * H - DOME * (dome(X, W) + dome(Y, H)) / 2
        # 3. what the mason broke off: a corner or two, a nick in a side, as plane cuts
        cutm = np.zeros_like(z)
        cuts = []
        for c in range(4):
            if rng.random() < 0.55:
                cx, cy = (0 if c in (0, 3) else W), (0 if c < 2 else H)
                g = rng.uniform(0.25, 1.32)
                nx, ny = math.cos(g) * (1 if cx == 0 else -1), math.sin(g) * (1 if cy == 0 else -1)
                r = rng.uniform(0.07, 0.14) if rng.random() < 0.75 else rng.uniform(0.14, 0.19)
                cuts.append((cx, cy, nx, ny, r, rng.uniform(0.30, 0.62)))
        for c in range(rng.integers(1, 4)):
            side = rng.integers(0, 4)
            f = rng.uniform(0.2, 0.8)
            cx, cy = ((f * W, 0), (W, f * H), (f * W, H), (0, f * H))[side]
            nx, ny = ((0, 1), (-1, 0), (0, -1), (1, 0))[side]
            tw = rng.uniform(-0.35, 0.35)
            nx, ny = nx * math.cos(tw) - ny * math.sin(tw), nx * math.sin(tw) + ny * math.cos(tw)
            cuts.append((cx, cy, nx, ny, rng.uniform(0.045, 0.085), rng.uniform(0.35, 0.7), rng.uniform(0.09, 0.2)))
        rough = nine(blur(fd[(t * 7) % len(fd)]["col"].mean(-1), 2.0), w, h, 60, E) - 1  # breaks are not flat: the limestone's own grain
        for q in cuts:
            cx, cy, nx, ny, r, sl = q[:6]
            v = (X - cx) * nx + (Y - cy) * ny  # distance inwards
            if len(q) > 6:  # a nick is short: it runs out to both sides
                u = (X - cx) * -ny + (Y - cy) * nx
                v = v + (u / q[6]) ** 2 * r
            f = np.maximum((v - r) * sl - 0.012 + rough * 0.05, -0.066 + rough * 0.04)  # it stays above the joint's filling, or nearly
            f = np.where(v < r, f, 9.0)
            cutm = np.maximum(cutm, np.clip((z - f) / 0.012, 0, 1))
            z = np.minimum(z, f)
        z = np.maximum(z, -0.16)
        z = blur(z, 1.1)
        # 4. colour: limestone face, painted worn rim, light on what stands proud, dark in what lies deep
        f = fd[(t * 7 + 2) % len(fd)]
        fc = f["col"][:, ::-1] if rng.random() < 0.5 else f["col"]
        face = nine(fc, w, h, 40, 40 * w / fc.shape[1])
        e = np.clip((np.minimum(dx, dy) - 0.02) / 0.09, 0, 1)[..., None]
        edge = nine(pic["col"], w, h, 52, E)
        g = edge.mean(-1, keepdims=True)
        edge = g + (edge - g) * 0.55
        rel = (1 + (face - 1) * 1.15) ** (0.35 + 0.65 * e) * edge ** (1.0 - 0.35 * e)
        lo = blur(z, 0.016 * PPM)
        cav = np.clip((z - lo) / 0.006, -1.5, 1.5)
        rel = rel * (1 + np.clip(cav, 0, 2) * 0.10 + np.clip(cav, -2, 0) * 0.07)[..., None]
        cm = blur(cutm, 1.5)[..., None]
        rel = rel * (1 - cm) + (rel * 0.35 + 0.65 * np.array([1.09, 1.07, 1.03])) * cm  # a break shows paler, cleaner stone
        # 5. normals: the slopes of all that relief and the two pictures' fine grain
        gy, gx = np.gradient(z, px)
        gy0, gx0 = gy, gx
        fine = lambda q, c: nine(q - blur(q, 7), w, h, c, E if c == 52 else 40 * w / fc.shape[1])
        fl = -1 if flip else 1
        gx = gx + fl * fine(pic["sx"], 52) * 0.9
        gy = gy + fine(pic["sy"], 52) * 0.9
        lum = blur(face.mean(-1), 0.8)
        ly, lx = np.gradient(lum, px)
        gx, gy = gx + lx * 0.011, gy + ly * 0.011  # the limestone's grain as relief: pale = proud
        sheet = lambda a, b, m: (lambda n: n / np.linalg.norm(n, axis=2, keepdims=True))(np.dstack([-a.clip(-m, m), b.clip(-m, m), np.ones_like(a)]))
        nn, ng = sheet(gx, gy, 2.4), sheet(gx - gx0, gy - gy0, 0.9)
        if x + w + 2 * PAD > SX:
            x, y, row = 0, y + row, 0
        assert y + h + 2 * PAD <= SY, "sheet full"
        ps = ((PAD, PAD), (PAD, PAD), (0, 0))
        sl = (slice(y, y + h + 2 * PAD), slice(x, x + w + 2 * PAD))
        col[sl] = np.clip(np.pad(rel, ps, "edge") * 0.5, 0, 1)
        nor[sl] = np.pad(nn, ps, "edge")
        grain[sl] = np.pad(ng, ps, "edge")
        lib.append(
            dict(
                id=i,
                w=W,
                h=H,
                z=resize(z, max(16, w // 4), max(16, h // 4)).astype(np.float32),
                uv=((x + PAD) / SX, 1 - (y + PAD + h) / SY, w / SX, h / SY),
            )
        )
        x += w + 2 * PAD
        row = max(row, h + 2 * PAD)
    print(len(lib), "stones; rows used", y + row, "of", SY)
    Image.fromarray((l2s(col) * 255 + 0.5).clip(0, 255).astype(np.uint8)).save(outfile("lib_col.png"))
    for a, n in ((nor, "lib_nor.png"), (grain, "lib_grain.png")):
        Image.fromarray(((a * 0.5 + 0.5) * 255 + 0.5).clip(0, 255).astype(np.uint8)).save(outfile(n))
    pickle.dump(lib, open(outfile("library.pkl"), "wb"))


if __name__ == "__main__":
    make()

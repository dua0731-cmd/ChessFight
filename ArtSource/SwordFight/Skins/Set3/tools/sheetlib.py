# Sword skins Set3: shared helpers - the concept sheet as arrays, its material classes, and the map from the model's
# front plane (x, z; z 0 pommel .. 1 tip) to sheet pixels.
import bpy, os
import numpy as np
HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SHEET = {"King": "King/B/king_skin3_B2_front.png", "Queen": "Queen/queen_skin3_front.png", "Rook": "Rook/rook_skin3_front.png",
         "Bishop": "Bishop/bishop_skin3_front.png", "Knight": "Knight/knight_skin3_front.png"}
BOTTOM = {"Rook": 1710}                                    # sheet row (from the top) of the pommel's foot where the shadow hides it
SILVER, LACQUER, SHELL, PEARL = 0, 1, 2, 3

def load(path):
    im = bpy.data.images.load(path); w, h = im.size
    px = np.array(im.pixels[:], np.float32).reshape(h, w, 4)[..., :3]; bpy.data.images.remove(im)
    return px                                                       # row 0 = bottom, sRGB values

def blur(a, n):
    a = a.astype(np.float32)
    for _ in range(n):
        for ax in (0, 1): a = (np.roll(a, 1, ax) + 2 * a + np.roll(a, -1, ax)) / 4
    return a

class Sheet:
    def __init__(s, piece):
        s.px = load(os.path.join(HERE, SHEET[piece])); s.h, s.w = s.px.shape[:2]
        ink = s.px.min(2) < 0.86
        # the soft contact shadow under the pommel is light grey and neutral: rows of ink must hold something dark
        dark = s.px.min(2) < 0.62
        rows = np.nonzero(dark.sum(1) >= 2)[0]; s.rb, s.rt = int(rows.min()), int(rows.max())
        rows = np.nonzero(ink.any(1))[0]; s.rt = int(rows.max())
        if piece in BOTTOM: s.rb = s.h - BOTTOM[piece]
        s.sc = float(s.rt - s.rb)
        s.ink = ink; s.l = np.full(s.h, np.nan); s.r = np.full(s.h, np.nan)
        for y in range(s.rb, s.rt + 1):
            c = np.nonzero(ink[y])[0]
            if len(c): s.l[y], s.r[y] = c.min(), c.max() + 1
        mx, mn = s.px.max(2), s.px.min(2); lum = s.px.mean(2)
        sat = (mx - mn)
        red = s.px[..., 0]; cool = np.maximum(s.px[..., 1], s.px[..., 2]) - red
        s.shell = (cool > 0.10) & (sat > 0.12) & (lum > 0.16)
        s.lum = lum
        s.cls = np.where(s.shell, SHELL, np.where(lum < 0.22, LACQUER, SILVER))

def profile(l, r, n=1000):
    """left / right extents resampled on n heights 0..1"""
    z = np.linspace(0, 1, len(l)); ok = ~np.isnan(l); t = (np.arange(n) + 0.5) / n
    return np.interp(t, z[ok], l[ok]), np.interp(t, z[ok], r[ok])

def dtw(a, b, band=60):
    """monotone map: for each index of a the matching index of b (feature vectors per height)"""
    n = len(a); INF = 1e9; D = np.full((n + 1, n + 1), INF); D[0, 0] = 0
    P = np.zeros((n + 1, n + 1), np.int8)
    for i in range(1, n + 1):
        lo, hi = max(1, i - band), min(n, i + band)
        c = np.abs(b[lo - 1:hi] - a[i - 1]).sum(1)
        for j in range(lo, hi + 1):
            o = (D[i - 1, j - 1], D[i - 1, j] + 0.004, D[i, j - 1] + 0.004); k = o.index(min(o))
            D[i, j] = c[j - lo] + o[k]; P[i, j] = k
    i = j = n; acc = np.zeros(n); cnt = np.zeros(n)
    while i > 0 and j > 0:
        acc[i - 1] += j - 1; cnt[i - 1] += 1
        k = P[i, j]
        if k == 0: i -= 1; j -= 1
        elif k == 1: i -= 1
        else: j -= 1
    return acc / np.maximum(cnt, 1)

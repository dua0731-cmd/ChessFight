"""pg_tex: drawn masks for cloth (borders, emblems, carpet figures), made by rule with signed distances in numpy.
A mask is not a photo texture: it only says where the gold thread goes. Row 0 of an array is the bottom of the picture.
"""
import bpy
import math
import numpy as np
from pg_core import smooth_profile


def image(name, arr):
    """arr: (h, w, 3) floats 0..1 -> a packed, non-colour Blender image."""
    h, w = arr.shape[:2]
    old = bpy.data.images.get(name)
    if old is not None:
        bpy.data.images.remove(old)
    img = bpy.data.images.new(name, w, h, alpha=False)
    img.colorspace_settings.name = 'Non-Color'
    rgba = np.concatenate([arr.astype(np.float32), np.ones((h, w, 1), np.float32)], axis=2)
    img.pixels.foreach_set(rgba.ravel())
    try:
        img.pack()
    except Exception:
        pass
    return img


def colour_image(name, arr):
    img = image(name, arr)
    img.colorspace_settings.name = 'sRGB'
    return img


def _stroke(X, Y, pts, radii, per=5):
    """Signed distance to a brush stroke: a soft line through pts whose half-width follows radii."""
    p3 = smooth_profile([(p[0], p[1], r) for p, r in zip(pts, radii)], per=per)
    d = np.full(X.shape, 1e9, dtype=np.float32)
    for i in range(len(p3) - 1):
        x0, y0, r0 = p3[i]
        x1, y1, r1 = p3[i + 1]
        dx, dy = x1 - x0, y1 - y0
        l2 = max(dx * dx + dy * dy, 1e-12)
        t = np.clip(((X - x0) * dx + (Y - y0) * dy) / l2, 0.0, 1.0)
        dist = np.hypot(X - (x0 + t * dx), Y - (y0 + t * dy)) - (r0 + (r1 - r0) * t)
        d = np.minimum(d, dist)
    return d


def fleur(X, Y, cx, cy, h):
    """Signed distance (metres) to a fleur-de-lis of height h centred at (cx, cy)."""
    ex = (X - cx) / h
    ey = (Y - cy) / h + 0.5
    d = _stroke(ex, ey, [(0, 0.41), (0, 0.55), (0, 0.72), (0, 0.88), (0, 1.0)], [0.060, 0.115, 0.118, 0.062, 0.0])
    for s in (-1, 1):
        d = np.minimum(d, _stroke(ex, ey, [(s * 0.06, 0.41), (s * 0.17, 0.60), (s * 0.31, 0.71), (s * 0.41, 0.62), (s * 0.39, 0.49), (s * 0.31, 0.45)],
                                  [0.030, 0.072, 0.082, 0.064, 0.036, 0.0]))
        d = np.minimum(d, _stroke(ex, ey, [(s * 0.05, 0.31), (s * 0.15, 0.20), (s * 0.24, 0.08)], [0.036, 0.046, 0.0]))
    d = np.minimum(d, _stroke(ex, ey, [(-0.17, 0.365), (0.17, 0.365)], [0.042, 0.042], per=1))
    d = np.minimum(d, _stroke(ex, ey, [(0, 0.33), (0, 0.19), (0, 0.0)], [0.055, 0.070, 0.0]))
    return d * h


def chess_king(X, Y, cx, cy, h):
    """Signed distance to a chess king's outline (cross, head, collar, body, base) of height h."""
    ex = (X - cx) / h
    ey = (Y - cy) / h + 0.5
    d = _stroke(ex, ey, [(0, 0.80), (0, 1.0)], [0.028, 0.028], per=1)
    d = np.minimum(d, _stroke(ex, ey, [(-0.08, 0.92), (0.08, 0.92)], [0.028, 0.028], per=1))
    d = np.minimum(d, _stroke(ex, ey, [(0, 0.60), (0, 0.70), (0, 0.78)], [0.10, 0.15, 0.11]))
    d = np.minimum(d, _stroke(ex, ey, [(-0.13, 0.555), (0.13, 0.555)], [0.035, 0.035], per=1))
    d = np.minimum(d, _stroke(ex, ey, [(0, 0.50), (0, 0.34), (0, 0.18)], [0.085, 0.10, 0.17]))
    d = np.minimum(d, _stroke(ex, ey, [(-0.19, 0.11), (0.19, 0.11)], [0.05, 0.05], per=1))
    d = np.minimum(d, _stroke(ex, ey, [(-0.25, 0.035), (0.25, 0.035)], [0.035, 0.035], per=1))
    return d * h


EMBLEMS = {'fleur': fleur, 'king': chess_king}


def _aa(d, ppm):
    return np.clip(0.5 - d * ppm, 0.0, 1.0)


def _convex_inside(X, Y, poly):
    """Distance to the nearest edge for points inside a convex outline given counter-clockwise (negative outside)."""
    d = np.full(X.shape, 1e9, dtype=np.float32)
    n = len(poly)
    for i in range(n):
        (x0, y0), (x1, y1) = poly[i], poly[(i + 1) % n]
        dx, dy = x1 - x0, y1 - y0
        ln = math.hypot(dx, dy)
        d = np.minimum(d, ((X - x0) * (-dy) + (Y - y0) * dx) / ln)
    return d


def banner_mask(name, w, length, tip, emblem='fleur', emblem_h=0.62, emblem_y=None, inset=0.045, band=0.05, ppm=380,
                top_open=False, line=0.0):
    """Mask for a hanging banner w wide, `length` long with a pointed foot `tip` deep: a gold band that follows the
    outline and an emblem. UV on the cloth is planar: u = x / w + 0.5, v = height above the tip / (length + tip)."""
    H = length + tip
    pw, ph = int(w * ppm), int(H * ppm)
    X, Y = np.meshgrid((np.arange(pw) + 0.5) / pw * w - w / 2, (np.arange(ph) + 0.5) / ph * H)
    top = H + (1.0 if top_open else 0.0)
    poly = [(-w / 2, top), (-w / 2, tip), (0.0, 0.0), (w / 2, tip), (w / 2, top)] if tip > 1e-6 else \
        [(-w / 2, top), (-w / 2, 0.0), (w / 2, 0.0), (w / 2, top)]
    d = _convex_inside(X.astype(np.float32), Y.astype(np.float32), poly)
    gold = _aa(inset - d, ppm) * _aa(d - inset - band, ppm)
    if line > 0:
        gold = np.maximum(gold, _aa(inset + band + line * 1.6 - d, ppm) * _aa(d - inset - band - line * 2.6, ppm))
    if emblem:
        cy = emblem_y if emblem_y is not None else tip + length * 0.52
        gold = np.maximum(gold, _aa(EMBLEMS[emblem](X.astype(np.float32), Y.astype(np.float32), 0.0, cy, emblem_h), ppm))
    arr = np.zeros((ph, pw, 3), dtype=np.float32)
    arr[..., 0] = gold
    return image(name, arr)


def carpet_mask(name, w, l, inset=0.16, band=0.07, inner=0.42, line=0.035, star=0.085, pitch=0.9, ppm=160, emblem=None, emblem_h=1.3):
    """Mask for a carpet w by l: a gold band near the edge, a thin second line further in and four-point stars in
    the lane between them. UV: u = x / w + 0.5, v = y / l + 0.5."""
    pw, ph = int(w * ppm), int(l * ppm)
    X, Y = np.meshgrid((np.arange(pw) + 0.5) / pw * w - w / 2, (np.arange(ph) + 0.5) / ph * l - l / 2)
    X, Y = X.astype(np.float32), Y.astype(np.float32)
    d = np.minimum(w / 2 - np.abs(X), l / 2 - np.abs(Y))
    gold = _aa(inset - d, ppm) * _aa(d - inset - band, ppm)
    gold = np.maximum(gold, _aa(inner - d, ppm) * _aa(d - inner - line, ppm))
    lane = (inset + band + inner) / 2

    def stars(n, fixed, along_x):
        g = np.zeros_like(X)
        for k in range(n):
            c = -((n - 1) / 2) * pitch_k + k * pitch_k
            for sgn in (-1, 1):
                sx, sy = (c, sgn * fixed) if along_x else (sgn * fixed, c)
                a = np.sqrt(np.abs(X - sx) / star) + np.sqrt(np.abs(Y - sy) / star)
                g = np.maximum(g, np.clip((1.0 - a) * star * ppm * 0.9 + 0.5, 0.0, 1.0))
        return g
    span_x, span_y = w - 2 * lane, l - 2 * lane
    nx = max(1, int(round(span_x / pitch)))
    pitch_k = span_x / nx
    gold = np.maximum(gold, stars(nx + 1, l / 2 - lane, True))
    ny = max(1, int(round(span_y / pitch)))
    pitch_k = span_y / ny
    gold = np.maximum(gold, stars(ny + 1, w / 2 - lane, False))
    if emblem:                                             # a centre figure in a diamond frame
        gold = np.maximum(gold, _aa(EMBLEMS[emblem](X, Y, 0.0, 0.0, emblem_h), ppm))
        dia = (np.abs(X) + np.abs(Y)) / 1.41421 - emblem_h * 0.72
        gold = np.maximum(gold, _aa(np.abs(dia) - 0.022, ppm))
        gold = np.maximum(gold, _aa(np.abs(dia - 0.09) - 0.009, ppm))
    arr = np.zeros((ph, pw, 3), dtype=np.float32)
    arr[..., 0] = np.clip(gold, 0, 1)
    return image(name, arr)


def sky_card(name, w=1536, h=768, top='#74bbf5', low='#e9f3fc', horizon=0.2, seed=3):
    """What the windows look out on, drawn by rule: a graded sky, a few broad clouds, pale far hills, castle towers
    in three depths of haze and soft treetops below the horizon. Row 0 is the bottom; `horizon` is the height of
    the eye line on the card (0..1)."""
    import random
    r = random.Random(seed)
    X, Y = np.meshgrid((np.arange(w) + 0.5) / w, (np.arange(h) + 0.5) / h)
    X, Y = X.astype(np.float32), Y.astype(np.float32)
    asp = w / h

    def rgb(hexc):
        hx = hexc.lstrip('#')
        return np.array([int(hx[i:i + 2], 16) / 255.0 for i in (0, 2, 4)], dtype=np.float32)

    def over(arr, colour, alpha):
        a = np.clip(alpha, 0, 1)[..., None]
        return arr * (1 - a) + colour * a
    t = np.clip((Y - horizon) / (1 - horizon), 0, 1)[..., None] ** 0.8
    arr = rgb(low) * (1 - t) + rgb(top) * t
    for _ in range(16):                                       # clouds: lumps of circles on a flat base
        cx, cy, sz = r.uniform(0, 1), r.uniform(horizon + 0.13, 0.9), r.uniform(0.02, 0.045)
        d = np.full(X.shape, 1e9, dtype=np.float32)
        for k in range(6):
            ox = cx + (k - 2.5) * sz * 0.8
            rr = sz * (0.5 + 0.5 * math.sin(math.pi * (k + 0.5) / 6)) * r.uniform(0.85, 1.15)
            d = np.minimum(d, np.hypot((X - ox) * asp, (Y - cy - rr * 0.45)) - rr)
        d = np.maximum(d, cy - Y)
        shade = np.clip((Y - cy) / (sz * 1.2), 0, 1)[..., None]
        arr = over(arr, rgb('#e6eefb') * (1 - shade) + rgb('#ffffff') * shade, (0.5 - d * 140) * 0.95)
    hills = horizon + 0.035 + 0.02 * np.sin(X * 11.0 + 1.3) + 0.012 * np.sin(X * 27.0 + 0.4)
    arr = over(arr, rgb('#cdd6f2'), (hills - Y) * 400)
    layers = [('#ddd3ec', '#cfc2e4', 0.035, 0.06, 10), ('#d0c3e6', '#bfafdc', 0.05, 0.085, 8), ('#c4b4da', '#b09fd0', 0.065, 0.105, 6)]
    for (wall, roof, h0, h1, count) in layers:
        for _ in range(count):
            cx = r.uniform(0.02, 0.98)
            tw = r.uniform(0.010, 0.019)
            th = horizon + r.uniform(h0, h1)
            body = (np.abs(X - cx) < tw) & (Y < th) & (Y > horizon - 0.02)
            crown = (np.abs(X - cx) < tw * 1.25) & (Y < th) & (Y > th - 0.022)
            rh = tw * asp * r.uniform(1.3, 2.0)
            roof_m = (Y >= th) & (Y < th + rh) & (np.abs(X - cx) < tw * 1.3 * (1 - (Y - th) / rh))
            arr = over(arr, rgb(wall), (body | crown).astype(np.float32))
            arr = over(arr, rgb(roof), roof_m.astype(np.float32))
            if r.random() < 0.7:                              # a curtain wall to the next tower
                ww = r.uniform(0.04, 0.09)
                wh = horizon + (th - horizon) * r.uniform(0.35, 0.55)
                arr = over(arr, rgb(wall), ((X > cx) & (X < cx + ww) & (Y < wh) & (Y > horizon - 0.02)).astype(np.float32))
    for (col_, base, amp, freq, ph) in (('#b9dcae', horizon + 0.012, 0.016, 34.0, 0.0), ('#9fd093', horizon - 0.03, 0.02, 21.0, 1.7),
                                        ('#8cc682', horizon - 0.09, 0.02, 13.0, 0.6)):
        edge = base + amp * np.abs(np.sin(X * freq + ph)) + amp * 0.5 * np.abs(np.sin(X * freq * 2.3 + ph * 2))
        arr = over(arr, rgb(col_), (edge - Y) * 500)
    for (col_, base, rad, count) in (('#c3deb2', horizon + 0.012, 0.018, 30), ('#aed39a', horizon - 0.006, 0.024, 22)):
        d = np.full(X.shape, 1e9, dtype=np.float32)          # round tree crowns in front of the towers
        for _ in range(count):
            cx, rr = r.uniform(0, 1), rad * r.uniform(0.7, 1.25)
            d = np.minimum(d, np.hypot((X - cx) * asp, Y - base - rr * 0.3) - rr)
            d = np.minimum(d, np.hypot((X - cx - rr * 0.6 / asp) * asp, Y - base) - rr * 0.75)
        arr = over(arr, rgb(col_), 0.5 - d * 300)
        arr = over(arr, rgb(col_), (base - Y) * 400)
    hz = np.clip(1 - np.abs(Y - horizon) / 0.16, 0, 1)[..., None] * 0.2
    arr = arr * (1 - hz) + rgb('#f4eef6') * hz
    return colour_image(name, np.clip(arr, 0, 1))

# Sword skins Set3: what the sheet does not show - the sides. The sheet's own ornaments are set again on the left and
# right (place), and the rook's roof gets real hipped ends (roof_end). Sheet pixels: x from the axis, rows from the top.
import numpy as np

def smooth1(a, s):
    k = np.exp(-0.5 * (np.arange(-3 * s, 3 * s + 1) / s) ** 2); k /= k.sum(); return np.convolve(np.pad(a.astype(float), 3 * s, mode="edge"), k, "valid")

def body_x(hm, y, r, side, S, ax):
    """how far out (sheet pixels from the axis) a relief reaches at half depth |y| and row r: its real surface seen from the side"""
    x0, y0, H = hm; h, w = H.shape; fi = np.clip(S.h - r - y0 - 0.75, 0, h - 1.001); i0 = fi.astype(int); out = 0.0; y = np.maximum(np.abs(y), 1.5)      # (0 would also be true beside the piece)
    for i, wt in ((i0, 1 - (fi - i0)), (i0 + 1, fi - i0)):
        P = H[i] if side > 0 else H[i][:, ::-1]; m = P >= y[:, None]; j = w - 1 - np.argmax(m[:, ::-1], 1); none = ~m.any(1); j[none] = P[none].argmax(1); j1 = np.minimum(j + 1, w - 1); n = np.arange(len(y)); d = P[n, j] - P[n, j1]
        q = j + np.where(none, 0, np.clip((P[n, j] - y) / np.maximum(d, 1e-3), 0, 1)); xx = x0 + 0.75 + (q if side > 0 else w - 1 - q); out = out + wt * (xx - ax if side > 0 else ax - xx)
    return out

def place(v, q, S, ax, sp, smask=None, hms=None, own=None):
    """v = (sheet x, height, row from the bottom) of a relief cut from the sheet, q its faces. sp: s (scale), hk (height kept),
    lift, c (centre x, row), src (x0, x1, row0, row1: only this part), circ (only inside this circle), shell (only the shell),
    pct (height counted from this percentile), hp (sigma: only the fine relief, the large form is the body's), to [(row,
    mirrored, side +1 / -1)], ground: base (half width or None = the sheet's own outline, half depth or its ratio, power) of a
    grip | on (name of the relief it stands on) | plane (x). Yields (x, y, row from the top, source x, source row, faces)."""
    x, h, r = v[:, 0], v[:, 1].copy(), S.h - v[:, 2]; k = np.ones(len(v), bool); s, hk = sp.get("s", 1.0), sp.get("hk", 0.12); cx, cr = sp["c"]; lift = sp.get("lift", 0.12)
    if "hp" in sp: x0, y0, H = own; B = gb2(H, sp["hp"]); j, i = np.clip(np.rint(x - x0 - .75).astype(int), 0, H.shape[1] - 1), np.clip(np.rint(v[:, 2] - y0 - .75).astype(int), 0, H.shape[0] - 1); h = np.clip(H[i, j] - B[i, j], -1.0, 3.0)
    if "circ" in sp: k &= np.hypot(x - sp["circ"][0], r - sp["circ"][1]) < sp["circ"][2]
    if "src" in sp: a, b, c, d = sp["src"]; k &= (x > a) & (x < b) & (r > c) & (r < d)
    if sp.get("shell"): k &= smask[np.clip((v[:, 2] * 2).astype(int), 0, smask.shape[0] - 1), np.clip((x * 2).astype(int), 0, smask.shape[1] - 1)]
    q = q[k[q].all(1)]; ix, t = np.unique(q, return_inverse=True); t = t.reshape(-1, q.shape[1]); x, h, r = x[ix], h[ix], r[ix]
    if "pct" in sp: h = np.maximum(h - np.percentile(h, sp["pct"]), 0)
    for row, flip, side in sp["to"]:
        y = s * sp.get("wy", 1.0) * (x - cx) * (-1 if flip else 1); rr = row + s * (r - cr); i = np.arange(S.h)
        if "base" in sp:
            a, b, p = sp["base"]; O = smooth1((S.r - S.l) / 2.0, 3); a = np.interp(S.h - rr, i, O) if a is None else np.interp(rr, *np.array(a, float).T) if isinstance(a, list) else a; b = b * a if b <= 1.5 else b
            X = a * np.maximum(1 - np.abs(y / b) ** p, 0) ** (1 / p)
        elif "on" in sp:
            X = hms(sp["on"])(y, rr, side); bad = np.isnan(X)
            if bad.any(): ok = ~bad[t].any(1); t = t[ok]; X = np.where(bad, 0, X)
        else: X = np.full(len(y), float(sp["plane"]))
        X = X + lift + hk * h; yield side * X + sp.get("dx", 0.0), side * y, S.h - rr, x, S.h - r, (t[:, ::-1] if flip else t)

def gb2(a, s):
    """gaussian blur of a map, both ways"""
    k = np.exp(-0.5 * (np.arange(-3 * int(s), 3 * int(s) + 1) / s) ** 2); k /= k.sum(); n = len(k) // 2
    for ax in (0, 1): a = np.apply_along_axis(lambda q: np.convolve(np.pad(q, n, mode="edge"), k, "valid"), ax, a)
    return a

HIP = np.array([(146, 966, 38), (160, 976, 43), (180, 989, 53), (200, 996, 62), (215, 997, 66), (230, 997, 74), (240, 994, 82), (250, 989, 88), (258, 984, 92), (264, 983, 94)], float)    # x, row, half depth of the front roof's edge
def roof_cull(x, h, r, top):
    """the front relief keeps only what is its own slope: the walls that closed its ends make room for the side slope. top =
    the relief's local height. Returns (vertices to keep, heights: a cut wall ends flat on the smooth outline)"""
    h = np.where(r < 961, np.minimum(h, 36), h); x = np.abs(x); a = (x > 148) & (r < 1029); b = (x > 190) & (r >= 1041) & (r < 1089); fl = np.where(a, top - 16, np.where(b, 26, -1e9))
    d = (r >= 1029) & (r < 1089) & (x > np.where(r < 1066, 205, 212)); return (a | (h >= fl)) & ~d, np.maximum(h, fl), d    # d: the eaves' brackets are clean steps of their own
def roof_end(nt=70, ns=360, pitch=17.0, rad=5.4):
    """the hipped end of the tiled roof (+x side): ribs, tile ends, hip ridges, soffit. Returns v (x, y, row), faces, tone"""
    V, F, T = [], [], []; n0 = 0
    def grid(P, tone):
        nonlocal n0
        a, b = P.shape[:2]; i, j = np.meshgrid(np.arange(a - 1), np.arange(b - 1), indexing="ij"); k = (i * b + j).ravel() + n0
        V.append(P.reshape(-1, 3)); F.append(np.stack([k, k + b, k + b + 1, k + 1], 1)); T.append(np.broadcast_to(tone, (a, b)).ravel()); n0 += a * b
    def surf(t, s):
        x = 146 + t * (103 + 13 * np.abs(s) ** 3); yh = np.interp(x, HIP[:, 0], HIP[:, 2]); return x, s * yh, np.interp(x, HIP[:, 0], smooth1(HIP[:, 1], 1)) + 1.0 + 4.0 * np.abs(s) ** 6 + 31 * t ** 1.4 * (1 - np.abs(s) ** 2.4) + 6.0 * np.clip(1 - t / .12, 0, 1)
    t, s = np.meshgrid(np.linspace(0, 1, nt), np.linspace(-1, 1, ns), indexing="ij"); x, y, r = surf(t, s); d = np.abs((y + pitch / 2) % pitch - pitch / 2)
    b = np.sqrt(np.maximum(rad ** 2 - d ** 2, 0)); tone = np.where(d < rad, 1.10 - 0.95 * (d / rad) ** 3, 0.16 + 0.34 * np.clip((d - rad) / 3, 0, 1)) * (0.72 + 0.40 * np.sin(np.pi * np.clip(t, 0, 1)) ** 2); grid(np.stack([x + 0.35 * b, y, r - 0.85 * b], -1), tone)
    e = np.linspace(-1, 1, ns); x, y, r = surf(np.ones(ns), e); L = [(1.5, 0), (1.5, 7), (-3, 9.5)]                      # the eave's edge and the soffit back to the wall
    grid(np.stack([np.stack([x + a, y, r + c], -1) for a, c in L] + [np.stack([np.full(ns, 208.0), y * 0.62, np.full(ns, 1047.0)], -1)]), np.array([0.62, 0.50, 0.22, 0.10])[:, None])
    a, b_ = np.meshgrid(np.linspace(0, np.pi / 2, 9), np.linspace(0, 2 * np.pi, 29), indexing="ij")                    # round tile ends
    for k in range(-5, 6):
        yk = k * pitch; q = np.argmin(np.abs(y - yk))
        if abs(y[q] - yk) < 2: grid(np.stack([x[q] + 1 + 3.2 * np.cos(a), yk + 6.8 * np.sin(a) * np.cos(b_), r[q] + 1.5 - 6.8 * np.sin(a) * np.sin(b_)], -1), 1.1 - 0.85 * np.sin(a) ** 4)
    u = np.linspace(0.02, 1.0, 50); th = np.linspace(0, 2 * np.pi, 17)                                                  # ridges along both hips
    for sg in (-1, 1):
        x, y, r = surf(u, np.full(50, 0.985 * sg)); rr = 4.6 * np.sqrt(np.clip((1.02 - u) / 0.06, 0.05, 1))
        P = np.stack([x[:, None] - 1 + 0 * th, y[:, None] - sg * 3 + rr[:, None] * np.cos(th), r[:, None] + 2.5 - rr[:, None] * np.sin(th)], -1); grid(P if sg > 0 else P[:, ::-1], 0.9)
    return np.vstack(V), np.vstack(F), np.concatenate(T)

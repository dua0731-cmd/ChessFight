# Sword skins Set2, step 1: the Tripo hilt moved onto the sheets. The model's front, back and side pictures are registered
# to the three sheets (tools/register.py), the vertices follow, twice. The blade is not touched here: it is cut anew.
#   python tools/warp.py <Piece>      work/stage1.npz -> work/warp.npz  (about a minute)
# The front sheet leads: the outline and everything before the middle follow it, only the back's own relief follows the back.
# Afterwards the model stands in the sheet's own space: x 0 = the grip's axis, z = (row - pommel end) / sword length.
import sys, os, time
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from register import *
# the hilt's top (everything above belongs to the blade) and the parts of the first pass that are dropped before fitting
TOP = {"Queen": 0.47, "Rook": 0.60, "King": 0.51, "Bishop": 0.53, "Knight": 0.37}
AXIS = {"Queen": (.13, .24), "Rook": (.24, .30), "King": (.13, .26), "Bishop": (.10, .20), "Knight": (.14, .25)}

def axis(P, V, z=None):
    a, b = AXIS[P]; q = (V[:, 2] > a) & (V[:, 2] < b); q &= np.abs(V[:, 0] - np.median(V[q, 0])) < .06; return (V[q, 0].min() + V[q, 0].max()) / 2, (V[q, 1].min() + V[q, 1].max()) / 2
class Win(Sheet):
    """a sheet cut down to the hilt (rows 0 .. top, columns round the ink)"""
    def __init__(s, P, v, top):
        super().__init__(P, v); r1 = int(s.rb + top * s.sc) + 24; c = np.nonzero(s.ink[:r1].any(0))[0]; a, b = max(c.min() - 40, 0), min(c.max() + 41, s.w); r0 = max(s.rb - 30, 0)
        s.off = (r0, a); s.px, s.bg, s.ink, s.lum = (k[r0:r1, a:b].copy() for k in (s.px, s.bg, s.ink, s.lum)); s.h, s.w = s.px.shape[:2]; s.cx -= a; s.rb -= r0; s.rt -= r0
def shift(S, V, T, K, levels, R, win, smooth):
    m, e, al, p, dep = features(S, V, T, K, (0, 0)); Fm, Fs = stack(m, e, al), stack(S.px, edges(S.px, S.ink), S.ink); wgt = np.clip(gb((al | S.ink).astype(np.float32), 4) * 2, 0, 1)
    d = flow(Fm, Fs, wgt, levels, R, win, smooth); y, x = np.mgrid[0:S.h, 0:S.w]
    a, b = (S.ink ^ al).sum(), ((sample(S.ink.astype(np.float32), y + d[..., 0], x + d[..., 1]) > .5) ^ al).sum(); return d, a, b, al.sum()
def at(S, d, V): c, r, _ = project(S, V, (0, 0)); return sample(d, r - .5, c - .5) / S.sc          # (dz, du) in sword lengths
def silhouette(S, V, T):
    """front-most and back-most y of the model for every row of the side sheet"""
    c, r, _ = project(S, V, (0, 0)); lo, hi = np.full(S.h, np.inf), np.full(S.h, -np.inf); a, b = r[T], c[T]
    for i in range(3):
        for f in np.linspace(0, 1, 5)[:-1]:
            rr = np.clip((a[:, i] * (1 - f) + a[:, (i + 1) % 3] * f).astype(int), 0, S.h - 1); cc = b[:, i] * (1 - f) + b[:, (i + 1) % 3] * f; np.minimum.at(lo, rr, cc); np.maximum.at(hi, rr, cc)
    return (lo - S.cx) / S.sc, (hi - S.cx) / S.sc
def ink_sides(S):
    lo, hi = np.full(S.h, np.nan), np.full(S.h, np.nan)
    for r in range(S.h):
        c = np.nonzero(S.ink[r])[0]
        if len(c): lo[r], hi[r] = (c.min() - S.cx) / S.sc, (c.max() + 1 - S.cx) / S.sc
    return lo, hi
def run(P):
    t0 = time.time(); D = np.load(os.path.join(HERE, P, "work", "stage1.npz")); V, T, K = D["V"].astype(np.float64), D["T"], D["K"]; g = axis(P, V); V[:, 0] -= g[0]; V[:, 1] -= g[1]
    S = {v: Win(P, v, TOP[P]) for v in VIEWS}; q = V[T][:, :, 2].min(1) < TOP[P] + .03; Tq, Kq = T[q], K[q]
    for it, (lv, R, wn, sm) in enumerate((((3, 2, 1), (4, 3, 2), (5, 6, 7), (5, 7, 8)), ((1,), (2,), (6,), (8,)))):
        o = {}
        for v in ("front", "back"): o[v], a, b, n = shift(S[v], V, Tq, Kq, lv, R, wn, sm); print(f"{P} {it} {v}: outline off {a} -> {b} of {n} px  {time.time() - t0:.0f}s", flush=True)
        f, b = at(S["front"], o["front"], V), at(S["back"], o["back"], V); t = np.clip(V[:, 1] / .020, 0, 1); t = (t * t * (3 - 2 * t))[:, None]
        dz = f[:, :1] * (1 - t) + b[:, :1] * t; dx = f[:, 1:] * (1 - t) - b[:, 1:] * t; V[:, 0] += dx[:, 0]; V[:, 2] += dz[:, 0]
        # the depth: rows of the side picture brought to the side sheet's rows, then its front and back edge
        Q = S["side"]; d, a, b, n = shift(Q, V, Tq, Kq, lv, R, wn, sm); lo, hi = silhouette(Q, V, Tq); sl, sh = ink_sides(Q); r = np.arange(Q.h); al = np.isfinite(lo) & (hi > lo)
        up = np.zeros(Q.h); w = np.zeros(Q.h)
        c = np.clip((Q.cx + (np.where(al, lo, 0) + np.where(al, hi, 0)) / 2 * Q.sc).astype(int), 0, Q.w - 1); up[al] = np.median(np.stack([d[r[al], np.clip(c[al] + k, 0, Q.w - 1), 0] for k in range(-12, 13, 4)]), 0); up = gb(up[:, None], 6)[:, 0]
        ok = al & np.isfinite(np.interp(r + up, r, sl)); k = {}
        for nm, m_, s_ in (("lo", lo, sl), ("hi", hi, sh)):
            t_ = np.interp(r + up, r[np.isfinite(s_)], s_[np.isfinite(s_)]); q_ = np.where(ok, np.clip(t_ / np.where(np.abs(m_) > .004, m_, np.sign(m_ + 1e-9) * .004), .45, 1.6), 1.0); q_[~ok] = np.interp(r[~ok], r[ok], q_[ok]); k[nm] = gb(q_[:, None], 4 if it == 0 else 3)[:, 0]
        rr = Q.rb + V[:, 2] * Q.sc - .5; h = V[:, 2] < TOP[P] + .02; kk = np.where(V[:, 1] < 0, np.interp(rr, r, k["lo"]), np.interp(rr, r, k["hi"])); V[h, 1] *= kk[h]
        print(f"{P} {it} side: outline off {a} -> {b} of {n} px, depth x{np.median(k['lo'][ok]):.2f} / x{np.median(k['hi'][ok]):.2f}  {time.time() - t0:.0f}s", flush=True)
    np.savez(os.path.join(HERE, P, "work", "warp.npz"), V=V.astype(np.float32), g=np.array(g)); print(f"{P} done {time.time() - t0:.0f}s")
if __name__ == "__main__":
    for P in sys.argv[1:]: run(P)

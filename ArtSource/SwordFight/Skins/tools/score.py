# Sword skins Set1: numbers of a render laid on the sheet. score(S, view, colour, coverage): 'in' = inside both outlines
# (Set3's CAL number), 'all' = with everything outside one of them too, 'edge' = rows whose outline is off by > 1.5 px.
import numpy as np
from field import *
from sheet import background
TARGET = {"f": "F", "b": "B", "s": "S", "l": "L"}
def masks(S, d, holes=()):
    T = getattr(S, TARGET[d]); bg = background(T, .93, holes); bg[S.foot + 1:] = True; return T, bg
def score(S, d, C, A, holes=(), skip=None):
    T, bg = masks(S, d, holes); A = A.copy(); lin = lambda a: np.clip(a, 0, 1) ** 2.2
    if skip is not None: bg = bg | skip; A[skip] = 0
    ok = (edt(~bg, 4) > 1.2) & (A > .98); w = blur(ok.astype(np.float32), 1); sm = lambda a: np.dstack([blur(lin(a)[..., i] * ok, 1) / np.maximum(w, 1e-4) for i in range(3)]) ** (1 / 2.2)
    dv = np.abs(sm(T) - sm(C)).mean(2)[ok]; al = ~bg | (A > .5); T2 = np.where(bg[..., None], 1, T); C2 = C.copy(); C2[S.foot + 1:] = 1; b3 = lambda a: np.dstack([blur(a[..., i], 1) for i in range(3)]); da = np.abs(b3(T2) - b3(C2)).mean(2)[al]
    n = bad = 0
    for y in range(S.tip + 2, S.foot - 1):
        a, b = np.nonzero(~bg[y])[0], np.nonzero(A[y] > .5)[0]
        if len(a) and len(b): n += 2; bad += int(abs(a[0] - b[0]) > 1.5) + int(abs(a[-1] - b[-1]) > 1.5)
        elif len(a): n += 2; bad += 2
    return dict(mean=float(dv.mean()), over=float((dv > .15).mean() * 100), all=float(da.mean()), allover=float((da > .15).mean() * 100), edge=100 * bad / max(n, 1), cover=float(ok.sum() / max((~bg).sum(), 1)))
def line(P, d, q): return f"SCORE {P} {d} in {q['mean']:.4f} >.15 {q['over']:.1f}% | all {q['all']:.4f} >.15 {q['allover']:.1f}% | outline off {q['edge']:.0f}% of rows"
def worst(S, d, C, A, holes=(), n=6, bh=48, bw=40):
    """where the difference sits: the blocks (rows, columns) that add the most, with their share of the whole"""
    T, bg = masks(S, d, holes); al = ~bg | (A > .5); b3 = lambda a: np.dstack([blur(a[..., i], 1) for i in range(3)]); C2 = C.copy(); C2[S.foot + 1:] = 1; e = np.abs(b3(np.where(bg[..., None], 1, T)) - b3(C2)).mean(2) * al; h, w = e.shape[0] // bh, e.shape[1] // bw; q = e[:h * bh, :w * bw].reshape(h, bh, w, bw).sum((1, 3)); t = q.sum(); o = np.argsort(-q.ravel())[:n]
    return ", ".join(f"r{i // w * bh}-{i // w * bh + bh} c{i % w * bw}-{i % w * bw + bw} {q.ravel()[i] / t * 100:.0f}%" for i in o)

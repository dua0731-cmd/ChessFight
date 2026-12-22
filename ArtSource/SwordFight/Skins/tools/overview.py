# overview_set1.png: top row the front sheet and the model side by side for the five pieces, bottom row the side sheet and the
# model and the hilt from the front right. Reads what paint_skin.py left (<Piece>/check, <Piece>/work/shots.npz). Plain Python, no Blender:
# "<Blender>/5.2/python/bin/python.exe" -X utf8 tools/overview.py
import importlib, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sheet import Sheet, load, save, HERE
from field import samp
ORDER = ("King", "Queen", "Rook", "Bishop", "Knight"); H0, H1 = 1000, 760
top, low = [], []
def resize(a, H):
    h, w = a.shape[:2]; W = max(1, round(w * H / h)); n = max(1, int(np.ceil(h / H))); X, Y = np.meshgrid((np.arange(W * n) + .5) * w / (W * n), (np.arange(H * n) + .5) * h / (H * n)); return samp(a, X, Y).reshape(H, n, W, n, 3).mean((1, 3))
for P in ORDER:
    m = importlib.import_module(P.lower()); S = Sheet(P, m.CFG); d = np.load(os.path.join(S.work, "shots.npz")); z = getattr(m, "CHECK", dict(half=230, side=64, hilt=880)); r0, r1 = max(S.tip - 12, 0), min(S.foot + 14, S.h); cut = lambda a, c, h: a[:, max(int(c - h), 0):int(c + h)]
    f, s = (d[k][..., :3].astype(np.float32) / 255 for k in "FS"); top.append([resize(cut(a[r0:r1], S.axis, z["half"]), H0) for a in (S.F, f)]); g = load(os.path.join(HERE, P, "check", "angle.png")); a, b = [int(1000 * w / h) for w, h in ((z["half"] * 1.9 / S.sc, 1.04), (z["half"] * 1.9 / S.sc, (S.foot - z["hilt"]) / S.sc + .09))]
    low.append([resize(cut(a_[z["hilt"] - 40:r1], S.sx, z["side"] + 6), H1) for a_ in (S.S, s)] + [resize(g[:, a:a + b], H1)])
def lay(rows, H):
    c = [np.concatenate([np.pad(q, ((0, 0), (0, 8), (0, 0)), constant_values=1) for q in r], 1) for r in rows]; return c
A, B = lay(top, H0), lay(low, H1); W = [max(a.shape[1], b.shape[1]) + 26 for a, b in zip(A, B)]
fit = lambda q, w: np.pad(q, ((0, 24), ((w - q.shape[1]) // 2, w - q.shape[1] - (w - q.shape[1]) // 2), (0, 0)), constant_values=1)
o = np.concatenate([np.concatenate([fit(q, w) for q, w in zip(r, W)], 1) for r in (A, B)], 0); save(os.path.join(HERE, "overview_set1.png"), o); print("overview", o.shape)

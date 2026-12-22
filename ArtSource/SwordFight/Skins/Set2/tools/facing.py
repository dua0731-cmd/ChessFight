# Sword skins Set2: faces turned inside out would be holes in the game (back faces are not drawn). Looks at the assembled
# model from six sides and lists the parts whose nearest surface shows its back.   python tools/facing.py [Pieces]
import sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sheetlib import HERE, PIECES
def look(V, T, a, sg, px=450):
    """nearest triangle at each picture point, seen along axis a from its low (sg 1) or high (-1) end"""
    b, c = [i for i in range(3) if i != a]; P = V[T]; n = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]); n /= np.maximum(np.linalg.norm(n, axis=1), 1e-12)[:, None]; f = -n[:, a] * sg
    lo = V.min(0); k = px / (V.max(0) - lo).max(); q, t = P.mean(1), np.arange(len(T)); big = np.nonzero((P.max(1) - P.min(1)).max(1) * k > 1.5)[0]      # long triangles (caps) are sampled all over
    g = [(i / 24, j / 24) for i in range(25) for j in range(25 - i)]; u = np.array([(1 - x - y, x, y) for x, y in g]); q = np.concatenate([q, np.einsum("sk,tkd->tsd", u, P[big]).reshape(-1, 3)]); t = np.concatenate([t, np.repeat(big, len(u))])
    i = ((q[:, b] - lo[b]) * k).astype(int) * (px + 1) + ((q[:, c] - lo[c]) * k).astype(int); s = np.argsort(-q[:, a] * sg, kind="stable"); w = np.full((px + 1) ** 2, -1); w[i[s]] = t[s]; w = w[w >= 0]; return w, f[w]
if __name__ == "__main__":
    for P in sys.argv[1:] or PIECES:
        D = np.load(os.path.join(HERE, P, "work", "fit.npz")); V, T, K = D["V"].astype(np.float64), D["T"], D["K"]; out = []
        for a, sg, name in ((1, 1, "front"), (1, -1, "back"), (0, -1, "right"), (0, 1, "left"), (2, 1, "below"), (2, -1, "above")):
            w, f = look(V, T, a, sg); k = K[T[w, 0]]; bad = f < -.15
            for q in np.unique(k[bad]):
                n, m = (bad & (k == q)).sum(), (k == q).sum()
                if n > 25 and n > .2 * m: out.append(f"{name}: part {q} {n} of {m}")
        print(P, "turned faces:", out or "none")

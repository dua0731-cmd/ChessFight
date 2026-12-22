# Sword skins Set2: a quick look at a fitted and coloured sword without Blender - the studio's room and suns worked out
# on numpy (no shadows). Good for finding faults; the real scores come from Blender's pictures.
#   python tools/peek.py <Piece> <out dir> [height in pixels per sword] [views ...]
import sys, os, time, types
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from splat import *
from register import sample
DIR = {"front": (0, -1, 0), "back": (0, 1, 0), "side": (1, 0, 0), "left": (-1, 0, 0), "q": (0.66, -0.70, 0.27), "q2": (-0.66, 0.70, 0.27), "low": (0.5, -0.75, -0.42), "top": (0.35, -0.70, 0.62)}

def ramp(v, st): return np.interp((v + 1) / 2, [a for a, _ in st], [b for _, b in st])
def room(d): return 1.15 * ramp(d[..., 2], [(0.16, 0.80), (0.36, 0.87), (0.49, 0.95), (0.62, 1.05), (0.88, 0.92)]) * ramp(d[..., 0], [(0.04, 0.95), (0.16, 0.52), (0.36, 1.0), (0.58, 1.02), (0.80, 0.52), (0.96, 0.95)])
def rot(e):
    x, y, z = e; c, s = np.cos, np.sin
    return np.array([[c(z), -s(z), 0], [s(z), c(z), 0], [0, 0, 1]]) @ np.array([[c(y), 0, s(y)], [0, 1, 0], [-s(y), 0, c(y)]]) @ np.array([[1, 0, 0], [0, c(x), -s(x)], [0, s(x), c(x)]])
SUNS = [(e / np.pi, rot(r) @ np.array([0, 0, 1.0])) for e, r in ((.575, (0.9, -0.15, -0.15)), (.575, (-0.9, -0.15, 0.15)), (.425, (0, 1.25, 0)), (.425, (0, -1.25, 0)))]
def tables(n=64):
    """light from the room for every direction: spread over the half sphere (matt) and over lobes of three roughnesses (gloss)"""
    rng = np.random.default_rng(1); d = rng.normal(size=(6000, 3)); d /= np.linalg.norm(d, axis=1)[:, None]; L = room(d); t, f = np.meshgrid((np.arange(n) + .5) * np.pi / n, (np.arange(2 * n) + .5) * np.pi / n - np.pi, indexing="ij")
    D = np.stack([np.sin(t) * np.cos(f), np.sin(t) * np.sin(f), np.cos(t)], 2); c = np.clip(D.reshape(-1, 3) @ d.T, 0, 1); o = [(c @ L) / c.sum(1)]
    for r in (.12, .25, .42): p = 2 / max(r ** 4, 1e-3) ** .5; w = c ** min(p, 400); o.append((w @ L) / np.maximum(w.sum(1), 1e-9))
    return [q.reshape(n, 2 * n) for q in o]
TB = None
def look_up(t, d):
    n = t.shape[0]; i = np.arccos(np.clip(d[:, 2], -1, 1)) * n / np.pi - .5; j = (np.arctan2(d[:, 1], d[:, 0]) + np.pi) * n / np.pi - .5; return sample(t, i, j)
def shade(alb, N, met, rgh, spc, to):
    """what a surface sends towards the viewer (direction `to`), linear"""
    global TB
    if TB is None: TB = tables()
    N = N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9); nv = np.clip(N @ to, 0.02, 1); R = 2 * nv[:, None] * N - to; dif = look_up(TB[0], N)
    for e, l in SUNS: dif = dif + e * np.clip(N @ l, 0, None)
    a, b, c = look_up(TB[1], R), look_up(TB[2], R), look_up(TB[3], R); g = np.where(rgh < .25, a + (b - a) * np.clip((rgh - .12) / .13, 0, 1), b + (c - b) * np.clip((rgh - .25) / .17, 0, 1)); f0 = (.08 * spc)[:, None] * (1 - met[:, None]) + alb * met[:, None]
    F = f0 + (np.maximum(1 - rgh[:, None], f0) - f0) * (1 - nv[:, None]) ** 5; return alb * (1 - met[:, None]) * dif[:, None] + F * g[:, None]
def picture(V, T, N, C, M, flatT, sharpT, d, sc, c=(0, 0, .5), h=1.06, w=.62):
    """rgba picture from direction d; sc = pixels per sword length"""
    d = np.array(DIR[d] if isinstance(d, str) else d, float); d /= np.linalg.norm(d); r = np.cross([0, 0, 1.0], d); r /= np.linalg.norm(r); u = np.cross(d, r); R = np.stack([r, -d, u]); U = (V - np.array(c)) @ R.T
    S = types.SimpleNamespace(view="front", w=int(w * sc), h=int(h * sc), cx=int(w * sc) / 2, rb=int(h * sc) / 2, sc=float(sc)); tri, dep, bu, bv = raster(S, U, T, (0, 0)); hit = tri >= 0; t = tri[hit]; b1, b2 = bu[hit][:, None], bv[hit][:, None]; b0 = 1 - b1 - b2; at = lambda a: a[T[t, 0]] * b0 + a[T[t, 1]] * b1 + a[T[t, 2]] * b2
    fn = normals(V, T[t]); n = at(N); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9); hard = flatT[t] | ((n * fn).sum(1) < np.cos(np.radians(np.where(sharpT[t] > 0, sharpT[t], 180)))); n[hard] = fn[hard]; m = at(M); o = np.zeros(tri.shape + (4,), np.float32); o[hit, :3] = np.clip(shade(at(C), n, m[:, 0], m[:, 1], m[:, 2], d), 0, 1) ** (1 / 2.2); o[hit, 3] = 1
    for _ in range(2):                                                          # pinholes
        e = o[..., 3] == 0; q = sum(np.roll(o, k, x) for k in (1, -1) for x in (0, 1)); f = e & (q[..., 3] >= 3); o[f] = q[f] / q[f][:, 3:]
    return o
def load_piece(P, final=False):
    D, Q = np.load(os.path.join(HERE, P, "work", "fit.npz")), np.load(os.path.join(HERE, P, "work", "colour.npz")); V = D["V"].astype(np.float64) + Q["N"] * Q["G"][:, None]; f = os.path.join(HERE, P, "work", "final.npz"); C = np.load(f)["col"] if final and os.path.exists(f) else Q["col"]
    return V, D["T"], vertex_normals(V, D["T"]), C, Q["M"], D["flat"][D["E"]], D["sharp"][D["E"]].astype(np.float32)
if __name__ == "__main__":
    P, O = sys.argv[1:3]; sc = float(sys.argv[3]) if len(sys.argv) > 3 else 900; t0 = time.time(); L = load_piece(P, True); os.makedirs(O, exist_ok=True)
    for v in sys.argv[4:] or ["front", "side", "q", "low"]: save(os.path.join(O, f"{P}_{v}.png"), picture(*L, v, sc)); print(f"PEEK {P} {v} {time.time() - t0:.0f}s", flush=True)

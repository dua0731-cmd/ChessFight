"""The third royal eagle put together (R1151, dy 12-24): python bird.py -> bird.npz"""

import numpy as np
from scipy.spatial import cKDTree
import work
from mesh import Mesh
import wingset, faces_build as FB, carved_gen as G, weights
from faces_cut import mouth


def finer(M, names, below, most=0.045, long=0.016, rounds=3):
    """The skin of the head and the neck in smaller triangles where the bones' shares change faster than these can show: else it folds like paper as the head turns."""
    share = lambda p, w: weights.body(p, {n: w[:, i] for i, n in enumerate(names)}, below(p))
    for _ in range(rounds):
        key, inv = M.edges()
        c = M.v[M.f].mean(1)
        on = np.zeros(len(key), bool)
        on[inv[(M.tag == 20) & (np.hypot(c[:, 0], c[:, 1] + 0.7) < 0.62)].ravel()] = True
        a, b = key.T
        on[inv[M.tag != 20].ravel()] = False  # (the other pieces' borders stay as they were cut)
        go = np.nonzero(on & (np.linalg.norm(M.v[a] - M.v[b], axis=1) > long))[0]
        a, b = key[go].T
        A, B, C = share(M.v[a], M.w[a]), share(M.v[b], M.w[b]), share((M.v[a] + M.v[b]) / 2, (M.w[a] + M.w[b]) / 2)
        go = go[np.max([np.abs(C[k] - (A[k] + B[k]) / 2) for k in C], axis=0) > most]
        if not len(go):
            break
        M = M.split({int(i): 0.5 for i in go})
    return M


def main():
    d = np.load(work.at("cut2.npz"))
    names = [str(n) for n in np.load(work.at("v2.npz"))["names"]]
    M = Mesh(d["v"], d["f"], d["uv"], d["nn"], d["w"], d["tag"])
    A, B = FB.mouth_line(M)
    line = M.v[np.concatenate([A, B])]

    def below(p):
        far, _ = cKDTree(line).query(p)
        return ((mouth(p) < 0) & (far > 1e-6)).astype(float)

    M = finer(M, names, below)
    parts = wingset.build(M, names, below) + FB.build(M, names)
    bones = list(G.all_bones())
    at = 0
    V_, F, U, N, K, T, W = [], [], [], [], [], [], []
    for v, f, u, nn, w, kd, tag in parts:
        x = np.zeros((len(v), len(bones)))
        for b, q in w.items():
            x[:, bones.index(b)] += np.broadcast_to(q, len(v))
        V_.append(v)
        F.append(f + at)
        U.append(u)
        N.append(nn)
        K.append(kd)
        T.append(np.full(len(f), tag))
        W.append(x)
        at += len(v)
    v, f, uv, nn, kd, tag, W = (np.concatenate(x) for x in (V_, F, U, N, K, T, W))
    # (triangles without an area and points without a triangle, left over in the folds of the mouth)
    p = v[f]
    ok = np.linalg.norm(np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]), axis=1) > 1e-9
    used, f = np.unique(f[ok], return_inverse=True)
    v, W, f, uv, nn, kd, tag = v[used], W[used], f.reshape(-1, 3), uv[ok], nn[ok], kd[ok], tag[ok]
    W = np.clip(W, 0, None)
    # the game mixes four bones a point at most
    o = np.sort(W, 1)[:, -4][:, None]
    W = np.where(W >= np.maximum(o, 1e-4), W, 0)
    s = W.sum(1)
    print(f"the bird: {len(v)} points, {len(f)} triangles, {len(bones)} bones; shares sum up to {s.min():.3f} .. {s.max():.3f}")
    W /= s[:, None]
    np.savez(work.at("bird.npz"), v=v, f=f, uv=uv, nn=nn, kind=kd, tag=tag, W=W, bones=np.array(bones))


if __name__ == "__main__":
    main()

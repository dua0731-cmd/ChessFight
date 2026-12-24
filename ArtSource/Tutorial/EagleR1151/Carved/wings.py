"""main's mesh cut along the carved feathers' borders (lines.py): cut.npz, every triangle told which piece it is."""

import numpy as np
from scipy import ndimage as nd
import work
from mesh import Mesh
from lines import LO, STEP as ST

KEYS = [20, 1, 2, 3, 4, 5, 6, 7, 8, 11, 12, 13, 14, 15]  # the arm with the body, the flight feathers from the tip in, the greater coverts


class Maps:
    def __init__(self, wing):
        self.side = {}
        for s in ("top", "bot"):
            q = np.load(work.at(f"labs_{wing}_{s}.npz"))
            lab, T, Z = q["lab"], q["T"], q["Z"]
            ok = T >= 0
            i = nd.distance_transform_edt(~ok, return_distances=False, return_indices=True)
            lab, Z = lab[tuple(i)], Z[tuple(i)]
            S = np.stack([nd.gaussian_filter((lab == k).astype(np.float32), 2.0) for k in KEYS])
            self.side[s] = (S, Z, ok, lab)

    def at(self, s, xy, what):
        a = self.side[s][what]
        p = ((xy - LO) / ST - 0.5)[:, ::-1].T
        if a.ndim == 3:
            return np.stack([nd.map_coordinates(q, p, order=1, mode="nearest") for q in a], 1)
        return nd.map_coordinates(a.astype(float), p, order=1, mode="nearest")

    def field(self, v):
        """How much each piece is there, between the lines drawn above and below."""
        zt, zb = self.at("top", v[:, :2], 1), self.at("bot", v[:, :2], 1)
        t = np.clip((v[:, 2] - zb) / np.maximum(zt - zb, 1e-3), 0, 1)
        t = np.clip((t - 0.25) / 0.5, 0, 1)[:, None]
        S = self.at("top", v[:, :2], 0) * t + self.at("bot", v[:, :2], 0) * (1 - t)
        S[:, 0] += np.clip((0.515 - v[:, 0]) / 0.02, 0, 1) * 5 + np.clip((-0.34 - v[:, 2]) / 0.02, 0, 1) * 5  # the trunk, and the legs under the wing
        return S


def split(mesh, wing, maps):
    """The mesh with every triangle told which piece it is (KEYS, the right wing's 100 more; 20 the arms and all the rest)."""
    mx, more = (1.0, 0) if wing == "L" else (-1.0, 100)
    m = np.array([mx, 1, 1])
    old = mesh.tag.copy() if len(mesh.tag) else None
    f = lambda v: maps.field(v * m)
    within = lambda s: ((s.v[s.f][:, :, 0] * mx).min(1) > 0.50) & (s.v[s.f][:, :, 1].max(1) < 0.45)
    s = mesh.cut(f, within)
    w = within(s)
    k = np.array(KEYS)[np.where(w, s.tag, 0)]
    s.tag = np.where(w, np.where(k == 20, 20, k + more), s.tag)
    return s


def tidy(m, few=8):
    """Specks of a few triangles go to the piece round them."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components

    for _ in range(3):
        key, inv = m.edges()
        o = np.argsort(inv.ravel(), kind="stable")
        e = inv.ravel()[o]
        t = np.repeat(np.arange(len(m.f)), 3)[o]
        two = np.nonzero(e[:-1] == e[1:])[0]
        a, b = t[two], t[two + 1]
        same = m.tag[a] == m.tag[b]
        _, c = connected_components(coo_matrix((np.ones(same.sum()), (a[same], b[same])), (len(m.f),) * 2), directed=False)
        n = np.bincount(c)
        small = n[c] < few
        if not small.any():
            break
        new = m.tag.copy()
        for g in np.unique(c[small]):
            q = np.concatenate([m.tag[b[(c[a] == g) & (c[b] != g)]], m.tag[a[(c[b] == g) & (c[a] != g)]]])
            if len(q):
                k, x = np.unique(q, return_counts=True)
                new[c == g] = k[x.argmax()]
        m.tag = new
    return m


def both(M):
    """The whole mesh cut along the two wings' carving."""
    M.tag = np.full(len(M.f), 20)
    for w in "LR":
        M = split(M, w, Maps(w))
    return tidy(M)


def main():
    d = np.load(work.at("v2.npz"))
    M = Mesh(d["v"], d["f"], d["uv"], d["nn"].astype(float), d["W"])
    n = len(M.f)
    s = both(M)
    print(f"the wings cut along their carving: {n} -> {len(s.f)} triangles")
    np.savez(work.at("cut.npz"), v=s.v, f=s.f, uv=s.uv, nn=s.nn, w=s.w, tag=s.tag)


if __name__ == "__main__":
    main()

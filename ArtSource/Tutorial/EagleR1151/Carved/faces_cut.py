"""The face of main's eagle made to move (R1151, dy 12-24): the painted eyes and the carved mouth line cut out of the skin, nothing else touched."""

import numpy as np
import work
from mesh import Mesh, borders, loops
from shapes import unit

BALL, OPEN = 0.118, 0.0035  # the eyeball's radius; how far outside the painted outline the skin is cut

# Each eye as it was painted and carved, found by laying a ball under the painted iris: its middle, the opening's axis and half
# angle (rad), where the pupil looks. The head looks 3 degrees to its left, so the two are not alike.
EYES = {
    "L": {"c": [0.1652, -0.88, 0.6258], "axis": [0.5414, -0.8266, 0.1535], "half": 0.8489, "look": [0.4181, -0.9069, 0.052]},
    "R": {"c": [-0.129, -0.9043, 0.6095], "axis": [-0.425, -0.9034, 0.0562], "half": 0.7779, "look": [-0.309, -0.9492, -0.0587]},
}


class Eye:
    """One eye measured on the skin: middle, the opening's axis and half angle, where the pupil looks."""

    def __init__(self, side):
        self.side = side
        self.mx = 1.0 if side == "L" else -1.0
        e = EYES[side]
        self.c, self.axis, self.half, self.look = (np.array(e[k]) if k != "half" else e[k] for k in ("c", "axis", "half", "look"))

    def field(self, p):
        """(n,2): the skin, the eye's own surface."""
        q = p - self.c
        r = np.linalg.norm(q, axis=1)
        a = np.arccos(np.clip(q @ self.axis / np.maximum(r, 1e-9), -1, 1))
        across = unit(np.cross([0, 0, 1.0], self.axis)) * self.mx
        up = np.cross(self.axis, across * self.mx)
        # (towards the brow the eye's surface ends where the ridge's underside leaves the ball; elsewhere only the outline counts)
        t = (q @ up * 0.89 - q @ across * 0.45) / np.maximum(np.linalg.norm(q - (q @ self.axis)[:, None] * self.axis, axis=1), 1e-9)
        lim = 0.045 - 0.028 * np.clip((t + 0.25) / 0.35, 0, 1)
        inside = np.minimum((self.half - a) * BALL, (BALL + lim - r) * 1.5)
        return np.stack([np.zeros(len(p)), inside], 1)


# The mouth as carved, seen from the side: (y, z) from under the hook to the corner; and from below the hook's back, (x, y)
MOUTH = {
    "L": (
        (-1.300, 0.300),
        (-1.265, 0.332),
        (-1.256, 0.356),
        (-1.220, 0.377),
        (-1.172, 0.386),
        (-1.118, 0.395),
        (-1.079, 0.413),
        (-1.049, 0.429),
        (-1.016, 0.452),
        (-0.983, 0.479),
    ),
    "R": ((-1.300, 0.300), (-1.268, 0.330), (-1.256, 0.350), (-1.220, 0.366), (-1.160, 0.379), (-1.100, 0.390), (-1.058, 0.426), (-1.019, 0.4646)),
}
HOOK = (
    (-0.10, -1.300),
    (0.000, -1.285),
    (0.022, -1.276),
    (0.035, -1.2700),
    (0.066, -1.2685),
    (0.095, -1.2690),
    (0.104, -1.272),
    (0.120, -1.285),
    (0.25, -1.300),
)


def middle(y):
    return 0.034 + (-0.99 - y) * 0.115  # the head's own middle plane (it looks 3 degrees to its left)


def mouth(p):
    """How far above the mouth's line (m, - below: the lower beak's)."""
    x, y, z = p.T
    up = np.where(x > middle(y), z - np.interp(y, *np.array(MOUTH["L"]).T), z - np.interp(y, *np.array(MOUTH["R"]).T))
    hook = np.minimum(0.2968 - z, -1.235 - y)
    return np.maximum(np.maximum(up, np.interp(x, *np.array(HOOK).T) - y), hook)  # (hook: its tip, that hangs lower than the lower beak)


def corner(side):
    y, z = MOUTH[side][-1]
    return y, z


EYE_TAG, JAW_TAG = {"L": 30, "R": 31}, 40


def cut_eyes(M):
    """The mesh with the painted eyes' skin told apart (tags 30 and 31)."""
    for side in "LR":
        e = Eye(side)
        old = M.tag.copy()
        M.tag = np.arange(len(M.f))
        keep = old
        near = lambda s: np.linalg.norm(s.v[s.f].mean(1) - (e.c + e.axis * BALL), axis=1) < 0.16
        S = Mesh(M.v, M.f, M.uv, M.nn, M.w, old)
        w = near(S)
        S = finer(S, e, near)
        T = S.cut(e.field, near, long=0.022)
        w = near(T)
        own = (T.tag == 1) & w & ((T.v[T.f].mean(1) - e.c) @ e.axis > 0.02)
        # (cut() writes the winner's number into the tag of everything near: the skin there goes back to the body's)
        T.tag = np.where(w, np.where(own, EYE_TAG[side], 20), T.tag)
        M = rounder(biggest(T, EYE_TAG[side]), EYE_TAG[side], e)
    return M


def finer(S, e, near, long=0.013):
    """The skin round the opening in smaller triangles, so that its edge comes out round."""
    for _ in range(3):
        key, inv = S.edges()
        touched = np.zeros(len(key), bool)
        touched[inv[near(S)].ravel()] = True
        a, b = key.T
        fa, fb = (e.field(S.v[i])[:, 1] for i in (a, b))
        go = (
            touched
            & (np.linalg.norm(S.v[a] - S.v[b], axis=1) > long)
            & (np.minimum(np.abs(fa), np.abs(fb)) < 0.010)
            & (np.minimum(fa, fb) < 0.004)
            & (np.maximum(fa, fb) > -0.004)
        )
        if not go.any():
            break
        S = S.split({i: 0.5 for i in np.nonzero(go)[0]})
    return S


def rounder(M, k, e=None, times=4):
    """The opening's edge drawn smooth along itself (its points move by a millimetre or two on the skin)."""
    r = borders(M, M.tag, k)
    L = max(loops(r), key=len)
    ids = np.array([r[j][0] for j in L])
    p = M.v[ids].copy()
    q = p.copy()
    for _ in range(times):
        q = q * 0.5 + (np.roll(q, 1, 0) + np.roll(q, -1, 0)) * 0.25
    d = q - p
    n = np.linalg.norm(d, axis=1, keepdims=True)
    M.v = M.v.copy()
    q = p + d * np.minimum(1, 0.005 / np.maximum(n, 1e-9))
    if e is not None:  # (and clear of the ball by enough for the lids to pass under it)
        h = q - e.c
        r = np.linalg.norm(h, axis=1, keepdims=True)
        print("  edge over the ball mm", np.round(np.percentile(r - BALL, (0, 10, 50, 90, 100)) * 1000, 1))
        q = e.c + h / r * np.maximum(r, BALL + 0.0085)
    M.v[ids] = q
    if e is not None:  # (the skin just outside it too, less and less: no lid shows through there)
        from scipy.spatial import cKDTree

        h = M.v - e.c
        r = np.linalg.norm(h, axis=1)
        d, _ = cKDTree(q).query(M.v)
        t = np.clip(1 - d / 0.055, 0, 1)
        own = np.zeros(len(M.v), bool)
        own[np.unique(M.f[M.tag != k])] = True
        go = own & (t > 0) & (r < BALL + 0.0085 * np.minimum(1, t * 1.6)) & (h @ e.axis > 0)
        print("  raised beside it", int(go.sum()))
        M.v[go] = e.c + h[go] / r[go, None] * (BALL + 0.0085 * np.minimum(1, t[go] * 1.6))[:, None]
    return M


def biggest(M, k):
    """Only the one connected piece of tag k stays it."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components

    key, inv = M.edges()
    o = np.argsort(inv.ravel(), kind="stable")
    e = inv.ravel()[o]
    t = np.repeat(np.arange(len(M.f)), 3)[o]
    two = np.nonzero(e[:-1] == e[1:])[0]
    a, b = t[two], t[two + 1]
    q = (M.tag[a] == k) & (M.tag[b] == k)
    _, c = connected_components(coo_matrix((np.ones(q.sum()), (a[q], b[q])), (len(M.f),) * 2), directed=False)
    own = M.tag == k
    big = np.bincount(c[own]).argmax()
    M.tag = np.where(own & (c != big), 20, M.tag)
    return M


def cut_mouth(M):
    """The lower beak told apart along the carved line (tag 40), back as far as the corners."""
    back = lambda c: np.where(c[:, 0] > middle(c[:, 1]), corner("L")[0], corner("R")[0])

    def near(s):
        c = s.v[s.f].mean(1)
        return (c[:, 1] < back(c) + 0.0) & (c[:, 1] > -1.33) & (c[:, 2] > 0.22) & (c[:, 2] < 0.53) & (s.tag == 20)

    field = lambda p: np.stack([np.zeros(len(p)), -mouth(p)], 1)
    # (cut() writes the winner's number, 0 or 1, into the tag of everything near: the other pieces' numbers are kept out of its way)
    S = Mesh(M.v, M.f, M.uv, M.nn, M.w, np.where(M.tag == 20, 20, M.tag + 1000))
    T = S.cut(field, near, long=0.022)
    T.tag = np.where(T.tag == 1, JAW_TAG, np.where(T.tag == 0, 20, np.where(T.tag >= 1000, T.tag - 1000, T.tag)))
    return T


def main():
    d = np.load(work.at("cut.npz"))
    M = Mesh(d["v"], d["f"], d["uv"], d["nn"], d["w"], d["tag"])
    n = len(M.f)
    M = cut_mouth(cut_eyes(M))
    print(f"the eyes and the mouth cut: {n} -> {len(M.f)} triangles")
    np.savez(work.at("cut2.npz"), v=M.v, f=M.f, uv=M.uv, nn=M.nn, w=M.w, tag=M.tag)


if __name__ == "__main__":
    main()

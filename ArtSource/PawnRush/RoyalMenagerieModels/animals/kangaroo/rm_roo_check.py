"""rm_roo_check.py - the kangaroos' motion (rm_roo_motion.py) measured frame by frame, 60 a second (R1121, 2026-12-25).

    python rm_roo_check.py [folder of roo_motion.npz]

For each kangaroo: a planted foot's slide; how far the skin goes under the ground it stands on (the pouch, the feet, the
rest); the body's own skin inside the pouch's room (a rider would sit in it); the pouch pushed into the thighs; how far the
skin stretches against its rest at the pouch's edge and over the hips; and each bone's fastest turn, place and jump of speed.
"""
import math
import os
import sys

import numpy as np

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
RIG = np.load(os.path.join(HERE, "roo_rig.npz"))
NAMES = [str(n) for n in RIG["names"]]
IX = {n: i for i, n in enumerate(NAMES)}
INV = np.linalg.inv(RIG["B"])
H = np.c_[RIG["P"], np.ones(len(RIG["P"]))]
F = RIG["F"]
CYCLE = 207


def parts():
    """Which vertices are the sack's (its own closed piece) and which the body's."""
    par = np.arange(len(H))

    def root(a):
        while par[a] != a:
            par[a] = par[par[a]]
            a = par[a]
        return a
    for t in F:
        a, b, c = map(root, t)
        par[b] = a
        par[root(c)] = root(a)
    r = np.array([root(i) for i in range(len(H))])
    ids, n = np.unique(r, return_counts=True)
    return r != ids[n.argmax()]


SACK = parts()


def skins(M):
    D = np.einsum("nbij,bjk->nbik", M, INV)
    A = np.einsum("vb,nbij->nvij", RIG["W"], D[:, :, :3], optimize=True)
    return np.einsum("nvij,vj->nvi", A, H), D


def report(i, Z):
    M = Z["M%d" % i].astype(float)
    n = len(M)
    root, yaw, pin = Z["root%d" % i], Z["yaw%d" % i], Z["pin%d" % i]
    V = np.zeros((n, len(H), 3), np.float32)
    D = np.zeros((n, len(NAMES), 4, 4))
    for a in range(0, n, 46):
        V[a:a + 46], D[a:a + 46] = skins(M[a:a + 46])
    a = np.radians(yaw)
    c, s = np.cos(a), np.sin(a)
    X = root[:, None, 0] - c[:, None] * V[..., 0] - s[:, None] * (V[..., 1] - .35)
    Y = root[:, None, 1] + s[:, None] * V[..., 0] - c[:, None] * (V[..., 1] - .35)
    Zz = root[:, None, 2] + V[..., 2]
    b = np.degrees(np.arctan2(X, Y - 54))
    g = np.where(b >= 62, 4.4, np.where(b <= 52, 8.8, -9))
    under = np.maximum(g - Zz, 0) * (Zz > g - 1.2)
    t = np.arange(n) / 2
    foot = RIG["W"][:, [IX[k] for k in ("foot_l", "foot_r", "toe_l", "toe_r")]].sum(1) > .5
    tail = RIG["W"][:, [IX["tail_%02d" % k] for k in range(1, 7)]].sum(1) > .5
    for name, m in (("pouch", SACK), ("feet", foot), ("tail", tail), ("body", ~SACK & ~foot & ~tail)):
        u = under[:, m].max(1)
        print("   under the ground, %-5s: worst %.3f m at frame %.1f, over 1 cm in %d of %d" % (name, u.max(), t[u.argmax()], (u > .01).sum(), n))
    # planted toes
    for k, e in enumerate("lr"):
        q = M[:, IX["toe_" + e], :3, 3]
        wx = root[:, 0] - c * q[:, 0] - s * (q[:, 1] - .35)
        wy = root[:, 1] + s * q[:, 0] - c * (q[:, 1] - .35)
        ok = pin[:, k] & np.roll(pin[:, k], -1)
        d = np.hypot(np.roll(wx, -1) - wx, np.roll(wy, -1) - wy)
        print("   planted toe %s: slides %.4f m a frame at most, %.4f m in all" % (e, d[ok].max(), d[ok].sum()))
    # the body's skin inside the pouch's room: in the pouch's own rest frame
    import rm_pouch_shape as PS
    inv = np.linalg.inv(D[:, IX["pouch"]])
    worst, where, count = 0, 0, 0
    q = np.einsum("nij,nvj->nvi", inv[:, :3, :3], V[:, ~SACK]) + inv[:, None, :3, 3]
    d = PS.depth(q)                       # how deep inside the lining (m), below the rim
    k = d.max(1)
    print("   the body in the pouch's room: %.3f m at frame %.1f; over 3 cm in %d of %d frames, vertices then %d" % (k.max(), t[k.argmax()], (k > .03).sum(), n, (d[k.argmax()] > .03).sum()))
    home = (t < 73)
    print("      while it waits at home: %.3f m" % k[home].max())
    # stretch: edges against rest
    E = np.unique(np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0)
    L0 = np.linalg.norm(RIG["P"][E[:, 0]] - RIG["P"][E[:, 1]], axis=1)
    big = L0 > .03
    r = np.stack([np.linalg.norm(V[f][E[big, 0]] - V[f][E[big, 1]], axis=1) / L0[big] for f in range(0, n, 6)])
    es = SACK[E[big, 0]]
    print("   stretch: the pouch 99%% %.2f worst %.2f; the body 99%% %.2f worst %.2f" % (np.percentile(r[:, es].max(0), 99), r[:, es].max(), np.percentile(r[:, ~es].max(0), 99), r[:, ~es].max()))
    # bones in the world, sampled 60 a second
    R = np.zeros((n, 3, 3))
    R[:, 0, 0], R[:, 0, 1], R[:, 1, 0], R[:, 1, 1], R[:, 2, 2] = -c, -s, s, -c, 1
    Pw = np.einsum("nij,nbj->nbi", R, M[:, :, :3, 3] - np.array([0, .35, 0])) + root[:, None]
    Rw = np.einsum("nij,nbjk->nbik", R, M[:, :, :3, :3])
    v = (np.roll(Pw, -1, 0) - Pw) * 60
    acc = np.linalg.norm(np.roll(v, -1, 0) - v, axis=2) * 60
    dR = np.einsum("nbji,nbjk->nbik", Rw, np.roll(Rw, -1, 0))
    ang = np.degrees(np.arccos(np.clip((np.trace(dR, axis1=2, axis2=3) - 1) / 2, -1, 1))) * 60
    k = np.unravel_index(ang.argmax(), ang.shape)
    top = sorted(((round(float(ang[:, j].max())), NAMES[j], float(t[ang[:, j].argmax()])) for j in range(len(NAMES))), reverse=True)[:6]
    print("   fastest turns (deg/s, bone, frame):", top)
    top = sorted(((round(float(acc[:, j].max())), NAMES[j], float(t[acc[:, j].argmax()])) for j in range(len(NAMES))), reverse=True)[:6]
    print("   biggest jumps of speed (m/s2, bone, frame):", top)
    yb = Z["body%d" % i]
    vy = np.gradient(np.unwrap(np.radians(yb))) * 60
    vy = np.degrees(vy)
    print("   the hips' turn: fastest %.0f deg/s at frame %.1f; turned in the leaps: %s" % (np.abs(vy).max(), t[np.abs(vy).argmax()], ""))


def main():
    folder = sys.argv[1] if len(sys.argv) > 1 else HERE
    Z = np.load(os.path.join(folder, "roo_motion.npz"))
    which = [int(x) for x in sys.argv[2:]] or [0, 1, 2]
    for i in which:
        print("kangaroo", i)
        report(i, Z)


if __name__ == "__main__":
    main()

"""From the four generated models to parts the rules can lay: turn and scale them, pull their seams level, find their joints, lighten them, take them apart.

    python3 prepare.py <tower | wall | gate | ladder> <its .glb> <where the parts go (.pkl)> [draft]

What only an eye can tell about a model (which way it faces, about how high its seams lie) stands in MODELS; the rest is measured.
Frame of all parts: x to the viewer's right, y up, z toward the viewer; the grey box's surface that the part covers is z = 0 (towers: radius R).
"""

import pickle
import sys

import light
import numpy as np
import parts as K
import seams as Q
import soup as S
import tower as T
import wall as W

SEAMS = (0.0, 1.08, 2.36, 3.64, 4.92, 6.2, 7.1, 8.4)  # a wall: foot roll, four courses, collar, merlons
FACE, ROLL = -0.28, 0.08  # the blocks' faces lie behind the grey box's surface, the rolls stand a finger before it
R = 6.3  # the smaller tower's radius in the grey box
GATE = (15.0, 8.4, 12.0)
MODELS = {  # quarter: turns of 90 degrees until the front looks at the viewer; seams: their heights as parts of the whole height, None = found
    "wall": dict(quarter=0, seams=None),
    "tower": dict(seams=None),
    "gate": dict(quarter=0, arch=None),
    "ladder": dict(quarter=0),
}


def turned(s, deg):
    M = S.turn(deg).astype(np.float32)
    return S.Soup(s.P @ M.T, s.N @ M.T, s.UV)


def facing(s, quarter):
    return turned(s, 90 * quarter - S.yaw_of(s))


def stood(s, k):
    """scaled, its middle at x = 0, its foot at y = 0"""
    lo, hi = s.box()
    return S.Soup(((s.P - np.array([(lo[0] + hi[0]) / 2, lo[1], 0], np.float32)) * k).astype(np.float32), s.N, s.UV)


def over(x, line):
    return lambda q: np.interp(q, x, line)


def even(v):
    return lambda q: np.full_like(q, float(v))


def relief(s, D, top=99.7):
    """what stands before the blocks' faces pressed together until it ends at ROLL"""
    k = np.isfinite(D)
    far = np.percentile(D[k], top)
    f = min(1.0, (ROLL - FACE) / max(far - FACE, 1e-6))

    def g(p):
        q = p.copy()
        q[:, 2] = np.where(p[:, 2] > FACE, FACE + (p[:, 2] - FACE) * f, p[:, 2])
        return q

    return s.moved(g), f


def lifted(s, dx, dy, dz=0.0):
    return S.Soup(s.P + np.array([dx, dy, dz], np.float32), s.N, s.UV)


def wall(path, quarter, seams, tris=11000, size=4096):
    s, pic = S.load(path)
    s = facing(s, quarter)
    lo, hi = s.box()
    s = stood(s, SEAMS[-1] / (hi[1] - lo[1]))
    print("wall", len(s), "triangles; box", np.round(s.box(), 2).tolist())
    D, x, y = S.front(s, W.PX)
    G = [g * SEAMS[-1] for g in seams] if seams else Q.heights(D, y, 40, 6, 55)[0]
    L = [Q.level(D, y, g, 0.3, 40) for g in G]
    print("seams at", np.round([l.mean() for l in L], 2), "crooked by", np.round([np.ptp(l) for l in L], 2))
    s = W.bend(s, [even(0)] + [over(x, l) for l in L] + [even(s.box()[1][1])], SEAMS)
    D, x, y = S.front(s, W.PX)
    s = W.flat(s, D, x, y, (SEAMS[1] + 0.2, SEAMS[5] - 0.2), at=FACE)
    D, x, y = S.front(s, W.PX)
    s, f = relief(s, D)
    print("rolls pressed to", round(f, 2))
    rows = [W.row(s, a, b, "c%d" % i) for i, (a, b) in enumerate(zip(SEAMS[1:5], SEAMS[2:6]))]
    foot, collar = W.row(s, *SEAMS[:2], "foot", apart=1.2), W.row(s, *SEAMS[5:7], "collar", apart=1.2)
    for r in [foot, *rows, collar]:
        print("  ", r.name, "stones", np.round(np.diff(r.joints), 2).tolist())
    # merlons: whatever stands above the collar, apart from each other
    D, x, y = S.front(s, W.PX)
    k = np.isfinite(D[(y > SEAMS[6] + 0.35) & (y < SEAMS[7] - 0.35)]).mean(0) > 0.5
    e = np.flatnonzero(np.diff(np.r_[0, k.astype(int), 0]))
    spans = [(x[a], x[b - 1]) for a, b in zip(e[::2], e[1::2]) if x[b - 1] - x[a] > 1.0]
    print("   merlons", [tuple(np.round(q, 2).tolist()) for q in spans])
    # the back of the lower wall is never seen
    s = s.cut(1, SEAMS[5], -1).cut(2, -1.2, 1) + s.cut(1, SEAMS[5], 1)
    back = float(np.percentile(s.cut(1, SEAMS[6] - 0.3, 1).P[:, :, 2], 1))
    l, *pics = light.lighten(s, pic["base"], tris, size)

    def strip(r, a, b, deep=-1.0):
        return W.Run(lifted(l.slab(1, a, b).cut(2, deep, 1), 0, -a), r.joints, r.name)

    top = K.spread(l.cut(1, SEAMS[5] - 0.001, 1), 2, [back - 9, back, FACE, 9], [-1.5 - 9, -1.5, FACE, 9])
    out = dict(foot=[strip(foot, *SEAMS[:2])], courses=[strip(r, *SEAMS[i + 1 : i + 3]) for i, r in enumerate(rows)])
    out["collar"] = [W.Run(lifted(top.cut(1, SEAMS[6], -1), 0, -SEAMS[5]), collar.joints, "collar")]
    out["merlons"] = []
    for a, b in spans:
        m = lifted(top.cut(1, SEAMS[6], 1).slab(0, a - 0.3, b + 0.3), -(a + b) / 2, -SEAMS[6])
        q = m.box()
        wide = q[1][0] - q[0][0]
        out["merlons"].append(K.spread(m, 0, [q[0][0], q[1][0]], [-1.22, 1.22]) if abs(wide - 2.44) > 0.02 else m)
    return dict(parts=out, pics=pics, tris=len(l))


def tower(path, seams, tris=16000, size=4096, height=None, rings=2, courses=4):
    """foot (its rings), courses, crown (collar ring, floor, merlons) of the generated tower, scaled so that its body lies just inside the radius R"""
    s, pic = S.load(path)
    s, fit = T.upright(s)
    print("tower", len(s), "triangles; leaned by", np.round([f[0] for f in fit], 3))
    lo, hi = s.box()
    s = S.Soup((s.P * (2 * (R + 0.4) / max(hi[0] - lo[0], hi[2] - lo[2]))).astype(np.float32), s.N, s.UV)
    n = rings + courses
    D, x, y = S.front(T.unrolled(s, R), 0.03)
    G = [g * s.box()[1][1] for g in seams] if seams else Q.heights(D, y, 16, n, 25)[0]
    s, c = T.rounded(s, R, D, x, y, (G[rings - 1] + 0.3, G[-1] - 0.3))
    print("body", round(R + c[0], 2), "swell", np.round(c[1:], 3), "seams about", np.round(G, 2))
    D, x, y = S.front(T.unrolled(s, R), 0.03)
    L = [Q.level(D, y, g, 0.35, 16, smooth=40) for g in G]
    to = [0.0] + [float(l.mean()) for l in L] + [float(s.box()[1][1])]
    print("seams at", np.round(to, 2), "crooked by", np.round([np.ptp(l) for l in L], 2))
    s = T.bend(s, R, [even(0)] + [over(x, l) for l in L] + [even(to[-1])], to)
    J = [T.joints(T.ring(s, to[i], to[i + 1]), R) for i in range(rings, n - 1 + 1) if i < n]
    J = J[: courses if len(to) - 2 == n else len(J)]
    l, *pics = light.lighten(s, pic["base"], tris, size)
    C = [(T.ring(l, to[i], to[i + 1]), to[i + 1] - to[i], j) for i, j in zip(range(rings, n), J)]
    for i, q in enumerate(C):
        print("   course", i, "height", round(q[1], 2), "stones", len(q[2]))
    return dict(foot=T.ring(l, 0, to[rings]), courses=C, crown=T.ring(l, to[n], to[-1] + 0.01), body=R + float(c[0]), pics=pics, tris=len(l))


def gate(path, quarter, arch, tris=12000, size=4096):
    """arch: (left, right) of the arch with its ring of stones, as parts of the front's width; the wall beside it takes up the difference to GATE"""
    s, pic = S.load(path)
    s = facing(s, quarter)
    lo, hi = s.box()
    s = stood(s, GATE[1] / (hi[1] - lo[1]))
    lo, hi = s.box()
    print("gate", len(s), "triangles; box", np.round(s.box(), 2).tolist())
    w = hi[0] - lo[0]
    a, b = (lo[0] + arch[0] * w, lo[0] + arch[1] * w) if arch else (-0.3 * w, 0.3 * w)
    side = (GATE[0] + 0.16 - (b - a)) / 2
    s = K.spread(s, 0, [lo[0], a, b, hi[0]], [0, side, side + b - a, GATE[0] + 0.16])
    s = K.spread(s, 2, [lo[2], hi[2]], [-GATE[2], ROLL])
    l, *pics = light.lighten(s, pic["base"], tris, size)
    return dict(soup=lifted(l, -0.08, 0), pics=pics, tris=len(l))


def ladder(path, quarter, tris=1400, size=1024, width=0.85, length=6.45):
    s, pic = S.load(path)
    s = facing(s, quarter)
    lo, hi = s.box()
    s = stood(s, width / (hi[0] - lo[0]))
    print("ladder", len(s), "triangles; box", np.round(s.box(), 2).tolist())
    l, *pics = light.lighten(s, pic["base"], tris, size, reach=0.02)
    return dict(soup=l, pics=pics, tris=len(l), long=length)


if __name__ == "__main__":
    name, path, to = sys.argv[1:4]
    more = dict(size=1024 if name == "ladder" else 2048) if "draft" in sys.argv[4:] else {}
    made = globals()[name](path, **MODELS[name], **more)
    with open(to, "wb") as f:
        pickle.dump(made, f)
    print(name, made["tris"], "triangles ->", to)

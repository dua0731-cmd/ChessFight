"""From the four generated models to parts the rules can lay: turn and scale them, pull their seams level, find their joints, lighten them, take them apart.

    python3 prepare.py <tower | wall | gate | ladder> <its .glb> <where the parts go (.pkl)>

What only an eye can tell about a model (which way it faces, about how high its seams lie) stands in MODELS; the rest is measured.
Frame of all parts: x to the viewer's right, y up, z toward the viewer; the grey box's surface that the part covers is z = 0 (towers: radius R).
"""

import pickle
import sys

import light
import net
import numpy as np
import parts as K
import seams as Q
import soup as S
import tower as T
import wall as W

SEAMS = (0.0, 1.08, 2.36, 3.64, 4.92, 6.2, 7.1, 8.4)  # a wall: foot roll, four courses, collar, merlons
COLLAR = 6.92  # the top of the collar's roll; the sill, a slab, lies behind it
PITCH, MERLON, HALF = 4.0, 2.44, -0.75  # from merlon to merlon, how long one is, the middle of the parapet's depth
FACE, ROLL = -0.28, 0.08  # the blocks' faces lie behind the grey box's surface, the rolls stand a finger before it
R, BODY = 6.3, 5.15  # the smaller tower's radius in the grey box; the generated body's, inside it
GATE = (15.0, 8.4, 12.0)
MODELS = {  # quarter: turns of 90 degrees until the front looks at the viewer; seams: their heights as parts of the whole height
    "wall": dict(quarter=-1, seams=(0.117, 0.254, 0.399, 0.548, 0.696, 0.85)),
    "tower": dict(quarter=-1, seams=(0.188, 0.302, 0.411, 0.522, 0.632, 0.712)),
    "gate": dict(quarter=-1, arch=(0.222, 0.791)),
    "ladder": dict(quarter=-1),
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


def wall(path, quarter, seams, tris=6000, size=2048):
    """foot, courses, collar (rows of stones to lay) and merlons; seams: six heights, the last one the sill's top between the merlons, which is no groove.
    tris None: only the generated wall's own parts, not lightened (net.even lays the round stones over them)"""
    s, pic = S.load(path)
    s = facing(s, quarter)
    lo, hi = s.box()
    s = stood(s, SEAMS[-1] / (hi[1] - lo[1]))
    print("wall", len(s), "triangles; box", np.round(s.box(), 2).tolist())
    D, x, y = S.front(s, W.PX)
    G = [g * SEAMS[-1] for g in seams]
    L = [Q.level(D, y, g, 0.3, 40) for g in G[:-1]]
    print("seams at", np.round([l.mean() for l in L], 2), "crooked by", np.round([np.ptp(l) for l in L], 2))
    s = W.bend(s, [even(0)] + [over(x, l) for l in L] + [even(G[-1]), even(s.box()[1][1])], SEAMS)
    D, x, y = S.front(s, W.PX)
    s = W.flat(s, D, x, y, (SEAMS[1] + 0.2, SEAMS[5] - 0.2), at=FACE)
    D, x, y = S.front(s, W.PX)
    s, f = relief(s, D)
    print("rolls pressed to", round(f, 2))
    rows = [W.row(s, a, b, "c%d" % i) for i, (a, b) in enumerate(zip(SEAMS[1:5], SEAMS[2:6]))]
    foot, collar = W.row(s, *SEAMS[:2], "foot", apart=1.2), W.row(s, SEAMS[5], COLLAR, "collar", apart=1.2)
    for r in [foot, *rows, collar]:
        print("  ", r.name, "stones", np.round(np.diff(r.joints), 2).tolist())
    # merlons: whatever stands above the sill, apart from each other
    D, x, y = S.front(s, W.PX)
    k = np.isfinite(D[(y > SEAMS[6] + 0.35) & (y < SEAMS[7] - 0.35)]).mean(0) > 0.5
    e = np.flatnonzero(np.diff(np.r_[0, k.astype(int), 0]))
    spans = [(x[a], x[b - 1]) for a, b in zip(e[::2], e[1::2]) if x[b - 1] - x[a] > 1.0]
    print("   merlons", [tuple(np.round(q, 2).tolist()) for q in spans])
    # only the front is kept of the lower wall; the middle of the thick upper part is taken out until it is as deep as the grey box's parapet
    B, _, yb = S.front(turned(s, 180), 0.03)
    r = (yb > SEAMS[4] + 0.2) & (yb < SEAMS[5] - 0.2)
    back = -float(np.median(B[r][np.isfinite(B[r])]))
    print("   blocks' faces behind at", round(back, 2))
    s = s.cut(2, HALF, 1) + K.shorter(s.cut(1, COLLAR - 0.12, 1), 2, back + 0.47, HALF).cut(2, HALF + 0.04, -1)
    ends = [collar.joints[0] + 0.1] + [(a[1] + b[0]) / 2 for a, b in zip(spans, spans[1:])] + [collar.joints[-1] - 0.1]

    def apart(l, seen=K.seen):
        def strip(r, a, b):
            return W.Run(lifted(l.slab(1, a, b).cut(2, HALF, 1), 0, -a), r.joints, r.name)

        out = dict(foot=[strip(foot, *SEAMS[:2])], courses=[strip(r, *SEAMS[i + 1 : i + 3]) for i, r in enumerate(rows)])
        out["collar"] = [strip(collar, SEAMS[5], COLLAR)]
        out["merlons"] = []
        for (a, b), x0, x1 in zip(spans, ends, ends[1:]):
            m = K.spread(l.cut(1, COLLAR, 1).slab(0, x0, x1), 0, [x0, a, b, x1], [-PITCH / 2, -MERLON / 2, MERLON / 2, PITCH / 2])
            out["merlons"].append(seen(lifted(m, 0, -COLLAR)))
        return out

    dense = apart(s, seen=lambda m: m)
    if tris is None:
        return dense
    l, *pics = light.lighten(s, pic["base"], tris, size)
    near, far = laid(apart(l), dense, light.whole(*pics)[1])
    return dict(parts=near, far=far, pics=pics, tris=len(l))


def grooved(parts):
    """the rows ready to be laid: wall.between_grooves -> (parts, kind -> the change of shape of each row)"""
    out, shapes = dict(parts), {}
    for k in ("foot", "courses", "collar"):
        made = [(r, *W.between_grooves(r, k != "courses")) for r in parts[k]]
        out[k] = [W.Run(r.s.moved(f) if k != "courses" else r.s, j, r.name) for r, j, f in made]
        shapes[k] = [f for _, _, f in made]
    return out, shapes


def laid(parts, dense, relief, rows=0.45):
    """the light parts as the rules lay them, and their far copies (LOD1): the merlons and the rolls as an even net over the generated ones (net.py), the
    courses lightened row by row, so that the same stones lie in the same places. relief: the normal picture"""
    parts, shapes = grooved(parts)
    near, far = net.even(parts, dense, shapes)
    far["courses"] = [W.Run(light.half(r.s, rows, round_=False, relief=relief), r.joints, r.name) for r in parts["courses"]]
    return {**parts, **near}, far


def crowned(parts, dense, relief, foot=0.5, courses=0.45):
    """the light parts of a tower as the rules stack them, and their far copies: the crown as an even net over the generated one (dense, net.crown)"""
    surface, islands = net.Surface(dense), net.Islands(parts["crown"], inner=9)
    far = dict(foot=light.half(parts["foot"], foot), crown=net.crown(surface, islands, near=False))
    far["courses"] = [(light.half(s, courses, round_=True, relief=relief), h, j) for s, h, j in parts["courses"]]
    return {**parts, "crown": net.crown(surface, islands)}, far


def tilted(s, line, x, y0):
    """the whole soup turned about the axis' point at height y0 until the seam `line` (heights over the unrolled x), a leaning plane, lies level"""
    a = x / R
    c = np.linalg.lstsq(np.stack([np.ones_like(a), np.sin(a) * BODY, np.cos(a) * BODY], 1), line, rcond=None)[0]
    n = np.array([-c[1], 1.0, -c[2]])
    n /= np.linalg.norm(n)
    v = np.cross(n, [0, 1.0, 0])
    k = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    M = (np.eye(3) + k + k @ k / (1 + n[1])).astype(np.float32)
    o = np.array([0, y0, 0], np.float32)
    return S.Soup((s.P - o) @ M.T + o, s.N @ M.T, s.UV), float(np.degrees(np.arccos(n[1])))


def tower(path, quarter, seams, tris=7000, size=2048, rings=2, skip=(2,)):
    """foot (its rings), courses, crown (collar ring, floor, merlons) of the generated tower, scaled so that its foot stands 0.4 m out of the radius R.
    skip: courses with a sliver of a stone in them, not to be laid. tris None: only the generated crown itself"""
    s, pic = S.load(path)
    s = turned(s, 90 * quarter)
    s, fit = T.upright(s)
    print("tower", len(s), "triangles; leaned by", np.round([f[0] for f in fit], 3))
    lo, hi = s.box()
    s = S.Soup((s.P * (2 * (R + 0.4) / max(hi[0] - lo[0], hi[2] - lo[2]))).astype(np.float32), s.N, s.UV)
    n = len(seams) - 1  # the last seam is the one under the crown's ring
    D, x, y = S.front(T.unrolled(s, R), 0.03)
    G = [g * s.box()[1][1] for g in seams]
    L = [Q.level(D, y, g, 0.35 if i < rings else 0.8, 16, smooth=12) for i, g in enumerate(G)]
    to = [0.0] + [float(l.mean()) for l in L]
    print("seams at", np.round(to, 2), "crooked by", np.round([np.ptp(l) for l in L], 2))
    # the crown was built leaning: it is turned level as a whole, then its seam pulled straight
    crown, deg = tilted(s, L[-1], x, to[-1])
    print("crown turned by", round(deg, 1), "degrees")
    C0, x1, y1 = S.front(T.unrolled(crown, R), 0.03)
    l1 = Q.level(C0, y1, to[-1], 0.35, 16, smooth=12)
    high = float(np.percentile(crown.P[:, :, 1], 99.95))
    crown = T.bend(crown, R, [even(0), over(x1, l1), even(to[-1] + 1.0), even(high)], [0, to[-1], to[-1] + 1.0, high])
    s = T.bend(s, R, [even(0)] + [over(x, l) for l in L] + [even(s.box()[1][1] + 2)], to + [s.box()[1][1] + 2])
    s = s.cut(1, to[-1] + 0.02, -1) + crown.cut(1, to[-1] - 0.02, 1)
    dense = T.ring(s, to[-1], s.box()[1][1] + 0.01)
    if tris is None:
        return dense
    J = [T.joints(T.ring(s, to[i], to[i + 1]), R) for i in range(rings, n + 1)]
    l, *pics = light.lighten(s, pic["base"], tris, size)
    for i, j in enumerate(J):
        print(
            "   course", i, "height", round(to[rings + i + 1] - to[rings + i], 2), "stones", np.round(np.diff(np.r_[j, j[:1] + 2 * np.pi]) * BODY, 2).tolist()
        )

    def apart(l):
        C = [(T.ring(l, to[i], to[i + 1]), to[i + 1] - to[i], j) for i, j in zip(range(rings, n + 1), J) if i - rings not in skip]
        return dict(foot=T.ring(l, 0, to[rings]), courses=C, crown=T.ring(l, to[-1], l.box()[1][1] + 0.01))

    near, far = crowned(apart(l), dense, light.whole(*pics)[1])
    return dict(parts=near, far=far, pics=pics, tris=len(l))


def gate(path, quarter, arch, tris=12000, size=2048):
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
    return dict(soup=lifted(l, -0.08, 0), far=lifted(light.half(l, 0.55), -0.08, 0), pics=pics, tris=len(l))


def ladder(path, quarter, tris=1600, size=1024, width=0.85, length=6.45, rungs=(0.2906, 0.711)):
    """straightened, `width` wide; the piece between two of its rungs repeated until it is `length` long. rungs: two places half way between two rungs
    (parts of its height), so that the step stays the same where the pieces meet"""
    s, pic = S.load(path)
    s = facing(s, quarter)
    lo, hi = s.box()
    s = stood(s, 1 / (hi[1] - lo[1]))
    p = s.P.reshape(-1, 3)
    ys = np.linspace(0.05, 0.95, 19)
    q = [p[np.abs(p[:, 1] - y) < 0.006] for y in ys]
    cx, cz = (np.polyfit(ys, [(a[:, k].min() + a[:, k].max()) / 2 for a in q], 3) for k in (0, 2))
    wide = np.median([np.ptp(a[:, 0]) for a in q])

    def f(p):
        o = p.copy()
        y = np.clip(p[:, 1], 0.02, 0.98)
        o[:, 0] -= np.polyval(cx, y)
        o[:, 2] -= np.polyval(cz, y)
        return o * (width / wide)

    s = s.moved(f)
    k = width / wide
    print("ladder", len(s), "triangles;", round(k, 2), "m long at", width, "m; leaned by", round(float(np.ptp(np.polyval(cz, ys))) * k, 2), "m")
    l, *pics = light.lighten(s, pic["base"], tris, size, reach=0.02)
    a, b = rungs[0] * k, rungs[1] * k
    times = max(1, int(round((length - k) / (b - a))) + 1)

    def long(l):
        m = K.longer(l, 1, a, b, times)
        high = m.box()[1][1]
        return K.spread(m, 1, [0, high], [0, length])

    return dict(soup=long(l), far=long(light.half(l)), pics=pics, tris=len(l), times=times)


if __name__ == "__main__":
    name, path, to = sys.argv[1:4]
    made = globals()[name](path, **MODELS[name])
    with open(to, "wb") as f:
        pickle.dump(made, f)
    print(name, made["tris"], "triangles ->", to)

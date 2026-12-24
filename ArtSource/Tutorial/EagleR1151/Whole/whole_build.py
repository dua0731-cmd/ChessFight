"""Builds the second royal eagle (R1151) in Blender: whole forms on one skeleton, one skinned mesh, one material.

  python whole_build.py <out folder>       (needs bpy, numba, scikit-image, scipy and xatlas from pip; no Blender window)

The solids of forms.py are cut into a fine mesh, what nobody can see is dropped, and the rest is made light; the carving goes
into the normal map (whole_tex.py). The files are named as the first eagle's (../eagle_build.py), which are the game's own.
"""
import os, sys, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import numpy as np
import bpy
from PIL import Image
from scipy.ndimage import distance_transform_edt
from skimage.measure import marching_cubes
import xatlas
import eagle_build as B
import forms as F
import whole_gen as W
import whole_tex as X
import pose as Q
from shapes import V, smooth

SIZE = 2048
# triangles: the halves are mirrored, the wing and the foot are there twice
LIGHT = {W.HEAD: 2700, W.TRUNK: 1500, W.TAIL: 520, W.WING: 3000, W.FOOT_: 900}
HALVES = (W.HEAD, W.TRUNK, W.TAIL)
clock = time.time()


def say(*a):
    print(f"{time.time() - clock:6.1f}", *a, flush=True)


# ---------------------------------------------------------------- the light mesh

def fine(which):
    c = W.CELL[which]
    ax = [np.arange(a, b + c, c) for a, b in W.BOX[which]]
    f = F.field(which, *ax, W.leaves(which))
    v, q, _, _ = marching_cubes(f, 0.0)
    return v * c + np.array([a[0] for a in ax]), q.astype(np.int64)


def inside(which, p):
    return F.look(which, np.ascontiguousarray(p, dtype=np.float64), W.leaves(which))[:, 0]


# what lies deeper than that in another solid is not seen, however it moves
HIDDEN = {W.HEAD: ((W.TRUNK, .075),), W.TRUNK: ((W.HEAD, .115),), W.TAIL: ((W.TRUNK, .055),), W.WING: ((W.TRUNK, .110),), W.FOOT_: ((W.TRUNK, .035),)}


def seen(which, v, q):
    keep = np.ones(len(q), bool)
    mid = v[q].mean(1)
    for other, deep in HIDDEN[which]:
        keep &= inside(other, mid) > -deep
    q = q[keep]
    used, at = np.unique(q, return_inverse=True)
    return v[used], at.reshape(-1, 3)


def lighter(v, q, n):
    me = bpy.data.meshes.new("fine")
    me.from_pydata(v.tolist(), [], q.tolist())
    o = bpy.data.objects.new("fine", me)
    bpy.context.scene.collection.objects.link(o)
    m = o.modifiers.new("d", "DECIMATE")
    m.ratio = n / len(q)
    m.use_collapse_triangulate = True
    e = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    e.calc_loop_triangles()
    a = np.empty(len(e.vertices) * 3)
    e.vertices.foreach_get("co", a)
    t = np.empty(len(e.loop_triangles) * 3, np.int64)
    e.loop_triangles.foreach_get("vertices", t)
    bpy.data.objects.remove(o)
    return a.reshape(-1, 3), t.reshape(-1, 3)


def rims(q):
    """The points on an open edge."""
    e = np.sort(np.concatenate([q[:, [0, 1]], q[:, [1, 2]], q[:, [2, 0]]]), 1)
    u, n = np.unique(e, axis=0, return_counts=True)
    return np.unique(u[n == 1])


def solids():
    out = {}
    for w in range(5):
        v, q = seen(w, *fine(w))
        a, t = lighter(v, q, LIGHT[w])
        r = rims(t)
        if w in HALVES:
            # (the cut through the middle stays in the middle)
            r = r[np.abs(a[r, 0]) < .012]
            a[r, 0] = 0.
            a[np.abs(a[:, 0]) < 1e-5, 0] = 0.
        # onto the solid again, but for the open edges
        free = np.ones(len(a), bool)
        free[rims(t)] = False
        a[free] = F.onto(w, np.ascontiguousarray(a[free]), W.leaves(w), 2)[0]
        if w in HALVES:
            a[:, 0] = np.maximum(a[:, 0], 0.)
        # (what fell together)
        area = np.linalg.norm(np.cross(a[t[:, 1]] - a[t[:, 0]], a[t[:, 2]] - a[t[:, 0]]), axis=1)
        t = clean(t[area > 1e-9])
        used, at = np.unique(t, return_inverse=True)
        a, t = a[used], at.reshape(-1, 3)
        out[w] = (a, t)
        say(f"solid {w}: {len(q)} triangles, {len(t)} light")
    return out


# ---------------------------------------------------------------- what follows what

BEHIND = .36


def neck(p):
    """Head, the neck's two bones and the body share the ruff by how far a point is above the ruff's rim, which lies low on the
    breast and high on the back: the rim stays on the body whichever way the head turns."""
    h = ((p[:, 2] + .20) - (p[:, 1] + .90) * .62) / 1.177
    # (behind, more of it: drawn back, the neck would push the leaves' middles under the back and leave their tips out)
    h = h - BEHIND * smooth(-.36, .02, p[:, 1])
    head = smooth(.20, .50, h)
    n2 = smooth(.06, .34, h) * (1 - head)
    n1 = smooth(-.04, .18, h) * (1 - head - n2)
    return {"Head": head, "Neck2": n2, "Neck1": n1, "Body": 1 - head - n2 - n1}


def bones_of(which, p):
    """{bone: share} for points of a solid's left half."""
    x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]
    n = len(p)
    s = lambda a, b, t: smooth(a, b, t) if a < b else 1 - smooth(b, a, t)
    if which == W.HEAD:
        w = neck(p)
        d = np.array([F.brow(*q) for q in p])
        b = s(.075, .012, d) * s(.60, .70, z) * w["Head"]
        lk = F.look(W.HEAD, np.ascontiguousarray(p, dtype=np.float64), W.leaves(W.HEAD))
        seeds = W.leaves(W.HEAD)[np.maximum(lk[:, 1].astype(int), 0), F.SEED]
        c = np.where((lk[:, 1] >= 0) & (seeds >= 30), s(.30, .75, lk[:, 2]), 0.) * w["Head"] * (1 - b)
        w["Head"] = w["Head"] - b - c
        w["Brow_L"], w["CrestMid"] = b, c
        return w
    if which == W.TRUNK:
        d = np.array([F.thigh(q[0], q[1], q[2]) - F.trunk(*q) for q in np.stack([x, y, z], -1)])
        t = s(.07, -.12, d)
        k = s(-.35, -.47, z) * t
        c = s(-.22, -.62, y) * (1 - t)
        r = s(.52, .86, y) * .35 * (1 - t)
        return {"Thigh_L": t - k, "Shank_L": k, "Chest": c, "Tail": r, "Body": 1 - t - c - r}
    if which == W.TAIL:
        root = V(0, .56, 0)
        ang = np.degrees(np.arctan2(x, np.maximum(y - root[1], 1e-3)))
        t = s(5., 27., ang) * s(.10, .34, np.hypot(x, y - root[1]))
        return {"Tail": 1 - t, "TailS_L": t}
    if which == W.FOOT_:
        o = p - W.FOOT
        front = s(.03, -.03, o[:, 1])
        on = np.hypot(o[:, 0], o[:, 1])
        low = s(.10, .03, o[:, 2])
        shank = s(-.70, -.61, z)
        toe = s(.075, .135, on) * low * (1 - shank)
        claw = s(.24, .31, np.where(o[:, 1] > 0, on * 1.25, on)) * toe
        return {"Shank_L": shank, "Foot_L": 1 - shank - toe, "Toe1_L": (toe - claw) * front, "Claw1_L": claw * front, "Toe2_L": (toe - claw) * (1 - front), "Claw2_L": claw * (1 - front)}
    # The wing is one skin: along its front it follows the arm's bones, behind them the feathers' own - from the body out T1,
    # S2, S1 and the five long ones - each point the two whose lines it lies between. So it opens and shuts like a fan.
    line = np.interp(x, [q[0] for q in ARM], [q[1] for q in ARM])
    # (deep behind the elbow, which goes far back past the feathers' roots as the wing shuts)
    deep = np.interp(x, [q[0] for q in ARM], (.20, .42, .15, .085))
    back = y - line
    front = s(1., .28, back / deep) * s(W.HANDEND[0] + .06, W.HANDEND[0] - .06, x)
    fan = [(name, root, W.plane_dir(ang)) for name, _, root, ang, _, _ in W.flights()]
    fan = sorted(fan, key=lambda q: q[2][0])                                      # (T1 first, the outermost last)
    aside = np.stack([(x - r[0]) * d[1] - (y - r[1]) * d[0] for _, r, d in fan], 1)  # (+ : further out than that line)
    share = np.zeros((n, len(fan)))
    k = np.clip((aside > 0).sum(1) - 1, 0, len(fan) - 2)
    i = np.arange(n)
    t = np.clip(aside[i, k] / np.maximum(aside[i, k] - aside[i, k + 1], 1e-4), 0, 1)
    share[i, k], share[i, k + 1] = 1 - t, t
    out = {name + "_L": (1 - front) * share[:, j] for j, (name, _, _) in enumerate(fan)}
    # (by the body it stays with the body)
    near = s(.62, .34, x + .25 * np.minimum(back, 0.)) * (1 - front)
    for b in out:
        out[b] = out[b] * (1 - near)
    fore, hand = s(.77, .97, x), s(1.32, 1.48, x)
    root = front * s(.44, .24, x)
    front = front - root
    out["Humerus_L"], out["Forearm_L"], out["Hand_L"], out["Body"] = front * (1 - fore), front * (fore - hand), front * hand, root + near
    return out


ARM = (W.SHOULDER, W.ELBOW, W.WRIST, W.HANDEND)


# ---------------------------------------------------------------- all of it in one mesh

def charts(light, skins, extra):
    """Where on the sheet every triangle lies: the solids' own cuts, and a rectangle for each skin of the pieces apart."""
    names = sorted(skins)

    def pack(d):
        a = xatlas.Atlas()
        for w in light:
            a.add_mesh(light[w][0].astype(np.float32), light[w][1].astype(np.uint32))
        for k in names:
            x, y = skins[k].w / extra, skins[k].h / extra
            a.add_mesh(np.array([[0, 0, 0], [x, 0, 0], [x, y, 0], [0, y, 0]], np.float32), np.array([[0, 1, 2], [0, 2, 3]], np.uint32))
        c, p = xatlas.ChartOptions(), xatlas.PackOptions()
        c.max_iterations, c.max_cost, c.normal_deviation_weight, c.normal_seam_weight = 3, 7.0, 1.6, 1.0
        p.resolution, p.texels_per_unit, p.padding, p.bilinear = SIZE, d, 5, True
        p.rotate_charts = True
        a.generate(c, p)
        return a
    lo, hi, best = 300., 1100., None
    for _ in range(8):
        m = (lo + hi) / 2
        a = pack(m)
        if a.atlas_count == 1 and a.width <= SIZE and a.height <= SIZE:
            lo, best = m, a
        else:
            hi = m
    say(f"sheet: {best.chart_count} cuts, {lo:.0f} points a metre, {best.utilization * 100 if np.isscalar(best.utilization) else best.utilization}% used")
    uv = {}
    for i, w in enumerate(light):
        vm, idx, t = best[i]
        uv[w] = t[idx].astype(np.float64)              # (triangles, 3 corners, 2)
        assert np.array_equal(vm[idx], light[w][1])
    rect = {}
    for j, k in enumerate(names):
        vm, idx, t = best[len(light) + j]
        at = np.empty((4, 2))
        at[vm[idx].ravel()] = t[idx].reshape(-1, 2)
        rect[k] = at                                   # (its corners: bottom left, bottom right, top right, top left)
    return uv, rect


def across(b):
    """A bone's name on the other side."""
    return b[:-1] + {"L": "R", "R": "L"}[b[-1]] if b[-2:] in ("_L", "_R") else b


def whole(light, uv, rect, parts):
    """One mesh: the solids with their other halves, then the pieces. (points, triangles, uv by corner, {bone: shares}, which)"""
    vs, qs, ts, ws, which, at = [], [], [], [], [], 0

    def put(v, q, t, w, k):
        nonlocal at
        vs.append(v)
        qs.append(np.asarray(q) + at)
        ts.append(t)
        ws.append((at, len(v), w))
        which.append(np.full(len(q), k))
        at += len(v)
    for w, (v, q) in light.items():
        share = bones_of(w, v)
        if w in HALVES:
            mid = v[:, 0] == 0.
            other = np.where(mid, np.arange(len(v)), len(v) + np.cumsum(~mid) - 1)
            allv = np.concatenate([v, v[~mid] * np.array([-1, 1, 1])])
            names = sorted(set(share) | {across(b) for b in share})
            both = {}
            for b in names:
                own, oth = share.get(b), share.get(across(b))
                own = np.zeros(len(v)) if own is None else own
                oth = np.zeros(len(v)) if oth is None else oth
                a = np.concatenate([own, oth[~mid]])
                if across(b) != b:
                    a[:len(v)][mid] = ((own + oth) * .5)[mid]
                both[b] = a
            flat = np.all(v[q][:, :, 0] == 0., 1)
            q, t = q[~flat], uv[w][~flat]
            put(allv, np.concatenate([q, other[q][:, ::-1]]), np.concatenate([t, t[:, ::-1]]), both, w)
            which[-1][len(q):] = 10 + w                # (painted once: the other half shares it)
        else:
            put(v, q, uv[w], share, w)
            put(v * np.array([-1, 1, 1]), q[:, ::-1], uv[w][:, ::-1], {across(b): s for b, s in share.items()}, 10 + w)
    for p in parts:
        r = rect[p.island]
        q, t = [], []
        for f, c in zip(p.f, p.uv):
            for i in range(1, len(f) - 1):
                q.append((f[0], f[i], f[i + 1]))
                t.append([c[0], c[i], c[i + 1]])
        c = np.clip(np.array(t, dtype=float), 0, 1)
        put(p.v, q, r[0] + c[..., :1] * (r[1] - r[0]) + c[..., 1:] * (r[3] - r[0]), {b: np.broadcast_to(np.asarray(k, float), (len(p.v),)) for b, k in p.w.items()}, 20)
    w = {}
    for a, n, share in ws:
        for b, k in share.items():
            w.setdefault(b, np.zeros(at))[a:a + n] += k
    # (four bones a point, as the game takes them)
    names = sorted(w)
    m = np.clip(np.stack([w[b] for b in names], 1), 0, None)
    m[m < .012] = 0
    least = np.sort(m, 1)[:, -4][:, None]
    m = np.where(m >= least, m, 0)
    m /= m.sum(1, keepdims=True)
    return np.concatenate(vs), np.concatenate(qs), np.concatenate(ts), {b: m[:, i] for i, b in enumerate(names) if m[:, i].any()}, np.concatenate(which)


def clean(q):
    """The triangles without those that fell flat or on another one."""
    s = np.sort(q, 1)
    ok = (s[:, 0] != s[:, 1]) & (s[:, 1] != s[:, 2])
    _, first, n = np.unique(s, axis=0, return_index=True, return_counts=True)
    twice = np.isin(np.arange(len(q)), first[n > 1]) | ~np.isin(np.arange(len(q)), first)
    return q[ok & ~twice]


def blender(v, q, t):
    me = bpy.data.meshes.new("TU_Eagle_Mesh")
    me.vertices.add(len(v))
    me.vertices.foreach_set("co", v.ravel())
    me.loops.add(len(q) * 3)
    me.loops.foreach_set("vertex_index", q.ravel().astype(np.int32))
    me.polygons.add(len(q))
    me.polygons.foreach_set("loop_start", np.arange(0, len(q) * 3, 3, dtype=np.int32))
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", t.ravel())
    me.polygons.foreach_set("use_smooth", np.ones(len(q), bool))
    me.update(calc_edges=True)
    assert not me.validate(verbose=True)
    return me


def corner_normals(me, k):
    n = np.empty(k * 9, np.float32)
    me.corner_normals.foreach_get("vector", n)
    return n.reshape(k, 3, 3).astype(float)


def shut(v, q, t, w, which, n):
    """The wing's top behind the elbow turns inside out as the wing shuts, and the game draws one side only: the triangles that do
    are there a second time the other way round (with their own normals: those still look outward then)."""
    Q.use(W)
    names = list(w)
    m = np.stack([w[b] for b in names], 1)
    top = np.nonzero(((which == W.WING) | (which == 10 + W.WING)) & (n[:, :, 2].mean(1) > .1))[0]
    out = np.zeros(len(top), bool)
    for x in (.35, .5, .65, .8, .9, 1.):
        b = Q.Bird()
        Q.glide(b)
        Q.fold(b, x)
        D, P = Q.solve(b)
        def bent(p, turn):
            a = np.zeros_like(p)
            for i, k in enumerate(names):
                a += m[q[top]][..., i, None] * ((p - (0 if turn else Q.REST[k][0])) @ D[k].T + (0 if turn else P[k]))
            return a
        c, s = bent(v[q[top]], False), bent(n[top], True).mean(1)
        out |= np.sum(np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0]) * s, 1) < 0
    k = top[out]
    used, at = np.unique(q[k], return_inverse=True)
    q2 = at.reshape(-1, 3)[:, ::-1] + len(v)
    say(f"turned wing: {len(k)} triangles twice")
    # (a little under the skin, or a renderer that traces rays finds the two at one place)
    m2 = np.zeros((len(v), 3))
    np.add.at(m2, q[k].ravel(), n[k].reshape(-1, 3))
    m2 = m2[used] / np.linalg.norm(m2[used], axis=1, keepdims=True)
    return (np.concatenate([v, v[used] - m2 * .003]), np.concatenate([q, q2]), np.concatenate([t, t[k][:, ::-1]]), {b: np.concatenate([a, a[used]]) for b, a in w.items()},
            np.concatenate([which, np.full(len(k), 30)]), np.concatenate([n, n[k][:, ::-1]]))


def frames(me, k):
    """Each corner's normal, tangent and side, as the game works them out (mikktspace)."""
    me.calc_tangents(uvmap="UVMap")
    n, t, s = np.empty(k * 9, np.float32), np.empty(k * 9, np.float32), np.empty(k * 3, np.float32)
    me.loops.foreach_get("normal", n)
    me.loops.foreach_get("tangent", t)
    me.loops.foreach_get("bitangent_sign", s)
    me.free_tangents()
    return n.reshape(k, 3, 3).astype(float), t.reshape(k, 3, 3).astype(float), s.reshape(k, 3).astype(float)


# ---------------------------------------------------------------- the sheet

def around(n):
    """Looks about a normal, more of them along it."""
    i = np.arange(n) + .5
    r, a = np.sqrt(i / n), i * 2.399963
    return np.stack([r * np.cos(a), r * np.sin(a), np.sqrt(1 - r * r)], -1)


def shadow(which, p):
    """The shade one solid throws on another that hardly moves against it."""
    d = {W.TRUNK: (W.HEAD, .16, .42), W.TAIL: (W.TRUNK, .16, .40), W.FOOT_: (W.TRUNK, .07, .45)}.get(which)
    if d is None:
        return np.ones(len(p))
    return 1 - d[2] * (1 - smooth(0., d[1], np.maximum(inside(d[0], p), 0.)))


def sheet(me, v, q, t, which, rect, skins):
    n, tan, side = frames(me, len(q))
    col, nor = np.zeros((SIZE, SIZE, 3), np.float32), np.zeros((SIZE, SIZE, 3), np.float32)
    nor[..., 2] = 1
    met, smo = np.zeros((SIZE, SIZE), np.float32), np.full((SIZE, SIZE), .5, np.float32)
    done = np.zeros((SIZE, SIZE), bool)
    for w in range(5):
        i = np.nonzero(which == w)[0]
        tid, bar = X.raster(t[i], SIZE)
        yy, xx = np.nonzero(tid >= 0)
        k = i[tid[yy, xx]]
        b = np.empty((len(k), 3))
        b[:, 1:] = bar[yy, xx]
        b[:, 0] = 1 - b[:, 1] - b[:, 2]
        mixed = lambda a: np.einsum("ij,ij...->i...", b, a[k])
        p = mixed(v[q])
        nn, tt = mixed(n), mixed(tan)
        bb = np.cross(nn, tt) * side[k, 0][:, None]
        lv = W.leaves(w)
        at, m = F.onto(w, np.ascontiguousarray(p), lv, 5)
        # (a point that slid far off, or onto the other side of a thin edge, stays as it was)
        off = (np.linalg.norm(at - p, axis=1) > .05) | (np.sum(m * nn, 1) < -.2)
        at[off], m[off] = p[off], nn[off] / np.linalg.norm(nn[off], axis=1, keepdims=True)
        c, me_, sm, m2 = X.paint(w, at, m, lv)
        # the shade: a quarter of the points, spread out again
        small = np.full((SIZE // 2, SIZE // 2), -1, np.int64)
        small[yy // 2, xx // 2] = np.arange(len(k))
        sy, sx = np.nonzero(small >= 0)
        s = small[sy, sx]
        o = F.shade(w, np.ascontiguousarray(at[s] + m[s] * .003), np.ascontiguousarray(m[s]), lv, around(20), .16)
        img = np.zeros((SIZE // 2, SIZE // 2), np.float32)
        img[sy, sx] = o
        j = distance_transform_edt(small < 0, return_distances=False, return_indices=True)
        img = img[tuple(j)]
        big = np.asarray(Image.fromarray(img, "F").resize((SIZE, SIZE), Image.BILINEAR))
        o = big[yy, xx] * shadow(w, at)
        c = X.tint(c, 1 - (.62 if w != W.FOOT_ else .5) * (1 - np.clip(o * 1.12, 0, 1)))
        # into the light mesh's own frame
        d = np.stack([np.sum(m2 * tt, 1), np.sum(m2 * bb, 1), np.sum(m2 * nn, 1)], -1)
        d[:, 2] = np.maximum(d[:, 2], .08)
        d /= np.linalg.norm(d, axis=1, keepdims=True)
        col[yy, xx], nor[yy, xx], met[yy, xx], smo[yy, xx] = c, d, me_, sm
        done[yy, xx] = True
        say(f"painted {w}: {len(k)} points, {off.mean() * 100:.1f}% left as they were")
    # the pieces apart: each skin in its rectangle, however that lies
    for name, r in rect.items():
        k = skins[name]
        tri = np.array([[r[0], r[1], r[2]], [r[0], r[2], r[3]]])
        tid, bar = X.raster(tri, SIZE)
        yy, xx = np.nonzero(tid >= 0)
        a, b = bar[yy, xx, 0].astype(float), bar[yy, xx, 1].astype(float)
        first = tid[yy, xx] == 0
        u, w_ = np.where(first, a + b, a), np.where(first, b, a + b)
        col[yy, xx], met[yy, xx], smo[yy, xx] = X.sample(k.c, u, w_), X.sample(k.m, u, w_), X.sample(k.s, u, w_)
        # its height's slope along its own sides, turned as the rectangle lies
        wide, high = np.linalg.norm(r[1] - r[0]) * SIZE, np.linalg.norm(r[3] - r[0]) * SIZE
        gy, gx = np.gradient(k.z.astype(np.float64))
        gu, gv = X.sample(gx, u, w_) * k.w / wide * 640, X.sample(-gy, u, w_) * k.h / high * 640
        eu, ev = (r[1] - r[0]) / np.linalg.norm(r[1] - r[0]), (r[3] - r[0]) / np.linalg.norm(r[3] - r[0])
        d = np.stack([-gu * eu[0] - gv * ev[0], -gu * eu[1] - gv * ev[1], np.ones(len(u))], -1)
        nor[yy, xx] = d / np.linalg.norm(d, axis=1, keepdims=True)
        done[yy, xx] = True
    j = distance_transform_edt(~done, return_distances=False, return_indices=True)
    col, nor, met, smo = (a[tuple(j)] for a in (col, nor, met, smo))
    say("sheet full")
    b8 = lambda a: (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)
    z = np.zeros_like(met)
    return b8(col), b8(nor * .5 + .5), b8(np.stack([met, z, z, smo], -1))


def build(out):
    os.makedirs(out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    light = solids()
    parts = W.pieces()
    skins = X.small()
    uv, rect = charts(light, skins, 540.)
    v, q, t, w, which = whole(light, uv, rect, parts)
    n = corner_normals(blender(v, q, t), len(q))
    v, q, t, w, which, n = shut(v, q, t, w, which, n)
    me = blender(v, q, t)
    me.normals_split_custom_set(n.reshape(-1, 3).tolist())
    col, nor, met = sheet(me, v, q, t, which, rect, skins)
    for name, a in (("BaseColor", col), ("Normal", nor), ("MetalSmooth", met)):
        Image.fromarray(a).save(os.path.join(out, f"TU_EagleCarved_{name}.png"))
    me.materials.append(B.material(out))
    o = bpy.data.objects.new("TU_Eagle_Mesh", me)
    bpy.context.scene.collection.objects.link(o)
    for b, k in w.items():
        g = o.vertex_groups.new(name=b)
        for i in np.nonzero(k > 0)[0]:
            g.add([int(i)], float(k[i]), "REPLACE")
    B.G = W
    r = B.rig()
    o.parent = r
    o.modifiers.new("Armature", "ARMATURE").object = r
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "TU_Eagle.blend"), compress=True)
    B.export(out, o, r)
    corners = np.unique(np.concatenate([q.reshape(-1, 1), np.round(t.reshape(-1, 2) * 1e5)], 1), axis=0)
    say(f"{len(parts)} pieces apart, {len(v)} points ({len(corners)} with the sheet's cuts), {len(q)} triangles, {len(r.data.bones)} bones")


if __name__ == "__main__":
    build(os.path.abspath(sys.argv[1]))

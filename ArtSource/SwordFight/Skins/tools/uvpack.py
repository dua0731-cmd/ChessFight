# Sword skins Set1: one UV set with large islands and no two faces on the same texels.
# Blender's Smart project cut the king's decimated reliefs (cords, frets) into 24 000 islands, 20 000 of them of one or two faces:
# as many seams, and twice the vertices in Unity. So the islands are made here (2 400): each
# face takes one of 26 directions, pulled to its neighbours' (the flanks of a cord stay with the grip they lie on), an island
# is seen along its direction, none is thinner than MIN texels. Then Blender packs them, and faces that lie on others' texels
# (folds, found as in Set3/tools/uvpack.py) are cut loose.
import bpy
import numpy as np
R, MIN = 2048, 3.0
def read(me):
    a = np.empty(len(me.loops) * 2, np.float32); me.uv_layers[0].uv.foreach_get("vector", a); return a.reshape(-1, 3, 2)
def overlaps(uv, R=R):
    """faces (the smaller of each pair) that lie on another's texel centres, how many texels are taken, faces on no texel at all"""
    t = uv * R - .5; d1, d2 = t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]; D = d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]; order = np.argsort(-np.abs(D))
    who = np.full((R, R), -1, np.int32); off = {}; empty = 0; lo, hi = np.ceil(t.min(1)).astype(int), np.floor(t.max(1)).astype(int)
    for f in order:                                        # big faces first: the later, smaller one is the one to move
        (x0, y0), (x1, y1) = lo[f], hi[f]
        if x1 < x0 or y1 < y0 or abs(D[f]) < 1e-9: empty += 1; continue
        X, Y = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1)); a = t[f, 0]
        u = ((X - a[0]) * d2[f, 1] - (Y - a[1]) * d2[f, 0]) / D[f]; v = (d1[f, 0] * (Y - a[1]) - d1[f, 1] * (X - a[0])) / D[f]
        m = (u > .01) & (v > .01) & (u + v < .99); yy, xx = Y[m] % R, X[m] % R; w = who[yy, xx]; n = int((w >= 0).sum()); empty += not m.any()
        if n: off[int(f)] = n
        who[yy[w < 0], xx[w < 0]] = f
    return off, int((who >= 0).sum()), empty
def pack(shape):
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.pack_islands(margin_method='FRACTION', margin=0.001, shape_method=shape, rotate=True, scale=True); bpy.ops.object.mode_set(mode='OBJECT')
def geometry(me):
    """corners, normals and areas of the triangles; pairs of faces that share an edge (both ways round) and the edge's length"""
    v = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", v); v = v.reshape(-1, 3); q = np.empty(len(me.loops), np.int32); me.loops.foreach_get("vertex_index", q); q = q.reshape(-1, 3); c = v[q].astype(np.float64)
    n = np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0]); A = np.linalg.norm(n, axis=1) / 2; n /= np.maximum(2 * A, 1e-18)[:, None]
    e = np.sort(np.concatenate([q[:, [0, 1]], q[:, [1, 2]], q[:, [2, 0]]]), 1).astype(np.int64); f = np.tile(np.arange(len(q)), 3); k = e[:, 0] * (q.max() + 1) + e[:, 1]; o = np.argsort(k, kind="stable"); s = np.nonzero(k[o][1:] == k[o][:-1])[0]
    a, b = f[o][s], f[o][s + 1]; w = np.linalg.norm(v[e[o][s, 0]] - v[e[o][s, 1]], axis=1); return c, n, A, np.r_[a, b], np.r_[b, a], np.r_[w, w]
def groups(n, a, b):
    """connected pieces over the pairs a-b: a number for every face"""
    g = np.arange(n)
    while True:
        h = g.copy(); np.minimum.at(h, a, g[b]); h = h[h]
        if (h == g).all(): return np.unique(g, return_inverse=True)[1]
        g = h
def charts(me):
    c, n, A, a, b, w = geometry(me); N = len(n); D = np.array([(x, y, z) for x in (-1, 0, 1) for y in (-1, 0, 1) for z in (-1, 0, 1) if x or y or z], float); D /= np.linalg.norm(D, axis=1)[:, None]
    s = n * A[:, None]
    for _ in range(4): t = s.copy(); np.add.at(t, a, s[b] * .5); s = t
    s /= np.maximum(np.linalg.norm(s, axis=1), 1e-18)[:, None]; dot = n @ D.T; ok = dot > .34; ok[np.arange(N), dot.argmax(1)] = True
    base = np.where(ok, .5 * dot + .8 * (s @ D.T), -9); lab = base.argmax(1); per = np.maximum(np.bincount(a, w, N), 1e-12)
    def votes(l): v = np.zeros((N, 26)); np.add.at(v, (a, l[b]), w); return v / per[:, None]
    for _ in range(30): lab = (base + 1.2 * votes(lab)).argmax(1)
    dens = R * np.sqrt(.55 / A.sum())                      # about what the packing will give, texels a unit
    for lim in (12, 40, 90, 160):                          # small islands go over to a neighbour that still sees them
        for _ in range(4):
            same = lab[a] == lab[b]; g = groups(N, a[same], b[same]); area = np.bincount(g, A * dens ** 2)[g]
            v = votes(lab); v[np.arange(N), lab] = 0; v[dot < .12] = 0; go = (area < lim) & (v.max(1) > 0)
            if not go.any(): break
            lab[go] = v[go].argmax(1)
    same = lab[a] == lab[b]; g = groups(N, a[same], b[same]); d = D[lab]; h = np.where(np.abs(d[:, 2:]) < .9, [[0., 0., 1.]], [[0., 1., 0.]]); x = np.cross(h, d); x /= np.linalg.norm(x, axis=1)[:, None]; y = np.cross(d, x)
    return np.stack([(c * x[:, None]).sum(2), (c * y[:, None]).sum(2)], 2) * dens, g
def spread(uv, g):
    """islands no thinner than MIN texels, each at a place of its own"""
    k = g.max() + 1; lo, hi = np.full((k, 2), 1e9), np.full((k, 2), -1e9)
    for i in range(3): np.minimum.at(lo, g, uv[:, i]); np.maximum.at(hi, g, uv[:, i])
    sc = np.minimum(np.maximum(MIN / np.maximum(hi - lo, 1e-6), 1), 1e4); out = (uv - lo[g][:, None]) * sc[g][:, None]; m = int(np.ceil(np.sqrt(k)))
    return (out + np.stack([g % m, g // m], 1)[:, None] * max((hi - lo).max(), MIN) * 1.1) / R
def unwrap(ob, rounds=4, shape='CONCAVE'):
    me = ob.data
    while me.uv_layers: me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name="UVMap"); base, g = charts(me)
    for i in range(rounds):
        me.uv_layers[0].uv.foreach_set("vector", spread(base, g).astype(np.float32).ravel()); pack(shape); off, used, empty = overlaps(read(me))
        print(f"UV {ob.name} round {i}: {g.max() + 1} islands, {used / R ** 2:.1%} used, {len(off)} faces on taken texels ({sum(off.values())} texels), {empty} on none", flush=True)
        if not off or i == rounds - 1: break
        f = np.fromiter(off, int); g[f] = g.max() + 1 + np.arange(len(f)); g = np.unique(g, return_inverse=True)[1]
    return off

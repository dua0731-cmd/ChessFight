# Sword skins Set2 (copied from Set3): one UV set with no two faces on the same texels. Smart project + pack alone left some (a face folded
# over its own island, islands packed into each other): the rook's grip then showed a piece of its roof. The faces found
# on taken texels are cut loose as islands of their own and everything is packed again.
import bpy, math
import numpy as np
def read(me):
    a = np.empty(len(me.loops) * 2, np.float32); me.uv_layers[0].uv.foreach_get("vector", a); return a.reshape(-1, 3, 2)
def overlaps(uv, R=2048):
    """faces (the smaller of each pair) that lie on another's texel centres, and how many texels are taken twice"""
    t = uv * R - .5; d1, d2 = t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]; D = d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]; order = np.argsort(-np.abs(D))
    who = np.full((R, R), -1, np.int32); off = {}
    lo, hi = np.ceil(t.min(1)).astype(int), np.floor(t.max(1)).astype(int)
    for f in order:                                        # big faces first: the later, smaller one is the one to move
        (x0, y0), (x1, y1) = lo[f], hi[f]
        if x1 < x0 or y1 < y0 or abs(D[f]) < 1e-9: continue
        X, Y = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1)); a = t[f, 0]
        u = ((X - a[0]) * d2[f, 1] - (Y - a[1]) * d2[f, 0]) / D[f]; v = (d1[f, 0] * (Y - a[1]) - d1[f, 1] * (X - a[0])) / D[f]
        m = (u > .01) & (v > .01) & (u + v < .99); yy, xx = Y[m] % R, X[m] % R; w = who[yy, xx]; n = int((w >= 0).sum())
        if n: off[int(f)] = n
        who[yy[w < 0], xx[w < 0]] = f
    return off, int((who >= 0).sum())
def pack(shape):
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.pack_islands(margin_method='FRACTION', margin=0.001, shape_method=shape); bpy.ops.object.mode_set(mode='OBJECT')
def unwrap(ob, rounds=6, shape='CONCAVE'):
    me = ob.data
    while me.uv_layers: me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name="UVMap")
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.001); bpy.ops.object.mode_set(mode='OBJECT')
    for i in range(rounds):
        pack(shape); uv = read(me); off, used = overlaps(uv)
        print(f"UV {ob.name} round {i} {shape}: {used / 2048 ** 2:.1%} used, {len(off)} faces on taken texels ({sum(off.values())} texels)", flush=True)
        if not off or i == rounds - 1: break
        for k, f in enumerate(off): uv[f] += (2 + k % 64, 2 + k // 64)
        me.uv_layers[0].uv.foreach_set("vector", uv.ravel())
    return off

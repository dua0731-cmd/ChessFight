"""rm_giraffe_clean.py - the giraffe's skin tidied for a look from a step away (R1121, 2026-12-26, the user: "호랑이 게 기린
모델링을 좀더 깔끔하게 다듬어줘").

    RMG_WORK=<work folder> blender -b --factory-startup --python rm_giraffe_clean.py -- skin form paint low maps rig export

What was untidy (two different eyes, torn lashes, smeared nostrils, dirt along every spot's edge, dented cheeks) is in the
Tripo model itself, so it is not baked over again but made again on top of rm_giraffe_model.py's work (run its shape and rig
first): the same size, spots, colours, bones, weights and rest pose.
Stages: skin (the Tripo mesh in even 15 mm squares, its painting read onto them) -> form (the relief the painting left in the
skin smoothed away; horns' balls, crown, hooves, sockets) -> paint (each spot's edge one smooth line, two clean colours) ->
low (the game's mesh, new eyes, lids, lashes, nostrils and tail tuft set in) -> maps -> rig (the old weights carried over) -> export.
"""
import math, os, sys, time

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy                                   # noqa: E402
import rm_anim_giraffe as G                  # noqa: E402
import rm_giraffe_model as M                 # noqa: E402
import rm_giraffe_parts as P                 # noqa: E402

OLD = M.WORK                                 # rm_giraffe_model.py's work: giraffe_shape.blend, giraffe_rig.blend, W.npy, rest_co.npy
WORK = os.path.join(os.path.dirname(OLD), "v1226")
VOXEL = 0.015
log = G.log
step = M.smoothstep


def path(n):
    return os.path.join(WORK, n)


# ------------------------------------------------------------------ small tools on a mesh kept as arrays

def ring_table(n, F, most=8):
    """Each vertex's neighbours over the faces' edges, (n, most), short rows filled with the vertex itself, and how many."""
    k = F.shape[1]
    e = np.concatenate([F[:, [i, (i + 1) % k]] for i in range(k)])
    e = np.concatenate([e, e[:, ::-1]]).astype(np.int64)
    key = np.unique(e[:, 0] * n + e[:, 1])
    a, b = (key // n).astype(np.int32), (key % n).astype(np.int32)
    start = np.searchsorted(a, np.arange(n))
    slot = np.arange(len(a)) - start[a]
    keep = slot < most
    nb = np.repeat(np.arange(n, dtype=np.int32)[:, None], most, 1)
    nb[a[keep], slot[keep]] = b[keep]
    return nb, np.bincount(a[keep], minlength=n).astype(np.float32)


def mean_of(nb, cnt, f):
    """The neighbours' mean of a field (n,) or (n, c); a few columns at a time, for the memory's sake."""
    s = np.zeros_like(f)
    for j in range(nb.shape[1]):
        s += f[nb[:, j]]
    fill = (nb.shape[1] - cnt)
    if f.ndim == 2:
        return (s - f * fill[:, None]) / cnt[:, None]
    return (s - f * fill) / cnt


def soften(nb, cnt, f, times, lam=0.5):
    f = f.astype(np.float32).copy()
    for _ in range(times):
        f += lam * (mean_of(nb, cnt, f) - f)
    return f


def normals_of(co, F):
    q = co[F]
    n = np.cross(q[:, 2] - q[:, 0], q[:, 3] - q[:, 1]) if F.shape[1] == 4 else np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])
    out = np.zeros_like(co)
    for i in range(F.shape[1]):
        for c in range(3):
            out[:, c] += np.bincount(F[:, i], n[:, c], len(co)).astype(out.dtype)
    return out / np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-12)


def mesh_from(name, co, F, attrs=None):
    me = bpy.data.meshes.new(name)
    k = F.shape[1]
    me.vertices.add(len(co))
    me.vertices.foreach_set("co", np.asarray(co, np.float32).ravel())
    me.loops.add(len(F) * k)
    me.loops.foreach_set("vertex_index", np.asarray(F, np.int32).ravel())
    me.polygons.add(len(F))
    me.polygons.foreach_set("loop_start", np.arange(0, len(F) * k, k, dtype=np.int32))
    me.polygons.foreach_set("use_smooth", np.ones(len(F), bool))
    me.update(calc_edges=True)
    for key, v in (attrs or {}).items():
        v = np.asarray(v, np.float32)
        at = me.attributes.new(key, "FLOAT_VECTOR" if v.ndim == 2 else "FLOAT", "POINT")
        at.data.foreach_set("vector" if v.ndim == 2 else "value", v.ravel())
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def faces_of(me):
    k = len(me.polygons[0].vertices)
    f = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", f)
    return f.reshape(-1, k)


def nearest(tree, p):
    """For many points: the nearest face, the point on it, how far."""
    f, q, d = np.empty(len(p), np.int32), np.empty((len(p), 3)), np.empty(len(p))
    find = tree.find_nearest
    for i, v in enumerate(p.tolist()):
        a, _, j, l_ = find(v)
        f[i], q[i], d[i] = j, a[:], l_
    return f, q, d


def bary(q, T):
    a, v0, v1 = T[:, 0], T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]
    v2 = q - a
    dot = lambda x, y: (x * y).sum(1)
    d00, d01, d11, d20, d21 = dot(v0, v0), dot(v0, v1), dot(v1, v1), dot(v2, v0), dot(v2, v1)
    k = np.maximum(d00 * d11 - d01 * d01, 1e-18)
    s, t = (d11 * d20 - d01 * d21) / k, (d00 * d21 - d01 * d20) / k
    b = np.clip(np.stack([1 - s - t, s, t], 1), 0, 1)
    return b / b.sum(1, keepdims=True)


# ------------------------------------------------------------------ skin

def stage_skin():
    """The Tripo mesh (its neck as wide as the game's) in even squares, the Tripo painting's colour at every corner."""
    from mathutils.bvhtree import BVHTree
    t0 = time.time()
    os.makedirs(WORK, exist_ok=True)
    bpy.ops.wm.open_mainfile(filepath=os.path.join(OLD, "giraffe_shape.blend"))
    hi = bpy.data.objects["giraffe hi"]
    me = hi.data
    co = M.widen(G.coords(me))
    G.set_coords(me, co)
    tri = np.array([list(p.vertices) for p in me.polygons])
    uv = np.empty(len(me.loops) * 2)
    me.uv_layers.active.data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)[np.array([list(p.loop_indices) for p in me.polygons])]
    np.savez(path("tripo.npz"), co=co, tri=tri)
    G.activate(hi)
    me.remesh_voxel_size = VOXEL
    me.remesh_voxel_adaptivity = 0
    me.use_remesh_fix_poles = False
    me.use_remesh_preserve_volume = False
    tree = BVHTree.FromPolygons([tuple(v) for v in co], [tuple(int(i) for i in f) for f in tri])
    bpy.ops.object.voxel_remesh()
    p = G.coords(hi.data).astype(np.float32)
    F = faces_of(hi.data)
    log("skin: %d squares, %d corners" % (len(F), len(p)))
    src = G.source_maps()
    img = bpy.data.images.load(src["basecolor"])
    w, h = img.size
    px = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(h, w, 4)[..., :3]
    px = 0.25 * (px[0::2, 0::2] + px[1::2, 0::2] + px[0::2, 1::2] + px[1::2, 1::2])
    h, w = px.shape[:2]
    f, q, off = nearest(tree, p)
    bar = bary(q, co[tri[f]])
    u = (uv[f] * bar[:, :, None]).sum(1) % 1
    rgb = px[np.minimum((u[:, 1] * h).astype(int), h - 1), np.minimum((u[:, 0] * w).astype(int), w - 1)]
    log("skin: at most %.4f off the Tripo surface; read in %.0f s" % (off.max(), time.time() - t0))
    np.savez(path("skin.npz"), co=p, F=F, rgb=rgb)


# ------------------------------------------------------------------ form

# measured off the Tripo skin: the eyeballs' middles and size, the nostrils' middles
EYES = {"l": (np.array([0.219, -2.815, 9.046]), 1.0), "r": (np.array([-0.272, -2.880, 9.066]), -1.0)}
EYE_R = 0.222


def old_rig():
    """The skin the game has: its corners, triangles, weights and bones' names."""
    co, W = np.load(os.path.join(OLD, "rest_co.npy")), np.load(os.path.join(OLD, "W.npy"))
    M.WORK, keep = OLD, M.WORK
    names = M.load_json("rig.json")["names"]
    M.WORK = keep
    f = path("old_faces.npy")
    if not os.path.exists(f):
        bpy.ops.wm.open_mainfile(filepath=os.path.join(OLD, "giraffe_rig.blend"))
        np.save(f, faces_of(bpy.data.objects[G.NAME].data))
    return co, np.load(f), W, names


def shares(p, want=None):
    """The game skin's bone weights at other points."""
    from mathutils.bvhtree import BVHTree
    co, F, W, names = old_rig()
    tree = BVHTree.FromPolygons(co.tolist(), F.tolist())
    f, q, d = nearest(tree, p)
    b = bary(q, co[F[f]])
    cols = [names.index(n) for n in want] if want else list(range(len(names)))
    w = np.zeros((len(p), len(cols)), np.float32)
    for k in range(3):
        w += b[:, k, None] * W[F[f][:, k]][:, cols]
    return w, d


def membrane(co, nb, cnt, mask, times):
    """The masked corners let go of their shape: a soap film over their border, then as round as the skin round it."""
    idx = np.where(mask)[0]
    near = np.unique(nb[idx])
    back = np.full(len(co), -1, np.int32)
    back[near] = np.arange(len(near))
    sub, free = co[near].copy(), mask[near]
    loc = back[nb[near]]
    own = np.arange(len(near), dtype=np.int32)[:, None]
    loc = np.where(loc < 0, own, loc)
    c = np.maximum((loc != own).sum(1), 1).astype(np.float32)
    for _ in range(times):
        sub[free] += 0.95 * (mean_of(loc, c, sub) - sub)[free]
    out = co.copy()
    out[near] = sub
    return out


def dark_of(rgb):
    """1 on the dark brown (mane, tufts, hooves, horns' balls), 0 on the coat; the painting's dirt is neither."""
    r, g, b = rgb.T
    return np.clip((0.55 - r) / 0.12, 0, 1)


def stage_form():
    t0 = time.time()
    d = np.load(path("skin.npz"))
    co, F, rgb = d["co"], d["F"], d["rgb"]
    nb, cnt = ring_table(len(co), F)
    w, _ = shares(co, ["head", "ear_l", "ear_r", "jaw", "tail_01", "tail_02", "tail_03", "tail_04", "tail_05"])
    head, ear, tail = w[:, 0] + w[:, 3], w[:, 1] + w[:, 2], w[:, 4:].sum(1)
    was = co.copy()
    # the eyes, their lids and lashes and the nostrils let go: the bare face, coming down to where the new rims stand
    hole, inner = np.zeros(len(co), bool), np.zeros(len(co), bool)
    seat = co.copy()
    for c, s in EYES.values():
        ax = np.array([s * math.sin(math.radians(46)), -math.cos(math.radians(46)), 0.0])
        q = co - c
        r = np.linalg.norm(q, axis=1)
        m = (r < 0.305) & (q @ ax > -0.06)
        th, edge, on = rim_seat(co, np.array(c), s)
        i = m & (th < edge + math.radians(2.0))
        seat[i] = on[i]
        hole |= m
        inner |= i
    co = np.where(inner[:, None], seat, co).astype(np.float32)
    co = membrane(co, nb, cnt, hole & ~inner, 1500)
    for _ in range(3):
        soft = soften(nb, cnt, co, 40)
        ring = np.zeros(len(co), bool)
        for c, s in EYES.values():
            r = np.linalg.norm(co - c, axis=1)
            ring |= (r < 0.40) & (np.abs(co[:, 0]) > 0.12) & ((np.linalg.norm(co - soft, axis=1) > 0.012) | hole)
        co = membrane(co, nb, cnt, grow(nb, ring, 3) & ~inner, 500)
    for c in nostrils(co, rgb):
        co = membrane(co, nb, cnt, np.linalg.norm(co - c, axis=1) < 0.125, 700)
    bare = co.copy()
    dark = dark_of(rgb) * ~hole
    dark = np.clip(soften(nb, cnt, dark, 12) * 2.0, 0, 1)
    horn = step(co[:, 2], 9.62, 9.78) * (np.abs(co[:, 0]) > 0.12) * (ear < 0.3) * (co[:, 1] < -1.9)
    lips = np.exp(-((co[:, 2] - np.interp(co[:, 1], *zip(*M.JAW_LINE))) / 0.05) ** 2) * (1 - step(co[:, 1], -3.32, -3.20)) * (head > 0.5)
    k = np.ones(len(co), np.float32)
    k *= 1.0 - 0.62 * np.clip(head, 0, 1)
    k *= 1.0 - 0.92 * np.clip(ear * 1.5, 0, 1)
    k *= 1.0 - 0.75 * np.clip(tail * 1.5, 0, 1)
    k *= 1.0 - 0.75 * horn
    k *= 1.0 - 0.80 * np.clip(lips, 0, 1)
    k *= 1.0 - 0.60 * step(-co[:, 2], -1.3, -0.9)          # the pasterns
    k *= 1.0 - np.where(tail > 0.5, 0.0, 0.95) * dark
    k = soften(nb, cnt, k, 10)
    def low_pass(x, n=130):
        x = x.copy()
        for _ in range(n):
            x += 0.5 * k[:, None] * (mean_of(nb, cnt, x) - x)
        return x
    a = low_pass(co)
    co = a + low_pass(co - a)
    co = sockets(crown(co, nb, cnt, dark, horn), nb, cnt, hole, inner, seat)
    co, rim = hoofs(co, nb, cnt)
    mv = np.linalg.norm(co - bare, axis=1)
    log("form: the relief smoothed away: 50 %% moved %.4f, 99 %% %.4f, at most %.4f at %s" % (
        np.median(mv), np.percentile(mv, 99), mv.max(), np.round(co[mv.argmax()], 2)))
    np.savez(path("form.npz"), co=co, k=k, hole=hole, dark=dark, was=was, horn=horn, rim=rim)
    show("form", co, F, rgb)
    log("form done in %.0f s" % (time.time() - t0))


TAIL_RIM = 3.0                               # where the tail's cream ends
CROWN_X = -0.055                             # the tuft's middle across


def tuft_mask(co, horn):
    """The tuft between the horns and the dip behind it (not the mane's upper end)."""
    return (co[:, 2] > 9.58) & (np.abs(co[:, 0] - CROWN_X) < 0.34) & (co[:, 1] < -2.10) & (co[:, 1] > -2.74) & (horn < 0.3)


def grow(nb, m, times):
    for _ in range(times):
        m = m | m[nb].any(1)
    return m


def crown(co, nb, cnt, dark, horn):
    """The tuft's torn corners and the mane's blunt upper end rounded off."""
    m = (dark > 0.35) & (co[:, 2] > 9.10) & (np.abs(co[:, 0] - CROWN_X) < 0.33) & (co[:, 1] > -2.06) & (co[:, 1] < -1.45)
    m = np.clip(1.5 * soften(nb, cnt, (m | tuft_mask(co, horn)).astype(np.float32), 6), 0, 1)

    def soft(x, n=140):
        for _ in range(n):
            x = x + 0.5 * m[:, None] * (mean_of(nb, cnt, x) - x)
        return x
    a = soft(co)
    back = 0.95 - 0.50 * step(np.abs(co[:, 0] - CROWN_X), 0.11, 0.19)       # the middle, walked on, stays; the corners go
    out = a + back[:, None] * soft(co - a)
    # both ended square: their shoulders let down
    x = np.abs(co[:, 0] - CROWN_X)
    behind = step(co[:, 1], -2.22, -2.14)
    fall = 0.022 * step(x, 0.12, 0.24) * behind + 0.030 * step(x, 0.16, 0.33) * (1 - behind)
    fall = soften(nb, cnt, (fall * m * (horn < 0.3) * step(normals_of(out, np.load(path("skin.npz"))["F"])[:, 2], 0.0, 0.5)).astype(np.float32), 8)
    out[:, 2] -= fall
    w = 0.5 * np.maximum(m, soften(nb, cnt, (m > 0.4).astype(np.float32), 8)) * (0.04 + 0.96 * step(x, 0.11, 0.19)) * (horn < 0.3)
    for _ in range(60):                                          # and the folds under them drawn smooth
        out = out + w[:, None] * (mean_of(nb, cnt, out) - out)
    top = (np.abs(co[:, 0] - CROWN_X) < 0.10) & (m > 0.9)
    log("  crown: moved at most %.4f along its middle, %.4f anywhere" % (
        np.linalg.norm(out - co, axis=1)[top].max(), np.linalg.norm(out - co, axis=1).max()))
    return out.astype(np.float32)


def rim_seat(co, C, side):
    """(angle off the eye's middle, the eye's edge in that direction, the point of the rim's shell in that direction)."""
    n, u, v = P.eye_frame(side)
    d = co - C
    r = np.maximum(np.linalg.norm(d, axis=1), 1e-6)
    t0, up = P.edge_at(np.arctan2(d @ v, d @ u), EYE_R)
    return np.arctan2(np.hypot(d @ u, d @ v), d @ n), t0, (C + d * ((EYE_R + P.rim_height(up)) / r)[:, None]).astype(np.float32)


def sockets(co, nb, cnt, hole, inner, seat):
    """After the smoothing: the rims' seats back in place, and the hollow round them drawn smooth again."""
    co = np.where(inner[:, None], seat, co).astype(np.float32)
    band = grow(nb, hole, 3) & ~inner
    co = membrane(co, nb, cnt, band, 250)
    k = soften(nb, cnt, grow(nb, hole, 7).astype(np.float32), 5) * ~inner
    for _ in range(14):
        co = co + 0.5 * k[:, None] * (mean_of(nb, cnt, co) - co)
    return co.astype(np.float32)


# the hooves' middles, and where the hair ends above each: metres up by the angle from its front (cosines; the measured rims)
FORE_RIM, HIND_RIM = (0.415, 0.100, -0.015), (0.395, 0.085, -0.020)
HOOVES = {"front_l": (1.12, -1.70, FORE_RIM), "front_r": (-1.12, -1.70, FORE_RIM),
          "hind_l": (1.265, 1.715, HIND_RIM), "hind_r": (-1.265, 1.715, HIND_RIM)}


def rim_at(co):
    """(height over the hoof's upper edge, near a hoof 1, how far round from its front)."""
    h, near, turn = np.full(len(co), 9.0, np.float32), np.zeros(len(co), np.float32), np.zeros(len(co), np.float32)
    for x, y, R in HOOVES.values():
        d = np.hypot(co[:, 0] - x, co[:, 1] - y)
        m = (d < 0.50) & (co[:, 2] < 0.95)
        a = np.arctan2(co[m, 0] - x, -(co[m, 1] - y))
        h[m] = co[m, 2] - (R[0] + R[1] * np.cos(a) + R[2] * np.cos(2 * a))
        near[m], turn[m] = 1, a
    return h, near, turn


def hoofs(co, nb, cnt):
    """The torn step between the hair and the hoof made one clean cuff."""
    h, near, turn = rim_at(co)
    band = near * (1 - step(np.abs(h), 0.05, 0.10)) * (1 - (np.abs(turn) < 0.22) * step(-h, 0.0, 0.05))
    x = co.copy()
    for _ in range(70):
        x += 0.5 * band[:, None] * (mean_of(nb, cnt, x) - x)
    h, near, turn = rim_at(x)
    for hx, hy, _ in HOOVES.values():
        m = (np.hypot(x[:, 0] - hx, x[:, 1] - hy) < 0.50) & (near > 0)
        r = x[m, :2] - np.array([hx, hy])
        r /= np.maximum(np.linalg.norm(r, axis=1, keepdims=True), 1e-6)
        x[m, :2] += r * (0.017 * step(h[m], -0.010, 0.018) * (1 - step(h[m], 0.02, 0.11)))[:, None]
    for _ in range(8):
        x += 0.5 * (near * (np.abs(h) < 0.05))[:, None] * (mean_of(nb, cnt, x) - x)
    log("  hooves: moved at most %.4f" % np.linalg.norm(x - co, axis=1).max())
    return x.astype(np.float32), np.where(near > 0, h, 9.0).astype(np.float32)


def nostrils(co, rgb):
    out = []
    for s in (1.0, -1.0):
        m = (co[:, 1] < -3.45) & (co[:, 0] * s > 0.03) & (co[:, 2] > 8.45) & (co[:, 2] < 8.72) & (rgb.max(1) < 0.42)
        out.append(np.median(co[m], 0))
    log("  the nostrils at", [np.round(c, 3).tolist() for c in out])
    return out


def lin(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def pieces_of(nb, same):
    """Connected patches of equal value: a label a corner."""
    n = len(nb)
    a, b = np.repeat(np.arange(n, dtype=np.int32), nb.shape[1]), nb.ravel()
    k = (a < b) & (same[a] == same[b])
    a, b = a[k], b[k]
    root = np.arange(n, dtype=np.int32)
    while len(a):
        ra, rb = root[a], root[b]
        k = ra != rb
        a, b, ra, rb = a[k], b[k], ra[k], rb[k]
        np.minimum.at(root, np.maximum(ra, rb), np.minimum(ra, rb))
        while True:
            r = root[root]
            if (r == root).all():
                break
            root = r
    return root


def fill_colour(co, nb, cnt, rgb, w, near=4, far=80):
    """One clean colour field out of the corners that show it (w): their own mean close by, a wider one where there are none.
    Spread over 6 cm lumps of the skin, then softened over the skin itself."""
    key = np.floor(co / 0.06).astype(np.int64) + 500
    _, lump = np.unique(key[:, 0] * 10 ** 8 + key[:, 1] * 10 ** 4 + key[:, 2], return_inverse=True)
    lump = lump.reshape(-1)
    m = lump.max() + 1
    a, b = np.repeat(lump, nb.shape[1]), lump[nb.ravel()]
    e = np.unique(a[a != b].astype(np.int64) * m + b[a != b])
    a, b = e // m, e % m
    deg = np.maximum(np.bincount(a, minlength=m), 1)
    v = np.stack([np.bincount(lump, rgb[:, i] * w, m) for i in range(3)] + [np.bincount(lump, w, m)], 1)

    def go(v, n):
        for _ in range(n):
            v = 0.5 * v + 0.5 * np.stack([np.bincount(a, v[b, i], m) for i in range(4)], 1) / deg[:, None]
        return v
    v1 = go(v, near)
    v2 = go(v1, far)
    mean = v[:, :3].sum(0) / v[:, 3].sum()
    k2 = np.clip(v2[:, 3:] / 0.05, 0, 1)
    c2 = v2[:, :3] / np.maximum(v2[:, 3:], 1e-6) * k2 + mean * (1 - k2)
    k1 = np.clip(v1[:, 3:] / 1.0, 0, 1)
    c = v1[:, :3] / np.maximum(v1[:, 3:], 1e-6) * k1 + c2 * (1 - k1)
    return soften(nb, cnt, c[lump], 24)


# where the painting itself is a smear (a pale spot lying over another): the spots drawn by hand, in a picture's own pixels.
# (what the picture looks at, yaw, pitch, how far), nearest and farthest from the eye, +1 cream / -1 spot, the outline
FOREHEAD, RUMP = ((0, -2.4, 9.6), 0, 20, 2.4), ((0, 1.7, 5.2), 180, 20, 3.4)
THIGH_R, THIGH_L = ((-1.0, 1.0, 3.6), 75, -5, 3.4), ((1.0, 1.0, 3.6), -75, -5, 3.4)
RETOUCH = [
    (FOREHEAD, 1.4, 3.2, 1, [(140, 338), (196, 266), (524, 266), (578, 334), (588, 420), (600, 560), (140, 560), (150, 420)]),
    (FOREHEAD, 1.4, 3.2, -1, [(215, 290), (262, 287), (300, 312), (326, 365), (322, 410), (285, 448), (240, 478), (200, 466), (172, 410), (178, 345)]),
    (FOREHEAD, 1.4, 3.2, -1, [(436, 294), (492, 289), (530, 318), (568, 380), (572, 440), (550, 500), (528, 516), (474, 466), (406, 416), (402, 350)]),
    (FOREHEAD, 1.4, 3.2, -1, [(264, 528), (300, 486), (346, 460), (386, 454), (420, 478), (484, 538), (494, 564), (256, 564)]),
    (((0, 0.9, 6.2), 180, 60, 3.2), 2.2, 4.2, 1, [(325, 328), (455, 328), (470, 385), (310, 385)]),
    (((0, 0.9, 6.2), 180, 60, 3.2), 2.2, 4.2, -1, [(338, 376), (390, 370), (444, 376), (475, 430), (390, 512), (308, 434)]),
    (((0.6, -0.9, 4.4), 90, 5, 2.0), 0.9, 2.2, 1, [(316, 330), (346, 326), (346, 470), (318, 490)]),
    (((0, -2.9, 9.1), 12, 4, 3.2), 2.2, 3.4, 1, [(296, 276), (394, 276), (396, 293), (296, 295)]),
    (RUMP, 2.4, 4.2, 1, [(168, 150), (232, 66), (240, 22), (524, 22), (532, 66), (578, 150), (512, 252), (268, 252)]),
    (RUMP, 2.4, 4.2, -1, [(242, 34), (290, 27), (350, 56), (340, 78), (292, 86), (252, 74)]),
    (RUMP, 2.4, 4.2, -1, [(426, 60), (490, 28), (528, 36), (532, 70), (494, 88), (440, 84)]),
    (RUMP, 2.4, 4.2, -1, [(180, 154), (214, 110), (260, 107), (268, 145), (260, 192), (240, 236), (206, 204)]),
    (RUMP, 2.4, 4.2, -1, [(570, 154), (538, 110), (502, 107), (494, 145), (500, 198), (510, 238), (544, 202)]),
    (RUMP, 2.4, 4.2, -1, [(322, 104), (356, 100), (358, 135), (342, 182), (314, 214), (288, 236), (290, 190), (300, 145)]),
    (RUMP, 2.4, 4.2, -1, [(410, 100), (440, 104), (462, 150), (478, 200), (482, 236), (452, 200), (424, 158)]),
    (RUMP, 3.45, 4.6, 1, [(245, 485), (290, 485), (290, 545), (245, 545)]),
    (RUMP, 3.45, 4.6, 1, [(468, 485), (525, 485), (525, 545), (468, 545)]),
    (THIGH_R, 2.7, 4.1, 1, [(538, 362), (656, 362), (760, 430), (760, 575), (600, 575), (538, 480)]),
    (THIGH_R, 2.7, 4.1, -1, [(545, 396), (585, 370), (634, 376), (640, 415), (616, 452), (570, 462), (540, 436)]),
    (THIGH_R, 2.7, 4.1, -1, [(648, 474), (700, 450), (742, 462), (744, 512), (700, 552), (650, 546), (626, 512)]),
    (THIGH_R, 2.7, 4.1, 1, [(340, 205), (376, 205), (404, 288), (402, 304), (376, 294)]),
    (THIGH_L, 2.7, 4.1, 1, [(56, 364), (252, 364), (252, 482), (190, 575), (56, 575)]),
    (THIGH_L, 2.7, 4.1, -1, [(110, 386), (160, 371), (214, 386), (238, 424), (220, 464), (172, 494), (124, 540), (90, 538), (74, 490), (86, 430)]),
]


def in_view(co, n, view):
    """Pixels (x, y) and depth of points in a 760 x 560 picture through a 60 mm lens (look.py's), and whether they face it."""
    (t, yaw, pitch, dist) = view
    y, p = math.radians(yaw), math.radians(pitch)
    d = np.array([math.sin(y) * math.cos(p), -math.cos(y) * math.cos(p), math.sin(p)])
    right = np.array([math.cos(y), math.sin(y), 0.0])
    up = np.cross(d, right)
    q = co - (np.array(t) + d * dist)
    depth = -(q @ d)
    k = 60.0 / 36.0 * 760 / np.maximum(depth, 1e-3)
    return np.stack([380 + (q @ right) * k, 280 - (q @ up) * k], 1), depth, (n * -(q / np.linalg.norm(q, axis=1, keepdims=True))).sum(1) > 0.02


def inside(xy, poly):
    poly = np.asarray(poly, float)
    x, y = xy.T
    hit = np.zeros(len(xy), bool)
    for (x0, y0), (x1, y1) in zip(poly, np.roll(poly, -1, 0)):
        c = (y0 > y) != (y1 > y)
        hit ^= c & (x < (x1 - x0) * (y - y0) / (y1 - y0 if y1 != y0 else 1e-9) + x0)
    return hit


def retouch(co, n, side):
    side = side.copy()
    for view, near, far, value, poly in RETOUCH:
        xy, depth, face = in_view(co, n, view)
        side[inside(xy, poly) & face & (depth > near) & (depth < far)] = value
    return side


def stage_paint():
    """The painting read as three colours - cream, spot, dark brown - and their edges, each edge one smooth line."""
    t0 = time.time()
    d, f = np.load(path("skin.npz")), np.load(path("form.npz"))
    F, rgb = d["F"], d["rgb"]
    co, hole, rim, horn = f["co"], f["hole"], f["rim"], f["horn"]
    nb, cnt = ring_table(len(co), F)
    r, g, b = rgb.T
    hue, sat = g / np.maximum(r, 1e-3), (rgb.max(1) - rgb.min(1)) / np.maximum(rgb.max(1), 1e-3)
    dark = (r < 0.52)
    dirt = (sat < 0.62) | dark
    off = grow(nb, hole, 2)
    for c in nostrils(f["was"], rgb):
        off |= np.linalg.norm(f["was"] - c, axis=1) < 0.13
    # cream or spot: +1 or -1, the dirt between them says nothing
    w = np.where(dirt, 0.02, 1.0) * np.where(off, 0.0, 1.0)
    h = soften(nb, cnt, hue * w, 5) / np.maximum(soften(nb, cnt, w, 5), 1e-3)
    h = np.where(off | (soften(nb, cnt, w, 5) < 0.02), 0.74, h).astype(np.float32)
    # half way between the lightest and the darkest near by, so a thin line of cream between two spots stays, and a pale spot too
    lo, hi = h.copy(), h.copy()
    for _ in range(9):
        lo, hi = np.minimum(lo, lo[nb].min(1)), np.maximum(hi, hi[nb].max(1))
    lo, hi = soften(nb, cnt, lo, 15), soften(nb, cnt, hi, 15)
    span = hi - lo
    near_edge = step(span, 0.035, 0.065)
    side = np.clip((h - lo - 0.43 * span) / np.maximum(0.22 * span, 0.01), -1, 1) * near_edge + np.clip((h - 0.685) / 0.03, -1, 1) * (1 - near_edge)
    side = np.where(h < 0.655, -1.0, np.where(h > 0.775, 1.0, side))
    side = np.where(off, 1.0, side)
    side = np.where((horn > 0.3) & (co[:, 2] > 9.66), np.clip((h - 0.725) / 0.02, -1, 1), side)      # the horns: orange all over
    side = retouch(co, normals_of(co, F), side)
    side[rim < 0.5] = 1.0
    lip = (np.abs(co[:, 2] - np.interp(co[:, 1], *zip(*M.JAW_LINE))) < 0.10) & (co[:, 1] < -3.08) & (co[:, 2] < 8.62)
    side[lip] = 1.0                                             # the shade between the lips is no spot
    sd = soften(nb, cnt, side, 8)
    # crumbs: a patch smaller than a hand takes the colour round it
    lab = pieces_of(nb, sd > 0)
    area = np.bincount(lab, minlength=len(co)) * (0.0125 ** 2)
    ear = shares(co, ["ear_l", "ear_r"])[0].sum(1)
    small = (area[lab] < 0.012) | (area[lab] < 0.05) & (ear > 0.5) & (sd < 0)
    log("paint: %d crumbs taken away" % len(np.unique(lab[small])))
    side = np.where(small, -np.sign(sd), np.clip(sd * 3, -1, 1))
    sd = soften(nb, cnt, side, 6) - 0.10 * step(co[:, 2], 1.0, 1.6)      # (the smoothing eats a spot's corners: a little of it given back)
    # the dark brown: hooves by their rim, the rest by the painting
    dk = np.clip((0.585 - r) / 0.05, -1, 1)
    dk[off] = -1
    top = (co[:, 2] > 9.05) & (co[:, 1] > -2.14) & (co[:, 1] < -1.3) & (np.abs(co[:, 0] - CROWN_X) < 0.26)      # the mane's torn upper end
    m = (dk > 0) & ~off & (horn < 0.5)
    mane = (co[:, 2] > 6.2) & (np.abs(co[:, 0]) < 0.45) & (horn < 0.3)
    m = (~grow(nb, ~grow(nb, m, 9), 9) & top & (horn < 0.5)) | (~grow(nb, ~grow(nb, m & mane, 6), 6) & mane)
    dk = np.where(m, 1.0, dk)
    tuft = tuft_mask(co, horn)
    dk = np.where((np.abs(co[:, 0] - CROWN_X) < 0.205) & (co[:, 1] > -2.25) & (co[:, 1] < -1.7) & (co[:, 2] > 9.40) & (horn < 0.3), 1.0, dk)
    for one in (co[:, 0] > 0.15, co[:, 0] < -0.15):              # the balls on the horns brown all over
        ball = one & (co[:, 2] > 10.0) & (co[:, 1] < -1.9)
        c = 0.5 * (co[ball].min(0) + co[ball].max(0))
        rb = 0.5 * np.ptp(co[ball][:, 0])
        c[2] = co[ball][:, 2].max() - rb
        dk = np.where(one & (np.linalg.norm(co - c, axis=1) < rb * 1.25) & (co[:, 2] > c[2] - 0.55 * rb), 1.0, dk)
        log("  a horn's ball at %s, radius %.3f" % (np.round(c, 3), rb))
    dk = np.where((tuft & (co[:, 1] > -2.56) | (np.abs(co[:, 0] - CROWN_X) < 0.20) & (co[:, 1] > -2.3) & (co[:, 1] < -1.9) & (co[:, 2] > 9.55)) & (np.abs(co[:, 0] - CROWN_X) < 0.27), 1.0, dk)
    dk = soften(nb, cnt, dk, 14)
    lab = pieces_of(nb, dk > 0)
    area = np.bincount(lab, minlength=len(co)) * (0.0125 ** 2)
    small = area[lab] < 0.10
    dk = soften(nb, cnt, np.where(small, -np.sign(dk), np.clip(dk * 3, -1, 1)), 8)
    tail = (np.abs(co[:, 0]) < 0.45) & (co[:, 1] > 1.6) & (co[:, 2] > 2.6) & (co[:, 2] < 3.5)
    dk = np.where(tail, np.clip((TAIL_RIM - co[:, 2]) / 0.03, -1, 1), dk)
    foot = rim < 8
    dk = np.where(foot, np.clip(-rim / 0.02, -1, 1), dk)
    clean = ~dirt & ~off & (np.abs(sd) > 0.6)
    cream = fill_colour(co, nb, cnt, rgb, (clean & (sd > 0) & (hue > 0.70)).astype(np.float32))
    spot = fill_colour(co, nb, cnt, rgb, (clean & (sd < 0) & (hue < 0.69)).astype(np.float32))
    brown = fill_colour(co, nb, cnt, rgb, ((dk > 0.6) & (r < 0.50) & (r > 0.2)).astype(np.float32), 30)
    log("paint: cream %s, spot %s, brown %s; %.0f %% of the skin spots, %.0f %% dark" % (
        np.round(cream.mean(0), 3), np.round(spot.mean(0), 3), np.round(brown.mean(0), 3), 100 * (sd < 0).mean(), 100 * (dk > 0).mean()))
    # the net of cream lies a little proud of the spots
    n = normals_of(co, F)
    lift = 0.0035 * step(sd, -0.45, 0.45) * (1 - step(dk, -0.6, 0.0)) * (1 - 0.4 * (co[:, 2] > 8.4))
    lift = np.where(foot | off, 0.0035, lift)
    hi = co + n * soften(nb, cnt, lift, 1)[:, None]
    np.savez(path("paint.npz"), co=hi.astype(np.float32), sd=sd, dk=dk, cream=lin(cream).astype(np.float32),
             spot=lin(spot).astype(np.float32), brown=lin(brown).astype(np.float32))
    G.fresh()
    hi_skin()
    bpy.ops.wm.save_as_mainfile(filepath=path("show_paint.blend"))
    log("paint done in %.0f s" % (time.time() - t0))


def hi_skin():
    d, F = np.load(path("paint.npz")), np.load(path("skin.npz"))["F"]
    ob = mesh_from("hi skin", d["co"], F, {k: d[k] for k in ("sd", "dk", "cream", "spot", "brown")})
    ob.data.materials.append(coat_material())
    return ob


def coat_material():
    """Two colours and an edge a texel wide: what is baked and what the pictures of the full mesh show."""
    m = bpy.data.materials.get("coat") or bpy.data.materials.new("coat")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    at = {}
    for k in ("sd", "dk", "cream", "spot", "brown"):
        at[k] = nt.nodes.new("ShaderNodeAttribute")
        at[k].attribute_name = k

    def edge(k, w):
        q = nt.nodes.new("ShaderNodeMapRange")
        q.interpolation_type = "SMOOTHSTEP"
        q.inputs["From Min"].default_value, q.inputs["From Max"].default_value = -w, w
        nt.links.new(at[k].outputs["Fac"], q.inputs["Value"])
        return q.outputs[0]

    def mix(fac, a, b):
        q = nt.nodes.new("ShaderNodeMix")
        q.data_type = "RGBA"
        nt.links.new(fac, q.inputs[0])
        ins = [i for i in q.inputs if i.type == "RGBA"]
        nt.links.new(a, ins[0])
        nt.links.new(b, ins[1])
        return next(o for o in q.outputs if o.type == "RGBA")
    c = mix(edge("sd", 0.14), at["spot"].outputs["Color"], at["cream"].outputs["Color"])
    c = mix(edge("dk", 0.14), c, at["brown"].outputs["Color"])
    bs = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bs.inputs["Roughness"].default_value = 0.88
    nt.links.new(c, bs.inputs["Base Color"])
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(bs.outputs[0], out.inputs["Surface"])
    em = nt.nodes.new("ShaderNodeEmission")
    em.name = "paint only"
    nt.links.new(c, em.inputs["Color"])
    return m


def show(name, co, F, rgb):
    """A .blend to look at."""
    G.fresh()
    ob = mesh_from(name, co, F, {"paint": rgb})
    m = bpy.data.materials.new("paint")
    m.use_nodes = True
    nt = m.node_tree
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    at = nt.nodes.new("ShaderNodeAttribute")
    at.attribute_name = "paint"
    gm = nt.nodes.new("ShaderNodeGamma")
    gm.inputs[1].default_value = 2.2
    nt.links.new(at.outputs["Color"], gm.inputs[0])
    nt.links.new(gm.outputs[0], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.88
    ob.data.materials.append(m)
    bpy.ops.wm.save_as_mainfile(filepath=path("show_%s.blend" % name), compress=False)


# ------------------------------------------------------------------ the full mesh the maps are read from

def quarter(co, F, extra):
    """Every square cut in four; what is known at the corners goes half way with it."""
    e = np.sort(np.concatenate([F[:, [i, (i + 1) % 4]] for i in range(4)]), 1).astype(np.int64)
    key, back = np.unique(e[:, 0] * len(co) + e[:, 1], return_inverse=True)
    back = back.reshape(-1)
    a, b = key // len(co), key % len(co)
    n, m = len(co), len(F)
    mid = [n + back[i * m:(i + 1) * m] for i in range(4)]
    c = n + len(key) + np.arange(m)
    out = {k: np.concatenate([v, 0.5 * (v[a] + v[b]), 0.25 * (v[F[:, 0]] + v[F[:, 1]] + v[F[:, 2]] + v[F[:, 3]])]) for k, v in extra.items()}
    p = np.concatenate([co, 0.5 * (co[a] + co[b]), co[F].mean(1)])
    Q = np.concatenate([np.stack([F[:, i], mid[i], c, mid[i - 1]], 1) for i in range(4)])
    return p.astype(np.float32), Q.astype(np.int32), out


def strands(p):
    """How deep the combing goes at points of the tuft (five locks) and of the mane's first length (fine strands), metres."""
    x, y = p[:, 0] - CROWN_X, p[:, 1]
    tuft = 1 - step(y, -2.26, -2.18)
    a = np.abs(np.sin(math.pi * (x / 0.112 * (1 + 0.10 * np.cos((y + 2.46) * 6)) + 0.5)))         # 0 in the furrows
    lock = 0.010 * (1 - a ** 0.55) * tuft * (1 - step(np.abs(x), 0.24, 0.29))
    f = np.abs(np.sin(math.pi * (x / 0.047 + 0.55 * np.sin(p[:, 2] * 5 + x * 9))))
    fine = 0.0030 * (1 - f ** 0.6) * (1 - 0.45 * tuft)
    return lock + fine


def full_mesh():
    """The painted skin, the mane on it in half the step with the Tripo mane's own locks: (co, triangles, normals, fields)."""
    from mathutils.bvhtree import BVHTree
    f = path("full.npz")
    if os.path.exists(f) and os.path.getmtime(f) > os.path.getmtime(path("paint.npz")):
        d = np.load(f)
        return d["co"], d["T"], d["n"], {k: d[k] for k in ("sd", "dk", "cream", "spot", "brown")}
    d, F = np.load(path("paint.npz")), np.load(path("skin.npz"))["F"]
    form = np.load(path("form.npz"))
    co = d["co"]
    fields = {k: d[k] for k in ("sd", "dk", "cream", "spot", "brown")}
    nb, cnt = ring_table(len(co), F)
    m = (d["dk"] > -0.3) & (co[:, 2] > 6.2) & (np.abs(co[:, 0]) < 0.45) & (form["horn"] < 0.3) & (co[:, 1] > -2.75)
    big = grow(nb, m, 4)
    fm = big[F].all(1)
    ids = np.unique(F[fm])
    new = np.full(len(co), -1, np.int32)
    new[ids] = np.arange(len(ids))
    wm = soften(nb, cnt, m.astype(np.float32), 4)[ids]
    p, Q, x = quarter(co[ids], new[F[fm]], dict({k: v[ids] for k, v in fields.items()}, wm=wm))
    old = np.load(path("tripo.npz"))
    near = grow(np.arange(len(old["co"]))[:, None], (old["co"][:, 2] > 6.0) & (np.abs(old["co"][:, 0]) < 0.6) & (old["co"][:, 1] > -2.6), 0)
    tri = old["tri"][near[old["tri"]].any(1)]
    tree = BVHTree.FromPolygons(old["co"].tolist(), tri.tolist())
    _, q, off = nearest(tree, p)
    k = step(x["dk"], 0.0, 0.7) * (1 - step(p[:, 2], 8.95, 9.2)) * (off < 0.03)
    nb2, cnt2 = ring_table(len(p), Q)
    k = soften(nb2, cnt2, k.astype(np.float32), 4)
    p = (p + (q - p) * k[:, None]).astype(np.float32)
    p = soften(nb2, cnt2, p, 3)
    n2 = normals_of(p, Q)
    p = (p - n2 * (strands(p) * step(x["dk"], 0.0, 0.7) * (1 - k))[:, None]).astype(np.float32)
    n2 = normals_of(p, Q)
    dip = ((soften(nb2, cnt2, p, 14) - p) * n2).sum(1)                       # how deep between the locks
    x["brown"] = (x["brown"] * (1 - 0.42 * np.clip(dip / 0.006, 0, 1) * step(x["dk"], 0.2, 0.8))[:, None]).astype(np.float32)
    p = p - n2 * (0.004 * (1 - step(x["wm"], 0.02, 0.5)))[:, None]
    n = normals_of(co, F)
    F = F[~m[F].all(1)]
    T = np.concatenate([F[:, [0, 1, 2]], F[:, [0, 2, 3]], Q[:, [0, 1, 2]] + len(co), Q[:, [0, 2, 3]] + len(co)])
    co, n = np.concatenate([co, p]).astype(np.float32), np.concatenate([n, n2]).astype(np.float32)
    fields = {k_: np.concatenate([v, x[k_]]).astype(np.float32) for k_, v in fields.items()}
    np.savez(f, co=co, T=T, n=n, **fields)
    log("full mesh: %d corners, %d of them the mane's" % (len(co), len(p)))
    return co, T, n, fields


# ------------------------------------------------------------------ mouth

# where the upper lip's step meets the jaw, front to back, left and right (measured in slices of the skin)
LIPS = (((0.090, -3.75, 8.257), (0.177, -3.65, 8.318), (0.205, -3.60, 8.356), (0.228, -3.55, 8.408), (0.249, -3.50, 8.440), (0.258, -3.42, 8.475)),
        ((-0.150, -3.75, 8.270), (-0.216, -3.65, 8.370), (-0.242, -3.60, 8.430), (-0.262, -3.55, 8.480), (-0.268, -3.42, 8.515)))
LIP_REACH, LIP_FROM, LIP_TO = 0.105, -3.80, -3.60                # how far round the line; the step is whole at FROM, gone at TO


def mouth(co, T):
    """How each corner of the full skin goes: the lip's step runs out evenly to the mouth's corner. It ended in a lump of jaw before,
    and its shadow with it, torn off short."""
    far = np.full(len(co), 9.0)
    box = (co[:, 1] < -3.2) & (co[:, 2] < 8.8) & (co[:, 2] > 7.9)
    for line in LIPS:
        a = np.array(line)
        for u, v in zip(a[:-1], a[1:]):
            t = np.clip(((co[box] - u) @ (v - u)) / ((v - u) @ (v - u)), 0, 1)
            far[box] = np.minimum(far[box], np.linalg.norm(co[box] - u - t[:, None] * (v - u), axis=1))
    m = far < LIP_REACH
    ids = np.unique(T[m[T].any(1)])                              # the patch and the corners round it, twice
    ids = np.unique(T[np.isin(T, ids).any(1)])
    new = np.full(len(co), -1, np.int64)
    new[ids] = np.arange(len(ids))
    t = new[T[(new[T] >= 0).all(1)]]
    n = len(ids)
    L = np.zeros((n, n))
    for i in range(3):
        L[t[:, i], t[:, (i + 1) % 3]] = L[t[:, (i + 1) % 3], t[:, i]] = 1
    L /= np.maximum(L.sum(1, keepdims=True), 1)
    L -= np.eye(n)
    free = m[ids]
    B = L @ L
    x = co[ids].astype(np.float64)
    y = x.copy()
    y[free] = np.linalg.solve(B[np.ix_(free, free)], -B[np.ix_(free, ~free)] @ x[~free])       # as smooth as the skin round it
    d = np.zeros((len(co), 3))
    d[ids] = (y - x) * step(x[:, 1], LIP_FROM, LIP_TO)[:, None]
    return d


# the Tripo skin's own mouth, corner to corner round the front (its edges folded inwards), and the thin line painted along it
SMILE = np.array([(-0.282, -3.515, 8.497), (-0.262, -3.550, 8.478), (-0.242, -3.595, 8.435), (-0.216, -3.650, 8.370), (-0.183, -3.709, 8.312),
                  (-0.140, -3.755, 8.268), (-0.080, -3.785, 8.250), (-0.030, -3.790, 8.248), (0.030, -3.780, 8.250), (0.090, -3.752, 8.257),
                  (0.140, -3.700, 8.285), (0.177, -3.650, 8.318), (0.205, -3.600, 8.356), (0.228, -3.550, 8.408), (0.249, -3.500, 8.440), (0.262, -3.465, 8.468)])
SMILE_HALF, SMILE_DARK, SMILE_KEEP = 0.0075, np.array([0.455, 0.275, 0.115]), 0.72


def smile(tree, p):
    """How much of the mouth's line lies on each point: even along the lips, thinning to nothing at the two corners."""
    a = SMILE
    s_ = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(a, axis=0), axis=1))])
    t = np.linspace(0, s_[-1], 160)
    c = np.stack([np.interp(t, s_, a[:, i]) for i in range(3)], 1)
    for _ in range(260):
        c[1:-1] += 0.5 * ((c[:-2] + c[2:]) / 2 - c[1:-1])
    c = nearest(tree, c)[1]
    for _ in range(30):
        c[1:-1] += 0.5 * ((c[:-2] + c[2:]) / 2 - c[1:-1])
    thin = SMILE_HALF * np.sqrt(np.clip(np.minimum(t, t[-1] - t) / 0.16, 0, 1))
    k = np.zeros(len(p))
    near = np.where((p[:, 1] < -3.40) & (p[:, 2] < 8.56) & (p[:, 2] > 8.15))[0]
    for i in range(0, len(near), 20000):
        j = near[i:i + 20000]
        u, v = c[:-1], c[1:] - c[:-1]
        w = np.clip(((p[j][:, None] - u) * v).sum(2) / (v * v).sum(1), 0, 1)
        d = np.linalg.norm(p[j][:, None] - u - w[:, :, None] * v, axis=2)
        m = d.argmin(1)
        r = np.arange(len(j))
        h = thin[m] + (thin[m + 1] - thin[m]) * w[r, m]
        k[j] = 1 - step(d[r, m], h - 0.0035, h + 0.0035)
    return k * SMILE_KEEP


# ------------------------------------------------------------------ low

SKIN_TRIS = 28500
SIDES = {"l": 1.0, "r": -1.0}


def mend(bm, tree, hn, keep=False):
    """Every triangle that is a line or faces off the full skin (its corners in tree, facing hn) made anew with its neighbours:
    (how many places, the measure). Open rims stay as they are; keep: a corner no longer used stays in bm, so the numbers hold."""
    import bmesh

    def fits(a_, b_, c_):
        """How well the corner a_ b_ c_ would face as the full skin does (-1 when it is a line)."""
        n = (b_ - a_).cross(c_ - a_)
        L = max((b_ - a_).length, (c_ - b_).length, (a_ - c_).length, 1e-9)
        if n.length / L < 0.0045:
            return -1.0
        want = hn[tree.find((a_ + b_ + c_) / 3)[1]]
        return (n.x * want[0] + n.y * want[1] + n.z * want[2]) / n.length

    def ring_of(v):
        """v's neighbours in order round it, as its faces turn; None at a pinch."""
        nxt = {}
        for q in v.link_faces:
            w = [x.vert for x in q.loops]
            k = w.index(v)
            nxt[w[(k + 1) % 3]] = w[(k + 2) % 3]
        out = [next(iter(nxt))]
        while nxt.get(out[-1]) is not None and nxt[out[-1]] is not out[0] and len(out) <= len(nxt):
            out.append(nxt[out[-1]])
        return out if len(out) == len(nxt) == len(v.link_faces) else None

    def fill(ring):
        """(the worst corner's fit, the triangles) that close the ring best, ear by ear."""
        ring, tris, worst = list(ring), [], 1.0
        while len(ring) > 3:
            best = max(range(len(ring)), key=lambda i: fits(ring[i - 1].co, ring[i].co, ring[(i + 1) % len(ring)].co)
                       if bm.edges.get((ring[i - 1], ring[(i + 1) % len(ring)])) is None else -2)
            t = (ring[best - 1], ring[best], ring[(best + 1) % len(ring)])
            if bm.edges.get((t[0], t[2])) is not None:
                return -2, []
            worst = min(worst, fits(*[x.co for x in t]))
            tris.append(t)
            ring.pop(best)
        worst = min(worst, fits(*[x.co for x in ring]))
        return worst, tris + [tuple(ring)]
    mended = 0
    for want in (0.6, 0.75, 0.86):
        for _ in range(6):
            bad = [q for q in bm.faces if fits(*[v.co for v in q.verts]) < want]
            did = 0
            for q in bad:
                if not q.is_valid:
                    continue
                was = fits(*[v.co for v in q.verts])
                if was >= want:
                    continue
                # turn one of its edges, or take one of its corners away: whichever leaves the best-facing skin
                ways = []
                for e in q.edges:
                    if len(e.link_faces) != 2:
                        continue
                    x, y = e.link_faces
                    w = [l.vert for l in x.loops]
                    o = next(v for v in x.verts if v not in e.verts)
                    u = next(v for v in y.verts if v not in e.verts)
                    k = w.index(o)
                    b_, c_ = w[(k + 1) % 3], w[(k + 2) % 3]
                    if bm.edges.get((o, u)) is None:
                        ways.append((min(fits(o.co, b_.co, u.co), fits(o.co, u.co, c_.co)), 0, [x, y], [(o, b_, u), (o, u, c_)], None))
                for v in q.verts:
                    r = ring_of(v)
                    if r and 3 < len(r) < 12:
                        g, tris = fill(r)
                        ways.append((g - 0.05, 1, list(v.link_faces), tris, v))
                ways = [w for w in ways if w[0] > max(was, 0.3) + 0.05 and w[0] > min(fits(*[v.co for v in x.verts]) for x in w[2]) + 0.05]
                if not ways:
                    continue
                w = max(ways, key=lambda w_: w_[0])
                bmesh.ops.delete(bm, geom=w[2], context="FACES_ONLY")
                for t in w[3]:
                    bm.faces.new(t).smooth = True
                for e in [e for e in bm.edges if not e.link_faces]:     # (bmesh.ops.delete would take the corners too)
                    bm.edges.remove(e)
                if not keep and w[4] is not None and not w[4].link_edges:
                    bm.verts.remove(w[4])
                did += 1
            mended += did
            if not did:
                break
    return mended, fits


def tidy(me, hi, hn):
    """The thin mesh's slivers turned or closed up: every triangle ends facing as the full skin does there."""
    import bmesh
    from mathutils.kdtree import KDTree
    tree = KDTree(len(hi))
    for i, p in enumerate(hi.tolist()):
        tree.insert(p, i)
    tree.balance()
    bm = bmesh.new()
    bm.from_mesh(me)

    def look(face):
        """(how well it faces as the skin does, its height over its longest side)."""
        n = face.normal
        want = hn[tree.find(face.calc_center_median())[1]]
        return n.x * want[0] + n.y * want[1] + n.z * want[2], 2 * face.calc_area() / max(max(e.calc_length() for e in face.edges), 1e-9)
    turned = closed = 0
    for _ in range(12):
        bm.normal_update()
        bad = [q for q in bm.faces if (lambda k: k[0] < 0.35 or k[1] < 0.004)(look(q))]
        if not bad:
            break
        done = set()
        for q in bad:
            if not q.is_valid or any(v in done for v in q.verts):
                continue
            e = max(q.edges, key=lambda e_: e_.calc_length())
            if len(e.link_faces) != 2:
                continue
            was = min(look(x)[0] for x in e.link_faces)
            touched = {v for x in e.link_faces for v in x.verts}
            if touched & done:
                continue
            try:
                r = bmesh.utils.edge_rotate(e, False)
            except (ValueError, RuntimeError):
                r = None
            if r is not None:
                for x in r.link_faces:
                    x.normal_update()
                if min(look(x)[0] for x in r.link_faces) > max(was, 0.35) and min(look(x)[1] for x in r.link_faces) > 0.004:
                    turned += 1
                    done |= touched
                    continue
            short = min((x for v in q.verts for x in v.link_edges if x in q.edges), key=lambda e_: e_.calc_length()) if q.is_valid else r
            around = {v for v2 in short.verts for x in v2.link_edges for v in x.verts}
            ring = [{e_.other_vert(v) for e_ in v.link_edges} for v in short.verts]
            if len(ring[0] & ring[1]) == 2:                      # (else the skin would pinch)
                bmesh.ops.collapse(bm, edges=[short], uvs=False)
                closed += 1
            done |= {v for v in around if v.is_valid}
    # crumbs: closed bits of a few triangles beside the skin
    seen, crumbs = set(), []
    for v in bm.verts:
        if v in seen:
            continue
        bit, todo = {v}, [v]
        while todo:
            for e in todo.pop().link_edges:
                for w in e.verts:
                    if w not in bit:
                        bit.add(w)
                        todo.append(w)
        seen |= bit
        if len(bit) < 200:
            crumbs += bit
    bmesh.ops.delete(bm, geom=crumbs, context="VERTS")

    mended, fits = mend(bm, tree, hn)
    bm.normal_update()
    left = sorted(round(fits(*[v.co for v in q.verts]), 2) for q in bm.faces)
    log("low: %d slivers turned, %d closed, %d crumbs' corners gone, %d places mended; the worst faces fit %s; %d open edges" % (
        turned, closed, len(crumbs), mended, [float(x) for x in left[:6]], sum(len(e.link_faces) != 2 for e in bm.edges)))
    bm.to_mesh(me)
    bm.free()
    return G.coords(me), np.array([list(q.vertices) for q in me.polygons])


def thin_skin(co, F):
    """The bare skin in the game's few triangles: most of them where it is seen from a step away."""
    f = path("thin.npz")
    if os.path.exists(f) and os.path.getmtime(f) > os.path.getmtime(path("form.npz")):
        d = np.load(f)
        return d["co"], d["F"]
    G.fresh()
    ob = mesh_from("skin", co, F)
    head = step(co[:, 2], 8.1, 8.5) * (1 - step(co[:, 1], -2.0, -1.6))
    mane = (np.abs(co[:, 0]) < 0.4) * step(co[:, 2], 6.3, 6.6) * step(co[:, 1], -2.0, -1.8)
    foot = 1 - step(co[:, 2], 0.75, 1.0)
    keep = np.maximum.reduce([head, 0.55 * mane, 0.55 * foot])
    vg = ob.vertex_groups.new(name="keep")
    for lo in range(1, 21):
        ids = np.where(np.rint(keep * 20).astype(int) == lo)[0]
        if len(ids):
            vg.add(ids.tolist(), lo / 20 * 0.30, "REPLACE")
    d = ob.modifiers.new("lighten", "DECIMATE")
    d.ratio = SKIN_TRIS / (2 * len(F))
    d.use_collapse_triangulate = True
    d.vertex_group = "keep"
    d.invert_vertex_group = True
    d.vertex_group_factor = 0.55
    G.activate(ob)
    bpy.ops.object.modifier_apply(modifier=d.name)
    me = ob.data
    c, t = tidy(me, co, normals_of(co, F))
    np.savez(f, co=c, F=t)
    hd = (c[t].mean(1)[:, 2] > 8.2) & (c[t].mean(1)[:, 1] < -1.7)
    log("low: the skin in %d triangles, %d of them the head's" % (len(t), hd.sum()))
    return c, t


def loops_of(F):
    """The open edges as closed loops of corners."""
    e = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]).astype(np.int64)
    n = int(F.max()) + 1
    have = set((e[:, 0] * n + e[:, 1]).tolist())
    nxt = {}
    for a, b in e.tolist():
        if b * n + a not in have:
            nxt.setdefault(b, []).append(a)                       # round the hole
    out = []
    while nxt:
        a = next(iter(nxt))
        loop = [a]
        while True:
            b = nxt[loop[-1]].pop()
            if not nxt[loop[-1]]:
                del nxt[loop[-1]]
            if b == a:
                break
            loop.append(b)
        out.append(loop)
    return out


def sew(co, F, hole, ring, n):
    """Triangles between the skin's hole and a part's outer loop (both corner numbers in co), facing n."""
    def turn(l_):
        p = co[l_] - co[l_].mean(0)
        return np.cross(p, np.roll(p, -1, 0)).sum(0) @ n
    A, B = list(hole), list(ring)
    if turn(A) < 0:
        A = A[::-1]
    if turn(B) < 0:
        B = B[::-1]
    d = np.linalg.norm(co[A][:, None] - co[B][None], axis=2)
    i, j = np.unravel_index(d.argmin(), d.shape)
    A, B = A[i:] + A[:i], B[j:] + B[:j]
    a = b = 0
    out = []
    la, lb = len(A), len(B)
    while a < la or b < lb:
        pa, pb, qa, qb = A[a % la], B[b % lb], A[(a + 1) % la], B[(b + 1) % lb]
        go_a = b >= lb or (a < la and np.linalg.norm(co[qa] - co[pb]) <= np.linalg.norm(co[pa] - co[qb]))
        if go_a:
            out.append((pa, qa, pb))
            a += 1
        else:
            out.append((pa, qb, pb))
            b += 1
    out = np.array(out, np.int32)
    k = np.cross(co[out[:, 1]] - co[out[:, 0]], co[out[:, 2]] - co[out[:, 0]]) @ n
    return out if k.sum() > 0 else out[:, ::-1]


PART = {"skin": 0, "eye": 1, "lid": 2, "lash": 3, "nostril": 4, "tail": 5}


def build():
    """The game's mesh: the thin skin with holes cut for the new parts and the parts sewn or set in: arrays."""
    from mathutils.bvhtree import BVHTree
    form, F0 = np.load(path("form.npz")), np.load(path("skin.npz"))
    bare, Fq = form["co"], F0["F"]
    m = (bare[:, 2] > 7.9) & (bare[:, 1] < -1.7)
    face = Fq[m[Fq].all(1)]
    tree = BVHTree.FromPolygons(bare.tolist(), face.tolist())
    nrm = normals_of(bare, Fq)
    from mathutils.kdtree import KDTree
    near_bare = KDTree(int(m.sum()))
    for i_ in np.where(m)[0].tolist():
        near_bare.insert(bare[i_], i_)
    near_bare.balance()

    def onto(p):
        return nearest(tree, p)[1]
    co, F = thin_skin(bare, Fq)
    # the tail's old tuft off
    gone = (np.abs(co[:, 0]) < 0.62) & (co[:, 1] > 1.30) & (co[:, 2] < 2.93) & (co[:, 2] > 0.7)
    r = np.hypot(co[:, 0], (co[:, 1] - np.interp(co[:, 2], P.TZ, P.TY)) / 0.94)
    gone &= r < np.interp(co[:, 2], P.TZ, P.TR) + 0.09
    F = F[~gone[F].any(1)]
    part = np.zeros(len(F), np.int32)
    chart = np.zeros(len(F), np.int32)
    q = np.zeros((len(co), 2))
    where = []                                                   # (part's number, its own C, R, side) by chart

    def add(d, ch=0):
        nonlocal co, F, part, chart, q
        base = len(co)
        co, q = np.concatenate([co, d["co"]]), np.concatenate([q, d["q"]])
        F = np.concatenate([F, d["F"] + base])
        part = np.concatenate([part, np.full(len(d["F"]), PART[d["kind"]], np.int32)])
        chart = np.concatenate([chart, np.full(len(d["F"]), ch, np.int32)])
        return base

    def cut_and_sew(d, inside, n, ch):
        nonlocal F, part, chart
        out = inside(co)
        k = ~out[F].any(1)
        F, part, chart = F[k], part[k], chart[k]
        hs = [h for h in loops_of(F) if np.linalg.norm(co[h].mean(0) - d["co"][d["ring"]].mean(0)) < 0.15]
        assert hs, "no hole for the %s" % d["kind"]
        h = max(hs, key=len)
        log("  %s: a hole of %d corners%s" % (d["kind"], len(h), " (%d loops)" % len(hs) if len(hs) > 1 else ""))
        base = add(d, ch)
        t = sew(co, F, h, (d["ring"] + base).tolist(), n)
        nt_ = np.cross(co[t[:, 1]] - co[t[:, 0]], co[t[:, 2]] - co[t[:, 0]])
        hn_ = nrm[[near_bare.find(p_)[1] for p_ in co[t].mean(1).tolist()]]
        log("  %s: %d of its %d seam triangles face the wrong way" % (d["kind"], ((nt_ * hn_).sum(1) < 0).sum(), len(t)))
        F = np.concatenate([F, t])
        part = np.concatenate([part, np.zeros(len(t), np.int32)])
        chart = np.concatenate([chart, np.zeros(len(t), np.int32)])
    ch = 1

    def above(p):
        _, q_, _ = nearest(tree, p)
        return ((p - q_) * np.array([nrm[near_bare.find(o_)[1]] for o_ in q_.tolist()])).sum(1)
    for stand in np.arange(0.5, 3.01, 0.1):                      # the lashes stand as steep on both eyes, clear of either brow
        if min(above(P.lash_line(np.array(C), EYE_R, side, stand)).min() for C, side in EYES.values()) > 0.006:
            break
    log("  the lashes stand %.1f" % stand)
    for name, (C, side) in EYES.items():
        C = np.array(C)
        n, u, v = P.eye_frame(side)

        def past(p, C=C, side=side, u=u, v=v):
            """(angle off the eye's middle, the way round, the edge there, how far from the edge)."""
            d = p - C
            psi = np.arctan2(d @ v, d @ u)
            th, t0, _ = rim_seat(p, C, side)
            up = P.edge_at(psi, EYE_R)[1]
            E = C + (EYE_R + P.rim_height(up))[:, None] * P.direction(t0, psi, side)
            return th, psi, t0, np.linalg.norm(p - E, axis=1)
        far = np.linalg.norm(bare - C, axis=1) < 0.40
        bp = bare[far]
        bt, bpsi, b0, bd = past(bp)
        out_ = bt > b0 - 0.05

        def band(psi, dist):
            """The bare skin's points `dist` from the edge, by the way round."""
            q = np.empty((len(psi), 3))
            for i, (a_, e_) in enumerate(zip(psi, dist)):
                w = np.exp(-(((bpsi - a_ + math.pi) % (2 * math.pi) - math.pi) / 0.07) ** 2 - ((bd - e_) / 0.006) ** 2) * out_
                q[i] = (bp * w[:, None]).sum(0) / w.sum()
            return onto(q)
        d = P.lid(C, EYE_R, side, band)

        def inside(p):
            th, psi, t0, e_ = past(p)
            lim = P.LID_REACH * (1 + 0.25 * P.edge_at(psi, EYE_R)[1]) + 0.011
            return ((th < t0) | (e_ < lim)) & (np.linalg.norm(p - C, axis=1) < 0.42) & (p[:, 0] * side > -0.05)
        cut_and_sew(d, inside, n, ch)
        add(P.eyeball(C, EYE_R, side), ch + 1)
        ch += 2
        for l_ in P.lashes(C, EYE_R, side, stand):
            add(l_)
    for side, at in zip((1.0, -1.0), NOSTRILS):
        at = onto(np.array(at)[None])[0]
        n = nrm[np.linalg.norm(bare - at, axis=1) < 0.05].mean(0)
        n /= np.linalg.norm(n)
        d = P.nostril(at, side, onto, n)
        rg = d["co"][d["ring"]] - at
        e1 = rg[0] / np.linalg.norm(rg[0])
        e2 = np.cross(n, e1)
        ps, rr = np.arctan2(rg @ e2, rg @ e1), np.hypot(rg @ e1, rg @ e2)
        o = np.argsort(ps)

        def inside(p, at=at, e1=e1, e2=e2, n=n, px=ps[o], rx_=rr[o]):
            w = p - at
            lim = np.interp(np.arctan2(w @ e2, w @ e1), px, rx_, period=2 * math.pi)
            return (np.hypot(w @ e1, w @ e2) < lim + 0.010) & (np.abs(w @ n) < 0.13)
        cut_and_sew(d, inside, n, ch)
        ch += 1

    # the seams' slivers, made anew with the thin skin beside them; the rims of the lids and nostrils stay
    import bmesh
    sk = (part == 0) & (co[F].mean(1)[:, 2] > 8.0) & (co[F].mean(1)[:, 1] < -1.75)
    bm = bmesh.new()
    vs = [bm.verts.new(p_) for p_ in co.tolist()]
    for t in F[sk].tolist():
        bm.faces.new([vs[i_] for i_ in t]).smooth = True
    bm.verts.index_update()
    bm.normal_update()
    done, fits = mend(bm, near_bare, nrm, keep=True)
    t = np.array([[v_.index for v_ in f_.verts] for f_ in bm.faces], np.int32)
    log("  the seams: %d places mended; the worst faces fit %s" % (done, sorted(round(float(fits(*[v_.co for v_ in f_.verts])), 2) for f_ in bm.faces)[:6]))
    bm.free()
    F = np.concatenate([F[~sk], t])
    part, chart = (np.concatenate([a_[~sk], np.zeros(len(t), np.int32)]) for a_ in (part, chart))
    for d in P.tail_tuft():
        add(d)
    used = np.unique(F)
    new = np.full(len(co), -1, np.int32)
    new[used] = np.arange(len(used))
    co, q, F = co[used], q[used], new[F]
    log("low: %d triangles, %d corners; %s" % (len(F), len(co), {k: int((part == v).sum()) for k, v in PART.items()}))
    return co, F, part, chart, q


# where the nostrils lie on the bare muzzle: the two measured, evened out
NOSTRILS = ((0.112, -3.80, 8.545), (-0.140, -3.80, 8.545))


def apart(me, co, F, fine=4096):
    """The last few faces that lie over others on the map (in the fold under the tail's root) laid flat in an empty corner, each alone."""
    uv = np.empty(len(me.loops) * 2)
    me.uv_layers.active.data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 3, 2)
    own = np.full((fine, fine), -1, np.int32)
    over = {}
    for t, q in enumerate(uv * fine):
        a, b = np.floor(q.min(0)).astype(int), np.ceil(q.max(0)).astype(int)
        X, Y = np.meshgrid(np.arange(a[0], b[0]) + 0.5, np.arange(a[1], b[1]) + 0.5)
        ar = (q[1, 0] - q[0, 0]) * (q[2, 1] - q[0, 1]) - (q[1, 1] - q[0, 1]) * (q[2, 0] - q[0, 0])
        if abs(ar) < 1e-6:
            continue
        b0 = ((q[1, 0] - X) * (q[2, 1] - Y) - (q[1, 1] - Y) * (q[2, 0] - X)) / ar
        b1 = ((q[2, 0] - X) * (q[0, 1] - Y) - (q[2, 1] - Y) * (q[0, 0] - X)) / ar
        m = (b0 > 0.02) & (b1 > 0.02) & (b0 + b1 < 0.98)
        cell = own[a[1]:b[1], a[0]:b[0]]
        for o in np.unique(cell[m & (cell >= 0)]):
            over.setdefault(t, set()).add(int(o))
            over.setdefault(int(o), set()).add(t)
        cell[m & (cell < 0)] = t
    out = []
    while over:                                                  # the face over most others first
        t = max(over, key=lambda k: len(over[k]))
        out.append(t)
        for o in over.pop(t):
            over[o].discard(t)
        over = {k: v for k, v in over.items() if v}
    face, _ = raster(uv, 1024)
    used = face >= 0
    size = np.linalg.norm(np.cross(co[F[:, 1]] - co[F[:, 0]], co[F[:, 2]] - co[F[:, 0]]), axis=1)
    A = np.abs(np.cross(uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]))
    k = math.sqrt(np.median(A / np.maximum(size, 1e-12)))
    for t in out:
        a, b, c = co[F[t]]
        e = (b - a) / np.linalg.norm(b - a)
        x = (c - a) @ e
        q = np.array([(0, 0), (np.linalg.norm(b - a), 0), (x, np.linalg.norm(c - a - x * e))]) * k
        q -= q.min(0)
        w, h = np.ceil(q.max(0) * 1024).astype(int) + 6
        full = np.pad(used.astype(np.int32).cumsum(0).cumsum(1), ((1, 0), (1, 0)))
        free = full[h:, w:] - full[:-h, w:] - full[h:, :-w] + full[:-h, :-w] == 0
        y0, x0 = np.argwhere(free)[0]
        uv[t] = q + (np.array([x0, y0]) + 3) / 1024
        used[y0:y0 + h, x0:x0 + w] = True
    me.uv_layers.active.data.foreach_set("uv", uv.ravel())
    log("  %d faces taken off others on the map: %s" % (len(out), np.round(co[F[out]].mean(1), 2).tolist()))


CORE = 228                                                       # the tuft's core: its first faces (rm_giraffe_parts.tail_tuft)


def stage_low():
    t0 = time.time()
    co, F, part, chart, q = build()
    from mathutils.bvhtree import BVHTree
    was = co.copy()                                              # the weights are read where the corners stood
    hc, hT = full_mesh()[:2]
    move = mouth(hc, hT)
    m = np.zeros(len(co), bool)
    m[np.unique(F[part == 0])] = True
    m &= (co[:, 1] < -3.2) & (co[:, 2] < 8.8)
    k = np.where(np.linalg.norm(move, axis=1)[hT].max(1) > 1e-5)[0]
    f, at, off = nearest(BVHTree.FromPolygons(hc.tolist(), hT[k].tolist()), co[m])
    b = bary(at, hc[hT[k[f]]])
    co[m] += (move[hT[k[f]]] * b[:, :, None]).sum(1) * (off < 0.02)[:, None]
    log("  the mouth's corners: %d corners moved, at most %.4f" % ((np.linalg.norm(co - was, axis=1) > 1e-5).sum(), np.linalg.norm(co - was, axis=1).max()))
    # the tail's rod ended in the open just over its tuft, like a cut pipe: its last ring goes down inside the leaves
    e = np.sort(np.concatenate([F[part == 0][:, [i, (i + 1) % 3]] for i in range(3)]), 1)
    e, n = np.unique(e, axis=0, return_counts=True)
    ring = np.unique(e[n == 1])
    ring = ring[(co[ring, 2] < 3.2) & (co[ring, 1] > 1.5) & (np.abs(co[ring, 0]) < 0.4)]
    c = co[ring].mean(0)
    log("  the rod's end: %d corners round %s, %.3f across" % (len(ring), np.round(c, 3), np.linalg.norm((co[ring] - c)[:, :2], axis=1).mean()))
    co[ring, :2] = c[:2] + (co[ring, :2] - c[:2]) * 0.84
    co[ring, 2] -= 0.075
    # tubes cut lengthwise, or they fold flat on the map: the tail's rod (its narrow side towards the body), the tuft's core
    mid = co[F].mean(1)
    dx, dy = mid[:, 0], mid[:, 1] - np.interp(mid[:, 2], (2.9, 3.4, 3.8, 4.4, 5.0, 5.6), (1.985, 1.970, 1.995, 2.050, 2.090, 2.000))
    rod = (part == 0) & (mid[:, 2] > 2.8) & (mid[:, 2] < 4.7) & (np.hypot(dx, dy) < 0.27) & (mid[:, 1] > 1.72)
    round_ = np.degrees(np.arctan2(dx, dy))                      # 0 = away from the body
    chart = np.where(rod, np.where(np.abs(round_) < 122, 101, 102), chart)
    core = np.where(part == PART["tail"])[0][:CORE]
    chart[core] = 103 + (np.floor((round_[core] + 180) / 120).astype(int) % 3)
    G.fresh()
    ob = mesh_from(G.NAME, co, F, {"q0": q[:, 0], "q1": q[:, 1], "was": was})
    me = ob.data
    for k, v in (("part", part), ("uv_piece", chart)):
        me.attributes.new(k, "INT", "FACE").data.foreach_set("value", v.astype(np.int32))
    cut = np.zeros(len(F), np.int32)                             # the long neck, the head and the legs laid out apart from the body
    cut[(mid[:, 1] < -1.3) & (mid[:, 2] > 5.6)] = 1
    cut[(mid[:, 2] > 8.35) & (mid[:, 1] < -1.7)] = 2
    cut[mid[:, 2] < 3.3] = 3
    me.attributes.new("uv_cut", "INT", "FACE").data.foreach_set("value", cut)
    big = np.ones(len(F), np.float32)
    big[part == PART["eye"]] = 2.3
    big[(part == PART["lid"]) | (part == PART["nostril"])] = 1.35
    big[part == PART["lash"]] = 1.2
    me.attributes.new("uv_scale", "FLOAT", "FACE").data.foreach_set("value", big)
    me.uv_layers.new(name="UVMap")
    M.better_uvs(ob)
    apart(me, co, F)
    bpy.ops.wm.save_as_mainfile(filepath=path("giraffe_low.blend"))
    log("low done in %.0f s" % (time.time() - t0))


# ------------------------------------------------------------------ maps

# places on the full skin painted over with the cream: (how wide, a line of points). Seen from close by, after the mesh was done, so
# they are put in as the maps are read and leave the mesh alone.
CREAM = [
    (0.050, [(-0.284, 1.105, 4.240), (-0.278, 1.240, 4.270), (-0.272, 1.370, 4.325)]),        # the tongues of the spots behind the belly
    (0.045, [(-0.290, 1.180, 4.200), (-0.298, 1.240, 4.170)]),
    (0.050, [(0.280, 1.115, 4.245), (0.277, 1.250, 4.280), (0.272, 1.380, 4.325)]),
    (0.045, [(0.292, 1.200, 4.210), (0.297, 1.250, 4.180)]),
    (0.090, [(0.570, 0.585, 4.292)]), (0.110, [(-0.556, 0.596, 4.289)]),                      # crumbs inside the thighs
    (0.080, [(0.250, 2.020, 5.390), (0.257, 2.044, 5.270)]),                                  # and one at the tail's root, on one side only
    (0.032, [(0.342, 1.850, 5.375), (0.350, 1.870, 5.335)]),                                  # a drip under the spot beside it
]


def touch_up(co, T, sd):
    """The crumbs off, and the edges on the thin tail, a few corners across, drawn smoother than the skin's own step lets them be."""
    nb, cnt = ring_table(len(co), T, 12)
    new, round_ = sd.copy(), np.zeros(len(co), np.float32)
    for r, line in CREAM:
        a = np.array(line)
        d = np.linalg.norm(co - a[0], axis=1)
        for u, v in zip(a[:-1], a[1:]):
            t = np.clip(((co - u) @ (v - u)) / ((v - u) @ (v - u)), 0, 1)
            d = np.minimum(d, np.linalg.norm(co - u - t[:, None] * (v - u), axis=1))
        new = np.maximum(new, 1 - 2 * step(d, r - 0.012, r + 0.012)).astype(np.float32)
        round_ = np.maximum(round_, 1 - step(d, r + 0.05, r + 0.11))
    soft = soften(nb, cnt, np.clip(new * 1.5, -1, 1), 16)
    new = np.where(round_ > 0, new + (soft - new) * round_, new)
    y = np.interp(co[:, 2], (2.9, 3.4, 3.8, 4.4, 5.0, 5.6), (1.985, 1.970, 1.995, 2.050, 2.090, 2.000))
    rod = (1 - step(np.hypot(co[:, 0], co[:, 1] - y), 0.24, 0.29)) * (1 - step(co[:, 2], 5.2, 5.5)) * step(co[:, 2], 2.9, 3.0) * (co[:, 1] > 1.72)
    on = np.where(rod > 0)[0]                                    # by true distances: the corners' own rows are not quite even
    by = np.where((np.abs(co[:, 0]) < 0.36) & (co[:, 1] > 1.66) & (co[:, 2] > 2.8) & (co[:, 2] < 5.6))[0]
    old = new.copy()
    for i in range(0, len(on), 1000):
        j = on[i:i + 1000]
        w = np.exp(-((co[j][:, None] - co[by]) ** 2).sum(2) / (2 * 0.020 ** 2))
        new[j] += ((w @ old[by]) / w.sum(1) - 0.04 - old[j]) * rod[j]
    return new.astype(np.float32)


SIZE = 2048


def raster(uv, size):
    """Every texel's triangle and place in it: inside first, then a texel and a half round each piece."""
    face = np.full((size, size), -1, np.int32)
    bar = np.zeros((size, size, 3), np.float32)
    gap = np.full((size, size), 9.0, np.float32)
    A = uv * size
    lo = np.maximum(np.floor(A.min(1) - 2).astype(int), 0)
    hi = np.minimum(np.ceil(A.max(1) + 2).astype(int), size)
    for t in range(len(A)):
        (x0, y0), (x1, y1) = lo[t], hi[t]
        p0, p1, p2 = A[t]
        area = (p1[0] - p0[0]) * (p2[1] - p0[1]) - (p1[1] - p0[1]) * (p2[0] - p0[0])
        if abs(area) < 1e-9 or x1 <= x0 or y1 <= y0:
            continue
        X, Y = np.meshgrid(np.arange(x0, x1) + 0.5, np.arange(y0, y1) + 0.5)
        b0 = ((p1[0] - X) * (p2[1] - Y) - (p1[1] - Y) * (p2[0] - X)) / area
        b1 = ((p2[0] - X) * (p0[1] - Y) - (p2[1] - Y) * (p0[0] - X)) / area
        b2 = 1 - b0 - b1
        hgt = abs(area) / np.array([np.linalg.norm(p2 - p1), np.linalg.norm(p0 - p2), np.linalg.norm(p1 - p0)])
        out = np.maximum(np.maximum(-b0 * hgt[0], -b1 * hgt[1]), -b2 * hgt[2])          # texels past the nearest side
        out = np.maximum(out, 0)
        g_ = gap[y0:y1, x0:x1]
        k = (out < 1.6) & (out < g_)
        if k.any():
            g_[k] = out[k]
            face[y0:y1, x0:x1][k] = t
            bar[y0:y1, x0:x1][k] = np.stack([b0, b1, b2], -1)[k]
    return face, bar


def spread(a, full):
    """The empty places filled from the pieces round them (pull and push)."""
    levels = [(np.where(full[..., None], a, 0).astype(np.float32), full.astype(np.float32))]
    while levels[-1][1].shape[0] > 1:
        c, m = levels[-1]
        h, w = m.shape
        m2 = m.reshape(h // 2, 2, w // 2, 2).sum((1, 3))
        c2 = (c * m[..., None]).reshape(h // 2, 2, w // 2, 2, -1).sum((1, 3)) / np.maximum(m2, 1e-6)[..., None]
        levels.append((c2, np.minimum(m2, 1)))
    c = levels[-1][0]
    for c1, m1 in reversed(levels[:-1]):
        c = np.where((m1 > 0)[..., None], c1, c.repeat(2, 0).repeat(2, 1))
    return c


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)


WET = {"coat": 0.13, "brown": 0.13, "hoof": 0.20, "eye": 0.90, "lid": 0.16, "nostril": 0.22}


def stage_maps():
    """The colour (its alpha the smoothness) and the bumps, texel by texel, off the full mesh and the parts' own painters."""
    from mathutils.bvhtree import BVHTree
    t0 = time.time()
    bpy.ops.wm.open_mainfile(filepath=path("giraffe_low.blend"))
    ob = bpy.data.objects[G.NAME]
    me = ob.data
    F = faces_of(me)
    co = G.coords(me)
    L = np.arange(len(me.loops)).reshape(-1, 3)
    uv = np.empty(len(me.loops) * 2)
    me.uv_layers.active.data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)[L]
    part = np.empty(len(F), np.int32)
    me.attributes["part"].data.foreach_get("value", part)
    q = np.empty((2, len(co)), np.float32)
    me.attributes["q0"].data.foreach_get("value", q[0])
    me.attributes["q1"].data.foreach_get("value", q[1])
    me.calc_tangents()
    lt, ln, ls = (np.empty(len(me.loops) * k, np.float32) for k in (3, 3, 1))
    me.loops.foreach_get("tangent", lt)
    me.loops.foreach_get("normal", ln)
    me.loops.foreach_get("bitangent_sign", ls)
    lt, ln = lt.reshape(-1, 3), ln.reshape(-1, 3)
    face, bar = raster(uv, SIZE)
    full = face >= 0
    f, b = face[full], bar[full]
    area3 = np.linalg.norm(np.cross(co[F[:, 1]] - co[F[:, 0]], co[F[:, 2]] - co[F[:, 0]]), axis=1).sum() / 2
    log("maps: %.0f %% of the map used, %.1f mm a texel on the whole" % (100 * full.mean(), 1000 * math.sqrt(area3 / full.sum())))
    p = (co[F[f]] * b[:, :, None]).sum(1).astype(np.float32)
    N = (ln[L[f]] * b[:, :, None]).sum(1)
    T_ = (lt[L[f]] * b[:, :, None]).sum(1)
    sg = ls[L[f][:, 0]]
    qq = np.stack([(q[i][F[f]] * b).sum(1) for i in range(2)], 1)
    pt = part[f]
    hc, hT, hn, x = full_mesh()
    move = mouth(hc, hT)
    hc = (hc + move).astype(np.float32)
    x["sd"] = touch_up(hc, hT, x["sd"])
    k = grow(ring_table(len(hc), hT, 12)[0], np.linalg.norm(move, axis=1) > 1e-6, 1)
    hn = np.where(k[:, None], normals_of(hc, hT), hn)
    tree = BVHTree.FromPolygons(hc.tolist(), hT.tolist())
    ask = pt != PART["eye"]
    hf, hp, off = nearest(tree, p[ask])
    lip = smile(tree, p[ask])[:, None]
    del tree
    hb = bary(hp, hc[hT[hf]]).astype(np.float32)
    get = lambda v: (v[hT[hf]] * (hb[:, :, None] if v.ndim == 2 else hb)).sum(1)
    log("maps: read off the full mesh in %.0f s, 99.9 %% of it within %.4f" % (time.time() - t0, np.percentile(off, 99.9)))
    sd, dk = get(x["sd"]), get(x["dk"])
    e = 0.24                                                     # an edge two texels and a half wide: no steps when seen close
    at = np.full((SIZE, SIZE), np.nan, np.float32)               # where the field is steep on the map, wider: no steps there either
    where = np.where(full.ravel())[0][ask]
    at.ravel()[where] = sd
    slope = np.zeros((SIZE, SIZE), np.float32)
    for ax in (0, 1):
        d_ = np.abs(np.roll(at, -1, ax) - np.roll(at, 1, ax)) / 2
        slope = np.hypot(slope, np.where(np.isfinite(d_), d_, 0))
    e1 = np.maximum(e, 1.7 * np.minimum(slope.ravel()[where], 0.3))
    log("maps: the spots' edges widened on %.1f %% of the skin" % (100 * ((e1 > e) & (np.abs(sd) < e1)).mean()))
    k1, k2 = step(sd / e1, -1, 1)[:, None], step(dk, -e, e)[:, None]
    cream, spot, brown = get(x["cream"]), get(x["spot"]), get(x["brown"])
    pa, qa = pt[ask], qq[ask]
    col = (spot * (1 - k1) + cream * k1) * (1 - k2) + brown * k2
    wet = WET["coat"] * (1 - k2[:, 0]) + np.where(p[ask][:, 2] < 0.8, WET["hoof"], WET["brown"]) * k2[:, 0]
    lip[pa != 0] = 0
    col = lin(srgb(col) * (1 - lip) + SMILE_DARK * lip)
    m = pa == PART["lid"]
    k = P.paint_lid(qa[m])[:, None]
    col[m] = lin(srgb(cream[m]) * (1 - k) + P.LID_DARK * k)
    wet[m] = WET["coat"] * (1 - k[:, 0]) + WET["lid"] * k[:, 0]
    m = pa == PART["lash"]
    col[m], wet[m] = lin(P.LID_DARK), WET["lid"]
    m = pa == PART["nostril"]
    k, c = P.paint_nostril(qa[m])
    col[m] = lin(srgb(cream[m]) * (1 - k[:, None]) + c * k[:, None])
    wet[m] = WET["coat"] * (1 - k) + WET["nostril"] * k
    warm = lin(np.array([0.469, 0.273, 0.125]))
    m = pa == PART["tail"]
    col[m] = warm * (1 - 0.30 * qa[m][:, :1])
    n = get(hn)
    M_ = np.stack([T_[ask], np.cross(N[ask], T_[ask]) * sg[ask][:, None], N[ask]], 2).astype(np.float64)
    det = np.abs(np.linalg.det(M_)) > 1e-6
    t = np.zeros_like(n)
    t[:, 2] = 1
    sk = (pa == 0) & det
    t[sk] = np.linalg.solve(M_[sk], n[sk].astype(np.float64)[:, :, None])[:, :, 0]
    t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-6)
    low_z = t[:, 2] < 0.25
    log("maps: %.3f %% of the skin's texels lean over 75 degrees off the low mesh" % (100 * low_z[sk].mean()))
    t[low_z] = (0, 0, 1)
    C, W_, B_ = np.zeros((len(p), 3)), np.zeros(len(p)), np.tile(np.array([0.0, 0, 1]), (len(p), 1))
    C[ask], W_[ask], B_[ask] = srgb(col), wet, t
    for name, (c, side) in EYES.items():
        m = (pt == PART["eye"]) & (np.linalg.norm(p - c, axis=1) < 0.26)
        C[m], W_[m] = P.paint_eye(p[m].astype(float), c, EYE_R, side), WET["eye"]
    out = os.path.join(WORK, "out")
    tex = os.path.join(WORK, "textures")
    os.makedirs(out, exist_ok=True)
    os.makedirs(tex, exist_ok=True)

    def sheet(v):
        a = np.zeros((SIZE, SIZE, v.shape[1]), np.float32)
        a[full] = v
        return spread(a, full)
    al = sheet(np.concatenate([C, W_[:, None]], 1))
    nm = sheet(B_ * 0.5 + 0.5)
    save_png(al, os.path.join(out, "RM_A_Giraffe_Albedo.png"), "sRGB")
    one = np.ones((SIZE, SIZE, 1), np.float32)
    save_png(np.concatenate([al[..., :3], one], 2), os.path.join(tex, "RM_Giraffe_Albedo.png"), "sRGB")
    for d in (os.path.join(out, "RM_A_Giraffe_Normal.png"), os.path.join(tex, "RM_Giraffe_Normal.png")):
        save_png(np.concatenate([nm, one], 2), d, "Non-Color")
    ro = (1 - al[..., 3:]).reshape(SIZE // 2, 2, SIZE // 2, 2).mean((1, 3))[..., None]
    save_png(np.concatenate([ro, ro, ro, np.ones_like(ro)], 2), os.path.join(tex, "RM_Giraffe_Roughness.png"), "Non-Color")
    log("maps done in %.0f s" % (time.time() - t0))


def save_png(a, file, space):
    h, w = a.shape[:2]
    im = bpy.data.images.new(os.path.basename(file), w, h, alpha=True)
    im.colorspace_settings.name = space
    im.alpha_mode = "CHANNEL_PACKED"
    im.pixels.foreach_set(np.clip(a, 0, 1).astype(np.float32).ravel())
    im.filepath_raw = file
    im.file_format = "PNG"
    im.save()
    bpy.data.images.remove(im)


# ------------------------------------------------------------------ rig

def stage_rig():
    """The new skin on the old bones: every corner moves as the old skin's nearest point did."""
    bpy.ops.wm.open_mainfile(filepath=path("giraffe_low.blend"))
    me = bpy.data.objects[G.NAME].data
    co, F = G.coords(me), faces_of(me)
    part = np.empty(len(F), np.int32)
    me.attributes["part"].data.foreach_get("value", part)
    was = np.empty(len(co) * 3, np.float32)
    me.attributes["was"].data.foreach_get("vector", was)
    was = was.reshape(-1, 3)
    for k in ("part", "uv_piece", "uv_cut", "uv_scale", "q0", "q1", "was"):
        me.attributes.remove(me.attributes[k])
    me.name = "giraffe clean"
    bpy.data.libraries.write(path("mesh.blend"), {me}, fake_user=True)
    old, _, W0, names = old_rig()
    W, off = shares(was)
    col = {n: i for i, n in enumerate(names)}
    stiff = np.zeros(len(co), bool)
    stiff[np.unique(F[np.isin(part, [PART["eye"], PART["lid"], PART["lash"]])])] = True
    W[stiff] = 0
    W[stiff, col["head"]] = 1
    # a leaf of the tail's tuft goes with the tail only, never with a thigh beside it
    tail = np.zeros(len(co), bool)
    tail[np.unique(F[part == PART["tail"]])] = True
    keep = np.array([n.startswith("tail") for n in names])
    W[np.ix_(tail, ~keep)] = 0
    lost = tail & (W.sum(1) < 0.3)
    W[lost, col["tail_05"]] = 1
    # a hoof stands where its own bones hold it: the middle of the old front soles went with the chest and slid as it moved
    low = (co[:, 2] < 1.0) & (np.abs(co[:, 0]) > 0.5) & ~tail
    leg = np.array([n.split("_")[0] in ("forearm", "hand", "finger", "shin", "foot", "toe") for n in names])
    W[np.ix_(low, ~leg)] = 0
    bare = low & (W.sum(1) < 0.3)
    log("rig: %d of the hooves' corners hung on the body, %d of them wholly" % ((low & (W.sum(1) < 0.98)).sum(), bare.sum()))
    for i in np.where(bare)[0]:
        W[i] = 0
        W[i, col[("finger" if co[i, 1] < 0 else "toe") + ("_l" if co[i, 0] > 0 else "_r")]] = 1
    W = G.limit_normalize(W, 4)
    M.WORK = OLD
    rigj = M.load_json("rig.json")
    bpy.ops.wm.open_mainfile(filepath=os.path.join(OLD, "giraffe_rig.blend"))
    ob = bpy.data.objects[G.NAME]
    was = ob.data
    mat = was.materials[0]
    with bpy.data.libraries.load(path("mesh.blend")) as (src, dst):
        dst.meshes = ["giraffe clean"]
    new = dst.meshes[0]
    ob.data = new
    name = was.name
    bpy.data.meshes.remove(was)
    new.name = name
    new.use_fake_user = False
    new.materials.clear()
    new.materials.append(mat)
    ob.vertex_groups.clear()
    G.write_weights(ob, names, W)
    imgs = {}
    for key, kind in (("basecolor", "Albedo"), ("normal", "Normal"), ("roughness", "Roughness")):
        im = bpy.data.images.load(os.path.join(WORK, "textures", "RM_Giraffe_%s.png" % kind))
        im.colorspace_settings.name = "sRGB" if key == "basecolor" else "Non-Color"
        im.pack()
        imgs[key] = im
    G.wire(ob, mat.name, imgs)
    np.save(path("W.npy"), W)
    np.save(path("rest_co.npy"), co)
    M.WORK = WORK
    for n in ("rig.json", "parts.json", "held.json", "shape.json", "low.json"):
        if not os.path.exists(os.path.join(OLD, n)):
            continue
        with open(os.path.join(OLD, n), "rb") as a, open(path(n), "wb") as b:
            b.write(a.read())
    bpy.ops.wm.save_as_mainfile(filepath=path("giraffe_rig.blend"))
    # how far the skin has gone from the old one, both ways
    from mathutils.bvhtree import BVHTree
    oc, oF, _, _ = old_rig()
    d1 = nearest(BVHTree.FromPolygons(oc.tolist(), oF.tolist()), co)[2]
    d2 = nearest(BVHTree.FromPolygons(co.tolist(), F.tolist()), oc)[2]
    skin = np.zeros(len(co), bool)
    skin[np.unique(F[part == 0])] = True
    log("rig: %d corners, at most %d bones each; the plain skin lies within %.4f of the old (99 %%: %.4f); the old within %.4f (99 %%: %.4f)" % (
        len(co), (W > 0).sum(1).max(), d1[skin].max(), np.percentile(d1[skin], 99), d2.max(), np.percentile(d2, 99)))
    for k, v in PART.items():
        i = np.unique(F[part == v])
        log("   %-8s new corners from the old skin: %.4f at most, half %.4f" % (k, d1[i].max(), np.median(d1[i])))


SLOT = "RM_Giraffe.001"


def stage_export():
    """As rm_giraffe_model.stage_export, into WORK/out: the rig, its far copy (the maps are stage maps')."""
    M.WORK = WORK
    M.stage_maps = lambda: None
    write = M.write_fbx

    def four(rig, meshes, file):                                 # the far copy's collapsed corners carry five and six bones: the four heaviest
        for ob in meshes:
            names = [g.name for g in ob.vertex_groups]
            W = G.read_weights(ob, names)
            if (W > 1e-4).sum(1).max() > 4:
                G.write_weights(ob, names, G.limit_normalize(W, 4))
            m = ob.data.materials[0]                             # the slot's name in the game's file
            other = bpy.data.materials.get(SLOT)
            if other and other != m:
                other.name = "not this one"
            m.name = SLOT
        write(rig, meshes, file)
    M.write_fbx = four
    M.stage_export()


if __name__ == "__main__":
    for st in G.ARGS:
        globals()["stage_" + st]()

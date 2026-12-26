"""rm_giraffe_model.py - the royal menagerie's giraffe made again from the user's Tripo model (R1121, 2026-12-25, the user:
"모델링이 이상해보임 뜩히 목 90도로 꺾이는 게 별로임").

    blender -b --factory-startup --python rm_giraffe_model.py -- shape low rig pose export

Before (rm_anim_giraffe.py, 12-21) the foal was stretched to fit the grey box: its barrel x 3.8, its neck squared to 1.4 m,
its mane pressed flat, its coat painted again. Now the Tripo model keeps its own proportions, coat and round neck, as tall as
it stood before (K = 1), and the walked floor, the step at its rump, the feeding rack and the second giraffe's stand are made
to fit it (NOTES '12-25'). What is still done to it, all small:
  - its head, turned 12 degrees to its left in the Tripo model, faces straight ahead (the way over it runs down its nose);
  - (the braided mane is the Tripo model's own, its height too: the user, 12-25, "목에 털 복원 시켜 놔"; the walked floor
    is fitted to it instead);
  - its neck is 1.16 times as wide across (a pawn walks along it);
  - the two horns stand a little farther apart and lean out (a pawn walks between them);
  - the tail, which stood straight out behind, hangs.
Stages: shape (the Tripo mesh, full) -> low (30,000 triangles, new uvs, the Tripo painting baked onto them) -> rig (bones,
weights) -> table (the solid parts and the walked line, RoyalMenagerieTimes.GiraffeRig.cs) -> export (Giraffe_rig.fbx, LOD1,
textures). To look: pose, film, film_old, compare_old, compare_new, shape_stills.
Works in "T": metres at the old 10.3105 scale (the withers 6.2 up); x K on export. Faces -y, up +z, origin between the hooves.
The helpers are rm_anim_giraffe.py's (kept for them and as the record of the old model).
"""
import json, math, os, sys, time

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy                                   # noqa: E402
import rm_anim_giraffe as G                  # noqa: E402

K = 1.0                       # GameScale: T -> metres in the game (the pen and its floor stay as they were)
SCALE = 10.310479765264741    # Tripo -> T (its withers at 6.2)
WORK = os.path.join(os.environ.get("RMG_WORK") or G.WORK, "v1225")
STILLS = os.path.join(HERE, "stills")
NECKS = 8
log = G.log
smoothstep = G.smoothstep


def blend(stage):
    return os.path.join(WORK, "giraffe_%s.blend" % stage)


def save_json(name, d):
    with open(os.path.join(WORK, name), "w") as f:
        json.dump(d, f, indent=1, default=lambda o: o.tolist() if hasattr(o, "tolist") else float(o))


def load_json(name):
    with open(os.path.join(WORK, name)) as f:
        return json.load(f)


# ------------------------------------------------------------------ shape

# measured off the turned Tripo mesh in T, y as it comes (the origin is moved between the hooves at the end)
NA = np.array([0.0, -2.51575706, 5.77386867])        # the neck's middle line: a point low in it, its direction, its back's
NU = np.array([0.0, -0.25705503, 0.96639677])
NN = np.array([0.0, 0.96639677, 0.25705503])
YAW_AT = np.array([0.0, -3.30, 8.9])                 # the head turns about this upright line
YAW = 11.5                                           # degrees it is turned to its left
HORN_OUT, HORN_LEAN = 0.16, 17.0                     # each horn moved out (T) and leaned out (degrees)


def mane_mask(me, co):
    rgb = G.vertex_rgb(me, G.source_maps()["basecolor"])
    C, lab = G.kmeans(rgb)
    order = np.argsort(C.mean(1))
    dark = lab == order[0]
    t, v = (co - NA) @ NU, (co - NA) @ NN
    return dark & (t > -0.6) & (t < 4.3) & (v > 0.15) & (co[:, 2] > 5.8) & (np.abs(co[:, 0]) < 0.45)


def stage_shape():
    t0 = time.time()
    os.makedirs(WORK, exist_ok=True)
    G.fresh()
    ob = G.import_tripo()
    ob.name = "giraffe hi"
    me = ob.data
    raw = G.coords(me)
    co = np.stack([-raw[:, 1], raw[:, 0], raw[:, 2]], 1)
    co[:, 2] -= co[:, 2].min()
    co[:, 0] -= np.median(co[:, 0])
    co *= SCALE
    ed = G.edges(me)
    base = co.copy()
    mane = mane_mask(me, co)

    # the body's middle across: the barrel's
    m = (co[:, 1] > -1.6) & (co[:, 1] < 0.2) & (co[:, 2] > 4.6) & (co[:, 2] < 5.6)
    bx = 0.5 * (co[m, 0].min() + co[m, 0].max())
    co[:, 0] -= bx

    # --- the head straight ahead: turned back about the upright line at the neck's top, the turn coming in up the neck
    t = (co - NA) @ NU
    w = smoothstep(t, 2.3, 3.3)
    w = np.maximum(w, ((co[:, 1] < -3.9) & (co[:, 2] > 7.9)).astype(float))
    w = G.smooth_field(w, ed, 6)
    a = -np.radians(YAW) * w             # its left is +x and it looks to -y: turning right = clockwise from above
    dx, dy = co[:, 0] - YAW_AT[0], co[:, 1] - YAW_AT[1]
    co[:, 0] = YAW_AT[0] + dx * np.cos(a) - dy * np.sin(a)
    co[:, 1] = YAW_AT[1] + dx * np.sin(a) + dy * np.cos(a)
    co[:, 0] -= 0.08 * w                 # and stands over the neck's middle
    muzzle = (co[:, 1] < -4.6) & (co[:, 2] > 8.0)
    horns = (co[:, 2] > 9.95) & (co[:, 1] < -3.2)
    log("head: the muzzle's middle x %.3f, the horns' %.3f, the neck's (t 2) %.3f" % (
        0.5 * (co[muzzle, 0].min() + co[muzzle, 0].max()), 0.5 * (co[horns, 0].min() + co[horns, 0].max()),
        np.mean(co[np.abs(t - 2) < .05, 0])))

    # --- the horns: out and leaning out, the skull round each foot going with it
    for sgn in (1.0, -1.0):
        h = (co[:, 0] * sgn > 0.05) & (co[:, 2] > 9.72) & (np.abs(co[:, 1] + 3.72) < 0.5) & (np.abs(co[:, 0]) < 0.85)
        ball = h & (co[:, 2] > 10.0)
        cb = co[ball].mean(0)
        foot = np.array([sgn * 0.27, cb[1] - 0.10, 9.62])
        ax = np.hypot(co[:, 0] - foot[0], co[:, 1] - foot[1])
        k_ = smoothstep(co[:, 2], 9.50, 9.78) * (co[:, 0] * sgn > -0.02) * (1.0 - smoothstep(ax, 0.50, 0.72))
        # the ears' roots stay (they are behind and farther out than the horns)
        k_ = k_ * (1.0 - smoothstep(np.abs(co[:, 0]), 0.62, 0.80) * (co[:, 2] < 9.95))
        k_ = G.smooth_field(k_, ed, 4)
        lean = np.radians(HORN_LEAN) * sgn * k_ * smoothstep(co[:, 2], 9.6, 9.95)
        dz, dx = co[:, 2] - foot[2], co[:, 0] - foot[0]
        moved = k_ > 1e-4
        x2 = foot[0] + dx * np.cos(lean) + dz * np.sin(lean) + sgn * HORN_OUT * k_
        z2 = foot[2] - dx * np.sin(lean) + dz * np.cos(lean)
        co[:, 0] = np.where(moved, x2, co[:, 0])
        co[:, 2] = np.where(moved, z2, co[:, 2])
        log("horn %+d: the ball's middle %s -> %s" % (sgn, np.round(cb, 2), np.round(co[ball].mean(0), 2)))

    # --- the tail hung down (rm_anim_giraffe's way, closer to the rump)
    rump_y = 0.07 * SCALE
    pts, rads = G.measure_tail(co, rump_y + 0.15)
    first = pts[0] - (pts[1] - pts[0]) * ((pts[0][1] - rump_y) / max(pts[1][1] - pts[0][1], 1e-6))
    pts = np.vstack([first, pts])
    rads = np.concatenate([[rads[0]], rads])
    line = G.resample(pts, 10)
    seg = np.linalg.norm(np.diff(line, axis=0), axis=1)
    downs = [72, 90, 96, 95, 93, 91, 90, 89, 88, 88]
    new = [np.array(line[0])]
    for L, dn in zip(seg, downs):
        r = math.radians(dn)
        new.append(new[-1] + L * np.array([0.0, math.cos(r), -math.sin(r)]))
    new = np.array(new)
    sp, dist = G.project_polyline(co, line)
    rad_at = np.interp(sp, G.polyline_param(pts), rads)
    tail = (co[:, 1] > rump_y + 0.02) & (dist < rad_at + 0.15) & (sp > -0.1) & (co[:, 2] > 3.6)
    co = G.bend_chain(co, line, new, tail, 0.45)
    log("tail: %.2f long, its end at y %.2f z %.2f" % (seg.sum(), new[-1][1], new[-1][2]))

    # --- the origin between the hooves
    hooves = G.hoof_centres(co)
    mid = np.mean(list(hooves.values()), 0)
    off = np.array([0.0, mid[1], 0.0])
    co -= off
    base[:, 0] -= bx
    base -= off
    G.set_coords(me, co)
    for p in me.polygons:
        p.use_smooth = True
    np.save(os.path.join(WORK, "tripo_co.npy"), base)
    at = me.attributes.new("mane", "FLOAT", "POINT")
    at.data.foreach_set("value", mane.astype(np.float32))
    save_json("shape.json", {"off": off, "hooves": {k_: h_ - off for k_, h_ in hooves.items()},
                             "tail": new - off, "size": co.max(0) - co.min(0), "min": co.min(0), "max": co.max(0)})
    bpy.ops.wm.save_as_mainfile(filepath=blend("shape"))
    log("shape done in %.0f s, off %s, size (T) %s" % (time.time() - t0, np.round(off, 3), np.round(co.max(0) - co.min(0), 2)))


def mend_maps(low):
    """The slivers whose rays found nothing (left black by the bake) take their neighbours' colour, a flat bump and a coat's
    roughness: each such face's texels, two texels round it."""
    me = low.data
    paths = {k: os.path.join(G.TEXDIR, "RM_Giraffe_%s.png" % k) for k in ("Albedo", "Normal", "Roughness")}
    img = {k: G.read_png(v) for k, v in paths.items()}
    uv = G.loop_uvs(me)
    f = np.array([list(p.loop_indices) for p in me.polygons])
    h, w = img["Albedo"].shape[:2]

    def at(q):
        return img["Albedo"][np.clip((q[:, 1] * h).astype(int), 0, h - 1), np.clip((q[:, 0] * w).astype(int), 0, w - 1), :3]
    inner = [(uv[f] * np.array(b)[None, :, None]).sum(1) for b in ((1 / 3, 1 / 3, 1 / 3), (.6, .2, .2), (.2, .6, .2), (.2, .2, .6))]
    cs = np.array([at(q) for q in inner])
    bad = (cs.max(2) < 0.03).any(0)
    fcol = np.where((cs.max(2) >= 0.03)[..., None], cs, np.nan)
    with np.errstate(all="ignore"):
        import warnings
        warnings.simplefilter("ignore")
        fcol = np.nanmean(fcol, 0)
    vf = {}
    for i, p in enumerate(me.polygons):
        for v in p.vertices:
            vf.setdefault(v, []).append(i)
    for i in np.where(bad)[0]:
        ring, good = {int(i)}, []
        for _ in range(4):
            ring = {j for r in ring for v in me.polygons[r].vertices for j in vf[v]}
            good = [j for j in ring if not bad[j]]
            if good:
                break
        c = np.nanmean(fcol[good], 0)
        for k, val in (("Albedo", c), ("Normal", np.array([0.5, 0.5, 1.0])), ("Roughness", None)):
            im = img[k]
            H, W_ = im.shape[:2]
            t = uv[f[i]] * [W_, H]
            lo, hi_ = np.floor(t.min(0) - 2).astype(int), np.ceil(t.max(0) + 2).astype(int)
            ys, xs = np.mgrid[max(lo[1], 0):min(hi_[1], H), max(lo[0], 0):min(hi_[0], W_)]
            sub = im[ys, xs, :3]
            dark = sub.max(2) < 0.03
            ok = ~dark
            v = val if val is not None else (sub[ok].mean(0) if ok.any() else np.array([0.6] * 3))
            sub[dark] = v
            im[ys, xs, :3] = sub
    for k, v in paths.items():
        G.write_png(img[k], v)
    log("mended %d faces the bake left black" % int(bad.sum()))


# ------------------------------------------------------------------ low

def better_uvs(low, small=60, head=1.45):
    """The smart projection cut the lumpy coat into thousands of crumbs and used 17 % of the map. Here: the faces sorted by which
    of six ways their smoothed-over shape looks, crumbs given to the neighbour they share the longest border with, each piece
    unwrapped, the head's pieces larger (it is seen from a step away), packed."""
    import bmesh
    me = low.data
    F = np.array([list(q.vertices) for q in me.polygons])
    co = np.empty(len(me.vertices) * 3)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    E = np.array([list(e.vertices) for e in me.edges])
    soft = co.copy()
    deg = np.bincount(E.ravel(), minlength=len(co))[:, None]
    for _ in range(25):
        add = np.zeros_like(soft)
        np.add.at(add, E[:, 0], soft[E[:, 1]])
        np.add.at(add, E[:, 1], soft[E[:, 0]])
        soft = 0.4 * soft + 0.6 * add / np.maximum(deg, 1)
    n = np.cross(soft[F[:, 1]] - soft[F[:, 0]], soft[F[:, 2]] - soft[F[:, 0]])
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    area = np.linalg.norm(np.cross(co[F[:, 1]] - co[F[:, 0]], co[F[:, 2]] - co[F[:, 0]]), axis=1) / 2
    ways = np.array([(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)], float)
    score = n @ ways.T
    by = {}
    for i, f in enumerate(F):
        for a, b in ((0, 1), (1, 2), (2, 0)):
            by.setdefault((min(f[a], f[b]), max(f[a], f[b])), []).append(i)
    pairs = np.array([v for v in by.values() if len(v) == 2])
    length = np.array([np.linalg.norm(co[k[0]] - co[k[1]]) for k, v in by.items() if len(v) == 2])
    label = score.argmax(1)
    for _ in range(30):                                                       # the neighbours' vote
        vote = score * 1.2
        np.add.at(vote, (pairs[:, 0], label[pairs[:, 1]]), 0.45)
        np.add.at(vote, (pairs[:, 1], label[pairs[:, 0]]), 0.45)
        vote[score < 0.05] -= 5
        label = vote.argmax(1)

    def pieces(same):
        root = np.arange(len(F))

        def find(i):
            while root[i] != i:
                root[i] = root[root[i]]
                i = root[i]
            return i
        for (a, b), k in zip(pairs, same):
            if k:
                a, b = find(a), find(b)
                if a != b:
                    root[a] = b
        return np.array([find(i) for i in range(len(F))])
    if "uv_cut" in me.attributes:                                            # regions to be cut apart (rm_giraffe_clean.py)
        cut = np.empty(len(F), np.int32)
        me.attributes["uv_cut"].data.foreach_get("value", cut)
        label = label + 6 * cut
    chart = pieces(label[pairs[:, 0]] == label[pairs[:, 1]])
    first = len(set(chart))
    for limit in (8, 20, small):
        for _ in range(12):
            ids, count = np.unique(chart, return_counts=True)
            size = dict(zip(ids, count))
            border = {}
            for (a, b), l_ in zip(pairs, length):
                ca, cb = chart[a], chart[b]
                if ca != cb:
                    border.setdefault(ca, {}).setdefault(cb, 0.0)
                    border[ca][cb] += l_
                    border.setdefault(cb, {}).setdefault(ca, 0.0)
                    border[cb][ca] += l_
            mean = {c: n[chart == c].mean(0) for c in ids}
            to, moved = {}, 0
            for c in sorted(ids, key=lambda c: size[c]):
                if size[c] >= limit or c not in border or c in to.values():
                    continue
                best = max(border[c], key=lambda o: border[c][o] * (1.0 + float(mean[c] @ mean[o])))
                if best in to:
                    continue
                to[c] = best
                moved += 1
            if not moved:
                break
            chart = np.array([to.get(c, c) for c in chart])
    if "uv_piece" in me.attributes:                                           # parts to be laid out whole (rm_giraffe_clean.py's eyes)
        whole = np.empty(len(F), np.int32)
        me.attributes["uv_piece"].data.foreach_get("value", whole)
        chart = np.where(whole > 0, len(F) + whole, chart)
    edge_seam = {}
    for k, v in by.items():
        edge_seam[k] = len(v) != 2 or chart[v[0]] != chart[v[1]]
    for e in me.edges:
        a, b = e.vertices
        e.use_seam = bool(edge_seam.get((min(a, b), max(a, b)), False))
    bpy.context.view_layer.objects.active = low
    low.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.unwrap(method="ANGLE_BASED", fill_holes=True, margin=0.001)
    bpy.ops.object.mode_set(mode="OBJECT")
    G.fix_uv_overlaps(low)
    # every island at one scale, the head's larger, packed
    uvl = me.uv_layers.active
    uv = np.empty(len(me.loops) * 2)
    uvl.data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    L = np.array([list(q.loop_indices) for q in me.polygons])
    joined = []
    for v in by.values():
        if len(v) == 2:
            i, j = v
            same = {}
            for l_, vv in list(zip(L[i], F[i])) + list(zip(L[j], F[j])):
                same.setdefault(vv, []).append(uv[l_])
            both = [q for q in same.values() if len(q) == 2]
            joined.append(all(np.abs(q[0] - q[1]).max() < 1e-6 for q in both))
    isl = pieces(np.array(joined))
    A2 = np.abs((uv[L[:, 1]] - uv[L[:, 0]])[:, 0] * (uv[L[:, 2]] - uv[L[:, 0]])[:, 1] - (uv[L[:, 1]] - uv[L[:, 0]])[:, 1] * (uv[L[:, 2]] - uv[L[:, 0]])[:, 0]) / 2
    mid = co[F].mean(1)
    near = (mid[:, 2] > 8.2) & (mid[:, 1] < -1.95)
    more = np.ones(len(F), np.float32)
    if "uv_scale" in me.attributes:
        me.attributes["uv_scale"].data.foreach_get("value", more)
    for c in np.unique(isl):
        m = isl == c
        k = math.sqrt(area[m].sum() / max(A2[m].sum(), 1e-12)) * 0.05 * (head if near[m].mean() > 0.5 else 1.0) * float(more[m].mean())
        l_ = L[m].ravel()
        uv[l_] = (uv[l_] - uv[l_].mean(0)) * k
    uvl.data.foreach_set("uv", uv.ravel())
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.context.scene.tool_settings.use_uv_select_sync = True
    bpy.ops.uv.pack_islands(rotate=True, scale=True, margin_method="FRACTION", margin=0.0016, shape_method="CONCAVE")
    bpy.ops.object.mode_set(mode="OBJECT")
    flat = np.empty(len(me.loops) * 2)
    me.uv_layers.active.data.foreach_get("uv", flat)
    q = flat.reshape(-1, 2)[L]
    used = np.abs((q[:, 1] - q[:, 0])[:, 0] * (q[:, 2] - q[:, 0])[:, 1] - (q[:, 1] - q[:, 0])[:, 1] * (q[:, 2] - q[:, 0])[:, 0]).sum() / 2
    log("  uvs: %d pieces (%d before the crumbs went), %d islands, the triangles cover %.0f %% of the map, from %s to %s" % (
        len(set(chart)), first, len(np.unique(isl)), 100 * used, np.round(q.min((0, 1)), 3), np.round(q.max((0, 1)), 3)))


def stage_uvs():
    """The unwrap alone, to look at its numbers."""
    bpy.ops.wm.open_mainfile(filepath=blend("low"))
    better_uvs(next(o for o in bpy.context.scene.objects if o.type == "MESH"))


def warm_coat():
    """The painting's few purplish smears (blue over green, on a brown spot by the withers and elsewhere) back to the coat's
    own hue: as light as they were, the red, green and blue in the ratio of the paint round them."""
    path = os.path.join(WORK, "textures", "RM_Giraffe_Albedo.png")
    img = bpy.data.images.load(path)
    w, h = img.size
    a = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
    c = a[..., :3]
    lum = c @ np.array([0.3, 0.59, 0.11], np.float32)
    cold = np.clip((c[..., 2] / np.maximum(c[..., 1], 1e-4) - 0.72) / 0.2, 0, 1) * (lum > 0.06) * (lum < 0.62)
    warm = np.stack([lum * 1.75, lum * 0.78, lum * 0.22], -1)
    sat = c.max(-1) - c.min(-1)
    cold *= np.clip((c[..., 0] - c[..., 1]) / 0.03, 0, 1) * (sat > 0.03)
    a[..., :3] = c + (np.clip(warm, 0, 1) - c) * cold[..., None]
    img.pixels[:] = a.ravel()
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    log("  coat: %d pixels warmed (%.2f %%)" % ((cold > 0.05).sum(), 100.0 * (cold > 0.05).mean()))


def stage_warm():
    warm_coat()


def fill_gaps(low):
    """The three maps' empty places between the uv islands filled from the islands round them (pull - push), so the far mips
    do not mix black into the coat."""
    names = ("Albedo", "Normal", "Roughness")
    bm_uv = low.data.uv_layers.active.data
    n = len(low.data.loops)
    uv = np.empty(n * 2)
    bm_uv.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    faces = [np.array(q.loop_indices) for q in low.data.polygons]
    tri = np.array([(f[0], f[i], f[i + 1]) for f in faces for i in range(1, len(f) - 1)])
    for kind in names:
        path = os.path.join(WORK, "textures", "RM_Giraffe_%s.png" % kind)
        img = bpy.data.images.load(path)
        if kind != "Albedo":
            img.colorspace_settings.name = "Non-Color"
        w, h = img.size
        a = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
        full = np.zeros((h, w), bool)                       # texels on (or a texel beside) a triangle
        P2 = uv[tri] * (w, h)
        lo = np.floor(P2.min(1) - 1).astype(int)
        hi = np.ceil(P2.max(1) + 1).astype(int)
        for t in range(len(P2)):
            x0, y0 = np.maximum(lo[t], 0)
            x1, y1 = min(hi[t][0], w), min(hi[t][1], h)
            if x1 <= x0 or y1 <= y0:
                continue
            X, Y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
            inside = np.ones(X.shape, bool)
            A = P2[t]
            area = (A[1][0] - A[0][0]) * (A[2][1] - A[0][1]) - (A[1][1] - A[0][1]) * (A[2][0] - A[0][0])
            sg = 1.0 if area >= 0 else -1.0
            for i in range(3):
                e, q = A[(i + 1) % 3] - A[i], A[i]
                ln = max(math.hypot(*e), 1e-6)
                inside &= sg * (e[0] * (Y - q[1]) - e[1] * (X - q[0])) / ln > -0.75
            full[y0:y1, x0:x1] |= inside
        levels = [(np.where(full[..., None], a[..., :3], 0), full.astype(np.float32))]
        while levels[-1][1].shape[0] > 1:
            c, m = levels[-1]
            m2 = m.reshape(m.shape[0] // 2, 2, m.shape[1] // 2, 2).sum((1, 3))
            c2 = (c * m[..., None]).reshape(c.shape[0] // 2, 2, c.shape[1] // 2, 2, 3).sum((1, 3)) / np.maximum(m2, 1e-6)[..., None]
            levels.append((c2, np.minimum(m2, 1)))
        c, m = levels[-1]
        for c1, m1 in reversed(levels[:-1]):
            up = c.repeat(2, 0).repeat(2, 1)
            c = np.where((m1 > 0)[..., None], c1, up)
        a[..., :3] = c
        a[..., 3] = 1
        img.pixels[:] = a.ravel()
        img.filepath_raw = path
        img.file_format = "PNG"
        img.save()
        log("  %s: %.1f %% of it empty, filled" % (kind, 100.0 * (1 - full.mean())))


def stage_fill():
    bpy.ops.wm.open_mainfile(filepath=blend("low"))
    fill_gaps(next(o for o in bpy.context.scene.objects if o.type == "MESH"))


def stage_low():
    """The game's mesh: 30,000 triangles, uvs of its own, the Tripo painting (colour, roughness, bumps) baked onto them."""
    t0 = time.time()
    bpy.ops.wm.open_mainfile(filepath=blend("shape"))
    hi = bpy.data.objects["giraffe hi"]
    low, before = G.make_low(hi)
    better_uvs(low)
    G.TEXDIR = os.path.join(WORK, "textures")
    os.makedirs(G.TEXDIR, exist_ok=True)

    def tripo_coat(ob, _):
        mat, n = G.wire(ob, "tripo", G.load_maps())
        return mat, dict(bsdf=n["bsdf"], out=n["out"]), {k: n["tex"][k].outputs[0] for k in ("basecolor", "roughness")}
    G.coat_material = tripo_coat
    G.bake_maps(hi, low, None)
    mend_maps(low)
    warm_coat()
    fill_gaps(low)
    imgs = {}
    for key, kind in (("basecolor", "Albedo"), ("normal", "Normal"), ("roughness", "Roughness")):
        imgs[key] = bpy.data.images.load(os.path.join(G.TEXDIR, "RM_Giraffe_%s.png" % kind))
        imgs[key].colorspace_settings.name = "sRGB" if key == "basecolor" else "Non-Color"
        imgs[key].pack()
    G.wire(low, "RM_Giraffe", imgs)
    m = hi.data
    bpy.data.objects.remove(hi)
    bpy.data.meshes.remove(m)
    save_json("low.json", {"tris_before": before, "tris_after": G.tris(low.data), "verts": len(low.data.vertices)})
    bpy.ops.wm.save_as_mainfile(filepath=blend("low"))
    log("low done in %.0f s" % (time.time() - t0))


# ------------------------------------------------------------------ rig

NECK = ["neck_%02d" % (i + 1) for i in range(NECKS)]
TAIL = ["tail_%02d" % (i + 1) for i in range(5)]
# (y, z) in T: the neck's joints up its middle, the last (the poll) and the head's near its back, so the skull's back does
# not fold when the head opens forward; the head's end is the lips
NECK_J = [(-0.80, 5.50), (-1.15, 6.02), (-1.42, 6.55), (-1.60, 7.07), (-1.74, 7.55), (-1.85, 8.02), (-1.93, 8.47), (-1.98, 8.88)]
HEAD_J, LIPS = (-2.08, 9.22), (-3.86, 8.45)
SPINE_J = [(1.15, 5.15), (0.55, 5.15), (0.05, 5.20), (-0.35, 5.30)]          # hips' end = spine_01 .. 03
HEAD_CUT = ((-2.44, 8.30), (-1.72, 9.50))                                     # the throat, the nape: the head is in front of it
JAW_LINE = ((-3.95, 8.36), (-3.45, 8.44), (-2.95, 8.56))                      # the lips' line, the front to the corner and back
WIDE = 1.16                                                                   # the neck (and its mane) broader, across only


def bspline(s, joints):
    """Smooth weights over a chain (a bone's share full at its middle, C1: quadratic B-splines on the bones' middles):
    (n, bones). A bend made with them is one curve, no corner at a joint."""
    joints = np.asarray(joints, float)
    mid = 0.5 * (joints[:-1] + joints[1:])
    n = len(mid)
    u = np.interp(s, mid, np.arange(n))
    W = np.zeros((len(s), n))
    k = np.rint(u).astype(int)
    f = u - k
    for off, w in ((-1, 0.5 * (0.5 - f) ** 2), (0, 0.75 - f ** 2), (1, 0.5 * (0.5 + f) ** 2)):
        j = np.clip(k + off, 0, n - 1)
        np.add.at(W, (np.arange(len(s)), j), w)
    return W


def line_s(pts):
    pts = np.asarray(pts, float)
    return np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))])


def rig_specs(J, ears, tail_line):
    from mathutils import Vector
    V = lambda x, y, z: Vector((x, y, z))
    X, Z = V(1, 0, 0), V(0, 0, 1)
    yz = lambda p: V(0, p[0], p[1])
    out = [("root", None, V(0, 0, 0), V(0, -1.0, 0), True, X),
           ("hips", "root", yz(SPINE_J[0]), yz((1.6, 5.3)), True, X)]
    parent = "hips"
    sp = [yz(p) for p in SPINE_J] + [yz(NECK_J[0])]
    for i, (a, b) in enumerate(((0, 1), (1, 2), (2, 4))):
        out.append(("spine_%02d" % (i + 1), parent, sp[a], sp[b], True, X))
        parent = "spine_%02d" % (i + 1)
    js = [yz(p) for p in NECK_J] + [yz(HEAD_J)]
    for i in range(NECKS):
        out.append((NECK[i], parent, js[i], js[i + 1], True, X))
        parent = NECK[i]
    out += [("head", parent, js[-1], yz(LIPS), True, X),
            ("jaw", "head", V(0, -2.75, 8.62), V(0, -3.70, 8.30), True, X)]
    for s_ in ("l", "r"):
        out.append(("ear_" + s_, "head", Vector(ears[s_][0]), Vector(ears[s_][1]), True, -Z))
    tl, _ = G.chain_points(tail_line, 5, first=0.15, shrink=0.94)
    parent = "hips"
    for i in range(5):
        out.append((TAIL[i], parent, Vector(tl[i]), Vector(tl[i + 1]), True, X))
        parent = TAIL[i]
    for side, sgn in (("l", 1.0), ("r", -1.0)):
        f, h = J["front_" + side], J["hind_" + side]
        x, y = f["top"][0], f["top"][1]
        sh, el = V(x - 0.15 * sgn, y - 0.42, 4.75), V(x, y + 0.12, 4.0)
        kn, fe, toe = Vector(f["knee"]), Vector(f["fet"]), Vector(f["toe"])
        out += [("shoulder_" + side, "spine_03", V(0.35 * sgn, y + 0.25, 5.75), sh, True, X),
                ("upperarm_" + side, "shoulder_" + side, sh, el, True, X),
                ("forearm_" + side, "upperarm_" + side, el, kn, True, X),
                ("hand_" + side, "forearm_" + side, kn, fe, True, X),
                ("finger_" + side, "hand_" + side, fe, toe, True, X)]
        x, y = h["top"][0], h["top"][1]
        hp, st = V(0.75 * x, y - 0.25, 4.95), V(x, y - 0.45, 3.85)
        hk_, fe, toe = Vector(h["knee"]) + V(0, 0.05, 0), Vector(h["fet"]), Vector(h["toe"])
        out += [("thigh_" + side, "hips", hp, st, True, X),
                ("shin_" + side, "thigh_" + side, st, hk_, True, X),
                ("foot_" + side, "shin_" + side, hk_, fe, True, X),
                ("toe_" + side, "foot_" + side, fe, toe, True, X)]
    return out


def make_bones(specs):
    arm = bpy.data.armatures.new("Giraffe rig")
    rig = bpy.data.objects.new("Armature", arm)
    bpy.context.scene.collection.objects.link(rig)
    G.activate(rig)
    bpy.ops.object.mode_set(mode="EDIT")
    for name, parent, h, t, deform, ref in specs:
        eb = arm.edit_bones.new(name)
        eb.head, eb.tail = h, t
        y = (t - h).normalized()
        x = (ref - y * ref.dot(y)).normalized()
        eb.align_roll(x.cross(y))
        eb.use_deform = deform
        if parent:
            eb.parent = arm.edit_bones[parent]
            eb.use_connect = False
    bpy.ops.object.mode_set(mode="OBJECT")
    return rig


def neck_origin():
    return NA - np.array(load_json("shape.json")["off"])


def widen(co):
    """The neck broader across (its depth and its mane's height kept): in over the shoulders, out under the head."""
    o = neck_origin()
    t = (co - o) @ NU
    k = smoothstep(t, 0.2, 1.3) * (1.0 - smoothstep(t, 2.5, 3.1)) * (co[:, 1] > -2.75) * (co[:, 1] < 0.3)
    co = co.copy()
    co[:, 0] *= 1.0 + (WIDE - 1.0) * k
    return co


def head_share(co):
    a, b = np.array(HEAD_CUT[0]), np.array(HEAD_CUT[1])
    d = (b - a) / np.linalg.norm(b - a)
    n = np.array([-d[1], d[0]])                       # to the front and up
    p = co[:, 1:3] - a
    side, up = p @ n, p @ d
    w = 0.10 + 0.32 * smoothstep(up, 0.2, 1.3)        # the throat's short, the nape's long (it closes, it needs the room)
    off = 0.22 * smoothstep(up, 0.4, 1.4)
    return smoothstep(side - off, -w, w) * (co[:, 1] < -1.0) * (co[:, 2] > 7.8)


def stage_rig():
    t0 = time.time()
    bpy.ops.wm.open_mainfile(filepath=blend("low"))
    low = bpy.data.objects[G.NAME]
    me = low.data
    sj = load_json("shape.json")
    co = widen(G.coords(me))
    G.set_coords(me, co)
    ed = G.edges(me)
    J = G.leg_joints(co, sj["hooves"], 0.0)
    for k_, v_ in J.items():
        log("  %s: knee %s, fetlock %s, top %s" % (k_, np.round(v_["knee"], 2).tolist(), np.round(v_["fet"], 2).tolist(),
                                                   np.round(v_["top"], 2).tolist()))
    hk = head_share(co)
    # the ears: what lies nearer the tip over the skin than the root
    ears, ear_k = {}, {}
    for s_, sgn in (("l", 1.0), ("r", -1.0)):
        m = (co[:, 0] * sgn > 0.50) & (co[:, 2] > 8.9) & (co[:, 2] < 9.75) & (co[:, 1] < -1.6) & (co[:, 1] > -2.75)
        d = co[m, 0] * sgn
        root, tip = co[m][d <= np.percentile(d, 8)].mean(0), co[m][d >= np.percentile(d, 96)].mean(0)
        ears[s_] = (root, tip)
        g = G.geodesic(co, ed, [int(np.argmin(np.linalg.norm(co - tip, axis=1)))])
        Lr = g[int(np.argmin(np.linalg.norm(co - root, axis=1)))]
        ear_k[s_] = 1.0 - smoothstep(g, Lr - 0.12, Lr + 0.05)
    ly, lz = zip(*JAW_LINE)
    lips = np.interp(co[:, 1], ly, lz)
    jaw = ((1.0 - smoothstep(co[:, 2] - lips, -0.04, 0.03)) * (1.0 - smoothstep(co[:, 1], -3.15, -2.80))
           * (np.abs(co[:, 0]) < 0.6) * (co[:, 2] > 7.9))
    specs = rig_specs(J, ears, np.array(sj["tail"]))
    rig = make_bones(specs)
    names = [s_[0] for s_ in specs if s_[0] != "root"]
    col = {n_: i for i, n_ in enumerate(names)}
    # bone heat for the legs and the shoulders; everything along the back is given its share by hand below
    rig.data.bones["root"].use_deform = False
    G.activate(rig, low)
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    rig.data.bones["root"].use_deform = True
    W = G.read_weights(low, names)
    legs = [i for n_, i in col.items() if n_[-2:] in ("_l", "_r") and not n_.startswith("ear")]
    fore = [i for i in legs if names[i].split("_")[0] in ("shoulder", "upperarm", "forearm", "hand", "finger")]
    LW = np.zeros_like(W)
    LW[:, legs] = W[:, legs]
    LW *= (1.0 - smoothstep(co[:, 2], 4.7, 5.75))[:, None]             # the legs end at the shoulders and the haunches
    LW[:, fore] *= (1.0 - smoothstep(-co[:, 1], 1.75, 2.1))[:, None]   # and the chest's front is the body's
    leg = np.clip(LW.sum(1), 0, 1)
    # the back's line: hips, spine, neck: one smooth run of shares along it
    chain = ["hips", "spine_01", "spine_02", "spine_03"] + NECK
    pts = [(1.75, 5.3)] + list(SPINE_J[:3]) + list(NECK_J) + [HEAD_J]
    P = np.array([(0.0, p[0], p[1]) for p in pts])
    q = co.copy()
    q[:, 0] = 0.0
    s, d = G.project_polyline(q, P)
    js = line_s(P)
    # where the neck leaves the body: what hangs below / before the chest stays the body's
    chest = smoothstep(-(co[:, 2] - (5.35 + 0.28 * (co[:, 1] + 2.2))), -0.35, 0.35) * smoothstep(-co[:, 1], 0.2, 0.8)
    s = np.where(co[:, 1] < -0.2, s * (1 - chest) + np.minimum(s, js[3] + 0.3) * chest, s)
    s = G.smooth_field(s, ed, 40)
    B = bspline(s, js)
    T = np.zeros_like(W)
    for k_, n_ in enumerate(chain):
        T[:, col[n_]] += B[:, k_]
    # the tail out of the hips
    tl = np.array([np.array(next(x for x in specs if x[0] == n_)[2]) for n_ in TAIL]
                  + [np.array(next(x for x in specs if x[0] == TAIL[-1])[3])])
    st, dt = G.project_polyline(co, tl)
    tm = (dt < 0.55) & (co[:, 1] > 1.45) & (co[:, 2] > 0.9) & (np.abs(co[:, 0]) < 0.5)
    far = G.geodesic(co, ed, [int(np.argmin(co[:, 2] + 100 * (~tm)))])   # over the skin from the tuft's end: not the thighs beside it
    tk = tm * smoothstep(st, -0.05, 0.45)
    Lt = far[int(np.argmin(np.linalg.norm(co - tl[0], axis=1)))]
    tk = tk * (1.0 - smoothstep(np.minimum(far, 1e3), Lt - 0.05, Lt + 0.35))
    tw = bspline(st, line_s(tl))
    T *= (1.0 - tk)[:, None]
    for k_, n_ in enumerate(TAIL):
        T[:, col[n_]] += tk * tw[:, k_]
    leg = leg * (1.0 - tk)
    LW = LW / np.maximum(LW.sum(1, keepdims=True), 1e-9)
    W = (1.0 - leg)[:, None] * T + leg[:, None] * LW
    W = G.smooth_field(W, ed, 6)
    # the head, its ears and jaw: stiff
    one = np.zeros(len(names))
    one[col["head"]] = 1.0
    hk = G.smooth_field(hk, ed, 4)
    W = (1.0 - hk)[:, None] * W + hk[:, None] * one[None]
    for s_ in ("l", "r"):
        W *= (1.0 - ear_k[s_])[:, None]
        W[:, col["ear_" + s_]] += ear_k[s_]
    W *= (1.0 - jaw)[:, None]
    W[:, col["jaw"]] += jaw
    W = G.limit_normalize(W, 4)
    G.write_weights(low, names, W)
    share = {n_: int((W[:, i] > 0.05).sum()) for i, n_ in enumerate(names)}
    log("  vertices each bone moves:", share)
    np.save(os.path.join(WORK, "W.npy"), W)
    np.save(os.path.join(WORK, "rest_co.npy"), co)
    bones = {s_[0]: {"parent": s_[1], "head": np.array(s_[2]), "tail": np.array(s_[3]),
                     "m": np.array(rig.data.bones[s_[0]].matrix_local)} for s_ in specs}
    save_json("rig.json", {"names": names, "order": [s_[0] for s_ in specs], "bones": bones, "legs": J,
                           "ears": {k_: [a, b] for k_, (a, b) in ears.items()}})
    rig.data.pose_position = "REST"
    bpy.ops.wm.save_as_mainfile(filepath=blend("rig"))
    log("rig done in %.0f s: %d bones, ears %s" % (time.time() - t0, len(specs), {k_: np.round(v_, 2).tolist() for k_, v_ in ears.items()}))


# ------------------------------------------------------------------ pose (the same sums as the game's: RoyalMenagerieTimes.Giraffes.cs)

def rest_angles():
    j = [np.array(p) for p in NECK_J] + [np.array(HEAD_J)]
    return [math.degrees(math.atan2(j[i + 1][1] - j[i][1], -(j[i + 1][0] - j[i][0]))) for i in range(NECKS)]


def rx(deg):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return np.array([[1, 0, 0], [0, c, -s], [0, s, c]])


# elevations of the neck's bones (degrees over level), the poll's (neck_08's) and the head's turns from their rest (+ nose down)
DOWN = dict(neck=[34, 30, 24, 15, 5, -6, -15, 34], head=6.0)


def world_pose(rig, pose):
    """bone -> (R, t): v' = R v + t, armature space."""
    B = rig["bones"]
    ra = rest_angles()
    R, H = {}, {}
    for n in rig["order"]:
        b = B[n]
        par = b["parent"]
        h = np.array(b["head"])
        if par is None:
            R[n], H[n] = np.eye(3), h
            continue
        local = pose.get(n)
        if n in NECK and "neck" in pose:
            i = NECK.index(n)
            r = rx(ra[i] - pose["neck"][i]) if i < NECKS - 1 else rx(pose["neck"][i])
        elif n == "head" and "neck" in pose:
            r = rx(pose["head"])
        else:
            r = R[par] @ (rx(local) if local is not None else np.eye(3))
        R[n] = r
        H[n] = R[par] @ (h - np.array(B[par]["head"])) + H[par]
    return {n: (R[n], H[n] - R[n] @ np.array(B[n]["head"])) for n in rig["order"]}


def held_pose(rig):
    """The lowered giraffe as the game's own sums hold it (bench: held.json, GirHeld), or, before there are any, DOWN."""
    p = os.path.join(WORK, "held.json")
    return game_pose(rig, load_json("held.json")) if os.path.exists(p) else world_pose(rig, DOWN)


def game_pose(rig, d):
    """The game's pose (bone -> x, y, z, w, at x, y, z in the giraffe's own frame there) in Blender's: (R, t) a bone."""
    C = np.array([[-1.0, 0, 0], [0, 0, 1.0], [0, -1.0, 0]])         # Blender -> the game's frame
    out = {"root": (np.eye(3), np.zeros(3))}
    for n, v in d.items():
        x, y, z, w = v[:4]
        q = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                      [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                      [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
        r = C.T @ q @ C
        out[n] = (r, C.T @ np.array(v[4:7]) - r @ np.array(rig["bones"][n]["head"]))
    return out


def skin(rig, W, co, pose):
    return skin_by(rig, W, co, world_pose(rig, pose))


def skin_by(rig, W, co, M):
    out = np.zeros_like(co)
    for i, n in enumerate(rig["names"]):
        w = W[:, i]
        m = w > 0
        if m.any():
            r, t = M[n]
            out[m] += w[m, None] * (co[m] @ r.T + t)
    return out


def posed_low():
    bpy.ops.wm.open_mainfile(filepath=blend("rig"))
    low = bpy.data.objects[G.NAME]
    for m in list(low.modifiers):
        low.modifiers.remove(m)
    low.parent = None
    return low, load_json("rig.json"), np.load(os.path.join(WORK, "W.npy")), np.load(os.path.join(WORK, "rest_co.npy"))


def stage_pose():
    """The lowered neck: from the side, down the neck, from the beach, from outside."""
    low, rig, W, co = posed_low()
    pose = dict(DOWN)
    if os.environ.get("RMG_NECK"):
        a = [float(x) for x in os.environ["RMG_NECK"].split(",")]
        pose = dict(neck=a[:NECKS], head=a[NECKS])
    c2 = skin(rig, W, co, pose)
    G.set_coords(low.data, c2)
    nose = c2[c2[:, 1].argmin()]
    log("lowered: the nose's front y %.2f z %.2f; rear %.2f; highest %.2f" % (nose[1], nose[2], c2[:, 1].max(), c2[:, 2].max()))
    sc, cam = G.still_setup(800, 570, 50)
    out = os.environ.get("RMG_TAG", "down")
    want = os.environ.get("RMG_VIEWS", "side,back,front,q").split(",")
    for name, tgt, yaw, pitch, dist, ortho in (("side", (0, -2.2, 5.2), 90, 0, 30, 9.5), ("back", (0, -3.2, 6.0), 180, 28, 7.5, 0),
                                               ("front", (0, -4.2, 5.9), 25, 12, 7.0, 0), ("q", (0, -2.5, 5.6), 60, 35, 12, 0),
                                               ("nape", (0, -4.2, 6.2), 120, 30, 4.5, 0), ("under", (0, -3.2, 5.6), 60, -15, 8, 0)):
        if name not in want:
            continue
        cam.data.type = "ORTHO" if ortho else "PERSP"
        cam.data.ortho_scale = ortho or 1
        G.aim(cam, tgt, yaw, pitch, dist)
        G.render_to(os.path.join(WORK, "pose_%s_%s.png" % (out, name)))


# ------------------------------------------------------------------ table (the bones and the solid parts, for the game)

GAME = os.path.normpath(os.path.join(HERE, "..", "..", "..", "..", "..", "Assets", "Scripts", "PawnRush"))
BACK_END = -0.30              # the back (a floor that stays) ends here, the neck's movers begin (y, lowered, T)
FLAT, SHOULDER, DROP = 0.34, 0.64, 0.20        # the neck's walked top: half its flat breadth, half the whole, the fall to its edge
CLIMB = 24.0                  # degrees: the walked line climbs no steeper before the skull (pawns stopped at 27, and at the skull's back, 12-25)


def unity(v):
    """T, Blender -> the giraffe's own frame in the game: (right, up, forward) = (-x, z, -y)."""
    v = np.asarray(v, float)
    return np.stack([-v[..., 0], v[..., 2], -v[..., 1]], -1)


def support(points, n=60):
    """The points farthest out in n even directions: a light convex hull that stays within a cm or two of the whole one."""
    i = np.arange(n) + 0.5
    ph, th = np.arccos(1 - 2 * i / n), np.pi * (1 + 5 ** 0.5) * i
    D = np.stack([np.cos(th) * np.sin(ph), np.sin(th) * np.sin(ph), np.cos(ph)], 1)
    pick = np.unique(np.argmax(points @ D.T, 0))
    return points[pick]


def hull(points):
    """(vertices, triangles) of the convex hull, wound outward (Blender's right-handed way)."""
    import bmesh
    bm = bmesh.new()
    for p in points:
        bm.verts.new(p)
    r = bmesh.ops.convex_hull(bm, input=bm.verts)
    gone = [e for e in r["geom_interior"] + r["geom_unused"] if isinstance(e, bmesh.types.BMVert)]
    bmesh.ops.delete(bm, geom=list(set(gone)), context="VERTS")
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.verts.index_update()
    v = np.array([p.co[:] for p in bm.verts])
    t = np.array([[q.index for q in f.verts] for f in bm.faces])
    bm.free()
    return v, t


def walk_line(bvh, y0, y1, step=0.05):
    """The lowered skin's top along the middle: the mane's lumps bridged and trodden 4 cm in, the dip before the skull filled to CLIMB."""
    from mathutils import Vector
    ys = np.arange(y0, y1, -step)
    top = []
    for y in ys:
        z = []
        for x in (-0.2, -0.1, 0.0, 0.1, 0.2):
            h = bvh.ray_cast(Vector((x, y, 7.45 if y < -4.0 else 9.0)), Vector((0, 0, -1)))
            if h[0] is not None:
                z.append(h[0][2])
        top.append(np.median(z))
    top = np.array(top)
    k = int(round(0.35 / step))
    pad = np.pad(top, k, mode="edge")
    dil = np.array([pad[i:i + 2 * k + 1].max() for i in range(len(top))])
    pad = np.pad(dil, k, mode="edge")
    close = np.array([pad[i:i + 2 * k + 1].min() for i in range(len(top))])
    mane = smoothstep(-ys, 1.0, 1.5)
    w = top + (close - top) * 0.35 * mane - 0.045 * mane
    g = np.exp(-0.5 * (np.arange(-4, 5) / 2.0) ** 2)
    w = np.convolve(np.pad(w, 4, mode="edge"), g / g.sum(), mode="valid")
    # onto the skull: from its drawn top back down the nape no steeper than CLIMB, over the skull's own back edge
    crown = np.convolve(np.pad(top, 2, mode="edge"), np.ones(5) / 5.0, mode="valid") - 0.01
    crown = np.maximum(crown, np.maximum(np.append(crown[1:], crown[-1]), np.append(crown[2:], [crown[-1]] * 2)))      # a step early
    w = np.where(-ys > 4.42, np.maximum(w, crown), w)
    for i in range(len(ys) - 2, -1, -1):
        if -ys[i] < 3.4:
            break
        w[i] = max(w[i], w[i + 1] - math.tan(math.radians(CLIMB)) * step)
    return ys, w, top


def simplify(ys, zs, tol):
    """The fewest straight pieces within tol of the line."""
    keep = [0]

    def cut(a, b):
        t = (ys[a:b + 1] - ys[a]) / (ys[b] - ys[a])
        d = np.abs(zs[a:b + 1] - (zs[a] + t * (zs[b] - zs[a])))
        i = int(d.argmax())
        if d[i] > tol:
            cut(a, a + i)
            cut(a + i, b)
        else:
            keep.append(b)
    cut(0, len(ys) - 1)
    return keep


def stage_table():
    from mathutils.bvhtree import BVHTree
    low, rig, W, co = posed_low()
    faces = [tuple(p.vertices) for p in low.data.polygons]
    names = rig["names"]
    M = held_pose(rig)
    posed = skin_by(rig, W, co, M)
    bvh = BVHTree.FromPolygons([tuple(v) for v in posed], faces)
    parts = []                     # (name, bone or None (the back: it stays), points in the bone's REST place, floor?)

    def prism(name, bone, y0, z0, y1, z1, sec0, sec1, floor=True):
        P = []
        n = np.array([0.0, -(z1 - z0), (y1 - y0)])           # the piece's own up (its walked face's normal)
        n = n / np.linalg.norm(n)
        n = -n if n[2] < 0 else n
        for y, z, sec in ((y0, z0, sec0), (y1, z1, sec1)):
            for x, d in sec:
                for s in (-1, 1):
                    P.append(np.array([s * x, y, z]) + n * d)
        P = np.array(P)
        if bone is not None:
            r, t = M[bone]
            P = (P - t) @ r                                  # back to the bone's rest place
        parts.append((name, bone, hull(P), floor))

    ys, w, top = walk_line(bvh, 2.15, -4.80)
    # half the neck's drawn breadth, slice by slice
    half = np.array([max([abs(v) for v in posed[(np.abs(posed[:, 1] - y) < 0.06) & (posed[:, 2] > z - 1.0) & (posed[:, 2] < z + 0.2), 0]] or [0.4])
                     for y, z in zip(ys, w)])
    half = np.minimum(half, 1.3)
    cut = int(np.argmin(np.abs(ys - BACK_END)))
    line = [i for i in simplify(ys[:cut + 1], w[:cut + 1], 0.02)] + [cut + i for i in simplify(ys[cut:], w[cut:], 0.02)[1:]]
    # a neck piece no longer than 0.55 m: each rides one bone
    full = [line[0]]
    for i in line[1:]:
        a = full[-1]
        n = max(1, int(math.ceil((ys[a] - ys[i]) / 0.55))) if ys[i] < BACK_END - 1e-6 else 1
        full += [int(round(a + (i - a) * k_ / n)) for k_ in range(1, n + 1)]
    tri = np.array(faces)
    for a, b in zip(full[:-1], full[1:]):
        ym = 0.5 * (ys[a] + ys[b])

        def sec(i):
            if ys[i] >= BACK_END - 1e-6:
                e = min(0.82, half[i] * 0.80)
                f = min(0.40, half[i] * 0.45)
                return [(f, -0.03), (e, -0.27), (min(1.0, half[i]), -0.8), (0.6, -1.5)]
            k_ = float(smoothstep(-ys[i], -BACK_END, 1.2))
            f, e = 0.40 + (FLAT - 0.40) * k_, 0.82 + (min(SHOULDER, half[i] + 0.12) - 0.82) * k_
            d = 0.27 + (DROP - 0.27) * k_
            return [(f, -0.03 * (1 - k_)), (e, -d), (max(e - 0.06, 0.3), -0.75), (0.28, -1.05)]
        if ym > BACK_END:
            prism("back", None, ys[a], w[a], ys[b], w[b], sec(a), sec(b))
        else:
            near = (np.abs(posed[:, 1] - ym) < 0.15) & (np.abs(posed[:, 0]) < 0.3) & (posed[:, 2] > np.interp(-ym, -ys, w) - 0.35)
            bone = names[int(np.argmax(W[near].sum(0)))]
            prism("neck", bone, ys[a], w[a], ys[b], w[b], sec(a), sec(b))
    # the head: hulls of the drawn head itself, at rest
    col = {n: i for i, n in enumerate(names)}
    hd = (W[:, col["head"]] + W[:, col["jaw"]]) > 0.85
    y, z, x = co[:, 1], co[:, 2], co[:, 0]
    horn = hd & (z > 9.72) & (np.abs(y + 2.37) < 0.45) & (np.abs(x) > 0.24)
    solid = hd & ~horn & (z < 9.80)
    for nm, m in (("skull", solid & (y > -2.95) & (z > 8.5)), ("face", solid & (y < -2.80) & (y > -3.35)), ("muzzle", solid & (y < -3.20))):
        parts.append((nm, "head", hull(support(co[m], 72)), True))
    for s_ in (1.0, -1.0):
        h = horn & (x * s_ > 0)
        ball = h & (z > 9.88)
        c = 0.5 * (co[ball].max(0) + co[ball].min(0))
        ball = h & (np.linalg.norm(co - c, axis=1) < 0.26)
        stalk = h & (z < c[2] - 0.10)
        parts.append(("horn", "head", hull(support(co[ball], 40)), False))
        parts.append(("horn", "head", hull(support(co[stalk], 32)), False))
    # how far the head's solid parts are from the drawn head (rest: they are stiff together)
    hb = [BVHTree.FromPolygons([tuple(q) for q in v], [tuple(q) for q in t]) for n, b, (v, t), f in parts if b == "head"]
    from mathutils import Vector
    m = hd & ~((np.abs(x) > 0.62) & (z > 8.9))
    out, inn = [], []
    for i in np.where(m)[0]:
        best = None
        for hbv in hb:
            p, n, _, d = hbv.find_nearest(Vector(co[i]))
            sd = (Vector(co[i]) - p).dot(n)
            best = sd if best is None else min(best, sd)
        (out if best > 0 else inn).append(best)
    log("head: its drawn points lie outside its solid parts by at most %.3f m (95 %% under %.3f); inside by at most %.3f (half under %.3f)"
        % (max(out or [0]), np.percentile(out or [0], 95), -min(inn), -np.median(inn)))
    # the walked line against the skin
    log("walk line: %d pieces; the lowered skin's top off it by at most %.3f over it, %.3f under it" % (
        len(full) - 1, np.max(top - np.interp(-ys, -ys[full], w[full])), np.max(np.interp(-ys, -ys[full], w[full]) - top)))
    for a, b in zip(full[:-1], full[1:]):
        log("   y %.2f..%.2f z %.2f..%.2f  %.0f deg" % (ys[a], ys[b], w[a], w[b], math.degrees(math.atan2(w[b] - w[a], ys[a] - ys[b]))))
    write_table(rig, parts, ys[full], w[full], posed)
    save_json("parts.json", [{"name": n, "bone": b, "v": v, "t": t, "floor": f} for n, b, (v, t), f in parts])


def write_table(rig, parts, ly, lz, posed):
    B = rig["bones"]
    order = [n for n in rig["order"] if n != "root"]
    f3 = lambda v: "V3(%.4ff, %.4ff, %.4ff)" % tuple(v)
    L = []
    a = L.append
    a("using UnityEngine;")
    a("")
    a("namespace ChessFight.PawnRush")
    a("{")
    a("    // Written by rm_giraffe_model.py (stage table; ArtSource/PawnRush/RoyalMenagerieModels/animals/giraffe): do not edit. The giraffe")
    a("    // model's bones at rest and its solid parts, in its own frame - (right, up, forward) in metres, the origin on the ground")
    a("    // between its hooves (R1121, 12-25).")
    a("    public static partial class RoyalMenagerieTimes")
    a("    {")
    a("        static Vector3 V3(float x, float y, float z) => new Vector3(x, y, z);")
    a("")
    a("        public static readonly string[] GirBone = { %s };" % ", ".join('"%s"' % n for n in order))
    a("        public const int GirBones = %d;" % len(order))
    a("        public static readonly int[] GirParent = { %s };" % ", ".join(str(order.index(B[n]["parent"]) if B[n]["parent"] in order else -1) for n in order))
    a("        public static readonly Vector3[] GirRest =")
    a("        {")
    for n in order:
        a("            %s,   // %s" % (f3(unity(B[n]["head"])), n))
    a("        };")
    want = [("GirHips", "hips"), ("GirSpine", "spine_01"), ("GirNeck", "neck_01"), ("GirHead", "head"), ("GirJaw", "jaw"), ("GirEarL", "ear_l"), ("GirEarR", "ear_r"),
            ("GirTail", "tail_01")]
    a("        public const int " + ", ".join("%s = %d" % (c, order.index(n)) for c, n in want) + ";")
    for side in ("l", "r"):
        a("        public const int " + ", ".join("Gir%s%s = %d" % (n.title(), side.upper(), order.index(n + "_" + side))
                                                 for n in ("shoulder", "upperarm", "forearm", "hand", "finger", "thigh", "shin", "foot", "toe")) + ";")
    a("        // the neck's bones over level at rest (degrees), its lips, its hind toes' tips, its ears' tips")
    a("        public static readonly float[] GirNeckRest = { %s };" % ", ".join("%.2ff" % d for d in rest_angles()))
    a("        public static readonly Vector3 GirLips = %s;" % f3(unity(B["jaw"]["tail"])))
    a("        public static readonly Vector3 GirToeTipL = %s, GirToeTipR = %s;" % (f3(unity(B["toe_l"]["tail"])), f3(unity(B["toe_r"]["tail"]))))
    a("        // the walked line on the lowered giraffe, its rump to its nape: (forward, up)")
    a("        public static readonly Vector2[] GirWalk = { %s };" % ", ".join("new Vector2(%.3ff, %.3ff)" % (-y, z) for y, z in zip(ly, lz)))
    nose = posed[posed[:, 1].argmin()]
    a("        public const float GirNose = %.3ff;   // the lowered nose's front, forward" % -nose[1])
    a("")
    a("        // A solid part: the bone it rides (-1: the back, which stays), walked on or not, its hull's points at rest and triangles.")
    a("        public sealed class GirPart { public string Name; public int Bone; public bool Floor; public Vector3[] Points; public int[] Tris; }")
    a("        public static readonly GirPart[] GirParts =")
    a("        {")
    for n, b, (v, t), fl in parts:
        u = unity(v)
        tt = np.asarray(t)[:, ::-1]            # mirrored into the game's left-handed space: the winding turned
        # Unity's front faces are clockwise seen from outside: outward normals by its left-hand rule are the same order
        c = u.mean(0)
        q = u[tt]
        nrm = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])
        flip = ((q.mean(1) - c) * nrm).sum(1) < 0
        tt = np.where(flip[:, None], tt[:, ::-1], tt)
        a('            new GirPart { Name = "%s", Bone = %d, Floor = %s, Points = new[] { %s }, Tris = new[] { %s } },' % (
            n, order.index(b) if b else -1, "true" if fl else "false", ", ".join(f3(p) for p in u), ", ".join(str(int(i)) for i in tt.ravel())))
    a("        };")
    a("    }")
    a("}")
    p = os.path.join(WORK, "RoyalMenagerieTimes.GiraffeRig.cs")
    with open(p, "w", encoding="utf-8", newline="\r\n") as f:
        f.write("\n".join(L) + "\n")
    log("wrote %s: %d parts, %d points" % (os.path.basename(p), len(parts), sum(len(v) for _, _, (v, _), _ in parts)))


# ------------------------------------------------------------------ compare

TIER_Y, WALL_Y, L2 = 2.5, 2.5 - 9.056, 5.6          # the north-east tier's edge, the beach's wall (giraffe 0's pen), their top; T


def slab(name, lo, hi, rgb):
    me = bpy.data.meshes.new(name)
    v = [(x, y, z) for x in (lo[0], hi[0]) for y in (lo[1], hi[1]) for z in (lo[2], hi[2])]
    me.from_pydata(v, [], [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)])
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    b = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Roughness"].default_value = 0.9
    me.materials.append(mat)
    return ob


# the three places of the brief (feet on the back; the north-east tier; the sand), and the side for the shape
CAMS = {"side": ((9.5, -2.2, 5.6), (0, -2.2, 5.6), 11.0), "back": ((0.5, 3.0, 8.0), (0, -3.6, 6.2), 0), "tier": ((-3.2, 6.5, 8.6), (0, -2.0, 6.0), 0),
        "beach": ((1.6, -10.2, 6.6), (0, -5.2, 6.6), 0), "beach2": ((-3.4, -9.2, 7.0), (0, -4.6, 6.4), 0)}


def shoot(tag, names=None, res=(960, 600), lens=26):
    from mathutils import Vector
    sc, cam = G.still_setup(res[0], res[1], lens)
    out = []
    for n, (at, to, ortho) in CAMS.items():
        if names and n not in names:
            continue
        cam.data.type = "ORTHO" if ortho else "PERSP"
        cam.data.ortho_scale = ortho or 1
        cam.location = at
        cam.rotation_euler = (Vector(to) - Vector(at)).to_track_quat("-Z", "Y").to_euler()
        p = os.path.join(WORK, "cmp_%s_%s.png" % (n, tag))
        G.render_to(p)
        out.append(p)
    return out


def pen():
    slab("pen floor", (-4, -12, -.2), (4, 8, 0), (.72, .6, .38))
    slab("tier", (-4, TIER_Y, 0), (4, 12, L2), (.62, .6, .55))
    slab("beach", (-4, WALL_Y - 6, 0), (4, WALL_Y, L2), (.8, .7, .5))


def old_giraffe():
    """The giraffe before 12-25 with its own clip, in the pen: (its rig, put(u) = as the game stood it at u of its cycle)."""
    from mathutils import Vector
    G.fresh()
    bpy.ops.import_scene.fbx(filepath=os.path.join(HERE, "RM_A_Giraffe_before_1225.fbx"))
    rig = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
    me = next(o for o in bpy.context.scene.objects if o.type == "MESH")
    imgs = {}
    for key, kind in (("basecolor", "Albedo"), ("normal", "Normal"), ("roughness", "Roughness")):
        imgs[key] = bpy.data.images.load(os.path.join(HERE, "textures", "RM_Giraffe_%s_before_1225.png" % kind))
        imgs[key].colorspace_settings.name = "sRGB" if key == "basecolor" else "Non-Color"
    G.wire(me, "old", imgs)
    act = next(a for a in bpy.data.actions if "Cycle_0" in a.name)
    rig.animation_data_create()
    rig.animation_data.action = act
    if hasattr(rig.animation_data, "action_slot") and rig.animation_data.action_slot is None and len(act.slots):
        rig.animation_data.action_slot = act.slots[0]
    fr = act.frame_range
    pen()
    sc = bpy.context.scene

    def put(u):
        f = fr[0] + (fr[1] - fr[0]) * u / 11.0
        sc.frame_set(int(f), subframe=f - int(f))
        rig.location = (0, 0, 0)
        G.upd()
        h = rig.matrix_world @ rig.pose.bones["neck_01"].head
        rig.location = Vector((0, TIER_Y - 4.773, 5.93)) - h
        G.upd()
    return rig, put


def stage_compare_old():
    """The giraffe before 12-25: lowered (u 2.0) and up (u 7.5)."""
    _, put = old_giraffe()
    for tag, u in (("old_down", 2.0), ("old_up", 7.5)):
        put(u)
        shoot(tag)


def stage_film_old():
    """It through a whole cycle, 30 a second: RMG_VIEW, RMG_SIZE, RMG_SPAN as stage_film; into film_old/<view>/."""
    _, put = old_giraffe()
    w, h = map(int, os.environ.get("RMG_SIZE", "480x300").split("x"))
    sc, cam = film_setup(w, h)
    first, last = map(int, os.environ.get("RMG_SPAN", "0-330").split("-"))
    for k in range(first, last):
        put(k / 30.0)
        for view in os.environ.get("RMG_VIEW", "side").split(","):
            film_aim(cam, view)
            d = os.path.join(WORK, "film_old", view)
            os.makedirs(d, exist_ok=True)
            sc.render.filepath = os.path.join(d, "%04d.png" % k)
            bpy.ops.render.render(write_still=True)
    log("film old", first, last)


def stage_compare_new():
    low, rig, W, co = posed_low()
    pen()
    for tag, pose in (("new_down", DOWN), ("new_up", dict(neck=rest_angles()[:-1] + [0.0], head=0.0))):
        G.set_coords(low.data, skin(rig, W, co, pose))
        shoot(tag)


# ------------------------------------------------------------------ film

FILM_CAMS = dict(CAMS, full=((12.0, -1.9, 5.4), (0, -1.9, 5.4), 13.5), wide=((8.5, -6.5, 6.2), (0, -1.6, 5.0), 0), front=((-5.5, -8.5, 7.2), (0, -1.0, 5.6), 0),
                 face_l=((4.2, -5.6, 10.0), (0, -2.6, 9.3), 0), face_r=((-4.2, -5.6, 10.0), (0, -2.6, 9.3), 0), face_t=((0.6, -7.2, 11.6), (0, -2.4, 9.3), 0))


def film_setup(w, h, lens=26):
    """Workbench: the painted colours, one shaded light, outlines off - quick enough for 30 pictures a second of film."""
    sc, cam = G.still_setup(w, h, lens)
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.light = "STUDIO"
    sc.display.shading.color_type = "TEXTURE"
    sc.display.shading.show_shadows = True
    sc.display.shadow_focus = 0.6
    sc.display.shading.show_cavity = True
    sc.display.render_aa = "5"
    sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = w, h, 100
    sc.render.image_settings.file_format = "PNG"
    return sc, cam


def film_aim(cam, name):
    from mathutils import Vector
    at, to, ortho = FILM_CAMS[name]
    cam.data.type = "ORTHO" if ortho else "PERSP"
    cam.data.ortho_scale = ortho or 1
    cam.location = at
    cam.rotation_euler = (Vector(to) - Vector(at)).to_track_quat("-Z", "Y").to_euler()


def read_film(path, rig):
    """The bench's film: a list of (breath, bone -> (R, t))."""
    order = [n for n in rig["order"] if n != "root"]
    raw = open(path, "rb").read()
    n, bones = np.frombuffer(raw, np.int32, 2)
    assert bones == len(order)
    a = np.frombuffer(raw, np.float32, offset=8).reshape(n, 1 + 7 * bones).astype(float)
    return [(f[0], game_pose(rig, {b: f[1 + 7 * i:8 + 7 * i] for i, b in enumerate(order)})) for f in a]


def stage_film():
    """RMG_FILM = <film.bin>, RMG_VIEW = side,back,.. RMG_SIZE = 480x300, RMG_STEP = every n-th picture: PNGs in film_<name>/<view>/."""
    path = os.environ["RMG_FILM"]
    name = os.path.splitext(os.path.basename(path))[0]
    low, rig, W, co = posed_low()
    pen()
    frames = read_film(path, rig)
    w, h = map(int, os.environ.get("RMG_SIZE", "480x300").split("x"))
    sc, cam = film_setup(w, h)
    step = int(os.environ.get("RMG_STEP", "1"))
    first, last = map(int, os.environ.get("RMG_SPAN", "0-%d" % len(frames)).split("-"))
    parts = load_json("parts.json") if os.environ.get("RMG_PARTS") else []
    solid = []
    for p in parts:
        me = bpy.data.meshes.new("part")
        me.from_pydata([tuple(v) for v in p["v"]], [], [tuple(t) for t in p["t"]])
        ob = bpy.data.objects.new("part " + p["name"], me)
        sc.collection.objects.link(ob)
        ob.display_type = "WIRE"
        mod = ob.modifiers.new("w", "WIREFRAME")
        mod.thickness = 0.025
        solid.append((ob, p, np.array(p["v"])))
    for k in range(first, min(last, len(frames)), step):
        breath, M = frames[k]
        G.set_coords(low.data, skin_by(rig, W, co, M))
        for ob, p, v in solid:
            if p["bone"]:
                r, t = M[p["bone"]]
                G.set_coords(ob.data, v @ r.T + t)
        for view in os.environ.get("RMG_VIEW", "side").split(","):
            film_aim(cam, view)
            d = os.path.join(WORK, "film_" + name, view)
            os.makedirs(d, exist_ok=True)
            sc.render.filepath = os.path.join(d, "%04d.png" % k)
            bpy.ops.render.render(write_still=True)
    log("film", name, len(frames), "frames")


# ------------------------------------------------------------------ stills

def shape_stills():
    """The Tripo model | the game's, the same places."""
    bpy.ops.wm.open_mainfile(filepath=blend("shape"))
    hi = bpy.data.objects["giraffe hi"]
    G.wire(hi, "tripo", G.load_maps())
    orig = hi.copy()
    orig.data = hi.data.copy()
    bpy.context.scene.collection.objects.link(orig)
    G.set_coords(orig.data, np.load(os.path.join(WORK, "tripo_co.npy")))
    sc, cam = G.still_setup(700, 700, 50)
    cam.data.type = "ORTHO"
    for name, tgt, yaw, pitch, scale in (("side", (0, 0.4, 5.2), 90, 0, 11.5), ("front", (0, 0, 5.2), 0, 0, 11.5),
                                         ("neckback", (0, -1.2, 8.0), 180, 25, 5.0), ("head_front", (0, -2.8, 9.2), 0, 10, 3.6),
                                         ("head_top", (0, -2.8, 9.2), 0, 75, 3.6), ("head_side", (0, -2.8, 9.2), 90, 0, 3.6)):
        cam.data.ortho_scale = scale
        G.aim(cam, tgt, yaw, pitch, 30)
        parts = []
        for ob, tag in ((orig, "a"), (hi, "b")):
            G.show_only(ob)
            p = os.path.join(WORK, "shape_%s_%s.png" % (name, tag))
            G.render_to(p)
            parts.append(p)
        G.side_by_side(parts, os.path.join(WORK, "shape_%s.png" % name))


# ------------------------------------------------------------------ export

RATIO = 0.6                   # LOD1: the other animals' light far copy (rm_animal_lod.py)


def write_fbx(rig, obs, path):
    """The settings every animal was exported with (rm_anim_giraffe.stage_export, rm_animal_lod.half)."""
    for o in bpy.context.scene.objects:
        o.select_set(False)
    for o in [rig] + obs:
        o.hide_viewport = o.hide_render = False
        o.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y",
                             use_mesh_modifiers=False, mesh_smooth_type="FACE", add_leaf_bones=False,
                             primary_bone_axis="Y", secondary_bone_axis="X", use_armature_deform_only=True,
                             bake_anim=False, path_mode="STRIP")


def stage_maps():
    """Unity's albedo, the smoothness in its alpha, into WORK/out."""
    out = os.path.join(WORK, "out")
    os.makedirs(out, exist_ok=True)
    px = {}
    for kind in ("Albedo", "Roughness"):
        img = bpy.data.images.load(os.path.join(WORK, "textures", "RM_Giraffe_%s.png" % kind))
        if "Albedo" in px:
            img.scale(px["Albedo"].shape[1], px["Albedo"].shape[0])
        px[kind] = np.array(img.pixels[:], dtype=np.float32).reshape(img.size[1], img.size[0], img.channels)
    h, w = px["Albedo"].shape[:2]
    both = np.ones((h, w, 4), dtype=np.float32)
    both[..., :3] = px["Albedo"][..., :3]
    # the coat dull like the other animals' (0.13; as painted 0.44 it shone white along every patch's edge), the eyes left wet
    smooth = 1.0 - px["Roughness"][..., 0]
    eye = np.clip((smooth - 0.55) / 0.2, 0.0, 1.0)
    both[..., 3] = smooth * (0.3 + 0.7 * eye)
    img = bpy.data.images.new("packed", w, h, alpha=True)
    img.colorspace_settings.name = "sRGB"
    img.pixels[:] = both.ravel()
    img.filepath_raw = os.path.join(out, "RM_A_Giraffe_Albedo.png")
    img.file_format = "PNG"
    img.save()
    log("packed the albedo")


def stage_export():
    """Into WORK/out: the rig (no takes: the game's own sums move it), its far copy and Unity's maps; `install` copies them."""
    out = os.path.join(WORK, "out")
    os.makedirs(out, exist_ok=True)
    bpy.ops.wm.open_mainfile(filepath=blend("rig"))
    rig = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
    low = next(o for o in bpy.context.scene.objects if o.type == "MESH" and o.find_armature() is rig)
    G.reset_pose(rig)
    rig.data.pose_position = "REST"
    for d in rig.data.bones:
        assert len(d.name) < 60
    write_fbx(rig, [low], os.path.join(out, "Giraffe_rig.fbx"))
    full = G.tris(low.data)
    dec = low.modifiers.new("half", "DECIMATE")
    dec.decimate_type, dec.ratio, dec.use_collapse_triangulate = "COLLAPSE", RATIO, True
    with bpy.context.temp_override(object=low, active_object=low, selected_objects=[low]):
        bpy.ops.object.modifier_move_to_index(modifier="half", index=0)
        bpy.ops.object.modifier_apply(modifier="half")
    low.name += "_half"
    low.data.name += "_half"
    write_fbx(rig, [low], os.path.join(out, "RM_A_Giraffe_LOD1.fbx"))
    log("exported %d bones, %d triangles, far copy %d" % (len(rig.data.bones), full, G.tris(low.data)))
    stage_maps()
    # read back
    for name in ("Giraffe_rig", "RM_A_Giraffe_LOD1"):
        G.fresh()
        bpy.ops.import_scene.fbx(filepath=os.path.join(out, name + ".fbx"))
        arm = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
        me = next(o for o in bpy.context.scene.objects if o.type == "MESH")
        G.upd()
        co = np.array([me.matrix_world @ v.co for v in me.data.vertices])
        log("  bones:", " ".join(b.name for b in arm.data.bones))
        log("  %s: %d bones, %d triangles, at most %d bones a vertex, from %s to %s" % (name, len(arm.data.bones), G.tris(me.data),
            max(len(v.groups) for v in me.data.vertices), np.round(co.min(0), 2), np.round(co.max(0), 2)))


if __name__ == "__main__":
    for st in (G.ARGS or ["shape"]):
        globals()[st if st.endswith("stills") else "stage_" + st]()

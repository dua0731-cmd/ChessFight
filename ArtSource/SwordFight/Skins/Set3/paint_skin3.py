# Sword skins Set3: blade, grip and flat ornaments cut from the sheet + the Tripo parts that need real depth, brought to
# the sheet's proportions -> <Piece>/<piece>_skin3_painted.blend and comparison pictures in <Piece>/check/.
# Model space here = the sheet's own: x = (pixel - grip axis) / sword height, z 0 pommel .. 1 tip, front on -y.
# Needs tools/prep.py first. Run: blender -b --python paint_skin3.py -- <Piece> [view names]
import bpy, sys, os
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(HERE, "tools"))
from sheetlib import *
import blade, setmat, view, pieces, sides
A = sys.argv[sys.argv.index("--") + 1:]; P = A[0]; c = getattr(pieces, P); W = os.path.join(HERE, P, "work"); OUT = os.path.join(HERE, P, "check"); os.makedirs(OUT, exist_ok=True)
D = np.load(os.path.join(W, "prep.npz")); V, T, K = D["V"].astype(np.float64), D["T"], D["K"]; S = Sheet(P)
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
scx = c.get("axis", float(D["scx"]) * S.sc)
g_ = V[(V[:, 2] > c["grip"][0]) & (V[:, 2] < c["grip"][1])]; my = (g_[:, 1].min() + g_[:, 1].max()) / 2
wp = np.array(c.get("warp", [(0, 0, 1), (1, 1, 1)]), float); z0 = V[:, 2].copy()
sx = np.interp(z0, wp[:, 0], wp[:, 2]); V[:, 0] = (V[:, 0] - float(D["mc"]) - c.get("mdx", 0)) * sx; V[:, 1] = (V[:, 1] - my) * c.get("sy", 1.0); V[:, 2] = np.interp(z0, wp[:, 0], wp[:, 1])
def to_px(x, z): return scx + x * S.sc, S.rb + z * S.sc
def xz(px, row): return (px - scx) / S.sc, (row - S.rb) / S.sc
fields = np.zeros((2 * S.h, 2 * S.w, 4), np.float32); SR = c.get("sil", 0.82); w_ = S.px.min(2) > 0.90; e_ = np.zeros_like(w_); e_[[0, -1]] = e_[:, [0, -1]] = True; bg = blade.flood(e_, w_)
L_ = blade.blur(blade.up2(S.lum), 1); L_ = np.clip(L_ + 0.35 * (L_ - blade.blur(L_, 4)), 0, 1)    # (the render softens fine lines a little)
SMAX = 1.25; lin = L_ ** 2.2; sheen = lin.copy()                         # sheen: soft light on the lacquer; bright neighbours (shell, silver) kept out
for _ in range(4): sheen = np.minimum.reduce([sheen] + [np.roll(sheen, a, x) for a in (1, -1) for x in (0, 1)])
sheen = np.clip(blade.blur(sheen, 8), 0, 0.09)
shade = np.clip(lin / SR ** 2.2 * (L_ / 0.6) ** 0.25 * 0.78, 0.004, SMAX).astype(np.float32)        # (a little steeper than the sheet: the render flattens it)
def spread(a, known, n=14, dim=0.985):                                  # the last shade inside carried out over the paper: no white fringe along an outline
    a, k = np.where(known, a, 0).astype(np.float32), known.astype(np.float32)
    for _ in range(n):
        A = sum(np.roll(a, d, x) for d in (1, -1) for x in (0, 1)); Q = sum(np.roll(k, d, x) for d in (1, -1) for x in (0, 1)); new = (k == 0) & (Q > 0); a[new] = A[new] / Q[new] * dim; k[new] = 1
    return np.where(k > 0, a, 0.5)
kn = blade.edt(~bg, 4) > 1.5; sp1 = spread(shade.reshape(S.h, 2, S.w, 2).mean((1, 3)), kn); shade = np.where(blade.blur(blade.up2((~kn).astype(np.float32)), 2) > 0.5, blade.up2(sp1.astype(np.float32)), shade).astype(np.float32)
smask = blade.up2(S.shell.astype(np.float32)) > 0.5
flip = lambda L: [(x, S.h - y, *r) for x, y, *r in L]
objs = []; PL = []; CUR = {}; HM = {}; SD = []
def surf_normals(V, T):
    n = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]]); o = np.zeros_like(V)
    for i in range(3): np.add.at(o, T[:, i], n)
    return o / np.maximum(np.linalg.norm(o, axis=1, keepdims=True), 1e-12)
def samp(img, u, v):
    x, y = np.clip(u * 2 - 0.5, 0, img.shape[1] - 1.001), np.clip(v * 2 - 0.5, 0, img.shape[0] - 1.001); i, j = x.astype(int), y.astype(int); f, g = x - i, y - j
    return (img[j, i] * (1 - f) + img[j, i + 1] * f) * (1 - g) + (img[j + 1, i] * (1 - f) + img[j + 1, i + 1] * f) * g
_sd = {}
def sheet_sd(kind):
    if kind not in _sd: _sd[kind] = blade.signed(blade.blur(blade.up2({"lac": S.lum < 0.26, "shl": S.shell}[kind].astype(np.float32)), 1) > 0.5, 24, 2) / 2 / S.sc
    return _sd[kind]
class Ctx: pass
half = c.get("half", -1); cx = Ctx(); cx.poly_mask = blade.poly_mask; cx.gx = 0.0; cx.yc = 0.0; cx.to_px = to_px; cx.samp = samp; cx.sheet_sd = sheet_sd; cx.S = S
def mesh(name, v, t, f, use, shd=0.0, uvx=None, uvz=None, axis=(0.0, 1.0), tone=1.0, nrm=None):    # axis: the way the drawing faces
    me = bpy.data.meshes.new(name); nl = t.shape[1]; me.vertices.add(len(v)); me.vertices.foreach_set("co", v.astype(np.float32).ravel())
    me.loops.add(t.size); me.loops.foreach_set("vertex_index", t.astype(np.int32).ravel()); me.polygons.add(len(t))
    me.polygons.foreach_set("loop_start", np.arange(len(t), dtype=np.int32) * nl); me.update(calc_edges=True); me.validate()
    me.polygons.foreach_set("use_smooth", np.ones(len(me.polygons), bool)); one = np.ones(len(v), np.float32)
    for a in ("lac", "shl", "prl"): me.attributes.new(a, 'FLOAT', 'POINT').data.foreach_set("value", np.asarray(f.get(a, -one), np.float32))
    me.attributes.new("use_img", 'FLOAT', 'POINT').data.foreach_set("value", one * use); me.attributes.new("shade", 'FLOAT', 'POINT').data.foreach_set("value", one * shd)
    for a, w in (("ax", axis[0]), ("ay", axis[1]), ("tone", tone), ("nac", CUR.get("nac", 0.0)), ("nosh", CUR.get("nosh", 0.0))): me.attributes.new(a, 'FLOAT', 'POINT').data.foreach_set("value", (one * w).astype(np.float32))
    n = surf_normals(v, t[:, :3]); u, w = to_px(v[:, 0] if uvx is None else uvx, v[:, 2] if uvz is None else uvz)
    if np.ndim(use) == 0 and not use and shd == 0: u = u + (np.abs(v[:, 1]) - 0.02) * S.sc * 0.35 * (np.abs(n[:, 1]) < 0.5)
    li = np.empty(len(me.loops), np.int32); me.loops.foreach_get("vertex_index", li)
    me.uv_layers.new(name="sheet").data.foreach_set("uv", np.stack([u / S.w, w / S.h], 1)[li].astype(np.float32).ravel())
    if nrm is not None: me.normals_split_custom_set_from_vertices(nrm.tolist())       # (0, 0, 0) = as it is
    o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); objs.append(o); return o
def both(name, v, t, f, use, shd=0.0, uvx=None, uvz=None, axis=(0.0, 1.0), tone=1.0, nrm=None):                      # a front half (y <= 0) and its mirror image behind
    mesh(name, v, t, f, use, shd, uvx, uvz, axis, tone, nrm); w = v.copy(); w[:, 1] *= -1; mesh(name + "_m", w, t[:, ::-1], f, use, shd, uvx, uvz, (axis[0], -axis[1]), tone, nrm)
# ---- blade
if "blade" in c:
    b = dict(c["blade"]); b["cut"] = S.h - b["cut_top"]; b["fields"], b["shade"], b["smask"] = fields, shade, smask
    for k in ("shoulder", "hide_top", "panel_shoulder"):
        if k + ("_top" if k != "hide_top" else "") in b: b[k] = S.h - b[k + ("_top" if k != "hide_top" else "")]
    b["inlay"] = [(x0, x1, S.h - y1, S.h - y0, o) for x0, x1, y0, y1, o in b["inlay"]]
    b.setdefault("shoulder", S.rt - 60)
    for k in ("hide", "pearls", "corners", "sil_rings"): b[k] = flip(b.get(k, []))
    if "panel_from" in b: b["panel_from"] = S.h - b["panel_from"]
    if "ridge" in b: b["ridge"] = (b["ridge"][0], S.h - b["ridge"][2], S.h - b["ridge"][1], b["ridge"][3])
    if "tip" in b: b["tip"] = flip([b["tip"]])[0]
    CUR = dict(nac=-1.0); v, q = blade.build(S, b); PL += b["pearls"]; x, z = xz(v[:, 0], v[:, 2]); both("blade", np.stack([x, -v[:, 1] / S.sc, z], 1), q, {}, 1.0, 1.0)
# ---- reliefs cut from the sheet
for name, p in c.get("patch", {}).items():
    p = dict(p); p.setdefault("nac", 0.0 if "round" in p or "vol" in p else -1.0); CUR = p; x0, x1, y0, y1 = p["box"]; p["box"] = (x0, x1, S.h - y1, S.h - y0); p["fields"], p["shade"], p["smask"] = fields, shade, smask
    for k in ("circ", "pearls", "sil_circ", "ring"): p[k] = flip(p.get(k, []))
    if not p["circ"]: del p["circ"]
    if "hexa" in p: p["hexa"] = flip([p["hexa"]])[0]
    if "rects" in p: p["rects"] = [(a, b, S.h - e, S.h - d) for a, b, d, e in p["rects"]]
    if "pearl_poly" in p: p["pearl_poly"] = flip(p["pearl_poly"])
    for k in ("poly", "solid", "inner", "lac_poly"):
        if k in p: p[k] = [flip(g) for g in p[k]]
    if "corners" in p: p["corners"] = flip(p["corners"])
    if "pearl_cut" in p: p["pearl_cut"] = (S.h - p["pearl_cut"][0], p["pearl_cut"][1])
    if "vol" in p:                                          # the Tripo part's own depth (smoothed) under the sheet's drawing
        q = np.isin(K, p["vol"]); tv = V[T[q]]; pt = np.vstack([V[np.unique(T[q])], tv.mean(1), (tv[:, 0] + tv[:, 1]) / 2, (tv[:, 1] + tv[:, 2]) / 2, (tv[:, 0] + tv[:, 2]) / 2])
        u, w = to_px(pt[:, 0], pt[:, 2]); bx = p["box"]
        if "vol_fit" in p:                                  # the part stretched onto its place in the sheet
            a0, a1, b0, b1 = p["vol_fit"]; u = a0 + (u - u.min()) / np.ptp(u) * (a1 - a0); w = S.h - b1 + (w - w.min()) / np.ptp(w) * (b1 - b0)
        i, j = np.floor(w).astype(int) - bx[2], np.floor(u).astype(int) - bx[0]; hh_, ww_ = bx[3] - bx[2], bx[1] - bx[0]
        o_ = (i >= 0) & (i < hh_) & (j >= 0) & (j < ww_) & (half * pt[:, 1] > 0); m_ = np.zeros((hh_, ww_), np.float32); np.maximum.at(m_, (i[o_], j[o_]), (half * pt[o_, 1] * S.sc).astype(np.float32))
        for _ in range(p.get("vol_max", 3)): m_ = np.maximum.reduce([np.roll(m_, a, b) for a, b in ((0, 0), (1, 0), (-1, 0), (1, 1), (-1, 1))])
        if "vol_cap" in p: cr_, cv_ = np.array(p["vol_cap"], float).T; m_ = np.minimum(m_, np.interp(S.h - (bx[2] + np.arange(hh_) + 0.5), cr_, cv_)[:, None] + 4 * np.maximum(np.abs(bx[0] + np.arange(ww_) + 0.5 - scx) - 185, 0)[None, :])
        p["vol"] = blade.gb(m_, p.get("vol_sig", 4)) / (np.maximum(blade.gb((m_ > 0).astype(np.float32), p.get("vol_sig", 4)), 0.15) if p.get("vol_norm") else 1.0) * p.get("vol_k", 1.0) + p.get("vol_add", 0)
    p["ball"] = bool(p["pearls"]) and "pearl_cut" not in p and "pearl_poly" not in p      # its pearls are real balls (below), not part of the relief
    v, q = blade.patch(S, p); x, z = xz(v[:, 0], v[:, 2]); ux, uz = xz(p["uv"][:, 0], p["uv"][:, 1])
    if "turn" in p: x = (v[:, 0] - p["turn"][0]) * p["turn"][1] / S.sc
    base = p["base"](x, z) if callable(p.get("base")) else np.full(len(x), p.get("base", 0.0))
    y = -(base + v[:, 1] / S.sc)
    HM[name] = p["hm"]; SD += [(name, i, v, q, sp, p) for i, sp in enumerate(p.get("sides", []))]
    def top_of(n, soft=0):                                          # the relief's own height within n pixels
        hx, hy_, M = p["hm"]
        for _ in range(n): M = np.maximum.reduce([M] + [np.roll(M, d, a) for d in (1, -1) for a in (0, 1)])
        if soft: M = blade.gb(M.astype(np.float32), soft) / np.maximum(blade.gb((M > 0).astype(np.float32), soft), 0.05)
        return M[np.clip((v[:, 2] - hy_).astype(int), 0, M.shape[0] - 1), np.clip((v[:, 0] - hx).astype(int), 0, M.shape[1] - 1)]
    if "cull" in p: k_, h_, d_ = p["cull"](v[:, 0] - scx, v[:, 1], S.h - v[:, 2], top_of(5, 4)); q = q[k_[q].any(1) & ~d_[q].any(1)]; y = -(base + h_ / S.sc)
    v3 = np.stack([x, np.minimum(y, 0), z], 1); tn = 1.0
    if "wall_tone" in p:                                    # walls low beside a high relief lie in its shadow (the sheet draws them dark)
        mv = top_of(9); t_ = np.clip(((mv - v[:, 1]) / np.maximum(mv, 1) - 0.10) / 0.20, 0, 1); tn = 1 - (1 - p["wall_tone"]) * t_ * t_ * (3 - 2 * t_)
    if p.get("deep"):                                       # steep places the sheet draws black stay black
        f_ = np.clip((np.abs(surf_normals(v3, q[:, :3])[:, 1]) - .08) / .27, 0, 1); tn = tn * (f_ + (1 - f_) * np.clip(samp(shade, v[:, 0], v[:, 2]) / .30, .05, 1))
    ak = np.full(len(v), p.get("ax_k", 1.0)); us = 1.0; tn = tn * p.get("edge", 1.0)
    if p.get("pits"):                                       # deep walls round a pearl that sits in a mouth or a bud: plain and dark, no stretched drawing
        hq = v[:, 1][q]; near = np.min([np.hypot(v[:, 0] - a, v[:, 2] - b) - r for a, b, r in p["pearls"]], 0); w = (np.ptp(hq, axis=1) > p["pits"][1]) & (near[q].min(1) < p["pits"][0]); w[p["nq"]:] = False; w = np.unique(q[w]); ak[w] = 0; tn = np.broadcast_to(tn, len(v)).copy(); tn[w] = .3; us = np.ones(len(v)); us[w] = 0
    if "turn" in p:                                         # drawn foreshortened on the sheet: made flat, then turned to its place about the axis
        a = np.radians(p["turn"][2]); both(name, np.stack([v3[:, 0] * np.cos(a) - v3[:, 1] * np.sin(a), v3[:, 0] * np.sin(a) + v3[:, 1] * np.cos(a), z], 1), q, {}, 1.0, 1.0, ux + p["turn_w"](v[:, 0], (v3[:, 0] * np.cos(a) - v3[:, 1] * np.sin(a)) * S.sc + scx) / S.sc, uz, (np.sin(a), np.cos(a))); continue
    both(name, v3, q, {}, us, p.get("shd", 1.0), ux, uz, (0.0 * ak, ak), tone=tn, nrm=p["nrm"])
    PL += p["pearls"] if p["ball"] else []
    for i, (a, b, r) in enumerate(p["pearls"] if p["ball"] else []):
        hx, hy_, hm = p["hm"]; Y_, X_ = np.mgrid[0:hm.shape[0], 0:hm.shape[1]]; h0 = np.median(hm[np.hypot(X_ + hx + .5 - a, Y_ + hy_ + .5 - b) < r * .8]); px_, pz_ = xz(np.array([a]), np.array([b]))
        h0 = 0 if p.get("pearl_ctr") else h0 - (1 - p.get("pearl_k", 0.8)) * r + (p["base"](px_, pz_)[0] if callable(p.get("base")) else p.get("base", 0.0)) * S.sc
        n_ = 36; t_, f_ = np.meshgrid(np.linspace(0, np.pi, n_ + 1), np.arange(2 * n_) * np.pi / n_, indexing="ij"); t_, f_ = t_.ravel(), f_.ravel(); s_ = np.stack([np.sin(t_) * np.cos(f_), -np.cos(t_), np.sin(t_) * np.sin(f_)], 1) * r
        g_, e_ = (k.ravel() for k in np.meshgrid(np.arange(n_), np.arange(2 * n_), indexing="ij")); m_, o_ = g_ * 2 * n_ + e_, g_ * 2 * n_ + (e_ + 1) % (2 * n_); f4 = np.stack([m_, o_, o_ + 2 * n_, m_ + 2 * n_], 1)
        sv = np.array([px_[0], -h0 / S.sc, pz_[0]]) + s_ / S.sc; ux, uz = xz(a + s_[:, 0] * .985, b + s_[:, 2] * .985); (mesh if p.get("pearl_ctr") else both)(f"{name}_ball{i}", sv, f4, {}, 1.0, 1.0, ux, uz)
    for i, a in enumerate(p.get("spin", []) + p.get("spin1", [])):               # the same ornament again, turned about the grip's axis (spin1: lands on the side, so no mirror image)
        a = np.radians(a); r_ = v3.copy(); r_[:, 0], r_[:, 1] = v3[:, 0] * np.cos(a) - v3[:, 1] * np.sin(a), v3[:, 0] * np.sin(a) + v3[:, 1] * np.cos(a); (both if i < len(p.get("spin", [])) else mesh)(f"{name}_t{i}", r_, q, {}, 1.0, p.get("shd", 1.0), v3[:, 0], None, (np.sin(a), np.cos(a)))
# ---- Tripo parts
CUR = {}
z0k = {k: z0[np.unique(T[K == k])].min() for k in np.unique(K)}; drop = set(c.get("drop", []))
keepk = {k for k in np.unique(K) if k not in drop and (z0k[k] < c["blade_z0"]) and ("only" not in c or k in c["only"])}
part = {k: name for name, ks in c.get("cls", {}).items() for k in ks}
def emit(name, v, t, f, shd=0.0):                           # the better face (half) kept and mirrored onto the other
    s_ = half * v[:, 1]; q = (s_[t] > 0).any(1); ix, t2 = np.unique(t[q], return_inverse=True); t2 = t2.reshape(-1, 3)
    if not len(ix): return
    w = v[ix].copy(); w[:, 1] = -np.maximum(half * w[:, 1], 0); t2 = t2 if half < 0 else t2[:, ::-1]
    both(name, w, t2, {a: np.asarray(d)[ix] for a, d in f.items()}, 0.0, shd)
for k in sorted(keepk):
    ix, t = np.unique(T[K == k], return_inverse=True); t = t.reshape(-1, 3); v = V[ix].copy(); cl = part.get(k, "sil"); one = np.ones(len(v))
    if "cut" in c: v, t = c["cut"](cx, k, v, t); one = np.ones(len(v))
    n = surf_normals(v, t)
    f = dict(cl(cx, k, v, n)) if callable(cl) else {} if cl == "sil" else {cl: one}
    emit(f"p{k}", v, t, f, c.get("shade_parts", {}).get(k, 0.0))
for name, fn in c.get("extra", {}).items():
    r = fn(cx, V, T, K, keepk)
    if name.startswith("half"): emit(name, *r)
    else: mesh(name, *r, 0.0, 1.0, tone=r[2].get("tone", 1.0))
if c.get("roof_end"):
    rv, rf, rt = sides.roof_end(); rz = (S.h - rv[:, 2] - S.rb) / S.sc
    for sg in (1, -1): mesh(f"roof{sg}", np.stack([sg * rv[:, 0] / S.sc, sg * rv[:, 1] / S.sc, rz], 1), rf, {}, 0.0, 0.0, tone=rt)
# ---- what the sheet does not show: its ornaments again on the left and right, standing on the real surface
_bvh = {}
def surface(name):                                          # (y, row from the top, side) -> x of the finished relief there, all in sheet pixels from the axis
    if name not in _bvh:
        from mathutils.bvhtree import BVHTree
        vs, fs, n = [], [], 0
        for o in objs:
            if o.name not in (name, name + "_m"): continue
            a = np.empty(len(o.data.vertices) * 3, np.float32); o.data.vertices.foreach_get("co", a); vs += (a.reshape(-1, 3) * S.sc).tolist(); fs += [[i + n for i in q.vertices] for q in o.data.polygons]; n = len(vs)
        _bvh[name] = BVHTree.FromPolygons(vs, fs)
    def f(y, rr, side):
        o = np.full(len(y), np.nan)
        for i, (a, b) in enumerate(zip(y, rr)):
            h = _bvh[name].ray_cast((side * 900.0, float(side * a), float(S.h - b - S.rb)), (-side, 0, 0))[0]
            if h: o[i] = side * h[0]
        return o
    return f
for name, i, v, q, sp, p in SD:
    CUR = p
    for j, (X_, Y_, R_, u_, w_, f_) in enumerate(sides.place(v, q, S, scx, sp, smask, surface, p["hm"])): ux, uz = xz(u_, w_); mesh(f"{name}_s{i}{j}", np.stack([X_ / S.sc, Y_ / S.sc, (R_ - S.rb) / S.sc], 1), f_, {}, 1.0, p.get("shd", 1.0), ux, uz, (1.0, 0.0))
# ---- images + material
pal = S.px[S.shell & (S.px.max(2) - S.px.min(2) > .12)][::7]; ce = pal[np.linspace(0, len(pal) - 1, 5).astype(int)].copy()          # five colours that stand for the sheet's shell
for _ in range(12): k_ = ((pal[:, None] - ce[None]) ** 2).sum(2).argmin(1); ce = np.array([pal[k_ == i].mean(0) if (k_ == i).any() else ce[i] for i in range(5)])
setmat.C["nacre"] = [tuple(float(x) for x in ce[i] ** 2.2) for i in np.argsort(ce[:, 0])]
colr = blade.shell_colour(S, smask.reshape(S.h, 2, S.w, 2).mean((1, 3))); ch = blade.up2(colr)
ci = bpy.data.images.new("shell", 2 * S.w, 2 * S.h, alpha=True); ci.pixels[:] = np.dstack([ch, np.sqrt(np.clip(shade / SMAX, 0, 1))]).astype(np.float32).ravel(); ci.alpha_mode = 'CHANNEL_PACKED'; ci.pack()
fi = bpy.data.images.new("fields", 2 * S.w, 2 * S.h, alpha=True, float_buffer=True); fi.alpha_mode = 'CHANNEL_PACKED'; fi.colorspace_settings.name = "Non-Color"; fi.pixels[:] = fields.ravel(); fi.pack()
li = bpy.data.images.new("sheen", 2 * S.w, 2 * S.h, alpha=False); li.colorspace_settings.name = "Non-Color"; li.pixels[:] = np.dstack([np.repeat(np.sqrt(sheen)[..., None], 3, 2), np.ones(sheen.shape)]).astype(np.float32).ravel(); li.pack()
q = (S.cls == SILVER) & (S.lum > .5) & (S.lum < .85) & ~bg; tint = (S.px[q] ** 2.2).mean(0); setmat.C["silver"] = tuple(float(x) for x in np.clip(tint / tint.mean() * 0.90, 0, 0.98))    # the sheet's own silver hue
qs = (q | ((S.cls == SILVER) & (S.lum > .3) & (S.lum < .97) & ~bg)) & (blade.edt(~bg, 4) > 2); w_ = blade.gb(qs.astype(np.float32), 5); L_ = S.px ** 2.2; hue = np.dstack([blade.gb(L_[..., i] * qs, 5) for i in range(3)]); hue = np.where(w_[..., None] > .02, hue / np.maximum(hue.mean(2, keepdims=True), 1e-5), tint / tint.mean())
ql = (S.cls != SILVER) & ~S.shell & (S.lum < .3) & ~bg; w_ = blade.gb(ql.astype(np.float32), 5); hl = np.dstack([blade.gb(L_[..., i] * ql, 5) for i in range(3)]); lm = hl.mean(2, keepdims=True); k_ = np.clip(lm / np.maximum(w_[..., None], 1e-3) / .006, 0, 1); hue = np.where((ql & (w_ > .02))[..., None], 1 + (np.clip(hl / np.maximum(lm, 1e-6), .6, 1.6) - 1) * k_, hue)      # and the lacquer's      # the silver's own hue place by place
ti = bpy.data.images.new("tint", S.w, S.h, alpha=False, float_buffer=True); ti.colorspace_settings.name = "Non-Color"; ti.pixels[:] = np.dstack([np.clip(hue * .5, 0, 1), np.ones((S.h, S.w))]).astype(np.float32).ravel(); ti.pack()
m = setmat.make(P + "3", ci, fi, c.get("mat"), li, ti)
for o in objs: o.data.materials.append(m)
sc["grip_x"] = 0.0; sc["sheet_cx"] = scx
# ---- the front measured against the sheet: the light the studio adds on top of the drawn light is taken out of the pictures
cam = view.studio(); inside = blade.edt(~bg, 4) > 1.2; T_ = np.clip(S.px, 0, 1) ** 2.2; cr, ck, ad = np.ones((S.h, S.w, 3), np.float32), np.ones((S.h, S.w), np.float32), np.zeros((S.h, S.w), np.float32)
def smooth(a, w, n=1): d = np.maximum(blur(w, n), 1e-4); return np.dstack([blur(a[..., i] * w, n) / d for i in range(3)])
def swap(old, new):                                      # (the render keeps an old picture when its pixels are only rewritten)
    for n in m.node_tree.nodes:
        if n.type == "TEX_IMAGE" and n.image == old: n.image = new
    bpy.data.images.remove(old); return new
def write():
    global ci, li
    a = np.clip(shade * blade.up2(ck), 0.002, SMAX); n = bpy.data.images.new("shell", 2 * S.w, 2 * S.h, alpha=True); n.alpha_mode = 'CHANNEL_PACKED'; n.pixels[:] = np.dstack([np.clip(ch * np.dstack([blade.up2(cr[..., i]) for i in range(3)]) ** (1 / 2.2), 0, 1), np.sqrt(a / SMAX)]).astype(np.float32).ravel(); n.pack(); ci = swap(ci, n)
    e = np.minimum.reduce([ad] + [np.roll(ad, d, x) for d in (1, -1) for x in (0, 1)]); h = np.clip(sheen + blade.up2(e), 0, .5); n = bpy.data.images.new("sheen", 2 * S.w, 2 * S.h, alpha=False); n.colorspace_settings.name = "Non-Color"; n.pixels[:] = np.dstack([np.repeat(np.sqrt(h)[..., None], 3, 2), np.ones(h.shape)]).astype(np.float32).ravel(); n.pack(); li = swap(li, n)
for it in range(c.get("cal", 3) + 1):
    R_, al = view.front(cam, S, scx, OUT); ok = inside & (al > .98); w = ok.astype(np.float32); t_, r_ = smooth(T_, w), smooth(np.clip(R_, 0, 1) ** 2.2, w); d_ = np.abs(t_ ** (1 / 2.2) - r_ ** (1 / 2.2)).mean(2)[ok]
    print("CAL", P, it, f"mean {d_.mean():.4f} over .15 {100 * (d_ > .15).mean():.2f}%", flush=True)
    if it == c.get("cal", 3): break
    k = np.clip((t_ + .004) / (r_ + .004), .35, 1.8); kl = np.clip((t_.mean(2) + .004) / (r_.mean(2) + .004), .35, 2.0)
    cr = np.where(ok[..., None], np.clip(cr * k, .08, 1.7), 1).astype(np.float32); ck = np.where(ok, np.clip(ck * kl, .03, 3.0), 1).astype(np.float32); ad = np.where(ok, np.clip(ad + .8 * (t_ - r_).mean(2), -.1, .5), 0).astype(np.float32)
    cr = np.dstack([np.where(ok, cr[..., i], spread(cr[..., i], ok, 4, 1.0)) for i in range(3)]); ck = np.where(ok, ck, spread(ck, ok, 4, 1.0)); far = blade.edt(~ok, 5) > 4; cr[far] = 1; ck[far] = 1; sh_ = smask.reshape(S.h, 2, S.w, 2).mean((1, 3)) > .99
    for a, b, r in PL:                                      # a pearl is smooth: a soft correction, and its rim follows what lies just inside
        i0, i1, j0, j1 = int(b - r - 3), int(b + r + 4), int(a - r - 3), int(a + r + 4); Y_, X_ = np.mgrid[i0:i1, j0:j1]; d = np.hypot(X_ + .5 - a, Y_ + .5 - b); w = ((d < .86 * r) & ok[i0:i1, j0:j1]).astype(np.float32); B = smooth(cr[i0:i1, j0:j1], w, 8)
        f = np.minimum(1, .80 * r / np.maximum(d, 1e-3)); ii, jj = np.clip((b + (Y_ + .5 - b) * f - i0).astype(int), 0, i1 - i0 - 1), np.clip((a + (X_ + .5 - a) * f - j0).astype(int), 0, j1 - j0 - 1); cr[i0:i1, j0:j1] = np.where((d < r + 1.5)[..., None], B[ii, jj], cr[i0:i1, j0:j1])
    for a, b, d, e in c.get("nocal", []): s_ = (slice(S.h - e, S.h - d), slice(a, b)); cr[s_] = np.median(cr[ok & sh_], 0); ck[s_] = np.median(ck[ok & (S.cls == SILVER)]); ad[s_] = 0      # turned pieces: pixel and place do not match
    write()
al = al > .5; ink = ~bg; out_ = []                               # where the two outlines part by more than 1.5 pixels
for y in range(S.rb + 2, S.rt - 2):
    a, b = np.nonzero(ink[y])[0], np.nonzero(al[y])[0]
    if len(a) and len(b): out_.append((S.h - y, b.min() - a.min(), b.max() - a.max()))
    elif len(a): out_.append((S.h - y, 99, 99))
o = np.array(out_)[::-1]
for j, nm in ((1, "left"), (2, "right")):
    bad = np.abs(o[:, j]) > 1.5; i = 0
    while i < len(o):
        if bad[i]:
            e = i
            while e + 1 < len(o) and bad[e + 1]: e += 1
            if e - i >= 4: print("OUTLINE", P, nm, f"rows {o[i, 0]}-{o[e, 0]} model {np.median(o[i:e + 1, j]):+.0f}")
            i = e
        i += 1
view.shoot(P, OUT, [w for w in c["views"] if len(A) < 2 or w[0].split('@')[0] in A[1:]], cam=cam, S=S)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, P, P.lower() + "_skin3_painted.blend"))
print("PAINTED", P, "objects", len(objs), "tris", sum(len(o.data.polygons) for o in objs))

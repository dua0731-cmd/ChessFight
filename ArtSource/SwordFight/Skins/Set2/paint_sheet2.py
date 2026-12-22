# Sword skins Set2, step 5 (Blender): the fitted sword and its sheet colours -> one material ending in OUT_ALB / OUT_MET /
# OUT_RGH, the colours corrected against the sheets from the front, back and both sides, then <Piece>/<piece>_skin2_painted.blend.
#   blender -b --python paint_sheet2.py -- <Piece> [rounds] [pictures folder] [views ...]
# The model is saved as work/painted.blend; tools/accept.py puts it in its place.
import bpy, sys, os, time
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(HERE, "tools"))
from sheetlib import *
import view, pieces
A = sys.argv[sys.argv.index("--") + 1:]; P = A[0]; ROUNDS = int(A[1]) if len(A) > 1 else 3; t0 = time.time(); W_ = lambda n: os.path.join(HERE, P, "work", n)
D, Q = np.load(W_("fit.npz")), np.load(W_("colour.npz")); V, T, E, C = D["V"], D["T"], D["E"], Q["col"].copy(); X = {v: Q["x_" + v] for v in ("front", "back", "side", "left")}; W = {v: Q["w_" + v] for v in X}
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
def sock(n, ident, out=False): return next(s for s in (n.outputs if out else n.inputs) if s.identifier == ident)
def material(name):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; N, L = nt.nodes, nt.links.new; b = next(n for n in N if n.type == "BSDF_PRINCIPLED")
    def attr(a, o): n = N.new("ShaderNodeAttribute"); n.attribute_name = a; return n.outputs[o]
    oc = N.new("ShaderNodeMix"); oc.data_type = 'RGBA'; oc.name = "OUT_ALB"; sock(oc, "Factor_Float").default_value = 0; L(attr("col", "Color"), sock(oc, "A_Color")); L(sock(oc, "Result_Color", True), b.inputs["Base Color"])
    for nm, a, to in (("OUT_MET", "met", "Metallic"), ("OUT_RGH", "rgh", "Roughness")): n = N.new("ShaderNodeMath"); n.name = nm; n.inputs[1].default_value = 0; L(attr(a, "Fac"), n.inputs[0]); L(n.outputs[0], b.inputs[to])
    L(attr("spc", "Fac"), next(i for i in b.inputs if i.name.startswith('Specular IOR'))); return m
M = material(P + "2"); objs = []                              # elements with the same shading rule become one object
rule = {}
for i, (f, s) in enumerate(zip(D["flat"], D["sharp"])): rule.setdefault((bool(f), float(s)), []).append(i)
for (flat, sharp), el in rule.items():
    t = T[np.isin(E, el)]; ix, t = np.unique(t, return_inverse=True); t = t.reshape(-1, 3); me = bpy.data.meshes.new(f"{P.lower()}_{'stones' if flat else 'cut' if sharp else 'carved'}{int(sharp) or ''}"); me.vertices.add(len(ix)); me.vertices.foreach_set("co", (V[ix] + Q["N"][ix] * Q["G"][ix][:, None]).astype(np.float32).ravel())
    me.loops.add(t.size); me.loops.foreach_set("vertex_index", t.astype(np.int32).ravel()); me.polygons.add(len(t)); me.polygons.foreach_set("loop_start", np.arange(len(t), dtype=np.int32) * 3); me.update(calc_edges=True); me.polygons.foreach_set("use_smooth", np.full(len(t), not flat))
    if sharp: me.set_sharp_from_angle(angle=np.radians(sharp))
    me.attributes.new("col", 'FLOAT_COLOR', 'POINT')
    for j, a in enumerate(("met", "rgh", "spc")): me.attributes.new(a, 'FLOAT', 'POINT').data.foreach_set("value", Q["M"][ix, j].astype(np.float32))
    o = bpy.data.objects.new(me.name, me); sc.collection.objects.link(o); me.materials.append(M); objs.append((o, ix))
def write(c):
    for o, ix in objs: o.data.attributes["col"].data.foreach_set("color", np.c_[c[ix], np.ones(len(ix))].astype(np.float32).ravel()); o.data.update()
S = {v: Sheet(P, v) for v in VIEWS}; S["left"] = S["side"]; cam = view.studio(); inside = {v: edt(S[v].ink, 4) > 1.2 for v in VIEWS}; inside["left"] = inside["side"]
def shot(v):
    s = S[v]
    if v != "left": return view.on_sheet(cam, s, (0, 0), 8)
    return view.render(cam, "left", s.w, s.h, s.h / s.sc, (0, (s.w / 2 - s.cx) / s.sc, (s.h / 2 - s.rb) / s.sc), 8)[:, ::-1]
def samp(a, x): c, r = np.clip(x[:, 0] - .5, 0, a.shape[1] - 1.001), np.clip(x[:, 1] - .5, 0, a.shape[0] - 1.001); i, j = r.astype(int), c.astype(int); f, g = (r - i)[:, None], (c - j)[:, None]; return (a[i, j] * (1 - g) + a[i, j + 1] * g) * (1 - f) + (a[i + 1, j] * (1 - g) + a[i + 1, j + 1] * g) * f
def soft(a, w): d = np.maximum(blur(w, 1), 1e-4); return np.dstack([blur(a[..., i] * w, 1) / d for i in range(3)])
K = np.ones_like(C); own = {v: X[v].copy() for v in X}        # where the vertex stands in the render (its sheet place may differ by the residual shift)
off = {"front": (1, 0), "back": (-1, 0), "side": (0, 1), "left": (0, 1)}
for v, (a, b) in off.items(): own[v] = np.stack([S[v].cx + (V[:, 0] * a + V[:, 1] * b) * S[v].sc, S[v].rb + V[:, 2] * S[v].sc], 1)
write(C); print(f"{P} built {time.time() - t0:.0f}s", flush=True)
for it in range(ROUNDS + 1):
    G = np.zeros_like(C); w = np.zeros(len(C)); line = []
    for v in ("front", "back", "side", "left"):
        r = shot(v); al = r[..., 3] > .98; R = soft(np.clip(r[..., :3], 0, 1) ** 2.2, al.astype(np.float32)); ink = inside[v]; tg = soft(np.clip(S[v].px, 0, 1) ** 2.2, ink.astype(np.float32)); ok = ink & al; d = np.abs(tg ** (1 / 2.2) - R ** (1 / 2.2)).mean(2)[ok]; line.append(f"{v} {d.mean():.4f}/{100 * (d > .15).mean():.1f}%")
        if it < ROUNDS:
            q = W[v] > .02; a, b = samp(tg, X[v][q]), samp(R, own[v][q]); good = (samp(al[..., None].astype(np.float32), own[v][q])[:, 0] > .9) & (samp(ink[..., None].astype(np.float32), X[v][q])[:, 0] > .9); g = np.log(np.clip((a + .004) / (b + .004), .35, 2.2)); ww = W[v][q] * good; G[q] += (g * ww[:, None]).astype(np.float32); w[q] += ww
    print("CAL", P, it, "mean / over .15:", " | ".join(line), f" {time.time() - t0:.0f}s", flush=True)
    if it == ROUNDS: break
    k = np.exp(G / np.maximum(w, .15)[:, None]); K = np.clip(K * k, .12, 3.0); hidden = w < .05; K[hidden] = np.median(K[~hidden]); write(np.clip(C * K, 0.0004, 1.0))
C = np.clip(C * K, 0.0004, 1.0); np.savez(W_("final.npz"), col=C.astype(np.float32)); print("albedo median", np.median(C, 0).round(3), "at the limit", (C.max(1) > .999).mean().round(3), flush=True)
def glow(C):
    """bishop: every blade stone's lower point glows bright pink with a whitish heart (user, 12-17: brighter than the sheet)"""
    import fit
    K, cl = D["K"], D["C"] == fit.CLS.index("amethyst"); out = C.copy()
    for lab in (900, 901):
        q = np.nonzero((K == lab) & (np.abs(V[:, 0]) < .0012))[0]; q = q[np.argsort(V[q, 2])]; z, a = V[q, 2], cl[q]; b = np.arange(z.min(), z.max(), .001); on = np.array([a[(z >= t) & (z < t + .001)].mean() > .5 if ((z >= t) & (z < t + .001)).any() else False for t in b]); e = np.nonzero(np.diff(np.r_[0, on.astype(int), 0]))[0].reshape(-1, 2)
        for i, j in e:
            if j - i < 14 or not .53 < b[i] < .85: continue      # the five stones between the chevrons
            lo = b[i]; s = np.nonzero((K == lab) & cl & (V[:, 2] > lo - .002) & (V[:, 2] < lo + .05) & (np.abs(V[:, 0]) < .0195))[0]; u = V[s, 2] - lo; g = np.clip(1 - np.maximum(u - .005, 0) / .032, 0, 1) ** 1.2 * np.exp(-(V[s, 0] / .015) ** 2); c = np.array([.88, .06, 1.0]) + (np.array([1.0, .80, 1.0]) - np.array([.88, .06, 1.0])) * np.clip((g - .5) / .5, 0, 1)[:, None]
            out[s] = out[s] * (1 - g[:, None]) + c * g[:, None]; print(f"  glow at z {lo:.3f} on {lab}")
    return out.astype(np.float32)
if P == "Bishop": C = glow(C)
write(C)
low = float(to_hand(P, V[:, 2] + (Q["N"] * Q["G"][:, None])[:, 2]).min())
def foot(z): return z - low * np.clip((.02 - z) / (.02 - low), 0, 1)      # the pommel's lowest point stands at 0 exactly
for o, ix in objs: co = V[ix] + Q["N"][ix] * Q["G"][ix][:, None]; co[:, 2] = foot(to_hand(P, co[:, 2])); o.data.vertices.foreach_set("co", co.astype(np.float32).ravel()); o.data.update()
sc["grip_low"] = HAND[P][1]
if len(A) > 2: os.makedirs(A[2], exist_ok=True)
for v in A[3:]:
    if v in S and v != "left": save(os.path.join(A[2], f"{P}_{v}.png"), view.on_sheet(cam, S[v], (0, 0), 24))
    else: save(os.path.join(A[2], f"{P}_{v}.png"), view.render(cam, v, 1100, 1800, 1.06, (0, 0, .5), 24))
for o in [o for o in bpy.data.objects if o.type != 'MESH']: bpy.data.objects.remove(o)
bpy.ops.wm.save_as_mainfile(filepath=W_("painted.blend"), compress=True); print(f"{P} saved {time.time() - t0:.0f}s", flush=True)

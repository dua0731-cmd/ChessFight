# Sword skins Set1, the Blender half: the numpy model becomes meshes with one material, its colours are brought to the sheets
# (render from the front / back / right, compare with the sheet, divide out what the light added), pictures, numbers, .blend.
import bpy, os, time
import numpy as np
from field import *
from sheet import background, save, HERE
import view, score
enc = lambda x: np.where(x <= .0031308, x * 12.92, 1.055 * np.maximum(x, 1e-9) ** (1 / 2.4) - .055)
lin = lambda x: np.where(x <= .04045, x / 12.92, ((np.maximum(x, 0) + .055) / 1.055) ** 2.4)
VIEWS = {"F": "f", "B": "b", "S": "s", "L": "l"}

def image(name, a, data=False):
    h, w = a.shape[:2]; im = bpy.data.images.new(name, w, h, alpha=False, float_buffer=False); im.colorspace_settings.name = "Non-Color" if data else "sRGB"
    p = np.ones((h, w, 4), np.float32); p[..., :3] = np.clip(a[::-1], 0, 1); im.pixels.foreach_set(p.ravel()); im.update(); im.pack(); return im

def material(name, col, cls):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; N, Lk = nt.nodes, nt.links; b = next(n for n in N if n.type == 'BSDF_PRINCIPLED'); sock = lambda q, i: next(x for x in list(q.inputs) + list(q.outputs) if x.identifier == i)
    def mth(op, x, y=None, z=None, name=None):
        n = N.new("ShaderNodeMath"); n.operation = op
        if name: n.name = n.label = name
        for i, v in enumerate((x, y, z)):
            if v is None: continue
            if isinstance(v, (int, float)): n.inputs[i].default_value = v
            else: Lk.new(v, n.inputs[i])
        return n.outputs[0]
    def mix(f, x, y, name=None):
        n = N.new("ShaderNodeMix"); n.data_type = 'RGBA'
        if name: n.name = n.label = name
        Lk.new(f, sock(n, "Factor_Float")); Lk.new(x, sock(n, "A_Color")); Lk.new(y, sock(n, "B_Color")); return sock(n, "Result_Color")
    def tex(im, uv, label):
        u = N.new("ShaderNodeUVMap"); u.uv_map = uv; t = N.new("ShaderNodeTexImage"); t.image = im; t.extension = 'EXTEND'; t.label = label; Lk.new(u.outputs[0], t.inputs["Vector"]); return t.outputs["Color"]
    def attr(k): n = N.new("ShaderNodeAttribute"); n.attribute_name = k; return n
    def xyz(v): n = N.new("ShaderNodeSeparateXYZ"); Lk.new(v, n.inputs[0]); return n.outputs
    a, c, d = attr("skinw_a"), attr("skinw_b"), attr("skinw_c"); t_, side, wr = xyz(c.outputs["Color"]); wm, ws = a.outputs["Alpha"], c.outputs["Alpha"]; ax = xyz(d.outputs["Vector"]); nor = xyz(N.new("ShaderNodeNewGeometry").outputs["Normal"])
    f = mth('ABSOLUTE', mth('ADD', mth('MULTIPLY', nor[0], ax[0]), mth('MULTIPLY', nor[1], mth('SUBTRACT', 1.0, ax[0])))); r = N.new("ShaderNodeMapRange"); r.interpolation_type = 'SMOOTHSTEP'; Lk.new(f, r.inputs["Value"]); r.inputs["From Min"].default_value = .22; r.inputs["From Max"].default_value = .50
    off = mth('MULTIPLY', ax[2], mth('SUBTRACT', 1.0, r.outputs["Result"])); w = mth('MAXIMUM', mth('MULTIPLY', off, mth('SUBTRACT', 1.0, side)), ax[1]); s = mth('ADD', mth('MULTIPLY', off, side), mth('MULTIPLY', mth('SUBTRACT', 1.0, ax[2]), t_)); s = mth('MINIMUM', mth('DIVIDE', s, mth('MAXIMUM', mth('SUBTRACT', 1.0, w), 1e-4)), 1.0)
    col = mix(w, mix(s, tex(col, "sheet", "albedo"), tex(col, "side", "albedo")), a.outputs["Color"], "OUT_ALB"); q = N.new("ShaderNodeSeparateColor"); Lk.new(mix(s, tex(cls, "sheet", "class"), tex(cls, "side", "class")), q.inputs[0])
    ler = lambda x, y, n=None: mth('ADD', mth('MULTIPLY', x, mth('SUBTRACT', 1.0, w)), mth('MULTIPLY', y, w), name=n); Lk.new(col, b.inputs["Base Color"]); Lk.new(ler(q.outputs[0], wm, "OUT_MET"), b.inputs["Metallic"]); Lk.new(ler(q.outputs[1], wr, "OUT_RGH"), b.inputs["Roughness"]); Lk.new(ler(q.outputs[2], ws, "OUT_SPC"), b.inputs["Specular IOR Level"]); return m

def swap(m, im):
    old = set()
    for n in m.node_tree.nodes:
        if n.type == 'TEX_IMAGE' and n.label == "albedo": old.add(n.image); n.image = im
    for o in old:
        if o is not im: bpy.data.images.remove(o)

def objects(P, M, mat):
    S = M.S; out = []
    for p in M.parts:
        V, Q = p["V"], p["Q"]; used = np.unique(Q); ix = np.full(len(V), -1); ix[used] = np.arange(len(used)); Q = ix[Q]; V = V[used]; n = len(V)
        co = np.stack([(V[:, 0] - S.axis) / S.sc, V[:, 1] / S.sc, (S.foot - V[:, 2]) / S.sc], 1).astype(np.float32); me = bpy.data.meshes.new(f"{P}_{p['name']}"); me.vertices.add(n); me.vertices.foreach_set("co", co.ravel()); me.loops.add(4 * len(Q)); me.loops.foreach_set("vertex_index", Q.ravel().astype(np.int32)); me.polygons.add(len(Q)); me.polygons.foreach_set("loop_start", np.arange(0, 4 * len(Q), 4, dtype=np.int32)); me.update(calc_edges=True)
        for k, uv in (("sheet", p["uv1"]), ("side", p["uv2"])): me.uv_layers.new(name=k).data.foreach_set("uv", uv[used][Q.ravel()].astype(np.float32).ravel())
        for k, a in (("skinw_a", np.c_[p["wc"], p["wm"]]), ("skinw_b", np.c_[p["t"], p["side"], p["wr"], p["ws"]])): me.attributes.new(k, 'FLOAT_COLOR', 'POINT').data.foreach_set("color", a[used].astype(np.float32).ravel())
        me.attributes.new("skinw_c", 'FLOAT_VECTOR', 'POINT').data.foreach_set("vector", np.c_[p["ax"], p["plain"], p["flat"]][used].astype(np.float32).ravel()); me.shade_smooth(); me.materials.append(mat); ob = bpy.data.objects.new(me.name, me); bpy.context.scene.collection.objects.link(ob); out.append(ob)
    return out

def paint(P, m, S, M, cov, K, passes=3, final=True):
    """m: the piece's module; everything after the numpy model"""
    t0 = time.time(); bpy.ops.wm.read_factory_settings(use_empty=True); cam = view.studio(); holes = getattr(m, "HOLES", {}); tmp = os.path.join(S.work, "shot.png"); T, ink = {}, {}
    for k in M.off:
        I = getattr(S, k); bg = background(I, .93, holes.get(k, ())); bg[S.foot + 1:] = True; ink[k] = edt(~bg, 4) > 1.2; T[k] = lin(spread(I, edt(~bg, 4) > 1.6, 14)).astype(np.float32)
    A = {k: T[k].copy() for k in T}; G = {k: np.ones_like(T[k]) for k in T}; cls = image(f"{P}_class", M.atlas({k: K[k] @ M.mats for k in M.off}), True); mat = material(f"{P}_Skin", image(f"{P}_albedo", enc(M.atlas(A))), cls); objects(P, M, mat); print("meshes %.0fs" % (time.time() - t0), "quads", M.quads()); wide = getattr(m, "GAIN", (.35, 1.8, .08, 1.7))
    for i in range(passes):
        for k, d in VIEWS.items():
            if k not in M.off: continue
            C, a = view.on_sheet(cam, S, d, tmp, 8); ok = ink[k] & (a > .98); w = np.maximum(blur(ok.astype(np.float32), 1), 1e-4)[..., None]; sm = lambda q: np.dstack([blur(q[..., j] * ok, 1) for j in range(3)]) / w
            g = np.clip((sm(T[k]) + .004) / (sm(lin(C)) + .004), wide[0], wide[1]); G[k] = np.clip(spread(np.where(ok[..., None], G[k] * g, 1), ok, 16), wide[2], wide[3]); G[k] = np.where((edt(~ok, 18) >= 17)[..., None], 1, G[k])
        A = {k: np.clip(T[k] * G[k], 0, 1) for k in T}; swap(mat, image(f"{P}_albedo", enc(M.atlas(A))))
    out = {}; shots = {}
    for k, d in VIEWS.items():
        if k in M.off and k != "L": shots[k] = view.on_sheet(cam, S, d, tmp, 16); out[d] = score.score(S, d, *shots[k], holes=holes.get(k, ()), skip=getattr(m, "SKIP", {}).get(k)); print(score.line(P, d, out[d])); print("     worst " + score.worst(S, d, *shots[k], holes=holes.get(k, ())))
    np.savez(os.path.join(S.work, "shots.npz"), **{k: np.round(np.clip(np.dstack(v), 0, 1) * 255).astype(np.uint8) for k, v in shots.items()}); print("painted %.0fs" % (time.time() - t0)); check(P, m, S, cam, shots, tmp)
    if final:
        bpy.context.scene.render.film_transparent = True; f = os.path.join(HERE, P, f"{P.lower()}_skin_painted.blend"); bpy.context.preferences.filepaths.save_version = 0; bpy.ops.wm.save_as_mainfile(filepath=f, compress=True); print("saved", f, round(os.path.getsize(f) / 1e6, 1), "MB")
    print("all %.0fs" % (time.time() - t0)); return out

def resize(a, H):
    """picture brought to H rows (area average down, bilinear up)"""
    h, w = a.shape[:2]; W = max(1, round(w * H / h)); n = max(1, int(np.ceil(h / H))); y = (np.arange(H * n) + .5) * h / (H * n); x = (np.arange(W * n) + .5) * w / (W * n); X, Y = np.meshgrid(x, y); q = samp(a, X, Y); return q.reshape(H, n, W, n, 3).mean((1, 3))
def row(cells, H, gap=10): return np.concatenate([np.pad(resize(c, H), ((0, 0), (0, gap), (0, 0)), constant_values=1) for c in cells], 1)
def check(P, m, S, cam, shots, tmp):
    """check/full, blade, hilt: sheet and model by turns for the front, back and side; angle: from the front right and the back left"""
    d = os.path.join(HERE, P, "check"); os.makedirs(d, exist_ok=True); z = getattr(m, "CHECK", dict(half=230, side=64, hilt=880, bh=64)); ax = {"F": S.axis, "B": S.axis, "S": S.sx}; ed = lambda k, h: (int(round(ax[k] - h)), int(round(ax[k] + h)))
    for name, r0, r1, hw in (("full", S.tip - 12, S.foot + 14, z["half"]), ("blade", S.tip - 6, z["hilt"], z["bh"]), ("hilt", z["hilt"], S.foot + 12, z["half"])):
        r0, r1 = max(r0, 0), min(r1, S.h); cells = []
        for k in shots: a, b = ed(k, hw if k != "S" else z["side"]); cells += [getattr(S, k)[r0:r1, a:b], shots[k][0][r0:r1, a:b]]
        save(os.path.join(d, name + ".png"), row(cells, 1000))
    c = lambda d_, a, b, w: view.over(view.shot(cam, d_, (0, (a + b) / 2), b - a, (1000, int(1000 * w / (b - a))), tmp, 16)); hz = (S.foot - z["hilt"]) / S.sc; w = z["half"] * 1.9 / S.sc
    save(os.path.join(d, "angle.png"), np.concatenate([c("q", -.02, 1.02, w), c("q", -.03, hz + .06, w), c("p", -.03, hz + .06, w), c("l", -.02, hz + .02, .13)], 1))

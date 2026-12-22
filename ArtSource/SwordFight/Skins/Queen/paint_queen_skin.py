# SUPERSEDED 2026-12-22 by ../paint_skin.py (-- Queen), which cuts the queen from its sheets; running this file would write the old
# Tripo version over queen_skin_painted.blend. Kept for reference.
# Queen sword skin "Constellation Strike": paint the Tripo parts (queen_skin_A_tripo.glb) by part.
# Run: blender -b --python paint_queen_skin.py   -> queen_skin_painted.blend + preview renders
import bpy, bmesh, math, mathutils, os
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=os.path.join(HERE, "queen_skin_A_tripo.glb"))
ms = [o for o in bpy.data.objects if o.type == 'MESH']
for o in ms:
    mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw
for o in [o for o in bpy.data.objects if o.type != 'MESH']: bpy.data.objects.remove(o)
for o in ms:
    o.data.transform(o.matrix_world); o.matrix_world = mathutils.Matrix()

def mat(name, rgb, metal, rough):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Metallic"].default_value = metal; b.inputs["Roughness"].default_value = rough
    return m
M = {
    "silver":   mat("Silver",   (0.80, 0.82, 0.86), 1.0, 0.22),
    "navy":     mat("NavySteel",(0.006, 0.014, 0.070), 0.35, 0.30),
    "grip":     mat("NavyGrip", (0.008, 0.018, 0.065), 0.0, 0.5),     # 12-04: the sheet's grip navy
    "sapphire": mat("Sapphire", (0.010, 0.028, 0.20), 0.15, 0.06),    # 12-04: deep, as on the sheet
    "icegem":   mat("IceGem",   (0.22, 0.55, 0.95), 0.1, 0.06),
}
# 12-05: 37 / 44 are the raised ridge running up the groove above the top star (front / back); the sheet keeps that
# groove navy up to its point, so they are navy too (they read as a crumpled silver blob before).
PART = {"13": "navy", "7": "grip", "34": "sapphire", "31": "sapphire", "45": "icegem", "33": "icegem",
        "37": "navy", "44": "navy"}
for o in ms:
    k = o.name.replace("tripo_part_", "")
    o.data.materials.clear()
    for key in ("silver", "navy", "grip", "sapphire", "icegem"): o.data.materials.append(M[key])
    idx = list(M).index(PART.get(k, "silver"))
    for p in o.data.polygons: p.material_index = idx
for k in ("37", "44"):
    vs = bpy.data.objects["tripo_part_" + k].data.vertices
    print(f"ridge part {k}: z {min(v.co.z for v in vs):.3f}..{max(v.co.z for v in vs):.3f} "
          f"y {min(v.co.y for v in vs):.4f}..{max(v.co.y for v in vs):.4f}")
# 12-04 (user: "시트처럼"; the back sheet shows the pommel gem from behind too): the back gem (33) sits a hair under the
# star body (3), which showed a plain silver dome there; the star body's faces over it take the ice gem, the silver
# bezel round it stays.
_g = bpy.data.objects["tripo_part_45"].data.vertices
_gx = (min(v.co.x for v in _g) + max(v.co.x for v in _g)) / 2; _gz = (min(v.co.z for v in _g) + max(v.co.z for v in _g)) / 2
for p in bpy.data.objects["tripo_part_3"].data.polygons:
    if p.center.y > 0.012 and math.hypot(p.center.x - _gx, p.center.z - _gz) < 0.0135:
        p.material_index = list(M).index("icegem")

def smooth01(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0))); return t * t * (3 - 2 * t)
def blur(me, w, passes):
    # Average the weight along the mesh edges so a boundary is a soft line, not stair steps.
    nbr = [[] for _ in me.vertices]
    for e in me.edges:
        a, b = e.vertices; nbr[a].append(b); nbr[b].append(a)
    for _ in range(passes):
        w = [0.5 * w[i] + 0.5 * (sum(w[j] for j in nbr[i]) / len(nbr[i]) if nbr[i] else w[i]) for i in range(len(w))]
    return w
def finer(me, cuts, face_ok=lambda f: True):
    # Flat cuts (the bake source only: build_queen_skin.py's decimator takes the flat extra vertices back first),
    # so a weight painted per vertex can draw a clean line.
    bm = bmesh.new(); bm.from_mesh(me)
    eds = list({e for f in bm.faces if face_ok(f) for e in f.edges})
    bmesh.ops.subdivide_edges(bm, edges=eds, cuts=cuts, use_grid_fill=True)
    bm.to_mesh(me); bm.free(); me.update()
def put(me, weights, m):
    for aname, vals in weights.items():
        a = me.attributes.new(aname, 'FLOAT', 'POINT')
        for i, val in enumerate(vals): a.data[i].value = val
    me.materials.clear(); me.materials.append(m)
    for p in me.polygons: p.material_index = 0
def blend_mat(name, me, weights, silver, deep, light):
    # One material: silver (weight 0) .. a navy that runs from `deep` to `light` (weight 1), both driven by vertex
    # attributes. build_queen_skin.py bakes it through the BLEND/NAVYGRAD nodes and the silver/navy_deep/navy_light props.
    (wname, gname) = weights
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    def attr(an):
        n = nt.nodes.new("ShaderNodeAttribute"); n.attribute_name = an; return n.outputs["Fac"]
    def mix(nname, fac, a, b):
        n = nt.nodes.new("ShaderNodeMix"); n.data_type = 'RGBA'; n.name = nname
        nt.links.new(fac, next(i for i in n.inputs if i.identifier == "Factor_Float"))
        next(i for i in n.inputs if i.identifier == "A_Color").default_value = (*a, 1)
        next(i for i in n.inputs if i.identifier == "B_Color").default_value = (*b, 1)
        return n
    grad = mix("NAVYGRAD", attr(gname), deep[0], light[0])
    bl = mix("BLEND", attr(wname), silver[0], (0, 0, 0))
    nt.links.new(next(i for i in grad.outputs if i.identifier == "Result_Color"), next(i for i in bl.inputs if i.identifier == "B_Color"))
    nt.links.new(next(i for i in bl.outputs if i.identifier == "Result_Color"), bsdf.inputs["Base Color"])
    # Preview only (the bake writes its own metal/smooth maps): metal and roughness follow the same weight.
    for k, sock in ((1, "Metallic"), (2, "Roughness")):
        mr = nt.nodes.new("ShaderNodeMapRange"); mr.inputs["To Min"].default_value = silver[k]; mr.inputs["To Max"].default_value = light[k]
        nt.links.new(attr(wname), mr.inputs["Value"]); nt.links.new(mr.outputs["Result"], bsdf.inputs[sock])
    m["silver"] = (*silver[0], silver[1], silver[2]); m["navy_deep"] = (*deep[0], deep[1], deep[2]); m["navy_light"] = (*light[0], light[1], light[2])
    put(me, weights, m)
    return m

# The blade shell (part 0) holds both the silver rim and the recessed navy face. 12-04 (user: "색을 좀 더 자연스럽게
# 이어지게"): no hard per-face split any more - a smooth navy weight per vertex (how deep in the recess, how far in from
# the rim, how far above the guard), blurred over the mesh, blends silver into navy; the navy itself runs from a deep
# night blue at the guard to a lighter blue towards the tip.
SILVER = (0.80, 0.82, 0.86); NAVY_DEEP = (0.004, 0.010, 0.055); NAVY_LIGHT = (0.016, 0.040, 0.150)
o = bpy.data.objects["tripo_part_0"]; me = o.data
# 12-05 (user: "칼 끝은 색이 다 안채워져 있어"): towards the tip the recess narrows to a point at z ~0.95 (its rim crests
# close in from +-0.7 of the half width to the middle), where the fixed rim band above left it silver. The shell is cut
# finer there, and above z ~0.86 the navy fills everything inside the crests and below them, so it runs on to the point.
finer(me, 2, lambda f: min(v.co.z for v in f.verts) > 0.84)
BIN = 0.005
bins = {}
for v in me.vertices:
    k = round(v.co.z / BIN); s = bins.setdefault(k, [0.0, 0.0, 0.0])
    s[0] = min(s[0], v.co.x); s[1] = max(s[1], v.co.x); s[2] = max(s[2], abs(v.co.y))
def stats(z):
    k = round(z / BIN); ss = [bins[j] for j in (k - 2, k - 1, k, k + 1, k + 2) if j in bins]
    hw = sum(min(-s[0], s[1]) for s in ss) / len(ss); rim = sum(s[2] for s in ss) / len(ss)
    return hw, rim
P = np.array([v.co[:] for v in me.vertices])
# Crests near the tip, per z bin and face (front y<0 / back y>0): x offset and height of the highest point each side.
KS = list(range(round(0.82 / BIN), round(1.0 / BIN) + 1)); CR = {}
for face in (-1, 1):
    rows = []
    for k in KS:
        X = P[(np.abs(P[:, 2] - k * BIN) < 0.75 * BIN) & (np.sign(P[:, 1]) == face)]
        if len(X) < 4: rows.append(list(rows[-1])); continue
        cx = (X[:, 0].min() + X[:, 0].max()) / 2; hw = (X[:, 0].max() - X[:, 0].min()) / 2
        e = np.linspace(-hw, hw, 41); mid = (e[:-1] + e[1:]) / 2; h = np.abs(X[:, 1]); dx = X[:, 0] - cx
        prof = np.array([h[(dx >= e[i]) & (dx < e[i + 1])].max() if ((dx >= e[i]) & (dx < e[i + 1])).any() else 0 for i in range(40)])
        iL = int(np.argmax(np.where(mid < 0, prof, -1))); iR = int(np.argmax(np.where(mid > 0, prof, -1)))
        rows.append([cx, -mid[iL], mid[iR], prof[iL], prof[iR], hw])
    rows = np.array(rows); sm = rows.copy()
    for i in range(len(KS)): sm[i] = rows[max(0, i - 1):i + 2].mean(axis=0)
    ia = KS.index(round(0.87 / BIN))                          # the crests only close in towards the tip (from z 0.87 on,
    for i in range(ia + 1, len(KS)): sm[i, 1:5] = np.minimum(sm[i, 1:5], sm[i - 1, 1:5])   # clear of the stars below)
    for i in range(ia - 1, -1, -1): sm[i, 1:5] = np.maximum(sm[i, 1:5], sm[i + 1, 1:5])
    sm[:, 1:3] = np.minimum(sm[:, 1:3], 0.75 * sm[:, 5:6])
    CR[face] = sm
    print("tip crests", "front" if face < 0 else "back", " ".join(f"{KS[i]*BIN:.3f}:{sm[i,1]/sm[i,5]:.2f}/{sm[i,2]/sm[i,5]:.2f}" for i in range(0, len(KS), 2)))
def tip_navy(x, y, z):
    t = (z / BIN) - KS[0]; i0 = max(0, min(len(KS) - 2, int(math.floor(t)))); f = max(0.0, min(1.0, t - i0))
    r = CR[-1 if y < 0 else 1]; cx, cL, cR, hL, hR, _ = (1 - f) * r[i0] + f * r[i0 + 1]
    c, h = (cL, hL) if x < cx else (cR, hR)
    return smooth01(-0.0004, 0.0008, c - abs(x - cx)) * smooth01(0.0003, 0.0015, h - abs(y))
w = []; wt = []; along = []
for v in me.vertices:
    x, y, z = v.co
    hw, rim = stats(z)
    wd = smooth01(0.0004, 0.0025, rim - abs(y))            # down in the recess, not up on the rim
    wx = smooth01(0.000, 0.007, (hw - 0.010) - abs(x))      # inside the rim band
    wz = smooth01(0.400, 0.440, z) * smooth01(0.975, 0.930, z)  # above the guard, short of the tip
    w.append(wd * wx * wz); wt.append(tip_navy(x, y, z) if z > 0.82 else 0.0); along.append(smooth01(0.43, 0.93, z))
w = blur(me, w, 8); wt = blur(me, wt, 2)
w = [(1 - smooth01(0.845, 0.875, v.co.z)) * a + smooth01(0.845, 0.875, v.co.z) * b for v, a, b in zip(me.vertices, w, wt)]
blend_mat("BladeBlend", me, {"navyw": w, "along": along}, (SILVER, 1.0, 0.22), (NAVY_DEEP, 0.35, 0.30), (NAVY_LIGHT, 0.35, 0.30))
# The thin navy core plate behind the shell (part 13) and the ridge above the top star: the light end of the gradient.
next(n for n in M["navy"].node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (*NAVY_LIGHT, 1)
print("blade navy weight: vertices", len(w), "fully navy", sum(1 for x in w if x > 0.95),
      "above z 0.90", sum(1 for v, x in zip(me.vertices, w) if x > 0.95 and v.co.z > 0.90))

# The grip (part 7) is navy wrap with a raised silver wire. 12-05 (user: "손잡이 부분 뭔가 찢어져 보여"): the wire was
# picked face by face, so its edges followed Tripo's ragged triangles. Now it is found as a shape - the raised ridge is a
# 3-start helix; the fitted helix is nudged per strand to follow the real ridge - and painted as an even band on a finer
# copy of the grip. The wrap next to the wire is a little darker, like the creases on the sheet.
o = bpy.data.objects["tripo_part_7"]; me = o.data
V = np.array([v.co[:] for v in me.vertices]); z = V[:, 2]
zs_ = np.arange(z.min(), z.max(), 0.003); cxs = []; cys = []
for z0 in zs_:                                     # grip axis: a circle per short slab, smoothed as a quadratic in z
    X = V[(z >= z0 - 0.004) & (z < z0 + 0.007)]
    c = np.linalg.lstsq(np.c_[2 * X[:, 0], 2 * X[:, 1], np.ones(len(X))], X[:, 0] ** 2 + X[:, 1] ** 2, rcond=None)[0]
    cxs.append(c[0]); cys.append(c[1])
PX = np.polyfit(zs_ + 0.0015, cxs, 2); PY = np.polyfit(zs_ + 0.0015, cys, 2)
def polar(Q):
    cx = np.polyval(PX, Q[:, 2]); cy = np.polyval(PY, Q[:, 2])
    return np.hypot(Q[:, 0] - cx, Q[:, 1] - cy), np.arctan2(Q[:, 0] - cx, -(Q[:, 1] - cy))
r, th = polar(V)
d = r - np.array([np.median(r[np.abs(z - zz) < 0.005]) for zz in z])     # height over the wrap
cand = d > 0.0015
best = (0.0, 1, 0.1, 0.0)
for n_ in range(1, 6):                             # n strands, lead L: n*(theta - 2 pi z / L) is alike on every strand
    for L_ in np.r_[np.linspace(-0.25, -0.02, 1151), np.linspace(0.02, 0.25, 1151)]:
        e = np.mean(np.exp(1j * n_ * (th[cand] - 2 * math.pi * z[cand] / L_)))
        if abs(e) > best[0]: best = (abs(e), n_, L_, float(np.angle(e)))
_, NS, LEAD, A0 = best; SEP = abs(LEAD) / NS
print(f"grip wire: {NS} strands, lead {LEAD:.4f}, spacing {SEP:.4f}, fit {best[0]:.2f}")
wrap = lambda a: (a + math.pi) % (2 * math.pi) - math.pi
def strand_z(s, T): return LEAD * (T - (2 * math.pi * s + A0) / NS) / (2 * math.pi)
STEP = math.radians(4); zmin, zmax = z.min(), z.max(); TAB = []
for s in range(NS):                                # per strand: where the real ridge sits against the fitted line
    T0 = 2 * math.pi * (zmin - SEP) / LEAD + (2 * math.pi * s + A0) / NS; T1 = 2 * math.pi * (zmax + SEP) / LEAD + (2 * math.pi * s + A0) / NS
    Ts = np.arange(min(T0, T1), max(T0, T1), STEP); off = np.full(len(Ts), np.nan)
    for i, T in enumerate(Ts):
        z0 = strand_z(s, T)
        if not (zmin + 0.003 < z0 < zmax - 0.003): continue
        m = (np.abs(wrap(th - wrap(T))) < math.radians(7)) & (np.abs(z - z0) < 0.45 * SEP)
        if m.sum() < 6: continue
        dzv = z[m] - z0; dv = d[m]; bins_ = np.arange(-0.45 * SEP, 0.45 * SEP, 0.001)
        prof = np.array([dv[(dzv >= b) & (dzv < b + 0.001)].max() if ((dzv >= b) & (dzv < b + 0.001)).any() else -1 for b in bins_])
        c = bins_[np.convolve(prof, np.ones(3) / 3, 'same').argmax()] + 0.0005
        mm = np.abs(dzv - c) < 0.004; wg = np.maximum(dv[mm] - 0.0005, 0)
        if wg.sum() > 0: off[i] = np.sum(wg * dzv[mm]) / wg.sum()
    ok = ~np.isnan(off); sm = np.interp(Ts, Ts[ok], off[ok])
    for _ in range(2):
        sm = np.array([sm[np.abs(Ts - T) <= math.radians(24)].mean() for T in Ts])
    TAB.append((Ts, sm))
def wire_dz(Q):
    rr, tt = polar(Q); zz = Q[:, 2]; best_ = np.full(len(zz), 1.0)
    for s in range(NS):
        Ts, sm = TAB[s]
        T = tt + 2 * math.pi * np.round((2 * math.pi * zz / LEAD + (2 * math.pi * s + A0) / NS - tt) / (2 * math.pi))
        dz = zz - strand_z(s, T) - np.interp(T, Ts, sm); best_ = np.where(np.abs(dz) < np.abs(best_), dz, best_)
    return np.abs(best_)
finer(me, 2)
dz = wire_dz(np.array([v.co[:] for v in me.vertices]))
GRIP = (0.008, 0.018, 0.065); GRIP_DEEP = tuple(c * 0.6 for c in GRIP)
gm = blend_mat("GripBlend", me, {"gripnavy": [smooth01(0.0020, 0.0027, x) for x in dz], "gripmid": [smooth01(0.0028, 0.0075, x) for x in dz]},
               (SILVER, 1.0, 0.22), (GRIP_DEEP, 0.0, 0.5), (GRIP, 0.0, 0.5))
print("grip: vertices", len(dz), "on the wire", int((dz < 0.0020).sum()))
# 12-05 (user: "여기도 텍스쳐가 안깨끗해", where the grip meets the collars): the collars (6 top, 5 bottom) end towards the
# grip in a lip of ragged Tripo spikes lying on the wrap - the same in the full-detail model, so not a bake fault. Past the
# collar band (a straight line, measured: the full ring stops at z ~0.2635 / ~0.148) the lip takes the grip's paint - navy,
# the wire running on through it - so the silver ends on the band's edge.
for k, cut, below in (("6", 0.2630, True), ("5", 0.1480, False)):
    me = bpy.data.objects["tripo_part_" + k].data
    if below: finer(me, 2, lambda f: min(v.co.z for v in f.verts) < cut + 0.002)
    else: finer(me, 2, lambda f: max(v.co.z for v in f.verts) > cut - 0.002)
    Q = np.array([v.co[:] for v in me.vertices]); dzc = wire_dz(Q)
    lip = (1 - np.array([smooth01(cut - 0.0004, cut + 0.0004, q) for q in Q[:, 2]])) if below else \
          np.array([smooth01(cut - 0.0004, cut + 0.0004, q) for q in Q[:, 2]])
    put(me, {"gripnavy": [l * smooth01(0.0020, 0.0027, x) for l, x in zip(lip, dzc)],
             "gripmid": [smooth01(0.0028, 0.0075, x) for x in dzc]}, gm)
    print(f"collar {k}: lip vertices {int((lip > 0.5).sum())} of {len(Q)}")
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "queen_skin_painted.blend"))

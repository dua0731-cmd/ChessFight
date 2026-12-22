# Sword skins Set2 (12-16 picks): paint the Tripo parts (<Piece>/<piece>_skin2_tripo.fbx, part segmentation on, no
# texture) part by part after the concept sheets (<Piece>/Tripo/<stem>_front.png / _back.png).
# Run: blender -b --python paint_skin2.py -- <King|Queen|Rook|Bishop|Knight>   -> <Piece>/<piece>_skin2_painted.blend
#
# Same method as Set1 (../paint_skin.py, left untouched because the Set1 models are built from it): every material
# ends in OUT_ALB / OUT_MET / OUT_RGH for the bake; where one Tripo part holds two colours the change is a blurred
# per-vertex weight, never a hard split; glaze, stone and gems carry a soft noise and carved metal a crevice shade.
# Part numbers were read off tools/part_map.py's labelled renders (<Piece>/partmap/label_*.png) next to the sheets,
# with the colour each part's visible surface lands on in the sheets (<Piece>/partmap/parts.tsv).
import bpy, math, mathutils, os, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
PIECE = sys.argv[sys.argv.index("--") + 1]
L = PIECE.lower()
SRC = {"Queen": f"{L}_skin2_tripo_fixed.fbx"}.get(PIECE, f"{L}_skin2_tripo.fbx")

def smooth01(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0))); return t * t * (3 - 2 * t)
def mat(rgb, metal, rough, **kw): return dict(rgb=rgb, metal=metal, rough=rough, **kw)
def parts(s): return s.split()

def objs(): return [o for o in bpy.data.objects if o.type == 'MESH']
def key(o): return o.name.replace("tripo_part_", "")
def obj(k): return bpy.data.objects["tripo_part_" + k]
def verts(k):
    me = obj(k).data; A = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", A); return A.reshape(-1, 3)

def grip_axis(ks, z0, z1):
    """Centre (x, y) of the grip: a circle fitted to the listed parts' vertices between z0 and z1."""
    V = np.vstack([verts(k) for k in ks]); X = V[(V[:, 2] > z0) & (V[:, 2] < z1)]
    A = np.c_[2 * X[:, 0], 2 * X[:, 1], np.ones(len(X))]
    gx, gy = np.linalg.lstsq(A, X[:, 0] ** 2 + X[:, 1] ** 2, rcond=None)[0][:2]
    return float(gx), float(gy)

def ring_profile(k, ax, step=0.001):
    """A turned part's outer radius per height: (z bins, radius at the 95th percentile)."""
    V = verts(k); r = np.hypot(V[:, 0] - ax[0], V[:, 1] - ax[1])
    zb = np.arange(V[:, 2].min(), V[:, 2].max() + step, step); R = np.full(len(zb), np.nan)
    for i, z in enumerate(zb):
        m = np.abs(V[:, 2] - z) < step
        if m.sum() > 8: R[i] = np.percentile(r[m], 95)
    ok = ~np.isnan(R); return zb[ok], R[ok]

def lathe(k, ax, r_in, nseg=96, step=0.0005):
    """Turn a ring anew: Tripo's turned rings are lumpy, and their small facets flash in the light like flecks. The
    part's outer radius per height (smoothed) is revolved round the grip's axis, closed in to r_in at both ends."""
    zb, R = ring_profile(k, ax, step)
    for _ in range(3): R[1:-1] = (R[:-2] + 2 * R[1:-1] + R[2:]) / 4
    prof = [(r_in, zb[0])] + list(zip(R, zb)) + [(r_in, zb[-1])]
    vs, fs = [], []
    for r, z in prof:
        for s in range(nseg):
            a = 2 * math.pi * s / nseg; vs.append((ax[0] + r * math.cos(a), ax[1] + r * math.sin(a), z))
    for i in range(len(prof) - 1):
        for s in range(nseg):
            t = (s + 1) % nseg; fs.append((i * nseg + s, i * nseg + t, (i + 1) * nseg + t, (i + 1) * nseg + s))
    me = bpy.data.meshes.new(f"lathe_{k}"); me.from_pydata(vs, [], fs); me.shade_smooth(); me.validate(); me.update()
    old = obj(k).data; obj(k).data = me; bpy.data.meshes.remove(old)

def taubin(k, n=30, lam=0.5, mu=-0.53):
    """Smooth Tripo's lumps off a part without shrinking it (Taubin: a smoothing step, then a slight inflating one)."""
    me = obj(k).data; V = verts(k)
    E = np.empty(len(me.edges) * 2, np.int64); me.edges.foreach_get("vertices", E); E = E.reshape(-1, 2)
    deg = np.maximum(np.bincount(E.ravel(), minlength=len(V)), 1).astype(np.float64)[:, None]
    for _ in range(n):
        for f in (lam, mu):
            S = np.zeros_like(V); np.add.at(S, E[:, 0], V[E[:, 1]]); np.add.at(S, E[:, 1], V[E[:, 0]])
            V = V + f * (S / deg - V)
    me.vertices.foreach_set("co", V.ravel()); me.update()

def along_z(k, z_lo, z_hi, win=0.02, r=0.0012):
    """A straight bar running up the blade keeps one cross-section along its length; Tripo's wobbles. Each vertex
    between z_lo and z_hi takes the mean x / y of the vertices at the same place in the cross-section within +-win
    along the bar (a neighbourhood squashed along z), fading out over 0.01 at both ends so the ornaments there keep
    their shape."""
    from mathutils.kdtree import KDTree
    me = obj(k).data; V = verts(k); zs = r / win
    kd = KDTree(len(V))
    for i, v in enumerate(V): kd.insert((v[0], v[1], v[2] * zs), i)
    kd.balance()
    N = V.copy()
    for i, v in enumerate(V):
        f = smooth01(z_lo, z_lo + 0.01, v[2]) * (1 - smooth01(z_hi - 0.01, z_hi, v[2]))
        if f <= 0: continue
        nb = kd.find_range((v[0], v[1], v[2] * zs), r)
        if len(nb) < 3: continue
        ids = [j for _, j, _ in nb]; w = np.array([np.exp(-2 * (d / r) ** 2) for _, _, d in nb])
        N[i, :2] = (1 - f) * V[i, :2] + f * (w[:, None] * V[ids, :2]).sum(0) / w.sum()
    me.vertices.foreach_set("co", N.ravel()); me.update()

def necks(k, ax, frac=0.55):
    """Heights where a turned part narrows between its rings: the runs of bins whose radius stays under
    min + frac * (max - min). Returns [(z_low, z_high), ...] from the bottom up."""
    zb, R = ring_profile(k, ax); thr = R.min() + frac * (R.max() - R.min())
    low = R < thr; runs = []; i = 0
    while i < len(zb):
        if low[i]:
            j = i
            while j + 1 < len(zb) and low[j + 1]: j += 1
            runs.append((float(zb[i]), float(zb[j]))); i = j + 1
        else: i += 1
    print(f"NECKS {k}: r {R.min():.4f}..{R.max():.4f} runs " + " ".join(f"{a:.4f}-{b:.4f}" for a, b in runs))
    return runs

def box_blur(a, passes):
    for _ in range(passes):
        a = (4 * a + np.roll(a, 1, 0) + np.roll(a, -1, 0) + np.roll(a, 1, 1) + np.roll(a, -1, 1)) / 8.0
    return a
def erode(m): return m & np.roll(m, 1, 0) & np.roll(m, -1, 0) & np.roll(m, 1, 1) & np.roll(m, -1, 1)
def dilate(m): return m | np.roll(m, 1, 0) | np.roll(m, -1, 0) | np.roll(m, 1, 1) | np.roll(m, -1, 1)

def sheet_relief(stem, side, panel_k, name, z_min, z_max, z_foot=0.525, H=0.0135, D=12, SS=2, widen=True):
    """The white relief the sheet draws on a cobalt blade panel, as a mesh on the model's panel (part panel_k).
    The shape is the sheet's own: inside the panel (the row's blue extent), whatever is not blue. Height is a rounded
    dome over the distance from the shape's edge (D pixels to full height H), less the sheet's dark carving lines;
    the edge sits 0.6 mm inside the panel so it grows out of it. The picture is laid on the model at the sheet's own
    scale (sword height = picture height), centred on the panel; on the back the picture is mirrored."""
    from mathutils.bvhtree import BVHTree
    im = bpy.data.images.load(os.path.join(HERE, PIECE, "Tripo", f"{stem}_{side}.png")); w, h = im.size
    px = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)[..., :3]; bpy.data.images.remove(im)
    ys = np.nonzero((px.min(axis=2) < 0.93).any(axis=1))[0]; rb, rt = int(ys.min()), int(ys.max()); sc = float(rt - rb)
    blue = (px[..., 2] > 0.40) & (px[..., 2] - px[..., 0] > 0.25)
    lum = px.mean(axis=2)
    r0, r1 = int(rb + z_min * sc), int(rb + z_max * sc)
    cols = [np.nonzero(blue[r])[0] for r in range(int(rb + 0.70 * sc), int(rb + 0.85 * sc))]
    cc = float(np.median([(c.min() + c.max()) / 2 for c in cols if len(c)]))
    shape = np.zeros((h, w), bool)
    for r in range(r0, r1 + 1):
        c = np.nonzero(blue[r])[0]; c = c[np.abs(c - cc) < 0.09 * sc]
        if len(c) < 2: continue
        lo, hi = c.min() + 3, c.max() - 3
        # Near the foot the sheet's silver keystone pokes up between the sprays: only the bright porcelain counts there.
        low = r < rb + z_foot * sc
        shape[r, lo:hi] = ~blue[r, lo:hi] & (lum[r, lo:hi] > (0.75 if low else 0.28))
        if low: shape[r, int(cc - 0.017 * sc):int(cc + 0.017 * sc)] = False     # the keystone itself, between the curls
    shape = dilate(erode(shape))                                   # no single-pixel specks
    # 12-16 (user: "시트처럼 깎아주고 다듬어"): the sheet's sprays are glossy rounded tubes, each frond swelling on its
    # own with a valley where it meets the next. The sheet's shading carries that: bright where a frond's crown faces
    # the light, darker down its sides and in the valleys. So the height is a steep rounded edge (quarter circle over
    # D pixels) times a crown taken from the sheet's brightness, smoothed, worked at SS times the sheet's resolution
    # so the outline and the tubes come out round, not stepped.
    ra, rz = r0 - 8, r1 + 8; ca, cz = int(cc - 0.10 * sc), int(cc + 0.10 * sc)
    sh_c = shape[ra:rz, ca:cz].astype(np.float32); lum_c = lum[ra:rz, ca:cz]
    def up(a): return box_blur(np.kron(a, np.ones((SS, SS), np.float32)), SS)
    keep_in = up(box_blur(sh_c, 2)) > 0.5
    # A smoothed signed distance to an outline (pixels at SS, + inside), and a quarter-circle profile over it that runs
    # on below the panel outside: the relief's foot is where that smooth surface passes through the panel - a smooth
    # curve, where cutting the mesh at the outline's pixels left a stepped wall.
    def signed(mask, n_in, blur):
        d_in = np.zeros(mask.shape, np.float32); m = mask.copy()
        for _ in range(n_in): d_in += m; m = erode(m)
        d_out = np.zeros(mask.shape, np.float32); m = ~mask
        for _ in range(3 * SS): d_out += m; m = erode(m)
        return box_blur(np.where(mask, d_in - 0.5, -(d_out - 0.5)), blur)
    def profile(sd, n):
        t = np.clip(np.abs(sd) / n, 0, 1); return np.sign(sd) * np.sqrt(1 - (1 - t) ** 2)
    sd = signed(keep_in, D * SS, 5 * SS)
    # Along the narrow stems the outline steps a pixel left or right from row to row, and the height followed it in
    # crosswise ribs: the distance is smoothed a little more up and down the blade.
    for _ in range(3 * SS): sd = (2 * sd + np.roll(sd, 1, 0) + np.roll(sd, -1, 0)) / 4
    # The fronds: the sheet's valleys between them are soft darker lines (its brightness under a wide blur of itself).
    # They lower the height smoothly - a soft groove, not a cut (cut out of the shape they left pits) - and the
    # brightness gives each frond a little crown.
    L = np.where(sh_c > 0, lum_c, 0.95)
    valley = box_blur(np.clip(up(np.clip((box_blur(L, 18) - box_blur(L, 7)) * 14, 0, 1) * sh_c), 0, 1), 6 * SS)
    crown = box_blur(np.clip((up(box_blur(lum_c, 6)) - 0.70) / 0.28, 0, 1), 8 * SS)
    p = profile(sd, D * SS)
    prof = np.where(sd > 0, p * (1.0 - 0.50 * valley) * (0.80 + 0.20 * crown), p)
    hgt = box_blur(H * np.maximum(prof, -0.25), 4 * SS)
    keep = sd > -2.5 * SS
    # the model's panel, under every sheet pixel of the relief (rays at the sheet's resolution, then spread)
    V = verts(panel_k); me = obj(panel_k).data; me.calc_loop_triangles()
    T = np.empty(len(me.loop_triangles) * 3, np.int64); me.loop_triangles.foreach_get("vertices", T)
    bvh = BVHTree.FromPolygons(V.tolist(), T.reshape(-1, 3).tolist(), all_triangles=True)
    xc = (V[:, 0].min() + V[:, 0].max()) / 2
    # The model's panel is wider than the sheet's: the sheet's sprays nearly fill theirs, so they are widened by the
    # ratio of the two panels' widths (measured where the sides run straight), the height kept.
    band = (V[:, 2] > 0.60) & (V[:, 2] < 0.82); mw = V[band, 0].max() - V[band, 0].min()
    sw = np.median([(c.max() - c.min()) for c in cols if len(c)]) / sc
    kx = float(np.clip(mw / sw, 1.0, 1.25)) if widen else 1.0
    print(f"RELIEF widen: model panel {mw:.4f}, sheet panel {sw:.4f} -> x {kx:.3f}")
    s = 1.0 if side == "front" else -1.0; out = -1.0 if side == "front" else 1.0
    def xz(R, C): return xc + s * kx * (ca + (C + 0.5) / SS - cc) / sc, (ra + (R + 0.5) / SS - rb) / sc
    base = np.full(sh_c.shape, np.nan, np.float32); miss = 0
    for R, C in zip(*np.nonzero(dilate(dilate(sh_c > 0)))):
        x = xc + s * kx * (ca + C + 0.5 - cc) / sc; z = (ra + R + 0.5 - rb) / sc
        hit = bvh.ray_cast(mathutils.Vector((x, out * 1.0, z)), mathutils.Vector((0, -out, 0)), 3.0)[0]
        if hit is None: miss += 1
        else: base[R, C] = hit.y
    ok = ~np.isnan(base); base = np.where(ok, base, np.nanmedian(base))
    base = box_blur(base, 12)                                      # Tripo's panel is lumpy: only its overall shape
    base2 = up(base); ok2 = np.kron(ok, np.ones((SS, SS), bool))           # the panel's depth, spread smoothly
    idx = -np.ones(keep.shape, np.int64); vs = []
    rr, cs = np.nonzero(keep & ok2)
    for R, C in zip(rr, cs):
        x, z = xz(R, C)
        idx[R, C] = len(vs); vs.append((x, float(base2[R, C]) - out * 0.0002 + out * float(hgt[R, C]), z))
    fs = []
    for R, C in zip(rr, cs):
        if R + 1 >= keep.shape[0] or C + 1 >= keep.shape[1]: continue
        q = (idx[R, C], idx[R, C + 1], idx[R + 1, C + 1], idx[R + 1, C])
        if min(q) >= 0: fs.append(q)                                  # faces outward on both sides (x flips with s)
    mesh = bpy.data.meshes.new(name); mesh.from_pydata(vs, [], fs); mesh.update()
    for p in mesh.polygons: p.use_smooth = True
    mesh.update(); bpy.context.scene.collection.objects.link(bpy.data.objects.new(name, mesh))
    print(f"RELIEF {name} {side}: sheet centre col {cc:.1f}, {int(shape.sum())} px, x{SS}, verts {len(vs)}, faces {len(fs)}, "
          f"missed panel {miss}, panel centre x {xc:.4f}")

def sheet_outline(stem, side, z_from, smooth=6):
    """The blade's outline as the sheet draws it: (z, half width) per sheet row from z_from to the point, at the
    sheet's scale (sword height = picture height), smoothed over a few rows; below z_from (where the guard starts)
    carried on straight down to z 0.40."""
    im = bpy.data.images.load(os.path.join(HERE, PIECE, "Tripo", f"{stem}_{side}.png")); w, h = im.size
    px = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)[..., :3]; bpy.data.images.remove(im)
    ink = (px.min(axis=2) < 0.86)
    ys = np.nonzero(ink.any(axis=1))[0]; rb, rt = int(ys.min()), int(ys.max()); sc = float(rt - rb)
    zs_, ws_ = [], []
    for r in range(int(rb + z_from * sc), rt + 1):
        c = np.nonzero(ink[r])[0]
        if len(c): zs_.append((r - rb) / sc); ws_.append((c.max() - c.min() + 1) / 2 / sc)
    zs_, ws_ = np.array(zs_), np.array(ws_)
    # The sheet's edge steps a whole pixel at a time (0.7 mm on the sword): smoothed hard along the straight sides
    # (sigma 24 rows) and lightly round the point (sigma `smooth`), blended across the shoulder.
    def gsmooth(a, sig):
        n = int(3 * sig); k = np.exp(-0.5 * (np.arange(-n, n + 1) / sig) ** 2); k /= k.sum()
        return np.convolve(np.pad(a, n, mode="edge"), k, mode="valid")
    t_ = np.clip((zs_ - 0.84) / 0.06, 0, 1); f = t_ * t_ * (3 - 2 * t_)
    wsm = (1 - f) * gsmooth(ws_, 24) + f * gsmooth(ws_, smooth)
    wsm = np.minimum.accumulate(wsm)                                   # never wider towards the point
    wsm[-1] = 0.0003
    lo = zs_ < z_from + 0.10; slope = np.polyfit(zs_[lo], wsm[lo], 1)[0]
    zb_ = np.arange(0.40, zs_[0], 0.005)
    return np.r_[zb_, zs_], np.r_[wsm[0] + slope * (zb_ - zs_[0]), wsm]

def rebuild_blade(frame_l, frame_r, panel_f, panel_b, z0, pd, ph, lv, split, zs=None, straight_tip=True, k_sh=0.0005,
                  step=0.0006, outline=None):
    """Tripo's blade (silver frame halves + cobalt panels) is lumpy and its edges zigzag; the sheet draws a clean
    faceted frame round a flat recessed panel. The blade is cut anew on Tripo's outline: the outline is fitted
    (a gently waisted side up to the shoulder, an ogive point above it, rounded where they meet), and the cross-section
    is one profile run along it by distance in from the edge: a thin edge, a long bevel up to a ridge, a short inner
    wall down to the panel. The same four parts are refilled, so the materials and the relief keep their keys.
    pd / ph: the profile (half thickness against distance in from the edge); lv: the distances the mesh's columns
    run along (the profile's corners among them, so its facets stay crisp); faces deeper in than split are the panel.
    zs: the shoulder's height (None: the widest point above 0.75); straight_tip: straight sides to the point, else
    an ogive; k_sh: how round the shoulder is. A panel part that does not exist yet is made."""
    L, R = verts(frame_l), verts(frame_r)
    zt = float(max(L[:, 2].max(), R[:, 2].max()))
    zb, wb = [], []
    for z in np.arange(z0, zt - 0.004, 0.004):
        ml = np.abs(L[:, 2] - z) < 0.002; mr = np.abs(R[:, 2] - z) < 0.002
        if ml.any() and mr.any(): zb.append(z); wb.append((R[mr, 0].max() - L[ml, 0].min()) / 2)
    zb, wb = np.array(zb), np.array(wb)
    band = (L[:, 2] > 0.60) & (L[:, 2] < 0.85)
    xc = float((R[(R[:, 2] > 0.60) & (R[:, 2] < 0.85), 0].max() + L[band, 0].min()) / 2)
    yc = float((L[band, 1].min() + L[band, 1].max()) / 2)
    if zs is None and outline is None: zs = zb[int(np.argmax(np.where(zb > 0.75, wb, 0)))]  # the shoulder: widest point above the waist
    if outline is not None:
        # the outline given (z, half width), e.g. the sheet's own (sheet_outline), in place of Tripo's
        oz, ow = outline; zt = float(oz[-1])
        def W(z): return np.interp(z, oz, ow)
        straight_tip = None
    if outline is None: side_fit = np.polyfit(zb[zb <= zs - 0.004], wb[zb <= zs - 0.004], 3)
    if outline is None: tz = zb[zb >= zs + 0.008]; tt = zt - tz
    if straight_tip is None: pass
    elif straight_tip:
        # straight sides to the point from a crisp shoulder (a smooth min of the two lines rounds it by k_sh)
        tip = float(np.dot(tt, wb[zb >= zs + 0.008]) / np.dot(tt, tt))
        def W(z):
            a = np.polyval(side_fit, z); b = tip * np.maximum(zt - z, 0)
            return np.maximum(-k_sh * np.logaddexp(-a / k_sh, -b / k_sh), 0.0)
    else:
        # an ogive: a cubic in t = zt - z through the point that takes over from the side at zs with the same width
        # and slope (no step, no kink), its last free term fitted to Tripo's point
        Ts = zt - zs; ws = float(np.polyval(side_fit, zs)); ds = -float(np.polyval(np.polyder(side_fit), zs))
        A = np.array([[Ts, Ts ** 2], [1.0, 2 * Ts]])
        def coef(a3): return np.linalg.solve(A, [ws - a3 * Ts ** 3, ds - 3 * a3 * Ts ** 2])
        def curve(a3, t): a1, a2 = coef(a3); return a1 * t + a2 * t * t + a3 * t ** 3
        y0, y1 = curve(0.0, tt), curve(1.0, tt)                      # the curve is linear in a3
        a3 = float(np.dot(y1 - y0, wb[zb >= zs + 0.008] - y0) / max(np.dot(y1 - y0, y1 - y0), 1e-12))
        def W(z):
            t = np.maximum(zt - z, 0)
            return np.maximum(np.where(z <= zs, np.polyval(side_fit, z), curve(a3, t)), 0.0)
    lv = np.asarray(lv)
    NI = 14
    zr = np.append(np.arange(z0, zt - 0.0015, step), zt - 0.0002)
    rows = []                                                                # per row: x offsets (one side, outer->in)
    for z in zr:
        w = max(float(W(z)), 0.0003); dw = (float(W(z + 0.0005)) - float(W(z - 0.0005))) / 0.001
        cs = 1.0 / np.sqrt(1.0 + dw * dw)
        r = lv / (cs * w)
        phi = np.where(r <= 0.95, 1.0 - r, 0.05 * np.exp(-(r - 0.95) / 0.05))     # exact while the row has room
        xf = w * phi
        xi = xf[-1] * (1.0 - np.arange(1, NI + 1) / (NI + 1))
        rows.append((z, w, cs, np.concatenate([xf, xi])))
    nc = len(rows[0][3])
    def H(d): return np.interp(d, pd, ph)
    verts_ = []
    grid = {}
    for i, (z, w, cs, xo) in enumerate(rows):
        xs = np.concatenate([-xo, [0.0], xo[::-1]])                          # left outer .. centre .. right outer
        for j, x in enumerate(xs):
            d = max(0.0, (w - abs(x)) * cs); h = float(H(d))
            for side, sg in (("F", -1), ("B", 1)):
                grid[(side, i, j)] = len(verts_); verts_.append((xc + x, yc + sg * h, z, d))
    ncol = 2 * nc + 1
    faces = {frame_l: [], frame_r: [], panel_f: [], panel_b: []}
    V = np.array(verts_)
    for i in range(len(rows) - 1):
        for j in range(ncol - 1):
            for side in ("F", "B"):
                q = [grid[(side, i, j)], grid[(side, i, j + 1)], grid[(side, i + 1, j + 1)], grid[(side, i + 1, j)]]
                if side == "B": q = q[::-1]
                if V[q, 3].min() > split: key_ = panel_f if side == "F" else panel_b
                else: key_ = frame_l if V[q, 0].mean() < xc else frame_r
                faces[key_].append(q)
        for j, key_ in ((0, frame_l), (ncol - 1, frame_r)):                   # the edge strip, front to back
            q = [grid[("F", i, j)], grid[("B", i, j)], grid[("B", i + 1, j)], grid[("F", i + 1, j)]]
            faces[key_].append(q[::-1] if j == 0 else q)
    for key_, fs in faces.items():
        used = np.unique(np.array(fs).ravel()); remap = {v: n for n, v in enumerate(used)}
        me = bpy.data.meshes.new(f"blade_{key_}")
        me.from_pydata([tuple(V[v, :3]) for v in used], [], [[remap[v] for v in q] for q in fs])
        me.shade_smooth(); me.set_sharp_from_angle(angle=np.radians(28)); me.validate(); me.update()
        if "tripo_part_" + key_ in bpy.data.objects: old = obj(key_).data; obj(key_).data = me; bpy.data.meshes.remove(old)
        else: bpy.context.scene.collection.objects.link(bpy.data.objects.new("tripo_part_" + key_, me))
    print(f"BLADE rebuilt: centre x {xc:.4f} y {yc:.4f}, shoulder z {(zs or 0):.3f}, tip z {zt:.4f}, rows {len(rows)}, "
          f"cols {ncol}, faces " + " ".join(f"{k}:{len(fs)}" for k, fs in faces.items()))
    return W, (lambda d: np.interp(d, pd, ph)), xc, yc, zt

# ---- pieces -------------------------------------------------------------------------------------------------
def rook():
    # 청화백자 성채 B: cobalt-on-white porcelain castle, silver battlements and rims, a sapphire in the arch.
    # Colours from rook_skin2_B_front.png (white #e8e6e7, cobalt #0222c9, blade cobalt #1a33b8, silver #c0c0c6),
    # set a little under the sheet because the sheet is lit (Set1: the game's sun + sky add about a fifth).
    M = {
        "silver": mat((0.64, 0.66, 0.70), 1.0, 0.24, ao=(0.45, 0.005)),
        "white": mat((0.74, 0.74, 0.76), 0.0, 0.09, mottle=((0.71, 0.71, 0.74), 28), ao=(0.35, 0.004)),
        # the blade relief: clean glossy glaze as the sheet draws it (no crevice shade: its soft grooves are shape)
        "glaze": mat((0.86, 0.86, 0.88), 0.0, 0.07),
        "cobalt": mat((0.004, 0.018, 0.40), 0.0, 0.12, mottle=((0.010, 0.040, 0.52), 24), ao=(0.40, 0.004)),
        "panel": mat((0.005, 0.026, 0.46), 0.0, 0.16, mottle=((0.007, 0.032, 0.50), 10), ao=(0.40, 0.004)),
        "sapphire": mat((0.004, 0.020, 0.42), 0.0, 0.04, mottle=((0.012, 0.060, 0.58), 60)),
    }
    P = {
        # blade: silver frame halves, cobalt panels front (3) / back (16), white relief vines
        "silver": parts("18 19 2 32 12 10 11 7 8 48 55 67 14 40 37"),
        "panel": parts("3 16"),
        "white": parts("5 6 89 71 72 82 13 9 21 17"),
        "cobalt": parts("20 23 24 22 68 61 57 69 43 42 46 54 47 38 45 53 73 74 75 76 77 78 79 80 81 83 84 85 86 87"),
        "sapphire": parts("30 29"),
    }
    # 12-16 (user on the blade: "시트랑 달라"): Tripo's vines were its own asymmetric leaves and roses; the sheet draws
    # a symmetric stack of white acanthus sprays. Tripo's vine parts go, and the sheet's white shape is raised on the
    # panel as a rounded porcelain relief, front and back (parts 93 / 94).
    for k in parts("4 63 39 41 27 36 31 90 26 60 35 50 70 34 56 62 52 25 66 51 64 33 49 58 28 44 59 88 65"):
        bpy.data.objects.remove(obj(k))
    # 12-16 ("아직 그림과 다른 점 계속 다듬어"): the silver frame (18 19) and the panels (3 16) came out of Tripo lumpy
    # with zigzag edges; the sheet draws a clean faceted frame round a flat panel. Cut anew, before the relief.
    # Cross-section: thin edge, long bevel to the ridge, short inner wall down to the panel, and (as the sheet draws it)
    # the panel's own narrow bevel just inside the frame, a lighter blue line. The frame is f wide.
    f = 0.0158
    rebuild_blade("18", "19", "3", "16", z0=0.463,
                  pd=[0.0, 0.0012, 0.0095, 0.0101, 0.0108, 0.0150, f, f + 0.0035, f + 0.0042],
                  ph=[0.0005, 0.0011, 0.0079, 0.00835, 0.0084, 0.0050, 0.0048, 0.0055, 0.0056],
                  lv=[0.0, 0.0006, 0.0012, 0.0035, 0.0060, 0.0085, 0.0095, 0.0101, 0.0108, 0.0122, 0.0136, 0.0150,
                      0.0154, f, f + 0.0008, f + 0.0018, f + 0.0035, f + 0.0042], split=0.0152)
    sheet_relief("rook_skin2_B", "front", "3", "tripo_part_93", z_min=0.505, z_max=0.97)
    sheet_relief("rook_skin2_B", "back", "16", "tripo_part_94", z_min=0.505, z_max=0.97)
    P["glaze"] = ["93", "94"]
    ax = grip_axis(["21", "24", "22"], 0.13, 0.31)
    print("ROOK grip axis", ax)
    B = {}
    # 0: the silver collar under the arch, a white bulb below it (the sheet's first white ring); they meet at the
    # narrowest height between the bulb and the collar's lip.
    zb0, R0 = ring_profile("0", ax); w0 = (zb0 > 0.33) & (zb0 < 0.37)
    z_lip = float(zb0[w0][np.argmin(R0[w0])]) if w0.any() else 0.3445
    print(f"ROOK collar/bulb at z {z_lip:.4f}")
    B["0"] = (["white", "silver"], [lambda co, n, z=z_lip: smooth01(z - 0.0015, z + 0.0015, co.z)], 1)
    # 15: two rings and a neck - upper ring cobalt, neck silver, lower ring white (the sheet alternates).
    n15 = [r for r in necks("15", ax) if 0.18 < (r[0] + r[1]) / 2 < 0.22]
    a, b = n15[0] if n15 else (0.2005, 0.2065)
    B["15"] = (["white", "silver", "cobalt"],
               [lambda co, n, a=a: smooth01(a - 0.0008, a + 0.0008, co.z),
                lambda co, n, b=b: smooth01(b - 0.0008, b + 0.0008, co.z)], 1)
    # 1: the pommel tower - silver battlements on top, white body (its bricks are their own parts, cobalt).
    B["1"] = (["white", "silver"], [lambda co, n: smooth01(0.0705, 0.0735, co.z)], 1)
    # 30 / 29: Tripo made the arch's sapphire a flat flower-shaped disc; the sheet draws a round faceted stone. A clean
    # brilliant-cut crown of the disc's size takes its place, front and back, inside the silver bezel (32 / 12).
    for k, new, sgn in (("30", "91", -1.0), ("29", "92", 1.0)):
        V = verts(k)
        cx, cz = (V[:, 0].min() + V[:, 0].max()) / 2, (V[:, 2].min() + V[:, 2].max()) / 2
        R = 0.47 * min(V[:, 0].max() - V[:, 0].min(), V[:, 2].max() - V[:, 2].min())
        y_out = V[:, 1].min() if sgn < 0 else V[:, 1].max(); y_in = V[:, 1].max() if sgn < 0 else V[:, 1].min()
        brilliant(f"tripo_part_{new}", (cx, cz), R, y_girdle=y_out - sgn * 0.0045, y_table=y_out + sgn * 0.0025,
                  y_culet=y_in, sgn=sgn)
        print(f"ROOK gem {k} -> {new}: centre x {cx:.4f} z {cz:.4f} R {R:.4f}")
        bpy.data.objects.remove(obj(k)); P["sapphire"].append(new)
    P["sapphire"] = [k for k in P["sapphire"] if k not in ("30", "29")]
    return M, P, B, "white"

def king():
    # 백사자 왕 C: a white marble lion guard with chrome claws, a chrome blade round black fullers with three emeralds
    # on its spine, a white / black / chrome banded grip and a chrome lion's paw holding a diamond. No gold (the king's
    # rule). Colours from king_skin2_C_front.png (chrome #c8c8ca, marble #e4e3e2, black #2b2b2c, emerald #1d8a38),
    # set a little under the sheet as for the rook.
    M = {
        "chrome": mat((0.78, 0.78, 0.80), 1.0, 0.13, ao=(0.45, 0.005)),
        # white marble with the sheet's thin grey veins (seen on the grip bands)
        "marble": mat((0.80, 0.79, 0.78), 0.0, 0.20, mottle=((0.70, 0.70, 0.71), 14), veins=((0.50, 0.50, 0.52), 22, 0.06),
                      ao=(0.50, 0.005)),
        "black": mat((0.020, 0.020, 0.022), 0.0, 0.16, mottle=((0.035, 0.035, 0.038), 20), ao=(0.30, 0.004)),
        "emerald": mat((0.010, 0.20, 0.045), 0.0, 0.04, mottle=((0.030, 0.36, 0.090), 60)),
        "diamond": mat((0.95, 0.96, 0.98), 0.0, 0.10),        # reads white, as drawn (glossier went grey)
        # the lion: the same marble with fainter veins (the sheet shows them clearly only on the grip bands)
        "lion": mat((0.80, 0.79, 0.78), 0.0, 0.20, mottle=((0.70, 0.70, 0.71), 14), veins=((0.64, 0.64, 0.66), 22, 0.05),
                    ao=(0.50, 0.005)),
    }
    P = {
        # blade: chrome halves (5 8), the spine (9 7 51 54 53 64 78 83, small bits 88 89 82) and the emerald settings
        # (24 27 28 11 26 25) chrome; the fullers' sixteen panels black; the stones emerald.
        "chrome": parts("5 8 9 7 51 54 53 64 78 83 88 89 82 24 27 28 11 26 25"
                        # guard: the collar under the lion (14) and the nine claws of the two paws
                        " 14 22 40 48 46 10 39 45 15 50"
                        # grip rings, then the pommel paw, its claws, the cup and the finial
                        " 31 34 36 18 41 20 87 35 2 44 49 17 47 42 16 6 33"),
        "black": parts("66 65 56 70 12 63 62 68 72 73 86 75 67 77 57 80 32 19 52 76"),
        "emerald": parts("55 61 60 69 71 74 79 85 81 84"),
        # guard: the lion's mane and body (0), face front / back (21 1), paws (3 4), lower mane (13 23 30 29); grip
        # bands (38 37 43)
        "lion": parts("0 21 1 3 4 13 23 30 29"),
        "marble": parts("38 37 43"),
        "diamond": [],
    }
    B = {}
    # 59 / 58: Tripo's diamond in the pommel paw came out as a broken ring; the sheet draws a round brilliant. A clean
    # brilliant-cut crown of the front stone's size takes its place, front and back (the back one on the same centre).
    V = verts("59")
    cx, cz = (V[:, 0].min() + V[:, 0].max()) / 2, (V[:, 2].min() + V[:, 2].max()) / 2
    R = 0.47 * min(V[:, 0].max() - V[:, 0].min(), V[:, 2].max() - V[:, 2].min())
    for k, new, sgn in (("59", "91", -1.0), ("58", "92", 1.0)):
        V = verts(k)
        y_out = V[:, 1].min() if sgn < 0 else V[:, 1].max(); y_in = V[:, 1].max() if sgn < 0 else V[:, 1].min()
        brilliant(f"tripo_part_{new}", (cx, cz), R, y_girdle=y_out - sgn * 0.0045, y_table=y_out + sgn * 0.0025,
                  y_culet=y_in, sgn=sgn)
        print(f"KING diamond {k} -> {new}: centre x {cx:.4f} z {cz:.4f} R {R:.4f}")
        bpy.data.objects.remove(obj(k)); P["diamond"].append(new)
    # 49 / 47: the paw's middle claw hung down across the stone's face; the sheet's claws hold it from above, the stone
    # clear below them. Slid up into the paw (its root hides there) until its tip rests on the stone's rim.
    for k in ("49", "47"):
        V = verts(k); V[:, 2] += (cz + R - 0.002) - V[:, 2].min()
        obj(k).data.vertices.foreach_set("co", V.ravel()); obj(k).data.update()
    # The grip's white and black bands ran out under the chrome rings almost at the rings' own radius, and poked
    # through them in white and black flecks; the sheet's rings stand clean and a little proud. The bands are drawn in
    # round the grip's axis.
    ax = grip_axis(["38", "37", "43"], 0.15, 0.30)
    for k in ("38", "37", "43", "32", "19", "52", "76"):
        V = verts(k); V[:, 0] = ax[0] + 0.94 * (V[:, 0] - ax[0]); V[:, 1] = ax[1] + 0.94 * (V[:, 1] - ax[1])
        obj(k).data.vertices.foreach_set("co", V.ravel()); obj(k).data.update()
    print("KING grip axis", ax)
    # 12-16 ("킹 더 다듬어"): the chrome blade halves (5 8) came out of Tripo lumpy, with the sixteen black fuller
    # panels half under them, so the fullers looked narrow and their edges dirty; the sheet draws a clean chrome edge
    # bevel, a lip, and a wide recessed black fuller each side of the spine, ending in a pointed arch near the tip.
    # Cut anew on Tripo's outline (an ogive point): edge, bevel, flat lip, inner wall, fuller floor (new parts 93 / 94,
    # black). The spine, the settings and the stones stand on it as Tripo made them.
    for k in parts("66 65 56 70 12 63 62 68 72 73 86 75 67 77 57 80"):
        bpy.data.objects.remove(obj(k)); P["black"].remove(k)
    rebuild_blade("5", "8", "93", "94", z0=0.474, zs=0.875, straight_tip=False, k_sh=0.005,
                  pd=[0.0, 0.0010, 0.0105, 0.0112, 0.0140, 0.0148, 0.0168, 0.0175],
                  ph=[0.0008, 0.0014, 0.0125, 0.0132, 0.0134, 0.0128, 0.0095, 0.0092],
                  lv=[0.0, 0.0005, 0.0010, 0.0030, 0.0055, 0.0080, 0.0105, 0.0112, 0.0126, 0.0140, 0.0148, 0.0158,
                      0.0168, 0.0175, 0.0185], split=0.0166)
    P["black"] += ["93", "94"]
    # the spine bars between the settings (and the base and tip pieces) came out lumpy: smoothed, their shape kept
    for k in ("9", "7", "51", "54", "53", "64", "78", "83"): taubin(k)
    # ... and their wobbling outline evened out along each bar (the sheet draws them straight)
    for ks, a, b in ((("9", "7"), 0.535, 0.60), (("51", "54"), 0.64, 0.73), (("53", "64"), 0.76, 0.85)):
        for k in ks: along_z(k, a, b)
    # The chrome rings between the bands, and the collars at both ends, are turned anew (clean chrome, as drawn).
    for k in ("31", "34", "36", "18", "41", "20", "87", "35"): lathe(k, ax, r_in=0.022)
    return M, P, B, "chrome"

def bishop_blade():
    """12-16 (user: "비숍 날 깎아"): Tripo's blade is a slab twice as thick as the side sheet draws it, its crystal
    faces flat, and its middle column a row of broken chevrons and lumps. Cut anew after bishop_skin2_B (front and
    side), measured off the sheet (1424 px = the sword's length; across the blade scaled by the model's width):
    - the blade (21 silver edge, 2 / 22 crystal faces): a thin silver rim, 10 px wide, a ridge with a small inner wall
      down to the crystal, which rises to a flat middle; half thickness at most 0.0098 (the sheet: 43 px in all with
      the stones on top);
    - a raised silver rail, 9 px wide, a pointed (gothic) arch at the top, 17 px in from the middle at z 0.88 and
      widening by 20 px over the blade's length, running down into the guard;
    - five silver chevrons pointing down across the column (z 0.827 0.756 0.686 0.617 0.546 at the middle, arms
      rising about 45 degrees), sitting a little above the rail;
    - deeper amethysts filling the column between them, each a long stone pointed at the bottom and notched under
      the chevron above (the top one pointed into the arch), a steep girdle then a shallow roof to a middle ridge.
    Rail, chevrons and stones are height fields over a fine grid built from exact distances to those shapes, each
    running on below the surface it sits on, so their outlines are where they cross it: smooth curves, not steps."""
    from mathutils.kdtree import KDTree
    for k in parts("20 4 39 41 48 50 49 52 12 30 53 51 16 42 38 37"): bpy.data.objects.remove(obj(k))
    W, Hb_d, xc, yc, zt = rebuild_blade(
        "21", "21", "2", "22", z0=0.455, outline=sheet_outline("bishop_skin2_B", "front", 0.50),
        pd=[0.0, 0.0010, 0.0036, 0.0060, 0.0066, 0.0072, 0.0160, 0.0220],
        ph=[0.0007, 0.0014, 0.0052, 0.0057, 0.0050, 0.0047, 0.0090, 0.0097],
        lv=[0.0, 0.0005, 0.0010, 0.0020, 0.0036, 0.0048, 0.0060, 0.0066, 0.0072, 0.0090, 0.0110, 0.0135, 0.0160,
            0.0190, 0.0220], split=0.0063)
    P = 1.0 / 1424; kx = float(W(0.75)) / (60 * P)                       # sheet px -> model, across
    print(f"BISHOP blade: sheet -> model across x{kx:.3f}")
    z0, za, zap = 0.455, 0.893, 0.929
    wr = 9 * P * kx                                                      # the rail's width
    def xm(z): return (17 + (0.88 - z) * 20) * P * kx + wr / 2           # the rail's middle line, straight part
    zl_ = np.linspace(z0, za, 6000); ta = np.linspace(0, 1, 2000) ** 0.7
    path = np.r_[np.c_[xm(zl_), zl_], np.c_[xm(za) * (1 - ta[1:] ** 1.8), za + ta[1:] * (zap - za)]]
    kd = KDTree(len(path))
    for i, (x, z) in enumerate(path): kd.insert((x, z, 0.0), i)
    kd.balance()
    s = 0.00022
    X = np.arange(-0.024, 0.024 + s / 2, s); Z = np.arange(z0, zap + 0.012, s)
    gx, gz = np.meshgrid(X, Z); ax_ = np.abs(gx)
    dist = np.array([kd.find((x, z, 0.0))[2] for x, z in zip(ax_.ravel(), gz.ravel())]).reshape(gx.shape)
    xmid = np.where(gz <= zap, np.interp(gz, path[:, 1], path[:, 0]), 0.0)          # the rail's middle at each height
    inside = ax_ < xmid
    sd_rail = wr / 2 - dist
    sd_col = np.where(inside, dist - wr / 2, -(dist + wr / 2))           # + inside the column, to the rail's inner edge
    # the body's own height under every grid point (as rebuild_blade cut it)
    w = np.maximum(W(gz), 0.0003); hb = Hb_d(np.maximum(0.0, w - ax_))
    zc = [0.827, 0.756, 0.686, 0.617, 0.546]; a = 16.0 / (17 * kx); n_ = np.sqrt(1 + a * a); tv = 0.0064; g = 0.0004
    sd_chev = np.full(gx.shape, -1.0)
    for c in zc:
        sd_chev = np.maximum(sd_chev, np.minimum((tv - np.abs(gz - c - a * ax_)) / n_, xmid - ax_))
    sd_gem = np.full(gx.shape, -1.0)
    bounds = [None] + zc[::-1] + [None]                                  # from the guard up: below / above each stone
    for lo, hi in zip(bounds[:-1], bounds[1:]):
        d_lo = (gz - lo - a * ax_ - tv) / n_ - g if lo is not None else gz - z0 + 0.01
        d_hi = (hi + a * ax_ - tv - gz) / n_ - g if hi is not None else np.full(gx.shape, 1.0)
        sd_gem = np.maximum(sd_gem, np.minimum(np.minimum(d_lo, d_hi), sd_col - g))
    def rounded(sd, half):
        t = np.clip(sd / half, -1, 1); return np.sign(t) * np.sqrt(1 - (1 - np.abs(t)) ** 2)
    base = hb - 0.0004
    h_rail = base + (0.0134 - base) * rounded(sd_rail, 0.45 * wr)
    h_chev = base + (0.0146 - base) * np.clip(sd_chev / 0.0011, -1, 1)
    # 12-17 (user: the stones "덜 반짝" - the sheet's catch the light facet by facet): three facets a side instead of
    # two - a steep girdle, a middle bevel, a shallow roof to the ridge - every one flat and crisp-edged
    h_gem = base + np.where(sd_gem > 0, np.minimum(np.minimum(2.5 * sd_gem, 0.0010 + 0.90 * sd_gem),
                                                   0.0026 + 0.22 * sd_gem), 2.5 * sd_gem)
    # 12-17 (user: "끝 더 밝게"): in the sheet each stone's lower point, sitting in the chevron's cup, glows bright pink.
    # A weight "glow" on the stones' vertices: 1 at that point, fading over 0.024 up the stone and 0.011 across;
    # the amethyst material mixes towards pink by it (other stones have no such weight: no glow).
    glow = np.zeros(gx.shape)
    for lo, hi in zip(zc[::-1], zc[::-1][1:] + [zap]):
        tip = lo + tv + g * n_                                           # the stone's lower point, at the middle
        u = gz - tip; band = (u > -0.004) & (gz < hi)
        # 12-17 ("한 단계 덜 밝습니다"): the point itself sits in the cup, half hidden - full strength up to 0.005 above
        # it, then fading over 0.032 up and 0.015 across, so the white-hot core shows above the chevron
        glow = np.maximum(glow, np.where(band, np.clip(1 - np.maximum(u - 0.005, 0) / 0.032, 0, 1) ** 1.2
                                                * np.exp(-(ax_ / 0.015) ** 2), 0.0))
    def build(keyf, keyb, h, sd, margin=0.0008, sharp=30, attr=None):
        keep = (sd > -margin) & (gz < zt - 0.003)
        for key_, sg in ((keyf, -1), (keyb, 1)):
            idx = -np.ones(keep.shape, np.int64); rr, cc = np.nonzero(keep); idx[rr, cc] = np.arange(len(rr))
            vs = np.c_[xc + gx[rr, cc], yc + sg * h[rr, cc], gz[rr, cc]]
            q = np.stack([idx[:-1, :-1], idx[:-1, 1:], idx[1:, 1:], idx[1:, :-1]], -1).reshape(-1, 4)
            q = q[(q >= 0).all(1)]
            if sg > 0: q = q[:, ::-1]
            me = bpy.data.meshes.new(f"bishop_{key_}"); me.from_pydata(vs.tolist(), [], q.tolist())
            me.shade_smooth(); me.set_sharp_from_angle(angle=np.radians(sharp)); me.validate(); me.update()
            if attr is not None and len(me.vertices) == len(vs):
                at = me.attributes.new("glow", 'FLOAT', 'POINT'); at.data.foreach_set("value", attr[rr, cc].astype(np.float32))
            bpy.context.scene.collection.objects.link(bpy.data.objects.new("tripo_part_" + key_, me))
            print(f"BISHOP {key_}: verts {len(vs)}, faces {len(q)}")
    build("95", "96", h_rail, sd_rail)
    build("97", "98", h_chev, sd_chev)
    build("99", "100", h_gem, sd_gem, sharp=8, attr=glow)

def bishop():
    # 자수정 주교관 B: an amethyst blade in a thin silver edge with a silver-framed column of deeper amethysts down its
    # middle; an ivory mitre guard rimmed in silver with an amethyst at its heart, lilac panels at the waist, silver
    # scroll arms ending in amethyst balls; an ivory and silver ringed grip with one amethyst band; a silver pommel
    # with an amethyst. Colours from bishop_skin2_B_front.png (amethyst #8a2be2, deep #6a0dad, lilac #c0a0e0,
    # ivory #f0ebe0, silver #c4c4c8), set a little under the sheet as for the rook.
    bishop_blade()
    M = {
        "silver": mat((0.80, 0.80, 0.83), 1.0, 0.12, ao=(0.45, 0.005)),
        "ivory": mat((0.76, 0.72, 0.64), 0.0, 0.15, mottle=((0.72, 0.68, 0.60), 16), ao=(0.45, 0.005)),
        # the blade's crystal: shards of lighter and darker violet, as the sheet paints it (a15fc6 between 7023a0 and e095f5)
        "crystal": mat((0.30, 0.085, 0.53), 0.0, 0.06, shards=((0.12, 0.012, 0.32), (0.46, 0.10, 0.75), 20, 0.40),
                       ao=(0.35, 0.004)),
        # cut stones: each flat facet its own shade, dark violet turned away from the light to bright pink-violet
        # facing it (the sheet: 6d24a2 to e095f5), so they sparkle facet by facet in the albedo as drawn
        "amethyst": mat((0.22, 0.026, 0.52), 0.0, 0.03, facets=((0.07, 0.003, 0.24), (0.62, 0.10, 0.95), 1.4),
                         glow=((0.88, 0.06, 1.0), "glow", 1.0, (1.0, 0.80, 1.0), 0.50)),
        "lilac": mat((0.46, 0.30, 0.66), 0.0, 0.12, mottle=((0.52, 0.38, 0.72), 20), ao=(0.35, 0.004)),
    }
    P = {
        # blade (cut anew in bishop_blade): the silver edge (21), its crystal faces front / back (2 22), the column's
        # rail (95 96) and chevrons (97 98) silver, its stones (99 100) deeper amethyst
        "silver": parts("21 95 96 97 98"
                        # guard: the mitre's rim (0), the gem bezels (25 24, 13 28), the waist knob (43 18), the side
                        # pieces (7 23), the cross arms (1) and their scrolls (19 5)
                        " 0 25 24 13 28 43 18 7 23 1 19 5"
                        # grip rings, the collar and the pommel
                        " 31 11 29 9 6"),
        "crystal": parts("2 22"),
        "amethyst": parts("99 100 33 32 36 40 45 47 46 44 8 27 26"),
        "ivory": parts("3 54 55 17 15 10 14"),
        "lilac": parts("34 35"),
    }
    B = {}
    # 1: the cross arms are silver, but the sheet's centre of the guard is an ivory diamond plate (rimmed in silver)
    # round the lower amethyst; Tripo made both one part. Ivory on its front and back faces inside that diamond.
    B["1"] = (["silver", "ivory"], [lambda co, n: smooth01(0.0, 0.12, 1 - (abs(co.x) / 0.062 + abs(co.z - 0.272) / 0.050))
                                    * smooth01(0.5, 0.75, abs(n.y))], 2)
    # 6: the pommel - a silver cap with an ivory face round its amethyst, as drawn.
    B["6"] = (["silver", "ivory"], [lambda co, n: (1 - smooth01(0.028, 0.034, abs(co.x))) * smooth01(0.010, 0.016, co.z)
                                    * (1 - smooth01(0.052, 0.058, co.z)) * smooth01(0.6, 0.8, abs(n.y))], 2)
    P["silver"] = [k for k in P["silver"] if k not in B]
    return M, P, B, "silver"

def knight_blade():
    sheet_blade(dict(
        label="KNIGHT", stem="knight_skin2_A2", grip="7", silver="0", enamel=("50", "51"),
        remove="0 3 24 6 26 12 33 4 23 20 15 42 45 21 43 36 37 18 16 13 38 17 39 30 32 44",
        z_outline=0.40, z_grid=0.28, z_cells=0.345, z_guard=0.34,
        taper=([0.30, 0.70, 0.86, 1.0], [1.0, 1.0, 0.78, 0.55]),
        body=lambda u, v, taper: np.minimum(np.minimum(0.0006 + 0.22 * u, 0.0035 + 0.80 * v), 0.0110 * taper),
        rope=(10, 0.0046), dome=(8, 0.0051)))

def sheet_blade(cfg, SS=2):
    """12-17 (user: "나이트 시작해"): Tripo's scimitar is lumpy, twice as thick as the side sheet, its feathers mushy
    near the point and on the back half merged into the blade. Cut anew from the sheets (front, back mirrored, side):
    - the outline is the front sheet's (per row: the cutting edge on the left, the spine on the right; below z 0.40,
      where the wings start in the sheet, carried straight down into the guard); sheet -> model at the sheet's own
      scale (sword height = picture height), centred on the grip;
    - the body: a long bevel from the thin cutting edge, a blunt spine, flat between, half thickness to 0.010,
      thinner towards the point as the side sheet draws it;
    - the feathers: the sheet's turquoise cells (each side its own picture) as glossy enamel domes, in raised silver
      walls round and between them (the silver mesh dips under the cells, the enamel dives under the walls, so the
      outlines are where they cross: smooth curves).
    One silver mesh (front, back and the strip closing them round the outline: part 0) and the enamel front / back
    (parts 50 / 51) replace Tripo's blade and feather parts."""
    import bmesh
    L_ = cfg["label"]
    for k in parts(cfg["remove"]):
        bpy.data.objects.remove(obj(k))
    G = verts(cfg["grip"]); xg = float((G[:, 0].min() + G[:, 0].max()) / 2); yg = float((G[:, 1].min() + G[:, 1].max()) / 2)
    def load(side):
        im = bpy.data.images.load(os.path.join(HERE, PIECE, "Tripo", f"{cfg['stem']}_{side}.png")); w, h = im.size
        px = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)[..., :3]; bpy.data.images.remove(im)
        ink = px.min(axis=2) < 0.965
        # the sword's extent: rows with a few dark pixels at least (the queen sheet has stray specks in its paper)
        ys = np.nonzero((px.min(axis=2) < 0.86).sum(axis=1) >= 4)[0]; rb, rt = int(ys.min()), int(ys.max()); sc = float(rt - rb)
        print(f"{cfg['label']} sheet {side}: rows {rb}..{rt}")
        grip = [np.nonzero(ink[r])[0] for r in range(int(rb + 0.16 * sc), int(rb + 0.24 * sc))]
        cg = float(np.median([(c.min() + c.max()) / 2 for c in grip if len(c)]))
        # the enamel: turquoise, down to its shaded lower halves (deep blue); the white glints painted inside a cell
        # are holes in that - filled (whatever is not enamel and cannot reach the picture's border without crossing
        # enamel), so the cells come out whole
        cell = cfg["cell"](px) if "cell" in cfg else ((px[..., 2] - px[..., 0]) > 0.18) & (px[..., 2] > 0.25)
        cell[:int(rb + cfg["z_guard"] * sc)] = False                     # not the guard's stones
        out = np.zeros(cell.shape, bool); out[0, :] = out[-1, :] = True; out[:, 0] = out[:, -1] = True; out &= ~cell
        for it in range(4000):
            grown = (out | np.roll(out, 1, 0) | np.roll(out, -1, 0) | np.roll(out, 1, 1) | np.roll(out, -1, 1)) & ~cell
            if it % 25 == 0 and (grown == out).all(): break
            out = grown
        blue = box_blur((~out).astype(np.float32), 2)
        return dict(px=px, ink=ink, blue=blue, rb=rb, rt=rt, sc=sc, cg=cg, w=w, h=h)
    Fs, Bs = load("front"), load("back")
    sc = Fs["sc"]; s = 1.0 / (sc * SS)
    # the outline per sheet row (front), smoothed along the blade
    zs_, xl_, xr_ = [], [], []
    for r in range(int(Fs["rb"] + cfg["z_outline"] * sc), Fs["rt"] + 1):
        c = np.nonzero(Fs["ink"][r])[0]
        if len(c) < 2: continue
        zs_.append((r - Fs["rb"]) / sc); xl_.append(xg + (c.min() - 0.5 - Fs["cg"]) / sc); xr_.append(xg + (c.max() + 0.5 - Fs["cg"]) / sc)
    zs_, xl_, xr_ = map(np.array, (zs_, xl_, xr_))
    def gs(a, sig):
        n = int(3 * sig); k = np.exp(-0.5 * (np.arange(-n, n + 1) / sig) ** 2); k /= k.sum()
        return np.convolve(np.pad(a, n, mode="edge"), k, mode="valid")
    xl_, xr_ = gs(xl_, 8), gs(xr_, 8)                                    # the sheet's edge steps a pixel at a time
    zt = float(zs_[-1])
    X = np.arange(min(xl_.min(), xg - 0.04) - 2 * s, xr_.max() + 2 * s, s); Z = np.arange(cfg["z_grid"], zt, s)
    gx, gz = np.meshgrid(X, Z)
    zc_ = np.clip(gz, zs_[0], zt)
    xl = np.interp(zc_, zs_, xl_); xr = np.interp(zc_, zs_, xr_)
    blade = (gx >= xl) & (gx <= xr)
    cmid = (xl_ + xr_) / 2; slope = gs(np.gradient(cmid, zs_), 20)
    cs = 1.0 / np.sqrt(1.0 + np.interp(zc_, zs_, slope) ** 2)
    u = np.maximum(gx - xl, 0) * cs; v = np.maximum(xr - gx, 0) * cs
    taper = np.interp(gz, *cfg["taper"])
    Hb = cfg["body"](u, v, taper)
    def sample(S, mask, mirror):
        col = S["cg"] + (-1 if mirror else 1) * (gx - xg) * S["sc"]; row = S["rb"] + gz * S["sc"]
        # bilinear, so the outlines come out as smooth curves, not the sheet's pixel steps
        c0 = np.clip(np.floor(col).astype(int), 0, S["w"] - 2); r0 = np.clip(np.floor(row).astype(int), 0, S["h"] - 2)
        fc = np.clip(col - c0, 0, 1); fr = np.clip(row - r0, 0, 1)
        return ((1 - fr) * ((1 - fc) * mask[r0, c0] + fc * mask[r0, c0 + 1]) + fr * ((1 - fc) * mask[r0 + 1, c0] + fc * mask[r0 + 1, c0 + 1]))
    def erode(m): return m & np.roll(m, 1, 0) & np.roll(m, -1, 0) & np.roll(m, 1, 1) & np.roll(m, -1, 1)
    def dilate(m): return m | np.roll(m, 1, 0) | np.roll(m, -1, 0) | np.roll(m, 1, 1) | np.roll(m, -1, 1)
    def depth(m, n):                                                    # pixels to the mask's edge, up to n
        d = np.zeros(m.shape, np.float32); mm = m.copy()
        for _ in range(n): d += mm; mm = erode(mm)
        return d
    def rnd(t):
        t = np.clip(t, -1, 1); return np.sign(t) * np.sqrt(1 - (1 - np.abs(t)) ** 2)
    sil = {}
    for side, S, mirror in (("front", Fs, False), ("back", Bs, True)):
        F = (sample(S, S["blue"], mirror) > 0.5) & erode(erode(blade)) & (gz > cfg["z_cells"])
        for _ in range(2): F = erode(dilate(F))                           # close pinholes
        for _ in range(2): F = dilate(erode(F))                           # no specks
        F = box_blur(F.astype(np.float32), 2 * SS) > 0.5                  # round the pixel steps
        # 12-17 ("다듬어": the silver walls read thinner than drawn): the cells a sheet pixel smaller all round, the
        # walls between them as much wider
        for _ in range(int(cfg.get("shrink", 1) * SS)): F = erode(F)
        # no islands: the sheet's silver reflects blue in spots, which came out as tiny cells with ropes of their own
        # (the dark dashes beside the walls). Keep only the cells of some size.
        from collections import deque
        lab = np.zeros(F.shape, np.int32); n_lab = 0; small = 0
        for r0, c0 in zip(*np.nonzero(F)):
            if lab[r0, c0]: continue
            n_lab += 1; lab[r0, c0] = n_lab; dq = deque([(r0, c0)]); comp = []
            while dq:
                r1, c1 = dq.popleft(); comp.append((r1, c1))
                for r2, c2 in ((r1 + 1, c1), (r1 - 1, c1), (r1, c1 + 1), (r1, c1 - 1)):
                    if 0 <= r2 < F.shape[0] and 0 <= c2 < F.shape[1] and F[r2, c2] and not lab[r2, c2]:
                        lab[r2, c2] = n_lab; dq.append((r2, c2))
            if len(comp) < 100 * SS * SS:
                small += 1
                for r1, c1 in comp: F[r1, c1] = False
        print(f"{L_} {side}: {n_lab - small} cells kept, {small} specks dropped")
        # 12-17 ("더 다듬어": the sheet's walls are round silver ropes, one wrapped round each cell, a dark groove
        # between rope and enamel; ours were flat, thin and stair-stepped). Exact distances to the cells' outline -
        # traced at sub-pixel along the 0.5 crossings of the smoothed mask, looked up in a KD tree - so every curve
        # comes out smooth; the rope is a half ellipse W wide just outside the cell.
        Fv = box_blur(box_blur(F.astype(np.float32), 2 * SS), 2 * SS)     # wide: the grid's stair steps along a shallow
                                                                          # curve otherwise come back as beads on the rope
        pts = []
        a_, b_ = Fv[:, :-1], Fv[:, 1:]; r_, c_ = np.nonzero((a_ - 0.5) * (b_ - 0.5) < 0)
        t_ = (0.5 - a_[r_, c_]) / (b_[r_, c_] - a_[r_, c_]); pts.append(np.c_[c_ + t_, r_])
        a_, b_ = Fv[:-1, :], Fv[1:, :]; r_, c_ = np.nonzero((a_ - 0.5) * (b_ - 0.5) < 0)
        t_ = (0.5 - a_[r_, c_]) / (b_[r_, c_] - a_[r_, c_]); pts.append(np.c_[c_, r_ + t_])
        pts = np.concatenate(pts)
        from mathutils.kdtree import KDTree
        kd = KDTree(len(pts))
        for i, (pc, pr) in enumerate(pts): kd.insert((float(pc), float(pr), 0.0), i)
        kd.balance()
        Wp = cfg["rope"][0] * SS; Dp = cfg["dome"][0] * SS               # rope width, dome radius (grid px)
        inF = Fv > 0.5
        near = inF.copy()
        for _ in range(int(1.5 * Wp) + 3): near = dilate(near)           # the 4-neighbour steps make diamonds: reach the corners too
        deep = inF.copy()
        for _ in range(int(1.5 * Dp) + 3): deep = erode(deep)
        q = near & ~deep & blade
        sd_F = np.where(inF, float(Dp + 3), -float(Wp + 3)).astype(np.float32)
        qr, qc = np.nonzero(q); dd = np.empty(len(qr), np.float32)
        for i in range(len(qr)): dd[i] = kd.find((float(qc[i]), float(qr[i]), 0.0))[2]
        sd_F[qr, qc] = np.where(inF[qr, qc], dd, -dd)
        d = -sd_F                                                         # outside the cell: distance to it
        rope = np.clip(1 - ((d - Wp / 2) / (Wp / 2)) ** 2, 0, 1)            # a parabola: round, no vertical foot (no zigzag)
        if cfg.get("plateau"):
            # (queen) the silver between the cells is a flat raised field - rim, stem, veins - its inner side rounded
            # into the cells like the rope's, sloping off to the cutting edges
            rope = np.where(d > Wp / 2, 1.0, rope) * np.sqrt(np.clip(np.minimum(u, v) / 0.0030, 0, 1))
        S_h = Hb + taper * np.where(d > 0, cfg["rope"][1] * rope, -0.0012 * np.clip(sd_F / (2 * SS), 0, 1))
        # the enamel's dome; outside its cell it dives steeply, under the rope's inner foot
        # (the distance has creases along each cell's middle line: blurred there, so the domes come out smooth)
        sdE = box_blur(np.clip(sd_F, 0, None), 3 * SS)
        # (exactly the distance at the edge, so the dome starts under the rope's foot: no ledge of enamel standing out
        # along the grid's steps - the beads along every wall)
        w_ = np.clip(sd_F / (0.5 * Dp), 0, 1); tE = w_ * sdE + (1 - w_) * np.clip(sd_F, 0, None)
        E_h = Hb - 0.0006 + cfg["dome"][1] * taper * np.where(sd_F > 0, rnd(tE / Dp), sd_F / (1.5 * SS))
        E_h = np.maximum(E_h, 0.3 * Hb)                                   # diving, but never through the middle to the other face
        print(f"{L_} {side}: outline points {len(pts)}, distances looked up {len(qr)}")
        if os.environ.get("SB_DEBUG"):                                   # the masks as a picture: red blade, green cells
            im_ = bpy.data.images.new("dbg", F.shape[1], F.shape[0]); a_ = np.zeros(F.shape + (4,), np.float32)
            a_[..., 0] = blade; a_[..., 1] = inF; a_[..., 2] = sample(S, S["blue"], mirror); a_[..., 3] = 1
            im_.pixels[:] = a_.ravel(); im_.filepath_raw = os.path.join(HERE, PIECE, f"debug_masks_{side}.png"); im_.file_format = "PNG"; im_.save()
        sil[side] = (S_h, E_h, sd_F)
    # silver: front + back + the strip round the outline
    keep = blade
    q_ok = keep[:-1, :-1] & keep[:-1, 1:] & keep[1:, 1:] & keep[1:, :-1]
    used = np.zeros(keep.shape, bool)
    for dr, dc in ((0, 0), (0, 1), (1, 0), (1, 1)): used[dr:dr + q_ok.shape[0], dc:dc + q_ok.shape[1]] |= q_ok
    rr, cc = np.nonzero(used); N = len(rr); idx = -np.ones(keep.shape, np.int64); idx[rr, cc] = np.arange(N)
    Sf, Sb = sil["front"][0], sil["back"][0]
    V = np.r_[np.c_[gx[rr, cc], yg - Sf[rr, cc], gz[rr, cc]], np.c_[gx[rr, cc], yg + Sb[rr, cc], gz[rr, cc]]]
    qr, qc = np.nonzero(q_ok)
    q = np.stack([idx[qr, qc], idx[qr, qc + 1], idx[qr + 1, qc + 1], idx[qr + 1, qc]], 1)
    faces = [q, (q + N)[:, ::-1]]
    pad = np.pad(q_ok, 1)                                                 # quad (r, c) at pad[r + 1, c + 1]
    # horizontal edges (r, c)-(r, c+1): quads above (r-1, c) and below (r, c)
    hr, hc = np.nonzero(used[:, :-1] & used[:, 1:])
    one = pad[hr, hc + 1] ^ pad[hr + 1, hc + 1]
    a, b = idx[hr[one], hc[one]], idx[hr[one], hc[one] + 1]; faces.append(np.stack([a, b, b + N, a + N], 1))
    vr, vc = np.nonzero(used[:-1, :] & used[1:, :])
    one = pad[vr + 1, vc] ^ pad[vr + 1, vc + 1]
    a, b = idx[vr[one], vc[one]], idx[vr[one] + 1, vc[one]]; faces.append(np.stack([a, b, b + N, a + N], 1))
    me = bpy.data.meshes.new(L_.lower() + "_blade"); me.from_pydata(V.tolist(), [], np.concatenate(faces).tolist())
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bm.to_mesh(me); bm.free()
    me.shade_smooth(); me.set_sharp_from_angle(angle=np.radians(82)); me.validate(); me.update()   # only the outline strip: the ropes' steep feet would zigzag
    bpy.context.scene.collection.objects.link(bpy.data.objects.new("tripo_part_" + cfg["silver"], me))
    print(f"{L_} blade: grip x {xg:.4f}, tip z {zt:.4f}, grid {gx.shape}, silver verts {len(V)}")
    # enamel, each side its own
    for side, key_, sg in (("front", cfg["enamel"][0], -1), ("back", cfg["enamel"][1], 1)):
        S_h, E_h, sd_F = sil[side]
        k2 = (sd_F > -2.5 * SS) & blade
        q_ok = k2[:-1, :-1] & k2[:-1, 1:] & k2[1:, 1:] & k2[1:, :-1]
        rr, cc = np.nonzero(k2); idx = -np.ones(k2.shape, np.int64); idx[rr, cc] = np.arange(len(rr))
        vs = np.c_[gx[rr, cc], yg + sg * E_h[rr, cc], gz[rr, cc]]
        qr, qc = np.nonzero(q_ok)
        q = np.stack([idx[qr, qc], idx[qr, qc + 1], idx[qr + 1, qc + 1], idx[qr + 1, qc]], 1)
        if sg > 0: q = q[:, ::-1]
        me = bpy.data.meshes.new(f"{L_.lower()}_enamel_{side}"); me.from_pydata(vs.tolist(), [], q.tolist())
        if cfg.get("edge_tint"):
            # a weight "glow" towards each cell's edge (1 there, 0 from its middle in): the material tints it
            w_ = np.clip(1 - sd_F[rr, cc] / (1.2 * cfg["dome"][0] * SS), 0, 1) ** 1.5
            at = me.attributes.new("glow", 'FLOAT', 'POINT'); at.data.foreach_set("value", w_.astype(np.float32))
        me.shade_smooth(); me.validate(); me.update()
        bpy.context.scene.collection.objects.link(bpy.data.objects.new("tripo_part_" + key_, me))
        print(f"{L_} enamel {side}: verts {len(vs)}, faces {len(q)}")

def knight():
    # 천마의 날개 A2: a silver scimitar with a braid of turquoise-enamel feathers in silver cells down its back edge;
    # small white pearl wings at the guard round a sapphire in a silver bezel; a grip of white pearl bands between
    # silver rings with one turquoise band; a white porcelain horse's head as the pommel on a silver foot.
    # Colours from knight_skin2_A2_front.png (enamel #5fc4f0, sapphire #1030c0, pearl #f0f0f2, silver #c8c8cc),
    # set a little under the sheet as for the rook.
    M = {
        "silver": mat((0.80, 0.80, 0.83), 1.0, 0.12, ao=(0.22, 0.004)),
        "eye": mat((0.005, 0.05, 0.62), 0.0, 0.05),
        "enamel": mat((0.10, 0.50, 0.84), 0.0, 0.07, mottle=((0.16, 0.60, 0.90), 18), ao=(0.35, 0.004)),
        "pearl": mat((0.82, 0.82, 0.84), 0.0, 0.20, mottle=((0.78, 0.79, 0.84), 22), ao=(0.40, 0.004)),
        # 12-17 ("더 다듬어"): the sheet's stone is a bright royal blue, white-hot on its lit facets
        "sapphire": mat((0.01, 0.08, 0.80), 0.0, 0.03, facets=((0.004, 0.030, 0.50), (0.16, 0.42, 1.0), 1.2)),
    }
    P = {
        # blade (0, cut anew in knight_blade) with the feather cells' silver walls; the guard's collar rings (7), the thin grip rings (34 25),
        # the pommel's foot (9); the bezel disc behind the sapphire (14 / 19)
        "silver": parts("0 7 34 25 9 14 19"),
        # the feathers' enamel, front and back (knight_blade); the grip's one turquoise band (31)
        "enamel": parts("50 51 31"),
        # wings (2 1), grip bands (29 28 5), the horse: head (8 11), mane (27 10), neck (35 22), ears and forelock
        "pearl": parts("2 1 29 28 5 8 11 27 10 35 22 41 40 48 49 46 47"),
        "sapphire": [],
    }
    knight_blade()
    # 14 / 19: Tripo's flat disc; the sheet draws a round faceted sapphire in a silver bezel. A brilliant-cut crown,
    # two thirds of the disc across, sits in front of it, front and back; the disc stays as the bezel.
    for k, new, sgn in (("14", "91", -1.0), ("19", "92", 1.0)):
        V = verts(k)
        cx, cz = (V[:, 0].min() + V[:, 0].max()) / 2, (V[:, 2].min() + V[:, 2].max()) / 2
        R = 0.33 * min(V[:, 0].max() - V[:, 0].min(), V[:, 2].max() - V[:, 2].min())
        y_out = V[:, 1].min() if sgn < 0 else V[:, 1].max(); y_in = V[:, 1].max() if sgn < 0 else V[:, 1].min()
        brilliant(f"tripo_part_{new}", (cx, cz), R, y_girdle=y_out - sgn * 0.002, y_table=y_out + sgn * 0.0035,
                  y_culet=y_in, sgn=sgn)
        print(f"KNIGHT gem {k} -> {new}: centre x {cx:.4f} z {cz:.4f} R {R:.4f}")
        P["sapphire"].append(new)
    # the horse's eyes: blue in the sheet (front: 25 px either side of the grip, z 0.098), the head's white there.
    # Front head 8, back head 11 (the back sheet draws the same face).
    xg = float((verts("7")[:, 0].min() + verts("7")[:, 0].max()) / 2)
    def eyes(co, n):
        d = min(math.hypot(co.x - (xg + sx * 0.0180), co.z - 0.098) for sx in (-1, 1))
        return (1 - smooth01(0.0030, 0.0042, d)) * smooth01(0.2, 0.4, abs(n.y))
    B = {"8": (["pearl", "eye"], [eyes], 1), "11": (["pearl", "eye"], [eyes], 1)}
    P["pearl"] = [k for k in P["pearl"] if k not in B]
    return M, P, B, "silver"

def queen():
    # 모르포 나비 날개 A2: a straight double-edged silver blade filled with blue morpho enamel between a silver rim and
    # a silver stem branching up it in pairs of veins; a silver lotus guard round an oval sapphire with four pearls,
    # small butterfly wings of blue enamel cells with pearls on their tips; a grip of black bands between silver rings
    # with one blue band; a silver pommel cage round a sapphire drop. Colours from queen_skin2_A2_front.png
    # (enamel #1a3ad8..#4060ff, sapphire #0c2ab0, pearl #f0eeec, black #1a1a1a, silver #c8c8cc).
    sheet_blade(dict(
        label="QUEEN", stem="queen_skin2_A2", grip="21", silver="1", enamel=("93", "94"),   # (50 51 are pearls)
        remove="1 2 10 48 42 30 43 67 59 58 60 66 61 36 56 62 57 65 47 53 52 54 63 44 49 55",
        z_outline=0.48, z_grid=0.43, z_cells=0.452, z_guard=0.445,
        # the side sheet: about 0.030 thick mid blade, 0.017 near the point - a lens, thin at both edges
        taper=([0.45, 0.80, 0.92, 1.0], [1.0, 1.0, 0.72, 0.45]),
        body=lambda u, v, taper: np.minimum(0.0006 + 0.30 * np.minimum(u, v), 0.0080 * taper),
        # 12-17 ("퀸 더 다듬어"): the sheet's stem, veins and rim are broader silver: the cells 1.5 sheet px smaller
        # all round; the enamel goes violet towards its edges, as drawn
        rope=(9, 0.0046), dome=(9, 0.0040), plateau=True, shrink=1.5, edge_tint=True,
        # the enamel: blue to violet (the sheet's lower cells turn purple: blue over green, not over red)
        cell=lambda px: ((px[..., 2] - px[..., 1]) > 0.25) & (px[..., 2] > 0.30)))
    M = {
        "silver": mat((0.80, 0.80, 0.83), 1.0, 0.12, ao=(0.22, 0.004)),
        # glassy blue enamel: darker where it turns from the light, bright electric blue where it faces it
        "enamel": mat((0.02, 0.05, 0.80), 0.0, 0.05, facets=((0.012, 0.010, 0.42), (0.10, 0.17, 1.0), 1.1),
                        glow=((0.36, 0.04, 0.92), "glow", 0.80)),
        "black": mat((0.012, 0.012, 0.015), 0.0, 0.12),
        "pearl": mat((0.84, 0.83, 0.82), 0.0, 0.18, mottle=((0.80, 0.80, 0.85), 22), ao=(0.40, 0.004)),
        "sapphire": mat((0.01, 0.03, 0.50), 0.0, 0.03, facets=((0.002, 0.008, 0.22), (0.05, 0.18, 0.95), 1.5)),
    }
    P = {
        # blade (1, cut anew in sheet_blade): rim, stem and veins; the guard (0), the grip's thin rings (34 26 29 32),
        # its collar (5), the pommel cage (6 8 9 3 11)
        "silver": parts("1 0 34 26 29 32 5 6 8 9 3 11"),
        # the blade's enamel (sheet_blade), the wings' cells (14 40 41 31 / 25 13 39), the grip's blue band (20)
        "enamel": parts("93 94 14 40 41 31 25 13 39 20"),
        "black": parts("21 27 24 23"),
        # top and bottom pearls (15 17, 35 16 64), side pearls (38 18 / 37 4), wing-tip pearls (46 50 33 / 7 45 51)
        "pearl": parts("15 17 35 16 64 38 18 37 4 46 50 33 7 45 51"),
        # the pommel's drop (19 / 22); the oval stone (28 / 12) below
        "sapphire": parts("19 22"),
    }
    # 28 / 12: Tripo's oval is a smooth dome; the sheet draws an oval brilliant, facet by facet. The dome goes and a
    # faceted oval of its size takes its place, front and back, its pavilion down into the guard.
    for k, new, sgn in (("28", "95", -1.0), ("12", "96", 1.0)):
        V = verts(k); bpy.data.objects.remove(obj(k))
        cx, cz = (V[:, 0].min() + V[:, 0].max()) / 2, (V[:, 2].min() + V[:, 2].max()) / 2
        wx, wz = V[:, 0].max() - V[:, 0].min(), V[:, 2].max() - V[:, 2].min()
        y_out = V[:, 1].min() if sgn < 0 else V[:, 1].max()
        brilliant(f"tripo_part_{new}", (cx, cz), 0.47 * wx, y_girdle=y_out - sgn * 0.0025, y_table=y_out + sgn * 0.0020,
                  y_culet=y_out - sgn * 0.010, sgn=sgn, ez=wz / wx)
        print(f"QUEEN oval {k} -> {new}: centre x {cx:.4f} z {cz:.4f} {wx:.4f} x {wz:.4f}")
        P["sapphire"].append(new)
    return M, P, {}, "silver"

def brilliant(name, c, R, y_girdle, y_table, y_culet, sgn, ez=1.0):
    """A round brilliant's crown (table, 8 star, 8 kite, 16 upper girdle facets) facing sgn * y, with a pavilion
    cone behind it down to the culet. Flat shaded, so every facet catches the light on its own. ez: the height over
    the width (an oval)."""
    import bmesh
    cx, cz = c
    def P_(r, ang, y): return (cx + r * math.cos(math.radians(ang)), y, cz + ez * r * math.sin(math.radians(ang)))
    y_mid = y_girdle + 0.55 * (y_table - y_girdle)
    T = [P_(0.52 * R, 45 * k + 22.5, y_table) for k in range(8)]
    Mk = [P_(0.80 * R, 45 * k, y_mid) for k in range(8)]
    G = [P_(R, 22.5 * j, y_girdle) for j in range(16)]
    Gb = [P_(R, 22.5 * j, y_girdle - sgn * 0.0012) for j in range(16)]
    cul = (cx, y_culet, cz)
    vs = T + Mk + G + Gb + [cul]
    iT, iM, iG, iB, iC = 0, 8, 16, 32, 48
    fs = [tuple(iT + k for k in range(8))]
    for k in range(8):
        fs.append((iT + (k - 1) % 8, iM + k, iT + k))                      # star
        fs.append((iT + k, iM + k, iG + 2 * k + 1)); fs.append((iT + k, iG + 2 * k + 1, iM + (k + 1) % 8))   # kite
        fs.append((iM + k, iG + (2 * k - 1) % 16, iG + 2 * k)); fs.append((iM + k, iG + 2 * k, iG + 2 * k + 1))  # upper girdle
    for j in range(16):
        fs.append((iG + j, iG + (j + 1) % 16, iB + (j + 1) % 16, iB + j))  # girdle band
        fs.append((iB + j, iB + (j + 1) % 16, iC))                         # pavilion
    me = bpy.data.meshes.new(name); me.from_pydata(vs, [], fs); me.update()
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = False
    me.update(); bpy.context.scene.collection.objects.link(bpy.data.objects.new(name, me))

# ---- material nodes (as ../paint_skin.py) ---------------------------------------------------------------------
def principled(m): return next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
def sock(node, ident, out=False):
    return next(s for s in (node.outputs if out else node.inputs) if s.identifier == ident)
def mix(nt, kind, fac, a, b, blend='MIX'):
    m = nt.nodes.new("ShaderNodeMix"); m.data_type = kind; t = "Color" if kind == "RGBA" else "Float"
    if kind == "RGBA": m.blend_type = blend
    for ident, v in (("Factor_Float", fac), ("A_" + t, a), ("B_" + t, b)):
        s = sock(m, ident)
        if isinstance(v, bpy.types.NodeSocket): nt.links.new(v, s)
        else: s.default_value = (*v, 1) if isinstance(v, tuple) else v
    return sock(m, "Result_" + t, True)

def chain(nt, spec):
    """Nodes for one material spec; returns (colour, metal, rough) output sockets."""
    rgb = nt.nodes.new("ShaderNodeRGB"); rgb.outputs[0].default_value = (*spec["rgb"], 1); col = rgb.outputs[0]
    met = nt.nodes.new("ShaderNodeValue"); met.outputs[0].default_value = spec["metal"]; met = met.outputs[0]
    rgh = nt.nodes.new("ShaderNodeValue"); rgh.outputs[0].default_value = spec["rough"]; rgh = rgh.outputs[0]
    tc = nt.nodes.new("ShaderNodeTexCoord")
    if "mottle" in spec:
        rgb2, scale = spec["mottle"]
        nz = nt.nodes.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = scale
        nz.inputs["Detail"].default_value = 6; nz.inputs["Roughness"].default_value = 0.6
        nt.links.new(tc.outputs["Object"], nz.inputs["Vector"])
        mr = nt.nodes.new("ShaderNodeMapRange"); mr.inputs["From Min"].default_value = 0.35; mr.inputs["From Max"].default_value = 0.70
        nt.links.new(nz.outputs["Fac"], mr.inputs["Value"])
        col = mix(nt, "RGBA", mr.outputs["Result"], col, rgb2)
    if "facets" in spec:
        # a fixed light from the upper left front; the back faces are folded onto the front (y -> -|y|) so both sides
        # shine alike. Shade = (n . light) remapped and sharpened by a power.
        dark, light, pw = spec["facets"]
        geo = nt.nodes.new("ShaderNodeNewGeometry")
        sp = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(geo.outputs["Normal"], sp.inputs[0])
        ab = nt.nodes.new("ShaderNodeMath"); ab.operation = 'ABSOLUTE'; nt.links.new(sp.outputs["Y"], ab.inputs[0])
        ng = nt.nodes.new("ShaderNodeMath"); ng.operation = 'MULTIPLY'; ng.inputs[1].default_value = -1
        nt.links.new(ab.outputs[0], ng.inputs[0])
        cb = nt.nodes.new("ShaderNodeCombineXYZ"); nt.links.new(sp.outputs["X"], cb.inputs["X"])
        nt.links.new(ng.outputs[0], cb.inputs["Y"])
        # the stones' ends glow on both, as drawn: facets facing down are folded up too (z -> |z|)
        az = nt.nodes.new("ShaderNodeMath"); az.operation = 'ABSOLUTE'; nt.links.new(sp.outputs["Z"], az.inputs[0])
        nt.links.new(az.outputs[0], cb.inputs["Z"])
        dt = nt.nodes.new("ShaderNodeVectorMath"); dt.operation = 'DOT_PRODUCT'; nt.links.new(cb.outputs[0], dt.inputs[0])
        lv_ = mathutils.Vector((-0.55, -0.62, 0.56)).normalized(); dt.inputs[1].default_value = lv_
        mr = nt.nodes.new("ShaderNodeMapRange"); mr.inputs["From Min"].default_value = 0.35; mr.inputs["From Max"].default_value = 1.0
        nt.links.new(dt.outputs["Value"], mr.inputs["Value"])
        pwn = nt.nodes.new("ShaderNodeMath"); pwn.operation = 'POWER'; pwn.inputs[1].default_value = pw
        nt.links.new(mr.outputs["Result"], pwn.inputs[0])
        col = mix(nt, "RGBA", pwn.outputs[0], dark, light)
    if "glow" in spec:
        # a bright colour mixed in by a vertex weight (absent on a mesh: no change)
        # and, optionally, a near-white core where the weight is highest (core: colour, from which weight)
        grgb, gattr, gmax = spec["glow"][:3]
        ga = nt.nodes.new("ShaderNodeAttribute"); ga.attribute_name = gattr
        gm = nt.nodes.new("ShaderNodeMath"); gm.operation = 'MULTIPLY'; gm.inputs[1].default_value = gmax
        nt.links.new(ga.outputs["Fac"], gm.inputs[0])
        col = mix(nt, "RGBA", gm.outputs[0], col, grgb)
        if len(spec["glow"]) > 3:
            crgb, c0 = spec["glow"][3:5]
            cr = nt.nodes.new("ShaderNodeMapRange"); cr.interpolation_type = 'SMOOTHSTEP'
            cr.inputs["From Min"].default_value = c0; cr.inputs["From Max"].default_value = 1.0
            nt.links.new(ga.outputs["Fac"], cr.inputs["Value"])
            col = mix(nt, "RGBA", cr.outputs["Result"], col, crgb)
    if "shards" in spec:
        # crystal shards: each Voronoi cell its own shade between a dark and a light colour, the cells drawn out
        # along the blade (stretch: their height against their width)
        dark, light, scale, stretch = spec["shards"]
        mp = nt.nodes.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (scale, scale, scale * stretch)
        nt.links.new(tc.outputs["Object"], mp.inputs["Vector"])
        vo = nt.nodes.new("ShaderNodeTexVoronoi"); nt.links.new(mp.outputs[0], vo.inputs["Vector"])
        bw = nt.nodes.new("ShaderNodeRGBToBW"); nt.links.new(vo.outputs["Color"], bw.inputs[0])
        col = mix(nt, "RGBA", bw.outputs[0], dark, light)
    if "veins" in spec:
        # marble veins: the troughs of distorted diagonal bands, kept thin (width = how much of each band is vein)
        rgb3, scale, width = spec["veins"]
        wv = nt.nodes.new("ShaderNodeTexWave"); wv.wave_type = 'BANDS'; wv.bands_direction = 'DIAGONAL'
        wv.inputs["Scale"].default_value = scale; wv.inputs["Distortion"].default_value = 18
        wv.inputs["Detail"].default_value = 6; wv.inputs["Detail Scale"].default_value = 1.2
        nt.links.new(tc.outputs["Object"], wv.inputs["Vector"])
        mv = nt.nodes.new("ShaderNodeMapRange"); mv.inputs["From Min"].default_value = 0.0
        mv.inputs["From Max"].default_value = width; mv.inputs["To Min"].default_value = 0.7
        mv.inputs["To Max"].default_value = 0.0
        nt.links.new(wv.outputs["Fac"], mv.inputs["Value"])
        col = mix(nt, "RGBA", mv.outputs["Result"], col, rgb3)
    if "ao" in spec:
        strength, dist = spec["ao"]
        ao = nt.nodes.new("ShaderNodeAmbientOcclusion"); ao.only_local = True; ao.samples = 16
        ao.inputs["Distance"].default_value = dist
        dark = mix(nt, "RGBA", 1.0, col, (1 - strength,) * 3, 'MULTIPLY')
        col = mix(nt, "RGBA", ao.outputs["AO"], dark, col)
    return col, met, rgh

def finish(m, nt, col, met, rgh):
    """Name the outputs the bake reads and wire the preview."""
    oc = nt.nodes.new("ShaderNodeMix"); oc.data_type = 'RGBA'; oc.name = "OUT_ALB"
    sock(oc, "Factor_Float").default_value = 0.0; nt.links.new(col, sock(oc, "A_Color"))
    om = nt.nodes.new("ShaderNodeMath"); om.operation = 'ADD'; om.name = "OUT_MET"; nt.links.new(met, om.inputs[0]); om.inputs[1].default_value = 0
    orr = nt.nodes.new("ShaderNodeMath"); orr.operation = 'ADD'; orr.name = "OUT_RGH"; nt.links.new(rgh, orr.inputs[0]); orr.inputs[1].default_value = 0
    b = principled(m)
    nt.links.new(sock(oc, "Result_Color", True), b.inputs["Base Color"])
    nt.links.new(om.outputs[0], b.inputs["Metallic"]); nt.links.new(orr.outputs[0], b.inputs["Roughness"])

def material(name, specs, attrs=()):
    """One spec, or several blended in order by the named vertex weights (attrs[i] takes specs[i + 1] in)."""
    m = bpy.data.materials.new(f"{PIECE}2_{name}"); m.use_nodes = True; nt = m.node_tree
    col, met, rgh = chain(nt, specs[0])
    for spec, attr in zip(specs[1:], attrs):
        c2, m2, r2 = chain(nt, spec)
        at = nt.nodes.new("ShaderNodeAttribute"); at.attribute_name = attr; f = at.outputs["Fac"]
        col = mix(nt, "RGBA", f, col, c2); met = mix(nt, "FLOAT", f, met, m2); rgh = mix(nt, "FLOAT", f, rgh, r2)
    finish(m, nt, col, met, rgh); return m

def blur(me, w, passes):
    nbr = [[] for _ in me.vertices]
    for e in me.edges:
        a, b = e.vertices; nbr[a].append(b); nbr[b].append(a)
    for _ in range(passes):
        w = [0.5 * w[i] + 0.5 * (sum(w[j] for j in nbr[i]) / len(nbr[i]) if nbr[i] else w[i]) for i in range(len(w))]
    return w

# ---- run --------------------------------------------------------------------------------------------------------
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.join(HERE, PIECE, SRC))
for o in objs():
    mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw
for o in [o for o in bpy.data.objects if o.type != 'MESH']: bpy.data.objects.remove(o)
for o in objs():
    o.data.transform(o.matrix_world); o.matrix_world = mathutils.Matrix()
for m in list(bpy.data.materials): bpy.data.materials.remove(m)

MATS, PARTS, BLENDS, DEFAULT = {"Rook": rook, "King": king, "Bishop": bishop, "Knight": knight, "Queen": queen}[PIECE]()
plain = {n: material(n, [s]) for n, s in MATS.items()}
part_of = {}
for n, ks in PARTS.items():
    for k in ks:
        if k in part_of: print(f"WARNING part {k} listed twice: {part_of[k]} and {n}")
        part_of[k] = n
fallback = []
for o in sorted(objs(), key=lambda o: -len(o.data.polygons)):
    k = key(o); me = o.data; me.materials.clear()
    if k in BLENDS:
        names, fns, passes = BLENDS[k]; attrs = []
        for i, fn in enumerate(fns):
            w = blur(me, [fn(v.co, v.normal) for v in me.vertices], passes)
            a = me.attributes.new(f"skinw{i}", 'FLOAT', 'POINT')
            a.data.foreach_set("value", w); attrs.append(a.name)
        me.materials.append(material(f"{'_'.join(names)}_{k}", [MATS[n] for n in names], attrs))
        o["skin_material"] = ">".join(names)
        if k in part_of: print(f"WARNING part {k} both blended and listed as {part_of[k]}")
        continue
    n = part_of.get(k)
    if n is None: n = DEFAULT; fallback.append(f"{k}:{len(me.polygons)}")
    me.materials.append(plain[n]); o["skin_material"] = n
print("DEFAULT", DEFAULT, "parts", " ".join(fallback))
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, PIECE, f"{L}_skin2_painted.blend"))

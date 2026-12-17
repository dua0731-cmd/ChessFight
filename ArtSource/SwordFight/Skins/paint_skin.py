# Sword skins (king / rook / bishop / knight): paint the Tripo parts (<piece>_skin_tripo.glb, made with part
# segmentation on and no texture) part by part, after the Codex concept the model was made from (<piece>_skin_front.png).
# Run: blender -b --python paint_skin.py -- <King|Rook|Bishop|Knight>   -> <Piece>/<piece>_skin_painted.blend
# The queen has her own hand-tuned script (Queen/paint_queen_skin.py).
#
# Every material ends in three named nodes that build_skin.py bakes from: OUT_ALB (colour), OUT_MET (metallic) and
# OUT_RGH (roughness). 12-04 (user on the queen: "색을 좀 더 자연스럽게 이어지게"): where one Tripo part holds two
# colours the change is a per-vertex weight blurred over the mesh (blend parts below), never a hard per-face split;
# jade, stone, ice and glass carry a soft noise and carved metal a little crevice shade, so nothing reads as one flat
# colour. Part numbers were read off labelled renders of each GLB (tripo_part_<n>).
import bpy, math, mathutils, os, random, sys
from mathutils.kdtree import KDTree
HERE = os.path.dirname(os.path.abspath(__file__))
PIECE = sys.argv[sys.argv.index("--") + 1]
L = PIECE.lower()

def smooth01(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0))); return t * t * (3 - 2 * t)
def mat(rgb, metal, rough, **kw): return dict(rgb=rgb, metal=metal, rough=rough, **kw)
def parts(s): return s.split()

def sheet_rows(side):
    """The concept picture <piece>_skin_<side>.png row by row: each row's height z (0 pommel .. 1 tip) and the sword's
    left / right edge on it, in sword heights from the picture's left edge (smoothed over 5 rows); plus the pixels."""
    import numpy as np
    im = bpy.data.images.load(os.path.join(HERE, PIECE, f"{L}_skin_{side}.png")); w, h = im.size
    px = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)[..., :3]; bpy.data.images.remove(im)
    m = px.min(axis=2) < 0.93; ys = np.nonzero(m.any(axis=1))[0]; rb, rt = int(ys.min()), int(ys.max()); sc = float(rt - rb)
    rows = np.arange(rb, rt + 1); lo = np.full(len(rows), np.nan); hi = np.full(len(rows), np.nan)
    for i, r in enumerate(rows):
        c = np.nonzero(m[r])[0]
        if len(c): lo[i], hi[i] = c.min() / sc, (c.max() + 1) / sc
    ok = ~np.isnan(lo); z = (rows - rb) / sc
    lo = np.interp(z, z[ok], lo[ok]); hi = np.interp(z, z[ok], hi[ok])
    k5 = np.ones(5) / 5
    lo_s = np.convolve(np.pad(lo, 2, mode='edge'), k5, mode='valid'); hi_s = np.convolve(np.pad(hi, 2, mode='edge'), k5, mode='valid')
    lo_s[-2:], hi_s[-2:] = lo[-2:], hi[-2:]                   # keep the point itself
    return dict(z=z, lo=lo_s, hi=hi_s, rows=rows, px=px, mask=m, sc=sc)

def sharpen_tip(z_a, z_t, fit=(0.80, 0.90), blend=0.03, k_end=1.0):
    """12-05 (user: "칼 끝을 시트처럼 날카롭게"): Tripo rounded the blade's point into a blunt cap, and seen from the side
    the point is a thick bullet where the concept draws a needle. Every part is reshaped height by height above z_a:
    across (x) the blade's two edges move onto the front picture's edges (the picture scaled onto the model by a fit of
    both edges over `fit`, blended in over `blend`); above z_t the thickness (y) follows the side picture's taper, from
    the model's own thickness at z_t down to k_end times the picture's thickness at the point."""
    import numpy as np
    F = sheet_rows("front"); Sd = sheet_rows("side")
    allv = []
    for o in objs():
        A = np.empty(len(o.data.vertices) * 3); o.data.vertices.foreach_get("co", A); allv.append((o, A.reshape(-1, 3)))
    V = np.vstack([A for _, A in allv]); V = V[V[:, 2] > fit[0] - 0.01]
    zb = np.arange(fit[0], 1.0 + 1e-9, 0.002); st = np.full((len(zb), 4), np.nan)
    for i, z in enumerate(zb):
        s = V[np.abs(V[:, 2] - z) < (0.001 if z < 0.999 else 0.0015)]
        if len(s): st[i] = (s[:, 0].min(), s[:, 0].max(), s[:, 1].min(), s[:, 1].max())
    ok = ~np.isnan(st[:, 0])
    for j in range(4): st[:, j] = np.interp(zb, zb[ok], st[ok, j])
    sm = st.copy(); sm[1:-2] = (st[:-3] + st[1:-2] + st[2:-1]) / 3        # 3-bin average, the point kept
    lo_m, hi_m, yc_m, T_m = sm[:, 0], sm[:, 1], (sm[:, 2] + sm[:, 3]) / 2, sm[:, 3] - sm[:, 2]
    fz = zb[(zb >= fit[0]) & (zb <= fit[1])]; fi = np.nonzero((zb >= fit[0]) & (zb <= fit[1]))[0]
    X = np.r_[np.interp(fz, F["z"], F["lo"]), np.interp(fz, F["z"], F["hi"])]; Y = np.r_[lo_m[fi], hi_m[fi]]
    kx, a = np.polyfit(X, Y, 1)
    lo_t = a + kx * np.interp(zb, F["z"], F["lo"]); hi_t = a + kx * np.interp(zb, F["z"], F["hi"])
    S = np.interp(zb, Sd["z"], Sd["hi"] - Sd["lo"])
    ky_a = float(np.interp(z_t, zb, T_m) / np.interp(z_t, zb, S))
    ky = ky_a + (k_end - ky_a) * np.array([smooth01(z_t, 1.0, z) for z in zb])
    T_t = np.where(zb > z_t, np.minimum(T_m, ky * S), T_m); ratio = T_t / np.maximum(T_m, 1e-6)
    print(f"TIP {PIECE} front fit kx {kx:.3f} offset {a:+.4f}; side ky {ky_a:.2f} at z {z_t} -> {k_end}")
    for z in (z_a, 0.95, 0.97, 0.98, 0.99, 1.0):
        i = int(np.argmin(np.abs(zb - z)))
        print(f"  z {zb[i]:.3f} x {lo_m[i]:+.4f}..{hi_m[i]:+.4f} -> {lo_t[i]:+.4f}..{hi_t[i]:+.4f}  thick {T_m[i]:.4f} -> {T_t[i]:.4f}")
    for o, A in allv:
        sel = A[:, 2] > z_a
        if not sel.any(): continue
        z = A[sel, 2]; lm = np.interp(z, zb, lo_m); hm = np.interp(z, zb, hi_m)
        f = np.array([smooth01(z_a, z_a + blend, q) for q in z])
        lo = lm + (np.interp(z, zb, lo_t) - lm) * f; hi = hm + (np.interp(z, zb, hi_t) - hm) * f
        A[sel, 0] = lo + (A[sel, 0] - lm) / np.maximum(hm - lm, 1e-5) * (hi - lo)
        yc = np.interp(z, zb, yc_m); A[sel, 1] = yc + (A[sel, 1] - yc) * np.interp(z, zb, ratio)
        o.data.vertices.foreach_set("co", A.ravel()); o.data.update()

# ---- materials --------------------------------------------------------------------------------------------------
# Optional keys: mottle=(rgb2, noise scale) a soft second colour through the surface; fleck=(rgb, metal, rough, cell
# scale, size) small specks of another material; ao=(strength, distance) darker crevices (the part's own shape only).
GOLD = mat((0.90, 0.60, 0.14), 1.0, 0.26, mottle=((0.78, 0.48, 0.09), 60), ao=(0.55, 0.006))
SILVER = mat((0.80, 0.82, 0.86), 1.0, 0.18, ao=(0.45, 0.005))

def king_blade():
    """12-04 (user: "킹 칼도 시트랑 비교해가면서 계속 맞춰"): the Tripo blade's jade panel (6) and silver edge (4) met
    along a wavering line and the edge itself was wavy; a clean blade of the same outline takes their place, as on
    king_skin_front.png: a flat jade panel and a straight silver bevel of the sheet's width (about 15 px of the
    sheet = 0.011 here). The gold rib and frets stay the Tripo part 0 on top. Returns the jade/silver weight."""
    import numpy as np
    edge = np.array([v.co[:] for v in obj("4").data.vertices])
    def measured(z):
        s = edge[np.abs(edge[:, 2] - z) < 0.004]
        return ((s[:, 0].max() - s[:, 0].min()) / 2, (s[:, 0].max() + s[:, 0].min()) / 2) if len(s) else (0.0, 0.0)
    zf = np.linspace(0.40, 0.86, 47); m = np.array([measured(z) for z in zf])
    ka, kb = np.polyfit(zf, m[:, 0], 1); xc = float(np.median(m[:, 1]))
    # 12-05 (user: "칼 끝을 시트처럼 날카롭게 … 특히 킹은 뭉툭해서 꼼꼼히"): the point was Tripo's, which ends in a flat
    # cap (still 13 mm wide at the very top). Above z 0.76 the outline is now the sheet's own (front and back pictures,
    # scaled onto the blade by its straight part): a gothic-arch point closing to nothing at the tip. The jade panel
    # follows the sheet too: its silver frame widens upward and the jade closes to a point just above the gold rib
    # (z ~0.958); from there to the tip the sheet draws a thin dark ridge line (lum ~0.35 on silver ~0.8).
    SH = [sheet_rows(s) for s in ("front", "back")]
    for f in SH:
        px, mk = f["px"], f["mask"]; g = []
        for r, lo, hi in zip(f["rows"], f["lo"], f["hi"]):
            p = px[r]; q = np.nonzero((p[:, 1] > p[:, 0] + 0.06) & (p[:, 1] > p[:, 2] + 0.04) & mk[r])[0]
            g.append(np.abs(q - (lo + hi) / 2 * f["sc"]).max() / f["sc"] if len(q) else 0.0)
        f["green"] = np.convolve(np.pad(np.array(g), 2, mode='edge'), np.ones(5) / 5, mode='valid')
    def sheet_hw(z): return float(np.mean([np.interp(z, f["z"], (f["hi"] - f["lo"]) / 2) for f in SH]))
    def sheet_jade(z): return float(np.mean([np.interp(z, f["z"], f["green"]) for f in SH]))
    kx = float(np.mean([(ka * z + kb) / sheet_hw(z) for z in np.linspace(0.70, 0.82, 13)]))
    print("KING TIP sheet scale", round(kx, 3), "half width at z .90/.95/.98/.995:",
          [round(kx * sheet_hw(z), 4) for z in (0.90, 0.95, 0.98, 0.995)])
    def hw(z):
        line = ka * z + kb
        if z <= 0.76: return line
        f = smooth01(0.76, 0.84, z); return max(0.0004, (1 - f) * line + f * kx * sheet_hw(z))
    def band(h): return min(0.0110, 0.55 * h)                    # silver bevel width below z 0.76
    def jade(z):                                                 # the jade panel's half width (paint), 0 above it
        h = hw(z); old = h - band(h)
        if z <= 0.76: return old
        j = kx * sheet_jade(z); f = smooth01(0.76, 0.84, z); v = (1 - f) * old + f * j
        return v if j > 0.0002 or z < 0.9 else 0.0
    E, EPS, RIDGE = 0.0008, 0.0006, 0.0009
    def ring(z):
        h = hw(z); J = min(max(jade(z), RIDGE), h - 0.0015); J = max(J, 0.2 * h); B = h - J
        eps = min(EPS, 0.3 * B); k = min(1.0, h / 0.040) ** 0.6
        Tc, Tj = 0.0085 * k, 0.0072 * k
        half = [(0.0, Tc), (J / 3, Tc - (Tc - Tj) / 3), (2 * J / 3, Tc - 2 * (Tc - Tj) / 3), (J, Tj),
                (J + eps, Tj - (Tj - E) * eps / B), (h - B / 2, (Tj + E) / 2), (h, E)]
        cols = [(-x, t) for x, t in half[:0:-1]] + half
        return [(xc + x, -t, z) for x, t in cols] + [(xc + x, t, z) for x, t in cols[::-1]]
    zs = list(np.r_[np.linspace(0.355, 0.95, 150), np.linspace(0.9525, 0.9995, 60)])
    verts = []; faces = []
    for z in zs: verts += ring(float(z))
    n = len(verts) // len(zs)
    for r in range(len(zs) - 1):
        for i in range(n): faces.append((r * n + i, r * n + (i + 1) % n, (r + 1) * n + (i + 1) % n, (r + 1) * n + i))
    tipv = len(verts); verts.append((xc, 0.0, 1.0)); top = (len(zs) - 1) * n
    for i in range(n): faces.append((top + i, top + (i + 1) % n, tipv))
    me = bpy.data.meshes.new("tripo_part_99"); me.from_pydata(verts, [], faces); me.update()
    bpy.context.scene.collection.objects.link(bpy.data.objects.new("tripo_part_99", me))
    for k in ("4", "6"): bpy.data.objects.remove(obj(k))
    def w(co):
        J = jade(co.z)
        if J <= 0.0002: return 1.0
        return smooth01(J + 0.1 * EPS, J + 0.9 * EPS, abs(co.x - xc))
    def ridge(co):
        return ((1.0 - smooth01(0.6 * RIDGE, RIDGE, abs(co.x - xc))) * smooth01(0.955, 0.959, co.z)
                * (1.0 - smooth01(0.993, 0.997, co.z)))
    return w, ridge

def king():
    # Colours measured off king_skin_front.png (12-04): mid green jade with fine gold dust, black-green lacquer grip.
    M = {
        "jade": mat((0.018, 0.055, 0.018), 0.0, 0.16, mottle=((0.040, 0.100, 0.036), 22),
                    fleck=((0.90, 0.62, 0.16), 1.0, 0.25, 450, 0.12)),
        "gold": GOLD, "silver": SILVER,
        # 12-05: re-measured on the sheet's grip (darkest 40 %): an olive black-green, glossy (sharp highlights).
        "lacquer": mat((0.010, 0.015, 0.006), 0.0, 0.18, mottle=((0.020, 0.029, 0.013), 40)),
    }
    blade_w, blade_ridge = king_blade()
    M["ridge"] = mat((0.26, 0.26, 0.28), 1.0, 0.40)            # the sheet's dark line up the point
    P = {"jade": parts("10 11 12 14 20 21 23 24 26"), "lacquer": parts("5 17")}
    # The left guard tip's jade block is moulded into the gold arm (part 1); the right one is its own parts (21 24 26):
    # the left block is where the right block's mirror image lies.
    kd_pts = [v.co for k in ("21", "24", "26") for v in obj(k).data.vertices]
    kd = KDTree(len(kd_pts))
    for i, p in enumerate(kd_pts): kd.insert((-p.x, p.y, p.z), i)
    kd.balance()
    # 12-04: near the mirrored block only part of the left block came out jade (it is not an exact mirror): jade is
    # now everything inside the mirrored block's box that lies near its surface.
    lo3 = [min(-p.x for p in kd_pts), min(p.y for p in kd_pts), min(p.z for p in kd_pts)]
    hi3 = [max(-p.x for p in kd_pts), max(p.y for p in kd_pts), max(p.z for p in kd_pts)]
    def left_block(co):
        out = max(max(lo3[i] - co[i], co[i] - hi3[i], 0.0) for i in range(3))
        return (1.0 - smooth01(0.0, 0.0015, out)) * (1.0 - smooth01(0.005, 0.008, kd.find(co)[2]))
    B = {"1": (["gold", "jade"], [lambda co, n: left_block(co)], 2),
         "99": (["jade", "silver", "ridge"], [lambda co, n: blade_w(co), lambda co, n: blade_ridge(co)], 0)}
    # 12-04 (user: "킹 손잡이 부분 텍스쳐 잘못 된 부분 자연스럽게 이어주고"): the grip's Tripo parts (lacquer 5 17,
    # wire 15 16, the collars 3 9) cut across wire and lacquer in jagged flaps. On the grip the colour now follows the
    # shape: what stands out of the lacquer cylinder is gold wire, the cylinder itself lacquer.
    import numpy as np
    g = np.array([v.co[:] for k in ("5", "17") for v in obj(k).data.vertices])
    mid = g[(g[:, 2] > 0.17) & (g[:, 2] < 0.23)]
    gx = (mid[:, 0].min() + mid[:, 0].max()) / 2; gy = (mid[:, 1].min() + mid[:, 1].max()) / 2
    # The cylinder is not quite round, so its surface radius is taken per height and per direction round the axis
    # (the lower part of each bin's radii: the lacquer skin, not the wire on it nor the core inside).
    G = np.array([v.co[:] for k in ("5", "17", "15", "16") for v in obj(k).data.vertices])
    rad = np.hypot(G[:, 0] - gx, G[:, 1] - gy); ang = np.arctan2(G[:, 1] - gy, G[:, 0] - gx)
    ZB = np.arange(0.135, 0.2551, 0.006); AB = 24; R0 = np.full((len(ZB), AB), np.nan)
    for i, z in enumerate(ZB):
        sel = np.abs(G[:, 2] - z) < 0.004; r_s = rad[sel]; a_s = ang[sel]
        keep = r_s > 0.9 * np.percentile(r_s, 95); r_s = r_s[keep]; a_s = a_s[keep]
        bins = ((a_s + math.pi) / (2 * math.pi) * AB).astype(int) % AB
        for j in range(AB):
            rb = r_s[bins == j]
            if len(rb) >= 4: R0[i, j] = np.percentile(rb, 15)
        if not np.all(np.isnan(R0[i])): R0[i, np.isnan(R0[i])] = np.nanmean(R0[i])
    good = [i for i in range(len(ZB)) if not np.isnan(R0[i, 0])]
    print("KING GRIP rows", len(good), "of", len(ZB))
    for i in range(len(ZB)):
        if np.isnan(R0[i, 0]): R0[i] = R0[min(good, key=lambda g: abs(g - i))]
    for _ in range(2):
        R0 = (2 * R0 + np.roll(R0, 1, 1) + np.roll(R0, -1, 1)) / 4
        R0 = (2 * R0 + np.vstack([R0[:1], R0[:-1]]) + np.vstack([R0[1:], R0[-1:]])) / 4
    print("KING GRIP axis", round(gx, 4), round(gy, 4), "radius", round(float(R0.min()), 4), "..", round(float(R0.max()), 4))
    def wire(co, outside):
        if not ZB[0] <= co.z <= ZB[-1]: return outside
        fz = (co.z - ZB[0]) / 0.006; i0 = min(int(fz), len(ZB) - 2); tz = fz - i0
        fa = (math.atan2(co.y - gy, co.x - gx) + math.pi) / (2 * math.pi) * AB - 0.5; j0 = math.floor(fa); ta = fa - j0
        j0 %= AB; j1 = (j0 + 1) % AB
        r0 = ((1 - tz) * ((1 - ta) * R0[i0, j0] + ta * R0[i0, j1]) + tz * ((1 - ta) * R0[i0 + 1, j0] + ta * R0[i0 + 1, j1]))
        return smooth01(r0 + 0.0005, r0 + 0.0012, math.hypot(co.x - gx, co.y - gy))
    # 12-05 (user: "시트랑 대조해 가면서 최대한 시트랑 맞춰"): the sheet's grip wire is a twisted gold rope. Its grooves
    # are painted across the wire: lines about 60 degrees off the wire's rise, about 3 mm apart along it.
    M["wiregold"] = dict(GOLD, rope=(gx, gy, 42.0, 283.5, 0.8))
    for k in ("5", "17"): B[k] = (["lacquer", "wiregold"], [lambda co, n: wire(co, 0.0)], 1)
    for k in ("15", "16"): B[k] = (["lacquer", "wiregold"], [lambda co, n: wire(co, 1.0)], 1)
    for k in ("3", "9"): B[k] = (["lacquer", "gold"], [lambda co, n: wire(co, 1.0)], 1)
    return M, P, B, "gold"

def rook():
    # 12-04 (user: "룩도 시트처럼 더 다듬어"): colours measured off rook_skin_front.png. The sheet's blade is a pale,
    # greyish ice-teal and its frost vines are the same ice only a little lighter (the carving shows, not white paint);
    # the castle is blue-grey stone with snow on the caps only; a silver rail runs under the guard's battlements.
    # Values sit a little under the sheet's because the sheet is lit (the game's sun + sky add about a fifth).
    M = {
        "silver": mat((0.74, 0.77, 0.81), 1.0, 0.22, ao=(0.45, 0.005)),
        "panel": mat((0.15, 0.32, 0.36), 0.0, 0.30, mottle=((0.26, 0.48, 0.53), 16)),
        "frost": mat((0.27, 0.47, 0.53), 0.0, 0.45, mottle=((0.36, 0.57, 0.63), 45), ao=(0.45, 0.004)),
        "crystal": mat((0.30, 0.55, 0.65), 0.0, 0.08, mottle=((0.55, 0.77, 0.85), 30)),
        "stone": mat((0.15, 0.26, 0.33), 0.0, 0.70, mottle=((0.25, 0.35, 0.41), 35), ao=(0.70, 0.006)),
        "snow": mat((0.74, 0.78, 0.83), 0.0, 0.75, mottle=((0.64, 0.70, 0.77), 70)),
        "teal": mat((0.008, 0.100, 0.135), 0.0, 0.45, mottle=((0.014, 0.150, 0.195), 90)),
        # 12-05: the sheet's windows are deep blue-teal stone in shadow, not black holes.
        "window": mat((0.030, 0.075, 0.105), 0.0, 0.85, mottle=((0.040, 0.095, 0.130), 35)),
    }
    sharpen_tip(0.93, 0.95)                                      # the point: as rook_skin_front / _side.png
    import numpy as np
    # 12-05 (user: "다른 칼들도 손잡이 부분 … 시트랑 맞춰"): the grip's wrap shows fine slanted strokes on the sheet.
    core = np.array([v.co[:] for k in ("16", "43") for v in obj(k).data.vertices])
    X = core[(core[:, 2] > 0.19) & (core[:, 2] < 0.29)]
    A = np.c_[2 * X[:, 0], 2 * X[:, 1], np.ones(len(X))]; gx, gy = np.linalg.lstsq(A, X[:, 0] ** 2 + X[:, 1] ** 2, rcond=None)[0][:2]
    M["teal"]["rope"] = (gx, gy, -50.0, 142.9, 0.35)
    P = {
        "silver": parts("1 3 36 42"),
        "panel": parts("9 29"),
        "frost": parts("7 10 15 18 20 22 27 28 34 48 54 55 56 58 63 68 69 71 73 74 75 77"),
        "crystal": parts("12 13 14 19 24 32 35 39 45 57 79 80"),
        "snow": parts("8 11"), "teal": parts("16 43"), "window": parts("62 78"),
    }
    snow = lambda co, n: smooth01(0.72, 0.93, n.z)               # snow only on faces that look well up
    # The blade body (1) carries one frost leaf of its own on the back, raised past the silver rim.
    B = {"1": (["silver", "frost"], [lambda co, n: smooth01(0.0165, 0.0190, co.y)], 1)}
    # 12-05: Tripo's grip bands (41 44 66 and the back piece 64, painted ice before) were broken pieces of a helix that
    # did not meet round the back. The sheet draws two silver straps, each a ring tilted the same way (rising to the
    # right on the front, falling to the right on the back). Two clean tilted rings take their place, laid on the
    # grip's surface, at the heights and tilt of Tripo's front pieces (centres z 0.2268 / 0.2887, tilt 12 mm).
    # The wrap under them (16, 43) kept creases where the broken bands had been, so it is a clean round wrap now as
    # well (the sheet's grip is a plain cylinder): its radius follows Tripo's wrap (a straight taper fitted over its
    # height), from inside the lower collar (42) to inside the upper one (36).
    import bmesh
    zs_ = np.arange(0.175, 0.3451, 0.01); rz = []
    for z in zs_:
        m = np.abs(core[:, 2] - z) < 0.005; rz.append(np.percentile(np.hypot(core[m, 0] - gx, core[m, 1] - gy), 60))
    ka, kb = np.polyfit(zs_, rz, 1)
    def core_r(z): return ka * z + kb
    print("ROOK WRAP radius", round(core_r(0.166), 4), "->", round(core_r(0.350), 4))
    def mesh_obj(name, verts, faces):
        me = bpy.data.meshes.new(name); me.from_pydata(verts, [], faces); me.update()
        bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bm.to_mesh(me); bm.free()
        me.update(); bpy.context.scene.collection.objects.link(bpy.data.objects.new(name, me))
    SEG = 96; zw = np.linspace(0.166, 0.350, 93); verts = []; faces = []
    for z in zw:
        for i in range(SEG):
            t = 2 * math.pi * i / SEG; verts.append((gx + core_r(z) * math.sin(t), gy - core_r(z) * math.cos(t), z))
    for r_ in range(len(zw) - 1):
        for i in range(SEG):
            j = (i + 1) % SEG; faces.append((r_ * SEG + i, r_ * SEG + j, (r_ + 1) * SEG + j, (r_ + 1) * SEG + i))
    for k in ("16", "43"): bpy.data.objects.remove(obj(k))
    mesh_obj("tripo_part_96", verts, faces); P["teal"] = parts("96")
    def strap(name, zc, tilt, half=0.0090, sink=0.0015, proud=0.0030, bev=0.0012, steps=144):
        ts = np.linspace(-math.pi, math.pi, steps, endpoint=False); zm = zc + tilt * np.sin(ts); base = core_r(zm)
        T = sink + proud
        prof = [(-half, 0.0), (-half, T - bev), (-half + 0.3 * bev, T - 0.3 * bev), (-half + bev, T),
                (half - bev, T), (half - 0.3 * bev, T - 0.3 * bev), (half, T - bev), (half, 0.0)]
        verts = []
        for t, z, b in zip(ts, zm, base):
            ri = b - sink
            for dz, dr in prof: verts.append((gx + (ri + dr) * math.sin(t), gy - (ri + dr) * math.cos(t), z + dz))
        n_ = len(prof); faces = []
        for i in range(steps):
            j = (i + 1) % steps
            for p in range(n_):
                q = (p + 1) % n_; faces.append((i * n_ + p, j * n_ + p, j * n_ + q, i * n_ + q))
        mesh_obj(name, verts, faces)
        print("ROOK STRAP", name, "surface r", round(float(base.min()), 4), "..", round(float(base.max()), 4))
    for k in ("41", "44", "64", "66"): bpy.data.objects.remove(obj(k))
    strap("tripo_part_97", 0.2268, 0.0120); strap("tripo_part_98", 0.2887, 0.0120)
    for k in ("97", "98"): B[k] = (["silver", "snow"], [snow], 1)
    # 12-05: the pommel tower (2): its windows are recesses in the wall (the tower is oval, so the wall's radius is
    # taken per direction); under the silver base ring Tripo left a bulge of stone, which the sheet does not have.
    tw = obj("2").data
    TV = np.array([v.co[:] for v in tw.vertices]); TN = np.array([v.normal[:] for v in tw.vertices])
    tcx, tcy = TV[:, 0].mean(), TV[:, 1].mean()
    tr = np.hypot(TV[:, 0] - tcx, TV[:, 1] - tcy); tth = np.degrees(np.arctan2(TV[:, 0] - tcx, -(TV[:, 1] - tcy)))
    outw = (TN[:, 0] * (TV[:, 0] - tcx) + TN[:, 1] * (TV[:, 1] - tcy)) / np.maximum(tr, 1e-6) > 0.3
    TB = np.arange(-180, 180, 6); WR = np.zeros(len(TB))
    for i, t0 in enumerate(TB):
        m = outw & (TV[:, 2] > 0.028) & (TV[:, 2] < 0.085) & (tth >= t0) & (tth < t0 + 6); WR[i] = np.percentile(tr[m], 90)
    for _ in range(2): WR = (2 * WR + np.roll(WR, 1) + np.roll(WR, -1)) / 4
    def recess(co, n):
        r = math.hypot(co.x - tcx, co.y - tcy); t = math.degrees(math.atan2(co.x - tcx, -(co.y - tcy)))
        d = float(np.interp(t, TB + 3, WR, period=360)) - r
        return smooth01(0.0025, 0.0050, d) * smooth01(0.036, 0.042, co.z) * (1.0 - smooth01(0.074, 0.079, co.z))
    B["2"] = (["stone", "window", "silver", "snow"], [recess, lambda co, n: 1.0 - smooth01(0.0045, 0.0075, co.z), snow], 1)
    for k in parts("31 30 33 76 50 51 52 59 5 40"):
        B[k] = (["stone", "snow"], [snow], 2)
    # The guard wings (0, 6): their lowest step (z under 0.411, standing proud of the wall) is the silver rail.
    for k in ("0", "6"):
        B[k] = (["stone", "silver", "snow"], [lambda co, n: 1.0 - smooth01(0.4098, 0.4112, co.z), snow], 1)
    # The guard's middle block (4): rail across z 0.376-0.4075, icicles hanging under it.
    B["4"] = (["stone", "silver", "crystal", "snow"],
              [lambda co, n: smooth01(0.3745, 0.3765, co.z) * (1.0 - smooth01(0.4068, 0.4082, co.z)),
               lambda co, n: 1.0 - smooth01(0.3725, 0.3745, co.z), snow], 1)
    # The pommel tower's crown: stone blocks with icicles hanging under them.
    for k in parts("17 21 23 25 26 37 38 46 47 49 53 60 61 65 67 70 72"):
        B[k] = (["stone", "crystal", "snow"], [lambda co, n: 1.0 - smooth01(0.095, 0.104, co.z), snow], 2)
    return M, P, B, "stone"

# ---- clean outlines on a pixel grid (the knight blade's bolt) -------------------------------------------------------
# Grid images are [z, x] arrays with pixel centres at whole coordinates; outlines are (x, z) points in pixels.
import numpy as np
def grid_dil(m, r, st):
    """Grow a mask by a disc of radius r (st = pixel size)."""
    n = int(math.ceil(r / st)); o = m.copy()
    for i in range(-n, n + 1):
        for j in range(-n, n + 1):
            if (i * i + j * j) * st * st <= r * r: o |= np.roll(np.roll(m, i, 0), j, 1)
    return o
def grid_blur(f, s):
    n = int(3 * s) + 1; k = np.exp(-0.5 * (np.arange(-n, n + 1) / s) ** 2); k /= k.sum()
    g = np.zeros_like(f)
    for i, w in enumerate(k): g += w * np.roll(f, i - n, 0)
    h = np.zeros_like(f)
    for i, w in enumerate(k): h += w * np.roll(g, i - n, 1)
    return h
def contours(f):
    """Closed zero-level outlines of f (f > 0 inside) by marching squares."""
    b = f > 0
    idx = (b[:-1, :-1] * 1) | (b[:-1, 1:] * 2) | (b[1:, 1:] * 4) | (b[1:, :-1] * 8)
    pos, adj = {}, {}
    def ept(key):
        if key not in pos:
            t, i, j = key
            if t == 'h': a, c = f[i, j], f[i, j + 1]; pos[key] = (j + a / (a - c), i)
            else: a, c = f[i, j], f[i + 1, j]; pos[key] = (j, i + a / (a - c))
        return key
    def link(p, q): adj.setdefault(p, []).append(q); adj.setdefault(q, []).append(p)
    for i, j in zip(*np.nonzero((idx != 0) & (idx != 15))):
        c = idx[i, j]; bl, br, tr, tl = c & 1, (c >> 1) & 1, (c >> 2) & 1, (c >> 3) & 1; E = []
        if bl != br: E.append(ept(('h', i, j)))
        if br != tr: E.append(ept(('v', i, j + 1)))
        if tr != tl: E.append(ept(('h', i + 1, j)))
        if tl != bl: E.append(ept(('v', i, j)))
        if len(E) == 2: link(E[0], E[1])
        elif len(E) == 4:
            if bl: link(E[0], E[3]); link(E[1], E[2])
            else: link(E[0], E[1]); link(E[2], E[3])
    loops, seen = [], set()
    for s in adj:
        if s in seen or len(adj[s]) != 2: continue
        loop = [s]; seen.add(s); prev, cur = s, adj[s][0]
        while cur != s and cur not in seen:
            seen.add(cur); loop.append(cur); nb = adj[cur]; nxt = nb[0] if nb[0] != prev else nb[1]; prev, cur = cur, nxt
        if cur == s and len(loop) > 8: loops.append(np.array([pos[k] for k in loop]))
    return loops
def dp_mask(P, tol):
    """Douglas-Peucker on a closed outline: which points are corners at this tolerance."""
    n = len(P); a = 0; b = int(np.argmax(((P - P[0]) ** 2).sum(1)))
    keep = np.zeros(n, bool); keep[a] = keep[b] = True; st = [(a, b), (b, a + n)]
    while st:
        i, j = st.pop()
        if j <= i + 1: continue
        ids = np.arange(i + 1, j) % n; A, B = P[i % n], P[j % n]; d = B - A; Ln = np.hypot(*d); Q = P[ids]
        dist = np.abs(d[0] * (Q[:, 1] - A[1]) - d[1] * (Q[:, 0] - A[0])) / Ln if Ln > 1e-9 else np.hypot(*(Q - A).T)
        m = int(np.argmax(dist))
        if dist[m] > tol: k = i + 1 + m; keep[k % n] = True; st += [(i, k), (k, j)]
    return keep
def clean_loop(P, tol, sig, inside, r_out, r_in, max_push, corner_deg=125.0, sharp_deg=80.0, lmin=0.0):
    """Corners (where the Douglas-Peucker outline turns by more than 180 - corner_deg) stay put; the outline between
    them is smoothed (sig px); sharp corners are pushed back out by what an opening (r_out, at points of the shape) or
    a closing (r_in, at notches) took off, and the rounded stretch next to them dropped so straight sides meet there.
    A corner with a side shorter than lmin is a step or a tooth, not a bend of the bolt: it is smoothed over."""
    n = len(P); K = list(np.nonzero(dp_mask(P, tol))[0]); corners = []; push = {}
    while len(K) > 3:
        sl = [min(np.hypot(*(P[K[t]] - P[K[t - 1]])), np.hypot(*(P[K[(t + 1) % len(K)]] - P[K[t]]))) for t in range(len(K))]
        t = int(np.argmin(sl))
        if sl[t] >= lmin: break
        K.pop(t)
    K = np.array(K)
    for t, k in enumerate(K):
        u = P[K[t - 1]] - P[k]; v = P[K[(t + 1) % len(K)]] - P[k]; lu, lv = np.hypot(*u), np.hypot(*v)
        if lu < 1e-6 or lv < 1e-6: continue
        u = u / lu; v = v / lv; ang = np.degrees(np.arccos(np.clip(u @ v, -1, 1)))
        if ang >= corner_deg: continue
        corners.append(k)
        if ang < sharp_deg:
            bis = u + v; lb = np.hypot(*bis)
            if lb < 1e-6: continue
            bis /= lb; r = r_out if inside(P[k] + bis * 1.5) else r_in
            push[k] = (-bis * min(max_push, r * (1.0 / np.sin(np.radians(ang) / 2) - 1.0)), int(np.ceil(3 * r)))
    Q = P.copy(); it = int(sig * sig / 0.5)
    if not corners:
        for _ in range(it): Q = 0.25 * np.roll(Q, 1, 0) + 0.5 * Q + 0.25 * np.roll(Q, -1, 0)
    else:
        cs = sorted(corners)
        for a_, b_ in zip(cs, cs[1:] + [cs[0] + n]):
            ids = np.arange(a_, b_ + 1) % n; seg = Q[ids].copy()
            for _ in range(it): seg[1:-1] = 0.25 * seg[:-2] + 0.5 * seg[1:-1] + 0.25 * seg[2:]
            Q[ids[1:-1]] = seg[1:-1]
    drop = np.zeros(n, bool)
    for k, (vec, m) in push.items():
        Q[k] = Q[k] + vec
        for d in range(1, m + 1): drop[(k + d) % n] = drop[(k - d) % n] = True
    for k in push: drop[k] = False
    return Q[~drop]
def poly_fill(loops, H, W):
    """Even-odd fill of closed outlines on the pixel grid."""
    E = np.concatenate([np.stack([Lp, np.roll(Lp, -1, 0)], 1) for Lp in loops])
    x1, z1, x2, z2 = E[:, 0, 0], E[:, 0, 1], E[:, 1, 0], E[:, 1, 1]
    m = np.zeros((H, W), bool); cols = np.arange(W); zlo, zhi = np.minimum(z1, z2), np.maximum(z1, z2)
    for r in range(int(max(0, np.floor(zlo.min()))), int(min(H - 1, np.ceil(zhi.max()))) + 1):
        s = (zlo <= r) & (zhi > r)
        if not s.any(): continue
        t = (r - z1[s]) / (z2[s] - z1[s]); xs = np.sort(x1[s] + t * (x2[s] - x1[s]))
        for a, b in zip(xs[0::2], xs[1::2]): m[r, (cols >= a) & (cols < b)] = True
    return m

def knight():
    M = {
        "silver": mat((0.84, 0.85, 0.88), 1.0, 0.17, ao=(0.40, 0.005)),
        "yellow": mat((0.98, 0.80, 0.012), 0.0, 0.22, mottle=((1.0, 0.90, 0.12), 30)),
        "leather": mat((0.80, 0.80, 0.77), 0.0, 0.62, mottle=((0.66, 0.66, 0.63), 140), ao=(0.35, 0.003)),
        "gem": mat((1.0, 0.82, 0.10), 0.0, 0.04, mottle=((1.0, 0.95, 0.45), 25)),
    }
    sharpen_tip(0.90, 0.93, blend=0.04)                          # the point: as knight_skin_front / _side.png
    P = {
        "yellow": parts("0 14 6 17 3 5 9 21 31 33 39 40"),
        "gem": parts("26 29 32"),
    }
    # 12-04 (user: "시트처럼"): the Tripo grip split its yellow strap (10) from the white leather along ragged lines and
    # put loose yellow patches on the back. The strap is painted from the concept instead: the lightning zigzag in
    # knight_skin_front.png on faces looking forward and in knight_skin_back.png (seen mirrored) on faces looking back,
    # the picture's grip fitted to the model's grip width; heights map straight (raw z 0..1 = the picture's sword).
    # 12-05 (user: "손잡이 부분 특히 유심히 … 시트랑 맞춰"): painted per vertex the bolt came out soft and smeared on the
    # coarse back of the grip. The pictures are now read per pixel at bake time (an image of the bolt per side, looked up
    # from each surface point's Tripo position, kept in the attribute skinw_raw), with the sheet's thin silver outline
    # round the bolt; the grip's ragged ends under the collars take the collar's silver past straight cuts, and the
    # horse head gets the sheet's yellow eye the same way.
    import numpy as np
    GRIP = parts("10 12 13 15 22 23 34 25 27")
    G = np.array([v.co[:] for k in GRIP for v in obj(k).data.vertices])
    G = G[(G[:, 2] > 0.19) & (G[:, 2] < 0.31)]; xmid = (G[:, 0].min() + G[:, 0].max()) / 2; wm = G[:, 0].max() - G[:, 0].min()
    def grow(m, n):
        for _ in range(n): m = m | np.roll(m, 1, 0) | np.roll(m, -1, 0) | np.roll(m, 1, 1) | np.roll(m, -1, 1)
        return m
    def soft(a, n):
        for _ in range(n): a = (4 * a + np.roll(a, 1, 0) + np.roll(a, -1, 0) + np.roll(a, 1, 1) + np.roll(a, -1, 1)) / 8
        return a
    pics = {}
    for side in ("front", "back"):
        im = bpy.data.images.load(os.path.join(HERE, PIECE, f"knight_skin_{side}.png")); w, h = im.size
        px = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)[..., :3]; bpy.data.images.remove(im)
        mask = px.min(axis=2) < 0.93; ys = np.nonzero(mask.any(axis=1))[0]; rbot, rtop = ys.min(), ys.max()
        rows = range(int(rbot + 0.19 * (rtop - rbot)), int(rbot + 0.31 * (rtop - rbot)))
        cl = float(np.median([np.nonzero(mask[r])[0].min() for r in rows]))
        cr = float(np.median([np.nonzero(mask[r])[0].max() for r in rows]))
        yel = np.clip((np.minimum(px[..., 0], px[..., 1]) - px[..., 2] - 0.10) / 0.15, 0.0, 1.0) * (px[..., 0] > 0.40)
        core = soft(yel, 1)
        edge = soft(grow(yel > 0.5, 2).astype(np.float32), 1)            # the silver outline: 2 px of the sheet
        # The eye: small yellow spots on the pommel (the mane is one big yellow area).
        zrow = (np.arange(h) - rbot) / float(rtop - rbot)
        cand = (yel > 0.5) & (zrow[:, None] < 0.16); eye = np.zeros((h, w), dtype=np.float32); seen = np.zeros_like(cand)
        for y0, x0 in zip(*np.nonzero(cand)):
            if seen[y0, x0]: continue
            stack = [(y0, x0)]; seen[y0, x0] = True; comp = []
            while stack:
                y, x = stack.pop(); comp.append((y, x))
                for yy, xx in ((y + 1, x), (y - 1, x), (y, x + 1), (y, x - 1)):
                    if 0 <= yy < h and 0 <= xx < w and cand[yy, xx] and not seen[yy, xx]: seen[yy, xx] = True; stack.append((yy, xx))
            if 4 <= len(comp) <= 200:
                for y, x in comp: eye[y, x] = 1.0
                print("KNIGHT EYE", side, "pixels", len(comp), "at row", round(float(np.mean([c[0] for c in comp])), 1),
                      "col", round(float(np.mean([c[1] for c in comp])), 1))
        eye = soft(grow(eye > 0.5, 1).astype(np.float32), 1)
        img = bpy.data.images.new(f"knight_bolt_{side}", w, h, alpha=True, float_buffer=False)
        img.colorspace_settings.name = "Non-Color"
        img.pixels[:] = np.dstack([core, edge, eye, np.ones((h, w), dtype=np.float32)]).ravel(); img.pack()
        pics[side] = (img, rbot, rtop, (cl + cr) / 2, cr - cl, w, h)
        print("KNIGHT GRIP", side, "picture grip cols", cl, cr, "model grip x", round(xmid, 4), "width", round(wm, 4))
    for o in objs():
        a_ = o.data.attributes.new("skinw_raw", 'FLOAT_VECTOR', 'POINT')
        a_.data.foreach_set("vector", np.array([v.co[:] for v in o.data.vertices], dtype=np.float32).ravel())
    def sheet_fac(ch):
        def build(nt):
            def m_(op, x, y=None):
                n_ = nt.nodes.new("ShaderNodeMath"); n_.operation = op
                for i, v in enumerate((x, y)):
                    if v is None: continue
                    if isinstance(v, bpy.types.NodeSocket): nt.links.new(v, n_.inputs[i])
                    else: n_.inputs[i].default_value = v
                return n_.outputs[0]
            def ss(x, lo, hi):
                n_ = nt.nodes.new("ShaderNodeMapRange"); n_.interpolation_type = 'SMOOTHSTEP'; n_.clamp = True
                nt.links.new(x, n_.inputs["Value"]); n_.inputs["From Min"].default_value = lo; n_.inputs["From Max"].default_value = hi
                return n_.outputs["Result"]
            at = nt.nodes.new("ShaderNodeAttribute"); at.attribute_name = "skinw_raw"
            sp = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(at.outputs["Vector"], sp.inputs[0])
            vals = []
            for side, sign in (("front", 1.0), ("back", -1.0)):
                img, rbot, rtop, cc, cw, w, h = pics[side]
                cb = nt.nodes.new("ShaderNodeCombineXYZ")
                nt.links.new(m_('ADD', m_('MULTIPLY', sp.outputs[0], sign * cw / wm / w), (cc - sign * xmid * cw / wm + 0.5) / w), cb.inputs[0])
                nt.links.new(m_('ADD', m_('MULTIPLY', sp.outputs[2], (rtop - rbot) / h), (rbot + 0.5) / h), cb.inputs[1])
                tx = nt.nodes.new("ShaderNodeTexImage"); tx.image = img; tx.extension = 'EXTEND'; tx.interpolation = 'Cubic'
                nt.links.new(cb.outputs[0], tx.inputs["Vector"])
                sc_ = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(tx.outputs["Color"], sc_.inputs[0])
                vals.append(sc_.outputs[ch])
            geo = nt.nodes.new("ShaderNodeNewGeometry"); sn = nt.nodes.new("ShaderNodeSeparateXYZ")
            nt.links.new(geo.outputs["Normal"], sn.inputs[0])
            fr = ss(m_('MULTIPLY', sn.outputs[1], -1.0), -0.12, 0.12)                     # 1 = the face looks forward
            val = m_('ADD', m_('MULTIPLY', vals[0], fr), m_('MULTIPLY', vals[1], m_('SUBTRACT', 1.0, fr)))
            return ss(val, 0.40, 0.60)
        return NodeFac(build)
    def cuts_fac():
        # Collars: the grip leather ends at z 0.1700 (lower collar's top) and 0.3405 (the upper collar's lower edge).
        def build(nt):
            at = nt.nodes.new("ShaderNodeAttribute"); at.attribute_name = "skinw_raw"
            sp = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(at.outputs["Vector"], sp.inputs[0])
            lo = nt.nodes.new("ShaderNodeMapRange"); lo.interpolation_type = 'SMOOTHSTEP'; lo.clamp = True
            nt.links.new(sp.outputs[2], lo.inputs["Value"]); lo.inputs["From Min"].default_value = 0.1702; lo.inputs["From Max"].default_value = 0.1696
            hi = nt.nodes.new("ShaderNodeMapRange"); hi.interpolation_type = 'SMOOTHSTEP'; hi.clamp = True
            nt.links.new(sp.outputs[2], hi.inputs["Value"]); hi.inputs["From Min"].default_value = 0.3402; hi.inputs["From Max"].default_value = 0.3408
            mx = nt.nodes.new("ShaderNodeMath"); mx.operation = 'MAXIMUM'
            nt.links.new(lo.outputs["Result"], mx.inputs[0]); nt.links.new(hi.outputs["Result"], mx.inputs[1]); return mx.outputs[0]
        return NodeFac(build)
    # Part 24 holds the guard's diamond frame where its point comes down over the grip, but Tripo also gave it ragged
    # patches of the grip's own surface round it. There the colour follows the shape: what stands clear of the grip's
    # surface is the silver frame, the rest is grip (leather and bolt as above).
    ymid = (G[:, 1].min() + G[:, 1].max()) / 2
    rG = np.hypot(G[:, 0] - xmid, G[:, 1] - ymid)
    r_grip = float(np.median([np.percentile(rG[np.abs(G[:, 2] - z) < 0.004], 80) for z in np.arange(0.20, 0.30, 0.01)]))
    print("KNIGHT GRIP surface radius", round(r_grip, 4), "axis", round(xmid, 4), round(ymid, 4))
    def proud_fac():
        def build(nt):
            at = nt.nodes.new("ShaderNodeAttribute"); at.attribute_name = "skinw_raw"
            sp = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(at.outputs["Vector"], sp.inputs[0])
            ln = nt.nodes.new("ShaderNodeVectorMath"); ln.operation = 'LENGTH'
            cb = nt.nodes.new("ShaderNodeCombineXYZ")
            for i, c in ((0, xmid), (1, ymid)):
                d = nt.nodes.new("ShaderNodeMath"); d.operation = 'SUBTRACT'
                nt.links.new(sp.outputs[i], d.inputs[0]); d.inputs[1].default_value = c; nt.links.new(d.outputs[0], cb.inputs[i])
            nt.links.new(cb.outputs[0], ln.inputs[0])
            mr = nt.nodes.new("ShaderNodeMapRange"); mr.interpolation_type = 'SMOOTHSTEP'; mr.clamp = True
            nt.links.new(ln.outputs["Value"], mr.inputs["Value"])
            mr.inputs["From Min"].default_value = r_grip + 0.0012; mr.inputs["From Max"].default_value = r_grip + 0.0020
            return mr.outputs["Result"]
        return NodeFac(build)
    B = {k: (["leather", "silver", "yellow", "silver"], [sheet_fac(1), sheet_fac(0), cuts_fac()], 0) for k in GRIP}
    B["24"] = (["leather", "silver", "yellow", "silver", "silver"], [sheet_fac(1), sheet_fac(0), cuts_fac(), proud_fac()], 0)
    B["1"] = (["silver", "yellow"], [sheet_fac(2)], 0)
    # The diamond gems (26 front, 29 back, 32) poke ragged flaps over their silver frame (19, 20, 24): gem surface
    # close to the frame takes the frame's silver, so the gem's edge is the frame's clean inner edge.
    fr_pts = [v.co.copy() for k in ("19", "20", "24") for v in obj(k).data.vertices]
    kd_fr = KDTree(len(fr_pts))
    for i, p in enumerate(fr_pts): kd_fr.insert(p, i)
    kd_fr.balance()
    for k in ("26", "29", "32"):
        B[k] = (["gem", "silver"], [lambda co, n: 1.0 - smooth01(0.0006, 0.0014, kd_fr.find(co)[2])], 1)
    # The guard's lightning wings (5, 9) are yellow inlay inside a thin silver frame, as on the concept.
    # 12-05 (user: "칼막이 날개 테두리도 시트처럼 정리"): painted per vertex near the wing's side walls the frame came
    # out blotchy (wide on some edges, gone on others, silver flecks on the yellow). The sheet draws an even frame all
    # round, about a third as wide as the bolt inside it (~4.2 mm in these units; Tripo's groove along the wing's edge,
    # 2.7 mm in, then reads as the frame's inner line as on the sheet): the frame is now that band
    # in from the wings' outline seen from the front, read per pixel at bake time from a distance image of the two
    # parts' silhouette (looked up from each point's Tripo position); the side walls lie on the outline, so silver.
    from mathutils.bvhtree import BVHTree
    wv, wf = [], []
    for k in ("5", "9"):
        me = obj(k).data; off = len(wv)
        wv += [v.co.copy() for v in me.vertices]; wf += [[off + i for i in p_.vertices] for p_ in me.polygons]
    bvh = BVHTree.FromPolygons(wv, wf); WA = np.array([v[:] for v in wv]); ST = 0.0002
    wx0, wz0 = WA[:, 0].min() - 0.002, WA[:, 2].min() - 0.002
    nx = int((WA[:, 0].max() + 0.002 - wx0) / ST) + 1; nz = int((WA[:, 2].max() + 0.002 - wz0) / ST) + 1
    y0 = float(WA[:, 1].min()) - 0.01; up = mathutils.Vector((0.0, 1.0, 0.0)); ins = np.zeros((nz, nx), bool)
    for iz in range(nz):
        for ix in range(nx):
            ins[iz, ix] = bvh.ray_cast(mathutils.Vector((wx0 + ix * ST, y0, wz0 + iz * ST)), up)[0] is not None
    edge = ins & ~(np.roll(ins, 1, 0) & np.roll(ins, -1, 0) & np.roll(ins, 1, 1) & np.roll(ins, -1, 1))
    ez, ex = np.nonzero(edge); kd_e = KDTree(len(ez))
    for i, (zz, xx) in enumerate(zip(ez, ex)): kd_e.insert((xx * ST, zz * ST, 0.0), i)
    kd_e.balance(); dist = np.zeros((nz, nx), np.float32)
    for zz, xx in zip(*np.nonzero(ins)): dist[zz, xx] = kd_e.find((xx * ST, zz * ST, 0.0))[2] + 0.5 * ST
    print("KNIGHT WINGS silhouette", nx, "x", nz, "px, inside", int(ins.sum()), "edge", len(ez))
    d8 = np.clip(dist / 0.01, 0.0, 1.0)
    wimg = bpy.data.images.new("knight_wing_dist", nx, nz, alpha=True, float_buffer=False)
    wimg.colorspace_settings.name = "Non-Color"
    wimg.pixels[:] = np.dstack([d8, d8, d8, np.ones_like(d8)]).ravel(); wimg.pack()
    WFR, WAA = 0.0042, 0.0003
    def wing_fac():
        def build(nt):
            at = nt.nodes.new("ShaderNodeAttribute"); at.attribute_name = "skinw_raw"
            sp = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(at.outputs["Vector"], sp.inputs[0])
            cb = nt.nodes.new("ShaderNodeCombineXYZ")
            for out_i, comp, o0, n_ in ((0, 0, wx0, nx), (1, 2, wz0, nz)):
                ma = nt.nodes.new("ShaderNodeMath"); ma.operation = 'MULTIPLY_ADD'
                nt.links.new(sp.outputs[comp], ma.inputs[0]); ma.inputs[1].default_value = 1.0 / (ST * n_)
                ma.inputs[2].default_value = (0.5 - o0 / ST) / n_; nt.links.new(ma.outputs[0], cb.inputs[out_i])
            tx = nt.nodes.new("ShaderNodeTexImage"); tx.image = wimg; tx.extension = 'EXTEND'; tx.interpolation = 'Linear'
            nt.links.new(cb.outputs[0], tx.inputs["Vector"])
            sc_ = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(tx.outputs["Color"], sc_.inputs[0])
            mr = nt.nodes.new("ShaderNodeMapRange"); mr.interpolation_type = 'SMOOTHSTEP'; mr.clamp = True
            nt.links.new(sc_.outputs[0], mr.inputs["Value"])
            mr.inputs["From Min"].default_value = (WFR + WAA) / 0.01; mr.inputs["From Max"].default_value = (WFR - WAA) / 0.01
            return mr.outputs["Result"]
        return NodeFac(build)
    for k in ("5", "9"): B[k] = (["yellow", "silver"], [wing_fac()], 0)
    # 12-05 (user: "나이트 칼날 번개 가장자리도 시트처럼 정리"): the blade's raised bolt (0, 6 front; 14, 17 back) came
    # with saw-tooth Tripo flaps along its sides, silver blade showing through it in places, and no frame. The sheet
    # draws a clean yellow inlay with sharp points inside a frame: a thin dark line, a bright silver bevel, a thin dark
    # line. Here the bolt's outline as a viewer sees it from the front and from the back (first ray hit on a yellow
    # part; the guard does not count) is cleaned (closing 0.6 mm, opening 1.2 mm, clean_loop: straight sides, sharp
    # points), and the frame is drawn at set distances across that outline, per pixel at bake time, from a signed-
    # distance image per side looked up from each point's Tripo position (skinw_raw); the vertex attribute
    # skinw_kbfront says which side of the blade a point lies on. Every blade part takes it, so flaps past the clean
    # outline turn into frame and blade, and silver poking through the bolt turns yellow. The yellow keeps about 70 %
    # of the raised bolt's width, as on the sheet.
    M["boltline"] = mat((0.30, 0.31, 0.33), 1.0, 0.32)
    M["bevel"] = mat((0.95, 0.96, 0.98), 1.0, 0.10)
    YEL = set(parts("0 6 14 17 21 31 33 39 40")); GUARD = set(parts("1 3 5 9 19 20 24 26 29 32"))
    BLADE = parts("0 6 14 17 21 31 33 39 40 2 4 7 8 16 18 28 36 37")
    V_, F_, PF_ = [], [], []
    for o in objs():
        me = o.data; off = len(V_); c_ = 1 if key(o) in YEL else 2 if key(o) in GUARD else 3
        V_ += [v.co.copy() for v in me.vertices]; F_ += [[off + i for i in p_.vertices] for p_ in me.polygons]; PF_ += [c_] * len(me.polygons)
    bvh_all = BVHTree.FromPolygons(V_, F_); PF_ = np.array(PF_, np.int8)
    BA = np.array([v.co[:] for k in YEL for v in obj(k).data.vertices]); BST = 0.0002
    bx0, bz0 = float(BA[:, 0].min()) - 0.006, 0.39
    bnx = int((BA[:, 0].max() + 0.006 - bx0) / BST) + 1; bnz = int((1.0 - bz0) / BST) + 1
    sdimg, yhit, bolt_grid = [], {}, {}
    for side, yy, dv in (("front", -0.3, (0.0, 1.0, 0.0)), ("back", 0.3, (0.0, -1.0, 0.0))):
        D_ = mathutils.Vector(dv); hc = np.zeros((bnz, bnx), np.int8); hy = np.full((bnz, bnx), np.nan, np.float32)
        for iz in range(bnz):
            zc = bz0 + iz * BST
            for ix in range(bnx):
                p_, _, fi, _ = bvh_all.ray_cast(mathutils.Vector((bx0 + ix * BST, yy, zc)), D_)
                if fi is not None: hc[iz, ix] = PF_[fi]; hy[iz, ix] = p_.y
        yhit[side] = hy; yel = hc == 1
        m = ~grid_dil(~grid_dil(yel, 0.0006, BST), 0.0006, BST)              # close: holes and nicks
        m = grid_dil(~grid_dil(~m, 0.0012, BST), 0.0012, BST)               # open: teeth and flaps
        inside = lambda q, m=m: bool(m[min(bnz - 1, max(0, int(round(q[1])))), min(bnx - 1, max(0, int(round(q[0]))))])
        loops = [clean_loop(Lp, 0.0015 / BST, 12.0, inside, 0.0012 / BST, 0.0006 / BST, 0.004 / BST, lmin=0.003 / BST)
                 for Lp in contours(grid_blur(m.astype(np.float32) - 0.5, 1.5))]
        mc = poly_fill([Lp for Lp in loops if len(Lp) >= 3], bnz, bnx)
        out_ = ~mc & (hc == 3)                                              # bolt next to the blade only
        edge = mc & (out_ | np.roll(out_, 1, 0) | np.roll(out_, -1, 0) | np.roll(out_, 1, 1) | np.roll(out_, -1, 1))
        ez, ex = np.nonzero(edge); kd_b = KDTree(len(ez))
        for i, (zz, xx) in enumerate(zip(ez, ex)): kd_b.insert((xx * BST, zz * BST, 0.0), i)
        kd_b.balance(); band = edge.copy()
        for _ in range(20): band = band | np.roll(band, 1, 0) | np.roll(band, -1, 0) | np.roll(band, 1, 1) | np.roll(band, -1, 1)
        sd = np.where(mc, 0.004, -0.004).astype(np.float32)
        for zz, xx in zip(*np.nonzero(band)):
            d_ = kd_b.find((xx * BST, zz * BST, 0.0))[2]
            sd[zz, xx] = min(0.004, d_ + 0.5 * BST) if mc[zz, xx] else -min(0.004, max(0.0, d_ - 0.5 * BST))
        sd = grid_blur(sd, 1.0); sdimg.append(np.clip(0.5 + sd / 0.008, 0.0, 1.0)); bolt_grid[side] = (hc, hy, mc, sd)
        print("KNIGHT BOLT", side, bnx, "x", bnz, "px, yellow seen", int(yel.sum()), "clean", int(mc.sum()),
              "taken off", int((yel & ~mc).sum()), "added", int((mc & ~yel).sum()), "outlines", len(loops))
    bimg = bpy.data.images.new("knight_blade_bolt", bnx, bnz, alpha=True, float_buffer=False)
    bimg.colorspace_settings.name = "Non-Color"
    bimg.pixels[:] = np.dstack([sdimg[0], sdimg[1], np.zeros_like(sdimg[0]), np.ones_like(sdimg[0])]).ravel(); bimg.pack()
    mid = (yhit["front"] + yhit["back"]) / 2; mid = np.where(np.isnan(mid), 0.005, mid)
    for o in objs():
        co = np.array([v.co[:] for v in o.data.vertices])
        ix = np.clip(np.round((co[:, 0] - bx0) / BST).astype(int), 0, bnx - 1)
        iz = np.clip(np.round((co[:, 2] - bz0) / BST).astype(int), 0, bnz - 1)
        a_ = o.data.attributes.new("skinw_kbfront", 'FLOAT', 'POINT')
        a_.data.foreach_set("value", (co[:, 1] < mid[iz, ix]).astype(np.float32))
    # The raised bolt itself was crumpled where Tripo's flaps fold over (glassy patches on the upper branch) and its
    # sides wander off the clean outline. Whatever of the bolt parts stands above the blade is set on a clean relief
    # instead: the blade's surface under it (read off the blade seen round the bolt, filled across it row by row),
    # raised by the bolt's own height there (median per row, so it still thins with the point) times a rounded step
    # across the clean outline; flaps past the outline go just under the blade's surface. Above the guard only.
    for side, ks, sg in (("front", ("0", "6"), -1.0), ("back", ("14", "17"), 1.0)):
        hc, hy, mc, sd = bolt_grid[side]
        near = grid_dil(mc, 0.002, BST); known = (hc == 3) & ~near
        by = np.full((bnz, bnx), np.nan, np.float32); cols = np.arange(bnx)
        for r in range(bnz):
            kc = np.nonzero(known[r])[0]
            if len(kc) >= 2: by[r] = np.interp(cols, kc, hy[r, kc])
        for r in range(bnz):                                                # rows with no blade seen: nearest row
            if np.isnan(by[r, 0]):
                ok = np.nonzero(~np.isnan(by[:, 0]))[0]; by[r] = by[ok[np.argmin(np.abs(ok - r))]]
        by = grid_blur(np.pad(by, 40, mode='edge'), 10.0)[40:-40, 40:-40]       # the blade face is smooth: no row ripple
        hgt = np.where((hc == 1) & (sd > 0.0025), sg * (hy - by), np.nan)    # how far the bolt top stands out now
        rel = np.array([np.nanmedian(hgt[r]) if np.isfinite(hgt[r]).sum() > 3 else np.nan for r in range(bnz)])
        ok = np.isfinite(rel); rel = np.interp(np.arange(bnz), np.nonzero(ok)[0], rel[ok])
        rel = np.convolve(np.pad(rel, 40, mode='edge'), np.ones(81) / 81, 'valid')
        # Tripo's own bolt surface folds over itself there, so it is not reshaped: everything of it standing out of
        # the blade goes 0.8 mm under the blade's surface, and a new surface (tripo_part_90 front, 91 back, a grid
        # 0.5 mm apart) takes its place. Under the guard's lower edge the new surface stays at full height.
        moved = 0
        for k in ks:
            me = obj(k).data; co = np.array([v.co[:] for v in me.vertices])
            ix = np.clip(np.round((co[:, 0] - bx0) / BST).astype(int), 0, bnx - 1)
            iz = np.clip(np.round((co[:, 2] - bz0) / BST).astype(int), 0, bnz - 1)
            b_ = by[iz, ix]; out = sg * (co[:, 1] - b_) > -0.0008
            co[:, 1] = np.where(out, b_ - sg * 0.0008, co[:, 1]); moved += int(out.sum())
            me.vertices.foreach_set("co", co.astype(np.float32).ravel()); me.update()
        G = 0.0005; gx = np.arange(bx0, bx0 + bnx * BST, G); gz = np.arange(bz0, bz0 + bnz * BST, G)
        pi = np.clip(np.round((gx - bx0) / BST).astype(int), 0, bnx - 1); pj = np.clip(np.round((gz - bz0) / BST).astype(int), 0, bnz - 1)
        S_ = sd[np.ix_(pj, pi)]; Bv = by[np.ix_(pj, pi)]; Hc = hc[np.ix_(pj, pi)]; Mc = mc[np.ix_(pj, pi)]
        under = ~Mc & (Hc == 2) & grid_dil(Mc, 0.003, G)                    # tucked under the guard's edge
        # Round the outline a skirt runs 2.8 mm out over the blade, rising from 0.3 mm under its surface to 0.1 mm
        # over it, so the ragged edge of the groove Tripo cut for its bolt stays covered (not past the blade's own
        # outline, not over the guard).
        rim = grid_dil(Hc == 0, 0.001, G)
        use = (((S_ > -0.0030) & (Hc != 2) & ~rim) | (S_ > -0.0003)) | under
        t = np.clip((S_ + 0.0003) / 0.0023, 0.0, 1.0); hstep = np.where(under, 1.0, t * t * (3 - 2 * t))
        e = np.clip((S_ + 0.0028) / 0.0010, 0.0, 1.0); base = -0.0003 + 0.0004 * e * e * (3 - 2 * e)
        Yv = Bv + sg * np.where(under, rel[pj][:, None], base + rel[pj][:, None] * hstep)
        vid = -np.ones(use.shape, int); vid[use] = np.arange(int(use.sum()))
        jz, ix_ = np.nonzero(use)
        verts = np.stack([gx[ix_], Yv[use], gz[jz]], 1)
        q = use[:-1, :-1] & use[:-1, 1:] & use[1:, 1:] & use[1:, :-1]; qj, qi = np.nonzero(q)
        a0, a1, a2, a3 = vid[qj, qi], vid[qj, qi + 1], vid[qj + 1, qi + 1], vid[qj + 1, qi]
        tri = [[a0, a1, a2], [a0, a2, a3]] if sg < 0 else [[a0, a2, a1], [a0, a3, a2]]       # facing -y / +y
        faces = np.concatenate([np.stack(t_, 1) for t_ in tri])       # triangles: build_skin counts faces as triangles
        me = bpy.data.meshes.new(f"bolt_{side}"); me.from_pydata(verts.tolist(), [], faces.tolist()); me.update()
        for p_ in me.polygons: p_.use_smooth = True
        nob = bpy.data.objects.new("tripo_part_" + ("90" if sg < 0 else "91"), me); bpy.context.scene.collection.objects.link(nob)
        a_ = me.attributes.new("skinw_raw", 'FLOAT_VECTOR', 'POINT'); a_.data.foreach_set("vector", verts.astype(np.float32).ravel())
        a_ = me.attributes.new("skinw_kbfront", 'FLOAT', 'POINT')
        a_.data.foreach_set("value", np.full(len(verts), 1.0 if sg < 0 else 0.0, np.float32))
        print("KNIGHT BOLT relief", side, "height mm at z 0.5 / 0.7 / 0.9 / 0.98:",
              " ".join(f"{rel[int((z - bz0) / BST)] * 1000:.2f}" for z in (0.5, 0.7, 0.9, 0.98)),
              "Tripo vertices sunk", moved, "new surface", len(verts), "vertices", len(faces), "triangles")
    BLADE += ["90", "91"]
    def bolt_fac(t, aa=0.0003):                 # soft over about half a texel (0.7 mm): no stair-stepped lines
        def build(nt):
            at = nt.nodes.new("ShaderNodeAttribute"); at.attribute_name = "skinw_raw"
            sp = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(at.outputs["Vector"], sp.inputs[0])
            cb = nt.nodes.new("ShaderNodeCombineXYZ")
            for out_i, comp, o0, n_ in ((0, 0, bx0, bnx), (1, 2, bz0, bnz)):
                ma = nt.nodes.new("ShaderNodeMath"); ma.operation = 'MULTIPLY_ADD'
                nt.links.new(sp.outputs[comp], ma.inputs[0]); ma.inputs[1].default_value = 1.0 / (BST * n_)
                ma.inputs[2].default_value = (0.5 - o0 / BST) / n_; nt.links.new(ma.outputs[0], cb.inputs[out_i])
            tx = nt.nodes.new("ShaderNodeTexImage"); tx.image = bimg; tx.extension = 'EXTEND'; tx.interpolation = 'Linear'
            nt.links.new(cb.outputs[0], tx.inputs["Vector"])
            sc_ = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(tx.outputs["Color"], sc_.inputs[0])
            fa = nt.nodes.new("ShaderNodeAttribute"); fa.attribute_name = "skinw_kbfront"
            val = mix(nt, "FLOAT", fa.outputs["Fac"], sc_.outputs[1], sc_.outputs[0])       # 1 = front image (R)
            mr = nt.nodes.new("ShaderNodeMapRange"); mr.interpolation_type = 'SMOOTHSTEP'; mr.clamp = True
            nt.links.new(val, mr.inputs["Value"])
            mr.inputs["From Min"].default_value = 0.5 + (t - aa) / 0.008; mr.inputs["From Max"].default_value = 0.5 + (t + aa) / 0.008
            return mr.outputs["Result"]
        return NodeFac(build)
    for k in BLADE:
        B[k] = (["silver", "boltline", "bevel", "boltline", "yellow"],
                [bolt_fac(-0.0015), bolt_fac(-0.0007), bolt_fac(0.0008), bolt_fac(0.0016)], 0)
    return M, P, B, "silver"

def bishop():
    # Stained glass after the concept (bishop_skin_front.png): the tracery is one big part (0) plus the hilt metal;
    # every pane is its own part. Panes run violet near the guard through blue and cyan to teal-green at the tip, each
    # a little off its neighbours. 12-04 (user: "시트랑 비슷하게"): every pane starts with a thin black lead line
    # where it meets the tracery, then runs from a deep edge to a brighter middle, like lit glass; the colours stay
    # deep jewel tones as in the concept, not pastel.
    VIOLET, BLUE, CYAN, TEAL, GREEN = (0.17, 0.02, 0.69), (0.01, 0.10, 0.89), (0.0, 0.38, 0.69), (0.0, 0.34, 0.24), (0.01, 0.32, 0.07)
    YELLOW = (0.95, 0.72, 0.02)
    def glass(rgb): return mat(rgb, 0.0, 0.06, mottle=(tuple(min(1.0, c * 1.7 + 0.03) for c in rgb), 22))
    def rim(rgb): return mat(tuple(c * 0.30 for c in rgb), 0.0, 0.10, mottle=(tuple(c * 0.50 for c in rgb), 22))
    def core(rgb): return mat(tuple(min(1.0, c * 1.05) for c in rgb), 0.0, 0.05,
                              mottle=(tuple(min(1.0, c * 1.45 + 0.02) for c in rgb), 18))
    stops = [(0.0, VIOLET), (0.22, BLUE), (0.45, CYAN), (0.66, TEAL), (0.86, GREEN), (1.0, GREEN)]
    def ramp(t):
        t = max(0.0, min(1.0, t))
        for (t0, c0), (t1, c1) in zip(stops, stops[1:]):
            if t <= t1:
                f = (t - t0) / (t1 - t0); return tuple(a + (b - a) * f for a, b in zip(c0, c1))
        return stops[-1][1]
    M = {
        "frame": mat((0.70, 0.72, 0.76), 1.0, 0.24, ao=(0.80, 0.006)),
        "lead": mat((0.022, 0.022, 0.026), 0.5, 0.45), "glasslead": mat((0.012, 0.012, 0.016), 0.2, 0.50),
        "leather": mat((0.012, 0.012, 0.014), 0.0, 0.50, mottle=((0.030, 0.030, 0.034), 120), ao=(0.5, 0.003)),
        "blue": glass(BLUE), "yellow": glass(YELLOW), "deep": mat((0.02, 0.01, 0.10), 0.0, 0.10),
    }
    LEADED = parts("0 1 2 3 11 36")                 # tracery and hilt metal that meet glass
    P = {"frame": parts("12 13 15 46 75"), "leather": parts("10 17 48"), "deep": parts("14 29 69 80")}
    ROSETTES = parts("7 49 50 52 8 9")
    groups = {GREEN: "24 38 55 90 41 26 66 67", BLUE: "4 5 59 25 40 93 95", CYAN: "20 57 34 73 82 85",
              VIOLET: "23 56 28 30 32 81", YELLOW: "39 74 64 84 37 96"}
    pane = {k: rgb for rgb, ks in groups.items() for k in ks.split()}
    taken = set(LEADED) | set(ROSETTES) | {k for v in P.values() for k in v}
    rnd = random.Random(11)
    for o in sorted(objs(), key=lambda o: int(key(o))):
        k = key(o)
        if k in taken or k in pane: continue
        zc = sum(v.co.z for v in o.data.vertices) / len(o.data.vertices)
        pane[k] = ramp((zc - 0.47) / 0.52 + rnd.uniform(-0.06, 0.06))
    def tree(keys):
        pts = [v.co.copy() for k in keys for v in obj(k).data.vertices]
        kd = KDTree(len(pts))
        for i, p in enumerate(pts): kd.insert(p, i)
        kd.balance(); return kd
    kd_metal = tree(LEADED + P["frame"]); kd_glass = tree(list(pane) + ROSETTES)
    B = {}
    for k, rgb in pane.items():
        M[f"rim{k}"] = rim(rgb); M[f"core{k}"] = core(rgb)
        B[k] = (["glasslead", f"rim{k}", f"core{k}"], [lambda co, n: smooth01(0.0008, 0.0020, kd_metal.find(co)[2]),
                                                        lambda co, n: smooth01(0.0025, 0.0090, kd_metal.find(co)[2])], 1)
    for k in LEADED:
        B[k] = (["frame", "lead"], [lambda co, n: 1.0 - smooth01(0.0006, 0.0020, kd_glass.find(co)[2])], 1)
    # Rosettes on the guard tips and the pommel: blue petals round a yellow middle.
    for k in ROSETTES:
        vs = obj(k).data.vertices; cx = sum(v.co.x for v in vs) / len(vs); cz = sum(v.co.z for v in vs) / len(vs)
        r = max(math.hypot(v.co.x - cx, v.co.z - cz) for v in vs)
        B[k] = (["blue", "yellow"], [lambda co, n, cx=cx, cz=cz, r=r: 1.0 - smooth01(0.28 * r, 0.40 * r, math.hypot(co.x - cx, co.z - cz))], 1)
    return M, P, B, "frame"

# ---- nodes ------------------------------------------------------------------------------------------------------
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
    if "fleck" in spec:
        frgb, fmet, frgh, scale, size = spec["fleck"]
        vo = nt.nodes.new("ShaderNodeTexVoronoi"); vo.inputs["Scale"].default_value = scale
        nt.links.new(tc.outputs["Object"], vo.inputs["Vector"])
        sep = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(vo.outputs["Color"], sep.inputs[0])
        g = nt.nodes.new("ShaderNodeMath"); g.operation = 'GREATER_THAN'; g.inputs[1].default_value = 0.72   # some cells only
        nt.links.new(sep.outputs[0], g.inputs[0])
        d = nt.nodes.new("ShaderNodeMath"); d.operation = 'LESS_THAN'; d.inputs[1].default_value = size
        nt.links.new(vo.outputs["Distance"], d.inputs[0])
        k = nt.nodes.new("ShaderNodeMath"); k.operation = 'MULTIPLY'
        nt.links.new(g.outputs[0], k.inputs[0]); nt.links.new(d.outputs[0], k.inputs[1]); mask = k.outputs[0]
        col = mix(nt, "RGBA", mask, col, frgb); met = mix(nt, "FLOAT", mask, met, fmet); rgh = mix(nt, "FLOAT", mask, rgh, frgh)
    if "rope" in spec:
        # Twisted-rope grooves on a helical wire: stripes fixed on the grip's unrolled surface, slanted across the
        # wire. phase = turns * angle + z * per_z * 2pi (turns whole, so the pattern closes round the grip).
        cx, cy, turns, per_z, depth = spec["rope"]
        sp = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(tc.outputs["Object"], sp.inputs[0])
        def m2(op, a, b):
            n_ = nt.nodes.new("ShaderNodeMath"); n_.operation = op
            for i, v in enumerate((a, b)):
                if isinstance(v, bpy.types.NodeSocket): nt.links.new(v, n_.inputs[i])
                else: n_.inputs[i].default_value = v
            return n_.outputs[0]
        th = m2('ARCTAN2', m2('SUBTRACT', sp.outputs[0], cx), m2('SUBTRACT', cy, sp.outputs[1]))
        ph = m2('ADD', m2('MULTIPLY', th, turns), m2('MULTIPLY', sp.outputs[2], per_z * 2 * math.pi))
        n_ = nt.nodes.new("ShaderNodeMath"); n_.operation = 'MULTIPLY_ADD'
        nt.links.new(m2('SINE', ph, 0.0), n_.inputs[0]); n_.inputs[1].default_value = 0.5; n_.inputs[2].default_value = 0.5
        g = nt.nodes.new("ShaderNodeMapRange"); g.interpolation_type = 'SMOOTHSTEP'; g.clamp = True
        g.inputs["From Min"].default_value = 0.45; g.inputs["From Max"].default_value = 0.95
        g.inputs["To Max"].default_value = depth
        nt.links.new(n_.outputs[0], g.inputs["Value"]); groove = g.outputs["Result"]
        col = mix(nt, "RGBA", groove, col, tuple(c * 0.30 for c in spec["rgb"]))
        rgh = mix(nt, "FLOAT", groove, rgh, min(1.0, spec["rough"] + 0.25))
    if "ao" in spec:
        strength, dist = spec["ao"]
        ao = nt.nodes.new("ShaderNodeAmbientOcclusion"); ao.only_local = True; ao.samples = 16
        ao.inputs["Distance"].default_value = dist
        dark = mix(nt, "RGBA", 1.0, col, (1 - strength,) * 3, 'MULTIPLY')
        col = mix(nt, "RGBA", ao.outputs["AO"], dark, col)
    return col, met, rgh

def finish(m, nt, col, met, rgh):
    """Name the outputs build_skin.py bakes from and wire the preview."""
    oc = nt.nodes.new("ShaderNodeMix"); oc.data_type = 'RGBA'; oc.name = "OUT_ALB"
    sock(oc, "Factor_Float").default_value = 0.0; nt.links.new(col, sock(oc, "A_Color"))
    om = nt.nodes.new("ShaderNodeMath"); om.operation = 'ADD'; om.name = "OUT_MET"; nt.links.new(met, om.inputs[0]); om.inputs[1].default_value = 0
    orr = nt.nodes.new("ShaderNodeMath"); orr.operation = 'ADD'; orr.name = "OUT_RGH"; nt.links.new(rgh, orr.inputs[0]); orr.inputs[1].default_value = 0
    b = principled(m)
    nt.links.new(sock(oc, "Result_Color", True), b.inputs["Base Color"])
    nt.links.new(om.outputs[0], b.inputs["Metallic"]); nt.links.new(orr.outputs[0], b.inputs["Roughness"])

class NodeFac:
    """A blend factor built in the material's nodes (per pixel at bake time) instead of a per-vertex weight."""
    def __init__(self, build): self.build = build

def material(name, specs, attrs=()):
    """One spec, or several blended in order by the named vertex weights (attrs[i] takes specs[i + 1] in)."""
    m = bpy.data.materials.new(f"{PIECE}_{name}"); m.use_nodes = True; nt = m.node_tree
    col, met, rgh = chain(nt, specs[0])
    for spec, attr in zip(specs[1:], attrs):
        c2, m2, r2 = chain(nt, spec)
        if isinstance(attr, NodeFac): f = attr.build(nt)
        else: at = nt.nodes.new("ShaderNodeAttribute"); at.attribute_name = attr; f = at.outputs["Fac"]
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
bpy.ops.import_scene.gltf(filepath=os.path.join(HERE, PIECE, f"{L}_skin_tripo.glb"))
for o in [o for o in bpy.data.objects if o.type == 'MESH']:
    mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw
for o in [o for o in bpy.data.objects if o.type != 'MESH']: bpy.data.objects.remove(o)
def objs(): return [o for o in bpy.data.objects if o.type == 'MESH']
def key(o): return o.name.replace("tripo_part_", "")
def obj(k): return bpy.data.objects["tripo_part_" + k]
for o in objs():
    o.data.transform(o.matrix_world); o.matrix_world = mathutils.Matrix()

MATS, PARTS, BLENDS, DEFAULT = {"King": king, "Rook": rook, "Knight": knight, "Bishop": bishop}[PIECE]()
plain = {n: material(n, [s]) for n, s in MATS.items()}
part_of = {k: n for n, ks in PARTS.items() for k in ks}
fallback = []
for o in sorted(objs(), key=lambda o: -len(o.data.polygons)):
    k = key(o); me = o.data; me.materials.clear()
    if k in BLENDS:
        names, fns, passes = BLENDS[k]
        attrs = []
        for i, fn in enumerate(fns):
            if isinstance(fn, NodeFac): attrs.append(fn); continue
            w = blur(me, [fn(v.co, v.normal) for v in me.vertices], passes)
            a = me.attributes.new(f"skinw{i}", 'FLOAT', 'POINT')
            for j, x in enumerate(w): a.data[j].value = x
            attrs.append(a.name)
        me.materials.append(material(f"{'_'.join(names)}_{k}", [MATS[n] for n in names], attrs))
        o["skin_material"] = ">".join(names)
        continue
    n = part_of.get(k)
    if n is None: n = DEFAULT; fallback.append(f"{k}:{len(me.polygons)}")
    me.materials.append(plain[n]); o["skin_material"] = n
print("DEFAULT", DEFAULT, "parts", " ".join(fallback))
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, PIECE, f"{L}_skin_painted.blend"))

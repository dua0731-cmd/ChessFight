# Sword skins Set3: what is particular to each piece. Sheet coordinates (blade, patch, turned) are pixels from the top
# left of the sheet; model coordinates are sword lengths on the sheet's scale (x from the grip axis, z 0 pommel .. 1 tip,
# front on -y). A class function returns signed fields (> 0 = that material).
import numpy as np
from sides import roof_cull
def side_of(cx, row, a, b, p, s, hk=.015, dx=0.0):
    """a small copy of a grip's own ornament on its left and right side (half width a, half depth b, power p in pixels)"""
    return [dict(on="turn", s=s, hk=.004, lift=.03, c=(cx, row), to=[(row, 0, 1), (row, 0, -1)])]
AND = lambda *a: np.minimum.reduce(a)
OR = lambda *a: np.maximum.reduce(a)
def zin(v, a, b): return np.minimum(v[:, 2] - a, b - v[:, 2])
def by_sheet(kinds=("lac",), ny=0.35, box=None):
    """class taken from the sheet, on faces that look forward or back (inside box z0 z1 |x|)"""
    def f(cx, k, v, n):
        u, w = cx.to_px(v[:, 0], v[:, 2]); g = (np.abs(n[:, 1]) - ny) * 0.02
        if box: g = AND(g, zin(v, box[0], box[1]), box[2] - np.abs(v[:, 0]))
        return {a: AND(cx.samp(cx.sheet_sd(a), u, w), g) for a in kinds}
    return f
def surface_y(V, T, K, keep, x, z, r=0.004):
    q = np.isin(K, list(keep)); p = V[np.unique(T[q])]; d = np.hypot(p[:, 0] - x, p[:, 2] - z) < r
    return p[d, 1].min() if d.any() else 0.0
def ball(px, py, r, sink=0.35, n=40, y=None):
    """a pearl on the front face: centre and radius in sheet pixels; y = the surface it sits on (model units)"""
    def f(cx, V, T, K, keep):
        S = cx.S; x, z, R = (px - cx.to_px(0, 0)[0]) / S.sc, (S.h - py - S.rb) / S.sc, r / S.sc; y0 = surface_y(V, T, K, keep, x, z) if y is None else y
        a, b = np.meshgrid(np.linspace(0, np.pi, n + 1), np.arange(2 * n) * np.pi / n, indexing='ij'); a, b = a.ravel(), b.ravel()
        v = np.stack([x + R * np.sin(a) * np.cos(b), y0 + sink * R - R * np.cos(a), z + R * np.sin(a) * np.sin(b)], 1)
        i, j = np.meshgrid(np.arange(n), np.arange(2 * n), indexing='ij'); i, j = i.ravel(), j.ravel(); p, q = i * 2 * n + j, i * 2 * n + (j + 1) % (2 * n)
        return v, np.vstack([np.stack([q + 2 * n, q, p], 1), np.stack([p + 2 * n, q + 2 * n, p], 1)]), dict(prl=np.ones(len(v)))
    return f
def simplify(z, r, tol):
    """Douglas-Peucker on a profile"""
    keep = np.zeros(len(z), bool); keep[[0, -1]] = True; st = [(0, len(z) - 1)]
    while st:
        a, b = st.pop()
        if b - a < 2: continue
        t = np.arange(a + 1, b); dx, dy = z[b] - z[a], r[b] - r[a]; L = np.hypot(dx, dy) + 1e-9; d = np.abs((z[t] - z[a]) * dy - (r[t] - r[a]) * dx) / L; i = int(np.argmax(d))
        if d[i] > tol: keep[t[i]] = True; st += [(a, t[i]), (t[i], b)]
    return z[keep], r[keep]
def turned(top, bot, ratio=1.0, p=2.0, lac=(), tol=0.9, bev=1.6, dx=0.0, prof=None, seg=192, sunk=()):
    """a grip or foot turned to the sheet's own outline between two rows; section = superellipse (width x width * ratio);
    lac = row ranges that are lacquer; corners softly bevelled (bev pixels). prof: (row, half width) list instead."""
    def f(cx, V, T, K, keep):
        S = cx.S; rows = np.arange(S.h - bot, S.h - top + 1)
        if prof is None:
            r = (S.r[rows] - S.l[rows]) / 2; k = 2; r = np.array([np.median(r[max(0, i - k):i + k + 1]) for i in range(len(r))]); r[:7], r[-7:] = np.minimum(r[:7], np.median(r[5:13])), np.minimum(r[-7:], np.median(r[-13:-5]))
            for t0, b0, q in sunk: r[(rows > S.h - b0) & (rows < S.h - t0)] = q        # lacquer that lies behind ornaments standing proud
            z_, r_ = simplify(rows.astype(float), r, tol)
        else: q = sorted((S.h - a, b) for a, b in prof); z_, r_ = np.array([a for a, _ in q], float), np.array([b for _, b in q], float)
        P = [(z_[0], 0.0), (z_[0], r_[0])] + list(zip(z_[1:], r_[1:])) + [(z_[-1], 0.0)]; Q = [P[0]]          # corners cut
        for a, b, d in zip(P[:-2], P[1:-1], P[2:]):
            a, b, d = map(np.array, (a, b, d)); la, ld = np.hypot(*(a - b)), np.hypot(*(d - b))
            if min(la, ld) < 1e-6: continue
            ea, ed = min(bev, la / 2.2), min(bev, ld / 2.2); pa, pd = b + (a - b) / la * ea, b + (d - b) / ld * ed; Q += [tuple(pa), tuple((pa + pd + 2 * b) / 4), tuple(pd)]
        Q += [P[-1]]; R = [Q[0]]
        for a, b in zip(Q[:-1], Q[1:]):                      # long runs split, so the class edges and the shading stay clean
            m = max(1, int(np.hypot(b[0] - a[0], b[1] - a[1]) / 6)); R += [(a[0] + (b[0] - a[0]) * i / m, a[1] + (b[1] - a[1]) * i / m) for i in range(1, m + 1)]
        R = np.array(R); th = np.arange(seg) * 2 * np.pi / seg; ex = np.sign(np.cos(th)) * np.abs(np.cos(th)) ** (2 / p); ey = np.sign(np.sin(th)) * np.abs(np.sin(th)) ** (2 / p)
        z, r = (R[:, 0] - S.rb) / S.sc, R[:, 1] / S.sc; v = np.stack([dx + r[:, None] * ex, r[:, None] * ratio * ey, np.repeat(z[:, None], seg, 1)], -1).reshape(-1, 3)
        i, j = np.meshgrid(np.arange(len(R) - 1), np.arange(seg), indexing='ij'); i, j = i.ravel(), j.ravel(); a, b = i * seg + j, i * seg + (j + 1) % seg
        l = np.full(len(v), -1.0)
        for t0, b0 in lac: l = OR(l, np.minimum(v[:, 2] - (S.h - b0 - S.rb) / S.sc, (S.h - t0 - S.rb) / S.sc - v[:, 2]))
        return v, np.vstack([np.stack([a, b, b + seg], 1), np.stack([a, b + seg, a + seg], 1)]), dict(lac=l)
    return f
def bar(hx, top, bot, hy, bev=1.8, lac=False):
    """a clean bevelled bar across the guard: half width hx, rows top..bot, half depth hy (all sheet pixels)"""
    def f(cx, V, T, K, keep):
        S = cx.S; za, zb = (S.h - bot - S.rb), (S.h - top - S.rb); R = [(za, bev), (za + bev * .3, bev * .3), (za + bev, 0), (zb - bev, 0), (zb - bev * .3, bev * .3), (zb, bev)]
        def ring(e):
            a = np.array([(1, 1), (-1, 1), (-1, -1), (1, -1)], float); o = []
            for i, (sx, sy) in enumerate(a):
                for u in ((bev, 0), (bev * .3, bev * .3), (0, bev))[::1 if sx * sy < 0 else -1]: o.append((sx * (hx - e - u[0]), sy * (hy - e - u[1])))
            o = np.array(o); return o[np.argsort(np.arctan2(o[:, 1] / hy, o[:, 0] / hx))]
        v = np.vstack([np.c_[ring(e), np.full(12, z)] for z, e in R]) / S.sc; n = 12; t = []
        for i in range(len(R) - 1):
            for j in range(n): a, b = i * n + j, i * n + (j + 1) % n; t += [(a, b, b + n), (a, b + n, a + n)]
        k = (len(R) - 1) * n; t += [(k, k + j, k + j + 1) for j in range(1, n - 1)] + [(0, j + 1, j) for j in range(1, n - 1)]
        t = np.array(t); v2 = v[t].reshape(-1, 3); return v2, np.arange(len(v2)).reshape(-1, 3), dict(lac=np.ones(len(v2))) if lac else dict(tone=np.interp((v2[:, 2] - v2[:, 2].min()) / np.ptp(v2[:, 2]), [0, .25, .8, 1], [.55, .85, .95, 1.2]))      # darker towards its lower edge, as the sheet draws beams
    return f
def blocks(L, bev=1.2):
    """small bevelled blocks on both sides: (x0, x1, top row, bottom row, y0, y1), x from the axis"""
    def f(cx, V, T, K, keep):
        vs, ts, n, tn = [], [], 0, []
        for x0, x1, top, bot, y0, y1 in L:
            for sg in (1, -1): v, t, q = bar((x1 - x0) / 2, top, bot, (y1 - y0) / 2, bev)(cx, V, T, K, keep); tn.append(q["tone"]); vs.append(v + np.array([sg * (x0 + x1) / 2, (y0 + y1) / 2, 0]) / cx.S.sc); ts.append(t + n); n += len(v)
        return np.vstack(vs), np.vstack(ts), dict(tone=np.concatenate(tn))
    return f
def round_base(a, b, p=2.0, dx=0.0):
    """the front surface of a turned grip (half width a, half depth b) as the ground of an inlay"""
    return lambda x, z: b * np.maximum(1 - np.abs((x - dx) / a) ** p, 0.0) ** (1 / p)

def prof_base(prof, ratio, p, h, rb, sc):
    """the same for a grip whose width changes: prof = (row, half width) list"""
    q = np.array(sorted(prof), float); return lambda x, z: (lambda a: ratio * a * np.maximum(1 - np.abs(x / a) ** p, 0.0) ** (1 / p))(np.interp(h - rb - z * sc, q[:, 0], q[:, 1]) / sc)
def cush(a, b, r0, r1=None):
    """one lacquer section of a grip: soft rounded ends"""
    r1 = r0 if r1 is None else r1; return [(a, r0 - 3), (a + 1.2, r0 - 1.4), (a + 3.5, r0 - .3), (a + 7, r0), (b - 7, r1), (b - 3.5, r1 - .3), (b - 1.2, r1 - 1.4), (b, r1 - 3)]

# ---- rook: Haetae Gate
def r_pearl(cx, k, v, n): return dict(prl=0.0246 - np.hypot(v[:, 0], v[:, 2] - 0.0412))
_r0 = by_sheet(("lac",), 0.3, (0.366, 0.402, 0.135))
_rg = round_base(.0394, .0394)
def hexa(cy): return dict(kind="inlay", sil=True, box=(395, 492, cy - 46, cy + 46), base=_rg, dome=8, D=30, pyr=True, carve=0.2, hexa=(443.5, cy, 39), hex_out=47, speck=0.2, lac_lum=.2, sides=side_of(443.5, cy, None, 1.0, 2.0, .36, .02))
_wall_y = 62.0
def tiles(x0, x1, big, small): return dict(kind="inlay", sil=True, box=(x0, x1, 1098, 1164), base=_wall_y / 1695, dome=3.5, D=5, carve=.5, open=1.0, speck=.05, rects=[(a, b, 1130, 1157) for a, b in big] + [(a, b, 1107 - k, 1125) for a, b, k in small])
_hr = [(443.5, 984), (456, 1024), (480, 1031), (502, 1048), (520, 1043), (521, 1062), (536, 1075), (543.5, 1100), (540, 1128), (542.5, 1140), (543, 1152), (541.5, 1164), (536, 1172.5), (528, 1177), (499, 1177), (491, 1173.5), (486, 1167), (484, 1157), (484, 1145), (476, 1149), (466, 1154), (455, 1157.5), (443.5, 1159)]
_hae = _hr + [(887 - x, y) for x, y in _hr[-2:0:-1]]
Rook = dict(roof_end=True, only=[], blade_z0=0.44, grip=(0.12, 0.15), sy=1.05, axis=443.5,
    warp=[(0, 0, 1.09), (.09, .088, 1.06), (.1012, .0984, 1.045), (.2899, .2929, 1.045), (.311, .3141, 1.045), (.3624, .3671, 1.045), (.4467, .4514, 1.052), (1, 1, 1)],
    drop=[2, 3, 15, 16, 21, 22, 61, 62, 25, 48, 49, 56, 63, 64, 68, 75, 38, 42, 43, 45, 47, 55, 60, 70, 74, 52],
    blade=dict(cut_top=944, x0=335, x1=555, Hb=22, recess=2.0, roof=4.0, dome=4.5, D=6, shoulder_top=197, panel_shoulder_top=197, ext=40, taper=230,
        inlay=[(366, 522, 278, 366, dict(over=-3, open=1.2, only_shell=True)), (366, 522, 450, 548, dict(over=-3, open=1.2, only_shell=True)), (360, 527, 633, 700, dict(open=1.0, fw=3.2, sil_in=1.0)), (360, 527, 700, 946, dict(open=1.0, fw=3.6, sil_in=1.0))]),
    patch=dict(gate=dict(kind="plate", box=(168, 719, 958, 1181), poly=[_hae, [(168, 958), (719, 958), (719, 1086.5), (168, 1086.5)]], vol=[0, 1, 4, 5], vol_sig=6, vol_norm=True, vol_max=2, vol_cap=[(956, 31), (966, 33), (976, 38), (989, 48), (996, 57), (1004, 75), (1014, 200)], wall_tone=.42, deep=True, Ht=5, R=3, rec=0, dome=0, D=8, carve_s=5, sig=2, no_lac=True, near=9, cull=roof_cull, nosh=1.0, sides=[dict(plane=202, s=.84, hk=.05, pct=8, src=(543, 643, 1062, 1086), c=(593, 1066), to=[(1066, 0, 1), (1066, 0, -1)])], pearls=[(443.5, 1048.5, 15.5)], hp=40),
        orb=dict(kind="plate", box=(396, 494, 1595, 1693), circ=[(445, 1644, 43)], inner=[[(445 + 34 * np.cos(a), 1644 + 34 * np.sin(a)) for a in np.arange(64) * np.pi / 32]], ink=False, sig=8, base=.074, Ht=17, R=5, rec=0, dome=0, D=8, near=9, no_lac=True, pearls=[(445, 1644, 33.5)], pearl_k=.55),
        hex1=hexa(1261), hex2=hexa(1377), hex3=hexa(1494), wl=tiles(222, 352, [(230, 283), (292, 344)], [(240, 261, 0), (268, 307, 1.5), (314, 334, 0)]), wr=dict(tiles(536, 666, [(543, 596), (604, 657)], [(553, 574, 0), (579, 619, 1.5), (626, 647, 0)]), sides=[dict(plane=222.5, s=.94, hk=1.1, lift=0.0, c=(600, 1130), to=[(1130, 0, 1), (1130, 0, -1)])]),
        **{k: dict(kind="inlay", sil=True, box=(300, 590, 1636, 1686), poly=[[(a, 1639), (b, 1639), (b, 1682), (a, 1682)] if g else [(490, 1639), (b, 1639), (b, 1682), (a, 1682), (480, 1672), (485.5, 1664), (489, 1654), (490, 1646)]], base=round_base(129 / 1697, 129 / 1697), dome=4, D=6, fw=2.6, open=1.0, carve=.4, nac=nc,
            sides=[dict(base=(129, 129, 2.0), s=1.0, wy=.58, hk=.85, lift=0.0, c=(c0, 1661), to=[(1661, 0, sd)])] if sd else []) for k, a, b, g, nc, c0, sd in (("bandl", 350.5, 405, 1, 0, 378, -1), ("bandr", 480, 536.5, 0, 0, 509, 1), )}, **{k: dict(kind="inlay", sil=True, box=(300, 590, 1636, 1686), poly=[[(a, 1639), (b, 1639), (b, 1682), (a, 1682)]], base=round_base(129 / 1697, 129 / 1697), dome=4, D=6, fw=2.6, open=1.0, carve=.4, turn=((a + b) / 2, 2.2, an), turn_w=lambda x, t, a=a, b=b: (np.clip(t, a + 5, b - 5) - x) * np.clip((np.minimum(x - a, b - x) - 5) / 4, 0, 1)) for k, a, b, an in (("bandl2", 316.6, 350, -63.7), ("bandr2", 537, 570.4, 63.7))}),
    extra=dict(turn=turned(1188, 1706, sunk=[(1639, 1678.5, 129)], lac=[(1214, 1311), (1328, 1427), (1444, 1543), (1639, 1679)]), 
        plate=bar(144, 944, 957.5, 42), step=bar(139, 957, 973, 34), eaves=blocks([(203, 246, 1026, 1042.5, -84, 84), (203, 219.5, 1041, 1054, -56, 56), (199, 209.5, 1052.5, 1067, -46, 46), (203, 240, 1008, 1028, 68, 90), (203, 240, 1008, 1028, -90, -68), (90, 165, 1019, 1033, -94, 94)] + [(215, 230, 1042, 1052.5, y - 7, y + 7) for y in (-66, -40, -13.5, 13.5, 40, 66)] + [(200, 213, 1053.5, 1064.5, y - 7, y + 7) for y in (-46, -23, 0, 23, 46)] + [(199, 208.3, 1066, 1088, y - 7, y + 7) for y in (-33, 33)]), fill1=bar(213, 1018, 1036, 86), fill2=bar(193, 1010, 1020, 69), beamt=bar(228.8, 1086, 1101, 65), wall=bar(222.5, 1100, 1161, _wall_y, lac=True), beamb=bar(228.8, 1160, 1177, 65), neck=turned(1170, 1188, prof=[(1170, 88), (1172, 92), (1186.5, 92), (1188, 90)]), core=bar(137, 956, 1090, 26), coreb=bar(150, 972, 1090, 26), core2=bar(140, 958, 1024, 37)),
    views=[("face", 0.345, 0.45, 0.075, "f"), ("angle", -0.01, 0.50, .17, "qs"), ("full", -0.01, 1.01, 0.17, "fs"), ("blade", 0.42, 1.0, 0.07, "f"), ("hilt", -0.01, 0.48, 0.165, "f")])

# ---- knight: Thousand-League Horse
_kg = round_base(56 / 1448, 39.7 / 1448, 2.6, -1.8 / 1448)
def mane(y0, y1): return dict(kind="inlay", box=(488, 598, y0, y1), base=_kg, dome=7, D=8, only_shell=True, open=2.5, carve=1.6, near=.3, lac_lum=.42, poly=[[(492, y0 + 78), (492, y0 + 40), (520, y0 + 2), (595, y0 + 2), (595, y0 + 14), (592, y0 + 28), (585, y0 + 44), (567, y0 + 64), (510, y0 + 78)]], sides=side_of(541, (y0 + y1) / 2, 56, 39.7, 2.6, .28, dx=-1.8))
Knight = dict(sil=0.82, blade_z0=0.113, grip=(0.17, 0.182), axis=541,
    blade=dict(cut_top=915, x0=150, x1=690, Hb=15, recess=1.6, dome=6.5, D=9, rows_panel=False, sym=False, ext=70, hide=[(539, 969, 72)], hide_top=880, sig=16,
               corners=[(167, 44), (304, 249), (316, 218)], tip=(167, 44), taper=200, inlay=[(150, 690, 20, 940, dict(only_shell=True, open=2.5, over=0.5))]),
    patch=dict(arms=dict(kind="plate", box=(290, 792, 893, 1046), round=26, round_at=(541, 165, 192), Ht=20, R=15, rec=3.5, Rs=5, dome=6, D=8, carve_s=2, puff=4, Rp=36, open=2.0, hole=5,
            poly=[[(290, 895), (462, 895), (465, 926), (487, 914), (540, 914), (540, 1035), (290, 1035)], [(790, 895), (668, 895), (668, 937), (650, 936), (610, 926), (592, 914), (539, 914), (539, 1035), (790, 1035)]]),
        disc=dict(kind="plate", box=(460, 620, 885, 1045), circ=[(539, 969, 72.5)], ink=False, sig=8, ring=[(539, 969, 64)], no_sil=True, lac_lum=.36, Ht=33, R=9, rec=4, Rs=5, dome=7, D=9, pearls=[(539.5, 963.5, 28.5)], open=2.0, hole=4),
        m1=mane(1050, 1121), m2=mane(1146, 1221), m3=mane(1243, 1317),
        horse=dict(kind="plate", box=(440, 680, 1326, 1496), Ht=22, R=22, puff=18, Rp=60, round=36, round_k=1.05, round_rows=(1452, 1476), rec=0, dome=5, D=9, carve_s=4.5, no_lac=True, open=2.0, hole=9, fill=2, pearls=[(536.7, 1401, 12.5)],
            poly=[[(440, 1332), (680, 1332), (680, 1400), (630, 1462), (592, 1478), (585, 1487), (570, 1491.5), (510, 1491.5), (497, 1487), (486, 1476), (484, 1462), (440, 1450)]])),
    only=[],
    extra=dict(turn=turned(1026, 1334, ratio=39.7 / 56, p=2.6, dx=-1.8 / 1448, prof=[(1026, 50), (1035, 50), (1035.5, 56), (1048, 56), *cush(1048.5, 1122, 56), (1123, 60.1), (1144.5, 60.1), *cush(1145, 1220, 56), (1220.5, 60.1), (1242, 60.1), *cush(1242.5, 1318, 56), (1318.5, 55.9), (1334, 55.9)], lac=[(1048.3, 1122.5), (1144.8, 1220.3), (1242.3, 1318.3)]), fill=bar(34, 1330, 1349, 16)),
    views=[("angle", -0.01, 0.50, .18, "qs"), ("full", -0.01, 1.01, 0.27, "fs"), ("blade@-0.03", 0.40, 1.0, 0.18, "f"), ("hilt", -0.01, 0.45, 0.18, "f")])

# ---- bishop: Cranes over the Lotus
_bg = round_base(59 / 1459, 49.3 / 1459, 2.4, .6 / 1459)
def fan(y0, y1): return dict(kind="inlay", box=(448, 552, y0, y1), base=_bg, dome=6, D=6, only_shell=True, open=2.0, near=.14, lac_lum=.36, carve=1.6, sides=side_of(500, (y0 + y1) / 2, 59, 49.3, 2.4, .36, dx=.6))
_arch = [(500, 763), (480, 772.5), (464, 783.5), (450, 794.5), (433.7, 811), (412.5, 838.7), (401.2, 857.5), (391.4, 881), (387.8, 920), (386.6, 952), (386.6, 972)]
_archi = [(500, 777.5), (475, 790.5), (450, 807), (434, 825), (420, 845), (408, 875), (403.5, 910), (402.3, 952), (402.3, 990)]
_mir = lambda L, c2: L + [(c2 - x, y) for x, y in L[:0:-1]]
Bishop = dict(blade_z0=0, grip=(0.2, 0.24), axis=500, only=[],
    blade=dict(cut_top=950, free=8, x0=380, x1=620, Hb=20, recess=1.8, roof=4.0, dome=5.0, D=7, shoulder_top=235, panel_shoulder_top=235, panel_from=764, ext=17, taper=230, ridge=(500, 94, 690, 1.3),
        inlay=[(430, 496, 262, 335, dict(only_shell=True, near=.1)), (504, 570, 262, 335, dict(only_shell=True, near=.1))] + [(a, b, 355, 664, dict(only_shell=True, near=-1, over=1.5, lac_lum=.30)) for a, b in ((405, 496.5), (503.5, 595))] + [(a, b, 640, 762, dict(only_shell=True, near=.12, over=1.5, lac_lum=.30)) for a, b in ((405, 499), (501, 595))]),
    patch=dict(arch=dict(kind="plate", box=(384, 616, 752, 980), poly=[_mir(_arch, 1000)], inner=[_mir(_archi, 1000)], ink=False, corners=[(500, 763), (388, 972), (612, 972)], Ht=33, R=5, rec=4, Rs=5, dome=7, D=9, lac_lum=.34, open=2.0, sig=8,
            pearls=[(500, 836, 32.5)], solid=[[(405, 882), (436, 842), (470, 864), (500, 866), (530, 864), (564, 842), (595, 882), (595, 925), (560, 957), (500, 966), (440, 957), (405, 925)]]),
        guard=dict(kind="plate", box=(224, 776, 886, 1002), sides=[dict(on="guard", s=.36, hk=.03, pct=30, shell=True, src=(640, 774, 886, 988), c=(707, 934), to=[(932, 0, 1), (932, 1, -1)])], thin=(500, 120, 175, .5), Ht=50, R=13, bev=42, rec=3.5, Rs=5, puff=5, Rp=36, dome=6, D=9, carve_s=2, open=1.6, hole=5,
            poly=[[(224, 886), (382, 886), (384, 952), (430, 954), (470, 962), (500, 971), (530, 962), (570, 954), (616, 952), (618, 886), (776, 886), (776, 1000), (590, 1000), (574, 977.5), (544, 983.5), (524, 990), (500, 998), (476, 990), (456, 983.5), (426, 977.5), (410, 1000), (224, 1000)]]),
        f1=fan(1015, 1093), f2=fan(1121, 1198), f3=fan(1228, 1307),
        bud=dict(kind="plate", box=(428, 572, 1318, 1482), sides=[dict(on="bud", s=.74, hp=8, hk=.1, circ=(500, 1401, 29.5), c=(500, 1401), to=[(1401, 0, 1), (1401, 0, -1)])], Ht=4, R=10, rec=0, vol=[27], vol_fit=(438, 562, 1322, 1476), vb=16, edge_w=.38, vol_sig=5, vol_add=16, ax_k=.65, dome=0, D=8, carve_s=8, no_lac=True, near=9, pearls=[(500, 1401, 23.5)],
            poly=[[(500, 1322), (508, 1334), (560, 1334), (572, 1360), (564, 1390), (554, 1431), (543, 1446), (518, 1466), (500, 1476.5), (482, 1466), (457, 1446), (446, 1431), (436, 1390), (428, 1360), (440, 1334), (492, 1334)]])),
    extra=dict(turn=turned(975, 1360, ratio=49.3 / 59, p=2.4, dx=.6 / 1459, prof=[(975, 59), (985, 60.8), (1010, 61), *cush(1011, 1092.5, 59), (1093, 62), (1114, 62), *cush(1114.5, 1196.5, 59.1), (1197, 62), (1220, 62), *cush(1220.5, 1307.5, 59.2), (1308, 61.3), (1330, 61.3), (1331, 49), (1360, 44)], lac=[(1010.8, 1092.8), (1114.3, 1196.8), (1220.3, 1307.8)])),
    views=[("angle", -0.01, 0.50, .2, "qs"), ("full", -0.01, 1.01, 0.2, "fs"), ("blade", 0.34, 1.0, 0.09, "f"), ("hilt", -0.01, 0.50, 0.2, "f")])

# ---- queen: Peony and Phoenix
_q1, _q2, _q3 = [(1261.8, 40.0), (1275, 40.4), (1315, 42.6), (1355, 44.0), (1370.2, 44.4)], [(1389.3, 44.6), (1404, 45.1), (1447, 46.7), (1486, 47.2), (1501.2, 47.3)], [(1519.8, 47.5), (1585, 47.3), (1634, 44.0), (1646.7, 43.0)]
def feather(y0, y1, hw):
    q = [(0, 1), (0, .8), (.2, .33), (.5, .02), (.97, -.02), (1, .4), (.93, .65), (.65, .9), (.2, 1)]
    return dict(kind="inlay", box=(394, 490, y0 - 2, y1 + 1), base=prof_base(hw, .9, 2.2, 1774, 20, 1745), dome=4.5, D=5, only_shell=True, open=2.0, near=.2, lac_lum=.22, carve=1.8, sides=side_of(443.5, (y0 + y1) / 2, hw, .9, 2.2, .30), poly=[[(397 + 88 * a, y0 + (y1 - y0) * b) for a, b in q]])
_T = lambda a, b, r: [(a, r - 5), (a + 2.5, r - 1.3), (a + 6, r), (b - 6, r), (b - 2.5, r - 1.3), (b, r - 5)]
_peony = [(397, 270), (430, 276), (452, 292), (463, 306), (500, 304), (526, 318), (540, 350), (538, 393), (570, 394), (592, 412), (599, 450), (592, 490), (586, 508), (556, 520), (548, 545), (530, 560), (497, 564), (464, 577), (455, 598), (430, 607), (397, 614)]
Queen = dict(mat=dict(sheen_from=(.35, .6)), blade_z0=0, grip=(0.15, 0.2), axis=443.5, only=[],
    blade=dict(cut_top=1084, free=7, x0=355, x1=532, Hb=15, recess=1.6, roof=2.5, dome=4.5, D=6, shoulder_top=80, panel_shoulder_top=110, ext=70, taper=260,
        inlay=[(355, 532, 195, 1112, dict(only_shell=True, near=-1, over=2.0, lac_lum=.24, open=3.0))]),
    patch=dict(birds=dict(kind="plate", box=(246, 641, 1034, 1244), poly=[[(246, 1034), (346, 1034), (350, 1100), (352, 1150), (535, 1150), (537, 1100), (541, 1034), (641, 1034), (641, 1242), (246, 1242)]], Ht=0, R=4, round=26, round_k=1.15, rec=0, dome=3, D=7, carve_s=2, no_lac=True, open=1.5, hole=6, sig=1.6, smooth=2),
        peony=dict(kind="plate", box=(338, 550, 1062, 1244), poly=[[(245 + x / 2, 933 + y / 2) for x, y in _peony + [(794 - a, b) for a, b in _peony[-2:0:-1]]]], ink=False, drawn=True, Ht=0, R=12, rec=0, vol=[1], vol_fit=(343, 543, 1068, 1239), tight=1.6, smooth=2, vb=12, edge_w=.3, nac=-.2, over=(443.5, 92, 1150, 19), vol_sig=3, vol_k=.5, dome=3, D=6, carve=4, sig=1.2, pearls=[(443.5, 1159, 28)]),
        q1=feather(1264, 1371, _q1), q2=feather(1393, 1502, _q2), q3=feather(1524, 1648, _q3),
        bud=dict(kind="plate", box=(382, 506, 1660, 1756), sides=[dict(on="bud", s=.8, hp=7, hk=.1, circ=(443.5, 1691, 18.5), c=(443.5, 1692), to=[(1697, 0, 1), (1697, 0, -1)])], Ht=4, R=9, rec=0, vol=[10], vol_fit=(387, 500, 1652, 1752), vb=13, edge_w=.38, vol_sig=3, ax_k=.65, dome=0, D=8, carve_s=8, no_lac=True, near=9, pearls=[(443.5, 1692, 24)], pearl_cut=(1713, .02), pearl_k=.6, pearl_vol=.6,
            poly=[[(392, 1664), (495, 1664), (502, 1690), (502, 1720), (492, 1737), (470, 1747), (450, 1751.5), (437, 1751.5), (417, 1747), (395, 1737), (385, 1720), (385, 1690)]])),
    extra=dict(turn=turned(1236, 1672, ratio=.9, p=2.2, tol=0, prof=[(1236, 46)] + _T(1241.5, 1261.5, 51) + _q1 + _T(1370.5, 1389, 50.4) + _q2 + _T(1501.5, 1519.5, 53.5) + _q3 + _T(1647, 1665.5, 48) + [(1672, 40)], lac=[(1261.6, 1370.4), (1389.1, 1501.4), (1519.6, 1646.9)])),
    views=[("angle", -0.01, 0.50, .125, "qs"), ("full", -0.01, 1.01, 0.125, "fs"), ("blade", 0.36, 1.0, 0.055, "f"), ("hilt", -0.01, 0.43, 0.125, "f")])

# ---- king: Sun, Moon and Five Peaks
def ell(cx, cy, rx, ry, n=72): t = np.arange(n) * 2 * np.pi / n; return [(cx + rx * np.cos(a), cy + ry * np.sin(a)) for a in t]
_kq = lambda L: [(243 + x / 2, 794 + y / 2) for x, y in L]
_kb = round_base(53.8 / 1461, 46.6 / 1461, 2.4)
def lotus(y0, y1): return dict(kind="inlay", box=(451, 550, y0, y1), base=_kb, dome=6, D=7, only_shell=True, open=2.0, near=.14, lac_lum=.36, carve=1.6, sides=side_of(500.5, (y0 + y1) / 2, 53.8, 46.6, 2.4, .32))
# the silver rim's own lower edge, measured on the sheet (what lies below it is only the drawn shadow)
_kr = [(290, 1002), (290, 966.5), (300, 969), (312, 972.5), (324, 976.3), (336, 979), (348, 981.2), (360, 983.2), (372, 985), (384, 986.5), (396, 987.8), (408, 989), (420, 990.5), (432, 992.5), (444, 994)]
King = dict(blade_z0=0, grip=(0.2, 0.24), axis=500.5, only=[],
    blade=dict(cut_top=902, free=8, x0=392, x1=609, Hb=20, recess=1.8, roof=4.0, dome=5.0, D=7, shoulder_top=200, panel_shoulder_top=205, ext=60, taper=230, ridge=(500.5, 97, 606, 1.25), hide=[(500.5, 942, 76)],
        pearls=[(500.5, 520, 25)], sil_rings=[(500.5, 520, 25, 29.5)],
        inlay=[(a, b, y0, y1, dict(only_shell=True, near=.1, open=1.8, over=-2)) for y0, y1 in ((243, 287), (333, 374), (416, 460), (518, 574)) for a, b in ((436, 497), (504, 565))] + [(400, 601, 598, 872, dict(only_shell=True, near=.08, open=1.6, over=.8))]),
    patch=dict(arms=dict(kind="plate", box=(243, 758, 868, 1002), round=27, round_at=(500.5, 150, 180), pearl_ctr=True, pits=(13, 2.4), thin=(500.5, 90, 200, .72), Ht=26, R=11, rec=3.5, Rs=5, puff=8, Rp=34, dome=6, D=8, carve_s=4, open=1.8, hole=5, sig=3.2, pearls=[(268, 921.5, 17.5), (733, 922.5, 17.5)],
            poly=[[(243, 868), (396, 868), (401, 917), (430, 912), (430, 905), (571, 905), (571, 912), (600, 917), (605, 868), (758, 868), (758, 1002)] + [(1001 - x, y) for x, y in _kr] + [(557, 984), (444, 984)] + _kr[::-1] + [(243, 1002)]]),
        disc=dict(kind="plate", box=(414, 587, 862, 1022), poly=[ell(500.5, 942, 80, 74.5)], inner=[ell(500.5, 942, 72, 66.5)], ink=False, sig=8, Ht=50, lac_poly=[[(462, 872), (539, 872), (530, 894), (471, 894)]], R=7, rec=3, Rs=8, dome=0, D=8, near=9, carve_s=3.5, lac_lum=.36, open=2.0, pearls=[(500.5, 952.5, 28.6)]),
        l1=lotus(1034, 1101), l2=lotus(1129, 1200), l3=lotus(1232, 1307),
        bud=dict(kind="plate", box=(420, 581, 1329, 1484), Ht=4, R=8, rec=3, Rs=5, vol=[0], vol_fit=(424, 577, 1333, 1480), vol_cap=[(1350, 24), (1360, 29), (1370, 39), (1380, 50), (1392, 61), (1405, 71), (1420, 100)], vb=16, edge_w=.38, vol_sig=7, vol_add=3, dome=3, D=7, carve_s=6, open=1.8, hole=5, pearls=[(500.5, 1366.5, 31)], pearl_ctr=True, pits=(14, 8.5), ax_k=.65, nac=-1.0,
            pearl_poly=_kq([(453, 1130), (453, 1076), (577, 1076), (577, 1130), (562, 1150), (550, 1172), (533, 1157), (515, 1133), (497, 1157), (480, 1172), (468, 1150)]),
            poly=[_kq([(425, 1074), (605, 1074), (618, 1086), (650, 1123), (671, 1200), (663, 1260), (631, 1311), (578, 1343), (576, 1362), (556, 1370), (515, 1373), (474, 1370), (455, 1362), (452, 1343), (400, 1311), (367, 1260), (359, 1200), (380, 1123), (412, 1086)])])),
    extra=dict(turn=turned(985, 1340, ratio=46.6 / 53.8, p=2.4, prof=[(985, 55.2), (1029.5, 55.2), *cush(1030, 1100.3, 53.8), (1100.8, 56.6), (1120.3, 56.6), *cush(1120.8, 1199.7, 53.8), (1200.2, 56.6), (1221.3, 56.6), *cush(1221.8, 1308.7, 53.9), (1309.2, 55), (1331.5, 55), (1332, 40), (1340, 36)], lac=[(1029.8, 1100.5), (1120.6, 1200), (1221.6, 1309)])),
    views=[("face", 0.30, 0.42, 0.075, "f"), ("angle", -0.01, 0.50, .19, "qs"), ("full", -0.01, 1.01, 0.19, "fs"), ("blade", 0.38, 1.0, 0.08, "f"), ("hilt", -0.01, 0.46, 0.19, "f")])

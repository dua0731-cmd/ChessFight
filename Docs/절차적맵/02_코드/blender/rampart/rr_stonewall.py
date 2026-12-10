"""A wall face whose stones are laid by rule over the whole wall: no tile, nothing repeats (2026-12-03 evening).

JY on the wall made of a seamless stone tile: "벽돌 패턴이 너무 규칙적이고, 크기도 다 똑같고, 타일링되는게 뻔히 보여서 징그러울 정도야.
저 벽돌 하나하나가 더 크면 좋겠고, 내가 원하는건 3,4번 이미지때를 목표로, 그것보다 더 퀄리티 좋게 만드는건데 … 정말 그냥 민 벽에다가
텍스처만으로 저런 느낌을 주긴 힘들까? 그리고 절차적 쉐이더로 우리 게임의 그림체와 맞으면서 저정도 퀄리티를 내고싶은데"
(images 3 and 4 = the wall-test Tripo modules as a six-bay wall, gen/rampart/modwall1).

The LAYOUT is the rule, for the wall as a whole (third version, after a critic found even courses and cushion stones):
  bands     the wall is cut into bands of unequal height (a band is about two courses); a band's upper and lower edges
            are the only bed joints that run on;
  cells     every band is a row of cells on a jittered grid; odd bands push their cell edges away from the edges of the
            bands above and below (no joint over a joint);
  a cell    is one of: one or two TALL blocks the height of the band; two courses, split at a height of the cell's own,
            each cut into one to four stones; three low courses. So bed joints break from cell to cell and stones come in
            many sizes, a few of them big;
  ground    the cells standing on the ground are always two courses, and their lower course stands out as a plinth;
  top       the last half metre under the parapet is one straight course that stands out a little (a string course);
  a stone   hand-dressed by formula: an outline that wanders, shoulders of uneven width (round on some stones, chamfered
            on others), a stand-out and tilt of its own, one to three flat cuts across the face, broken corners, nicks,
            pits, scratches, a patch or two of lighter or darker tone.
Everything is a closed formula of (x, z, band, cell, stone, seed): the same thing can run as a shader on a plain quad in
the game (see flat_mesh: the wall as two triangles with a normal picture and a mask picture).

  build(col, name, p, q, height, mat, ...)   one run from p to q
  material(stone)                            our stone tone, each stone's own tone step, pale lips, joints, patches, and
                                             the same paint layer as on the Tripo modules
"""
import math

import bpy
import numpy as np
from mathutils import Vector

P = dict(
    band=1.4,             # mean band height (m): about two courses
    band_jit=0.20,        # +- share
    first=0.0,            # if > 0, the first band above the ground line is exactly this high (a mound's top becomes a bed joint)
    cope=0.45,            # the top course under the parapet (m); 0 = none
    cell=2.6,             # mean cell width (m)
    cell_jit=0.25,        # cell edges move by up to this share of the mean either way
    min_off=0.30,         # a joint keeps at least this far from the joint below it (m)
    length=1.5,           # mean stone length inside a cell (m)
    slab=2.7,             # no stone longer than this many times its height
    big=0.28,             # share of cells that are tall blocks
    big_w=2.0,            # widest single tall block (m); wider cells hold two or three
    small=0.08,           # share of cells with three low courses
    split=(0.33, 0.67),   # where a two-course cell is split, as a share of its height
    gap=(0.008, 0.018),   # joint width (m), per stone
    depth=0.040,          # joint floor behind the face (m)
    shoulder=(0.016, 0.036),   # width of the dressed edge (m), per stone; it also varies along the edge
    drop=(0.012, 0.022),       # how far the edge falls before the joint (m), per stone
    round=(0.0, 0.4),          # 0 = a flat chamfer, 1 = a quarter round, per stone
    radius=(0.008, 0.06),      # corner radius in plan (m), each corner its own
    wobble=0.008,         # the outline wanders by about this (m)
    warp=(0.030, 0.022),  # the whole bond wanders: along the wall, up and down (m); no joint is a ruler line
    face=0.0008,          # the face rises and falls by about this (m) in broad waves
    facets=0.4,           # mean number of flat cuts across a face
    facet_tilt=(0.012, 0.035),   # slope of a cut (m per m)
    tilt=0.004,           # +- slope of a stone's face (m per m)
    stand=0.007,          # +- a stone stands out or back (m)
    pillow=0.0,           # the middle of a face swells by up to this (m)
    chip=0.30,            # share of stones with a broken corner
    nicks=1.0,            # mean number of small nicks on a stone's edges
    pits=1.2,             # mean number of pits a stone (small and sharp; the count differs a lot from stone to stone)
    scratch=0.5,          # mean number of scratches a stone
    plinth=0.16,          # the footing course stands out by this (m); 0 = none
    plinth_h=1.0,         # stones whose top lies within this of the ground belong to the footing
    band_out=0.11,        # the top course stands out by this (m)
)


def say(*a):
    print('STONEWALL', *a, flush=True)


def _h(k, r, s):
    """A number in [0, 1) from three integers (arrays allowed)."""
    x = (np.asarray(k, dtype=np.int64) * 374761393 + np.asarray(r, dtype=np.int64) * 668265263 + np.int64(s) * 974634089) & 0xFFFFFFFF
    x = ((x ^ (x >> 13)) * 1274126177) & 0xFFFFFFFF
    x = x ^ (x >> 16)
    x = ((x ^ (x >> 11)) * 1540483477) & 0xFFFFFFFF
    x = x ^ (x >> 15)
    return (x & 0xFFFFFF) / float(1 << 24)


def _lerp(ab, t):
    return ab[0] + (ab[1] - ab[0]) * t


def _smooth(t):
    t = np.clip(t, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


# ------------------------------------------------------------------------------------------------------- the layout
def bands(height, z0, seed, par):
    """Band edges from below the ground (z0) to the top. Returns (edges, index of the band that starts at z = 0,
    index of the top course or -1)."""
    cope = par['cope'] if (par['cope'] > 0.0 and height > par['band'] * 1.5) else 0.0
    first = par['first'] if (par['first'] > 0.0 and height - cope > par['first'] + par['band'] * 0.6) else 0.0
    mid = height - cope - first
    n = max(1, int(round(mid / par['band'])))
    w = 1.0 + (_h(np.arange(n), 7, seed) - 0.5) * 2.0 * par['band_jit']
    w *= mid / w.sum()
    up = [0.0] + ([first] if first else [])
    for v in w:
        up.append(up[-1] + float(v))
    up[-1] = height - cope
    if cope:
        up.append(height)
    below = []
    z = 0.0
    while z > z0:
        z -= par['band']
        below.append(z)
    edges = np.array(below[::-1] + up)
    return edges, len(below), (len(edges) - 2 if cope else -1)


def _plain(r, xa, xb, seed, par):
    W, J = par['cell'], par['cell_jit']
    k = np.arange(int(math.floor(xa / W)) - 3, int(math.ceil(xb / W)) + 4)
    return k, (k + _h(r, 3, seed) + (_h(k, r, seed + 11) - 0.5) * 2.0 * J) * W


def joints(r, xa, xb, seed, par):
    """Cell edges of band r between xa and xb (sorted), with their own numbers."""
    k, x = _plain(r, xa, xb, seed, par)
    if r % 2:                                     # an odd band gives way to the bands above and below
        m = par['min_off']
        for _ in range(2):
            for rr in (r - 1, r + 1):
                _, xn = _plain(rr, xa - 3 * par['cell'], xb + 3 * par['cell'], seed, par)
                i = np.clip(np.searchsorted(xn, x), 1, len(xn) - 1)
                near = np.where(np.abs(x - xn[i - 1]) < np.abs(x - xn[i]), xn[i - 1], xn[i])
                d = x - near
                x = np.where(np.abs(d) < m, near + np.where(d >= 0, m, -m), x)
        keep = np.ones(len(x), bool)              # two edges pushed toward each other: the second goes (one wider cell)
        last = 0
        for i in range(1, len(x)):
            if x[i] - x[last] < 0.5 * par['cell'] * (1.0 - 2.0 * par['cell_jit']) + 0.12:
                keep[i] = False
            else:
                last = i
        k, x = k[keep], x[keep]
    return k, x


def pattern(kk, r, xl, xr, zb, zt, seed, par, kind):
    """The stones of one cell: list of (x0, x1, z0, z1, number). kind: 'free', 'ground' (always two courses), 'cope'."""
    w, h = xr - xl, zt - zb
    u = [float(_h(kk, r, seed + 200 + j)) for j in range(8)]
    out = []

    def row(z0, z1, n, sub0, prev):
        cuts = [xl + w * (i + (float(_h(kk * 31 + i, r, seed + 240 + sub0)) - 0.5) * 0.5) / n for i in range(1, n)]
        for i in range(len(cuts)):
            for pc in prev:
                if abs(cuts[i] - pc) < par['min_off']:
                    cuts[i] = pc + (par['min_off'] if cuts[i] >= pc else -par['min_off'])
        cuts = sorted(c for c in cuts if xl + 0.55 < c < xr - 0.55)
        ends = [xl] + cuts + [xr]
        for i in range(len(ends) - 1):
            out.append((ends[i], ends[i + 1], z0, z1, sub0 + i))
        return cuts, sub0 + len(ends) - 1
    if kind == 'cope':
        row(zb, zt, max(1, int(math.ceil(w / (par['slab'] * 1.6 * h)))) if w < par['cell'] * 1.15 else max(2, int(math.ceil(w / (par['slab'] * 1.6 * h)))), 0, [])
        return out
    if kind == 'free' and u[0] < par['big']:
        row(zb, zt, 1 if w <= par['big_w'] else (2 if w <= par['big_w'] * 2.1 else 3), 0, [])
        return out
    if kind == 'free' and u[0] > 1.0 - par['small']:
        zc = [zb, zb + h * (0.29 + 0.08 * u[2]), zb + h * (0.62 + 0.08 * u[3]), zt]
    else:
        zc = [zb, zb + h * (par['split'][0] + (par['split'][1] - par['split'][0]) * u[2]), zt]
    prev, sub = [], 0
    for j in range(len(zc) - 1):
        n = int(max(1, min(4, round(w / par['length'] + (u[4 + j] - 0.5) * 0.9))))
        n = max(n, int(math.ceil(w / (par['slab'] * (zc[j + 1] - zc[j])) - 1e-6)))      # no slab-long stones
        prev, sub = row(zc[j], zc[j + 1], n, sub, prev)
    return out


# ------------------------------------------------------------------------------------------------------- the relief
def _waves(sid, r, seed, X, Z, lam):
    """A smooth field of the stone's own, about -1..1: a few crossing waves with wavelengths in lam (metres)."""
    tot = 0.0
    out = 0.0
    for j in range(4):
        u1, u2, u3 = (_h(sid, r, seed + 3 * j + c) for c in range(3))
        wl = lam[0] + (lam[1] - lam[0]) * u1
        ang = u2 * 2.0 * np.pi
        out = out + wl * np.cos((2.0 * np.pi / wl) * (np.cos(ang) * X + np.sin(ang) * Z) + u3 * 2.0 * np.pi)
        tot = tot + wl
    return out / tot


def field(xs, zs, height, seed, par, ground=None, z0=-0.6):
    """Relief and masks on the grid xs (along the wall) by zs (up). Returns dict of (nz, nx) arrays:
    y (metres out of the wall plane: 0 = the face, negative = behind), tone, edge, cav, up, patch."""
    nx, nz = len(xs), len(zs)
    Y = np.full((nz, nx), -par['depth'])
    tone = np.zeros((nz, nx), np.float32)
    edge = np.zeros((nz, nx), np.float32)
    cav = np.ones((nz, nx), np.float32)
    upm = np.zeros((nz, nx), np.float32)
    patch = np.zeros((nz, nx), np.float32)
    edges, base, cope_i = bands(height, z0, seed, par)
    count = 0
    for ri in range(len(edges) - 1):
        r = ri - base                                     # band number, 0 at the ground line
        zb, zt = float(edges[ri]), float(edges[ri + 1])
        rows = np.nonzero((zs >= zb) & ((zs < zt) | (ri == len(edges) - 2)))[0]
        if rows.size == 0:
            continue
        Zr = zs[rows]
        nr = len(rows)
        k, jx = joints(r + 1000, xs[0] - 1.0, xs[-1] + 1.0, seed, par)
        X0 = np.zeros((nr, nx))
        X1 = np.ones((nr, nx))
        Z0 = np.full((nr, nx), zb)
        Z1 = np.full((nr, nx), zt)
        ID = np.zeros((nr, nx), np.int64)
        OUT = np.zeros((nr, nx))
        here = []
        for ci in range(len(jx) - 1):
            xl, xr = float(jx[ci]), float(jx[ci + 1])
            a, b = int(np.searchsorted(xs, xl)), int(np.searchsorted(xs, xr))
            if b <= a:
                continue
            g = float(ground(np.array([(xl + xr) / 2.0]))[0]) if ground is not None else 0.0
            kind = 'cope' if ri == cope_i else ('ground' if (abs(g - zb) < 0.3 or zt <= g + 0.05) else 'free')
            for (x0, x1, y0, y1, sub) in pattern(int(k[ci]), r, xl, xr, zb, zt, seed, par, kind):
                ca, cb = max(a, int(np.searchsorted(xs, x0))), min(b, int(np.searchsorted(xs, x1)))
                ra = int(np.searchsorted(Zr, y0))
                rb = nr if y1 >= zt - 1e-9 else int(np.searchsorted(Zr, y1))
                if cb <= ca or rb <= ra:
                    continue
                sid = int(k[ci]) * 16 + sub
                X0[ra:rb, ca:cb], X1[ra:rb, ca:cb], Z0[ra:rb, ca:cb], Z1[ra:rb, ca:cb], ID[ra:rb, ca:cb] = x0, x1, y0, y1, sid
                o = par['plinth'] if (par['plinth'] > 0.0 and kind != 'cope' and y1 <= g + par['plinth_h'] + 1e-6) else 0.0
                OUT[ra:rb, ca:cb] = o + (par['band_out'] if kind == 'cope' else 0.0)
                here.append((ra, rb, ca, cb, x0, x1, y0, y1, sid, o + (par['band_out'] if kind == 'cope' else 0.0)))
        u = [_h(ID, r, seed + c) for c in range(21, 36)]
        gap = _lerp(par['gap'], u[10])
        cx, hw = (X0 + X1) / 2.0, (X1 - X0) / 2.0 - gap / 2.0
        cz, hh = (Z0 + Z1) / 2.0, (Z1 - Z0) / 2.0 - gap / 2.0
        X = xs[None, :]
        Z = Zr[:, None]
        right, upper = X > cx, Z > cz
        rc = np.where(right, np.where(upper, _lerp(par['radius'], u[2]), _lerp(par['radius'], u[3])),
                      np.where(upper, _lerp(par['radius'], u[4]), _lerp(par['radius'], u[5])))
        rc = np.minimum(rc, np.minimum(hw, hh) * 0.6)
        qx = np.abs(X - cx) - (hw - rc)
        qz = np.abs(Z - cz) - (hh - rc)
        sd = np.hypot(np.maximum(qx, 0.0), np.maximum(qz, 0.0)) + np.minimum(np.maximum(qx, qz), 0.0) - rc
        if nr > 1:
            gz_, gx_ = np.gradient(sd, float(zs[1] - zs[0]), float(xs[1] - xs[0]))
            edir = (-0.55 * gx_ + 0.83 * gz_) / np.maximum(np.hypot(gx_, gz_), 1e-6)   # +1 on edges facing up and left, -1 down and right
        else:
            edir = np.zeros((nr, nx))
        d = -sd + par['wobble'] * _waves(ID, r, seed + 100, X, Z, (0.14, 0.38))         # metres inside the stone's wandering outline
        sh = np.maximum(_lerp(par['shoulder'], u[0]) * (1.0 + 0.7 * _waves(ID, r, seed + 120, X, Z, (0.10, 0.28))), 0.010)
        dr = _lerp(par['drop'], u[1])
        t = np.clip(d / sh, 0.0, 1.0)
        rnd = _lerp(par['round'], u[11])
        prof = np.sqrt(np.clip(1.0 - (1.0 - t) ** 2, 0.0, 1.0)) * rnd + t * (1.0 - rnd)   # between a chamfer and a quarter round
        px = (X - cx) / np.maximum(hw, 1e-3)
        pz = (Z - cz) / np.maximum(hh, 1e-3)
        own = (u[6] - 0.5) * 2.0 * par['stand'] + (u[7] - 0.5) * 2.0 * par['tilt'] * (X - cx) + (u[8] - 0.5) * 2.0 * par['tilt'] * (Z - cz) \
            + par['pillow'] * u[9] * (1.0 - px * px) * (1.0 - pz * pz) + par['face'] * _waves(ID, r, seed + 140, X, Z, (0.22, 0.60))
        nf = np.floor(par['facets'] * 2.0 * u[12] + 0.5)
        for j in range(3):                                # flat cuts: each shaves a wedge off one side of a line across the face
            v1, v2, v3 = (_h(ID, r, seed + 160 + 3 * j + c) for c in range(3))
            ang = v1 * 2.0 * np.pi
            s_ = (X - cx) * np.cos(ang) + (Z - cz) * np.sin(ang) - (v2 - 0.5) * 0.9 * np.minimum(hw, hh)
            own = own - np.where(nf > j, _lerp(par['facet_tilt'], v3) * np.maximum(s_, 0.0), 0.0)
        level = own + OUT
        lip = -dr + level                                 # the level at the stone's outline
        inside = d > 0.0
        tj = _smooth(-d / (gap * 0.5 + 0.004))             # 0 at the outline, 1 in the middle of the joint
        y = np.where(inside, -dr * (1.0 - prof) + level, lip * (1.0 - tj) + (OUT - par['depth']) * tj)
        pt = np.zeros((nr, nx), np.float32)
        # broken corners, nicks, pits, scratches, tone patches: stone by stone
        for (ra, rb, ca, cb, x0, x1, y0, y1, sid, o) in here:
            count += 1
            g2 = float(_lerp(par['gap'], _h(sid, r, seed + 31))) * 0.5
            hx0, hx1, hz0, hz1 = x0 + g2, x1 - g2, y0 + g2, y1 - g2
            Xs, Zs = X[:, ca:cb], Z[ra:rb]
            ys = y[ra:rb, ca:cb]
            lv = level[ra:rb, ca:cb]
            floor = o - par['depth'] + 0.004
            drs = float(_lerp(par['drop'], _h(sid, r, seed + 22)))
            v = float(_h(sid, r, seed + 37))
            for c in range((1 if v < par['chip'] else 0) + (1 if v < par['chip'] * 0.3 else 0)):
                w1, w2, w3, w4, w5 = (float(_h(sid, r, seed + 40 + 7 * c + j)) for j in range(5))
                corner = int(w1 * 4) % 4
                ex = (Xs - hx0) if corner in (0, 3) else (hx1 - Xs)
                ez = (Zs - hz0) if corner in (0, 1) else (hz1 - Zs)
                la, lb, dep = 0.10 + 0.24 * w2 * w2, 0.08 + 0.14 * w3, 0.020 + 0.034 * w4
                tt = ex / la + ez / lb + 0.10 * np.cos(31.0 * ex + 6.28 * w5) * np.cos(27.0 * ez + 6.28 * w4)     # a break is never a ruler line
                cut = lv - (dep + drs * 0.7) * np.clip(1.0 - tt, 0.0, 1.0)                      # a flat facet sloping to the corner
                ys[...] = np.where(tt < 1.0, np.minimum(ys, np.maximum(cut, floor)), ys)
            for c in range(int(par['nicks'] * 2.0 * float(_h(sid, r, seed + 33)) + 0.5)):
                w1, w2, w3, w4 = (float(_h(sid, r, seed + 60 + 5 * c + j)) for j in range(4))
                side = int(w1 * 4) % 4                                  # top, bottom, left, right
                if side < 2:
                    along = np.abs(Xs - (hx0 + (0.12 + 0.76 * w2) * (hx1 - hx0)))
                    perp = (hz1 - Zs) if side == 0 else (Zs - hz0)
                else:
                    along = np.abs(Zs - (hz0 + (0.2 + 0.6 * w2) * (hz1 - hz0)))
                    perp = (Xs - hx0) if side == 2 else (hx1 - Xs)
                tt = along / (0.02 + 0.07 * w3) + np.maximum(perp, 0.0) / (0.03 + 0.05 * w4)
                ys[...] = np.where(tt < 1.0, np.maximum(ys - (0.010 + 0.014 * w4) * (1.0 - tt), np.minimum(ys, floor)), ys)
            for c in range(int(par['pits'] * 2.4 * float(_h(sid, r, seed + 35)) ** 2 + 0.5)):       # few on most stones, many on some
                w1, w2, w3, w4 = (float(_h(sid, r, seed + 80 + 5 * c + j)) for j in range(4))
                pxc = hx0 + (0.08 + 0.84 * w1) * (hx1 - hx0)
                pzc = hz0 + (0.14 + 0.72 * w2) * (hz1 - hz0)
                rad = 0.006 + 0.016 * w3 ** 3
                rr2 = ((Xs - pxc) / (rad * (1.0 + 1.5 * w4 * w4))) ** 2 + ((Zs - pzc) / rad) ** 2
                ys -= (0.0035 + 0.006 * w3) * np.exp(-rr2 * rr2)                 # a flat-bottomed, sharp-rimmed pit
            for c in range(int(par['scratch'] * 2.0 * float(_h(sid, r, seed + 39)) + 0.5)):
                w1, w2, w3, w4 = (float(_h(sid, r, seed + 120 + 5 * c + j)) for j in range(4))
                x1_ = hx0 + (0.1 + 0.6 * w1) * (hx1 - hx0)
                z1_ = hz0 + (0.2 + 0.6 * w2) * (hz1 - hz0)
                ang = (w3 - 0.5) * 1.3
                ln = 0.10 + 0.25 * w4
                dx, dz = math.cos(ang), math.sin(ang)
                al = np.clip((Xs - x1_) * dx + (Zs - z1_) * dz, 0.0, ln)
                dist2 = (Xs - x1_ - al * dx) ** 2 + (Zs - z1_ - al * dz) ** 2
                ys -= 0.0026 * np.exp(-dist2 / 0.0045 ** 2)
            for c in range(1 + int(2.0 * float(_h(sid, r, seed + 41)))):     # patches of other tone, hard-edged like brush blocks
                w1, w2, w3, w4, w5 = (float(_h(sid, r, seed + 140 + 6 * c + j)) for j in range(5))
                pcx, pcz = hx0 + (0.2 + 0.6 * w1) * (hx1 - hx0), hz0 + (0.25 + 0.5 * w2) * (hz1 - hz0)
                pw, ph = (0.08 + 0.30 * w3) * (hx1 - hx0), (0.06 + 0.16 * w4) * (hz1 - hz0)
                m = (np.abs(Xs - pcx) < pw * (1.0 + 0.10 * np.cos(23.0 * Zs + 6.28 * w5))) & (np.abs(Zs - pcz) < ph * (1.0 + 0.10 * np.cos(19.0 * Xs + 6.28 * w3)))
                pt[ra:rb, ca:cb] = np.where(m, (0.5 + 0.5 * w1) * (1.0 if w5 > 0.45 else -1.0), pt[ra:rb, ca:cb])
        Y[rows, :] = y
        tone[rows, :] = _h(ID, r, seed + 28)
        edge[rows, :] = np.where(inside, 1.0 - t, 0.0)                     # 1 at the lip of the stone, 0 on its face
        cav[rows, :] = np.where(inside, 0.0, tj)
        upm[rows, :] = np.where(inside, edir * (1.0 - t), 0.0)             # the edge's painted light: + upper and left, - lower and right
        patch[rows, :] = np.where(inside, pt * t, 0.0)
    if par['warp'][0] > 0.0 or par['warp'][1] > 0.0:      # no joint is a ruler line: the same smooth warp for every field
        Xg, Zg = xs[None, :], zs[:, None]
        wx = np.zeros((nz, nx))
        wz = np.zeros((nz, nx))
        for j in range(5):
            a1, a2, a3, a4, a5, a6 = (float(_h(j, 77, seed + c)) for c in range(6))
            lx, lz = 1.3 + 3.2 * a1, 1.6 + 3.5 * a4
            wx += np.cos(2.0 * np.pi * (Zg / lx + 0.35 * Xg / lx) + 6.28 * a2) * (0.5 + a3)
            wz += np.cos(2.0 * np.pi * (Xg / lz + 0.25 * Zg / lz) + 6.28 * a5) * (0.5 + a6)
        dx = float(xs[1] - xs[0])
        dz = float(zs[1] - zs[0])
        fx = np.clip(np.arange(nx)[None, :] + par['warp'][0] * wx / 3.0 / dx, 0.0, nx - 1.001)
        fz = np.clip(np.arange(nz)[:, None] + par['warp'][1] * wz / 3.0 / dz, 0.0, nz - 1.001)
        fz[-1, :] = nz - 1.001                                 # the top edge stays straight (the parapet sits on it)
        i0, j0 = fx.astype(np.int64), fz.astype(np.int64)
        tx, tz = fx - i0, fz - j0

        def pull(A, nearest=False):
            if nearest:
                return A[np.rint(fz).astype(np.int64), np.rint(fx).astype(np.int64)]
            return (A[j0, i0] * (1 - tx) + A[j0, i0 + 1] * tx) * (1 - tz) + (A[j0 + 1, i0] * (1 - tx) + A[j0 + 1, i0 + 1] * tx) * tz
        Y, edge, cav, upm, patch = pull(Y), pull(edge), pull(cav), pull(upm), pull(patch)
        tone = pull(tone, nearest=True)
    return dict(y=Y, tone=tone, edge=edge, cav=cav, up=upm, patch=patch, bands=len(edges) - 1 - base, stones=count)


def mesh(name, length, height, seed, par, res=0.01, z0=-0.6, ground=None):
    """The wall sheet: x along (0..length), z up (z0..height), stones out toward -y."""
    nx = int(round(length / res)) + 1
    nz = int(round((height - z0) / res)) + 1
    xs = np.linspace(0.0, length, nx)
    zs = np.linspace(z0, height, nz)
    f = field(xs, zs, height, seed, par, ground=ground, z0=z0)
    X, Z = np.meshgrid(xs, zs)
    co = np.stack([X, -f['y'], Z], -1).reshape(-1, 3).astype(np.float32)
    a = (np.arange(nz - 1)[:, None] * nx + np.arange(nx - 1)[None, :]).ravel()
    faces = np.stack([a, a + 1, a + nx + 1, a + nx], 1).astype(np.int32)
    me = bpy.data.meshes.new(name)
    me.vertices.add(len(co))
    me.vertices.foreach_set('co', co.ravel())
    me.loops.add(faces.size)
    me.loops.foreach_set('vertex_index', faces.ravel())
    me.polygons.add(len(faces))
    me.polygons.foreach_set('loop_start', np.arange(0, faces.size, 4, dtype=np.int32))
    me.polygons.foreach_set('use_smooth', np.ones(len(faces), bool))
    me.update(calc_edges=True)
    me.validate()
    for key in ('tone', 'edge', 'cav', 'up', 'patch'):
        at = me.attributes.new('rr_' + key, 'FLOAT', 'POINT')
        at.data.foreach_set('value', f[key].ravel().astype(np.float32))
    me['bands'], me['stones'] = int(f['bands']), int(f['stones'])
    return me


def flat_mesh(name, length, height, seed, par, res=0.005, z0=-0.6, ground=None):
    """The same wall as a PLAIN quad: the relief is not built, only its normal and masks are written as pictures
    (what a shader would compute per pixel in the game). Returns (mesh, normal image, mask image)."""
    nx = int(round(length / res)) + 1
    nz = int(round((height - z0) / res)) + 1
    xs = np.linspace(0.0, length, nx)
    zs = np.linspace(z0, height, nz)
    f = field(xs, zs, height, seed, par, ground=ground, z0=z0)
    h = f['y']
    gx = np.gradient(h, res, axis=1)
    gz = np.gradient(h, res, axis=0)
    inv = 1.0 / np.sqrt(1.0 + gx * gx + gz * gz)
    px = np.ones((nz, nx, 4), np.float32)
    px[:, :, 0], px[:, :, 1], px[:, :, 2] = -gx * inv * 0.5 + 0.5, -gz * inv * 0.5 + 0.5, inv * 0.5 + 0.5
    nimg = bpy.data.images.new('RR_n_' + name, nx, nz, alpha=True, float_buffer=True, is_data=True)
    nimg.pixels.foreach_set(px.ravel())
    nimg.pack()
    px[:, :, 0], px[:, :, 1], px[:, :, 2], px[:, :, 3] = f['tone'], f['edge'], f['cav'], f['up'] * 0.5 + 0.5
    mimg = bpy.data.images.new('RR_m_' + name, nx, nz, alpha=True, float_buffer=True, is_data=True)
    mimg.alpha_mode = 'CHANNEL_PACKED'                     # four separate masks, not a colour with transparency
    mimg.pixels.foreach_set(px.ravel())
    mimg.pack()
    me = bpy.data.meshes.new(name)
    me.from_pydata([(0.0, 0.0, z0), (length, 0.0, z0), (length, 0.0, height), (0.0, 0.0, height)], [], [(0, 1, 2, 3)])
    uv = me.uv_layers.new(name='UVMap')
    for i, c in enumerate(((0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0))):
        uv.data[i].uv = c
    me.update()
    me['bands'], me['stones'] = int(f['bands']), int(f['stones'])
    return me, nimg, mimg


# ------------------------------------------------------------------------------------------------------- the material
def material(stone, name='RR_stonewall', paint_layer=None, tone=0.05, step=0.09, lip=0.025, joint=0.48, rough=0.68, top=0.13,
             patches=0.03, images=None, hue=0.02, chroma=0.9):
    """Our stone under: a tone of its own per stone (now and then a clear step), paler dressed lips (a touch more on the
    upper lip, as the measure sheets paint it), joints a little darker, a patch or two of other tone on a face; then the
    paint layer of the Tripo modules."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    b = nt.nodes['Principled BSDF']

    def attr(n):
        a = nt.nodes.new('ShaderNodeAttribute')
        a.attribute_type = 'GEOMETRY'
        a.attribute_name = 'rr_' + n
        return a.outputs.get('Fac') or a.outputs.get('Factor') or a.outputs[2]

    def math_(op, x, y=None, clamp=False):
        m = nt.nodes.new('ShaderNodeMath')
        m.operation = op
        m.use_clamp = clamp
        for s, v in zip(m.inputs, (x, y)):
            if v is None:
                continue
            if isinstance(v, bpy.types.NodeSocket):
                nt.links.new(v, s)
            else:
                s.default_value = v
        return m.outputs[0]
    if images:                                           # a plain quad: masks and normal come from pictures
        nimg, mimg = images
        co = nt.nodes.new('ShaderNodeTexCoord')
        tm = nt.nodes.new('ShaderNodeTexImage')
        tm.image, tm.interpolation, tm.extension = mimg, 'Linear', 'EXTEND'
        nt.links.new(co.outputs['UV'], tm.inputs['Vector'])
        sp = nt.nodes.new('ShaderNodeSeparateColor')
        nt.links.new(tm.outputs['Color'], sp.inputs['Color'])
        idm = nt.nodes.new('ShaderNodeTexImage')              # the stone's own number must not blend across a joint
        idm.image, idm.interpolation, idm.extension = mimg, 'Closest', 'EXTEND'
        nt.links.new(co.outputs['UV'], idm.inputs['Vector'])
        sp2 = nt.nodes.new('ShaderNodeSeparateColor')
        nt.links.new(idm.outputs['Color'], sp2.inputs['Color'])
        t, e, c = sp2.outputs[0], sp.outputs[1], sp.outputs[2]
        pch = None
        u = math_('SUBTRACT', math_('MULTIPLY', tm.outputs['Alpha'], 2.0), 1.0)
        tn = nt.nodes.new('ShaderNodeTexImage')
        tn.image, tn.interpolation, tn.extension = nimg, 'Cubic', 'EXTEND'
        nt.links.new(co.outputs['UV'], tn.inputs['Vector'])
        vm = nt.nodes.new('ShaderNodeVectorMath')
        vm.operation = 'MULTIPLY_ADD'
        nt.links.new(tn.outputs['Color'], vm.inputs[0])
        vm.inputs[1].default_value = (2.0, 2.0, 2.0)
        vm.inputs[2].default_value = (-1.0, -1.0, -1.0)
        sx = nt.nodes.new('ShaderNodeSeparateXYZ')
        nt.links.new(vm.outputs['Vector'], sx.inputs['Vector'])
        cb = nt.nodes.new('ShaderNodeCombineXYZ')              # tangent frame of the wall face: u = +x, v = +z, out = -y
        nt.links.new(sx.outputs['X'], cb.inputs['X'])
        nt.links.new(math_('MULTIPLY', sx.outputs['Z'], -1.0), cb.inputs['Y'])
        nt.links.new(sx.outputs['Y'], cb.inputs['Z'])
        vt = nt.nodes.new('ShaderNodeVectorTransform')
        vt.vector_type, vt.convert_from, vt.convert_to = 'NORMAL', 'OBJECT', 'WORLD'
        nt.links.new(cb.outputs['Vector'], vt.inputs['Vector'])
        nt.links.new(vt.outputs['Vector'], b.inputs['Normal'])
    else:
        t, e, c, u, pch = attr('tone'), attr('edge'), attr('cav'), attr('up'), attr('patch')
    wn = nt.nodes.new('ShaderNodeTexWhiteNoise')
    wn.noise_dimensions = '1D'
    nt.links.new(t, wn.inputs['W'])
    sep = nt.nodes.new('ShaderNodeSeparateXYZ')
    nt.links.new(wn.outputs['Color'], sep.inputs['Vector'])
    r1, r2, r3 = sep.outputs
    val = math_('ADD', 1.0, math_('MULTIPLY', math_('SUBTRACT', r1, 0.5), 2.0 * tone))
    val = math_('MULTIPLY', val, math_('SUBTRACT', 1.0, math_('MULTIPLY', math_('GREATER_THAN', r2, 0.84), step)))
    val = math_('MULTIPLY', val, math_('ADD', 1.0, math_('MULTIPLY', math_('LESS_THAN', r2, 0.14), step * 0.6)))
    lipf = math_('MULTIPLY', math_('MULTIPLY', e, math_('SUBTRACT', 1.0, e)), 4.0)          # a band along the lip, none in the joint
    gain = math_('ADD', math_('MULTIPLY', lipf, lip), math_('MULTIPLY', u, top))
    if pch is not None:
        gain = math_('ADD', gain, math_('MULTIPLY', pch, patches))
    val = math_('MULTIPLY', val, math_('ADD', 1.0, gain))
    val = math_('MULTIPLY', val, math_('SUBTRACT', 1.0, math_('MULTIPLY', c, joint)))
    hs = nt.nodes.new('ShaderNodeHueSaturation')
    hs.inputs['Color'].default_value = tuple(stone) + (1.0,)
    nt.links.new(val, hs.inputs['Value'])
    nt.links.new(math_('ADD', 0.5, math_('MULTIPLY', math_('SUBTRACT', r3, 0.5), 2.0 * hue)), hs.inputs['Hue'])
    sat = math_('ADD', 1.0, math_('MULTIPLY', math_('SUBTRACT', r1, 0.5), 2.0 * chroma))                                  # some stones greyer, some warmer
    sat = math_('ADD', math_('SUBTRACT', sat, math_('MULTIPLY', lipf, 0.08)), math_('MULTIPLY', c, 0.40))                  # joints warm, never grey
    nt.links.new(sat, hs.inputs['Saturation'])
    nt.links.new(hs.outputs['Color'], b.inputs['Base Color'])
    b.inputs['Roughness'].default_value = rough
    if paint_layer:
        import paintlayer as PL
        d, tm_, ti, no, ro = paint_layer
        PL.add_layer(mat, d, tile_m=tm_, tint=ti, normal=no, rough=ro)
    return mat


WT_TARGET = (0.0772, 0.4734, 0.6845)     # the tone the wall test brought its Tripo modules to (modkit log: hue, saturation, value)


def hsv(rgb):
    r, g, b = rgb
    mx, mn = max(rgb), min(rgb)
    if mx == mn:
        h = 0.0
    elif mx == r:
        h = ((g - b) / (mx - mn)) % 6
    elif mx == g:
        h = (b - r) / (mx - mn) + 2
    else:
        h = (r - g) / (mx - mn) + 4
    return h / 6.0, (0.0 if mx <= 0 else (mx - mn) / mx), mx


def srgb(hexcolour):
    """'#rrggbb' to linear (r, g, b)."""
    v = [int(hexcolour.lstrip('#')[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]
    return tuple(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in v)


def retone(mat, stone):
    """Bring a wall-test Tripo module's material (modkit's MODKIT_Tone node) to another stone colour (linear rgb)."""
    nd = mat.node_tree.nodes.get('MODKIT_Tone') if mat and mat.use_nodes else None
    if nd is None:
        return False
    if 'rr_raw_h' not in mat:                            # the module's own albedo, recovered once from the wall test's setting
        mat['rr_raw_h'] = WT_TARGET[0] - (nd.inputs['Hue'].default_value - 0.5)
        mat['rr_raw_s'] = WT_TARGET[1] / max(1e-4, nd.inputs['Saturation'].default_value)
        mat['rr_raw_v'] = WT_TARGET[2] / max(1e-4, nd.inputs['Value'].default_value)
    th, ts, tv = hsv(stone)
    nd.inputs['Hue'].default_value = 0.5 + (th - mat['rr_raw_h'])
    nd.inputs['Saturation'].default_value = ts / mat['rr_raw_s']
    nd.inputs['Value'].default_value = tv / mat['rr_raw_v']
    return True


def build(col, name, p, q, height, mat, seed=1, res=0.01, z0=-0.6, par=None, ground=None, parent=None, flat=None):
    """A run from p to q (plan points), its face toward the right of p -> q, top at `height`."""
    par = dict(P, **(par or {}))
    d = Vector((q[0] - p[0], q[1] - p[1]))
    length = d.length
    if flat:                                              # flat = dict(stone=..., paint_layer=..., res=0.005): a plain quad + pictures
        me, nimg, mimg = flat_mesh('RR_stone_' + name, length, height, seed, par, res=flat.get('res', 0.005), z0=z0, ground=ground)
        mat = material(flat['stone'], name='RR_stonewall_flat_' + name, paint_layer=flat.get('paint_layer'), images=(nimg, mimg),
                       **{k: flat[k] for k in ('top', 'lip', 'joint', 'tone', 'step') if k in flat})
    else:
        me = mesh('RR_stone_' + name, length, height, seed, par, res=res, z0=z0, ground=ground)
    me.materials.append(mat)
    ob = bpy.data.objects.new('SM_' + name, me)
    col.objects.link(ob)
    ob.parent = parent
    ob.location = (p[0], p[1], 0.0)
    ob.rotation_euler = (0.0, 0.0, math.atan2(d.y, d.x))
    say('%s: %.1f m by %.1f m, %d bands, %d stones (none alike), %s, %d triangles' % (
        name, length, height, me['bands'], me['stones'], ('plain quad + pictures' if flat else '%.0f mm grid' % (res * 1000.0)), len(me.polygons) * 2))
    return ob

"""rm_giraffe_parts.py - the giraffe's small parts made anew for rm_giraffe_clean.py (R1121, 2026-12-26): eyeballs, lids, lashes,
nostrils, the tail's tuft. Each is a plain grid of its own, the two sides mirror images, set where
the Tripo model had them and as large. Nothing here needs Blender: arrays in, arrays out.

A part: dict(kind, co (n, 3), F (m, 3), q (n, 2) - what the painter needs at each corner, ring (the outer loop to sew the skin to, or
None)). Metres, facing -y, up +z, as rm_giraffe_model.py.
"""
import math

import numpy as np


def smooth(x, a, b):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def grid(nu, nv, wrap):
    """Triangles over a grid of nv rows of nu corners (wrap: a row closes on itself), facing u x v."""
    out = []
    for j in range(nv - 1):
        for i in range(nu if wrap else nu - 1):
            a, b = j * nu + i, j * nu + (i + 1) % nu
            c, d = a + nu, b + nu
            out += [(a, b, d), (a, d, c)] if (i + j) % 2 else [(a, b, c), (b, d, c)]
    return np.array(out, np.int32)


def outward(co, F, middle):
    """The triangles turned so the part faces away from its own middle (on the whole)."""
    n = np.cross(co[F[:, 1]] - co[F[:, 0]], co[F[:, 2]] - co[F[:, 0]])
    away = (n * (co[F].mean(1) - middle)).sum()
    return F if away > 0 else F[:, ::-1]


# ------------------------------------------------------------------ eyes

LID_YAW = 43.0                 # the opening's middle, degrees round from straight ahead
LOOK_YAW, LOOK_UP = 36.0, 3.0  # where the pupil looks
HALF_W, UP_H, LOW_H = 0.166, 0.140, 0.142     # the opening, from its middle (metres on the ball's face)
PHI = 36


def eye_frame(side):
    a = math.radians(LID_YAW)
    n = np.array([side * math.sin(a), -math.cos(a), 0.0])
    u = np.array([side * math.cos(a), math.sin(a), 0.0])        # to the back of the head
    return n, u, np.array([0.0, 0.0, 1.0])


def opening(phi, R):
    """The eye's edge as an angle off its middle, all the way round (phi 0 = its back corner, 90 = its top)."""
    x = HALF_W * np.cos(phi)
    y = np.where(np.sin(phi) >= 0, UP_H, LOW_H) * np.sign(np.sin(phi)) * np.abs(np.sin(phi)) ** 0.92
    y = y + 0.014 * np.cos(phi) - 0.006                          # the back corner a little higher than the front one
    rho = np.hypot(x, y)
    return np.arcsin(np.clip(rho / R, 0, 0.985)), np.arctan2(y, x)


def direction(theta, psi, side):
    n, u, v = eye_frame(side)
    return (np.cos(theta)[..., None] * n + (np.sin(theta) * np.cos(psi))[..., None] * u
            + (np.sin(theta) * np.sin(psi))[..., None] * v)


def edge_at(psi, R):
    """The eye's edge in the direction psi (seen from its middle), and how much of the upper lid it is."""
    phi = np.linspace(-math.pi, math.pi, 721)[:-1]
    t0, ps = opening(phi, R)
    o = np.argsort(ps)
    return np.interp(psi, ps[o], t0[o], period=2 * math.pi), np.interp(psi, ps[o], upper(phi)[o], period=2 * math.pi)


def rim_height(up):
    """The rim's crest over the ball."""
    return 0.021 + 0.011 * up


def upper(phi):
    """1 along the upper lid, 0 along the lower, running out at both corners."""
    return smooth(np.sin(phi), -0.12, 0.45)


def eyeball(C, R, side):
    phi = np.arange(PHI) / PHI * 2 * math.pi
    t0, psi = opening(phi, R)
    rows = [0.16, 0.34, 0.52, 0.70, 0.87, 1.06]
    co = [C + R * direction(np.zeros(1), np.zeros(1), side)]
    for k in rows:
        co.append(C + R * direction(t0 * k, psi, side))
    co = np.concatenate(co)
    F = [(0, 1 + (i + 1) % PHI, 1 + i) for i in range(PHI)]
    F = np.concatenate([np.array(F, np.int32), grid(PHI, len(rows), True) + 1])
    return dict(kind="eye", co=co, F=outward(co, F, C), q=np.zeros((len(co), 2)), ring=None, C=C, R=R, side=side)


LID_REACH = 0.058              # from the eye's edge to where the rim runs out in the face, metres


def lid(C, R, side, band):
    """The rim round the eyeball, thick over it, thin under it, running out into the skin (band(way round, how far): the
    bare face's points that far from the eye's edge)."""
    phi = np.arange(PHI) / PHI * 2 * math.pi
    t0, psi = opening(phi, R)
    up = upper(phi)
    #      how far past the edge (metres), how much of the crest's height
    prof = [(-0.012, -0.25), (0.000, 0.42), (0.006, 0.82), (0.015, 1.04), (0.027, 1.03)]
    rows, ks = [], []
    for e, h in prof:
        rows.append(C + (R + h * rim_height(up))[:, None] * direction(t0 + (e * (1 + 0.35 * up) - 0.004 * up) / R, psi, side))
        ks.append(e)
    a = rows[-1]                                                 # then down on to the face, which comes to the rim's height there
    for e, s in ((0.70 * LID_REACH, 0.6), (LID_REACH, 1.0)):
        q = band(psi, e * (1 + 0.25 * up))
        rows.append(q if s == 1.0 else (1 - s) * (a + (q - a) * 0.5) + s * q)
        ks.append(e)
    co = np.concatenate(rows)
    q = np.stack([np.repeat(ks, PHI), np.tile(up, len(rows))], 1)
    F = grid(PHI, len(rows), True)
    return dict(kind="lid", co=co, F=outward(co, F, C), q=q, ring=np.arange(PHI) + PHI * (len(rows) - 1), C=C, R=R, side=side)


LASHES = ((18, 0.080, -10), (36, 0.100, 2), (54, 0.082, 12))      # where on the upper lid (degrees), how long, how far they fan


def lash_frame(C, R, side, stand, deg, long_, turn):
    phi = np.radians([deg - 7.0, deg, deg + 7.0])
    t0, psi = opening(phi, R)
    up = upper(phi)
    base = C + (R + 0.96 * rim_height(up))[:, None] * direction(t0 + 0.014 / R, psi, side)
    nrm = (base[1] - C) / np.linalg.norm(base[1] - C)
    along = base[2] - base[0]
    along /= np.linalg.norm(along)
    go = direction(t0 + 0.2, psi, side)[1] - direction(t0, psi, side)[1]
    go -= nrm * (go @ nrm)
    go = go / np.linalg.norm(go) + stand * nrm
    go /= np.linalg.norm(go)
    lift = np.array([0, 0, 0.8]) + 0.7 * nrm
    mid = lambda s: base[1] - nrm * 0.012 + go * long_ * s + lift * long_ * 0.42 * s * s + along * long_ * math.radians(turn) * s
    return base, nrm, go, lift, mid


def lash_line(C, R, side, stand):
    """Points along the three lashes' middles, past their roots."""
    return np.array([lash_frame(C, R, side, stand, *k)[4](s) for k in LASHES for s in (0.7, 1.0)])


def lashes(C, R, side, stand):
    """Three short ones at the upper lid's back corner, each one curved, tapering blade; stand = how steeply off the face."""
    out = []
    for deg, long_, turn in LASHES:
        base, nrm, go, lift, mid = lash_frame(C, R, side, stand, deg, long_, turn)
        rows, n = [], 6
        S = np.linspace(0, 1, 6)
        for s in S[:-1]:
            c = mid(s)
            w, h = 0.0230 * (1 - s) ** 0.8 + 0.0012, 0.0110 * (1 - s) ** 0.8 + 0.001
            t = go + lift * 0.84 * s
            t /= np.linalg.norm(t)
            sidew = np.cross(t, nrm)
            sidew /= np.linalg.norm(sidew)
            th = np.cross(sidew, t)
            A = np.arange(n) / n * 2 * math.pi
            rows.append(c + np.cos(A)[:, None] * sidew * w + np.sin(A)[:, None] * th * h)
        tip = mid(1.0)
        co = np.concatenate(rows + [tip[None]])
        F = grid(n, len(rows), True)
        last = (len(rows) - 1) * n
        F = np.concatenate([F, np.array([(last + i, last + (i + 1) % n, len(co) - 1) for i in range(n)], np.int32)])
        out.append(dict(kind="lash", co=co, F=outward(co, F, base[1] + go * long_ * 0.4), q=np.zeros((len(co), 2)), ring=None))
    return out


def paint_eye(p, C, R, side):
    """The eyeball's colour (sRGB) and wetness at points on it: the same picture on both eyes, mirrored."""
    n, u, v = eye_frame(side)
    d = p - C
    d = d / np.maximum(np.linalg.norm(d, axis=1, keepdims=True), 1e-9)
    a, e = math.radians(LOOK_YAW), math.radians(LOOK_UP)
    g = np.array([side * math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)])
    gu = np.array([side * math.cos(a), math.sin(a), 0.0])
    gv = np.cross(g, gu) * (1 if np.cross(g, gu)[2] > 0 else -1)
    X, Y = R * (d @ gu), R * (d @ gv)
    ang = np.arccos(np.clip(d @ g, -1, 1)) * R                   # metres over the ball from the pupil's middle
    px = 0.0022
    S = lambda x, at: np.clip((x - at) / (2 * px) + 0.5, 0, 1)   # 0 before the edge, 1 past it
    c = lambda *k: np.array(k, float) / 255.0
    col = np.empty((len(p), 3))
    white = c(250, 243, 232)
    shade = np.clip((ang - 0.165) / 0.07, 0, 1)[:, None]
    col[:] = white * (1 - 0.16 * shade * np.array([0.7, 1.0, 1.25]))
    low = np.clip(0.5 - Y / 0.22, 0, 1)[:, None]                 # lighter below, as if the light came through it
    iris = c(104, 52, 20) * (1 - low) + c(196, 118, 46) * low
    ray = 0.045 * np.sin(np.arctan2(Y, X) * 26) * np.clip((ang - 0.098) / 0.03, 0, 1)
    iris = iris * (1 + ray[:, None])
    rim = np.clip((ang - 0.133) / 0.022, 0, 1)[:, None]
    iris = iris * (1 - rim) + c(58, 28, 14) * rim
    k = S(ang, 0.157)[:, None]
    col = iris * (1 - k) + col * k
    k = (1 - S(ang, 0.098))[:, None]
    col = col * (1 - k) + c(24, 16, 14) * k
    hi = 1 - S(np.hypot(X - 0.044, Y - 0.060), 0.032)
    lo = 1 - S(np.hypot(X + 0.050, Y + 0.058), 0.012)
    k = np.maximum(hi, 0.85 * lo)[:, None]
    col = col * (1 - k) + c(255, 253, 248) * k
    return np.clip(col, 0, 1)


LID_DARK = np.array([50, 28, 20]) / 255.0


def paint_lid(q):
    """How much of the dark line a point of the lid carries: (n,), q = metres past the eye's edge, how much of the upper lid."""
    w = 0.005 + 0.021 * q[:, 1]
    return np.clip((w - q[:, 0]) / 0.007 + 0.5, 0, 1)


# ------------------------------------------------------------------ nostrils

NPHI = 20
NOSTRIL_DARK, NOSTRIL_DEEP = np.array([74, 38, 24]) / 255.0, np.array([38, 20, 14]) / 255.0


def nostril(at, side, onto, normal):
    """An almond of a hole, its rim a little raised: at = its middle on the bare muzzle, normal = the skin's there."""
    n = normal / np.linalg.norm(normal)
    back = np.array([side * 0.55, 0.75, 0.0])
    long_ = back * 0.74 + np.array([0, 0, 1.0]) * 0.67          # leaning back and up
    long_ -= n * (long_ @ n)
    long_ /= np.linalg.norm(long_)
    wide = np.cross(n, long_)
    phi = np.arange(NPHI) / NPHI * 2 * math.pi
    x = 0.068 * np.cos(phi)
    y = 0.034 * np.sign(np.sin(phi)) * np.abs(np.sin(phi)) ** 1.15 * (1 + 0.22 * np.cos(phi))
    rows, ks = [], []
    skin = lambda k, o: onto(at + (x * k + 0.0 * o)[:, None] * long_ + (y * (k ** 1.25))[:, None] * wide)
    for k, h in ((2.25, 0.0), (1.80, 0.003), (1.45, 0.009), (1.20, 0.012), (1.06, 0.008), (0.96, -0.006), (0.84, -0.026), (0.62, -0.045), (0.32, -0.054)):
        rows.append(skin(k, 0) + n * h)
        ks.append(k)
    mid = (skin(0.01, 0) + n * -0.056).mean(0)
    co = np.concatenate(rows + [mid[None]])
    q = np.stack([np.concatenate([np.repeat(ks, NPHI), [0.0]]), np.concatenate([np.tile(phi, len(rows)), [0.0]])], 1)
    F = grid(NPHI, len(rows), True)
    last = (len(rows) - 1) * NPHI
    F = np.concatenate([F, np.array([(last + i, last + (i + 1) % NPHI, len(co) - 1) for i in range(NPHI)], np.int32)])
    fn = np.cross(co[F[:, 1]] - co[F[:, 0]], co[F[:, 2]] - co[F[:, 0]])
    if (fn[:NPHI] @ n).sum() < 0:
        F = F[:, ::-1]
    return dict(kind="nostril", co=co, F=F, q=q, ring=np.arange(NPHI))


def paint_nostril(q):
    """(how dark, its colour): dark from the rim's inner edge down."""
    k = np.clip((1.02 - q[:, 0]) / 0.13 + 0.5, 0, 1)
    d = np.clip((1.0 - q[:, 0]) / 0.7, 0, 1)[:, None]
    return k, NOSTRIL_DARK * (1 - d) + NOSTRIL_DEEP * d


# ------------------------------------------------------------------ the tail's tuft

TZ = np.array([0.93, 1.05, 1.20, 1.35, 1.50, 1.65, 1.80, 1.95, 2.10, 2.25, 2.40, 2.55, 2.70, 2.85, 3.00, 3.10])
TR = np.array([0.00, 0.085, 0.165, 0.225, 0.275, 0.325, 0.385, 0.440, 0.472, 0.472, 0.443, 0.385, 0.312, 0.224, 0.104, 0.050])
TY = np.array([2.07, 1.985, 1.925, 1.900, 1.895, 1.900, 1.900, 1.905, 1.915, 1.930, 1.945, 1.955, 1.970, 1.985, 1.985, 1.980])


def tuft_at(z, a, off):
    r = np.interp(z, TZ, TR) + off
    return np.stack([r * np.sin(a), np.interp(z, TZ, TY) - 0.94 * r * np.cos(a), z], -1)


def tail_tuft():
    """A core and seven leaves laid round it, tips down, as the tail had: its height, width and lean are the Tripo tuft's."""
    out = []
    n = 12
    z = np.linspace(2.80, 0.93, 11)
    a = np.arange(n) / n * 2 * math.pi
    rows = [tuft_at(np.full(n, zz), a, -0.050 * smooth(zz, 1.0, 1.6)) for zz in z[:-1]]
    co = np.concatenate(rows + [np.array([[0.0, 2.07, 0.93]])])
    F = grid(n, len(rows), True)
    last = (len(rows) - 1) * n
    F = np.concatenate([F, np.array([(last + i, last + (i + 1) % n, len(co) - 1) for i in range(n)], np.int32)])
    out.append(dict(kind="tail", co=co, F=outward(co, F, np.array([0, 1.92, 2.0])), q=np.zeros((len(co), 2)), ring=None))
    # leaves: azimuth (0 = towards the body), the tip's height, half width (degrees), how far off the core
    for k, (az, tip, half, off) in enumerate(((0, 1.36, 36, 0.012), (52, 1.62, 34, -0.004), (103, 1.44, 35, 0.012), (155, 1.66, 34, -0.004),
                                              (206, 1.40, 35, 0.012), (257, 1.64, 34, -0.004), (308, 1.50, 34, 0.012))):
        nc, nt = 5, 14
        c = np.linspace(-1, 1, nc)
        t = np.linspace(0, 1, nt)
        outer, inner = [], []
        for ti in t:
            zz = 3.06 + (tip - 3.06) * ti
            leaf = 1.0 if ti < 0.45 else math.sqrt(max(0.0, 1 - ((ti - 0.45) / 0.55) ** 2.1))
            d = np.radians(half) * leaf * (0.94 + 0.06 * math.cos(ti * 6))
            aa = np.radians(az) + d * c
            zc = zz + 0.10 * (c ** 2) * smooth(ti, 0.2, 0.8) * leaf
            rise = 0.026 * (1 - c ** 2) - 0.004 * np.exp(-(c / 0.16) ** 2)            # a soft leaf with a faint middle line
            edge = -0.034 * (1 - (1 - np.abs(c)) ** 0.5)
            fly = 0.022 * smooth(ti, 0.6, 1.0)
            outer.append(tuft_at(zc, aa, off + (rise + edge) * (0.35 + 0.65 * leaf) * smooth(ti, -0.25, 0.15) + fly))
            inner.append(tuft_at(zc, aa, off + edge * (0.35 + 0.65 * leaf) + fly - 0.030 * (1 - c ** 2) * leaf))
        co = np.concatenate(outer + inner)
        F1 = grid(nc, nt, False)
        F = outward(co, np.concatenate([F1, F1[:, ::-1] + nc * nt]), tuft_at(np.array([(3.06 + tip) / 2]), np.array([np.radians(az)]), off - 0.012)[0])
        half_ = len(F1)                                          # its two faces keep a corner each at the rim: a clean edge
        for c_, f_ in ((co[:nc * nt], F[:half_]), (co[nc * nt:], F[half_:] - nc * nt)):
            q_ = np.stack([np.tile(np.interp(np.abs(c), (0, 0.5, 1), (0.40, 0.0, 0.95)), nt), np.zeros(nc * nt)], 1)       # darker in the furrows
            c_, f_, q_ = weld(c_, f_, q_, 1e-5)
            out.append(dict(kind="tail", co=c_, F=f_, q=q_, ring=None))
    return out


def weld(co, F, q, eps):
    key = np.round(co / eps).astype(np.int64)
    _, first, back = np.unique(key, axis=0, return_index=True, return_inverse=True)
    F = back.reshape(-1)[F]
    good = (F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 0] != F[:, 2])
    return co[first], F[good].astype(np.int32), q[first]

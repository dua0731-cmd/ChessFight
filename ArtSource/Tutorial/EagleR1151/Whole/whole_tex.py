"""The second royal eagle's texture (R1151): the solids' own surface laid on the light mesh. Every point of the sheet knows which
place of the solid it shows (forms.py), so the carved steps go into the normal map as they are, the wood runs along each leaf,
and the shade is the solid's own. The few pieces that are apart keep the first eagle's paint (../eagle_tex.py).
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import numpy as np
from numba import njit, prange
import eagle_tex as T
import forms as F
import whole_gen as W

FAST = dict(cache=True, fastmath=True)


# ---------------------------------------------------------------- the sheet's points

@njit(**FAST)
def raster(uv, size):
    """Which triangle each point of the sheet lies on (-1: none) and where in it."""
    tid = np.full((size, size), -1, np.int32)
    bar = np.zeros((size, size, 2), np.float32)
    for t in range(uv.shape[0]):
        x0, y0, x1, y1, x2, y2 = uv[t, 0, 0] * size, (1 - uv[t, 0, 1]) * size, uv[t, 1, 0] * size, (1 - uv[t, 1, 1]) * size, uv[t, 2, 0] * size, (1 - uv[t, 2, 1]) * size
        det = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0)
        if abs(det) < 1e-9:
            continue
        for y in range(max(0, int(min(y0, y1, y2) - 1.5)), min(size, int(max(y0, y1, y2) + 1.5) + 1)):
            for x in range(max(0, int(min(x0, x1, x2) - 1.5)), min(size, int(max(x0, x1, x2) + 1.5) + 1)):
                px, py = x + .5 - x0, y + .5 - y0
                a = (px * (y2 - y0) - (x2 - x0) * py) / det
                b = ((x1 - x0) * py - px * (y1 - y0)) / det
                e = min(a, b, 1 - a - b)
                if e < -1e-6:
                    # (a point just past the edge belongs to it too, where nothing else is)
                    if tid[y, x] >= 0 or e * abs(det) ** .5 < -1.0:
                        continue
                tid[y, x] = t
                bar[y, x, 0], bar[y, x, 1] = a, b
    return tid, bar


# ---------------------------------------------------------------- wood

@njit(inline="always", **FAST)
def hashed(i, j, s):
    h = (i * 374761393 + j * 668265263 + s * 2147483647 + 1013904223) & 0xffffffff
    h = ((h ^ (h >> 13)) * 1274126177) & 0xffffffff
    return ((h ^ (h >> 16)) & 0xffff) / 65535.0


@njit(inline="always", **FAST)
def noise(x, y, s):
    i, j = int(np.floor(x)), int(np.floor(y))
    a, b = x - i, y - j
    a, b = a * a * (3 - 2 * a), b * b * (3 - 2 * b)
    p = hashed(i, j, s) * (1 - a) + hashed(i + 1, j, s) * a
    q = hashed(i, j + 1, s) * (1 - a) + hashed(i + 1, j + 1, s) * a
    return p * (1 - b) + q * b


@njit(inline="always", **FAST)
def streaks(u, v, s):
    """Grain: u across it, v along it, metres. 0..1 about .5; and its fine part."""
    w = u + .006 * noise(u * 9, v * 4, s + 11)
    n = .50 * noise(w * 62, v * 4.5, s) + .32 * noise(w * 140, v * 11, s + 1) + .18 * noise(w * 300, v * 26, s + 2)
    return n, noise(w * 260, v * 14, s + 6)


@njit(inline="always", **FAST)
def cut(u, v, at, long, half, quill, s):
    """The thin line carved for a quill."""
    if quill <= 0.:
        return 0.
    bend = .035 * half * np.sin(at * 2.4 + hashed(s, 3, 7) * 6)
    run = F.ease(.10, .22, at) * (1 - F.ease(quill - .14, quill, at))
    d = (u - bend) / .0042
    return np.exp(-d * d) * run


@njit(inline="always", **FAST)
def relief(u, v, at, long, half, quill, s, deep):
    n, fine = streaks(u, v, s)
    return (n * .0007 + fine * .0004) * deep - cut(u, v, at, long, half, quill, s) * .0034


@njit(parallel=True, **FAST)
def wood(p, m, top, at, ac, leaves, quills, frame, own, deep):
    """Grain, quill and the normal with both carved in, for points p with the normals m. A leaf's own frame, or - on the bare
    skin - the one given for each point (`frame`: across, along; `own`: the place on them)."""
    k = p.shape[0]
    out = np.empty((k, 4))
    nn = np.empty((k, 3))
    e = .0009
    for i in prange(k):
        if top[i] >= 0:
            q = leaves[top[i]]
            dx, dy, dz = p[i, 0] - q[F.RX], p[i, 1] - q[F.RY], p[i, 2] - q[F.RZ]
            u, v = dx * q[F.SX] + dy * q[F.SY] + dz * q[F.SZ], dx * q[F.AX] + dy * q[F.AY] + dz * q[F.AZ]
            sx, sy, sz, ax, ay, az = q[F.SX], q[F.SY], q[F.SZ], q[F.AX], q[F.AY], q[F.AZ]
            lg, hf, ql, sd = q[F.LONG], q[F.HALF], quills[top[i]], int(q[F.SEED]) * 17 + 5
        else:
            u, v = own[i, 0], own[i, 1]
            sx, sy, sz, ax, ay, az = frame[i, 0], frame[i, 1], frame[i, 2], frame[i, 3], frame[i, 4], frame[i, 5]
            lg, hf, ql, sd = 1., 1., 0., 3
        h0 = relief(u, v, v / lg, lg, hf, ql, sd, deep)
        hu = (relief(u + e, v, v / lg, lg, hf, ql, sd, deep) - h0) / e
        hv = (relief(u, v + e, (v + e) / lg, lg, hf, ql, sd, deep) - h0) / e
        x, y, z = m[i, 0] - hu * sx - hv * ax, m[i, 1] - hu * sy - hv * ay, m[i, 2] - hu * sz - hv * az
        r = 1. / max(np.sqrt(x * x + y * y + z * z), 1e-9)
        nn[i, 0], nn[i, 1], nn[i, 2] = x * r, y * r, z * r
        n, fine = streaks(u, v, sd)
        out[i, 0], out[i, 1] = n, fine
        out[i, 2] = cut(u, v, v / lg, lg, hf, ql, sd)
        out[i, 3] = .6 + .4 * noise(u * 30, v * 14, sd + 9)
    return out, nn


PALETTE = {1: T.CREAM, 2: T.CREAM, 3: T.CHEST, 4: T.BACK, 5: T.CREAM, 6: T.BROWN}


def tint(c, k):
    """Darker the warm way: the blue goes first."""
    return c * np.stack([k ** .72, k, k ** 1.18], -1)


def paint(which, p, m, leaves):
    """The colour, metal, smoothness and normal of points on a solid."""
    n = len(p)
    lk = F.look(which, p, leaves)
    top, at, ac = lk[:, 1].astype(np.int64), lk[:, 2], lk[:, 3]
    metal, smooth_ = np.zeros(n), np.full(n, .5)
    if which == W.FOOT_:
        g = T.GOLD
        a = T.smooth(.35, .75, np.array(cloud(p * 9., 5)))[:, None]
        c = g["base"] * (1 - .45 * a) + g["light"] * .45 * a
        b = T.smooth(.55, .25, np.array(cloud(p * 17., 8)))[:, None] * .28
        c = c * (1 - b) + g["dark"] * b
        metal[:] = .92
        smooth_[:] = .68
        return c, metal, smooth_, m
    # the bare skin's own way of the grain
    x = np.abs(p[:, 0])
    if which == W.HEAD:
        along = np.stack([np.zeros(n), np.full(n, .35), np.full(n, -1.)], -1)
        own = np.stack([np.arctan2(p[:, 0], -(p[:, 1] + .62)) * .40, p[:, 2] - .35 * p[:, 1]], -1)
        skin = np.full(n, 1)
    elif which == W.TRUNK:
        leg = T.smooth(-.10, -.34, p[:, 2]) * T.smooth(.10, .22, x)
        along = np.stack([np.zeros(n), 1 - leg, -leg], -1)
        own = np.stack([np.arctan2(p[:, 0], -p[:, 2]) * .45, p[:, 1] * (1 - leg) - p[:, 2] * leg], -1)
        skin = np.where(p[:, 2] > .12, 4, 3)
    elif which == W.TAIL:
        along = np.tile([0., 1., 0.], (n, 1))
        own = p[:, :2]
        skin = np.full(n, 5)
    else:
        along = np.tile([1., 0., 0.], (n, 1))
        own = np.stack([p[:, 1] + p[:, 2], p[:, 0]], -1)
        skin = np.full(n, 6)
    along = along - m * np.sum(along * m, -1, keepdims=True)
    along /= np.maximum(np.linalg.norm(along, axis=-1, keepdims=True), 1e-6)
    frame = np.concatenate([np.cross(along, m), along], -1)
    seeds = leaves[:, F.SEED].astype(int)
    quills = np.where((seeds >= 90) & (seeds < 94), .88, np.where((seeds >= 100) & (seeds < 108), .90, np.where((seeds >= 110) & (seeds < 150), .74, 0.)))
    w, nn = wood(p, m, top, at, ac, leaves, quills, frame, own, .7 if which in (W.HEAD, W.TAIL) else 1.0)
    skin = np.where(top >= 0, leaves[np.maximum(top, 0), F.SKIN].astype(int), skin)
    t = np.clip(.5 + (w[:, 0] - .5) * 1.5 + (w[:, 1] - .5) * .45, 0, 1)
    c = np.zeros((n, 3))
    leafy = (top >= 0) & (at > 0)
    rim = np.clip(T.smooth(.82, .97, np.abs(ac)) * T.smooth(.12, .4, at) + T.smooth(.90, .985, at), 0, 1) * np.where(leafy, .62 * w[:, 3], 0)
    for s in np.unique(skin):
        k, i = PALETTE[s], skin == s
        ti = t[i][:, None]
        a = k["dark"] + (k["base"] - k["dark"]) * T.smooth(.05, .5, ti)
        a = a + (k["light"] - a) * T.smooth(.5, .95, ti)
        a = a + (k["line"] - a) * (w[i, 2] * .62)[:, None]
        a = a + (k["rim"] - a) * rim[i][:, None]
        c[i] = a
    # its root in the shade of the row above
    c = tint(c, 1 - np.where(leafy, .22 * (1 - T.smooth(0., .36, at)), 0.))
    if which == W.HEAD:
        q = np.stack([x, p[:, 1], p[:, 2]], -1)
        d = np.linalg.norm(q - (np.array([F.EX, F.EY, F.EZ]) + np.array([F.GX, F.GY, F.GZ]) * .06), axis=-1)
        a = ((1 - T.smooth(.118, .190, d)) * .62)[:, None]
        c = c + (T.rgb(150, 96, 52) - c) * a
        b = np.linalg.norm((q - np.array([.0, -1.02, .575])) / np.array([.215, .17, .160]), axis=-1)
        a = ((1 - T.smooth(.95, 1.32, b)) * .46)[:, None]
        c = c + (T.rgb(176, 122, 72) - c) * a
    smooth_ = .50 + .06 * w[:, 0]
    return c, metal, smooth_, nn


@njit(parallel=True, **FAST)
def cloud(p, s):
    out = np.empty(p.shape[0])
    for i in prange(p.shape[0]):
        out[i] = .5 * noise(p[i, 0] + p[i, 2] * .7, p[i, 1] - p[i, 2] * .6, s) + .5 * noise(p[i, 0] - p[i, 1] * .8 + 9., p[i, 2] * 1.2, s + 1)
    return out


# ---------------------------------------------------------------- the pieces that are apart

def beak(w, h, seed, jaw=False):
    """u: 0 its ridge (the lower one's keel), .40 the cutting edge, .44 - .56 the inside, and back up the other side."""
    k = T.gold(w, h, seed, metal=0.0, wrap=True, pal=dict(dark=T.rgb(206, 118, 8), base=T.rgb(247, 172, 26), light=T.rgb(255, 202, 66), rim=T.rgb(255, 214, 96)))
    n, _ = T.grain(h, w, seed + 7, along=2.5, across=26, wrap=True)
    k.s = np.full_like(k.s, .68)
    k.c *= (1 - .10 * (n - .5)[..., None] * 2)
    k.c = T.mix(k.c, np.broadcast_to(T.rgb(196, 106, 6), k.c.shape), T.smooth(.66, 1.0, k.v) * .55)
    und = np.abs(k.u - .5)
    k.c = T.mix(k.c, np.broadcast_to(T.rgb(118, 26, 20), k.c.shape), 1 - T.smooth(.070, .088, und))
    edge = T.mix(k.c, np.broadcast_to(T.rgb(255, 222, 120), k.c.shape), np.exp(-((und - .118) / .016) ** 2) * .5)
    k.c = edge * (1 - .30 * (1 - T.smooth(0, .13, k.v)))[..., None]
    k.z += n * .0006
    return k


def small():
    """The skins of the pieces that are apart, by island."""
    o = {f"long{i}": T.feather(136, 560, T.BROWN, 10 + i * 7, root=.30, quill=.88) for i in range(3)}
    o["eye"] = T.eye(224, 224)
    # (a little lighter than the hollow they close: as pale as the head they looked like planks laid over the eyes)
    o["lid"] = T.plain(128, 96, dict(dark=T.rgb(190, 142, 95), base=T.rgb(204, 157, 109), light=T.rgb(216, 172, 124), rim=T.rgb(196, 148, 100)), 324, wrap=False)
    o["beak"], o["jaw"] = beak(300, 280, 331), beak(200, 150, 338, jaw=True)
    o["lip"] = T.lip(64, 64)
    o["mouth"] = T.flat(48, 48, T.rgb(196, 66, 58), .55)
    o["dark"] = T.flat(24, 24, T.rgb(96, 46, 4), .3)
    o["gold"] = T.gold(64, 96, 345)
    o["collar"] = T.gold(48, 560, 352, wrap=False)
    o["medal"] = T.medal(224, 224)
    return o


def sample(a, u, v):
    """A skin's picture at (u, v), v = 0 at its bottom row."""
    h, w = a.shape[:2]
    x, y = np.clip(u * w - .5, 0, w - 1.001), np.clip((1 - v) * h - .5, 0, h - 1.001)
    i, j = x.astype(int), y.astype(int)
    s, t = x - i, y - j
    if a.ndim == 3:
        s, t = s[:, None], t[:, None]
    j1, i1 = np.minimum(j + 1, h - 1), np.minimum(i + 1, w - 1)
    return (a[j, i] * (1 - s) + a[j, i1] * s) * (1 - t) + (a[j1, i] * (1 - s) + a[j1, i1] * s) * t

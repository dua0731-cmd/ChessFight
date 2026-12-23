"""The second royal eagle (R1151, dy 12-24: "얼굴이나 나머지 부위는 그냥 통째로 된 모델링이고 리깅으로 자연스럽게 움직이게"): its
forms as distance fields. Head and ruff, trunk and thighs, a foot, the tail and the wing to the wrist are one solid each, their
feathers only large shallow steps carved in it. Made here from numbers, compiled with numba: whole_gen.py says where things are.

A leaf is one carved feather: a frame (root, across, along, out), a length and half a width, an outline, how far it stands out.
Laid on a skin (LAID) it follows that skin; free (FREE) it is a plank of its own. A solid is its skin and its leaves in one.
Model space is Blender's: forward -Y, up +Z, the bird's left +X, metres. Solids are made for the left half (x >= 0) and mirrored.
"""
import numpy as np
from numba import njit, prange

FAST = dict(cache=True, fastmath=True)


# ---------------------------------------------------------------- numbers

@njit(inline="always", **FAST)
def clamp(x, a, b):
    return a if x < a else b if x > b else x


@njit(inline="always", **FAST)
def ease(a, b, x):
    t = clamp((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


@njit(inline="always", **FAST)
def smin(a, b, k):
    h = max(k - abs(a - b), 0.0) / k
    return min(a, b) - h * h * k * .25


@njit(inline="always", **FAST)
def smax(a, b, k):
    h = max(k - abs(a - b), 0.0) / k
    return max(a, b) + h * h * k * .25


@njit(inline="always", **FAST)
def egg(x, y, z, cx, cy, cz, rx, ry, rz):
    a, b, c = (x - cx) / rx, (y - cy) / ry, (z - cz) / rz
    k0 = np.sqrt(a * a + b * b + c * c)
    a, b, c = a / rx, b / ry, c / rz
    return k0 * (k0 - 1.0) / max(np.sqrt(a * a + b * b + c * c), 1e-9)


@njit(inline="always", **FAST)
def cone(x, y, z, ax, ay, az, bx, by, bz, ra, rb):
    dx, dy, dz = bx - ax, by - ay, bz - az
    px, py, pz = x - ax, y - ay, z - az
    t = clamp((px * dx + py * dy + pz * dz) / (dx * dx + dy * dy + dz * dz), 0.0, 1.0)
    px, py, pz = px - dx * t, py - dy * t, pz - dz * t
    return np.sqrt(px * px + py * py + pz * pz) - (ra + (rb - ra) * t)


# ---------------------------------------------------------------- the bare skins

@njit(**FAST)
def trunk(x, y, z):
    """The body without its thighs."""
    return smin(egg(x, y, z, 0., -.16, .0, .465, .63, .50), egg(x, y, z, 0., .27, .15, .36, .60, .35), .25)


@njit(**FAST)
def thigh(x, y, z):
    return smin(cone(x, y, z, .31, .13, -.08, .342, .195, -.40, .235, .138), cone(x, y, z, .342, .195, -.40, .35, .208, -.54, .138, .094), .05)


@njit(**FAST)
def body(x, y, z):
    x = abs(x)
    return smin(trunk(x, y, z), thigh(x, y, z), .10)


@njit(**FAST)
def skull(x, y, z):
    """Head, neck and the ruff's flare; no brow."""
    x = abs(x)
    d = smin(egg(x, y, z, 0., -.665, .625, .395, .42, .365), egg(x, y, z, 0., -.86, .585, .30, .255, .275), .14)
    d = smin(d, egg(x, y, z, 0., -.60, .24, .372, .345, .44), .20)
    return smin(d, egg(x, y, z, 0., -.575, .02, .435, .395, .26), .16)


@njit(**FAST)
def brow(x, y, z):
    """The carved ledge from the beak's root out over the eye and back, sinking into the temple."""
    x = abs(x)
    d = cone(x, y, z, .050, -1.090, .708, .160, -1.052, .752, .046, .057)
    d = smin(d, cone(x, y, z, .160, -1.052, .752, .272, -.935, .786, .057, .053), .04)
    return smin(d, cone(x, y, z, .272, -.935, .786, .338, -.780, .776, .053, .026), .05)


# The eye: its middle, the way it looks, how big. The hollow it sits in is a ball further out.
EX, EY, EZ, GX, GY, GZ, ER = .168, -.985, .628, .43912, -.89821, .01996, .112


@njit(**FAST)
def face(x, y, z):
    x = abs(x)
    d = skull(x, y, z)
    hx, hy, hz = x - (EX + GX * .165), y - (EY + GY * .165), z - (EZ + GZ * .165)
    d = smax(d, .128 - np.sqrt(hx * hx + hy * hy + hz * hz), .030)
    return smin(d, brow(x, y, z), .040)


@njit(**FAST)
def everything(x, y, z):
    """What the ruff lies on: the head and the trunk melted together."""
    return smin(face(x, y, z), body(x, y, z), .14)


@njit(**FAST)
def arm(x, y, z):
    """The wing's arm: round in front, drawn out flat behind. Made in the wing's own plane (z .25-.27)."""
    ax, ay, az, bx, by, bz, cx, cy, cz, dx, dy, dz = .27, -.33, .25, .87, -.17, .272, 1.40, -.47, .27, 1.86, -.435, .26
    s = .78                                        # (flatter than round)
    zz = (z - .262) / s + .262
    d = cone(x, y, zz, ax, ay, az, bx, by, bz, .165, .128)
    d = smin(d, cone(x, y, zz, bx, by, bz, cx, cy, cz, .128, .098), .06)
    d = smin(d, cone(x, y, zz, cx, cy, cz, dx, dy, dz, .098, .056), .05)
    return d * .88


@njit(**FAST)
def nothing(x, y, z):
    return 9.0


# ---------------------------------------------------------------- a carved feather

# How a leaf's numbers lie in its row.
RX, RY, RZ, SX, SY, SZ, AX, AY, AZ, NX, NY, NZ, LONG, HALF, LIFT0, LIFT1, DOME, THICK, W0, T1, T2, POW, ROOT, SOFT, CAMBER, TWIN, FREE, KIND, SKIN, SEED, TILT, BOW = range(32)
N = 32
KINDS = {                                          # (width at its root, where it is widest, where its end begins, two powers of it)
    "flight": (.60, .55, .76, 2.3, .50), "covert": (.72, .50, .56, 2.0, .52), "scallop": (.84, .40, .36, 1.75, .74), "lock": (.80, .42, .34, 1.50, .86),
    "sweep": (.55, .40, .42, 1.6, .85)}


@njit(inline="always", **FAST)
def wide(t, q):
    """Half its width at t (0 root .. 1 tip), of its greatest."""
    if t >= 1.0:
        return 0.0
    w = q[W0] + (1.0 - q[W0]) * ease(0.0, q[T1], t)
    if t > q[T2]:
        w *= max(0.0, 1.0 - ((t - q[T2]) / (1.0 - q[T2])) ** q[POW]) ** q[ROOT]
    return w


@njit(**FAST)
def leaf(x, y, z, b, q):
    """How far from a leaf, b the skin's own distance there; also how far along it (0..1) and across it (-1..1) that is."""
    px, py, pz = x - q[RX], y - q[RY], z - q[RZ]
    u = px * q[SX] + py * q[SY] + pz * q[SZ]
    v = px * q[AX] + py * q[AY] + pz * q[AZ]
    w = px * q[NX] + py * q[NY] + pz * q[NZ]
    L = q[LONG]
    t = v / L
    tt = clamp(t, 0.0, 1.0)
    u -= q[BOW] * tt * tt
    hw = q[HALF] * wide(tt, q)
    if t > 1.0:
        g = np.sqrt(u * u + (v - L) ** 2)
        au = 0.0
    else:
        e = .004
        slope = (q[HALF] * wide(tt + e, q) - hw) / (e * L)
        slope = clamp(slope, -5.0, 5.0)
        g = (abs(u) - hw) / np.sqrt(1.0 + slope * slope)
        au = u / max(hw, 1e-3)
    ac = clamp(au, -1.0, 1.0)
    dome = q[DOME] * (1.0 - ac * ac)
    if q[FREE] > .5:
        # a plank: its middle dips toward the tip, one long edge higher than the other (the next one lies on it)
        # and its root comes up out of what it grows from: no cut end shows
        up = ease(-.06, .34, t)
        mid = -q[CAMBER] * tt * tt + q[TILT] * ac * hw - (1.0 - up) * q[THICK] * 1.1
        half = q[THICK] * .5 * (1.0 - .35 * tt * tt) * (.45 + .55 * up)
        d = smax(max(w - mid - half - dome, mid - half - w), g, q[SOFT])
        return max(d, -v - .05), tt, ac
    # laid on the skin: its root under it, its tip standing out
    h = q[LIFT0] + (q[LIFT1] - q[LIFT0]) * (tt if t > 0.0 else 3.0 * t) + dome * tt + q[TILT] * ac * tt
    d = smax(b - h, g, q[SOFT])
    d = max(d, -b - q[THICK])
    return max(d, -.30 - w), tt, ac


@njit(**FAST)
def carved(x, y, z, skin, b, leaves, melt):
    """The skin and all its leaves, laid on `b`, in one solid; which leaf is on top there (-1: the skin), and the place on it."""
    d, top, at, ac, least = skin, -1, 0.0, 0.0, skin
    for i in range(leaves.shape[0]):
        q = leaves[i]
        e, t, a = leaf(x, y, z, b, q)
        if q[TWIN] > .5:
            e2, t2, a2 = leaf(-x, y, z, b, q)
            if e2 < e:
                e, t, a = e2, t2, -a2
        if e < least:
            least, top, at, ac = e, i, t, a
        d = smin(d, e, melt)
    return d, top, at, ac


# ---------------------------------------------------------------- the solids

@njit(**FAST)
def solid(which, x, y, z, leaves):
    """The solid `which` at a point: (distance, the leaf on top, along it, across it)."""
    if which == 0:                                 # head and ruff (whose feathers lie on neck and chest alike)
        x = abs(x)
        return carved(x, y, z, face(x, y, z), everything(x, y, z), leaves, .006)
    if which == 1:                                 # trunk and thighs
        x = abs(x)
        b = body(x, y, z)
        return carved(x, y, z, b, b, leaves, .006)
    if which == 2:                                 # tail
        x = abs(x)
        return carved(x, y, z, 9.0, 9.0, leaves, .008)
    if which == 3:                                 # the left wing to the wrist
        b = arm(x, y, z)
        return carved(x, y, z, b, b, leaves, .010)
    return foot(x, y, z), -1, 0.0, 0.0


@njit(**FAST)
def foot(x, y, z):
    """The left foot in one: shin, instep, four plain toes that end in a claw."""
    fx, fy, fz = .35, .20, -.79
    d = cone(x, y, z, .349, .209, -.46, .350, .210, -.70, .074, .070)
    d = smin(d, egg(x, y, z, fx, fy - .012, fz + .022, .118, .128, .084), .07)
    for k in range(4):
        yaw = (36., 0., -36., 180.)[k] * np.pi / 180.
        ln = (.98, 1.08, .98, .80)[k]
        # (turned about up from straight ahead, -Y)
        dx, dy = np.sin(yaw), -np.cos(yaw)
        on, side, h = (x - fx) * dx + (y - fy) * dy, (x - fx) * -dy + (y - fy) * dx, z - fz
        # one long drop, a little arched; the claw goes on out of it and hooks down
        a, b, c = .05, .19 * ln, .315 * ln
        e = smin(cone(on, side, h, a, 0., .022, b, 0., .010, .067, .062), cone(on, side, h, b, 0., .010, c, 0., -.014, .062, .051), .012)
        d = smin(d, e, .045)
        q = cone(on, side, h, c + .010, 0., -.010, c + .070, 0., -.014, .046, .037)
        q = smin(q, cone(on, side, h, c + .070, 0., -.014, c + .122, 0., -.040, .037, .021), .012)
        q = smin(q, cone(on, side, h, c + .122, 0., -.040, c + .142, 0., -.074, .021, .006), .008)
        d = smin(d, q, .008)
    return max(d, -(z + .845) - .02)


@njit(parallel=True, **FAST)
def field(which, xs, ys, zs, leaves):
    out = np.empty((xs.size, ys.size, zs.size), np.float32)
    for i in prange(xs.size):
        for j in range(ys.size):
            for k in range(zs.size):
                out[i, j, k] = solid(which, xs[i], ys[j], zs[k], leaves)[0]
    return out


@njit(parallel=True, **FAST)
def look(which, p, leaves):
    """For points: distance, the leaf on top, along, across, the skin's own distance."""
    n = p.shape[0]
    out = np.empty((n, 4), np.float64)
    for i in prange(n):
        d, top, at, ac = solid(which, p[i, 0], p[i, 1], p[i, 2], leaves)
        out[i, 0], out[i, 1], out[i, 2], out[i, 3] = d, top, at, ac
    return out


@njit(**FAST)
def slope(which, x, y, z, leaves, e):
    """Which way out is (the tetrahedron's four looks)."""
    a = solid(which, x + e, y - e, z - e, leaves)[0]
    b = solid(which, x - e, y - e, z + e, leaves)[0]
    c = solid(which, x - e, y + e, z - e, leaves)[0]
    d = solid(which, x + e, y + e, z + e, leaves)[0]
    gx, gy, gz = a - b - c + d, -a - b + c + d, -a + b - c + d
    n = max(np.sqrt(gx * gx + gy * gy + gz * gz), 1e-12)
    return gx / n, gy / n, gz / n


@njit(parallel=True, **FAST)
def onto(which, p, leaves, steps):
    """The points moved to the solid's surface, and its normals there."""
    n = p.shape[0]
    q, m = p.copy(), np.empty_like(p)
    for i in prange(n):
        x, y, z = q[i, 0], q[i, 1], q[i, 2]
        gx, gy, gz = 0., 0., 1.
        for s in range(steps):
            d = solid(which, x, y, z, leaves)[0]
            gx, gy, gz = slope(which, x, y, z, leaves, .0008)
            d = clamp(d, -.012, .012)
            x, y, z = x - gx * d, y - gy * d, z - gz * d
        gx, gy, gz = slope(which, x, y, z, leaves, .0008)
        q[i, 0], q[i, 1], q[i, 2], m[i, 0], m[i, 1], m[i, 2] = x, y, z, gx, gy, gz
    return q, m


@njit(parallel=True, **FAST)
def shade(which, p, m, leaves, dirs, reach):
    """How open the surface is at each point, 0..1: looks along `dirs` (about the normal, unit) up to `reach` metres."""
    n, k = p.shape[0], dirs.shape[0]
    out = np.empty(n)
    for i in prange(n):
        nx, ny, nz = m[i, 0], m[i, 1], m[i, 2]
        # a frame about the normal
        if abs(nz) < .9:
            tx, ty, tz = -ny, nx, 0.
        else:
            tx, ty, tz = 0., -nz, ny
        s = 1. / np.sqrt(tx * tx + ty * ty + tz * tz)
        tx, ty, tz = tx * s, ty * s, tz * s
        bx, by, bz = ny * tz - nz * ty, nz * tx - nx * tz, nx * ty - ny * tx
        free = 0.
        for j in range(k):
            a, b, c = dirs[j, 0], dirs[j, 1], dirs[j, 2]
            dx, dy, dz = tx * a + bx * b + nx * c, ty * a + by * b + ny * c, tz * a + bz * b + nz * c
            t, open_ = .006, 1.
            for _ in range(7):
                d = solid(which, p[i, 0] + dx * t, p[i, 1] + dy * t, p[i, 2] + dz * t, leaves)[0]
                open_ = min(open_, clamp(d / (.22 * t) + .15, 0., 1.))
                if open_ <= 0. or t > reach:
                    break
                t += clamp(d, .006, .05)
            free += open_
        out[i] = free / k
    return out

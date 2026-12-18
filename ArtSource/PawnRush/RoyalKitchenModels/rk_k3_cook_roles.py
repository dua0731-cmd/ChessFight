"""The Tripo cooks' seven jobs (R1097, 2026-12-15 rework; rk_k3_tripo_cooks.py poses, bakes and exports them).

The user, after the first version ("아직 기물마다 어색한 동작이 많고 ..."): the cooks mimed - hands in the air beside the
crank, a chopper swinging at a knife two metres away. Now every hand holds something real at the place it really is:

    washer    a plate in his tub, scrubbed with a brush, looked at, rinsed           (his own tub, 4 s loop)
    scrubber  the crank wheel's rim, hand over hand, the wheel turning with the drums (K1 crank wheel, by its angle)
    pump      the rope off the pump's drum, hauled as the handle rises               (K1 pump drum and post, 4.4 s)
    chopper   a cleaver through the leeks between the bowls, on the knives' strokes  (on a step, 3.6 s, ChopAt)
    board     a knife on his own block; watches his board's trip                     (11.2 s, BoardAt)
    saucier   his own pan tossed on his stove as the big pans toss                    (1.6 s)
    keeper    a long poker raking the hearth's embers                                 (4.8 s loop)

Frames: the cook's (armature) frame is x his right, y forward, z up from his feet. PLACES puts it in the kitchen (Unity
x, z, facing, lift); RoyalKitchenDressing.Cooks.cs CookPlaces holds the same numbers. A clip function returns a pose:
    {"hips": (dx, dy, dz, pitch, yaw, roll), "spine": (pitch, yaw, roll), "head": (pitch, yaw, roll),
     "props": {"R"/"L": 4x4 pose of the prop that hand holds}, "R"/"L": a hand (fist, direction, back of hand, pole)
     or ("on", side, grip) - a grip of the prop the other hand holds, "food": 4x4}
(degrees: pitch > 0 leans forward, yaw > 0 turns to his left, roll > 0 tips to his right).
"""
import math

import bmesh
import numpy as np
from mathutils import Matrix, Vector

import rk_k3_common as k3

# ------------------------------------------------------------------ the devices' clocks (RoyalKitchenTimes)


def ease(k):
    k = min(max(k, 0.0), 1.0)
    return k * k * (3 - 2 * k)


PUMP_LIFT, PUMP_TOP, PUMP_DOWN, PUMP_LOW = 2.0, .6, 1.0, .8
PUMP_CYCLE = PUMP_LIFT + PUMP_TOP + PUMP_DOWN + PUMP_LOW      # 4.4
PUMP_LOW_DEG = -64.7
PUMP_PIVOT = (-31.0, 6.8, 55.0)


def pump_raise(u):
    u %= PUMP_CYCLE
    if u < PUMP_LIFT:
        return ease(u / PUMP_LIFT)
    u -= PUMP_LIFT
    if u < PUMP_TOP:
        return 1.0
    u -= PUMP_TOP
    if u < PUMP_DOWN:
        return 1.0 - ease(u / PUMP_DOWN)
    return 0.0


CHOP_EVERY, CHOP_N, CHOP_PAUSE, CHOP_FALL, CHOP_DOWN = .45, 4, 1.8, .06, .15
CHOP_BUSY = CHOP_EVERY * CHOP_N
CHOP_CYCLE = CHOP_BUSY + CHOP_PAUSE                            # 3.6
BOARD_CYCLE = 11.2
TOSS_EVERY, TOSS_WARN, TOSS = 1.6, .5, .7
WASH_LOOP, KEEP_LOOP = 4.0, 4.8
# The crank wheel (K1, split from the scullery's crank stand): it turns WHEEL_PER_DRUM degrees for each degree the
# drums turn (Cooks.cs); one scrubber clip is WHEEL_STEP degrees of it, two strokes.
WHEEL_PER_DRUM = 1.5
WHEEL_STEP = 90.0
WHEEL_LEN = 1.8
WHEEL_C = (-25.6, 2.9, 39.5)        # its axle's middle at the rim (Unity), along x
WHEEL_R = 1.48                      # the rim's middle
# The pump's rope drum (K1 rk_k1_pump_drum on the handle's axle, rk_k1_pump_post): its rope hangs off the south side
DRUM_X, DRUM_R = -26.4, 1.25
ROPE = (DRUM_X, PUMP_PIVOT[2] - DRUM_R)     # Unity x, z of the rope
ROPE_TRAVEL = DRUM_R * math.radians(-PUMP_LOW_DEG)   # 1.41 m pulled while the handle rises

# ------------------------------------------------------------------ where they stand

GAPS = (-22.48, -10.47, 1.39, 13.34)   # x of the leek bunches between the worktable's bowls (RK_K2_Worktable)
CHOP_LIFT = 1.8                        # the choppers' step: the worktable's top is 4.4 m, a cook's shoulders 4 m
PLACES = {   # role: [(Unity x, z, facing, lift), one a cook]; each clip is made at the first
    "washer": [(-23.0, 15.0, 270.0, 0.0)],
    "scrubber": [(-23.9, 39.5, 270.0, 0.0)],
    "pump": [(ROPE[0] + 1.6, ROPE[1] + .1, 270.0, 0.0)],
    "chopper": [(g, 70.6, 180.0, CHOP_LIFT) for g in GAPS],
    "board": [(21.5, 73.0, 180.0, 0.0), (26.5, 74.5, 180.0, 0.0)],
    "saucier": [(24.0, 84.0, 90.0, 0.0)],
    "keeper": [(20.0, 97.0, 0.0, 0.0)],
}


def K(role, x, y, z, i=0):
    """A Unity kitchen point in the cook's frame."""
    x0, z0, f, lift = PLACES[role][i]
    a = math.radians(f)
    dx, dz = x - x0, z - z0
    return Vector((dx * math.cos(a) - dz * math.sin(a), dx * math.sin(a) + dz * math.cos(a), y - lift))


# ------------------------------------------------------------------ small tools


def V(*a):
    return Vector(a if len(a) == 3 else a[0])


def frame(origin, y, z):
    """4x4 with columns x = y cross z, y, z (z squared to y), at origin."""
    y = Vector(y).normalized()
    z = Vector(z)
    z = z - y * z.dot(y)
    z = z.normalized() if z.length > 1e-6 else y.orthogonal().normalized()
    x = y.cross(z)
    M = Matrix.Identity(4)
    for r in range(3):
        M[r][0], M[r][1], M[r][2], M[r][3] = x[r], y[r], z[r], origin[r]
    return M


def track(keys, t, period=None):
    """keys [(time, value)], value a number or a tuple: a monotone cubic through them (no overshoot, a repeated value
    holds); period: the keys loop (the first key's value again at its time + period)."""
    ts = [float(k[0]) for k in keys]
    vs = [np.atleast_1d(np.array(k[1], dtype=float)) for k in keys]
    n = len(ts)

    def get(i):
        if period:
            j, c = i % n, i // n
            return ts[j] + c * period, vs[j]
        j = min(max(i, 0), n - 1)
        return ts[j] + (i - j) * 1e3, vs[j]

    if period:
        t = (t - ts[0]) % period + ts[0]
        i = max(j for j in range(n) if ts[j] <= t + 1e-9)
    else:
        if t <= ts[0]:
            return _out(vs[0])
        if t >= ts[-1]:
            return _out(vs[-1])
        i = max(j for j in range(n) if ts[j] <= t)
    (t0, p0), (t1, p1) = get(i), get(i + 1)
    (tm, pm), (tp, pp) = get(i - 1), get(i + 2)
    h = t1 - t0
    if h <= 1e-9:
        return _out(p1)

    def slope(ta, pa, tb, pb):
        return (pb - pa) / max(tb - ta, 1e-9)

    def tangent(dl, dr, open_end):
        m = np.zeros_like(dl)
        if open_end:
            return m
        ok = dl * dr > 0
        m[ok] = 2.0 / (1.0 / dl[ok] + 1.0 / dr[ok])
        return m

    d_prev, d_mid, d_next = slope(tm, pm, t0, p0), slope(t0, p0, t1, p1), slope(t1, p1, tp, pp)
    open0 = not period and i == 0
    open1 = not period and i + 1 == n - 1
    m0, m1 = tangent(d_prev, d_mid, open0), tangent(d_mid, d_next, open1)
    s = (t - t0) / h
    h00, h10, h01, h11 = 2 * s ** 3 - 3 * s ** 2 + 1, s ** 3 - 2 * s ** 2 + s, -2 * s ** 3 + 3 * s ** 2, s ** 3 - s ** 2
    return _out(h00 * p0 + h10 * h * m0 + h01 * p1 + h11 * h * m1)


def _out(a):
    return float(a[0]) if a.size == 1 else tuple(float(x) for x in a)


def lerpv(a, b, k):
    return Vector(a).lerp(Vector(b), k)


def hand(g, d, b, pole=None):
    return {"g": Vector(g), "d": Vector(d).normalized(), "b": Vector(b).normalized(), "pole": Vector(pole) if pole else None}


def breath(t, length, deg=1.0):
    """A breath (spine pitch) that loops with the clip: a whole number of 3.2 s breaths in it."""
    n = max(1, round(length / 3.2))
    return deg * math.sin(2 * math.pi * n * t / length)


# ------------------------------------------------------------------ props (each in its own frame; grips: point, hand
# direction (wrist to fingers), back of the hand - the fist's middle sits on the point)

def plate_mesh():
    bm = bmesh.new()
    r = .72
    k3.lathe_into(bm, [(0, 0), (r * .62, 0), (r * .95, .07), (r, .11), (r * .9, .11), (r * .6, .045), (0, .045)],
                  (0, 0, 0), 24, 0, False, False)
    k3.lathe_into(bm, [(r * .9, .105), (r, .11), (r * 1.005, .125), (r * .9, .118)], (0, 0, 0), 24, 1, False, False)
    return bm, ["glaze", "gold"]


def brush_mesh():
    bm = bmesh.new()
    k3.block(bm, (0, 0, .08), (.34, .6, .16), r=.05, seg=2, mat=0)
    for ix in range(4):
        for iy in range(7):
            k3.tube(bm, (-.12 + .08 * ix, -.24 + .08 * iy, .0), (-.12 + .08 * ix, -.24 + .08 * iy, -.13), .03, 5, 1, True)
    k3.lathe_into(bm, [(0, .16), (.1, .16), (.06, .22), (.06, .27), (.13, .3), (.12, .36), (0, .38)], (0, -.03, 0), 12,
                  0, True, True)
    return bm, ["oak", "twine"]


def cleaver_mesh():
    bm = bmesh.new()
    k3.plate(bm, -.95, 0.0, -.022, .022, .025, .5, 0)
    edge = bmesh.ops.create_cube(bm, size=1.0)["verts"]
    bmesh.ops.transform(bm, matrix=Matrix.Translation((-.475, 0, .0125)) @ Matrix.Diagonal((.95, .02, .025, 1)), verts=edge)
    k3.tube(bm, (0.0, 0, .4), (.09, 0, .4), .085, 10, 2)
    k3.tube(bm, (.09, 0, .4), (.6, 0, .4), .07, 10, 1)
    k3.tube(bm, (.6, 0, .4), (.64, 0, .4), .085, 10, 2)
    return bm, ["blade", "oak", "brass"]


def knife_mesh():
    bm = bmesh.new()
    prof = [(-1.0, 0.0), (-.8, .12), (-.4, .24), (0.0, .28), (0.0, 0.0)]
    verts_f = [bm.verts.new((x, .018, z)) for x, z in prof]
    verts_b = [bm.verts.new((x, -.018, z)) for x, z in prof]
    bm.faces.new(verts_f)
    bm.faces.new(list(reversed(verts_b)))
    for i in range(len(prof)):
        j = (i + 1) % len(prof)
        bm.faces.new([verts_f[i], verts_f[j], verts_b[j], verts_b[i]])
    for f in bm.faces:
        f.material_index = 0
    k3.tube(bm, (0.0, 0, .17), (.07, 0, .17), .07, 10, 2)
    k3.tube(bm, (.07, 0, .17), (.48, 0, .17), .06, 10, 1)
    return bm, ["blade", "oak", "brass"]


def pan_mesh():
    bm = bmesh.new()
    r = .7
    k3.lathe_into(bm, [(0, 0), (r * .85, 0), (r, .06), (r * 1.02, .24), (r * .97, .24), (r * .93, .08), (r * .8, .04),
                       (0, .04)], (0, 0, 0), 28, 0, False, False)
    k3.tube(bm, (0, -r * .98, .17), (0, -1.05, .2), .065, 8, 2)
    k3.tube(bm, (0, -1.05, .2), (0, -1.6, .3), .07, 10, 1)
    k3.tube(bm, (0, -1.6, .3), (0, -1.66, .31), .085, 10, 2)
    return bm, ["copper", "oak", "brass"]


def spoon_mesh():
    bm = bmesh.new()
    k3.tube(bm, (0, -.1, 0), (0, 1.05, 0), .045, 8, 0)
    k3.ball(bm, (0, 1.2, 0), .17, 10, 6, 0, scale=(1, 1.3, .45))
    return bm, ["oak"]


def poker_mesh():
    bm = bmesh.new()
    k3.tube(bm, (0, -.05, 0), (0, 4.45, 0), .085, 10, 0)
    k3.tube(bm, (0, 4.4, 0), (0, 4.62, -.05), .07, 8, 0)
    k3.tube(bm, (0, 4.6, -.05), (0, 4.6, -.38), .065, 8, 0)     # the rake's tooth
    k3.tube(bm, (0, .12, 0), (0, .55, 0), .12, 12, 1)             # the grip's brass sleeve
    k3.ball(bm, (0, -.08, 0), .16, 12, 8, 1)
    return bm, ["iron", "brass"]


def food_mesh():
    bm = bmesh.new()
    import random
    rnd = random.Random(7)
    for i in range(7):
        a = 2 * math.pi * i / 7
        c = (.28 * math.cos(a) * rnd.uniform(.4, 1), .28 * math.sin(a) * rnd.uniform(.4, 1), rnd.uniform(0, .1))
        k3.ball(bm, c, rnd.uniform(.09, .14), 8, 6, i % 3, scale=(1, rnd.uniform(.8, 1.3), .7))
    return bm, ["k2 onion", "food", "k2 leek cut"]


PROPS = {   # name: (mesh, grips {name: (point, hand direction, back of hand)})
    "plate": (plate_mesh, {"main": ((0, -.68, .06), (0, 1, 0), (0, 0, 1))}),
    "brush": (brush_mesh, {"main": ((0, -.05, .3), (0, 1, 0), (0, 0, 1))}),
    "cleaver": (cleaver_mesh, {"main": ((.33, 0, .4), (0, 1, 0), (0, 0, 1))}),
    "knife": (knife_mesh, {"main": ((.26, 0, .17), (0, 1, 0), (0, 0, 1))}),
    "pan": (pan_mesh, {"main": ((0, -1.38, .27), (1, .25, 0), (0, 0, 1))}),
    "spoon": (spoon_mesh, {"main": ((0, .22, 0), (-1, 0, 0), (0, 0, 1))}),
    "poker": (poker_mesh, {"main": ((0, .32, 0), (-1, 0, 0), (0, 0, 1)), "left": ((0, 1.05, 0), (1, 0, 0), (0, 0, 1))}),
}


def grip_frame(prop, name="main"):
    p, d, b = PROPS[prop][1][name]
    return frame(Vector(p), Vector(d), Vector(b))


# ------------------------------------------------------------------ what stands with a cook (his frame, exported with him)

def tub_mesh():
    """The washer's tub on its trestle, water, suds; a crate with a stack of clean plates at his left."""
    bm = bmesh.new()
    c = (0, 2.55)
    staves = [(1.0, 1.75), (1.08, 1.78), (1.13, 2.25), (1.17, 2.78), (1.1, 2.78), (1.06, 2.25), (.96, 1.85), (0, 1.85)]
    k3.lathe_into(bm, staves, (c[0], c[1], 0), 28, 0, False, True)
    for z in (1.95, 2.6):
        rr = 1.07 + (z - 1.75) * .09
        k3.lathe_into(bm, [(rr, z - .05), (rr + .04, z - .05), (rr + .04, z + .05), (rr, z + .05)], (c[0], c[1], 0), 28,
                      1, False, False)
    k3.lathe_into(bm, [(0, 2.6), (1.12, 2.6)], (c[0], c[1], 0), 28, 2, False, False)       # the water
    for i in range(9):
        a = 2 * math.pi * i / 9 + .3
        rr = .35 + .45 * ((i * 37) % 10) / 10
        k3.ball(bm, (c[0] + rr * math.cos(a), c[1] + rr * math.sin(a), 2.62), .12 + .05 * (i % 3), 8, 5, 3,
                scale=(1, 1, .5))
    for sx in (-.8, .8):                                # trestle legs and rails
        for sy in (-.75, .75):
            k3.block(bm, (c[0] + sx, c[1] + sy, .9), (.16, .16, 1.8), r=.03, seg=1, mat=0)
    for sy in (-.75, .75):
        k3.block(bm, (c[0], c[1] + sy, 1.72), (1.9, .18, .14), r=.03, seg=1, mat=0)
    # the crate of clean plates at his left front
    k3.block(bm, (-1.9, 1.5, .55), (1.4, 1.2, 1.1), r=.05, seg=1, mat=0)
    for i in range(6):
        k3.lathe_into(bm, [(0, 0), (.45, 0), (.68, .05), (.72, .08), (.64, .08), (.43, .035), (0, .035)],
                      (-1.9, 1.5, 1.1 + i * .085), 20, 3, False, False)
    return bm, ["oak", "iron", "wetstone", "glaze"]


def step_mesh():
    """The chopper's step: an oak box he stands on (the worktable is shoulder high to him), a tread behind."""
    bm = bmesh.new()
    k3.block(bm, (0, -.05, -.9), (2.8, 2.5, 1.8), r=.07, seg=2, mat=0)
    for x in (-1.2, 1.2):
        k3.block(bm, (x, -.05, -.06), (.2, 2.4, .1), r=.02, seg=1, mat=1)
    k3.block(bm, (0, -1.75, -1.35), (2.0, .9, .9), r=.05, seg=1, mat=0)
    return bm, ["oak", "iron"]


def block_mesh():
    """The board cook's chopping block: a butcher's block on four legs, a board, a cabbage, an onion, cut leek."""
    bm = bmesh.new()
    cy = 2.45
    k3.block(bm, (0, cy, 2.45), (2.5, 1.6, .5), r=.08, seg=2, mat=0)
    for sx in (-1.0, 1.0):
        for sy in (-.55, .55):
            k3.block(bm, (sx, cy + sy, 1.1), (.28, .28, 2.2), r=.04, seg=1, mat=0)
    k3.block(bm, (.1, cy, 2.75), (1.9, 1.2, .1), r=.03, seg=1, mat=0)
    k3.ball(bm, (-.85, cy + .1, 3.05), .32, 14, 10, 1, scale=(1, 1, .9))          # cabbage half
    k3.ball(bm, (-1.05, cy - .35, 2.95), .16, 10, 7, 2)                            # onion
    for i in range(6):
        k3.tube(bm, (-.25 + .09 * i, cy - .1, 2.85), (-.25 + .09 * i, cy - .1, 2.83), .12, 10, 3)   # leek rings
    k3.tube(bm, (.1, cy + .25, 2.9), (.75, cy + .3, 2.9), .1, 10, 4)               # a leek to cut
    return bm, ["oak", "k2 cabbage", "k2 onion", "k2 leek cut", "k2 leek"]


def stove_mesh():
    """The saucier's own stove: a small iron range, its hob ring, a coal door."""
    bm = bmesh.new()
    k3.block(bm, (-.1, 2.0, 1.15), (1.7, 1.5, 2.3), r=.06, seg=2, mat=0)
    k3.lathe_into(bm, [(.55, 2.3), (.75, 2.3), (.75, 2.36), (.55, 2.36)], (-.15, 1.95, 0), 24, 1, True, True)
    k3.block(bm, (-.1, 1.23, .85), (.8, .06, .55), r=.02, seg=1, mat=1)
    for sx in (-.8, .6):
        k3.block(bm, (sx, 2.0, .08), (.25, 1.5, .16), r=.02, seg=1, mat=0)
    return bm, ["iron", "brass"]


# ------------------------------------------------------------------ the clips

def washer(t):
    """4 s: the plate in the left hand scrubbed in circles (1.6 s), lifted and looked at, rinsed in the tub, back."""
    L = WASH_LOOP
    scrub = ((.05, 2.05, 3.05), (.4, -.45, .8), (.75, .5, -.1))
    keys = [(0.0, scrub), (1.6, scrub),
            (2.0, ((-.05, 1.55, 3.7), (.15, -.95, .3), (.85, .2, .3))),
            (2.35, ((.0, 2.4, 2.75), (.95, -.25, .2), (.05, .15, -1))),
            (2.7, ((.0, 2.5, 2.35), (.95, -.25, .2), (.05, .15, -1))),
            (3.0, ((.0, 2.45, 2.6), (.95, -.25, .2), (.05, .15, -1))),
            (3.25, ((.0, 2.5, 2.38), (.95, -.25, .2), (.05, .15, -1))),
            (3.6, ((.05, 2.1, 2.95), (.4, -.45, .8), (.75, .5, -.1)))]

    def at(i):
        return track([(k, v[i]) for k, v in keys], t, L)

    C, n, a = V(at(0)), V(at(1)).normalized(), V(at(2))
    a = (a - n * a.dot(n)).normalized()
    plate = frame(C - a * 0.0, a, n)
    # the brush on the plate's face: circles while it scrubs (also under the water), aside while he looks
    on = track([(0, 1), (1.65, 1), (1.85, 0), (3.3, 0), (3.6, 1), (4.0, 1)], t)
    ph = 2 * math.pi * t / .8
    x_ax = a.cross(n)
    r = .26 if t < 2.3 else .18
    tip = C + x_ax * (r * math.cos(ph)) + a * (.1 + r * math.sin(ph)) + n * .07
    ydir = (a * math.cos(.4 * math.sin(ph)) + x_ax * math.sin(.4 * math.sin(ph)))
    brush_on = frame(tip + n * .13, ydir, n)
    rinse = track([(0, 0), (2.2, 0), (2.45, 1), (3.25, 1), (3.55, 0), (4.0, 0)], t)
    brush_off = frame(V(.95, 1.5 + .45 * rinse, 3.05 - .2 * rinse), V(-.15, 1, .2 - .2 * rinse), V(-.25, 0, 1))
    k = ease(on)
    O = brush_off.translation.lerp(brush_on.translation, k)
    yb = brush_off.col[1].xyz.lerp(brush_on.col[1].xyz, k)
    zb = brush_off.col[2].xyz.lerp(brush_on.col[2].xyz, k)
    brush = frame(O, yb, zb)
    look = track([(0, 0), (1.6, 0), (2.0, 1), (2.25, 1), (2.5, 0), (4.0, 0)], t)
    sway = math.sin(ph) * on
    return {"hips": (0, -.05 * rinse, -.04 + .02 * sway - .12 * rinse, 6 + 4 * rinse, 0, 0),
            "spine": (17 - 8 * look + 9 * rinse + breath(t, L), 4 * sway - 4, 2 * sway),
            "head": (24 - 16 * look - 4 * rinse, -6 + 4 * look, 0),
            "props": {"L": plate, "R": brush}}


def wheel_grip(alpha, fwd, r):
    """The fist on the crank wheel's rim at angle alpha (degrees, from his right, up), wheel centre in his frame."""
    a = math.radians(alpha)
    c = WHEEL_CF
    ur = Vector((math.cos(a), 0, math.sin(a)))
    g = Vector((c.x + r * ur.x, fwd, c.z + r * ur.z))
    d = Vector((0, .9, 0)) - ur * .4
    b = Vector((0, .4, 0)) + ur * .9
    return g, d, b


WHEEL_CF = K("scrubber", *WHEEL_C)


def scrubber(t):
    """WHEEL_LEN s = WHEEL_STEP degrees of the wheel (clockwise to him): the right hand pulls the rim down on his right,
    the left pushes it up on his left, each 56 degrees, then reaches back while the other holds."""
    s = (t / WHEEL_LEN) % 1.0
    rim = WHEEL_CF.y - .08
    on_frac = .62

    def side(s_local, a0):
        if s_local < on_frac:
            return wheel_grip(a0 - WHEEL_STEP * s_local, rim, WHEEL_R + .05)
        f = (s_local - on_frac) / (1 - on_frac)
        a_end = a0 - WHEEL_STEP * on_frac
        alpha = a_end + (a0 - a_end) * ease(f)
        lift = math.sin(math.pi * f)
        return wheel_grip(alpha, rim - .35 * lift, WHEEL_R + .05 + .2 * lift)

    gR, dR, bR = side(s, 80.0)
    gL, dL, bL = side((s - .5) % 1.0, 188.0)
    pull = math.cos(2 * math.pi * s)
    return {"hips": (0, 0, -.05 - .03 * math.cos(4 * math.pi * s), 5, 0, 0),
            "spine": (11 + 2 * math.cos(4 * math.pi * s) + breath(t, WHEEL_LEN, .6), -6 * pull, 3 * pull),
            "head": (14, 3 * pull, 0),
            "R": hand(gR, dR, bR, (1, -.4, -.6)), "L": hand(gL, dL, bL, (-1, -.4, -.6))}


ROPE_CF = K("pump", ROPE[0], 0.0, ROPE[1])


def pump(t):
    """4.4 s, the handle's cycle: hands high on the rope while it is down; hauled down hand under hand as it rises
    (2 s), held at the top (0.6 s), let up as it falls (1 s), a breath at the bottom (0.8 s)."""
    r = pump_raise(t)
    hR = 4.55 - ROPE_TRAVEL * r
    hL = hR - .55
    x, y = ROPE_CF.x, ROPE_CF.y
    low = t >= PUMP_LIFT + PUMP_TOP + PUMP_DOWN
    settle = math.sin(math.pi * (t - (PUMP_CYCLE - PUMP_LOW)) / PUMP_LOW) if low else 0.0
    return {"hips": (0, .05 * r, -.55 * r, 7 * r, 0, 0),
            "spine": (7 + 4 * r + breath(t, PUMP_CYCLE, .8) + 2 * settle, -8 + 4 * r, 0),
            "head": (-22 + 20 * r, 0, 0),
            "R": hand((x, y, hR), (-.35, .95, 0), (.95, .35, .1), (1, -.3, -.8)),
            "L": hand((x, y, hL), (.45, .9, 0), (-.9, .45, .1), (-1, -.3, -.8))}


def chopper(t):
    """3.6 s from the knife's first stroke (Mod(t - ChopAt[i], ChopCycle)): four cuts across the leeks' end with his
    cleaver on the knife's four strokes, then (the knife's pause) the rings pushed off into the bowl at his left, the
    cleaver tapped clean twice on the board, and up again. (12-16: it was knocked on the bowl's rim, chest high at his
    left - the cleaver arm across the chest crumpled the coat's shoulder however far he turned.)"""
    cut_y, up, down = K("chopper", GAPS[0], 0, 68.25).y, 4.6, 3.3
    O0 = Vector((.47, cut_y, up))
    leekL = Vector((-.55, cut_y + .35, 4.2))
    if t < CHOP_BUSY:
        k = int(t / CHOP_EVERY)
        v = t - k * CHOP_EVERY
        if v < CHOP_FALL:
            e = up - (up - down) * (v / CHOP_FALL) ** 2
            tilt = 25 * (1 - v / CHOP_FALL)
        elif v < CHOP_DOWN:
            e = down + .03 * math.sin(math.pi * (v - CHOP_FALL) / (CHOP_DOWN - CHOP_FALL))
            tilt = 0.0
        else:
            f = ease((v - CHOP_DOWN) / (CHOP_EVERY - CHOP_DOWN))
            e = down + (up - down) * f
            tilt = 25 * f
        O = Vector((.47, cut_y - .04 * k, e))
        hit = 1.0 - min(1.0, abs(v - .08) / .12)
        gL = leekL + Vector((0, 0, -.04 * hit))
        P = {"hips": (0, 0, -.06 - .03 * hit, 10, 0, 0), "spine": (19 + 3 * hit, -4, 0), "head": (6 + 2 * hit, -4, 0),
             "L": hand(gL, (.2, .6, -.75), (0, .78, .62), (-1, -.2, -.5))}
        lw = 0.0
    else:
        u = t
        keys = [(1.8, (.47, cut_y - .12, up, 25)), (2.05, (.45, cut_y - .1, 2.95, 5)), (2.15, (.45, cut_y - .12, 2.85, 0)),
                (2.6, (-.55, cut_y - .12, 2.85, 0)), (2.72, (-.3, cut_y - .1, 3.15, 0)), (2.8, (-.3, cut_y - .1, 2.9, 0)),
                (2.9, (-.25, cut_y - .1, 3.12, 0)), (2.98, (-.25, cut_y - .1, 2.9, 0)), (3.3, (.3, cut_y - .05, 4.5, 20)),
                (3.6, (.47, cut_y, up, 25))]
        x, y, z, tilt = track(keys, u)
        O = Vector((x, y, z))
        lw = track([(1.8, 0), (2.05, 1), (2.6, 1), (2.8, 2), (3.25, 2), (3.55, 0)], u)
        sweepL = O + Vector((-.35, -.15, .35))
        restL = Vector((-.95, cut_y - .45, 3.0))
        back = ease((u - 3.25) / .3) if u > 3.25 else -1.0
        if back >= 0:      # from beside the bowl straight back onto the leeks
            gL = restL.lerp(leekL, back)
            dL = Vector((.3, .9, -.3)).lerp(Vector((.2, .6, -.75)), back)
        elif lw <= 1:
            gL = leekL.lerp(sweepL, lw)
            dL = Vector((.2, .6, -.75)).lerp(Vector((.6, .5, -.6)), lw)
        else:
            gL = sweepL.lerp(restL, lw - 1)
            dL = Vector((.6, .5, -.6)).lerp(Vector((.3, .9, -.3)), lw - 1)
        turn = track([(1.8, 0), (2.2, 0), (2.6, 1), (3.0, 1), (3.5, 0)], u)
        # 12-16: he turns round to the bowl with hips and chest, the head a little after
        P = {"hips": (0, 0, -.06, 10, 12 * turn, 0), "spine": (19, -4 + 28 * turn, 0), "head": (6 - 4 * turn, -4 + 14 * turn, 0),
             "L": hand(gL, dL, (0, .78, .62), (-1, -.2, -.5))}
    a = math.radians(tilt)
    P["props"] = {"R": frame(O, (0, math.cos(a), math.sin(a)), (0, -math.sin(a), math.cos(a)))}
    P["spine"] = (P["spine"][0] + breath(t, CHOP_CYCLE, .5), P["spine"][1], P["spine"][2])
    return P


def board(t):
    """11.2 s, his board's cycle (Mod(t - BoardAt[i], BoardCycle)): four rocking cuts on his block while the board waits
    on the table (2 s); he straightens and watches it lifted, carried, tipped into the pot (the dressing turns his
    chest after it, Cooks.cs BoardWatch); back to the block for two more cuts as it comes back."""
    cy = 2.45
    tip = Vector((-.55, cy - .1, 2.86))
    rest = frame(V(.9, 1.55, 3.25), (-1, 0, 0), (0, .8, -.6))

    def rock(u):
        b = 25 * (1 - math.cos(2 * math.pi * u / .5)) / 2
        R = Matrix.Rotation(-math.radians(b), 3, "Y")
        tp = tip + Vector((-.04 * math.floor(u / .5), 0, 0))
        x_ax = R @ Vector((1, 0, 0))
        O = tp + x_ax * 1.0
        return frame(O, R @ Vector((0, 1, 0)), R @ Vector((0, 0, 1)))

    cut = rock(t) if t < 2.0 else rock(t - 10.2) if t >= 10.2 else None
    w = track([(0, 1), (2.0, 1), (2.6, 0), (9.2, 0), (10.0, 1), (11.2, 1)], t)
    if cut is None:
        cut = rock(0.0)
    O = rest.translation.lerp(cut.translation, ease(w))
    knife = frame(O, rest.col[1].xyz.lerp(cut.col[1].xyz, ease(w)), rest.col[2].xyz.lerp(cut.col[2].xyz, ease(w)))
    cheer = math.exp(-((t - 8.45) / .3) ** 2)
    if w < 1 and t > 2.0:
        knife = frame(knife.translation + Vector((0, 0, .55 * cheer)), knife.col[1].xyz, knife.col[2].xyz)
    food = Vector((-1.0, cy + .05, 3.12))
    hip = Vector((-1.45, .6, 2.15))
    gL = hip.lerp(food, ease(w))
    dL = Vector((.1, -.3, -1)).lerp(Vector((.3, .4, -.85)), ease(w))
    bL = Vector((-1, 0, 0)).lerp(Vector((0, .9, .4)), ease(w))
    chop = math.sin(2 * math.pi * t / .5) * w
    return {"hips": (0, 0, -.05 * w, 8 * w, 0, 0),
            "spine": (16 * w + 1 + 1.5 * chop + breath(t, BOARD_CYCLE, .8), 0, 0),
            "head": (8 * w - 4 * (1 - w) + 8 * cheer, 0, 0),
            "props": {"R": knife}, "L": hand(gL, dL, bL, (-1, -.3, -.3))}


def saucier(t):
    """1.6 s, the big pans' beat (one of them tosses every 1.6 s: 0.5 s held, 0.7 s the toss): his pan sizzles on his
    stove, jerks up and throws the food at 0.62 s as the big pan throws, catches it."""
    shake = .035 * math.sin(2 * math.pi * t / .2) * (1 if (t < .45 or t > 1.3) else 0)
    pan = Matrix.Translation((shake, 0, 0)) @ pan_at(t)
    O = pan.translation
    # the food: in the pan, then thrown at 0.62 s - up 1.1 m and back over the pan, caught at 1.14 s
    t0, t1 = .62, 1.14
    if t0 <= t < t1:
        f = (t - t0) / (t1 - t0)
        start = (pan_at(t0) @ Vector((0, .15, .14)))
        end = (pan_at(t1) @ Vector((0, 0, .12)))
        p = start.lerp(end, f) + Vector((0, 0, 4 * 1.1 * f * (1 - f)))
        spin = Matrix.Rotation(2 * math.pi * f, 4, "X")
        food = Matrix.Translation(p) @ spin
    else:
        food = pan @ Matrix.Translation((0, 0, .12))
    # the spoon: stirring the pan, lifted clear while it tosses
    ph = 2 * math.pi * t / .8
    bowl = O + Vector((.15 * math.cos(ph), -.05 + .15 * math.sin(ph), .12))
    away = track([(0, 0), (.45, 0), (.55, 1), (1.15, 1), (1.3, 0), (1.6, 0)], t)
    bowl = bowl.lerp(Vector((.95, 1.75, 3.0)), away)
    top = bowl + Vector((.45, -.55, .95))
    y = (bowl - top).normalized()
    spoon = frame(bowl - y * 1.2, y, (0, 0, 1))     # its bowl (y 1.2 in its frame) on `bowl`
    look = track([(0, 0), (.55, 0), (.75, 1), (1.05, 1), (1.25, 0), (1.6, 0)], t, TOSS_EVERY)
    return {"hips": (0, 0, -.03, 4, 0, 0), "spine": (12 - 3 * look + breath(t, TOSS_EVERY, .4), 0, 0),
            "head": (26 - 26 * look, 0, 0), "props": {"L": pan, "R": spoon}, "food": food}


PAN_KEYS = [(0.0, (0, 0, 0, 0)), (.48, (0, 0, 0, 0)), (.55, (0, -.08, .02, -6)), (.64, (0, .18, .26, 24)),
            (.8, (0, .04, .07, 4)), (1.08, (0, -.02, -.03, 0)), (1.16, (0, .0, -.07, -3)), (1.3, (0, 0, 0, 0))]


def pan_at(t):
    """His pan on the stove's hob at t (the toss: a jerk forward and up, the far lip up, back down to catch)."""
    hob = Vector((-.15, 1.95, 2.38))
    dx, dy, dz, tilt = track(PAN_KEYS, t, TOSS_EVERY)
    a = math.radians(tilt)
    return frame(hob + Vector((dx, dy, dz)), (0, math.cos(a), math.sin(a)), (0, -math.sin(a), math.cos(a)))


POKER_L = 4.6


def keeper(t):
    """4.8 s: the poker pushed into the embers, raked across them twice, the embers turned up, drawn back to rest."""
    keys = [(0.0, ((-0.10, 3.3, .15), (0.25, 1.0, 3.3))),
            (.8, ((-0.05, 4.3, .55), (0.20, 1.45, 3.0))),
            (1.2, ((-0.60, 4.4, .5), (0.35, 1.45, 3.0))),
            (1.6, ((0.45, 4.3, .55), (0.05, 1.4, 3.0))),
            (2.0, ((-0.55, 4.5, .5), (0.35, 1.5, 3.0))),
            (2.4, ((0.20, 4.3, .6), (0.10, 1.45, 3.0))),
            (2.8, ((-0.05, 4.35, 1.05), (0.20, 1.35, 2.75))),
            (3.1, ((-0.05, 4.3, .5), (0.20, 1.45, 3.0))),
            (3.8, ((-0.10, 3.3, .15), (0.25, 1.0, 3.3)))]
    tip = V(track([(k, v[0]) for k, v in keys], t, KEEP_LOOP))
    handle = V(track([(k, v[1]) for k, v in keys], t, KEEP_LOOP))
    d = (tip - handle).normalized()
    origin = tip - d * POKER_L
    poker = frame(origin, d, (0, 0, 1))
    push = track([(0, 0), (.8, 1), (2.4, 1), (3.1, 1), (3.8, 0), (4.8, 0)], t, KEEP_LOOP)
    rake = math.sin(2 * math.pi * (t - .8) / .8) if .8 < t < 2.4 else 0.0
    return {"hips": (0, -.05 * push, -.05 * push, 4 + 4 * push, 0, 0),
            "spine": (6 + 8 * push + breath(t, KEEP_LOOP, .8), 5 * rake, 0),
            "head": (-2 + 6 * push, 3 * rake, 0),
            "props": {"R": poker}, "L": ("on", "R", "left")}


# role: piece, clip, length (s), props {hand: prop}, what stands with him, the builder's cooks it stands in for
ROLES = {
    "washer": ("rook", washer, WASH_LOOP, {"L": "plate", "R": "brush"}, tub_mesh, ["RK plate washer"]),
    "scrubber": ("knight", scrubber, WHEEL_LEN, {}, None, ["RK pot scrubber"]),
    "pump": ("rook", pump, PUMP_CYCLE, {}, None, ["RK pump hand"]),
    "chopper": ("bishop", chopper, CHOP_CYCLE, {"R": "cleaver"}, step_mesh,
                ["RK chopper 1", "RK chopper 2", "RK chopper 3", "RK chopper 4"]),
    "board": ("bishop", board, BOARD_CYCLE, {"R": "knife"}, block_mesh, ["RK board chopper 1", "RK board chopper 2"]),
    "saucier": ("knight", saucier, TOSS_EVERY, {"L": "pan", "R": "spoon"}, stove_mesh, ["RK saucier"]),
    "keeper": ("king", keeper, KEEP_LOOP, {"R": "poker"}, None, ["RK hearth keeper"]),
}
FOOD = {"saucier"}   # roles with a thrown food bone (on the left hand)

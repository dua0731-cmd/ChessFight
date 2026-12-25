"""The Royal Chapel, 2026-12-24: pictures of the ideas for the baptistery's way up (R1186, proposal 3.15).

    blender --background --factory-startup --python chapel_stair_ideas_scenes.py -- <outdir> <width> <height> <quality> [scene ...]

Scenes: wave (idea A, the whole stair from over the font), go, hide, late (one stretch of it at three moments), stones (idea B),
bowls (idea C). Each gives <scene>.jpg and <scene>.json (where its label points fall, 0..1 from the top left);
chapel_stair_ideas.py puts the words on them. The room, the landing, the stair and the balcony stand where they do in the game
(RoyalChapelRules.Font, by way of chapel_stair_ideas_model.py); the rest are simple shapes, a sketch of the look and no picture
taken in the game. x east, y north, z up, metres; the font's middle is (0, 18).
"""
import importlib.util
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))


def borrow(name):
    spec = importlib.util.spec_from_file_location(name, os.path.join(HERE, name + ".py"))
    m = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(m)
    return m


N = borrow("chapel_stair_ideas_model")
V = borrow("chapel_ideas_v5_scenes")
Kit, at, turn, pawn = V.Kit, V.at, V.turn, V.pawn

V.LOOK.update({
    "shell": ("#fff3ea", .35, 0, .10, 1), "shell2": ("#f0b9a6", .35, 0, .08, 1), "pool": ("#4f9fd8", .12, 0, .16, 1), "foam": ("#eef8ff", .6, 0, .5, 1),
    "hot": ("#ff9d2b", .22, 0, .42, 1), "hot2": ("#ffc65a", .22, 0, .65, 1), "crest": ("#fff0c4", .3, 0, .75, 1), "film": ("#f8cf7f", .2, 0, .22, 1),
    "candle": ("#fff4da", .5, 0, .14, 1), "brass": ("#c98d22", .3, .5, .08, 1), "water": ("#8fd0f5", .1, 0, .35, 1), "carpet": ("#8d2740", .85, 0, .03, 1), "dusk": ("#8b7a9c", .9, 0, .10, 1),
})
MID = 18.0
HALF = N.ROOM_IN * math.tan(math.pi / 8)            # half a wall's length


def P(a, r, z=0.0):
    return (r * math.sin(math.radians(a)), MID + r * math.cos(math.radians(a)), z)


def wall_at(a):
    return N.ROOM_IN / math.cos(math.radians((a + 22.5) % 45 - 22.5))


def stair_y(a):
    return N.LANDING_Y + N.RISE * min(1.0, max(0.0, (N.STAIR_A0 - a) / (N.STAIR_A0 - N.STAIR_A1)))


def angle(s):
    """The degree s metres up the stair."""
    return N.STAIR_A0 - math.degrees(s / N.STAIR_MID)


def on(a, r, up=0.0):
    """A frame on the stair: x to the wall, y up the stair."""
    return at(*P(a, r, stair_y(a) + up)) @ turn("Z", 90 - a)


def smooth(u):
    u = min(1.0, max(0.0, u))
    return u * u * (3 - 2 * u)


def value(v, a):
    return v(a) if callable(v) else v


def sector(k, m, a0, a1, r0, r1, z0, top, step=3.0):
    """A piece of a ring, a0 to a1 degrees, r0 to r1, z0 up to top (numbers, or what gives them at an angle)."""
    n = max(1, math.ceil(abs(a1 - a0) / step))
    for i in range(n):
        a, b = a0 + (a1 - a0) * i / n, a0 + (a1 - a0) * (i + 1) / n
        ring = ((a, r0), (a, r1), (b, r1), (b, r0))
        v = [P(c, value(r, c), value(z, c)) for z in (z0, top) for c, r in ring]
        k.put(m, v, [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)])


def grid(k, m, rows):
    """A sheet through rows of points."""
    w = len(rows[0])
    k.put(m, [p for row in rows for p in row], [(i * w + j, i * w + j + 1, (i + 1) * w + j + 1, (i + 1) * w + j) for i in range(len(rows) - 1) for j in range(w - 1)])


# ---------------------------------------------------------------- the room as it stands
def room(k, sides=(0, 45, 90, -45), dishes=True):
    for i, m in enumerate(sides):
        T = at(0, MID, 4.6) @ turn("Z", -m) @ at(-HALF, N.ROOM_IN, 0)
        V.wall(k, T, 2 * HALF, 17, [HALF] if m else [], 4.6, 9.6, 3.2, 3 + i)
        k.box("stone", 0, 2 * HALF, 0, .6, -9, 0, T)
        if m == 0:                                  # the door to the loft
            x0, x1 = -6.5 + HALF, 3 + HALF
            k.box("walnut2", x0, x1, -.06, .2, .4, 7.9, T)
            k.box("dusk", x0 + .5, x1 - .5, -.09, .2, .4, 7.4, T)
            for x in (x0, x1):
                k.box("gold", x - .2, x + .2, -.25, .2, .4, 8.1, T)
                k.box("carpet", x + (.2 if x == x0 else -1.7), x + (1.7 if x == x0 else -.2), -.16, .1, .4, 7.6, T)
            k.box("gold", x0 - .2, x1 + .2, -.25, .2, 7.8, 8.2, T)
            V.crown(k, T @ at((x0 + x1) / 2, -.15, 8.3), .8)
            for x in (x1 + 2.0,):
                k.star("gold", .55, T @ at(x, -.03, 9.6))
    for c in sides:                                     # the corner columns stand on corbels over the band
        x, y, _ = P(c + 22.5, wall_at(22.5) - .34)
        k.lathe("marble", [(.10, 3.3), (.30, 3.6), (.62, 4.3), (.74, 4.45), (.74, 4.66)], at(x, y, 0), 24)
        k.ring("gold", .74, .05, at(x, y, 4.56), 28, 6)
    k.disc("pool", N.STAIR_IN - 1.4, at(0, MID, -1.2), 72)
    for arm in range(7):
        rows = []
        for i in range(30):
            u = i / 29
            r, a = 2.2 + (11.2 - 2.2) * u, 360 / 7 * arm - 130 * u
            w = .11 + .07 * u
            rows.append([P(a - math.degrees(w / r), r, -1.17), P(a + math.degrees(w / r), r, -1.17)])
        grid(k, "foam", rows)
    sector(k, "stone2", -140, 7.5, 11.5, wall_at, -4, 1.2, 4)
    sector(k, "stone2", 7.5, 84, 11.5, 13.0, -4, 1.2, 4)
    sector(k, "gold", -140, 84, 11.46, 11.62, 1.1, 1.24, 3)
    sector(k, "marble", 84, 108, 11.2, wall_at, -4, -.5, 4)
    sector(k, "gold", 84, 108, 11.16, 11.34, -.62, -.47, 4)
    t = math.tan(math.radians(N.STAIR_A1))
    foot, loft = [(-6.5, 30), (-6.5, 34.5), (t * 16.5, 34.5), (t * 12, 30)], N.LOFT_Y
    k.put("marble", [(x, y, z) for z in (1.0, loft) for x, y in foot], [(4, 5, 6, 7)[::-1], (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)])
    k.box("gold", -6.5, t * 12, 29.94, 30.06, loft - .22, loft - .06)
    k.box("carpet", -1.9, 1.0, 30.6, 34.4, loft, loft + .02)
    k.box("gold", -6.5, -3.2, 30.0, 30.2, loft + .8, loft + .95)
    for i in range(8):
        k.tube("gold", (-6.4 + i * .45, 30.1, loft), (-6.4 + i * .45, 30.1, loft + .85), .05, n=8)
    if dishes:
        for i in range(15):
            a, r = (36 * i + 12, 8.7) if i < 10 else (72 * i + 40, 4.3)
            T = at(*P(a, r, -.6))
            k.lathe("gold", [(.45, -.75), (1.1, -.5), (1.5, -.08), (1.5, 0)], T, 28)
            k.disc("cream", 1.4, T @ at(0, 0, .012), 28)
            for j in range(3):
                b = math.radians(120 * j + 20)
                x, y = 1.12 * math.cos(b), 1.12 * math.sin(b)
                k.tube("white", (x, y, 0), (x, y, .34), .08, None, T, 10)
                k.ball("flame", (x, y, .46), .09, T, (1, 1, 1.5), 10, 6)
        k.lathe("marble", [(.7, -2), (.7, -1.0), (1.5, -.75), (1.75, -.5), (1.6, -.42), (1.5, -.5), (.001, -.5)], at(0, MID, 0), 36)


def stair(k, steps=26):
    for i in range(steps):
        a0, a1 = N.STAIR_A0 + (N.STAIR_A1 - N.STAIR_A0) * i / steps, N.STAIR_A0 + (N.STAIR_A1 - N.STAIR_A0) * (i + 1) / steps
        z = stair_y((a0 + a1) / 2)
        sector(k, "marble" if i % 2 else "ivory", a0, a1, 13.0, wall_at, -4, z, 1.5)
        w = wall_at(a0) - 13.0
        k.box("gold", 0, w, -.03, .05, -.02, .02, at(*P(a0, 13.0, z)) @ turn("Z", 90 - a0))
    top = lambda a: max(1.2, stair_y(a) + .36)
    sector(k, "marble", N.STAIR_A1, N.STAIR_A0, 12.8, 13.06, -4, top, 2)
    sector(k, "gold", N.STAIR_A1, N.STAIR_A0, 12.76, 13.1, top, lambda a: top(a) + .09, 2)


# ---------------------------------------------------------------- idea A
def side_of(i):
    """Shell i (1 ..): how far from the font's middle it stands."""
    return wall_at(angle(i * N.GAP)) - 1.05 if i % 2 else 14.0


def shell(k, T):
    """A giant scallop on edge, its back up the stair (+y): a low plinth to stand on, the fan cupped round it."""
    k.lathe("marble", [(1.0, -.5), (1.0, .10), (.96, .15), (.001, .15)], T, 40)
    k.ring("gold", 1.0, .045, T @ at(0, 0, .09), 40, 6)
    n, m, ribs = 78, 12, 13
    def spot(i, j, back=0.0):
        f = -1 + 2 * i / n
        phi, u = math.radians(82) * f, j / m
        rib = math.cos(math.pi * ribs * f)
        R = 1.42 * (1 - .20 * abs(f) ** 3) * (1 + .028 * rib)
        x, z = R * u * math.sin(phi), R * u * math.cos(phi)
        return (x * .98, .72 + .16 * z * z - .62 * (x / 1.3) ** 2 + .05 * rib * u + back, .10 + z)
    front = [[spot(i, j) for j in range(m + 1)] for i in range(n + 1)]
    behind = [[spot(i, j, .07) for j in range(m + 1)] for i in range(n + 1)]
    for rows in (front, behind):
        for i in range(n):
            grid_part = [rows[i], rows[i + 1]]
            f = -1 + 2 * (i + .5) / n
            v = [tuple(T @ V.Vector(p)) for row in grid_part for p in row]
            w = m + 1
            k.put("shell" if math.cos(math.pi * ribs * f) > -.1 else "shell2", v, [(j, j + 1, w + j + 1, w + j) for j in range(m)])
    for i in range(n):
        a, b = V.Vector(spot(i, m, .035)), V.Vector(spot(i + 1, m, .035))
        k.tube("gold", a, b, .05, None, T, 6)
    k.ball("gold", (0, .74, .16), .17, T, (1.5, .8, .8), 14, 8)


def candle(k, boil=True):
    """The great candle of the baptistery on its bracket over the stair's head, boiling over."""
    a, r, base, R, top = 15.5, 15.65, 7.0, .95, 11.4
    T = at(*P(a, r, 0))
    k.lathe("marble", [(.3, base - 1.5), (.5, base - 1.25), (.8, base - .8), (1.45, base - .25), (1.45, base)], T, 32)
    k.ring("gold", 1.46, .09, T @ at(0, 0, base - .13), 40)
    k.lathe("gold", [(1.2, base), (1.3, base + .16), (1.08, base + .5), (1.02, base + .55)], T, 36)
    k.lathe("candle", [(R, base + .4), (R, top - .3), (R * 1.07, top - .1), (R * 1.07, top), (R * .9, top - .06), (.001, top - .1)], T, 44)
    for z in (base + .85, top - .8):
        k.ring("gold", R * 1.01, .07, T @ at(0, 0, z), 40)
    see = math.degrees(math.atan2(8.5 - P(a, r)[0], P(a, r)[1] - 10.5))
    F = T @ turn("Z", see)
    k.star("gold", .52, F @ at(0, -R - .06, base + 2.15), 8)
    k.tube("dark", (0, 0, top - .1), (0, 0, top + .45), .07, None, T, 8)
    k.lathe("flame", [(.001, top + .25), (.30, top + .55), (.40, top + .95), (.30, top + 1.5), (.12, top + 2.1), (.001, top + 2.5)], T, 24)
    k.lathe("hot2", [(R * 1.0, top - .02), (R * .9, top + .10), (.001, top + .14)], T, 40)
    rng = random.Random(8)
    for i in range(15):
        b = 2 * math.pi * i / 15 + rng.uniform(-.1, .1)
        long = rng.uniform(.4, 1.9)
        c = (R * 1.05 * math.cos(b), R * 1.05 * math.sin(b))
        k.tube("candle", (*c, top - .05), (*c, top - long), .11, .08, T, 8)
        k.ball("candle", (*c, top - long), .12, T, (1, 1, 1.4), 10, 6)
    k.mark("candle", 0, 0, base + 4.6, T)
    k.mark("flame", 0, 0, top + 1.3, T)
    if not boil:
        return
    # the curtain of wax: round the candle's side that looks down the stair, over the bracket's edge, onto the steps
    down = V.Vector(P(22.5, 14.9)) - V.Vector(P(a, r))
    b0 = math.atan2(down.y, down.x)
    line = [(R * .7, top + .13, .85), (R * 1.08, top + .06, .9), (R * 1.16, top - .5, .9), (R * 1.18, base + 1.6, .82), (R * 1.25, base + .75, .85), (1.56, base + .1, .8), (1.66, base - .5, .74), (1.76, base - 1.2, .72), (1.95, 5.05, .74), (2.4, 4.5, .85)]
    fine = []
    for i in range(len(line) - 1):
        for j in range(6):
            u = j / 6
            fine.append(tuple(p + (q - p) * u for p, q in zip(line[i], line[i + 1])))
    fine.append(line[-1])
    rows = []
    for i, (rho, z, wide) in enumerate(fine):
        row = []
        for j in range(25):
            u = -1 + j / 12
            b = b0 + u * wide * (1 + .05 * math.sin(i * .9))
            q = rho + .06 * math.cos(u * 17 + i * .12) - .05 * u * u
            row.append(tuple(T @ V.Vector((q * math.cos(b), q * math.sin(b), z))))
        rows.append(row)
    grid(k, "hot", rows)
    for u in (-.86, -.42, .08, .5, .88):
        strip = []
        for i, (rho, z, wide) in enumerate(fine):
            row = []
            for w in (-.05, .05):
                b = b0 + (u + w) * wide * (1 + .05 * math.sin(i * .9))
                q = rho + .06 * math.cos(u * 17 + i * .12) + .03
                row.append(tuple(T @ V.Vector((q * math.cos(b), q * math.sin(b), z))))
            strip.append(row)
        grid(k, "hot2", strip)


def trickles(k, s0, s1, n=9, seed=2, m="film", up=.135, wide=(.1, .3)):
    """What the last wave left: threads of wax down the steps."""
    rng = random.Random(seed)
    for _ in range(n):
        a = rng.uniform(s0, s1 - 1)
        b = min(s1, a + rng.uniform(1.6, 5.0))
        off, turns, w = rng.uniform(.4, 3.0), rng.uniform(0, 6), rng.uniform(*wide)
        rows = []
        for i in range(26):
            s = a + (b - a) * i / 25
            t = angle(s)
            r = 13.0 + off + .22 * math.sin(s * 1.9 + turns)
            q = w * math.sin(math.pi * min(1, max(.06, i / 25))) ** .5
            r = min(r, wall_at(t) - q - .05)
            rows.append([P(t, r - q, stair_y(t) + up), P(t, r + q, stair_y(t) + up)])
        grid(k, m, rows)


def wave(k, front, long=N.WAVE, tall=.62, seed=4):
    """The wax that has come over: its front `front` metres up the stair, `long` of it behind, thinning out. Each shell it has
    come to keeps a dry strip below it."""
    rng = random.Random(seed)
    nu, nr = 64, 60
    stands = [(i * N.GAP, side_of(i)) for i in range(1, N.SHELLS + 1)]
    lobes = [(rng.uniform(0, 6.3), rng.uniform(.8, 1.3)) for _ in range(4)]

    def shape(u, w):
        bow = .30 * math.sin(3.1 * w * math.pi + lobes[0][0]) + .16 * math.sin(7.3 * w * math.pi + lobes[1][0])
        s = front + (1 - smooth(u * 1.6)) * bow + long * u ** 1.25
        a = angle(s)
        r = 13.08 + (wall_at(a) - 13.10) * w
        h = tall * smooth(u / .11) * (1 - .80 * smooth(u)) + .03 * math.sin(9 * w + 14 * u + lobes[2][0]) * smooth(u / .2)
        dry = 1.0
        for ws, wr in stands:
            below = ws - s
            if -.75 < below < 2.3:
                half = 1.06 * (1 - max(0.0, below) / 2.9)
                dry = min(dry, smooth((abs(r - wr) - half + .18) / .36))
                if below < 0:                                   # heaped up against the shell's back
                    h += .20 * smooth(1 + below / .75) * (1 - smooth((abs(r - wr) - .7) / .5)) * smooth(u / .11)
                    dry = max(dry, smooth(-below / .2))
        return a, r, stair_y(a) + (.10 + h if dry > .02 else 0) * dry - .12 * (1 - dry)

    rows = []
    for i in range(nu + 1):
        row = []
        for j in range(nr + 1):
            a, r, z = shape(i / nu, j / nr)
            row.append(P(a, r, z))
        rows.append(row)
    grid(k, "hot", rows)
    for j in range(46):                                         # its crest
        w = (j + rng.uniform(.2, .8)) / 46
        a, r, z = shape(rng.uniform(.05, .12), w)
        if z > stair_y(a) + .3:
            q = rng.uniform(.09, .21)
            k.ball("crest" if rng.random() < .6 else "hot2", P(a, r, z - .02), q, None, (1.1, 1.1, .75), 12, 8)
    for _ in range(26):                                         # drops thrown ahead
        a, r, z = shape(.02, rng.uniform(.04, .96))
        k.ball("hot2", P(a + rng.uniform(.5, 2.8), r, stair_y(a) + rng.uniform(.12, .75)), rng.uniform(.03, .08), None, (1, 1, 1), 8, 6)
    for lane in range(7):                                       # and threads of light along it
        w0 = (lane + .6) / 7.4
        strip = []
        for i in range(8, nu + 1):
            q = .012
            row = []
            for d in (-q, q):
                a, r, z = shape(i / nu, min(.99, max(.01, w0 + .02 * math.sin(i * .22 + lane) + d)))
                row.append(P(a, r, z + .015 if z > stair_y(a) + .08 else z - .05))
            strip.append(row)
        grid(k, "hot2", strip)


def runs_on(k, s0, s1, seed=6):
    """The shallow end of a wave, up to where it comes off the candle."""
    rng = random.Random(seed)
    turns = [rng.uniform(0, 6.3) for _ in range(4)]
    rows, n = [], 60
    for i in range(n + 1):
        s = s0 + (s1 - s0) * i / n
        a = angle(s)
        r0, r1 = 13.25 + .18 * math.sin(1.7 * s + turns[0]), wall_at(a) - .35 - .28 * math.sin(1.3 * s + turns[1])
        row = []
        for j in range(31):
            w = j / 30
            r = r0 + (r1 - r0) * w
            lift = .10 + .10 * math.sin(math.pi * w) ** .4 + .025 * math.sin(7 * w + 3 * s + turns[2])
            for q in range(1, N.SHELLS + 1):           # it parts round a shell too
                below = q * N.GAP - s
                if -.7 < below < 1.8:
                    lift = min(lift, -.1 + .32 * smooth((abs(r - side_of(q)) - 1.0 * (1 - max(0, below) / 2.6) + .2) / .4)) if below > -.2 else lift
            row.append(P(a, r, stair_y(a) + lift))
        rows.append(row)
    grid(k, "hot", rows)


def shells(k):
    for i in range(1, N.SHELLS + 1):
        shell(k, on(angle(i * N.GAP), side_of(i)))
        k.mark(f"shell{i}", 0, 0, 1.2, on(angle(i * N.GAP), side_of(i)))


def inside(k, i, team, x=0.0, pose="stand", yaw=0):
    pawn(k, x, .10, .15, yaw, pose, team, T=on(angle(i * N.GAP), side_of(i)))


def out(k, s, r, team, pose="run", yaw=0, tip=(0, 0), up=.1):
    pawn(k, 0, 0, up, yaw, pose, team, tip, on(angle(s), r))


def whole():
    k = Kit()
    room(k)
    stair(k)
    candle(k)
    shells(k)
    wave(k, 10.6, 3.4, .80)
    runs_on(k, 13.4, 17.2)
    trickles(k, 13.0, 17.4, 12, 3, "hot2", .30, (.05, .12))
    trickles(k, 0.6, 9.5, 11, 5)
    inside(k, 4, "ivory", -.30)
    inside(k, 4, "slate", .32, "shove", 80)
    inside(k, 3, "slate", .1)
    out(k, 8.4, 14.9, "ivory", "run", -22)
    out(k, 10.75, 14.3, "slate", "fall", 150, (-60, 25), .52)
    inside(k, 2, "ivory", -.28)
    inside(k, 2, "slate", .34, "shove", 80)
    inside(k, 1, "ivory", .1)
    out(k, 1.5, 14.6, "slate", "run", 0)
    for a, r, team, yaw in ((90, 13.4, "ivory", 0), (96, 14.9, "slate", 10), (101, 13.0, "ivory", -10)):
        pawn(k, 0, 0, 0, yaw, "stand", team, T=at(*P(a, r, N.LANDING_Y)))
    pawn(k, .5, 32.7, N.LOFT_Y, 60, "run", "ivory")
    fly = pawn(k, -.35, 28.4, 6.6, 0, "hop", "slate")
    for i in range(12):                                         # the angel's jet: from its basin to the balcony
        t = N.jet_seconds() * i / 11
        z = N.LANDING_Y + .3 + N.JET_UP * t - N.G / 2 * t * t
        k.mark(f"jet{i:02d}", -.5 * i / 11, MID + 14.4 * i / 11, z + .5)
    k.mark("front", *P(angle(10.7), 14.9, stair_y(angle(10.7)) + .5))
    k.mark("swept", *P(angle(11.0), 14.7, stair_y(angle(11.0)) + .7))
    k.mark("landing", *P(97, 14.5, .4))
    k.mark("late", *P(angle(8.4), 14.9, stair_y(angle(8.4)) + 1.0))
    for i in range(9):
        s = .4 + i * (N.LONG - .9) / 8
        k.mark(f"up{i}", *P(angle(s), 14.75, stair_y(angle(s)) + .2))
    return k, (8.0, 9.8, 10.6), (8.3, 27.4, 5.9), 24.8


def stretch(front, people, wet):
    """The middle of the stair from over the pool, close."""
    k = Kit()
    room(k, (45, 0, 90), False)
    stair(k)
    shells(k)
    if front is not None:
        wave(k, front)
    trickles(k, *wet)
    people(k)
    return k, P(50, 4.4, 8.6), P(45.4, 15.0, 2.30), 47


def go():
    def people(k):
        out(k, 7.9, 14.8, "ivory", "run", -25)
        out(k, 7.15, 13.9, "slate", "run", -20)
        out(k, 11.4, 14.5, "slate", "run", 22)
        inside(k, 2, "ivory", 0, "run", -30)
        for i, (s, r, up) in enumerate(((7.95, 14.8, 1.25), (8.45, 15.0, 1.42), (8.95, 15.3, 1.35), (9.35, 15.4, 1.0))):
            k.mark(f"to{i}", *P(angle(s), r, stair_y(angle(s)) + up))
    return stretch(None, people, (4.0, 15.0, 16, 11, "hot2"))


def hide():
    def people(k):
        inside(k, 3, "ivory", -.30)
        inside(k, 3, "slate", .30)
        inside(k, 4, "slate", .05)
        inside(k, 2, "ivory", .05)
        k.mark("wave", *P(angle(13.0), 15.4, stair_y(angle(13.0)) + .6))
        k.mark("in", *P(angle(9.5), side_of(3), stair_y(angle(9.5)) + 1.0))
    return stretch(12.9, people, (4.0, 12.0, 8, 13))


def late():
    def people(k):
        inside(k, 3, "slate", .02)
        inside(k, 4, "ivory", .02)
        inside(k, 2, "ivory", -.28)
        inside(k, 2, "slate", .34, "shove", 80)
        out(k, 8.15, 14.1, "ivory", "fall", 170, (-62, 20), .42)
        k.mark("gone", *P(angle(8.1), 14.1, stair_y(angle(8.1)) + .9))
        for i in range(3):
            k.mark(f"down{i}", *P(angle(7.5 - i * .85), 15.5, stair_y(angle(7.5 - i * .85)) + .75))
    return stretch(7.9, people, (4.0, 7.0, 5, 13))


# ---------------------------------------------------------------- idea B: footholds in wax that never stops
def stones():
    k = Kit()
    room(k, (45, 0, 90), False)
    stair(k)
    rows = []
    for i in range(150):
        s = .3 + (N.LONG - .5) * i / 149
        a = angle(s)
        rows.append([P(a, 13.08 + (wall_at(a) - 13.1) * j / 24, stair_y(a) + .17 + .025 * math.sin(s * 5 + j * .7) * math.sin(j * 1.3)) for j in range(25)])
    grid(k, "hot", rows)
    trickles(k, .4, N.LONG - .4, 46, 21, "hot2", .215, (.03, .10))
    for i in range(1, N.STONES + 1):
        a = angle(i * N.STONE_GAP)
        r = wall_at(a) - 1.15 if i % 2 else 13.95
        T = on(a, r)
        k.lathe("brass", [(.62, -.4), (.62, .30), (.55, .36), (.001, .36)], T, 32)
        k.ring("gold", .60, .05, T @ at(0, 0, .32), 32, 6)
        k.star("gold", .34, T @ at(0, 0, .37) @ turn("X", -90), 5, .02)
    def stand(i, team, pose="stand", yaw=0, up=.37):
        a = angle(i * N.STONE_GAP)
        pawn(k, 0, 0, up, yaw, pose, team, T=on(a, wall_at(a) - 1.15 if i % 2 else 13.95))
    stand(3, "slate")
    stand(5, "ivory", "stand", 20)
    out(k, 9.5, 14.8, "slate", "hop", -30, up=.75)
    out(k, 6.9, 14.9, "ivory", "fall", 175, (-68, 12), .30)
    k.mark("stone", *P(angle(5 * N.STONE_GAP), wall_at(angle(5 * N.STONE_GAP)) - 1.15, stair_y(angle(5 * N.STONE_GAP)) + .4))
    return k, P(50, 4.0, 6.4), P(47.5, 15.0, 2.6), 31


# ---------------------------------------------------------------- idea C: shells that fill and tip
def bowl(k, T, tilt=0.0, fill=.6):
    """A scallop for a basin, held out from the wall (+x) on a gilt arm; tilt: how far it has gone over, to the pool."""
    k.tube("gold", (1.5, 0, -.9), (.1, 0, -.62), .10, None, T, 10)
    k.ball("gold", (.05, 0, -.62), .16, T, n=12, k=8)
    B = T @ turn("Y", -tilt)
    n, m, ribs = 72, 9, 12
    def spot(i, j, low=0.0):
        phi, u = 2 * math.pi * i / n, j / m
        q = 1.28 * u * (1 + .045 * math.cos(ribs * phi) * u)
        return (q * math.cos(phi), q * math.sin(phi), -.62 * (1 - u ** 2.2) + low)
    for low in (0.0, -.07):
        for i in range(n):
            v = [tuple(B @ V.Vector(spot(c, j, low))) for c in (i, i + 1) for j in range(m + 1)]
            w = m + 1
            k.put("shell" if math.cos(ribs * 2 * math.pi * (i + .5) / n) > -.15 else "shell2", v, [(j, j + 1, w + j + 1, w + j) for j in range(m)])
    for i in range(n):
        k.tube("gold", V.Vector(spot(i, m, -.03)), V.Vector(spot(i + 1, m, -.03)), .045, None, B, 6)
    if tilt < 20:
        u = max(.15, 1 - fill) if fill < 1 else .02
        k.disc("water", 1.28 * (1 - u) ** (1 / 2.2) if fill < 1 else 1.24, B @ at(0, 0, -.62 * u - .01), 40)


def pour(k, a, b, wide, seed=1):
    """Water falling from a to b."""
    rng = random.Random(seed)
    a, b = V.Vector(a), V.Vector(b)
    side = (b - a).cross(V.Vector((0, 0, 1)))
    side = side.normalized() if side.length > .05 else V.Vector((1, 0, 0))
    for strand in range(7):
        off, w = (strand - 3) / 3 * wide, rng.uniform(.05, .13)
        rows = []
        for i in range(16):
            u = i / 15
            p = a + (b - a) * u + side * off * (1 - .25 * u)
            p.z = a.z + (b.z - a.z) * (.25 * u + .75 * u * u)
            rows.append([tuple(p - side * w), tuple(p + side * w)])
        grid(k, "water" if strand % 3 else "foam", rows)


def bowls():
    k = Kit()
    room(k, (45, 0, 90), False)
    where = []
    for i in range(1, N.BOWLS + 1):
        s = i * N.LONG / (N.BOWLS + 1)
        a = angle(s)
        where.append((a, wall_at(a) - 1.75, stair_y(a) + .5))
    tilts, fills = [0, 0, 0, 58, 0, 0, 0, 30], [.35, .75, 1, 0, .4, .85, 1, 0]
    for i, (a, r, z) in enumerate(where):
        T = at(*P(a, r, z)) @ turn("Z", 90 - a)
        bowl(k, T, tilts[i], fills[i])
    for i, (a, r, z) in enumerate(where):                       # a gilt spout in the wall over each
        S = at(*P(a, wall_at(a), z + 2.6)) @ turn("Z", 90 - a)
        k.tube("gold", (.1, 0, 0), (-.5, 0, .05), .22, .17, S, 14)
        k.ring("gold", .30, .07, S @ at(-.02, 0, 0) @ turn("Y", 90), 20, 6)
        if tilts[i] == 0:
            pour(k, tuple(S @ V.Vector((-.5, 0, .02))), P(a, r + .25, z - .1), .10, i)
    a, r, z = where[3]
    b, q, y = where[2]
    lip = P(a, r - 1.0, z - .55)
    pour(k, lip, P(b - 1.5, q - .1, y - .05), .55, 40)
    def stand(i, team, pose="stand", yaw=0, up=-.25):
        a, r, z = where[i]
        pawn(k, 0, 0, up, yaw, pose, team, T=at(*P(a, r, z)) @ turn("Z", 90 - a))
    stand(2, "slate")
    stand(5, "ivory", "stand", 10)
    mid = P((a + b) / 2 - 1, (r + q) / 2 - .8, (z + y) / 2 + .2)
    pawn(k, 0, 0, 0, 200, "fall", "ivory", (-70, 30), at(*mid))
    aa, rr, zz = where[4]
    pawn(k, 0, 0, .75, 0, "hop", "slate", T=at(*P((aa + where[5][0]) / 2, 14.6, (zz + where[5][2]) / 2)) @ turn("Z", 90 - aa))
    k.mark("tipped", *P(a, r - .6, z + .1))
    k.mark("full", *P(*where[6]))
    return k, P(52, 2.0, 5.4), P(46.0, 15.0, 3.7), 31


V.SCENES.clear()
V.SCENES.update(wave=whole, go=go, hide=hide, late=late, stones=stones, bowls=bowls)

if __name__ == "__main__":
    for one in V.WANT or list(V.SCENES):
        V.render(one)

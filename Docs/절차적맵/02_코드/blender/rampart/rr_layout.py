"""The rooks' rampart walk (Early 1-5, 룩 성벽길): the level's numbers and grey-box shapes.

Transcribed by hand from Assets/Scripts/PawnRush/RookRampartBuilder.cs and .Devices.cs on origin/main 9971d1c6 (R866, the
plan 1.5 times as big). The C# is the reference: when the game changes, change this file to match, never the other way.
No bpy here, so any tool can import it.

Frame (the game's): x east, y up, z north, metres; entry (0, 0, 0) on the glacis, exit (0, GATE_Y, KEEP_Z).

shapes() returns a list of dicts for a drawer:
  box   c (x, y, z) centre, size (along, up, depth), dir (dx, dz) = the box's "along" axis on the ground (depth is to its left)
        optional tilt (degrees about the along axis, the top leaning toward +depth)
  cyl   c, axis 'y' or 'x', d, length
  cone  base (x, y, z), d, h
  ball  c, d
  slab  a, b (two points), width, thick (a plank from a to b, its width across, level)
  ramp  x0, x1, z0, z1, y0, y1 (rises along z)
each with name, mat (a key of MATS) and tag: 'wall' structure, 'ground', 'device' (touches play: sizes are sacred),
'way' (carpet and arrows), 'figure'.
"""
import math

K = 1.5
W1, W2, W3, GATE_Y = 6.0, 14.0, 22.0, 30.0
BOARD_Y, DITCH_Y, BAILEY_Y = W2, -6.0, 14.0
SPUR_X = 46.0 * K
PARAPET, MERLON_H, SILL_H, MERLON_L, PITCH, WALL_T = 1.5, 2.4, 1.1, 2.4, 4.0, 10.5


def P(x, z):
    return (x * K, z * K)


# Each wall by its outer face, west to east, as (x, z); it is WALL_T thick, inward (north) of that line.
WALL1 = [P(-44, 25), P(-24, 11), P(24, 11), P(44, 25)]
WALL2W = [P(-44, 51), P(-11.6, 46)]
WALL2E = [P(11.6, 38), P(44, 47)]
WALL3W = [P(-42, 64), P(-10, 70)]
WALL3E = [P(10, 70), P(42, 64)]
# Round towers: x, z, radius, top.
TOWERS = [(-44 * K, 28 * K, 5 * K, W1 + 6), (-24 * K, 14.5 * K, 4.2 * K, W1 + 5), (24 * K, 14.5 * K, 4.2 * K, W1 + 5),
          (44 * K, 28 * K, 5 * K, W1 + 6), (-44 * K, 54 * K, 5 * K, W2 + 6), (44 * K, 50 * K, 5 * K, W2 + 6),
          (-42 * K, 67 * K, 5 * K, W3 + 6), (42 * K, 67 * K, 5 * K, W3 + 6)]


def on_line(p, q, x):
    return p[1] + (q[1] - p[1]) * (x - p[0]) / (q[0] - p[0])


def wall2_face(x):
    return on_line(WALL2E[0], WALL2E[1], x) if x > 0 else on_line(WALL2W[0], WALL2W[1], x)


def wall2_inner(x):
    return wall2_face(x) + WALL_T


def wall3_face(x):
    return on_line(WALL3W[0], WALL3W[1], x) if x < 0 else on_line(WALL3E[0], WALL3E[1], x)


# 1. the siege ladders
FACE1, MOUND, MOUND_DEPTH, MOUND_X0, MOUND_X1 = 11 * K, 1.5, 9.0, -30.0, -2.0
LEAN = 75.0
LADDERS = [-26.0, -22.0, -18.0, -14.0, -10.0, -6.0]
LADDER_CLIMB, LADDER_W, DEFENDER_Z = W1 + SILL_H - MOUND, 0.6, FACE1 + PARAPET + 1.5
LADDER_L = LADDER_CLIMB / math.sin(math.radians(LEAN)) + 0.6
LADDER_FOOT_Z = FACE1 - LADDER_L * math.cos(math.radians(LEAN)) + 0.1
# 2. the murder holes over the outer gate
GATE_X0, GATE_X1, HOLE, HOLES_Z0, HOLES_X, HOLES_Z = 0.0, 10 * K, 3.0, FACE1 + PARAPET, 5, 3
# 3. the siege towers
SIEGE_X = [21.0, 28.5]
SIEGE_W, SIEGE_Z0, BRIDGE_L = 6.0, FACE1 + WALL_T + 3.0, 3.6
FLOOR_STEP = (W2 + SILL_H - W1) / 3.0
FLOORS = [W1, W1 + FLOOR_STEP, W1 + 2 * FLOOR_STEP, W2 + SILL_H]
# 4. the drill square on the great tower
BOARD_N, SQUARE = 9, 2.4 * K
BOARD_X0, BOARD_Z0 = -BOARD_N * SQUARE * 0.5, 36.2 * K
TOWER_X0, TOWER_X1, TOWER_Z0, TOWER_Z1 = -11.6 * K, 11.6 * K, 35.4 * K, 58.6 * K
ENTRY_Z, EXIT_Z = BOARD_Z0 + 2.5 * SQUARE, BOARD_Z0 + 5.5 * SQUARE
DRILL_FILE, DRILL_INDEX = [True, False, True, False], [2, 3, 6, 6]
# 5. the cranes over the ditch
ROOK_CRANE_X, KNIGHT_CRANE_X, CROWN_R, ROOK_BODY, BEAM_Y = -30 * K, -24.5 * K, 2.5 * K, 7.0, W3 + 8.5
RC_LOW_Z = wall2_inner(ROOK_CRANE_X) + CROWN_R + 0.15
RC_HIGH_Z = wall3_face(ROOK_CRANE_X) - CROWN_R - 0.15
KNIGHT_H, KNIGHT_R, KNIGHT_LOW_Y = 6.0, 1.6, W2 - 2.4
KN_LOW_Z = wall2_inner(KNIGHT_CRANE_X) + 2.4
KN_HIGH_Z = wall3_face(KNIGHT_CRANE_X) + PARAPET + 2.0
DOOR_X0, DOOR_X1 = -33.25 * K, -21.25 * K
# 6. the inner gatehouse and the king's banner
GATEH_X0, GATEH_X1, GATEH_Z0, GATEH_Z1, GATE_TOWER_X, GATE_TOWER_R = -10 * K, 10 * K, 70 * K, 82 * K, 6.5 * K, 4 * K
BANNER_Z0, BANNER_W = 72.2 * K, 3.6 * K
BANNER_Z1 = BANNER_Z0 + BANNER_W
LEDGE_Y, LEDGE_DEPTH, LEDGE_Z0, LEDGE_Z1 = (W3 + GATE_Y) * 0.5, 1.2, BANNER_Z0 - 0.3, GATEH_Z1 - 0.5
KEEP_Z, BRIDGE_X = 98 * K, 3.0

# The curtain walls as the game lays them: (name, p, q, bottom, walk). p -> q is the outer face, the wall to its left.
CURTAINS = []


def _norm(d):
    l = math.hypot(d[0], d[1])
    return (d[0] / l, d[1] / l), l


def _past(p, q, metres):
    d, _ = _norm((q[0] - p[0], q[1] - p[1]))
    return (q[0] + d[0] * metres, q[1] + d[1] * metres)


def shapes():
    S = []

    def box(name, c, size, mat, tag, dir=(1.0, 0.0), tilt=0.0):
        S.append(dict(kind='box', name=name, c=tuple(c), size=tuple(size), dir=dir, tilt=tilt, mat=mat, tag=tag))

    def mm(name, lo, hi, mat, tag):
        box(name, [(lo[i] + hi[i]) * 0.5 for i in range(3)], [hi[i] - lo[i] for i in range(3)], mat, tag)

    def cyl(name, c, axis, d, length, mat, tag):
        S.append(dict(kind='cyl', name=name, c=tuple(c), axis=axis, d=d, length=length, mat=mat, tag=tag))

    def cone(name, base, d, h, mat, tag):
        S.append(dict(kind='cone', name=name, base=tuple(base), d=d, h=h, mat=mat, tag=tag))

    def ball(name, c, d, mat, tag):
        S.append(dict(kind='ball', name=name, c=tuple(c), d=d, mat=mat, tag=tag))

    def slab(name, a, b, width, thick, mat, tag):
        S.append(dict(kind='slab', name=name, a=tuple(a), b=tuple(b), width=width, thick=thick, mat=mat, tag=tag))

    def person(name, feet, mat='figure'):
        cyl(name + ' body', (feet[0], feet[1] + 0.45, feet[2]), 'y', 0.5, 0.9, mat, 'figure')
        ball(name + ' head', (feet[0], feet[1] + 1.08, feet[2]), 0.38, mat, 'figure')

    def yaw_dir(deg):                      # the "along" axis of a box turned `deg` about y (the game's Euler y)
        a = math.radians(deg)
        return (math.cos(a), -math.sin(a))

    def crown(name, top, radius, count, mat='stone'):
        for k in range(count):
            a = math.radians(k * 360.0 / count)
            c = (top[0] + math.sin(a) * (radius - 0.5), top[1] + 0.6, top[2] + math.cos(a) * (radius - 0.5))
            box(name + ' merlon', c, (radius * 2 * math.sin(math.pi / count) * 0.55, 1.2, 1.0), mat, 'wall', dir=yaw_dir(math.degrees(a)))

    def curtain(name, p, q, bottom, walk, first, is_open=None, no_sill=None):
        d, length = _norm((q[0] - p[0], q[1] - p[1]))
        n = (-d[1], d[0])
        CURTAINS.append(dict(name=name, p=p, q=q, bottom=bottom, walk=walk, first=first, no_sill=no_sill))

        def at(s, inward, y):
            return (p[0] + d[0] * s + n[0] * inward, y, p[1] + d[1] * s + n[1] * inward)
        box(name, at(length * 0.5, WALL_T * 0.5, (bottom + walk) * 0.5), (length, walk - bottom, WALL_T), 'stone', 'wall', dir=d)
        box(name + ' walk', at(length * 0.5, (PARAPET + WALL_T) * 0.5, walk + 0.01), (length, 0.02, WALL_T - PARAPET), 'walk', 'wall', dir=d)
        a = c = length
        if no_sill:
            a = min(max((no_sill[0] - p[0]) / d[0], 0.0), length)
            c = min(max((no_sill[1] - p[0]) / d[0], 0.0), length)
            a, c = min(a, c), max(a, c)

        def sill(s0, s1):
            if s1 - s0 < 0.05:
                return
            box(name + ' sill', at((s0 + s1) * 0.5, PARAPET * 0.5, walk + SILL_H * 0.5), (s1 - s0, SILL_H, PARAPET), 'stone', 'wall', dir=d)
        sill(0.0, a)
        if c < length:
            sill(c, length)
        s = first
        while s <= length - MERLON_L * 0.5 + 0.01:
            mid = (p[0] + d[0] * s, p[1] + d[1] * s)
            if not (is_open and is_open(mid)) and (s < a or s > c):
                box(name + ' merlon', at(s, PARAPET * 0.5, walk + (SILL_H + MERLON_H) * 0.5), (MERLON_L, MERLON_H - SILL_H, PARAPET), 'stone', 'wall', dir=d)
            s += PITCH

    def along(name, p, q, in0, in1, y0, y1, mat, tag):
        d, length = _norm((q[0] - p[0], q[1] - p[1]))
        n = (-d[1], d[0])
        m = ((p[0] + q[0]) * 0.5 + n[0] * (in0 + in1) * 0.5, (p[1] + q[1]) * 0.5 + n[1] * (in0 + in1) * 0.5)
        box(name, (m[0], (y0 + y1) * 0.5, m[1]), (length, y1 - y0, in1 - in0), mat, tag, dir=d)

    # ------------------------------------------------------------------ the ground
    z0 = -12 * K
    box('glacis and lower ward', (0, -0.5, (z0 + TOWER_Z0) * 0.5), (2 * SPUR_X, 1, TOWER_Z0 - z0), 'grass', 'ground')
    for seg in (WALL2W, WALL2E):
        along('lower ward by the middle wall', seg[0], seg[1], -21.0, 0.0, -1.0, 0.0, 'grass', 'ground')
    box('ditch floor', (0, DITCH_Y - 0.5, 58 * K), (2 * SPUR_X, 1, 28 * K), 'rock', 'ground')
    box('inner bailey', (0, BAILEY_Y - 0.5, (70 * K + 102 * K) * 0.5), (2 * SPUR_X, 1, 32 * K), 'grass', 'ground')
    for s in (-1, 1):
        box('cliff', (s * (SPUR_X + 0.75), -18, 45 * K), (1.5, 36, 118 * K), 'rock', 'ground')

    # ------------------------------------------------------------------ the curtain walls
    curtain('outer wall W wing', WALL1[0], WALL1[1], -1.0, W1, 2.0)
    curtain('outer wall W', WALL1[1], (GATE_X0, FACE1), -1.0, W1, 0.0)
    curtain('outer wall E', (GATE_X1, FACE1), WALL1[2], -1.0, W1, 1.0)
    curtain('outer wall E wing', WALL1[2], WALL1[3], -1.0, W1, 2.0)
    mm('outer gate', (GATE_X0, 0, 3 * K), (GATE_X1, W1 + MERLON_H, FACE1), 'stone', 'wall')
    x = GATE_X0 + 2.5
    while x < GATE_X1 - 2.0:
        box('portcullis bar', (x, 2.4, 3 * K - 0.05), (0.16, 4.8, 0.16), 'iron', 'wall')
        x += 1.1
    curtain('middle wall W', WALL2W[0], WALL2W[1], DITCH_Y, W2, 2.0)
    curtain('middle wall E', WALL2E[0], WALL2E[1], DITCH_Y, W2, 2.0, is_open=lambda c: c[0] < SIEGE_X[1] + 2.4)
    curtain('inner wall W', WALL3W[0], _past(WALL3W[0], WALL3W[1], 2.5), DITCH_Y, W3, 2.0,
            is_open=lambda c: DOOR_X0 - 1.2 < c[0] < DOOR_X1 + 1.2, no_sill=(DOOR_X0, DOOR_X1))
    curtain('inner wall E', _past(WALL3E[1], WALL3E[0], 2.5), WALL3E[1], DITCH_Y, W3, 2.0 + 2.5)

    for (tx, tz, tr, top) in TOWERS:
        bottom = DITCH_Y if tz > 45 * K else -1.0
        cyl('round tower', (tx, (bottom + top) * 0.5, tz), 'y', 2 * tr, top - bottom, 'stone', 'wall')
        crown('round tower', (tx, top, tz), tr, 10)

    # ------------------------------------------------------------------ the great tower, the inner gatehouse, the keep
    mm('great tower', (TOWER_X0, DITCH_Y, TOWER_Z0), (TOWER_X1, BOARD_Y, TOWER_Z1), 'stone', 'wall')
    rim, gap = BOARD_X0 - TOWER_X0, SQUARE * 0.5

    def rail(name, x0, x1, z0_, z1_):
        mm(name, (x0, BOARD_Y, z0_), (x1, BOARD_Y + 1.4, z1_), 'stone', 'wall')
    rail('great tower parapet S', TOWER_X0, TOWER_X1, TOWER_Z0, TOWER_Z0 + rim)
    rail('great tower parapet N', TOWER_X0, TOWER_X1, TOWER_Z1 - rim, TOWER_Z1)
    rail('great tower parapet E1', TOWER_X1 - rim, TOWER_X1, TOWER_Z0 + rim, ENTRY_Z - gap)
    rail('great tower parapet E2', TOWER_X1 - rim, TOWER_X1, ENTRY_Z + gap, TOWER_Z1 - rim)
    rail('great tower parapet W1', TOWER_X0, TOWER_X0 + rim, TOWER_Z0 + rim, EXIT_Z - gap)
    rail('great tower parapet W2', TOWER_X0, TOWER_X0 + rim, EXIT_Z + gap, TOWER_Z1 - rim)
    for c in range(BOARD_N):
        for r in range(BOARD_N):
            box('board square', (BOARD_X0 + (c + 0.5) * SQUARE, BOARD_Y + 0.006, BOARD_Z0 + (r + 0.5) * SQUARE), (SQUARE, 0.012, SQUARE),
                'sq_dark' if (c + r) % 2 == 0 else 'sq_light', 'device')

    mm('inner gatehouse', (GATEH_X0, DITCH_Y, GATEH_Z0), (GATEH_X1, GATE_Y, GATEH_Z1), 'stone', 'wall')
    box('inner gatehouse roof', (0, GATE_Y + 0.01, (GATEH_Z0 + GATEH_Z1) * 0.5), (GATEH_X1 - GATEH_X0, 0.02, GATEH_Z1 - GATEH_Z0), 'walk', 'wall')

    def edge(name, p, q, is_open):
        d, length = _norm((q[0] - p[0], q[1] - p[1]))
        n = (-d[1], d[0])
        run = None                          # (kind, s0, s1): half-metre pieces of one kind joined into a run
        runs = []
        s = 0.5
        while s < length - 0.4:
            mid = (p[0] + d[0] * (s + 0.25) + n[0] * PARAPET * 0.5, p[1] + d[1] * (s + 0.25) + n[1] * PARAPET * 0.5)
            kind = None if is_open(mid) else ('m' if (s % PITCH) < MERLON_L - 0.01 else 's')
            if run and run[0] == kind:
                run[2] = s + 0.5
            else:
                if run and run[0]:
                    runs.append(run)
                run = [kind, s, s + 0.5]
            s += 0.5
        if run and run[0]:
            runs.append(run)
        for kind, s0, s1 in runs:
            h = MERLON_H if kind == 'm' else SILL_H
            m = (p[0] + d[0] * (s0 + s1) * 0.5 + n[0] * PARAPET * 0.5, p[1] + d[1] * (s0 + s1) * 0.5 + n[1] * PARAPET * 0.5)
            box(name, (m[0], GATE_Y + h * 0.5, m[1]), (s1 - s0, h, PARAPET), 'stone', 'wall', dir=d)
    edge('gatehouse parapet W', (GATEH_X0, GATEH_Z1), (GATEH_X0, GATEH_Z0), lambda c: BANNER_Z0 - 0.4 < c[1] < BANNER_Z1 + 0.4)
    edge('gatehouse parapet S', (GATEH_X0, GATEH_Z0), (GATEH_X1, GATEH_Z0), lambda c: False)
    edge('gatehouse parapet E', (GATEH_X1, GATEH_Z0), (GATEH_X1, GATEH_Z1), lambda c: False)
    edge('gatehouse parapet N', (GATEH_X1, GATEH_Z1), (GATEH_X0, GATEH_Z1), lambda c: abs(c[0]) < BRIDGE_X + 0.4)
    for s in (-1, 1):
        cyl('gatehouse tower', (s * GATE_TOWER_X, (DITCH_Y + GATE_Y + 3.5) * 0.5, GATEH_Z0), 'y', 2 * GATE_TOWER_R, GATE_Y + 3.5 - DITCH_Y, 'stone', 'wall')
        crown('gatehouse tower', (s * GATE_TOWER_X, GATE_Y + 3.5, GATEH_Z0), GATE_TOWER_R, 10)
        cone('gatehouse tower roof', (s * GATE_TOWER_X, GATE_Y + 4.7, GATEH_Z0), 2 * GATE_TOWER_R + 0.6, 6.0, 'roof', 'wall')

    mm('keep bridge', (-BRIDGE_X, GATE_Y - 1.5, GATEH_Z1), (BRIDGE_X, GATE_Y, KEEP_Z), 'walk', 'wall')
    for s in (-1, 1):
        mm('keep bridge rail', (s * BRIDGE_X - (0.0 if s > 0 else 0.3), GATE_Y, GATEH_Z1), (s * BRIDGE_X + (0.3 if s > 0 else 0.0), GATE_Y + 1.2, KEEP_Z), 'stone', 'wall')
        z = GATEH_Z1 + 6.0
        while z < KEEP_Z - 3.0:
            box('keep bridge pier', (s * (BRIDGE_X - 0.9), (BAILEY_Y + GATE_Y - 1.5) * 0.5, z), (1.8, GATE_Y - 1.5 - BAILEY_Y, 2.4), 'stone', 'wall')
            z += 9.0
    mm('keep W', (-21, BAILEY_Y, KEEP_Z), (-BRIDGE_X, GATE_Y + 14, KEEP_Z + 3), 'stone', 'wall')
    mm('keep E', (BRIDGE_X, BAILEY_Y, KEEP_Z), (21, GATE_Y + 14, KEEP_Z + 3), 'stone', 'wall')
    mm('keep door lintel', (-BRIDGE_X, GATE_Y + 5, KEEP_Z), (BRIDGE_X, GATE_Y + 14, KEEP_Z + 3), 'stone', 'wall')
    mm('keep under the door', (-BRIDGE_X, BAILEY_Y, KEEP_Z), (BRIDGE_X, GATE_Y - 1.5, KEEP_Z + 3), 'stone', 'wall')

    # ------------------------------------------------------------------ 1. the siege ladders and their defenders
    mz = FACE1 - MOUND_DEPTH
    box('siege mound', ((MOUND_X0 + MOUND_X1) * 0.5, MOUND * 0.5 - 0.5, (mz + FACE1) * 0.5), (MOUND_X1 - MOUND_X0, MOUND + 1, MOUND_DEPTH), 'earth', 'device')
    S.append(dict(kind='ramp', name='siege mound ramp', x0=MOUND_X0, x1=MOUND_X1, z0=mz - 5, z1=mz, y0=0.0, y1=MOUND, mat='earth', tag='device'))
    ca, sa = math.cos(math.radians(LEAN)), math.sin(math.radians(LEAN))
    for i, lx in enumerate(LADDERS):
        foot = (lx, MOUND, LADDER_FOOT_Z)
        top = (lx, MOUND + LADDER_L * sa, LADDER_FOOT_Z + LADDER_L * ca)
        slab('siege ladder face', foot, top, LADDER_W, 0.12, 'ladder', 'device')
        for s in (-1, 1):
            slab('siege ladder rail', (lx + s * 0.26, foot[1], foot[2] - 0.08), (lx + s * 0.26, top[1], top[2] - 0.08), 0.1, 0.1, 'wood', 'device')
        person('ladder crew', (lx - 0.5, MOUND, LADDER_FOOT_Z + 0.55))
        person('ladder crew', (lx + 0.5, MOUND, LADDER_FOOT_Z + 0.85))
    for dd in range(2):
        r = (LADDERS[3 * dd], W1, DEFENDER_Z)
        cyl('rook defender body', (r[0], r[1] + 1.05, r[2]), 'y', 1.5, 2.1, 'defender', 'device')
        cyl('rook defender crown', (r[0], r[1] + 2.3, r[2]), 'y', 1.75, 0.4, 'defender', 'device')
        for k in range(4):
            a = math.radians(45 + k * 90)
            box('rook defender merlon', (r[0] + math.sin(a) * 0.65, r[1] + 2.65, r[2] + math.cos(a) * 0.65), (0.45, 0.32, 0.32), 'defender', 'device',
                dir=yaw_dir(45 + k * 90))

    # ------------------------------------------------------------------ 2. the murder holes
    mm('outer gate parapet', (GATE_X0, 0, FACE1), (GATE_X1, W1 + SILL_H, HOLES_Z0), 'stone', 'wall')
    x = GATE_X0
    while x < GATE_X1 - 1.0:
        mm('outer gate merlon', (x - MERLON_L * 0.5, W1 + SILL_H, FACE1), (x + MERLON_L * 0.5, W1 + MERLON_H, HOLES_Z0), 'stone', 'wall')
        x += PITCH
    for i in range(HOLES_X):
        for j in range(HOLES_Z):
            x0_, z0_ = GATE_X0 + i * HOLE, HOLES_Z0 + j * HOLE
            box('trapdoor lid', (x0_ + HOLE * 0.5, W1 - 0.02, z0_ + HOLE * 0.5), (HOLE - 0.08, 0.05, HOLE - 0.08),
                'sq_light' if (i + j) % 2 == 0 else 'sq_dark', 'device')

    # ------------------------------------------------------------------ 3. the siege towers (at their start, by the outer wall)
    for k, sx in enumerate(SIEGE_X):
        h, top = SIEGE_W * 0.5, FLOORS[-1]
        o = (sx, 0.0, SIEGE_Z0)

        def tslab(x0_, x1_, z0_, z1_, y):
            box('siege tower floor', (o[0] + (x0_ + x1_) * 0.5, y - 0.1, o[2] + (z0_ + z1_) * 0.5), (x1_ - x0_, 0.2, z1_ - z0_), 'tower_floor', 'device')
        ladder_x = [-1.5, 1.5, -1.5]
        for f, fy in enumerate(FLOORS):
            if f == 0:
                tslab(-h, h, -h, h, fy)
                continue
            hx = ladder_x[f - 1]
            tslab(-h, h, -h, -2.6, fy)
            tslab(-h, h, -1.0, h, fy)
            tslab(-h, hx - 0.65, -2.6, -1.0, fy)
            tslab(hx + 0.65, h, -2.6, -1.0, fy)
        for l in range(3):
            rise = FLOORS[l + 1] - FLOORS[l] + 0.5
            lean = 0.6 * rise / (FLOORS[l + 1] - FLOORS[l])
            slab('siege tower ladder', (o[0] + ladder_x[l], FLOORS[l], o[2] - 1.8), (o[0] + ladder_x[l], FLOORS[l] + rise, o[2] - 1.8 + lean), LADDER_W, 0.12, 'ladder', 'device')
        hide_top = top + 2.1
        box('siege tower hide W', (o[0] - h - 0.08, (1.2 + hide_top) * 0.5, o[2]), (0.16, hide_top - 1.2, SIEGE_W), 'hide', 'device')
        box('siege tower hide E', (o[0] + h + 0.08, (1.2 + hide_top) * 0.5, o[2]), (0.16, hide_top - 1.2, SIEGE_W), 'hide', 'device')
        box('siege tower hide front', (o[0], (1.2 + top) * 0.5, o[2] + h + 0.08), (SIEGE_W + 0.32, top - 1.2, 0.16), 'hide', 'device')
        box('siege tower roof', (o[0], hide_top, o[2] - 0.2), (SIEGE_W + 0.5, 0.25, SIEGE_W + 0.1), 'wood', 'device')
        for ex in (-1, 1):
            for ez in (-1, 1):
                box('siege tower post', (o[0] + ex * (h - 0.15), FLOORS[0] * 0.5 + 0.4, o[2] + ez * (h - 0.15)), (0.3, FLOORS[0] - 0.8, 0.3), 'wood', 'device')
            for ez in (-2, 2):
                cyl('siege tower wheel', (o[0] + ex * (h + 0.2), 0.9, o[2] + ez), 'x', 1.8, 0.3, 'wood', 'device')
        for (px, pz) in ((-1, -0.8), (1, -0.4), (0, 0.6)):
            person('siege tower crew', (o[0] + px, 0, o[2] + pz))
        box('siege tower bridge plank', (sx, top - 0.1, SIEGE_Z0 + h + 0.08 + BRIDGE_L * 0.5), (3.4, 0.2, BRIDGE_L), 'tower_floor', 'device')
        for s in (-2, 2):
            zz0, zz1 = FACE1 + WALL_T, wall2_face(sx)
            box('siege rut', (sx + s, 0.01, (zz0 + zz1) * 0.5), (0.4, 0.02, zz1 - zz0), 'rock', 'ground')

    # ------------------------------------------------------------------ 4. the rooks' drill square
    for nn in range(4):
        file, idx = DRILL_FILE[nn], DRILL_INDEX[nn]
        st = (BOARD_X0 + (idx + 0.5) * SQUARE, BOARD_Z0 + 0.5 * SQUARE) if file else (BOARD_X0 + 0.5 * SQUARE, BOARD_Z0 + (idx + 0.5) * SQUARE)
        span = BOARD_N * SQUARE
        if file:
            box('drill line', (st[0], BOARD_Y + 0.016, BOARD_Z0 + span * 0.5), (SQUARE * 0.3, 0.01, span - 0.6), 'line', 'device')
        else:
            box('drill line', (BOARD_X0 + span * 0.5, BOARD_Y + 0.016, st[1]), (span - 0.6, 0.01, SQUARE * 0.3), 'line', 'device')
        # shown part of the way along its line, so the four do not all sit on the board's edge
        t = (0.15, 0.55, 0.7, 0.3)[nn] * (BOARD_N - 1) * SQUARE
        r = (st[0], BOARD_Y, st[1] + t) if file else (st[0] + t, BOARD_Y, st[1])
        cyl('drill rook body', (r[0], r[1] + 1.6, r[2]), 'y', 2.6, 3.2, 'rook', 'device')
        cyl('drill rook crown', (r[0], r[1] + 3.45, r[2]), 'y', 2.9, 0.5, 'rook', 'device')
        for k in range(6):
            a = math.radians(k * 60)
            box('drill rook merlon', (r[0] + math.sin(a) * 1.1, r[1] + 3.95, r[2] + math.cos(a) * 1.1), (0.6, 0.5, 0.4), 'rook', 'device', dir=yaw_dir(k * 60))

    # ------------------------------------------------------------------ 5. the cranes
    for cx in (ROOK_CRANE_X, KNIGHT_CRANE_X):
        zs, zn = wall2_inner(cx) - 7.5, wall3_face(cx) + 9.4
        for s in (-2.2, 2.2):
            mm('gantry leg S', (cx + s - 0.25, W2, zs - 0.25), (cx + s + 0.25, BEAM_Y, zs + 0.25), 'wood', 'device')
            mm('gantry leg N', (cx + s - 0.25, W3, zn - 0.25), (cx + s + 0.25, BEAM_Y, zn + 0.25), 'wood', 'device')
            box('gantry beam', (cx + s, BEAM_Y + 0.35, (zs + zn) * 0.5), (0.45, 0.7, zn - zs + 1.4), 'wood', 'device')
        for z in (zs, zn):
            box('gantry tie', (cx, BEAM_Y + 0.35, z), (4.9, 0.5, 0.45), 'wood', 'device')
    rk = (ROOK_CRANE_X, W2, RC_LOW_Z)
    cyl('rook crane crown', (rk[0], rk[1] - 0.2, rk[2]), 'y', 2 * CROWN_R, 0.4, 'rook', 'device')
    for k in range(6):
        a = math.radians(30 + k * 60)
        box('rook crane merlon', (rk[0] + math.sin(a) * (CROWN_R - 0.4), rk[1] + 0.6, rk[2] + math.cos(a) * (CROWN_R - 0.4)), (1.5, 1.2, 0.7), 'rook', 'device',
            dir=yaw_dir(30 + k * 60))
    cyl('rook crane body', (rk[0], rk[1] - 0.4 - (ROOK_BODY - 0.4) * 0.5, rk[2]), 'y', 5.0, ROOK_BODY - 0.4, 'rook', 'device')
    box('rook crane trolley', (ROOK_CRANE_X, BEAM_Y - 0.7, RC_LOW_Z), (5.0, 0.7, 2.2), 'iron', 'device')
    for s in (-2.6, 2.6):
        cyl('rook crane chain', (ROOK_CRANE_X + s, (W2 + 1.2 + BEAM_Y - 0.7) * 0.5, RC_LOW_Z), 'y', 0.14, BEAM_Y - 0.7 - W2 - 1.2, 'iron', 'device')
    kn = (KNIGHT_CRANE_X, KNIGHT_LOW_Y, KN_LOW_Z)
    cyl('knight base', (kn[0], kn[1] + 0.4, kn[2]), 'y', 2 * KNIGHT_R, 0.8, 'knight', 'device')
    box('knight body', (kn[0], kn[1] + 1.85, kn[2]), (2.0, 2.1, 2.3), 'knight', 'device')
    box('knight neck', (kn[0], kn[1] + 3.9, kn[2] + 0.35), (1.5, 2.4, 1.5), 'knight', 'device', tilt=18.0)
    box('knight head', (kn[0], kn[1] + 5.1, kn[2] + 1.3), (1.3, 1.2, 2.3), 'knight', 'device', tilt=-12.0)
    for s in (-1, 1):
        box('knight ear', (kn[0] + s * 0.35, kn[1] + 5.85, kn[2] + 0.75), (0.24, 0.55, 0.24), 'knight', 'device')
    box('knight mane', (kn[0], kn[1] + 3.4, kn[2] - 1.3), (1.2, 2.6, 0.4), 'ladder', 'device')
    box('knight crane trolley', (KNIGHT_CRANE_X, BEAM_Y - 0.7, KN_LOW_Z), (5.0, 0.7, 2.2), 'iron', 'device')
    cyl('knight crane cable', (KNIGHT_CRANE_X, (kn[1] + KNIGHT_H + BEAM_Y - 0.7) * 0.5, KN_LOW_Z), 'y', 0.16, BEAM_Y - 0.7 - kn[1] - KNIGHT_H, 'iron', 'device')
    for wx in (ROOK_CRANE_X - 5.0, KNIGHT_CRANE_X + 5.0):
        w = (wx, W3 + 2.1, wall3_face(wx) + 6.5)
        cyl('treadwheel rim', w, 'x', 4.0, 0.8, 'wood', 'device')
        person('treadwheel worker', (w[0], w[1] - 1.95, w[2]))
    cyl('knight landing mark', (KNIGHT_CRANE_X, W3 + 0.015, KN_HIGH_Z), 'y', 2 * KNIGHT_R + 1.2, 0.02, 'mark', 'way')

    # ------------------------------------------------------------------ 6. the king's banner
    mid_z = (BANNER_Z0 + BANNER_Z1) * 0.5
    mm('banner ledge', (GATEH_X0 - LEDGE_DEPTH, LEDGE_Y - 0.3, LEDGE_Z0), (GATEH_X0, LEDGE_Y, LEDGE_Z1), 'stone', 'device')

    def length_of(name, top, length, width):
        box(name + ' cloth', (top[0], top[1] - length * 0.5, top[2]), (0.06, length, width), 'cloth', 'device')
        box(name + ' rod', (top[0], top[1] + 0.05, top[2]), (0.16, 0.16, width + 0.4), 'gold', 'device')
        for e in (-1, 1):
            box(name + ' border', (top[0] - 0.04, top[1] - length * 0.5, top[2] + e * (width * 0.5 - 0.09)), (0.02, length, 0.18), 'gold', 'device')
        box(name + ' hem', (top[0] - 0.04, top[1] - length + 0.1, top[2]), (0.02, 0.2, width), 'gold', 'device')
        box(name + ' crown', (top[0] - 0.045, top[1] - length * 0.5, top[2]), (0.02, length * 0.2, width * 0.3), 'gold', 'device')
    length_of("king's banner lower", (GATEH_X0 - LEDGE_DEPTH - 0.06, LEDGE_Y - 0.05, mid_z), LEDGE_Y - 0.05 - W3 - 0.05, BANNER_W)
    length_of("king's banner upper", (GATEH_X0 - 0.05, GATE_Y, mid_z), GATE_Y - LEDGE_Y - 0.05, BANNER_W)
    for z in (GATEH_Z0 + 11, GATEH_Z0 + 14, GATEH_Z0 + 17):
        cyl('pennant pole', (GATEH_X0 + 3, GATE_Y + 1.8, z), 'y', 0.14, 3.6, 'wood', 'device')
        box('pennant cloth', (GATEH_X0 + 3 - 1.0, GATE_Y + 3.4, z), (2.0, 0.8, 0.05), 'pennant', 'device')

    # ------------------------------------------------------------------ the way (the red carpet and its gold arrows)
    def lay(y, *pts):
        for i in range(1, len(pts)):
            a, b = pts[i - 1], pts[i]
            d, length = _norm((b[0] - a[0], b[1] - a[1]))
            if length < 0.05:
                continue
            box('carpet', ((a[0] + b[0]) * 0.5, y + 0.02, (a[1] + b[1]) * 0.5), (2.0, 0.02, length + 2.0), 'carpet', 'way', dir=(d[1], -d[0]))
            s = 2.0
            while s < length - 0.5:
                at = (a[0] + d[0] * s, a[1] + d[1] * s)
                for e in (-1, 1):
                    ang = math.radians(e * 40.0)
                    f = (d[0] * math.cos(ang) + d[1] * math.sin(ang), -d[0] * math.sin(ang) + d[1] * math.cos(ang))
                    box('arrow', (at[0] - f[0] * 0.45, y + 0.04, at[1] - f[1] * 0.45), (0.2, 0.02, 1.0), 'arrow', 'way', dir=(f[1], -f[0]))
                s += 4.0
    lay(0.0, (0, 1.5), (-8, mz - 6), (-16, mz - 5.5))
    lay(MOUND, (-16, mz + 0.8), (-16, LADDER_FOOT_Z - 1.6))
    lay(W1, (-16, FACE1 + 4), (GATE_X0 - 1, FACE1 + 6))
    lay(W1, (GATE_X1 + 1, FACE1 + 6), (SIEGE_X[0] + 2.5, FACE1 + 6), (SIEGE_X[0] + 2.5, FACE1 + WALL_T - 0.8))
    lay(W2, (SIEGE_X[0] + 2.5, wall2_face(SIEGE_X[0]) + 6), (TOWER_X1 + 0.3, ENTRY_Z))
    lay(W2, (TOWER_X0 - 0.3, EXIT_Z), (ROOK_CRANE_X + 5, wall2_inner(ROOK_CRANE_X) - 3.5))
    lay(W3, (ROOK_CRANE_X + 1.5, wall3_face(ROOK_CRANE_X) + 6), (GATEH_X0 - 3.5, mid_z))
    lay(GATE_Y, (GATEH_X0 + 2, mid_z), (0, GATEH_Z1 - 6), (0, KEEP_Z - 0.5))
    return S


# Where a pawn stands along the way (x, y, z, facing as a compass heading in degrees: 0 north, 90 east), for scale.
PAWNS = [
    (0.0, 0.0, -3.0, 0, 'white'), (-2.2, 0.0, -1.0, 340, 'black'), (-12.0, MOUND, FACE1 - 6.5, 0, 'white'),
    (-10.0, W1, FACE1 + 5.2, 90, 'black'), (17.0, W1, FACE1 + 6.0, 90, 'white'), (23.0, W2, wall2_face(23.0) + 5.5, 290, 'white'),
    (12.0, BOARD_Y, ENTRY_Z, 270, 'black'), (-3.0, BOARD_Y, EXIT_Z - 4.0, 270, 'white'), (-30.0, W2, wall2_face(-30.0) + 5.5, 300, 'white'),
    (-38.0, W3, wall3_face(-38.0) + 5.5, 80, 'black'), (-22.0, W3, wall3_face(-22.0) + 5.5, 80, 'white'), (-4.0, GATE_Y, 114.0, 30, 'white'),
    (0.0, GATE_Y, 132.0, 0, 'black'),
]

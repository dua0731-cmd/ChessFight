# The flag drill yard (깃발 연무뜰, Pawn Rush 1-3, early obstacle course, level design v0.1): the one place its numbers
# are worked out. Section frame: the entry's threshold is the origin, x east, y up, z north (the way in).
#
# The place: the guards' drill yard on the day the colours are reviewed. From the barracks gate the parade ground,
# then a forest of 24 flagpoles (four columns, six rows), the net tower of the recruits' training course, the colour
# bearers' gallery along the forest's west side, a bridge over the forest made of the third row's crossbars, the band's
# gallery along the east side, and the reviewing stand at the north end with the king's flagpole.
# The way (structure C, the user's pick, R1058): across the parade ground, north on the ground through the mast forest,
# up the net tower, south along the west gallery behind the colours, east over the forest on the crossbar bridge (10.5 m
# over the way below), north along the east gallery and through the officers' sabre arches on the stand to the exit.
#
#   python flag_drill_yard_layout.py                 prints the tables (markdown, pasted into the design doc as they are)
#   python flag_drill_yard_layout.py <plan.svg>      also draws the plan, the height along the way and the time budget
#
# The devices (R1061, the user's pick "권하는 짝 + A로"): ① 가 marching drill blocks on flag signals, ② 다 halyard
# ropes in the forest, ③ 마 recruits on the nets, ④ 사 the colour march (the guard rows open only for the colours),
# ⑤ 자 the canting crossbars, ⑥ A the officers' sabre arches (the catch-up stretch). No easy way (the user, 12-09).
# Nothing here is in Unity yet; nobody has run it; the numbers are worked out by hand from the pawn's rules, and the
# waits by walking a pawn through each device's clock (the *_time functions) from every arrival moment of a cycle.
import math
import random
import sys


def ease(k):
    k = max(0.0, min(1.0, k))
    return k * k * (3.0 - 2.0 * k)


def mean_over(period, f, n=240):
    # The mean of f(arrival) over arrivals spread evenly through one period.
    return sum(f(period * k / n) for k in range(n)) / n


# ---------------------------------------------------------------- pawn numbers (RagdollTuning.asset, numbers.md)
RUN, SPRINT, CLIMB_UP, CLIMB_SIDE, STAMINA, ROOK = 2.5, 3.6, 1.2, 0.9, 8.0, 0.7   # ROOK: a rook climbs this much as fast
JUMP_LEDGE, JUMP_AIR = 0.6, 0.69
WALK_SLOPE = 19.5
KNOCK_FALL, MAX_DROP, DOWN = 4.1, 8.0, 1.2         # falls longer than KNOCK_FALL knock a pawn down for DOWN s (DOWN: a guess)
TOP_OUT, TOP_IN = 0.45, 0.63
PAWN_R = 0.35
DT = 0.05
CROWD = 1.12
STAIR_HALL, BANQUET, STABLES = 157.0, 160.0, 163.0     # Knight Stables after its graybox (R1064)
LEAD = 10.0

# ---------------------------------------------------------------- the levels
GROUND = 0.0
NET1_Y, NET2_Y = 4.2, 8.4                          # the net tower's two landings (4.2 m nets)
GAL_N_Y, GAL_S_Y = 9.0, 10.0                       # the west gallery's walk: north end (z 94), south end (z 50)
BRIDGE_Y = 10.5                                    # the crossbar bridge (10.5 m over the ground way below it)
SAFETY_NET_Y = 7.0                                 # the nets under the crossbars, either side
EAST_Y = 11.0                                      # the east (band) gallery
STAND_Y = 12.0                                     # the reviewing stand and the exit

# ---------------------------------------------------------------- the places (x0, x1, z0, z1)
ROOM = (-40.0, 40.0, 0.0, 136.0)
PARADE = (-36.0, 36.0, 6.0, 30.0)                  # the parade ground; barracks arcades at its ends (x +-36..40)
TARGETS = (-40.0, -18.0, 30.0, 44.0)               # butts and weapon racks (2.5 m, filler)
BAND_YARD = (18.0, 40.0, 30.0, 46.0)               # the drum and trumpet platform (2.5 m, filler)
FOREST = (-16.0, 16.0, 34.0, 94.0)                 # the mast forest's floor; x +-12..16 the hoist crews' lanes
CREW_LANES = ((-16.0, -12.0), (12.0, 16.0))        # behind a rail of flag lockers (2.2 m, NoClimbSurface)
MAST_X = [-12.0, -6.0, 6.0, 12.0]
MAST_Z = [40.0, 50.0, 60.0, 70.0, 80.0, 90.0]      # 10 m apart: a 5 m flag on a 16 m pole flies clear of the next
MAST_R, MAST_H = 0.35, 16.0                        # planed poles: NoClimbSurface (no climbing a pole to the bridge)
WEST_GAL = (-26.0, -18.0, 44.0, 94.0)              # 9 -> 10 m; walls NoClimbSurface; its walk on top, parapets 1.2 m
COLOUR_STORE = (-26.0, -18.0, 44.0, 48.0)          # the colours go down a stair here into the store under the walk
NET_TOWER = (-27.0, -15.0, 94.0, 104.0)
LANDING1 = (-19.0, -15.0, 94.0, 104.0)             # at NET1_Y; net 1 hangs on its east face (x -15)
LANDING2 = (-27.0, -19.0, 94.0, 104.0)             # at NET2_Y; net 2 hangs on its east face (x -19); the colour room at its back
NET_Z = (95.0, 103.0)                              # both nets: 8 m wide, three columns
TOWER_YARD = (-15.0, 18.0, 94.0, 106.0)            # the ground between the forest, the tower, the east gallery and the stand
BRIDGE = (-18.0, 18.0, 48.0, 52.0)                 # 4 m deck along the z 50 mast row, the masts through its middle
BRIDGE_MASTS_Z = 50.0
EAST_GAL = (18.0, 26.0, 46.0, 102.0)               # 11 m; the band's gallery, parapets
STAND = (-18.0, 18.0, 106.0, 128.0)                # 12 m; walls NoClimbSurface, rails round the top
SEATS_W, SEATS_E = (-18.0, -5.0, 109.0, 128.0), (5.0, 18.0, 109.0, 128.0)   # officers' seats behind a 2.4 m balustrade
TERRACE = (-12.0, 12.0, 128.0, 136.0)              # behind the stand, to the exit
KINGS_POLE = (-10.0, 132.0, 1.2, 24.0)             # x, z, radius, height (on the terrace, beside the way out)
CLIFFS = [(-40.0, -26.0, 44.0, 136.0), (26.0, 40.0, 46.0, 136.0)]
ENTRY, EXIT = (0.0, GROUND, 0.0), (0.0, STAND_Y, 136.0)

# ---------------------------------------------------------------- ① 가 the marching drill blocks (the parade ground)
# Three lanes of recruits' drill blocks (3 x 3 recruits, 3.6 m square) march across the parade ground east and west, a
# block every 12 m; the columns run on into the barracks arcades at both ends. The drill instructor on his box at the
# ground's west end signals with flags: white - forward march; red, raised 1 s before - about turn: every block turns
# on the spot (0.6 s) and marches back. A pawn crosses a lane in a gap; a block that walks into a pawn knocks it down.
# Between the lanes, 2.4 m strips to stand on.
LANES_Z = [12.0, 18.0, 24.0]
BLOCK, BLOCK_GAP, MARCH = 3.6, 12.0, 2.1           # block size, centre to centre, march speed
LANE_DIR = [1, -1, 1]                              # +1 east on the first leg
ABOUT, ABOUT_WARN, ABOUT_TURN = 10.2, 1.0, 0.6     # an about turn every 10.2 s; the red flag 1 s before (R1071: 2.1 m/s, same 20.16 m legs)
LANE_AT = [0.0, 4.0, 8.0]                          # m along each lane's column at t = 0
INSTRUCTOR = (-33.0, 18.0)


def block_offset(lane, t):
    # How far lane `lane`'s column has moved east at time t (its blocks sit at offset + k * BLOCK_GAP).
    legs = int(t // ABOUT)
    u = t - legs * ABOUT
    d = LANE_DIR[lane] * (1 if legs % 2 == 0 else -1)
    walked = min(u, ABOUT - ABOUT_TURN) * MARCH     # stands still while turning
    start = LANE_AT[lane] + (0.0 if legs % 2 == 0 else LANE_DIR[lane] * (ABOUT - ABOUT_TURN) * MARCH)
    return start + d * walked


def lane_covers(lane, x, t):
    d = (x - block_offset(lane, t)) % BLOCK_GAP
    return min(d, BLOCK_GAP - d) < BLOCK / 2.0 + PAWN_R


def parade_time(a, x=-3.0, z0=7.0, z1=29.0, steer=5.0):
    # A pawn running north from z0 to z1. Before each lane it may run up to `steer` m along the strip (on the slant, so
    # 60 % of the sideways run is lost) to where the lane clears soonest, then crosses it whole; steer=0 runs straight.
    z, t = z0, a
    for lane, lz in enumerate(LANES_Z):
        edge = lz - BLOCK / 2.0 - PAWN_R
        t += (edge - z) / RUN
        cross = (BLOCK + 2 * PAWN_R) / RUN
        best = None
        for k in range(-int(steer * 2), int(steer * 2) + 1):
            dx = k * 0.5
            s = t + abs(dx) / RUN * 0.6
            while any(lane_covers(lane, x + dx, s + j * DT) for j in range(int(cross / DT) + 1)):
                s += DT
            if best is None or s < best[0]:
                best = (s, dx)
        t, x = best[0] + cross, x + best[1]
        z = lz + BLOCK / 2.0 + PAWN_R
    return t + (z1 - z) / RUN - a


PARADE_WAIT = mean_over(2 * ABOUT, parade_time) - (29.0 - 7.0) / RUN
PARADE_STRAIGHT = mean_over(2 * ABOUT, lambda a: parade_time(a, steer=0.0)) - (29.0 - 7.0) / RUN
LANE_P, LANE_COST = 0.06, DOWN + 0.8 + (BLOCK_GAP - BLOCK) / MARCH / 2.0

# ---------------------------------------------------------------- ② 다 the halyards (the mast forest)
# In every row of poles the flags go up aisle by aisle: west (x -12..-6), middle (-6..6, the big colours: a longer
# haul), east (6..12); the next row runs east to west. For a haul two hoisters take the halyard at the block by one pole's
# foot and haul it hand over hand, stepping back to the other pole: the rope crosses the aisle sloping from 0.4 m at the
# block up to 1.0 m at their hands. It is jumped where it is low (0.6 m and under: the third of the aisle by the block,
# which side alternates row by row); it is not jumped where it is high, nor dived under (0.4 m). Slack, it lies flat.
# The crew's "heave!" and the two flags starting up are the warning; whoever stands on the rope as it snaps taut trips.
ROPE_LOW, ROPE_HIGH = 0.4, 1.0
ROPE_JUMPABLE = (JUMP_LEDGE - ROPE_LOW) / (ROPE_HIGH - ROPE_LOW)    # the share of the aisle by the block
HEAVE = 0.6
HAUL = [2.2, 4.4, 2.2]                             # s taut: west, middle, east aisle
ROPE_CYCLE = sum(HAUL) + 3 * HEAVE
ROW_AT = [0.0, 1.5, 3.0, 4.5, 6.0, 7.5]
AISLES = [(-12.0, -6.0), (-6.0, 6.0), (6.0, 12.0)]


def rope_state(row, aisle, t):
    # 0 slack, 1 heave (the warning), 2 taut. Odd rows run east to west.
    order = [0, 1, 2] if row % 2 == 0 else [2, 1, 0]
    u = (t - ROW_AT[row]) % ROPE_CYCLE
    for a in order:
        span = HEAVE + HAUL[a]
        if u < span:
            if a != aisle:
                return 0
            return 1 if u < HEAVE else 2
        u -= span
    return 0


def rope_low_side(row, aisle):
    # x of the block (the low end) of the aisle's halyard in this row.
    a, b = AISLES[aisle]
    return a if (row + aisle) % 2 == 0 else b


ROPE_TAUT = [(HEAVE + h) / ROPE_CYCLE for h in HAUL]
ROPE_AIM = 0.4                                     # s lost lining up a jump at the low third (the way bends a little)
ROPE_WAIT = len(MAST_Z) * 0.5 * (ROPE_TAUT[1] + 0.5 * (ROPE_TAUT[0] + ROPE_TAUT[2])) * ROPE_AIM
ROPE_P, ROPE_COST = 0.05, DOWN + 0.8

# ---------------------------------------------------------------- ③ 마 the recruits' nets (the net tower)
# Two nets of 4.2 m, each 8 m wide in three columns. At each whistle a squad of recruits grips the foot of the next
# column in turn and climbs it together (1.0 m/s; the pawn climbs 1.2): their weight makes the net sag and bounce round
# them, and a pawn in that column within 1 m of their height slides down to the foot. Pick a column the squad has left
# well behind, or one no squad is about to grip. The whistle and the squad gripping the foot are the warning.
NET_H = NET1_Y
NET_COLS = 3
SQUAD_UP = 1.0
WHISTLE, SQUAD_EVERY = 0.8, 3.0                    # a squad grips a column every 3 s, the columns in turn
BULGE = 1.0
NET_AT = [0.0, 1.5]


def squads_on(net, col, t):
    # Heights of the squads on net `net`'s column `col` at time t (0 while they grip the foot).
    out = []
    n_now = int(math.floor((t - NET_AT[net]) / SQUAD_EVERY))
    for n in range(n_now - 3, n_now + 1):
        if n % NET_COLS != col:
            continue
        u = t - (NET_AT[net] + n * SQUAD_EVERY)
        if 0.0 <= u < WHISTLE:
            out.append(0.0)
        elif WHISTLE <= u < WHISTLE + NET_H / SQUAD_UP:
            out.append((u - WHISTLE) * SQUAD_UP)
    return out


def climb_clear(net, col, s):
    for k in range(int(NET_H / CLIMB_UP / DT) + 1):
        t = s + k * DT
        p = (t - s) * CLIMB_UP
        if any(abs(p - h) < BULGE for h in squads_on(net, col, t)):
            return False
    return True


COL_W = (NET_Z[1] - NET_Z[0]) / NET_COLS


def net_time(net, a):
    # A pawn arriving at the middle column's foot: walk to the column that lets it climb soonest, then wait there.
    best = None
    for c in range(NET_COLS):
        s = a + abs(c - 1) * COL_W / RUN
        while not climb_clear(net, c, s):
            s += DT
        best = s if best is None else min(best, s)
    return best - a


NET_WAIT = [mean_over(NET_COLS * SQUAD_EVERY, lambda a, n=n: net_time(n, a), 120) for n in range(2)]
NET_CLIMB = NET_H / CLIMB_UP + TOP_OUT
NET_P, NET_COST = 0.08, 0.6 + 0.5 + NET_H / 2.0 / CLIMB_UP + 0.8   # slid down from half way: the foot, up again

# ---------------------------------------------------------------- ④ 사 the colour march (the west gallery)
# Six rows of guards (bearskins), shoulder to shoulder, close the gallery walk. Every 8 s a colour party (the bearer
# with the colours and two escorts) comes out of the colour room in the net tower and marches south at 1.8 m/s; at each
# row the two middle guards step aside (a 2.6 m gap) when the colours are 2 m off and step back 2.5 s after the colours
# pass. Whoever is in the gap as it closes is pushed back north. The colours go on past the bridge's mouth and down the
# stair into the colour store at the south end.
GUARD_ROWS = [89.0, 83.0, 77.0, 71.0, 65.0, 59.0]
GUARDS_A_ROW = 6
GUARD_GAP, OPEN_AHEAD, CLOSE_AFTER = 2.6, 2.0, 2.5
COLOUR_EVERY, COLOUR_PACE, COLOUR_LEN = 8.0, 1.8, 2.0
COLOUR_START = (-22.0, GAL_N_Y, 93.0)
GALLERY_IN, GALLERY_OUT = 94.0, 52.0               # z where the walk starts (from the tower) and where the bridge leaves


def colour_fronts(t):
    # z of every colour party's front (its south end) in the gallery at time t.
    out = []
    k = int(math.floor(t / COLOUR_EVERY))
    for j in range(k, k - 6, -1):
        z = COLOUR_START[2] - (t - j * COLOUR_EVERY) * COLOUR_PACE
        if COLOUR_STORE[3] <= z <= COLOUR_START[2]:
            out.append(z)
    return out


def row_open(row, t):
    zr = GUARD_ROWS[row]
    return any(f <= zr + OPEN_AHEAD and f + COLOUR_LEN >= zr - CLOSE_AFTER * COLOUR_PACE for f in colour_fronts(t))


def gallery_time(a):
    # A pawn running south from GALLERY_IN to GALLERY_OUT, through each row only while it stays open for the crossing.
    z, t = GALLERY_IN, a
    for i, zr in enumerate(GUARD_ROWS):
        t += (z - (zr + 0.5)) / RUN
        cross = 1.0 / RUN
        while not all(row_open(i, t + k * DT) for k in range(int(cross / DT) + 1)):
            t += DT
        t += cross
        z = zr - 0.5
    return t + (z - GALLERY_OUT) / RUN - a


GALLERY_WAIT = mean_over(COLOUR_EVERY, gallery_time) - (GALLERY_IN - GALLERY_OUT) / RUN
WAKE = CLOSE_AFTER * COLOUR_PACE
COLOUR_P, COLOUR_COST = 0.10, COLOUR_EVERY        # pushed out of the wake: the next colours

# ---------------------------------------------------------------- ⑤ 자 the canting crossbars (the bridge)
# The bridge is the z 50 row's crossbars joined up: a 4 m deck at 10.5 m with the masts through its middle (a 1.65 m
# pass on either side of each mast). Round each mast a 4 m crossbar pivots on it; between them fixed deck with rails.
# Below, two hoisters at each mast's foot hold the lines to the crossbar's ends; when one hauls, the crossbar cants 12
# degrees to that side for 3 s. The side changes from haul to haul. The hoister's call and the line going taut on that
# side are the warning (0.8 s). As it cants, whoever is on the low half is thrown off that side; while it stays canted,
# only a pawn standing still on the high half holds - walking on it slides you off too. Off the side: a safety net
# 3.5 m below (rimmed, 4 m out), then the ladder on the mast back up. No rails on the crossbars.
PIECES = [("fixed", -18.0, -14.0), ("bar", -14.0, -10.0), ("fixed", -10.0, -8.0), ("bar", -8.0, -4.0),
          ("fixed", -4.0, 4.0), ("bar", 4.0, 8.0), ("fixed", 8.0, 10.0), ("bar", 10.0, 14.0), ("fixed", 14.0, 18.0)]
BARS = [(a, b) for kind, a, b in PIECES if kind == "bar"]
CANT = 12.0
CALL, TILT, HOLD_T, BACK_T = 0.8, 0.4, 3.0, 0.5
CANT_CYCLE = 8.0
BAR_AT = [0.0, 2.4, 3.2, 5.6]                      # bars 1-2 in step for a runner, 3-4 in step, the middle landing breaks it
PASS_W = (BRIDGE[3] - BRIDGE[2] - 2 * MAST_R) / 2.0


def bar_state(i, t):
    # (state, side): state 0 level, 1 call (the warning), 2 canting, 3 canted, 4 coming back; side +1 north low, -1 south low.
    n = int(math.floor((t - BAR_AT[i]) / CANT_CYCLE))
    u = (t - BAR_AT[i]) - n * CANT_CYCLE
    side = 1 if (n + i) % 2 == 0 else -1
    for s, span in ((1, CALL), (2, TILT), (3, HOLD_T), (4, BACK_T)):
        if u < span:
            return s, side
        u -= span
    return 0, side


def bridge_time(a, x0=-18.0, x1=18.0):
    # A pawn running east, stepping onto a crossbar only when it stays level (or only calling) for the whole crossing.
    x, t = x0, a
    for i, (b0, b1) in enumerate(BARS):
        t += (b0 - x) / RUN
        cross = (b1 - b0) / RUN
        while not all(bar_state(i, t + k * DT)[0] in (0, 1) for k in range(int(cross / DT) + 1)):
            t += DT
        t += cross
        x = b1
    return t + (x1 - x) / RUN - a


BRIDGE_WAIT = mean_over(CANT_CYCLE, bridge_time) - (BRIDGE[1] - BRIDGE[0]) / RUN
NET_DROP = BRIDGE_Y - SAFETY_NET_Y
BAR_P, BAR_COST = 0.07, 0.6 + 0.6 + NET_DROP / CLIMB_UP + TOP_OUT + 0.5   # off, to the mast ladder, up, back on

# ---------------------------------------------------------------- ⑥ A the sabre arches (the reviewing stand)
# Six rows of guards close the stand's 10 m aisle between the officers' seats. In each row two officers' arches, 2 m
# wide, where two officers hold their sabres point to point. In each row one arch is the honour arch: once a pawn is
# wholly in it the officers raise their sabres ("present") and it walks on. The other, looking and moving just the
# same, is the inspection: 0.25 s after a pawn is wholly in, the sabres come down in front and behind, it is held, then
# let out back onto the strip it came from. Once a row's arch has shown itself it keeps its pose for the round (the
# inspection crossed low with a red cord, the honour raised in gold). Whoever stands in an open honour arch more than
# 2 s is ushered on with the flat of a sabre. Which arch is which is the section's seed: the same for the round on
# every PC.
ARCH_ROWS_Z = [110.0, 113.0, 116.0, 119.0, 122.0, 125.0]
ARCH_X = [-3.0, 3.0]                               # R1081: wider aisle, as the concept sheet FD_C3 v2
ARCH_W, ROW_D = 2.0, 1.0
AISLE = (-7.0, 7.0)
STRIP = 2.0                                        # the standing strip before each row (the choosing place)
SETTLE, HELD, LET_OUT, LOITER = 0.25, 3.5, 0.8, 2.0
ARCH_SWITCH = (ARCH_X[1] - ARCH_X[0]) / RUN
ARCH_COST = SETTLE + HELD + LET_OUT + ARCH_SWITCH
ARCH_KNOWN = 1.0                                   # s a row once everything is shown: slow on the strip, step wholly in, sabres up (0.25 + 0.4)


def stand_answer(seed):
    # The honour arch (0 west, 1 east) of each row, from the section's seed.
    rng = random.Random(seed * 7919 + 1061)
    return [rng.randrange(2) for _ in ARCH_ROWS_Z]


def binom(n, k):
    return math.comb(n, k) / 2.0 ** n


def follow(n, c, lead=LEAD):
    # catch-up.md, the two-runner model: expected gap on leaving and the chance of being caught.
    gap = sum(binom(n, k) * max(0.0, lead - k * c) for k in range(n + 1))
    caught = sum(binom(n, k) for k in range(n + 1) if k * c >= lead)
    return gap, caught


ARCH_GAP, ARCH_CAUGHT = follow(len(ARCH_ROWS_Z), ARCH_COST)
ARCH_ALONE = len(ARCH_ROWS_Z) * 0.5 * ARCH_COST

# ---------------------------------------------------------------- checkpoints
# R1070 grey box: CP2 at z 98 (z 100 is the colour room's door), CP3 in the walk's middle (x -22), CP4 at z 97 short of the stand
# ramp - FlagDrillYardBuilder.Course is the reference now.
CHECKPOINTS = [("입구", 0.0, GROUND, 1.5), ("그물탑 마당", -10.0, GROUND, 98.0), ("그물탑 위", -23.0, NET2_Y, 98.0),
               ("가로대 다리 들머리 (서쪽 회랑 끝)", -22.0, GAL_S_Y, 53.5), ("사열대 들머리 (동쪽 회랑 끝)", 22.0, EAST_Y, 97.0),
               ("칼 아치 뒤", 0.0, STAND_Y, 127.0)]

# ---------------------------------------------------------------- the way (x, y, z, label, how)
GAL_Y = lambda z: GAL_N_Y + (GALLERY_IN - z) / (GALLERY_IN - 50.0) * (GAL_S_Y - GAL_N_Y)
WAY = [
    (0.0, GROUND, 0.0, "입구", "run"), (0.0, GROUND, 7.0, "연병장", "run"), (-3.0, GROUND, 29.0, "", "run"),
    (-3.0, GROUND, 34.0, "깃대 숲", "run"), (-3.0, GROUND, 92.0, "", "run"), (-10.0, GROUND, 97.0, "그물탑 마당", "run"),
    (-14.6, GROUND, 99.0, "", "run"), (-15.0, NET1_Y, 99.0, "그물 1", "climb"), (-15.6, NET1_Y, 99.0, "", "run"),
    (-18.6, NET1_Y, 99.0, "", "run"), (-19.0, NET2_Y, 99.0, "그물 2", "climb"), (-19.6, NET2_Y, 99.0, "", "run"),
    (-22.0, NET2_Y, 96.5, "", "run"), (-22.0, GAL_N_Y, GALLERY_IN, "서쪽 기수 회랑", "run"),
    (-22.0, GAL_Y(GALLERY_OUT), GALLERY_OUT, "", "colour"), (-20.0, GAL_S_Y, 50.0, "", "run"),
    (-18.0, BRIDGE_Y, 49.0, "가로대 다리", "run"), (18.0, BRIDGE_Y, 49.0, "", "run"),
    (22.0, EAST_Y, 51.0, "동쪽 회랑", "run"), (22.0, EAST_Y, 102.0, "", "run"), (16.0, STAND_Y, 107.5, "사열대", "run"),
    (0.0, STAND_Y, 107.5, "", "run"), (0.0, STAND_Y, 127.0, "칼 아치", "run"), (EXIT[0], EXIT[1], EXIT[2], "출구", "run"),
]
BEAT_AT = {"①": 1, "②": 3, "③": 7, "④": 13, "⑤": 16, "⑥": 21}


def seg(a, b):
    flat = math.hypot(b[0] - a[0], b[2] - a[2])
    return flat, math.hypot(flat, b[1] - a[1])


def leg(i0, i1):
    return sum(seg(a, b)[0] for a, b in zip(WAY[i0:i1], WAY[i0 + 1:i1 + 1]))


def way_length():
    total = level = 0.0
    for a, b in zip(WAY, WAY[1:]):
        f, s = seg(a, b)
        level += f
        total += s
    return total, level


def slopes():
    # Every walked leg that rises or falls, in degrees: none may be over WALK_SLOPE.
    out = []
    for a, b in zip(WAY, WAY[1:]):
        if b[4] in ("run", "colour") and abs(b[1] - a[1]) > 0.3:
            f, _s = seg(a, b)
            out.append((a[3] or b[3] or "→", math.degrees(math.atan2(abs(b[1] - a[1]), f))))
    return out


def overpass():
    # The bridge over the ground way: the height between them (more than 9 m, or the 8 m rule would cut a corner).
    return BRIDGE_Y - GROUND


# ---------------------------------------------------------------- stamina (climbing drains 1 a second while moving)
PITCHES = (
    ("③ 그물 1", NET_H),
    ("③ 그물 2", NET_H),
    ("③ 미끄러진 뒤 — 그물 반쯤", NET_H / 2.0),
    ("⑤ 안전 그물에서 깃대 사다리", NET_DROP),
)


def cost(metres):
    return metres / CLIMB_UP / STAMINA


# ---------------------------------------------------------------- the time budget (the grand stair hall's way of counting)
# move = the way at a run plus climbs; wait = for the device, on average (walked through its clock); fail = chance x cost.
BUDGET = (
    ("입구 → 연병장", leg(0, 1), leg(0, 1) / RUN, 0.0, 0.0, 0.0),
    ("① 행진하는 대열", leg(1, 2), leg(1, 2) / RUN, PARADE_WAIT, len(LANES_Z) * LANE_P * LANE_COST, 1.0),
    ("연병장 → 깃대 숲", leg(2, 3), leg(2, 3) / RUN, 0.0, 0.0, 0.0),
    ("② 게양 줄", leg(3, 4), leg(3, 4) / RUN, ROPE_WAIT, len(MAST_Z) * ROPE_P * ROPE_COST, 0.5),
    ("깃대 숲 → 그물탑 마당", leg(4, 6), leg(4, 6) / RUN, 0.0, 0.0, 0.0),
    ("③ 훈련병 그물", leg(6, 12), 2 * NET_CLIMB + (leg(7, 9) + leg(10, 12)) / RUN, sum(NET_WAIT), 2 * NET_P * NET_COST, 0.5),
    ("그물탑 위 → 회랑", leg(12, 13), leg(12, 13) / RUN, 0.0, 0.0, 0.0),
    ("④ 군기 행진", leg(13, 15), leg(13, 15) / RUN, GALLERY_WAIT, COLOUR_P * COLOUR_COST, 0.5),
    ("⑤ 기우는 가로대", leg(15, 17), leg(15, 17) / RUN, BRIDGE_WAIT, len(BARS) * BAR_P * BAR_COST, 0.5),
    ("동쪽 회랑", leg(17, 20), leg(17, 20) / RUN, 0.0, 0.0, 0.0),
    ("⑥ 칼 아치 (다 드러난 뒤)", leg(20, 22), leg(20, 22) / RUN + len(ARCH_ROWS_Z) * ARCH_KNOWN, 0.0, 0.0, 1.0),
    ("칼 아치 뒤 → 출구", leg(22, len(WAY) - 1), leg(22, len(WAY) - 1) / RUN, 0.0, 0.0, 0.0),
)


def row_total(row):
    return row[2] + row[3] + row[4] + row[5]


def budget_total():
    return sum(row_total(r) for r in BUDGET)


def clock(seconds):
    s = int(round(seconds))
    return "%d분 %02d초" % (s // 60, s % 60)


def report():
    total, level = way_length()
    t = budget_total()
    print("## numbers (flag_drill_yard_layout.py)\n")
    print("- 길 %.0f m(평면 %.0f m), 입구 (0, 0, 0) → 출구 (%.0f, %.1f, %.0f), 구간 %.0f × %.0f m" % (
        total, level, EXIT[0], EXIT[1], EXIT[2], ROOM[1] - ROOM[0], ROOM[3] - ROOM[2]))
    print("- 걷는 비탈: " + ", ".join("%s %.1f°" % (n, d) for n, d in slopes()) + " (한계 %.1f°)" % WALK_SLOPE)
    print("- 층: 그물탑 단 %.1f · %.1f · 서쪽 회랑 %.1f → %.1f · 가로대 다리 %.1f(안전 그물 %.1f) · 동쪽 회랑 %.1f · 사열대 %.1f m" % (
        NET1_Y, NET2_Y, GAL_N_Y, GAL_S_Y, BRIDGE_Y, SAFETY_NET_Y, EAST_Y, STAND_Y))
    print("- 길이 겹치는 곳: 가로대 다리가 숲 밑의 길 위 %.1f m(9 m 넘게)" % overpass())
    print()
    print("| 장치 | 주기 · 창 | 예고 | 한 번 실패한 값 |")
    print("| --- | --- | --- | --- |")
    print("| ① 훈련병 대열 %d줄(%.1f m 네모, %.0f m마다, 초당 %.1f m) | %.0f초마다 '뒤로 돌아'(돌기 %.1f초) | 붉은 깃발 %.1f초 전 | 받혀 넘어지고 다음 틈까지 약 %.1f초 |" % (
        len(LANES_Z), BLOCK, BLOCK_GAP, MARCH, ABOUT, ABOUT_TURN, ABOUT_WARN, LANE_COST))
    print("| ② 게양 줄 %d줄 × 통로 셋(%.1f → %.1f m로 비스듬히) | 한 줄 %.1f초 주기: 서 %.1f · 가운데 %.1f · 동 %.1f초씩 차례로 팽팽, 줄마다 %.1f초 엇갈림 · 늘 두 통로는 느슨 | 게양병의 '영차!' %.1f초 | 걸려 넘어짐 약 %.1f초 |" % (
        len(MAST_Z), ROPE_LOW, ROPE_HIGH, ROPE_CYCLE, HAUL[0], HAUL[1], HAUL[2], ROW_AT[1] - ROW_AT[0], HEAVE, ROPE_COST))
    print("| ③ 그물 둘(%.1f m, 폭 8 m · %d칸) | 훈련병 한 무리가 %.0f초마다 다음 칸을 초당 %.1f m로 오른다, 위아래 %.1f m가 출렁 | 호루라기 · 그물 밑을 잡는 %.1f초 | 미끄러져 다시 오르기 약 %.1f초 |" % (
        NET_H, NET_COLS, SQUAD_EVERY, SQUAD_UP, BULGE, WHISTLE, NET_COST))
    print("| ④ 근위병 줄 %d(틈 %.1f m) | 군기가 %.0f초마다 초당 %.1f m로 — 줄은 군기 %.0f m 앞에서 열려 지나간 뒤 %.1f초에 닫힌다(뒤따르는 %.1f m) | 군기가 다가오는 것 | 밀려나 다음 군기까지 약 %.0f초 |" % (
        len(GUARD_ROWS), GUARD_GAP, COLOUR_EVERY, COLOUR_PACE, OPEN_AHEAD, CLOSE_AFTER, WAKE, COLOUR_COST))
    print("| ⑤ 가로대 %d개(%.0f m, 깃대 양옆 %.2f m) | %.0f초마다 %.0f° 기울어 %.1f초, 기우는 쪽이 번갈아 | 게양병의 외침 · 그쪽 줄이 팽팽해지는 %.1f초 | 안전 그물 %.1f m 아래, 깃대 사다리로 약 %.1f초 |" % (
        len(BARS), BARS[0][1] - BARS[0][0], PASS_W, CANT_CYCLE, CANT, HOLD_T, CALL, NET_DROP, BAR_COST))
    print("| ⑥ 칼 아치 %d줄 × 2 | 감춰진 정답(씨앗) | 없음 — 겉모습과 움직임이 같다 | %.1f초 갇혔다가 뒤로, 다른 아치까지 약 %.1f초 |" % (
        len(ARCH_ROWS_Z), HELD, ARCH_COST))
    print()
    print("| 오르는 곳 | 높이 (m) | 폰 | 룩 |")
    print("| --- | --- | --- | --- |")
    for name, metres in PITCHES:
        print("| %s | %.2f | %.0f %% | %.0f %% |" % (name, metres, cost(metres) * 100, cost(metres) / ROOK * 100))
    print()
    print("| 비트 | 경로 (m) | 기본 이동 | 장치 대기 | 실패 손실 | 경계 읽기 | 합계 |")
    print("| --- | --- | --- | --- | --- | --- | --- |")
    for row in BUDGET:
        print("| %s | %.0f | %.1f | %.1f | %.1f | %.1f | %.1f |" % (row[0], row[1], row[2], row[3], row[4], row[5], row_total(row)))
    print("| **합** | **%.0f** | %.1f | %.1f | %.1f | %.1f | **%.1f** |" % (
        sum(r[1] for r in BUDGET), sum(r[2] for r in BUDGET), sum(r[3] for r in BUDGET), sum(r[4] for r in BUDGET), sum(r[5] for r in BUDGET), t))
    print()
    print("- 보통 한 명 %.0f초(%s), 열두 명 ×%.2f → %.0f초(%s). 대계단 설계 예산 %.0f초, 대연회장 %.0f초, 나이트 마구간 %.0f초." % (
        t, clock(t), CROWD, t * CROWD, clock(t * CROWD), STAIR_HALL, BANQUET, STABLES))
    print("- 선두 혼자 ⑥에서 잃는 기대 시간 %d × ½ × %.2f = %.1f초(구간의 %.0f %%), 여섯 줄을 다 맞힐 확률 %.1f %%." % (
        len(ARCH_ROWS_Z), ARCH_COST, ARCH_ALONE, 100 * ARCH_ALONE / t, 100 * 0.5 ** len(ARCH_ROWS_Z)))
    print("- 10초 앞선 선두: 나갈 때 기대 격차 %.2f초, 따라잡히는 판 %.0f %%." % (ARCH_GAP, 100 * ARCH_CAUGHT))
    print("- 장치 대기(시계를 따라 걸어 본 평균): ① 세 줄 %.2f초(곧장만 달리면 %.2f초) · ② 여섯 줄 %.2f초 · ③ 그물 %.2f + %.2f초 · ④ 군기를 따라 걷는 몫 %.2f초 · ⑤ 가로대 넷 %.2f초" % (
        PARADE_WAIT, PARADE_STRAIGHT, ROPE_WAIT, NET_WAIT[0], NET_WAIT[1], GALLERY_WAIT, BRIDGE_WAIT))
    print("- ④ 군기 없이 달리면 %.1f초, 군기를 따라가면 평균 %.1f초" % ((GALLERY_IN - GALLERY_OUT) / RUN, (GALLERY_IN - GALLERY_OUT) / RUN + GALLERY_WAIT))
    print()
    print("| 체크포인트 | 자리 (x, y, z) |")
    print("| --- | --- |")
    for n, (name, x, y, z) in enumerate(CHECKPOINTS):
        print("| %d %s | (%.1f, %.1f, %.1f) |" % (n, name, x, y, z))
    print()
    print("seed 1 answer (honour arch per row, 0 west):", stand_answer(1), " seed 2:", stand_answer(2))


# ---------------------------------------------------------------- the drawing
INK, PAPER, SAND, STONE, WOOD, GRASS, RED, GREEN, BLUE, ORANGE, PURPLE, GOLD, SLATE, NAVY, COAT, CREAM = (
    "#2b2622", "#fbf6ea", "#e6d3a8", "#d9d2c3", "#c9a27a", "#d6e4b8", "#c8472f", "#3f8a4e", "#3f6fb5", "#e8853a",
    "#8a5cc2", "#c9972e", "#8fa0ad", "#34497a", "#b8322a", "#f4ecd8")
BEATS = [("①", "행진하는 대열", ORANGE), ("②", "게양 줄", BLUE), ("③", "훈련병 그물", PURPLE), ("④", "군기 행진", COAT),
         ("⑤", "기우는 가로대", GOLD), ("⑥", "칼 아치", RED)]


def esc(s):
    return str(s).replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def draw(path):
    out = []
    W, H = 1600, 1130
    S = 7.4                                          # px a metre on the plan
    PX, PZ = 40.0, 82.0
    X = lambda x: PX + (x - ROOM[0]) * S
    Z = lambda z: PZ + (ROOM[3] - z) * S

    def rect(b, fill, stroke=INK, sw=1.0, op=1.0, dash=None):
        x0, x1, z0, z1 = b
        d = ' stroke-dasharray="%s"' % dash if dash else ""
        out.append('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" fill="%s" stroke="%s" stroke-width="%.1f" opacity="%.2f"%s/>' % (
            X(x0), Z(z1), (x1 - x0) * S, (z1 - z0) * S, fill, stroke, sw, op, d))

    def text(x, y, s, size=11, fill=INK, bold=False, anchor="start"):
        out.append('<text x="%.1f" y="%.1f" font-size="%d" fill="%s" font-weight="%s" text-anchor="%s">%s</text>' % (
            x, y, size, fill, "bold" if bold else "normal", anchor, esc(s)))

    def line(x1, y1, x2, y2, stroke=INK, sw=1.2, dash=None, arrow=False):
        d = ' stroke-dasharray="%s"' % dash if dash else ""
        a = ' marker-end="url(#ar)"' if arrow else ""
        out.append('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="%.1f"%s%s/>' % (x1, y1, x2, y2, stroke, sw, d, a))

    def circle(x, y, r, fill, stroke=INK, sw=1.0, op=1.0):
        out.append('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="%s" stroke="%s" stroke-width="%.1f" opacity="%.2f"/>' % (x, y, r, fill, stroke, sw, op))

    def poly(pts, fill, stroke=INK, sw=1.0, op=1.0):
        out.append('<polygon points="%s" fill="%s" stroke="%s" stroke-width="%.1f" opacity="%.2f"/>' % (
            " ".join("%.1f,%.1f" % p for p in pts), fill, stroke, sw, op))

    text(40, 34, "1-3 깃발 연무뜰 — 설계 v0.1 (R1065): 위에서 본 배치 · 길을 따라 본 높이 · 시간 예산", 22, INK, True)
    text(40, 56, "설계를 그린 것이지 게임 화면이 아니다 · 손계산 · 사람이 달려 본 적 없음 · 숫자는 flag_drill_yard_layout.py 한 곳에 · 움직이는 것은 3초 때의 자리", 12, "#6a5f52")

    # ---- plan
    rect(ROOM, "#f3ecdc", "#8a7a62", 1.2)
    for c in CLIFFS:
        rect(c, SLATE, "none", 0, 0.45)
    text(X(-33), Z(112), "낭떠러지", 10, "#4a5560", True, "middle")
    text(X(33), Z(112), "낭떠러지", 10, "#4a5560", True, "middle")
    rect(PARADE, SAND, INK, 1.2, 0.85)
    for b, lab in ((TARGETS, "과녁 · 무기 거치대"), (BAND_YARD, "북 · 나팔 대")):
        rect(b, GRASS, "#7a8a5a", 0.8, 0.9, "3 2")
        text(X((b[0] + b[1]) / 2), Z((b[2] + b[3]) / 2) + 4, lab, 9, "#4a5a2a", False, "middle")
    rect((-40.0, -36.0, 6.0, 30.0), STONE, INK, 0.8)
    rect((36.0, 40.0, 6.0, 30.0), STONE, INK, 0.8)
    text(X(-38), Z(18), "병영", 8, INK, False, "middle")
    text(X(38), Z(18), "병영", 8, INK, False, "middle")
    # ① drill blocks at t = 3 s
    for n, lz in enumerate(LANES_Z):
        line(X(PARADE[0]), Z(lz), X(PARADE[1]), Z(lz), "#cdb98a", 0.8, "4 3")
        off = block_offset(n, 3.0)
        for k in range(-8, 9):
            bx = off + k * BLOCK_GAP
            if PARADE[0] + BLOCK / 2 <= bx <= PARADE[1] - BLOCK / 2:
                rect((bx - BLOCK / 2, bx + BLOCK / 2, lz - BLOCK / 2, lz + BLOCK / 2), "#d8c8a8", INK, 0.7)
                line(X(bx), Z(lz), X(bx + LANE_DIR[n] * 2.6), Z(lz), ORANGE, 1.6, None, True)
    circle(X(INSTRUCTOR[0]), Z(INSTRUCTOR[1]), 5, NAVY, INK, 0.8)
    text(X(INSTRUCTOR[0]) + 8, Z(INSTRUCTOR[1]) - 8, "교관 (깃발)", 9, NAVY, True)
    # the forest, its crew lanes, the halyards at t = 3 s
    rect(FOREST, CREAM, INK, 1.0, 0.9)
    for a, b in CREW_LANES:
        rect((a, b, FOREST[2], FOREST[3]), "#e4d8bf", "none", 0, 0.9)
        x_rail = b if a < 0 else a
        line(X(x_rail), Z(FOREST[2]), X(x_rail), Z(FOREST[3]), "#6b5a40", 1.6)
    for ri, mz in enumerate(MAST_Z):
        for ai, (x0, x1) in enumerate(AISLES):
            st = rope_state(ri, ai, 3.0)
            if st == 2:
                lo = rope_low_side(ri, ai)
                hi = x1 if lo == x0 else x0
                third = lo + (hi - lo) * ROPE_JUMPABLE
                line(X(lo), Z(mz), X(third), Z(mz), BLUE, 3.0)
                line(X(third), Z(mz), X(hi), Z(mz), "#1d3f78", 5.0)
            else:
                line(X(x0), Z(mz), X(x1), Z(mz), "#b7c7e0", 0.8, "3 2")
        for mx in MAST_X:
            circle(X(mx), Z(mz), 3.2, "#ffffff", INK, 1.0)
    text(X(7.5), Z(35.6), "깃대 숲 — 깃대 24개 (16 m)", 9, BLUE, True, "middle")
    text(X(-14), Z(92.5), "게양병 자리", 8, "#6b5a40", False, "middle")
    # west gallery, guard rows, colours at t = 5 s
    rect(WEST_GAL, STONE, INK, 1.2, 0.95)
    rect(COLOUR_STORE, "#c9bfae", INK, 0.8)
    text(X(-22), Z(45.4), "군기 보관소", 9, INK, True, "middle")
    for gz in GUARD_ROWS:
        for k in range(GUARDS_A_ROW):
            gx = WEST_GAL[0] + 0.7 + k * 1.32
            circle(X(gx), Z(gz), 3.4, COAT, INK, 0.6)
    for f in colour_fronts(5.0):
        if f >= COLOUR_STORE[3] + 1:
            circle(X(-22), Z(f), 4.5, NAVY, INK, 0.8)
            poly([(X(-21.6), Z(f) - 2), (X(-19.4), Z(f) - 2), (X(-19.4), Z(f) + 5), (X(-21.6), Z(f) + 5)], RED, INK, 0.6)
    # net tower and its yard
    rect(TOWER_YARD, "#efe6d2", "none", 0)
    rect(NET_TOWER, WOOD, INK, 1.4)
    rect(LANDING1, "#e2cf9e", INK, 0.8)
    rect(LANDING2, "#d8b68e", INK, 0.8)
    for nx in (-15.0, -19.0):
        line(X(nx), Z(NET_Z[0]), X(nx), Z(NET_Z[1]), PURPLE, 4.0)
        for c in range(1, NET_COLS):
            zz = NET_Z[0] + c * (NET_Z[1] - NET_Z[0]) / NET_COLS
            line(X(nx) - 3, Z(zz), X(nx) + 3, Z(zz), "#ffffff", 1.2)
    text(X(-21), Z(100.5), "그물탑 (4.2 · 8.4 m)", 10, INK, True, "middle")
    # east gallery, stand
    rect(EAST_GAL, STONE, INK, 1.2, 0.95)
    rect(STAND, CREAM, INK, 1.4)
    rect(SEATS_W, "#d9cbb0", INK, 0.8)
    rect(SEATS_E, "#d9cbb0", INK, 0.8)
    text(X(-11.5), Z(118), "장교석", 9, INK, True, "middle")
    text(X(11.5), Z(118), "장교석", 9, INK, True, "middle")
    rect(TERRACE, STONE, INK, 1.0)
    ans = stand_answer(1)
    for r, az in enumerate(ARCH_ROWS_Z):
        rect((AISLE[0], AISLE[1], az - ROW_D / 2 - STRIP + 0.1, az - ROW_D / 2), "#bfe0b0", "none", 0, 0.9)
        line(X(AISLE[0]), Z(az), X(AISLE[1]), Z(az), COAT, 3.0)
        for c, ax in enumerate(ARCH_X):
            rect((ax - ARCH_W / 2, ax + ARCH_W / 2, az - 0.5, az + 0.5), "#ffffff", "none", 0)
            circle(X(ax - ARCH_W / 2), Z(az), 2.6, NAVY, INK, 0.5)
            circle(X(ax + ARCH_W / 2), Z(az), 2.6, NAVY, INK, 0.5)
            line(X(ax - 0.8), Z(az), X(ax + 0.8), Z(az), GOLD if ans[r] == c else "#9aa0a8", 1.4)
    circle(X(KINGS_POLE[0]), Z(KINGS_POLE[1]), KINGS_POLE[2] * S, GOLD, INK, 1.0)
    text(X(KINGS_POLE[0]) - 12, Z(KINGS_POLE[1]) + 4, "왕의 깃대 24 m", 9, "#7a5a12", True, "end")
    # the bridge (over the forest), its crossbars and the safety nets either side
    for kind, a, b in PIECES:
        if kind == "bar":
            for z0, z1 in ((BRIDGE[2] - 4.0, BRIDGE[2]), (BRIDGE[3], BRIDGE[3] + 4.0)):
                rect((a - 0.5, b + 0.5, z0, z1), "none", PURPLE, 0.8, 1.0, "2 2")
    for kind, a, b in PIECES:
        rect((a, b, BRIDGE[2], BRIDGE[3]), GOLD if kind == "bar" else "#b98a5a", INK, 0.9, 0.92)
    for mx in MAST_X:
        circle(X(mx), Z(BRIDGE_MASTS_Z), 3.2, "#ffffff", INK, 1.0)
    text(X(0), Z(BRIDGE[3] + 1.2), "가로대 다리 10.5 m", 9, "#7a5a12", True, "middle")
    # checkpoints
    for n, (name, x, y, z) in enumerate(CHECKPOINTS):
        poly([(X(x), Z(z) - 7), (X(x) + 6, Z(z)), (X(x), Z(z) + 7), (X(x) - 6, Z(z))], GREEN, "#ffffff", 1.0)
        text(X(x), Z(z) + 3.5, "%d" % n, 8, "#ffffff", True, "middle")
    # the way
    pts = " L".join("%.1f,%.1f" % (X(p[0]), Z(p[2])) for p in WAY)
    out.append('<path d="M%s" fill="none" stroke="%s" stroke-width="2.6" stroke-linejoin="round" opacity="0.9"/>' % (pts, RED))
    for code, name, col in BEATS:
        p = WAY[BEAT_AT[code]]
        circle(X(p[0]), Z(p[2]), 11, "#ffffff", col, 2.2)
        text(X(p[0]), Z(p[2]) + 4, code, 11, col, True, "middle")
    text(X(0), Z(0) + 16, "입구 (0, 0, 0) — 병영 문", 10, INK, True, "middle")
    text(X(0), Z(EXIT[2]) - 6, "출구 (0, %.0f, %.0f) — 북쪽" % (EXIT[1], EXIT[2]), 10, INK, True, "middle")
    text(X(-30.5), Z(70), "서쪽 기수 회랑 9 → 10 m", 10, INK, True, "middle")
    out[-1] = out[-1].replace('<text ', '<text transform="rotate(-90 %.1f %.1f)" ' % (X(-30.5), Z(70)))
    text(X(29.5), Z(74), "동쪽 회랑 (군악대) 11 m", 10, INK, True, "middle")
    out[-1] = out[-1].replace('<text ', '<text transform="rotate(90 %.1f %.1f)" ' % (X(29.5), Z(74)))
    text(X(9), Z(106.6) - 3, "사열대 12 m", 11, INK, True, "middle")
    text(X(-17), Z(3.4), "연병장 — 훈련병 대열 세 줄 (주황 화살 = 가는 쪽)", 9, "#6b4a2a", True, "middle")
    line(X(-38), Z(-0.5) + 22, X(-28), Z(-0.5) + 22, INK, 2.0)
    text(X(-33), Z(-0.5) + 18, "10 m", 9, INK, False, "middle")
    line(X(37), Z(1), X(37), Z(5), INK, 1.6, None, True)
    text(X(37), Z(-1.5) + 4, "북", 10, INK, True, "middle")

    # ---- the legend and the beats, right of the plan
    LX = X(ROOM[1]) + 34
    text(LX, 100, "비트", 15, INK, True)
    for n, (code, name, col) in enumerate(BEATS):
        circle(LX + 10, 120 + n * 22, 9, "#ffffff", col, 2.0)
        text(LX + 10, 124 + n * 22, code, 10, col, True, "middle")
        text(LX + 26, 124 + n * 22, "%s %s" % (code, name), 12)
    yy = 268
    for col, lab in ((RED, "길 (한 줄 — 숲 밑을 지나 다리로 그 위를 다시 건넌다)"), (GREEN, "체크포인트 0 ~ 5"), (SLATE, "낭떠러지 — 떨어지면 체크포인트로"),
                     (BLUE, "팽팽한 게양 줄 — 가는 쪽(낮은 3분의 1)만 뛰어넘는다"), (COAT, "근위병 줄 (④ · ⑥)"),
                     ("#bfe0b0", "서서 고르는 자리 (칼 아치 앞)"), (GOLD, "기우는 가로대 · 칼 아치의 정답(씨앗 1의 예)"),
                     ("none", "보라 점선 = 안전 그물 7 m (가로대 양옆)")):
        out.append('<rect x="%.1f" y="%.1f" width="18" height="12" fill="%s" stroke="%s" stroke-width="0.8"/>' % (LX, yy - 10, col, INK))
        text(LX + 26, yy, lab, 11)
        yy += 20
    total, level = way_length()
    t = budget_total()
    notes = ["길 %.0f m · 보통 한 명 %.0f초 · 열두 명 %.0f초" % (total, t, t * CROWD),
             "선두 혼자 ⑥에서 평균 %.1f초를 더 잃는다(%.0f %%)" % (ARCH_ALONE, 100 * ARCH_ALONE / t),
             "10초 앞선 선두 → 평균 %.1f초, 따라잡히는 판 %.0f %%" % (ARCH_GAP, 100 * ARCH_CAUGHT),
             "가장 높은 한 번 오르기: 그물 %.1f m(폰 스테미나 %.0f %%) — 둘 사이에 단" % (NET_H, 100 * cost(NET_H)),
             "겹치는 곳: 다리가 숲 밑의 길 위 %.1f m(9 m 넘게)" % overpass()]
    for n, s in enumerate(notes):
        text(LX, yy + 16 + n * 19, s, 12, INK, n == 0)

    # ---- the height along the way
    HX, HY, HW, HH = LX, 560.0, W - LX - 40, 190.0
    out.append('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" fill="#ffffff" stroke="#9a8f80" stroke-width="1"/>' % (HX, HY, HW, HH))
    text(HX, HY - 10, "길을 따라 본 높이 (m)", 14, INK, True)
    dist = [0.0]
    for a, b in zip(WAY, WAY[1:]):
        dist.append(dist[-1] + seg(a, b)[0])
    dmax = dist[-1]
    hx = lambda d: HX + 30 + d / dmax * (HW - 50)
    hy = lambda y: HY + HH - 30 - y / (STAND_Y + 2.0) * (HH - 50)
    for yv, lab in ((0.0, "0"), (NET1_Y, "4.2"), (NET2_Y, "8.4"), (BRIDGE_Y, "10.5"), (STAND_Y, "12")):
        line(hx(0), hy(yv), hx(dmax), hy(yv), "#e3dccd", 0.8)
        text(HX + 26, hy(yv) + 4, lab, 9, "#6a5f52", False, "end")
    d = "M" + " L".join("%.1f,%.1f" % (hx(dd), hy(p[1])) for dd, p in zip(dist, WAY))
    out.append('<path d="%s" fill="none" stroke="%s" stroke-width="2.4"/>' % (d, RED))
    for code, name, col in BEATS:
        dd = dist[BEAT_AT[code]]
        circle(hx(dd), hy(WAY[BEAT_AT[code]][1]) - 14, 9, "#ffffff", col, 1.8)
        text(hx(dd), hy(WAY[BEAT_AT[code]][1]) - 10, code, 9, col, True, "middle")
    for n, (name, x, y, z) in enumerate(CHECKPOINTS):
        best = min(range(len(WAY)), key=lambda j: math.hypot(WAY[j][0] - x, WAY[j][2] - z) + abs(WAY[j][1] - y))
        poly([(hx(dist[best]), hy(y) + 6), (hx(dist[best]) + 5, hy(y) + 12), (hx(dist[best]), hy(y) + 18), (hx(dist[best]) - 5, hy(y) + 12)], GREEN)
    for m in range(0, int(dmax) + 1, 50):
        text(hx(m), HY + HH - 12, "%d m" % m, 9, "#6a5f52", False, "middle")

    # ---- the time budget
    BX, BY = LX, HY + HH + 50
    text(BX, BY - 12, "시간 예산 — 보통 한 명 (초): 이동 · 장치 대기 · 실패 손실 · 경계 읽기", 14, INK, True)
    scale = (W - BX - 60) / 50.0
    for n, row in enumerate(BUDGET):
        yb = BY + n * 21
        text(BX + 205, yb + 12, row[0], 10, INK, False, "end")
        x0 = BX + 212
        for v, col in ((row[2], "#e9dcc2"), (row[3], ORANGE), (row[4], RED), (row[5], SLATE)):
            if v > 0.05:
                out.append('<rect x="%.1f" y="%.1f" width="%.1f" height="15" fill="%s" stroke="%s" stroke-width="0.5"/>' % (x0, yb, v * scale * 0.55, col, INK))
                x0 += v * scale * 0.55
        text(x0 + 6, yb + 12, "%.0f" % row_total(row), 10, INK, True)
    yb = BY + len(BUDGET) * 21 + 18
    text(BX, yb, "합 %.0f초(%s) · 열두 명 ×%.2f → %.0f초 · 목표 150 ~ 180초 · 대계단 %.0f · 대연회장 %.0f · 마구간 %.0f" % (
        t, clock(t), CROWD, t * CROWD, STAIR_HALL, BANQUET, STABLES), 12, INK, True)

    with open(path, "w", encoding="utf-8", newline="\r\n") as f:
        f.write('<svg xmlns="http://www.w3.org/2000/svg" width="%d" height="%d" viewBox="0 0 %d %d" '
                'font-family="Malgun Gothic, Noto Sans KR, sans-serif">' % (W, H, W, H))
        f.write('<defs><marker id="ar" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse">'
                '<path d="M0,0 L10,5 L0,10 z" fill="%s"/></marker></defs>' % ORANGE)
        f.write('<rect width="100%%" height="100%%" fill="%s"/>\n' % PAPER)
        f.write("\n".join(out))
        f.write("\n</svg>\n")
    print("drawn %s (%d x %d)" % (path, W, H))


if __name__ == "__main__":
    report()
    if len(sys.argv) > 1:
        draw(sys.argv[1])

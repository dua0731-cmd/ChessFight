# The royal clock tower (왕실 시계탑, Pawn Rush 2-2, mid obstacle course), redesign v0.2: the one place its numbers
# are worked out. x east, y up, z north (the way in); the entry's threshold is the origin, the exit (0, 8, 74).
#
# The place: the palace clock tower on the noon-chime day. The pawn's own world, only the clock is big. The rule of
# the place: the whole tower ticks with one pendulum - every swing (TICK) the clockwork moves one step and then
# stands still; only the people (clockmakers, the ringer and his boy, the oiler) keep their own rhythm.
# The way (structure A, the user's pick R1074 "A로 진행"): in at the south door, up through the tower in the order
# the clock's power runs (pendulum -> winding drums -> bells), over the open bell-cote at the top and down the
# numerals of the great north dial onto the bridge to the upper palace.
#
#   python royal_clock_tower_layout.py              prints the tables (markdown, pasted into the design doc as they are)
#   python royal_clock_tower_layout.py <plan.svg>   also draws the floors, the dial, the height along the way, the budget
#
# The devices (R1075, the user's pick "권하는 짝으로"): ① the pendulum pit, ② the winding drums, ②→③ the oiler's
# ladders, ③ the great bell's ring, ③→④ the louvres, ④ the noon chime hammers (the catch-up stretch), ⑤ the chasing
# minute hand, ⑥ the bridge. No easy way (the user, 12-09). Nothing here is in Unity yet; nobody has run it; the
# numbers are worked out by hand from the pawn's rules.
import math
import random
import sys


def ease(k):
    k = max(0.0, min(1.0, k))
    return k * k * (3.0 - 2.0 * k)


def lerp(a, b, k):
    return a + (b - a) * k


def fall(h):
    return math.sqrt(2.0 * h / 9.81)


# ---------------------------------------------------------------- pawn numbers (RagdollTuning.asset, numbers.md)
RUN, SPRINT, CLIMB_UP, CLIMB_DOWN, STAMINA, ROOK = 2.5, 3.6, 1.2, 1.6, 8.0, 0.7
JUMP_AIR, RUN_JUMP = 0.69, 1.5
KNOCK_FALL, MAX_DROP, DOWN = 4.1, 8.0, 1.2
TOP_OUT, PAWN_W, PAWN_H = 0.45, 0.7, 1.75
CROWD = 1.12
STAIR_HALL, BANQUET = 157.0, 160.0
LEAD = 10.0
SAMPLES = 400                                      # arrival times tried for each averaged wait

# ---------------------------------------------------------------- the tick
TICK = 2.5                                         # one swing of the pendulum (a 6.4 m pendulum swings in 2.54 s)
STEP = 0.4                                         # the clockwork's step right after a tick; still for the rest


def tick_of(t):
    return int(math.floor(t / TICK))


# ---------------------------------------------------------------- the levels and the tower
GROUND, MACHINE, DECK, OIL_LOFT, BEAM, NET, TOP, BRIDGE = 0.0, 7.5, 10.0, 13.5, 18.5, 19.0, 22.0, 8.0
SAND = -1.5
TOWER = (-16.0, 16.0, 18.0, 54.0)
PLAZA = (-14.0, 14.0, 0.0, 18.0)
DOOR = (2.0, 6.0)                                  # east of the weight wall
EXIT = (0.0, BRIDGE, 74.0)

# ---------------------------------------------------------------- ① the pendulum pit (ground floor)
# The clock's heart hangs from the machine floor's beam: a 6.4 m rod and a brass lens bob 3.6 m across, swinging east
# and west through a slot in the weight wall - the stone wall that splits the ground floor north-south down the
# middle (the weights hang in its channels). The floor is a sand pit (the sand takes what falls down the weight
# shafts); the way crosses it on two stone causeways (1.6 m), north on the east side and back south on the west side,
# round the wall's north end. The bob sweeps the east causeway when it swings east ("똑") and the west one when it
# swings west ("딱"). Hit, a pawn goes into the sand (a box with its own delay: back on that causeway's head).
PIT = (-16.0, 16.0, 24.0, 48.0)
WALL = (-0.4, 0.4, 18.0, 48.0)                     # the weight wall, with the pendulum's slot at z 35.5 .. 36.5
CAUSEWAYS_X, CAUSEWAY_W = [3.0, -3.0], 1.6         # 4.4 m of sand between them: not jumped
PIVOT = (0.0, 7.6, 36.0)
ROD, BOB_R, BOB_T, SWING = 6.4, 1.8, 0.5, math.radians(45.0)
SAND_DELAY = 2.0
PEND_CROSS = (BOB_T + PAWN_W + 0.3) / RUN          # across the bob's plane, with a step to spare
PEND_BETWEEN = (2 * (50.0 - PIVOT[2]) + 6.0) / RUN  # from one crossing to the other, round the wall's end


def bob(t):
    # (x, y) of the bob's centre; it passes the middle on every tick, east on even ticks
    a = SWING * math.sin(math.pi * t / TICK)
    return PIVOT[0] + ROD * math.sin(a), PIVOT[1] - ROD * math.cos(a)


def causeway_blocked(t, cx=CAUSEWAYS_X[0]):
    bx, by = bob(t)
    x0, x1 = cx - PAWN_W / 2.0, cx + PAWN_W / 2.0
    return bx + BOB_R > x0 and bx - BOB_R < x1 and by - BOB_R < PAWN_H


def west_blocked(t):
    return causeway_blocked(t, CAUSEWAYS_X[1])


def clear_for(blocked, t, span, dt=0.02):
    k = 0.0
    while k <= span:
        if blocked(t + k):
            return False
        k += dt
    return True


def mean_wait(blocked, span, cycle, dt=0.02):
    total = 0.0
    for n in range(SAMPLES):
        t0 = cycle * n / SAMPLES
        t = t0
        while not clear_for(blocked, t, span):
            t += dt
        total += t - t0
    return total / SAMPLES


def pend_pair(t0, dt=0.02):
    # waits at the east and then the west crossing for a pawn reaching the first at t0
    t = t0
    while not clear_for(causeway_blocked, t, PEND_CROSS):
        t += dt
    w1 = t - t0
    t2 = t0 + w1 + PEND_CROSS + PEND_BETWEEN
    t = t2
    while not clear_for(west_blocked, t, PEND_CROSS):
        t += dt
    return w1, t - t2


PEND_PERIOD = 2.0 * TICK
PEND_SHUT = sum(1 for n in range(500) if causeway_blocked(PEND_PERIOD * n / 500)) / 500.0
PEND_PAIRS = [pend_pair(PEND_PERIOD * n / 100.0) for n in range(100)]
PEND_WAIT = sum(a + b for a, b in PEND_PAIRS) / len(PEND_PAIRS)
PEND_P = 0.15                                      # per crossing: pushed, late or early
PEND_COST = 0.6 + fall(1.5) + SAND_DELAY + (PIT[3] - PIVOT[2]) / RUN + PEND_WAIT / 2.0

# ---------------------------------------------------------------- ①→② the stair along the south wall
STAIR1 = (-13.0, -1.5, 18.0, 21.0)                # 30 risers of 0.25 m, rising west

# ---------------------------------------------------------------- ② the winding drums (machine floor)
# Today the three weights (going, striking, noon chime) are wound up for the noon chime. Their wooden winding drums
# (3 m across, 8 m long) lie north-south in a row over the open weight shaft (a 10 m drop: the 8 m rule), joined by
# the iron bearing blocks between them. A clockmaker at each drum's crank, on the floor east of the shaft, winds and
# rests: winding, the drum's top runs sideways at ROLL_V; resting, the clock pulls the weight back one notch on every
# tick (a jolt the other way). The way runs along the drums' backs and over the bearing blocks.
DRUM_X, DRUM_R, DRUM_L, DRUM_GAP, BEARING = -6.0, 1.5, 8.0, 0.8, 1.2
DRUM_Z0 = 21.0
DRUMS = 3
ROLL_V, WIND, REST = 1.8, 4.0, 2.0
WIND_AT = [0.0, 2.0, 4.0]
JOLT_V, JOLT = 0.9, 0.3
P0 = (-8.5, -3.5, 18.5, 20.2)                      # the drums' south platform (10.0), on posts over the stairwell
LANDING = (-16.0, -13.0, 18.0, 21.0)               # the stair's head (7.5); steps east from it up to P0
CLOCKMAKERS = (-2.0, 16.0, 18.0, 54.0)             # their floor (7.5), railed (1.2 m, no climbing) along the shaft


def drum_z(i):
    z0 = DRUM_Z0 + i * (DRUM_L + 2 * DRUM_GAP + BEARING)
    return z0, z0 + DRUM_L


def bearing_z(i):
    z1 = drum_z(i)[1] + DRUM_GAP
    return z1, z1 + BEARING


P1 = (-10.0, -3.0, drum_z(DRUMS - 1)[1] + DRUM_GAP, 54.0)  # the drums' north platform (10.0)
SHAFT = (-16.0, -2.0, 21.0, P1[2])                 # the weight shaft: open to the ground floor's sand (11.5 m)


def drum_side(i, t):
    # the sideways speed of drum i's top (m/s, + = east)
    u = (t - WIND_AT[i]) % (WIND + REST)
    if u < WIND:
        return ROLL_V
    return -JOLT_V if (t % TICK) < JOLT else 0.0


def drum_cross(i, t0, dt=0.01):
    # seconds to run the drum's length from t0, holding its top by running against the roll
    s, t = 0.0, t0
    while s < DRUM_L:
        v = drum_side(i, t)
        s += math.sqrt(max(0.0, RUN * RUN - v * v)) * dt
        t += dt
    return t - t0


DRUM_TIME = sum(sum(drum_cross(i, (WIND + REST) * n / 60.0) for n in range(60)) / 60.0 for i in range(DRUMS))
DRUM_HOPS = 2 * (DRUMS - 1) + 1                    # drum, block, drum ...; the last one onto the north platform
DRUM_P = 0.12                                      # per drum: carried over the side or jolted off
DRUM_COST = fall(8.0) + DRUM_L / 2.0 / RUN + 1.0   # back on the last block or platform, half a drum again

# ---------------------------------------------------------------- ②→③ the oiler's ladders
# The north platform ends at the oil store (its roof is a loft at 13.5 m against the north-west corner). The oiler
# keeps the clock oiled for noon: down one ladder of the store's east face with his can, across, up the other, along
# the roof and down again (OILER_LOOP). A pawn on the ladder he is coming down is stepped off.
OIL = (-16.0, -10.0, 44.0, 54.0)                  # a timber store from the ground up to its roof (13.5)
LADDERS_Z = [52.0, 53.4]
OILER_LOOP = 2.2 + 1.5 + 2.9 + 1.5 + 2.0
LADDER = OIL_LOFT - DECK
LADDER_CLIMB = LADDER / CLIMB_UP + TOP_OUT
OILER_DOWN, OILER_UP = (0.0, 2.2), (3.7, 6.6)       # his loop: down ladder 1, across, up ladder 2, along the roof


def ladder_blocked(k, t):
    # ladder 1 is blocked while he comes down it or would start down during the climb; ladder 2 while he is on it
    u = t % OILER_LOOP
    if k == 0:
        return u < OILER_DOWN[1] or u > OILER_LOOP - LADDER_CLIMB
    return OILER_UP[0] <= u < OILER_UP[1]


def ladder_wait(t0, dt=0.02):
    t = t0
    while ladder_blocked(0, t) and ladder_blocked(1, t):
        t += dt
    return t - t0


LADDER_WAIT = sum(ladder_wait(OILER_LOOP * n / SAMPLES) for n in range(SAMPLES)) / SAMPLES
LADDER_P = 0.10                                    # crowded onto the wrong ladder, stepped off
LADDER_COST = fall(LADDER) + LADDER_CLIMB + 0.5

# ---------------------------------------------------------------- ③→ the stair along the west wall (13.5 -> 18.5)
STAIR2 = (-16.0, -14.4, 40.0, 52.0)

# ---------------------------------------------------------------- ③ the great bell's ring (bell loft)
# The great bell (5 m across) hangs in an oak frame whose beams (0.8 m) span the bell well - open 11 m down to the
# clockmakers' floor (the 8 m rule: back on the frame's nearest corner). There is no rail. The north beam carries the
# bell's bearings and the east beam its hammer and train, both under iron housings: the way is the west beam south,
# the south beam east, on along the tie beam to the louvres. The test strikes for noon: the striking train lifts the
# hammer one notch on each tick and lets it fall on the next - "댕". For RING_SHAKE after it the whole frame rings: a
# pawn with its feet on a beam is shaken off; a pawn hanging from the beam's side holds on (a hanging pawn is only
# moved by a 'let go' hit).
FRAME = (-14.0, -3.0, 22.0, 40.0)
BELL = (-8.5, 31.0)
BELL_R = 2.5
TIE = (-3.0, 7.0)                                  # the tie beam on east (over the open well: the 8 m rule)
BEAM_GAPS = 4                                      # 1.2 m gaps where the beams are scarfed
STRIKE_EVERY = 3                                   # ticks
RING_SHAKE = 1.2                                   # longer than a jump (0.69 s): a jump does not clear it
HANG_LEAD, HANG_DOWN = 0.9, 0.5                    # step off this long before the strike; time to drop and catch


def strike_times(t_end):
    k = 0
    while True:
        ts = TICK * (STRIKE_EVERY * k + STRIKE_EVERY - 1) + STEP
        if ts > t_end:
            return
        yield ts
        k += 1


def hammer_notch(t):
    # 1-3: lifted a notch on each tick (the warning); 0: it fell on the fourth tick - the strike and the ring
    n = tick_of(t) % STRIKE_EVERY
    return n + 1 if n < STRIKE_EVERY - 1 else 0


def beam_walk(length, t0, dt=0.01):
    # (seconds, rings hung through) to walk 'length' of beam from t0, hanging for every strike met
    s, t, rings = 0.0, t0, 0
    strikes = list(strike_times(t0 + 200.0))
    while s < length:
        nxt = next((ts for ts in strikes if ts >= t), None)
        if nxt is not None and nxt - t <= HANG_LEAD:
            t = nxt + RING_SHAKE + TOP_OUT + 0.3
            rings += 1
            continue
        s += RUN * dt
        t += dt
    return t - t0, rings


# ---------------------------------------------------------------- ③→④ the louvres
# The bell loft's south windows are louvred. For the test strikes the ringer's boy opens them to let the sound out
# and shuts them now and then (his own rhythm): open, the slats are rungs; shut, they lie flat and a climber slides
# down. 3.5 m from the bracket at the tie beam's end up through the gap in the terrace floor.
LOUVRES = (4.0, 8.0)
LOUVRE_OPEN, LOUVRE_SHUT = 5.0, 3.0
LOUVRE_CYCLE = LOUVRE_OPEN + LOUVRE_SHUT
LOUVRE = TOP - BEAM
LOUVRE_CLIMB = LOUVRE / CLIMB_UP + TOP_OUT


def louvres_shut(t):
    return (t % LOUVRE_CYCLE) >= LOUVRE_OPEN


LOUVRE_WAIT = mean_wait(louvres_shut, LOUVRE_CLIMB, LOUVRE_CYCLE)
LOUVRE_P = 0.10
LOUVRE_COST = fall(LOUVRE / 2.0) + LOUVRE_WAIT + LOUVRE_SHUT / 2.0

# ---------------------------------------------------------------- ④ the noon chime hammers (the catch-up stretch)
# The tower's top is an open bell-cote: ten chime bells for the noon song hang in its well, and the ringer has cocked
# their ten hammers for noon. The way crosses the well northward in five rows; each row is two hammer levers side by
# side (west, east), pivoted on the beam behind, heads over their bells by the beam ahead. They look the same; in
# each row one is the noon song's 'first note' and the ringer set its catch shallow. Once weight passes the lever's
# middle toward the head, the catch slips: the hammer swings down - "댕" - and the pawn drops into the net over the
# bell loft (a box with its own delay; back on the beam it stood on, each beam a checkpoint). The struck hammer lies
# on its humming bell for the round; a good lever, once crossed, clicks home on its catch (its brass pawl shows).
# Which is which is the section's seed: the same for the whole round on every PC.
WELL = (-2.0, 2.0)
SOUTH_WALK = (-16.0, 16.0, 18.0, 23.5)
NORTH_WALK = (-16.0, 16.0, 51.5, 54.0)
ROWS, LEVER_L, ROW_BEAM, LEVER_W = 5, 4.0, 2.0, 0.7
LEVERS_X = [-1.0, 1.0]
NET_DELAY = 3.5
LEVER_MOUNT, LEVER_TRIP, LEVER_SETTLE, LEVER_SWING = 0.3, 2.2 / RUN, 0.25, 0.4
HAMMER_COST = LEVER_MOUNT + LEVER_TRIP + LEVER_SETTLE + LEVER_SWING + fall(TOP - NET) + NET_DELAY
HAMMER_KNOWN = LEVER_L / RUN + 0.2


def row_z(k):
    z0 = SOUTH_WALK[3] + k * (LEVER_L + ROW_BEAM)
    return z0, z0 + LEVER_L


def hammer_answer(seed):
    rng = random.Random(seed * 7919 + 1078)
    return [rng.randrange(2) for _ in range(ROWS)]      # the good lever of each row (0 west, 1 east)


def binom(n, k):
    return math.comb(n, k) / 2.0 ** n


def follow(n, c, lead=LEAD):
    # catch-up.md, the two-runner model: expected gap on leaving and the chance of being caught
    gap = sum(binom(n, k) * max(0.0, lead - k * c) for k in range(n + 1))
    caught = sum(binom(n, k) for k in range(n + 1) if k * c >= lead)
    return gap, caught


HAMMER_GAP, HAMMER_CAUGHT = follow(ROWS, HAMMER_COST)
HAMMER_ALONE = ROWS * 0.5 * HAMMER_COST

# ---------------------------------------------------------------- ⑤ the chasing minute hand (north dial, outside)
# The great north dial (16 m) faces the bridge. The clockmaker is setting the hands to noon and has put them straight
# on the escapement: the minute hand steps one numeral (30 degrees) on every tick, clockwise as one sees it from the
# bridge - down the dial's west half, the same way the pawns go. The numerals XII to V stand out 2 m from the face
# as ledges; a pawn hops down them. The hand's spade sweeps a ledge as it steps onto it: whoever stands there is
# knocked out over the ravine (the 8 m rule: back on XII or III). Behind the hand a pawn is safe but goes at its
# pace; ahead of it, it has to keep hopping.
DIAL_C, DIAL_R, NUM_R = (0.0, 14.0, 54.0), 8.0, 6.8
LEDGE_W, LEDGE_D = 2.0, 2.0
LEDGES = 6                                         # XII .. V; VI is below the bridge
HAND_L = 7.6
HOPS = [0.9, 1.1, 1.2, 1.2, 1.1, 1.0]              # terrace -> XII, XII -> I, ... IV -> V (step off and fall)
HOP_OUT = 1.0                                      # V -> the bridge's head


def numeral(k):
    a = math.radians(30.0 * k)
    return DIAL_C[0] - NUM_R * math.sin(a), DIAL_C[1] + NUM_R * math.cos(a)


def hand_at(t, h0):
    # the numeral the hand lies on (it sweeps onto the next one in the STEP after each tick)
    return (h0 + tick_of(t)) % 12


def dial_descent(h0, t0, dt=0.01):
    # (seconds, hopping) for a pawn reaching the terrace's north edge at t0; it hops on whenever the ledge ahead is
    # free of the hand and will stay free until it lands
    t, j, hopping = t0, -1, 0.0
    hops = HOPS + [HOP_OUT]
    while j < LEDGES:
        nxt = j + 1
        land = t + hops[nxt]
        free = nxt >= LEDGES or all(hand_at(t + k * 0.05, h0) != nxt for k in range(int(hops[nxt] / 0.05) + 9))
        if free:
            t = land
            hopping += hops[nxt]
            j = nxt
        else:
            t += dt
    return t - t0, hopping


DIAL_RUNS = [dial_descent(h0, TICK * f / 10.0) for h0 in range(12) for f in range(10)]
DIAL_TIME = sum(r[0] for r in DIAL_RUNS) / len(DIAL_RUNS)
DIAL_HOP = sum(r[1] for r in DIAL_RUNS) / len(DIAL_RUNS)
DIAL_P = 0.10                                      # blocked on a ledge by others while the hand comes
DIAL_COST = fall(MAX_DROP) + 3 * 1.1 + 3 * TICK / 2.0

# ---------------------------------------------------------------- the way (x, y, z, label, how)
_N = [numeral(k) for k in range(LEDGES)]
WAY = [
    (0.0, GROUND, 0.0, "입구", "run"), (4.0, GROUND, 18.0, "탑 문", "run"), (3.0, GROUND, 22.0, "", "run"),
    (3.0, GROUND, PIT[2], "동쪽 둑길", "run"), (3.0, GROUND, PIT[3], "", "pend"), (3.0, GROUND, 50.0, "", "run"),
    (-3.0, GROUND, 50.0, "", "run"), (-3.0, GROUND, PIT[3], "서쪽 둑길", "run"), (-3.0, GROUND, PIT[2], "", "pend"),
    (-1.5, GROUND, 19.5, "계단", "run"), (-13.0, MACHINE, 19.5, "기계실", "stairs"),
    (-8.5, DECK, 19.4, "", "steps"), (DRUM_X, DECK, 20.2, "드럼", "run"), (DRUM_X, DECK, drum_z(DRUMS - 1)[1], "", "drums"),
    (DRUM_X, DECK, P1[2] + 1.0, "", "run"), (-9.6, DECK, 52.7, "사다리", "run"), (-10.4, OIL_LOFT, 52.7, "", "climb"),
    (-15.2, OIL_LOFT, STAIR2[3], "", "run"), (-15.2, BEAM, STAIR2[2], "종루", "stairs"), (FRAME[0], BEAM, FRAME[3], "", "run"),
    (FRAME[0], BEAM, FRAME[2], "종틀", "beams"), (6.0, BEAM, FRAME[2], "", "beams"), (6.0, BEAM, 19.0, "덧살", "run"),
    (6.0, TOP, 19.0, "", "climb"), (0.0, TOP, 21.5, "꼭대기", "run"), (0.0, TOP, NORTH_WALK[2], "", "hammers"),
    (0.0, TOP, 53.5, "", "run")] + \
    [(x, y, 55.0, "XII" if k == 0 else ("III" if k == 3 else ""), "drop") for k, (x, y) in enumerate(_N)] + [
    (-3.4, BRIDGE, 57.0, "다리", "drop"), (0.0, BRIDGE, 61.0, "", "run"), (EXIT[0], EXIT[1], EXIT[2], "출구", "run")]
PORCH = (-4.4, -2.4, 56.0, 57.5)                   # the bridge's head under its eave: only V's ledge leads in
BRIDGE_DECK = (-4.0, 4.0, 57.5, 74.0)
GATEHOUSE = (57.5, 60.5)
I_PEND, I_STAIR, I_DRUM, I_OIL, I_BEAM, I_LOUV, I_HAM, I_DIAL, I_BRIDGE = 3, 9, 12, 15, 19, 22, 24, 26, 33
BEAT_AT = {"①": (3, 4, 0.5), "②": (12, 13, 0.5), "②→③": (15, 16, 0.5), "③": (19, 20, 0.5), "③→④": (22, 23, 0.5),
           "④": (24, 25, 0.5), "⑤": (30, 31, 0.0), "⑥": (34, 35, 0.4)}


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


def beat_point(code):
    i, j, f = BEAT_AT[code]
    a, b = WAY[i], WAY[j]
    d = leg(0, i) + f * seg(a, b)[0]
    return lerp(a[0], b[0], f), lerp(a[1], b[1], f), lerp(a[2], b[2], f), d


# ---------------------------------------------------------------- ③ averaged over the strikes
BEAM_LEN = leg(I_BEAM, I_BEAM + 2)
RING_RUNS = [beam_walk(BEAM_LEN + BEAM_GAPS * 0.3 * RUN, TICK * STRIKE_EVERY * n / 50.0) for n in range(50)]
BEAM_TIME = sum(r[0] for r in RING_RUNS) / len(RING_RUNS)
RINGS = sum(r[1] for r in RING_RUNS) / len(RING_RUNS)
BEAM_P = 0.15                                      # per ring: late off the beam, or shoved back onto it
BEAM_COST = fall(MAX_DROP) + 0.5 + 13.0 / 2.0 / RUN    # respawn on the corner behind, half a beam again
SPRINT_BEAMS = BEAM_LEN / SPRINT + BEAM_GAPS * 0.3  # one ring can be outrun only if this is under the strike's period

# ---------------------------------------------------------------- checkpoints
CHECKPOINTS = [("입구", 0.0, GROUND, 1.0), ("동쪽 둑길 머리", CAUSEWAYS_X[0], GROUND, PIT[2] - 0.5),
               ("서쪽 둑길 머리", CAUSEWAYS_X[1], GROUND, PIT[3] + 0.5), ("드럼 남쪽 받침", -6.0, DECK, 19.4)] + \
              [("드럼 사이 받침 %d" % (i + 1), DRUM_X, DECK, sum(bearing_z(i)) / 2.0) for i in range(DRUMS - 1)] + \
              [("드럼 북쪽 받침", -6.0, DECK, 52.6), ("종틀 북서 모서리", FRAME[0], BEAM, FRAME[3]),
               ("종틀 남서 모서리", FRAME[0], BEAM, FRAME[2]), ("종틀 남동 모서리", FRAME[1], BEAM, FRAME[2]),
               ("덧살 앞 받침", 6.0, BEAM, 19.8),
               ("꼭대기 남쪽 들머리", 0.0, TOP, 21.0)] + \
              [("망치 줄 사이 들보 %d" % (k + 1), 0.0, TOP, row_z(k)[1] + ROW_BEAM / 2.0) for k in range(ROWS - 1)] + \
              [("꼭대기 북쪽 들머리 (XII 위)", 0.0, TOP, 52.5), ("III 숫자 턱", numeral(3)[0], numeral(3)[1], 55.0)]

# ---------------------------------------------------------------- stamina (climbing drains 1 a second while moving)
PITCHES = (("②→③ 기름칠 사다리", LADDER), ("③→④ 덧살 창", LOUVRE))


def cost(metres):
    return metres / CLIMB_UP / STAMINA


# ---------------------------------------------------------------- the time budget (the grand stair hall's way of counting)
BUDGET = (
    ("시계 마당 → 탑 문", leg(0, I_PEND), leg(0, I_PEND) / RUN, 0.0, 0.0, 0.0),
    ("① 진자 구덩이 (둑길 둘)", leg(I_PEND, I_STAIR), leg(I_PEND, I_STAIR) / RUN, PEND_WAIT, 2 * PEND_P * PEND_COST, 0.5),
    ("계단 0 → 7.5 m", leg(I_STAIR, I_STAIR + 1), leg(I_STAIR, I_STAIR + 1) / RUN, 0.0, 0.0, 0.0),
    ("② 감는 드럼", leg(I_STAIR + 1, I_DRUM + 2), (leg(I_STAIR + 1, I_DRUM) + leg(I_DRUM + 1, I_DRUM + 2)) / RUN
     + DRUM_TIME + DRUM_HOPS * 0.3, 0.0, DRUMS * DRUM_P * DRUM_COST, 0.5),
    ("②→③ 기름칠 사다리", leg(I_DRUM + 2, I_OIL + 2), (leg(I_DRUM + 2, I_OIL) + leg(I_OIL + 1, I_OIL + 2)) / RUN
     + LADDER_CLIMB, LADDER_WAIT, LADDER_P * LADDER_COST, 0.3),
    ("계단 13.5 → 18.5 m", leg(I_OIL + 2, I_BEAM), leg(I_OIL + 2, I_BEAM) / RUN, 0.0, 0.0, 0.0),
    ("③ 큰 종 울림", BEAM_LEN, BEAM_LEN / RUN + BEAM_GAPS * 0.3, BEAM_TIME - BEAM_LEN / RUN - BEAM_GAPS * 0.3,
     RINGS * BEAM_P * BEAM_COST, 0.5),
    ("③→④ 덧살", leg(I_BEAM + 2, I_HAM), (leg(I_BEAM + 2, I_LOUV) + leg(I_LOUV + 1, I_HAM)) / RUN + LOUVRE_CLIMB,
     LOUVRE_WAIT, LOUVRE_P * LOUVRE_COST, 0.3),
    ("④ 정오 종 망치 (다 드러난 뒤)", leg(I_HAM, I_DIAL), (leg(I_HAM, I_DIAL) - ROWS * LEVER_L) / RUN + ROWS * HAMMER_KNOWN,
     0.0, 0.0, 1.0),
    ("⑤ 쫓아오는 바늘", leg(I_DIAL, I_BRIDGE), DIAL_HOP, DIAL_TIME - DIAL_HOP, DIAL_P * DIAL_COST, 0.5),
    ("⑥ 윗궁 다리", leg(I_BRIDGE, len(WAY) - 1), leg(I_BRIDGE, len(WAY) - 1) / RUN, 0.0, 0.0, 0.0),
)


def row_total(row):
    return row[2] + row[3] + row[4] + row[5]


def budget_total():
    return sum(row_total(r) for r in BUDGET)


def clock(seconds):
    s = int(round(seconds))
    return "%d분 %02d초" % (s // 60, s % 60)


# ---------------------------------------------------------------- the fun check: three runners, the same model
# skilled: reads the rhythms (waits x0.6), rarely fails (x0.3), reads fast; slow: waits x1.4, fails x2.5, reads x1.5
RUNNERS = (("잘하는 사람", 1.0, 0.6, 0.3, 0.5), ("보통", 1.0, 1.0, 1.0, 1.0), ("서툰 사람", 1.05, 1.4, 2.5, 1.5))


def runner_total(m, w, f, r):
    return sum(row[2] * m + row[3] * w + row[4] * f + row[5] * r for row in BUDGET)


CLIMB_SECONDS = LADDER_CLIMB + LOUVRE_CLIMB


def report():
    total, level = way_length()
    t = budget_total()
    print("## numbers (royal_clock_tower_layout.py)\n")
    print("- 길 %.0f m(평면 %.0f m), 입구 (0, 0, 0) → 출구 (%.0f, %.0f, %.0f), 탑 속 %.0f × %.0f m, 높이 0 → %.0f → %.0f m" % (
        total, level, EXIT[0], EXIT[1], EXIT[2], TOWER[1] - TOWER[0], TOWER[3] - TOWER[2], TOP, BRIDGE))
    print("- 층: 바닥 %.0f(모래 %.1f) · 기계실 %.1f(드럼 윗면 %.0f) · 기름 창고 지붕 %.1f · 종틀 들보 %.1f · 그물 %.0f · 꼭대기 %.0f · 다리 %.0f m" % (
        GROUND, SAND, MACHINE, DECK, OIL_LOFT, BEAM, NET, TOP, BRIDGE))
    print("- ②→③ 사다리 오르기 %.1f초, 견습생을 피해 고른 사다리의 평균 기다림 %.1f초" % (LADDER_CLIMB, LADDER_WAIT))
    print("- ① 진자가 둑길 하나를 막는 비율 %.0f %%, 건너는 데 %.2f초, 둑길 둘의 평균 기다림 %.2f초(동 %.2f · 서 %.2f)" % (
        100 * PEND_SHUT, PEND_CROSS, PEND_WAIT, sum(a for a, b in PEND_PAIRS) / len(PEND_PAIRS),
        sum(b for a, b in PEND_PAIRS) / len(PEND_PAIRS)))
    print("- ② 드럼 셋을 달리는 데 평균 %.1f초(가만한 바닥이면 %.1f초)" % (DRUM_TIME, DRUMS * DRUM_L / RUN))
    print("- ③ 들보 %.0f m: 평균 %.1f초, 매달려 버틴 '댕' %.2f번 · 질주로 달리면 %.1f초(타종 간격 %.1f초)" % (
        BEAM_LEN, BEAM_TIME, RINGS, SPRINT_BEAMS, TICK * STRIKE_EVERY))
    print("- ③→④ 덧살 오르기 %.1f초, 평균 기다림 %.1f초" % (LOUVRE_CLIMB, LOUVRE_WAIT))
    print("- ⑤ 숫자 턱 %s, 내려오는 데 평균 %.1f초(뛰는 시간 %.1f초 + 바늘 뒤에서 기다림 %.1f초), 가장 길게 %.1f초" % (
        " · ".join("(%.1f, %.1f)" % n for n in _N), DIAL_TIME, DIAL_HOP, DIAL_TIME - DIAL_HOP, max(r[0] for r in DIAL_RUNS)))
    print()
    print("| 장치 | 주기 · 창 | 예고 | 한 번 실패한 값 |")
    print("| --- | --- | --- | --- |")
    print("| ① 진자 (줄 %.1f m, 렌즈 지름 %.1f m, ±%.0f°) | 한 번 흔들림 %.1f초 — 동쪽으로 갈 때 동쪽 둑길을, 서쪽으로 갈 때 서쪽 둑길을 쓴다(둑길마다 %.0f %%) | 진자가 끝에서 멈칫했다 돌아오는 것 · '똑딱' 소리 | 모래 상자(%.0f초) → 그 둑길 머리, 약 %.1f초 |" % (
        ROD, 2 * BOB_R, math.degrees(SWING), TICK, 100 * PEND_SHUT, SAND_DELAY, PEND_COST))
    print("| ② 감는 드럼 %d개 (지름 %.0f m, 길이 %.0f m, 사이 받침 %.1f m) | 감기 %.1f초 · 쉬기 %.1f초(드럼마다 %.0f초 엇갈림); 감을 때 윗면이 옆으로 %.1f m/s, 쉴 때 똑딱마다 %.1f m/s로 %.1f초 되감김 | 시계공이 크랭크를 고쳐 잡는다 · 쉴 때 '딱'마다 덜컥 | 추 우물로(8 m 규칙) → 마지막 받침, 약 %.1f초 |" % (
        DRUMS, 2 * DRUM_R, DRUM_L, BEARING, WIND, REST, WIND_AT[1], ROLL_V, JOLT_V, JOLT, DRUM_COST))
    print("| ②→③ 기름칠 사다리 둘 (%.1f m) | 견습생 한 바퀴 약 %.0f초 — 한쪽으로 내려오고 다른 쪽으로 오른다 | 기름통을 든 견습생이 위에 보인다 | 북쪽 받침으로, 약 %.1f초 |" % (
        LADDER, OILER_LOOP, LADDER_COST))
    print("| ③ 큰 종 (지름 %.0f m), 종틀 들보 0.8 m | 망치가 똑딱마다 한 칸씩 %d번 오르고 그다음 똑딱에 '댕'(%.1f초마다), %.1f초 동안 종틀이 떤다 | 한 칸씩 올라가는 망치 · 똑딱 | 종 우물(8 m 규칙) → 뒤의 종틀 모서리, 약 %.1f초 |" % (
        2 * BELL_R, STRIKE_EVERY - 1, TICK * STRIKE_EVERY, RING_SHAKE, BEAM_COST))
    print("| ③→④ 덧살 창 (%.1f m) | 종지기 아이가 %.1f초 열고 %.1f초 닫는다 | 아이가 줄을 잡는다 · 살이 눕기 시작 | 미끄러져 받침으로, 약 %.1f초 |" % (
        LOUVRE, LOUVRE_OPEN, LOUVRE_SHUT, LOUVRE_COST))
    print("| ④ 정오 종 망치 %d줄 × 2 (자루 %.1f m) | 감춰진 정답(씨앗) | 없음 — 겉모습이 같다 | 그물(%.1f초) → 방금 선 들보, 약 %.1f초 |" % (
        ROWS, LEVER_L, NET_DELAY, HAMMER_COST))
    print("| ⑤ 분침 (%.1f m) | 똑딱마다 숫자 한 칸(30°), 한 바퀴 %.0f초 | 바늘이 위 숫자에 와 있다 | 골짜기(8 m 규칙) → XII · III, 약 %.1f초 |" % (
        HAND_L, 12 * TICK, DIAL_COST))
    print()
    print("| 오르는 곳 | 높이 (m) | 폰 | 룩 |")
    print("| --- | --- | --- | --- |")
    for name, metres in PITCHES:
        print("| %s | %.1f | %.0f %% | %.0f %% |" % (name, metres, cost(metres) * 100, cost(metres) / ROOK * 100))
    print()
    print("| 비트 | 경로 (m) | 기본 이동 | 장치 대기 | 실패 손실 | 경계 읽기 | 합계 |")
    print("| --- | --- | --- | --- | --- | --- | --- |")
    for row in BUDGET:
        print("| %s | %.0f | %.1f | %.1f | %.1f | %.1f | %.1f |" % (row[0], row[1], row[2], row[3], row[4], row[5], row_total(row)))
    print("| **합** | **%.0f** | %.1f | %.1f | %.1f | %.1f | **%.1f** |" % (
        sum(r[1] for r in BUDGET), sum(r[2] for r in BUDGET), sum(r[3] for r in BUDGET), sum(r[4] for r in BUDGET),
        sum(r[5] for r in BUDGET), t))
    print()
    print("- 보통 한 명 %.0f초(%s), 열두 명 ×%.2f → %.0f초(%s). 대계단 설계 예산 %.0f초, 대연회장 %.0f초." % (
        t, clock(t), CROWD, t * CROWD, clock(t * CROWD), STAIR_HALL, BANQUET))
    print("- 선두 혼자 ④에서 잃는 기대 시간 %d × ½ × %.1f = %.1f초(구간의 %.0f %%), 다섯 줄을 다 맞힐 확률 %.1f %%." % (
        ROWS, HAMMER_COST, HAMMER_ALONE, 100 * HAMMER_ALONE / t, 100 * 0.5 ** ROWS))
    print("- 10초 앞선 선두: 나갈 때 기대 격차 %.2f초, 따라잡히는 판 %.0f %%." % (HAMMER_GAP, 100 * HAMMER_CAUGHT))
    print()
    print("| 달리는 사람 | 합 (초) | 열두 명 | 사다리 · 덧살에 매달린 몫 |")
    print("| --- | --- | --- | --- |")
    for name, m, w, f, r in RUNNERS:
        rt = runner_total(m, w, f, r)
        print("| %s | %.0f | %.0f | %.0f %% |" % (name, rt, rt * CROWD, 100 * CLIMB_SECONDS / rt))
    print()
    print("| 보통 한 명의 시간 | 초 | 몫 |")
    print("| --- | --- | --- |")
    for name, sec in action_shares():
        print("| %s | %.1f | %.0f %% |" % (name, sec, 100 * sec / t))
    print("| 타고 실려 가기 | 0 | 0 % |")
    print()
    print("| 체크포인트 | 자리 (x, y, z) |")
    print("| --- | --- |")
    for n, (name, x, y, z) in enumerate(CHECKPOINTS):
        print("| %d %s | (%.1f, %.1f, %.1f) |" % (n, name, x, y, z))
    print()
    print("seed 1 answer (good lever per row, 0 west):", hammer_answer(1), " seed 2:", hammer_answer(2))


# ---------------------------------------------------------------- what the hands do, by share of the ordinary runner's time
def action_shares():
    climb = LADDER_CLIMB + LOUVRE_CLIMB
    hop = DIAL_HOP
    hang = BUDGET[6][3]
    wait = PEND_WAIT + LADDER_WAIT + LOUVRE_WAIT + (DIAL_TIME - DIAL_HOP)
    fail = sum(r[4] for r in BUDGET)
    read = sum(r[5] for r in BUDGET)
    drum = DRUM_TIME
    choose = ROWS * HAMMER_KNOWN
    plain = BUDGET[0][2] + BUDGET[2][2] + BUDGET[5][2] + BUDGET[10][2]
    causeway = BUDGET[1][2]
    beams = BEAM_LEN / RUN + BEAM_GAPS * 0.3
    other = budget_total() - plain - causeway - drum - beams - hang - choose - climb - hop - wait - fail - read
    return (("장치 없는 이음 (마당 · 계단 둘 · 다리)", plain), ("둑길 달리기 (진자 밑을 두 번 건너기 포함)", causeway),
            ("구르는 드럼 위 버티며 달리기", drum), ("좁은 들보 달리기 (타종 사이)", beams), ("매달려 '댕' 버티기", hang),
            ("망치 자루 고르며 건너기", choose), ("사다리 · 덧살 오르기", climb), ("숫자 턱 뛰어내리기", hop),
            ("장치 박자 기다리기", wait), ("짧은 이음 (받침 · 사다리 앞 · 덧살 앞 · 들머리)", other),
            ("실패해 잃은 시간", fail), ("경계 읽기", read))


# ---------------------------------------------------------------- the drawing
INK, PAPER, FLOOR, PLAZA_C, SAND_C, WALL_C, WOOD, BRASS, IRON, VOID, RED, NET_C, ROOF = (
    "#2b2622", "#f7f3ea", "#d8d0bf", "#e9e3d6", "#ecd28f", "#5b5048", "#b98a5a", "#c9a227", "#71767c", "#3a3f4b",
    "#c0392b", "#9fc3d6", "#8c7f73")
FONT = "Malgun Gothic, Noto Sans KR, sans-serif"
PS = 6.4                                           # plan pixels per metre
PLAN_TOP = 108
PANELS = (20, 282, 544, 806)
BEATS = (
    ("①", "진자 구덩이", "흔들리는 진자 밑 둑길을 두 번 건넌다 — 동쪽은 '똑', 서쪽은 '딱'에 쓸린다"),
    ("②", "감는 드럼", "시계공이 감는 드럼 등 위를 구르는 쪽에 맞서 달린다 — 쉴 땐 똑딱마다 덜컥"),
    ("②→③", "기름칠 사다리", "견습생이 한쪽으로 내려오고 다른 쪽으로 오른다 — 빈 사다리를 골라 오른다"),
    ("③", "큰 종 울림", "망치가 똑딱마다 한 칸, 셋째에 '댕' — 들보 옆에 매달려 떨림을 버틴다"),
    ("③→④", "덧살 창", "종지기 아이가 살을 열면 오르고, 닫으면 미끄러진다"),
    ("④", "정오 종 망치 (따라붙는 구간)", "다섯 줄 × 자루 둘 — 하나는 걸쇠가 얕아 '댕' 하고 그물로"),
    ("⑤", "쫓아오는 바늘", "똑딱마다 한 칸 내려오는 분침보다 먼저, 숫자 턱을 뛰어내린다"),
    ("⑥", "윗궁 다리", "처마 밑 다리 머리에서 윗궁으로 — 장치 없음"),
)


class Svg:
    def __init__(self, w, h):
        self.w, self.h, self.out = w, h, []

    def rect(self, x, y, w, h, fill, stroke="none", sw=1.0, extra=""):
        self.out.append('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" fill="%s" stroke="%s" stroke-width="%.1f"%s/>'
                        % (x, y, w, h, fill, stroke, sw, extra))

    def line(self, x1, y1, x2, y2, stroke, sw=1.0, extra=""):
        self.out.append('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="%.1f"%s/>'
                        % (x1, y1, x2, y2, stroke, sw, extra))

    def poly(self, pts, stroke, sw=1.0, fill="none", extra=""):
        self.out.append('<polyline points="%s" fill="%s" stroke="%s" stroke-width="%.1f" stroke-linejoin="round"%s/>'
                        % (" ".join("%.1f,%.1f" % p for p in pts), fill, stroke, sw, extra))

    def polygon(self, pts, fill, stroke="none", sw=1.0, extra=""):
        self.out.append('<polygon points="%s" fill="%s" stroke="%s" stroke-width="%.1f"%s/>'
                        % (" ".join("%.1f,%.1f" % p for p in pts), fill, stroke, sw, extra))

    def circle(self, x, y, r, fill, stroke="none", sw=1.0, extra=""):
        self.out.append('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="%s" stroke="%s" stroke-width="%.1f"%s/>'
                        % (x, y, r, fill, stroke, sw, extra))

    def text(self, x, y, s, size=12, fill=INK, anchor="start", weight="normal", extra=""):
        s = s.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")
        self.out.append('<text x="%.1f" y="%.1f" font-size="%.1f" fill="%s" text-anchor="%s" font-weight="%s"%s>%s</text>'
                        % (x, y, size, fill, anchor, weight, extra, s))

    def save(self, path):
        head = ('<svg xmlns="http://www.w3.org/2000/svg" width="%d" height="%d" viewBox="0 0 %d %d" font-family="%s">'
                % (self.w, self.h, self.w, self.h, FONT))
        with open(path, "w", encoding="utf-8", newline="\r\n") as f:
            f.write(head + "\n" + "\n".join(self.out) + "\n</svg>\n")


def px(i, x):
    return PANELS[i] + 12 + (x + 17.0) * PS


def pz(z):
    return PLAN_TOP + (76.0 - z) * PS


def prect(g, i, x0, x1, z0, z1, fill, stroke="none", sw=1.0, extra=""):
    g.rect(px(i, x0), pz(z1), (x1 - x0) * PS, (z1 - z0) * PS, fill, stroke, sw, extra)


def plabel(g, i, x, z, s, size=10, fill=INK, anchor="middle", weight="normal"):
    g.text(px(i, x), pz(z) + size * 0.35, s, size, fill, anchor, weight)


def badge(g, x, y, code, r=9.5):
    g.circle(x, y, r + (3 if len(code) > 1 else 0), RED, "#ffffff", 1.5)
    g.text(x, y + 4, code, 10 if len(code) == 1 else 8, "#ffffff", "middle", "bold")


def tower_walls(g, i, door=False):
    x0, x1, z0, z1 = TOWER
    if door:
        g.line(px(i, x0), pz(z0), px(i, DOOR[0]), pz(z0), WALL_C, 3.5)
        g.line(px(i, DOOR[1]), pz(z0), px(i, x1), pz(z0), WALL_C, 3.5)
    else:
        g.line(px(i, x0), pz(z0), px(i, x1), pz(z0), WALL_C, 3.5)
    g.line(px(i, x0), pz(z0), px(i, x0), pz(z1), WALL_C, 3.5)
    g.line(px(i, x1), pz(z0), px(i, x1), pz(z1), WALL_C, 3.5)
    g.line(px(i, x0), pz(z1), px(i, x1), pz(z1), WALL_C, 3.5)


def treads(g, i, x0, x1, z0, z1, n, along_x=True):
    for k in range(1, n):
        if along_x:
            x = lerp(x0, x1, k / float(n))
            g.line(px(i, x), pz(z0), px(i, x), pz(z1), "#9a8f7e", 0.6)
        else:
            z = lerp(z0, z1, k / float(n))
            g.line(px(i, x0), pz(z), px(i, x1), pz(z), "#9a8f7e", 0.6)


def way_on(g, i, a, b):
    pts = [(px(i, w[0]), pz(w[2])) for w in WAY[a:b + 1]]
    g.poly(pts, RED, 2.6, extra=' stroke-dasharray="7 3"')
    hx, hz = WAY[b][0], WAY[b][2]
    ox, oz = WAY[b - 1][0], WAY[b - 1][2]
    d = math.hypot(hx - ox, hz - oz) or 1.0
    ux, uz = (hx - ox) / d, (hz - oz) / d
    tip = (px(i, hx), pz(hz))
    back = (px(i, hx - ux * 1.6), pz(hz - uz * 1.6))
    nx, nz = -uz * 0.9, ux * 0.9
    g.polygon([tip, (back[0] + nx * PS, back[1] - nz * PS), (back[0] - nx * PS, back[1] + nz * PS)], RED)


def notes(g, i, y, lines):
    for k, s in enumerate(lines):
        g.text(PANELS[i] + 12, y + k * 15, s, 9.5, "#4b433c")


def panel_frame(g, i, title, sub):
    g.rect(PANELS[i], 64, 250, 540, "#fbf8f2", "#c9bfae", 1.0)
    g.text(PANELS[i] + 10, 82, title, 13, INK, "start", "bold")
    g.text(PANELS[i] + 10, 98, sub, 10, "#6b6158")


def draw_ground(g):
    i = 0
    panel_frame(g, i, "1층 · 0 m", "① 진자 구덩이 · 계단 → 7.5 m")
    prect(g, i, PLAZA[0], PLAZA[1], PLAZA[2], PLAZA[3], PLAZA_C, "#b9af9c", 1.0)
    plabel(g, i, -7.5, 9.0, "시계 마당", 11, "#6b6158")
    prect(g, i, TOWER[0], TOWER[1], TOWER[2], TOWER[3], FLOOR)
    prect(g, i, PIT[0], PIT[1], PIT[2], PIT[3], SAND_C)
    for cx in CAUSEWAYS_X:
        prect(g, i, cx - CAUSEWAY_W / 2, cx + CAUSEWAY_W / 2, PIT[2], PIT[3], "#cbbfa8", "#8f8472", 0.8)
    prect(g, i, WALL[0], WALL[1], WALL[2], PIVOT[2] - 0.5, WALL_C)
    prect(g, i, WALL[0], WALL[1], PIVOT[2] + 0.5, WALL[3], WALL_C)
    reach = ROD * math.sin(SWING)
    g.line(px(i, -reach - BOB_R), pz(PIVOT[2]), px(i, reach + BOB_R), pz(PIVOT[2]), BRASS, 1.2, ' stroke-dasharray="3 3"')
    for x in (-reach, reach):
        prect(g, i, x - BOB_R, x + BOB_R, PIVOT[2] - BOB_T / 2, PIVOT[2] + BOB_T / 2, "none", BRASS, 1.2,
              ' stroke-dasharray="3 2"')
    prect(g, i, -BOB_R, BOB_R, PIVOT[2] - BOB_T / 2, PIVOT[2] + BOB_T / 2, BRASS, "#8a6d12", 1.0)
    plabel(g, i, 9.8, 43.2, "진자", 9, "#7a5f10")
    plabel(g, i, 9.8, 41.4, "지름 3.6 m", 8, "#7a5f10")
    for k in range(DRUMS):
        zc = sum(drum_z(k)) / 2.0
        g.circle(px(i, -7.5), pz(zc), 0.8 * PS, IRON, "#3f4347", 0.8)
    plabel(g, i, -11.8, 41.0, "추 셋", 9, "#3f4347")
    prect(g, i, STAIR1[0], STAIR1[1], STAIR1[2], STAIR1[3], "#cfc6b3", "#8f8472", 0.8)
    treads(g, i, STAIR1[0], STAIR1[1], STAIR1[2], STAIR1[3], 15)
    plabel(g, i, -9.5, 22.6, "계단 ↑7.5 m", 9)
    prect(g, i, OIL[0], OIL[1], OIL[2], OIL[3], "#7d5b3c")
    plabel(g, i, -13.0, 51.0, "기름 창고", 8, "#ffffff")
    plabel(g, i, 10.0, 30.0, "모래 −1.5 m", 9, "#8a6d2a")
    plabel(g, i, 10.0, 28.0, "빠지면 2초", 8, "#8a6d2a")
    plabel(g, i, 10.0, 26.4, "→ 둑길 머리", 8, "#8a6d2a")
    plabel(g, i, 0.0, 52.4, "추 벽 끝을 돈다", 8, "#6b6158")
    tower_walls(g, i, door=True)
    way_on(g, i, 0, I_STAIR + 1)
    badge(g, px(i, CAUSEWAYS_X[0]) + 13, pz(PIVOT[2]) - 12, "①")
    badge(g, px(i, CAUSEWAYS_X[1]) - 13, pz(PIVOT[2]) - 12, "①")
    plabel(g, i, 4.5, 1.6, "입구", 10, RED, "middle", "bold")
    notes(g, i, 124, ("탑 문을 들어서면 추 벽이 1층을 가른다.", "동쪽 둑길로 북쪽 → 벽 끝을 돌아",
                      "서쪽 둑길로 남쪽 → 남쪽 벽 계단.", "진자가 동쪽으로 갈 때 동쪽 둑길을,",
                      "서쪽으로 갈 때 서쪽 둑길을 쓴다.", "둑길 사이 모래 4.4 m — 못 건너뛴다."))


def draw_machine(g):
    i = 1
    panel_frame(g, i, "기계실 · 7.5 / 10 m", "② 감는 드럼 · ②→③ 기름칠 사다리")
    prect(g, i, TOWER[0], TOWER[1], TOWER[2], TOWER[3], VOID)
    prect(g, i, CLOCKMAKERS[0], CLOCKMAKERS[1], CLOCKMAKERS[2], CLOCKMAKERS[3], FLOOR)
    prect(g, i, LANDING[0], LANDING[1], LANDING[2], LANDING[3], FLOOR)
    prect(g, i, LANDING[1], P0[0], LANDING[2], LANDING[3], "#cfc6b3", "#8f8472", 0.8)
    treads(g, i, LANDING[1], P0[0], LANDING[2], LANDING[3], 10)
    prect(g, i, P0[0], P0[1], P0[2], P0[3], "#e6dfcf", "#8f8472", 0.8)
    prect(g, i, P1[0], P1[1], P1[2], P1[3], "#e6dfcf", "#8f8472", 0.8)
    g.line(px(i, CLOCKMAKERS[0]), pz(CLOCKMAKERS[2]), px(i, CLOCKMAKERS[0]), pz(CLOCKMAKERS[3]), "#e0b040", 2.0,
           ' stroke-dasharray="4 2"')
    for k in range(DRUMS):
        z0, z1 = drum_z(k)
        prect(g, i, DRUM_X - DRUM_R, DRUM_X + DRUM_R, z0, z1, WOOD, "#6e4f2e", 1.0)
        for f in (-0.9, 0.0, 0.9):
            g.line(px(i, DRUM_X + f), pz(z0), px(i, DRUM_X + f), pz(z1), "#8a6440", 0.6)
        zc = (z0 + z1) / 2.0
        g.line(px(i, DRUM_X + DRUM_R), pz(zc), px(i, -0.6), pz(zc), IRON, 1.6)
        g.circle(px(i, -0.6), pz(zc), 0.55 * PS, "#f0e6d0", "#3f4347", 1.0)
        g.circle(px(i, 0.4), pz(zc), 0.45 * PS, "#4b6a8a")
        if k < DRUMS - 1:
            b0, b1 = bearing_z(k)
            prect(g, i, DRUM_X - BEARING / 2, DRUM_X + BEARING / 2, b0, b1, IRON, "#3f4347", 0.8)
    plabel(g, i, 1.4, 50.2, "시계공 셋 (파랑)", 8, "#2f4a66", "start")
    plabel(g, i, 1.4, 48.2, "감기 4초 · 쉬기 2초", 8, "#2f4a66", "start")
    prect(g, i, 0.0, 10.0, 28.0, 44.0, "none", IRON, 1.2, ' stroke-dasharray="5 3"')
    plabel(g, i, 5.0, 31.4, "탈진기 틀", 8, "#3f4347")
    plabel(g, i, 5.0, 29.8, "(못 오름)", 8, "#3f4347")
    g.circle(px(i, PIVOT[0]), pz(PIVOT[2]), 3.0, BRASS)
    plabel(g, i, 5.0, 37.0, "진자 매단 곳", 8, "#7a5f10")
    prect(g, i, OIL[0], OIL[1], OIL[2], OIL[3], "#7d5b3c", "#4e3826", 1.0)
    plabel(g, i, -13.0, 49.0, "기름", 8, "#ffffff")
    plabel(g, i, -13.0, 47.4, "창고", 8, "#ffffff")
    for z in LADDERS_Z:
        prect(g, i, OIL[1] - 0.5, OIL[1], z - 0.4, z + 0.4, "#e0c080", "#5e4630", 0.8)
    plabel(g, i, -6.0, 16.2, "↑ 남쪽 받침 10 m", 8)
    plabel(g, i, -6.5, 55.6, "↓ 북쪽 받침 10 m", 8)
    plabel(g, i, -12.0, 36.0, "추 우물", 9, "#c7cbd4")
    plabel(g, i, -12.0, 34.0, "↓ 11.5 m", 8, "#c7cbd4")
    plabel(g, i, 9.0, 24.0, "시계공 바닥 7.5 m", 8, "#6b6158")
    notes(g, i, 124, ("드럼 셋이 추 우물 위에 남북으로 눕는다.", "감으면 윗면이 옆으로 1.8 m/s — 맞서",
                      "달려 버틴다. 쉬면 '딱'마다 덜컥 되감김.", "드럼 사이 쇠 받침 = 체크포인트.",
                      "북쪽 받침 → 견습생의 사다리 둘.", "시계공 바닥은 난간(못 오름)으로 막는다."))
    tower_walls(g, i)
    way_on(g, i, I_STAIR + 1, I_OIL + 1)
    bx, by, bz, _ = beat_point("②")
    badge(g, px(i, bx) + 18, pz(bz), "②")
    badge(g, px(i, -13.0), pz(57.6), "②→③")


def draw_loft(g):
    i = 2
    panel_frame(g, i, "종루 · 13.5 → 18.5 m", "③ 큰 종 울림 · ③→④ 덧살 창")
    prect(g, i, TOWER[0], TOWER[1], TOWER[2], TOWER[3], VOID)
    prect(g, i, OIL[0], OIL[1], OIL[2], OIL[3], "#7d5b3c", "#4e3826", 1.0)
    prect(g, i, STAIR2[0], STAIR2[1], STAIR2[2], STAIR2[3], "#cfc6b3", "#8f8472", 0.8)
    treads(g, i, STAIR2[0], STAIR2[1], STAIR2[2], STAIR2[3], 20, along_x=False)
    plabel(g, i, -12.0, 47.6, "창고", 8, "#ffffff")
    plabel(g, i, -12.0, 46.0, "지붕", 8, "#ffffff")
    prect(g, i, WELL[0], WELL[1], SOUTH_WALK[3], NORTH_WALK[2], NET_C, extra=' opacity="0.55"')
    plabel(g, i, 0.0, 47.0, "그물", 8, "#e8f3f8")
    plabel(g, i, 0.0, 45.4, "19", 8, "#e8f3f8")
    fx0, fx1, fz0, fz1 = FRAME
    w = 0.4
    prect(g, i, fx0 + w, fx1 - w, fz1 - w, fz1 + w, IRON, "#3f4347", 0.6)
    prect(g, i, fx1 - w, fx1 + w, fz0 + w, fz1 + w, IRON, "#3f4347", 0.6)
    plabel(g, i, -8.5, 41.8, "굴대 받침 (못 걸음)", 8, "#c7cbd4")
    gaps = ((fx0, 34.0, "z"), (fx0, 28.0, "z"), (-8.5, fz0, "x"), (1.5, fz0, "x"))
    prect(g, i, fx0 - w, fx0 + w, fz0 - w, fz1 + w, WOOD, "#6e4f2e", 0.8)
    prect(g, i, fx0 - w, TIE[1], fz0 - w, fz0 + w, WOOD, "#6e4f2e", 0.8)
    for gx, gz, axis in gaps:
        if axis == "z":
            prect(g, i, gx - w - 0.1, gx + w + 0.1, gz - 0.6, gz + 0.6, VOID)
        else:
            prect(g, i, gx - 0.6, gx + 0.6, gz - w - 0.1, gz + w + 0.1, VOID)
    prect(g, i, 4.6, 7.4, TOWER[2], fz0 - w, WOOD, "#6e4f2e", 0.8)
    g.circle(px(i, BELL[0]), pz(BELL[1]), BELL_R * PS, BRASS, "#8a6d12", 1.2, ' opacity="0.9"')
    g.circle(px(i, BELL[0]), pz(BELL[1]), 0.8 * PS, "#8a6d12")
    plabel(g, i, BELL[0], BELL[1] - 0.6, "큰 종", 9, INK, "middle", "bold")
    prect(g, i, fx1 - 0.3, fx1 + 1.6, BELL[1] - 0.5, BELL[1] + 0.5, "#4b4f55")
    plabel(g, i, 2.0, 33.6, "망치 — 똑딱마다", 8, "#c7cbd4", "start")
    plabel(g, i, 2.0, 31.6, "한 칸, 셋째에 '댕'", 8, "#c7cbd4", "start")
    g.line(px(i, LOUVRES[0]), pz(TOWER[2]), px(i, LOUVRES[1]), pz(TOWER[2]), "#e0c080", 5.0)
    plabel(g, i, 10.5, 17.0, "덧살 창 ↑22", 8, INK, "start")
    plabel(g, i, -10.0, 15.0, "아래는 기계실까지 뚫림 (8 m 규칙)", 8, "#6b6158")
    tower_walls(g, i)
    way_on(g, i, I_OIL + 2, I_LOUV + 1)
    bx, by, bz, _ = beat_point("③")
    badge(g, px(i, bx) - 16, pz(bz), "③")
    badge(g, px(i, 12.0), pz(25.0), "③→④")
    notes(g, i, 124, ("창고 지붕에서 서쪽 벽 계단으로 종틀 북서.", "서쪽 들보 → 남쪽 들보 → 이음 들보.",
                      "망치가 똑딱마다 한 칸, 셋째에 '댕' —", "1.2초 떨림이 서 있는 폰을 떨군다.",
                      "들보 옆에 매달리면 버틴다(난간 없음).", "덧살 창은 아이가 5초 열고 3초 닫는다."))


def draw_top(g):
    i = 3
    panel_frame(g, i, "꼭대기 22 m · 문자판 · 다리 8 m", "④ 정오 종 망치 · ⑤ 쫓아오는 바늘 · ⑥ 다리")
    prect(g, i, TOWER[0], TOWER[1], TOWER[2], TOWER[3], ROOF)
    for x0, x1 in ((TOWER[0], WELL[0]), (WELL[1], TOWER[1])):
        prect(g, i, x0, x1, SOUTH_WALK[3], NORTH_WALK[2], "#9b8e82", "#6e6258", 0.8)
    plabel(g, i, -9.5, 29.0, "종 지붕", 9, "#f4efe6")
    plabel(g, i, -9.5, 27.0, "(비탈 · 못 걸음)", 8, "#f4efe6")
    plabel(g, i, 9.5, 29.0, "종 지붕", 9, "#f4efe6")
    prect(g, i, SOUTH_WALK[0], SOUTH_WALK[1], SOUTH_WALK[2], SOUTH_WALK[3], FLOOR, "#8f8472", 0.8)
    prect(g, i, NORTH_WALK[0], NORTH_WALK[1], NORTH_WALK[2], NORTH_WALK[3], FLOOR, "#8f8472", 0.8)
    prect(g, i, LOUVRES[0], LOUVRES[1], TOWER[2], TOWER[2] + 1.0, VOID)
    prect(g, i, WELL[0], WELL[1], SOUTH_WALK[3], NORTH_WALK[2], NET_C)
    for k in range(ROWS):
        z0, z1 = row_z(k)
        for lx in LEVERS_X:
            prect(g, i, lx - LEVER_W / 2, lx + LEVER_W / 2, z0, z1, WOOD, "#6e4f2e", 0.8)
            g.circle(px(i, lx), pz(z1 - 0.5), 0.6 * PS, BRASS, "#8a6d12", 0.6)
        if k < ROWS - 1:
            prect(g, i, WELL[0], WELL[1], z1, z1 + ROW_BEAM, "#a07a50", "#6e4f2e", 0.8)
    notes(g, i, 500, ("덧살 창으로 올라 남쪽 들머리 → 우물 위.", "다섯 줄, 줄마다 망치 자루 둘 — 하나는",
                      "걸쇠가 얕아 '댕' 하고 그물로(3.5초 →", "방금 선 들보). 넘어간 좋은 자루는 놋쇠",
                      "걸쇠가 '딸깍' 걸린 채 보인다. 북쪽", "들머리에서 문자판 숫자 턱으로."))
    g.line(px(i, -8.0), pz(TOWER[3]), px(i, 8.0), pz(TOWER[3]), "#e8e0cc", 3.0)
    for k, (nx, ny) in enumerate(_N):
        prect(g, i, nx - LEDGE_W / 2, nx + LEDGE_W / 2, TOWER[3], TOWER[3] + LEDGE_D, "#e8e0cc", "#6e6258", 0.8,
              ' opacity="0.85"')
    plabel(g, i, 6.0, 57.8, "숫자 턱 XII → V", 8, INK, "start")
    plabel(g, i, 6.0, 56.2, "(높이는 오른쪽)", 8, "#6b6158", "start")
    prect(g, i, PORCH[0], PORCH[1], PORCH[2], PORCH[3], FLOOR, "#8f8472", 0.8)
    prect(g, i, BRIDGE_DECK[0], BRIDGE_DECK[1], BRIDGE_DECK[2], BRIDGE_DECK[3], FLOOR, "#8f8472", 0.8)
    prect(g, i, BRIDGE_DECK[0] - 0.3, BRIDGE_DECK[1] + 0.3, GATEHOUSE[0], GATEHOUSE[1], ROOF, "#6e6258", 0.8,
          ' opacity="0.8"')
    plabel(g, i, 7.5, 61.8, "처마 · 문간", 8, "#6b6158", "start")
    plabel(g, i, 7.5, 68.0, "윗궁 다리 8 m", 9, INK, "start")
    plabel(g, i, 7.5, 66.0, "(아래는 골짜기)", 8, "#6b6158", "start")
    tower_walls(g, i)
    way_on(g, i, I_LOUV + 1, len(WAY) - 1)
    plabel(g, i, 0.0, 75.0, "출구 (0, 8, 74)", 10, RED, "middle", "bold")
    bx, by, bz, _ = beat_point("④")
    badge(g, px(i, bx) - 30, pz(bz), "④")
    badge(g, px(i, -8.5), pz(56.5), "⑤")
    badge(g, px(i, -7.0), pz(66.0), "⑥")


def draw_dial(g, x0, y0):
    E = 10.5
    cx = x0 + 120

    def dx(x):
        return cx - x * E                          # seen from the bridge: west is on the right

    def dy(y):
        return y0 + 32 + (24.0 - y) * E

    g.rect(x0, y0, 520, 252, "#fbf8f2", "#c9bfae", 1.0)
    g.text(x0 + 10, y0 + 18, "⑤ 북쪽 문자판 — 다리에서 본 모습", 13, INK, "start", "bold")
    g.rect(dx(10.0), dy(23.0), 20 * E, 15 * E, "#cdd6dd")
    g.circle(dx(0), dy(DIAL_C[1]), DIAL_R * E, "#f3ecda", "#8f8472", 1.5)
    a = math.radians(30.0 * 2.0)
    g.line(dx(0), dy(DIAL_C[1]), dx(-HAND_L * math.sin(a)), dy(DIAL_C[1] + HAND_L * math.cos(a)), INK, 3.0)
    g.circle(dx(-HAND_L * math.sin(a)), dy(DIAL_C[1] + HAND_L * math.cos(a)), 5.0, INK)
    a3 = math.radians(30.0 * 3.0)
    g.line(dx(0), dy(DIAL_C[1]), dx(-HAND_L * math.sin(a3)), dy(DIAL_C[1] + HAND_L * math.cos(a3)), INK, 1.2,
           ' stroke-dasharray="4 3"')
    g.line(dx(0), dy(DIAL_C[1]), dx(0), dy(DIAL_C[1] + 4.2), "#6b6158", 4.0)
    g.circle(dx(0), dy(DIAL_C[1]), 4.0, INK)
    names = ("XII", "I", "II", "III", "IV", "V")
    for k, (nx, ny) in enumerate(_N):
        g.rect(dx(nx) - LEDGE_W / 2 * E, dy(ny), LEDGE_W * E, 0.5 * E, WALL_C)
        g.text(dx(nx), dy(ny) - 4, names[k], 10, INK, "middle", "bold")
        g.text(dx(nx) + (14 if k else 0), dy(ny) + 15, "%.1f" % ny, 8, "#6b6158", "middle")
    g.rect(dx(PORCH[1]), dy(BRIDGE), (PORCH[1] - PORCH[0]) * E, 0.6 * E, FLOOR, "#8f8472", 0.8)
    g.rect(dx(4.0), dy(BRIDGE) + 0.6 * E, 8 * E, 0.6 * E, "#b9af9c")
    g.polygon([(dx(PORCH[1]) - 2, dy(10.4)), (dx(PORCH[0]) + 2, dy(10.4)), (dx(PORCH[0]) + 8, dy(10.0)),
               (dx(PORCH[1]) - 8, dy(10.0))], ROOF)
    g.text(dx(-5.6), dy(8.4) + 3, "다리 머리", 8, INK, "start")
    g.text(dx(9.6), dy(22.0), "동", 9, "#6b6158", "start")
    g.text(dx(-9.6), dy(22.0), "서", 9, "#6b6158", "end")
    tx = x0 + 262
    lines = ("시계공이 바늘을 탈진기에 바로 걸었다:",
             "분침이 똑딱(2.5초)마다 숫자 한 칸, 위에서 보면",
             "XII → III, 다리에서 보면 오른쪽(서쪽)으로 내려간다.",
             "길도 같은 쪽 — 서쪽 반의 숫자 턱 XII → V.",
             "바늘 삽이 턱에 닿는 순간 그 위의 폰을 쳐낸다",
             "(골짜기 → 8 m 규칙 → XII · III).",
             "바늘 뒤에 서면 안전하지만 한 칸에 2.5초,",
             "앞서 가면 바늘보다 빨리 뛰어내려야 한다.",
             "점선 = 다음 똑딱의 바늘. 시침은 XII에 멈춤.",
             "R1075 제안의 '동쪽 반으로 뒤집는다'는 잘못 —",
             "뒤집지 않아도 바늘과 길이 같은 쪽으로 돈다.")
    for k, s in enumerate(lines):
        g.text(tx, y0 + 44 + k * 18, s, 10, "#b03020" if k >= 9 else INK)


def draw_legend(g, x0, y0):
    g.rect(x0, y0, 520, 300, "#fbf8f2", "#c9bfae", 1.0)
    g.text(x0 + 10, y0 + 20, "비트 — 탑 전체가 진자 하나로 똑딱인다 (2.5초)", 13, INK, "start", "bold")
    for k, (code, name, line) in enumerate(BEATS):
        y = y0 + 48 + k * 31
        badge(g, x0 + 24, y - 4, code)
        g.text(x0 + 46, y - 4, name, 11, INK, "start", "bold")
        g.text(x0 + 46, y + 10, line, 9.5, "#4b433c")


def draw_profile(g, x0, y0, w, h):
    total, _ = way_length()
    g.rect(x0, y0, w, h, "#fbf8f2", "#c9bfae", 1.0)
    g.text(x0 + 10, y0 + 18, "길을 따라 본 높이 — 평면 %.0f m" % way_length()[1], 13, INK, "start", "bold")
    L = leg(0, len(WAY) - 1)
    ax0, ax1, ay0, ay1 = x0 + 44, x0 + w - 16, y0 + h - 30, y0 + 34

    def X(d):
        return ax0 + (ax1 - ax0) * d / L

    def Y(y):
        return ay0 + (ay1 - ay0) * (y + 2.0) / 26.0

    for yy in (0, 7.5, 10, 13.5, 18.5, 22):
        g.line(ax0, Y(yy), ax1, Y(yy), "#e2dacb", 0.8)
        g.text(ax0 - 6, Y(yy) + 4, ("%g" % yy), 9, "#6b6158", "end")
    pts, d = [], 0.0
    for k, wpt in enumerate(WAY):
        if k:
            d += seg(WAY[k - 1], wpt)[0]
        pts.append((X(d), Y(wpt[1])))
    g.poly(pts, RED, 2.4)
    for name, x, y, z in CHECKPOINTS:
        best, dd, acc = None, 0.0, 0.0
        for k in range(1, len(WAY)):
            a, b = WAY[k - 1], WAY[k]
            f, _ = seg(a, b)
            for s in range(11):
                q = s / 10.0
                px_, py_, pz_ = lerp(a[0], b[0], q), lerp(a[1], b[1], q), lerp(a[2], b[2], q)
                e = (px_ - x) ** 2 + (py_ - y) ** 2 + (pz_ - z) ** 2
                if best is None or e < best:
                    best, dd = e, acc + f * q
            acc += f
        g.line(X(dd), Y(y), X(dd), Y(y) - 12, "#2e7d4f", 1.2)
        g.polygon([(X(dd), Y(y) - 12), (X(dd) + 7, Y(y) - 9), (X(dd), Y(y) - 6)], "#2e7d4f")
    for code, _, _ in BEATS:
        bx, by, bz, bd = beat_point(code)
        badge(g, X(bd), Y(by) + 16 if by > 15 else Y(by) - 18, code)
    g.text(ax1, ay0 + 22, "초록 깃발 = 체크포인트 %d곳 · 눈금 = 높이 (m)" % len(CHECKPOINTS), 9, "#2e7d4f", "end")


def draw_budget(g, x0, y0, w, h):
    t = budget_total()
    g.rect(x0, y0, w, h, "#fbf8f2", "#c9bfae", 1.0)
    g.text(x0 + 10, y0 + 18, "시간 예산 — 보통 한 명 %.0f초 · 열두 명 %.0f초" % (t, t * CROWD), 13, INK, "start", "bold")
    cols = (("기본 이동", "#8fa8c0"), ("장치 대기", "#e0b040"), ("실패 손실", "#d0643c"), ("경계 읽기", "#9a8fbf"))
    for k, (name, c) in enumerate(cols):
        g.rect(x0 + 12 + k * 92, y0 + 28, 10, 10, c)
        g.text(x0 + 26 + k * 92, y0 + 37, name, 9, "#4b433c")
    scale = (w - 230) / 32.0
    for k, row in enumerate(BUDGET):
        y = y0 + 54 + k * 19
        g.text(x0 + 186, y + 10, row[0], 9.5, INK, "end")
        bx = x0 + 192
        for v, (_, c) in zip(row[2:6], cols):
            if v > 0.05:
                g.rect(bx, y, v * scale, 13, c)
                bx += v * scale
        g.text(bx + 4, y + 10, "%.1f" % row_total(row), 9, "#4b433c")
    yy = y0 + 54 + len(BUDGET) * 19 + 8
    g.text(x0 + 12, yy + 6, "따라붙는 구간 ④: 10초 앞선 선두가 나갈 때 %.1f초 앞, 따라잡히는 판 %.0f %% · 혼자 잃는 %.0f초(%.0f %%)" % (
        HAMMER_GAP, 100 * HAMMER_CAUGHT, HAMMER_ALONE, 100 * HAMMER_ALONE / t), 9.5, INK)
    shares = action_shares()
    g.text(x0 + 12, yy + 24, "타고 실려 가기 0 %% · 사다리와 덧살을 오르는 몫 %.0f %% · 매달려 버티기 %.0f %%" % (
        100 * shares[6][1] / t, 100 * shares[4][1] / t), 9.5, INK)


def draw(path):
    g = Svg(1600, 940)
    g.rect(0, 0, 1600, 940, PAPER)
    g.text(20, 34, "2-2 왕실 시계탑 · 설계서 v0.2 배치도 (R1078) — 구조 A · 권하는 짝", 20, INK, "start", "bold")
    g.text(20, 54, "정오 종을 시험하는 날, 탑 전체가 진자 하나로 똑딱인다. 숫자는 royal_clock_tower_layout.py의 손계산 — "
           "아무도 달려 보지 않았다. 쉬운 길 없음(12-09). 빨간 점선 = 하나뿐인 길, 북쪽이 위.", 11, "#4b433c")
    draw_ground(g)
    draw_machine(g)
    draw_loft(g)
    draw_top(g)
    draw_legend(g, 1066, 64)
    draw_dial(g, 1066, 352)
    draw_profile(g, 20, 620, 1026, 250)
    draw_budget(g, 1066, 620, 520, 300)
    total, level = way_length()
    g.text(20, 900, "길 %.0f m(평면 %.0f m) · 층: 바닥 0 · 기계실 7.5 / 드럼 10 · 창고 지붕 13.5 · 종틀 18.5 · 그물 19 · 꼭대기 22 · 다리 8 m"
           % (total, level), 11, INK)
    runners = " · ".join("%s %.0f초" % (n, runner_total(m, w, f, r)) for n, m, w, f, r in RUNNERS)
    g.text(20, 920, "재미 검증(모델): " + runners + " — 한 명 기준. 오르기는 3.5 m 두 번뿐(룩 52 %).", 11, INK)
    g.save(path)


if __name__ == "__main__":
    report()
    if len(sys.argv) > 1:
        draw(sys.argv[1])

# The royal kitchen (왕궁 주방, Pawn Rush 2-5, mid obstacle course, level design v0.1): the one place its numbers are
# worked out. Heights are written from the kitchen floor (0), as in the proposal; the section frame (the entry's
# threshold is the origin) is these minus GALLERY_Y. x east, y up, z north (the way in).
#
# The place: the royal kitchen below the banquet hall, on a feast day. A giant's kitchen: the cooks are pieces about
# 9 m tall and everything is five times a human kitchen (counter 4.4 m, plate 1.35 m, roast 5 m); a pawn is the size
# of a big pumpkin on the counter. The rule of the place: the pawn is handled like an ingredient - racked, scrubbed,
# chopped, carried to the pot, tossed in a pan, hung over the fire.
# The way (structure A, the user's pick, R1059): along the servants' gallery (10 m) to the plate dresser, down its
# racks to the scullery floor (0), north through the pot tunnel, up the pump handle onto the long worktable (4.4 m),
# east along it past the choppers, on a cutting board over the ash pit to the range (7.4 m), north through the pans,
# up the firewood stack to the hearth's mantel (11.8 m), west over the roasts, up the pot stair to the serving
# gallery (16.2 m) and out.
#
#   python royal_kitchen_layout.py                 prints the tables (markdown, pasted into the design doc as they are)
#   python royal_kitchen_layout.py <plan.svg>      also draws the plan, the height along the way and the time budget
#
# The devices (R1063, the user's pick "그대로 진행"): ① the plate racks, ② the pot tunnel, ②→③ the pump handle,
# ③ the choppers, ③→④ the boards carried to the pot, ④ the pan tosses, ⑤ the loose roasts (the catch-up stretch),
# ⑥ the pot stair. No easy way (the user, 12-09). Nothing here is in Unity yet; nobody has run it; the numbers are
# worked out by hand from the pawn's rules.
import math
import random
import sys


def ease(k):
    k = max(0.0, min(1.0, k))
    return k * k * (3.0 - 2.0 * k)


def lerp(a, b, k):
    return a + (b - a) * k


def fall(h):
    # seconds to fall h metres
    return math.sqrt(2.0 * h / 9.81)


def wait_for(busy, cycle):
    # expected wait of someone arriving at a random time for a gate that is shut 'busy' seconds of every 'cycle'
    busy = max(0.0, min(cycle, busy))
    return busy * busy / (2.0 * cycle)


# ---------------------------------------------------------------- pawn numbers (RagdollTuning.asset, numbers.md)
RUN, SPRINT, CLIMB_UP, STAMINA, ROOK = 2.5, 3.6, 1.2, 8.0, 0.7   # ROOK: a rook climbs this much as fast
JUMP_LEDGE, JUMP_AIR, RUN_JUMP = 0.6, 0.69, 1.5   # a ledge jumped onto; air time on the flat; a gap crossed at a run (designed)
DIVE = RUN + 3.0                                  # a dive's speed along the floor
KNOCK_FALL, MAX_DROP, DOWN = 4.1, 8.0, 1.2         # falls longer than KNOCK_FALL knock a pawn down for DOWN seconds
KV_DELAY = 1.5                                     # KillVolume.respawnDelay (code default): fallen in -> back on the last checkpoint
# (the 8 m rule, FallDistanceRespawn, puts a pawn back the moment it is 8 m under its last floor - no delay)
TOP_OUT = 0.45
PAWN_W = 0.7
CROWD = 1.12
STAIR_HALL, BANQUET = 157.0, 160.0

# ---------------------------------------------------------------- the levels (from the kitchen floor)
FLOOR = 0.0
GALLERY_Y = 10.0                                   # the servants' gallery: the way in
TIER_Y = [10.0, 6.7, 3.4, 0.0]                     # the plate dresser's three tiers, then the scullery floor
TABLE_Y = 4.4                                      # the long worktable (a 88 cm counter x 5)
HOB_Y = 7.4                                        # the range top
MANTLE_Y = 11.8                                    # the hearth's mantel shelf
SERVE_Y = 16.2                                     # the serving gallery: the way out
PIT_Y = -4.0                                       # the ash pit in front of the range

# ---------------------------------------------------------------- the rooms (x0, x1, z0, z1)
ROOM = (-38.0, 52.0, 0.0, 112.0)
GALLERY = (-38.0, 8.0, 0.0, 8.0)                   # rail 1.2 m on its open (north) side; east of x 8 it is shut
DRESSER = (-34.0, -28.0, 8.0, 20.0)                # side boards 4 m above every tier (planed, not climbed)
SINK = (-38.0, -34.0, 20.0, 61.0)                  # the stone sinks along the west wall, 4.4 m, wet stone (not climbed)
PARTITION = (-28.0, -27.0, 20.0, 61.0)             # the tiled screen between the scullery and the cooks' floor, 4.4 m
LANE = (-34.0, -28.0)                              # the scullery lane, 6 m
WORKTABLE = (-34.0, 28.0, 61.0, 69.0)              # 62 m (structure A's 48 m + 14)
SHELF = (-34.0, 20.0, 61.0, 61.8)                  # the spice-jar shelf along its south edge, 3 m above the top
BOARD_LANE = (61.8, 64.4)                          # the chopping boards laid end to end: the way on the worktable
ASH_PIT = (28.0, 34.0, 56.0, 96.0)                 # the stoking trench along the range's front, 6 m wide, 4 m deep: a KillVolume
HOB = (34.0, 50.0, 56.0, 96.0)
STRIP = (34.0, 38.0)                               # the range's front strip (rail 1.2 m on the west); burners and pots behind
HEARTH = (-12.0, 46.0, 100.0, 112.0)               # the great hearth: the fire under the mantel, its chimney breast behind
MANTLE_Z = (100.0, 104.0)
SERVE = (-38.0, -22.0, 96.0, 112.0)
LIFT = (-38.0, -33.0, 106.0, 112.0)                # the serving lift (scenery only)
EXIT = (-30.0, SERVE_Y, 112.0)

# ---------------------------------------------------------------- ① the plate racks (the dresser)
# The dresser steps down in three tiers from the gallery to the scullery floor. The front edge of every tier is a plate
# rack: plates (1.35 m) standing in slots 0.3 m apart, too tall to hop over and too close to pass. The plate washer
# (on the cooks' floor east of the screen, reaching over) pulls the dry plates out a handful (five, 1.5 m) at a time
# and slots wet ones back in. A pawn goes down only through a gap; one standing in it when the wet plates come down is
# pushed back onto the tier (the dripping plates hang over the gap first - the warning).
RACK_Z = [12.0, 16.0, 20.0]                        # the rows (tier 1 | 2, 2 | 3, 3 | floor)
PLATE, SLOT, GAP_W = 1.35, 0.3, 1.5
GAP_X = [-32.5, -29.5]                             # the two handfuls of each row (the plate washer takes them in turn)
RACK_CYCLE, RACK_OPEN, RACK_WARN = 6.0, 2.4, 0.6   # each gap: open 2.4 s, the wet plates hang over it 0.6 s, then in
RACK_AT = [0.0, 2.0, 4.0]
WASHER_PLATES = (-23.0, 16.0)


def rack_gap(row, t):
    # Which gap of a row is open and how: (x, "open" | "warn") - one gap at a time, the two in turn.
    u = (t - RACK_AT[row]) % RACK_CYCLE
    half = RACK_CYCLE / 2.0
    i = 0 if u < half else 1
    v = u - i * half
    return GAP_X[i], ("open" if v < RACK_OPEN else "warn")


RACK_THROUGH = 1.5 / RUN + 0.4                     # to the open gap (1.5 m on average) and through it
RACK_MISS = RACK_THROUGH / (RACK_OPEN + RACK_WARN)
RACK_WAIT = 1.5 / RUN + RACK_MISS * (GAP_X[1] - GAP_X[0]) / RUN   # across to the other one when this one shuts first
RACK_P, RACK_COST = 0.06, 1.0 + 1.5                # pushed back by the wet plates, then the next gap
RACK_DROP = TIER_Y[0] - TIER_Y[1]

# ---------------------------------------------------------------- ② the pot tunnel (the scullery)
# The pot scrubber lays the big pots on their sides on a roller cradle along the lane and turns them with a crank
# while scrubbing their insides with a long brush. They are the steamer bodies of the great stock pots - copper
# drums open at both ends (a pot with a bottom would not make a tunnel) - 5 m across and 5 m long, 1.5 m apart, and
# the cradle's rails close the 0.5 m beside them. The way runs inside: the drums turn, so the curved floor carries a
# pawn sideways up the wall; it keeps to the bottom by running a little against it (balance). The crank changes hands
# now and then and the drums turn the other way (the scrubber swaps hands - the warning). The brush comes in through a
# gap and scrubs 4 m into the next drum and back - its head (0.5 m) is hopped over, or waited for in a gap.
DRUMS, DRUM_D, DRUM_L, DRUM_GAP, DRUM_Z0 = 5, 5.0, 5.0, 1.5, 24.0
DRUM_FLOOR = 0.4                                   # the inside bottom above the scullery floor (one hop in)
DRUM_X = (LANE[0] + LANE[1]) / 2.0
ROLL_V = 1.5                                       # the inside surface's speed, sideways
ROLL_HALF, ROLL_WARN, ROLL_STOP = 7.0, 0.8, 0.6    # one way 7 s, then a stop and the other way
BRUSH_IN, BRUSH_OUT, BRUSH_REACH, BRUSH_H = 1.2, 1.2, 4.0, 0.5
BRUSH_ORDER = [1, 3, 0, 2]                         # the gaps (south first = 0) the brush comes through, in turn
BRUSH_CYCLE = len(BRUSH_ORDER) * (BRUSH_IN + BRUSH_OUT)
SCRUBBER = (-22.0, 40.0)


def drum_z(i):
    z0 = DRUM_Z0 + i * (DRUM_L + DRUM_GAP)
    return z0, z0 + DRUM_L


def drum_spin(t):
    # +1 / -1: which way the drums' floor runs (east / west); 0 while the crank changes hands
    u = t % (2.0 * ROLL_HALF)
    sign = 1.0 if u < ROLL_HALF else -1.0
    v = u % ROLL_HALF
    return 0.0 if v > ROLL_HALF - ROLL_STOP else sign


def brush(t):
    # (gap, depth in m north of it): the brush head's place; depth 0 = in the gap
    u = t % BRUSH_CYCLE
    k = int(u // (BRUSH_IN + BRUSH_OUT))
    v = u - k * (BRUSH_IN + BRUSH_OUT)
    d = ease(v / BRUSH_IN) if v < BRUSH_IN else ease(1.0 - (v - BRUSH_IN) / BRUSH_OUT)
    return BRUSH_ORDER[k], d * BRUSH_REACH


TUNNEL = DRUMS * DRUM_L + (DRUMS - 1) * DRUM_GAP
INSIDE = math.sqrt(RUN * RUN - ROLL_V * ROLL_V)    # forward speed while holding the bottom
TUNNEL_TIME = DRUMS * DRUM_L / INSIDE + (DRUMS - 1) * DRUM_GAP / RUN + DRUMS * 0.25
BRUSH_MEET = TUNNEL_TIME / BRUSH_CYCLE * 2.0       # the brush crosses one's way about this often
BRUSH_WAIT, BRUSH_P, BRUSH_COST = 0.6, 0.12, 1.0 + DOWN + 3.0 / RUN
TURN_MEET = TUNNEL_TIME / ROLL_HALF
TURN_WAIT = 0.4                                    # a lurch at each change of hands
SLIP_P, SLIP_COST = 0.05, DOWN + 0.8               # carried up the wall, slides down and tumbles

# ---------------------------------------------------------------- ②→③ the pump handle
# At the lane's north end the scullery pump (iron, 6.4 m to the handle's pivot) fills the sinks. The pump hand works
# its 5 m handle: its end swings from 2.1 m over the lane (hung on from a jump - a ring, GrabOnlySurface) up to 6.4 m
# over the worktable's board lane, 2 m above it. Up to three hang on the ring at once. The pump's riser pipe goes up
# the west wall past the worktable's west end: climbing it (4.4 m) is the way for those who miss the handle.
PUMP = (DRUM_X, 57.0)
PUMP_PIVOT, HANDLE_L = 6.4, 5.0
PUMP_LIFT, PUMP_TOP, PUMP_DOWN, PUMP_LOW = 1.0, 0.6, 1.0, 0.8
PUMP_CYCLE = PUMP_LIFT + PUMP_TOP + PUMP_DOWN + PUMP_LOW
PUMP_GRAB = PUMP_LOW + 0.4                         # the ring is low enough to catch
PUMP_RIDERS = 3
PUMP_HAND = (-23.0, 57.0)


def handle_end(t):
    # (y, z) of the handle's end
    u = t % PUMP_CYCLE
    if u < PUMP_LIFT:
        k = ease(u / PUMP_LIFT)
    elif u < PUMP_LIFT + PUMP_TOP:
        k = 1.0
    elif u < PUMP_LIFT + PUMP_TOP + PUMP_DOWN:
        k = 1.0 - ease((u - PUMP_LIFT - PUMP_TOP) / PUMP_DOWN)
    else:
        k = 0.0
    a = math.radians(lerp(-60.0, 0.0, k))
    return PUMP_PIVOT + HANDLE_L * math.sin(a), PUMP[1] + HANDLE_L * math.cos(a)


LOW_END = handle_end(PUMP_CYCLE - 0.1)
HIGH_END = handle_end(PUMP_LIFT + 0.1)
PUMP_WAIT = wait_for(PUMP_CYCLE - PUMP_GRAB, PUMP_CYCLE)
PUMP_P, PUMP_COST = 0.10, DOWN + PUMP_CYCLE / 2.0 + 0.5     # knocked off the ring on the way up
PIPE = TABLE_Y

# ---------------------------------------------------------------- ③ the choppers (the worktable)
# The worktable's way is its row of chopping boards (2.6 m wide) between the spice shelf and the bowls of chopped
# leeks. Four choppers stand along its north side, each slicing a leek on his board: four strokes 0.45 s apart, each
# 0.6 m nearer the pawns ("통통통통", the slicing comes at you), then a pause while he sweeps the rings into the bowl and
# lifts the knife back to the start. The blade (2.4 m) covers the board: past a chopper in the pause, or under the
# rising knife with a dive.
CHOP_X0 = [-20.0, -8.0, 4.0, 16.0]                     # the first stroke of each chopper; the strokes march west from here
CHOP_N, CHOP_STEP, CHOP_EVERY, CHOP_PAUSE = 4, 0.6, 0.45, 1.8
CHOP_BUSY = CHOP_N * CHOP_EVERY
CHOP_CYCLE = CHOP_BUSY + CHOP_PAUSE
CHOP_AT = [0.0, 0.9, 1.8, 2.7]
CHOP_BLADE, CHOP_EDGE = 2.4, 0.35                  # blade length; half the strip a stroke can hit


def knife(i, t):
    # (x of the blade, "down" | "up" | "pause")
    u = (t - CHOP_AT[i]) % CHOP_CYCLE
    if u < CHOP_BUSY:
        k = int(u // CHOP_EVERY)
        v = u - k * CHOP_EVERY
        return CHOP_X0[i] - k * CHOP_STEP, ("down" if v < 0.15 else "up")
    return CHOP_X0[i], "pause"


CHOP_CROSS = ((CHOP_N - 1) * CHOP_STEP + 2.0 * CHOP_EDGE + PAWN_W) / RUN
CHOP_WIN = CHOP_PAUSE - CHOP_CROSS                 # when one can start across and be clear before the next stroke
CHOP_WAIT = wait_for(CHOP_CYCLE - CHOP_WIN, CHOP_CYCLE)
CHOP_P, CHOP_COST = 0.10, DOWN + 0.8 + 0.6         # knocked over by the blade's flat, then the next pause

# ---------------------------------------------------------------- ③→④ the boards carried to the pot
# At the worktable's east end two cooks chop on their own big boards (4 x 3 m) and, every 9 s, each lifts his board
# with what is on it, carries it over the ash pit and sweeps it into his stock pot on the range. A pawn boards the
# board's near half (the knife works the far half), rides it over the range's front strip and jumps off there (1 m
# down) - later, the board rises to the pot's rim (5 m over the strip: a knocking jump), and one still on it when it
# tips goes into the soup with the leeks (back to the worktable's end).
BOARDS_Z = [63.0, 67.0]
BOARD_X = (21.5, 25.5)
BOARD_SIZE = (4.0, 3.0)
BOARD_AT_TABLE, BOARD_LIFT, BOARD_CARRY, BOARD_OVER, BOARD_RISE, BOARD_TIP, BOARD_BACK = 2.0, 0.6, 1.4, 1.0, 0.8, 1.0, 2.2
BOARD_CYCLE = BOARD_AT_TABLE + BOARD_LIFT + BOARD_CARRY + BOARD_OVER + BOARD_RISE + BOARD_TIP + BOARD_BACK
BOARD_AT = [0.0, BOARD_CYCLE / 2.0]
BOARD_RIDERS = 6
OVER_HOB = (36.0, HOB_Y + 1.0)                     # x, y of the board over the strip
POTS = [(44.0, 60.0), (44.0, 72.0)]                # the stock pots (x, z), 7.6 m across, rim 12 m
POT_R, POT_RIM = 3.8, 12.0


def board_pose(b, t):
    # (x, y, tilt in degrees, phase)
    u = (t - BOARD_AT[b]) % BOARD_CYCLE
    x0 = (BOARD_X[0] + BOARD_X[1]) / 2.0
    marks = [BOARD_AT_TABLE, BOARD_LIFT, BOARD_CARRY, BOARD_OVER, BOARD_RISE, BOARD_TIP, BOARD_BACK]
    names = ["table", "lift", "carry", "over", "rise", "tip", "back"]
    for m, name in zip(marks, names):
        if u < m:
            k = u / m
            break
        u -= m
    if name == "table":
        return x0, TABLE_Y, 0.0, name
    if name == "lift":
        return x0, TABLE_Y + 1.5 * ease(k), 0.0, name
    if name == "carry":
        return lerp(x0, OVER_HOB[0], ease(k)), lerp(TABLE_Y + 1.5, OVER_HOB[1], ease(k)), 0.0, name
    if name == "over":
        return lerp(OVER_HOB[0], OVER_HOB[0] + 1.5, k), OVER_HOB[1], 0.0, name
    if name == "rise":
        return lerp(OVER_HOB[0] + 1.5, POTS[b][0] - POT_R, ease(k)), lerp(OVER_HOB[1], POT_RIM + 0.4, ease(k)), 0.0, name
    if name == "tip":
        return POTS[b][0] - POT_R, POT_RIM + 0.4, 45.0 * ease(k), name
    return lerp(POTS[b][0] - POT_R, x0, ease(k)), lerp(POT_RIM + 0.4, TABLE_Y, ease(k)), 0.0, name


BOARD_HALF = BOARD_CYCLE / len(BOARDS_Z)
BOARD_WAIT = wait_for(BOARD_HALF - BOARD_AT_TABLE, BOARD_HALF) + BOARD_AT_TABLE / 2.0   # for a board, then for it to go
BOARD_RIDE = BOARD_LIFT + BOARD_CARRY + 0.5
BOARD_LATE_P, BOARD_LATE = 0.15, DOWN + 0.3        # jumped off over the pot's side: down on the strip
BOARD_SOUP_P = 0.04
BOARD_PIT_P = 0.04                                 # shoved off over the ash pit
BOARD_SOUP = KV_DELAY + BOARD_WAIT + BOARD_RIDE + BOARD_OVER + BOARD_RISE + BOARD_TIP
BOARD_PIT = fall(4.0) + KV_DELAY + BOARD_WAIT + BOARD_LIFT + BOARD_CARRY / 2.0

# ---------------------------------------------------------------- ④ the pan tosses (the range's front strip)
# The saucier (on the floor west of the range) keeps three wide pans (3.4 m, rim 0.6 m) going on the strip's burners
# and tosses them in turn, one every 1.6 s: the pan lifts and sizzles louder (0.5 s, the warning), then flicks (0.7 s) -
# whatever is in it goes up 3.5 m. Mostly it comes down in the pan again; now and then over the rail into the stoking
# trench (a KillVolume: back to the strip's start). The pans fill the strip (0.3 m beside them - no way past).
PANS_Z = [78.0, 83.5, 89.0]
PAN_D, PAN_RIM = 3.4, 0.6
TOSS_EVERY, TOSS_WARN, TOSS = 1.6, 0.5, 0.7
TOSS_ORDER = [0, 2, 1]
PAN_CYCLE = TOSS_EVERY * len(PANS_Z)
TOSS_H = 3.5
SAUCIER = (24.0, 84.0)


def pan_state(i, t):
    u = (t - TOSS_ORDER.index(i) * TOSS_EVERY) % PAN_CYCLE
    if u < TOSS_WARN:
        return "warn"
    if u < TOSS_WARN + TOSS:
        return "toss"
    return "still"


PAN_CROSS = (PAN_D + PAWN_W) / RUN + 2 * 0.3       # in over the rim, across, out
PAN_WAIT = wait_for(TOSS_WARN + TOSS + PAN_CROSS, PAN_CYCLE)
PAN_P = 0.10
PAN_IN, PAN_OUT_P = 2.0 * fall(TOSS_H) + DOWN + 0.6, 0.2
PAN_OUT = fall(TOSS_H + HOB_Y) + KV_DELAY + (PANS_Z[1] - 66.0) / RUN
PAN_COST = (1.0 - PAN_OUT_P) * PAN_IN + PAN_OUT_P * PAN_OUT

# ---------------------------------------------------------------- the firewood stack and the pot stair (no device)
STEP_H, STEP_D = 0.55, 1.2
WOOD_STEPS = int(round((MANTLE_Y - HOB_Y) / STEP_H))
POT_STEPS = int(round((SERVE_Y - MANTLE_Y) / STEP_H))
WOOD = (STRIP[0], STRIP[1], 90.0, 90.0 + WOOD_STEPS * STEP_D)

# ---------------------------------------------------------------- ⑤ the loose roasts (the mantel; the catch-up stretch)
# The mantel is open in five places (6 m each): the spit racks. In each, the hearth keeper has hung two roasts just
# done (5 m long, 2 m thick) side by side on their spits, front and back, to keep warm over the fire. The spit rests
# in notches 0.7 m below the shelf, so a roast's back stands 0.3 m above it: step on and walk along it. The two look
# the same; one's twine has burnt through in the middle - it is free on the spit, and once someone stands on its
# middle (the walk along it has to), 0.25 s later it swings round the spit (0.4 s) and drops him into the smoke over
# the fire: a KillVolume 3 m under the mantel with its own respawn delay (3 s - the smoke clears, he is back on the
# mantel piece he stood on, sooty; each piece is a checkpoint). The 8 m rule alone would put him back at once (3.8 s
# for a wrong roast, too cheap: the leader caught in only half the rounds). That roast then hangs pale side up,
# dripping, for the round; the hearth keeper bastes the good one after the first crossing (it shines). Which is
# which is the section's seed: the same for the whole round on every PC.
GAP, PIECE = 6.0, 2.0
LANDING = (30.0, 38.0)                             # the mantel's east end, over the firewood stack's top
GAPS_X = [(LANDING[0] - GAP - k * (GAP + PIECE), LANDING[0] - k * (GAP + PIECE)) for k in range(5)]
WEST_END = (GAPS_X[-1][0] - 4.0, GAPS_X[-1][0])
ROAST_LANES = [(MANTLE_Z[0], MANTLE_Z[0] + 2.0), (MANTLE_Z[0] + 2.0, MANTLE_Z[1])]   # front, back
ROAST_L, ROAST_D, SPIT_DROP = 5.0, 2.0, 0.7
ROAST_MOUNT, ROAST_TO_MID, ROAST_SETTLE, ROAST_FLIP = 0.4, 1.0, 0.25, 0.4
SMOKE_TOP, SMOKE_DELAY = MANTLE_Y - 3.0, 3.0
ROAST_FALL = MANTLE_Y + 0.3 - SMOKE_TOP
ROAST_COST = ROAST_MOUNT + ROAST_TO_MID + ROAST_SETTLE + ROAST_FLIP + fall(ROAST_FALL) + SMOKE_DELAY
ROAST_KNOWN = 1.5                                  # a gap once known: onto the shining roast and along it
LEAD = 10.0
KEEPER = (20.0, 96.0)


def roast_answer(seed):
    # The good lane (0 front, 1 back) of each gap, from the section's seed.
    rng = random.Random(seed * 7919 + 1063)
    return [rng.randrange(2) for _ in GAPS_X]


def binom(n, k):
    return math.comb(n, k) / 2.0 ** n


def follow(n, c, lead=LEAD):
    # catch-up.md, the two-runner model: expected gap on leaving and the chance of being caught.
    gap = sum(binom(n, k) * max(0.0, lead - k * c) for k in range(n + 1))
    caught = sum(binom(n, k) for k in range(n + 1) if k * c >= lead)
    return gap, caught


ROAST_GAP, ROAST_CAUGHT = follow(len(GAPS_X), ROAST_COST)
ROAST_ALONE = len(GAPS_X) * 0.5 * ROAST_COST

# ---------------------------------------------------------------- checkpoints
CHECKPOINTS = [("입구", 0.0, GALLERY_Y, 1.5), ("작업대 서쪽 끝 (펌프 위)", -29.0, TABLE_Y, 63.1),
               ("작업대 동쪽 끝 (도마 앞)", 19.0, TABLE_Y, 63.1), ("화구 앞 띠 남쪽", 36.0, HOB_Y, 66.0),
               ("맨틀 들머리", 34.0, MANTLE_Y, 102.0)] + \
              [("맨틀 토막 %d" % (k + 1), GAPS_X[k][0] - PIECE / 2.0, MANTLE_Y, 102.0) for k in range(4)] + \
              [("맨틀 서쪽 끝", WEST_END[0] + 2.0, MANTLE_Y, 102.0)]

# ---------------------------------------------------------------- the way (x, y, z, label, how)
WAY = [
    (0.0, GALLERY_Y, 0.0, "입구", "run"), (0.0, GALLERY_Y, 4.0, "시종 회랑", "run"), (-27.0, GALLERY_Y, 4.0, "", "run"),
    (DRUM_X, TIER_Y[0], 9.0, "접시 선반", "run"), (DRUM_X, TIER_Y[1], RACK_Z[0] + 1.0, "", "drop"),
    (DRUM_X, TIER_Y[2], RACK_Z[1] + 1.0, "", "drop"), (DRUM_X, FLOOR, RACK_Z[2] + 1.0, "세척장", "drop"),
    (DRUM_X, DRUM_FLOOR, DRUM_Z0, "솥 굴", "run"), (DRUM_X, DRUM_FLOOR, DRUM_Z0 + TUNNEL, "", "tunnel"),
    (DRUM_X, FLOOR, LOW_END[1], "펌프", "run"), (DRUM_X, HIGH_END[0], HIGH_END[1], "", "ride"),
    (DRUM_X, TABLE_Y, 63.1, "작업대", "drop"), (19.5, TABLE_Y, 63.1, "", "run"),
    (23.5, TABLE_Y, BOARDS_Z[0], "도마", "run"), (OVER_HOB[0], OVER_HOB[1], BOARDS_Z[0], "", "ride"),
    (36.0, HOB_Y, 64.5, "화구", "drop"), (36.0, HOB_Y, PANS_Z[0] - PAN_D / 2.0 - 0.3, "팬", "run"),
    (36.0, HOB_Y, PANS_Z[-1] + PAN_D / 2.0 + 0.3, "", "pans"), (36.0, HOB_Y, WOOD[2], "땔감 더미", "run"),
    (36.0, MANTLE_Y, WOOD[3], "", "steps"), (LANDING[0] + 1.0, MANTLE_Y, 102.0, "맨틀", "run"),
    (WEST_END[0] + 2.0, MANTLE_Y, 102.0, "", "roasts"), (SERVE[1], SERVE_Y, 102.0, "냄비 계단", "steps"),
    (EXIT[0], SERVE_Y, 106.0, "배식대", "run"), (EXIT[0], EXIT[1], EXIT[2], "출구", "run"),
]
BEAT_AT = {"①": (3, 4, 0.5), "②": (7, 8, 0.12), "②→③": (9, 10, 0.0), "③": (11, 12, 0.45), "③→④": (13, 14, 0.55),
           "④": (16, 17, 0.5), "⑤": (20, 21, 0.35), "⑥": (21, 22, 0.5)}   # (way point, next, how far along)


def beat_point(code):
    i, j, f = BEAT_AT[code]
    a, b = WAY[i], WAY[j]
    d = sum(seg(p, q)[0] for p, q in zip(WAY[:i], WAY[1:i + 1])) + f * seg(a, b)[0]
    return lerp(a[0], b[0], f), lerp(a[1], b[1], f), lerp(a[2], b[2], f), d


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


# ---------------------------------------------------------------- stamina (climbing drains 1 a second while moving)
PITCHES = (
    ("②→③ 펌프의 물관 (손잡이를 놓쳤을 때)", PIPE),
)


def cost(metres):
    return metres / CLIMB_UP / STAMINA


# ---------------------------------------------------------------- the time budget (the grand stair hall's way of counting)
# move = the way at a run plus drops, hops, rides and steps; wait = for the device, on average; fail = chance x cost;
# read = looking.
BUDGET = (
    ("입구 → 시종 회랑", leg(0, 3), leg(0, 3) / RUN, 0.0, 0.0, 0.0),
    ("① 접시 꽂이", leg(3, 6), leg(3, 6) / RUN + 3 * fall(RACK_DROP), 3 * RACK_WAIT, 3 * RACK_P * RACK_COST, 0.5),
    ("② 눕힌 솥 굴", leg(6, 8), leg(6, 7) / RUN + TUNNEL_TIME, BRUSH_MEET * BRUSH_WAIT + TURN_MEET * TURN_WAIT,
     BRUSH_MEET * BRUSH_P * BRUSH_COST + DRUMS * SLIP_P * SLIP_COST, 0.5),
    ("②→③ 펌프 손잡이", leg(8, 11), leg(8, 9) / RUN + PUMP_LIFT + fall(HIGH_END[0] - TABLE_Y), PUMP_WAIT, PUMP_P * PUMP_COST, 0.3),
    ("③ 송송 써는 칼", leg(11, 12), leg(11, 12) / RUN, len(CHOP_X0) * CHOP_WAIT, len(CHOP_X0) * CHOP_P * CHOP_COST, 0.5),
    ("③→④ 도마째 솥으로", leg(12, 15), leg(12, 13) / RUN + BOARD_RIDE, BOARD_WAIT,
     BOARD_LATE_P * BOARD_LATE + BOARD_SOUP_P * BOARD_SOUP + BOARD_PIT_P * BOARD_PIT, 0.5),
    ("화구 앞 띠", leg(15, 16), leg(15, 16) / RUN, 0.0, 0.0, 0.0),
    ("④ 팬 뒤집기", leg(16, 17), leg(16, 17) / RUN + len(PANS_Z) * 2 * 0.3, len(PANS_Z) * PAN_WAIT, len(PANS_Z) * PAN_P * PAN_COST, 0.5),
    ("땔감 더미 계단", leg(17, 19), leg(17, 18) / RUN + max(WOOD_STEPS * JUMP_AIR, leg(18, 19) / RUN), 0.0, 0.0, 0.0),
    ("⑤ 헐거운 통구이 (다 드러난 뒤)", leg(19, 21), leg(19, 21) / RUN + len(GAPS_X) * ROAST_KNOWN, 0.0, 0.0, 1.0),
    ("⑥ 냄비 계단 → 출구", leg(21, len(WAY) - 1), max(POT_STEPS * JUMP_AIR, leg(21, 22) / RUN) + leg(22, len(WAY) - 1) / RUN, 0.0, 0.0, 0.0),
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
    print("## numbers (royal_kitchen_layout.py)\n")
    print("- 길 %.0f m(평면 %.0f m), 입구 (0, %.0f, 0) → 출구 (%.0f, %.1f, %.0f), 구간 %.0f × %.0f m, 천장 32 m" % (
        total, level, GALLERY_Y, EXIT[0], EXIT[1], EXIT[2], ROOM[1] - ROOM[0], ROOM[3] - ROOM[2]))
    print("- 층(주방 바닥 0): 회랑 %.0f · 선반 %.1f · %.1f · %.1f · 작업대 %.1f · 화구 %.1f · 맨틀 %.1f · 배식대 %.1f · 아궁이 도랑 %.0f m" % (
        GALLERY_Y, TIER_Y[0], TIER_Y[1], TIER_Y[2], TABLE_Y, HOB_Y, MANTLE_Y, SERVE_Y, PIT_Y))
    print("- 솥 굴 속 앞으로 가는 빠르기 %.2f m/s(바닥이 옆으로 %.1f m/s), 굴 %.0f m를 %.1f초" % (INSIDE, ROLL_V, TUNNEL, TUNNEL_TIME))
    print("- 펌프 손잡이 끝: 낮을 때 높이 %.2f m (z %.1f) · 높을 때 %.2f m (z %.1f)" % (LOW_END[0], LOW_END[1], HIGH_END[0], HIGH_END[1]))
    print("- 칼잡이 앞을 지나는 데 %.2f초, 출발할 수 있는 창 %.2f초 / %.1f초" % (CHOP_CROSS, CHOP_WIN, CHOP_CYCLE))
    print("- 맨틀: 들머리 x %.0f ~ %.0f, 끊긴 칸 %s, 서쪽 끝 x %.0f ~ %.0f" % (
        LANDING[0], LANDING[1], " · ".join("%.0f ~ %.0f" % g for g in GAPS_X), WEST_END[0], WEST_END[1]))
    print()
    print("| 장치 | 주기 · 창 | 예고 | 한 번 실패한 값 |")
    print("| --- | --- | --- | --- |")
    print("| ① 접시 꽂이 %d줄(줄마다 틈 자리 %d, 틈 %.1f m) | 줄마다 %.0f초에 두 틈이 번갈아 %.1f초씩 열린다, 줄끼리 %.0f초 엇갈림 | 젖은 접시가 틈 위에 들린 %.1f초(물이 떨어진다) | 아랫단 대신 뒤로 밀려 약 %.1f초 |" % (
        len(RACK_Z), len(GAP_X), GAP_W, RACK_CYCLE, RACK_OPEN, RACK_AT[1], RACK_WARN, RACK_COST))
    print("| ② 솥 굴(%d개, 지름 %.0f m · 길이 %.0f m, 사이 %.1f m) | 바닥이 옆으로 %.1f m/s, %.0f초마다 반대로(멈춤 %.1f초); 솔이 %.1f초마다 틈 하나로 들어와 %.0f m 문지르고 나간다 | 손을 바꿔 잡는 %.1f초 · 솔이 틈에 들어오는 소리 | 솔에 밀려 넘어짐 약 %.1f초 · 미끄러져 구름 약 %.1f초 |" % (
        DRUMS, DRUM_D, DRUM_L, DRUM_GAP, ROLL_V, ROLL_HALF, ROLL_STOP, BRUSH_IN + BRUSH_OUT, BRUSH_REACH, ROLL_WARN, BRUSH_COST, SLIP_COST))
    print("| ②→③ 펌프 손잡이(%.0f m, 끝 %.1f → %.1f m) | %.1f초마다 한 번 젓는다 — 오르기 %.1f · 위 %.1f · 내리기 %.1f · 아래 %.1f초, 한 번에 %d명 | 펌프 담당이 손잡이를 잡는다 | 떨어져 넘어짐 약 %.1f초 · 놓치면 물관 %.1f m |" % (
        HANDLE_L, LOW_END[0], HIGH_END[0], PUMP_CYCLE, PUMP_LIFT, PUMP_TOP, PUMP_DOWN, PUMP_LOW, PUMP_RIDERS, PUMP_COST, PIPE))
    print("| ③ 칼잡이 %d명(날 %.1f m) | %.1f초마다: %.2f초 간격으로 %d번 썰며 %.1f m씩 다가오고(%.1f초), %.1f초 멈춤 | 칼을 드는 손 · '통' 소리 | 칼 옆면에 튕겨 약 %.1f초 |" % (
        len(CHOP_X0), CHOP_BLADE, CHOP_CYCLE, CHOP_EVERY, CHOP_N, CHOP_STEP, CHOP_BUSY, CHOP_PAUSE, CHOP_COST))
    print("| ③→④ 도마 %d장(%.0f × %.0f m, %d명) | 한 장 %.0f초 주기(작업대에 %.1f초), 둘이 %.1f초 엇갈림 · 화구 위 %.1f초가 뛰어내릴 때 | 칼잡이가 도마 끝을 잡는다 | 늦게 뛰면 넘어짐 약 %.1f초 · 솥에 빠지면 약 %.0f초 · 아궁이 도랑 약 %.0f초 |" % (
        len(BOARDS_Z), BOARD_SIZE[0], BOARD_SIZE[1], BOARD_RIDERS, BOARD_CYCLE, BOARD_AT_TABLE, BOARD_HALF, BOARD_OVER, BOARD_LATE, BOARD_SOUP, BOARD_PIT))
    print("| ④ 팬 %d개(%.1f m, 테 %.1f m) | %.1f초마다 하나씩 차례로(한 팬은 %.1f초마다) | 팬이 들리고 지글거림이 커지는 %.1f초 | 팬에 도로 약 %.1f초 · 난간 밖(아궁이 도랑)이면 약 %.0f초 |" % (
        len(PANS_Z), PAN_D, PAN_RIM, TOSS_EVERY, PAN_CYCLE, TOSS_WARN, PAN_IN, PAN_OUT))
    print("| ⑤ 통구이 %d칸 × 2 | 감춰진 정답(씨앗) | 없음 — 겉모습과 움직임이 같다 | 불 위의 연기 속으로 떨어져 방금 선 토막에서 약 %.1f초 |" % (len(GAPS_X), ROAST_COST))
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
    print("- 보통 한 명 %.0f초(%s), 열두 명 ×%.2f → %.0f초(%s). 대계단 설계 예산 %.0f초, 대연회장 %.0f초." % (
        t, clock(t), CROWD, t * CROWD, clock(t * CROWD), STAIR_HALL, BANQUET))
    print("- 선두 혼자 ⑤에서 잃는 기대 시간 %d × ½ × %.1f = %.1f초(구간의 %.0f %%), 다섯 칸을 다 맞힐 확률 %.1f %%." % (
        len(GAPS_X), ROAST_COST, ROAST_ALONE, 100 * ROAST_ALONE / t, 100 * 0.5 ** len(GAPS_X)))
    print("- 10초 앞선 선두: 나갈 때 기대 격차 %.2f초, 따라잡히는 판 %.0f %%." % (ROAST_GAP, 100 * ROAST_CAUGHT))
    print()
    print("| 체크포인트 | 자리 (x, y, z) — y는 주방 바닥에서 |")
    print("| --- | --- |")
    for n, (name, x, y, z) in enumerate(CHECKPOINTS):
        print("| %d %s | (%.1f, %.1f, %.1f) |" % (n, name, x, y, z))
    print()
    print("seed 1 answer (good lane per gap, 0 front):", roast_answer(1), " seed 2:", roast_answer(2))


# ---------------------------------------------------------------- the drawing
INK, PAPER, WOOD_C, WOOD2, STONE, IRON, COPPER, BRICK, CREAM, SLATE, WATER, RED, GREEN, BLUE, ORANGE, PURPLE, GOLD, PIT = (
    "#2b2622", "#fbf6ea", "#d9b98d", "#b98a5a", "#d9d2c3", "#6b6f78", "#c8814a", "#b0603c", "#f1e6cf", "#8fa0ad",
    "#a9d3e6", "#c8472f", "#3f8a4e", "#3f6fb5", "#e8853a", "#8a5cc2", "#c9972e", "#5a4a3c")
BEATS = [("①", "접시 꽂이", BLUE), ("②", "눕힌 솥 굴", COPPER), ("②→③", "펌프 손잡이", SLATE), ("③", "송송 써는 칼", RED),
         ("③→④", "도마째 솥으로", GOLD), ("④", "팬 뒤집기", ORANGE), ("⑤", "헐거운 통구이", PURPLE), ("⑥", "냄비 계단", GREEN)]


def esc(s):
    return str(s).replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def draw(path):
    out = []
    W, H = 1600, 1000
    S = 7.0                                          # px a metre on the plan
    PX, PZ = 40.0, 76.0                              # the plan's top-left on the page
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

    text(40, 34, "2-5 왕궁 주방 — 설계 v0.1 (R1067): 위에서 본 배치 · 길을 따라 본 높이 · 시간 예산", 22, INK, True)
    text(40, 56, "설계를 그린 것이지 게임 화면이 아니다 · 손계산 · 사람이 달려 본 적 없음 · 숫자는 royal_kitchen_layout.py 한 곳에 · 높이는 주방 바닥에서", 12, "#6a5f52")

    # ---- plan: the room and the cooks' floor (not the way)
    rect(ROOM, "#efe6d2", "#8a7a62", 1.2)
    for b, lab in (((-20.0, 26.0, 30.0, 52.0), "요리사들의 손질대"), ((-24.0, 26.0, 72.0, 94.0), "칼잡이들의 바닥 · 밀가루 자루 · 고기 걸이"),
                   ((-24.0, 4.0, 12.0, 26.0), "")):
        rect(b, "#e4d8bd", "#9a8a6a", 0.8, 0.9, "3 2")
        if lab:
            text(X((b[0] + b[1]) / 2), Z((b[2] + b[3]) / 2) + 4, lab, 9, "#6a5a3a", False, "middle")
    circle(X(14.0), Z(19.0), 8.0 * S, BRICK, INK, 1.0, 0.55)
    text(X(14.0), Z(19.0) + 4, "빵 화덕", 10, "#ffffff", True, "middle")
    # gallery
    rect(GALLERY, CREAM, INK, 1.4)
    rect((GALLERY[1], ROOM[1], 0.0, 8.0), "#5a5048", INK, 1.0)
    text(X(30.0), Z(4.0) + 4, "닫힌 회랑", 9, "#ffffff", False, "middle")
    line(X(GALLERY[0]), Z(8.0), X(GALLERY[1]), Z(8.0), INK, 2.4)
    text(X(-12.0), Z(5.6) + 4, "시종 회랑 10 m (난간 1.2 m)", 10, INK, True, "middle")
    # dresser and its racks
    rect(DRESSER, WOOD_C, INK, 1.4)
    for k, rz in enumerate(RACK_Z):
        rect((DRESSER[0], DRESSER[1], rz - 4.0, rz), WOOD_C, INK, 0.6, 1.0 - 0.12 * k)
        for s in range(int((DRESSER[1] - DRESSER[0]) / SLOT)):
            xx = DRESSER[0] + 0.15 + s * SLOT
            if any(abs(xx - gx) < GAP_W / 2.0 for gx in GAP_X[:1]) and k != 1:
                continue
            if abs(xx - GAP_X[1]) < GAP_W / 2.0 and k == 1:
                continue
            line(X(xx), Z(rz) - 2.5, X(xx), Z(rz) + 2.5, "#ffffff", 1.4)
        line(X(DRESSER[0]), Z(rz), X(DRESSER[1]), Z(rz), BLUE, 1.0)
        text(X(DRESSER[0]) - 4, Z(rz - 2.0) + 4, "%.1f" % TIER_Y[k], 9, INK, False, "end")
    text(X(DRESSER[0]) - 4, Z(RACK_Z[2] + 1.6) + 4, "0", 9, INK, False, "end")
    circle(X(WASHER_PLATES[0]), Z(WASHER_PLATES[1]), 9, "#ffffff", BLUE, 1.6)
    text(X(WASHER_PLATES[0]) + 13, Z(WASHER_PLATES[1]) + 4, "설거지 담당(접시)", 9, BLUE, True)
    # scullery
    rect(SINK, WATER, INK, 1.2)
    text(X(-36.0), Z(40.0), "돌 개수대 4.4 m", 9, "#2f6f8f", True, "middle")
    out[-1] = out[-1].replace('<text ', '<text transform="rotate(-90 %.1f %.1f)" ' % (X(-36.0), Z(40.0)))
    rect((LANE[0], LANE[1], 20.0, 61.0), STONE, INK, 0.8)
    rect(PARTITION, "#7d8c98", INK, 0.8)
    for i in range(DRUMS):
        z0, z1 = drum_z(i)
        rect((DRUM_X - DRUM_D / 2, DRUM_X + DRUM_D / 2, z0, z1), COPPER, INK, 1.0)
        rect((DRUM_X - 1.0, DRUM_X + 1.0, z0, z1), "#8a5a36", "none", 0, 0.5)
        line(X(DRUM_X + DRUM_D / 2) + 3, Z(z0 + 1.0), X(DRUM_X + DRUM_D / 2) + 3, Z(z1 - 1.0), INK, 1.0, None, True)
    for g in range(DRUMS - 1):
        zg = drum_z(g)[1] + DRUM_GAP / 2.0
        if g == BRUSH_ORDER[0]:
            line(X(SCRUBBER[0]), Z(SCRUBBER[1]), X(DRUM_X), Z(zg), "#8a6a4a", 3.0)
            rect((DRUM_X - 1.2, DRUM_X + 1.2, zg - 0.4, zg + 0.4), GOLD, INK, 0.8)
    circle(X(SCRUBBER[0]), Z(SCRUBBER[1]), 9, "#ffffff", COPPER, 1.6)
    text(X(SCRUBBER[0]) - 8, Z(SCRUBBER[1]) + 22, "솥 닦는 설거지 담당 (크랭크 · 솔)", 9, COPPER, True)
    # pump
    circle(X(PUMP[0]), Z(PUMP[1]), 0.9 * S, IRON, INK, 1.0)
    line(X(PUMP[0]), Z(PUMP[1]), X(PUMP[0]), Z(HIGH_END[1]), SLATE, 4.0)
    circle(X(PUMP[0]), Z(LOW_END[1]), 3.5, "#ffffff", SLATE, 1.4)
    line(X(SINK[1] - 0.6), Z(PUMP[1]), X(SINK[1] - 0.6), Z(WORKTABLE[2] + 2.0), "#4a6a7a", 3.0)
    circle(X(PUMP_HAND[0]), Z(PUMP_HAND[1]), 9, "#ffffff", SLATE, 1.6)
    text(X(PUMP_HAND[0]) + 13, Z(PUMP_HAND[1]) + 4, "펌프 담당", 9, SLATE, True)
    # worktable
    rect(WORKTABLE, CREAM, INK, 1.4)
    rect(SHELF, "#a07850", INK, 0.6)
    rect((WORKTABLE[0], BOARD_X[0] - 1.0, BOARD_LANE[0], BOARD_LANE[1]), "#e9cf9a", INK, 0.6)
    rect((WORKTABLE[0], BOARD_X[0] - 1.0, BOARD_LANE[1], WORKTABLE[3]), "#d9e4c4", INK, 0.5, 0.9)
    for i, x0 in enumerate(CHOP_X0):
        for k in range(CHOP_N):
            xx = x0 - k * CHOP_STEP
            line(X(xx), Z(BOARD_LANE[0]) + 1, X(xx), Z(BOARD_LANE[1]) - 1, RED, 1.6)
        circle(X(x0 - 0.9), Z(WORKTABLE[3] + 3.0), 9, "#ffffff", RED, 1.6)
        text(X(x0 - 0.9), Z(WORKTABLE[3] + 3.0) + 4, "칼", 9, RED, True, "middle")
    text(X(-2.0), Z(WORKTABLE[3] + 6.2) + 4, "칼잡이 넷", 9, RED, True, "middle")
    text(X(-2.0), Z(WORKTABLE[2]) + 13, "↑ 작업대 남쪽 가장자리: 양념 단지 선반 (높이 3 m)", 9, "#6a4a2a")
    for b, bz in enumerate(BOARDS_Z):
        rect((BOARD_X[0], BOARD_X[1], bz - BOARD_SIZE[1] / 2, bz + BOARD_SIZE[1] / 2), "#e2b66a", INK, 1.2)
        line(X(BOARD_X[1]) + 2, Z(bz), X(POTS[b][0] - POT_R) - 2, Z(POTS[b][1]), GOLD, 1.6, "5 3", True)
    circle(X(23.5), Z(WORKTABLE[3] + 3.0), 9, "#ffffff", GOLD, 1.6)
    text(X(23.5), Z(WORKTABLE[3] + 6.4) + 4, "도마 나르는 칼잡이 둘", 9, GOLD, True, "end")
    # ash pit and range
    rect(ASH_PIT, PIT, INK, 1.0, 0.9)
    text(X(31.0), Z(70.0), "아궁이 도랑 −4 m", 9, "#ffffff", True, "middle")
    out[-1] = out[-1].replace('<text ', '<text transform="rotate(-90 %.1f %.1f)" ' % (X(31.0), Z(70.0)))
    rect(HOB, IRON, INK, 1.4)
    rect((STRIP[0], STRIP[1], HOB[2], WOOD[2]), "#9aa0a8", INK, 0.8)
    line(X(STRIP[0]), Z(HOB[2]), X(STRIP[0]), Z(HOB[3]), INK, 2.4)
    for (px, pz) in POTS:
        circle(X(px), Z(pz), POT_R * S, COPPER, INK, 1.2)
        text(X(px), Z(pz) + 4, "솥", 10, "#ffffff", True, "middle")
    for b in range(3):
        circle(X(44.0), Z(84.0 + b * 4.0), 1.4 * S, "#e9853a", INK, 0.6, 0.55)
    for i, pz in enumerate(PANS_Z):
        circle(X(36.0), Z(pz), PAN_D / 2 * S, "#3a3a3a", INK, 1.2)
        line(X(36.0 - PAN_D / 2), Z(pz), X(SAUCIER[0] + 1.0), Z(pz), "#3a3a3a", 2.4)
    circle(X(SAUCIER[0]), Z(SAUCIER[1]), 9, "#ffffff", ORANGE, 1.6)
    text(X(SAUCIER[0]), Z(SAUCIER[1] - 4.5) + 4, "소스 담당", 9, ORANGE, True, "middle")
    text(X(44.0), Z(78.5) + 4, "화구 7.4 m", 10, "#ffffff", True, "middle")
    for s in range(WOOD_STEPS):
        rect((STRIP[0], STRIP[1], WOOD[2] + s * STEP_D, WOOD[2] + (s + 1) * STEP_D), "#a8743e", INK, 0.4, 0.45 + 0.06 * s)
    # hearth and mantel
    rect(HEARTH, BRICK, INK, 1.4)
    rect((HEARTH[0], HEARTH[1], MANTLE_Z[1], HEARTH[3]), "#7a3c22", INK, 0.6)
    rect((LANDING[0], LANDING[1], MANTLE_Z[0], MANTLE_Z[1]), STONE, INK, 1.0)
    rect((WEST_END[0], WEST_END[1], MANTLE_Z[0], MANTLE_Z[1]), STONE, INK, 1.0)
    for k, (g0, g1) in enumerate(GAPS_X):
        rect((g0, g1, MANTLE_Z[0], MANTLE_Z[1]), "#f0a040", INK, 0.6, 0.55)
        for lane in ROAST_LANES:
            zc = (lane[0] + lane[1]) / 2.0
            line(X(g0), Z(zc), X(g1), Z(zc), "#6a4a3a", 1.2)
            rect((g0 + 0.5, g1 - 0.5, lane[0] + 0.15, lane[1] - 0.15), "#a0522d", INK, 0.8)
        if k < 4:
            rect((g0 - PIECE, g0, MANTLE_Z[0], MANTLE_Z[1]), STONE, INK, 1.0)
    text(X(17.0), Z(MANTLE_Z[1] + 4.0) + 4, "큰 화덕 — 맨틀 %.1f m · 끊긴 칸마다 통구이 둘" % MANTLE_Y, 10, "#ffffff", True, "middle")
    circle(X(KEEPER[0]), Z(KEEPER[1]), 9, "#ffffff", PURPLE, 1.6)
    text(X(KEEPER[0]) + 13, Z(KEEPER[1]) + 4, "화덕지기", 9, PURPLE, True)
    for s in range(POT_STEPS):
        x1 = WEST_END[0] - s * (WEST_END[0] - SERVE[1]) / POT_STEPS
        x0 = WEST_END[0] - (s + 1) * (WEST_END[0] - SERVE[1]) / POT_STEPS
        rect((x0, x1, MANTLE_Z[0], MANTLE_Z[1]), "#8a8f96", INK, 0.5, 0.5 + 0.05 * s)
    rect(SERVE, CREAM, INK, 1.4)
    rect(LIFT, "#ffffff", INK, 0.8)
    text(X((LIFT[0] + LIFT[1]) / 2), Z(109.0) + 3, "승강기", 8, INK, False, "middle")
    text(X(-30.0), Z(100.0) + 4, "배식대 %.1f m" % SERVE_Y, 10, INK, True, "middle")
    # checkpoints
    for n, (name, x, y, z) in enumerate(CHECKPOINTS):
        poly([(X(x), Z(z) - 7), (X(x) + 6, Z(z)), (X(x), Z(z) + 7), (X(x) - 6, Z(z))], GREEN, "#ffffff", 1.0)
        text(X(x), Z(z) + 3.5, "%d" % n, 8, "#ffffff", True, "middle")
    # the way
    pts = " L".join("%.1f,%.1f" % (X(p[0]), Z(p[2])) for p in WAY)
    out.append('<path d="M%s" fill="none" stroke="%s" stroke-width="2.6" stroke-linejoin="round" opacity="0.9"/>' % (pts, RED))
    for code, name, col in BEATS:
        p = beat_point(code)
        dx = 20 if code == "②→③" else 0
        circle(X(p[0]) + dx, Z(p[2]), 11 if len(code) == 1 else 15, "#ffffff", col, 2.2)
        text(X(p[0]) + dx, Z(p[2]) + 4, code, 11 if len(code) == 1 else 9, col, True, "middle")
    text(X(0), Z(0) + 16, "입구 (0, 10, 0)", 10, INK, True, "middle")
    text(X(EXIT[0]), Z(EXIT[2]) - 6, "출구 (%.0f, %.1f, %.0f) — 북쪽" % EXIT, 10, INK, True, "middle")
    line(X(-36), Z(-0.5) + 22, X(-26), Z(-0.5) + 22, INK, 2.0)
    text(X(-31), Z(-0.5) + 18, "10 m", 9, INK, False, "middle")
    line(X(48), Z(8), X(48), Z(16), INK, 1.6, None, True)
    text(X(48), Z(5.5), "북", 10, INK, True, "middle")

    # ---- the legend and the beats, right of the plan
    LX = X(ROOM[1]) + 30
    text(LX, 92, "비트", 15, INK, True)
    for n, (code, name, col) in enumerate(BEATS):
        circle(LX + 10, 112 + n * 22, 9, "#ffffff", col, 2.0)
        text(LX + 10, 116 + n * 22, code if len(code) == 1 else "→", 10, col, True, "middle")
        text(LX + 26, 116 + n * 22, "%s %s" % (code, name), 12)
    yy = 304
    for col, lab in ((RED, "길 (한 줄)"), (GREEN, "체크포인트 0 ~ 9"), (PIT, "아궁이 도랑 −4 m — 빠지면 체크포인트 2 · 3으로"),
                     ("#f0a040", "맨틀의 끊긴 칸 — 3 m 아래 연기 상자(3초)"), ("#e9cf9a", "작업대 위의 길 — 도마를 이어 깐 줄"), (COPPER, "눕힌 솥(위아래가 트인 찜통 몸통)")):
        out.append('<rect x="%.1f" y="%.1f" width="18" height="12" fill="%s" stroke="%s" stroke-width="0.8"/>' % (LX, yy - 10, col, INK))
        text(LX + 26, yy, lab, 11)
        yy += 20
    total, level = way_length()
    t = budget_total()
    notes = ["길 %.0f m · 보통 한 명 %.0f초 · 열두 명 %.0f초" % (total, t, t * CROWD),
             "선두 혼자 ⑤에서 평균 %.1f초를 더 잃는다(%.0f %%)" % (ROAST_ALONE, 100 * ROAST_ALONE / t),
             "10초 앞선 선두 → 평균 %.1f초, 따라잡히는 판 %.0f %%" % (ROAST_GAP, 100 * ROAST_CAUGHT),
             "꼭 올라야 하는 벽 없음 — 놓친 사람만 물관 %.1f m(폰 %.0f %%)" % (PIPE, 100 * cost(PIPE)),
             "겹치는 층 없음 — 먼저 내려갔다(10 → 0) 올라온다(→ 16.2)"]
    for n, s in enumerate(notes):
        text(LX, yy + 16 + n * 19, s, 12, INK, n == 0)

    # ---- the height along the way
    HX, HY, HW, HH = LX, 560.0, W - LX - 40, 200.0
    out.append('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" fill="#ffffff" stroke="#9a8f80" stroke-width="1"/>' % (HX, HY, HW, HH))
    text(HX, HY - 10, "길을 따라 본 높이 (m, 주방 바닥 0)", 14, INK, True)
    dist = [0.0]
    for a, b in zip(WAY, WAY[1:]):
        dist.append(dist[-1] + seg(a, b)[0])
    dmax = dist[-1]
    hx = lambda d: HX + 34 + d / dmax * (HW - 54)
    hy = lambda y: HY + HH - 28 - (y - PIT_Y) / (SERVE_Y + 2.0 - PIT_Y) * (HH - 46)
    for yv, lab in ((PIT_Y, "-4"), (0.0, "0"), (TABLE_Y, "4.4"), (HOB_Y, "7.4"), (GALLERY_Y, "10"), (MANTLE_Y, "11.8"), (SERVE_Y, "16.2")):
        line(hx(0), hy(yv), hx(dmax), hy(yv), "#e3dccd", 0.8)
        text(HX + 30, hy(yv) + 4, lab, 9, "#6a5f52", False, "end")
    # the ash pit and the fire under the roasts
    d0, d1 = dist[12] + (dist[13] - dist[12]) * 0.6, dist[14]
    out.append('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" fill="%s" opacity="0.8"/>' % (hx(d0), hy(0), hx(d1) - hx(d0), hy(PIT_Y) - hy(0), PIT))
    out.append('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" fill="#f0a040" opacity="0.30"/>' % (hx(dist[20]), hy(SMOKE_TOP), hx(dist[21]) - hx(dist[20]), hy(0) - hy(SMOKE_TOP)))
    text((hx(dist[20]) + hx(dist[21])) / 2, hy(SMOKE_TOP / 2) + 4, "불 · 연기 상자", 9, "#8a4a12", True, "middle")
    d = "M" + " L".join("%.1f,%.1f" % (hx(dd), hy(p[1])) for dd, p in zip(dist, WAY))
    out.append('<path d="%s" fill="none" stroke="%s" stroke-width="2.4"/>' % (d, RED))
    for code, name, col in BEATS:
        bx, yb, bz, dd = beat_point(code)
        circle(hx(dd), hy(yb) - 14, 9 if len(code) == 1 else 12, "#ffffff", col, 1.8)
        text(hx(dd), hy(yb) - 10, code, 9 if len(code) == 1 else 7, col, True, "middle")
    for n, (name, x, y, z) in enumerate(CHECKPOINTS):
        best = min(range(len(WAY)), key=lambda j: math.hypot(WAY[j][0] - x, WAY[j][2] - z) + abs(WAY[j][1] - y))
        dd = dist[best]
        if best + 1 < len(WAY) and WAY[best + 1][4] == "roasts":
            dd = dist[best] + (x - WAY[best][0]) / (WAY[best + 1][0] - WAY[best][0]) * (dist[best + 1] - dist[best])
        elif best >= 1 and WAY[best][4] == "roasts":
            dd = dist[best - 1] + (x - WAY[best - 1][0]) / (WAY[best][0] - WAY[best - 1][0]) * (dist[best] - dist[best - 1])
        poly([(hx(dd), hy(y) + 6), (hx(dd) + 5, hy(y) + 12), (hx(dd), hy(y) + 18), (hx(dd) - 5, hy(y) + 12)], GREEN)
    for m in range(0, int(dmax) + 1, 50):
        text(hx(m), HY + HH - 10, "%d m" % m, 9, "#6a5f52", False, "middle")

    # ---- the time budget
    BX, BY = LX, HY + HH + 46
    text(BX, BY - 12, "시간 예산 — 보통 한 명 (초): 이동 · 장치 대기 · 실패 손실 · 경계 읽기", 14, INK, True)
    scale = (W - BX - 60) / 50.0
    for n, row in enumerate(BUDGET):
        yb = BY + n * 13.5
        text(BX + 205, yb + 10, row[0], 10, INK, False, "end")
        x0 = BX + 212
        for v, col in ((row[2], "#e9dcc2"), (row[3], ORANGE), (row[4], RED), (row[5], SLATE)):
            if v > 0.05:
                out.append('<rect x="%.1f" y="%.1f" width="%.1f" height="11" fill="%s" stroke="%s" stroke-width="0.5"/>' % (x0, yb, v * scale * 0.55, col, INK))
                x0 += v * scale * 0.55
        text(x0 + 6, yb + 10, "%.0f" % row_total(row), 10, INK, True)
    yb = BY + len(BUDGET) * 13.5 + 16
    text(BX, yb, "합 %.0f초(%s) · 열두 명 ×%.2f → %.0f초 · 목표 150 ~ 180초 · 대계단 %.0f · 대연회장 %.0f" % (
        t, clock(t), CROWD, t * CROWD, STAIR_HALL, BANQUET), 12, INK, True)

    with open(path, "w", encoding="utf-8", newline="\r\n") as f:
        f.write('<svg xmlns="http://www.w3.org/2000/svg" width="%d" height="%d" viewBox="0 0 %d %d" '
                'font-family="Malgun Gothic, Noto Sans KR, sans-serif">' % (W, H, W, H))
        f.write('<defs><marker id="ar" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse">'
                '<path d="M0,0 L10,5 L0,10 z" fill="%s"/></marker></defs>' % INK)
        f.write('<rect width="100%%" height="100%%" fill="%s"/>\n' % PAPER)
        f.write("\n".join(out))
        f.write("\n</svg>\n")
    print("drawn %s (%d x %d)" % (path, W, H))


if __name__ == "__main__":
    report()
    if len(sys.argv) > 1:
        draw(sys.argv[1])

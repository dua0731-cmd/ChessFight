# The knight stables (나이트 마구간, Pawn Rush 1-4, early obstacle course, level design v0.1): the one place its numbers
# are worked out. Section frame: the entry's threshold is the origin, x east, y up, z north (the way in).
#
# The place: the royal stables on the day the king's knights ride out. A horseshoe of stable buildings round a yard:
# the south bar (two rows of stalls along an aisle), the west wing (stalls below, the hay loft above), the east wing
# (the forge below, its chimneys on the roof), a tower at the east wing's end, and the gatehouse the knights ride out
# through. In the yard, the round training ring with a cross-country ditch dug across it (and across the whole yard).
# The way (structure C, the user's pick, R1055): along the stall aisle west, up the hay to the west wing's loft, north
# through the loft, down a ramp into the ring, over the ditch on a training knight's leap, up the forge stair onto the
# east wing's roof, north past the chimneys, up the tack wall of the wing-end tower, west over the gatehouse bridge
# between the knights waiting to ride out, through the gatehouse to the exit.
#
#   python knight_stables_layout.py                 prints the tables (markdown, pasted into the design doc as they are)
#   python knight_stables_layout.py <plan.svg>      also draws the plan, the height along the way and the time budget
#
# The devices (R1056, the user's pick): ① stretching knights in the aisle, ①→② the hay bale stair, ② the loft's hay
# hatches, ③ the knights' L-leap over the ditch, ④ the forge chimneys' sparks, ⑤ the tack wall, ⑥ the bucking knights
# on the gatehouse bridge (the catch-up stretch). No easy way (the user, 12-09). The numbers are worked out by hand from
# the pawn's rules. R1064: the grey box is built from them (Assets/Scripts/PawnRush/KnightStablesBuilder*.cs, the times in
# KnightStablesMovers.cs's KnightStablesTimes) and checked in Edit mode and with stand-ins in Play; nobody has run it.
import math
import random
import sys


def ease(k):
    k = max(0.0, min(1.0, k))
    return k * k * (3.0 - 2.0 * k)


def lerp(a, b, k):
    return a + (b - a) * k


# ---------------------------------------------------------------- pawn numbers (RagdollTuning.asset, numbers.md)
RUN, SPRINT, CLIMB_UP, STAMINA, ROOK = 2.5, 3.6, 1.2, 8.0, 0.7   # ROOK: a rook climbs this much as fast
JUMP_LEDGE, JUMP_AIR, RUN_JUMP = 0.6, 0.69, 1.5   # a ledge jumped onto; air time on the flat; a gap crossed at a run (designed)
WALK_SLOPE = 19.5                                 # degrees walked up
KNOCK_FALL, MAX_DROP, DOWN = 4.1, 8.0, 1.2         # falls longer than KNOCK_FALL knock a pawn down for DOWN seconds
TOP_OUT, TOP_IN = 0.45, 0.63                       # over the top of a climb, standing this far in
CROWD = 1.12
STAIR_HALL, BANQUET = 157.0, 160.0

# ---------------------------------------------------------------- the levels
GROUND = 0.0
LANDING_Y = 2.75                                   # the hay landing in the west wing (five bales up)
LOFT_Y = 6.6                                       # the west wing's loft floor (seven bales over the landing)
ROOF_Y = 7.0                                       # the east wing's ridge catwalk
EAVE_Y = 4.1                                       # its eaves and gutters (a 30 degree roof, 5 m each side)
TOWER_Y = 11.5                                     # the wing-end tower's top, the bridge, the gatehouse's wall-walk (4.5 m tack wall, user 12-10)
DITCH_Y = -2.5                                     # the cross-country ditch's floor

# ---------------------------------------------------------------- the buildings (x0, x1, z0, z1)
ROOM = (-50.0, 50.0, -2.0, 112.0)
SOUTH_BAR = (-40.0, 40.0, 4.0, 18.0)               # eaves 7, ridge 10
AISLE = (-36.0, 36.0, 9.0, 13.0)                   # 4 m; the south stalls z 4.5-9, the north stalls 13-17.5
DOOR = (-3.0, 3.0)                                 # the main door (6 m) and its passage through the south stalls
WEST_WING = (-40.0, -30.0, 18.0, 82.0)             # stalls below; the loft above (walls and roof closed)
EAST_WING = (30.0, 40.0, 18.0, 82.0)               # the forge below; ridge 7 at x 35, eaves 4.1 at x 30 / 40
TOWER = (30.0, 40.0, 82.0, 94.0)
BRIDGE = (8.0, 38.0, 94.0, 100.0)                  # deck at TOWER_Y, parapets 1.2 m, along the tower's north face
GATEHOUSE = (-8.0, 8.0, 90.0, 106.0)               # its wall-walk at TOWER_Y; the gates below are shut today
RING_C, RING_R = (0.0, 50.0), 20.0                 # the round training ring (sand, a rail fence 1.6 m)
DITCH = (-30.0, 30.0, 47.0, 53.5)                  # 6.5 m wide (6 m and more is not jumped), across the whole yard
DITCH_RAMP = (-14.0, -6.0)                         # x: the only way out of the ditch, up its north side
RING_N_GATE = (RING_C[0] + RING_R * math.cos(math.radians(110.0)), RING_C[1] + RING_R * math.sin(math.radians(110.0)))
RING_SE_GATE = (RING_C[0] + RING_R * math.cos(math.radians(-45.0)), RING_C[1] + RING_R * math.sin(math.radians(-45.0)))
ENTRY, EXIT = (0.0, GROUND, 0.0), (0.0, TOWER_Y, 106.0)   # the exit: the gatehouse's north arch

# ---------------------------------------------------------------- ① the stretching knights (the stall aisle)
# Six knights in the stalls either side of the aisle west of the door, alternately north and south. Each stretches its
# neck out over its half-door to the hay rack on the aisle's far wall, then pulls it back: the neck crosses 2.8 m of the
# 4 m aisle at 1.0-2.1 m (a pawn's chest and head). Dive under it, or keep to the 1.2 m on the far side - where the
# next knight, on the other side, stretches. A snort and the ears coming forward are the warning.
NECKS = [(-6.0, 1), (-11.0, -1), (-16.0, 1), (-21.0, -1), (-26.0, 1), (-31.0, -1)]   # x, side (+1 north stall)
NECK_REACH, NECK_LOW, NECK_HIGH = 2.8, 0.35, 1.35   # R1064 (the user 12-10): body-high, 1.2 m wide (was 1.0 - 2.1)
# 12-17 5th (the user: "입구에 말이 더 깊숙히 돌진 해야 하고 ... 애니메이션을 좀 더 천천히 해서 사실적으로 해봐 지금 너무 빨라"):
# the whole horse comes out, 3.9 m (KnightStablesTimes.LungeTravel), in two strides over 1 s; it backs in over 2.6 s
# (12-17: the horse with bones pawed, held, stepped back - 0.6, 0.4, 1.0, 1.1; before, 0.5, 0.4, 1.4, 0.6).
# Its nose comes 2.61 m into the aisle (it stood 1.29 m back from its door): 1.39 m clear on the far side.
# 12-17 6th (the user: "진짜 극 사실적인 움직임을 원해"): out over 1.2 s as a bolt (hard off the mark, a longer braking -
# travel, KnightStablesTimes.Travel), held 0.6 s, backed in over 3.3 s (1.5 m/s at most, as a hurried horse backs).
SNORT, OUT, HOLD, BACK = 0.9, 1.2, 0.6, 3.3
OUT_EASE, BACK_EASE = (0.38, 0.42), (0.18, 0.22)
NECK_CYCLE = 7.0
NECK_AT = [0.0, 3.5, 1.2, 4.7, 2.4, 5.9]
LUNGE_TRAVEL, HORSE_NOSE = 3.9, 2.61


def travel(k, up, down):
    # KnightStablesTimes.Travel: 0 .. 1, the speed rising smoothly over the first `up`, steady, falling over the last `down`
    k = max(0.0, min(1.0, k))
    v = 1.0 / (1.0 - 0.5 * up - 0.5 * down)

    def rise(x):
        return x * x * x - 0.5 * x * x * x * x
    if k < up:
        return v * up * rise(k / up)
    if k <= 1.0 - down:
        return v * (0.5 * up + k - up)
    return 1.0 - v * down * rise((1.0 - k) / down)


def neck_out(i, t):
    # How far knight i's neck is out across the aisle, 0 (in) to 1 (NECK_REACH); -1 while it snorts (the warning).
    u = (t - NECK_AT[i]) % NECK_CYCLE
    if u < SNORT:
        return -1.0
    u -= SNORT
    if u < OUT:
        return travel(u / OUT, *OUT_EASE)
    u -= OUT
    if u < HOLD:
        return 1.0
    u -= HOLD
    if u < BACK:
        return 1.0 - travel(u / BACK, *BACK_EASE)
    return 0.0


NECK_BUSY = SNORT + OUT + HOLD + BACK              # not to be walked through on its own side
NECK_WAIT = 0.5 * NECK_BUSY ** 2 / (2.0 * NECK_CYCLE)   # half the pawns wait it out, half dive or take the far side
NECK_HIT, NECK_COST = 0.08, DOWN + 0.6

# ---------------------------------------------------------------- ①→② the hay bale stair (the west wing's south end)
# Hay comes down from the loft bale by bale: the loft hand pitches bales onto the upper pile (landing -> loft), the
# landing hand forks them down onto the lower pile (ground -> landing), and a groom loads the lower pile's bales into
# his cart. Each pile is a stair of bale columns 0.55 m high and 0.9 m deep, highest against the face above. The
# hands take the lowest columns first, so a pile goes from a stair to a short climb (and back as bales are thrown).
BALE_H, BALE_D = 0.55, 0.9
PILE1 = (14.5, 5)                                  # first column's z, columns (ground 0 -> LANDING_Y)
PILE2 = (23.0, 7)                                  # (LANDING_Y -> LOFT_Y)
LANDING_Z = (PILE1[0] + PILE1[1] * BALE_D, PILE2[0])
LOFT_Z0 = PILE2[0] + PILE2[1] * BALE_D
HAY_CYCLE = 15.0
HAY_TAKE = [6.0, 7.5, 9.0]                         # column 1, 2, 3 taken (the lowest first)
HAY_THROW = [10.5, 11.7, 12.9]                     # column 3, 2, 1 thrown back: lifted (the warning) ...
HAY_LIFT, HAY_FALL = 0.8, 0.6                      # ... then it falls on its spot (a pawn there is knocked down)
HAY_AT = [0.0, 7.5]


def hay_missing(pile, t):
    # How many of the lowest columns are gone from pile 0 or 1 at time t.
    u = (t - HAY_AT[pile]) % HAY_CYCLE
    gone = sum(1 for a in HAY_TAKE if u >= a)
    back = sum(1 for a in HAY_THROW if u >= a + HAY_LIFT + HAY_FALL)
    return max(0, gone - back)


HAY_LOW = (HAY_THROW[0] + HAY_LIFT + HAY_FALL - HAY_TAKE[0]) / HAY_CYCLE   # some column missing
HAY_UP = PILE1[1] * JUMP_AIR + (PILE2[1]) * JUMP_AIR                        # bale by bale, both piles
HAY_WAIT = 2 * HAY_LOW * (2 * BALE_H / CLIMB_UP + TOP_OUT)                  # a short climb instead of a step or two
HAY_HIT, HAY_COST = 0.06, DOWN + 0.8

# ---------------------------------------------------------------- ② the hay hatches (the west wing's loft)
# The loft walkway (4 m between stacked hay) has four hay hatches across it. A hand lifts each lid and sweeps hay
# down into the stall below with a broom - the broom's stroke runs over the 1.5 m in front of the hatch, towards it.
# Shut, walk over the lid; open, jump the 1.3 m hole (or wait). Swept or fallen: 4.2 m down onto the stall's hay heap,
# out by the stall's ladder back up onto the walkway beside the hatch.
LOFT_WALK = (-37.0, -33.0)
LOFT_Z1 = 67.5                                     # the hay door: out east onto the ramp
HATCHES = [36.0, 43.0, 50.0, 57.0]
HATCH_L = 1.3                                      # along the way: a running jump (1.5 m designed, about 1.7 by the code)
CREAK, LID_OPEN, LID_SHUT = 0.6, 3.0, 2.4
HATCH_CYCLE = CREAK + LID_OPEN + LID_SHUT
SWEEPS = [0.6, 1.8]                                # s into the open lid, each stroke 0.5 s
HATCH_AT = [0.0, 1.5, 3.0, 4.5]
STALL_HAY = 2.4                                    # the heap in the stall under a hatch


def hatch_state(i, t):
    # 0 shut, 1 creaking (about to open), 2 open, 3 open and the broom sweeping.
    u = (t - HATCH_AT[i]) % HATCH_CYCLE
    if u < CREAK:
        return 1
    u -= CREAK
    if u < LID_OPEN:
        return 3 if any(s <= u < s + 0.5 for s in SWEEPS) else 2
    return 0


HATCH_FALL = LOFT_Y - STALL_HAY
HATCH_COST = 1.0 + DOWN + 0.8 + HATCH_FALL / CLIMB_UP + TOP_OUT + 0.6      # fall, down, to the ladder, up, back
HATCH_WAIT = 0.5 * (CREAK + LID_OPEN) / HATCH_CYCLE * (CREAK + LID_OPEN) / 2.0
HATCH_P = 0.08

# ---------------------------------------------------------------- the ramp down into the yard
RAMP_TOP = (-30.5, LOFT_Y, LOFT_Z1)
RAMP_FOOT = (-11.5, GROUND, LOFT_Z1)

# ---------------------------------------------------------------- ③ the knights' L-leap over the ditch (the ring)
# The ring's sand is ruled in 6 m squares. Two training knights stand on stone pads north of the ditch; when the
# trainer on his stand raises the red flag, a knight leaps the way a chess knight moves - two squares south, one east -
# over the ditch onto its pad on the south bank, stands, and leaps back when the flag goes up again. The two keep half
# a cycle apart, so one leaves the north bank every half cycle. Pawns get on (a 0.5 m step, then the 1.0 m top round its
# neck - room for three) and ride it over; whoever stands on a pad when its knight lands is stomped (its shadow
# shows 0.8 s before). The ditch is 6.5 m wide and 2.5 m deep, its planked sides not climbable; its one way out is
# a ramp up the north side.
SQUARE = 6.0
PADS = [((-6.0, 56.5), (0.0, 44.5)), ((0.0, 56.5), (6.0, 44.5)), ((6.0, 56.5), (12.0, 44.5))]   # north pad, south pad (5 m stone)
PAD = 5.0
KN_STEP, KN_TOP, KN_H, KN_R = 0.5, 1.0, 4.0, 1.3   # plinth step, top (riders stand here), ears, base radius
KN_STAND_N, KN_STAND_S, FLAG, LEAP = 3.6, 3.0, 0.8, 3.0   # R1064: the leap 3 s (v0.1 1.4 s shook a standing rider at ~4 g)
KN_CYCLE = KN_STAND_N + FLAG + LEAP + KN_STAND_S + FLAG + LEAP
KN_AT = [0.0, KN_CYCLE / 3.0, 2.0 * KN_CYCLE / 3.0]   # three knights at every crowd size (user 12-10: the 5 v 5 set)
LEAP_HOP = 2.5                                     # over the straight line between the pads (R1064; v0.1 4 m)
STOMP_R, STOMP_SHADOW = 1.9, 0.8
TRAINER = (-12.0, 58.0)


def knight_pose(k, t):
    # (x, base y, z, phase) of training knight k; phase "north", "flag-n", "leap-s", "south", "flag-s", "leap-n".
    (nx, nz), (sx, sz) = PADS[k]
    u = (t - KN_AT[k]) % KN_CYCLE
    marks = [("north", KN_STAND_N), ("flag-n", FLAG), ("leap-s", LEAP), ("south", KN_STAND_S), ("flag-s", FLAG), ("leap-n", LEAP)]
    for name, span in marks:
        if u < span:
            if name in ("north", "flag-n"):
                return nx, GROUND, nz, name
            if name in ("south", "flag-s"):
                return sx, GROUND, sz, name
            # R1064: the rook crane's knight's profile - along the L by half a cosine, up by a sine of that - so a rider
            # is pulled at most about 0.75 g sideways and 0.7 g down (KnightStablesTimes.Knight, its twin).
            k2 = 0.5 * (1.0 - math.cos(math.pi * min(1.0, u / span)))
            a, b = ((nx, nz), (sx, sz)) if name == "leap-s" else ((sx, sz), (nx, nz))
            return lerp(a[0], b[0], k2), LEAP_HOP * math.sin(math.pi * k2), lerp(a[1], b[1], k2), name
        u -= span
    return nx, GROUND, nz, "north"


KN_RIDERS = 4                                      # on its top at once (2.6 m across)
KN_DEPART = KN_CYCLE / len(PADS)                   # a knight leaves the north bank this often
KN_WAIT = KN_DEPART / 2.0
KN_MOUNT, KN_OFF = 1.0, 0.5
KN_RIDE = FLAG + LEAP
KN_STOMP_P, KN_STOMP_COST = 0.12, DOWN + 1.5
DITCH_P = 0.05
DITCH_COST = 1.0 + 6.0 / RUN + 8.0 / RUN + KN_WAIT + 2.0   # into the ditch, along it, up its ramp, back, a knight again

# ---------------------------------------------------------------- ④ the forge chimneys (the east wing's roof)
# The forge under the east wing roof has two bellows. Each time the smith treads one, its chimneys' side vents blow a
# gust of sparks west across the ridge catwalk (2 m wide, over a 30 degree roof): the vent glows and the bellows
# wheeze (the warning), then 0.7 s of sparks pushes whoever is in the 3 m in front of it down the west slope into
# the gutter. Bellows A works chimneys 1 and 3 (half a cycle apart), bellows B chimney 2 at its own pace. The gutter
# has a lip; a chimney sweep's ladder at each chimney goes back up to the catwalk.
FORGE_STAIR = (26.5, 29.5, 24.0, 44.0)             # along the east wing's yard wall, 7 m up over 20 m
CATWALK = (34.0, 36.0, 46.0, 81.0)
CHIMNEYS = [52.0, 61.0, 70.0]
CHIM_X, CHIM_W, CHIM_TOP, GUST_L = 36.8, 1.4, 9.5, 3.0
GLOW, GUST = 0.6, 0.7
CHIM_CYCLE = [3.2, 4.0, 3.2]
CHIM_AT = [0.0, 1.0, 1.6]


def chimney_state(i, t):
    # 0 quiet, 1 glowing (the warning), 2 sparks.
    u = (t - CHIM_AT[i]) % CHIM_CYCLE[i]
    return 1 if u < GLOW else 2 if u < GLOW + GUST else 0


GUST_CROSS = GUST_L / RUN
CHIM_WAIT = sum((GLOW + GUST + GUST_CROSS) ** 2 / (2.0 * c) for c in CHIM_CYCLE)
CHIM_P, CHIM_COST = 0.08, 1.2 + DOWN + 0.8 + (ROOF_Y - EAVE_Y) / CLIMB_UP + TOP_OUT

# ---------------------------------------------------------------- ⑤ the tack wall (the wing-end tower's south face)
# The tower's south face, over the end of the catwalk, is hung with harness - bridles and reins on three columns of
# four hooks - and nothing else to hold (the plaster is not climbed). A groom on the tower top lifts the departing
# knights' harness off one hook at a time with a pole, carries it to the rack and hangs it back on the next round:
# a pawn holding a strap that is lifted is let go. The jingle as the pole hooks it is the warning.
TACK = (33.0, 37.0)                                # x of the hung strip; z = TOWER[2]
TACK_COLS, TACK_ROWS = 3, 5
TACK_HOOK, TACK_GONE, TACK_STEP = 0.7, 4.0, 1.75   # the warning, the time a hook stands empty, between lifts
TACK_ORDER = [(1, 4), (0, 2), (2, 0), (1, 1), (0, 4), (2, 3), (1, 2), (0, 0), (2, 4), (1, 0), (0, 3), (2, 1), (1, 3), (0, 1), (2, 2)]   # (col, row)
TACK_CYCLE = TACK_STEP * len(TACK_ORDER)


def tack_empty(t):
    # The hooks whose harness is away at time t (col, row).
    out = []
    for n, hook in enumerate(TACK_ORDER):
        u = (t - n * TACK_STEP) % TACK_CYCLE
        if TACK_HOOK <= u < TACK_HOOK + TACK_GONE:
            out.append(hook)
    return out


TACK_CLIMB = TOWER_Y - ROOF_Y
TACK_WAIT = 0.8
TACK_P, TACK_COST = 0.15, 1.0 + 0.8 + TACK_CLIMB / 2.0 / CLIMB_UP + 0.8

# ---------------------------------------------------------------- ⑥ the bucking knights (the gatehouse bridge)
# The knights riding out today wait on the bridge to the gatehouse, tied to five hitching rails across it. Each rail
# has two stands, a knight on each, with tall boards between and at the sides (planed, not climbed): the only way
# past a rail is up a knight's plinth (0.5 m step, 1.0 m top) and down its far side. In each row one knight is calm
# and one, looking and moving just the same, bucks once someone stands on its saddle (the middle of its back, which
# every way over crosses; a hop onto the plinth and off again tells nothing): 0.25 s later it rears, spins and throws
# the rider back over the row behind, onto the middle of the standing strip in front of that row (the code picks the
# spot, so nobody lands on another knight).
# From then on it stays upset for the round (ears back, stamping, rearing again every 3 s - and throwing anyone who
# gets on); the calm one, once someone has crossed it, lowers its head and stays so. Which is which is the section's
# seed: the same for the whole round on every PC.
ROWS_X = [33.0, 27.8, 22.6, 17.4, 12.2]             # 5.2 m apart: a big horse (back 2.0 m, 3.0 m long) and its block
LANES_Z = [95.8, 98.2]                            # each 2.0 m about its horse (1.6 m wide); thin stall walls outside, the wire between 0.4 m
BOARD_H = 2.6
STRIP = 1.4                                        # standing strip before each row (the choosing place)
KICK_MOUNT, KICK_SETTLE, KICK_BUCK, KICK_FLY, KICK_BACK = 1.4, 0.25, 1.0, 1.0, 0.8
KICK_THROW = 8.2                                   # m back: over the row behind (apex over the knights' ears) to its strip
KICK_KNOWN = KICK_MOUNT                            # a row once known: up the calm one's plinth and down
KICK_COST = KICK_MOUNT + KICK_SETTLE + KICK_BUCK + KICK_FLY + DOWN + KICK_BACK + KICK_KNOWN
KICK_REAR_AGAIN = 3.0
LEAD = 10.0


def bridge_answer(seed):
    # The calm lane (0 or 1) of each row, from the section's seed.
    rng = random.Random(seed * 7919 + 1056)
    return [rng.randrange(2) for _ in ROWS_X]


def binom(n, k):
    return math.comb(n, k) / 2.0 ** n


def follow(n, c, lead=LEAD):
    # catch-up.md, the two-runner model: expected gap on leaving and the chance of being caught.
    gap = sum(binom(n, k) * max(0.0, lead - k * c) for k in range(n + 1))
    caught = sum(binom(n, k) for k in range(n + 1) if k * c >= lead)
    return gap, caught


KICK_GAP, KICK_CAUGHT = follow(len(ROWS_X), KICK_COST)
KICK_ALONE = len(ROWS_X) * 0.5 * KICK_COST

# ---------------------------------------------------------------- checkpoints
CHECKPOINTS = [("입구", 0.0, GROUND, 1.5), ("다락 들머리", -35.0, LOFT_Y, LOFT_Z0 + 1.2), ("조련장 북문 밖", -10.0, GROUND, 70.0),
               ("지붕 들머리 (대장간 계단 위)", 33.0, ROOF_Y, 45.5), ("날개 끝 탑 위", 35.0, TOWER_Y, 90.0), ("문루 다리 끝", 9.5, TOWER_Y, 97.0)]

# ---------------------------------------------------------------- the way (x, y, z, label, how)
WAY = [
    (0.0, GROUND, 0.0, "입구", "run"), (0.0, GROUND, 6.0, "정문", "run"), (-2.0, GROUND, 11.0, "마방 통로", "run"),
    (-34.0, GROUND, 11.0, "", "run"), (-35.0, GROUND, PILE1[0], "건초 더미 계단", "run"),
    (-35.0, LANDING_Y, LANDING_Z[0], "", "hay"), (-35.0, LANDING_Y, LANDING_Z[1], "건초 받이 단", "run"),
    (-35.0, LOFT_Y, LOFT_Z0, "", "hay"), (-35.0, LOFT_Y, LOFT_Z1, "서쪽 날개 다락", "run"),
    (RAMP_TOP[0], LOFT_Y, LOFT_Z1, "건초 문", "run"), (RAMP_FOOT[0], GROUND, RAMP_FOOT[2], "내리막", "run"),
    (RING_N_GATE[0], GROUND, RING_N_GATE[1], "조련장 북문", "run"), (-6.0, GROUND, 59.5, "", "run"),
    (-6.0, KN_TOP, 56.5, "L자로 뛰는 나이트", "mount"), (0.0, KN_TOP, 44.5, "", "ride"), (0.0, GROUND, 41.5, "", "run"),
    (RING_SE_GATE[0], GROUND, RING_SE_GATE[1], "조련장 남동문", "run"), (28.0, GROUND, FORGE_STAIR[2], "대장간 계단", "run"),
    (28.0, ROOF_Y, FORGE_STAIR[3], "", "run"), (CATWALK[0] + 1.0, ROOF_Y, CATWALK[2], "동쪽 날개 지붕", "run"),
    (35.0, ROOF_Y, CATWALK[3], "", "run"), (35.0, TOWER_Y, TOWER[2] + TOP_IN, "마구 벽", "climb"),
    (35.0, TOWER_Y, 88.0, "날개 끝 탑", "run"), (35.0, TOWER_Y, 97.0, "문루 다리", "run"), (BRIDGE[0], TOWER_Y, 97.0, "", "run"),
    (0.0, TOWER_Y, 98.0, "출정 문루", "run"), (EXIT[0], EXIT[1], EXIT[2], "출구", "run"),
]
BEAT_AT = {"①": 2, "①→②": 4, "②": 7, "③": 12, "④": 18, "⑤": 20, "⑥": 23}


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
    # Every walked (run) leg that rises or falls, in degrees: none may be over WALK_SLOPE.
    out = []
    for a, b in zip(WAY, WAY[1:]):
        if b[4] == "run" and abs(b[1] - a[1]) > 1.2:
            f, _s = seg(a, b)
            out.append((a[3] or b[3], math.degrees(math.atan2(abs(b[1] - a[1]), f))))
    return out


# ---------------------------------------------------------------- stamina (climbing drains 1 a second while moving)
PITCHES = (
    ("①→② 건초 더미 — 아래 세 단이 빠졌을 때", 3 * BALE_H),
    ("② 건초 구멍에 빠진 뒤 — 마방 사다리", HATCH_FALL),
    ("④ 불티에 쓸린 뒤 — 지붕 사다리", ROOF_Y - EAVE_Y),
    ("⑤ 마구 벽", TACK_CLIMB),
)


def cost(metres):
    return metres / CLIMB_UP / STAMINA


# ---------------------------------------------------------------- the time budget (the grand stair hall's way of counting)
# move = the way at a run plus climbs and rides; wait = for the device, on average; fail = chance x cost; read = looking.
BUDGET = (
    ("입구 → 마방 통로", leg(0, 2), leg(0, 2) / RUN, 0.0, 0.0, 0.0),
    ("① 목 빼는 나이트", leg(2, 4), leg(2, 4) / RUN, len(NECKS) * NECK_WAIT, len(NECKS) * NECK_HIT * NECK_COST, 0.5),
    ("①→② 건초 더미 계단", leg(4, 7), HAY_UP + (LANDING_Z[1] - LANDING_Z[0]) / RUN, HAY_WAIT, 2 * HAY_HIT * HAY_COST, 0.5),
    ("② 다락 건초 구멍", leg(7, 8), leg(7, 8) / RUN, len(HATCHES) * HATCH_WAIT, len(HATCHES) * HATCH_P * HATCH_COST, 0.5),
    ("건초 문 → 내리막", leg(8, 11), leg(8, 11) / RUN, 0.0, 0.0, 0.0),
    ("③ L자로 뛰는 나이트", leg(11, 16), leg(11, 13) / RUN + KN_MOUNT + KN_RIDE + KN_OFF + leg(14, 16) / RUN, KN_WAIT,
     KN_STOMP_P * KN_STOMP_COST + DITCH_P * DITCH_COST, 1.0),
    ("조련장 → 대장간 계단 → 지붕", leg(16, 19), leg(16, 19) / RUN, 0.0, 0.0, 0.0),
    ("④ 대장간 굴뚝 불티", leg(19, 20), leg(19, 20) / RUN, CHIM_WAIT, len(CHIMNEYS) * CHIM_P * CHIM_COST, 0.5),
    ("⑤ 마구를 걷는 벽", leg(20, 22), TACK_CLIMB / CLIMB_UP + TOP_OUT + leg(21, 22) / RUN, TACK_WAIT, TACK_P * TACK_COST, 0.5),
    ("⑥ 날뛰는 출정 나이트 (다 드러난 뒤)", leg(22, 24), leg(22, 24) / RUN + len(ROWS_X) * KICK_KNOWN, 0.0, 0.0, 1.0),
    ("문루 다리 끝 → 출구", leg(24, len(WAY) - 1), leg(24, len(WAY) - 1) / RUN, 0.0, 0.0, 0.0),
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
    print("## numbers (knight_stables_layout.py)\n")
    print("- 길 %.0f m(평면 %.0f m), 입구 (0, 0, 0) → 출구 (%.0f, %.1f, %.0f), 구간 %.0f × %.0f m" % (
        total, level, EXIT[0], EXIT[1], EXIT[2], ROOM[1] - ROOM[0], ROOM[3] - ROOM[2]))
    print("- 걷는 비탈: " + ", ".join("%s %.1f°" % (n, d) for n, d in slopes()) + " (한계 %.1f°)" % WALK_SLOPE)
    print("- 층: 받이 단 %.2f · 다락 %.1f · 지붕 %.1f(처마 %.1f) · 탑과 다리 %.1f · 도랑 바닥 %.1f m" % (
        LANDING_Y, LOFT_Y, ROOF_Y, EAVE_Y, TOWER_Y, DITCH_Y))
    print()
    print("| 장치 | 주기 · 창 | 예고 | 한 번 실패한 값 |")
    print("| --- | --- | --- | --- |")
    print("| ① 목 빼는 나이트 %d마리 | %.1f초마다, 목이 나와 있는 %.1f초(통로 %.1f m 가운데 %.1f m, 높이 %.1f ~ %.1f m) | 콧김 %.1f초 | 넘어짐 약 %.1f초 |" % (
        len(NECKS), NECK_CYCLE, OUT + HOLD + BACK, AISLE[3] - AISLE[2], HORSE_NOSE, NECK_LOW, NECK_HIGH, SNORT, NECK_COST))
    print("| ①→② 건초 더미 계단 둘(%d단 · %d단, 한 단 %.2f m) | %.0f초마다 아래 단 셋을 걷어 갔다가 다시 던져 쌓는다 — 한 단이라도 빈 때 %.0f %% | 던질 건초를 드는 %.1f초 | 맞으면 넘어짐 약 %.1f초 |" % (
        PILE1[1], PILE2[1], BALE_H, HAY_CYCLE, HAY_LOW * 100, HAY_LIFT, HAY_COST))
    print("| ② 건초 구멍 %d개(%.1f m) | %.0f초마다, 뚜껑이 열린 %.1f초(비질 두 번) | 뚜껑이 들썩이는 %.1f초 | 마방으로 %.1f m, 사다리로 약 %.1f초 |" % (
        len(HATCHES), HATCH_L, HATCH_CYCLE, LID_OPEN, CREAK, HATCH_FALL, HATCH_COST))
    print("| ③ 훈련 나이트 %d마리(L자 %.0f × %.0f m, 한 번에 %d명) | 한 마리 %.0f초 주기, 북쪽 둑에서 %.1f초마다 떠남 · 도약 %.1f초 | 붉은 깃발 %.1f초, 내려앉을 자리의 그림자 %.1f초 | 밟힘 약 %.1f초 · 도랑 약 %.0f초 |" % (
        len(PADS), SQUARE, 2 * SQUARE, KN_RIDERS, KN_CYCLE, KN_DEPART, LEAP, FLAG, STOMP_SHADOW, KN_STOMP_COST, DITCH_COST))
    print("| ④ 굴뚝 %d개 | 풀무 A %.1f초(1 · 3번, 반 주기 엇갈림) · 풀무 B %.1f초(2번), 불티 %.1f초가 %.0f m를 쓴다 | 굴뚝이 달아오르는 %.1f초 | 홈통으로, 지붕 사다리로 약 %.1f초 |" % (
        len(CHIMNEYS), CHIM_CYCLE[0], CHIM_CYCLE[1], GUST, GUST_L, GLOW, CHIM_COST))
    print("| ⑤ 마구 벽 %d × %d | %.2f초마다 마구 하나를 걷어 %.0f초 뒤 다시 건다 | 장대가 걸리는 %.1f초(방울 소리) | 지붕으로 떨어져 약 %.1f초 |" % (
        TACK_COLS, TACK_ROWS, TACK_STEP, TACK_GONE, TACK_HOOK, TACK_COST))
    print("| ⑥ 출정 나이트 %d줄 × 2 | 감춰진 정답(씨앗) | 없음 — 겉모습과 움직임이 같다 | 뒤 줄 너머로 내던져져 약 %.1f초 |" % (len(ROWS_X), KICK_COST))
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
    print("- 선두 혼자 ⑥에서 잃는 기대 시간 %d × ½ × %.1f = %.1f초(구간의 %.0f %%), 다섯 줄을 다 맞힐 확률 %.1f %%." % (
        len(ROWS_X), KICK_COST, KICK_ALONE, 100 * KICK_ALONE / t, 100 * 0.5 ** len(ROWS_X)))
    print("- 10초 앞선 선두: 나갈 때 기대 격차 %.2f초, 따라잡히는 판 %.0f %%." % (KICK_GAP, 100 * KICK_CAUGHT))
    print()
    print("| 체크포인트 | 자리 (x, y, z) |")
    print("| --- | --- |")
    for n, (name, x, y, z) in enumerate(CHECKPOINTS):
        print("| %d %s | (%.1f, %.1f, %.1f) |" % (n, name, x, y, z))
    print()
    print("seed 1 answer (calm lane per row):", bridge_answer(1), " seed 2:", bridge_answer(2))


# ---------------------------------------------------------------- the drawing
INK, PAPER, WOOD, WOOD2, ROOF, SAND, STONE, HAY, GRASS, RED, GREEN, BLUE, ORANGE, PURPLE, GOLD, SLATE, DITCHC = (
    "#2b2622", "#fbf6ea", "#d9b98d", "#b98a5a", "#9c6a48", "#efe0b8", "#d9d2c3", "#e9c95e", "#d6e4b8", "#c8472f",
    "#3f8a4e", "#3f6fb5", "#e8853a", "#8a5cc2", "#c9972e", "#8fa0ad", "#8d7a62")
BEATS = [("①", "목 빼는 나이트", ORANGE), ("①→②", "건초 더미 계단", GOLD), ("②", "다락 건초 구멍", RED), ("③", "L자로 뛰는 나이트", PURPLE),
         ("④", "대장간 굴뚝 불티", ORANGE), ("⑤", "마구를 걷는 벽", BLUE), ("⑥", "날뛰는 출정 나이트", RED)]


def esc(s):
    return str(s).replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def draw(path):
    out = []
    W, H = 1600, 1180
    S = 6.6                                          # px a metre on the plan
    PX, PZ = 40.0, 70.0                              # the plan's top-left on the page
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

    text(40, 34, "1-4 나이트 마구간 — 설계 v0.1 (R1060): 위에서 본 배치 · 길을 따라 본 높이 · 시간 예산", 22, INK, True)
    text(40, 56, "설계를 그린 것이지 게임 화면이 아니다 · 손계산 · 사람이 달려 본 적 없음 · 숫자는 knight_stables_layout.py 한 곳에", 12, "#6a5f52")

    # ---- plan
    rect(ROOM, "#f3ecdc", "#8a7a62", 1.2)
    rect((-30.0, 30.0, 18.0, 82.0), "#e8e0c8", "none", 0)                       # the yard
    rect(DITCH, DITCHC, INK, 1.0, 0.85)
    rect((DITCH_RAMP[0], DITCH_RAMP[1], DITCH[3] - 1.6, DITCH[3]), "#b6a283", INK, 0.6)
    circle(X(RING_C[0]), Z(RING_C[1]), RING_R * S, SAND, INK, 1.4, 0.9)
    rect(DITCH, DITCHC, INK, 1.0, 0.9)
    text(X(9.0), Z(50.6), "도랑 6.5 m · 깊이 2.5 m", 10, "#ffffff", True)
    for k in range(-3, 4):                                                       # the ruled squares
        xx = k * SQUARE
        line(X(xx), Z(RING_C[1] + 19.0), X(xx), Z(RING_C[1] - 19.0), "#cdb98a", 0.6)
        zz = RING_C[1] + k * SQUARE + 0.5
        line(X(-19.0), Z(zz), X(19.0), Z(zz), "#cdb98a", 0.6)
    for (n, s) in PADS:
        for (px, pz) in (n, s):
            rect((px - PAD / 2, px + PAD / 2, pz - PAD / 2, pz + PAD / 2), STONE, INK, 0.8)
        line(X(n[0]), Z(n[1]), X(n[0]), Z(s[1] + 3.0), PURPLE, 2.0)
        line(X(n[0]), Z(s[1] + 3.0), X(s[0]) - 6, Z(s[1] + 3.0), PURPLE, 2.0, None, True)
        circle(X(n[0]), Z(n[1]), KN_R * S, "#ffffff", INK, 1.0)
    text(X(-18.5), Z(60.5), "조련사 단", 10, PURPLE, True)
    circle(X(TRAINER[0]), Z(TRAINER[1]), 4, PURPLE, INK, 0.8)
    for ang in (110.0, -45.0):
        a = math.radians(ang)
        circle(X(RING_C[0] + RING_R * math.cos(a)), Z(RING_C[1] + RING_R * math.sin(a)), 5, "#ffffff", GREEN, 2.0)
    # the yard's fillers: paddocks, troughs, the forge yard
    for b, lab in (((-28.0, -18.0, 54.5, 64.0), "방목 울타리"), ((18.0, 28.0, 56.0, 78.0), "세척장 · 물통"), ((-6.0, 14.0, 74.0, 80.0), "건초 더미"),
                   ((-28.0, -16.0, 20.0, 40.0), "말 운동 울타리"), ((14.0, 24.0, 20.0, 28.0), "대장간 마당")):
        rect(b, GRASS, "#7a8a5a", 0.8, 0.9, "3 2")
        text(X((b[0] + b[1]) / 2), Z((b[2] + b[3]) / 2) + 4, lab, 9, "#4a5a2a", False, "middle")
    # south bar
    rect(SOUTH_BAR, WOOD, INK, 1.4)
    rect(AISLE, "#f1e6cf", INK, 0.6)
    for x0 in range(-40, 40, 5):
        rect((x0, x0 + 5, 4.5, 9.0), WOOD2, INK, 0.4, 0.6)
        if x0 >= -30:                                                         # the west end opens into the west wing
            rect((x0, x0 + 5, 13.0, 17.5), WOOD2, INK, 0.4, 0.6)
    rect((DOOR[0], DOOR[1], 4.0, 9.0), "#f1e6cf", INK, 0.6)
    for (nx, side) in NECKS:
        z0 = AISLE[3] if side > 0 else AISLE[2]
        line(X(nx), Z(z0), X(nx), Z(z0 - side * HORSE_NOSE), ORANGE, 4.0)
        circle(X(nx), Z(z0 + side * 2.2), 5, "#ffffff", INK, 0.8)
    rect((2.0, 7.0, 9.3, 12.7), HAY, INK, 0.8)
    text(X(4.5), Z(11) + 4, "건초 수레", 8, INK, False, "middle")
    text(X(20.0), Z(11) + 4, "마방 통로 (동쪽은 수레로 막힘)", 9, "#6a5f52", False, "middle")
    # west wing
    rect(WEST_WING, WOOD, INK, 1.4)
    rect((-39.5, -30.5, 18.0, LOFT_Z1), "#e2cf9e", INK, 0.6)
    rect((-39.5, -37.0, LOFT_Z0, LOFT_Z1), HAY, "none", 0, 0.8)
    rect((-33.0, -30.5, LOFT_Z0, LOFT_Z1), HAY, "none", 0, 0.8)
    for c in range(PILE1[1]):
        rect((-39.0, -31.0, PILE1[0] + c * BALE_D, PILE1[0] + (c + 1) * BALE_D), HAY, INK, 0.5, 0.55 + 0.09 * c)
    rect((-39.5, -30.5, LANDING_Z[0], LANDING_Z[1]), WOOD2, INK, 0.8)
    for c in range(PILE2[1]):
        rect((-39.0, -31.0, PILE2[0] + c * BALE_D, PILE2[0] + (c + 1) * BALE_D), HAY, INK, 0.5, 0.45 + 0.07 * c)
    for hz in HATCHES:
        rect((LOFT_WALK[0], LOFT_WALK[1], hz - HATCH_L / 2, hz + HATCH_L / 2), "#5a3a1a", INK, 0.8)
        circle(X(-38.3), Z(hz - 1.0), 3.5, "#e9d9bb", INK, 0.6)
    text(X(-35), Z(ROOM[3] - 1.0), "", 9)
    # the ramp
    poly([(X(RAMP_TOP[0]), Z(LOFT_Z1 - 1.5)), (X(RAMP_FOOT[0]), Z(LOFT_Z1 - 1.5)), (X(RAMP_FOOT[0]), Z(LOFT_Z1 + 1.5)), (X(RAMP_TOP[0]), Z(LOFT_Z1 + 1.5))], "#e2cf9e", INK, 1.0)
    text(X(-21), Z(LOFT_Z1 + 2.4), "내리막 (19°)", 9, INK, False, "middle")
    # east wing, forge stair, catwalk, chimneys
    rect(EAST_WING, ROOF, INK, 1.4)
    rect(CATWALK, "#e2cf9e", INK, 0.8)
    rect(FORGE_STAIR, "#e2cf9e", INK, 1.0)
    rect((FORGE_STAIR[1], CATWALK[0], FORGE_STAIR[3], FORGE_STAIR[3] + 3.0), "#e2cf9e", INK, 0.8)
    for cz in CHIMNEYS:
        rect((CHIM_X - CHIM_W / 2, CHIM_X + CHIM_W / 2, cz - CHIM_W / 2, cz + CHIM_W / 2), "#6b4a3a", INK, 0.8)
        poly([(X(CHIM_X - CHIM_W / 2), Z(cz + 0.6)), (X(CATWALK[0] - 1.5), Z(cz + GUST_L / 2)), (X(CATWALK[0] - 1.5), Z(cz - GUST_L / 2)),
              (X(CHIM_X - CHIM_W / 2), Z(cz - 0.6))], "#f2994a", "none", 0, 0.45)
        line(X(30.6), Z(cz - 1.6), X(33.6), Z(cz - 1.6), INK, 2.0)
    text(X(41.5), Z(61), "대장간", 10, INK, True)
    # tower, bridge, gatehouse, terrace
    rect(TOWER, STONE, INK, 1.4)
    rect((TACK[0], TACK[1], TOWER[2], TOWER[2] + 0.6), BLUE, INK, 0.8)
    rect((TOWER[0] + 2.0, TOWER[1] - 2.0, TOWER[3], BRIDGE[2]), STONE, INK, 0.8)
    rect(BRIDGE, "#d8c8a8", INK, 1.2)
    for rx in ROWS_X:
        rect((rx - 0.2, rx + 0.2, BRIDGE[2], BRIDGE[3]), "#6b4a2a", "none", 0)
        rect((rx + KN_R, rx + KN_R + STRIP, BRIDGE[2] + 0.2, BRIDGE[3] - 0.2), "#bfe0b0", "none", 0, 0.9)
        for lz in LANES_Z:
            circle(X(rx), Z(lz), KN_R * S, "#ffffff", INK, 1.0)
    rect(GATEHOUSE, STONE, INK, 1.4)
    # checkpoints
    for n, (name, x, y, z) in enumerate(CHECKPOINTS):
        poly([(X(x), Z(z) - 7), (X(x) + 6, Z(z)), (X(x), Z(z) + 7), (X(x) - 6, Z(z))], GREEN, "#ffffff", 1.0)
        text(X(x), Z(z) + 3.5, "%d" % n, 8, "#ffffff", True, "middle")
    # the way
    pts = " L".join("%.1f,%.1f" % (X(p[0]), Z(p[2])) for p in WAY)
    out.append('<path d="M%s" fill="none" stroke="%s" stroke-width="2.6" stroke-linejoin="round" opacity="0.9"/>' % (pts, RED))
    for code, name, col in BEATS:
        p = WAY[BEAT_AT[code]]
        circle(X(p[0]), Z(p[2]), 11 if len(code) == 1 else 15, "#ffffff", col, 2.2)
        text(X(p[0]), Z(p[2]) + 4, code, 11 if len(code) == 1 else 9, col, True, "middle")
    text(X(0), Z(0) + 16, "입구 (0, 0, 0)", 10, INK, True, "middle")
    text(X(0), Z(EXIT[2]) - 6, "출구 (0, %.1f, %.0f) — 북쪽" % (EXIT[1], EXIT[2]), 10, INK, True, "middle")
    for b, lab in ((SOUTH_BAR, ""), (WEST_WING, ""), (EAST_WING, ""), (TOWER, "탑 %.1f" % TOWER_Y), (GATEHOUSE, ""), (BRIDGE, "")):
        if lab:
            text(X((b[0] + b[1]) / 2), Z((b[2] + b[3]) / 2) + 4, lab, 10, INK, True, "middle")
    text(X(24), Z(101.5), "문루 다리 %.1f m · 말뚝 다섯 줄" % TOWER_Y, 10, INK, True, "middle")
    text(X(0), Z(93.0), "출정 문루", 10, INK, True, "middle")
    text(X(-45.5), Z(45), "서쪽 날개 — 다락 6.6 m", 10, INK, True, "middle")
    out[-1] = out[-1].replace('<text ', '<text transform="rotate(-90 %.1f %.1f)" ' % (X(-45.5), Z(45)))
    text(X(45.5), Z(45), "동쪽 날개 — 지붕 7 m", 10, INK, True, "middle")
    out[-1] = out[-1].replace('<text ', '<text transform="rotate(90 %.1f %.1f)" ' % (X(45.5), Z(45)))
    line(X(-48), Z(-0.5) + 22, X(-38), Z(-0.5) + 22, INK, 2.0)
    text(X(-43), Z(-0.5) + 18, "10 m", 9, INK, False, "middle")
    line(X(46), Z(8), X(46), Z(16), INK, 1.6, None, True)
    text(X(46), Z(5.5), "북", 10, INK, True, "middle")

    # ---- the legend and the beats, right of the plan
    LX = X(ROOM[1]) + 30
    text(LX, 92, "비트", 15, INK, True)
    for n, (code, name, col) in enumerate(BEATS):
        circle(LX + 10, 112 + n * 22, 9, "#ffffff", col, 2.0)
        text(LX + 10, 116 + n * 22, code if len(code) == 1 else "→", 10, col, True, "middle")
        text(LX + 26, 116 + n * 22, "%s %s" % (code, name), 12)
    yy = 280
    for col, lab in ((RED, "길 (한 줄)"), (GREEN, "체크포인트 0 ~ 5"), (DITCHC, "도랑 — 떨어지면 북쪽 비탈로 되돌아감"), (HAY, "건초 (더미 · 쌓인 것)"),
                     ("#bfe0b0", "고르는 자리 (출정 나이트 앞)"), ("#f2994a", "불티가 쓰는 자리")):
        rect((0, 0, 0, 0), "none", "none", 0)
        out.append('<rect x="%.1f" y="%.1f" width="18" height="12" fill="%s" stroke="%s" stroke-width="0.8"/>' % (LX, yy - 10, col, INK))
        text(LX + 26, yy, lab, 11)
        yy += 20
    total, level = way_length()
    t = budget_total()
    notes = ["길 %.0f m · 보통 한 명 %.0f초 · 열두 명 %.0f초" % (total, t, t * CROWD),
             "선두 혼자 ⑥에서 평균 %.1f초를 더 잃는다(%.0f %%)" % (KICK_ALONE, 100 * KICK_ALONE / t),
             "10초 앞선 선두 → 평균 %.1f초, 따라잡히는 판 %.0f %%" % (KICK_GAP, 100 * KICK_CAUGHT),
             "가장 높은 한 번 오르기: 마구 벽 %.1f m(폰 스테미나 %.0f %%)" % (TACK_CLIMB, 100 * cost(TACK_CLIMB)),
             "겹치는 층 없음 — 다락 · 지붕은 닫힌 건물 위"]
    for n, s in enumerate(notes):
        text(LX, yy + 16 + n * 19, s, 12, INK, n == 0)

    # ---- the height along the way
    HX, HY, HW, HH = LX, 545.0, W - LX - 40, 220.0
    out.append('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" fill="#ffffff" stroke="#9a8f80" stroke-width="1"/>' % (HX, HY, HW, HH))
    text(HX, HY - 10, "길을 따라 본 높이 (m)", 14, INK, True)
    dist = [0.0]
    for a, b in zip(WAY, WAY[1:]):
        dist.append(dist[-1] + seg(a, b)[0])
    dmax = dist[-1]
    hx = lambda d: HX + 30 + d / dmax * (HW - 50)
    hy = lambda y: HY + HH - 30 - (y - DITCH_Y) / (TOWER_Y + 2.0 - DITCH_Y) * (HH - 50)
    for yv, lab in ((DITCH_Y, "-2.5"), (0.0, "0"), (LANDING_Y, "2.75"), (LOFT_Y, ""), (ROOF_Y, "6.6 · 7"), (TOWER_Y, "%.1f" % TOWER_Y)):
        line(hx(0), hy(yv), hx(dmax), hy(yv), "#e3dccd", 0.8)
        if lab:
            text(HX + 26, hy(yv) + 4, lab, 9, "#6a5f52", False, "end")
    d = "M" + " L".join("%.1f,%.1f" % (hx(dd), hy(p[1])) for dd, p in zip(dist, WAY))
    out.append('<path d="%s" fill="none" stroke="%s" stroke-width="2.4"/>' % (d, RED))
    i = 13
    out.append('<path d="M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" fill="none" stroke="%s" stroke-width="1.6" stroke-dasharray="4 3"/>' % (
        hx(dist[i]), hy(KN_TOP), (hx(dist[i]) + hx(dist[i + 1])) / 2, hy(KN_TOP + 2 * LEAP_HOP), hx(dist[i + 1]), hy(KN_TOP), PURPLE))
    dd0 = dist[13] + (dist[14] - dist[13]) * 0.35
    out.append('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" fill="%s" opacity="0.8"/>' % (
        hx(dd0), hy(0), (dist[14] - dist[13]) * 0.4 / dmax * (HW - 50), hy(DITCH_Y) - hy(0), DITCHC))
    for code, name, col in BEATS:
        dd = dist[BEAT_AT[code]]
        circle(hx(dd), hy(WAY[BEAT_AT[code]][1]) - 14, 9 if len(code) == 1 else 12, "#ffffff", col, 1.8)
        text(hx(dd), hy(WAY[BEAT_AT[code]][1]) - 10, code, 9 if len(code) == 1 else 7, col, True, "middle")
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
    text(BX, yb, "합 %.0f초(%s) · 열두 명 ×%.2f → %.0f초 · 목표 150 ~ 180초 · 대계단 %.0f · 대연회장 %.0f" % (
        t, clock(t), CROWD, t * CROWD, STAIR_HALL, BANQUET), 12, INK, True)

    with open(path, "w", encoding="utf-8", newline="\r\n") as f:
        f.write('<svg xmlns="http://www.w3.org/2000/svg" width="%d" height="%d" viewBox="0 0 %d %d" '
                'font-family="Malgun Gothic, Noto Sans KR, sans-serif">' % (W, H, W, H))
        f.write('<defs><marker id="ar" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse">'
                '<path d="M0,0 L10,5 L0,10 z" fill="%s"/></marker></defs>' % PURPLE)
        f.write('<rect width="100%%" height="100%%" fill="%s"/>\n' % PAPER)
        f.write("\n".join(out))
        f.write("\n</svg>\n")
    print("drawn %s (%d x %d)" % (path, W, H))


if __name__ == "__main__":
    report()
    if len(sys.argv) > 1:
        draw(sys.argv[1])

# The Royal Alchemy Lab (왕실 연금술실, Pawn Rush 2-7, mid obstacle course, level design v0.1, R1122): the one place
# its numbers are worked out. Heights from the entry's floor (0), which is the section's frame (the entry's threshold
# is the origin). x east, y up, z north (the way in). The hall is round (centre (0, 40), radius 40), its floor is the
# store of casks at -9 m: more than 8 m under every walked floor, so a fall anywhere is a fall back to a checkpoint.
#
# The place: a distillery hall on a day the still runs on its own (the alchemist is out). No pieces and no people
# (the user, 12-16): every device is a visible machine - bellows on a cam shaft, pipe joints on piston rods, a valve
# board and its pressure gauge, a beam pump on the cooling worm, copper pot stills, the helmet's lid - and fire,
# light, steam, smoke and foam are code, never modelled; there is no glowing glass.
# The way (structure A, the hub, the user's pick 12-20: "A 바퀴살로"): up the stem pipe to the cauldron's front plate
# (4.4 m), out along the west pipe bridge to the west athanor, round its top and '펑' through a pipe circle to the
# neck ring (8.8 m), out along the east pipe bridge, up the cooling worm by hand to the east athanor's top (13.2 m),
# round it and '펑' to the top deck (17.6 m), round the helmet to the forked-pipe landing, then the catch-up: one of
# four circles to the cooling tank's lid (17.6 m, east of the beak's line), one of three to the receiving flask and out.
# The devices (the user's pick, 12-20: "권하는 짝으로"): ① bellows wind, ② sliding pipe joints, ③ the beat circle and
# valve board, ④ the cooling worm climb, ⑤ boiling-over pot stills, ⑥ the rattling helmet lid, ⑦ the forked pipes'
# circles (catch-up A).
#
#   python alchemy_lab_layout.py                 prints the tables (markdown, pasted into the design doc as they are)
#   python alchemy_lab_layout.py <plan.svg>      also draws the plan, the height along the way and the time budget
#
# Also writes the printed tables to alchemy_lab_layout_numbers.txt next to this file (CRLF). Nothing here is in Unity;
# nobody has run it - hand reckoning and a flow model.
import heapq
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
NUMBERS = os.path.join(HERE, "alchemy_lab_layout_numbers.txt")


def fall(h):
    # seconds to fall h metres
    return math.sqrt(2.0 * max(0.0, h) / 9.81)


def wait_for(busy, cycle):
    # expected wait of someone arriving at a random time for a way that is shut 'busy' seconds of every 'cycle'
    busy = max(0.0, min(cycle, busy))
    return busy * busy / (2.0 * cycle)


def clock(seconds):
    s = int(round(seconds))
    return "%d분 %02d초" % (s // 60, s % 60)


def flat(a, b):
    return math.hypot(b[0] - a[0], b[-1] - a[-1])


def lerp(a, b, k):
    return a + (b - a) * k


# ---------------------------------------------------------------- the pawn (Assets/Settings/RagdollTuning.asset; skill numbers.md)
RUN, SPRINT, CLIMB_UP, STAMINA, ROOK = 2.5, 3.6, 1.2, 8.0, 0.7
JUMP_RUN, JUMP_SPRINT, DIVE_MAX, JUMP_TOP = 1.5, 2.5, 4.3, 0.87
MAX_DROP, KV_DELAY, DOWN, DIVE_UP = 8.0, 1.5, 1.2, 0.6
TOP_OUT = 0.45
CROWD = 1.12
STAIR_HALL, KITCHEN, CABINET, PROPOSAL = 157.0, 150.0, 150.5, 149.5   # PROPOSAL: the device proposal's hand count
READ = 0.5                       # s spent reading a device before going (the grand stair hall's way of counting)
TIMING_ERR = 0.3                 # guess: how far off an ordinary player's timing is (s); a window w is missed about
                                 # TIMING_ERR / (TIMING_ERR + w) of the time (the king's cabinet's way of counting)
RESPAWN = fall(MAX_DROP) + KV_DELAY   # from leaving a floor to standing at the checkpoint again


def miss(window):
    return TIMING_ERR / (TIMING_ERR + max(0.0, window))


# ---------------------------------------------------------------- the place
HALL_C, HALL_R = (0.0, 40.0), 40.0
CEILING = 34.0
CELLAR = -9.0
L0, L1, L2, L3, L4 = 0.0, 4.4, 8.8, 13.2, 17.6
ENTRY_PLATE = (-6.0, 6.0, 0.0, 7.0)                 # x0, x1, z0, z1 at L0
STEM = (-3.0, 3.0, 7.0, 32.5)                       # the stem pipe's walk, 6 m wide, rising L0 -> L1
STILL = (0.0, 46.0)
CAULDRON_R, NECK_R, HEAD_R = 10.0, 4.0, 5.0         # the cauldron -9 .. 4.4, the neck 4.4 .. 24, the head (helmet) 24 .. 30
FRONT_PLATE = (11.0, 16.0, 235.0, 290.0)            # the cauldron's front plate at L1: r0, r1, from, to (degrees) - only the part
                                                    # walked (the stem lands at 270, the west bridge leaves at 247)
NECK_RING_R = (8.5, 13.5)                           # the neck ring (L2): annulus sector on the still's north
NECK_RING_DEG = (63.0, 95.0)
DECK_R = (4.0, 8.0)                                 # the top deck (L4): a half ring round the neck, south -> west -> north-west
DECK_FROM, DECK_TO = 262.0, 112.0                   # degrees anticlockwise from east: the deck runs clockwise 262 -> 112
STEAM_FREE = (112.0, 140.0)                         # the lid has no vents on the landing's side
WEST_T, EAST_T, TOWER_R, TOWER_WALK = (-29.0, 50.0), (29.0, 42.0), 7.5, 6.0
FORK = (-17.0, -2.5, 51.0, 59.0)                    # x0, x1, z0, z1 at L4: the forked-pipe landing on the deck's north-west, hung
                                                    # from the helmet on rods - kept off the neck ring (8.8 m under it)
TANK_C, TANK_R = (14.0, 66.0), 4.5                  # the cooling tank's lid at L4, east of the beak's line (gaps over 6 m)
FLASK = (-6.0, 6.0, 74.0, 80.0)                     # the receiving flask's landing at L4 - the exit is its north edge
EXIT = (0.0, L4, 80.0)
BEAK_PIPE = ((0.0, 50.0), TANK_C, (0.0, 76.0))      # the beak pipe overhead (21 m and up): helmet -> tank -> flask's neck
PIPE_LOW = 21.0


def polar(c, r, deg, y):
    a = math.radians(deg)
    return (c[0] + r * math.cos(a), y, c[1] + r * math.sin(a))


def arc(c, r, d0, d1, y, step=15.0):
    n = max(1, int(abs(d1 - d0) / step + 0.5))
    return [polar(c, r, d0 + (d1 - d0) * k / n, y) for k in range(1, n + 1)]


# the east bridge is flat at L2 now (structure A: a ramp L2 -> L3); it meets the east athanor's wall where the worm is
EB_A = (3.34, L2, 56.48)
EB_DIR = (0.9528, -0.3037)


def bridge_end():
    # where the east bridge's line meets the tower wall (r 7.5)
    px, pz = EB_A[0] - EAST_T[0], EB_A[2] - EAST_T[1]
    b = 2 * (px * EB_DIR[0] + pz * EB_DIR[1])
    c = px * px + pz * pz - TOWER_R * TOWER_R
    s = (-b - math.sqrt(b * b - 4 * c)) / 2.0
    return (EB_A[0] + EB_DIR[0] * s, L2, EB_A[2] + EB_DIR[1] * s), s


WORM_FOOT, EB_LEN = bridge_end()
WORM_DEG = math.degrees(math.atan2(WORM_FOOT[2] - EAST_T[1], WORM_FOOT[0] - EAST_T[0]))

# the way: (x, y, z); HOPS are the indices i where WAY[i] -> WAY[i + 1] is a '펑' (a pipe circle), I_CLIMB where it is
# the worm
WAY = [(0.0, L0, 0.0), (0.0, L0, 7.0), (0.0, L1, 32.5)]
WAY += arc(STILL, 13.5, 270.0, 247.0, L1, 7.7)                              # the cauldron's front plate
WAY += [(-18.27, L1, 39.0), (-31.32, L1, 44.46)]                           # the west pipe bridge
_w = math.degrees(math.atan2(44.46 - WEST_T[1], -31.32 - WEST_T[0]))
WAY += arc(WEST_T, TOWER_WALK, _w + 360.0, 92.0, L1, 12.0)                 # round the west athanor's top, clockwise
I_HOP1 = len(WAY)
WAY += [(-19.87, L1, 56.32)]                                               # the pier's end: ③ the beat circle
WAY += [(-0.38, L2, 56.99)]                                                # '펑' -> the neck ring
WAY += [(1.5, L2, 56.9), EB_A]
I_CLIMB = len(WAY)
WAY += [WORM_FOOT, (WORM_FOOT[0], L3, WORM_FOOT[2])]                       # the east bridge, the worm (4.4 m)
WAY += [polar(EAST_T, TOWER_WALK, WORM_DEG, L3)]
WAY += arc(EAST_T, TOWER_WALK, WORM_DEG, -98.0, L3, 12.0)                 # round the east athanor's top, clockwise
I_HOP2 = len(WAY)
WAY += [(18.5, L3, 37.4)]                                                  # the pier's end: ⑤ the circle
WAY += [polar(STILL, 6.0, DECK_FROM, L4)]                                  # '펑' -> the top deck's south end
WAY += arc(STILL, 6.0, DECK_FROM, 118.0, L4, 14.4)                         # round the helmet, clockwise (south, west, north-west)
WAY += [(-7.0, L4, 54.0)]                                                  # onto the forked-pipe landing, before the four circles
I_ROW1 = len(WAY)
WAY += [(-8.1, L4, 57.0)]                                                  # in a circle (the third from the west)
WAY += [(TANK_C[0], L4, TANK_C[1])]                                        # '펑' -> the middle of the tank's lid
I_ROW2 = len(WAY)
WAY += [(TANK_C[0], L4, TANK_C[1] + 2.6)]                                  # in a circle (the north one)
WAY += [(0.0, L4, 76.0), EXIT]                                             # '펑' -> the receiving flask, and out
HOPS = (I_HOP1, I_HOP2, I_ROW1, I_ROW2)
I_DECK = I_HOP2 + 1


def seg(a, b):
    f = math.hypot(b[0] - a[0], b[2] - a[2])
    return f, math.hypot(f, b[1] - a[1])


def leg(i0, i1):
    # walked metres from WAY[i0] to WAY[i1] (hops and the climb not counted)
    return sum(seg(WAY[i], WAY[i + 1])[1] for i in range(i0, i1) if i not in HOPS and i != I_CLIMB)


def walked_total():
    return leg(0, len(WAY) - 1)


def hop_metres():
    return sum(seg(WAY[i], WAY[i + 1])[1] for i in HOPS)


# ---------------------------------------------------------------- ① bellows wind (the stem pipe, 0 -> 4.4 m)
# Two big leather bellows east of the pipe, pressed in turn by cams on the ceiling shaft: each blows across its half of
# the pipe for GUST seconds every GUST_CYCLE, the second half a GUST_CYCLE / 2 later. A gust throws anyone in the open
# further than the walk is wide (7 m west) - into the store. The pipe hangs from the ceiling on iron posts (a 1.4 m
# shield plate on each, standing on the walk's east half): behind one, one or two pawns are out of the wind.
POSTS_Z = (8.5, 12.5, 16.5, 20.5, 24.5, 28.5, 32.5)
GUST_CYCLE, GUST, GUST_TELL = 4.0, 1.2, 1.0
CP1_Z = 20.5                                 # checkpoint 1, between the two bellows' halves
ZONES = ((8.5, CP1_Z, 0.0), (CP1_Z, 32.5, GUST_CYCLE / 2.0))   # z0, z1, clock offset
GUST_PUSH = 7.0


def gust_on(z, t):
    for z0, z1, off in ZONES:
        if z0 <= z <= z1:
            return ((t - off) % GUST_CYCLE) < GUST
    return False


def stem_y(z):
    return lerp(L0, L1, (z - STEM[2]) / (STEM[3] - STEM[2])) if z > STEM[2] else L0


POST_RUN = (POSTS_Z[1] - POSTS_Z[0]) / RUN
B_BUSY = GUST + POST_RUN                     # leaving a post later than (next gust - run) gets you caught
B_WAIT = wait_for(B_BUSY, GUST_CYCLE)
B_P = miss(GUST_CYCLE - B_BUSY)
CROSSINGS = len(POSTS_Z) - 1


def bellows_cost(k):
    # caught between post k and k + 1: back to checkpoint 0 (zone one) or 1 (zone two), walk and wait back to post k
    cp_z = 3.5 if POSTS_Z[k] < CP1_Z else CP1_Z
    walk = abs(POSTS_Z[k] - cp_z)
    waits = sum(1 for z in POSTS_Z[:k] if cp_z <= z) * B_WAIT
    return RESPAWN + walk / RUN + waits + B_WAIT


B_COST = sum(bellows_cost(k) for k in range(CROSSINGS)) / CROSSINGS

# ---------------------------------------------------------------- ② sliding pipe joints (the west pipe bridge, 4.4 m)
# Piston rods under the bridge, pushed by a cam shaft at the athanor's foot: six sleeved joints slide open one after
# another like a wave running towards the walker (JOINT_OPEN s each, JOINT_GAP m), the next JOINT_STEP s later.
BRIDGE_A, BRIDGE_B = (-5.21, L1, 33.55), (-31.32, L1, 44.46)
JOINTS_AT = (4.0, 8.0, 12.0, 16.0, 20.0, 24.0)   # m along the bridge from the cauldron's plate
JOINT_CYCLE, JOINT_OPEN, JOINT_GAP, JOINT_STEP, JOINT_TELL = 2.6, 1.2, 1.4, 0.5, 0.5
BRIDGE_CP = 14.0                             # m along the bridge: checkpoint 3, between the third and fourth joints
JUMP_SAVES = 0.5                             # guess: of the ones caught at an opening joint, those who jump it
CROSS_JOINT = (JOINT_GAP + 0.7) / RUN


def joint_open(k, t):
    return ((t - (len(JOINTS_AT) - 1 - k) * JOINT_STEP) % JOINT_CYCLE) < JOINT_OPEN


J_BUSY = JOINT_OPEN + CROSS_JOINT
J_WAIT = wait_for(J_BUSY, JOINT_CYCLE)
J_P = miss(JOINT_CYCLE - J_BUSY) * (1.0 - JUMP_SAVES)


def joint_cost(k):
    cp = BRIDGE_CP if JOINTS_AT[k] > BRIDGE_CP else 0.0
    back = sum(1 for a in JOINTS_AT[:k] if a > cp)
    return RESPAWN + (JOINTS_AT[k] - cp) / RUN + (back + 1) * J_WAIT


J_COST = sum(joint_cost(k) for k in range(len(JOINTS_AT))) / len(JOINTS_AT)

# ---------------------------------------------------------------- ③ the beat circle and the valve board (west athanor -> neck ring)
# A cam turns the valve wheel on the board by the circle; the pressure gauge's needle climbs and at the red mark the
# circle fires: everyone in it goes '펑' up the pipe to the neck ring. Two circles side by side, both to the neck ring
# (not a choice - room for six). The circle the pawns come out of smokes first.
BEAT = 10.0
CIRCLE_D, CIRCLE_HOLD = 3.4, 3
CIRCLES_AT_BEAT = 2
HOP_STEP, HOP_MOVE = 0.3, 2.0               # s to step fully in; s from the puff to standing at the far circle
BEAT_PUSH = 0.05                            # guess: pushed out of a circle at the last moment (an ordinary player)
C_WAIT = BEAT / 2.0

# ---------------------------------------------------------------- ④ the cooling worm (east bridge 8.8 -> east athanor 13.2)
# The copper worm wound round the east athanor; a beam pump on the bridge presses a hot slug up it every PUMP_CYCLE s
# at SLUG_V m/s. Only the worm's face is a grip (the bricks round it are not). A slug at the hands lets go of them.
PUMP_CYCLE, SLUG_V, SLUG_LEN = 3.0, 2.0, 0.6
WORM = L3 - L2
CLIMB_T = WORM / CLIMB_UP + TOP_OUT


def worm_window():
    # start late enough that the last slug is past the hands, early enough that the next slug (PUMP_CYCLE behind,
    # SLUG_V against CLIMB_UP) does not catch the climber before the top
    lo = (SLUG_LEN + 0.4) / SLUG_V
    hi = PUMP_CYCLE - WORM * (SLUG_V - CLIMB_UP) / (SLUG_V * CLIMB_UP)
    return lo, hi


W_LO, W_HI = worm_window()
W_WAIT = wait_for(PUMP_CYCLE - (W_HI - W_LO), PUMP_CYCLE)
W_P = miss(W_HI - W_LO)
W_COST = fall(WORM / 2.0) + DOWN + W_WAIT + WORM / 2.0 / CLIMB_UP

# ---------------------------------------------------------------- ⑤ boiling-over pot stills (east athanor's top, 13.2 m)
# Three copper pot stills on the sand bed round the flue, by the walk: each boils over every POT_CYCLE s (a third of a
# turn apart); its lid rattles and the foam climbs in the spout POT_TELL s first; the foam then pushes anyone within
# FOAM_R m off the top (FOAM s). Steam and foam are code; the pots are copper.
POTS_DEG = (40.0, -25.0, -75.0)              # where they stand by the ring walk (degrees about the athanor)
POT_CYCLE, POT_TELL, FOAM, FOAM_R = 6.0, 1.5, 2.0, 3.0
POT_CP_DEG = 8.0                             # checkpoint 8 on the athanor's top, between the first and second pot
POT_ZONE = 2 * FOAM_R                        # m of the walk the foam covers
P_BUSY = FOAM + POT_ZONE / RUN
P_WAIT = wait_for(P_BUSY, POT_CYCLE)
P_P = miss(POT_CYCLE - P_BUSY)
RING_TOP = 2 * math.pi * TOWER_WALK * ((WORM_DEG + 98.0) / 360.0)


def pot_cost(k):
    start = POT_CP_DEG if POTS_DEG[k] < POT_CP_DEG else WORM_DEG
    along = 2 * math.pi * TOWER_WALK * ((start - POTS_DEG[k]) / 360.0)
    back = sum(1 for d in POTS_DEG[:k] if d < start)
    return RESPAWN + along / RUN + (back + 1) * P_WAIT


P_COST = sum(pot_cost(k) for k in range(len(POTS_DEG))) / len(POTS_DEG)

# ---------------------------------------------------------------- ⑥ the rattling helmet lid (the top deck, 17.6 m)
# Pressure lifts the helmet's lid; a ring of steam blows out under it over the deck at 1 - 1.5 m every LID_CYCLE s
# (not on the landing's side). The lid rattles and a soot ring shows on the deck LID_TELL s first. Dive under it.
LID_CYCLE, LID_TELL, DIVE_WINDOW = 2.5, 1.0, 0.5
DECK_STEAM_M = 2 * math.pi * 6.0 * ((DECK_FROM - STEAM_FREE[1]) / 360.0)
RINGS_MET = DECK_STEAM_M / RUN / LID_CYCLE
L_DIVE = DIVE_UP + 0.3                       # s a dive costs against running on
L_P = miss(DIVE_WINDOW)
L_COST = RESPAWN + DECK_STEAM_M / 2.0 / RUN + LID_CYCLE / 2.0

# ---------------------------------------------------------------- ⑦ the forked pipes' circles (catch-up A, landing -> tank -> flask)
ROWS = (4, 3)
PULSE = 5.0                                  # s: a row's circles fire together
WRONG = 8.0                                  # s from the puff that sends you up the wrong pipe to standing at the row again


def row_circles(n, x0, x1, z):
    return tuple(((x0 + (x1 - x0) * (k + 0.5) / n), z) for k in range(n))


ROW1 = row_circles(4, -17.0, -2.6, 57.0)
ROW2 = tuple((TANK_C[0] + 2.6 * math.cos(math.radians(d)), TANK_C[1] + 2.6 * math.sin(math.radians(d))) for d in (210, 90, 330))
ROW2_D = 3.0


def answer(seed):
    r = random.Random(seed * 7919 + 1122)
    return r.randrange(4), r.randrange(3)


def follow_rows(ms, c, lead=10.0):
    dist = {0: 1.0}
    for m in ms:
        new = {}
        for k, p in dist.items():
            for w in range(m):
                new[k + w] = new.get(k + w, 0.0) + p / m
        dist = new
    gap = sum(p * max(0.0, lead - k * c) for k, p in dist.items())
    caught = sum(p for k, p in dist.items() if lead - k * c <= 0)
    return gap, caught, dist[0], sum(p * k for k, p in dist.items())


A_GAP, A_CAUGHT, A_CLEAN, A_MEAN = follow_rows(ROWS, WRONG)
A_ALONE = A_MEAN * WRONG

# ---------------------------------------------------------------- stamina (climbing drains 1 a second)
PITCHES = (("④ 냉각관 (동쪽 화로탑 몸통)", WORM),)


def cost(metres):
    return metres / CLIMB_UP / STAMINA


# ---------------------------------------------------------------- the time budget (the grand stair hall's way of counting)
# (name, way metres, run s, fixed s (climbs, hops), wait, fail, read)
I_PLATE_END = 2 + len(arc(STILL, 13.5, 270.0, 247.0, L1, 7.7))
I_BRIDGE_END = I_PLATE_END + 2
ROWS_ = [
    ("① 풀무 바람 (입구 → 솥 앞 판)", leg(0, 2), leg(0, 2) / RUN, 0.0, CROSSINGS * B_WAIT, CROSSINGS * B_P * B_COST, READ),
    ("② 미끄러지는 관 마디 (서쪽 관 다리)", leg(2, I_BRIDGE_END), leg(2, I_BRIDGE_END) / RUN, 0.0, len(JOINTS_AT) * J_WAIT,
     len(JOINTS_AT) * J_P * J_COST, READ),
    ("③ 박자 원 (서쪽 화로탑 → 목 고리)", leg(I_BRIDGE_END, I_HOP1), leg(I_BRIDGE_END, I_HOP1) / RUN, HOP_STEP + HOP_MOVE, C_WAIT,
     BEAT_PUSH * BEAT, READ),
    ("④ 냉각 나선관 (동쪽 관 다리 → 동쪽 화로탑)", leg(I_HOP1 + 1, I_CLIMB + 2), leg(I_HOP1 + 1, I_CLIMB + 2) / RUN, CLIMB_T, W_WAIT,
     W_P * W_COST, READ),
    ("⑤ 끓어 넘치는 단지 (동쪽 화로탑 → 꼭대기 판)", leg(I_CLIMB + 2, I_HOP2), leg(I_CLIMB + 2, I_HOP2) / RUN, HOP_STEP + HOP_MOVE,
     len(POTS_DEG) * P_WAIT + BEAT / 2.0, len(POTS_DEG) * P_P * P_COST + BEAT_PUSH * BEAT, READ),
    ("⑥ 들썩이는 투구 뚜껑 (꼭대기 판 → 갈래 관 판)", leg(I_HOP2 + 1, I_ROW1), leg(I_HOP2 + 1, I_ROW1) / RUN, RINGS_MET * L_DIVE, 0.0,
     RINGS_MET * L_P * L_COST, READ),
    ("⑦ 갈래 관의 원 (다 드러난 뒤 → 출구)", leg(I_ROW1, len(WAY) - 1), leg(I_ROW1, len(WAY) - 1) / RUN,
     len(ROWS) * (HOP_STEP + HOP_MOVE), len(ROWS) * PULSE / 2.0, 0.0, 2 * READ),
]
BUDGET = tuple((r[0], r[1], r[2] + r[3], r[4], r[5], r[6]) for r in ROWS_)


def row_total(row):
    return row[2] + row[3] + row[4] + row[5]


def budget_total():
    return sum(row_total(r) for r in BUDGET)


# ---------------------------------------------------------------- flow model (the fun check)
# n players enter over ENTRY_SPREAD s, each with a run factor (x0.9 - 1.1) and a device factor (x0.6 - 1.4). Rows
# ①②④⑥ take run x run factor + fixed + read + (wait + fail) x device factor x 0.7 - 1.3. ③ and ⑤ end at a beat
# circle: it fires every BEAT s and takes CIRCLE_HOLD a circle (CIRCLES_AT_BEAT circles), the rest wait for the next
# beat. At the forked-pipe landing and the tank a row's circles fire together every PULSE s and take CIRCLE_HOLD each;
# the right circle is seeded each round; a wrong one is known a second after it spat someone out, the right one once
# someone stands at the next place. hidden=False: the same circles, everyone knowing the answer.
ENTRY_SPREAD, ROUNDS = 25.0, 300


def next_fire(t, period, phase):
    return phase + math.ceil((t - phase) / period - 1e-9) * period


def board(arrivals, period, phase, slots):
    # arrivals: [(t, i, s)] -> departures (go time, i, s, wait) of a circle set taking `slots` a fire
    load, out = {}, []
    for t, i, s in sorted(arrivals):
        go = next_fire(t + HOP_STEP, period, phase)
        while load.get(round(go, 3), 0) >= slots:
            go += period
        load[round(go, 3)] = load.get(round(go, 3), 0) + 1
        out.append((go, i, s, go - t))
    return out


def flow_sim(n, hidden=True, rounds=ROUNDS, seed=1122):
    rng = random.Random(seed + 13 * n + (0 if hidden else 7))
    res = {"time": [], "span_in": [], "span_out": [], "kept": 0, "wait": [], "wrong": []}
    walk7 = (0.0, leg(I_ROW1 + 1, I_ROW2), leg(I_ROW2 + 1, len(WAY) - 1))   # the walk into the first row is in row ⑥
    for _ in range(rounds):
        entry = sorted([0.0] + [rng.uniform(0, ENTRY_SPREAD) for _ in range(n - 1)])
        phases = [rng.uniform(0, 10) for _ in range(4)]
        people = [(entry[i], i, rng.uniform(0.9, 1.1), rng.uniform(0.6, 1.4)) for i in range(n)]
        dev = {i: d for _, i, _, d in people}
        cur = [(t, i, s) for t, i, s, d in people]
        for k, row in enumerate(BUDGET[:6]):
            nxt = []
            for t, i, s in cur:
                r = ROWS_[k]
                t += r[2] * s + r[3] + r[6]
                wait_fail = r[4] + r[5]
                if k in (2, 4):
                    wait_fail -= BEAT / 2.0
                    t -= HOP_STEP + HOP_MOVE
                t += wait_fail * dev[i] * rng.uniform(0.7, 1.3)
                nxt.append((t, i, s))
            if k in (2, 4):
                gone = board(nxt, BEAT, phases[0 if k == 2 else 1], CIRCLE_HOLD * CIRCLES_AT_BEAT)
                res["wait"] += [w for _, _, _, w in gone]
                nxt = [(g + HOP_MOVE, i, s) for g, i, s, w in gone]
            cur = nxt
        cur = [(t + walk7[0] / RUN * s, i, s) for t, i, s in cur]
        wrongs = [0] * n
        for k, m in enumerate(ROWS):
            right = rng.randrange(m)
            wrong_known, right_known = {}, math.inf
            heap = list(cur)
            heapq.heapify(heap)
            load, nxt = {}, []
            while heap:
                t, i, s = heapq.heappop(heap)
                if not hidden or right_known <= t:
                    c = right
                else:
                    c = rng.choice([x for x in range(m) if wrong_known.get(x, math.inf) > t])
                go = next_fire(t + HOP_STEP, PULSE, phases[2 + k])
                while load.get((c, round(go, 3)), 0) >= CIRCLE_HOLD:
                    go += PULSE
                load[(c, round(go, 3))] = load.get((c, round(go, 3)), 0) + 1
                res["wait"].append(go - t)
                if c == right:
                    right_known = min(right_known, go + HOP_MOVE)
                    nxt.append((go + HOP_MOVE + walk7[k + 1] / RUN * s, i, s))
                else:
                    wrong_known[c] = min(wrong_known.get(c, math.inf), go + 1.0)
                    wrongs[i] += 1
                    heapq.heappush(heap, (go + WRONG, i, s))
            cur = nxt
        out = {i: t for t, i, s in cur}
        times = sorted(out[i] - entry[i] for i in range(n))
        res["time"].append(times[n // 2])
        order = sorted(range(n), key=lambda i: out[i])
        res["span_in"].append(entry[-1] - entry[0])
        res["span_out"].append(out[order[-1]] - out[order[0]])
        res["kept"] += order[0] == 0
        res["wrong"].append(wrongs[0])
    med = lambda v: sorted(v)[len(v) // 2]
    return {"time": med(res["time"]), "span_in": med(res["span_in"]), "span_out": med(res["span_out"]),
            "kept": 100.0 * res["kept"] / rounds, "wait": sum(res["wait"]) / len(res["wait"]),
            "wait_max": max(res["wait"]), "lead_wrong": sum(res["wrong"]) / rounds}


FLOW = {(n, h): flow_sim(n, h) for n in (12, 6) for h in (True, False)}

# ---------------------------------------------------------------- checkpoints and falls
CHECKPOINTS = (
    ("입구 판", 0.0, L0, 3.5),
    ("줄기 관 가운데 (두 풀무 사이)", 0.0, round(stem_y(CP1_Z), 2), CP1_Z),
    ("솥 앞 판", -1.8, L1, 32.6),
    ("서쪽 관 다리 가운데 (셋째 · 넷째 마디 사이)", round(lerp(BRIDGE_A[0], BRIDGE_B[0], BRIDGE_CP / flat(BRIDGE_A, BRIDGE_B)), 1), L1,
     round(lerp(BRIDGE_A[2], BRIDGE_B[2], BRIDGE_CP / flat(BRIDGE_A, BRIDGE_B)), 1)),
    ("서쪽 화로탑 꼭대기 (다리 끝)", -30.2, L1, 45.4),
    ("목 고리 (나오는 원 곁)", 2.0, L2, 56.9),
    ("냉각관 밑 (동쪽 관 다리 끝)", round(WORM_FOOT[0] - 1.5 * EB_DIR[0], 1), L2, round(WORM_FOOT[2] - 1.5 * EB_DIR[1], 1)),
    ("동쪽 화로탑 꼭대기 (냉각관 위)", round(polar(EAST_T, TOWER_WALK, WORM_DEG, L3)[0], 1), L3,
     round(polar(EAST_T, TOWER_WALK, WORM_DEG, L3)[2], 1)),
    ("동쪽 화로탑 꼭대기 동쪽 (첫째 · 둘째 단지 사이)", round(polar(EAST_T, TOWER_WALK, POT_CP_DEG, L3)[0], 1), L3,
     round(polar(EAST_T, TOWER_WALK, POT_CP_DEG, L3)[2], 1)),
    ("꼭대기 판 (나오는 원 곁)", round(polar(STILL, 6.0, 250.0, L4)[0], 1), L4, round(polar(STILL, 6.0, 250.0, L4)[2], 1)),
    ("갈래 관 판 (원 넷 앞)", -9.0, L4, 53.0),
    ("냉각 통 뚜껑 (원 셋 가운데)", TANK_C[0], L4, TANK_C[1]),
)
FALLS = (
    ("① 줄기 관 (바람에 날림)", "저장고 −9 m", 0, "뒤쪽 풀무에서는 1", B_COST),
    ("② 서쪽 관 다리 (열린 마디로)", "저장고 (13.4 m)", 2, "넷째 마디부터는 3", J_COST),
    ("③ 서쪽 화로탑 · 원에서 밀려남", "저장고 (13.4 m)", 4, "", RESPAWN + 12.0 / RUN),
    ("④ 동쪽 관 다리", "저장고 (17.8 m)", 5, "", RESPAWN + EB_LEN / 2.0 / RUN),
    ("④ 냉각관 (덩어리에 손이 풀림)", "다리 끝으로 (4.4 m 안 — 그대로 다시 잡는다), 옆으로 빠지면 저장고", 6, "", W_COST),
    ("⑤ 동쪽 화로탑 꼭대기 (거품에 밀림)", "저장고 (22.2 m)", 7, "둘째 · 셋째 단지는 8", P_COST),
    ("⑥ 꼭대기 판 (김에 맞음)", "저장고 (26.6 m)", 9, "", L_COST),
    ("⑦ 갈래 관 판 · 냉각 통 (틀린 원)", "홀 벽의 토출구 → 저장고", 10, "냉각 통의 틀린 원은 11", WRONG),
)

# ---------------------------------------------------------------- the easy way (beat by beat)
EASY = (
    ("① 풀무 바람", "줄기 관(9.8° 비탈, 폭 6 m)", "풀무가 멈춘다", "그대로 걷는다", "—", "0 · 1"),
    ("② 관 마디", "관 다리(4.4 m, 폭 2.6 m)", "마디가 닫힌 채 멈춘다", "그대로 걷는다", "—", "2 · 3"),
    ("③ 박자 원", "탑 → 허공 → 목 고리(4.4 m 위)", "원 둘이 박자 없이 늘 켜져 있다", "걸어 들어서면 곧 '펑' — 원이 곧 쉬운 길", "— (원)", "4"),
    ("④ 냉각관", "다리 끝 → 탑 몸통 4.4 m", "펌프가 멈추고, 다리 판(24 m)의 탑 쪽 끝이 들린다",
     "들린 다리 판 — %.1f° 비탈로 탑 꼭대기에" % math.degrees(math.atan2(WORM, EB_LEN)), "다리 그대로(구리 판)", "5 · 6"),
    ("⑤ 끓는 단지", "탑 꼭대기 → 허공 → 꼭대기 판", "단지는 김만 피우고, 원은 늘 켜져 있다", "걸어 들어서면 '펑'", "— (원)", "7 · 8"),
    ("⑥ 투구 뚜껑", "꼭대기 판", "뚜껑이 멈춘다", "그대로 걷는다", "—", "9"),
    ("⑦ 갈래 관", "갈래 관 판 → 허공 → 냉각 통 → 허공 → 받는 플라스크", "맞는 원만 남고(나머지는 구리 덮개), 늘 켜져 있다",
     "걸어 들어서면 '펑' 두 번", "— (원 · 구리 덮개)", "10 · 11"),
)


# ---------------------------------------------------------------- shortcut check (the structure phase's rule, run again)
# Two floors more than SKIP m apart along the way (hops count as HOP_EQ m), within REACH m of each other in plan (edge to
# edge), the later one at most CLIMB_MAX above or DROP_MAX below: a shortcut unless something blocks it. Each one found
# needs a reason in BLOCKED (or the layout changes).
HOP_EQ, SKIP, REACH, CLIMB_MAX, DROP_MAX = 12.0, 30.0, 6.0, 9.6, 8.0


def cum_way():
    out, d = [0.0], 0.0
    for i, (a, b) in enumerate(zip(WAY, WAY[1:])):
        d += HOP_EQ if i in HOPS else seg(a, b)[1]
        out.append(d)
    return out


CUM = cum_way()


def grid_rect(x0, x1, z0, z1):
    nx, nz = max(2, int(x1 - x0) + 1), max(2, int(z1 - z0) + 1)
    return [(lerp(x0, x1, i / (nx - 1.0)), lerp(z0, z1, k / (nz - 1.0))) for i in range(nx) for k in range(nz)]


def grid_disc(c, r):
    return [(x, z) for x, z in grid_rect(c[0] - r, c[0] + r, c[1] - r, c[1] + r) if math.hypot(x - c[0], z - c[1]) <= r]


def grid_ring(c, r0, r1, d0, d1):
    out = []
    n = max(1, int(abs(d1 - d0) / 4))
    for k in range(n + 1):
        d = d0 + (d1 - d0) * k / n
        for r in (r0, (r0 + r1) / 2.0, r1):
            p = polar(c, r, d, 0)
            out.append((p[0], p[2]))
    return out


def grid_band(a, b, half):
    n = max(2, int(flat(a, b)) + 1)
    dx, dz = b[0] - a[0], b[-1] - a[-1]
    m = math.hypot(dx, dz)
    ox, oz = -dz / m * half, dx / m * half
    return [(lerp(a[0], b[0], k / (n - 1.0)) + ox * j, lerp(a[-1], b[-1], k / (n - 1.0)) + oz * j) for k in range(n) for j in (-1, 0, 1)]


def floors():
    pier1 = WAY[I_HOP1 - 1]
    pier2 = WAY[I_HOP2 - 1]
    return (
        ("입구 판", lambda z: L0, grid_rect(*ENTRY_PLATE), 0, 1),
        ("줄기 관", stem_y, grid_rect(*STEM), 1, 2),
        ("솥 앞 판", lambda z: L1, grid_ring(STILL, *FRONT_PLATE), 2, I_PLATE_END),
        ("서쪽 관 다리", lambda z: L1, grid_band(BRIDGE_A, BRIDGE_B, 1.3), I_PLATE_END, I_BRIDGE_END),
        ("서쪽 화로탑 꼭대기", lambda z: L1, grid_disc(WEST_T, TOWER_R), I_BRIDGE_END, I_HOP1 - 1),
        ("서쪽 부두 · 원", lambda z: L1, grid_band(pier1, WAY[I_HOP1], 1.3) + grid_disc((WAY[I_HOP1][0], WAY[I_HOP1][2]), 3.5), I_HOP1 - 1, I_HOP1),
        ("목 고리", lambda z: L2, grid_ring(STILL, NECK_RING_R[0], NECK_RING_R[1], *NECK_RING_DEG), I_HOP1 + 1, I_HOP1 + 3),
        ("동쪽 관 다리", lambda z: L2, grid_band(EB_A, WORM_FOOT, 1.3), I_HOP1 + 3, I_CLIMB),
        ("동쪽 화로탑 꼭대기", lambda z: L3, grid_disc(EAST_T, TOWER_R), I_CLIMB + 1, I_HOP2 - 1),
        ("동쪽 부두 · 원", lambda z: L3, grid_band(pier2, WAY[I_HOP2], 1.3) + grid_disc((WAY[I_HOP2][0], WAY[I_HOP2][2]), 3.5), I_HOP2 - 1, I_HOP2),
        ("꼭대기 판", lambda z: L4, grid_ring(STILL, DECK_R[0], DECK_R[1], DECK_TO, DECK_FROM), I_DECK, I_ROW1 - 1),
        ("갈래 관 판", lambda z: L4, grid_rect(*FORK), I_ROW1 - 1, I_ROW1),
        ("냉각 통 뚜껑", lambda z: L4, grid_disc(TANK_C, TANK_R), I_ROW1 + 1, I_ROW2),
        ("받는 플라스크", lambda z: L4, grid_rect(*FLASK), I_ROW2 + 1, len(WAY) - 1),
    )


BLOCKED = {
    ("목 고리", "꼭대기 판"): "꼭대기 판의 가장자리 · 받침과 증류기 목은 못 잡는 매끈한 구리다(구조 A부터 같은 자리). 거꾸로 떨어지면 8.8 m라 체크포인트로 간다",
    ("목 고리", "갈래 관 판"): "갈래 관 판은 머리에서 쇠막대로 매단 판이라 목 고리까지 내려오는 벽이 없다(막대는 매끈한 쇠). 목 고리와 평면으로 겹치지 않게 서쪽으로 비켜 두었다",
    ("동쪽 관 다리", "갈래 관 판"): "사이가 다이빙(최대 4.3 m)보다 넓은 허공이고, 그 너머 8.8 m 위의 매단 판에는 잡을 벽이 없다",
}


def shortcuts():
    fl = floors()
    found = []
    for na, ya, pa, a0, a1 in fl:
        for nb, yb, pb, b0, b1 in fl:
            gain = CUM[b0] - CUM[a1]
            if gain <= SKIP:
                continue
            best = None
            for xa, za in pa:
                ha = ya(za)
                for xb, zb in pb:
                    dy = yb(zb) - ha
                    if dy > CLIMB_MAX or dy < -DROP_MAX:
                        continue
                    d = math.hypot(xb - xa, zb - za)
                    if d <= REACH and (best is None or d < best[0]):
                        best = (d, dy)
            if best:
                found.append((na, nb, best[0], best[1], gain, BLOCKED.get((na, nb), "막는 까닭 없음 — 고칠 것")))
    return found


SHORTCUTS = shortcuts()


# ---------------------------------------------------------------- the printed tables
def report():
    L = []
    p = L.append
    t = budget_total()
    p("## numbers (alchemy_lab_layout.py)\n")
    p("- 걷는 길 %.0f m + 순간이동 %d번(곧은 거리 %.0f m) + 손으로 오르기 %.1f m. 입구 (0, 0, 0) → 출구 (%.0f, %.1f, %.0f). 둥근 홀 지름 %.0f m, 천장 %.0f m, 바닥(저장고) −%.0f m" % (
        walked_total(), len(HOPS), hop_metres(), WORM, EXIT[0], EXIT[1], EXIT[2], 2 * HALL_R, CEILING, -CELLAR))
    p("- 층: 솥 앞 판 · 서쪽 화로탑 %.1f · 목 고리 · 동쪽 관 다리 %.1f · 동쪽 화로탑 %.1f · 꼭대기 판 · 갈래 관 판 · 냉각 통 뚜껑 · 받는 플라스크 %.1f m. 부리 관은 머리 위 %.0f m 넘게" % (
        L1, L2, L3, L4, PIPE_LOW))
    p("- 동쪽 관 다리: 목 고리 → 냉각관 밑 %.1f m(평평), 냉각관은 탑 둘레의 %.0f° 쪽" % (EB_LEN, WORM_DEG))
    p("- ① 풀무: 기둥 사이 %.1f m(%.1f초), 바람 %.1f초 / %.1f초 → 떠날 수 있는 때 %.1f초, 기둥마다 기다림 %.2f초 · 놓칠 확률 %.0f %% · 잃는 값 %.1f초" % (
        POSTS_Z[1] - POSTS_Z[0], POST_RUN, GUST, GUST_CYCLE, GUST_CYCLE - B_BUSY, B_WAIT, 100 * B_P, B_COST))
    p("- ② 관 마디: 열림 %.1f초 / %.1f초, 지나는 데 %.2f초 → 마디마다 기다림 %.2f초 · 빠질 확률 %.1f %%(놓친 사람의 반은 뛰어넘는다) · 잃는 값 %.1f초" % (
        JOINT_OPEN, JOINT_CYCLE, CROSS_JOINT, J_WAIT, 100 * J_P, J_COST))
    p("- ④ 냉각관: 오르기 %.2f초, 덩어리가 지나간 뒤 %.2f ~ %.2f초에 잡기 시작하면 맞지 않는다(%.2f초 / %.1f초) → 기다림 %.2f초 · 맞을 확률 %.0f %% · 잃는 값 %.1f초" % (
        CLIMB_T, W_LO, W_HI, W_HI - W_LO, PUMP_CYCLE, W_WAIT, 100 * W_P, W_COST))
    p("- ⑤ 단지: 거품 %.1f초 + 지나는 %.1f초 / %.1f초 → 단지마다 기다림 %.2f초 · 밀릴 확률 %.0f %% · 잃는 값 %.1f초; 탑 꼭대기 길 %.1f m" % (
        FOAM, POT_ZONE / RUN, POT_CYCLE, P_WAIT, 100 * P_P, P_COST, RING_TOP))
    p("- ⑥ 뚜껑: 김 아래 걷는 길 %.1f m → 만나는 고리 %.2f개, 다이빙 창 %.1f초(놓칠 확률 %.0f %%), 다이빙 한 번 %.1f초, 맞으면 %.1f초" % (
        DECK_STEAM_M, RINGS_MET, DIVE_WINDOW, 100 * L_P, L_DIVE, L_COST))
    p("- ⑦ 선두 혼자: 평균 %.1f번 × %.0f초 = %.1f초(구간의 %.0f %%), 한 번도 안 틀릴 확률 %.1f %%; 10초 앞선 선두 → 나갈 때 %.2f초, 따라잡히는 판 %.0f %%" % (
        A_MEAN, WRONG, A_ALONE, 100 * A_ALONE / t, 100 * A_CLEAN, A_GAP, 100 * A_CAUGHT))
    p("")
    p("| 장치 | 무엇이 움직이나 | 주기 · 창 | 예고 | 한 번 실패한 값 |")
    p("| --- | --- | --- | --- | --- |")
    p("| ① 풀무 둘 · 쇠 기둥 %d(%.1f m마다, 바람막이 판 1.4 m) | 천장 캠 축이 누르는 가죽 풀무 | 풀무마다 %.1f초에 %.1f초 불고, 둘째 풀무는 %.2f초 늦게. 바람은 관 폭(6 m)보다 멀리 민다(%.0f m) | 가죽이 %.1f초 부풀고 관 위에 먼지 · 소리 | 저장고로 → 약 %.0f초 |" % (
        len(POSTS_Z), POSTS_Z[1] - POSTS_Z[0], GUST_CYCLE, GUST, GUST_CYCLE / 2.0, GUST_PUSH, GUST_TELL, B_COST))
    p("| ② 관 마디 %d(다리 %.0f m에 %.0f m마다) | 다리 밑 피스톤 막대 · 탑 밑동의 캠 축 | 마디마다 %.1f초에 %.1f초 열림(틈 %.1f m), 탑 쪽 마디부터 %.1f초씩 늦게 — 걷는 사람 쪽으로 오는 물결 | 이음 테가 %.1f초 먼저 미끄러지고 그을음이 떨어진다 | 저장고로 → 약 %.0f초 |" % (
        len(JOINTS_AT), flat(BRIDGE_A, BRIDGE_B), JOINTS_AT[1] - JOINTS_AT[0], JOINT_CYCLE, JOINT_OPEN, JOINT_GAP, JOINT_STEP, JOINT_TELL, J_COST))
    p("| ③ 박자 원 %d(지름 %.1f m, 원 하나에 %d명) · 밸브판 | 캠 축이 돌리는 밸브 바퀴, 압력계 바늘 | %.0f초마다 '펑' | 바늘이 빨간 칸으로 오르고, 나올 원에서 연기가 먼저 핀다 | 놓치면 다음 박자 %.0f초 |" % (
        CIRCLES_AT_BEAT, CIRCLE_D, CIRCLE_HOLD, BEAT, BEAT))
    p("| ④ 냉각관(%.1f m) · 들보 펌프 | 다리 위 들보 펌프 | %.1f초마다 덩어리 하나, 초당 %.1f m로 오른다 | 들보가 내려가고 관이 불룩, 김(코드) | 다리로 떨어짐 약 %.0f초 |" % (
        WORM, PUMP_CYCLE, SLUG_V, W_COST))
    p("| ⑤ 증류 단지 %d | 모래 판 위 구리 단지(화로) | 단지마다 %.0f초에 한 번(셋이 %.1f초씩 엇갈림), 거품 %.1f초가 둘레 %.0f m를 민다 | 뚜껑이 덜컹, 주둥이 속 거품이 %.1f초 오른다 | 저장고로 → 약 %.0f초 |" % (
        len(POTS_DEG), POT_CYCLE, POT_CYCLE / 3.0, FOAM, FOAM_R, POT_TELL, P_COST))
    p("| ⑥ 투구 뚜껑 | 압력에 들썩이는 머리의 뚜껑 | %.1f초마다 김의 고리가 판 위 1 ~ 1.5 m로 퍼진다(갈래 관 판 쪽은 없음) | 뚜껑이 덜컹, 판에 그을음 고리 %.1f초 먼저 | 저장고로 → 약 %.0f초 |" % (
        LID_CYCLE, LID_TELL, L_COST))
    p("| ⑦ 갈래 관의 원: 갈래 관 판 %d · 냉각 통 %d | 감춘 관 · 홀 벽의 토출구 | 한 자리의 원이 %.0f초마다 함께 '펑', 원 하나에 %d명 | 없음 — 관은 투구 밑 그늘에서 엉킨다. 흔적: 그을린 테 · 회색 연기 / 금빛 방울 | 저장고로 → 약 %.0f초 |" % (
        ROWS[0], ROWS[1], PULSE, CIRCLE_HOLD, WRONG))
    p("")
    p("| 오르는 곳 | 높이 (m) | 폰 | 룩 |")
    p("| --- | --- | --- | --- |")
    for name, metres in PITCHES:
        p("| %s | %.1f | %.0f %% | %.0f %% |" % (name, metres, cost(metres) * 100, cost(metres) / ROOK * 100))
    p("")
    p("| 비트 | 경로 (m) | 기본 이동 | 장치 대기 | 실패 손실 | 경계 읽기 | 합계 |")
    p("| --- | --- | --- | --- | --- | --- | --- |")
    for row in BUDGET:
        p("| %s | %.0f | %.1f | %.1f | %.1f | %.1f | %.1f |" % (row[0], row[1], row[2], row[3], row[4], row[5], row_total(row)))
    p("| **합** | **%.0f** | %.1f | %.1f | %.1f | %.1f | **%.1f** |" % (
        sum(r[1] for r in BUDGET), sum(r[2] for r in BUDGET), sum(r[3] for r in BUDGET), sum(r[4] for r in BUDGET),
        sum(r[5] for r in BUDGET), t))
    p("")
    p("- 보통 한 명 %.1f초(%s), 열두 명 ×%.2f → %.0f초(%s). 장치 제안의 손계산 %.1f초, 대계단 설계 예산 %.0f초, 왕궁 주방 %.0f초, 국왕 집무실 %.1f초." % (
        t, clock(t), CROWD, t * CROWD, clock(t * CROWD), PROPOSAL, STAIR_HALL, KITCHEN, CABINET))
    p("")
    p("| 조건 | 가운데 사람 | 폭 들어올 때 → 나갈 때 | 1등 그대로 | 들어올 때 1등의 틀린 원 | 원 앞 기다림(가장 길 때) |")
    p("| --- | --- | --- | --- | --- | --- |")
    for n in (12, 6):
        for h in (True, False):
            f = FLOW[(n, h)]
            p("| %d명 %s | %.1f초 | %.1f → %.1f초 | %.0f %% | %s | %.1f초(%.0f초) |" % (
                n, "감춘 정답" if h else "숨긴 것 없음", f["time"], f["span_in"], f["span_out"], f["kept"],
                "%.1f개" % f["lead_wrong"] if h else "—", f["wait"], f["wait_max"]))
    p("")
    p("| 체크포인트 | 자리 (x, y, z) — y는 입구 바닥에서 |")
    p("| --- | --- |")
    for n, (name, x, y, z) in enumerate(CHECKPOINTS):
        p("| %d %s | (%.1f, %.1f, %.1f) |" % (n, name, x, y, z))
    p("")
    p("| 떨어지는 곳 | 어디로 | 돌아오는 체크포인트 | 떨어진 값 |")
    p("| --- | --- | --- | --- |")
    for where, how, cp, note, value in FALLS:
        p("| %s | %s | %d %s%s | 약 %.0f초 |" % (where, how, cp, CHECKPOINTS[cp][0], (" · " + note) if note else "", value))
    p("")
    p("| 비트 | 장애물을 빼면 남는 것 | 쉬운 판에서 | 걷는 사람은 | 판 재질 | 닿는 체크포인트 |")
    p("| --- | --- | --- | --- | --- | --- |")
    for row in EASY:
        p("| %s | %s | %s | %s | %s | %s |" % row)
    p("")
    p("| 지름길 후보 (길로 %.0f m 넘게 건너뜀) | 평면 거리 | 높이 차 | 건너뛰는 길 | 막는 것 |" % SKIP)
    p("| --- | --- | --- | --- | --- |")
    for na, nb, d, dy, gain, why in SHORTCUTS:
        p("| %s → %s | %.1f m | %+.1f m | %.0f m | %s |" % (na, nb, d, dy, gain, why))
    if not SHORTCUTS:
        p("| 없음 | | | | |")
    p("")
    p("| # | 길의 점 (x, y, z) |")
    p("| --- | --- |")
    for i, w in enumerate(WAY):
        tag = " ← 다음 점까지 순간이동" if i in HOPS else (" ← 다음 점까지 손으로 오르기" if i == I_CLIMB else "")
        p("| %d | (%.2f, %.1f, %.2f)%s |" % (i, w[0], w[1], w[2], tag))
    p("")
    p("seed 1..5 answers (row 1 of 4 from the west, row 2 of 3 from the west): %s" % ", ".join("%d-%d" % answer(s) for s in range(1, 6)))
    for line in L:
        print(line)
    with open(NUMBERS, "w", encoding="utf-8", newline="\r\n") as f:
        f.write("\n".join(L) + "\n")


# ---------------------------------------------------------------- the drawing
INK, PAPER, CELLAR_C, STONE, COPPER, BRICK, WOOD, CREAM, GOLD = (
    "#2b2622", "#fbf6ea", "#d9cfbf", "#ede5d3", "#c8794a", "#b5654a", "#c9a477", "#f4ecd8", "#d9b44a")
RED, GREEN, BLUE, ORANGE, VIOLET, SLATE, SOOT, STEAM = (
    "#c8472f", "#3f8a4e", "#3f6fb5", "#e8853a", "#7b4fc8", "#8796a3", "#3b3633", "#9fb0bd")
LEVEL_COL = {L0: "#6b6258", L1: "#b0332a", L2: "#e07a2e", L3: "#2f6fb0", L4: "#6a43a8"}
BEATS = [("①", "풀무 바람", 1), ("②", "미끄러지는 관 마디", 5), ("③", "박자 원 · 밸브판", I_HOP1),
         ("④", "냉각 나선관", I_CLIMB), ("⑤", "끓어 넘치는 단지", I_CLIMB + 6), ("⑥", "들썩이는 투구 뚜껑", I_DECK + 4),
         ("⑦", "갈래 관의 원 (따라붙는 구간)", I_ROW1)]


def esc(s):
    return str(s).replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def draw(path):
    out = []
    add = out.append
    W, H = 1600, 1040
    S = 10.5
    PX, PZ = 40.0, 86.0
    X = lambda x: PX + (x - (HALL_C[0] - HALL_R)) * S
    Z = lambda z: PZ + ((HALL_C[1] + HALL_R) - z) * S

    def text(x, y, s, size=12, fill=INK, bold=False, anchor="start"):
        add('<text x="%.1f" y="%.1f" font-size="%d" fill="%s" font-weight="%s" text-anchor="%s">%s</text>'
            % (x, y, size, fill, "bold" if bold else "normal", anchor, esc(s)))

    def circle(x, z, r, fill, stroke=INK, sw=1.0, op=1.0, dash=None):
        d = ' stroke-dasharray="%s"' % dash if dash else ""
        add('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="%s" stroke="%s" stroke-width="%.1f" opacity="%.2f"%s/>'
            % (X(x), Z(z), r * S, fill, stroke, sw, op, d))

    def rect(r, fill, stroke=INK, sw=1.0, op=1.0):
        x0, x1, z0, z1 = r
        add('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" fill="%s" stroke="%s" stroke-width="%.1f" opacity="%.2f"/>'
            % (X(x0), Z(z1), (x1 - x0) * S, (z1 - z0) * S, fill, stroke, sw, op))

    def annulus(c, r0, r1, d0, d1, fill, op=1.0):
        # sector of an annulus from d0 to d1 (degrees, any direction)
        n = max(6, int(abs(d1 - d0) / 5))
        pts = [polar(c, r1, d0 + (d1 - d0) * k / n, 0) for k in range(n + 1)]
        pts += [polar(c, r0, d1 + (d0 - d1) * k / n, 0) for k in range(n + 1)]
        add('<polygon points="%s" fill="%s" stroke="%s" stroke-width="1" opacity="%.2f"/>'
            % (" ".join("%.1f,%.1f" % (X(p[0]), Z(p[2])) for p in pts), fill, INK, op))

    def band(a, b, half, fill, op=1.0):
        dx, dz = b[0] - a[0], b[2] - a[2]
        n = math.hypot(dx, dz)
        ox, oz = -dz / n * half, dx / n * half
        pts = [(a[0] + ox, a[2] + oz), (b[0] + ox, b[2] + oz), (b[0] - ox, b[2] - oz), (a[0] - ox, a[2] - oz)]
        add('<polygon points="%s" fill="%s" stroke="%s" stroke-width="1" opacity="%.2f"/>'
            % (" ".join("%.1f,%.1f" % (X(x), Z(z)) for x, z in pts), fill, INK, op))

    add('<svg xmlns="http://www.w3.org/2000/svg" width="%d" height="%d" viewBox="0 0 %d %d" font-family="Malgun Gothic, Noto Sans KR, sans-serif">' % (W, H, W, H))
    add('<defs><marker id="ar" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse"><path d="M0,0 L10,5 L0,10 z" fill="%s"/></marker></defs>' % INK)
    add('<rect width="100%%" height="100%%" fill="%s"/>' % PAPER)
    text(40, 34, "2-7 왕실 연금술실 — 설계서 v0.1 배치도 (구조 A 바퀴살 · 권하는 장치 짝)", 22, INK, True)
    text(40, 56, "설계 숫자로 그린 것이고 게임을 찍은 것이 아니다. 아무도 달려 보지 않았다. 숫자: ArtSource/PawnRush/RoyalAlchemyLab/alchemy_lab_layout.py", 12, "#6a5f52")
    # the hall and the store
    circle(HALL_C[0], HALL_C[1], HALL_R, CELLAR_C, "#8a6a48", 3)
    # the entry plate and the stem pipe
    rect(ENTRY_PLATE, STONE)
    rect(STEM, COPPER)
    for z in POSTS_Z:
        rect((0.7, 2.1, z - 0.3, z + 0.3), "#6d6a66")
    for z0, z1, off in ZONES:
        zc = (z0 + z1) / 2.0
        add('<polygon points="%.1f,%.1f %.1f,%.1f %.1f,%.1f %.1f,%.1f" fill="#8a5a3a" stroke="%s"/>' % (
            X(4.0), Z(zc - 1.2), X(9.0), Z(zc - 3.0), X(9.0), Z(zc + 3.0), X(4.0), Z(zc + 1.2), INK))
        add('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="1.5" stroke-dasharray="6 4" marker-end="url(#ar)"/>' % (
            X(3.5), Z(zc), X(-6.0), Z(zc), STEAM))
    # the still
    circle(STILL[0], STILL[1], CAULDRON_R, COPPER, INK, 1.2, 0.9)
    annulus(STILL, *FRONT_PLATE, WOOD)                          # the cauldron's front plate
    annulus(STILL, NECK_RING_R[0], NECK_RING_R[1], NECK_RING_DEG[0], NECK_RING_DEG[1], WOOD)
    annulus(STILL, DECK_R[0], DECK_R[1], DECK_TO, DECK_FROM, CREAM, 0.95)
    annulus(STILL, DECK_R[0] + 0.1, DECK_R[1] - 0.1, STEAM_FREE[1], DECK_FROM, "none", 1.0)
    rect(FORK, CREAM, INK, 1.2, 0.95)
    circle(STILL[0], STILL[1], NECK_R, "#a8653e")
    circle(STILL[0], STILL[1], HEAD_R, "none", INK, 1.2, 1.0, "5 3")
    for d in range(int(STEAM_FREE[1]), int(DECK_FROM) + 1, 20):
        p0, p1 = polar(STILL, 4.3, d, 0), polar(STILL, 7.7, d, 0)
        add('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="1.2" stroke-dasharray="3 3"/>' % (
            X(p0[0]), Z(p0[2]), X(p1[0]), Z(p1[2]), STEAM))
    # the towers and their bridges
    for c, top in ((WEST_T, L1), (EAST_T, L3)):
        circle(c[0], c[1], TOWER_R, BRICK, INK, 1.2)
        circle(c[0], c[1], 2.2, SOOT)
    band(BRIDGE_A, BRIDGE_B, 1.3, COPPER)
    for s in JOINTS_AT:
        k = s / flat(BRIDGE_A, BRIDGE_B)
        x, z = lerp(BRIDGE_A[0], BRIDGE_B[0], k), lerp(BRIDGE_A[2], BRIDGE_B[2], k)
        circle(x, z, 0.8, "#b08a3a")
    band(WAY[I_HOP1 - 1], WAY[I_HOP1], 1.3, WOOD)
    band(EB_A, WORM_FOOT, 1.3, COPPER)
    for d in range(int(WORM_DEG) - 30, int(WORM_DEG) + 31, 10):
        p0 = polar(EAST_T, TOWER_R + 0.4, d, 0)
        circle(p0[0], p0[2], 0.45, ORANGE, INK, 0.6)
    band(WAY[I_HOP2 - 1], WAY[I_HOP2], 1.3, WOOD)
    for d in POTS_DEG:
        p0 = polar(EAST_T, 3.6, d, 0)
        circle(p0[0], p0[2], 1.3, COPPER, INK, 1.0)
        circle(p0[0], p0[2], FOAM_R + 1.3, "none", "#bcb39b", 1.0, 1.0, "3 3")
    # the catch-up
    circle(TANK_C[0], TANK_C[1], TANK_R, "#b98a5a", INK, 1.4)
    rect(FLASK, GOLD, INK, 1.4)
    for (x, z) in ROW1:
        circle(x, z, CIRCLE_D / 2.0, "#e9def8", VIOLET, 1.8)
    for (x, z) in ROW2:
        circle(x, z, ROW2_D / 2.0, "#e9def8", VIOLET, 1.8)
    # the beak pipe overhead
    pts = " ".join("%.1f,%.1f" % (X(x), Z(z)) for x, z in BEAK_PIPE)
    add('<polyline points="%s" fill="none" stroke="%s" stroke-width="9" stroke-opacity="0.35" stroke-linejoin="round"/>' % (pts, COPPER))
    add('<polyline points="%s" fill="none" stroke="%s" stroke-width="1.2" stroke-dasharray="8 5"/>' % (pts, INK))
    # beat circles (two at each beat place)
    for i in (I_HOP1, I_HOP2):
        a = WAY[i]
        for dz in (-1.8, 1.8):
            circle(a[0], a[2] + dz, CIRCLE_D / 2.0, "#e9def8", VIOLET, 1.8)
    # the way
    for i, (a, b) in enumerate(zip(WAY, WAY[1:])):
        if i in HOPS:
            add('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="2.6" stroke-dasharray="2 6"/>' % (
                X(a[0]), Z(a[2]), X(b[0]), Z(b[2]), VIOLET))
        else:
            col = LEVEL_COL.get(max(a[1], b[1]) if a[1] != b[1] else a[1], "#555")
            add('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="3.4" stroke-linecap="round"/>' % (
                X(a[0]), Z(a[2]), X(b[0]), Z(b[2]), col))
    for n, (name, x, y, z) in enumerate(CHECKPOINTS):
        add('<rect x="%.1f" y="%.1f" width="12" height="12" fill="%s" stroke="%s" transform="rotate(45 %.1f %.1f)"/>' % (
            X(x) - 6, Z(z) - 6, "#ffffff", GREEN, X(x), Z(z)))
        text(X(x) + 9, Z(z) + 4, str(n), 10, GREEN, True)
    for key, name, i in BEATS:
        a = WAY[i]
        add('<circle cx="%.1f" cy="%.1f" r="11" fill="#ffffff" stroke="#8a1f1a" stroke-width="1.8"/>' % (X(a[0]) - 16, Z(a[2]) - 14))
        text(X(a[0]) - 16, Z(a[2]) - 10, key, 12, "#8a1f1a", True, "middle")
    text(X(0), Z(-1.8), "입구", 12, INK, True, "middle")
    text(X(0), Z(81.0), "출구 (17.6 m)", 12, INK, True, "middle")
    labels = (("줄기 관 0 → 4.4", 4.5, 4.0), ("솥 앞 판 4.4", -14.0, 29.0), ("서쪽 화로탑 4.4", -36.0, 61.0),
              ("목 고리 8.8", -3.0, 62.5), ("동쪽 관 다리 8.8", 10.0, 49.5), ("냉각관 4.4 m", 24.5, 54.5),
              ("동쪽 화로탑 13.2", 23.0, 31.0), ("꼭대기 판 17.6", -15.5, 47.5), ("갈래 관 판 17.6", -24.0, 62.0),
              ("냉각 통 17.6", 19.5, 64.0), ("받는 플라스크 17.6", 8.0, 76.5), ("점선 띠: 부리 관 (머리 위 21 m 넘게)", -24.0, 66.5))
    for s, x, z in labels:
        text(X(x), Z(z), s, 11, INK)
    add('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="2"/>' % (X(-40), Z(-3), X(-30), Z(-3), INK))
    text(X(-29.5), Z(-3) + 4, "10 m", 10, INK)
    text(X(-40), Z(-5.2), "홀 바닥 −9 m는 저장고(통 더미) — 어디서 떨어져도 8 m 넘게 떨어져 체크포인트로 간다", 11, "#6b6258")
    # the legend
    lx, ly = 920, 90
    text(lx, ly, "색", 14, INK, True)
    items = ((LEVEL_COL[L0], "입구 0"), (LEVEL_COL[L1], "4.4 m"), (LEVEL_COL[L2], "8.8 m"), (LEVEL_COL[L3], "13.2 m"),
             (LEVEL_COL[L4], "17.6 m"))
    for k, (c, s) in enumerate(items):
        add('<line x1="%d" y1="%d" x2="%d" y2="%d" stroke="%s" stroke-width="4"/>' % (lx + k * 105, ly + 18, lx + k * 105 + 26, ly + 18, c))
        text(lx + k * 105 + 32, ly + 22, s, 11)
    add('<line x1="%d" y1="%d" x2="%d" y2="%d" stroke="%s" stroke-width="2.6" stroke-dasharray="2 6"/>' % (lx, ly + 42, lx + 26, ly + 42, VIOLET))
    text(lx + 32, ly + 46, "순간이동(원 → 짝 원)", 11)
    add('<rect x="%d" y="%d" width="10" height="10" fill="#fff" stroke="%s" transform="rotate(45 %d %d)"/>' % (lx + 216, ly + 37, GREEN, lx + 221, ly + 42))
    text(lx + 234, ly + 46, "체크포인트", 11)
    add('<circle cx="%d" cy="%d" r="6" fill="#e9def8" stroke="%s" stroke-width="1.8"/>' % (lx + 340, ly + 42, VIOLET))
    text(lx + 352, ly + 46, "원", 11)
    add('<line x1="%d" y1="%d" x2="%d" y2="%d" stroke="%s" stroke-width="1.5" stroke-dasharray="6 4"/>' % (lx + 390, ly + 42, lx + 416, ly + 42, STEAM))
    text(lx + 422, ly + 46, "바람 · 김(코드)", 11)
    # the height along the way
    gx, gy, gw, gh = 920, 170, 640, 260
    text(gx, gy - 12, "길을 따라 본 높이 (걷는 길 m — 순간이동은 걷기 12 m로 셈)", 14, INK, True)
    dist, xs = 0.0, []
    for i, (a, b) in enumerate(zip(WAY, WAY[1:])):
        xs.append(dist)
        dist += 12.0 if i in HOPS else (0.0 if i == I_CLIMB else seg(a, b)[1])
    xs.append(dist)
    k = gw / dist
    Y = lambda y: gy + gh - (y + 2.0) / 22.0 * gh
    add('<rect x="%d" y="%d" width="%d" height="%d" fill="#fffdf7" stroke="#cdbfa8"/>' % (gx, gy, gw, gh))
    for y in (0, 4.4, 8.8, 13.2, 17.6):
        add('<line x1="%d" y1="%.1f" x2="%d" y2="%.1f" stroke="#e3d8c4"/>' % (gx, Y(y), gx + gw, Y(y)))
        text(gx - 6, Y(y) + 4, "%.1f" % y, 10, "#6a5f52", False, "end")
    for i, (a, b) in enumerate(zip(WAY, WAY[1:])):
        x0, x1 = gx + xs[i] * k, gx + xs[i + 1] * k
        if i in HOPS:
            add('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="2.4" stroke-dasharray="2 5"/>' % (x0, Y(a[1]), x1, Y(b[1]), VIOLET))
        elif i == I_CLIMB:
            add('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="4"/>' % (x0, Y(a[1]), x1 + 0.5, Y(b[1]), ORANGE))
        else:
            add('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="3"/>' % (x0, Y(a[1]), x1, Y(b[1]), INK))
    for key, name, i in BEATS:
        text(gx + xs[i] * k, Y(WAY[i][1]) - 10, key, 12, "#8a1f1a", True, "middle")
    text(gx + gw, gy + gh + 16, "%.0f m" % dist, 10, "#6a5f52", False, "end")
    # the time budget
    bx, by = 920, 480
    t = budget_total()
    text(bx, by - 12, "시간 예산 — 보통 한 명 %.1f초, 열두 명 ×%.2f → %.0f초" % (t, CROWD, t * CROWD), 14, INK, True)
    parts = ((2, "#8f8576", "이동"), (3, "#3f6fb5", "장치 대기"), (4, RED, "실패 손실"), (5, "#c9a477", "읽기"))
    scale = 3.0
    for n, row in enumerate(BUDGET):
        y = by + 10 + n * 34
        text(bx, y + 15, row[0].split(" (")[0], 12, INK)
        x = bx + 190
        for idx, col, _ in parts:
            w = row[idx] * scale
            add('<rect x="%.1f" y="%d" width="%.1f" height="20" fill="%s"/>' % (x, y, w, col))
            x += w
        text(x + 6, y + 15, "%.1f초" % row_total(row), 11, INK)
    y = by + 10 + len(BUDGET) * 34 + 6
    for k2, (idx, col, s) in enumerate(parts):
        add('<rect x="%d" y="%d" width="14" height="14" fill="%s"/>' % (bx + 190 + k2 * 110, y, col))
        text(bx + 190 + k2 * 110 + 20, y + 12, s, 11)
    f = FLOW[(12, True)]
    text(bx, y + 44, "흐름 모델(12명 · 감춘 정답): 가운데 사람 %.0f초, 무리의 폭 %.0f → %.0f초, 1등 그대로 %.0f %%" % (
        f["time"], f["span_in"], f["span_out"], f["kept"]), 12, INK)
    text(bx, y + 64, "⑦ 10초 앞선 선두 → 나갈 때 %.1f초, 따라잡히는 판 %.0f %%" % (A_GAP, 100 * A_CAUGHT), 12, INK)
    add('</svg>')
    with open(path, "w", encoding="utf-8", newline="\n") as fh:
        fh.write("\n".join(out) + "\n")
    print("drawn %s" % path)


if __name__ == "__main__":
    report()
    if len(sys.argv) > 1:
        draw(sys.argv[1])

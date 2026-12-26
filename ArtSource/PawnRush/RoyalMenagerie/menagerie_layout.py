# The Royal Menagerie (왕실 동물원, Pawn Rush 1-7, early obstacle course, level design v0.1, R1121): the one place its
# numbers are worked out. Heights from the forecourt's floor (0), which is the section's frame (the entry's threshold
# is the origin). x east, y up, z north (the way in), metres.
#
# The place: the King's chess zoo under one iron birdcage (radius 54 m), on feeding day. The animals are the obstacles
# and they do what such animals do (the user, 12-20: "장애물이 곧 동물이 되게" · "체스랑 관련 있는 동물들로 하고
# 재밌는 걸로"); the user will give the animal models from Tripo. No chess pieces appear.
# The way (structure A, across the pit, the user's pick 12-20 "A로 가자"): the forecourt (0), the tigers' lane
# under the west hill (0), across the chess-board pit where the elephants walk only diagonally (0), up the eating
# elephant's saddle net onto the east tier (4.4), over the ha-ha in a kangaroo's pouch onto the north-east tier (8.8),
# across the giraffe pen on a lowered neck (8.8), past the crabs' beach and over the hippos' backs (8.8), and up the
# orangutans' stepped chess table - "which hand?" - onto the golden observatory (13.2) and out to the north-west.
# The devices (the user's pick 12-20 "권하는 짝으로"; ① then "고슴도치 빼고 호랑이로" → "가 먹이 줄로"): ① tigers chasing
# lumps of meat dragged across the lane on ropes (the hedgehogs' 가 until then), ② 다 diagonal elephants and
# the saddle net, ③ 바 the pouch dive, ④ 아 the lowered neck, ⑤ 차 the crab file and the hippo backs, ⑥ ㄱ "which
# hand?" - the promotion stair with four orangutans (the catch-up stretch).
#
#   python menagerie_layout.py                 prints the tables (markdown, pasted into the design doc as they are)
#   python menagerie_layout.py <plan.svg>      also draws the plan, the height along the way and the time budget
#   python menagerie_layout.py <plan.svg> --png   and a PNG next to the SVG (for looking at; it stays out of the repo)
#
# Also writes the printed tables to menagerie_layout_numbers.txt next to this file. Nothing here is in Unity; nobody
# has run it - hand reckoning, small walks with a fixed seed and a flow model. The room's shapes for the drawing are
# read from menagerie_options.json (option A, the structure step); every number the design uses is in this file.
import heapq
import json
import math
import os
import random
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
NUMBERS = os.path.join(HERE, "menagerie_layout_numbers.txt")
OPTIONS = os.path.join(HERE, "menagerie_options.json")


def fall(h):
    # seconds to fall h metres
    return math.sqrt(2.0 * max(0.0, h) / 9.81)


def wait_for(busy, cycle):
    # expected wait of someone arriving at a random time for a gate that is shut 'busy' seconds of every 'cycle'
    busy = max(0.0, min(cycle, busy))
    return busy * busy / (2.0 * cycle)


def clock(seconds):
    s = int(round(seconds))
    return "%d분 %02d초" % (s // 60, s % 60)


def mean(v):
    return sum(v) / float(len(v))


def pct(v, q):
    v = sorted(v)
    return v[min(len(v) - 1, int(q * len(v)))]


def flat(a, b):
    return math.hypot(b[0] - a[0], b[-1] - a[-1])


# ---------------------------------------------------------------- the pawn (Assets/Settings/RagdollTuning.asset as
# kings_cabinet_layout.py read it 2026-12-16; references/numbers.md read 2026-12-20)
RUN, SPRINT, CLIMB_UP, STAMINA, ROOK = 2.5, 3.6, 1.2, 8.0, 0.7
JUMP_LEDGE, JUMP_TOP = 0.6, 0.87
DIVE = RUN + 3.0
KNOCK_FALL, MAX_DROP, DOWN, KV_DELAY, WATER_DELAY = 4.1, 8.0, 1.2, 1.5, 5.0
TOP_OUT = 0.45
PAWN_W, PAWN_H = 0.7, 1.75
CROWD = 1.12
STAIR_HALL, BANQUET, PROPOSAL = 157.0, 160.0, 150.3    # PROPOSAL: the device proposal's hand count (menagerie_ideas.py)
READ = 0.5                       # s spent reading a device before going (the grand stair hall's way of counting)
TIMING_ERR = 0.3                 # guess: how far off an ordinary player's timing is (s): a window w is missed about
                                 # TIMING_ERR / (TIMING_ERR + w) of the time


def miss(window):
    return TIMING_ERR / (TIMING_ERR + max(0.0, window))


# ---------------------------------------------------------------- the place
R, CZ = 54.0, 54.0               # the birdcage: radius, centre (0, CZ); the south bars hold the entry gate
CAGE_WALL, CAGE_TOP = 18.0, 34.0
L0, L1, L2, L3 = 0.0, 4.4, 8.8, 13.2   # forecourt and pit · east tier · north-east and north tiers · observatory
TIER_R = (36.0, 53.0)            # the tiers run round the cage between these radii


def P(b, r, y=0.0):
    # a point by its bearing from the cage's centre (0 = north, 90 = east), radius and height
    a = math.radians(b)
    return (round(r * math.sin(a), 2), round(y, 2), round(CZ + r * math.cos(a), 2))


def bearing(x, z):
    return math.degrees(math.atan2(x, z - CZ))


# ① the tigers' lane: forecourt level, between the pit rail's pocket (r 30.5) and the hill bank's foot (r 35.5)
LANE_R, RAIL_R, BANK_FOOT, HILL_R, HILL_Y = 33.0, 30.5, 35.5, 41.0, L1
LANE_B = (206.0, 262.0)
LINE_B = tuple(218.0 + 8.4 * k for k in range(6))     # 6 meat lines (ropes in grooves), about 4.8 m apart along the lane
RAIL_GATE_B = 265.0              # the pit rail's one gate (the structure step had it at 258; moved for length)
# ② the pit: an 8 x 8 board of 5 m squares, its rail with one gate (west); the east tier's wall at r 36
BOARD = (-20.0, 20.0, 34.0, 74.0)
SQ = 5.0
GATE = (-21.5, 0.0, 51.5)
WALL_ELEPHANT = P(82.0, 33.2)    # stands in the pit against the east tier, eating from its hay rack
NET = (2.4, 4.4)                 # the saddle net on its flank: width, height (orange, grabbable)
BACK_WALK = 4.5                  # m over its back onto the tier
# ③ the ha-ha between the east tier (4.4) and the north-east tier (8.8): bearings 52 .. 62, a dry ditch (KillVolume)
HAHA_B = (52.0, 62.0)
ROO_AT = tuple(P(64.0, r, L1) for r in (38.5, 42.5, 46.5))
# ④ the giraffe pen (floor 0): bearings 30 .. 41; two giraffes stand in it with their shoulders at 8.8
PEN_B = (30.0, 41.0)
NECK_R = (40.0, 44.5)            # the two necks' lines across the pen
NECK = (1.4, 8.1)                # width, length (the pen at r 42)
# ⑤ the beach (8.8): bearings 22 .. 30; the hippo pool: bearings -4 .. 22 (water at 7.8, WaterZone)
BEACH_B = (22.0, 30.0)
POOL_B = (-4.0, 22.0)
POOL_WATER = L2 - 1.0
# ⑥ the orangutans' stepped chess table: the plate (8.8) and three rows 1.1 m up each, then the observatory (13.2)
PLATE_B = (-4.0, -12.0)
ROW_B = (-12.0, -16.5, -21.0, -25.5)      # row k runs ROW_B[k - 1] .. ROW_B[k]
ROW_Y = (L2, L2 + 1.1, L2 + 2.2, L2 + 3.3)
OBS = (-24.6, L3, 90.48)         # the golden observatory: base r 6.5 (0 .. 13.2), gold deck r 5 (13.2 .. 22)
EXIT = (-24.6, L3, 102.5)

# The way. Index names are used by the budget, the checkpoints and the drawing.
WAY = []
IX = {}


def way_add(name, p):
    if name:
        IX[name] = len(WAY)
    WAY.append(tuple(p))


way_add("entry", (0.0, 0.0, 0.0))
way_add(None, (0.0, 0.0, 9.0))
way_add(None, (-12.31, 0.0, 20.17))
for k in range(9):
    b = LANE_B[0] + (LANE_B[1] - LANE_B[0]) * k / 8.0
    way_add("lane0" if k == 0 else ("lane1" if k == 8 else None), P(b, LANE_R))
way_add(None, P(RAIL_GATE_B, RAIL_R + 0.2))
way_add("gate", GATE)
way_add("board1", (19.0, 0.0, 62.0))
way_add("netfoot", (WALL_ELEPHANT[0] - 1.4, 0.0, WALL_ELEPHANT[2]))
way_add("tier", (38.13, L1, 59.36))
way_add(None, (41.36, L1, 61.29))
way_add(None, (39.94, L1, 66.98))
way_add("roo", P(64.0, 42.0, L1))
way_add("ne", P(51.0, 42.0, L2))
way_add("pen0", P(PEN_B[1] + 0.5, 42.0, L2))
way_add("pen1", P(PEN_B[0] - 0.5, 42.0, L2))
way_add("pool0", P(BEACH_B[0], 42.0, L2))
for k in range(1, 4):
    way_add(None, P(POOL_B[1] + (POOL_B[0] - POOL_B[1]) * k / 4.0, 42.0, L2))
way_add("pool1", P(POOL_B[0], 42.0, L2))
way_add("plate", P(-8.0, 42.0, L2))
way_add("row1", P(-14.25, 42.0, ROW_Y[1]))
way_add("row2", P(-18.75, 42.0, ROW_Y[2]))
way_add("row3", P(-23.25, 42.0, ROW_Y[3]))
way_add("obs", P(-27.0, 42.0, L3))
way_add(None, (-24.6, L3, 94.98))
way_add("exit", EXIT)


def seg(a, b):
    f = math.hypot(b[0] - a[0], b[2] - a[2])
    return f, math.hypot(f, b[1] - a[1])


def leg(n0, n1):
    i0, i1 = IX[n0], IX[n1]
    return sum(seg(a, b)[0] for a, b in zip(WAY[i0:i1], WAY[i0 + 1:i1 + 1]))


def way_length():
    total = level = 0.0
    for a, b in zip(WAY, WAY[1:]):
        f, s = seg(a, b)
        level += f
        total += s
    return total, level


def at_metre(name):
    return leg("entry", name)


LANE_LEN = leg("lane0", "lane1")
LINE_S = tuple(LANE_R * math.radians(b - LANE_B[0]) for b in LINE_B)   # where each meat line crosses the lane

# ---------------------------------------------------------------- ① tigers on the meat lines (가)
# The user, 12-20: "고슴도치 빼고 호랑이로 해서 기획 해", then "가 먹이 줄로" (the three tiger candidates are in
# menagerie_tiger.py). At each of six places a rope runs in a groove from a winch post on the hill top, down the bank and
# across the lane, to a post by the rail; the winch (its wheel turns in sight) runs on the section's clock. It drags a
# lump of meat down to the rail and, once that is eaten, the next lump back up. The place's tiger chases each lump: it
# crouches and wiggles its rump while the lump starts down (the tell), sprints down the bank and across the lane, pins
# the lump by the rail and eats it lying along the rail (a hurdle by the rail; the way line in the lane's middle stays
# clear), gets up when the next lump starts up, chases it back across the lane and up the bank, eats that on the hill
# top and goes again: two crossings a turn. The places' turns start in a shuffled order so no wave runs along the lane.
# Size: the royal giant breed like the other animals, x1.5 a Bengal tiger (the user, 12-20, "크기는 확인 해보고":
# x1.0 / 1.3 / 1.5 / 1.8 / 2.0 were walked; at x2 an eating tiger leaves 0.3 m beside the way strip, at x1.5 0.75 m;
# checked again on the graybox camera).
TIG_SCALE = 1.5
TIG_L, TIG_W, TIG_H = 2.8 * TIG_SCALE, 0.9 * TIG_SCALE, 1.0 * TIG_SCALE   # body nose to rump, width, shoulder
TIG_WIGGLE, TIG_V_DOWN, TIG_TURN, TIG_EAT_RAIL = 1.0, 7.0, 0.3, 1.6
TIG_RISE, TIG_V_UP, TIG_V_BANK, TIG_EAT_TOP = 0.4, 6.0, 4.0, 1.4
TIG_LATE_DOWN, TIG_LATE_UP = 0.2, 0.35   # guesses: a long, plain charge down; a short tell (the tiger getting up) going up
TIG_KNOCK = DOWN + 1.6 + 0.4 * (TIG_SCALE - 1.0)   # bowled over by a running tiger and rolled: about 3 s
TIG_ORDER = (0, 3, 1, 4, 2, 5)
BANK_LEN = math.hypot(HILL_R - BANK_FOOT, HILL_Y)
TIG_PIN = RAIL_R + TIG_W / 2.0 + 0.05                 # the eating tiger's middle, lying along the rail
TIG_TOP = HILL_R + TIG_L / 2.0                        # its middle while on the hill top
TIG_DOWN_AT = TIG_WIGGLE + (TIG_TOP - TIG_L / 2.0 - HILL_R + BANK_LEN + BANK_FOOT - (LANE_R + PAWN_W / 2.0)) / TIG_V_DOWN
TIG_DOWN_OCC = (TIG_L + PAWN_W) / TIG_V_DOWN + TIG_TURN
TIG_RUN_DOWN = (TIG_TOP - HILL_R + BANK_LEN + BANK_FOOT - TIG_PIN) / TIG_V_DOWN
TIG_UP0 = TIG_WIGGLE + TIG_RUN_DOWN + TIG_TURN + TIG_EAT_RAIL
TIG_UP_AT = TIG_UP0 + TIG_RISE + max(0.0, (LANE_R - PAWN_W / 2.0) - (TIG_PIN + TIG_L / 2.0)) / TIG_V_UP
TIG_UP_OCC = (TIG_L + PAWN_W) / TIG_V_UP + TIG_TURN
TIG_RUN_UP = (BANK_FOOT - TIG_PIN) / TIG_V_UP + (BANK_LEN + TIG_TOP - HILL_R) / TIG_V_BANK
TIG_CYCLE = TIG_UP0 + TIG_RISE + TIG_RUN_UP + TIG_EAT_TOP
TIG_CROSS = ((TIG_DOWN_AT, TIG_DOWN_OCC, TIG_LATE_DOWN), (TIG_UP_AT, TIG_UP_OCC, TIG_LATE_UP))
TIG_OFF = tuple(TIG_ORDER.index(k) * TIG_CYCLE / len(LINE_B) for k in range(len(LINE_B)))
TIG_CLEAR = (LANE_R - PAWN_W / 2.0) - (RAIL_R + TIG_W + 0.05)
assert TIG_CLEAR > 0.5, "an eating tiger must leave the way strip clear"


def tiger_state(k, t):
    # for the drawing: (radius of the tiger's middle, what it is doing, meat lump's radius)
    u = (t - TIG_OFF[k]) % TIG_CYCLE
    if u < TIG_WIGGLE:
        return TIG_TOP, "씰룩", HILL_R - u * 5.0
    u -= TIG_WIGGLE
    if u < TIG_RUN_DOWN + TIG_TURN:
        f = min(1.0, u / TIG_RUN_DOWN)
        return TIG_TOP - f * (TIG_TOP - TIG_PIN), "내려감", max(RAIL_R + 0.6, HILL_R - (TIG_WIGGLE + u) * 5.0)
    u -= TIG_RUN_DOWN + TIG_TURN
    if u < TIG_EAT_RAIL:
        return TIG_PIN, "먹음(난간)", None
    u -= TIG_EAT_RAIL
    if u < TIG_RISE + TIG_RUN_UP:
        f = max(0.0, (u - TIG_RISE) / TIG_RUN_UP)
        return TIG_PIN + f * (TIG_TOP - TIG_PIN), "올라감", min(HILL_R + 0.5, RAIL_R + 0.6 + u * 5.0)
    return TIG_TOP, "먹음(언덕)", None


def lane_walk(rng, sf):
    # one ordinary runner along the lane at a random time: returns (seconds, waited, lost to knocks)
    t0 = rng.uniform(0.0, 100.0)
    v = RUN * sf
    t, s, waited, lost = t0, 0.0, 0.0, 0.0
    for k, sk in enumerate(LINE_S):
        t += (sk - s) / v
        s = sk
        near = t - (TIG_W / 2.0 + PAWN_W / 2.0) / v
        strip = (TIG_W + PAWN_W) / v
        n0 = int(math.floor((t - TIG_OFF[k]) / TIG_CYCLE))
        hit = None
        for n in range(n0 - 1, n0 + 2):
            for at, occ, late in TIG_CROSS:
                tc = TIG_OFF[k] + n * TIG_CYCLE + at
                if tc + occ < near or tc > near + strip:
                    continue
                if hit is None or tc < hit[0]:
                    hit = (tc, occ, late)
        if hit:
            tc, occ, late = hit
            if rng.random() < late:
                lost += TIG_KNOCK
                t += TIG_KNOCK
            else:
                w = tc + occ - near + 0.2
                waited += w
                t += w
    t += (LANE_LEN - s) / v
    return t - t0, waited, lost


# ---------------------------------------------------------------- ② elephants (다)
# Four elephants on the board step one square diagonally at every bell (BELL s): the bell rings, dust rises on the
# squares they will land on, and STEP_T s later they land there with a stomp. At the board's edge an elephant bounces
# like a bishop's ray off the edge: each axis runs 0 .. 7 .. 0 (a 14-bell round). They never meet: phases chosen so.
BELL, STEP_T, ELEPHANTS = 2.0, 1.3, 8
STOMP = DOWN + 1.8               # stomped: knocked down and kicked aside, about 3 s
DODGE = 0.6                      # s lost hopping off a dusted square
DETOUR = 2.0                     # s lost going round a standing elephant or a dusted square ahead
E_LATE = 0.25                    # guess: a dusted square left too late


def tri(u):
    u %= 14
    return 7 - abs(7 - u)


def elephant_sq(ph, n):
    return tri(ph[0] + n), tri(ph[1] + n)


def sq_colour(ph):
    # 0 = dark (the wood squares), 1 = light; it never changes along an elephant's walk
    c, r = elephant_sq(ph, 0)
    return (c + r) % 2


def pick_elephants():
    # greedy over a fixed order: no two on one square at a bell, none swapping squares or crossing corners across a
    # step (their bodies would meet), none stepping onto the square another is leaving
    order = [(a, b) for a in range(14) for b in range(14)]
    random.Random(1121).shuffle(order)
    chosen = []
    for ph in order:
        ok = True
        for q in chosen:
            for n in range(14):
                p0, p1 = elephant_sq(ph, n), elephant_sq(ph, n + 1)
                q0, q1 = elephant_sq(q, n), elephant_sq(q, n + 1)
                mid_p = (p0[0] + p1[0], p0[1] + p1[1])
                mid_q = (q0[0] + q1[0], q0[1] + q1[1])
                if p0 == q0 or p1 == q0 or q1 == p0 or mid_p == mid_q:
                    ok = False
                    break
            if not ok:
                break
        if ok and sum(1 for q in chosen if sq_colour(q) == sq_colour(ph)) < ELEPHANTS // 2:
            chosen.append(ph)
        if len(chosen) == ELEPHANTS:
            break
    assert len(chosen) == ELEPHANTS, "no collision-free set of elephants"
    return tuple(chosen)


E_PHASE = pick_elephants()


def board_path():
    # the squares the straight way from the gate to the east edge crosses, with metres in each
    a = (BOARD[0], GATE[2])
    b = (BOARD[1], 61.5)
    L = math.hypot(b[0] - a[0], b[1] - a[1])
    out = []
    steps = 400
    for i in range(steps):
        f = (i + 0.5) / steps
        x, z = a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f
        sq = (min(7, int((x - BOARD[0]) // SQ)), min(7, int((z - BOARD[2]) // SQ)))
        if out and out[-1][0] == sq:
            out[-1][1] += L / steps
        else:
            out.append([sq, L / steps])
    return [(s, m) for s, m in out], L


BOARD_PATH, BOARD_LEN = board_path()


def square_danger(sq, t, n_bell0):
    # is square sq dangerous at time t, and until when? (an elephant stands on it or is landing on it)
    # returns the time it is clear again, or None if clear now. n_bell0: the bell index offset of this walk
    n = int(math.floor(t / BELL))
    until = None
    for m in (n - 1, n):
        tb = m * BELL
        for ph in E_PHASE:
            if elephant_sq(ph, n_bell0 + m + 1) == sq and tb <= t < tb + BELL + STEP_T * 0.5:
                until = max(until or 0.0, tb + BELL + STEP_T * 0.5)
    return until


def board_walk(rng, sf):
    # one ordinary runner across the board at a random time: returns (seconds, waited/detoured, lost to stomps)
    n0 = rng.randrange(14)
    t0 = rng.uniform(0.0, BELL)
    v = RUN * sf
    t, waited, lost = t0, 0.0, 0.0
    for sq, m in BOARD_PATH:
        busy = square_danger(sq, t, n0)
        if busy is not None:
            w = min(busy - t, DETOUR)
            waited += w
            t += w
        t_out = t + m / v
        # a bell inside the stay: is this square the landing square?
        nb = int(math.floor(t / BELL)) + 1
        while nb * BELL < t_out - 0.2:
            tb = nb * BELL
            if any(elephant_sq(ph, n0 + nb + 1) == sq for ph in E_PHASE) and t_out > tb + STEP_T - 0.1:
                if rng.random() < E_LATE:
                    lost += STOMP
                    t_out += STOMP
                else:
                    waited += DODGE
                    t_out += DODGE
                break
            nb += 1
        t = t_out
    return t - t0, waited, lost


NET_CLIMB = NET[1] / CLIMB_UP
NET_S = NET_CLIMB + TOP_OUT + BACK_WALK / RUN

# ---------------------------------------------------------------- ③ kangaroos (바)
# Three kangaroos at the ha-ha's edge, ROO_GAP s apart. Each: crouch with the pouch open (mouth 0.6 m above the floor:
# only a dive or a jump gets in), two tail thumps (dust - it leaves), a hop over the ha-ha up a tier, lean forward and
# tip the rider out, hop back. One seat: a full pouch bounces the next diver off.
ROO_CROUCH, ROO_THUMP, ROO_HOP, ROO_TIP, ROO_BACK = 1.8, 0.6, 1.3, 0.8, 1.3
ROO_CYCLE = ROO_CROUCH + ROO_THUMP + ROO_HOP + ROO_TIP + ROO_BACK
ROO_GAP = ROO_CYCLE / 3.0
ROO_SPACING = 4.0                # m between kangaroos
DIVE_T = 0.5                     # s from the dive's start to being in the pouch
DIVE_UP = 0.6
HAHA_COST = fall(L1) + KV_DELAY + 2.0     # into the ha-ha: KillVolume, back at the east tier's checkpoint
ROO_MISS_COST = HAHA_COST        # a late dive sails over the edge where the kangaroo was (the proposal: into the ha-ha)
ROO_SKIP = 0.4                   # an ordinary player lets a pouch go if it shuts sooner than this and dives at the next


def roo_phase(i, t):
    return (t - i * ROO_GAP) % ROO_CYCLE


def pouch_open(i, t):
    # can a dive started now still get in? (the pouch shuts when the hop starts)
    return roo_phase(i, t) < ROO_CROUCH + ROO_THUMP - DIVE_T


def roo_walk(rng):
    # arrives in front of the middle kangaroo at a random time; dives at the first pouch it can reach in time
    t0 = rng.uniform(0.0, 60.0)
    t, misses = t0, 0
    while True:
        best = None
        for i in range(3):
            walk = abs(i - 1) * ROO_SPACING / RUN
            u = t + walk
            ph = roo_phase(i, u)
            usable = ROO_CROUCH + ROO_THUMP - DIVE_T
            if ph < usable - ROO_SKIP:
                start, left = u, usable - ph
            else:
                start, left = u + ROO_CYCLE - ph, usable
            if best is None or start < best[0]:
                best = (start, i, left)
        start, i, left = best
        if rng.random() < miss(left):
            misses += 1
            t = start + DIVE_T + ROO_MISS_COST
            continue
        board = start + DIVE_T
        land = board + (ROO_CROUCH + ROO_THUMP - roo_phase(i, board)) + ROO_HOP + ROO_TIP + DOWN   # tipped out head first: tumbles, gets up
        return board - t0 - DIVE_T - misses * (DIVE_T + ROO_MISS_COST), land - board, misses


# ---------------------------------------------------------------- ④ giraffes (아)
# Two giraffes in the pen lower their necks level onto the far tier's troughs to eat (GIR_DOWN s), the hay runs out,
# the ears flick (1 s), they raise their necks (GIR_RISE), chew (GIR_UP) and lower again (GIR_LOWER). Half a cycle
# apart. A rising neck slides whoever is on it back to the shoulders; falling off it is falling into the pen (8.8 m).
GIR_DOWN, GIR_RISE, GIR_UP, GIR_LOWER = 4.2, 1.0, 4.8, 1.0
GIR_CYCLE = GIR_DOWN + GIR_RISE + GIR_UP + GIR_LOWER
GIR_OFF = (0.0, GIR_CYCLE / 2.0)
NECK_T = NECK[1] / RUN
NECK_SLIDE = 4.0                 # s lost: slid back to the shoulders and on again
PEN_COST = fall(L2) + 1.0 + 6.0  # off the side: the 8 m rule, the north-east tier's checkpoint, back to the necks


def neck_down(i, t):
    return (t - GIR_OFF[i]) % GIR_CYCLE < GIR_DOWN


def neck_left(i, t):
    u = (t - GIR_OFF[i]) % GIR_CYCLE
    return GIR_DOWN - u if u < GIR_DOWN else -(GIR_CYCLE - u)


def gir_walk(rng):
    t0 = rng.uniform(0.0, 60.0)
    t, slides = t0, 0
    while True:
        opts = []
        for i in range(2):
            walk = abs(NECK_R[i] - 42.0) / RUN
            u = t + walk
            left = neck_left(i, u)
            if left >= NECK_T:
                opts.append((u, i, left))
            else:
                start = u + (GIR_CYCLE - ((u - GIR_OFF[i]) % GIR_CYCLE)) % GIR_CYCLE + 0.2
                opts.append((start, i, GIR_DOWN - 0.2))
        start, i, left = min(opts)
        if rng.random() < miss(left - NECK_T):
            slides += 1
            t = start + NECK_SLIDE
            continue
        return start - t0 - slides * NECK_SLIDE, slides


# ---------------------------------------------------------------- ⑤ crabs and hippos (차)
# Four crabs (2.5 m with their claws, 1.2 m tall) stand in one file across the beach, 2 m apart, and walk sideways
# along their file at CRAB_V: CRAB_SWING m one way, a short stop, back. The pawn runs through a gap.
CRABS, CRAB_W, CRAB_GAP, CRAB_V, CRAB_SWING, CRAB_STOP = 4, 2.5, 2.0, 1.0, 4.5, 0.5
CRAB_CYCLE = 2 * (CRAB_SWING / CRAB_V + CRAB_STOP)
CRAB_DEPTH = 1.2
CRAB_THROUGH = (CRAB_DEPTH + PAWN_W) / RUN
CRAB_WINDOW = (CRAB_GAP - PAWN_W) / CRAB_V        # how long a gap holds a pawn standing still across the file
CRAB_COST = None                 # pinched and thrown into the hippo pool (the proposal): set below to POOL_COST
# Five hippos in a line across the pool, backs HIPPO_L x 2.2 m, 1 m above the water, gaps under 1 m. Each comes up
# for HIPPO_UP s and sinks for HIPPO_DOWN; the one behind it comes up HIPPO_STEP s earlier - a wave going forward.
# Bubbles 1 s before one comes up, a snort 1 s before it sinks.
HIPPOS, HIPPO_L, HIPPO_UP, HIPPO_DOWN, HIPPO_STEP = 5, 3.2, 3.0, 2.5, 1.6
HIPPO_CYCLE = HIPPO_UP + HIPPO_DOWN
POOL_LEN = 42.0 * math.radians(POOL_B[1] - POOL_B[0])
HIPPO_GAPS = (POOL_LEN - HIPPOS * HIPPO_L) / (HIPPOS + 1)
HIPPO_HOP = (HIPPO_L + HIPPO_GAPS) / RUN          # s from one back to the next
POOL_COST = 1.0 + WATER_DELAY + 2.0               # in the water: WaterZone, the beach's checkpoint, back to the edge
CRAB_COST = POOL_COST
HIPPO_SPARE = 0.8                # s a back must stay up after the landing before an ordinary player hops onto it
HIPPO_SLIP = 0.8                 # guess: share of the timing misses that end in the water (the rest just wait)


def hippo_up(k, t):
    return (t - k * HIPPO_STEP) % HIPPO_CYCLE < HIPPO_UP


def hippo_left(k, t):
    u = (t - k * HIPPO_STEP) % HIPPO_CYCLE
    return HIPPO_UP - u if u < HIPPO_UP else -(HIPPO_CYCLE - u)


def beach_walk(rng):
    # the crab file: wait for a gap to line up, run through; a late one is pinched and thrown back
    t0 = rng.uniform(0.0, 60.0)
    t, pinched = t0, 0
    while True:
        line_up = rng.uniform(0.0, (CRAB_GAP + CRAB_W) / CRAB_V)
        t += line_up * 0.5
        if rng.random() < miss(CRAB_WINDOW - CRAB_THROUGH):
            pinched += 1
            t += CRAB_COST
            continue
        return t - t0, pinched


def hippo_walk(rng, sf):
    # from the beach's edge, back to back: before each hop the pawn waits (on the edge, or on the back it stands on
    # while that one is up) until the next back will be up when it lands, with HIPPO_SPARE s to spare. A hop judged
    # wrong (the bubbles or the snort missed), or a back that sinks under a waiting pawn, is a fall into the pool, and
    # the crossing starts again from the beach
    t0 = rng.uniform(0.0, 60.0)
    t, falls, waited = t0, 0, 0.0
    hop = HIPPO_HOP / sf
    edge = HIPPO_GAPS / (RUN * sf)
    while True:
        k, fell = -1, False
        while k < HIPPOS - 1 and not fell:
            nxt = k + 1
            ht = edge if k < 0 else hop
            while hippo_left(nxt, t + ht) < HIPPO_SPARE:
                t += 0.1
                waited += 0.1
                if k >= 0 and hippo_left(k, t) <= 0.0:
                    fell = True
                    break
            if fell:
                break
            slack = min(hippo_left(nxt, t + ht) - HIPPO_SPARE, hippo_left(k, t) if k >= 0 else 9.0)
            if rng.random() < HIPPO_SLIP * miss(slack):
                fell = True
                break
            t += ht
            k = nxt
        if not fell:
            while hippo_left(k, t) < edge:      # the last back must hold until the step onto the plate
                fell = True
                break
        if fell:
            falls += 1
            t += POOL_COST
            continue
        t += edge
        return t - t0, waited, falls


# ---------------------------------------------------------------- ⑥ the orangutans: "which hand?" (ㄱ, catch-up)
# Four orangutans, one on each step of the table (the plate and rows 1 .. 3), each holding two cupped palms out on its
# step. A palm shuts on whoever is wholly in it (a second pawn that jumps in within HAND_JOIN s goes too), lifts them
# and after HAND_PASS s sets them down: the right hand one row up (the fourth one onto the observatory), the wrong
# hand one row down (the first one at the plate's pool end). Seeded per round, the same on every PC. Once an orangutan
# has set someone down, it holds out only its right hand for the rest of the round and scratches its head with the
# other. Nobody for STALL s: it scoops the nearest pawn on its step into a hand. Relief: both palms open with bananas.
ORANGS, HAND_JOIN, HAND_PASS, HAND_REOPEN, HAND_CAP, STALL = 4, 0.5, 3.6, 0.4, 2, 6.0
ROW_DEPTH = 42.0 * math.radians(ROW_B[0] - ROW_B[1])
STEP_WALK = 0.6
# a wrong hand: the first orangutan sets you at the plate's pool end (walk back about 1 s); the others set you a row
# down, where that row's known hand lifts you back (a second ride) - then the other hand
WRONG_EACH = (HAND_JOIN + HAND_PASS + 1.0,) + (2 * (HAND_JOIN + HAND_PASS + STEP_WALK),) * (ORANGS - 1)
WRONG_COST = sum(WRONG_EACH) / ORANGS
LEAD = 10.0
STAIR_UP = ORANGS * (HAND_JOIN + HAND_PASS + STEP_WALK)
PLATE_WALK = 42.0 * math.radians(POOL_B[0] - (-10.0))


def binom(n, k):
    return math.comb(n, k) / 2.0 ** n


def follow_pairs(n, c, lead=LEAD):
    gap = sum(binom(n, k) * max(0.0, lead - k * c) for k in range(n + 1))
    caught = sum(binom(n, k) for k in range(n + 1) if k * c >= lead)
    return gap, caught, binom(n, 0), n / 2.0


A_GAP, A_CAUGHT, A_CLEAN, A_MEAN = follow_pairs(ORANGS, WRONG_COST)
A_ALONE = A_MEAN * WRONG_COST


def hand_answer(seed):
    # the right hand of each orangutan for a round's seed (0 = the hand nearer the cage's centre)
    rng = random.Random(seed * 7919 + 1121)
    return tuple(rng.randrange(2) for _ in range(ORANGS))


# ---------------------------------------------------------------- walks (fixed seed)
WALKS = 400


def run_walks():
    # each beat walks on its own seeded stream, so swapping one beat's device (① went hedgehogs -> tigers on 12-20)
    # leaves the other beats' numbers as they were
    def stream(k):
        return random.Random(1121 * 10 + k)
    out = {}
    rng = stream(1)
    lane = [lane_walk(rng, rng.uniform(0.95, 1.05)) for _ in range(WALKS)]
    out["lane"] = (mean([w[0] for w in lane]), mean([w[1] for w in lane]), mean([w[2] for w in lane]), pct([w[0] for w in lane], 0.9))
    rng = stream(2)
    board = [board_walk(rng, rng.uniform(0.95, 1.05)) for _ in range(WALKS)]
    out["board"] = (mean([w[0] for w in board]), mean([w[1] for w in board]), mean([w[2] for w in board]), pct([w[0] for w in board], 0.9))
    rng = stream(3)
    roo = [roo_walk(rng) for _ in range(WALKS)]
    out["roo"] = (mean([w[0] for w in roo]), mean([w[1] for w in roo]), mean([w[2] for w in roo]))
    rng = stream(4)
    gir = [gir_walk(rng) for _ in range(WALKS)]
    out["gir"] = (mean([w[0] for w in gir]), mean([w[1] for w in gir]))
    rng = stream(5)
    beach = [beach_walk(rng) for _ in range(WALKS)]
    out["beach"] = (mean([w[0] for w in beach]), mean([w[1] for w in beach]))
    rng = stream(6)
    hip = [hippo_walk(rng, rng.uniform(0.95, 1.05)) for _ in range(WALKS)]
    out["hippo"] = (mean([w[0] for w in hip]), mean([w[1] for w in hip]), mean([w[2] for w in hip]), pct([w[0] for w in hip], 0.9))
    return out


W = run_walks()

# ---------------------------------------------------------------- the time budget (the grand stair hall's way of counting)
# (name, way metres, move = run + fixed (climbs, rides), device wait, fail loss, read)
TO_LANE = leg("entry", "lane0")
LANE_TO_GATE = leg("lane1", "gate")
BOARD_TO_NET = leg("board1", "netfoot")
TIER_RUN = leg("tier", "roo")
NE_TO_PEN = leg("ne", "pen0")
BEACH_RUN = 42.0 * math.radians(PEN_B[0] - BEACH_B[0])
OBS_TO_EXIT = leg("obs", "exit")
LANE_FAIL = W["lane"][2]
LANE_WAIT = W["lane"][0] - LANE_LEN / RUN - LANE_FAIL
BOARD_FAIL = W["board"][2]
BOARD_WAIT = W["board"][0] - BOARD_LEN / RUN - BOARD_FAIL
ROO_RIDE = W["roo"][1]
HIP_FAIL = W["hippo"][2] * POOL_COST
HIP_WAIT = W["hippo"][0] - POOL_LEN / RUN - HIP_FAIL
BEACH_FAIL = W["beach"][1] * CRAB_COST
BEACH_WAIT = W["beach"][0] - BEACH_FAIL
ROWS = (
    ("입구 → 호랑이 길", TO_LANE, TO_LANE / RUN, 0.0, 0.0, 0.0),
    ("① 호랑이 길 → 서쪽 문", LANE_LEN + LANE_TO_GATE, (LANE_LEN + LANE_TO_GATE) / RUN, LANE_WAIT, LANE_FAIL, READ),
    ("② 체스판 → 벽 코끼리 그물 → 동쪽 단", BOARD_LEN + BOARD_TO_NET + BACK_WALK, (BOARD_LEN + BOARD_TO_NET) / RUN + NET_S,
     BOARD_WAIT, BOARD_FAIL, 2 * READ),
    ("동쪽 단 (숨 고르기)", TIER_RUN, TIER_RUN / RUN, 0.0, 0.0, 0.0),
    ("③ 캥거루 주머니", flat(WAY[IX["roo"]], WAY[IX["ne"]]), DIVE_T + ROO_RIDE, W["roo"][0], W["roo"][2] * ROO_MISS_COST, READ),
    ("④ 기린 목", NE_TO_PEN + NECK[1], (NE_TO_PEN + NECK[1]) / RUN, W["gir"][0], W["gir"][1] * NECK_SLIDE, READ),
    ("⑤ 게 모래톱 · 하마 등", BEACH_RUN + POOL_LEN, (BEACH_RUN + POOL_LEN) / RUN, BEACH_WAIT + HIP_WAIT, BEACH_FAIL + HIP_FAIL, 2 * READ),
    ("⑥ 오랑우탄 계단 (가운데 사람)", PLATE_WALK + 3 * ROW_DEPTH, PLATE_WALK / RUN + STAIR_UP, ORANGS * 0.6, 0.0, READ),
    ("전망대 → 출구", OBS_TO_EXIT, OBS_TO_EXIT / RUN, 0.0, 0.0, 0.0),
)


def row_total(r):
    return r[2] + r[3] + r[4] + r[5]


def budget_total():
    return sum(row_total(r) for r in ROWS)


# ---------------------------------------------------------------- flow model (the fun check)
# Course 1 starts the round: the twelve set off nearly together (ENTRY_SPREAD s). Each has a run factor (x0.9 - 1.1)
# and a device factor (x0.6 - 1.4); every row before the stair takes move x run factor + (wait + fail + read) x device
# factor x 0.7 - 1.3. On the stair each orangutan's hands work as above; hidden=False is the same stair with every
# right hand known from the start, to see what the hidden answer itself does. Queues at the pouches and the necks are
# not in it - the 1.12 crowd factor stands for them.
ENTRY_SPREAD, ROUNDS = 3.0, 400


def flow_sim(n, hidden=True, rounds=ROUNDS, seed=1121):
    rng = random.Random(seed + n + (0 if hidden else 7))
    before = ROWS[:7]
    after = ROWS[8]
    out = {"time": [], "span_in": [], "span_out": [], "kept": 0, "wait": [], "wrong": [], "lead_in": [], "lead_out": []}
    for _ in range(rounds):
        entry = sorted([0.0] + [rng.uniform(0, ENTRY_SPREAD) for _ in range(n - 1)])
        heap, speed = [], {}
        for i in range(n):
            s, d = rng.uniform(0.9, 1.1), rng.uniform(0.6, 1.4)
            t = entry[i]
            for r in before:
                t += r[2] * s + (r[3] + r[4] + r[5]) * d * rng.uniform(0.7, 1.3)
            speed[i] = s
            heapq.heappush(heap, (t + PLATE_WALK / RUN * s, i, 0))
        arrive = sorted(t for t, i, k in heap)
        first = min(heap)[1]
        right = [rng.randrange(2) for _ in range(ORANGS)]
        known = [math.inf] * ORANGS
        close_at = [[-math.inf, -math.inf] for _ in range(ORANGS)]
        count = [[0, 0] for _ in range(ORANGS)]
        free_at = [[0.0, 0.0] for _ in range(ORANGS)]
        wrongs = [0] * n
        done = {}
        while heap:
            t, i, k = heapq.heappop(heap)
            if k == ORANGS:
                done[i] = t + after[2] * speed[i]
                continue
            h = right[k] if (not hidden or known[k] <= t) else rng.randrange(2)
            if t <= close_at[k][h] and count[k][h] < HAND_CAP:
                count[k][h] += 1
                shut = close_at[k][h]
            else:
                start = max(t, free_at[k][h])
                shut = start + HAND_JOIN
                close_at[k][h], count[k][h] = shut, 1
                free_at[k][h] = shut + HAND_PASS + HAND_REOPEN
            out["wait"].append(max(0.0, shut - HAND_JOIN - t))
            fin = shut + HAND_PASS
            known[k] = min(known[k], fin)
            if h == right[k]:
                heapq.heappush(heap, (fin + STEP_WALK, i, k + 1))
            else:
                wrongs[i] += 1
                heapq.heappush(heap, (fin + (1.0 if k == 0 else STEP_WALK), i, max(0, k - 1)))
        order = sorted(range(n), key=lambda j: done[j])
        times = sorted(done[j] - entry[j] for j in range(n))
        out["time"].append(times[n // 2])
        out["span_in"].append(arrive[-1] - arrive[0])
        out["span_out"].append(done[order[-1]] - done[order[0]])
        out["kept"] += order[0] == first
        out["wrong"].append(wrongs[first])
        out["lead_in"].append(arrive[1] - arrive[0])
        out["lead_out"].append(done[order[1]] - done[order[0]])
    med = lambda v: sorted(v)[len(v) // 2]
    return {"time": med(out["time"]), "span_in": med(out["span_in"]), "span_out": med(out["span_out"]),
            "kept": 100.0 * out["kept"] / rounds, "wait": mean(out["wait"]), "wait_max": max(out["wait"]),
            "lead_wrong": mean(out["wrong"]), "lead_in": med(out["lead_in"]), "lead_out": med(out["lead_out"])}


FLOW = {(n, h): flow_sim(n, h) for n in (12, 6) for h in (True, False)}
# the middle one of twelve meets some hands still hidden (those ahead have not shown them all yet): the flow model's
# middle time with the answer hidden minus with it known goes into the stair row's failure loss
STAIR_SHARE = max(0.0, FLOW[(12, True)]["time"] - FLOW[(12, False)]["time"])
ROWS = ROWS[:7] + ((ROWS[7][0], ROWS[7][1], ROWS[7][2], ROWS[7][3], STAIR_SHARE, ROWS[7][5]),) + ROWS[8:]

# ---------------------------------------------------------------- checkpoints, falls, stamina
CHECKPOINTS = (
    ("입구 (새장 남문)", WAY[IX["entry"]]),
    ("서쪽 문 (판 앞)", (GATE[0] - 1.5, 0.0, GATE[2])),
    ("동쪽 단 (그물 위)", WAY[IX["tier"]]),
    ("북동 단 (캥거루가 내리는 곳)", WAY[IX["ne"]]),
    ("모래톱 (기린 목 너머)", P(28.5, 42.0, L2)),
    ("오랑우탄 판 (연못 끝)", P(-6.0, 42.0, L2)),
    ("전망대", (OBS[0], L3, OBS[2] + 2.0)),
)
FALLS = (
    ("① 달려오는 호랑이에 받힘", "그 자리에 넘어짐", None, TIG_KNOCK),
    ("② 코끼리에 밟힘", "그 칸 옆으로 넘어짐", None, STOMP),
    ("② 그물에서 손을 놓침", "4.4 m 아래 모래(넘어짐)", None, fall(L1) + DOWN + 2.0),
    ("③ 주머니 앞에서 밀려 하하로", "하하 바닥 KillVolume", 2, HAHA_COST),
    ("③ 늦은 다이빙(캥거루가 이미 뜀)", "하하 바닥 KillVolume", 2, ROO_MISS_COST),
    ("③ 찬 주머니에 다이빙", "캥거루 발치로 튕김", None, DIVE_UP + 0.8),
    ("④ 목이 들림", "어깨 쪽으로 미끄러짐", None, NECK_SLIDE),
    ("④ 목 옆으로 떨어짐", "기린 우리 바닥(8.8 m 아래, 8 m 규칙)", 3, PEN_COST),
    ("⑤ 게에 집힘", "연못으로 던져짐 — WaterZone", 4, CRAB_COST),
    ("⑤ 가라앉는 하마 · 틈", "연못 WaterZone", 4, POOL_COST),
    ("⑥ 계단 안쪽으로 떨어짐", "폭포 웅덩이 WaterZone(7.7 m 아래까지)", 5, 1.3 + WATER_DELAY + 1.5),
)
PITCHES = (("② 벽 코끼리의 안장 그물", NET[1]),)


def cost(metres):
    return metres / CLIMB_UP / STAMINA


# ---------------------------------------------------------------- relief (the easy way, beat by beat)
RELIEF = (
    ("① 호랑이", "평지", "먹이 줄이 멈추고 호랑이들이 언덕 위에서 큰 고기를 먹는다. 덧붙이는 것 없음", "—"),
    ("② 판", "평지", "판 코끼리 여덟이 판 가장자리 칸에서 무릎 꿇고 멈춘다. 덧붙이는 것 없음", "—"),
    ("② 벽 코끼리", "벽 4.4 m", "벽 코끼리가 코를 바닥에 둥글게 내려 둔다(라). 코 안에 걸어 들어가면 단 높이로 들어 준다 — 한 번에 둘, 약 3초. 쉬운 판에서는 벽 코끼리 둘", "코 위 폭 1.4 m, 타고 내리는 곳은 바닥 · 단과 같은 높이"),
    ("③ 캥거루", "하하 7.3 m + 4.4 m", "캥거루 셋이 엎드려 주머니 입구를 바닥 높이로 낮춘다. 걸어 들어가면 태워 넘겨 준다", "입구가 바닥에 닿음"),
    ("④ 기린", "허공 8 m (우리 8.8 m 깊이)", "두 기린이 목을 나란히 숙인 채 둔다", "폭 2.8 m, 평평"),
    ("⑤ 게", "평지(모래톱)", "게들이 모래톱 구석으로 비킨다. 덧붙이는 것 없음", "—"),
    ("⑤ 하마", "물 약 19 m", "하마 다섯이 머리와 꼬리를 맞대 틈 없이 떠서 머문다", "등 폭 2.2 m, 틈 없음, 물 위 1 m"),
    ("⑥ 오랑우탄", "단 1.1 m씩 셋 + 1.1 m", "넷이 두 손을 다 펴고 바나나를 얹는다. 어느 손이든 한 단 위로", "손바닥이 바닥 높이"),
)


# ---------------------------------------------------------------- report
def report():
    L = []
    p = L.append
    total, level = way_length()
    t = budget_total()
    p("## numbers (menagerie_layout.py)\n")
    p("- 길 %.0f m(평면 %.0f m), 입구 (0, 0, 0) → 출구 (%.1f, %.1f, %.1f) 북쪽을 본다. 새장 반지름 %.0f m(창살 벽 %.0f m · 꼭대기 %.0f m)" % (
        total, level, EXIT[0], EXIT[1], EXIT[2], R, CAGE_WALL, CAGE_TOP))
    p("- 층: 앞마당 · 호랑이 길 · 체스판 %.1f · 동쪽 단 %.1f · 북동 단 · 북쪽 단(모래톱 · 연못 둑 · 오랑우탄 판) %.1f · 계단 %.1f / %.1f / %.1f · 전망대 %.1f m" % (
        L0, L1, L2, ROW_Y[1], ROW_Y[2], ROW_Y[3], L3))
    p("- 걸어 본 %d번(씨앗 1121에서 비트마다 따로, 보통 한 명의 빠르기 ×0.95 ~ 1.05):" % WALKS)
    p("  - ① 호랑이 길 %.1f m: 평균 %.1f초(열에 아홉은 %.1f초 안), 기다림 %.1f초, 받혀 넘어져 잃은 %.1f초" % (
        LANE_LEN, W["lane"][0], W["lane"][3], W["lane"][1], W["lane"][2]))
    p("  - ② 체스판 %.1f m(칸 %d): 평균 %.1f초(열에 아홉은 %.1f초 안), 비키고 돌아간 %.1f초, 밟혀 잃은 %.1f초" % (
        BOARD_LEN, len(BOARD_PATH), W["board"][0], W["board"][3], W["board"][1], W["board"][2]))
    p("  - ③ 캥거루: 주머니까지 기다림 %.1f초, 타고 있는 %.1f초, 놓친 다이빙 %.2f번" % (W["roo"][0], W["roo"][1], W["roo"][2]))
    p("  - ④ 기린: 목에 오르기까지 %.1f초, 미끄러짐 %.2f번" % (W["gir"][0], W["gir"][1]))
    p("  - ⑤ 게: 틈을 지나기까지 %.1f초, 집힘 %.2f번 · 하마 %.1f m: 평균 %.1f초(열에 아홉은 %.1f초 안), 첫 하마 기다림 %.1f초, 빠짐 %.2f번" % (
        W["beach"][0], W["beach"][1], POOL_LEN, W["hippo"][0], W["hippo"][3], W["hippo"][1], W["hippo"][2]))
    p("- 판 코끼리 %d의 위상(가로, 세로; 종 0의 칸 = 위상을 0 → 7 → 0으로 접은 값, 칸 (0, 0)은 남서쪽 어두운 칸): %s" % (ELEPHANTS, " · ".join(
        "%s → (%d, %d) %s" % (ph, elephant_sq(ph, 0)[0], elephant_sq(ph, 0)[1], "밝은 칸" if sq_colour(ph) else "어두운 칸") for ph in E_PHASE)))
    p("- 먹이 줄 %d(방위 %s°, 길 위 %s m), 줄마다 호랑이 하나가 %.1f초에 한 바퀴(두 번 가로지름: 길 가운데를 내려갈 때 %.1f초 · 올라갈 때 %.1f초에 막음), 줄의 시작 %s초. 호랑이 ×%.1f(몸 %.1f m · 폭 %.2f m · 어깨 %.1f m), 난간 곁에서 먹는 호랑이 옆으로 길 가운데까지 %.2f m 남음" % (
        len(LINE_B), " · ".join("%.1f" % b for b in LINE_B), " · ".join("%.1f" % x for x in LINE_S), TIG_CYCLE, TIG_DOWN_OCC, TIG_UP_OCC,
        " · ".join("%.1f" % o for o in TIG_OFF), TIG_SCALE, TIG_L, TIG_W, TIG_H, TIG_CLEAR))
    p("- 오랑우탄 손을 틀리면: 첫째는 판의 연못 끝에 %.1f초, 둘째 ~ 넷째는 한 단 아래(그 단의 아는 손에 다시 실려) %.1f초 — 고르게 %.1f초" % (
        WRONG_EACH[0], WRONG_EACH[1], WRONG_COST))
    p("")
    p("| 장치 | 누가 · 무엇이 | 주기 · 창 | 예고(바닥에 먼저) | 한 번 실패한 값 |")
    p("| --- | --- | --- | --- | --- |")
    p("| ① 먹이 줄을 쫓는 호랑이 — 줄 %d, 길 폭 %.0f m | 호랑이 %d(×%.1f: 몸 %.1f m, 어깨 %.1f m) | 줄마다 %.1f초에 한 바퀴: 엎드려 씰룩 %.1f초 → 고기를 쫓아 내려와 길을 가로지름(초당 %.0f m) → 난간 곁에 엎드려 먹음 %.1f초 → 다음 고기를 쫓아 길을 건너 언덕으로(초당 %.0f · %.0f m) → 언덕 위에서 먹음 %.1f초 | 언덕 위 도르래가 돌고 고기 덩이가 홈을 따라 먼저 미끄러짐 · 엉덩이 씰룩 | 받혀 넘어짐 약 %.1f초 |" % (
        len(LINE_B), BANK_FOOT - RAIL_R, len(LINE_B), TIG_SCALE, TIG_L, TIG_H, TIG_CYCLE, TIG_WIGGLE, TIG_V_DOWN, TIG_EAT_RAIL,
        TIG_V_UP, TIG_V_BANK, TIG_EAT_TOP, TIG_KNOCK))
    p("| ② 다 대각선으로만 걷는 코끼리 — 판 8 × 8(칸 %.0f m) | 판 코끼리 %d(등 4.4 m) — 흰 %d마리는 밝은 칸만, 회색 %d마리는 어두운 칸만 | 종 %.1f초마다 대각선 한 칸, 디딤 %.1f초, 판 끝에서 비숍처럼 꺾임(14번 종에 한 바퀴) | 종이 울리면 디딜 칸에 흙먼지(디딤 %.1f초 전) | 밟힘 약 %.0f초 · 비킴 %.1f초 |" % (
        SQ, ELEPHANTS, ELEPHANTS // 2, ELEPHANTS // 2, BELL, STEP_T, STEP_T, STOMP, DODGE))
    p("| ② 다 벽 코끼리의 안장 그물 | 동쪽 단의 건초 걸이에서 먹는 코끼리 | 움직이지 않는다 — 그물 %.1f × %.1f m(주황) | — | 손을 놓치면 모래로 약 %.0f초 |" % (
        NET[0], NET[1], fall(L1) + DOWN + 2.0))
    p("| ③ 바 주머니로 다이빙 — 하하 폭 7.3 m | 캥거루 3(서면 약 4 m) | 한 마리 %.1f초: 웅크려 주머니 %.1f → 꼬리 탕탕 %.1f → 뛰기 %.1f → 숙여 쏟기 %.1f → 돌아옴 %.1f, 셋이 %.1f초씩 엇갈림 | 꼬리로 땅을 침(먼지) · 찬 주머니는 튕겨 냄 | 늦은 다이빙 · 밀림 → 하하 약 %.1f초 · 찬 주머니에 튕김 약 %.1f초 |" % (
        ROO_CYCLE, ROO_CROUCH, ROO_THUMP, ROO_HOP, ROO_TIP, ROO_BACK, ROO_GAP, HAHA_COST, DIVE_UP + 0.8))
    p("| ④ 아 숙인 목 다리 — 우리 폭 %.0f m, 깊이 8.8 m | 기린 2(어깨 8.8 m) | 한 마리 %.0f초: 숙여 먹기 %.0f → 들기 %.0f → 씹기 %.0f → 숙이기 %.0f, 둘이 반 박자 엇갈림 · 목 %.1f × %.1f m를 건너는 데 %.1f초 | 여물통 건초가 바닥나고 귀를 턴다(1초 전) | 미끄러짐 약 %.0f초 · 우리로 떨어짐 약 %.0f초 |" % (
        NECK[1], GIR_CYCLE, GIR_DOWN, GIR_RISE, GIR_UP, GIR_LOWER, NECK[0], NECK[1], NECK_T, NECK_SLIDE, PEN_COST))
    p("| ⑤ 차 게 모래톱 | 게 %d(집게까지 %.1f m), 틈 %.0f m | 한 줄로 옆걸음 초당 %.1f m, %.1f m 갔다 돌아옴(%.0f초) — 틈이 폰을 %.1f초 품는다 | 모래에 남은 옆걸음 자국 | 집혀 연못으로 던져짐 약 %.0f초 |" % (
        CRABS, CRAB_W, CRAB_GAP, CRAB_V, CRAB_SWING, CRAB_CYCLE, CRAB_WINDOW, CRAB_COST))
    p("| ⑤ 차 하마 등 징검다리 — 연못 %.0f m | 하마 %d(등 %.1f × 2.2 m, 틈 %.1f m) | 한 마리 %.1f초: 뜸 %.1f → 잠김 %.1f, 뒤 하마가 %.1f초씩 늦게 — 물결이 초당 %.1f m로 앞으로 | 뜨기 1초 전 물방울 · 잠기기 1초 전 콧김 | 빠짐 약 %.0f초 |" % (
        POOL_LEN, HIPPOS, HIPPO_L, HIPPO_GAPS, HIPPO_CYCLE, HIPPO_UP, HIPPO_DOWN, HIPPO_STEP, (HIPPO_L + HIPPO_GAPS) / HIPPO_STEP, POOL_COST))
    p("| ⑥ ㄱ 어느 손? — 승격 계단 | 오랑우탄 %d, 손 %d | 손에 들면 %.1f초 안에 쥐고 %.1f초 뒤 내려놓음, %.1f초 뒤 다시 엶(한 손에 %d) | 없음 — 두 손은 똑같다. 흔적: 아는 손만 내밀고 다른 손으로 머리를 긁음 | 한 단 아래 약 %.0f초 |" % (
        ORANGS, 2 * ORANGS, HAND_JOIN, HAND_PASS, HAND_REOPEN, HAND_CAP, WRONG_COST))
    p("")
    p("| 오르는 곳 | 높이 (m) | 폰 | 룩 |")
    p("| --- | --- | --- | --- |")
    for name, metres in PITCHES:
        p("| %s | %.1f | %.0f %% | %.0f %% |" % (name, metres, cost(metres) * 100, cost(metres) / ROOK * 100))
    p("")
    p("| 비트 | 경로 (m) | 기본 이동 | 장치 대기 | 실패 손실 | 경계 읽기 | 합계 |")
    p("| --- | --- | --- | --- | --- | --- | --- |")
    for r in ROWS:
        p("| %s | %.0f | %.1f | %.1f | %.1f | %.1f | %.1f |" % (r[0], r[1], r[2], r[3], r[4], r[5], row_total(r)))
    p("| **합** | **%.0f** | %.1f | %.1f | %.1f | %.1f | **%.1f** |" % (
        sum(r[1] for r in ROWS), sum(r[2] for r in ROWS), sum(r[3] for r in ROWS), sum(r[4] for r in ROWS), sum(r[5] for r in ROWS), t))
    p("")
    p("- 보통 한 명 %.1f초(%s), 열두 명 ×%.2f → %.0f초(%s). 장치 제안의 손계산 %.0f초, 대계단 설계 예산 %.0f초, 대연회장 %.0f초." % (
        t, clock(t), CROWD, t * CROWD, clock(t * CROWD), PROPOSAL, STAIR_HALL, BANQUET))
    acc, spans = 0.0, []
    for r in ROWS:
        spans.append("%s %s – %s" % (r[0].split(" ")[0], clock(acc)[:-1].replace("분 ", ":"), clock(acc + row_total(r))[:-1].replace("분 ", ":")))
        acc += row_total(r)
    p("- 시간 창(보통 한 명): " + " · ".join(spans))
    p("- 선두 혼자 ⑥에서 잃는 기대 시간 %.1f번 × %.1f초 = %.1f초(구간의 %.0f %%), 한 번도 안 틀릴 확률 %.1f %%." % (
        A_MEAN, WRONG_COST, A_ALONE, 100 * A_ALONE / t, 100 * A_CLEAN))
    p("- 10초 앞선 선두: 나갈 때 기대 격차 %.2f초, 따라잡히는 판 %.0f %%." % (A_GAP, 100 * A_CAUGHT))
    p("")
    p("| 조건 | 가운데 사람 | 계단 들 때 → 나갈 때 1등과 2등 | 무리의 폭 들 때 → 나갈 때 | 계단 1등이 그대로 1등 | 계단 1등의 틀린 손 | 손 앞 기다림(가장 길 때) |")
    p("| --- | --- | --- | --- | --- | --- | --- |")
    for n in (12, 6):
        for h in (True, False):
            f = FLOW[(n, h)]
            p("| %d명 %s | %.1f초 | %.1f → %.1f초 | %.1f → %.1f초 | %.0f %% | %s | %.1f초(%.0f초) |" % (
                n, "정답 감춤" if h else "감추지 않음", f["time"], f["lead_in"], f["lead_out"], f["span_in"], f["span_out"], f["kept"],
                "%.1f번" % f["lead_wrong"] if h else "—", f["wait"], f["wait_max"]))
    p("")
    p("| 체크포인트 | 자리 (x, y, z) |")
    p("| --- | --- |")
    for n, (name, q) in enumerate(CHECKPOINTS):
        p("| %d %s | (%.1f, %.1f, %.1f) |" % (n, name, q[0], q[1], q[2]))
    p("")
    p("| 실패 | 어디로 | 돌아오는 곳 | 잃는 값 |")
    p("| --- | --- | --- | --- |")
    for where, how, cp, value in FALLS:
        p("| %s | %s | %s | 약 %.1f초 |" % (where, how, "체크포인트 %d %s" % (cp, CHECKPOINTS[cp][0]) if cp is not None else "그 자리", value))
    p("")
    p("| 비트 | 장애물을 빼면 남는 것 | 쉬운 판 | 폭 · 높이 |")
    p("| --- | --- | --- | --- |")
    for r in RELIEF:
        p("| %s | %s | %s | %s |" % r)
    p("")
    p("seed 1 answer (right hand per orangutan, 0 = the hand nearer the cage's centre): %s   seed 2: %s" % (hand_answer(1), hand_answer(2)))
    for line in L:
        print(line)
    with open(NUMBERS, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(L) + "\n")


# ---------------------------------------------------------------- the drawing
INK, PAPER, NOTE = "#2b2622", "#fbf6ea", "#6a5f52"
COL = {"stone": "#ddd5c4", "grass": "#c9dcb1", "cream": "#f2e8cf", "wood": "#c8a878", "water": "#a9cfe0",
       "dark": "#5a5048", "gold": "#e0b84a", "iron": "#8f9a96", "none": "none", "sand": "#ecdcae"}
RED, GREEN, ORANGE, VIOLET, BLUE = "#c8472f", "#3f8a4e", "#e07a2e", "#8e6bbf", "#3f6fb5"
BEATS = (("①", "호랑이", "lane0", "#d9772a"), ("②", "코끼리", "gate", "#7d7a74"), ("③", "캥거루", "roo", "#c48a55"),
         ("④", "기린", "pen0", "#d9a040"), ("⑤", "게와 하마", "pool0", "#7a6a8c"), ("⑥", "오랑우탄 — 따라붙는 구간", "plate", RED))
SNAP = 1.0


def esc(s):
    return str(s).replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def draw(path):
    out = []
    W_, H_ = 1600, 1420

    def text(x, y, s, size=11, fill=INK, bold=False, anchor="start"):
        out.append('<text x="%.1f" y="%.1f" font-size="%d" fill="%s" font-weight="%s" text-anchor="%s">%s</text>' % (
            x, y, size, fill, "bold" if bold else "normal", anchor, esc(s)))

    def line(x1, y1, x2, y2, stroke=INK, sw=1.0, dash=None, arrow=False):
        out.append('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="%.1f"%s%s/>' % (
            x1, y1, x2, y2, stroke, sw, ' stroke-dasharray="%s"' % dash if dash else "", ' marker-end="url(#ar)"' if arrow else ""))

    def box(x, y, w, h, fill, stroke=INK, sw=0.8, op=1.0, dash=None, rx=0):
        out.append('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" rx="%.1f" fill="%s" stroke="%s" stroke-width="%.1f" opacity="%.2f"%s/>' % (
            x, y, w, h, rx, fill, stroke, sw, op, ' stroke-dasharray="%s"' % dash if dash else ""))

    def circle(x, y, r, fill, stroke=INK, sw=1.0, op=1.0):
        out.append('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="%s" stroke="%s" stroke-width="%.1f" opacity="%.2f"/>' % (x, y, r, fill, stroke, sw, op))

    def poly(pts, fill, stroke=INK, sw=0.6, op=1.0):
        out.append('<polygon points="%s" fill="%s" stroke="%s" stroke-width="%.1f" opacity="%.2f"/>' % (
            " ".join("%.1f,%.1f" % q for q in pts), fill, stroke, sw, op))

    def pathd(d, stroke, sw=1.2, fill="none", dash=None, op=1.0):
        out.append('<path d="%s" fill="%s" stroke="%s" stroke-width="%.1f" opacity="%.2f"%s/>' % (
            d, fill, stroke, sw, op, ' stroke-dasharray="%s"' % dash if dash else ""))

    text(30, 40, "1-7 왕실 동물원 레벨 디자인 초안 v0.1 — 구조 A(구덩이를 건너) · 권하는 짝", 24, INK, True)
    text(30, 64, "설계를 그린 것이지 게임 화면이 아니다 · 숫자는 menagerie_layout.py 한 곳 · 손계산과 고정 씨앗의 걷기 · 사람이 달려 본 적 없음 · "
                 "주황 = 잡는 면, 파랑 회색 = 못 잡는 면, 보라 = 실려 가는 것, 초록 마름모 = 체크포인트", 12, NOTE)

    # ---- plan
    S = 6.4
    ox, oy = 40.0, 90.0
    X = lambda x: ox + (x + R) * S
    Z = lambda z: oy + (CZ + R - z) * S
    circle(X(0), Z(CZ), R * S, "#eef1ef", "#4f5c58", 1.6)
    data = json.load(open(OPTIONS, encoding="utf-8"))
    opt = [o for o in data["options"] if o.get("recommended")][0]
    labels = []
    for th in opt["things"]:
        if th.get("label", "").startswith("코끼리 우리 난간"):
            continue                      # drawn below: its gate moved from 258 to RAIL_GATE_B
        if th.get("label") and th.get("label_at"):
            lab = th["label"].replace("고슴도치", "호랑이")    # the structure step's hill; beat ① is tigers since 12-20
            labels.append((lab, th["label_at"], th.get("size", 9), th.get("ink", "#4a4036")))
        fill = COL.get(th.get("fill", "stone"), COL["stone"])
        op = th.get("opacity", 1.0)
        if "poly" in th:
            pts = [(X(q[0]), Z(q[1])) for q in th["poly"]]
            if th.get("fill") == "none":
                pathd("M" + " L".join("%.1f,%.1f" % q for q in pts), "#7d8a86", 1.4)
            else:
                poly(pts, fill, "#4a3a2a", 0.5, op)
        elif "rect" in th:
            a, b, c, e = th["rect"]
            box(X(a), Z(e), (b - a) * S, (e - c) * S, fill, "#4a3a2a", 0.3, op)
        elif "circle" in th and th["circle"][2] > 0.5:
            cx_, cz_, rr = th["circle"]
            circle(X(cx_), Z(cz_), rr * S, fill, "#4a3a2a", 0.6, op)
    # the pit rail: see-through bars at railing height, its one gate at RAIL_GATE_B where the tigers' lane ends
    rail_a = [P(b, 36) for b in range(45, 161, 5)] + [P(b, RAIL_R) for b in range(160, int(RAIL_GATE_B) - 1, 4)] + [P(RAIL_GATE_B - 1.5, RAIL_R)]
    rail_b = [P(RAIL_GATE_B + 2.5, 36)] + [P(b, 36) for b in range(int(RAIL_GATE_B) + 5, 406, 5)]
    for pts in (rail_a, rail_b):
        pathd("M" + " L".join("%.1f,%.1f" % (X(q[0]), Z(q[2])) for q in pts), "#7d8a86", 1.6)
    gq = P(RAIL_GATE_B, 33.0)
    text(X(gq[0]) - 10, Z(gq[2]) + 4, "문", 10, "#4f5c58", True, "end")
    # stair rows on the table
    for k in range(3):
        b0, b1 = ROW_B[k], ROW_B[k + 1]
        pts = []
        for j in range(7):
            q = P(b0 + (b1 - b0) * j / 6.0, 36.5)
            pts.append((X(q[0]), Z(q[2])))
        for j in range(7):
            q = P(b1 + (b0 - b1) * j / 6.0, 49.5)
            pts.append((X(q[0]), Z(q[2])))
        poly(pts, ("#e9d9b6", "#d8bf90", "#c8a878")[k], INK, 0.6)
    # the meat lines (ropes in grooves, winch posts on the hill top) and the tigers at the snap
    for k, b in enumerate(LINE_B):
        a0, a1 = P(b, HILL_R + 1.0), P(b, RAIL_R + 0.3)
        line(X(a0[0]), Z(a0[2]), X(a1[0]), Z(a1[2]), "#8a6a3a", 1.1, "3 2")
        circle(X(a0[0]), Z(a0[2]), 2.2, "#c8a878", INK, 0.7)
        rr, st, mr = tiger_state(k, SNAP + 2.0)
        q, q2 = P(b, rr), P(b, rr + 1.0)
        ang = math.degrees(math.atan2(Z(q[2]) - Z(q2[2]), X(q[0]) - X(q2[0])))
        if st.startswith("먹음(난간)"):
            ang += 90.0
        elif st == "올라감" or st.startswith("먹음(언덕)"):
            ang += 180.0
        out.append('<g transform="rotate(%.1f %.1f %.1f)">' % (ang, X(q[0]), Z(q[2])))
        out.append('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="#e48a2e" stroke="%s" stroke-width="0.8"/>' % (
            X(q[0]), Z(q[2]), TIG_L / 2 * S, TIG_W / 2 * S, INK))
        for j in range(4):
            sx = X(q[0]) - TIG_L / 2 * S * 0.55 + j * TIG_L / 2 * S * 0.38
            line(sx, Z(q[2]) - TIG_W / 2 * S * 0.9, sx + 1.2, Z(q[2]) + TIG_W / 2 * S * 0.9, "#2b1d12", 1.1)
        circle(X(q[0]) + (TIG_L / 2 + 0.35) * S, Z(q[2]), 0.45 * S, "#e48a2e", INK, 0.7)
        out.append('</g>')
        if mr is not None:
            m = P(b, mr)
            circle(X(m[0]), Z(m[2]), 1.8, "#b5473a", INK, 0.5)
    # elephants at the snap
    n = 3
    for ph in E_PHASE:
        c, r = elephant_sq(ph, n)
        nc, nr = elephant_sq(ph, n + 1)
        x0, z0 = BOARD[0] + c * SQ, BOARD[2] + r * SQ
        box(X(BOARD[0] + nc * SQ) + 2, Z(BOARD[2] + (nr + 1) * SQ) + 2, SQ * S - 4, SQ * S - 4, "#d9c39a", "#a8946a", 0.8, 0.9, "3 2")
        box(X(x0) + 3, Z(z0 + SQ) + 5, SQ * S - 6, SQ * S - 10, "#f6f3ec" if sq_colour(ph) else "#8d8a84", INK, 1.0, 1.0, None, 5)
        line(X(x0 + SQ / 2), Z(z0 + SQ / 2), X(BOARD[0] + nc * SQ + SQ / 2), Z(BOARD[2] + nr * SQ + SQ / 2), INK, 1.0, "3 2", True)
    we = WALL_ELEPHANT
    box(X(we[0]) - 2.0 * S, Z(we[2]) - 3.0 * S, 4.0 * S, 6.0 * S, "#9c9a94", INK, 1.0, 1.0, None, 6)
    box(X(we[0]) - 2.6 * S, Z(we[2]) - 1.2 * S, 0.8 * S, 2.4 * S, ORANGE, INK, 0.6)
    # kangaroos, giraffe necks, crabs, hippos, orangutans
    for q in ROO_AT:
        circle(X(q[0]), Z(q[2]), 1.0 * S, "#c48a55", INK, 0.9)
    for i, rr in enumerate(NECK_R):
        a, b = P(PEN_B[1] + 1.0, rr), P(PEN_B[0] - 0.3, rr)
        line(X(a[0]), Z(a[2]), X(b[0]), Z(b[2]), "#d9a040", NECK[0] * S, None)
        circle(X(a[0]), Z(a[2]), 1.4 * S, "#e8b860", INK, 0.8)
    for j in range(CRABS):
        q = P(26.0, 38.0 + j * (CRAB_W + CRAB_GAP) + CRAB_W / 2)
        circle(X(q[0]), Z(q[2]), CRAB_W / 2 * S, "#d0583a", INK, 0.8)
    for k in range(HIPPOS):
        sk = HIPPO_GAPS + HIPPO_L / 2 + k * (HIPPO_L + HIPPO_GAPS)
        b = POOL_B[1] - math.degrees(sk / 42.0)
        q = P(b, 42.0)
        up = hippo_up(k, SNAP)
        circle(X(q[0]), Z(q[2]), 1.4 * S, "#8c7a8c" if up else "#ffffff", "#5f97b5" if not up else INK, 0.9)
    for k in range(ORANGS):
        b = (PLATE_B[0] + PLATE_B[1]) / 2 if k == 0 else (ROW_B[k - 1] + ROW_B[k]) / 2
        q = P(b, 48.0)
        circle(X(q[0]), Z(q[2]), 1.6 * S, "#b5562a", INK, 0.9)
        for rr in (40.0, 44.0):
            h = P(b, rr)
            circle(X(h[0]), Z(h[2]), 0.7 * S, "#e2b48a", INK, 0.6)
    for lab, at, size, ink in labels:
        text(X(at[0]), Z(at[1]), lab, max(9, size), ink, False, "middle")
    # the way, beats, checkpoints
    pathd("M" + " L".join("%.1f,%.1f" % (X(q[0]), Z(q[2])) for q in WAY), RED, 2.4)
    for sym, name, at, col in BEATS:
        q = WAY[IX[at]]
        circle(X(q[0]), Z(q[2]), 9, "#ffffff", col, 2)
        text(X(q[0]), Z(q[2]) + 4, sym, 11, col, True, "middle")
    for n_, (name, q) in enumerate(CHECKPOINTS):
        x_, z_ = X(q[0]), Z(q[2])
        poly([(x_, z_ - 6), (x_ + 6, z_), (x_, z_ + 6), (x_ - 6, z_)], GREEN, "#ffffff", 1.0)
        text(x_ + 8, z_ - 6, str(n_), 9, GREEN, True)
    text(X(0), Z(0) + 18, "입구", 12, INK, True, "middle")
    text(X(EXIT[0]), Z(EXIT[2]) - 8, "출구", 12, INK, True, "middle")
    yy = Z(CZ - R) + 34
    line(X(-R), yy, X(-R) + 10 * S, yy, INK, 2)
    text(X(-R) + 10 * S + 6, yy + 4, "10 m · 북쪽이 위 · 코끼리는 종 %d의 자리(흰 코끼리 = 밝은 칸만, 회색 = 어두운 칸만), 점선 네모는 다음 종에 디딜 칸(흙먼지)" % 3, 10, NOTE)

    # ---- right column: beat table
    tx, ty = 760, 104
    text(tx, ty, "비트와 장치 (사용자 12-20 \"권하는 짝으로\" · ① \"가 먹이 줄로\")", 15, INK, True)
    rows = (("①", "먹이 줄을 쫓는 호랑이", "피하기", "0"),
            ("②", "다 대각 코끼리 · 안장 그물", "먼지 읽기 · 그물 벽타기", "0 → 4.4"),
            ("③", "바 캥거루 주머니로 다이빙", "다이빙 · 타기", "4.4 → 8.8"),
            ("④", "아 기린이 숙인 목", "박자 · 균형", "8.8"),
            ("⑤", "차 게 모래톱 · 하마 등", "틈 노리기 · 점프", "8.8"),
            ("⑥", "ㄱ 어느 손? — 승격 계단", "고르기 · 실려 오르기", "8.8 → 13.2"))
    for i, (sym, dev, act, h) in enumerate(rows):
        y_ = ty + 28 + i * 24
        box(tx, y_ - 16, 800, 22, "#f3ecdc" if i % 2 == 0 else PAPER, "none", 0)
        text(tx + 6, y_, sym, 13, BEATS[i][3], True)
        text(tx + 30, y_, dev, 13, INK, True)
        text(tx + 330, y_, act, 12)
        text(tx + 560, y_, h + " m", 12, NOTE)
    total, level = way_length()
    t = budget_total()
    text(tx, ty + 194, "길 %.0f m · 보통 한 명 %.0f초 · 열두 명 %.0f초 · 선두 혼자 계단에서 +%.0f초 · 10초 앞선 선두 → %.1f초(%.0f %% 따라잡힘)" % (
        total, t, t * CROWD, A_ALONE, A_GAP, 100 * A_CAUGHT), 13, "#8a3a12", True)

    # ---- right column: one side picture per beat place (tiny cuts)
    cy0 = ty + 230
    text(tx, cy0, "자리마다 옆에서 (길을 따라, 1 m = 7 px)", 13, INK, True)
    M = 7.0
    cuts = (
        ("① 길 폭 5 m — 언덕(4.4)에서 호랑이가 고기를 쫓아 난간까지", 0),
        ("② 판 → 벽 코끼리(등 4.4) → 동쪽 단", 1),
        ("③ 동쪽 단(4.4) — 하하 7.3 m — 북동 단(8.8)", 2),
        ("④ 북동 단 — 기린 우리(깊이 8.8, 폭 8 m) — 모래톱", 3),
        ("⑤ 모래톱 — 하마 등 다섯(연못 19 m) — 오랑우탄 판", 4),
        ("⑥ 판(8.8) → 9.9 → 11.0 → 12.1 → 전망대 13.2", 5),
    )
    cw, ch = 390, 150
    for i, (title, kind) in enumerate(cuts):
        x0 = tx + (i % 2) * (cw + 20)
        y0 = cy0 + 14 + (i // 2) * (ch + 16)
        box(x0, y0, cw, ch, "#eef2f2", "#9a8f80", 1)
        text(x0 + 6, y0 + 14, title, 10, NOTE)
        gy = y0 + ch - 16
        if kind == 0:
            poly([(x0 + 10, gy - 4.4 * M), (x0 + 10 + 5.5 * M, gy - 4.4 * M), (x0 + 10 + 11 * M, gy), (x0 + 10, gy)], COL["grass"], INK, 0.6)
            box(x0 + 10, gy, cw - 20, 6, COL["sand"], INK, 0.5)
            line(x0 + 10 + 16 * M, gy, x0 + 10 + 16 * M, gy - 1.2 * M, "#7d8a86", 2)
            pathd("M%.1f,%.1f L%.1f,%.1f L%.1f,%.1f L%.1f,%.1f" % (x0 + 10 + 0.7 * M, gy - 4.4 * M - 1, x0 + 10 + 5.5 * M, gy - 4.4 * M - 1,
                  x0 + 10 + 11 * M, gy - 1, x0 + 10 + 16 * M, gy - 1), "#8a6a3a", 1.2, "none", "4 2")
            circle(x0 + 10 + 0.7 * M, gy - 4.4 * M - 1.6 * M, 0.45 * M, "none", INK, 1.0)
            line(x0 + 10 + 0.7 * M, gy - 4.4 * M, x0 + 10 + 0.7 * M, gy - 4.4 * M - 1.6 * M, INK, 1.2)

            def tig(cx, cy_, ang, lying=False):
                out.append('<g transform="rotate(%.1f %.1f %.1f)">' % (ang, cx, cy_))
                for lx in (-0.35, -0.25, 0.25, 0.35):
                    if not lying:
                        line(cx + lx * TIG_L * M, cy_, cx + lx * TIG_L * M, cy_ + 0.5 * TIG_H * M, "#e48a2e", 2.2)
                out.append('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="#e48a2e" stroke="%s" stroke-width="0.8"/>' % (
                    cx, cy_, TIG_L / 2 * M, 0.3 * TIG_H * M, INK))
                for j in range(5):
                    sx = cx - TIG_L / 2 * M * 0.6 + j * TIG_L / 2 * M * 0.3
                    line(sx, cy_ - 0.28 * TIG_H * M, sx + 1.5, cy_ + 0.1 * TIG_H * M, "#2b1d12", 1.2)
                circle(cx + (TIG_L / 2 + 0.2) * M, cy_ - 0.25 * TIG_H * M, 0.45 * TIG_H * M * 0.6, "#e48a2e", INK, 0.8)
                out.append('</g>')
            tig(x0 + 10 + 3.3 * M, gy - 4.4 * M - 0.45 * TIG_H * M, 4.0)
            tig(x0 + 10 + 8.6 * M, gy - 1.85 * M - 0.5 * TIG_H * M, 38.6)
            circle(x0 + 10 + 15.4 * M, gy - 0.3 * M, 0.3 * M, "#b5473a", INK, 0.6)
            text(x0 + 10 + 0.5 * M, gy - 7.4 * M, "고기를 쫓아 씰룩 → 달림", 10, RED, True)
            box(x0 + 10 + 13.0 * M, gy - 1.75 * M, 0.7 * M, 1.75 * M, "#ffffff", INK, 0.8)
            text(x0 + 10 + 17 * M, gy - 3.4 * M, "난간 1.2 m (못 잡음)", 9, NOTE)
        elif kind == 1:
            box(x0 + 10, gy, 22 * M, 6, COL["cream"], INK, 0.5)
            box(x0 + 10 + 30 * M, gy - 4.4 * M, cw - 20 - 30 * M, 4.4 * M, COL["stone"], INK, 0.7)
            box(x0 + 10 + 24 * M, gy - 4.4 * M, 5.4 * M, 2.8 * M, "#9c9a94", INK, 1, 1.0, None, 8)
            for xx in (24.6, 25.6, 27.6, 28.6):
                box(x0 + 10 + xx * M, gy - 1.6 * M, 0.5 * M, 1.6 * M, "#9c9a94", INK, 0.6)
            box(x0 + 10 + 25.5 * M, gy - 4.2 * M, 2.4 * M, 3.4 * M, ORANGE, INK, 0.6, 0.55)
            box(x0 + 10 + 6 * M, gy - 2.8 * M, 4.4 * M, 2.8 * M, "#9c9a94", INK, 0.8, 0.8, None, 6)
            box(x0 + 10 + 13 * M, gy - 0.3 * M, 4.6 * M, 0.3 * M, "#d9c39a", "#a8946a", 0.6, 1, "2 2")
            text(x0 + 10 + 11.5 * M, gy - 1.2 * M, "흙먼지", 9, "#8a6a2a", True)
            text(x0 + 10 + 22 * M, gy - 5.2 * M, "그물 4.4 m", 9, ORANGE, True)
        elif kind == 2:
            box(x0 + 10, gy - 4.4 * M, 17 * M, 4.4 * M, COL["stone"], INK, 0.7)
            box(x0 + 10 + 17 * M, gy, 7.3 * M, 6, "#5a5048", "none", 0, 0.5)
            box(x0 + 10 + 24.3 * M, gy - 8.8 * M, cw - 20 - 24.3 * M, 8.8 * M, COL["stone"], INK, 0.7)
            pathd("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (x0 + 10 + 15 * M, gy - 6.0 * M, x0 + 10 + 20.6 * M, gy - 15 * M, x0 + 10 + 27 * M, gy - 9.5 * M), VIOLET, 2.0, "none", "5 3")
            circle(x0 + 10 + 14.5 * M, gy - 4.4 * M - 1.5 * M, 1.5 * M, "#c48a55", INK, 0.8)
            text(x0 + 10 + 17.4 * M, gy - 0.5 * M, "하하 (KillVolume)", 9, "#ffffff", True)
        elif kind == 3:
            box(x0 + 10, gy - 8.8 * M, 12 * M, 8.8 * M, COL["stone"], INK, 0.7)
            box(x0 + 10 + 12 * M, gy, 8.1 * M, 6, COL["grass"], INK, 0.5)
            box(x0 + 10 + 20.1 * M, gy - 8.8 * M, cw - 20 - 20.1 * M, 8.8 * M, COL["stone"], INK, 0.7)
            line(x0 + 10 + 13.5 * M, gy, x0 + 10 + 13.5 * M, gy - 7.6 * M, "#d9a040", 0.5 * M)
            line(x0 + 10 + 13.5 * M, gy - 8.6 * M, x0 + 10 + 20.1 * M, gy - 8.6 * M, "#d9a040", 0.7 * M)
            text(x0 + 10 + 12.2 * M, gy - 10.2 * M, "목 1.4 × 8 m", 9, "#8a5a10", True)
        elif kind == 4:
            box(x0 + 10, gy - 8.8 * M, 5.9 * M, 8.8 * M, COL["sand"], INK, 0.7)
            box(x0 + 10 + 5.9 * M, gy - 7.8 * M, POOL_LEN * M * 0.85, 7.8 * M, COL["water"], "none", 0, 0.9)
            for k in range(HIPPOS):
                hx = x0 + 10 + 5.9 * M + (HIPPO_GAPS + HIPPO_L / 2 + k * (HIPPO_L + HIPPO_GAPS)) * M * 0.85
                up = hippo_up(k, SNAP + 2.0)
                if up:
                    pathd("M%.1f,%.1f a%.1f,%.1f 0 0 1 %.1f,0 z" % (hx - HIPPO_L / 2 * M * 0.85, gy - 7.8 * M, HIPPO_L / 2 * M * 0.85, 1.0 * M, HIPPO_L * M * 0.85), "#5f5060", 0.8, "#8c7a8c")
                else:
                    circle(hx, gy - 7.8 * M - 3, 2.5, "#ffffff", "#5f97b5", 0.8)
            box(x0 + 10 + 5.9 * M + POOL_LEN * M * 0.85, gy - 8.8 * M, cw - 20 - 5.9 * M - POOL_LEN * M * 0.85, 8.8 * M, COL["stone"], INK, 0.7)
            for j in range(2):
                box(x0 + 14 + j * 2.0 * M, gy - 8.8 * M - 1.2 * M, 1.4 * M, 1.2 * M, "#d0583a", INK, 0.6)
            text(x0 + 10 + 7 * M, gy - 3.0 * M, "물 (WaterZone)", 9, "#2f6f8f", True)
        else:
            for k in range(4):
                box(x0 + 10 + k * 3.3 * M * 1.4, gy - ROW_Y[k] * M * 0.95, cw - 20 - k * 3.3 * M * 1.4, (ROW_Y[k] - ROW_Y[0] + 1.2) * M * 0.95,
                    ("#e9d9b6", "#d8bf90", "#c8a878", "#b8956a")[k], INK, 0.6)
            box(x0 + 10 + 4 * 3.3 * M * 1.4, gy - L3 * M * 0.95, cw - 20 - 4 * 3.3 * M * 1.4, 2.0 * M, COL["gold"], INK, 0.8)
            for k in range(4):
                circle(x0 + 10 + k * 3.3 * M * 1.4 + 2.2 * M, gy - ROW_Y[k] * M * 0.95 - 1.8 * M, 1.6 * M, "#b5562a", INK, 0.8)
                pathd("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (x0 + 10 + k * 3.3 * M * 1.4 + 3.5 * M, gy - ROW_Y[k] * M * 0.95 - 1.0 * M,
                                                        x0 + 10 + (k + 0.6) * 3.3 * M * 1.4 + 2 * M, gy - ROW_Y[k] * M * 0.95 - 5.0 * M,
                                                        x0 + 10 + (k + 1) * 3.3 * M * 1.4 + 1.5 * M, gy - (ROW_Y[k] + 1.1) * M * 0.95 - 1.0 * M), GREEN, 1.2, "none", "3 2")
            text(x0 + 14, y0 + 30, "단 면은 못 잡음(1.1 m, 점프 0.87 m로 못 오름)", 9, NOTE)
        line(x0 + cw - 10 - 5 * M, gy + 10, x0 + cw - 10, gy + 10, INK, 1.4)
        text(x0 + cw - 10 - 2.5 * M, gy + 8, "5 m", 8, INK, False, "middle")
        # a pawn for scale
        px_ = x0 + 16 if kind not in (0,) else x0 + cw - 40
        base = {0: gy, 1: gy, 2: gy - 4.4 * M, 3: gy - 8.8 * M, 4: gy - 8.8 * M, 5: gy - 8.8 * M * 0.95}[kind]
        box(px_, base - 1.75 * M, 0.7 * M, 1.75 * M, "#ffffff", INK, 0.8)

    # ---- profile along the way
    py0 = 840
    text(30, py0, "길을 따라 본 높이 (가로 1 m = 6 px, 세로 1 m = 9 px)", 15, INK, True)
    ax0, ay0 = 50, py0 + 150
    hx_, hy_ = 6.0, 9.0
    d_acc = 0.0
    pts = [(ax0, ay0)]
    marks = {}
    for a, b in zip(WAY, WAY[1:]):
        f, s = seg(a, b)
        d_acc += f
        pts.append((ax0 + d_acc * hx_, ay0 - b[1] * hy_))
    for name, i in IX.items():
        marks[name] = ax0 + leg("entry", name) * hx_
    for yv in (0, L1, L2, L3):
        line(ax0, ay0 - yv * hy_, ax0 + d_acc * hx_, ay0 - yv * hy_, "#d8cfbf", 0.8, "2 3")
        text(ax0 - 6, ay0 - yv * hy_ + 4, "%.1f" % yv, 9, NOTE, False, "end")
    pathd("M" + " L".join("%.1f,%.1f" % q for q in pts), RED, 2.2)
    for sym, name, at, col in BEATS:
        x_ = marks[at]
        circle(x_, ay0 + 16, 9, "#ffffff", col, 1.8)
        text(x_, ay0 + 20, sym, 10, col, True, "middle")
    for n_, (name, q) in enumerate(CHECKPOINTS):
        # nearest way metre
        best = min(range(len(WAY)), key=lambda i: math.hypot(WAY[i][0] - q[0], WAY[i][2] - q[2]))
        x_ = ax0 + sum(seg(a, b)[0] for a, b in zip(WAY[:best], WAY[1:best + 1])) * hx_
        y_ = ay0 - q[1] * hy_
        poly([(x_, y_ - 12), (x_ + 5, y_ - 7), (x_, y_ - 2), (x_ - 5, y_ - 7)], GREEN, "#ffffff", 1.0)
    for m in range(0, int(d_acc) + 1, 50):
        line(ax0 + m * hx_, ay0 + 30, ax0 + m * hx_, ay0 + 36, INK, 1)
        text(ax0 + m * hx_, ay0 + 48, "%d m" % m, 9, NOTE, False, "middle")
    text(ax0 + leg("entry", "netfoot") * hx_ + 6, ay0 - 2.6 * hy_, "그물 4.4 m", 9, ORANGE, True)
    text(ax0 + leg("entry", "roo") * hx_ + 4, ay0 - 7.0 * hy_, "주머니", 9, VIOLET, True)
    text(ax0 + leg("entry", "plate") * hx_ + 10, ay0 - 14.4 * hy_, "손에 실려 1.1 m씩", 9, GREEN, True)

    # ---- time budget strip
    by0 = py0 + 260
    text(30, by0, "시간 예산 — 보통 한 명 (기본 이동 · 장치 대기 · 실패 손실 · 경계 읽기)", 15, INK, True)
    px_s = (W_ - 120) / 200.0
    bx, by_, bh = 40, by0 + 36, 30
    box(bx + 150 * px_s, by_ - 12, 30 * px_s, bh + 24, "#e6f1df", "none", 0)
    text(bx + 165 * px_s, by_ - 16, "목표 150 ~ 180초", 10, GREEN, True, "middle")
    cur = bx
    for i, r in enumerate(ROWS):
        parts = ((r[2], "#f4ecd8" if i % 2 == 0 else "#ebe0c6"), (r[3], "#9fc3e0"), (r[4], ORANGE), (r[5], "#cfc6b6"))
        x_ = cur
        for v, c in parts:
            if v > 0:
                box(x_, by_, v * px_s, bh, c, INK, 0.6)
                x_ += v * px_s
        seg_w = x_ - cur
        lab = r[0].split(" ")[0]
        text(cur + seg_w / 2, by_ + 19, lab, 10, INK, True, "middle")
        text(cur + seg_w / 2, by_ + bh + 14 + (12 if i % 2 else 0), "%d초" % round(row_total(r)), 9, NOTE, False, "middle")
        cur = x_
    box(cur, by_, A_ALONE * px_s, bh, "none", RED, 1.4, 1, "4 3")
    text(cur + A_ALONE * px_s / 2, by_ + 19, "+%d" % round(A_ALONE), 10, RED, True, "middle")
    for tv, lab, c in ((t, "보통 한 명 %d초" % round(t), INK), (t * CROWD, "열두 명 ×1.12 → %d초" % round(t * CROWD), GREEN)):
        line(bx + tv * px_s, by_ - 6, bx + tv * px_s, by_ + bh + 40, c, 1.4, "2 2")
        text(bx + tv * px_s + (4 if tv > t else -4), by_ + bh + 54, lab, 11, c, True, "start" if tv > t else "end")
    lx = 40
    for lab, c in (("기본 이동", "#f4ecd8"), ("장치 대기", "#9fc3e0"), ("실패 손실", ORANGE), ("경계 읽기", "#cfc6b6"), ("선두 혼자 계단에서 더", "none")):
        box(lx, by_ + bh + 72, 14, 10, c, RED if c == "none" else INK, 0.8, 1, "3 2" if c == "none" else None)
        text(lx + 20, by_ + bh + 81, lab, 10, NOTE)
        lx += 150
    H_ = int(by_ + bh + 110)
    head = ('<svg xmlns="http://www.w3.org/2000/svg" width="%d" height="%d" viewBox="0 0 %d %d" font-family="Malgun Gothic, Noto Sans KR, sans-serif">'
            % (W_, H_, W_, H_))
    defs = ('<defs><marker id="ar" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse">'
            '<path d="M0,0 L10,5 L0,10 z" fill="%s"/></marker></defs>' % INK)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(head + defs + '<rect width="100%%" height="100%%" fill="%s"/>' % PAPER + "\n".join(out) + "</svg>\n")
    return W_, H_


def to_png(svg, W_, H_):
    browsers = [r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe", r"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
                r"C:\Program Files\Google\Chrome\Application\chrome.exe", "/usr/bin/chromium", "/usr/bin/google-chrome"]
    found = [b for b in browsers if os.path.exists(b)]
    if not found:
        print("no Edge or Chrome found for the PNG; the SVG is written")
        return
    svg = os.path.abspath(svg)
    png = os.path.splitext(svg)[0] + ".png"
    subprocess.run([found[0], "--headless", "--disable-gpu", "--hide-scrollbars", "--force-device-scale-factor=1",
                    "--window-size=%d,%d" % (W_, H_), "--screenshot=" + png, "file:///" + svg.replace("\\", "/")],
                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=120)
    print("drawn %s" % png if os.path.exists(png) else "the browser wrote no PNG")


if __name__ == "__main__":
    report()
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    if args:
        w_, h_ = draw(args[0])
        print("drawn %s (%d x %d)" % (args[0], w_, h_))
        if "--png" in sys.argv:
            to_png(args[0], w_, h_)

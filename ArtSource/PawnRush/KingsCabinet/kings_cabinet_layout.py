# The King's cabinet (국왕 집무실, Pawn Rush 3-3, late obstacle course, level design v0.1, R1111): the one place its
# numbers are worked out. Heights from the petition yard's floor (0), which is the section's frame (the entry's
# threshold is the origin). x east, y up, z north (the way in).
#
# The place: the King's office on the day of petitions. The pawn is handled like a petition - queued, taken in at a
# counter hatch, sorted, inked, read out and sent up the document well to the King's room. No pieces appear (the user,
# 12-16: "기물이 나오지 않게 한다 … 기물이 있으면 모델링이 더 힘들어지니"): the guards, clerks, scribes and ministers of
# the device proposal are the office's machines - a number board and its floor shafts, a cam shaft, sorting flip
# boards on turntables, an ink cart on a ceiling rail and a blotter, clockwork reels, and winches over the well.
# The way (structure A, the document well, the user's pick): the petition yard's belt queue (0 m), through a counter
# hatch, across the sorting hall on three flip boards, the last one up onto the registry loft (4.4 m), around the
# scriptorium's desks on the ink and up its loft wall (8.8 m), along the ministers' gallery to the notice scrolls, wound
# up to the ministers' bench (13.2 m), and up the document well in the department baskets (17.6, 22 m) to the King's
# room and out.
#
#   python kings_cabinet_layout.py                 prints the tables (markdown, pasted into the design doc as they are)
#   python kings_cabinet_layout.py <plan.svg>      also draws the plan, the height along the way and the time budget
#
# Also writes the printed tables to kings_cabinet_layout_numbers.txt next to this file. The devices (the user's pick,
# 12-16: "권한 대로 진행"): ① the numbered belt queue, ② the counter hatches, ③ the sorting flip boards, ④ the ink cart,
# ⑤ the notice-scroll reels, ⑥ the department baskets (the catch-up stretch, kept as picked), ⑦ none. Late course: a
# little harder than the device proposal ("난이도를 아주 약간만 올려"). No easy way (the user, 12-09). Nothing here is
# in Unity; nobody has run it - hand reckoning, small walks with a fixed seed and a flow model.
import heapq
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
NUMBERS = os.path.join(HERE, "kings_cabinet_layout_numbers.txt")


def ease(k):
    k = max(0.0, min(1.0, k))
    return k * k * (3.0 - 2.0 * k)


def lerp(a, b, k):
    return a + (b - a) * k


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


def flat(a, b):
    return math.hypot(b[0] - a[0], b[-1] - a[-1])


# ---------------------------------------------------------------- the pawn (Assets/Settings/RagdollTuning.asset, read 2026-12-16)
RUN, SPRINT, CLIMB_UP, STAMINA, ROOK = 2.5, 3.6, 1.2, 8.0, 0.7
JUMP_LEDGE, JUMP_AIR, JUMP_TOP = 0.6, 0.69, 0.87
DIVE = RUN + 3.0
KNOCK_FALL, MAX_DROP, DOWN, KV_DELAY = 4.1, 8.0, 1.2, 1.5
TOP_OUT = 0.45
PAWN_W, PAWN_H = 0.7, 1.75
CROWD = 1.12
STAIR_HALL, BANQUET, KITCHEN, PROPOSAL = 157.0, 160.0, 150.0, 155.0   # PROPOSAL: the device proposal's hand count
READ = 0.5                       # s spent reading a device before going (the grand stair hall's way of counting)
TIMING_ERR = 0.3                 # guess: how far off an ordinary player's timing is (s). A window w is missed about
                                 # TIMING_ERR / (TIMING_ERR + w) of the time - so a tighter window means more mistakes


def miss(window):
    return TIMING_ERR / (TIMING_ERR + window)

# ---------------------------------------------------------------- the place (x0, x1, z0, z1; heights from the yard floor)
ROOM = (-40.0, 40.0, 0.0, 112.0)
CEILING = 26.0
YARD_Y, LOFT_Y, UPPER_Y, BENCH_Y, SILL_Y, KING_Y = 0.0, 4.4, 8.8, 13.2, 17.6, 22.0
YARD = (-40.0, 40.0, 0.0, 30.0)                                   # the petition yard, open sky
GARDENS = ((-40.0, -24.0, 0.0, 30.0), (24.0, 40.0, 0.0, 30.0))    # behind iron railings (1.4 m)
COUNTER = (-24.0, 24.0, 30.0, 30.4)                               # the barred counter wall, 9 m
COUNTER_SIDES = ((-40.0, -24.0, 30.0, 36.0), (24.0, 40.0, 30.0, 36.0))
HALL = (-24.0, 24.0, 30.4, 60.0)                                  # reception room and sorting hall, floor 0
ARCHIVE = (-40.0, -24.0, 36.0, 60.0)                              # closed
REG_LOFT = (24.0, 40.0, 36.0, 60.0)                               # the registry loft, LOFT_Y
SCRIPTORIUM = (4.0, 40.0, 60.0, 88.0)                             # LOFT_Y
DESKS = ((4.0, 33.0, 60.0, 74.0), (16.0, 40.0, 78.0, 88.0))       # scribes' desks (2.5 m partitions), the press shelves
SCRIPT_LOFT = (4.0, 16.0, 82.0, 88.0)                             # UPPER_Y
LOFT_WALL = (4.0, 16.0, 82.0)                                     # x0, x1, z of the wall from LOFT_Y up to UPPER_Y
PARTITION = (0.0, 4.0, 60.0, 104.0)                               # between the council side and the offices, 13.2 m
DOOR = (0.0, 4.0, 84.0, 87.0)                                     # from the scriptorium loft to the gallery
COUNCIL = (-28.0, 0.0, 60.0, 112.0)                               # the council chamber: dark, floor 0, KillVolume
COUNCIL_TABLE = (-22.0, -8.0, 70.0, 96.0)
MINISTERS_ROOM = (-40.0, -28.0, 60.0, 112.0)                      # closed
GALLERY = (-4.0, 0.0, 84.0, 100.0)                                # UPPER_Y, a low railing on the council side
GALLERY_RAIL = 0.6
BENCH = (-12.0, 3.0, 98.0, 108.0)                                 # the ministers' bench, BENCH_Y
WELL = (4.0, 30.0, 88.0, 104.0)                                   # the document well: void to the floor (0)
LEDGE = (3.0, 10.0, 92.0, 102.0)                                  # BENCH_Y
SILL = (21.0, 29.0, 92.0, 99.0)                                   # SILL_Y
KINGS_ROOM = (6.0, 32.0, 104.0, 112.0)                            # KING_Y
SECRETARY = ((30.0, 40.0, 88.0, 104.0), (32.0, 40.0, 104.0, 112.0))   # closed
EXIT = (12.0, KING_Y, 112.0)                                      # the threshold x 6 .. 18

# ---------------------------------------------------------------- ① the numbered belt queue (the petition yard, 0 m)
# Six lines of brass posts every 2 m cross the yard, with double velvet belts (0.5 and 1.0 m: no jumping over, no
# crawling under). Each belt comes off a spring reel in its post. Under each line a shaft runs in a grated floor slot,
# driven from the number board over the counter: at every click of the board (and its bell) the shafts turn a notch -
# in every line the older of the two open gates shoots its belts back across and hooks them, and a new gate's belts
# snap back into their reels. A green flag rises on the posts of the gate about to open, a red one on the gate about
# to shut, FLAG_WARN before the click. The order is a fixed cycle per line, set so a line's two open gates stand apart
# (8 to 40 m): when the near one shuts, the other is across the yard. Clock-driven, no bytes online. Walked with the
# same click: the first, scattered order is about 3 s shorter over ① and ②; two neighbouring gates sweeping across
# the yard about 14 s longer (you chase one gate).
QUEUE_X = (-24.0, 24.0)
LINES_Z = (5.0, 9.0, 13.0, 17.0, 21.0, 25.0)
SIX, FIVE = (-20.0, -12.0, -4.0, 4.0, 12.0, 20.0), (-16.0, -8.0, 0.0, 8.0, 16.0)
GATES_X = (SIX, FIVE, SIX, FIVE, SIX, FIVE)
GATE_SEQ = ((0, 5, 1, 4, 2, 3), (0, 4, 1, 3, 2), (5, 0, 4, 1, 3, 2), (4, 0, 3, 1, 2), (2, 5, 0, 3, 1, 4), (0, 4, 1, 3, 2))
GATE_W = 2.0                     # one span between two posts: two pawns abreast at most
STEP, STEP_BEFORE = 3.0, 4.0     # s between clicks of the number board (device proposal: about 4, four lines)
FLAG_WARN = 0.8
GATE_PASS = 0.4                  # s to get clear of a gate
BELT_COST = 2.5                  # caught as a gate's belts shoot across: thrown back to the near side, the next gate


def gate_interval(line, m, step=STEP):
    # the m-th gate to open in a line, counting clicks from clock 0, is open from click m-1 to click m+1
    seq = GATE_SEQ[line]
    return GATES_X[line][seq[m % len(seq)]], (m - 1) * step, (m + 1) * step


def gates_open(line, t):
    n = int(math.floor(t / STEP))
    return [gate_interval(line, m)[0] for m in (n, n + 1)]


# ---------------------------------------------------------------- ② the counter hatches (the barred counter wall)
# Under each barred window a hatch (1 x 1 m, sill 0.5 m) is lifted by a rod from a cam on one long shaft under the
# eaves; the shaft turns once every CAM_CYCLE and its cams (seen from the yard) say which hatch rises next - with a
# knock as each rod drops. The cams are set so the hatches rise in a spread-out order (0, 5, 10, 3, 8, ...).
COUNTER_Z, COUNTER_T, COUNTER_H = 30.0, 0.4, 9.0
HATCH_X = tuple(-22.0 + 4.0 * i for i in range(12))
HATCH_W, HATCH_H, HATCH_SILL = 1.0, 1.0, 0.5
CAM_CYCLE = 5.0
HATCH_OPEN, HATCH_BEFORE = 1.3, 1.5   # s a hatch is up (device proposal 1.5: three up at a time instead of three or four)
HATCH_ORDER = 5
TAKE_OFF = 1.5                   # m short of the wall where the dive starts
DIVE_THRU = 0.45                 # s from the take-off to clear the hatch: only the first HATCH_OPEN - DIVE_THRU is any good
DIVE_UP = 0.6                    # s to get up after a belly dive
HATCH_KNOCK = 1.0                # clipped by a dropping hatch: thrown back out


def hatch_phase(i):
    return ((HATCH_ORDER * i) % len(HATCH_X)) * CAM_CYCLE / len(HATCH_X)


def hatch_open(i, t):
    return ((t - hatch_phase(i)) % CAM_CYCLE) < HATCH_OPEN


def next_dive(i, t, hatch_open=HATCH_OPEN):
    # the earliest take-off at or after t that clears hatch i before it drops
    u = (t - hatch_phase(i)) % CAM_CYCLE
    return t if u <= hatch_open - DIVE_THRU else t + (CAM_CYCLE - u)


# ---------------------------------------------------------------- ③ the sorting flip boards (the sorting hall, 0 m)
# Two rows of sorting tables (1.1 m) carry pigeonhole racks up to RACK_TOP - slate, no grip: the only way over is to
# be sorted. In front of each row is a flip board: a sprung board (2 x 1.4 m) on a turntable (3 m) flush with the
# floor. The turntable faces 'next office' (green arrow, forward) and 're-sort' (red, back) by turns; at the end of each
# facing the latch lets go and the board snaps up, flinging whoever stands on it that way - forward over the rack into
# the next aisle (the last board: up onto the registry loft), back into the re-sort bin behind it. A chain from the
# ceiling shaft cocks the board again while the turntable turns. Clock-driven, no bytes online.
ROWS = ((37.0, 39.0), (46.0, 48.0))
RACK_TOP = 3.0
SACKS = ((-24.0, -21.0, 39.0, 46.0), (12.0, 24.0, 39.0, 46.0), (-24.0, -21.0, 48.0, 60.0))   # mail sacks closing lane ends
BOARDS = (                       # name, x, z, forward (dx, dz), where a forward fling lands (x, y, z)
    ("첫째 판", 8.0, 35.0, (0.0, 1.0), (8.0, YARD_Y, 42.0)),
    ("둘째 판", -18.0, 44.0, (0.0, 1.0), (-18.0, YARD_Y, 51.0)),
    ("다락 판", 20.0, 56.0, (1.0, 0.0), (26.5, LOFT_Y, 56.0)),
)
BOARD_SIZE, TURNTABLE_D, BOARD_TOP = (2.0, 1.4), 3.0, 0.3
FLIP_TURN, FLIP_FWD, FLIP_BACK = 0.6, 1.2, 1.8   # s: turn, forward, (snap), turn, back, (snap); evenly 1.5 / 1.5 before
FLIP_CYCLE = 2.0 * FLIP_TURN + FLIP_FWD + FLIP_BACK
FLIP_WINDOW = FLIP_TURN + FLIP_FWD              # from the back snap to the forward snap: on the board then, you go forward
FLIP_AT = (0.0, 1.3, 2.6)        # each board's clock offset
BOARD_HOLD = 3                   # pawns one snap flings (2 x 1.4 m)
FLING_TOP = (3.8, 3.8, 5.6)      # top of each forward fling's arc (under the 4.1 m fall, over the 3 m racks)
FLIP_PUSH = 0.02                 # guess: pushed onto a board while it faces back
BIN_DEPTH, BIN_BACK = 1.5, 2.5   # the re-sort bin behind each board: depth, m back to the board


def fling_time(top, land_y):
    return fall(top - BOARD_TOP) + fall(top - land_y)


def flip_wait():
    # arriving at a random time: step on at once if the board snaps forward next (from the back snap to the forward
    # snap - the turn to forward and the forward facing), otherwise wait beside it for the back snap first
    # (whatever the split of the cycle, this comes to half a cycle on average)
    n, total, fwd = 400, 0.0, FLIP_WINDOW
    for k in range(n):
        u = (k + 0.5) / n * FLIP_CYCLE            # s since the back snap
        total += (fwd - u) if u < fwd else (FLIP_CYCLE - u + fwd)
    return total / n


def flip_cost():
    # flung back into the bin, out of it and back at the board: whole cycles lost
    back = fall(1.5) * 2.0 + BIN_DEPTH / CLIMB_UP + TOP_OUT + BIN_BACK / RUN
    return FLIP_CYCLE * math.ceil(back / FLIP_CYCLE), back


FLIP_WAIT = flip_wait()
FLIP_P, FLIP_P_BEFORE = miss(FLIP_WINDOW) + FLIP_PUSH, miss(FLIP_CYCLE / 2.0) + FLIP_PUSH
FLIP_COST, FLIP_RETURN = flip_cost()        # FLIP_RETURN: s from a back fling to standing at the board again
FLINGS = tuple(fling_time(top, b[4][1]) for b, top in zip(BOARDS, FLING_TOP))
FLING_M = tuple(flat((b[1], b[2]), (b[4][0], b[4][2])) for b in BOARDS)
LANE_RUNS = (flat((BOARDS[0][4][0], BOARDS[0][4][2]), (BOARDS[1][1], BOARDS[1][2])),
             flat((BOARDS[1][4][0], BOARDS[1][4][2]), (BOARDS[2][1], BOARDS[2][2])))

# ---------------------------------------------------------------- ④ the ink cart (the scriptorium, 4.4 m)
# An ink cart hangs from a rail under the ceiling and runs round the scribes' desks, filling the inkwells along
# the desks; it sloshes as it goes, and fresh ink on the floor puts whoever runs on it in the 'slippery' state
# (RagdollPawn.Cc.cs, Cc4.Slippery: start, stop and turn at 20 %) - straight on it you keep going, a dive slides far,
# a turn or a stop overruns. At the wall end of the rail the cart tips and splashes the loft wall: inked boards cannot
# be gripped. A blotter (a felt board on a rail along the wall's top) slides down one column of boards at a time and
# leaves it clean. Cart and blotter run on the clock: no bytes online.
LOFT_PATH = ((26.5, 56.0), (36.5, 60.0), (36.5, 76.0), (9.0, 76.0), (9.0, 81.3))   # landing -> east aisle -> aisle -> wall
INK_RAIL = ((36.5, 60.0), (36.5, 76.0), (9.0, 76.0), (9.0, 81.0))   # the tank at the first end, the wall at the last
INK_V, INK_PAUSE = 4.0, 1.5      # m/s along the rail; s at each end (refill at the tank, tip at the wall)
INK_V_BEFORE = 3.0               # the comparison: a slower cart
INK_DRY = 10.0                   # s fresh ink stays slippery
INK_SLIDE = 0.6                  # guess: chance to overrun a turn or the wall foot on fresh ink
SLIP_COST = 3.0                  # s: slid into the partitions or past the wall, turned round at 20 %
WALL_COLS, SPLASH_COLS = 6, 4    # columns of boards on the loft wall, columns one splash inks
BLOT_COL = 2.5                   # s the blotter takes over one column
SPLASH_MISS = 0.5                # guess: of the climbs a splash could catch, the share whose climber did not watch the cart
CLIMB_T = (UPPER_Y - LOFT_Y) / CLIMB_UP + TOP_OUT
INK_LEN = sum(flat(a, b) for a, b in zip(INK_RAIL, INK_RAIL[1:]))
INK_TURNS = INK_RAIL[1:]         # where the way turns or stops under the rail: two corners and the wall foot
INKED_S = (SPLASH_COLS - 1) * BLOT_COL                  # s after a splash until every column is clean again (mean)
SPLASH_COST = fall(LOFT_Y / 2.0) + 1.0 + CLIMB_T + BLOT_COL


def ink_cart(t, v=INK_V):
    # metres from the tank end of the rail at time t: out, wall pause (tips in the middle), back, tank pause
    run = INK_LEN / v
    u = t % (2.0 * (run + INK_PAUSE))
    if u < run:
        return v * u
    u -= run
    if u < INK_PAUSE:
        return INK_LEN
    u -= INK_PAUSE
    if u < run:
        return INK_LEN - v * u
    return 0.0


def rail_at(p):
    # metres along the rail of the point p on it
    s = 0.0
    for a, b in zip(INK_RAIL, INK_RAIL[1:]):
        if abs(flat(a, p) + flat(p, b) - flat(a, b)) < 1e-6:
            return s + flat(a, p)
        s += flat(a, b)
    return s


def ink_numbers(v):
    # the cart at v m/s: its lap, the share of time each turn is wet, and what an ordinary runner loses to it
    run = INK_LEN / v
    cycle = 2.0 * (run + INK_PAUSE)

    def slick(s):
        # share of the time the floor under the rail at s is fresh (wet less than INK_DRY ago)
        if s >= INK_LEN - 1e-6:
            return min(1.0, (INK_PAUSE + INK_DRY) / cycle)
        passes = sorted((s / v, run + INK_PAUSE + (INK_LEN - s) / v))
        gaps = (passes[1] - passes[0], cycle - passes[1] + passes[0])
        return sum(min(INK_DRY, g) for g in gaps) / cycle

    wet = tuple(slick(rail_at(q)) for q in INK_TURNS)
    shift = (INKED_S / cycle) * (SPLASH_COLS / float(WALL_COLS)) * (2.0 / RUN)    # step to a clean column
    splash_p = SPLASH_MISS * (CLIMB_T / cycle) * (SPLASH_COLS / float(WALL_COLS))
    return {"run": run, "cycle": cycle, "slick": wet, "slip": sum(wet) * INK_SLIDE * SLIP_COST,
            "wall_wait": wait_for(CLIMB_T, cycle) + shift, "splash_p": splash_p,
            "loss": sum(wet) * INK_SLIDE * SLIP_COST + wait_for(CLIMB_T, cycle) + shift + splash_p * SPLASH_COST}


INK = ink_numbers(INK_V)
INK_RUN, INK_CYCLE, SLICK = INK["run"], INK["cycle"], INK["slick"]
SLIP_LOSS, WALL_WAIT, SPLASH_P = INK["slip"], INK["wall_wait"], INK["splash_p"]

# ---------------------------------------------------------------- ⑤ the notice-scroll reels (gallery 8.8 m -> bench 13.2 m)
# Three clockwork reels on the ministers' bench railing let long notice scrolls down into the narrow gallery (4 m, a low
# railing over the dark council chamber) and wind them up again with a whirr. A pawn jumps for a scroll's weighted
# bottom rod (grab only) and is wound up to the bench. Clock-driven.
REELS_X, REEL_Z = (-3.3, -2.0, -0.7), 97.6
ROD_LOW = 0.8                    # the rod's lowest point above the gallery floor
REEL_TOP = BENCH_Y + 0.3 - UPPER_Y
REEL_DOWN, REEL_DWELL, REEL_UP, REEL_HOLD = 2.2, 1.4, 3.2, 1.0   # s: unrolling, at the bottom, winding up, at the top
REEL_CYCLE = REEL_DOWN + REEL_DWELL + REEL_UP + REEL_HOLD
REEL_AT = tuple(i * REEL_CYCLE / len(REELS_X) for i in range(len(REELS_X)))   # the three reels a third of a turn apart
GRAB_REACH = 2.0                 # a standing jump grabs a rod this high (0.87 m jump and the arms)
REEL_PUSH = 0.10                 # guess: pushed over the railing (a crowd in a 4 m gallery)
REEL_WALK = 12.0                 # m from the gallery's checkpoint (the door) to the reels


def rod_height(i, t, dwell=REEL_DWELL):
    cycle = REEL_DOWN + dwell + REEL_UP + REEL_HOLD
    u = (t - i * cycle / len(REELS_X)) % cycle
    if u < REEL_DOWN:
        return lerp(REEL_TOP, ROD_LOW, ease(u / REEL_DOWN))
    u -= REEL_DOWN
    if u < dwell:
        return ROD_LOW
    u -= dwell
    if u < REEL_UP:
        return lerp(ROD_LOW, REEL_TOP, ease(u / REEL_UP))
    return REEL_TOP


def grab_window(dwell=REEL_DWELL):
    # (first, last) time in a reel's cycle that its rod is low enough to jump for
    cycle = REEL_DOWN + dwell + REEL_UP + REEL_HOLD
    low = [k * 0.01 for k in range(int(cycle * 100)) if rod_height(0, k * 0.01, dwell) <= GRAB_REACH]
    return min(low), max(low)


GRAB = grab_window()


def reel_time(dwell=REEL_DWELL):
    # arriving under the reels at a random time: the soonest any rod gets you to the top (taking the rod that rises
    # next, riding down with it if need be); mean over the cycle
    cycle = REEL_DOWN + dwell + REEL_UP + REEL_HOLD
    top, last = REEL_DOWN + dwell + REEL_UP, grab_window(dwell)[1]
    n, total = 600, 0.0
    for k in range(n):
        t = (k + 0.5) / n * cycle
        best = math.inf
        for i in range(len(REELS_X)):
            u = (t - i * cycle / len(REELS_X)) % cycle
            best = min(best, (top - u) if u <= last else (cycle - u + top))
        total += best
    return total / n


REEL_TIME = reel_time()
REEL_P = miss(GRAB[1] - GRAB[0]) + REEL_PUSH
REEL_WAIT = REEL_TIME - REEL_UP
REEL_COST = fall(MAX_DROP) + REEL_WALK / RUN + REEL_TIME

# ---------------------------------------------------------------- ⑥ the department baskets (the document well, catch-up)
# Off the ledge (13.2 m) four narrow planks reach over the well, a basket hanging at the end of each; off the sill
# (17.6 m) three more. The ropes run up into the dark over many pulleys and cross there, so nobody can see which rope
# goes to which window. A basket goes up only with someone in it: a clockwork winch feels the weight and hauls it up
# BOARD_S later (whoever steps in meanwhile goes too, BASKET_LOAD at most) and lowers it back empty, BASKET_CYCLE after
# that first step. Of each place's baskets one goes on (the sill; the King's room's hatch), the others to the wrong
# offices' windows, where a 'rejected' latch tips them over: down the well (8 m rule) to the place's checkpoint. The
# right one is seeded each round. A rejected basket keeps a red 'rejected' flag on its pulley all round; the right
# one comes back down with the gold approval plate turned and a gold cord. Who rode what is judged on the PC that owns
# the characters (ObstacleClock.Authority); online: the right basket per place and 'rejected' per basket.
LEDGE_PLANKS = tuple((10.0, z) for z in (93.5, 96.0, 98.5, 101.0))   # off the ledge's east edge (x 10 -> 12)
SILL_PLANKS = tuple((x, 99.0) for x in (22.5, 25.0, 27.5))           # off the sill's north edge (z 99 -> 101)
WRONG_1 = ((7.0, 88.0), (16.0, 88.0), (30.0, 91.0))                  # wrong office windows at SILL_Y
WRONG_2 = ((30.0, 96.0), (30.0, 101.0))                              # at KING_Y
PLANK_W, PLANK_L = 1.5, 2.0
BASKETS, BASKET_COST = (4, 3), 8.0
BASKET_LOAD, BASKET_CYCLE = 4, 10.0
BOARD_S, RIDE_S = 2.0, 4.5
KNOWN_WAIT = 0.5                 # s more at the right basket once everyone knows it (others use it too) - guess
LEAD = 10.0


def binom(n, k):
    return math.comb(n, k) / 2.0 ** n


def follow_one_of(ms, c, lead=LEAD):
    # One place per entry of ms: m choices there, one goes on. The one in front tries them one by one, never one twice,
    # so the wrong tries at a place are 0 .. m-1, each as likely. Expected gap on leaving, chance of being caught,
    # chance of no wrong try, mean wrong tries (catch-up.md).
    dist = {0: 1.0}
    for m in ms:
        nxt = {}
        for k, p in dist.items():
            for w in range(m):
                nxt[k + w] = nxt.get(k + w, 0.0) + p / m
        dist = nxt
    gap = sum(p * max(0.0, lead - k * c) for k, p in dist.items())
    caught = sum(p for k, p in dist.items() if k * c >= lead)
    return gap, caught, dist.get(0, 0.0), sum(p * k for k, p in dist.items())


A_GAP, A_CAUGHT, A_CLEAN, A_MEAN = follow_one_of(BASKETS, BASKET_COST)
A_ALONE = A_MEAN * BASKET_COST


def basket_answer(seed):
    rng = random.Random(seed)
    return tuple(rng.randrange(m) for m in BASKETS)


# ---------------------------------------------------------------- ① + ② walked (a small Monte Carlo, fixed seed)
WALKS, DT = 1500, 0.1


def queue_walk(rng, step=STEP):
    # An ordinary runner through the six lines: heads for the nearest gate that is open (no red flag) or flagged green,
    # keeps to it unless its red flag goes up while they cannot get through in time, then picks again; waits at a
    # green gate for it to open. Steps of DT s. 'risk' adds up the chance of being caught by belts shooting across
    # (one half at no slack, none at 2 x TIMING_ERR of slack).
    t = start = rng.uniform(0.0, 1000.0)
    x, z, path, wait, risk, gates = 0.0, 0.0, 0.0, 0.0, 0.0, []
    for k, lz in enumerate(LINES_Z):
        target = None
        while True:
            n = int(math.floor(t / step))
            seen = []
            for m in (n, n + 1, n + 2):
                gx, o, c = gate_interval(k, m, step)
                if (o <= t < c and c - t > FLAG_WARN) or t < o <= t + FLAG_WARN:
                    seen.append((gx, o, c))
            if target is not None:
                gx, o, c = target
                if c - t <= FLAG_WARN and t + math.hypot(gx - x, lz - z) / RUN + GATE_PASS > c:
                    target = None
            if target is None and seen:
                target = min(seen, key=lambda g: abs(g[0] - x))
            if target is None:
                t += DT
                wait += DT
                continue
            gx, o, c = target
            d = math.hypot(gx - x, lz - z)
            if d <= RUN * DT:
                t += d / RUN
                path += d
                x, z = gx, lz
                if t < o:
                    wait += o - t
                    t = o
                risk += 0.5 * max(0.0, 1.0 - (c - t - GATE_PASS) / (2.0 * TIMING_ERR))
                gates.append(gx)
                break
            x += (gx - x) / d * RUN * DT
            z += (lz - z) / d * RUN * DT
            path += RUN * DT
            t += DT
    return {"q_time": t - start, "q_path": path, "q_wait": wait, "risk": risk, "gates": gates, "x": x, "t": t}


def hatch_walk(x, t, hatch_open=HATCH_OPEN):
    # from the last line to the first flip board: the hatch straight ahead or a neighbour, whichever lets them dive first
    best = None
    for i, hx in enumerate(HATCH_X):
        if abs(hx - x) <= 4.0 + 1e-6:
            d = math.hypot(hx - x, COUNTER_Z - TAKE_OFF - LINES_Z[-1])
            a = t + d / RUN
            s = next_dive(i, a, hatch_open)
            if best is None or s < best[0]:
                best = (s, hx, d, a)
    s, hx, d, a = best
    on = flat((hx, COUNTER_Z + 1.5), (BOARDS[0][1], BOARDS[0][2]))
    return {"h_time": s + DIVE_THRU + DIVE_UP + on / RUN - t, "h_run": d + on, "h_wait": s - a, "hatch": hx}


def front_walks(step=STEP, hatch_open=HATCH_OPEN):
    rng = random.Random(1111)
    walks = []
    for _ in range(WALKS):
        w = queue_walk(rng, step)
        w.update(hatch_walk(w["x"], w["t"], hatch_open))
        walks.append(w)
    out = {k: mean([w[k] for w in walks]) for k in ("q_time", "q_path", "q_wait", "risk", "h_time", "h_run", "h_wait")}
    qs = sorted(w["q_time"] for w in walks)
    out["q_p90"] = qs[int(0.9 * len(qs))]
    target = mean([w["q_time"] + w["h_time"] for w in walks])
    out["sample"] = min(walks, key=lambda w: abs(w["q_time"] + w["h_time"] - target) + 0.001 * abs(w["hatch"]))
    return out


FRONT = front_walks()
HATCH_P = miss(HATCH_OPEN - DIVE_THRU)
HATCH_COST = HATCH_KNOCK + 1.0 + FRONT["h_wait"]      # thrown out, a step back, the next good opening
# the same section with the device proposal's click (4 s) and hatch window (1.5 s); MID changes the click only, so
# what the click does (also to where the last line leaves you) and what the hatch does are counted apart
FRONT_BEFORE = front_walks(STEP_BEFORE, HATCH_BEFORE)
FRONT_MID = front_walks(STEP, HATCH_BEFORE)
HATCH_P_BEFORE = miss(HATCH_BEFORE - DIVE_THRU)

# ---------------------------------------------------------------- checkpoints (name, x, y, z)
CHECKPOINTS = [
    ("입구", 0.0, YARD_Y, 1.0),
    ("접수실 (쪽문 안)", 0.0, YARD_Y, 33.0),
    ("등록 다락 (다락 판이 내려놓는 곳)", 28.5, LOFT_Y, 57.0),
    ("필경청 다락 (회랑 문 앞)", 6.0, UPPER_Y, 85.5),
    ("턱 (문서 우물)", 6.0, BENCH_Y, 97.0),
    ("창턱", 24.0, SILL_Y, 95.5),
    ("국왕의 방", 20.0, KING_Y, 106.5),
]
FALLS = (
    ("⑤ 대신 회랑 · 두루마리", "난간 너머 어전 회의실(어둠, 바닥 0)로 — 8 m 규칙", 3, REEL_COST),
    ("⑥ 턱의 디딤판 · 바구니", "우물로 — 8 m 규칙", 4, BASKET_COST),
    ("⑥ 창턱의 디딤판 · 바구니", "우물로 — 8 m 규칙", 5, BASKET_COST),
)

# ---------------------------------------------------------------- the way (x, y, z, label, how): the walked sample's gates
S_GATES, S_HATCH = FRONT["sample"]["gates"], FRONT["sample"]["hatch"]
WAY = [(0.0, YARD_Y, 0.0, "입구", "run"), (0.0, YARD_Y, 3.0, "", "run")]
WAY += [(gx, YARD_Y, lz, "순번 띠 기둥" if k == 0 else "", "gate") for k, (gx, lz) in enumerate(zip(S_GATES, LINES_Z))]
WAY += [(S_HATCH, YARD_Y, COUNTER_Z - TAKE_OFF, "창구", "run"), (S_HATCH, YARD_Y, COUNTER_Z + 1.5, "", "dive")]
for name, bx, bz, fwd, land in BOARDS:
    WAY += [(bx, YARD_Y, bz, name, "run"), (land[0], land[1], land[2], "등록 다락" if land[1] > 0 else "", "fling")]
WAY += [(p[0], LOFT_Y, p[1], "필경청" if k == 1 else "", "run") for k, p in enumerate(LOFT_PATH[1:])]
WAY += [(9.0, UPPER_Y, LOFT_WALL[2] + 0.63, "필경청 다락", "climb"), (2.0, UPPER_Y, 85.5, "", "run"),
        (-2.0, UPPER_Y, 86.0, "대신 회랑", "run"), (-2.0, UPPER_Y, REEL_Z - 1.2, "두루마리", "run"),
        (-2.0, BENCH_Y, REEL_Z + 0.8, "대신석", "ride"), (6.0, BENCH_Y, 97.5, "턱", "run"),
        (11.0, BENCH_Y, 96.0, "디딤판", "run"), (21.5, SILL_Y, 95.5, "창턱", "basket"),
        (25.0, SILL_Y, 100.0, "", "run"), (25.0, KING_Y, 104.6, "국왕의 방", "basket"),
        (14.0, KING_Y, 109.0, "", "run"), (EXIT[0], EXIT[1], EXIT[2], "출구", "run")]
I_HATCH = 2 + len(LINES_Z)                      # the take-off point before the counter
I_BOARD = I_HATCH + 2                           # the first flip board
I_LOFT = I_BOARD + 2 * len(BOARDS) - 1          # the landing on the registry loft
I_WALL = I_LOFT + len(LOFT_PATH) - 1            # the wall foot
I_TOP = I_WALL + 1                              # on the scriptorium loft
I_REEL = I_TOP + 3                              # under the scrolls
I_BENCH = I_REEL + 1
I_LEDGE = I_BENCH + 1
I_PLANK = I_LEDGE + 1
I_SILL = I_PLANK + 1
I_KING = I_SILL + 2
BEAT_AT = {"①": (2, 3, 0.4), "②": (I_HATCH, I_HATCH + 1, 0.5), "③": (I_BOARD + 2, I_BOARD + 3, 0.0),
           "④": (I_LOFT + 2, I_LOFT + 3, 0.5), "⑤": (I_REEL, I_BENCH, 0.5), "⑥": (I_PLANK, I_SILL, 0.5),
           "⑦": (I_KING, I_KING + 1, 0.5)}


def seg(a, b):
    f = math.hypot(b[0] - a[0], b[2] - a[2])
    return f, math.hypot(f, b[1] - a[1])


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
    d = sum(seg(p, q)[1] for p, q in zip(WAY[:i], WAY[1:i + 1])) + f * seg(a, b)[1]
    return lerp(a[0], b[0], f), lerp(a[1], b[1], f), lerp(a[2], b[2], f), d


# ---------------------------------------------------------------- stamina (climbing drains 1 a second while moving)
PITCHES = (
    ("④ 필경청 다락 벽 (잉크를 피한 줄)", UPPER_Y - LOFT_Y),
    ("③ 재분류 통에서 나오기", BIN_DEPTH),
)


def cost(metres):
    return metres / CLIMB_UP / STAMINA


# ---------------------------------------------------------------- the time budget (the grand stair hall's way of counting)
# (name, way metres, run s, fixed s (flings, rides, climbs, dives), wait, fail, read). move = run + fixed.
INK_PATH = sum(flat(a, b) for a, b in zip(LOFT_PATH, LOFT_PATH[1:]))
TO_GALLERY = leg(I_TOP, I_REEL)
TO_LEDGE = leg(I_BENCH, I_LEDGE)
WELL_WALKS = (leg(I_LEDGE, I_PLANK), leg(I_SILL, I_SILL + 1))
LAST_RUN = leg(I_KING, len(WAY) - 1)
ROWS_ = (
    ("① 순번 띠 기둥 (입구 → 여섯째 줄)", FRONT["q_path"], FRONT["q_path"] / RUN, 0.0, FRONT["q_wait"],
     FRONT["risk"] * BELT_COST, READ),
    ("② 창구 쪽문 (→ 첫째 판)", FRONT["h_run"] + TAKE_OFF + 1.5, FRONT["h_run"] / RUN, DIVE_THRU + DIVE_UP,
     FRONT["h_wait"], HATCH_P * HATCH_COST, READ),
    ("③ 분류 튕김판 (판 셋 → 등록 다락)", sum(LANE_RUNS) + sum(FLING_M), sum(LANE_RUNS) / RUN, sum(FLINGS),
     len(BOARDS) * FLIP_WAIT, len(BOARDS) * FLIP_P * FLIP_COST, READ),
    ("④ 잉크 수레 (필경청 → 다락 벽 위)", INK_PATH, INK_PATH / RUN, CLIMB_T, WALL_WAIT, SLIP_LOSS + SPLASH_P * SPLASH_COST, READ),
    ("④→⑤ 필경청 다락 → 대신 회랑", TO_GALLERY, TO_GALLERY / RUN, 0.0, 0.0, 0.0, 0.0),
    ("⑤ 두루마리 감개 (회랑 → 대신석)", 0.0, 0.0, REEL_UP + TOP_OUT, REEL_WAIT, REEL_P * REEL_COST, READ),
    ("⑤→⑥ 대신석 → 턱", TO_LEDGE, TO_LEDGE / RUN, 0.0, 0.0, 0.0, 0.0),
    ("⑥ 문서 우물 (다 드러난 뒤)", sum(WELL_WALKS) + leg(I_PLANK, I_SILL) + leg(I_SILL + 1, I_KING), sum(WELL_WALKS) / RUN,
     len(BASKETS) * RIDE_S, len(BASKETS) * (BOARD_S + KNOWN_WAIT), 0.0, 2 * READ),
    ("⑦ 국왕의 방 → 출구", LAST_RUN, LAST_RUN / RUN, 0.0, 0.0, 0.0, 0.0),
)
BUDGET = tuple((r[0], r[1], r[2] + r[3], r[4], r[5], r[6]) for r in ROWS_)


def row_total(row):
    return row[2] + row[3] + row[4] + row[5]


def budget_total():
    return sum(row_total(r) for r in BUDGET)


# ---------------------------------------------------------------- flow model (the fun check)
# Players come in spread over ENTRY_SPREAD s, each with a run factor (x0.9 - 1.1) and a device factor (x0.6 - 1.4);
# every row before the well takes run x run factor + fixed + device part x device factor x 0.7 - 1.3. At the well a
# basket only goes up with someone in it: BOARD_S after the first one steps in (whoever steps in meanwhile goes too,
# BASKET_LOAD at most), back at its plank BASKET_CYCLE s after that first step. The right basket of each place is
# seeded per round; a wrong basket is known to all once its rider reaches the top, the right one likewise.
# hidden=False is the same well with nothing hidden, to see what the hidden answer itself does. The queues at the flip
# boards (BOARD_HOLD a snap) are not in it - the 1.12 crowd factor stands for them.
ENTRY_SPREAD, ROUNDS = 25.0, 300
FLOW_BEATS = tuple((r[2], r[3], r[4] + r[5] + r[6]) for r in ROWS_[:7])
WELL_WALK = (WELL_WALKS[0] / RUN, WELL_WALKS[1] / RUN)
LAST_S = (LAST_RUN / RUN, 0.0)


def flow_sim(n, hidden=True, rounds=ROUNDS, seed=1111, load=BASKET_LOAD, cycle=BASKET_CYCLE):
    rng = random.Random(seed + n + (0 if hidden else 7))
    out = {"time": [], "span_in": [], "span_out": [], "kept": 0, "wait": [], "wrong": []}
    for _ in range(rounds):
        entry = sorted([0.0] + [rng.uniform(0, ENTRY_SPREAD) for _ in range(n - 1)])
        t_at = []
        for i in range(n):
            s, d = rng.uniform(0.9, 1.1), rng.uniform(0.6, 1.4)
            t = entry[i]
            for run, fixed, device in FLOW_BEATS:
                t += run * s + fixed + device * d * rng.uniform(0.7, 1.3)
            t_at.append((t + WELL_WALK[0] * s, i, s))
        wrongs = [0] * n
        for k, m in enumerate(BASKETS):
            right = rng.randrange(m)
            dep = [-math.inf] * m
            count = [0] * m
            back = [0.0] * m
            wrong_known, right_known = {}, math.inf
            heap = list(t_at)
            heapq.heapify(heap)
            nxt = []
            while heap:
                t, i, s = heapq.heappop(heap)
                if not hidden or right_known <= t:
                    b = right
                else:
                    b = rng.choice([c for c in range(m) if wrong_known.get(c, math.inf) > t])
                if t <= dep[b] and count[b] < load:
                    count[b] += 1
                else:
                    start = max(t, back[b])
                    dep[b], count[b], back[b] = start + BOARD_S, 1, start + cycle
                go = dep[b]
                if b == right:
                    right_known = min(right_known, go + RIDE_S)
                    out["wait"].append(go - t)
                    after = WELL_WALK[1] * s if k == 0 else LAST_S[0] * s + LAST_S[1]
                    nxt.append((go + RIDE_S + after, i, s))
                else:
                    wrong_known[b] = min(wrong_known.get(b, math.inf), go + RIDE_S)
                    wrongs[i] += 1
                    heapq.heappush(heap, (go + BASKET_COST, i, s))
            t_at = nxt
        exit_t = {i: t for t, i, s in t_at}
        times = sorted(exit_t[i] - entry[i] for i in range(n))
        out["time"].append(times[n // 2])
        order = sorted(range(n), key=lambda i: exit_t[i])
        out["span_in"].append(entry[-1] - entry[0])
        out["span_out"].append(exit_t[order[-1]] - exit_t[order[0]])
        out["kept"] += order[0] == 0
        out["wrong"].append(wrongs[0])
    med = lambda v: sorted(v)[len(v) // 2]
    return {"time": med(out["time"]), "span_in": med(out["span_in"]), "span_out": med(out["span_out"]),
            "kept": 100.0 * out["kept"] / rounds, "wait": mean(out["wait"]), "wait_max": max(out["wait"]),
            "lead_wrong": mean(out["wrong"])}


FLOW = {(n, h): flow_sim(n, h) for n in (12, 6) for h in (True, False)}

# ---------------------------------------------------------------- what changed from the device proposal (difficulty)
# Each tightened window against the device proposal's (or, where the proposal had none, an even one), counted on the
# same section: seconds an ordinary runner loses to it. The proposal's own hand count (155 s) was a guess at whole
# beats; this is the same build with the old windows.
def front_cost(f, hatch_p):
    return f["q_time"] + f["risk"] * BELT_COST + f["h_time"] + hatch_p * (HATCH_KNOCK + 1.0 + f["h_wait"])


D_QUEUE = front_cost(FRONT_MID, HATCH_P_BEFORE) - front_cost(FRONT_BEFORE, HATCH_P_BEFORE)
D_HATCH = front_cost(FRONT, HATCH_P) - front_cost(FRONT_MID, HATCH_P_BEFORE)
D_FLIP = len(BOARDS) * (FLIP_P - FLIP_P_BEFORE) * FLIP_COST
INK_BEFORE = ink_numbers(INK_V_BEFORE)
D_INK = INK["loss"] - INK_BEFORE["loss"]
HARDER = (
    ("① 줄", "넷(마당 26 m)", "%s — 마당 %.0f m, 한 줄의 열린 두 문이 서로 떨어져 있다(8 ~ 40 m)" % ("여섯" if len(LINES_Z) == 6 else len(LINES_Z), YARD[3]),
     "길에 든다"),
    ("① 순번판이 넘어가는 박자", "약 4초(근위병이 옮겨 걸었다)", "%.1f초 — 문 하나가 %.0f초 열린다(마지막 줄을 나서는 자리가 더 흩어져 ②의 길도 는다)" % (STEP, 2 * STEP), D_QUEUE),
    ("② 쪽문이 열려 있는 때", "1.5초(늘 서너 개)", "%.1f초(늘 %.1f개쯤)" % (HATCH_OPEN, len(HATCH_X) * HATCH_OPEN / CAM_CYCLE), D_HATCH),
    ("③ 앞으로 튕길 판에 올라탈 수 있는 때", "(서기가 앞을 볼 때)", "%.1f초 / %.1f초(고르게 나누면 %.1f초)" % (
        FLIP_WINDOW, FLIP_CYCLE, FLIP_CYCLE / 2.0), D_FLIP),
    ("④ 잉크 수레가 도는 빠르기", "(사환이 쏟았다)", "초당 %.0f m — 한 바퀴 %.0f초(초당 %.0f m면 %.0f초)" % (
        INK_V, INK_CYCLE, INK_V_BEFORE, INK_BEFORE["cycle"]), D_INK),
    ("⑥ 바구니", "넷 · 셋, 틀리면 8초, 넷까지, 10초", "그대로 — 고르신 따라붙는 구간", 0.0),
)
D_ALL = sum(h[3] for h in HARDER if not isinstance(h[3], str))


# ---------------------------------------------------------------- the printed tables
def report():
    L = []
    p = L.append
    total, level = way_length()
    t = budget_total()
    p("## numbers (kings_cabinet_layout.py)\n")
    p("- 길 %.0f m(평면 %.0f m), 입구 (0, 0, 0) → 출구 (%.0f, %.0f, %.0f), 구간 %.0f × %.0f m, 천장 %.0f m(청원 마당은 하늘)" % (
        total, level, EXIT[0], EXIT[1], EXIT[2], ROOM[1] - ROOM[0], ROOM[3] - ROOM[2], CEILING))
    p("- 층(청원 마당 0): 등록 다락 · 필경청 %.1f · 필경청 다락 · 대신 회랑 %.1f · 대신석 · 턱 %.1f · 창턱 %.1f · 국왕의 방 %.1f m" % (
        LOFT_Y, UPPER_Y, BENCH_Y, SILL_Y, KING_Y))
    p("- ① 걸어 본 %d번(씨앗 1111): 입구 → 여섯째 줄 평균 %.1f초(열에 아홉은 %.1f초 안), 달린 길 %.1f m, 문 앞에서 기다림 %.1f초" % (
        WALKS, FRONT["q_time"], FRONT["q_p90"], FRONT["q_path"], FRONT["q_wait"]))
    p("- ② 여섯째 줄 → 첫째 판 평균 %.1f초, 달린 길 %.1f m, 쪽문 앞 기다림 %.1f초; 그린 길의 보기: 줄의 문 x %s, 쪽문 x %.0f" % (
        FRONT["h_time"], FRONT["h_run"], FRONT["h_wait"], " · ".join("%.0f" % g for g in S_GATES), S_HATCH))
    p("- ③ 튕김판: 앞으로 튕기기를 기다림 평균 %.2f초, 날아가는 시간 %s초, 뒤로 튕겨 통에서 나와 판에 오기까지 %.1f초 → 잃는 값 %.1f초" % (
        FLIP_WAIT, " · ".join("%.2f" % f for f in FLINGS), FLIP_RETURN, FLIP_COST))
    p("- ④ 잉크 수레: 레일 %.1f m, 한 바퀴 %.1f초; 젖어 있는 때 — 동쪽 통로 모퉁이 %.0f %% · 서쪽 모퉁이 %.0f %% · 벽 밑 %.0f %%; 벽 한 줄 %.2f초, 튀는 데 걸리는 확률 %.1f %%" % (
        INK_LEN, INK_CYCLE, 100 * SLICK[0], 100 * SLICK[1], 100 * SLICK[2], CLIMB_T, 100 * SPLASH_P))
    p("- ⑤ 두루마리: 막대를 잡을 수 있는 때 한 바퀴의 %.1f ~ %.1f초(%.1f초), 아래 닿아서 대신석까지 평균 %.1f초(그 가운데 감겨 오르는 %.1f초)" % (
        GRAB[0], GRAB[1], GRAB[1] - GRAB[0], REEL_TIME, REEL_UP))
    p("")
    p("| 장치 | 무엇이 움직이나 | 주기 · 창 | 예고 | 한 번 실패한 값 |")
    p("| --- | --- | --- | --- | --- |")
    p("| ① 순번 띠 기둥 — 줄 %d(기둥 2 m마다, 띠 0.5 · 1.0 m) | 순번판과 바닥 홈 속 축, 기둥 속 띠 감개 | %.1f초마다 줄마다 문 하나가 닫히고 하나가 열린다(한 줄에 열린 문 둘, 문 하나 %.0f초) | 열릴 문 기둥에 초록 깃발 · 닫힐 문에 빨간 깃발 %.1f초 전, 딸깍 · 종 | 닫히는 띠에 걸려 밀려남 약 %.1f초 |" % (
        len(LINES_Z), STEP, 2 * STEP, FLAG_WARN, BELT_COST))
    p("| ② 창구 쪽문 %d(%.0f × %.0f m, 문턱 %.1f m) | 처마 밑 캠 축과 막대 | 축이 %.1f초에 한 바퀴, 쪽문마다 %.1f초 열림(쓸 수 있는 건 앞 %.2f초) | 캠의 돌기 · 막대가 떨어지는 '쿵' | 떨어지는 쪽문에 밀려 나옴 약 %.1f초 |" % (
        len(HATCH_X), HATCH_W, HATCH_H, HATCH_SILL, CAM_CYCLE, HATCH_OPEN, HATCH_OPEN - DIVE_THRU, HATCH_COST))
    p("| ③ 분류 튕김판 %d(돌판 %.0f m, 판 %.0f × %.1f m) | 돌판의 용수철 판과 천장 축의 사슬 | %.1f초마다: 앞으로 돌기 %.1f · 앞 %.1f · 튕김 · 뒤로 돌기 %.1f · 뒤 %.1f · 튕김 | 판 끝의 초록 화살표 · 빨간 '재분류', 걸쇠 소리 | 재분류 통으로 — 약 %.0f초 |" % (
        len(BOARDS), TURNTABLE_D, BOARD_SIZE[0], BOARD_SIZE[1], FLIP_CYCLE, FLIP_TURN, FLIP_FWD, FLIP_TURN, FLIP_BACK, FLIP_COST))
    p("| ④ 잉크 수레(레일 %.0f m) · 압지 판 | 천장 레일의 잉크 수레, 벽 위 레일의 압지 판 | 수레 초당 %.0f m, 한 바퀴 %.0f초(끝마다 %.1f초 섬), 젖은 바닥 %.0f초 · 벽 %d줄 가운데 %d줄에 튀고 압지가 한 줄에 %.1f초 | 레일 위를 오는 수레, 출렁이는 소리 | 미끄러져 지나침 약 %.1f초 · 오르다 튀면 약 %.0f초 |" % (
        INK_LEN, INK_V, INK_CYCLE, INK_PAUSE, INK_DRY, WALL_COLS, SPLASH_COLS, BLOT_COL, SLIP_COST, SPLASH_COST))
    p("| ⑤ 두루마리 감개 %d | 대신석 난간의 태엽 감개 | 하나가 %.1f초마다: 풀려 내려옴 %.1f · 아래 %.1f · 감겨 오름 %.1f · 위 %.1f, 셋이 %.1f초씩 엇갈림 | 감개의 태엽 소리, 내려오는 두루마리 | 회의실로 떨어져 회랑 문 앞에서 약 %.0f초 |" % (
        len(REELS_X), REEL_CYCLE, REEL_DOWN, REEL_DWELL, REEL_UP, REEL_HOLD, REEL_CYCLE / len(REELS_X), REEL_COST))
    p("| ⑥ 갈래 도르래: 턱 %d · 창턱 %d | 우물 위 태엽 권양기 · 반려 걸쇠 | 누가 타야 뜬다 — 첫 사람이 타고 %.0f초 뒤(넷까지), %.0f초 뒤 디딤판으로 | 없음 — 줄은 어두운 위에서 엇갈린다. 흔적: 빨간 반려 깃발 · 금빛 결재 판과 끈 | 반려 걸쇠에 엎여 우물로, 약 %.0f초 |" % (
        BASKETS[0], BASKETS[1], BOARD_S, BASKET_CYCLE, BASKET_COST))
    p("")
    p("| 손잡이 | 장치 제안 (12-16) | 설계서 v0.1 | 보통 한 명이 더 쓰는 시간 |")
    p("| --- | --- | --- | --- |")
    for name, before, after, more in HARDER:
        p("| %s | %s | %s | %s |" % (name, before, after,
                                       more if isinstance(more, str) else ("+%.1f초" % more if more > 0.05 else "—")))
    p("| **합** | | | **+%.1f초** (박자 · 창 · 빠르기를 제안대로 두면 %.1f초) |" % (D_ALL, budget_total() - D_ALL))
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
    p("- 보통 한 명 %.1f초(%s), 열두 명 ×%.2f → %.0f초(%s). 장치 제안의 손계산 %.0f초, 대계단 설계 예산 %.0f초, 대연회장 %.0f초, 왕궁 주방 %.0f초." % (
        t, clock(t), CROWD, t * CROWD, clock(t * CROWD), PROPOSAL, STAIR_HALL, BANQUET, KITCHEN))
    p("- 선두 혼자 ⑥에서 잃는 기대 시간 %.1f번 × %.0f초 = %.1f초(구간의 %.0f %%), 한 번도 안 틀릴 확률 %.1f %%." % (
        A_MEAN, BASKET_COST, A_ALONE, 100 * A_ALONE / t, 100 * A_CLEAN))
    p("- 10초 앞선 선두: 나갈 때 기대 격차 %.2f초, 따라잡히는 판 %.0f %%." % (A_GAP, 100 * A_CAUGHT))
    p("")
    p("| 조건 | 가운데 사람 | 폭 들어올 때 → 나갈 때 | 1등 그대로 | 들어올 때 1등의 틀린 바구니 | 바구니 앞 기다림(가장 길 때) |")
    p("| --- | --- | --- | --- | --- | --- |")
    for n in (12, 6):
        for h in (True, False):
            f = FLOW[(n, h)]
            p("| %d명 %s | %.1f초 | %.1f → %.1f초 | %.0f %% | %s | %.1f초(%.0f초) |" % (
                n, "감춘 정답" if h else "숨긴 것 없음", f["time"], f["span_in"], f["span_out"], f["kept"],
                "%.1f개" % f["lead_wrong"] if h else "—", f["wait"], f["wait_max"]))
    p("")
    p("| 체크포인트 | 자리 (x, y, z) — y는 청원 마당 바닥에서 |")
    p("| --- | --- |")
    for n, (name, x, y, z) in enumerate(CHECKPOINTS):
        p("| %d %s | (%.1f, %.1f, %.1f) |" % (n, name, x, y, z))
    p("")
    p("| 떨어지는 곳 | 어디로 | 돌아오는 체크포인트 | 떨어진 값 |")
    p("| --- | --- | --- | --- |")
    for where, how, cp, value in FALLS:
        p("| %s | %s | %d %s | 약 %.0f초 |" % (where, how, cp, CHECKPOINTS[cp][0], value))
    p("")
    p("seed 1 answer (right basket per place, 0 = south / west):  %s   seed 2: %s" % (basket_answer(1), basket_answer(2)))
    for line in L:
        print(line)
    with open(NUMBERS, "w", encoding="utf-8", newline="\r\n") as f:
        f.write("\n".join(L) + "\n")


# ---------------------------------------------------------------- the drawing
INK, PAPER, PAVE, STONE, FLOOR4, FLOOR8, SLATE, DARK, BLOCK, GARDEN = (
    "#2b2622", "#fbf6ea", "#ede5d3", "#ddd5c4", "#e4cba3", "#cfa977", "#8fa0ad", "#4a4038", "#bdb09a", "#d2dbbb")
RED, GREEN, BLUE, ORANGE, PURPLE, GOLD, INKBLK, VELVET, BRASS = (
    "#c8472f", "#3f8a4e", "#3f6fb5", "#e8853a", "#8a5cc2", "#c9972e", "#2a2540", "#8e2433", "#b8913a")
WINE = "#b0306a"                 # the wrong offices' windows
BEATS = [("①", "순번 띠 기둥", BLUE), ("②", "창구 쪽문", GOLD), ("③", "분류 튕김판", ORANGE), ("④", "잉크 수레", INKBLK),
         ("⑤", "두루마리 감개", PURPLE), ("⑥", "문서 우물 — 갈래 도르래(따라붙는 구간)", RED), ("⑦", "국왕의 방", GREEN)]
SNAP = 1.0                       # the clock time the plan shows the gates, hatches and boards at


def esc(s):
    return str(s).replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def draw(path):
    out = []
    W, H = 1600, 1000
    S = 7.0                                          # px a metre on the plan
    PX, PZ = 40.0, 78.0                              # the plan's top-left on the page
    X = lambda x: PX + (x - ROOM[0]) * S
    Z = lambda z: PZ + (ROOM[3] - z) * S

    def text(x, y, s, size=11, fill=INK, bold=False, anchor="start", rotate=None, italic=False):
        extra = ' transform="rotate(%d %.1f %.1f)"' % (rotate, x, y) if rotate else ""
        out.append('<text x="%.1f" y="%.1f" font-size="%s" fill="%s"%s%s text-anchor="%s"%s>%s</text>' % (
            x, y, size, fill, ' font-weight="bold"' if bold else "", ' font-style="italic"' if italic else "",
            anchor, extra, esc(s)))

    def box(x, y, w, h, fill, stroke=INK, sw=0.8, dash=None, opacity=None, rx=0):
        out.append('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" rx="%s" fill="%s" stroke="%s" stroke-width="%s"%s%s/>' % (
            x, y, w, h, rx, fill, stroke, sw, ' stroke-dasharray="%s"' % dash if dash else "",
            ' fill-opacity="%s"' % opacity if opacity is not None else ""))

    def rect(r, fill, stroke=INK, sw=0.8, dash=None, opacity=None):
        x0, x1, z0, z1 = r
        box(X(x0), Z(z1), (x1 - x0) * S, (z1 - z0) * S, fill, stroke, sw, dash, opacity)

    def line(x1, y1, x2, y2, stroke=INK, sw=1.0, dash=None, arrow=False, cap=None):
        out.append('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="%s"%s%s%s/>' % (
            x1, y1, x2, y2, stroke, sw, ' stroke-dasharray="%s"' % dash if dash else "",
            ' marker-end="url(#ar)"' if arrow else "", ' stroke-linecap="%s"' % cap if cap else ""))

    def circle(x, y, r, fill, stroke=INK, sw=1.0):
        out.append('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="%s" stroke="%s" stroke-width="%s"/>' % (x, y, r, fill, stroke, sw))

    def poly(pts, fill, stroke=INK, sw=0.8):
        out.append('<polygon points="%s" fill="%s" stroke="%s" stroke-width="%s"/>' % (
            " ".join("%.1f,%.1f" % q for q in pts), fill, stroke, sw))

    def diamond(x, y, r=5):
        poly([(x, y - r), (x + r, y), (x, y + r), (x - r, y)], GREEN, "#ffffff", 1.0)

    t = budget_total()
    total, level = way_length()
    text(40, 34, "3-3 국왕 집무실 — 설계 v0.1 (R1111): 위에서 본 배치 · 길을 따라 본 높이 · 시간 예산", 22, INK, True)
    text(40, 56, "설계를 그린 것이지 게임 화면이 아니다 · 손계산 · 사람이 달려 본 적 없음 · 숫자는 kings_cabinet_layout.py 한 곳에 · "
                 "높이는 청원 마당 바닥에서 · 기물은 나오지 않는다 — 집무실의 기계가 움직인다", 12, "#6a5f52")

    # ---- the plan: floors first
    rect(ROOM, "#f4efe2", INK, 1.6)
    rect(YARD, PAVE, INK, 0.8)
    for g in GARDENS:
        rect(g, GARDEN, "#7d8a64", 0.8)
        text(X((g[0] + g[1]) / 2), Z(13.0), "정원 (철책)", 10, "#55603f", False, "middle")
    rect(HALL, STONE, INK, 0.8)
    for r in COUNTER_SIDES:
        rect(r, BLOCK, INK, 0.8)
    rect(ARCHIVE, BLOCK, INK, 0.8)
    text(X(-32), Z(46), "문서고", 10, "#5b5040", False, "middle")
    text(X(-32), Z(43.5), "(막음)", 9, "#5b5040", False, "middle")
    rect(REG_LOFT, FLOOR4, INK, 1.0)
    rect(SCRIPTORIUM, FLOOR4, INK, 1.0)
    for r in DESKS:
        rect(r, BLOCK, INK, 0.8)
    for zz in range(62, 74, 3):                      # the desks' partitions
        line(X(DESKS[0][0] + 1), Z(zz), X(DESKS[0][1] - 1), Z(zz), "#8a7c66", 0.8)
    text(X(18.5), Z(67.4), "필경사 책상 줄 — 칸막이 2.5 m, 못 넘는다", 9.5, "#4d4334", False, "middle")
    text(X(30), Z(86.0), "인쇄기 · 서가 (막음)", 9.5, "#4d4334", False, "middle")
    rect(COUNCIL, DARK, INK, 1.0)
    rect(COUNCIL_TABLE, "#5d5147", "#2b2622", 0.8)
    text(X(-15), Z(66.5), "어전 회의실 — 어둠, 바닥 0 m", 10, "#e9dfcf", True, "middle")
    text(X(-15), Z(64.2), "떨어지면 8 m 규칙", 9, "#e9dfcf", False, "middle")
    text(X(-15), Z(83), "회의 탁자", 9, "#cfc3b2", False, "middle")
    rect(MINISTERS_ROOM, BLOCK, INK, 0.8)
    text(X(-34), Z(86), "대신 방", 10, "#5b5040", False, "middle")
    text(X(-34), Z(83.5), "(막음)", 9, "#5b5040", False, "middle")
    rect(PARTITION, "#6b5f52", INK, 0.8)
    rect(DOOR, FLOOR8, INK, 0.8)
    rect(WELL, "#3a322c", INK, 1.0)
    text(X(15.5), Z(89.4), "문서 우물 — 바닥 0 m(빈 속)", 9.5, "#e9dfcf", True, "middle")
    for r in SECRETARY:
        rect(r, BLOCK, INK, 0.8)
    text(X(35), Z(99), "비서실", 10, "#5b5040", False, "middle")
    text(X(35), Z(96.5), "(막음)", 9, "#5b5040", False, "middle")
    rect(SCRIPT_LOFT, FLOOR8, INK, 1.0)
    rect(GALLERY, FLOOR8, INK, 1.0)
    line(X(GALLERY[0]), Z(GALLERY[2]), X(GALLERY[0]), Z(GALLERY[3]), "#e9dfcf", 1.6, "3,2")
    rect(BENCH, FLOOR8, INK, 1.0)
    rect(LEDGE, FLOOR8, INK, 1.0)
    rect(SILL, FLOOR8, INK, 1.0)
    rect(KINGS_ROOM, FLOOR4, INK, 1.2)

    # ---- ① the belt queue at SNAP: posts, belts, gates (open green)
    for k, lz in enumerate(LINES_Z):
        opened = gates_open(k, SNAP)
        line(X(QUEUE_X[0]), Z(lz), X(QUEUE_X[1]), Z(lz), VELVET, 2.2)
        for gx in GATES_X[k]:
            if gx in opened:
                box(X(gx - GATE_W / 2), Z(lz) - 3, GATE_W * S, 6, PAVE, PAVE, 0)
                box(X(gx - GATE_W / 2), Z(lz) - 3, GATE_W * S, 6, "none", GREEN, 1.4)
            else:
                line(X(gx - GATE_W / 2), Z(lz) - 3, X(gx - GATE_W / 2), Z(lz) + 3, "#5a4a3c", 0.6)
                line(X(gx + GATE_W / 2), Z(lz) - 3, X(gx + GATE_W / 2), Z(lz) + 3, "#5a4a3c", 0.6)
        for xx in range(int(QUEUE_X[0]), int(QUEUE_X[1]) + 1, 2):
            circle(X(xx), Z(lz), 1.4, BRASS, "#5a4a3c", 0.4)
    for gx in (QUEUE_X[0], QUEUE_X[1]):
        line(X(gx), Z(0.0), X(gx), Z(COUNTER_Z), "#4d5a3a", 1.6)
    text(X(-23.5), Z(LINES_Z[0]) + 12, "벨벳 띠 0.5 · 1.0 m —", 9, VELVET)
    text(X(-23.5), Z(LINES_Z[0]) + 23, "넘지도 밑으로 빠지지도 못한다", 9, VELVET)
    text(X(23.5), Z(LINES_Z[-1] - 2.0), "초록 = 지금 열린 문(줄마다 둘)", 9, GREEN, False, "end")

    # ---- ② the counter: wall, hatches, cam shaft, number board
    rect(COUNTER, "#5a4a3c", INK, 0.6)
    for i, hx in enumerate(HATCH_X):
        up = hatch_open(i, SNAP)
        box(X(hx - HATCH_W / 2), Z(COUNTER_Z + 0.4) - 1, HATCH_W * S, 4.6, GOLD if up else "#e9dcc2", INK, 0.6)
    line(X(-24), Z(COUNTER_Z) - 8, X(24), Z(COUNTER_Z) - 8, "#6a5f52", 1.0, "6,3")
    text(X(-23.6), Z(COUNTER_Z + 3.2), "처마 밑 캠 축 —", 9, "#5a4a3c")
    text(X(-23.6), Z(COUNTER_Z + 1.6), "쪽문 열둘을 차례로 든다", 9, "#5a4a3c")
    box(X(8.0), Z(COUNTER_Z - 1.7), 5.0 * S, 1.4 * S, "#f6efe0", INK, 0.8)     # the number board, over the counter
    text(X(10.5), Z(COUNTER_Z - 1.7) + 7.5, "순번판", 8.5, INK, True, "middle")
    text(X(23.6), Z(COUNTER_Z) - 11, "금빛 = 지금 열린 쪽문", 9, "#8a6a1e", False, "end")
    text(X(-8.0), Z(35.0), "접수실 (창구 안)", 10, "#6a5f52", False, "middle")

    # ---- ③ the sorting hall: rows, sacks, boards, bins
    for z0, z1 in ROWS:
        rect((HALL[0], HALL[1], z0, z1), SLATE, INK, 0.8)
        text(X(-1), Z((z0 + z1) / 2) + 3.5, "분류대 + 서류 칸 3 m — 못 잡는다", 9, "#22303a", False, "middle")
    for r in SACKS:
        rect(r, BLOCK, INK, 0.6)
    text(X(-22.5), Z(41.6), "자루", 8.5, "#5b5040", False, "middle")
    text(X(19), Z(42.6), "우편 자루 더미", 8.5, "#5b5040", False, "middle")
    for k, (name, bx, bz, fwd, land) in enumerate(BOARDS):
        circle(X(bx), Z(bz), TURNTABLE_D / 2 * S, "#efe2c4", INK, 1.0)
        line(X(bx), Z(bz), X(bx + fwd[0] * 2.6), Z(bz + fwd[1] * 2.6), GREEN, 2.0, None, True)
        bin_r = (bx - 3.6, bx - 1.6, bz - 1.2, bz + 1.2) if fwd[1] == 0 else (bx - 1.2, bx + 1.2, bz - 3.6, bz - 1.6)
        rect(bin_r, "#e7b2a5", RED, 0.8)
        out.append('<path d="M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" fill="none" stroke="%s" stroke-width="1.2" stroke-dasharray="4,2"/>' % (
            X(bx), Z(bz), (X(bx) + X(land[0])) / 2 + (10 if fwd[1] else 0), (Z(bz) + Z(land[2])) / 2 - (0 if fwd[1] else 14),
            X(land[0]), Z(land[2]), PURPLE))
        if fwd[1] == 0:
            text(X(bx), Z(bz) + 24, name, 9, "#7a4a1c", True, "middle")
        else:
            text(X(bx) + 14, Z(bz) + 4, name, 9, "#7a4a1c", True)

    # ---- the registry loft and the loft board's landing
    text(X(32), Z(46), "등록 다락 4.4 m", 10, "#5a3d1c", True, "middle")
    text(X(32), Z(43.6), "서쪽 면은 못 잡는다", 9, "#5a3d1c", False, "middle")
    line(X(REG_LOFT[0]), Z(REG_LOFT[2]), X(REG_LOFT[0]), Z(REG_LOFT[3]), SLATE, 3.0)

    # ---- ④ the scriptorium: rail, cart, wet floor, loft wall, blotter
    text(X(37.5), Z(66), "필경청 4.4 m", 10, "#5a3d1c", True, "middle", rotate=-90)
    rail = [(X(a[0]), Z(a[1])) for a in INK_RAIL]
    out.append('<polyline points="%s" fill="none" stroke="%s" stroke-width="1.4" stroke-dasharray="7,3"/>' % (
        " ".join("%.1f,%.1f" % q for q in rail), INKBLK))
    for p_ in INK_TURNS:
        out.append('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="%s" fill-opacity="0.85"/>' % (
            X(p_[0]), Z(p_[1]), 2.6 * S, 1.5 * S, INKBLK))
    out.append('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="%s" fill-opacity="0.75"/>' % (
        X(22.0), Z(76.0), 4.5 * S, 1.2 * S, INKBLK))
    s_c = ink_cart(SNAP + 6.0)
    acc, cx, cz = 0.0, INK_RAIL[0][0], INK_RAIL[0][1]
    for a, b in zip(INK_RAIL, INK_RAIL[1:]):
        L_ = flat(a, b)
        if acc + L_ >= s_c:
            k = (s_c - acc) / L_
            cx, cz = lerp(a[0], b[0], k), lerp(a[1], b[1], k)
            break
        acc += L_
    box(X(cx) - 9, Z(cz) - 6, 18, 12, "#5b4b6e", INK, 1.0, None, None, 2)
    text(X(cx), Z(cz) + 17, "잉크 수레(천장 레일)", 9, INKBLK, True, "middle")
    text(X(INK_RAIL[0][0]) + 2, Z(INK_RAIL[0][1]) + 14, "잉크 탱크", 8.5, INKBLK, False, "middle")
    line(X(LOFT_WALL[0]), Z(LOFT_WALL[2]), X(LOFT_WALL[1]), Z(LOFT_WALL[2]), ORANGE, 4.0)
    for c in range(WALL_COLS + 1):
        xx = LOFT_WALL[0] + c * (LOFT_WALL[1] - LOFT_WALL[0]) / WALL_COLS
        line(X(xx), Z(LOFT_WALL[2]) - 3, X(xx), Z(LOFT_WALL[2]) + 3, INK, 0.6)
    for c in (1, 2, 3, 4):                           # the inked columns just after a splash
        xx = LOFT_WALL[0] + (c + 0.5) * (LOFT_WALL[1] - LOFT_WALL[0]) / WALL_COLS
        circle(X(xx), Z(LOFT_WALL[2]) + 1, 3.2, INKBLK, INKBLK, 0.4)
    text(X(12.4), Z(86.6), "필경청 다락", 9.5, "#4a2f12", True, "middle")
    text(X(12.4), Z(84.9), "8.8 m", 9.5, "#4a2f12", True, "middle")
    text(X(16.6), Z(82.9), "← 다락 벽: 잡는 면", 9, "#9a4a12", True)
    text(X(16.6), Z(81.0), "튄 줄은 못 잡는다 · 압지가 닦는다", 9, "#9a4a12")

    # ---- ⑤ the gallery, the reels, the bench
    text(X(-0.3), Z(91.0), "대신 회랑 8.8 m", 9, "#4a2f12", True, "middle", rotate=-90)
    for i, rx in enumerate(REELS_X):
        circle(X(rx), Z(REEL_Z), 3.4, PURPLE, INK, 0.6)
    text(X(-4.6), Z(99.3), "두루마리 감개 셋", 9, PURPLE, True, "end")
    text(X(-4.6), Z(103.5), "대신석 13.2 m", 10, "#4a2f12", True, "end")
    text(X(-4.6), Z(86.0), "난간 0.6 m", 8.5, "#e9dfcf", False, "end")

    # ---- ⑥ the well: ledge, planks, baskets, sill, wrong windows
    text(X(6.5), Z(LEDGE[3]) - 4, "턱 13.2", 9, "#4a2f12", True, "middle")
    for px, pz in LEDGE_PLANKS:
        box(X(px), Z(pz + PLANK_W / 2), PLANK_L * S, PLANK_W * S, "#e2c79d", INK, 0.6)
        circle(X(px + PLANK_L + 0.8), Z(pz), 4.6, "#c9a2e6", PURPLE, 1.0)
    for px, pz in SILL_PLANKS:
        box(X(px - PLANK_W / 2), Z(pz + PLANK_L), PLANK_W * S, PLANK_L * S, "#e2c79d", INK, 0.6)
        circle(X(px), Z(pz + PLANK_L + 0.8), 4.6, "#c9a2e6", PURPLE, 1.0)
    text(X(25), Z(SILL[2]) + 13, "창턱 17.6", 9, "#4a2f12", True, "middle")
    for wx, wz in WRONG_1 + WRONG_2:
        box(X(wx) - 4, Z(wz) - 2.5, 8, 5, WINE, INK, 0.4)
    text(X(16.6), Z(102.2), "바구니 넷 · 셋", 9, "#e9dfcf", True, "middle")
    text(X(31.4), Z(110.4), "국왕의 방 22 m", 10, "#4a2f12", True, "end")
    text(X(31.4), Z(108.6), "장치 없음 · 결재 도장 기계", 9, "#4a2f12", False, "end")

    # ---- the way, beats, checkpoints
    pts = " ".join("%.1f,%.1f" % (X(w[0]), Z(w[2])) for w in WAY)
    out.append('<polyline points="%s" fill="none" stroke="%s" stroke-width="2.6" stroke-linejoin="round"/>' % (pts, RED))
    for code, name, col in BEATS:
        bx, by, bz, dd = beat_point(code)
        circle(X(bx), Z(bz), 9, "#ffffff", col, 2.0)
        text(X(bx), Z(bz) + 4, code, 11, col, True, "middle")
    for n, (name, x, y, z) in enumerate(CHECKPOINTS):
        diamond(X(x), Z(z), 5.5)
    text(X(0), Z(0) + 16, "입구 (0, 0, 0)", 10, INK, True, "middle")
    text(X(EXIT[0]), Z(EXIT[2]) - 6, "출구 (%.0f, %.0f, %.0f) — 북쪽" % EXIT, 10, INK, True, "middle")
    line(X(36), Z(6), X(36), Z(14), INK, 1.6, None, True)
    text(X(36), Z(4.2), "북", 10, INK, True, "middle")
    line(X(-38), Z(-2.6), X(-28), Z(-2.6), INK, 2.0)
    text(X(-33), Z(-2.6) + 13, "10 m", 9, INK, False, "middle")

    # ---- legends (right)
    LX = X(ROOM[1]) + 44
    text(LX, 96, "비트", 15, INK, True)
    for n, (code, name, col) in enumerate(BEATS):
        y = 120 + n * 22
        circle(LX + 10, y - 4, 9, "#ffffff", col, 2.0)
        text(LX + 10, y, code, 11, col, True, "middle")
        text(LX + 28, y, name, 12, INK)
    ly = 120 + len(BEATS) * 22 + 12
    legend = ((RED, "길 (한 줄)"), (GREEN, "체크포인트 0 ~ %d" % (len(CHECKPOINTS) - 1)), (SLATE, "못 잡는 면 — 분류대의 서류 칸, 등록 다락의 서쪽 면"),
              (ORANGE, "잡고 오르는 벽 — 필경청 다락 벽(4.4 m)"), (PURPLE, "실어 가는 것 — 튕김판의 날아감, 두루마리, 바구니"), ("#e7b2a5", "재분류 통 — 튕김판 뒤, 뒤로 튕기면 여기로"),
              (WINE, "엉뚱한 부서 창 — 반려 걸쇠가 바구니를 엎는다"),
              (INKBLK, "젖은 잉크(미끌미끌) · 잉크 수레 레일"), ("#3a322c", "빈 곳 · 어둠 — 떨어지면 8 m 규칙"), (BLOCK, "막음(그 방의 물건으로)"))
    for n, (col, name) in enumerate(legend):
        y = ly + n * 18
        box(LX, y - 11, 22, 13, col, INK, 0.5)
        text(LX + 30, y, name, 11.5, INK)
    sy = ly + len(legend) * 18 + 22
    summary = ("길 %.0f m · 보통 한 명 %.0f초 · 열두 명 %.0f초 (장치 제안 %.0f초)" % (total, t, t * CROWD, PROPOSAL),
               "선두 혼자 ⑥에서 평균 %.0f초를 더 잃는다 (%.0f %%)" % (A_ALONE, 100 * A_ALONE / t),
               "10초 앞선 선두 → 평균 %.1f초, 따라잡히는 판 %.0f %%" % (A_GAP, 100 * A_CAUGHT),
               "흐름 모델 12명 · 가운데 사람 %.0f초, 나갈 때 폭 %.0f초 (숨긴 것 없으면 %.0f초)" % (
                   FLOW[(12, True)]["time"], FLOW[(12, True)]["span_out"], FLOW[(12, False)]["span_out"]),
               "손으로 오르는 곳은 하나(4.4 m: 폰 %.0f %% · 룩 %.0f %%) — 나머지 높이는 기계가 올린다" % (
                   100 * cost(UPPER_Y - LOFT_Y), 100 * cost(UPPER_Y - LOFT_Y) / ROOK))
    for n, s in enumerate(summary):
        text(LX, sy + n * 19, s, 12, INK, n == 0)

    # ---- the height along the way
    HX, HY, HW, HH = LX, sy + len(summary) * 19 + 32, W - LX - 40, 180
    text(HX, HY - 12, "길을 따라 본 높이 (m, 청원 마당 바닥 0)", 14, INK, True)
    box(HX, HY, HW, HH, "#ffffff", "#bdb4a4", 1.0)
    dist = [0.0]
    for a, b in zip(WAY, WAY[1:]):
        dist.append(dist[-1] + seg(a, b)[1])
    dmax = dist[-1]
    hx = lambda d: HX + 34 + d / dmax * (HW - 50)
    hy = lambda y: HY + HH - 26 - y / 24.0 * (HH - 44)
    for yy in (0.0, LOFT_Y, UPPER_Y, BENCH_Y, SILL_Y, KING_Y):
        line(hx(0), hy(yy), hx(dmax), hy(yy), "#ece6da", 0.8)
        text(HX + 28, hy(yy) + 3, "%g" % yy, 9, "#6a5f52", False, "end")
    # voids under the way: the council chamber under the gallery, the well under the planks and baskets
    for i0, i1, label in ((I_TOP + 2, I_BENCH, "회의실(어둠)"), (I_PLANK, I_KING, "우물(빈 속)")):
        box(hx(dist[i0]), hy(0.0) - 4, hx(dist[i1]) - hx(dist[i0]), 8, "#3a322c", INK, 0.4)
        text((hx(dist[i0]) + hx(dist[i1])) / 2, hy(0.0) - 8, label, 8.5, "#3a322c", False, "middle")
    d_pts = []
    for n, w in enumerate(WAY):
        d_pts.append((hx(dist[n]), hy(w[1])))
    for n in range(len(WAY) - 1):
        a, b = d_pts[n], d_pts[n + 1]
        how = WAY[n + 1][4]
        col = {"fling": PURPLE, "ride": PURPLE, "basket": PURPLE, "climb": ORANGE}.get(how, RED)
        if how == "fling":
            top = hy(max(FLING_TOP))
            out.append('<path d="M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" fill="none" stroke="%s" stroke-width="2.2" stroke-dasharray="4,2"/>' % (
                a[0], a[1], (a[0] + b[0]) / 2, top, b[0], b[1], col))
        else:
            line(a[0], a[1], b[0], b[1], col, 2.4, None, False, "round")
    for code, name, col in BEATS:
        bx, by, bz, dd = beat_point(code)
        circle(hx(dd), hy(by) - 15, 9, "#ffffff", col, 1.8)
        text(hx(dd), hy(by) - 11, code, 10, col, True, "middle")
    for n, (name, x, y, z) in enumerate(CHECKPOINTS):
        best = min(range(len(WAY)), key=lambda j: math.hypot(WAY[j][0] - x, WAY[j][2] - z) + 3 * abs(WAY[j][1] - y))
        diamond(hx(dist[best]), hy(y) + 10, 4.5)
    # a pawn for scale (1.75 m) at the start
    px_, py_ = hx(dmax) - 8, hy(0.0)
    box(px_ - 2.5, py_ - (hy(0) - hy(PAWN_H)), 5, hy(0) - hy(PAWN_H), "#ffffff", INK, 0.8, None, None, 2)
    text(px_ - 6, py_ - 2, "폰 1.75 m", 8.5, INK, False, "end")
    for m in range(0, int(dmax) + 1, 50):
        text(hx(m), HY + HH - 8, "%d m" % m, 9, "#6a5f52", False, "middle")

    # ---- the time budget
    BX, BY = LX, HY + HH + 40
    text(BX, BY - 12, "시간 예산 — 보통 한 명 (초): 이동 · 장치 대기 · 실패 손실 · 경계 읽기", 14, INK, True)
    scale = (W - BX - 300) / 45.0
    for n, row in enumerate(BUDGET):
        yb = BY + n * 14
        text(BX + 228, yb + 10, row[0], 10, INK, False, "end")
        x0 = BX + 236
        for v, col in ((row[2], "#e9dcc2"), (row[3], ORANGE), (row[4], RED), (row[5], SLATE)):
            if v > 0.05:
                box(x0, yb, v * scale, 11, col, INK, 0.5)
                x0 += v * scale
        text(x0 + 6, yb + 10, "%.0f" % row_total(row), 10, INK, True)
    yb = BY + len(BUDGET) * 14 + 16
    text(BX, yb, "합 %.0f초(%s) · 열두 명 ×%.2f → %.0f초 · 목표 150 ~ 180초 · 장치 제안 %.0f · 대계단 %.0f · 주방 %.0f" % (
        t, clock(t), CROWD, t * CROWD, PROPOSAL, STAIR_HALL, KITCHEN), 12, INK, True)

    with open(path, "w", encoding="utf-8", newline="\r\n") as f:
        f.write('<svg xmlns="http://www.w3.org/2000/svg" width="%d" height="%d" viewBox="0 0 %d %d" '
                'font-family="Malgun Gothic, Noto Sans KR, sans-serif">' % (W, H, W, H))
        f.write('<defs><marker id="ar" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse">'
                '<path d="M0,0 L10,5 L0,10 z" fill="%s"/></marker></defs>' % GREEN)
        f.write('<rect width="100%%" height="100%%" fill="%s"/>\n' % PAPER)
        f.write("\n".join(out))
        f.write("\n</svg>\n")
    print("drawn %s (%d x %d)" % (path, W, H))


if __name__ == "__main__":
    report()
    if len(sys.argv) > 1:
        draw(sys.argv[1])

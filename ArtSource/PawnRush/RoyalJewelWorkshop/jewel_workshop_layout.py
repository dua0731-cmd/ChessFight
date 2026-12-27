# -*- coding: utf-8 -*-
# The Royal Jewel Workshop (왕실 세공실, Pawn Rush 2-8, mid obstacle course, level design v0.1, R1123): the one place
# its numbers are worked out. Heights from the stone yard's floor (0), which is the section's frame (the entry's
# threshold is the origin). x east, y up, z north (the way in). Metres and seconds.
#
# The place: the royal jewel workshop on the day the big stone for the new crown is cut. Sunlight from the skylight
# is bent by big cut jewels and mirror panels. The pawn is handled like a raw stone - sifted in the yard, carried by a
# jewel's light up to the cutting loft, past the stone saws, bent by a mirror up to the grinding loft, run over the
# grindstones, carried up to the polishing loft, split by two prisms and set in the crown's display stand. No pieces
# or people appear: only machines that can be seen moving. Light, beams and glowing glass are drawn in code.
#
# The way (structure A "거울에 꺾이는 빛", the user's "A로 가자"; devices as recommended, the user's "권한 대로 가자",
# 2026-12-20): ① two lines of swinging sieves over a dust pit (0 m), ② beam 1 from the first jewel on a notched
# pedestal up to the cutting loft (4.4 m), ③ three stone-saw carts crossing the loft, ④ beam 2 from the second jewel,
# bent at a swinging mirror back to the grinding loft (8.8 m), ⑤ a row of eight turning grindstones, then beam 3 bent
# at a fixed mirror onto a catching frame riding a chain loop at the polishing loft (13.2 m), ⑥ prism 1 (three
# branches, one holds) up to the north shelf (17.6 m), ⑦ prism 2 (three again) across to the crown stand (20 m) and
# out. The lofts are L-shaped (a strip along the east wall, then a wing back west) so the way is 66 m longer than in
# the structure sketch while the hall stays 136 m long.
#
#   python jewel_workshop_layout.py                 prints the tables (markdown, pasted into the design doc as they are)
#   python jewel_workshop_layout.py <plan.svg>      also draws the plan, the height along the way and the time budget
#
# Also writes the printed tables to jewel_workshop_layout_numbers.txt next to this file, and measures the game camera
# along the way with the structure step's camera (jewel_workshop_options.py, read with exec - its main block does not
# run). Nothing here is in Unity; nobody has run it - hand reckoning and a flow model.
import heapq, io, math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
NUMBERS = os.path.join(HERE, "jewel_workshop_layout_numbers.txt")
OPTIONS_PY = os.path.join(HERE, "jewel_workshop_options.py")


def lerp(a, b, k):
    return a + (b - a) * k


def flat(a, b):
    return math.hypot(b[0] - a[0], b[2] - a[2])


def dist3(a, b):
    return math.sqrt(sum((b[i] - a[i]) ** 2 for i in range(3)))


def mean(v):
    return sum(v) / len(v) if v else 0.0


def clock(seconds):
    return "%d분 %02d초" % (int(round(seconds)) // 60, int(round(seconds)) % 60)


# ---------------------------------------------------------------- the pawn (references/numbers.md, read 2026-12-20)
RUN, SPRINT = 2.5, 3.6
JUMP_AIR = 0.69                  # s in the air on a jump
JUMP_GAP = 1.5                   # the widest gap a running jump is counted on (numbers.md: keep gaps at 1.5 m or less)
DIVE_ADD = 3.0                   # a dive adds 3 m/s
DIVE_UP = 0.6                    # guess: getting up after a belly dive
CLIMB_UP, TOP_OUT, STAMINA = 1.2, 0.45, 8.0
ROOK = 0.7                       # a rook climbs at 0.7
KILL = 1.5                       # KillVolume's delay
CROWD = 1.12
READ = 0.5                       # s spent reading a device before going (the grand stair hall's way of counting)
TIMING_ERR = 0.3                 # guess: how far off an ordinary player's timing is (s)
LEAD = 10.0                      # the lead followed through (catch-up.md)
RIDE = 0.5                       # s carried along a beam (a guess: the camera slides along it)
CHOOSE = 1.0                     # s standing at a prism before stepping in once the right branch is known


def miss(window):
    # a window w is missed about TIMING_ERR / (TIMING_ERR + w) of the time (the King's cabinet's way of counting)
    return TIMING_ERR / (TIMING_ERR + window)


def fall_t(h):
    return math.sqrt(2.0 * max(h, 0.0) / 9.81)


# ---------------------------------------------------------------- the hall
YARD_Y, SAW_Y, GRIND_Y, POLISH_Y, SHELF_Y, STAND_Y = 0.0, 4.4, 8.8, 13.2, 17.6, 20.0
VAT_Y = -1.5                     # the polishing vats' liquid under everything north of the yard: a KillVolume
HALL_X, HALL_Z, CEILING = (-32.0, 32.0), 137.0, 38.0
YARD = (-32.0, 32.0, 0.0, 34.0)  # x0, x1, z0, z1
SKYLIGHT = (-20.0, 14.0, 37.0, 123.0)
HEAP_H = 2.5                     # raw-stone heaps close the yard's middle and east (smooth, no grip)
HEAPS = ((-23.0, 6.0, 10.0, 29.5), (6.0, 32.0, 0.0, 29.5), (15.0, 32.0, 29.5, 34.0))
BIG_STONE = (-17.0, -7.0, 14.0, 21.0, 5.0)    # the yard's big grindstone, a landmark in the closed middle: x0 x1 z0 z1 top

# ---------------------------------------------------------------- ① the swinging sieves (the stone yard, 0 m)
# Big sieves (SIEVE_L along the way x SIEVE_W across) hang on four ropes from a shaft under the ceiling and swing
# fore and aft along the way, driven by an eccentric crank on a leather belt: neighbours swing in opposite phase, so
# the gap between two of them opens and closes, and the next gap does the opposite - a line has a beat. Under them is
# a pit of jewel dust (PIT_D deep) from wall to heap, so there is no walking round. Falling in: walk back on the dust
# to the ramp at the line's start and do the line again. The far end's wall is smooth. Clock-driven, no bytes online.
SIEVE_L, SIEVE_W = 3.0, 5.0
SIEVE_T = 6.0                    # s, one swing to and fro (heavy sieves: a slow beat)
SIEVE_A = 0.45                   # m, how far a sieve swings to each side
SIEVE_GAP = 1.6                  # m, the gap between two sieves at rest (0.7 .. 2.5 as they swing)
LIP_GAP = 1.15                   # m, between a line's lip and its first / last sieve at rest (0.7 .. 1.6)
PIT_D = 1.5
SETTLE = 0.3                     # guess: s to steady oneself on a swinging sieve after landing
FALL_SHARE = 0.4                 # guess: of the jumps timed outside the window, the share that ends in the pit
RAMP_S = 1.5                     # s to walk up the ramp at a line's start
LINES = (                        # name, the start lip (x, z), direction (dx, dz), sieves
    ("체 줄 1", (-3.0, 5.0), (-1.0, 0.0), 5),
    ("체 줄 2", (-27.5, 11.5), (0.0, 1.0), 4),
)


def line_len(n):
    return 2.0 * LIP_GAP + n * SIEVE_L + (n - 1) * SIEVE_GAP


def pit_rect(line):
    name, (lx, lz), (dx, dz), n = line
    if dx:
        return (lx + dx * line_len(n), lx, 0.0, 10.0)       # from the south wall to the heaps
    return (-32.0, -23.0, lz, lz + dz * line_len(n))         # from the west wall to the heaps


def sieve_shift(k, t):
    return SIEVE_A * math.sin(2.0 * math.pi * t / SIEVE_T + (math.pi if k % 2 else 0.0))


def sieve_gap(n, j, t):
    # gap j of a line of n sieves: 0 = start lip -> sieve 0, n = sieve n-1 -> far lip
    if j == 0:
        return LIP_GAP + sieve_shift(0, t)
    if j == n:
        return LIP_GAP - sieve_shift(n - 1, t)
    return SIEVE_GAP + sieve_shift(j, t) - sieve_shift(j - 1, t)


def sieve_line(n, dt=0.01, starts=250):
    # A pawn walks a line: at each gap it waits until a take-off stays within JUMP_GAP all the way to the landing
    # (JUMP_AIR later), jumps, steadies itself, runs to the sieve's far end. Started at `starts` moments of a swing.
    # Returns the seconds moving (sieve tops and air), waiting (and steadying), the expected seconds lost to falls,
    # and per gap (its jumpable share of a swing in s, its chance of a fall).
    steps = int(round(SIEVE_T / dt))
    good = [[all(sieve_gap(n, j, i * dt + a * JUMP_AIR / 5.0) <= JUMP_GAP for a in range(6)) for i in range(steps)]
            for j in range(n + 1)]
    windows = [sum(g) * dt for g in good]
    move = n * SIEVE_L / RUN + (n + 1) * JUMP_AIR
    totals, reach = [], [0.0] * (n + 1)
    for s in range(starts):
        i0 = int(s * steps / starts)
        i = i0
        for j in range(n + 1):
            reach[j] += (i - i0) * dt / starts
            w = 0
            while not good[j][(i + w) % steps] and w < steps:
                w += 1
            i += w + int(round((JUMP_AIR + SETTLE + (SIEVE_L / RUN if j < n else 0.0)) / dt))
        totals.append((i - i0) * dt)
    wait = mean(totals) - move
    falls = [FALL_SHARE * miss(w) for w in windows]
    lost = 0.0
    for j, p in enumerate(falls):
        back = LIP_GAP + j * (SIEVE_L + SIEVE_GAP)
        lost += p * (fall_t(PIT_D) + back / RUN + RAMP_S + reach[j])
    return move, wait, lost, list(zip(windows, falls))


SIEVES = [sieve_line(n) for _, _, _, n in LINES]
SIEVE_MOVE = sum(s[0] for s in SIEVES)
SIEVE_WAIT = sum(s[1] for s in SIEVES)
SIEVE_LOST = sum(s[2] for s in SIEVES)
SIEVE_FALLS = sum(sum(g[1] for g in s[3]) for s in SIEVES)

# ---------------------------------------------------------------- the beams
# Stepping into a jewel's light while it ends in the gold catching frame carries one to the frame (RIDE; the camera
# slides along the light). Stepping in while it ends elsewhere scatters it: one drops off the plate's front into the
# vat (KillVolume, back on the plate). The plate juts out over the vat; the yard's parapet stops at it.
PLATE_R = 2.0

# ② beam 1: the notched pedestal. The first big jewel sits on a pedestal geared to the yard's big grindstone: every
# PED_TURN + PED_DWELL it turns one notch of three; in one notch its light ends in the frame on the cutting loft, in
# the other two on the hall's east wall.
PED_TURN, PED_DWELL = 0.8, 2.5
PED_RIGHT = 1


def beam1_on(t):
    step = PED_TURN + PED_DWELL
    k = math.floor(t / step)
    return k % 3 == PED_RIGHT and t - k * step >= PED_TURN


# ④ beam 2: the swinging mirror. A mirror panel hangs from pulleys in the middle of the hall and swings slowly on a
# counterweight. The second jewel's light goes to it and comes back in a V to the grinding loft; as the panel tilts
# the light's end slides along the loft's south edge, passing the frame twice a swing.
MIRROR_T = 16.0
MIRROR_SWEEP = 3.2               # m, how far the light's end slides to each side of the frame
FRAME_W = 2.5                    # m, the catching frame's width


def beam2_on(t):
    return abs(MIRROR_SWEEP * math.sin(2.0 * math.pi * t / MIRROR_T)) <= FRAME_W / 2.0


# ⑤ end: beam 3 on the frame loop. The third jewel's light is bent at a second, fixed mirror and always ends at the
# same place over the polishing loft's south end; the frame rides a chain loop there and is under the light once a
# round.
LOOP_T, LOOP_ON = 12.0, 2.0


def beam3_on(t):
    return (t % LOOP_T) < LOOP_ON


def window_numbers(on, period, dt=0.01):
    steps = int(round(period / dt))
    good = [on(i * dt) for i in range(steps)]
    opens = max(1, sum(1 for i in range(steps) if good[i] and not good[i - 1]))
    waits = []
    for i in range(steps):
        w = 0
        while not good[(i + w) % steps]:
            w += 1
        waits.append(w * dt)
    return sum(good) * dt / opens, mean(waits), period / opens


BEAM_FALL = fall_t(-VAT_Y) + KILL + 1.0 / RUN    # off the plate into the vat, back on the plate
BEAMS = []
for name, short, on, period, cap in (
        ("빛 1 · 받침대 톱니", "빛 1", beam1_on, 3 * (PED_TURN + PED_DWELL), 6),
        ("빛 2 · 거울판 도르래", "빛 2", beam2_on, MIRROR_T, 4),
        ("빛 3 · 받이 틀 사슬 고리", "빛 3", beam3_on, LOOP_T, 4)):
    w, wait, every = window_numbers(on, period)
    BEAMS.append({"name": name, "short": short, "period": every, "win": w, "wait": wait, "cap": cap,
                  "miss": miss(w), "cost": BEAM_FALL})

# ---------------------------------------------------------------- ③ the stone-saw carts (the cutting loft, 4.4 m)
# Three carts carry raw stones across the loft on rails, pulled by a chain from the loading end (the loft's west lip)
# to the round saw at the east wall, wait while the saw cuts, and are pulled back. A cart is a gantry on four wheels
# with the stone slung under its top beam CART_CLEAR above the floor, open along the way: a belly dive goes under the
# stone between the posts. The way crosses each rail. A cart coming west pushes whoever is in its way towards the
# loft's west lip and off it into the vats (KillVolume, back at the loft's landing). Clock-driven.
LOFT_X = (23.0, 32.0)            # the east strips' width (x)
CART_LEN, CART_DEPTH, CART_CLEAR = 5.0, 3.0, 0.7
CART_W_END = LOFT_X[0] + CART_LEN / 2.0
CART_E_END = LOFT_X[1] - CART_LEN / 2.0
CART_LOAD, CART_GO, CART_SAW, CART_BACK = 1.5, 2.5, 2.0, 2.0
CART_T = CART_LOAD + CART_GO + CART_SAW + CART_BACK
CART_AT = (0.0, 2.7, 5.4)        # each cart's clock offset
CART_Z = (49.0, 53.5, 58.0)      # the rails across the cutting loft
LANE = 1.2                       # m: a pawn needs this much clear width to run past
CROSS = (CART_DEPTH + 1.0) / RUN # s to run across a rail's band
PUSH_P = 0.05                    # guess: chance to be caught by a cart coming west (per cart)


def cart_x(c, t):
    u = (t + CART_AT[c]) % CART_T
    if u < CART_LOAD:
        return CART_W_END
    u -= CART_LOAD
    if u < CART_GO:
        return lerp(CART_W_END, CART_E_END, u / CART_GO)
    u -= CART_GO
    if u < CART_SAW:
        return CART_E_END
    u -= CART_SAW
    return lerp(CART_E_END, CART_W_END, u / CART_BACK)


def cart_numbers(c, dt=0.02):
    # A pawn comes to a rail's band at a random moment in the loft's middle. It runs across in whichever side lane is
    # clear for the whole crossing (after a side step and a wait), or dives under the stone if that is sooner (only
    # while the cart is over the middle). Returns the mean extra seconds over a plain run across and the share that dives.
    steps = int(round(CART_T / dt))
    lanes = ((LOFT_X[0] + 0.3, LOFT_X[0] + 0.3 + LANE), (LOFT_X[1] - 0.3 - LANE, LOFT_X[1] - 0.3))
    mid = (LOFT_X[0] + LOFT_X[1]) / 2.0
    dive_t = CART_DEPTH / (RUN + DIVE_ADD) + DIVE_UP + 0.4

    def clear(lane, t0):
        for a in range(8):
            x = cart_x(c, t0 + a * CROSS / 7.0)
            if x + CART_LEN / 2.0 > lane[0] and x - CART_LEN / 2.0 < lane[1]:
                return False
        return True

    extra, dives = [], 0
    for i in range(steps):
        t = i * dt
        best = None
        for lane in lanes:
            side = abs((lane[0] + lane[1]) / 2.0 - mid) / RUN
            w = 0.0
            while not clear(lane, t + side + w) and w < CART_T:
                w += dt
            cand = side + w + CROSS
            best = cand if best is None else min(best, cand)
        over = abs(cart_x(c, t) - mid) < CART_LEN / 2.0 - 1.0 and abs(cart_x(c, t + 0.6) - mid) < CART_LEN / 2.0 - 1.0
        if over and dive_t + 0.3 < best:
            best = dive_t
            dives += 1
        extra.append(best - CROSS)
    return mean(extra), dives / steps


CARTS = [cart_numbers(c) for c in range(len(CART_AT))]
CART_WAIT = sum(c[0] for c in CARTS)

# ---------------------------------------------------------------- ⑤ the grindstone row (the grinding loft, 8.8 m)
# Ten upright grindstones, half sunk in a water trough that takes the loft's whole width, turn on belts from the
# ceiling shaft: their tops (with a short fixed step block between two stones) are the only bridge. They grind towards
# the incoming stone - the top runs against the pawn. Two belts are crossed: those two run with it and throw it onto
# the next step block. Slip off and you are in the trough (TROUGH_D): wade back to the ladder at the row's start (or
# the corner block's) and climb out. Five stones go north on the strip, a fixed corner block, five go west on the wing.
STONE_D, STONE_W, STONE_PITCH, STONE_N = 3.5, 1.2, 3.8, 10
ROW_SPLIT = 5                    # stones before the corner block
STONE_V = 1.2                    # m/s, the stones' top speed
WITH = (2, 7)                    # the stones on crossed belts (0 = first): their tops run with the pawn
SLIP = (0.04, 0.12)              # guess: chance to slip off a stone running against / with you
TROUGH_D = 1.5


def stone_numbers():
    # an ordinary runner runs (does not sprint); returns seconds over the row, expected seconds lost, sprint seconds a
    # good runner would use on the stones running against it
    move, lost, done, sprint = 0.0, 0.0, 0.0, 0.0
    for k in range(STONE_N):
        along = k in WITH
        s = STONE_PITCH / ((RUN + STONE_V) if along else (RUN - STONE_V))
        if not along:
            sprint += STONE_PITCH / (SPRINT - STONE_V)
        p = SLIP[1] if along else SLIP[0]
        first = 0 if k < ROW_SPLIT else ROW_SPLIT
        back = (k - first + 0.5) * STONE_PITCH
        redo = done - sum(STONE_PITCH / ((RUN + STONE_V) if m in WITH else (RUN - STONE_V)) for m in range(first))
        lost += p * (fall_t(TROUGH_D) + back / RUN + TROUGH_D / CLIMB_UP + TOP_OUT + redo)
        move += s
        done += s
    return move, lost, sprint


STONE_MOVE, STONE_LOST, STONE_SPRINT = stone_numbers()
STONE_SLIPS = sum(SLIP[1] if k in WITH else SLIP[0] for k in range(STONE_N))

# ---------------------------------------------------------------- the lofts (strip along the east wall + wing to the west)
SAW_LOFT = ((23.0, 32.0, 42.0, 66.0), (8.0, 23.0, 60.0, 66.0), SAW_Y)
GRIND_LOFT = ((23.0, 32.0, 74.0, 101.0), (-3.0, 23.0, 95.0, 101.0), GRIND_Y)
POLISH_LOFT = ((23.0, 32.0, 104.0, 119.0), (1.0, 23.0, 113.0, 119.0), POLISH_Y)
SHELF = (16.0, 32.0, 125.0, 137.0)
STAND = (-8.0, 8.0, 123.0, 137.0)
STAND_COLUMN = (-3.0, 3.0, 125.0, 133.0)
EXIT = (-4.0, STAND_Y, HALL_Z)
CROWN = (0.0, STAND_Y + 2.5, 128.0)
ROW_X = 27.5                     # the strips' middle
ROW1_Z0 = 78.0                   # the grindstone row's start (south)
ROW1_Z1 = ROW1_Z0 + ROW_SPLIT * STONE_PITCH
ROW2_Z = 98.0                    # the row's second half runs west along this
ROW2_X1 = 23.0
ROW2_X0 = ROW2_X1 - (STONE_N - ROW_SPLIT) * STONE_PITCH
ROW_M = STONE_N * STONE_PITCH

JEWEL1 = (13.0, YARD_Y, 32.0)    # the plates' middles (the jewel stands on the plate's far side)
JEWEL2 = (11.0, SAW_Y, 63.0)
JEWEL3 = (ROW2_X0 - 3.0, GRIND_Y, ROW2_Z)
MIRROR1 = (8.0, 11.0, 75.0)
MIRROR2 = (6.0, 15.5, 110.0)
LAND1 = (ROW_X, SAW_Y, 44.0)     # where each light's frame stands
LAND2 = (ROW_X, GRIND_Y, 76.0)
LAND3 = (ROW_X, POLISH_Y, 106.0)
PRISM1 = (4.0, POLISH_Y, 116.0)
PRISM2 = (28.0, SHELF_Y, 134.0)
SHELF_FRAMES = tuple((x, SHELF_Y, 125.8) for x in (19.0, 24.0, 29.0))      # tip south, into the gap
STAND_FRAMES = tuple((7.2, STAND_Y, z) for z in (126.0, 130.0, 134.0))     # tip east, into the gap
DRAWN_RIGHT = (1, 1)             # the plan draws the middle frames as the right ones (any round's seed may pick others)

# ---------------------------------------------------------------- ⑥ ⑦ the catch-up stretch: two prisms
# A prism (a big crystal on a plate) splits a light into three alike branches ending in three alike gold catching
# frames on the next level's lip. One frame of the three has its latch on - seeded per round. Land in another and it
# tips outwards and pours one into the gap (the 8 m rule) - back at the checkpoint a few metres before that prism. A
# tipped frame hangs dark for the rest of the round, a white dust mark stays on the vat, and the right frame's tip
# lamp (code light) is lit once someone has landed in it.
PRISMS = (3, 3)
TIP = 0.6                        # s from landing in a wrong frame to sliding off it
CP_BACK = (8.0, 6.0)             # m walked from each prism's checkpoint back to the prism


def wrong_cost(k):
    # landing, tipping, falling 8 m, the walk back, choosing again
    return RIDE + TIP + fall_t(8.0) + CP_BACK[k] / RUN + CHOOSE


def follow_one_of(ms, costs, lead=LEAD):
    # One place per entry of ms: m choices there and one goes on. The one in front tries them one by one without trying
    # one twice, so the wrong tries at a place are 0 .. m-1, each as likely. Returns the expected gap left of a `lead`
    # second lead, the chance of being caught, the chance of no wrong try, the mean wrong tries and seconds lost.
    dist = {(0, 0.0): 1.0}
    for m, c in zip(ms, costs):
        nxt = {}
        for (k, s), p in dist.items():
            for w in range(m):
                key = (k + w, round(s + w * c, 6))
                nxt[key] = nxt.get(key, 0.0) + p / m
        dist = nxt
    gap = sum(p * max(0.0, lead - s) for (k, s), p in dist.items())
    caught = sum(p for (k, s), p in dist.items() if s >= lead)
    clean = sum(p for (k, s), p in dist.items() if k == 0)
    wrong = sum(p * k for (k, s), p in dist.items())
    lost = sum(p * s for (k, s), p in dist.items())
    return gap, caught, clean, wrong, lost


WRONG_C = (wrong_cost(0), wrong_cost(1))
CATCH = follow_one_of(PRISMS, WRONG_C)
CATCH4 = follow_one_of((3, 4), WRONG_C)          # the handle: prism 2 four ways

# ---------------------------------------------------------------- the way (x, y, z, how, label)
WAY = [(0.0, YARD_Y, 0.0, "run", "입구"), (-1.0, YARD_Y, 3.5, "run", "")]
for _line in LINES:
    _name, (_lx, _lz), (_dx, _dz), _n = _line
    _L = line_len(_n)
    WAY.append((_lx, YARD_Y, _lz, "run", _name))
    WAY.append((_lx + _dx * _L, YARD_Y, _lz + _dz * _L, "sieve", ""))
    if _dx:
        WAY.append((-27.5, YARD_Y, 8.0, "run", ""))
WAY += [(-25.0, YARD_Y, 32.0, "run", ""), (3.0, YARD_Y, 32.0, "run", ""),
        (JEWEL1[0], YARD_Y, JEWEL1[2], "run", "첫 보석"),
        (LAND1[0], SAW_Y, LAND1[2], "beam", "빛 1"),
        (ROW_X, SAW_Y, 46.0, "run", "깎는 다락"), (ROW_X, SAW_Y, JEWEL2[2], "cart", ""),
        (JEWEL2[0], SAW_Y, JEWEL2[2], "run", "둘째 보석"),
        (MIRROR1[0], MIRROR1[1], MIRROR1[2], "via", "거울 1"), (LAND2[0], GRIND_Y, LAND2[2], "beam", "빛 2"),
        (ROW_X, GRIND_Y, ROW1_Z0, "run", "연마 다락"), (ROW_X, GRIND_Y, ROW1_Z1, "stone", ""),
        (ROW_X, GRIND_Y, ROW2_Z, "run", ""), (ROW2_X1, GRIND_Y, ROW2_Z, "run", ""),
        (ROW2_X0, GRIND_Y, ROW2_Z, "stone", ""),
        (JEWEL3[0], GRIND_Y, JEWEL3[2], "run", "셋째 보석"),
        (MIRROR2[0], MIRROR2[1], MIRROR2[2], "via", "거울 2"), (LAND3[0], POLISH_Y, LAND3[2], "beam", "빛 3"),
        (ROW_X, POLISH_Y, 107.5, "run", "광내는 다락"), (ROW_X, POLISH_Y, PRISM1[2], "run", ""),
        (PRISM1[0], POLISH_Y, PRISM1[2], "run", "프리즘 1"),
        (SHELF_FRAMES[1][0], SHELF_Y, SHELF_FRAMES[1][2], "prism", "북쪽 선반"),
        (PRISM2[0], SHELF_Y, PRISM2[2], "run", "프리즘 2"),
        (STAND_FRAMES[1][0], STAND_Y, STAND_FRAMES[1][2], "prism", "진열대"),
        (2.0, STAND_Y, 134.5, "run", ""), (EXIT[0], EXIT[1], EXIT[2], "run", "출구")]
AIR = ("beam", "via", "prism")


def idx(label):
    return next(i for i, p in enumerate(WAY) if p[4] == label)


def walked(i0, i1):
    # walked metres between two way indices (light legs are not walked)
    return sum(flat(a, b) for a, b in zip(WAY[i0:i1], WAY[i0 + 1:i1 + 1]) if b[3] not in AIR)


def way_length():
    walk = light = 0.0
    for a, b in zip(WAY, WAY[1:]):
        if b[3] in AIR:
            light += dist3(a, b)
        else:
            walk += flat(a, b)
    return walk, light


I_J1, I_B1, I_J2, I_B2 = idx("첫 보석"), idx("빛 1"), idx("둘째 보석"), idx("빛 2")
I_J3, I_B3, I_P1, I_SHELF = idx("셋째 보석"), idx("빛 3"), idx("프리즘 1"), idx("북쪽 선반")
I_P2, I_STAND = idx("프리즘 2"), idx("진열대")
SIEVE_M = sum(line_len(n) for _, _, _, n in LINES)
YARD_M = walked(0, I_J1)
YARD_RUN = (YARD_M - SIEVE_M) / RUN
SAW_M = walked(I_B1, I_J2)
GRIND_M = walked(I_B2, I_J3)
POLISH_M = walked(I_B3, I_P1)
SHELF_M = walked(I_SHELF, I_P2)
STAND_M = walked(I_STAND, len(WAY) - 1)

# ---------------------------------------------------------------- checkpoints (name, x, y, z) and falls
CHECKPOINTS = [
    ("입구", 0.0, YARD_Y, 1.0),
    ("첫 보석의 판", JEWEL1[0] - 1.5, YARD_Y, JEWEL1[2] - 1.0),
    ("깎는 다락 (빛 1이 내려놓는 곳)", ROW_X, SAW_Y, 45.0),
    ("둘째 보석의 판", JEWEL2[0] + 1.5, SAW_Y, JEWEL2[2]),
    ("연마 다락 (빛 2가 내려놓는 곳)", ROW_X, GRIND_Y, 76.5),
    ("셋째 보석의 판", JEWEL3[0] + 1.5, GRIND_Y, JEWEL3[2]),
    ("광내는 다락 (프리즘 1 앞)", PRISM1[0] + CP_BACK[0], POLISH_Y, PRISM1[2]),
    ("북쪽 선반 (프리즘 2 앞)", PRISM2[0], SHELF_Y, PRISM2[2] - CP_BACK[1]),
    ("왕관 진열대", 3.0, STAND_Y, 132.0),
]
CART_COST = fall_t(SAW_Y - VAT_Y) + KILL + (CART_Z[1] - 45.0) / RUN
FALLS = (
    ("② 첫 보석 — 빛이 틀 밖일 때 들어섬", "판 앞의 통으로(KillVolume)", 1, BEAM_FALL),
    ("③ 톱 수레에 밀려 깎는 다락 서쪽 끝 너머", "통으로(KillVolume)", 2, CART_COST),
    ("④ 둘째 보석 — 빛이 틀 밖일 때 들어섬", "판 앞의 통으로(KillVolume)", 3, BEAM_FALL),
    ("⑤ 셋째 보석 — 틀이 빛 밑에 없을 때 들어섬", "판 앞의 통으로(KillVolume)", 5, BEAM_FALL),
    ("⑥ 선반의 틀린 틀", "광내는 다락과 선반 사이로 — 8 m 규칙", 6, WRONG_C[0]),
    ("⑦ 진열대의 틀린 틀", "선반과 진열대 사이로 — 8 m 규칙", 7, WRONG_C[1]),
)

# ---------------------------------------------------------------- stamina (climbing drains 1 a second while moving)
PITCHES = (("⑤ 숫돌 물통에서 나오기 (사다리)", TROUGH_D),)


def cost(metres):
    return metres / CLIMB_UP / STAMINA


# ---------------------------------------------------------------- the time budget (the grand stair hall's way of counting)
def beam_row(b, name, where):
    return (name, where, 0.0, 0.0, RIDE, b["wait"], b["miss"] * (b["cost"] + b["wait"]), READ)


# (beat, where, way m, run s, fixed s (air, rides, stones), wait, fail, read)
ROWS = (
    ("① 흔들 체", "입구 → 체 줄 둘 → 첫 보석", YARD_M, YARD_RUN, SIEVE_MOVE, SIEVE_WAIT, SIEVE_LOST, 2 * READ),
    beam_row(BEAMS[0], "② 빛 1 · 받침대 톱니", "마당 → 깎는 다락"),
    ("③ 원석 톱 수레", "깎는 다락 → 둘째 보석", SAW_M, SAW_M / RUN, 0.0, CART_WAIT,
     len(CART_Z) * PUSH_P * CART_COST, READ),
    beam_row(BEAMS[1], "④ 빛 2 · 거울판 도르래", "→ 연마 다락, V자"),
    ("⑤ 숫돌 줄", "연마 다락 → 셋째 보석", GRIND_M, (GRIND_M - ROW_M) / RUN, STONE_MOVE, 0.0, STONE_LOST, READ),
    beam_row(BEAMS[2], "⑤ 끝 빛 3 · 받이 틀 사슬 고리", "→ 광내는 다락, V자"),
    ("⑥ 광내는 다락", "→ 프리즘 1", POLISH_M, POLISH_M / RUN, 0.0, 0.0, 0.0, 0.0),
    ("⑥ 프리즘 1", "→ 북쪽 선반 (다 드러난 뒤)", 0.0, 0.0, RIDE, CHOOSE, 0.0, READ),
    ("⑦ 프리즘 2", "선반 → 왕관 진열대 (다 드러난 뒤)", SHELF_M, SHELF_M / RUN, RIDE, CHOOSE, 0.0, READ),
    ("⑦ 진열대", "→ 출구", STAND_M, STAND_M / RUN, 0.0, 0.0, 0.0, 0.0),
)


def row_total(r):
    return r[3] + r[4] + r[5] + r[6] + r[7]


def budget_total():
    return sum(row_total(r) for r in ROWS)


PROPOSAL = 151.9                 # the device proposal's hand count (jewel_workshop_ideas_numbers.txt)
STAIR_HALL, CABINET, KITCHEN = 157.0, 150.5, 150.0

# ---------------------------------------------------------------- flow model (the fun check)
# Players come in spread over ENTRY_SPREAD s, each with a run factor (x0.9 - 1.1) and a device factor (x0.6 - 1.4).
# A stretch takes run x run factor + fixed + device part (waits, falls, reading) x device factor x 0.7 - 1.3. A light
# lets a pawn step in only inside its window, at most `cap` a window; a pawn steps in too late with chance
# miss x device factor and is back on the plate after `cost`. At each prism the right frame is seeded per round; a
# wrong frame is known to all once someone has tipped off it (1 s after landing), the right one likewise.
# hidden=False is the same end with nothing hidden.
ENTRY_SPREAD, ROUNDS = 25.0, 300
STRETCHES = (
    (YARD_RUN, SIEVE_MOVE, SIEVE_WAIT + SIEVE_LOST + 2 * READ),
    (SAW_M / RUN, 0.0, ROWS[2][5] + ROWS[2][6] + READ),
    ((GRIND_M - ROW_M) / RUN, STONE_MOVE, STONE_LOST + READ),
    (POLISH_M / RUN, 0.0, 0.0),
)


def beam_pass(arrivals, b, rng, phase, res):
    used = {}
    heap = list(arrivals)
    heapq.heapify(heap)
    out = []
    while heap:
        t, i, s, d = heapq.heappop(heap)
        k = math.floor((t - phase) / b["period"])
        start = phase + k * b["period"]
        if t > start + b["win"] - TIMING_ERR or used.get(k, 0) >= b["cap"]:
            k += 1
            while used.get(k, 0) >= b["cap"]:
                k += 1
            go = phase + k * b["period"]
        else:
            go = t
        used[k] = used.get(k, 0) + 1
        res["wait"].append(go - t)
        if rng.random() < b["miss"] * d:
            heapq.heappush(heap, (go + b["cost"], i, s, d))
        else:
            out.append((go + RIDE + READ, i, s, d))
    return out


def prism_pass(arrivals, m, c, rng, hidden, wrongs, walk_after):
    right = rng.randrange(m)
    wrong_known, right_known = {}, math.inf
    heap = list(arrivals)
    heapq.heapify(heap)
    out = []
    while heap:
        t, i, s, d = heapq.heappop(heap)
        if not hidden or right_known <= t:
            b = right
        else:
            b = rng.choice([x for x in range(m) if wrong_known.get(x, math.inf) > t])
        go = t + CHOOSE
        if b == right:
            right_known = min(right_known, go + RIDE + 1.0)
            out.append((go + RIDE + READ + walk_after * s, i, s, d))
        else:
            wrong_known[b] = min(wrong_known.get(b, math.inf), go + RIDE + 1.0)
            wrongs[i] += 1
            heapq.heappush(heap, (t + c, i, s, d))
    return out


def flow_sim(n, hidden=True, rounds=ROUNDS, seed=1123, wide=0.0, ms=PRISMS):
    rng = random.Random(seed + n + (0 if hidden else 7))
    res = {"time": [], "span_in": [], "span_out": [], "kept": 0, "wait": [], "wrong": []}
    beams = [dict(b, win=b["win"] + wide, miss=miss(b["win"] + wide)) for b in BEAMS]
    for _ in range(rounds):
        entry = sorted([0.0] + [rng.uniform(0, ENTRY_SPREAD) for _ in range(n - 1)])
        g = [(entry[i], i, rng.uniform(0.9, 1.1), rng.uniform(0.6, 1.4)) for i in range(n)]
        wrongs = [0] * n

        def walk(group, k):
            run, fixed, dev = STRETCHES[k]
            return [(t + run * s + fixed + dev * d * rng.uniform(0.7, 1.3), i, s, d) for t, i, s, d in group]

        g = walk(g, 0)
        for k, b in enumerate(beams):
            g = beam_pass(g, b, rng, rng.uniform(0, b["period"]), res)
            g = walk(g, k + 1)
        g = prism_pass(g, ms[0], WRONG_C[0], rng, hidden, wrongs, SHELF_M / RUN)
        g = prism_pass(g, ms[1], WRONG_C[1], rng, hidden, wrongs, STAND_M / RUN)
        exit_t = {i: t for t, i, s, d in g}
        times = sorted(exit_t[i] - entry[i] for i in range(n))
        res["time"].append(times[n // 2])
        order = sorted(range(n), key=lambda i: exit_t[i])
        res["span_in"].append(entry[-1] - entry[0])
        res["span_out"].append(exit_t[order[-1]] - exit_t[order[0]])
        res["kept"] += order[0] == 0
        res["wrong"].append(wrongs[0])
    med = lambda v: sorted(v)[len(v) // 2]
    return {"time": med(res["time"]), "span_in": med(res["span_in"]), "span_out": med(res["span_out"]),
            "kept": 100.0 * res["kept"] / rounds, "wait": mean(res["wait"]),
            "wait_max": sorted(res["wait"])[int(0.95 * len(res["wait"]))], "lead_wrong": mean(res["wrong"])}


FLOW = {(n, h): flow_sim(n, h) for n in (12, 6) for h in (True, False)}
FLOW_WIDE = {n: flow_sim(n, True, wide=1.0) for n in (12, 6)}


# ---------------------------------------------------------------- the camera along the way (the structure step's measure)
def camera():
    ns = {"__name__": "jewel_workshop_options_lib", "__file__": OPTIONS_PY}
    exec(compile(io.open(OPTIONS_PY, encoding="utf-8").read(), OPTIONS_PY, "exec"), ns)
    things = []
    for strip, wing, y in (SAW_LOFT, GRIND_LOFT, POLISH_LOFT):
        for r in (strip, wing):
            things.append({"rect": list(r), "y": [y - 0.6, y], "fill": "wood", "label": "다락"})
    things.append({"rect": list(SHELF), "y": [SHELF_Y - 0.6, SHELF_Y], "fill": "wood", "label": "선반"})
    things.append({"rect": list(STAND), "y": [STAND_Y - 0.6, STAND_Y], "fill": "wood", "label": "진열대"})
    things.append({"rect": list(STAND_COLUMN), "y": [0.0, STAND_Y - 0.6], "fill": "stone"})
    things.append({"rect": list(BIG_STONE[:4]), "y": [0.0, BIG_STONE[4]], "fill": "iron", "label": "큰 숫돌"})
    for h in HEAPS:
        things.append({"rect": list(h), "y": [0.0, HEAP_H], "fill": "stone", "label": "원석 더미"})
    way = []
    for x, y, z, how, label in WAY:
        if how == "via":
            way.append(ns["V"](x, y, z))
        elif how == "beam":
            way.append(ns["L"](x, y, z, label, spread=25.0 if label == "빛 1" else 8.0))
        elif how == "prism":
            way.append(ns["L"](x, y, z, label, prism=True, spread=22.0))
        else:
            way.append(ns["P"](x, y, z, label or None))
    o = {"room": {"rect": [HALL_X[0], HALL_X[1], 0.0, HALL_Z], "ceiling": CEILING}, "crown": list(CROWN),
         "things": things, "way": way}
    m = ns["measure"](o)
    m["where"], m["seen"] = ns["where"], ns["seen"]
    # the frames that are really there: are all three frames of a prism on the screen of one standing at the prism and
    # facing the middle one?
    m["frames_seen"] = []
    for prism, frames in ((PRISM1, SHELF_FRAMES), (PRISM2, STAND_FRAMES)):
        h = ns["heading"](list(prism), list(frames[1]))
        m["frames_seen"].append([ns["on_screen"](list(prism), h, [f[0], f[1] + 1.0, f[2]]) for f in frames])
    # the path-visibility notes' measure (PAWN_RUSH_PATH_VISIBILITY_2026-12-18.md): every 2 m along the walked way,
    # facing the way, how much of the next 40 m of the way (walked and light legs alike, a point every 2 m, 0.3 m above
    # the floor or along the light) is on the screen and not hidden, how far it is seen unbroken, and how often less than
    # 10 m ahead is seen
    pts = []                                     # (x, y, z, metres from the start, walked?)
    acc = 0.0
    for a, b in zip(WAY, WAY[1:]):
        d = dist3(a, b) if b[3] in AIR else flat(a, b)
        n = max(1, int(round(d / 2.0)))
        for k in range(n):
            u = (k + 1) / float(n)
            lift = 0.3 if b[3] not in AIR else 0.0
            pts.append((lerp(a[0], b[0], u), lerp(a[1], b[1], u) + lift, lerp(a[2], b[2], u), acc + d * u,
                        b[3] not in AIR, a, b))
        acc += d
    shares, runs, short = [], [], 0
    for i, p in enumerate(pts):
        if not p[4]:
            continue
        a, b = p[5], p[6]
        h = ns["heading"](list(a), list(b))
        if h is None:
            continue
        here = [p[0], p[1] - 0.3, p[2]]
        ahead = [q for q in pts[i + 1:] if q[3] - p[3] <= 40.0]
        if not ahead:
            continue
        vis = [ns["seen"](ns["on_screen"](here, h, [q[0], q[1], q[2]])) for q in ahead]
        shares.append(sum(vis) / float(len(vis)))
        run = 0.0
        for q, v in zip(ahead, vis):
            if not v:
                break
            run = q[3] - p[3]
        runs.append(run)
        short += run < 10.0
    m["ahead_share"], m["ahead_run"], m["ahead_short"] = mean(shares), mean(runs), short / float(max(1, len(runs)))
    return m


CAM = camera()


# ---------------------------------------------------------------- the printed tables
def report():
    L = []
    p = L.append
    walk, light = way_length()
    t = budget_total()
    gap, caught, clean, wrong, lost = CATCH
    p("## numbers (jewel_workshop_layout.py)\n")
    p("- 걷는 길 %.0f m + 빛 셋 · 프리즘 둘(빛줄기 %.0f m), 입구 (0, 0, 0) → 출구 (%.0f, %.0f, %.0f), 홀 %.0f × %.0f m, 천장 %.0f m, 통의 액체 %.1f m" % (
        walk, light, EXIT[0], EXIT[1], EXIT[2], HALL_X[1] - HALL_X[0], HALL_Z, CEILING, VAT_Y))
    p("- 층(원석 마당 0): 깎는 다락 %.1f · 연마 다락 %.1f · 광내는 다락 %.1f · 북쪽 선반 %.1f · 왕관 진열대 %.1f m" % (
        SAW_Y, GRIND_Y, POLISH_Y, SHELF_Y, STAND_Y))
    p("- 비트마다 걷는 길: 마당 %.0f m(체 줄 %.0f m) · 깎는 다락 %.0f m · 연마 다락 %.0f m(숫돌 %.0f m) · 광내는 다락 %.0f m · 선반 %.0f m · 진열대 %.0f m" % (
        YARD_M, SIEVE_M, SAW_M, GRIND_M, ROW_M, POLISH_M, SHELF_M, STAND_M))
    for (name, _, _, n), (mv, wt, ls, gaps) in zip(LINES, SIEVES):
        p("- ① %s: 체 %d · 틈 %d, 줄 %.1f m — 틈마다 뛸 수 있는 때 %s초(한 번 흔들림 %.0f초), 떨어질 확률 %s %% → 이동 %.1f · 기다림 %.1f · 떨어진 값 %.1f초" % (
            name, n, n + 1, line_len(n), " · ".join("%.1f" % g[0] for g in gaps), SIEVE_T,
            " · ".join("%.0f" % (100 * g[1]) for g in gaps), mv, wt, ls))
    for b in BEAMS:
        p("- %s: %.1f초마다 %.1f초 열림, 평균 기다림 %.1f초, 늦게 들어설 확률 %.0f %%, 떨어지면 판에 돌아오기까지 %.1f초, 한 창에 %d명" % (
            b["name"], b["period"], b["win"], b["wait"], 100 * b["miss"], b["cost"], b["cap"]))
    p("- ③ 톱 수레 %d: 한 바퀴 %.1f초(서쪽 끝 %.1f · 톱으로 %.1f · 톱 %.1f · 돌아옴 %.1f), 수레마다 더 쓰는 시간 %s초(다이빙으로 지나는 몫 %s %%), 밀려 떨어지면 %.1f초" % (
        len(CARTS), CART_T, CART_LOAD, CART_GO, CART_SAW, CART_BACK, " · ".join("%.1f" % c[0] for c in CARTS),
        " · ".join("%.0f" % (100 * c[1]) for c in CARTS), CART_COST))
    per = STONE_PITCH / (SPRINT - STONE_V)
    p("- ⑤ 숫돌 %d(거슬러 %d · 함께 %d, 꼭대기 초당 %.1f m): 숫돌 위 %.1f초(평지라면 %.1f초), 미끄러질 기대 %.2f번 · 잃는 기대 %.1f초. 질주는 거스르는 숫돌 하나에 %.1f초 — 스테미나 %.0f초로 %d개까지(다 질주하면 %.1f초)" % (
        STONE_N, STONE_N - len(WITH), len(WITH), STONE_V, STONE_MOVE, ROW_M / RUN, STONE_SLIPS, STONE_LOST,
        per, STAMINA, int(STAMINA // per), STONE_SPRINT + sum(STONE_PITCH / (RUN + STONE_V) for k in WITH)))
    p("- 따라붙는 구간 A(프리즘 %d · %d): 틀리면 %.1f · %.1f초, 선두 혼자 평균 %.1f번 틀려 %.1f초(구간 합의 %.0f %%), 한 번도 안 틀릴 확률 %.0f %%, 10초 앞선 선두 → 나갈 때 %.1f초 · 따라잡히는 판 %.0f %%" % (
        PRISMS[0], PRISMS[1], WRONG_C[0], WRONG_C[1], wrong, lost, 100 * lost / t, 100 * clean, gap, 100 * caught))
    p("  - 손잡이: 프리즘 2를 네 갈래로 → 선두 %.1f초, 한 번도 안 틀릴 확률 %.0f %%, 나갈 때 %.1f초 · %.0f %%" % (
        CATCH4[4], 100 * CATCH4[2], CATCH4[0], 100 * CATCH4[1]))
    p("")
    p("| 장치 | 무엇이 움직이나 | 주기 · 창 | 예고 | 한 번 실패한 값 |")
    p("| --- | --- | --- | --- | --- |")
    n_sieves = sum(n for *_, n in LINES)
    p("| ① 흔들 체 %d(%.0f × %.0f m, 두 줄) · 보석 가루 구덩이(깊이 %.1f m) | 천장 축의 가죽 벨트와 편심 크랭크, 네 줄에 매단 체 | 체 하나가 %.0f초에 한 번 앞뒤로 ±%.2f m, 이웃한 체는 반 박자 어긋남 — 체 사이 틈 %.1f ~ %.1f m, 턱과 체 사이 %.1f ~ %.1f m. 한 틈이 좁을 때 다음 틈은 넓다 | 크랭크와 벨트, 좁아지는 틈 | 구덩이로 — 비탈로 나와 그 줄 처음부터, 떨어질 기대 %.1f번 |" % (
        n_sieves, SIEVE_L, SIEVE_W, PIT_D, SIEVE_T, SIEVE_A, SIEVE_GAP - 2 * SIEVE_A, SIEVE_GAP + 2 * SIEVE_A,
        LIP_GAP - SIEVE_A, LIP_GAP + SIEVE_A, SIEVE_FALLS))
    p("| ② 받침대 톱니(빛 1) | 마당의 큰 숫돌과 같은 축의 톱니 | %.1f초마다 한 칸(돌기 %.1f · 멈춤 %.1f), 세 칸 가운데 한 칸에서 빛 끝이 틀에 — %.1f초마다 %.1f초 | 빛 끝이 벽에서 틀로 옮겨 가는 것, 톱니 소리 | 판 앞 통으로, 판에서 다시(%.1f초) + 다음 창 |" % (
        PED_TURN + PED_DWELL, PED_TURN, PED_DWELL, BEAMS[0]["period"], BEAMS[0]["win"], BEAM_FALL))
    p("| ③ 원석 톱 수레 %d(%.0f × %.0f m, 원석 밑 %.1f m) | 쇠사슬과 동쪽 벽의 둥근 톱 | 한 바퀴 %.1f초: 서쪽 끝 %.1f · 톱으로 %.1f · 톱 %.1f · 돌아옴 %.1f, 셋이 %.1f초씩 엇갈림 | 사슬이 감기는 소리, 톱이 돌기 시작하는 소리 | 서쪽 끝 너머 통으로, 약 %.0f초 |" % (
        len(CARTS), CART_LEN, CART_DEPTH, CART_CLEAR, CART_T, CART_LOAD, CART_GO, CART_SAW, CART_BACK, CART_AT[1], CART_COST))
    p("| ④ 거울판 도르래(빛 2, V자) | 홀 가운데 도르래에 매단 거울판과 평형추 | %.0f초에 한 번 흔들려 빛 끝이 ±%.1f m 미끄러짐 — %.0f초마다 %.1f초 틀에 | 기우는 거울, 다락 끝을 미끄러지는 빛 끝 | 판 앞 통으로, %.1f초 + 다음 창 |" % (
        MIRROR_T, MIRROR_SWEEP, BEAMS[1]["period"], BEAMS[1]["win"], BEAM_FALL))
    p("| ⑤ 숫돌 %d(지름 %.1f m, 폭 %.1f m, %.1f m마다, 다섯 · 모퉁이 · 다섯) | 천장 축의 벨트(둘은 꼬아 걸어 반대로) | 꼭대기 초당 %.1f m — %d개는 폰 쪽으로(거슬러 달림), %d개(%s번째)는 폰과 같은 쪽으로(떠밀림) | 벨트가 꼬인 것, 물보라 방향 | 물통으로 — 줄 앞 · 모퉁이 사다리로 나와 다시, 미끄러질 기대 %.2f번 |" % (
        STONE_N, STONE_D, STONE_W, STONE_PITCH, STONE_V, STONE_N - len(WITH), len(WITH), " · ".join(str(k + 1) for k in WITH), STONE_SLIPS))
    p("| ⑤ 끝 받이 틀 사슬 고리(빛 3, V자) | 광내는 다락 남쪽 끝의 사슬 고리와 받이 틀 | 빛은 늘 같은 곳(둘째 거울판은 고정), 틀이 %.0f초에 한 바퀴 돌며 %.1f초 빛 끝 밑에 | 고리를 따라 오는 틀 | 판 앞 통으로, %.1f초 + 다음 창 |" % (
        LOOP_T, LOOP_ON, BEAM_FALL))
    p("| ⑥ ⑦ 프리즘 둘: 틀 %d · %d | 판 위 큰 수정, 걸쇠 달린 금빛 받이 틀 | 늘 켜져 있다 — 고르는 데 %.0f초 | 없음 — 갈래는 같은 굵기 · 색, 틀은 같은 모양. 흔적: 검게 기운 틀 · 통 위의 흰 가루 · 맞은 틀의 꼭지 빛 | 틀이 기울어 틈으로(8 m 규칙), %.1f · %.1f초 |" % (
        PRISMS[0], PRISMS[1], CHOOSE, WRONG_C[0], WRONG_C[1]))
    p("")
    p("| 오르는 곳 | 높이 (m) | 폰 | 룩 |")
    p("| --- | --- | --- | --- |")
    for name, metres in PITCHES:
        p("| %s | %.1f | %.0f %% | %.0f %% |" % (name, metres, cost(metres) * 100, cost(metres) / ROOK * 100))
    p("")
    p("| 비트 | 경로 (m) | 기본 이동 | 장치 대기 | 실패 손실 | 경계 읽기 | 합계 |")
    p("| --- | --- | --- | --- | --- | --- | --- |")
    for r in ROWS:
        p("| %s (%s) | %.0f | %.1f | %.1f | %.1f | %.1f | %.1f |" % (r[0], r[1], r[2], r[3] + r[4], r[5], r[6], r[7], row_total(r)))
    p("| **합** | **%.0f** | %.1f | %.1f | %.1f | %.1f | **%.1f** |" % (
        sum(r[2] for r in ROWS), sum(r[3] + r[4] for r in ROWS), sum(r[5] for r in ROWS), sum(r[6] for r in ROWS),
        sum(r[7] for r in ROWS), t))
    p("")
    p("- 보통 한 명 %.1f초(%s), 열두 명 ×%.2f → %.0f초(%s). 장치 제안의 손계산 %.0f초 · 대계단 설계 예산 %.0f초 · 국왕 집무실 %.1f초 · 왕궁 주방 %.0f초." % (
        t, clock(t), CROWD, t * CROWD, clock(t * CROWD), PROPOSAL, STAIR_HALL, CABINET, KITCHEN))
    p("- 걷기만 %.1f초(%.0f m ÷ %.1f), 장치가 더하는 몫(공중 · 숫돌 · 빛 타기 · 기다림 · 실패 · 읽기) %.1f초." % (
        walk / RUN, walk, RUN, t - walk / RUN))
    p("- 선두 혼자 프리즘에서 잃는 기대 시간 %.1f초(구간 합의 %.0f %%) — 보통 한 명의 합에 넣지 않았다(뒤에 오는 사람은 흔적을 본다)." % (lost, 100 * lost / t))
    p("")
    p("| 조건 | 가운데 사람 | 폭 들어올 때 → 나갈 때 | 1등 그대로 | 들어올 때 1등의 틀린 틀 | 빛 앞 기다림(길게 기다린 5 %) |")
    p("| --- | --- | --- | --- | --- | --- |")
    for n in (12, 6):
        for h in (True, False):
            f = FLOW[(n, h)]
            p("| %d명 %s | %.1f초 | %.1f → %.1f초 | %.0f %% | %s | %.1f초(%.1f초 넘게) |" % (
                n, "감춘 정답" if h else "숨긴 것 없음", f["time"], f["span_in"], f["span_out"], f["kept"],
                "%.1f번" % f["lead_wrong"] if h else "—", f["wait"], f["wait_max"]))
    for n in (12, 6):
        f = FLOW_WIDE[n]
        p("- 손잡이(빛의 열린 때 +1초) %d명: 가운데 %.1f초, 폭 %.1f → %.1f초, 1등 그대로 %.0f %%, 기다림 %.1f초" % (
            n, f["time"], f["span_in"], f["span_out"], f["kept"], f["wait"]))
    p("")
    p("| 체크포인트 | 자리 (x, y, z) — y는 원석 마당 바닥에서 |")
    p("| --- | --- |")
    for n, (name, x, y, z) in enumerate(CHECKPOINTS):
        p("| %d %s | (%.1f, %.1f, %.1f) |" % (n, name, x, y, z))
    p("")
    p("| 떨어지는 곳 | 어디로 | 돌아오는 체크포인트 | 떨어진 값 |")
    p("| --- | --- | --- | --- |")
    for where, how, cp, value in FALLS:
        p("| %s | %s | %d %s | 약 %.0f초 |" % (where, how, cp, CHECKPOINTS[cp][0], value))
    p("")
    m = CAM
    w = m["where"]
    p("카메라(구조 단계와 같은 셈: OrbitCamera 기본값, 다락 · 선반 · 진열대 · 기둥 · 원석 더미 · 큰 숫돌이 가림):")
    p("- 걷는 길 가운데 왕관이 화면에 있는 몫 %.0f %%, 출구를 등지는 걸음 %.0f %%, 걸어서 12 m 안에서 90° 넘게 꺾이는 곳 %d" % (
        100 * m["crown_seen"], 100 * m["away"], m["big_turns"]))
    p("- 길 보임(12-18 기준 글의 셈): 앞으로 갈 40 m 가운데 화면에 보이는 길 %.0f %%, 끊김 없이 보이는 앞길 평균 %.0f m, 앞이 10 m도 안 보이는 자리 %.0f %% — 대계단 88 %% · 30 m · 7 %%, 천문대 75 %% · 24 m · 13 %%, 초상화 회랑 25 %% · 9 m · 64 %%" % (
        100 * m["ahead_share"], m["ahead_run"], 100 * m["ahead_short"]))
    p("- 입구에서: 왕관 %s, 첫 보석 %s" % (w(m["entry_crown"]), w(m["entry_first"])))
    for b in m["beams"]:
        p("- %s(%.0f m, +%.1f m): 빛 끝 %s · 거울 %s · 내린 뒤 %.0f° 돌아서 %s %s · 왕관 %s" % (
            b["name"], b["length"], b["rise"], w(b["land_xy"]),
            " · ".join(w(v) for v in b["via_xy"]) or "—", abs(b["turn"]), b["mark_name"], w(b["mark_fwd"]), w(b["crown_after"])))
    for k, seen in enumerate(m["frames_seen"]):
        p("- 프리즘 %d에서 가운데 틀을 보고 섰을 때 틀 셋: %s" % (k + 1, " / ".join(w(v) for v in seen)))
    for line in L:
        print(line)
    with io.open(NUMBERS, "w", encoding="utf-8", newline="\r\n") as f:
        f.write("\n".join(L) + "\n")


# ---------------------------------------------------------------- the drawing
INK, PAPER, MUTED = "#2b2622", "#fbf6ea", "#6a5f52"
PAVE, HEAP, DUST, VAT, WATER = "#ede5d3", "#cbbda4", "#ead9b4", "#8fa9b5", "#a9c9d8"
WOOD = ("#e7cfa6", "#dbbb88", "#cfa871")
TAN, GOLD, LIGHT, IRON, MIRROR = "#e9cf9c", "#c9972e", "#f2c230", "#6d6a66", "#a9c3cf"
RED, GREEN, BLUE, ORANGE, PURPLE = "#c8472f", "#3f8a4e", "#3f6fb5", "#e8853a", "#8a5cc2"
BEATS = (("①", "흔들 체", ORANGE), ("②", "받침대 톱니 (빛 1)", GOLD), ("③", "원석 톱 수레", RED),
         ("④", "거울판 도르래 (빛 2)", BLUE), ("⑤", "숫돌 줄 + 받이 틀 고리 (빛 3)", PURPLE),
         ("⑥", "⑥ ⑦ 프리즘 둘 — 따라붙는 구간", GREEN))
SNAP = 1.0                       # the clock time the plan shows the sieves and carts at


def esc(s):
    return str(s).replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def draw(path):
    out = []
    W, H = 1600, 1010
    S = 8.3                                          # px a metre on the plan
    PX, PY = 40.0, 104.0                             # the plan's top-left: north to the right, west up
    X = lambda z: PX + z * S
    Y = lambda x: PY + (x - HALL_X[0]) * S

    def text(x, y, s, size=11, fill=INK, bold=False, anchor="start", rotate=0):
        turn = ' transform="rotate(%d %.1f %.1f)"' % (rotate, x, y) if rotate else ""
        out.append('<text x="%.1f" y="%.1f" font-size="%s" fill="%s"%s text-anchor="%s"%s>%s</text>' % (
            x, y, size, fill, ' font-weight="bold"' if bold else "", anchor, turn, esc(s)))

    def box(x, y, w, h, fill, stroke=INK, sw=0.8, dash=None, opacity=None, rx=0):
        out.append('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" rx="%s" fill="%s" stroke="%s" stroke-width="%s"%s%s/>' % (
            x, y, w, h, rx, fill, stroke, sw, ' stroke-dasharray="%s"' % dash if dash else "",
            ' fill-opacity="%s"' % opacity if opacity is not None else ""))

    def rect(r, fill, stroke=INK, sw=0.8, dash=None, opacity=None):
        x0, x1, z0, z1 = r
        box(X(z0), Y(x0), (z1 - z0) * S, (x1 - x0) * S, fill, stroke, sw, dash, opacity)

    def line(x1, y1, x2, y2, stroke=INK, sw=1.0, dash=None, opacity=None):
        out.append('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="%s"%s%s stroke-linecap="round"/>' % (
            x1, y1, x2, y2, stroke, sw, ' stroke-dasharray="%s"' % dash if dash else "",
            ' stroke-opacity="%s"' % opacity if opacity is not None else ""))

    def circle(x, y, r, fill, stroke=INK, sw=1.0):
        out.append('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="%s" stroke="%s" stroke-width="%s"/>' % (x, y, r, fill, stroke, sw))

    def poly(pts, fill, stroke=INK, sw=0.8):
        out.append('<polygon points="%s" fill="%s" stroke="%s" stroke-width="%s"/>' % (
            " ".join("%.1f,%.1f" % q for q in pts), fill, stroke, sw))

    def polyline(pts, stroke, sw, dash=None):
        out.append('<polyline points="%s" fill="none" stroke="%s" stroke-width="%s"%s stroke-linejoin="round"/>' % (
            " ".join("%.1f,%.1f" % q for q in pts), stroke, sw, ' stroke-dasharray="%s"' % dash if dash else ""))

    def at(p):
        return X(p[2]), Y(p[0])

    def loft(strip, wing, fill):
        x0, x1, a, b = strip
        wx0, _, c, _ = wing
        pts = [(32.0, a), (32.0, b), (wx0, b), (wx0, c), (x0, c), (x0, a)]
        poly([(X(z), Y(x)) for x, z in pts], fill, INK, 1.2)

    t = budget_total()
    text(40, 36, "2-8 왕실 세공실 — 설계 v0.1 (R1123): 위에서 본 배치 · 길을 따라 본 높이 · 시간 예산", 22, INK, True)
    text(40, 60, "설계를 그린 것이지 게임 화면이 아니다 · 손계산 · 사람이 달려 본 적 없음 · 숫자는 jewel_workshop_layout.py 한 곳에 · "
                 "높이는 원석 마당 바닥에서 · 북쪽이 오른쪽, 서쪽이 위", 12, MUTED)
    text(40, 80, "사람 · 기물은 나오지 않는다 — 공방의 기계가 움직인다 · 빛줄기 · 빛나는 보석 · 틀의 꼭지 빛은 코드로(모델에 넣지 않음) · "
                 "체 · 톱 수레는 시계 %.0f초의 자리" % SNAP, 12, "#8a6a12")

    # ---- the plan
    rect((HALL_X[0], HALL_X[1], 0.0, HALL_Z), VAT, INK, 1.6)
    text(X(70), Y(-29), "연마 통 — 떨어지면 체크포인트로(KillVolume)", 12, "#f4f7f8", True, "middle")
    rect(SKYLIGHT, "none", "#f3dc82", 1.2, "7 5")
    text(X(SKYLIGHT[2]) + 6, Y(SKYLIGHT[0]) + 14, "천창 (%.0f m)" % CEILING, 10, "#fbefc0")
    rect(YARD, PAVE, INK, 1.0)
    for h in HEAPS:
        rect(h, HEAP, "#8a7b62", 0.8)
    text(X(19.5), Y(-1), "원석 더미 %.1f m" % HEAP_H, 10, "#5b5040", False, "middle")
    text(X(19.5), Y(1) + 2, "(못 잡음 — 막음)", 9, "#5b5040", False, "middle")
    text(X(15), Y(20), "원석 하역장 — 원석 더미", 10, "#5b5040", False, "middle")
    rect(BIG_STONE[:4], IRON, INK, 1.0)
    text(X((BIG_STONE[2] + BIG_STONE[3]) / 2), Y((BIG_STONE[0] + BIG_STONE[1]) / 2) + 4, "큰 숫돌", 10, "#f2efe9", True, "middle")
    for ln in LINES:
        name, (lx, lz), (dx, dz), n = ln
        rect(pit_rect(ln), DUST, "#9c8762", 1.0, "4 2")
        for k in range(n):
            c = LIP_GAP + SIEVE_L / 2.0 + k * (SIEVE_L + SIEVE_GAP) + sieve_shift(k, SNAP)
            cx, cz = lx + dx * c, lz + dz * c
            if dx:
                rect((cx - SIEVE_L / 2, cx + SIEVE_L / 2, cz - SIEVE_W / 2, cz + SIEVE_W / 2), "#d79b4e", INK, 0.9)
            else:
                rect((cx - SIEVE_W / 2, cx + SIEVE_W / 2, cz - SIEVE_L / 2, cz + SIEVE_L / 2), "#d79b4e", INK, 0.9)
    text(X(1.3) + 4, Y(-15), "체 줄 1 — 체 %d (서쪽으로 ↑)" % LINES[0][3], 10, "#6b4a1f", True, "middle", -90)
    text(X(21), Y(-23) + 12, "체 줄 2 — 체 %d (북쪽으로 →)" % LINES[1][3], 10, "#6b4a1f", True, "middle")
    # the yard's north parapet (open only at the first jewel's plate)
    line(X(YARD[3]), Y(-32), X(YARD[3]), Y(JEWEL1[0] - PLATE_R), "#5b5040", 2.6)
    line(X(YARD[3]), Y(JEWEL1[0] + PLATE_R), X(YARD[3]), Y(32), "#5b5040", 2.6)
    # lofts, shelf, stand
    for lf, fill in zip((SAW_LOFT, GRIND_LOFT, POLISH_LOFT), WOOD):
        loft(lf[0], lf[1], fill)
    rect(SHELF, TAN, INK, 1.2)
    rect(STAND, "#f1d98a", INK, 1.4)
    for lf, name in zip((SAW_LOFT, GRIND_LOFT, POLISH_LOFT), ("깎는 다락 %.1f m" % SAW_Y, "연마 다락 %.1f m" % GRIND_Y,
                                                              "광내는 다락 %.1f m" % POLISH_Y)):
        text(X(lf[0][2]) + 2, Y(32) + 14, name, 10.5, "#3d2f1f", True)
    text(X(SHELF[2]) + 2, Y(32) + 14, "북쪽 선반 %.1f m" % SHELF_Y, 10.5, "#3d2f1f", True)
    text(X((STAND[2] + STAND[3]) / 2), Y(STAND[0]) + 14, "왕관 진열대 %.0f m" % STAND_Y, 10.5, "#5a4410", True, "middle")
    cx, cy = at(CROWN)
    poly([(cx - 9, cy + 6), (cx - 9, cy - 4), (cx - 4.5, cy + 1), (cx, cy - 8), (cx + 4.5, cy + 1), (cx + 9, cy - 4), (cx + 9, cy + 6)], GOLD, INK, 1.0)
    # ③ carts: rails, carts at SNAP, the saws at the east wall
    for c, z in enumerate(CART_Z):
        line(X(z), Y(LOFT_X[0]), X(z), Y(LOFT_X[1]), IRON, 1.4, "3 2")
        xm = cart_x(c, SNAP)
        rect((xm - CART_LEN / 2, xm + CART_LEN / 2, z - CART_DEPTH / 2, z + CART_DEPTH / 2), "#b8a78c", INK, 1.0)
        circle(X(z), Y(xm), 5, "#8d7f6c", INK, 0.8)
        circle(X(z), Y(LOFT_X[1]) - 4, 4.5, "#e8e8e8", RED, 1.4)
    text(X(CART_Z[0]) - 8, Y(LOFT_X[1]) - 2, "톱", 9.5, RED, True, "end")
    # ⑤ the grindstone row: troughs and stones
    rect((LOFT_X[0], LOFT_X[1], ROW1_Z0, ROW1_Z1), WATER, "#2f6a8a", 1.0)
    rect((ROW2_X0, ROW2_X1, GRIND_LOFT[1][2], GRIND_LOFT[1][3]), WATER, "#2f6a8a", 1.0)
    for k in range(STONE_N):
        fill = "#7b5ea6" if k in WITH else "#9d978e"
        if k < ROW_SPLIT:
            z0 = ROW1_Z0 + k * STONE_PITCH
            rect((ROW_X - STONE_W / 2, ROW_X + STONE_W / 2, z0 + 0.15, z0 + STONE_PITCH - 0.15), fill, INK, 0.8)
        else:
            x1 = ROW2_X1 - (k - ROW_SPLIT) * STONE_PITCH
            rect((x1 - STONE_PITCH + 0.15, x1 - 0.15, ROW2_Z - STONE_W / 2, ROW2_Z + STONE_W / 2), fill, INK, 0.8)
    text(X(ROW1_Z0) + 2, Y(LOFT_X[0]) - 4, "물통 · 숫돌 %d (보라 = 함께 돎)" % STONE_N, 9.5, "#e9f2f6", True)
    # ⑤ end: the chain loop of beam 3's frame
    rect((LOFT_X[0] + 0.8, LOFT_X[1] - 0.8, POLISH_LOFT[0][2] + 0.4, POLISH_LOFT[0][2] + 3.4), "none", IRON, 1.2, "2 2")
    # mirrors
    for mr, name in ((MIRROR1, "거울 1 (흔들림)"), (MIRROR2, "거울 2 (고정)")):
        mx, my = at(mr)
        box(mx - 4, my - 15, 8, 30, MIRROR, INK, 1.0)
        text(mx, my - 19, name, 10, "#e9f2f6", True, "middle")
    # jewels, beams, frames
    for j in (JEWEL1, JEWEL2, JEWEL3):
        jx, jy = at(j)
        circle(jx, jy, PLATE_R * S, "#efe2c4", INK, 0.8)
    for j, mr, land in ((JEWEL1, None, LAND1), (JEWEL2, MIRROR1, LAND2), (JEWEL3, MIRROR2, LAND3)):
        pts = [at(j)] + ([at(mr)] if mr else []) + [at(land)]
        polyline(pts, LIGHT, 4.5)
        lx, ly = at(land)
        box(lx - 4, ly - 7, 8, 14, GOLD, INK, 1.0)
        jx, jy = at(j)
        poly([(jx, jy - 7), (jx + 6, jy), (jx, jy + 7), (jx - 6, jy)], "#7a4fbf", INK, 0.8)
    for prism, frames, right in ((PRISM1, SHELF_FRAMES, DRAWN_RIGHT[0]), (PRISM2, STAND_FRAMES, DRAWN_RIGHT[1])):
        px_, py_ = at(prism)
        for k, f in enumerate(frames):
            fx, fy = at(f)
            line(px_, py_, fx, fy, LIGHT, 3.0, None if k == right else "6 4", 0.95)
            box(fx - 4, fy - 6, 8, 12, GOLD if k == right else "#6b5a3e", INK, 1.0)
        poly([(px_, py_ - 8), (px_ + 7, py_ + 6), (px_ - 7, py_ + 6)], "#cfeaf4", INK, 1.0)
    # the walked way
    pts = []
    for p in WAY:
        if p[3] in AIR:
            if len(pts) > 1:
                polyline(pts, RED, 2.4, "7 4")
            pts = [] if p[3] == "via" else [at(p)]
            continue
        pts.append(at(p))
    if len(pts) > 1:
        polyline(pts, RED, 2.4, "7 4")
    # beat marks and checkpoints
    marks = (("①", (-14.0, 0, 5.0), ORANGE), ("②", JEWEL1, GOLD), ("③", (ROW_X, SAW_Y, CART_Z[1]), RED),
             ("④", JEWEL2, BLUE), ("⑤", (ROW_X, GRIND_Y, 86.0), PURPLE), ("⑥", PRISM1, GREEN), ("⑦", PRISM2, GREEN))
    for code, p, col in marks:
        mx, my = at(p)
        circle(mx - 15, my - 15, 10, col, "#ffffff", 1.5)
        text(mx - 15, my - 11, code, 12, "#ffffff", True, "middle")
    for n, (name, x, y, z) in enumerate(CHECKPOINTS):
        cx_, cy_ = X(z), Y(x)
        poly([(cx_, cy_ - 5), (cx_ + 5, cy_), (cx_, cy_ + 5), (cx_ - 5, cy_)], GREEN, "#ffffff", 1.0)
        text(cx_ + 6, cy_ + 12, "CP%d" % n, 9, "#174a22", True)
    ex, ey = at(EXIT)
    text(ex - 6, ey + 4, "출구 →", 11, INK, True, "end")
    ix, iy = at(WAY[0])
    text(ix + 6, iy - 4, "← 입구", 11, INK, True)
    line(X(110), Y(HALL_X[1]) + 30, X(130), Y(HALL_X[1]) + 30, INK, 1.8)
    text(X(120), Y(HALL_X[1]) + 44, "20 m", 10, INK, False, "middle")
    text(X(0), Y(HALL_X[1]) + 44, "북 →  ·  서 ↑", 10, MUTED)

    # ---- the time budget (right of the plan)
    bx, by = X(HALL_Z) + 26, PY + 10
    text(bx, by, "시간 예산 — 보통 한 명", 13, INK, True)
    text(bx, by + 24, "%.0f초 (%s)" % (t, clock(t)), 20, INK, True)
    text(bx, by + 44, "열두 명 ×%.2f → %.0f초" % (CROWD, t * CROWD), 10.5, MUTED)
    text(bx, by + 60, "흐름 모델 12명 가운데 사람 %.0f초" % FLOW[(12, True)]["time"], 10.5, MUTED)
    yy = by + 74
    cols = (("이동", "#c9b48f"), ("기다림", BLUE), ("실패", RED), ("읽기", "#a89a84"))
    scale = 3.6
    for r in ROWS:
        text(bx, yy + 10, r[0], 10, INK)
        xx = bx
        vals = (r[3] + r[4], r[5], r[6], r[7])
        for (lab, col), v in zip(cols, vals):
            if v > 0.05:
                box(xx, yy + 14, v * scale, 9, col, "none", 0)
                xx += v * scale
        text(xx + 4, yy + 22, "%.1f" % row_total(r), 9.5, INK)
        yy += 30
    xx = bx
    for lab, col in cols:
        box(xx, yy + 6, 10, 10, col, "none", 0)
        text(xx + 14, yy + 15, lab, 10, INK)
        xx += 66

    # ---- the height along the way
    top = Y(HALL_X[1]) + 86
    left, right = 70.0, 1570.0
    pw = right - left
    total3 = sum(dist3(a, b) if b[3] in AIR else flat(a, b) for a, b in zip(WAY, WAY[1:]))
    hs = 8.0
    base = top + 34 + STAND_Y * hs
    text(40, top, "길을 따라 본 높이 — 가로는 지나온 길(빛줄기 포함 %.0f m), 세로 1 m = %.0f px. 금빛 = 빛을 타고 옮겨 감(약 %.1f초) · 빨강 = 걷는 길" % (
        total3, hs, RIDE), 13, INK, True)
    box(left, base, pw, -VAT_Y * hs, VAT, "none", 0, None, 0.6)
    text(right - 4, base + -VAT_Y * hs - 2, "연마 통 (%.1f m)" % VAT_Y, 9.5, "#2f4f6a", False, "end")
    for yv in (0.0, SAW_Y, GRIND_Y, POLISH_Y, SHELF_Y, STAND_Y):
        line(left, base - yv * hs, right, base - yv * hs, "#ddd2bd", 0.7)
        text(left - 6, base - yv * hs + 4, "%.1f" % yv, 9.5, MUTED, False, "end")
    acc = 0.0
    prev = WAY[0]
    last = -1e9
    for k, p in enumerate(WAY[1:], 1):
        d = dist3(prev, p) if p[3] in AIR else flat(prev, p)
        x0_, x1_ = left + acc / total3 * pw, left + (acc + d) / total3 * pw
        air = p[3] in AIR
        line(x0_, base - prev[1] * hs, x1_, base - p[1] * hs, LIGHT if air else RED, 4.5 if air else 2.6)
        if p[4] and p[3] not in ("via", "beam"):
            up = 22 if x1_ - last < 70 else 10
            text(x1_, base - p[1] * hs - up, p[4], 9.5, INK, False, "middle")
            last = x1_
        if p[3] == "beam":
            text((x0_ + x1_) / 2.0 + 10, base - (prev[1] + p[1]) / 2.0 * hs + 14, p[4], 9.5, "#8a6a12", True, "start")
        acc += d
        prev = p

    # ---- legend
    ly = H - 52
    xx = 40
    for code, name, col in BEATS:
        circle(xx + 9, ly - 4, 9, col, "#ffffff", 1.2)
        text(xx + 9, ly, code, 10, "#ffffff", True, "middle")
        text(xx + 22, ly, name, 11, INK)
        xx += 36 + 11 * len(name) * 0.92
    text(40, ly + 22, "빨간 점선 = 걷는 길 · 금빛 = 빛줄기(프리즘의 점선 = 틀린 갈래, 그림은 가운데를 맞는 틀로 그림) · 초록 마름모 = 체크포인트 · "
                      "회갈색 = 원석 더미(막음) · 모래색 점선 = 보석 가루 구덩이(%.1f m) · 파랑 = 연마 통 · 하늘색 = 숫돌 물통" % PIT_D, 11, "#4d4334")
    text(40, ly + 40, "쉬운 길(낙오자 구제): 체가 멈추고 테의 접이 판이 틈을 덮는다 · 빛 셋은 틀에 멈춰 늘 켜짐 · 톱 수레는 톱 앞에 선다 · "
                      "숫돌이 멈추고 물통 벽에서 덮개 판이 밀려 나온다 · 프리즘의 틀은 모두 걸쇠가 걸린다", 11, "#1f5a2c")
    svg = ['<svg xmlns="http://www.w3.org/2000/svg" width="%d" height="%d" viewBox="0 0 %d %d" font-family="Malgun Gothic, Apple SD Gothic Neo, sans-serif">' % (W, H, W, H),
           '<rect width="%d" height="%d" fill="%s"/>' % (W, H, PAPER)] + out + ["</svg>"]
    io.open(path, "w", encoding="utf-8", newline="\n").write("\n".join(svg) + "\n")
    return W, H


if __name__ == "__main__":
    report()
    if len(sys.argv) > 1:
        print("drawn %s (%d x %d)" % ((sys.argv[1],) + draw(sys.argv[1])))

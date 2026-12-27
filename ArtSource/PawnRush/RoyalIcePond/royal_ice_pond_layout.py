# -*- coding: utf-8 -*-
# 1-6 Royal Ice Pond (R1120) - the design step, v0.1: structure B with the recommended devices
# (user 12-20: "B로 진행", then "권하는 짝으로").
# The one place for the design's numbers: the layout (coordinates), each device's clock ("where is it at time t" - the
# graybox's C# clock functions are their pair), the waits those clocks give, the time budget, the catch-up's two-runner
# model, the flow model (the fun check) and the layout sheet. Nobody has run any of this - the times are hand estimates.
#
#   python royal_ice_pond_layout.py [layout.svg]
# writes royal_ice_pond_layout_numbers.txt (CRLF) next to this script and, given a path, the layout sheet.
# Heights: the ice is 0 (as in the concept and the proposal). The section frame puts the entry threshold at the origin,
# so the prefab's y is this y - 4.4 (ice -4.4, exit +4.4).
import io, math, os, random, re, sys
from heapq import heappush, heappop

HERE = os.path.dirname(os.path.abspath(__file__))

# ---------------------------------------------------------------- the pawn (skill references/numbers.md)
RUN, SPRINT, CLIMB, TOP_OUT = 2.5, 3.6, 1.2, 0.45     # m/s, m/s, m/s up a wall, s over the top
ROOK = 0.7                                          # a rook climbs at 0.7x (course 1 is all pawns; listed anyway)
STAMINA = 8.0                                       # s of climbing
WATER = 5.0                                         # WaterZone.respawnDelay
GET_UP = 1.2                                        # down after a fall over 4.1 m (a guess)
CROWD = 1.12                                        # twelve people, the skill's congestion factor
READ = 0.5                                          # reading a device's warning before stepping in (a guess)
LEAD = 10.0                                         # the leader enters the catch-up 10 s ahead
SAMPLES = 4000                                      # arrival phases tried per device
SEED = 1120

# ---------------------------------------------------------------- the pond (x east, z north, y up; ice = 0)
C = (0.0, 64.0)                                     # the pond's centre (the pavilion)
R_RIM, R_BANK, R_ICE_OUT, R_ICE_IN, R_MOAT, R_PAV = 54.0, 43.0, 35.0, 20.0, 11.5, 5.0
BANK_Y, HILL_Y, EAVE_Y, ROOF_TOP, CROWN_Y, VAULT_Y, DECK_Y, TOWER_TOP = 4.4, 6.6, 3.0, 4.1, 5.2, 6.6, 8.8, 15.0
WATER_Y = -0.3
BAND = (90.0, 272.0)                                # the ice band the saws left: these angles (0 = east, 90 = north), r 20 - 35
R_RUN = 24.0                                        # where people run on the band (inside its middle: they cut the curve)
BANK_RUN = 46.5                                     # where people run on the east bank (stone strip r 43 - 50)
BANK_PATH = (43.0, 50.0)


def P(r, deg, y=0.0):
    a = math.radians(deg)
    return (C[0] + r * math.cos(a), y, C[1] + r * math.sin(a))


def polar(x, z):
    dx, dz = x - C[0], z - C[1]
    return math.hypot(dx, dz), math.degrees(math.atan2(dz, dx)) % 360.0


def dist(a, b):
    return math.sqrt(sum((a[i] - b[i]) ** 2 for i in range(3)))


# ---------------------------------------------------------------- ① sled start (가): the chain hauls empty sleds up, one leaves every 2 s
ENTRY = (0.0, BANK_Y, 0.0)
YARD = (-18.0, 18.0, 0.0, 21.0)                      # x0, x1, z0, z1 at 4.4 (north edge = the bank wall over the moat)
HILL = (-4.5, 4.5, 12.0, 18.0)                       # the sled hill's deck at 6.6
RAMP = (5.0, 12.0)                                   # the walk up: 2.2 m over 7 m (17.4 deg)
GATE = (0.0, HILL_Y, 17.5)                           # the start gate (the latch)
CHUTE_FOOT = (-1.6, 0.0, 31.0)                       # the chute meets the ice (27 deg, over the moat on trestles)
LAND = P(R_RUN, 258.0)                               # the sled stops in the landing yard and tips its riders out
SLED_EVERY, SLED_SEATS, BOARD = 2.0, 4, 1.0          # s between sleds, seats, s to get in
SLED_V, BELLY_V = 6.0, 4.0                           # m/s on the run (a guess), belly-sliding down it without a sled (a guess)
SLED_LEN = dist(GATE, CHUTE_FOOT) + dist(CHUTE_FOOT, LAND)


def sled(t, k):
    # sled k leaves the gate at k * SLED_EVERY; metres down the run at t (None before it leaves or after it stopped)
    s = SLED_V * (t - k * SLED_EVERY)
    return s if 0.0 <= s <= SLED_LEN else None


# ---------------------------------------------------------------- ② ice saws (다): two radial rails across the band, the strip behind the saw opens
RAILS = (240.0, 214.0)                               # angles of the two rails (r 20 - 35)
RAIL_LEN = R_ICE_OUT - R_ICE_IN                      # 15 m, s = 0 at the inner end
SAW_V, SAW_PAUSE = 3.0, 1.5                          # m/s, s at each end
SAW_OPEN = 4.0                                       # the 2 m strip the saw just cut lies tilted open this long, then floats back
STRIP = 2.0
SAW_CYCLE = 2.0 * (RAIL_LEN / SAW_V + SAW_PAUSE)     # 13 s
SAW_SHIFT = (0.0, 6.5)                               # the second cart runs half a cycle behind the first
CROSS_S = R_RUN - R_ICE_IN                           # where the path crosses each rail (4 m from the inner end)
CROSS_T = (STRIP + 1.0) / RUN                        # on the strip line (2 m + a body)
SAW_CLEAR = 2.5                                      # the cart must be this far along the rail while one crosses


def saw_cart(t, i):
    u = (t - SAW_SHIFT[i]) % SAW_CYCLE
    run = RAIL_LEN / SAW_V
    if u < SAW_PAUSE:
        return 0.0
    if u < SAW_PAUSE + run:
        return SAW_V * (u - SAW_PAUSE)
    if u < 2 * SAW_PAUSE + run:
        return RAIL_LEN
    return RAIL_LEN - SAW_V * (u - 2 * SAW_PAUSE - run)


def saw_open(t, i, s):
    # open if the cart passed s less than SAW_OPEN ago (passes: outward at PAUSE + s/v, back at 2 PAUSE + L/v + (L - s)/v)
    u = (t - SAW_SHIFT[i]) % SAW_CYCLE
    run = RAIL_LEN / SAW_V
    passes = (SAW_PAUSE + s / SAW_V, 2 * SAW_PAUSE + run + (RAIL_LEN - s) / SAW_V)
    for p in passes:
        for k in (0.0, -SAW_CYCLE):
            if 0.0 <= u - (p + k) < SAW_OPEN:
                return True
    return False


# ---------------------------------------------------------------- ③ skating carousel (마): six handles on a 14 m frame, a turn in 10 s, clockwise
LANE = (58.5, 69.5)                                  # the cut lane across the band (z), 11 m of water
K = (-27.5, 64.0)                                    # the pivot, on a pier in the lane
ARMS, R_ARM, TURN = 6, 7.0, 10.0
HANDLE_Y = 1.9                                       # the handle's bar (a standing pawn reaches 2.0 m)
GRAB_AT, LET_GO = 270.0, 110.0                       # deg: grabbed over the near ice (south), let go over the far ice (north)
OVER_FAR = math.degrees(math.asin((LANE[1] - K[1]) / R_ARM))   # the tip is over the far ice from 180 - a down to a
RIDE_T = (GRAB_AT - LET_GO) / 360.0 * TURN
LET_GO_WINDOW = (180.0 - 2 * OVER_FAR) / 360.0 * TURN
TIP_V = 2 * math.pi * R_ARM / TURN
GRAB = (K[0], 0.0, K[1] - R_ARM)                     # where one stands to catch a handle
RELEASE = (K[0] + R_ARM * math.cos(math.radians(LET_GO)), HANDLE_Y, K[1] + R_ARM * math.sin(math.radians(LET_GO)))
SLIDE_STOP = 2.4                                     # metres slid on the ice after letting go (slip: stopping comes slowly)
_v = (math.sin(math.radians(LET_GO)), -math.cos(math.radians(LET_GO)))
SLID = (RELEASE[0] + SLIDE_STOP * _v[0], 0.0, RELEASE[2] + SLIDE_STOP * _v[1])
WINDMILL_W = P(48.5, 180.0, BANK_Y)                  # the west bank's windmill turns the frame through a shaft


def arm_angle(t, j):
    # arm j's angle (deg) at t; arm 0 is over the grab spot at t = 0
    return (GRAB_AT - 360.0 * t / TURN + 360.0 / ARMS * j) % 360.0


# ---------------------------------------------------------------- ④ floes (바) and the eave snow sweep (사)
JETTY = (95.0, 4.0)                                  # an uncut tongue of ice from the band to the pavilion moat: angle, width
RINGS = {"out": (10.0, 10, -0.5), "in": (7.0, 7, 0.5)}   # floe ring: radius, floes, speed (m/s, - = clockwise)
FLOE = 2.0                                           # square floes; jetty end 0.5 m - outer ring - 1.0 m - inner ring - 1.0 m - wall
SNOW_R, SNOW_TURN, SNOW_FALL = 3.8, 8.0, 0.4         # the sweep cart's ring rail on the roof, a turn (s), snow falling at one spot (s)
EAVE_CLIMB = EAVE_Y / CLIMB + TOP_OUT
FINIAL = (0.0, ROOF_TOP + 1.6, C[1])                 # the finial's wind vane turns the two paddles under the pavilion and the sweep cart


def floe_angle(t, ring, k):
    r, n, v = RINGS[ring]
    return (360.0 / n * k + math.degrees(v / r) * t) % 360.0


def snow_angle(t):
    return (-360.0 * t / SNOW_TURN) % 360.0         # the cart goes round clockwise


# ---------------------------------------------------------------- ⑤ glazed bridge (아): the sprinkler at the crown glazes the top 8 m, the sand cart follows
BRIDGE_A = 14.0                                      # the bridge's bearing from the pavilion
BR = [(R_PAV, EAVE_Y), (14.0, 3.8), (22.0, CROWN_Y), (R_BANK + 0.5, BANK_Y)]   # (r, y) along the bridge: roof edge, glaze foot, crown, bank
BRIDGE_W = 4.0                                       # no parapet
GLAZE_LEN = BR[2][0] - BR[1][0]                      # 8 m below the crown
GLAZE_DEG = math.degrees(math.atan2(BR[2][1] - BR[1][1], GLAZE_LEN))
GLAZE_CYCLE, GLAZE_HOLD, SHEET_V, SAND_V = 10.0, 4.0, 8.0, 8.0   # both carts run down the rail in 1 s
GLAZE_PUSH = 2.5                                     # m/s down the slope while on glaze (IWindReceiver.Blow) + the slip


def glazed(t, d):
    # d = metres below the crown. The spray starts at the crown each cycle and the water sheet runs down at SHEET_V;
    # the sand cart leaves the crown GLAZE_HOLD later and runs down at SAND_V.
    u = t % GLAZE_CYCLE
    for k in (0.0, -GLAZE_CYCLE):
        if d / SHEET_V <= u - k < GLAZE_HOLD + d / SAND_V:
            return True
    return False


# ---------------------------------------------------------------- ⑥ catch-up A: the ice house's loading hatches under straw mats
VAULT_MID = 44.0                                     # the vault (a half-buried ice house) across the east bank strip r 43 - 50
ROWS, MAT_D, MAT_W, RIB_D = 5, 2.6, 3.5, 0.8         # rows of two mats; a mat is 3.5 (across) x 2.6 (along); ribs 0.8 m
PITCH = MAT_D + RIB_D
FIELD = ROWS * PITCH + RIB_D                         # rib 1 .. rib 6
ROW_WALK = PITCH / RUN                               # rib to rib once the row is known
CHOOSE = 0.5                                         # standing on a rib to pick, while the row is hidden
SAG = 0.3                                            # the body's middle over a mat this long, then it sags
HATCH_FALL = 3.0                                     # down the block chute inside, out of the loading door with the blocks
HATCH_BACK = 2.0                                     # from the door up the side stairs to rib 1
VAULT_A0 = VAULT_MID - math.degrees(FIELD / 2 / BANK_RUN)
VAULT_A1 = VAULT_MID + math.degrees(FIELD / 2 / BANK_RUN)
STAIR_DEG = math.degrees(3.0 / BANK_RUN)


REWALK = PITCH / SPRINT                              # back over the rows already shown: the right mats are known, so one sprints


def hatch_cost(row):
    return HATCH_FALL + HATCH_BACK + REWALK * row


# ---------------------------------------------------------------- ⑦ tower lattice (파): the lift chain hauls sled carriers up the lattice
TOWER = (-6.0, 6.0, 110.0, 122.0)                    # x0, x1, z0, z1; deck 8.8, roof 15
LATTICE = (2.0, 5.0)                                 # x of the lattice on the south face (3 m: the carrier sweeps all of it)
LATTICE_H = DECK_Y - BANK_Y
LIFT_EVERY, LIFT_V = 5.0, 2.0                        # a carrier every 5 s at 2 m/s
LIFT_CLEAR = 0.5                                     # the carrier ahead must be this far up before one grabs
LATTICE_CLIMB = LATTICE_H / CLIMB + TOP_OUT
EXIT = (0.0, DECK_Y, 132.0)


def carrier(t, k):
    # carrier k's top edge passes the lattice foot at k * LIFT_EVERY; its height above the foot (None when not on the face)
    h = LIFT_V * (t - k * LIFT_EVERY)
    return h if 0.0 <= h <= LATTICE_H + 1.2 else None


# ---------------------------------------------------------------- waits: each device's clock tried at many arrival phases
def mean(xs):
    return sum(xs) / max(len(xs), 1)


def first_ok(t0, ok, step=0.02, limit=40.0):
    w = 0.0
    while w < limit and not ok(t0 + w):
        w += step
    return w


def wait_saw(i):
    def ok(t):
        for k in range(int(CROSS_T / 0.05) + 1):
            tt = t + k * 0.05
            if saw_open(tt, i, CROSS_S) or abs(saw_cart(tt, i) - CROSS_S) < SAW_CLEAR:
                return False
        return True
    rnd = random.Random(SEED + i)
    return mean([first_ok(rnd.uniform(0, SAW_CYCLE), ok) for _ in range(SAMPLES)])


def wait_grab():
    return TURN / ARMS / 2.0


def floe_near(t, ring, ang, half):
    r, n, v = RINGS[ring]
    for k in range(n):
        d = (floe_angle(t, ring, k) - ang + 180.0) % 360.0 - 180.0
        if abs(math.radians(d)) * r < half:
            return k
    return None


def wait_floes():
    # at the jetty end: an outer floe alongside (its middle within 1.5 m of the jetty's); ride it until an inner floe is
    # alongside (within 0.8 m); hop; then onto the wall - wait if the snow curtain would reach this angle within the climb
    rnd = random.Random(SEED + 7)
    w_out, w_in, w_snow = [], [], []
    for _ in range(SAMPLES):
        t0 = rnd.uniform(0, 600.0)
        a = first_ok(t0, lambda t: floe_near(t, "out", JETTY[0], 1.5) is not None, 0.05)
        t1 = t0 + a + 0.6
        k = floe_near(t1 - 0.6, "out", JETTY[0], 1.5)
        b = first_ok(t1, lambda t: floe_near(t, "in", floe_angle(t, "out", k), 0.8) is not None, 0.05)
        t2 = t1 + b + 0.6
        ang = floe_angle(t2, "out", k)

        def clear(t):
            for j in range(int((EAVE_CLIMB + 0.3) / 0.05) + 1):
                d = (snow_angle(t + j * 0.05) - ang + 180.0) % 360.0 - 180.0
                if abs(math.radians(d)) * R_PAV < 0.9:
                    return False
            return True
        c = first_ok(t2, clear, 0.05)
        w_out.append(a)
        w_in.append(b)
        w_snow.append(c)
    return mean(w_out), mean(w_in), mean(w_snow)


def wait_glaze():
    run_t = GLAZE_LEN / RUN

    def ok(t0):
        for k in range(int(run_t / 0.05) + 1):
            d = GLAZE_LEN - RUN * k * 0.05
            if glazed(t0 + k * 0.05, max(d, 0.0)):
                return False
        return True
    rnd = random.Random(SEED + 5)
    ws = [first_ok(rnd.uniform(0, GLAZE_CYCLE), ok) for _ in range(SAMPLES)]
    safe = sum(1 for i in range(1000) if ok(i * GLAZE_CYCLE / 1000.0)) / 1000.0 * GLAZE_CYCLE
    return mean(ws), safe


def wait_lattice():
    def ok(t0):
        # the carrier ahead is LIFT_CLEAR up; the next one must not reach the climber before they are over the top
        prev = math.floor(t0 / LIFT_EVERY)
        if LIFT_V * (t0 - prev * LIFT_EVERY) < LIFT_CLEAR:
            return False
        nxt = prev + 1
        steps = int(LATTICE_CLIMB / 0.05) + 1
        for j in range(steps + 1):
            t = t0 + j * 0.05
            feet = min(CLIMB * (t - t0), LATTICE_H)
            top = LIFT_V * (t - nxt * LIFT_EVERY)
            if top >= feet and top >= 0.0:
                return False
        return True
    rnd = random.Random(SEED + 9)
    ws = [first_ok(rnd.uniform(0, LIFT_EVERY), ok) for _ in range(SAMPLES)]
    safe = sum(1 for i in range(1000) if ok(i * LIFT_EVERY / 1000.0)) / 1000.0 * LIFT_EVERY
    return mean(ws), safe


W_SAW = [wait_saw(0), wait_saw(1)]
W_GRAB = wait_grab()
W_OUT, W_IN, W_SNOW = wait_floes()
W_GLAZE, GLAZE_SAFE = wait_glaze()
W_LIFT, LIFT_SAFE = wait_lattice()
SAW_CLOSED_AT = sum(1 for k in range(1300) if not saw_open(k * SAW_CYCLE / 1300.0, 0, CROSS_S)) / 1300.0

# ---------------------------------------------------------------- the way: (point, how it is reached from the one before, stage)
STAGES = ["입구 → ① 출발 문", "① 썰매 출발대", "② 얼음 톱", "③ 스케이트 회전 틀", "스케이트 마당",
          "④ 얼음 조각 · 처마", "⑤ 빙판 다리", "동쪽 둑", "⑥ 반입 구멍", "⑦ 탑 격자 → 출구"]
STAGE_WHERE = ["입구 마당 → 썰매 언덕", "출발 문 → 착지 마당", "착지 마당 → 물길 앞", "물길 건너기(매달려)",
               "→ 얼음 혀 끝", "→ 정자 지붕", "지붕 → 동쪽 둑", "→ 빙고 계단", "빙고 지붕 위", "→ 갑판 → 출구"]


def arc(r, a0, a1, y=0.0, step=5.0):
    n = max(1, int(abs(a1 - a0) / step + 0.5))
    return [P(r, a0 + (a1 - a0) * i / n, y) for i in range(1, n + 1)]


SAW_END = 180.0 + math.degrees(math.asin((C[1] - LANE[0]) / R_RUN))   # where the path meets the lane's near edge


def build_way():
    w = [(ENTRY, "start", 0)]
    add = lambda p, kind, st: w.append((p, kind, st))
    add((0.0, BANK_Y, RAMP[0]), "run", 0)
    add((0.0, HILL_Y, RAMP[1]), "run", 0)
    add(GATE, "run", 0)
    add(CHUTE_FOOT, "ride", 1)
    add(LAND, "ride", 1)
    for p in arc(R_RUN, 258.0, SAW_END):
        add(p, "run", 2)
    add(GRAB, "run", 2)
    a = GRAB_AT
    while a - 15.0 > LET_GO:
        a -= 15.0
        add((K[0] + R_ARM * math.cos(math.radians(a)), HANDLE_Y, K[1] + R_ARM * math.sin(math.radians(a))), "ride", 3)
    add(RELEASE, "ride", 3)
    add(SLID, "ride", 3)
    add(P(R_RUN, 150.0), "run", 4)
    for p in arc(R_RUN, 150.0, JETTY[0]):
        add(p, "run", 4)
    add(P(R_MOAT, JETTY[0]), "run", 4)
    add(P(RINGS["out"][0], JETTY[0]), "floe", 5)
    add(P(RINGS["in"][0], JETTY[0]), "floe", 5)
    add(P(R_PAV, JETTY[0]), "floe", 5)
    add(P(R_PAV, JETTY[0], EAVE_Y), "climb", 5)
    add(P(2.5, 55.0, ROOF_TOP - 0.5), "run", 6)
    for r, y in BR:
        add(P(r, BRIDGE_A, y), "run", 6)
    add(P(BANK_RUN, BRIDGE_A, BANK_Y), "run", 6)
    for p in arc(BANK_RUN, BRIDGE_A, VAULT_A0 - STAIR_DEG, BANK_Y):
        add(p, "run", 7)
    add(P(44.2, VAULT_A0 - STAIR_DEG * 0.6, BANK_Y), "run", 8)    # the side stairs' foot, beside the loading door
    add(P(48.0, VAULT_A0 - STAIR_DEG * 0.6, VAULT_Y), "run", 8)   # up the steep side stairs, across the field: no run-up
    add(P(BANK_RUN, VAULT_A0 + 0.6, VAULT_Y), "run", 8)           # onto rib 1
    add(P(BANK_RUN, VAULT_A1, VAULT_Y), "run", 8)
    add(P(BANK_RUN, VAULT_A1 + STAIR_DEG, BANK_Y), "run", 8)
    for p in arc(BANK_RUN, VAULT_A1 + STAIR_DEG, 66.0, BANK_Y):
        add(p, "run", 9)
    foot = ((LATTICE[0] + LATTICE[1]) / 2, BANK_Y, TOWER[2] - 0.6)
    add(foot, "run", 9)
    add((foot[0], DECK_Y, TOWER[2] + 0.63), "climb", 9)
    add((0.0, DECK_Y, 116.0), "run", 9)
    add(EXIT, "run", 9)
    return w


WAY = build_way()


def stage_lengths():
    out = [{"run": 0.0, "ride": 0.0, "climb": 0.0, "floe": 0.0, "ice": 0.0} for _ in STAGES]
    for (a, _k0, _s0), (b, kind, st) in zip(WAY, WAY[1:]):
        if kind == "climb":
            out[st]["climb"] += b[1] - a[1]
            continue
        d = dist(a, b)
        out[st][kind] += d
        if kind in ("run", "floe") and a[1] <= 0.01 and b[1] <= 0.01:
            out[st]["ice"] += d
    return out


LEN = stage_lengths()
PATH_LEN = sum(dist(a, b) for (a, _k, _s), (b, _k2, _s2) in zip(WAY, WAY[1:]))
ICE_LEN = sum(s["ice"] for s in LEN)

# ---------------------------------------------------------------- per stage: device waits, chances to fail and what a fail costs
CP = [("0", "입구 마당", ENTRY),
      ("1", "착지 마당(얼음, 썰매가 멈추는 곳)", LAND),
      ("2", "두 톱 레일 사이", P(R_RUN, 227.0)),
      ("3", "물길 앞(회전 틀을 잡는 자리)", (GRAB[0] + 1.5, 0.0, GRAB[2] - 1.0)),
      ("4", "스케이트 마당 들머리(놓고 내린 곳)", P(26.0, 160.0)),
      ("5", "얼음 혀 뿌리", P(R_ICE_IN, JETTY[0])),
      ("6", "정자 지붕", P(2.0, 50.0, ROOF_TOP - 0.4)),
      ("7", "동쪽 둑, 빙고 앞", P(BANK_RUN, VAULT_A0 - 6.0, BANK_Y)),
      ("8", "탑 갑판(출구 앞)", (0.0, DECK_Y, 116.0))]

# (stage, code, what waits, mean wait (s), chance to fail, cost of a fail (s), what the fail is)
SAW_COST = WATER + 5.0 / RUN
FLOE_COST = WATER + 9.0 / RUN + W_OUT + W_IN
DEV = [
    (1, "가", "자리 난 썰매(2초마다 넷)", SLED_EVERY / 2 + BOARD, 0.30, SLED_LEN / BELLY_V - SLED_LEN / SLED_V,
     "썰매 문에서 밀려나 배로 미끄러져 내려감"),
    (2, "다", "톱 레일 1 — 띠가 붙고 수레가 비킬 때", W_SAW[0], 0.15, SAW_COST + W_SAW[0], "열린 띠로 미끄러져 물(체크포인트 1)"),
    (2, "다", "톱 레일 2 — 같음(반 주기 늦게)", W_SAW[1], 0.15, SAW_COST + W_SAW[1], "열린 띠로 미끄러져 물(체크포인트 2)"),
    (3, "마", "손잡이(1.7초마다 하나)", W_GRAB, 0.20, WATER + 2.0 / RUN + W_GRAB + RIDE_T, "일찍 놓아 물길로(체크포인트 3에서 다시 잡음)"),
    (4, "–", "없음(미끄러운 굽은 길)", 0.0, 0.05, WATER + 6.0, "굽이에서 미끄러져 물(체크포인트 4)"),
    (5, "바", "바깥 조각이 얼음 혀 끝에", W_OUT, 0.15, FLOE_COST, "조각에서 미끄러지거나 기운 조각에서 떨어져 물(체크포인트 5)"),
    (5, "바", "안쪽 조각이 나란히", W_IN, 0.10, FLOE_COST, "같음"),
    (5, "사", "눈 쓸개 수레가 지나가기를", W_SNOW, 0.12, FLOE_COST + W_SNOW + 1.5, "처마에서 눈을 맞고 물로(체크포인트 5)"),
    (6, "아", "모래가 깔린 오르막(8 m)", W_GLAZE, 0.25, 1.6 + GLAZE_LEN / GLAZE_PUSH + W_GLAZE, "빙판에 걸려 빙판 발치까지 되밀림"),
    (6, "아", "— 다리 밖으로(난간 없음)", 0.0, 0.06, WATER + 9.0 / RUN + W_GLAZE, "밀리거나 미끄러져 물(체크포인트 6)"),
    (9, "파", "걸이가 지나간 틈", W_LIFT, 0.20, GET_UP + W_LIFT + 2.0, "걸이에 쓸려 둑으로 떨어짐(4.4 m 넘으면 넘어짐)"),
]
READS = {1: READ, 2: 2 * READ, 3: READ, 5: 2 * READ, 6: READ, 9: READ}
RIB_EXTRA = 0.0                                       # walking the known ribs costs nothing over running (the field is run)


def budget():
    rows = []
    for st, name in enumerate(STAGES):
        L = LEN[st]
        move = L["run"] / RUN + L["floe"] / RUN + (L["climb"] / CLIMB + TOP_OUT if L["climb"] else 0.0)
        if st == 1:
            move += SLED_LEN / SLED_V
        if st == 3:
            move += RIDE_T + 0.6
        wait = sum(d[3] for d in DEV if d[0] == st)
        fail = sum(d[4] * d[5] for d in DEV if d[0] == st)
        read = READS.get(st, 0.0)
        total = move + wait + fail + read
        rows.append({"st": st, "name": name, "where": STAGE_WHERE[st], "m": L["run"] + L["ride"] + L["floe"] + L["climb"],
                     "move": move, "wait": wait, "fail": fail, "read": read, "total": total})
    return rows


BUDGET = budget()
TOTAL = sum(r["total"] for r in BUDGET)


# ---------------------------------------------------------------- the catch-up: two-runner model (skill references/catch-up.md)
def dist_pairs(costs, const):
    # one right of two in each row, the leader wrong half the time; const = what the leader always spends (choosing)
    out = []
    n = len(costs)
    for mask in range(1 << n):
        out.append((const + sum(costs[i] for i in range(n) if mask >> i & 1), 0.5 ** n, mask == 0))
    return out


def follow(dist_, lead=LEAD):
    gap = sum(p * max(0.0, lead - lost) for lost, p, _ in dist_)
    caught = sum(p for lost, p, _ in dist_ if lost >= lead)
    never = sum(p for _lost, p, right in dist_ if right)
    alone = sum(p * lost for lost, p, _ in dist_)
    return gap, caught, never, alone


ROW_COST = [SAG + hatch_cost(r) for r in range(ROWS)]   # what a wrong mat in row r costs the leader over the follower
HATCH = follow(dist_pairs(ROW_COST, ROWS * CHOOSE))

# ---------------------------------------------------------------- flow model (the fun check)
ROUNDS = 300


def flow_sim(n, hidden=True, rounds=ROUNDS, seed=SEED):
    # n pawns start together (0 - 3 s apart: this is the first section of a round). Running speed x0.9 - 1.1, device
    # skill x0.6 - 1.4 (waits and chances to fail), every device shakes it x0.7 - 1.3. ① boards the next sled with a free
    # seat (or belly-slides if that is more than 2 s away), ⑥ plays the hidden hatches: whoever steps on a mat first shows
    # that row to everyone after (the open hatch's cold mist, the footprints on the right mat).
    rnd = random.Random(seed)
    keys = ("median", "spread6", "spread_out", "third6", "third_out", "sled_wait")
    res = {k: [] for k in keys}
    first_kept = belly = 0

    def stretch(i, st, speed, skill):
        r = BUDGET[st]
        dt = (r["move"]) * (1.0 if st in (1, 3) else 1.0 / speed[i]) + r["read"]
        for d in DEV:
            if d[0] != st or st == 1:
                continue
            dt += d[3] * skill[i] * rnd.uniform(0.7, 1.3)
            if rnd.random() < min(0.9, d[4] * skill[i]):
                dt += d[5]
        return dt

    for _ in range(rounds):
        speed = [rnd.uniform(0.9, 1.1) for _ in range(n)]
        skill = [rnd.uniform(0.6, 1.4) for _ in range(n)]
        t = [rnd.uniform(0.0, 3.0) for _ in range(n)]
        start = list(t)
        for i in range(n):
            t[i] += stretch(i, 0, speed, skill)
        phase = rnd.uniform(0.0, SLED_EVERY)
        seats = {}
        for i in sorted(range(n), key=lambda j: t[j]):
            ready = t[i] + BOARD * skill[i]
            if rnd.random() < min(0.9, DEV[0][4] * skill[i]):
                ready += 1.0
            k = math.ceil((ready - phase) / SLED_EVERY)
            while seats.get(k, 0) >= SLED_SEATS:
                k += 1
            leave = phase + k * SLED_EVERY
            if leave - ready > 2.0:
                belly += 1
                t[i] = ready + SLED_LEN / BELLY_V + BUDGET[1]["read"]
            else:
                seats[k] = seats.get(k, 0) + 1
                res["sled_wait"].append(leave - t[i])
                t[i] = leave + SLED_LEN / SLED_V + BUDGET[1]["read"]
        for st in range(2, 8):
            for i in range(n):
                t[i] += stretch(i, st, speed, skill)
        at6 = list(t)
        first6 = min(range(n), key=lambda j: at6[j])
        right = [rnd.randrange(2) for _ in range(ROWS)]
        known = [not hidden] * ROWS
        heap = [(at6[i] + 0.0, i, 0) for i in range(n)]
        done = [0.0] * n
        while heap:
            now, i, row = heappop(heap)
            if row == ROWS:
                done[i] = now
                continue
            if known[row]:
                heappush(heap, (now + ROW_WALK / speed[i], i, row + 1))
                continue
            known[row] = True
            if rnd.randrange(2) == right[row]:
                heappush(heap, (now + CHOOSE + ROW_WALK / speed[i], i, row + 1))
            else:
                heappush(heap, (now + CHOOSE + SAG + HATCH_FALL + HATCH_BACK, i, 0))
        for i in range(n):
            t[i] = done[i] + (BUDGET[8]["move"] - FIELD / RUN) / speed[i] + stretch(i, 9, speed, skill)
        times = sorted(t[i] - start[i] for i in range(n))
        a6s, ts = sorted(at6), sorted(t)
        res["median"].append(times[n // 2])
        res["spread6"].append(a6s[-1] - a6s[0])
        res["spread_out"].append(ts[-1] - ts[0])
        res["third6"].append(a6s[2] - a6s[0])
        res["third_out"].append(ts[2] - ts[0])
        first_kept += 1 if min(range(n), key=lambda j: t[j]) == first6 else 0
    out = {k: mean(res[k]) for k in keys}
    out.update(first_kept=first_kept / float(rounds), belly=belly / float(rounds * n), sled_wait_max=max(res["sled_wait"]))
    return out


FLOW = {(n, h): flow_sim(n, h) for n in (12, 6) for h in (True, False)}


# ---------------------------------------------------------------- the numbers file
def f1(x):
    return "%.1f" % x


def numbers_text():
    o = []
    w = o.append
    w("1-6 왕실 얼음 연못 (R1120) — 설계 v0.1의 숫자 (royal_ice_pond_layout.py가 쓴다 · 손계산 · 아무도 달려 보지 않음)")
    w("높이는 얼음면 0. 구간 틀(입구 문턱이 원점)로는 모두 4.4를 뺀다 — 얼음 -4.4, 출구 (0, 4.4, %.0f)." % EXIT[2])
    w("")
    w("[길]")
    w("길 %.0f m (달리는 길 %.0f · 타는 길 %.0f · 조각 %.0f · 손으로 %.1f m) · 얼음 위 %.0f m (%.0f %%)"
      % (PATH_LEN, sum(s["run"] for s in LEN), sum(s["ride"] for s in LEN), sum(s["floe"] for s in LEN),
         sum(s["climb"] for s in LEN), ICE_LEN, 100 * ICE_LEN / PATH_LEN))
    for st, s in enumerate(LEN):
        w("  %-16s 달림 %5.1f  탐 %5.1f  조각 %4.1f  손 %3.1f  (얼음 위 %5.1f)" % (STAGES[st], s["run"], s["ride"], s["floe"], s["climb"], s["ice"]))
    w("")
    w("[장치의 시계 — 회색 상자의 C# 시계 함수와 짝]")
    w("① 썰매: %.1f초마다 한 대(자리 %d, 타는 데 %.1f초). 출발 문 %s → 미끄럼판 발치 %s → 착지 마당 %s, %.1f m를 초당 %.0f m(%.1f초). 배로 미끄러지면 초당 %.0f m(%.1f초)."
      % (SLED_EVERY, SLED_SEATS, BOARD, fmt(GATE), fmt(CHUTE_FOOT), fmt(LAND), SLED_LEN, SLED_V, SLED_LEN / SLED_V, BELLY_V, SLED_LEN / BELLY_V))
    w("② 톱: 레일 둘(%s°, 반지름 20 ~ 35, %.0f m). 수레 초당 %.0f m, 끝에서 %.1f초 섬 — 한 주기 %.0f초, 둘째 수레는 %.1f초 늦게. 톱이 지나간 띠(폭 %.0f m)는 %.0f초 열렸다 붙는다. 길이 레일을 건너는 자리(안쪽 끝에서 %.0f m)에서 띠가 닫혀 있는 몫 %.0f %%."
      % (" · ".join("%.0f" % a for a in RAILS), RAIL_LEN, SAW_V, SAW_PAUSE, SAW_CYCLE, SAW_SHIFT[1], STRIP, SAW_OPEN, CROSS_S, 100 * SAW_CLOSED_AT))
    w("③ 회전 틀: 중심 %s, 팔 %d개 · 반지름 %.0f m(지름 %.0f m), 시계 방향 한 바퀴 %.0f초 — 손잡이가 %.2f초마다, 끝 빠르기 초당 %.1f m. 물길 %.0f m(z %.1f ~ %.1f). 남쪽(%.0f°)에서 잡아 북서쪽(%.0f°)에서 놓는다: %.2f초 실려 감. 끝이 건너편 얼음 위에 있는 때 %.1f초(%.0f° ~ %.0f°)."
      % (fmt2(K), ARMS, R_ARM, 2 * R_ARM, TURN, TURN / ARMS, TIP_V, LANE[1] - LANE[0], LANE[0], LANE[1], GRAB_AT, LET_GO, RIDE_T,
         LET_GO_WINDOW, 180 - OVER_FAR, OVER_FAR))
    w("④ 얼음 조각: 정자 물길(반지름 %.1f ~ %.1f, %.1f m) 안에 고리 둘 — 바깥 반지름 %.0f m · %d개 · 시계 방향 초당 %.1f m, 안쪽 반지름 %.0f m · %d개 · 반시계 초당 %.1f m. 조각 %.0f × %.0f m. 틈: 얼음 혀 끝 → 바깥 0.5 m, 바깥 → 안쪽 1.0 m, 안쪽 → 벽 1.0 m."
      % (R_PAV, R_MOAT, R_MOAT - R_PAV, RINGS["out"][0], RINGS["out"][1], -RINGS["out"][2], RINGS["in"][0], RINGS["in"][1], RINGS["in"][2], FLOE, FLOE))
    w("   처마의 눈 쓸기: 지붕의 고리 레일(반지름 %.1f m)을 한 바퀴 %.0f초에 도는 수레가 처마로 눈을 민다 — 한 자리에 %.1f초 쏟아짐. 처마 오르기 %.2f초(%.1f m)."
      % (SNOW_R, SNOW_TURN, SNOW_FALL, EAVE_CLIMB, EAVE_Y))
    w("⑤ 빙판 다리: 방향 %.0f°, 폭 %.0f m, 난간 없음. 지붕 끝(%.1f) → 빙판 발치(%.1f, 5°) → 마루(%.1f) %.0f m %.0f° → 둑(%.1f). 마루의 뿌리개 수레가 %.0f초마다 초당 %.0f m로 레일을 내려가며 물을 뿌리고(1초), %.1f초 뒤 모래 수레가 초당 %.0f m로 따라 내려가며 모래를 뿌린다. 빙판에 서면 미끌미끌 + 비탈 아래로 초당 %.1f m 밀림."
      % (BRIDGE_A, BRIDGE_W, BR[0][1], BR[1][1], BR[2][1], GLAZE_LEN, GLAZE_DEG, BR[3][1], GLAZE_CYCLE, SHEET_V, GLAZE_HOLD, SAND_V, GLAZE_PUSH))
    w("   발치에서 출발해 8 m를 다 오르기까지 빙판에 안 걸리는 출발 때: 한 주기 %.0f초 가운데 %.1f초." % (GLAZE_CYCLE, GLAZE_SAFE))
    w("⑥ 반입 구멍: 빙고 지붕(%.1f m) 위 돌 갈비 %d개(깊이 %.1f m, 폭 %.0f m)와 거적 %d줄 × 둘(거적 %.1f × %.1f m) — 길이 %.0f m, %.0f° ~ %.0f°(반지름 %.1f). 갈비에서 갈비 %.1f m."
      % (VAULT_Y, ROWS + 1, RIB_D, BANK_PATH[1] - BANK_PATH[0], ROWS, MAT_W, MAT_D, FIELD, VAULT_A0, VAULT_A1, BANK_RUN, PITCH))
    w("   몸 가운데가 거적 위에 %.1f초 머물면 처진다. 틀리면 %.1f초(홈통 · 반입문) + %.1f초(옆 계단으로 갈비 1) + 이미 드러난 줄을 질주로 되짚는 %.2f초 × 줄. 줄마다 고르는 데 %.1f초." % (SAG, HATCH_FALL, HATCH_BACK, REWALK, CHOOSE))
    w("⑦ 탑 격자: 남쪽 면 x %.0f ~ %.0f(폭 %.0f m), %.1f m. 썰매 걸이가 %.0f초마다 초당 %.0f m로 격자를 쓸고 오른다. 오르기 %.2f초. 앞 걸이가 %.1f m 오른 뒤부터, 다음 걸이에 닿기 전에 넘어갈 수 있는 출발 때: %.0f초 가운데 %.1f초."
      % (LATTICE[0], LATTICE[1], LATTICE[1] - LATTICE[0], LATTICE_H, LIFT_EVERY, LIFT_V, LATTICE_CLIMB, LIFT_CLEAR, LIFT_EVERY, LIFT_SAFE))
    w("")
    w("[장치마다 기다림 · 실패 — 도착 때를 %d번 바꿔 본 평균]" % SAMPLES)
    w("| 비트 | 장치 | 기다리는 것 | 평균 기다림 (초) | 실패할 확률 | 한 번 실패한 값 (초) | 실패 |")
    w("| --- | --- | --- | --- | --- | --- | --- |")
    for st, code, what, wt, p, c, fail in DEV:
        w("| %s | %s | %s | %.1f | %.0f %% | %.1f | %s |" % (STAGES[st], code, what, wt, 100 * p, c, fail))
    w("")
    w("[시간 예산 — 보통 한 명, 다 드러난 뒤]")
    w("| 비트 | 어디 | 경로 (m) | 기본 이동 | 장치 대기 | 실패 손실 | 경계 읽기 | 합계 |")
    w("| --- | --- | --- | --- | --- | --- | --- | --- |")
    acc = 0.0
    for r in BUDGET:
        w("| %s | %s | %.0f | %.1f | %.1f | %.1f | %.1f | **%.1f** |" % (r["name"], r["where"], r["m"], r["move"], r["wait"], r["fail"], r["read"], r["total"]))
    w("| **합** | | **%.0f** | **%.1f** | **%.1f** | **%.1f** | **%.1f** | **%.1f초 → 열두 명 ×%.2f = %.0f초** |"
      % (sum(r["m"] for r in BUDGET), sum(r["move"] for r in BUDGET), sum(r["wait"] for r in BUDGET), sum(r["fail"] for r in BUDGET),
         sum(r["read"] for r in BUDGET), TOTAL, CROWD, TOTAL * CROWD))
    w("")
    w("시간 창(누적):")
    for r in BUDGET:
        w("  %s  %s – %s" % (r["name"], mmss(acc), mmss(acc + r["total"])))
        acc += r["total"]
    w("")
    w("[따라붙는 구간 A — 둘만 달리는 모형]")
    gap, caught, never, alone = HATCH
    w("줄마다 틀린 값: %s초 · 고르느라 늘 더 쓰는 %.1f초(%d줄 × %.1f)" % (" · ".join("%.1f" % c for c in ROW_COST), ROWS * CHOOSE, ROWS, CHOOSE))
    w("선두 혼자 잃는 기대 %.1f초(구간의 %.0f %%) · 10초 앞선 선두가 나갈 때 평균 %.2f초 앞섬 · 따라잡히는 판 %.0f %% · 한 번도 안 틀릴 확률 %.1f %%"
      % (alone, 100 * alone / TOTAL, gap, 100 * caught, 100 * never))
    w("")
    w("[흐름 모델 — %d판씩]" % ROUNDS)
    w("| | 12명 · 감춰진 정답 | 12명 · 숨긴 것 없음 | 6명 · 감춰진 정답 | 6명 · 숨긴 것 없음 |")
    w("| --- | --- | --- | --- | --- |")
    cols = [FLOW[(12, True)], FLOW[(12, False)], FLOW[(6, True)], FLOW[(6, False)]]
    w("| ⑥에 1등으로 닿은 사람이 1등으로 나가는 판 | " + " | ".join("%.0f %%" % (100 * c["first_kept"]) for c in cols) + " |")
    w("| 1등과 3등의 차: ⑥에 닿을 때 → 나갈 때 | " + " | ".join("%.1f → %.1f초" % (c["third6"], c["third_out"]) for c in cols) + " |")
    w("| 꼴찌까지의 폭: ⑥에 닿을 때 → 나갈 때 | " + " | ".join("%.0f → %.0f초" % (c["spread6"], c["spread_out"]) for c in cols) + " |")
    w("| 가운데 사람의 시간 | " + " | ".join("%.0f초" % c["median"] for c in cols) + " |")
    w("① 썰매: 기다림 평균 %.1f초(가장 길 때 %.1f초), 배로 내려간 몫 열두 명 %.0f %% · 여섯 명 %.0f %%."
      % (FLOW[(12, True)]["sled_wait"], FLOW[(12, True)]["sled_wait_max"], 100 * FLOW[(12, True)]["belly"], 100 * FLOW[(6, True)]["belly"]))
    w("")
    w("[스테미나]")
    for name, h in (("④ 처마(정자 격자 벽)", EAVE_Y), ("⑦ 탑 격자", LATTICE_H)):
        tp, tr = h / CLIMB, h / (CLIMB * ROOK)
        w("  %s %.1f m: 폰 %.1f초(%.0f %%) · 룩 %.1f초(%.0f %%)" % (name, h, tp, 100 * tp / STAMINA, tr, 100 * tr / STAMINA))
    w("  ③ 회전 틀에 매달려 실려 가는 동안은 멈춰 매달린 것이라 스테미나가 줄지 않는다.")
    w("")
    w("[체크포인트]")
    for n_, name, p in CP:
        w("  %s %s %s" % (n_, name, fmt(p)))
    w("")
    w("[자리]")
    for line in places():
        w("  " + line)
    return "\r\n".join(o) + "\r\n"


def fmt(p):
    return "(%.1f, %.1f, %.1f)" % (p[0], p[1], p[2])


def fmt2(p):
    return "(%.1f, %.1f)" % p


def mmss(s):
    return "%d:%02d" % (int(s) // 60, int(s) % 60)


def places():
    o = []
    o.append("연못 중심 %s · 둑 바깥 반지름 %.0f(높이 %.1f) · 둑 벽 %.0f · 바깥 물길 %.0f ~ %.0f · 얼음 띠 %.0f ~ %.0f(%.0f° ~ %.0f°, 시계 방향으로 서쪽을 지나)"
             % (fmt2(C), R_RIM, BANK_Y, R_BANK, R_ICE_OUT, R_BANK, R_ICE_IN, R_ICE_OUT, BAND[1], BAND[0]))
    o.append("정자 지붕 반지름 %.0f(처마 %.1f, 꼭대기 %.1f) · 정자 물길 %.0f ~ %.1f · 띠 안쪽 물 %.1f ~ %.0f" % (R_PAV, EAVE_Y, ROOF_TOP, R_PAV, R_MOAT, R_MOAT, R_ICE_IN))
    o.append("입구 마당 x %.0f ~ %.0f, z %.0f ~ %.0f · 썰매 언덕 x %.1f ~ %.1f, z %.0f ~ %.0f(%.1f) · 걸어 오르는 비탈 z %.0f ~ %.0f" % (YARD + HILL + (HILL_Y,) + RAMP))
    o.append("물길(회전 틀) z %.1f ~ %.1f, x %.0f ~ %.0f · 서쪽 둑 풍차 %s" % (LANE[0], LANE[1], -R_ICE_OUT, -R_ICE_IN, fmt(WINDMILL_W)))
    o.append("얼음 혀 %.0f°, 폭 %.0f m, 반지름 %.1f ~ %.0f" % (JETTY[0], JETTY[1], R_MOAT, R_ICE_IN))
    o.append("다리 %s → %s → %s → %s" % tuple(fmt(P(r, BRIDGE_A, y)) for r, y in BR))
    o.append("동쪽 둑 돌 띠 반지름 %.0f ~ %.0f(%.0f° ~ 70°), 그 밖은 26° 눈 비탈 · 빙고 %.1f° ~ %.1f° + 양 끝 계단 %.1f°" % (BANK_PATH + (BRIDGE_A - 6, VAULT_A0, VAULT_A1, STAIR_DEG)))
    o.append("탑 x %.0f ~ %.0f, z %.0f ~ %.0f(갑판 %.1f, 지붕 %.0f) · 출구 다리 x -6 ~ 6, z %.0f ~ %.0f · 출구 %s" % (TOWER + (DECK_Y, TOWER_TOP, TOWER[3], EXIT[2], fmt(EXIT))))
    return o


# ---------------------------------------------------------------- the layout sheet
INK, PAPER = "#2b2622", "#fbf6ea"
COL = {"path": "#c0392b", "ride": "#8e6bbf", "climb": "#e07a2e", "keep": "#2f8a4e", "ice": "#f3f9fc", "ice_edge": "#9fc3d3",
       "water": "#a9d3e6", "snow": "#e4ebef", "stone": "#d9d2c3", "wood": "#b98a5a", "iron": "#5d5a57", "brick": "#b5654a",
       "straw": "#d9bf7a", "dark": "#5a4636", "glaze": "#bfe3f3", "gold": "#e0b84a", "clash": "#c0392b", "sand": "#d8b878"}


def esc(s):
    return str(s).replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


class Svg:
    def __init__(self, w, h):
        self.w, self.h, self.out = w, h, []

    def add(self, s):
        self.out.append(s)

    def rect(self, x, y, w, h, fill="none", stroke=INK, sw=1.0, op=1.0, dash=None):
        d = ' stroke-dasharray="%s"' % dash if dash else ""
        self.add('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" fill="%s" stroke="%s" stroke-width="%.1f" opacity="%.2f"%s/>'
                 % (x, y, w, h, fill, stroke, sw, op, d))

    def circle(self, x, y, r, fill="none", stroke=INK, sw=1.0, op=1.0, dash=None):
        d = ' stroke-dasharray="%s"' % dash if dash else ""
        self.add('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="%s" stroke="%s" stroke-width="%.1f" opacity="%.2f"%s/>' % (x, y, r, fill, stroke, sw, op, d))

    def line(self, x1, y1, x2, y2, stroke=INK, sw=1.2, dash=None, op=1.0):
        d = ' stroke-dasharray="%s"' % dash if dash else ""
        self.add('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="%.1f" opacity="%.2f"%s/>' % (x1, y1, x2, y2, stroke, sw, op, d))

    def poly(self, pts, fill="none", stroke=INK, sw=1.0, op=1.0, closed=True, dash=None, arrow=False):
        d = ' stroke-dasharray="%s"' % dash if dash else ""
        a = ' marker-end="url(#ar)"' if arrow else ""
        tag = "polygon" if closed else "polyline"
        self.add('<%s points="%s" fill="%s" stroke="%s" stroke-width="%.1f" opacity="%.2f" stroke-linejoin="round"%s%s/>'
                 % (tag, " ".join("%.1f,%.1f" % p for p in pts), fill, stroke, sw, op, d, a))

    def text(self, x, y, s, size=11, fill=INK, bold=False, anchor="start"):
        self.add('<text x="%.1f" y="%.1f" font-size="%.1f" fill="%s" font-weight="%s" text-anchor="%s">%s</text>'
                 % (x, y, size, fill, "bold" if bold else "normal", anchor, esc(s)))

    def save(self, path):
        head = ('<svg xmlns="http://www.w3.org/2000/svg" width="%d" height="%d" viewBox="0 0 %d %d" '
                'font-family="Malgun Gothic, Noto Sans KR, sans-serif">' % (self.w, self.h, self.w, self.h))
        defs = ('<defs><marker id="ar" viewBox="0 0 10 10" refX="7" refY="5" markerWidth="6" markerHeight="6" orient="auto-start-reverse">'
                '<path d="M0,0 L10,5 L0,10 z" fill="%s"/></marker>'
                '<pattern id="hatch" width="6" height="6" patternUnits="userSpaceOnUse" patternTransform="rotate(45)">'
                '<line x1="0" y1="0" x2="0" y2="6" stroke="%s" stroke-width="2"/></pattern></defs>' % (COL["path"], COL["iron"]))
        with open(path, "w", encoding="utf-8", newline="\n") as f:
            f.write(head + defs + '<rect width="100%%" height="100%%" fill="%s"/>' % PAPER + "\n".join(self.out) + "</svg>\n")


# plan frame: x -57 .. 57, z -3 .. 135
PS, PX0, PY0 = 6.3, 34.0, 84.0


def X(x):
    return PX0 + (x + 57.0) * PS


def Y(z):
    return PY0 + (135.0 - z) * PS


def XY(p):
    return (X(p[0]), Y(p[2]))


def ring_sector(r0, r1, a0, a1, step=3.0):
    # a0 -> a1 going either way; outer arc then inner arc back
    n = max(2, int(abs(a1 - a0) / step) + 1)
    outer = [XY(P(r1, a0 + (a1 - a0) * i / (n - 1))) for i in range(n)]
    inner = [XY(P(r0, a1 + (a0 - a1) * i / (n - 1))) for i in range(n)]
    return outer + inner


def disc(r, cx=None, cz=None, n=72):
    cx = C[0] if cx is None else cx
    cz = C[1] if cz is None else cz
    return [(X(cx + r * math.cos(2 * math.pi * i / n)), Y(cz + r * math.sin(2 * math.pi * i / n))) for i in range(n)]


def radial_rect(a, r0, r1, w):
    u = (math.cos(math.radians(a)), math.sin(math.radians(a)))
    v = (-u[1], u[0])
    pts = []
    for r, s in ((r0, -1), (r1, -1), (r1, 1), (r0, 1)):
        pts.append((X(C[0] + r * u[0] + s * w / 2 * v[0]), Y(C[1] + r * u[1] + s * w / 2 * v[1])))
    return pts


def badge(g, x, y, s, col, r=9):
    g.circle(x, y, r, "#ffffff", col, 2.0)
    g.text(x, y + 4, s, 11, col, True, "middle")


def draw_plan(g):
    # outside the bowl: festival snow ground; the bowl's bank is a snow slope except the stone strips the path uses
    g.rect(X(-57), Y(135), 114 * PS, 138 * PS, "#eef1f2", "none")
    g.poly(disc(R_RIM), COL["snow"], "#9aa6ad", 1.0)
    g.rect(X(YARD[0]), Y(YARD[3]), (YARD[1] - YARD[0]) * PS, (YARD[3] - YARD[2]) * PS, COL["stone"], "#8f877a")
    g.poly(ring_sector(BANK_PATH[0], BANK_PATH[1], BRIDGE_A - 6.0, 72.0), COL["stone"], "#8f877a")
    g.rect(X(-24), Y(EXIT[2]), 48 * PS, (EXIT[2] - 105.0) * PS, COL["stone"], "#8f877a", op=0.95)
    g.poly(disc(R_BANK), COL["water"], "#6f9fb6", 1.2)
    g.poly(ring_sector(R_ICE_IN, R_ICE_OUT, BAND[1], BAND[0]), COL["ice"], COL["ice_edge"], 1.4)
    # the cut lane across the band (water) - drawn over the band
    g.rect(X(-R_ICE_OUT - 0.5), Y(LANE[1]), (R_ICE_OUT - R_ICE_IN + 1.0) * PS, (LANE[1] - LANE[0]) * PS, COL["water"], "none")
    g.line(X(-R_ICE_OUT), Y(LANE[1]), X(-R_ICE_IN), Y(LANE[1]), COL["ice_edge"], 1.4)
    g.line(X(-R_ICE_OUT), Y(LANE[0]), X(-R_ICE_IN), Y(LANE[0]), COL["ice_edge"], 1.4)
    # the jetty
    g.poly(radial_rect(JETTY[0], R_MOAT, R_ICE_IN + 0.5, JETTY[1]), COL["ice"], COL["ice_edge"], 1.2)
    # the pavilion, its roof rail, the floes
    g.poly(disc(R_PAV), COL["brick"], "#7a3f2c", 1.4)
    g.circle(X(C[0]), Y(C[1]), SNOW_R * PS, "none", "#ffffff", 1.2, dash="3 2")
    sa = snow_angle(1.6)
    sp = P(SNOW_R, sa)
    g.rect(X(sp[0]) - 4, Y(sp[2]) - 4, 8, 8, COL["iron"], "#ffffff", 1.0)
    g.circle(X(C[0]), Y(C[1]), 3.0, "#ffffff", INK, 1.0)
    for ring in ("out", "in"):
        r, n, _v = RINGS[ring]
        for k in range(n):
            a = floe_angle(0.0, ring, k)
            p = P(r, a)
            g.rect(X(p[0]) - FLOE / 2 * PS, Y(p[2]) - FLOE / 2 * PS, FLOE * PS, FLOE * PS, "#ffffff", COL["ice_edge"], 1.0)
    # saws: rails, carts and the open strip behind one of them
    for i, a in enumerate(RAILS):
        u = (math.cos(math.radians(a)), math.sin(math.radians(a)))
        g.poly(radial_rect(a, R_ICE_IN, R_ICE_OUT, STRIP), COL["water"] if i == 0 else "#ffffff", COL["ice_edge"], 1.0, op=0.9)
        a0, a1 = P(R_ICE_IN - 0.5, a), P(R_ICE_OUT + 0.5, a)
        off = (-u[1] * 1.8, u[0] * 1.8)
        g.line(X(a0[0] + off[0]), Y(a0[2] + off[1]), X(a1[0] + off[0]), Y(a1[2] + off[1]), COL["iron"], 2.4)
        s = 9.0 if i == 0 else 3.0
        cp = P(R_ICE_IN + s, a)
        g.circle(X(cp[0] + off[0]), Y(cp[2] + off[1]), 6, COL["iron"], "#ffffff", 1.0)
    # the carousel: pivot pier, the sweep, six arms, the shaft to the windmill
    g.line(X(WINDMILL_W[0]), Y(WINDMILL_W[2]), X(K[0]), Y(K[1]), COL["iron"], 2.0, dash="6 3")
    g.circle(X(K[0]), Y(K[1]), R_ARM * PS, "none", COL["gold"], 1.4, dash="4 3")
    for j in range(ARMS):
        a = math.radians(arm_angle(0.6, j))
        ex, ez = K[0] + R_ARM * math.cos(a), K[1] + R_ARM * math.sin(a)
        g.line(X(K[0]), Y(K[1]), X(ex), Y(ez), COL["gold"], 2.2)
        g.circle(X(ex), Y(ez), 2.6, COL["gold"], INK, 0.8)
    g.circle(X(K[0]), Y(K[1]), 1.4 * PS, COL["wood"], INK, 1.0)
    g.circle(X(WINDMILL_W[0]), Y(WINDMILL_W[2]), 2.2 * PS, COL["wood"], INK, 1.0)
    # the sled hill, its chute (over the moat) and the chain bringing sleds back up
    g.rect(X(HILL[0]), Y(HILL[3]), (HILL[1] - HILL[0]) * PS, (HILL[3] - HILL[2]) * PS, COL["wood"], INK)
    g.rect(X(-1.5), Y(RAMP[1]), 3 * PS, (RAMP[1] - RAMP[0]) * PS, "#cdb391", INK, 0.8)
    ch = [(X(-1.4), Y(GATE[2])), (X(1.6), Y(GATE[2])), (X(CHUTE_FOOT[0] + 1.6), Y(CHUTE_FOOT[2])), (X(CHUTE_FOOT[0] - 1.6), Y(CHUTE_FOOT[2]))]
    g.poly(ch, "#d7b98f", INK, 1.0)
    g.line(X(3.4), Y(HILL[3]), X(LAND[0] + 3.0), Y(LAND[2] - 1.0), COL["iron"], 1.6, dash="2 2")
    # the bridge with its glaze
    br = [P(r, BRIDGE_A, y) for r, y in BR]
    u = (math.cos(math.radians(BRIDGE_A)), math.sin(math.radians(BRIDGE_A)))
    v = (-u[1] * BRIDGE_W / 2, u[0] * BRIDGE_W / 2)
    g.poly([(X(br[0][0] + v[0]), Y(br[0][2] + v[1])), (X(br[3][0] + v[0]), Y(br[3][2] + v[1])),
            (X(br[3][0] - v[0]), Y(br[3][2] - v[1])), (X(br[0][0] - v[0]), Y(br[0][2] - v[1]))], COL["stone"], INK, 1.0)
    g.poly([(X(br[1][0] + v[0]), Y(br[1][2] + v[1])), (X(br[2][0] + v[0]), Y(br[2][2] + v[1])),
            (X(br[2][0] - v[0]), Y(br[2][2] - v[1])), (X(br[1][0] - v[0]), Y(br[1][2] - v[1]))], COL["glaze"], "#5a9ec0", 1.0)
    g.rect(X(br[2][0]) - 5, Y(br[2][2]) - 9, 10, 8, COL["iron"], "#ffffff", 0.8)
    # the ice house (vault) with its ribs and mats; the drift behind it; the crane
    g.poly(ring_sector(BANK_PATH[1], R_RIM, VAULT_A0 - STAIR_DEG, VAULT_A1 + STAIR_DEG), "#f7fafb", "#9aa6ad", 1.0)
    g.poly(ring_sector(BANK_PATH[0], BANK_PATH[1], VAULT_A0, VAULT_A1), COL["dark"], INK, 1.0)
    g.poly(ring_sector(BANK_PATH[0] + 0.6, 48.6, VAULT_A0 - STAIR_DEG * 1.1, VAULT_A0 - STAIR_DEG * 0.1), "#c9c0b0", INK, 0.8)
    for k in range(ROWS):
        s0 = RIB_D + k * PITCH
        a0 = VAULT_A0 + math.degrees(s0 / BANK_RUN)
        a1 = VAULT_A0 + math.degrees((s0 + MAT_D) / BANK_RUN)
        mid = (BANK_PATH[0] + BANK_PATH[1]) / 2
        g.poly(ring_sector(BANK_PATH[0] + 0.1, mid, a0, a1), COL["straw"], "#8a7340", 0.8)
        g.poly(ring_sector(mid, BANK_PATH[1] - 0.1, a0, a1), COL["straw"], "#8a7340", 0.8)
    g.poly(ring_sector(BANK_PATH[0], BANK_PATH[1], VAULT_A1, VAULT_A1 + STAIR_DEG), "#c9c0b0", INK, 0.8)
    door = P(43.7, VAULT_A0 + 0.3, BANK_Y)
    g.rect(X(door[0]) - 4, Y(door[2]) - 4, 8, 8, "#1f1a16", "#ffffff", 1.0)
    crane = P(39.0, 50.0)
    g.rect(X(crane[0]) - 9, Y(crane[2]) - 9, 18, 18, COL["iron"], INK, 1.0)
    g.line(X(crane[0]), Y(crane[2]), X(P(46.5, 44.0)[0]), Y(P(46.5, 44.0)[2]), COL["iron"], 2.0)
    # the tower, its lattice and the exit walkway
    g.rect(X(TOWER[0]), Y(TOWER[3]), (TOWER[1] - TOWER[0]) * PS, (TOWER[3] - TOWER[2]) * PS, COL["wood"], INK, 1.4)
    g.rect(X(-6), Y(EXIT[2]), 12 * PS, (EXIT[2] - TOWER[3]) * PS, "#cdb391", INK, 1.0)
    g.rect(X(LATTICE[0]), Y(TOWER[2]) - 3, (LATTICE[1] - LATTICE[0]) * PS, 6, COL["climb"], INK, 1.0)
    # the path
    seg, cur = [], None
    for (a, _k0, _s0), (b, kind, _st) in zip(WAY, WAY[1:]):
        style = "ride" if kind == "ride" else ("climb" if kind == "climb" else "path")
        if style != cur:
            if seg:
                seg_draw(g, seg, cur)
            seg, cur = [XY(a)], style
        seg.append(XY(b))
    seg_draw(g, seg, cur)
    # checkpoints, beats, clash spots
    for n_, _name, p in CP:
        x, y = XY(p)
        g.poly([(x, y - 6), (x + 6, y), (x, y + 6), (x - 6, y)], COL["keep"], "#ffffff", 1.0)
        g.text(x + 8, y + 4, n_, 9, COL["keep"], True)
    for pts in RELIEF:
        g.poly([XY(p) for p in pts], "none", COL["keep"], 2.6, closed=False, dash="2 3")
    for (x, z, r) in CLASH:
        g.circle(X(x), Y(z), r * PS, "none", COL["clash"], 1.4, dash="5 3")
    for s, p in BEATS:
        badge(g, X(p[0]), Y(p[2]), s, BEAT_COL)
    # labels
    for x, z, s, size, col, bold in LABELS:
        g.text(X(x), Y(z), s, size, col, bold, "middle")
    g.text(X(0), Y(-1.6), "입구 (0, 4.4, 0) — 남쪽 둑", 10, INK, True, "middle")
    g.text(X(0), Y(EXIT[2] + 0.4) - 3, "출구 (0, 8.8, %.0f) — 북쪽 → 미니게임 1" % EXIT[2], 10, INK, True, "middle")
    g.line(X(-50), Y(-0.5), X(-40), Y(-0.5), INK, 2.0)
    g.text(X(-45), Y(-0.5) + 13, "10 m", 9, INK, False, "middle")


def seg_draw(g, pts, style):
    if style == "ride":
        g.poly(pts, "none", COL["ride"], 3.2, closed=False, dash="7 4")
    elif style == "climb":
        g.poly(pts, "none", COL["climb"], 4.0, closed=False)
    else:
        g.poly(pts, "none", COL["path"], 3.0, closed=False, arrow=False)


BEAT_COL = "#2b4f8a"
BEATS = [("①", (GATE[0] + 6.5, 0, GATE[2])), ("②", P(R_RUN + 5.5, 228.0)), ("③", (K[0] - 10.0, 0, K[1])),
         ("④", P(15.5, JETTY[0] + 14.0)), ("⑤", P(18.0, BRIDGE_A + 9.0)), ("⑥", P(53.5, VAULT_MID)), ("⑦", (11.0, 0, TOWER[2] + 10.0))]
CLASH = [(GATE[0], GATE[2], 3.2), (P(R_RUN, 240.0)[0], P(R_RUN, 240.0)[2], 3.4), (GRAB[0], GRAB[2] - 0.5, 3.4),
         (P(13.0, JETTY[0])[0], P(13.0, JETTY[0])[2], 3.0), (P(18.0, BRIDGE_A)[0], P(18.0, BRIDGE_A)[2], 3.4),
         (P(BANK_RUN, VAULT_A0 + 2.0)[0], P(BANK_RUN, VAULT_A0 + 2.0)[2], 3.4)]
# where the easy plates would lie (relief only; building them waits for the user's word - see the design doc)
RELIEF = [[(-9.0, BANK_Y, 20.5), (-7.5, 0.0, 39.5)],                                   # ① the ice cutters' ramp beside the chute
          [(-23.0, 0.0, LANE[0] - 0.5), (-23.0, 0.0, LANE[1] + 0.5)],                    # ③ ice blocks laid across the lane
          [P(R_MOAT, JETTY[0] - 6.0), P(R_PAV + 0.8, JETTY[0] - 6.0)] + arc(R_PAV + 0.8, JETTY[0] - 6.0, JETTY[0] + 144.0, 0.0, 10.0),  # ④ floe bridge + eave steps
          [(24.0, BANK_Y, 116.5), (6.0, DECK_Y, 116.5)]]                                  # ⑦ the tower's sled ramp, lowered
LABELS = [(-11.0, 6.0, "입구 마당 (둑 4.4)", 9, INK, False), (-10.5, 15.5, "썰매 언덕 6.6", 9, INK, True),
          (P(29, 250)[0] - 6, P(29, 250)[2] - 3, "② 톱 마당 (얼음 0)", 9, INK, True),
          (-27.5, 77.5, "③ 회전 틀 (지름 14 m)", 9, INK, True), (-43.5, 72.0, "물길 11 m", 8, "#2a5d78", False),
          (-49.0, 58.0, "풍차", 8, INK, False),
          (P(30, 128)[0], P(30, 128)[2], "스케이트 마당", 9, INK, True), (0, 48.0, "정자 — 처마 3 · 꼭대기 4.1", 8, INK, False),
          (24.0, 50.0, "다 떠 간 자리 (물)", 9, "#2a5d78", False),
          (28.0, 60.5, "⑤ 아치 돌다리 5.2 · 빙판 8 m", 9, INK, True),
          (P(54.5, 30)[0] + 2.5, P(54.5, 30)[2] - 2.5, "동쪽 둑 4.4", 8, INK, False),
          (P(40.0, 63.0)[0] - 4, P(40.0, 63.0)[2] + 1.5, "⑥ 빙고 지붕 6.6", 9, INK, True), (P(33.5, 52)[0], P(33.5, 52)[2] - 2.0, "집게 크레인", 8, INK, False),
          (-17.0, 118.0, "활강대 탑 (끝 표지물)", 9, INK, True), (-17.0, 114.5, "갑판 8.8 · 지붕 15", 8, INK, False),
          (14.5, 112.0, "격자 4.4 m", 8, INK, True), (-40.0, 14.0, "초록 점선 = 쉬운 길(구제 때만)", 8, "#2f8a4e", True), (-20.0, 123.0, "북쪽 둑 4.4", 8, INK, False)]


def draw_profile(g, x0, y0, w, h):
    g.text(x0, y0 - 10, "길을 따라 본 높이 (m, 얼음 0 · 둑 4.4)", 13, INK, True)
    g.rect(x0, y0, w, h, "#fffdf7", "#c9bfa9", 1.0)
    total = PATH_LEN
    sx, sy = w / total, (h - 24) / 10.0
    base = y0 + h - 12
    for yy in (0, 3.0, 4.4, 6.6, 8.8):
        g.line(x0, base - yy * sy, x0 + w, base - yy * sy, "#e6dcc8", 0.8)
        g.text(x0 - 4, base - yy * sy + 4, "%g" % yy, 9, INK, False, "end")
    s = 0.0
    pts_by = []
    marks = {}
    for (a, _k0, _s0), (b, kind, st) in zip(WAY, WAY[1:]):
        d = dist(a, b)
        col = COL["ride"] if kind == "ride" else (COL["climb"] if kind == "climb" else COL["path"])
        g.line(x0 + s * sx, base - a[1] * sy, x0 + (s + d) * sx, base - b[1] * sy, col, 2.4, dash="5 3" if kind == "ride" else None)
        marks.setdefault(st, s)
        s += d
    for k in range(0, int(total) + 1, 50):
        g.text(x0 + k * sx, y0 + h + 12, "%d m" % k, 9, INK, False, "middle")
    for st, lab in ((1, "①"), (2, "②"), (3, "③"), (5, "④"), (6, "⑤"), (8, "⑥"), (9, "⑦")):
        badge(g, x0 + (marks[st] + 3) * sx, y0 + 12, lab, BEAT_COL, 8)


def draw_budget(g, x0, y0, w):
    g.text(x0, y0, "시간 예산 — 보통 한 명 (초): 이동 · 장치 대기 · 실패 손실 · 경계 읽기", 13, INK, True)
    sx = (w - 230) / 40.0
    y = y0 + 14
    for r in BUDGET:
        g.text(x0 + 222, y + 9, "%s (%s)" % (r["name"], r["where"]), 9.5, INK, False, "end")
        x = x0 + 228
        for key, col in (("move", "#e8dcc4"), ("wait", COL["climb"]), ("fail", COL["path"]), ("read", "#9aa6ad")):
            ww = r[key] * sx
            if ww > 0.2:
                g.rect(x, y, ww, 11, col, "#8f877a", 0.5)
            x += ww
        g.text(x + 5, y + 9.5, "%.0f" % r["total"], 9.5, INK, True)
        y += 15
    g.text(x0, y + 16, "합 %.0f초(%s) · 열두 명 ×1.12 → %.0f초 · 목표 150 ~ 180초 · 대계단 설계 예산 157 · 국왕 집무실 151"
           % (TOTAL, mmss(TOTAL), TOTAL * CROWD), 11.5, INK, True)


def sheet(path):
    g = Svg(1640, 1000)
    g.text(34, 34, "1-6 왕실 얼음 연못 — 설계 v0.1 (R1120): 위에서 본 배치 · 길을 따라 본 높이 · 시간 예산", 21, INK, True)
    g.text(34, 56, "설계를 그린 것이지 게임 화면이 아니다 · 손계산 · 사람이 달려 본 적 없음 · 숫자는 royal_ice_pond_layout.py 한 곳에 · "
                   "높이는 얼음면 0(구간 틀로는 -4.4) · 기물 · 사람은 나오지 않는다 — 얼음꾼 기계가 움직인다", 11, INK)
    draw_plan(g)
    lx = 800
    g.text(lx, 96, "비트", 14, INK, True)
    names = ["썰매 출발대 — 2초마다 넷 자리", "얼음 톱 — 톱이 지나간 띠가 갈라진다", "스케이트 회전 틀 — 잡았다 놓아 물길 건너기",
             "떠도는 얼음 조각 + 처마의 눈 쓸기", "얼음물 뿌리개 — 빙판 다리", "반입 구멍의 짚 거적 — 따라붙는 구간", "탑 격자와 지나가는 썰매 걸이"]
    for i, (s, _p) in enumerate(BEATS):
        badge(g, lx + 9, 116 + i * 21, s, BEAT_COL)
        g.text(lx + 26, 120 + i * 21, names[i], 11)
    ly = 270
    for col, s, kind in ((COL["path"], "달리는 길(한 줄)", "line"), (COL["ride"], "실려 가는 길 — 썰매, 회전 틀", "dash"),
                         (COL["climb"], "손으로 오르기 — 처마 3 m, 탑 격자 4.4 m", "line"), (COL["keep"], "체크포인트 0 ~ 8", "dia"),
                         (COL["clash"], "두 팀이 뭉치는 자리", "ring"), (COL["water"], "물 — 빠지면 5초 뒤 체크포인트", "box"),
                         (COL["glaze"], "빙판(물을 뿌려 얼린 다리 8 m)", "box"), (COL["straw"], "짚 거적 — 줄마다 하나는 열린 구멍 위", "box"),
                         (COL["snow"], "26° 눈 비탈 — 걷지도 잡지도 못함(길 아닌 둑)", "box")):
        if kind == "line":
            g.line(lx, ly - 4, lx + 22, ly - 4, col, 3.4)
        elif kind == "dash":
            g.line(lx, ly - 4, lx + 22, ly - 4, col, 3.0, dash="6 3")
        elif kind == "dia":
            g.poly([(lx + 11, ly - 10), (lx + 17, ly - 4), (lx + 11, ly + 2), (lx + 5, ly - 4)], col, "#ffffff")
        elif kind == "ring":
            g.circle(lx + 11, ly - 4, 7, "none", col, 1.4, dash="4 2")
        else:
            g.rect(lx, ly - 10, 22, 12, col, "#8f877a", 0.6)
        g.text(lx + 30, ly, s, 11)
        ly += 19
    gap, caught, never, alone = HATCH
    keys = ["길 %.0f m(얼음 위 %.0f m · %.0f %%) · 보통 한 명 %.0f초 · 열두 명 %.0f초" % (PATH_LEN, ICE_LEN, 100 * ICE_LEN / PATH_LEN, TOTAL, TOTAL * CROWD),
            "선두 혼자 ⑥에서 평균 %.0f초를 더 잃는다(%.0f %%) · 10초 앞선 선두 → 평균 %.1f초, 따라잡히는 판 %.0f %%" % (alone, 100 * alone / TOTAL, gap, 100 * caught),
            "흐름 모델 12명: ⑥ 1등이 그대로 1등인 판 %.0f %%(숨긴 것 없으면 %.0f %%) · 가운데 사람 %.0f초"
            % (100 * FLOW[(12, True)]["first_kept"], 100 * FLOW[(12, False)]["first_kept"], FLOW[(12, True)]["median"]),
            "손으로 오르는 곳 둘(3 m · 4.4 m: 폰 %.0f %% · 룩 %.0f %%) — 나머지 높이는 썰매 · 다리 · 계단" % (100 * LATTICE_H / CLIMB / STAMINA, 100 * LATTICE_H / CLIMB / ROOK / STAMINA)]
    ky = ly + 14
    for s in keys:
        g.text(lx, ky, s, 11.5, INK, True)
        ky += 19
    draw_profile(g, lx + 30, ky + 30, 790, 150)
    draw_budget(g, lx, ky + 236, 820)
    g.save(path)


if __name__ == "__main__":
    with io.open(os.path.join(HERE, "royal_ice_pond_layout_numbers.txt"), "w", encoding="utf-8", newline="") as f:
        f.write(numbers_text())
    if len(sys.argv) > 1:
        sheet(sys.argv[1])
    print("path %.0f m, ice %.0f m, total %.1f s (x1.12 %.0f), catch-up gap %.2f caught %.0f%%"
          % (PATH_LEN, ICE_LEN, TOTAL, TOTAL * CROWD, HATCH[0], 100 * HATCH[1]))

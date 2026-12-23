#!/usr/bin/env python3
"""Royal Wardrobe (R966) level design draft v0.2 - the one place its numbers live.

    python -X utf8 wardrobe_layout.py              prints the tables the design document quotes
    python -X utf8 wardrobe_layout.py <out.svg>    also draws the plan, the height along the path and the time budget

Document: Docs/PawnRush/PAWN_RUSH_ROYAL_WARDROBE_DESIGN_v0.2.md
Picture:  Docs/PawnRush/Mockups/R966_RoyalWardrobe.svg

v0.1 (R962, a straight hall of seven devices) is in git history: this file at commit c5869823 draws
Docs/PawnRush/Mockups/R962_RoyalWardrobe.svg.

Nobody has played this. Once a grey box exists, its C# constants are the truth and this file is the draft.
Section frame: entry (0, 0, 0), +z north (the way in), +x east, +y up, metres. Angles in the plan are
measured from +x (east) toward +z (north).
"""

import math
import sys

REQ = "R966"

# ============================================================================ 1. numbers
# ---- the pawn (the section design skill's references/numbers.md, read from the code on 2026-11-30)
RUN, SPRINT = 2.5, 3.6  # m/s
CLIMB, ROOK = 1.2, 0.7  # m/s up a face; the rook climbs at 0.7 of it
TOP_OUT = 0.45  # s to get over a top
STAMINA = 8.0  # s
ROOK_LIMIT = 6.7  # m a rook can climb in one go
CROWD = 1.12  # twelve players

# ---- the hall
HALL_X, HALL_Z, TOWER = 38.0, 183.0, 3.0  # inside x -38..38, z 0..183; wardrobe towers 3 m deep on both long walls
WELL_FLOOR = -20.0  # the robe well's floor (picture only)

# ---- doorway
N0 = (0.0, 11.0)  # where the first runners leave the terrace (x, z)

# ---- beat 1, the unrolling silk way
ISL_A, ISL_B, ISL_R = (4.0, 24.5), (11.5, 39.5), 3.5
LAND_C = (20.5, 51.0)  # where the third span meets the cutting table
RUN_W, RUN_OFF = 2.4, 1.9  # a runner's width, and its centre's offset from the span's axis
RUN_UNROLL, RUN_FLAT, RUN_REROLL, RUN_WOUND = 2.0, 3.2, 1.6, 1.2
RUN_T = RUN_UNROLL + RUN_FLAT + RUN_REROLL + RUN_WOUND
RUN_PULL_LAG = 2.0  # the pull lane of a span starts its cycle this much later
RUN_EARLY = 1.2  # an early snap-back cuts this off the flat time (seeded, one cycle in three)
RUN_CUE = 0.6  # the crank glows this long before a re-roll

# ---- beat 2, the shears
TABLE_X = 23.0
TABLE = [(17.66, 53.22), (23.34, 48.78), (28.0, 48.78), (28.0, 60.5), (17.66, 60.5)]
PIVOT = (TABLE_X, 62.0)
BOSS_R = 2.2
BLADE_L, BLADE_ROOT, BLADE_TIP = 16.5, 3.0, 1.4
SH_ANGLE, SH_SMALL = 14.0, 6.0  # degrees each blade opens; the small snip
SH_CLOSED, SH_OPENING, SH_OPEN, SH_SNIP = 2.2, 1.2, 1.6, 1.0
SH_T = SH_CLOSED + SH_OPENING + SH_OPEN + SH_SNIP
CUSHION = (8.65, 76.7)  # centre's offset from the table's axis (x), and its z
CUSHION_R, CUSHION_TOP = 3.0, 0.6
PIN_STEP, PIN_UP, PIN_HOLD, PIN_T = 0.35, 0.2, 1.2, 4.2

# ---- beat 3, the ironing board
BOARD_Z0, BOARD_Z1, BOARD_HALF = 79.0, 97.0, 4.5
SHOULDER_HALF, SHOULDER_Z1 = 10.5, 81.5
IRON_SOLE = (2.6, 4.0)  # x, z
IRON_Z = (84.5, 90.5)  # an iron's centre shuttles between these
IRONS = [  # slide s, dwell s, lag s, centre x, sway period s, sway phase
    (1.3, 0.9, 0.0, 20.8, 6.6, 0.0),
    (1.1, 1.4, 1.7, 25.2, 7.8, 1.9),
]
IRON_SWAY = 0.9
STEAM_R, STEAM_PUSH, STEAM_DELAY = 2.6, 3.0, 0.35
BAR_DIVE = (93.6, 0.6)  # z, clear height under it (R968: a pawn stands 1.02 m - 0.95 let it walk under)
BAR_HOP = (95.4, 0.5)  # z, its top

# ---- the silk slide and the lower landing
SLIDE_C, SLIDE_R, SLIDE_W, SLIDE_DROP = (13.0, 97.0), 10.0, 5.0, 6.4
LOW_Y = -SLIDE_DROP
LOW_LANDING = (4.0, 13.0, 103.0, 111.0)  # x0, x1, z0, z1

# ---- beat 4, the robe rails
RAIL1, RAIL2, RAIL_R = (-0.5, 107.0), (-13.5, 107.0), 6.0
RAIL_T = 13.0  # one turn
ROBES = 8
ROBE_W, ROBE_H = 1.6, 3.2
HEM_LOW, HEM_MID, HEM_HIGH = LOW_Y + 0.5, -2.7, 0.5
BRUSH1_BAND = 1.7  # the low brush sweeps this much up from the hem
BRUSH2_BAND, BRUSH2_T, BRUSH2_DWELL = 2.75, 6.0, 2.0  # R968: a tall head - down it leaves only the hanger's shelf, up the hem
BRUSH2_TRAVEL = 1.7  # how far the travelling brush's foot rises
MID = (-10.0, -4.0, 102.5, 108.5)  # the hat-box island under the hand-over
MID_Y = -3.8  # R968: 1.1 m under the hems (a jump lifts a pawn 0.87 m; it was 1.5 m)
WEST_LANDING = [(-29.0, 102.5), (-20.5, 102.5), (-20.5, 105.8), (-17.5, 105.8), (-17.5, 112.0), (-29.0, 112.0)]

# ---- beat 5, the music box
MBOX, MBOX_R = (-22.5, 126.0), 12.0
TOOTH_ROOT, TOOTH_TIP, DRUM_R = 10.0, 3.0, 2.0
TEETH, TOOTH_PITCH, TOOTH_GAP = 11, 15.0, 0.25
WALK_R = 6.5
DRUM_T = 12.0  # one turn, against the way pawns go
SONGS = [[60, 90, 75, 135], [45, 120, 60, 135], [75, 75, 120, 90], [50, 100, 70, 140]]  # gaps between pins, degrees
PLUCK_UP, PLUCK_RING, PLUCK_SPEED = 0.12, 0.6, 6.0
DANCERS, DANCER_R, DANCER_SKIRT, DANCER_T = 3, 8.6, 1.5, 30.0

# ---- beat 6, the pearl necklaces
K0, K1 = (-16.0, 141.5), (-9.0, 156.5)
K0_LANDING = (-24.5, -14.0, 138.0, 143.0)
PEARL_D, PEARL_FLAT, PEARL_PITCH = 1.6, 1.0, 1.05
NECK_OFF, NECK_SAG, NECK_BOW = 1.3, 0.5, 0.8
NECK_RISE = 1.5
WEST_NECK = (3, 1.3, -1.0)  # pearls in a cluster, bare string between clusters, speed (- = toward the pawn)
EAST_NECK = (2, 2.2, 1.6)
NECK_SWAY, NECK_SWAY_T = 0.7, (5.6, 6.4)

# ---- beat 7, the wardrobe terraces
TER_HALF, TER_Z0, TER_DEPTH, TER_RISE, TER_Y0 = 9.0, 155.0, 3.0, 2.4, 1.5
STOREYS = 5
DOOR_X, WARD_W, HATCH_X = 3.5, 4.4, 3.5  # R969: the roof door lies over the ladder, in the wardrobe's middle (it was 5.0)
EXAMPLE_TRUE = "WEEWW"  # one seed's answers, storey 0 first (drawn as an example only)
RACK_T, RACK_SPEED = 9.0, 5.0
RACK_POCKET = 3.0  # R969: a rack stops this far short of one end (where the pearls arrive)
WRONG_COST = 7.5  # s one wrong wardrobe costs (see catch_up)
DAIS_Z1, DAIS_HALF = 181.0, 7.0
DOOR_W, DOOR_H = 9.0, 12.0
EXIT = (0.0, TER_Y0 + TER_RISE * STOREYS, 182.0)

# ---- guesses the time budget rests on (nobody has played this): chance of one failure, and what one costs
FAIL = {
    "1": (0.12, 7.0),
    "2": (0.20, 10.0),
    "3": (0.20, 8.0),
    "slide": (0.10, 6.0),
    "4": (0.30, 11.0),
    "5": (0.25, 9.0),
    "6": (0.25, 8.0),
    "7": (0.15, 6.0),
}

# ---- small sizes and hits the document quotes (the picture does not need them; the C# rules will)
ROLL_D = (1.6, 0.6)  # a bolt's diameter, wound and unwound
PINCH_REACH, PINCH_PUSH = 0.7, 3.0  # the shears' inner edges as they close
PIN_RISE, PIN_LAUNCH, PIN_CUE = 1.2, 4.0, 0.6
IRON_HIT = (3.5, 1.5)  # m/s along its way, m/s up
SLIDE_BANK, SLIDE_LIP, BUTTON_D = 8.0, 0.6, 1.5
SKIRT_PUSH = 3.0  # a dancer's skirt pushes inward
LADDER_W, HATCH, JUDGE_AT = 2.4, 1.5, 2.0  # a wardrobe's ladder, its roof door, the height where the door decides
SPILL_PUSH, SPILL_DOWN = 3.0, 1.2  # the hat boxes of a wrong wardrobe
RELIEF_SLOPE = 13.0  # the lying wardrobe ladders


# ============================================================================ 2. geometry
def span(p, q, r0, r1):
    """The stretch from p to q with r0 cut off at p and r1 at q: start, end, unit direction, length."""
    dx, dz = q[0] - p[0], q[1] - p[1]
    d = math.hypot(dx, dz)
    ux, uz = dx / d, dz / d
    return (p[0] + ux * r0, p[1] + uz * r0), (q[0] - ux * r1, q[1] - uz * r1), (ux, uz), d - r0 - r1


SPANS = [span(N0, ISL_A, 0.0, ISL_R), span(ISL_A, ISL_B, ISL_R, ISL_R), span(ISL_B, LAND_C, ISL_R, 0.0)]
SPAN_PUSH_WEST = [True, False, True]  # which lane of a span has its bolt at the near end


def ang(c, r, deg):
    a = math.radians(deg)
    return c[0] + r * math.cos(a), c[1] + r * math.sin(a)


def hem(rail, deg):
    """Height of a robe's hem on a rail, at the plan angle deg (rail 1 runs 0 -> 180, rail 2 runs 0 -> -180)."""
    if rail == 1:
        a = deg % 360.0
        if a <= 10.0 or a >= 325.0:
            return HEM_LOW  # level over the lower landing
        if a <= 180.0:
            return HEM_LOW + (HEM_MID - HEM_LOW) * (a - 10.0) / 170.0
        if a <= 200.0:
            return HEM_MID  # level at the hand-over
        return HEM_MID + (HEM_LOW - HEM_MID) * (a - 200.0) / 125.0
    a = (-deg) % 360.0  # rail 2 turns the other way
    if a <= 180.0:
        return HEM_MID + (HEM_HIGH - HEM_MID) * a / 180.0
    if a <= 225.0:
        return HEM_HIGH  # level over the west landing
    if a <= 340.0:
        return HEM_HIGH + (HEM_MID - HEM_HIGH) * (a - 225.0) / 115.0
    return HEM_MID


def neck_point(u, side):
    """A point of a necklace: u 0..1 from the music box to the terraces, side +1 west / -1 east. (x, y, z)."""
    dx, dz = K1[0] - K0[0], K1[1] - K0[1]
    d = math.hypot(dx, dz)
    nx, nz = -dz / d, dx / d  # left of the way, the west side
    off = side * (NECK_OFF + NECK_BOW * math.sin(math.pi * u))
    y = NECK_RISE * u - 4 * NECK_SAG * u * (1 - u)
    return K0[0] + dx * u + nx * off, y, K0[1] + dz * u + nz * off


NECK_LEN = math.hypot(K1[0] - K0[0], K1[1] - K0[1])


def gallery_y(k):
    return TER_Y0 + TER_RISE * k


def gallery_z(k):
    return TER_Z0 + TER_DEPTH * k, TER_Z0 + TER_DEPTH * (k + 1)


def build_path():
    """The one way from the entry to the exit as (x, y, z, piece) points; piece indexes PIECES."""
    pts = []

    def to(x, y, z, piece):
        pts.append((x, y, z, piece))

    def arc(c, r, a0, a1, y0, y1, piece, n=24, yf=None):
        for i in range(1, n + 1):
            a = a0 + (a1 - a0) * i / n
            x, z = ang(c, r, a)
            to(x, yf(a) if yf else y0 + (y1 - y0) * i / n, z, piece)

    to(0, 0, 0, 0)
    to(N0[0], 0, N0[1], 0)
    for i, isl in enumerate((ISL_A, ISL_B, None)):
        end = SPANS[i][1]
        to(end[0], 0, end[1], 1)
        if isl:
            to(isl[0], 0, isl[1], 1)
            nxt = SPANS[i + 1][0]
            to(nxt[0], 0, nxt[1], 1)
    to(TABLE_X, 0, 55.5, 2)
    to(PIVOT[0], 0, PIVOT[1], 2)
    to(TABLE_X, 0, PIVOT[1] + BLADE_L, 3)
    to(TABLE_X, 0, BOARD_Z0, 3)
    to(TABLE_X, 0, BOARD_Z1, 4)
    arc(SLIDE_C, SLIDE_R, 0, 90, 0, LOW_Y, 5, 18)
    to(RAIL1[0] + RAIL_R + 0.8, LOW_Y, RAIL1[1], 5)
    ride = 1.2  # a hanging pawn's middle above the hem
    to(RAIL1[0] + RAIL_R, hem(1, 0) + ride, RAIL1[1], 6)
    arc(RAIL1, RAIL_R, 0, 180, 0, 0, 6, 30, lambda a: hem(1, a) + ride)
    to(RAIL2[0] + RAIL_R, hem(2, 0) + ride, RAIL2[1], 6)
    arc(RAIL2, RAIL_R, 0, -180, 0, 0, 6, 30, lambda a: hem(2, a) + ride)
    to(-20.8, 0, 107.6, 6)
    to(MBOX[0], 0, 110.0, 7)
    to(MBOX[0], 0, MBOX[1] - MBOX_R, 7)
    to(MBOX[0], 0, MBOX[1] - WALK_R, 8)
    arc(MBOX, WALK_R, -90, -270, 0, 0, 8, 36)
    to(MBOX[0], 0, MBOX[1] + MBOX_R, 8)
    to(-20.5, 0, 140.5, 9)
    to(K0[0], 0, K0[1], 9)
    for i in range(1, 21):
        u = i / 20
        y = NECK_RISE * u - 4 * NECK_SAG * u * (1 - u)
        to(K0[0] + (K1[0] - K0[0]) * u, y, K0[1] + (K1[1] - K0[1]) * u, 10)
    x = K1[0]
    for k in range(STOREYS):
        y0, y1 = gallery_y(k), gallery_y(k + 1)
        zg = sum(gallery_z(k)) / 2
        side = -1 if EXAMPLE_TRUE[k] == "W" else 1
        to(x, y0, zg, 11)
        to(side * DOOR_X, y0, zg, 11)
        to(side * DOOR_X, y0, zg + TER_DEPTH * 0.75, 11)
        to(side * HATCH_X, y0, zg + TER_DEPTH * 0.9, 11)
        to(side * HATCH_X, y1, zg + TER_DEPTH * 0.9, 11)
        x = side * HATCH_X
    to(x, EXIT[1], sum(gallery_z(STOREYS)) / 2, 11)
    to(0, EXIT[1], 175.5, 12)
    to(EXIT[0], EXIT[1], EXIT[2], 12)
    return pts


PIECES = [
    "문간",
    "① 펼쳐지는 비단 길",
    "재단대",
    "② 재단 가위",
    "③ 다림판",
    "비단 미끄럼",
    "④ 예복 걸이",
    "서쪽 승강장",
    "⑤ 오르골",
    "걸쇠 단",
    "⑥ 진주 목걸이",
    "⑦ 옷장 속으로",
    "왕의 문",
]
SHORT = ["문간", "① 비단 길", "재단대", "② 가위", "③ 다림판", "미끄럼", "④ 예복 걸이", "승강장", "⑤ 오르골", "걸쇠 단", "⑥ 진주", "⑦ 옷장 속으로", "왕의 문"]
PATH = build_path()


def piece_lengths():
    out = [0.0] * len(PIECES)
    for a, b in zip(PATH, PATH[1:]):
        out[b[3]] += math.dist(a[:3], b[:3])
    return out


LEN = piece_lengths()

CHECKPOINTS = [  # number, x, y, z, place, what it catches
    (0, 0.0, 0.0, 3.0, "문간", "① 첫째 폭"),
    (1, ISL_A[0], 0.0, ISL_A[1], "원단 받침 A", "① 둘째 폭"),
    (2, ISL_B[0], 0.0, ISL_B[1], "원단 받침 B", "① 셋째 폭"),
    (3, TABLE_X, 0.0, 55.5, "재단대", "② 가위 · 바늘꽂이"),
    (4, TABLE_X, 0.0, 80.2, "다림판 남쪽 쉼터", "③ 다리미 · 가로대, 미끄럼"),
    (5, 9.5, LOW_Y, 107.0, "아래 승강장", "④ 레일 1"),
    (6, -7.0, MID_Y, 105.5, "모자 상자 섬", "④ 갈아타기 · 레일 2"),
    (7, -24.5, 0.0, 107.5, "서쪽 승강장", "⑤ 오르골"),
    (8, -20.5, 0.0, 140.5, "걸쇠 단", "⑥ 진주 목걸이"),
    (9, 0.0, gallery_y(0), 156.5, "옷장 단 맨 아래 회랑", "⑦ 1 ~ 3층"),
    (10, 0.0, gallery_y(3), 165.5, "넷째 회랑", "⑦ 4 ~ 5층"),
    (11, 0.0, EXIT[1], 174.5, "거울의 단", "건넌 자리 — 다시 고르지 않는다"),
]


# ============================================================================ 3. clocks ("where is it at time t")
def runner(t, length, push, lag=0.0, early=False):
    """The unrolled part of a silk runner, metres from the near end: (from, to)."""
    flat = RUN_FLAT - (RUN_EARLY if early else 0.0)
    tau = (t - lag - (0.0 if push else RUN_PULL_LAG)) % RUN_T
    if tau < RUN_UNROLL:
        f = length * tau / RUN_UNROLL
    elif tau < RUN_UNROLL + flat:
        f = length
    elif tau < RUN_UNROLL + flat + RUN_REROLL:
        f = length * (1 - (tau - RUN_UNROLL - flat) / RUN_REROLL)
    else:
        f = 0.0
    return (0.0, f) if push else (length - f, length)


def board_window(length, speed, push):
    """When, in its own cycle, a pawn can step on and get across before the roll gets to it: (from, to)."""
    cross = length / speed
    if push:
        return 0.0, max(0.0, RUN_UNROLL + RUN_FLAT - cross)
    return RUN_UNROLL, RUN_UNROLL + RUN_FLAT + RUN_REROLL - cross


def smooth(u):
    return u * u * (3 - 2 * u)


def shear_angle(t, small=False):
    """Degrees each blade stands open."""
    tau = t % SH_T
    if tau < SH_CLOSED:
        if small and 0.8 <= tau < 1.4:
            return SH_SMALL * math.sin(math.pi * (tau - 0.8) / 0.6)
        return 0.0
    tau -= SH_CLOSED
    if tau < SH_OPENING:
        return SH_ANGLE * smooth(tau / SH_OPENING)
    tau -= SH_OPENING
    if tau < SH_OPEN:
        return SH_ANGLE
    return SH_ANGLE * (1 - smooth((tau - SH_OPEN) / SH_SNIP))


def iron(t, i):
    """An iron's centre (x, z)."""
    slide, dwell, lag, x0, sway_t, phase = IRONS[i]
    tau = (t - lag) % (2 * (slide + dwell))
    half = slide + dwell
    back = tau >= half
    tau -= half if back else 0.0
    u = smooth(min(1.0, tau / slide))
    z = IRON_Z[0] + (IRON_Z[1] - IRON_Z[0]) * ((1 - u) if back else u)
    return x0 + IRON_SWAY * math.sin(2 * math.pi * t / sway_t + phase), z


def robe_angle(t, rail, k):
    a = 360.0 * (k / ROBES + t / RAIL_T)
    return a if rail == 1 else -a


def brush2(t):
    """Bottom of the travelling brush's band, metres above the hem."""
    move = (BRUSH2_T - 2 * BRUSH2_DWELL) / 2
    tau, top = t % BRUSH2_T, BRUSH2_TRAVEL
    if tau < BRUSH2_DWELL:
        return 0.0
    if tau < BRUSH2_DWELL + move:
        return top * smooth((tau - BRUSH2_DWELL) / move)
    if tau < 2 * BRUSH2_DWELL + move:
        return top
    return top * (1 - smooth((tau - 2 * BRUSH2_DWELL - move) / move))


def pin_angles(song, t):
    """Plan angles of the drum's pins. The drum turns against the pawns (they go -90 -> -270, the pins come up)."""
    out, a = [], 0.0
    for gap in SONGS[song]:
        out.append((a + 360.0 * t / DRUM_T) % 360.0)
        a += gap
    return out


def dancer_angle(t, j):
    return (360.0 * j / DANCERS + 360.0 * t / DANCER_T) % 360.0


def pearl_clusters(t, west):
    """Where the clusters of a necklace are: a list of (from, to) metres along the string, flats' ends."""
    count, gap, speed = WEST_NECK if west else EAST_NECK
    foot = (count - 1) * PEARL_PITCH + PEARL_FLAT
    pitch = foot + gap
    start = (speed * t) % pitch - pitch
    out = []
    while start < NECK_LEN:
        if start + foot > 0:
            out.append((max(0.0, start), min(NECK_LEN, start + foot)))
        start += pitch
    return out


def rack_x(t, k):
    """A rolling garment rack's x on gallery k: it runs the gallery's length and back."""
    start = -(TER_HALF - RACK_POCKET)
    run = TER_HALF - 1.0 - start
    leg = run / RACK_SPEED
    tau = (t + 2.3 * k) % RACK_T
    dwell = RACK_T / 2 - leg
    sign = 1 if k % 2 == 0 else -1
    if tau < leg:
        u = tau / leg
    elif tau < leg + dwell:
        u = 1.0
    elif tau < 2 * leg + dwell:
        u = 1 - (tau - leg - dwell) / leg
    else:
        u = 0.0
    return sign * (start + run * u)


# ============================================================================ 4. sums
def mean_wait(windows, cycle):
    """Average wait for someone arriving at any moment, given the open windows (from, to) of one cycle."""
    w = sorted(windows)
    gaps = [w[(i + 1) % len(w)][0] + (cycle if i + 1 == len(w) else 0.0) - w[i][1] for i in range(len(w))]
    return sum(g * g for g in gaps if g > 0) / (2 * cycle)


def runner_wait(length, speed):
    a0, a1 = board_window(length, speed, True)
    b0, b1 = board_window(length, speed, False)
    return mean_wait([(a0, a1), (b0 + RUN_PULL_LAG, b1 + RUN_PULL_LAG)], RUN_T)


def blade_tip_speed():
    best = 0.0
    for i in range(int(SH_T * 200)):
        t = i / 200
        w = abs(shear_angle(t + 0.005) - shear_angle(t)) / 0.005
        best = max(best, math.radians(w) * BLADE_L)
    return best


def tooth_width(r):
    return r * math.radians(TOOTH_PITCH) - TOOTH_GAP


def catch_up(lead=10.0, n=STOREYS, cost=WRONG_COST):
    """The two-runner model of the skill's catch-up.md: the share of rounds the leader is caught, and the gap left."""
    caught, gap = 0.0, 0.0
    for k in range(n + 1):
        p = math.comb(n, k) / 2**n
        left = lead - k * cost
        if left <= 0:
            caught += p
        else:
            gap += p * left
    return caught, gap


def budget():
    """Rows of (piece, metres, move, wait, failure); an ordinary player alone, seconds."""
    rows = []
    span_len = sum(s[3] for s in SPANS)
    rail_v = 2 * math.pi * RAIL_R / RAIL_T
    weave = 1.2

    def fail(key, times=1):
        p, c = FAIL[key]
        return times * p * c

    rows.append((0, LEN[0], LEN[0] / RUN, 0.0, 0.0))
    rows.append((1, LEN[1], LEN[1] / RUN, sum(runner_wait(s[3], RUN) for s in SPANS), fail("1", 3)))
    rows.append((2, LEN[2], LEN[2] / RUN, 0.0, 0.0))
    rows.append((3, LEN[3], LEN[3] / RUN, 1.8, fail("2")))
    rows.append((4, LEN[4], LEN[4] * 1.12 / RUN + 1.2, 2.5, fail("3")))
    slide_len = math.pi / 2 * SLIDE_R
    rows.append((5, LEN[5], slide_len / 5.5 + 1.0 + (LEN[5] - math.hypot(slide_len, SLIDE_DROP)) / RUN, 0.0, fail("slide")))
    ride = math.pi * RAIL_R / rail_v
    rows.append((6, LEN[6], 2 * ride + 1.0 + 0.5, RAIL_T / ROBES / 2 + 0.3, fail("4")))
    rows.append((7, LEN[7], LEN[7] / RUN, 0.0, 0.0))
    arc = math.pi * WALK_R
    rows.append((8, LEN[8], (arc * weave + LEN[8] - arc) / RUN, 2.5, fail("5")))
    rows.append((9, LEN[9], LEN[9] / RUN, 0.0, 0.0))
    rows.append((10, LEN[10], LEN[10] / 1.55, 0.0, fail("6")))
    climbs = STOREYS * (TER_RISE / CLIMB + TOP_OUT)
    walk = LEN[11] - STOREYS * TER_RISE
    rows.append((11, LEN[11], walk / RUN + climbs, STOREYS * 0.6, fail("7")))
    rows.append((12, LEN[12], LEN[12] / RUN, 0.0, 0.0))
    return rows


def overlaps(reach=3.0, apart=25.0):
    """Places where the way passes over or beside itself: (metres along A, metres along B, plan distance, height gap)."""
    s, acc = [0.0], 0.0
    for a, b in zip(PATH, PATH[1:]):
        acc += math.dist(a[:3], b[:3])
        s.append(acc)
    found = []
    for i, a in enumerate(PATH):
        for j in range(i + 1, len(PATH)):
            b = PATH[j]
            if s[j] - s[i] < apart:
                continue
            d = math.hypot(a[0] - b[0], a[2] - b[2])
            if d < reach:
                found.append((s[i], s[j], d, abs(a[1] - b[1])))
    return found


def md_table(head, rows):
    print("| " + " | ".join(head) + " |")
    print("|" + "|".join(["---"] * len(head)) + "|")
    for r in rows:
        print("| " + " | ".join(str(c) for c in r) + " |")
    print()


def tables():
    rows = budget()
    total = sum(r[2] + r[3] + r[4] for r in rows)
    length = sum(LEN)
    print(f"# 왕실 옷방 v0.2 ({REQ}) — wardrobe_layout.py가 찍은 표\n")
    print(f"길 {length:.1f} m · 입구 (0, 0, 0) → 출구 ({EXIT[0]:g}, {EXIT[1]:g}, {EXIT[2]:g}) · 가장 낮은 곳 {LOW_Y:g} m · 가장 높은 곳 {EXIT[1]:g} m\n")

    print("## 시간 예산 (보통 플레이어 혼자, 초)\n")
    md_table(
        ["구간", "길 (m)", "이동", "기다림", "실패 손실", "합"],
        [(PIECES[i], f"{m:.1f}", f"{mv:.1f}", f"{w:.1f}", f"{f:.1f}", f"{mv + w + f:.1f}") for i, m, mv, w, f in rows]
        + [
            (
                "**합계**",
                f"**{length:.0f}**",
                f"**{sum(r[2] for r in rows):.1f}**",
                f"**{sum(r[3] for r in rows):.1f}**",
                f"**{sum(r[4] for r in rows):.1f}**",
                f"**{total:.1f}**",
            )
        ],
    )
    print(
        f"- 혼자 {total:.0f}초({int(total // 60)}분 {round(total % 60):02d}초), 열두 명 혼잡 보정 ×{CROWD} = "
        f"{total * CROWD:.0f}초({int(total * CROWD // 60)}분 {round(total * CROWD % 60):02d}초)"
    )
    print(f"- 실패 없이(이동 + 기다림) {sum(r[2] + r[3] for r in rows):.0f}초")
    lead = STOREYS / 2 * WRONG_COST
    print(f"- ⑦에서 선두 혼자 잃는 기대 시간: {STOREYS} ÷ 2 × {WRONG_COST:g} = {lead:.1f}초 (혼자 합의 {lead / total * 100:.0f} %)\n")

    print("## ① 펼쳐지는 비단 길\n")
    md_table(
        [
            "폭",
            "길이 (m)",
            "방향(북에서 동으로)",
            "펼치는 빠르기",
            "감는 빠르기",
            "미는 줄에 올라설 수 있는 때(달리기 / 질주)",
            "끄는 줄(달리기 / 질주)",
            "평균 기다림",
        ],
        [
            (
                i + 1,
                f"{s[3]:.1f}",
                f"{math.degrees(math.atan2(s[2][0], s[2][1])):.0f}°",
                f"{s[3] / RUN_UNROLL:.1f} m/s",
                f"{s[3] / RUN_REROLL:.1f} m/s",
                "0 ~ {:.1f}초 / 0 ~ {:.1f}초".format(board_window(s[3], RUN, True)[1], board_window(s[3], SPRINT, True)[1]),
                "{:.1f} ~ {:.1f}초 / {:.1f} ~ {:.1f}초".format(*board_window(s[3], RUN, False), *board_window(s[3], SPRINT, False)),
                f"{runner_wait(s[3], RUN):.1f}초",
            )
            for i, s in enumerate(SPANS)
        ],
    )
    print(
        f"- 주기 {RUN_T:g}초: 펼침 {RUN_UNROLL:g} → 깔림 {RUN_FLAT:g} → 감김 {RUN_REROLL:g} → 감긴 채 {RUN_WOUND:g}. "
        f"끄는 줄은 {RUN_PULL_LAG:g}초 늦다. 헛감기는 깔림에서 {RUN_EARLY:g}초를 뺀다(크랭크 빛 {RUN_CUE:g}초 전).\n"
    )

    print("## ② 재단 가위\n")
    tip = BLADE_L * math.sin(math.radians(SH_ANGLE))
    print(f"- 주기 {SH_T:g}초: 닫힘 {SH_CLOSED:g} → 열림 {SH_OPENING:g} → 벌린 채 {SH_OPEN:g} → 싹둑 {SH_SNIP:g}")
    print(f"- 날 {BLADE_L:g} m, 벌리면 끝이 옆으로 {tip:.2f} m, 끝의 가장 빠른 옆 빠르기 {blade_tip_speed():.1f} m/s (날 가운데는 그 절반)")
    print(
        f"- 잔 가위질: 닫힌 {SH_CLOSED:g}초 가운데 0.8 ~ 1.4초에 {SH_SMALL:g}°까지 벌어졌다 닫힌다"
        f"(끝이 옆으로 {BLADE_L * math.sin(math.radians(SH_SMALL)):.2f} m)\n"
    )

    print("## 비단 미끄럼 · ④ 예복 걸이\n")
    slide_len = math.pi / 2 * SLIDE_R
    print(
        f"- 미끄럼: 길이 {slide_len:.1f} m, 낙차 {SLIDE_DROP:g} m, 경사 {math.degrees(math.atan2(SLIDE_DROP, slide_len)):.1f}° "
        f"(걷는 한계 19.5°보다 가파르다; 8 m 규칙 안쪽)"
    )
    v = 2 * math.pi * RAIL_R / RAIL_T
    print(
        f"- 레일: 반지름 {RAIL_R:g} m, 한 바퀴 {RAIL_T:g}초, 옷의 빠르기 {v:.2f} m/s, 반 바퀴 {RAIL_T / 2:g}초, "
        f"옷 {ROBES}벌(옷 사이 {2 * math.pi * RAIL_R / ROBES:.2f} m · {RAIL_T / ROBES:.2f}초)"
    )
    print(
        f"- 옷자락 끝의 높이: 레일 1 {hem(1, 0):g} → {hem(1, 180):g} (아래 솔 자리 {hem(1, 90):.2f}), "
        f"레일 2 {hem(2, 0):g} → {hem(2, -180):g} (오르내리는 솔 자리 {hem(2, -90):.2f}); 실려 오르는 높이 {HEM_HIGH - HEM_LOW:g} m\n"
    )

    print("## ⑤ 오르골\n")
    md_table(
        ["반지름 (m)", "빗살의 폭 (m)", "튕기는 빠르기 (m/s)", "무엇이 지나가나"],
        [
            (f"{r:g}", f"{tooth_width(r):.2f}", f"{PLUCK_SPEED * (TOOTH_ROOT - r) / (TOOTH_ROOT - TOOTH_TIP):.1f}", note)
            for r, note in (
                (3.0, "빗살 끝(가장 크게 튄다)"),
                (5.0, "안쪽 띠"),
                (6.5, "길의 한가운데"),
                (DANCER_R - DANCER_SKIRT, "치맛자락이 닿기 시작"),
                (8.6, "인형의 길"),
                (10.0, "빗살 뿌리(안 튄다)"),
            )
        ],
    )
    pawn_w = math.degrees(RUN / WALK_R)
    drum_w = 360.0 / DRUM_T
    md_table(
        ["노래", "핀 사이 (°)", "핀이 지나가는 사이 (초, 마주 걸을 때)"],
        [(i + 1, " · ".join(str(g) for g in song), " · ".join(f"{g / (pawn_w + drum_w):.1f}" for g in song)) for i, song in enumerate(SONGS)],
    )
    dancer_w = 360.0 / DANCER_T
    out_w = math.degrees(RUN / DANCER_R)
    print(f"- 드럼 한 바퀴 {DRUM_T:g}초({drum_w:g}°/초, 폰과 마주 돈다), 폰은 반지름 {WALK_R:g} m에서 {pawn_w:.1f}°/초")
    print(
        f"- 인형 {DANCERS}개, 한 바퀴 {DANCER_T:g}초({dancer_w:g}°/초, 폰과 마주 돈다): 바깥 띠를 걷는 폰에게 "
        f"{360.0 / DANCERS / (out_w + dancer_w):.1f}초마다 하나\n"
    )

    print("## ⑥ 진주 목걸이\n")
    slope = max(abs(NECK_RISE - 4 * NECK_SAG * (1 - 2 * u / 200)) for u in range(201)) / NECK_LEN
    md_table(
        ["줄", "묶음", "발 디딜 길이 (m)", "묶음 사이 (m)", "흐름 (m/s)", "달릴 때 땅에서의 빠르기", "건너는 데"],
        [
            (
                name,
                f"진주 {c}알",
                f"{(c - 1) * PEARL_PITCH + PEARL_FLAT:.2f}",
                f"{g:g}",
                f"{s:+g}",
                f"{RUN + s:.1f} m/s",
                f"{NECK_LEN / (RUN + s):.1f}초(가만히 서면 뒤로 밀린다)"
                if s < 0
                else f"묶음 하나에 서서 {NECK_LEN / s:.1f}초(질주 점프로 앞 묶음으로 가면 더 빠르다)",
            )
            for name, (c, g, s) in (("서쪽 · 거스르는 줄", WEST_NECK), ("동쪽 · 실려 가는 줄", EAST_NECK))
        ],
    )
    print(f"- 길이 {NECK_LEN:.1f} m, 0 → {NECK_RISE:g} m, 처짐 {NECK_SAG:g} m, 가장 가파른 곳 {math.degrees(math.atan(slope)):.1f}°\n")

    print("## ⑦ 옷장 속으로 — 따라가 보기\n")
    md_table(
        ["선택", "한 번 틀린 값", "따라잡히는 판", "나갈 때 기대 격차 (10초 앞서 들어와)", "한 번도 안 틀릴 확률"],
        [
            (n, f"{c:g}초", f"{catch_up(10, n, c)[0] * 100:.0f} %", f"{catch_up(10, n, c)[1]:.2f}초", f"{100 / 2**n:.1f} %")
            for n, c in ((STOREYS, WRONG_COST), (4, WRONG_COST), (STOREYS, 6.0))
        ],
    )
    md_table(["회랑", "높이 (m)", "z (m)"], [(f"G{k}", f"{gallery_y(k):g}", "{:g} ~ {:g}".format(*gallery_z(k))) for k in range(STOREYS + 1)])

    print("## 스테미나\n")
    md_table(
        ["오르는 곳", "높이 (m)", "폰 (초 · 스테미나)", "룩 (초 · 스테미나 · 한계의)"],
        [
            (
                name,
                f"{h:g}",
                f"{h / CLIMB:.1f}초 · {h / CLIMB / STAMINA * 100:.0f} %",
                f"{h / CLIMB / ROOK:.1f}초 · {h / CLIMB / ROOK / STAMINA * 100:.0f} % · {h / ROOK_LIMIT * 100:.0f} %",
            )
            for name, h in (
                ("④ 아래 솔 위로(옷자락을 타고)", BRUSH1_BAND),
                ("④ 두 솔을 다 피할 때(오르고 다시 내려옴)", 2 * BRUSH1_BAND),
                ("⑦ 옷장 사다리 한 층", TER_RISE),
            )
        ],
    )

    print("## 체크포인트\n")
    md_table(["#", "자리", "(x, y, z)", "어느 실패를 받는가"], [(n, place, f"({x:g}, {y:g}, {z:g})", what) for n, x, y, z, place, what in CHECKPOINTS])

    print("## 길이 제 위나 곁을 지나는 곳\n")
    found = overlaps()
    if not found:
        print("- 없음(평면에서 3 m 안으로 다시 지나는 곳이 없다)\n")
    else:
        lo = min(f[3] for f in found)
        print(f"- {len(found)}쌍, 가장 작은 높이 차 {lo:.1f} m\n")


# ============================================================================ 5. the picture
S = 6.6  # px per metre in the plan
Z0, Z1 = -6.0, HALL_Z + 4.0
X0, X1 = -HALL_X, HALL_X
ML, PT = 70, 132
PLAN_H = (X1 - X0) * S
W = int(ML + (Z1 - Z0) * S + 46)
PR_TOP = PT + PLAN_H + 104
SY = 8.4
YT, YB = 16.0, -9.0
PR_H = (YT - YB) * SY
PAN_TOP = PR_TOP + PR_H + 78
PAN_H = 240
TB_TOP = PAN_TOP + PAN_H + 56
H = int(TB_TOP + 34 + 178)

FLOOR, FLOOR_S = "#d9d3c5", "#6f6756"
REST, REST_S = "#cfe3c4", "#4f7d48"
RIDE, RIDE_S = "#c8b6e6", "#5e3f96"
GRAB, GRAB_S = "#f2b36b", "#9a5a12"
HIT, HIT_S = "#e98f73", "#9c3b22"
NOCL, NOCL_S = "#b3c0cd", "#55687a"
VOID, WELL = "#eef2f6", "#dde5ee"
WALL = "#b8b0a2"
SILK, SILK_S = "#ecd9f4", "#8a5aa8"
EASY, CPC, PATHC, CLASH, GOLD = "#2f8a3a", "#2463a8", "#17324f", "#c0392b", "#b8860b"
INK, SOFT = "#222222", "#666666"

out = []


def P(x, z):
    return ML + (z - Z0) * S, PT + (x - X0) * S


def esc(t):
    return t.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def pstr(points):
    return " ".join("{:.1f},{:.1f}".format(*P(x, z)) for x, z in points)


def poly(points, fill, stroke=FLOOR_S, sw=1.0, extra=""):
    out.append(f'<polygon points="{pstr(points)}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" {extra}/>')


def rect(x0, x1, z0, z1, fill, stroke=FLOOR_S, sw=1.0, extra=""):
    poly([(x0, z0), (x1, z0), (x1, z1), (x0, z1)], fill, stroke, sw, extra)


def circ(x, z, r, fill, stroke=FLOOR_S, sw=1.0, extra=""):
    cx, cy = P(x, z)
    out.append(f'<circle cx="{cx:.1f}" cy="{cy:.1f}" r="{r * S:.1f}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" {extra}/>')


def seg(x0, z0, x1, z1, color=INK, sw=1.0, extra=""):
    (a, b), (c, d) = P(x0, z0), P(x1, z1)
    out.append(f'<line x1="{a:.1f}" y1="{b:.1f}" x2="{c:.1f}" y2="{d:.1f}" stroke="{color}" stroke-width="{sw}" {extra}/>')


def line_px(x1, y1, x2, y2, color=INK, sw=1.0, extra=""):
    out.append(f'<line x1="{x1:.1f}" y1="{y1:.1f}" x2="{x2:.1f}" y2="{y2:.1f}" stroke="{color}" stroke-width="{sw}" {extra}/>')


def text(xp, yp, t, size=11, anchor="middle", color=INK, weight="normal", extra=""):
    out.append(f'<text x="{xp:.1f}" y="{yp:.1f}" font-size="{size}" text-anchor="{anchor}" fill="{color}" font-weight="{weight}" {extra}>{esc(t)}</text>')


def label(x, z, t, size=9, anchor="middle", color=INK, weight="normal", dx=0.0, dy=0.0, halo=True):
    xp, yp = P(x, z)
    extra = 'paint-order="stroke" stroke="#ffffff" stroke-width="2.6" stroke-linejoin="round"' if halo else ""
    text(xp + dx, yp + dy, t, size, anchor, color, weight, extra)


def arc_pts(c, r, a0, a1, n=24):
    return [ang(c, r, a0 + (a1 - a0) * i / n) for i in range(n + 1)]


def sector(c, r0, r1, a0, a1, fill, stroke=FLOOR_S, sw=1.0, extra="", n=24):
    poly(arc_pts(c, r1, a0, a1, n) + arc_pts(c, r0, a1, a0, n), fill, stroke, sw, extra)


def strip(p, q, w):
    dx, dz = q[0] - p[0], q[1] - p[1]
    d = math.hypot(dx, dz) or 1.0
    nx, nz = -dz / d * w / 2, dx / d * w / 2
    return [(p[0] + nx, p[1] + nz), (q[0] + nx, q[1] + nz), (q[0] - nx, q[1] - nz), (p[0] - nx, p[1] - nz)]


def arrow(p, q, color=INK, sw=1.2, head=4.0):
    (a, b), (c, d) = P(*p), P(*q)
    line_px(a, b, c, d, color, sw)
    t = math.atan2(d - b, c - a)
    pts = [
        (c, d),
        (c - head * 2 * math.cos(t - 0.42), d - head * 2 * math.sin(t - 0.42)),
        (c - head * 2 * math.cos(t + 0.42), d - head * 2 * math.sin(t + 0.42)),
    ]
    out.append('<polygon points="{}" fill="{}"/>'.format(" ".join(f"{x:.1f},{y:.1f}" for x, y in pts), color))


def badge(x, z, t, r=9.5, fill="#17324f"):
    xp, yp = P(x, z)
    out.append(f'<circle cx="{xp:.1f}" cy="{yp:.1f}" r="{r}" fill="{fill}" stroke="#ffffff" stroke-width="1.6"/>')
    text(xp, yp + 4.2, t, 12, color="#ffffff", weight="bold")


def rot(x, z, cx, cz, deg):
    """Turn a plan point about (cx, cz); +deg turns +z toward +x."""
    a = math.radians(deg)
    dx, dz = x - cx, z - cz
    return cx + dx * math.cos(a) + dz * math.sin(a), cz - dx * math.sin(a) + dz * math.cos(a)


def rect_px(x, y, w, h, fill, stroke=FLOOR_S, sw=1.0, extra=""):
    out.append(f'<rect x="{x:.1f}" y="{y:.1f}" width="{w:.1f}" height="{h:.1f}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" {extra}/>')


def circ_px(x, y, r, fill, stroke=FLOOR_S, sw=1.0, extra=""):
    out.append(f'<circle cx="{x:.1f}" cy="{y:.1f}" r="{r:.1f}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" {extra}/>')


def arrow_px(x1, y1, x2, y2, color=INK, sw=1.2, head=3.2):
    line_px(x1, y1, x2, y2, color, sw)
    t = math.atan2(y2 - y1, x2 - x1)
    pts = [
        (x2, y2),
        (x2 - head * 2 * math.cos(t - 0.42), y2 - head * 2 * math.sin(t - 0.42)),
        (x2 - head * 2 * math.cos(t + 0.42), y2 - head * 2 * math.sin(t + 0.42)),
    ]
    out.append('<polygon points="{}" fill="{}"/>'.format(" ".join(f"{x:.1f},{y:.1f}" for x, y in pts), color))


def pawn_px(x, y, color="#222222"):
    """A pawn seen from the side, its feet at (x, y)."""
    out.append(f'<path d="M{x - 3.2:.1f},{y:.1f} L{x:.1f},{y - 9.5:.1f} L{x + 3.2:.1f},{y:.1f} z" fill="{color}"/>')
    out.append(f'<circle cx="{x:.1f}" cy="{y - 11.5:.1f}" r="3.1" fill="{color}"/>')


def panel(i, title):
    pw = (W - ML - 46 - 3 * 14) / 4
    x0 = ML + i * (pw + 14)
    rect_px(x0, PAN_TOP, pw, PAN_H, "#fbfaf7", "#cfc8b8")
    text(x0 + 9, PAN_TOP + 17, title, 10.5, "start", weight="bold")
    return x0, PAN_TOP, pw


def draw_panels():
    text(ML, PAN_TOP - 14, "새 장치 넷을 옆에서 본 것 (설계 숫자로 그린 그림 — 폰은 흰 팀 · 검은 팀 구별 없이 한 가지로 그렸다)", 12, "start", weight="bold")

    # ---- 1: one span of the unrolling silk way
    x0, y0, pw = panel(0, "① 펼쳐지는 비단 길 — 한 폭을 옆에서")
    ledge = 30.0
    xa = x0 + 12 + ledge
    xb = x0 + pw - 12 - ledge
    spx = xb - xa
    notes = ("굴대가 길을 깔며 간다 → 건너편에서 되감겨 마주 온다(늦으면 되밀린다)", "건너편 굴대가 깔아 온다 → 이쪽부터 감겨 뒤에서 쫓아온다(늦으면 떠밀린다)")
    for row, name in enumerate(("미는 줄", "끄는 줄")):
        yb = y0 + 60 + row * 56
        rect_px(xa - ledge, yb, ledge, 11, REST, REST_S)
        rect_px(xb, yb, ledge, 11, REST, REST_S)
        line_px(xa, yb, xb, yb, RIDE_S, 0.9, 'stroke-dasharray="3 3"')
        if row == 0:
            xr = xa + spx * 0.62
            line_px(xa, yb - 1.6, xr, yb - 1.6, RIDE_S, 3.4)
            circ_px(xr + 8, yb - 9.5, 8, "#8f6fc4", RIDE_S, 1.1)
            arrow_px(xr + 20, yb - 9.5, xr + 42, yb - 9.5, RIDE_S, 1.4)
            pawn_px(xa + spx * 0.42, yb - 3.3)
            arrow_px(xa + spx * 0.42 + 7, yb - 9, xa + spx * 0.42 + 19, yb - 9, "#222", 1.0, 2.4)
        else:
            xr = xa + spx * 0.34
            line_px(xr, yb - 1.6, xb, yb - 1.6, RIDE_S, 3.4)
            circ_px(xr - 8, yb - 9.5, 8, "#8f6fc4", RIDE_S, 1.1)
            arrow_px(xr + 3, yb - 9.5, xr + 25, yb - 9.5, RIDE_S, 1.4)
            pawn_px(xa + spx * 0.64, yb - 3.3)
            arrow_px(xa + spx * 0.64 + 7, yb - 9, xa + spx * 0.64 + 19, yb - 9, "#222", 1.0, 2.4)
        text(xa - ledge, yb - 22, name, 10, "start", RIDE_S, "bold")
        text(xa - ledge, yb + 23, notes[row], 7.6, "start", SOFT)
    tw = (pw - 78) / RUN_T
    tx, ty = x0 + 56, y0 + 160
    for row, lag in enumerate((0.0, RUN_PULL_LAG)):
        yy = ty + row * 18
        text(x0 + 10, yy + 9, ("미는 줄", "끄는 줄")[row], 8.5, "start", RIDE_S)
        t = lag
        for dur, col, nm in ((RUN_UNROLL, "#ded3f1", "펼침"), (RUN_FLAT, RIDE, "깔림"), (RUN_REROLL, "#8f6fc4", "감김"), (RUN_WOUND, "#ffffff", "")):
            a = t % RUN_T
            parts = [(a, a + dur)] if a + dur <= RUN_T + 1e-9 else [(a, RUN_T), (0.0, a + dur - RUN_T)]
            for p0, p1 in parts:
                rect_px(tx + p0 * tw, yy, (p1 - p0) * tw, 11, col, "#7d6aa0", 0.7)
            if nm and len(parts) == 1:
                text(tx + (a + dur / 2) * tw, yy + 8.6, nm, 7.5, color="#ffffff" if nm == "감김" else "#3a2a5c")
            t += dur
        w0, w1 = board_window(SPANS[0][3], RUN, row == 0)
        line_px(tx + (w0 + lag) * tw, yy + 14, tx + (w1 + lag) * tw, yy + 14, EASY, 3.0)
    text(tx, ty + 46, "0", 8, color=SOFT)
    text(tx + RUN_T * tw, ty + 46, f"{RUN_T:g}초", 8, color=SOFT)
    text(tx + RUN_T * tw / 2, ty + 46, "초록 줄 = 달려서 건널 수 있게 올라서는 때", 8, color=EASY)

    # ---- 2: the robe rails, both half turns laid out straight
    x0, y0, pw = panel(1, "④ 예복 걸이 — 두 반 바퀴를 펴서 옆에서")
    half = math.pi * RAIL_R
    kx = (pw - 24) / (2 * half + 1.0 + 9.5)
    ky = 8.4

    def bx(d):
        return x0 + 12 + (d + 4.0) * kx

    def by(v):
        return y0 + 50 + (4.6 - v) * ky

    rect_px(bx(-4.0), by(LOW_Y), bx(1.4) - bx(-4.0), 6, REST, REST_S)
    rect_px(bx(half - 2.6), by(MID_Y), bx(half + 3.6) - bx(half - 2.6), 6, REST, REST_S)
    rect_px(bx(2 * half - 1.2), by(0.0), bx(2 * half + 6.5) - bx(2 * half - 1.2), 6, REST, REST_S)
    for rail, d0 in ((1, 0.0), (2, half + 1.0)):
        pts = []
        for i in range(0, 37):
            a = 180.0 * i / 36
            pts.append((bx(d0 + half * i / 36), by(hem(rail, a if rail == 1 else -a) + ROBE_H)))
        out.append('<polyline points="{}" fill="none" stroke="{}" stroke-width="2.2"/>'.format(" ".join(f"{x:.1f},{y:.1f}" for x, y in pts), GOLD))
        step = 2 * math.pi * RAIL_R / ROBES
        d = 1.4
        while d < half:
            a = 180.0 * d / half
            h = hem(rail, a if rail == 1 else -a)
            rect_px(bx(d0 + d - ROBE_W / 2), by(h + ROBE_H), ROBE_W * kx, ROBE_H * ky, GRAB, GRAB_S, 0.9, 'rx="2"')
            d += step
    h1 = hem(1, 90)
    rect_px(bx(half / 2 - 1.3), by(h1 + BRUSH1_BAND), 2.6 * kx, (BRUSH1_BAND + 0.25) * ky, HIT, HIT_S, 1.0, 'fill-opacity="0.82" rx="3"')
    h2 = hem(2, -90)
    d2 = half + 1.0 + half / 2
    rect_px(bx(d2 - 1.3), by(h2 + 0.85 + BRUSH2_BAND), 2.6 * kx, BRUSH2_BAND * ky, HIT, HIT_S, 1.0, 'fill-opacity="0.82" rx="3"')
    arrow_px(bx(d2 + 2.1), by(h2 + 1.6), bx(d2 + 2.1), by(h2 + ROBE_H), HIT_S, 1.1, 2.6)
    arrow_px(bx(d2 + 2.1), by(h2 + 1.6), bx(d2 + 2.1), by(h2 + 0.1), HIT_S, 1.1, 2.6)
    pawn_px(bx(-2.0), by(LOW_Y))
    da = 1.4 + 2 * math.pi * RAIL_R / ROBES
    pawn_px(bx(da), by(hem(1, 180.0 * da / half) + 2.0))
    pawn_px(bx(half + 0.5), by(HEM_MID + 0.9))
    pawn_px(bx(half + 1.6), by(MID_Y))
    pawn_px(bx(2 * half + 2.6), by(0.0))
    text(bx(-4.0), by(LOW_Y) + 17, f"아래 승강장 {LOW_Y:g}", 8, "start", REST_S)
    text(bx(half + 0.5), by(MID_Y) + 17, f"모자 상자 섬 {MID_Y:g}", 8, color=REST_S)
    text(bx(2 * half + 6.5), by(0.0) + 17, "서쪽 승강장 0", 8, "end", REST_S)
    text(bx(half * 0.22), by(hem(1, 40) + ROBE_H) - 9, f"레일 1 · 반 바퀴 {RAIL_T / 2:g}초", 8.5, color="#7a5a08")
    text(bx(d2), by(h2 + ROBE_H) - 17, f"레일 2 · 반 바퀴 {RAIL_T / 2:g}초", 8.5, color="#7a5a08")
    text(bx(half + 0.5), by(HEM_MID + ROBE_H) - 22, "갈아타기", 8, color="#17324f")
    text(bx(half + 0.5), by(HEM_MID + ROBE_H) - 11, "(틈 1 m)", 8, color="#17324f")
    yy = y0 + PAN_H - 44
    text(x0 + 10, yy, f"아래 솔: 옷자락 아래 {BRUSH1_BAND:g} m를 쓸어 떨어뜨린다 → 그 위로 기어오른다", 8, "start", HIT_S)
    text(x0 + 10, yy + 13, f"오르내리는 솔({BRUSH2_T:g}초): 어디를 쓸지 읽고 옷자락을 오르내린다", 8, "start", HIT_S)
    text(x0 + 10, yy + 26, "매달려 가만히 있으면 스테미나가 줄지 않는다 · 놓치면 섬에서 다음 옷을 잡는다", 8, "start", SOFT)

    # ---- 3: the two necklaces
    x0, y0, pw = panel(2, "⑥ 진주 목걸이 — 두 줄을 옆에서")
    kc = (pw - 46) / NECK_LEN
    lanes = (
        (True, "서쪽 · 거스르는 줄", f"진주가 폰 쪽으로 흐른다({-WEST_NECK[2]:g} m/s) · 촘촘하다(틈 {WEST_NECK[1]:g} m) — 달려야 나아간다"),
        (False, "동쪽 · 실려 가는 줄", f"진주가 가는 쪽으로 흐른다({EAST_NECK[2]:g} m/s) · 성기다(틈 {EAST_NECK[1]:g} m) — 서 있어도 간다"),
    )
    for row, (west, name, note) in enumerate(lanes):
        yb = y0 + 80 + row * 96

        def cxp(s):
            return x0 + 23 + s * kc

        def cyp(s):
            u = s / NECK_LEN
            return yb - (NECK_RISE * u - 4 * NECK_SAG * u * (1 - u)) * kc

        out.append(
            '<polyline points="{}" fill="none" stroke="#9c8f70" stroke-width="1.2"/>'.format(
                " ".join(f"{cxp(NECK_LEN * i / 30):.1f},{cyp(NECK_LEN * i / 30):.1f}" for i in range(31))
            )
        )
        count = (WEST_NECK if west else EAST_NECK)[0]
        first = None
        for c0, c1 in pearl_clusters(1.3 if west else 0.9, west):
            if c1 - c0 < (count - 1) * PEARL_PITCH + PEARL_FLAT - 0.01:
                continue
            for i in range(count):
                s_ = c0 + PEARL_FLAT / 2 + i * PEARL_PITCH
                circ_px(cxp(s_), cyp(s_) + 0.62 * kc, PEARL_D / 2 * kc, "#fbf8f1", "#9c8f70", 0.9)
                line_px(cxp(s_ - PEARL_FLAT / 2), cyp(s_) - 0.18 * kc, cxp(s_ + PEARL_FLAT / 2), cyp(s_) - 0.18 * kc, "#6f6756", 1.3)
            if first is None and c0 > 3.0:
                first = c0
        if first is not None:
            pawn_px(cxp(first + 1.0), cyp(first + 1.0) - 0.2 * kc)
        ya = yb - NECK_RISE * kc - 27
        if west:
            arrow_px(cxp(NECK_LEN * 0.92), ya, cxp(NECK_LEN * 0.74), ya, "#555", 1.2, 2.8)
        else:
            arrow_px(cxp(NECK_LEN * 0.74), ya, cxp(NECK_LEN * 0.92), ya, "#555", 1.2, 2.8)
        text(x0 + 10, yb - NECK_RISE * kc - 24, name, 10, "start", "#5a4a2a", "bold")
        text(x0 + 10, yb + 33, note, 7.6, "start", SOFT)
    text(x0 + 10, y0 + PAN_H - 7, f"두 줄 다 좌우로 ±{NECK_SWAY:g} m 흔들린다 · 걸쇠 단 0 → 옷장 단 {NECK_RISE:g} m", 8, "start", SOFT)

    # ---- 4: the wardrobe terraces in section
    x0, y0, pw = panel(3, "⑦ 옷장 속으로 — 옷장 단을 옆에서")
    kd = 6.5

    def dx(z):
        return x0 + 30 + (z - 152.5) * kd

    def dy(v):
        return y0 + PAN_H - 14 - v * kd

    block = [(TER_Z0, 0.0)]
    for k in range(STOREYS + 1):
        z0, z1 = gallery_z(k)
        block += [(z0, gallery_y(k)), (z1, gallery_y(k))]
    block[-1] = (DAIS_Z1 + 0.6, EXIT[1])
    block.append((DAIS_Z1 + 0.6, 0.0))
    out.append('<polygon points="{}" fill="#e4dcc8" stroke="{}" stroke-width="1"/>'.format(" ".join(f"{dx(z):.1f},{dy(v):.1f}" for z, v in block), FLOOR_S))
    shown = (True, True, False, None, None)  # what the picture shows on each storey: right, wrong, untried
    for k in range(STOREYS):
        z0, z1 = gallery_z(k + 1)
        ya, yb2 = gallery_y(k), gallery_y(k + 1)
        rect_px(dx(z0), dy(yb2 - 0.3), (z1 - z0 - 0.3) * kd, (yb2 - 0.3 - ya) * kd, "#fbf6ea", "none", 0)
        line_px(dx(z1 - 0.75), dy(ya + 0.05), dx(z1 - 0.75), dy(yb2 - 0.3), GRAB_S, 2.2, 'stroke-dasharray="2.2 1.6"')
        if shown[k] is True:
            rect_px(dx(z1 - 1.5), dy(yb2 + 0.02), 1.2 * kd, 0.34 * kd, "#fbf6ea", "none", 0)
            circ_px(dx(z0) - 3.5, dy(yb2 - 0.55), 2.4, "#ffd75a", "#8a6510", 0.8)
        elif shown[k] is False:
            for bxo, byo in ((0.5, 0.25), (1.25, 0.55), (0.1, 1.0), (-0.9, 0.2), (-1.7, 0.2)):
                rect_px(dx(z0 + bxo), dy(ya + byo + 0.55), 0.6 * kd, 0.55 * kd, "#f2c9b8", HIT_S, 0.8)
    pawn_px(dx(TER_Z0 + 1.2), dy(gallery_y(0)))
    pawn_px(dx(gallery_z(1)[1] - 1.25), dy(gallery_y(0) + 1.0))
    pawn_px(dx(gallery_z(2)[0] + 0.7), dy(gallery_y(2)))
    pawn_px(dx(gallery_z(2)[1] - 1.9), dy(gallery_y(2)), "#9c3b22")
    rect_px(dx(DAIS_Z1 - 0.2), dy(EXIT[1] + DOOR_H), 0.8 * kd, DOOR_H * kd, "#e6c35a", "#7a5a08", 1.1)
    circ_px(dx(177.4), dy(EXIT[1] + 1.2), 3.6, "#c7b3df", "#6b4b8a", 0.9)
    for i in range(3):
        circ_px(dx(152.9 + i * 0.95), dy(1.15 + i * 0.12), 0.5 * kd, "#fbf8f1", "#9c8f70", 0.8)
    text(dx(TER_Z0) - 4, dy(gallery_y(0)) - 3, f"G0 {gallery_y(0):g}", 7.5, "end", SOFT)
    text(dx(174.5), dy(EXIT[1]) - 5, f"G5 {EXIT[1]:g}", 7.5, color=SOFT)
    text(dx(DAIS_Z1) - 5, dy(EXIT[1] + DOOR_H * 0.42), "왕의 문", 8, "end", "#7a5a08")
    text(dx(DAIS_Z1) - 5, dy(EXIT[1] + DOOR_H * 0.42) + 11, f"{DOOR_W:g} × {DOOR_H:g} m", 8, "end", "#7a5a08")
    for i, t in enumerate(
        (
            "층마다 옷장 둘(서 · 동), 겉은 똑같다",
            "진짜: 사다리 2.4 m → 지붕 문이 열린다",
            "가짜: 지붕 문이 잠겼다 → 모자 상자가",
            f"쏟아져 밀려난다(약 {WRONG_COST:g}초)",
            "켜진 등불 · 쌓인 상자가 판 내내 남는다",
        )
    ):
        text(x0 + 10, y0 + 34 + i * 12.5, t, 8, "start", HIT_S if i in (2, 3) else (GRAB_S if i == 1 else SOFT))


def draw():
    rows = budget()
    total = sum(r[2] + r[3] + r[4] for r in rows)
    length = sum(LEN)

    out.append(
        f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}" '
        f'font-family="Noto Sans KR, Malgun Gothic, Apple SD Gothic Neo, sans-serif">'
    )
    out.append(f'<rect width="{W}" height="{H}" fill="#ffffff"/>')
    text(ML, 30, f"왕실 옷방 (Royal Wardrobe) — 레벨 디자인 초안 v0.2 · {REQ} · 후반 장애물 칸 초안(제안)", 18, "start", weight="bold")
    text(
        ML,
        52,
        "위: 위에서 본 배치(북 = +z가 오른쪽, 동 = +x가 아래)   가운데: 길을 따라 본 높이 · 새 장치 넷   아래: 시간 예산(보통 플레이어 혼자)",
        12,
        "start",
        SOFT,
    )
    text(
        ML,
        70,
        f"사람이 달려 본 적이 없다 — 숫자는 폰의 속도와 규칙으로 손계산한 초안이고, 설계를 그린 그림이다. 단위 m, "
        f"입구 (0, 0, 0) · 출구 ({EXIT[0]:g}, {EXIT[1]:g}, {EXIT[2]:g}) · 길 {length:.0f} m.",
        12,
        "start",
        SOFT,
    )

    for a0, a1, t in (
        (0, BOARD_Z1, "1막 · 원단과 재단 — 동쪽 재단대 위 (높이 0)"),
        (BOARD_Z1, TER_Z0, "2막 · 예복과 장신구 — 우물로 내려갔다 올라와 서쪽으로"),
        (TER_Z0, HALL_Z, "3막 · 옷장 단과 왕의 문"),
    ):
        xa, xb = P(0, a0)[0], P(0, a1)[0]
        out.append(f'<rect x="{xa:.1f}" y="82" width="{xb - xa:.1f}" height="17" fill="#efe7d6" stroke="#c9b99a"/>')
        text((xa + xb) / 2, 94.5, t, 11, weight="bold", color="#5a4a2a")
    for zc, t in (
        (30.5, "① 펼쳐지는 비단 길"),
        (70, "② 재단 가위"),
        (88.5, "③ 다림판"),
        (107, "④ 예복 걸이"),
        (126, "⑤ 오르골"),
        (148.5, "⑥ 진주"),
        (163.5, "⑦ 옷장 속으로"),
        (178.5, "왕의 문"),
    ):
        text(P(0, zc)[0], PT - 9, t, 11, weight="bold")

    # ---------------------------------------------------------------- the hall
    rect(X0, X1, 0, HALL_Z, VOID, "#9aa7b6", 1.2)
    for x0, x1 in ((X0, X0 + TOWER), (X1 - TOWER, X1)):
        rect(x0, x1, 0, HALL_Z, WALL, WALL, 0)
        for i in range(1, 34):
            seg(x0, i * 5.5, x1, i * 5.5, "#8f8675", 0.7)
    rect(X0, -6, HALL_Z - 2, HALL_Z, WALL, WALL, 0)
    rect(6, X1, HALL_Z - 2, HALL_Z, WALL, WALL, 0)
    rect(-6, 6, -5, 0, "#ffffff", "#999", 1, 'stroke-dasharray="4 3"')
    label(0, -2.5, "복도", 9, color=SOFT, dy=3, halo=False)
    rect(-6, 6, HALL_Z, HALL_Z + 2.6, "#ffffff", "#999", 1, 'stroke-dasharray="4 3"')
    label(-36.5, 62, "서쪽 벽 = 옷장 탑(4층, 못 잡는 면)", 9, color="#4d463b", dy=3, halo=False)
    label(36.5, 62, "동쪽 벽 = 옷장 탑", 9, color="#4d463b", dy=3, halo=False)

    cx, cy = P(-6.5, 107)
    out.append(
        f'<ellipse cx="{cx:.1f}" cy="{cy:.1f}" rx="{11.5 * S:.1f}" ry="{20.5 * S:.1f}" fill="{WELL}" stroke="#93a3b5" stroke-width="1" stroke-dasharray="6 4"/>'
    )
    label(-24.6, 96.0, "예복 우물", 10, "end", "#4c5f73", "bold")
    label(-22.3, 96.0, f"바닥 {WELL_FLOOR:g} m — 빈 곳", 8.5, "end", "#4c5f73")

    # ---------------------------------------------------------------- doorway and beat 1
    rect(-6, 6, 0, 5, FLOOR)
    rect(-9, 9, 5, N0[1], FLOOR)
    label(-10.2, 8.0, "문간 발코니", 9, color=SOFT)
    snap = [((0.0, 0.62), (0.0, 1.0)), ((0.42, 1.0), (0.0, 1.0)), ((0.0, 1.0), (0.45, 1.0))]  # how lanes are drawn: (west, east)
    for i, (a, b, u, ln) in enumerate(SPANS):
        n = (-u[1], u[0])
        for side, frac in ((1, snap[i][0]), (-1, snap[i][1])):
            push = SPAN_PUSH_WEST[i] == (side == 1)
            pa = (a[0] + n[0] * RUN_OFF * side, a[1] + n[1] * RUN_OFF * side)
            pb = (b[0] + n[0] * RUN_OFF * side, b[1] + n[1] * RUN_OFF * side)
            poly(strip(pa, pb, RUN_W), "none", RIDE_S, 0.9, 'stroke-dasharray="3 3"')
            f0, f1 = frac
            qa = (pa[0] + (pb[0] - pa[0]) * f0, pa[1] + (pb[1] - pa[1]) * f0)
            qb = (pa[0] + (pb[0] - pa[0]) * f1, pa[1] + (pb[1] - pa[1]) * f1)
            poly(strip(qa, qb, RUN_W), RIDE, RIDE_S, 1.0)
            home = pa if push else pb
            if f1 < 1.0:
                roll_at, sgn = qb, 1
            elif f0 > 0.0:
                roll_at, sgn = qa, (1 if not push else -1)
            else:
                roll_at, sgn = (pb if push else pa), 0
            d = (u[0] * 0.65, u[1] * 0.65)
            poly(strip((roll_at[0] - d[0], roll_at[1] - d[1]), (roll_at[0] + d[0], roll_at[1] + d[1]), RUN_W + 0.5), "#8f6fc4", RIDE_S, 1.0)
            if sgn:
                arrow(
                    (roll_at[0] + u[0] * 1.1 * sgn, roll_at[1] + u[1] * 1.1 * sgn),
                    (roll_at[0] + u[0] * 3.3 * sgn, roll_at[1] + u[1] * 3.3 * sgn),
                    RIDE_S,
                    1.4,
                    3.2,
                )
            circ(home[0] + n[0] * 1.9 * side, home[1] + n[1] * 1.9 * side, 0.55, "#ffffff", "#333", 1.0)
    for isl, name in ((ISL_A, "받침 A"), (ISL_B, "받침 B")):
        circ(isl[0], isl[1], ISL_R, REST, REST_S)
        label(isl[0] - ISL_R, isl[1] + 1.0, name, 9, "start", REST_S, dy=-4)
    label(-3.2, 16.0, "미는 줄(굴대가 이쪽)", 8.5, "start", RIDE_S, dy=-3)
    label(9.6, 13.2, "끄는 줄(굴대가 건너편)", 8.5, "start", RIDE_S, dy=10)
    label(19.8, 30.0, "○ = 크랭크를 감는 창고지기", 8.5, "start", SOFT, dy=3)

    # ---------------------------------------------------------------- beat 2
    poly(TABLE, FLOOR)
    label(25.9, 54.6, "재단대", 9.5, color=SOFT, dy=3)
    for sign in (-1, 1):
        blade = [(TABLE_X, PIVOT[1]), (TABLE_X + sign * BLADE_ROOT, PIVOT[1]), (TABLE_X + sign * BLADE_TIP, PIVOT[1] + BLADE_L), (TABLE_X, PIVOT[1] + BLADE_L)]
        ghost = [rot(x, z, PIVOT[0], PIVOT[1], sign * SH_ANGLE) for x, z in blade]
        poly(ghost, "none", RIDE_S, 1.0, 'stroke-dasharray="4 3"')
        poly(blade, RIDE, RIDE_S, 1.2)
        cxn = TABLE_X + sign * CUSHION[0]
        circ(cxn, CUSHION[1], CUSHION_R, "#f3c3b3", HIT_S)
        for dz, dxo in ((-1.5, -0.4), (0.1, 1.4), (1.4, -1.0), (-0.3, -1.8), (1.5, 0.9)):
            circ(cxn + dxo * sign, CUSHION[1] + dz, 0.38, "#fff3c4", HIT_S, 0.8)
    circ(PIVOT[0], PIVOT[1], BOSS_R, FLOOR)
    circ(PIVOT[0], PIVOT[1], 0.6, GOLD, GOLD)
    label(TABLE_X - CUSHION[0] - CUSHION_R, CUSHION[1] - 4.2, "바늘꽂이(시침핀 다섯)", 8.5, "end", HIT_S, dy=9)
    label(TABLE_X + CUSHION[0] + CUSHION_R, CUSHION[1] - 4.2, "바늘꽂이", 8.5, "end", HIT_S, dy=-3)
    label(TABLE_X + 6.6, 66.0, "벌린 가위(±14°, 점선)", 8.5, "end", RIDE_S, dy=9)

    # ---------------------------------------------------------------- beat 3
    rect(TABLE_X - SHOULDER_HALF, TABLE_X + SHOULDER_HALF, BOARD_Z0, SHOULDER_Z1, REST, REST_S)
    rect(TABLE_X - BOARD_HALF, TABLE_X + BOARD_HALF, SHOULDER_Z1, BOARD_Z1, "#f1e8d3")
    for i in range(len(IRONS)):
        xi = IRONS[i][3]
        zc = IRON_Z[0] + (1.2 if i == 0 else 4.4)
        arrow((xi, IRON_Z[0] - 1.6), (xi, IRON_Z[1] + 1.9), HIT_S, 1.0, 3.0)
        rect(xi - IRON_SOLE[0] / 2, xi + IRON_SOLE[0] / 2, zc - IRON_SOLE[1] / 2, zc + IRON_SOLE[1] / 2, HIT, HIT_S, 1.2)
    cxs, cys = P(IRONS[0][3], IRON_Z[0] + 1.2)
    circ_px(cxs, cys, STEAM_R * S, "none", HIT_S, 0.9, 'stroke-dasharray="2 3"')
    seg(TABLE_X - BOARD_HALF, BAR_DIVE[0], TABLE_X + BOARD_HALF, BAR_DIVE[0], GOLD, 3.2)
    seg(TABLE_X - BOARD_HALF, BAR_HOP[0], TABLE_X + BOARD_HALF, BAR_HOP[0], GOLD, 1.8)
    label(TABLE_X - BOARD_HALF - 0.6, 83.4, "다리미 둘(멈추면 증기 고리)", 8.5, "start", HIT_S, dy=-2)
    seg(TABLE_X + BOARD_HALF, BAR_DIVE[0] + 0.9, 30.3, 99.6, "#7a5a08", 0.7)
    label(31.2, 99.8, "가로대 둘: 밑으로(다이빙) · 넘어서(점프)", 8.5, "start", "#7a5a08", dy=3)

    # ---------------------------------------------------------------- the silk slide and the lower landing
    sector(SLIDE_C, SLIDE_R - SLIDE_W / 2, SLIDE_R + SLIDE_W / 2, 0, 90, SILK, SILK_S, 1.1)
    for a in (14, 34, 54, 74):
        arrow(ang(SLIDE_C, SLIDE_R, a - 4), ang(SLIDE_C, SLIDE_R, a + 5), SILK_S, 1.2, 3.0)
    for r, a in ((8.9, 26), (11.0, 50), (8.9, 73)):
        bxx, bzz = ang(SLIDE_C, r, a)
        circ(bxx, bzz, 0.75, NOCL, NOCL_S)
    x0, x1, z0, z1 = LOW_LANDING
    rect(x0, x1, z0, z1, REST, REST_S)
    label(27.6, 106.2, f"비단 미끄럼 0 → {LOW_Y:g} m", 9, "start", SILK_S, "bold", dy=3)
    label(27.6, 106.2, "(경사 22° · 단추 범퍼 셋)", 8.5, "start", SILK_S, dy=14)
    seg(22.6, 103.6, 27.0, 105.8, SILK_S, 0.7)
    label(11.9, 106.2, "아래 승강장", 8.5, "end", REST_S, dy=0)
    label(11.9, 106.2, f"{LOW_Y:g}", 8.5, "end", REST_S, dy=10)

    # ---------------------------------------------------------------- beat 4
    x0, x1, z0, z1 = MID
    rect(x0, x1, z0, z1, REST, REST_S)
    poly(WEST_LANDING, REST, REST_S)
    for rail, c, sgn in ((1, RAIL1, 1), (2, RAIL2, -1)):
        circ(c[0], c[1], RAIL_R, "none", GOLD, 2.2)
        circ(c[0], c[1], 0.6, GOLD, "#7a5a08", 1.0)
        for k in range(ROBES):
            a = sgn * (360.0 * k / ROBES + 14.0)
            p0, p1 = ang(c, RAIL_R - ROBE_W / 2, a), ang(c, RAIL_R + ROBE_W / 2, a)
            empty = k in ((2, 6) if rail == 1 else (1, 5))
            seg(
                p0[0],
                p0[1],
                p1[0],
                p1[1],
                "#8c97a3" if empty else GRAB_S,
                1.2 if empty else 3.6,
                'stroke-dasharray="2 2"' if empty else 'stroke-linecap="round"',
            )
    bxx, bzz = ang(RAIL1, RAIL_R, 90)
    rect(bxx - 1.3, bxx + 1.3, bzz - 0.9, bzz + 0.9, HIT, HIT_S, 1.1)
    label(bxx, bzz + 1.0, "솔", 8.5, "start", HIT_S, dx=4, dy=3)
    bxx, bzz = ang(RAIL2, RAIL_R, -90)
    rect(bxx - 1.3, bxx + 1.3, bzz - 0.9, bzz + 0.9, HIT, HIT_S, 1.1)
    label(bxx, bzz - 1.0, "솔", 8.5, "end", HIT_S, dx=-4, dy=3)
    for c, a in ((RAIL1, 250), (RAIL2, 90)):
        sxx, szz = ang(c, RAIL_R, a)
        rect(sxx - 1.1, sxx + 1.1, szz - 0.6, szz + 0.6, NOCL, NOCL_S, 1.0)
    label(RAIL1[0], RAIL1[1], "레일 1", 8.5, color="#7a5a08", dy=-8)
    label(RAIL2[0], RAIL2[1], "레일 2", 8.5, color="#7a5a08", dy=-8)
    label(-7.0, 101.9, f"모자 상자 섬 {MID_Y:g}", 8.5, "end", REST_S, dy=3)
    label(-27.7, 111.6, "서쪽 승강장 0", 8.5, "end", REST_S, dy=3)

    # ---------------------------------------------------------------- beat 5
    rect(MBOX[0] - 1.5, MBOX[0] + 1.5, 112.0, MBOX[1] - MBOX_R + 0.4, FLOOR)
    circ(MBOX[0], MBOX[1], MBOX_R, NOCL, NOCL_S, 1.3)
    circ(MBOX[0], MBOX[1], TOOTH_ROOT, "#d9cfe4", "#7a5a9a", 1.0)
    sector(MBOX, TOOTH_TIP, TOOTH_ROOT, -82.5, 82.5, "#c6cfd9", NOCL_S, 0.8)
    for gc, gr in (((MBOX[0] + 5.2, MBOX[1] - 2.6), 2.5), ((MBOX[0] + 5.6, MBOX[1] + 3.0), 2.0)):
        circ(gc[0], gc[1], gr, "none", NOCL_S, 1.0, 'stroke-dasharray="3 2"')
        circ(gc[0], gc[1], 0.4, NOCL_S, NOCL_S)
    for k in range(TEETH):
        a = -105.0 - TOOTH_PITCH * k
        h0 = math.degrees(tooth_width(TOOTH_TIP) / 2 / TOOTH_TIP)
        h1 = math.degrees(tooth_width(TOOTH_ROOT) / 2 / TOOTH_ROOT)
        poly(
            [ang(MBOX, TOOTH_TIP, a - h0), ang(MBOX, TOOTH_ROOT, a - h1), ang(MBOX, TOOTH_ROOT, a + h1), ang(MBOX, TOOTH_TIP, a + h0)],
            "#f6d98a" if k == 6 else RIDE,
            RIDE_S,
            0.8,
        )
    for a in (-90.0, -270.0):
        h = TOOTH_PITCH / 2 - 0.6
        poly(
            [ang(MBOX, TOOTH_TIP, a - h), ang(MBOX, MBOX_R + 0.3, a - h * 0.62), ang(MBOX, MBOX_R + 0.3, a + h * 0.62), ang(MBOX, TOOTH_TIP, a + h)],
            FLOOR,
            FLOOR_S,
            0.9,
        )
    circ(MBOX[0], MBOX[1], DRUM_R, "#e6c35a", "#7a5a08", 1.2)
    for a in pin_angles(0, 5.25):
        pxx, pzz = ang(MBOX, DRUM_R + 0.25, a)
        circ(pxx, pzz, 0.3, "#7a5a08", "#7a5a08")
    for j in range(DANCERS):
        dxx, dzz = ang(MBOX, DANCER_R, dancer_angle(11.5, j))
        circ(dxx, dzz, DANCER_SKIRT, HIT, HIT_S, 1.0, 'fill-opacity="0.85"')
        circ(dxx, dzz, 0.45, "#ffffff", HIT_S, 0.9)
    label(MBOX[0] + 7.4, MBOX[1], "태엽 · 톱니", 8.5, color=NOCL_S, dy=-1)
    label(MBOX[0] + 7.4, MBOX[1], "(못 걷는 쪽)", 8, color=NOCL_S, dy=9)
    label(-36.5, 118.2, "빗살 11개", 8.5, color=RIDE_S, dy=3)
    label(-36.5, 126.0, "핀 드럼", 8.5, color="#7a5a08", dy=3)
    label(-36.5, 134.6, "춤추는 인형 셋", 8.5, color=HIT_S, dy=3)

    # ---------------------------------------------------------------- beat 6
    x0, x1, z0, z1 = K0_LANDING
    rect(x0, x1, z0, z1, REST, REST_S)
    rect(-12.4, -TER_HALF, TER_Z0, TER_Z0 + TER_DEPTH, REST, REST_S)
    for side, west in ((1, True), (-1, False)):
        linep = [neck_point(u / 40, side) for u in range(41)]
        out.append('<polyline points="{}" fill="none" stroke="#9c8f70" stroke-width="1.1"/>'.format(pstr([(x, z) for x, _, z in linep])))
        count = (WEST_NECK if west else EAST_NECK)[0]
        for c0, c1 in pearl_clusters(2.0 if west else 0.6, west):
            for i in range(count):
                s_ = c0 + PEARL_FLAT / 2 + i * PEARL_PITCH
                if s_ > c1 + 0.01:
                    break
                x, _, z = neck_point(min(1.0, s_ / NECK_LEN), side)
                circ(x, z, PEARL_D / 2, "#fbf8f1", "#9c8f70", 0.9)
    wx, _, wz = neck_point(0.66, 1)
    w2x, _, w2z = neck_point(0.44, 1)
    arrow((wx - 1.7, wz + 0.6), (w2x - 1.7, w2z + 0.6), "#555", 1.1, 3.0)
    ex, _, ez = neck_point(0.36, -1)
    e2x, _, e2z = neck_point(0.58, -1)
    arrow((ex + 1.7, ez - 0.6), (e2x + 1.7, e2z - 0.6), "#555", 1.1, 3.0)
    label(-26.0, 140.5, "걸쇠 단 0", 8.5, color=REST_S, dy=3)
    label(-17.4, 151.6, "거스르는 줄", 8.5, "start", "#555", dy=3)
    label(-8.6, 146.0, "실려 가는 줄", 8.5, "end", "#555", dy=3)

    # ---------------------------------------------------------------- beat 7 and the door
    tints = ["#ece5d4", "#e4dcc8", "#dcd3bc", "#d4cab0", "#ccc1a4", "#c4b898"]
    for k in range(STOREYS + 1):
        z0, z1 = gallery_z(k)
        rect(-TER_HALF, TER_HALF, z0, z1, tints[k], FLOOR_S, 1.0)
    for k in range(STOREYS):
        zf = gallery_z(k)[1]  # the front of storey k's wardrobes
        for sign, side in ((-1, "W"), (1, "E")):
            xc = sign * DOOR_X
            seg(xc - WARD_W / 2, zf, xc + WARD_W / 2, zf, GRAB_S, 3.2)
            hx, hz = sign * HATCH_X, zf + TER_DEPTH * 0.62
            good = EXAMPLE_TRUE[k] == side
            rect(hx - 0.75, hx + 0.75, hz - 0.75, hz + 0.75, GRAB if good else "#ffffff", GRAB_S if good else "#8a8a8a", 1.0)
            if not good:
                seg(hx - 0.75, hz - 0.75, hx + 0.75, hz + 0.75, "#8a8a8a", 0.9)
                seg(hx - 0.75, hz + 0.75, hx + 0.75, hz - 0.75, "#8a8a8a", 0.9)
        rx = rack_x(1.0 + 1.7 * k, k) * 0.55
        rect(rx - 1.0, rx + 1.0, gallery_z(k)[0] + 0.25, gallery_z(k)[0] + 1.0, HIT, HIT_S, 0.9)
    zt = gallery_z(STOREYS)[1]
    rect(-TER_HALF, -DAIS_HALF, zt, DAIS_Z1, WALL, WALL, 0)
    rect(DAIS_HALF, TER_HALF, zt, DAIS_Z1, WALL, WALL, 0)
    rect(-DAIS_HALF, DAIS_HALF, zt, DAIS_Z1, "#ecc9c9", "#9a4a4a", 1.0)
    for z0 in (174.0, 176.3, 178.6):
        seg(-DAIS_HALF + 0.3, z0, -DAIS_HALF + 0.3, z0 + 1.9, "#4a78b5", 3.0)
    circ(4.9, 177.4, 0.9, "#c7b3df", "#6b4b8a", 1.0)
    seg(-DOOR_W / 2, DAIS_Z1, DOOR_W / 2, DAIS_Z1, GOLD, 5.0)
    label(-11.0, 163.6, "■ 열리는 지붕 문 · ⊠ 잠긴 문(예)", 8.5, "start", GRAB_S, dy=3)
    label(11.4, HALL_Z + 3.4, "회랑 G0 → G5의 높이: 1.5 · 3.9 · 6.3 · 8.7 · 11.1 · 13.5 m", 8.5, "end", SOFT, dy=3)
    label(-DAIS_HALF - 1.0, 177.0, "삼면 거울", 8.5, color="#2d5b8c", dy=3, halo=True)
    label(-13.6, HALL_Z + 3.0, f"출구 ({EXIT[0]:g}, {EXIT[1]:g}, {EXIT[2]:g})", 9.5, "end", INK, dy=3)
    label(14.4, HALL_Z + 3.4, f"왕의 문 {DOOR_W:g} × {DOOR_H:g} m — 다음 구간으로", 9, "end", "#7a5a08", "bold", dy=3)
    arrow((0, DAIS_Z1 - 1.6), (0, HALL_Z + 3.4), "#444", 1.3, 3.4)
    arrow((0, -5.2), (0, 1.2), "#444", 1.3, 3.4)
    label(-8.6, -2.2, "입구 (0, 0, 0)", 9.5, color=INK, dy=-2)

    # ---------------------------------------------------------------- the easy way (only when relief is on)
    easy = arc_pts(SLIDE_C, SLIDE_R + SLIDE_W / 2 + 1.2, 0, 90, 16) + [(13.0, 117.0), (-10.0, 117.0), (-18.7, 112.0)]
    out.append(f'<polyline points="{pstr(easy)}" fill="none" stroke="{EASY}" stroke-width="2.4" stroke-dasharray="7 4"/>')
    for xpost in (8.0, 2.0, -4.0, -10.0):
        circ(xpost, 117.0, 0.35, EASY, EASY)
    for k in range(STOREYS):
        zf = gallery_z(k)[1] - 0.55
        run = TER_RISE / math.tan(math.radians(RELIEF_SLOPE))
        xa, xb = (-8.9, -8.9 + run) if k % 2 == 0 else (8.9, 8.9 - run)
        seg(xa, zf, xb, zf, EASY, 2.0, 'stroke-dasharray="6 3"')
    seg(13.0, 117.0, 16.4, 119.6, EASY, 0.7)
    label(16.8, 120.0, "쉬운 길 때만 — 미끄럼 바깥 난간길 → 접자 다리(높이 0)", 8.5, "start", EASY, dy=3)
    label(19.4, HALL_Z + 3.4, "쉬운 길 때만 — 눕는 옷장 사다리(층마다 13°)", 8.5, "end", EASY, dy=3)

    # ---------------------------------------------------------------- the way
    way = pstr([(x, z) for x, _, z, _ in PATH])
    out.append(f'<polyline points="{way}" fill="none" stroke="#ffffff" stroke-width="5" stroke-opacity="0.7" stroke-linejoin="round"/>')
    out.append(f'<polyline points="{way}" fill="none" stroke="{PATHC}" stroke-width="2.1" stroke-linejoin="round"/>')
    acc, nxt = 0.0, 9.0
    for a, b in zip(PATH, PATH[1:]):
        d = math.hypot(b[0] - a[0], b[2] - a[2])
        while d > 0 and acc + d >= nxt:
            f = (nxt - acc) / d
            mx, my = P(a[0] + (b[0] - a[0]) * f, a[2] + (b[2] - a[2]) * f)
            (ax_, ay_), (bx_, by_) = P(a[0], a[2]), P(b[0], b[2])
            t = math.atan2(by_ - ay_, bx_ - ax_)
            pts = [
                (mx + 5.5 * math.cos(t), my + 5.5 * math.sin(t)),
                (mx - 4.5 * math.cos(t - 0.6), my - 4.5 * math.sin(t - 0.6)),
                (mx - 4.5 * math.cos(t + 0.6), my - 4.5 * math.sin(t + 0.6)),
            ]
            out.append('<polygon points="{}" fill="{}"/>'.format(" ".join(f"{x:.1f},{y:.1f}" for x, y in pts), PATHC))
            nxt += 16.0
        acc += d

    # checkpoints, where the teams bunch up, beat numbers
    offs = {
        0: (-2.6, 0),
        1: (0, 0),
        2: (0, 0),
        3: (-3.2, 0),
        4: (-6.4, 0),
        5: (0, 2.3),
        6: (1.6, 1.7),
        7: (-1.2, -3.2),
        8: (0, 1.4),
        9: (0, 0),
        10: (0, 0),
        11: (-3.2, 0),
    }
    for n, x, _, z, _, _ in CHECKPOINTS:
        xx, zz = x + offs[n][0], z + offs[n][1]
        circ(xx, zz, 1.0, "#ffffff", CPC, 1.7)
        xp, yp = P(xx, zz)
        text(xp, yp + 3.3, str(n), 8.5, color=CPC, weight="bold")
    for name, x, z, r, ba in (
        ("가", ISL_B[0], ISL_B[1], 5.3, 225),
        ("나", TABLE_X, 77.4, 7.3, 205),
        ("다", -7.0, 105.5, 4.9, 315),
        ("라", MBOX[0] - 5.9, MBOX[1], 5.2, 180),
        ("마", 0.0, 163.0, 8.7, 300),
    ):
        circ(x, z, r, "none", CLASH, 1.3, 'stroke-dasharray="7 4" stroke-opacity="0.85"')
        cxp, cyp = P(x, z)
        cxp += r * S * math.cos(math.radians(ba))
        cyp += r * S * math.sin(math.radians(ba))
        circ_px(cxp, cyp, 8, "#ffffff", CLASH, 1.4)
        text(cxp, cyp + 3.6, name, 9.5, color=CLASH, weight="bold")
    for t, x, z in (
        ("①", -1.0, 31.5),
        ("②", TABLE_X + 4.6, 70.5),
        ("③", TABLE_X + 6.9, 90.4),
        ("④", -3.6, 96.8),
        ("⑤", -8.6, 127.5),
        ("⑥", -20.6, 147.6),
        ("⑦", -11.4, 161.2),
    ):
        badge(x, z, t)

    # the scale, a pawn, north, and the notes inside the plan
    for i, t in enumerate(
        (
            "길은 한 줄이다(파란 줄, 화살표 = 가는 방향). 금실 한 가닥이 옷방을 S자로 꿰맨다 —",
            "동쪽 재단대 위(0) → 비단을 타고 우물 속으로(−6.4) → 도는 옷걸이에 매달려 다시 위로(0) →",
            "서쪽 오르골을 반 바퀴 → 진주 목걸이(1.5) → 북쪽 옷장 단 다섯 층(13.5) → 왕의 문.",
        )
    ):
        label(-31.6 + 3.2 * i, 14.5, t, 9.5, "start", "#17324f", dy=3)
    sx0, sy0 = P(-18.6, 15.0)
    line_px(sx0, sy0, sx0 + 10 * S, sy0, INK, 2.0)
    for i in (0, 10):
        line_px(sx0 + i * S, sy0 - 4, sx0 + i * S, sy0 + 4, INK, 1.4)
    text(sx0 + 5 * S, sy0 - 7, "10 m", 10)
    circ_px(sx0 + 10 * S + 24, sy0, 0.3 * S, "#222", "#222")
    text(sx0 + 10 * S + 32, sy0 + 3.5, "= 폰 한 명(어깨 0.6 m, 키 1.75 m)", 9, "start", SOFT)
    nx, ny = P(-18.6, 66.0)
    arrow_px(nx - 16, ny, nx + 18, ny, "#444", 1.3, 3.2)
    text(nx + 25, ny + 3.5, "북(+z)", 9.5, "start", "#444")
    for i, t in enumerate(
        (
            "빨간 점선 동그라미 가 ~ 마 = 두 팀이 뭉쳐 부딪치는 자리.",
            "파란 동그라미 0 ~ 11 = 체크포인트. 초록 점선 = 쉬운 길이 켜졌을 때만 놓이는 길.",
            "⑦이 따라붙는 구간이다 — 먼저 간 사람이 틀려 가며 찾고, 뒷사람은 남은 흔적을 보고 오른다.",
        )
    ):
        label(22.8 + 3.2 * i, 129.0, t, 9.5, "start", "#444", dy=3)

    for zt in range(0, 181, 20):
        (xa, ya) = P(X1, zt)
        line_px(xa, ya + 2, xa, ya + 7, SOFT, 1)
        text(xa, ya + 18, f"z {zt}", 9, color=SOFT)
    text(ML - 8, P(X0, 0)[1] + 10, "서 −x", 9, "end", SOFT)
    text(ML - 8, P(X1, 0)[1] - 2, "동 +x", 9, "end", SOFT)

    # ---------------------------------------------------------------- height along the way
    sx = (W - ML - 46) / length

    def E(s, y):
        return ML + s * sx, PR_TOP + (YT - y) * SY

    text(
        ML,
        PR_TOP - 40,
        f"길을 따라 본 높이 (가로 = 입구에서 걸어온 거리 {length:.0f} m, 세로 = 높이 — 세로를 {SY / sx:.1f}배 키워 그렸다)",
        12,
        "start",
        weight="bold",
    )
    rect_px(ML, PR_TOP, length * sx, PR_H, "#f7f9fb", "#c8d0da")
    acc_s, bounds, prof = 0.0, [0.0] * (len(PIECES) + 1), [(0.0, 0.0)]
    for a, b in zip(PATH, PATH[1:]):
        acc_s += math.dist(a[:3], b[:3])
        prof.append((acc_s, b[1]))
        bounds[b[3] + 1] = acc_s
    shade = {1: "#efe6f7", 3: "#efe6f7", 4: "#f6efdc", 5: "#f3e4f7", 6: "#fbe9d2", 8: "#e9e2f3", 10: "#f4f1e6", 11: "#f2e7d2"}
    for i in range(len(PIECES)):
        if i in shade:
            xa, xb = E(bounds[i], 0)[0], E(bounds[i + 1], 0)[0]
            rect_px(xa, PR_TOP, xb - xa, PR_H, shade[i], "none", 0)
            text((xa + xb) / 2, PR_TOP - 8, SHORT[i], 10.5, weight="bold")
    for yt in (LOW_Y, MID_Y, 0.0, 1.5, 3.9, 6.3, 8.7, 11.1, 13.5):
        line_px(ML, E(0, yt)[1], ML + length * sx, E(0, yt)[1], "#dfe5eb", 0.8)
        text(ML - 6, E(0, yt)[1] + 3, f"{yt:g}", 8.5, "end", SOFT)
    line_px(ML, E(0, 0)[1], ML + length * sx, E(0, 0)[1], "#b9c2cc", 1.0)
    out.append(
        '<polyline points="{}" fill="none" stroke="{}" stroke-width="2.2" stroke-linejoin="round"/>'.format(
            " ".join("{:.1f},{:.1f}".format(*E(s_, y)) for s_, y in prof), PATHC
        )
    )
    for n, x, y, z, _, _ in CHECKPOINTS:
        best = min(range(len(PATH)), key=lambda i: math.dist(PATH[i][:3], (x, y, z)))
        cxp, cyp = E(prof[best][0], prof[best][1])
        circ_px(cxp, cyp - 10, 6, "#ffffff", CPC, 1.5)
        text(cxp, cyp - 7, str(n), 8, color=CPC, weight="bold")
    for i, t, yv in (
        (5, f"비단을 타고 −{SLIDE_DROP:g} m", 3.4),
        (6, f"옷자락에 매달려 +{HEM_HIGH - HEM_LOW:g} m(실려 오른다)", 5.6),
        (10, "처졌다 오른다", 4.6),
        (11, f"사다리 {TER_RISE:g} m × {STOREYS}층", 1.2),
    ):
        xa, xb = E(bounds[i], 0)[0], E(bounds[i + 1], 0)[0]
        text((xa + xb) / 2 + (62 if i == 11 else 0), E(0, yv)[1], t, 9, color="#17324f")
    for st in range(0, int(length) + 1, 40):
        xa = E(st, 0)[0]
        line_px(xa, PR_TOP + PR_H, xa, PR_TOP + PR_H + 4, SOFT, 1)
        text(xa, PR_TOP + PR_H + 14, f"{st} m", 8.5, color=SOFT)
    text(
        ML + length * sx,
        PR_TOP + PR_H + 28,
        "8 m 넘게 떨어지면 마지막 체크포인트로 돌아간다(우물의 바닥은 −20 m). 길이 제 위나 곁을 다시 지나는 곳은 없다 — 건너뛸 지름길이 없다.",
        9,
        "end",
        SOFT,
    )

    draw_panels()

    # ---------------------------------------------------------------- time budget
    text(
        ML,
        TB_TOP - 14,
        f"시간 예산 — 보통 플레이어 혼자 {total:.0f}초({int(total // 60)}분 {round(total % 60):02d}초), "
        f"열두 명 혼잡 보정 ×{CROWD} = {total * CROWD:.0f}초({int(total * CROWD // 60)}분 {round(total * CROWD % 60):02d}초). "
        f"스킬의 목표 150 ~ 180초 · 금고실 약 2분 30초 · v0.1 135초",
        12,
        "start",
        weight="bold",
    )
    colors = {
        0: "#d8c9a3",
        1: "#d8c9a3",
        2: "#d8c9a3",
        3: "#d8c9a3",
        4: "#d8c9a3",
        5: "#c9b3dc",
        6: "#c9b3dc",
        7: "#c9b3dc",
        8: "#c9b3dc",
        9: "#c9b3dc",
        10: "#c9b3dc",
        11: "#a9c4e2",
        12: "#a9c4e2",
    }
    bw = W - ML - 46
    x = float(ML)
    for i, m, mv, w, f in rows:
        sec = mv + w + f
        ws = bw * sec / total
        rect_px(x, TB_TOP, ws, 34, colors[i], "#ffffff", 1.5)
        if ws > 56:
            text(x + ws / 2, TB_TOP + 15, SHORT[i], 10)
            text(x + ws / 2, TB_TOP + 28, f"{sec:.1f}초", 10, color="#333")
        else:
            text(x + ws / 2, TB_TOP + 47, SHORT[i], 8, color=SOFT)
            text(x + ws / 2, TB_TOP + 57, f"{sec:.1f}", 8, color=SOFT)
        x += ws
    lead = STOREYS / 2 * WRONG_COST
    caught, gap = catch_up()
    text(
        ML,
        TB_TOP + 78,
        "한 칸 = 이동(달리기 2.5 m/s, 타는 것은 그 장치의 시간) + 장치 기다림 + 실패할 확률 × 그 값. 대계단 현관홀 기획서의 셈법이고, 확률은 짐작이다.",
        10,
        "start",
        SOFT,
    )
    text(
        ML,
        TB_TOP + 94,
        f"⑦은 따라붙는 구간이다: 위 숫자는 정답이 다 드러난 뒤의 시간이고, 선두 혼자는 평균 {lead:.0f}초를 더 잃는다. "
        f"10초 앞서 들어온 선두가 따라잡히는 판 {caught * 100:.0f} %, 나갈 때 기대 격차 {gap:.1f}초.",
        10,
        "start",
        SOFT,
    )

    lx, ly = ML, TB_TOP + 116
    items = (
        (FLOOR, FLOOR_S, "걷는 바닥", ""),
        (REST, REST_S, "쉬는 곳(체크포인트 받침)", ""),
        (RIDE, RIDE_S, "움직이며 실어 가는 것", ""),
        (GRAB, GRAB_S, "잡고 매달리는 것(옷 · 사다리)", ""),
        (HIT, HIT_S, "치는 것 · 미는 것", ""),
        (NOCL, NOCL_S, "못 잡는 면 · 못 걷는 곳", ""),
        ("none", EASY, "쉬운 길 때만 생김", 'stroke-dasharray="5 3"'),
    )
    for i, (fill, stroke, t, extra) in enumerate(items):
        bxl = lx + i * 186
        out.append(f'<rect x="{bxl}" y="{ly}" width="22" height="14" fill="{fill}" stroke="{stroke}" stroke-width="1.4" {extra}/>')
        text(bxl + 29, ly + 11, t, 10, "start")
    text(
        ML,
        ly + 40,
        f"만드는 법: python -X utf8 ArtSource/PawnRush/RoyalWardrobe/wardrobe_layout.py Docs/PawnRush/Mockups/{REQ}_RoyalWardrobe.svg "
        "(인자 없이 돌리면 설계서의 표만 찍는다)",
        9,
        "start",
        SOFT,
    )
    out.append("</svg>")


if __name__ == "__main__":
    if len(sys.argv) > 2:
        sys.exit(__doc__)
    tables()
    if len(sys.argv) == 2:
        draw()
        with open(sys.argv[1], "w", encoding="utf-8", newline="\n") as f:
            f.write("\n".join(out))
        print(f"wrote {sys.argv[1]} ({W} x {H})")

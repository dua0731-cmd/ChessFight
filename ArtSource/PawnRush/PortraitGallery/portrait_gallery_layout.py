# The royal portrait gallery (왕실 초상화 회랑, Pawn Rush 2-2, mid obstacle course, level design v0.1): the one place
# its numbers are worked out. Section frame: the entry's threshold is the origin, x east, y up, z north (the way in).
#
# The place: a long gallery (20 m wide, 24 m to the skylight) on the day the new king's portrait is hung. Both long
# walls are 5 m thick with the servants' passages inside them, entered through portrait doors; at the north end the
# great equestrian portrait. Workers carry empty frames across the floor, the gallery keepers look into the walls
# through the portraits' eye holes, a restorer works on the scaffold bridge, the store keeper pulls the hanging racks
# out of the picture store in the west wall, the hanging crews move the boards on the frame beam, a servant turns the
# skylight's shading louvers for the unveiling.
# The way (structure A "그림 뒤의 길", the user's pick, R1057): over the gallery floor between the crates, in through the
# revolving portrait door into the east wall, up the servants' stair, west over the scaffold bridge (9.5 m), up through
# the picture store in the west wall, east over the frame beam (14 m), up the east wall's upper passage, west over the
# skylight walk (18.5 m), north through the five portrait rooms to the equestrian portrait and the exit.
#
#   python portrait_gallery_layout.py                 prints the tables (markdown, pasted into the design doc as they are)
#   python portrait_gallery_layout.py <plan.svg>      also draws the plan, the side view and the time budget
#
# The devices (R1062, the user's pick "권하는 짝 + A로"): ① the empty frames carried across, ①→② the revolving portrait
# door, ② the keepers' eye holes, ③ the restorer's seesaw plank, ④ the hanging racks, ⑤ the boards moved along the beam,
# the east upper ladder (a rest), ⑥ the shading louvers, ⑦ the doors behind the portraits (the catch-up stretch).
# No easy way (the user, 12-09). Nothing here is in Unity yet; nobody has run it; the numbers are worked out by hand
# from the pawn's rules (references/numbers.md).

import math
import random
import sys


def clamp(v, a, b):
    return max(a, min(b, v))


# ---------------------------------------------------------------- pawn numbers (RagdollTuning.asset, numbers.md)
RUN, SPRINT, CLIMB_UP, STAMINA, ROOK = 2.5, 3.6, 1.2, 8.0, 0.7   # ROOK: a rook climbs this much as fast
JUMP_LEDGE, RUN_JUMP = 0.6, 1.5                   # a ledge jumped onto; a gap crossed at a run (designed)
WALK_SLOPE = 19.5                                 # degrees walked up
KNOCK_FALL, MAX_DROP, DOWN = 4.1, 8.0, 1.2         # falls longer than KNOCK_FALL knock a pawn down for DOWN seconds
TOP_OUT, TOP_IN = 0.45, 0.63                       # over the top of a climb, standing this far in
RESPAWN = 2.3                                      # falling 8 m (1.3 s) and coming back at the checkpoint (assumed 1 s)
CROWD = 1.12
STAIR_HALL, BANQUET = 157.0, 160.0

# ---------------------------------------------------------------- the levels and the walls
FLOOR, STAIR_TOP, BRIDGE_Y, STORE_Y, BEAM_Y, SKY_Y = 0.0, 6.0, 9.5, 10.5, 14.0, 18.5
CEILING, SKYLIGHT = 24.0, (22.0, 26.0)
ROOM = (-15.0, 15.0, 0.0, 162.0)                   # the gallery with its two thick walls; the north wall z 160-162
EAST_WALL, WEST_WALL = (10.0, 15.0), (-15.0, -10.0)
PASSAGE_E, PASSAGE_W = (10.5, 14.5), (-14.5, -10.5)    # the servants' passages inside the walls (4 m)
FOYER = (-6.0, 6.0, 0.0, 8.0)
FLOOR_AREA = (-10.0, 10.0, 8.0, 46.0)              # the only part of the gallery floor the way uses
STANDING = (-10.0, 10.0, 46.0, 49.0)               # big portraits stood on edge, 7 m: the floor ends here
EXIT = (0.0, SKY_Y, 160.0)

# ---------------------------------------------------------------- ① the empty frames (the gallery floor)
# Rows of picture crates (2.6 m, planed faces - not climbed) across the floor, each with one 4 m gap, west and east in
# turn; between them three carrying lanes. Pairs of workers carry empty frames on edge from the store door in the west
# wall to the hanging places at the east wall: the frame spans the lane (3.6 m, the two workers at its ends fill the
# rest), carried a hand above the floor: the bottom bar's top at 0.18 m (under the 0.25 m step a pawn takes by
# itself), the top bar from 1.48 m - running or jumping, the head meets it; a dive goes through the 3.3 x 1.3 m hole. The way runs along each lane to the next gap: with the frames in lanes 1 and 3, against them in 2.
ROWS = [(12.0, 15.0, -7.0, -3.0), (19.8, 22.8, 3.0, 7.0), (27.6, 30.6, -7.0, -3.0), (35.4, 38.4, 3.0, 7.0)]
LANES = [(15.0, 19.8), (22.8, 27.6), (30.6, 35.4)]  # z; 4.8 m = frame 3.6 + a worker at each end
CRATE_H = 2.6
FRAME_W, FRAME_H, FRAME_LOW, FRAME_BAR = 3.6, 1.6, 0.03, 0.15
HOLE = (FRAME_LOW + FRAME_BAR, FRAME_LOW + FRAME_H - FRAME_BAR)   # 0.18 - 1.48 m
FRAME_SPEED, FRAME_EVERY = 1.2, 6.0                 # m/s; a frame every 6 s in each lane
FRAME_AT = [0.0, 2.0, 4.0]                          # each lane's phase
FRAME_X0, FRAME_X1 = -10.6, 10.6                    # out of the store door, into the east wall
LANE_RUN = 10.0                                     # the way along each lane, gap to gap
DIVE_LOSS = 0.4                                     # s: up again after the dive's slide (the slide itself gains)
FRAME_MISS, FRAME_COST = 0.2, DOWN + 0.8            # a dive that meets a bar or a worker: down, then the next frame


def frames_in_lane(lane, t):
    # The x of each frame in the lane at time t (all carried east).
    out = []
    span = (FRAME_X1 - FRAME_X0) / FRAME_SPEED
    k = math.floor((t - FRAME_AT[lane]) / FRAME_EVERY)
    for j in range(int(span // FRAME_EVERY) + 2):
        age = t - FRAME_AT[lane] - (k - j) * FRAME_EVERY
        if 0.0 <= age <= span:
            out.append(FRAME_X0 + age * FRAME_SPEED)
    return out


def frames_met(against):
    # Frames a runner meets running LANE_RUN along a lane: the frames are FRAME_SPEED * FRAME_EVERY apart.
    rel = RUN + FRAME_SPEED if against else RUN - FRAME_SPEED
    return rel * (LANE_RUN / RUN) / (FRAME_SPEED * FRAME_EVERY)


FRAMES = frames_met(False) + frames_met(True) + frames_met(False)
FRAME_TIME = FRAMES * (DIVE_LOSS)
FRAME_FAIL = FRAMES * FRAME_MISS * FRAME_COST

# ---------------------------------------------------------------- ①→② the revolving portrait door (the east wall)
# Four portraits back to back on a pivot in a round niche of the east wall (radius 2.6 m): one quarter opens on the
# gallery, the one clockwise from it (seen from above) on the servants' passage, the other two on solid wall. A quarter
# holds three pawns (four, squeezed). Whoever stands in it pushes a wing: the door turns the way the stronger side
# pushes (weight: pawn 1, rook 1.5, queen 2). A quarter turn clockwise takes a pawn through. Every 10 s a servant
# with a portrait under his arm comes from the passage side and pushes it the other way (weight 3) - a little bell on
# the frame rings 1 s before: whoever is in the turning quarter goes back a quarter, into the dark pocket.
DOOR_C, DOOR_R, DOOR_OPEN = (12.4, 43.0), 2.6, 5.2  # the niche; the opening in the wall face (z 40.4 - 45.6)
DOOR_HOLDS = 3
DOOR_TURN = {1: 2.0, 2: 1.3, 3: 1.0}                # s for a quarter turn, by pushers
DOOR_STEP = 1.0 + 0.6                               # s into the quarter and out of it on the far side
SERVANT_EVERY, SERVANT_WARN, SERVANT_TURN, SERVANT_W = 10.0, 1.0, 2.0, 3.0
DOOR_IN = DOOR_STEP + DOOR_TURN[1]
SERVANT_P = DOOR_TURN[1] / SERVANT_EVERY            # he starts while you push (the bell lets the rest wait)
SERVANT_COST = SERVANT_TURN + 2 * DOOR_TURN[1]      # turned back a quarter, then two quarters forward
DOOR_WAIT = (SERVANT_WARN / SERVANT_EVERY) * SERVANT_WARN + 0.5   # waiting out a bell; finding a free quarter


def servant_pushing(t):
    return (t % SERVANT_EVERY) >= SERVANT_EVERY - SERVANT_TURN


# ---------------------------------------------------------------- ② the eye holes (the servants' stair in the east wall)
# The stair climbs the passage 6 m over 18 m (18.4 degrees). The gallery keepers walk the gallery side with lanterns
# and put an eye to a portrait's eye holes: the portrait's eyes glow (0.8 s), then two red beams cross the passage
# (2 s). Whoever moves in the beam (over 0.5 m/s - being pushed counts) is caught: a servant steps out of the little
# door at the foot of the stair and carries him back down. Standing still is safe - also on the ladder: a pawn hanging
# still on a ladder spends no stamina. Five eyes: four on the stair, one at the ladder to the bridge.
STAIR_Z = (49.0, 67.0)
LADDER_Z, LADDER_H = 69.6, BRIDGE_Y - STAIR_TOP     # 3.5 m up to the bridge's doorstep
EYES = [51.5, 55.5, 59.5, 63.5, LADDER_Z]          # z of each eye's beam
EYE_ZONE = 2.6                                      # m of the way each beam covers
EYE_CYCLE, EYE_WARN, EYE_LIT = 6.0, 0.8, 2.0
EYE_AT = [0.0, 3.0, 1.5, 4.5, 0.75]
CARRY = 2.0                                         # s carried down by the servant


def eye_state(i, t):
    k = (t - EYE_AT[i]) % EYE_CYCLE
    if k < EYE_WARN:
        return "warn"
    if k < EYE_WARN + EYE_LIT:
        return "lit"
    return "dark"


def stair_y(z):
    return STAIR_TOP * clamp((z - STAIR_Z[0]) / (STAIR_Z[1] - STAIR_Z[0]), 0.0, 1.0)


EYE_BUSY = (EYE_WARN + EYE_LIT) / EYE_CYCLE
EYE_CROSS = EYE_ZONE / RUN
EYE_WAIT_ONE = EYE_BUSY * (EYE_WARN + EYE_LIT) / 2.0 + (EYE_CROSS / EYE_CYCLE) * EYE_LIT
EYE_P = 0.08                                        # caught per eye (a late start, a bump)
EYE_COST = [CARRY + (z - STAIR_Z[0]) / RUN for z in EYES[:-1]] + [CARRY + LADDER_H / CLIMB_UP]

# ---------------------------------------------------------------- ③ the restorer's seesaw (the scaffold bridge, 9.5 m)
# The scaffold bridge crosses the gallery on the slant: fixed scaffold boards from the east doorstep, a plank 10.4 m
# long and 2.2 m wide on one trestle in the middle (the scaffold tower), fixed boards on to the west doorstep. No rails.
# The restorer walks the plank end to end with two paint buckets (weight 3), stopping at each end to paint the
# portrait under the bridge with a long brush. The plank tips toward the heavier side, up to 12 degrees (its ends
# 1.08 m off the boards). Stepping down off a plank end or onto it is free; stepping up only 0.6 m (a jump) - so the
# plank can be got on and off while its west end is no more than 0.6 m down (6.6 degrees). Your own weight at the west
# end tips it west: the leader alone on the far end holds it down for himself; those just getting on at the east end
# lift it for him.
BRIDGE_E, BRIDGE_W = (10.0, 74.0), (-10.0, 80.0)  # the bridge's ends (middle of its width)
BRIDGE_L = math.hypot(BRIDGE_E[0] - BRIDGE_W[0], BRIDGE_E[1] - BRIDGE_W[1])
SEE_L, SEE_WIDE = 10.4, 2.2
SEE_HALF = SEE_L / 2.0
SEE_MAX, SEE_RATE = 12.0, 6.0                       # degrees; degrees a second
RESTORER_W, RESTORER_V, RESTORER_PAINT = 3.0, 1.0, 2.5
SEE_K = SEE_MAX / (RESTORER_W * SEE_HALF)           # degrees per unit weight per metre from the trestle
SEE_STEP = math.degrees(math.asin(JUMP_LEDGE / SEE_HALF))
SEE_CYCLE = 2 * (SEE_L / RESTORER_V + RESTORER_PAINT)
WEIGHT = {"폰": 1.0, "비숍": 1.0, "나이트": 0.8, "룩": 1.5, "퀸": 2.0}


def restorer_s(t):
    # Where the restorer is along the plank, -SEE_HALF (east end) .. +SEE_HALF (west end).
    k = t % SEE_CYCLE
    walk = SEE_L / RESTORER_V
    if k < RESTORER_PAINT:
        return -SEE_HALF
    k -= RESTORER_PAINT
    if k < walk:
        return -SEE_HALF + k * RESTORER_V
    k -= walk
    if k < RESTORER_PAINT:
        return SEE_HALF
    k -= RESTORER_PAINT
    return SEE_HALF - k * RESTORER_V


def seesaw_target(t, loads=()):
    # loads: (weight, s) of the pieces on the plank. + = the west end down.
    m = RESTORER_W * restorer_s(t) + sum(w * s for w, s in loads)
    return clamp(SEE_K * m, -SEE_MAX, SEE_MAX)


def seesaw_crossing(dt=0.02, starts=120):
    # One pawn alone, arriving at the plank's east end at a random moment of the restorer's walk: the seconds it waits
    # to get on and to get off, and how often it meets him on the way (a bump or squeezing past on 2.2 m).
    total = SEE_CYCLE * 3
    ang, theta = [], 0.0
    for n in range(int(total / dt)):
        theta += clamp(seesaw_target(n * dt) - theta, -SEE_RATE * dt, SEE_RATE * dt)
        ang.append(theta)
    waits_on, waits_off, meets = [], [], 0
    for i in range(starts):
        t0 = SEE_CYCLE + SEE_CYCLE * i / starts
        n = int(t0 / dt)
        th = ang[n]
        w_on = 0.0
        while th > SEE_STEP:
            n += 1
            w_on += dt
            th += clamp(seesaw_target(n * dt) - th, -SEE_RATE * dt, SEE_RATE * dt)
        s, met = -SEE_HALF, False
        while s < SEE_HALF:
            n += 1
            s += RUN * dt
            th += clamp(seesaw_target(n * dt, ((1.0, s),)) - th, -SEE_RATE * dt, SEE_RATE * dt)
            if abs(restorer_s(n * dt) - s) < 0.6:
                met = True
        w_off = 0.0
        while th > SEE_STEP:
            n += 1
            w_off += dt
            th += clamp(seesaw_target(n * dt, ((1.0, SEE_HALF),)) - th, -SEE_RATE * dt, SEE_RATE * dt)
        waits_on.append(w_on)
        waits_off.append(w_off)
        meets += met
    return sum(waits_on) / starts, sum(waits_off) / starts, meets / starts


SEE_WAIT_ON, SEE_WAIT_OFF, SEE_MEET = seesaw_crossing()
SEE_BUMP = 0.5 * DOWN                               # half the meetings end in a knock against his buckets
SEE_FALL_P, SEE_FALL_COST = 0.05, RESPAWN + 1.0 + (BRIDGE_L / 2) / RUN + 1.0

# ---------------------------------------------------------------- ④ the hanging racks (the picture store, west wall)
# The store goes deep into the west wall (x -20 .. -10): the passage along its east side, the rack bay west of it.
# The racks are mesh panels hung from rails in the ceiling, pictures on them; the store keeper pulls them out across
# the passage on their rails with a hooked pole to take a picture down, and pushes them back. Two of them (3.6 m high)
# close the passage when out: wait for them to go back, slip through the gap as one closes, or climb over. The third
# hangs in front of the 3.5 m step up to the 14 m landing: pulled out it lies against the step's face, and its mesh
# is the only way up - climb it while it is out; if it goes back in with you on it, it carries you into the rack bay.
STORE = (-20.0, -10.0, 81.0, 103.0)
RACK_BAY = (-20.0, -15.0)
STORE_RAMP = (84.0, 94.0)                           # 9.5 -> 10.5 m
STEP_Z = 95.0                                       # the face of the step up to the 14 m landing (z 95 - 103)
PANEL_H, PANEL_SLIDE = 3.6, 4.5                     # m; how far a panel slides
GATES = [86.5, 90.5]                                # z of the two panels that close the passage
GATE_CYCLE, GATE_OUT, GATE_MOVE = 12.0, 4.0, 2.0    # in 4, sliding out 2, out 4, sliding in 2
GATE_AT = [0.0, 4.0]
CLIMB_PANEL_Z = STEP_Z - 0.3
CP_CYCLE, CP_OUT, CP_MOVE = 14.0, 8.0, 2.0          # the climbing panel: out 8, sliding in 2, in 2, sliding out 2
CLIMB_H = BEAM_Y - STORE_Y                          # 3.5 m


def gate_out(i, t):
    # 0 = in the bay, 1 = right across the passage.
    k = (t - GATE_AT[i]) % GATE_CYCLE
    t_in = GATE_CYCLE - GATE_OUT - 2 * GATE_MOVE
    if k < t_in:
        return 0.0
    k -= t_in
    if k < GATE_MOVE:
        return k / GATE_MOVE
    k -= GATE_MOVE
    if k < GATE_OUT:
        return 1.0
    return 1.0 - (k - GATE_OUT) / GATE_MOVE


def climb_panel_out(t):
    k = t % CP_CYCLE
    if k < CP_OUT:
        return 1.0
    k -= CP_OUT
    if k < CP_MOVE:
        return 1.0 - k / CP_MOVE
    k -= CP_MOVE
    t_in = CP_CYCLE - CP_OUT - 2 * CP_MOVE
    if k < t_in:
        return 0.0
    return (k - t_in) / CP_MOVE


GATE_BLOCK = GATE_OUT + GATE_MOVE                   # closed or too narrow (the second half of each slide)
GATE_WAIT_ONE = (GATE_BLOCK / GATE_CYCLE) * GATE_BLOCK / 2.0
CLIMB_TIME = CLIMB_H / CLIMB_UP + TOP_OUT
CP_WINDOW = CP_OUT - CLIMB_TIME                     # a climb started this long into the out time still tops out
CP_WAIT = (CP_CYCLE - CP_WINDOW) ** 2 / (2.0 * CP_CYCLE)
CP_P, CP_COST = 0.12, CP_MOVE + 1.5 + PANEL_SLIDE / RUN + CP_WAIT
GATE_P, GATE_COST = 0.08, 2.5                       # caught in a closing gap: squeezed back out

# ---------------------------------------------------------------- ⑤ the boards on the frame beam (14 m)
# The iron beam the portraits hang from crosses the gallery on the slant; a walkway of loose boards (2 m wide, 1.5 m
# long) lies on its brackets. Three hanging crews work along it from the east end westward, hanging from the beam's
# side rail: a crew lifts the board just west of its gap and lays it in the gap - the gap creeps west, toward you,
# a board every 2.5 s. The worker grips the board's edge (0.6 s, the warning), lifts it (0.5 s), swings it over
# (0.8 s - the gap is two boards then), lays it (0.6 s). Jump the 1.5 m gap at a run; whoever is on the board when
# it is lifted is tipped off - 14 m down, back to the checkpoint at the beam's west end.
BEAM_E, BEAM_W = (10.0, 110.0), (-10.0, 104.0)
BEAM_L = math.hypot(BEAM_E[0] - BEAM_W[0], BEAM_E[1] - BEAM_W[1])
BOARD_L, BOARD_WIDE = 1.5, 2.0
SLOTS = int(round(BEAM_L / BOARD_L))
BOARD_WARN, BOARD_LIFT, BOARD_SWING, BOARD_LAY = 0.6, 0.5, 0.8, 0.6
BOARD_STEP = BOARD_WARN + BOARD_LIFT + BOARD_SWING + BOARD_LAY
CREWS = 3
GAP_CYCLE = SLOTS * BOARD_STEP


def board_gap(crew, t):
    # The slot (0 = west end) of a crew's gap and what the crew is doing.
    k = (t - crew * GAP_CYCLE / CREWS) % GAP_CYCLE
    step = int(k // BOARD_STEP)
    r = k - step * BOARD_STEP
    phase = "warn" if r < BOARD_WARN else "lift" if r < BOARD_WARN + BOARD_LIFT else \
        "swing" if r < BOARD_WARN + BOARD_LIFT + BOARD_SWING else "lay"
    return SLOTS - 1 - step, phase


GAP_WAIT_ONE = (BOARD_LIFT + BOARD_SWING) / BOARD_STEP * (BOARD_LIFT + BOARD_SWING) / 2.0 + 0.2
GAP_P = 0.10
GAP_COST = RESPAWN + 1.0 + (BEAM_L / 2) / RUN

# ---------------------------------------------------------------- the east upper passage (a rest)
UPPER_LADDER_Z, UPPER_LADDER_H = 114.6, 3.5        # 14 -> 17.5 m, then a ramp to 18.5 m

# ---------------------------------------------------------------- ⑥ the shading louvers (the skylight walk, 18.5 m)
# Under the skylight the walk across the gallery is a row of louvers (1 m slats turning on their long axis, across
# the 4 m walk). Standing, they shade the gallery for the unveiling - and leave nothing to stand on. A servant at the
# east end turns the crank: a band of four slats lies flat and travels west at 2 m/s; a new band every 6 s. Ride a
# band: run ahead of it or drop behind it and there is no floor - 18.5 m down, back to the checkpoint at the east end.
# Everyone crosses at the band's speed: the lead cannot grow here.
SKY_E, SKY_W = (10.0, 128.0), (-10.0, 134.0)
SKY_L = math.hypot(SKY_E[0] - SKY_W[0], SKY_E[1] - SKY_W[1])
SKY_WIDE, SLAT = 4.0, 1.0
BAND, WAVE_V, BAND_EVERY = 4.0, 2.0, 6.0


def flat_bands(t):
    # The stretches of the walk (metres from its east end) lying flat at time t.
    out = []
    span = (SKY_L + BAND) / WAVE_V
    k = math.floor(t / BAND_EVERY)
    for j in range(int(span // BAND_EVERY) + 2):
        age = t - (k - j) * BAND_EVERY
        if 0.0 <= age <= span:
            head = age * WAVE_V
            out.append((max(0.0, head - BAND), min(SKY_L, head)))
    return out


BOARD_WINDOW = BAND / WAVE_V
SKY_WAIT = (BAND_EVERY - BOARD_WINDOW) ** 2 / (2.0 * BAND_EVERY)
SKY_RIDE = SKY_L / WAVE_V
SKY_P = 0.08
SKY_COST = RESPAWN + 1.0 + SKY_WAIT + SKY_RIDE / 2.0

# ---------------------------------------------------------------- ⑦ the doors behind the portraits (catch-up A)
# The end balcony is five small portrait rooms one behind the other (12 m wide, 2.5 m deep). Each partition (1 m)
# holds two portraits of the same size (2.4 x 3.2 m, two pawns abreast). One is a servants' hidden door; the other's
# canvas covers a chute down to the store. Which is which: the section's seed, the same for the whole match on every
# PC. Pushing either canvas bulges it the same way; it gives only when the body is through the frame line: the door
# swings open onto the next room, or the box floor behind the canvas tips and the pawn slides 3.5 m down the chute
# into the service corridor under the rooms, runs back, and climbs the ladder to a trapdoor in the same room's floor.
# What stays: the torn canvas with a pawn-shaped hole, and the hidden door standing open with light coming through.
APRON = (-10.0, 10.0, 138.0, 143.0)
GALLERY_W = (-10.0, -6.0, 130.0, 138.0)            # the west upper gallery from the skylight walk to the apron
ROOMS_X = (-6.0, 6.0)
PARTITIONS = [143.0 + 3.5 * k for k in range(5)]    # z of each partition's south face; 1 m thick, rooms 2.5 m deep
DOOR_X = [(-3.0, 0.0), (0.0, 3.0), (-3.0, 0.0), (0.0, 3.0), (-1.5, 1.5)]
DOOR_W, PART_T, ROOM_D = 2.4, 1.0, 2.5
CHUTE_DROP = 3.5
ROOM_COST = 1.4 + 1.2 + CHUTE_DROP / CLIMB_UP + 0.5 + 1.4   # slide, run back, ladder, trapdoor, to the other door
ROOM_KNOWN = 0.6                                    # s to slow through a known door (it stands open once found)
LEAD = 10.0


def room_answer(seed):
    # Which door of each partition is the hidden door (0 = west of the pair). The game's SeededRandom differs: this
    # only shows the idea.
    r = random.Random(seed * 7919 + 2022)
    return [r.randrange(2) for _ in PARTITIONS]


def binom(n, k):
    return math.comb(n, k) / 2.0 ** n


def follow(n, c, lead=LEAD):
    # catch-up.md, the two-runner model: expected gap on leaving and the chance of being caught.
    gap = sum(binom(n, k) * max(0.0, lead - k * c) for k in range(n + 1))
    caught = sum(binom(n, k) for k in range(n + 1) if k * c >= lead)
    return gap, caught


ROOM_GAP, ROOM_CAUGHT = follow(len(PARTITIONS), ROOM_COST)
ROOM_ALONE = len(PARTITIONS) * 0.5 * ROOM_COST


def rooms_zig():
    # The mean way through the rooms once every door is known: from the apron's entry to a random hidden door of each
    # partition in turn, then to the exit.
    total, n = 0.0, 0
    for answer in range(2 ** len(PARTITIONS)):
        pts = [(-2.0, 141.0)]
        for k, z in enumerate(PARTITIONS):
            x = DOOR_X[k][(answer >> k) & 1]
            pts += [(x, z - 0.4), (x, z + PART_T + 0.4)]
        pts.append((EXIT[0], EXIT[2]))
        total += sum(math.dist(a, b) for a, b in zip(pts, pts[1:]))
        n += 1
    return total / n


ROOMS_WAY = rooms_zig()

# ---------------------------------------------------------------- checkpoints
CHECKPOINTS = [("입구", 0.0, FLOOR, 1.5), ("하인 계단 밑", 12.5, FLOOR, 47.5), ("비계 다리 동쪽 문턱", 12.5, BRIDGE_Y, 72.5),
               ("그림 창고 문턱", -12.5, BRIDGE_Y, 82.5), ("들보 서쪽 끝 (창고 위 14 m 단)", -12.5, BEAM_Y, 100.0),
               ("동쪽 위층", 12.5, BEAM_Y, 112.0), ("천창 통로 동쪽 끝", 12.5, SKY_Y, 125.5), ("끝 발코니 앞마루", 0.0, SKY_Y, 140.5)]

# ---------------------------------------------------------------- the way (x, y, z, label, how)
SEED1 = room_answer(1)
WAY = [
    (0.0, FLOOR, 0.0, "입구", "run"), (0.0, FLOOR, 8.0, "현관", "run"), (-5.0, FLOOR, 12.0, "", "run"),
    (-5.0, FLOOR, 15.0, "", "run"), (-5.0, FLOOR, 17.4, "빈 액자 나르기", "run"), (5.0, FLOOR, 17.4, "", "run"),
    (5.0, FLOOR, 22.8, "", "run"), (5.0, FLOOR, 25.2, "", "run"), (-5.0, FLOOR, 25.2, "", "run"),
    (-5.0, FLOOR, 30.6, "", "run"), (-5.0, FLOOR, 33.0, "", "run"), (5.0, FLOOR, 33.0, "", "run"),
    (5.0, FLOOR, 38.4, "", "run"), (8.6, FLOOR, 43.0, "빙글 도는 초상화 문", "run"), (DOOR_C[0], FLOOR, DOOR_C[1], "", "door"),
    (12.5, FLOOR, 46.5, "", "run"), (12.5, FLOOR, STAIR_Z[0], "하인 계단", "run"), (12.5, STAIR_TOP, STAIR_Z[1], "", "run"),
    (12.5, STAIR_TOP, LADDER_Z - 0.3, "", "run"), (12.5, BRIDGE_Y, LADDER_Z + TOP_IN, "", "climb"),
    (12.5, BRIDGE_Y, 73.0, "비계 다리 문턱", "run"), (BRIDGE_E[0], BRIDGE_Y, BRIDGE_E[1], "", "run"),
    (0.0, BRIDGE_Y, 77.0, "물감통 시소", "run"), (BRIDGE_W[0], BRIDGE_Y, BRIDGE_W[1], "", "run"),
    (-12.5, BRIDGE_Y, 81.5, "그림 창고", "run"), (-12.5, BRIDGE_Y, STORE_RAMP[0], "", "run"),
    (-12.5, STORE_Y, STORE_RAMP[1], "", "run"), (-12.5, STORE_Y, STEP_Z - 0.3, "", "run"),
    (-12.5, BEAM_Y, STEP_Z + TOP_IN, "", "climb"), (-12.5, BEAM_Y, 102.0, "", "run"),
    (BEAM_W[0], BEAM_Y, BEAM_W[1], "액자 들보", "run"), (0.0, BEAM_Y, 107.0, "", "run"), (BEAM_E[0], BEAM_Y, BEAM_E[1], "", "run"),
    (12.5, BEAM_Y, 111.0, "동쪽 위층", "run"), (12.5, BEAM_Y, UPPER_LADDER_Z - 0.3, "", "run"),
    (12.5, BEAM_Y + UPPER_LADDER_H, UPPER_LADDER_Z + TOP_IN, "", "climb"), (12.5, SKY_Y, 124.0, "", "run"),
    (SKY_E[0], SKY_Y, SKY_E[1], "천창 통로", "run"), (0.0, SKY_Y, 131.0, "", "run"), (SKY_W[0], SKY_Y, SKY_W[1], "", "run"),
    (-8.0, SKY_Y, 138.0, "서쪽 위층 회랑", "run"), (-2.0, SKY_Y, 141.0, "끝 발코니 앞마루", "run"),
] + [(DOOR_X[k][SEED1[k]], SKY_Y, z + PART_T / 2.0, "그림 뒤의 문" if k == 0 else "", "run") for k, z in enumerate(PARTITIONS)] + [
    (EXIT[0], EXIT[1], EXIT[2], "출구", "run")]                    # through the rooms: seed 1's hidden doors
BEAT_AT = {"①": 4, "①→②": 13, "②": 16, "③": 22, "④": 26, "⑤": 31, "⑥": 38, "⑦": 42}


def idx(label):
    return next(i for i, p in enumerate(WAY) if p[3] == label)


def seg(a, b):
    flat = math.hypot(b[0] - a[0], b[2] - a[2])
    return flat, math.hypot(flat, b[1] - a[1])


def leg(i0, i1, full=False):
    return sum(seg(a, b)[1 if full else 0] for a, b in zip(WAY[i0:i1], WAY[i0 + 1:i1 + 1]))


def run_time(i0, i1):
    # Run legs at RUN (slopes counted along the slope), climbs at CLIMB_UP plus the top-out, the door at its turn.
    t = 0.0
    for a, b in zip(WAY[i0:i1], WAY[i0 + 1:i1 + 1]):
        f, s = seg(a, b)
        if b[4] == "climb":
            t += (b[1] - a[1]) / CLIMB_UP + TOP_OUT + f / RUN
        elif b[4] == "door":
            t += DOOR_IN
        else:
            t += s / RUN
    return t


def way_length():
    total = level = 0.0
    for a, b in zip(WAY, WAY[1:]):
        f, s = seg(a, b)
        level += f
        total += s
    return total, level


def slopes():
    out = []
    for a, b in zip(WAY, WAY[1:]):
        if b[4] == "run" and abs(b[1] - a[1]) > 0.5:
            f, _s = seg(a, b)
            name = next(p[3] for p in reversed(WAY[:WAY.index(b)]) if p[3])
            out.append((name, math.degrees(math.atan2(abs(b[1] - a[1]), f))))
    return out


# ---------------------------------------------------------------- stamina (climbing drains 1 a second while moving)
PITCHES = (
    ("② 하인 계단 끝의 사다리", LADDER_H),
    ("④ 그림 걸이 철망 (14 m 단으로)", CLIMB_H),
    ("④ 닫힌 철망 넘기 (기다리지 않을 때)", PANEL_H),
    ("동쪽 위층 사다리", UPPER_LADDER_H),
    ("⑦ 미끄럼판 뒤 뚜껑문 사다리", CHUTE_DROP),
)


def cost(metres):
    return metres / CLIMB_UP / STAMINA


# ---------------------------------------------------------------- the time budget (the grand stair hall's way of counting)
# move = the way at a run plus climbs and the door; wait = for the device, on average; fail = chance x cost; read = looking.
I_DOOR, I_STAIR, I_BRIDGE = idx("빙글 도는 초상화 문"), idx("하인 계단"), idx("비계 다리 문턱")
I_STORE, I_BEAM, I_UPPER = idx("그림 창고"), idx("액자 들보"), idx("동쪽 위층")
I_SKY, I_WG, I_APRON, I_ROOMS = idx("천창 통로"), idx("서쪽 위층 회랑"), idx("끝 발코니 앞마루"), idx("그림 뒤의 문")
I_LANES = idx("빈 액자 나르기") - 2
LAST = len(WAY) - 1
SEE_ON = BRIDGE_L / RUN
BUDGET = (
    ("입구 → 회랑 바닥 남쪽", leg(0, I_LANES), run_time(0, I_LANES), 0.0, 0.0, 0.0),
    ("① 빈 액자 나르기", leg(I_LANES, I_DOOR), run_time(I_LANES, I_DOOR), FRAME_TIME, FRAME_FAIL, 0.5),
    ("①→② 빙글 도는 초상화 문", leg(I_DOOR, I_STAIR), run_time(I_DOOR, I_STAIR), DOOR_WAIT, SERVANT_P * SERVANT_COST, 0.5),
    ("② 눈구멍의 회랑지기 (계단 · 사다리)", leg(I_STAIR, I_BRIDGE), run_time(I_STAIR, I_BRIDGE), len(EYES) * EYE_WAIT_ONE,
     sum(EYE_P * c for c in EYE_COST), 0.5),
    ("③ 물감통 시소 비계", leg(I_BRIDGE, I_STORE), run_time(I_BRIDGE, I_STORE), SEE_WAIT_ON + SEE_WAIT_OFF,
     SEE_MEET * SEE_BUMP + SEE_FALL_P * SEE_FALL_COST, 1.0),
    ("④ 그림 걸이 철망", leg(I_STORE, I_BEAM), run_time(I_STORE, I_BEAM), len(GATES) * GATE_WAIT_ONE + CP_WAIT,
     len(GATES) * GATE_P * GATE_COST + CP_P * CP_COST, 0.5),
    ("⑤ 옮겨 까는 발판", leg(I_BEAM, I_UPPER), run_time(I_BEAM, I_UPPER), CREWS * GAP_WAIT_ONE, CREWS * GAP_P * GAP_COST, 0.5),
    ("동쪽 위층 사다리 (숨 돌림)", leg(I_UPPER, I_SKY), run_time(I_UPPER, I_SKY), 0.0, 0.0, 0.0),
    ("⑥ 빛 가림 덧살", leg(I_SKY, I_WG), SKY_RIDE + run_time(I_SKY + 2, I_WG), SKY_WAIT,
     SKY_P * SKY_COST, 0.5),
    ("서쪽 위층 회랑 → 앞마루", leg(I_WG, I_APRON), run_time(I_WG, I_APRON), 0.0, 0.0, 0.0),
    ("⑦ 그림 뒤의 문 (다 드러난 뒤)", ROOMS_WAY, ROOMS_WAY / RUN, len(PARTITIONS) * ROOM_KNOWN, 0.0, 1.0),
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
    print("## numbers (portrait_gallery_layout.py)\n")
    print("- 길 %.0f m(평면 %.0f m), 입구 (0, 0, 0) → 출구 (%.0f, %.1f, %.0f), 구간 %.0f × %.0f m(서쪽 그림 창고는 x −20까지)" % (
        total, level, EXIT[0], EXIT[1], EXIT[2], ROOM[1] - ROOM[0], ROOM[3] - ROOM[2]))
    print("- 걷는 비탈: " + ", ".join("%s %.1f°" % (n, d) for n, d in slopes()) + " (한계 %.1f°)" % WALK_SLOPE)
    print("- 층: 계단 꼭대기 %.1f · 비계 다리 %.1f · 그림 창고 %.1f · 들보 %.1f · 천창 통로와 그림방 %.1f m(천창 %.0f ~ %.0f)" % (
        STAIR_TOP, BRIDGE_Y, STORE_Y, BEAM_Y, SKY_Y, SKYLIGHT[0], SKYLIGHT[1]))
    print("- 다리 셋의 길이: 비계 %.1f m · 들보 %.1f m(판 %d장) · 천창 %.1f m" % (BRIDGE_L, BEAM_L, SLOTS, SKY_L))
    print()
    print("| 장치 | 주기 · 창 | 예고 | 한 번 실패한 값 |")
    print("| --- | --- | --- | --- |")
    print("| ① 빈 액자 · 길 셋 | 길마다 %.0f초에 하나, 초당 %.1f m(액자 %.1f × %.1f m, 구멍 %.1f × %.1f m · 높이 %.2f ~ %.2f m) | 일꾼의 구령 · 다가오는 액자 | 테에 걸려 넘어짐 약 %.1f초 |" % (
        FRAME_EVERY, FRAME_SPEED, FRAME_W, FRAME_H, FRAME_W - 2 * FRAME_BAR, HOLE[1] - HOLE[0], HOLE[0], HOLE[1], FRAME_COST))
    print("| ①→② 빙글 도는 초상화 문(반지름 %.1f m, 칸마다 셋) | 미는 사람 하나 %.1f초 · 둘 %.1f초 · 셋 %.1f초에 ¼바퀴. 하인이 %.0f초마다 거꾸로 ¼바퀴(%.1f초) | 문틀의 작은 종 %.1f초 | 어두운 칸으로 되돌아가 약 %.1f초 |" % (
        DOOR_R, DOOR_TURN[1], DOOR_TURN[2], DOOR_TURN[3], SERVANT_EVERY, SERVANT_TURN, SERVANT_WARN, SERVANT_COST))
    print("| ② 눈구멍 %d개(계단 넷 · 사다리 하나) | %.0f초마다, 빛 줄기 %.1f초(길 %.1f m를 덮는다) | 초상화의 눈이 노랗게 %.1f초 | 하인이 계단 밑으로 데려간다, %.1f ~ %.1f초 |" % (
        len(EYES), EYE_CYCLE, EYE_LIT, EYE_ZONE, EYE_WARN, min(EYE_COST), max(EYE_COST)))
    print("| ③ 시소 판자 %.1f × %.1f m | 복원가가 %.1f초에 한 번 오간다(무게 %.0f, 끝에서 %.1f초씩 칠한다) — 최대 %.0f°, 끝이 %.2f m 들리고 내려간다 | 복원가의 걸음 · 판자가 삐걱 | 난간 없이 %.1f m 아래로, 약 %.1f초 |" % (
        SEE_L, SEE_WIDE, SEE_CYCLE, RESTORER_W, RESTORER_PAINT, SEE_MAX, SEE_HALF * math.sin(math.radians(SEE_MAX)), BRIDGE_Y, SEE_FALL_COST))
    print("| ④ 철망 셋(닫는 것 둘 · 오르는 것 하나) | 닫는 철망 %.0f초마다 %.0f초 닫힘(밀려 나오고 들어가는 데 %.0f초씩) · 오르는 철망 %.0f초마다 %.0f초 나와 있음 | 창고지기의 갈고리가 걸리는 소리 | 닫히는 틈에서 밀려 약 %.1f초 · 철망에 실려 들어가 약 %.1f초 |" % (
        GATE_CYCLE, GATE_OUT, GATE_MOVE, CP_CYCLE, CP_OUT, GATE_COST, CP_COST))
    print("| ⑤ 발판 %d장(%.1f m) · 일꾼 조 %d | 조마다 %.1f초에 판 하나 — 틈이 서쪽으로 다가온다(한 바퀴 %.0f초) | 일꾼이 판 끝을 잡는 %.1f초 | %.0f m 아래로, 약 %.1f초 |" % (
        SLOTS, BOARD_L, CREWS, BOARD_STEP, GAP_CYCLE, BOARD_WARN, BEAM_Y, GAP_COST))
    print("| ⑥ 덧살(%.0f m 살) · %.1f m | 누운 살 %.0f장의 띠가 초당 %.1f m로 서쪽으로, %.0f초마다 하나 | 하인이 손잡이를 돌리는 소리 · 살이 눕는 차례 | %.1f m 아래로, 약 %.1f초 |" % (
        SLAT, SKY_L, BAND / SLAT, WAVE_V, BAND_EVERY, SKY_Y, SKY_COST))
    print("| ⑦ 그림방 칸막이 %d개 × 초상화 둘 | 감춰진 정답(씨앗) | 없음 — 두 그림이 똑같이 불룩해진다 | 미끄럼판으로 내려가 같은 칸으로, 약 %.1f초 |" % (len(PARTITIONS), ROOM_COST))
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
    print("- 선두 혼자 ⑦에서 잃는 기대 시간 %d × ½ × %.1f = %.1f초(구간의 %.0f %%), 다섯 칸을 다 맞힐 확률 %.1f %%." % (
        len(PARTITIONS), ROOM_COST, ROOM_ALONE, 100 * ROOM_ALONE / t, 100 * 0.5 ** len(PARTITIONS)))
    print("- 10초 앞선 선두: 나갈 때 기대 격차 %.2f초, 따라잡히는 판 %.0f %%." % (ROOM_GAP, 100 * ROOM_CAUGHT))
    print("- ① 만나는 액자: 같은 쪽 길 %.2f개씩 · 맞은쪽 길 %.2f개 = %.1f개" % (frames_met(False), frames_met(True), FRAMES))
    print("- ③ 시소: 오를 때 %.1f초 · 내릴 때 %.1f초 기다림(혼자, 복원가 한 바퀴 %.1f초를 고루 나눠 걸어 본 값), 복원가를 비켜 지나가는 판 %.0f %%(늘 판자 위에 있다). 오르내릴 수 있는 기울기 %.1f° 아래" % (
        SEE_WAIT_ON, SEE_WAIT_OFF, SEE_CYCLE, 100 * SEE_MEET, SEE_STEP))
    print("- ⑥ 띠를 기다림 %.1f초, 건너는 데 %.1f초(달리면 %.1f초)" % (SKY_WAIT, SKY_RIDE, SKY_L / RUN))
    print("- ⑦ 다 드러난 뒤 그림방을 지나는 길 평균 %.1f m" % ROOMS_WAY)
    print()
    print("| 체크포인트 | 자리 (x, y, z) |")
    print("| --- | --- |")
    for n, (name, x, y, z) in enumerate(CHECKPOINTS):
        print("| %d %s | (%.1f, %.1f, %.1f) |" % (n, name, x, y, z))
    print()
    print("seed 1 answer (hidden door per partition, 0 = west):", room_answer(1), " seed 2:", room_answer(2))


# ---------------------------------------------------------------- the drawing
INK, PAPER, WALL, PASS, FLOORC, CRATE, GOLD, WOOD, IRON, SLATE, STONE, RED, GREEN, BLUE, ORANGE, PURPLE, TEAL, GREY = (
    "#2b2622", "#fbf6ea", "#c9b9a0", "#efe3cc", "#efe6d2", "#b98a5a", "#d9b04a", "#c99a62", "#7d7f86", "#8fa0ad",
    "#d9d2c3", "#c8472f", "#3f8a4e", "#3f6fb5", "#e8853a", "#8a5cc2", "#2f8f8a", "#9a8f80")
BEATS = [("①", "빈 액자 나르기", ORANGE), ("①→②", "빙글 도는 초상화 문", PURPLE), ("②", "눈구멍의 회랑지기", RED),
         ("③", "물감통 시소 비계", ORANGE), ("④", "그림 걸이 철망", BLUE), ("⑤", "옮겨 까는 발판", RED),
         ("⑥", "빛 가림 덧살", TEAL), ("⑦", "그림 뒤의 문 (따라붙는 구간)", PURPLE)]


def esc(s):
    return str(s).replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def draw(path):
    out = []
    W, H = 1640, 1075
    S = 8.9                                          # px a metre
    PX, PY = 60.0, 110.0                             # the plan's top-left (z 0, x -20); north to the right, east down
    XMIN, XMAX = -20.0, 15.0
    P = lambda x, z: (PX + z * S, PY + (x - XMIN) * S)

    def text(x, y, s, size=11, fill=INK, bold=False, anchor="start", rot=None):
        tr = ' transform="rotate(%d %.1f %.1f)"' % (rot, x, y) if rot else ""
        out.append('<text x="%.1f" y="%.1f" font-size="%d" fill="%s" font-weight="%s" text-anchor="%s"%s>%s</text>' % (
            x, y, size, fill, "bold" if bold else "normal", anchor, tr, esc(s)))

    def line(x1, y1, x2, y2, stroke=INK, sw=1.2, dash=None, arrow=False):
        d = ' stroke-dasharray="%s"' % dash if dash else ""
        a = ' marker-end="url(#ar)"' if arrow else ""
        out.append('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="%.1f"%s%s/>' % (x1, y1, x2, y2, stroke, sw, d, a))

    def circle(x, y, r, fill, stroke=INK, sw=1.0, op=1.0):
        out.append('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="%s" stroke="%s" stroke-width="%.1f" opacity="%.2f"/>' % (x, y, r, fill, stroke, sw, op))

    def poly(pts, fill, stroke=INK, sw=1.0, op=1.0, dash=None):
        d = ' stroke-dasharray="%s"' % dash if dash else ""
        out.append('<polygon points="%s" fill="%s" stroke="%s" stroke-width="%.1f" opacity="%.2f"%s/>' % (
            " ".join("%.1f,%.1f" % p for p in pts), fill, stroke, sw, op, d))

    def box(x0, x1, z0, z1, fill, stroke=INK, sw=1.0, op=1.0, dash=None):
        poly([P(x0, z0), P(x0, z1), P(x1, z1), P(x1, z0)], fill, stroke, sw, op, dash)

    def strip(a, b, wide, fill, stroke=INK, sw=1.0, op=1.0):
        # a band of the given width between two plan points (x, z)
        dx, dz = b[0] - a[0], b[1] - a[1]
        n = math.hypot(dx, dz)
        ox, oz = -dz / n * wide / 2, dx / n * wide / 2
        poly([P(a[0] + ox, a[1] + oz), P(b[0] + ox, b[1] + oz), P(b[0] - ox, b[1] - oz), P(a[0] - ox, a[1] - oz)], fill, stroke, sw, op)

    def along(a, b, s):
        n = math.hypot(b[0] - a[0], b[1] - a[1])
        return (a[0] + (b[0] - a[0]) * s / n, a[1] + (b[1] - a[1]) * s / n)

    text(60, 36, "2-2 왕실 초상화 회랑 — 설계 v0.1 (R1066): 위에서 본 배치 · 옆에서 본 높이 · 시간 예산", 22, INK, True)
    text(60, 58, "설계를 그린 것이지 게임 화면이 아니다 · 손계산 · 사람이 달려 본 적 없음 · 숫자는 portrait_gallery_layout.py 한 곳에 · 북쪽이 오른쪽", 12, "#6a5f52")
    text(PX, PY - 14, "위에서 본 배치 (위가 서쪽, 아래가 동쪽)", 14, INK, True)

    # ---- plan: walls, floor, the north rooms
    box(WEST_WALL[0], EAST_WALL[1], 0.0, ROOM[3], "#e6dcc8", "#8a7a62", 1.2)
    box(-10.0, 10.0, 8.0, 160.0, "#d8ccb4", "none", 0, 0.6)                         # the gallery void (floor far below)
    box(FOYER[0], FOYER[1], FOYER[2], FOYER[3], STONE, INK, 1.0)
    box(FLOOR_AREA[0], FLOOR_AREA[1], FLOOR_AREA[2], FLOOR_AREA[3], FLOORC, INK, 1.0)
    for z0, z1, g0, g1 in ROWS:
        box(-10.0, g0, z0, z1, CRATE, INK, 0.8)
        box(g1, 10.0, z0, z1, CRATE, INK, 0.8)
    for n, (z0, z1) in enumerate(LANES):
        for fx in frames_in_lane(n, 3.0):
            box(fx - 0.15, fx + 0.15, z0 + 0.3, z1 - 0.3, GOLD, INK, 0.8)
            for zz in (z0 + 0.3, z1 - 0.3):
                circle(*P(fx, zz), 3.2, "#ffffff", INK, 0.8)
        a, b = P(-9.2, (z0 + z1) / 2), P(9.2, (z0 + z1) / 2)
        line(a[0], a[1] + 0, b[0], b[1], ORANGE, 1.2, "4 3", True)
    box(STANDING[0], STANDING[1], STANDING[2], STANDING[3], GOLD, INK, 1.0, 0.85)
    tx, ty = P(0.0, 47.5)
    text(tx, ty + 4, "세워 둔 큰 그림 7 m", 9, INK, True, "middle", -90)
    # the walls and their passages
    box(EAST_WALL[0], EAST_WALL[1], 8.0, ROOM[3], WALL, INK, 1.2)
    box(WEST_WALL[0], WEST_WALL[1], 8.0, ROOM[3], WALL, INK, 1.2)
    box(STORE[0], STORE[1], STORE[2], STORE[3], WALL, INK, 1.2)
    box(PASSAGE_E[0], PASSAGE_E[1], 45.6, 72.0, PASS, INK, 0.8)                      # ② stair and the ladder
    box(PASSAGE_E[0], PASSAGE_E[1], 72.0, 76.0, "#e2cf9e", INK, 0.8)                 # the bridge's east doorstep
    for z in range(int(STAIR_Z[0]), int(STAIR_Z[1]), 1):
        a, b = P(PASSAGE_E[0], z), P(PASSAGE_E[1], z)
        line(a[0], a[1], b[0], b[1], "#cdbb98", 0.6)
    for i, ez in enumerate(EYES):
        poly([P(10.0, ez - 0.3), P(PASSAGE_E[1], ez - EYE_ZONE / 2), P(PASSAGE_E[1], ez + EYE_ZONE / 2), P(10.0, ez + 0.3)], RED, "none", 0, 0.35)
        circle(*P(9.6, ez), 3.0, "#ffffff", RED, 1.2)
    a = P(PASSAGE_E[0], LADDER_Z)
    line(a[0], a[1], P(PASSAGE_E[1], LADDER_Z)[0], P(PASSAGE_E[1], LADDER_Z)[1], INK, 3.0)
    box(PASSAGE_W[0], PASSAGE_W[1], 78.0, 84.0, "#e2cf9e", INK, 0.8)                 # the bridge's west doorstep
    box(PASSAGE_W[0], PASSAGE_W[1], 84.0, STEP_Z, PASS, INK, 0.8)                    # the store's passage (ramp)
    box(RACK_BAY[0], RACK_BAY[1], 84.0, STEP_Z, "#ddd0b6", INK, 0.6, 1.0, "3 2")
    box(PASSAGE_W[0], PASSAGE_W[1], STEP_Z, 103.0, "#e2cf9e", INK, 0.8)              # the 14 m landing
    for gz in GATES:
        box(PASSAGE_W[0], PASSAGE_W[1], gz - 0.12, gz + 0.12, BLUE, INK, 0.6)
        box(RACK_BAY[0] + 0.3, RACK_BAY[1] - 0.3, gz - 0.12, gz + 0.12, BLUE, "none", 0, 0.35)
    box(PASSAGE_W[0], PASSAGE_W[1], CLIMB_PANEL_Z - 0.15, CLIMB_PANEL_Z + 0.15, BLUE, INK, 1.0)
    for n in range(4):
        zz = 85.0 + n * 2.6
        box(RACK_BAY[0] + 0.4, RACK_BAY[1] - 0.4, zz, zz + 0.2, "#b9c6d8", "none", 0)
    tx, ty = P(-17.5, 89.5)
    text(tx, ty + 4, "철망판 걸이", 9, "#4a5a7a", True, "middle")
    box(PASSAGE_E[0], PASSAGE_E[1], 108.0, 130.0, PASS, INK, 0.8)                    # the east upper passage
    a = P(PASSAGE_E[0], UPPER_LADDER_Z)
    line(a[0], a[1], P(PASSAGE_E[1], UPPER_LADDER_Z)[0], P(PASSAGE_E[1], UPPER_LADDER_Z)[1], INK, 3.0)
    # the revolving door
    cx, cy = P(DOOR_C[0], DOOR_C[1])
    circle(cx, cy, DOOR_R * S, "#f3e9d2", INK, 1.2)
    for ang in (45, 135):
        r = DOOR_R * S
        line(cx - r * math.cos(math.radians(ang)), cy - r * math.sin(math.radians(ang)),
             cx + r * math.cos(math.radians(ang)), cy + r * math.sin(math.radians(ang)), PURPLE, 2.2)
    # the bridges
    strip(BRIDGE_E, BRIDGE_W, SEE_WIDE, WOOD, INK, 1.0)
    mid = ((BRIDGE_E[0] + BRIDGE_W[0]) / 2, (BRIDGE_E[1] + BRIDGE_W[1]) / 2)
    strip(along(mid, BRIDGE_E, SEE_HALF), along(mid, BRIDGE_W, SEE_HALF), SEE_WIDE, "#e8b87a", INK, 1.4)
    box(-1.5, 1.5, 75.5, 78.5, "#a88a62", INK, 0.8, 0.8)                             # the scaffold tower
    circle(*P(*along(mid, BRIDGE_W, 2.0)), 4.5, "#7a3b5a", INK, 0.8)                 # the restorer
    strip(BEAM_W, BEAM_E, BOARD_WIDE, "#d8c8a8", INK, 1.0)
    for s in range(1, SLOTS):
        a, b = along(BEAM_W, BEAM_E, s * BOARD_L), None
        n = math.hypot(BEAM_E[0] - BEAM_W[0], BEAM_E[1] - BEAM_W[1])
        ox, oz = -(BEAM_E[1] - BEAM_W[1]) / n, (BEAM_E[0] - BEAM_W[0]) / n
        p1, p2 = P(a[0] + ox, a[1] + oz), P(a[0] - ox, a[1] - oz)
        line(p1[0], p1[1], p2[0], p2[1], "#a89878", 0.6)
    for crew in range(CREWS):
        slot, _ph = board_gap(crew, 4.0)
        strip(along(BEAM_W, BEAM_E, slot * BOARD_L + 0.05), along(BEAM_W, BEAM_E, (slot + 1) * BOARD_L - 0.05), BOARD_WIDE, "#3a2a1c", "none", 0)
    strip(SKY_E, SKY_W, SKY_WIDE, "#c9d3da", INK, 1.0)
    for s0, s1 in flat_bands(2.5):
        strip(along(SKY_E, SKY_W, s0), along(SKY_E, SKY_W, s1), SKY_WIDE, TEAL, INK, 0.8, 0.8)
    for s in range(1, int(SKY_L)):
        a = along(SKY_E, SKY_W, s)
        n = math.hypot(SKY_W[0] - SKY_E[0], SKY_W[1] - SKY_E[1])
        ox, oz = -(SKY_W[1] - SKY_E[1]) / n * 2, (SKY_W[0] - SKY_E[0]) / n * 2
        p1, p2 = P(a[0] + ox, a[1] + oz), P(a[0] - ox, a[1] - oz)
        line(p1[0], p1[1], p2[0], p2[1], "#8aa0ac", 0.5)
    # the west upper gallery, the apron, the rooms, the equestrian portrait
    box(GALLERY_W[0], GALLERY_W[1], GALLERY_W[2], GALLERY_W[3], "#e2cf9e", INK, 0.8)
    box(APRON[0], APRON[1], APRON[2], APRON[3], STONE, INK, 1.0)
    box(-10.0, ROOMS_X[0], 143.0, 160.0, WALL, INK, 1.0)
    box(ROOMS_X[1], 10.0, 143.0, 160.0, WALL, INK, 1.0)
    for k, z in enumerate(PARTITIONS):
        box(ROOMS_X[0], ROOMS_X[1], z, z + PART_T, "#a8916a", INK, 0.8)
        if k < len(PARTITIONS) - 1:
            box(ROOMS_X[0], ROOMS_X[1], z + PART_T, z + PART_T + ROOM_D, "#cfe3c4", INK, 0.6)
        for dx in DOOR_X[k]:
            box(dx - DOOR_W / 2, dx + DOOR_W / 2, z - 0.05, z + PART_T + 0.05, GOLD, INK, 0.8)
    box(ROOMS_X[0], ROOMS_X[1], 158.0, 160.0, STONE, INK, 0.8)
    box(-9.0, 9.0, 160.0, 162.0, GOLD, INK, 1.2)
    tx, ty = P(0.0, 161.0)
    text(tx, ty + 4, "기마 초상화", 9, INK, True, "middle", -90)
    # checkpoints
    for n, (name, x, y, z) in enumerate(CHECKPOINTS):
        px, py = P(x, z)
        poly([(px, py - 7), (px + 6, py), (px, py + 7), (px - 6, py)], GREEN, "#ffffff", 1.0)
        text(px, py + 3.5, "%d" % n, 8, "#ffffff", True, "middle")
    # the way
    pts = " L".join("%.1f,%.1f" % P(p[0], p[2]) for p in WAY)
    out.append('<path d="M%s" fill="none" stroke="%s" stroke-width="2.6" stroke-linejoin="round" opacity="0.9"/>' % (pts, RED))
    for code, name, col in BEATS:
        p = WAY[BEAT_AT[code]]
        bx, by = P(p[0], p[2])
        circle(bx, by, 11 if len(code) == 1 else 15, "#ffffff", col, 2.2)
        text(bx, by + 4, code, 11 if len(code) == 1 else 9, col, True, "middle")
    ex, ey = P(0.0, 0.0)
    text(ex - 8, ey + 4, "입구", 11, INK, True, "end")
    ex, ey = P(EXIT[0], ROOM[3])
    text(ex + 8, ey + 4, "출구 18.5 m", 11, INK, True, "start")
    tx, ty = P(-8.0, 151.5)
    text(tx, ty, "그림방 다섯 칸 (길은 씨앗 1의 정답)", 9, INK, True, "middle")
    for (x, z, lab) in ((12.5, 58.0, "동쪽 벽 속 하인 계단 0 → 6 m"), (-12.5, 90.0, ""), (12.5, 119.0, "동쪽 위층 14 → 18.5 m")):
        if lab:
            tx, ty = P(x + 3.6, z)
            text(tx, ty + 4, lab, 9, INK, True, "middle")
    tx, ty = P(-15.5, 60.0)
    text(tx, ty, "서쪽 벽 (속에 하인 통로 · 그림 창고)", 10, INK, True, "middle")
    tx, ty = P(16.2, 92.0)
    text(tx, ty + 6, "동쪽 벽", 10, INK, True, "middle")
    for (a, b, lab) in ((BRIDGE_E, BRIDGE_W, "비계 다리 9.5 m"), (BEAM_W, BEAM_E, "액자 들보 14 m"), (SKY_E, SKY_W, "천창 통로 18.5 m")):
        m = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
        tx, ty = P(m[0] + 5.2, m[1] + 6.2)
        text(tx, ty, lab, 9, INK, True, "middle")
    sx, sy = PX, PY + (XMAX - XMIN) * S + 30
    line(sx, sy, sx + 10 * S, sy, INK, 2.0)
    text(sx + 5 * S, sy - 4, "10 m", 9, INK, False, "middle")
    line(sx + 10 * S + 40, sy, sx + 10 * S + 90, sy, INK, 1.6, None, True)
    text(sx + 10 * S + 34, sy + 4, "북", 10, INK, True, "end")
    tx, ty = P(0.0, 92.0)
    text(tx, ty, "회랑 바닥 (0 m) — 길이 지나지 않는다", 10, "#6a5f52", True, "middle", -90)

    # ---- side view: z along, height up (all walls cut away)
    SX, SY, SH = PX, PY + (XMAX - XMIN) * S + 70.0, 26.0 * 8.2
    V = lambda z, y: (SX + z * S, SY + SH - y * 8.2)
    text(SX, SY - 14, "옆에서 본 높이 (남 → 북, 두 벽을 걷어 낸 그림 — 진한 테는 동쪽 벽 속, 점선 테는 서쪽 벽 속)", 14, INK, True)
    out.append('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" fill="#ffffff" stroke="#9a8f80" stroke-width="1"/>' % (SX, SY, ROOM[3] * S, SH))
    for yv in (0.0, STAIR_TOP, BRIDGE_Y, BEAM_Y, SKY_Y, CEILING):
        a, b = V(0.0, yv), V(ROOM[3], yv)
        line(a[0], a[1], b[0], b[1], "#ece6da", 0.8)
        text(a[0] - 4, a[1] + 4, "%g" % yv, 9, "#6a5f52", False, "end")

    def vbox(z0, z1, y0, y1, fill, stroke=INK, sw=1.0, op=1.0, dash=None):
        a, b = V(z0, y1), V(z1, y0)
        d = ' stroke-dasharray="%s"' % dash if dash else ""
        out.append('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" fill="%s" stroke="%s" stroke-width="%.1f" opacity="%.2f"%s/>' % (
            a[0], a[1], b[0] - a[0], b[1] - a[1], fill, stroke, sw, op, d))

    vbox(0.0, 8.0, 0.0, 7.0, STONE)
    vbox(8.0, 46.0, -0.4, 0.0, FLOORC)
    for z0, z1, _g0, _g1 in ROWS:
        vbox(z0, z1, 0.0, CRATE_H, CRATE, INK, 0.6, 0.8)
    for n, (z0, z1) in enumerate(LANES):
        vbox(z0 + 0.3, z1 - 0.3, FRAME_LOW, FRAME_LOW + FRAME_H, "none", GOLD, 2.0)
    vbox(STANDING[2], STANDING[3], 0.0, 7.0, GOLD, INK, 0.8)
    vbox(45.2, 72.0, 0.0, 6.6, "none", INK, 1.6)
    poly([V(STAIR_Z[0], 0.0), V(STAIR_Z[1], STAIR_TOP), V(LADDER_Z, STAIR_TOP), V(LADDER_Z, 0.0)], PASS, INK, 0.8)
    for ez in EYES:
        ey = stair_y(ez) if ez < STAIR_Z[1] else STAIR_TOP + 1.8
        vbox(ez - EYE_ZONE / 2, ez + EYE_ZONE / 2, ey + 0.2, ey + 1.9, RED, "none", 0, 0.3)
    vbox(LADDER_Z - 0.1, LADDER_Z + 0.1, STAIR_TOP, BRIDGE_Y, INK)
    vbox(69.6, 76.0, BRIDGE_Y - 0.4, BRIDGE_Y, "#e2cf9e", INK, 1.6)
    vbox(74.0, 80.0, BRIDGE_Y - 0.3, BRIDGE_Y, WOOD)
    ang = math.radians(8.0)
    zc = 77.0
    hz = SEE_HALF * 6.0 / BRIDGE_L                                                   # the plank's half length along z
    a, b = V(zc - hz, BRIDGE_Y - SEE_HALF * math.sin(-ang)), V(zc + hz, BRIDGE_Y - SEE_HALF * math.sin(ang))
    line(a[0], a[1], b[0], b[1], "#a8703a", 4.0)
    vbox(76.4, 77.6, 0.0, BRIDGE_Y - 0.2, "#a88a62", INK, 0.6, 0.7)
    vbox(78.0, 84.0, BRIDGE_Y - 0.4, BRIDGE_Y, "#e2cf9e", INK, 1.0, 1.0, "4 2")
    poly([V(84.0, BRIDGE_Y), V(STORE_RAMP[1], STORE_Y), V(STEP_Z, STORE_Y), V(STEP_Z, BRIDGE_Y - 0.4), V(84.0, BRIDGE_Y - 0.4)], PASS, INK, 0.8)
    vbox(STEP_Z, 103.0, BRIDGE_Y - 0.4, BEAM_Y, "#e2cf9e", INK, 1.0, 1.0, "4 2")
    for gz in GATES:
        y0 = BRIDGE_Y + (STORE_Y - BRIDGE_Y) * (gz - STORE_RAMP[0]) / (STORE_RAMP[1] - STORE_RAMP[0])
        vbox(gz - 0.12, gz + 0.12, y0 + 0.1, y0 + PANEL_H, BLUE, INK, 0.6)
    vbox(CLIMB_PANEL_Z - 0.15, CLIMB_PANEL_Z + 0.15, STORE_Y + 0.1, BEAM_Y + 0.1, BLUE, INK, 0.8)
    vbox(81.0, 103.0, BRIDGE_Y - 0.4, BEAM_Y + 4.0, "none", INK, 1.2, 1.0, "5 3")
    vbox(BEAM_W[1], BEAM_E[1], BEAM_Y - 0.6, BEAM_Y, IRON, INK, 0.8)
    for hz2 in (105.0, 108.0):
        vbox(hz2 - 0.8, hz2 + 0.8, BEAM_Y - 8.5, BEAM_Y - 3.0, GOLD, INK, 0.6, 0.8)
    vbox(108.0, 130.0, BEAM_Y - 0.4, SKY_Y + 4.0, "none", INK, 1.6)
    poly([V(108.0, BEAM_Y), V(UPPER_LADDER_Z, BEAM_Y), V(UPPER_LADDER_Z, BEAM_Y + UPPER_LADDER_H), V(124.0, SKY_Y), V(130.0, SKY_Y),
          V(130.0, BEAM_Y - 0.4), V(108.0, BEAM_Y - 0.4)], PASS, INK, 0.8)
    vbox(UPPER_LADDER_Z - 0.1, UPPER_LADDER_Z + 0.1, BEAM_Y, BEAM_Y + UPPER_LADDER_H, INK)
    vbox(SKY_E[1], SKY_W[1], SKY_Y - 0.3, SKY_Y, TEAL, INK, 0.8)
    vbox(12.0, 146.0, SKYLIGHT[0], SKYLIGHT[0] + 0.6, "#cfe0ea", "#8aa0ac", 0.8)
    vbox(130.0, 138.0, SKY_Y - 0.4, SKY_Y, "#e2cf9e", INK, 1.0, 1.0, "4 2")
    vbox(APRON[2], APRON[3], SKY_Y - 0.4, SKY_Y, STONE)
    for k, z in enumerate(PARTITIONS):
        vbox(z, z + PART_T, SKY_Y, SKY_Y + 6.0, "#a8916a", INK, 0.6)
        vbox(z + 0.1, z + PART_T - 0.1, SKY_Y, SKY_Y + 3.2, GOLD, INK, 0.5)
        poly([V(z + 0.2, SKY_Y - 0.2), V(z + 1.5, SKY_Y - CHUTE_DROP + 0.4), V(z + 1.0, SKY_Y - CHUTE_DROP + 0.4)], "#b98a5a", "none", 0, 0.7)
    vbox(PARTITIONS[0], 158.0, SKY_Y - CHUTE_DROP - 0.3, SKY_Y - CHUTE_DROP, "#ddd0b6", INK, 0.6)
    vbox(143.0, 158.0, SKY_Y - 0.4, SKY_Y, STONE, INK, 0.8)
    vbox(158.0, 160.0, SKY_Y - 0.4, SKY_Y, STONE, INK, 0.8)
    vbox(160.0, 162.0, 4.0, 22.0, GOLD, INK, 1.0)
    # the way, side view
    d = "M" + " L".join("%.1f,%.1f" % V(p[2], p[1]) for p in WAY)
    out.append('<path d="%s" fill="none" stroke="%s" stroke-width="2.4" stroke-linejoin="round"/>' % (d, RED))
    for code, name, col in BEATS:
        p = WAY[BEAT_AT[code]]
        bx, by = V(p[2], p[1])
        circle(bx, by - 15, 10 if len(code) == 1 else 13, "#ffffff", col, 1.8)
        text(bx, by - 11, code, 10 if len(code) == 1 else 7, col, True, "middle")
    for n, (name, x, y, z) in enumerate(CHECKPOINTS):
        px, py = V(z, y)
        poly([(px, py + 4), (px + 5, py + 10), (px, py + 16), (px - 5, py + 10)], GREEN)
    for (z, y, lab) in ((20.0, 3.4, "궤짝 사이 액자 길"), (58.0, 7.4, "하인 계단 (동)"), (81.6, 6.2, "비계 다리"), (92.0, 15.4, "그림 창고 (서)"),
                        (107.0, 12.3, "액자 들보"), (119.0, 20.0, "위층 (동)"), (133.0, 16.9, "천창 통로"), (151.0, 25.4, "그림방 다섯 칸")):
        tx, ty = V(z, y)
        text(tx, ty, lab, 9, INK, True, "middle")
    tx, ty = V(152.0, SKY_Y - CHUTE_DROP - 1.6)
    text(tx, ty, "미끄럼판 → 아래 통로 → 뚜껑문", 9, "#6a5f52", False, "middle")
    for m in range(0, int(ROOM[3]) + 1, 20):
        tx, ty = V(m, 0.0)
        text(tx, ty + 16, "z %d" % m, 9, "#6a5f52", False, "middle")

    # ---- the legend, the notes, the time budget
    LY = SY + SH + 56
    text(SX, LY - 14, "비트", 14, INK, True)
    for n, (code, name, col) in enumerate(BEATS):
        cx2, cy2 = SX + (n % 2) * 300, LY + 8 + (n // 2) * 22
        circle(cx2 + 10, cy2, 9, "#ffffff", col, 2.0)
        text(cx2 + 10, cy2 + 4, code if len(code) == 1 else "→", 10, col, True, "middle")
        text(cx2 + 26, cy2 + 4, "%s %s" % (code, name), 12)
    yy = LY + 8 + 4 * 22 + 14
    for n, (col, lab) in enumerate(((RED, "길 (한 줄)"), (GREEN, "체크포인트 0 ~ 7"), (WALL, "두꺼운 벽 (속에 하인 통로)"), (CRATE, "그림 궤짝 2.6 m"),
                                    (GOLD, "액자 · 초상화"), (BLUE, "철망판"), (TEAL, "누운 덧살의 띠"), ("#cfe3c4", "고르는 칸 (그림방)"))):
        cx2, cy2 = SX + (n % 2) * 300, yy + (n // 2) * 20
        out.append('<rect x="%.1f" y="%.1f" width="18" height="12" fill="%s" stroke="%s" stroke-width="0.8"/>' % (cx2, cy2 - 10, col, INK))
        text(cx2 + 26, cy2, lab, 11)
    total, level = way_length()
    t = budget_total()
    notes = ["길 %.0f m · 보통 한 명 %.0f초 · 열두 명 %.0f초" % (total, t, t * CROWD),
             "선두 혼자 ⑦에서 평균 %.1f초를 더 잃는다(%.0f %%)" % (ROOM_ALONE, 100 * ROOM_ALONE / t),
             "10초 앞선 선두 → 평균 %.1f초, 따라잡히는 판 %.0f %%" % (ROOM_GAP, 100 * ROOM_CAUGHT),
             "한 번에 오르는 높이 3.5 m(폰 스테미나 %.0f %% · 룩 %.0f %%)" % (100 * cost(3.5), 100 * cost(3.5) / ROOK),
             "길이 겹치는 층 없음 · 다리 셋 밑은 회랑 바닥(9.5 m 넘게)"]
    for n, s in enumerate(notes):
        text(SX, yy + 4 * 20 + 18 + n * 19, s, 12, INK, n == 0)

    BX, BY = SX + 640, LY
    text(BX, BY - 14, "시간 예산 — 보통 한 명 (초): 이동 · 장치 대기 · 실패 손실 · 경계 읽기", 14, INK, True)
    scale = 9.0
    for n, row in enumerate(BUDGET):
        yb = BY + n * 21
        text(BX + 250, yb + 12, row[0], 10, INK, False, "end")
        x0 = BX + 258
        for v, col in ((row[2], "#e9dcc2"), (row[3], ORANGE), (row[4], RED), (row[5], SLATE)):
            if v > 0.05:
                out.append('<rect x="%.1f" y="%.1f" width="%.1f" height="15" fill="%s" stroke="%s" stroke-width="0.5"/>' % (x0, yb, v * scale, col, INK))
                x0 += v * scale
        text(x0 + 6, yb + 12, "%.0f" % row_total(row), 10, INK, True)
    yb = BY + len(BUDGET) * 21 + 18
    text(BX, yb, "합 %.0f초(%s) · 열두 명 ×%.2f → %.0f초 · 목표 150 ~ 180초 · 대계단 %.0f · 대연회장 %.0f" % (
        t, clock(t), CROWD, t * CROWD, STAIR_HALL, BANQUET), 12, INK, True)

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

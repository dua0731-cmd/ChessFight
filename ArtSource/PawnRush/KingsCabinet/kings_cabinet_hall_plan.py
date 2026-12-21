"""King's cabinet as the round registry hall and the document tower (option A of the 12-20 redesign; grey box R1126, 12-21).

Draws the plan and an unrolled section of the grey box as built, and runs hand checks of the throws, steps, tubes and timings
(after the user's run of 12-21: wider shelf aisles, lower rollers, flaps hidden when folded, carriers over the landing, open
paternoster cabins, tubes ridden inside the glass).
The numbers are hand-copied from Assets/Scripts/PawnRush/KingsCabinetHall.cs - that file counts; copy again when it
changes. Not Unity: the throws use LaunchPad.ArcVelocity's formula with gravity 9.81; the tubes copy TubeIn / TubeToKing /
TubeToReject and Rounded.

    python3 kings_cabinet_hall_plan.py [out_dir]

Writes R1126_KingsCabinet_Hall_A.svg (+ .png) to out_dir (default: Docs/PawnRush/Mockups) and prints the checks.
"""
import math
import os
import sys

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt  # noqa: E402
from matplotlib.patches import Circle, Polygon, Rectangle, Wedge  # noqa: E402

# ------------------------------------------------------------------ KingsCabinetHall.cs (hand-copied)
CX, CZ, R, TOP = 0.0, 30.0, 26.0, 30.0
KING_Y, KING_X, KING_Z0 = 22.0, 7.0, 48.6
EXIT = (0.0, 22.0, 56.6)
BANK_X0, BANK_X1, BANK_D, SHELF_H, SHELF_GAP, SHELVES = -9.0, 9.0, 5.0, 2.4, 4.0, 7
BANK_Z0 = (7.0, 15.5)
SHELF_CYCLE, SHELF_HOLD, SHELF_CUE, SHELF_MOVE = 6.0, 3.6, 1.0, 1.4
FENCE_Z = 23.0
BELT_Z0, BELT_Z1, BELT_TOP, BELT_HALF, BELT_SPEED = 23.0, 37.0, 2.2, 1.6, 1.3
ROLLER_ALONG, ROLLER_D, ROLLER_GAP, ROLLER_REACH = (3.6, 9.0), 0.9, 0.7, 0.35
PRESS_ALONG, PRESS_CYCLE, PRESS_DOWN = 12.4, 3.0, 0.15 + 0.3 + 0.8
LAND_HALF, SOUTH_LAND_Z1 = 5.2, 38.6
RODS, ROD_Z0, ROD_EVERY, BEAD_W, BEAD_D, BEAD_X0, BEAD_PITCH = 8, 39.45, 1.5, 1.6, 0.9, -4.4, 3.0
BEAD_STOPS, BEAD_STEP, BEAD_HOLD, ROD_LAG = (0, .9, 1.8, 2.7, 1.8, .9), 1.4, 1.0, 2
NORTH_LAND_Z0, NORTH_LAND_HALF = 50.8, 5.6
BOARD_Z, BOARD_X0, BOARD_X1, BOARD_TOP, CREST_X1 = 52.4, -5.6, 8.2, 6.6, 2.9
FLAPS, FLAP_W, FLAP_OUT, FLAP_RISE, FLAP_X0, FLAP_PITCH = 8, 1.1, 1.0, 0.55, -4.8, 1.2
FLAP_EVERY, FLAP_STAY, FLAP_SLIDE, FLAP_CYCLE, FLAP_T, FLAP_IN = 0.7, 2.6, 0.25, 9.0, 0.15, 0.55
STAGE_CW, STAGE_IN, STAGE_MID, GALLERY_Y = (14.0, 32.0, 50.0, 68.0), 22.6, 24.3, 11.0
LADDER_FROM, LADDER_TO, LADDER_DWELL, LADDER_TRAVEL = 3.0, 15.0, 1.2, 2.4
GALLERY_IN, GALLERY_CW0, GALLERY_CW1 = 21.0, 68.0, 100.0
WIRE_Z, CARRIER_FROM, CARRIER_TO, HANDLE_OVER = (29.0, 31.0), 21.2, 8.0, 1.4
CARRIER_CYCLE, CARRIER_LAND_X, CARRIER_CLEAR = 8.0, 5.8, 0.6
WAIST_Y, TOP_Y, TOWER_IN, WAIST_OUT, TOP_OUT, COLUMN_R, COLUMN_D = 11.0, 17.6, 4.4, 7.4, 7.8, 7.0, 0.7
TOP_POLAR = (-20.0, 132.0)
BALCONY = (-11.6, -7.2, 27.6, 32.4)
LANDING = (7.0, 10.6, 27.9, 32.1)
PATER_X0, PATER_X1, PATER_UP_Z, PATER_DOWN_Z, PATER_LOW, PATER_STEP, PATER_LEVELS = 1.4, 3.8, 28.95, 31.05, 7.7, 3.3, 5
CABIN_Z, CABIN_H = 1.9, 0.9
PATER_DWELL, PATER_MOVE = 1.6, 1.4
MOUTH_CW, MOUTH_R, MOUTH_W, MOUTH_D = (345.0, 2.0, 19.0), 7.2, 1.84, 1.4
TUBE_D, TUBE_LIFT, HIPS_UP, TUBE_OUT, TUBE_SPEED, TUBE_TURN, SORT_PAUSE = 1.5, 0.25, 0.26, 8.9, 7.0, 1.2, 0.6
SORTER_MIN, SORTER_MAX, SORTER_HIPS = (-3.8, 20.6, 42.6), (4.4, 23.6, 45.6), (0.3, 21.1, 44.1)
KING_OUTLET, KING_LAND = (-2.3, KING_Y + .6, 50.2), (-2.3, KING_Y, 51.4)
REJECT_OUTLET = (-9.4, WAIST_Y + 1.0, 31.2)
KING_RAIL_X0, RAIL = -0.5, 1.0
G = 9.81


def at(r, cw):
    a = math.radians(cw)
    return CX + r * math.sin(a), CZ + r * math.cos(a)


def stage_y(k):
    return BOARD_TOP + (GALLERY_Y - BOARD_TOP) / 3 * k


def arc(frm, to, clear):
    """LaunchPad.ArcVelocity / ArcSeconds."""
    rise = to[1] - frm[1]
    apex = max(rise, 0) + max(0.05, clear)
    up = math.sqrt(2 * G * apex)
    t = math.sqrt(2 * apex / G) + math.sqrt(2 * (apex - rise) / G)
    return ((to[0] - frm[0]) / t, up, (to[2] - frm[2]) / t), t


def arc_points(frm, to, clear, n=60):
    v, t = arc(frm, to, clear)
    return [(frm[0] + v[0] * s, frm[1] + v[1] * s - .5 * G * s * s, frm[2] + v[2] * s) for s in (t * i / n for i in range(n + 1))]


def rounded(corners, radius, step=.3):
    """KingsCabinetHall.Rounded: each inner corner rounded by a quadratic curve `radius` either side of it."""
    pts = [corners[0]]

    def line_to(to):
        frm = pts[-1]
        d = math.dist(frm, to)
        if d < 1e-3:
            return
        n = max(1, math.ceil(d / step))
        pts.extend(tuple(f + (t - f) * k / n for f, t in zip(frm, to)) for k in range(1, n + 1))

    for i in range(1, len(corners)):
        p = corners[i]
        if i == len(corners) - 1:
            line_to(p)
            break
        before, after = corners[i - 1], corners[i + 1]
        r = min(radius, math.dist(p, before) * .5, math.dist(after, p) * .5)
        a = tuple(q + (b - q) / math.dist(before, p) * r for q, b in zip(p, before))
        c = tuple(q + (b - q) / math.dist(after, p) * r for q, b in zip(p, after))
        line_to(a)
        n = max(2, math.ceil(2 * r / step))
        for k in range(1, n + 1):
            u = k / n
            pts.append(tuple((1 - u) ** 2 * aa + 2 * u * (1 - u) * pp + u * u * cc for aa, pp, cc in zip(a, p, c)))
    return pts


def at3(r, cw, y):
    x, z = at(r, cw)
    return (x, y, z)


def tube_in(m):
    a, b = at3(MOUTH_R, MOUTH_CW[m], TOP_Y + HIPS_UP), at3(TUBE_OUT, MOUTH_CW[m], TOP_Y + HIPS_UP + .2)
    return rounded([a, b, (b[0], SORTER_HIPS[1], SORTER_MIN[2] - .4), (b[0], SORTER_HIPS[1], SORTER_HIPS[2] - .7), SORTER_HIPS], TUBE_TURN)


def tube_to_king():
    ko = KING_OUTLET
    return rounded([SORTER_HIPS, (ko[0], SORTER_HIPS[1], SORTER_HIPS[2] + .8), (ko[0], SORTER_HIPS[1], SORTER_MAX[2]), (ko[0], ko[1], 47.2), ko], TUBE_TURN)


def tube_to_reject():
    ro = REJECT_OUTLET
    return rounded([SORTER_HIPS, (ro[0], SORTER_HIPS[1], SORTER_HIPS[2]), (ro[0], ro[1] + 1.6, 33.8), ro], TUBE_TURN)


def way_length(pts):
    return sum(math.dist(pts[i], pts[i + 1]) for i in range(len(pts) - 1))


# ------------------------------------------------------------------ the way (the progress path's points)
def route():
    pts = [(0, 0, 0), (0, 0, 6.5), (0, 0, 14), (0, 0, 21.5), (0, 0, FENCE_Z), (0, BELT_TOP, BELT_Z1),
           (0, BELT_TOP, SOUTH_LAND_Z1 - .4), (0, BELT_TOP, NORTH_LAND_Z0 + .6),
           (FLAP_X0, BELT_TOP + FLAP_RISE, BOARD_Z - .8), (FLAP_X0 + FLAP_PITCH * 7, BOARD_TOP, BOARD_Z - .8), (5, BOARD_TOP, 53.4)]
    mid, high = (STAGE_IN + STAGE_MID) / 2, (STAGE_MID + R) / 2
    for k in range(3):
        for r, cw, y in ((mid, STAGE_CW[k] + 2, stage_y(k)), (mid, STAGE_CW[k] + 9, stage_y(k)),
                         (high, STAGE_CW[k] + 10, stage_y(k + 1)), (high, STAGE_CW[k + 1] - 1, stage_y(k + 1))):
            x, z = at(r, cw)
            pts.append((x, y, z))
    x, z = at(23.5, 80)
    pts += [(x, GALLERY_Y, z), (CARRIER_FROM, GALLERY_Y, WIRE_Z[0]), (CARRIER_TO, GALLERY_Y, WIRE_Z[0]), (CARRIER_LAND_X, WAIST_Y, WIRE_Z[0]),
            (4.6, WAIST_Y, PATER_UP_Z), (3.2, WAIST_Y, PATER_UP_Z), (3.2, TOP_Y, PATER_UP_Z), (4.6, TOP_Y, PATER_UP_Z)]
    for cw in (50, 20):
        x, z = at(6, cw)
        pts.append((x, TOP_Y, z))
    x, z = at(MOUTH_R, MOUTH_CW[1])
    down = lambda p: (p[0], p[1] - HIPS_UP, p[2])  # noqa: E731
    pts += [(x, TOP_Y, z), down(SORTER_HIPS), down(KING_OUTLET), KING_LAND, (0, KING_Y, 53.5), EXIT]
    return pts


def checks():
    out = []
    pts = route()
    length = sum(math.dist(pts[i], pts[i + 1]) for i in range(len(pts) - 1))
    out.append(f"route (progress path, straight legs, flights included): {length:.0f} m")
    # ① shelves: crossing a bank's aisle
    out.append(f"shelves: {SHELVES} a bank, {(BANK_X1 - BANK_X0 - SHELF_GAP) / SHELVES:.2f} m wide, {SHELF_H} m high (pawn 1.01 m); the open aisle {SHELF_GAP:.0f} m wide "
               f"and {BANK_D:.0f} m long - running {BANK_D / 2.5:.1f} s, sprinting {BANK_D / 3.6:.1f} s; "
               f"open {SHELF_HOLD + SHELF_CUE:.1f} s of each {SHELF_CYCLE:.0f} s (the last {SHELF_CUE:.0f} s with the wheels turning); "
               f"cross aisle between the banks {BANK_Z0[1] - BANK_Z0[0] - BANK_D:.1f} m")
    # ② belt
    out.append(f"belt: {math.hypot(BELT_Z1 - BELT_Z0, BELT_TOP):.1f} m at {math.degrees(math.atan2(BELT_TOP, BELT_Z1 - BELT_Z0)):.1f} deg, "
               f"rollers {ROLLER_GAP} m over it (a dive 0.50 m passes with {ROLLER_GAP - .5:.2f} m to spare; a walking ragdoll squeezes to 0.57 m, "
               f"so whoever comes within {ROLLER_REACH} m of a roller's face not diving is thrown back); between the rollers "
               f"{ROLLER_ALONG[1] - ROLLER_ALONG[0] - ROLLER_D:.1f} m face to face ({ROLLER_ALONG[1] - ROLLER_ALONG[0] - ROLLER_D - ROLLER_REACH - 1:.1f} m to run "
               f"from where the first dive ends); punch at {PRESS_ALONG} ({PRESS_ALONG - .6 - ROLLER_ALONG[1] - ROLLER_D / 2:.1f} m past the second), shut {PRESS_DOWN:.2f} s of {PRESS_CYCLE:.0f} s")
    # ③ abacus: gaps between rows and bead overlap
    out.append(f"abacus: rows {ROD_EVERY - BEAD_D:.1f} m apart (hop), {RODS} rows; beads {BEAD_W} m wide with {BEAD_PITCH - BEAD_W:.1f} m between, "
               f"step {BEAD_STEP} s (slide {BEAD_STEP - BEAD_HOLD:.1f} s)")
    # ④ flaps
    out.append(f"board: {FLAPS} flaps, each {FLAP_RISE} m up and {FLAP_PITCH} m east of the last (jump apex 0.87, step-up 0.6), "
               f"flap k out from {FLAP_EVERY}k s for {FLAP_STAY} s; overlap with the next {FLAP_STAY - FLAP_EVERY:.1f} s; "
               f"a folded flap hangs {FLAP_IN - .2:.2f} .. {FLAP_IN - .2 + FLAP_T:.2f} m behind the board's face (nothing to stand on)")
    # ⑤ ladders
    out.append(f"ladders: three steps of {stage_y(1) - stage_y(0):.2f} m (rook climbs 6.7 m in one go), ladder rolls {LADDER_TO - LADDER_FROM:.0f} deg "
               f"= {math.radians(LADDER_TO - LADDER_FROM) * STAGE_MID:.1f} m in {LADDER_TRAVEL} s, waits {LADDER_DWELL} s at each end")
    # ⑥ carriers: the handle stops over the landing; let go or be thrown to the waist, between the columns
    out.append(f"carrier: the handle stops at x {CARRIER_TO} over the landing (x {LANDING[0]} .. {LANDING[1]}): "
               f"{LANDING[1] - CARRIER_TO:.1f} m inside its edge, a hanging pawn's feet ~{HANDLE_OVER - .8:.1f} m over it")
    cols = [at(COLUMN_R, 22.5 + 45 * c) for c in range(8)]
    for z in WIRE_Z:
        frm = (CARRIER_TO, GALLERY_Y, z)
        p = arc_points(frm, (CARRIER_LAND_X, WAIST_Y, z), CARRIER_CLEAR)
        near = min(math.hypot(x - cx, zz - cz) for x, _, zz in p for cx, cz in cols) - COLUMN_D / 2
        out.append(f"carrier z {z}: throw {CARRIER_TO - CARRIER_LAND_X:.1f} m onto the waist, nearest column {near:.2f} m from the path")
    # ⑦ paternoster
    out.append(f"paternoster: cabins {PATER_X1 - PATER_X0:.1f} x {CABIN_Z} m, no roof, rails {CABIN_H} m, {PATER_STEP} m apart "
               f"({PATER_STEP - 1.01 - .15:.2f} m over a pawn's head); waist -> top {round((TOP_Y - WAIST_Y) / PATER_STEP)} steps x "
               f"{PATER_DWELL + PATER_MOVE:.0f} s = {(TOP_Y - WAIST_Y) / PATER_STEP * (PATER_DWELL + PATER_MOVE):.0f} s; floors level {PATER_DWELL} s a step; "
               f"a missed top: over and down to the top again {(2 * (PATER_LEVELS - 1 - round((TOP_Y - PATER_LOW) / PATER_STEP)) + 1) * (PATER_DWELL + PATER_MOVE):.0f} s later")
    # ⑧ tubes: ridden inside the glass (hips on the tube's middle line)
    for m, cw in enumerate(MOUTH_CW):
        way = tube_in(m)
        edge = next(q for q in way if math.hypot(q[0] - CX, q[2] - CZ) >= TOP_OUT)
        out.append(f"tube {m + 1} (cw {cw:.0f}): {way_length(way):.1f} m to the sorting box = {way_length(way) / TUBE_SPEED:.1f} s, "
                   f"feet {edge[1] - HIPS_UP - TOP_Y:.2f} m over the platform's edge, turns north at x {at(TUBE_OUT, cw)[0]:.1f}")
    king, reject = tube_to_king(), tube_to_reject()
    cross = next(q for q in king if q[2] >= KING_Z0)
    out.append(f"box -> King's room: {way_length(king):.1f} m = {way_length(king) / TUBE_SPEED:.1f} s (+{SORT_PAUSE} s in the box), crosses the room's "
               f"front edge at x {cross[0]:.1f} (railing east of x {KING_RAIL_X0}), feet {cross[1] - HIPS_UP - KING_Y:.2f} m over the floor, "
               f"the glass's bottom {cross[1] + TUBE_LIFT - TUBE_D / 2 - KING_Y:.2f} m over it")
    cross = next(q for q in reject if q[2] <= BALCONY[3])
    out.append(f"box -> reject balcony: {way_length(reject):.1f} m = {way_length(reject) / TUBE_SPEED:.1f} s, crosses its north railing "
               f"(top {WAIST_Y + RAIL:.1f}) with the feet at {cross[1] - HIPS_UP:.2f} (x {cross[0]:.1f}, inside {BALCONY[0]} .. {BALCONY[1]}); "
               f"let go {REJECT_OUTLET[1] - HIPS_UP - WAIST_Y:.2f} m over the balcony")
    lo = min(q[1] - HIPS_UP for q in king)
    out.append(f"whole ride from the middle mouth: {(way_length(tube_in(1)) + way_length(king)) / TUBE_SPEED + SORT_PAUSE:.1f} s; "
               f"lowest feet on the King's tube {lo:.2f}")
    # the overlapping floors (8 m rule: 9 m apart)
    out.append(f"floors over floors: waist {WAIST_Y} over the belt ~1-2 m: {WAIST_Y - 1.5:.1f} m; top {TOP_Y} over the waist: {TOP_Y - WAIST_Y:.1f} m "
               f"(a fall lands on the waist, the paternoster again); King's room {KING_Y} over the board's top: {KING_Y - BOARD_TOP:.1f} m")
    return out


# ------------------------------------------------------------------ the picture
def draw(path_svg):
    fig, (ax, sx) = plt.subplots(1, 2, figsize=(17, 9.6), gridspec_kw={"width_ratios": [1, 1.25]})
    ink, slate, mover, held, floor, dark = "#2b2b33", "#566074", "#A99CE8", "#E0943A", "#d9d5cc", "#3a3942"
    ax.set_aspect("equal")
    ax.add_patch(Circle((CX, CZ), R + .6, fc=dark, ec=ink, lw=2))
    # the floor south of the fence
    south = [at(R, a) for a in range(106, 255)]
    ax.add_patch(Polygon(south + [(at(R, 254)[0], FENCE_Z), (at(R, 106)[0], FENCE_Z)], fc=floor, ec="none"))
    ax.add_patch(Rectangle((-3, 0), 6, 4.6, fc=floor, ec=ink))
    for z0 in BANK_Z0:
        ax.add_patch(Rectangle((BANK_X0, z0), BANK_X1 - BANK_X0, BANK_D, fc=mover, ec=ink, lw=.6))
        ax.add_patch(Rectangle((BANK_X0 + 3 * (BANK_X1 - BANK_X0 - SHELF_GAP) / SHELVES, z0), SHELF_GAP, BANK_D, fc=floor, ec="none"))
    def wall_x(z):
        return math.sqrt(R * R - (z - CZ) ** 2)
    zs = [BANK_Z0[0] + (FENCE_Z - BANK_Z0[0]) * i / 20 for i in range(21)]
    for s in (-1, 1):  # the fixed filing cabinets, banks to the wall
        cab = [(s * BANK_X1, BANK_Z0[0]), (s * BANK_X1, FENCE_Z)] + [(s * wall_x(z), z) for z in reversed(zs)]
        ax.add_patch(Polygon(cab, fc="#8a6a4a", ec="none", alpha=.85))
    xf = wall_x(FENCE_Z)
    ax.add_patch(Rectangle((-xf, FENCE_Z), xf - 1.8, .4, fc=slate))
    ax.add_patch(Rectangle((1.8, FENCE_Z), xf - 1.8, .4, fc=slate))
    ax.add_patch(Rectangle((-BELT_HALF, BELT_Z0), 2 * BELT_HALF, BELT_Z1 - BELT_Z0, fc="#efe3c2", ec=ink, lw=.6))
    for a in ROLLER_ALONG:
        z = BELT_Z0 + a * (BELT_Z1 - BELT_Z0) / math.hypot(BELT_Z1 - BELT_Z0, BELT_TOP)
        ax.add_patch(Rectangle((-BELT_HALF - .2, z - .5), 2 * BELT_HALF + .4, 1, fc=mover, ec=ink, lw=.5))
    zp = BELT_Z0 + PRESS_ALONG * (BELT_Z1 - BELT_Z0) / math.hypot(BELT_Z1 - BELT_Z0, BELT_TOP)
    ax.add_patch(Rectangle((-BELT_HALF, zp - .6), 2 * BELT_HALF, 1.2, fc="#7d6fd0", ec=ink, lw=.5))
    ax.add_patch(Rectangle((-LAND_HALF, BELT_Z1), 2 * LAND_HALF, SOUTH_LAND_Z1 - BELT_Z1, fc=floor, ec=ink, lw=.5))
    for k in range(RODS):
        z = ROD_Z0 + ROD_EVERY * k
        for j in range(3):
            ax.add_patch(Rectangle((BEAD_X0 + BEAD_PITCH * j - BEAD_W / 2 + BEAD_STOPS[(2 * k) % 6], z - BEAD_D / 2), BEAD_W, BEAD_D, fc=mover, ec=ink, lw=.4))
    ax.add_patch(Rectangle((-NORTH_LAND_HALF, NORTH_LAND_Z0), 2 * NORTH_LAND_HALF, BOARD_Z - .25 - NORTH_LAND_Z0, fc=floor, ec=ink, lw=.5))
    board = [(BOARD_X0, BOARD_Z), (BOARD_X1, BOARD_Z)] + [p for p in (at(R, a) for a in range(20, -20, -1)) if BOARD_X0 <= p[0] <= BOARD_X1 and p[1] >= BOARD_Z]
    ax.add_patch(Polygon(board, fc="#9e2b2b", ec=ink, lw=.6, alpha=.9))
    for k in range(FLAPS):
        ax.add_patch(Rectangle((FLAP_X0 + FLAP_PITCH * k - FLAP_W / 2, BOARD_Z - .2 - FLAP_OUT), FLAP_W, FLAP_OUT, fc=mover, ec=ink, lw=.4))
    for k in range(3):
        a0, a1 = STAGE_CW[k], STAGE_CW[k + 1]
        ax.add_patch(Wedge((CX, CZ), STAGE_MID, 90 - a1, 90 - a0, width=STAGE_MID - STAGE_IN, fc="#b98c6a", ec=ink, lw=.5))
        ax.add_patch(Wedge((CX, CZ), R, 90 - a1, 90 - a0, width=R - STAGE_MID, fc="#8a6a4a", ec=ink, lw=.5))
        x, z = at(STAGE_MID - .1, a0 + LADDER_FROM)
        x2, z2 = at(STAGE_MID - .1, a0 + LADDER_TO)
        ax.plot([x, x2], [z, z2], color=held, lw=3, solid_capstyle="round")
        ax.text(*at(STAGE_IN - 1.6, (a0 + a1) / 2), f"{stage_y(k):.1f}→{stage_y(k + 1):.1f}", ha="center", va="center", fontsize=7, color="w")
    ax.add_patch(Wedge((CX, CZ), R, 90 - GALLERY_CW1, 90 - GALLERY_CW0, width=R - GALLERY_IN, fc="#9e2b2b", ec=ink, lw=.6))
    ax.add_patch(Wedge((CX, CZ), WAIST_OUT, 0, 360, width=WAIST_OUT - TOWER_IN, fc="#c86a6a", ec=ink, lw=.6, alpha=.7))
    ax.add_patch(Wedge((CX, CZ), TOP_OUT, TOP_POLAR[0], TOP_POLAR[1], width=TOP_OUT - TOWER_IN, fc="#e0b0b0", ec=ink, lw=.8, alpha=.55, hatch="//"))
    ax.add_patch(Rectangle((BALCONY[0], BALCONY[2]), BALCONY[1] - BALCONY[0], BALCONY[3] - BALCONY[2], fc="#c86a6a", ec=ink, lw=.6))
    ax.add_patch(Rectangle((LANDING[0], LANDING[2]), LANDING[1] - LANDING[0], LANDING[3] - LANDING[2], fc="#c86a6a", ec=ink, lw=.6))
    for c in range(8):
        ax.add_patch(Circle(at(COLUMN_R, 22.5 + 45 * c), COLUMN_D / 2, fc=ink))
    for z in (PATER_UP_Z, PATER_DOWN_Z):
        ax.add_patch(Rectangle((PATER_X0, z - CABIN_Z / 2), PATER_X1 - PATER_X0, CABIN_Z, fc=mover, ec=ink, lw=.6))
    for z in WIRE_Z:
        ax.plot([CARRIER_TO, R], [z, z], color=ink, lw=.8)
        ax.add_patch(Circle((CARRIER_FROM, z), .35, fc=held, ec=ink, lw=.5))
    lo, hi = SORTER_MIN, SORTER_MAX
    ax.add_patch(Rectangle((lo[0], lo[2]), hi[0] - lo[0], hi[2] - lo[2], fc="#c9a227", ec=ink, zorder=3))
    for m, cw in enumerate(MOUTH_CW):
        x, z = at(MOUTH_R, cw)
        ax.add_patch(Circle((x, z), .8, fc="#ffd45a", ec=ink, lw=.6, zorder=4))
        p = tube_in(m)
        ax.plot([q[0] for q in p], [q[2] for q in p], color="#4a9bc0", lw=5, alpha=.55, solid_capstyle="round", zorder=4)
    for way, col in ((tube_to_king(), "#2e8b57"), (tube_to_reject(), "#c0392b")):
        ax.plot([q[0] for q in way], [q[2] for q in way], color=col, lw=5, alpha=.7, solid_capstyle="round", zorder=4)
    king = [(-KING_X, KING_Z0), (KING_X, KING_Z0)] + [p for p in (at(R, a) for a in range(16, -17, -1)) if abs(p[0]) <= KING_X]
    ax.add_patch(Polygon(king, fc="none", ec="#2e8b57", lw=2, ls=":"))
    pts = route()
    ax.plot([p[0] for p in pts], [p[2] for p in pts], color="#ffd45a", lw=1.4, ls="-", alpha=.9, zorder=5)
    labels = [((0, 2.5), "입구"), ((0, 11.5), "① 이동식 서가"), ((4.2, 27.5), "② 접수 롤러"), ((-7.6, 44.5), "③ 주판 다리"),
              ((-9.8, 51.0), "④ 순번판"), ((14.5, 50.5), "⑤ 굴림 사다리"), ((16.0, 26.2), "⑥ 전표 운반차"), ((1.3, 34.8), "⑦ 파터노스터"),
              ((9.6, 44.0), "⑧ 기송관 → 분류함"), ((0, 55.2), "국왕의 방 22 m"), ((-11, 25.5), "반려 발코니 11 m"), ((19.5, 36.0), "벽 회랑 11 m"), ((-17.5, 15.5), "서류장 (막힘)"), ((17.5, 15.5), "서류장 (막힘)")]
    for (x, z), t in labels:
        ax.text(x, z, t, ha="center", va="center", fontsize=9, color="w", fontweight="bold",
                bbox=dict(boxstyle="round,pad=.2", fc=ink, ec="none", alpha=.75), zorder=6)
    ax.set_xlim(-29, 29)
    ax.set_ylim(-2, 59)
    ax.set_title("평면 (위에서, 북쪽이 위) - 회색 상자 R1126, 12-21", fontsize=11)
    ax.set_xlabel("x (m, 동쪽 +)")
    ax.set_ylabel("z (m, 북쪽 +)")

    # unrolled section: height along the way
    pts = route()
    dist = [0.0]
    for i in range(1, len(pts)):
        dist.append(dist[-1] + math.dist(pts[i - 1], pts[i]))
    sx.plot(dist, [p[1] for p in pts], color="#c0392b", lw=2)
    sx.fill_between(dist, 0, [p[1] for p in pts], color="#c0392b", alpha=.08)
    for y, name in ((0, "바닥 0"), (BELT_TOP, "주판 · 순번판 밑 2.2"), (BOARD_TOP, "순번판 위 6.6"), (WAIST_Y, "벽 회랑 · 탑 허리 11"),
                    (TOP_Y, "탑 꼭대기 17.6"), (KING_Y, "국왕의 방 22")):
        sx.axhline(y, color="#999", lw=.6, ls=":")
        sx.text(dist[-1] + 2, y, name, fontsize=8, va="center")
    marks = [(1, "①"), (5, "②"), (7, "③"), (9, "④"), (16, "⑤"), (25, "⑥"), (28, "⑦"), (33, "⑧")]
    for i, t in marks:
        sx.text(dist[i], pts[i][1] + 1.2, t, fontsize=12, ha="center")
    sx.set_xlim(0, dist[-1] + 26)
    sx.set_ylim(-1, 27)
    sx.set_xlabel("길을 따라 간 거리 (m)")
    sx.set_ylabel("높이 (m)")
    sx.set_title(f"길을 따라 본 높이 (진행 경로 {dist[-1]:.0f} m, 날아가는 구간 포함)", fontsize=11)
    plt.rcParams["font.family"] = plt.rcParams["font.family"]
    fig.tight_layout()
    fig.savefig(path_svg)
    fig.savefig(path_svg[:-4] + ".png", dpi=110)


if __name__ == "__main__":
    for font in ("NanumGothic", "Noto Sans CJK KR", "Noto Sans KR", "UnDotum"):
        from matplotlib import font_manager
        if any(font in f.name for f in font_manager.fontManager.ttflist):
            plt.rcParams["font.family"] = font
            break
    plt.rcParams["axes.unicode_minus"] = False
    out_dir = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "..", "..", "Docs", "PawnRush", "Mockups")
    for line in checks():
        print(line)
    draw(os.path.join(out_dir, "R1126_KingsCabinet_Hall_A.svg"))

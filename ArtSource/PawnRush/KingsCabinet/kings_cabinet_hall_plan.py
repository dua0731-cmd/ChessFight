"""King's cabinet as the round registry hall and the document tower (option A of the 12-20 redesign; grey box R1126, 12-21).

Draws the plan and an unrolled section of the grey box as built, and runs hand checks of the throws, steps and timings.
The numbers are hand-copied from Assets/Scripts/PawnRush/KingsCabinetHall.cs - that file counts; copy again when it
changes. Not Unity: the throws use LaunchPad.ArcVelocity's formula with gravity 9.81.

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
BANK_X0, BANK_X1, BANK_D, SHELF_H, SHELF_GAP, SHELVES = -9.0, 9.0, 5.0, 3.0, 2.4, 11
BANK_Z0 = (8.0, 15.0)
SHELF_CYCLE, SHELF_HOLD, SHELF_CUE, SHELF_MOVE = 6.0, 3.6, 1.0, 1.4
FENCE_Z = 23.0
BELT_Z0, BELT_Z1, BELT_TOP, BELT_HALF, BELT_SPEED = 23.0, 37.0, 2.2, 1.6, 1.3
ROLLER_ALONG, ROLLER_D, ROLLER_GAP = (3.6, 6.8), 1.0, 1.1
PRESS_ALONG, PRESS_CYCLE, PRESS_DOWN = 10.2, 3.0, 0.15 + 0.3 + 0.8
LAND_HALF, SOUTH_LAND_Z1 = 5.2, 38.6
RODS, ROD_Z0, ROD_EVERY, BEAD_W, BEAD_D, BEAD_X0, BEAD_PITCH = 8, 39.45, 1.5, 1.6, 0.9, -4.4, 3.0
BEAD_STOPS, BEAD_STEP, BEAD_HOLD, ROD_LAG = (0, .9, 1.8, 2.7, 1.8, .9), 1.4, 1.0, 2
NORTH_LAND_Z0, NORTH_LAND_HALF = 50.8, 5.6
BOARD_Z, BOARD_X0, BOARD_X1, BOARD_TOP, CREST_X1 = 52.4, -5.6, 8.2, 6.6, 2.9
FLAPS, FLAP_W, FLAP_OUT, FLAP_RISE, FLAP_X0, FLAP_PITCH = 8, 1.1, 1.0, 0.55, -4.8, 1.2
FLAP_EVERY, FLAP_STAY, FLAP_SLIDE, FLAP_CYCLE = 0.7, 2.6, 0.25, 9.0
STAGE_CW, STAGE_IN, STAGE_MID, GALLERY_Y = (14.0, 32.0, 50.0, 68.0), 22.6, 24.3, 11.0
LADDER_FROM, LADDER_TO, LADDER_DWELL, LADDER_TRAVEL = 3.0, 15.0, 1.2, 2.4
GALLERY_IN, GALLERY_CW0, GALLERY_CW1 = 21.0, 68.0, 100.0
WIRE_Z, CARRIER_FROM, CARRIER_TO, HANDLE_OVER = (29.0, 31.0), 21.2, 9.8, 1.4
CARRIER_CYCLE, CARRIER_LAND_X, CARRIER_CLEAR = 8.0, 5.8, 0.6
WAIST_Y, TOP_Y, TOWER_IN, WAIST_OUT, TOP_OUT, COLUMN_R, COLUMN_D = 11.0, 17.6, 4.4, 7.4, 7.8, 7.0, 0.7
TOP_POLAR = (-20.0, 132.0)
BALCONY = (-11.6, -7.2, 27.6, 32.4)
LANDING = (7.0, 9.0, 28.4, 31.6)
PATER_X0, PATER_X1, PATER_UP_Z, PATER_DOWN_Z, PATER_LOW, PATER_STEP, PATER_LEVELS = 2.4, 4.0, 29.2, 30.8, 6.6, 2.2, 7
PATER_DWELL, PATER_MOVE = 1.6, 1.4
MOUTH_CW, MOUTH_R, MOUTH_W, MOUTH_D = (350.0, 4.0, 18.0), 7.2, 1.84, 1.4
MANIFOLD, KING_LAND = (-15.0, 22.5, 38.0), (-2.5, 22.0, 51.0)
REJECT_LAND = ((BALCONY[0] + BALCONY[1]) / 2, WAIST_Y, (BALCONY[2] + BALCONY[3]) / 2)
TO_MANIFOLD, TO_KING, TO_REJECT = 1.5, 3.0, 0.3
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
    pts += [(x, TOP_Y, z), MANIFOLD, KING_LAND, (0, KING_Y, 53.5), EXIT]
    return pts


def checks():
    out = []
    pts = route()
    length = sum(math.dist(pts[i], pts[i + 1]) for i in range(len(pts) - 1))
    out.append(f"route (progress path, straight legs, flights included): {length:.0f} m")
    # ① shelves: crossing a bank's aisle
    out.append(f"shelves: aisle {BANK_D:.0f} m long - running {BANK_D / 2.5:.1f} s, sprinting {BANK_D / 3.6:.1f} s; "
               f"open {SHELF_HOLD + SHELF_CUE:.1f} s of each {SHELF_CYCLE:.0f} s (the last {SHELF_CUE:.0f} s with the wheels turning)")
    # ② belt
    out.append(f"belt: {math.hypot(BELT_Z1 - BELT_Z0, BELT_TOP):.1f} m at {math.degrees(math.atan2(BELT_TOP, BELT_Z1 - BELT_Z0)):.1f} deg, "
               f"rollers {ROLLER_GAP} m over it (dive), punch shut {PRESS_DOWN:.2f} s of {PRESS_CYCLE:.0f} s")
    # ③ abacus: gaps between rows and bead overlap
    out.append(f"abacus: rows {ROD_EVERY - BEAD_D:.1f} m apart (hop), {RODS} rows; beads {BEAD_W} m wide with {BEAD_PITCH - BEAD_W:.1f} m between, "
               f"step {BEAD_STEP} s (slide {BEAD_STEP - BEAD_HOLD:.1f} s)")
    # ④ flaps
    out.append(f"board: {FLAPS} flaps, each {FLAP_RISE} m up and {FLAP_PITCH} m east of the last (jump apex 0.87, step-up 0.6), "
               f"flap k out from {FLAP_EVERY}k s for {FLAP_STAY} s; overlap with the next {FLAP_STAY - FLAP_EVERY:.1f} s")
    # ⑤ ladders
    out.append(f"ladders: three steps of {stage_y(1) - stage_y(0):.2f} m (rook climbs 6.7 m in one go), ladder rolls {LADDER_TO - LADDER_FROM:.0f} deg "
               f"= {math.radians(LADDER_TO - LADDER_FROM) * STAGE_MID:.1f} m in {LADDER_TRAVEL} s, waits {LADDER_DWELL} s at each end")
    # ⑥ carriers: throw from the hold point to the waist, between the columns
    cols = [at(COLUMN_R, 22.5 + 45 * c) for c in range(8)]
    for z in WIRE_Z:
        frm = (CARRIER_TO, GALLERY_Y, z)
        p = arc_points(frm, (CARRIER_LAND_X, WAIST_Y, z), CARRIER_CLEAR)
        near = min(math.hypot(x - cx, zz - cz) for x, _, zz in p for cx, cz in cols) - COLUMN_D / 2
        out.append(f"carrier z {z}: throw {CARRIER_TO - CARRIER_LAND_X:.1f} m onto the waist, nearest column {near:.2f} m from the path")
    # ⑦ paternoster
    out.append(f"paternoster: waist -> top {round((TOP_Y - WAIST_Y) / PATER_STEP)} steps x {PATER_DWELL + PATER_MOVE:.0f} s = "
               f"{(TOP_Y - WAIST_Y) / PATER_STEP * (PATER_DWELL + PATER_MOVE):.0f} s; floors level {PATER_DWELL} s a step; "
               f"a missed top: over and down to the top again {3 * (PATER_DWELL + PATER_MOVE):.0f} s later")
    # ⑧ tubes
    for cw in MOUTH_CW:
        x, z = at(MOUTH_R, cw)
        v, t = arc((x, TOP_Y, z), MANIFOLD, TO_MANIFOLD)
        p = arc_points((x, TOP_Y, z), MANIFOLD, TO_MANIFOLD)
        # height of the feet where the throw passes the platform's edge (r 7.8) and the top of the columns (r 7)
        edge = next(y - TOP_Y for px, y, pz in p if math.hypot(px - CX, pz - CZ) > TOP_OUT)
        out.append(f"tube from mouth cw {cw:.0f}: {t:.2f} s to the sorting box, feet {edge:.2f} m over the platform at its edge, "
                   f"peak {max(q[1] for q in p):.1f} m")
    p = arc_points(MANIFOLD, KING_LAND, TO_KING)
    cross = next((q for q in p if q[2] >= KING_Z0), None)
    out.append(f"sorting box -> King's room: crosses the room's front edge (z {KING_Z0}) at x {cross[0]:.1f} (open west of x -0.5), "
               f"feet {cross[1] - KING_Y:.2f} m over the floor (railing 1.2 m east of it)")
    p = arc_points(MANIFOLD, REJECT_LAND, TO_REJECT)
    cross = next((q for q in p if q[2] <= BALCONY[3]), None)
    out.append(f"sorting box -> reject balcony: crosses its north railing at height {cross[1] - WAIST_Y:.1f} m over the balcony "
               f"(x {cross[0]:.1f}, inside {BALCONY[0]} .. {BALCONY[1]})")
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
    ax.add_patch(Rectangle((PATER_X0, PATER_UP_Z - .75), PATER_X1 - PATER_X0, 3.1, fc=mover, ec=ink, lw=.6))
    for z in WIRE_Z:
        ax.plot([CARRIER_TO, R], [z, z], color=ink, lw=.8)
        ax.add_patch(Circle((CARRIER_FROM, z), .35, fc=held, ec=ink, lw=.5))
    for cw in MOUTH_CW:
        x, z = at(MOUTH_R, cw)
        ax.add_patch(Circle((x, z), .8, fc="#ffd45a", ec=ink, lw=.6))
        p = arc_points((x, TOP_Y, z), MANIFOLD, TO_MANIFOLD)
        ax.plot([q[0] for q in p], [q[2] for q in p], color="#4a9bc0", lw=2, alpha=.8)
    for target, clear, col in ((KING_LAND, TO_KING, "#2e8b57"), (REJECT_LAND, TO_REJECT, "#c0392b")):
        p = arc_points(MANIFOLD, target, clear)
        ax.plot([q[0] for q in p], [q[2] for q in p], color=col, lw=2.2, ls="--")
    ax.add_patch(Rectangle((MANIFOLD[0] - 1.4, MANIFOLD[2] - 1.4), 2.8, 2.8, fc="#c9a227", ec=ink))
    king = [(-KING_X, KING_Z0), (KING_X, KING_Z0)] + [p for p in (at(R, a) for a in range(16, -17, -1)) if abs(p[0]) <= KING_X]
    ax.add_patch(Polygon(king, fc="none", ec="#2e8b57", lw=2, ls=":"))
    pts = route()
    ax.plot([p[0] for p in pts], [p[2] for p in pts], color="#ffd45a", lw=1.4, ls="-", alpha=.9, zorder=5)
    labels = [((0, 2.5), "입구"), ((0, 11.5), "① 이동식 서가"), ((4.2, 27.5), "② 접수 롤러"), ((-7.6, 44.5), "③ 주판 다리"),
              ((-9.8, 51.0), "④ 순번판"), ((14.5, 50.5), "⑤ 굴림 사다리"), ((16.0, 26.2), "⑥ 전표 운반차"), ((1.3, 34.8), "⑦ 파터노스터"),
              ((-9.5, 40.6), "⑧ 기송관"), ((0, 55.2), "국왕의 방 22 m"), ((-11, 25.5), "반려 발코니 11 m"), ((19.5, 36.0), "벽 회랑 11 m"), ((-17.5, 15.5), "서류장 (막힘)"), ((17.5, 15.5), "서류장 (막힘)")]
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

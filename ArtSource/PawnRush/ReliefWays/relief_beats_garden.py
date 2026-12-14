"""R1050 per-beat easy way, the royal water garden: one card a beat, now and easy side by side.

Numbers read from Docs/PawnRush/PAWN_RUSH_ROYAL_GARDEN.md §3-§6 and RoyalWaterGardenBuilder*.cs on 2026-12-09; the
sketches are schematic (plans, a way cut across, or unrolled), not measured in Unity.
Usage: python3 -I relief_beats_garden.py <out.svg>
"""
import math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from relief_kit import *   # noqa: E402,F403

EASY_PAWN, MID_PAWN, HIT_PAWN = "#dff0e2", "#fde4c8", "#f6d5d0"
PAVE, LAWN, POOL, LOTUS = "#efe6d2", "#cfe3b8", "#a9cfe8", "#6fae5b"


def plan_pawn(p, u, v, color="#ffffff"):
    p.circle(u, v, .55, color, DARK, 1.1)


def gardener(p, u, v, label="정원사", size=1.0):
    p.circle(u, v, .7 * size, "#6b8f4e", GOLD, 1.6)
    if label:
        p.text(u, v + 1.4 * size, label, 10.5, GOLD, weight="bold")


# ---------------------------------------------------------------------------------------------- 1 fountain plaza (plan, z to the right)

BARS = [((-43.5, -6.5), 4.5, "low"), ((-43.5, 6.5), 4.5, "low"), ((-35, 0), 5.0, "high"), ((-27.5, -8), 4.5, "low"), ((-27.5, 8), 4.5, "low")]
MIST = "#d4e9f5"


def g1_base(mk):
    p = mk(-62, -12, -14.5, 14.5)
    p.rect(-62, -6, -50, 6, PAVE, DARK, .6)
    p.text(-56, -5.0, "출발 마당", 9.5, GREY)
    pts = [(-35 + 17 * math.cos(math.radians(a)), 17 * math.sin(math.radians(a))) for a in range(0, 361, 6)]
    p.poly(pts, PAVE, DARK, .8)
    p.rect(-18.5, -6.5, -12, 6.5, PAVE, DARK, .6)
    p.text(-15, -5.4, "수로길 →", 9.5, GREY)
    return p


def bar(p, c, r, kind, ang, color, sw=None):
    """A spin bar seen from above: two arms through the hub (low) or three (tall), round a gold hub."""
    cz, cx = c
    arms = 3 if kind == "high" else 2
    for k in range(arms):
        a = math.radians(ang + k * 360 / arms)
        p.line([(cz, cx), (cz + r * math.cos(a), cx + r * math.sin(a))], color, sw or (4 if kind == "high" else 3))
    p.circle(cz, cx, .7 if kind == "high" else .5, GOLD, DARK, .8)


def px_pawn(sh, x, y, s, fill, stroke=DARK):
    """A pawn in sheet px, feet at (x, y), about 0.9 s tall."""
    sh.poly([(x - s * .38, y), (x + s * .38, y), (x + s * .2, y - s * .45), (x - s * .2, y - s * .45)], fill, stroke, 1.1)
    sh.circle(x, y - s * .66, s * .24, fill, stroke, 1.1)


def g1_now(mk, box):
    p = g1_base(mk)
    for i, (c, r, kind) in enumerate(BARS):
        bar(p, c, r, kind, 25 + i * 40, "#8b5a2b" if kind == "low" else "#5a3e28")
        cz, cx = c
        p.line([(cz + r * math.cos(math.radians(60 + i * 40)), cx + r * math.sin(math.radians(60 + i * 40))),
                (cz + r * math.cos(math.radians(95 + i * 40)), cx + r * math.sin(math.radians(95 + i * 40)))], RED, 1.4,
               arrow="red")
    plan_pawn(p, -47, 1.0)
    plan_pawn(p, -31.5, -3.4)
    p.text(-71, 12.4, "회전 막대 5", 11.5, RED, weight="bold")
    p.text(-71, 10.0, "낮은 막대 4 — 점프", 11, RED)
    p.text(-71, 7.8, "높은 막대 1 — 빈틈 박자", 11, RED)


def g1_easy(mk, box):
    p = g1_base(mk)
    for i, (c, r, kind) in enumerate(BARS):
        cz, cx = c
        p.circle(cz, cx, r, MIST, "#8fbcd8", .9, opacity=.6, dash="3 3")
        bar(p, c, r, kind, 25 + i * 40, "#9b8a70", sw=2.2)
    p.line([(-60, 0), (-38.4, 0), (-37.0, -1.8), (-33.0, -1.8), (-31.6, 0), (-13, 0)], GREEN, 2.6, arrow="green")
    plan_pawn(p, -55, 0, EASY_PAWN)
    plan_pawn(p, -27.0, -11.2, MID_PAWN)
    p.line([(-26.6, -10.4), (-23.0, -1.3)], ORANGE, 1.6, arrow="orange")
    gardener(p, -50.5, 8.6)
    p.text(-4.4, 12.6, "막대 다섯이 3 m 위로", 11, GOLD, weight="bold")
    p.text(-4.4, 10.6, "올라가 머리 위에서 돎", 11, GOLD, weight="bold")
    p.text(-4.4, 8.6, "물안개 뿌리는 스프링클러", 11, GOLD, weight="bold")
    p.text(-4.4, -9.2, "굴대만 비켜", 11, GREEN)
    p.text(-4.4, -11.2, "곧장 걸어 건넘", 11, GREEN)
    # a side view in the left margin: the bar up on its post, a pawn walking under it
    px, py, _, _ = box
    sh = p.sh
    x0, y0, w, h = px + 12, py + 38, 112, 112
    sh.rect(x0, y0, w, h, "#fbfdfb", "#c9dccb", 1, rx=5)
    sh.text(x0 + w / 2, y0 + 15, "옆에서 보면", 10.5, GREY, anchor="middle")
    k = 22.0
    yb, xc = y0 + h - 12, x0 + 34
    sh.line([(x0 + 6, yb), (x0 + w - 6, yb)], DARK, 1)
    sh.rect(xc - 3, yb - 3.2 * k, 6, 3.2 * k, GOLD, DARK, .6)
    sh.line([(xc - 4, yb - 3.0 * k), (xc + 68, yb - 3.0 * k)], "#9b8a70", 3.4)
    for j in range(6):
        sh.circle(xc + 8 + j * 9.5, yb - 3.0 * k + 7 + (j % 2) * 5, 1.6, "#8fbcd8")
    px_pawn(sh, xc + 44, yb, 1.75 * k / .9, EASY_PAWN)
    sh.text(xc - 6, yb - 3.0 * k + 4, "3 m", 10, GOLD, anchor="end", weight="bold")
    sh.text(xc + 44, yb - 1.75 * k - 4, "폰 1.75 m", 9, GREY, anchor="middle")


# ---------------------------------------------------------------------------------------------- 2 geyser canal walk (cut across)

def g2_base(mk):
    p = mk(-26, -5, -1.5, 8.5)
    p.rect(-26, -1.5, -18.5, -.4, POOL)
    p.rect(-12.5, -1.5, -5, -.4, POOL)
    p.text(-22.2, -1.1, "수로", 9.5, DARK)
    p.text(-8.8, -1.1, "수로", 9.5, DARK)
    p.rect(-18.5, -1.5, -12.5, 0, PAVE, DARK, .8)
    for z in (-18.5, -12.5):
        p.rect(z - .15, 0, z + .15, 1.1, "#d6cbb5", DARK, .6)
    p.rect(-18.1, -.08, -15.9, 0, "#5f5a52")
    p.text(-17.0, -.95, "쇠살", 9.5, GREY)
    p.text(-15.5, -2.2, "수로길 폭 6 m (난간 1.1 m) · 쇠살은 길 양쪽에 번갈아", 10, GREY)
    return p


def g2_now(mk, box):
    p = g2_base(mk)
    p.rect(-17.6, 0, -16.4, 5.0, "#cfe8f6", "#5d8fb3", 1.0)
    for y in (1.0, 2.2, 3.4, 4.6):
        p.line([(-17.4, y), (-16.6, y + .3)], "#5d8fb3", .9)
    p.pawn(-17.0, 3.2, HIT_PAWN)
    p.arc((-16.6, 3.8), (-13.6, .1), .8, RED, 1.8, arrow="red")
    p.text(-22.0, 7.4, "거품 0.8초 → 물기둥 5 m (1초)", 11.5, RED)
    p.text(-22.0, 6.4, "8개가 0.55초씩 차례로, 5초마다", 11.5, RED)
    p.text(-22.0, 5.4, "맞으면 날아가 넘어짐", 11.5, RED)


def jet_arch(foot, land, deg=70.0):
    """The tilted jet: leaves the grate at `deg` and comes down in the canal across the walk (y -0.4)."""
    s = math.tan(math.radians(deg))
    span = abs(land - foot)
    k = (s * span + .45) / (span * span)
    sgn = 1 if land > foot else -1
    return [(foot + sgn * span * i / 30, .05 + s * span * i / 30 - k * (span * i / 30) ** 2) for i in range(31)]


def g2_easy(mk, box):
    p = g2_base(mk)
    back = jet_arch(-14.0, -21.5)
    p.line(back, "#5d8fb3", 4, opacity=.28, dash="5 4")
    arch = jet_arch(-17.0, -9.5)
    p.line(arch, "#5d8fb3", 5, opacity=.55)
    p.line(arch, "#e3f2fb", 2)
    p.pawn(-15.5, 0, EASY_PAWN, size=int(1.75 * p.sc / .9))
    note(p, -23.6, 3.7, "길 가운데, 물 아치 밑을 걸어감", GREEN, -16.2, 1.5, size=11)
    p.text(-21.6, 8.0, "수문지기가 노즐을 70°로 기울임 —", 11.5, GOLD, weight="bold")
    p.text(-21.6, 7.0, "물기둥이 길 가운데 위 3.3 m를 넘어", 11.5, GOLD, weight="bold")
    p.text(-21.6, 6.0, "건너편 수로에 떨어짐 (같은 박자)", 11.5, GOLD, weight="bold")
    # the keeper at the walk's entrance, turning the valve wheel (an inset: he is not in this cut)
    px, py, _, _ = box
    sh = p.sh
    x0, y0, w, h = px + 462, py + 36, 136, 84
    sh.rect(x0, y0, w, h, "#fbfdfb", "#c9dccb", 1, rx=5)
    cx, cy = x0 + 34, y0 + 40
    sh.circle(cx, cy, 13, "none", GOLD, 2.2)
    for a in range(0, 360, 60):
        sh.line([(cx, cy), (cx + 13 * math.cos(math.radians(a)), cy + 13 * math.sin(math.radians(a)))], GOLD, 1.4)
    sh.rect(cx - 2, cy, 4, 26, "#8b8378")
    fx = x0 + 70
    sh.rect(fx - 6, cy - 6, 12, 30, "#6b8f4e", DARK, .8)
    sh.circle(fx, cy - 13, 6, "#e9d3b6", DARK, .8)
    sh.line([(fx - 6, cy), (cx + 11, cy - 6)], DARK, 1.4)
    sh.text(x0 + w / 2, y0 + h - 8, "수문지기 · 수로길 입구 밸브", 9, GOLD, anchor="middle", weight="bold")


# ---------------------------------------------------------------------------------------------- 3 bobbing drums (way unrolled, heights x3)

EX = 3.0           # heights drawn three times over, or the 0.25 m steps would not show
GAP = 1.21         # water between two drums along the way


def drum_top(i):
    return 2.0 + .25 * i


def drum_s(i):
    """West edge of drum i along the unrolled way, from the west landing's edge."""
    return 1.2 + i * (6 + GAP)


EAST_S = drum_s(7) + 6 + 1.2


def g3_base(mk):
    p = mk(-9, 67, -3.4, 20.6)
    p.rect(-9, -3.4, 67, -.8 * EX, POOL)
    p.rect(-9, -3.4, 0, 1.8 * EX, PAVE, DARK, .8)
    p.text(-4.5, 1.8 * EX - 2.4, "서쪽 착지대", 9, DARK)
    p.text(-4.5, 1.8 * EX - 4.2, "CP2", 9, DARK)
    p.rect(EAST_S, -3.4, 67, 3.8 * EX, PAVE, DARK, .8)
    p.text((EAST_S + 67) / 2, 3.8 * EX - 2.4, "동쪽 착지대", 9, DARK)
    p.text((EAST_S + 67) / 2, 3.8 * EX - 4.2, "CP3", 9, DARK)
    return p


def drum(p, i, top, color="#e4dccb"):
    s = drum_s(i)
    p.rect(s, -3.4, s + 6, top * EX, color, DARK, .8)
    p.text(s + 3, -1.6, f"P{i + 1}", 8.5, GREY)


def g3_now(mk, box):
    p = g3_base(mk)
    bobs = [.7 * (.5 + .5 * math.sin(1.2 - i * math.pi / 4)) for i in range(8)]
    for i in range(8):
        drum(p, i, drum_top(i) + bobs[i])
        s = drum_s(i) + 3
        up = math.cos(1.2 - i * math.pi / 4) > 0
        y = (drum_top(i) + bobs[i]) * EX
        p.line([(s, y + .6), (s, y + 2.6)] if up else [(s, y + 2.6), (s, y + .6)], RED, 1.2, arrow="red")
    for i in (1, 4):
        a = (drum_s(i) + 5.0, (drum_top(i) + bobs[i]) * EX + .4)
        b = (drum_s(i + 1) + 1.2, (drum_top(i + 1) + bobs[i + 1]) * EX + .4)
        p.arc(a, b, 1.0, RED, 1.6, arrow="red")
    p.pawn(drum_s(4) + 4.0, (drum_top(4) + bobs[4]) * EX)
    p.text(29, 19.0, "발판 8개(지름 6 m) · 사이 물 1.2 m — 6초마다 0 ~ 0.7 m 출렁, 높이를 보고 점프", 11.5, RED)


def lotus(p, s_mid, top):
    p.line([(s_mid, -.8 * EX), (s_mid, top * EX - .3)], "#4f7d3a", 1.6)
    p.ellipse(s_mid, top * EX, 1.45, .45, LOTUS, GOLD, 1.1)


def g3_easy(mk, box):
    p = g3_base(mk)
    mids = [(.6, 1.9)] + [(drum_s(i) + 6 + GAP / 2, drum_top(i) + .125) for i in range(7)] + [(drum_s(7) + 6.6, 3.775)]
    for s, top in mids:
        lotus(p, s, top)
    for i in range(8):
        drum(p, i, drum_top(i))
    way = [(-6, 1.8)] + [pt for i in range(8) for pt in ((drum_s(i) + .4, drum_top(i)), (drum_s(i) + 5.6, drum_top(i)))] + [(EAST_S + 4, 3.8)]
    p.line([(s, y * EX + .9) for s, y in way], GREEN, 2.2, arrow="green")
    p.pawn(-6.4, 1.8 * EX, EASY_PAWN)
    p.pawn(drum_s(2) + 3.6, drum_top(2) * EX, MID_PAWN)
    p.line([(drum_s(2) + 5.0, drum_top(2) * EX + 4.4), (drum_s(2) + 5.0, drum_top(2) * EX + 1.6)], ORANGE, 1.4, arrow="orange")
    p.text(drum_s(2) + 5.0, drum_top(2) * EX + 5.2, "발판째 천천히 제 높이로", 10, ORANGE)
    p.figure(-2.2, 1.8 * EX, 4.6, "#6b8f4e", hat="top", label="연못지기", label_color=GOLD)
    p.text(31, 19.0, "출렁임이 잦아들고 틈 아홉 곳에 큰 연잎이 떠올라 — 0.13 m 이하로만 오르는 징검길", 11.5, GOLD, weight="bold")


# ---------------------------------------------------------------------------------------------- 4 east lock (plan, z to the right)

def g4_base(mk):
    p = mk(-6, 34, 23.5, 38.5)
    p.rect(0, 25.2, 10, 35, PAVE, DARK, .8)
    p.text(5, 26.3, "동쪽 착지대 CP3", 9.5, DARK)
    p.rect(10, 27, 24, 35, POOL, DARK, .8)
    p.rect(10, 26.2, 24, 27, "#cfc4b0")
    p.rect(10, 35, 24, 35.8, "#cfc4b0")
    p.rect(24, 27, 30, 35, PAVE, DARK, .8)
    p.text(27, 26.3, "둑길 CP4", 9.5, DARK)
    p.text(17, 25.0, "갑문 (폭 8 m, 양옆 벽)", 10, GREY)
    return p


def gate(p, z, up, color):
    p.rect(z - .3, 27, z + .3, 35, color if not up else "none", color, 2.0 if not up else 1.0, dash=None if not up else "3 2")


def g4_now(mk, box):
    p = g4_base(mk)
    gate(p, 13, False, "#5a4a3c")
    gate(p, 17.5, True, "#5a4a3c")
    gate(p, 22, False, "#5a4a3c")
    for z in (12, 16, 20):
        for x in (28.6, 31, 33.4):
            p.line([(z + 1.6, x), (z + .2, x)], RED, 1.4, arrow="red")
    plan_pawn(p, 15.6, 31)
    p.text(-5.4, 37.4, "수문 3 — 3 m 들렸다 닫힘 (6초, 1초씩 엇갈림)", 11.5, RED, anchor="start")
    p.text(-5.4, 24.2, "바닥 물살이 남쪽(뒤)으로 1.5 m/s", 11.5, RED, anchor="start")


def g4_easy(mk, box):
    p = g4_base(mk)
    for z in (13, 17.5, 22):
        p.rect(z - .3, 27, z + .3, 35, "none", GOLD, 1.2, dash="3 2")
        p.text(z, 35.1, "↑", 11, GOLD)
    for z in (11.4, 15.4, 19.4):
        for x in (28.6, 33.4):
            p.line([(z, x), (z + 1.6, x)], GREEN, 1.4, arrow="green")
    p.line([(5, 31), (27, 31)], GREEN, 2.6, arrow="green")
    plan_pawn(p, 3, 31, EASY_PAWN)
    plan_pawn(p, 16.4, 29.4, MID_PAWN)
    gardener(p, 25.6, 36.6, "수문지기", .8)
    p.text(-5.4, 37.4, "수문지기가 세 수문을 다 들어 올려 걸어 둠", 11.5, GOLD, anchor="start", weight="bold")
    p.text(-5.4, 24.2, "물살이 북쪽(앞)으로 바뀌어 실어 줌", 11.5, GREEN, anchor="start")


# ---------------------------------------------------------------------------------------------- 5 robot arms (cut across the dyke)

def g5_base(mk):
    p = mk(8, 40, -.6, 11.4)
    p.rect(8, -.6, 24, 2.4, POOL)
    p.text(15, .8, "물 (남쪽)", 10, DARK)
    p.rect(24, -.6, 30, 3.8, PAVE, DARK, .8)
    p.text(27, 2.6, "둑길 3.8 m", 10, DARK)
    p.rect(30, -.6, 31, 10.4, "#cfc4b0", DARK, .8)
    p.rect(26.6, 9.6, 31, 10.4, "#8b8378", DARK, .6)
    p.text(34.8, 9.6, "북쪽 문틀", 10, GREY)
    return p


def arm(p, ang, length=4.9, color="#7f8a96"):
    pu, pv = 27.0, 9.6
    eu, ev = pu - length * math.sin(math.radians(ang)), pv - length * math.cos(math.radians(ang))
    p.line([(pu, pv), (eu, ev)], color, 3.2)
    p.circle(eu, ev, .65, color, DARK, .8)
    return eu, ev


def g5_now(mk, box):
    p = g5_base(mk)
    arm(p, 0)
    arm(p, 55, color="#b8c0c9")
    pts = [(27.0 - 5.4 * math.sin(math.radians(a)), 9.6 - 5.4 * math.cos(math.radians(a))) for a in range(-20, 75, 5)]
    p.line(pts, RED, 1.2, dash="3 2", arrow="red")
    p.pawn(26.2, 3.8, HIT_PAWN)
    p.arc((25.8, 4.4), (19.5, 2.3), .7, RED, 1.8, arrow="red")
    p.text(14.5, 10.4, "로봇 팔 2 — 6초마다 둑길 0.25 m 위를", 11.5, RED)
    p.text(14.5, 9.2, "휩쓸어 남쪽 물로 쳐 냄", 11.5, RED)


def g5_easy(mk, box):
    p = g5_base(mk)
    arm(p, 0, 2.3)
    arm(p, 55, 2.3, "#b8c0c9")
    pts = [(27.0 - 2.6 * math.sin(math.radians(a)), 9.6 - 2.6 * math.cos(math.radians(a))) for a in range(-20, 75, 5)]
    p.line(pts, GOLD, 1.2, dash="3 2", arrow="gold")
    p.pawn(26.6, 3.8, EASY_PAWN, size=int(1.75 * p.sc / .9))
    p.line([(28.3, 3.8), (28.3, 6.65)], GREY, .9, dash="2 2")
    p.text(28.2, 5.0, "2.8 m", 10, GREY, anchor="start")
    p.text(14.5, 10.4, "정원 로봇이 팔을 4.9 → 2.3 m로 접어", 11.5, GOLD, weight="bold")
    p.text(14.5, 9.2, "같은 박자로 머리 위만 휘두름", 11.5, GOLD, weight="bold")
    p.text(16.5, 6.2, "점프해도 손에 닿지 않음", 11, GREEN)
    p.text(16.5, 5.0, "둑길을 따라 (그림 안쪽으로) 걸음", 11, GREEN)


# ---------------------------------------------------------------------------------------------- 6 boats (plan, x to the right, z up)

LANES = [35.4, 39, 42.6, 46.2]
LANE_DIR = (1, -1, 1, -1)       # east, west, east, west in the sketch (the match seed picks them)


def g6_base(mk):
    p = mk(-27, 27, 26.5, 50.5)
    p.rect(-26, 33, 26, 48.6, POOL, DARK, .6)
    for s in (-1, 1):
        p.rect(s * 18, 33, s * 26, 48.6, "#7d8f9c", opacity=.55)
    p.text(-22, 34.0, "보트 굴", 9.5, "#ffffff")
    p.text(22, 34.0, "보트 굴", 9.5, "#ffffff")
    p.rect(-10, 27, 10, 33, PAVE, DARK, .8)
    p.text(-5.5, 28.0, "승선장 CP6", 9.5, DARK)
    p.rect(-14, 48.6, 14, 50.5, PAVE, DARK, .8)
    p.text(-7.5, 49.3, "앞마당 → 성문", 9.5, DARK)
    return p


def boat(p, x, z, color="#a0764e"):
    p.rect(x - 3, z - 1.2, x + 3, z + 1.2, color, DARK, .8, rx=4)


def g6_now(mk, box):
    p = g6_base(mk)
    for k, (z, xs, d) in enumerate(zip(LANES, ((-6, 15), (4, -14), (-11, 9), (8, -12)), LANE_DIR)):
        for x in xs:
            boat(p, x, z)
        p.line([(xs[0] + 3.6 * d, z), (xs[0] + 6.6 * d, z)], RED, 1.4, arrow="red")
    p.arc((-5.2, 36.4), (4.6, 37.9), .5, RED, 1.6, arrow="red")
    plan_pawn(p, 4.4, 39)
    p.text(0, 52.0, "줄 4개 × 보트 2척, 판마다 방향 · 빠르기 달라짐 — 1.2 m씩 갈아타기", 11.5, RED)


def g6_easy(mk, box):
    p = g6_base(mk)
    for z, d in zip(LANES, LANE_DIR):
        boat(p, 0, z, "#b88a5a")
        boat(p, -6.05 * d, z, "#8c6a46")
        p.circle(2.2, z, .45, "#2f5d7c", GOLD, 1.2)
    for z in (33.6, 37.2, 40.8, 44.4, 48.0):
        p.rect(-1.5, z - .62, 1.5, z + .62, GOLD, DARK, .7)
    p.line([(0, 28.2), (0, 49.8)], GREEN, 2.6, arrow="green")
    plan_pawn(p, -1.8, 30.2, EASY_PAWN)
    plan_pawn(p, 7.6, 39, MID_PAWN)
    p.line([(6.8, 39), (2.4, 39)], ORANGE, 1.6, arrow="orange")
    p.line([(13.6, 31.0), (8.2, 38.3)], ORANGE, .9, opacity=.8)
    p.text(19.5, 29.8, "뒤 배 → 걸어서 배다리로", 10.5, ORANGE)
    p.text(0, 52.0, "뱃사공들이 줄마다 앞 배를 가운데에 대어 배다리 — 틈에 금빛 판자", 11.5, GOLD, weight="bold")
# ---------------------------------------------------------------------------------------------- the sheet

CARDS = [
    ("①", "분수 광장", "회전 막대 5 (위에서 본 그림)", g1_now, g1_easy, [
        ("쉬운 판", "정원사가 회전 막대를 스프링클러로 바꿔 머리 위로 올린다", GREEN),
        ("누가", "정원사 — 막대 다섯이 굴대를 타고 3 m 위로 올라가 같은 빠르기로", GOLD),
        ("", "돌며 물안개를 뿌림 (폰 키 1.75 m, 점프해도 2.6 m라 닿지 않음)", ""),
        ("하는 것", "광장을 곧장 걸어 건넘 — 가운데 굴대만 살짝 비켜 감 (약 34 m)", GREEN),
        ("코스 중이던 사람", "광장 어디서든 그대로 걸어감 · 막 맞아 넘어진 사람 →", ORANGE),
        ("", "일어나 걸음", ""),
        ("열릴 때", "경고 5초 동안 막대가 돌면서 천천히 머리 위로 올라감", GREY),
    ]),
    ("②", "물기둥 수로길", "물기둥 8 (길을 가로로 자른 그림)", g2_now, g2_easy, [
        ("쉬운 판", "수문지기가 노즐을 기울여 수로길 위에 물 아치를 만든다", GREEN),
        ("누가", "수문지기 — 수로길 입구의 밸브를 돌리면 물기둥 여덟이 같은 박자로", GOLD),
        ("", "솟되 70°로 비스듬히 뿜어, 길 가운데 위 3.3 m를 넘어 건너편 수로에", ""),
        ("", "떨어짐. 쇠살이 길 양쪽에 번갈아 있어 아치가 엇갈린 물 터널이 됨", ""),
        ("하는 것", "물 아치 밑 길 가운데로 수로길과 경사로를 걸어감 (약 54 m)", GREEN),
        ("코스 중이던 사람", "수로길 · 경사로 어디서든 그대로 걸어감 ·", ORANGE),
        ("", "날아가던 사람 → 내려앉아 걸음", ""),
        ("열릴 때", "경고 5초 동안 쇠살의 노즐이 천천히 기울어짐", GREY),
    ]),
    ("③", "출렁 발판", "서쪽 착지대 → 동쪽 착지대 (길을 펴서 옆에서 본 그림, 높이 3배)", g3_now, g3_easy, [
        ("쉬운 판", "연못지기가 물결을 잠재우고 틈마다 연잎을 띄운다", GREEN),
        ("누가", "연못지기 — 발판 여덟이 출렁임을 멈추고 제 높이(0.25 m씩 오름)에", GOLD),
        ("", "섬. 착지대 · 발판 사이 물 아홉 곳마다 큰 연잎(지름 2.9 m)이 줄기에", ""),
        ("", "받쳐 두 높이의 가운데로 떠오름 — 한 걸음에 0.13 m 이하로만 오름", ""),
        ("하는 것", "발판과 연잎을 번갈아 밟고 걸어 동쪽 착지대로 (약 59 m)", GREEN),
        ("코스 중이던 사람", "발판 위 → 발판째 천천히 제 높이로 · 물에 빠진 사람 →", ORANGE),
        ("", "CP2에서 연잎 길로", ""),
        ("열릴 때", "경고 5초 동안 물결이 잦아들고 연잎 봉오리가 물 위로 올라옴", GREY),
        ("없애는 것", "지금 쉬운 길의 둑길 (발판 위에 얹은 다리)", GREY),
    ]),
    ("④", "동쪽 갑문", "수문 3 · 물살 (위에서 본 그림)", g4_now, g4_easy, [
        ("쉬운 판", "수문지기가 수문을 다 열고 물살을 손님 쪽으로 돌린다", GREEN),
        ("누가", "수문지기 — 세 수문을 끝까지 들어 올려 걸어 두고, 아래 수문을", GOLD),
        ("", "열어 물살이 북쪽(앞)으로 1.5 m/s 흐름 (지금은 남쪽, 뒤로)", ""),
        ("하는 것", "갑문을 걸어 지나감 — 물살이 등을 밀어 줌 (약 14 m, 4초)", GREEN),
        ("코스 중이던 사람", "갑문 안 → 그대로 앞으로 실려 감 · 문에 밀려 넘어진 사람 →", ORANGE),
        ("", "일어나 걸음", ""),
        ("열릴 때", "경고 5초 동안 수문이 하나씩 끝까지 올라가고 물살이 잦아들었다가 바뀜", GREY),
    ]),
    ("⑤", "로봇 팔 둑길", "로봇 팔 2 (둑길을 가로로 자른 그림)", g5_now, g5_easy, [
        ("쉬운 판", "정원 로봇이 팔을 접어 손님 머리 위로만 휘두른다", GREEN),
        ("누가", "정원 로봇 둘 — 같은 박자로 휘두르되 팔을 4.9 → 2.3 m로 접어", GOLD),
        ("", "손이 둑길 위 2.8 m 넘게 지나감 (점프해도 닿지 않음)", ""),
        ("하는 것", "둑길을 따라 걸어 승선장으로 (약 27 m)", GREEN),
        ("코스 중이던 사람", "둑길 위 → 그대로 걸음 · 물에 빠진 사람 → CP4 · CP5에서", ORANGE),
        ("열릴 때", "경고 5초 동안 팔이 쉬는 자리에서 '철컥' 접힘", GREY),
    ]),
    ("⑥", "보트 건너기", "줄 4개 (위에서 본 그림)", g6_now, g6_easy, [
        ("쉬운 판", "뱃사공들이 배를 한 줄로 대어 배다리를 놓는다", GREEN),
        ("누가", "뱃사공 — 줄마다 앞 배가 가운데(x 0)에 와서 서고, 뒤 배는 그 옆에", GOLD),
        ("", "붙어 섬. 배 사이 1.2 m마다 금빛 판자(폭 3 m)를 걸침", ""),
        ("", "(정조의 한강 배다리처럼 — 왕의 행차 길)", ""),
        ("하는 것", "승선장에서 배다리를 걸어 앞마당으로 (약 16 m)", GREEN),
        ("코스 중이던 사람", "앞 배 위 → 배째 배다리 자리로 · 뒤 배 위 → 붙은 앞 배로", ORANGE),
        ("", "걸어 넘어감 · 물에 빠진 사람 → CP6에서 배다리로", ""),
        ("열릴 때", "경고가 뜨면 배들이 빨리(3 m/s) 저어 모임 — 배다리는 길어야 8초면 이어짐", GREY),
        ("없애는 것", "지금 쉬운 길의 돌다리 (보트를 없애고 놓은 다리)", GREY),
    ]),
]

ROUTE = ["① 스프링클러 막대", "② 물 아치 터널", "③ 연잎 징검길", "④ 실어 주는 물살", "⑤ 팔 접은 로봇", "⑥ 배다리", "성문"]


def header(sh):
    sh.text(28, 46, "왕실 수로 정원 — 쉬운 길을 비트마다 (R1050 기획안)", 28, DARK, weight="bold")
    sh.text(28, 78, "테마: 정원 사람들이 손님 길을 연다. 정원사는 막대를 머리 위로 올리고, 수문지기는 물줄기 · 수문 · 물살을 돌리고,", 15.5, DARK)
    sh.text(28, 100, "연못지기는 연잎을 띄우고, 뱃사공은 배다리를 놓는다. 장치는 같은 박자로 돌고, 손님 길에만 닿지 않는다.", 15.5, DARK)
    sh.text(28, 124, "점프 · 박자 맞추기 없이 걷기만 · 코스를 돌던 사람은 그 자리에서 바로 · 체크포인트는 보통 판과 같음 · 지름길(말뚝 · 연꽃 발판)은 그대로", 14, GREY)
    x = 28
    for i, s in enumerate(ROUTE):
        last = i == len(ROUTE) - 1
        w = text_width(s, 13.5) + 18
        sh.rect(x, 140, w, 28, "#efe6d2" if last else "#e6f2e6", GREY if last else GREEN, 1.2, rx=6)
        sh.text(x + w / 2, 159, s, 13.5, DARK, anchor="middle", weight="bold")
        x += w
        if not last:
            sh.line([(x + 3, 154), (x + 17, 154)], GREEN, 2, arrow="green")
            x += 22
    sh.rich(28, 194, [("걷기만으로 약 1분 40초", GREEN, "bold"),
                      ("  (지금 쉬운 길 251 m와 거의 같은 길 — 다리 둘 대신 연잎 징검길 · 배다리)", GREY, "normal")], 14)
    legend(sh, 28, 220)


def footer(sh, y):
    sh.text(28, y + 22, "없애는 것: 지금 쉬운 길의 둑길(출렁 발판 위)과 돌다리(보트 자리). ⑦ 성문은 장애물이 없어 그대로. 체크포인트도 그대로.", 14, DARK)
    sh.text(28, y + 48, "움직임은 지금처럼 공유 시계와 판 씨앗으로만 정함 — 손님이 있든 없든 같은 박자 (온라인에서 따로 보낼 것 없음).", 14, GREY)
    sh.text(28, y + 70, "그림은 개념도이고 숫자는 손계산이다. 아직 아무도 달려 보지 않았다.", 14, GREY)


def main(out):
    head, gap, foot = 232, 14, 90
    probe = Sheet(W, 100)
    heights = [card(probe, 0, *c) for c in CARDS]
    sh = Sheet(W, int(head + sum(heights) + gap * len(CARDS) + foot))
    header(sh)
    y = head
    for c in CARDS:
        y = card(sh, y, *c) + gap
    footer(sh, y)
    sh.save(out)
    print("cards at", [round(head + sum(heights[:i]) + gap * i) for i in range(len(CARDS))], "height", sh.h)


if __name__ == "__main__":
    main(sys.argv[1])

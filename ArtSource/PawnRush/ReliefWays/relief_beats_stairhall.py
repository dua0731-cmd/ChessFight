"""R1050 per-beat easy way, the grand stair hall: one card a beat, now and easy side by side.

Numbers read from Docs/PawnRush/PAWN_RUSH_SECTIONS.md §4 and GrandStairHallBuilder*.cs on 2026-12-09; the sketches are
schematic (plans, the spiral unrolled, or cut across the way), not measured in Unity.
Usage: python3 -I relief_beats_stairhall.py <out.svg>
"""
import math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from relief_kit import *   # noqa: E402,F403

EASY_PAWN, MID_PAWN, HIT_PAWN = "#dff0e2", "#fde4c8", "#f6d5d0"
MARBLE, CRIMSON, VOID = "#ece6da", "#b3263a", "#d9dde3"


def statue_roll(p, z, x, kind):
    if kind == "statue":
        p.rect(z - 1.3, x - .8, z + 1.3, x + .8, "#9c9488", DARK, .8, rx=3)
    else:
        p.rect(z - 1.7, x - .25, z + 1.7, x + .25, "#8c2f2f", DARK, .6)


def plan_pawn(p, u, v, color="#ffffff"):
    p.circle(u, v, .55, color, DARK, 1.1)


def chamberlain(p, u, v, size=1.0, label=True):
    """The master of ceremonies seen from above: a gold-edged circle with his staff."""
    p.circle(u, v, .7 * size, "#3d2f52", GOLD, 1.6)
    p.line([(u + .5 * size, v - .6 * size), (u + .9 * size, v + .9 * size)], GOLD, 2)
    if label:
        p.text(u, v + 1.3 * size, "의전관", 10.5, GOLD, weight="bold")


# ---------------------------------------------------------------------------------------------- 1 rolling stair (plan)

def s1_base(mk):
    p = mk(-1, 56.5, -10.5, 10.5)
    p.rect(-1, -10.5, 12, 10.5, "#efe6d2")
    p.text(1.2, -9.6, "포이어", 9.5, GREY)
    p.rect(12, -9, 14, 9, "#bdb3a2")
    p.text(13, -10.2, "배수구", 9.5, GREY)
    p.rect(14, -8, 52, 8, MARBLE, DARK, .8)
    for z in list(range(15, 30)) + list(range(37, 52)):
        p.line([(z, -8), (z, 8)], "#d3cab8", .7)
    p.text(33, -9.6, "중간 계단참", 9.5, GREY)
    for x in (-4, 0, 4):
        p.line([(14, x), (52, x)], "#b9ad98", .8, dash="4 3")
    for x in (-6, -2, 2, 6):
        p.ellipse(51.5, x, .5, 1.6, "#4a4038")
    p.rect(52, -10.5, 56.5, 10.5, "#e4dccb", DARK, .6)
    p.text(54.3, 9.2, "계단참", 9.5, GREY)
    p.text(31, 9.4, "← 아래 (y 0)          대계단 폭 16 m          위 (y 8) →", 10, GREY)
    return p


def s1_now(mk, box):
    p = s1_base(mk)
    for z, x, k in ((30, -6, "statue"), (44, 2, "statue"), (38, -2, "carpet"), (22, 6, "carpet")):
        statue_roll(p, z, x, k)
        p.line([(z - 2.2, x), (z - 5.2, x)], RED, 1.8, arrow="red")
    plan_pawn(p, 27, -1.2)
    plan_pawn(p, 41, 4.6)
    p.line([(40.4, 4.6), (40.4, 2.9)], RED, 1.2, dash="2 2")
    for k, t in enumerate(["1.6 ~ 2.6초마다", "네 레인 중 하나에서", "석상 · 카펫이", "굴러 내려옴", "", "석상에 맞으면", "아래로 10 m 넘어짐"]):
        p.text(5.4, 6.5 - k * 2.1, t, 11.5, RED)


def s1_easy(mk, box):
    p = s1_base(mk)
    p.rect(14, -4, 53, 4, CRIMSON, opacity=.9)
    p.line([(14, -3.7), (53, -3.7)], GOLD, 1.2)
    p.line([(14, 3.7), (53, 3.7)], GOLD, 1.2)
    for x in (-4.3, 4.3):
        posts = [z for z in range(15, 52, 3)]
        for i, z in enumerate(posts):
            p.circle(z, x, .32, GOLD, DARK, .6)
            if i + 1 < len(posts) and i % 3 != 2:
                p.line([(z, x), (z + 1.5, x + (.35 if x > 0 else -.35)), (z + 3, x)], "#8e1b2c", 1.6, curve=True)
    statue_roll(p, 30, -6, "statue")
    statue_roll(p, 44, 6, "statue")
    p.line([(27.8, -6), (24.8, -6)], GREY, 1.6, arrow="grey")
    p.line([(41.8, 6), (38.8, 6)], GREY, 1.6, arrow="grey")
    plan_pawn(p, 24, 0, EASY_PAWN)
    p.line([(25, 0), (49, 0)], "#ffffff", 2.2, arrow="dark")
    chamberlain(p, 54.3, -4.5)
    plan_pawn(p, 35.5, 6.2, MID_PAWN)
    p.line([(35.5, 5.5), (37.2, 1.6)], ORANGE, 1.8, arrow="orange")
    for k, t in enumerate(["가운데 두 레인에", "레드카펫 + 벨벳 줄", "굴림은 바깥", "레인에서만"]):
        p.text(5.4, 6.5 - k * 2.1, t, 11.5, GOLD, "middle", "bold")
    for k, t in enumerate(["줄 기둥 사이 틈", "(9 m마다)으로", "카펫에 들어섬"]):
        p.text(5.4, -2.6 - k * 2.1, t, 11.5, ORANGE)


# ---------------------------------------------------------------------------------------------- 2 chandelier rain (plan)

def s2_base(mk):
    p = mk(-26, 30, 49.5, 74)
    p.rect(-8, 49.5, 8, 52, MARBLE, DARK, .6)
    p.text(0, 50.2, "대계단", 9.5, GREY)
    p.rect(-14, 52, 14, 66, "#e4dccb", DARK, .8)
    p.rect(4, 63.5, 15.5, 71.5, "#d7ccb6", DARK, .8)
    p.text(9.8, 70.0, "나선 발치 →", 10.5, DARK)
    p.rect(-2, 61, 2, 65, "#8b8378", DARK, .8)
    p.text(0, 62.6, "왕 석상", 9, "#ffffff")
    return p


def shadow(p, x, z, strong=True):
    p.circle(x, z, 4.5, "none", RED if strong else GREY, 1.0, dash="3 2")
    p.circle(x, z, 2.5, "#5a4a3c", opacity=.45 if strong else .25)


def s2_now(mk, box):
    p = s2_base(mk)
    for x, z in ((-8, 57), (6.5, 56), (-6, 63.5), (9, 61)):
        shadow(p, x, z)
    plan_pawn(p, 2.5, 55)
    plan_pawn(p, 7.5, 59.2, HIT_PAWN)
    p.line([(8, 59.8), (10.6, 62.5)], RED, 1.6, arrow="red")
    p.text(-20, 69.5, "0.7 ~ 1.4초마다", 11.5, RED)
    p.text(-20, 67.8, "아무 데나 그림자", 11.5, RED)
    p.text(-20, 66.1, "→ 샹들리에가 떨어져", 11.5, RED)
    p.text(-20, 64.4, "넘어뜨림", 11.5, RED)
    p.text(-20, 58, "석상 뒤만 안전", 11, GREY)


def s2_easy(mk, box):
    p = s2_base(mk)
    path = [(0, 51), (0, 55), (8, 62.5), (9.8, 66.5)]
    for i in range(len(path) - 1):
        (x0, z0), (x1, z1) = path[i], path[i + 1]
        p.line([(x0, z0), (x1, z1)], CRIMSON, 22, opacity=.85)
    for (x0, z0), (x1, z1) in zip(path[:-1], path[1:]):
        n = max(1, int(math.hypot(x1 - x0, z1 - z0) / 3))
        dx, dz = x1 - x0, z1 - z0
        L = math.hypot(dx, dz)
        nx, nz = -dz / L * 1.9, dx / L * 1.9
        for k in range(n + 1):
            x, z = x0 + dx * k / n, z0 + dz * k / n
            p.circle(x + nx, z + nz, .3, GOLD, DARK, .6)
            p.circle(x - nx, z - nz, .3, GOLD, DARK, .6)
    for x, z in ((-8, 57), (-6.5, 63.8), (11.8, 55.4)):
        shadow(p, x, z, strong=False)
    plan_pawn(p, 0, 53.2, EASY_PAWN)
    p.line([(.8, 56.2), (7.2, 62.0)], "#ffffff", 2, arrow="dark")
    plan_pawn(p, -9.5, 60, MID_PAWN)
    p.line([(-8.8, 59.8), (-1.6, 56.6)], ORANGE, 1.8, arrow="orange")
    chamberlain(p, -3.4, 52.9, .8, label=False)
    p.text(-20, 69.5, "카펫 위에 차양(금 기둥", 11.5, GOLD, weight="bold")
    p.text(-20, 67.8, "+ 진홍 천) — 샹들리에는", 11.5, GOLD, weight="bold")
    p.text(-20, 66.1, "차양 밖에만 떨어짐", 11.5, GOLD, weight="bold")
    p.text(-20, 58, "아무 데서나 차양으로", 11, ORANGE)


# ---------------------------------------------------------------------------------------------- 3 pendulum chandeliers (cut across)

def s3_base(mk):
    p = mk(5, 36, 4, 21)
    p.rect(26.5, 4, 31, 8.9, "#d9cfbd", DARK, .8)
    p.rect(31, 4, 33, 21, "#c8bca8", DARK, .8)
    p.text(32, 12.5, "벽", 10, DARK)
    p.rect(21.8, 4, 22.6, 19.5, "#b0a593", DARK, .6)
    p.rect(21.8, 19.2, 31, 19.7, "#2b2622")
    p.text(26.2, 20.4, "검은 들보", 9.5, GREY)
    p.text(12.0, 5.2, "↓ 14 m 아래 홀 바닥", 10.5, GREY)
    p.text(12.0, 6.6, "(떨어지면 CP1)", 10.5, GREY)
    p.text(28.75, 6.0, "휘어 오르는 계단", 10, DARK)
    p.text(28.75, 4.9, "폭 4.5 m", 10, DARK)
    return p


def hammer(p, pivot, length, ang, color=GOLD, faint=False):
    pu, pv = pivot
    eu, ev = pu + length * math.sin(math.radians(ang)), pv - length * math.cos(math.radians(ang))
    op = .4 if faint else 1
    p.line([(pu, pv), (eu, ev)], GREY, 1.4, opacity=op)
    p.circle(eu, ev, .75, color, DARK, .8, opacity=op)
    return eu, ev


def s3_now(mk, box):
    p = s3_base(mk)
    piv = (28.6, 19.2)
    pts = [(piv[0] + 8.2 * math.sin(math.radians(a)), piv[1] - 8.2 * math.cos(math.radians(a))) for a in range(-40, 41, 5)]
    p.line(pts, RED, 1.2, dash="3 2")
    hammer(p, piv, 8.2, -32)
    hammer(p, piv, 8.2, 0, faint=True)
    p.pawn(29.4, 8.9)
    p.arc((28.6, 9.6), (24.2, 6.4), .6, RED, 1.8, arrow="red")
    p.text(12.0, 15.8, "샹들리에 망치 둘이 길을", 11.5, RED)
    p.text(12.0, 14.3, "가로질러 휙 (2.7초마다)", 11.5, RED)
    p.text(12.0, 12.4, "안쪽 난간 없음 → 떨어짐", 11.5, RED)


def s3_easy(mk, box):
    p = s3_base(mk)
    piv = (28.6, 19.2)
    pts = [(piv[0] + 5.7 * math.sin(math.radians(a)), piv[1] - 5.7 * math.cos(math.radians(a))) for a in range(-40, 41, 5)]
    p.line(pts, GOLD, 1.2, dash="3 2")
    hammer(p, piv, 5.7, -32)
    hammer(p, piv, 5.7, 0, faint=True)
    p.line([(29.0, 13.2), (29.0, 12.0)], GOLD, 1.4, arrow="gold")
    p.figure(31.9, 14.0, 2.4, "#c9b8a6")
    p.text(34.4, 16.8, "램프지기", 10.5, GOLD, weight="bold")
    p.pawn(28.2, 8.9, EASY_PAWN)
    p.pawn(30.2, 8.9, MID_PAWN)
    p.text(12.0, 15.8, "램프지기가 줄을 2.5 m", 11.5, GOLD, weight="bold")
    p.text(12.0, 14.3, "감아 올림 — 머리 위로", 11.5, GOLD, weight="bold")
    p.text(12.0, 12.8, "흔들리기만 함", 11.5, GOLD, weight="bold")
    p.text(28.6, 10.4, "걷기만", 11, GREEN)


# ---------------------------------------------------------------------------------------------- 3b floating stones (unrolled)

STONE_S = [i * 3.55 for i in range(8)]


def stone(p, s, y, w=2.6, color="#c9c0b1", tilt=0.0, opacity=1):
    p.poly([(s, y), (s + w, y + tilt), (s + w, y + tilt - .45), (s, y - .45)], color, DARK, .8, opacity)


def s4_base(mk):
    p = mk(-4, 31, 7.6, 14.2)
    p.rect(-4, 7.6, -.2, 10, "#d9cfbd", DARK, .8)
    p.text(-2.1, 8.4, "CP2", 10, DARK)
    p.rect(28.0, 7.6, 31, 11.5, "#d9cfbd", DARK, .8)
    p.text(29.5, 8.4, "북쪽 계단참", 9.5, DARK)
    p.text(13.5, 7.9, "↓ 홀 바닥까지 14 m", 10, GREY)
    return p


def s4_now(mk, box):
    p = s4_base(mk)
    for i, s in enumerate(STONE_S):
        y = 10 + 1.5 * i / 7
        stone(p, s, y)
        if i % 2:
            p.line([(s + 1.3, y + .55), (s + 1.3, y + 1.05)], RED, 1.2, arrow="red")
            p.line([(s + 1.3, y - .95), (s + 1.3, y - 1.45)], RED, 1.2, arrow="red")
    for i in range(3):
        s0, s1 = STONE_S[i] + 2.2, STONE_S[i + 1] + .6
        p.arc((s0, 10 + 1.5 * i / 7 + .05), (s1, 10 + 1.5 * (i + 1) / 7 + .05), .45, RED, 1.6, arrow="red")
    p.pawn(STONE_S[3] + 1.3, 10 + 1.5 * 3 / 7)
    p.text(13.5, 13.4, "돌 8개 (지름 2.6 m) 사이 틈 0.8 ~ 1.1 m를 점프 — 하나 걸러 0.45 m 출렁임", 11.5, RED)


def s4_easy(mk, box):
    p = s4_base(mk)
    n = 15
    for k in range(n):
        if k % 2 == 0:
            i = k // 2
            s, w, col = STONE_S[i], 2.6, "#c9c0b1"
        else:
            i = k // 2
            s, w, col = STONE_S[i] + 2.45, 1.25, "#e2c98f"
        y = 10 + 1.5 * k / (n - 1)
        stone(p, s, y, w, col)
    p.line([(.4, 10.6), (27.6, 12.15)], GREEN, 2.2, arrow="green")
    chamberlain(p, -2.4, 10.0, .7, label=False)
    p.text(-2.2, 12.0, "쿵 쿵 쿵", 10.5, GOLD, weight="bold")
    p.pawn(STONE_S[4] + 1.3, 10 + 1.5 * 8 / 14 + .02, MID_PAWN)
    p.text(13.5, 13.4, "출렁임이 멈추고 틈마다 작은 돌이 떠올라 끼워짐 — 한 칸 0.1 m씩 오르는 돌길", 11.5, GOLD, weight="bold")
    p.text(17.6, 9.0, "돌 위에 있던 사람은 그대로 실려 자리 잡음", 10.5, ORANGE)


# ---------------------------------------------------------------------------------------------- 4a/4b jump pad and dive gaps (unrolled)

LAND = [(14.3, 17.3), (20.6, 23.6), (27.0, 30.0)]


def s5_base(mk):
    p = mk(-1.5, 33.5, 9.6, 18.4)
    p.rect(-1.5, 9.6, 5, 11.5, "#d9cfbd", DARK, .8)
    p.text(1.7, 10.2, "북쪽 계단참 CP3", 9.5, DARK)
    for i, (a, b) in enumerate(LAND):
        p.rect(a, 9.6, b, 14, "#d9cfbd", DARK, .8)
        p.text((a + b) / 2, 10.3, "CP4" if i == 2 else f"착지대 {i + 1}", 9.5, DARK)
    p.rect(30, 9.6, 33.5, 14, "#d9cfbd", DARK, .6)
    p.text(31.8, 12.6, "바람 길 →", 9.5, GREY)
    return p


def pad(p, u, y, color=SILVER):
    p.rect(u - .9, y, u + .9, y + .18, color, DARK, .7)


def s5_now(mk, box):
    p = s5_base(mk)
    pad(p, 3.4, 11.5)
    p.arc((3.4, 11.8), (15.6, 14.1), 1.0, GREY, 1.6, dash="4 3", arrow="grey")
    p.text(9.4, 17.6, "점프대 → 착지대 1 (11.8 m, 저절로)", 11, GREY)
    p.arc((16.9, 14.2), (21.0, 14.1), .5, RED, 1.8, arrow="red")
    p.arc((23.2, 14.2), (27.4, 14.1), .5, RED, 1.8, arrow="red")
    p.text(22.3, 13.1, "3.0 ~ 3.8 m", 10.5, RED)
    p.text(22.3, 16.6, "질주 점프 + 다이빙", 11.5, RED, weight="bold")
    p.line([(19.0, 13.6), (19.0, 10.2)], RED, 1.4, dash="3 2", arrow="red")
    p.text(17.8, 9.9, "모자라면 CP3", 9.5, RED)


def s5_easy(mk, box):
    p = s5_base(mk)
    pad(p, 3.4, 11.5, GOLD)
    pad(p, 15.8, 14, GOLD)
    pad(p, 22.1, 14, GOLD)
    p.arc((3.4, 11.8), (15.8, 14.25), 1.0, GREEN, 1.8, arrow="green")
    p.arc((15.8, 14.3), (22.1, 14.25), .6, GREEN, 1.8, arrow="green")
    p.arc((22.1, 14.3), (28.5, 14.1), .6, GREEN, 1.8, arrow="green")
    p.text(16.5, 17.6, "착지대마다 금 점프대가 솟음 — 퐁 · 퐁 · 퐁, 다음 착지대 한가운데로", 11.5, GOLD, weight="bold")
    p.pawn(.8, 11.5, EASY_PAWN)
    p.line([(1.4, 12.0), (2.6, 12.0)], GREEN, 1.8, arrow="green")
    p.pawn(19.8, 14, MID_PAWN)
    p.line([(20.3, 14.5), (21.4, 14.5)], ORANGE, 1.6, arrow="orange")
    p.text(16.6, 12.6, "착지대에 서 있던 사람 → 점프대로 한 걸음", 10, ORANGE)


# ---------------------------------------------------------------------------------------------- 4c wind way (cut across)

def s6_base(mk):
    p = mk(1, 30, 11, 19)
    p.rect(13.5, 13.4, 16.5, 14, "#d9cfbd", DARK, .8)
    p.text(15, 12.7, "바람 길 폭 3 m", 10.5, DARK)
    p.rect(12.4, 11, 13.2, 15.6, "#b0a593", DARK, .6)
    p.rect(12.1, 15.6, 13.5, 16.6, "#7f8a96", DARK, .8)
    p.text(12.8, 17.1, "바람 구멍", 10.5, DARK)
    p.text(10.0, 11.4, "↓ 홀 바닥", 10.5, GREY)
    p.text(18.6, 11.4, "↓ 홀 바닥", 10.5, GREY)
    return p


def s6_now(mk, box):
    p = s6_base(mk)
    for k, y in enumerate((14.6, 15.3, 16.0)):
        p.line([(13.7, y), (19.2 + k * .4, y)], "#5d8fb3", 1.8, arrow="dark")
    p.pawn(17.6, 14.0, HIT_PAWN)
    p.arc((17.8, 14.4), (20.6, 10.0), .3, RED, 1.8, arrow="red")
    p.text(24.6, 17.6, "안쪽 기둥에서 바깥으로", 11.5, RED)
    p.text(24.6, 16.8, "3.5 m/s로 불어", 11.5, RED)
    p.text(24.6, 16.0, "난간 없이 밀려 떨어짐", 11.5, RED)


def s6_easy(mk, box):
    p = s6_base(mk)
    for y in (14.6, 15.3, 16.0):
        p.line([(13.6, y), (13.95, y)], "#5d8fb3", 1.8)
    p.rect(14.0, 14.0, 14.3, 16.8, GOLD, DARK, .8)
    for k in range(4):
        y = 14.3 + k * .62
        p.line([(14.3, y), (14.6, y + .25)], "#8e1b2c", 1.2)
    p.text(7.4, 16.0, "금 병풍 →", 11, GOLD, weight="bold")
    p.figure(15.0, 14.0, 1.9, "#c9b8a6")
    p.pawn(16.0, 14.0, EASY_PAWN)
    p.line([(16.4, 14.5), (17.4, 14.5)], GREEN, 1.6)
    p.text(24.6, 17.6, "시종이 바람 구멍 앞에", 11.5, GOLD, weight="bold")
    p.text(24.6, 16.8, "금 병풍을 세움 — 바람은", 11.5, GOLD, weight="bold")
    p.text(24.6, 16.0, "그대로 불고 병풍이 받음", 11.5, GOLD, weight="bold")
    p.text(24.6, 14.6, "길을 따라 걷기만", 11, GREEN)


# ---------------------------------------------------------------------------------------------- 4d falling chess pieces (cut across)

def piece(p, u, base, color="#2f2a26"):
    p.poly([(u - 1.2, base), (u + 1.2, base), (u + .7, base + .7), (u + .45, base + 2.6), (u - .45, base + 2.6), (u - .7, base + .7)],
           color, DARK, .8)
    p.circle(u, base + 3.1, .55, color, DARK, .8)


def s7_base(mk):
    p = mk(-2, 30, 12, 23.5)
    p.rect(-2, 8, 8, 16, "#e4dccb", DARK, .8)
    p.text(3, 12.2, "왕실 단 (지름 16 m)", 10, DARK)
    p.rect(8.2, 15.0, 11.7, 15.5, "#d9cfbd", DARK, .8)
    p.text(9.95, 14.2, "마지막 계단 3.5 m", 9.5, DARK)
    p.text(15.5, 12.4, "↓ 홀 바닥", 10.5, GREY)
    return p


def s7_now(mk, box):
    p = s7_base(mk)
    piece(p, 9.95, 15.5)
    p.circle(9.95, 15.6, 5.0, "none", RED, 1.2, dash="4 3")
    p.line([(9.95, 23.4), (9.95, 19.6)], RED, 1.6, arrow="red")
    p.pawn(11.2, 15.5, HIT_PAWN)
    p.arc((11.4, 16.0), (15.0, 12.6), .4, RED, 1.8, arrow="red")
    p.text(23.0, 21.6, "체스 말 둘이 번갈아", 11.5, RED)
    p.text(23.0, 20.6, "계단에 쿵 — 반지름 5 m", 11.5, RED)
    p.text(23.0, 19.6, "충격에 밖으로 튕김", 11.5, RED)


def s7_easy(mk, box):
    p = s7_base(mk)
    piece(p, 10.9, 15.5)
    p.line([(10.9, 23.5), (10.9, 19.3)], GREY, 1.6, dash="2 1")
    p.text(12.2, 21.4, "쇠사슬", 10, GREY, anchor="start")
    p.pawn(8.9, 15.5, EASY_PAWN)
    p.line([(8.3, 16.1), (8.3, 17.6)], GREEN, 1.6, arrow="green")
    p.text(23.0, 21.6, "말이 쇠사슬에 매달려 천천히", 11.5, GOLD, weight="bold")
    p.text(23.0, 20.6, "내려와 계단 바깥쪽 절반에", 11.5, GOLD, weight="bold")
    p.text(23.0, 19.6, "사뿐히 앉음 (충격 없음)", 11.5, GOLD, weight="bold")
    p.text(3.0, 18.4, "안쪽 절반으로 비켜 걸음 →", 11, GREEN)


# ---------------------------------------------------------------------------------------------- 5 glass stepping stones (plan)

ROWS = [100.6 + k * 2.85 for k in range(7)]
FAKE = [1, 0, 0, 1, 0, 1, 1]


def s8_base(mk):
    p = mk(95, 124.5, -5.2, 5.2)
    p.rect(95, -5.2, 99.8, 5.2, "#e4dccb", DARK, .8)
    p.text(97.4, -4.4, "왕실 단 CP6", 9.5, DARK)
    p.rect(121, -5.2, 124.5, 5.2, "#e4dccb", DARK, .8)
    p.text(122.8, -4.4, "발코니", 9.5, DARK)
    p.text(110.4, 4.4, "아래는 낙사 (CP6으로)", 10, GREY)
    return p


def s8_now(mk, box):
    p = s8_base(mk)
    for k, z in enumerate(ROWS):
        for side in (-1, 1):
            fake = (FAKE[k] == (1 if side > 0 else 0))
            p.rect(z, side * .6, z + 1.8, side * 2.4, "#cfe6f2", DARK, .8)
            if fake and k < 3:
                p.line([(z + .2, side * .8), (z + 1.6, side * 2.2)], RED, 1.6)
                p.line([(z + .2, side * 2.2), (z + 1.6, side * .8)], RED, 1.6)
    for k in range(3):
        side = -1 if FAKE[k] else 1
        side2 = -1 if FAKE[k + 1] else 1
        p.arc((ROWS[k] + 1.3, side * 1.5), (ROWS[k + 1] + .5, side2 * 1.5), .3, RED, 1.6, arrow="red")
    p.pawn(ROWS[3] + .9, -1.5)
    p.text(110.4, -6.6, "7줄 × 2장, 줄마다 한 장은 밟으면 깨짐 · 줄 사이 1.05 m 점프", 11.5, RED)


def s8_easy(mk, box):
    p = s8_base(mk)
    p.rect(99.8, -2.7, 121, 2.7, "#f3dc8e", DARK, .6, opacity=.55)
    for z in ROWS:
        for side in (-1, 1):
            p.rect(z - .5, side * .05, z + 2.3, side * 2.7, "#f0cf6a", DARK, .7)
    p.line([(100.4, 0), (120.6, 0)], GREEN, 2.4, arrow="green")
    p.pawn(ROWS[2] + .9, -1.5, MID_PAWN)
    p.text(ROWS[2] + .9, -4.0, "유리 위에 있던 사람 → 그대로", 10.5, ORANGE)
    chamberlain(p, 97.2, 2.4, .7, label=False)
    p.text(110.4, -6.6, "가짜까지 전부 금빛으로 굳고 앞뒤 · 옆으로 펼쳐져 틈이 닫힘", 11.5, GOLD, weight="bold")


# ---------------------------------------------------------------------------------------------- 6 balcony knights and clock doors (plan)

def s9_base(mk):
    p = mk(117, 173, -9.5, 9.5)
    p.rect(117, -8, 121, 8, "#e4dccb", DARK, .6, opacity=.6)
    p.text(119, -9.0, "유리", 9.5, GREY)
    p.rect(121, -8, 128.3, 8, "#e4dccb", DARK, .8)
    p.text(124.6, -9.0, "발코니 CP7", 9.5, DARK)
    p.rect(128.3, -8, 128.8, -2, "#8b8378")
    p.rect(128.3, 2, 128.8, 8, "#8b8378")
    p.rect(128.8, -2, 140, 2, "#e9e2d4", DARK, .6)
    p.text(136.0, 2.8, "→ 테라스 · 출구", 9.5, DARK)
    return p


def knight(p, z, x, color="#3a3f47"):
    p.circle(z, x, 1.0, color, DARK, .8)
    p.poly([(z + .2, x - .5), (z + 1.3, x), (z + .2, x + .5)], color, DARK, .6)


def s9_now(mk, box):
    p = s9_base(mk)
    knight(p, 123.3, -6)
    p.line([(123.3, -4.8), (123.3, 5.5)], RED, 2, arrow="red")
    knight(p, 126.3, 6)
    p.line([(126.3, 4.8), (126.3, -5.5)], RED, 2, arrow="red")
    p.line([(128.55, -2), (128.55, 0)], RED, 3.2)
    p.line([(128.55, 0), (130.2, 1.6)], GREY, 2.4)
    p.text(156.5, 4.0, "시계 문 두 짝이 번갈아 닫힘", 11.5, RED)
    p.text(156.5, -3.0, "기사 둘이 발코니를", 11.5, RED)
    p.text(156.5, -4.8, "가로질러 돌진", 11.5, RED)
    plan_pawn(p, 124.8, 1.0)


def s9_easy(mk, box):
    p = s9_base(mk)
    for z, x in ((124.6, -6.6), (124.6, 6.6)):
        knight(p, z, x, "#59616c")
    p.line([(124.6, -5.4), (124.6, 5.4)], GOLD, 1.6, dash="3 2")
    p.text(156.5, -3.0, "기사 둘이 양옆에 서서", 11.5, GOLD, weight="bold")
    p.text(156.5, -4.8, "칼로 아치를 만듦", 11.5, GOLD, weight="bold")
    p.line([(128.55, -2), (130.6, -3.2)], GOLD, 2.4)
    p.line([(128.55, 2), (130.6, 3.2)], GOLD, 2.4)
    p.text(156.5, 4.0, "시계가 종을 치며 두 문이 활짝", 11.5, GOLD, weight="bold")
    p.line([(121.6, 0), (139.5, 0)], GREEN, 2.4, arrow="green")
    plan_pawn(p, 121.2, -2.4, EASY_PAWN)
    p.text(156.5, .6, "가운데로 걸어 출구까지", 11.5, GREEN)


# ---------------------------------------------------------------------------------------------- the sheet

CARDS = [
    ("①", "굴러떨어지는 대계단", "석상 · 카펫 두루마리 (위에서 본 그림)", s1_now, s1_easy, [
        ("쉬운 판", "의전관이 손님 길에 레드카펫을 굴려 깐다", GREEN),
        ("누가", "의전관 — 굴러 내려오던 카펫 두루마리 하나가 가운데 두 레인에", GOLD),
        ("", "펼쳐지고 양옆에 벨벳 줄 기둥이 섬. 석상 · 카펫은 계속 굴러오되", ""),
        ("", "바깥 두 레인에서만 (지금의 굴림 규칙 그대로, 레인만 둘)", ""),
        ("하는 것", "카펫을 따라 대계단을 걸어 오름 (52 m, 약 21초)", GREEN),
        ("코스 중이던 사람", "바깥 레인 → 줄 기둥 사이 틈으로 카펫에 들어섬 ·", ORANGE),
        ("", "막 맞아 넘어진 사람 → 일어나 카펫으로", ""),
        ("열릴 때", "경고 5초 동안 꼭대기에서 커다란 두루마리가 굴러 내려오며 펼쳐짐", GREY),
        ("없애는 것", "없음 (지금 쉬운 길은 굴림을 끄기만 함)", GREY),
    ]),
    ("②", "중앙 계단참 샹들리에 비", "위에서 본 그림", s2_now, s2_easy, [
        ("쉬운 판", "카펫 위에 차양을 쳐서 손님을 모신다", GREEN),
        ("누가", "의전관과 시종 — 대계단 꼭대기에서 나선 발치까지 카펫이 이어지고,", GOLD),
        ("", "그 위에 금 기둥과 진홍 천 차양. 샹들리에는 그대로 쏟아지지만", ""),
        ("", "차양 밖에만 (왕 석상 받침을 비키는 지금 규칙에 차양을 더함)", ""),
        ("하는 것", "차양 아래 카펫을 따라 걸어 나선 발치로 (약 18 m)", GREEN),
        ("코스 중이던 사람", "계단참 어디서든 가장 가까운 차양 옆구리로 들어섬 ·", ORANGE),
        ("", "막 넘어진 사람 → 일어나 차양으로", ""),
        ("열릴 때", "경고 5초 동안 금 기둥이 솟고 천이 펼쳐짐, 그 아래 그림자는 사라짐", GREY),
    ]),
    ("③", "휘어 오르는 계단", "샹들리에 망치 2 (길을 가로로 자른 그림)", s3_now, s3_easy, [
        ("쉬운 판", "램프지기가 샹들리에를 머리 위로 감아 올린다", GREEN),
        ("누가", "램프지기 — 벽의 도르래로 줄을 2.5 m 감음. 망치는 같은 박자로", GOLD),
        ("", "흔들리지만 공이 폰 머리 위 1 m 넘게 지나감", ""),
        ("하는 것", "카펫이 깔린 곡선 계단을 걸어 오름 (약 37 m)", GREEN),
        ("코스 중이던 사람", "계단 위 → 그대로 걸음 · 막 떨어진 사람 → CP1에서", ORANGE),
        ("", "대계단 · 차양을 지나 다시 (쉬운 판)", ""),
        ("열릴 때", "경고 5초 동안 공이 한 번 흔들릴 때마다 조금씩 올라감", GREY),
    ]),
    ("④", "떠 있는 돌", "돌 8개 (길을 펴서 옆에서 본 그림)", s4_now, s4_easy, [
        ("쉬운 판", "의전관의 지팡이에 떠 있는 돌들이 모여 돌길이 된다", GREEN),
        ("누가", "의전관 — 지팡이로 바닥을 세 번 '쿵'. 출렁이던 돌이 멈추고, 아래에서", GOLD),
        ("", "작은 돌 7개가 떠올라 틈마다 끼워짐: 한 칸 0.1 m씩 오르는 돌길", ""),
        ("", "(난간 없음, 폭 2.6 m — 지금 나선 계단과 같음)", ""),
        ("하는 것", "돌길을 걸어 북쪽 계단참으로 (약 25 m)", GREEN),
        ("코스 중이던 사람", "돌 위 → 돌째로 천천히 제자리에 실려 감 ·", ORANGE),
        ("", "뛰던 중 → 모인 돌 위에 내려앉음 · 떨어진 사람 → CP2에서", ""),
        ("열릴 때", "경고 5초 동안 출렁임이 잦아들고 작은 돌이 아래에서 떠오름", GREY),
        ("없애는 것", "지금 쉬운 길의 대리석 덱 (돌 위에 얹은 다리)", GREY),
    ]),
    ("⑤", "점프대와 다이빙 틈", "북쪽 계단참 → CP4 (길을 펴서 옆에서 본 그림)", s5_now, s5_easy, [
        ("쉬운 판", "착지대마다 점프대가 솟아 다음 착지대 한가운데로 던져 준다", GREEN),
        ("누가", "의전관 — 지금 있는 02 점프대와 같은 금 점프대가 착지대 1 · 2의", GOLD),
        ("", "가운데에 솟음. 밟으면 저절로 '퐁' (다이빙 · 질주 없이)", ""),
        ("하는 것", "점프대에 올라서기만 — 퐁 · 퐁 · 퐁, 세 번이면 CP4", GREEN),
        ("코스 중이던 사람", "착지대에 서 있던 사람 → 가운데 점프대로 한 걸음 ·", ORANGE),
        ("", "날던 중 → 그대로 착지 · 떨어진 사람 → CP3에서", ""),
        ("열릴 때", "경고 5초 동안 착지대 가운데 판이 금빛으로 빛나며 솟음", GREY),
        ("없애는 것", "지금 쉬운 길의 경사로와 다이빙 틈 덱 두 장", GREY),
    ]),
    ("⑥", "바람 길", "바람 구멍 2 (길을 가로로 자른 그림)", s6_now, s6_easy, [
        ("쉬운 판", "시종이 바람 구멍 앞에 금 병풍을 세워 손님을 가려 준다", GREEN),
        ("누가", "시종 둘 — 바람 구멍마다 금 병풍(진홍 수) 하나. 바람은 그대로", GOLD),
        ("", "불고 병풍 천이 펄럭임. 길 폭 3 m 중 0.3 m를 병풍이 차지", ""),
        ("하는 것", "바람 길을 걸어 지나감 (약 17 m)", GREEN),
        ("코스 중이던 사람", "바람 길 위 → 그대로 걸음 (병풍이 바로 생김) ·", ORANGE),
        ("", "떨어진 사람 → CP4에서", ""),
        ("열릴 때", "경고 5초 동안 시종이 접힌 병풍을 들고 와 펼침", GREY),
    ]),
    ("⑦", "떨어지는 체스 말", "마지막 계단 (길을 가로로 자른 그림)", s7_now, s7_easy, [
        ("쉬운 판", "체스 말을 쇠사슬로 천천히 내려 계단 바깥쪽에 앉힌다", GREEN),
        ("누가", "램프지기 — 말 둘이 같은 박자로 오르내리되 쇠사슬에 매달려", GOLD),
        ("", "천천히, 계단 바깥쪽 절반에 사뿐히 앉음 (충격파 없음)", ""),
        ("하는 것", "말이 앉아 있으면 안쪽 절반으로 비켜 걸음 (폭 1.7 m 남음)", GREEN),
        ("코스 중이던 사람", "계단 위 → 그대로 걸음 · 떨어진 사람 → CP5에서", ORANGE),
        ("열릴 때", "경고 5초 동안 천장에서 쇠사슬이 내려와 말에 걸림", GREY),
    ]),
    ("⑧", "유리 징검다리", "왕실 단 → 발코니 (위에서 본 그림)", s8_now, s8_easy, [
        ("쉬운 판", "가짜 유리까지 금빛으로 굳고 펼쳐져 한 장의 유리 길이 된다", GREEN),
        ("누가", "의전관 — 지팡이 '쿵'에 열네 장이 모두 금빛(지금 쉬운 판과 같음)으로", GOLD),
        ("", "바뀌고, 앞뒤로 1.05 m · 옆으로 1.2 m 펼쳐져 틈이 닫힘", ""),
        ("하는 것", "금빛 유리 위를 걸어 발코니로 (약 21 m)", GREEN),
        ("코스 중이던 사람", "유리 위 → 그 자리에서 펼쳐진 유리에 그대로 ·", ORANGE),
        ("", "떨어진 사람 → CP6에서", ""),
        ("열릴 때", "경고 5초 동안 깨진 칸이 다시 생기고 금빛이 번져 감", GREY),
        ("없애는 것", "지금 쉬운 길의 가운데 대리석 덱", GREY),
    ]),
    ("⑨", "왕실 발코니", "기사 둘 · 시계 문 (위에서 본 그림)", s9_now, s9_easy, [
        ("쉬운 판", "기사들이 의장대로 서고 시계가 문을 활짝 연다", GREEN),
        ("누가", "기사 둘 — 돌진을 멈추고 양옆에 서서 칼을 들어 아치를 만듦.", GOLD),
        ("", "시계 문 — 종을 치며 두 짝이 다 열리고 그대로 열려 있음", ""),
        ("하는 것", "발코니 가운데로 걸어 테라스 · 출구까지", GREEN),
        ("코스 중이던 사람", "발코니 위 → 그대로 문으로 · 막 부딪혀 넘어진 사람 →", ORANGE),
        ("", "일어나 걸음", ""),
        ("열릴 때", "경고 5초 동안 나팔이 울리고 기사들이 양옆으로 물러남", GREY),
        ("없애는 것", "없음 (지금 쉬운 길은 기사와 문을 없애기만 함)", GREY),
    ]),
]

ROUTE = ["① 레드카펫", "② 차양", "③ 머리 위 샹들리에", "④ 모인 돌길", "⑤ 퐁 · 퐁 · 퐁", "⑥ 금 병풍",
         "⑦ 앉은 체스 말", "⑧ 금빛 유리", "⑨ 의장대", "출구"]


def header(sh):
    sh.text(28, 46, "대계단 현관홀 — 쉬운 길을 비트마다 (R1050 기획안)", 28, DARK, weight="bold")
    sh.text(28, 78, "테마: 의전관이 손님을 맞는다. 지팡이를 '쿵' 하면 홀이 길을 연다 — 레드카펫이 굴러 내려오고, 램프지기가 샹들리에를", 15.5, DARK)
    sh.text(28, 100, "올리고, 떠 있는 돌이 모이고, 시종이 병풍을 세우고, 기사가 의장대로 선다. 장치는 같은 박자로 돌고, 손님 길에만 닿지 않는다.", 15.5, DARK)
    sh.text(28, 124, "점프 · 다이빙 · 박자 맞추기 없이 걷고 서 있기만 (점프대는 밟으면 저절로) · 코스를 돌던 사람은 그 자리에서 바로 · 체크포인트는 보통 판과 같음", 14, GREY)
    x = 28
    for i, s in enumerate(ROUTE):
        last = i == len(ROUTE) - 1
        w = text_width(s, 13.5) + 16
        sh.rect(x, 140, w, 28, "#efe6d2" if last else "#e6f2e6", GREY if last else GREEN, 1.2, rx=6)
        sh.text(x + w / 2, 159, s, 13.5, DARK, anchor="middle", weight="bold")
        x += w
        if not last:
            sh.line([(x + 3, 154), (x + 14, 154)], GREEN, 2, arrow="green")
            x += 18
    sh.rich(28, 194, [("걷기만으로 약 1분 45초", GREEN, "bold"),
                      ("  (보통 판 설계 예산 2분 37초 · 지금 쉬운 길도 같은 303 m를 걷는다)", GREY, "normal")], 14)
    legend(sh, 28, 220)


def footer(sh, y):
    sh.text(28, y + 22, "없애는 것: 지금 쉬운 길의 대리석 덱 · 경사로 전부 (뜬 돌 위 덱, 점프대 경사로, 다이빙 틈 덱 두 장, 유리 가운데 덱). 체크포인트는 그대로.", 14, DARK)
    sh.text(28, y + 44, "레드카펫은 대계단부터 출구까지 길 전체에 깔린다 (바닥 그림만 — 길 안내).", 14, DARK)
    sh.text(28, y + 70, "움직임은 지금처럼 공유 시계로만 정함 — 손님이 있든 없든 같은 박자 (온라인에서 따로 보낼 것 없음). 유리의 깨짐 상태만 지금처럼 방장 판정.", 14, GREY)
    sh.text(28, y + 92, "그림은 개념도이고 숫자는 손계산이다. 아직 아무도 달려 보지 않았다.", 14, GREY)


def main(out):
    head, gap, foot = 232, 14, 112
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

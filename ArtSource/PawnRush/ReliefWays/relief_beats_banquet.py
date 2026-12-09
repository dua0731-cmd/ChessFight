"""R1050 per-beat easy way, the grand banquet hall: one card a beat, now and easy side by side.

Numbers read from GrandBanquetHallBuilder (*.cs) on 2026-12-09; the sketches are schematic side views (z along the
hall to the right unless a card says otherwise), not measured in Unity.
Usage: python3 -I relief_beats_banquet.py <out.svg>
"""
import math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from relief_kit import *   # noqa: E402,F403

BODY = "#c9d1db"
EASY_PAWN, MID_PAWN = "#dff0e2", "#fde4c8"


def ground(p, u0, u1, v=0):
    p.line([(u0, v), (u1, v)], GREY, 1.4)


def waiter(p, z, tray=2.4):
    p.rect(z - .9, 0, z + .9, 5.4, BODY, DARK, .8)
    p.circle(z, 6.05, .6, BODY, DARK, .8)
    if tray > 3:
        p.line([(z - .5, 4.6), (z - .9, tray + .1)], DARK, 1.6)
    p.rect(z - 1.5, tray - .08, z + 1.5, tray + .08, SILVER, DARK, .8)
    p.rect(z - .8, tray + .08, z + .8, tray + 2.6, "#ffffff", DARK, .8)
    for k in range(1, 7):
        y = tray + .08 + k * .36
        p.line([(z - .8, y), (z + .8, y)], LIGHT, .7)


def table(p, z0, z1, top=4.4, legs=True):
    p.rect(z0, top - .5, z1, top, WOOD, DARK, .8)
    if legs:
        for z in (z0 + .5, z1 - .8):
            p.rect(z, 0, z + .3, top - .5, WOOD)


# ---------------------------------------------------------------------------------------------- 1 waiters

def b1_base(mk):
    p = mk(3, 29.5, 0, 11)
    ground(p, 3, 29.5)
    p.rect(4, 0, 12, 2.4, TAN, DARK, .8)
    p.text(10.6, .9, "카운터 2.4 m", 11, DARK)
    table(p, 18, 29.5)
    p.rect(26.2, 0, 29.5, 3.6, "#5a4a3c", opacity=.85)
    p.text(27.85, 1.5, "식료품실", 10.5, "#ffffff")
    p.text(24.4, 3.0, "식탁 4.4 m", 10.5, DARK)
    return p


def b1_now(mk, box):
    p = b1_base(mk)
    for z in (7.2, 14.45, 21.7):
        waiter(p, z)
    p.line([(9.0, 9.2), (13.6, 9.2)], RED, 2.2, arrow="red")
    p.text(11.3, 9.8, "쉬지 않고 2.2 m/s", 12, RED)
    p.pawn(5.0, 2.4)
    note(p, 4.0, 7.4, "틈 0.3 m · 움직이는 쟁반에 올라타기", RED, 5.9, 2.7, anchor="start")
    p.line([(13.4, 2.7), (13.4, 5.0)], RED, 1.8, dash="3 2", arrow="red")
    p.text(13.0, 4.4, "탑 2.6 m", 11, RED, anchor="end")
    p.text(13.0, 3.5, "기어오름", 11, RED, anchor="end")
    p.pawn(21.7, 5.0)
    p.arc((21.3, 5.3), (19.3, 4.45), .45, RED, 1.8, arrow="red")
    p.text(20.6, 8.3, "꼭대기에서 식탁으로 뛰기", 11, RED)
    p.line([(24.4, 3.4), (26.5, 3.4)], RED, 1.8, arrow="red")
    p.text(27.85, 5.6, "못 내리면", 11, RED)
    p.text(27.85, 4.8, "처음부터", 11, RED)


def b1_easy(mk, box):
    p = b1_base(mk)
    waiter(p, 8)
    waiter(p, 15.25)
    waiter(p, 22.5, tray=4.4)
    p.bell(4.5, 2.4, 11)
    p.text(4.5, 3.5, "딩", 11, GOLD, weight="bold")
    p.text(8, 7.3, "멈춤 2.5초", 12, GOLD, weight="bold")
    p.text(22.5, 9.9, "멈춤 2.5초", 12, GOLD, weight="bold")
    p.text(26.9, 8.5, "쟁반을 식탁", 11, GOLD)
    p.text(26.9, 7.7, "높이로 올림", 11, GOLD)
    p.pawn(6.9, 2.48, EASY_PAWN)
    p.line([(4.9, 3.0), (6.3, 3.0)], GREEN, 2, arrow="green")
    p.line([(10.3, 6.9), (15.6, 11.6), (21.2, 7.6)], GREEN, 2, dash="5 3", arrow="green", curve=True)
    p.text(15.6, 9.9, "실려 감 (두 번 서고 약 12초)", 11, GREEN)
    p.pawn(21.4, 4.48, EASY_PAWN)
    p.line([(20.6, 4.95), (18.7, 4.95)], GREEN, 2, arrow="green")
    p.text(19.0, 6.2, "걸어서 식탁으로", 11, GREEN)
    p.pawn(22.5, 7.08, MID_PAWN)
    p.arc((23.2, 7.2), (25.0, 4.5), .3, ORANGE, 1.8, arrow="orange")
    p.text(27.0, 5.3, "탑 위 → 내려섬", 11, ORANGE)


# ---------------------------------------------------------------------------------------------- 2 tablecloth

def b2_base(mk, cloth):
    p = mk(13.5, 52, 0, 12.6)
    ground(p, 13.5, 52)
    table(p, 18, 50)
    if cloth:
        p.rect(18, 4.4, 50, 4.62, cloth, DARK, .6)
    for z in (23, 29, 35, 41, 47):
        p.rect(z - 1.2, 4.62, z + 1.2, 4.95, "#ffffff", DARK, .7)
    p.figure(16, 0, 6.4, "#3c3247", hat="top")
    p.line([(16.6, 4.2), (18.1, 4.5)], DARK, 1.6)
    p.text(16, 7.9, "마술사", 10.5, GREY)
    return p


def b2_now(mk, box):
    p = b2_base(mk, "#e0675a")
    p.text(33, 11.4, "10초마다: 북 2초 (식탁보가 빨개짐) → 확!", 12.5, RED, weight="bold")
    p.pawn(26, 4.62)
    p.pawn(38, 4.62)
    p.pawn(47, 4.95)
    p.text(47, 6.9, "접시 위면 무사", 11, GREY)
    p.arc((25.6, 5.6), (14.0, 1.4), 1.0, RED, 1.8, arrow="red")
    p.arc((37.6, 5.6), (14.6, 3.0), 1.4, RED, 1.8, dash="4 3", arrow="red")
    p.text(31, 9.3, "식탁보 위에 서 있던 사람 → 배식대로 날아감 → 웨이터부터", 11.5, RED)


def b2_easy(mk, box):
    p = b2_base(mk, None)
    p.text(16, 9.2, "짜잔!", 13, GOLD, weight="bold")
    p.poly([(16.5, 4.3), (13.6, 3.2), (13.6, 2.4), (16.5, 3.9)], GOLD, opacity=.8)
    for k in range(3):
        p.line([(18.2 + k * 1.6, 4.85 - k * .1), (20.4 + k * 1.6, 4.85 - k * .1)], GOLD, 1.4)
    p.pawn(26, 4.4, EASY_PAWN)
    p.pawn(38, 4.4, MID_PAWN)
    for z in (25.0, 27.0, 37.0, 39.0):
        p.sparkle(z, 4.75, GOLD, 5)
    p.text(33, 11.4, "식탁보만 빠지고 손님은 접시처럼 제자리", 12.5, GOLD, weight="bold")
    p.line([(20, 7.4), (49.5, 7.4)], GREEN, 2.4, arrow="green")
    p.text(34.5, 8.3, "북쪽으로 걸어감 33 m (약 13초)", 11.5, GREEN)
    p.text(38, 3.0, "식탁보 위에 있던 사람도 그대로", 10.5, ORANGE)


# ---------------------------------------------------------------------------------------------- 3 cloche lifts

def dome(p, z, base, color=SILVER, dash=None, opacity=1):
    pts = [(z + 2.2 * math.cos(math.radians(a)), base + 2.0 * math.sin(math.radians(a))) for a in range(0, 181, 15)]
    p.poly(pts, color, DARK, .8, opacity, dash)
    p.circle(z, base + 2.15, .18, color, DARK, .6, opacity)


def b3_base(mk, box):
    p = mk(39.5, 67, 3, 13.6, bottom=62)
    table(p, 39.5, 51.4, legs=False)
    p.text(44, 3.4, "식탁 4.4 m", 11, DARK)
    p.rect(56, 3, 67, 10.4, STONE, DARK, .8)
    p.text(61.5, 7.0, "왕의 단 10.4 m", 11, DARK)
    for z in (52.6, 54.8):
        p.line([(z, 13.6), (z, 7.0)], GREY, .8)
    p.rect(51.5, 10.3, 55.9, 10.45, SILVER, DARK, .6, opacity=.5, dash="3 2")
    dome(p, 53.7, 10.45, "#ffffff", dash="3 2", opacity=.6)
    p.rect(51.5, 4.4, 55.9, 4.55, SILVER, DARK, .8)
    dome(p, 53.7, 6.55)
    return p


def timeline(sh, box, parts, colour, note_text):
    px, py, pw, ph = box
    x, y, s = px + 14, py + ph - 50, (pw - 28) / 18.8
    for label, sec, kind in parts:
        w = sec * s
        sh.rect(x, y, w, 20, colour if kind == "win" else "#ddd5c7", "#ffffff", 1)
        if label:
            sh.text(x + w / 2, y + 15, label, 11.5, DARK, anchor="middle", weight="bold")
        x += w
    sh.text(px + 14, y + 38, note_text, 11.5, GREY)


def b3_now(mk, box):
    p = b3_base(mk, box)
    p.pawn(49.6, 4.4)
    p.line([(50.3, 4.95), (51.9, 4.95)], RED, 1.8, arrow="red")
    p.text(46.0, 7.6, "열린 3초 안에 타기", 11.5, RED)
    p.pawn(57.6, 10.4)
    p.text(61.5, 12.2, "위에서 2.6초 안에 내리기", 11.5, RED)
    parts = [("타기 3", 3, "win"), ("", .6, "move"), ("오름", 2.2, "move"), ("", .6, "move"), ("내림 2.6", 2.6, "win"),
             ("", .6, "move"), ("내려감", 2.2, "move"), ("", .6, "move")]
    timeline(p.sh, box, parts, "#f2c3bb", "한 바퀴 12.4초 — 열린 때를 놓치면 한 바퀴 더 (12.4초)")


def b3_easy(mk, box):
    p = b3_base(mk, box)
    p.lamp(50.6, 7.4)
    p.lamp(57.2, 12.6)
    p.bell(49.0, 8.9, 11)
    p.figure(63.2, 10.4, 3.0, "#c9b8a6")
    p.text(63.2, 13.75, "뚜껑 시종", 11, GOLD, weight="bold")
    p.pawn(49.6, 4.4, EASY_PAWN)
    p.line([(50.3, 4.95), (52.4, 4.95)], GREEN, 2, arrow="green")
    p.pawn(57.8, 10.4, EASY_PAWN)
    p.line([(56.2, 10.9), (59.2, 10.9)], GREEN, 2, arrow="green")
    p.text(44.6, 8.6, "초록 등 · 종 = 열림", 11.5, GREEN)
    p.text(44.6, 10.4, "뚜껑을 오래 들고 기다림", 11.5, GOLD, weight="bold")
    parts = [("타기 6", 6, "win"), ("", .6, "move"), ("오름", 2.2, "move"), ("", .6, "move"), ("내림 6", 6, "win"),
             ("", .6, "move"), ("내려감", 2.2, "move"), ("", .6, "move")]
    timeline(p.sh, box, parts, "#bfe3c6", "한 바퀴 18.8초 — 승강기 둘이 번갈아 열림")


# ---------------------------------------------------------------------------------------------- 4 waltz

Q1, Q2 = 6.58, 17.77


def queen(p, c, glow=False):
    p.poly([(c - 2.9, 0), (c + 2.9, 0), (c + 1.5, 5.2), (c + 1.0, 8.2), (c + 1.83, 10.4), (c - 1.83, 10.4), (c - 1.0, 8.2),
            (c - 1.5, 5.2)], "#efe6f5", DARK, .8)
    if glow:
        p.circle(c, 10.8, 1.5, GOLD, opacity=.22)
    p.rect(c - 1.0, 10.4, c + 1.0, 11.15, GOLD, DARK, .7)
    p.circle(c, 11.75, .55, "#efe6f5", DARK, .7)
    p.poly([(c - .45, 12.2), (c + .45, 12.2), (c + .5, 12.75), (c + .2, 12.5), (c, 12.85), (c - .2, 12.5), (c - .5, 12.75)],
           GOLD, DARK, .5)


def b4_base(mk):
    p = mk(-6, 32, 0, 15.4)
    ground(p, 4, 20.4)
    p.rect(-6, 0, 4, 10.4, STONE, DARK, .8)
    p.text(-1, 5.0, "왕의 단 · 회랑 10.4 m", 11, DARK)
    p.rect(20.4, 0, 32, 10.4, "#e9c9c3", DARK, .8)
    p.text(26.2, 5.0, "무대 단상 10.4 m", 11, DARK)
    p.text(12.2, .5, "무도장", 10.5, GREY)
    return p


def b4_now(mk, box):
    p = b4_base(mk)
    queen(p, Q1)
    queen(p, Q2)
    p.line([(Q1 - 2.4, 13.4), (Q1, 14.7), (Q1 + 2.4, 13.4)], RED, 1.8, arrow="red", curve=True)
    p.text(Q1 + 3.0, 14.4, "빙글빙글 — 한순간만 섬", 11.5, RED, anchor="start")
    p.text(4.4, 8.6, "0.75 m", 10.5, RED)
    p.text(20.0, 8.6, "0.8 m", 10.5, RED)
    p.pawn(Q1 - 1.1, 10.4)
    p.text(Q1 + 2.4, 11.0, "옷깃 잡기 키", 11, RED, anchor="start")
    p.pawn(12.2, 4.2, "#f6d5d0")
    p.line([(12.2, 3.9), (12.2, 1.6)], RED, 1.6, arrow="red")
    p.text(-1, 12.0, "한순간에 건너뛰어", 11, RED)
    p.text(-1, 11.1, "옷깃을 잡아야 함", 11, RED)
    p.text(26.2, 12.6, "놓치면 무도장으로 떨어짐", 11, RED)
    p.text(26.2, 11.6, "→ 회랑 체크포인트부터", 11, RED)


def b4_easy(mk, box):
    p = b4_base(mk)
    queen(p, Q1, glow=True)
    queen(p, Q2, glow=True)
    p.rect(3.9, 10.2, 4.95, 10.5, GOLD, DARK, .6)
    p.rect(19.45, 10.2, 20.5, 10.5, GOLD, DARK, .6)
    p.text(13, 14.6, "온 무도장이 2.5초씩 멈춤 (헤지테이션)", 12.5, GOLD, weight="bold")
    note(p, -1.5, 12.3, "금 발판이 틈을 덮음", GOLD, 4.4, 10.55, 11)
    p.text(12.2, 8.0, "옷깃이 감싸 안음", 11, GOLD)
    p.text(12.2, 7.1, "(잡기 키 없이)", 11, GOLD)
    p.pawn(1.4, 10.4, EASY_PAWN)
    p.line([(2.2, 10.95), (5.4, 10.95)], GREEN, 2, arrow="green")
    p.line([(8.6, 12.0), (12.2, 14.4), (15.8, 12.0)], GREEN, 2, dash="5 3", arrow="green", curve=True)
    p.text(12.2, 11.5, "실려 감 5초", 11, GREEN)
    p.pawn(Q2 + .5, 10.4, MID_PAWN)
    p.line([(18.9, 10.95), (23.2, 10.95)], GREEN, 2, arrow="green")
    p.text(26.6, 12.0, "멈추면 걸어 내림", 11, GREEN)
    p.text(26.6, 13.1, "타고 있던 사람도 여기서", 11, ORANGE)


# ---------------------------------------------------------------------------------------------- 5 timpani

def kettle(p, u, r, head, color=SILVER):
    low = 7.4 + (head - 7.4) * .25
    p.poly([(u - r, head), (u + r, head), (u + r * .55, low), (u - r * .55, low)], color, DARK, .8)
    p.line([(u - r * .4, low), (u - r * .4, 7.4)], DARK, 1)
    p.line([(u + r * .4, low), (u + r * .4, 7.4)], DARK, 1)
    p.rect(u - r, head - .08, u + r, head + .08, "#f6efe0", DARK, .6)


SMALL, BIG, LAND = 13.82, 18.6, 34.7


def b5_base(mk):
    p = mk(0, 47, 0, 16.5)
    p.rect(.95, 0, 20.95, 7.4, "#d9b99b", DARK, .8)
    p.text(6.5, 3.4, "무대 7.4 m", 11, DARK)
    p.rect(.95, 7.4, 12.08, 10.4, "#e9c9c3", DARK, .8)
    p.text(6.5, 8.5, "단상 10.4 m", 11, DARK)
    kettle(p, SMALL, 1.6, 10.4)
    kettle(p, BIG, 2.0, 11.4)
    p.rect(20.95, 0, 33, 1.6, "#cfc3b2")
    p.text(27, .5, "오케스트라 바닥", 10.5, GREY)
    p.rect(33, 0, 47, 7.4, "#eadfca", DARK, .8)
    p.text(41.5, 3.4, "뷔페 7.4 m", 11, DARK)
    p.rect(36.6, 7.4, 45, 7.9, CHOC, opacity=.35)
    p.rect(37.7, 7.9, 44.1, 10.7, CHOC, opacity=.3)
    p.rect(38.7, 10.7, 43.1, 13.6, CHOC, opacity=.25)
    p.figure(16.2, 7.4, 4.4, "#c9b8a6")
    return p


def b5_now(mk, box):
    p = b5_base(mk)
    p.pawn(12.6, 10.4)
    p.arc((12.6, 10.7), (16.9, 11.5), .9, RED, 1.8, arrow="red")
    p.line([(16.7, 11.2), (16.2, 8.4)], RED, 1.6, dash="3 2", arrow="red")
    p.arc((BIG, 11.7), (LAND, 7.6), 1.6, RED, 1.8, arrow="red")
    p.text(28, 15.6, "3.2초마다 쿵 — 쿵 — 뷔페", 12.5, RED, weight="bold")
    p.text(1.2, 15.4, "가장자리에 서면 큰 북", 11, RED, anchor="start")
    p.text(1.2, 14.5, "가장자리로 → 미끄러짐", 11, RED, anchor="start")
    p.text(1.2, 12.9, "밀려 떨어지면", 11, RED, anchor="start")
    p.text(1.2, 12.0, "단상에서 다음 박자", 11, RED, anchor="start")


def b5_easy(mk, box):
    p = b5_base(mk)
    p.line([(2.4, 11.0), (11.4, 11.0)], GREEN, 2, arrow="green")
    p.text(6.5, 11.6, "걸어서 작은 북에", 11, GREEN)
    for u in (12.6, SMALL, 15.0):
        p.arc((u, 10.7), (BIG, 11.6), .9, GREEN, 1.4, dash="4 2")
    p.line([(BIG, 13.0), (BIG, 11.8)], GREEN, 1.6, arrow="green")
    p.arc((BIG, 11.8), (LAND, 8.2), 1.6, GREEN, 2.2, arrow="green")
    p.ellipse(LAND, 7.8, 2.0, .55, CREAM, GOLD, 1.6)
    p.text(LAND + .6, 5.6, "생크림 쿠션", 11.5, GOLD, weight="bold")
    p.text(28, 15.6, "어디 서 있든 북 한가운데로, 쿠션 한가운데로", 12.5, GOLD, weight="bold")
    p.text(16.2, 6.4, "팀파니 연주자", 10.5, GOLD)


# ---------------------------------------------------------------------------------------------- 6 chocolate fountain

def fountain(p):
    p.rect(5.0, 7.4, 13.4, 7.9, CHOC, DARK, .6)
    for z0, z1, y0, y1 in ((5.9, 12.5, 7.9, 10.73), (6.9, 11.5, 10.73, 13.57), (7.9, 10.5, 13.57, 16.4)):
        p.rect(z0, y0, z1, y1, CHOC, DARK, .6)
        for k in range(4):
            y = y0 + .45 + k * .62
            p.line([(z0 + .3, y), (z0 + .9, y - .12)], "#a87451", 1)
            p.line([(z1 - .9, y - .12), (z1 - .3, y)], "#a87451", 1)
    p.rect(8.8, 16.4, 9.6, 17.0, CHOC, DARK, .6)


def b6_base(mk, ladder=True):
    p = mk(-9, 26, 6, 21.6)
    p.rect(3, 6, 17, 7.4, "#eadfca", DARK, .8)
    p.text(15.2, 6.5, "뷔페 7.4 m", 10.5, DARK)
    p.rect(-9, 19.4, 6, 20, STONE, DARK, .8)
    p.rect(5.6, 16, 6, 20, STONE, DARK, .6)
    p.text(-2, 20.5, "램프지기 다락 20 m", 11, DARK)
    if ladder:
        p.rect(6.0, 15.4, 6.35, 20, WOOD, DARK, .5)
        for k in range(8):
            p.line([(6.0, 15.7 + k * .55), (6.35, 15.7 + k * .55)], DARK, .6)
    fountain(p)
    return p


def b6_now(mk, box):
    p = b6_base(mk)
    for z, y0, y1 in ((12.8, 8.1, 10.5), (11.8, 10.9, 13.35), (10.8, 13.75, 16.2)):
        p.line([(z, y0), (z, y1)], RED, 2.2, arrow="red")
    p.text(14.2, 12.4, "초콜릿을 거슬러", 11.5, RED, anchor="start")
    p.text(14.2, 11.4, "세 번 기어오름 (단마다 2.8 m,", 11.5, RED, anchor="start")
    p.text(14.2, 10.4, "룩은 스테미나의 62 %)", 11.5, RED, anchor="start")
    p.arc((8.2, 17.1), (6.6, 16.6), .35, RED, 1.8, arrow="red")
    p.line([(6.8, 16.8), (6.8, 19.6)], RED, 1.8, dash="3 2", arrow="red")
    p.text(-1.5, 17.6, "꼭대기에서 1.6 m 뛰어", 11.5, RED)
    p.text(-1.5, 16.6, "사다리 4.6 m 올라 다락", 11.5, RED)


def wafers(p, pts, back=()):
    for i in range(len(pts) - 1):
        (u0, v0), (u1, v1) = pts[i], pts[i + 1]
        n = max(2, int(abs(u1 - u0) / .9))
        for k in range(n):
            a, b = k / n, (k + .78) / n
            ua, va = u0 + (u1 - u0) * a, v0 + (v1 - v0) * a
            ub = u0 + (u1 - u0) * b
            p.rect(min(ua, ub), va - .16, max(ua, ub), va + .1, "#d9a35a", DARK, .5, opacity=.45 if i in back else 1)


def b6_easy(mk, box):
    p = b6_base(mk, ladder=False)
    spiral = [(13.4, 7.9), (5.2, 10.73), (12.0, 12.15), (6.4, 13.57), (11.0, 15.0), (7.3, 16.4)]
    wafers(p, spiral, back={2, 4})
    sugar = [(7.3, 16.4), (11.4, 17.3), (7.0, 18.2), (11.4, 19.1), (6.1, 20.0)]
    for i in range(len(sugar) - 1):
        p.line([sugar[i], sugar[i + 1]], "#8fc7e6", 3.4, dash="5 3" if i % 2 else None)
    p.line([(13.9, 7.4), (13.4, 8.05), (5.4, 10.95)], GREEN, 1.8, arrow="green")
    p.line([(6.4, 20.0), (3.6, 20.45)], GREEN, 2.2, arrow="green")
    p.text(13.4, 15.4, "웨이퍼 나선 계단", 12, GOLD, anchor="start", weight="bold")
    p.text(13.4, 14.4, "1단 반 바퀴 · 2 · 3단 한 바퀴", 11, GOLD, anchor="start")
    p.text(13.4, 13.5, "기울기 9 ~ 13°, 약 45 m", 11, GOLD, anchor="start")
    p.text(12.6, 19.6, "설탕 공예 나선 → 다락 (약 16 m)", 11.5, "#2f7fa8", anchor="start")
    p.figure(15.6, 7.4, 4.2, "#ffffff")
    p.rect(15.25, 11.6, 15.95, 12.2, "#ffffff", DARK, .7)
    p.text(18.3, 9.0, "파티시에", 11, GOLD, anchor="start", weight="bold")
    p.pawn(14.3, 7.4, EASY_PAWN)
    p.pawn(11.65, 11.4, MID_PAWN)
    p.line([(11.95, 11.75), (12.25, 12.05)], ORANGE, 1.6, arrow="orange")
    p.text(-1.5, 11.6, "벽을 오르던 사람 →", 11, ORANGE)
    p.text(-1.5, 10.7, "옆 웨이퍼에 올라섬", 11, ORANGE)


# ---------------------------------------------------------------------------------------------- 7 chandeliers

ROPES = [(10.53, 25.53, 6.5), (19.68, 25.03, 6.5), (28.64, 24.53, 6.5)]
BEAMS = [(15.1, 19.5), (24.16, 19.0)]


def rope(p, k, ang, drop=0.0, dish=False):
    z, y, L = ROPES[k]
    ez, ey = z + L * math.sin(math.radians(ang)), y - L * math.cos(math.radians(ang)) - drop
    p.line([(z, y), (ez, ey + .2)], GREY, 1.2)
    p.ellipse(ez, ey, 1.0, .28, "none", GOLD, 1.8)
    for d in (-.6, 0, .6):
        p.line([(ez + d, ey + .1), (ez + d, ey + .55)], "#e8c66a", 1.4)
    if dish:
        p.ellipse(ez, ey - .05, 1.3, .2, GOLD, DARK, .7)
    return ez, ey


def b7_base(mk):
    p = mk(1.5, 31.5, 15.2, 26.6)
    p.line([(1.5, 25.9), (31.5, 25.9)], GREY, 2)
    p.rect(1.5, 19.4, 6, 20, STONE, DARK, .8)
    p.rect(5.6, 15.2, 6, 20, STONE, DARK, .6)
    p.text(3.3, 18.6, "다락", 11, DARK)
    for z, top in BEAMS:
        p.rect(z - .4, top - .3, z + .4, top, WOOD, DARK, .6)
        p.line([(z - .3, top), (z - .3, top + .45)], "#e8c66a", 1.4)
    p.text(BEAMS[0][0], BEAMS[0][1] - 1.1, "촛대 들보", 10, GREY)
    for k in range(3):
        z, y, L = ROPES[k]
        pts = [(z + L * math.sin(math.radians(a)), y - L * math.cos(math.radians(a))) for a in range(-40, 41, 8)]
        p.line(pts, LIGHT, 1, dash="3 3")
    return p


def b7_now(mk, box):
    p = b7_base(mk)
    e0 = rope(p, 0, -40)
    e1 = rope(p, 1, 40)
    rope(p, 2, -40)
    p.pawn(e0[0], e0[1] - .3, hang=True)
    p.text(14.6, 24.7, "매달려(잡기) 흔들림 끝에서 옮겨 잡기 × 5", 12, RED, weight="bold")
    p.text(14.6, 23.6, "흔들림 40° · 한 번 2.5초", 11, GREY)
    p.line([(e1[0], e1[1] - .6), (e1[0], 16.0)], RED, 1.6, dash="3 2", arrow="red")
    p.text(e1[0] - .6, 16.4, "둘 중 하나는 풀린 줄 → 떨어짐", 11, RED, anchor="end")


def b7_easy(mk, box):
    p = b7_base(mk)
    e0 = rope(p, 0, -40, drop=.55, dish=True)
    e1 = rope(p, 1, 40, drop=.55, dish=True)
    rope(p, 2, -40, drop=.55, dish=True)
    p.figure(2.8, 20, 2.0, "#c9b8a6")
    p.line([(3.1, 21.3), (e0[0] - .9, e0[1] + .5)], DARK, 1.2)
    p.figure(BEAMS[1][0] + .1, BEAMS[1][1], 1.9, "#c9b8a6")
    p.line([(BEAMS[1][0] - .2, BEAMS[1][1] + 1.3), (e1[0] - .4, e1[1] + .55)], DARK, 1.2)
    p.pawn(e0[0] + .2, e0[1] + .15, EASY_PAWN)
    p.line([(3.9, 20.4), (e0[0] - .6, 20.4)], GREEN, 2, arrow="green")
    p.line([(e0[0] + .9, 20.9), (10.5, 23.2), (14.2, 20.5)], GREEN, 2, dash="5 3", arrow="green", curve=True)
    p.text(14.6, 24.7, "램프지기가 끝에서 2.5초씩 잡아 줌 · 모든 고리 걸림", 12, GOLD, weight="bold")
    p.text(9.2, 18.0, "받침 = 다락 높이", 11, GOLD)
    p.text(19.9, 18.0, "0.5 m 내려 딛기", 11, GREEN)
    p.pawn(e1[0], e1[1] - .3, MID_PAWN, hang=True)
    p.line([(e1[0] + .45, 16.9), (BEAMS[1][0] - .2, BEAMS[1][1] + .15)], ORANGE, 1.6, arrow="orange")
    p.text(28.4, 16.2, "매달린 사람 → 발 내림", 11, ORANGE)


# ---------------------------------------------------------------------------------------------- the sheet

CARDS = [
    ("①", "접시 오르는 구간", "웨이터 행렬", b1_now, b1_easy, [
        ("쉬운 판", "웨이터들이 손님을 식탁까지 모셔 간다", GREEN),
        ("누가", "웨이터 넷 — 서빙 종이 울리면 행렬이 '걷다 서다'로 바뀜:", GOLD),
        ("", "7.25 m 걷고 2.5초 서기. 설 때 한 명은 카운터 앞(쟁반 = 카운터", ""),
        ("", "높이), 한 명은 식탁 옆에서 쟁반을 식탁 높이(4.4 m)로 들어 올림", ""),
        ("하는 것", "카운터에서 걸어서 쟁반에 → 실려 감 → 걸어서 식탁으로 (틈 0.3 m)", GREEN),
        ("코스 중이던 사람", "쟁반 위 → 그대로 실려 가 내림 · 접시 탑 꼭대기 →", ORANGE),
        ("", "들어 올린 쟁반이나 식탁으로 내려섬 · 카운터 → 다음 멈춤에 탐", ""),
        ("열릴 때", "경고 5초 동안 행렬이 다음 멈춤 자리까지 걸어가 서고 종이 '딩'", GREY),
        ("시간", "기다림 길어야 5.8초 + 실려 가기 약 12초", GREY),
    ]),
    ("②", "식탁보 빼는 구간", "마술사의 식탁보 마술", b2_now, b2_easy, [
        ("쉬운 판", "마술이 완벽하게 성공한다 — 식탁보만 빠지고 손님은 제자리", GREEN),
        ("누가", "마술사 — 10초마다 '북 2초 → 확!'은 그대로. 빠지는 순간 손님 발밑에", GOLD),
        ("", "금가루가 반짝, 접시처럼 그 자리에 남음. 마술사 '짜잔' 인사, 박수", ""),
        ("하는 것", "식탁 위를 북쪽으로 33 m 걸어감. 북이 울려도 그냥 걸음", GREEN),
        ("코스 중이던 사람", "식탁보 위 · 접시 위 어디서든 그대로 걸어감 ·", ORANGE),
        ("", "막 날아가던 사람은 배식대에 내려앉아 웨이터(쉬운 판)부터", ""),
        ("열릴 때", "경고 5초 동안 마술사가 지팡이로 식탁보에 금가루를 뿌림", GREY),
        ("생각한 다른 안", "식탁보 썰매(북쪽으로 천천히 당겨 실어 감) — '접시는", GREY),
        ("", "그대로 남는' 마술의 그림이 흐트러져서 뺌", ""),
    ]),
    ("③", "은 뚜껑 승강기", "식탁 끝 → 왕의 단", b3_now, b3_easy, [
        ("쉬운 판", "뚜껑 시종이 은 뚜껑을 오래 들고 손님을 기다려 준다", GREEN),
        ("누가", "뚜껑 시종 — 승강기는 그대로 오르내리고 열려 있는 때만 길어짐:", GOLD),
        ("", "식탁에서 3 → 6초, 단 위에서 2.6 → 6초. 열린 동안 초록 등과 종", ""),
        ("하는 것", "초록 등이 켜지면 걸어 들어가 서 있다가 위에서 걸어 나옴", GREEN),
        ("코스 중이던 사람", "뚜껑 안 → 그대로 올라감 (위에서 6초 열림) ·", ORANGE),
        ("", "식탁 끝에서 기다리던 사람 → 다음 열림에 탐", ""),
        ("열릴 때", "경고 5초 동안 승강기 옆 등이 초록으로 바뀜", GREY),
        ("없애는 것", "지금 쉬운 길의 '단 위에 세워 둔 승강기'와 식탁 건널판", GREY),
    ]),
    ("④", "왈츠 구간", "여왕의 어깨를 타고 무대 단상으로", b4_now, b4_easy, [
        ("쉬운 판", "악단이 손님을 태울 때마다 왈츠를 한 박자 멈춰 준다", GREEN),
        ("누가", "악단과 여왕들 — 여왕이 단 앞 · 단상 앞에 설 때 온 무도장이 2.5초", GOLD),
        ("", "멈춤(헤지테이션 스텝). 멈추면 금 발판이 내려와 틈을 덮고,", ""),
        ("", "여왕의 금 옷깃이 올라탄 손님을 감싸 안음 (잡기 키 없이)", ""),
        ("하는 것", "초록 등 → 금 발판을 걸어 어깨로 → 서 있으면 5초 실려 감 →", GREEN),
        ("", "단상 앞에서 멈추면 금 발판을 걸어 단상으로", ""),
        ("코스 중이던 사람", "여왕 위 → 옷깃이 안아 주고 단상 앞에서 내림 ·", ORANGE),
        ("", "무도장에 떨어진 사람 → 지금처럼 회랑 체크포인트에서", ""),
        ("열릴 때", "경고 5초 동안 음악이 느린 왈츠로 바뀌고 금 발판이 내려올 채비", GREY),
        ("시간", "기다림 길어야 약 9초 + 실려 가기 약 8초", GREY),
    ]),
    ("⑤", "팀파니", "작은 북 → 큰 북 → 뷔페", b5_now, b5_easy, [
        ("쉬운 판", "팀파니 연주자가 손님을 받아 준다", GREEN),
        ("누가", "팀파니 연주자 — 3.2초마다 '쿵 · 쿵'은 그대로. 어디 서 있든", GOLD),
        ("", "큰 북 한가운데로, 큰 북에서는 뷔페의 생크림 쿠션 한가운데로", ""),
        ("하는 것", "단상을 걸어 작은 북에 올라 서 있기만 (쿵 — 쿵 — 뷔페)", GREEN),
        ("", "원래도 손이 거의 안 가는 비트 — 쉬운 판은 '받아 주기'만 더함", ""),
        ("코스 중이던 사람", "북 위 · 날아가던 중 → 그대로 · 오케스트라 바닥 →", ORANGE),
        ("", "지금처럼 단상으로 돌아와 다음 박자에", ""),
        ("열릴 때", "경고 5초 동안 파티시에가 착지 자리에 생크림 쿠션을 짜 올림", GREY),
        ("없애는 것", "지금 쉬운 길의 서쪽 벽 뷔페 건널판과 무대 계단", GREY),
    ]),
    ("⑥", "초콜릿 분수", "뷔페 → 램프지기 다락 20 m", b6_now, b6_easy, [
        ("쉬운 판", "파티시에가 분수에 웨이퍼를 꽂아 나선 계단을 만든다", GREEN),
        ("누가", "파티시에 — 초콜릿 속에서 웨이퍼가 밀려 나와 분수를 감아 돎:", GOLD),
        ("", "1단 반 바퀴 · 2단 한 바퀴 · 3단 한 바퀴 (9 ~ 13°), 꼭대기 위로", ""),
        ("", "설탕 공예 나선이 다락까지 (설탕 유리 난간). 초콜릿은 계속 흐름", ""),
        ("하는 것", "뷔페에서 분수를 빙글빙글 돌며 걸어 오름 (약 60 m, 25초)", GREEN),
        ("코스 중이던 사람", "벽을 오르던 사람 → 옆 웨이퍼에 올라서거나 그대로 오름 ·", ORANGE),
        ("", "꼭대기 → 설탕 나선으로 · 사다리 위 → 그대로 다락", ""),
        ("열릴 때", "경고 5초 동안 웨이퍼가 초콜릿 속에서 조금씩 밀려 나옴", GREY),
        ("다른 안", "램프지기 도르래 바구니 (뷔페 → 다락) — 쉽지만 ③과 같은 승강기", GREY),
    ]),
    ("⑦", "샹들리에", "다락 → 대형 샹들리에 → 발코니", b7_now, b7_easy, [
        ("쉬운 판", "램프지기들이 샹들리에를 손님이 올라설 수 있게 매어 준다", GREEN),
        ("누가", "램프지기 — 풀린 샹들리에까지 감아 올려 모든 고리를 걸고,", GOLD),
        ("", "0.55 m 내려 달아 한가운데 금 받침이 다락 · 들보 높이에 오게 함.", ""),
        ("", "흔들림 양 끝에서 갈고리 장대로 2.5초씩 잡았다 놓음", ""),
        ("하는 것", "멈춘 샹들리에 받침에 걸어 올라 → 실려 감 → 다음 받침이나 들보로", GREEN),
        ("", "걸어 내림 (0.5 m) — 다섯 번, 대형 샹들리에에서 한숨 돌림", ""),
        ("코스 중이던 사람", "매달려 있던 사람 → 끝에서 멈출 때 들보 · 받침에 발을 내림 ·", ORANGE),
        ("", "들보 위 → 다음 샹들리에가 와서 멈추면 걸어 탐", ""),
        ("열릴 때", "경고 5초 동안 떨어진 샹들리에가 감겨 올라오고 램프지기가 나옴", GREY),
        ("시간", "옮겨 타기 다섯 번 × 5초 + 걷기 ≈ 40초", GREY),
    ]),
]

ROUTE = ["① 쟁반에 실려", "② 식탁 위를 걸어", "③ 뚜껑 승강기", "④ 여왕 어깨에 실려", "⑤ 북이 던져 줌",
         "⑥ 웨이퍼 나선", "⑦ 샹들리에 받침", "발코니"]


def header(sh):
    sh.text(28, 46, "대연회장 — 쉬운 길을 비트마다 (R1050 기획안)", 28, DARK, weight="bold")
    sh.text(28, 78, "테마: 시종들이 손님을 모신다. 장치는 보통 판처럼 돌아가고, 그 비트에 있던 사람들 — 웨이터 · 마술사 · 뚜껑 시종 ·", 15.5, DARK)
    sh.text(28, 100, "악단 · 팀파니 연주자 · 파티시에 · 램프지기 — 이 손님을 태워 주고 받아 준다. 다리를 새로 놓지 않는다.", 15.5, DARK)
    sh.text(28, 124, "점프 · 벽타기 · 잡기 · 박자 맞추기 없이 걷고 서 있기만 · 코스를 돌던 사람은 그 자리에서 바로 쉬운 판으로 · 체크포인트는 보통 판과 같음", 14, GREY)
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
    sh.rich(28, 194, [("걷기만으로 약 2분 40초", GREEN, "bold"),
                      ("  (보통 판 설계 예산 2분 40초 · 지금 쉬운 길은 왕의 계단으로 질러가 약 1분 — 질러가는 길은 없앰, 물음 1)", GREY, "normal")], 14)
    legend(sh, 28, 220)


def footer(sh, y):
    sh.text(28, y + 22, "없애는 것: 지금 쉬운 길의 다리와 계단 전부 — 카운터 · 식탁 건널판, 단 위에 세워 둔 승강기, 왕의 계단(단 → 발코니),", 14, DARK)
    sh.text(28, y + 44, "뷔페 건널판, 무대 계단, 다락 디딤판, 램프지기 보도. 체크포인트도 원래 자리로 (지금은 쉬운 길이 열리면 2 ~ 10번이 왕의 계단 밑으로 옮겨 감).", 14, DARK)
    sh.text(28, y + 70, "움직임은 지금처럼 공유 시계로만 정함 — 손님이 있든 없든 같은 박자로 서고 감 (온라인에서 따로 보낼 것 없음).", 14, GREY)
    sh.text(28, y + 92, "그림은 옆에서 본 개념도이고 숫자는 손계산이다. 아직 아무도 달려 보지 않았다.", 14, GREY)


def main(out):
    head, gap, foot = 232, 14, 112
    probe = Sheet(W, 100)
    heights = []
    for c in CARDS:
        y1 = card(probe, 0, *c)
        heights.append(y1)
    sh = Sheet(W, int(head + sum(heights) + gap * len(CARDS) + foot))
    header(sh)
    y = head
    for c in CARDS:
        y = card(sh, y, *c) + gap
    footer(sh, y)
    sh.save(out)
    print("cards at", [head + sum(heights[:i]) + gap * i for i in range(len(CARDS))], "height", sh.h)


if __name__ == "__main__":
    main(sys.argv[1])

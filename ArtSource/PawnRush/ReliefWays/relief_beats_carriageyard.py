"""R1050 per-beat easy way, the royal carriage yard: one card a beat, now and easy side by side.

Numbers read from Docs/PawnRush/ROYAL_CARRIAGE_YARD.md §2, §3, §15, §17, §18, Docs/PawnRush/PAWN_RUSH_RELIEF_WAYS.md §5
and VerticalWaterwheel.cs on 2026-12-09 (map z: the warehouse after R662, exit z 181); the sketches are schematic
(plans, a front view, side views), not measured in Unity.
Usage: python3 -I relief_beats_carriageyard.py <out.svg>
"""
import math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from relief_kit import *   # noqa: E402,F403

EASY_PAWN, MID_PAWN, HIT_PAWN = "#dff0e2", "#fde4c8", "#f6d5d0"
PAVE, POOL, OAK, BELT = "#efe6d2", "#a9cfe8", "#b98a57", "#6d6a64"
GRANARY, AWNING, CARGO, CARGO2 = "#dccfb4", "#3f6fa8", "#c9a978", "#a98a5c"
CART_G, CART_B, HORSE = "#5f8f5a", "#4f6f9f", "#8b6a4a"
MARBLE, TIMBER, CHEST = "#e6e2da", "#8b5a2b", "#5a4a3c"


def plan_pawn(p, u, v, color="#ffffff", r=4.2):
    x, y = p.P(u, v)
    p.sh.circle(x, y, r, color, DARK, 1.1)


def icon(p, u, v, label, dy=-9, color="#6b8f4e", lc=GOLD, anchor="middle"):
    """A person of the place seen from above: a fixed-size dot with a gold ring and a name."""
    x, y = p.P(u, v)
    p.sh.circle(x, y, 5.5, color, GOLD, 1.8)
    if label:
        p.sh.text(x, y + dy, label, 10.5, lc, anchor, "bold")


def rot_rect(p, cu, cv, length, width, ang, fill, stroke=DARK, sw=.8, opacity=1):
    """A box centred at (cu, cv), `length` along heading `ang` (degrees from +u toward +v)."""
    a = math.radians(ang)
    du, dv = math.cos(a), math.sin(a)
    nu, nv = -dv, du
    hl, hw = length / 2, width / 2
    pts = [(cu + du * sl * hl + nu * sw_ * hw, cv + dv * sl * hl + nv * sw_ * hw) for sl, sw_ in ((1, 1), (1, -1), (-1, -1), (-1, 1))]
    p.poly(pts, fill, stroke, sw, opacity)


def cart(p, u, v, ang, body=CART_G, stripe=0.0):
    """A horse-drawn cart seen from above (6.95 x 2.3 m: 4.2 m cart behind two horses), heading `ang`;
    stripe > 0 lays its red charge lane that many metres ahead."""
    a = math.radians(ang)
    du, dv = math.cos(a), math.sin(a)
    if stripe:
        nu, nv = -dv, du
        s0u, s0v = u, v
        s1u, s1v = u + du * stripe, v + dv * stripe
        p.poly([(s0u + nu * 1.4, s0v + nv * 1.4), (s1u + nu * 1.4, s1v + nv * 1.4), (s1u - nu * 1.4, s1v - nv * 1.4),
                (s0u - nu * 1.4, s0v - nv * 1.4)], RED, opacity=.22)
    rot_rect(p, u - du * 1.375, v - dv * 1.375, 4.2, 2.3, ang, body)
    rot_rect(p, u + du * 2.1, v + dv * 2.1, 2.6, 1.9, ang, HORSE)


# ---------------------------------------------------------------------------------------------- 1 cart yard (plan, z to the right)

def c1_base(mk):
    p = mk(-1, 53, -23, 23)
    p.rect(-1, -6, 1.4, 6, PAVE, DARK, .5)
    p.rect(1.4, -23, 2.0, -3, "#8b8378")
    p.rect(1.4, 3, 2.0, 23, "#8b8378")
    p.rect(2, -22, 50, 22, PAVE, DARK, .8)
    for s in (-1, 1):
        p.rect(2.6, s * 19, 47.6, s * 22, GRANARY, DARK, .6)
        p.rect(2.6, s * 18.3, 47.6, s * 19, AWNING, opacity=.8)
    p.rect(50, -10, 53, 10, PAVE, DARK, .6)
    p.rect(50, -23, 53, -10, POOL)
    p.rect(50, 10, 53, 23, POOL)
    p.text(25, 20.0, "곳간 (못 오름)", 9, DARK)
    p.text(51.5, -12.6, "CP1", 9, DARK)
    return p


def c1_now(mk, box):
    p = c1_base(mk)
    cart(p, 15, -8, 25, CART_G, stripe=16)
    cart(p, 27, 6, -65, CART_B)
    cart(p, 37, -11, 75, CART_B, stripe=12)
    cart(p, 41, 9, 170, CART_G)
    cart(p, 20, 12.5, 100, CART_G)
    plan_pawn(p, 10, 0)
    plan_pawn(p, 30, -3)
    plan_pawn(p, 44, 2.5, HIT_PAWN)
    p.text(-21, 13, "말 둘이 끄는 마차 5대", 11.5, RED, weight="bold")
    p.text(-21, 8.6, "마당 어디로든 돌진", 11, RED)
    p.text(-21, 4.4, "바닥 빨간 띠 = 돌진 길", 11, RED)


def c1_easy(mk, box):
    p = c1_base(mk)
    cart(p, 15, -11, 15, CART_G, stripe=15)
    cart(p, 33, -9, 160, CART_B)
    cart(p, 42, -14, 60, CART_B)
    cart(p, 19, 11, -20, CART_G)
    cart(p, 37, 12, 115, CART_G, stripe=9)
    gaps = (12, 24, 36)
    for s in (-1, 1):
        zs = [z for z in range(4, 49, 4)]
        for z0, z1 in zip(zs, zs[1:]):
            if z0 in gaps or z1 in gaps:
                continue
            p.line([(z0, s * 2.2), (z1, s * 2.2)], GOLD, 1.6)
        for z in zs:
            if z not in gaps:
                x, y = p.P(z, s * 2.2)
                p.sh.circle(x, y, 2.2, GOLD, DARK, .6)
    p.line([(-.5, 0), (52.5, 0)], GREEN, 2.6, arrow="green")
    plan_pawn(p, 4.5, 0, EASY_PAWN)
    plan_pawn(p, 24, -7.5, MID_PAWN)
    p.line([(24, -6.6), (24, -2.0)], ORANGE, 1.6, arrow="orange")
    icon(p, 3.2, 5.4, "마부장", dy=-9)
    p.text(75, 13, "마부장이 가운데에", 11, GOLD, weight="bold")
    p.text(75, 9.0, "폭 4 m 밧줄 길을 침", 11, GOLD, weight="bold")
    p.text(75, 5.0, "마차는 양쪽 반에서만", 11, GOLD, weight="bold")
    p.text(75, -6.0, "밧줄 길을", 11, GREEN)
    p.text(75, -10.0, "곧장 걸어 건넘", 11, GREEN)
    p.line([(-8.5, -8.2), (22.6, -7.6)], ORANGE, .9, opacity=.7)
    p.text(-21, -6.0, "8 m마다 트인 곳으로", 10.5, ORANGE)
    p.text(-21, -10.0, "밧줄 길에 들어감", 10.5, ORANGE)


# ---------------------------------------------------------------------------------------------- 2 giant waterwheel (plan, z to the right)

def c2_base(mk):
    p = mk(55, 77, -11, 11)
    p.rect(55, -10, 58, 10, PAVE, DARK, .6)
    p.rect(74, -10, 77, 10, PAVE, DARK, .6)
    p.rect(58, -10, 74, 10, POOL)
    for lo, hi in ((3.0, 6.2), (-6.2, -3.0)):
        p.rect(58, lo, 64.3, hi, OAK, DARK, .7)
        p.rect(67.7, lo, 74, hi, OAK, DARK, .7)
    p.text(56.5, -8.6, "CP1", 9, DARK)
    p.text(75.5, -8.6, "CP2", 9, DARK)
    return p


def wheel_band(p, stopped=False):
    col = "#7a5a3a" if not stopped else "#9b8a70"
    p.rect(64.3, -9.4, 67.7, 9.4, "#d8c4a8", col, 1.4, opacity=.55)
    for x in range(-9, 10, 2):
        p.line([(64.3, x), (67.7, x)], col, .8, opacity=.7)
    p.line([(64.0, 0), (68.0, 0)], DARK, 3)
    p.text(66, -10.6, "물레방아 (지름 18 m)", 9.5, GREY)


def c2_now(mk, box):
    p = c2_base(mk)
    wheel_band(p)
    for v in (4.6, -4.6):
        p.arc((63.4, v), (68.8, v), .5, RED, 1.8, arrow="red")
    plan_pawn(p, 61.6, -4.6)
    plan_pawn(p, 70.5, 4.6)
    p.text(43.5, 6.4, "길이 3.4 m 끊김 —", 11.5, RED, weight="bold")
    p.text(43.5, 3.6, "바퀴살 사이로", 11, RED)
    p.text(43.5, 1.0, "질주 점프 + 다이빙", 11, RED)
    p.text(43.5, -2.6, "한 길에 4초마다", 11, RED)
    p.text(43.5, -5.2, "1.5초 열림", 11, RED)


def c2_easy(mk, box):
    p = c2_base(mk)
    wheel_band(p, True)
    for lo, hi in ((3.0, 6.2), (-6.2, -3.0)):
        p.rect(64.3, lo + .1, 67.7, hi - .1, GOLD, DARK, .7)
    for v in (4.6, -4.6):
        p.line([(55.3, v), (76.7, v)], GREEN, 2.4, arrow="green")
    x, y = p.P(66, 7.6)
    p.sh.rect(x - 15, y - 9, 30, 15, "#ffffff", GOLD, 1.2, rx=3)
    p.sh.text(x, y + 2.5, "멈춤", 10, GOLD, "middle", "bold")
    p.line([(60.5, 10.6), (70.5, 10.6)], "#5d8fb3", 2.2, arrow="dark", dash="5 3")
    p.text(71.2, 10.3, "물은 옆 물길로", 9.5, "#3c86b0", anchor="start")
    icon(p, 58.8, 10.6, "방아지기", dy=-9)
    plan_pawn(p, 56.2, 4.6, EASY_PAWN)
    plan_pawn(p, 62.6, -4.6, MID_PAWN)
    p.text(89, 6.4, "방아지기가 물을", 11, GOLD, weight="bold")
    p.text(89, 3.6, "옆 물길로 돌려", 11, GOLD, weight="bold")
    p.text(89, 0.8, "바퀴를 세움 —", 11, GOLD, weight="bold")
    p.text(89, -2.6, "접혀 있던 디딤판이", 11, GOLD, weight="bold")
    p.text(89, -5.4, "사슬로 내려옴", 11, GOLD, weight="bold")


# ---------------------------------------------------------------------------------------------- 3 conveyor (front view, looking north)

BOXES = [(-19.6, 2.4), (-15.0, 1.2), (-10.6, 2.4), (-6.0, 1.2), (-1.4, 1.2), (3.2, 2.4), (7.8, 1.2), (12.4, 2.4), (17.0, 1.2), (21.2, 1.2)]


def c3_base(mk):
    p = mk(-16, 16, -.8, 7.2)
    p.rect(-24.5, -.8, 24.5, 0, PAVE, DARK, .6)
    for s in (-1, 1):
        p.rect(s * 23.5, 0, s * 24.5, 2.6, GRANARY, DARK, .6)
    p.text(-15.0, -.5, "← 입고", 9.5, GREY)
    p.text(15.0, -.5, "분류 →", 9.5, GREY)
    return p


def box_at(p, x, h, base=.45, ang=0.0, color=None):
    a = math.radians(ang)
    du, dv = math.cos(a), math.sin(a)
    nu, nv = -dv, du
    pts = [(x - du * .8, base - dv * .8), (x + du * .8, base + dv * .8),
           (x + du * .8 + nu * h, base + dv * .8 + nv * h), (x - du * .8 + nu * h, base - dv * .8 + nv * h)]
    p.poly(pts, color or (CARGO if h < 2 else CARGO2), DARK, .7)


def c3_now(mk, box):
    p = c3_base(mk)
    p.rect(-23.5, 0, 23.5, .45, BELT, DARK, .6)
    for x, h in BOXES:
        if x not in (-1.4,):
            box_at(p, x, h)
    for x in (-17.3, -3.7, 10.1):
        p.line([(x - 1.0, 3.3), (x + 1.0, 3.3)], RED, 1.4, arrow="red")
    p.pawn(1.0, .45, EASY_PAWN)
    p.text(0, 6.3, "벨트 0.45 m · 짐(1.2 / 2.4 m)이 3.6 m/s로 동쪽으로 — 짐 사이로 뛰어올라 건넘", 11.5, RED)
    p.text(0, 5.1, "짐 앞면에 맞으면 넘어짐", 11, RED)


ARCH = [(-23.5, 0), (-8.0, 0), (-2.6, 2.8), (2.6, 2.8), (8.0, 0), (23.5, 0)]


def arch_y(x):
    for (x0, y0), (x1, y1) in zip(ARCH, ARCH[1:]):
        if x0 <= x <= x1:
            return y0 + (y1 - y0) * (x - x0) / (x1 - x0), math.degrees(math.atan2(y1 - y0, x1 - x0))
    return 0, 0


def c3_easy(mk, box):
    p = c3_base(mk)
    belt = [(x, y + .225) for x, y in ARCH]
    p.line(belt, BELT, .45 * p.sc)
    for x in (-5.3, -2.6, 2.6, 5.3):
        y, _ = arch_y(x)
        p.rect(x - .12, 0, x + .12, y, TIMBER)
    for x, h in BOXES:
        y, a = arch_y(x)
        box_at(p, x, h, base=y + .45, ang=a)
    p.rect(-2.0, 0, 2.0, 2.65, "none", GREEN, 1.4, dash="4 3")
    p.pawn(0, 0, EASY_PAWN, size=int(1.75 * p.sc / .9))
    for x in (-12.8, 10.1):
        p.figure(x, 0, 1.9, "#6b8f4e", label="짐꾼", label_color=GOLD)
    p.text(0, 6.3, "짐꾼들이 벨트 가운데 16 m를 아치(짐 다리)로 들어 올림 — 짐은 같은 빠르기로 그 위를 넘어감", 11.5, GOLD, weight="bold")
    p.text(-10.2, 4.9, "밑으로 걸어 지나감", 11, GREEN)
    p.line([(-8.4, 3.75), (-1.7, 2.0)], GREEN, .9, opacity=.8)
    p.text(-10.2, 4.15, "폭 4 m · 머리 위 2.8 m", 10.5, GREEN)


# ---------------------------------------------------------------------------------------------- 4 stack rows (plan of one row)

def slot_x(k, s):
    return s * (1.1 + 2.2 * k)


def c4_base(mk):
    p = mk(-24, 24, -4.4, 6.0)
    p.rect(-23.5, -4.4, 23.5, 4.4, PAVE, DARK, .6)
    for s in (-1, 1):
        p.rect(s * 19.8, -.9, s * 23.5, .9, CARGO2, DARK, .6)
    return p


def stack(p, x, color=CARGO, outline=DARK, sw=.7):
    p.rect(x - 1.0, -.9, x + 1.0, .9, color, outline, sw)


def c4_now(mk, box):
    p = c4_base(mk)
    for s in (-1, 1):
        for k in range(9):
            if k == 3:
                p.rect(slot_x(k, s) - 1.1, -.9, slot_x(k, s) + 1.1, .9, "#bfe3c6")
            else:
                stack(p, slot_x(k, s), outline=RED if k == 4 else DARK, sw=1.8 if k == 4 else .7)
        p.line([(slot_x(4, s), 1.6), (slot_x(3, s) + s * .4, 1.6)], RED, 1.3, arrow="red")
    plan_pawn(p, slot_x(3, 1), -2.6)
    p.line([(slot_x(3, 1), -2.0), (slot_x(3, 1), -.4)], GREY, 1.0, arrow="grey")
    p.text(21.6, -2.0, "고정 짐", 9, GREY)
    p.text(-21.6, -2.0, "고정 짐", 9, GREY)
    p.text(0, 5.0, "반쪽마다 빈칸(초록) 하나가 2.4초마다 한 칸씩 오감 (줄 2는 2.7초) · 옮겨지는 짐더미에 맞으면 넘어짐", 11, RED)


def c4_easy(mk, box):
    p = c4_base(mk)
    for s in (-1, 1):
        for k in range(1, 9):
            if k == 5:
                p.rect(slot_x(k, s) - 1.1, -.9, slot_x(k, s) + 1.1, .9, "#bfe3c6")
            else:
                stack(p, slot_x(k, s))
        p.rect(s * 21.65 - 1.0, -.9, s * 21.65 + 1.0, .9, CARGO, GOLD, 1.6)
    p.rect(-2.3, -.9, 2.3, .9, "#cfe9d3", GREEN, 1.2)
    p.line([(0, -4.2), (0, 4.2)], GREEN, 2.6, arrow="green")
    plan_pawn(p, 0, -3.0, EASY_PAWN)
    plan_pawn(p, slot_x(5, 1), -2.6, MID_PAWN)
    p.line([(slot_x(5, 1) - .5, -2.9), (1.0, -2.9)], ORANGE, 1.4, arrow="orange")
    p.text(0, 5.0, "크레인이 가운데 두 짐더미를 벽 쪽 고정 짐 위에 얹음 — 가운데 4.6 m가 늘 빔, 남은 빈칸은 그대로 오감", 11, GOLD, weight="bold")
    p.text(21.6, -2.0, "치운 짐더미", 9, GOLD)
    p.text(-21.6, -2.0, "치운 짐더미", 9, GOLD)


# ---------------------------------------------------------------------------------------------- 5 timber crane yard (plan, x to the right)

def c5_base(mk):
    p = mk(-24, 12, 95.5, 114.2)
    p.rect(-23.5, 95.5, 12, 112.5, PAVE, DARK, .6)
    p.rect(-23.5, 97.8, -20.11, 112.5, TIMBER, DARK, .6, opacity=.55)
    p.text(-21.8, 96.4, "목재 더미", 9, GREY)
    for x in (-9.5, 9.5):
        p.circle(x, 99, 1.2, "#b9b2a6", DARK, .8)
    return p


def timbers(p, phi, color, sw=None, dash=None):
    a = math.radians(phi)
    for x in (-9.5, 9.5):
        p.line([(x + 2 * math.cos(a), 99 + 2 * math.sin(a)), (x + 10 * math.cos(a), 99 + 10 * math.sin(a))], color, sw or .42 * p.sc + 1, dash=dash)
        p.line([(x, 99), (x + 10 * math.cos(a), 99 + 10 * math.sin(a))], "#7a6a58", 1.0, opacity=.7)


def c5_now(mk, box):
    p = c5_base(mk)
    phi = 125
    for x in (-9.5, 9.5):
        pts = [(x, 99)] + [(x + 10 * math.cos(math.radians(a)), 99 + 10 * math.sin(math.radians(a))) for a in range(phi, phi - 40, -4)]
        p.poly(pts, RED, opacity=.16)
    timbers(p, phi, TIMBER)
    p.arc((-2.6, 102.2), (-1.2, 105.6), .5, RED, 1.6, arrow="red")
    plan_pawn(p, -2.8, 101.8)
    p.text(-6, 113.3, "크레인 2 — 8 m 목재가 허리 높이로 서 → 북 → 동 반원을 쓺 · 점프로 넘음", 11, RED)


def c5_easy(mk, box):
    p = c5_base(mk)
    timbers(p, 125, "#c8a57c", dash="6 3")
    p.line([(0, 95.8), (0, 112.2)], GREEN, 2.6, arrow="green")
    plan_pawn(p, 0, 97.0, EASY_PAWN)
    plan_pawn(p, -14.5, 104.5, MID_PAWN)
    p.line([(-13.9, 104.5), (-.8, 104.5)], ORANGE, 1.4, arrow="orange")
    icon(p, -9.5, 99, "크레인지기", dy=18)
    p.text(-6, 113.3, "크레인지기가 목재를 3 m 위로 감아 올림 — 같은 박자로 머리 위를 쓸고 감", 11, GOLD, weight="bold")
    p.text(5.8, 100.4, "점프해도", 10.5, GREEN)
    p.text(5.8, 99.0, "안 닿음", 10.5, GREEN)


# ---------------------------------------------------------------------------------------------- 6 loft hoists and loft (side view, z to the right)

def c6_base(mk):
    p = mk(103, 125, -.6, 6.4)
    p.rect(103, -.6, 125, 0, PAVE, DARK, .6)
    p.rect(110.97, -.3, 113.37, 0, "#5f5a52")
    p.rect(112.05, 0, 112.29, 5.3, "#8b8378", DARK, .5)
    p.circle(112.17, 5.3, .35, "#8b8378", DARK, .6)
    p.rect(113.4, 0, 116.6, 2.4, "#cdb48c", DARK, .8)
    p.rect(113.4, 2.25, 116.6, 2.4, GOLD)
    p.text(115.0, 1.0, "다락 2.4 m", 9.5, DARK)
    p.rect(121.1, 0, 122.9, 2.4, CARGO2, DARK, .6, opacity=.5, dash="3 2")
    p.text(122.0, 2.8, "줄 2", 9, GREY)
    return p


def plate(p, y, color="#c9a978", sw=.8):
    p.rect(110.99, y - .22, 113.35, y, color, DARK, sw)


def c6_now(mk, box):
    p = c6_base(mk)
    plate(p, 2.4)
    plate(p, 0)
    p.pawn(112.2, 2.4)
    p.line([(110.6, .4), (110.6, 2.0)], RED, 1.3, arrow="red")
    p.line([(113.8, 2.0), (113.8, .4)], RED, 1.3, arrow="red")
    p.arc((116.6, 2.6), (119.2, .1), .4, RED, 1.6, arrow="red")
    p.text(106.4, 5.6, "판: 바닥 2.2초 → 1.5초 올라감", 11, RED)
    p.text(106.4, 4.8, "→ 위 2.2초 → 1.5초 내려옴", 11, RED)
    p.text(106.4, 3.8, "올라간 판 밑에 서 있으면 맞음", 11, RED)
    p.text(119.8, 3.6, "다락 끝에서 뛰어내림", 10.5, RED)


def c6_easy(mk, box):
    p = c6_base(mk)
    plate(p, 0, "#cfe9d3", 1.2)
    plate(p, 2.4)
    p.lamp(110.6, .8, GREEN, 4)
    p.poly([(116.6, 2.4), (116.6, 2.25), (120.3, 0), (120.3, .15)], GOLD, DARK, .7)
    way = [(103.4, .12), (111.4, .12), (111.4, 2.52), (116.4, 2.52), (120.2, .16), (124.6, .16)]
    p.line(way, GREEN, 2.2, arrow="green")
    p.pawn(112.6, 0, EASY_PAWN)
    p.figure(107.6, 0, 1.9, "#6b8f4e", label="승강대지기", label_color=GOLD)
    p.text(106.4, 5.6, "판이 바닥 · 위에서 4초씩 머묾 —", 11, GOLD, weight="bold")
    p.text(106.4, 4.8, "짝 중 하나는 늘 바닥 (1.5초 안에 옴)", 11, GOLD, weight="bold")
    p.text(120.6, 3.6, "자루 미끄럼판", 10.5, GOLD, weight="bold")
    p.text(120.6, 2.9, "(폭 3 m)", 9.5, GOLD)


# ---------------------------------------------------------------------------------------------- 7 cargo dock (plan, x to the right)

def c7_base(mk):
    p = mk(-24, 24, 117.0, 133.6)
    p.rect(-23.5, 118.6, 23.5, 132.85, PAVE, DARK, .6)
    p.rect(-23.5, 132.85, 23.5, 133.6, POOL)
    for x in (-13.5, -4.5, 4.5, 13.5):
        p.rect(x - 1.8, 124.0, x + 1.8, 126.8, "#d8c4a0", DARK, .6)
    p.line([(-23, 131.8), (23, 131.8)], GREY, .9, dash="4 3")
    p.text(-20.5, 131.0, "CP3", 9, GREY)
    p.text(19.5, 133.0, "연못 →", 9, DARK)
    return p


def chest(p, x):
    p.rect(x - 1.6, 124.2, x + 1.6, 126.6, CHEST, DARK, .8)


def c7_now(mk, box):
    p = c7_base(mk)
    for x in (-4.5, 13.5):
        p.circle(x, 125.4, 7, RED, RED, 1.0, opacity=.13)
        chest(p, x)
    plan_pawn(p, -1.0, 128.4, HIT_PAWN)
    p.line([(-.4, 128.6), (2.2, 129.6)], RED, 1.4, arrow="red")
    plan_pawn(p, 8.0, 121.0)
    p.text(0, 117.4, "궤짝을 사슬로 내려놓으면 충격파(반지름 7 m)가 바닥의 폰을 넘어뜨림 · 10.4초마다 두 자리", 11, RED)


def c7_easy(mk, box):
    p = c7_base(mk)
    for x in (-13.5, 13.5):
        p.circle(x, 125.4, 7, ORANGE, ORANGE, 1.0, opacity=.13)
        chest(p, x)
    for x in (-4.5, 4.5):
        p.rect(x - 1.8, 124.0, x + 1.8, 126.8, GOLD, DARK, .6, opacity=.55)
    p.line([(0, 118.9), (0, 133.3)], GREEN, 2.6, arrow="green")
    plan_pawn(p, 0, 120.0, EASY_PAWN)
    plan_pawn(p, 8.2, 128.0, MID_PAWN)
    p.line([(7.6, 128.0), (1.0, 128.0)], ORANGE, 1.4, arrow="orange")
    icon(p, -20.5, 128.2, "하역 반장", dy=-9)
    p.text(0, 117.4, "하역 반장이 바깥 두 자리(±13.5 m)에만 내림 — 충격파가 가운데 13 m 폭에 닿지 않음", 11, GOLD, weight="bold")


# ---------------------------------------------------------------------------------------------- 8 vertical waterwheel and cliff (side view, z to the right)

HUB = (137.0, 4.6)


def c8_base(mk):
    p = mk(128.5, 148.5, -1.6, 11.4)
    p.rect(128.5, -1.6, 132.85, 0, PAVE, DARK, .6)
    p.rect(132.85, -1.6, 143, -.7, POOL)
    p.rect(143, -1.6, 148.5, 8, MARBLE, DARK, .8)
    p.rect(141.4, 7.55, 143, 8, MARBLE, DARK, .8)
    p.text(130.4, -1.1, "CP3", 9, DARK)
    p.text(145.8, 4.0, "절벽 8 m", 9.5, DARK)
    p.text(145.8, 8.5, "CP4", 9, DARK)
    p.text(142.2, 8.5, "착지대", 9, DARK)
    p.circle(HUB[0], HUB[1], 5.2, "none", "#7a5a3a", 1.4)
    p.circle(HUB[0], HUB[1], .5, "#7a5a3a", DARK, .6)
    return p


def blade_tip(th, r=5.2):
    a = math.radians(th)
    return HUB[0] + r * math.cos(a), HUB[1] + r * math.sin(a)


def c8_now(mk, box):
    p = c8_base(mk)
    for k in range(8):
        th = 20 + k * 45
        u, v = blade_tip(th)
        p.line([HUB, (u, v)], "#7a5a3a", 2.2)
        p.circle(u, v, .22, GOLD, DARK, .5)
    hu, hv = blade_tip(200)
    p.pawn(hu, hv - .1, HIT_PAWN, hang=True)
    pts = [blade_tip(a, 6.0) for a in range(205, 95, -8)]
    p.line(pts, RED, 1.3, dash="4 3", arrow="red")
    p.arc(blade_tip(60, 5.4), (142.0, 8.1), .3, RED, 1.6, arrow="red")
    p.text(123.6, 9.6, "우클릭을 누른 채", 11, RED, weight="bold")
    p.text(123.6, 8.6, "날개를 잡으면", 11, RED)
    p.text(123.6, 7.6, "끌려 올라가", 11, RED)
    p.text(123.6, 6.6, "꼭대기 너머", 11, RED)
    p.text(123.6, 5.6, "착지대로 던져 줌", 11, RED)


def bucket(p, th, color=GOLD):
    u, v = blade_tip(th, 5.6)
    x, y = p.P(u, v)
    s = 7
    p.sh.poly([(x - s, y - s * .6), (x + s, y - s * .6), (x + s * .7, y + s * .6), (x - s * .7, y + s * .6)], color, DARK, .8)


def c8_easy(mk, box):
    p = c8_base(mk)
    for k in range(8):
        th = 20 + k * 45
        u, v = blade_tip(th)
        p.line([HUB, (u, v)], "#7a5a3a", 2.2)
        bucket(p, th)
    p.poly([(139.4, 9.6), (139.4, 9.3), (141.9, 8.0), (141.9, 8.3)], GOLD, DARK, .7)
    p.text(140.2, 10.4, "물받이 홈통", 9.5, GOLD, weight="bold")
    bu, bv = blade_tip(200, 5.6)
    p.pawn(bu, bv + .35, EASY_PAWN)
    way = [(129.0, .15), (132.6, .15)] + [blade_tip(a, 6.4) for a in range(212, 92, -12)] + [(141.8, 8.25), (147.8, 8.25)]
    p.line(way, GREEN, 2.0, arrow="green", dash="6 3")
    p.figure(129.6, 0, 1.9, "#6b8f4e")
    p.text(126.0, 3.0, "물레방아지기", 10, GOLD, weight="bold")
    p.text(153.4, 9.6, "날개 끝에 바가지를", 11, GOLD, weight="bold")
    p.text(153.4, 8.6, "펴 달아 손님을 물처럼", 11, GOLD, weight="bold")
    p.text(153.4, 7.6, "퍼 올려 꼭대기 홈통에", 11, GOLD, weight="bold")
    p.text(153.4, 6.6, "쏟아 줌", 11, GOLD, weight="bold")
    p.text(153.4, 4.6, "바가지가 1.6초마다", 10.5, GREEN)
    p.text(153.4, 3.6, "연못가로 옴", 10.5, GREEN)


# ---------------------------------------------------------------------------------------------- 9 final gate (plan, x to the right)

def c9_base(mk):
    p = mk(-12, 12, 150.5, 161.5)
    p.rect(-12, 150.5, 12, 155, PAVE, DARK, .6)
    p.rect(-12, 155, -4, 157, "#b9ae9d", DARK, .6)
    p.rect(4, 155, 12, 157, "#b9ae9d", DARK, .6)
    p.rect(-4, 155, 4, 157, PAVE)
    p.rect(-6, 157, 6, 161.5, PAVE, DARK, .6)
    p.text(-8, 155.7, "성벽", 9.5, DARK)
    p.text(8, 155.7, "성벽", 9.5, DARK)
    p.text(8.5, 151.4, "절벽 위 (CP4)", 9, GREY)
    p.text(1.2, 160.6, "→ 출구 (CP5 테라스)", 9, GREY, anchor="start")
    return p


def c9_now(mk, box):
    p = c9_base(mk)
    p.rect(-4, 155.8, -.05, 156.2, "#5a3e28", DARK, .6)
    p.rect(.05, 155.8, 4, 156.2, "#5a3e28", DARK, .6)
    for u in (-1.6, 1.4):
        plan_pawn(p, u, 154.6)
        p.line([(u, 155.0), (u, 155.6)], RED, 1.4, arrow="red")
    p.text(-11.6, 154.0, "우클릭을 누른 채 밀기 —", 11, RED, anchor="start")
    p.text(-11.6, 152.9, "혼자면 3.5초에 겨우 틈,", 11, RED, anchor="start")
    p.text(-11.6, 151.8, "다 열리기까지 10.5초", 11, RED, anchor="start")


def c9_easy(mk, box):
    p = c9_base(mk)
    for s in (-1, 1):
        a = math.radians(100)
        p.line([(s * 4, 156), (s * (4 - 4 * math.cos(a)), 156 + 4 * math.sin(a))], "#5a3e28", 5)
        icon(p, s * 6.0, 158.6, "문지기", dy=-9)
    p.line([(0, 150.8), (0, 161.2)], GREEN, 2.6, arrow="green")
    plan_pawn(p, 0, 152.0, EASY_PAWN)
    p.text(-11.6, 153.9, "문지기 둘이 성문을 밀어", 11, GOLD, anchor="start", weight="bold")
    p.text(-11.6, 152.8, "열고 끝까지 붙잡고 있음", 11, GOLD, anchor="start", weight="bold")


# ---------------------------------------------------------------------------------------------- the sheet

CARDS = [
    ("①", "짐마차 마당", "말이 끄는 마차 5대 (위에서 본 그림, 북쪽이 오른쪽)", c1_now, c1_easy, [
        ("쉬운 판", "마부장이 마당 가운데에 밧줄 길을 친다", GREEN),
        ("누가", "마부장 — 바닥에서 말뚝이 올라와 폭 4 m 밧줄 길이 성문에서 돌", GOLD),
        ("", "바닥까지 이어짐. 마차 다섯은 같은 박자로 계속 돌진하되 양쪽 반에서만", ""),
        ("", "(빨간 띠도 반 안에서만)", ""),
        ("하는 것", "밧줄 길을 곧장 걸어 건넘 (48 m, 약 19초)", GREEN),
        ("코스 중이던 사람", "마당 어디서든 8 m마다 트인 곳으로 밧줄 길에 들어감 ·", ORANGE),
        ("", "넘어진 사람 → 일어나 걸음", ""),
        ("열릴 때", "경고 5초 동안 말뚝이 올라오고, 달리던 마차는 그 돌진만 마친 뒤 반으로", GREY),
    ]),
    ("②", "거대 물레방아 길", "나무 길 둘 · 바퀴 (위에서 본 그림, 북쪽이 오른쪽)", c2_now, c2_easy, [
        ("쉬운 판", "방아지기가 물을 돌려 바퀴를 세우고 디딤판을 내린다", GREEN),
        ("누가", "방아지기 — 위 물길의 물을 옆 물길로 돌리면 바퀴가 천천히 서고", GOLD),
        ("", "바퀴살이 두 길을 비킨 자리에서 멈춤. 길 끝에 접혀 있던 디딤판이", ""),
        ("", "사슬로 내려와 끊긴 3.4 m를 이음 (이 비트만 장치가 섬 — 물음 3)", ""),
        ("하는 것", "두 나무 길 중 아무 쪽이나 걸어 건넘 (16 m)", GREEN),
        ("코스 중이던 사람", "나무 길 위 → 그대로 걸어감 · 물에 빠진 사람 → CP1에서", ORANGE),
        ("열릴 때", "경고 5초 동안 물소리가 줄며 바퀴가 느려지다 섬 · 디딤판이 내려옴", GREY),
        ("지금과 다른 점", "바퀴가 사라지지 않고 멈춰 서 있음, 판자 대신 길에 붙은 디딤판", GREY),
    ]),
    ("③", "컨베이어", "창고 들머리 (북쪽을 보고 선 그림)", c3_now, c3_easy, [
        ("쉬운 판", "짐꾼들이 벨트 가운데를 아치(짐 다리)로 들어 올린다", GREEN),
        ("누가", "짐꾼 — 가운데 16 m를 굄목과 도르래로 들어 올려 벨트가 2.8 m", GOLD),
        ("", "높이로 넘어가는 짐 다리가 됨. 짐은 같은 빠르기로 그 위를 넘어 동쪽", ""),
        ("", "분류 칸으로 들어감 (공장의 컨베이어 다리처럼)", ""),
        ("하는 것", "짐 다리 밑 통로(폭 4 m, 머리 위 2.8 m)를 걸어 지나감", GREEN),
        ("코스 중이던 사람", "벨트 위 → 그대로 실려 가 아치를 넘어 동쪽에서 내림 ·", ORANGE),
        ("", "넘어진 사람 → 일어나 통로로", ""),
        ("열릴 때", "경고 5초 동안 굄목이 올라오며 가운데 벨트가 천천히 휘어 오름", GREY),
    ]),
    ("④", "짐더미 줄 1 · 2", "움직이는 빈칸 (줄 하나를 위에서 본 그림)", c4_now, c4_easy, [
        ("쉬운 판", "크레인이 가운데 짐더미를 치워 늘 열린 통로를 낸다", GREEN),
        ("누가", "짐더미 크레인 — 가운데 두 짐더미를 들어 벽 쪽 고정 짐 위에 얹음.", GOLD),
        ("", "가운데 4.6 m가 늘 비고, 남은 빈칸은 같은 박자로 바깥 여덟 칸을 오감", ""),
        ("하는 것", "가운데 통로로 두 줄을 곧장 지나감", GREEN),
        ("코스 중이던 사람", "빈칸에 있던 사람 → 그대로 지나가거나 통로로 걸어감", ORANGE),
        ("열릴 때", "경고 5초 동안 크레인이 가운데 짐더미를 들어 옮김 (그동안 빈칸은 멈춤)", GREY),
    ]),
    ("⑤", "목재 크레인 마당", "크레인 2 (서쪽 크레인과 가운데를 위에서 본 그림)", c5_now, c5_easy, [
        ("쉬운 판", "크레인지기가 목재를 머리 위로 감아 올린다", GREEN),
        ("누가", "크레인지기 둘 — 목재를 매단 줄을 감아 3 m 위로 올림. 지브는 같은", GOLD),
        ("", "박자로 서 → 북 → 동을 쓸지만 목재가 머리 위로 지나감 (점프해도 2.6 m)", ""),
        ("하는 것", "크레인 마당 가운데를 곧장 걸어 지나감 (15 m)", GREEN),
        ("코스 중이던 사람", "어디서든 그대로 걸음 · 넘어진 사람 → 일어나 걸음", ORANGE),
        ("열릴 때", "경고 5초 동안 줄이 감기며 목재가 천천히 올라감", GREY),
    ]),
    ("⑥", "다락 승강대 · 다락", "옆에서 본 그림 (북쪽이 오른쪽)", c6_now, c6_easy, [
        ("쉬운 판", "승강대지기가 판을 오래 세워 두고, 다락 끝에 미끄럼판을 건다", GREEN),
        ("누가", "승강대지기 — 판이 바닥 · 위에서 4초씩 머묾(지금 2.2초). 짝이 반 박자", GOLD),
        ("", "어긋나 한 판은 늘 바닥에 있거나 1.5초 안에 옴. 다락 북쪽 끝에는", ""),
        ("", "자루 미끄럼판(폭 3 m)이 걸림", ""),
        ("하는 것", "판에 올라서면 다락으로 실려 감 → 다락을 건너 미끄럼판으로 내려감", GREEN),
        ("코스 중이던 사람", "판 위 → 그대로 실려 감 · 다락 위 → 미끄럼판으로", ORANGE),
        ("열릴 때", "경고 5초 동안 판의 등불이 초록으로 오래 켜지고 미끄럼판이 내려옴", GREY),
        ("없애는 것", "지금 쉬운 길의 창고 경사로 · 다락 건넘 · 다락 북쪽 경사로", GREY),
    ]),
    ("⑦", "하역장", "사슬로 내려놓는 궤짝 (위에서 본 그림)", c7_now, c7_easy, [
        ("쉬운 판", "하역 반장이 바깥 두 자리에만 궤짝을 내린다", GREEN),
        ("누가", "하역 반장 — 문형 크레인이 같은 박자로 궤짝을 내리되 ±13.5 m 자리만.", GOLD),
        ("", "충격파(반지름 7 m)가 가운데 13 m 폭에 닿지 않음", ""),
        ("하는 것", "줄 2의 통로에서 하역장 가운데를 곧장 지나 CP3로 (15 m)", GREEN),
        ("코스 중이던 사람", "원 안에 있던 사람 → 가운데로 걸어 나옴 · 넘어진 사람 →", ORANGE),
        ("", "일어나 걸음", ""),
        ("열릴 때", "경고 5초 동안 안쪽 두 자리 바닥 판이 금빛으로 바뀌고 크레인이 바깥으로", GREY),
    ]),
    ("⑧", "세로 물레방아 · 절벽", "연못에서 8 m 위 착지대로 (옆에서 본 그림)", c8_now, c8_easy, [
        ("쉬운 판", "물레방아지기가 날개 끝에 바가지를 펴 손님을 퍼 올린다", GREEN),
        ("누가", "물레방아지기 — 날개 여덟 끝마다 바가지가 펴짐. 바퀴는 같은 빠르기", GOLD),
        ("", "(28°/초)로 돌고, 바가지가 연못가의 손님을 물처럼 퍼 올려 꼭대기를", ""),
        ("", "지나 물받이 홈통에 쏟으면 착지대로 미끄러져 내림 (양수 물레방아처럼)", ""),
        ("하는 것", "연못가에 서 있으면 1.6초 안에 오는 바가지에 담겨 8 m 위로 (약 8초)", GREEN),
        ("코스 중이던 사람", "날개를 잡고 오르던 사람 → 그대로 · 물에 빠진 사람 →", ORANGE),
        ("", "CP3에서 바가지로", ""),
        ("열릴 때", "경고 5초 동안 날개 끝의 바가지가 하나씩 펴짐", GREY),
        ("없애는 것", "지금 쉬운 길의 절벽 경사로 (다락에서 착지대까지 25 m)", GREY),
    ]),
    ("⑨", "최종 성문", "미는 문 (위에서 본 그림)", c9_now, c9_easy, [
        ("쉬운 판", "문지기 둘이 성문을 열어 붙잡고 있다", GREEN),
        ("누가", "문지기 — 성문 안쪽에 서 있다가 두 짝을 밀어 열고 끝까지 붙잡음", GOLD),
        ("", "(지금 쉬운 길은 문이 혼자 2초에 열림)", ""),
        ("하는 것", "열린 성문을 걸어 지나 출구로 (35 m)", GREEN),
        ("코스 중이던 사람", "문을 밀던 사람 → 그대로 지나감", ORANGE),
        ("열릴 때", "경고 5초 동안 문지기가 문을 밀어 엶", GREY),
    ]),
]

ROUTE = ["① 밧줄 길", "② 멈춘 물레방아", "③ 짐 다리", "④ 가운데 통로", "⑤ 머리 위 목재", "⑥ 승강대 · 미끄럼판",
         "⑦ 바깥 하역", "⑧ 바가지 물레방아", "⑨ 문지기", "출구"]


def header(sh):
    sh.text(28, 46, "왕실 마차뜰 — 쉬운 길을 비트마다 (R1050 기획안)", 28, DARK, weight="bold")
    sh.text(28, 78, "테마: 마차뜰 일꾼들이 손님 길을 연다. 마부장은 밧줄 길을 치고, 방아지기는 바퀴를 세우고, 짐꾼은 짐 다리를 올리고 통로를 비우고,", 15.5, DARK)
    sh.text(28, 100, "크레인지기는 목재를 머리 위로 감고, 하역 반장은 바깥에만 내리고, 물레방아지기는 바가지로 퍼 올리고, 문지기는 성문을 연다.", 15.5, DARK)
    sh.text(28, 124, "점프 · 박자 맞추기 없이 걷기만(타는 것은 서 있으면 실어 줌) · 코스를 돌던 사람은 그 자리에서 바로 · 체크포인트는 보통 판과 같음", 14, GREY)
    x, size = 28, 12.5
    for i, s in enumerate(ROUTE):
        last = i == len(ROUTE) - 1
        w = text_width(s, size) + 14
        sh.rect(x, 140, w, 28, "#efe6d2" if last else "#e6f2e6", GREY if last else GREEN, 1.2, rx=6)
        sh.text(x + w / 2, 158.5, s, size, DARK, anchor="middle", weight="bold")
        x += w
        if not last:
            sh.line([(x + 2, 154), (x + 12, 154)], GREEN, 2, arrow="green")
            x += 16
    if x > W - 20:
        print(f"warning: route row too wide ({x:.0f})")
    sh.rich(28, 194, [("걷기만으로 약 1분 30초", GREEN, "bold"),
                      ("  (지금 쉬운 길 약 200 m와 거의 같은 길 — 판자 · 경사로 대신 그 자리 일꾼들의 장치)", GREY, "normal")], 14)
    legend(sh, 28, 220)


def footer(sh, y):
    sh.text(28, y + 22, "없애는 것: 지금 쉬운 길의 물레방아 판자 둘, 창고 경사로 · 다락 건넘 · 절벽 경사로 · 다락 북쪽 경사로. 체크포인트는 그대로 쓰임", 14, DARK)
    sh.text(28, y + 44, "(지금은 경사로가 CP3 위를 지나 그 위에서는 CP3이 안 잡힘).", 14, DARK)
    sh.text(28, y + 70, "움직임은 지금처럼 공유 시계와 판 씨앗으로만 정함 — 물레방아가 서는 각도, 마차가 반으로 갈리는 때도 쉬운 길이 열린 시각으로 정함.", 14, GREY)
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

#!/usr/bin/env python3
"""Royal Wardrobe (R962) level design draft v0.1 as one SVG: plan seen from above,
height along the path, and the time budget.

    python3 wardrobe_layout.py <out.svg>

The numbers are the draft's (Docs/PawnRush/PAWN_RUSH_ROYAL_WARDROBE_DESIGN_v0.1.md).
Once a grey box exists, its C# rules are the truth and this picture is only the draft.
Section frame: entry (0, 0, 0), forward +z (north), +x east, +y up, metres.
"""
import math
import sys

S = 6.0                      # px per metre, plan and elevation (horizontal)
SY = 8.0                     # px per metre, elevation (vertical)
Z0, Z1 = -4.0, 207.0         # drawn z range
X0, X1 = -16.0, 16.0         # hall inside
ML = 74                      # left margin
W = int(ML + (Z1 - Z0) * S + 40)
PLAN_TOP = 112
ELEV_TOP = PLAN_TOP + (X1 - X0) * S + 92
Y_TOP, Y_BOT = 30.0, -13.0
TIME_TOP = ELEV_TOP + (Y_TOP - Y_BOT) * SY + 70
H = int(TIME_TOP + 170)

FLOOR, FLOOR_S = "#d6d0c2", "#6f6756"
MOVE, MOVE_S = "#e9bd52", "#8a6510"
HAZ, HAZ_S = "#e58a6f", "#9c3b22"
VOID = "#e6ecf3"
WALL = "#b8b0a2"
EASY = "#2f8a3a"
CPC = "#2463a8"
INK = "#222222"
SOFT = "#666666"

out = []


def px(z):
    return ML + (z - Z0) * S


def py(x):
    return PLAN_TOP + (x - X0) * S


def ey(y):
    return ELEV_TOP + (Y_TOP - y) * SY


def esc(t):
    return t.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def rect_zx(z0, z1, x0, x1, fill, stroke=FLOOR_S, sw=1.0, extra=""):
    out.append(f'<rect x="{px(z0):.1f}" y="{py(x0):.1f}" width="{(z1 - z0) * S:.1f}" '
               f'height="{(x1 - x0) * S:.1f}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" {extra}/>')


def poly_zx(pts, fill, stroke=FLOOR_S, sw=1.0, extra=""):
    p = " ".join(f"{px(z):.1f},{py(x):.1f}" for z, x in pts)
    out.append(f'<polygon points="{p}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" {extra}/>')


def circle_zx(z, x, r, fill, stroke=FLOOR_S, sw=1.0, extra=""):
    out.append(f'<circle cx="{px(z):.1f}" cy="{py(x):.1f}" r="{r * S:.1f}" fill="{fill}" '
               f'stroke="{stroke}" stroke-width="{sw}" {extra}/>')


def text(xp, yp, t, size=11, anchor="middle", color=INK, weight="normal", extra=""):
    out.append(f'<text x="{xp:.1f}" y="{yp:.1f}" font-size="{size}" text-anchor="{anchor}" '
               f'fill="{color}" font-weight="{weight}" {extra}>{esc(t)}</text>')


def line(x1, y1, x2, y2, color=INK, sw=1.0, extra=""):
    out.append(f'<line x1="{x1:.1f}" y1="{y1:.1f}" x2="{x2:.1f}" y2="{y2:.1f}" '
               f'stroke="{color}" stroke-width="{sw}" {extra}/>')


def rot(px_, pz, cx, cz, deg):
    """Turn a plan point about (cx, cz); +deg turns +z toward +x."""
    a = math.radians(deg)
    dx, dz = px_ - cx, pz - cz
    return cx + dx * math.cos(a) + dz * math.sin(a), cz - dx * math.sin(a) + dz * math.cos(a)


# ---------------------------------------------------------------- heading
out.append(f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}" '
           f'font-family="Noto Sans KR, Malgun Gothic, Apple SD Gothic Neo, sans-serif">')
out.append(f'<rect width="{W}" height="{H}" fill="#ffffff"/>')
out.append('<defs><pattern id="hatch" width="6" height="6" patternUnits="userSpaceOnUse" '
           'patternTransform="rotate(45)"><line x1="0" y1="0" x2="0" y2="6" stroke="#8d8576" stroke-width="1.4"/>'
           '</pattern><marker id="arr" markerWidth="8" markerHeight="8" refX="7" refY="4" orient="auto">'
           '<path d="M0,0 L8,4 L0,8 z" fill="#444"/></marker></defs>')
text(ML, 30, "왕실 옷방 (Royal Wardrobe) — 레벨디자인 초안 v0.1 · R962 · 후반 장애물 칸 초안(제안)", 18, "start", weight="bold")
text(ML, 52, "위: 위에서 본 배치(북 = +z가 오른쪽, 동 = +x가 아래)   가운데: 길을 따라 본 높이   아래: 시간 예산(보통 플레이어 혼자)", 12, "start", SOFT)
text(ML, 70, "숫자는 초안의 값이다. 회색 상자를 지은 뒤에는 C# 규칙이 기준이다. 단위 m, 입구 (0, 0, 0) · 출구 (0, 11, 202.9).", 12, "start", SOFT)

# acts
acts = [(0, 112, "1막 · 원단과 재단 (옷감을 풀고 · 자르고 · 다린다)"),
        (112, 171.4, "2막 · 장신구 (보석함 · 오르골 · 진주)"),
        (171.4, 202.9, "3막 · 거울 (왕의 옷 입는 방)")]
for a0, a1, t in acts:
    out.append(f'<rect x="{px(a0):.1f}" y="80" width="{(a1 - a0) * S:.1f}" height="16" fill="#efe7d6" stroke="#c9b99a"/>')
    text((px(a0) + px(a1)) / 2, 92, t, 11, weight="bold", color="#5a4a2a")

# ---------------------------------------------------------------- plan
rect_zx(Z0, Z1, X0, X1, VOID, "#9aa7b6", 1.2)
rect_zx(Z0, Z1, X0, X0 + 2, WALL, WALL, 0)
rect_zx(Z0, Z1, X1 - 2, X1, WALL, WALL, 0)
text(px(60), py(-15.0) + 4, "서쪽 벽 = 옷장 탑(4층, 오를 수 없음)", 10, color="#4d463b")
text(px(60), py(15.0) + 4, "동쪽 벽 = 옷장 탑", 10, color="#4d463b")
text(px(160), py(-15.0) + 4, "길 아래는 12 m 아래 아래층 옷장 마루(그림) — 8 m 넘게 떨어지면 마지막 체크포인트", 10, color="#4d463b")

# corridor stub and entry
rect_zx(Z0, 0, -6, 6, "#ffffff", "#999", 1, 'stroke-dasharray="4 3"')
text(px(-2), py(0) + 4, "복도", 10, color=SOFT)

# A doorway
rect_zx(0, 6, -6, 6, FLOOR)
rect_zx(6, 12, -9, 9, FLOOR)

# (1) bolt bridges: two lanes, three bolts each
for lane in (-4.0, 4.0):
    for z0, z1 in ((12.1, 20.1), (23.3, 31.3), (37.5, 45.5)):
        rect_zx(z0, z1, lane - 2, lane + 2, MOVE, MOVE_S, 1, 'rx="5"')
        for k in range(1, 4):
            zz = z0 + k * (z1 - z0) / 4
            line(px(zz), py(lane - 2) + 2, px(zz - 0.8), py(lane + 2) - 2, MOVE_S, 0.8)
    rect_zx(20.2, 23.2, lane - 1.7, lane + 1.7, FLOOR)
rect_zx(31.4, 37.4, -7, 7, FLOOR)
text(px(34.4), py(-7) - 4, "실패 받침", 9, color=SOFT)

# landing
rect_zx(45.6, 53.0, -8, 8, FLOOR)

# (2) shears: closed blades, open ghost, pivot, pincushions
piv = (0.0, 54.5)
west = [(0.0, 54.5), (-3.0, 54.5), (-1.4, 73.5), (0.0, 73.5)]
east = [(0.0, 54.5), (3.0, 54.5), (1.4, 73.5), (0.0, 73.5)]
for blade, deg in ((west, -14), (east, 14)):
    ghost = [rot(x, z, piv[0], piv[1], deg) for x, z in blade]
    poly_zx([(z, x) for x, z in ghost], "none", MOVE_S, 1, 'stroke-dasharray="4 3"')
    poly_zx([(z, x) for x, z in blade], MOVE, MOVE_S, 1.2)
circle_zx(54.5, 0, 2.2, FLOOR)
circle_zx(54.5, 0, 0.6, MOVE_S, MOVE_S)
for side in (-1, 1):
    circle_zx(72.0, side * 7.4, 3.0, HAZ, HAZ_S, 1)
    for (dz, dx) in ((-1.4, -0.6), (0.2, 1.3), (1.3, -1.1), (-0.3, -1.9 * side), (1.6, 0.9)):
        circle_zx(72.0 + dz, side * 7.4 + dx, 0.4, "#fff3c4", HAZ_S, 0.8)
text(px(72.0), py(-7.4) - 22, "바늘꽂이", 9, color=HAZ_S)
text(px(72.0), py(7.4) + 30, "바늘꽂이", 9, color=HAZ_S)
text(px(60.5), py(6.6), "열린 가위(±14°, 점선)", 9, color=MOVE_S)

# cutting table and spool stair
poly_zx([(73.9, -3), (73.9, 3), (76.0, 7), (80.0, 7), (80.0, -7), (76.0, -7)], FLOOR)
rect_zx(80.0, 84.3, -4, 4, "url(#hatch)")

# (3) ironing table, irons and their strokes
rect_zx(84.3, 106.3, -4.5, 4.5, "#efe5cf")
for xc, zc in ((-2.0, 92.0), (2.0, 99.0)):
    line(px(88.3), py(xc), px(102.3), py(xc), HAZ_S, 1, 'stroke-dasharray="5 3" marker-end="url(#arr)"')
    rect_zx(zc - 2.0, zc + 2.0, xc - 1.3, xc + 1.3, HAZ, HAZ_S, 1.2, 'rx="4"')
text(px(95.3), py(4.5) + 13, "다리미 둘(오가는 길 14 m)", 9, color=HAZ_S)

# basket landing
rect_zx(106.3, 112.0, -7, 7, FLOOR)

# (4) jewel boxes, 5 rows x 2 columns; two sample open lids
for k in range(5):
    z0 = 112.0 + 3.6 * k
    for x0, x1, col in ((-6.2, -0.2, "W"), (0.2, 6.2, "E")):
        is_open = (k, col) in ((1, "E"), (3, "W"))
        rect_zx(z0, z0 + 3.6, x0, x1, "url(#hatch)" if is_open else FLOOR, FLOOR_S, 1)
    text(px(z0 + 1.8), py(-6.2) - 4, f"{2.5 + k:.1f}", 9, color=SOFT)
rect_zx(106.3, 130.0, 7.0, 9.4, "none", EASY, 1.4, 'stroke-dasharray="5 3"')
text(px(118.2), py(9.4) + 12, "쉬운 길 때만: 시녀 경사로", 9, color=EASY)
text(px(121.0), py(-6.2) - 14, "빗금 = 열린 뚜껑(예)", 8, color=SOFT)

# (5) music box with the comb
rect_zx(130.0, 154.0, -12, 12, "#d9cfe4", "#7a5a9a", 1.4)
rect_zx(130.0, 133.0, -12, 12, FLOOR)
rect_zx(150.8, 154.0, -12, 12, FLOOR)
for i in range(11):
    z0 = 133.2 + 1.6 * i
    rect_zx(z0, z0 + 1.35, -8, 4, "#f3eee2", FLOOR_S, 0.8)
rect_zx(133.0, 151.0, 4, 8, WALL, FLOOR_S, 1)
rect_zx(133.0, 151.0, -11.1, -8.1, MOVE, MOVE_S, 1, 'rx="4"')
for i in range(9):
    circle_zx(134.0 + 2.0 * i, -8.4 if i % 2 else -10.8, 0.25, MOVE_S, MOVE_S)
text(px(142.0), py(-9.6) + 4, "핀 드럼", 9, color=MOVE_S)
text(px(142.0), py(6.0) + 4, "빗 등(못 걸음)", 9, color="#4d463b")
for zz, xx in ((131.5, -10.5), (131.5, 10.5), (152.4, -10.5), (152.4, 10.5)):
    circle_zx(zz, xx, 0.9, "#c7b3df", "#6b4b8a")

# (6) pearl necklaces
for lane in (-4.0, 4.0):
    for i in range(18):
        circle_zx(154.4 + i * 1.0, lane, 0.8, "#fbf8f1", "#9c8f70", 0.8)
line(px(162.7), py(-5.6), px(162.7), py(-2.4), "#555", 1, 'marker-end="url(#arr)"')
line(px(162.7), py(-2.4), px(162.7), py(-5.6), "#555", 1, 'marker-end="url(#arr)"')

# gallery
rect_zx(171.4, 175.4, -8, 8, FLOOR)

# (7) the bridge in the mirror: chasm and one sample shape
rect_zx(175.4, 190.4, -8, 8, "none", "#7a8a9a", 1, 'stroke-dasharray="6 4"')
bridge = [(175.4, 0.0), (179.0, 0.0), (179.0, 3.6), (183.5, 3.6), (183.5, -3.6), (187.1, -3.6), (187.1, 0.0), (190.4, 0.0)]
d = " ".join(f"{'M' if i == 0 else 'L'}{px(z):.1f},{py(x):.1f}" for i, (z, x) in enumerate(bridge))
out.append(f'<path d="{d}" fill="none" stroke="#7fa7d9" stroke-width="{1.8 * S:.1f}" stroke-opacity="0.45" '
           f'stroke-linejoin="miter"/>')
out.append(f'<path d="M{px(181.2):.1f},{py(3.6):.1f} L{px(181.2):.1f},{py(7.2):.1f}" fill="none" stroke="#7fa7d9" '
           f'stroke-width="{1.8 * S:.1f}" stroke-opacity="0.25"/>')
text(px(182.9), py(8.0) + 12, "보이지 않는 다리(예, 씨앗마다 6모양 중 하나)", 9, color="#2d5b8c")

# dressing stair, exit floor, arch, mirror and screens on the north wall
rect_zx(190.4, 198.9, -5, 5, "url(#hatch)")
rect_zx(198.9, 202.9, -6, 6, FLOOR)
line(px(200.0), py(-6.4), px(200.0), py(6.4), "#b8860b", 4)
line(px(206.6), py(-9), px(206.6), py(9), "#4a78b5", 5)
for k in range(4):
    line(px(205.2), py(-8 + 4 * k + 0.3), px(205.2), py(-8 + 4 * k + 3.7), "#7d6aa0", 2, 'stroke-dasharray="3 2"')
text(px(203.0), py(-9.6) - 4, "마법 거울 · 병풍", 9, "end", "#2d5b8c", weight="bold")

# checkpoints
for n, (z, x) in enumerate(((3.0, 0), (34.4, 0), (48.5, 0), (86.0, 0), (109.0, 0), (131.5, 0), (152.4, 0), (173.4, 0))):
    circle_zx(z, x - 2.6 if n in (5, 6) else x, 0.95, "#ffffff", CPC, 1.6)
    text(px(z), py(x - 2.6 if n in (5, 6) else x) + 3.5, str(n), 9, color=CPC, weight="bold")

# entry and exit arrows
line(px(-3.5), py(0) - 14, px(0.5), py(0) - 14, "#444", 1.2, 'marker-end="url(#arr)"')
text(px(0), py(0) - 18, "입구 (0, 0, 0)", 10, "end")
line(px(201.0), py(0) - 14, px(205.0), py(0) - 14, "#444", 1.2, 'marker-end="url(#arr)"')
text(px(203.0), py(0) - 18, "출구 (0, 11, 202.9)", 10)

# beat titles over the plan
beats = [(0, 12, "문간"), (12.1, 45.5, "① 두루마리 다리"), (53.0, 73.9, "② 재단 가위"),
         (84.3, 106.3, "③ 다림질 탁자"), (112.0, 130.0, "④ 보석함 계단"), (130.0, 154.0, "⑤ 오르골 빗살"),
         (154.0, 171.4, "⑥ 진주 목걸이"), (175.4, 190.4, "⑦ 거울 속의 다리")]
for z0, z1, t in beats:
    text((px(z0) + px(z1)) / 2, PLAN_TOP - 6, t, 11, weight="bold")

# plan scale and compass
for zt in range(0, 201, 20):
    line(px(zt), py(X1) + 2, px(zt), py(X1) + 7, SOFT, 1)
    text(px(zt), py(X1) + 18, f"z {zt}", 9, color=SOFT)
text(ML - 8, py(X0) + 10, "서 −x", 9, "end", SOFT)
text(ML - 8, py(X1) - 2, "동 +x", 9, "end", SOFT)

# ---------------------------------------------------------------- elevation
text(ML, ELEV_TOP - 26, "길을 따라 본 높이 (가로 z, 세로 y — 세로는 8 px/m, 가로 6 px/m)", 12, "start", weight="bold")
out.append(f'<rect x="{px(Z0):.1f}" y="{ey(Y_TOP):.1f}" width="{(Z1 - Z0) * S:.1f}" height="{(Y_TOP - Y_BOT) * SY:.1f}" '
           f'fill="#f7f9fb" stroke="#c8d0da"/>')
for yt in (-12, -10, 0, 2.5, 6.5, 8, 11, 20):
    line(px(Z0), ey(yt), px(Z1), ey(yt), "#e1e6ec", 0.8)
    text(px(Z0) - 6, ey(yt) + 3, f"{yt:g}", 9, "end", SOFT)
line(px(Z0), ey(-12), px(Z1), ey(-12), "#8a7f6a", 1.5)
text(px(30), ey(-12) + 12, "아래층 옷장 마루(그림, y −12)", 9, "start", SOFT)
line(px(Z0), ey(-10), px(Z1), ey(-10), "#c0392b", 1, 'stroke-dasharray="6 4"')
text(px(110), ey(-10) - 4, "낙사 구역 y −10 (8 m 넘게 떨어지면 마지막 체크포인트)", 9, "start", "#c0392b")


def erect(z0, z1, y0, y1, fill, stroke=FLOOR_S, sw=1.0, extra=""):
    out.append(f'<rect x="{px(z0):.1f}" y="{ey(y1):.1f}" width="{(z1 - z0) * S:.1f}" height="{(y1 - y0) * SY:.1f}" '
               f'fill="{fill}" stroke="{stroke}" stroke-width="{sw}" {extra}/>')


prof = [(-4, 0), (12.0, 0)]
erect(0, 12, -1.0, 0, FLOOR)
for z0, z1 in ((12.1, 20.1), (23.3, 31.3), (37.5, 45.5)):
    erect(z0, z1, -4.0, 0, MOVE, MOVE_S, 1, 'rx="6"')
erect(20.2, 23.2, -3, 0, FLOOR)
erect(31.4, 37.4, -3, 0, FLOOR)
erect(45.6, 53.0, -1.0, 0, FLOOR)
erect(54.5, 73.5, -0.5, 0, MOVE, MOVE_S)
erect(73.9, 80.0, -1.0, 0, FLOOR)
out.append(f'<polygon points="{px(80):.1f},{ey(0):.1f} {px(84.3):.1f},{ey(1.5):.1f} {px(84.3):.1f},{ey(0):.1f}" '
           f'fill="url(#hatch)" stroke="{FLOOR_S}"/>')
erect(84.3, 106.3, 0.6, 1.5, "#efe5cf")
erect(90.0, 94.0, 1.5, 3.7, HAZ, HAZ_S, 1, 'rx="4"')
erect(106.3, 112.0, 0.4, 1.5, FLOOR)
for k in range(5):
    top = 2.5 + k
    erect(112.0 + 3.6 * k, 112.0 + 3.6 * (k + 1), top - 2.6, top, FLOOR)
erect(130.0, 154.0, 2.5, 6.5, "#e5dcee", "#7a5a9a", 1.2)
erect(133.0, 151.0, 3.8, 6.8, MOVE, MOVE_S, 1, 'rx="6" fill-opacity="0.55"')
for i in range(11):
    z0 = 133.2 + 1.6 * i
    erect(z0, z0 + 1.35, 6.2, 6.5, "#f3eee2", FLOOR_S, 0.8)
text(px(142.0), ey(2.5) + 12, "오르골 바닥 y 2.5 = 낙사", 9, color="#6b4b8a")


def neck_y(z):
    u = (z - 154.0) / 17.4
    return 6.5 + 1.5 * u - 4 * 0.6 * u * (1 - u)


for i in range(18):
    zc = 154.4 + i * 1.0
    out.append(f'<circle cx="{px(zc):.1f}" cy="{ey(neck_y(zc) - 0.62):.1f}" r="{0.8 * SY:.1f}" fill="#fbf8f1" '
               f'stroke="#9c8f70" stroke-width="0.8"/>')
erect(171.4, 175.4, 7.0, 8.0, FLOOR)
line(px(175.4), ey(8.0), px(190.4), ey(8.0), "#7fa7d9", 3, 'stroke-dasharray="3 3"')
text(px(182.9), ey(8.0) - 6, "보이지 않는 다리 y 8", 9, color="#2d5b8c")
out.append(f'<polygon points="{px(190.4):.1f},{ey(8):.1f} {px(198.9):.1f},{ey(11):.1f} {px(198.9):.1f},{ey(8):.1f}" '
           f'fill="url(#hatch)" stroke="{FLOOR_S}"/>')
erect(198.9, 202.9, 10.0, 11.0, FLOOR)
erect(199.7, 200.3, 11.0, 17.0, "none", "#b8860b", 2)
text(px(200.0), ey(17.0) - 4, "금빛 아치", 9, color="#8a6510")
mb = (206.0, 19.5)
mt = (206.0 - 10 * math.sin(math.radians(30)), 19.5 + 10 * math.cos(math.radians(30)))
line(px(mb[0]), ey(mb[1]), px(mt[0]), ey(mt[1]), "#4a78b5", 5)
text(px(200.5), ey(25.0), "마법 거울 18 × 10 m, 30° 숙임", 9, "end", "#2d5b8c")

prof = [(-4, 0), (80.0, 0), (84.3, 1.5), (112.0, 1.5), (112.0, 2.5)]
for k in range(1, 5):
    prof += [(112.0 + 3.6 * k, 1.5 + k), (112.0 + 3.6 * k, 2.5 + k)]
prof += [(130.0, 6.5), (154.0, 6.5)]
prof += [(z, neck_y(z)) for z in [154.0 + 17.4 * i / 20 for i in range(21)]]
prof += [(190.4, 8.0), (198.9, 11.0), (202.9, 11.0)]
d = " ".join(f"{'M' if i == 0 else 'L'}{px(z):.1f},{ey(y):.1f}" for i, (z, y) in enumerate(prof))
out.append(f'<path d="{d}" fill="none" stroke="#1f3a5f" stroke-width="2"/>')
for z, y, t in ((6, 0, "0"), (95, 3.7, "1.5"), (118, 7.0, "2.5 → 6.5 (1 m씩 다섯 칸)"), (142, 7.0, "6.5"),
                (163, 8.6, "6.5 → 8 (늘어짐 0.6)"), (194, 10.8, "8 → 11")):
    text(px(z), ey(y) - 8, t, 9, color="#1f3a5f")

# ---------------------------------------------------------------- time budget
segs = [("문간", 4.8, 0), ("① 두루마리", 23.0, 0), ("마루", 3.0, 0), ("② 가위", 14.1, 0), ("재단대·계단", 4.2, 0),
        ("③ 다림질", 15.4, 0), ("바구니", 2.3, 0), ("④ 보석함", 17.5, 1), ("⑤ 오르골", 16.0, 1),
        ("⑥ 진주", 12.2, 1), ("회랑", 1.6, 2), ("⑦ 거울", 16.0, 2), ("계단·출구", 5.0, 2)]
total = sum(s for _, s, _ in segs)
text(ML, TIME_TOP - 14, f"시간 예산 — 보통 플레이어 혼자 {total:.0f}초(약 {int(total // 60)}분 {round(total % 60):02d}초), "
     f"12명 혼잡 보정 ×1.12 = {total * 1.12:.0f}초(약 {int(total * 1.12 // 60)}분 {round(total * 1.12 % 60):02d}초). "
     "금고실 목표 약 2분 30초(봇 중앙값 150 ~ 155초)", 12, "start", weight="bold")
colors = ["#d8c9a3", "#c9b3dc", "#a9c4e2"]
bw = (Z1 - Z0) * S
x = float(ML)
for name, sec, act in segs:
    wseg = bw * sec / total
    out.append(f'<rect x="{x:.1f}" y="{TIME_TOP:.1f}" width="{wseg:.1f}" height="34" fill="{colors[act]}" stroke="#ffffff" stroke-width="1.5"/>')
    if wseg > 44:
        text(x + wseg / 2, TIME_TOP + 15, name, 10)
        text(x + wseg / 2, TIME_TOP + 28, f"{sec:.1f}초", 10, color="#333")
    else:
        text(x + wseg / 2, TIME_TOP + 48, f"{name} {sec:.1f}", 8, color=SOFT)
    x += wseg
text(ML, TIME_TOP + 72, "한 칸 = 이동(달리기 2.5 m/s) + 장치 기다림 + 실패 손실(떨어짐 · 되살아남 · 다시 오는 길)의 평균. "
     "룩 성벽길 · 대연회장 기획서와 같은 셈법이다. 회색 상자에서 봇 12마리로 다시 잰다.", 10, "start", SOFT)

# legend
lx, ly = ML, TIME_TOP + 100
for i, (fill, stroke, t, extra) in enumerate((
        (FLOOR, FLOOR_S, "걷는 바닥", ""), (MOVE, MOVE_S, "움직이는 장치(타거나 버팀)", ""),
        (HAZ, HAZ_S, "치는 장치 · 바늘", ""), ("url(#hatch)", FLOOR_S, "계단 · 열린 뚜껑", ""),
        ("none", EASY, "쉬운 길 때만 생김", 'stroke-dasharray="5 3"'), ("#ffffff", CPC, "체크포인트(번호)", ""))):
    bx = lx + i * 190
    out.append(f'<rect x="{bx}" y="{ly}" width="22" height="14" fill="{fill}" stroke="{stroke}" stroke-width="1.4" {extra}/>')
    text(bx + 30, ly + 11, t, 10, "start")
text(ML, ly + 40, "만드는 법: python3 ArtSource/PawnRush/RoyalWardrobe/wardrobe_layout.py Docs/PawnRush/Mockups/R962_RoyalWardrobe.svg", 9, "start", SOFT)

out.append("</svg>")

if __name__ == "__main__":
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    with open(sys.argv[1], "w", encoding="utf-8") as f:
        f.write("\n".join(out))
    print(f"wrote {sys.argv[1]} ({W} x {H}), budget {total:.1f} s, crowd {total * 1.12:.1f} s")

# Sketches for the proposal "a catch-up stretch for the rooks' rampart walk" (a trial of the pawn-rush-section-design
# skill): where on the rampart it goes, and two ideas of what it is. Sketches only - the plan is the R866 grey box's
# (RookRampartBuilder, K = 1.5), the new numbers are rough and live in this one file; nothing here is in the game.
#
#   python rampart_catchup_sketch.py <out folder>
#
# Writes rampart_catchup_where.svg, rampart_catchup_ideas.svg and rampart_catchup_numbers.txt.
import math
import os
import random
import sys

# ---------------------------------------------------------------- the numbers (one place)
RUN = 2.5                    # m/s, a pawn's run
SECTION_NOW = 150.0          # s, the design's own estimate for R866 ("2분 반쯤")
CROWD = 1.12                 # twelve players
LEAD = 10.0                  # s, the lead followed through
BRIDGE_NOW = (24.0, 6.0)     # the keep bridge today: length, width
BRIDGE_NEW = (30.0, 8.0)     # proposed
FIRST = 3.0                  # m from the bridge's mouth to the first row
A_ROWS, A_PITCH = 6, 4.0     # A, the scarecrow garrison: choices, metres between rows
A_DOOR = 1.8                 # m, a doorway
A_COST = 6.0                 # s lost by a wrong pick: thrown 6 m back, 1.6 down + 0.8 up + 2.4 back at a run + picking again (a guess)
B_ROWS, B_PITCH = 5, 4.5     # B, the crossbows and the pavises
B_PERIOD = 4.5               # s between volleys (a bell one second before each)
B_COST = B_PERIOD            # a wrong pick costs one volley
B_SHIELD = 2.0               # m, a pavise: two pawns
KOR = {4: "넷", 5: "다섯", 6: "여섯", 7: "일곱"}


def gate_walk(trials=200000, seed=7):
    # Two runners, the first LEAD seconds ahead. At each row whoever is in front picks; wrong half the time, it loses
    # A_COST and the row is known to both from then on (the one behind walks through, and may pass).
    rng = random.Random(seed)
    total, passed, kept = 0.0, 0, 0
    for _ in range(trials):
        d = LEAD
        for _k in range(A_ROWS):
            if rng.random() < 0.5:
                d = d - A_COST if d > 0 else d + A_COST if d < 0 else (A_COST if rng.random() < 0.5 else -A_COST)
        total += abs(d)
        passed += d < 0
        kept += abs(d - LEAD) < 1e-6
    return total / trials, passed / float(trials), kept / float(trials)


def volley_walk(trials=200000, seed=11):
    # The same two runners where everyone moves one row a volley. The lead is a whole number of volleys.
    rng = random.Random(seed)
    total, passed, kept = 0.0, 0, 0
    for _ in range(trials):
        phase = rng.random() * B_PERIOD
        first = math.ceil((FIRST / RUN - phase) / B_PERIOD)
        second = math.ceil((LEAD + FIRST / RUN - phase) / B_PERIOD)
        start = d = second - first
        for _k in range(B_ROWS):
            if d == 0:
                d = 1 if rng.random() < 0.5 else -1      # both at an unknown row: they take one each
            elif rng.random() < 0.5:
                d += -1 if d > 0 else 1
        total += abs(d) * B_PERIOD
        passed += d < 0
        kept += d == start
    return total / trials, passed / float(trials), kept / float(trials)


A_GAP, A_PASSED, A_KEPT = gate_walk()
B_GAP, B_PASSED, B_KEPT = volley_walk()
A_ALONE = A_ROWS * 0.5 * A_COST
B_ALONE = B_ROWS * 0.5 * B_COST
A_CLEAN, B_CLEAN = 0.5 ** A_ROWS, 0.5 ** B_ROWS
A_KNOWN = BRIDGE_NEW[0] / RUN
B_KNOWN = B_PERIOD * 0.5 + B_ROWS * B_PERIOD + (BRIDGE_NEW[0] - FIRST - (B_ROWS - 1) * B_PITCH) / RUN
NOW_CROSS = BRIDGE_NOW[0] / RUN
A_SECTION = SECTION_NOW - NOW_CROSS + A_KNOWN + A_ALONE
B_SECTION = SECTION_NOW - NOW_CROSS + B_KNOWN + B_ALONE


def clock(seconds):
    return "%d분 %02d초" % (int(round(seconds)) // 60, int(round(seconds)) % 60)


# ---------------------------------------------------------------- drawing
INK, PAPER, ORANGE, PURPLE, GOLD, CREAM, RED, SLATE, DARK, GREY, GREEN = (
    "#2b2622", "#fbf6ea", "#e8853a", "#8a5cc2", "#c9972e", "#f3e6c8", "#c8472f", "#8fa0ad", "#3a3531", "#6b6258", "#3f8f5a")
GRASS, ROCK, WALK, DEFENDER, CARPET, STRAW, WOOD, SKY = "#b7cf95", "#b9ad9c", "#dfe3e6", "#5d7192", "#b3263a", "#e2c15a", "#9b6b3e", "#e9f1f6"
HALO = 'paint-order="stroke" stroke="#ffffff" stroke-width="3" stroke-linejoin="round"'
out = []


def w(s):
    out.append(s)


def text(x, y, s, size=12, anchor="start", weight="normal", fill=INK, extra=""):
    w('<text x="%.1f" y="%.1f" font-size="%s" text-anchor="%s" font-weight="%s" fill="%s" %s>%s</text>' % (x, y, size, anchor, weight, fill, extra, s))


def lines(x, y, rows, size=12, gap=None, fill=INK, weight="normal"):
    gap = gap or size * 1.5
    for i, s in enumerate(rows):
        text(x, y + i * gap, s, size, "start", weight, fill)
    return y + len(rows) * gap


def box(x, y, wd, ht, fill, stroke=INK, width=1.0, extra=""):
    w('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" fill="%s" stroke="%s" stroke-width="%.1f" %s/>' % (x, y, wd, ht, fill, stroke, width, extra))


def dot(x, y, r, fill, stroke=INK, width=1.0, extra=""):
    w('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="%s" stroke="%s" stroke-width="%.1f" %s/>' % (x, y, r, fill, stroke, width, extra))


def seg(x0, y0, x1, y1, stroke=INK, width=1.0, extra=""):
    w('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="%.1f" %s/>' % (x0, y0, x1, y1, stroke, width, extra))


def poly(points, fill, stroke=INK, width=1.0, extra=""):
    w('<polygon points="%s" fill="%s" stroke="%s" stroke-width="%.1f" %s/>' % (" ".join("%.1f,%.1f" % p for p in points), fill, stroke, width, extra))


def path(points, stroke, width, extra=""):
    w('<polyline points="%s" fill="none" stroke="%s" stroke-width="%.1f" %s/>' % (" ".join("%.1f,%.1f" % p for p in points), stroke, width, extra))


def arrow(points, colour, width=3.0, extra=""):
    path(points, colour, width, 'stroke-linejoin="round" stroke-linecap="round" ' + extra)
    (x0, y0), (x1, y1) = points[-2], points[-1]
    a = math.atan2(y1 - y0, x1 - x0)
    k = 2.2 + width
    tip = [(x1 + k * 0.6 * math.cos(a), y1 + k * 0.6 * math.sin(a)), (x1 - k * 1.6 * math.cos(a - 0.5), y1 - k * 1.6 * math.sin(a - 0.5)),
           (x1 - k * 1.6 * math.cos(a + 0.5), y1 - k * 1.6 * math.sin(a + 0.5))]
    poly(tip, colour, colour, 0.5)


def pawn(x, y, s=1.0, colour="#ffffff", turn=0.0):
    # A pawn seen from the side or behind, its feet at (x, y), 1.75 m tall at s = 2.4 where a metre is 26 px; `turn`
    # degrees tips it over about its feet.
    w('<g transform="rotate(%.1f %.1f %.1f)">' % (turn, x, y))
    w('<path d="M %.1f %.1f l %.1f %.1f l %.1f 0 z" fill="%s" stroke="%s" stroke-width="1"/>' % (x, y - 12 * s, -5 * s, 12 * s, 10 * s, colour, INK))
    dot(x, y - 14 * s, 4 * s, colour, INK, 1)
    w('</g>')


def head(x, y, r, colour):
    dot(x, y, r, colour, INK, 1)   # a pawn from above


def rook(x, y, s=1.0, lamp=None, turn=0.0, body=DEFENDER, straw=False, pole=True):
    # A rook sentry seen from the front, its foot at (x, y): 3 m tall, 78 px at s = 1.
    w('<g transform="rotate(%.1f %.1f %.1f)">' % (turn, x, y))
    if pole:
        seg(x + 17 * s, y - 2 * s, x + 17 * s, y - 96 * s, WOOD, 2.5 * s)
        poly([(x + 17 * s, y - 104 * s), (x + 13 * s, y - 94 * s), (x + 21 * s, y - 94 * s)], "#c9ced2", INK, 0.8)
    poly([(x - 17 * s, y), (x + 17 * s, y), (x + 13 * s, y - 8 * s), (x + 11 * s, y - 56 * s), (x - 11 * s, y - 56 * s), (x - 13 * s, y - 8 * s)], body, INK, 1.2)
    box(x - 16 * s, y - 66 * s, 32 * s, 10 * s, body, INK, 1.2)
    for k in (-1, 0, 1):
        box(x + k * 11.5 * s - 4.5 * s, y - 78 * s, 9 * s, 12 * s, body, INK, 1.2)
    if straw:
        for (dx, dy, a) in ((-12, -30, 200), (-9, -44, 170), (10, -22, 20), (12, -40, -10), (-3, -6, 100), (4, -58, 60), (-14, -14, 210), (2, -76, 80), (-8, -70, 120)):
            seg(x + dx * s, y + dy * s, x + dx * s + 13 * s * math.cos(math.radians(a)), y + dy * s - 13 * s * math.sin(math.radians(a)), STRAW, 2.4 * s)
    if lamp is not None:
        if lamp == "on":
            dot(x, y - 44 * s, 12 * s, "#ff6a4d", "none", 0, 'opacity="0.4"')
        dot(x, y - 44 * s, 5 * s, "#ff3b1f" if lamp == "on" else "#c9ced2", INK, 1)
    w('</g>')


def flag(x, y, colour=GREEN):
    seg(x, y, x, y - 14, INK, 1.2)
    poly([(x, y - 14), (x + 10, y - 10.5), (x, y - 7)], colour, INK, 0.8)


def begin(width, height):
    del out[:]
    w('<svg xmlns="http://www.w3.org/2000/svg" width="%d" height="%d" viewBox="0 0 %d %d" font-family="Malgun Gothic, Apple SD Gothic Neo, sans-serif">' % (width, height, width, height))
    box(0, 0, width, height, PAPER, "none", 0)


def end(name):
    w('</svg>')
    open(name, "w", encoding="utf-8", newline="\n").write("\n".join(out) + "\n")
    print("drawn", name)


# ================================================================ picture 1: where
K = 1.5
WALLT = 10.5


def P(x, z):
    return (x * K, z * K)


WALL1 = [P(-44, 25), P(-24, 11), P(24, 11), P(44, 25)]
WALL2W, WALL2E = [P(-44, 51), P(-11.6, 46)], [P(11.6, 38), P(44, 47)]
WALL3W, WALL3E = [P(-42, 64), P(-10, 70)], [P(10, 70), P(42, 64)]
TOWERS = [(-66, 42, 7.5), (-36, 21.75, 6.3), (36, 21.75, 6.3), (66, 42, 7.5), (-66, 81, 7.5), (66, 75, 7.5), (-63, 100.5, 7.5), (63, 100.5, 7.5)]
SPUR = 69.0


def on_line(p, q, x):
    return p[1] + (q[1] - p[1]) * (x - p[0]) / (q[0] - p[0])


def wall2_face(x):
    return on_line(WALL2E[0], WALL2E[1], x) if x > 0 else on_line(WALL2W[0], WALL2W[1], x)


def wall3_face(x):
    return on_line(WALL3W[0], WALL3W[1], x) if x < 0 else on_line(WALL3E[0], WALL3E[1], x)


def where(name):
    W, H = 1500, 900
    begin(W, H)
    S, X0, Y0 = 4.25, 36.0, 92.0

    def px(x):
        return X0 + (x + 72.0) * S

    def pz(z):
        return Y0 + (158.0 - z) * S

    def q(pt):
        return (px(pt[0]), pz(pt[1]))

    def rect(x0, x1, z0, z1, fill, stroke=INK, width=1.0, extra=""):
        box(px(x0), pz(z1), (x1 - x0) * S, (z1 - z0) * S, fill, stroke, width, extra)

    def wall(p, r, fill=SLATE):
        dx, dz = r[0] - p[0], r[1] - p[1]
        ln = math.hypot(dx, dz)
        n = (-dz / ln * WALLT, dx / ln * WALLT)
        poly([q(p), q(r), q((r[0] + n[0], r[1] + n[1])), q((p[0] + n[0], p[1] + n[1]))], fill, INK, 1.0)
        m = (-dz / ln * 1.5, dx / ln * 1.5)
        poly([q((p[0] + m[0], p[1] + m[1])), q((r[0] + m[0], r[1] + m[1])), q((r[0] + n[0], r[1] + n[1])), q((p[0] + n[0], p[1] + n[1]))], WALK, "none", 0)

    text(36, 40, "룩 성벽길 — 따라붙는 구간을 어디에 넣나", 24, "start", "bold")
    text(36, 66, "제안용 스케치 · 설계를 그린 것이지 게임 화면이 아니다 · 성의 크기는 지금 회색 상자(R866, 1.5배) 그대로 · 새 숫자는 손계산", 13, "start", "normal", GREY)

    # the spur, the ditch, the bailey
    rect(-SPUR, SPUR, -18, 153, GRASS, INK, 1.2)
    poly([q((-SPUR, 76.5 + WALLT)), q((-17.4, 69 + WALLT)), q((-17.4, 87.9)), q((17.4, 87.9)), q((17.4, 57 + WALLT)), q((SPUR, 71 + WALLT)),
          q((SPUR, 95.5)), q((15, 105)), q((-15, 105)), q((-SPUR, 95))], ROCK, "none", 0)
    text(px(44), pz(86), "바위 해자", 11, "middle", "normal", "#5d5347")
    text(px(-52), pz(49), "아래뜰", 11, "middle", "normal", "#55703a")
    text(px(46), pz(127), "안뜰", 11, "middle", "normal", "#55703a")
    text(px(-46), pz(-9), "성 앞 비탈 (입구)", 11, "middle", "normal", "#55703a")
    # the walls
    for a, b in ((WALL1[0], WALL1[1]), (WALL1[1], WALL1[2]), (WALL1[2], WALL1[3]), (WALL2W[0], WALL2W[1]), (WALL2E[0], WALL2E[1]),
                 (WALL3W[0], WALL3W[1]), (WALL3E[0], WALL3E[1])):
        wall(a, b)
    rect(0, 15, 4.5, 16.5, SLATE)                                  # the outer gate
    rect(-17.4, 17.4, 53.1, 87.9, SLATE)                            # the great tower
    for c in range(9):
        for r in range(9):
            rect(-16.2 + c * 3.6, -12.6 + c * 3.6, 54.3 + r * 3.6, 57.9 + r * 3.6, "#f2e8d2" if (c + r) % 2 else "#a4927a", "none", 0)
    rect(-15, 15, 105, 123, SLATE)                                  # the inner gatehouse
    rect(-13.5, 13.5, 106.5, 121.5, WALK, "none", 0)
    for s in (-1, 1):
        dot(px(s * 9.75), pz(105), 6 * S, SLATE, INK, 1.0)
    rect(-21, 21, 147, 153, SLATE)                                  # the keep
    rect(-3, 3, 123, 147, WALK, INK, 1.0)                           # the keep bridge
    for (x, z, r) in TOWERS:
        dot(px(x), pz(z), r * S, SLATE, INK, 1.0)
    text(px(12), pz(149), "본성", 12, "middle", "bold", "#ffffff")
    text(px(4), pz(99), "안 문루", 11, "middle", "normal", INK)
    # the devices
    rect(-30, -2, 7.5, 16.5, "#c9b28c", "none", 0)                   # the attackers' mound
    for x in (-26, -22, -18, -14, -10, -6):
        seg(px(x), pz(11), px(x), pz(17.5), ORANGE, 3.0)
    for i in range(5):
        for j in range(3):
            rect(i * 3, i * 3 + 3, 18 + j * 3, 21 + j * 3, "#f2e8d2" if (i + j) % 2 else "#7d6649", INK, 0.4)
    for x in (21.0, 28.5):
        seg(px(x), pz(33), px(x), pz(wall2_face(x) - 3), PURPLE, 1.2, 'stroke-dasharray="4 3"')
        rect(x - 3, x + 3, 27, 33, "#d9c6ea", PURPLE, 1.4)
    for c in (2, 6):
        seg(px(-16.2 + (c + .5) * 3.6), pz(55), px(-16.2 + (c + .5) * 3.6), pz(86), PURPLE, 2.0)
    for r in (3, 6):
        seg(px(-16), pz(54.3 + (r + .5) * 3.6), px(16), pz(54.3 + (r + .5) * 3.6), PURPLE, 2.0)
    for x in (-45.0, -36.75):
        seg(px(x), pz(wall2_face(x) + 6), px(x), pz(wall3_face(x) + 7), WOOD, 2.0)
    dot(px(-45), pz(87.7), 3.75 * S, "#d9c6ea", PURPLE, 1.4)
    dot(px(-36.75), pz(86), 1.6 * S, "#f6dcc6", ORANGE, 1.6)
    seg(px(-15), pz(108.3), px(-15), pz(113.7), ORANGE, 5.0)
    # the three places looked at (under the way)
    w('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="%s" fill-opacity="0.3" stroke="%s" stroke-width="3.5"/>' % (px(0), pz(135), 9.5 * S, 15.5 * S, GOLD, GOLD))
    w('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="none" stroke="%s" stroke-width="2" stroke-dasharray="6 4" transform="rotate(-11 %.1f %.1f)"/>'
      % (px(-25.5), pz(108), 8.2 * S, 5.5 * S, DARK, px(-25.5), pz(108)))
    w('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="none" stroke="%s" stroke-width="2" stroke-dasharray="6 4" transform="rotate(-9 %.1f %.1f)"/>'
      % (px(-31), pz(78.5), 13 * S, 5.2 * S, DARK, px(-31), pz(78.5)))
    # the way
    mid1 = 22.5
    way = [(0, 0.75), (-8, 1.5), (-14, 2.0), (-14, 19.5), (-0.8, mid1), (15.8, mid1), (21, mid1), (21, 61.8), (19.6, 63.3), (7.2, 63.3), (3.6, 70.5),
           (-3.6, 70.5), (-10.8, 74.1), (-19.6, 74.1), (-43.5, 82.6), (-45, 87.7), (-45, 95.5), (-43.5, 103.9), (-18, 111), (-13.5, 111), (0, 123), (0, 146)]
    arrow([q(p) for p in way], CARPET, 3.0)
    for (n, x, z) in (("①", -18, 4.5), ("②", 7.5, 30.5), ("③", 33.5, 44), ("④", 0, 79.5), ("⑤", -40.9, 92.5), ("⑥", -21, 119.5)):
        dot(px(x), pz(z), 10, "#ffffff", CARPET, 1.6)
        text(px(x), pz(z) + 5, n, 14, "middle", "bold", CARPET)
    text(px(-5), pz(149), "출구", 12, "end", "bold", "#ffffff")
    for (s, x, z, anchor) in (("공성 사다리", -21.5, 4.5, "end"), ("살인 구멍", 4, 30.5, "end"), ("공성탑", 37, 44, "start"), ("룩의 훈련장", 0, 49.5, "middle"),
                              ("룩 · 나이트 기중기", -32, 92.5, "start"), ("왕의 깃발", -21, 125, "middle")):
        text(px(x), pz(z) + 4, s, 11, anchor, "normal", INK, HALO)
    # checkpoints 6 and 7
    flag(px(-6), pz(114), GREEN)
    flag(px(1.2), pz(143), GREEN)
    # the callouts
    seg(px(-9.5), pz(138), px(-14), pz(138), GOLD, 2.0)
    text(px(-15), pz(141), "가 · 본성 다리", 16, "end", "bold", "#8a6410")
    text(px(-15), pz(141) + 18, "권함 — 여기에 넣는다", 12, "end", "bold", "#8a6410")
    text(px(-15), pz(141) + 35, "앞뒤에 체크포인트가 이미 있다", 11, "end", "normal", INK)
    text(px(-35.5), pz(114.5), "나 · 안 성벽 길", 12, "end", "bold", DARK, HALO)
    seg(px(-40), pz(73.5), px(-44), pz(64.5), DARK, 1.2)
    text(px(-44), pz(61), "다 · 가운데 성벽 길", 12, "middle", "bold", DARK, HALO)
    # scale and legend
    text(px(-67), pz(-14.5), "↑ 북 (들어가는 방향)", 11, "start", "normal", GREY)
    box(px(27), pz(8.5), 165, 84, PAPER, INK, 0.8, 'opacity="0.94"')
    seg(px(29), pz(5.5), px(35), pz(5.5), CARPET, 3.0)
    text(px(37), pz(5.5) + 4, "지금의 길 (한 줄)", 11)
    flag(px(31.5), pz(1.5) + 6, GREEN)
    text(px(37), pz(1.5) + 4, "체크포인트 6 · 7", 11)
    dot(px(32), pz(-2.5), 5, "#d9c6ea", PURPLE, 1.2)
    text(px(37), pz(-2.5) + 4, "움직이며 실어 가는 것", 11)
    seg(px(29), pz(-7.2), px(49), pz(-7.2), INK, 2.0)
    for x in (29, 49):
        seg(px(x), pz(-6.2), px(x), pz(-8.2), INK, 2.0)
    text(px(51), pz(-7.2) + 4, "20 m", 11)

    # ---- the right column
    RX = 706
    y = 108
    text(RX, y, "1. 지금 — 뒤쪽 절반에는 선두를 붙잡는 것이 없다", 17, "start", "bold")
    y = lines(RX, y + 26, [
        "· ③ 공성탑만 사람을 묶는다 — 두 대가 15.8초마다 번갈아 떠나, 그 사이에 온 사람은 같이 건넌다.",
        "· 그 뒤(④ 훈련장 → ⑤ 기중기 → ⑥ 깃발 → 다리)는 전부 박자와 손놀림이다.",
        "· ⑤ 잘하는 사람은 나이트를 잡고 기다림 없이 건넌다(룩 기중기는 15.3초에 한 번).",
        "· ⑥ 돌풍(8초)은 간격을 8초 단위로 끊을 뿐, 평균은 그대로다.",
        "· 깃발 꼭대기 → 출구는 약 42 m를 그냥 달린다. 장치가 하나도 없다.",
    ], 13, 21)
    # the lead, beat by beat
    y += 14
    text(RX, y, "2. 따라가 보기 — 10초 앞서 들어온 선두는 몇 초 앞서 나가나", 17, "start", "bold")
    GX, GY, GW, GH = RX + 34, y + 22, 700, 190
    box(GX, GY, GW, GH, "#ffffff", GREY, 0.8)
    stops = ["입구", "①", "②", "③", "④", "⑤", "⑥", "다리 앞", "출구"]

    def gx(i):
        return GX + 30 + i * (GW - 60) / (len(stops) - 1.0)

    def gy(v):
        return GY + GH - 18 - v * (GH - 36) / 18.0

    for v in (0, 5, 10, 15):
        seg(GX, gy(v), GX + GW, gy(v), "#e3ddd0", 0.8)
        text(GX - 6, gy(v) + 4, "%d초" % v, 10, "end", "normal", GREY)
    for i, s in enumerate(stops):
        text(gx(i), GY + GH + 15, s, 12, "middle", "bold" if s in ("다리 앞", "출구") else "normal")
    # luck's spread after the periodic gates (now)
    for i, lo, hi in ((3, 0, 15.8), (4, 0, 15.8), (5, 0, 15.8), (6, 8, 16), (7, 8, 16)):
        seg(gx(i), gy(lo), gx(i), gy(hi), "#b9b2a6", 5.0, 'stroke-linecap="round" opacity="0.55"')
    seg(gx(8) - 7, gy(8), gx(8) - 7, gy(16), "#b9b2a6", 5.0, 'stroke-linecap="round" opacity="0.55"')
    path([(gx(i), gy(LEAD)) for i in range(8)] + [(gx(8) - 7, gy(LEAD))], GREY, 2.5, 'stroke-dasharray="7 4"')
    seg(gx(8) + 7, gy(0), gx(8) + 7, gy(LEAD), GOLD, 5.0, 'stroke-linecap="round" opacity="0.45"')
    path([(gx(i), gy(LEAD) - 3) for i in range(8)] + [(gx(8) + 7, gy(A_GAP))], GOLD, 3.2, 'stroke-linejoin="round"')
    dot(gx(8) + 7, gy(A_GAP), 5, GOLD, INK, 1)
    dot(gx(8) - 7, gy(LEAD), 5, GREY, INK, 1)
    text(gx(0) - 10, gy(LEAD) - 12, "지금: 평균 10초 그대로 나간다 (점선)", 12, "start", "bold", GREY, HALO)
    text(gx(8) - 2, gy(A_GAP) + 17, "다리에 넣으면(안 A): 평균 %.1f초" % A_GAP, 12, "end", "bold", "#8a6410", HALO)
    text(gx(4), gy(2.4), "굵은 띠 = 운에 따라 벌어지는 폭", 10, "middle", "normal", GREY, HALO)
    y = GY + GH + 34
    y = lines(RX, y + 8, [
        "· 본성 다리에 넣으면: 10초 앞선 선두가 평균 %.1f초 앞서 나가고, 열 번에 %d번은 둘째에게 추월당한다." % (A_GAP, round(A_PASSED * 10)),
        "· 10초를 고스란히 지키는 판은 백 번에 %d번쯤이다(%s 줄을 한 번도 안 틀릴 때)." % (round(A_CLEAN * 100), KOR[A_ROWS]),
        "· 둘만 달리는 단순한 셈이다. 사람이 달려 본 적은 없다.",
    ], 13, 21)
    # the three places
    y += 12
    text(RX, y, "3. 어디에 — 세 자리를 견줘 봤다", 17, "start", "bold")
    y += 16
    rows = [
        ("가", "본성 다리 (맨 끝, 지금 24 m)", "권함", "#8a6410",
         ["출구 바로 앞이라 뭉친 채로 다음 미니게임에 들어간다. 지금 비어 있는 길이고, 다른 장치를 하나도 옮기지 않는다.",
          "앞뒤에 체크포인트가 이미 있다 — 틀려도 다리 위에서, 건넌 뒤에는 떨어져도 다시 건너지 않는다."]),
        ("나", "안 성벽 길 (기중기 뒤 · 깃발 앞)", "제외", GREY,
         ["빈 길이 12 m쯤이라 줄이 셋밖에 안 들어간다(여덟 번에 한 번은 선두가 안 틀리고 통과).",
          "서서 고를 자리가 나이트가 내려앉는 자리와 겹친다. 넓히려면 기중기 둘을 옮겨야 한다."]),
        ("다", "가운데 성벽 길 (훈련장 뒤 · 기중기 앞)", "제외", GREY,
         ["구간의 한가운데다 — 그 뒤로 기중기 · 깃발 · 다리(약 50초)가 남아 잘하는 선두가 다시 벌린다."]),
    ]
    for (key, place, verdict, col, why) in rows:
        hgt = 30 + 19 * len(why)
        box(RX, y, 770, hgt, "#fff8e1" if key == "가" else "#ffffff", col, 2.0 if key == "가" else 0.8)
        text(RX + 12, y + 21, key, 15, "start", "bold", col)
        text(RX + 38, y + 21, place, 14, "start", "bold", INK)
        text(RX + 758, y + 21, verdict, 14, "end", "bold", col)
        lines(RX + 38, y + 41, why, 12, 19)
        y += hgt + 8
    end(name)


# ================================================================ picture 2: what
def bridge_top(X, Y, kind):
    # The keep bridge from above, north up: BRIDGE_NEW at 9.6 px a metre.
    s = 9.6
    L, Wd = BRIDGE_NEW
    cx = X + 140
    top = Y + 3.6 * s
    rows, pitch = (A_ROWS, A_PITCH) if kind == "A" else (B_ROWS, B_PITCH)

    def bz(z):
        return top + (L - z) * s

    box(cx - 104, bz(L + 3.6), 208, 3.6 * s, SLATE, INK, 1.0)                  # the keep
    box(cx - 14, bz(L + 3.6), 28, 3.6 * s, DARK, INK, 1.0)
    text(cx - 96, bz(L + 1.3), "본성", 11, "start", "bold", "#ffffff")
    text(cx + 22, bz(L + 1.3), "문 = 출구", 11, "start", "bold", "#ffffff")
    box(cx - 104, bz(0), 208, 5.0 * s, SLATE, INK, 1.0)                        # the gatehouse roof's edge
    text(cx - 96, bz(-3.1), "문루 지붕", 11, "start", "bold", "#ffffff")
    flag(cx + 10, bz(-3.6), GREEN)
    text(cx + 24, bz(-3.1), "체크포인트 6", 10, "start", "bold", "#ffffff")
    box(cx - Wd * .5 * s, bz(L), Wd * s, L * s, WALK, INK, 1.2)                # the deck
    flag(cx - 4, bz(L - 3.4), GREEN)
    seg(cx + 8, bz(L - 2.4), cx + Wd * .5 * s + 26, bz(L - 2.4), GREEN, 0.8)
    text(cx + Wd * .5 * s + 29, bz(L - 2.4) + 4, "체크포인트 7", 10, "start", "bold", GREEN)
    for k in range(rows):
        z = FIRST + k * pitch
        y = bz(z)
        if kind == "A":
            z0 = max(0.0, z - 0.4 - 3.2)
            box(cx - Wd * .5 * s + 1, bz(z - 0.4), Wd * s - 2, (z - 0.4 - z0) * s, "#cfe6c9", "none", 0, 'opacity="0.8"')   # where they stand and pick
            for (x0, x1) in ((-Wd * .5, -2 - A_DOOR * .5), (-2 + A_DOOR * .5, 2 - A_DOOR * .5), (2 + A_DOOR * .5, Wd * .5)):
                box(cx + x0 * s, y - 0.4 * s, (x1 - x0) * s, 0.8 * s, SLATE, INK, 0.8)
            for sgn in (-1, 1):
                w('<path d="M %.1f %.1f a %.1f %.1f 0 0 %d 0 %.1f z" fill="%s" stroke="%s" stroke-width="0.8"/>'
                  % (cx + sgn * Wd * .5 * s, y - 1.3 * s, 1.3 * s, 1.3 * s, 1 if sgn > 0 else 0, 2.6 * s, SLATE, INK))
                dot(cx + sgn * (Wd * .5 + 0.5) * s, y, 0.6 * s, DEFENDER, INK, 0.8)
        else:
            box(cx - Wd * .5 * s + 1, y + 0.2 * s, Wd * s - 2, 1.5 * s, "#cfe6c9", "none", 0, 'opacity="0.8"')
            for sgn in (-1, 1):
                box(cx + (sgn * 2 - B_SHIELD * .5) * s, y - 0.2 * s, B_SHIELD * s, 0.4 * s, WOOD, INK, 0.8)
        text(cx - Wd * .5 * s - (22 if kind == "A" else 10), y + 4, "%d" % (k + 1), 11, "end", "bold", GREY)
    text(cx - Wd * .5 * s - (22 if kind == "A" else 10), bz(FIRST + rows * pitch - 1.4), "줄", 11, "end", "bold", GREY)
    if kind == "B":
        for sgn in (-1, 0, 1):
            arrow([(cx + sgn * 20, bz(L) + 3), (cx + sgn * 20, bz(L) + 26)], RED, 1.4)
        text(cx - Wd * .5 * s - 10, bz(L) + 22, "쇠뇌 ↓", 11, "end", "bold", RED)
    dx = cx + Wd * .5 * s + (24 if kind == "A" else 14)
    seg(dx, bz(FIRST), dx, bz(FIRST + pitch), INK, 1.0)
    for z in (FIRST, FIRST + pitch):
        seg(dx - 3, bz(z), dx + 3, bz(z), INK, 1.0)
    text(dx + 6, bz(FIRST + pitch * .5) + 4, "%.1f m" % pitch, 10)
    head(cx + 1.2 * s, bz(1.0), 0.3 * s + 1.0, "#ffffff")
    text(cx + 1.2 * s + 8, bz(1.0) + 4, "폰", 10)
    ly = bz(-5.0) + 22
    box(cx - 104, ly - 9, 12, 10, "#cfe6c9", GREY, 0.6)
    text(cx - 88, ly, "줄 앞마다 서서 고르는 자리" if kind == "A" else "방패 뒤 = 숨는 자리 (두 명)", 11)
    if kind == "A":
        dot(cx - 98, ly + 15, 5, DEFENDER, INK, 0.8)
        text(cx - 88, ly + 19, "초소의 룩 — 줄마다 하나가 진짜", 11)
    else:
        box(cx - 104, ly + 12, 12, 5, WOOD, INK, 0.6)
        text(cx - 88, ly + 19, "화살받이 방패 — 줄마다 하나가 짚", 11)
    text(cx - 104, ly + 38, "다리 폭 %d m · 길이 %d m (지금 %d · %d m)" % (Wd, L, BRIDGE_NOW[1], BRIDGE_NOW[0]), 11, "start", "normal", GREY)


FH = 250   # a scene's frame


def gate_scene(x, y, state):
    # One row seen from the south (looking along the bridge): 26 px a metre. `state` 0 picking, 1 wrong, 2 after.
    m = 26.0
    cx, ground = x + 165, y + 150
    box(x + 1, y + 1, 328, FH - 2, SKY, "none", 0, 'rx="6"')
    wl, wr, top = cx - 4 * m, cx + 4 * m, ground - 3.2 * m
    box(wl, ground, wr - wl, FH - (ground - y) - 1, WALK, "none", 0)           # the deck in front of the row
    seg(wl, ground, wl, y + FH - 1, INK, 1.6)
    seg(wr, ground, wr, y + FH - 1, INK, 1.6)
    doors = (cx - 2 * m, cx + 2 * m)
    left, right = cx - 5.0 * m, cx + 5.0 * m
    for bx, sgn in ((left, -1), (right, 1)):                                    # the sentry boxes, corbelled out over the drop
        poly([(bx - 1.0 * m, ground), (bx + 1.0 * m, ground), (bx - sgn * 1.0 * m, ground + 34)], "#7b8c99", INK, 1.0)
        box(bx - 1.0 * m, ground - 0.3 * m, 2.0 * m, 0.3 * m, SLATE, INK, 1.0)
    box(wl, top, wr - wl, ground - top, SLATE, INK, 1.2)
    for k in range(9):
        box(wl + k * (wr - wl) / 9.0 + 3, top - 9, (wr - wl) / 9.0 - 6, 9, SLATE, INK, 1.0)
    for d in doors:
        box(d - A_DOOR * .5 * m, ground - 2.5 * m, A_DOOR * m, 2.5 * m, "#f6efe0", INK, 1.2)
    foot = ground - 0.3 * m
    text(x + 10, y + 18, "남쪽에서 본 방책 한 줄", 10, "start", "normal", GREY)
    if state == 0:
        rook(left, foot, 1.0, "off")
        rook(right, foot, 1.0, "off")
        for d in doors:
            text(d, top - 16, "?", 26, "middle", "bold", RED, HALO)
        pawn(cx - 1.85 * m, ground + 42, 2.4, "#ffffff", -12)
        pawn(cx - 0.75 * m, ground + 64, 2.4, DARK)
        arrow([(cx - 1.0 * m, ground + 24), (cx - 1.75 * m, ground + 2)], RED, 2.2)
        text(cx - 0.45 * m, ground + 18, "밀어 넣기", 12, "start", "bold", RED, HALO)
        pawn(cx + 1.5 * m, ground + 66, 2.4, "#ffffff")
        pawn(cx + 2.85 * m, ground + 60, 2.4, DARK)
        text(cx + 2.15 * m, ground + 90, "“네가 먼저 가”", 12, "middle", "normal", INK)
        seg(cx + 3.55 * m, ground + 60, cx + 3.55 * m, ground + 60 - 1.75 * m, GREY, 1.0)
        text(cx + 3.62 * m, ground + 44, "1.75 m", 9, "start", "normal", GREY)
    elif state == 1:
        arrow([(left + 22, ground - 1.25 * m), (doors[0] - 30, ground - 1.25 * m)], PURPLE, 1.8, 'stroke-dasharray="5 4"')
        rook(doors[0], ground, 1.0, "on", 0.0, DEFENDER, False, False)
        seg(doors[0] - 8, ground - 42, doors[0] + 60, ground + 8, WOOD, 3.0)
        text(doors[0], top - 14, "!", 30, "middle", "bold", RED, HALO)
        rook(right, foot, 1.0, "off")
        for k in range(4):
            seg(doors[0] + 34 + k * 6, ground + 14 + k * 6, doors[0] + 62 + k * 8, ground + 30 + k * 9, RED, 1.4, 'opacity="0.7"')
        pawn(cx + 0.3 * m, ground + 78, 2.4, "#ffffff", 112)
        pawn(cx + 2.0 * m, ground + 72, 2.4, DARK, 22)
        pawn(cx + 3.1 * m, ground + 62, 2.4, DARK, -6)
        text(cx - 3.7 * m, ground + 84, "되날림 약 6 m", 12, "start", "bold", RED, HALO)
    else:
        rook(doors[0], ground, 1.0, "on", 0.0, DEFENDER, False, False)
        seg(doors[0] - 34, ground - 30, doors[0] + 34, ground - 30, WOOD, 3.0)
        text(doors[0], top - 14, "막힘", 14, "middle", "bold", RED, HALO)
        text(doors[1], top - 14, "열림", 14, "middle", "bold", GREEN, HALO)
        rook(wr - 16, ground + 68, 0.85, None, -90, "#8b93a0", True, False)      # the dummy, fallen out of its box onto the deck
        text(wr - 50, ground + 95, "쓰러진 허수아비", 11, "middle", "normal", INK)
        arrow([(doors[1], ground + 44), (doors[1], ground - 34)], GREEN, 2.4)
        pawn(doors[1], ground - 3, 1.8, DARK)
        pawn(doors[1] - 16, ground + 34, 2.4, "#ffffff")
        pawn(doors[1] - 44, ground + 62, 2.4, DARK)
        pawn(doors[1] - 80, ground + 90, 2.4, "#ffffff")
        text(cx - 3.8 * m, ground + 22, "뒷사람은", 12, "start", "normal", INK)
        text(cx - 3.8 * m, ground + 39, "열린 문으로", 12, "start", "normal", INK)


def volley_scene(x, y, state):
    # One row from above, north (the keep, the crossbows) up: 24 px a metre. `state` 0 the bell, 1 the volley, 2 after.
    m = 24.0
    cx = x + 165
    box(x + 1, y + 1, 328, FH - 2, SKY, "none", 0, 'rx="6"')
    box(cx - 4 * m, y + 1, 8 * m, FH - 2, WALK, "none", 0)
    for sgn in (-1, 1):
        seg(cx + sgn * 4 * m, y + 1, cx + sgn * 4 * m, y + FH - 1, INK, 2.0)
    row = y + 104
    shields = (cx - 2 * m, cx + 2 * m)
    text(x + 10, y + 18, "위에서 봄", 10, "start", "normal", GREY)
    text(x + 320, y + 18, "↑ 본성(쇠뇌)", 10, "end", "normal", GREY)

    def shield(sx, burst=False, bolts=0):
        if burst:
            for (dx, dy, a) in ((-20, 2, 20), (-6, 12, -35), (9, 5, 60), (20, 15, 10), (-14, 22, 80), (4, 26, -20), (16, 30, 45)):
                seg(sx + dx, row + dy, sx + dx + 11 * math.cos(math.radians(a)), row + dy + 11 * math.sin(math.radians(a)), STRAW, 3.0)
            seg(sx - B_SHIELD * .5 * m, row, sx - B_SHIELD * .5 * m + 9, row, WOOD, 4.0)
            seg(sx + B_SHIELD * .5 * m - 9, row, sx + B_SHIELD * .5 * m, row, WOOD, 4.0)
        else:
            box(sx - B_SHIELD * .5 * m, row - 4, B_SHIELD * m, 8, WOOD, INK, 1.0)
        for k in range(bolts):
            bx = sx - B_SHIELD * .5 * m + 6 + k * (B_SHIELD * m - 12) / max(1, bolts - 1)
            seg(bx, row - 4, bx + (k % 3 - 1) * 2, row - 20, DARK, 1.6)
            seg(bx + (k % 3 - 1) * 2 - 3, row - 20, bx + (k % 3 - 1) * 2 + 3, row - 20, RED, 1.6)

    def bolts_in(sx, to):
        for dx in (-14, 0, 14):
            arrow([(sx + dx, y + 28), (sx + dx, to)], RED, 1.5)

    if state == 0:
        for sx in shields:
            shield(sx)
            text(sx, row - 14, "?", 24, "middle", "bold", RED, HALO)
        text(cx, y + 46, "종 — 1초 뒤 일제사격", 13, "middle", "bold", RED, HALO)
        head(shields[0] - 8, row + 15, 8, "#ffffff")
        arrow([(shields[0] - 30, y + 214), (shields[0] - 12, row + 30)], GREY, 1.6, 'stroke-dasharray="4 3"')
        head(shields[1] + 6, row + 15, 8, DARK)
        arrow([(shields[1] + 36, y + 218), (shields[1] + 12, row + 30)], GREY, 1.6, 'stroke-dasharray="4 3"')
        head(cx - 8, y + 206, 8, DARK)
        head(cx + 14, y + 224, 8, "#ffffff")
        text(cx, y + 184, "뒷사람은 지켜본다", 12, "middle", "normal", INK)
    elif state == 1:
        shield(shields[0], False, 5)
        bolts_in(shields[0], row - 24)
        head(shields[0] - 8, row + 15, 8, "#ffffff")
        text(shields[0], row + 44, "버팀", 13, "middle", "bold", GREEN, HALO)
        shield(shields[1], True)
        bolts_in(shields[1], row + 40)
        for k in range(4):
            seg(shields[1] - 12 + k * 8, row + 54, shields[1] - 12 + k * 8, row + 84, RED, 1.4, 'opacity="0.7"')
        w('<ellipse cx="%.1f" cy="%.1f" rx="13" ry="8" fill="%s" stroke="%s" stroke-width="1" transform="rotate(25 %.1f %.1f)"/>' % (shields[1] + 2, row + 100, DARK, INK, shields[1] + 2, row + 100))
        text(shields[1] + 34, row + 6, "뚫림", 13, "start", "bold", RED, HALO)
        text(shields[1], row + 130, "앞 줄로 되밀림", 12, "middle", "bold", RED, HALO)
    else:
        shield(shields[0], False, 9)
        shield(shields[1], True)
        text(shields[0], row - 30, "화살이 박힌 방패", 12, "middle", "bold", GREEN, HALO)
        text(shields[1], row - 30, "터진 짚 과녁", 12, "middle", "bold", RED, HALO)
        head(shields[0] - 10, row + 15, 8, DARK)
        head(shields[0] + 10, row + 15, 8, "#ffffff")
        head(shields[0] - 4, row + 62, 8, "#ffffff")
        head(shields[0] + 14, row + 82, 8, DARK)
        head(shields[0] - 12, row + 104, 8, DARK)
        text(shields[0] + 36, row + 70, "두 명씩만 숨는다", 12, "start", "normal", INK)
        text(shields[0] + 36, row + 87, "→ 뒤에 줄이 선다", 12, "start", "normal", INK)


def stats(x, y, rows):
    for i, (k, v) in enumerate(rows):
        text(x, y + i * 21, k, 12.5, "start", "bold", GREY)
        text(x + 112, y + i * 21, v, 12.5, "start", "normal", INK)


def ideas(name):
    W, H = 1500, 1350
    begin(W, H)
    text(36, 40, "룩 성벽길 — 본성 다리에 무엇을 넣나 (안 둘)", 24, "start", "bold")
    text(36, 66, "제안용 스케치 · 설계를 그린 것이지 게임 화면이 아니다 · 숫자는 손계산 · 사람이 달려 본 적 없음 · 흰 폰 = 백 팀, 검은 폰 = 흑 팀", 13, "start", "normal", GREY)
    FX, PH = 392, 608

    # ---------------- A
    Y = 92
    box(24, Y, 1452, PH, "#fff8e1", GOLD, 2.5, 'rx="10"')
    text(44, Y + 34, "안 A (권함) — 허수아비 수비대", 21, "start", "bold", "#8a6410")
    text(44, Y + 60, "본성 다리를 방책 %s 줄이 가로막고, 줄마다 문이 둘 · 문 옆 초소마다 룩이 하나 서 있다. 하나는 숨죽인 진짜 수비병, 하나는 똑같이 꾸민 허수아비다." % KOR[A_ROWS], 14)
    bridge_top(44, Y + 84, "A")
    for i, (cap, sub) in enumerate((
            ("① 고른다", ["두 룩은 똑같이 생겼고 꼼짝도 않는다.", "문 앞에 무리가 뭉친다 — 상대를 밀어 넣어 본다."]),
            ("② 틀리면", ["진짜 룩이 문으로 미끄러져 들어와 되날린다.", "약 %d초를 잃고, 날아간 폰이 뒷무리를 덮친다." % A_COST]),
            ("③ 남는 것", ["깨어난 룩은 그 판 내내 등불을 켜고 문을 막는다.", "반대쪽 허수아비는 쓰러진 채 — 뒷사람은 그리로."]))):
        fx = FX + i * 362
        gate_scene(fx, Y + 84, i)
        box(fx, Y + 84, 330, FH, "none", GREY, 1.0, 'rx="6"')
        text(fx + 2, Y + 84 + FH + 22, cap, 15, "start", "bold")
        lines(fx + 2, Y + 84 + FH + 43, sub, 12.5, 19, "#4a433c")
    stats(FX, Y + 84 + FH + 106, [
        ("누가 하나", "수비병 룩 — ①에서 사다리를 밀던 그 룩들. 룩답게 곧게 미끄러져 문을 막는다(④ 훈련장에서 본 움직임)."),
        ("폰이 하는 것", "서서 고르기 · 지켜보기 · 밀어 넣기 — 앞의 여섯 비트(오르기 · 발 디딤 · 타기 · 피하기 · 뛰어 붙기 · 바람 속 오르기)에 없던 것."),
        ("선두 혼자면", "평균 %.0f번 틀려 약 %d초를 잃는다(구간의 %d %%). %s 줄을 다 맞힐 확률 %.1f %%." % (A_ROWS * .5, A_ALONE, round(A_ALONE / A_SECTION * 100), KOR[A_ROWS], A_CLEAN * 100)),
        ("10초 앞선 선두", "평균 %.1f초 앞서 나간다. 열 번에 %d번은 둘째가 앞지른다. 다 드러난 뒤에 온 사람은 %d초에 걸어서 지난다." % (A_GAP, round(A_PASSED * 10), A_KNOWN)),
        ("구제(쉬운 길)", "훈련 끝 — 깨어난 룩이 전부 초소로 물러나 창을 세운다. 문이 모두 열리고 새로 놓는 것은 없다."),
        ("걸리는 점", "다리 위에 두 갈래 줄이 %s이라는 꼴은 대계단의 유리 다리와 닮았다. 다리를 24 → 30 m, 폭 6 → 8 m로 늘린다." % KOR[A_ROWS]),
        ("구간 시간", "혼자 달릴 때 약 2분 30초 → 약 %s (열두 명 약 %s)." % (clock(A_SECTION), clock(A_SECTION * CROWD))),
    ])

    # ---------------- B
    Y = 92 + PH + 24
    box(24, Y, 1452, PH, "#ffffff", GREY, 1.2, 'rx="10"')
    text(44, Y + 34, "안 B — 쇠뇌와 화살받이 방패", 21, "start", "bold")
    text(44, Y + 60, "본성 망루의 쇠뇌가 %.1f초마다 다리를 쓸고(솜뭉치 화살, 종이 먼저 울린다), 다리에는 화살받이 방패가 %s 줄 · 줄마다 둘. 하나는 참나무, 하나는 똑같이 칠한 짚 과녁이다." % (B_PERIOD, KOR[B_ROWS]), 14)
    bridge_top(44, Y + 84, "B")
    for i, (cap, sub) in enumerate((
            ("① 종이 울리면", ["1초 안에 다음 줄의 방패 하나를 골라 그 뒤로.", "사수는 폰이 숨은 방패만 쏜다 — 숨어 봐야 안다."]),
            ("② 틀리면", ["짚 과녁은 뚫린다. 앞 줄로 되밀려 넘어진다.", "한 번의 사격(%.1f초)을 잃는다." % B_COST]),
            ("③ 남는 것", ["버틴 방패에는 화살이 박혀 남고 짚 과녁은 터진 채.", "누구나 한 번의 사격에 한 줄씩만 나아간다."]))):
        fx = FX + i * 362
        volley_scene(fx, Y + 84, i)
        box(fx, Y + 84, 330, FH, "none", GREY, 1.0, 'rx="6"')
        text(fx + 2, Y + 84 + FH + 22, cap, 15, "start", "bold")
        lines(fx + 2, Y + 84 + FH + 43, sub, 12.5, 19, "#4a433c")
    stats(FX, Y + 84 + FH + 106, [
        ("누가 하나", "본성 망루의 수비병 룩들이 쇠뇌를 쏜다. 방패는 공격조(폰)가 세워 둔 것."),
        ("폰이 하는 것", "뛰어 숨기 · 고르기 — 박자가 있어 A보다 바쁘다. 질주해도 한 번의 사격에 한 줄이라 얻는 것이 없다."),
        ("선두 혼자면", "평균 %.1f번 틀려 약 %d초를 잃는다(구간의 %d %%). %s 줄을 다 맞힐 확률 %.1f %%." % (B_ROWS * .5, round(B_ALONE), round(B_ALONE / B_SECTION * 100), KOR[B_ROWS], B_CLEAN * 100)),
        ("10초 앞선 선두", "평균 %.1f초 앞서 나간다. 열 번에 %d번은 둘째가 앞지른다. 다 드러난 뒤에도 건너는 데 약 %d초(누구나)." % (B_GAP, round(B_PASSED * 10), round(B_KNOWN))),
        ("구제(쉬운 길)", "사수들이 쇠뇌를 내려놓는다. 방패는 그대로 서 있고 다리를 그냥 걸어간다."),
        ("걸리는 점", "숨어서 피하기는 천문대(행성 그림자), 쏘는 탑은 작전실(포탑)과 닮았다 — 같은 판에 나올 수 있다. 방패 뒤에 두 명뿐이라 열두 명이면 줄이 길다."),
        ("구간 시간", "혼자 달릴 때 약 2분 30초 → 약 %s (열두 명 약 %s) — 대계단(2분 37초 · 2분 56초)보다 길어진다." % (clock(B_SECTION), clock(B_SECTION * CROWD))),
    ])
    end(name)


def numbers(name):
    rows = [
        "rampart_catchup_sketch.py 가 셈한 값 (손계산 모형 - 사람이 달려 본 적 없음)",
        "",
        "지금 본성 다리: %d m x %d m, 건너는 데 %.1f초" % (BRIDGE_NOW[0], BRIDGE_NOW[1], NOW_CROSS),
        "제안 다리: %d m x %d m" % BRIDGE_NEW,
        "안 A  줄 %d, 줄 사이 %.1f m, 한 번도 안 틀릴 확률 %.1f %%" % (A_ROWS, A_PITCH, A_CLEAN * 100),
        "안 B  줄 %d, 줄 사이 %.1f m, 한 번도 안 틀릴 확률 %.1f %%" % (B_ROWS, B_PITCH, B_CLEAN * 100),
        "",
        "안 A  한 번 틀린 값 %.1f초 / 선두 혼자 기대 손실 %.1f초 / 다 드러난 뒤 지나는 시간 %.1f초" % (A_COST, A_ALONE, A_KNOWN),
        "안 A  10초 앞선 선두 -> 평균 %.2f초 앞, 둘째가 앞지를 확률 %.0f %%, 10초 그대로일 확률 %.1f %%" % (A_GAP, A_PASSED * 100, A_KEPT * 100),
        "안 A  구간 시간(혼자) %.0f초 = %s, 열두 명 %.0f초 = %s, 기대 손실은 구간의 %.0f %%" % (A_SECTION, clock(A_SECTION), A_SECTION * CROWD, clock(A_SECTION * CROWD), A_ALONE / A_SECTION * 100),
        "",
        "안 B  사격 주기 %.1f초 / 선두 혼자 기대 손실 %.1f초 / 다 드러난 뒤 지나는 시간 %.1f초" % (B_PERIOD, B_ALONE, B_KNOWN),
        "안 B  10초 앞선 선두 -> 평균 %.2f초 앞, 둘째가 앞지를 확률 %.0f %%, 사격 횟수 차이 그대로일 확률 %.1f %%" % (B_GAP, B_PASSED * 100, B_KEPT * 100),
        "안 B  구간 시간(혼자) %.0f초 = %s, 열두 명 %.0f초 = %s, 기대 손실은 구간의 %.0f %%" % (B_SECTION, clock(B_SECTION), B_SECTION * CROWD, clock(B_SECTION * CROWD), B_ALONE / B_SECTION * 100),
    ]
    open(name, "w", encoding="utf-8", newline="\n").write("\n".join(rows) + "\n")
    print("\n".join(rows))


folder = sys.argv[1]
where(os.path.join(folder, "rampart_catchup_where.svg"))
ideas(os.path.join(folder, "rampart_catchup_ideas.svg"))
numbers(os.path.join(folder, "rampart_catchup_numbers.txt"))

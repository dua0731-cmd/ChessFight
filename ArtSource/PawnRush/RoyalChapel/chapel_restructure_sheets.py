# 3-6 Royal Chapel - the picture of the recommended restructure (option A, the nave crossed twice as an X; R1186, 2026-12-23).
#
# One sheet: the new plan with every beat's place, coloured by what becomes of the course that is built now (kept, kept but
# changed, new, removed), the same from the side, the built map with what goes, the pace over time, and the two beats the
# user brought - the font's whirlpool and the rose window's bridge of light - drawn from chapel_restructure_model.py's own
# numbers (the panes shown lit are the ones its light falls on at that moment). A drawn design: nobody has run any of it.
#
# Usage (needs numpy; Blender's own Python has it): python -I -X utf8 chapel_restructure_sheets.py <out.svg> [--png]
import io, json, math, os, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import chapel_restructure_model as M

OPTION = json.load(io.open(os.path.join(HERE, "chapel_restructure_options.json"), encoding="utf-8"))["options"][0]
WAY, LEGS = OPTION["way"], OPTION["legs"]
INK, PAPER, GREY, STONE, FLOOR, WALL = "#2b2622", "#fbf6ea", "#6b6258", "#d9d2c2", "#ece5d6", "#8a5a36"
NEW, CHANGE, KEEP, FREE, GONE = "#7d4aa8", "#cf7f14", "#237a8c", "#978b7b", "#c8472f"
STATUS = {"new": NEW, "change": CHANGE, "change2": CHANGE, "keep": KEEP, "free": FREE}
WATER, GOLD, GLASS = "#8fcfd6", "#d9b24a", ["#d8433f", "#f0b429", "#3f7fd0", "#8d55c4", "#2f9e78", "#ef7f3a"]
W, H = 1560, 2112
out = []


def add(s): out.append(s)
def esc(s): return str(s).replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def T(x, y, s, size=13, anchor="start", weight="normal", fill=INK, halo=False):
    h = ' stroke="%s" stroke-width="3.5" stroke-linejoin="round" paint-order="stroke"' % PAPER if halo else ""
    add('<text x="%.1f" y="%.1f" font-size="%g" text-anchor="%s" font-weight="%s" fill="%s"%s>%s</text>' % (x, y, size, anchor, weight, fill, h, esc(s)))


def B(x, y, w, h, fill="none", stroke="none", sw=1.0, rx=0, op=1.0, dash=None):
    add('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" rx="%g" fill="%s" stroke="%s" stroke-width="%g" opacity="%g"%s/>' % (
        x, y, w, h, rx, fill, stroke, sw, op, ' stroke-dasharray="%s"' % dash if dash else ""))


def C(x, y, r, fill="none", stroke="none", sw=1.0, op=1.0, dash=None):
    add('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="%s" stroke="%s" stroke-width="%g" opacity="%g"%s/>' % (
        x, y, r, fill, stroke, sw, op, ' stroke-dasharray="%s"' % dash if dash else ""))


def L(pts, stroke=INK, sw=2.0, dash=None, op=1.0):
    add('<polyline points="%s" fill="none" stroke="%s" stroke-width="%g" stroke-linejoin="round" stroke-linecap="round" opacity="%g"%s/>' % (
        " ".join("%.1f,%.1f" % p for p in pts), stroke, sw, op, ' stroke-dasharray="%s"' % dash if dash else ""))


def G(pts, fill, stroke="none", sw=1.0, op=1.0):
    add('<polygon points="%s" fill="%s" stroke="%s" stroke-width="%g" opacity="%g"/>' % (" ".join("%.1f,%.1f" % p for p in pts), fill, stroke, sw, op))


def head(a, b, colour, size=9.0):
    t = math.atan2(b[1] - a[1], b[0] - a[0])
    G([(b[0] + 2 * math.cos(t), b[1] + 2 * math.sin(t))] + [(b[0] - size * math.cos(t + k), b[1] - size * math.sin(t + k)) for k in (-.5, .5)], colour)


def arrow(pts, colour, sw=2.4, size=9.0, dash=None):
    L(pts, colour, sw, dash)
    head(pts[-2], pts[-1], colour, size)


def arc(cx, cy, r, a0, a1, n=24):
    """Points on a circle, degrees from north (up on the sheet), clockwise."""
    return [(cx + r * math.sin(math.radians(a0 + (a1 - a0) * i / n)), cy - r * math.cos(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


def pawn(x, y, s, dark=False, lean=0.0):
    """A pawn standing with its feet at (x, y); s pixels a metre, the pawn is 1.01 m tall. Never drawn under 9 px."""
    h = max(1.01 * s, 9.0)
    f, k = ("#3b3a3f", "#c8472f") if dark else ("#ffffff", "#2f6fc0")
    G([(x + lean * h, y - h * .68), (x - h * .27, y), (x + h * .27, y)], f, INK, .8)
    C(x + lean * h, y - h * .76, h * .24, f, INK, .8)
    L([(x + lean * h - h * .16, y - h * .55), (x + lean * h + h * .16, y - h * .55)], k, max(1.2, h * .09))


def badge(x, y, n, colour, r=11):
    C(x, y, r, "#ffffff", colour, 2.6)
    T(x, y + r * .42, n, r * 1.2, "middle", "bold", INK)


def flag(x, y):
    L([(x, y), (x, y - 13)], INK, 1.4)
    G([(x, y - 13), (x + 9, y - 10), (x, y - 7)], "#2f8a4e", INK, .6)


def para(x, y, rows, size=12.5, step=17, fill=INK):
    for r in rows:
        T(x, y, r, size, fill=fill)
        y += step
    return y


# ---------------------------------------------------------------- the light on the bridge, from the model
def pane(s, d, t, pattern, way):
    """(lit now, still holding, the colour of the petal) of the pane whose middle is at (s, d)."""
    def on(at):
        u, v = math.sqrt(2) * d, M.SUN * (M.REACH - s + d) - M.WINDOW_UP
        r = math.hypot(u, v)
        if r <= M.R_EYE:
            return "#fff3b8"
        k = math.floor((way * math.atan2(u, v) - M.omega() * at) / (2 * math.pi / M.PETALS) + .5) % M.PETALS
        return GLASS[k % 6] if M.R_IN <= r <= M.R_OUT and pattern[k] == "1" else None
    now = on(t)
    if now:
        return now, True
    for i in (1, 2, 3):
        was = on(t - M.CRACK * i / 3)
        if was:
            return was, False
    return None, False


def panes():
    n = int(M.LONG // M.CELL) + 1
    m = int(M.HALF / M.CELL)
    for i in range(n):
        for j in range(-m, m):
            yield i * M.CELL, min((i + 1) * M.CELL, M.LONG), j * M.CELL, (j + 1) * M.CELL


SHOWN, PATTERN, TURNS = 1.35, M.PATTERNS["한 장씩"], 1     # the moment, the shutters and the turning drawn on this sheet


def lattice(place, bold=1.0):
    """The bridge's panes through place(s, d) -> sheet: lit bright, just gone dark cracked, open otherwise."""
    for s0, s1, d0, d1 in panes():
        q = [place(s0, d0), place(s1, d0), place(s1, d1), place(s0, d1)]
        colour, now = pane((s0 // M.CELL + .5) * M.CELL, (d0 + d1) / 2, SHOWN, PATTERN, TURNS)
        if colour:
            G(q, colour, "none", 0, .82 if now else .3)
            if not now:
                c = place((s0 + s1) / 2, (d0 + d1) / 2)
                for p in (q[0], q[1], q[3]):
                    L([c, p], "#ffffff", 1.0 * bold)
        G(q, "none", "#a5822a", .9 * bold)


# ================================================================ the head
B(0, 0, W, H, PAPER)
T(50, 46, "왕실 예배당 다시 짜기 — 권장안 가. 신랑을 X자로", 26, weight="bold")
T(50, 74, "입구 → ① 세례반 소용돌이 → ② 고해실 회전 드럼 → ③ 촛농 미끄럼길 → ④ 오르간 파이프 벽 → ⑤ 장미창 빛다리 → ⑥ 종탑 · 진짜 종 → ⑦ 제단 → 출구", 15)
T(50, 97, "설계 그림이다. 숫자는 손계산과 모형에서 나왔고, 아무도 달려 보지 않았다. (R1186 · 2026-12-23)", 12.5, fill=GREY)
x = 50
for colour, name in ((NEW, "새로 넣는 코스"), (CHANGE, "고쳐서 남기는 코스"), (KEEP, "그대로 쓰는 코스(자리만 옮김)"), (GONE, "빼는 코스"), (FREE, "장치 없이 달리는 길")):
    L([(x, 118), (x + 30, 118)], colour, 6, "2 8" if colour == FREE else None)
    T(x + 38, 122.5, name, 13)
    x += 58 + len(name) * 12.2
flag(x + 4, 125)
T(x + 18, 122.5, "체크포인트", 13)

# ================================================================ the new plan
S, PX, PZ = 8.0, 60 + 29 * 8.0, 158 + 137 * 8.0
P = lambda x, z: (PX + x * S, PZ - z * S)
T(60, 152, "위에서 본 새 예배당 — 길 247 m (북쪽이 위)", 15, weight="bold")
G([P(a, b) for a, b in OPTION["room"]["poly"]], FLOOR, WALL, 4)
for z in range(44, 88, 4):                                            # the nave's chequer, faint
    for i, x0 in enumerate(range(-28, 4, 4)):
        if (i + z // 4) % 2:
            q = P(x0, z + 4)
            B(q[0], q[1], 4 * S, 4 * S, "#ddd3c0", op=.55)
for x0, x1, zs in ((-13, -3, (68, 71, 74)), (-20, 0, (83, 86)), (-6, 3, (52, 55))):
    for z in zs:
        q = P(x0, z + 1.1)
        B(q[0], q[1], (x1 - x0) * S, 1.1 * S, "#b98a5c", "#7d5a36", .8, 2, .75)
# the baptistery
fx, fz = P(0, 18)
C(fx, fz, 14 * S, "#efe6d2", WALL, 1.6)
C(fx, fz, 11.5 * S, WATER, "#4f8f98", 1.4)
for k in range(5):
    L(arc(fx, fz, (3 + 2 * k) * S, 40 * k, 40 * k + 210), "#ffffff", 1.6, op=.6)
stairs = [P(*p) for p in [(12.4 * math.sin(math.radians(a)), 18 + 12.4 * math.cos(math.radians(a))) for a in range(84, -1, -6)] + [(16 * math.sin(math.radians(a)), 18 + 16 * math.cos(math.radians(a))) for a in range(0, 85, 6)]]
G(stairs, STONE, "#8b8272", 1)
for a in range(6, 84, 6):
    L([P(12.4 * math.sin(math.radians(a)), 18 + 12.4 * math.cos(math.radians(a))), P(16 * math.sin(math.radians(a)), 18 + 16 * math.cos(math.radians(a)))], "#8b8272", .8)
q = P(-7, 35)
B(q[0], q[1], 14 * S, 3.4 * S, STONE, "#8b8272", 1.2)
q = P(-3, 7)
B(q[0], q[1], 6 * S, 7 * S, STONE, "#8b8272", 1.2)
for r, n, o in ((8.6, 12, 0), (4.5, 6, 15)):
    for k in range(n):
        a = math.radians(o + 360 / n * k)
        c = P(r * math.sin(a), 18 + r * math.cos(a))
        C(c[0], c[1], 1.5 * S, GOLD, "#8f6d1c", 1.2)
        C(c[0], c[1], .9 * S, "#eccb6c", "#8f6d1c", .5)
        C(c[0] + 4, c[1] - 3, 1.7, "#fffbe8", "#b98a3a", .6)
C(fx, fz, 1.6 * S, "#ffffff", "#8f6d1c", 1.6)
C(fx, fz, .7 * S, WATER)
# the drums in their screen
q = P(-9, 38.8)
B(q[0], q[1], 18 * S, 1.6 * S, "#9fb0bd", INK, 1)
for x0 in (-5.8, 0, 5.8):
    c = P(x0, 38)
    C(c[0], c[1], 2.4 * S, "#c9dfe4", KEEP, 2)
    L(arc(c[0], c[1], 1.6 * S, 20, 200), KEEP, 1.6)
    L([(c[0] - 2.2 * S, c[1]), (c[0] + 2.2 * S, c[1])], KEEP, 1.4)
# the wax slide
n45 = lambda x, z, d: P(x + d / math.sqrt(2), z + d / math.sqrt(2))   # d metres to the right of a north-westerly line
G([n45(0, 44, -4.5), n45(0, 44, 4.5), n45(-16.6, 60.6, 4.5), n45(-16.6, 60.6, -4.5)], "#f3d9a4", KEEP, 2)
for i in range(5):
    a = n45(-2.6 - 3 * i, 46.6 + 3 * i, -2.6 + (i % 3) * 2.6)
    G([(a[0], a[1] - 7), (a[0] - 4, a[1] + 1), (a[0], a[1] + 5), (a[0] + 4, a[1] + 1)], "#fffbe8", "#b98a3a", 1)
# the galleries, the organ
for x0, x1, z0, z1 in ((-29, -25, 47, 72), (1, 5, 75, 90)):
    q = P(x0, z1)
    B(q[0], q[1], (x1 - x0) * S, (z1 - z0) * S, STONE, "#8b8272", 1.4)
for i in range(7):
    q = P(-25, 60 + 1.6 * i + 1.4)
    B(q[0], q[1], 1.7 * S, 1.35 * S, "#e9b24f" if i != 3 else "#ef6a4f", "#7a4a12", 1, 2)
# the sun through the window onto the bridge
place = lambda s, d: P(M.BX0 + (s - d) / math.sqrt(2), M.BZ0 + (s + d) / math.sqrt(2))
G([P(5, 73), P(5, 89), place(4, 5.8), place(4, -5.8)], "#ffe9a0", op=.30)
G([place(0, M.HALF), place(M.LONG, M.HALF), place(M.LONG, -M.HALF), place(0, -M.HALF)], "#ffffff", op=.35)
lattice(place)
q = P(5, 89.2)
B(q[0], q[1], 1.8 * S, 16.4 * S, "#e7c65a", "#8f6d1c", 1.6)
for i in range(6):
    B(q[0] + 2, q[1] + 4 + i * 21, 1.8 * S - 4, 15, GLASS[i])
# the bell bridge
bx0, bz0, bx1, bz1 = .5, 85.0, -12.0, 115.0
bl = math.hypot(bx1 - bx0, bz1 - bz0)
bell = lambda s, d: P(bx0 + (bx1 - bx0) * s / bl - (bz1 - bz0) / bl * d, bz0 + (bz1 - bz0) * s / bl + (bx1 - bx0) / bl * d)
G([bell(0, 3.2), bell(bl, 3.2), bell(bl, -3.2), bell(0, -3.2)], "#f3e6c8", CHANGE, 2)
for s0 in (10.5, 22.0):
    for d in (-2.2, 0, 2.2):
        c = bell(s0 - 2.6, d)
        C(c[0], c[1], 5.5, GOLD, "#8f6d1c", 1.4)
    L([bell(s0, 3.2), bell(s0, -3.2)], "#58b7c4", 5)
# the altar
q = P(-18, 133)
B(q[0], q[1], 12 * S, 14 * S, "#f3e6c8", CHANGE, 2)
for i in range(4):
    a, b = P(-18, 119 + 1.5 * i), P(-6, 119 + 1.5 * i)
    L([a, b], CHANGE, 1)
q = P(-14.5, 131.6)
B(q[0], q[1], 5 * S, 2 * S, "#b9853c", INK, 1)
# the way
for a, b, status, _ in LEGS:
    L([P(p[0], p[2]) for p in WAY[a:b + 1]], "#ffffff", 7.5, op=.75)
for a, b, status, _ in LEGS:
    pts = [P(p[0], p[2]) for p in WAY[a:b + 1]]
    L(pts, STATUS[status], 4.4, "2 8" if status == "free" else None)
    if status != "free" and math.dist(pts[0], pts[-1]) > 60 and len(pts) == 2:
        head(pts[0], ((pts[0][0] + pts[1][0]) / 2, (pts[0][1] + pts[1][1]) / 2), STATUS[status], 12)
arrow([P(-12, 131), P(-12, 136.4)], CHANGE, 4.4, 13)
arrow([P(0, -1.2), P(0, 2)], INK, 4, 12)
T(PX + 14, PZ + 14, "입구", 13, weight="bold", halo=True)
T(P(-9.5, 0)[0], P(0, 135)[1], "출구", 13, weight="bold", halo=True)
for x0, z0 in ((3, 33), (-20, 64), (-27.5, 57), (3, 82), (-15.5, 117)):
    c = P(x0, z0)
    flag(c[0], c[1])
c = place(18.4, 0)
flag(c[0], c[1] + 4)
for n, (x0, z0, colour) in enumerate(((-8.6, 18, NEW), (6.6, 41.6, KEEP), (-9.2, 53.2, KEEP), (-21.4, 67.4, CHANGE), (-7.6, 72.6, NEW), (-4.6, 97.5, CHANGE), (-8.4, 128, CHANGE))):
    c = P(x0, z0)
    badge(c[0], c[1], n + 1, colour)
L([(60, PZ + 24), (60 + 10 * S, PZ + 24)], INK, 2)
for e in (60, 60 + 10 * S):
    L([(e, PZ + 20), (e, PZ + 28)], INK, 1.6)
T(66 + 10 * S, PZ + 28, "10 m", 12)

# the beats beside the plan
NOTES = [
    (128, CHANGE, "⑦ 제단", ["장미창을 신랑으로 옮기고, 여기에는 왕관 덮개를 둔다.", "장치 없는 마지막 달리기 — 계단에서 민다."]),
    (107, CHANGE, "⑥ 종탑 · 진짜 종 (따라잡는 곳)", ["다리 하나에 유리막 둘, 막마다 줄 셋.", "하나만 진짜 종이고, 금 간 종은 뒤로 던진다.", "진짜 종이 울리면 그 막은 판이 끝날 때까지", "열려 있다 — 앞사람이 찾은 길을 뒷사람이 그냥 간다."]),
    (84, NEW, "⑤ 장미창 빛다리 (가장 어려운 곳)", ["빛이 닿은 유리만 밟힌다. 빛은 가운데에서", "달리기보다 빠르다 — 질주를 아껴 둬야 따라간다.", "좁은 빛 위의 자리다툼, 밀리면 10 m 아래."]),
    (66, CHANGE, "④ 오르간 파이프 벽", ["서쪽 옆벽으로 옮긴다. 5.2 m씩 두 단.", "우는 파이프 앞에 매달리면 바람에 떨어진다."]),
    (52.5, KEEP, "③ 촛농 미끄럼길", ["대각선으로 놓을 뿐 그대로. 머리 위로", "빛다리와 거기서 떨어지는 폰이 보인다."]),
    (39, KEEP, "② 고해실 회전 드럼", ["세례당에서 나가는 문(그림의 초록 문 자리).", "넓은 물에서 흩어진 무리가 세 칸에 몰린다."]),
    (21, NEW, "① 세례반 소용돌이", ["바깥 접시는 시계 방향, 안쪽은 반대로 돈다.", "가운데 천사의 물기둥을 타면 발코니까지 한 번에.", "층계 안쪽에는 난간이 없어 밀리면 다시 물로."])]
for z, colour, name, rows in NOTES:
    y = PZ - z * S
    L([(P(18 if z < 41 else 7.6, 0)[0], y - 5), (446, y - 5)], colour, 1.2, "3 4")
    T(452, y, name, 14.5, weight="bold", fill=colour)
    para(452, y + 19, rows, 12.5, 17, "#4a433c")

# ================================================================ from the side
SX, SW, K = 850, 660, 660 / 137.0
SY = 372
U = lambda z, y: (SX + z * K, SY - y * K)
T(SX, 152, "옆에서 본 모습 — 두 번 건너는 신랑 (왼쪽이 입구)", 15, weight="bold")
G([U(0, -1.7), U(0, 16), U(41, 16), U(41, 30), U(90, 30), U(90, 26), U(113, 26), U(113, 24), U(134, 24), U(134, -4.4), U(41, -4.4), U(41, -1.7)], "#f4eedf", WALL, 2)
G([U(41, -3), U(134, -3), U(134, -4.4), U(41, -4.4)], "#cfc6b3")
G([U(6.5, -1.7), U(29.5, -1.7), U(29.5, -1.2), U(6.5, -1.2)], WATER)
L([U(6.5, -.6), U(29.5, -.6)], GOLD, 3, "11 5")
jet = [U(18 + 13.5 * i / 14, .5 + 7.6 * math.sin(math.pi * min(i / 14 * .74, 1)) * 1.0) for i in range(15)]
G([U(17.2, -1.7), U(18.8, -1.7), U(18.6, .5), U(17.4, .5)], GOLD, "#8f6d1c", 1)
G([U(31.6, 5), U(41, 5), U(44, 5), U(44, -3), U(41, -3), U(41, -1.7), U(31.6, -1.7)], STONE, "#8b8272", 1)
G([U(37.2, 5), U(38.8, 5), U(38.8, 12), U(37.2, 12)], "#c9dfe4", KEEP, 1.6)
G([U(44, 5), U(60.6, -3), U(44, -3)], "#f3d9a4", KEEP, 1.6)
C(U(81, 16)[0], U(81, 16)[1], 8.2 * K, "#f6e7b2", "#8f6d1c", 2, .9)
for k in range(M.PETALS):
    a = math.radians(360 / M.PETALS * k)
    G([(U(81, 16)[0] + r * K * math.sin(a + w), U(81, 16)[1] - r * K * math.cos(a + w)) for r, w in ((3.7, -.1), (8, -.2), (8, .2), (3.7, .1))], GLASS[k % 6] if PATTERN[k] == "1" else "#5b4a3a", op=.75)
B(U(60, 0)[0], U(0, 7.4)[1], 11 * K, 10.4 * K, "#e9b24f", "#7a4a12", 1.2, op=.85)
G([U(47, 7.4), U(90, 7.4), U(90, 6.8), U(47, 6.8)], STONE, "#8b8272", .8)
L([U(51, 7.4), U(77, 7.4)], NEW, 5)
G([U(85, 7.4), U(115, 10.4), U(119, 10.4), U(125, 12.4), U(134, 12.4), U(134, -3), U(113, -3), U(113, 9.6)], STONE, "#8b8272", .8)
for f in (10.5 / bl, 22 / bl):
    z, y = 85 + 30 * f, 7.4 + 3 * f
    L([U(z, y), U(z, y + 4)], "#58b7c4", 4)
    c = U(z - 2.4, y + 9)
    L([c, U(z - 2.4, y + 1.6)], "#7a5a2a", 1.2)
    G([(c[0] - 6, c[1] + 5), (c[0] - 3.5, c[1] - 6), (c[0] + 3.5, c[1] - 6), (c[0] + 6, c[1] + 5)], GOLD, "#8f6d1c", 1)
for a, b, status, _ in LEGS:
    L([U(p[2], p[1]) for p in WAY[a:b + 1]], STATUS[status], 3, "2 6" if status == "free" else None)
arrow(jet, "#3fa3b5", 2, 8, "5 4")
for n, (z, y, colour) in enumerate(((11, 1.4, NEW), (38, 14, KEEP), (53, 3.2, KEEP), (65.5, 2, CHANGE), (57, 10, NEW), (103, 13.4, CHANGE), (129, 15, CHANGE))):
    c = U(z, y)
    badge(c[0], c[1], n + 1, colour, 9)
for y in (-3, 5, 7.4, 12.4):
    T(SX - 8, U(0, y)[1] + 4, "%+g" % y, 10.5, "end", fill=GREY)
    L([U(-1, y), U(0, y)], GREY, 1)
T(U(81, 0)[0], U(0, 25.4)[1], "장미창", 11.5, "middle", fill=GREY, halo=True)
T(SX, SY + 40, "빛다리(+7.4)는 미끄럼길 끝(−2)보다 9.4 m 높다 — 뛰어내려 앞지를 수 없다(8 m 넘게 떨어지면 체크포인트로).", 12, fill="#4a433c")

# ================================================================ the built map: what stays, what goes
MY, MK = 520, 660 / 175.0
V = lambda z, x: (SX + z * MK, MY - x * MK)
T(SX, 444, "지금 맵에서 남길 것과 뺄 것 — 길 283 m (왼쪽이 입구)", 15, weight="bold")
B(SX, MY - 17 * MK, 660, 34 * MK, FLOOR, WALL, 2)
R = M.BUILT
BUILT = [("free", 0, 1), ("keep", 1, 2), ("free", 2, 3), ("keep", 3, 4), ("free", 4, 7), ("gone", 7, 9), ("free", 9, 11), ("gone", 11, 12), ("free", 12, 14), ("change", 14, 17),
         ("gone", 17, 20), ("gone", 20, 21), ("gone", 21, 24), ("change", 24, 25), ("change", 25, 28)]
for status, a, b in BUILT:
    pts = [V(R[i][2], R[i][0]) for i in range(a, b + 1)]
    if status == "gone":
        L(pts, GONE, 13, op=.22)
    L(pts, GONE if status == "gone" else STATUS[status], 4.4, "2 7" if status == "free" else None)
def cross(z, x):
    c = V(z, x)
    for k in (-1, 1):
        L([(c[0] - 7, c[1] - 7 * k), (c[0] + 7, c[1] + 7 * k)], GONE, 3.4)
for z, x in ((69, -4.6), (96.5, -3.4), (109, 15), (101, 5), (112, -15)):
    cross(z, x)
for z, x, name, status in ((15, 5.4, "드럼", "keep"), (33, 4.4, "미끄럼길", "keep"), (69, -11.5, "풀무 페달", "gone"), (93, -11, "성경책", "gone"), (124, 4.6, "오르간 벽", "change"),
                           (126, 13.4, "동쪽 회랑", "gone"), (87, 5, "다리 1", "gone"), (128, -14.8, "서쪽 회랑", "gone"), (150, -10.5, "다리 2(진짜 종)", "change"), (166, 4, "제단", "change")):
    c = V(z, x)
    T(c[0], c[1] + 4, name, 12, "middle", "bold", GONE if status == "gone" else STATUS[status], True)
y = 612
for name, colour, rows in (
        ("그대로 쓴다 (자리만 옮김)", KEEP, ["고해실 회전 드럼 · 촛농 미끄럼길"]),
        ("고쳐서 남긴다", CHANGE, ["오르간 파이프 벽 — 성가대 칸막이에서 신랑 옆벽으로", "진짜 종 — 유리막을 둘로, 진짜 종이 울리면 끝까지 열림", "제단 — 장미창을 신랑으로 보내고 계단만"]),
        ("뺀다", GONE, ["풀무 페달 — 위로 던지는 일을 천사의 물기둥이 맡는다", "성경책 투석기 — 셋째 던지기, 봇이 3초 만에 지나간다", "종탑 다리 1 — 빛다리가 그 자리를 대신한다", "동 · 서쪽 회랑 — 65 m를 그냥 걷는다"])):
    B(SX, y - 12, 5, 19 * (len(rows) + 1) - 4, colour)
    T(SX + 14, y + 2, name, 13.5, weight="bold", fill=colour)
    for r in rows:
        y += 19
        T(SX + 14, y + 2, "· " + r, 12.5, fill="#4a433c")
    y += 28

# ================================================================ the pace
QY, QH = 1010, 120
T(SX, 858, "한 사람이 지나는 흐름 — 약 140초, 열둘이면 약 155초 (손계산)", 15, weight="bold")
sys.stdout, keep = io.StringIO(), sys.stdout
numbers = []
font, light = M.font_report(numbers.append), dict(ride=16.2, run=16.2, turn=2 * math.pi / M.omega())
sys.stdout = keep
beats = [(name, move + sum(v for _, v in extra)) for name, move, extra in M.budget(font, light)]
TENSE = {"①": (3, NEW), "②": (3.4, KEEP), "③": (2.4, KEEP), "④": (3.6, CHANGE), "서": (1, FREE), "⑤": (5, NEW), "동": (1, FREE), "⑥": (4.2, CHANGE), "⑦": (3, CHANGE)}
FEEL = {"①": "흩어져 난장", "②": "몰림", "③": "질주", "④": "매달려 버팀", "⑤": "좁은 빛, 자리다툼", "⑥": "뒤가 따라잡음", "⑦": "마지막"}
x, kx = SX, 660 / sum(t for _, t in beats)
L([(SX, QY), (SX + 660, QY)], INK, 1.4)
for name, t in beats:
    v, colour = TENSE[name[0]]
    B(x + 1, QY - v / 5 * QH, t * kx - 2, v / 5 * QH, colour, op=.28 if colour != FREE else .18)
    L([(x + 1, QY - v / 5 * QH), (x + t * kx - 1, QY - v / 5 * QH)], colour, 3.4)
    if name[0] in FEEL:
        mid = x + t * kx / 2
        badge(mid, QY - 15, "①②③④⑤⑥⑦".index(name[0]) + 1, colour, 9)
        if t > 12:
            T(mid, QY - v / 5 * QH + 19, FEEL[name[0]], 12, "middle", "bold", colour)
            T(mid, QY - v / 5 * QH + 35, "약 %d초" % round(t), 11.5, "middle", fill="#4a433c")
        else:
            T(mid, QY - v / 5 * QH - 7, FEEL[name[0]], 11.5, "middle", "bold", colour, True)
    x += t * kx
for t in range(0, 141, 20):
    if t * kx <= 660:
        L([(SX + t * kx, QY), (SX + t * kx, QY + 5)], INK, 1)
        T(SX + t * kx, QY + 18, "%d초" % t, 10.5, "middle", fill=GREY)
y = para(SX, 1056, [
    "몸싸움 자리: 접시와 안쪽 난간 없는 층계(앞) · 드럼 앞(앞) · 오르간의 바람 없는 끝줄(가운데) · 빛다리의",
    "늘 켜진 가운데 섬(가운데) · 진짜 종 앞(뒤) · 제단 계단(뒤). 막대 높이는 긴장의 크기(손으로 매김)."], 12.5, 18, "#4a433c")
para(SX, y + 8, ["층계 25 m가 장치 없이 이어지는 가장 긴 길이다(지금 맵은 35 m). 장치 없는 길을 모두 더하면",
                 "지금 283 m 가운데 150 m(53 %) → 새 구조 247 m 가운데 89 m(36 %)."], 12.5, 18, "#4a433c")

# ================================================================ the font
Y0 = 1300
B(50, Y0, 716, H - Y0 - 40, "#fffdf6", NEW, 2, 8)
T(70, Y0 + 34, "① 세례반 소용돌이 — 주신 코스를 우리 움직임에 맞춘 모습", 17, weight="bold", fill=NEW)
F, cx, cy = 13.2, 262, Y0 + 262
C(cx, cy, 14 * F, "#efe6d2", WALL, 2)
C(cx, cy, 11.5 * F, WATER, "#4f8f98", 1.6)
for k in range(6):
    L(arc(cx, cy, (2.6 + 1.7 * k) * F, 55 * k, 55 * k + 170), "#ffffff", 2, op=.65)
for r, n, o in ((8.6, 12, 0), (4.5, 6, 15)):
    for k in range(n):
        a = math.radians(o + 360 / n * k)
        c = (cx + r * F * math.sin(a), cy - r * F * math.cos(a))
        G([(c[0] + (1.5 + (.13 if j % 2 else -.05)) * F * math.cos(math.pi * j / 9), c[1] + (1.5 + (.13 if j % 2 else -.05)) * F * math.sin(math.pi * j / 9)) for j in range(18)], GOLD, "#8f6d1c", 1.2)
        C(c[0], c[1], .95 * F, "#eccb6c", "#8f6d1c", .7)
        C(c[0] + 6, c[1] - 6, 3, "#fffbe8", "#b98a3a", .8)
C(cx, cy, 1.6 * F, "#ffffff", "#8f6d1c", 2)
C(cx, cy, .9 * F, "#bfe9f2", "#3fa3b5", 1.5)
arrow(arc(cx, cy, 10.75 * F, 198, 262), "#3a5f2f", 3, 11)
arrow(arc(cx, cy, 6.35 * F, 110, 60), "#3a5f2f", 3, 11)
B(cx - 3 * F, cy + 11.7 * F, 6 * F, 3.2 * F, STONE, "#8b8272", 1.4)
T(cx, cy + 14 * F, "입구 발코니", 12, "middle", "bold")
B(cx - 5 * F, cy - 16.4 * F, 10 * F, 3 * F, STONE, "#8b8272", 1.4)
T(cx, cy - 14.4 * F, "출구 발코니 +5", 12, "middle", "bold")
B(cx + 11.4 * F, cy - 1.6 * F, 3 * F, 3.2 * F, STONE, "#8b8272", 1.4)
outer = arc(cx, cy, 8.6 * F, 180, 442)
L([(cx, cy + 12 * F), outer[0]] + outer, "#ffffff", 6, op=.7)
arrow([(cx, cy + 12 * F)] + outer + [(cx + 11.6 * F, cy)], NEW, 3.2, 11)
inner = arc(cx, cy, 4.5 * F, 172, 100, 10)
L([(cx + 1.2 * F, cy + 11.8 * F), (cx + 2.4 * F, cy + 8.2 * F)] + inner, "#ffffff", 6, op=.7)
arrow([(cx + 1.2 * F, cy + 11.8 * F), (cx + 2.4 * F, cy + 8.2 * F)] + inner + [(cx + 8.4 * F, cy + 1.4 * F), (cx + 11.6 * F, cy + .8 * F)], "#1f5a96", 3.2, 11)
arrow([(cx - .3 * F, cy - .6 * F), (cx - .6 * F, cy - 7 * F), (cx - .3 * F, cy - 13.4 * F)], GONE, 3.2, 12, "8 5")
arrow(arc(cx, cy, 15 * F, 84, 24), FREE, 3.4, 10)
T(cx + 15.6 * F, cy - 11 * F, "층계", 12, weight="bold", fill=GREY)
pawn(cx - 8.6 * F, cy + 4, F * 1.2)
pawn(cx - 7.4 * F, cy - 3.4 * F, F * 1.2, True)
pawn(cx + 4.6 * F, cy + 3, F * 1.2, True)
x = 520
T(x, Y0 + 72, "세 갈래 길", 14, weight="bold")
for i, (colour, a, b) in enumerate(((NEW, "바깥 접시로 돌기", "약 %d초 · 가장 쉽다" % round(font["outer"])), ("#1f5a96", "안쪽 접시로 거꾸로", "약 %d초 · 두 번 갈아탄다" % round(font["inner"])), (GONE, "천사의 물기둥 타기", "약 %d초 · 밀려나면 9초 손해" % round(font["geyser"])))):
    y = Y0 + 96 + 42 * i
    L([(x, y), (x + 24, y)], colour, 4, "8 5" if i == 2 else None)
    T(x + 32, y + 4, a, 13, weight="bold", fill=colour)
    T(x + 32, y + 21, b, 12, fill="#4a433c")
y = para(x, Y0 + 238, ["접시에 둘 이상 타면 무거운 쪽으로", "기울고, 가장자리가 미끄럽다."], 12.5, 18, "#4a433c")
para(x, y + 8, ["물기둥은 7초마다, 솟기 1초 전에", "천사의 물이 부글거린다. 물받이에는", "몇 명만 선다 — 여기가 가장 거칠다."], 12.5, 18, "#4a433c")
# the pool in section
D, gx, gy = 46.0, 96, Y0 + 626
T(70, Y0 + 486, "물 — 허리 깊이로 바꾼다", 14, weight="bold")
wx = lambda m: gx + m * D
wy = lambda m: gy - (m + 1.7) * D
B(wx(-.4), wy(-1.7), 13.3 * D, 13, "#cfc6b3", "#8b8272", 1)
B(wx(0), wy(-1.2), 12.9 * D, .5 * D, WATER, op=.75)
L([(wx(0), wy(-1.2)), (wx(12.9), wy(-1.2))], "#3f8d99", 2)
G([(wx(-.4), wy(-1.7)), (wx(-.4), wy(.1)), (wx(.5), wy(.1)), (wx(.5), wy(-1.7))], "#efe6d2", WALL, 1.6)
for m in (2.0, 7.4):
    G([(wx(m), wy(-.6)), (wx(m + 3), wy(-.6)), (wx(m + 2.6), wy(-1.35)), (wx(m + .4), wy(-1.35))], GOLD, "#8f6d1c", 1.4)
    B(wx(m + 2.3), wy(-.6) - 17, 9, 17, "#fffbe8", "#b98a3a", 1)
pawn(wx(2.9), wy(-.6), D, True)
pawn(wx(3.9), wy(-.6), D)
pawn(wx(6.1), wy(-1.7), D)
pawn(wx(6.98), wy(-1.62), D, True, .18)
L([(wx(7.1), wy(-1.0)), (wx(7.5), wy(-.62))], "#3b3a3f", 5)
arrow([(wx(11.3), wy(-1.45)), (wx(12.5), wy(-1.45))], "#ffffff", 3, 10)
T(wx(11.75), wy(-1.2) - 9, "물살", 12, "middle", "bold", "#2f6f7a")
T(wx(6.2), wy(-.45) - 14, "붙잡고 기어오른다", 11.5, "middle", "bold", NEW)
T(wx(.62), wy(-.2), "세례반 테", 11, "start", fill=GREY)
T(wx(5.45), wy(-1.2) - 6, "0.5 m", 11, "middle", fill="#2f6f7a")
para(70, gy + 38, [
    "지금 게임의 '물'은 뜨는 동안 걷기 · 잡기 · 오르기가 모두 막혀 있어, 그림처럼 접시를 붙잡고 기어오를 수 없다.",
    "그래서 허리 깊이의 웅덩이에 물살만 넣는다. 물에서 잡히는 것은 접시뿐이고, 테 · 물받이 · 발치는 매끈해서",
    "잡히지 않는다 — 물을 걸어 질러갈 수 없고, 접시로 다시 올라야 나간다.",
    "접시의 공전과 물기둥은 시계로 맞아 통신이 0이고, 기울기만 방장이 정해 접시마다 1바이트를 보낸다(18바이트)."], 12.5, 18, "#4a433c")

# ================================================================ the bridge of light
X0 = 786
B(X0, Y0, 724, H - Y0 - 40, "#fffdf6", NEW, 2, 8)
T(X0 + 20, Y0 + 34, "⑤ 장미창 빛다리 — 창의 꽃잎이 다리 위의 길이 된다", 17, weight="bold", fill=NEW)
# the window, as a pawn on the bridge sees it
F, cx, cy = 10.2, X0 + 118, Y0 + 176
C(cx, cy, 9 * F, "#7a5a2a", INK, 1.6)
C(cx, cy, 8.3 * F, "#e9ddb8")
for k in range(M.PETALS):
    mid = TURNS * (M.omega() * SHOWN + k * 2 * math.pi / M.PETALS)
    w = math.pi / M.PETALS * .93
    pts = [(cx - r * F * math.sin(mid + e), cy - r * F * math.cos(mid + e)) for r, e in ((3.7, -w), (5.8, -w), (7.7, -w * .8), (8.2, 0), (7.7, w * .8), (5.8, w), (3.7, w))]
    G(pts, GLASS[k % 6] if PATTERN[k] == "1" else "#4b3a2b", "#8f6d1c", 1.2)
C(cx, cy, 3.5 * F, "#b98a3a", "#7a5a2a", 1.2)
C(cx, cy, 1.6 * F, "#fff3b8", "#8f6d1c", 1.4)
arrow([(cx - 9.9 * F * math.sin(a), cy - 9.9 * F * math.cos(a)) for a in [math.radians(20 + 5 * i) for i in range(13)]], INK, 2.6, 10)
T(cx, cy + 11.2 * F, "장미창 (다리에서 본 모습)", 12.5, "middle", "bold")
para(X0 + 20, cy + 11.2 * F + 24, ["색유리 꽃잎과 어두운 셔터가 바퀴처럼", "%d초에 한 바퀴 돈다. 셔터 무늬 넷과" % round(2 * math.pi / M.omega()), "도는 방향은 판마다 달라진다."], 12.5, 18, "#4a433c")
# the bridge, its start at the foot
F, bx, by = 11.4, X0 + 366, Y0 + 520
at = lambda s, d: (bx - d * F, by - s * F)
B(bx - 7.5 * F, by, 15 * F, 26, STONE, "#8b8272", 1.4)
T(bx, by + 18, "서쪽 회랑 (출발)", 12, "middle", "bold")
B(bx - 7.5 * F, by - M.LONG * F - 26, 15 * F, 26, STONE, "#8b8272", 1.4)
T(bx, by - M.LONG * F - 9, "동쪽 회랑 (도착)", 12, "middle", "bold")
lattice(at, 1.3)
c0, c1 = at(20.6, 2), at(16.4, -2)
arrow([at(9, 7.4), at(27, 7.4)], "#3a5f2f", 3, 11)
arrow([at(27, -7.4), at(9, -7.4)], "#3a5f2f", 3, 11)
for s, d, dark in ((17.4, 4.3, False), (19.2, 3.6, True), (20.4, 5.0, False), (18.2, .9, True), (18.8, -.7, False), (5.2, 2.4, True), (3.2, 1.0, False)):
    c = at(s, d)
    pawn(c[0], c[1] + 5, F * 1.25, dark)
x = X0 + 482
T(x, Y0 + 72, "빛의 빠르기", 14, weight="bold")
for i, (a, b) in enumerate((("끝 쪽", "%.1f m/s" % M.patch_speed(math.radians(165))), ("가운데", "%.1f m/s" % M.patch_speed(math.pi / 2)), ("시작 쪽", "%.1f m/s" % M.patch_speed(math.radians(15))))):
    T(x, Y0 + 94 + 19 * i, a, 12.5, fill="#4a433c")
    T(x + 62, Y0 + 94 + 19 * i, b, 12.5, weight="bold", fill=NEW)
T(x, Y0 + 154, "(달리기 2.5 · 질주 3.6)", 12, fill=GREY)
y = para(x, Y0 + 184, ["앞으로 가는 빛과 되돌아오는", "빛이 두 줄로 갈라진다. 되돌아", "오는 줄을 타면 뒤로 실려 간다."], 12.5, 18, "#4a433c")
y += 10
T(x, y, "가운데 섬", 14, weight="bold")
y = para(x, y + 20, ["창 한가운데 작은 장미는 셔터가", "가리지 않아 가운데 네 칸은 늘", "켜져 있다. 숨을 고르는 자리이자", "중간 체크포인트 — 그래서 가장", "많이 싸우는 곳이다."], 12.5, 18, "#4a433c")
y += 10
T(x, y, "빛이 떠난 칸", 14, weight="bold")
y = para(x, y + 20, ["0.6초 금이 갔다가 사라진다.", "빛과 빛 사이는 뛰어 건널 수", "없을 만큼 벌어진다."], 12.5, 18, "#4a433c")
# why the window hangs on the far wall
F, ox, oy = 3.0, X0 + 40, Y0 + 742
q = lambda x, z: (ox + (x + 29) * F, oy - (z - 44) * F)
B(q(-29, 92)[0], q(-29, 92)[1], 34 * F, 48 * F, FLOOR, WALL, 2)
a, b = q(-25, 51), q(1, 77)
mid = q(-12, 64)
G([mid] + [(mid[0] + 72 * math.sin(math.radians(g)), mid[1] - 72 * math.cos(math.radians(g))) for g in range(-1, 92, 6)], "#ffe28a", op=.75)
arrow([a, b], NEW, 5, 11)
B(q(5, 89)[0] - 3, q(5, 89)[1], 7, 16 * F, GOLD, INK, 1)
B(q(-29, 73)[0] - 4, q(-29, 73)[1], 7, 16 * F, "none", GONE, 2, dash="4 3")
T(q(5, 81)[0] + 10, q(5, 81)[1] + 4, "이 안의 창", 12, weight="bold", fill=NEW)
T(q(-29, 92)[0], q(0, 92)[1] - 8, "창의 자리", 13, weight="bold")
pawn(mid[0], mid[1] + 4, 11)
para(X0 + 222, Y0 + 606, [
    "그림처럼 출발 쪽 왼쪽 벽(붉은 점선)에 걸면 창은 시작에서 왼쪽 61°, 가운데에서는",
    "132°로 등 뒤다. 달리는 사람의 눈(노란 부채꼴, 좌우 46°)에 들어오지 않아 못 읽는다.",
    "다리 끝 너머 벽에 걸면 끝까지 정면이다 — 고개만 들면 다음 빛이 보인다.",
    "",
    "모형으로 재면(점프 없이, 아무도 밀지 않을 때) 어느 무늬에서든 건널 수 있다.",
    "질주를 섞으면 12 ~ 17초, 달리기만 하면 16 ~ 21초. 바퀴를 23초에 한 바퀴까지",
    "빠르게 돌려도 길이 남아 난이도를 올릴 여유가 있다. 떨어지면 반쪽(섬 또는",
    "서쪽 회랑)에서 다시 — 약 7초를 잃는다.",
    "셔터와 빛은 시계와 씨앗만으로 정해져 통신이 0바이트다(쓰신 규격 그대로)."], 12.5, 18, "#4a433c")

svg = '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 %d %d" width="%d" height="%d" font-family="Malgun Gothic, Apple SD Gothic Neo, sans-serif">\n%s\n</svg>\n' % (W, H, W, H, "\n".join(out))
target = os.path.abspath(sys.argv[1])
io.open(target, "w", encoding="utf-8", newline="\n").write(svg)
print("drawn %s (%d x %d)" % (target, W, H))
if "--png" in sys.argv[2:]:
    edge = next(b for b in (r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe", r"C:\Program Files\Microsoft\Edge\Application\msedge.exe", "/usr/bin/chromium") if os.path.exists(b))
    png = os.path.splitext(target)[0] + ".png"
    subprocess.run([edge, "--headless", "--disable-gpu", "--hide-scrollbars", "--force-device-scale-factor=2", "--window-size=%d,%d" % (W, H), "--screenshot=" + png, "file:///" + target.replace("\\", "/")],
                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=120)
    print("drawn %s" % png if os.path.exists(png) else "no PNG")

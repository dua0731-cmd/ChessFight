# Sketches for the device proposal of the 1-4 Knight Stables (structure C, the horseshoe stable, R1056).
# Ten device ideas for the six beat places, where the two teams clash, a rough time line of the recommended set,
# and two hidden-answer (catch-up) candidates. Sketches only - the plan is knight_stables_options.json (option C);
# the new numbers are rough and live in this one file; nothing here is in the game.
#
#   python knight_stables_ideas.py <out folder>
#
# Writes R1056_KnightStables_Ideas.svg, R1056_KnightStables_CatchUp.svg and knight_stables_ideas_numbers.txt.
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
OPTIONS = os.path.join(HERE, "knight_stables_options.json")

# ---------------------------------------------------------------- the numbers (one place)
RUN = 2.5            # m/s, a pawn's run
CROWD = 1.12         # twelve players (numbers.md)
LEAD = 10.0          # s, the lead followed through
KICK_ROWS, KICK_COST = 5, 7.0     # A: rows of knight pairs on the gatehouse bridge; s lost when bucked off
KICK_KNOWN = 1.4                  # s per row to climb over the known-good knight once everything is shown
HOOK_ROWS, HOOK_COST = 6, 7.0     # B: rows of harness hooks on the wing-end tower; s lost when a hook gives way

# The recommended set, stretch by stretch: (label, first way point, last way point, device, extra seconds).
# Extra seconds are a guess at what the device adds for an ordinary runner once the catch-up rows are known.
STRETCHES = [
    ("① 밑단", 0, 3, "가 목 빼는 나이트", 3.0),
    ("①→② 오르기", 3, 6, "다 건초 더미 계단", 4.0),
    ("② 다락", 6, 8, "라 건초 구멍", 3.0),
    ("내려오기", 8, 11, "", 0.0),
    ("③ 조련장", 11, 13, "바 L자로 뛰는 나이트", 5.0),
    ("④ 지붕", 13, 18, "오르기 + 아 굴뚝 불티", 6.0),
    ("⑤ 탑", 18, 19, "차 마구를 걷는 벽", 4.0),
    ("⑥ 다리", 19, 23, "따라붙는 구간 A", KICK_ROWS * KICK_KNOWN),
]


def binom(n, k):
    return math.comb(n, k) / 2.0 ** n


def follow(n, c, lead=LEAD):
    # Two runners, the first `lead` seconds ahead; each pick is wrong half the time for whoever is in front and the
    # one behind walks through what is known. Expected gap on leaving, chance of being caught (catch-up.md).
    gap = sum(binom(n, k) * max(0.0, lead - k * c) for k in range(n + 1))
    caught = sum(binom(n, k) for k in range(n + 1) if k * c >= lead)
    return gap, caught


def stretch_times():
    d = json.load(open(OPTIONS, encoding="utf-8"))
    way = [o for o in d["options"] if o.get("recommended")][0]["way"]
    out = []
    for label, a, b, device, extra in STRETCHES:
        dist = sum(math.dist(way[i], way[i + 1]) for i in range(a, b))
        out.append((label, dist, dist / RUN, device, extra))
    return out


TIMES = stretch_times()
DIST = sum(t[1] for t in TIMES)
SOLO = sum(t[2] + t[4] for t in TIMES)           # an ordinary runner, catch-up rows known
SECTION = SOLO
KICK_GAP, KICK_CAUGHT = follow(KICK_ROWS, KICK_COST)
HOOK_GAP, HOOK_CAUGHT = follow(HOOK_ROWS, HOOK_COST)
KICK_ALONE = KICK_ROWS * 0.5 * KICK_COST
HOOK_ALONE = HOOK_ROWS * 0.5 * HOOK_COST

# ---------------------------------------------------------------- svg helpers
INK = "#3a2a1c"
PAPER = "#faf5ea"
COL = {"orange": "#e07a2e", "violet": "#8a5bb5", "green": "#8fbf7f", "red": "#c0392b", "wood": "#b98a5a",
       "hay": "#e2c15a", "sand": "#efe0b8", "stone": "#d9d2c3", "cream": "#f4ecd8", "roof": "#8c5a3c",
       "sky": "#eaf1f5", "white": "#ffffff", "smoke": "#a9a39a", "keep": "#2f8a4e", "note": "#6a5f52"}


def esc(s):
    return str(s).replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def wrap(s, n):
    out, cur = [], ""
    for word in s.split(" "):
        if cur and len(cur) + 1 + len(word) > n:
            out.append(cur)
            cur = word
        else:
            cur = word if not cur else cur + " " + word
    if cur:
        out.append(cur)
    return out


class Svg:
    def __init__(self, w, h):
        self.w, self.h, self.out = w, h, []

    def add(self, s):
        self.out.append(s)

    def rect(self, x, y, w, h, fill="none", stroke=INK, sw=1.2, rx=0, op=1.0, dash=None):
        d = ' stroke-dasharray="%s"' % dash if dash else ""
        self.add('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" rx="%.1f" fill="%s" stroke="%s" stroke-width="%.1f" opacity="%.2f"%s/>'
                 % (x, y, w, h, rx, fill, stroke, sw, op, d))

    def circle(self, x, y, r, fill="none", stroke=INK, sw=1.2, op=1.0, dash=None):
        d = ' stroke-dasharray="%s"' % dash if dash else ""
        self.add('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="%s" stroke="%s" stroke-width="%.1f" opacity="%.2f"%s/>'
                 % (x, y, r, fill, stroke, sw, op, d))

    def ellipse(self, x, y, rx, ry, fill="none", stroke=INK, sw=1.0, op=1.0):
        self.add('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="%s" stroke="%s" stroke-width="%.1f" opacity="%.2f"/>'
                 % (x, y, rx, ry, fill, stroke, sw, op))

    def line(self, x1, y1, x2, y2, stroke=INK, sw=1.4, dash=None, arrow=False):
        d = ' stroke-dasharray="%s"' % dash if dash else ""
        a = ' marker-end="url(#ar)"' if arrow else ""
        self.add('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="%.1f"%s%s/>'
                 % (x1, y1, x2, y2, stroke, sw, d, a))

    def path(self, d, fill="none", stroke=INK, sw=1.4, dash=None, arrow=False, op=1.0):
        da = ' stroke-dasharray="%s"' % dash if dash else ""
        a = ' marker-end="url(#ar)"' if arrow else ""
        self.add('<path d="%s" fill="%s" stroke="%s" stroke-width="%.1f" opacity="%.2f"%s%s/>' % (d, fill, stroke, sw, op, da, a))

    def poly(self, pts, fill="none", stroke=INK, sw=1.2, op=1.0):
        self.add('<polygon points="%s" fill="%s" stroke="%s" stroke-width="%.1f" opacity="%.2f"/>'
                 % (" ".join("%.1f,%.1f" % p for p in pts), fill, stroke, sw, op))

    def text(self, x, y, s, size=12, fill=INK, bold=False, anchor="start"):
        self.add('<text x="%.1f" y="%.1f" font-size="%d" fill="%s" font-weight="%s" text-anchor="%s">%s</text>'
                 % (x, y, size, fill, "bold" if bold else "normal", anchor, esc(s)))

    def lines(self, x, y, s, n, size=12, fill=INK, bold=False, lh=None):
        lh = lh or size + 5
        rows = wrap(s, n)
        for i, t in enumerate(rows):
            self.text(x, y + i * lh, t, size, fill, bold)
        return y + len(rows) * lh

    def save(self, path):
        head = ('<svg xmlns="http://www.w3.org/2000/svg" width="%d" height="%d" viewBox="0 0 %d %d" '
                'font-family="Malgun Gothic, Noto Sans KR, sans-serif">' % (self.w, self.h, self.w, self.h))
        defs = ('<defs><marker id="ar" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse">'
                '<path d="M0,0 L10,5 L0,10 z" fill="%s"/></marker></defs>' % INK)
        with open(path, "w", encoding="utf-8", newline="\r\n") as f:
            f.write(head + defs + '<rect width="100%%" height="100%%" fill="%s"/>' % PAPER + "\n".join(self.out) + "</svg>\n")


# ---------------------------------------------------------------- figures
def pawn(g, x, y, s=1.0, team="w", fallen=False):
    fill = "#ffffff" if team == "w" else "#262626"
    if fallen:
        g.poly([(x - 9 * s, y), (x + 5 * s, y - 6 * s), (x + 7 * s, y - 1 * s), (x - 7 * s, y + 3 * s)], fill, INK, 1)
        g.circle(x + 10 * s, y - 5 * s, 4.5 * s, fill, INK, 1)
        return
    g.poly([(x - 6 * s, y), (x + 6 * s, y), (x + 3 * s, y - 11 * s), (x - 3 * s, y - 11 * s)], fill, INK, 1)
    g.circle(x, y - 15 * s, 4.8 * s, fill, INK, 1)


KNIGHT = [(-14, 0), (14, 0), (14, -4), (9, -7), (7, -13), (11, -21), (19, -26), (24, -31), (22, -36), (14, -41), (12, -48),
          (8, -43), (3, -46), (-6, -40), (-12, -30), (-14, -18), (-11, -7), (-14, -4)]
MANE = [(-6, -40), (-10, -33), (-12, -25), (-12, -16)]


def knight(g, x, y, s=1.0, face=1, fill=None, tilt=0):
    # a chess knight standing at (x, y); tilt in degrees leans it about its base (negative = rearing back)
    if tilt:
        g.add('<g transform="rotate(%.1f %.1f %.1f)">' % (tilt * face, x - face * 10 * s, y))
    pt = lambda px, py: (x + face * px * s, y + py * s)
    g.poly([pt(px, py) for px, py in KNIGHT], fill or COL["cream"], INK, 1.2)
    g.path("M" + " L".join("%.1f,%.1f" % pt(px + 3, py) for px, py in MANE), "none", INK, 0.9)
    g.line(*pt(-14, -4), *pt(14, -4), INK, 0.9)
    g.circle(*pt(13, -33), 1.4 * s, INK, INK, 0.5)
    if tilt:
        g.add('</g>')


def groom(g, x, y, s=1.0, hat="#6b4a2a"):
    # a stable hand: a pawn-shaped worker in a cap (the people of the palace are pawn-shaped)
    g.poly([(x - 6 * s, y), (x + 6 * s, y), (x + 3 * s, y - 11 * s), (x - 3 * s, y - 11 * s)], "#d8c8a8", INK, 1)
    g.circle(x, y - 15 * s, 4.8 * s, "#e9d9bb", INK, 1)
    g.rect(x - 5 * s, y - 21 * s, 10 * s, 3 * s, hat, INK, 0.8)


def star(g, x, y, r=6, fill="#f2c94c"):
    pts = []
    for i in range(10):
        a = -math.pi / 2 + i * math.pi / 5
        rr = r if i % 2 == 0 else r * 0.45
        pts.append((x + rr * math.cos(a), y + rr * math.sin(a)))
    g.poly(pts, fill, INK, 0.8)


def box(g, x, y, w, h, title):
    g.rect(x, y, w, h, COL["sky"], "#9a8f80", 1)
    g.text(x + 6, y + 13, title, 10, COL["note"])


def hay(g, x, y, w, h):
    g.rect(x, y, w, h, COL["hay"], "#9a7a1a", 1, 2)
    for i in range(1, int(w // 8)):
        g.line(x + i * 8, y + 2, x + i * 8 - 2, y + h - 2, "#b8952c", 0.7)


def ground(g, x, y):
    g.line(x + 8, y + 121, x + 237, y + 121, INK, 1.4)


# ---------------------------------------------------------------- the ten ideas (each scene draws in a 245 x 135 box)
def s_neck1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 본 통로")
    g.rect(x + 10, y + 50, 60, 71, COL["wood"], INK)
    g.text(x + 16, y + 112, "마방", 10)
    knight(g, x + 52, y + 75, 1.0, 1)
    g.path("M%d,%d L%d,%d" % (x + 70, y + 52, x + 150, y + 70), "none", COL["red"], 2.2, "4 3")
    g.text(x + 120, y + 62, "목을 뺀다", 10, COL["red"], True)
    g.line(x + 220, y + 116, x + 120, y + 116, INK, 1.4, None, True)
    pawn(g, x + 150, y + 120, 1.0, "w", fallen=True)
    g.text(x + 140, y + 100, "밑으로 다이빙", 10, INK, True)
    ground(g, x, y)


def s_neck2(g, x, y):
    box(g, x, y, 245, 135, "부딪치면")
    g.rect(x + 10, y + 50, 60, 71, COL["wood"], INK)
    knight(g, x + 52, y + 75, 1.0, 1)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 75, y + 50, x + 120, y + 40, x + 140, y + 85), "none", COL["red"], 2.0, None, True)
    pawn(g, x + 150, y + 121, 1.0, "b", fallen=True)
    star(g, x + 165, y + 95)
    g.text(x + 110, y + 32, "툭 — 1.2초 넘어짐", 10, COL["red"], True)
    ground(g, x, y)


def s_door1(g, x, y):
    box(g, x, y, 245, 135, "위에서 본 통로")
    g.rect(x + 10, y + 20, 225, 28, COL["wood"], INK)
    g.rect(x + 10, y + 100, 225, 28, COL["wood"], INK)
    for i in range(4):
        cx = x + 30 + i * 55
        g.line(cx, y + 48, cx + 22, y + 72, INK, 3)
        g.path("M%d,%d A26,26 0 0 1 %d,%d" % (cx + 26, y + 48, cx + 18, y + 74), "none", "#9a8f80", 1, "3 3")
    for i in (0, 2):
        groom(g, x + 24 + i * 55, y + 44, 0.65)
    pawn(g, x + 70, y + 92, 0.9, "w")
    pawn(g, x + 125, y + 94, 0.9, "b")
    g.text(x + 145, y + 90, "문짝 사이 한두 명", 10, COL["keep"], True)


def s_door2(g, x, y):
    box(g, x, y, 245, 135, "문이 닫히면")
    g.rect(x + 10, y + 20, 225, 28, COL["wood"], INK)
    g.line(x + 90, y + 48, x + 90, y + 74, INK, 3)
    pawn(g, x + 100, y + 42, 0.9, "b")
    g.text(x + 112, y + 38, "마방에 갇힘", 10, COL["red"], True)
    g.text(x + 20, y + 105, "→ 뒷문으로 돌아 나옴 약 4초", 10, INK)


def s_hay1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 본 통로 끝")
    g.rect(x + 150, y + 36, 90, 8, COL["wood"], INK)
    g.text(x + 152, y + 58, "다락 6.5 m", 10)
    groom(g, x + 225, y + 36, 0.8)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 215, y + 20, x + 160, y + 6, x + 140, y + 52), "none", INK, 1.2, "3 3", True)
    for bx, by in [(70, 105), (95, 105), (120, 105), (82, 89), (107, 89), (132, 89), (95, 73), (120, 73)]:
        hay(g, x + bx, y + by, 24, 16)
    pawn(g, x + 112, y + 73, 0.9, "w")
    ground(g, x, y)
    g.text(x + 12, y + 40, "던진 건초가", 10)
    g.text(x + 12, y + 54, "계단이 된다", 10, INK, True)


def s_hay2(g, x, y):
    box(g, x, y, 245, 135, "마부가 퍼 가면")
    g.rect(x + 150, y + 36, 90, 8, COL["wood"], INK)
    g.rect(x + 145, y + 44, 8, 77, COL["orange"], INK)
    for bx, by in [(70, 105), (95, 105), (120, 105), (95, 89)]:
        hay(g, x + bx, y + by, 24, 16)
    g.rect(x + 20, y + 95, 40, 20, COL["wood"], INK)
    g.circle(x + 28, y + 117, 5, "#6b4a2a")
    g.circle(x + 52, y + 117, 5, "#6b4a2a")
    groom(g, x + 66, y + 104, 0.8)
    pawn(g, x + 160, y + 92, 0.9, "b")
    g.text(x + 12, y + 40, "낮아지면 벽을 탄다", 10, COL["orange"], True)
    ground(g, x, y)


def s_hatch1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 본 다락 마루")
    g.rect(x + 8, y + 70, 90, 8, COL["wood"], INK)
    g.rect(x + 140, y + 70, 97, 8, COL["wood"], INK)
    g.line(x + 98, y + 70, x + 110, y + 50, INK, 3)
    g.text(x + 100, y + 95, "건초 구멍", 10, COL["red"], True)
    groom(g, x + 185, y + 70, 0.8)
    g.line(x + 177, y + 62, x + 152, y + 70, "#6b4a2a", 2)
    hay(g, x + 140, y + 62, 12, 8)
    pawn(g, x + 118, y + 45, 0.9, "w")
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 80, y + 66, x + 118, y + 20, x + 150, y + 64), "none", INK, 1.2, "3 3", True)
    g.text(x + 12, y + 100, "점프로 넘는다", 10, INK, True)


def s_hatch2(g, x, y):
    box(g, x, y, 245, 135, "빠지면")
    g.rect(x + 8, y + 30, 90, 8, COL["wood"], INK)
    g.rect(x + 140, y + 30, 97, 8, COL["wood"], INK)
    g.rect(x + 95, y + 100, 50, 21, COL["hay"], INK)
    pawn(g, x + 120, y + 100, 0.9, "b", fallen=True)
    g.rect(x + 160, y + 38, 6, 83, COL["orange"], INK)
    g.text(x + 12, y + 60, "아래 마방의 건초 위로", 10, COL["red"], True)
    g.text(x + 175, y + 80, "사다리로", 10)
    g.text(x + 175, y + 94, "약 8초", 10, INK, True)
    ground(g, x, y)


def s_net1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 본 다락 위")
    g.line(x + 10, y + 25, x + 235, y + 25, INK, 2)
    g.circle(x + 120, y + 25, 6, COL["violet"], INK)
    g.line(x + 120, y + 31, x + 120, y + 60, INK, 1.2)
    g.poly([(x + 105, y + 60), (x + 135, y + 60), (x + 128, y + 85), (x + 112, y + 85)], COL["hay"], INK)
    pawn(g, x + 140, y + 92, 0.9, "w")
    g.text(x + 150, y + 62, "그물에 매달려", 10, COL["violet"], True)
    g.line(x + 140, y + 45, x + 200, y + 45, COL["violet"], 1.6, None, True)
    g.rect(x + 8, y + 110, 60, 8, COL["wood"], INK)
    g.rect(x + 180, y + 110, 57, 8, COL["wood"], INK)
    g.text(x + 78, y + 120, "빈 칸 (끊긴 다락)", 10)


def s_net2(g, x, y):
    box(g, x, y, 245, 135, "놓을 때")
    g.line(x + 10, y + 25, x + 235, y + 25, INK, 2)
    g.circle(x + 190, y + 25, 6, COL["violet"], INK)
    g.line(x + 190, y + 31, x + 190, y + 75, INK, 1.2)
    g.poly([(x + 175, y + 75), (x + 205, y + 75), (x + 198, y + 100), (x + 182, y + 100)], COL["hay"], INK)
    g.rect(x + 180, y + 110, 57, 8, COL["wood"], INK)
    pawn(g, x + 222, y + 110, 0.9, "w")
    g.text(x + 12, y + 60, "그물이 마방 위로 오면", 10)
    g.text(x + 12, y + 74, "뛰어내린다", 10, INK, True)
    g.text(x + 12, y + 88, "늦으면 되돌아간다", 10, COL["red"], True)


def s_l1(g, x, y):
    box(g, x, y, 245, 135, "위에서 본 조련장 (모래에 그은 칸)")
    for i in range(8):
        for j in range(4):
            if (i + j) % 2 == 0:
                g.rect(x + 12 + i * 28, y + 20 + j * 27, 28, 27, "#e8d6a6", "none", 0)
    g.rect(x + 12, y + 20, 224, 108, "none", INK, 1)
    knight(g, x + 54, y + 72, 0.55, 1, COL["white"])
    pawn(g, x + 52, y + 57, 0.55, "w")
    g.path("M%d,%d L%d,%d L%d,%d" % (x + 54, y + 62, x + 110, y + 62, x + 110, y + 90), "none", COL["violet"], 2.4, None, True)
    knight(g, x + 200, y + 124, 0.55, -1, "#3a3a3a")
    groom(g, x + 160, y + 126, 0.7)
    g.rect(x + 114, y + 31, 100, 14, "#ffffff", "none", 0, 3, 0.85)
    g.text(x + 118, y + 42, "올라탄 채 L자 도약", 10, COL["violet"], True)


def s_l2(g, x, y):
    box(g, x, y, 245, 135, "내려앉는 칸")
    g.ellipse(x + 170, y + 118, 30, 6, "#c9b48a", "none", 0, 0.9)
    knight(g, x + 170, y + 82, 0.8, 1, COL["white"])
    g.line(x + 170, y + 18, x + 170, y + 38, INK, 1.4, None, True)
    pawn(g, x + 200, y + 121, 0.9, "b", fallen=True)
    star(g, x + 222, y + 100)
    g.text(x + 12, y + 60, "그림자가 진 칸에", 10, COL["red"], True)
    g.text(x + 12, y + 74, "서 있으면 밟혀", 10, COL["red"], True)
    g.text(x + 12, y + 88, "튕겨 난다", 10, COL["red"], True)
    ground(g, x, y)


def s_fence1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 본 마장")
    for i, h in enumerate([18, 30, 12]):
        fx = x + 50 + i * 70
        g.rect(fx - 2, y + 121 - h - 8, 4, h + 8, "#ffffff", INK)
        g.rect(fx + 18, y + 121 - h - 8, 4, h + 8, "#ffffff", INK)
        g.rect(fx - 2, y + 121 - h, 24, 4, COL["red"], INK)
    groom(g, x + 172, y + 121, 0.8)
    g.line(x + 172, y + 99, x + 182, y + 88, INK, 1.4)
    g.text(x + 140, y + 34, "조련사가 가로대를", 10)
    g.text(x + 140, y + 48, "올렸다 내린다", 10, INK, True)
    pawn(g, x + 60, y + 90, 0.9, "w")
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 30, y + 118, x + 60, y + 60, x + 95, y + 118), "none", INK, 1.2, "3 3", True)
    ground(g, x, y)


def s_fence2(g, x, y):
    box(g, x, y, 245, 135, "뒤에서 나이트가 뛰어오면")
    g.rect(x + 120, y + 95, 4, 26, "#ffffff", INK)
    g.rect(x + 140, y + 95, 4, 26, "#ffffff", INK)
    g.rect(x + 120, y + 100, 24, 4, COL["red"], INK)
    knight(g, x + 90, y + 100, 0.9, 1, "#3a3a3a")
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 60, y + 110, x + 130, y + 30, x + 200, y + 110), "none", "#555", 1.2, "4 3", True)
    pawn(g, x + 165, y + 121, 0.9, "w", fallen=True)
    star(g, x + 182, y + 100)
    g.text(x + 12, y + 30, "가로대 앞에서 머뭇대면 받힌다", 10, COL["red"], True)
    ground(g, x, y)


def s_chim1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 본 동쪽 날개 지붕")
    g.text(x + 12, y + 32, "아래 대장간의 풀무에 맞춰 불티가 솟는다", 10, COL["red"], True)
    g.rect(x + 8, y + 95, 229, 26, COL["roof"], INK)
    for cx in (60, 130, 200):
        g.rect(x + cx - 7, y + 70, 14, 25, "#9b6b4a", INK)
    for cx in (60, 200):
        g.poly([(x + cx - 5, y + 70), (x + cx + 5, y + 70), (x + cx + 9, y + 42), (x + cx - 9, y + 42)], "#f2994a", "none", 0, 0.6)
    g.poly([(x + 125, y + 70), (x + 135, y + 70), (x + 136, y + 60), (x + 124, y + 60)], COL["smoke"], "none", 0, 0.7)
    pawn(g, x + 95, y + 95, 0.9, "w")
    g.text(x + 142, y + 86, "쉬는 굴뚝", 9, COL["note"])


def s_chim2(g, x, y):
    box(g, x, y, 245, 135, "불티에 맞으면")
    g.poly([(x + 8, y + 60), (x + 130, y + 60), (x + 237, y + 121), (x + 8, y + 121)], COL["roof"], INK)
    g.rect(x + 63, y + 35, 14, 25, "#9b6b4a", INK)
    g.poly([(x + 65, y + 35), (x + 75, y + 35), (x + 80, y + 14), (x + 60, y + 14)], "#f2994a", "none", 0, 0.7)
    pawn(g, x + 200, y + 106, 0.9, "b", fallen=True)
    g.line(x + 100, y + 66, x + 190, y + 100, COL["red"], 1.6, None, True)
    g.text(x + 140, y + 30, "비탈로 미끄러져", 10, COL["red"], True)
    g.text(x + 140, y + 44, "홈통에 걸림 (약 3초)", 10)


def s_blanket1(g, x, y):
    box(g, x, y, 245, 135, "지붕 위의 담요 털기")
    g.rect(x + 8, y + 100, 229, 21, COL["roof"], INK)
    groom(g, x + 60, y + 100, 0.8)
    groom(g, x + 160, y + 100, 0.8)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 66, y + 82, x + 110, y + 50, x + 154, y + 82), "none", COL["violet"], 4)
    pawn(g, x + 110, y + 100, 0.9, "w")
    g.text(x + 12, y + 34, "펄럭일 때 밑으로 / 늘어질 때 넘는다", 10, INK, True)


def s_blanket2(g, x, y):
    box(g, x, y, 245, 135, "털 때 맞으면")
    g.rect(x + 8, y + 70, 229, 51, COL["roof"], INK, 1, 0, 0.4)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 40, y + 60, x + 100, y + 20, x + 150, y + 60), "none", COL["violet"], 4)
    pawn(g, x + 200, y + 110, 0.9, "b", fallen=True)
    g.line(x + 150, y + 60, x + 190, y + 100, COL["red"], 1.6, None, True)
    g.text(x + 12, y + 100, "지붕 비탈로 쳐냄", 10, COL["red"], True)


def s_tack1(g, x, y):
    box(g, x, y, 245, 135, "날개 끝 탑의 마구 벽")
    g.rect(x + 20, y + 22, 100, 99, COL["stone"], INK)
    for r in range(4):
        for c in range(3):
            if (r, c) != (1, 1):
                g.rect(x + 32 + c * 32, y + 35 + r * 22, 10, 6, COL["orange"], INK, 0.8)
    g.rect(x + 64, y + 57, 10, 6, "none", "#9a8f80", 0.8, 0, 1, "2 2")
    groom(g, x + 160, y + 46, 0.8)
    g.line(x + 152, y + 32, x + 76, y + 58, "#6b4a2a", 2)
    pawn(g, x + 37, y + 92, 0.8, "w")
    g.text(x + 130, y + 80, "마부가 장대로", 10)
    g.text(x + 130, y + 94, "마구를 걷어 간다", 10, INK, True)


def s_tack2(g, x, y):
    box(g, x, y, 245, 135, "잡던 마구가 걷히면")
    g.rect(x + 20, y + 22, 100, 99, COL["stone"], INK)
    g.rect(x + 64, y + 57, 10, 6, "none", "#9a8f80", 0.8, 0, 1, "2 2")
    g.line(x + 69, y + 68, x + 69, y + 105, COL["red"], 1.6, None, True)
    pawn(g, x + 69, y + 121, 0.9, "b", fallen=True)
    g.text(x + 130, y + 95, "3 m 아래 단으로", 10, COL["red"], True)
    g.text(x + 130, y + 109, "약 5초", 10, INK, True)


IDEAS = [
    {"code": "가", "name": "목 빼는 나이트", "beat": "① 말굽 밑단", "line": "마방 문 위로 나이트들이 여물통을 향해 목을 쭉 빼 통로를 가로막는다(칸마다 엇박자).",
     "who": "나이트 — 마방 안의 기물이 고개를 뺀다", "act": "다이빙으로 목 밑을 미끄러지기 · 점프", "scenes": (s_neck1, s_neck2),
     "risk": "'움직이는 것이 길을 가로지른다'의 갈래라 대표 장치로는 약하다. 출발 직후의 몸풀기로."},
    {"code": "나", "name": "마부의 마방 문", "beat": "① 말굽 밑단", "line": "마부들이 나이트를 들이고 내느라 마방 아래 문짝을 통로 쪽으로 활짝 열고 닫는다. 통로가 좁았다 넓었다 한다.",
     "who": "마부 — 문짝을 손으로 연다", "act": "문짝 사이에 서서 기다리기 · 자리싸움 · 달리기", "scenes": (s_door1, s_door2),
     "risk": "박자 장치다 — 같은 초반 칸의 수로 정원 · 마차뜰이 박자를 많이 쓴다. 문짝 사이가 출발 직후 두 팀이 뭉치는 자리가 된다."},
    {"code": "다", "name": "건초 더미 계단", "beat": "①→② 다락 오르기", "line": "다락의 건초꾼이 건초를 던져 내려 통로 끝에 더미가 쌓이고, 마부가 수레로 퍼 간다. 더미가 곧 다락으로 오르는 계단이다.",
     "who": "건초꾼(던짐) · 마부(퍼 감)", "act": "더미를 밟고 오르기 · 낮을 때는 벽을 탄다", "scenes": (s_hay1, s_hay2),
     "risk": "높이가 계속 바뀌어 손계산이 어렵다 — 회색 상자에서 먼저 볼 것. 마차뜰의 '움직이는 짐더미 줄'과 이름이 가깝다."},
    {"code": "라", "name": "다락 건초 구멍", "beat": "② 서쪽 날개 다락", "line": "건초꾼이 마루의 구멍 뚜껑을 열고 빗자루로 건초를 아래 마방에 쓸어 넣는다. 사람도 같이 쓸려 간다.",
     "who": "건초꾼 — 뚜껑을 열고 비질한다", "act": "점프로 구멍 넘기 · 비질 피하기", "scenes": (s_hatch1, s_hatch2),
     "risk": "빠지면 6.5 m 아래 마방 — 건초 위라 체크포인트까지는 아니고 사다리로 약 8초. 구멍을 한두 사람 크기로."},
    {"code": "마", "name": "건초 그물 도르래", "beat": "② 서쪽 날개 다락", "line": "다락 천장의 레일을 따라 건초 그물이 마방 위로 실려 간다. 다락이 끊긴 칸을 그물에 매달려 건넌다.",
     "who": "건초꾼이 도르래 줄을 당긴다", "act": "매달려 실려 가기 · 제때 뛰어내리기", "scenes": (s_net1, s_net2),
     "risk": "같은 초반 칸 성벽길의 '기중기에 매달린 룩 · 나이트'와 닮았다."},
    {"code": "바", "name": "L자로 뛰는 나이트", "beat": "③ 조련장", "line": "조련장 모래에 큰 칸이 그어져 있고, 조련사가 깃발을 들 때마다 나이트들이 체스의 나이트처럼 L자로 도약한다. 올라타면 같이 건너고, 내려앉는 칸에 서 있으면 밟힌다.",
     "who": "조련사(깃발) · 나이트", "act": "올라타기 · 타고 건너기 · 내려앉는 칸 피하기", "scenes": (s_l1, s_l2),
     "risk": "왕의 서재의 '움직이는 체스 기물과 공격 칸'과 한 판에 나올 수 있다 — 여기는 피하는 것보다 타는 것이 주된 동작이다. 조련장의 얼굴로 권한다."},
    {"code": "사", "name": "장애물 뛰기 마장", "beat": "③ 조련장", "line": "조련사가 장애물 경주용 가로대를 올렸다 내렸다 하고, 나이트들이 그 가로대를 뛰어넘으며 원을 그린다.",
     "who": "조련사 · 원을 도는 나이트", "act": "가로대 점프 · 밑으로 다이빙 · 뒤에서 오는 나이트 피하기", "scenes": (s_fence1, s_fence2),
     "risk": "도는 나이트가 '길을 가로지르는 것'이 된다. 바와 같이 쓰면 조련장이 붐빈다 — 둘 중 하나."},
    {"code": "아", "name": "대장간 굴뚝 불티", "beat": "④ 동쪽 날개 지붕", "line": "동쪽 날개 밑은 대장간이다. 대장장이가 풀무를 밟을 때마다 지붕의 굴뚝 셋에서 불티가 차례로 솟는다.",
     "who": "대장장이(아래, 창으로 보인다)", "act": "박자 맞춰 달리기 · 쉬는 굴뚝 뒤에 숨기", "scenes": (s_chim1, s_chim2),
     "risk": "수로 정원의 물기둥과 같은 꼴이다 — 굴뚝마다 박자를 다르게(풀무 둘이 맞물림). 불은 코드로 그린다."},
    {"code": "자", "name": "담요 털기", "beat": "④ 동쪽 날개 지붕", "line": "마부 둘이 지붕 위에서 큰 안장 담요를 맞잡고 턴다. 담요가 펄럭이며 지붕길을 쓸고, 늘어지면 넘을 수 있다.",
     "who": "마부 둘", "act": "펄럭일 때 밑으로 다이빙 · 늘어질 때 점프", "scenes": (s_blanket1, s_blanket2),
     "risk": "흔들리는 천은 모델이 아니라 코드로 만든다(손이 많이 간다). 왕궁 세탁장(J) 미니게임과 소재가 가깝다."},
    {"code": "차", "name": "마구를 걷는 벽", "beat": "⑤ 날개 끝 탑", "line": "탑의 벽에 고삐 · 굴레가 걸린 고리가 줄지어 있고, 마부가 장대로 출정할 나이트의 마구를 하나씩 걷어 간다. 잡던 마구가 걷히면 떨어진다.",
     "who": "마부 — 장대로 마구를 걷는다", "act": "벽타기(잡을 곳이 바뀌는 벽) · 옆으로 옮겨 잡기", "scenes": (s_tack1, s_tack2),
     "risk": "벽타기는 같은 초반 칸 성벽길의 주된 동작이다 — 짧게(3.5 m 한 번). 따라붙는 구간 후보 B와 같은 벽이라 B를 고르시면 빠진다."},
]
RECOMMENDED = ("가", "다", "라", "바", "아", "차")

CLASH = [
    ("앞 · ① 목 빼는 나이트 앞", "출발 직후 열두 명이 폭 4 m 통로로 몰리고, 목이 나올 때 다 같이 멈춘다",
     "목이 나오는 자리로 밀면 받혀 1.2초 넘어진다", "미는 사람도 목이 닿는 자리에 서 있다", "약 3초"),
    ("앞 · ② 건초 구멍 가장자리", "구멍 앞에서 넘을 때를 고른다(한두 명 폭)",
     "구멍으로 밀면 아래 마방으로 떨어진다", "비질이 미는 사람도 같이 쓴다", "약 8초"),
    ("가운데 · ③ 조련장 나이트 등 위", "깃발을 기다리며 한 마리에 두세 명이 탄다",
     "등에서 밀어내면 내려앉는 칸에 떨어져 밟힌다", "민 사람도 좁은 등 위 — 도약 때 같이 흔들린다", "약 5초(다음 도약)"),
    ("뒤 · ⑥ 문루 다리 고르는 자리", "줄마다 누가 먼저 올라탈지 버틴다",
     "안 가 본 나이트에 밀어 넣는다 — 틀리면 그 사람만 내던져진다", "발판이 좁아 미는 사람도 같이 밀려 올라탄다", "약 7초"),
]


# ---------------------------------------------------------------- sheet 1: ideas
def plan_map(g, x0, y0, scale=2.0):
    d = json.load(open(OPTIONS, encoding="utf-8"))
    opt = [o for o in d["options"] if o.get("recommended")][0]
    X = lambda px: x0 + (px + 50) * scale
    Z = lambda pz: y0 + (136 - pz) * scale
    g.rect(X(-50), Z(136), 100 * scale, 136 * scale, "#efe7d6", "#8a6a4a", 1.5)
    for t in opt["things"]:
        if "rect" in t:
            a, b, c, e = t["rect"]
            g.rect(X(a), Z(e), (b - a) * scale, (e - c) * scale, COL["sand"] if "조련" in t.get("label", "") else "#d8b68e", "#6b4a2a", 0.8)
        elif "circle" in t:
            cx, cz, r = t["circle"]
            g.circle(X(cx), Z(cz), r * scale, COL["sand"], "#6b4a2a", 0.8)
    pts = opt["way"]
    g.path("M" + " L".join("%.1f,%.1f" % (X(p[0]), Z(p[2])) for p in pts), "none", COL["red"], 2.4)
    for n, (i, _name) in enumerate(opt["beats"]):
        p = pts[i]
        g.circle(X(p[0]), Z(p[2]), 9, "#ffffff", COL["red"], 1.6)
        g.text(X(p[0]), Z(p[2]) + 4, "①②③④⑤⑥"[n], 11, COL["red"], True, "middle")
    g.text(X(0), Z(0) + 16, "입구", 10, INK, False, "middle")
    g.text(X(0), Z(120) - 8, "출구", 10, INK, False, "middle")


def clash_panel(g, x, y, w, h):
    g.rect(x, y, w, h, "#ffffff", "#9a8f80", 1, 8)
    g.text(x + 14, y + 26, "두 팀이 부딪치는 자리 (권하는 짝으로)", 17, INK, True)
    cols = [("지점", 14, 16), ("왜 뭉치나", 200, 21), ("밀거나 잡으면", 445, 21), ("민 사람의 위험", 690, 19), ("밀려난 값", 905, 10)]
    for lab, cx, _n in cols:
        g.text(x + cx, y + 52, lab, 11, "#2f6f4e", True)
    g.line(x + 10, y + 58, x + w - 10, y + 58, "#c9bfae", 1)
    yy = y + 76
    for row in CLASH:
        bottom = yy
        for (lab, cx, n), cell in zip(cols, row):
            bottom = max(bottom, g.lines(x + cx, yy, cell, n, 11, INK, cx == 14))
        yy = bottom + 8
        g.line(x + 10, yy - 12, x + w - 10, yy - 12, "#ece4d4", 1)
    g.lines(x + 14, yy + 4, "세 곳 넘게, 앞 · 가운데 · 뒤에 고루. 미는 사람도 같은 위험한 자리에 서야 하고, 밀려나도 5 ~ 10초 안쪽이다. "
            "테스트 지표: 6 대 6에서 문루 다리 한 줄에 밀어 넣기가 한 번 넘게 일어나는가.", 90, 11, COL["note"])


def time_strip(g, x, y, w):
    g.text(x, y, "권하는 짝으로 달려 보면 (손계산 · 장치 몫은 짐작)", 17, INK, True)
    px = (w - 40) / 200.0
    bx, by, bh = x, y + 40, 34
    g.rect(bx + 150 * px, by - 14, 30 * px, bh + 28, "#e6f1df", "none", 0)
    g.text(bx + 165 * px, by - 18, "목표 150 ~ 180초", 10, COL["keep"], True, "middle")
    cur = bx
    for i, (label, dist, run, device, extra) in enumerate(TIMES):
        g.rect(cur, by, run * px, bh, "#f4ecd8" if i % 2 == 0 else "#ebe0c6", INK, 0.8)
        if extra:
            g.rect(cur + run * px, by, extra * px, bh, COL["orange"], INK, 0.8, 0, 0.75)
        seg = (run + extra) * px
        g.text(cur + seg / 2, by + 21, label, 10, INK, True, "middle")
        g.text(cur + seg / 2, by + bh + 16, "%d m · %d초" % (round(dist), round(run + extra)), 9, COL["note"], False, "middle")
        if device:
            g.text(cur + seg / 2, by + bh + 30, device, 9, "#8a3a12", False, "middle")
        cur += seg
    g.rect(cur, by, KICK_ALONE * px, bh, "none", COL["red"], 1.4, 0, 1, "4 3")
    g.text(cur + KICK_ALONE * px / 2, by + 21, "+%.1f" % KICK_ALONE, 10, COL["red"], True, "middle")
    for t, lab, col in ((SOLO, "보통 한 명 %d초" % round(SOLO), INK), (SOLO * CROWD, "열두 명 ×1.12 → %d초" % round(SOLO * CROWD), "#2f6f4e")):
        g.line(bx + t * px, by - 8, bx + t * px, by + bh + 44, col, 1.6, "2 2")
        g.text(bx + t * px + 4, by + bh + 58, lab, 11, col, True, "start" if t > SOLO else "end")
    g.text(x, by + bh + 82, "길 %d m를 초당 %.1f m로 %d초 + 장치 몫(주황) %d초. 빨간 점선은 선두 혼자 문루 다리에서 평균 잃는 %.1f초(구간의 %d %%)로, 보통 한 명의 합에는 넣지 않는다."
           % (round(DIST), RUN, round(DIST / RUN), round(SOLO - DIST / RUN), KICK_ALONE, round(100 * KICK_ALONE / SECTION)), 11, COL["note"])


def sheet_ideas(path):
    W, cw, ch, gap = 1600, 505, 352, 12
    rows = (len(IDEAS) + 2) // 3
    top = 410
    H = top + rows * (ch + 14) + 215
    g = Svg(W, H)
    g.text(30, 40, "1-4 나이트 마구간 (구조 C 말굽 마구간) — 장치 아이디어 열 가지", 24, INK, True)
    g.text(30, 64, "제안 스케치 · 설계를 그린 것이지 게임 화면이 아니다 · 숫자는 손계산 · 사람이 달려 본 적 없음 · 흰 폰 = 백 팀, 검은 폰 = 흑 팀, 모자 쓴 폰 = 마구간 일꾼", 12, COL["note"])
    plan_map(g, 30, 90, 2.1)
    tx = 270
    g.text(tx, 104, "비트 자리마다 들어갈 수 있는 아이디어", 15, INK, True)
    rows_t = [("① 말굽 밑단 (마방 줄, 땅)", "가 목 빼는 나이트 · 나 마부의 마방 문"),
              ("①→② 다락으로 오르기 (0 → 6.5 m)", "다 건초 더미 계단"),
              ("② 서쪽 날개 다락 (6.5 m)", "라 다락 건초 구멍 · 마 건초 그물 도르래"),
              ("③ 조련장 (땅, 가운데를 가로지름)", "바 L자로 뛰는 나이트 · 사 장애물 뛰기 마장"),
              ("④ 동쪽 날개 지붕 (7 m)", "아 대장간 굴뚝 불티 · 자 담요 털기"),
              ("⑤ 날개 끝 탑 (7 → 10.5 m)", "차 마구를 걷는 벽 · 또는 따라붙는 구간 후보 B"),
              ("⑥ 문루 다리 (10.5 m)", "따라붙는 구간 후보 A (다음 그림)")]
    for i, (a, b) in enumerate(rows_t):
        yy = 132 + i * 26
        g.rect(tx, yy - 17, 1300, 24, "#f3ecdc" if i % 2 == 0 else PAPER, "none", 0)
        g.text(tx + 8, yy, a, 13, INK, True)
        g.text(tx + 330, yy, b, 13)
    g.text(tx, 330, "권하는 짝: ① 가 + ①→② 다 · ② 라 · ③ 바 · ④ 아 · ⑤ 차 · ⑥ 따라붙는 구간 A — 다이빙 → 오르기 → 점프 → 올라타기 → 박자 달리기 → 벽타기 → 등 넘기로 매번 바뀐다.", 13, "#8a3a12", True)
    g.text(tx, 350, "주된 동작은 '나이트에 올라타기 · 다이빙 · 점프' — 같은 초반 칸의 수로 정원(피하기 · 박자) · 마차뜰(피하기 · 오르기) · 성벽길(벽타기)과 갈린다.", 12, INK)
    g.text(tx, 372, "생각했다가 뺀 것: 마방에서 뛰쳐나오는 나이트(마차뜰의 돌진하는 말) · 조련 줄로 원을 그리는 나이트(정원의 회전 막대) · 굴러오는 둥근 건초(대계단의 굴러오는 석상) · 썩은 지붕 판(유리 다리)", 11, COL["note"])
    g.text(tx, 390, "· 지붕 위 판자 나르기(보수 중인 동관 미니게임) · 풀무 바람(대계단 · 금고실에 바람이 있다)", 11, COL["note"])
    for i, idea in enumerate(IDEAS):
        cx = 30 + (i % 3) * (cw + gap)
        cy = top + (i // 3) * (ch + 14)
        rec = idea["code"] in RECOMMENDED
        g.rect(cx, cy, cw, ch, "#fffaf0" if rec else "#ffffff", "#c9a23f" if rec else "#9a8f80", 2 if rec else 1, 8)
        g.text(cx + 14, cy + 26, "%s  %s%s" % (idea["code"], idea["name"], "  (권함)" if rec else ""), 17, INK, True)
        g.text(cx + cw - 14, cy + 26, idea["beat"], 12, COL["red"], True, "end")
        g.lines(cx + 14, cy + 46, idea["line"], 44, 11, "#4a4036")
        s1, s2 = idea["scenes"]
        s1(g, cx + 6, cy + 84)
        s2(g, cx + 254, cy + 84)
        yy = cy + 238
        for lab, key in (("누가 하나", "who"), ("폰이 하는 것", "act"), ("걸리는 점", "risk")):
            g.text(cx + 14, yy, lab, 11, "#8a3a12" if lab == "걸리는 점" else "#2f6f4e", True)
            yy = g.lines(cx + 96, yy, idea[key], 37, 11) + 4
    last = len(IDEAS) % 3
    if last:
        px0 = 30 + last * (cw + gap)
        clash_panel(g, px0, top + (rows - 1) * (ch + 14), W - 30 - px0 + 1, ch)
    time_strip(g, 30, top + rows * (ch + 14) + 30, W - 60)
    g.save(path)


# ---------------------------------------------------------------- sheet 2: catch-up candidates
def s_kick1(g, x, y):
    box(g, x, y, 330, 210, "위에서 본 문루 다리 — 다섯 줄, 줄마다 나이트 둘")
    g.rect(x + 90, y + 22, 150, 182, "#d8b68e", INK)
    for r in range(KICK_ROWS):
        yy = y + 22 + 182 - 30 - r * (142 / KICK_ROWS)
        g.rect(x + 96, yy - 6, 138, 10, COL["green"], "none", 0, 0, 0.6)
        g.line(x + 90, yy - 17, x + 240, yy - 17, "#6b4a2a", 2.4)
        for kx in (x + 135, x + 195):
            g.rect(kx - 16, yy - 26, 32, 18, "#ffffff", INK, 1, 6)
        g.text(x + 80, yy - 10, "%d" % (r + 1), 11, INK, True, "end")
    pawn(g, x + 140, y + 196, 0.8, "w")
    pawn(g, x + 165, y + 198, 0.8, "b")
    pawn(g, x + 190, y + 196, 0.8, "w")
    g.text(x + 250, y + 110, "? 어느 쪽", 12, COL["red"], True)
    g.text(x + 250, y + 126, "등을 넘나", 12, COL["red"], True)
    g.text(x + 250, y + 166, "갈색 = 매는 말뚝", 9, "#6b4a2a")
    g.text(x + 250, y + 180, "초록 = 서서", 9, COL["keep"])
    g.text(x + 250, y + 192, "고르는 자리", 9, COL["keep"])


def s_kick2(g, x, y):
    box(g, x, y, 330, 210, "옆에서 본 한 줄 — 틀리면")
    g.line(x + 10, y + 180, x + 320, y + 180, INK, 1.6)
    knight(g, x + 210, y + 180, 1.7, -1, "#ffffff", tilt=-22)
    g.rect(x + 150, y + 162, 24, 18, COL["wood"], INK)
    g.text(x + 150, y + 158, "발판", 9)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 190, y + 100, x + 120, y + 60, x + 64, y + 170), "none", COL["red"], 2, "5 3", True)
    pawn(g, x + 60, y + 180, 1.0, "b", fallen=True)
    star(g, x + 82, y + 160)
    g.text(x + 14, y + 36, "등에 다 올라탄 뒤에 나이트가 뒷발로 날뛰어", 11, COL["red"], True)
    g.text(x + 14, y + 52, "앞 줄의 서는 자리로 내던진다 (약 5 m)", 11, COL["red"], True)
    pawn(g, x + 30, y + 180, 0.9, "w")
    g.text(x + 14, y + 202, "던져진 폰은 다리 위에 남아 뒤의 무리와 엉킨다", 10)


def s_kick3(g, x, y):
    box(g, x, y, 330, 210, "남는 것")
    g.line(x + 10, y + 180, x + 320, y + 180, INK, 1.6)
    knight(g, x + 95, y + 180, 1.5, 1, "#ffffff", tilt=-15)
    g.text(x + 14, y + 36, "날뛴 나이트는 그 판 내내", 10, COL["red"], True)
    g.text(x + 14, y + 50, "귀를 젖히고 앞발을 들썩인다", 10, COL["red"], True)
    g.poly([(x + 200, y + 180), (x + 270, y + 180), (x + 265, y + 166), (x + 205, y + 166)], "#ffffff", INK)
    knight(g, x + 235, y + 166, 0.9, -1, "#e9f5e6")
    pawn(g, x + 228, y + 132, 0.85, "w")
    g.text(x + 180, y + 72, "얌전한 나이트는 무릎을 꿇어", 10, COL["keep"], True)
    g.text(x + 180, y + 86, "타고 넘기 쉬운 채로 남는다", 10, COL["keep"], True)


def s_kick4(g, x, y):
    box(g, x, y, 330, 210, "고르는 자리에서")
    g.rect(x + 40, y + 120, 250, 26, COL["green"], INK, 1, 0, 0.7)
    for kx in (x + 110, x + 230):
        g.rect(kx - 26, y + 70, 52, 30, "#ffffff", INK, 1, 8)
        g.text(kx, y + 90, "?", 14, COL["red"], True, "middle")
    g.line(x + 40, y + 108, x + 290, y + 108, "#6b4a2a", 2.4)
    pawn(g, x + 100, y + 142, 0.9, "w")
    pawn(g, x + 130, y + 144, 0.9, "b")
    g.line(x + 124, y + 128, x + 106, y + 112, COL["red"], 2, None, True)
    pawn(g, x + 200, y + 142, 0.9, "w")
    pawn(g, x + 250, y + 142, 0.9, "b")
    g.text(x + 14, y + 36, "안 가 본 나이트에 상대를 밀어 넣는다", 11, COL["red"], True)
    g.text(x + 14, y + 52, "발판이 좁아 미는 사람도 같이 밀린다", 11, INK)
    g.text(x + 14, y + 172, "누가 먼저 갈지 버티면 뒤에서 온 무리에 밀려 올라탄다", 10, COL["note"])
    g.text(x + 14, y + 188, "— 버티기가 끝까지 편하지 않게", 10, COL["note"])


def hook_wall(g, x, y, rows, empty=()):
    g.rect(x + 150, y + 22, 140, 170, COL["stone"], INK)
    for r in range(rows):
        yy = y + 175 - r * 26
        for c, hx in enumerate((x + 175, x + 245)):
            if (r, c) in empty:
                g.rect(hx, yy, 14, 8, "none", "#9a8f80", 0.8, 0, 1, "2 2")
            else:
                g.rect(hx, yy, 14, 8, COL["orange"], INK, 0.8)
                g.line(hx + 7, yy + 8, hx + 7, yy + 20, "#6b4a2a", 1.4)
    g.rect(x + 110, y + 192, 210, 10, COL["green"], INK)


def s_hook1(g, x, y):
    box(g, x, y, 330, 210, "날개 끝 탑의 벽 — 여섯 줄, 줄마다 고리 둘")
    hook_wall(g, x, y, HOOK_ROWS)
    for r in range(HOOK_ROWS):
        g.text(x + 142, y + 175 - r * 26 + 8, "%d" % (r + 1), 11, INK, True, "end")
    pawn(g, x + 182, y + 160, 0.8, "w")
    pawn(g, x + 125, y + 192, 0.8, "b")
    g.text(x + 14, y + 80, "? 어느 고리가", 12, COL["red"], True)
    g.text(x + 14, y + 96, "버티나", 12, COL["red"], True)


def s_hook2(g, x, y):
    box(g, x, y, 330, 210, "틀리면")
    hook_wall(g, x, y, HOOK_ROWS, empty={(2, 1)})
    g.line(x + 252, y + 135, x + 252, y + 178, COL["red"], 1.6, None, True)
    pawn(g, x + 255, y + 192, 0.9, "b", fallen=True)
    g.text(x + 14, y + 50, "몸을 다 실어", 11, COL["red"], True)
    g.text(x + 14, y + 66, "다음 고리로 손을", 11, COL["red"], True)
    g.text(x + 14, y + 82, "옮길 때 빠진다", 11, COL["red"], True)
    g.text(x + 14, y + 150, "아래 단으로 약 3 m", 11)


def s_hook3(g, x, y):
    box(g, x, y, 330, 210, "남는 것")
    hook_wall(g, x, y, HOOK_ROWS, empty={(0, 1), (1, 0), (2, 1)})
    g.rect(x + 230, y + 184, 40, 8, "#6b4a2a", INK)
    g.text(x + 14, y + 50, "빠진 고리는 비고", 10, COL["red"], True)
    g.text(x + 14, y + 64, "마구는 바닥에 쌓인다", 10, COL["red"], True)
    g.text(x + 14, y + 92, "같은 줄의 남은 고리가", 10, COL["keep"], True)
    g.text(x + 14, y + 106, "정답이다", 10, COL["keep"], True)


def s_hook4(g, x, y):
    box(g, x, y, 330, 210, "고르는 자리에서")
    hook_wall(g, x, y, HOOK_ROWS)
    pawn(g, x + 252, y + 108, 0.8, "w")
    for i, t in enumerate("wbwbb"):
        pawn(g, x + 122 + i * 22, y + 192, 0.8, t)
    g.text(x + 14, y + 50, "벽 위에서는 서서", 10, INK, True)
    g.text(x + 14, y + 64, "고를 자리가 없다", 10, INK, True)
    g.text(x + 14, y + 92, "무리는 아래 단에서만", 10, COL["note"])
    g.text(x + 14, y + 106, "뭉쳐 올려다본다", 10, COL["note"])
    g.text(x + 14, y + 120, "— 밀어 넣기가 안 된다", 10, COL["red"], True)


def sheet_catchup(path, numbers_path):
    W, BH = 1600, 500
    H = 90 + 2 * (BH + 15) + 10
    g = Svg(W, H)
    g.text(30, 40, "1-4 나이트 마구간 — 따라붙는 구간(감춰진 정답) 후보 둘", 24, INK, True)
    g.text(30, 64, "제안 스케치 · 손계산 · 사람이 달려 본 적 없음 · 구간 시간은 권하는 짝으로 셈한 보통 한 명 %d초" % round(SECTION), 12, COL["note"])
    blocks = [
        ("안 A (권함) — 날뛰는 출정 나이트", "⑥ 문루 다리",
         "출정을 기다리는 나이트들이 문루 다리에 매는 말뚝 다섯 줄로 서 있다. 줄마다 말뚝 사이 두 칸에 한 마리씩 — 넘으려면 발판을 딛고 등에 올라타 넘어가야 한다. 하나는 얌전하고, 하나는 겉모습이 똑같은데 다 올라타면 뒷발로 날뛴다.",
         (s_kick1, s_kick2, s_kick3, s_kick4),
         [("누가 하나", "나이트 — 마부가 고삐를 쥐고 옆에 서 있다"),
          ("폰이 하는 것", "서서 고르기 · 지켜보기 · 발판으로 점프해 등에 올라타 넘기 · 상대를 안 가 본 쪽에 밀어 넣기"),
          ("틀리면", "앞 줄의 서는 자리로 내던져져 약 %d초(넘어짐 1.2초 + 일어나 다시 올라타기)" % KICK_COST),
          ("선두 혼자면", "평균 %.1f번 틀려 약 %.1f초를 잃는다(구간의 %d %%). 다섯 줄을 다 맞힐 확률 %.0f %%" % (KICK_ROWS / 2.0, KICK_ALONE, round(100 * KICK_ALONE / SECTION), 100 * 0.5 ** KICK_ROWS)),
          ("10초 앞선 선두", "평균 %.1f초 앞서 나간다. 열 번에 %d번은 둘째가 따라잡는다(통과 기준: 절반 넘게 · 2.5초 아래)" % (KICK_GAP, round(10 * KICK_CAUGHT))),
          ("다른 구간과", "유리 다리는 깨져 떨어지고 샹들리에는 내려앉는다. 여기는 떨어지지 않고 뒤로 내던져져 다리 위에서 무리와 엉킨다 — 흔적은 나이트의 자세"),
          ("걸리는 점", "등에 올라타는 동작을 회색 상자에서 먼저 봐야 한다(발판 높이 · 어디까지 올라야 '다 올라탄 것'인가). 다 드러난 뒤 얌전한 쪽으로 몰려 길목 막기가 생길 수 있다 — 등 폭을 두 사람으로")]),
        ("안 B — 느슨한 마구 고리", "⑤ 날개 끝 탑",
         "날개 끝 탑을 마구 고리를 잡고 오른다. 여섯 줄, 줄마다 고리 둘. 하나는 단단히 박혔고, 하나는 똑같이 생겼는데 몸을 다 실어 다음 고리로 손을 옮길 때 빠진다.",
         (s_hook1, s_hook2, s_hook3, s_hook4),
         [("누가 하나", "마부 — 마구를 걸어 둔 고리. 느슨한 것은 마부가 대충 박은 것"),
          ("폰이 하는 것", "벽타기 중의 고르기 · 아래에서 앞사람 지켜보기"),
          ("틀리면", "약 3 m 아래 단으로 떨어져 약 %d초(다시 오르기 · 스테미나)" % HOOK_COST),
          ("선두 혼자면", "평균 %d번 틀려 약 %d초를 잃는다(구간의 %d %%). 여섯 줄을 다 맞힐 확률 %.1f %%" % (HOOK_ROWS // 2, HOOK_ALONE, round(100 * HOOK_ALONE / SECTION), 100 * 0.5 ** HOOK_ROWS)),
          ("10초 앞선 선두", "평균 %.1f초 앞서 나간다. 열 번에 %d번은 둘째가 따라잡는다 — 숫자로는 A보다 세다" % (HOOK_GAP, round(10 * HOOK_CAUGHT))),
          ("다른 구간과", "벽을 타면서 고르는 감춰진 정답은 아직 없다. 다만 벽타기는 같은 초반 칸 성벽길의 주된 동작이다"),
          ("걸리는 점", "벽 위에서는 서서 고를 자리가 없어 무리가 아래 단에서만 뭉친다 — 밀어 넣기(부딪치는 자리)가 안 된다. 룩은 벽타기가 느려(0.7배) 틀린 값이 더 크다. 탑이 출구에서 한 비트 앞이라 ⑥ 문루 다리에 다른 장치가 필요하다")]),
    ]
    for b, (title, where, line, scenes, rows) in enumerate(blocks):
        bx, by = 30, 90 + b * (BH + 15)
        rec = b == 0
        g.rect(bx, by, W - 60, BH, "#fffaf0" if rec else "#ffffff", "#c9a23f" if rec else "#9a8f80", 2 if rec else 1, 10)
        g.text(bx + 18, by + 32, title, 20, "#8a5a12" if rec else INK, True)
        g.text(bx + W - 80, by + 32, where, 14, COL["red"], True, "end")
        g.lines(bx + 18, by + 56, line, 125, 13, "#4a4036")
        for i, sc in enumerate(scenes):
            sc(g, bx + 18 + i * 345, by + 90)
            g.text(bx + 18 + i * 345, by + 318, ("① 고른다", "② 틀리면", "③ 남는 것", "④ 부딪치는 자리")[i], 13, INK, True)
        yy = by + 344
        for lab, txt in rows:
            g.text(bx + 18, yy, lab, 12, "#8a3a12" if lab == "걸리는 점" else "#2f6f4e", True)
            yy = g.lines(bx + 130, yy, txt, 118, 12) + 4
    g.save(path)
    with open(numbers_path, "w", encoding="utf-8", newline="\r\n") as f:
        f.write("1-4 Knight Stables device proposal (R1056) - rough numbers, nobody has run it\n")
        f.write("recommended set, stretch by stretch (m, run s, device s):\n")
        for label, dist, run, device, extra in TIMES:
            f.write("  %-10s %6.1f m %5.1f s + %4.1f s  %s\n" % (label, dist, run, extra, device))
        f.write("way %.0f m, ordinary runner %.0f s, twelve players %.0f s (x%.2f)\n" % (DIST, SOLO, SOLO * CROWD, CROWD))
        f.write("lead %.0f s\n" % LEAD)
        f.write("A bucking knights: rows %d, cost %.1f s, alone %.1f s (%.0f %%), clean %.1f %%, gap %.2f s, caught %.0f %%\n"
                % (KICK_ROWS, KICK_COST, KICK_ALONE, 100 * KICK_ALONE / SECTION, 100 * 0.5 ** KICK_ROWS, KICK_GAP, 100 * KICK_CAUGHT))
        f.write("B loose hooks: rows %d, cost %.1f s, alone %.1f s (%.0f %%), clean %.1f %%, gap %.2f s, caught %.0f %%\n"
                % (HOOK_ROWS, HOOK_COST, HOOK_ALONE, 100 * HOOK_ALONE / SECTION, 100 * 0.5 ** HOOK_ROWS, HOOK_GAP, 100 * HOOK_CAUGHT))


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else HERE
    sheet_ideas(os.path.join(out, "R1056_KnightStables_Ideas.svg"))
    sheet_catchup(os.path.join(out, "R1056_KnightStables_CatchUp.svg"), os.path.join(HERE, "knight_stables_ideas_numbers.txt"))
    print(open(os.path.join(HERE, "knight_stables_ideas_numbers.txt"), encoding="utf-8").read())

# Sketches for the device proposal of the 2-2 Royal Clock Tower redesign (structure A, over the tower, R1075).
# Ten device ideas for the six beat places, where the two teams clash, a rough time line of the recommended set,
# and two hidden-answer (catch-up) candidates. Sketches only - the plan is royal_clock_tower_options.json (option A);
# the new numbers are rough and live in this one file; nothing here is in the game.
#
#   python royal_clock_tower_ideas.py <out folder>
#
# Writes R1075_RoyalClockTower_Ideas.svg, R1075_RoyalClockTower_CatchUp.svg and royal_clock_tower_ideas_numbers.txt.
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
OPTIONS = os.path.join(HERE, "royal_clock_tower_options.json")

# ---------------------------------------------------------------- the numbers (one place)
RUN = 2.5            # m/s, a pawn's run
CROWD = 1.12         # twelve players (numbers.md)
LEAD = 10.0          # s, the lead followed through
TICK = 2.5           # s, one swing of the 6.4 m pendulum - the tower's tick
HAMMER_ROWS, HAMMER_COST = 5, 7.0   # A: rows of chime hammers, two each; s lost when the hair-trigger one strikes
HAMMER_KNOWN = 1.2                  # s per row to walk the known-good hammer once everything is shown
PLANK_ROWS, PLANK_COST = 5, 6.0     # B: levels of the dial cleaners' planks, two each; s lost when one tips

# The recommended set, stretch by stretch: (label, first way point, last way point, device, extra seconds).
# Extra seconds are a guess at what the device adds for an ordinary runner once the catch-up rows are known.
STRETCHES = [
    ("시계 마당", 0, 2, "", 0.0),
    ("① 추 우물", 2, 8, "가 진자 구덩이", 5.0),
    ("계단", 8, 10, "", 1.0),
    ("② 기계실", 10, 17, "다 감는 드럼", 6.0),
    ("오르기", 17, 19, "벽 3.5 m", 1.5),
    ("③ 종루", 19, 25, "바 큰 종 울림", 6.0),
    ("오르기", 25, 27, "벽 3.5 m", 1.5),
    ("④ 꼭대기", 27, 30, "따라붙는 구간 A", HAMMER_ROWS * HAMMER_KNOWN),
    ("⑤ 문자판", 30, 36, "자 쫓아오는 바늘", 5.0),
    ("⑥ 다리", 36, 39, "", 0.0),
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
HAMMER_GAP, HAMMER_CAUGHT = follow(HAMMER_ROWS, HAMMER_COST)
PLANK_GAP, PLANK_CAUGHT = follow(PLANK_ROWS, PLANK_COST)
HAMMER_ALONE = HAMMER_ROWS * 0.5 * HAMMER_COST
PLANK_ALONE = PLANK_ROWS * 0.5 * PLANK_COST

# ---------------------------------------------------------------- svg helpers
INK = "#3a2a1c"
PAPER = "#faf5ea"
COL = {"orange": "#e07a2e", "red": "#c0392b", "wood": "#b98a5a", "cream": "#f4ecd8", "stone": "#d9d2c3",
       "slate": "#a9a39a", "dark": "#5a5048", "iron": "#6e6a66", "brick": "#b5654a", "tan": "#d8c3a0",
       "sky": "#eef2f2", "keep": "#2f8a4e", "note": "#6a5f52", "gold": "#d4a64a", "brass": "#c9a23f",
       "copper": "#c8794a", "dial": "#fbf6e6", "sand": "#e8d7a8", "net": "#8a7a5a", "violet": "#8e6fb5",
       "air": "#dfe9f0"}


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

    def ellipse(self, x, y, rx, ry, fill="none", stroke=INK, sw=1.0, op=1.0, dash=None):
        d = ' stroke-dasharray="%s"' % dash if dash else ""
        self.add('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="%s" stroke="%s" stroke-width="%.1f" opacity="%.2f"%s/>'
                 % (x, y, rx, ry, fill, stroke, sw, op, d))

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


def hanging_pawn(g, x, y, s=1.0, team="w"):
    # a pawn hanging by its hands from a bar at (x, y)
    fill = "#ffffff" if team == "w" else "#262626"
    g.line(x - 3 * s, y, x - 2 * s, y + 7 * s, INK, 1.2)
    g.line(x + 3 * s, y, x + 2 * s, y + 7 * s, INK, 1.2)
    g.circle(x, y + 10 * s, 4.5 * s, fill, INK, 1)
    g.poly([(x - 3 * s, y + 14 * s), (x + 3 * s, y + 14 * s), (x + 6 * s, y + 25 * s), (x - 6 * s, y + 25 * s)], fill, INK, 1)


def worker(g, x, y, s=1.0, cap="#6b4a2a", apron=None):
    # a palace worker: a pawn-shaped body in a cap (clockmakers wear a leather apron, bell ringers a plain coat)
    g.poly([(x - 6 * s, y), (x + 6 * s, y), (x + 3 * s, y - 11 * s), (x - 3 * s, y - 11 * s)], "#d8c8a8", INK, 1)
    if apron:
        g.poly([(x - 4 * s, y), (x + 4 * s, y), (x + 2.5 * s, y - 8 * s), (x - 2.5 * s, y - 8 * s)], apron, INK, 0.7)
    g.circle(x, y - 15 * s, 4.8 * s, "#e9d9bb", INK, 1)
    g.rect(x - 5 * s, y - 21 * s, 10 * s, 3 * s, cap, INK, 0.8)


def clockmaker(g, x, y, s=1.0):
    worker(g, x, y, s, "#3d3d5c", "#8a5a32")
    g.circle(x + 3 * s, y - 16 * s, 1.8 * s, "#bfe0ef", INK, 0.6)        # the loupe


def ringer(g, x, y, s=1.0):
    worker(g, x, y, s, "#7a2a2a")


def star(g, x, y, r=6, fill="#f2c94c"):
    pts = []
    for i in range(10):
        a = -math.pi / 2 + i * math.pi / 5
        rr = r if i % 2 == 0 else r * 0.45
        pts.append((x + rr * math.cos(a), y + rr * math.sin(a)))
    g.poly(pts, fill, INK, 0.8)


def bell(g, cx, top, w, fill=None, tilt=0.0):
    # a bell seen from the side, its crown at (cx, top), w wide at the lip
    fill = fill or COL["gold"]
    h = w * 0.85
    if tilt:
        g.add('<g transform="rotate(%.1f %.1f %.1f)">' % (tilt, cx, top))
    g.rect(cx - w * 0.12, top - w * 0.1, w * 0.24, w * 0.1, fill, INK, 0.8)
    g.path("M%.1f,%.1f C%.1f,%.1f %.1f,%.1f %.1f,%.1f L%.1f,%.1f C%.1f,%.1f %.1f,%.1f %.1f,%.1f Z"
           % (cx - w * 0.27, top, cx - w * 0.33, top + h * 0.5, cx - w * 0.36, top + h * 0.78, cx - w * 0.5, top + h,
              cx + w * 0.5, top + h, cx + w * 0.36, top + h * 0.78, cx + w * 0.33, top + h * 0.5, cx + w * 0.27, top),
           fill, INK, 1)
    g.line(cx - w * 0.44, top + h * 0.9, cx + w * 0.44, top + h * 0.9, "#8a6a2a", 1)
    if tilt:
        g.add('</g>')


def ring(g, cx, cy, r0, n=3, col=None):
    # sound rings around a struck bell
    col = col or COL["red"]
    for i in range(n):
        r = r0 + i * 7
        g.path("M%.1f,%.1f A%.1f,%.1f 0 0 1 %.1f,%.1f" % (cx - r * 0.8, cy - r * 0.6, r, r, cx - r * 0.8, cy + r * 0.6), "none", col, 1.4)
        g.path("M%.1f,%.1f A%.1f,%.1f 0 0 0 %.1f,%.1f" % (cx + r * 0.8, cy - r * 0.6, r, r, cx + r * 0.8, cy + r * 0.6), "none", col, 1.4)


def weight(g, x, top, w, h):
    # an iron clock weight hanging from its chain, top at (x, top) on its left
    g.line(x + w / 2, top - 10, x + w / 2, top, "#555555", 1.6, "3 2")
    g.rect(x, top, w, h, COL["iron"], INK, 1, 3)
    for k in (0.2, 0.8):
        g.line(x, top + h * k, x + w, top + h * k, "#4a4644", 1.2)


def gear(g, cx, cy, r, teeth=16, spokes=4, fill=None, rot=0.0):
    fill = fill or COL["brass"]
    pts = []
    for i in range(teeth * 2):
        a = rot + i * math.pi / teeth
        rr = r if i % 2 == 0 else r * 0.86
        pts.append((cx + rr * math.cos(a), cy + rr * math.sin(a)))
    g.poly(pts, fill, INK, 0.9)
    g.circle(cx, cy, r * 0.72, PAPER, INK, 0.8)
    for k in range(spokes):
        a = rot + k * 2 * math.pi / spokes
        g.line(cx, cy, cx + r * 0.72 * math.cos(a), cy + r * 0.72 * math.sin(a), fill, 4)
    g.circle(cx, cy, r * 0.12, COL["iron"], INK, 0.8)


def dial(g, cx, cy, r, hands=None, ledges=range(12), numerals=True):
    # the north dial seen from outside: a cream face, ledges on the hour marks, hands as (angle hours, length, width)
    g.circle(cx, cy, r, COL["dial"], INK, 1.4)
    g.circle(cx, cy, r * 0.8, "none", "#c9bfae", 0.8)
    for h in ledges:
        a = math.radians(-90 + 30 * h)
        px, py = cx + r * 0.9 * math.cos(a), cy + r * 0.9 * math.sin(a)
        g.rect(px - 7, py - 2, 14, 4, COL["gold"], INK, 0.7)
        if numerals:
            g.text(px, py - 4, ("XII", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI")[h], 7, COL["note"], False, "middle")
    for ang, ln, wd in (hands or ()):
        a = math.radians(-90 + 30 * ang)
        g.line(cx, cy, cx + ln * math.cos(a), cy + ln * math.sin(a), "#2a2a2a", wd)
    g.circle(cx, cy, 3, "#2a2a2a", INK, 0.6)


def chess_piece(g, x, y, kind, s=1.0, fill="#e8e0cc"):
    # an automaton chess piece standing at (x, y)
    g.rect(x - 7 * s, y - 4 * s, 14 * s, 4 * s, fill, INK, 0.8)
    g.poly([(x - 5 * s, y - 4 * s), (x + 5 * s, y - 4 * s), (x + 3 * s, y - 18 * s), (x - 3 * s, y - 18 * s)], fill, INK, 0.8)
    if kind == "king":
        g.circle(x, y - 21 * s, 4 * s, fill, INK, 0.8)
        g.line(x, y - 25 * s, x, y - 31 * s, INK, 1.4)
        g.line(x - 3 * s, y - 28 * s, x + 3 * s, y - 28 * s, INK, 1.4)
    elif kind == "rook":
        g.rect(x - 5 * s, y - 24 * s, 10 * s, 6 * s, fill, INK, 0.8)
        for dx in (-4, 0, 4):
            g.rect(x + (dx - 1) * s, y - 27 * s, 2 * s, 3 * s, fill, INK, 0.6)
    else:
        g.circle(x, y - 22 * s, 4.5 * s, fill, INK, 0.8)


def net(g, x, y, w, h=8):
    g.rect(x, y, w, h, "none", COL["net"], 0.8)
    for i in range(int(w // 6)):
        g.line(x + i * 6, y, x + i * 6 + 6, y + h, COL["net"], 0.6)
        g.line(x + i * 6 + 6, y, x + i * 6, y + h, COL["net"], 0.6)


def tick_mark(g, x, y, label="똑"):
    g.rect(x - 11, y - 11, 22, 15, "#ffffff", COL["violet"], 1, 4)
    g.text(x, y, label, 10, COL["violet"], True, "middle")


def box(g, x, y, w, h, title):
    g.rect(x, y, w, h, COL["sky"], "#9a8f80", 1)
    g.text(x + 6, y + 13, title, 10, COL["note"])


# ---------------------------------------------------------------- the ten ideas (each scene draws in a 245 x 135 box)
def s_pend1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 — 진자가 계단 발치를 쓸고 간다")
    g.rect(x + 6, y + 118, 233, 10, COL["stone"], INK, 0.8)
    g.rect(x + 86, y + 112, 74, 14, COL["sand"], INK, 0.8)
    g.text(x + 123, y + 123, "모래 구덩이", 8, COL["note"], False, "middle")
    for k in range(4):
        g.rect(x + 196 + k * 10, y + 108 - k * 12, 44 - k * 10, 10 + k * 12, COL["stone"], INK, 0.7)
    g.text(x + 214, y + 54, "계단", 9, INK, True)
    px, py = x + 123, y + 20
    for ang, dash in ((-30, "3 2"), (30, "3 2"), (12, None)):
        a = math.radians(90 + ang)
        bx, by = px + 84 * math.cos(a), py + 84 * math.sin(a)
        g.line(px, py, bx, by, "#555555", 2 if not dash else 1, dash)
        g.circle(bx, by, 11, COL["brass"] if not dash else "none", INK, 1, 1, dash)
    g.path("M%d,%d A84,84 0 0 1 %d,%d" % (x + 81, y + 92, x + 165, y + 92), "none", COL["violet"], 1.4, "4 3", True)
    tick_mark(g, x + 226, y + 30)
    pawn(g, x + 30, y + 118, 0.85, "w")
    pawn(g, x + 48, y + 118, 0.85, "b")
    pawn(g, x + 64, y + 118, 0.85, "w")
    g.line(x + 72, y + 104, x + 190, y + 104, COL["red"], 1.6, "5 3", True)
    g.text(x + 10, y + 30, "지나간 뒤 달려 건넌다", 10, COL["red"], True)
    g.text(x + 10, y + 44, "한 번 흔들림 ≈ %.1f초 = 탑의 '똑딱'" % TICK, 9, INK)


def s_pend2(g, x, y):
    box(g, x, y, 245, 135, "맞으면 — 밀어 넣기")
    g.rect(x + 6, y + 118, 233, 10, COL["stone"], INK, 0.8)
    g.rect(x + 86, y + 112, 74, 14, COL["sand"], INK, 0.8)
    px, py = x + 150, y + 20
    a = math.radians(90 - 20)
    bx, by = px + 84 * math.cos(a), py + 84 * math.sin(a)
    g.line(px, py, bx, by, "#555555", 2)
    g.circle(bx, by, 11, COL["brass"], INK, 1)
    star(g, bx - 16, by - 4)
    pawn(g, x + 100, y + 114, 0.85, "w", fallen=True)
    g.path("M%d,%d Q%d,%d %d,%d" % (bx - 14, by, x + 120, y + 70, x + 104, y + 104), "none", COL["red"], 1.6, "4 3", True)
    pawn(g, x + 62, y + 118, 0.85, "b")
    g.line(x + 70, y + 106, x + 92, y + 104, COL["red"], 1.8, None, True)
    g.text(x + 10, y + 30, "진자에 맞으면 모래 구덩이로", 10, COL["red"], True)
    g.text(x + 10, y + 44, "1.2초 넘어짐 · 약 3초", 9, INK, True)
    g.text(x + 10, y + 58, "밀어 넣는 쪽도 쓸리는 자리", 9, INK)


def s_weight1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 — 감아 올리는 추 셋")
    g.rect(x + 6, y + 118, 233, 10, COL["stone"], INK, 0.8)
    weight(g, x + 40, y + 52, 30, 44)
    weight(g, x + 104, y + 82, 30, 36)
    weight(g, x + 168, y + 40, 30, 44)
    g.line(x + 119, y + 76, x + 119, y + 60, COL["violet"], 1.4, None, True)
    clockmaker(g, x + 222, y + 50, 0.8)
    g.text(x + 186, y + 28, "감는 시계공", 8, COL["note"])
    pawn(g, x + 95, y + 118, 0.8, "w", fallen=True)
    pawn(g, x + 150, y + 118, 0.8, "b")
    g.line(x + 140, y + 112, x + 98, y + 112, COL["red"], 1.6, None, True)
    g.text(x + 10, y + 30, "추가 오를 때 그 밑으로 다이빙", 10, COL["red"], True)


def s_weight2(g, x, y):
    box(g, x, y, 245, 135, "치는 열의 추 — 시험 타종 때 쿵")
    g.rect(x + 6, y + 118, 233, 10, COL["stone"], INK, 0.8)
    weight(g, x + 100, y + 76, 36, 42)
    for k in range(3):
        g.line(x + 92 - k * 6, y + 120, x + 84 - k * 8, y + 126, INK, 1)
        g.line(x + 144 + k * 6, y + 120, x + 152 + k * 8, y + 126, INK, 1)
    pawn(g, x + 170, y + 118, 0.8, "w", fallen=True)
    star(g, x + 160, y + 96)
    tick_mark(g, x + 118, y + 52, "쿵")
    g.text(x + 10, y + 30, "깔리지 않게 비켜 — '내리찍는 것'의 갈래", 9, INK, True)


def drum(g, cx, cy, r, turning=True):
    g.circle(cx, cy, r, COL["wood"], INK, 1.2)
    g.circle(cx, cy, r * 0.25, COL["iron"], INK, 0.8)
    for k in range(6):
        a = k * math.pi / 3
        g.line(cx + r * 0.25 * math.cos(a), cy + r * 0.25 * math.sin(a), cx + r * math.cos(a), cy + r * math.sin(a), "#8a6a4a", 0.8)
    for k in range(10):
        a = k * math.pi / 5
        g.circle(cx + r * 0.92 * math.cos(a), cy + r * 0.92 * math.sin(a), 1.4, "#555555", "none", 0)
    if turning:
        g.path("M%.1f,%.1f A%.1f,%.1f 0 0 1 %.1f,%.1f" % (cx - r - 6, cy - 6, r + 6, r + 6, cx - 6, cy - r - 6), "none", COL["violet"], 1.6, None, True)


def s_drum1(g, x, y):
    box(g, x, y, 245, 135, "위에서 — 감는 드럼 셋을 따라 달린다")
    for k in range(3):
        yy = y + 30 + k * 32
        g.rect(x + 40, yy, 150, 22, COL["wood"], INK, 1, 10)
        for i in range(9):
            g.line(x + 50 + i * 16, yy + 2, x + 50 + i * 16, yy + 20, "#8a6a4a", 0.7)
        g.line(x + 196, yy + 11, x + 214, yy + 11, INK, 2)
        clockmaker(g, x + 226, yy + 22, 0.7)
        g.line(x + 46, yy + 26 if k < 2 else yy - 4, x + 46, yy + 26 if k < 2 else yy - 4, INK, 1)
    g.path("M%d,%d L%d,%d L%d,%d L%d,%d L%d,%d" % (x + 30, y + 41, x + 186, y + 41, x + 186, y + 73, x + 48, y + 73, x + 48, y + 105),
           "none", COL["red"], 2, "5 3", True)
    pawn(g, x + 110, y + 46, 0.75, "w")
    g.text(x + 10, y + 132, "시계공이 크랭크를 돌리면 드럼이 감긴다 — 테가 옆으로 흐른다", 8, COL["note"])


def s_drum2(g, x, y):
    box(g, x, y, 245, 135, "옆에서 — 서 있으면 실려 떨어진다")
    g.rect(x + 6, y + 120, 233, 8, COL["stone"], INK, 0.8)
    g.text(x + 12, y + 116, "기계실 바닥 (2 m 아래)", 8, COL["note"])
    drum(g, x + 90, y + 74, 30)
    pawn(g, x + 90, y + 44, 0.85, "w")
    g.line(x + 98, y + 36, x + 116, y + 36, COL["keep"], 1.6, None, True)
    g.text(x + 120, y + 40, "거슬러 달리면 버틴다", 9, COL["keep"], True)
    pawn(g, x + 150, y + 118, 0.85, "b", fallen=True)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 118, y + 56, x + 146, y + 70, x + 146, y + 106), "none", COL["red"], 1.6, "4 3", True)
    g.text(x + 160, y + 92, "멈추면 →", 9, COL["red"], True)
    g.text(x + 160, y + 104, "약 4초", 9, COL["red"], True)


def anchor_shape(g, cx, cy, w, tilt):
    g.add('<g transform="rotate(%.1f %.1f %.1f)">' % (tilt, cx, cy))
    g.poly([(cx - w / 2, cy + 6), (cx, cy - 4), (cx + w / 2, cy + 6), (cx + w / 2, cy + 12), (cx, cy + 3), (cx - w / 2, cy + 12)],
           COL["iron"], INK, 1)
    g.add('</g>')
    g.circle(cx, cy, 4, COL["brass"], INK, 0.8)


def s_anchor1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 — 탈진기의 닻이 다리다")
    g.rect(x + 6, y + 70, 40, 58, COL["stone"], INK, 0.8)
    g.rect(x + 199, y + 70, 40, 58, COL["stone"], INK, 0.8)
    anchor_shape(g, x + 122, y + 66, 150, -7)
    tick_mark(g, x + 122, y + 40)
    pawn(g, x + 92, y + 68, 0.8, "w")
    g.line(x + 100, y + 60, x + 140, y + 54, COL["red"], 1.6, None, True)
    g.text(x + 10, y + 30, "똑 — 왼쪽이 내려가고 딱 — 오른쪽", 9, COL["red"], True)
    g.text(x + 10, y + 124, "멈춤 사이에 건너 뛰어내린다", 9, INK)


def s_anchor2(g, x, y):
    box(g, x, y, 245, 135, "늦으면")
    g.rect(x + 6, y + 70, 40, 58, COL["stone"], INK, 0.8)
    g.rect(x + 199, y + 70, 40, 58, COL["stone"], INK, 0.8)
    anchor_shape(g, x + 122, y + 66, 150, 9)
    pawn(g, x + 150, y + 118, 0.8, "w", fallen=True)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 168, y + 74, x + 180, y + 90, x + 158, y + 108), "none", COL["red"], 1.6, "4 3", True)
    g.rect(x + 46, y + 120, 153, 8, COL["dark"], INK, 0.6)
    g.text(x + 10, y + 30, "기울면 미끄러져 기계 밑으로 — 약 4초", 9, COL["red"], True)
    g.text(x + 10, y + 46, "초상화 회랑의 시소 비계와 닮았다", 9, COL["note"])


def s_spoke1(g, x, y):
    box(g, x, y, 245, 135, "앞에서 — 바퀴살 사이로 지난다")
    gear(g, x + 122, y + 86, 44, 24, 5, None, 0.3)
    pawn(g, x + 128, y + 100, 0.7, "w")
    tick_mark(g, x + 214, y + 40)
    g.text(x + 10, y + 30, "한 똑딱에 한 칸 돈다", 10, COL["red"], True)


def s_spoke2(g, x, y):
    box(g, x, y, 245, 135, "늦으면 살에 밀려")
    gear(g, x + 122, y + 86, 44, 24, 5, None, 0.95)
    pawn(g, x + 70, y + 126, 0.8, "b", fallen=True)
    g.text(x + 10, y + 30, "천문대의 맞물린 별 톱니와 닮았다", 9, COL["note"], True)


def s_bell1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 — 망치가 올라간다 (세 똑딱)")
    g.rect(x + 6, y + 122, 233, 6, COL["wood"], INK, 0.8)
    bell(g, x + 122, y + 38, 74)
    g.rect(x + 20, y + 104, 70, 6, COL["wood"], INK, 0.8)
    g.rect(x + 154, y + 104, 70, 6, COL["wood"], INK, 0.8)
    g.line(x + 196, y + 70, x + 166, y + 50, "#555555", 3)
    g.rect(x + 158, y + 42, 14, 12, COL["iron"], INK, 0.8)
    g.line(x + 186, y + 40, x + 176, y + 30, COL["violet"], 1.4, None, True)
    ringer(g, x + 222, y + 122, 0.75)
    pawn(g, x + 40, y + 104, 0.75, "w")
    hanging_pawn(g, x + 62, y + 110, 0.65, "b")
    pawn(g, x + 196, y + 104, 0.75, "b")
    g.text(x + 10, y + 30, "칠 때는 들보를 잡고 매달린다", 9, COL["red"], True)


def s_bell2(g, x, y):
    box(g, x, y, 245, 135, "댕! — 서 있던 폰은 떨려 떨어진다")
    g.rect(x + 6, y + 122, 233, 6, COL["wood"], INK, 0.8)
    bell(g, x + 122, y + 38, 74)
    ring(g, x + 122, y + 70, 44)
    g.rect(x + 20, y + 104, 70, 6, COL["wood"], INK, 0.8)
    g.rect(x + 154, y + 104, 70, 6, COL["wood"], INK, 0.8)
    pawn(g, x + 30, y + 120, 0.75, "w", fallen=True)
    hanging_pawn(g, x + 62, y + 110, 0.65, "b")
    pawn(g, x + 214, y + 120, 0.75, "b", fallen=True)
    g.text(x + 10, y + 30, "종루 바닥으로 2 m — 약 4초", 9, COL["red"], True)
    g.text(x + 160, y + 30, "매달린 폰은 버틴다", 9, COL["keep"], True)


def s_swing1(g, x, y):
    box(g, x, y, 245, 135, "종지기가 종을 한 바퀴 돌려 친다")
    g.rect(x + 6, y + 122, 233, 6, COL["wood"], INK, 0.8)
    g.rect(x + 112, y + 46, 20, 6, COL["wood"], INK, 0.8)
    bell(g, x + 122, y + 52, 50, "none", 0)
    bell(g, x + 122, y + 52, 50, None, 100)
    g.path("M%d,%d A44,44 0 0 0 %d,%d" % (x + 76, y + 64, x + 120, y + 100), "none", COL["violet"], 1.4, "4 3", True)
    ringer(g, x + 214, y + 122, 0.75)
    g.line(x + 212, y + 98, x + 132, y + 52, "#8a6a4a", 1)
    pawn(g, x + 70, y + 122, 0.75, "w")
    g.text(x + 150, y + 30, "길을 쓸고 지나간다", 9, COL["red"], True)


def s_swing2(g, x, y):
    box(g, x, y, 245, 135, "밑으로 다이빙")
    g.rect(x + 6, y + 122, 233, 6, COL["wood"], INK, 0.8)
    g.rect(x + 112, y + 46, 20, 6, COL["wood"], INK, 0.8)
    bell(g, x + 122, y + 52, 50, None, 40)
    pawn(g, x + 120, y + 122, 0.75, "w", fallen=True)
    g.line(x + 60, y + 116, x + 110, y + 118, COL["red"], 1.6, None, True)
    g.text(x + 10, y + 30, "'휩쓰는 것'의 갈래", 9, COL["note"], True)


def s_auto1(g, x, y):
    box(g, x, y, 245, 135, "위에서 — 정오 인형이 테라스를 돈다")
    g.rect(x + 20, y + 24, 205, 100, COL["slate"], INK, 0.8)
    g.rect(x + 40, y + 40, 165, 68, "none", COL["violet"], 2, 30)
    for k, kind in enumerate(("king", "rook", "pawn", "rook")):
        chess_piece(g, x + 70 + k * 36, y + 50 if k % 2 == 0 else y + 112, kind, 0.55)
    pawn(g, x + 130, y + 80, 0.8, "w")
    g.text(x + 10, y + 132, "길이 인형 궤도를 가로지른다", 9, COL["red"], True)


def s_auto2(g, x, y):
    box(g, x, y, 245, 135, "인형에 부딪히면")
    g.rect(x + 6, y + 100, 160, 28, COL["slate"], INK, 0.8)
    chess_piece(g, x + 110, y + 100, "king", 1.1)
    pawn(g, x + 196, y + 120, 0.8, "b", fallen=True)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 130, y + 80, x + 190, y + 70, x + 196, y + 106), "none", COL["red"], 1.6, "4 3", True)
    g.text(x + 10, y + 30, "난간 없는 가장자리 밖으로", 9, COL["red"], True)
    g.text(x + 10, y + 46, "행진 대열 · 기병 돌진과 닮았다", 9, COL["note"])


def s_hand1(g, x, y):
    box(g, x, y, 245, 135, "밖에서 — 바늘에 쫓겨 숫자를 내려뛴다")
    dial(g, x + 90, y + 74, 52, ((0.6, 46, 3), (10.5, 30, 4)))
    pawn(g, x + 90 + 47 * math.cos(math.radians(-30)), y + 74 + 47 * math.sin(math.radians(-30)) - 2, 0.6, "w")
    g.path("M%d,%d A60,60 0 0 1 %d,%d" % (x + 104, y + 12, x + 148, y + 36), "none", COL["violet"], 1.6, None, True)
    clockmaker(g, x + 90, y + 84, 0.55)
    g.text(x + 160, y + 52, "시계공이", 9, INK)
    g.text(x + 160, y + 64, "바늘을 맞춘다", 9, INK)
    g.text(x + 160, y + 82, "한 똑딱에", 9, COL["red"], True)
    g.text(x + 160, y + 94, "한 칸씩", 9, COL["red"], True)


def s_hand2(g, x, y):
    box(g, x, y, 245, 135, "늦으면 쓸려 골짜기로")
    dial(g, x + 90, y + 70, 52, ((2.0, 46, 3),), range(12), False)
    pawn(g, x + 172, y + 124, 0.75, "b", fallen=True)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 136, y + 46, x + 176, y + 70, x + 172, y + 110), "none", COL["red"], 1.6, "4 3", True)
    g.text(x + 150, y + 30, "방금 선 숫자에서", 9, COL["red"], True)
    g.text(x + 150, y + 42, "다시 약 5초", 9, COL["red"], True)


def s_ride1(g, x, y):
    box(g, x, y, 245, 135, "분침 끝에 매달려 XII → VI")
    dial(g, x + 100, y + 72, 52, ((0, 48, 4),), range(12), False)
    hanging_pawn(g, x + 100, y + 24, 0.6, "w")
    g.path("M%d,%d A56,56 0 0 1 %d,%d" % (x + 130, y + 24, x + 130, y + 120), "none", COL["violet"], 1.6, "4 3", True)
    g.text(x + 170, y + 60, "R781에", 9, INK)
    g.text(x + 170, y + 72, "청하신 분침", 9, INK)


def s_ride2(g, x, y):
    box(g, x, y, 245, 135, "VI에서 다리로 내린다")
    dial(g, x + 80, y + 64, 40, ((6, 36, 4),), range(12), False)
    g.rect(x + 50, y + 118, 60, 8, COL["stone"], INK, 0.8)
    pawn(g, x + 84, y + 118, 0.75, "w")
    g.text(x + 136, y + 56, "타고 실려 가는", 9, COL["red"], True)
    g.text(x + 136, y + 68, "비트는 이것 하나만", 9, COL["red"], True)


IDEAS = [
    {"code": "가", "name": "진자 구덩이", "beat": "① 추 우물", "line": "시계의 심장인 6.4 m 진자가 기계실 바닥을 뚫고 내려와 탑 바닥의 모래 구덩이 위를 쓸며 흔들린다. 계단 발치가 그 너머라, 진자가 지나간 뒤에 달려 건넌다.",
     "who": "진자 — 시계공이 정오에 맞춰 흔들림을 키워 두었다", "act": "박자 보고 달려 건너기 · 몸싸움", "scenes": (s_pend1, s_pend2),
     "risk": "진자는 대계단에도 있다(진자와 떠 있는 발판 — 같은 중반 칸이라 한 판에 같이 나오지 않는다). 여기는 하나뿐인 큰 진자이고, 그 흔들림이 탑 전체의 박자다. 출발 무리가 여기서 뭉친다."},
    {"code": "나", "name": "추 밑으로", "beat": "① 추 우물", "line": "시계공이 정오 타종용 추 셋을 감아 올린다. 추가 오르내리는 우물 바닥을 지나며, 오를 때 그 밑으로 다이빙한다. 치는 열의 추는 시험 타종 때 쿵 내려앉는다.",
     "who": "시계공(감기) · 시계(시험 타종)", "act": "다이빙 · 비키기", "scenes": (s_weight1, s_weight2),
     "risk": "'내리찍는 것'(마차뜰의 궤짝 · 서재의 도장)의 갈래다. 지금 시계탑의 추 사슬(타고 오르기)은 다시 쓰지 않는다."},
    {"code": "다", "name": "감는 드럼", "beat": "② 기계실", "line": "기계 틀 위에 추 줄을 감는 큰 나무 드럼(지름 3 m, 길이 8 m) 셋이 놓였다. 시계공이 크랭크를 돌리면 드럼이 감겨 돈다. 길이 드럼 셋의 등을 따라 지난다.",
     "who": "시계공 셋 — 드럼마다 크랭크 하나, 감고 쉬고", "act": "도는 드럼 위를 거슬러 달리기 · 균형", "scenes": (s_drum1, s_drum2),
     "risk": "왕궁 주방의 '눕힌 솥 굴'(도는 통 속을 달림 — 같은 칸)과 반대로 통 밖이다. 지금 시계탑의 원통 판자(타기)를 대신한다. 드럼 사이를 건너뛰는 곳에서 미는 싸움."},
    {"code": "라", "name": "똑딱 닻 다리", "beat": "② 기계실", "line": "탈진기의 닻(폭 8 m)이 기계 틀과 동쪽 마루 사이에 걸쳐 있다. 똑 — 왼쪽이 내려가고, 딱 — 오른쪽이 내려간다. 멈춘 사이에 건너 뛰어내린다.",
     "who": "시계 — 진자가 닻을 흔든다", "act": "박자 · 균형 · 점프", "scenes": (s_anchor1, s_anchor2),
     "risk": "기우는 다리는 초상화 회랑의 물감통 시소 비계와 닮았다(같은 중반 칸). 기울기가 박자로 정해진다는 것만 다르다."},
    {"code": "마", "name": "톱니 바퀴살 문", "beat": "② 기계실", "line": "기계 틀을 지나는 길이 큰 바퀴(지름 6 m)의 살 사이를 지난다. 바퀴는 한 똑딱에 한 칸씩 돌고, 살 사이가 길 앞에 올 때만 지날 수 있다.",
     "who": "시계 — 가는 열의 바퀴", "act": "박자 · 틈 지나기", "scenes": (s_spoke1, s_spoke2),
     "risk": "톱니가 얼굴이 되면 천문대의 맞물린 별 톱니 · 조리개 문(후반 칸 — 한 판에 같이 나올 수 있다)과 닮는다."},
    {"code": "바", "name": "큰 종 울림", "beat": "③ 종루", "line": "종루 한가운데 큰 종(지름 5 m) 둘레를 난간 없는 종틀 들보로 돈다. 정오 전 시험 타종 — 망치가 세 똑딱 동안 올라갔다가 '댕' 친다. 울리는 순간 들보에 서 있던 폰은 떨려 떨어지고, 들보를 잡고 매달린 폰은 버틴다.",
     "who": "종지기 · 시계의 치는 열", "act": "매달려 버티기 · 박자 보고 들보 건너기", "scenes": (s_bell1, s_bell2),
     "risk": "소리가 장애물이다 — 다른 구간에 없다. 망치가 올라가는 것이 잘 보여야 한다(세 똑딱). 울림이 퍼지는 모양은 코드로. 매달리기 직전 밀치기가 가운데 부딪치는 자리."},
    {"code": "사", "name": "흔드는 종", "beat": "③ 종루", "line": "종지기가 줄을 당겨 종을 한 바퀴 돌려 친다(입이 위로 갔다 돌아오는 타종). 돌아오는 종이 길을 쓸고 지나가, 그 밑으로 다이빙하거나 지나간 뒤 달린다.",
     "who": "종지기 — 아래층에서 줄을 당긴다", "act": "다이빙 · 박자", "scenes": (s_swing1, s_swing2),
     "risk": "'휩쓰는 것'(수로 정원의 휩쓰는 팔)의 갈래다. 지금 시계탑의 종 줄 타기는 다시 쓰지 않는다."},
    {"code": "아", "name": "자동인형 행렬", "beat": "④ 꼭대기", "line": "정오가 가까워 꼭대기의 체스 기물 인형들(킹 · 룩 · 폰)이 궤도를 따라 테라스를 한 바퀴 돈다. 길이 궤도를 가로지르고, 부딪히면 난간 없는 가장자리 밖으로 밀린다.",
     "who": "자동인형 — 정오 타종의 주인공", "act": "피하기 · 몸싸움", "scenes": (s_auto1, s_auto2),
     "risk": "깃발 연무뜰의 행진 대열 · 대계단의 기병 돌진과 닮았다. 따라붙는 구간 A를 고르시면 인형은 종을 치는 모습으로만(장치 아님)."},
    {"code": "자", "name": "쫓아오는 바늘", "beat": "⑤ 문자판", "line": "시계공이 안에서 바늘을 정오로 맞추는 중 — 분침이 한 똑딱에 한 칸씩 숫자를 건너간다. 폰은 숫자 턱을 하나씩 내려뛰며 문자판을 내려오는데, 바늘이 뒤에서 쫓아와 늦으면 쓸려 떨어진다.",
     "who": "시계공 — 문자판 가운데 뒤에서 바늘을 돌린다", "act": "뛰어내리기 · 다이빙 · 박자", "scenes": (s_hand1, s_hand2),
     "risk": "도는 팔은 수로 정원의 휩쓰는 팔과 갈래가 같다 — 여기는 위에서 쫓아온다. 문자판을 시계 방향(동쪽 반)으로 내려오게 길을 뒤집어야 한다(구조 그림은 서쪽 반). 내려뛰는 높이는 4 m 안쪽."},
    {"code": "차", "name": "분침 타고 내려가기", "beat": "⑤ 문자판", "line": "시계공이 바늘을 돌릴 때 분침 끝에 매달려 XII에서 VI까지 실려 내려가 다리로 내린다(지금 시계탑의 분침을 거꾸로).",
     "who": "시계공", "act": "매달려 실려 가기", "scenes": (s_ride1, s_ride2),
     "risk": "타고 실려 가는 비트다 — 이번 불만의 갈래라 넣는다면 이것 하나만. R781에 직접 청하신 분침을 남기고 싶으시면 자 대신."},
]
RECOMMENDED = ("가", "다", "바", "자")

CLASH = [
    ("앞 · ① 진자 구덩이 앞", "출발 무리가 계단 발치 앞에서 진자가 지나가길 기다린다",
     "진자 쪽으로 밀면 맞아 모래 구덩이로", "미는 사람도 진자가 쓰는 자리 끝에 서 있다", "약 3초"),
    ("가운데 · ② 드럼 사이", "드럼에서 드럼으로 건너뛰는 곳은 한 사람 폭이다",
     "도는 드럼 위에서 밀면 기계실 바닥으로", "미는 사람도 도는 드럼 위 — 멈추면 같이 실린다", "약 4초"),
    ("가운데 · ③ 종틀 들보", "망치가 올라가는 세 똑딱 동안 다들 들보를 잡으려 한다",
     "잡은 손을 떼게 밀거나 잡아 끌면 '댕'에 떨어진다", "밀려면 들보를 놓아야 한다 — 같이 떨린다", "약 4초"),
    ("뒤 · ④ 망치 줄 사이 들보(고르는 자리)", "줄마다 누가 먼저 망치 자루에 오를지 버틴다",
     "안 가 본 망치로 밀어 넣는다 — 틀리면 그 사람만 그물로", "들보가 좁아 미는 사람도 밀려 자루에 오른다", "약 7초"),
]


# ---------------------------------------------------------------- sheet 1: ideas
FILL = {"stone": COL["stone"], "brick": COL["brick"], "iron": COL["iron"], "cream": COL["dial"], "wood": COL["wood"],
        "gold": COL["gold"], "slate": COL["slate"], "copper": COL["copper"], "dark": COL["dark"]}


def plan_map(g, x0, y0, s=2.6):
    d = json.load(open(OPTIONS, encoding="utf-8"))
    opt = [o for o in d["options"] if o.get("recommended")][0]
    X = lambda px: x0 + (px + 18) * s
    Z = lambda pz: y0 + (76 - pz) * s
    g.rect(X(-18), Z(76), 36 * s, 76 * s, "#cfd6d0", "#6b4a2a", 1.2)
    for t in opt["things"]:
        fill = FILL.get(t.get("fill"), COL["stone"])
        dashed = t.get("dashed")
        if "rect" in t:
            a, b, c, e = t["rect"]
            if dashed:
                g.rect(X(a), Z(e), (b - a) * s, (e - c) * s, "none", "#6b5a4a", 0.6, 0, 1, "3 2")
            else:
                g.rect(X(a), Z(e), (b - a) * s, (e - c) * s, fill, "#4a3a2a", 0.7, 0, min(1.0, t.get("opacity", 1.0) + 0.2))
        elif "circle" in t:
            cx, cz, r = t["circle"]
            g.circle(X(cx), Z(cz), r * s, "none" if dashed else fill, "#6b5a4a", 0.7, 1, "3 2" if dashed else None)
    pts = opt["way"]
    g.path("M" + " L".join("%.1f,%.1f" % (X(p[0]), Z(p[2])) for p in pts), "none", COL["red"], 2.2)
    for n, (i, _name) in enumerate(opt["beats"]):
        p = pts[i]
        g.circle(X(p[0]), Z(p[2]), 8, "#ffffff", COL["red"], 1.6)
        g.text(X(p[0]), Z(p[2]) + 4, "①②③④⑤⑥"[n], 10, COL["red"], True, "middle")
    g.text(X(0), Z(0) + 14, "입구", 10, INK, False, "middle")
    g.text(X(0), Z(76) - 5, "출구", 10, INK, False, "middle")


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
    g.lines(x + 14, yy + 4, "앞 · 가운데 · 뒤에 고루 넷(⑤ 숫자 턱도 — 바늘이 오기 전에 밀어내기, 약 5초). 미는 사람도 같은 위험한 자리에 서고, 밀려나도 3 ~ 7초 안쪽이다. "
            "테스트 지표: 6 대 6에서 종틀 들보의 밀치기와 망치 들보의 밀어 넣기가 판마다 한 번 넘게 일어나는가.", 90, 11, COL["note"])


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
            g.text(cur + seg / 2, by + bh + 30 + (12 if i % 2 else 0), device, 9, "#8a3a12", False, "middle")
        cur += seg
    g.rect(cur, by, HAMMER_ALONE * px, bh, "none", COL["red"], 1.4, 0, 1, "4 3")
    g.text(cur + HAMMER_ALONE * px / 2, by + 21, "+%.1f" % HAMMER_ALONE, 10, COL["red"], True, "middle")
    for t, lab, col in ((SOLO, "보통 한 명 %d초" % round(SOLO), INK), (SOLO * CROWD, "열두 명 ×1.12 → %d초" % round(SOLO * CROWD), "#2f6f4e")):
        g.line(bx + t * px, by - 8, bx + t * px, by + bh + 50, col, 1.6, "2 2")
        g.text(bx + t * px + 4, by + bh + 64, lab, 11, col, True, "start" if t > SOLO else "end")
    g.text(x, by + bh + 88, "길 %d m(구조 A 그대로)를 초당 %.1f m로 %d초 + 장치 몫(주황) %d초. 오르기 두 곳은 벽 3.5 m(초당 1.2 m)가 달리기보다 더 드는 몫. "
           "빨간 점선은 선두 혼자 꼭대기에서 평균 잃는 %.1f초(구간의 %d %%)로, 보통 한 명의 합에는 넣지 않는다."
           % (round(DIST), RUN, round(DIST / RUN), round(SOLO - DIST / RUN), HAMMER_ALONE, round(100 * HAMMER_ALONE / SECTION)), 11, COL["note"])


def sheet_ideas(path):
    W, cw, ch, gap = 1600, 505, 352, 12
    rows = (len(IDEAS) + 2) // 3
    top = 430
    H = top + rows * (ch + 14) + 225
    g = Svg(W, H)
    g.text(30, 40, "2-2 왕실 시계탑 다시 설계 (구조 A 탑을 넘어간다) — 장치 아이디어 열 가지", 24, INK, True)
    g.text(30, 64, "제안 스케치 · 설계를 그린 것이지 게임 화면이 아니다 · 숫자는 손계산 · 사람이 달려 본 적 없음 · 흰 폰 = 백 팀, 검은 폰 = 흑 팀, "
                   "가죽 앞치마 = 시계공, 붉은 모자 = 종지기, 보라 = 시계의 박자로 움직이는 것", 12, COL["note"])
    plan_map(g, 30, 96, 2.55)
    tx = 150
    g.text(tx, 104, "이 탑의 규칙: 탑 전체가 진자 하나의 박자로 '똑딱'인다 — 진자가 한 번 흔들릴 때마다(약 %.1f초) 기계가 한 칸씩 움직이고, 그 사이엔 멈춘다." % TICK, 15, INK, True)
    g.text(tx, 124, "사람(시계공 · 종지기)이 하는 일만 제 박자다. 정오 타종 날 — 시계공은 추를 감고 바늘을 맞추고, 종지기는 시험 타종을 하고, 정오에 꼭대기 인형이 종을 친다.", 12, INK)
    rows_t = [("① 추 우물 (바닥 0 m)", "가 진자 구덩이 · 나 추 밑으로"),
              ("② 기계실 (7.5 m, 기계 틀 9.5 m)", "다 감는 드럼 · 라 똑딱 닻 다리 · 마 톱니 바퀴살 문"),
              ("③ 종루 (15 m)", "바 큰 종 울림 · 사 흔드는 종"),
              ("④ 꼭대기 종 테라스 (22 m)", "따라붙는 구간 후보 A 정오 종 망치 (다음 그림) · 또는 아 자동인형 행렬"),
              ("⑤ 북쪽 문자판 (밖, 22 → 8 m)", "자 쫓아오는 바늘 · 차 분침 타고 내려가기 · 또는 따라붙는 구간 후보 B 청소 발판"),
              ("⑥ 윗궁 다리 (8 m)", "장치 없이 — 따라붙은 무리가 같이 출구로 달린다"),
              ("오르막 셋", "① → ② 서쪽 벽 계단 · ② → ③ · ③ → ④ 벽 3.5 m 한 번씩 + 계단 — 벽은 설계서에서 '벌어지는 상황'으로")]
    for i, (a, b) in enumerate(rows_t):
        yy = 156 + i * 26
        g.rect(tx, yy - 17, 1420, 24, "#f3ecdc" if i % 2 == 0 else PAPER, "none", 0)
        g.text(tx + 8, yy, a, 13, INK, True)
        g.text(tx + 300, yy, b, 13)
    g.text(tx, 354, "권하는 짝: ① 가 진자 · ② 다 감는 드럼 · ③ 바 큰 종 울림 · ④ 따라붙는 구간 A · ⑤ 자 쫓아오는 바늘 · ⑥ 달리기 — "
                    "박자 보고 달려 건너기 → 도는 드럼 위 균형 → 매달려 버티기 → 고르기 → 뛰어내리기 → 달리기.", 13, "#8a3a12", True)
    g.text(tx, 374, "타고 실려 가는 비트가 없다(지금은 넷). 벽타기는 오르막 두 곳의 3.5 m뿐(지금은 여섯 비트). 주된 동작이 같은 중반 칸의 대계단(피하기 · 점프) · "
                    "대연회장(타기 · 줄) · 왕궁 주방(틈 노리기 · 균형)과 갈린다.", 12, INK)
    g.text(tx, 396, "생각했다가 뺀 것: 추에 올라타 오르내리기 · 원통 판자 타기 · 톱니 블록 벽(지금 시계탑 — 타기와 벽타기) · 종 줄 타기(대연회장의 줄) · "
                    "좌우가 번갈아 열리는 똑딱 문(대계단의 체스 시계 문)", 11, COL["note"])
    g.text(tx, 414, "· 뻐꾸기 문(초상화 회랑의 문) · 디딤바퀴(왕궁 주방의 눕힌 솥 굴) · 시계공 사다리 넘어뜨리기(성벽길의 공성 사다리)", 11, COL["note"])
    for i, idea in enumerate(IDEAS):
        cx = 30 + (i % 3) * (cw + gap)
        cy = top + (i // 3) * (ch + 14)
        rec = idea["code"] in RECOMMENDED
        g.rect(cx, cy, cw, ch, "#fffaf0" if rec else "#ffffff", "#c9a23f" if rec else "#9a8f80", 2 if rec else 1, 8)
        g.text(cx + 14, cy + 26, "%s  %s%s" % (idea["code"], idea["name"], "  (권함)" if rec else ""), 17, INK, True)
        g.text(cx + cw - 14, cy + 26, idea["beat"], 12, COL["red"], True, "end")
        g.lines(cx + 14, cy + 46, idea["line"], 44, 11, "#4a4036")
        s1, s2 = idea["scenes"]
        s1(g, cx + 6, cy + 96)
        s2(g, cx + 254, cy + 96)
        yy = cy + 250
        for lab, key in (("누가 하나", "who"), ("폰이 하는 것", "act"), ("걸리는 점", "risk")):
            g.text(cx + 14, yy, lab, 11, "#8a3a12" if lab == "걸리는 점" else "#2f6f4e", True)
            yy = g.lines(cx + 96, yy, idea[key], 37, 11) + 4
    last = len(IDEAS) % 3
    if last:
        px0 = 30 + last * (cw + gap)
        clash_panel(g, px0, top + (rows - 1) * (ch + 14), W - 30 - px0 + 1, ch)
    time_strip(g, 30, top + rows * (ch + 14) + 30, W - 60)
    g.save(path)


# ---------------------------------------------------------------- sheet 2: catch-up candidates (each scene in 330 x 210)
def hammer(g, px, py, length, angle, head=14, fill=None, dash=None):
    # a chime hammer on its lever: pivot at (px, py), the head at the other end; angle in degrees below horizontal
    fill = fill or COL["iron"]
    a = math.radians(angle)
    hx, hy = px + length * math.cos(a), py + length * math.sin(a)
    if dash:
        g.line(px, py, hx, hy, "#8a6a4a", 1.2, dash)
        g.rect(hx - head / 2, hy - head / 2, head, head, "none", INK, 1, 2, 1, dash)
        return hx, hy
    g.line(px, py, hx, hy, "#8a6a4a", 5)
    g.line(px, py, hx, hy, INK, 0.6)
    g.circle(px, py, 3.5, COL["brass"], INK, 0.8)
    g.rect(hx - head / 2, hy - head / 2, head, head, fill, INK, 1, 2)
    return hx, hy


def hammers_top(g, x, y, tripped=(), q=True):
    # the open bell-cote seen from above: beams across the bell shaft, five rows of two hammer levers (west, east)
    g.rect(x + 8, y + 26, 314, 160, "#3d3732", "none", 0)
    net(g, x + 14, y + 172, 302, 10)
    for k in range(6):
        g.rect(x + 8 + k * 61, y + 30, 14, 152, COL["wood"], INK, 1)
    for k in range(5):
        bx = x + 22 + k * 61
        for j, by in enumerate((y + 66, y + 140)):
            if (k, j) in tripped:
                g.rect(bx + 6, by - 5, 41, 10, "#5a4a3a", INK, 0.8, 0, 0.6)
                g.text(bx + 26, by + 4, "댕", 9, COL["red"], True, "middle")
                continue
            g.rect(bx + 2, by - 4, 47, 8, "#8a6a4a", INK, 0.8)
            g.rect(bx + 34, by - 8, 14, 16, COL["iron"], INK, 0.8, 2)
            bell(g, bx + 26, by + 12, 16)
        if q:
            g.text(bx + 26, y + 108, "?", 15, COL["red"], True, "middle")


def s_ham1(g, x, y):
    box(g, x, y, 330, 210, "위에서 본 꼭대기 종각 — 다섯 줄, 줄마다 망치 둘")
    hammers_top(g, x, y)
    pawn(g, x + 15, y + 76, 0.7, "w")
    pawn(g, x + 15, y + 150, 0.7, "b")
    g.text(x + 14, y + 205, "젖혀 건 망치 자루 둘 — 하나는 '첫 음' 망치라 걸쇠가 얕다", 10, COL["red"], True)


def s_ham2(g, x, y):
    box(g, x, y, 330, 210, "옆에서 — 자루 머리 쪽으로 가면")
    g.rect(x + 10, y + 90, 40, 20, COL["wood"], INK)
    g.rect(x + 280, y + 90, 40, 20, COL["wood"], INK)
    bell(g, x + 210, y + 118, 56)
    hammer(g, x + 50, y + 92, 150, -4, 18, None, "4 3")
    hx, hy = hammer(g, x + 50, y + 92, 140, 12, 18, None)
    g.path("M%d,%d A60,60 0 0 1 %d,%d" % (x + 196, y + 72, x + 196, y + 112), "none", COL["red"], 1.8, None, True)
    ring(g, x + 210, y + 150, 34)
    pawn(g, x + 132, y + 196, 0.8, "w", fallen=True)
    net(g, x + 60, y + 196, 220, 8)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 150, y + 96, x + 150, y + 140, x + 136, y + 184), "none", COL["red"], 1.8, "4 3", True)
    g.text(x + 14, y + 36, "걸쇠가 빠져 망치가 휙 — 종이 '댕' 울린다", 11, COL["red"], True)
    g.text(x + 14, y + 52, "위의 폰은 종 우물 그물로 → 방금 선 들보에서 다시 (약 %d초)" % HAMMER_COST, 10, INK)


def s_ham3(g, x, y):
    box(g, x, y, 330, 210, "남는 것")
    hammers_top(g, x, y, tripped={(0, 1), (1, 0), (2, 0)}, q=False)
    for k, j in ((0, 0), (1, 1), (2, 1)):
        g.text(x + 48 + k * 61, (y + 66, y + 140)[j] - 10, "✓", 13, COL["keep"], True, "middle")
    ringer(g, x + 316, y + 186, 0.8)
    g.text(x + 14, y + 205, "친 망치는 종 위에 엎어져 그 판 내내 · 종은 웅웅 떤다", 10, COL["red"], True)


def s_ham4(g, x, y):
    box(g, x, y, 330, 210, "고르는 자리 — 줄 사이 들보")
    g.rect(x + 120, y + 110, 50, 70, COL["wood"], INK)
    hammer(g, x + 170, y + 118, 120, -2, 16)
    g.text(x + 250, y + 100, "?", 16, COL["red"], True, "middle")
    bell(g, x + 260, y + 134, 40)
    pawn(g, x + 130, y + 110, 0.9, "w")
    pawn(g, x + 148, y + 110, 0.9, "b")
    pawn(g, x + 164, y + 110, 0.9, "w")
    g.line(x + 154, y + 96, x + 196, y + 100, COL["red"], 2, None, True)
    net(g, x + 20, y + 190, 290, 8)
    g.text(x + 14, y + 36, "안 가 본 망치로 상대를 밀어 넣는다", 11, COL["red"], True)
    g.text(x + 14, y + 52, "들보가 좁아(두세 명) 미는 사람도 밀려 오른다", 11, INK)


def plank(g, x, y, w=46, tipped=False, side=1):
    # a dial cleaner's plank on two ropes, seen from the front; tipped = one rope slipped, hanging on end
    if tipped:
        px = x + (w if side > 0 else 0)
        g.line(px, y - 34, px, y - 2, "#8a6a4a", 1)
        g.rect(px - 3, y - 2, 6, w * 0.8, COL["wood"], INK, 0.8)
        return
    g.line(x + 3, y - 34, x + 3, y, "#8a6a4a", 1)
    g.line(x + w - 3, y - 34, x + w - 3, y, "#8a6a4a", 1)
    g.rect(x, y, w, 6, COL["wood"], INK, 0.8)


def plank_wall(g, x, y, tipped=(), q=True):
    g.rect(x + 8, y + 22, 314, 18, COL["slate"], INK, 0.8)
    g.text(x + 14, y + 35, "꼭대기 테라스 22 m — 기중기 팔", 9, "#ffffff")
    g.circle(x + 165, y + 120, 90, COL["dial"], "#c9bfae", 1, 0.6)
    for k in range(PLANK_ROWS):
        yy = y + 58 + k * 26
        for j, xx in enumerate((x + 50 + k * 10, x + 220 - k * 10)):
            plank(g, xx, yy, 46, (k, j) in tipped, 1 if j == 0 else -1)
            if q and (k, j) not in tipped:
                g.text(xx + 23, yy - 4, "?", 11, COL["red"], True, "middle")
    g.rect(x + 120, y + 182, 90, 8, COL["stone"], INK, 0.8)
    g.text(x + 165, y + 180, "다리 8 m", 8, INK, False, "middle")


def s_plank1(g, x, y):
    box(g, x, y, 330, 210, "밖에서 본 문자판 — 다섯 단, 단마다 발판 둘")
    plank_wall(g, x, y)
    pawn(g, x + 74, y + 58, 0.6, "w")
    pawn(g, x + 244, y + 58, 0.6, "b")


def s_plank2(g, x, y):
    box(g, x, y, 330, 210, "틀리면 — 한쪽 줄이 미끄러져")
    g.line(x + 120, y + 40, x + 120, y + 80, "#8a6a4a", 1.2)
    g.rect(x + 117, y + 80, 6, 60, COL["wood"], INK, 0.9)
    g.line(x + 180, y + 40, x + 180, y + 60, "#8a6a4a", 1.2, "3 2")
    pawn(g, x + 200, y + 190, 0.85, "w", fallen=True)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 140, y + 84, x + 196, y + 110, x + 198, y + 176), "none", COL["red"], 1.8, "4 3", True)
    g.rect(x + 10, y + 196, 310, 10, COL["dark"], "none", 0, 0, 0.4)
    g.text(x + 14, y + 36, "발판이 수직으로 기울어 바깥 골짜기로 쏟는다", 11, COL["red"], True)
    g.text(x + 14, y + 52, "방금 선 발판에서 다시 (약 %d초)" % PLANK_COST, 10, INK)


def s_plank3(g, x, y):
    box(g, x, y, 330, 210, "남는 것")
    plank_wall(g, x, y, tipped={(0, 1), (1, 0), (2, 1), (3, 0)}, q=False)
    g.text(x + 14, y + 205, "기운 발판은 그 판 내내 한 줄에 매달려 흔들린다", 10, COL["red"], True)


def s_plank4(g, x, y):
    box(g, x, y, 330, 210, "고르는 자리 — 바로 위 단의 발판")
    plank(g, x + 100, y + 100, 120)
    pawn(g, x + 130, y + 100, 0.9, "w")
    pawn(g, x + 150, y + 100, 0.9, "b")
    pawn(g, x + 172, y + 100, 0.9, "w")
    plank(g, x + 60, y + 170, 70)
    plank(g, x + 200, y + 170, 70)
    g.text(x + 95, y + 162, "?", 14, COL["red"], True, "middle")
    g.text(x + 235, y + 162, "?", 14, COL["red"], True, "middle")
    g.line(x + 160, y + 112, x + 210, y + 156, COL["red"], 2, None, True)
    g.text(x + 14, y + 36, "흔들리는 발판 위에서 밀어 떨어뜨린다", 11, COL["red"], True)
    g.text(x + 14, y + 52, "무리가 뭉칠 자리는 꼭대기 테라스 끝뿐이다", 11, INK)


def sheet_catchup(path, numbers_path):
    W = 1600
    BH = 530
    H = 90 + 2 * (BH + 15) + 20
    g = Svg(W, H)
    g.text(30, 40, "2-2 왕실 시계탑 (구조 A) — 따라붙는 구간 후보 둘 (감춰진 정답: 먼저 간 사람이 틀려 가며 찾고, 뒷사람은 보고 지나간다)", 22, INK, True)
    g.text(30, 64, "제안 스케치 · 손계산 · 사람이 달려 본 적 없음 · '10초 앞선 선두'는 catch-up.md의 둘만 달리는 모형 · 쉬운 길(구제)은 이번 맵들에서 하지 않는다(사용자 12-09)", 12, COL["note"])
    blocks = [
        ("A 정오 종 망치 (권함)", "④ 꼭대기 종 테라스 — 출구 앞 약 55 m",
         "꼭대기는 지붕 대신 정오의 종 열 개를 건 열린 종각이다. 종지기가 정오 노래를 칠 망치 열 개를 젖혀 걸어 두었고, 길은 종 우물 위를 다섯 줄로 건넌다 — 줄마다 망치 자루 둘(서 · 동). "
         "겉모습은 똑같고, 줄마다 하나는 '첫 음' 망치라 걸쇠를 얕게 걸어 두었다 — 어느 쪽인지는 판마다 씨앗으로 정한다(모든 PC에서 같다).",
         (s_ham1, s_ham2, s_ham3, s_ham4),
         [("틀리면", "무게가 자루 한가운데를 지나 머리 쪽으로 가야 걸쇠가 빠진다 — 밑동만 밟아 볼 수 없다. 망치가 휙 내려쳐 종이 '댕' 울리고, 위의 폰은 종 우물의 그물로 떨어져 방금 선 들보에서 다시 — 약 %d초" % HAMMER_COST),
          ("남는 것", "친 망치는 그 판 내내 종 위에 엎어져 있고 그 종은 웅웅 떤다. 틀릴 때마다 종이 한 번 울려 탑 전체가 듣는다(다섯 번 틀리면 정오 노래 다섯 음). 젖혀진 채 남은 쪽이 곧 정답"),
          ("서서 고르는 자리", "줄 사이의 종틀 들보(약 2 × 3 m) — 두세 명. 들머리(테라스 남쪽 끝)는 넓어 무리가 뭉친다. 들보마다 체크포인트"),
          ("선두와 무리", "다섯 줄 × ½ × %d초 = %.1f초(구간 %d초의 %d %%). 10초 앞선 선두는 나갈 때 평균 %.1f초 앞서 있고, %d %%의 판에서 따라잡힌다(통과 기준: 절반 넘게, 2.5초 아래). 한 번도 안 틀릴 확률 %.0f %%"
           % (HAMMER_COST, HAMMER_ALONE, round(SECTION), round(100 * HAMMER_ALONE / SECTION), HAMMER_GAP, round(100 * HAMMER_CAUGHT), 100 * 0.5 ** HAMMER_ROWS)),
          ("다른 구간과", "유리 징검다리(밟자마자 깨져 떨어지고 15초 뒤 다시 붙는다) · 풀린 샹들리에(매달린 것이 내려앉는다) · 왕궁 주방의 헐거운 통구이(밟고 선 것이 돌아 엎어진다)와 달리 '밟고 선 지레가 내려쳐 종을 친다' — 틀린 것이 소리로도 남는다. 고르는 자리는 종틀 들보"),
          ("걸리는 점", "종 우물이 아래 종루(15 m)까지 뚫려 있어 그물(지연 있는 체크포인트 상자)이 꼭 있어야 한다 — 없으면 7 m 아래 종루로 떨어져 한참 되돌아간다. 종소리가 겹치면 시끄럽다 — 음을 정오 노래의 음으로. 좁은 자루 위를 걷는 느낌을 회색 상자에서 먼저 볼 것")]),
        ("B 문자판 청소 발판", "⑤ 북쪽 문자판 — 출구 앞 약 35 m",
         "시계공 견습생들이 정오 전에 문자판을 닦으려 꼭대기 기중기 팔에서 두 줄 작업 발판을 다섯 단으로 내려 두었다(22 → 8 m, 단마다 약 2.3 m). 단마다 발판 둘 — "
         "하나는 한쪽 줄이 기중기 고리에 감기기만 하고 매이지 않았다. 폰은 발판에서 발판으로 내려뛴다.",
         (s_plank1, s_plank2, s_plank3, s_plank4),
         [("틀리면", "무게가 발판 한가운데를 지나면 풀린 줄이 미끄러져 발판이 수직으로 기울고, 위의 폰은 바깥 골짜기로 쏟겨(8 m 규칙) 방금 선 발판에서 다시 — 약 %d초" % PLANK_COST),
          ("남는 것", "기운 발판은 그 판 내내 한 줄에 매달려 수직으로 흔들린다 — 꼭대기에서 내려다보면 다 보인다"),
          ("서서 고르는 자리", "바로 위 단의 발판(3 × 1 m) — 두세 명. 무리는 꼭대기 테라스 끝에서만 뭉친다"),
          ("선두와 무리", "다섯 단 × ½ × %d초 = %d초(%d %%). 10초 앞선 선두 → 평균 %.1f초, %d %%의 판에서 따라잡힌다. 한 번도 안 틀릴 확률 %.0f %%"
           % (PLANK_COST, round(PLANK_ALONE), round(100 * PLANK_ALONE / SECTION), PLANK_GAP, round(100 * PLANK_CAUGHT), 100 * 0.5 ** PLANK_ROWS)),
          ("다른 구간과", "매달린 것이 실패한다는 점에서 대연회장의 풀린 샹들리에(내려앉는다)와 가깝다 — 여기는 기울어 쏟는다. 고르는 자리는 흔들리는 발판"),
          ("걸리는 점", "샹들리에와 닮은 것. 기운 쪽에서 떨어진 폰이 아래 단 발판에 내려앉으면 지름길이 되므로 바깥으로 쏟도록. 이것을 고르시면 ⑤의 바늘은 빠지고, ④ 꼭대기는 아 자동인형 행렬이나 장치 없는 달리기로")]),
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
            yy = g.lines(bx + 140, yy, txt, 116, 12) + 4
    g.save(path)
    with open(numbers_path, "w", encoding="utf-8", newline="\r\n") as f:
        f.write("2-2 Royal Clock Tower redesign, device proposal (R1075) - rough numbers, nobody has run it\n")
        f.write("tick %.1f s (6.4 m pendulum)\n" % TICK)
        f.write("recommended set, stretch by stretch (m, run s, device s):\n")
        for label, dist, run, device, extra in TIMES:
            f.write("  %-8s %6.1f m %5.1f s + %4.1f s  %s\n" % (label, dist, run, extra, device))
        f.write("way %.0f m (structure A), ordinary runner %.0f s, twelve players %.0f s (x%.2f)\n" % (DIST, SOLO, SOLO * CROWD, CROWD))
        f.write("lead %.0f s\n" % LEAD)
        f.write("A noon chime hammers: rows %d, cost %.1f s, alone %.1f s (%.0f %%), clean %.1f %%, gap %.2f s, caught %.0f %%\n"
                % (HAMMER_ROWS, HAMMER_COST, HAMMER_ALONE, 100 * HAMMER_ALONE / SECTION, 100 * 0.5 ** HAMMER_ROWS, HAMMER_GAP, 100 * HAMMER_CAUGHT))
        f.write("B dial cleaners' planks: rows %d, cost %.1f s, alone %.1f s (%.0f %%), clean %.1f %%, gap %.2f s, caught %.0f %%\n"
                % (PLANK_ROWS, PLANK_COST, PLANK_ALONE, 100 * PLANK_ALONE / SECTION, 100 * 0.5 ** PLANK_ROWS, PLANK_GAP, 100 * PLANK_CAUGHT))


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else HERE
    sheet_ideas(os.path.join(out, "R1075_RoyalClockTower_Ideas.svg"))
    sheet_catchup(os.path.join(out, "R1075_RoyalClockTower_CatchUp.svg"), os.path.join(HERE, "royal_clock_tower_ideas_numbers.txt"))
    print(open(os.path.join(HERE, "royal_clock_tower_ideas_numbers.txt"), encoding="utf-8").read())

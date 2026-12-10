# Sketches for the device proposal of the 2-5 Royal Kitchen (structure A, the half-sunken kitchen, R1063).
# Ten device ideas for the six beat places, where the two teams clash, a rough time line of the recommended set,
# and two hidden-answer (catch-up) candidates. Sketches only - the plan is royal_kitchen_options.json (option A);
# the new numbers are rough and live in this one file; nothing here is in the game.
#
#   python royal_kitchen_ideas.py <out folder>
#
# Writes R1063_RoyalKitchen_Ideas.svg, R1063_RoyalKitchen_CatchUp.svg and royal_kitchen_ideas_numbers.txt.
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
OPTIONS = os.path.join(HERE, "royal_kitchen_options.json")

# ---------------------------------------------------------------- the numbers (one place)
RUN = 2.5            # m/s, a pawn's run
CROWD = 1.12         # twelve players (numbers.md)
LEAD = 10.0          # s, the lead followed through
ROAST_ROWS, ROAST_COST = 5, 7.0   # A: gaps in the mantle, two roasts each; s lost when a loose roast turns over
ROAST_KNOWN = 1.2                 # s per gap to walk the known-good roast once everything is shown
POTS_ROWS, POTS_COST = 6, 6.0     # B: steps of the pot stair, two towers each; s lost (on average) when one topples

# The recommended set, stretch by stretch: (label, first way point, last way point, device, extra seconds, metres added).
# Extra seconds are a guess at what the device adds for an ordinary runner once the catch-up rows are known.
# Structure A as drawn is about 250 m and comes out short of 150 s, so the scullery (one more pot) and the worktable
# (a longer board) are lengthened here - the design document will move the way points.
STRETCHES = [
    ("회랑", 0, 3, "", 0.0, 0),
    ("① 접시 선반", 3, 6, "가 접시 꽂이", 5.0, 0),
    ("② 세척장", 6, 8, "다 눕힌 솥 굴", 6.5, 16),
    ("펌프", 8, 9, "라 펌프 손잡이", 2.0, 0),
    ("③ 작업대", 9, 12, "마 송송 써는 칼", 7.0, 14),
    ("도마", 12, 13, "바 도마째 솥으로", 4.5, 0),
    ("④ 화구", 13, 16, "사 팬 뒤집기", 6.0, 0),
    ("⑤ 맨틀", 16, 19, "따라붙는 구간 A", ROAST_ROWS * ROAST_KNOWN, 0),
    ("⑥ 배식대", 19, 22, "냄비 계단", 1.5, 0),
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
    for label, a, b, device, extra, add in STRETCHES:
        dist = sum(math.dist(way[i], way[i + 1]) for i in range(a, b)) + add
        out.append((label, dist, dist / RUN, device, extra, add))
    return out


TIMES = stretch_times()
DIST = sum(t[1] for t in TIMES)
ADDED = sum(t[5] for t in TIMES)
SOLO = sum(t[2] + t[4] for t in TIMES)           # an ordinary runner, catch-up rows known
SECTION = SOLO
ROAST_GAP, ROAST_CAUGHT = follow(ROAST_ROWS, ROAST_COST)
POTS_GAP, POTS_CAUGHT = follow(POTS_ROWS, POTS_COST)
ROAST_ALONE = ROAST_ROWS * 0.5 * ROAST_COST
POTS_ALONE = POTS_ROWS * 0.5 * POTS_COST

# ---------------------------------------------------------------- svg helpers
INK = "#3a2a1c"
PAPER = "#faf5ea"
COL = {"orange": "#e07a2e", "red": "#c0392b", "wood": "#b98a5a", "cream": "#f4ecd8", "stone": "#d9d2c3",
       "slate": "#a9a39a", "dark": "#5a5048", "water": "#bfe0ef", "copper": "#c8794a", "iron": "#6e6a66",
       "brick": "#b5654a", "tan": "#d8c3a0", "white": "#ffffff", "sky": "#eef2f2", "keep": "#2f8a4e",
       "note": "#6a5f52", "leek": "#8fbf6f", "meat": "#9a5a32", "pale": "#f1dcc6", "steel": "#cfd6dc",
       "fire": "#f08a24", "flame": "#f6c945", "skin": "#f0dcc4", "foam": "#efe6c8"}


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


def servant(g, x, y, s=1.0):
    # a palace servant: a pawn-shaped worker in a cap (the people of the palace are pawn-shaped)
    g.poly([(x - 6 * s, y), (x + 6 * s, y), (x + 3 * s, y - 11 * s), (x - 3 * s, y - 11 * s)], "#d8c8a8", INK, 1)
    g.circle(x, y - 15 * s, 4.8 * s, "#e9d9bb", INK, 1)
    g.rect(x - 5 * s, y - 21 * s, 10 * s, 3 * s, "#6b4a2a", INK, 0.8)


def toque(g, x, y, s=1.0):
    # a cook's white hat sitting on a head whose top is at (x, y)
    g.rect(x - 7 * s, y - 8 * s, 14 * s, 8 * s, "#ffffff", INK, 0.9)
    for dx in (-5, 0, 5):
        g.circle(x + dx * s, y - 10 * s, 5 * s, "#ffffff", INK, 0.9)
    g.rect(x - 6.5 * s, y - 8.5 * s, 13 * s, 3 * s, "#ffffff", "none", 0)


def cook(g, x, y, s=1.0):
    # a cook piece: a pawn-shaped body in an apron and a toque, standing at (x, y)
    g.poly([(x - 8 * s, y), (x + 8 * s, y), (x + 4 * s, y - 16 * s), (x - 4 * s, y - 16 * s)], "#efe9dc", INK, 1)
    g.poly([(x - 5 * s, y), (x + 5 * s, y), (x + 3 * s, y - 11 * s), (x - 3 * s, y - 11 * s)], "#ffffff", INK, 0.8)
    g.circle(x, y - 21 * s, 6 * s, COL["skin"], INK, 1)
    toque(g, x, y - 26 * s, s * 0.9)


def hand(g, x, y, s=1.0, sx=None, sy=None, label=None):
    # a giant cook's mitten hand at (x, y), its sleeve coming in from (sx, sy) at the edge of the scene
    if sx is not None:
        g.line(sx, sy, x, y, "#efe9dc", 13 * s)
        g.line(sx, sy, x, y, INK, 0.8)
    g.rect(x - 9 * s, y - 7 * s, 18 * s, 14 * s, COL["skin"], INK, 1, 6 * s)
    g.circle(x - 9 * s, y - 2 * s, 4 * s, COL["skin"], INK, 0.9)
    if label:
        g.text(x + 12 * s, y - 9 * s, label, 9, COL["note"])


def star(g, x, y, r=6, fill="#f2c94c"):
    pts = []
    for i in range(10):
        a = -math.pi / 2 + i * math.pi / 5
        rr = r if i % 2 == 0 else r * 0.45
        pts.append((x + rr * math.cos(a), y + rr * math.sin(a)))
    g.poly(pts, fill, INK, 0.8)


def flame(g, x, y, s=1.0):
    # a flame standing on (x, y) - in the game, fire is drawn by code
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f Q%.1f,%.1f %.1f,%.1f Z" % (x - 6 * s, y, x - 7 * s, y - 10 * s, x, y - 20 * s,
                                                                       x + 7 * s, y - 10 * s, x + 6 * s, y), COL["fire"], "#b55a12", 0.8)
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f Q%.1f,%.1f %.1f,%.1f Z" % (x - 3 * s, y, x - 3 * s, y - 6 * s, x, y - 11 * s,
                                                                       x + 3 * s, y - 6 * s, x + 3 * s, y), COL["flame"], "none", 0)


def fire_bed(g, x, y, w):
    g.rect(x, y - 6, w, 6, "#5a4030", INK, 0.8)
    for i in range(int(w // 22)):
        flame(g, x + 11 + i * 22, y - 5, 0.9 if i % 2 else 1.2)


def plate_face(g, x, y, r, fill="#ffffff", dash=None):
    g.circle(x, y, r, fill, INK, 1, 1, dash)
    g.circle(x, y, r * 0.62, "none", "#9a8f80", 0.7, 1, dash)


def pot_body(g, x, y, w, h, fill=None, upside=False):
    # a pot standing on (x, y) - its left foot - w wide and h tall; upside = turned over to dry
    fill = fill or COL["copper"]
    g.rect(x, y - h, w, h, fill, INK, 1, 3)
    band = y - h + 3 if not upside else y - 5
    g.line(x - 2, band, x + w + 2, band, INK, 2)
    g.line(x - 6, y - h * 0.55, x, y - h * 0.55, INK, 2)
    g.line(x + w, y - h * 0.55, x + w + 6, y - h * 0.55, INK, 2)


def roast(g, cx, cy, rx, ry, flipped=False, glossy=False, spit=True):
    # a roast on its spit, seen from the side; flipped = turned under the spit, its pale underside showing
    if spit:
        g.line(cx - rx - 16, cy, cx + rx + 16, cy, "#555555", 2.4)
    if flipped:
        g.ellipse(cx, cy + ry * 0.9, rx, ry, COL["pale"], INK, 1)
        for dx in (-rx * 0.5, 0, rx * 0.5):
            g.line(cx + dx, cy + ry * 1.9, cx + dx, cy + ry * 1.9 + 6, "#c9a64a", 1.6, "2 2")
        return
    g.ellipse(cx, cy - ry * 0.1, rx, ry, COL["meat"], INK, 1)
    g.ellipse(cx, cy - ry * 0.45, rx * 0.8, ry * 0.4, "#b8743f", "none", 0)
    for dx in (-rx * 0.55, 0, rx * 0.55):
        g.line(cx + dx, cy - ry * 1.05, cx + dx, cy + ry * 0.85, "#efe0b8", 1.1)
    if glossy:
        for dx in (-rx * 0.3, rx * 0.35):
            star(g, cx + dx, cy - ry * 0.7, 3.5, "#fff6c2")


def box(g, x, y, w, h, title):
    g.rect(x, y, w, h, COL["sky"], "#9a8f80", 1)
    g.text(x + 6, y + 13, title, 10, COL["note"])


# ---------------------------------------------------------------- the ten ideas (each scene draws in a 245 x 135 box)
def s_rack1(g, x, y):
    box(g, x, y, 245, 135, "위에서 본 선반 한 단")
    g.rect(x + 10, y + 24, 225, 58, COL["wood"], INK)
    g.rect(x + 10, y + 100, 225, 26, "#d8b68e", INK, 0.8)
    g.text(x + 16, y + 118, "아랫단 (3.3 m 아래)", 9, COL["note"])
    for i in range(21):
        if 8 <= i <= 10:
            continue
        g.rect(x + 14 + i * 10.5, y + 82, 6, 16, "#ffffff", INK, 0.8)
    g.rect(x + 98, y + 82, 30, 16, "none", COL["red"], 1.4, 0, 1, "3 2")
    hand(g, x + 150, y + 52, 0.9, x + 245, y + 30, None)
    g.line(x + 140, y + 70, x + 140, y + 38, INK, 1.4, None, True)
    g.text(x + 158, y + 66, "마른 접시를 한 움큼", 9, INK)
    g.text(x + 158, y + 78, "빼 간다 (설거지 담당)", 9, INK)
    pawn(g, x + 62, y + 66, 0.9, "w")
    pawn(g, x + 84, y + 62, 0.9, "b")
    g.line(x + 90, y + 70, x + 110, y + 110, COL["red"], 1.8, None, True)
    g.text(x + 16, y + 40, "빈틈으로만 내려선다", 10, COL["red"], True)


def s_rack2(g, x, y):
    box(g, x, y, 245, 135, "옆에서 본 선반 — 꽂히면")
    g.rect(x + 8, y + 40, 90, 81, COL["wood"], INK)
    g.rect(x + 98, y + 72, 70, 49, COL["wood"], INK)
    g.rect(x + 168, y + 104, 70, 17, COL["wood"], INK)
    plate_face(g, x + 158, y + 60, 11, "none", "3 2")
    plate_face(g, x + 228, y + 92, 11)
    hand(g, x + 158, y + 26, 0.9, x + 245, y + 16)
    g.line(x + 158, y + 36, x + 158, y + 52, INK, 1.4, None, True)
    pawn(g, x + 136, y + 72, 0.9, "b", fallen=True)
    star(g, x + 150, y + 58)
    g.line(x + 150, y + 66, x + 122, y + 66, COL["red"], 1.8, None, True)
    g.text(x + 12, y + 30, "틈에 선 채 접시가 꽂히면", 10, COL["red"], True)
    g.text(x + 12, y + 60, "뒤로 밀려", 9, INK, True)
    g.text(x + 12, y + 72, "다음 틈까지 약 2초", 9, INK, True)


def s_throw1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 — 회랑에서 세척장으로")
    g.rect(x + 8, y + 30, 70, 10, COL["cream"], INK)
    servant(g, x + 30, y + 30, 0.8)
    servant(g, x + 55, y + 30, 0.8)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 62, y + 18, x + 150, y + 10, x + 215, y + 92), "none", COL["note"], 1.2, "4 3", True)
    for t in (0.25, 0.45, 0.65):
        px = (1 - t) ** 2 * (x + 62) + 2 * (1 - t) * t * (x + 150) + t * t * (x + 215)
        py = (1 - t) ** 2 * (y + 18) + 2 * (1 - t) * t * (y + 10) + t * t * (y + 92)
        g.ellipse(px, py, 7, 3, "#ffffff", INK, 0.9)
    hand(g, x + 222, y + 104, 0.9, x + 245, y + 135)
    g.rect(x + 70, y + 84, 90, 37, COL["wood"], INK)
    pawn(g, x + 110, y + 84, 0.9, "w", fallen=True)
    g.text(x + 122, y + 78, "다이빙으로 숙인다", 9, INK, True)
    g.text(x + 8, y + 58, "시종이 던지고", 9, COL["note"])
    g.text(x + 8, y + 70, "설거지 담당이 받는다", 9, COL["note"])


def s_throw2(g, x, y):
    box(g, x, y, 245, 135, "맞으면")
    g.rect(x + 8, y + 84, 229, 37, COL["wood"], INK)
    g.ellipse(x + 90, y + 58, 9, 4, "#ffffff", INK, 0.9)
    g.line(x + 30, y + 40, x + 84, y + 56, COL["note"], 1.2, "4 3", True)
    pawn(g, x + 110, y + 84, 1.0, "b", fallen=True)
    star(g, x + 98, y + 66)
    g.text(x + 12, y + 30, "접시에 맞아 넘어진다 — 1.2초", 10, COL["red"], True)
    g.text(x + 12, y + 110, "선반 밖(요리사들의 바닥)으로 밀리면 회랑부터", 9, COL["note"])


def s_drum1(g, x, y):
    box(g, x, y, 245, 135, "끝에서 본 눕힌 솥")
    cx, cy = x + 92, y + 72
    g.circle(cx, cy, 52, COL["copper"], INK, 1.4)
    g.circle(cx, cy, 45, "#4a3a30", INK, 1)
    g.path("M%.1f,%.1f A58,58 0 0 1 %.1f,%.1f" % (cx - 40, cy - 42, cx + 40, cy - 42), "none", COL["red"], 2, None, True)
    g.text(x + 150, y + 26, "천천히 돈다", 9, COL["red"], True)
    pawn(g, cx + 14, cy + 41, 0.9, "w")
    g.line(cx + 6, cy + 30, cx - 12, cy + 30, INK, 1.4, None, True)
    hand(g, x + 176, y + 46, 0.9, x + 245, y + 30)
    g.text(x + 160, y + 80, "솥 테를 잡고", 9, COL["note"])
    g.text(x + 160, y + 92, "돌리는 설거지 담당", 9, COL["note"])
    g.text(x + 150, y + 118, "바닥에 붙어 달린다", 10, INK, True)


def s_drum2(g, x, y):
    box(g, x, y, 245, 135, "옆에서 본 솥 굴 — 솔질")
    for i in range(3):
        bx = x + 10 + i * 76
        g.rect(bx, y + 54, 70, 62, COL["copper"], INK, 1, 6)
        g.rect(bx + 4, y + 60, 62, 50, "#4a3a30", "none", 0, 4)
    g.line(x + 245, y + 86, x + 150, y + 104, "#8a6a4a", 4)
    g.rect(x + 132, y + 98, 20, 12, "#c9a64a", INK, 0.8)
    for i in range(5):
        g.line(x + 134 + i * 4, y + 110, x + 134 + i * 4, y + 114, INK, 0.8)
    g.line(x + 128, y + 92, x + 104, y + 92, COL["red"], 1.6, None, True)
    g.text(x + 150, y + 48, "솔이 굴 속을 들락날락", 9, COL["note"])
    pawn(g, x + 70, y + 110, 0.8, "w")
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 76, y + 98, x + 110, y + 66, x + 160, y + 106), "none", INK, 1.4, "3 2", True)
    g.text(x + 12, y + 36, "솔 머리를 뛰어넘거나", 10, INK, True)
    g.text(x + 12, y + 48, "솥 사이 틈에서 비킨다", 10, INK, True)


def s_pump1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 본 펌프")
    g.rect(x + 30, y + 40, 16, 81, COL["iron"], INK)
    g.rect(x + 14, y + 60, 18, 8, COL["iron"], INK)
    g.rect(x + 196, y + 34, 45, 87, COL["cream"], INK)
    g.text(x + 200, y + 50, "작업대", 9, INK, True)
    g.text(x + 200, y + 62, "4.4 m", 9, COL["note"])
    g.line(x + 38, y + 42, x + 188, y + 26, INK, 3)
    g.line(x + 38, y + 42, x + 180, y + 106, INK, 1.2, "4 3")
    pawn(g, x + 186, y + 46, 0.8, "w")
    g.line(x + 186, y + 28, x + 186, y + 32, INK, 1)
    hand(g, x + 110, y + 26, 0.8, x + 120, y + 0)
    g.line(x + 172, y + 98, x + 182, y + 54, COL["red"], 1.8, None, True)
    g.text(x + 54, y + 118, "매달려 들려 오른다", 10, COL["red"], True)


def s_pump2(g, x, y):
    box(g, x, y, 245, 135, "손잡이 끝에 두세 명")
    g.line(x + 20, y + 60, x + 200, y + 40, INK, 3)
    pawn(g, x + 150, y + 64, 0.8, "w")
    pawn(g, x + 172, y + 61, 0.8, "b")
    pawn(g, x + 196, y + 58, 0.8, "w")
    g.line(x + 176, y + 66, x + 192, y + 70, COL["red"], 1.8, None, True)
    pawn(g, x + 204, y + 118, 0.9, "w", fallen=True)
    star(g, x + 214, y + 100)
    g.line(x + 0 + 8, y + 121, x + 237, y + 121, INK, 1.4)
    g.text(x + 12, y + 92, "떨어뜨리면 다음 펌프질까지", 10, COL["red"], True)
    g.text(x + 12, y + 106, "약 3초 — 관을 타고 올라도 된다", 9, COL["note"])


def knife(g, x, y, s=1.0, raised=0.0, dash=None):
    # a big kitchen knife whose edge is at height y (minus raised), seen from the side, handle to the right
    yy = y - raised
    pts = [(x - 26 * s, yy), (x + 20 * s, yy), (x + 20 * s, yy - 22 * s), (x - 14 * s, yy - 22 * s)]
    if dash:
        g.add('<polygon points="%s" fill="none" stroke="%s" stroke-width="1" stroke-dasharray="%s"/>'
              % (" ".join("%.1f,%.1f" % p for p in pts), COL["note"], dash))
        return
    g.poly(pts, COL["steel"], INK, 1)
    g.rect(x + 20 * s, yy - 20 * s, 30 * s, 9 * s, "#6b4a2a", INK, 0.9, 3)


def s_chop1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 본 도마 — 통통통 · 멈춤")
    g.rect(x + 8, y + 108, 229, 13, COL["cream"], INK)
    for i in range(7):
        g.ellipse(x + 20 + i * 9, y + 103, 3.5, 5, COL["leek"], INK, 0.7)
    g.rect(x + 84, y + 98, 150, 10, COL["leek"], INK, 0.8, 4)
    g.rect(x + 84, y + 98, 40, 10, "#f2f2e0", INK, 0.8, 4)
    for dx in (0, 12, 24):
        knife(g, x + 70 + dx, y + 98, 1.0, 0, "3 2")
    knife(g, x + 108, y + 98, 1.0, 34)
    hand(g, x + 172, y + 54, 0.8, x + 245, y + 40)
    g.text(x + 150, y + 30, "칼잡이", 9, COL["note"])
    pawn(g, x + 104, y + 98, 0.8, "w", fallen=True)
    g.line(x + 120, y + 88, x + 140, y + 88, COL["red"], 1.6, None, True)
    g.text(x + 12, y + 26, "칼이 멈춘 사이", 10, COL["red"], True)
    g.text(x + 12, y + 38, "들린 칼 밑으로 다이빙", 10, COL["red"], True)


def s_chop2(g, x, y):
    box(g, x, y, 245, 135, "늦으면")
    g.rect(x + 8, y + 108, 229, 13, COL["cream"], INK)
    g.rect(x + 84, y + 98, 150, 10, COL["leek"], INK, 0.8, 4)
    knife(g, x + 110, y + 98, 1.0, 0)
    pawn(g, x + 150, y + 108, 0.9, "b", fallen=True)
    star(g, x + 136, y + 86)
    g.line(x + 128, y + 92, x + 146, y + 98, COL["red"], 1.6, None, True)
    g.text(x + 12, y + 32, "칼 옆면에 튕겨 넘어진다 — 1.2초", 10, COL["red"], True)
    g.text(x + 12, y + 48, "다음 '통통통'이 오기 전에 일어나야 한다", 9, COL["note"])


def s_board1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 — 작업대에서 화구로")
    g.rect(x + 8, y + 92, 70, 29, COL["cream"], INK)
    g.text(x + 12, y + 112, "작업대", 9, INK)
    g.rect(x + 170, y + 70, 67, 51, COL["iron"], INK)
    pot_body(g, x + 192, y + 70, 40, 34)
    g.add('<g transform="rotate(-10 %.1f %.1f)">' % (x + 120, y + 60))
    g.rect(x + 80, y + 58, 80, 9, COL["cream"], INK)
    for i in range(5):
        g.ellipse(x + 90 + i * 12, y + 55, 4, 3, COL["leek"], INK, 0.6)
    pawn(g, x + 104, y + 58, 0.8, "w")
    pawn(g, x + 130, y + 58, 0.8, "b")
    g.add('</g>')
    hand(g, x + 160, y + 52, 0.8, x + 200, y + 10)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 50, y + 88, x + 90, y + 30, x + 170, y + 50), "none", COL["red"], 1.6, "4 3", True)
    g.text(x + 12, y + 30, "도마에 올라타 실려 간다", 10, COL["red"], True)


def s_board2(g, x, y):
    box(g, x, y, 245, 135, "쏟기 전에 뛰어내린다")
    g.rect(x + 8, y + 84, 229, 37, COL["iron"], INK)
    pot_body(g, x + 150, y + 84, 60, 40)
    g.add('<g transform="rotate(32 %.1f %.1f)">' % (x + 150, y + 30))
    g.rect(x + 100, y + 26, 80, 9, COL["cream"], INK)
    g.add('</g>')
    for i in range(3):
        g.ellipse(x + 168 + i * 9, y + 52 + i * 4, 4, 3, COL["leek"], INK, 0.6)
    pawn(g, x + 70, y + 84, 0.9, "w")
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 112, y + 40, x + 90, y + 40, x + 74, y + 66), "none", INK, 1.4, "3 2", True)
    pawn(g, x + 186, y + 50, 0.8, "b", fallen=True)
    g.text(x + 12, y + 102, "늦으면 대파와 같이 솥으로", 10, "#ffffff", True)
    g.text(x + 12, y + 116, "→ 작업대 끝에서 다시 (약 7초)", 9, "#ffffff")


def pan(g, x, y, w=60, tilt=0.0):
    # a wide pan standing on (x, y), its handle to the right
    if tilt:
        g.add('<g transform="rotate(%.1f %.1f %.1f)">' % (tilt, x + w, y))
    g.path("M%.1f,%.1f L%.1f,%.1f Q%.1f,%.1f %.1f,%.1f L%.1f,%.1f" % (x, y - 12, x + 4, y - 2, x + w / 2, y + 2, x + w - 4, y - 2, x + w, y - 12),
           "#555555", INK, 1.2)
    g.line(x + w, y - 10, x + w + 30, y - 16, "#3a3a3a", 4)
    if tilt:
        g.add('</g>')


def s_pan1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 본 화구 — 팬 셋")
    g.rect(x + 8, y + 104, 229, 17, COL["iron"], INK)
    pan(g, x + 12, y + 104, 52)
    pan(g, x + 92, y + 100, 52, -14)
    pan(g, x + 172, y + 104, 52)
    hand(g, x + 160, y + 80, 0.8, x + 200, y + 40)
    for i, (dx, dy) in enumerate(((112, 74), (124, 64), (136, 76))):
        g.ellipse(x + dx, y + dy, 4, 3, "#d9a441", INK, 0.6)
    pawn(g, x + 120, y + 60, 0.7, "b", fallen=True)
    pawn(g, x + 38, y + 100, 0.8, "w")
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 42, y + 84, x + 120, y + 20, x + 196, y + 96), "none", INK, 1.2, "3 2", True)
    g.text(x + 12, y + 26, "가운데 팬이 뒤집힐 때", 10, INK, True)
    g.text(x + 12, y + 38, "테를 밟고 건너뛴다", 10, INK, True)


def s_pan2(g, x, y):
    box(g, x, y, 245, 135, "뒤집힐 때 안에 있으면")
    g.rect(x + 8, y + 104, 229, 17, COL["iron"], INK)
    pan(g, x + 70, y + 100, 60, -14)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 100, y + 92, x + 110, y + 20, x + 96, y + 90), "none", COL["red"], 1.6, "4 3", True)
    pawn(g, x + 112, y + 40, 0.8, "w", fallen=True)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 124, y + 40, x + 210, y + 20, x + 226, y + 100), "none", COL["note"], 1.2, "2 3", True)
    g.text(x + 12, y + 30, "3 ~ 4 m 떠올라 팬에 도로 — 약 3초", 9, COL["red"], True)
    g.text(x + 150, y + 62, "밖으로 튀면", 9, COL["note"])
    g.text(x + 150, y + 74, "화구 아래 바닥", 9, COL["note"])
    g.text(x + 150, y + 86, "(체크포인트)", 9, COL["note"])


def s_boil1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 본 화구 위 큰 솥")
    g.rect(x + 8, y + 104, 229, 17, COL["iron"], INK)
    pot_body(g, x + 140, y + 104, 70, 70)
    g.path("M%d,%d Q%d,%d %d,%d Q%d,%d %d,%d L%d,%d L%d,%d Z" % (x + 140, y + 36, x + 120, y + 60, x + 130, y + 80, x + 110, y + 100,
                                                                 x + 60, y + 102, x + 60, y + 104, x + 140, y + 104), COL["foam"], INK, 0.8)
    g.rect(x + 34, y + 88, 22, 6, "#3a3a3a", INK, 0.8)
    g.line(x + 38, y + 94, x + 36, y + 104, INK, 1.4)
    g.line(x + 52, y + 94, x + 54, y + 104, INK, 1.4)
    pawn(g, x + 45, y + 88, 0.8, "w")
    g.line(x + 104, y + 98, x + 72, y + 98, COL["red"], 1.6, None, True)
    g.text(x + 12, y + 30, "넘칠 때 삼발이 위로 뛰어 버틴다", 10, INK, True)
    hand(g, x + 200, y + 28, 0.8, x + 245, y + 10)
    g.text(x + 12, y + 44, "뚜껑을 드는 소스 담당", 9, COL["note"])


def s_boil2(g, x, y):
    box(g, x, y, 245, 135, "휩쓸리면")
    g.rect(x + 8, y + 70, 150, 51, COL["iron"], INK)
    g.path("M%d,%d Q%d,%d %d,%d L%d,%d L%d,%d Z" % (x + 8, y + 64, x + 80, y + 56, x + 158, y + 66, x + 158, y + 70, x + 8, y + 70),
           COL["foam"], INK, 0.8)
    pawn(g, x + 184, y + 110, 0.9, "b", fallen=True)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 150, y + 60, x + 180, y + 60, x + 184, y + 96), "none", COL["red"], 1.6, None, True)
    g.line(x + 158, y + 121, x + 237, y + 121, INK, 1.4)
    g.text(x + 12, y + 30, "화구 밖 바닥으로 밀려 떨어진다", 10, COL["red"], True)
    g.text(x + 12, y + 44, "(요리사들의 바닥 → 체크포인트)", 9, COL["note"])


def s_hot1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 본 화구 — 쇠판 다섯")
    for i in range(5):
        hot = i in (1, 3)
        g.rect(x + 12 + i * 45, y + 60, 41, 10, "#e2572b" if hot else "#4a4642", INK, 1)
        if hot:
            for k in range(3):
                g.path("M%d,%d q3,-6 0,-12" % (x + 22 + i * 45 + k * 10, y + 56), "none", COL["fire"], 1.2)
    g.rect(x + 8, y + 70, 229, 51, COL["iron"], INK)
    for i in (1, 3):
        g.rect(x + 22 + i * 45, y + 92, 22, 18, "#2a2624", INK, 0.8)
        flame(g, x + 33 + i * 45, y + 108, 0.6)
    cook(g, x + 210, y + 121, 0.9)
    pawn(g, x + 32, y + 60, 0.8, "w")
    g.text(x + 12, y + 30, "식은 판만 골라 박자 맞춰 달린다", 10, INK, True)
    g.text(x + 14, y + 86, "장작을 넣은 칸이 달아오른다", 8, "#ffffff")


def s_hot2(g, x, y):
    box(g, x, y, 245, 135, "달군 판을 밟으면")
    g.rect(x + 60, y + 96, 80, 10, "#e2572b", INK, 1)
    g.rect(x + 8, y + 106, 229, 15, COL["iron"], INK)
    pawn(g, x + 100, y + 70, 0.9, "b")
    for k in range(3):
        g.path("M%d,%d q4,-8 0,-14" % (x + 92 + k * 8, y + 80), "none", COL["note"], 1.2)
    g.line(x + 100, y + 92, x + 100, y + 78, COL["red"], 1.6, None, True)
    g.text(x + 12, y + 30, "튀어 올라 1.5초 — 엉덩이에 연기", 10, COL["red"], True)


def s_turn1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 본 맨틀의 끊긴 칸")
    g.rect(x + 8, y + 50, 40, 16, COL["stone"], INK)
    g.rect(x + 197, y + 50, 40, 16, COL["stone"], INK)
    roast(g, x + 122, y + 58, 56, 13)
    g.path("M%d,%d A18,18 0 1 1 %d,%d" % (x + 104, y + 82, x + 140, y + 82), "none", COL["red"], 1.6, None, True)
    pawn(g, x + 152, y + 44, 0.8, "w")
    g.line(x + 140, y + 36, x + 120, y + 36, INK, 1.4, None, True)
    fire_bed(g, x + 8, y + 121, 229)
    g.text(x + 12, y + 26, "도는 쪽 반대로 걸어야 선다", 10, INK, True)
    g.text(x + 12, y + 40, "화덕지기가 돌린다", 9, COL["note"])


def s_turn2(g, x, y):
    box(g, x, y, 245, 135, "미끄러지면")
    g.rect(x + 8, y + 50, 40, 16, COL["stone"], INK)
    g.rect(x + 197, y + 50, 40, 16, COL["stone"], INK)
    roast(g, x + 122, y + 58, 56, 13)
    pawn(g, x + 150, y + 104, 0.8, "b", fallen=True)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 150, y + 46, x + 170, y + 60, x + 152, y + 92), "none", COL["red"], 1.6, None, True)
    fire_bed(g, x + 8, y + 121, 229)
    g.text(x + 12, y + 30, "잿불로 — 맨틀 토막에서 다시", 10, COL["red"], True)


IDEAS = [
    {"code": "가", "name": "접시 꽂이", "beat": "① 접시 선반", "line": "선반 세 단의 가장자리가 접시 꽂이다. 설거지 담당이 마른 접시를 한 움큼씩 빼 가고 젖은 접시를 꽂는다. 접시가 빠진 틈으로만 아랫단에 내려선다.",
     "who": "설거지 담당 — 세척장에 서서 손을 뻗는다", "act": "틈을 노려 내려뛰기 · 꽂히는 접시 피하기", "scenes": (s_rack1, s_rack2),
     "risk": "위에서 내려다보는 카메라에 틈이 잘 보여야 한다(빠진 자리를 밝게). 출발 직후 열두 명이 한 사람 폭의 틈으로 몰린다 — 앞쪽 부딪치는 자리."},
    {"code": "나", "name": "접시 이어 던지기", "beat": "① 접시 선반", "line": "시종들이 회랑 난간에서 세척장의 설거지 담당에게 다 쓴 접시를 줄지어 던져 내려보낸다. 날아가는 접시가 선반 앞을 지난다.",
     "who": "시종(던짐) · 설거지 담당(받음)", "act": "다이빙으로 숙이기 · 접시 줄 사이로 내려가기", "scenes": (s_throw1, s_throw2),
     "risk": "'움직이는 것이 길을 가로지른다'의 갈래라 대표 장치로는 약하다. 접시 나르는 시종은 대연회장의 웨이터 행렬과 소재가 가깝다."},
    {"code": "다", "name": "눕힌 솥 굴", "beat": "② 세척장", "line": "설거지 담당이 다 쓴 큰 솥들을 옆으로 눕혀 천천히 굴리며 속을 긴 솔로 문지른다. 솥 서넛이 이어져 굴이 되고, 길이 그 속을 지난다.",
     "who": "설거지 담당 — 한 손으로 솥을 돌리고 한 손으로 솔질", "act": "도는 솥 속에서 바닥에 붙어 달리기(균형) · 솔 머리 넘기", "scenes": (s_drum1, s_drum2),
     "risk": "도는 굽은 바닥 위의 폰은 지금 없는 움직임일 수 있다 — 회색 상자에서 먼저 볼 것. 세척장 40 m 평지를 채우는 권하는 안."},
    {"code": "라", "name": "펌프 손잡이", "beat": "②→③ 펌프", "line": "설거지 담당이 물을 길으려 펌프 손잡이를 위아래로 젓는다. 손잡이 끝에 매달리면 작업대 높이(4.4 m)까지 들려 오른다. 관을 타고 올라도 된다.",
     "who": "설거지 담당 — 손잡이 가운데를 누른다", "act": "매달려 들려 오르기 · 또는 관 오르기", "scenes": (s_pump1, s_pump2),
     "risk": "짧은 탈것이다 — 대연회장(타기)과 겹치지 않게 2초 남짓. 손잡이 끝에 두세 명이 매달려 서로 떨어뜨린다(가운데 부딪치는 자리)."},
    {"code": "마", "name": "송송 써는 칼", "beat": "③ 작업대", "line": "칼잡이가 긴 도마 위의 대파를 끝에서부터 송송 썬다 — '통통통통' 썰고 멈춰 모으고 다시. 길이 도마 위 대파 곁을 지난다.",
     "who": "칼잡이", "act": "칼이 멈춘 사이 달려 지나기 · 들린 칼 밑으로 다이빙", "scenes": (s_chop1, s_chop2),
     "risk": "'내리찍는 것'(마차뜰의 궤짝 · 서재의 도장)의 갈래다 — 써는 자리가 한 칸씩 다가오는 것과 '통통통 · 멈춤' 박자로 다르게. 작업대의 얼굴."},
    {"code": "바", "name": "도마째 솥으로", "beat": "③→④ 작업대 끝", "line": "칼잡이가 썬 대파가 담긴 도마를 통째로 들어 화구의 솥까지 가져가 칼로 쓸어 넣는다. 도마에 올라타 화구 높이까지 실려 가고, 쏟기 전에 뛰어내린다.",
     "who": "칼잡이 — 마의 다음 일", "act": "올라타기 · 제때 뛰어내리기", "scenes": (s_board1, s_board2),
     "risk": "타기는 대연회장의 주된 동작 — 한 번, 짧게. 도마 위 서너 명이 서로 밀어 솥에 빠뜨린다(가운데 부딪치는 자리). 솥에 빠지면 작업대 끝부터."},
    {"code": "사", "name": "팬 뒤집기", "beat": "④ 화구", "line": "소스 담당이 화구 위 넓은 팬 셋을 번갈아 흔들어 볶는다. 길이 팬 속을 지나고, 뒤집힐 때 안에 있던 것은 다 튀어 오른다.",
     "who": "소스 담당 — 두 손으로 팬 손잡이", "act": "뒤집지 않는 팬을 골라 건너뛰기(박자 · 점프)", "scenes": (s_pan1, s_pan2),
     "risk": "튀어 오르는 것은 대연회장의 팀파니와 닮았다 — 여기는 돕는 것이 아니라 잃는 것이다. 팬 하나에 두세 명이 들어가 밀치면 같이 튄다."},
    {"code": "아", "name": "끓어 넘치는 솥", "beat": "④ 화구", "line": "큰 솥 둘이 번갈아 끓어 넘쳐 걸쭉한 수프가 화구 윗면을 쓸고 흘러내린다. 소스 담당이 서둘러 뚜껑을 든다.",
     "who": "소스 담당 · 솥", "act": "넘칠 때 삼발이 위로 점프해 버티기", "scenes": (s_boil1, s_boil2),
     "risk": "흐르는 것은 수로 정원(물) · 왕궁 세탁장 미니게임(거품)과 같은 판에 나올 수 있고, 걸쭉한 것은 대연회장의 초콜릿 분수와 닮았다."},
    {"code": "자", "name": "뜨거운 화구", "beat": "④ 화구", "line": "화덕지기가 화구 밑 아궁이에 차례로 장작을 넣는다. 넣은 칸의 쇠판이 벌겋게 달아올랐다 식는다.",
     "who": "화덕지기 — 아궁이 문 앞, 위에서도 보인다", "act": "식은 판을 골라 박자 맞춰 달리기", "scenes": (s_hot1, s_hot2),
     "risk": "나이트 마구간의 '대장간 굴뚝 불티'(풀무 박자로 솟는 불)와 같은 판에 나올 수 있고 꼴이 닮았다. 불과 달군 빛은 코드로."},
    {"code": "차", "name": "도는 통구이", "beat": "⑤ 맨틀", "line": "맨틀의 끊긴 칸마다 통구이 꼬치가 걸쳐 있고 화덕지기가 천천히 돌린다. 도는 고기 위를 반대로 걸어 건넌다.",
     "who": "화덕지기 — 꼬치 돌리개 바퀴", "act": "도는 통 위 균형 · 맨틀 토막으로 점프", "scenes": (s_turn1, s_turn2),
     "risk": "따라붙는 구간 A와 같은 자리 · 같은 물건이다 — A를 고르시면 고기는 돌지 않고 감춰진 정답이 된다. B를 고르실 때 ⑤의 장치로."},
]
RECOMMENDED = ("가", "다", "라", "마", "바", "사")

CLASH = [
    ("앞 · ① 접시 꽂이의 틈", "출발 직후 열두 명이 한 사람 폭의 틈으로 몰린다",
     "틈에 선 사람을 밀어내면 다음 틈까지 기다린다 — 꽂히는 접시에 맞으면 더", "미는 사람도 틈 앞, 접시가 꽂히는 자리에 서 있다", "약 3초"),
    ("가운데 · ②→③ 펌프 손잡이 끝", "두세 명이 매달려 들려 오를 때를 기다린다",
     "매달린 사람을 떨어뜨리면 다음 펌프질까지 기다린다", "미는 사람도 매달린 채 같이 흔들린다", "약 3초"),
    ("가운데 · ③→④ 도마 위", "칼잡이가 드는 도마에 서너 명이 대파와 같이 실린다",
     "도마가 기울 때 버티는 사람을 밀면 대파와 같이 솥에 빠진다", "미는 사람도 기우는 도마 위에 있다", "약 7초(작업대 끝부터)"),
    ("뒤 · ⑤ 맨틀 토막(고르는 자리)", "칸마다 누가 먼저 통구이에 오를지 버틴다",
     "안 가 본 고기로 밀어 넣는다 — 틀리면 그 사람만 잿불로", "토막이 좁아 미는 사람도 밀려 고기에 오른다", "약 7초"),
]


# ---------------------------------------------------------------- sheet 1: ideas
FILL = {"cream": COL["cream"], "dark": COL["dark"], "wood": COL["wood"], "stone": COL["stone"], "water": COL["water"],
        "copper": COL["copper"], "iron": COL["iron"], "brick": COL["brick"], "white": "#ffffff", "tan": COL["tan"]}


def plan_map(g, x0, y0, scale=2.0):
    d = json.load(open(OPTIONS, encoding="utf-8"))
    opt = [o for o in d["options"] if o.get("recommended")][0]
    X = lambda px: x0 + (px + 42) * scale
    Z = lambda pz: y0 + (104 - pz) * scale
    g.rect(X(-42), Z(104), 84 * scale, 104 * scale, COL["slate"], "#6b4a2a", 1.5)
    for t in opt["things"]:
        if "ceiling" in t:
            continue
        fill = FILL.get(t.get("fill"), COL["cream"])
        if "rect" in t:
            a, b, c, e = t["rect"]
            g.rect(X(a), Z(e), (b - a) * scale, (e - c) * scale, fill, "#4a3a2a", 0.7)
        elif "circle" in t:
            cx, cz, r = t["circle"]
            g.circle(X(cx), Z(cz), r * scale, fill, "#4a3a2a", 0.7)
    pts = opt["way"]
    g.path("M" + " L".join("%.1f,%.1f" % (X(p[0]), Z(p[2])) for p in pts), "none", COL["red"], 2.4)
    for n, (i, _name) in enumerate(opt["beats"]):
        p = pts[i]
        g.circle(X(p[0]), Z(p[2]), 8, "#ffffff", COL["red"], 1.6)
        g.text(X(p[0]), Z(p[2]) + 4, "①②③④⑤⑥"[n], 10, COL["red"], True, "middle")
    g.text(X(0), Z(0) + 16, "입구", 10, INK, False, "middle")
    g.text(X(-28), Z(104) - 6, "출구", 10, INK, False, "middle")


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
    g.lines(x + 14, yy + 4, "앞 · 가운데 · 뒤에 고루 넷. 미는 사람도 같은 위험한 자리에 서고, 밀려나도 3 ~ 7초 안쪽이다. "
            "테스트 지표: 6 대 6에서 맨틀 토막의 밀어 넣기와 도마 위 밀치기가 판마다 한 번 넘게 일어나는가.", 90, 11, COL["note"])


def time_strip(g, x, y, w):
    g.text(x, y, "권하는 짝으로 달려 보면 (손계산 · 장치 몫은 짐작)", 17, INK, True)
    px = (w - 40) / 200.0
    bx, by, bh = x, y + 40, 34
    g.rect(bx + 150 * px, by - 14, 30 * px, bh + 28, "#e6f1df", "none", 0)
    g.text(bx + 165 * px, by - 18, "목표 150 ~ 180초", 10, COL["keep"], True, "middle")
    cur = bx
    for i, (label, dist, run, device, extra, add) in enumerate(TIMES):
        g.rect(cur, by, run * px, bh, "#f4ecd8" if i % 2 == 0 else "#ebe0c6", INK, 0.8)
        if add:
            g.rect(cur + (run - add / RUN) * px, by, add / RUN * px, bh, "#d9e6f2", INK, 0.6, 0, 0.9)
        if extra:
            g.rect(cur + run * px, by, extra * px, bh, COL["orange"], INK, 0.8, 0, 0.75)
        seg = (run + extra) * px
        g.text(cur + seg / 2, by + 21, label, 10, INK, True, "middle")
        g.text(cur + seg / 2, by + bh + 16, "%d m · %d초" % (round(dist), round(run + extra)), 9, COL["note"], False, "middle")
        if device:
            g.text(cur + seg / 2, by + bh + 30 + (12 if i % 2 else 0), device, 9, "#8a3a12", False, "middle")
        cur += seg
    g.rect(cur, by, ROAST_ALONE * px, bh, "none", COL["red"], 1.4, 0, 1, "4 3")
    g.text(cur + ROAST_ALONE * px / 2, by + 21, "+%.1f" % ROAST_ALONE, 10, COL["red"], True, "middle")
    for t, lab, col in ((SOLO, "보통 한 명 %d초" % round(SOLO), INK), (SOLO * CROWD, "열두 명 ×1.12 → %d초" % round(SOLO * CROWD), "#2f6f4e")):
        g.line(bx + t * px, by - 8, bx + t * px, by + bh + 50, col, 1.6, "2 2")
        g.text(bx + t * px + 4, by + bh + 64, lab, 11, col, True, "start" if t > SOLO else "end")
    g.text(x, by + bh + 88, "길 %d m(구조 A의 약 %d m + 세척장 · 작업대를 늘린 %d m, 파란 칸)를 초당 %.1f m로 %d초 + 장치 몫(주황) %d초. "
           "빨간 점선은 선두 혼자 맨틀에서 평균 잃는 %.1f초(구간의 %d %%)로, 보통 한 명의 합에는 넣지 않는다."
           % (round(DIST), round(DIST - ADDED), ADDED, RUN, round(DIST / RUN), round(SOLO - DIST / RUN), ROAST_ALONE,
              round(100 * ROAST_ALONE / SECTION)), 11, COL["note"])


def sheet_ideas(path):
    W, cw, ch, gap = 1600, 505, 352, 12
    rows = (len(IDEAS) + 2) // 3
    top = 410
    H = top + rows * (ch + 14) + 225
    g = Svg(W, H)
    g.text(30, 40, "2-5 왕궁 주방 (구조 A 반지하 주방) — 장치 아이디어 열 가지", 24, INK, True)
    g.text(30, 64, "제안 스케치 · 설계를 그린 것이지 게임 화면이 아니다 · 숫자는 손계산 · 사람이 달려 본 적 없음 · 흰 폰 = 백 팀, 검은 폰 = 흑 팀, "
                   "모자 쓴 폰 = 시종, 큰 손 · 흰 모자 = 요리사 기물(키 약 9 m)", 12, COL["note"])
    plan_map(g, 30, 90, 2.1)
    tx = 270
    g.text(tx, 104, "비트 자리마다 들어갈 수 있는 아이디어 — 폰이 요리감처럼 다뤄진다: 꽂히고 · 닦이고 · 썰리고 · 담기고 · 볶이고 · 구워진다", 15, INK, True)
    rows_t = [("① 접시 선반 (10 → 0 m, 세 단 내려가기)", "가 접시 꽂이 · 나 접시 이어 던지기"),
              ("② 세척장 (바닥 0 m, 개수대 곁)", "다 눕힌 솥 굴"),
              ("②→③ 펌프 (0 → 4.4 m)", "라 펌프 손잡이"),
              ("③ 작업대 · 도마 (4.4 m)", "마 송송 써는 칼 · 그 끝에서 바 도마째 솥으로 (③→④, 4.4 → 7.4 m)"),
              ("④ 화구 · 솥 (7.4 m)", "사 팬 뒤집기 · 아 끓어 넘치는 솥 · 자 뜨거운 화구"),
              ("⑤ 큰 화덕의 맨틀 (10.4 → 11.8 m)", "따라붙는 구간 후보 A (다음 그림) · 또는 차 도는 통구이"),
              ("⑥ 배식대로 (11.8 → 16.2 m)", "냄비 계단으로 오르기 · 또는 따라붙는 구간 후보 B")]
    for i, (a, b) in enumerate(rows_t):
        yy = 132 + i * 26
        g.rect(tx, yy - 17, 1300, 24, "#f3ecdc" if i % 2 == 0 else PAPER, "none", 0)
        g.text(tx + 8, yy, a, 13, INK, True)
        g.text(tx + 330, yy, b, 13)
    g.text(tx, 330, "권하는 짝: ① 가 · ② 다 · ②→③ 라 · ③ 마 + 바 · ④ 사 · ⑤ 따라붙는 구간 A · ⑥ 냄비 계단 — 내려뛰기 → 도는 솥 속 균형 → 매달려 들리기 → "
                    "칼 사이 박자 · 다이빙 → 도마 타기 → 팬 건너뛰기 → 고르기 → 오르기.", 13, "#8a3a12", True)
    g.text(tx, 350, "주된 동작은 '틈 노리기(내려뛰기 · 다이빙) · 균형' — 같은 중반 칸의 대계단(피하기 · 점프) · 시계탑(벽타기) · 대연회장(타기 · 줄)과 갈린다. "
                    "장치는 모두 요리사가 요리하느라 하는 일이다.", 12, INK)
    g.text(tx, 372, "생각했다가 뺀 것: 굴러오는 밀대(대계단의 굴러오는 석상) · 반죽 접기(서재의 덮이는 책) · 저울(금고실의 저울판) · 은 뚜껑과 배식 승강기 타기(대연회장의 은 뚜껑 승강기)", 11, COL["note"])
    g.text(tx, 390, "· 매달린 냄비 진자(대계단의 진자 · 대연회장의 샹들리에) · 솥뚜껑 김에 튕기기(대계단 점프대 · 대연회장 팀파니) · 설거지 물과 거품(수로 정원 · 왕궁 세탁장) "
                    "· 주방장의 종에 뛰는 시종(웨이터 행렬)", 11, COL["note"])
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


# ---------------------------------------------------------------- sheet 2: catch-up candidates (each scene in 330 x 210)
def mantle_top(g, x, y, picks=None, flipped=()):
    # the mantle seen from above: stone pieces and five gaps, two roasts across each gap (front and back)
    g.rect(x + 8, y + 30, 314, 150, "#5a4030", "none", 0)
    for k in range(6):
        g.rect(x + 8 + k * 61, y + 60, 14, 96, COL["stone"], INK, 1)
    for k in range(5):
        gx = x + 22 + k * 61
        for j, gy in enumerate((y + 84, y + 130)):
            g.line(gx - 4, gy, gx + 51, gy, "#555555", 2)
            if (k, j) in flipped:
                g.rect(gx + 4, gy - 9, 39, 18, COL["pale"], INK, 0.9, 8)
            else:
                g.rect(gx + 4, gy - 11, 39, 22, COL["meat"], INK, 0.9, 9)
                for dx in (12, 23, 34):
                    g.line(gx + dx, gy - 11, gx + dx, gy + 11, "#efe0b8", 1)
        if picks and k in picks:
            g.text(gx + 24, y + 112, "?", 15, COL["red"], True, "middle")


def s_roast1(g, x, y):
    box(g, x, y, 330, 210, "위에서 본 맨틀 — 끊긴 칸 다섯, 칸마다 통구이 둘")
    mantle_top(g, x, y, picks=(0, 1, 2, 3, 4))
    pawn(g, x + 15, y + 100, 0.7, "w")
    pawn(g, x + 15, y + 128, 0.7, "b")
    g.text(x + 14, y + 196, "앞뒤 똑같은 통구이 — 하나는 묶은 끈이 가운데서 타 버렸다", 10, COL["red"], True)


def s_roast2(g, x, y):
    box(g, x, y, 330, 210, "옆에서 — 한가운데까지 오면")
    g.rect(x + 10, y + 96, 50, 18, COL["stone"], INK)
    g.rect(x + 270, y + 96, 50, 18, COL["stone"], INK)
    roast(g, x + 165, y + 104, 90, 16, flipped=True)
    g.path("M%d,%d A22,22 0 1 1 %d,%d" % (x + 144, y + 88, x + 186, y + 88), "none", COL["red"], 2, None, True)
    pawn(g, x + 214, y + 170, 0.9, "w", fallen=True)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 190, y + 86, x + 230, y + 100, x + 218, y + 156), "none", COL["red"], 1.8, "4 3", True)
    for k in range(3):
        g.path("M%d,%d q4,-8 0,-14" % (x + 226 + k * 8, y + 160), "none", COL["note"], 1.2)
    fire_bed(g, x + 10, y + 196, 310)
    g.text(x + 14, y + 36, "고기가 꼬치를 축으로 휙 돈다 → 10 m 아래 잿불로", 11, COL["red"], True)
    g.text(x + 14, y + 52, "엉덩이를 그을린 채 방금 선 맨틀 토막에서 다시 (약 7초)", 10, INK)


def s_roast3(g, x, y):
    box(g, x, y, 330, 210, "남는 것")
    g.rect(x + 10, y + 96, 36, 16, COL["stone"], INK)
    g.rect(x + 284, y + 96, 36, 16, COL["stone"], INK)
    roast(g, x + 165, y + 86, 92, 15, glossy=True)
    roast(g, x + 165, y + 150, 92, 13, flipped=True)
    cook(g, x + 300, y + 200, 1.0)
    g.line(x + 280, y + 158, x + 250, y + 96, "#8a6a4a", 2)
    g.text(x + 14, y + 36, "건넌 고기 — 화덕지기가 기름을 끼얹어 윤이 난다", 10, COL["keep"], True)
    g.text(x + 14, y + 52, "돈 고기 — 그 판 내내 허연 밑면을 드러낸 채", 10, COL["red"], True)
    g.text(x + 14, y + 66, "거꾸로 매달려 기름을 떨군다 (화구에서도 보인다)", 10, COL["red"], True)


def s_roast4(g, x, y):
    box(g, x, y, 330, 210, "고르는 자리 — 맨틀 토막")
    g.rect(x + 120, y + 120, 60, 30, COL["stone"], INK)
    roast(g, x + 255, y + 128, 60, 14)
    g.text(x + 255, y + 104, "?", 16, COL["red"], True, "middle")
    roast(g, x + 50, y + 128, 50, 14, glossy=True)
    pawn(g, x + 136, y + 120, 0.9, "w")
    pawn(g, x + 158, y + 120, 0.9, "b")
    pawn(g, x + 176, y + 120, 0.9, "w")
    g.line(x + 166, y + 108, x + 196, y + 104, COL["red"], 2, None, True)
    fire_bed(g, x + 10, y + 196, 310)
    g.text(x + 14, y + 36, "안 가 본 고기로 상대를 밀어 넣는다", 11, COL["red"], True)
    g.text(x + 14, y + 52, "토막이 좁아(두세 명) 미는 사람도 밀려 오른다", 11, INK)


def pot_stack(g, x, y, n, w=26, h=13, tilt=0.0, fill=None):
    # a tower of n pots turned over, standing on (x, y)
    if tilt:
        g.add('<g transform="rotate(%.1f %.1f %.1f)">' % (tilt, x + w / 2, y))
    for i in range(n):
        ww = w - (i % 2) * 4
        pot_body(g, x + (w - ww) / 2, y - i * h, ww, h, fill, upside=True)
    if tilt:
        g.add('</g>')


def pot_stair(g, x, y, rows, gone=(), q=False):
    # side view of the stair of pot towers: six steps, two towers each (the front one drawn lighter)
    g.rect(x + 8, y + 150, 60, 20, COL["stone"], INK)
    g.text(x + 12, y + 186, "맨틀 서쪽 끝 11.8 m", 9, COL["note"])
    g.rect(x + 278, y + 46, 44, 124, COL["cream"], INK)
    g.text(x + 282, y + 40, "배식대 16.2 m", 9, INK, True)
    for k in range(rows):
        bx = x + 76 + k * 33
        n = k + 2
        if (k, 0) not in gone:
            pot_stack(g, bx, y + 170, n, 24, 11, 0, "#d79a6a")
        if (k, 1) not in gone:
            pot_stack(g, bx + 6, y + 170, n, 24, 11, 0, COL["copper"])
        if q:
            g.text(bx + 15, y + 160 - n * 11, "?", 13, COL["red"], True, "middle")


def s_pots1(g, x, y):
    box(g, x, y, 330, 210, "옆에서 본 냄비 계단 — 여섯 단, 단마다 탑 둘")
    pot_stair(g, x, y, POTS_ROWS, q=True)
    pawn(g, x + 30, y + 150, 0.8, "w")
    pawn(g, x + 50, y + 150, 0.8, "b")
    g.text(x + 14, y + 30, "엎어 쌓은 빈 냄비 탑 — 하나는 속 냄비가 비뚜름하다", 10, COL["red"], True)


def s_pots2(g, x, y):
    box(g, x, y, 330, 210, "틀리면")
    pot_stair(g, x, y, 4, gone={(2, 0), (2, 1)})
    pot_stack(g, x + 148, y + 170, 4, 24, 11, 38, COL["copper"])
    for i, (dx, dy) in enumerate(((120, 150), (100, 162), (80, 160))):
        pot_body(g, x + dx, y + dy, 18, 10, COL["copper"], True)
    pawn(g, x + 60, y + 150, 0.8, "w", fallen=True)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 150, y + 110, x + 110, y + 90, x + 70, y + 138), "none", COL["red"], 1.8, "4 3", True)
    g.text(x + 14, y + 30, "와르르 — 계단 아래 맨틀 끝까지 굴러떨어진다", 10, COL["red"], True)
    g.text(x + 14, y + 46, "드러난 단을 다시 올라 약 6초 (아래 단 3초 · 위 단 8초)", 10, INK)


def s_pots3(g, x, y):
    box(g, x, y, 330, 210, "남는 것")
    pot_stair(g, x, y, POTS_ROWS, gone={(0, 1), (1, 0), (2, 1), (3, 1)})
    for i, (dx, dy) in enumerate(((20, 150), (40, 158), (56, 150), (30, 168))):
        pot_body(g, x + dx, y + dy, 16, 9, COL["copper"], True)
    g.text(x + 14, y + 30, "무너진 냄비가 계단 아래에 흩어져 그 판 내내 뒹군다", 10, COL["red"], True)
    g.text(x + 14, y + 46, "서 있는 탑이 곧 정답 — 위 두 단은 아직 모른다", 10, COL["keep"], True)


def s_pots4(g, x, y):
    box(g, x, y, 330, 210, "고르는 자리 — 탑 머리")
    pot_stack(g, x + 120, y + 190, 6, 34, 14, 0, COL["copper"])
    pot_stack(g, x + 190, y + 190, 7, 34, 14, 0, COL["copper"])
    pot_stack(g, x + 232, y + 190, 7, 34, 14, 0, "#d79a6a")
    g.text(x + 207, y + 80, "?", 14, COL["red"], True, "middle")
    g.text(x + 249, y + 80, "?", 14, COL["red"], True, "middle")
    pawn(g, x + 128, y + 106, 0.8, "w")
    pawn(g, x + 146, y + 106, 0.8, "b")
    g.line(x + 150, y + 96, x + 196, y + 88, COL["red"], 2, None, True)
    g.text(x + 14, y + 36, "탑 머리는 한두 명 — 밀어 넣기는 되지만", 11, INK, True)
    g.text(x + 14, y + 52, "무리가 뭉칠 자리는 계단 아래 맨틀 끝뿐이다", 11, INK)


def sheet_catchup(path, numbers_path):
    W = 1600
    BH = 530
    H = 90 + 2 * (BH + 15) + 20
    g = Svg(W, H)
    g.text(30, 40, "2-5 왕궁 주방 — 따라붙는 구간 후보 둘 (감춰진 정답: 먼저 간 사람이 틀려 가며 찾고, 뒷사람은 보고 지나간다)", 22, INK, True)
    g.text(30, 64, "제안 스케치 · 손계산 · 사람이 달려 본 적 없음 · '10초 앞선 선두'는 catch-up.md의 둘만 달리는 모형 · 쉬운 길(구제)은 이번 맵들에서 하지 않는다(사용자 12-09)", 12, COL["note"])
    blocks = [
        ("A 헐거운 통구이 (권함)", "⑤ 큰 화덕의 맨틀 — 출구 앞 약 50 m",
         "맨틀이 다섯 군데 끊겨 있고, 끊긴 칸(약 7 m)마다 화덕지기가 갓 구운 통구이 꼬치 둘을 앞뒤로 걸쳐 두었다(식지 않게 불 위에). 겉모습은 똑같고, "
         "하나는 묶은 끈이 가운데서 타 버려 헐겁다 — 어느 쪽인지는 판마다 씨앗으로 정한다(모든 PC에서 같다).",
         (s_roast1, s_roast2, s_roast3, s_roast4),
         [("틀리면", "헐거운 고기는 한가운데까지 와야 꼬치를 축으로 휙 돈다 — 끝만 밟아 볼 수 없다. 위에 선 사람은 10 m 아래 잿불로 떨어져(8 m 규칙) 방금 선 맨틀 토막에서 다시 — 약 %d초" % ROAST_COST),
          ("남는 것", "돈 고기는 그 판 내내 꼬치 밑에 허연 밑면을 드러내고 거꾸로 매달린다. 건넌 고기는 화덕지기가 기름을 끼얹어 윤이 난다. 큰 화덕은 주방 어디서나 보여 뒤따르는 사람은 화구에서부터 미리 본다"),
          ("서서 고르는 자리", "끊긴 칸 사이의 맨틀 토막(길이 약 2 m) — 두세 명. 들머리(동쪽 끝)는 넓어 무리가 뭉친다. 토막마다 체크포인트"),
          ("선두와 무리", "다섯 칸 × ½ × %d초 = %.1f초(구간 %d초의 %d %%). 10초 앞선 선두는 나갈 때 평균 %.1f초 앞서 있고, %d %%의 판에서 따라잡힌다(통과 기준: 절반 넘게, 2.5초 아래). 한 번도 안 틀릴 확률 %.0f %%"
           % (ROAST_COST, ROAST_ALONE, round(SECTION), round(100 * ROAST_ALONE / SECTION), ROAST_GAP, round(100 * ROAST_CAUGHT), 100 * 0.5 ** ROAST_ROWS)),
          ("다른 구간과", "유리 징검다리(밟자마자 깨져 떨어지고 15초 뒤 다시 붙는다) · 풀린 샹들리에(매달린 것이 내려앉는다)와 달리 '밟고 선 것이 돌아 엎어진다'. 흔적은 거꾸로 매달린 고기, 고르는 자리는 맨틀 토막. 같은 판에 나올 수 있는 나이트 마구간의 날뛰는 나이트(탄 것이 던진다)와도 갈린다"),
          ("걸리는 점", "고기가 왜 한가운데에서 도는지(끈이 가운데만 탔다)가 보여야 한다. 잿불이 아프게 보이지 않게 — 연기 · 그을림으로 우스꽝스럽게, 불은 코드로. 길이 맨틀 위가 아니라 꼬치에 걸친 고기 위라 둥근 고기 위를 걷는 느낌을 회색 상자에서 먼저 볼 것")]),
        ("B 흔들리는 냄비 탑", "⑤ → ⑥ 배식대로 오르는 곳 — 출구 앞 약 25 m",
         "시종들이 연회장에서 내려온 빈 냄비를 엎어 쌓아 배식대까지 계단을 만들어 두었다. 여섯 단(0.73 m씩, 11.8 → 16.2 m), 단마다 탑 둘 — 하나는 속 냄비 하나가 "
         "비뚜름히 얹혀 있어 올라서면 와르르 무너진다.",
         (s_pots1, s_pots2, s_pots3, s_pots4),
         [("틀리면", "탑이 무너지며 냄비가 쏟아지고 위의 사람은 계단 아래 맨틀 끝까지 굴러떨어진다. 드러난 단을 다시 올라 약 %d초 — 아래 단 3초 · 위 단 8초로 고르지 않다" % POTS_COST),
          ("남는 것", "무너진 냄비가 계단 아래에 흩어져 그 판 내내 뒹군다(지나는 발에 차인다). 서 있는 탑이 곧 정답이다"),
          ("서서 고르는 자리", "바로 아래 단의 탑 머리 — 한두 명. 무리는 계단 아래 맨틀 끝에서만 뭉친다"),
          ("선두와 무리", "여섯 단 × ½ × %d초 = %d초(%d %%). 10초 앞선 선두 → 평균 %.1f초, %d %%의 판에서 따라잡힌다. 한 번도 안 틀릴 확률 %.1f %%"
           % (POTS_COST, round(POTS_ALONE), round(100 * POTS_ALONE / SECTION), POTS_GAP, round(100 * POTS_CAUGHT), 100 * 0.5 ** POTS_ROWS)),
          ("다른 구간과", "오르면서 고르는 감춰진 정답은 아직 없다. 같은 날 낸 나이트 마구간의 후보 B(벽의 마구 고리)가 가깝다 — 마구간은 A를 골랐다"),
          ("걸리는 점", "탑 머리가 좁아 밀어 넣기 그림이 덜 나온다. 위 단에서 틀린 선두가 가장 크게 잃는다. 흩어진 냄비가 온라인에서 굴러다니지 않게 떨어진 자리에 멈춰야 한다. 이것을 고르시면 ⑤ 맨틀은 '차 도는 통구이'(균형)로")]),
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
        f.write("2-5 Royal Kitchen device proposal (R1063) - rough numbers, nobody has run it\n")
        f.write("recommended set, stretch by stretch (m incl. added, run s, device s, added m):\n")
        for label, dist, run, device, extra, add in TIMES:
            f.write("  %-10s %6.1f m %5.1f s + %4.1f s  (+%d m)  %s\n" % (label, dist, run, extra, add, device))
        f.write("way %.0f m (structure A %.0f m + %d m added), ordinary runner %.0f s, twelve players %.0f s (x%.2f)\n"
                % (DIST, DIST - ADDED, ADDED, SOLO, SOLO * CROWD, CROWD))
        f.write("lead %.0f s\n" % LEAD)
        f.write("A loose roasts: rows %d, cost %.1f s, alone %.1f s (%.0f %%), clean %.1f %%, gap %.2f s, caught %.0f %%\n"
                % (ROAST_ROWS, ROAST_COST, ROAST_ALONE, 100 * ROAST_ALONE / SECTION, 100 * 0.5 ** ROAST_ROWS, ROAST_GAP, 100 * ROAST_CAUGHT))
        f.write("B wobbly pot towers: rows %d, cost %.1f s, alone %.1f s (%.0f %%), clean %.1f %%, gap %.2f s, caught %.0f %%\n"
                % (POTS_ROWS, POTS_COST, POTS_ALONE, 100 * POTS_ALONE / SECTION, 100 * 0.5 ** POTS_ROWS, POTS_GAP, 100 * POTS_CAUGHT))


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else HERE
    sheet_ideas(os.path.join(out, "R1063_RoyalKitchen_Ideas.svg"))
    sheet_catchup(os.path.join(out, "R1063_RoyalKitchen_CatchUp.svg"), os.path.join(HERE, "royal_kitchen_ideas_numbers.txt"))
    print(open(os.path.join(HERE, "royal_kitchen_ideas_numbers.txt"), encoding="utf-8").read())

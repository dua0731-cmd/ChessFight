# Sketches for the device proposal of the 1-3 Flag Drill Yard (structure C, the mast forest, R1061).
# Ten device ideas for the six beat places, where the two teams clash, a rough time line of the recommended set,
# and two hidden-answer (catch-up) candidates. Sketches only - the plan is flag_drill_yard_options.json (option C);
# the new numbers are rough and live in this one file; nothing here is in the game.
#
#   python flag_drill_yard_ideas.py <out folder>
#
# Writes R1061_FlagDrillYard_Ideas.svg, R1061_FlagDrillYard_CatchUp.svg and flag_drill_yard_ideas_numbers.txt.
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
OPTIONS = os.path.join(HERE, "flag_drill_yard_options.json")

# ---------------------------------------------------------------- the numbers (one place)
RUN = 2.5            # m/s, a pawn's run
CROWD = 1.12         # twelve players (numbers.md)
LEAD = 10.0          # s, the lead followed through
ARCH_ROWS, ARCH_COST = 6, 6.0     # A: rows of sabre arches on the reviewing stand; s lost when held in the wrong arch
ARCH_KNOWN = 1.0                  # s per row to walk through the known arch once everything is shown
CREW_ROWS, CREW_COST = 4, 7.0     # B: masts on the crossbar bridge; s lost when the wrong hoist hand passes you back
COLOUR_EVERY = 8.0                # s between colour parties in the west gallery (idea 사)
COLOUR_PACE = 1.8                 # m/s, the colour party's slow march
GALLERY = 31.0                    # m of the west gallery walked behind a colour
COLOUR_EXTRA = GALLERY / COLOUR_PACE - GALLERY / RUN + COLOUR_EVERY / 2.0

# The recommended set, stretch by stretch: (label, first way point, last way point, device, extra seconds).
# Extra seconds are a guess at what the device adds for an ordinary runner once the catch-up rows are known.
STRETCHES = [
    ("① 연병장", 0, 3, "가 행진하는 대열", 4.0),
    ("② 깃대 숲", 3, 8, "다 게양 줄", 4.0),
    ("③ 그물탑", 8, 13, "마 훈련병 그물", 6.0),
    ("④ 서쪽 회랑", 13, 16, "사 군기 행진", COLOUR_EXTRA),
    ("⑤ 가로대 다리", 16, 19, "자 기우는 가로대", 4.0),
    ("동쪽 회랑", 19, 21, "", 0.0),
    ("⑥ 사열대", 21, 25, "따라붙는 구간 A", ARCH_ROWS * ARCH_KNOWN),
]


def binom(n, k):
    return math.comb(n, k) / 2.0 ** n


def follow(n, c, lead=LEAD):
    # Two runners, the first `lead` seconds ahead; each pick is wrong half the time for whoever is in front and the
    # one behind walks through what is known. Expected gap on leaving, chance of being caught (catch-up.md).
    gap = sum(binom(n, k) * max(0.0, lead - k * c) for k in range(n + 1))
    caught = sum(binom(n, k) for k in range(n + 1) if k * c >= lead)
    return gap, caught


def load_option():
    d = json.load(open(OPTIONS, encoding="utf-8"))
    return [o for o in d["options"] if o.get("recommended")][0]


def stretch_times():
    way = load_option()["way"]
    out = []
    for label, a, b, device, extra in STRETCHES:
        dist = sum(math.dist(way[i], way[i + 1]) for i in range(a, b))
        out.append((label, dist, dist / RUN, device, extra))
    return out


TIMES = stretch_times()
DIST = sum(t[1] for t in TIMES)
SOLO = sum(t[2] + t[4] for t in TIMES)           # an ordinary runner, catch-up rows known
SECTION = SOLO
ARCH_GAP, ARCH_CAUGHT = follow(ARCH_ROWS, ARCH_COST)
CREW_GAP, CREW_CAUGHT = follow(CREW_ROWS, CREW_COST)
ARCH_ALONE = ARCH_ROWS * 0.5 * ARCH_COST
CREW_ALONE = CREW_ROWS * 0.5 * CREW_COST

# ---------------------------------------------------------------- svg helpers
INK = "#3a2a1c"
PAPER = "#faf5ea"
COL = {"orange": "#e07a2e", "red": "#c0392b", "wood": "#b98a5a", "sand": "#efe0b8", "stone": "#d9d2c3",
       "cream": "#f4ecd8", "sky": "#eaf1f5", "white": "#ffffff", "keep": "#2f8a4e", "note": "#6a5f52",
       "coat": "#b8322a", "bear": "#2b2522", "navy": "#34497a", "buff": "#d8c8a8", "skin": "#e9d9bb",
       "flag": "#2f5aa8", "gold": "#d9a520", "net": "#7a6a50", "green": "#8fbf7f", "slate": "#9aa3ab"}
FILLS = {"tan": "#e6d3a8", "wood": "#c9a27a", "slate": "#9aa3ab", "cream": "#f4ecd8", "white": "#ffffff",
         "stone": "#d9d2c3", "gold": "#e0b440"}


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
    # a player: white team or black team
    fill = "#ffffff" if team == "w" else "#262626"
    if fallen:
        g.poly([(x - 9 * s, y), (x + 5 * s, y - 6 * s), (x + 7 * s, y - 1 * s), (x - 7 * s, y + 3 * s)], fill, INK, 1)
        g.circle(x + 10 * s, y - 5 * s, 4.5 * s, fill, INK, 1)
        return
    g.poly([(x - 6 * s, y), (x + 6 * s, y), (x + 3 * s, y - 11 * s), (x - 3 * s, y - 11 * s)], fill, INK, 1)
    g.circle(x, y - 15 * s, 4.8 * s, fill, INK, 1)


def person(g, x, y, s=1.0, body=None, hat="bear"):
    # the people of the palace are pawn-shaped: guard (bearskin), recruit (cap), officer (plumed hat), hoist hand
    body = body or COL["coat"]
    g.poly([(x - 6 * s, y), (x + 6 * s, y), (x + 3 * s, y - 11 * s), (x - 3 * s, y - 11 * s)], body, INK, 1)
    g.circle(x, y - 15 * s, 4.8 * s, COL["skin"], INK, 1)
    if hat == "bear":
        g.rect(x - 5 * s, y - 31 * s, 10 * s, 13 * s, COL["bear"], INK, 0.8, 4 * s)
    elif hat == "cap":
        g.rect(x - 5 * s, y - 21 * s, 10 * s, 3 * s, "#6b4a2a", INK, 0.8)
    elif hat == "plume":
        g.poly([(x - 7 * s, y - 18 * s), (x + 7 * s, y - 18 * s), (x, y - 25 * s)], COL["navy"], INK, 0.8)
        g.line(x, y - 25 * s, x + 3 * s, y - 32 * s, COL["red"], 2.2 * s)
    elif hat == "sailor":
        g.ellipse(x, y - 19.5 * s, 5.5 * s, 2 * s, "#ffffff", INK, 0.8)


def guard_top(g, x, y, r=5.0, fill=None):
    # a guard seen from above: coat ring, bearskin in the middle
    g.circle(x, y, r, fill or COL["coat"], INK, 0.8)
    g.circle(x, y, r * 0.5, COL["bear"], "none", 0)


def flag(g, x, y, w=26, h=16, fill=None, wave=True):
    # a flag flying from a pole at (x, y) = the top of the hoist edge
    fill = fill or COL["flag"]
    if wave:
        g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f L%.1f,%.1f Q%.1f,%.1f %.1f,%.1f Z"
               % (x, y, x + w * 0.5, y - 4, x + w, y + 2, x + w, y + h + 2, x + w * 0.5, y + h - 4, x, y + h), fill, INK, 1)
    else:
        g.rect(x, y, w, h, fill, INK, 1)
    g.line(x + w * 0.2, y + h * 0.5, x + w * 0.8, y + h * 0.5 + 1, COL["gold"], 1.6)


def mast(g, x, y_base, y_top, sw=2.4):
    g.line(x, y_base, x, y_top, "#8a6a4a", sw)
    g.circle(x, y_top - 2, 2.6, COL["gold"], INK, 0.6)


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


def ground(g, x, y, w=245):
    g.line(x + 8, y + 121, x + w - 8, y + 121, INK, 1.4)


# ---------------------------------------------------------------- the ten ideas (each scene draws in a 245 x 135 box)
def drill_block(g, cx, cy, n=3, r=5.0, gap=13):
    for i in range(n):
        for j in range(n):
            guard_top(g, cx + (i - (n - 1) / 2) * gap, cy + (j - (n - 1) / 2) * gap, r, COL["buff"])


def s_march1(g, x, y):
    box(g, x, y, 245, 135, "위에서 본 연병장")
    drill_block(g, x + 55, y + 70)
    drill_block(g, x + 175, y + 70)
    g.line(x + 30, y + 112, x + 75, y + 112, INK, 1.6, None, True)
    g.line(x + 150, y + 112, x + 195, y + 112, INK, 1.6, None, True)
    person(g, x + 120, y + 42, 0.7, COL["navy"], "cap")
    flag(g, x + 125, y + 17, 14, 9, "#ffffff")
    g.line(x + 125, y + 17, x + 125, y + 34, "#8a6a4a", 1.4)
    pawn(g, x + 112, y + 96, 0.8, "w")
    pawn(g, x + 122, y + 78, 0.8, "b")
    g.line(x + 117, y + 128, x + 117, y + 92, COL["keep"], 1.6, "3 2", True)
    g.text(x + 142, y + 46, "흰 깃발 = 앞으로 가", 9, INK, True)
    g.text(x + 8, y + 130, "훈련병 대열 사이 틈으로", 9, COL["keep"], True)


def s_march2(g, x, y):
    box(g, x, y, 245, 135, "붉은 깃발이 먼저 오르면")
    drill_block(g, x + 75, y + 72)
    drill_block(g, x + 155, y + 72)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 50, y + 56, x + 34, y + 72, x + 50, y + 90), "none", COL["red"], 1.8, None, True)
    person(g, x + 210, y + 42, 0.7, COL["navy"], "cap")
    flag(g, x + 215, y + 17, 14, 9, COL["red"])
    g.line(x + 215, y + 17, x + 215, y + 34, "#8a6a4a", 1.4)
    pawn(g, x + 115, y + 82, 0.8, "b", fallen=True)
    star(g, x + 128, y + 64, 5)
    g.text(x + 8, y + 116, "1초 뒤 '뒤로 돌아' — 대열이 돌며 틈이 닫힌다", 9, COL["red"], True)
    g.text(x + 8, y + 130, "부딪치면 넘어짐 1.2초 + 다음 틈 약 2초", 9, INK)


def s_pike1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 본 창 줄 — 겨눠 창")
    for i in range(3):
        px = x + 40 + i * 40
        person(g, px, y + 121, 1.0, COL["coat"], "bear")
        g.line(px + 4, y + 104, px + 36, y + 104, "#8a6a4a", 2.2)
        g.poly([(px + 36, y + 101), (px + 44, y + 104), (px + 36, y + 107)], "#c9ccd1", INK, 0.6)
    pawn(g, x + 195, y + 92, 0.9, "w")
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 225, y + 118, x + 210, y + 70, x + 170, y + 85), "none", COL["keep"], 1.4, "3 2", True)
    g.text(x + 8, y + 30, "창을 무릎 높이로 눕힌다 — 점프로 넘는다", 10, INK, True)
    ground(g, x, y)


def s_pike2(g, x, y):
    box(g, x, y, 245, 135, "받들어 창")
    for i in range(3):
        px = x + 40 + i * 55
        person(g, px, y + 121, 1.0, COL["coat"], "bear")
        g.line(px + 9, y + 121, px + 9, y + 40, "#8a6a4a", 2.2)
        g.poly([(px + 6, y + 40), (px + 9, y + 30), (px + 12, y + 40)], "#c9ccd1", INK, 0.6)
    pawn(g, x + 72, y + 121, 0.9, "b")
    g.text(x + 8, y + 30, "창을 세우면 사람 사이로 달린다", 10, COL["keep"], True)
    ground(g, x, y)


def s_hal1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 본 깃대 밑")
    mast(g, x + 40, y + 121, y + 20)
    flag(g, x + 41, y + 44, 22, 14)
    g.line(x + 30, y + 52, x + 30, y + 30, COL["red"], 1.4, None, True)
    g.circle(x + 40, y + 114, 3, "#ffffff", INK, 0.8)
    g.line(x + 40, y + 114, x + 190, y + 108, "#6b4a2a", 1.6)
    person(g, x + 195, y + 121, 0.9, COL["navy"], "sailor")
    person(g, x + 215, y + 121, 0.9, COL["navy"], "sailor")
    g.line(x + 238, y + 112, x + 228, y + 112, INK, 1.2, None, True)
    pawn(g, x + 110, y + 98, 0.9, "w")
    g.text(x + 112, y + 32, "게양병이 줄을 당기며", 10, INK, True)
    g.text(x + 112, y + 46, "뒷걸음질 — 줄이 통로를", 10, INK, True)
    g.text(x + 112, y + 60, "무릎 높이로 가로지른다", 10, COL["red"], True)
    ground(g, x, y)


def s_hal2(g, x, y):
    box(g, x, y, 245, 135, "위에서 본 통로 셋")
    for i in range(4):
        for j in range(3):
            g.circle(x + 50 + i * 50, y + 30 + j * 38, 4, "#ffffff", INK, 1)
    g.line(x + 50, y + 68, x + 96, y + 68, "#6b4a2a", 1.8)
    g.line(x + 150, y + 30, x + 196, y + 30, "#6b4a2a", 1.8)
    for xx in (x + 75, x + 125, x + 175):
        g.line(xx, y + 128, xx, y + 22, "#c9bfae", 1, "3 3")
    pawn(g, x + 125, y + 118, 0.8, "b")
    g.path("M%d,%d L%d,%d L%d,%d" % (x + 125, y + 100, x + 125, y + 80, x + 125, y + 22), "none", COL["keep"], 1.6, None, True)
    g.text(x + 8, y + 130, "줄이 걸린 통로를 보고 옆 통로로", 9, COL["keep"], True)


def s_bag1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 본 총검술 틀")
    mast(g, x + 70, y + 121, y + 24, 2)
    mast(g, x + 180, y + 121, y + 24, 2)
    g.line(x + 70, y + 30, x + 180, y + 30, "#8a6a4a", 2.4)
    g.line(x + 125, y + 30, x + 150, y + 78, "#6b4a2a", 1.2)
    g.ellipse(x + 152, y + 88, 9, 12, COL["sand"], INK, 1)
    g.path("M%d,%d A50,50 0 0 1 %d,%d" % (x + 100, y + 88, x + 160, y + 88), "none", COL["red"], 1.4, "4 3", True)
    person(g, x + 40, y + 121, 0.9, COL["buff"], "cap")
    g.line(x + 46, y + 106, x + 70, y + 96, "#8a6a4a", 2)
    pawn(g, x + 205, y + 121, 0.9, "w")
    g.text(x + 8, y + 48, "훈련병이 찌르면", 10, INK, True)
    g.text(x + 8, y + 62, "모래주머니가 흔들린다", 10, COL["red"], True)
    ground(g, x, y)


def s_bag2(g, x, y):
    box(g, x, y, 245, 135, "맞으면")
    g.line(x + 60, y + 30, x + 190, y + 30, "#8a6a4a", 2.4)
    g.line(x + 125, y + 30, x + 90, y + 86, "#6b4a2a", 1.2)
    g.ellipse(x + 86, y + 96, 9, 12, COL["sand"], INK, 1)
    pawn(g, x + 130, y + 121, 0.9, "b", fallen=True)
    star(g, x + 118, y + 100, 5)
    g.text(x + 120, y + 70, "툭 — 1.2초 넘어짐", 10, COL["red"], True)
    ground(g, x, y)


def net_grid(g, x0, y0, w, h, bulge=0.0, cols=7, rows=6):
    for i in range(cols + 1):
        xx = x0 + i * w / cols
        g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (xx, y0, xx + bulge, y0 + h / 2, xx, y0 + h), "none", COL["net"], 0.9)
    for j in range(rows + 1):
        yy = y0 + j * h / rows
        k = math.sin(math.pi * j / rows)
        g.line(x0 + bulge * k, yy, x0 + w + bulge * k, yy, COL["net"], 0.9)


def s_net1(g, x, y):
    box(g, x, y, 245, 135, "그물탑 앞에서")
    g.rect(x + 40, y + 22, 150, 6, COL["wood"], INK)
    g.rect(x + 40, y + 70, 150, 5, COL["wood"], INK)
    net_grid(g, x + 45, y + 28, 140, 42)
    net_grid(g, x + 45, y + 75, 140, 46)
    for px in (x + 70, x + 110, x + 150):
        person(g, px, y + 104, 0.6, COL["buff"], "cap")
    pawn(g, x + 130, y + 112, 0.65, "w")
    person(g, x + 215, y + 121, 0.8, COL["navy"], "plume")
    g.text(x + 192, y + 64, "호루라기", 9, COL["note"], True)
    g.text(x + 8, y + 130, "4.2 m씩 두 번 — 훈련병 사이로 오른다", 9, INK, True)


def s_net2(g, x, y):
    box(g, x, y, 245, 135, "한 무리가 같이 오르면")
    g.rect(x + 40, y + 70, 150, 5, COL["wood"], INK)
    net_grid(g, x + 45, y + 75, 140, 46, 16)
    for px in (x + 80, x + 110, x + 140):
        person(g, px, y + 98, 0.6, COL["buff"], "cap")
    pawn(g, x + 170, y + 121, 0.8, "b", fallen=True)
    g.line(x + 175, y + 96, x + 175, y + 112, COL["red"], 1.4, None, True)
    g.text(x + 8, y + 36, "그물이 무게로 출렁 — 같이 있던 폰이", 10, COL["red"], True)
    g.text(x + 8, y + 50, "아래 단으로 미끄러진다(약 4초)", 10, COL["red"], True)


def s_hoist1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 본 보급 도르래")
    g.rect(x + 150, y + 22, 80, 10, COL["wood"], INK)
    g.circle(x + 120, y + 26, 7, "#ffffff", INK, 1)
    g.line(x + 120, y + 33, x + 120, y + 80, "#6b4a2a", 1.4)
    g.rect(x + 100, y + 80, 40, 22, COL["wood"], INK)
    pawn(g, x + 112, y + 80, 0.7, "w")
    pawn(g, x + 128, y + 80, 0.7, "b")
    person(g, x + 180, y + 22, 0.7, COL["buff"], "cap")
    g.line(x + 120, y + 112, x + 120, y + 88, COL["keep"], 1.4, "3 2", True)
    g.text(x + 8, y + 50, "보급병이 손잡이를 돌려", 10, INK, True)
    g.text(x + 8, y + 64, "깃발 상자를 9 m 끌어 올린다", 10, INK, True)
    ground(g, x, y)


def s_hoist2(g, x, y):
    box(g, x, y, 245, 135, "놓치면")
    g.rect(x + 100, y + 30, 40, 22, COL["wood"], INK)
    g.line(x + 120, y + 18, x + 120, y + 30, "#6b4a2a", 1.4)
    pawn(g, x + 112, y + 30, 0.7, "w")
    pawn(g, x + 80, y + 121, 0.9, "b")
    g.text(x + 8, y + 90, "다음 상자까지 기다림 — 12초마다", 10, COL["red"], True)
    ground(g, x, y)


def colour_party(g, x, y, s=0.9):
    person(g, x, y, s, COL["navy"], "bear")
    mast(g, x + 6 * s, y - 2, y - 52 * s, 1.6)
    flag(g, x + 6 * s, y - 50 * s, 24 * s, 15 * s, COL["red"])


def s_colour1(g, x, y):
    box(g, x, y, 245, 135, "위에서 본 서쪽 회랑 — 남쪽으로")
    g.rect(x + 30, y + 20, 185, 96, COL["stone"], INK, 1, 0, 0.6)
    for r in range(3):
        yy = y + 36 + r * 32
        opened = r == 1
        for i in range(6):
            gx = x + 50 + i * 29
            if opened and i in (2, 3):
                gx += -16 if i == 2 else 16
            guard_top(g, gx, yy, 6)
    g.circle(x + 122, y + 62, 6, COL["navy"], INK, 1)
    flag(g, x + 128, y + 54, 18, 10, COL["red"], False)
    pawn(g, x + 117, y + 92, 0.7, "w")
    pawn(g, x + 130, y + 98, 0.7, "b")
    g.line(x + 122, y + 70, x + 122, y + 112, COL["keep"], 1.2, "3 2")
    g.text(x + 8, y + 130, "근위병 줄은 군기에게만 길을 연다 — 바로 뒤에 붙는다", 9, COL["keep"], True)


def s_colour2(g, x, y):
    box(g, x, y, 245, 135, "군기가 지나가면")
    g.rect(x + 30, y + 20, 185, 96, COL["stone"], INK, 1, 0, 0.6)
    for r in range(2):
        yy = y + 50 + r * 40
        for i in range(6):
            guard_top(g, x + 50 + i * 29, yy, 6)
    g.circle(x + 122, y + 30, 6, COL["navy"], INK, 1)
    pawn(g, x + 122, y + 80, 0.7, "b")
    g.text(x + 136, y + 76, "2.5초 뒤 닫힘", 9, COL["red"], True)
    g.text(x + 8, y + 130, "놓치면 다음 군기까지 평균 약 %d초" % round(COLOUR_EVERY / 2), 9, COL["red"], True)


def s_fold1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 본 회랑 — 깃발 접기")
    person(g, x + 40, y + 121, 0.9, COL["coat"], "bear")
    person(g, x + 205, y + 121, 0.9, COL["coat"], "bear")
    g.path("M%d,%d Q%d,%d %d,%d L%d,%d Q%d,%d %d,%d Z" % (x + 48, y + 98, x + 125, y + 92, x + 197, y + 98, x + 197, y + 104,
                                                       x + 125, y + 110, x + 48, y + 104), COL["flag"], INK, 1)
    pawn(g, x + 125, y + 76, 0.9, "w")
    g.text(x + 8, y + 36, "둘이 큰 깃발을 허리 높이로 펴 들고", 10, INK, True)
    g.text(x + 8, y + 50, "서로 다가가며 접는다 — 점프로 넘는다", 10, INK, True)
    ground(g, x, y)


def s_fold2(g, x, y):
    box(g, x, y, 245, 135, "털 때")
    person(g, x + 40, y + 121, 0.9, COL["coat"], "bear")
    person(g, x + 205, y + 121, 0.9, COL["coat"], "bear")
    g.path("M%d,%d Q%d,%d %d,%d L%d,%d Q%d,%d %d,%d Z" % (x + 48, y + 92, x + 125, y + 55, x + 197, y + 92, x + 197, y + 98,
                                                       x + 125, y + 66, x + 48, y + 98), COL["flag"], INK, 1)
    pawn(g, x + 125, y + 121, 0.9, "b", fallen=True)
    g.text(x + 8, y + 36, "위로 털면 밑으로 다이빙", 10, COL["keep"], True)
    ground(g, x, y)


def s_yard1(g, x, y):
    box(g, x, y, 245, 135, "앞에서 본 가로대 다리 (10.5 m)")
    mast(g, x + 122, y + 121, y + 40)
    g.add('<g transform="rotate(-10 %.1f %.1f)">' % (x + 122, y + 60))
    g.rect(x + 40, y + 57, 164, 7, COL["wood"], INK)
    pawn(g, x + 70, y + 57, 0.8, "w")
    g.add('</g>')
    g.line(x + 200, y + 40, x + 200, y + 110, "#6b4a2a", 1.2)
    person(g, x + 200, y + 121, 0.7, COL["navy"], "sailor")
    g.rect(x + 20, y + 92, 205, 4, "none", COL["net"], 1, 0, 1, "3 2")
    g.text(x + 22, y + 108, "안전 그물 (3.5 m 아래)", 9, COL["net"])
    g.text(x + 8, y + 30, "밑의 게양병이 당기면 가로대가 기운다", 10, INK, True)


def s_yard2(g, x, y):
    box(g, x, y, 245, 135, "낮은 쪽에 있으면")
    mast(g, x + 122, y + 121, y + 40)
    g.add('<g transform="rotate(12 %.1f %.1f)">' % (x + 122, y + 60))
    g.rect(x + 40, y + 57, 164, 7, COL["wood"], INK)
    g.add('</g>')
    g.rect(x + 20, y + 92, 205, 4, "none", COL["net"], 1, 0, 1, "3 2")
    pawn(g, x + 200, y + 90, 0.8, "b", fallen=True)
    g.line(x + 200, y + 72, x + 200, y + 84, COL["red"], 1.4, None, True)
    g.text(x + 8, y + 112, "미끄러져 그물로 — 깃대 사다리로 약 5초", 10, COL["red"], True)
    g.text(x + 8, y + 126, "기울기 전에 높은 쪽으로 · 멈춰 버티기", 10, COL["keep"], True)


def s_sig1(g, x, y):
    box(g, x, y, 245, 135, "사열대의 신호 장교")
    g.rect(x + 20, y + 80, 70, 41, COL["cream"], INK)
    person(g, x + 55, y + 80, 0.9, COL["navy"], "plume")
    g.line(x + 45, y + 66, x + 30, y + 40, "#8a6a4a", 1.4)
    flag(g, x + 30, y + 40, 14, 9, "#ffffff", False)
    g.line(x + 65, y + 66, x + 80, y + 40, "#8a6a4a", 1.4)
    flag(g, x + 80, y + 40, 14, 9, COL["red"], False)
    for i, t in enumerate(("① 대열이 돈다", "② 게양병이 당긴다", "④ 군기가 떠난다")):
        g.line(x + 100, y + 70, x + 140, y + 42 + i * 28, INK, 1, "3 2", True)
        g.text(x + 145, y + 46 + i * 28, t, 10, INK, True)
    ground(g, x, y)


def s_sig2(g, x, y):
    box(g, x, y, 245, 135, "어디서나 보인다?")
    g.rect(x + 80, y + 20, 80, 22, COL["cream"], INK)
    g.text(x + 120, y + 35, "사열대", 9, INK, True, "middle")
    for px, py, lab in ((x + 120, y + 120, "①"), (x + 120, y + 92, "②"), (x + 40, y + 70, "④")):
        g.circle(px, py, 8, "#ffffff", COL["red"], 1.4)
        g.text(px, py + 4, lab, 10, COL["red"], True, "middle")
        g.line(px, py - 8, x + 120, y + 42, COL["keep"] if lab != "④" else COL["red"], 1, "3 2")
    g.text(x + 150, y + 76, "④는 남쪽으로 가니", 9, COL["red"], True)
    g.text(x + 150, y + 90, "신호가 등 뒤 —", 9, COL["red"], True)
    g.text(x + 150, y + 104, "회랑 끝에 되받는", 9, COL["red"], True)
    g.text(x + 150, y + 118, "신호수를 둔다", 9, COL["red"], True)


IDEAS = [
    {"code": "가", "name": "행진하는 대열", "beat": "① 연병장",
     "line": "교관이 상자 위에서 깃발로 구령한다 — 흰 깃발이면 훈련병 대열(3 × 3)이 연병장을 가로질러 행진하고, 붉은 깃발이 오르면 1초 뒤 제자리에서 '뒤로 돌아' 한다.",
     "who": "교관(깃발 구령) · 훈련병 대열", "act": "신호 읽기 · 대열 사이 틈으로 달리기", "scenes": (s_march1, s_march2),
     "risk": "'움직이는 것이 길을 가로지른다'의 갈래 — 깃발을 읽는 맛으로 출발 직후 몸풀기. 의장 광장 미니게임과 '광장의 근위대'라는 소재만 닮았다."},
    {"code": "나", "name": "창 사열", "beat": "① 연병장",
     "line": "근위 창병 세 줄이 '겨눠 창'에 창을 무릎 높이로 앞으로 눕히고, '받들어 창'에 세운다.",
     "who": "근위 창병 · 교관", "act": "점프로 창 넘기 · 세웠을 때 사이로 달리기", "scenes": (s_pike1, s_pike2),
     "risk": "박자 장치다 — 같은 초반 칸의 수로 정원 · 마차뜰이 박자를 많이 쓴다. ② 게양 줄과 같은 '무릎 높이를 넘는' 동작이 이어진다."},
    {"code": "다", "name": "게양 줄", "beat": "② 깃대 숲 밑",
     "line": "깃대마다 게양병 둘이 줄을 잡고 뒷걸음질하며 깃발을 올린다. 줄이 깃대 밑 도르래에서 통로를 가로질러 팽팽해지고, 깃발이 꼭대기에 닿으면 줄을 묶어 바닥으로 늘어진다.",
     "who": "게양병 — 줄을 당긴다", "act": "줄 넘기(점프) · 걸린 줄을 보고 옆 통로로", "scenes": (s_hal1, s_hal2),
     "risk": "가로지르는 줄이라 마구간의 '목 빼는 나이트'와 갈래가 같다 — 여기는 세 통로 가운데 고르는 맛을 앞에. 깃발이 오르는 모습이 장소의 얼굴."},
    {"code": "라", "name": "총검술 모래주머니", "beat": "② 깃대 숲 밑",
     "line": "깃대 사이 낮은 가로대에 모래주머니가 걸려 있고, 훈련병들이 총검 돌격으로 찌를 때마다 주머니가 통로로 흔들려 나온다.",
     "who": "훈련병 — 찌르며 달려든다", "act": "흔들림 피하기 · 찌르기 사이로 달리기", "scenes": (s_bag1, s_bag2),
     "risk": "진자다 — 대계단의 진자와 한 판에 나올 수 있다. 장소 글의 '모래주머니 진자'를 사람이 흔드는 것으로 살렸다."},
    {"code": "마", "name": "훈련병 그물", "beat": "③ 그물탑",
     "line": "교관이 호루라기를 불 때마다 훈련병 한 무리가 그물을 같이 오른다. 무게로 그물이 출렁이고 불룩해져, 그때 같은 칸에 있던 폰이 아래 단으로 미끄러진다.",
     "who": "교관(호루라기) · 훈련병", "act": "그물 오르기(4.2 m씩 두 번) · 무리가 떠난 칸 고르기", "scenes": (s_net1, s_net2),
     "risk": "오르기는 성벽길의 주된 동작 — 짧게 두 번. 출렁임은 물리가 아니라 정해진 움직임으로 만든다."},
    {"code": "바", "name": "보급 도르래", "beat": "③ 그물탑",
     "line": "탑 꼭대기의 보급병이 손잡이를 돌려 깃발 상자를 9 m 끌어 올린다. 상자에 올라타면 같이 올라간다(12초마다).",
     "who": "보급병 — 손잡이를 돌린다", "act": "올라타기 · 기다리기 · 상자 위 자리싸움", "scenes": (s_hoist1, s_hoist2),
     "risk": "대연회장의 은 뚜껑 승강기와 같은 '올라타는 승강기'다. 같이 타면 뭉치지만 선두의 앞섬은 줄지 않는다."},
    {"code": "사", "name": "군기 행진", "beat": "④ 서쪽 기수 회랑",
     "line": "회랑을 근위병 줄들이 가로로 막고 서 있다. 군기를 든 기수가 천천히 지나갈 때만 가운데 둘이 비켜 길을 열고, 2.5초 뒤 다시 닫는다. 군기 바로 뒤에 붙어 걸어야 지나간다.",
     "who": "기수(군기) · 근위병 줄", "act": "군기 뒤에 붙어 걷기 · 닫히는 줄 앞에서 빠지기", "scenes": (s_colour1, s_colour2),
     "risk": "다른 구간에 없는 규칙이라 권한다. 군기의 걸음(초당 %.1f m)이 모두의 빠르기를 정한다 — 놓치면 다음 군기까지 평균 %d초. ⑥ 칼 아치와 '근위병 줄'이 닮아 보이지 않게 옷 · 자세를 가른다." % (COLOUR_PACE, round(COLOUR_EVERY / 2))},
    {"code": "아", "name": "깃발 접기", "beat": "④ 서쪽 기수 회랑",
     "line": "근위병 둘이 큰 깃발을 회랑 폭으로 펴 들고, 서로 다가가며 접고, 접기 전에 한 번 크게 턴다.",
     "who": "근위병 둘", "act": "펴 들었을 때 점프 · 털 때 밑으로 다이빙", "scenes": (s_fold1, s_fold2),
     "risk": "흔들리는 천은 코드로(손이 많이 간다). 마구간 제안의 '담요 털기'와 같은 꼴이다(마구간은 고르지 않았다)."},
    {"code": "자", "name": "기우는 가로대", "beat": "⑤ 깃대 가로대 다리",
     "line": "다리는 깃대의 가로대를 이은 것이다. 밑에서 게양병이 그 깃대의 줄을 당기면 그 가로대가 한쪽으로 12° 기운다(3초).",
     "who": "게양병(아래, 내려다보면 보인다)", "act": "균형 · 기울기 전에 높은 쪽으로 · 멈춰 버티기", "scenes": (s_yard1, s_yard2),
     "risk": "균형은 천문대 · 금고실 저울과 한 판에 나올 수 있다 — 여기는 '사람이 줄을 당겨' 기운다. 밑에 안전 그물을 두어 실패를 5초 안팎으로."},
    {"code": "차", "name": "사열대의 신호 깃발", "beat": "연무뜰 전체 (얹는 규칙)",
     "line": "사열대의 신호 장교가 흰 · 붉은 깃발을 든다. 연병장의 대열, 숲의 게양병, 회랑의 군기가 모두 그 한 신호를 따른다 — 북쪽을 보면 다음 일을 안다.",
     "who": "신호 장교(사열대)", "act": "멀리 보고 미리 고르기 — 비트마다의 동작은 그대로", "scenes": (s_sig1, s_sig2),
     "risk": "장치들이 톱니처럼 맞물리지만 모두 한 박자가 된다. 남쪽으로 가는 ④에서는 신호가 등 뒤라 되받는 신호수가 필요하다. 권하는 짝에는 넣지 않았다 — 고르시면 얹는다."},
]
RECOMMENDED = ("가", "다", "마", "사", "자")

CLASH = [
    ("앞 · ① 대열 틈 앞", "출발 직후 열두 명이 행진하는 대열 가장자리에서 틈을 기다린다",
     "닫히는 틈으로 밀면 대열에 받혀 1.2초 넘어진다", "미는 사람도 대열이 도는 자리에 서 있다", "약 3초"),
    ("앞 · ② 게양 줄 통로 어귀", "줄이 걸린 통로 앞에서 옆 통로로 갈지 기다릴지 몰린다(통로 폭 약 5 m)",
     "오르는 줄로 밀면 걸려 넘어진다", "줄은 미는 사람의 발목도 지난다", "약 3초"),
    ("가운데 · ④ 군기 뒤", "군기가 열어 준 4 m 남짓에 모두가 붙는다",
     "닫히는 줄 앞으로 밀어내면 다음 군기를 기다린다", "맨 뒤에서 미는 사람도 닫히는 줄에 걸린다", "약 %d초" % round(COLOUR_EVERY / 2)),
    ("뒤 · ⑥ 칼 아치 고르는 자리", "줄마다 누가 먼저 아치에 들어갈지 버틴다",
     "안 가 본 아치에 밀어 넣는다 — 틀리면 그 사람만 갇힌다", "서는 자리가 좁아 미는 사람도 같이 밀려 들어간다", "약 %d초" % round(ARCH_COST)),
]


# ---------------------------------------------------------------- sheet 1: ideas
def plan_map(g, x0, y0, scale=1.9):
    opt = load_option()
    ax, bx, az, bz = opt["room"]["rect"]
    X = lambda px: x0 + (px - ax) * scale
    Z = lambda pz: y0 + (bz - pz) * scale
    g.rect(X(ax), Z(bz), (bx - ax) * scale, (bz - az) * scale, "#efe7d6", "#8a6a4a", 1.5)
    for t in opt["things"]:
        fill = FILLS.get(t.get("fill"), "#d8b68e")
        op = t.get("opacity", 1.0)
        if "rect" in t:
            a, b, c, e = t["rect"]
            g.rect(X(a), Z(e), (b - a) * scale, (e - c) * scale, fill, "#6b4a2a", 0.8, 0, op, "4 2" if t.get("dashed") else None)
        elif "circle" in t:
            cx, cz, r = t["circle"]
            g.circle(X(cx), Z(cz), max(2.0, r * scale), fill, "#6b4a2a", 0.8, op)
    pts = opt["way"]
    g.path("M" + " L".join("%.1f,%.1f" % (X(p[0]), Z(p[2])) for p in pts), "none", COL["red"], 2.2)
    for n, (i, _name) in enumerate(opt["beats"]):
        p = pts[i]
        g.circle(X(p[0]), Z(p[2]), 8, "#ffffff", COL["red"], 1.6)
        g.text(X(p[0]), Z(p[2]) + 4, "①②③④⑤⑥"[n], 10, COL["red"], True, "middle")
    g.text(X(0), Z(0) + 15, "입구", 10, INK, False, "middle")
    g.text(X(0), Z(130) - 6, "출구", 10, INK, False, "middle")


def clash_panel(g, x, y, w, h):
    g.rect(x, y, w, h, "#ffffff", "#9a8f80", 1, 8)
    g.text(x + 14, y + 26, "두 팀이 부딪치는 자리 (권하는 짝으로)", 17, INK, True)
    cols = [("지점", 14, 14), ("왜 뭉치나", 190, 22), ("밀거나 잡으면", 440, 21), ("민 사람의 위험", 680, 19), ("밀려난 값", 900, 10)]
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
    g.lines(x + 14, yy + 4, "앞 · 가운데 · 뒤에 고루, 네 곳. 미는 사람도 같은 위험한 자리에 서고, 밀려나도 3 ~ 6초 안쪽이다. "
            "테스트 지표: 6 대 6에서 군기 뒤의 무리가 한 번에 몇 명인가, 칼 아치 한 줄에 밀어 넣기가 한 번 넘게 일어나는가.", 90, 11, COL["note"])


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
    g.rect(cur, by, ARCH_ALONE * px, bh, "none", COL["red"], 1.4, 0, 1, "4 3")
    g.text(cur + ARCH_ALONE * px / 2, by + 21, "+%.0f" % ARCH_ALONE, 10, COL["red"], True, "middle")
    for t, lab, col in ((SOLO, "보통 한 명 %d초" % round(SOLO), INK), (SOLO * CROWD, "열두 명 ×1.12 → %d초" % round(SOLO * CROWD), "#2f6f4e")):
        g.line(bx + t * px, by - 8, bx + t * px, by + bh + 44, col, 1.6, "2 2")
        g.text(bx + t * px + (4 if t > SOLO else -4), by + bh + 58, lab, 11, col, True, "start" if t > SOLO else "end")
    g.text(x, by + bh + 82, "길 %d m를 초당 %.1f m로 %d초 + 장치 몫(주황) %d초. 빨간 점선은 선두 혼자 사열대 칼 아치에서 평균 잃는 %.0f초(구간의 %d %%)로, 보통 한 명의 합에는 넣지 않는다."
           % (round(DIST), RUN, round(DIST / RUN), round(SOLO - DIST / RUN), ARCH_ALONE, round(100 * ARCH_ALONE / SECTION)), 11, COL["note"])


def sheet_ideas(path):
    W, cw, ch, gap = 1600, 505, 352, 12
    rows = (len(IDEAS) + 2) // 3
    top = 410
    H = top + rows * (ch + 14) + 215
    g = Svg(W, H)
    g.text(30, 40, "1-3 깃발 연무뜰 (구조 C 깃대 숲) — 장치 아이디어 열 가지", 24, INK, True)
    g.text(30, 64, "제안 스케치 · 설계를 그린 것이지 게임 화면이 아니다 · 숫자는 손계산 · 사람이 달려 본 적 없음 · 흰 폰 = 백 팀, 검은 폰 = 흑 팀, 모자 쓴 폰 = 연무뜰 사람들", 12, COL["note"])
    plan_map(g, 30, 84, 1.9)
    tx = 210
    g.text(tx, 104, "비트 자리마다 들어갈 수 있는 아이디어", 15, INK, True)
    rows_t = [("① 연병장 (땅, 폭 72 m)", "가 행진하는 대열 · 나 창 사열"),
              ("② 깃대 숲 밑 (땅, 깃대 24개 사이 통로 셋)", "다 게양 줄 · 라 총검술 모래주머니"),
              ("③ 그물탑 (0 → 9 m)", "마 훈련병 그물 · 바 보급 도르래"),
              ("④ 서쪽 기수 회랑 (9 → 10 m, 남쪽으로)", "사 군기 행진 · 아 깃발 접기"),
              ("⑤ 깃대 가로대 다리 (10.5 m, 숲 위를 동쪽으로)", "자 기우는 가로대 · 또는 따라붙는 구간 후보 B"),
              ("⑥ 동쪽 회랑 → 사열대 (11 → 12 m)", "따라붙는 구간 후보 A (다음 그림)"),
              ("연무뜰 전체 (얹는 규칙)", "차 사열대의 신호 깃발")]
    for i, (a, b) in enumerate(rows_t):
        yy = 132 + i * 26
        g.rect(tx, yy - 17, 1360, 24, "#f3ecdc" if i % 2 == 0 else PAPER, "none", 0)
        g.text(tx + 8, yy, a, 13, INK, True)
        g.text(tx + 380, yy, b, 13)
    g.text(tx, 330, "권하는 짝: ① 가 · ② 다 · ③ 마 · ④ 사 · ⑤ 자 · ⑥ 따라붙는 구간 A — 신호 읽고 틈 달리기 → 줄 넘기 · 통로 고르기 → 그물 오르기 → 군기 따라 걷기 → 균형 → 서서 고르기로 매번 바뀐다.", 13, "#8a3a12", True)
    g.text(tx, 350, "주된 동작은 '신호 읽기 · 따라 걷기 · 균형' — 수로 정원(피하기 · 박자) · 마차뜰(피하기 · 오르기) · 성벽길(벽타기) · 나이트 마구간(올라타기 · 다이빙 · 점프)과 갈린다.", 12, INK)
    g.text(tx, 372, "생각했다가 뺀 것: 깃대를 눕혀 경례하는 기수단(마구간의 목 빼는 나이트) · 깃발 돌리기 공연(정원의 회전 막대) · 과녁 일제 사격(성벽길 살인 구멍 · 작전실 포탑) · 펄럭이는 깃발 타고 오르기(성벽길)", 11, COL["note"])
    g.text(tx, 390, "· 사열 융단 끌기(연회장 식탁보) · 바람에 날리는 깃발(누가 하는지 없음, 대계단 · 금고실 바람) · 굴러오는 깃발 두루마리(대계단 석상 · 금고실 금화) · 어느 게양 줄이 올라가나(연회장 샹들리에)", 11, COL["note"])
    for i, idea in enumerate(IDEAS):
        cx = 30 + (i % 3) * (cw + gap)
        cy = top + (i // 3) * (ch + 14)
        rec = idea["code"] in RECOMMENDED
        g.rect(cx, cy, cw, ch, "#fffaf0" if rec else "#ffffff", "#c9a23f" if rec else "#9a8f80", 2 if rec else 1, 8)
        g.text(cx + 14, cy + 26, "%s  %s%s" % (idea["code"], idea["name"], "  (권함)" if rec else ""), 17, INK, True)
        g.text(cx + cw - 14, cy + 26, idea["beat"], 12, COL["red"], True, "end")
        g.lines(cx + 14, cy + 46, idea["line"], 44, 11, "#4a4036")
        s1, s2 = idea["scenes"]
        s1(g, cx + 6, cy + 90)
        s2(g, cx + 254, cy + 90)
        yy = cy + 244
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
def arch_pair(g, x, y, s=1.0, state="ready"):
    # two officers facing each other across an arch at ground y; state: ready (sabres touch high), salute (raised wide),
    # closed (sabres crossed low in front and behind)
    person(g, x - 22 * s, y, s, COL["navy"], "plume")
    person(g, x + 22 * s, y, s, COL["navy"], "plume")
    blade = "#c9ccd1"
    if state == "ready":
        g.line(x - 16 * s, y - 12 * s, x, y - 34 * s, blade, 2.4)
        g.line(x + 16 * s, y - 12 * s, x, y - 34 * s, blade, 2.4)
    elif state == "salute":
        g.line(x - 16 * s, y - 12 * s, x - 18 * s, y - 44 * s, COL["gold"], 2.6)
        g.line(x + 16 * s, y - 12 * s, x + 18 * s, y - 44 * s, COL["gold"], 2.6)
    else:
        g.line(x - 16 * s, y - 12 * s, x + 12 * s, y - 2 * s, COL["red"], 2.6)
        g.line(x + 16 * s, y - 12 * s, x - 12 * s, y - 2 * s, COL["red"], 2.6)


def stand_rows(g, x, y, closed=(), salute=()):
    g.rect(x + 70, y + 22, 200, 168, COL["cream"], INK)
    for r in range(ARCH_ROWS):
        yy = y + 190 - 16 - r * 26
        g.rect(x + 76, yy + 2, 188, 8, COL["green"], "none", 0, 0, 0.6)
        g.line(x + 70, yy - 6, x + 270, yy - 6, COL["coat"], 3)
        for c, ax in enumerate((x + 135, x + 205)):
            g.rect(ax - 12, yy - 10, 24, 8, PAPER, "none", 0)
            col = COL["red"] if (r, c) in closed else (COL["gold"] if (r, c) in salute else "#9aa0a8")
            g.circle(ax - 9, yy - 6, 3, COL["navy"], INK, 0.6)
            g.circle(ax + 9, yy - 6, 3, COL["navy"], INK, 0.6)
            if (r, c) in closed:
                g.line(ax - 7, yy - 10, ax + 7, yy - 2, col, 1.8)
                g.line(ax + 7, yy - 10, ax - 7, yy - 2, col, 1.8)
            else:
                g.line(ax - 7, yy - 6, ax + 7, yy - 6, col, 1.8)
        g.text(x + 62, yy - 2, "%d" % (r + 1), 10, INK, True, "end")


def s_arch1(g, x, y):
    box(g, x, y, 330, 210, "위에서 본 사열대 — 여섯 줄, 줄마다 칼 아치 둘")
    stand_rows(g, x, y)
    pawn(g, x + 150, y + 204, 0.7, "w")
    pawn(g, x + 172, y + 206, 0.7, "b")
    pawn(g, x + 194, y + 204, 0.7, "w")
    g.text(x + 278, y + 110, "? 어느", 11, COL["red"], True)
    g.text(x + 278, y + 125, "아치가", 11, COL["red"], True)
    g.text(x + 278, y + 140, "길을 여나", 11, COL["red"], True)
    g.text(x + 278, y + 172, "빨강 = 근위병 줄", 8, COL["coat"])
    g.text(x + 278, y + 184, "초록 = 서서", 8, COL["keep"])
    g.text(x + 278, y + 195, "고르는 자리", 8, COL["keep"])


def s_arch2(g, x, y):
    box(g, x, y, 330, 210, "옆에서 본 한 아치 — 틀리면")
    g.line(x + 10, y + 180, x + 320, y + 180, INK, 1.6)
    arch_pair(g, x + 120, y + 180, 1.5, "closed")
    g.line(x + 82, y + 150, x + 106, y + 140, COL["red"], 2.6)
    g.line(x + 158, y + 150, x + 134, y + 140, COL["red"], 2.6)
    pawn(g, x + 120, y + 180, 1.0, "b")
    g.text(x + 14, y + 36, "몸이 다 들어가면 두 장교가 칼을 앞뒤로 내려", 11, COL["red"], True)
    g.text(x + 14, y + 52, "'검문' — 약 4초 가둔 뒤 뒤로 내보낸다", 11, COL["red"], True)
    g.text(x + 200, y + 120, "갇힌 것이 다 보인다", 10, INK, True)
    g.text(x + 200, y + 136, "→ 고르는 자리로", 10, INK)
    g.text(x + 14, y + 202, "떨어지지도 내던져지지도 않는다 — 그 자리에 붙잡힌다", 10)


def s_arch3(g, x, y):
    box(g, x, y, 330, 210, "남는 것")
    g.line(x + 10, y + 180, x + 320, y + 180, INK, 1.6)
    arch_pair(g, x + 90, y + 180, 1.2, "closed")
    g.line(x + 58, y + 166, x + 122, y + 166, COL["red"], 2, "4 2")
    arch_pair(g, x + 240, y + 180, 1.2, "salute")
    g.text(x + 14, y + 36, "검문한 아치는 그 판 내내", 10, COL["red"], True)
    g.text(x + 14, y + 50, "칼을 낮게 엇걸고 붉은 줄", 10, COL["red"], True)
    g.text(x + 190, y + 36, "지나간 아치는 그 판 내내", 10, COL["keep"], True)
    g.text(x + 190, y + 50, "금빛 칼을 높이 '받들어 칼'", 10, COL["keep"], True)
    g.text(x + 14, y + 202, "동쪽 회랑에서 올라오며 멀리서도 보인다", 10, COL["note"])


def s_arch4(g, x, y):
    box(g, x, y, 330, 210, "고르는 자리에서")
    g.rect(x + 40, y + 132, 250, 22, COL["green"], INK, 1, 0, 0.7)
    g.line(x + 40, y + 104, x + 290, y + 104, COL["coat"], 4)
    for ax in (x + 110, x + 230):
        g.rect(ax - 18, y + 96, 36, 16, PAPER, "none", 0)
        g.circle(ax - 14, y + 104, 5, COL["navy"], INK, 0.8)
        g.circle(ax + 14, y + 104, 5, COL["navy"], INK, 0.8)
        g.text(ax, y + 90, "?", 14, COL["red"], True, "middle")
    pawn(g, x + 104, y + 150, 0.9, "w")
    pawn(g, x + 130, y + 152, 0.9, "b")
    g.line(x + 124, y + 136, x + 108, y + 116, COL["red"], 2, None, True)
    pawn(g, x + 200, y + 150, 0.9, "w")
    pawn(g, x + 250, y + 150, 0.9, "b")
    g.text(x + 14, y + 36, "안 가 본 아치에 상대를 밀어 넣는다", 11, COL["red"], True)
    g.text(x + 14, y + 52, "서는 자리가 2 m — 미는 사람도 같이 밀린다", 11, INK)
    g.text(x + 14, y + 180, "열린 아치 안에 2초 넘게 서 있으면 장교가 칼등으로 내보낸다", 10, COL["note"])
    g.text(x + 14, y + 196, "— 길목 막기를 못 한다 · 아치 폭은 두 사람", 10, COL["note"])


def bridge_top(g, x, y, empty=(), up=()):
    g.rect(x + 20, y + 95, 290, 40, COL["wood"], INK)
    for i in range(CREW_ROWS):
        mx = x + 60 + i * 70
        g.circle(mx, y + 115, 6, "#ffffff", INK, 1)
        for side, sy in ((0, y + 101), (1, y + 129)):
            if (i, side) in empty:
                continue
            g.circle(mx, sy, 5, COL["navy"], INK, 0.8)
            if (i, side) in up:
                g.circle(mx, sy, 8, "none", COL["keep"], 1.4)
    g.text(x + 315, y + 120, "동", 10, INK, False, "end")


def s_crew1(g, x, y):
    box(g, x, y, 330, 210, "위에서 본 가로대 다리 — 깃대 넷, 깃대마다 양옆 길")
    bridge_top(g, x, y)
    pawn(g, x + 28, y + 122, 0.7, "w")
    pawn(g, x + 34, y + 112, 0.7, "b")
    g.text(x + 14, y + 44, "깃대가 다리 한가운데 서 있어 북쪽 · 남쪽으로 갈린다.", 10, INK, True)
    g.text(x + 14, y + 60, "양쪽 끝에서 게양병이 가로대의 깃발을 올린다.", 10, INK)
    g.text(x + 14, y + 78, "? 어느 쪽 게양병이 비켜 주나", 12, COL["red"], True)
    g.text(x + 14, y + 166, "깃대 사이의 다리(6 m)가 서서 고르는 자리 — 난간이 있다", 10, COL["keep"])


def s_crew2(g, x, y):
    box(g, x, y, 330, 210, "틀리면")
    g.line(x + 10, y + 180, x + 320, y + 180, INK, 1.6)
    person(g, x + 200, y + 180, 1.4, COL["navy"], "sailor")
    pawn(g, x + 150, y + 140, 1.0, "b")
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 150, y + 120, x + 100, y + 80, x + 50, y + 160), "none", COL["red"], 2, "5 3", True)
    person(g, x + 70, y + 180, 1.1, COL["navy"], "sailor")
    g.text(x + 14, y + 36, "옆을 다 지나려는 순간 게양병이 붙잡아", 11, COL["red"], True)
    g.text(x + 14, y + 52, "앞 깃대의 동료에게 손으로 되넘긴다 — 약 %d초" % CREW_COST, 11, COL["red"], True)
    g.text(x + 14, y + 202, "되넘겨진 폰은 다리 위에 남아 뒤의 무리와 엉킨다", 10)


def s_crew3(g, x, y):
    box(g, x, y, 330, 210, "남는 것 — 숲 어디서나 보인다")
    mast(g, x + 165, y + 200, y + 30)
    g.line(x + 95, y + 46, x + 235, y + 46, "#8a6a4a", 3)
    g.line(x + 100, y + 46, x + 100, y + 186, "#6b4a2a", 0.8)
    g.line(x + 230, y + 46, x + 230, y + 186, "#6b4a2a", 0.8)
    flag(g, x + 100, y + 48, 30, 18, COL["flag"])
    flag(g, x + 230, y + 112, 30, 18, COL["flag"])
    g.text(x + 14, y + 80, "비켜 준 쪽은 깃발을", 10, COL["keep"], True)
    g.text(x + 14, y + 94, "끝까지 올린다", 10, COL["keep"], True)
    g.text(x + 250, y + 150, "붙잡은 쪽은", 10, COL["red"], True)
    g.text(x + 250, y + 164, "반기로 남긴다", 10, COL["red"], True)
    g.text(x + 14, y + 202, "숲 밑을 지나는 뒷사람도 올려다보면 안다", 10, COL["note"])


def s_crew4(g, x, y):
    box(g, x, y, 330, 210, "고르는 자리에서")
    bridge_top(g, x, y, up={(0, 0)})
    for i, t in enumerate("wbwb"):
        pawn(g, x + 100 + (i % 2) * 18, y + 112 + (i // 2) * 16, 0.7, t)
    g.line(x + 118, y + 110, x + 128, y + 128, COL["red"], 1.8, None, True)
    g.text(x + 14, y + 44, "안 가 본 쪽으로 상대를 밀어 넣는다", 11, COL["red"], True)
    g.text(x + 14, y + 60, "다리 폭 4 m — 깃대 사이에 서너 명", 11, INK)
    g.text(x + 14, y + 170, "깃대가 넷뿐이라 고르기도 넷 — 다섯이 되려면", 10, COL["note"])
    g.text(x + 14, y + 186, "가로대 다리에 깃대를 하나 더 세워야 한다", 10, COL["note"])


def sheet_catchup(path, numbers_path):
    W, BH = 1600, 500
    H = 90 + 2 * (BH + 15) + 10
    g = Svg(W, H)
    g.text(30, 40, "1-3 깃발 연무뜰 — 따라붙는 구간(감춰진 정답) 후보 둘", 24, INK, True)
    g.text(30, 64, "제안 스케치 · 손계산 · 사람이 달려 본 적 없음 · 구간 시간은 권하는 짝으로 셈한 보통 한 명 %d초" % round(SECTION), 12, COL["note"])
    blocks = [
        ("안 A (권함) — 의장대의 칼 아치", "⑥ 사열대",
         "사열대를 근위병 줄 여섯이 가로막고, 줄마다 장교 둘이 칼을 맞댄 아치가 둘 있다. 하나는 몸이 다 들어오면 칼을 높이 '받들어 칼' 하고 길을 열고, 겉모습이 똑같은 하나는 칼을 앞뒤로 내려 '검문'으로 가둔다.",
         (s_arch1, s_arch2, s_arch3, s_arch4),
         [("누가 하나", "의장대 장교 — 사열 날의 칼 아치(예도)"),
          ("폰이 하는 것", "서서 고르기 · 지켜보기 · 아치로 걸어 들어가기 · 상대를 안 가 본 아치에 밀어 넣기"),
          ("틀리면", "아치 안에 약 4초 갇혔다가 뒤로 내보내져 다시 고르기까지 약 %d초 — 떨어지지 않고 사열대 위에 남는다" % ARCH_COST),
          ("선두 혼자면", "평균 %d번 틀려 약 %d초를 잃는다(구간의 %d %%). 여섯 줄을 다 맞힐 확률 %.1f %%" % (ARCH_ROWS // 2, ARCH_ALONE, round(100 * ARCH_ALONE / SECTION), 100 * 0.5 ** ARCH_ROWS)),
          ("10초 앞선 선두", "평균 %.1f초 앞서 나간다. 열 번에 %d번은 둘째가 따라잡는다(통과 기준: 절반 넘게 · 2.5초 아래)" % (ARCH_GAP, round(10 * ARCH_CAUGHT))),
          ("다른 구간과", "유리 다리는 깨져 떨어지고, 샹들리에는 내려앉고, 마구간의 나이트는 뒤로 내던진다. 여기는 그 자리에 붙잡혀 갇힌다 — 흔적은 칼의 자세(낮게 엇건 붉은 칼 · 높이 든 금빛 칼)"),
          ("걸리는 점", "'두 문 가운데 하나'라는 꼴은 익숙하다. ④ 군기 행진의 근위병 줄과 닮아 보이지 않게 옷 · 자세를 가른다. 갇힌 4초 동안 할 일이 없다 — 대신 모두가 그 사람을 본다")]),
        ("안 B — 게양병의 길", "⑤ 깃대 가로대 다리",
         "가로대 다리 한가운데에 깃대 넷이 서 있어 다리가 깃대마다 북쪽 · 남쪽으로 갈린다. 양쪽 끝에서 게양병이 깃발을 올리고 있다. 한쪽은 지나가는 폰에게 비켜 주고, 똑같이 생긴 다른 쪽은 붙잡아 앞 깃대로 되넘긴다.",
         (s_crew1, s_crew2, s_crew3, s_crew4),
         [("누가 하나", "게양병 — 가로대 끝에서 깃발을 올리는 사람"),
          ("폰이 하는 것", "서서 고르기 · 지켜보기 · 깃대 옆으로 지나가기 · 상대 밀어 넣기"),
          ("틀리면", "붙잡혀 손에서 손으로 앞 깃대까지 되넘겨져 약 %d초" % CREW_COST),
          ("선두 혼자면", "평균 %d번 틀려 약 %d초를 잃는다(구간의 %d %%). 넷을 다 맞힐 확률 %.1f %%" % (CREW_ROWS // 2, CREW_ALONE, round(100 * CREW_ALONE / SECTION), 100 * 0.5 ** CREW_ROWS)),
          ("10초 앞선 선두", "평균 %.1f초 앞서 나간다. 열 번에 %d번은 둘째가 따라잡는다 — 통과 기준은 넘지만 A보다 약하다" % (CREW_GAP, round(10 * CREW_CAUGHT))),
          ("다른 구간과", "흔적이 깃발(끝까지 · 반기)이라 숲 밑을 지나는 뒷사람까지 올려다보고 안다 — 엇갈려 지나는 구조 C에만 있는 그림"),
          ("걸리는 점", "선택이 넷뿐(깃대를 하나 더 세우면 다섯). 출구에서 약 78 m 앞이라 건넌 뒤 다시 흩어질 수 있다. '앞 깃대로 되넘김'은 마구간의 날뛰는 나이트(뒤로 내던짐)와 결과가 닮았다")]),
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
        f.write("1-3 Flag Drill Yard device proposal (R1061) - rough numbers, nobody has run it\n")
        f.write("recommended set, stretch by stretch (m, run s, device s):\n")
        for label, dist, run, device, extra in TIMES:
            f.write("  %-10s %6.1f m %5.1f s + %4.1f s  %s\n" % (label, dist, run, extra, device))
        f.write("way %.0f m, ordinary runner %.0f s, twelve players %.0f s (x%.2f)\n" % (DIST, SOLO, SOLO * CROWD, CROWD))
        f.write("colour march: every %.0f s at %.1f m/s over %.0f m -> +%.1f s\n" % (COLOUR_EVERY, COLOUR_PACE, GALLERY, COLOUR_EXTRA))
        f.write("lead %.0f s\n" % LEAD)
        f.write("A sabre arches: rows %d, cost %.1f s, alone %.1f s (%.0f %%), clean %.1f %%, gap %.2f s, caught %.0f %%\n"
                % (ARCH_ROWS, ARCH_COST, ARCH_ALONE, 100 * ARCH_ALONE / SECTION, 100 * 0.5 ** ARCH_ROWS, ARCH_GAP, 100 * ARCH_CAUGHT))
        f.write("B hoist hands: rows %d, cost %.1f s, alone %.1f s (%.0f %%), clean %.1f %%, gap %.2f s, caught %.0f %%\n"
                % (CREW_ROWS, CREW_COST, CREW_ALONE, 100 * CREW_ALONE / SECTION, 100 * 0.5 ** CREW_ROWS, CREW_GAP, 100 * CREW_CAUGHT))


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else HERE
    sheet_ideas(os.path.join(out, "R1061_FlagDrillYard_Ideas.svg"))
    sheet_catchup(os.path.join(out, "R1061_FlagDrillYard_CatchUp.svg"), os.path.join(HERE, "flag_drill_yard_ideas_numbers.txt"))
    print(open(os.path.join(HERE, "flag_drill_yard_ideas_numbers.txt"), encoding="utf-8").read())

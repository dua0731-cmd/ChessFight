# Sketches for the device proposal of the 2-2 Royal Portrait Gallery (structure A, the way behind the portraits, R1062).
# Ten device ideas for the seven beat places, where the two teams clash, a rough time line of the recommended set,
# and two hidden-answer (catch-up) candidates. Sketches only - the plan is portrait_gallery_options.json (option A);
# the new numbers are rough and live in this one file; nothing here is in the game.
#
#   python portrait_gallery_ideas.py <out folder>
#
# Writes R1062_PortraitGallery_Ideas.svg, R1062_PortraitGallery_CatchUp.svg and portrait_gallery_ideas_numbers.txt.

import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
OPTIONS = os.path.join(HERE, "portrait_gallery_options.json")

# ---------------------------------------------------------------- the numbers (one place)
RUN = 2.5            # m/s, a pawn's run
CROWD = 1.12         # twelve players (numbers.md)
LEAD = 10.0          # s, the lead followed through
ROOMS, ROOM_COST = 5, 7.0         # A: rooms of portrait pairs at the end; s lost when the canvas gives way
ROOM_KNOWN = 1.5                  # s per room to push through the known door once everything is shown
ROOM_ZIG = 4.0                    # s to zigzag from door to door through the five rooms
BOARD_ROWS, BOARD_COST = 6, 6.0   # B: rows of varnished boards on the skylight walk; s stuck on a wet one

# The recommended set, stretch by stretch: (label, first way point, last way point, device, extra seconds).
# Extra seconds are a guess at what the device adds for an ordinary runner once the catch-up rooms are known.
STRETCHES = [
    ("① 바닥", 0, 6, "가 빈 액자", 6.0),
    ("문", 6, 7, "다 빙글 문", 6.0),
    ("② 하인 계단", 7, 11, "라 눈구멍", 8.0),
    ("③ 비계", 11, 15, "마 시소", 6.0),
    ("④ 창고", 15, 20, "사 철망", 8.0),
    ("⑤ 들보", 20, 23, "바 발판", 6.0),
    ("위층", 23, 27, "사다리", 2.5),
    ("⑥ 천창", 27, 30, "차 덧살", 4.0),
    ("⑦ 그림방", 30, 32, "따라붙는 A", ROOMS * ROOM_KNOWN + ROOM_ZIG),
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
SOLO = sum(t[2] + t[4] for t in TIMES)           # an ordinary runner, catch-up rooms known
SECTION = SOLO
ROOM_GAP, ROOM_CAUGHT = follow(ROOMS, ROOM_COST)
BOARD_GAP, BOARD_CAUGHT = follow(BOARD_ROWS, BOARD_COST)
ROOM_ALONE = ROOMS * 0.5 * ROOM_COST
BOARD_ALONE = BOARD_ROWS * 0.5 * BOARD_COST

# ---------------------------------------------------------------- svg helpers
INK = "#3a2a1c"
PAPER = "#faf5ea"
COL = {"orange": "#e07a2e", "violet": "#8a5bb5", "green": "#8fbf7f", "red": "#c0392b", "wood": "#b98a5a",
       "gold": "#d9b45a", "stone": "#d9d2c3", "brick": "#c9a27e", "tan": "#e6d3b0", "iron": "#6f6a66",
       "slate": "#8c949c", "sky": "#eaf1f5", "dark": "#3d3a36", "varnish": "#a8743a", "light": "#f6e08a",
       "keep": "#2f8a4e", "note": "#6a5f52", "canvas": "#5b6b4a", "face": "#d7b48c"}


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


def worker(g, x, y, s=1.0, hat="#6b4a2a", kind="cap"):
    # a palace worker: pawn-shaped, in a cap (hanger), a beret (restorer, painter) or a tall hat (gallery keeper)
    g.poly([(x - 6 * s, y), (x + 6 * s, y), (x + 3 * s, y - 11 * s), (x - 3 * s, y - 11 * s)], "#d8c8a8", INK, 1)
    g.circle(x, y - 15 * s, 4.8 * s, "#e9d9bb", INK, 1)
    if kind == "cap":
        g.rect(x - 5 * s, y - 21 * s, 10 * s, 3 * s, hat, INK, 0.8)
    elif kind == "beret":
        g.ellipse(x + 1.5 * s, y - 19.6 * s, 6.2 * s, 2.6 * s, hat, INK, 0.8)
    elif kind == "tall":
        g.rect(x - 4 * s, y - 28 * s, 8 * s, 8 * s, hat, INK, 0.8)
        g.rect(x - 6.5 * s, y - 20.5 * s, 13 * s, 1.8 * s, hat, INK, 0.8)


def portrait(g, x, y, w, h, bg=None):
    # a gilt-framed portrait, top-left corner (x, y), with a bust inside
    b = max(2.5, min(w, h) * 0.1)
    g.rect(x, y, w, h, COL["gold"], "#8a6a1a", 1.1)
    g.rect(x + b, y + b, w - 2 * b, h - 2 * b, bg or COL["canvas"], "#6a5a2a", 0.7)
    iw, ih = w - 2 * b, h - 2 * b
    cx = x + w / 2
    if ih > 10:
        g.ellipse(cx, y + b + ih * 0.36, iw * 0.15, ih * 0.15, COL["face"], "none", 0)
        g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f Z" % (cx - iw * 0.34, y + h - b, cx, y + b + ih * 0.42, cx + iw * 0.34, y + h - b),
               COL["face"], "none", 0)


def empty_frame(g, x, y, w, h):
    b = max(4.0, min(w, h) * 0.13)
    g.add('<path d="M%.1f,%.1f h%.1f v%.1f h%.1f Z M%.1f,%.1f v%.1f h%.1f v%.1f Z" fill="%s" stroke="#8a6a1a" stroke-width="1.1" fill-rule="evenodd"/>'
          % (x, y, w, h, -w, x + b, y + b, h - 2 * b, w - 2 * b, -(h - 2 * b), COL["gold"]))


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


def ground(g, x, y):
    g.line(x + 8, y + 121, x + 237, y + 121, INK, 1.4)


def crate(g, x, y, w, h):
    g.rect(x, y, w, h, COL["wood"], INK, 1)
    g.line(x, y, x + w, y + h, "#8a6a3a", 0.8)
    g.line(x + w, y, x, y + h, "#8a6a3a", 0.8)


def void_label(g, x, y, s):
    g.text(x, y, s, 9, COL["note"])


# ---------------------------------------------------------------- the ten ideas (each scene draws in a 245 x 135 box)
def s_frame1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 본 회랑 바닥")
    crate(g, x + 14, y + 95, 26, 26)
    worker(g, x + 98, y + 121)
    worker(g, x + 178, y + 121)
    empty_frame(g, x + 106, y + 58, 64, 52)
    g.line(x + 175, y + 46, x + 112, y + 46, COL["red"], 1.8, None, True)
    g.text(x + 180, y + 50, "나른다", 10, COL["red"], True)
    for i in range(3):
        g.line(x + 50 + i * 10, y + 86 + i * 3, x + 70 + i * 10, y + 86 + i * 3, COL["note"], 1)
    pawn(g, x + 132, y + 88, 1.0, "w", fallen=True)
    g.text(x + 14, y + 30, "액자 속으로 다이빙", 11, INK, True)
    ground(g, x, y)


def s_frame2(g, x, y):
    box(g, x, y, 245, 135, "테에 걸리면")
    worker(g, x + 60, y + 121)
    worker(g, x + 140, y + 121)
    empty_frame(g, x + 68, y + 58, 64, 52)
    pawn(g, x + 112, y + 121, 1.0, "b", fallen=True)
    star(g, x + 126, y + 104)
    g.text(x + 14, y + 30, "툭 — 1.2초 넘어짐", 11, COL["red"], True)
    pawn(g, x + 205, y + 121, 1.0, "w")
    g.line(x + 175, y + 100, x + 196, y + 100, INK, 1.4, None, True)
    g.text(x + 160, y + 52, "쌍 사이 틈으로", 9, COL["note"])
    g.text(x + 160, y + 64, "지나가도 된다", 9, COL["note"])
    ground(g, x, y)


def _gantry(g, x, y):
    g.line(x + 196, y + 121, x + 212, y + 22, "#6b4a2a", 2)
    g.line(x + 228, y + 121, x + 212, y + 22, "#6b4a2a", 2)
    g.circle(x + 212, y + 24, 4.5, "#ffffff", INK, 1)


def s_raise1(g, x, y):
    box(g, x, y, 245, 135, "엎어 둔 큰 초상화")
    _gantry(g, x, y)
    g.rect(x + 40, y + 114, 150, 7, COL["gold"], "#8a6a1a", 1)
    g.line(x + 42, y + 114, x + 210, y + 26, "#8a7a5a", 1)
    g.line(x + 215, y + 27, x + 232, y + 104, "#8a7a5a", 1)
    worker(g, x + 234, y + 121, 0.85)
    pawn(g, x + 90, y + 114, 0.9, "w")
    pawn(g, x + 132, y + 114, 0.9, "b")
    g.text(x + 14, y + 30, "누웠을 때는 바닥", 11, INK, True)
    g.text(x + 14, y + 46, "일꾼이 밧줄로 일으킨다", 9, COL["note"])
    ground(g, x, y)


def s_raise2(g, x, y):
    box(g, x, y, 245, 135, "밧줄을 당기면")
    _gantry(g, x, y)
    a = math.radians(34)
    px, py = x + 192, y + 121
    fx, fy = px - 150 * math.cos(a), py - 150 * math.sin(a)
    nx, ny = -math.sin(a) * 7, math.cos(a) * 7
    g.poly([(px, py), (fx, fy), (fx - nx, fy - ny), (px - nx, py - ny)], COL["gold"], "#8a6a1a", 1)
    g.line(fx, fy, x + 210, y + 26, "#8a7a5a", 1)
    g.line(x + 215, y + 27, x + 232, y + 104, "#8a7a5a", 1)
    worker(g, x + 234, y + 121, 0.85)
    crate(g, x + 14, y + 62, 30, 59)
    mx, my = px - 95 * math.cos(a), py - 95 * math.sin(a)
    pawn(g, mx, my - 7, 0.9, "w")
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (fx + 4, fy - 14, x + 52, y + 28, x + 34, y + 58), "none", COL["red"], 1.6, "4 3", True)
    pawn(g, x + 150, y + 121, 0.9, "b", fallen=True)
    g.text(x + 50, y + 92, "비탈 끝에서", 10, COL["red"], True)
    g.text(x + 50, y + 105, "궤짝 위로 점프", 10, COL["red"], True)
    ground(g, x, y)


def _wall_top(g, x, y, gap=True):
    g.rect(x + 8, y + 52, 229, 30, COL["brick"], INK, 1)
    if gap:
        g.rect(x + 98, y + 52, 50, 30, COL["sky"], "none", 0)
    g.text(x + 12, y + 44, "벽 속 하인 계단", 9, COL["note"])
    g.text(x + 12, y + 128, "회랑", 9, COL["note"])


def s_rev1(g, x, y):
    box(g, x, y, 245, 135, "위에서 본 초상화 문")
    _wall_top(g, x, y)
    c = (x + 123, y + 67)
    a = math.radians(28)
    dx, dy = 25 * math.cos(a), 25 * math.sin(a)
    g.line(c[0] - dx, c[1] - dy, c[0] + dx, c[1] + dy, COL["gold"], 5)
    g.circle(c[0], c[1], 2.5, INK, INK, 1)
    g.path("M%.1f,%.1f A30,30 0 0 1 %.1f,%.1f" % (c[0] - 22, c[1] + 26, c[0] + 26, c[1] + 22), "none", COL["red"], 1.8, None, True)
    for i, t in enumerate("wbw"):
        pawn(g, x + 104 + i * 18, y + 112, 0.75, t)
    g.text(x + 160, y + 104, "밀면 반 바퀴", 10, COL["red"], True)
    g.text(x + 160, y + 117, "— 두세 명씩", 10, COL["red"], True)


def s_rev2(g, x, y):
    box(g, x, y, 245, 135, "하인이 안에서 밀고 나오면")
    _wall_top(g, x, y)
    c = (x + 123, y + 67)
    a = math.radians(-28)
    dx, dy = 25 * math.cos(a), 25 * math.sin(a)
    g.line(c[0] - dx, c[1] - dy, c[0] + dx, c[1] + dy, COL["gold"], 5)
    g.circle(c[0], c[1], 2.5, INK, INK, 1)
    worker(g, x + 150, y + 48, 0.8, "#ffffff")
    g.path("M%.1f,%.1f A30,30 0 0 0 %.1f,%.1f" % (c[0] + 26, c[1] - 22, c[0] - 22, c[1] + 26), "none", COL["red"], 1.8, None, True)
    pawn(g, x + 80, y + 116, 0.85, "b", fallen=True)
    star(g, x + 96, y + 100)
    g.text(x + 150, y + 104, "거꾸로 돌아", 10, COL["red"], True)
    g.text(x + 150, y + 117, "회랑으로 되밀림", 10, COL["red"], True)


def _stairs(g, x, y):
    pts = [(x + 8, y + 121)]
    for i in range(9):
        sx, sy = x + 8 + i * 25, y + 121 - i * 9
        pts += [(sx + 25, sy), (sx + 25, sy - 9)]
    pts += [(x + 237, y + 121 - 9 * 9), (x + 237, y + 130), (x + 8, y + 130)]
    g.poly(pts[:-1] + [(x + 237, y + 130)], COL["stone"], INK, 1)
    g.rect(x + 8, y + 18, 229, 112, "none", "none", 0)


def _step(y, dx):
    # the floor height of the servant stair at dx from the scene's left edge
    return y + 121 - 9 * int(max(0, dx - 8) // 25)


def _beam(g, x, y, bx, on=False, eye=False):
    g.rect(bx - 7, y + 18, 14, 104, COL["red"] if eye else COL["light"], "none", 0, 0, 0.45 if not eye else 0.35)
    g.circle(bx - 3, y + 24, 2.2, COL["dark"], INK, 0.6)
    g.circle(bx + 3, y + 24, 2.2, COL["dark"], INK, 0.6)
    if eye:
        g.ellipse(bx, y + 24, 7, 3.6, "#ffffff", INK, 0.9)
        g.circle(bx + 1, y + 24, 1.8, INK, INK, 0.5)


def s_eye1(g, x, y):
    box(g, x, y, 245, 135, "벽 속 하인 계단 (옆)")
    _stairs(g, x, y)
    for bx in (x + 70, x + 135, x + 200):
        _beam(g, x, y, bx)
    pawn(g, x + 100, _step(y, 100), 0.85, "w")
    pawn(g, x + 172, _step(y, 172), 0.85, "b")
    g.text(x + 14, y + 40, "초상화의 눈구멍으로", 9, INK, True)
    g.text(x + 14, y + 52, "들어오는 빛 줄기", 9, INK, True)


def s_eye2(g, x, y):
    box(g, x, y, 245, 135, "회랑지기가 눈을 대면")
    _stairs(g, x, y)
    _beam(g, x, y, x + 70, eye=True)
    _beam(g, x, y, x + 135, eye=True)
    _beam(g, x, y, x + 200)
    pawn(g, x + 72, _step(y, 72), 0.85, "w")
    pawn(g, x + 138, _step(y, 138), 0.85, "b")
    for i in range(3):
        g.line(x + 116, _step(y, 138) - 14 + i * 5, x + 128, _step(y, 138) - 14 + i * 5, COL["red"], 1)
    g.text(x + 152, _step(y, 138) - 12, "!", 14, COL["red"], True, "middle")
    g.text(x + 14, y + 38, "움직이면 들킨다 → 계단 아래로(약 6초)", 9, COL["red"], True)
    g.text(x + 14, y + 56, "멈춰 있으면 괜찮다", 9, COL["keep"], True)


def _plank_seesaw(g, x, y, ang):
    cx, cy = x + 122, y + 80
    a = math.radians(ang)
    dx, dy = 104 * math.cos(a), 104 * math.sin(a)
    g.line(cx - dx, cy - dy, cx + dx, cy + dy, COL["wood"], 6)
    g.poly([(cx, cy + 3), (cx - 9, cy + 18), (cx + 9, cy + 18)], "#8a6a3a", INK, 1)
    g.line(cx - 5, cy + 18, cx - 5, y + 130, "#8a6a3a", 1.4)
    g.line(cx + 5, cy + 18, cx + 5, y + 130, "#8a6a3a", 1.4)
    g.rect(x + 8, y + 76, 10, 54, COL["brick"], INK, 1)
    g.rect(x + 227, y + 76, 10, 54, COL["brick"], INK, 1)
    return cx, cy, a


def s_see1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 본 비계 다리 (난간 없음)")
    cx, cy, a = _plank_seesaw(g, x, y, 6)
    wx = cx + 70 * math.cos(a)
    worker(g, wx, cy + 70 * math.sin(a) - 3, 0.85, "#7a3b5a", "beret")
    g.rect(wx + 6, cy + 70 * math.sin(a) - 12, 5, 7, "#4f7bb5", INK, 0.6)
    g.line(wx - 4, y + 44, wx + 26, y + 44, COL["red"], 1.4, None, True)
    g.line(wx - 4, y + 44, wx - 34, y + 44, COL["red"], 1.4, None, True)
    g.text(wx - 52, y + 36, "물감통 들고 오간다", 9, COL["red"], True)
    pawn(g, cx - 60 * math.cos(a), cy - 60 * math.sin(a) - 3, 0.85, "w")
    void_label(g, x + 24, y + 124, "9.5 m 아래 회랑 바닥")


def s_see2(g, x, y):
    box(g, x, y, 245, 135, "한쪽에 몰리면")
    cx, cy, a = _plank_seesaw(g, x, y, -16)
    for d in (-92, -76):
        pawn(g, cx + d * math.cos(a), cy + d * math.sin(a) - 3, 1.15, "b")
    pawn(g, cx + 62 * math.cos(a), cy + 62 * math.sin(a) + 20, 0.85, "w", fallen=True)
    g.line(cx + 62 * math.cos(a), cy + 62 * math.sin(a) + 4, cx + 62 * math.cos(a) + 2, y + 114, COL["red"], 1.4, "3 2", True)
    g.text(x + 120, y + 30, "무거운 기물이 끝에 서면", 9, COL["red"], True)
    g.text(x + 120, y + 42, "확 기울어 미끄러진다", 9, COL["red"], True)


def _beam_boards(g, x, y, gaps):
    g.rect(x + 8, y + 92, 229, 8, COL["iron"], INK, 1)
    for i in range(8):
        if i in gaps:
            continue
        g.rect(x + 12 + i * 28, y + 86, 26, 6, COL["wood"], INK, 0.8)


def s_plank1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 본 들보 위 발판")
    _beam_boards(g, x, y, (4, 5))
    worker(g, x + 172, y + 86, 0.85)
    worker(g, x + 208, y + 86, 0.85)
    g.rect(x + 160, y + 58, 60, 5, COL["wood"], INK, 0.8)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 190, y + 54, x + 150, y + 30, x + 128, y + 80), "none", COL["red"], 1.6, "4 3", True)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 92, y + 72, x + 120, y + 40, x + 168, y + 70), "none", INK, 1.2, "3 3", True)
    pawn(g, x + 86, y + 86, 0.85, "w")
    g.text(x + 14, y + 30, "뒤의 판을 들어 앞에 깐다", 10, COL["red"], True)
    g.text(x + 14, y + 44, "— 틈이 옮겨 다닌다", 10, COL["red"], True)
    void_label(g, x + 14, y + 122, "14 m 아래 회랑 바닥")


def s_plank2(g, x, y):
    box(g, x, y, 245, 135, "들리는 판 위에 서 있으면")
    _beam_boards(g, x, y, (3,))
    worker(g, x + 130, y + 86, 0.85)
    g.line(x + 98, y + 88, x + 124, y + 68, COL["wood"], 5)
    pawn(g, x + 100, y + 112, 0.85, "b", fallen=True)
    g.line(x + 104, y + 82, x + 104, y + 104, COL["red"], 1.4, "3 2", True)
    g.text(x + 14, y + 30, "판째 들려 떨어진다", 10, COL["red"], True)
    g.text(x + 14, y + 44, "틈 점프 1.5 ~ 2.5 m", 10, INK, True)


def _mesh(g, x0, y0, w, h):
    g.rect(x0, y0, w, h, "none", COL["orange"], 1.6)
    for i in range(1, int(w // 8)):
        g.line(x0 + i * 8, y0, x0 + i * 8, y0 + h, COL["orange"], 0.6)
    for j in range(1, int(h // 8)):
        g.line(x0, y0 + j * 8, x0 + w, y0 + j * 8, COL["orange"], 0.6)


def s_rack1(g, x, y):
    box(g, x, y, 245, 135, "위에서 본 그림 창고 (벽 속)")
    g.rect(x + 8, y + 72, 229, 40, COL["stone"], INK, 1)
    g.text(x + 12, y + 126, "통로 (폭 4 m)", 9, COL["note"])
    for i, out in enumerate((0, 1, 0, 1, 0)):
        rx = x + 84 + i * 30
        yy = y + 24 if not out else y + 52
        g.rect(rx, yy, 5, 50, COL["orange"], INK, 0.8)
        g.line(rx + 2.5, y + 20, rx + 2.5, y + 112, "#9a8f80", 0.6, "2 2")
        if out:
            g.line(rx + 14, y + 40, rx + 14, y + 62, COL["red"], 1.4, None, True)
    worker(g, x + 225, y + 66, 0.8)
    g.text(x + 12, y + 30, "철망판이", 9, INK, True)
    g.text(x + 12, y + 42, "통로로 나왔다", 9, INK, True)
    g.text(x + 12, y + 54, "들어간다", 9, INK, True)


def s_rack2(g, x, y):
    box(g, x, y, 245, 135, "옆에서 본 철망 — 실려 가며 오른다")
    g.rect(x + 175, y + 40, 62, 8, COL["stone"], INK, 1)
    g.text(x + 180, y + 36, "14 m 단", 9, INK, True)
    _mesh(g, x + 90, y + 30, 72, 91)
    portrait(g, x + 100, y + 70, 20, 26)
    pawn(g, x + 140, y + 74, 0.85, "w")
    g.line(x + 120, y + 26, x + 160, y + 26, COL["red"], 1.6, None, True)
    worker(g, x + 50, y + 121, 0.85)
    g.line(x + 56, y + 104, x + 90, y + 100, INK, 1.2)
    g.text(x + 14, y + 34, "창고지기가 민다", 9, COL["red"], True)
    g.text(x + 14, y + 64, "틈에 끼면", 9, COL["note"])
    g.text(x + 14, y + 76, "밀려 나온다", 9, COL["note"])
    ground(g, x, y)


def _hung(g, x0, y0, chain, top):
    g.line(x0 + 8, y0, x0 + 8, y0 + chain, "#7a7064", 1, "2 2")
    g.line(x0 + 36, y0, x0 + 36, y0 + chain, "#7a7064", 1, "2 2")
    portrait(g, x0, y0 + chain, 44, 52)


def s_top1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 본 들보 — 그림이 올라와 있을 때")
    g.rect(x + 8, y + 42, 70, 7, COL["iron"], INK, 1)
    g.rect(x + 166, y + 42, 71, 7, COL["iron"], INK, 1)
    _hung(g, x + 78, y + 20, 22, True)
    _hung(g, x + 122, y + 20, 22, True)
    pawn(g, x + 100, y + 42, 0.85, "w")
    g.text(x + 14, y + 72, "액자 윗변을", 10, INK, True)
    g.text(x + 14, y + 86, "밟고 건넌다", 10, INK, True)
    void_label(g, x + 180, y + 122, "14 m 아래")


def s_top2(g, x, y):
    box(g, x, y, 245, 135, "일꾼이 그림을 내리면")
    g.rect(x + 8, y + 42, 70, 7, COL["iron"], INK, 1)
    g.rect(x + 166, y + 42, 71, 7, COL["iron"], INK, 1)
    _hung(g, x + 78, y + 20, 60, False)
    _hung(g, x + 122, y + 20, 22, True)
    pawn(g, x + 96, y + 68, 0.85, "b", fallen=True)
    g.line(x + 96, y + 48, x + 96, y + 62, COL["red"], 1.4, "3 2", True)
    g.text(x + 176, y + 70, "틈이 열린다", 10, COL["red"], True)
    worker(g, x + 220, y + 42, 0.8)


def s_lift1(g, x, y):
    box(g, x, y, 245, 135, "벽 속 승강로")
    g.rect(x + 80, y + 18, 80, 112, "#efe7d6", INK, 1)
    g.circle(x + 120, y + 24, 5, "#ffffff", INK, 1)
    g.line(x + 98, y + 24, x + 98, y + 96, "#8a7a5a", 1)
    g.line(x + 142, y + 24, x + 142, y + 40, "#8a7a5a", 1)
    g.rect(x + 134, y + 40, 16, 22, COL["dark"], INK, 1)
    g.rect(x + 86, y + 96, 50, 24, COL["violet"], INK, 1, 0, 0.75)
    for i, t in enumerate("wbw"):
        pawn(g, x + 96 + i * 15, y + 96, 0.7, t)
    portrait(g, x + 122, y + 76, 12, 18)
    g.text(x + 168, y + 60, "추가 내려가면", 9, INK)
    g.text(x + 168, y + 72, "바구니가 오른다", 9, INK)
    g.text(x + 14, y + 34, "다 차면", 10, COL["violet"], True)
    g.text(x + 14, y + 48, "떠난다", 10, COL["violet"], True)
    g.text(x + 14, y + 62, "(약 12초마다)", 9, COL["violet"])


def s_lift2(g, x, y):
    box(g, x, y, 245, 135, "위층에서")
    g.rect(x + 80, y + 18, 80, 112, "#efe7d6", INK, 1)
    g.rect(x + 160, y + 44, 77, 8, COL["stone"], INK, 1)
    g.text(x + 168, y + 66, "18.5 m 단", 9, INK, True)
    g.rect(x + 86, y + 20, 50, 24, COL["violet"], INK, 1, 0, 0.75)
    pawn(g, x + 172, y + 44, 0.8, "w")
    pawn(g, x + 190, y + 44, 0.8, "b")
    for i, t in enumerate("bwb"):
        pawn(g, x + 30 + i * 16, y + 121, 0.75, t)
    g.text(x + 14, y + 88, "다음 바구니를", 9, COL["note"])
    g.text(x + 14, y + 100, "기다리는 무리", 9, COL["note"])
    g.text(x + 168, y + 92, "같이 탄 사람끼리", 9, COL["violet"], True)
    g.text(x + 168, y + 104, "한 덩어리", 9, COL["violet"], True)
    g.line(x + 8, y + 121, x + 80, y + 121, INK, 1.4)


def _louvers(g, x, y, front):
    g.rect(x + 8, y + 18, 229, 12, "#cfe3ee", "#7a8a96", 1)
    for i in range(1, 8):
        g.line(x + 8 + i * 29, y + 18, x + 8 + i * 29, y + 30, "#7a8a96", 1)
    g.text(x + 12, y + 42, "천창", 9, COL["note"])
    for i in range(13):
        cx = x + 24 + i * 15
        # flat (0) when the wave has reached it, standing (90) ahead of the wave
        ang = 0 if cx <= front else (90 if cx > front + 30 else 90 * (cx - front) / 30)
        a = math.radians(ang)
        dx, dy = 6.5 * math.cos(a), 6.5 * math.sin(a)
        g.line(cx - dx, y + 86 - dy, cx + dx, y + 86 + dy, COL["slate"], 3.2)
    g.circle(x + 228, y + 76, 9, "#ffffff", INK, 1)
    for k in range(4):
        a = k * math.pi / 4
        g.line(x + 228 - 9 * math.cos(a), y + 76 - 9 * math.sin(a), x + 228 + 9 * math.cos(a), y + 76 + 9 * math.sin(a), INK, 0.8)


def s_louv1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 본 천창 통로 — 바닥이 덧살")
    _louvers(g, x, y, x + 120)
    pawn(g, x + 92, y + 83, 0.85, "w")
    pawn(g, x + 70, y + 83, 0.85, "b")
    g.line(x + 104, y + 98, x + 150, y + 98, COL["red"], 1.6, None, True)
    g.text(x + 14, y + 114, "누운 살이 물결처럼 — 초당 2 m", 9, COL["red"], True)
    worker(g, x + 228, y + 60, 0.7, "#ffffff")
    void_label(g, x + 14, y + 128, "18.5 m 아래 회랑")


def s_louv2(g, x, y):
    box(g, x, y, 245, 135, "앞질러 달리면")
    _louvers(g, x, y, x + 80)
    pawn(g, x + 70, y + 83, 0.85, "w")
    pawn(g, x + 132, y + 108, 0.85, "b", fallen=True)
    g.line(x + 130, y + 80, x + 131, y + 100, COL["red"], 1.4, "3 2", True)
    g.text(x + 14, y + 56, "앞 살이 아직 서 있다", 10, COL["red"], True)
    g.text(x + 14, y + 112, "누구나 같은 빠르기", 9, COL["keep"], True)


IDEAS = [
    {"code": "가", "name": "빈 액자 나르기", "beat": "① 회랑 바닥", "line": "거는 일꾼 둘이 금빛 빈 액자(폭 4 m)를 세워 들고 궤짝 사이를 가로질러 벽으로 나른다. 여러 쌍이 엇갈려 지나간다.",
     "who": "거는 일꾼 둘 — 액자 양쪽을 들고 걷는다", "act": "액자 구멍으로 다이빙해 통과 · 쌍 사이 틈 기다리기", "scenes": (s_frame1, s_frame2),
     "risk": "'움직이는 것이 길을 가로지른다'의 갈래 — 구멍을 뚫고 지나가는 것이 다르다. 출발 직후의 몸풀기로."},
    {"code": "나", "name": "세워지는 큰 초상화", "beat": "① 회랑 바닥", "line": "엎어 둔 큰 초상화(8 × 6 m)를 일꾼들이 도르래 밧줄로 일으켜 세운다. 누웠을 때는 바닥, 일어서면 비탈, 다 서면 벽이다.",
     "who": "거는 일꾼 — 밧줄을 당기고 푼다", "act": "비탈을 달려 올라 궤짝 위로 점프 · 너무 서면 미끄러짐", "scenes": (s_raise1, s_raise2),
     "risk": "움직이는 비탈은 손계산이 어렵다 — 회색 상자에서 먼저 볼 것. 가와 같은 자리 — 둘 중 하나."},
    {"code": "다", "name": "빙글 도는 초상화 문", "beat": "①→② 초상화 문", "line": "동쪽 벽의 초상화 한 점이 가운데 축으로 도는 숨은 문이다. 밀면 반 바퀴 돌아 두세 명씩 벽 속으로 들어간다. 그림을 든 하인이 안에서 밀고 나오면 거꾸로 돈다.",
     "who": "폰들이 민다 · 하인이 안에서 밀고 나온다(약 10초마다)", "act": "같이 밀기 · 문 칸 자리싸움 · 되밀리기 전에 들어가기", "scenes": (s_rev1, s_rev2),
     "risk": "폭 20 m 회랑이 문 하나로 모인다(앞쪽의 부딪치는 자리). 밀어 여는 문은 작전실(후반)에도 있다 — 여기는 도는 문이고 거꾸로도 돈다."},
    {"code": "라", "name": "눈구멍의 회랑지기", "beat": "② 동쪽 벽 속", "line": "하인 계단의 빛은 회랑 쪽 초상화의 눈구멍으로 들어오는 것뿐이다. 회랑지기가 그림 앞에서 눈구멍에 눈을 대면, 그 빛 줄기 안에서 움직이는 폰이 들킨다.",
     "who": "회랑지기 — 등불을 들고 회랑을 돌며 들여다본다", "act": "눈이 비치면 멈추기(얼음) · 꺼진 사이에 계단 오르기", "scenes": (s_eye1, s_eye2),
     "risk": "멈추기는 열 구간 어디에도 주된 동작으로 없다. 들키면 하인이 계단 아래로 데려다 놓는다(약 6초). 천문대(숨기) · 금고실(레이저 경비원)과는 '보일 때 멈춘다'가 다르다."},
    {"code": "마", "name": "물감통 시소 비계", "beat": "③ 비계 다리", "line": "비계 다리는 가운데 받침 하나에 걸친 긴 판자다. 복원가가 물감통을 들고 이쪽저쪽 일하러 오가면 판자가 그쪽으로 기운다. 올라선 기물의 무게도 보탠다.",
     "who": "복원가 — 물감통 둘을 들고 판자 위를 오간다", "act": "균형 잡으며 건너기 · 기울 때 버티기 · 무게로 상대 쪽을 들어 올리기", "scenes": (s_see1, s_see2),
     "risk": "난간 없는 9.5 m — 밀리면 떨어진다(③ 앞 체크포인트, 약 6초). 금고실(후반)의 저울판과 '무게'가 겹친다 — 여기는 판 하나가 시소로 기운다."},
    {"code": "바", "name": "옮겨 까는 발판", "beat": "⑤ 액자 들보 (③에도)", "line": "들보 위에 깐 발판을 거는 일꾼 둘이 일하는 자리를 따라 옮긴다 — 뒤의 판을 들어 앞에 깐다. 틈이 열렸다 닫히며 들보를 오간다.",
     "who": "거는 일꾼 둘 — 판을 들어 옮긴다", "act": "틈 점프(1.5 ~ 2.5 m) · 들리는 판에서 제때 뛰어내리기", "scenes": (s_plank1, s_plank2),
     "risk": "점프는 대계단(같은 중반 칸)의 주된 동작이다 — 여기는 사람이 판을 옮겨 틈이 움직인다. 들리는 판 위에 있으면 14 m 아래로."},
    {"code": "사", "name": "그림 걸이 철망", "beat": "④ 서쪽 벽 속", "line": "서쪽 벽 속은 그림 창고다. 그림을 건 큰 철망판이 천장 레일에 매달려 있고, 창고지기가 꺼냈다 밀어 넣는다. 그 철망을 타고 14 m로 오른다.",
     "who": "창고지기 — 철망판을 당기고 민다", "act": "움직이는 철망 오르기(3.5 m) · 실려 가기 · 닫히는 틈 빠져나가기", "scenes": (s_rack1, s_rack2),
     "risk": "벽타기는 시계탑(같은 중반 칸)의 주된 동작이다 — 여기는 한 번, 움직이는 철망 위에서. 철망 사이에 끼면 밀려 나온다(누르지 않는다)."},
    {"code": "아", "name": "오르내리는 액자 윗변", "beat": "⑤ 액자 들보", "line": "들보 밑에 큰 초상화들이 사슬로 걸려 있다. 일꾼들이 높이를 맞추느라 그림을 올렸다 내리면, 액자 윗변이 들보의 끊긴 틈을 메운다.",
     "who": "거는 일꾼 — 들보 끝의 권양기를 돌린다", "act": "좁은 액자 윗변 밟기(균형) · 박자 맞춰 건너기", "scenes": (s_top1, s_top2),
     "risk": "대계단의 '떠 있는 발판'의 갈래다. 바와 같은 자리 — 둘 중 하나."},
    {"code": "자", "name": "그림 올리는 승강 바구니", "beat": "동쪽 벽 위층", "line": "벽 속 승강로에서 하인들이 그림을 실은 바구니를 위층으로 올린다. 다 차면 떠나고(약 12초마다), 추가 내려가며 바구니가 오른다.",
     "who": "하인 — 줄을 당겨 바구니를 올린다", "act": "같이 타기 · 자리싸움 · 다음 바구니 기다리기", "scenes": (s_lift1, s_lift2),
     "risk": "같이 타는 탈것은 무리를 덩어리로 묶지만 평균 격차는 못 줄인다. 시계탑의 추 · 대연회장의 은 뚜껑 승강기를 닮았다 — 쉬는 사다리로 둬도 된다."},
    {"code": "차", "name": "빛 가림 덧살", "beat": "⑥ 천창 통로", "line": "공개식 앞에 회랑을 어둡게 하려고 하인이 손잡이를 돌려 천창 아래 덧살을 차례로 뒤집는다. 통로 바닥이 그 덧살이라 누운 살이 물결처럼 앞으로 간다.",
     "who": "하인 — 통로 끝에서 손잡이를 돌린다", "act": "누운 살을 따라 걷기 · 앞질러 달리면 앞 살이 아직 서 있다", "scenes": (s_louv1, s_louv2),
     "risk": "물결이 초당 2 m라 누구나 같은 빠르기 — 선두의 앞섬이 얼어붙는다. 천문대의 접히는 변광성과 '뒤집히는 판'이 닮았다 — 여기는 줄지어 물결로."},
]
RECOMMENDED = ("가", "다", "라", "마", "사", "바", "차")

CLASH = [
    ("앞 · ①→② 빙글 도는 초상화 문", "폭 20 m 회랑이 문 하나로 모이고, 한 번 돌 때 두세 명만 들어간다",
     "문 칸에서 상대를 잡아 끌어내린다 · 거꾸로 밀어 안에 있던 사람을 되돌린다", "미는 사람도 같은 문 칸에 있다 — 하인이 밀고 나오면 같이 되밀린다", "약 5초(다음 바퀴)"),
    ("가운데 · ③ 물감통 시소 비계", "기우는 판 앞에서 건널 때를 기다린다 · 한쪽에 몰리면 더 기운다",
     "무거운 기물이 끝에 서서 판을 기울이면 상대가 미끄러져 떨어진다(9.5 m)", "기울인 쪽도 끝에 서 있다 — 거꾸로 기울면 먼저 떨어진다", "약 6초"),
    ("가운데 · ⑤ 들보 발판의 틈", "판이 놓이기를 틈 앞에서 기다린다(한두 명 폭)",
     "틈으로 밀면 14 m 아래로 떨어진다", "틈 앞의 판도 일꾼이 곧 들어 간다", "약 6초"),
    ("뒤 · ⑦ 그림방 고르는 자리", "칸마다 누가 먼저 그림을 뚫을지 버틴다(폭 12 m · 깊이 2.5 m)",
     "안 가 본 그림에 상대를 밀어 넣는다 — 틀리면 그 사람만 미끄럼판으로", "칸이 얕아 미는 사람도 같이 밀려 들어간다", "약 7초"),
]


# ---------------------------------------------------------------- sheet 1: ideas
def plan_map(g, x0, y0, scale=1.85):
    d = json.load(open(OPTIONS, encoding="utf-8"))
    opt = [o for o in d["options"] if o.get("recommended")][0]
    X = lambda px: x0 + (px + 15) * scale
    Z = lambda pz: y0 + (152 - pz) * scale
    g.rect(X(-15), Z(152), 30 * scale, 152 * scale, "#efe7d6", "#8a6a4a", 1.5)
    fills = {"stone": COL["stone"], "brick": COL["brick"], "gold": COL["gold"], "tan": COL["tan"], "dark": COL["dark"],
             "wood": COL["wood"], "iron": COL["iron"], "slate": COL["slate"]}
    for t in opt["things"]:
        f = fills.get(t.get("fill"))
        if not f:
            continue
        op = t.get("opacity", 1.0)
        if "rect" in t:
            a, b, c, e = t["rect"]
            g.rect(X(a), Z(e), (b - a) * scale, (e - c) * scale, f, "#6b4a2a", 0.6, 0, op)
        elif "poly" in t:
            g.poly([(X(p[0]), Z(p[1])) for p in t["poly"]], f, "#6b4a2a", 0.6, op)
    pts = opt["way"]
    g.path("M" + " L".join("%.1f,%.1f" % (X(p[0]), Z(p[2])) for p in pts), "none", COL["red"], 2.0)
    for n, (i, _name) in enumerate(opt["beats"]):
        p = pts[i]
        g.circle(X(p[0]), Z(p[2]), 7.5, "#ffffff", COL["red"], 1.4)
        g.text(X(p[0]), Z(p[2]) + 3.5, "①②③④⑤⑥⑦"[n], 9, COL["red"], True, "middle")
    g.text(X(0), Z(0) + 14, "입구", 10, INK, False, "middle")
    g.text(X(0), Z(152) - 6, "출구", 10, INK, False, "middle")
    for z, lab in ((77, "비계 다리 9.5 m"), (107, "액자 들보 14 m"), (131, "천창 통로 18.5 m"), (46.5, "초상화 문"),
                   (144, "끝 발코니")):
        g.text(X(15) + 6, Z(z) + 3, lab, 9, COL["note"])
    g.line(X(-15), Z(-12), X(-15) + 10 * scale, Z(-12), INK, 2)
    g.text(X(-15) + 10 * scale + 4, Z(-12) + 4, "10 m", 9, INK)


def clash_panel(g, x, y, w, h):
    g.rect(x, y, w, h, "#ffffff", "#9a8f80", 1, 8)
    g.text(x + 14, y + 26, "두 팀이 부딪치는 자리 (권하는 짝으로)", 17, INK, True)
    cols = [("지점", 14, 15), ("왜 뭉치나", 190, 21), ("밀거나 잡으면", 435, 21), ("민 사람의 위험", 680, 19), ("밀려난 값", 905, 10)]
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
    g.lines(x + 14, yy + 4, "넷, 앞 · 가운데 · 뒤에 고루. 미는 사람도 같은 위험한 자리에 서고, 밀려나도 5 ~ 7초다. "
            "테스트 지표: 6 대 6에서 그림방 한 칸에 밀어 넣기가 한 번 넘게 일어나는가.", 90, 11, COL["note"])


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
        g.text(cur + seg / 2, by + bh + (16 if i % 2 == 0 else 28), "%d m · %d초" % (round(dist), round(run + extra)), 9, COL["note"], False, "middle")
        if device:
            g.text(cur + seg / 2, by + bh + (40 if i % 2 == 0 else 52), device, 9, "#8a3a12", False, "middle")
        cur += seg
    g.rect(cur, by, ROOM_ALONE * px, bh, "none", COL["red"], 1.4, 0, 1, "4 3")
    g.text(cur + ROOM_ALONE * px / 2, by + 21, "+%.1f" % ROOM_ALONE, 10, COL["red"], True, "middle")
    for t, lab, col in ((SOLO, "보통 한 명 %d초" % round(SOLO), INK), (SOLO * CROWD, "열두 명 ×1.12 → %d초" % round(SOLO * CROWD), "#2f6f4e")):
        g.line(bx + t * px, by - 8, bx + t * px, by + bh + 58, col, 1.6, "2 2")
        g.text(bx + t * px + (4 if t > SOLO else -4), by + bh + 72, lab, 11, col, True, "start" if t > SOLO else "end")
    g.text(x, by + bh + 96, "길 %d m를 초당 %.1f m로 %d초 + 장치 몫(주황) %d초. 빨간 점선은 선두 혼자 그림방에서 평균 잃는 %.1f초(구간의 %d %%)로, 보통 한 명의 합에는 넣지 않는다. 그림방의 칸 사이 지그재그(약 %d초)는 ⑦에 넣었다."
           % (round(DIST), RUN, round(DIST / RUN), round(SOLO - DIST / RUN), ROOM_ALONE, round(100 * ROOM_ALONE / SECTION), ROOM_ZIG), 11, COL["note"])


def sheet_ideas(path):
    W, cw, ch, gap = 1600, 505, 352, 12
    rows = (len(IDEAS) + 2) // 3
    top = 470
    H = top + rows * (ch + 14) + 235
    g = Svg(W, H)
    g.text(30, 40, "2-2 왕실 초상화 회랑 (구조 A 그림 뒤의 길) — 장치 아이디어 열 가지", 24, INK, True)
    g.text(30, 64, "제안 스케치 · 설계를 그린 것이지 게임 화면이 아니다 · 숫자는 손계산 · 사람이 달려 본 적 없음 · 흰 폰 = 백 팀, 검은 폰 = 흑 팀, 모자 쓴 폰 = 궁의 일꾼 · 장면 그림은 크기를 맞추지 않았다", 12, COL["note"])
    plan_map(g, 34, 92, 1.85)
    tx = 225
    g.text(tx, 104, "비트 자리마다 들어갈 수 있는 아이디어 (오늘은 새 왕의 초상화를 거는 날)", 15, INK, True)
    rows_t = [("① 회랑 바닥 (궤짝 사이, 땅)", "가 빈 액자 나르기 · 나 세워지는 큰 초상화"),
              ("①→② 동쪽 벽의 초상화 문", "다 빙글 도는 초상화 문"),
              ("② 동쪽 벽 속 하인 계단 (0 → 9.5 m)", "라 눈구멍의 회랑지기"),
              ("③ 비계 다리 (9.5 m, 난간 없음)", "마 물감통 시소 비계 · 바 옮겨 까는 발판"),
              ("④ 서쪽 벽 속 그림 창고 (9.5 → 14 m)", "사 그림 걸이 철망"),
              ("⑤ 액자 들보 (14 m)", "바 옮겨 까는 발판 · 아 오르내리는 액자 윗변"),
              ("동쪽 벽 위층 (14 → 18.5 m)", "사다리 한 번(쉬는 자리) · 자 그림 올리는 승강 바구니"),
              ("⑥ 천창 통로 (18.5 m)", "차 빛 가림 덧살 · 또는 따라붙는 구간 후보 B"),
              ("⑦ 끝 발코니 → 그림방 다섯 칸 (18.5 m)", "따라붙는 구간 후보 A (다음 그림)")]
    for i, (a, b) in enumerate(rows_t):
        yy = 132 + i * 26
        g.rect(tx, yy - 17, 1345, 24, "#f3ecdc" if i % 2 == 0 else PAPER, "none", 0)
        g.text(tx + 8, yy, a, 13, INK, True)
        g.text(tx + 360, yy, b, 13)
    g.text(tx, 382, "권하는 짝: ① 가 · 초상화 문 다 · ② 라 · ③ 마 · ④ 사 · ⑤ 바 · 동쪽 위층은 사다리(쉼) · ⑥ 차 · ⑦ 따라붙는 구간 A", 13, "#8a3a12", True)
    g.text(tx, 402, "다이빙 → 밀기 → 멈추기 → 균형 → 움직이는 철망 오르기 → 점프 → 물결 따라 걷기 → 그림 뚫고 지나가기로 매번 바뀐다. 주된 동작은 '밀기 · 멈추기 · 균형' — "
           "같은 중반 칸의 대계단(피하기 · 점프) · 시계탑(벽타기) · 대연회장(타기)과 갈린다.", 12, INK)
    g.text(tx, 424, "생각했다가 뺀 것: 사다리 든 일꾼이 돌아서며 휘두르기(정원의 회전 막대) · 내려오는 하인 행렬(대연회장의 웨이터 행렬) · 덮개 천 걷기(흔들리는 천 · 대연회장의 막)", 11, COL["note"])
    g.text(tx, 442, "· 굴러오는 그림 궤짝(대계단의 석상) · 물감통 진자(대계단의 진자) · 바니시가 젖은 바닥 미끄러짐(미끄러짐은 지금 게임에 없다 — 대신 '붙는 판'으로 따라붙는 후보 B)", 11, COL["note"])
    for i, idea in enumerate(IDEAS):
        cx = 30 + (i % 3) * (cw + gap)
        cy = top + (i // 3) * (ch + 14)
        rec = idea["code"] in RECOMMENDED
        g.rect(cx, cy, cw, ch, "#fffaf0" if rec else "#ffffff", "#c9a23f" if rec else "#9a8f80", 2 if rec else 1, 8)
        g.text(cx + 14, cy + 26, "%s  %s%s" % (idea["code"], idea["name"], "  (권함)" if rec else ""), 17, INK, True)
        g.text(cx + cw - 14, cy + 26, idea["beat"], 12, COL["red"], True, "end")
        g.lines(cx + 14, cy + 46, idea["line"], 44, 11, "#4a4036")
        s1, s2 = idea["scenes"]
        s1(g, cx + 6, cy + 94)
        s2(g, cx + 254, cy + 94)
        yy = cy + 248
        for lab, key in (("누가 하나", "who"), ("폰이 하는 것", "act"), ("걸리는 점", "risk")):
            g.text(cx + 14, yy, lab, 11, "#8a3a12" if lab == "걸리는 점" else "#2f6f4e", True)
            yy = g.lines(cx + 96, yy, idea[key], 37, 11) + 3
    last = len(IDEAS) % 3
    if last:
        px0 = 30 + last * (cw + gap)
        clash_panel(g, px0, top + (rows - 1) * (ch + 14), W - 30 - px0 + 1, ch)
    time_strip(g, 30, top + rows * (ch + 14) + 30, W - 60)
    g.save(path)


# ---------------------------------------------------------------- sheet 2: catch-up candidates
def _rooms_top(g, x, y, opened=()):
    g.rect(x + 80, y + 22, 170, 182, COL["stone"], INK)
    for r in range(ROOMS):
        yy = y + 204 - 30 - r * 32
        g.rect(x + 84, yy - 26, 162, 22, COL["green"], "none", 0, 0, 0.5)
        g.rect(x + 80, yy - 4, 170, 6, COL["brick"], INK, 0.8)
        for k, px in enumerate((x + 106, x + 196)):
            g.rect(px, yy - 4, 28, 6, COL["gold"], "#8a6a1a", 1)
        g.text(x + 72, yy + 3, "%d" % (r + 1), 11, INK, True, "end")


def s_door1(g, x, y):
    box(g, x, y, 330, 210, "위에서 본 그림방 다섯 칸")
    _rooms_top(g, x, y)
    for i, t in enumerate("wbwb"):
        pawn(g, x + 130 + i * 22, y + 200, 0.75, t)
    g.text(x + 258, y + 96, "? 어느 그림이", 12, COL["red"], True)
    g.text(x + 258, y + 112, "문인가", 12, COL["red"], True)
    g.text(x + 258, y + 152, "금색 = 초상화", 9, "#8a6a1a")
    g.text(x + 258, y + 164, "(하나는 숨은 문)", 9, "#8a6a1a")
    g.text(x + 258, y + 180, "초록 = 서서", 9, COL["keep"])
    g.text(x + 258, y + 192, "고르는 칸", 9, COL["keep"])
    g.text(x + 14, y + 36, "칸 폭 12 m", 9, COL["note"])
    g.text(x + 14, y + 48, "깊이 2.5 m", 9, COL["note"])


def s_door2(g, x, y):
    box(g, x, y, 330, 210, "옆에서 본 한 칸 — 틀리면")
    g.line(x + 10, y + 140, x + 236, y + 140, INK, 1.6)
    g.line(x + 250, y + 140, x + 320, y + 140, INK, 1.6)
    g.rect(x + 236, y + 76, 14, 64, COL["brick"], INK)
    g.rect(x + 230, y + 82, 6, 56, COL["gold"], "#8a6a1a", 1)
    g.path("M%d,%d l4,6 l-5,6 l5,6 l-4,6 l5,6" % (x + 233, y + 96), "none", COL["red"], 1.2)
    g.path("M%d,%d C%d,%d %d,%d %d,%d" % (x + 250, y + 140, x + 300, y + 152, x + 250, y + 200, x + 150, y + 182), "none", COL["violet"], 7, None, False, 0.55)
    g.path("M%d,%d L%d,%d" % (x + 150, y + 182, x + 90, y + 142), "none", COL["violet"], 7, None, False, 0.55)
    g.rect(x + 78, y + 138, 26, 4, COL["dark"], INK, 0.8)
    for i in range(3):
        g.line(x + 180, y + 114 + i * 6, x + 200, y + 114 + i * 6, COL["note"], 1)
    pawn(g, x + 216, y + 118, 1.0, "b", fallen=True)
    pawn(g, x + 236, y + 186, 0.9, "b", fallen=True)
    pawn(g, x + 90, y + 136, 0.9, "b")
    star(g, x + 106, y + 120)
    g.text(x + 14, y + 34, "캔버스를 찢고 미끄럼판으로 —", 11, COL["red"], True)
    g.text(x + 14, y + 50, "그 칸 바닥의 뚜껑문으로 다시 나온다", 11, COL["red"], True)
    g.text(x + 14, y + 66, "(약 %d초)" % ROOM_COST, 11, COL["red"], True)
    g.text(x + 14, y + 200, "보라 = 미끄럼판 (회랑 위 발코니 밑)", 9, COL["violet"])


def _pawn_hole(g, x, y, s):
    g.poly([(x - 7 * s, y), (x + 7 * s, y), (x + 3.5 * s, y - 13 * s), (x - 3.5 * s, y - 13 * s)], COL["dark"], "#f2efe6", 1.4)
    g.circle(x, y - 18 * s, 5.5 * s, COL["dark"], "#f2efe6", 1.4)


def s_door3(g, x, y):
    box(g, x, y, 330, 210, "남는 것")
    portrait(g, x + 40, y + 40, 80, 110)
    _pawn_hole(g, x + 80, y + 140, 2.2)
    g.text(x + 20, y + 172, "뚫린 그림 — 폰 모양 구멍이", 10, COL["red"], True)
    g.text(x + 20, y + 186, "그 판 내내 남는다", 10, COL["red"], True)
    g.rect(x + 200, y + 40, 80, 110, COL["light"], INK, 1)
    g.poly([(x + 200, y + 40), (x + 238, y + 52), (x + 238, y + 140), (x + 200, y + 150)], COL["gold"], "#8a6a1a", 1.2)
    g.poly([(x + 204, y + 48), (x + 234, y + 58), (x + 234, y + 134), (x + 204, y + 142)], COL["canvas"], "#6a5a2a", 0.8)
    g.text(x + 186, y + 172, "맞은 문은 열린 채", 10, COL["keep"], True)
    g.text(x + 186, y + 186, "빛이 새어 나온다", 10, COL["keep"], True)


def s_door4(g, x, y):
    box(g, x, y, 330, 210, "고르는 칸에서")
    g.rect(x + 40, y + 120, 250, 28, COL["green"], INK, 1, 0, 0.6)
    g.rect(x + 40, y + 104, 250, 10, COL["brick"], INK, 1)
    for kx in (x + 110, x + 220):
        portrait(g, kx - 22, y + 62, 44, 48)
        g.text(kx, y + 92, "?", 16, "#ffffff", True, "middle")
    pawn(g, x + 104, y + 144, 0.9, "w")
    pawn(g, x + 132, y + 146, 0.9, "b")
    g.line(x + 126, y + 132, x + 110, y + 116, COL["red"], 2, None, True)
    pawn(g, x + 200, y + 144, 0.9, "w")
    pawn(g, x + 248, y + 144, 0.9, "b")
    g.text(x + 14, y + 36, "안 가 본 그림에 상대를 밀어 넣는다", 11, COL["red"], True)
    g.text(x + 14, y + 52, "칸이 얕아 미는 사람도 같이 밀려 들어간다", 11, INK)
    g.text(x + 14, y + 172, "누가 먼저 갈지 버티면 뒤에서 온 무리에 밀린다", 10, COL["note"])
    g.text(x + 14, y + 188, "— 버티기가 끝까지 편하지 않게", 10, COL["note"])


def _boards_top(g, x, y, wet=None, prints=False):
    g.rect(x + 110, y + 22, 110, 182, COL["slate"], INK)
    for r in range(BOARD_ROWS):
        yy = y + 196 - r * 29
        g.rect(x + 112, yy - 6, 106, 6, COL["green"], "none", 0, 0, 0.7)
        for k, bx in enumerate((x + 113, x + 167)):
            g.rect(bx, yy - 28, 50, 21, COL["varnish"], INK, 0.8)
            g.line(bx + 6, yy - 24, bx + 30, yy - 24, "#e9c99a", 1.2)
            if prints and wet and wet.get(r) == k:
                for f in range(3):
                    g.ellipse(bx + 12 + f * 12, yy - 15 + (f % 2) * 5, 3, 2, "#5a3a1a", "none", 0)
        g.text(x + 102, yy - 14, "%d" % (r + 1), 10, INK, True, "end")


def s_varn1(g, x, y):
    box(g, x, y, 330, 210, "위에서 본 천창 통로 — 여섯 줄, 줄마다 판 둘")
    _boards_top(g, x, y)
    worker(g, x + 165, y + 34, 0.7, "#7a3b5a", "beret")
    for i, t in enumerate("wbw"):
        pawn(g, x + 40 + i * 18, y + 200, 0.75, t)
    g.text(x + 228, y + 96, "? 어느 판이", 12, COL["red"], True)
    g.text(x + 228, y + 112, "말랐나", 12, COL["red"], True)
    g.text(x + 228, y + 152, "갈색 = 막 칠한 판", 9, "#7a4a1a")
    g.text(x + 228, y + 164, "(똑같이 번들거린다)", 9, "#7a4a1a")
    g.text(x + 228, y + 180, "초록 = 서서", 9, COL["keep"])
    g.text(x + 228, y + 192, "고르는 마른 판", 9, COL["keep"])
    g.text(x + 14, y + 36, "칠장이", 9, COL["note"])
    g.text(x + 14, y + 48, "(통로 끝)", 9, COL["note"])


def s_varn2(g, x, y):
    box(g, x, y, 330, 210, "옆에서 본 한 줄 — 틀리면")
    g.line(x + 10, y + 150, x + 320, y + 150, INK, 1.6)
    g.rect(x + 110, y + 146, 110, 6, COL["varnish"], INK, 0.8)
    pawn(g, x + 165, y + 146, 1.3, "b")
    for k in (-8, 0, 8):
        g.path("M%d,%d q2,8 0,12" % (x + 165 + k, y + 150), "none", "#7a4a1a", 2)
    for i, (dx, dy) in enumerate(((40, -40), (52, -28), (58, -12))):
        g.text(x + 165 + dx, y + 110 + dy, "딸깍", 10, COL["red"], True)
    g.text(x + 14, y + 36, "올라서는 순간 발이 붙는다", 11, COL["red"], True)
    g.text(x + 14, y + 52, "약 %d초 — 좌클릭 연타로 빨리 뗀다" % BOARD_COST, 11, COL["red"], True)
    g.text(x + 14, y + 184, "떨어지지 않고 그 자리에 붙어 선다", 10, INK)
    g.text(x + 14, y + 198, "— 붙은 사람이 곧 '틀린 판'의 표지", 10, COL["note"])


def s_varn3(g, x, y):
    box(g, x, y, 330, 210, "남는 것")
    _boards_top(g, x, y, {0: 1, 1: 0, 2: 0, 3: 1, 4: 1, 5: 0}, prints=True)
    g.text(x + 228, y + 100, "끈적한 판에는", 10, COL["red"], True)
    g.text(x + 228, y + 114, "발자국이 그 판", 10, COL["red"], True)
    g.text(x + 228, y + 128, "내내 남는다", 10, COL["red"], True)
    g.text(x + 14, y + 100, "마른 판은", 10, COL["keep"], True)
    g.text(x + 14, y + 114, "깨끗하다", 10, COL["keep"], True)


def s_varn4(g, x, y):
    box(g, x, y, 330, 210, "고르는 판에서")
    g.rect(x + 40, y + 130, 250, 16, COL["green"], INK, 1, 0, 0.7)
    for bx in (x + 60, x + 180):
        g.rect(bx, y + 92, 100, 36, COL["varnish"], INK, 1)
        g.text(bx + 50, y + 116, "?", 16, "#ffffff", True, "middle")
    pawn(g, x + 110, y + 144, 0.9, "w")
    pawn(g, x + 136, y + 146, 0.9, "b")
    g.line(x + 130, y + 132, x + 116, y + 110, COL["red"], 2, None, True)
    pawn(g, x + 230, y + 112, 0.9, "b")
    g.text(x + 14, y + 36, "안 가 본 판에 상대를 밀어 올린다", 11, COL["red"], True)
    g.text(x + 14, y + 52, "붙은 사람은 밀어도 안 떨어진다 — 대신 길을 막는다", 11, INK)
    g.text(x + 14, y + 172, "난간 없는 18.5 m — 마른 판 위의 밀치기는 떨어뜨린다", 10, COL["note"])


def sheet_catchup(path, numbers_path):
    W, BH = 1460, 520
    H = 90 + 2 * (BH + 15) + 10
    g = Svg(W, H)
    g.text(30, 40, "2-2 왕실 초상화 회랑 — 따라붙는 구간(감춰진 정답) 후보 둘", 24, INK, True)
    g.text(30, 64, "제안 스케치 · 손계산 · 사람이 달려 본 적 없음 · 구간 시간은 권하는 짝으로 셈한 보통 한 명 %d초" % round(SECTION), 12, COL["note"])
    blocks = [
        ("안 A (권함) — 그림 뒤의 문", "⑦ 끝 발코니 → 그림방 다섯 칸",
         "끝 발코니를 칸막이 다섯으로 나눈 작은 그림방 줄로 바꾼다. 칸막이마다 같은 크기의 초상화 둘 — 하나는 하인들이 드나드는 숨은 문이고, 하나는 겉모습이 똑같은데 캔버스 뒤가 그림 창고로 내리는 미끄럼판이다. 몸이 다 들어가야 어느 쪽인지 드러난다.",
         (s_door1, s_door2, s_door3, s_door4),
         [("누가 하나", "회랑지기 — 숨은 문과 미끄럼판 입구를 똑같은 초상화로 가려 두었다. 어느 그림이 문인지는 판마다 다르다"),
          ("폰이 하는 것", "서서 고르기 · 앞사람 지켜보기 · 그림을 몸으로 밀어 뚫고 지나가기(다이빙도 된다) · 상대를 안 가 본 그림에 밀어 넣기"),
          ("틀리면", "캔버스를 찢고 미끄럼판으로 미끄러져, 그 칸 바닥의 뚜껑문으로 다시 나온다 — 약 %d초. 떨어지지 않고 같은 칸의 무리 속으로 돌아온다" % ROOM_COST),
          ("선두 혼자면", "평균 %.1f번 틀려 약 %.1f초를 잃는다(구간의 %d %%). 다섯 칸을 다 맞힐 확률 %.0f %%" % (ROOMS / 2.0, ROOM_ALONE, round(100 * ROOM_ALONE / SECTION), 100 * 0.5 ** ROOMS)),
          ("10초 앞선 선두", "평균 %.1f초 앞서 나간다. 열 번에 %d번은 둘째가 따라잡는다(통과 기준: 절반 넘게 · 2.5초 아래)" % (ROOM_GAP, round(10 * ROOM_CAUGHT))),
          ("다른 구간과", "유리 다리는 깨져 떨어지고, 샹들리에는 내려앉고, 마구간 나이트는 내던진다. 여기는 그림을 찢고 미끄러져 같은 칸으로 되돌아온다 — 흔적은 폰 모양으로 뚫린 그림과 열린 채 빛이 새는 문"),
          ("걸리는 점", "끝 발코니(깊이 8 m)를 그림방 다섯 칸(약 14 m)으로 늘려야 한다 — 출구가 약 6 m 북쪽으로 간다. 맞은 문 앞에서 길목 막기가 생길 수 있다 — 문 폭을 두 사람(2.4 m)으로. '찢고 지나가는' 판정을 몸이 다 넘은 뒤에 해야 발끝 시험이 안 된다")]),
        ("안 B — 막 칠한 니스 판", "⑥ 천창 통로",
         "공개식에 맞춰 칠장이가 천창 통로의 바닥 판에 니스를 칠해 두었다. 여섯 줄, 줄마다 판 둘 — 하나는 말랐고, 하나는 똑같이 번들거리는데 아직 덜 말라 끈적하다. 올라서는 순간 발이 붙는다.",
         (s_varn1, s_varn2, s_varn3, s_varn4),
         [("누가 하나", "칠장이 — 통로 끝에서 붓과 통을 들고 서 있다. 어느 판이 덜 말랐는지는 판마다 다르다"),
          ("폰이 하는 것", "서서 고르기 · 지켜보기 · 판에 올라서기 · 붙으면 좌클릭 연타로 떼기 · 상대를 안 가 본 판에 밀어 올리기"),
          ("틀리면", "발이 붙어 약 %d초 못 움직인다(연타하면 빨리) — 떨어지지 않고 그 자리에 남는다" % BOARD_COST),
          ("선두 혼자면", "평균 %d번 틀려 약 %d초를 잃는다(구간의 %d %%). 여섯 줄을 다 맞힐 확률 %.1f %%" % (BOARD_ROWS // 2, BOARD_ALONE, round(100 * BOARD_ALONE / SECTION), 100 * 0.5 ** BOARD_ROWS)),
          ("10초 앞선 선두", "평균 %.1f초 앞서 나간다. 열 번에 %d번은 둘째가 따라잡는다 — 숫자로는 A보다 세다" % (BOARD_GAP, round(10 * BOARD_CAUGHT))),
          ("다른 구간과", "떨어지지도 던져지지도 않고 붙어 선다 — 붙은 사람이 곧 '틀린 판'의 표지다. 흔적은 끈적한 판의 발자국"),
          ("걸리는 점", "붙어 서 있는 몇 초가 심심할 수 있다(연타로 줄인다). 판을 건너뛰지 못하게 판 길이를 3.6 m 넘게(다이빙 3.4 m). B를 고르면 ⑥의 차(빛 가림 덧살)가 빠지고 ⑦은 짧은 발코니로 남는다")]),
    ]
    for b, (title, where, line, scenes, rows) in enumerate(blocks):
        bx, by = 30, 90 + b * (BH + 15)
        rec = b == 0
        g.rect(bx, by, W - 60, BH, "#fffaf0" if rec else "#ffffff", "#c9a23f" if rec else "#9a8f80", 2 if rec else 1, 10)
        g.text(bx + 18, by + 32, title, 20, "#8a5a12" if rec else INK, True)
        g.text(bx + W - 80, by + 32, where, 14, COL["red"], True, "end")
        g.lines(bx + 18, by + 56, line, 118, 13, "#4a4036")
        for i, sc in enumerate(scenes):
            sc(g, bx + 18 + i * 345, by + 96)
            g.text(bx + 18 + i * 345, by + 324, ("① 고른다", "② 틀리면", "③ 남는 것", "④ 부딪치는 자리")[i], 13, INK, True)
        yy = by + 350
        for lab, txt in rows:
            g.text(bx + 18, yy, lab, 12, "#8a3a12" if lab == "걸리는 점" else "#2f6f4e", True)
            yy = g.lines(bx + 130, yy, txt, 108, 12) + 3
    g.save(path)
    with open(numbers_path, "w", encoding="utf-8", newline="\r\n") as f:
        f.write("2-2 Royal Portrait Gallery device proposal (R1062) - rough numbers, nobody has run it\n")
        f.write("recommended set, stretch by stretch (m, run s, device s):\n")
        for label, dist, run, device, extra in TIMES:
            f.write("  %-10s %6.1f m %5.1f s + %4.1f s  %s\n" % (label, dist, run, extra, device))
        f.write("way %.0f m, ordinary runner %.0f s, twelve players %.0f s (x%.2f)\n" % (DIST, SOLO, SOLO * CROWD, CROWD))
        f.write("lead %.0f s\n" % LEAD)
        f.write("A portrait doors: rooms %d, cost %.1f s, alone %.1f s (%.0f %%), clean %.1f %%, gap %.2f s, caught %.0f %%\n"
                % (ROOMS, ROOM_COST, ROOM_ALONE, 100 * ROOM_ALONE / SECTION, 100 * 0.5 ** ROOMS, ROOM_GAP, 100 * ROOM_CAUGHT))
        f.write("B wet varnish: rows %d, cost %.1f s, alone %.1f s (%.0f %%), clean %.1f %%, gap %.2f s, caught %.0f %%\n"
                % (BOARD_ROWS, BOARD_COST, BOARD_ALONE, 100 * BOARD_ALONE / SECTION, 100 * 0.5 ** BOARD_ROWS, BOARD_GAP, 100 * BOARD_CAUGHT))


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else HERE
    sheet_ideas(os.path.join(out, "R1062_PortraitGallery_Ideas.svg"))
    sheet_catchup(os.path.join(out, "R1062_PortraitGallery_CatchUp.svg"), os.path.join(HERE, "portrait_gallery_ideas_numbers.txt"))
    print(open(os.path.join(HERE, "portrait_gallery_ideas_numbers.txt"), encoding="utf-8").read())

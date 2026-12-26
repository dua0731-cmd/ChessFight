# Sketches for the device proposal of the 1-7 Royal Menagerie (structure A, across the pit, R1121).
# Twelve animal device ideas for the six beat places, where the two teams clash, a rough time line of the recommended
# set, and three catch-up candidates at the orangutans' chess table. Sketches only - the plan is menagerie_options.json
# (option A); the new numbers are rough and live in this one file; nothing here is in the game, nobody has run it.
#
#   python menagerie_ideas.py [--png]
#
# Writes Docs/PawnRush/Mockups/R1121_RoyalMenagerie_Ideas.svg, R1121_RoyalMenagerie_CatchUp.svg and
# menagerie_ideas_numbers.txt here. --png also writes PNGs next to the SVGs through a headless Edge or Chrome (for
# looking at and sending; they stay out of the repo).
import heapq
import json
import math
import os
import random
import re
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OPTIONS = os.path.join(HERE, "menagerie_options.json")
OUT_NUM = os.path.join(HERE, "menagerie_ideas_numbers.txt")
OUT_IDEAS = os.path.join(ROOT, "Docs", "PawnRush", "Mockups", "R1121_RoyalMenagerie_Ideas.svg")
OUT_CATCH = os.path.join(ROOT, "Docs", "PawnRush", "Mockups", "R1121_RoyalMenagerie_CatchUp.svg")

# ---------------------------------------------------------------- the numbers (one place)
RUN = 2.5            # m/s, a pawn's run (references/numbers.md, read 2026-12-20)
CLIMB = 1.2          # m/s up a wall
TOP_OUT = 0.45       # s over the top
CROWD = 1.12         # twelve players
LEAD = 10.0          # s, the lead followed through

# ② the east wall elephant: climb its saddle net 4.4 m, then walk 4.5 m over its back onto the tier
NET_S = 4.4 / CLIMB + TOP_OUT + 4.5 / RUN
# ③ a kangaroo: tail thump, hop over the ha-ha and up a tier, lean forward and tip the rider out
POUCH_S = 0.6 + 1.3 + 0.8
KANGAROOS, KANGAROO_CYCLE = 3, 6.0
# ⑥ catch-up candidate ㄱ (recommended): four orangutans on a stepped table, two hands each, one hand goes up
ORANGS = 4                     # steps of 4.4 / 4 = 1.1 m
HAND_JOIN, HAND_PASS, HAND_REOPEN, HAND_CAP = 0.5, 2.8, 0.4, 2
STEP_WALK = 0.6                # s from being set down to the next orangutan's hands
WRONG_COST = 7.0               # s: set back a step, passed up again by the known hand, into the other hand
STAIR_UP = ORANGS * (HAND_JOIN + HAND_PASS)
STAIR_WAIT = ORANGS * 1.0      # s waiting for a hand once the answers are known (a guess)
STAIR_WALK = 3.0 + ORANGS * STEP_WALK * RUN
# ⑥ candidate ㄴ: three orangutans at each of two tables; candidate ㄷ: a climbing frame, three columns, two rows
B_CHOICES, B_COST = (3, 3), 8.0
C_CHOICES, C_COST = (3, 3), 6.0

# The recommended set, beat by beat: (label, first way point, last way point, device, seconds going up (ride or
# climb), extra seconds the devices add for an ordinary runner, metres added to the run, way legs not run).
# The extra seconds are a guess for a dense first graybox (every first graybox so far was "too easy").
STRETCHES = [
    ("입구", 0, 3, "", 0.0, 0.0, 0.0, ()),
    ("① 고슴도치", 3, 10, "가 굴러와 웅크리는 고슴도치", 0.0, 9.0, 0.0, ()),
    ("② 코끼리", 10, 13, "다 대각 코끼리 · 그물 오르기", NET_S, 10.0, 0.0, (12,)),
    ("동쪽 단", 13, 16, "", 0.0, 0.0, 0.0, ()),
    ("③ 캥거루", 16, 17, "바 주머니 다이빙", POUCH_S, 3.5, 0.0, (16,)),
    ("④ 기린", 17, 19, "아 숙인 목 다리", 0.0, 4.0, 0.0, ()),
    ("⑤ 게와 하마", 19, 23, "차 게 모래톱 · 하마 등", 0.0, 15.0, 0.0, ()),
    ("⑥ 오랑우탄", 23, 26, "따라붙는 구간 ㄱ", STAIR_UP, STAIR_WAIT, STAIR_WALK, (23, 24, 25)),
    ("출구", 26, 28, "", 0.0, 0.0, 0.0, ()),
]


def flat(a, b):
    return math.hypot(b[0] - a[0], b[2] - a[2])


def load_option():
    d = json.load(open(OPTIONS, encoding="utf-8"))
    return [o for o in d["options"] if o.get("recommended")][0]


def stretch_times():
    way = load_option()["way"]
    out = []
    for label, a, b, device, up, extra, add, skip in STRETCHES:
        run_m = sum(flat(way[i], way[i + 1]) for i in range(a, b) if i not in skip) + add
        out.append((label, run_m, run_m / RUN, device, up, extra, add))
    return out


def binom(n, k):
    return math.comb(n, k) / 2.0 ** n


def follow_pairs(n, c, lead=LEAD):
    # two runners, the first `lead` s ahead; each pick of two is wrong half the time for whoever is in front and the
    # one behind walks through what is known: expected gap on leaving, chance of being caught (catch-up.md)
    gap = sum(binom(n, k) * max(0.0, lead - k * c) for k in range(n + 1))
    caught = sum(binom(n, k) for k in range(n + 1) if k * c >= lead)
    return gap, caught, binom(n, 0), n / 2.0


def follow_one_of(ms, c, lead=LEAD):
    # one place per entry of ms: m choices there and one goes on; the one in front tries them one by one, so the
    # wrong tries at a place are 0 .. m-1, each as likely
    dist = {0: 1.0}
    for m in ms:
        nxt = {}
        for k, p in dist.items():
            for w in range(m):
                nxt[k + w] = nxt.get(k + w, 0.0) + p / m
        dist = nxt
    gap = sum(p * max(0.0, lead - k * c) for k, p in dist.items())
    caught = sum(p for k, p in dist.items() if k * c >= lead)
    mean = sum(p * k for k, p in dist.items())
    return gap, caught, dist.get(0, 0.0), mean


TIMES = stretch_times()
RUN_M = sum(t[1] for t in TIMES)
UP = sum(t[4] for t in TIMES)
EXTRA = sum(t[5] for t in TIMES)
SOLO = sum(t[2] + t[4] + t[5] for t in TIMES)          # an ordinary runner, the orangutans' hands known
A_GAP, A_CAUGHT, A_CLEAN, A_MEAN = follow_pairs(ORANGS, WRONG_COST)
A_ALONE = A_MEAN * WRONG_COST
B_GAP, B_CAUGHT, B_CLEAN, B_MEAN = follow_one_of(B_CHOICES, B_COST)
B_ALONE = B_MEAN * B_COST
C_GAP, C_CAUGHT, C_CLEAN, C_MEAN = follow_one_of(C_CHOICES, C_COST)
C_ALONE = C_MEAN * C_COST
A5 = follow_pairs(5, WRONG_COST)                        # a fifth orangutan (steps of 0.88 m), for the text
A3 = follow_pairs(3, WRONG_COST)                        # three orangutans, why not three

# ---------------------------------------------------------------- flow model (the fun check)
# Course 1 starts the round: the twelve come in nearly together (ENTRY_SPREAD s). Each has a run factor (x0.9 - 1.1)
# and a device factor (x0.6 - 1.4); the beats before the orangutans take run x run factor + up + extra x device
# factor x 0.7 - 1.3. On the stair a hand closes HAND_JOIN s after someone is in it (a second one may jump in by then),
# takes HAND_PASS s to set them down and is open again HAND_REOPEN s later. The right hand of each orangutan is seeded
# per round; once someone has been set down by an orangutan (up or back) it holds out only its right hand. A wrong hand
# sets the pawn down a step, where the orangutan below (known) passes them up again. hidden=False is the same stair
# with nothing hidden, to see what the hidden answer itself does.
ENTRY_SPREAD, ROUNDS = 3.0, 400


def flow_sim(n, hidden=True, rounds=ROUNDS, seed=1121):
    rng = random.Random(seed + n + (0 if hidden else 7))
    out = {"time": [], "span_in": [], "span_out": [], "kept": 0, "wait": [], "wrong": [], "lead_in": [], "lead_out": []}
    before = TIMES[:7]
    after = TIMES[8]
    for _ in range(rounds):
        entry = sorted([0.0] + [rng.uniform(0, ENTRY_SPREAD) for _ in range(n - 1)])
        heap, speed = [], {}
        for i in range(n):
            s, d = rng.uniform(0.9, 1.1), rng.uniform(0.6, 1.4)
            t = entry[i]
            for label, dist, run, device, up, extra, add in before:
                t += run * s + up + extra * d * rng.uniform(0.7, 1.3)
            speed[i] = s
            heapq.heappush(heap, (t + 3.0 / RUN * s, i, 0))
        arrive = sorted(t for t, i, k in heap)
        first_at_stair = min(heap)[1]
        right = [rng.randrange(2) for _ in range(ORANGS)]
        known = [math.inf] * ORANGS
        close_at = [[-math.inf, -math.inf] for _ in range(ORANGS)]
        count = [[0, 0] for _ in range(ORANGS)]
        free_at = [[0.0, 0.0] for _ in range(ORANGS)]
        wrongs = [0] * n
        done = {}
        while heap:
            t, i, k = heapq.heappop(heap)
            if k == ORANGS:
                done[i] = t + after[2] * speed[i]
                continue
            h = right[k] if (not hidden or known[k] <= t) else rng.randrange(2)
            if t <= close_at[k][h] and count[k][h] < HAND_CAP:
                count[k][h] += 1
                shut = close_at[k][h]
            else:
                start = max(t, free_at[k][h])
                shut = start + HAND_JOIN
                close_at[k][h], count[k][h] = shut, 1
                free_at[k][h] = shut + HAND_PASS + HAND_REOPEN
            out["wait"].append(shut - HAND_JOIN - t if shut - HAND_JOIN > t else 0.0)
            fin = shut + HAND_PASS
            known[k] = min(known[k], fin)
            if h == right[k]:
                heapq.heappush(heap, (fin + STEP_WALK, i, k + 1))
            else:
                wrongs[i] += 1
                heapq.heappush(heap, (fin + (1.0 if k == 0 else STEP_WALK), i, max(0, k - 1)))
        order = sorted(range(n), key=lambda j: done[j])
        times = sorted(done[j] - entry[j] for j in range(n))
        out["time"].append(times[n // 2])
        out["span_in"].append(arrive[-1] - arrive[0])
        out["span_out"].append(done[order[-1]] - done[order[0]])
        out["kept"] += order[0] == first_at_stair
        out["wrong"].append(wrongs[first_at_stair])
        out["lead_in"].append(arrive[1] - arrive[0])
        out["lead_out"].append(done[order[1]] - done[order[0]])
    med = lambda v: sorted(v)[len(v) // 2]
    return {"time": med(out["time"]), "span_in": med(out["span_in"]), "span_out": med(out["span_out"]),
            "kept": 100.0 * out["kept"] / rounds, "wait": sum(out["wait"]) / len(out["wait"]), "wait_max": max(out["wait"]),
            "lead_wrong": sum(out["wrong"]) / rounds, "lead_in": med(out["lead_in"]), "lead_out": med(out["lead_out"])}


FLOW = {(n, h): flow_sim(n, h) for n in (12, 6) for h in (True, False)}
CLUMP = (12 / HAND_CAP - 1) * (HAND_JOIN + HAND_PASS + HAND_REOPEN)   # s the last of twelve arriving together waits at one hand

# ---------------------------------------------------------------- svg helpers
INK = "#3a2a1c"
PAPER = "#faf5ea"
COL = {"orange": "#e07a2e", "red": "#c0392b", "wood": "#b98a5a", "cream": "#f4ecd8", "stone": "#d9d2c3",
       "slate": "#a9b4bd", "nogrip": "#8796a3", "dark": "#4a3a2c", "sand": "#ecdcae", "grass": "#b9d6a3",
       "tan": "#d8c3a0", "white": "#ffffff", "sky": "#eef2f2", "keep": "#2f8a4e", "note": "#6a5f52",
       "gold": "#e0b84a", "violet": "#8e6bbf", "water": "#9cc7dc", "deep": "#5f97b5", "iron": "#7d8a86",
       "dust": "#d9c39a", "hay": "#e3c45a", "leaf": "#4f8a3a", "banana": "#f2d23c",
       "hog": "#8a6a4a", "ele": "#9c9a94", "roo": "#c48a55", "gir": "#e8b860", "spot": "#a8662e",
       "hip": "#8c7a8c", "crab": "#d0583a", "ora": "#b5562a", "camel": "#c9a46a", "komodo": "#7a7f5a"}
FILL = {"cream": COL["cream"], "wood": COL["wood"], "iron": COL["iron"], "grass": COL["grass"], "stone": COL["stone"],
        "dark": COL["dark"], "water": COL["water"], "gold": COL["gold"]}


def esc(s):
    return str(s).replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def wrap(s, n):
    # keep a number with its unit (and "a × b") on one line: those spaces become no-break spaces
    s = re.sub(r"(?<=\d) (?=(m|초|%|명|번|단|칸|마리)(\W|$))", "\u00a0", s)
    s = re.sub(r"(?<=\d) × (?=\d)", "\u00a0×\u00a0", s)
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

    def rot(self, deg, cx, cy):
        self.add('<g transform="rotate(%.1f %.1f %.1f)">' % (deg, cx, cy))

    def end(self):
        self.add('</g>')

    def save(self, path):
        head = ('<svg xmlns="http://www.w3.org/2000/svg" width="%d" height="%d" viewBox="0 0 %d %d" '
                'font-family="Malgun Gothic, Noto Sans KR, sans-serif">' % (self.w, self.h, self.w, self.h))
        defs = ('<defs><marker id="ar" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse">'
                '<path d="M0,0 L10,5 L0,10 z" fill="%s"/></marker></defs>' % INK)
        with open(path, "w", encoding="utf-8", newline="\n") as f:
            f.write(head + defs + '<rect width="100%%" height="100%%" fill="%s"/>' % PAPER + "\n".join(self.out) + "</svg>\n")


# ---------------------------------------------------------------- figures (side view, standing on the ground y; M = px per metre)
def ps(M):
    return 1.75 * M / 20.0          # a pawn drawn 20 px tall at s = 1 is 1.75 m


def pawn(g, x, y, s=1.0, team="w", fallen=False):
    fill = "#ffffff" if team == "w" else "#262626"
    if fallen:
        g.poly([(x - 9 * s, y), (x + 5 * s, y - 6 * s), (x + 7 * s, y - 1 * s), (x - 7 * s, y + 3 * s)], fill, INK, 1)
        g.circle(x + 10 * s, y - 5 * s, 4.5 * s, fill, INK, 1)
        return
    g.poly([(x - 6 * s, y), (x + 6 * s, y), (x + 3 * s, y - 11 * s), (x - 3 * s, y - 11 * s)], fill, INK, 1)
    g.circle(x, y - 15 * s, 4.8 * s, fill, INK, 1)


def diver(g, x, y, s=1.0, team="w", deg=-15):
    fill = "#ffffff" if team == "w" else "#262626"
    g.rot(deg, x, y)
    g.poly([(x - 10 * s, y - 3 * s), (x + 4 * s, y - 5 * s), (x + 4 * s, y + 5 * s), (x - 10 * s, y + 3 * s)], fill, INK, 1)
    g.circle(x + 9 * s, y, 4.6 * s, fill, INK, 1)
    g.end()


def tpawn(g, x, y, team="w", r=4.0):
    g.circle(x, y, r, "#ffffff" if team == "w" else "#262626", INK, 0.9)


def ruler(g, x, y, M, m=5):
    g.line(x, y, x + m * M, y, INK, 1.6)
    g.line(x, y - 3, x, y + 3, INK, 1.2)
    g.line(x + m * M, y - 3, x + m * M, y + 3, INK, 1.2)
    g.text(x + m * M / 2, y - 4, "%d m" % m, 8, INK, False, "middle")


def dust(g, cx, gy, w):
    for dx, dy, r in ((-0.35, -0.2, 0.22), (0.0, -0.35, 0.28), (0.32, -0.18, 0.22), (-0.12, -0.05, 0.2), (0.18, -0.02, 0.2)):
        g.circle(cx + dx * w, gy + dy * w * 0.5, r * w * 0.45, COL["dust"], "#a8946a", 0.6, 0.85)


def board_ground(g, x0, x1, gy, M, sq=5.0, h=4):
    n = int((x1 - x0) / (sq * M)) + 1
    for i in range(n):
        a = x0 + i * sq * M
        b = min(x1, a + sq * M)
        if b > a:
            g.rect(a, gy, b - a, h, COL["cream"] if i % 2 == 0 else COL["wood"], INK, 0.5)


def ground(g, x0, x1, gy, fill=None, h=5):
    g.rect(x0, gy, x1 - x0, h, fill or COL["stone"], INK, 0.6)


def block(g, x0, x1, gy, top, fill=None):
    # a tier (a solid block) from ground y gy up to y top
    g.rect(x0, top, x1 - x0, gy - top, fill or COL["stone"], INK, 0.9)


def water(g, x0, x1, wy, bottom):
    g.rect(x0, wy, x1 - x0, bottom - wy, COL["water"], "none", 0, 0, 0.85)
    d = "M%.1f,%.1f" % (x0, wy)
    x = x0
    while x < x1:
        d += " q4,-2 8,0"
        x += 8
    g.path(d, "none", COL["deep"], 1.0)


def rail(g, x0, x1, gy, M, h=1.2):
    g.line(x0, gy - h * M, x1, gy - h * M, COL["iron"], 1.4)
    x = x0
    while x <= x1 + 0.1:
        g.line(x, gy, x, gy - h * M, COL["iron"], 1.0)
        x += 0.5 * M


def net(g, x0, y0, x1, y1, step=5):
    g.rect(x0, y0, x1 - x0, y1 - y0, COL["orange"], "none", 0, 0, 0.25)
    x = x0
    while x <= x1:
        g.line(x, y0, x, y1, COL["orange"], 1.1)
        x += step
    y = y0
    while y <= y1:
        g.line(x0, y, x1, y, COL["orange"], 1.1)
        y += step


def trough(g, x, y, M, w=2.0, full=True):
    g.path("M%.1f,%.1f L%.1f,%.1f L%.1f,%.1f L%.1f,%.1f Z" % (x - w * M / 2, y - 0.8 * M, x + w * M / 2, y - 0.8 * M,
                                                             x + w * M / 2 - 3, y, x - w * M / 2 + 3, y), COL["wood"], INK, 0.9)
    if full:
        g.ellipse(x, y - 0.8 * M, w * M / 2 - 2, 0.35 * M, COL["hay"], INK, 0.6)


def hedgehog_ball(g, cx, gy, d, M, roll=False):
    r = d * M / 2.0
    cy = gy - r
    for k in range(16):
        a = 2 * math.pi * k / 16
        g.line(cx + r * 0.8 * math.cos(a), cy + r * 0.8 * math.sin(a), cx + (r + 0.18 * M * d) * math.cos(a),
               cy + (r + 0.18 * M * d) * math.sin(a), INK, 0.8)
    g.circle(cx, cy, r, COL["hog"], INK, 1)
    if roll:
        g.path("M%.1f,%.1f a%.1f,%.1f 0 0 1 %.1f,%.1f" % (cx - r - 4, cy - 2, r + 4, r + 4, r * 0.6, -r - 3), "none", INK, 0.8, arrow=True)


def hedgehog(g, x, gy, d, M, face=1):
    # an uncurled hedgehog trotting (d = its curled size)
    L, H = d * M * 1.1, d * M * 0.55
    for k in range(9):
        xx = x - L / 2 + L * (k + 0.5) / 9
        g.line(xx, gy - H * 0.6, xx - 2 * face, gy - H - 0.15 * M * d, INK, 0.9)
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f L%.1f,%.1f Z" % (x - L / 2, gy - 1, x, gy - H * 1.5, x + L / 2, gy - 1, x - L / 2, gy - 1),
           COL["hog"], INK, 1)
    g.path("M%.1f,%.1f l%.1f,%.1f l%.1f,%.1f" % (x + face * L / 2 - face * 2, gy - H * 0.4, face * 0.35 * M * d, H * 0.25, -face * 0.3 * M * d, H * 0.15),
           "#e9d2b0", INK, 0.8)
    g.circle(x + face * (L / 2 + 0.3 * M * d), gy - H * 0.15, 1.2, INK, INK, 0.4)


def elephant(g, x, gy, M, face=1, trunk="down", net_side=False, saddle=False, kneel=False, op=1.0, back=4.4):
    # body top at `back` m (4.4 = one tier); kneeling drops it to about 2.6 m
    top = 2.6 if kneel else back
    cy = gy - (top - 1.35) * M
    if not kneel:
        for dx in (-1.8, -1.0, 1.0, 1.8):
            g.rect(x + dx * M - 0.3 * M, gy - (top - 2.4) * M, 0.6 * M, (top - 2.4) * M, COL["ele"], INK, 0.9, 0, op)
    else:
        for dx in (-1.6, 1.4):
            g.ellipse(x + dx * M, gy - 0.4 * M, 0.9 * M, 0.4 * M, COL["ele"], INK, 0.9, op)
    g.ellipse(x, cy, 2.7 * M, 1.35 * M, COL["ele"], INK, 1.1, op)
    hx, hy = x + face * 2.7 * M, cy - 0.3 * M
    if trunk == "down":
        g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (hx + face * 0.6 * M, hy + 0.3 * M, hx + face * 1.2 * M, gy - 1.5 * M, hx + face * 1.0 * M, gy - 0.1 * M),
               "none", COL["ele"], 0.55 * M, op=op)
    elif trunk == "up":
        g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (hx + face * 0.6 * M, hy + 0.2 * M, hx + face * 1.8 * M, hy - 0.4 * M, hx + face * 1.6 * M, hy - 1.6 * M),
               "none", COL["ele"], 0.55 * M, op=op)
    g.circle(hx, hy, 1.0 * M, COL["ele"], INK, 1.1, op)
    g.ellipse(hx - face * 0.45 * M, hy + 0.1 * M, 0.55 * M, 0.9 * M, "#b3b0a8", INK, 0.9, op)
    g.circle(hx + face * 0.45 * M, hy - 0.25 * M, 1.2, INK, INK, 0.4, op)
    g.line(x - face * 2.6 * M, cy - 0.3 * M, x - face * 3.0 * M, cy + 0.9 * M, INK, 1.0)
    if net_side:
        net(g, x - 1.2 * M, cy - 1.25 * M, x + 1.2 * M, gy - 0.4 * M, max(4, 0.5 * M))
    if saddle:
        g.rect(x - 1.3 * M, cy - 1.45 * M, 2.6 * M, 0.3 * M, COL["gold"], INK, 0.8, 0, op)


def kangaroo(g, x, gy, M, face=1, crouch=True, rider=None, lean=False, op=1.0):
    # a giant kangaroo: about 4 m standing, about 3 m crouched with the pouch open at knee height
    hgt = 3.0 if crouch else 4.0
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (x - face * 0.6 * M, gy - 1.0 * M, x - face * 2.2 * M, gy - 0.6 * M, x - face * 3.2 * M, gy),
           "none", COL["roo"], 0.45 * M, op=op)
    g.ellipse(x - face * 0.2 * M, gy - 0.35 * M, 1.0 * M, 0.35 * M, COL["roo"], INK, 0.9, op)
    deg = 25 * face if lean else 0
    if deg:
        g.rot(deg, x, gy - 0.8 * M)
    g.ellipse(x, gy - hgt * 0.42 * M, 0.95 * M, hgt * 0.36 * M, COL["roo"], INK, 1.1, op)
    hx, hy = x + face * 0.35 * M, gy - hgt * 0.86 * M
    g.ellipse(hx, hy, 0.55 * M, 0.42 * M, COL["roo"], INK, 1, op)
    g.ellipse(hx - face * 0.25 * M, hy - 0.55 * M, 0.14 * M, 0.38 * M, COL["roo"], INK, 0.8, op)
    g.circle(hx + face * 0.25 * M, hy - 0.08 * M, 1.1, INK, INK, 0.4, op)
    g.line(x + face * 0.6 * M, gy - hgt * 0.6 * M, x + face * 1.15 * M, gy - hgt * 0.45 * M, INK, 1.2)
    px, py = x + face * 0.55 * M, gy - hgt * 0.3 * M
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (px - face * 0.2 * M, py - 0.55 * M, px + face * 0.55 * M, py - 0.1 * M, px - face * 0.1 * M, py + 0.45 * M),
           "#d9a877", INK, 1, op=op)
    if rider:
        g.circle(px + face * 0.05 * M, py - 0.6 * M, 0.42 * M, "#ffffff" if rider == "w" else "#262626", INK, 0.9)
    if deg:
        g.end()


def giraffe(g, x, gy, M, face=1, neck="down", reach=8.0, op=1.0, shoulder=8.8):
    # a giant giraffe standing on gy with its shoulders at `shoulder` m; neck "down" lies level at that height
    # for `reach` m in front, "up" holds the head about 16 m up, "rising" is half way
    sy = gy - shoulder * M
    for dx in (-1.9, -1.2, 0.9, 1.5):
        g.line(x + dx * M, gy, x + dx * M * 0.9, sy + 1.6 * M, COL["gir"], 0.45 * M)
        g.line(x + dx * M, gy, x + dx * M * 0.9, sy + 1.6 * M, INK, 0.5)
    g.ellipse(x, sy + 1.0 * M, 2.4 * M, 1.1 * M, COL["gir"], INK, 1.1, op)
    for dx, dy in ((-1.2, 0.9), (0.2, 0.7), (1.2, 1.2), (-0.4, 1.4)):
        g.circle(x + dx * M, sy + dy * M, 0.25 * M, COL["spot"], "none", 0, op)
    bx, by = x + face * 1.9 * M, sy + 0.3 * M
    if neck == "down":
        hx, hy = x + face * (1.9 + reach) * M, sy + 0.2 * M
    elif neck == "up":
        hx, hy = x + face * 2.8 * M, sy - 7.0 * M
    else:
        hx, hy = x + face * (1.9 + reach * 0.75) * M, sy - reach * 0.55 * M
    g.line(bx, by, hx, hy, COL["gir"], 0.75 * M)
    g.line(bx, by - 0.37 * M, hx, hy - 0.37 * M, INK, 0.7)
    g.line(bx, by + 0.37 * M, hx, hy + 0.37 * M, INK, 0.7)
    n = 5
    for k in range(1, n):
        t = k / float(n)
        g.circle(bx + (hx - bx) * t, by + (hy - by) * t, 0.18 * M, COL["spot"], "none", 0, op)
    g.ellipse(hx + face * 0.4 * M, hy, 0.75 * M, 0.4 * M, COL["gir"], INK, 1, op)
    g.line(hx, hy - 0.3 * M, hx - face * 0.1 * M, hy - 0.9 * M, INK, 1.2)
    g.circle(hx + face * 0.45 * M, hy - 0.1 * M, 1.0, INK, INK, 0.4)


def hippo(g, x, wy, M, state="up", op=1.0):
    if state == "down":
        for dx, r in ((-0.6, 2.0), (0.1, 2.6), (0.7, 1.8), (0.3, 1.4)):
            g.circle(x + dx * M, wy - 2 - r, r, "#ffffff", COL["deep"], 0.7)
        return
    h = 1.0 if state == "up" else 0.45
    g.path("M%.1f,%.1f A%.1f,%.1f 0 0 1 %.1f,%.1f Z" % (x - 1.6 * M, wy, 1.6 * M, h * M, x + 1.6 * M, wy), COL["hip"], INK, 1, op=op)
    g.circle(x + 1.15 * M, wy - h * 0.75 * M, 0.22 * M, COL["hip"], INK, 0.8, op)
    g.circle(x + 0.75 * M, wy - h * 0.95 * M, 0.17 * M, COL["hip"], INK, 0.8, op)
    if state == "rising":
        for dx in (-1.9, 1.9):
            g.circle(x + dx * M, wy - 3, 2, "#ffffff", COL["deep"], 0.6)


def crab(g, x, gy, M, s=1.0, op=1.0):
    w, h = 0.9 * M * s, 0.45 * M * s
    cy = gy - 0.55 * M * s
    for k in (-1, 1):
        for j in range(3):
            g.line(x + k * w * 0.6, cy + h * 0.3, x + k * (w + 0.25 * M * s + j * 2), gy, INK, 0.9)
        g.line(x + k * w * 0.7, cy - h * 0.4, x + k * (w + 0.1 * M * s), cy - h * 2.0, INK, 1.2)
        g.ellipse(x + k * (w + 0.15 * M * s), cy - h * 2.4, 0.32 * M * s, 0.22 * M * s, COL["crab"], INK, 0.9, op)
    g.ellipse(x, cy, w, h, COL["crab"], INK, 1.1, op)
    g.circle(x - 0.2 * M * s, cy - h - 1.5, 1.3, INK, INK, 0.4)
    g.circle(x + 0.2 * M * s, cy - h - 1.5, 1.3, INK, INK, 0.4)


def orangutan(g, x, gy, M, hands=("cup", "cup"), leaf=False, banana=False, op=1.0, front=True):
    # a sitting giant orangutan seen from the front (about 4 m sitting), hands held out on the floor at gy
    body_cy = gy - 2.0 * M
    g.ellipse(x, body_cy, 1.55 * M, 1.9 * M, COL["ora"], INK, 1.1, op)
    hx, hy = x, gy - 4.15 * M
    g.ellipse(hx, hy, 1.05 * M, 0.62 * M, "#c8743e", INK, 1, op)
    g.ellipse(hx, hy + 0.05 * M, 0.5 * M, 0.5 * M, "#e2b48a", INK, 0.9, op)
    g.circle(hx - 0.18 * M, hy - 0.05 * M, 1.2, INK, INK, 0.4)
    g.circle(hx + 0.18 * M, hy - 0.05 * M, 1.2, INK, INK, 0.4)
    g.path("M%.1f,%.1f q%.1f,%.1f %.1f,0" % (hx - 0.15 * M, hy + 0.25 * M, 0.15 * M, 0.12 * M, 0.3 * M), "none", INK, 0.8)
    for side, hand in zip((-1, 1), hands):
        sx, sy = x + side * 1.2 * M, gy - 3.1 * M
        if hand in ("cup", "fist", "full"):
            tx, ty = x + side * 2.6 * M, gy - 0.35 * M
            g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (sx, sy, x + side * 2.9 * M, gy - 2.2 * M, tx, ty), "none", COL["ora"], 0.55 * M, op=op)
            if hand == "cup" or hand == "full":
                g.path("M%.1f,%.1f a%.1f,%.1f 0 0 0 %.1f,0 Z" % (tx - 0.7 * M, gy - 0.5 * M, 0.7 * M, 0.5 * M, 1.4 * M), "#e2b48a", INK, 1, op=op)
                if hand == "full":
                    g.circle(tx, gy - 0.8 * M, 0.38 * M, "#ffffff", INK, 0.9)
            else:
                g.circle(tx, gy - 0.5 * M, 0.55 * M, "#e2b48a", INK, 1, op)
        elif hand == "scratch":
            g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (sx, sy, x + side * 2.2 * M, gy - 4.6 * M, x + side * 0.8 * M, gy - 4.7 * M), "none", COL["ora"], 0.5 * M, op=op)
        elif hand == "lift":
            g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (sx, sy, x + side * 2.4 * M, gy - 4.0 * M, x + side * 2.2 * M, gy - 5.2 * M), "none", COL["ora"], 0.5 * M, op=op)
            g.circle(x + side * 2.2 * M, gy - 5.4 * M, 0.5 * M, "#e2b48a", INK, 1, op)
        elif hand == "rest":
            g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (sx, sy, x + side * 1.8 * M, gy - 2.0 * M, x + side * 0.6 * M, gy - 1.6 * M), "none", COL["ora"], 0.5 * M, op=op)
    if leaf:
        g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f Q%.1f,%.1f %.1f,%.1f Z" % (hx - 1.4 * M, hy - 0.3 * M, hx, hy - 1.5 * M, hx + 1.4 * M, hy - 0.3 * M,
                                                                        hx, hy - 0.8 * M, hx - 1.4 * M, hy - 0.3 * M), COL["leaf"], INK, 0.9)
    if banana:
        g.path("M%.1f,%.1f q%.1f,%.1f %.1f,%.1f" % (hx + 0.2 * M, hy + 0.5 * M, 0.5 * M, 0.2 * M, 0.9 * M, -0.5 * M), "none", COL["banana"], 0.3 * M)


def camel(g, x, gy, M, face=1):
    for dx in (-1.3, -0.8, 0.8, 1.3):
        g.line(x + dx * M, gy, x + dx * M, gy - 1.8 * M, COL["camel"], 0.3 * M)
    g.ellipse(x, gy - 2.3 * M, 1.7 * M, 0.7 * M, COL["camel"], INK, 1)
    for dx in (-0.6, 0.6):
        g.ellipse(x + dx * M, gy - 2.9 * M, 0.5 * M, 0.5 * M, COL["camel"], INK, 1)
    g.line(x + face * 1.5 * M, gy - 2.4 * M, x + face * 2.3 * M, gy - 3.6 * M, COL["camel"], 0.35 * M)
    g.ellipse(x + face * 2.5 * M, gy - 3.7 * M, 0.45 * M, 0.25 * M, COL["camel"], INK, 1)


def komodo(g, x, gy, M, face=1, tail_deg=0.0):
    g.ellipse(x, gy - 0.4 * M, 1.6 * M, 0.4 * M, COL["komodo"], INK, 1)
    g.ellipse(x + face * 1.9 * M, gy - 0.45 * M, 0.5 * M, 0.25 * M, COL["komodo"], INK, 1)
    for dx in (-0.9, 0.9):
        g.line(x + dx * M, gy - 0.3 * M, x + dx * M + 3, gy, INK, 1.4)
    g.rot(tail_deg, x - face * 1.5 * M, gy - 0.4 * M)
    g.path("M%.1f,%.1f q%.1f,%.1f %.1f,%.1f" % (x - face * 1.5 * M, gy - 0.4 * M, -face * 1.2 * M, 0.1 * M, -face * 2.6 * M, 0.3 * M),
           "none", COL["komodo"], 0.25 * M)
    g.end()


# ---------------------------------------------------------------- scenes (each draws in a 245 x 135 box)
SW, SH = 245, 135


def frame(g, x, y, title, M=None, ruler_m=5):
    g.rect(x, y, SW, SH, COL["sky"], "#9a8f80", 1)
    g.text(x + 6, y + 13, title, 10, COL["note"])
    if M:
        ruler(g, x + SW - 10 - ruler_m * M, y + SH - 4, M, ruler_m)


def note(g, x, y, s, size=9, fill=None, bold=False, anchor="start"):
    g.text(x, y, s, size, fill or "#5a3d22", bold, anchor)


def bank(g, x, y):
    # the hedgehog hill seen from the pit: the grass bank behind the lane, grooves running down it
    g.poly([(x + 4, y + 40), (x + SW - 4, y + 40), (x + SW - 4, y + 96), (x + 4, y + 96)], COL["grass"], "none", 0)
    g.line(x + 4, y + 40, x + SW - 4, y + 40, "#6f9a5a", 1.2)
    for gx in (x + 30, x + 80, x + 130, x + 180, x + 225):
        g.line(gx, y + 42, gx, y + 96, "#7f6a4a", 1.4, "3 3")
    ground(g, x + 4, x + SW - 4, y + 112, COL["sand"], 6)
    g.rect(x + 4, y + 96, SW - 8, 16, COL["sand"], "none", 0, 0, 0.6)


def s_hog1(g, x, y):
    M = 10
    frame(g, x, y, "구르기 1초 전 홈 꼭대기에서 가시를 세운다", M)
    bank(g, x, y)
    hedgehog_ball(g, x + 180, y + 46, 1.6, M)
    note(g, x + 196, y + 36, "가시!", 9, COL["red"], True)
    hedgehog_ball(g, x + 130, y + 84, 1.6, M, roll=True)
    hedgehog_ball(g, x + 80, y + 112, 0.6, M)
    pawn(g, x + 80, y + 98, ps(M))
    g.path("M%.1f,%.1f q14,-18 28,0" % (x + 66, y + 108), "none", INK, 0.9, "3 2", arrow=True)
    note(g, x + 8, y + 128, "아기 공(0.6 m)은 넘고 큰 공은 비킨다")


def s_hog2(g, x, y):
    M = 10
    frame(g, x, y, "난간에서 웅크려 3초 버티다 펴서 돌아간다", M)
    bank(g, x, y)
    rail(g, x + 4, x + SW - 4, y + 126, 4, 0.9)
    hedgehog_ball(g, x + 60, y + 112, 1.6, M)
    hedgehog_ball(g, x + 150, y + 112, 1.6, M)
    hedgehog(g, x + 130, y + 70, 1.6, M, -1)
    g.line(x + 130, y + 62, x + 130, y + 46, INK, 0.9, arrow=True)
    pawn(g, x + 105, y + 112, ps(M))
    pawn(g, x + 200, y + 112, ps(M), "b", fallen=True)
    note(g, x + 172, y + 92, "맞으면 넘어짐 약 3초", 8, COL["red"])


def s_push1(g, x, y):
    M = 10
    frame(g, x, y, "부딪치면 놀라 웅크린다", M)
    ground(g, x + 4, x + SW - 4, y + 112, COL["sand"], 6)
    hedgehog(g, x + 70, y + 112, 1.6, M, 1)
    pawn(g, x + 45, y + 112, ps(M))
    g.line(x + 52, y + 100, x + 60, y + 100, INK, 1, arrow=True)
    g.line(x + 98, y + 92, x + 132, y + 92, INK, 1, "3 2", arrow=True)
    hedgehog_ball(g, x + 160, y + 112, 1.6, M)
    note(g, x + 135, y + 70, "0.5초 몸을 떨고 웅크림")


def s_push2(g, x, y):
    M = 10
    frame(g, x, y, "웅크린 공은 밀면 구른다", M)
    ground(g, x + 4, x + SW - 4, y + 112, COL["sand"], 6)
    pawn(g, x + 50, y + 112, ps(M))
    hedgehog_ball(g, x + 80, y + 112, 1.6, M, roll=True)
    g.line(x + 98, y + 104, x + 170, y + 104, INK, 1.2, "4 3", arrow=True)
    pawn(g, x + 195, y + 112, ps(M), "b", fallen=True)
    note(g, x + 120, y + 70, "상대 쪽으로 굴려 넘어뜨린다")


def s_ele1(g, x, y):
    # top view of a corner of the board: two elephants, the squares they step on next showing dust
    M = 5.2
    frame(g, x, y, "위에서: 디딜 칸에 1.3초 먼저 흙먼지")
    x0, y0 = x + 14, y + 22
    sq = 5 * M
    for i in range(8):
        for j in range(3):
            g.rect(x0 + i * sq, y0 + j * sq, sq, sq, COL["wood"] if (i + j) % 2 == 0 else COL["cream"], INK, 0.4, 0, 0.8)
    for (ci, cj), (ni, nj) in (((1, 2), (2, 1)), ((5, 0), (6, 1))):
        dx, dy = x0 + (ni + 0.5) * sq, y0 + (nj + 0.5) * sq
        g.rect(x0 + ni * sq + 2, y0 + nj * sq + 2, sq - 4, sq - 4, COL["dust"], "#a8946a", 0.8, 0, 0.9, "3 2")
        dust(g, dx, dy + 6, 18)
        ex, ey = x0 + (ci + 0.5) * sq, y0 + (cj + 0.5) * sq
        g.rect(ex - 2.2 * M, ey - 1.6 * M, 4.4 * M, 3.2 * M, COL["ele"], INK, 1, 6)
        g.circle(ex + (2.3 if ni > ci else -2.3) * M, ey, 1.0 * M, COL["ele"], INK, 0.9)
        g.line(ex, ey, dx, dy, INK, 1, "3 2", arrow=True)
    tpawn(g, x0 + 3.5 * sq, y0 + 2.5 * sq)
    tpawn(g, x0 + 2.3 * sq, y0 + 1.5 * sq, "b")
    note(g, x0, y0 + 3 * sq + 12, "서쪽 문에서 판을 대각선으로 건넌다 (약 45 m, 코끼리 넷)", 8)
    g.text(x0 + 2.8 * sq, y0 + 1.25 * sq, "곧 밟힌다", 8, COL["red"], True)


def s_ele2(g, x, y):
    M = 9
    frame(g, x, y, "동쪽 벽: 먹는 코끼리의 안장 그물을 타고 오른다", M)
    gy = y + 122
    board_ground(g, x + 4, x + 150, gy, M)
    block(g, x + 150, x + SW - 4, gy, gy - 4.4 * M)
    trough(g, x + 205, gy - 4.4 * M, M, 2.4)
    elephant(g, x + 92, gy, M, 1, "up", net_side=True, saddle=True)
    pawn(g, x + 86, gy - 1.9 * M, ps(M))
    g.line(x + 76, gy - 2.6 * M, x + 76, gy - 4.0 * M, INK, 1, arrow=True)
    pawn(g, x + 165, gy - 4.4 * M, ps(M), "b")
    note(g, x + 8, y + 30, "그물(주황) = 잡히는 면 4.4 m · 3.7초")
    note(g, x + 8, y + 42, "등(4.4 m)을 지나 단으로 걸어 내린다")


def s_trunk1(g, x, y):
    M = 9
    frame(g, x, y, "코로 바닥의 건초를 감아 든다 — 코를 잡는다", M)
    gy = y + 122
    board_ground(g, x + 4, x + 150, gy, M)
    block(g, x + 175, x + SW - 4, gy, gy - 4.4 * M)
    elephant(g, x + 85, gy, M, 1, "down")
    pawn(g, x + 128, gy, ps(M))
    g.ellipse(x + 118, gy - 3, 8, 3, COL["hay"], INK, 0.6)
    note(g, x + 120, y + 50, "약 5초마다 · 한 번에 둘")


def s_trunk2(g, x, y):
    M = 9
    frame(g, x, y, "여물통까지 들어 올리면 손을 놓는다", M)
    gy = y + 122
    board_ground(g, x + 4, x + 150, gy, M)
    block(g, x + 150, x + SW - 4, gy, gy - 4.4 * M)
    trough(g, x + 200, gy - 4.4 * M, M, 2.4)
    elephant(g, x + 85, gy, M, 1, "up")
    pawn(g, x + 128, gy - 4.6 * M, ps(M))
    g.line(x + 138, gy - 5.4 * M, x + 160, gy - 4.6 * M, INK, 1, "3 2", arrow=True)
    note(g, x + 8, y + 30, "열두 명이면 벽 앞 줄이 약 25초")


def s_shuttle1(g, x, y):
    M = 9
    frame(g, x, y, "서남 문: 무릎 꿇은 코끼리에 올라탄다", M)
    gy = y + 122
    board_ground(g, x + 4, x + SW - 4, gy, M)
    elephant(g, x + 120, gy, M, 1, "down", net_side=True, saddle=True, kneel=True)
    pawn(g, x + 112, gy - 2.6 * M, ps(M))
    pawn(g, x + 60, gy, ps(M), "b")
    pawn(g, x + 40, gy, ps(M))
    note(g, x + 8, y + 30, "등에 여섯 · 20초마다 떠난다")


def s_shuttle2(g, x, y):
    M = 9
    frame(g, x, y, "동북 귀퉁이: 일어서면 등이 단 높이", M)
    gy = y + 122
    board_ground(g, x + 4, x + 160, gy, M)
    block(g, x + 160, x + SW - 4, gy, gy - 4.4 * M)
    elephant(g, x + 105, gy, M, 1, "down", saddle=True)
    for k in range(3):
        pawn(g, x + 88 + k * 14, gy - 4.55 * M, ps(M), "w" if k != 1 else "b")
    g.line(x + 140, gy - 5.6 * M, x + 172, gy - 5.2 * M, INK, 1, "3 2", arrow=True)
    note(g, x + 8, y + 30, "약 20초 실려만 간다")


def haha(g, x, y, M, gy):
    # the east tier (4.4) on the left at gy, the ha-ha (7.3 m), the north-east tier 4.4 m higher on the right
    lx = x + 92
    rx = lx + 7.3 * M
    block(g, x + 4, lx, gy + 10, gy)
    g.rect(lx, gy, rx - lx, 10, COL["dark"], "none", 0, 0, 0.45)
    block(g, rx, x + SW - 4, gy + 10, gy - 4.4 * M)
    note(g, lx + 6, gy + 8, "하하 7.3 m", 8, "#ffffff")
    return lx, rx


def s_roo1(g, x, y):
    M = 8
    frame(g, x, y, "웅크려 주머니를 벌린다 — 뛰어든다", M)
    gy = y + 110
    lx, rx = haha(g, x, y, M, gy)
    kangaroo(g, x + 72, gy, M, 1)
    dust(g, x + 40, gy, 16)
    note(g, x + 10, gy - 26, "꼬리 탕탕", 8, COL["red"], True)
    diver(g, x + 56, gy - 1.2 * M, ps(M), "w", -10)
    pawn(g, x + 22, gy, ps(M), "b")
    note(g, x + 8, y + 30, "주머니 입구는 무릎 위 0.6 m")
    note(g, x + 8, y + 42, "다이빙 · 점프로만 들어간다, 한 자리")


def s_roo2(g, x, y):
    M = 8
    frame(g, x, y, "하하를 넘어 한 단 위로, 숙여 쏟는다", M)
    gy = y + 110
    lx, rx = haha(g, x, y, M, gy)
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (lx - 10, gy - 20, (lx + rx) / 2, gy - 9 * M, rx + 20, gy - 4.4 * M - 20), "none", INK, 1, "4 3", arrow=True)
    kangaroo(g, (lx + rx) / 2 - 6, gy - 6.0 * M + 22, M, 1, False, rider="w", op=0.95)
    kangaroo(g, rx + 44, gy - 4.4 * M, M, 1, True, lean=True)
    pawn(g, rx + 74, gy - 4.4 * M, ps(M))
    note(g, x + 8, y + 30, "뛰기 1.3초 · 셋이 번갈아 2초마다")


def s_kick1(g, x, y):
    M = 8
    frame(g, x, y, "꼬리에 기대 두 뒷발로 찬다", M)
    gy = y + 110
    lx, rx = haha(g, x, y, M, gy)
    kangaroo(g, x + 40, gy, M, 1, False, lean=False)
    g.rect(x + 56, gy - 2, 18, 3, COL["red"], "none", 0)
    pawn(g, x + 65, gy, ps(M))
    note(g, x + 8, y + 30, "발 앞 칸에 서 있으면")


def s_kick2(g, x, y):
    M = 8
    frame(g, x, y, "걷어차여 하하 너머로 날아간다", M)
    gy = y + 110
    lx, rx = haha(g, x, y, M, gy)
    kangaroo(g, x + 40, gy, M, 1, False)
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (x + 66, gy - 14, (lx + rx) / 2, gy - 11 * M, rx + 30, gy - 4.4 * M - 4), "none", INK, 1, "4 3", arrow=True)
    diver(g, (lx + rx) / 2, gy - 8.2 * M, ps(M), "w", 20)
    note(g, x + 8, y + 30, "내리는 자리가 흩어진다")


def pen(g, x, y, M, gy):
    # the near north-east tier on the left, the giraffe pen (8 m, floor at 0) and the far tier with a trough
    lx = x + 62
    rx = lx + 8.0 * M + 2.0 * M
    block(g, x + 4, lx, gy, gy - 8.8 * M)
    ground(g, lx, rx, gy, COL["grass"], 4)
    block(g, rx, x + SW - 4, gy, gy - 8.8 * M)
    return lx, rx


def s_gir1(g, x, y):
    M = 5
    frame(g, x, y, "숙인 목이 다리 — 막 숙인 쪽으로 건넌다", M)
    gy = y + 126
    lx, rx = pen(g, x, y, M, gy)
    trough(g, rx + 12, gy - 8.8 * M, M, 2.4)
    giraffe(g, lx + 6, gy, M, 1, "up", op=0.45)
    giraffe(g, lx + 2.4 * M, gy, M, 1, "down", reach=(rx - lx - 4.3 * M) / M + 0.4)
    pawn(g, lx + 6.2 * M, gy - 8.9 * M, ps(M))
    pawn(g, x + 36, gy - 8.8 * M, ps(M), "b")
    note(g, x + 8, y + 26, "7초 먹고 4초 든다 · 둘이 번갈아")
    note(g, x + 8, y + 37, "목 폭 1.4 m · 길이 8 m")


def s_gir2(g, x, y):
    M = 5
    frame(g, x, y, "건초가 바닥나면 귀를 털고 1초 뒤 든다", M)
    gy = y + 126
    lx, rx = pen(g, x, y, M, gy)
    trough(g, rx + 12, gy - 8.8 * M, M, 2.4, full=False)
    giraffe(g, lx + 2.4 * M, gy, M, 1, "rising", reach=6.0)
    pawn(g, lx + 3.4 * M, gy - 9.4 * M, ps(M))
    g.line(lx + 4.6 * M, gy - 10.6 * M, lx + 3.9 * M, gy - 9.8 * M, INK, 1, arrow=True)
    pawn(g, lx + 6.6 * M, gy - 3.0 * M, ps(M), "b", fallen=True)
    g.line(lx + 7.2 * M, gy - 7.0 * M, lx + 7.0 * M, gy - 4.2 * M, COL["red"], 1, arrow=True)
    note(g, x + 8, y + 26, "등 쪽으로 미끄러짐 약 4초")
    note(g, rx - 4, gy - 2.8 * M, "우리 바닥 → 체크포인트 약 7초", 8, COL["red"])


def s_crane1(g, x, y):
    M = 5
    frame(g, x, y, "위에서: 이쪽 바구니 → 건너편 걸이로 목을 휘두른다")
    cx, cy = x + 122, y + 118
    g.rect(x + 8, y + 24, 60, 100, COL["stone"], INK, 0.8)
    g.rect(x + 176, y + 24, 60, 100, COL["stone"], INK, 0.8)
    g.rect(x + 68, y + 24, 108, 100, COL["grass"], INK, 0.6)
    g.path("M%.1f,%.1f A70,70 0 0 1 %.1f,%.1f" % (cx - 62, cy - 34, cx + 62, cy - 34), "none", INK, 1.2, "4 3", arrow=True)
    g.ellipse(cx, cy - 6, 16, 10, COL["gir"], INK, 1)
    g.line(cx, cy - 10, cx - 50, cy - 52, COL["gir"], 6)
    g.circle(cx - 52, cy - 55, 6, COL["gir"], INK, 1)
    tpawn(g, cx - 52, cy - 66)
    note(g, x + 10, y + 132, "바구니", 8)
    note(g, x + 186, y + 132, "높은 걸이", 8)


def s_crane2(g, x, y):
    M = 5
    frame(g, x, y, "뿔에 매달려 건너편에서 놓는다", M)
    gy = y + 126
    lx, rx = pen(g, x, y, M, gy)
    giraffe(g, lx + 4.0 * M, gy, M, 1, "up")
    pawn(g, lx + 7.0 * M, gy - 14.6 * M, ps(M))
    g.line(lx + 8.0 * M, gy - 14.4 * M, rx + 10, gy - 9.4 * M, INK, 1, "3 2", arrow=True)
    note(g, x + 8, y + 26, "캥거루에 이어 또 실려 가기")


def s_beach(g, x, y):
    # top view of the crabs' beach: the way runs left to right, the crab file walks sideways across it
    frame(g, x, y, "위에서: 게 넷이 한 줄로 옆걸음 — 틈(2 m)으로")
    g.rect(x + 8, y + 22, 170, 106, COL["sand"], INK, 0.6)
    g.rect(x + 178, y + 22, 60, 106, COL["water"], INK, 0.6)
    g.line(x + 8, y + 75, x + 236, y + 75, COL["red"], 1.6, "6 4", arrow=True)
    for k, cy in enumerate((y + 36, y + 58, y + 92, y + 114)):
        g.line(x + 108, y + 24, x + 108, y + 126, "#b49a6a", 0.8, "1 3")
        g.ellipse(x + 108, cy, 9, 6, COL["crab"], INK, 0.9)
        for side in (-1, 1):
            g.circle(x + 108 + side * 11, cy - 5, 2.6, COL["crab"], INK, 0.7)
    g.line(x + 124, y + 40, x + 124, y + 116, INK, 1, "3 2", arrow=True)
    g.line(x + 92, y + 116, x + 92, y + 40, INK, 1, "3 2", arrow=True)
    tpawn(g, x + 108, y + 75)
    tpawn(g, x + 60, y + 70, "b")
    g.circle(x + 196, y + 100, 9, COL["hip"], INK, 0.8)
    note(g, x + 14, y + 122, "모래의 옆걸음 자국 = 게가 쓰는 줄", 8)
    note(g, x + 118, y + 86, "틈", 8, COL["keep"], True)


def s_hippo(g, x, y):
    M = 8
    frame(g, x, y, "하마 등이 앞으로 물결처럼 — 뛰어 건넌다", M)
    wy = y + 104
    water(g, x + 4, x + SW - 4, wy, y + 132)
    xs = [x + 26, x + 70, x + 114, x + 158, x + 204]
    states = ["up", "up", "up", "rising", "down"]
    for hx, st in zip(xs, states):
        hippo(g, hx, wy, M, st)
    pawn(g, xs[1], wy - 1.0 * M, ps(M))
    diver(g, (xs[1] + xs[2]) / 2 + 4, wy - 2.0 * M, ps(M), "w", -5)
    pawn(g, xs[3] + 22, wy + 10, ps(M), "b", fallen=True)
    note(g, x + 8, y + 30, "4초 뜨고 2.5초 잠김 · 등 3 m, 틈 1.2 m")
    note(g, xs[3] - 18, wy - 20, "물방울", 8, COL["deep"], True)
    note(g, xs[4] - 10, wy - 26, "곧 뜸", 8, COL["deep"])
    note(g, x + 120, y + 52, "빠지면 모래톱 체크포인트 약 8초", 8, COL["red"])


def s_plank1(g, x, y):
    M = 9
    frame(g, x, y, "판자 다리 위로 작은 게가 옆걸음 — 뛰어넘는다", M)
    wy = y + 118
    water(g, x + 4, x + SW - 4, wy, y + 132)
    g.rect(x + 4, wy - 6, SW - 8, 6, COL["wood"], INK, 0.8)
    crab(g, x + 110, wy - 6, M, 0.6)
    crab(g, x + 180, wy - 6, M, 0.6)
    pawn(g, x + 110, wy - 6 - 1.2 * M, ps(M))
    g.line(x + 196, wy - 14, x + 220, wy - 14, INK, 1, "3 2", arrow=True)


def s_plank2(g, x, y):
    M = 9
    frame(g, x, y, "끝 하마가 하품 — 벌린 아래턱이 발판", M)
    wy = y + 118
    water(g, x + 4, x + SW - 4, wy, y + 132)
    hx = x + 150
    g.rect(x + 4, wy - 6, 70, 6, COL["wood"], INK, 0.8)
    g.path("M%.1f,%.1f A%.1f,%.1f 0 0 1 %.1f,%.1f Z" % (hx - 10, wy, 3.0 * M, 1.6 * M, hx + 6.0 * M - 10, wy), COL["hip"], INK, 1.1)
    g.path("M%.1f,%.1f L%.1f,%.1f L%.1f,%.1f L%.1f,%.1f Z" % (hx - 10, wy - 2, hx - 6.2 * M, wy - 4, hx - 6.2 * M, wy + 2, hx - 10, wy + 3), "#d98c9a", INK, 1)
    g.path("M%.1f,%.1f L%.1f,%.1f Q%.1f,%.1f %.1f,%.1f Z" % (hx - 6, wy - 1.2 * M, hx - 5.6 * M, wy - 6.0 * M, hx - 3.0 * M, wy - 6.8 * M, hx + 8, wy - 1.6 * M), COL["hip"], INK, 1.1)
    for k in range(3):
        g.rect(hx - 1.8 * M - k * 1.5 * M, wy - 9, 4, 6, "#ffffff", INK, 0.5)
    g.circle(hx + 1.0 * M, wy - 1.8 * M, 1.6, INK, INK, 0.4)
    pawn(g, hx - 3.6 * M, wy - 3, ps(M))
    g.line(hx - 6.8 * M, wy - 12, hx - 4.4 * M, wy - 12, INK, 1, "3 2", arrow=True)
    note(g, x + 8, y + 30, "3초 벌리고 3초 다문다")


def s_spare1(g, x, y):
    M = 8
    frame(g, x, y, "낙타: 침 자리가 먼저 젖는다 — 비켜 간다", M)
    gy = y + 120
    ground(g, x + 4, x + SW - 4, gy, COL["sand"], 6)
    camel(g, x + 60, gy, M)
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (x + 84, gy - 3.7 * M, x + 140, gy - 70, x + 180, gy), "none", COL["deep"], 1.4, "3 2", arrow=True)
    g.ellipse(x + 182, gy + 1, 18, 4, COL["water"], COL["deep"], 0.8)
    pawn(g, x + 150, gy, ps(M))


def s_spare2(g, x, y):
    M = 8
    frame(g, x, y, "코모도: 꼬리로 길을 쓴다 — 줄넘기", M)
    gy = y + 120
    ground(g, x + 4, x + SW - 4, gy, COL["sand"], 6)
    komodo(g, x + 150, gy, M, 1, -8)
    pawn(g, x + 70, gy - 12, ps(M))
    g.path("M%.1f,%.1f q-30,8 -60,0" % (x + 110, gy - 2), "none", INK, 1, "3 2", arrow=True)


IDEAS = [
    {"code": "가", "name": "굴러와 웅크리는 고슴도치", "beat": "① 고슴도치 길 (0 m)",
     "line": "언덕 굴에서 나온 고슴도치가 가시를 세우고 제 홈을 따라 굴러 내려와 길(폭 5 m)을 가로지른다. 난간에 부딪히면 웅크린 채 3초 버티다(헤지혹 포진) 펴서 종종걸음으로 언덕에 돌아간다.",
     "who": "고슴도치 넷 · 아기 여섯, 홈 여섯에서 번갈아", "act": "점프로 넘기(아기 공 0.6 m) · 큰 공(1.6 m) 피하기",
     "warn": "풀밭에 팬 홈 = 구르는 줄. 구르기 1초 전 홈 꼭대기에서 가시를 세운다",
     "scenes": (s_hog1, s_hog2),
     "risk": "대계단의 굴러오는 석상과 '구르는 것' 갈래 — 여기는 옆에서 가로지르고, 멈춘 공이 뛰어넘는 허들이 된다."},
    {"code": "나", "name": "가시 공 굴리기", "beat": "① 고슴도치 길 (0 m)",
     "line": "길을 건너다니는 고슴도치에 부딪히면 놀라 웅크려 가시 공이 된다. 공은 밀면 굴러서, 상대 쪽으로 굴려 넘어뜨릴 수 있다.",
     "who": "고슴도치 여섯, 길을 가로질러 오간다", "act": "밀기 · 피하기",
     "warn": "놀란 고슴도치는 0.5초 몸을 떨고 웅크린다",
     "scenes": (s_push1, s_push2),
     "risk": "굴린 공이 어디로 갈지 물리에 맡겨 판마다 들쭉날쭉하다. 몸싸움은 많아지지만 길이 무엇인지 흐려진다."},
    {"code": "다", "name": "대각선으로만 걷는 코끼리 · 그물 오르기", "beat": "② 판 → 동쪽 단 (0 → 4.4 m)",
     "line": "종이 울릴 때마다(2.5초) 판 위 코끼리 넷이 대각선으로 한 칸씩 쿵 걷는다(비숍의 옛 모습). 판을 건너면 동쪽 벽에서 건초를 먹는 코끼리의 안장 그물을 잡고 올라 등을 지나 단에 내린다.",
     "who": "코끼리 다섯 — 판의 넷이 걷고 벽의 하나는 먹는다", "act": "먼지 칸 읽고 건너기(박자) · 그물 벽타기 4.4 m",
     "warn": "디딜 칸에 1.3초 먼저 흙먼지. 밟히면 넘어져 약 3초",
     "scenes": (s_ele1, s_ele2),
     "risk": "서재의 '움직이는 체스 기물과 공격 칸'과 닮았다 — 여기는 디딜 한 칸만 알리고, 코끼리 몸이 장애물이며, 끝을 그 코끼리를 타고 오른다."},
    {"code": "라", "name": "코끼리 코 승강기", "beat": "② 동쪽 벽 (0 → 4.4 m)",
     "line": "벽의 코끼리가 바닥의 건초를 코로 감아 단의 여물통까지 들어 올린다(약 5초마다). 코에 매달리면 같이 올라가 단 위에서 놓는다. 컨셉의 '코를 내리면 실려 윗단으로'.",
     "who": "코끼리 하나", "act": "잡고 매달려 실려 오르기",
     "warn": "코를 내리기 전 귀를 펄럭인다",
     "scenes": (s_trunk1, s_trunk2),
     "risk": "한 번에 둘이라 열두 명이면 벽 앞 줄이 길다. 주방의 펌프 손잡이와 같은 '매달려 들려 오르기'. 쉬운 판의 코끼리로 쓴다."},
    {"code": "마", "name": "코끼리 등 셔틀", "beat": "② 판 (0 → 4.4 m)",
     "line": "코끼리 둘이 판의 긴 대각선(서남 문 ↔ 동북 귀퉁이)을 오간다. 문에서 무릎을 꿇으면 그물로 등에 오르고, 동북 귀퉁이에서 일어서면 등이 동쪽 단 높이라 걸어 내린다.",
     "who": "코끼리 둘", "act": "올라타기 · 실려 가기",
     "warn": "—",
     "scenes": (s_shuttle1, s_shuttle2),
     "risk": "한 번 타면 약 20초를 실려만 간다. 20초마다 떠나 평균 10초 기다린다. 판에서 손이 할 일이 없다."},
    {"code": "바", "name": "주머니로 다이빙", "beat": "③ 하하 건너 한 단 위 (4.4 → 8.8 m)",
     "line": "하하 가장자리의 캥거루 셋이 차례로 웅크려 주머니를 벌린다. 꼬리로 땅을 두 번 치면 하하를 넘어 윗단으로 껑충 뛰고, 앞으로 숙여 주머니 속 폰을 쏟은 뒤 돌아온다. 주머니는 한 자리.",
     "who": "캥거루 셋 — 약 2초마다 하나씩 떠난다", "act": "주머니로 다이빙(입구가 무릎 위라 걸어서는 못 들어간다) · 타기",
     "warn": "떠나기 1초 전 꼬리로 땅을 친다(먼지). 찬 주머니에 뛰어들면 튕겨 나온다",
     "scenes": (s_roo1, s_roo2),
     "risk": "마구간의 훈련 나이트(L자 도약 타고 건너기)와 같은 초반 칸 — 여기는 등이 아니라 주머니, 한 자리, 다이빙으로 들어간다."},
    {"code": "사", "name": "캥거루 뒷발 차기", "beat": "③ 하하 (4.4 → 8.8 m)",
     "line": "권투하는 캥거루가 꼬리에 기대 두 뒷발로 찬다. 발 앞의 칸에 서 있으면 하하 너머 윗단으로 걷어차여 날아간다.",
     "who": "캥거루 둘", "act": "자리 잡고 버티기 · 공중에서 방향 잡기",
     "warn": "차기 전 꼬리로 몸을 들어 올린다",
     "scenes": (s_kick1, s_kick2),
     "risk": "대연회장의 팀파니(튕겨 남)와 같은 갈래다. 내리는 자리가 흩어진다."},
    {"code": "아", "name": "숙인 목 다리", "beat": "④ 기린 우리 위 (8.8 m)",
     "line": "우리 바닥에 선 기린 둘(어깨 8.8 m)이 건너편 단의 여물통에 목을 수평으로 숙여 먹고(7초), 다 먹으면 들어 씹는다(4초). 둘이 번갈아 숙이니 막 숙인 쪽 목을 건넌다.",
     "who": "기린 둘 — 번갈아 먹는다", "act": "박자 보고 건너기 · 좁은 목(폭 1.4 m) 위 균형",
     "warn": "여물통 건초가 바닥나면 귀를 털고 1초 뒤 든다",
     "scenes": (s_gir1, s_gir2),
     "risk": "목이 들릴 때 위에 있으면 등 쪽으로 미끄러진다(약 4초). 옆으로 떨어지면 우리 바닥이라 체크포인트(약 7초)."},
    {"code": "자", "name": "기린 목 크레인", "beat": "④ 기린 우리 (8.8 m)",
     "line": "기린이 이쪽 바구니에서 잎을 뜯어 건너편 높은 걸이로 목을 옆으로 휘둘러 옮긴다. 뿔(오시콘)에 매달려 건너편에서 놓는다.",
     "who": "기린 하나", "act": "매달려 실려 가기",
     "warn": "—",
     "scenes": (s_crane1, s_crane2),
     "risk": "바로 앞 캥거루에 이어 또 실려 가기다. 대연회장의 왈츠(옷깃 잡고 실려 가기)와 같다."},
    {"code": "차", "name": "게 모래톱 · 하마 등 징검다리", "beat": "⑤ 게와 하마 (8.8 m)",
     "line": "연못 앞 모래톱에서 게 넷이 한 줄로 옆걸음질하며 길을 가로질러 오간다. 연못에서는 하마 다섯이 앞에서부터 차례로 등을 내밀고(4초) 가라앉는다(2.5초) — 물결처럼 앞으로 가는 등을 따라 뛰어 건넌다. 끝 하마는 하품하듯 입을 벌렸다 닫는다.",
     "who": "게 넷 · 하마 다섯", "act": "틈 노리기 · 점프 징검다리",
     "warn": "게는 모래에 옆걸음 자국, 하마는 뜨기 1초 전 물방울 · 잠기기 1초 전 콧김",
     "scenes": (s_beach, s_hippo),
     "risk": "물 위 발판은 수로 정원의 출렁 발판과 같은 갈래 — 여기는 하마가 물결처럼 차례로 떠 박자가 눈에 보인다. 물에 빠지면 약 8초."},
    {"code": "카", "name": "게 다리 · 하품하는 하마 문", "beat": "⑤ 게와 하마 (8.8 m)",
     "line": "연못을 건너는 낮은 판자 다리 위로 작은 게(0.6 m)들이 옆걸음으로 오간다 — 뛰어넘는다. 다리 끝에서 큰 하마가 입을 쩍 벌렸다 닫는다. 벌린 아래턱이 건너편으로 가는 발판이다.",
     "who": "게 여섯 · 하마 하나", "act": "점프로 넘기 · 틈 노리기",
     "warn": "하품 1초 전 콧구멍을 벌린다",
     "scenes": (s_plank1, s_plank2),
     "risk": "게 넘기가 ① 고슴도치의 아기 공 넘기와 같다. 하마가 문 하나뿐이다."},
    {"code": "타", "name": "예비 동물을 쓴다면", "beat": "① 자리 대신",
     "line": "낙타: 되새김질하다 '퉤' 침을 뱉어 밀어낸다 — 침 자리가 먼저 젖는다. 코모도왕도마뱀: 느릿느릿 길을 가로지르며 꼬리로 쓴다 — 줄넘기. 큰 새: 구조 A에는 횃대가 없어 쓰지 않는다.",
     "who": "낙타 · 코모도", "act": "피하기 · 줄 넘기",
     "warn": "젖은 자리 · 꼬리를 드는 몸짓",
     "scenes": (s_spare1, s_spare2),
     "risk": "코모도의 꼬리는 깃발 연무뜰의 게양 줄 넘기와 같다. 낙타 침은 대계단의 바람처럼 밀어낸다."},
]
RECOMMENDED = ("가", "다", "바", "아", "차")

CLASH = [
    ("앞 · ① 고슴도치 길 (폭 5 m)", "출발 12초 뒤 — 열두 명이 아직 뭉친 채 좁은 길로 들어온다",
     "굴러오는 홈 앞으로 밀면 가시 공에 맞아 넘어진다", "미는 사람도 같은 홈 앞에 선다", "약 3초"),
    ("앞 · ② 판의 먼지 칸", "코끼리 사이 빈 칸에 몰려 다음 종을 기다린다",
     "먼지가 인 칸으로 밀면 코끼리에 밟혀 넘어진다", "먼지 칸 곁에 서야 밀 수 있다", "약 3초"),
    ("가운데 · ③ 캥거루 주머니 셋", "주머니는 한 자리, 2초마다 하나씩 떠난다",
     "주머니 앞에서 밀치면 하하로 떨어진다", "미는 사람도 하하 가장자리에 선다", "약 5초 (동쪽 단 체크포인트)"),
    ("가운데 · ④ 기린 목 (폭 1.4 m)", "목 하나에 한 줄로 서고, 목이 들리기 전에 건너려 서두른다",
     "목 위에서 밀면 우리 바닥(8.8 m 아래)으로 떨어진다", "미는 사람도 좁은 목 위", "약 7초 (북동 단 체크포인트)"),
    ("뒤 · ⑥ 오랑우탄 손 앞 (고르는 판)", "아무도 안 해 본 손 앞에서 누가 먼저 할지 버틴다",
     "안 해 본 손에 상대를 밀어 넣는다 — 틀리면 그 사람만 한 단 아래로", "판이 좁아(3.2 m) 미는 사람도 같이 손에 들어갈 수 있다(손에 둘)", "약 7초"),
]


# ---------------------------------------------------------------- sheet 1: ideas
def plan_map(g, x0, y0, scale=2.6):
    opt = load_option()
    cx, cz, r = opt["room"]["circle"]
    X = lambda px: x0 + (px - (cx - r)) * scale
    Z = lambda pz: y0 + ((cz + r) - pz) * scale
    g.circle(X(cx), Z(cz), r * scale, COL["slate"], "#4f5c58", 1.5, 0.35)
    for t in opt["things"]:
        fill = t.get("fill", "stone")
        col = FILL.get(fill, COL["stone"]) if fill != "none" else "none"
        op = t.get("opacity", 1.0)
        if "poly" in t:
            pts = [(X(p[0]), Z(p[1])) for p in t["poly"]]
            if fill == "none":
                g.path("M" + " L".join("%.1f,%.1f" % p for p in pts), "none", COL["iron"], 1.0)
            else:
                g.poly(pts, col, "#4a3a2a", 0.5, op)
        elif "rect" in t:
            a, b, c, e = t["rect"]
            g.rect(X(a), Z(e), (b - a) * scale, (e - c) * scale, col, "#4a3a2a", 0.3, 0, op)
        elif "circle" in t and t["circle"][2] > 0.5:
            px, pz, rr = t["circle"]
            g.circle(X(px), Z(pz), rr * scale, col, "#4a3a2a", 0.6, op)
    pts = opt["way"]
    g.path("M" + " L".join("%.1f,%.1f" % (X(p[0]), Z(p[2])) for p in pts), "none", COL["red"], 2.2)
    for n, (i, _name) in enumerate(opt["beats"]):
        p = pts[i]
        g.circle(X(p[0]), Z(p[2]), 7.5, "#ffffff", COL["red"], 1.5)
        g.text(X(p[0]), Z(p[2]) + 3.5, "①②③④⑤⑥"[n], 9, COL["red"], True, "middle")
    g.text(X(0), Z(0) + 14, "입구", 10, INK, False, "middle")
    g.text(X(pts[-1][0]), Z(pts[-1][2]) - 6, "출구", 10, INK, True, "middle")
    yy = Z(cz - r) + 22
    g.line(X(cx - r), yy, X(cx - r) + 10 * scale, yy, INK, 2)
    g.text(X(cx - r) + 10 * scale + 5, yy + 4, "10 m", 9, INK)
    g.text(X(cx - r) + 10 * scale + 40, yy + 4, "북쪽이 위", 9, COL["note"])


def clash_panel(g0, x, y, w):
    g = Svg(0, 0)
    g.text(x + 14, y + 26, "두 팀이 부딪치는 자리 (권하는 짝으로)", 17, INK, True)
    cols = [("지점", 14, 17), ("왜 뭉치나", 230, 24), ("밀거나 잡으면", 510, 24), ("민 사람의 위험", 790, 22), ("밀려난 값", 1060, 14)]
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
    g.lines(x + 14, yy + 4, "앞 · 가운데 · 뒤에 고루 다섯. 미는 사람도 같은 위험한 자리에 서고, 밀려나도 3 ~ 7초 안쪽이다. 코스 1은 전원 폰이라 밀치기와 일으키기뿐이다. "
            "테스트 지표: 6 대 6에서 주머니 앞 밀치기와 오랑우탄 손 밀어 넣기가 판마다 한 번 넘게 일어나는가.", 130, 11, COL["note"])
    bottom = g.lines(x + 14, yy + 4, "", 130) + 26 + (11 + 5) * 2
    g0.rect(x, y, w, bottom - y, "#ffffff", "#9a8f80", 1, 8)
    g0.out.extend(g.out)
    return bottom


def time_strip(g, x, y, w):
    g.text(x, y, "권하는 짝으로 달려 보면 (손계산 · 장치 몫은 짐작)", 17, INK, True)
    px = (w - 40) / 200.0
    bx, by, bh = x, y + 40, 34
    g.rect(bx + 150 * px, by - 14, 30 * px, bh + 28, "#e6f1df", "none", 0)
    g.text(bx + 165 * px, by - 18, "목표 150 ~ 180초", 10, COL["keep"], True, "middle")
    cur = bx
    for i, (label, dist, run, device, up, extra, add) in enumerate(TIMES):
        g.rect(cur, by, run * px, bh, "#f4ecd8" if i % 2 == 0 else "#ebe0c6", INK, 0.8)
        if up:
            g.rect(cur + run * px, by, up * px, bh, COL["violet"], INK, 0.8, 0, 0.55)
        if extra:
            g.rect(cur + (run + up) * px, by, extra * px, bh, COL["orange"], INK, 0.8, 0, 0.75)
        seg = (run + up + extra) * px
        g.text(cur + seg / 2, by + 21, label if seg > 70 else label.split(" ")[0], 10, INK, True, "middle")
        g.text(cur + seg / 2, by + bh + 16, "%d초" % round(run + up + extra), 9, COL["note"], False, "middle")
        if device:
            g.text(cur + seg / 2, by + bh + 32 + (13 if i % 2 else 0), device, 9, "#8a3a12", False, "middle")
        cur += seg
    g.rect(cur, by, A_ALONE * px, bh, "none", COL["red"], 1.4, 0, 1, "4 3")
    g.text(cur + A_ALONE * px / 2, by + 21, "+%d" % round(A_ALONE), 10, COL["red"], True, "middle")
    for t, lab, col in ((SOLO, "보통 한 명 %d초" % round(SOLO), INK), (SOLO * CROWD, "열두 명 ×1.12 → %d초" % round(SOLO * CROWD), "#2f6f4e")):
        g.line(bx + t * px, by - 8, bx + t * px, by + bh + 66, col, 1.6, "2 2")
        g.text(bx + t * px + (4 if t > SOLO else -4), by + bh + 80, lab, 11, col, True, "start" if t > SOLO else "end")
    g.lines(x, by + bh + 104, "달리는 길 %d m(구조 A에서 탈것 · 벽 구간을 뺀 길)를 초당 %.1f m로 %d초 + 동물이 실어 올리기와 그물 벽타기(보라) %d초 "
            "+ 장치 몫(주황) %.1f초. 빨간 점선은 선두 혼자 오랑우탄 계단에서 평균 더 잃는 %d초(구간의 %d %%)로, 보통 한 명의 합에는 넣지 않는다. "
            "합은 목표의 아래 끝이다 — 첫 회색 상자는 늘 '너무 쉽다'였으니 밀도를 올릴 손잡이를 문서에 적었다."
            % (round(RUN_M), RUN, round(RUN_M / RUN), round(UP), EXTRA, round(A_ALONE), round(100 * A_ALONE / SOLO)), 150, 11, COL["note"])
    return by + bh + 140


def sheet_ideas(path):
    W, cw, ch, gap = 1600, 505, 372, 12
    rows = (len(IDEAS) + 2) // 3
    top = 450
    H = top + rows * (ch + 14) + 300 + 260
    g = Svg(W, H)
    g.text(30, 40, "1-7 왕실 동물원 (구조 A 구덩이를 건너) — 동물 장치 아이디어 열둘", 24, INK, True)
    g.text(30, 64, "제안 스케치 · 설계를 그린 것이지 게임 화면이 아니다 · 숫자는 손계산 · 사람이 달려 본 적 없음 · 동물은 '왕실 거대 품종'(코끼리 등 4.4 m) · "
                   "흰 폰 = 백 팀, 검은 폰 = 흑 팀 · 주황 = 잡는 면 · 장면마다 아래 오른쪽에 자", 12, COL["note"])
    plan_map(g, 30, 84, 2.75)
    tx = 360
    g.text(tx, 104, "비트 자리마다 들어갈 수 있는 아이디어 — 종이 울리면 동물들이 제 행마대로 한 수씩 둔다", 15, INK, True)
    rows_t = [("① 고슴도치 길 (서쪽 언덕 밑, 0 m)", "가 굴러와 웅크리는 고슴도치 · 나 가시 공 굴리기 · (예비) 타 낙타 · 코모도"),
              ("② 체스판 구덩이 → 동쪽 단 (0 → 4.4 m)", "다 대각 코끼리 · 그물 오르기 · 라 코끼리 코 승강기 · 마 코끼리 등 셔틀"),
              ("③ 하하 건너 북동 단 (4.4 → 8.8 m)", "바 주머니로 다이빙 · 사 캥거루 뒷발 차기"),
              ("④ 기린 우리 위 (8.8 m)", "아 숙인 목 다리 · 자 기린 목 크레인"),
              ("⑤ 모래톱과 하마 연못 (8.8 m)", "차 게 모래톱 · 하마 등 징검다리 · 카 게 다리 · 하품하는 하마 문"),
              ("⑥ 오랑우탄 체스 탁자 (8.8 → 13.2 m)", "따라붙는 구간 후보 ㄱ 어느 손? 승격 계단 · ㄴ 세 오랑우탄의 탁자 · ㄷ 정글짐 (다음 그림)")]
    for i, (a, b) in enumerate(rows_t):
        yy = 132 + i * 27
        g.rect(tx, yy - 17, 1210, 25, "#f3ecdc" if i % 2 == 0 else PAPER, "none", 0)
        g.text(tx + 8, yy, a, 13, INK, True)
        g.text(tx + 330, yy, b, 13)
    g.text(tx, 312, "권하는 짝: ① 가 · ② 다 · ③ 바 · ④ 아 · ⑤ 차 · ⑥ 따라붙는 구간 ㄱ", 15, "#8a3a12", True)
    g.lines(tx, 334, "손이 하는 일: 뛰어넘기 · 피하기 → 먼지 칸 읽고 건너기 · 그물 벽타기 → 다이빙 · 타기 → 박자 · 균형 → 틈 노리기 · 징검다리 점프 → 고르기 · 실려 오르기. "
                     "오르는 세 곳이 손 벽타기(코끼리 그물) · 다이빙해 타기(캥거루) · 골라서 실려 오르기(오랑우탄)로 갈린다. 같은 초반 칸의 수로 정원 · 마차뜰 · 성벽길 · 마구간 · 연무뜰과 대표 장치가 겹치지 않게 골랐다.", 112, 12, INK)
    g.text(tx, 392, "생각했다가 뺀 것: 코끼리 물대포(서재의 공격 칸 · 작전실의 공기 대포) · 코끼리 진흙 목욕(초반 칸에 새 바닥 규칙) · 캥거루 권투(길이 되지 않는다) · 기린 혀(그림으로 안 읽힌다)", 11, COL["note"])
    g.text(tx, 409, "· 하마 입속 굴(닫힌 곳 · 지나가는 구멍) · 게가 하마 등을 옆으로 건너다님(박자 둘을 같이 읽는다) · 큰 새 횃대(구조 A에 횃대가 없다) · 고슴도치 비탈을 길로(구르는 쪽으로 뛰어내리는 지름길)", 11, COL["note"])
    for i, idea in enumerate(IDEAS):
        cx = 30 + (i % 3) * (cw + gap)
        cy = top + (i // 3) * (ch + 14)
        rec = idea["code"] in RECOMMENDED
        g.rect(cx, cy, cw, ch, "#fffaf0" if rec else "#ffffff", "#c9a23f" if rec else "#9a8f80", 2 if rec else 1, 8)
        g.text(cx + 14, cy + 26, "%s  %s%s" % (idea["code"], idea["name"], "  (권함)" if rec else ""), 16, INK, True)
        g.text(cx + cw - 14, cy + 44, idea["beat"], 11, COL["red"], True, "end")
        yl = g.lines(cx + 14, cy + 62, idea["line"], 46, 11, "#4a4036")
        s1, s2 = idea["scenes"]
        sy = max(cy + 112, yl - 2)
        s1(g, cx + 6, sy)
        s2(g, cx + 254, sy)
        yy = sy + SH + 18
        for lab, key in (("누가 하나", "who"), ("폰이 하는 것", "act"), ("먼저 보이는 것", "warn"), ("걸리는 점", "risk")):
            g.text(cx + 14, yy, lab, 11, "#8a3a12" if lab == "걸리는 점" else "#2f6f4e", True)
            yy = g.lines(cx + 108, yy, idea[key], 36, 11) + 3
    yb = top + rows * (ch + 14) + 6
    yb = clash_panel(g, 30, yb, W - 60) + 30
    g.h = H = int(time_strip(g, 30, yb, W - 60) + 30)
    g.save(path)
    return W, H


# ---------------------------------------------------------------- sheet 2: the catch-up candidates
CW, CH = 300, 178


def cframe(g, x, y, title, M):
    g.rect(x, y, CW, CH, COL["sky"], "#9a8f80", 1)
    g.text(x + 6, y + 14, title, 11, COL["note"], True)
    ruler(g, x + CW - 10 - 5 * M, y + CH - 5, M, 5)


def stair_side(g, x, gy, M, steps=4, w=2.6):
    # the stepped chess table in side view: step k is k x 1.1 m up and w m deep; returns the step tops
    tops = []
    for k in range(steps + 1):
        top = gy - k * 1.1 * M
        x0 = x + k * w * M
        g.rect(x0, top, (steps + 1 - k) * w * M, 1.1 * M if k else 4, COL["cream"] if k % 2 == 0 else COL["wood"], INK, 0.7)
        tops.append((x0, top))
    return tops


def c_a1(g, x, y):
    M = 13
    cframe(g, x, y, "① 고른다 — '어느 손?'", M)
    gy = y + 150
    ground(g, x + 4, x + CW - 4, gy, COL["cream"], 6)
    orangutan(g, x + 150, gy, M, ("cup", "cup"))
    pawn(g, x + 150 - 2.6 * M, gy - 0.3 * M, ps(M))
    g.line(x + 72, gy - 6, x + 104, gy - 6, INK, 1, arrow=True)
    pawn(g, x + 40, gy, ps(M), "b")
    note(g, x + 8, y + 32, "두 손은 똑같다", 10, INK, True)
    note(g, x + 8, y + 46, "몸이 손바닥에 다 들어가야 쥔다", 10)


def c_a2(g, x, y):
    M = 9
    cframe(g, x, y, "② 틀리면 — 한 단 아래로, 약 7초", M)
    gy = y + 160
    tops = stair_side(g, x + 10, gy, M, 4, 2.6)
    for k in range(4):
        x0, top = tops[k + 1]
        g.circle(x0 + 0.5 * M, top - 1.7 * M, 1.2 * M, COL["ora"], INK, 0.9)
        g.circle(x0 + 0.5 * M, top - 3.2 * M, 0.6 * M, "#c8743e", INK, 0.8)
    x2, t2 = tops[2]
    x1, t1 = tops[1]
    pawn(g, x1 + 0.6 * M, t1, ps(M), "w", fallen=True)
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (x2 + 1.5 * M, t2 - 2.0 * M, x2 - 0.8 * M, t2 - 6.0 * M, x1 + 1.2 * M, t1 - 2.2 * M), "none", COL["red"], 1.3, arrow=True)
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (x2 + 1.5 * M, t2 - 2.4 * M, x2 + 3.0 * M, t2 - 7.0 * M, tops[3][0] + 1.0 * M, tops[3][1] - 2.4 * M), "none", COL["keep"], 1.1, "4 3", arrow=True)
    note(g, x + 8, y + 32, "맞으면 한 단 위로 2.8초 (초록)", 10, COL["keep"])
    note(g, x + 8, y + 46, "틀리면 아래 단에 내려놓는다 (빨강)", 10, COL["red"])
    note(g, x + 8, y + 60, "→ 아래 오랑우탄이 아는 손으로 다시 올려 준다", 9)
    g.rect(tops[4][0] + 2.6 * M, gy - 4.4 * M - 6, 1.8 * M, 6, COL["gold"], INK, 0.8)


def c_a3(g, x, y):
    M = 13
    cframe(g, x, y, "③ 남는 것 — 판 내내 정답 손만 내민다", M)
    gy = y + 150
    ground(g, x + 4, x + CW - 4, gy, COL["cream"], 6)
    orangutan(g, x + 150, gy, M, ("scratch", "full"))
    for k in range(3):
        pawn(g, x + 150 + 2.6 * M + 24 + k * 16, gy, ps(M), "b" if k == 1 else "w")
    note(g, x + 8, y + 32, "다른 손은 머리를 긁는다", 10, INK, True)
    note(g, x + 8, y + 46, "연못에서도 '팔 하나'가 보인다", 10)


def c_b1(g, x, y):
    M = 8
    cframe(g, x, y, "① 고른다 — 금테 칸 셋", M)
    gy = y + 150
    g.rect(x + 20, gy - 1.0 * M, CW - 40, 1.0 * M, COL["wood"], INK, 0.8)
    for k in range(3):
        ox = x + 60 + k * 90
        orangutan(g, ox, gy - 1.0 * M, M, ("rest", "rest"))
        g.rect(ox - 1.25 * M, gy + 2, 2.5 * M, 6, COL["gold"], INK, 0.8)
    pawn(g, x + 150, gy + 2, ps(M))
    pawn(g, x + 110, gy + 12, ps(M), "b")
    note(g, x + 8, y + 32, "칸에 오르면 그 오랑우탄이 집는다", 10)


def c_b2(g, x, y):
    M = 8
    cframe(g, x, y, "② 틀리면 — '잡힌 기물' 바구니로, 약 8초", M)
    gy = y + 150
    g.rect(x + 20, gy - 1.0 * M, 200, 1.0 * M, COL["wood"], INK, 0.8)
    orangutan(g, x + 120, gy - 1.0 * M, M, ("rest", "lift"))
    pawn(g, x + 120 + 2.2 * M, gy - 6.0 * M, ps(M))
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (x + 150 + 2.2 * M, gy - 7.0 * M, x + 250, gy - 90, x + 258, gy - 30), "none", COL["red"], 1.2, arrow=True)
    g.path("M%.1f,%.1f L%.1f,%.1f L%.1f,%.1f L%.1f,%.1f Z" % (x + 240, gy - 26, x + 284, gy - 26, x + 278, gy, x + 246, gy), "#c9a56a", INK, 1)
    note(g, x + 8, y + 32, "바구니가 기울어 첫 판 앞에 쏟는다", 10)


def c_b3(g, x, y):
    M = 8
    cframe(g, x, y, "③ 남는 것 — 잎 모자 · 바나나", M)
    gy = y + 150
    g.rect(x + 20, gy - 1.0 * M, CW - 40, 1.0 * M, COL["wood"], INK, 0.8)
    for k, (leaf, ban) in enumerate(((True, False), (False, True), (True, False))):
        orangutan(g, x + 60 + k * 90, gy - 1.0 * M, M, ("rest", "rest"), leaf=leaf, banana=ban)
    for k in range(3):
        pawn(g, x + 150 - 10 + k * 10, gy + 14, ps(M), "w" if k % 2 == 0 else "b")
    note(g, x + 8, y + 32, "틀린 쪽은 잎을 얹고, 맞은 쪽은 먹는다", 10)


def c_c1(g, x, y):
    M = 9
    cframe(g, x, y, "① 고른다 — 그물 세 줄 중 하나를 오른다", M)
    gy = y + 165
    block(g, x + 20, x + CW - 20, gy, gy - 4.4 * M - 8, COL["stone"])
    for k in range(3):
        cx = x + 70 + k * 80
        net(g, cx - 1.4 * M, gy - 4.4 * M, cx + 1.4 * M, gy, 6)
        g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (cx - 1.6 * M, gy - 2.0 * M, cx, gy - 1.0 * M, cx + 1.6 * M, gy - 2.0 * M), "none", "#7a5a3a", 2)
        g.ellipse(cx, gy - 2.3 * M, 1.2 * M, 0.5 * M, COL["ora"], INK, 0.9)
        g.circle(cx + 1.0 * M, gy - 2.6 * M, 0.45 * M, "#c8743e", INK, 0.8)
    pawn(g, x + 150, gy - 1.0 * M, ps(M))
    note(g, x + 8, y + 32, "해먹(10.4 m)까지 오르면 잡는다", 10)


def c_c2(g, x, y):
    M = 9
    cframe(g, x, y, "② 틀리면 — 발치 건초 더미로, 약 6초", M)
    gy = y + 165
    block(g, x + 20, x + CW - 20, gy, gy - 4.4 * M - 8, COL["stone"])
    cx = x + 150
    net(g, cx - 1.4 * M, gy - 4.4 * M, cx + 1.4 * M, gy, 6)
    g.ellipse(cx, gy - 2.3 * M, 1.2 * M, 0.5 * M, COL["ora"], INK, 0.9)
    g.ellipse(cx + 3.4 * M, gy - 0.3 * M, 2.0 * M, 0.6 * M, COL["hay"], INK, 0.8)
    pawn(g, cx + 3.4 * M, gy - 0.6 * M, ps(M), "w", fallen=True)
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (cx + 1.0 * M, gy - 2.8 * M, cx + 3.0 * M, gy - 4.0 * M, cx + 3.2 * M, gy - 1.2 * M), "none", COL["red"], 1.2, arrow=True)
    note(g, x + 8, y + 32, "떼어서 떨군다 (2 m, 다치지 않는다)", 10)


def c_c3(g, x, y):
    M = 9
    cframe(g, x, y, "③ 남는 것 — 돌아누워 잎을 덮는다", M)
    gy = y + 165
    block(g, x + 20, x + CW - 20, gy, gy - 4.4 * M - 8, COL["stone"])
    for k in range(3):
        cx = x + 70 + k * 80
        net(g, cx - 1.4 * M, gy - 4.4 * M, cx + 1.4 * M, gy, 6)
        g.ellipse(cx, gy - 2.3 * M, 1.2 * M, 0.5 * M, COL["ora"], INK, 0.9)
        if k != 1:
            g.path("M%.1f,%.1f q%.1f,%.1f %.1f,0 z" % (cx - 1.3 * M, gy - 2.4 * M, 1.3 * M, -1.4 * M, 2.6 * M), COL["leaf"], INK, 0.8)
    pawn(g, x + 150, gy - 4.4 * M - 8, ps(M))
    note(g, x + 8, y + 32, "맞은 줄만 손이 나온다", 10)


CANDIDATES = [
    {"code": "ㄱ", "name": "어느 손? — 승격 계단 (권함)", "rec": True,
     "line": "체스에서 흑백을 정할 때 두 주먹에 폰을 숨기고 '어느 손?' 하고 묻는다. 연못 끝에서 전망대까지 네 단의 계단 탁자(단마다 1.1 m)가 있고, 단마다 오랑우탄이 오목하게 오므린 두 손을 판 위에 내민다. 맞는 손은 한 단 위로, 넷째의 맞는 손은 전망대 위(승격)로 올려 준다.",
     "scenes": (c_a1, c_a2, c_a3),
     "nums": [("선택", "넷 (둘 중 하나씩)"), ("한 번 틀린 값", "약 %d초 (한 단 아래 → 아는 손으로 다시)" % WRONG_COST),
              ("선두 혼자면", "평균 %d초 더 (구간의 %d %%) · 한 번도 안 틀릴 확률 %d %%" % (round(A_ALONE), round(100 * A_ALONE / SOLO), round(100 * A_CLEAN))),
              ("10초 앞선 선두", "나갈 때 기대 %.1f초 · 따라잡히는 판 %d %%" % (A_GAP, round(100 * A_CAUGHT))),
              ("다 드러난 뒤", "단마다 손에 들어가 %.1f초 · 한 손에 둘" % (HAND_JOIN + HAND_PASS)),
              ("버티기 · 길목", "6초 아무도 안 들면 판의 가장 가까운 폰을 집어 아무 손에나 쥔다 · 손은 누구든 옮겨 막을 수 없다"),
              ("구제 때", "두 손 다 펴고 바나나를 얹는다 — 어느 손이든 올린다"),
              ("걸리는 점", "선택이 넷이라 스킬의 5 ~ 7보다 적다(다섯째를 두면 단 0.88 m, 선두 %d초 · %d %%). 셋이면 따라잡히는 판 %d %%로 기준에 못 미친다." % (round(A5[3] * WRONG_COST), round(100 * A5[1]), round(100 * A3[1])))]},
    {"code": "ㄴ", "name": "세 오랑우탄의 탁자 — 두 판 (컨셉 그대로)", "rec": False,
     "line": "첫 판(8.8 m) 건너편에 오랑우탄 셋이 앉고, 저마다 앞에 금테 칸이 있다. 칸에 오르면 그 오랑우탄이 집어 맞으면 둘째 판(11.0 m)에, 틀리면 탁자 옆 '잡힌 기물' 바구니에 넣는다. 둘째 판의 셋 중 맞는 하나가 전망대에 놓는다.",
     "scenes": (c_b1, c_b2, c_b3),
     "nums": [("선택", "둘 (셋 중 하나씩)"), ("한 번 틀린 값", "약 %d초 (바구니가 그 판 앞에 쏟는다)" % B_COST),
              ("선두 혼자면", "평균 %d초 더 (%d %%) · 한 번도 안 틀릴 확률 %d %%" % (round(B_ALONE), round(100 * B_ALONE / SOLO), round(100 * B_CLEAN))),
              ("10초 앞선 선두", "나갈 때 기대 %.1f초 · 따라잡히는 판 %d %%" % (B_GAP, round(100 * B_CAUGHT))),
              ("다 드러난 뒤", "칸 하나에 한 명, 집어 놓는 데 약 3초 — 줄이 길다"),
              ("구제 때", "셋 모두 전망대 쪽에 놓아 준다 (컨셉)"),
              ("걸리는 점", "선택이 둘뿐이라 운 좋은 선두(%d %%)가 그냥 지나간다. 오랑우탄 여섯. 열둘이 뭉치면 마지막이 약 30초 기다린다." % round(100 * B_CLEAN))]},
    {"code": "ㄷ", "name": "오랑우탄 정글짐 — 골라서 오르기", "rec": False,
     "line": "전망대 받침 벽(8.8 → 13.2 m)에 밧줄 그물 세 줄. 줄마다 가운데 해먹에 오랑우탄이 누워 있다. 한 줄을 골라 해먹까지 오르면 맞는 오랑우탄은 위 칸 해먹으로 끌어 올리고(다시 셋 중 하나), 틀린 오랑우탄은 떼어서 발치 건초 더미에 떨군다.",
     "scenes": (c_c1, c_c2, c_c3),
     "nums": [("선택", "둘 (셋 중 하나씩)"), ("한 번 틀린 값", "약 %d초 (떨어져 다시 오르기)" % C_COST),
              ("선두 혼자면", "평균 %d초 더 (%d %%) · 한 번도 안 틀릴 확률 %d %%" % (round(C_ALONE), round(100 * C_ALONE / SOLO), round(100 * C_CLEAN))),
              ("10초 앞선 선두", "나갈 때 기대 %.1f초 · 따라잡히는 판 %d %%" % (C_GAP, round(100 * C_CAUGHT))),
              ("좋은 점", "오르는 세 곳 중 하나가 손 벽타기가 된다"),
              ("구제 때", "세 오랑우탄이 다 끌어 올린다"),
              ("걸리는 점", "선택이 둘. 그물에 매달린 사람은 밀리지 않아 부딪칠 일이 적다. 오르기와 매달려 기다리기에 스테미나를 쓴다.")]},
]


def stair_plan(g, x, y):
    # top view of where the stair goes: the pool's end, four steps along the way, the observatory
    g.text(x, y, "어디에 — 연못 끝에서 전망대 받침까지 (위에서, 약 13 m)", 13, INK, True)
    y0 = y + 34
    s = 9.0
    g.rect(x, y0, 3 * s, 7 * s, COL["water"], INK, 0.6)
    g.text(x + 1.5 * s, y0 + 7 * s + 12, "연못", 9, COL["note"], False, "middle")
    for k in range(4):
        x0 = x + 3 * s + k * 3.2 * s
        g.rect(x0, y0 + 0.5 * s, 3.2 * s, 6 * s, COL["cream"] if k % 2 == 0 else COL["wood"], INK, 0.7)
        g.circle(x0 + 1.6 * s, y0 - 0.6 * s, 1.1 * s, COL["ora"], INK, 0.8)
        g.text(x0 + 1.6 * s, y0 + 7 * s + 12, "%.1f m" % (8.8 + 1.1 * k), 9, COL["note"], False, "middle")
        g.circle(x0 + 0.9 * s, y0 + 2.2 * s, 0.7 * s, "#e2b48a", INK, 0.6)
        g.circle(x0 + 2.3 * s, y0 + 2.2 * s, 0.7 * s, "#e2b48a", INK, 0.6)
    ox = x + 3 * s + 4 * 3.2 * s + 3.5 * s
    g.circle(ox, y0 + 3.5 * s, 4 * s, COL["gold"], INK, 1)
    g.text(ox, y0 + 3.5 * s + 4, "전망대 13.2", 9, INK, True, "middle")
    g.line(x - 6, y0 + 3.5 * s, ox - 4 * s, y0 + 3.5 * s, COL["red"], 1.4, "5 3", arrow=True)
    g.text(ox + 4.6 * s, y0 - 0.4 * s, "오랑우탄은", 9, COL["note"])
    g.text(ox + 4.6 * s, y0 + 0.9 * s, "바깥 새장 쪽", 9, COL["note"])


def follow_bars(g, x, y, w):
    g.text(x, y, "따라가 보기 — 선두가 10초 앞서 들어올 때 나갈 때의 격차 (둘만 달리는 모형, catch-up.md)", 13, INK, True)
    rows = [("ㄱ 어느 손?", A_GAP, A_CAUGHT), ("ㄴ 세 오랑우탄", B_GAP, B_CAUGHT), ("ㄷ 정글짐", C_GAP, C_CAUGHT)]
    px = (w - 260) / 10.0
    for i, (lab, gap, caught) in enumerate(rows):
        yy = y + 22 + i * 30
        g.text(x, yy + 14, lab, 12, INK, True)
        g.rect(x + 120, yy, 10 * px, 18, "#f1ebde", "#c9bfae", 0.6)
        g.rect(x + 120, yy, gap * px, 18, COL["red"], INK, 0.6, 0, 0.7)
        g.line(x + 120 + 2.5 * px, yy - 4, x + 120 + 2.5 * px, yy + 22, COL["keep"], 1.4, "3 2")
        g.text(x + 126 + gap * px, yy + 14, "%.1f초 · 따라잡히는 판 %d %%" % (gap, round(100 * caught)), 11, INK)
    g.text(x + 120 + 2.5 * px, y + 22 + 3 * 30 + 6, "통과 기준 2.5초 아래 · 따라잡히는 판 절반 넘게", 10, COL["keep"], False, "middle")


def flow_table(g, x, y):
    g.text(x, y, "흐름 모형 — ㄱ로 열두 명 · 여섯 명이 같이 출발해 달려 보면 (판 %d번, 가운데 값)" % ROUNDS, 13, INK, True)
    head = ["", "가운데 사람의 구간 시간", "계단 들 때 1등과 2등 사이", "나갈 때 1등과 2등 사이", "계단 들 때 무리의 폭", "나갈 때 무리의 폭", "계단 1등이 그대로 1등", "손 기다림 평균 · 가장 길게"]
    xs = [x, x + 150, x + 330, x + 510, x + 690, x + 860, x + 1030, x + 1200]
    for cx, h in zip(xs, head):
        g.text(cx, y + 24, h, 10, "#2f6f4e", True)
    r = 0
    for n in (12, 6):
        for hidden in (True, False):
            f = FLOW[(n, hidden)]
            yy = y + 46 + r * 20
            cells = ["%d명 · %s" % (n, "정답 감춤" if hidden else "감추지 않음"), "%d초" % round(f["time"]), "%.1f초" % f["lead_in"], "%.1f초" % f["lead_out"],
                     "%d초" % round(f["span_in"]), "%d초" % round(f["span_out"]), "%d %%" % round(f["kept"]), "%.1f초 · %d초" % (f["wait"], round(f["wait_max"]))]
            for cx, c in zip(xs, cells):
                g.text(cx, yy, c, 11, INK, cx == x)
            r += 1
    return g.lines(x, y + 46 + r * 20 + 8, "코스 1은 판의 첫 구간이라 열두 명이 3초 안에 같이 출발한다고 보았다. 앞 다섯 비트에서 사람마다 장치 솜씨(0.6 ~ 1.4배)로 벌어진 뒤 계단에 든다. "
            "감추지 않음 = 같은 계단에서 모두 처음부터 맞는 손을 아는 경우 — 감춘 정답이 무엇을 하는지 보려는 비교다. 사람이 실제로 어떻게 하는지(버티기, 밀어 넣기)는 모형에 없다.", 150, 10, COL["note"])


def sheet_catch(path):
    W, TOP = 1600, 232
    band = CH + 74
    H = TOP + 3 * (band + 14) + 400
    g = Svg(W, H)
    g.text(30, 40, "1-7 왕실 동물원 ⑥ 오랑우탄 체스 탁자 — 따라붙는 구간 후보 셋", 24, INK, True)
    g.text(30, 64, "구간의 끝, 출구 앞 약 31 m · 선두가 틀려 가며 찾고 뒷사람은 결과를 보고 지난다 · 숫자는 손계산 · 사람이 달려 본 적 없음 · 장면은 설계를 그린 것", 12, COL["note"])
    stair_plan(g, 1080, 92)
    for i, c in enumerate(CANDIDATES):
        y0 = TOP + 8 + i * (band + 14)
        g.rect(20, y0 - 8, W - 40, band, "#fffaf0" if c["rec"] else "#ffffff", "#c9a23f" if c["rec"] else "#9a8f80", 2 if c["rec"] else 1, 8)
        g.text(36, y0 + 18, "%s  %s" % (c["code"], c["name"]), 17, INK, True)
        g.lines(36, y0 + 38, c["line"], 150, 11, "#4a4036")
        for k, sc in enumerate(c["scenes"]):
            sc(g, 36 + k * (CW + 10), y0 + 58)
        nx = 36 + 3 * (CW + 10) + 10
        yy = y0 + 70
        for lab, val in c["nums"]:
            g.text(nx, yy, lab, 11, "#8a3a12" if lab == "걸리는 점" else "#2f6f4e", True)
            yy = g.lines(nx + 100, yy, val, 46, 11) + 3
    yb = TOP + 3 * (band + 14) + 30
    follow_bars(g, 30, yb, 900)
    g.h = H = int(flow_table(g, 30, yb + 150) + 24)
    g.save(path)
    return W, H


# ---------------------------------------------------------------- numbers file
def write_numbers():
    L = []
    L.append("1-7 Royal Menagerie (R1121) - device step, structure A. Hand reckoning; nobody has run any of this.")
    L.append("")
    L.append("Recommended set, one ordinary runner (run %.1f m/s; extra = a guess for a dense first graybox):" % RUN)
    for label, dist, run, device, up, extra, add in TIMES:
        L.append("  %-10s run %5.1f m = %5.1f s  up %4.1f s  extra %4.1f s  -> %5.1f s   %s" % (label, dist, run, up, extra, run + up + extra, device))
    L.append("  total: run %.0f m = %.1f s, up %.1f s, extra %.1f s -> %.1f s one runner; x%.2f -> %.1f s twelve" % (RUN_M, RUN_M / RUN, UP, EXTRA, SOLO, CROWD, SOLO * CROWD))
    L.append("  catch-up, the leader alone: + %.1f s on average (%.0f %% of the section)" % (A_ALONE, 100 * A_ALONE / SOLO))
    L.append("")
    L.append("Catch-up follow-through (two runners, leader %.0f s ahead on entering):" % LEAD)
    L.append("  ㄱ which hand, %d orangutans x 2 hands, wrong %.0f s: gap out %.2f s, caught %.0f %%, clean run %.1f %%, leader loses %.1f s" % (ORANGS, WRONG_COST, A_GAP, 100 * A_CAUGHT, 100 * A_CLEAN, A_ALONE))
    L.append("     (5 orangutans: gap %.2f s, caught %.0f %%, leader %.1f s; 3 orangutans: gap %.2f s, caught %.0f %%)" % (A5[0], 100 * A5[1], A5[3] * WRONG_COST, A3[0], 100 * A3[1]))
    L.append("  ㄴ three orangutans x two tables, wrong %.0f s: gap out %.2f s, caught %.0f %%, clean run %.1f %%, leader loses %.1f s" % (B_COST, B_GAP, 100 * B_CAUGHT, 100 * B_CLEAN, B_ALONE))
    L.append("  ㄷ climbing frame, 3 columns x 2 rows, wrong %.0f s: gap out %.2f s, caught %.0f %%, clean run %.1f %%, leader loses %.1f s" % (C_COST, C_GAP, 100 * C_CAUGHT, 100 * C_CLEAN, C_ALONE))
    L.append("")
    L.append("Flow model, candidate ㄱ (%d rounds, medians; entry spread %.0f s, course 1 starts the round):" % (ROUNDS, ENTRY_SPREAD))
    for n in (12, 6):
        for hidden in (True, False):
            f = FLOW[(n, hidden)]
            L.append("  %2d players %-9s section %5.1f s | 1st-2nd at stair %4.1f s -> out %4.1f s | pack at stair %4.1f s -> out %4.1f s | stair leader stays 1st %3.0f %% | hand wait %.1f s (max %.1f) | stair leader wrong %.2f"
                     % (n, "hidden" if hidden else "open", f["time"], f["lead_in"], f["lead_out"], f["span_in"], f["span_out"], f["kept"], f["wait"], f["wait_max"], f["lead_wrong"]))
    L.append("  twelve arriving at once at one known hand: the last waits about %.0f s" % CLUMP)
    with open(OUT_NUM, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(L) + "\n")
    print("\n".join(L))


def to_png(svg, W, H):
    browsers = [r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe", r"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
                r"C:\Program Files\Google\Chrome\Application\chrome.exe", "/usr/bin/chromium", "/usr/bin/google-chrome"]
    found = [b for b in browsers if os.path.exists(b)]
    if not found:
        print("no Edge or Chrome found for the PNG; the SVG is written")
        return
    png = os.path.splitext(svg)[0] + ".png"
    subprocess.run([found[0], "--headless", "--disable-gpu", "--hide-scrollbars", "--force-device-scale-factor=1",
                    "--window-size=%d,%d" % (W, H), "--screenshot=" + png, "file:///" + svg.replace("\\", "/")],
                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=120)
    print("drawn %s" % png if os.path.exists(png) else "the browser wrote no PNG")


if __name__ == "__main__":
    write_numbers()
    w1, h1 = sheet_ideas(OUT_IDEAS)
    w2, h2 = sheet_catch(OUT_CATCH)
    print("drawn %s (%d x %d)\ndrawn %s (%d x %d)" % (OUT_IDEAS, w1, h1, OUT_CATCH, w2, h2))
    if "--png" in sys.argv[1:]:
        to_png(OUT_IDEAS, w1, h1)
        to_png(OUT_CATCH, w2, h2)

# Sketches for the device proposal of the 3-3 King's Cabinet (structure A, the document well, R1111).
# Ten device ideas for the beat places, where the two teams clash, a rough time line of the recommended set,
# and two hidden-answer (catch-up) candidates. Sketches only - the plan is kings_cabinet_options.json (option A);
# the new numbers are rough and live in this one file; nothing here is in the game.
#
#   python kings_cabinet_ideas.py <out folder>
#
# Writes R1111_KingsCabinet_Ideas.svg, R1111_KingsCabinet_CatchUp.svg and kings_cabinet_ideas_numbers.txt.
import heapq
import json
import math
import random
import re
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
OPTIONS = os.path.join(HERE, "kings_cabinet_options.json")

# ---------------------------------------------------------------- the numbers (one place)
RUN = 2.5            # m/s, a pawn's run (RagdollTuning moveSpeed, read 2026-12-16)
CLIMB = 1.2          # m/s up a wall (climbSpeed)
TOP_OUT = 0.45       # s over the top (climbTopOut)
CROWD = 1.12         # twelve players (numbers.md)
LEAD = 10.0          # s, the lead followed through
BASKETS, BASKET_COST = (4, 3), 8.0   # A: four baskets on the ledge, three on the sill, one of each goes on; s per wrong one
BASKET_STAGES = len(BASKETS)
BASKET_KNOWN = 7.0                   # s per place once the right basket is known (wait ~2.5 + ride ~4.5)
BASKET_LOAD, BASKET_CYCLE = 4, 10.0  # pawns one basket takes, s until it is back
TOWER_ROWS, TOWER_COST = 6, 6.0      # B: steps of bundle towers, two each; s lost (on average) when one falls
CLIMB_S = 4.4 / CLIMB + TOP_OUT      # the one hand climb (the scriptorium loft, 4.4 -> 8.8 m)

# Legs of the way (index of their first point) that are not run: the rides and the one climb.
RIDES = {8: "던져 올림", 16: "두루마리", 18: "바구니", 20: "바구니"}
CLIMBS = {13}

# The recommended set, beat by beat: (label, first way point, last way point, device, seconds going up (ride or
# climb), extra seconds the device adds for an ordinary runner, metres added to the way).
# Extra seconds are a guess at what the device adds once the catch-up baskets are known. Structure A as drawn comes
# out short of 150 s, so the queue lanes, the sorting hall and the scriptorium aisle are lengthened here - the design
# document will move the way points.
STRETCHES = [
    ("① 줄", 0, 4, "가 옮겨 거는 줄", 0.0, 8.0, 16),
    ("② 창구", 4, 5, "나 창구 쪽문", 0.0, 5.0, 0),
    ("③ 분류청", 5, 9, "라 분류 서기의 손 · 던져 올림", 3.0, 9.0, 18),
    ("④ 필경청", 9, 14, "바 엎질러진 잉크 · 벽타기", CLIMB_S, 10.0, 14),
    ("⑤ 대신 회랑", 14, 17, "아 대신의 두루마리", 4.5, 3.0, 0),
    ("⑥ 문서 우물", 17, 21, "따라붙는 구간 A", BASKET_STAGES * BASKET_KNOWN, 0.0, 0),
    ("⑦ 국왕의 방", 21, 23, "", 0.0, 1.5, 0),
]


def flat(a, b):
    return math.hypot(b[0] - a[0], b[2] - a[2])


def load_option():
    d = json.load(open(OPTIONS, encoding="utf-8"))
    return [o for o in d["options"] if o.get("recommended")][0]


def stretch_times():
    way = load_option()["way"]
    out = []
    for label, a, b, device, up, extra, add in STRETCHES:
        run_m = sum(flat(way[i], way[i + 1]) for i in range(a, b) if i not in RIDES and i not in CLIMBS) + add
        out.append((label, run_m, run_m / RUN, device, up, extra, add))
    return out


def binom(n, k):
    return math.comb(n, k) / 2.0 ** n


def follow_pairs(n, c, lead=LEAD):
    # Two runners, the first `lead` seconds ahead; each pick of two is wrong half the time for whoever is in front and
    # the one behind walks through what is known. Expected gap on leaving, chance of being caught (catch-up.md).
    gap = sum(binom(n, k) * max(0.0, lead - k * c) for k in range(n + 1))
    caught = sum(binom(n, k) for k in range(n + 1) if k * c >= lead)
    return gap, caught


def follow_one_of(ms, c, lead=LEAD):
    # One place per entry of ms: m choices there and one goes on. The one in front tries them one by one without trying
    # one twice, so the wrong tries at a place are 0 .. m-1, each as likely. Returns the expected gap, the chance of
    # being caught, the chance of no wrong try at all and the mean number of wrong tries.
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
WAY3D = sum(math.dist(p, q) for p, q in zip(load_option()["way"], load_option()["way"][1:]))
RUN_M = sum(t[1] for t in TIMES)
ADDED = sum(t[6] for t in TIMES)
UP = sum(t[4] for t in TIMES)
EXTRA = sum(t[5] for t in TIMES)
SOLO = sum(t[2] + t[4] + t[5] for t in TIMES)          # an ordinary runner, catch-up baskets known
SECTION = SOLO
A_GAP, A_CAUGHT, A_CLEAN, A_MEAN = follow_one_of(BASKETS, BASKET_COST)
A_ALONE = A_MEAN * BASKET_COST
B_GAP, B_CAUGHT = follow_pairs(TOWER_ROWS, TOWER_COST)
B_ALONE = TOWER_ROWS * 0.5 * TOWER_COST
CARRIED = UP - CLIMB_S                                       # seconds carried up by people (toss, scroll, baskets)

# ---------------------------------------------------------------- flow model (the fun check)
# Players come in spread over ENTRY_SPREAD s, each with a run factor (time x0.9 - 1.1) and a device factor (x0.6 - 1.4);
# beats 1-5 take run x run factor + up + device x device factor x 0.7 - 1.3. At the well a basket only goes up with
# someone in it: BOARD_S after the first one steps in (whoever steps in meanwhile goes too, BASKET_LOAD at most), and it
# is back at its plank BASKET_CYCLE s after that first step. The right basket of each place is seeded per round; a wrong
# basket is known to all once its rider reaches the top, the right one likewise. hidden=False is the same well with
# nothing hidden (everyone takes the right basket), to see what the hidden answer itself does.
ENTRY_SPREAD, ROUNDS, RIDE_S, BOARD_S = 25.0, 300, 4.5, 2.0
WELL_WALK = (9.5 / RUN, 8.3 / RUN)        # s from the gallery's top to the ledge, and along the sill
LAST_S = (10.7 / RUN, 1.5)                 # the King's room: run, door


def flow_sim(n, hidden=True, rounds=ROUNDS, seed=1111, load=BASKET_LOAD, cycle=BASKET_CYCLE):
    rng = random.Random(seed + n + (0 if hidden else 7))
    out = {"time": [], "span_in": [], "span_out": [], "kept": 0, "wait": [], "wrong": []}
    for _ in range(rounds):
        entry = sorted([0.0] + [rng.uniform(0, ENTRY_SPREAD) for _ in range(n - 1)])
        t_at = []
        for i in range(n):
            s, d = rng.uniform(0.9, 1.1), rng.uniform(0.6, 1.4)
            t = entry[i]
            for label, dist, run, device, up, extra, add in TIMES[:5]:
                t += run * s + up + extra * d * rng.uniform(0.7, 1.3)
            t_at.append((t + WELL_WALK[0] * s, i, s))
        wrongs = [0] * n
        for k, m in enumerate(BASKETS):
            right = rng.randrange(m)
            dep = [-math.inf] * m      # when the group now boarding each basket goes up
            count = [0] * m
            back = [0.0] * m           # when each basket is back at its plank
            wrong_known, right_known = {}, math.inf
            heap = list(t_at)
            heapq.heapify(heap)
            nxt = []
            while heap:
                t, i, s = heapq.heappop(heap)
                if not hidden or right_known <= t:
                    b = right
                else:
                    b = rng.choice([c for c in range(m) if wrong_known.get(c, math.inf) > t])
                if t <= dep[b] and count[b] < load:
                    count[b] += 1
                else:
                    start = max(t, back[b])
                    dep[b], count[b], back[b] = start + BOARD_S, 1, start + cycle
                go = dep[b]
                if b == right:
                    right_known = min(right_known, go + RIDE_S)
                    out["wait"].append(go - t)
                    after = WELL_WALK[1] * s if k == 0 else LAST_S[0] * s + LAST_S[1]
                    nxt.append((go + RIDE_S + after, i, s))
                else:
                    wrong_known[b] = min(wrong_known.get(b, math.inf), go + RIDE_S)
                    wrongs[i] += 1
                    heapq.heappush(heap, (go + BASKET_COST, i, s))
            t_at = nxt
        exit_t = {i: t for t, i, s in t_at}
        times = sorted(exit_t[i] - entry[i] for i in range(n))
        out["time"].append(times[n // 2])
        order = sorted(range(n), key=lambda i: exit_t[i])
        out["span_in"].append(entry[-1] - entry[0])
        out["span_out"].append(exit_t[order[-1]] - exit_t[order[0]])
        out["kept"] += order[0] == 0
        out["wrong"].append(wrongs[0])
    med = lambda v: sorted(v)[len(v) // 2]
    return {"time": med(out["time"]), "span_in": med(out["span_in"]), "span_out": med(out["span_out"]), "kept": 100.0 * out["kept"] / rounds,
            "wait": sum(out["wait"]) / len(out["wait"]), "wait_max": max(out["wait"]), "lead_wrong": sum(out["wrong"]) / rounds}


FLOW = {(n, h): flow_sim(n, h) for n in (12, 6) for h in (True, False)}
# tuning handles for the queue at the right basket (hidden answer): bigger baskets, a faster round trip
FLOW_KNOBS = {(load, cycle, n): flow_sim(n, True, load=load, cycle=cycle)
              for load, cycle in ((6, 10.0), (4, 7.0)) for n in (12, 6)}
CLUMP = (12 / BASKET_LOAD - 1) * BASKET_CYCLE                # s the last of twelve arriving together waits for one basket

# ---------------------------------------------------------------- svg helpers
INK = "#3a2a1c"
PAPER = "#faf5ea"
COL = {"orange": "#e07a2e", "red": "#c0392b", "wood": "#b98a5a", "cream": "#f4ecd8", "stone": "#d9d2c3",
       "slate": "#a9b4bd", "nogrip": "#8796a3", "dark": "#4a3a2c", "copper": "#c8794a", "brick": "#b5654a",
       "tan": "#d8c3a0", "white": "#ffffff", "sky": "#eef2f2", "keep": "#2f8a4e", "note": "#6a5f52",
       "skin": "#f0dcc4", "gold": "#e0b84a", "violet": "#8e6bbf", "ink": "#1d1b22", "paper": "#f6efdc",
       "basket": "#c9a56a", "rope": "#a8242c", "brass": "#b08a3a", "council": "#5a4a3c"}
FILL = {"stone": COL["stone"], "tan": COL["tan"], "brick": COL["brick"], "wood": COL["wood"], "dark": COL["dark"],
        "green": "#cfe3cc", "slate": COL["slate"], "copper": COL["copper"], "gold": COL["gold"], "cream": COL["cream"]}


def esc(s):
    return str(s).replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def wrap(s, n):
    # keep a number with its unit (and "a × b") on one line: those spaces become no-break spaces
    s = re.sub(r"(?<=\d) (?=(m|초|%|명|번|단|칸)(\W|$))", "\u00a0", s)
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


# ---------------------------------------------------------------- figures (side view, standing on (x, y))
def pawn(g, x, y, s=1.0, team="w", fallen=False):
    fill = "#ffffff" if team == "w" else "#262626"
    if fallen:
        g.poly([(x - 9 * s, y), (x + 5 * s, y - 6 * s), (x + 7 * s, y - 1 * s), (x - 7 * s, y + 3 * s)], fill, INK, 1)
        g.circle(x + 10 * s, y - 5 * s, 4.5 * s, fill, INK, 1)
        return
    g.poly([(x - 6 * s, y), (x + 6 * s, y), (x + 3 * s, y - 11 * s), (x - 3 * s, y - 11 * s)], fill, INK, 1)
    g.circle(x, y - 15 * s, 4.8 * s, fill, INK, 1)


def diver(g, x, y, s=1.0, team="w", deg=-15):
    # a pawn flying flat (a dive), its middle at (x, y)
    fill = "#ffffff" if team == "w" else "#262626"
    g.rot(deg, x, y)
    g.poly([(x - 10 * s, y - 3 * s), (x + 4 * s, y - 5 * s), (x + 4 * s, y + 5 * s), (x - 10 * s, y + 3 * s)], fill, INK, 1)
    g.circle(x + 9 * s, y, 4.6 * s, fill, INK, 1)
    g.end()


def tpawn(g, x, y, team="w", r=4.2):
    # a pawn seen from above
    g.circle(x, y, r, "#ffffff" if team == "w" else "#262626", INK, 0.9)


def person(g, x, y, s, body, head, hat=None):
    g.poly([(x - 6 * s, y), (x + 6 * s, y), (x + 3 * s, y - 11 * s), (x - 3 * s, y - 11 * s)], body, INK, 1)
    g.circle(x, y - 15 * s, 4.8 * s, head, INK, 1)
    if hat:
        g.rect(x - 5.5 * s, y - 21.5 * s, 11 * s, 3.5 * s, hat, INK, 0.8)


def petitioner(g, x, y, s=1.0):
    # a petitioner in the queue, a rolled petition under the arm
    person(g, x, y, s, "#d8c8a8", "#e9d9bb", "#7a5a3a")
    g.rect(x + 3 * s, y - 10 * s, 7 * s, 2.6 * s, COL["paper"], INK, 0.7, 1.2 * s)


def clerk(g, x, y, s=1.0, face=1, reach=False):
    # a chancery clerk in a green coat and black cap; face +1 looks east (right), -1 west; reach = arm out
    person(g, x, y, s, "#4f7a5a", COL["skin"], "#2a2a2a")
    ax, ay = (15, -13) if reach else (9, -8)
    g.line(x + 2 * s * face, y - 9 * s, x + ax * s * face, y + ay * s, INK, 2.2 * s)
    g.circle(x + (ax + 1) * s * face, y + (ay - 0.5) * s, 2.2 * s, COL["skin"], INK, 0.8)
    g.circle(x + 2.2 * s * face, y - 15.5 * s, 0.9 * s, INK, INK, 0.5)


def scribe(g, x, y, s=1.0):
    # a scribe in a brown hood with a quill
    person(g, x, y, s, "#8a6a4a", COL["skin"], "#5a4030")
    g.line(x + 6 * s, y - 8 * s, x + 12 * s, y - 20 * s, "#ffffff", 2 * s)
    g.line(x + 6 * s, y - 8 * s, x + 12 * s, y - 20 * s, INK, 0.6)


def boy(g, x, y, s=1.0, hat="#6b4a2a"):
    person(g, x, y, s * 0.8, "#c9b48c", COL["skin"], hat)


def guard(g, x, y, s=1.0):
    # a royal guard: a rook piece
    g.rect(x - 7 * s, y - 4 * s, 14 * s, 4 * s, "#8f9ba6", INK, 1)
    g.poly([(x - 5.5 * s, y - 4 * s), (x + 5.5 * s, y - 4 * s), (x + 5 * s, y - 21 * s), (x - 5 * s, y - 21 * s)], COL["slate"], INK, 1)
    g.rect(x - 7 * s, y - 23 * s, 14 * s, 2.5 * s, COL["slate"], INK, 0.9)
    for i in range(3):
        g.rect(x - 7 * s + i * 5 * s, y - 28 * s, 4 * s, 5 * s, COL["slate"], INK, 0.9)


def minister(g, x, y, s=1.0):
    # a minister: a bishop piece, robe and mitre
    g.rect(x - 7 * s, y - 4 * s, 14 * s, 4 * s, "#6e4f8e", INK, 1)
    g.poly([(x - 5.5 * s, y - 4 * s), (x + 5.5 * s, y - 4 * s), (x + 3.5 * s, y - 18 * s), (x - 3.5 * s, y - 18 * s)], COL["violet"], INK, 1)
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f Q%.1f,%.1f %.1f,%.1f Z" % (x - 5 * s, y - 18 * s, x - 6.5 * s, y - 26 * s, x, y - 31 * s,
                                                                       x + 6.5 * s, y - 26 * s, x + 5 * s, y - 18 * s), "#b9a2dc", INK, 1)
    g.line(x - 2 * s, y - 28 * s, x + 2.5 * s, y - 22 * s, INK, 0.9)
    g.circle(x, y - 32 * s, 1.6 * s, "#b9a2dc", INK, 0.8)


def king(g, x, y, s=1.0):
    g.rect(x - 8 * s, y - 4 * s, 16 * s, 4 * s, "#c9a23f", INK, 1)
    g.poly([(x - 6 * s, y - 4 * s), (x + 6 * s, y - 4 * s), (x + 4 * s, y - 20 * s), (x - 4 * s, y - 20 * s)], COL["gold"], INK, 1)
    g.circle(x, y - 24 * s, 5 * s, COL["gold"], INK, 1)
    g.line(x, y - 29 * s, x, y - 37 * s, INK, 1.6 * s)
    g.line(x - 3 * s, y - 34 * s, x + 3 * s, y - 34 * s, INK, 1.6 * s)


def basket(g, x, y, w=24, h=16, tag=None, ribbon=False, tilt=0.0, rope_to=None):
    # a petition basket whose rim is at y (left end x); rope_to = (x, y) the rope goes up to
    if rope_to:
        g.line(x + w / 2, y - 2, rope_to[0], rope_to[1], "#6b5a48", 1.2)
    if tilt:
        g.rot(tilt, x + w / 2, y)
    g.path("M%.1f,%.1f L%.1f,%.1f L%.1f,%.1f L%.1f,%.1f Z" % (x, y, x + w, y, x + w - 3, y + h, x + 3, y + h), COL["basket"], INK, 1)
    for i in (1, 2):
        g.line(x + 2, y + h * i / 3, x + w - 2, y + h * i / 3, "#8a6a3a", 0.7)
    g.line(x, y, x + w / 2, y - 6, "#6b5a48", 0.9)
    g.line(x + w, y, x + w / 2, y - 6, "#6b5a48", 0.9)
    if tilt:
        g.end()
    if tag:
        g.rect(x + w - 2, y + 2, 13, 9, COL["red"], INK, 0.6, 1)
        g.text(x + w + 4.5, y + 9.5, tag, 6, "#ffffff", True, "middle")
    if ribbon:
        g.rect(x + 3, y + 4, w - 6, 3.5, COL["gold"], INK, 0.6)
        g.path("M%.1f,%.1f l-4,9 l5,-3 l3,5 z" % (x + w / 2, y + 7), COL["gold"], INK, 0.6)


def bundle(g, x, y, w, h, loose=False, fill=None):
    # a bundle of copies tied with red tape, standing on (x, y) - its left foot
    g.rect(x, y - h, w, h, fill or COL["cream"], INK, 0.9)
    for i in range(1, int(h // 4)):
        g.line(x + 1, y - i * 4, x + w - 1, y - i * 4, "#c9bfae", 0.6)
    if loose:
        g.path("M%.1f,%.1f q4,6 -2,12" % (x + w / 2, y - h), "none", COL["rope"], 1.4)
    else:
        g.line(x + w / 2, y - h, x + w / 2, y, COL["rope"], 1.4)
        g.line(x, y - h / 2, x + w, y - h / 2, COL["rope"], 1.4)


def sheet_paper(g, x, y, deg=0.0, w=9, h=7):
    g.rot(deg, x, y)
    g.rect(x - w / 2, y - h / 2, w, h, COL["paper"], INK, 0.6)
    g.end()


def lectern(g, x, y, s=1.0):
    # a scribe's slanted desk standing on (x, y)
    g.line(x - 6 * s, y, x - 6 * s, y - 14 * s, INK, 1.4)
    g.line(x + 8 * s, y, x + 8 * s, y - 18 * s, INK, 1.4)
    g.poly([(x - 9 * s, y - 13 * s), (x + 11 * s, y - 20 * s), (x + 11 * s, y - 17 * s), (x - 9 * s, y - 10 * s)], COL["wood"], INK, 1)


def box(g, x, y, w, h, title):
    g.rect(x, y, w, h, COL["sky"], "#9a8f80", 1)
    g.text(x + 6, y + 13, title, 10, COL["note"])


def note(g, x, y, s, size=9, fill=None, bold=False, anchor="start"):
    g.text(x, y, s, size, fill or COL["note"], bold, anchor)


# ---------------------------------------------------------------- the ten ideas (each scene draws in a 245 x 135 box)
def s_rope1(g, x, y):
    box(g, x, y, 245, 135, "위에서 본 줄 — 열린 틈이 옮겨 간다")
    posts = [x + 22 + i * 32 for i in range(7)]
    rows = ((y + 104, 4, 2), (y + 74, 0, None), (y + 44, 5, None))   # (row, open segment, segment just closed)
    for ry, opened, closed in rows:
        for i in range(6):
            if i != opened:
                g.line(posts[i], ry, posts[i + 1], ry, COL["rope"], 2.2, "4 3" if i == closed else None)
        for px in posts:
            g.circle(px, ry, 2.6, COL["gold"], INK, 0.7)
    for px, py in ((x + 66, y + 89), (x + 98, y + 89), (x + 132, y + 59), (x + 104, y + 59), (x + 60, y + 118)):
        g.circle(px, py, 4, "#d8c8a8", INK, 0.7)
    g.path("M%d,%d L%d,%d L%d,%d L%d,%d L%d,%d" % (x + 150, y + 128, x + 166, y + 104, x + 38, y + 74, x + 198, y + 44, x + 198, y + 24),
           "none", COL["red"], 1.6, "5 3", True)
    tpawn(g, x + 166, y + 112, "w")
    tpawn(g, x + 176, y + 116, "b")
    g.circle(x + 102, y + 114, 6, COL["slate"], INK, 1)
    g.rect(x + 99, y + 111, 6, 6, "#8f9ba6", INK, 0.6)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 108, y + 112, x + 128, y + 96, x + 150, y + 100), "none", INK, 1.2, None, True)
    note(g, x + 12, y + 30, "근위병이 고리를 옮겨 건다", 9, INK)
    note(g, x + 204, y + 38, "열린 틈", 9, COL["keep"], True)


def s_rope2(g, x, y):
    box(g, x, y, 245, 135, "옆에서 — 두 겹 줄 사이로는 못 빠진다")
    gy = y + 122
    g.line(x + 6, gy, x + 239, gy, INK, 1.2)
    posts = (x + 26, x + 96, x + 166)
    for px in posts:
        g.line(px, gy, px, gy - 17, COL["brass"], 2.4)
        g.circle(px, gy - 18, 2.4, COL["gold"], INK, 0.7)
    for hh in (8, 16):
        g.path("M%d,%d Q%d,%d %d,%d" % (posts[0], gy - hh, (posts[0] + posts[1]) / 2, gy - hh + 4, posts[1], gy - hh), "none", COL["rope"], 2)
    petitioner(g, x + 48, gy, 1.3)
    petitioner(g, x + 74, gy, 1.3)
    note(g, (posts[1] + posts[2]) / 2, gy - 40, "열린 틈", 10, COL["keep"], True, "middle")
    pawn(g, x + 122, gy, 1.4, "w")
    pawn(g, x + 141, gy, 1.4, "b")
    g.line(x + 149, gy - 30, x + 133, gy - 30, COL["red"], 1.8, None, True)
    guard(g, x + 214, gy, 1.25)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 204, gy - 16, x + 186, gy - 4, x + 170, gy - 16), "none", COL["rope"], 2)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 214, gy - 44, x + 196, gy - 56, x + 172, gy - 30), "none", INK, 1.1, None, True)
    note(g, x + 168, gy - 60, "줄 끝을 옮겨 건다", 9, INK)
    note(g, x + 12, y + 30, "줄 높이 0.5 · 1.0 m — 폰 키 1.75 m", 9)


def window_front(g, x, y, w=54, hatch="closed", clerk_inside=True):
    # one barred window of the reception building seen from the front; y = top of the window
    g.rect(x, y, w, 40, "#2e2a28", INK, 1)
    if clerk_inside:
        clerk(g, x + w / 2, y + 40, 1.1, 1)
    for i in range(1, 6):
        g.line(x + i * w / 6, y, x + i * w / 6, y + 40, "#9aa0a6", 2)
    g.rect(x - 3, y + 40, w + 6, 4, COL["wood"], INK, 0.8)
    hx, hy = x + w / 2 - 11, y + 48
    if hatch == "open":
        g.rect(hx, hy, 22, 18, "#1c1816", INK, 1)
        g.rect(hx, hy - 16, 22, 4, COL["wood"], INK, 0.8)
    elif hatch == "slam":
        g.rect(hx, hy, 22, 18, COL["wood"], INK, 1)
        for k in range(3):
            g.line(hx - 6 - k * 3, hy + 4 + k * 5, hx - 2 - k * 3, hy + 4 + k * 5, INK, 1)
    else:
        g.rect(hx, hy, 22, 18, COL["wood"], INK, 1)
        g.line(hx + 11, hy, hx + 11, hy + 18, "#8a6a3a", 0.8)


def s_hatch1(g, x, y):
    box(g, x, y, 245, 135, "창구 앞 — 열린 쪽문으로 다이빙")
    g.rect(x + 6, y + 22, 233, 92, "#c9b49a", "none", 0)
    window_front(g, x + 14, y + 30, 54, "closed")
    window_front(g, x + 96, y + 30, 54, "open")
    window_front(g, x + 178, y + 30, 54, "closed")
    note(g, x + 123, y + 26, "다음!", 10, COL["red"], True, "middle")
    gy = y + 122
    g.line(x + 6, gy, x + 239, gy, INK, 1.2)
    diver(g, x + 104, y + 92, 1.1, "w", -10)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 70, gy - 8, x + 86, y + 84, x + 116, y + 88), "none", COL["red"], 1.4, "4 3", True)
    pawn(g, x + 58, gy, 1.1, "b")
    pawn(g, x + 170, gy, 1.1, "w")
    pawn(g, x + 188, gy, 1.1, "b")
    note(g, x + 12, y + 132, "쪽문 1.5초 열림 · 창마다 박자가 어긋난다", 9)


def s_hatch2(g, x, y):
    box(g, x, y, 245, 135, "닫히는 쪽문에 걸리면")
    g.rect(x + 6, y + 22, 233, 92, "#c9b49a", "none", 0)
    window_front(g, x + 92, y + 30, 54, "slam")
    gy = y + 122
    g.line(x + 6, gy, x + 239, gy, INK, 1.2)
    pawn(g, x + 92, gy - 2, 1.2, "w", fallen=True)
    g.line(x + 112, gy - 22, x + 72, gy - 22, COL["red"], 1.8, None, True)
    note(g, x + 154, y + 50, "밖으로 밀려난다", 10, COL["red"], True)
    note(g, x + 154, y + 64, "다른 쪽문으로", 9, INK)
    note(g, x + 154, y + 77, "약 2초", 9, INK)
    pawn(g, x + 196, gy, 1.1, "b")


def s_board1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 — 서기가 접수판을 밀어 내면")
    gy = y + 122
    g.line(x + 6, gy, x + 239, gy, INK, 1.2)
    g.rect(x + 140, y + 24, 14, 98, "#c9b49a", INK, 1)
    g.rect(x + 140, y + 94, 14, 6, "#1c1816", "none", 0)
    g.rect(x + 70, y + 94, 112, 5, COL["wood"], INK, 1)
    clerk(g, x + 196, gy, 1.5, -1, reach=True)
    g.line(x + 176, y + 100, x + 150, y + 100, INK, 1.2, None, True)
    pawn(g, x + 52, gy, 1.4, "w")
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 60, gy - 28, x + 80, y + 62, x + 96, y + 90), "none", COL["red"], 1.4, "4 3", True)
    note(g, x + 12, y + 30, "판 높이 0.6 m — 뛰어오른다", 9)


def s_board2(g, x, y):
    box(g, x, y, 245, 135, "당겨 들이면 — 서류째 실려 들어간다")
    gy = y + 122
    g.line(x + 6, gy, x + 239, gy, INK, 1.2)
    g.rect(x + 100, y + 24, 14, 98, "#c9b49a", INK, 1)
    g.rect(x + 100, y + 94, 14, 6, "#1c1816", "none", 0)
    g.rect(x + 104, y + 94, 100, 5, COL["wood"], INK, 1)
    pawn(g, x + 150, y + 94, 1.3, "w")
    clerk(g, x + 222, gy, 1.5, -1, reach=True)
    g.line(x + 150, y + 104, x + 190, y + 104, INK, 1.2, None, True)
    pawn(g, x + 66, gy, 1.3, "b", fallen=True)
    note(g, x + 120, y + 36, "셋이 타면", 9, COL["red"], True)
    note(g, x + 120, y + 49, "서기가 판을 흔든다", 9, COL["red"], True)


def table(g, x, y, w, h=14):
    # a sorting table standing on (x, y): top h px high, two legs
    g.rect(x, y - h, w, 4, COL["wood"], INK, 1)
    g.line(x + 4, y - h + 4, x + 4, y, INK, 1.4)
    g.line(x + w - 4, y - h + 4, x + w - 4, y, INK, 1.4)
    for k in range(3):
        sheet_paper(g, x + 10 + k * 10, y - h - 3, -8 + k * 9)


def floor_basket(g, x, y, label, col):
    # a big sorting basket standing on (x, y) - its left foot - with a label
    g.path("M%.1f,%.1f L%.1f,%.1f L%.1f,%.1f L%.1f,%.1f Z" % (x - 2, y - 24, x + 34, y - 24, x + 31, y, x + 1, y), COL["basket"], INK, 1)
    for k in (8, 16):
        g.line(x, y - k, x + 32, y - k, "#8a6a3a", 0.7)
    g.text(x + 16, y + 11, label, 9, col, True, "middle")


def s_sort1(g, x, y):
    box(g, x, y, 245, 135, "서기가 앞(동쪽)을 볼 때 — 앞으로")
    gy = y + 122
    g.line(x + 6, gy, x + 239, gy, INK, 1.2)
    table(g, x + 70, gy, 60)
    clerk(g, x + 100, gy - 18, 1.5, 1, reach=True)
    floor_basket(g, x + 196, gy, "앞 바구니", COL["keep"])
    pawn(g, x + 48, gy, 1.4, "w")
    diver(g, x + 166, y + 54, 1.1, "w", 20)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 124, y + 66, x + 160, y + 30, x + 208, y + 92), "none", COL["keep"], 1.6, "5 3", True)
    note(g, x + 12, y + 30, "손 닿는 곳(1.5 m)에 들어오면", 9, INK)
    note(g, x + 12, y + 43, "청원서인 줄 알고 집어 던진다", 9, INK)


def s_sort2(g, x, y):
    box(g, x, y, 245, 135, "뒤를 볼 때 — '재분류' 바구니로")
    gy = y + 122
    g.line(x + 6, gy, x + 239, gy, INK, 1.2)
    table(g, x + 110, gy, 60)
    clerk(g, x + 140, gy - 18, 1.5, -1, reach=True)
    floor_basket(g, x + 14, gy, "재분류", COL["red"])
    pawn(g, x + 34, gy - 20, 1.1, "b", fallen=True)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 116, y + 66, x + 80, y + 34, x + 40, y + 92), "none", COL["red"], 1.6, "5 3", True)
    pawn(g, x + 204, gy, 1.4, "w")
    note(g, x + 120, y + 30, "되돌아가 약 5초", 10, COL["red"], True)
    note(g, x + 120, y + 43, "기다렸다 지나가면 0초", 9, INK)


def s_pile1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 — 다락 앞에 쌓은 바구니 계단")
    gy = y + 124
    g.line(x + 6, gy, x + 239, gy, INK, 1.2)
    g.rect(x + 176, y + 54, 63, 70, COL["tan"], INK, 1)
    note(g, x + 207, y + 104, "등록 다락 4.4 m", 8, INK, False, "middle")
    for row in range(5):
        for k in range(5 - row):
            bx = x + 40 + row * 26 + k * 26
            if bx + 24 > x + 176:
                continue
            g.rect(bx, gy - (row + 1) * 14, 24, 14, COL["basket"], INK, 0.8)
    clerk(g, x + 190, y + 54, 1.3, -1, reach=True)
    g.rect(x + 152, y + 40, 24, 12, COL["basket"], INK, 0.8, 0, 0.8, "3 2")
    servant_x = x + 24
    boy(g, servant_x, gy, 1.5)
    pawn(g, x + 98, gy - 42, 1.2, "w")
    pawn(g, x + 70, gy - 28, 1.2, "b")
    note(g, x + 12, y + 30, "바구니 0.6 m — 점프로 한 단씩", 9)


def s_pile2(g, x, y):
    box(g, x, y, 245, 135, "맨 위 바구니를 들어 가면")
    gy = y + 124
    g.line(x + 6, gy, x + 239, gy, INK, 1.2)
    g.rect(x + 176, y + 54, 63, 70, COL["tan"], INK, 1)
    for row in range(4):
        for k in range(4 - row):
            bx = x + 66 + row * 26 + k * 26
            g.rect(bx, gy - (row + 1) * 14, 24, 14, COL["basket"], INK, 0.8)
    clerk(g, x + 196, y + 54, 1.3, -1, reach=True)
    g.rect(x + 182, y + 28, 24, 12, COL["basket"], INK, 0.8)
    pawn(g, x + 146, gy - 42, 1.2, "w", fallen=True)
    g.line(x + 152, y + 52, x + 150, y + 74, COL["red"], 1.6, "4 3", True)
    note(g, x + 12, y + 30, "발밑이 빠져 한 단 떨어진다", 9, COL["red"], True)
    note(g, x + 12, y + 43, "아래에 새로 쌓인다(짐꾼)", 9, INK)


def ink_pool(g, x, y, rx, ry=4.0):
    g.ellipse(x, y, rx, ry, COL["ink"], INK, 0.6, 0.92)


def s_ink1(g, x, y):
    box(g, x, y, 245, 135, "사환이 잉크를 채우다 쏟는다")
    gy = y + 122
    g.line(x + 6, gy, x + 239, gy, INK, 1.2)
    lectern(g, x + 30, gy, 1.5)
    scribe(g, x + 16, gy, 1.3)
    lectern(g, x + 212, gy, 1.5)
    boy(g, x + 70, gy, 1.6)
    g.line(x + 50, gy - 22, x + 92, gy - 24, "#6b4a2a", 2.2)
    for jx in (x + 50, x + 92):
        g.rect(jx - 6, gy - 22, 12, 13, "#3a3a46", INK, 0.8, 3)
    g.path("M%d,%d q3,8 -2,16" % (x + 96, gy - 14), "none", COL["ink"], 2)
    ink_pool(g, x + 140, gy - 1, 52)
    pawn(g, x + 150, gy - 4, 1.4, "w", fallen=True)
    for k in range(3):
        g.line(x + 112 - k * 8, gy - 10 - k * 4, x + 126 - k * 8, gy - 10 - k * 4, INK, 1)
    note(g, x + 98, y + 44, "번진 잉크 위에서는 미끄러져", 9, INK)
    note(g, x + 98, y + 57, "못 멈춘다 (다이빙하면 멀리)", 9, INK)
    boy(g, x + 226, gy, 1.3, "#2f6f4e")
    g.line(x + 220, gy - 12, x + 206, gy, "#8a6a4a", 1.6)


def s_ink2(g, x, y):
    box(g, x, y, 245, 135, "다락 벽에 튄 얼룩은 잡히지 않는다")
    gy = y + 124
    g.line(x + 6, gy, x + 239, gy, INK, 1.2)
    g.rect(x + 40, y + 52, 132, 72, COL["orange"], INK, 1, 0, 0.85)
    g.rect(x + 40, y + 46, 132, 6, COL["wood"], INK, 1)
    for bx, by, rx, ry in ((x + 70, y + 78, 15, 18), (x + 136, y + 98, 19, 16), (x + 114, y + 66, 10, 11)):
        g.ellipse(bx, by, rx, ry, COL["ink"], COL["nogrip"], 1.4, 0.9)
    boy(g, x + 136, y + 46, 1.3)
    g.path("M%d,%d q2,8 -4,14" % (x + 144, y + 50), "none", COL["ink"], 2)
    pawn(g, x + 98, y + 108, 1.3, "w")
    g.line(x + 98, y + 84, x + 98, y + 60, COL["keep"], 1.6, None, True)
    pawn(g, x + 60, gy - 2, 1.2, "b", fallen=True)
    note(g, x + 10, y + 30, "주황 = 잡힘 · 검은 얼룩 = 못 잡음", 9, INK, True)
    g.line(x + 178, y + 52, x + 178, gy, INK, 0.8)
    note(g, x + 182, y + 92, "4.4 m", 9, INK)
    boy(g, x + 222, gy, 1.3, "#2f6f4e")
    g.line(x + 216, gy - 12, x + 204, gy, "#8a6a4a", 1.6)
    note(g, x + 184, y + 70, "걸레 사환", 9)


def s_scroll_low(g, x, y):
    box(g, x, y, 245, 135, "낮게 펴면 (0.5 m) — 뛰어넘기")
    gy = y + 122
    g.line(x + 6, gy, x + 239, gy, INK, 1.2)
    scribe(g, x + 30, gy, 1.4)
    scribe(g, x + 214, gy, 1.4)
    g.rect(x + 40, gy - 12, 166, 4, COL["paper"], INK, 0.8)
    pawn(g, x + 122, y + 72, 1.4, "w")
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 80, gy - 4, x + 122, y + 30, x + 164, gy - 4), "none", COL["red"], 1.4, "4 3", True)


def s_scroll_high(g, x, y):
    box(g, x, y, 245, 135, "높게 펴면 (1.2 m) — 밑으로 다이빙")
    gy = y + 122
    g.line(x + 6, gy, x + 239, gy, INK, 1.2)
    scribe(g, x + 30, gy, 1.4)
    scribe(g, x + 214, gy, 1.4)
    g.rect(x + 40, gy - 24, 166, 4, COL["paper"], INK, 0.8)
    diver(g, x + 120, gy - 7, 1.2, "b", 0)
    g.line(x + 70, gy - 7, x + 102, gy - 7, COL["red"], 1.4, "4 3", True)


def gallery_side(g, x, y, scroll_len=60, rolled=False):
    # side view: the ministers' seats (13.2 m) top left, the narrow gallery (8.8 m), the council chamber below
    top, mid = y + 52, y + 98            # 13.2 m and 8.8 m (4.4 m = 46 px)
    g.rect(x + 6, top, 110, 6, COL["wood"], INK, 1)
    g.rect(x + 108, top - 12, 4, 12, COL["wood"], INK, 0.8)
    g.rect(x + 100, mid, 139, 6, COL["wood"], INK, 1)
    g.rect(x + 6, mid + 10, 233, 27, COL["council"], "none", 0, 0.9)
    note(g, x + 40, y + 130, "회의실 (8.8 m 아래)", 9, "#ffffff")
    minister(g, x + 92, top, 1.0)
    if not rolled:
        g.rect(x + 116, top - 2, 16, scroll_len, COL["paper"], INK, 0.9)
        for k in range(1, int(scroll_len // 8)):
            g.line(x + 119, top - 2 + k * 8, x + 129, top - 2 + k * 8, "#9a8f80", 0.6)
        g.rect(x + 112, top - 2 + scroll_len, 24, 4, COL["wood"], INK, 0.8)
    else:
        g.circle(x + 124, top - 4, 6, COL["paper"], INK, 0.9)
    note(g, x + 10, top - 6, "대신석 13.2 m", 9, INK)
    note(g, x + 236, mid - 4, "회랑 8.8 m", 9, INK, False, "end")


def s_minister1(g, x, y):
    box(g, x, y, 245, 135, "읽으며 난간 너머로 늘어뜨린다")
    gallery_side(g, x, y, 22)
    pawn(g, x + 124, y + 98, 1.15, "w")
    g.line(x + 121, y + 81, x + 118, y + 74, INK, 1.4)
    g.line(x + 127, y + 81, x + 130, y + 74, INK, 1.4)
    pawn(g, x + 158, y + 98, 1.15, "b")
    pawn(g, x + 180, y + 98, 1.15, "w")
    g.line(x + 176, y + 82, x + 162, y + 82, COL["red"], 1.6, None, True)
    note(g, x + 144, y + 40, "점프해 막대를 잡는다", 9, INK, True)
    note(g, x + 144, y + 53, "곁에서 밀치기", 9, COL["red"])


def s_minister2(g, x, y):
    box(g, x, y, 245, 135, "다 읽으면 휙 감아 올린다")
    gallery_side(g, x, y, 0, rolled=True)
    pawn(g, x + 70, y + 52, 1.15, "w")
    g.line(x + 140, y + 92, x + 140, y + 58, COL["keep"], 1.8, None, True)
    note(g, x + 146, y + 64, "대신석까지", 9, COL["keep"], True)
    note(g, x + 146, y + 77, "실려 오른다", 9, COL["keep"], True)
    pawn(g, x + 186, y + 132, 1.0, "b", fallen=True)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 206, y + 90, x + 214, y + 100, x + 192, y + 124), "none", COL["red"], 1.4, "4 3", True)
    note(g, x + 238, y + 121, "밀리면 회의실로", 9, "#ffffff", True, "end")


def s_walk1(g, x, y):
    box(g, x, y, 245, 135, "위에서 본 회랑 — 벽감에 비켜 선다")
    g.rect(x + 10, y + 52, 226, 34, COL["wood"], INK, 1)
    g.rect(x + 10, y + 86, 226, 22, COL["council"], "none", 0, 0.9)
    note(g, x + 120, y + 101, "난간 너머 회의실", 9, "#ffffff", False, "middle")
    for ax in (x + 40, x + 120, x + 196):
        g.rect(ax, y + 40, 22, 12, COL["wood"], INK, 1)
    g.line(x + 10, y + 52, x + 236, y + 52, INK, 2)
    for mx, d in ((x + 92, 1), (x + 168, -1)):
        g.circle(mx, y + 70, 7, COL["violet"], INK, 1)
        g.rect(mx + 5 * d - 3, y + 64, 6, 8, COL["paper"], INK, 0.6)
        g.line(mx + 9 * d, y + 70, mx + 26 * d, y + 70, INK, 1.2, None, True)
    tpawn(g, x + 131, y + 46, "w")
    tpawn(g, x + 51, y + 46, "b")
    note(g, x + 12, y + 30, "대신은 서류만 보고 걷는다", 9, INK)


def s_walk2(g, x, y):
    box(g, x, y, 245, 135, "비키지 못하면 — 난간 쪽으로 밀린다")
    gy = y + 84
    g.rect(x + 10, gy, 150, 6, COL["wood"], INK, 1)
    g.rect(x + 156, gy - 12, 4, 12, COL["wood"], INK, 0.8)
    g.rect(x + 6, gy + 16, 233, 33, COL["council"], "none", 0, 0.9)
    minister(g, x + 110, gy, 1.3)
    g.rect(x + 116, gy - 32, 10, 12, COL["paper"], INK, 0.6)
    pawn(g, x + 200, y + 128, 1.1, "w", fallen=True)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 140, gy - 22, x + 196, gy - 30, x + 204, y + 120), "none", COL["red"], 1.4, "4 3", True)
    note(g, x + 12, y + 30, "8.8 m 아래 → 회랑 체크포인트", 9, COL["red"], True)


def s_king1(g, x, y):
    box(g, x, y, 245, 135, "위에서 본 국왕의 방 — 국왕이 거닌다")
    g.rect(x + 12, y + 22, 222, 104, COL["cream"], INK, 1)
    g.rect(x + 110, y + 18, 30, 6, COL["gold"], INK, 1)
    note(g, x + 146, y + 30, "출구", 9, INK, True)
    g.rect(x + 40, y + 50, 40, 22, COL["wood"], INK, 1)
    note(g, x + 60, y + 64, "책상", 8, "#ffffff", False, "middle")
    g.rect(x + 200, y + 40, 6, 50, "#bfe0ef", INK, 1)
    g.rect(x + 150, y + 104, 18, 16, "#2e2a28", INK, 1)
    note(g, x + 159, y + 114, "뚜껑", 7, "#ffffff", False, "middle")
    g.path("M%d,%d L%d,%d" % (x + 86, y + 76, x + 192, y + 76), "none", COL["gold"], 1.6, "5 3")
    g.circle(x + 140, y + 76, 7, COL["gold"], INK, 1)
    g.line(x + 140, y + 71, x + 140, y + 81, INK, 1.2)
    g.line(x + 136, y + 76, x + 144, y + 76, INK, 1.2)
    tpawn(g, x + 158, y + 98, "w")
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 158, y + 92, x + 110, y + 92, x + 125, y + 30), "none", COL["red"], 1.4, "4 3", True)


def s_king2(g, x, y):
    box(g, x, y, 245, 135, "부딪치면 — '무엄하다!'")
    gy = y + 122
    g.line(x + 6, gy, x + 239, gy, INK, 1.2)
    king(g, x + 70, gy, 1.5)
    guard(g, x + 150, gy, 1.4)
    pawn(g, x + 196, gy - 2, 1.2, "w", fallen=True)
    g.line(x + 166, gy - 22, x + 214, gy - 22, COL["red"], 1.8, None, True)
    note(g, x + 112, y + 34, "바닥 뚜껑 앞으로", 9, COL["red"], True)
    note(g, x + 112, y + 47, "되돌린다 (약 4초)", 9, COL["red"], True)


IDEAS = [
    {"code": "가", "name": "옮겨 거는 줄", "beat": "① 청원인 줄",
     "line": "근위병(룩)이 줄 기둥의 벨벳 줄 고리를 몇 초마다 다른 기둥으로 옮겨 건다. 굽이진 줄 칸 사이의 열린 틈이 그때마다 옮겨 가, 틈을 찾아 다음 칸으로 넘어간다.",
     "who": "근위병(룩) — 줄 끝에 서서 고리를 옮긴다", "act": "틈 찾아 달리기 · 비집기 (줄이 0.5 · 1.0 m 두 겹이라 밑으로 못 빠진다)",
     "scenes": (s_rope1, s_rope2),
     "risk": "깃발 연무뜰의 근위병 줄(군기에게만 길을 연다 — 따라 걷기)과 '근위병이 길을 여닫는다'가 닮았다. 여기는 벨벳 줄 미로이고 틈을 찾아 달린다. 열두 명이 한 틈으로 몰린다."},
    {"code": "나", "name": "창구 쪽문", "beat": "② 접수 창구",
     "line": "창살 창 열두 칸 뒤의 접수 서기가 '다음!' 하고 창살 밑 쪽문(1 × 1 m, 문턱 0.5 m)을 1.5초 열었다 닫는다. 창마다 박자가 어긋나 늘 서너 개가 열려 있다.",
     "who": "접수 서기 — 창살 너머에서 쪽문을 당겨 연다", "act": "점프 다이빙으로 쪽문 통과 · 박자 (닫히는 쪽문에 걸리면 밖으로 밀려난다)",
     "scenes": (s_hatch1, s_hatch2),
     "risk": "구멍으로 다이빙은 초상화 회랑의 빈 액자와 동작이 같다 — 여기는 제자리 쪽문이 서기의 박자로 여닫힌다."},
    {"code": "다", "name": "접수판 타고 들어가기", "beat": "② 접수 창구",
     "line": "서기가 창살 밑 틈으로 긴 접수판을 밀어 내 청원서를 받고 다시 당겨 들인다. 접수판에 올라서 있으면 서류째 안으로 실려 들어간다.",
     "who": "접수 서기 — 두 손으로 판을 밀고 당긴다", "act": "뛰어올라 버티기 · 짧게 실려 들어가기",
     "scenes": (s_board1, s_board2),
     "risk": "주방의 '도마째 솥으로'(판에 올라타 실려 감)와 꼴이 같다. 판 하나에 셋이 타면 서기가 힘겨워 흔든다."},
    {"code": "라", "name": "분류 서기의 손", "beat": "③ 분류청 → 다락 4.4",
     "line": "분류 서기가 청원서를 집어 양쪽 바구니로 던져 가른다 — 앞쪽은 '다음 부서', 뒤쪽은 '재분류'. 손 닿는 곳(1.5 m)에 온 폰도 집어 던지니 서기가 앞을 볼 때 다가간다. 마지막 서기는 다락(4.4 m) 위로 던져 올린다.",
     "who": "분류 서기 넷 — 좌우로 몸을 돌리며 집어 던진다", "act": "서기가 앞을 볼 때 일부러 잡히기 · 뒤를 볼 때 피해 지나기(박자)",
     "scenes": (s_sort1, s_sort2),
     "risk": "사람이 던지는 것은 마구간의 날뛰는 나이트와 닮았다 — 여기는 잡히는 것이 길이고 언제 다가갈지 고른다. 뒤로 던져지면 약 5초."},
    {"code": "마", "name": "바구니 산", "beat": "③ 분류청 → 다락 4.4",
     "line": "짐꾼이 다 찬 분류 바구니를 등록 다락 앞에 계단처럼 쌓고, 다락의 등록 서기가 맨 위 바구니부터 하나씩 들어 간다. 계단이 위에서부터 줄고 아래에 새로 쌓인다.",
     "who": "짐꾼(쌓는다) · 등록 서기(가져간다)", "act": "바구니 계단 오르기(0.6 m — 점프) · 빠지는 바구니에서 뛰기",
     "scenes": (s_pile1, s_pile2),
     "risk": "마구간의 건초 더미 계단 · 주방의 냄비 계단과 같은 '쌓은 것 계단' 갈래다."},
    {"code": "바", "name": "엎질러진 잉크", "beat": "④ 필경청 → 다락 8.8",
     "line": "잉크 사환이 멜대의 큰 항아리로 잉크병을 채우다 바닥에 쏟는다. 번진 잉크 위에서는 미끄러져 못 멈추고(다이빙하면 멀리 간다), 다락 벽에 튄 얼룩은 잡히지 않는다. 걸레 사환이 뒤따라 닦는다.",
     "who": "잉크 사환(쏟는다) · 걸레 사환(닦는다)", "act": "미끄러지며 방향 잡기 · 얼룩 없는 곳을 골라 벽타기",
     "scenes": (s_ink1, s_ink2),
     "risk": "미끄러운 바닥은 지금 어느 구간에도 없다. 걸음은 코드에 있는 상태 '미끌미끌'(가속 · 멈춤 · 돌기가 20 %)을 잉크 위에서 걸면 된다 — 스킬로 보이지 않게 잉크가 보여야 한다."},
    {"code": "사", "name": "사본 대조 두루마리", "beat": "④ 필경청",
     "line": "필경사 둘이 통로 양쪽에서 갓 베낀 긴 사본을 팽팽히 펴 원본과 대조하고 다시 감는다. 낮게 펴면 뛰어넘고(0.5 m), 높게 펴면 다이빙으로 밑을 지난다(1.2 m).",
     "who": "필경사 둘 — 통로 양쪽", "act": "점프 · 다이빙 (높낮이를 보고)",
     "scenes": (s_scroll_low, s_scroll_high),
     "risk": "깃발 연무뜰의 줄 넘기(게양 줄)와 동작이 같다."},
    {"code": "아", "name": "대신의 두루마리", "beat": "⑤ 대신 회랑 → 대신석",
     "line": "대신석(13.2 m)의 대신 셋이 차례로 청원서 두루마리를 난간 너머로 늘어뜨려 소리 내어 읽고, 다 읽으면 휙 감아 올린다. 끝 막대에 매달린 폰은 대신석까지 실려 오른다.",
     "who": "대신(비숍) 셋 — 읽고, 감아 올린다", "act": "좁은 회랑(폭 4 m) 달리기 · 막대에 매달려 버티기",
     "scenes": (s_minister1, s_minister2),
     "risk": "매달려 들려 오르기는 주방의 펌프 손잡이와 같다 — 여기는 셋이 차례로 내려와 좁은 회랑에서 몰려다닌다. 난간 너머로 밀리면 회의실로."},
    {"code": "자", "name": "읽으며 걷는 대신들", "beat": "⑤ 대신 회랑",
     "line": "대신 둘이 서류에 코를 박고 좁은 회랑을 오간다. 앞을 보지 않아 길에 선 폰을 난간 쪽으로 밀어붙인다. 벽감(움푹 들어간 곳)에 비켜 서거나 대신 뒤에 붙어 걷는다.",
     "who": "대신(비숍) 둘", "act": "벽감에 비켜 서기 · 뒤따라 걷기",
     "scenes": (s_walk1, s_walk2),
     "risk": "지나가는 사람 행렬은 대연회장의 웨이터 · 연무뜰의 훈련병 대열과 같은 갈래다."},
    {"code": "차", "name": "거니는 국왕", "beat": "⑦ 국왕의 방",
     "line": "국왕이 책상과 창 사이를 오가며 비서에게 답을 불러 준다. 국왕에게 부딪치면 근위병이 '무엄하다!' 하고 바닥 뚜껑 앞으로 되돌려 놓는다.",
     "who": "국왕 · 근위병(룩)", "act": "국왕의 걸음을 읽고 비켜 지나기",
     "scenes": (s_king1, s_king2),
     "risk": "따라붙는 구간 바로 뒤라 뭉친 무리를 출구 앞에서 다시 벌린다 — 권하지 않는다(국왕은 '승인'하고 문을 여는 연출로)."},
]
RECOMMENDED = ("가", "나", "라", "바", "아")

CLASH = [
    ("앞 · ①② 줄의 틈 · 창구 쪽문", "열두 명이 옮겨 가는 틈과 열린 쪽문 서너 개로 몰린다",
     "쪽문 앞의 상대를 밀어내면 다음 쪽문까지 기다린다", "미는 사람도 쪽문 앞 — 닫히는 쪽문에 같이 밀려난다", "약 3초"),
    ("가운데 · ③ 분류 서기 앞", "서기가 앞을 볼 때를 기다려 몰린다",
     "서기가 뒤를 볼 때 상대를 손 닿는 곳으로 밀면 '재분류' 바구니로 던져진다", "미는 사람도 손 닿는 곳 바로 곁에 선다", "약 5초"),
    ("가운데 · ⑤ 대신 회랑 (폭 4 m)", "내려온 두루마리 하나에 몰려 막대를 다툰다",
     "난간 너머로 밀면 회의실로 떨어진다(8.8 m)", "난간이 낮아 미는 사람도 같이 넘어간다", "약 6초 (회랑 체크포인트)"),
    ("뒤 · ⑥ 턱 · 창턱 (고르는 자리)", "바구니 넷 · 셋 앞에서 누가 먼저 탈지 버틴다",
     "안 타 본 바구니에 밀어 넣는다 — 틀리면 그 사람만 떨어진다", "디딤판이 좁아(1.5 m) 미는 사람도 같이 실리거나 우물로 떨어진다", "약 8초 (우물로는 약 3초)"),
]


# ---------------------------------------------------------------- sheet 1: ideas
def plan_map(g, x0, y0, scale=2.0):
    opt = load_option()
    a0, a1, c0, c1 = opt["room"]["rect"]
    X = lambda px: x0 + (px - a0) * scale
    Z = lambda pz: y0 + (c1 - pz) * scale
    g.rect(X(a0), Z(c1), (a1 - a0) * scale, (c1 - c0) * scale, COL["slate"], "#6b4a2a", 1.5)
    for t in opt["things"]:
        fill = t.get("fill", "stone")
        if fill == "none" or "rect" not in t:
            continue
        a, b, c, e = t["rect"]
        g.rect(X(a), Z(e), (b - a) * scale, (e - c) * scale, FILL.get(fill, fill if fill.startswith("#") else COL["stone"]),
               "#4a3a2a", 0.6, 0, t.get("opacity", 1.0))
    pts = opt["way"]
    g.path("M" + " L".join("%.1f,%.1f" % (X(p[0]), Z(p[2])) for p in pts), "none", COL["red"], 2.2)
    for n, (i, _name) in enumerate(opt["beats"]):
        p = pts[i]
        g.circle(X(p[0]), Z(p[2]), 7.5, "#ffffff", COL["red"], 1.5)
        g.text(X(p[0]), Z(p[2]) + 3.5, "①②③④⑤⑥⑦"[n], 9, COL["red"], True, "middle")
    g.text(X(0), Z(0) + 15, "입구", 10, INK, False, "middle")
    g.text(X(17), Z(c1) - 5, "출구 → 엔딩", 10, INK, False, "middle")
    yy = Z(c0) + 30
    g.line(X(a0), yy, X(a0) + 10 * scale, yy, INK, 2)
    g.text(X(a0) + 10 * scale + 5, yy + 4, "10 m", 9, INK)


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
    g.lines(x + 14, yy + 4, "앞 · 가운데 · 뒤에 고루 넷. 미는 사람도 같은 위험한 자리에 서고, 밀려나도 3 ~ 9초 안쪽이다. "
            "테스트 지표: 6 대 6에서 회랑 밀어내기와 바구니 밀어 넣기가 판마다 한 번 넘게 일어나는가.", 90, 11, COL["note"])


def time_strip(g, x, y, w):
    g.text(x, y, "권하는 짝으로 달려 보면 (손계산 · 장치 몫은 짐작)", 17, INK, True)
    px = (w - 40) / 200.0
    bx, by, bh = x, y + 40, 34
    g.rect(bx + 150 * px, by - 14, 30 * px, bh + 28, "#e6f1df", "none", 0)
    g.text(bx + 165 * px, by - 18, "목표 150 ~ 180초", 10, COL["keep"], True, "middle")
    cur = bx
    for i, (label, dist, run, device, up, extra, add) in enumerate(TIMES):
        g.rect(cur, by, run * px, bh, "#f4ecd8" if i % 2 == 0 else "#ebe0c6", INK, 0.8)
        if add:
            g.rect(cur + (run - add / RUN) * px, by, add / RUN * px, bh, "#d9e6f2", INK, 0.6, 0, 0.9)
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
    g.lines(x, by + bh + 104, "달리는 길 %d m(구조 A에서 탈것 · 벽 구간을 뺀 %d m + 줄 · 분류청 · 필경청을 늘린 %d m, 파란 칸)를 초당 %.1f m로 %d초 "
            "+ 사람 손에 실려 오르기와 벽타기(보라) %d초 + 장치 몫(주황) %.1f초. 빨간 점선은 선두 혼자 우물에서 평균 더 잃는 %d초(구간의 %d %%)로, "
            "보통 한 명의 합에는 넣지 않는다." % (round(RUN_M), round(RUN_M - ADDED), ADDED, RUN, round(RUN_M / RUN), round(UP), EXTRA,
                                          round(A_ALONE), round(100 * A_ALONE / SECTION)), 140, 11, COL["note"])


def sheet_ideas(path):
    W, cw, ch, gap = 1600, 505, 352, 12
    rows = (len(IDEAS) + 2) // 3
    top = 430
    H = top + rows * (ch + 14) + 250
    g = Svg(W, H)
    g.text(30, 40, "3-3 국왕 집무실 (구조 A 문서 우물) — 장치 아이디어 열 가지", 24, INK, True)
    g.text(30, 64, "제안 스케치 · 설계를 그린 것이지 게임 화면이 아니다 · 숫자는 손계산 · 사람이 달려 본 적 없음 · 실제 크기(폰 키 1.75 m, 층높이 4.4 m) · "
                   "흰 폰 = 백 팀, 검은 폰 = 흑 팀 · 룩 = 근위병, 비숍 = 대신, 초록 옷 = 서기, 갈색 두건 = 필경사", 12, COL["note"])
    plan_map(g, 30, 96, 1.9)
    tx = 210
    g.text(tx, 104, "비트 자리마다 들어갈 수 있는 아이디어 — 폰이 청원서처럼 다뤄진다: 줄 서고 · 접수되고 · 분류되어 던져지고 · 잉크에 젖고 · 읽히고 · 우물로 올려진다", 15, INK, True)
    rows_t = [("① 청원인 줄 (마당 0 m)", "가 옮겨 거는 줄"),
              ("② 접수 창구 (창살 창 열두 칸)", "나 창구 쪽문 · 다 접수판 타고 들어가기"),
              ("③ 분류청 → 등록 다락 (0 → 4.4 m)", "라 분류 서기의 손 · 마 바구니 산"),
              ("④ 필경청 → 다락 (4.4 → 8.8 m)", "바 엎질러진 잉크 · 사 사본 대조 두루마리"),
              ("⑤ 대신 회랑 → 대신석 (8.8 → 13.2 m)", "아 대신의 두루마리 · 자 읽으며 걷는 대신들"),
              ("⑥ 문서 우물 (13.2 → 17.6 → 22 m)", "따라붙는 구간 후보 A 갈래 도르래 · B 서류 묶음 탑 (다음 그림)"),
              ("⑦ 국왕의 방 (22 m)", "장치 없음 — 국왕이 '승인'하고 문을 연다 · 또는 차 거니는 국왕")]
    for i, (a, b) in enumerate(rows_t):
        yy = 132 + i * 26
        g.rect(tx, yy - 17, 1360, 24, "#f3ecdc" if i % 2 == 0 else PAPER, "none", 0)
        g.text(tx + 8, yy, a, 13, INK, True)
        g.text(tx + 350, yy, b, 13)
    g.text(tx, 330, "권하는 짝: ① 가 · ② 나 · ③ 라 · ④ 바 · ⑤ 아 · ⑥ 따라붙는 구간 A · ⑦ 장치 없음", 14, "#8a3a12", True)
    g.lines(tx, 350, "동작: 틈 찾기 → 다이빙 → 일부러 잡히기 → 미끄러지기 · 벽타기 → 매달리기 → 고르기 · 타기 → 달리기. 높이는 대부분 사람 손이 올려 준다"
                     "(던져 올림 · 감아 올림 · 바구니) — 같은 후반 칸의 서재(달리기 · 외우기) · 천문대(타기 · 균형 · 숨기 · 박자) · 금고실(박자 · 균형 · 오르기)과 갈린다.", 118, 12, INK)
    g.text(tx, 390, "생각했다가 뺀 것: 결재 도장 · 옥새(서재의 결재 도장) · 서랍 · 서류 칸 벽 오르기(금고실의 서랍장 벽) · 저울 · 평형추 바구니(금고실의 저울판) · 숨은 문(초상화 회랑의 그림 뒤의 문)"
                    " · 빨간 끈 장벽 뚫기(초상화 회랑의 '골라 뚫고 지나가기')", 11, COL["note"])
    g.text(tx, 407, "· 굴러오는 두루마리 · 서류통(대계단의 석상 · 금고실의 금화) · 이동 사다리(시계탑 · 성벽길) · 서류 빨랫줄 타기(왕궁 세탁장) · 누르개 · 인쇄기(마차뜰의 궤짝 · 서재의 도장)"
                    " · 서류가 날아가는 관 타기(작전실의 컨베이어)", 11, COL["note"])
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
WIN_X = (40, 110, 180, 250)          # the four office windows up the well (left edge, from the scene's x)
BASK_X = (112, 150, 188, 226)        # the four baskets off the ledge
LEDGE_Y, WIN_Y = 134, 66             # 13.2 m ledge and the 17.6 m windows (4.4 m = 46 px)


def well_walls(g, x, y):
    g.rect(x + 8, y + 22, 18, 182, COL["nogrip"], INK, 0.8, 0, 0.8)
    g.rect(x + 304, y + 22, 18, 182, COL["nogrip"], INK, 0.8, 0, 0.8)
    g.rect(x + 26, y + 22, 278, 36, "#3e3630", "none", 0, 0.6)
    note(g, x + 165, y + 33, "어두운 위쪽 — 도르래와 엇갈린 줄", 9, "#ffffff", False, "middle")
    note(g, x + 296, y + 202, "↓ 우물 바닥 0 m", 8, COL["note"], False, "end")


def top_windows(g, x, y, only=None):
    for k, wx in enumerate(WIN_X):
        if only is not None and k != only:
            continue
        g.circle(x + wx + 17, y + 46, 5, "#8f8a80", INK, 0.8)
        g.line(x + wx + 17, y + 51, x + wx + 17, y + WIN_Y, "#6b5a48", 1.0)
        g.rect(x + wx, y + WIN_Y, 34, 22, "#2e2a28", INK, 1)
        clerk(g, x + wx + 17, y + WIN_Y + 22, 0.7, 1)


def ledge(g, x, y, end=252):
    ty = y + LEDGE_Y
    g.rect(x + 26, ty, 74, 9, COL["stone"], INK, 1)
    g.rect(x + 100, ty, end - 100, 3, COL["wood"], INK, 0.7)
    note(g, x + 30, ty + 20, "턱 13.2 m", 9, COL["note"])
    note(g, x + 30, ty + 32, "디딤판 (폭 1.5 m)", 8, COL["note"])
    return ty


def rope_up(g, x, y, bx, w):
    # a basket's rope: straight up to the dark band, then across to the pulley of window w
    ty = y + LEDGE_Y
    wx = x + WIN_X[w] + 17
    g.path("M%.1f,%.1f L%.1f,%.1f C%.1f,%.1f %.1f,%.1f %.1f,%.1f" % (x + bx + 13, ty - 10, x + bx + 13, y + 58, x + bx + 13, y + 44,
                                                                    wx, y + 56, wx, y + 41), "none", "#6b5a48", 1.2)


def s_bask1(g, x, y):
    box(g, x, y, 330, 210, "옆에서 본 문서 우물 — 턱(13.2 m)의 바구니 넷")
    well_walls(g, x, y)
    top_windows(g, x, y)
    ty = ledge(g, x, y)
    for bx, w in zip(BASK_X, (3, 0, 2, 1)):
        rope_up(g, x, y, bx, w)
        basket(g, x + bx, ty - 4, 26, 16)
        g.text(x + bx + 13, ty - 12, "?", 13, COL["red"], True, "middle")
    pawn(g, x + 44, ty, 1.0, "w")
    pawn(g, x + 64, ty, 1.0, "b")
    pawn(g, x + 84, ty, 1.0, "w")
    note(g, x + 112, ty + 34, "줄이 어두운 위쪽에서 엇갈려", 9, INK)
    note(g, x + 112, ty + 47, "어느 창(부서)으로 가는지 안 보인다", 9, INK)


def s_bask2(g, x, y):
    box(g, x, y, 330, 210, "틀리면 — 엉뚱한 부서의 서기가 '반려!'")
    well_walls(g, x, y)
    top_windows(g, x, y, only=3)
    ledge(g, x, y, 120)
    basket(g, x + 216, y + WIN_Y + 30, 26, 16, tilt=-55)
    note(g, x + 230, y + WIN_Y + 14, "반려!", 12, COL["red"], True, "middle")
    pawn(g, x + 200, y + 190, 1.0, "w", fallen=True)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 214, y + WIN_Y + 40, x + 190, y + 130, x + 198, y + 180), "none", COL["red"], 1.6, "5 3", True)
    note(g, x + 32, y + 76, "위에 닿아야 안다", 10, INK, True)
    note(g, x + 32, y + 90, "(약 4초 실려 간 뒤)", 9, INK)
    note(g, x + 32, y + 108, "우물 바닥으로 →", 10, COL["red"], True)
    note(g, x + 32, y + 122, "고르던 턱에서 다시, 약 %d초" % BASKET_COST, 10, COL["red"], True)


def s_bask3(g, x, y):
    box(g, x, y, 330, 210, "남는 것 — 꼬리표와 결재 끈")
    well_walls(g, x, y)
    top_windows(g, x, y)
    ty = ledge(g, x, y)
    for bx, w in zip(BASK_X, (3, 0, 2, 1)):
        rope_up(g, x, y, bx, w)
    basket(g, x + BASK_X[0], ty - 4, 26, 16, tag="반려", tilt=-25)
    basket(g, x + BASK_X[1], ty - 4, 26, 16, ribbon=True)
    basket(g, x + BASK_X[2], ty - 4, 26, 16, tag="반려", tilt=-25)
    basket(g, x + BASK_X[3], ty - 4, 26, 16)
    g.text(x + BASK_X[3] + 13, ty - 12, "?", 13, COL["red"], True, "middle")
    note(g, x + 112, ty + 34, "빨간 꼬리표 = 엎인 바구니 (그 판 내내)", 9, COL["red"], True)
    note(g, x + 112, ty + 47, "금빛 끈 = 국왕 비서가 매어 내려보낸 것", 9, COL["keep"], True)


def s_bask4(g, x, y):
    box(g, x, y, 330, 210, "위에서 본 턱 — 디딤판에서 밀어 넣기")
    g.rect(x + 150, y + 22, 172, 184, COL["council"], "none", 0, 0.85)
    note(g, x + 316, y + 200, "우물 (빈 속)", 9, "#ffffff", False, "end")
    g.rect(x + 8, y + 22, 142, 184, COL["stone"], INK, 1)
    for k, cy in enumerate((y + 44, y + 84, y + 124, y + 164)):
        g.rect(x + 150, cy - 7, 70, 14, COL["wood"], INK, 0.8)
        g.circle(x + 236, cy, 14, COL["basket"], INK, 1)
        g.circle(x + 236, cy, 2, INK, INK, 0.5)
        if k in (1, 3):
            g.rect(x + 246, cy - 4, 12, 8, COL["red"], INK, 0.6, 1)
    tpawn(g, x + 196, y + 44, "w")
    tpawn(g, x + 180, y + 44, "b")
    g.line(x + 176, y + 36, x + 212, y + 36, COL["red"], 1.6, None, True)
    tpawn(g, x + 186, y + 104, "b")
    g.line(x + 186, y + 92, x + 186, y + 104, INK, 1.2)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 192, y + 84, x + 200, y + 96, x + 196, y + 104), "none", COL["red"], 1.4, "3 2", True)
    tpawn(g, x + 172, y + 124, "w")
    for px, py, t in ((x + 120, y + 52, "w"), (x + 124, y + 74, "b"), (x + 108, y + 96, "w"), (x + 128, y + 130, "b"), (x + 112, y + 150, "w")):
        tpawn(g, px, py, t)
    note(g, x + 16, y + 40, "턱 7 × 10 m", 9, INK, True)
    note(g, x + 16, y + 172, "디딤판엔 둘이면 꽉 찬다", 9, INK)
    note(g, x + 16, y + 186, "안 타 본 바구니로 밀어 넣거나", 9, COL["red"], True)
    note(g, x + 16, y + 200, "판 밖 우물로 (약 3초)", 9, COL["red"], True)


def tower_stair(g, x, y, rows, gone=(), q=False):
    # side view of the stair of bundle towers: rows steps, two towers each (the front one lighter)
    base = y + 186
    g.rect(x + 8, base - 6, 64, 16, COL["stone"], INK, 1)
    note(g, x + 12, base + 20, "턱 13.2 m", 9, COL["note"])
    g.rect(x + 272, y + 60, 50, 136, COL["stone"], INK, 1)
    note(g, x + 276, y + 54, "창턱 17.6 m", 9, INK, True)
    for k in range(rows):
        bx = x + 80 + k * 32
        h = (k + 1) * 18
        if (k, 0) not in gone:
            bundle(g, bx, base - 6, 24, h, fill="#efe4cc")
        if (k, 1) not in gone:
            bundle(g, bx + 6, base - 6, 24, h)
        if q:
            g.text(bx + 15, base - 12 - h, "?", 13, COL["red"], True, "middle")


def s_tower1(g, x, y):
    box(g, x, y, 330, 210, "옆에서 본 묶음 탑 계단 — 여섯 단, 단마다 둘")
    tower_stair(g, x, y, TOWER_ROWS, q=True)
    pawn(g, x + 30, y + 180, 0.9, "w")
    pawn(g, x + 50, y + 180, 0.9, "b")
    note(g, x + 14, y + 30, "빨간 끈으로 묶은 사본 묶음 — 하나는 끈이 풀려 있다", 9, COL["red"], True)


def s_tower2(g, x, y):
    box(g, x, y, 330, 210, "틀리면 — 와르르")
    tower_stair(g, x, y, 4, gone={(2, 0), (2, 1)})
    for k, (dx, dy, d) in enumerate(((130, 150, -20), (110, 166, 30), (150, 172, 10), (96, 140, -40), (170, 130, 50))):
        sheet_paper(g, x + dx, y + dy, d, 14, 10)
    pawn(g, x + 60, y + 178, 0.9, "w", fallen=True)
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 150, y + 120, x + 110, y + 100, x + 72, y + 168), "none", COL["red"], 1.6, "5 3", True)
    note(g, x + 14, y + 30, "종이가 쏟아지며 턱까지 미끄러져 내려간다", 10, COL["red"], True)
    note(g, x + 14, y + 46, "다시 올라 약 %d초 (아래 단 3초 · 위 단 8초)" % TOWER_COST, 10, INK)


def s_tower3(g, x, y):
    box(g, x, y, 330, 210, "남는 것")
    tower_stair(g, x, y, TOWER_ROWS, gone={(0, 1), (1, 0), (2, 1), (3, 1)})
    for k, (dx, dy, d) in enumerate(((30, 176, -15), (46, 170, 25), (60, 178, 5), (20, 168, 40))):
        sheet_paper(g, x + dx, y + dy, d, 12, 9)
    note(g, x + 14, y + 30, "무너진 묶음이 턱에 흩어져 그 판 내내 종이가 날린다", 9, COL["red"], True)
    note(g, x + 14, y + 44, "서 있는 탑이 곧 정답 — 위 두 단은 아직 모른다", 9, COL["keep"], True)


def s_tower4(g, x, y):
    box(g, x, y, 330, 210, "고르는 자리 — 탑 머리")
    bundle(g, x + 110, y + 190, 40, 70)
    bundle(g, x + 180, y + 190, 40, 90, fill="#efe4cc")
    bundle(g, x + 226, y + 190, 40, 90)
    g.text(x + 200, y + 92, "?", 14, COL["red"], True, "middle")
    g.text(x + 246, y + 92, "?", 14, COL["red"], True, "middle")
    pawn(g, x + 122, y + 120, 0.9, "w")
    pawn(g, x + 140, y + 120, 0.9, "b")
    g.line(x + 146, y + 110, x + 188, y + 100, COL["red"], 1.8, None, True)
    note(g, x + 14, y + 36, "탑 머리는 한두 명 — 밀어 넣기는 되지만", 10, INK, True)
    note(g, x + 14, y + 52, "무리가 뭉칠 자리는 턱뿐이다", 10, INK)


def sheet_catchup(path, numbers_path):
    W = 1600
    BH = 575
    H = 90 + 2 * (BH + 15) + 20
    g = Svg(W, H)
    g.text(30, 40, "3-3 국왕 집무실 — 따라붙는 구간 후보 둘 (감춰진 정답: 먼저 간 사람이 틀려 가며 찾고, 뒷사람은 보고 지나간다)", 22, INK, True)
    g.text(30, 64, "제안 스케치 · 손계산 · 사람이 달려 본 적 없음 · '10초 앞선 선두'는 catch-up.md의 둘만 달리는 모형 · 쉬운 길(구제)은 이번 맵들에서 하지 않는다(사용자 12-09)", 12, COL["note"])
    blocks = [
        ("A 갈래 도르래 (권함)", "⑥ 문서 우물 — 턱 13.2 m · 창턱 17.6 m, 출구 앞 약 25 m",
         "우물 둘레의 창마다 부서 서기가 도르래로 서류 바구니를 끌어올린다. 턱에는 바구니 넷, 창턱에는 셋이 우물 쪽으로 나온 디딤판 끝에 매달려 있고, 줄은 어두운 위쪽에서 "
         "도르래를 넘으며 엇갈려 어느 줄이 어느 창으로 가는지 보이지 않는다. 한 자리에 하나만 다음 자리(창턱 · 국왕의 방 바닥 뚜껑)로 가고 나머지는 엉뚱한 부서로 간다 — "
         "판마다 씨앗으로 정한다. 바구니는 누가 타야 뜬다 — 서기가 무게를 느끼면 2초 뒤 끌어올린다(넷까지).",
         (s_bask1, s_bask2, s_bask3, s_bask4),
         [("틀리면", "엉뚱한 부서의 서기가 바구니를 받아 들여다보고 '반려!' 하며 엎는다 — 위에 닿아야 알 수 있다(약 4초 실려 간 뒤. 도중에 뛰어내리면 우물로). "
                    "우물 바닥으로 떨어져(8 m 규칙) 고르던 자리의 체크포인트에서 다시 — 약 %d초" % BASKET_COST),
          ("남는 것", "엎인 바구니는 빨간 '반려' 꼬리표를 단 채 내려와 그 판 내내 매달려 있다. 맞은 바구니는 국왕 비서가 금빛 결재 끈을 매어 다시 내려보낸다. "
                    "턱 · 창턱 어디서나 보여 30초 뒤에 온 사람도 본다"),
          ("서서 고르는 자리", "턱(13.2 m, 약 7 × 10 m)과 창턱(17.6 m, 약 8 × 7 m). 바구니마다 좁은 디딤판(폭 1.5 m, 둘이면 꽉 찬다) 끝에서 탄다. 턱 · 창턱 · 국왕의 방에 체크포인트"),
          ("선두와 무리", "턱에서 넷 가운데 하나, 창턱에서 셋 가운데 하나 — 선두 혼자 평균 %.1f번 틀려 약 %d초(구간 %d초의 %d %%). 10초 앞선 선두는 나갈 때 평균 %.1f초 앞서 있고 "
                        "%d %%의 판에서 따라잡힌다(통과 기준: 절반 넘게, 2.5초 아래). 다 드러난 뒤에는 맞은 바구니 하나가 %d초마다 %d명씩 — 한꺼번에 닿은 무리는 줄을 서고(열두 명이면 마지막 넷이 %d초쯤) 여기서 다시 뭉친다"
           % (A_MEAN, round(A_ALONE), round(SECTION), round(100 * A_ALONE / SECTION), A_GAP, round(100 * A_CAUGHT), BASKET_CYCLE, BASKET_LOAD, CLUMP)),
          ("다른 구간과", "나이트 마구간의 날뛰는 나이트(골라 탄 것이 내던진다)와 같은 '골라 타기' 갈래다. 여기는 탄 것이 아니라 받는 사람이 판정하고('반려'), 길(줄)이 감춰져 있으며, "
                       "흔적이 꼬리표 · 결재 끈으로 남는다. 유리 다리 · 샹들리에 · 통구이 · 칼 아치 · 그림 뒤의 문 · 종 망치와도 틀리는 방식이 다르다"),
          ("걸리는 점", "한 번도 안 틀릴 확률이 %d %%로, 유리 다리(0.8 %%) · 샹들리에(3 %%)보다 높다 — 더 낮추려면 창턱을 둘로 나눠 셋씩 세 번 고르게 한다(4 %%). "
                      "실려 가는 4초 동안 할 일이 없으니 위의 창과 서기가 다가오는 것이 보여야 한다. 줄이 엇갈리는 것이 그럴듯해야 한다(도르래 여럿 · 어두운 위쪽). 맞은 바구니 앞 줄이 길면 바구니 크기 · 박자를 회색 상자에서 맞춘다" % round(100 * A_CLEAN))]),
        ("B 서류 묶음 탑", "⑥ 문서 우물 — 턱 13.2 → 창턱 17.6 m, 출구 앞 약 30 m",
         "필경사들이 빨간 끈으로 묶은 사본 묶음을 우물 벽에 기대어 계단처럼 쌓아 두었다. 여섯 단(0.73 m씩), 단마다 묶음 탑 둘 — 하나는 끈이 풀려 있어 올라서면 와르르 무너진다(판마다 씨앗).",
         (s_tower1, s_tower2, s_tower3, s_tower4),
         [("틀리면", "탑이 무너지며 종이가 쏟아지고 위의 폰은 턱까지 미끄러져 내려간다. 드러난 단을 다시 올라 약 %d초 — 아래 단 3초 · 위 단 8초로 고르지 않다" % TOWER_COST),
          ("남는 것", "무너진 묶음이 턱에 흩어져 그 판 내내 종이가 날린다. 서 있는 탑이 곧 정답이다"),
          ("서서 고르는 자리", "바로 아래 단의 탑 머리 — 한두 명. 무리는 턱에서만 뭉친다"),
          ("선두와 무리", "여섯 단 × ½ × %d초 = %d초(%d %%). 10초 앞선 선두 → 평균 %.1f초, %d %%의 판에서 따라잡힌다. 한 번도 안 틀릴 확률 %.1f %% — 숫자로는 A보다 세다"
           % (TOWER_COST, round(B_ALONE), round(100 * B_ALONE / SECTION), B_GAP, round(100 * B_CAUGHT), 100 * 0.5 ** TOWER_ROWS)),
          ("다른 구간과", "주방에서 내고 뽑히지 않은 후보 B(흔들리는 냄비 탑)와 같은 꼴이다. 지어진 구간에는 없다"),
          ("걸리는 점", "탑 머리가 좁아 밀어 넣기 그림이 덜 나온다. 우물의 대표 물건인 바구니 · 도르래를 쓰지 않는다. 이것을 고르시면 창턱 → 국왕의 방은 비서가 내려 주는 줄사다리로")]),
    ]
    for b, (title, where, line, scenes, rows) in enumerate(blocks):
        bx, by = 30, 90 + b * (BH + 15)
        rec = b == 0
        g.rect(bx, by, W - 60, BH, "#fffaf0" if rec else "#ffffff", "#c9a23f" if rec else "#9a8f80", 2 if rec else 1, 10)
        g.text(bx + 18, by + 32, title, 20, "#8a5a12" if rec else INK, True)
        g.text(bx + W - 80, by + 32, where, 14, COL["red"], True, "end")
        g.lines(bx + 18, by + 56, line, 125, 13, "#4a4036")
        for i, sc in enumerate(scenes):
            sc(g, bx + 18 + i * 345, by + 96)
            g.text(bx + 18 + i * 345, by + 324, ("① 고른다", "② 틀리면", "③ 남는 것", "④ 부딪치는 자리")[i], 13, INK, True)
        yy = by + 350
        for lab, txt in rows:
            g.text(bx + 18, yy, lab, 12, "#8a3a12" if lab == "걸리는 점" else "#2f6f4e", True)
            yy = g.lines(bx + 140, yy, txt, 116, 12) + 4
    g.save(path)
    with open(numbers_path, "w", encoding="utf-8", newline="\r\n") as f:
        f.write("3-3 King's Cabinet device proposal (R1111) - rough numbers, nobody has run it\n")
        f.write("recommended set, stretch by stretch (run m incl. added, run s, up s, device s, added m):\n")
        for label, dist, run, device, up, extra, add in TIMES:
            f.write("  %-10s %6.1f m %5.1f s + up %4.1f s + %4.1f s  (+%d m)  %s\n" % (label, dist, run, up, extra, add, device))
        f.write("way %.0f m in 3D as drawn; run %.0f m (%.0f m + %d m added) = %.0f s, up %.0f s (carried by people %.0f s), devices %.1f s\n"
                % (WAY3D, RUN_M, RUN_M - ADDED, ADDED, RUN_M / RUN, UP, CARRIED, EXTRA))
        f.write("ordinary runner %.0f s, twelve players %.0f s (x%.2f)\n" % (SOLO, SOLO * CROWD, CROWD))
        f.write("lead %.0f s\n" % LEAD)
        f.write("A after it is known: one basket of %d every %.0f s - the last four of twelve arriving together wait about %.0f s more\n" % (BASKET_LOAD, BASKET_CYCLE, CLUMP))
        f.write("A crossed ropes: places x baskets %s, cost %.1f s, mean wrong %.2f, alone %.1f s (%.0f %%), clean %.1f %%, gap %.2f s, caught %.0f %%\n"
                % (BASKETS, BASKET_COST, A_MEAN, A_ALONE, 100 * A_ALONE / SECTION, 100 * A_CLEAN, A_GAP, 100 * A_CAUGHT))
        f.write("B bundle towers: rows %d, cost %.1f s, alone %.1f s (%.0f %%), clean %.1f %%, gap %.2f s, caught %.0f %%\n"
                % (TOWER_ROWS, TOWER_COST, B_ALONE, 100 * B_ALONE / SECTION, 100 * 0.5 ** TOWER_ROWS, B_GAP, 100 * B_CAUGHT))
        f.write("flow model, %d rounds, entry spread 0 - %.0f s (medians over rounds; waits are means):\n" % (ROUNDS, ENTRY_SPREAD))
        for (n, h), v in FLOW.items():
            f.write("  %2d players, %-14s middle player %5.1f s | first-last in %4.1f s -> out %4.1f s"
                    " | first in still first out %3.0f %% | entry leader wrong baskets %.1f | basket wait %.1f s (max %.0f s)\n"
                    % (n, "hidden answer" if h else "nothing hidden", v["time"], v["span_in"], v["span_out"],
                       v["kept"], v["lead_wrong"], v["wait"], v["wait_max"]))
        f.write("flow model tuning handles (hidden answer, same rounds):\n")
        for (load, cycle, n), v in FLOW_KNOBS.items():
            f.write("  basket of %d back in %2.0f s, %2d players: middle player %5.1f s | first-last in %4.1f s -> out %4.1f s"
                    " | first in still first out %3.0f %% | basket wait %.1f s (max %.0f s)\n"
                    % (load, cycle, n, v["time"], v["span_in"], v["span_out"], v["kept"], v["wait"], v["wait_max"]))


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else HERE
    sheet_ideas(os.path.join(out, "R1111_KingsCabinet_Ideas.svg"))
    sheet_catchup(os.path.join(out, "R1111_KingsCabinet_CatchUp.svg"), os.path.join(HERE, "kings_cabinet_ideas_numbers.txt"))
    print(open(os.path.join(HERE, "kings_cabinet_ideas_numbers.txt"), encoding="utf-8").read())

# Sketches for the device proposal of the 2-8 Royal Jewel Workshop (structure A, light bent by mirrors, R1123).
# Eleven device ideas for the beat places, where the two teams clash, a rough time line of the recommended set,
# two hidden-answer (catch-up) candidates, and a flow model of twelve / six runners. Sketches only - the plan is
# option A of jewel_workshop_options.json; the device-stage way and every new number live in this one file;
# nothing here is in the game, and nobody has run it.
#
#   python jewel_workshop_ideas.py <out folder>
#
# Writes R1123_RoyalJewelWorkshop_Ideas.svg, R1123_RoyalJewelWorkshop_CatchUp.svg (into <out folder>) and
# jewel_workshop_ideas_numbers.txt (next to this script).
import heapq
import json
import math
import random
import re
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
OPTIONS = os.path.join(HERE, "jewel_workshop_options.json")

# ---------------------------------------------------------------- the numbers (one place)
RUN = 2.5            # m/s, a pawn's run (numbers.md, read 2026-12-20)
CROWD = 1.12         # twelve players (numbers.md)
LEAD = 10.0          # s, the lead followed through (catch-up.md)
RIDE = 0.5           # s, carried along a beam (a guess: the camera slides along it)
CHOOSE = 1.0         # s, standing at a prism before stepping in once the right branch is known

# The device-stage way of structure A. Beats 1-5 as in the structure sheet; at the end the 4.4 m climb from the
# polishing loft up to the north shelf is gone - prism 1 on the loft's north-west corner throws three branches up to
# three catching frames on the shelf's west lip (catch-up stage 1), and prism 2 on the shelf throws three to the crown
# stand (stage 2). Each point: (x, y, z, kind, name) - kind "p" walked to, "via" a mirror, "beam" the landing of a beam.
WAY = [
    (0, 0, 0, "p", ""), (0, 0, 6, "p", ""), (-20, 0, 9, "p", "① 원석 마당"), (-27, 0, 18, "p", ""), (-14, 0, 26, "p", ""),
    (4, 0, 27, "p", ""), (12, 0, 28, "p", "② 첫 보석"),
    (26, 4.4, 40, "beam", "빛 1"), (27, 4.4, 46, "p", "③ 깎는 다락"), (27, 4.4, 54, "p", ""), (25, 4.4, 57, "p", "④ 둘째 보석"),
    (9, 10.6, 67, "via", ""), (26, 8.8, 72, "beam", "빛 2"), (27, 8.8, 78, "p", "⑤ 연마 다락"), (27, 8.8, 88, "p", ""),
    (25, 8.8, 91, "p", "빛 3 뿌리"),
    (9, 15.0, 101, "via", ""), (26, 13.2, 106, "beam", "빛 3"), (27, 13.2, 110, "p", "⑥ 광내는 다락"), (24, 13.2, 115, "p", "프리즘 1"),
    (17, 17.6, 121, "beam", "선반 틀"), (18, 17.6, 127, "p", "⑦ 프리즘 2"),
    (6, 20, 125, "beam", "진열대 틀"), (0, 20, 132, "p", "출구"),
]

# Structure A comes out short of 150 s with dense devices, so the walk is lengthened (metres added per stretch): a
# wider sieve field in the yard, the cutting and grinding lofts longer, the polishing loft longer. The design document
# moves the way points (the hall grows about 30 m to the north).
ADD = {"①": 18, "③": 15, "⑤": 15, "⑥": 12, "⑦": 6}

# The recommended set, stretch by stretch: (label, first way index, last way index, device, extra seconds the device
# adds for an ordinary runner once nothing is hidden any more). The extra seconds are guesses.
STRETCHES = [
    ("① 원석 마당", 0, 6, "가 흔들 체", 20.0),
    ("③ 깎는 다락", 7, 10, "라 원석 톱 수레", 16.0),
    ("⑤ 연마 다락", 12, 15, "사 숫돌 줄", 18.0),
    ("⑥ 광내는 다락", 17, 19, "", 0.0),
    ("⑦ 선반 · 진열대", 20, 23, "", 0.0),
]

# The three timed beams: a window opens every period, for `win` s; at most `cap` pawns step in per window; a pawn who
# steps in at the window's edge misses the frame with chance `miss` (scaled by their device skill) and loses `cost` s
# (dropped into the vats, back at the beam's checkpoint, walk to the jewel).
BEAMS = [
    {"name": "빛 1 · 다 받침대 톱니", "at": "②", "period": 10.0, "win": 2.5, "cap": 6, "miss": 0.10, "cost": 7.0,
     "how": "받침대가 약 3.3초마다 한 칸, 세 칸 가운데 한 칸에서 2.5초 멈춘다"},
    {"name": "빛 2 · 바 거울판 도르래", "at": "④", "period": 8.0, "win": 2.0, "cap": 4, "miss": 0.10, "cost": 7.0,
     "how": "거울판이 평형추에 16초 주기로 흔들려 틀을 두 번 지난다"},
    {"name": "빛 3 · 자 받이 틀 수레", "at": "⑤ 끝", "period": 10.0, "win": 2.0, "cap": 4, "miss": 0.10, "cost": 7.0,
     "how": "틀이 사슬에 끌려 10초마다 빛 끝을 지난다"},
]

# The catch-up candidates. A: two prisms, three branches each, one frame of each three holds (the others tip the pawn
# into the vats). B: two rows of identical cut jewels, four then three, one real stone in each row (a paste one cracks
# under its beam halfway). c = seconds one wrong try costs (fall, checkpoint by the prism, walk back, step in).
CATCH = {
    "A": {"name": "A 기우는 받이 틀 (프리즘 둘)", "ms": (3, 3), "c": 8.0},
    "B": {"name": "B 모조 보석 (진짜 하나)", "ms": (4, 3), "c": 7.0},
}


def flat(a, b):
    return math.hypot(b[0] - a[0], b[2] - a[2])


def load_option():
    d = json.load(open(OPTIONS, encoding="utf-8"))
    return [o for o in d["options"] if o.get("recommended")][0]


def stretch_times():
    out = []
    for label, a, b, device, extra in STRETCHES:
        walked = sum(flat(WAY[i], WAY[i + 1]) for i in range(a, b) if WAY[i + 1][3] == "p")
        add = ADD.get(label[0], 0)
        out.append({"label": label, "base": walked, "add": add, "m": walked + add, "run": (walked + add) / RUN,
                    "device": device, "extra": extra})
    return out


def beam_wait(b):
    # mean wait for a pawn arriving at a random moment (it steps in at once inside a window)
    return (b["period"] - b["win"]) ** 2 / (2.0 * b["period"])


def follow_one_of(ms, c, lead=LEAD):
    # One place per entry of ms: m choices there and one goes on. The one in front tries them one by one without trying
    # one twice, so the wrong tries at a place are 0 .. m-1, each as likely. Returns the expected gap, the chance of
    # being caught, the chance of no wrong try at all and the mean number of wrong tries (catch-up.md).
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
RUN_M = sum(t["m"] for t in TIMES)
BASE_M = sum(t["base"] for t in TIMES)
ADDED = sum(t["add"] for t in TIMES)
EXTRA = sum(t["extra"] for t in TIMES)
BEAM_S = sum(beam_wait(b) + b["miss"] * b["cost"] + RIDE for b in BEAMS)
PRISM_S = 2 * (CHOOSE + RIDE)
SOLO = sum(t["run"] for t in TIMES) + EXTRA + BEAM_S + PRISM_S
WAY3D = sum(math.dist(p[:3], q[:3]) for p, q in zip(WAY, WAY[1:]))
for key, cu in CATCH.items():
    cu["gap"], cu["caught"], cu["clean"], cu["mean"] = follow_one_of(cu["ms"], cu["c"])
    cu["alone"] = cu["mean"] * cu["c"]

# ---------------------------------------------------------------- flow model (the fun check)
# Players come in spread over ENTRY_SPREAD s, each with a run factor (time x0.9 - 1.1) and a device factor (x0.6 - 1.4).
# A stretch takes run x run factor + device extra x device factor x 0.7 - 1.3. A timed beam lets a pawn step in only
# inside a window and at most `cap` per window; a pawn misses with chance miss x device factor and comes back after
# `cost`. At each prism the right branch is seeded per round; a wrong branch is known to all once a pawn has tipped off
# its frame (1 s after stepping in), the right one likewise. hidden=False is the same end with nothing hidden.
ENTRY_SPREAD, ROUNDS = 25.0, 300


def beam_pass(arrivals, b, rng, phase):
    # arrivals: list of (t, i, s, d). Returns the times the pawns leave the landing, and the waits.
    used = {}
    heap = list(arrivals)
    heapq.heapify(heap)
    out, waits = [], []
    while heap:
        t, i, s, d, first = heap.pop(0) if False else heapq.heappop(heap)
        k = math.floor((t - phase) / b["period"])
        start = phase + k * b["period"]
        if t > start + b["win"] - 0.3 or used.get(k, 0) >= b["cap"]:
            k += 1
            while used.get(k, 0) >= b["cap"]:
                k += 1
            go = phase + k * b["period"]
        else:
            go = t
        used[k] = used.get(k, 0) + 1
        waits.append(go - t)
        if rng.random() < b["miss"] * d:
            heapq.heappush(heap, (go + b["cost"], i, s, d, first if first is not None else t))
        else:
            out.append((go + RIDE, i, s, d))
    return out, waits


def prism_pass(arrivals, m, c, rng, hidden, wrongs, after):
    right = rng.randrange(m)
    wrong_known, right_known = {}, math.inf
    heap = [(t, i, s, d) for t, i, s, d in arrivals]
    heapq.heapify(heap)
    out = []
    while heap:
        t, i, s, d = heapq.heappop(heap)
        if not hidden or right_known <= t:
            b = right
        else:
            b = rng.choice([x for x in range(m) if wrong_known.get(x, math.inf) > t])
        go = t + CHOOSE
        if b == right:
            right_known = min(right_known, go + 1.0)
            out.append((go + RIDE + after * s, i, s, d))
        else:
            wrong_known[b] = min(wrong_known.get(b, math.inf), go + 1.0)
            wrongs[i] += 1
            heapq.heappush(heap, (go + c, i, s, d))
    return out


def flow_sim(n, cand="A", hidden=True, rounds=ROUNDS, seed=1123):
    rng = random.Random(seed + n + (0 if hidden else 7) + (0 if cand == "A" else 31))
    cu = CATCH[cand]
    res = {"time": [], "span_in": [], "span_out": [], "kept": 0, "wait": [], "wrong": []}
    for _ in range(rounds):
        entry = sorted([0.0] + [rng.uniform(0, ENTRY_SPREAD) for _ in range(n - 1)])
        people = [(entry[i], i, rng.uniform(0.9, 1.1), rng.uniform(0.6, 1.4)) for i in range(n)]
        wrongs = [0] * n
        stretch = {t["label"][0]: t for t in TIMES}

        def walk(group, key):
            st = stretch[key]
            return [(t + st["run"] * s + st["extra"] * d * rng.uniform(0.7, 1.3), i, s, d) for t, i, s, d in group]

        g = walk(people, "①")
        for b, key in zip(BEAMS, ("③", "⑤", "⑥")):
            g, w = beam_pass([(t, i, s, d, None) for t, i, s, d in g], b, rng, rng.uniform(0, b["period"]))
            res["wait"].extend(w)
            g = walk(g, key)
        shelf = stretch["⑦"]["run"]
        g = prism_pass(g, cu["ms"][0], cu["c"], rng, hidden, wrongs, after=shelf * 0.4)
        g = prism_pass(g, cu["ms"][1], cu["c"], rng, hidden, wrongs, after=shelf * 0.6)
        exit_t = {i: t for t, i, s, d in g}
        times = sorted(exit_t[i] - entry[i] for i in range(n))
        res["time"].append(times[n // 2])
        order = sorted(range(n), key=lambda i: exit_t[i])
        res["span_in"].append(entry[-1] - entry[0])
        res["span_out"].append(exit_t[order[-1]] - exit_t[order[0]])
        res["kept"] += order[0] == 0
        res["wrong"].append(wrongs[0])
    med = lambda v: sorted(v)[len(v) // 2]
    return {"time": med(res["time"]), "span_in": med(res["span_in"]), "span_out": med(res["span_out"]),
            "kept": 100.0 * res["kept"] / rounds, "wait": sum(res["wait"]) / len(res["wait"]),
            "wait_max": sorted(res["wait"])[int(0.95 * len(res["wait"]))],
            "lead_wrong": sum(res["wrong"]) / rounds}


FLOW = {(n, c, h): flow_sim(n, c, h) for n in (12, 6) for c in ("A", "B") for h in (True, False) if h or c == "A"}
# a tuning handle: every timed beam window one second longer
for b in BEAMS:
    b["win"] += 1.0
FLOW_WIDE = {n: flow_sim(n, "A", True) for n in (12, 6)}
for b in BEAMS:
    b["win"] -= 1.0

# ---------------------------------------------------------------- svg helpers
INK = "#3a2a1c"
PAPER = "#faf5ea"
COL = {"orange": "#e07a2e", "red": "#c0392b", "wood": "#b98a5a", "cream": "#f4ecd8", "stone": "#d9d2c3",
       "slate": "#a9b4bd", "nogrip": "#8796a3", "dark": "#4a3a2c", "copper": "#c8794a", "marble": "#eeeae2",
       "tan": "#d8c3a0", "white": "#ffffff", "sky": "#eef2f2", "keep": "#2f8a4e", "note": "#6a5f52",
       "gold": "#e0b84a", "beam": "#f3d36b", "violet": "#8e6bbf", "vat": "#c9d3d8", "iron": "#7d8288",
       "powder": "#e9edf0", "belt": "#7a4a2a", "brass": "#b08a3a", "stoneg": "#b9b2a4", "crack": "#5a5560"}
FILL = {"stone": COL["stone"], "tan": COL["tan"], "wood": COL["wood"], "dark": COL["dark"], "green": "#cfe3cc",
        "slate": COL["slate"], "copper": COL["copper"], "gold": COL["gold"], "cream": COL["cream"], "iron": COL["iron"],
        "violet": "#cdbde6", "water": "#cfe0ea"}


def esc(s):
    return str(s).replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def wrap(s, n):
    # keep a number with its unit (and "a × b") on one line: those spaces become no-break spaces
    s = re.sub(r"(?<=\d) (?=(m|초|%|명|번|단|칸|개)(\W|$))", "\u00a0", s)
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

    def line(self, x1, y1, x2, y2, stroke=INK, sw=1.4, dash=None, arrow=False, op=1.0):
        d = ' stroke-dasharray="%s"' % dash if dash else ""
        a = ' marker-end="url(#ar)"' if arrow else ""
        self.add('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="%.1f" opacity="%.2f"%s%s/>'
                 % (x1, y1, x2, y2, stroke, sw, op, d, a))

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
    fill = "#ffffff" if team == "w" else "#262626"
    g.rot(deg, x, y)
    g.poly([(x - 10 * s, y - 3 * s), (x + 4 * s, y - 5 * s), (x + 4 * s, y + 5 * s), (x - 10 * s, y + 3 * s)], fill, INK, 1)
    g.circle(x + 9 * s, y, 4.6 * s, fill, INK, 1)
    g.end()


def tpawn(g, x, y, team="w", r=4.2):
    g.circle(x, y, r, "#ffffff" if team == "w" else "#262626", INK, 1)


def box(g, x, y, w, h, title):
    g.rect(x, y, w, h, COL["sky"], "#9a8f80", 1)
    g.text(x + 6, y + 13, title, 10, COL["note"])


def note(g, x, y, s, size=9, fill=None, bold=False, anchor="start"):
    g.text(x, y, s, size, fill or COL["note"], bold, anchor)


def gear(g, cx, cy, r, teeth=10, fill=None):
    pts = []
    for k in range(teeth * 2):
        a = math.pi * k / teeth
        rr = r if k % 2 == 0 else r * 0.8
        pts.append((cx + rr * math.cos(a), cy + rr * math.sin(a)))
    g.poly(pts, fill or COL["brass"], INK, 0.8)
    g.circle(cx, cy, r * 0.25, COL["dark"], INK, 0.6)


def turn_arrow(g, cx, cy, r, cw=True):
    if cw:
        g.path("M%.1f,%.1f A%.1f,%.1f 0 0 1 %.1f,%.1f" % (cx - r, cy, r, r, cx + r * 0.7, cy - r * 0.7), "none", INK, 1.1, None, True)
    else:
        g.path("M%.1f,%.1f A%.1f,%.1f 0 0 0 %.1f,%.1f" % (cx + r, cy, r, r, cx - r * 0.7, cy - r * 0.7), "none", INK, 1.1, None, True)


def beam(g, pts, on=True, w=7):
    d = "M" + " L".join("%.1f,%.1f" % p for p in pts)
    if on:
        g.path(d, "none", COL["beam"], w, None, False, 0.75)
        g.path(d, "none", "#c99a1e", 1.0)
    else:
        g.path(d, "none", COL["beam"], w * 0.6, "5 4", False, 0.55)


def frame(g, x, y, h=20, tipped=False, dark=False):
    # the gold catching frame standing on (x, y); tipped = swung down off the lip
    col = "#3a3530" if dark else COL["gold"]
    if tipped:
        g.rect(x - 2, y, 14, h * 0.9, "none", col, 2.4)
        return
    g.rect(x - 7, y - h, 14, h, "none", col, 2.6)
    g.line(x - 9, y, x + 9, y, INK, 1.2)


def jewel(g, x, y, r=7, fill=None, cracked=False, dark=False):
    f = "#3d3a44" if dark else (fill or "#b9a3e3")
    g.poly([(x, y - r), (x + r * 0.9, y - r * 0.3), (x + r * 0.55, y + r * 0.8), (x - r * 0.55, y + r * 0.8),
            (x - r * 0.9, y - r * 0.3)], f, INK, 0.9)
    if cracked:
        g.path("M%.1f,%.1f L%.1f,%.1f L%.1f,%.1f L%.1f,%.1f" % (x - r * 0.4, y - r * 0.7, x + r * 0.1, y - r * 0.1,
                                                            x - r * 0.2, y + r * 0.2, x + r * 0.3, y + r * 0.7), "none", "#f2f2f2", 1.2)


def pedestal(g, x, y, h=10):
    g.rect(x - 6, y - h, 12, h, COL["marble"], INK, 0.8)
    gear(g, x, y - h - 1, 5.5, 8)


def mirror(g, x, y, w=26, deg=0.0):
    g.rot(deg, x, y)
    g.rect(x - w / 2, y - 2.5, w, 5, "#dfe6ea", COL["copper"], 2.2)
    g.end()


def loft(g, x0, x1, y, t=6, fill=None):
    g.rect(x0, y, x1 - x0, t, fill or COL["wood"], INK, 0.8)


def vats(g, x0, x1, y, h=10):
    g.rect(x0, y - h, x1 - x0, h, COL["vat"], INK, 0.6)
    note(g, (x0 + x1) / 2, y - 2, "연마 통", 7, "#5f6b72", False, "middle")


def ground(g, x0, x1, y):
    g.line(x0, y, x1, y, INK, 1.2)


# ---------------------------------------------------------------- the eleven ideas (each scene draws in a 245 x 135 box)
def s_sieve1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 — 매단 체가 반 박자씩 어긋난다")
    gy = y + 122
    g.rect(x + 8, gy - 12, 229, 12, COL["powder"], INK, 0.6)
    note(g, x + 122, gy - 3, "보석 가루 구덩이 1.5 m", 8, COL["note"], False, "middle")
    g.line(x + 8, y + 26, x + 212, y + 26, COL["dark"], 3)
    for tx, off in ((x + 40, 8), (x + 109, -8), (x + 198, 8)):     # tray centre, swing offset (1 m = 11 px)
        g.line(tx - 10 - off, y + 26, tx - 10, gy - 34, INK, 1)
        g.line(tx + 10 - off, y + 26, tx + 10, gy - 34, INK, 1)
        g.rect(tx - 20, gy - 36, 40, 6, COL["wood"], INK, 0.8)
    gear(g, x + 226, y + 32, 8)
    g.line(x + 226, y + 32, x + 196, y + 44, COL["belt"], 1.8)
    note(g, x + 240, y + 56, "크랭크", 8, INK, False, "end")
    pawn(g, x + 40, gy - 36, 1.1, "w")
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 50, gy - 58, x + 72, gy - 80, x + 96, gy - 58), "none", COL["red"], 1.4, "4 3", True)
    pawn(g, x + 198, gy - 36, 1.1, "b")
    note(g, x + 64, gy - 22, "0.8 m", 8, COL["keep"], True, "middle")
    note(g, x + 163, gy - 22, "2.6 m", 8, COL["red"], True, "middle")


def s_sieve2(g, x, y):
    box(g, x, y, 245, 135, "틈이 벌어질 때 뛰면 — 가루 구덩이로")
    gy = y + 122
    g.rect(x + 8, gy - 12, 229, 12, COL["powder"], INK, 0.6)
    g.line(x + 8, y + 26, x + 237, y + 26, COL["dark"], 3)
    for tx, off in ((x + 60, -12), (x + 170, 12)):
        g.line(tx - 10, y + 26, tx - 10 + off, gy - 40, INK, 1)
        g.line(tx + 10, y + 26, tx + 10 + off, gy - 40, INK, 1)
        g.rect(tx - 20 + off, gy - 42, 40, 6, COL["wood"], INK, 0.8)
    pawn(g, x + 104, gy - 12, 1.1, "w", True)
    g.line(x + 74, gy - 54, x + 98, gy - 22, COL["red"], 1.4, "4 3", True)
    note(g, x + 120, y + 44, "벌어진 틈 2.6 m", 9, COL["red"], True, "middle")
    note(g, x + 134, gy - 26, "비탈로 기어 나와", 8)
    note(g, x + 134, gy - 16, "처음 체 앞 — 약 6초", 8, COL["red"])


def s_drum1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 — 누운 굴림 통 셋이 돈다")
    gy = y + 122
    ground(g, x + 6, x + 239, gy)
    for i, cx in enumerate((x + 50, x + 122, x + 194)):
        g.circle(cx, gy - 22, 22, COL["tan"], INK, 1)
        g.line(cx - 22, gy - 22, cx + 22, gy - 22, COL["wood"], 1)
        turn_arrow(g, cx, gy - 22, 13, i != 1)
    pawn(g, x + 50, gy - 44, 1.1, "w")
    g.line(x + 140, gy - 50, x + 112, gy - 50, COL["red"], 1.4, None, True)
    note(g, x + 126, gy - 56, "거꾸로 돌면 밀린다", 8, COL["red"], False, "middle")
    note(g, x + 12, y + 30, "통 지름 4.4 m · 겉이 초당 0.8 m", 8)


def s_drum2(g, x, y):
    box(g, x, y, 245, 135, "통 사이 0.7 m 틈은 다이빙으로")
    gy = y + 122
    ground(g, x + 6, x + 239, gy)
    for cx in (x + 70, x + 176):
        g.circle(cx, gy - 30, 30, COL["tan"], INK, 1)
    diver(g, x + 124, gy - 6, 1.1, "b", 0)
    g.line(x + 96, gy - 4, x + 152, gy - 4, COL["red"], 1.2, "4 3", True)
    note(g, x + 12, y + 30, "연금술실의 굴러다니는 통 · 마차뜰의 물레방아 길과 닮았다", 8)


def s_pedestal1(g, x, y):
    box(g, x, y, 245, 135, "받침대가 한 칸 돌면 빛 끝이 옮겨 간다")
    gy = y + 122
    ground(g, x + 6, x + 100, gy)
    vats(g, x + 100, x + 239, gy, 12)
    loft(g, x + 160, x + 239, gy - 44)
    pedestal(g, x + 60, gy, 14)
    jewel(g, x + 60, gy - 26, 8)
    g.line(x + 60, gy - 20, x + 60, y + 18, COL["belt"], 1.2, "3 2")
    note(g, x + 64, y + 30, "연마 바퀴 축", 8, INK)
    beam(g, [(x + 60, gy - 26), (x + 200, gy - 66)])
    frame(g, x + 200, gy - 44, 22)
    beam(g, [(x + 60, gy - 26), (x + 236, gy - 58)], False)
    beam(g, [(x + 60, gy - 26), (x + 150, gy - 70)], False)
    pawn(g, x + 34, gy, 1.1, "w")
    pawn(g, x + 20, gy, 1.1, "b")
    note(g, x + 236, y + 30, "세 칸 가운데 한 칸만 틀", 8, "#8a6a12", True, "end")


def s_pedestal2(g, x, y):
    box(g, x, y, 245, 135, "틀에 꽂혔을 때 들어선다")
    gy = y + 122
    ground(g, x + 6, x + 100, gy)
    vats(g, x + 100, x + 239, gy, 12)
    loft(g, x + 160, x + 239, gy - 44)
    pedestal(g, x + 60, gy, 14)
    jewel(g, x + 60, gy - 26, 8)
    beam(g, [(x + 60, gy - 26), (x + 150, gy - 70)])
    pawn(g, x + 136, gy - 52, 1.0, "b")
    g.line(x + 140, gy - 46, x + 140, gy - 16, COL["red"], 1.4, "4 3", True)
    frame(g, x + 200, gy - 44, 22)
    pawn(g, x + 216, gy - 44, 1.0, "w")
    note(g, x + 236, gy - 80, "맞을 때 0.5초 뒤 틀 앞", 8, COL["keep"], True, "end")
    note(g, x + 12, y + 30, "빛 끝이 벽에 닿아 있으면 흩어져 떨어진다 — 약 7초", 8, COL["red"])


def s_saw1(g, x, y):
    box(g, x, y, 245, 135, "위에서 — 톱 수레가 다락을 가로지른다")
    g.rect(x + 20, y + 22, 205, 106, COL["tan"], INK, 0.8)
    for rx in (x + 70, x + 150):
        g.line(rx - 8, y + 22, rx - 8, y + 128, COL["iron"], 1.4)
        g.line(rx + 8, y + 22, rx + 8, y + 128, COL["iron"], 1.4)
    for rx, ry in ((x + 70, y + 54), (x + 150, y + 96)):
        g.rect(rx - 14, ry - 12, 28, 24, COL["violet"], INK, 1, 2, 0.8)
        g.poly([(rx - 9, ry - 6), (rx + 8, ry - 8), (rx + 10, ry + 6), (rx - 7, ry + 8)], COL["stoneg"], INK, 0.8)
    g.circle(x + 70, y + 28, 7, "#d9dde0", INK, 1)
    g.circle(x + 150, y + 28, 7, "#d9dde0", INK, 1)
    note(g, x + 162, y + 34, "둥근 톱 (벽 쪽)", 8, INK)
    g.line(x + 70, y + 80, x + 70, y + 64, INK, 1.2, None, True)
    g.line(x + 150, y + 118, x + 150, y + 112, INK, 1.2, None, True)
    g.path("M%d,%d L%d,%d L%d,%d L%d,%d" % (x + 30, y + 75, x + 110, y + 80, x + 120, y + 60, x + 222, y + 64), "none", COL["red"], 1.5, "5 3", True)
    tpawn(g, x + 104, y + 80, "w")
    tpawn(g, x + 190, y + 64, "b")
    note(g, x + 182, y + 122, "깎는 다락", 8, INK, False, "middle")


def s_saw2(g, x, y):
    box(g, x, y, 245, 135, "옆에서 — 원석 밑 0.7 m 틈으로 다이빙")
    gy = y + 122
    loft(g, x + 6, x + 239, gy - 4, 6)
    g.rect(x + 80, gy - 22, 90, 8, COL["violet"], INK, 1, 0, 0.8)
    for lx in (x + 86, x + 158):
        g.rect(lx, gy - 14, 6, 10, COL["iron"], INK, 0.6)
    g.poly([(x + 96, gy - 22), (x + 104, gy - 52), (x + 146, gy - 56), (x + 156, gy - 22)], COL["stoneg"], INK, 1)
    note(g, x + 126, gy - 36, "원석", 8, INK, False, "middle")
    diver(g, x + 124, gy - 9, 1.0, "w", 0)
    g.line(x + 60, gy - 9, x + 190, gy - 9, COL["red"], 1.2, "4 3", True)
    pawn(g, x + 40, gy - 4, 1.1, "b")
    note(g, x + 12, y + 30, "늦으면 수레에 밀려 다락 끝(통)으로 — 약 6초", 8, COL["red"])


def s_vise1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 — 바이스 턱이 물리면 다리가 된다")
    gy = y + 122
    vats(g, x + 6, x + 239, gy, 10)
    loft(g, x + 6, x + 70, gy - 50)
    loft(g, x + 176, x + 239, gy - 50)
    g.rect(x + 70, gy - 50, 53, 12, COL["iron"], INK, 1)
    g.rect(x + 123, gy - 50, 53, 12, COL["iron"], INK, 1)
    g.line(x + 30, gy - 30, x + 210, gy - 30, COL["dark"], 2.4)
    note(g, x + 120, gy - 20, "나사 축 (벨트가 돌린다)", 8, INK, False, "middle")
    pawn(g, x + 116, gy - 50, 1.1, "w")
    g.line(x + 128, gy - 70, x + 160, gy - 70, COL["red"], 1.3, None, True)
    note(g, x + 12, y + 30, "물려 있는 2초 동안 달려 건넌다", 8)


def s_vise2(g, x, y):
    box(g, x, y, 245, 135, "턱이 벌어지면 3 m 틈 — 통으로")
    gy = y + 122
    vats(g, x + 6, x + 239, gy, 10)
    loft(g, x + 6, x + 60, gy - 50)
    loft(g, x + 186, x + 239, gy - 50)
    g.rect(x + 60, gy - 50, 45, 12, COL["iron"], INK, 1)
    g.rect(x + 141, gy - 50, 45, 12, COL["iron"], INK, 1)
    pawn(g, x + 116, gy - 12, 1.0, "b", True)
    g.line(x + 112, gy - 60, x + 118, gy - 24, COL["red"], 1.3, "4 3", True)
    note(g, x + 12, y + 30, "빛과 같은 '박자 보고 가기'라 앞 비트와 겹친다", 8, COL["red"])


def mirror_scene(g, x, y, tilted):
    # side view looking north: the lofts stand on the east wall (right), the hanging mirror out over the vats (left);
    # the beam leaves the jewel westward, bounces off the mirror and comes back east one loft higher - a V lying down
    gy = y + 122
    vats(g, x + 6, x + 239, gy, 8)
    loft(g, x + 140, x + 239, gy - 30)
    loft(g, x + 176, x + 239, gy - 72)
    note(g, x + 136, gy - 25, "깎는 다락", 7, INK, False, "end")
    note(g, x + 214, gy - 56, "연마 다락", 7, INK, False, "middle")
    g.line(x + 239, y + 20, x + 239, gy, INK, 2)
    pedestal(g, x + 156, gy - 30, 9)
    jewel(g, x + 156, gy - 46, 7)
    for px_ in (x + 50, x + 82):
        g.line(px_, y + 16, px_, y + 40, INK, 1)
        g.circle(px_, y + 18, 3.5, COL["brass"], INK, 0.7)
    g.rect(x + 92, y + 22, 8, 12, COL["iron"], INK, 0.7)
    note(g, x + 104, y + 31, "평형추", 8, INK)
    mx, my = x + 66, y + 48
    mirror(g, mx, my, 30, 70 if not tilted else 58)
    frame(g, x + 204, gy - 72, 20)
    if not tilted:
        beam(g, [(x + 156, gy - 46), (mx + 3, my + 4), (x + 204, gy - 82)])
        pawn(g, x + 182, gy - 30, 1.0, "w")
        pawn(g, x + 204, gy - 30, 1.0, "b")
    else:
        beam(g, [(x + 156, gy - 46), (mx + 3, my + 4), (x + 238, gy - 106)], False)
        beam(g, [(x + 156, gy - 46), (mx + 3, my + 4), (x + 238, gy - 40)], False)
        pawn(g, x + 182, gy - 30, 1.0, "b")
        pawn(g, x + 204, gy - 30, 1.0, "w")


def s_mirror1(g, x, y):
    box(g, x, y, 245, 135, "거울판이 빛을 V자로 꺾어 올린다")
    mirror_scene(g, x, y, False)
    note(g, x + 12, y + 98, "거울은 설 수 없는", 8)
    note(g, x + 12, y + 109, "매단 판", 8)


def s_mirror2(g, x, y):
    box(g, x, y, 245, 135, "거울이 기울면 빛 끝이 미끄러진다")
    mirror_scene(g, x, y, True)
    note(g, x + 12, y + 98, "틀을 지날 때만", 8)
    note(g, x + 12, y + 109, "(8초에 2초)", 8)


def s_grind1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 — 숫돌 꼭대기가 다리다")
    gy = y + 122
    loft(g, x + 6, x + 239, gy - 6, 6)
    for i, cx in enumerate((x + 40, x + 94, x + 148, x + 202)):
        g.rect(cx - 22, gy - 22, 44, 16, "#cfe0ea", INK, 0.7)
        g.circle(cx, gy - 30, 21, COL["stoneg"], INK, 1)
        turn_arrow(g, cx, gy - 30, 11, i != 2)
    pawn(g, x + 94, gy - 51, 1.0, "w")
    g.line(x + 130, gy - 62, x + 116, gy - 62, COL["red"], 1.3, None, True)
    note(g, x + 148, gy - 70, "거꾸로 도는 숫돌", 8, COL["red"], True, "middle")
    note(g, x + 12, y + 30, "숫돌 지름 3.5 m · 폭 1.2 m · 한 축에 벨트로", 8)


def s_grind2(g, x, y):
    box(g, x, y, 245, 135, "거꾸로 도는 숫돌은 질주로")
    gy = y + 122
    loft(g, x + 6, x + 239, gy - 6, 6)
    for i, cx in enumerate((x + 60, x + 130, x + 200)):
        g.rect(cx - 26, gy - 22, 52, 16, "#cfe0ea", INK, 0.7)
        g.circle(cx, gy - 32, 25, COL["stoneg"], INK, 1)
        turn_arrow(g, cx, gy - 32, 13, i != 1)
    pawn(g, x + 132, gy - 57, 1.0, "b")
    g.line(x + 142, gy - 70, x + 170, gy - 70, COL["keep"], 1.6, None, True)
    note(g, x + 174, gy - 67, "질주", 8, COL["keep"], True)
    pawn(g, x + 96, gy - 14, 1.0, "w", True)
    note(g, x + 12, y + 30, "물통에서 다락 바닥으로 기어 나와 줄 앞 — 약 5초", 8, COL["red"])


def s_lap1(g, x, y):
    box(g, x, y, 245, 135, "위에서 — 다락 바닥에 박힌 연마 원판 셋")
    g.rect(x + 20, y + 22, 205, 106, COL["tan"], INK, 0.8)
    for i, cx in enumerate((x + 66, x + 122, x + 178)):
        g.circle(cx, y + 75, 26, "#d7d2c8", INK, 1)
        turn_arrow(g, cx, y + 75, 15, i % 2 == 0)
    g.path("M%d,%d L%d,%d" % (x + 30, y + 75, x + 220, y + 75), "none", COL["red"], 1.5, "5 3", True)
    tpawn(g, x + 122, y + 70, "w")
    note(g, x + 28, y + 120, "아래쪽이 다락 끝 (통)", 8, INK)


def s_lap2(g, x, y):
    box(g, x, y, 245, 135, "가장자리를 밟으면 통 쪽으로 쓸려 간다")
    g.rect(x + 20, y + 40, 205, 88, COL["tan"], INK, 0.8)
    g.circle(x + 122, y + 82, 34, "#d7d2c8", INK, 1)
    turn_arrow(g, x + 122, y + 82, 19, True)
    tpawn(g, x + 146, y + 104, "b")
    g.line(x + 148, y + 108, x + 156, y + 126, COL["red"], 1.4, None, True)
    note(g, x + 12, y + 30, "천문대의 별 톱니(도는 판) · 집무실 잉크(미끄럼)와 닮았다", 8, COL["red"])


def s_cart1(g, x, y):
    box(g, x, y, 245, 135, "빛은 그대로, 받이 틀이 오간다")
    gy = y + 122
    vats(g, x + 6, x + 239, gy, 8)
    loft(g, x + 6, x + 70, gy - 40)
    loft(g, x + 150, x + 239, gy - 62)
    jewel(g, x + 40, gy - 62, 7)
    beam(g, [(x + 40, gy - 62), (x + 196, gy - 90)])
    g.line(x + 154, gy - 60, x + 236, gy - 60, COL["iron"], 1.4, "3 2")
    frame(g, x + 170, gy - 62, 22)
    g.line(x + 180, gy - 74, x + 194, gy - 74, INK, 1.2, None, True)
    gear(g, x + 232, gy - 66, 5, 8)
    note(g, x + 204, gy - 78, "빛 끝", 8, "#8a6a12", True)
    pawn(g, x + 22, gy - 40, 1.0, "w")
    note(g, x + 12, y + 30, "틀이 빛 끝을 지나는 2초에 (10초마다)", 8)


def s_cart2(g, x, y):
    box(g, x, y, 245, 135, "틀이 지나간 뒤면 흩어져 떨어진다")
    gy = y + 122
    vats(g, x + 6, x + 239, gy, 8)
    loft(g, x + 6, x + 70, gy - 40)
    loft(g, x + 150, x + 239, gy - 62)
    jewel(g, x + 40, gy - 62, 7)
    beam(g, [(x + 40, gy - 62), (x + 196, gy - 90)])
    frame(g, x + 222, gy - 62, 22)
    pawn(g, x + 186, gy - 70, 1.0, "b")
    g.line(x + 186, gy - 66, x + 186, gy - 14, COL["red"], 1.4, "4 3", True)
    note(g, x + 12, y + 30, "틀 밖이면 다락이 아니라 통으로 — 약 7초", 8, COL["red"])


def s_bucket1(g, x, y):
    box(g, x, y, 245, 135, "바가지 사슬이 쉼 없이 오른다")
    gy = y + 122
    loft(g, x + 6, x + 120, gy - 6)
    loft(g, x + 150, x + 239, gy - 70)
    g.line(x + 128, gy - 2, x + 128, y + 24, COL["iron"], 1.4)
    g.line(x + 144, gy - 2, x + 144, y + 24, COL["iron"], 1.4)
    for k in range(5):
        by = gy - 14 - k * 20
        g.rect(x + 124, by - 8, 14, 8, COL["copper"], INK, 0.7)
    pawn(g, x + 131, gy - 54, 0.9, "w")
    g.line(x + 112, gy - 40, x + 112, gy - 80, INK, 1.2, None, True)
    note(g, x + 154, gy - 50, "가루를 선반의 체로", 8)
    note(g, x + 154, gy - 39, "4.4 m · 초당 0.6 m", 8)


def s_bucket2(g, x, y):
    box(g, x, y, 245, 135, "뒤집히기 전에 선반으로 내린다")
    gy = y + 122
    loft(g, x + 150, x + 239, gy - 70)
    g.line(x + 128, gy, x + 128, y + 24, COL["iron"], 1.4)
    g.rect(x + 124, gy - 78, 14, 8, COL["copper"], INK, 0.7)
    g.rot(70, x + 140, gy - 92)
    g.rect(x + 134, gy - 96, 14, 8, COL["copper"], INK, 0.7)
    g.end()
    pawn(g, x + 168, gy - 70, 1.0, "b")
    g.path("M%d,%d Q%d,%d %d,%d" % (x + 134, gy - 92, x + 150, gy - 110, x + 162, gy - 86), "none", COL["keep"], 1.4, None, True)
    note(g, x + 14, y + 50, "집무실 바구니", 8, COL["red"])
    note(g, x + 14, y + 62, "(실려 오르기)와", 8, COL["red"])
    note(g, x + 14, y + 74, "꼴이 닮았다", 8, COL["red"])


def s_case1(g, x, y):
    box(g, x, y, 245, 135, "앞에서 — 열린 문틀만 잡힌다")
    gy = y + 122
    for k, opened in enumerate((True, False, True, False, True)):
        cx = x + 30 + k * 42
        g.rect(cx, y + 24, 34, 84, "#e3ecef" if not opened else "#f7f3ea", INK, 1)
        if opened:
            g.rect(cx - 10, y + 24, 10, 84, COL["orange"], INK, 0.8, 0, 0.85)
    pawn(g, x + 66, gy - 44, 1.0, "w")
    note(g, x + 12, gy + 4, "주황 = 잡히는 문틀 · 유리면은 못 잡는다", 8, INK)


def s_case2(g, x, y):
    box(g, x, y, 245, 135, "문이 닫히면 밀려 떨어진다")
    gy = y + 122
    g.rect(x + 90, y + 40, 34, 74, "#e3ecef", INK, 1)
    g.rect(x + 124, y + 40, 10, 74, COL["orange"], INK, 0.8, 0, 0.85)
    g.line(x + 128, y + 76, x + 108, y + 76, INK, 1.2, None, True)
    pawn(g, x + 156, gy - 6, 1.0, "b", True)
    gear(g, x + 210, y + 72, 10)
    note(g, x + 210, y + 94, "태엽 크랭크", 8, INK, False, "middle")
    note(g, x + 12, y + 30, "집무실의 잉크 얼룩 벽(잡을 곳 고르기)과 꼴이 닮았다", 8, COL["red"])


IDEAS = [
    {"code": "가", "name": "흔들 체", "beat": "① 원석 마당",
     "line": "천장 축에서 내려온 가죽 벨트가 편심 크랭크를 돌려, 줄에 매단 큰 체(5 × 3 m) 여섯을 앞뒤로 흔든다. 이웃한 체는 반 박자 어긋나 가까워졌다(0.8 m) 멀어졌다(2.6 m) 한다. 밑은 보석 가루 구덩이.",
     "who": "편심 크랭크와 매단 체 — 천장 축의 벨트가 돌린다", "act": "흔들리는 체에서 체로 점프 · 균형",
     "scenes": (s_sieve1, s_sieve2),
     "risk": "수로 정원의 출렁 발판과 '움직이는 발판 건너기' 갈래가 같다 — 여기는 매단 것끼리 틈이 벌어졌다 좁혀진다. 체 하나에 셋이면 꽉 찬다."},
    {"code": "나", "name": "굴림 통", "beat": "① 원석 마당",
     "line": "원석의 모를 죽이는 나무 굴림 통(지름 4.4 m) 셋이 마당을 가로질러 누워 돈다. 통 위를 달려 넘고, 거꾸로 도는 통에서는 밀린다. 통 사이 0.7 m 틈은 다이빙으로.",
     "who": "굴림 통 — 바닥의 축과 벨트", "act": "도는 통 위 달리기 · 다이빙",
     "scenes": (s_drum1, s_drum2),
     "risk": "연금술실의 굴러다니는 통 · 마차뜰의 물레방아 길과 닮았다."},
    {"code": "다", "name": "받침대 톱니 (빛 1)", "beat": "② 첫 보석",
     "line": "보석 받침대가 연마 바퀴와 같은 축의 톱니로 약 3초마다 한 칸 돈다. 세 칸 가운데 한 칸에서만 빛 끝이 다락 위 금빛 받이 틀에 꽂히고(2.5초 멈춤), 나머지는 벽에 떨어진다.",
     "who": "받침대 톱니 — 연마 바퀴 축", "act": "빛 끝을 보고 기다렸다 들어서기 (기다리기)",
     "scenes": (s_pedestal1, s_pedestal2),
     "risk": "이 구간의 얼굴이고 처음 보는 동작이다. 10초에 2.5초만 열려 뭉친다 — 받침 판에서 밀어 넣기가 나온다."},
    {"code": "라", "name": "원석 톱 수레", "beat": "③ 깎는 다락",
     "line": "원석을 실은 톱 수레 둘이 레일을 따라 다락을 가로질러 벽 쪽 둥근 톱으로 밀려 가 원석을 썬다. 원석 밑 0.7 m 틈으로 다이빙해 지나거나, 수레가 지나간 뒤 달린다.",
     "who": "톱 수레 — 쇠사슬이 끈다", "act": "다이빙으로 밑 지나기 · 틈 보고 달리기",
     "scenes": (s_saw1, s_saw2),
     "risk": "'움직이는 것이 길을 가로지른다' 갈래라 대표 장치는 아니다(대표는 빛). 수레에 밀리면 다락 끝으로."},
    {"code": "마", "name": "바이스 다리", "beat": "③ 깎는 다락",
     "line": "다락이 세 토막으로 끊기고, 그 사이를 큰 세공 바이스의 턱이 잇는다. 나사 축이 돌아 턱이 물리면(2초) 다리가 되고 벌어지면 3 m 틈이다.",
     "who": "세공 바이스 — 벨트가 나사 축을 돌린다", "act": "물렸을 때 달려 건너기 (박자)",
     "scenes": (s_vise1, s_vise2),
     "risk": "빛과 같은 '박자 보고 가기'라 앞 비트(빛 1)와 동작이 겹친다."},
    {"code": "바", "name": "거울판 도르래 (빛 2)", "beat": "④ 둘째 보석",
     "line": "홀 가운데 공중에 도르래로 매단 거울판이 평형추에 천천히 흔들린다. 빛이 거울에서 V자로 꺾여 한 칸 위 다락으로 돌아가는데, 거울이 기울면 빛 끝이 벽을 따라 미끄러진다.",
     "who": "거울판 · 도르래 · 평형추", "act": "빛 끝이 틀을 지나는 짧은 때에 들어서기 (기다리기)",
     "scenes": (s_mirror1, s_mirror2),
     "risk": "카메라가 거울과 빛 끝 사이를 보고 있어야 V자가 한 화면에 든다(구조 단계 약한 곳 3)."},
    {"code": "사", "name": "숫돌 줄", "beat": "⑤ 연마 다락",
     "line": "물통에 반쯤 잠긴 세운 숫돌(지름 3.5 m) 여덟이 한 줄로 돈다. 다락 바닥은 숫돌 사이에서 끊겨 숫돌 꼭대기가 다리다. 둘은 벨트를 꼬아 걸어 거꾸로 돈다.",
     "who": "숫돌 — 천장 축의 벨트", "act": "도는 숫돌 위 달리기 · 거꾸로 도는 것은 질주",
     "scenes": (s_grind1, s_grind2),
     "risk": "시계탑의 감는 드럼(옆으로 흐르는 등) · 마차뜰의 물레방아 길과 '도는 것 위 달리기'가 닮았다 — 여기는 여럿이 한 줄로, 도는 방향이 섞인다."},
    {"code": "아", "name": "연마 원판", "beat": "⑤ 연마 다락",
     "line": "다락 바닥에 박힌 가로 연마 원판(지름 6 m) 셋이 돈다. 기름 먹인 펠트라 가장자리를 밟으면 통 쪽으로 쓸려 간다. 가운데를 디뎌 건넌다.",
     "who": "연마 원판 — 바닥 밑 축", "act": "가운데 디디기 · 다이빙으로 미끄러져 건너기",
     "scenes": (s_lap1, s_lap2),
     "risk": "천문대의 별 톱니(도는 판 위) · 집무실의 잉크(미끄럼)와 닮았다."},
    {"code": "자", "name": "받이 틀 수레 (빛 3)", "beat": "⑤ 끝 셋째 보석",
     "line": "셋째 보석의 빛은 늘 같은 곳을 가리킨다. 대신 금빛 받이 틀이 다락 끝의 사슬 레일을 따라 오가며 10초마다 빛 끝을 지난다. 틀이 빛 끝에 있을 때 들어선다.",
     "who": "받이 틀 · 사슬 레일 · 감개", "act": "틀이 오는 것을 보고 들어서기 (기다리기)",
     "scenes": (s_cart1, s_cart2),
     "risk": "빛 셋이 모두 '기다리기'다 — 받침대(빛이 돈다) · 거울(빛이 꺾인다) · 틀(받는 곳이 움직인다)로 보이는 기계를 바꿔 갈랐다."},
    {"code": "차", "name": "바가지 승강기", "beat": "⑥ 광내는 다락",
     "line": "보석 가루를 선반의 체로 올리는 바가지 사슬이 쉼 없이 오른다. 아무 바가지에나 올라타 4.4 m 올라가, 꼭대기에서 바가지가 뒤집히기 전에 선반으로 내린다.",
     "who": "바가지 사슬 — 선반 위 감개", "act": "아무 때나 올라타기 · 꼭대기에서 뛰어내리기",
     "scenes": (s_bucket1, s_bucket2),
     "risk": "따라붙는 구간을 프리즘 한 번으로 줄일 때만 쓴다. 집무실의 바구니와 꼴이 닮았다."},
    {"code": "카", "name": "진열장 문 벽", "beat": "⑥ 광내는 다락",
     "line": "선반 밑 벽이 키 4.4 m의 진열장이다. 태엽 크랭크가 보석에 바람을 쐬려고 유리문을 차례로 여닫는다. 열린 문틀만 잡히고, 문이 닫히면 잡은 폰이 밀려 떨어진다.",
     "who": "진열장 · 태엽 크랭크", "act": "열린 문틀을 골라 벽타기",
     "scenes": (s_case1, s_case2),
     "risk": "따라붙는 구간을 프리즘 한 번으로 줄일 때만 쓴다. 집무실의 잉크 얼룩 벽과 꼴이 닮았다."},
]
RECOMMENDED = ("가", "다", "라", "바", "사", "자")

CLASH = [
    ("앞 · ① 흔들 체 (체 하나 5 × 3 m)", "벌어졌다 좁혀지는 틈 앞에서 서너 명이 한 체에 몰린다",
     "흔들리는 체 끝에서 밀면 가루 구덩이로", "미는 사람도 같은 체 위 — 같이 흔들려 같이 떨어진다", "약 6초"),
    ("앞 · ② 첫 보석의 받침 판 (지름 4 m)", "10초에 2.5초만 열리는 빛 앞에 무리가 서서 기다린다",
     "빛 끝이 벽에 있을 때 상대를 빛에 밀어 넣으면 흩어져 통으로", "판이 좁아 미는 사람도 빛 가장자리에 선다", "약 7초"),
    ("가운데 · ④ 둘째 보석 (깎는 다락 북쪽 끝)", "거울이 틀을 지나는 2초를 기다린다",
     "밀어 넣기 · 다락 끝(통 쪽)으로 밀기", "다락 끝은 난간이 없다 — 같이 떨어진다", "약 7초"),
    ("가운데 · ⑤ 숫돌 위 (폭 1.2 m)", "거꾸로 도는 숫돌에서 느려진 사람 뒤로 줄이 선다",
     "부딪쳐 물통으로", "미는 사람도 도는 숫돌 위", "약 5초"),
    ("뒤 · ⑥ ⑦ 프리즘 판 (고르는 자리)", "세 갈래 앞에서 누가 먼저 들어설지 버틴다",
     "안 가 본 갈래에 밀어 넣는다 — 틀리면 그 사람만 떨어진다", "판이 좁아(폭 3 m) 미는 사람도 빛 가장자리에", "약 8초"),
]


# ---------------------------------------------------------------- sheet 1: ideas
def plan_map(g, x0, y0, scale=1.25):
    opt = load_option()
    a0, a1, c0, c1 = opt["room"]["rect"]
    X = lambda px: x0 + (px - a0) * scale
    Z = lambda pz: y0 + (c1 - pz) * scale
    g.rect(X(a0), Z(c1), (a1 - a0) * scale, (c1 - c0) * scale, COL["slate"], "#6b4a2a", 1.5)
    for t in opt["things"]:
        fill = t.get("fill", "stone")
        if fill == "none" or "rect" not in t or t.get("dashed"):
            continue
        a, b, c, e = t["rect"]
        if t.get("label", "").startswith("깎는") or t.get("label", "").startswith("연마") or t.get("label", "").startswith("광내는"):
            pass
        g.rect(X(a), Z(e), (b - a) * scale, (e - c) * scale, FILL.get(fill, fill if fill.startswith("#") else COL["stone"]),
               "#4a3a2a", 0.6, 0, t.get("opacity", 1.0))
    for t in opt["things"]:
        if t.get("dashed") and "rect" in t:
            a, b, c, e = t["rect"]
            g.rect(X(a), Z(e), (b - a) * scale, (e - c) * scale, "none", COL["copper"], 1.2, 0, 1, "4 3")
    for p, q in zip(WAY, WAY[1:]):
        if q[3] == "p":
            g.line(X(p[0]), Z(p[2]), X(q[0]), Z(q[2]), COL["red"], 2.2)
        else:
            g.line(X(p[0]), Z(p[2]), X(q[0]), Z(q[2]), "#d9a81e", 4, None, False, 0.85)
    n = 0
    for p in WAY:
        if p[4][:1] in "①②③④⑤⑥⑦":
            g.circle(X(p[0]), Z(p[2]), 7, "#ffffff", COL["red"], 1.5)
            g.text(X(p[0]), Z(p[2]) + 3.5, p[4][:1], 9, COL["red"], True, "middle")
    g.text(X(0), Z(0) + 14, "입구", 10, INK, False, "middle")
    g.text(X(0), Z(c1) - 5, "출구 → 미니게임 2", 9, INK, False, "middle")
    yy = Z(c0) + 26
    g.line(X(a0), yy, X(a0) + 10 * scale, yy, INK, 2)
    g.text(X(a0) + 10 * scale + 5, yy + 4, "10 m", 9, INK)
    g.text(X(a0), yy + 18, "금빛 = 빛줄기 · 빨강 = 걷는 길", 9, COL["note"])


def clash_panel(g, x, y, w, h):
    g.rect(x, y, w, h, "#ffffff", "#9a8f80", 1, 8)
    g.text(x + 14, y + 26, "두 팀이 부딪치는 자리 (권하는 짝으로)", 17, INK, True)
    cols = [("지점", 14, 26), ("왜 뭉치나", 300, 34), ("밀거나 잡으면", 680, 34), ("민 사람의 위험", 1060, 30), ("밀려난 값", 1400, 12)]
    for lab, cx, _n in cols:
        g.text(x + cx, y + 52, lab, 11, "#2f6f4e", True)
    g.line(x + 10, y + 58, x + w - 10, y + 58, "#c9bfae", 1)
    yy = y + 76
    for row in CLASH:
        bottom = yy
        for (lab, cx, n), cell in zip(cols, row):
            bottom = max(bottom, g.lines(x + cx, yy, cell, n, 11, INK, cx == 14))
        yy = bottom + 6
        g.line(x + 10, yy - 11, x + w - 10, yy - 11, "#ece4d4", 1)
    g.lines(x + 14, yy + 2, "앞 · 가운데 · 뒤에 다섯. 미는 사람도 같은 자리에 서고, 밀려나도 5 ~ 8초다. "
            "빛 앞에서 기다리는 무리가 이 구간의 '우당탕'이다. 테스트 지표: 6 대 6에서 빛에 밀어 넣기가 판마다 두 번 넘게 일어나는가.", 170, 11, COL["note"])


def time_strip(g, x, y, w):
    g.text(x, y, "권하는 짝으로 달려 보면 (손계산 · 장치 몫과 기다림은 짐작)", 17, INK, True)
    px = (w - 40) / 200.0
    bx, by, bh = x, y + 40, 34
    g.rect(bx + 150 * px, by - 14, 30 * px, bh + 28, "#e6f1df", "none", 0)
    g.text(bx + 165 * px, by - 18, "목표 150 ~ 180초", 10, COL["keep"], True, "middle")
    cur = bx
    pieces = []
    beams = {b["at"][:1]: b for b in BEAMS}
    order = [("①", None), ("②", "beam"), ("③", None), ("④", "beam"), ("⑤", None), ("⑤끝", "beam"), ("⑥", None), ("프리즘", "prism"), ("⑦", None)]
    tdict = {t["label"][:1]: t for t in TIMES}
    for key, kind in order:
        if kind == "beam":
            b = BEAMS[["②", "④", "⑤끝"].index(key)]
            pieces.append((b["name"].split(" · ")[0], 0, 0, beam_wait(b) + b["miss"] * b["cost"] + RIDE, b["name"].split(" · ")[1]))
        elif kind == "prism":
            pieces.append(("프리즘 둘", 0, 0, PRISM_S, "따라붙는 구간 A (다 드러난 뒤)"))
        else:
            t = tdict[key]
            pieces.append((t["label"], t["run"], t["add"] / RUN, t["extra"], t["device"]))
    for i, (label, run, add, extra, device) in enumerate(pieces):
        g.rect(cur, by, run * px, bh, "#f4ecd8" if i % 2 == 0 else "#ebe0c6", INK, 0.8)
        if add:
            g.rect(cur + (run - add) * px, by, add * px, bh, "#d9e6f2", INK, 0.6, 0, 0.9)
        if extra:
            col = COL["beam"] if run == 0 else COL["orange"]
            g.rect(cur + run * px, by, extra * px, bh, col, INK, 0.8, 0, 0.8)
        seg = (run + extra) * px
        g.text(cur + seg / 2, by + 21, label if seg > 80 else label.split(" ")[0], 10, INK, True, "middle")
        g.text(cur + seg / 2, by + bh + 16, "%d초" % round(run + extra), 9, COL["note"], False, "middle")
        if device:
            g.text(cur + seg / 2, by + bh + 32 + 13 * (2 if label == "프리즘 둘" else i % 2), device, 9, "#8a3a12", False, "middle")
        cur += seg
    alone = CATCH["A"]["alone"]
    g.rect(cur, by, alone * px, bh, "none", COL["red"], 1.4, 0, 1, "4 3")
    g.text(cur + alone * px / 2, by + 21, "+%d" % round(alone), 10, COL["red"], True, "middle")
    for t, lab, col in ((SOLO, "보통 한 명 %d초" % round(SOLO), INK), (SOLO * CROWD, "열두 명 ×1.12 → %d초" % round(SOLO * CROWD), "#2f6f4e")):
        g.line(bx + t * px, by - 8, bx + t * px, by + bh + 66, col, 1.6, "2 2")
        g.text(bx + t * px + (4 if t > SOLO else -4), by + bh + 80, lab, 11, col, True, "start" if t > SOLO else "end")
    g.lines(x, by + bh + 104, "걷는 길 %d m(구조 A에서 빛 구간을 뺀 %d m + 마당 · 깎는 다락 · 연마 다락 · 광내는 다락을 늘린 %d m, 파란 칸)를 초당 %.1f m로 %d초 "
            "+ 장치 몫(주황) %d초 + 빛 셋의 기다림 · 빗나감 · 옮겨 감(금빛) %d초 + 프리즘 둘 %d초. 빨간 점선은 선두 혼자 프리즘에서 평균 더 잃는 %d초(구간의 %d %%)로, "
            "보통 한 명의 합에는 넣지 않는다." % (round(RUN_M), round(BASE_M), ADDED, RUN, round(RUN_M / RUN), round(EXTRA), round(BEAM_S), round(PRISM_S),
                                          round(alone), round(100 * alone / SOLO)), 150, 11, COL["note"])


def beam_panel(g, x, y, w, h):
    g.rect(x, y, w, h, "#fffaf0", "#c9a23f", 2, 8)
    g.text(x + 14, y + 26, "빛 셋의 박자 (권하는 짝 · 짐작한 값)", 17, INK, True)
    yy = y + 52
    for b in BEAMS:
        g.text(x + 14, yy, b["name"], 12, "#8a3a12", True)
        yy = g.lines(x + 14, yy + 17, "%s. %g초마다 %g초 열리고, 한 번에 %d명까지 들어선다. 평균 %.1f초 기다린다. 늦게 들어서면(%d %%) 통으로 떨어져 %d초를 잃는다." % (
            b["how"], b["period"], b["win"], b["cap"], beam_wait(b), round(100 * b["miss"]), b["cost"]), 46, 11) + 10
    g.lines(x + 14, yy + 4, "빛은 코드로 그린다(모델에 넣지 않는다). 빛 끝이 금빛 받이 틀에 꽂혀 있을 때만 옮겨 주고, 틀을 벗어난 빛에 들어서면 흩어져 통으로 떨어진다(구조 단계 고를 것 3).", 46, 11, COL["note"])


def sheet_ideas(path):
    W, cw, ch, gap = 1600, 505, 352, 12
    rows = (len(IDEAS) + 1 + 2) // 3
    top = 452
    clash_h = 232
    H = top + rows * (ch + 14) + clash_h + 270
    g = Svg(W, H)
    g.text(30, 40, "2-8 왕실 세공실 (구조 A 거울에 꺾이는 빛) — 장치 아이디어 열한 가지", 24, INK, True)
    g.text(30, 64, "제안 스케치 · 설계를 그린 것이지 게임 화면이 아니다 · 숫자는 손계산 · 사람이 달려 본 적 없음 · 실제 크기(폰 키 1.75 m, 다락 사이 4.4 m) · "
                   "흰 폰 = 백 팀, 검은 폰 = 흑 팀 · 사람 · 기물 없음 — 장치는 모두 보이는 기계", 12, COL["note"])
    plan_map(g, 30, 92, 1.9)
    tx = 200
    g.text(tx, 104, "비트 자리마다 들어갈 수 있는 아이디어 — 폰이 원석처럼 다뤄진다: 체에 걸러지고 · 빛에 비춰지고 · 톱에 썰리고 · 숫돌에 갈리고 · 프리즘을 지나 왕관에 박힌다", 15, INK, True)
    rows_t = [("① 원석 마당 (바닥 0 m)", "가 흔들 체 · 나 굴림 통"),
              ("② 첫 보석 → 깎는 다락 (빛 1, 0 → 4.4 m)", "다 받침대 톱니"),
              ("③ 깎는 다락 (4.4 m)", "라 원석 톱 수레 · 마 바이스 다리"),
              ("④ 둘째 보석 → 연마 다락 (빛 2, V자, 4.4 → 8.8 m)", "바 거울판 도르래"),
              ("⑤ 연마 다락 (8.8 m) → 끝의 셋째 보석 (빛 3, V자, → 13.2 m)", "사 숫돌 줄 · 아 연마 원판  /  빛 3: 자 받이 틀 수레"),
              ("⑥ 광내는 다락 (13.2 m) → 북쪽 선반 (17.6 m)", "따라붙는 구간 1단 (다음 그림) · 또는 차 바가지 승강기 · 카 진열장 문 벽"),
              ("⑦ 북쪽 선반 → 왕관 진열대 (17.6 → 20 m)", "따라붙는 구간 2단 — 후보 A 기우는 받이 틀 · B 모조 보석 (다음 그림)")]
    for i, (a, b) in enumerate(rows_t):
        yy = 132 + i * 26
        g.rect(tx, yy - 17, 1370, 24, "#f3ecdc" if i % 2 == 0 else PAPER, "none", 0)
        g.text(tx + 8, yy, a, 13, INK, True)
        g.text(tx + 470, yy, b, 13)
    g.text(tx, 330, "권하는 짝: ① 가 · ② 다 · ③ 라 · ④ 바 · ⑤ 사 + 자 · ⑥ ⑦ 따라붙는 구간 A (빛 셋의 기계 다 · 바 · 자는 서로 자리를 바꿔도 된다)", 14, "#8a3a12", True)
    g.lines(tx, 350, "동작: 점프 · 균형 → 기다렸다 들어서기 → 다이빙 → 기다렸다 들어서기(V자) → 도는 숫돌 위 달리기 → 기다렸다 들어서기 → 고르기 둘. "
                     "높이는 모두 빛이 올려 준다(손으로 오르는 곳 없음) — 같은 중반 칸의 대계단(피하기 · 점프) · 시계탑(박자 보고 건너기 · 매달려 버티기) · 대연회장(타기 · 줄) · "
                     "주방(틈 · 매달리기) · 회랑(다이빙 · 밀기 · 멈추기)과 갈린다. 시계탑과는 '박자'가 같다 — 여기는 건너는 다리가 아니라 빛에 들어서 옮겨진다. "
                     "구조 단계의 ⑥ 4.4 m 오르기는 프리즘 1로 바꿨다(따라붙는 구간을 두 번 고르게 하려고).", 148, 12, INK)
    g.text(tx, 410, "생각했다가 뺀 것: 쪼개는 망치 · 정(마차뜰의 궤짝 · 금고실의 피스톤 — 내리찍기) · 휩쓰는 활 드릴 줄(연무뜰의 게양 줄) · 풀무 바람(연금술실의 풀무) · 돌아가는 진열 회전반(천문대 · 연금술실의 회전)", 11, COL["note"])
    g.text(tx, 427, "· 보석 저울(금고실의 저울판) · 금박 날리기 · 빛을 피하는 장치(천문대 플레어 · 금고실 레이저 — 여기 빛은 타는 것) · 빛을 가리는 차양 셔터(빛이 길이라 길이 사라져 보인다)", 11, COL["note"])
    slots = list(IDEAS)
    for i, idea in enumerate(slots):
        cx = 30 + (i % 3) * (cw + gap)
        cy = top + (i // 3) * (ch + 14)
        rec = idea["code"] in RECOMMENDED
        g.rect(cx, cy, cw, ch, "#fffaf0" if rec else "#ffffff", "#c9a23f" if rec else "#9a8f80", 2 if rec else 1, 8)
        g.text(cx + 14, cy + 26, "%s  %s%s" % (idea["code"], idea["name"], "  (권함)" if rec else ""), 17, INK, True)
        g.text(cx + cw - 14, cy + 26, idea["beat"], 12, COL["red"], True, "end")
        g.lines(cx + 14, cy + 46, idea["line"], 44, 11, "#4a4036")
        s1, s2 = idea["scenes"]
        s1(g, cx + 6, cy + 100)
        s2(g, cx + 254, cy + 100)
        yy = cy + 254
        for lab, key in (("누가 · 무엇이", "who"), ("폰이 하는 것", "act"), ("걸리는 점", "risk")):
            g.text(cx + 14, yy, lab, 11, "#8a3a12" if lab == "걸리는 점" else "#2f6f4e", True)
            yy = g.lines(cx + 100, yy, idea[key], 36, 11) + 3
    k = len(slots)
    beam_panel(g, 30 + (k % 3) * (cw + gap), top + (k // 3) * (ch + 14), cw, ch)
    clash_panel(g, 30, top + rows * (ch + 14), W - 60, clash_h)
    time_strip(g, 30, top + rows * (ch + 14) + clash_h + 40, W - 60)
    g.save(path)


# ---------------------------------------------------------------- sheet 2: catch-up candidates (each scene in 330 x 210)
def end_side(g, x, y, title):
    # the north end seen from the south-east, side cut looking north: crown stand (20 m) left, north shelf (17.6 m)
    # middle, polishing loft (13.2 m) right, vats below. 6 px a metre. Returns the key heights in px.
    box(g, x, y, 330, 210, title)
    gy = y + 200
    vats(g, x + 6, x + 324, gy, 10)
    M = 6.0
    l13, l17, l20 = gy - 13.2 * M, gy - 17.6 * M, gy - 20.0 * M
    loft(g, x + 232, x + 324, l13)
    note(g, x + 278, l13 + 17, "광내는 다락 13.2 m", 8, INK, False, "middle")
    loft(g, x + 110, x + 214, l17)
    g.rect(x + 110, l17 + 6, 104, 16, COL["nogrip"], INK, 0.6, 0, 0.8)
    note(g, x + 162, l17 + 17, "선반 17.6 m · 못 잡는 면", 7, "#ffffff", False, "middle")
    g.rect(x + 14, l20, 70, gy - 10 - l20, COL["gold"], INK, 0.8, 0, 0.35)
    loft(g, x + 14, x + 84, l20, 6, COL["gold"])
    note(g, x + 49, l20 + 22, "왕관 진열대", 8, INK, False, "middle")
    note(g, x + 49, l20 + 34, "20 m", 8, INK, False, "middle")
    g.circle(x + 40, l20 - 6, 5, "#e8a7a0", INK, 0.8)
    g.line(x + 322, gy - 10, x + 322, gy - 10 - 10 * M, INK, 2)
    note(g, x + 318, gy - 30, "10 m", 7, INK, False, "end")
    return gy, l13, l17, l20


SHELF_FRAMES = (126, 158, 190)


def prism(g, x, y):
    g.poly([(x, y - 9), (x + 7, y + 3), (x - 7, y + 3)], "#f1eefa", INK, 0.9)


def s_tilt1(g, x, y):
    gy, l13, l17, l20 = end_side(g, x, y, "① 고른다 — 프리즘 1의 세 갈래, 똑같은 틀 셋")
    prism(g, x + 250, l13 - 4)
    for fx in SHELF_FRAMES:
        beam(g, [(x + 250, l13 - 8), (x + fx, l17 - 9)], True, 4)
        frame(g, x + fx, l17, 16)
    pawn(g, x + 280, l13, 0.6, "w")
    pawn(g, x + 300, l13, 0.6, "b")
    note(g, x + 14, y + 32, "한 틀만 걸쇠가 걸려 있다 (판마다 씨앗)", 9)
    note(g, x + 14, y + 45, "겉모습 · 빛의 색 · 굵기가 모두 같다", 9)


def s_tilt2(g, x, y):
    gy, l13, l17, l20 = end_side(g, x, y, "② 틀리면 — 내리자마자 틀이 기울어 통으로")
    prism(g, x + 250, l13 - 4)
    beam(g, [(x + 250, l13 - 8), (x + 126, l17 - 9)], True, 4)
    for fx in SHELF_FRAMES[1:]:
        frame(g, x + fx, l17, 16)
    g.rot(-70, x + 118, l17)
    g.rect(x + 112, l17 - 16, 14, 16, "none", COL["gold"], 2.6)
    g.end()
    g.line(x + 106, l17 + 4, x + 104, gy - 16, COL["red"], 1.4, "4 3", True)
    pawn(g, x + 100, gy - 10, 0.6, "w", True)
    note(g, x + 14, y + 32, "그 사람만 떨어진다 — 약 8초", 9, COL["red"], True)
    note(g, x + 14, y + 45, "통에서 나와 프리즘 1 앞에서 다시", 9, COL["red"])


def s_tilt3(g, x, y):
    gy, l13, l17, l20 = end_side(g, x, y, "③ 남는 것 — 기운 틀과 통 바닥의 가루 자국")
    g.rot(-70, x + 118, l17)
    g.rect(x + 112, l17 - 16, 14, 16, "none", "#3a3530", 2.6)
    g.end()
    for fx in SHELF_FRAMES[1:]:
        frame(g, x + fx, l17, 16)
    g.rect(x + 90, gy - 10, 28, 4, "#ffffff", "#b8c0c4", 0.8, 2)
    prism(g, x + 250, l13 - 4)
    for fx in SHELF_FRAMES[1:]:
        beam(g, [(x + 250, l13 - 8), (x + fx, l17 - 9)], True, 4)
    pawn(g, x + 290, l13, 0.6, "b")
    note(g, x + 14, y + 32, "기운 틀은 그 판 내내 내려진 채 — 뒤에 온 사람도 본다", 9)
    note(g, x + 14, y + 45, "맞은 틀은 누가 내리면 꼭지가 켜진다 (코드 빛)", 9)
    note(g, x + 14, y + 58, "선반의 프리즘 2(→ 진열대 틀 셋)도 같은 방식", 9, "#8a3a12", True)


JEWELS = (246, 264, 282, 300)
PASTE_FRAMES = (122, 146, 170, 194)


def jewel_row(g, x, l13, cracked=None):
    for k, jx in enumerate(JEWELS):
        g.rect(x + jx - 5, l13 - 7, 10, 7, COL["marble"], INK, 0.6)
        jewel(g, x + jx, l13 - 13, 5.5, None, k == cracked, k == cracked)


def s_paste1(g, x, y):
    gy, l13, l17, l20 = end_side(g, x, y, "① 고른다 — 똑같이 깎은 보석 넷, 빛도 넷")
    jewel_row(g, x, l13)
    for jx, fx in zip(JEWELS, PASTE_FRAMES):
        beam(g, [(x + jx, l13 - 13), (x + fx, l17 - 8)], True, 3)
        frame(g, x + fx, l17, 14)
    pawn(g, x + 314, l13, 0.6, "w")
    note(g, x + 14, y + 32, "진짜 보석은 하나 — 나머지는 유리 모조품", 9)
    note(g, x + 14, y + 45, "(판마다 씨앗) · 선반 위 둘째 줄은 셋 (4 + 3)", 9)


def s_paste2(g, x, y):
    gy, l13, l17, l20 = end_side(g, x, y, "② 틀리면 — 타고 가는 도중 모조품이 갈라진다")
    jewel_row(g, x, l13, 1)
    beam(g, [(x + 264, l13 - 13), (x + 226, l13 - 20)], True, 3)
    beam(g, [(x + 226, l13 - 20), (x + 196, l13 - 26)], False, 3)
    g.line(x + 226, l13 - 16, x + 226, gy - 16, COL["red"], 1.4, "4 3", True)
    pawn(g, x + 224, gy - 10, 0.6, "w", True)
    note(g, x + 14, y + 32, "몸을 다 실은 뒤에야 안다", 9, COL["red"])
    note(g, x + 14, y + 45, "가운데쯤 빛이 흩어져 통으로 — 약 7초", 9, COL["red"], True)


def s_paste3(g, x, y):
    gy, l13, l17, l20 = end_side(g, x, y, "③ 남는 것 — 금 간 모조품은 꺼지고 그 빛도 없다")
    jewel_row(g, x, l13, 1)
    for k, (jx, fx) in enumerate(zip(JEWELS, PASTE_FRAMES)):
        if k != 1:
            beam(g, [(x + jx, l13 - 13), (x + fx, l17 - 8)], True, 3)
        frame(g, x + fx, l17, 14)
    note(g, x + 14, y + 32, "빛줄기가 하나 줄어 홀 어디서나 보인다", 9)
    note(g, x + 14, y + 45, "유리 징검다리의 '깨진다'와 닮았다", 9, COL["red"])


def catch_box(g, x, y, w, cu, rows):
    g.rect(x, y, w, 146, "#ffffff", "#9a8f80", 1, 6)
    yy = y + 20
    for lab, txt in rows:
        g.text(x + 12, yy, lab, 11, "#2f6f4e", True)
        yy = g.lines(x + 150, yy, txt, 96, 11) + 4


def sheet_catch(path):
    W, H = 1100, 980
    g = Svg(W, H)
    g.text(30, 40, "2-8 왕실 세공실 — 따라붙는 구간 후보 둘 (⑥ 광내는 다락 → ⑦ 북쪽 선반 → 왕관 진열대)", 21, INK, True)
    g.text(30, 62, "제안 스케치 · 북쪽 끝을 남동쪽에서 본 옆모습 · 손계산 · 사람이 달려 본 적 없음 · 두 단 모두 출구 앞 45 m 안", 12, COL["note"])
    for k, (cand, scenes) in enumerate((("A", (s_tilt1, s_tilt2, s_tilt3)), ("B", (s_paste1, s_paste2, s_paste3)))):
        cu = CATCH[cand]
        y0 = 90 + k * 430
        g.text(30, y0 + 18, cu["name"] + ("  (권함)" if cand == "A" else ""), 18, "#8a3a12" if cand == "A" else INK, True)
        for j, sc in enumerate(scenes):
            sc(g, 30 + j * 345, y0 + 32)
        n = " + ".join(str(m) for m in cu["ms"])
        rows = [
            ("선택 · 틀린 값", "%s — 자리마다 하나만 맞다. 한 번 틀리면 약 %d초(통으로 떨어져 %s 앞 체크포인트, 다시 들어서기)." % (n, cu["c"], "프리즘" if cand == "A" else "보석 줄")),
            ("선두 혼자", "평균 %.1f번 틀려 %d초를 더 잃는다(구간 %d초의 %d %%). 한 번도 안 틀릴 확률 %d %%." % (
                cu["mean"], round(cu["alone"]), round(SOLO), round(100 * cu["alone"] / SOLO), round(100 * cu["clean"]))),
            ("10초 앞선 선두", "나갈 때 평균 %.1f초 앞서고, %d %%의 판에서 따라잡힌다(통과 기준: 절반 넘게 · 2.5초 아래)." % (cu["gap"], round(100 * cu["caught"]))),
            ("다 드러난 뒤", "%s마다 고르는 1초 + 옮겨 가는 0.5초. 빛은 늘 켜져 있어 줄이 거의 없다." % ("프리즘" if cand == "A" else "보석 줄")),
        ]
        if cand == "A":
            rows += [("다른 구간과", "컨셉의 '프리즘 세 갈래'를 두 번으로. 2-7 연금술실의 갈래 관의 원(같은 원 넷 · 셋, 순간이동)과 '골라서 순간이동'이 같다 — 여기는 갈래가 다 보이고 받는 틀의 걸쇠만 감춰져 있으며, 바로 밑의 통으로 쏟아진다. 집무실의 '반려' 바구니(엎는다)와도 닮았다. 유리 징검다리(깨짐) · 샹들리에(내려앉음)와는 틀리는 방식이 다르다."),
                     ("온라인", "판마다 정답(씨앗)과 틀마다 '기울었음'을 모두에게 맞춰야 한다 — 빛 순간이동의 판정과 같이 짚는다(구조 단계 '고르신 뒤' 2).")]
        else:
            rows += [("다른 구간과", "숫자는 A보다 세다(4 + 3). 그러나 '모조품이 갈라진다'가 유리 징검다리의 '깨진다'와 닮았고, 연금술실의 원과 '골라서 순간이동'도 같다. 프리즘이 아니라 보석 일곱 개를 고른다 — 컨셉의 프리즘에서 멀어진다."),
                     ("온라인", "판마다 진짜 보석(씨앗)과 보석마다 '갈라졌음'을 모두에게 맞춘다.")]
        catch_box(g, 30, y0 + 254, W - 60, cu, rows)
    g.lines(30, 956, "따라가 보기: 선두가 10초 앞서 들어와, 자리마다 안 가 본 것을 하나씩 고른다고 셈했다(catch-up.md). 실제 사람이 하는 일(버티기 · 밀어 넣기)은 이 셈에 없다 — 회색 상자에서 먼저 볼 것.", 150, 11, COL["note"])
    g.save(path)


# ---------------------------------------------------------------- numbers file
def numbers_text():
    L = []
    L.append("2-8 왕실 세공실 (구조 A) — 장치 제안 숫자 (손계산 · 사람이 달려 본 적 없음)")
    L.append("")
    L.append("구간별 (권하는 짝)")
    for t in TIMES:
        L.append("  %-10s 걷기 %5.1f m (구조 %5.1f + 늘림 %2d) = %5.1f초, 장치 %-12s +%4.1f초" % (
            t["label"], t["m"], t["base"], t["add"], t["run"], t["device"] or "-", t["extra"]))
    for b in BEAMS:
        L.append("  %-22s 주기 %4.1f초 · 열림 %3.1f초 · 한 번에 %d명 · 평균 기다림 %3.1f초 + 빗나감 %d %% × %d초 + 옮겨 감 %.1f초 = %4.1f초 (%s)" % (
            b["name"], b["period"], b["win"], b["cap"], beam_wait(b), round(100 * b["miss"]), b["cost"], RIDE,
            beam_wait(b) + b["miss"] * b["cost"] + RIDE, b["how"]))
    L.append("  프리즘 둘 (다 드러난 뒤)  고르기 %.1f + 옮겨 감 %.1f 씩 = %.1f초" % (CHOOSE, RIDE, PRISM_S))
    L.append("  걷는 길 %.0f m (구조 A의 장치 단계 길 %.0f m + 늘림 %d m), 3D 길(빛 포함) %.0f m" % (RUN_M, BASE_M, ADDED, WAY3D))
    L.append("  보통 한 명 %.1f초 (걷기 %.1f + 장치 %.1f + 빛 %.1f + 프리즘 %.1f), 열두 명 ×%.2f → %.1f초" % (
        SOLO, RUN_M / RUN, EXTRA, BEAM_S, PRISM_S, CROWD, SOLO * CROWD))
    L.append("")
    L.append("따라붙는 구간 (선두가 %d초 앞서 들어올 때)" % LEAD)
    for key, cu in CATCH.items():
        L.append("  %s: 선택 %s, 틀린 값 %.0f초 — 선두 혼자 평균 %.2f번 틀림 = %.1f초 (구간의 %.0f %%), 한 번도 안 틀릴 확률 %.1f %%, "
                 "나갈 때 기대 격차 %.2f초, 따라잡히는 판 %.0f %%" % (cu["name"], "+".join(map(str, cu["ms"])), cu["c"], cu["mean"],
                                                         cu["alone"], 100 * cu["alone"] / SOLO, 100 * cu["clean"], cu["gap"], 100 * cu["caught"]))
    L.append("")
    L.append("흐름 모델 (%d판씩, 들어올 때 %d초에 흩어짐, 사람마다 달리기 ×0.9 ~ 1.1 · 장치 솜씨 ×0.6 ~ 1.4)" % (ROUNDS, ENTRY_SPREAD))
    for (n, c, h), r in sorted(FLOW.items(), key=lambda kv: (-kv[0][0], kv[0][1], not kv[0][2])):
        L.append("  %2d명 · %s · %s: 가운데 사람 %.1f초, 폭 %.1f → %.1f초, 1등이 그대로 1등 %.0f %%, 빛 앞 기다림 평균 %.1f초(길게 기다린 5 %%는 %.1f초 넘게), 들어올 때 1등의 틀림 %.2f번" % (
            n, CATCH[c]["name"].split(" (")[0], "감춰진 정답" if h else "숨긴 것 없음", r["time"], r["span_in"], r["span_out"], r["kept"],
            r["wait"], r["wait_max"], r["lead_wrong"]))
    for n, r in FLOW_WIDE.items():
        L.append("  손잡이 — 빛마다 열린 때 1초 더(%d명, A, 감춰진 정답): 가운데 사람 %.1f초, 폭 %.1f → %.1f초, 1등 그대로 %.0f %%, 기다림 %.1f초(5 %%는 %.1f초 넘게)" % (
            n, r["time"], r["span_in"], r["span_out"], r["kept"], r["wait"], r["wait_max"]))
    return "\n".join(L) + "\n"


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else HERE
    sheet_ideas(os.path.join(out, "R1123_RoyalJewelWorkshop_Ideas.svg"))
    sheet_catch(os.path.join(out, "R1123_RoyalJewelWorkshop_CatchUp.svg"))
    txt = numbers_text()
    with open(os.path.join(HERE, "jewel_workshop_ideas_numbers.txt"), "w", encoding="utf-8", newline="\r\n") as f:
        f.write(txt)
    print(txt)

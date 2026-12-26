# -*- coding: utf-8 -*-
"""
R1123 2-8 royal jewel workshop - what to change after the user's first run of the graybox (2026-12-20).

The user ran the graybox in Unity and asked (in Korean, quoted in the design document's top section):
  1. the two sieve lines make an L (south row west, west row north) - the same device twice is dull: another level
     for the west row;
  2. the light rides: no teleport; the light stays put with no device and riding it carries you "whoosh", like a
     spaceship - more ideas welcome;
  3. the mirror pulley (light 2) is too hard for a first-timer: think how its light can be used as a device, and the
     same for the top light (light 3).

One sheet (Docs/PawnRush/Mockups/R1123_RoyalJewelWorkshop_Rework.svg) and the numbers (jewel_workshop_rework_numbers.txt).
The numbers here are hand reckoning (numbers.md speeds, guesses marked); the built section's C# constants
(RoyalJewelWorkshopBuilder / RoyalJewelWorkshopTimes) are where the places come from.

    python -I -X utf8 jewel_workshop_rework.py [out_dir]
"""
import math
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))

# ---------------------------------------------------------------- the numbers (one place)
RUN = 2.5            # m/s (numbers.md)
LEAD = 10.0          # s, the lead followed through (catch-up.md)
READ = 0.5           # s, reading a beat
OLD_TOTAL = 152.2    # s, design v0.1's ordinary player (the graybox kept it)

# The built places (RoyalJewelWorkshopBuilder, section frame: x east, y up, z north; metres).
GEM_UP = 1.2         # the jewel sits this high over its plate
PLATE1, PLATE2, PLATE3 = (13.0, 0.0, 32.0), (11.0, 4.4, 63.0), (1.0, 8.8, 98.0)
MIRROR1, MIRROR2 = (8.0, 11.0, 75.0), (6.0, 15.5, 110.0)
FRAME1, FRAME2, FRAME3 = (27.5, 4.4, 43.6), (27.5, 8.8, 75.0), (27.5, 13.2, 104.8)
PRISM1, PRISM2 = (4.0, 13.2, 116.0), (28.0, 17.6, 134.0)
SHELF_FRAME, STAND_FRAME = (24.0, 17.6, 125.8), (7.2, 20.0, 130.0)
LINE2_M = 19.1       # the west sieve row (x -30 .. -25, z 11.5 .. 30.6)

# Riding a light: step into the gold ring at the jewel, the body floats (no gravity) and is carried along the beam's
# middle at RIDE_V, eased in and out over RAMP s each end, set down on the catching frame.
RIDE_V = 12.0        # m/s (a choice: about 3 s for the long V beams)
RAMP = 0.4           # s at each end
DODGE_V = 8.0        # m/s on the beam with machines across it (idea ㄴ), so there is time to see them


def dist(a, b):
    return math.sqrt(sum((b[i] - a[i]) ** 2 for i in range(3)))


def up(p, h=GEM_UP):
    return (p[0], p[1] + h, p[2])


def ride_s(m, v=RIDE_V):
    # eased in over RAMP from 0 to v and out the same: the two ends cover v * RAMP between them
    return (m - v * RAMP) / v + 2 * RAMP


BEAMS = [
    ("빛 1 (첫 보석 → 깎는 다락)", dist(up(PLATE1), FRAME1)),
    ("빛 2 (둘째 보석 → 거울 1 → 연마 다락)", dist(up(PLATE2), MIRROR1) + dist(MIRROR1, FRAME2)),
    ("빛 3 (셋째 보석 → 거울 2 → 광내는 다락)", dist(up(PLATE3), MIRROR2) + dist(MIRROR2, FRAME3)),
    ("프리즘 1 (→ 북쪽 선반)", dist(up(PRISM1), SHELF_FRAME)),
    ("프리즘 2 (→ 왕관 진열대)", dist(up(PRISM2), STAND_FRAME)),
]

# ---- 1. the west row of the yard (19.1 m north over the dust pit). Each: (code, name, seconds for an ordinary player
# alone, how the seconds come). The old row: move 8.2 + wait 4.1 + falls 2.4 (design v0.1, beat 1).
OLD_LINE2 = 8.2 + 4.1 + 2.4
CLAW_T, CLAW_DANGER, CLAW_SPOTS, CLAW_GRAB, CLAW_COST = 9.0, 2.5, 3, 0.04, 9.0   # guesses
HOOK_GAP, HOOK_V, HOOK_MISS, HOOK_COST = 3.0, 2.0, 0.10, 8.0                    # guesses
SINK_HOP, SINK_FALL, SINK_COST = 1.0, 0.10, 8.0                                 # guesses


def yard_claw():
    walk = LINE2_M / RUN
    wait = CLAW_SPOTS * (CLAW_DANGER / CLAW_T) * (CLAW_DANGER / 2)
    fail = CLAW_SPOTS * CLAW_GRAB * CLAW_COST
    return walk + wait + fail + READ, "걷기 %.1f + 그림자 기다림 %.1f + 잡혀 가는 값 %.1f + 읽기 %.1f" % (walk, wait, fail, READ)


def yard_hook():
    wait = HOOK_GAP / HOOK_V / 2
    ride = LINE2_M / HOOK_V
    fail = HOOK_MISS * HOOK_COST
    return wait + ride + fail + READ, "갈고리 기다림 %.1f + 매달려 %.1f + 놓친 값 %.1f + 읽기 %.1f" % (wait, ride, fail, READ)


def yard_sink():
    walk = LINE2_M / RUN
    fail = SINK_FALL * SINK_COST
    return walk + SINK_HOP + fail + READ, "걷기 %.1f + 디딤 %.1f + 잠긴 값 %.1f + 읽기 %.1f" % (walk, SINK_HOP, fail, READ)


YARD = {"가": yard_claw(), "나": yard_hook(), "다": yard_sink()}

# ---- 3. the light devices. Old seconds (design v0.1 time budget): light 1 4.3, light 2 3.8, light 3 6.0; a prism's
# 0.5 s ride. New: a plain ride for light 1; for lights 2 and 3 one of these.
OLD_L1, OLD_L2, OLD_L3, OLD_PRISM_RIDE = 4.3, 3.8, 6.0, 0.5
PUSH1, PUSH2, PUSH3, HOLD, SLIP = 2.5, 1.6, 1.2, 10.0, 4.0      # ㄱ capstan: seconds to aim the light by 1 / 2 / 3 pushers
SHUT_HOLD, SHUT_RUN, SHUT_MISS, SHUT_COST = 3.0, 1.2, 0.05, 3.0  # ㄷ shutter pad
DODGE_N, DODGE_HIT, FALL_BACK = 2, 0.12, 2.5                     # ㄴ machines across the beam, hit chance each (guess)
STEP_N, STEP_PLATE = 3, 0.6                                      # ㅁ short beams and the step on each hanging plate


def light_plain(m):
    return READ * 0 + 0.5 + ride_s(m) + READ


def light_capstan(m):
    return 0.5 + PUSH1 + 4.0 / RUN + ride_s(m) + READ


def light_dodge(m):
    r = ride_s(m, DODGE_V)
    return 0.5 + r + DODGE_N * DODGE_HIT * (FALL_BACK + 1.0 + r) + READ


def light_shutter(m):
    return 0.5 + SHUT_RUN + ride_s(m) + SHUT_MISS * SHUT_COST + READ


def light_steps(m):
    return 0.5 + sum(ride_s(m / STEP_N) for _ in range(STEP_N)) + (STEP_N - 1) * STEP_PLATE + READ


L1M, L2M, L3M, P1M, P2M = (b[1] for b in BEAMS)
LIGHTS = {
    "ㄱ": {"④": light_capstan(L2M), "⑤ 끝": light_capstan(L3M)},
    "ㄴ": {"④": light_dodge(L2M), "⑤ 끝": light_dodge(L3M)},
    "ㄷ": {"④": light_shutter(L2M), "⑤ 끝": light_shutter(L3M)},
    "ㅁ": {"④": light_steps(L2M), "⑤ 끝": light_steps(L3M)},
}
NEW_L1 = light_plain(L1M)
PRISM_RIDES = ride_s(P1M) + ride_s(P2M) - 2 * OLD_PRISM_RIDE


def total(yard, l2, l3):
    return (OLD_TOTAL - OLD_LINE2 + YARD[yard][0] + (NEW_L1 - OLD_L1) + (LIGHTS[l2]["④"] - OLD_L2)
            + (LIGHTS[l3]["⑤ 끝"] - OLD_L3) + PRISM_RIDES)


def follow(ms, cs, lead):
    # catch-up.md's model with a cost per stage: the one in front tries the m choices one by one
    dist_ = {0.0: 1.0}
    for m, c in zip(ms, cs):
        nxt = {}
        for k, p in dist_.items():
            for w in range(m):
                key = round(k + w * c, 3)
                nxt[key] = nxt.get(key, 0.0) + p / m
        dist_ = nxt
    gap = sum(p * max(0.0, lead - k) for k, p in dist_.items())
    caught = sum(p for k, p in dist_.items() if k >= lead)
    return gap, caught


PRISM_COST = (6.6, 5.8)                       # design v0.1: a wrong frame at prism 1 / 2
OLD_CATCH = follow((3, 3), PRISM_COST, LEAD)
CAP_LEAD = LEAD - PUSH1 if LEAD <= PUSH1 + HOLD else LEAD   # the follower rides the light the leader aimed
NEW_CATCH = follow((3, 3), PRISM_COST, CAP_LEAD)
REC = ("가", "ㄱ", "ㄴ")

# ---------------------------------------------------------------- svg helpers (as jewel_workshop_ideas.py)
INK = "#3a2a1c"
PAPER = "#faf5ea"
COL = {"orange": "#e07a2e", "red": "#c0392b", "wood": "#b98a5a", "cream": "#f4ecd8", "stone": "#d9d2c3",
       "slate": "#a9b4bd", "nogrip": "#8796a3", "dark": "#4a3a2c", "copper": "#c8794a", "marble": "#eeeae2",
       "tan": "#d8c3a0", "white": "#ffffff", "sky": "#eef2f2", "keep": "#2f8a4e", "note": "#6a5f52",
       "gold": "#e0b84a", "beam": "#f3d36b", "violet": "#8e6bbf", "vat": "#c9d3d8", "iron": "#7d8288",
       "powder": "#e9edf0", "belt": "#7a4a2a", "brass": "#b08a3a", "stoneg": "#b9b2a4", "slurry": "#d6d0e0"}


def esc(s):
    return str(s).replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def wrap(s, n):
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

    def ellipse(self, x, y, rx, ry, fill="none", stroke=INK, sw=1.0, op=1.0, dash=None):
        d = ' stroke-dasharray="%s"' % dash if dash else ""
        self.add('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="%s" stroke="%s" stroke-width="%.1f" opacity="%.2f"%s/>'
                 % (x, y, rx, ry, fill, stroke, sw, op, d))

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


def pawn(g, x, y, s=1.0, team="w", fallen=False):
    fill = "#ffffff" if team == "w" else "#262626"
    if fallen:
        g.poly([(x - 9 * s, y), (x + 5 * s, y - 6 * s), (x + 7 * s, y - 1 * s), (x - 7 * s, y + 3 * s)], fill, INK, 1)
        g.circle(x + 10 * s, y - 5 * s, 4.5 * s, fill, INK, 1)
        return
    g.poly([(x - 6 * s, y), (x + 6 * s, y), (x + 3 * s, y - 11 * s), (x - 3 * s, y - 11 * s)], fill, INK, 1)
    g.circle(x, y - 15 * s, 4.8 * s, fill, INK, 1)


def hanger(g, x, y, s=1.0, team="w"):
    # a pawn hanging from its hands at (x, y): head just under the hands, base down
    fill = "#ffffff" if team == "w" else "#262626"
    g.line(x - 3 * s, y, x - 3 * s, y + 5 * s, INK, 1)
    g.line(x + 3 * s, y, x + 3 * s, y + 5 * s, INK, 1)
    g.circle(x, y + 9 * s, 4.6 * s, fill, INK, 1)
    g.poly([(x - 3 * s, y + 13 * s), (x + 3 * s, y + 13 * s), (x + 6 * s, y + 25 * s), (x - 6 * s, y + 25 * s)], fill, INK, 1)


def flyer(g, x, y, deg, s=1.0, team="w"):
    # a pawn lying along a beam (head first), centred on (x, y), the beam going `deg` (svg degrees)
    fill = "#ffffff" if team == "w" else "#262626"
    g.rot(deg, x, y)
    g.poly([(x - 11 * s, y - 5 * s), (x + 1 * s, y - 3 * s), (x + 1 * s, y + 3 * s), (x - 11 * s, y + 5 * s)], fill, INK, 1)
    g.circle(x + 6 * s, y, 4.6 * s, fill, INK, 1)
    for k in range(3):
        g.line(x - 15 * s - k * 6, y - 4 + k * 4, x - 22 * s - k * 6, y - 4 + k * 4, "#c99a1e", 1.1)
    g.end()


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


def frame(g, x, y, h=18):
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (x - 9, y - h, x, y + 4, x + 9, y - h), "none", COL["gold"], 2.6)
    g.line(x - 10, y, x + 10, y, INK, 1.2)


def jewel(g, x, y, r=7):
    g.poly([(x, y - r), (x + r * 0.9, y - r * 0.3), (x + r * 0.55, y + r * 0.8), (x - r * 0.55, y + r * 0.8),
            (x - r * 0.9, y - r * 0.3)], "#b9a3e3", INK, 0.9)


def pedestal(g, x, y, h=10):
    g.rect(x - 6, y - h, 12, h, COL["marble"], INK, 0.8)


def ring(g, x, y, w=16):
    g.ellipse(x, y - 1, w, 3.2, "none", COL["gold"], 2.2)


def mirror(g, x, y, w=26, deg=0.0):
    g.rot(deg, x, y)
    g.rect(x - w / 2, y - 2.5, w, 5, "#dfe6ea", COL["copper"], 2.2)
    g.end()


def loft(g, x0, x1, y, t=6):
    g.rect(x0, y, x1 - x0, t, COL["wood"], INK, 0.8)


def vats(g, x0, x1, y, h=10):
    g.rect(x0, y - h, x1 - x0, h, COL["vat"], INK, 0.6)
    note(g, (x0 + x1) / 2, y - 2, "연마 통", 7, "#5f6b72", False, "middle")


def pit(g, x0, x1, y, h=12, label="보석 가루 구덩이 1.5 m", fill=None):
    g.rect(x0, y - h, x1 - x0, h, fill or COL["powder"], INK, 0.6)
    note(g, (x0 + x1) / 2, y - 3, label, 8, COL["note"], False, "middle")


def stones(g, x, y, w=22, h=9):
    g.poly([(x - w / 2, y), (x - w / 3, y - h * 0.8), (x - w / 8, y - h), (x + w / 5, y - h * 0.85), (x + w / 2, y)],
           COL["stoneg"], INK, 0.8)


def camera(g, x, y):
    g.rect(x - 8, y - 5, 12, 10, COL["dark"], INK, 0.8, 1)
    g.poly([(x + 4, y - 2), (x + 11, y - 6), (x + 11, y + 6), (x + 4, y + 2)], COL["dark"], INK, 0.8)


# ---------------------------------------------------------------- 1. the yard's west row (scenes 245 x 135)
def s_claw1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 — 그림자와 벌어지는 집게가 먼저")
    gy = y + 122
    pit(g, x + 8, x + 237, gy)
    g.rect(x + 8, gy - 40, 229, 5, COL["wood"], INK, 0.8)
    for px in (x + 30, x + 90, x + 150, x + 210):
        g.line(px, gy - 35, px, gy - 12, COL["dark"], 1.2)
    g.line(x + 8, y + 24, x + 237, y + 24, COL["dark"], 3)
    g.rect(x + 130, y + 18, 26, 10, COL["iron"], INK, 0.8)
    g.line(x + 143, y + 28, x + 143, y + 56, INK, 1.2)
    for dx in (-12, 0, 12):
        g.path("M%.1f,%.1f L%.1f,%.1f L%.1f,%.1f" % (x + 143, y + 56, x + 143 + dx * 1.3, y + 64, x + 143 + dx * 1.5, y + 76),
               "none", COL["iron"], 2.2)
    stones(g, x + 143, gy - 40, 26, 9)
    g.ellipse(x + 143, gy - 41, 20, 3.5, COL["dark"], "none", 0, 0.35)
    pawn(g, x + 100, gy - 40, 1.0, "w")
    pawn(g, x + 196, gy - 40, 1.0, "b")
    g.line(x + 204, gy - 54, x + 228, gy - 54, INK, 1.2, None, True)
    note(g, x + 160, y + 48, "1.5초 뒤 내려온다", 8, COL["red"], True)
    note(g, x + 12, y + 40, "← 줄 처음(남)", 8)
    note(g, x + 232, y + 40, "북 →", 8, INK, False, "end")
    note(g, x + 100, gy - 60, "기다림", 8, COL["keep"], True, "middle")


def s_claw2(g, x, y):
    box(g, x, y, 245, 135, "잡히면 줄 처음의 호퍼로 실려 간다")
    gy = y + 122
    pit(g, x + 8, x + 237, gy)
    g.rect(x + 8, gy - 40, 229, 5, COL["wood"], INK, 0.8)
    g.line(x + 8, y + 24, x + 237, y + 24, COL["dark"], 3)
    g.rect(x + 150, y + 18, 26, 10, COL["iron"], INK, 0.8)
    g.line(x + 163, y + 28, x + 163, y + 44, INK, 1.2)
    for dx in (-6, 0, 6):
        g.path("M%.1f,%.1f L%.1f,%.1f L%.1f,%.1f" % (x + 163, y + 44, x + 163 + dx * 1.2, y + 50, x + 163 + dx * 0.3, y + 58),
               "none", COL["iron"], 2.2)
    hanger(g, x + 163, y + 58, 0.9, "b")
    g.line(x + 140, y + 36, x + 70, y + 36, COL["red"], 1.4, "4 3", True)
    g.poly([(x + 14, gy - 40), (x + 58, gy - 40), (x + 50, gy - 62), (x + 22, gy - 62)], COL["tan"], INK, 0.9)
    note(g, x + 36, gy - 66, "호퍼", 8, INK, False, "middle")
    pawn(g, x + 212, gy - 40, 1.0, "w")
    note(g, x + 72, y + 30, "약 9초 잃는다", 8, COL["red"], True)


def s_hook1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 — 천장 사슬의 고리가 쉼 없이 북쪽으로")
    gy = y + 122
    pit(g, x + 50, x + 200, gy)
    g.rect(x + 8, gy - 30, 42, 30, COL["stone"], INK, 0.8)
    g.rect(x + 200, gy - 30, 37, 30, COL["stone"], INK, 0.8)
    g.line(x + 8, y + 24, x + 237, y + 24, COL["iron"], 2.4)
    g.line(x + 150, y + 18, x + 190, y + 18, INK, 1.2, None, True)
    for i, hx in enumerate((x + 40, x + 85, x + 130, x + 175, x + 220)):
        g.line(hx, y + 24, hx, y + 50, INK, 1)
        g.circle(hx, y + 54, 4, "none", COL["violet"], 2)
        if i == 2:
            hanger(g, hx, y + 58, 0.9, "b")
        if i == 4:
            g.rect(hx - 9, y + 58, 18, 12, COL["tan"], INK, 0.8)
            note(g, hx, y + 80, "원석 바구니", 7, INK, False, "middle")
    pawn(g, x + 32, gy - 30, 1.0, "w")
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (x + 40, gy - 50, x + 60, y + 44, x + 82, y + 58), "none", COL["keep"], 1.4, "4 3", True)
    note(g, x + 12, y + 40, "우클릭으로 잡기", 8, COL["keep"], True)


def s_hook2(g, x, y):
    box(g, x, y, 245, 135, "북쪽 턱 위에서 놓는다 · 놓치면 구덩이")
    gy = y + 122
    pit(g, x + 8, x + 180, gy)
    g.rect(x + 180, gy - 30, 57, 30, COL["stone"], INK, 0.8)
    g.line(x + 8, y + 24, x + 237, y + 24, COL["iron"], 2.4)
    for hx in (x + 60, x + 120, x + 190):
        g.line(hx, y + 24, hx, y + 50, INK, 1)
        g.circle(hx, y + 54, 4, "none", COL["violet"], 2)
    hanger(g, x + 190, y + 58, 0.9, "w")
    g.line(x + 205, y + 72, x + 210, gy - 34, COL["keep"], 1.4, "4 3", True)
    pawn(g, x + 70, gy - 12, 1.0, "b", True)
    note(g, x + 96, gy - 30, "비탈로 줄 처음 — 약 8초", 8, COL["red"])


def s_sink1(g, x, y):
    box(g, x, y, 245, 135, "옆에서 — 늪에 뜬 원석은 서면 가라앉는다")
    gy = y + 122
    g.rect(x + 8, gy - 26, 229, 26, COL["slurry"], INK, 0.6)
    note(g, x + 122, gy - 4, "보석 가루 늪", 8, COL["note"], False, "middle")
    for sx, dy in ((x + 40, 0), (x + 92, 8), (x + 144, -2), (x + 196, 4)):
        g.poly([(sx - 18, gy - 26 + dy), (sx - 12, gy - 36 + dy), (sx + 10, gy - 37 + dy), (sx + 18, gy - 26 + dy),
                (sx + 10, gy - 20 + dy), (sx - 12, gy - 20 + dy)], COL["stoneg"], INK, 0.8)
    pawn(g, x + 92, gy - 30, 1.0, "w")
    g.line(x + 112, gy - 30, x + 112, gy - 18, COL["red"], 1.4, None, True)
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (x + 100, gy - 52, x + 122, gy - 74, x + 142, gy - 46), "none", COL["keep"], 1.4, "4 3", True)
    note(g, x + 12, y + 32, "선 뒤 1.2초에 잠기고 3초 뒤 떠오른다", 8, INK)


def s_sink2(g, x, y):
    box(g, x, y, 245, 135, "멈추면 잠긴다 — 둘이 서도 빠르기는 같다")
    gy = y + 122
    g.rect(x + 8, gy - 26, 229, 26, COL["slurry"], INK, 0.6)
    g.poly([(x + 70, gy - 14), (x + 76, gy - 22), (x + 98, gy - 23), (x + 106, gy - 14)], COL["stoneg"], INK, 0.8)
    pawn(g, x + 88, gy - 16, 1.0, "b", True)
    pawn(g, x + 170, gy - 30, 1.0, "w")
    g.poly([(x + 152, gy - 26), (x + 158, gy - 36), (x + 180, gy - 37), (x + 188, gy - 26)], COL["stoneg"], INK, 0.8)
    note(g, x + 20, y + 32, "늪에서 비탈로 줄 처음 — 약 8초", 8, COL["red"])


YARD_IDEAS = [
    {"code": "가", "name": "원석 집게 크레인",
     "line": "천장 레일을 오가는 세 갈래 큰 집게가 둑길 위 원석 무더기 셋에서 원석을 집어 줄 처음의 호퍼로 나른다. 무더기 자리에 서 있으면 폰도 같이 집혀 간다. 둑길(폭 2 m)은 구덩이 위.",
     "who": "집게 크레인 — 천장 레일의 감개", "act": "그림자를 보고 기다리거나 지나가기 · 다이빙으로 빨리",
     "first": "그림자와 벌어지는 집게가 1.5초 먼저 보인다 — 장르가 가르친 '피하기' 하나",
     "risk": "'내려오는 것' 갈래(마차뜰 궤짝 · 서재 도장)와 닮았다 — 여기는 찍지 않고 집어 간다. 집어 나르는 것은 새로 짓는다(빛 타기와 같은 '밖에서 모는 비행'으로)."},
    {"code": "나", "name": "원석 고리 사슬",
     "line": "체에서 거른 원석을 바구니에 매달아 공방으로 나르는 천장 사슬. 빈 고리가 3 m마다 쉼 없이 북쪽으로 간다. 턱에서 뛰어 고리를 잡고(우클릭) 구덩이를 건너 북쪽 턱 위에서 놓는다.",
     "who": "고리 사슬 — 천장 레일의 감개", "act": "점프 · 잡기 · 매달려 실려 가기 · 놓기",
     "first": "아무 때나 오른다(늘 움직이는 큰 것) — 매달려 멈추면 스테미나가 줄지 않는다",
     "risk": "1-6 얼음 연못 ③ '도는 틀의 손잡이를 잡고 실려 가다 놓기'(같은 판에 나올 수 있다)와 동작이 같다."},
    {"code": "다", "name": "보석 가루 늪의 원석",
     "line": "체 밑 구덩이가 원석을 씻는 보석 가루 늪이다. 늪에 뜬 원석 덩이를 밟고 건넌다. 밟은 원석은 1.2초에 잠겼다 3초 뒤 떠오른다 — 멈추지 말고 다음 덩이로.",
     "who": "늪 — 씻는 물레가 휘젓는다", "act": "멈추지 않고 디딤돌 뛰기",
     "first": "가라앉는 디딤돌은 장르가 가르친 것 — 잠기는 원석이 보인다",
     "risk": "1-6 얼음 연못 ④ '떠도는 얼음 조각'과 '뜬 조각 건너기'가 닮았다. 체 줄과 같은 '디딤 점프'라 지루함이 덜 풀린다."},
]


# ---------------------------------------------------------------- 2. riding a light (scenes 370 x 150)
def r_enter(g, x, y):
    box(g, x, y, 370, 150, "① 보석 앞 금빛 고리에 들어선다 — 언제나")
    gy = y + 136
    g.line(x + 8, gy, x + 150, gy, INK, 1.2)
    vats(g, x + 150, x + 362, gy, 12)
    loft(g, x + 260, x + 362, gy - 58)
    pedestal(g, x + 92, gy, 12)
    jewel(g, x + 92, gy - 20, 8)
    beam(g, [(x + 92, gy - 20), (x + 312, gy - 72)], True, 9)
    frame(g, x + 312, gy - 58, 18)
    ring(g, x + 112, gy, 16)
    pawn(g, x + 60, gy, 1.1, "w")
    g.line(x + 72, gy - 10, x + 100, gy - 10, COL["keep"], 1.4, None, True)
    note(g, x + 14, y + 34, "빛은 늘 켜져 있고 움직이지 않는다 — 기다림 없음", 9, INK, True)
    note(g, x + 14, y + 48, "틀 밖으로 가는 빛이 없다", 9)


def r_fly(g, x, y):
    box(g, x, y, 370, 150, "② 몸이 떠서 빛을 따라 초당 12 m — 슈욱")
    gy = y + 136
    vats(g, x + 8, x + 362, gy, 12)
    a = (x + 20, gy - 24)
    b = (x + 350, gy - 112)
    beam(g, [a, b], True, 11)
    deg = math.degrees(math.atan2(b[1] - a[1], b[0] - a[0]))
    t = 0.55
    px, py = a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t
    flyer(g, px, py, deg, 1.1, "w")
    camera(g, a[0] + (b[0] - a[0]) * 0.33, a[1] + (b[1] - a[1]) * 0.33 - 20)
    note(g, x + 14, y + 34, "카메라는 뒤에서 따라가고 시야각이 60° → 68°로 넓어진다", 9, INK)
    note(g, x + 14, y + 48, "빛 속에선 중력이 없다 — 팔다리는 제멋대로 흔들린다", 9)


def r_bend(g, x, y):
    box(g, x, y, 370, 150, "③ 거울에서 꺾인다 (빛 2 · 3) — 카메라가 먼저 돈다")
    gy = y + 136
    vats(g, x + 8, x + 362, gy, 12)
    loft(g, x + 8, x + 90, gy - 46)
    loft(g, x + 280, x + 362, gy - 82)
    m = (x + 190, y + 28)
    beam(g, [(x + 70, gy - 58), m, (x + 320, gy - 94)], True, 10)
    mirror(g, m[0], m[1] - 6, 34, 8)
    g.line(m[0], y + 14, m[0], m[1] - 10, INK, 1)
    flyer(g, m[0] - 14, m[1] + 10, -62 + 180 - 180 + 15, 1.0, "w")
    g.path("M%.1f,%.1f A26,26 0 0 1 %.1f,%.1f" % (m[0] - 30, m[1] + 34, m[0] + 22, m[1] + 30), "none", COL["red"], 1.4, None, True)
    note(g, x + 14, y + 34, "빛 2 · 3은 홀 가운데 거울에서 V자로 꺾인다", 9, INK)


def r_land(g, x, y):
    box(g, x, y, 370, 150, "④ 틀 위에 0.4초에 늦춰 내려선다 — 바로 달린다")
    gy = y + 136
    vats(g, x + 8, x + 200, gy, 12)
    loft(g, x + 200, x + 362, gy - 52)
    beam(g, [(x + 14, gy - 24), (x + 238, gy - 80)], True, 9)
    frame(g, x + 238, gy - 52, 18)
    pawn(g, x + 262, gy - 52, 1.1, "w")
    g.line(x + 276, gy - 62, x + 320, gy - 62, COL["keep"], 1.4, None, True)
    note(g, x + 14, y + 34, "받이 틀은 위가 트인 요람 — 카메라를 가리지 않는다", 9)


# ---------------------------------------------------------------- 3. the light devices (scenes 245 x 135)
def s_cap1(g, x, y):
    box(g, x, y, 245, 135, "손잡이를 밀면 홀 가운데 거울이 돈다")
    gy = y + 122
    loft(g, x + 8, x + 92, gy - 30)
    vats(g, x + 92, x + 237, gy, 10)
    loft(g, x + 170, x + 237, gy - 74)
    pedestal(g, x + 30, gy - 30, 9)
    jewel(g, x + 30, gy - 45, 6)
    g.line(x + 66, gy - 30, x + 66, gy - 50, COL["dark"], 2.4)
    g.line(x + 52, gy - 46, x + 80, gy - 46, COL["brass"], 3)
    pawn(g, x + 86, gy - 30, 1.0, "w")
    g.line(x + 84, gy - 40, x + 74, gy - 44, COL["keep"], 1.4, None, True)
    g.line(x + 66, gy - 50, x + 140, y + 30, COL["belt"], 1, "3 2")
    m = (x + 140, y + 30)
    mirror(g, m[0], m[1], 24, -10)
    turn_arrow(g, m[0], m[1], 16, True)
    beam(g, [(x + 30, gy - 45), m, (x + 236, y + 70)], False, 7)
    beam(g, [(x + 30, gy - 45), m], True, 7)
    frame(g, x + 200, gy - 74, 16)
    g.line(x + 232, y + 64, x + 210, y + 78, COL["red"], 1.2, None, True)
    note(g, x + 236, y + 58, "빛 끝: 벽 → 틀", 8, COL["red"], True, "end")


def s_cap2(g, x, y):
    box(g, x, y, 245, 135, "딸깍 — 10초 걸려 있다 · 모두 탄다")
    gy = y + 122
    loft(g, x + 8, x + 92, gy - 30)
    vats(g, x + 92, x + 237, gy, 10)
    loft(g, x + 170, x + 237, gy - 74)
    pedestal(g, x + 30, gy - 30, 9)
    jewel(g, x + 30, gy - 45, 6)
    g.line(x + 66, gy - 30, x + 66, gy - 50, COL["dark"], 2.4)
    g.line(x + 52, gy - 46, x + 80, gy - 46, COL["brass"], 3)
    m = (x + 140, y + 30)
    mirror(g, m[0], m[1], 24, 6)
    beam(g, [(x + 30, gy - 45), m, (x + 200, gy - 88)], True, 7)
    frame(g, x + 200, gy - 74, 16)
    flyer(g, x + 92, y + 70, -40, 0.9, "w")
    pawn(g, x + 50, gy - 30, 1.0, "b")
    g.line(x + 58, gy - 40, x + 70, gy - 44, COL["red"], 1.4, None, True)
    note(g, x + 12, y + 30, "혼자 2.5초 · 둘 1.6초 · 셋 1.2초", 8, INK)
    note(g, x + 12, y + 42, "거꾸로 밀면 빛 끝이 벽으로", 8, COL["red"])


def s_dodge1(g, x, y):
    box(g, x, y, 245, 135, "탄 채로 — 빛을 지나는 연마 바퀴의 살")
    gy = y + 122
    vats(g, x + 8, x + 237, gy, 10)
    a, b = (x + 14, gy - 22), (x + 236, gy - 96)
    beam(g, [a, b], True, 18)
    cx, cy = x + 130, gy - 66
    g.circle(cx, cy, 36, "none", COL["iron"], 1.2, 0.8)
    for k in range(4):
        ang = math.radians(20 + k * 45)
        g.line(cx - 36 * math.cos(ang), cy - 36 * math.sin(ang), cx + 36 * math.cos(ang), cy + 36 * math.sin(ang), COL["dark"], 3)
    g.circle(cx, cy, 5, COL["brass"], INK, 0.8)
    turn_arrow(g, cx, cy, 44, True)
    deg = math.degrees(math.atan2(b[1] - a[1], b[0] - a[0]))
    flyer(g, x + 74, gy - 42, deg, 0.9, "w")
    g.line(x + 74, gy - 50, x + 70, gy - 64, COL["keep"], 1.3, None, True)
    note(g, x + 12, y + 30, "WASD로 빛 굵기 3 m 안에서 비킨다", 8, COL["keep"], True)


def s_dodge2(g, x, y):
    box(g, x, y, 245, 135, "맞으면 빛 밖으로 — 통으로")
    gy = y + 122
    vats(g, x + 8, x + 237, gy, 10)
    a, b = (x + 14, gy - 22), (x + 236, gy - 96)
    beam(g, [a, b], True, 18)
    px, py = x + 150, y + 22
    g.line(px, py, px - 18, gy - 62, COL["dark"], 3)
    g.rect(px - 30, gy - 66, 24, 8, COL["slate"], INK, 0.8)
    g.path("M%.1f,%.1f A40,40 0 0 1 %.1f,%.1f" % (px - 50, gy - 70, px + 10, gy - 60), "none", INK, 1.1, None, True)
    note(g, px + 6, py + 8, "거울 닦개 (흔들 팔)", 8, INK)
    pawn(g, x + 120, gy - 16, 1.0, "b", True)
    g.line(x + 118, gy - 56, x + 120, gy - 26, COL["red"], 1.4, "4 3", True)
    note(g, x + 12, y + 30, "셋째 보석 판에서 다시 — 약 9초", 8, COL["red"])


def s_shut1(g, x, y):
    box(g, x, y, 245, 135, "발판을 밟으면 톱니가 차광판을 연다")
    gy = y + 122
    loft(g, x + 8, x + 110, gy - 30)
    vats(g, x + 110, x + 237, gy, 10)
    pedestal(g, x + 30, gy - 30, 9)
    jewel(g, x + 30, gy - 45, 6)
    g.rect(x + 42, gy - 64, 4, 18, COL["slate"], INK, 0.8, op=0.5)
    g.rect(x + 42, gy - 84, 4, 18, COL["slate"], INK, 0.8)
    gear(g, x + 50, gy - 88, 6, 8)
    beam(g, [(x + 30, gy - 45), (x + 236, gy - 100)], True, 8)
    g.rect(x + 70, gy - 32, 26, 3, COL["red"], INK, 0.6)
    pawn(g, x + 83, gy - 32, 1.0, "w")
    pawn(g, x + 52, gy - 30, 0.9, "b")
    note(g, x + 120, y + 34, "밟는 동안 + 3초 열림", 8, INK, True)


def s_shut2(g, x, y):
    box(g, x, y, 245, 135, "잡아 주는 사람을 밀어내면 닫힌다")
    gy = y + 122
    loft(g, x + 8, x + 110, gy - 30)
    vats(g, x + 110, x + 237, gy, 10)
    pedestal(g, x + 30, gy - 30, 9)
    jewel(g, x + 30, gy - 45, 6)
    g.rect(x + 42, gy - 64, 4, 18, COL["slate"], INK, 0.8)
    beam(g, [(x + 46, gy - 50), (x + 236, gy - 100)], False, 8)
    g.rect(x + 70, gy - 32, 26, 3, COL["red"], INK, 0.6)
    pawn(g, x + 104, gy - 30, 1.0, "w", True)
    pawn(g, x + 80, gy - 32, 1.0, "b")
    g.line(x + 88, gy - 42, x + 102, gy - 42, COL["red"], 1.4, None, True)
    flyer(g, x + 170, gy - 84, -14, 0.9, "w")
    note(g, x + 120, y + 30, "이미 탄 사람은 그대로 간다", 8, COL["keep"])


def s_step1(g, x, y):
    box(g, x, y, 245, 135, "짧은 빛 셋 — 매단 거울 판에 내려 다음 빛으로")
    gy = y + 122
    vats(g, x + 8, x + 237, gy, 10)
    loft(g, x + 8, x + 50, gy - 28)
    loft(g, x + 196, x + 237, gy - 84)
    p1, p2 = (x + 95, gy - 50), (x + 150, gy - 70)
    for p in (p1, p2):
        g.line(p[0], y + 18, p[0], p[1] - 4, INK, 0.9)
        g.ellipse(p[0], p[1], 15, 4, "#dfe6ea", COL["copper"], 1.6)
    beam(g, [(x + 30, gy - 34), (p1[0] - 6, p1[1] - 4)], True, 7)
    beam(g, [(p1[0] + 6, p1[1] - 4), (p2[0] - 6, p2[1] - 4)], True, 7)
    beam(g, [(p2[0] + 6, p2[1] - 4), (x + 214, gy - 90)], True, 7)
    pawn(g, p1[0], p1[1] - 3, 0.9, "w")
    note(g, x + 12, y + 32, "판 지름 2 m — 둘이면 꽉 찬다", 8, INK)


def s_step2(g, x, y):
    box(g, x, y, 245, 135, "판에서 밀리면 통으로")
    gy = y + 122
    vats(g, x + 8, x + 237, gy, 10)
    p1 = (x + 120, gy - 64)
    g.line(p1[0], y + 18, p1[0], p1[1] - 4, INK, 0.9)
    g.ellipse(p1[0], p1[1], 15, 4, "#dfe6ea", COL["copper"], 1.6)
    pawn(g, p1[0] - 5, p1[1] - 3, 0.9, "b")
    pawn(g, p1[0] + 34, gy - 14, 1.0, "w", True)
    g.line(p1[0] + 12, p1[1] - 10, p1[0] + 30, gy - 30, COL["red"], 1.4, "4 3", True)
    note(g, x + 12, y + 32, "그 빛의 보석 판에서 다시 — 약 6초", 8, COL["red"])


LIGHT_IDEAS = [
    {"code": "ㄱ", "name": "거울 손잡이", "where": "④ 빛 2에 권함",
     "line": "빛 2는 홀 가운데 거울에서 꺾여 평소엔 다락 벽을 비춘다. 둘째 보석 판의 큰 손잡이(권양기)를 잡고(우클릭) 밀면 사슬이 거울을 돌려 빛 끝이 연마 다락의 틀로 옮겨 간다. 틀에서 '딸깍' 걸쇠가 10초 잡아 준다.",
     "who": "권양기 손잡이 · 사슬 · 홀 가운데 거울 · 평형추(되돌림)", "act": "잡고 밀기 → 빛 끝이 틀에 걸리면 탄다",
     "first": "미는 만큼 빛 끝이 움직이는 것이 보인다 — 원인과 결과가 한 화면",
     "risk": "2-6 초상화 회랑의 '날개를 잡고 미는 빙글 문'과 미는 법이 같다(같은 중반 칸이라 한 판에 같이 나오지 않는다). 빛이 움직이는 것은 사람이 밀 때뿐이다."},
    {"code": "ㄴ", "name": "빛 속 비키기", "where": "⑤ 끝 빛 3에 권함",
     "line": "가장 긴 빛 3(36 m)을 타는 동안 공방 기계 둘이 빛을 가로지른다 — 천천히 도는 연마 바퀴의 살, 오가는 거울 닦개. 빛 속에서 WASD로 몸을 빛 굵기(3 m) 안에서 옮겨 피한다. 우주선 그대로.",
     "who": "연마 바퀴 · 거울 닦개 — 천장 축의 벨트", "act": "타고 가며 위아래 · 좌우로 비키기",
     "first": "크고 느린 것 둘, 첫째는 틈이 넓다 — 빛에 들어서기 전 판에서 다 보인다",
     "risk": "빛 속에서 움직이는 손놀림은 새로 짓는다. 타는 카메라가 빛 속에 있어 빛 그림이 화면을 덮지 않게 가까운 빛을 옅게 해야 한다."},
    {"code": "ㄷ", "name": "차광판 발판", "where": "④ 또는 ⑤ 끝",
     "line": "보석 앞을 차광판이 막고 있다. 판 위 발판을 밟으면 톱니가 차광판을 올리고, 밟는 동안과 내린 뒤 3초 열려 있다. 혼자면 밟고 3초 안에 빛으로, 여럿이면 한 사람이 잡아 준다.",
     "who": "발판 · 톱니 · 차광판", "act": "밟기 → 달려 들어서기 · 잡아 준 사람 밀어내기",
     "first": "밟으면 빛이 열리는 것이 바로 보인다 — 가장 쉽다",
     "risk": "빛이 '사라졌다 나타나' 길이 끊겨 보인다. 선두에게 값을 거의 물리지 않는다(혼자 3초면 된다)."},
    {"code": "ㅁ", "name": "빛 징검 거울", "where": "④ 또는 ⑤ 끝",
     "line": "긴 빛 하나 대신, 홀 공중에 사슬로 매단 작은 거울 판(지름 2 m) 둘을 거쳐 짧은 빛 셋을 갈아탄다. 판에 내려 한 걸음 옮겨 다음 빛에 들어선다.",
     "who": "매단 거울 판 — 천장 사슬", "act": "타기 · 판에서 한 걸음 · 밀치기",
     "first": "타기만 할 줄 알면 된다 — 판 위 몸싸움이 '우당탕'",
     "risk": "어려움은 몸싸움뿐이라 혼자일 땐 쉽다. 판 둘이 홀 가운데 공중에 떠 길 보임을 조금 가린다."},
]


# ---------------------------------------------------------------- the sheet
def plan_yard(g, x0, y0, s=4.0):
    X = lambda px: x0 + (px + 32) * s
    Z = lambda pz: y0 + (36 - pz) * s
    g.rect(X(-32), Z(36), 64 * s, 36 * s, COL["cream"], INK, 1)
    for a, b, c, d in ((-23, 6, 10, 29.5), (6, 32, 0, 29.5), (15, 32, 29.5, 34)):
        g.rect(X(a), Z(d), (b - a) * s, (d - c) * s, COL["stoneg"], INK, 0.6)
    note(g, X(-8.5), Z(20), "원석 더미 1", 10, INK, False, "middle")
    g.rect(X(-28), Z(8.5), 26 * s, 7 * s, COL["powder"], INK, 0.5)
    for k in range(5):
        cx = -4.5 - k * 4.6
        g.rect(X(cx - 1.5), Z(7.5), 3 * s, 5 * s, "#cdbde6", INK, 0.6)
    note(g, X(-14), Z(9.4), "체 줄 1 (그대로)", 8, INK, True, "middle")
    g.rect(X(-31), Z(31), 7 * s, 20 * s, "#f6dede", COL["red"], 2, 0, 1, "5 3")
    note(g, X(-27.5), Z(21), "여기", 9, COL["red"], True, "middle")
    note(g, X(-27.5), Z(18.5), "바꾼다", 9, COL["red"], True, "middle")
    note(g, X(-27.5), Z(16), "19 m", 8, COL["red"], False, "middle")
    g.path("M%.1f,%.1f L%.1f,%.1f L%.1f,%.1f L%.1f,%.1f L%.1f,%.1f" % (X(0), Z(0), X(-3), Z(5), X(-27.5), Z(5), X(-27.5), Z(32),
                                                                    X(11), Z(32)), "none", COL["keep"], 1.6, "6 3", True)
    g.circle(X(13), Z(32), 2 * s, "#dfe6ea", INK, 0.8)
    note(g, X(10.6), Z(30.2), "첫 보석", 9, INK, False, "end")
    note(g, X(0), Z(0) + 12, "입구", 8, INK, False, "middle")
    note(g, X(32) - 4, Z(36) + 12, "북 ↑", 8, INK, False, "end")


def card(g, x, y, w, h, idea, scenes, rec, tag):
    g.rect(x, y, w, h, "#fffaf0" if rec else "#ffffff", "#c9a23f" if rec else "#9a8f80", 2 if rec else 1, 8)
    g.text(x + 14, y + 26, "%s  %s%s" % (idea["code"], idea["name"], "  (권함)" if rec else ""), 17, INK, True)
    g.text(x + w - 14, y + 26, tag, 12, COL["red"], True, "end")
    g.lines(x + 14, y + 46, idea["line"], 44, 11, "#4a4036")
    scenes[0](g, x + 6, y + 100)
    scenes[1](g, x + 254, y + 100)
    yy = y + 254
    for lab, key in (("누가 · 무엇이", "who"), ("폰이 하는 것", "act"), ("처음 하는 사람", "first"), ("걸리는 점", "risk")):
        g.text(x + 14, yy, lab, 11, "#8a3a12" if lab == "걸리는 점" else "#2f6f4e", True)
        yy = g.lines(x + 100, yy, idea[key], 36, 11) + 3


def sheet(path):
    W, cw, ch, gap = 1600, 505, 382, 12
    g = Svg(W, 0)
    g.text(30, 40, "2-8 왕실 세공실 — 첫 플레이 뒤 고칠 곳 셋 (제안, 아직 짓지 않음)", 24, INK, True)
    g.text(30, 64, "사용자가 회색 상자를 달려 본 뒤(12-20)의 말 셋에 대한 안 · 설계를 그린 것이지 게임 화면이 아니다 · 숫자는 손계산(코드에서 읽은 빠르기 + 짐작) · "
                   "흰 폰 = 백 팀, 검은 폰 = 흑 팀 · 사람 · 기물 없음 — 장치는 모두 보이는 기계", 12, COL["note"])

    # 1. the yard
    y1 = 92
    g.text(30, y1 + 20, "1. ① 원석 마당의 왼쪽 줄 — 흔들 체 대신", 19, "#8a3a12", True)
    g.lines(30, y1 + 44, "말씀: \"흔들 체가 ㄴ 자로 아래구간 왼쪽구간 동시에 나와 지루함 왼쪽구간 다른 레벨 제안줘\". 체 줄 1(아래, 서쪽으로 체 다섯)은 그대로 두고, "
                         "체 줄 2(왼쪽, 서쪽 벽을 따라 북쪽으로 19 m, 구덩이 위)를 다른 장치로 바꾼다. 지금 마당 56초 가운데 33초가 같은 '흔들리는 체 사이 점프'다.", 64, 12, INK)
    yy = y1 + 112
    for head, body in (("고르는 기준", "체 줄 1(흔들리는 것 사이 점프 · 박자)과 손놀림이 다를 것 · 마당이 하는 일(원석을 거른다 → 나른다 → 씻는다)일 것 · "
                                    "처음 하는 사람이 한눈에 알 것 · 같은 판에 나올 수 있는 초반 칸(얼음 연못 · 동물원)과 겹치지 않을 것."),
                       ("같이 바뀌는 것", "체크포인트 0(입구)은 그대로. 이 줄에서 떨어진 값은 지금처럼 '줄 처음부터'(약 8 ~ 9초). "
                                      "줄이 바뀌어도 원석 더미 1의 높이(길 보임, 지난 물음)는 따로 정해도 된다."),
                       ("권하는 까닭", "마당에 큰 기계가 하나 더 생겨(천장 레일의 집게) 입구에서부터 '기계가 일하는 공방'이 보이고, 동작이 '점프'에서 '그림자 보고 피하기'로 바뀐다. "
                                     "집게에 매달려 줄 처음으로 실려 가는 모습이 뒷사람에게 웃기게 보인다.")):
        g.text(30, yy, head, 13, "#2f6f4e", True)
        yy = g.lines(140, yy, body, 66, 12, INK) + 8
    g.text(1000, y1 + 20, "마당을 위에서 (초록 점선 = 지금 길)", 12, COL["note"])
    plan_yard(g, 1000, y1 + 30, 8.2)
    yc = y1 + 336
    for i, idea in enumerate(YARD_IDEAS):
        sc = {"가": (s_claw1, s_claw2), "나": (s_hook1, s_hook2), "다": (s_sink1, s_sink2)}[idea["code"]]
        t, how = YARD[idea["code"]]
        card(g, 30 + i * (cw + gap), yc, cw, ch, idea, sc, idea["code"] in REC, "왼쪽 줄 %.1f초 (지금 %.1f초)" % (t, OLD_LINE2))

    # 2. riding a light
    y2 = yc + ch + 26
    g.text(30, y2 + 20, "2. 빛 타기 — 순간이동 없이, 늘 켜진 빛을 타고 '슈욱'", 19, "#8a3a12", True)
    g.lines(30, y2 + 44, "말씀: \"순간이동은 하지 말고 어떤 장치 없이 빛은 고정 되어 있고 빛을 타면 그대로 우주선 타듯이 슈욱~가는 느낌으로\". "
                         "빛 다섯(빛 1 · 2 · 3 · 프리즘 둘)이 모두 같은 법으로 탄다.", 150, 12, INK)
    xs = 30
    for k, f in enumerate((r_enter, r_fly, r_bend, r_land)):
        f(g, xs + k * 385, y2 + 62)
    yy = y2 + 232
    rows = ["빛마다 타는 시간(초당 %g m, 양 끝 %.1f초씩 늦춤): " % (RIDE_V, RAMP)
            + " · ".join("%s %.0f m %.1f초" % (n.split(" (")[0], m, ride_s(m)) for n, m in BEAMS),
            "만드는 법: 소드 파이트 스킬이 이미 쓰는 '밖에서 모는 비행'(RagdollPawn.Fly — 중력을 빼고 엉덩이를 한 점에 끌고 간다)을 빛 위의 점에 건다. 공용 코드에는 폰 러시에서 부를 작은 길 하나만 더한다. "
            "순간이동 · 카메라 미끄러짐 · '틀에 꽂혔을 때만' 판정은 없어진다. 온라인은 지금처럼 캐릭터를 계산하는 PC가 몬다.",
            "덧붙일 수 있는 것(골라 주세요): 가 빛 속 질주 — Shift로 초당 12 → 18 m, 스테미나를 써 앞사람을 추월 · 나 빛 속 몸싸움 — 같은 빛을 탄 사람끼리 부딪쳐 빛 밖으로 밀리면 떨어진다(3의 ㄴ과 같은 'WASD로 비키기'가 바탕) · "
            "다 내릴 때 앞으로 던져 착지 — 틀 위에서 초당 4 m로 앞으로, 바로 달린다.",
            "걸리는 점: 타는 동안 카메라가 빛 뒤 · 속에 있어 지금 빛 그림(굵고 하얀 기둥, 사진 2 · 3)이면 화면이 하얗게 덮인다 — 빛을 속이 비치는 가는 줄 + 반짝이로 바꾸고 카메라 가까운 몫을 옅게 한다."]
    for i, r in enumerate(rows):
        yy = g.lines(34, yy + (0 if i == 0 else 4), r, 150, 12, "#8a3a12" if r.startswith("걸리는") else INK) + 2

    # 3. the light devices
    y3 = yy + 22
    g.text(30, y3 + 20, "3. 빛 2 · 빛 3 자리 — 빛을 쓰는 새 장치 (처음 하는 사람도 바로 알게)", 19, "#8a3a12", True)
    g.lines(30, y3 + 44, "말씀: \"거울판 도르래도 플레이어들이 처음 하면 너무 어려워 할 것 같아 비슷하게 빛을 내는데 그걸 어떻게 장치로 쓸건지 생각해봐 나머지 가장 위쪽 빛 레벨도 마찬가지야\". "
                         "'가장 위쪽 빛 레벨'을 빛 3(셋째 보석 → 거울 2 → 광내는 다락, 받이 틀 사슬 고리)으로 읽었다. 빛 1은 장치 없이 '처음 타 보는 빛'으로 둔다. "
                         "어려웠던 까닭: 셋 다 '몇 초 열리는 때를 보고 들어서기'였고, 틀 밖의 빛에 들어서면 떨어졌다 — 빛 끝이 어디 닿는지 읽어야 했다.", 150, 12, INK)
    yc3 = y3 + 96
    for i, idea in enumerate(LIGHT_IDEAS):
        sc = {"ㄱ": (s_cap1, s_cap2), "ㄴ": (s_dodge1, s_dodge2), "ㄷ": (s_shut1, s_shut2), "ㅁ": (s_step1, s_step2)}[idea["code"]]
        tg = "④ %.1f초 · ⑤ 끝 %.1f초" % (LIGHTS[idea["code"]]["④"], LIGHTS[idea["code"]]["⑤ 끝"])
        card(g, 30 + (i % 3) * (cw + gap), yc3 + (i // 3) * (ch + 14), cw, ch, idea, sc, idea["code"] in REC, tg)
    bottom = where_panel(g, 30 + cw + gap, yc3 + ch + 14, 2 * cw + gap)
    g.h = int(bottom + 30)
    g.save(path)


def where_panel(g, x, y, w):
    mark = len(g.out)
    g.text(x + 14, y + 26, "어디에 무엇을 · 시간 · 선두", 17, INK, True)
    rows = [("자리", "지금", "권하는 안"),
            ("② 빛 1 (첫 보석 → 깎는 다락)", "받침대 톱니 — 10초에 2.5초", "장치 없음 — 처음 타 보는 빛, 언제나 탄다"),
            ("④ 빛 2 (둘째 보석 → 거울 1 → 연마 다락)", "거울판 도르래 — 8초에 2초", "ㄱ 거울 손잡이 (또는 ㄷ · ㅁ)"),
            ("⑤ 끝 빛 3 (셋째 보석 → 거울 2 → 광내는 다락)", "받이 틀 사슬 고리 — 12초에 2초", "ㄴ 빛 속 비키기 (또는 ㅁ)"),
            ("⑥ ⑦ 프리즘 둘 (따라붙는 구간)", "셋 중 하나 — 틀리면 틀이 기운다", "그대로 — 타는 법만 '슈욱'")]
    yy = y + 52
    for i, (a, b, c) in enumerate(rows):
        if i:
            g.rect(x + 10, yy - 15, w - 20, 22, "#f3ecdc" if i % 2 else "#ffffff", "none", 0)
        g.text(x + 16, yy, a, 12, INK, i == 0)
        g.text(x + 360, yy, b, 12, INK, i == 0)
        g.text(x + 610, yy, c, 12, "#8a3a12" if i else INK, True)
        yy += 24
    t_rec = total(*REC)
    yy += 8
    yy = g.lines(x + 16, yy, "보통 한 명의 시간(권하는 짝 가 · ㄱ · ㄴ): 지금 %.1f초 → 약 %.0f초 — 목표 150 ~ 180초 안. 왼쪽 줄 %.1f → %.1f초, 빛 1 %.1f → %.1f, 빛 2 %.1f → %.1f, 빛 3 %.1f → %.1f, 프리즘 타기 +%.1f초."
                    % (OLD_TOTAL, t_rec, OLD_LINE2, YARD["가"][0], OLD_L1, NEW_L1, OLD_L2, LIGHTS["ㄱ"]["④"], OLD_L3, LIGHTS["ㄴ"]["⑤ 끝"], PRISM_RIDES), 84, 12, INK)
    yy = g.lines(x + 16, yy + 6, "다른 짝: " + " · ".join("%s+%s+%s %.0f초" % (a, b, c, total(a, b, c))
                                                       for a, b, c in (("나", "ㄱ", "ㄴ"), ("다", "ㄱ", "ㄴ"), ("가", "ㄷ", "ㄴ"), ("가", "ㄱ", "ㅁ"), ("가", "ㅁ", "ㅁ"))), 84, 12, INK)
    yy = g.lines(x + 16, yy + 6, "선두: 빛의 '열린 때'가 없어져 빛 앞에서 무리가 모이지 않는다 — 선두가 덜 잡힌다. 거울 손잡이가 그 몫을 되돌린다: 혼자 온 선두가 %.1f초를 밀고, "
                                 "뒤따르는 사람은 걸쇠가 잡아 둔 %.0f초 안에 오면 그냥 탄다. 10초 앞선 선두 → 프리즘 앞 %.1f초 앞 → 나갈 때 평균 %.1f초 앞, %.0f %%의 판에서 따라잡힌다(지금 설계 %.1f초 · %.0f %%)."
                 % (PUSH1, HOLD, CAP_LEAD, NEW_CATCH[0], NEW_CATCH[1] * 100, OLD_CATCH[0], OLD_CATCH[1] * 100), 84, 12, INK)
    yy = g.lines(x + 16, yy + 6, "부딪치는 자리: 손잡이 앞(두 팀이 서로 반대로 밀면 줄다리기) · 빛 속(덧붙임 나를 넣으면) · 프리즘 판. 사라지는 것: 빛 판 셋에서 열린 때를 기다리던 무리.", 84, 12, INK)
    yy = g.lines(x + 16, yy + 6, "생각했다가 뺀 것: 쓸고 지나가는 낮은 빛(회전 막대 · 휩쓰는 팔과 같은 갈래) · 빛을 끊는 회전 셔터(또 '열린 때'라 처음 하는 사람에게 어렵다) · 렌즈의 뜨거운 점(천문대 플레어) · "
                                 "원석 저울 · 시소(금고실 · 회랑) · 굴러오는 원석(대계단 · 금고실) · 원석 망치(내리찍기) · 도는 통 속(숫돌과 같은 '도는 것')", 84, 11, COL["note"])
    h = yy + 4 - y
    g.out.insert(mark, '<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" rx="8" fill="#ffffff" stroke="#9a8f80" stroke-width="1"/>' % (x, y, w, h))
    return y + h


def numbers_text():
    out = ["R1123 royal jewel workshop - after the user's first run (2026-12-20): proposal numbers (jewel_workshop_rework.py)",
           "Hand reckoning: numbers.md speeds and the built C# places; device seconds are guesses. Nothing is built yet.",
           "",
           "Riding a light: %.0f m/s, eased %.1f s at each end" % (RIDE_V, RAMP)]
    for n, m in BEAMS:
        out.append("  %-40s %5.1f m  %4.1f s" % (n, m, ride_s(m)))
    out += ["", "West row of the yard (19.1 m): now %.1f s" % OLD_LINE2]
    for k, (t, how) in YARD.items():
        out.append("  %s %5.1f s  (%s)" % (k, t, how))
    out += ["", "Light devices (seconds at light 2 / light 3; light 1 plain %.1f s, was %.1f)" % (NEW_L1, OLD_L1)]
    for k, v in LIGHTS.items():
        out.append("  %s  light 2 %4.1f s (was %.1f)   light 3 %4.1f s (was %.1f)" % (k, v["④"], OLD_L2, v["⑤ 끝"], OLD_L3))
    out.append("  prism rides +%.1f s (two rides of %.1f and %.1f s instead of 0.5 s each)" % (PRISM_RIDES, ride_s(P1M), ride_s(P2M)))
    out += ["", "Ordinary player alone: now %.1f s" % OLD_TOTAL]
    for combo in (REC, ("나", "ㄱ", "ㄴ"), ("다", "ㄱ", "ㄴ"), ("가", "ㄷ", "ㄴ"), ("가", "ㄱ", "ㅁ"), ("가", "ㅁ", "ㅁ")):
        out.append("  %s + %s + %s  %.1f s%s" % (combo[0], combo[1], combo[2], total(*combo), "  (recommended)" if combo == REC else ""))
    out += ["", "Leader %.0f s ahead: design v0.1 (prisms only) leaves %.1f s, caught in %.0f %%." % (LEAD, OLD_CATCH[0], OLD_CATCH[1] * 100),
            "  With the capstan (one pusher %.1f s, latch %.0f s): %.1f s ahead at the prisms, %.1f s at the exit, caught in %.0f %%."
            % (PUSH1, HOLD, CAP_LEAD, NEW_CATCH[0], NEW_CATCH[1] * 100),
            "  The timed light windows that bunched the crowd are gone; the twelve-player flow model is to be run again in the design."]
    return "\n".join(out) + "\n"


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else HERE
    sheet(os.path.join(out, "R1123_RoyalJewelWorkshop_Rework.svg"))
    txt = numbers_text()
    with open(os.path.join(HERE, "jewel_workshop_rework_numbers.txt"), "w", encoding="utf-8", newline="\r\n") as f:
        f.write(txt)
    print(txt)

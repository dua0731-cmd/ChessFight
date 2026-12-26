# 2-7 Royal Alchemy Lab (R1122) - the structure step: three ways through one domed laboratory, drawn on one sheet.
#
#   python alchemy_options.py            writes alchemy_options.json, alchemy_options_numbers.txt,
#                                        Docs/PawnRush/Mockups/R1122_RoyalAlchemyLab_Options.svg and a PNG next to it
#
# The numbers are a hand sketch (nobody has run any of this). The sheet itself is drawn by the level design skill's
# scripts/structure_sheet.py from the JSON this writes; this file adds what that tool does not know about - the
# teleport hops (a smoke circle you step into, its pair circle you come out of, the copper pipe between them):
#   * a hop is a segment of the way (way[i] -> way[i + 1]) listed in the option's "hops"; the sheet draws it like any
#     other segment, so afterwards this file restyles those segments as violet dots and adds a legend entry;
#   * the walked length leaves the hops out; each hop is counted separately (see HOP_EQUIVALENT);
#   * for every hop it checks what the structure step promised: the two circles within 20 m of each other, the out
#     circle inside the game camera's picture while walking up to the in circle (OrbitCamera, Pawn Rush: 6 m behind,
#     15 deg down, 60 deg field of view), and - the camera keeping its direction through the hop - the way on from the
#     out circle inside the same picture;
#   * it lists every straight stretch walked with the back to the exit (heading within 60 deg of south).
#
# The ways are drawn the way a belt runs over pulleys: arcs around a round thing (the still's collars, a furnace
# tower's top) and straight lines that leave and meet them on a tangent, so a hop never lands across the way on.
#
# Section frame: x east, y up, z north (the way in), metres. The entry is (0, 0, 0); the exit faces north.
import io, json, math, os, re, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
SHEET = os.path.join(ROOT, ".claude", "skills", "pawn-rush-section-design", "scripts", "structure_sheet.py")
OUT_JSON = os.path.join(HERE, "alchemy_options.json")
OUT_NUM = os.path.join(HERE, "alchemy_options_numbers.txt")
OUT_SVG = os.path.join(ROOT, "Docs", "PawnRush", "Mockups", "R1122_RoyalAlchemyLab_Options.svg")

HALL = (0.0, 40.0)                      # the dome's centre (x, z); radius R: the entry on the south wall, the north wall z = 80
R = 40.0
L0, L1, L2, L3, L4 = 0.0, 4.4, 8.8, 13.2, 17.6   # one storey = 4.4 m (65 % of the rook's 6.7 m climb)
CELLAR = -9.0                           # the hall's floor: the store of casks - more than 8 m under every walked floor
HOP = 19.5                              # a rising hop's flat length: 4.4 m up over 19.5 m = 20.0 m in a straight line, and a
                                        # plank laid on its pipe for the easy way climbs 12.7 deg (13 is the easy limit)
HOP_MAX = 20.0
HOP_EQUIVALENT = 12.0                   # a hop counted as walked metres: ~2.5 s waiting for its beat + ~2 s step in, puff, come
                                        # out and stand = ~4.5 - 5 s at the pawn's 2.5 m/s
CAM_BACK, CAM_UP, CAM_PITCH, CAM_VFOV, ASPECT = 5.8, 3.1, 15.0, 60.0, 16.0 / 9.0
EXIT = [0.0, L4, HALL[1] + R]


# ------------------------------------------------------------------ plan geometry (bearing: 0 north, 90 east)
def u(th):
    a = math.radians(th)
    return (math.sin(a), math.cos(a))


def at(c, r, th, y):
    d = u(th)
    return [round(c[0] + r * d[0], 2), round(y, 2), round(c[1] + r * d[1], 2)]


def heading_of(a, b):
    return math.degrees(math.atan2(b[0] - a[0], b[1] - a[1])) % 360.0


def belt(c1, r1, s1, c2, r2, s2):
    # the straight line a way takes from going round circle 1 (s = +1 clockwise, -1 anticlockwise seen from above) to
    # going round circle 2: returns the bearing it leaves circle 1 at, the bearing it meets circle 2 at, its heading and
    # its length. r = 0 is a point.
    d = math.hypot(c2[0] - c1[0], c2[1] - c1[1])
    psi = heading_of(c1, c2)
    k = (s2 * r2 - s1 * r1) / d
    phi = (psi - math.degrees(math.asin(k))) % 360.0
    return (phi - 90.0 * s1) % 360.0, (phi - 90.0 * s2) % 360.0, phi, math.sqrt(d * d - (s2 * r2 - s1 * r1) ** 2)


def sweep(th0, th1, s):
    return ((th1 - th0) * s) % 360.0


def arc(c, r, th0, th1, s, y0, y1=None, step=8.0):
    # the points of a way going round c from bearing th0 to th1 in the sense s, climbing y0 -> y1
    y1 = y0 if y1 is None else y1
    sw = sweep(th0, th1, s)
    n = max(1, int(round(sw / step)))
    return [at(c, r, th0 + s * sw * k / float(n), y0 + (y1 - y0) * k / float(n)) for k in range(n + 1)]


def ring(c, th0, th1, r0, r1, s=1, step=8.0):
    # an annulus sector as a plan polygon, from bearing th0 round to th1 in the sense s
    sw = sweep(th0, th1, s)
    n = max(1, int(round(sw / step)))
    outer = [at(c, r1, th0 + s * sw * k / float(n), 0) for k in range(n + 1)]
    inner = [at(c, r0, th0 + s * sw * (n - k) / float(n), 0) for k in range(n + 1)]
    return [[p[0], p[2]] for p in outer + inner]


def bar(a, b, half):
    # a straight walkway (plan polygon) from a to b ([x, z] or [x, y, z]), half its width either side
    a, b = (a[0], a[-1]), (b[0], b[-1])
    dx, dz = b[0] - a[0], b[1] - a[1]
    n = math.hypot(dx, dz) or 1.0
    ox, oz = -dz / n * half, dx / n * half
    return [[round(a[0] + ox, 2), round(a[1] + oz, 2)], [round(b[0] + ox, 2), round(b[1] + oz, 2)],
            [round(b[0] - ox, 2), round(b[1] - oz, 2)], [round(a[0] - ox, 2), round(a[1] - oz, 2)]]


def lerp(a, b, t):
    return [round(a[k] + (b[k] - a[k]) * t, 2) for k in range(3)]


class Way:
    def __init__(self):
        self.pts, self.hops, self.beats = [], [], []

    def go(self, *pts):
        for p in pts:
            p = [round(v, 2) for v in p]
            if not self.pts or max(abs(p[k] - self.pts[-1][k]) for k in range(3)) > 0.05:
                self.pts.append(p)
        return self

    def hop(self, p):
        self.hops.append(len(self.pts) - 1)
        self.pts.append([round(v, 2) for v in p])
        return self

    def beat(self, name):
        self.beats.append([len(self.pts) - 1, name])
        return self


def pier_and_hop(w, a, b, y0, y1, flat=HOP, beat=None):
    # a straight line a -> b (plan points of the belt), walked at y0 up to the in circle, then hopped to b at y1
    dx, dz = b[0] - a[0], b[-1] - a[-1]
    n = math.hypot(dx, dz)
    t = max(0.0, (n - flat) / n)
    pin = [a[0] + dx * t, y0, a[-1] + dz * t]
    w.go([a[0], y0, a[-1]], pin)
    if beat:
        w.beat(beat)                                 # the beat is the in circle: where the choosing is done
    w.hop([b[0], y1, b[-1]])
    return pin


def circles(way):
    # the smoke circles at both ends of every hop (violet), as plan things
    out = []
    for i in way.hops:
        for p in (way.pts[i], way.pts[i + 1]):
            out.append({"circle": [p[0], p[2], 1.7], "fill": "violet", "cut": False})
    return out


def easy_of(way, lifts=()):
    # the easy way of a sheet whose hops all get a plank on their pipe: the same line, every hop walked; `lifts` adds
    # (index, [points]) detours the easy way takes in place of the segment index -> index + 1
    extra = dict(lifts)
    out = []
    for k, p in enumerate(way.pts):
        out.append(p)
        if k in extra:
            out.extend(extra[k])
    return out


def entry_things():
    return [
        {"rect": [-6, 6, 0, 7], "y": [-0.4, 0], "fill": "stone", "label": "입구 판", "label_at": [-11.5, 3.5], "size": 9},
        {"circle": [HALL[0], HALL[1], R - 1.2], "fill": "none", "cut": False, "label": "바닥 −9 m: 저장고(통 더미)",
         "label_at": [21.0, 11.0], "size": 8, "ink": "#6b6258"},
    ]


# ------------------------------------------------------------------ A: the hub - out on foot, back by pipe
def option_a():
    S = (0.0, 46.0)                                  # the still, a little north of the hall's middle
    T1, T2, RT, TOP = (-29.0, 50.0), (29.0, 42.0), 6.0, 7.5   # the furnace towers (athanors): the way rounds their tops at 6 m
    r1, r2, rd = 13.5, 11.0, 6.0                    # the pot's shoulder collar, the neck collar, the top deck (paths)
    w = Way()
    w.go([0, 0, 0], [0, 0, 7])
    b1 = belt(S, r1, +1, T1, RT, +1)                # shoulder collar -> west tower
    w.go([0, L1 / 2.0, (7 + S[1] - r1) / 2.0]).beat("솥으로 가는 관")
    w.go(at(S, r1, 180, L1))
    for p in arc(S, r1, 180, b1[0], +1, L1)[1:]:
        w.go(p)
    w.go(lerp(at(S, r1, b1[0], L1), at(T1, RT, b1[1], L1), 0.5)).beat("서쪽 관 다리")
    w.go(at(T1, RT, b1[1], L1))
    h1 = belt(T1, RT, +1, S, r2, +1)                # west tower -> neck collar, by pipe
    for p in arc(T1, RT, b1[1], h1[0], +1, L1)[1:]:
        w.go(p)
    w.beat("서쪽 화로탑")
    pier_and_hop(w, at(T1, RT, h1[0], L1), at(S, r2, h1[1], L2), L1, L2)
    b2 = belt(S, r2, +1, T2, RT, +1)                # neck collar -> east tower
    for p in arc(S, r2, h1[1], b2[0], +1, L2)[1:]:
        w.go(p)
    w.go(lerp(at(S, r2, b2[0], L2), at(T2, RT, b2[1], L3), 0.5)).beat("동쪽 관 다리")
    w.go(at(T2, RT, b2[1], L3))
    h2 = belt(T2, RT, +1, S, rd, +1)                # east tower -> top deck, by pipe
    for p in arc(T2, RT, b2[1], h2[0], +1, L3)[1:]:
        w.go(p)
    w.beat("동쪽 화로탑")
    pier_and_hop(w, at(T2, RT, h2[0], L3), at(S, rd, h2[1], L4), L3, L4)
    w.beat("꼭대기 판")
    land = (0.0, EXIT[2] - 7.0)                      # the receiving flask's platform at the north wall
    h3 = belt(S, rd, +1, land, 0.0, +1)             # top deck -> receiving flask, along the beak
    for p in arc(S, rd, h2[1], h3[0], +1, L4)[1:]:
        w.go(p)
    pin = pier_and_hop(w, at(S, rd, h3[0], L4), [land[0], L4, land[1]], L4, L4, beat="부리 끝 (고르기)")
    w.go(EXIT)
    things = entry_things() + [
        {"rect": [-3, 3, 7, S[1] - r1 + 1.5], "y": [L1 - 0.4, L1], "fill": "copper", "cut": False},
        {"circle": [S[0], S[1], 10.0], "y": [CELLAR, L1], "fill": "copper", "label": "증류기 솥", "label_at": [S[0], S[1] - 2.0],
         "bold": True, "ink": "#ffffff", "size": 10},
        {"poly": ring(S, 168, 214, r1 - 2.5, r1 + 2.5), "y": [L1 - 0.4, L1], "fill": "wood"},
        {"circle": [S[0], S[1], 4.0], "y": [L1, 24.0], "fill": "copper", "cut_label": "증류기 목"},
        {"poly": ring(S, 350, 26, r2 - 2.5, r2 + 2.5), "y": [L2 - 0.4, L2], "fill": "wood", "label": "목 고리 8.8", "label_at": [11.5, S[1] + 15.0], "size": 9},
        {"poly": ring(S, h2[1] - 8, h3[0] + 10, rd - 2.0, rd + 2.0), "y": [L4 - 0.4, L4], "fill": "cream", "opacity": 0.95,
         "label": "꼭대기 판 17.6", "label_at": [12.5, S[1] + 1.5], "size": 9},
        {"circle": [S[0], S[1], 5.0], "y": [24.0, 30.0], "fill": "copper", "dashed": True, "cut_label": "머리(투구)"},
        {"circle": [T1[0], T1[1], TOP], "y": [CELLAR, L1], "fill": "brick", "label": "서쪽 화로탑 4.4", "label_at": [T1[0] + 1.0, T1[1] + 10.5], "size": 9},
        {"circle": [T2[0], T2[1], TOP], "y": [CELLAR, L3], "fill": "brick", "label": "동쪽 화로탑 13.2", "label_at": [T2[0] - 1.0, T2[1] - 10.5], "size": 9},
        {"circle": [T1[0], T1[1], 2.2], "y": [L1, 30.0], "fill": "dark", "cut": False},
        {"circle": [T2[0], T2[1], 2.2], "y": [L3, 30.0], "fill": "dark", "cut": False},
        {"poly": bar(at(S, r1, b1[0], 0), at(T1, RT, b1[1], 0), 1.5), "y": [L1 - 0.4, L1], "fill": "wood", "cut": False},
        {"poly": bar(at(S, r2, b2[0], 0), at(T2, RT, b2[1], 0), 1.5), "y": [L2 - 0.4, L3], "fill": "wood", "cut": False},
        {"poly": bar(at(T1, RT, h1[0], 0), w.pts[w.hops[0]], 1.3), "y": [L1 - 0.4, L1], "fill": "wood", "cut": False},
        {"poly": bar(at(T2, RT, h2[0], 0), w.pts[w.hops[1]], 1.3), "y": [L3 - 0.4, L3], "fill": "wood", "cut": False},
        {"poly": bar(at(S, rd, h3[0], 0), pin, 1.3), "y": [L4 - 0.4, L4], "fill": "cream", "cut": False},
        {"poly": bar([0, S[1] + 4.0], [0, land[1] + 1.0], 1.0), "y": [21.0, 23.0], "fill": "copper", "dashed": True, "cut": False,
         "label": "부리 관(머리 위)", "label_at": [11.0, land[1] - 3.0], "size": 9},
        {"rect": [-6, 6, land[1] - 2.0, EXIT[2]], "y": [L4 - 0.4, L4], "fill": "gold", "label": "받는 플라스크 (출구)",
         "label_at": [-17.0, land[1] + 3.5], "bold": True, "size": 9, "ink": "#7a5a10"},
    ] + circles(w)
    return {
        "name": "안 A — 바퀴살",
        "recommended": True,
        "skeleton": "가운데 증류기가 바퀴통: 화로탑으로 관 다리를 걸어 나가 탑 꼭대기를 돌고, 관을 타고 '펑' 한 층 높은 고리로 돌아오기를 서 · 동 두 번 — 꼭대기에서 부리 관을 타고 받는 플라스크(출구)로",
        "room": {"circle": [HALL[0], HALL[1], R], "ceiling": 34.0},
        "things": things, "way": w.pts, "hops": w.hops, "beats": w.beats, "easy": easy_of(w),
        "notes": [
            ["뼈대", "솥 앞 판(4.4) → 걸어서 서쪽 화로탑(4.4) → 펑 → 목 고리(8.8) → 걸어 올라 동쪽 화로탑(13.2) → 펑 → 꼭대기 판(17.6) → 부리 관으로 펑 → 받는 플라스크. 증류기를 감지 않고 바퀴살처럼 들락날락한다."],
            ["좋은 점", "관은 늘 증류기 쪽으로 탄다 — 들어가기 전 정면에 증류기와 나올 원이 있고, 나오면 같은 방향으로 고리가 이어진다. 모두가 증류기의 고리 셋을 지나 저절로 뭉친다. 손으로 오르는 곳 없이 관으로 한 층씩."],
            ["걸리는 점", "같은 꼴(걸어 나가 관으로 돌아오기)이 두 번 — 두 탑의 장치로 달리 해야 한다. 증류기 몸 · 고리 가장자리는 못 잡는 매끈한 구리여야 한다(목 고리 위 8.8 m에 꼭대기 판). 홀 지름이 컨셉의 60 m보다 큰 80 m."],
            ["쉬운 길", "세 관 위에 판을 얹어 걷는 비탈(12.7°)로 — 순간이동 없이 같은 줄을 걷는다. 다리 · 탑 꼭대기는 그대로."],
        ],
    }


# ------------------------------------------------------------------ B: the concept as written - round the hall on the columns
def option_b():
    S = HALL
    RC, TOPB, HALF = 28.5, 6.5, 8.0                  # the columns' ring, their tops' radius, the arc the way walks on a top (deg each way)
    cols = [(228, L1, ""), (260, L1, "서쪽 탑"), (316, L2, "펑 — 북서 탑"), (348, L2, ""), (404, L3, "펑 — 북동 탑"), (436, L3, "동쪽 탑")]
    w = Way()
    w.go([0, 0, 0], [0, 0, 7])
    first = at(S, RC, cols[0][0] - HALF, L1)
    w.go(lerp([0, 0, 7], first, 0.5)).beat("증류탑으로 가는 관")
    w.go(first)
    for k, (th, y, name) in enumerate(cols):
        if k:
            th0, y0, _ = cols[k - 1]
            if y > y0:                               # one storey up: hop from this column's edge to the next one's
                pier_and_hop(w, at(S, RC, th0 + HALF, y0), at(S, RC, th - HALF, y), y0, y)
            else:                                    # the same height: walk the pipe bridge between them
                for p in arc(S, RC, th0 + HALF, th - HALF, +1, y0)[1:]:
                    w.go(p)
        for p in arc(S, RC, th - HALF, th + HALF, +1, y)[1:]:
            w.go(p)
        if name:
            w.beat(name)
    deck = 7.0
    a = at(S, RC, cols[-1][0] + HALF, L3)          # the way into the still is a pipe bridge, climbing one storey
    bi = belt((a[0], a[2]), 0.0, +1, S, deck, +1)
    land = at(S, deck, bi[1], L4)
    w.go(lerp(a, land, 0.5)).beat("증류기로 건너는 관")
    w.go(land)
    goal = (0.0, EXIT[2] - 4.5)
    bo = belt(S, deck, +1, goal, 0.0, +1)
    for p in arc(S, deck, bi[1], bo[0], +1, L4)[1:]:
        w.go(p)
    w.beat("꼭대기 판 (고르기)")
    pier_and_hop(w, at(S, deck, bo[0], L4), [goal[0], L4, goal[1]], L4, L4)
    w.go(EXIT)
    things = entry_things() + [
        {"circle": [S[0], S[1], 10.0], "y": [CELLAR, L1], "fill": "copper", "label": "증류기 솥", "label_at": [S[0], S[1] - 3.0], "bold": True, "ink": "#ffffff", "size": 10},
        {"circle": [S[0], S[1], 4.0], "y": [L1, 24.0], "fill": "copper", "cut_label": "증류기 목"},
        {"poly": ring(S, bi[1] - 8, bo[0] + 8, deck - 2.0, deck + 2.0), "y": [L4 - 0.4, L4], "fill": "cream", "label": "꼭대기 판", "label_at": [-15.0, S[1] - 6.0], "size": 9},
        {"circle": [S[0], S[1], 5.0], "y": [24.0, 30.0], "fill": "copper", "dashed": True, "cut_label": "머리(투구)"},
        {"poly": bar(a, land, 1.4), "y": [L3 - 0.4, L4], "fill": "wood", "cut": False},
        {"rect": [-6, 6, goal[1] - 1.0, EXIT[2]], "y": [L4 - 0.4, L4], "fill": "gold", "label": "받는 플라스크 (출구)",
         "label_at": [-18.0, EXIT[2] - 2.0], "bold": True, "size": 9, "ink": "#7a5a10"},
    ]
    for k, (th, y, _) in enumerate(cols):
        c = at(S, RC, th, 0)
        things.append({"circle": [c[0], c[2], TOPB], "y": [CELLAR, y], "fill": "brick"})
        if k and y == cols[k - 1][1]:
            things.append({"poly": bar(at(S, RC, cols[k - 1][0], 0), c, 1.4), "y": [y - 0.4, y], "fill": "wood", "cut": False})
    things += circles(w)
    return {
        "name": "안 B — 둘레 섬 (컨셉 그대로)",
        "skeleton": "둘레의 증류탑 여섯을 남서 → 서 → 북 → 동으로 3/4 바퀴 건너며 관을 타고 한 단씩 오르고, 동쪽 탑에서 증류기 꼭대기로 건너가 부리 관으로 출구에",
        "room": {"circle": [HALL[0], HALL[1], R], "ceiling": 34.0},
        "things": things, "way": w.pts, "hops": w.hops, "beats": w.beats, "easy": easy_of(w),
        "notes": [
            ["뼈대", "탑 여섯(4.4 → 8.8 → 13.2)을 둘레로 돌며 다리 · 펑, 동쪽 탑에서 꼭대기 판(17.6)으로 건너 부리 관으로 펑 → 출구."],
            ["좋은 점", "컨셉 글('둘레의 증류탑 섬에서 섬으로') 그대로라 읽기 쉽다. 다음 탑이 늘 바로 앞에 있어 관이 모두 앞으로 뛰는 순간이동이다."],
            ["걸리는 점", "홀 둘레를 3/4 바퀴 감아 올라 가운데서 끝난다 — 대계단(벽을 따라 감는 나선, 한가운데에서 끝)과 같은 문장이다. 끝 표지물(증류기)이 내내 옆(화면 밖)에 있고, 북동쪽에서는 출구를 등지고 걷는다."],
            ["쉬운 길", "관 위에 판을 얹으면 둘레를 도는 한 줄 비탈(12.7°)이 된다."],
        ],
    }


# ------------------------------------------------------------------ C: the still against the north wall - three times across
def option_c():
    S, RP, rd = (0.0, 70.0), 7.0, 6.0                # the still at the north wall (pot radius, top deck path radius)
    RS = 34.0                                        # the shelf walkways round the wall
    RI = 5.0                                         # an island's top: 6.5 m round, the way crosses it
    w = Way()
    w.go([0, 0, 0], [0, 0, 7])
    for p in arc(HALL, RS, 186, 232, +1, 0.0, L1):
        w.go(p)
    w.beat("남쪽 선반 단")

    def stroke(a, b, y0, y1, name_hop, name_bridge):
        # a stroke across the empty hall: a short pier, a hop up onto an island, across it, a pipe bridge on
        dx, dz = b[0] - a[0], b[2] - a[2]
        n = math.hypot(dx, dz)
        e = (dx / n, dz / n)
        pin = [a[0] + e[0] * (n * 0 + 6.0), y0, a[2] + e[1] * 6.0]
        i_in = [pin[0] + e[0] * HOP, y1, pin[2] + e[1] * HOP]
        i_out = [i_in[0] + e[0] * 2 * RI, y1, i_in[2] + e[1] * 2 * RI]
        w.go(a, pin)
        w.hop(i_in).beat(name_hop)
        w.go(i_out, lerp(i_out, [b[0], y1, b[2]], 0.5)).beat(name_bridge)
        w.go([b[0], y1, b[2]])
        return (i_in[0] + e[0] * RI, i_in[2] + e[1] * RI), i_out

    # stroke 1, east-north-east: onto island 1 (8.8), a pipe bridge to the east shelf
    I1, o1 = stroke(at(HALL, RS, 232, L1), at(HALL, RS, 100, L2), L1, L2, "허공의 섬 1", "동쪽으로 건너는 관")
    for p in arc(HALL, RS, 100, 78, -1, L2)[1:]:
        w.go(p)
    # stroke 2, west: onto island 2 (13.2), a pipe bridge to the west shelf
    I2, o2 = stroke(at(HALL, RS, 78, L2), at(HALL, RS, 280, L3), L2, L3, "허공의 섬 2", "서쪽으로 건너는 관")
    for p in arc(HALL, RS, 280, 300, +1, L3)[1:]:
        w.go(p)
    w.beat("서쪽 선반 단")
    # stroke 3, north-east: a pier and a hop onto the still's top deck, round it to the flask at the wall
    a3 = at(HALL, RS, 300, L3)
    b5 = belt((a3[0], a3[2]), 0.0, +1, S, rd, +1)
    pier_and_hop(w, a3, at(S, rd, b5[1], L4), L3, L4)
    w.beat("증류기 꼭대기 (고르기)")
    for p in arc(S, rd, b5[1], 360, +1, L4)[1:]:
        w.go(p)
    w.go(EXIT)
    things = entry_things() + [
        {"circle": [S[0], S[1], RP], "y": [CELLAR, L3], "fill": "copper", "label": "증류기", "label_at": [S[0], S[1] - 1.0], "bold": True, "ink": "#ffffff", "size": 9},
        {"poly": ring(S, b5[1] - 8, 368, rd - 2.0, rd + 2.0), "y": [L4 - 0.4, L4], "fill": "cream", "opacity": 0.9},
        {"circle": [S[0], S[1], 3.5], "y": [L4, 30.0], "fill": "copper", "dashed": True, "cut_label": "목 · 머리"},
        {"poly": ring(HALL, 180, 238, RS - 2.5, RS + 2.5), "y": [-0.4, L1], "fill": "tan", "label": "남쪽 선반 단", "label_at": [-27.0, 5.0], "size": 9},
        {"poly": ring(HALL, 106, 72, RS - 2.5, RS + 2.5, -1), "y": [L2 - 0.4, L2], "fill": "tan", "label": "동쪽 선반 8.8", "label_at": [26.0, 56.5], "size": 9},
        {"poly": ring(HALL, 274, 306, RS - 2.5, RS + 2.5), "y": [L3 - 0.4, L3], "fill": "tan", "label": "서쪽 선반 13.2", "label_at": [-22.0, 66.0], "size": 9},
        {"circle": [I1[0], I1[1], RI + 1.5], "y": [CELLAR, L2], "fill": "brick", "label": "섬 8.8", "label_at": [I1[0] + 1.0, I1[1] - 9.5], "size": 9},
        {"circle": [I2[0], I2[1], RI + 1.5], "y": [CELLAR, L3], "fill": "brick", "label": "섬 13.2", "label_at": [I2[0] - 1.0, I2[1] + 9.5], "size": 9},
        {"poly": bar(o1, at(HALL, RS, 100, 0), 1.5), "y": [L2 - 0.4, L2], "fill": "wood", "cut": False},
        {"poly": bar(o2, at(HALL, RS, 280, 0), 1.5), "y": [L3 - 0.4, L3], "fill": "wood", "cut": False},
        {"rect": [-4, 4, S[1] + rd + 1.0, EXIT[2]], "y": [L4 - 0.4, L4], "fill": "gold", "label": "꼭대기 플라스크 (출구)",
         "label_at": [17.0, EXIT[2] - 4.0], "bold": True, "size": 9, "ink": "#7a5a10"},
    ] + circles(w)
    return {
        "name": "안 C — 북쪽 벽의 증류기",
        "skeleton": "증류기를 북쪽 벽 앞에 두고, 빈 홀을 허공의 섬과 관으로 북동 → 서 → 동, 세 번 가로지르며 한 층씩 올라 증류기 꼭대기의 플라스크 옆(출구)으로",
        "room": {"circle": [HALL[0], HALL[1], R], "ceiling": 34.0},
        "things": things, "way": w.pts, "hops": w.hops, "beats": w.beats, "easy": easy_of(w),
        "notes": [
            ["뼈대", "남쪽 선반 단(0 → 4.4) → 섬 1로 펑(8.8) → 관 다리로 동쪽 선반 → 섬 2로 펑(13.2) → 관 다리로 서쪽 선반 → 증류기 꼭대기로 펑(17.6) → 출구."],
            ["좋은 점", "끝(증류기)이 입구 맞은편 벽에 있어 거의 내내 정면이다. 홀 가운데가 비어 '큰 빈 공간'이 가장 분명하다. 관은 모두 앞으로 뛰는 순간이동이다."],
            ["걸리는 점", "컨셉의 '한가운데 증류기'를 북쪽 벽으로 옮긴다. 홀을 가로로 세 번 건너는 지그재그라 성벽길(성벽 셋을 지그재그) · 대연회장(홀을 세 번)과 같은 문장으로 읽힌다. 선반 단은 벽을 따라 걷는 길이다."],
            ["쉬운 길", "관 위에 판을 얹은 비탈(12.7°) — 같은 줄을 걷는다."],
        ],
    }


# ------------------------------------------------------------------ measuring
def seg_len(a, b):
    return math.sqrt(sum((b[k] - a[k]) ** 2 for k in range(3)))


def slope(a, b):
    return math.degrees(math.atan2(abs(b[1] - a[1]), max(math.hypot(b[0] - a[0], b[2] - a[2]), 1e-6)))


def heading(a, b):
    return math.degrees(math.atan2(b[0] - a[0], b[2] - a[2])) % 360.0


def turn(h0, h1):
    return (h1 - h0 + 180.0) % 360.0 - 180.0


def walked_heading_before(way, i):
    for k in range(i, 0, -1):
        a, b = way[k - 1], way[k]
        if math.hypot(b[0] - a[0], b[2] - a[2]) > 0.5:
            return heading(a, b)
    return 0.0


def point_along(way, i, dist, hops):
    # the point `dist` metres walked on from way[i] (stopping at the next hop or the end)
    left = dist
    for k in range(i, len(way) - 1):
        if k in hops:
            return way[k]
        d = seg_len(way[k], way[k + 1])
        if d >= left:
            return lerp(way[k], way[k + 1], left / d)
        left -= d
    return way[-1]


def walked_heading_after(way, i, hops):
    for k in range(i, len(way) - 1):
        if k in hops:
            continue
        a, b = way[k], way[k + 1]
        if math.hypot(b[0] - a[0], b[2] - a[2]) > 0.5:
            return heading(a, b)
    return 0.0


def in_picture(pawn, yaw, target):
    # is target inside the game camera's picture? the camera stands CAM_BACK behind the pawn and CAM_UP above it,
    # looking along yaw, CAM_PITCH degrees down
    cam = [pawn[0] - CAM_BACK * math.sin(math.radians(yaw)), pawn[1] + CAM_UP, pawn[2] - CAM_BACK * math.cos(math.radians(yaw))]
    dx, dy, dz = target[0] - cam[0], target[1] - cam[1], target[2] - cam[2]
    flat = math.hypot(dx, dz)
    side = turn(yaw, math.degrees(math.atan2(dx, dz)))
    up = math.degrees(math.atan2(dy, flat)) + CAM_PITCH
    half_h = math.degrees(math.atan(math.tan(math.radians(CAM_VFOV / 2.0)) * ASPECT))
    return abs(side) <= half_h - 4.0 and abs(up) <= CAM_VFOV / 2.0 - 3.0, side, up - CAM_PITCH


def away_runs(way, hops):
    # straight stretches walked heading within 60 deg of south (the back to the exit): (length, heading, start point)
    runs, cur = [], None
    for k, (a, b) in enumerate(zip(way, way[1:])):
        flat = math.hypot(b[0] - a[0], b[2] - a[2])
        bad = k not in hops and flat > 0.3 and abs(turn(180.0, heading(a, b))) < 60.0
        if bad:
            h = heading(a, b)
            if cur and abs(turn(cur[1], h)) < 25.0:
                cur[0] += seg_len(a, b)
            else:
                if cur:
                    runs.append(cur)
                cur = [seg_len(a, b), h, a]
        elif cur:
            runs.append(cur)
            cur = None
    if cur:
        runs.append(cur)
    return [r for r in runs if r[0] >= 5.0]


def measure(o):
    way, hops = o["way"], set(o["hops"])
    walked = hopped = climb = best = 0.0
    for k, (a, b) in enumerate(zip(way, way[1:])):
        d = seg_len(a, b)
        if k in hops:
            hopped += d
            climb = 0.0
            continue
        walked += d
        if b[1] > a[1] and slope(a, b) > 19.5:
            climb += b[1] - a[1]
            best = max(best, climb)
        else:
            climb = 0.0
    rows = []
    for i in o["hops"]:
        a, b = way[i], way[i + 1]
        yaw = walked_heading_before(way, i)
        seen, side, up = in_picture(a, yaw, [b[0], b[1] + 0.9, b[2]])
        ahead = point_along(way, i + 1, 12.0, hops)
        seen2, side2, _ = in_picture(b, yaw, [ahead[0], ahead[1] + 0.5, ahead[2]])
        out_yaw = walked_heading_after(way, i + 1, hops)
        rows.append({"dist": seg_len(a, b), "flat": math.hypot(b[0] - a[0], b[2] - a[2]), "rise": b[1] - a[1],
                     "seen": seen, "side": side, "up": up, "in_yaw": yaw, "hop_yaw": heading(a, b), "out_yaw": out_yaw,
                     "turn": turn(yaw, out_yaw), "ahead": seen2, "ahead_side": side2, "plank": slope(a, b)})
    easy = o.get("easy") or []
    easy_len = sum(seg_len(a, b) for a, b in zip(easy, easy[1:]))
    easy_steep = max([slope(a, b) for a, b in zip(easy, easy[1:])] or [0.0])
    return {"walked": walked, "hopped": hopped, "hops": rows, "equiv": walked + HOP_EQUIVALENT * len(rows), "climb": best,
            "away": away_runs(way, hops), "easy": easy_len, "easy_steep": easy_steep, "top": max(p[1] for p in way)}


# ------------------------------------------------------------------ the sheet
def build():
    options = [option_a(), option_b(), option_c()]
    data = {
        "title": "2-7 왕실 연금술실 — 구조 세 안 (스케치): 증류기와 길이 어떻게 만나는가",
        "subtitle": "장애물은 아직 없다 — 둥근 천장 실험실 하나(지름 80 m, 바닥은 −9 m 저장고)와 그 안을 지나는 한 줄 길만. 보라 점선 = 순간이동: 보라 원(들어가는 원)에 들어서면 짝 원에서 나오고, 두 원 밑을 구리 관이 잇는다. 수치는 손으로 잡은 대강이고 아무도 달려 보지 않았다. 세 안 모두 같은 축척, 북쪽이 위.",
        "entry": "입구",
        "exit": "출구 → 미니게임 2",
        "bands": [[L1 + 0.1, "솥 높이까지(0 ~ 4.4)"], [L2 + 0.1, "8.8 층"], [L3 + 0.1, "13.2 층"], [None, "꼭대기 17.6"]],
        "footnotes": [
            "층 높이는 4.4 m 한 가지(룩이 한 번에 오르는 6.7 m의 66 %). 오르는 관은 가로 19.5 m에 4.4 m(곧은 거리 20 m) — 쉬운 길에서 관 위에 얹는 판이 12.7°라 걸어서 오른다. 저장고 바닥(−9 m)은 어느 걷는 바닥에서도 8 m 넘게 아래라 떨어지면 닿기 전에 체크포인트로 돌아간다 — 샛길은 이 허공이 막는다.",
            "길이: 걷는 길만 잰 값과, 순간이동 한 번을 12 m(박자 기다림 약 2.5초 + 들어서서 '펑' · 나와 서기 약 2초 = 약 5초를 달리기 2.5 m/s로)로 더한 값을 따로 적는다(제안 글의 표). 그림 아래 '길을 따라 본 높이'의 가로축은 관의 길이도 넣은 것이다.",
            "카메라 검사(alchemy_options.py): 들어가는 원으로 걸어가는 동안 나오는 원이 게임 카메라(폰 뒤 6 m, 15° 내려다보기, 시야 60°) 화면 안에 드는가, 카메라 방향 그대로 나왔을 때 그다음 12 m의 길이 화면 안에 드는가를 손계산으로 쟀다.",
        ],
        "options": options,
    }
    io.open(OUT_JSON, "w", encoding="utf-8", newline="\n").write(json.dumps(data, ensure_ascii=False, indent=1) + "\n")
    lines = []
    for o in options:
        m = measure(o)
        o["_m"] = m
        lines.append("%s" % o["name"])
        lines.append("  walked %.0f m + %d hops (%.0f m of pipe) -> counted %.0f m (hop = %g m); top %.1f m; highest climb in one go %.1f m"
                     % (m["walked"], len(m["hops"]), m["hopped"], m["equiv"], HOP_EQUIVALENT, m["top"], m["climb"]))
        lines.append("  easy way %.0f m, steepest %.1f deg" % (m["easy"], m["easy_steep"]))
        for n, h in enumerate(m["hops"]):
            lines.append("  hop %d: %.1f m (flat %.1f, rise %+.1f, plank %.1f deg) %s; walking in at %.0f deg the out circle %s in the picture (%+.0f deg side, %+.0f deg up); "
                         "hop heads %.0f, the way on %.0f (%+.0f deg from the walk in); the next 12 m %s in the picture (%+.0f deg side)"
                         % (n + 1, h["dist"], h["flat"], h["rise"], h["plank"], "OK" if h["dist"] <= HOP_MAX + 0.05 else "<-- over 20 m",
                            h["in_yaw"], "IS" if h["seen"] else "NOT", h["side"], h["up"], h["hop_yaw"], h["out_yaw"], h["turn"],
                            "IS" if h["ahead"] else "NOT", h["ahead_side"]))
        if m["away"]:
            for length, hd, p in m["away"]:
                lines.append("  walks straight with the back to the exit: %.0f m heading %.0f from (%g, %g, %g)" % (length, hd, p[0], p[1], p[2]))
        else:
            lines.append("  no straight stretch walked with the back to the exit (heading within 60 deg of south)")
    text = "\n".join(lines) + "\n"
    io.open(OUT_NUM, "w", encoding="utf-8", newline="\n").write(text)
    sys.stdout.write(text)
    return data, options


def restyle(options):
    svg = io.open(OUT_SVG, encoding="utf-8").read()
    # the way's segments are drawn in order: per option the plan (width 4.2), then the cut (2.4), then the profile (3.0)
    for width in ("4.2", "2.4", "3.0"):
        pattern = re.compile(r'<polyline points="[^"]*" fill="none" stroke="(#[0-9a-f]{6})" stroke-width="%s"[^>]*/>' % re.escape(width))
        found = list(pattern.finditer(svg))
        marks, k = [], 0
        for o in options:
            n = len(o["way"]) - 1
            for s in range(n):
                if s in o["hops"]:
                    marks.append(found[k + s])
            k += n
        for mt in reversed(marks):
            old = mt.group(0)
            new = old.replace('stroke="%s"' % mt.group(1), 'stroke="#7b4fc8"').replace("/>", ' stroke-dasharray="1 6"/>')
            svg = svg[:mt.start()] + new + svg[mt.end():]
    # the profile heads: the walked length and the hops, not the drawn length
    heads = list(re.finditer(r"길을 따라 본 높이 — 본 코스 약 \d+ m", svg))
    for o, mt in reversed(list(zip(options, heads))):
        m = o["_m"]
        svg = svg[:mt.start()] + "길을 따라 본 높이 — 걷는 길 약 %d m + 순간이동 %d번" % (round(m["walked"] / 5.0) * 5, len(m["hops"])) + svg[mt.end():]
    # a legend entry for the hops, after the 10 m scale
    mt = re.search(r'<text x="([0-9.]+)" y="([0-9.]+)" font-size="11" text-anchor="start" font-weight="normal" fill="#2b2622">10 m</text>', svg)
    if mt:
        x, y = float(mt.group(1)) + 46, float(mt.group(2)) - 4
        add = ('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="#7b4fc8" stroke-width="4.2" stroke-dasharray="1 6" stroke-linecap="round"/>'
               '<circle cx="%.1f" cy="%.1f" r="5" fill="#b79ad8" stroke="#3a3531"/>'
               '<text x="%.1f" y="%.1f" font-size="11" text-anchor="start" font-weight="normal" fill="#2b2622">순간이동 (원 → 짝 원, 밑을 구리 관이 잇는다)</text>'
               % (x, y, x + 34, y, x, y, x + 40, y + 4))
        svg = svg[:mt.end()] + add + svg[mt.end():]
    io.open(OUT_SVG, "w", encoding="utf-8", newline="\n").write(svg)
    return svg


def png(svg):
    mt = re.search(r'viewBox="0 0 (\d+) (\d+)"', svg)
    w, h = int(mt.group(1)), int(mt.group(2))
    browsers = [r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe", r"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
                r"C:\Program Files\Google\Chrome\Application\chrome.exe"]
    found = [b for b in browsers if os.path.exists(b)]
    if not found:
        print("no Edge or Chrome for the PNG")
        return
    target = os.path.splitext(OUT_SVG)[0] + ".png"
    subprocess.run([found[0], "--headless", "--disable-gpu", "--hide-scrollbars", "--force-device-scale-factor=2",
                    "--window-size=%d,%d" % (w, h), "--screenshot=" + target, "file:///" + OUT_SVG.replace("\\", "/")],
                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=120)
    print("drawn %s" % target if os.path.exists(target) else "the browser wrote no PNG")


if __name__ == "__main__":
    data, options = build()
    r = subprocess.run([sys.executable, "-I", "-X", "utf8", SHEET, OUT_JSON, OUT_SVG], capture_output=True, text=True, encoding="utf-8")
    sys.stdout.write(r.stdout)
    sys.stderr.write(r.stderr)
    if r.returncode == 0:
        png(restyle(options))

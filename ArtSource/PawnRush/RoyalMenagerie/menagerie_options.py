# 1-7 Royal Menagerie (R1121) - the structure step: three ways through one chess zoo under an iron birdcage, on one sheet.
#
#   python menagerie_options.py          writes menagerie_options.json, menagerie_options_numbers.txt,
#                                        Docs/PawnRush/Mockups/R1121_RoyalMenagerie_Options.svg (and a PNG next to it
#                                        with --png - the PNG is for looking at and sending, it stays out of the repo)
#
# The numbers are a hand sketch (nobody has run any of this). The sheet itself is drawn by the level design skill's
# scripts/structure_sheet.py from the JSON this writes. This file adds what that tool does not measure: the game
# camera check the 12-18 path visibility rules ask for (OrbitCamera in Pawn Rush: 6 m behind, 15 deg down, 60 deg
# vertical field of view, 16:9) - from the entry, is the end landmark (the golden observatory) inside the picture,
# and from every beat's start, are the next beat and the end landmark inside it. Walls are not ray-cast: everything
# here stands under one open cage, so only the picture's edges are checked.
#
# Section frame: x east, y up, z north (the way in), metres. The entry is (0, 0, 0); the exit faces north.
# Animals are the obstacles (user 12-20); they are drawn here only as the places their beats happen.
import io, json, math, os, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
SHEET = os.path.join(ROOT, ".claude", "skills", "pawn-rush-section-design", "scripts", "structure_sheet.py")
OUT_JSON = os.path.join(HERE, "menagerie_options.json")
OUT_NUM = os.path.join(HERE, "menagerie_options_numbers.txt")
OUT_SVG = os.path.join(ROOT, "Docs", "PawnRush", "Mockups", "R1121_RoyalMenagerie_Options.svg")

R, CZ = 54.0, 54.0                      # the birdcage: radius and centre (z) for A and B; the south bars are the entry
L0, L1, L2, L3 = 0.0, 4.4, 8.8, 13.2    # one tier = 4.4 m (65 % of the rook's 6.7 m climb)
CAGE = 34.0                             # the birdcage's crown; its bar walls stand 18 m, the cap rises from there
CAM_BACK, CAM_UP, CAM_PITCH, CAM_VFOV, ASPECT = 5.8, 3.1, 15.0, 60.0, 16.0 / 9.0
ANIMAL = 3.0                            # a beat's animal, as a point this high above the way, for the camera check


def P(b, r, y, cz=CZ):
    # a point by its bearing from the cage's centre (0 = north, 90 = east, 180 = south, 270 = west), radius and height
    a = math.radians(b)
    return [round(r * math.sin(a), 2), round(y, 2), round(cz + r * math.cos(a), 2)]


def arc(b0, b1, r, y0, y1=None, step=8.0, cz=CZ):
    y1 = y0 if y1 is None else y1
    n = max(1, int(round(abs(b1 - b0) / step)))
    return [P(b0 + (b1 - b0) * k / float(n), r, y0 + (y1 - y0) * k / float(n), cz) for k in range(n + 1)]


def ring(b0, b1, r0, r1, step=6.0, cz=CZ):
    # an annulus sector as a plan polygon, bearings b0 -> b1
    n = max(1, int(round(abs(b1 - b0) / step)))
    outer = [P(b0 + (b1 - b0) * k / float(n), r1, 0, cz) for k in range(n + 1)]
    inner = [P(b1 - (b1 - b0) * k / float(n), r0, 0, cz) for k in range(n + 1)]
    return [[p[0], p[2]] for p in outer + inner]


def bar(a, b, half):
    # a straight walkway (plan polygon) from a to b ([x, z]), half its width either side
    dx, dz = b[0] - a[0], b[1] - a[1]
    n = math.hypot(dx, dz) or 1.0
    ox, oz = -dz / n * half, dx / n * half
    return [[round(a[0] + ox, 2), round(a[1] + oz, 2)], [round(b[0] + ox, 2), round(b[1] + oz, 2)],
            [round(b[0] - ox, 2), round(b[1] - oz, 2)], [round(a[0] - ox, 2), round(a[1] - oz, 2)]]


def board(x0, z0, n, size, label=None, label_at=None):
    # a chessboard: one light square under the whole, the dark squares on it (plan only)
    out = [{"rect": [x0, x0 + n * size, z0, z0 + n * size], "fill": "cream", "cut": False}]
    if label:
        out[0]["label"] = label
        out[0]["label_at"] = label_at
        out[0]["bold"] = True
        out[0]["ink"] = "#6b3d16"
    for i in range(n):
        for j in range(n):
            if (i + j) % 2 == 0:
                out.append({"rect": [x0 + i * size, x0 + (i + 1) * size, z0 + j * size, z0 + (j + 1) * size],
                            "fill": "wood", "opacity": 0.55, "cut": False})
    return out


class Way:
    def __init__(self):
        self.pts, self.beats = [], []

    def go(self, *pts):
        for p in pts:
            if isinstance(p[0], list):
                self.go(*p)
                continue
            q = [round(v, 2) for v in p]
            if not self.pts or q != self.pts[-1]:
                self.pts.append(q)
        return self

    def beat(self, name):
        self.beats.append([len(self.pts) - 1, name])
        return self


def offset(way, d):
    # the way moved d metres to its left (plan), for an easy way that keeps beside the course
    out = []
    for i, p in enumerate(way):
        nx = nz = 0.0
        segs = []
        if i > 0:
            segs.append((way[i - 1], p))
        if i + 1 < len(way):
            segs.append((p, way[i + 1]))
        for a, b in segs:
            dx, dz = b[0] - a[0], b[2] - a[2]
            n = math.hypot(dx, dz)
            if n > 0.3:
                nx += -dz / n
                nz += dx / n
        n = math.hypot(nx, nz) or 1.0
        out.append([round(p[0] + nx / n * d, 2), p[1], round(p[2] + nz / n * d, 2)])
    return out


def pit_rail():
    # A: the elephants' railing (see-through bars, railing height) - the whole pit is their yard; the forecourt and the
    # hedgehog lane stay outside it in a pocket from bearing 160 to 258, and its one gate is at the lane's end
    pts = [P(b, 36, 0) for b in range(45, 161, 5)] + [P(b, 30.5, 0) for b in range(160, 259, 6)] + [P(258, 30.5, 0)]
    pts += [P(b, 36, 0) for b in range(258, 406, 6)] + [P(405, 36, 0)]
    return [[p[0], p[2]] for p in pts]


def cage_label(at, text):
    return {"circle": [at[0], at[1], 0.1], "fill": "none", "cut": False, "label": text, "label_at": at, "size": 8, "ink": "#6b6258"}


# ------------------------------------------------------------------ A: across the pit to the far tiers (recommended)
def option_a():
    w = Way()
    w.go([0, 0, 0], [0, 0, 9], P(200, 36, 0))
    w.go(P(206, 33, 0)).beat("고슴도치")
    w.go(arc(206, 252, 33, 0))
    w.go([-21.5, 0, 46]).beat("코끼리")
    w.go([19, 0, 62], P(82, 34, 0), P(82, 38.5, L1))
    w.go(arc(80, 64, 42, L1)).beat("캥거루")
    w.go(P(51, 42, L2), P(43, 42, L2)).beat("기린")
    w.go(P(28, 42, L2)).beat("게와 하마")
    w.go(arc(28, -8, 42, L2)).beat("오랑우탄")
    w.go(arc(-8, -24, 42, L2))
    obs = P(-34, 44, L3)
    w.go([obs[0] + 6.0, L3, obs[2] + 1.1], [obs[0], L3, obs[2] + 4.5], [obs[0], L3, 102.5])
    easy = offset(w.pts, 1.6)
    things = [
        cage_label([0, 4.5], "앞마당 (0)"),
        {"poly": ring(142, 160, 36, 53), "fill": "iron", "opacity": 0.3, "cut": False, "label": "낙타 (예비)", "label_at": [21.6, 15.1], "size": 8},
        {"poly": ring(196, 214, 36, 53), "fill": "iron", "opacity": 0.3, "cut": False, "label": "코모도 (예비)", "label_at": [-18.8, 13.7], "size": 8},
        {"poly": ring(214, 310, 41, 53), "y": [0, L1], "fill": "grass", "label": "고슴도치 언덕 (4.4)", "label_at": [-46, 52], "size": 9, "cut_label": "고슴도치 언덕"},
        {"poly": ring(214, 300, 35.5, 41), "fill": "grass", "opacity": 0.55, "cut": False},
        {"poly": pit_rail(), "fill": "none", "cut": False, "label": "코끼리 우리 난간 (문은 서쪽 하나)", "label_at": [11, 30.5], "size": 8, "ink": "#6b6258"},
    ] + board(-20, 34, 8, 5.0, "체스판 구덩이 (0)", [0, 52.5]) + [
        {"poly": ring(62, 142, 36, 53), "y": [0, L1], "fill": "stone", "label": "동쪽 단 (4.4)", "label_at": [45, 46], "size": 9, "cut": False},
        {"poly": ring(52, 62, 36, 53), "fill": "dark", "opacity": 0.35, "cut": False, "label": "하하", "label_at": [37.7, 77.6], "size": 8},
        {"poly": ring(41, 52, 36, 53), "y": [0, L2], "fill": "stone", "cut": False},
        {"poly": ring(30, 41, 36, 53), "fill": "grass", "cut": False, "label": "기린 우리", "label_at": [25.8, 90.2], "size": 8},
        {"poly": ring(-50, 30, 36, 53), "y": [0, L2], "fill": "stone", "cut_label": "북쪽 단 (8.8)"},
        {"poly": ring(-4, 22, 36, 53), "fill": "water", "cut": False, "label": "하마 연못 · 게", "label_at": [7.7, 102.4], "size": 8, "bold": True, "ink": "#2f6f8f"},
        {"poly": ring(-22, 26, 29, 35.5), "fill": "water", "opacity": 0.7, "cut": False, "label": "폭포 웅덩이", "label_at": [0, 85.5], "size": 8},
        {"poly": ring(-30, -12, 36, 50), "fill": "cream", "cut": False, "label": "오랑우탄 탁자", "label_at": [-14, 100.5], "size": 8, "ink": "#6b3d16"},
        {"circle": [obs[0], obs[2], 6.5], "y": [0, L3], "fill": "stone"},
        {"circle": [obs[0], obs[2], 5.0], "y": [L3, 22.0], "fill": "gold", "label": "금빛 전망대", "label_at": [obs[0] - 3, obs[2] - 10], "bold": True, "ink": "#7a5a10", "cut_label": "금빛 전망대"},
    ]
    return {
        "name": "안 A — 구덩이를 건너 맞은편 단으로",
        "recommended": True,
        "skeleton": "새장 앞마당에서 체스판 구덩이를 대각선으로 건너, 맞은편(동쪽) 단에 올라 둘레를 따라 반 바퀴 오르며 북서쪽 어깨의 금빛 전망대에 닿는다",
        "room": {"circle": [0, CZ, R], "ceiling": CAGE},
        "things": things,
        "way": w.pts, "beats": w.beats, "easy": easy,
        "cut": {"look": "west", "title": "남북으로 자른 모습 (서쪽을 보고) — 북쪽이 오른쪽"},
        "notes": [
            ["뼈대", "구덩이를 건너 맞은편 단으로: 바닥(0) → 동쪽 단(4.4) → 북쪽 단(8.8) → 전망대(13.2). 둘레를 도는 것은 반 바퀴뿐이고 가운데로 들어가지 않는다."],
            ["좋은 점", "입구에서 정면 14° 왼쪽에 전망대가 보이고, 입구와 비트 시작 일곱 자리 중 다섯에서 화면 안이다(코끼리 · 캥거루 자리에서는 왼쪽으로 빠지나 다음 비트가 정면). 비트마다 바닥 높이가 바뀌어(0 · 4.4 · 8.8 · 13.2) 단을 오를 때마다 동물이 한 번씩 길을 낸다. 샛길은 마른 도랑 · 매끈한 단 벽 · 8.8 m 낭떠러지 · 난간 높이의 창살로 막는다."],
            ["걸리는 점", "체스판을 동쪽으로 건너는 동안(약 45 m) 출구가 왼쪽 뒤에 있다. 가운데를 감는 곡선이 아니라 곧은 대각선이다. 서재의 80 m 체스판 가로지르기와 닮아서 판은 40 m로 줄이고 코끼리의 대각 걸음이 주인공이다. 서쪽 언덕은 고슴도치만 쓴다."],
            ["쉬운 길", "본 코스 그대로(초록 점선은 보이게 옆으로 비킴). 고슴도치 · 코끼리는 멈추기만 하고, 기린 목 · 하마 등은 다리로 멈춰 선다. 오르는 세 곳(13° 알림)은 코끼리 코 · 캥거루 주머니 · 오랑우탄 팔이 태워 준다."],
        ],
    }


# ------------------------------------------------------------------ B: a quarter round, then the island (concept as written)
def option_b():
    w = Way()
    w.go([0, 0, 0], [0, 0, 9], P(198, 46.5, 0))
    w.go(P(204, 46.5, 0)).beat("고슴도치")
    w.go(arc(204, 258, 46.5, 0, L1))
    w.go(P(264, 43.5, L1)).beat("코끼리")
    w.go(arc(264, 306, 43.5, L1))
    w.go(P(308, 43.5, L1)).beat("캥거루")
    w.go(P(322, 42, L2), P(326, 31, L2)).beat("기린")
    w.go(P(326, 20.5, L2), P(326, 15, L2)).beat("게와 하마")
    w.go(arc(326, 420, 15, L2), P(62, 9, L2), arc(62, 110, 9, L2))
    w.beat("오랑우탄")
    w.go(P(110, 5.5, L3), [0, L3, 60], [0, L3, 107.5])
    easy = offset(w.pts, 1.6)
    things = [
        cage_label([0, 4.5], "앞마당 (0)"),
        {"poly": ring(142, 160, 34, 53), "fill": "iron", "opacity": 0.3, "cut": False, "label": "낙타 (예비)", "label_at": [21.6, 15.1], "size": 8},
        {"poly": ring(62, 142, 34, 53), "fill": "iron", "opacity": 0.3, "cut": False, "label": "예비 우리 · 큰 새 · 코모도 (0)", "label_at": [45, 46], "size": 8},
        {"poly": ring(200, 262, 40, 53), "y": [0, L1], "fill": "grass", "label": "고슴도치 비탈", "label_at": [-38, 27], "size": 8, "cut_label": "고슴도치 비탈"},
        {"poly": ring(262, 312, 34, 53), "y": [0, L1], "fill": "cream", "label": "체스판 (4.4)", "label_at": [-35, 65], "size": 8, "ink": "#6b3d16", "cut": False},
        {"poly": ring(312, 320, 34, 53), "fill": "dark", "opacity": 0.35, "cut": False, "label": "하하", "label_at": [-35, 90.5], "size": 8},
        {"poly": ring(320, 352, 30, 53), "y": [0, L2], "fill": "stone", "label": "기린사 지붕 (8.8)", "label_at": [-15, 99], "size": 8, "cut_label": "기린사 지붕"},
        {"poly": ring(-8, 62, 34, 53), "fill": "grass", "cut": False, "label": "기린 마당 (0)", "label_at": [22, 92], "size": 8},
        {"circle": [0, CZ, 20], "y": [0, L2], "fill": "stone", "cut_label": "하마 수조"},
        {"circle": [0, CZ, 19], "fill": "water", "cut": False, "label": "하마 수조 (8.8)", "label_at": [0, 37.5], "size": 8, "bold": True, "ink": "#2f6f8f"},
        {"circle": [0, CZ, 11], "fill": "tan", "cut": False},
        {"circle": [0, CZ, 7], "y": [0, L3], "fill": "stone", "cut": False},
        {"circle": [0, CZ, 5.5], "y": [L3, 24.0], "fill": "gold", "label": "금빛 전망대 (돔 꼭대기)", "label_at": [0, 46.5], "bold": True, "ink": "#7a5a10", "size": 8, "cut_label": "금빛 전망대"},
        {"poly": bar([0, 61], [0, 107], 1.6), "y": [L3 - 0.5, L3], "fill": "wood", "label": "출구 다리 (13.2)", "label_at": [8.5, 96], "size": 8, "cut": False},
    ]
    return {
        "name": "안 B — 둘레 4분의 1 바퀴 + 가운데 섬",
        "skeleton": "새장 둘레를 4분의 1 바퀴 오른 뒤 기린 목을 건너 가운데 하마 수조의 섬으로, 섬 꼭대기(돔 한가운데) 전망대에서 북쪽 다리로 나간다 — 컨셉 그림 그대로",
        "room": {"circle": [0, CZ, R], "ceiling": CAGE},
        "things": things,
        "way": w.pts, "beats": w.beats, "easy": easy,
        "cut": {"look": "west", "title": "남북으로 자른 모습 (서쪽을 보고) — 북쪽이 오른쪽"},
        "notes": [
            ["뼈대", "둘레 4분의 1 바퀴 → 가운데 섬 → 북쪽 다리. 돔 꼭대기의 전망대가 컨셉 그림 그대로다."],
            ["좋은 점", "새장 한가운데의 금빛 전망대가 가장 '동물원다운' 그림이다. 기린 목과 하마 수조가 구덩이 위 허공에 걸려 보는 맛이 크다."],
            ["걸리는 점", "끝이 한가운데라 대계단('한가운데에서 끝난다')과 뼈대가 겹친다. 섬으로 들어가는 길(기린)이 남동쪽을 향해 출구를 등지고, 섬에서 47 m 곧은 다리로 나간다. 입구에서 전망대 윗부분은 화면 위로 잘린다. 동쪽 반은 예비 우리로 막아 쓰지 않는다. 출구 다리가 하마 수조 4.4 m 위를 지난다(떨어지면 앞 비트로 되돌아갈 뿐이라 샛길은 아니다)."],
            ["쉬운 길", "고슴도치 비탈(약 6°)은 걸어 오른다. 캥거루 · 오랑우탄이 태워 주는 두 곳이 13° 알림이다."],
        ],
    }


# ------------------------------------------------------------------ C: a fan - every enclosure faces the north pavilion
HZ = 80.0                               # C's pavilion (the fan's hub) - the fan opens south from it


def Q(phi, rho, y):
    # a point of the fan: phi from the hub's south (0 = due south of the hub, + = east), rho from the hub
    a = math.radians(phi)
    return [round(rho * math.sin(a), 2), round(y, 2), round(HZ - rho * math.cos(a), 2)]


def qarc(p0, p1, rho, y0, y1=None, step=8.0):
    y1 = y0 if y1 is None else y1
    n = max(1, int(round(abs(p1 - p0) / step)))
    return [Q(p0 + (p1 - p0) * k / float(n), rho, y0 + (y1 - y0) * k / float(n)) for k in range(n + 1)]


def qring(p0, p1, r0, r1, step=6.0):
    n = max(1, int(round(abs(p1 - p0) / step)))
    outer = [Q(p0 + (p1 - p0) * k / float(n), r1, 0) for k in range(n + 1)]
    inner = [Q(p1 - (p1 - p0) * k / float(n), r0, 0) for k in range(n + 1)]
    return [[p[0], p[2]] for p in outer + inner]


def option_c():
    w = Way()
    w.go([0, 0, 0], [0, 0, 9])
    w.go(Q(-2, 66, 0)).beat("고슴도치")
    w.go(qarc(-2, -38, 66, 0))
    w.go(Q(-41, 63, 0)).beat("코끼리")
    w.go(Q(-44, 52, 0), Q(-44, 47.5, L1))
    w.go(qarc(-44, -8, 42, L1)).beat("캥거루")
    w.go(qarc(-8, 44, 42, L1))
    w.go(Q(46, 37, L1)).beat("기린")
    w.go(Q(46, 32, L2), Q(42, 27, L2))
    w.go(qarc(42, 30, 27, L2)).beat("게와 하마")
    w.go(qarc(30, -24, 27, L2)).beat("오랑우탄")
    w.go(qarc(-24, -32, 25, L2), Q(-32, 20.5, L2), Q(-32, 15.5, L3), [0, L3, HZ], [0, L3, HZ + 16])
    easy = [[0.6, 0, 0]] + offset(w.pts, 1.6)[1:5]
    easy += [Q(-46, 70, 0), Q(-48, 50, L1)] + qarc(-46, 46, 43.5, L1) + [Q(48, 48, L1), Q(48, 28, L2)]
    easy += qarc(44, -46, 25.5, L2) + [Q(-48, 34, L2), Q(-48, 14.5, L3), [1.2, L3, HZ], [1.2, L3, HZ + 16]]
    things = [
        cage_label([0, 4.5], "바깥 산책길 (0)"),
        {"poly": qring(4, 50, 56, 80), "fill": "iron", "opacity": 0.3, "cut": False, "label": "예비 우리 · 낙타 · 큰 새 · 코모도 (0)", "label_at": [40, 30], "size": 8},
        {"poly": qring(-36, 4, 50, 56), "fill": "grass", "opacity": 0.6, "cut": False, "label": "고슴도치 둔덕", "label_at": [-12, 30.5], "size": 8},
        {"poly": qring(-50, -36, 48, 74), "fill": "cream", "cut": False, "label": "코끼리 마당", "label_at": [-40, 36], "size": 8, "ink": "#6b3d16"},
        {"poly": qring(-50, 50, 34, 50), "y": [0, L1], "fill": "stone", "cut_label": "첫째 단 (4.4)"},
        {"poly": qring(-4, 4, 34, 50), "fill": "water", "cut": False, "label": "해자", "label_at": [0, 33.5], "size": 8},
        {"poly": qring(-50, 50, 16, 34), "y": [0, L2], "fill": "stone", "cut_label": "둘째 단 (8.8)"},
        {"poly": qring(-4, 30, 20, 33), "fill": "water", "cut": False, "label": "하마 연못 · 게", "label_at": [7, 57], "size": 8, "ink": "#2f6f8f"},
        {"poly": qring(-50, -26, 18, 34), "fill": "cream", "cut": False, "label": "오랑우탄", "label_at": [-22, 62], "size": 8, "ink": "#6b3d16"},
        {"circle": [0, HZ, 16], "y": [0, L3], "fill": "stone", "cut_label": "정자 받침"},
        {"circle": [0, HZ, 6.5], "y": [L3, 22.0], "fill": "gold", "label": "금빛 전망대", "label_at": [0, 92.5], "bold": True, "ink": "#7a5a10", "size": 9, "cut_label": "금빛 전망대"},
    ]
    fan = [[p[0], p[2]] for p in qarc(-50, 50, 80, 0, step=5.0)] + [[Q(50, 16, 0)[0], Q(50, 16, 0)[2]], [10, HZ + 16], [-10, HZ + 16], [Q(-50, 16, 0)[0], Q(-50, 16, 0)[2]]]
    return {
        "name": "안 C — 부채꼴, 모든 우리가 북쪽 전망대를 본다",
        "skeleton": "북쪽 전망대를 꼭짓점으로 펼친 부채꼴 동물원을 바깥 띠부터 한 띠씩 좁혀 들어가며(서 → 동 → 서) 한 단씩 올라 전망대에 닿는다 — 베르사유 동물원의 배치",
        "room": {"poly": fan, "ceiling": 30},
        "things": things,
        "way": w.pts, "beats": w.beats, "easy": easy,
        "cut": {"look": "west", "title": "남북으로 자른 모습 (서쪽을 보고) — 북쪽이 오른쪽"},
        "notes": [
            ["뼈대", "부채꼴의 띠 셋을 바깥부터 좁혀 들어가며 한 단씩(0 → 4.4 → 8.8 → 13.2) 오른다. 꼭짓점의 전망대가 처음부터 정면이다."],
            ["좋은 점", "실제 왕실 동물원(1664 베르사유)의 배치라 장소가 분명하다. 쉬운 길이 부채의 살(벽)을 따라 걷는 비탈 셋(각 20 m · 12.4°)으로 탈것 없이 걸어서 끝까지 간다."],
            ["걸리는 점", "띠를 서 → 동 → 서로 오가는 지그재그라 룩 성벽길('성벽 셋을 지그재그로')과 뼈대가 겹친다. 띠를 옆으로 걷는 동안 전망대가 화면 옆으로 빠진다. 바깥 띠의 동쪽 반은 예비 우리로 막아 비어 있다. 부채 폭이 약 120 m로 가장 크다."],
            ["쉬운 길", "부채살 벽을 따라 코끼리가 오르내리는 비탈 셋. 캥거루 해자 · 하마 연못은 동물이 다리가 된다."],
        ],
    }


# ------------------------------------------------------------------ the camera check
def seg_len(a, b):
    return math.sqrt(sum((b[k] - a[k]) ** 2 for k in range(3)))


def slope(a, b):
    return math.degrees(math.atan2(abs(b[1] - a[1]), max(math.hypot(b[0] - a[0], b[2] - a[2]), 1e-6)))


def heading(a, b):
    return math.degrees(math.atan2(b[0] - a[0], b[2] - a[2])) % 360.0


def turn(h0, h1):
    return (h1 - h0 + 180.0) % 360.0 - 180.0


def walked_heading(way, i):
    # the heading the pawn walks in as it reaches point i (the first walked leg for the entry)
    if i == 0:
        return heading(way[0], way[1])
    for k in range(i, 0, -1):
        a, b = way[k - 1], way[k]
        if math.hypot(b[0] - a[0], b[2] - a[2]) > 0.5:
            return heading(a, b)
    return 0.0


def in_picture(cam, yaw, target):
    # is target inside the game camera's picture? the camera looks along yaw, CAM_PITCH degrees down
    dx, dy, dz = target[0] - cam[0], target[1] - cam[1], target[2] - cam[2]
    flat = math.hypot(dx, dz)
    side = turn(yaw, math.degrees(math.atan2(dx, dz)))
    up = math.degrees(math.atan2(dy, flat)) + CAM_PITCH
    half_h = math.degrees(math.atan(math.tan(math.radians(CAM_VFOV / 2.0)) * ASPECT))
    return abs(side) <= half_h - 4.0 and abs(up) <= CAM_VFOV / 2.0 - 3.0, side, up - CAM_PITCH


def camera_at(way, i):
    yaw = walked_heading(way, i)
    p = way[i]
    return [p[0] - CAM_BACK * math.sin(math.radians(yaw)), p[1] + CAM_UP, p[2] - CAM_BACK * math.cos(math.radians(yaw))], yaw


def landmark(o):
    gold = [t for t in o["things"] if t.get("fill") == "gold"][0]
    x, z = gold["circle"][0], gold["circle"][1]
    return [x, gold["y"][0], z], [x, gold["y"][1], z]


def measure(o):
    way = o["way"]
    total = sum(seg_len(a, b) for a, b in zip(way, way[1:]))
    away = climb = best = 0.0
    for a, b in zip(way, way[1:]):
        d = seg_len(a, b)
        flat = math.hypot(b[0] - a[0], b[2] - a[2])
        if flat > 0.3 and (b[2] - a[2]) / flat < -0.5:          # walking more than 120 deg off north: the exit behind
            away += d
        if b[1] > a[1] and slope(a, b) > 19.5:
            climb += b[1] - a[1]
            best = max(best, climb)
        else:
            climb = 0.0
    base, top = landmark(o)
    rows = []
    stops = [[0, "입구"]] + o["beats"]
    for n, (i, name) in enumerate(stops):
        cam, yaw = camera_at(way, i)
        b_seen, b_side, b_up = in_picture(cam, yaw, base)
        t_seen, t_side, t_up = in_picture(cam, yaw, top)
        nxt = None
        if n + 1 < len(stops):
            j = stops[n + 1][0]
            q = way[j]
            seen, side, up = in_picture(cam, yaw, [q[0], q[1] + ANIMAL, q[2]])
            nxt = (stops[n + 1][1], seen, side, up, math.hypot(q[0] - way[i][0], q[2] - way[i][2]))
        rows.append({"name": name, "yaw": yaw, "base": (b_seen, b_side, b_up), "top": (t_seen, t_side, t_up), "next": nxt})
    easy = o.get("easy") or []
    return {"way": total, "away": away / max(total, 1.0), "climb": best, "top": max(p[1] for p in way), "rows": rows,
            "easy": sum(seg_len(a, b) for a, b in zip(easy, easy[1:])),
            "easy_steep": [(slope(a, b), a, b) for a, b in zip(easy, easy[1:]) if slope(a, b) > 13.05]}


# ------------------------------------------------------------------ the sheet
def build():
    options = [option_a(), option_b(), option_c()]
    data = {
        "note": "1-7 왕실 동물원(R1121) 구조 세 안의 스케치. menagerie_options.py가 쓴다 — 이 파일을 손으로 고치지 않는다.",
        "title": "1-7 왕실 동물원 — 구조 세 안 (스케치): 새장 안에서 금빛 전망대까지",
        "subtitle": "장애물(동물)은 아직 없다 — 쇠창살 새장 하나(A · B는 지름 108 m, C는 반지름 80 m의 부채꼴; 창살 벽 18 m, 꼭대기 30 ~ 34 m)와 그 안을 지나는 한 줄 길만. 번호는 동물 비트가 벌어질 자리(고슴도치 → 코끼리 → 캥거루 → 기린 → 게와 하마 → 오랑우탄). 수치는 손으로 잡은 대강이고 아무도 달려 보지 않았다. 세 안 모두 같은 축척, 북쪽이 위.",
        "entry": "새장 남문 (입구)",
        "exit": "출구 → 다음 구간",
        "bands": [[2.2, "바닥 0"], [6.6, "첫째 단 4.4"], [11.0, "둘째 단 8.8"], [None, "전망대 13.2"]],
        "footnotes": [
            "높이는 한 단 4.4 m 한 가지(룩이 한 번에 오르는 6.7 m의 66 %). 단과 단 사이는 동물만 길을 낸다 — 코끼리 · 캥거루 · 기린 · 오랑우탄이 오르는 자리이고, 나머지 단 벽은 매끈한 돌(벽타기 안 됨)이다. 8.8 m 단에서 바닥으로 떨어지면 8 m를 넘어 체크포인트로 돌아간다.",
            "샛길은 벽이 아니라 동물원이 실제로 쓰는 방법으로 막는다: 하하(마른 도랑, 폭 7 m 넘게 — 질주 · 점프 · 다이빙으로 3.4 m까지만 건넌다), 해자, 단의 높이, 그리고 쓰지 않는 자리는 창살 너머가 보이는 예비 우리(낙타 · 큰 새 · 코모도왕도마뱀).",
            "동물은 '왕실 거대 품종'으로 크게(폰 1.75 m): 코끼리 등 약 4.4 m, 기린 머리 약 9 m, 캥거루 약 4 m(주머니에 폰이 들어감), 하마 등은 물 위 약 1 m, 앉은 오랑우탄 약 4 m, 웅크린 고슴도치 약 1.6 m, 게 약 2.5 m. 건물은 폰 크기 그대로.",
            "길이는 길 좌표에서 잰 것이다(대계단 현관홀 303 m · 대연회장 297 m · 천문대 206 m). 카메라 검사(menagerie_options_numbers.txt)는 게임 카메라(폰 뒤 6 m, 15° 내려다보기, 세로 시야 60°, 16:9)로 입구와 비트마다 전망대와 다음 비트가 화면 안인지 손계산한 것이다.",
        ],
        "options": options,
    }
    io.open(OUT_JSON, "w", encoding="utf-8", newline="\n").write(json.dumps(data, ensure_ascii=False, indent=1) + "\n")
    lines = []
    for o in options:
        m = measure(o)
        lines.append(o["name"])
        lines.append("  way %.0f m; top %.1f m; highest climb in one go %.1f m; walking with the exit behind (>120 deg off north) %.0f %% of the way"
                     % (m["way"], m["top"], m["climb"], m["away"] * 100))
        lines.append("  easy way %.0f m; legs over 13 deg: %d%s" % (m["easy"], len(m["easy_steep"]),
                     "".join("\n    %.0f deg from (%g, %g, %g) to (%g, %g, %g)" % (d, a[0], a[1], a[2], b[0], b[1], b[2]) for d, a, b in m["easy_steep"])))
        for r in m["rows"]:
            s = "  %-8s heading %3.0f | observatory base %s (%+.0f side, %+.0f up), top %s (%+.0f side, %+.0f up)" % (
                r["name"], r["yaw"], "IN " if r["base"][0] else "OUT", r["base"][1], r["base"][2],
                "IN " if r["top"][0] else "OUT", r["top"][1], r["top"][2])
            if r["next"]:
                nm, seen, side, up, dist = r["next"]
                s += " | next (%s, %.0f m) %s (%+.0f side)" % (nm, dist, "IN" if seen else "OUT", side)
            lines.append(s)
    text = "\n".join(lines) + "\n"
    io.open(OUT_NUM, "w", encoding="utf-8", newline="\n").write(text)
    sys.stdout.write(text)
    return data


if __name__ == "__main__":
    build()
    args = [sys.executable, "-I", "-X", "utf8", SHEET, OUT_JSON, OUT_SVG] + (["--png"] if "--png" in sys.argv[1:] else [])
    r = subprocess.run(args, capture_output=True, text=True, encoding="utf-8")
    sys.stdout.write(r.stdout)
    sys.stderr.write(r.stderr)
    sys.exit(r.returncode)

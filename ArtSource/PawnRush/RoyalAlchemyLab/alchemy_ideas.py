# Sketches for the device proposal of 2-7 Royal Alchemy Lab (structure A, the hub, R1122, chosen 2026-12-20).
# Ten device ideas for the beat places, where the two teams clash, the time by hand of the recommended set, two
# hidden-answer (catch-up) candidates and a flow model. Sketches only: the way is alchemy_options.json (option A),
# the new numbers are rough and live in this one file; nothing here is in the game. No piece and no person runs a
# device (user 12-16): visible machines only. Light, fire, smoke and steam are code, never modelled.
#
#   python alchemy_ideas.py [png folder]
#
# Writes Docs/PawnRush/Mockups/R1122_RoyalAlchemyLab_Ideas.svg and R1122_RoyalAlchemyLab_CatchUp.svg, and
# alchemy_ideas_numbers.txt here; with a folder, PNGs of both sheets there (to look at and send - not for the repo).
# The svg helpers and the pawn figures follow ArtSource/PawnRush/KingsCabinet/kings_cabinet_ideas.py.
import heapq
import io
import json
import math
import os
import random
import re
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OPTIONS = os.path.join(HERE, "alchemy_options.json")
MOCKUPS = os.path.join(ROOT, "Docs", "PawnRush", "Mockups")
OUT_IDEAS = os.path.join(MOCKUPS, "R1122_RoyalAlchemyLab_Ideas.svg")
OUT_CATCH = os.path.join(MOCKUPS, "R1122_RoyalAlchemyLab_CatchUp.svg")
OUT_NUM = os.path.join(HERE, "alchemy_ideas_numbers.txt")

# ---------------------------------------------------------------- the numbers (one place)
RUN = 2.5            # m/s, a pawn's run (skill numbers.md)
CLIMB = 1.2          # m/s up a wall
TOP_OUT = 0.45       # s over the top
CROWD = 1.12         # twelve players (numbers.md)
LEAD = 10.0          # s, the lead followed through
HOP_MOVE = 2.0       # s: step in, puff, come out, stand (a teleport once its circle fires)
HOP_STEP = 0.3       # s to step fully inside a circle
COIL = 4.4           # m climbed on the cooling coil (idea 바: the east bridge stays at 8.8 m, the coil takes it to 13.2 m)
CLIMB_S = COIL / CLIMB + TOP_OUT

# the recommended set, beat by beat: path indices of option A (from, to), metres added, climb s, device s (a guess of
# what the device adds for an ordinary runner), the period of the ordinary hop at the end of the stretch (None: no hop)
STRETCHES = [
    ("①", "솥으로 가는 관", 0, 3, 0.0, 0.0, 12.0, None, "가 풀무 바람"),
    ("②", "서쪽 관 다리", 3, 8, 0.0, 0.0, 12.0, None, "나 미끄러지는 관 마디"),
    ("③", "서쪽 화로탑 → 목 고리", 8, 28, 0.0, 0.0, 2.0, 8.0, "라 박자 원과 밸브판"),
    ("④", "동쪽 관 다리 → 나선관", 29, 33, 0.0, CLIMB_S, 4.0, None, "바 냉각 나선관 오르기"),
    ("⑤", "동쪽 화로탑 → 꼭대기 판", 33, 55, 0.0, 0.0, 12.0, 8.0, "아 끓어 넘치는 단지"),
    ("⑥", "꼭대기 판 → 부리 끝", 56, 69, 0.0, 0.0, 10.0, None, "자 들썩이는 투구 뚜껑"),
    ("⑦", "부리 끝 → 냉각 통 → 받는 플라스크", 70, 71, 3.0, 0.0, 0.0, None, "따라붙는 구간 A(다 드러난 뒤)"),
]
HOP_WINDOW = 1.5     # s an ordinary circle stays open before it fires

# catch-up A: the forked pipes - four circles on the beak's end, three on the cooling tub; one of each goes on
ROWS_A = [4, 3]
PULSE_A = 5.0        # s, all circles of a row fire together
WRONG_A = 8.0        # s from the puff that spat you out of the wall to standing at the row again
# catch-up B: six valve wheels, one opens the beak circle for everyone
VALVES_B = 6
WRONG_B = 7.0
TURN_B = 1.5
OPEN_B = 4.0


def binom(n, k):
    return math.comb(n, k)


def follow_rows(ms, c, lead=LEAD):
    # leader alone tries the circles of each row in some order: its wrong count at a row of m is uniform 0..m-1; the
    # second walks through what the leader showed. Gap out = max(0, lead - c x wrongs); caught when it reaches 0.
    dist = {0: 1.0}
    for m in ms:
        new = {}
        for k, p in dist.items():
            for w in range(m):
                new[k + w] = new.get(k + w, 0.0) + p / m
        dist = new
    gap = sum(p * max(0.0, lead - k * c) for k, p in dist.items())
    caught = sum(p for k, p in dist.items() if lead - k * c <= 0)
    mean = sum(p * k for k, p in dist.items())
    return gap, 100.0 * caught, 100.0 * dist[0], mean


def load_way():
    with io.open(OPTIONS, encoding="utf-8") as f:
        o = json.load(f)["options"][0]
    return o


OPT = load_way()


def walked(i0, i1):
    way, hops = OPT["way"], set(OPT["hops"])
    s = 0.0
    for k in range(i0, i1):
        if k in hops:
            continue
        a, b = way[k], way[k + 1]
        s += math.sqrt(sum((b[j] - a[j]) ** 2 for j in range(3)))
    return s


def stretch_times():
    out = []
    for key, name, i0, i1, add, up, dev, period, idea in STRETCHES:
        m = walked(i0, i1) + add
        hop = (period - HOP_WINDOW) / 2.0 + HOP_WINDOW / 2.0 + HOP_MOVE if period else 0.0
        out.append({"key": key, "name": name, "m": m, "run": m / RUN, "up": up, "dev": dev, "hop": hop, "period": period, "idea": idea})
    # the catch-up rows once known: each a wait for the row's puff and the move
    known = len(ROWS_A) * (PULSE_A / 2.0 + HOP_STEP + HOP_MOVE)
    out[-1]["hop"] = known
    return out


TIMES = stretch_times()
RUN_M = sum(t["m"] for t in TIMES)
SOLO = sum(t["run"] + t["up"] + t["dev"] + t["hop"] for t in TIMES)
A_GAP, A_CAUGHT, A_NEVER, A_MEAN = follow_rows(ROWS_A, WRONG_A)
A_ALONE = A_MEAN * WRONG_A
B_GAP, B_CAUGHT, B_NEVER, B_MEAN = follow_rows([VALVES_B], WRONG_B + TURN_B)
B_ALONE = B_MEAN * (WRONG_B + TURN_B)

# ---------------------------------------------------------------- flow model (the fun check)
# Players come in spread over ENTRY_SPREAD s, each with a run factor (x0.9 - 1.1) and a device factor (x0.6 - 1.4);
# stretches 1-6 take run x run factor + climb + device x device factor x 0.7 - 1.3. An ordinary circle fires every
# `period` s (one clock for all): whoever stands in it goes, then HOP_MOVE. At the beak a row's circles fire together
# every PULSE_A s; the right circle of each row is seeded per round; a wrong one is known to all a second after it
# spat someone out of the wall, the right one when someone stands on the next place. hidden=False: the same rows with
# nothing hidden (everyone takes the right circle).
ENTRY_SPREAD, ROUNDS = 25.0, 300


def next_fire(t, period, phase=0.0):
    k = math.ceil((t - phase) / period - 1e-9)
    return phase + k * period


def flow_sim(n, hidden=True, rounds=ROUNDS, seed=1122):
    rng = random.Random(seed + 13 * n + (0 if hidden else 7))
    out = {"time": [], "span_in": [], "span_out": [], "kept": 0, "wait": [], "wrong": []}
    for _ in range(rounds):
        entry = sorted([0.0] + [rng.uniform(0, ENTRY_SPREAD) for _ in range(n - 1)])
        phases = [rng.uniform(0, 10) for _ in range(len(TIMES) + len(ROWS_A))]
        t_at = []
        for i in range(n):
            s, d = rng.uniform(0.9, 1.1), rng.uniform(0.6, 1.4)
            t = entry[i]
            for j, st in enumerate(TIMES[:-1]):
                t += st["run"] * s + st["up"] + st["dev"] * d * rng.uniform(0.7, 1.3)
                if st["period"]:
                    t = next_fire(t + HOP_STEP, st["period"], phases[j]) + HOP_MOVE
            t_at.append((t, i, s))
        wrongs = [0] * n
        last = TIMES[-1]
        for k, m in enumerate(ROWS_A):
            right = rng.randrange(m)
            wrong_known, right_known = {}, math.inf
            heap = list(t_at)
            heapq.heapify(heap)
            nxt = []
            while heap:
                t, i, s = heapq.heappop(heap)
                if not hidden or right_known <= t:
                    c = right
                else:
                    c = rng.choice([x for x in range(m) if wrong_known.get(x, math.inf) > t])
                go = next_fire(t + HOP_STEP, PULSE_A, phases[len(TIMES) + k])
                out["wait"].append(go - t)
                if c == right:
                    right_known = min(right_known, go + HOP_MOVE)
                    walk = (last["m"] - 7.0) / RUN * s if k == 0 else 7.0 / RUN * s
                    nxt.append((go + HOP_MOVE + walk, i, s))
                else:
                    wrong_known[c] = min(wrong_known.get(c, math.inf), go + 1.0)
                    wrongs[i] += 1
                    heapq.heappush(heap, (go + WRONG_A, i, s))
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
    return {"time": med(out["time"]), "span_in": med(out["span_in"]), "span_out": med(out["span_out"]),
            "kept": 100.0 * out["kept"] / rounds, "wait": sum(out["wait"]) / len(out["wait"]), "wait_max": max(out["wait"]),
            "lead_wrong": sum(out["wrong"]) / rounds}


FLOW = {(n, h): flow_sim(n, h) for n in (12, 6) for h in (True, False)}

# ---------------------------------------------------------------- the ideas (text for the sheet and the proposal)
IDEAS = [
    {"key": "가", "name": "풀무 바람", "place": "① 솥으로 가는 관", "rec": True,
     "who": "관 동쪽의 큰 가죽 풀무 둘을 천장 캠 축이 번갈아 눌러, 화로로 가는 바람이 관 위를 가로지른다(4초마다 1초)",
     "pawn": "관을 매단 쇠 기둥 뒤(한두 명 자리)에 숨었다가 바람이 그치면 다음 기둥까지 — 엄폐하며 달리기",
     "tell": "풀무 가죽이 1초 부풀고 관 위에 먼지가 인다. 맞으면 서쪽으로 4 m 밀려 관 밖 저장고로 — 입구에서 약 5초",
     "note": "대계단의 '바람'과 낱말이 같다 — 여기는 옆바람과 기둥 뒤 엄폐. 출발 직후 열두 명이 기둥 넷에 몰린다"},
    {"key": "나", "name": "미끄러지는 관 마디", "place": "② 서쪽 관 다리", "rec": True,
     "who": "다리 밑 피스톤 막대를 화로탑 밑동의 캠 축이 밀고 당겨, 관 마디 다섯이 물결처럼 차례로 벌어진다(틈 1.5 m, 1.2초)",
     "pawn": "틈이 열릴 때 뛰어넘고 닫히면 달리기 — 점프",
     "tell": "이음 테가 0.5초 먼저 미끄러지며 그을음이 떨어지고 틈으로 저장고가 보인다. 빠지면 다리 앞에서 약 5초",
     "note": "박자 맞춰 틈 넘기는 흔한 동작 — 얼굴은 관 마디. 틈 1.5 m는 달리며 점프의 끝, 질주 점프면 넉넉하다"},
    {"key": "다", "name": "흔드는 체 판", "place": "② 다른 안", "rec": False,
     "who": "약재를 거르는 큰 체 판 셋이 다리에 깔려, 편심 바퀴가 좌우로 흔든다(2초 흔들고 1초 멈춤)",
     "pawn": "멈출 때 달리고 흔들리면 한가운데서 버티기 — 균형",
     "tell": "편심 바퀴가 돌기 시작하면 체 가장자리의 가루가 먼저 튄다. 떨어지면 다리 앞에서 약 5초",
     "note": "균형은 천문대 · 초상화 회랑(물감통 시소)에 이미 있다 — 나보다 덜 새롭다"},
    {"key": "라", "name": "박자 원과 밸브판", "place": "③ 서쪽 화로탑 (첫 순간이동)", "rec": True,
     "who": "원 옆 밸브판의 바퀴를 캠 축이 8초마다 돌리고, 압력계 바늘이 빨간 칸에 닿는 순간 원 안의 모두가 '펑' 관으로 간다",
     "pawn": "원에 들어서 바늘이 차기를 기다리기 · 원 안 자리다툼 — 같이 타기",
     "tell": "바늘이 오르고 나올 원(목 고리)에서 연기가 먼저 핀다. 놓치면 다음 박자까지 평균 4초",
     "note": "코스의 첫 순간이동이라 규칙을 가르친다 — 장치는 박자뿐. 원(지름 3.4 m)에 셋이면 꽉 찬다"},
    {"key": "마", "name": "석탄 호퍼와 화구 뚜껑", "place": "③ · ⑤ 다른 안", "rec": False,
     "who": "탑 위 레일을 오가는 석탄 호퍼가 멈출 때마다 그 밑 화구 뚜껑(지름 2 m)이 열려 석탄이 쏟아진다",
     "pawn": "열린 화구를 뛰어넘거나 돌아가기 — 점프",
     "tell": "호퍼가 멈추면 1초 뒤 뚜껑이 열리고 불빛(코드)이 샌다. 빠지면 탑 앞에서 약 5초",
     "note": "②의 틈 넘기와 동작이 같다. 도는 팔로 하면 시계탑의 분침과 닮아 레일로 했다"},
    {"key": "바", "name": "냉각 나선관 오르기", "place": "④ 동쪽 관 다리 끝 (구조에서 바뀜)", "rec": True,
     "who": "동쪽 화로탑을 감은 구리 냉각관(뱀관)을 다리 위 들보 펌프가 4.5초마다 눌러, 뜨거운 덩어리가 관을 타고 오른다(초당 2 m)",
     "pawn": "덩어리가 지나간 뒤 감긴 관을 잡고 4.4 m 오르기 — 벽타기",
     "tell": "펌프 들보가 내려가고 관이 불룩해지며 김(코드)이 오른다. 맞으면 손이 풀려 다리로 떨어져 약 4초",
     "note": "다리는 8.8 m로 평평해지고 탑 앞에서 손으로 오른다. 시계탑의 기름칠 사다리와 '오르기'가 닮았다"},
    {"key": "사", "name": "도가니 집게", "place": "④ 다른 안", "rec": False,
     "who": "천장 레일의 큰 집게가 다리 끝에서 도가니를 집어 탑 꼭대기로 들어 올리고 비워서 내려온다(왕복 12초)",
     "pawn": "도가니에 뛰어 타 실려 오르기 — 타기",
     "tell": "집게가 내려오며 그림자가 다리에 진다",
     "note": "성벽길 · 마차뜰의 기중기와 닮았다. 바(벽타기)를 빼야 할 때의 대안"},
    {"key": "아", "name": "끓어 넘치는 단지", "place": "⑤ 동쪽 화로탑", "rec": True,
     "who": "탑 꼭대기 모래 판의 구리 증류 단지 셋이 차례로 끓어 넘쳐, 거품이 둘레 3 m를 밀어낸다(단지마다 9초에 한 번)",
     "pawn": "조용한 단지 곁을 골라 지나기 — 피하기",
     "tell": "뚜껑이 덜컹이고 주둥이 속 거품이 1.5초 오른다. 밀리면 탑 밖으로 — 나선관 꼭대기에서 약 5초",
     "note": "컨셉의 씨앗 그대로. 단지는 구리(빛나는 유리 없이), 거품 · 김은 코드"},
    {"key": "자", "name": "들썩이는 투구 뚜껑", "place": "⑥ 꼭대기 판", "rec": True,
     "who": "증류기 머리(투구)의 뚜껑이 압력에 들썩이며, 그 밑에서 김의 고리가 판 위 1 ~ 1.5 m 높이로 퍼진다(6초마다)",
     "pawn": "고리가 올 때 다이빙으로 밑으로 빠지기 — 다이빙",
     "tell": "뚜껑이 덜컹이고 판에 그을음 고리가 먼저 보인다. 서서 맞으면 판 밖으로(9 m 아래 목 고리) — 약 6초",
     "note": "밑으로 다이빙은 초상화 회랑의 빈 액자 · 집무실의 두루마리와 동작이 같다 — 여기는 퍼지는 고리"},
    {"key": "차", "name": "도는 부리", "place": "⑥ 다른 안", "rec": False,
     "who": "머리가 천천히 돌아 부리 관이 받는 그릇 셋을 차례로 가리킨다. 부리 위 판은 북쪽을 볼 때만 출구에 닿는다",
     "pawn": "부리 위에 올라 실려 돌기 — 타기",
     "tell": "머리 둘레 톱니가 돈다",
     "note": "금고실의 도는 금화 다리와 닮았다 — 권하지 않는다"},
]

# ---------------------------------------------------------------- svg helpers (after kings_cabinet_ideas.py)
INK = "#3a2a1c"
PAPER = "#faf5ea"
COL = {"orange": "#e07a2e", "red": "#c0392b", "wood": "#b98a5a", "cream": "#f4ecd8", "stone": "#d9d2c3",
       "slate": "#a9b4bd", "nogrip": "#8796a3", "dark": "#4a3a2c", "copper": "#c8794a", "brick": "#b5654a",
       "tan": "#d8c3a0", "white": "#ffffff", "keep": "#2f8a4e", "note": "#6a5f52", "gold": "#e0b84a",
       "violet": "#7b4fc8", "soot": "#3b3633", "steam": "#dfe4e8", "leather": "#8a5a3a", "iron": "#6d6a66",
       "brass": "#b08a3a", "cellar": "#5b4a3c", "foam": "#f3efe2", "sand": "#e3cf9e"}


def esc(s):
    return str(s).replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def wrap(s, n):
    s = re.sub(r"(?<=\d) (?=(m|초|%|명|번|단|칸)(\W|$))", "\u00a0", s)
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
    fill = "#ffffff" if team == "w" else "#262626"
    g.rot(deg, x, y)
    g.poly([(x - 10 * s, y - 3 * s), (x + 4 * s, y - 5 * s), (x + 4 * s, y + 5 * s), (x - 10 * s, y + 3 * s)], fill, INK, 1)
    g.circle(x + 9 * s, y, 4.6 * s, fill, INK, 1)
    g.end()


def falling(g, x, y, team="w", label=None):
    # a pawn tumbling down, with a down arrow under it
    g.rot(150, x, y)
    pawn(g, x, y, 0.9, team)
    g.end()
    g.line(x, y + 8, x, y + 30, COL["red"], 1.6, "4 3", True)
    if label:
        g.text(x + 6, y + 30, label, 9, COL["red"])


def climber(g, x, y, team="w"):
    # a pawn on a wall, arms up, its feet at (x, y)
    fill = "#ffffff" if team == "w" else "#262626"
    g.poly([(x - 4, y), (x + 4, y), (x + 3, y - 11), (x - 3, y - 11)], fill, INK, 1)
    g.circle(x, y - 15, 4.6, fill, INK, 1)
    g.line(x - 3, y - 11, x - 6, y - 22, INK, 1.6)
    g.line(x + 3, y - 11, x + 6, y - 22, INK, 1.6)


def puff(g, x, y, r=10, fill=None, op=0.85):
    fill = fill or "#cbb8ea"
    for dx, dy, k in ((0, 0, 1.0), (-0.8, 0.3, 0.7), (0.8, 0.25, 0.75), (-0.3, -0.6, 0.65), (0.4, -0.55, 0.6)):
        g.circle(x + dx * r, y + dy * r, r * k, fill, "#8f7bb4", 0.8, op)


def steam(g, x, y, w, h, op=0.8):
    g.rect(x, y, w, h, COL["steam"], "#9aa7b0", 0.8, h / 2.0, op, "3 2")


def floor_circle(g, x, y, rx=16, lit=True, soot=False):
    if soot:
        g.ellipse(x, y, rx, rx * 0.28, "#5a5450", COL["soot"], 2.2)
        return
    g.ellipse(x, y, rx, rx * 0.28, "#e9def8" if lit else "#efe9f4", COL["violet"] if lit else "#a99cc0", 2.2 if lit else 1.4)


def hop_arc(g, x1, y1, x2, y2, lift=30):
    mx, my = (x1 + x2) / 2.0, min(y1, y2) - lift
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (x1, y1, mx, my, x2, y2), "none", COL["violet"], 2.0, "2 5", True)


def ruler(g, x, y, px_per_m, metres=5):
    g.line(x, y, x + px_per_m * metres, y, INK, 1.4)
    g.line(x, y - 3, x, y + 3, INK, 1.2)
    g.line(x + px_per_m * metres, y - 3, x + px_per_m * metres, y + 3, INK, 1.2)
    g.text(x + px_per_m * metres + 4, y + 4, "%d m" % metres, 9, COL["note"])


def tag(g, x, y, s, size=9, fill=None, bold=False, anchor="start"):
    g.text(x, y, s, size, fill or COL["note"], bold, anchor)


M = 11.0     # px per metre in the scenes (a pawn is 1.75 m = about 20 px)
SW, SH = 252, 150


def frame(g, x, y, title, w=SW, h=SH):
    g.rect(x, y, w, h, "#fffdf7", "#cdbfa8", 1.0, 6)
    g.text(x + 8, y + 15, title, 10, INK, True)


# ---------------------------------------------------------------- scenes: each draws in a SW x SH box at (x, y)
def pipe_front(g, cx, top, half=33):
    # the stem pipe seen along its length: a round pipe with a flat walk on top (6 m wide)
    g.path("M%.1f,%.1f L%.1f,%.1f A%.1f,%.1f 0 0 1 %.1f,%.1f Z" % (cx - half, top, cx + half, top, half, half * 0.9, cx - half, top),
           COL["copper"], INK, 1.3)
    g.line(cx - half, top, cx + half, top, COL["orange"], 3)


def bellows(g, x, y, full):
    # a leather bellows on the east side, nozzle pointing west at (x, y); full = blown up
    h = 30 if full else 12
    g.poly([(x, y - 4), (x + 16, y - h / 2 - 2), (x + 46, y - h / 2 - 4), (x + 46, y + h / 2 + 4), (x + 16, y + h / 2 + 2), (x, y + 4)],
           COL["leather"], INK, 1.2)
    for k in range(3):
        xx = x + 20 + k * 8
        g.line(xx, y - h / 2 - 2, xx, y + h / 2 + 2, "#5e3c26", 0.8)
    g.line(x + 46, y - h / 2 - 4, x + 58, y - 30, INK, 1.6)          # the rod to the cam
    g.circle(x + 60, y - 36, 7, COL["iron"], INK, 1.0)               # the cam on the ceiling shaft
    g.circle(x + 62, y - 38, 2, INK, INK, 0.5)


def s_bellows1(g, x, y):
    frame(g, x, y, "1  풀무가 부푼다 (예고 1초)")
    cx, top = x + 92, y + 96
    pipe_front(g, cx, top)
    for px in (cx + 12, cx - 20):
        g.rect(px - 2, y + 28, 4, top - y - 28, COL["iron"], INK, 0.8)   # the hanger posts
    bellows(g, cx + 40, top - 14, True)
    pawn(g, cx - 4, top, 1.0, "w")
    pawn(g, cx - 26, top, 1.0, "b")
    tag(g, cx + 18, top - 52, "먼지", 9, COL["red"])
    for k in range(4):
        g.circle(cx + 20 + k * 6, top - 3 - (k % 2) * 3, 1.5, "#c9b79a", "none", 0)
    tag(g, x + 8, y + 140, "쇠 기둥 뒤(한두 명)에 숨는다 · 앞을 보며 기다린다", 9)
    ruler(g, x + 186, y + 126, M, 5)


def s_bellows2(g, x, y):
    frame(g, x, y, "2  바람 — 기둥 밖이면 관 밖으로")
    cx, top = x + 92, y + 96
    pipe_front(g, cx, top)
    g.rect(cx + 10, y + 28, 4, top - y - 28, COL["iron"], INK, 0.8)
    bellows(g, cx + 40, top - 14, False)
    pawn(g, cx + 4, top, 1.0, "b")                  # behind the post: kept
    for k in range(3):
        g.line(cx + 36, top - 22 + k * 7, cx - 40, top - 22 + k * 7, "#8aa0b0", 1.4, "6 4", True)
    falling(g, cx - 52, top + 4, "w")
    tag(g, x + 8, y + 32, "맞으면 4 m 밀려 저장고로 → 입구 약 5초", 9, COL["red"])
    tag(g, x + 8, y + 140, "바람 4초마다 1초 · 맞으면 서쪽으로 4 m", 9)


def bridge_side(g, x0, x1, top, gaps=()):
    # the copper pipe bridge seen from the side, sleeves at the joints; gaps = [(x, width_px)]
    cuts = sorted(gaps)
    xs = [x0]
    for gx, gw in cuts:
        xs += [gx - gw / 2.0, gx + gw / 2.0]
    xs.append(x1)
    for a, b in zip(xs[::2], xs[1::2]):
        g.rect(a, top, b - a, 14, COL["copper"], INK, 1.1, 3)
        g.line(a, top, b, top, COL["orange"], 3)
    for gx, gw in cuts:
        g.rect(gx - gw / 2.0 - 6, top - 2, 6, 18, COL["brass"], INK, 0.9)
        g.rect(gx + gw / 2.0, top - 2, 6, 18, COL["brass"], INK, 0.9)


def s_joint1(g, x, y):
    frame(g, x, y, "1  마디가 벌어진다 → 뛰어넘는다")
    top = y + 92
    gw = 1.5 * M
    bridge_side(g, x + 10, x + 242, top, [(x + 92, gw), (x + 172, 4)])
    g.rect(x + 92 - gw / 2.0, top + 16, gw, 30, COL["cellar"], "none", 0, 0, 0.6)
    tag(g, x + 74, top + 58, "틈 1.5 m · 1.2초", 9, COL["red"])
    for k in range(3):
        g.circle(x + 86 + k * 5, top + 22 + k * 7, 1.4, COL["soot"], "none", 0)
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (x + 62, top, x + 92, top - 36, x + 124, top), "none", INK, 1.2, "3 3", True)
    diver(g, x + 94, top - 26, 0.95, "w", 0)
    pawn(g, x + 40, top, 1.0, "b")
    # the piston rods under the bridge
    for px in (x + 60, x + 140, x + 210):
        g.line(px, top + 14, px - 18, top + 44, COL["iron"], 2.0)
    g.line(x + 20, top + 44, x + 236, top + 44, COL["iron"], 3)
    tag(g, x + 150, top + 58, "피스톤 막대 · 캠 축", 9)
    ruler(g, x + 186, y + 30, M, 5)


def s_joint2(g, x, y):
    frame(g, x, y, "2  늦으면 틈으로 저장고")
    top = y + 92
    bridge_side(g, x + 10, x + 242, top, [(x + 130, 1.5 * M)])
    g.rect(x + 130 - 0.75 * M, top + 16, 1.5 * M, 30, COL["cellar"], "none", 0, 0, 0.6)
    falling(g, x + 130, top + 4, "w")
    tag(g, x + 140, y + 62, "다리 앞 체크포인트 약 5초", 9, COL["red"])
    pawn(g, x + 70, top, 1.0, "b")
    tag(g, x + 8, y + 140, "다섯 마디가 물결처럼 · 다음 마디는 0.6초 뒤", 9)


def sieve(g, x, top, w, shift=0, tilt=0):
    g.rot(tilt, x + w / 2.0, top)
    g.rect(x + shift, top - 4, w, 8, COL["tan"], INK, 1.1)
    for k in range(1, int(w / 8)):
        g.line(x + shift + k * 8, top - 4, x + shift + k * 8, top + 4, "#9c8560", 0.6)
    g.end()


def s_sieve1(g, x, y):
    frame(g, x, y, "1  흔들린다 — 한가운데서 버티기")
    top = y + 96
    g.rect(x + 30, top + 4, 190, 12, COL["copper"], INK, 1.0, 3)
    sieve(g, x + 40, top, 170, 10, -4)
    g.circle(x + 228, top + 30, 9, COL["iron"], INK, 1.0)
    g.circle(x + 232, top + 27, 2.5, INK, INK, 0.5)
    g.line(x + 232, top + 27, x + 212, top + 2, COL["iron"], 2.0)
    tag(g, x + 168, top + 44, "편심 바퀴", 9)
    pawn(g, x + 125, top - 6, 1.0, "w")
    falling(g, x + 34, top + 4, "b", "약 5초")
    for k in range(4):
        g.circle(x + 206 + k * 4, top - 10 - k * 3, 1.3, "#b9a37a", "none", 0)


def s_sieve2(g, x, y):
    frame(g, x, y, "2  1초 멈춤 — 달린다")
    top = y + 96
    g.rect(x + 30, top + 4, 190, 12, COL["copper"], INK, 1.0, 3)
    sieve(g, x + 40, top, 170, 0, 0)
    pawn(g, x + 90, top - 4, 1.0, "w")
    g.line(x + 104, top - 12, x + 150, top - 12, INK, 1.2, None, True)
    tag(g, x + 8, y + 140, "2초 흔들고 1초 멈춤", 9)


def gauge(g, x, y, r, frac):
    g.circle(x, y, r, "#fffaf0", INK, 1.2)
    g.path("M%.1f,%.1f A%.1f,%.1f 0 0 1 %.1f,%.1f" % (x + r * 0.7, y - r * 0.7, r * 0.95, r * 0.95, x + r * 0.95, y), "none", COL["red"], 3)
    a = math.radians(-200 + 220 * frac)
    g.line(x, y, x + r * 0.8 * math.cos(a), y + r * 0.8 * math.sin(a), INK, 1.6)


def valve_wheel(g, x, y, r=9, fill=None):
    g.circle(x, y, r, "none", fill or COL["iron"], 2.4)
    g.line(x - r, y, x + r, y, fill or COL["iron"], 1.6)
    g.line(x, y - r, x, y + r, fill or COL["iron"], 1.6)


def tower_top(g, x0, x1, top, h=22):
    g.rect(x0, top, x1 - x0, h, COL["brick"], INK, 1.2)
    g.line(x0, top, x1, top, COL["orange"], 3)


def s_beat1(g, x, y):
    frame(g, x, y, "1  원에 들어서 바늘을 기다린다")
    top = y + 108
    tower_top(g, x + 10, x + 150, top)
    floor_circle(g, x + 98, top, 22)
    pawn(g, x + 86, top, 1.0, "w")
    pawn(g, x + 104, top, 1.0, "b")
    pawn(g, x + 128, top + 1, 1.0, "w", True)
    tag(g, x + 140, top - 22, "밀리면 8초 뒤", 9, COL["red"])
    g.rect(x + 30, top - 52, 4, 52, COL["iron"], INK, 0.8)
    gauge(g, x + 32, top - 62, 12, 0.75)
    valve_wheel(g, x + 32, top - 34, 8)
    tag(g, x + 12, top - 80, "밸브판 · 압력계", 9)
    g.line(x + 98, top + 4, x + 98, top + 14, COL["copper"], 5)
    g.line(x + 98, top + 14, x + 240, top + 14, COL["copper"], 5)
    tag(g, x + 176, top + 8, "관 → 목 고리", 9)
    floor_circle(g, x + 222, top - 46, 14, True)
    g.rect(x + 196, top - 44, 46, 8, COL["wood"], INK, 0.8)
    puff(g, x + 222, top - 56, 7, "#e3d9f1", 0.7)
    tag(g, x + 168, top - 64, "나올 원에 연기 먼저", 9)


def s_beat2(g, x, y):
    frame(g, x, y, "2  '펑' — 원 안의 모두가 같이 간다")
    top = y + 108
    tower_top(g, x + 10, x + 150, top)
    floor_circle(g, x + 98, top, 22, False)
    puff(g, x + 98, top - 16, 12)
    g.rect(x + 30, top - 52, 4, 52, COL["iron"], INK, 0.8)
    gauge(g, x + 32, top - 62, 12, 1.0)
    valve_wheel(g, x + 32, top - 34, 8)
    g.rect(x + 176, top - 44, 66, 8, COL["wood"], INK, 0.8)
    floor_circle(g, x + 210, top - 46, 14, True)
    puff(g, x + 210, top - 58, 9)
    pawn(g, x + 202, top - 46, 0.9, "w")
    pawn(g, x + 218, top - 46, 0.9, "b")
    hop_arc(g, x + 110, top - 26, x + 196, top - 64, 26)
    tag(g, x + 8, y + 144, "8초마다 · 걷던 방향 그대로 나온다", 9)


def hopper_scene(g, x, y, open_at):
    top = y + 104
    tower_top(g, x + 10, x + 242, top)
    g.line(x + 14, y + 34, x + 238, y + 34, COL["iron"], 3)
    hx = x + open_at
    g.poly([(hx - 16, y + 38), (hx + 16, y + 38), (hx + 6, y + 62), (hx - 6, y + 62)], COL["iron"], INK, 1.1)
    for k in range(3):
        xx = x + 60 + k * 70
        if abs(xx - hx) < 10:
            g.rect(xx - 11, top - 1, 22, 6, "#2b2220", INK, 1.0)
            g.line(xx - 11, top, xx - 18, top - 14, COL["iron"], 3)
            for j in range(4):
                g.circle(xx - 3 + j * 2, y + 70 + j * 7, 2, "#222", "none", 0)
            g.rect(xx - 10, top + 4, 20, 8, COL["orange"], "none", 0, 0, 0.55, "2 2")
        else:
            g.rect(xx - 11, top - 3, 22, 4, COL["iron"], INK, 0.8)


def s_hopper1(g, x, y):
    frame(g, x, y, "1  호퍼가 멈춘 곳의 화구가 열린다")
    hopper_scene(g, x, y, 130)
    pawn(g, x + 80, y + 104, 1.0, "w")
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (x + 100, y + 104, x + 130, y + 70, x + 160, y + 104), "none", INK, 1.2, "3 3", True)
    tag(g, x + 8, y + 144, "레일 위 호퍼 · 불빛은 코드", 9)


def s_hopper2(g, x, y):
    frame(g, x, y, "2  빠지면 탑 앞에서 다시")
    hopper_scene(g, x, y, 60)
    falling(g, x + 60, y + 110, "b", "약 5초")
    pawn(g, x + 150, y + 104, 1.0, "w")


def coil_tower(g, x, base, top, pulse_at=None):
    # the east athanor with the copper worm wound round it; base = the bridge (8.8 m), top = 13.2 m
    g.rect(x, top, 70, base - top + 10, COL["brick"], INK, 1.2)
    g.line(x - 6, top, x + 76, top, COL["orange"], 3)
    n = 6
    for k in range(n):
        yy = base - 4 - k * (base - top - 6) / (n - 1)
        g.line(x - 3, yy + 4, x + 73, yy - 4, COL["orange"], 4)
    if pulse_at is not None:
        g.ellipse(x + 35, pulse_at, 14, 7, "#f2a36a", COL["red"], 1.6)
        steam(g, x + 50, pulse_at - 12, 26, 8, 0.75)


def beam_pump(g, x, base, down):
    g.rect(x - 3, base - 26, 6, 26, COL["wood"], INK, 0.8)
    a = 10 if down else -10
    g.rot(a, x, base - 26)
    g.rect(x - 26, base - 29, 52, 6, COL["wood"], INK, 1.0)
    g.end()


def s_coil1(g, x, y):
    frame(g, x, y, "1  덩어리가 지나간 뒤 오른다")
    base, top = y + 120, y + 120 - COIL * M
    g.rect(x + 8, base, 150, 10, COL["copper"], INK, 1.0, 3)
    g.line(x + 8, base, x + 158, base, COL["orange"], 3)
    coil_tower(g, x + 150, base, top, top + 8)
    beam_pump(g, x + 60, base, True)
    tag(g, x + 30, base - 42, "들보 펌프", 9)
    climber(g, x + 170, base - 10, "w")
    pawn(g, x + 120, base, 1.0, "b")
    tag(g, x + 8, y + 144, "4.5초마다 한 덩어리 · 초당 2 m로 오른다", 9)
    g.line(x + 236, base, x + 236, top, INK, 1.0)
    tag(g, x + 238, (base + top) / 2.0 + 4, "4.4", 9)


def s_coil2(g, x, y):
    frame(g, x, y, "2  맞으면 손이 풀려 다리로")
    base, top = y + 120, y + 120 - COIL * M
    g.rect(x + 8, base, 150, 10, COL["copper"], INK, 1.0, 3)
    g.line(x + 8, base, x + 158, base, COL["orange"], 3)
    coil_tower(g, x + 150, base, top, base - 24)
    beam_pump(g, x + 60, base, False)
    g.rot(160, x + 168, base - 30)
    pawn(g, x + 168, base - 30, 0.9, "w")
    g.end()
    g.line(x + 160, base - 22, x + 150, base - 4, COL["red"], 1.6, "4 3", True)
    tag(g, x + 50, base - 50, "다리로 4.4 m — 약 4초", 9, COL["red"])


def s_tongs1(g, x, y):
    frame(g, x, y, "1  집게가 도가니를 내린다")
    base = y + 120
    g.rect(x + 8, base, 140, 10, COL["copper"], INK, 1.0, 3)
    g.rect(x + 170, base - 48, 70, 70, COL["brick"], INK, 1.2)
    g.line(x + 12, y + 30, x + 240, y + 30, COL["iron"], 3)
    g.line(x + 90, y + 32, x + 90, base - 40, COL["iron"], 2)
    g.path("M%.1f,%.1f L%.1f,%.1f M%.1f,%.1f L%.1f,%.1f" % (x + 90, base - 40, x + 74, base - 24, x + 90, base - 40, x + 106, base - 24), "none", COL["iron"], 2.4)
    g.path("M%.1f,%.1f L%.1f,%.1f L%.1f,%.1f L%.1f,%.1f Z" % (x + 72, base - 26, x + 108, base - 26, x + 102, base, x + 78, base), "#8c8478", INK, 1.2)
    g.ellipse(x + 90, base + 4, 26, 4, "#b8aa94", "none", 0, 0.6)
    pawn(g, x + 50, base, 1.0, "w")
    tag(g, x + 8, y + 144, "그림자가 먼저 진다 · 왕복 12초", 9)


def s_tongs2(g, x, y):
    frame(g, x, y, "2  타고 탑 꼭대기로")
    base = y + 120
    g.rect(x + 8, base, 140, 10, COL["copper"], INK, 1.0, 3)
    g.rect(x + 170, base - 48, 70, 70, COL["brick"], INK, 1.2)
    g.line(x + 12, y + 30, x + 240, y + 30, COL["iron"], 3)
    g.line(x + 180, y + 32, x + 180, base - 92, COL["iron"], 2)
    g.path("M%.1f,%.1f L%.1f,%.1f L%.1f,%.1f L%.1f,%.1f Z" % (x + 162, base - 90, x + 198, base - 90, x + 192, base - 64, x + 168, base - 64), "#8c8478", INK, 1.2)
    pawn(g, x + 180, base - 80, 0.9, "w")
    g.line(x + 120, base - 10, x + 170, base - 66, INK, 1.2, "3 3", True)


def still_pot(g, x, base, boiling=0):
    # a copper pot still (onion body and a spout) on the sand, its foot at (x, base)
    g.ellipse(x, base - 14, 16, 14, COL["copper"], INK, 1.2)
    g.rect(x - 4, base - 36, 8, 10, COL["copper"], INK, 1.0)
    g.rect(x - 7, base - 39, 14, 4, COL["brass"], INK, 0.9)
    if boiling == 1:
        g.line(x - 8, base - 43, x - 4, base - 46, INK, 1.0)
        g.line(x + 8, base - 43, x + 4, base - 46, INK, 1.0)
        g.rect(x - 3, base - 34, 6, 6, COL["foam"], INK, 0.6, 2)
    if boiling == 2:
        for k, (dx, r) in enumerate(((-18, 11), (0, 14), (18, 11), (-30, 8), (30, 8))):
            g.circle(x + dx, base - 34 + abs(dx) * 0.5, r, COL["foam"], "#bcb39b", 0.9)


def s_pot1(g, x, y):
    frame(g, x, y, "1  뚜껑이 덜컹 — 곧 넘친다")
    base = y + 118
    tower_top(g, x + 10, x + 242, base, 12)
    g.rect(x + 20, base - 4, 212, 4, COL["sand"], "none", 0)
    still_pot(g, x + 60, base - 4, 0)
    still_pot(g, x + 130, base - 4, 1)
    still_pot(g, x + 200, base - 4, 0)
    pawn(g, x + 96, base - 4, 1.0, "w")
    pawn(g, x + 164, base - 4, 1.0, "b")
    tag(g, x + 104, base - 56, "거품이 오른다 1.5초", 9, COL["red"])
    tag(g, x + 8, y + 144, "구리 단지 셋 · 9초에 한 번씩 차례로 · 김은 코드", 9)


def s_pot2(g, x, y):
    frame(g, x, y, "2  넘친 거품이 둘레 3 m를 민다")
    base = y + 118
    tower_top(g, x + 10, x + 242, base, 12)
    g.rect(x + 20, base - 4, 212, 4, COL["sand"], "none", 0)
    still_pot(g, x + 60, base - 4, 0)
    still_pot(g, x + 130, base - 4, 2)
    still_pot(g, x + 200, base - 4, 0)
    pawn(g, x + 82, base - 4, 1.0, "w")
    g.line(x + 154, base - 20, x + 196, base - 30, INK, 1.2, None, True)
    falling(g, x + 238, base - 28, "b", "")
    tag(g, x + 176, base - 56, "탑 밖 → 약 5초", 9, COL["red"])


def head(g, cx, deck, lift):
    # the still's head (the helmet) above the top deck; lift = how far the lid stands up
    g.rect(cx - 40, deck, 80, 14, COL["copper"], INK, 1.2)                            # the neck and head below the deck line
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f Z" % (cx - 34, deck - lift, cx, deck - 70 - lift, cx + 34, deck - lift), COL["copper"], INK, 1.2)
    g.rect(cx - 36, deck - lift - 3, 72, 5, COL["brass"], INK, 0.9)
    g.line(cx + 26, deck - 40 - lift * 0.5, cx + 110, deck - 54, COL["copper"], 6)     # the beak
    tag(g, cx + 70, deck - 60, "부리 관", 9)


def s_lid1(g, x, y):
    frame(g, x, y, "1  뚜껑이 덜컹 · 그을음 고리")
    deck = y + 116
    g.rect(x + 8, deck, 236, 8, COL["cream"], INK, 1.0)
    head(g, x + 126, deck, 2)
    g.line(x + 82, deck - 76, x + 88, deck - 82, INK, 1)
    g.line(x + 170, deck - 76, x + 164, deck - 82, INK, 1)
    g.ellipse(x + 46, deck + 1, 16, 2.5, COL["soot"], "none", 0, 0.6)
    g.ellipse(x + 206, deck + 1, 16, 2.5, COL["soot"], "none", 0, 0.6)
    pawn(g, x + 40, deck, 1.0, "w")
    pawn(g, x + 212, deck, 1.0, "b")
    tag(g, x + 8, y + 144, "판 17.6 m · 아래 9 m에 목 고리 · 6초마다", 9)


def s_lid2(g, x, y):
    frame(g, x, y, "2  김의 고리 — 다이빙으로 밑으로")
    deck = y + 116
    g.rect(x + 8, deck, 236, 8, COL["cream"], INK, 1.0)
    head(g, x + 126, deck, 10)
    steam(g, x + 8, deck - 1.5 * M - 2, 78, 0.5 * M + 2)
    steam(g, x + 166, deck - 1.5 * M - 2, 78, 0.5 * M + 2)
    diver(g, x + 52, deck - 6, 0.95, "w", 0)
    g.rot(-70, x + 210, deck - 10)
    pawn(g, x + 210, deck - 10, 0.9, "b")
    g.end()
    g.line(x + 222, deck - 12, x + 246, deck + 8, COL["red"], 1.6, "4 3", True)
    tag(g, x + 186, deck - 30, "판 밖 → 약 6초", 9, COL["red"])
    tag(g, x + 10, deck - 1.5 * M - 8, "1 ~ 1.5 m 높이", 9)


def s_beak1(g, x, y):
    frame(g, x, y, "1  위에서 본 머리 — 부리가 돈다")
    cx, cy = x + 100, y + 84
    g.circle(cx, cy, 22, COL["copper"], INK, 1.2)
    for k in range(12):
        a = math.radians(k * 30)
        g.line(cx + 22 * math.cos(a), cy + 22 * math.sin(a), cx + 26 * math.cos(a), cy + 26 * math.sin(a), INK, 2)
    for a, lab in ((-90, "받는 플라스크"), (-10, "그릇"), (170, "그릇")):
        r = math.radians(a)
        g.circle(cx + 90 * math.cos(r), cy + 52 * math.sin(r), 9, COL["gold"] if lab == "받는 플라스크" else COL["tan"], INK, 1)
    g.line(cx, cy, cx + 80 * math.cos(math.radians(-40)), cy + 48 * math.sin(math.radians(-40)), COL["copper"], 7)
    g.path("M%.1f,%.1f A60,40 0 0 0 %.1f,%.1f" % (cx + 70, cy - 12, cx + 30, cy - 44), "none", INK, 1.2, None, True)
    tag(g, x + 8, y + 144, "금고실의 도는 금화 다리와 닮았다", 9, COL["red"])


def s_beak2(g, x, y):
    frame(g, x, y, "2  부리에 올라 실려 돈다")
    deck = y + 110
    g.rect(x + 8, deck, 100, 8, COL["cream"], INK, 1.0)
    g.line(x + 60, deck - 6, x + 236, deck - 6, COL["copper"], 8)
    pawn(g, x + 150, deck - 10, 1.0, "w")
    tag(g, x + 8, y + 144, "북쪽을 볼 때만 출구 쪽에 닿는다", 9)


SCENES = {"가": (s_bellows1, s_bellows2), "나": (s_joint1, s_joint2), "다": (s_sieve1, s_sieve2), "라": (s_beat1, s_beat2),
          "마": (s_hopper1, s_hopper2), "바": (s_coil1, s_coil2), "사": (s_tongs1, s_tongs2), "아": (s_pot1, s_pot2),
          "자": (s_lid1, s_lid2), "차": (s_beak1, s_beak2)}


# ---------------------------------------------------------------- the small plan of option A with the recommended set
def mini_plan(g, x, y, size):
    way, beats, hops = OPT["way"], OPT["beats"], set(OPT["hops"])
    k = size / 84.0
    cx, cz = 0.0, 40.0
    P = lambda p: (x + size / 2.0 + (p[0] - cx) * k, y + size / 2.0 - (p[2] - cz) * k)
    g.circle(x + size / 2.0, y + size / 2.0, 40 * k, "#efe6d4", "#8a6a48", 2.4)
    for t in OPT["things"]:
        if "circle" in t and t.get("fill") in ("copper", "brick"):
            cxp, czp, r = t["circle"]
            px, py = P([cxp, 0, czp])
            g.circle(px, py, r * k, COL["copper"] if t["fill"] == "copper" else COL["brick"], INK, 0.8, 0.85)
    bands = ((4.5, "#b0332a"), (8.9, "#e07a2e"), (13.3, "#2f6fb0"), (99, "#6a43a8"))
    for i, (a, b) in enumerate(zip(way, way[1:])):
        col = next(c for h, c in bands if max(a[1], b[1]) <= h)
        (x1, y1), (x2, y2) = P(a), P(b)
        if i in hops:
            g.line(x1, y1, x2, y2, COL["violet"], 2.4, "2 5")
        else:
            g.line(x1, y1, x2, y2, col, 3.2)
    rec = {"①": "가", "②": "나", "③": "라", "④": "바", "⑤": "아", "⑥": "자", "⑦": "고르기"}
    for n, (i, name) in enumerate(beats):
        px, py = P(way[i])
        num = "①②③④⑤⑥⑦"[n]
        g.circle(px, py, 10, "#ffffff", "#8a1f1a", 1.6)
        g.text(px, py + 4, str(n + 1), 11, "#8a1f1a", True, "middle")
        g.text(px + 12, py - 8, rec[num], 11, INK, True)
    ex = P(way[-1])
    g.text(ex[0], ex[1] - 6, "출구", 10, INK, True, "middle")
    en = P(way[0])
    g.text(en[0], en[1] + 16, "입구", 10, INK, True, "middle")
    ruler(g, x + 6, y + size - 6, k, 10)


def ideas_sheet():
    W, H = 1340, 2350
    g = Svg(W, H)
    g.text(28, 40, "2-7 왕실 연금술실 — 장치 아이디어 열 가지 (구조 A 바퀴살 위)", 24, INK, True)
    g.lines(28, 64, "정지 그림이고 손으로 잡은 대강이다 — 아무도 달려 보지 않았다. 기물 · 사람 없이 부품이 보이는 기계만 움직인다. "
            "불 · 빛 · 김 · 연기는 코드가 더하고 모델에 넣지 않는다. 색: 주황 = 잡거나 딛는 면, 보라 = 순간이동(원 → 짝 원), 빨강 = 실패와 그 값. "
            "흰 폰 · 검은 폰 = 두 팀. 폰의 키 1.75 m.", 128, 12, COL["note"])
    # the plan and the table of places
    mini_plan(g, 28, 104, 330)
    tx = 390
    g.text(tx, 122, "비트 자리와 아이디어 (굵게 = 권하는 짝)", 15, INK, True)
    rows = [("①", "솥으로 가는 관 (0 → 4.4 m, 폭 6 m)", "가 풀무 바람", ""),
            ("②", "서쪽 관 다리 (4.4 m)", "나 미끄러지는 관 마디", "다 흔드는 체 판"),
            ("③", "서쪽 화로탑 → 첫 순간이동", "라 박자 원과 밸브판", "마 석탄 호퍼와 화구 뚜껑"),
            ("④", "동쪽 관 다리 (8.8 m) → 탑 몸통 4.4 m", "바 냉각 나선관 오르기", "사 도가니 집게"),
            ("⑤", "동쪽 화로탑 (13.2 m) → 순간이동", "아 끓어 넘치는 단지", "마 석탄 호퍼와 화구 뚜껑"),
            ("⑥", "꼭대기 판 (17.6 m)", "자 들썩이는 투구 뚜껑", "차 도는 부리"),
            ("⑦", "부리 끝 → 냉각 통 → 받는 플라스크", "따라붙는 구간 A 갈래 관의 원", "B 밸브 손잡이 여섯")]
    yy = 150
    for key, place, rec, alt in rows:
        g.rect(tx, yy - 16, 920, 26, "#fffdf7" if key not in "②④⑥" else "#f6efe0", "none", 0)
        g.text(tx + 6, yy + 2, key, 13, "#8a1f1a", True)
        g.text(tx + 30, yy + 2, place, 12, INK)
        g.text(tx + 380, yy + 2, rec, 12, INK, True)
        g.text(tx + 640, yy + 2, alt, 12, COL["note"])
        yy += 28
    yy += 10
    acts = "주된 동작: 엄폐하며 달리기 → 점프 → 같이 타기(첫 순간이동) → 벽타기 → 피하기 → 다이빙 → 고르기 — 비트마다 바뀌고 일곱이 다 다르다."
    yy = g.lines(tx, yy, acts, 74, 12, INK)
    yy = g.lines(tx, yy + 4, "모든 순간이동의 규칙 하나: 나오는 원 위에 서 있던 사람은 '펑'에 밀려난다 — 나오는 자리를 막고 서는 문지기가 없다(컨셉의 씨앗).", 74, 12, INK)
    yy = g.lines(tx, yy + 4, "④는 구조에서 바뀐다: 동쪽 관 다리가 8.8 m로 평평해지고, 탑 몸통의 냉각관을 손으로 4.4 m 오른다(1절의 '손으로 오르는 곳 없음'을 푼다). "
                 "쉬운 길에서는 다리 끝이 들려 지금의 비탈(8.7°)이 된다.", 74, 12, INK)
    yy = g.lines(tx, yy + 4, "⑦은 순간이동 한 번(19.5 m)을 둘로 나눈다: 부리 끝 판 → 부리 관의 냉각 통 꼭대기 → 받는 플라스크(각 약 10 m).", 74, 12, INK)
    yy = g.lines(tx, yy + 4, "시간 손계산(권하는 짝): 보통 한 명 약 %.0f초, 열두 명 ×%.2f → 약 %.0f초. 흐름 모델(열두 명)의 가운데 사람 %.0f초." %
                 (SOLO, CROWD, SOLO * CROWD, FLOW[(12, True)]["time"]), 74, 12, INK, True)
    # the ten ideas, two columns
    top0 = 572
    pw, ph = 650, 345
    for n, idea in enumerate(IDEAS):
        col, row = n % 2, n // 2
        x, y = 20 + col * (pw + 20), top0 + row * (ph + 6)
        g.rect(x, y, pw, ph, "#fffaf0" if idea["rec"] else "#f7f3ec", "#b8a68a" if idea["rec"] else "#d8ccb8", 1.6 if idea["rec"] else 1.0, 8)
        g.text(x + 12, y + 24, "%s. %s" % (idea["key"], idea["name"]), 16, INK, True)
        g.text(x + 12 + 16 * (len(idea["name"]) + 3), y + 24, idea["place"] + (" · 권함" if idea["rec"] else ""), 12, "#8a1f1a" if idea["rec"] else COL["note"], idea["rec"])
        a, b = SCENES[idea["key"]]
        a(g, x + 12, y + 34)
        b(g, x + 12 + SW + 10, y + 34)
        ty = y + 34 + SH + 18
        for lab, key in (("누가 · 무엇이", "who"), ("폰이 하는 것", "pawn"), ("예고 · 실패", "tell"), ("걸리는 점", "note")):
            g.text(x + 12, ty, lab, 11, "#8a1f1a" if key == "note" else COL["keep"], True)
            ty = g.lines(x + 96, ty, idea[key], 50, 11, INK, False, 15) + 2
    g.text(28, H - 18, "숫자: ArtSource/PawnRush/RoyalAlchemyLab/alchemy_ideas.py (길은 alchemy_options.json의 안 A) · 그림은 설계 숫자로 그린 것이고 게임을 찍은 것이 아니다.", 11, COL["note"])
    g.save(OUT_IDEAS)
    return g


# ---------------------------------------------------------------- the catch-up sheet
def beak_end(g, x, y, n, soot=(), step=None, label="부리 끝 판 17.6 m"):
    deck = y + 112
    g.rect(x + 8, deck, 236, 8, COL["cream"], INK, 1.0)
    g.rect(x + 20, y + 24, 210, 18, "#3a3030", INK, 1.0, 9)                       # the dark hood under the head
    tag(g, x + 30, y + 37, "투구 밑 그늘 — 관이 엉켜 안 보인다", 9, "#efe6d4")
    xs = [x + 40 + k * (180 / max(1, n - 1)) for k in range(n)]
    for k, cx in enumerate(xs):
        g.path("M%.1f,%.1f C%.1f,%.1f %.1f,%.1f %.1f,%.1f" % (cx, deck, cx, deck - 40, x + 60 + ((k * 53) % 170), y + 70, x + 60 + ((k * 71) % 160), y + 42),
               "none", COL["copper"], 4)
        floor_circle(g, cx, deck, 15, k not in soot, k in soot)
    tag(g, x + 8, y + 144, label, 9)
    return xs, deck


def s_ca1(g, x, y):
    frame(g, x, y, "① 고른다 — 원 넷, 하나만 냉각 통으로")
    xs, deck = beak_end(g, x, y, 4)
    pawn(g, xs[1], deck, 0.95, "w")
    pawn(g, xs[1] + 10, deck - 1, 0.9, "b")
    pawn(g, x + 228, deck, 0.95, "b")
    pawn(g, x + 214, deck, 0.95, "w")
    tag(g, xs[1] - 30, deck - 26, "밀어 넣기", 9, COL["red"])


def s_ca2(g, x, y):
    frame(g, x, y, "② 틀리면 — 벽의 토출구에서 튀어나와 저장고로")
    g.rect(x + 196, y + 24, 46, 118, COL["stone"], INK, 1.0)
    g.rect(x + 186, y + 52, 14, 12, COL["copper"], INK, 1.0)
    puff(g, x + 176, y + 58, 8, "#8a8480", 0.9)
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (x + 176, y + 60, x + 120, y + 64, x + 96, y + 112), "none", COL["red"], 1.6, "4 3", True)
    g.rot(130, x + 140, y + 70)
    pawn(g, x + 140, y + 70, 0.9, "w")
    g.end()
    for k in range(4):
        g.ellipse(x + 40 + k * 34, y + 126, 15, 10, COL["wood"], INK, 1.0)
        g.line(x + 26 + k * 34, y + 126, x + 54 + k * 34, y + 126, "#6b4a2a", 1.0)
    tag(g, x + 10, y + 108, "저장고 −9 m(통 더미)", 9)
    tag(g, x + 8, y + 144, "모두가 본다 · 고르던 자리에서 다시 약 %.0f초" % WRONG_A, 9, COL["red"])


def s_ca3(g, x, y):
    frame(g, x, y, "③ 남는 것 — 그을린 원 · 다음 자리에 선 사람")
    xs, deck = beak_end(g, x, y, 4, soot=(1,), label="그을린 테 · 회색 연기 — 그 판 내내")
    puff(g, xs[1], deck - 10, 6, "#8a8480", 0.8)
    pawn(g, xs[2], deck, 0.95, "b")
    tag(g, xs[2] - 18, deck - 26, "다음 차례", 9)


def s_cb1(g, x, y):
    frame(g, x, y, "① 고른다 — 바퀴 여섯, 하나만 부리 원을 연다")
    deck = y + 116
    g.rect(x + 8, deck, 236, 8, COL["cream"], INK, 1.0)
    g.rect(x + 20, y + 40, 212, 46, "#6b5d4c", INK, 1.2, 4)
    for k in range(6):
        valve_wheel(g, x + 40 + k * 34, y + 62, 10, COL["brass"])
        g.rect(x + 36 + k * 34, y + 86, 8, 8, "#3b3633", INK, 0.6)
    pawn(g, x + 108, deck, 0.95, "w")
    pawn(g, x + 132, deck, 0.95, "b")
    tag(g, x + 8, y + 144, "돌리는 데 %.1f초 · 맞으면 부리 원이 %.0f초 켜진다" % (TURN_B, OPEN_B), 9)


def s_cb2(g, x, y):
    frame(g, x, y, "② 틀리면 — 그 바퀴 밑에서 김이 뿜는다")
    deck = y + 116
    g.rect(x + 8, deck, 236, 8, COL["cream"], INK, 1.0)
    g.rect(x + 20, y + 40, 212, 46, "#6b5d4c", INK, 1.2, 4)
    for k in range(6):
        valve_wheel(g, x + 40 + k * 34, y + 62, 10, COL["brass"])
    steam(g, x + 70, y + 92, 34, 22)
    g.rot(-60, x + 100, deck - 14)
    pawn(g, x + 100, deck - 14, 0.9, "w")
    g.end()
    g.line(x + 112, deck - 20, x + 150, deck + 20, COL["red"], 1.6, "4 3", True)
    tag(g, x + 156, deck + 22, "판 밖 → 약 %.0f초" % WRONG_B, 9, COL["red"])


def s_cb3(g, x, y):
    frame(g, x, y, "③ 남는 것 — 그을린 바퀴의 '고장' 꼬리표")
    deck = y + 116
    g.rect(x + 8, deck, 236, 8, COL["cream"], INK, 1.0)
    g.rect(x + 20, y + 40, 212, 46, "#6b5d4c", INK, 1.2, 4)
    for k in range(6):
        valve_wheel(g, x + 40 + k * 34, y + 62, 10, COL["soot"] if k == 1 else (COL["gold"] if k == 4 else COL["brass"]))
    g.rect(x + 66, y + 74, 16, 9, COL["brass"], INK, 0.6)
    tag(g, x + 8, y + 144, "틀린 바퀴는 돌지 않고, 맞은 바퀴엔 금빛 테", 9)


def catchup_sheet():
    W, H = 1340, 720
    g = Svg(W, H)
    g.text(28, 40, "2-7 왕실 연금술실 — 따라붙는 구간 후보 둘 (⑦ 부리 끝, 출구 앞)", 24, INK, True)
    g.lines(28, 64, "정지 그림과 손계산이다 — 아무도 달려 보지 않았다. 판마다 씨앗으로 정답을 정하고, 겉으로는 구별되지 않는다. "
            "'따라가 보기': 10초 앞선 선두가 혼자 먼저 틀려 가며 찾고 둘째는 드러난 것을 보고 지나간다(skill catch-up.md의 셈법).", 128, 12, COL["note"])
    blocks = [
        ("A 갈래 관의 원 (권함)", (s_ca1, s_ca2, s_ca3),
         ["자리: ⑦ 부리 끝 판 → 부리 관의 냉각 통 꼭대기 → 받는 플라스크, 출구 앞 약 27 m",
          "선택: 부리 끝 판의 원 %d개 · 냉각 통의 원 %d개, 자리마다 하나만 다음 자리로. 원은 %.0f초마다 함께 '펑'" % (ROWS_A[0], ROWS_A[1], PULSE_A),
          "틀리면: 홀 벽의 토출구로 나와 저장고로 — 약 %.0f초" % WRONG_A,
          "선두 혼자 잃는 시간: 평균 %.1f번 × %.0f초 = %.0f초 (구간의 %.0f %%)" % (A_MEAN, WRONG_A, A_ALONE, 100 * A_ALONE / SOLO),
          "10초 앞선 선두: 나갈 때 평균 %.1f초 앞서고, %.0f %%의 판에서 따라잡힌다. 한 번도 안 틀릴 확률 %.0f %%" % (A_GAP, A_CAUGHT, A_NEVER),
          "흐름 모델(12명): 1등이 그대로 1등 %.0f %% (숨긴 것 없으면 %.0f %%)" % (FLOW[(12, True)]["kept"], FLOW[(12, False)]["kept"])]),
        ("B 밸브 손잡이 여섯", (s_cb1, s_cb2, s_cb3),
         ["자리: ⑥ 꼭대기 판 북쪽, 부리 끝 판 앞 — 출구 앞 약 30 m",
          "선택: 같은 바퀴 %d개, 하나만 부리 원을 %.0f초 연다(그 사이 원 안의 모두가 간다)" % (VALVES_B, OPEN_B),
          "틀리면: 김에 맞아 판 밖으로 — 약 %.0f초(돌린 %.1f초 포함 %.1f초)" % (WRONG_B, TURN_B, WRONG_B + TURN_B),
          "선두 혼자 잃는 시간: 평균 %.1f번 × %.1f초 = %.0f초 (%.0f %%)" % (B_MEAN, WRONG_B + TURN_B, B_ALONE, 100 * B_ALONE / SOLO),
          "10초 앞선 선두: 나갈 때 평균 %.1f초, %.0f %%의 판에서 따라잡힌다. 한 번도 안 틀릴 확률 %.0f %%" % (B_GAP, B_CAUGHT, B_NEVER),
          "선두가 연 원에 뒷사람이 같이 타는 '문 여는 사람' 꼴 — 맞은 바퀴를 안 뒤에도 돌리는 동안 밀어 끊을 수 있다"]),
    ]
    for n, (title, scenes, facts) in enumerate(blocks):
        y = 104 + n * 296
        g.rect(16, y, W - 32, 284, "#fffaf0" if n == 0 else "#f7f3ec", "#b8a68a", 1.4, 8)
        g.text(32, y + 28, title, 17, INK, True)
        for k, fn in enumerate(scenes):
            fn(g, 32 + k * (SW + 12), y + 42)
        fy = y + 56
        for f in facts:
            fy = g.lines(830, fy, f, 40, 12, INK, False, 17) + 6
        ruler(g, 32, y + 208, M, 5)
    g.text(28, H - 18, "숫자: ArtSource/PawnRush/RoyalAlchemyLab/alchemy_ideas.py · 그림은 설계 숫자로 그린 것이고 게임을 찍은 것이 아니다.", 11, COL["note"])
    g.save(OUT_CATCH)
    return g


# ---------------------------------------------------------------- numbers file and PNGs
def numbers():
    out = ["R1122 2-7 royal alchemy lab - device proposal numbers (rough; nobody has run it)", ""]
    out.append("time by hand, the recommended set (run %.1f m/s, climb %.1f m/s):" % (RUN, CLIMB))
    for t in TIMES:
        out.append("  %s %-28s walk %5.1f m  run %5.1f s  climb %4.1f s  hop %4.1f s  device %4.1f s  (%s)"
                   % (t["key"], t["name"], t["m"], t["run"], t["up"], t["hop"], t["dev"], t["idea"]))
    out.append("  sum: walk %.0f m, an ordinary runner %.1f s, twelve x%.2f -> %.1f s" % (RUN_M, SOLO, CROWD, SOLO * CROWD))
    out.append("")
    out.append("catch-up A (rows %s, wrong %.0f s): leader alone loses %.1f s (%.0f %%), mean wrongs %.2f; 10 s lead -> %.2f s out, caught %.0f %%, never wrong %.1f %%"
               % (ROWS_A, WRONG_A, A_ALONE, 100 * A_ALONE / SOLO, A_MEAN, A_GAP, A_CAUGHT, A_NEVER))
    out.append("catch-up B (%d valves, wrong %.1f s): leader alone loses %.1f s (%.0f %%); 10 s lead -> %.2f s out, caught %.0f %%, never wrong %.1f %%"
               % (VALVES_B, WRONG_B + TURN_B, B_ALONE, 100 * B_ALONE / SOLO, B_GAP, B_CAUGHT, B_NEVER))
    out.append("")
    out.append("flow model (%d rounds, entries over %.0f s):" % (ROUNDS, ENTRY_SPREAD))
    for (n, h), f in sorted(FLOW.items(), key=lambda kv: (-kv[0][0], not kv[0][1])):
        out.append("  %2d players %-9s middle %.1f s  span in %.1f -> out %.1f s  first stays first %.0f %%  wait at circles %.1f s (max %.1f)  first's wrongs %.2f"
                   % (n, "hidden" if h else "not hidden", f["time"], f["span_in"], f["span_out"], f["kept"], f["wait"], f["wait_max"], f["lead_wrong"]))
    with open(OUT_NUM, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(out) + "\n")
    print("\n".join(out))


def png(svg, folder):
    mt = re.search(r'viewBox="0 0 (\d+) (\d+)"', open(svg, encoding="utf-8").read(400))
    w, h = int(mt.group(1)), int(mt.group(2))
    browsers = [r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe", r"C:\Program Files\Microsoft\Edge\Application\msedge.exe"]
    found = [b for b in browsers if os.path.exists(b)]
    if not found:
        print("no Edge for the PNG")
        return
    target = os.path.join(folder, os.path.splitext(os.path.basename(svg))[0] + ".png")
    subprocess.run([found[0], "--headless", "--disable-gpu", "--hide-scrollbars", "--force-device-scale-factor=2",
                    "--window-size=%d,%d" % (w, h), "--screenshot=" + target, "file:///" + svg.replace("\\", "/")],
                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=120)
    print("drawn %s" % target if os.path.exists(target) else "the browser wrote no PNG")


if __name__ == "__main__":
    ideas_sheet()
    catchup_sheet()
    numbers()
    print("drawn %s\ndrawn %s" % (OUT_IDEAS, OUT_CATCH))
    if len(sys.argv) > 1:
        for s in (OUT_IDEAS, OUT_CATCH):
            png(s, sys.argv[1])

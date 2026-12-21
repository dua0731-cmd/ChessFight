# 3-6 Royal Chapel - concept and level-design sketch for structure A (R1131).
#
# One place for the numbers of the proposal: the beats on structure A's way (read from chapel_options.json),
# a hand-counted time budget, the two-runner model of the hidden answer (the organ console's prank stops),
# and a small flow model (twelve or six pawns, 300 rounds) - then the concept sheet (plan, section, ten scenes).
# Nobody has run any of it; every number is a first guess from the skill's movement numbers (numbers.md, 2026-12-21).
#
# Usage: python chapel_concept_sketch.py [out.svg] [numbers.txt] [--png [--x2]]
import heapq, io, json, math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
OPTIONS = json.load(io.open(os.path.join(HERE, "chapel_options.json"), encoding="utf-8"))
WAY = OPTIONS["options"][0]["way"]

RUN, CLIMB, CROWD = 2.5, 1.2, 1.12          # m/s, m/s, twelve-pawn factor

# ------------------------------------------------------------------ the way: as drawn (structure A) and lengthened
# On the drawn way the hand count falls about 11 s short of 150 s, so a lengthened way is counted beside it (as the
# King's Cabinet did): one more pew block, which also lengthens the gallery (+9.6 m each, a 125 m chapel), and a sixth
# console tier (the tribune at 19.2 m). The pictures show the drawn way.
def lengthen(way):
    w = [list(p) for p in way[:12]] + [[60, 0, 13], [66, 0, 11]]
    w += [[x + 9.6, y, z] for x, y, z in way[12:25]]
    w += [list(p) for p in way[25:46]] + [[-6, 18.2, 19.2], [-6, 19.2, 18.8]]
    w += [[-6, 19.2, 13.5], [-10, 19.2, 13], [-20, 19.2, 13], [-20, 19.2, 36]]
    return w

DRAWN = dict(name="그린 길", way=WAY, rows=30, tiers=5,
             idx=dict(pews=(0, 14), altar=(14, 17), gal=(17, 27), bel=[(28, 29), (30, 31), (32, 33)], to_console=(33, 35),
                      console=(35, 45), tail=(45, 49)))
LONG = dict(name="늘린 길", way=lengthen(WAY), rows=35, tiers=6,
            idx=dict(pews=(0, 16), altar=(16, 19), gal=(19, 29), bel=[(30, 31), (32, 33), (34, 35)], to_console=(35, 37),
                     console=(37, 49), tail=(49, 53)))

def seg_time(a, b):
    flat = math.hypot(b[0] - a[0], b[2] - a[2])
    rise = b[1] - a[1]
    if abs(rise) > 0.6 and flat < 1.2 * abs(rise):      # a face: climbed, not walked
        return abs(rise) / CLIMB + 0.45
    return max(flat, abs(rise)) / RUN

def length(i0, i1, way=WAY):
    return sum(math.dist(way[i], way[i + 1]) for i in range(i0, i1))

def move_time(i0, i1, way=WAY):
    return sum(seg_time(way[i], way[i + 1]) for i in range(i0, i1))

# ------------------------------------------------------------------ the altar machine
ALTAR_CYCLE, ALTAR_OPEN = 18.0, (2.8, 7.2)      # s; the painting's top is low enough to step over between these
def altar_wait(t):
    x = t % ALTAR_CYCLE
    if ALTAR_OPEN[0] <= x < ALTAR_OPEN[1] - 0.5:
        return 0.0
    return (ALTAR_OPEN[0] - x) if x < ALTAR_OPEN[0] else (ALTAR_CYCLE - x + ALTAR_OPEN[0])
ALTAR_MEAN = sum(altar_wait(x / 10) for x in range(int(ALTAR_CYCLE * 10))) / (ALTAR_CYCLE * 10)
ALTAR_MAX = max(altar_wait(x / 10) for x in range(int(ALTAR_CYCLE * 10)))

# ------------------------------------------------------------------ beats and what the devices add
# extra = seconds one ordinary pawn loses to the beat's device after the hidden answer is known (hand guesses).
def make_beats(V):
    i = V["idx"]
    return [
        dict(no=1, key="pews", name="회중석 넘기", rng=i["pews"], acts="올라서기 · 뛰어넘기 · 무릎 자리에 숙이기 · 밀치기",
             extra=[(f"{V['rows']}줄 넘기(줄마다 +0.4초)", V["rows"] * 0.4), ("장대 수레를 두 번 만남(기다림 1초 + 쓸림 30 % × 2.5초)", 3.5)]),
        dict(no=2, key="altar", name="제단 기계", rng=i["altar"], acts="기다렸다 몰려들기 · 밀치기 · (빠른 길) 그림 머리 타기",
             extra=[("그림이 내려가길 기다림(평균)", round(ALTAR_MEAN, 1)), ("문 앞 몰림", 1.0), ("단에서 밀려 떨어짐 20 % × 3초", 0.6)]),
        dict(no=3, key="gallery", name="계단방과 귀족 회랑", rng=(i["altar"][1], i["gal"][1]), acts="계단 달리기 · 난간 없는 칸에서 밀어 떨어뜨리기",
             extra=[("좁은 계단 몰림", 1.0), ("난간 없는 칸에서 밀려 떨어짐 10 % × 9초", 0.9)]),
        dict(no=4, key="bellows", name="풀무 다락", rng=(i["gal"][1], i["to_console"][1]), acts="밟아 부풀리기 · 오르막 달리기 · 무임승차 · 바람 빼기",
             extra=[("다리 풀무 밟기 60 % × 3초", 1.8), ("꺼져 구덩이로 10 % × 4초", 0.4), ("오르막 풀무 밟기 60 % × 3초", 1.8),
                    ("꺼져 다시 15 % × 4초", 0.6), ("큰 풀무 밟기 70 % × 3초", 2.1), ("바람 빼기 · 꺼짐 25 % × 5초", 1.25)]),
        dict(no=5, key="console", name="연주대 — 장난 음전", rng=i["console"], acts="고르기 · 매달려 당기기 · 오르기 · 밀치기",
             extra=[(f"손잡이에 매달리기(단마다 +0.3초 × {V['tiers']})", round(0.3 * V["tiers"], 1)), ("드러난 답 읽기", 1.0),
                    ("단에서 밀려 내려감 15 % × 2초", 0.3)]),
        dict(no=6, key="tribune", name="국왕석", rng=i["tail"], acts="달리기 · 문 앞 몸싸움",
             extra=[("국왕의 문 몰림", 1.0), ("국왕석 앞쪽에서 밀려 떨어짐 5 % × 5초", 0.25)]),
    ]
BEATS = make_beats(DRAWN)

# ------------------------------------------------------------------ the hidden answer: a tier of two knobs, five (or six) tiers
N_TIERS, TIER_HOP = 5, 2.0                       # s to cross one known tier (jump, grab, climb 0.4 m, top-out, walk 2.1 m)
def wrong_cost(tier):                            # tier 0..: swatted back to the console foot, climb the known tiers again
    return 2.5 + TIER_HOP * tier

def catch_up(n=N_TIERS, lead=10.0):
    c = sum(wrong_cost(t) for t in range(n)) / n
    caught = gap = 0.0
    for k in range(n + 1):
        p = math.comb(n, k) / 2 ** n
        left = max(0.0, lead - k * c)
        gap += p * left
        caught += p if left == 0 else 0
    return c, caught, gap, n / 2 * c, 0.5 ** n

# ------------------------------------------------------------------ bellows (shared state: someone else's pumping)
PUMP, HOLD = 3.0, 5.0      # s to pump one full (four stomps); s it stays usable after the last stomp (4 s held + the first of the sinking)
DUMP_P, DUMP_COST = 0.25, 5.0

def flow_model(n_players=12, runs=300, hidden=True, seed=7, V=DRAWN):
    rng = random.Random(seed)
    way, I, tiers = V["way"], V["idx"], V["tiers"]
    mt = lambda a: move_time(a[0], a[1], way)
    out = dict(mid=[], spread_in=[], spread_out=[], first_kept=0, first_wrong=[], altar_wait=[], altar_max=0.0, free=[])
    pew_extra = sum(v for _, v in make_beats(V)[0]["extra"])
    for _ in range(runs):
        P = [dict(t0=rng.uniform(0, 25), s=rng.uniform(0.9, 1.1), k=rng.uniform(0.6, 1.4), wrong=0, free=0) for _ in range(n_players)]
        for p in P:
            p["t"] = p["t0"] + mt(I["pews"]) / p["s"] + pew_extra * p["k"] * rng.uniform(0.7, 1.3)
        phase = rng.uniform(0, ALTAR_CYCLE)
        for p in sorted(P, key=lambda q: q["t"]):
            arrive = p["t"] + mt(I["altar"]) / p["s"]
            w = altar_wait(arrive + phase)
            out["altar_wait"].append(w)
            out["altar_max"] = max(out["altar_max"], w)
            p["t"] = arrive + w + rng.uniform(0.5, 1.5)
        for p in P:
            p["t"] += mt((I["altar"][1], I["gal"][1])) / p["s"] + rng.uniform(0, 2.0)
        for n_b, (i0, i1) in enumerate(I["bel"]):
            usable = -1e9
            for p in sorted(P, key=lambda q: q["t"]):
                arrive = p["t"] + mt((i0 - 1, i0)) / p["s"]
                up = mt((i0, i1)) / p["s"]
                if arrive <= usable:
                    p["t"], p["free"] = arrive + up, p["free"] + 1
                else:
                    work = PUMP * (0.8 + 0.4 * p["k"] / 1.4)
                    usable = arrive + work + HOLD
                    p["t"] = arrive + work + up
            if n_b == 2:
                for p in P:
                    if rng.random() < DUMP_P:
                        p["t"] += DUMP_COST
        for p in P:
            p["t"] += mt(I["to_console"]) / p["s"]
        reveal = [(1e9 if hidden else -1e9)] * tiers
        heap = [(p["t"], i, 0) for i, p in enumerate(P)]
        heapq.heapify(heap)
        while heap:
            t, i, r = heapq.heappop(heap)
            if r == tiers:
                P[i]["t"] = t
                continue
            if reveal[r] <= t:
                heapq.heappush(heap, (t + TIER_HOP, i, r + 1))
            elif rng.random() < 0.5:
                reveal[r] = min(reveal[r], t + 0.5)
                heapq.heappush(heap, (t + TIER_HOP, i, r + 1))
            else:
                reveal[r] = min(reveal[r], t + 0.5)
                P[i]["wrong"] += 1
                heapq.heappush(heap, (t + wrong_cost(r), i, r))
        for p in P:
            p["t"] += mt(I["tail"]) / p["s"] + rng.uniform(0.5, 1.5)
        times = sorted(p["t"] - p["t0"] for p in P)
        out["mid"].append(times[len(times) // 2])
        t0s = [p["t0"] for p in P]
        t1s = [p["t"] for p in P]
        out["spread_in"].append(max(t0s) - min(t0s))
        out["spread_out"].append(max(t1s) - min(t1s))
        first = min(range(n_players), key=lambda i: t0s[i])
        out["first_kept"] += 1 if min(range(n_players), key=lambda i: t1s[i]) == first else 0
        out["first_wrong"].append(P[first]["wrong"])
        out["free"].append(sum(p["free"] for p in P) / n_players)
    avg = lambda xs: sum(xs) / len(xs)
    return dict(mid=avg(out["mid"]), spread_in=avg(out["spread_in"]), spread_out=avg(out["spread_out"]),
                first_kept=out["first_kept"] / runs, first_wrong=avg(out["first_wrong"]), altar_wait=avg(out["altar_wait"]),
                altar_max=out["altar_max"], free=avg(out["free"]))

def time_table(V):
    L = ["| # | 비트 | 길 (m) | 이동 (초) | 장치가 더하는 것 (초) | 합 (초) |", "| --- | --- | --- | --- | --- | --- |"]
    tl = tm = te = 0.0
    for b in make_beats(V):
        ln, mv = length(*b["rng"], V["way"]), move_time(*b["rng"], V["way"])
        ex = sum(v for _, v in b["extra"])
        tl, tm, te = tl + ln, tm + mv, te + ex
        L.append(f"| {b['no']} | {b['name']} | {ln:.0f} | {mv:.1f} | {ex:.1f} — " + " · ".join(f"{k} {v:g}" for k, v in b["extra"]) + f" | {mv + ex:.0f} |")
    total = tm + te
    L.append(f"| | **합** | **{tl:.0f}** | **{tm:.0f}** | **{te:.0f}** | **{total:.0f}** (열두 명 ×{CROWD} → {total * CROWD:.0f}) |")
    return L, tl, total

def flow_table(V):
    Rs = [flow_model(12, hidden=True, V=V), flow_model(12, hidden=False, V=V), flow_model(6, hidden=True, V=V), flow_model(6, hidden=False, V=V)]
    L = ["| | 12명 · 감춰진 정답 | 12명 · 숨긴 것 없음 | 6명 · 감춰진 정답 | 6명 · 숨긴 것 없음 |", "| --- | --- | --- | --- | --- |"]
    L.append("| 가운데 사람의 구간 시간 | " + " | ".join(f"{r['mid']:.1f}초" for r in Rs) + " |")
    L.append("| 맨 앞 ~ 맨 뒤의 폭: 들어올 때 → 나갈 때 | " + " | ".join(f"{r['spread_in']:.1f} → {r['spread_out']:.1f}초" for r in Rs) + " |")
    L.append("| 들어올 때 1등이 나갈 때도 1등인 판 | " + " | ".join(f"{r['first_kept'] * 100:.0f} %" for r in Rs) + " |")
    L.append("| 들어올 때 1등이 당긴 장난 음전(평균) | " + " | ".join((f"{r['first_wrong']:.1f}개" if i % 2 == 0 else "—") for i, r in enumerate(Rs)) + " |")
    L.append("| 제단화 앞 기다림: 평균(가장 길 때) | " + " | ".join(f"{r['altar_wait']:.1f}초({r['altar_max']:.0f}초)" for r in Rs) + " |")
    L.append("| 남이 부풀린 풀무를 탄 횟수(한 사람 평균, 셋 가운데) | " + " | ".join(f"{r['free']:.1f}" for r in Rs) + " |")
    return L, Rs

def tables():
    L = []
    res = {}
    for V in (DRAWN, LONG):
        tt, tl, total = time_table(V)
        c, caught, gap, leader, lucky = catch_up(V["tiers"])
        ft, Rs = flow_table(V)
        res[V["name"]] = dict(len=tl, total=total, flows=Rs, catch=(c, caught, gap, leader, lucky))
        L.append(f"## {V['name']} — 길 {tl:.0f} m, 연주대 {V['tiers']}단, 회중석 {V['rows']}줄")
        L.append("")
        L += tt
        L.append("")
        L.append(f"따라붙는 구간(장난 음전 {V['tiers']}단): 한 번 틀린 값 평균 {c:.1f}초(단에 따라 {wrong_cost(0):.1f} ~ {wrong_cost(V['tiers'] - 1):.1f}초) → "
                 f"10초 앞선 선두가 따라잡히는 판 {caught * 100:.0f} %, 나갈 때 기대 격차 {gap:.2f}초, 선두 혼자의 기대 손실 {leader:.1f}초"
                 f"({leader / total * 100:.0f} %), 한 번도 안 틀릴 확률 {lucky * 100:.1f} %")
        L.append("")
        L.append("흐름 모델(300판, 모형 · 아무도 달려 보지 않음):")
        L.append("")
        L += ft
        L.append("")
    L.append(f"제단화: {ALTAR_CYCLE:g}초 주기, 지나갈 수 있는 {ALTAR_OPEN[1] - ALTAR_OPEN[0]:.1f}초 → 아무 때나 닿으면 평균 {ALTAR_MEAN:.1f}초 · 가장 길게 {ALTAR_MAX:.1f}초 기다림")
    return "\n".join(L), res

# ================================================================== drawing helpers
W, H = 1800, 2180
svg = []
def add(s): svg.append(s)
def esc(s): return s.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")
HALO = [False]
def T(x, y, s, size=13, anchor="start", weight="normal", fill="#2b2118"):
    h = ' stroke="#faf6ec" stroke-width="3.2" stroke-linejoin="round" paint-order="stroke"' if HALO[0] and fill.lower() not in ("#fff", "#ffffff") else ""
    add(f'<text x="{x:.1f}" y="{y:.1f}" font-size="{size}" text-anchor="{anchor}" font-weight="{weight}" fill="{fill}"{h}>{esc(s)}</text>')
def R(x, y, w, h, fill="none", stroke="none", sw=1, rx=0, op=1, dash=None):
    d = f' stroke-dasharray="{dash}"' if dash else ""
    add(f'<rect x="{x:.1f}" y="{y:.1f}" width="{w:.1f}" height="{h:.1f}" rx="{rx}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" opacity="{op}"{d}/>')
def Lp(pts, stroke="#000", sw=2, dash=None, op=1):
    d = f' stroke-dasharray="{dash}"' if dash else ""
    add(f'<polyline points="{" ".join(f"{x:.1f},{y:.1f}" for x, y in pts)}" fill="none" stroke="{stroke}" stroke-width="{sw}" stroke-linecap="round" stroke-linejoin="round" opacity="{op}"{d}/>')
def Pg(pts, fill, stroke="none", sw=1, op=1):
    add(f'<polygon points="{" ".join(f"{x:.1f},{y:.1f}" for x, y in pts)}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" opacity="{op}"/>')
def C(x, y, r, fill="none", stroke="none", sw=1, op=1, dash=None):
    d = f' stroke-dasharray="{dash}"' if dash else ""
    add(f'<circle cx="{x:.1f}" cy="{y:.1f}" r="{r:.1f}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" opacity="{op}"{d}/>')
def arrow(x1, y1, x2, y2, col="#000", sw=2, head=9, dash=None):
    Lp([(x1, y1), (x2, y2)], col, sw, dash)
    a = math.atan2(y2 - y1, x2 - x1)
    Pg([(x2, y2), (x2 - head * math.cos(a - .45), y2 - head * math.sin(a - .45)), (x2 - head * math.cos(a + .45), y2 - head * math.sin(a + .45))], col)
def pawn(x, y, h=18, col="white", tilt=0):
    ink, fill = ("#222", "#fbfaf6") if col == "white" else ("#eee", "#262626")
    s = h / 18.0
    add(f'<g transform="translate({x:.1f},{y:.1f}) rotate({tilt}) scale({s:.3f})">'
        f'<path d="M-6,0 L6,0 L5,-2 L3,-3 L2.2,-9 L3.4,-10.5 L-3.4,-10.5 L-2.2,-9 L-3,-3 L-5,-2 Z" fill="{fill}" stroke="{ink}" stroke-width="1"/>'
        f'<circle cx="0" cy="-13.8" r="3.9" fill="{fill}" stroke="{ink}" stroke-width="1"/></g>')
def badge(x, y, n, col="#b0461c", r=11):
    C(x, y, r, "#fff", col, 2.4)
    T(x, y + 4.6, str(n), 13, "middle", "bold", col)
def clash(x, y, r=17):
    C(x, y, r, "none", "#c0392b", 2.2, 0.95, "5,3")
def flag(px, py, col="#4f8a3c"):
    Lp([(px, py), (px, py - 18)], col, 2)
    Pg([(px, py - 18), (px + 11, py - 14), (px, py - 10)], col)

PAPER, INK, MUTED = "#faf6ec", "#2b2118", "#6f6253"
FLOOR, STONE, GOLD, CREAM = "#efe6d3", "#cfc6b6", "#e2bd4a", "#f4ead2"
PURPLE, RED, GREEN = "#7b4fa3", "#c0392b", "#4f8a3c"
TIER_FILL = ["#c9a77a", "#c19c6c", "#b9915f", "#b18652", "#a97b46"]
def waycol(y):
    return "#9c2f1e" if y < 3 else ("#e07a1f" if y < 12 else "#2a5d9c")

# ================================================================== the sheet
def sheet(path, res):
    d, lg = res["그린 길"], res["늘린 길"]
    total_len, total_time, flows = d["len"], d["total"], d["flows"]
    add(f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}" font-family="Malgun Gothic, Noto Sans KR, sans-serif">')
    R(0, 0, W, H, PAPER)
    T(40, 46, "3-6 왕실 예배당 — 권하는 구조 A 위의 레벨 디자인 (컨셉 스케치 · R1131)", 28, weight="bold")
    T(40, 74, "국왕의 축일 미사가 곧 시작된다. 궁정인(폰)은 궁정인의 문으로 들어와 국왕의 자리로 몰려든다. 기물은 나오지 않는다 — 예배당의 기계가 움직이고, 사람이 하던 일(풀무꾼 · 음전 당기기)은 폰이 한다.", 14, fill=MUTED)
    T(40, 94, "설계를 그린 정지 그림이다(게임을 찍은 것이 아니다). 수치는 폰의 움직임 숫자로 손계산한 첫 어림이고 아무도 달려 보지 않았다. 폰 키 1.01 m, 실제 크기의 예배당 — 대오르간만 크게.", 13, fill=RED)

    # ------------------------------------------------ plan
    HALO[0] = True
    xmin, zmax, s = -27.0, 41.0, 13.4
    X0, Y0 = 40, 138
    P = lambda x, z: (X0 + (x - xmin) * s, Y0 + (zmax - z) * s)
    T(40, 128, "위에서 본 배치 (북쪽 위) — 빨강 점선 원 = 두 팀이 뭉치는 자리 · 보라 = 폰이 움직이는 기계 · 초록 깃발 = 체크포인트", 15, weight="bold")
    apse = [P(80 + 17 * math.cos(math.radians(a)), 17 + 17 * math.sin(math.radians(a))) for a in range(-90, 91, 6)]
    Pg([P(-18, 0), P(80, 0)] + apse + [P(80, 34), P(-18, 34)], FLOOR, "#7a5a3a", 3)
    for x0 in range(4, 66, 6):
        R(*P(x0 + 0.4, 8.4), 5.2 * s, 7.6 * s, "#e4dccb", "#b9ad97", 1)
    T(*P(35, 3.9), "곁 경당 — 철책으로 닫힘 (길 아님)", 12, "middle", fill=MUTED)
    for b0 in (6, 15.6, 25.2, 34.8, 44.4, 54.0):
        for r in range(5):
            x = b0 + r * 1.2
            for z0, z1 in ((8.6, 15.6), (18.4, 25.4)):
                R(*P(x, z1), 0.42 * s, (z1 - z0) * s, "#d9b98f", "#7d5a35", 0.5)
                R(*P(x + 0.42, z1), 0.12 * s, (z1 - z0) * s, "#6b4423")
    T(*P(33, 21.6), "북쪽 회중석 — 국왕의 길 너머(길 아님)", 11, "middle", fill="#5a3d20")
    R(*P(4, 18.4), 56 * s, 2.8 * s, "#b23a3a", "#7a1f1f", 1)
    T(*P(33, 16.6), "국왕의 길 — 벨벳 벽 1.4 m · 헌금 장대 수레 둘이 오간다", 11, "middle", "bold", "#fff")
    for cx in (21.0, 47.4):
        R(*P(cx - 1.2, 17.6), 2.4 * s, 1.2 * s, PURPLE, "#3d2257", 1)
        Lp([P(cx, 16.8), P(cx, 9.0)], PURPLE, 3)
        C(*P(cx, 9.0), 4.5, "#d6b25c", "#7a5a1c", 1)
    T(*P(21.0, 7.0), "헌금 장대(1.2 m)", 11, "middle", "bold", PURPLE)
    Pg([P(66, 4), P(69, 4), P(69, 30), P(66, 30)], STONE, "#8f8577", 1.5)
    for i in range(4):
        Lp([P(66 + i * 0.3, 8.8), P(66 + i * 0.3, 25.2)], "#9d9384", 0.8)
    R(*P(69, 30), 1 * s, 26 * s, "#d9c27a", "#8a6a10", 1.5)
    R(*P(69, 19), 1 * s, 4 * s, GOLD, "#6a4a00", 2.5)
    T(*P(67.5, 31.4), "제단 단 1.2 m", 11, "middle", fill=MUTED)
    T(*P(70.5, 2.0), "제단 장식벽 · 가운데 그림 4 × 8 m", 11, "start", "bold", "#8a6a10")
    R(*P(70, 22), 10 * s, 10 * s, CREAM, "#a08a5a", 1.5)
    T(*P(75, 11.0), "제단 뒤 계단방", 11, "middle", fill=MUTED)
    Lp([P(70, 19), P(70, 26), P(71.5, 27.5)], RED, 2.2, "5,4")
    T(*P(88.5, 29.6), "빠른 길: 그림 머리를 타고", 11, "middle", "bold", RED)
    T(*P(88.5, 27.8), "9.2 m 처마 → 회랑", 11, "middle", fill=RED)
    R(*P(-2, 34), 76 * s, 8 * s, "#f6edd8", "#a08a5a", 1.5)
    for x in range(1, 74, 6):
        R(*P(x - 0.6, 26.6), 1.2 * s, 1.2 * s, "#cbbfa8", "#8f8577", 1)
    for xa, xb in ((62, 66), (50, 54), (38, 42)):
        Lp([P(xa, 26), P(xb, 26)], RED, 5)
    T(*P(56, 33.0), "귀족 회랑 9 m — 빨강 = 난간 없는 칸", 12, "middle", "bold", "#7a5a1c")
    for xa, xb, lab, sub in ((28, 22, "다리 풀무", "구덩이 6 m"), (20, 14, "오르막 풀무", "+1.8 m"), (8, 1, "큰 풀무", "+2.4 m")):
        Pg([P(xa, 27.2), P(xb, 27.2), P(xb, 32.8), P(xa, 32.8)], "#ddc9ee", PURPLE, 2)
        T(*P((xa + xb) / 2, 36.6), lab, 11, "middle", "bold", PURPLE)
        T(*P((xa + xb) / 2, 35.2), sub, 10, "middle", fill=PURPLE)
        C(*P(xa + 1.2, 28.0), 4.5, PURPLE)
    C(*P(8.6, 26.9), 5, "#3d2257")
    T(*P(9.6, 24.9), "바람 빼기 레버", 10, "middle", "bold", "#3d2257")
    R(*P(-18, 34), 8 * s, 34 * s, "#d39a63", "#8a4a12", 2)
    T(*P(-14, 1.6), "대오르간", 12, "middle", "bold", "#8a4a12")
    for k in range(5):
        zf = 31.5 - 2.5 * k
        R(*P(-10, zf), 8 * s, 2.5 * s, TIER_FILL[k], "#5e3410", 1)
        for xk in (-8.2, -3.8):
            C(*P(xk, zf - 0.05), 4.2, "#efe2c4", "#3a220a", 1.2)
    T(*P(-6, 37.6), "연주대 다섯 단", 11, "middle", "bold", "#5e3410")
    T(*P(-6, 36.2), "단마다 음전 손잡이 둘", 10, "middle", fill="#5e3410")
    R(*P(-10, 19), 8 * s, 7 * s, GOLD, "#6a4a00", 2)
    T(*P(-6, 14.6), "국왕석 18.2 m", 12, "middle", "bold", "#6a4a00")
    R(*P(-22, 36), 4 * s, 23 * s, CREAM, "#a08a5a", 1)
    T(*P(-24.8, 24), "국왕의 통로", 11, "middle", fill=MUTED)
    for a, b in zip(WAY, WAY[1:]):
        Lp([P(a[0], a[2]), P(b[0], b[2])], waycol((a[1] + b[1]) / 2), 5.5)
    arrow(*P(-20, 34.8), *P(-20, 39.6), "#2a5d9c", 4, 12)
    T(P(-20, 39.6)[0] + 12, P(-20, 39.6)[1] + 5, "출구 (−20, 18.2, 36) → 엔딩", 12, "start", "bold", "#2a5d9c")
    Pg([P(0, -0.7), P(-1.3, -2.6), P(1.3, -2.6)], INK)
    T(P(0, -2.6)[0] + 14, P(0, -2.6)[1] + 4, "남쪽 문 (입구 0, 0, 0)", 12, "start", "bold")
    for no, (x, z) in zip(range(1, 7), ((30, 13.6), (67.5, 21.5), (56, 29.6), (16, 30.6), (-6, 26.2), (-6, 17.0))):
        badge(*P(x, z), no)
    for (x, z, r) in ((8, 12, 28), (34, 12, 24), (67.5, 15, 34), (64, 27.6, 24), (40, 27.6, 22), (25, 30, 26), (8, 30, 28), (-6, 31.8, 30), (-10, 16.2, 22)):
        clash(*P(x, z), r)
    for (x, z) in ((1.5, 2.0), (67.5, 10.5), (73.0, 28.5), (35, 31.5), (-1, 33.3), (-3, 13.0)):
        flag(*P(x, z), GREEN)
    sx, sy = P(-25, -2.6)
    Lp([(sx, sy), (sx + 10 * s, sy)], INK, 3)
    T(sx + 5 * s, sy - 6, "10 m", 11, "middle")

    # ------------------------------------------------ section
    sy0, ssy = 822, 12.6
    Q = lambda x, y: (X0 + (x - xmin) * s, sy0 + (28 - y) * ssy)
    T(40, 812, "옆모습 — 북쪽을 바라본 단면 (가로는 위 배치와 같은 축척) · 길은 제 높이에 그렸다", 15, weight="bold")
    R(*Q(-18, 25), 115 * s, 25 * ssy, "#f3ecdc", "#7a5a3a", 2)
    Lp([Q(-27, 0), Q(99, 0)], "#7a5a3a", 3)
    R(*Q(-2, 9.6), 76 * s, 0.6 * ssy, "#d8c9a6", "#8f8577", 1)
    T(*Q(58, 10.4), "북쪽 회랑 9 m", 12, "middle", "bold", "#7a5a1c")
    R(*Q(-18, 27), 8 * s, 18 * ssy, "#d39a63", "#8a4a12", 2)
    T(*Q(-14, 25.8), "대오르간", 12, "middle", "bold", "#fff")
    for k in range(5):
        R(*Q(-10, 14.2 + k), 8 * s, (1.0 + k) * ssy, TIER_FILL[k], "#5e3410", 0.8)
    T(*Q(-6, 13.8), "연주대", 11, "middle", "bold", "#fff")
    R(*Q(-10, 18.8), 8 * s, 0.6 * ssy, GOLD, "#6a4a00", 1.5)
    T(*Q(-6, 19.8), "국왕석 18.2", 11, "middle", "bold", "#6a4a00")
    for b0 in (6, 15.6, 25.2, 34.8, 44.4, 54.0):
        for r in range(5):
            x = b0 + r * 1.2
            R(*Q(x, 0.45), 0.42 * s, 0.45 * ssy, "#d9b98f")
            R(*Q(x + 0.42, 0.95), 0.12 * s, 0.95 * ssy, "#6b4423")
    T(*Q(38, 2.4), "회중석 서른 줄 (앉는 판 0.45 · 등받이 0.95 m)", 11, "middle", fill="#5a3d20")
    R(*Q(66, 1.2), 3 * s, 1.2 * ssy, STONE, "#8f8577", 1)
    R(*Q(69, 9.2), 1 * s, 8 * ssy, "#d9c27a", "#8a6a10", 1.5)
    T(*Q(70.4, 10.4), "장식벽 9.2 m", 11, "start", fill="#8a6a10")
    R(*Q(70, 9), 10 * s, 7.8 * ssy, CREAM, "#a08a5a", 1.2)
    T(*Q(75, 4.6), "계단방", 11, "middle", fill=MUTED)
    R(*Q(1, 10.8), 13 * s, 1.8 * ssy, "#e4dccb", "#8f8577", 1)
    R(*Q(-2, 13.2), 3 * s, 4.2 * ssy, "#e4dccb", "#8f8577", 1)
    for (xa, xb, y0, y1, lab, ly) in ((28, 22, 6.8, 9.0, "다리", 10.0), (20, 14, 9.0, 10.8, "오르막", 11.6), (8, 1, 10.8, 13.2, "큰 풀무", 14.2)):
        if lab == "다리":
            R(*Q(xb, 9.0), (xa - xb) * s, 2.2 * ssy, "#e8dcc4", "#8f8577", 1, dash="3,3")
            Pg([Q(xa, 9.0), Q(xb, 9.0), Q(xb, 8.6), Q(xa, 8.6)], "#ddc9ee", PURPLE, 2)
        else:
            Pg([Q(xa, y0), Q(xb, y1), Q(xb, y0)], "#ddc9ee", PURPLE, 2)
        T(*Q((xa + xb) / 2, ly), lab, 11, "middle", "bold", PURPLE)
    C(*Q(36, 22.5), 9, "#c98a3a", "#6a3a10", 1.5)
    Lp([Q(36, 25), Q(36, 22.9)], "#8a4a12", 1.5)
    T(*Q(37.6, 22.2), "향로 — 볼거리만(길에 닿지 않음)", 11, "start", fill="#8a4a12")
    for a, b in zip(WAY, WAY[1:]):
        Lp([Q(a[0], a[1] + 0.3), Q(b[0], b[1] + 0.3)], waycol((a[1] + b[1]) / 2), 4, op=0.9)
    for no, (x, y) in zip(range(1, 7), ((12, 2.6), (64, 3.4), (46, 11.4), (11, 12.6), (-6, 16.7), (-14, 20.4))):
        badge(*Q(x, y), no)
    for yv in (0, 1.2, 9, 13.2, 18.2, 25):
        T(Q(-27, yv)[0] - 6, Q(-27, yv)[1] + 4, f"{yv:g}", 11, "end", fill=MUTED)

    # ------------------------------------------------ scenes
    HALO[0] = False
    T(40, 1222, "장면 — 이 예배당에서 벌어질 몸싸움과 방해 (설계를 그린 정지 그림)", 15, weight="bold")
    panels = [("① 회중석 — 헌금 장대", sc_pews), ("② 그림이 올라 있을 때", sc_altar_closed), ("② 열린 4.4초", sc_altar_open),
              ("③ 귀족 회랑 — 난간 없는 칸", sc_gallery), ("④ 풀무 — 밟아 올린다", sc_bellows_pump),
              ("④ 남의 풀무 — 무임승차 · 바람 빼기", sc_bellows_steal), ("⑤-1 고른다 — 누가 먼저 매달리나", sc_console_choose),
              ("⑤-2 틀리면 — 여우 꼬리", sc_console_wrong), ("⑤-3 남는 것", sc_console_trace), ("⑥ 국왕석 — 국왕의 문", sc_tribune)]
    pw, ph = 336, 270
    for i, (title, fn) in enumerate(panels):
        col, row = i % 5, i // 5
        x, y = 40 + col * (pw + 13), 1238 + row * (ph + 16)
        R(x, y, pw, ph, "#fffdf7", "#cdbf9f", 1.2, 6)
        T(x + 12, y + 24, title, 14, weight="bold")
        fn(x, y + 30, pw, ph - 30)

    # ------------------------------------------------ notes
    ny = 1842
    T(40, ny, "흐름과 시간 (손계산 · 보통 한 명, 감춰진 정답이 다 드러난 뒤)", 15, weight="bold")
    cy = ny + 26
    for b in BEATS:
        ln, mv = length(*b["rng"]), move_time(*b["rng"])
        ex = sum(v for _, v in b["extra"])
        badge(54, cy - 5, b["no"], waycol(WAY[b["rng"][0]][1] + 0.5))
        T(74, cy, b["name"], 13, weight="bold")
        T(250, cy, b["acts"], 12, fill=MUTED)
        T(650, cy, f"{ln:.0f} m", 12, "end")
        T(712, cy, f"{mv + ex:.0f}초", 12, "end", "bold")
        cy += 22
    T(74, cy + 4, f"그린 길: 약 {total_len:.0f} m · 보통 한 명 약 {total_time:.0f}초 (열두 명 ×1.12 → 약 {total_time * CROWD:.0f}초)", 13, weight="bold", fill=RED)
    T(74, cy + 24, f"150초에 모자라 늘린 길(회중석 +1블록 · 연주대 6단): 약 {lg['len']:.0f} m · 약 {lg['total']:.0f}초", 13, weight="bold", fill=RED)
    T(74, cy + 44, f"흐름 모델의 가운데 사람(12명): 그린 길 {flows[0]['mid']:.0f}초 · 늘린 길 {lg['flows'][0]['mid']:.0f}초", 13, weight="bold", fill=RED)
    c, caught, gap, leader, lucky = catch_up()
    T(760, ny, "따라붙는 구간 — 연주대의 장난 음전 (감춰진 정답)", 15, weight="bold")
    lines = [
        "단마다 음전 손잡이 둘. 하나는 장난 음전(여우 꼬리) — 어느 것인지는 판마다 씨앗, 겉모습은 같다.",
        "매달려 몸을 다 실어야 손잡이가 1 m 빠진다: 참 음전은 빠진 채 걸려 디딤이 되고,",
        "장난 음전은 옆 기둥에서 여우 꼬리가 튀어나와 매달린 폰을 쳐 연주대 발치로 날려 보낸다.",
        f"한 번 틀린 값 평균 {c:.1f}초(발치에서 드러난 단을 다시 오른다). 날려 간 폰은 길 위에 떨어져 무리와 엉킨다.",
        "흔적: 장난 음전은 빠진 채 꼬리가 축 늘어져 판 내내 걸려 있고, 참 음전은 금테 디딤으로 남는다.",
        f"10초 앞선 선두가 따라잡히는 판 {caught * 100:.0f} % · 나갈 때 기대 격차 {gap:.1f}초 · 선두 혼자 기대 손실 {leader:.1f}초 · 무사통과 {lucky * 100:.0f} %",
    ]
    for i, l in enumerate(lines):
        T(760, ny + 26 + i * 21, l, 12.5, fill=RED if i == 5 else INK, weight="bold" if i == 5 else "normal")
    T(760, ny + 166, "방해 — 남의 일을 가로채고, 무너뜨리고, 밀어 넣는다", 15, weight="bold")
    lines2 = [
        "풀무: 발판을 네 번 밟으면 쐐기가 부풀어 오르막이 된다 — 남이 부풀린 풀무에 먼저 올라타고(무임승차),",
        "   큰 풀무는 발치의 '바람 빼기' 레버를 다이빙으로 쳐 1초 만에 꺼뜨린다(올라가던 사람은 미끄러져 내려온다).",
        "회중석 · 회랑 · 연주대: 상대를 의자 위로 밀어 장대에 쓸리게, 난간 없는 칸에서 신랑으로, 좁은 단에서 발치로.",
        "제단: 그림이 내려가는 순간 단 끝의 상대를 밀어내면 다음 열림(18초)까지 — 그림 머리에 탄 사람끼리는 9 m 위에서 밀친다.",
    ]
    for i, l in enumerate(lines2):
        T(760, ny + 192 + i * 21, l, 12.5)
    T(40, H - 22, "R1131 · ArtSource/PawnRush/RoyalChapel/chapel_concept_sketch.py (길은 chapel_options.json의 안 A) — 구조 세 안은 R1131_RoyalChapel_Options.svg. 쉬운 길은 하지 않는다(사용자 12-09).", 12, fill=MUTED)
    add("</svg>")
    with io.open(path, "w", encoding="utf-8") as f:
        f.write("\n".join(svg))

# ------------------------------------------------------------------ scene painters (x, y = top-left under the title)
M = 34.0   # pixels per metre inside the scenes
def floor_line(x, w, yy, col="#7a5a3a"):
    Lp([(x + 10, yy), (x + w - 10, yy)], col, 3)

def sc_pews(x, y, w, h):
    base = y + h - 46
    floor_line(x, w, base)
    for i in range(6):
        px = x + 22 + i * 1.2 * M
        R(px, base - 0.45 * M, 0.42 * M, 0.45 * M, "#d9b98f", "#7d5a35", 1)
        R(px + 0.42 * M, base - 0.95 * M, 0.12 * M, 0.95 * M, "#6b4423")
    band_x = x + 22 + 3 * 1.2 * M - 0.66 * M
    R(band_x, y + 40, 1.2 * M, base - y - 40, PURPLE, "none", op=0.12)
    C(band_x + 0.6 * M, base - 1.2 * M, 7, PURPLE, "#3d2257", 1)
    T(band_x + 0.6 * M, y + 54, "이 줄에 장대가 쑥(1.2 m)", 11, "middle", "bold", PURPLE)
    pawn(band_x + 0.3 * M, base - 0.45 * M, 1.01 * M * 0.9, "white", -35)
    pawn(band_x + 0.95 * M, base, 1.01 * M * 0.9, "black")
    pawn(x + 22 + 1.2 * M + 0.2 * M, base - 0.45 * M, 1.01 * M * 0.9, "black", 8)
    arrow(band_x + 0.95 * M + 2, base - 0.55 * M, band_x + 0.5 * M, base - 0.75 * M, RED, 1.8, 7)
    T(x + 14, y + 8, "국왕석(서쪽)을 향해 앉아, 동쪽으로 가면 앉는 판 → 등받이 순서.", 11, fill=MUTED)
    T(x + 14, y + 24, "판에 올라서고 등받이를 넘는다(잘하면 판에서 판으로 한 번에).", 11, fill=MUTED)
    T(x + 14, base + 17, "무릎 자리(바닥)에 서면 장대가 머리 위로 지나가고", 11, fill=RED)
    T(x + 14, base + 33, "판 위나 공중이면 쓸린다 — 그 순간 상대를 판 위로 민다", 11, fill=RED)

def predella(x, w, base):
    floor_line(x, w, base)
    Pg([(x + 20, base), (x + 50, base), (x + 50, base - 1.2 * M), (x + w - 40, base - 1.2 * M), (x + w - 40, base)], STONE, "#8f8577", 1)
    for i in range(4):
        R(x + 20 + i * 7.5, base - (i + 1) * 0.3 * M, 7.5, (i + 1) * 0.3 * M, "#bfb6a6")
    R(x + w - 40, base - 9.2 * 0.24 * M, 14, 9.2 * 0.24 * M, "#d9c27a", "#8a6a10", 1)

def sc_altar_closed(x, y, w, h):
    base = y + h - 40
    predella(x, w, base)
    top = base - 1.2 * M
    R(x + w - 66, top - 2.4 * M, 26, 2.4 * M, GOLD, "#6a4a00", 2)
    T(x + w - 53, top - 2.4 * M - 6, "그림", 11, "middle", "bold", "#6a4a00")
    for (px, c, t) in ((70, "white", 0), (96, "black", 10), (122, "white", -8), (148, "black", 0), (174, "white", 6), (200, "black", -6), (226, "white", 0)):
        pawn(x + px, top, 0.9 * M, c, t)
    pawn(x + 40, base - 4, 0.9 * M, "black", -70)
    arrow(x + 66, top - 18, x + 46, top - 2, RED, 1.8, 7)
    T(x + 14, y + 8, "닫힌 13.6초 — 열두 명이 그림 앞 단(깊이 3 m)에 모인다.", 11, fill=MUTED)
    T(x + 14, base + 18, "단 끝에서 밀려 내려가면 계단부터 다시 — 문 앞 자리를 잃는다", 11, fill=RED)
    clash(x + 150, top - 22, 54)

def sc_altar_open(x, y, w, h):
    base = y + h - 40
    predella(x, w, base)
    top = base - 1.2 * M
    R(x + w - 66, top - 2.4 * M, 26, 2.4 * M, "#2b2118")
    R(x + w - 66, top - 4, 26, 4, GOLD, "#6a4a00", 1)
    T(x + w - 72, top - 2.4 * M + 10, "열린 문", 11, "end", "bold", "#8a6a10")
    for (px, c, t) in ((130, "white", 20), (156, "black", 24), (184, "white", 14), (212, "black", 18), (240, "white", 0)):
        pawn(x + px, top, 0.9 * M, c, t)
    pawn(x + w - 53, top - 4, 0.8 * M, "black")
    arrow(x + w - 53, top - 36, x + w - 53, y + 58, RED, 2, 8)
    T(x + w - 62, y + 52, "그림 머리에 서 있으면", 11, "end", "bold", RED)
    T(x + w - 62, y + 68, "올라갈 때 9.2 m 처마까지 3초", 11, "end", fill=RED)
    T(x + 14, y + 8, "그림이 단 밑 틈으로 3초 만에 내려가고, 4.4초 지나갈 수 있다.", 11, fill=MUTED)
    T(x + 14, base + 18, "한 문으로 몰린다 · 그림 머리 위에서는 서로 밀어 떨어뜨린다", 11, fill=INK)

def sc_gallery(x, y, w, h):
    base = y + h - 24
    floor_line(x, w, base)
    gy = base - 132
    R(x + w * 0.45, gy, w * 0.55 - 10, 10, "#d8c9a6", "#8f8577", 1)
    R(x + w * 0.45, gy, 8, base - gy, "#cbbfa8", "#8f8577", 1)
    for i in range(4):
        R(x + w * 0.70 + i * 20, gy - 28, 4, 28, "#b9ad97")
    Lp([(x + w * 0.70, gy - 28), (x + w * 0.70 + 64, gy - 28)], "#8f8577", 3)
    T(x + w * 0.70 + 32, gy - 34, "옆 칸의 난간", 10, "middle", fill=MUTED)
    pawn(x + w * 0.52, gy, 0.85 * M, "black", 0)
    pawn(x + w * 0.45 - 14, gy + 30, 0.85 * M, "white", -60)
    arrow(x + w * 0.52 - 8, gy - 16, x + w * 0.45 - 4, gy - 6, RED, 1.8, 7)
    Lp([(x + w * 0.45 - 26, gy + 40), (x + w * 0.45 - 26, base - 4)], RED, 1.4, "4,3")
    T(x + w * 0.45 - 32, gy + 80, "9 m 아래 신랑으로", 11, "end", "bold", RED)
    T(x + w * 0.45 - 32, gy + 96, "→ 회랑 처음에서 다시", 11, "end", fill=RED)
    T(x + 14, y + 8, "북쪽 회랑은 기둥 사이마다 난간이 있고, 세 칸만 비어 있다.", 11, fill=MUTED)
    T(x + 14, y + 24, "미는 사람도 같은 가장자리에 선다 — 되밀리면 같이 떨어진다.", 11, fill=INK)
    clash(x + w * 0.49, gy - 20, 30)

def wedge(x0, base, length, rise):
    Pg([(x0, base), (x0 + length, base), (x0 + length, base - rise)], "#ddc9ee", PURPLE, 2)
    for i in range(1, 4):
        fx = x0 + length * i / 4
        Lp([(fx, base), (fx, base - rise * i / 4)], "#b79bd0", 1)

def sc_bellows_pump(x, y, w, h):
    base = y + h - 40
    floor_line(x, w, base)
    R(x + 254, base - 2.4 * M, 70, 2.4 * M, "#e4dccb", "#8f8577", 1)
    T(x + 289, base - 2.4 * M - 6, "다음 층 +2.4 m", 11, "middle", fill=MUTED)
    wedge(x + 104, base, 150, 2.4 * M)
    R(x + 40, base - 8, 50, 8, "#9c7a4a", "#5a3d20", 1)
    pawn(x + 65, base - 28, 0.9 * M, "white")
    arrow(x + 65, base - 64, x + 65, base - 40, INK, 2)
    T(x + 65, base + 18, "발판 — 네 번 밟기", 11, "middle", "bold")
    pawn(x + 200, base - 1.45 * M, 0.9 * M, "white", -14)
    T(x + 14, y + 8, "밟을 때마다 쐐기 끝이 1/4씩 오른다.", 11, fill=MUTED)
    T(x + 14, y + 24, "다 차면 4초 버티고, 4초에 걸쳐 꺼진다.", 11, fill=MUTED)
    T(x + 14, y + 40, "오르간이 그 바람으로 운다 — 꺼지면 음악이 끊긴다.", 11, fill=MUTED)

def sc_bellows_steal(x, y, w, h):
    base = y + h - 40
    floor_line(x, w, base)
    R(x + 254, base - 2.4 * M, 70, 2.4 * M, "#e4dccb", "#8f8577", 1)
    wedge(x + 104, base, 150, 2.4 * M * 0.85)
    R(x + 40, base - 8, 50, 8, "#9c7a4a", "#5a3d20", 1)
    pawn(x + 58, base - 8, 0.9 * M, "white", 0)
    T(x + 58, base + 18, "밟아 준 사람", 11, "middle", fill=MUTED)
    pawn(x + 236, base - 2.0 * M, 0.9 * M, "black", -10)
    T(x + 236, base - 2.0 * M - 40, "먼저 올라탄 상대", 11, "middle", "bold", RED)
    R(x + 96, base - 34, 8, 26, "#3d2257")
    pawn(x + 124, base - 10, 0.9 * M, "white", -72)
    arrow(x + 140, base - 22, x + 108, base - 24, "#3d2257", 2, 7)
    T(x + 14, y + 8, "무임승차 · 꺼뜨리기 · 밀어내기 — 꺼뜨린 사람도 다시 밟아야 한다.", 11, fill=MUTED)
    T(x + 14, y + 24, "바람 빼기 레버에 다이빙 → 1초 만에 꺼짐(6초 동안 다시 안 됨)", 11, fill="#3d2257", weight="bold")
    clash(x + 180, base - 1.5 * M, 40)

def console_face(x, top, w, pulled=(), gold=()):
    R(x, top, w, 1.6 * M, "#b18652", "#5e3410", 1.5)
    ks = []
    for i in range(2):
        kx, ky = x + w * (0.3 + 0.4 * i), top + 0.8 * M
        if i in pulled:
            R(kx - 4, ky - 8, 30, 16, "#8a5a26", "#3a220a", 1)
            C(kx + 26, ky, 11, "#efe2c4", "#c9a227" if i in gold else "#3a220a", 3.5 if i in gold else 1.2)
        else:
            C(kx, ky, 11, "#efe2c4", "#3a220a", 1.2)
        ks.append((kx, ky))
    return ks

def sc_console_choose(x, y, w, h):
    base = y + h - 36
    floor_line(x, w, base)
    R(x + 20, base - 1.6 * M, 70, 1.6 * M, "#c9a77a", "#5e3410", 1)
    R(x + 90, base - 1.6 * M, 230, 1.6 * M, "#c19c6c", "#5e3410", 1)
    ks = console_face(x + 90, base - 3.2 * M, 230)
    floor = base - 1.6 * M
    pawn(x + 112, floor, 0.9 * M, "white")
    pawn(x + 142, floor, 0.9 * M, "black", 10)
    pawn(x + 170, floor, 0.9 * M, "white", -6)
    for kx, ky in ks:
        T(kx, ky + 6, "?", 16, "middle", "bold", RED)
    T(x + 14, y + 8, "단 하나(폭 8 m · 깊이 2.5 m)에 음전 손잡이 둘, 겉은 같다.", 11, fill=MUTED)
    T(x + 14, y + 24, "먼저 매달린 사람이 값을 치른다 — 버티면 밀려 아래 단으로.", 11, fill=INK)
    clash(x + 142, floor - 18, 40)

def sc_console_wrong(x, y, w, h):
    base = y + h - 36
    floor_line(x, w, base)
    R(x + 40, base - 1.6 * M, 280, 1.6 * M, "#c19c6c", "#5e3410", 1)
    ks = console_face(x + 90, base - 3.2 * M, 230, pulled=(0,))
    kx, ky = ks[0]
    pawn(x + 72, base - 1.6 * M + 8, 0.9 * M, "black", -120)
    add(f'<path d="M {x + 312},{ky - 26} C {x + 262},{ky - 78} {x + 186},{ky - 66} {x + 140},{ky - 24}" fill="none" stroke="#c46a1d" stroke-width="16" stroke-linecap="round"/>')
    add(f'<path d="M {x + 150},{ky - 32} l -12,9" stroke="#fff6e8" stroke-width="10" stroke-linecap="round"/>')
    T(x + 258, ky - 74, "여우 꼬리!", 13, "middle", "bold", "#c46a1d")
    arrow(x + 120, ky - 6, x + 70, ky + 24, RED, 2, 8)
    T(x + 14, y + 8, "다 당긴 순간 옆 기둥에서 꼬리가 튀어나와 친다(놓기 맞기).", 11, fill=MUTED)
    T(x + 14, base + 18, "연주대 발치로 날려 가 무리 속에 떨어진다 — 2.5 ~ 8.5초", 11, fill=RED)

def sc_console_trace(x, y, w, h):
    base = y + h - 36
    floor_line(x, w, base)
    R(x + 40, base - 1.6 * M, 280, 1.6 * M, "#c19c6c", "#5e3410", 1)
    ks = console_face(x + 90, base - 3.2 * M, 230, pulled=(0, 1), gold=(1,))
    (k0x, k0y), (k1x, k1y) = ks
    add(f'<path d="M {k0x + 26},{k0y + 10} C {k0x + 30},{k0y + 40} {k0x + 14},{k0y + 50} {k0x + 22},{k0y + 70}" fill="none" stroke="#c46a1d" stroke-width="12" stroke-linecap="round"/>')
    T(k0x + 24, base + 18, "늘어진 꼬리 · 붉은 술 = 장난 음전", 11, "middle", "bold", RED)
    T(k1x + 26, k1y - 48, "금테 디딤 = 참 음전", 11, "middle", "bold", "#a07800")
    pawn(k1x + 26, k1y - 11, 0.9 * M, "white")
    T(x + 14, y + 8, "빠진 손잡이 둘이 그 판 내내 남는다 — 발치에서도 보인다.", 11, fill=MUTED)
    T(x + 14, y + 24, "뒤에 온 사람은 금테 디딤을 잡고 곧장 오른다(단마다 약 1.5초).", 11, fill=MUTED)

def sc_tribune(x, y, w, h):
    base = y + h - 36
    floor_line(x, w, base)
    R(x + 30, base - 1.4 * M, w - 60, 1.4 * M, GOLD, "#6a4a00", 1.5)
    R(x + w - 90, base - 4.0 * M, 54, 2.6 * M, "#2b2118")
    T(x + w - 63, base - 4.0 * M - 6, "국왕의 문 2.4 m", 11, "middle", "bold", "#6a4a00")
    R(x + 46, base - 3.0 * M, 34, 1.6 * M, "#b23a3a", "#6a1a1a", 1)
    T(x + 63, base - 3.0 * M - 6, "국왕의 의자", 10, "middle", fill="#6a1a1a")
    for (px, c, t) in ((150, "white", 10), (176, "black", 16), (204, "white", 20), (228, "black", 8)):
        pawn(x + px, base - 1.4 * M, 0.9 * M, c, t)
    T(x + 14, y + 8, "국왕석 앞쪽은 신랑으로 열려 있다 — 밀리면 18 m 아래.", 11, fill=MUTED)
    T(x + 14, y + 24, "건넌 자리(국왕석)에 체크포인트 — 마지막 몸싸움은 문 앞에서.", 11, fill=MUTED)
    clash(x + 190, base - 1.4 * M - 18, 40)

def to_png(target, scale):
    import subprocess
    browsers = [r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe", r"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
                r"C:\Program Files\Google\Chrome\Application\chrome.exe", "/usr/bin/chromium", "/usr/bin/google-chrome"]
    found = [b for b in browsers if os.path.exists(b)]
    if not found:
        sys.exit("no Edge or Chrome found for the PNG; the SVG is written")
    png = os.path.splitext(target)[0] + ".png"
    subprocess.run([found[0], "--headless", "--disable-gpu", "--hide-scrollbars", "--force-device-scale-factor=%g" % scale,
                    "--window-size=%d,%d" % (W, H), "--screenshot=" + png, "file:///" + os.path.abspath(target).replace("\\", "/")],
                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=120)
    print("drawn %s" % png if os.path.exists(png) else "the browser wrote no PNG")

if __name__ == "__main__":
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    text, res = tables()
    print(text)
    if len(args) > 1:
        with io.open(args[1], "w", encoding="utf-8") as f:
            f.write("# chapel_concept_sketch.py output (R1131) - hand counts and a flow model; nobody has run the section\n\n" + text + "\n")
    if args:
        sheet(args[0], res)
        print("drawn", args[0])
        if "--png" in sys.argv:
            to_png(args[0], 2 if "--x2" in sys.argv else 1)

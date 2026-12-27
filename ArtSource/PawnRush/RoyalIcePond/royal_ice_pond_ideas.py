# 1-6 Royal Ice Pond (R1120) - the device step on structure B (the user's pick, 2026-12-20: "B로 진행").
# One place for the device ideas, the catch-up candidates, the hand time budget and the flow model (the fun check).
# The way, the beats and the heights come from royal_ice_pond_options.json (option B) - not copied here.
# Nobody has run any of this: the times are hand estimates and a small model.
#
#   python royal_ice_pond_ideas.py [ideas.svg catchup.svg]
# writes royal_ice_pond_ideas_numbers.txt (CRLF) next to this script and, given two paths, the two sheets.
import io, json, math, os, random, re, sys
from heapq import heappush, heappop

HERE = os.path.dirname(os.path.abspath(__file__))

# ---------------------------------------------------------------- the numbers (one place)
RUN, CLIMB, TOP_OUT = 2.5, 1.2, 0.45        # m/s, m/s, s - skill references/numbers.md
SLED, BELLY = 6.0, 4.0                      # m/s on the sled run (a guess), belly-sliding down it without a sled (a guess)
WATER = 5.0                                 # WaterZone respawn delay
CROWD = 1.12                                # twelve people, the skill's congestion factor
LEAD = 10.0                                 # the leader enters the catch-up 10 s ahead
SECTION = 155.0                             # about the section time, to give the leader's loss as a share

SLED_EVERY, SLED_SEATS, BOARD = 2.0, 4, 1.0  # ① a sled leaves the start every 2 s, four seats, 1 s to get in

# per stretch (the stretch from beat k to the next belongs to k): the devices met there with the recommended pick -
# (code, the device's share once everything is known (s), the chance to fail, the cost of a fail (s))
#   1 sled start     : waiting for a seat + getting in; shoved out -> belly slide, about 2 s later (flow_sim models it)
#   2 saw            : waiting for the saw, then jumping the 2 m strip it opened; short -> water
#   3 carousel       : waiting for a handle + half a turn; let go too early or late -> into the cut lane, water
#   4 floes, eaves, glazed bridge: waiting for a floe; waiting for the snow sweep; waiting for the sand on the bridge -
#                      off a floe or hit by snow -> water; caught by the glaze -> slid back down to the pavilion roof
#   6 catch-up A     : the ribs are walked, not run (the hatches themselves: flow_sim)
#   7 lattice        : waiting for a sled carrier to pass; swept -> down on the bank
DEVICES = {1: [("가", 2.5, 0.30, 2.0)],
           2: [("다", 6.0, 0.30, WATER + 3.0)],
           3: [("마", 6.0, 0.30, WATER + 3.0)],
           4: [("바", 5.0, 0.30, WATER + 2.0), ("사", 3.0, 0.25, WATER + 2.0), ("아", 3.0, 0.30, 4.0)],
           6: [],
           7: [("파", 3.0, 0.20, 5.0)]}
STRETCH_NAME = ["입구 → ① 썰매 언덕", "① → ② 톱 레일", "② → ③ 스케이트 마당", "③ → ④ 정자 물길", "④ → ⑤ 처마 · 돌다리",
                "⑤ → ⑥ 동쪽 둑 · 둔덕", "⑥ → ⑦ 반입 구멍 · 둑", "⑦ → 출구 탑 · 갑판"]
STRETCH_SHORT = ["입구", "① 썰매", "② 톱", "③ 회전 틀", "④ 조각 · 처마 · 다리", "⑤ 둑", "⑥ 구멍", "⑦ 탑"]
DEVICE_LABEL = {1: "가 썰매 사슬과 출발대", 2: "다 얼음 톱 - 갈라지는 띠", 3: "마 스케이트 회전 틀",
                4: "바 떠도는 얼음 조각 · 사 처마의 눈 쓸기 · 아 얼음물 뿌리개", 5: "쉼 - 동쪽 둑, 둔덕 앞 체크포인트",
                6: "따라붙는 구간 A 반입 구멍의 짚 거적", 7: "파 격자와 지나가는 썰매"}
ADDED = {2: 15.0, 3: 15.0}                  # metres the ice band would grow (question 2): the saw field and the skating yard

# ⑥ catch-up A - the ice house hatches: five rows of two straw mats, one in each row over an open hatch
HATCH_ROWS, HATCH_STEP = 5, 1.2             # rows, seconds from rib to rib
HATCH_FALL = 3.5                            # sliding in, down the store's chute and out of the loading door
HATCH_BACK = 2.0                            # walking from the door back up to the first rib
RIB_GAP = 1.5                               # metres from rib to rib: running would take RIB_GAP / RUN
RIB_SLOW = HATCH_ROWS * (HATCH_STEP - RIB_GAP / RUN)   # what the rib walk costs over running, hatches known


def hatch_cost(row):
    return HATCH_FALL + HATCH_BACK + HATCH_STEP * row


# ---------------------------------------------------------------- the way (option B of the structure step)
def load_b():
    with io.open(os.path.join(HERE, "royal_ice_pond_options.json"), encoding="utf-8") as f:
        return json.load(f)["options"][1]


def stretches():
    # entry -> ① -> ... -> ⑦ -> exit: metres run, metres climbed by hand, metres ridden; the stretch from beat k belongs to k
    o = load_b()
    way = o["way"]
    rides = {a for a, _b in o["check"]["rides"]}
    hand = set(o["check"]["climbs_by_hand"])
    stops = [0] + [i for i, _ in o["beats"]] + [len(way) - 1]
    out = []
    for k, (s0, s1) in enumerate(zip(stops, stops[1:])):
        run = climb = ride = 0.0
        for i in range(s0, s1):
            a, b = way[i], way[i + 1]
            d = math.sqrt(sum((b[j] - a[j]) ** 2 for j in range(3)))
            if i in rides:
                ride += d
            elif i + 1 in hand:
                climb += b[1] - a[1]
            else:
                run += d
        out.append({"k": k, "run": run, "climb": climb, "ride": ride})
    return out


def budget(added=False):
    rows, total = [], 0.0
    for s in stretches():
        k = s["k"]
        run = s["run"] + (ADDED.get(k, 0.0) if added else 0.0)
        t_run = run / RUN
        t_up = (s["climb"] / CLIMB + TOP_OUT) if s["climb"] else 0.0
        t_ride = s["ride"] / SLED
        dev = sum(d[1] for d in DEVICES.get(k, [])) + (RIB_SLOW if k == 6 else 0.0)
        fail = sum(d[2] * d[3] for d in DEVICES.get(k, []))
        rows.append((k, run, t_run, t_up, t_ride, dev, fail))
        total += t_run + t_up + t_ride + dev + fail
    return rows, total


# ---------------------------------------------------------------- following (the two-runner model of catch-up.md)
def dist_pairs(costs):
    # one right of two in each row, the leader wrong half the time: [(time lost, p)]
    out = []
    n = len(costs)
    for mask in range(1 << n):
        out.append((sum(costs[i] for i in range(n) if mask >> i & 1), 0.5 ** n))
    return out


def dist_one_of(ms, cost):
    # one right among m at each stage; the leader tries them in a random order: wrong 0 .. m-1 times, evenly
    d = {0: 1.0}
    for m in ms:
        nd = {}
        for k, p in d.items():
            for j in range(m):
                nd[k + j] = nd.get(k + j, 0.0) + p / m
        d = nd
    return [(k * cost, p) for k, p in d.items()]


def follow(dist, lead=LEAD):
    gap = sum(p * max(0.0, lead - lost) for lost, p in dist)
    caught = sum(p for lost, p in dist if lost >= lead)
    never = sum(p for lost, p in dist if lost == 0)
    alone = sum(p * lost for lost, p in dist)
    buckets = [0.0, 0.0, 0.0, 0.0]          # the lead left on the way out: 0 s, under 3 s, 3 - 6 s, 6 - 10 s
    for lost, p in dist:
        left = max(0.0, lead - lost)
        buckets[0 if left <= 0 else 1 if left < 3 else 2 if left < 6 else 3] += p
    return gap, caught, never, alone, buckets


CATCH_DIST = {"A": dist_pairs([hatch_cost(r) for r in range(HATCH_ROWS)]),
              "B": dist_pairs([6.0] * 5),
              "C": dist_one_of([3, 3], 7.0)}
CATCH = {k: follow(v) for k, v in CATCH_DIST.items()}


# ---------------------------------------------------------------- flow model (the fun check)
ROUNDS = 300


def flow_sim(n, hidden=True, rounds=ROUNDS, seed=1120):
    # n pawns start together (0 - 3 s apart: this is the first section of a round). Each has a running speed
    # (x0.9 - 1.1) and a device skill (device share x0.6 - 1.4, chance to fail x the same); every device shakes it x0.7 - 1.3.
    # ① boards the next sled with a free seat (or belly-slides if that is more than 2 s away), ⑥ plays the hidden hatches:
    # whoever steps on a mat first shows the row to everyone after (the open hatch's mist, the footprints).
    rnd = random.Random(seed)
    st = stretches()
    keys = ("median", "spread6", "spread_out", "first_wrong", "sled_wait", "third6", "third_out")
    res = {k: [] for k in keys}
    first_kept = belly = 0
    for _ in range(rounds):
        speed = [rnd.uniform(0.9, 1.1) for _ in range(n)]
        skill = [rnd.uniform(0.6, 1.4) for _ in range(n)]
        t = [rnd.uniform(0.0, 3.0) for _ in range(n)]
        start = list(t)

        def stretch(i, k):
            s = st[k]
            dt = s["run"] / (RUN * speed[i]) + ((s["climb"] / CLIMB + TOP_OUT) if s["climb"] else 0.0)
            for _code, dev, p, c in DEVICES.get(k, []) if k not in (1, 6) else []:
                dt += dev * skill[i] * rnd.uniform(0.7, 1.3)
                if rnd.random() < min(0.9, p * skill[i]):
                    dt += c
            return dt

        for i in range(n):
            t[i] += stretch(i, 0)
        phase = rnd.uniform(0.0, SLED_EVERY)
        seats = {}
        for i in sorted(range(n), key=lambda j: t[j]):
            ready = t[i] + BOARD * skill[i]
            if rnd.random() < min(0.9, DEVICES[1][0][2] * skill[i]):
                ready += 1.0             # shoved out of the first sled's door
            k = math.ceil((ready - phase) / SLED_EVERY)
            while seats.get(k, 0) >= SLED_SEATS:
                k += 1
            leave = phase + k * SLED_EVERY
            if leave - ready > 2.0:      # quicker to belly-slide
                belly += 1
                t[i] = ready + st[1]["ride"] / BELLY + st[1]["run"] / (RUN * speed[i])
            else:
                seats[k] = seats.get(k, 0) + 1
                res["sled_wait"].append(leave - t[i])
                t[i] = leave + st[1]["ride"] / SLED + st[1]["run"] / (RUN * speed[i])
        for k in (2, 3, 4, 5):
            for i in range(n):
                t[i] += stretch(i, k)
        at6 = list(t)
        first6 = min(range(n), key=lambda j: at6[j])
        right = [rnd.randrange(2) for _ in range(HATCH_ROWS)]
        known = [not hidden] * HATCH_ROWS
        wrong = [0] * n
        heap = [(at6[i], i, 0) for i in range(n)]
        done = [0.0] * n
        while heap:
            now, i, row = heappop(heap)
            if row == HATCH_ROWS:
                done[i] = now
                continue
            if known[row]:
                heappush(heap, (now + HATCH_STEP, i, row + 1))
                continue
            known[row] = True            # the first to step on a mat in this row shows it to the rest
            if rnd.randrange(2) == right[row]:
                heappush(heap, (now + HATCH_STEP, i, row + 1))
            else:
                wrong[i] += 1
                heappush(heap, (now + HATCH_FALL + HATCH_BACK, i, 0))
        for i in range(n):
            t[i] = done[i] + (st[6]["run"] - HATCH_ROWS * RIB_GAP) / (RUN * speed[i]) + stretch(i, 7)
        times = sorted(t[i] - start[i] for i in range(n))
        a6s, ts = sorted(at6), sorted(t)
        res["median"].append(times[n // 2])
        res["spread6"].append(a6s[-1] - a6s[0])
        res["spread_out"].append(ts[-1] - ts[0])
        res["third6"].append(a6s[2] - a6s[0])
        res["third_out"].append(ts[2] - ts[0])
        res["first_wrong"].append(wrong[first6])
        first_kept += 1 if min(range(n), key=lambda j: t[j]) == first6 else 0
    avg = lambda xs: sum(xs) / max(len(xs), 1)
    out = {k: avg(res[k]) for k in keys}
    out.update(first_kept=first_kept / float(rounds), belly=belly / float(rounds * n), sled_wait_max=max(res["sled_wait"]))
    return out


FLOW = {(n, h): flow_sim(n, h) for n in (12, 6) for h in (True, False)}


# ---------------------------------------------------------------- the ideas (words) - scenes are drawn below
# (code, name, beat, recommended, who/what, the pawn, the warning on the floor, the catch)
IDEAS = [
    ("가", "썰매 사슬과 출발대", "① 썰매 언덕", True,
     "끌어올림 사슬이 빈 4인 썰매를 언덕(6.6 m) 위 출발대로 줄줄이 올린다. 2초마다 걸쇠가 풀려 한 대씩 미끄럼판으로 내려간다",
     "출발대의 썰매에 뛰어들어 얼음까지 실려 간다(타기). 자리가 없으면 배로 미끄러져 내려간다(약 2초 늦다)",
     "걸쇠가 풀리기 전 출발대 종이 울리고 썰매가 덜컹 움찔한다",
     "출발 직후 열두 명이 넷 자리에 몰린다 — 이것이 첫 그림이다. 흐름 모델에서 열두 명 중 약 30 %가 배로 내려간다"),
    ("나", "배로 미끄럼판", "① 썰매 언덕", False,
     "송풍 풍차가 축제용 눈을 미끄럼판에 날려 눈 더미를 쌓았다 허문다",
     "다이빙해 배로 미끄러지며 눈 더미를 피해 방향을 튼다(다이빙)",
     "날개가 빨라지면 판 위에 눈가루 띠가 먼저 깔린다",
     "따로는 출발이 심심하다 — 가에서 '썰매를 놓쳤을 때'로 같이 쓴다"),
    ("다", "얼음 톱 — 갈라지는 띠", "② 톱 레일", True,
     "얼음판을 비스듬히 가로지른 레일 둘 위를 둥근 톱 수레가 오간다. 톱이 지나간 자리를 따라 폭 2 m 띠가 갈라져 기울고, 4초 뒤 떠올라 다시 붙는다",
     "톱이 지나간 뒤 열린 띠(2 m)를 전력으로 뛰어넘거나 띠가 붙기를 기다린다(점프). 얼음 위라 미리 늦춰야 선다",
     "톱 앞으로 흰 금이 레일을 따라 번지고 얼음 가루가 튄다",
     "얼굴은 톱이 아니라 '발밑이 갈라진다'. 수레에 닿으면 밀려난다. 얼음 위 미끌미끌은 국왕 집무실 잉크의 코드(ISlipReceiver)"),
    ("라", "떠나가는 얼음 칸", "② 톱 레일", False,
     "권양기 사슬의 갈고리가 톱이 잘라 둔 칸을 하나씩 물길로 끌어간다",
     "떠나는 칸에서 남은 칸으로 뛰어 건넌다(점프)",
     "갈고리가 걸린 칸 둘레로 물이 스며 검게 젖는다",
     "④의 얼음 조각과 같은 '떠 있는 바닥 건너기' — 둘 가운데 하나만"),
    ("마", "스케이트 회전 틀", "③ 스케이트 마당", True,
     "송풍 풍차의 축이 손잡이 여섯 달린 회전 틀(지름 12 m)을 늘 돌린다(한 바퀴 8초). 틀 바깥은 잘라 낸 물길(6.5 m)이다",
     "손잡이에 매달려 돌다가 놓아 물길 건너 얼음으로 날아간다(잡기 · 놓기)",
     "놓을 자리를 알리는 금빛 화살표가 틀 밖 얼음에 칠해져 있다",
     "놓을 때 틀의 빠르기를 이어받아야 날아간다 — 회색 상자에서 먼저 본다(안 되면 팔을 물길 너머까지 늘여 그 위에서 놓기). 대연회장 왈츠와 '잡고 돌기'가 닮았고, 놓아서 날아가는 것이 다르다"),
    ("바", "떠도는 얼음 조각", "④ 정자 물길", True,
     "송풍 풍차가 정자 둘레 물길(6 m)의 물을 밀어, 톱이 잘라 낸 조각(2 × 2 m)들이 천천히 정자를 돈다",
     "다가오는 조각으로 뛰어 건너고, 둘이 서면 기우는 조각 위에서 버틴다(점프 · 균형)",
     "조각이 기울기 전 가장자리로 물이 찰랑 넘친다",
     "수로 정원의 출렁 발판과 갈래가 같다 — 여기는 조각이 흘러가고 미끄럽다"),
    ("사", "처마의 눈 쓸기", "④ 정자 처마", True,
     "정자 지붕 마루의 레일을 눈 쓸개 수레가 오가며 처마 끝으로 눈을 밀어 떨어뜨린다",
     "눈이 쏟아진 직후 처마(3 m)를 잡고 오른다(벽타기)",
     "쓸개가 다가오면 처마 끝에서 눈가루가 먼저 흩날린다",
     "맞으면 물길로 떨어진다(5초 + 2초). 벽타기가 '눈 치우는 지붕 오르기'가 된다"),
    ("아", "얼음물 뿌리개 — 빙판 다리", "⑤ 아치 돌다리", True,
     "다리 위 쇠 레일의 뿌리개 수레가 축제 미끄럼판을 만들려고 다리 위쪽 절반에 물을 뿌려 얼린다. 뒤따르는 모래 수레가 모래를 뿌리면 다시 밟힌다(한 번 8초)",
     "모래가 깔린 틈에 오르막을 뛰어오른다(박자 · 달리기). 빙판에 걸리면 정자 지붕까지 미끄러져 되밀린다",
     "뿌리개 앞으로 물안개 줄이 다리를 타고 먼저 내려온다",
     "빙판 비탈에서 미끄러져 내려가는 힘은 새 코드(미끌미끌에 비탈 밀기를 더함). 난간 없는 폭 4 m라 밀면 물로"),
    ("자", "크레인이 나르는 덩어리", "⑤ 아치 돌다리", False,
     "집게 크레인이 다 떠 간 물에서 덩어리를 집어 다리 위로 휘돌려 창고로 옮긴다",
     "그림자를 보고 엎드려 밑으로 지나거나 기다린다(다이빙 · 피하기)",
     "덩어리 그림자가 다리 바닥에 먼저 진다",
     "마차뜰의 목재 크레인(휩쓰는 것)과 같은 갈래"),
    ("차", "송풍 풍차의 눈바람", "⑤ 아치 돌다리", False,
     "다리 옆 송풍 풍차가 몇 초마다 다리를 가로질러 눈바람을 분다",
     "축제 깃발 판 뒤에 숨어 돌풍을 넘기고 달린다(숨기 · 박자)",
     "돌풍 전 눈가루 띠가 다리를 가로질러 흐른다",
     "대계단 · 금고실의 바람과 같은 갈래"),
    ("카", "홈을 타고 내려오는 덩어리", "⑤ 아치 돌다리", False,
     "크레인이 다리 꼭대기에 덩어리를 내려놓으면 가운데 얼음 홈을 타고 정자 쪽으로 미끄러져 내려온다",
     "거슬러 오르며 뛰어넘거나 홈 옆으로 비킨다(점프 · 피하기)",
     "크레인 종이 울리고 홈에 녹은 물이 먼저 흘러내린다",
     "대계단의 굴러오는 석상(그 구간의 얼굴)과 같은 갈래. 컨셉의 '홈통 거슬러 오르기' 씨앗"),
    ("타", "사슬 걸이 매달리기", "⑦ 활강대 탑", False,
     "썰매 끌어올림 사슬이 탑 옆을 돌며 빈 썰매 걸이를 갑판으로 올린다",
     "걸이를 잡고 매달려 4.4 m를 실려 오른다(매달리기)",
     "걸이가 내려오기 전 사슬이 철컥 하고 멈칫한다",
     "③ 회전 틀과 '잡고 실려 가기'가 겹친다"),
    ("파", "격자와 지나가는 썰매", "⑦ 활강대 탑", True,
     "같은 사슬이 탑 격자 바로 옆으로 빈 썰매를 6초마다 끌어올린다",
     "썰매가 지나간 틈에 격자(4.4 m, 약 4초)를 오른다(벽타기 · 박자). 쓸리면 둑으로 떨어진다",
     "썰매가 올 줄의 격자에 사슬 그림자가 먼저 내려온다",
     "④ 처마와 같은 '박자 맞춰 오르기'(사이에 세 비트). 따라붙는 구간 바로 뒤라 무리가 조금 다시 벌어진다"),
]

CATCHUPS = [
    ("A", "빙고 반입 구멍의 짚 거적", "⑥ 얼음 창고 둔덕", True,
     "얼음 창고 둔덕의 둥근 지붕에 덩어리를 넣는 반입 구멍이 다섯 줄 × 둘 있다. 얼음꾼들이 구멍마다 눈 덮인 짚 거적을 덮어 두었고, 줄마다 하나는 열린 구멍 위다(판마다 씨앗). 줄 사이는 돌 갈비(폭 1 m)다",
     "거적이 처지며 창고 속으로 빠져, 안의 덩어리 홈통을 타고 둔덕 발치 반입문으로 덩어리와 함께 밀려 나온다. 약 %.1f ~ %.1f초(뒤 줄일수록 더)" % (hatch_cost(0), hatch_cost(HATCH_ROWS - 1)),
     "빠진 자리의 열린 구멍에서 찬 김이 3 ~ 4 m 기둥으로 그 판 내내 솟는다(빛 · 김은 코드) — 다리 · 동쪽 둑 · 얼음판에서 보인다. 맞은 거적엔 밟은 자국이 검게 남는다",
     "돌 갈비 위 — 갈비마다 둘 ~ 셋. 무리는 둔덕 앞 체크포인트에서 뭉친다",
     "유리 징검다리처럼 둘 가운데 하나를 다섯 번 고르는 꼴. 틀리는 방식(떨어져 끝나지 않고 덩어리와 함께 길로 밀려 나와 뒷무리와 엉킴) · 흔적(멀리서 보이는 김 기둥, 닫히지 않음) · 고르는 자리(둥근 지붕의 갈비)가 다르다"),
    ("B", "속 녹은 덩어리 계단", "⑥ 얼음 창고 둔덕", False,
     "크레인이 둔덕 옆에 덩어리를 쌓아 계단(다섯 단, 단마다 둘)을 놓았다. 단마다 하나는 속이 썩은 봄 얼음이다",
     "밟으면 와르르 진창이 되어 둔덕 비탈을 타고 발치까지 미끄러진다. 약 6초",
     "부서진 자리에 짚 섞인 진창 더미가 그 판 내내 남는다. 서 있는 덩어리가 곧 정답",
     "바로 아래 단 — 한두 명. 무리는 둔덕 발치에서만 뭉친다",
     "국왕 집무실에서 내고 뽑히지 않은 '서류 묶음 탑'과 같은 꼴. 단이 낮아(0.44 m) 밀어 넣기 그림이 덜 나온다"),
    ("C", "썰매 걸이 고르기", "⑦ 활강대 탑", False,
     "탑 발치와 중간 판에 썰매가 셋씩 사슬에 걸려 있다. 자리마다 하나만 걸쇠가 제대로 물려 갑판까지 올라간다(판마다 씨앗)",
     "걸쇠가 미끄러져 썰매째 비탈을 되미끄러져 둑에 엎어진다. 약 7초",
     "엎어진 썰매에 빨간 깃발이 꽂혀 그 판 내내 둑에 남는다. 맞은 걸쇠는 금빛으로 닦여 있다",
     "탑 발치 · 중간 판 — 썰매마다 둘",
     "골라 타기는 국왕 집무실의 갈래 도르래 · 나이트 마구간의 날뛰는 나이트와 같은 갈래. 썰매를 ①에 이어 또 탄다. 셋 중 하나라 뒷사람이 덜 따라잡는다"),
]

CLASH = [
    ("앞 · ① 출발대 문", "썰매 한 대에 넷, 2초마다 — 열두 명이 첫 썰매 문에 몰린다", "문에서 밀어내면 그 사람은 다음 썰매나 배 미끄럼", "밀다가 자기도 썰매를 놓친다", "약 2초"),
    ("가운데 · ② 갈라진 띠 가장자리", "톱이 지나가고 띠가 열리기를 모두 같은 자리에서 기다린다", "열린 띠로 밀어 넣는다", "얼음 위라 미는 사람도 미끄러져 같이 빠진다", "물 5초 + 3초"),
    ("가운데 · ③ 회전 틀 타는 자리", "손잡이 여섯에 열두 명 — 손잡이가 올 자리에 줄을 선다", "손잡이를 잡기 직전에 밀면 놓치고 물길로", "매달린 사람은 맞아도 안 밀린다 — 밀려면 먼저 잡지 않고 서 있어야 한다", "약 3 ~ 8초"),
    ("가운데 · ⑤ 빙판 다리 (폭 4 m, 난간 없음)", "모래가 깔리는 순간 모두 한꺼번에 뛰어오른다", "가장자리로 밀면 물, 빙판에 걸리게 붙잡으면 되밀림", "같은 빙판 위다", "약 4 ~ 6초"),
    ("뒤 · ⑥ 돌 갈비 (고르는 자리)", "다음 줄 거적 앞에서 '네가 먼저 가' 하고 버틴다", "상대를 거적으로 밀어 넣으면 정답이 공짜로 드러난다", "폭 1 m 갈비라 밀다가 자기가 거적에 선다", "약 5.5 ~ 10초"),
]


# ---------------------------------------------------------------- svg helpers (after kings_cabinet_ideas.py)
INK, PAPER, NOTE = "#3a2a1c", "#faf5ea", "#6a5f52"
COL = {"orange": "#e07a2e", "red": "#c0392b", "wood": "#b98a5a", "cream": "#f4ecd8", "stone": "#d9d2c3",
       "slate": "#8796a3", "iron": "#5d5a57", "violet": "#8e6bbf", "gold": "#e0b84a", "keep": "#2f8a4e",
       "ice": "#eaf4f8", "ice_edge": "#9fc3d3", "water": "#a9d3e6", "snow": "#fbfcfd", "brick": "#b5654a",
       "straw": "#d9bf7a", "tan": "#d8c3a0", "mist": "#ffffff", "dark": "#4a3a2c", "turf": "#7a6a52", "glaze": "#cfe9f5"}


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

    def ellipse(self, x, y, rx, ry, fill="none", stroke=INK, sw=1.0, op=1.0):
        self.add('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="%.1f" fill="%s" stroke="%s" stroke-width="%.1f" opacity="%.2f"/>'
                 % (x, y, rx, ry, fill, stroke, sw, op))

    def line(self, x1, y1, x2, y2, stroke=INK, sw=1.4, dash=None, arrow=False):
        d = ' stroke-dasharray="%s"' % dash if dash else ""
        a = ' marker-end="url(#ar)"' if arrow else ""
        self.add('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="%.1f"%s%s/>' % (x1, y1, x2, y2, stroke, sw, d, a))

    def path(self, d, fill="none", stroke=INK, sw=1.4, dash=None, arrow=False, op=1.0):
        da = ' stroke-dasharray="%s"' % dash if dash else ""
        a = ' marker-end="url(#ar)"' if arrow else ""
        self.add('<path d="%s" fill="%s" stroke="%s" stroke-width="%.1f" opacity="%.2f"%s%s/>' % (d, fill, stroke, sw, op, da, a))

    def poly(self, pts, fill="none", stroke=INK, sw=1.2, op=1.0):
        self.add('<polygon points="%s" fill="%s" stroke="%s" stroke-width="%.1f" opacity="%.2f"/>'
                 % (" ".join("%.1f,%.1f" % p for p in pts), fill, stroke, sw, op))

    def text(self, x, y, s, size=12, fill=INK, bold=False, anchor="start"):
        self.add('<text x="%.1f" y="%.1f" font-size="%.1f" fill="%s" font-weight="%s" text-anchor="%s">%s</text>'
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

    def scene(self, fn, x, y, s=1.0):
        self.add('<g transform="translate(%.1f %.1f) scale(%.3f)">' % (x, y, s))
        fn(self, 0, 0)
        self.add('</g>')

    def save(self, path):
        head = ('<svg xmlns="http://www.w3.org/2000/svg" width="%d" height="%d" viewBox="0 0 %d %d" '
                'font-family="Malgun Gothic, Noto Sans KR, sans-serif">' % (self.w, self.h, self.w, self.h))
        defs = ('<defs><marker id="ar" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse">'
                '<path d="M0,0 L10,5 L0,10 z" fill="%s"/></marker></defs>' % INK)
        with open(path, "w", encoding="utf-8", newline="\n") as f:
            f.write(head + defs + '<rect width="100%%" height="100%%" fill="%s"/>' % PAPER + "\n".join(self.out) + "</svg>\n")


# ---------------------------------------------------------------- figures (a scene is 180 x 110, about 9 units a metre)
PS = 0.79                                   # a pawn 1.75 m tall


def pawn(g, x, y, team="w", s=PS):
    fill = "#ffffff" if team == "w" else "#262626"
    g.poly([(x - 6 * s, y), (x + 6 * s, y), (x + 3 * s, y - 11 * s), (x - 3 * s, y - 11 * s)], fill, INK, 1)
    g.circle(x, y - 15 * s, 4.8 * s, fill, INK, 1)


def fallen(g, x, y, team="w", s=PS):
    fill = "#ffffff" if team == "w" else "#262626"
    g.poly([(x - 9 * s, y), (x + 5 * s, y - 6 * s), (x + 7 * s, y - 1 * s), (x - 7 * s, y + 3 * s)], fill, INK, 1)
    g.circle(x + 10 * s, y - 5 * s, 4.5 * s, fill, INK, 1)


def flat(g, x, y, team="w", deg=0.0, s=PS):
    # a pawn lying flat (diving, sliding on the belly, flying), its middle at (x, y)
    fill = "#ffffff" if team == "w" else "#262626"
    g.rot(deg, x, y)
    g.poly([(x - 10 * s, y - 3 * s), (x + 4 * s, y - 5 * s), (x + 4 * s, y + 5 * s), (x - 10 * s, y + 3 * s)], fill, INK, 1)
    g.circle(x + 9 * s, y, 4.6 * s, fill, INK, 1)
    g.end()


def hanging(g, x, y, team="w", s=PS):
    # a pawn hanging from a hand-hold at (x, y)
    fill = "#ffffff" if team == "w" else "#262626"
    g.line(x, y, x, y + 4 * s, INK, 1.4)
    g.circle(x, y + 8 * s, 4.6 * s, fill, INK, 1)
    g.poly([(x - 3 * s, y + 12 * s), (x + 3 * s, y + 12 * s), (x + 6 * s, y + 23 * s), (x - 6 * s, y + 23 * s)], fill, INK, 1)


def top_pawn(g, x, y, team="w", r=3.6):
    g.circle(x, y, r, "#ffffff" if team == "w" else "#262626", INK, 1)


def splash(g, x, y):
    for dx, dy in ((-6, -6), (0, -9), (6, -6)):
        g.line(x, y, x + dx, y + dy, "#5c8fb0", 1.2)
    g.ellipse(x, y + 1, 8, 2.2, "none", "#5c8fb0", 1)


def water(g, x, y, w, h):
    g.rect(x, y, w, h, COL["water"], "#6fa6c2", 0.8)
    for i in range(int(w // 14)):
        g.path("M%.1f,%.1f q3,-2 6,0 t6,0" % (x + 4 + i * 14, y + 5), "none", "#6fa6c2", 0.8)


def ice(g, x, y, w, h=8):
    g.rect(x, y, w, h, COL["ice"], COL["ice_edge"], 1)


def bank(g, x, y, w, h):
    g.rect(x, y, w, h, COL["stone"], "#8f8574", 1)
    g.rect(x, y - 2, w, 2.5, COL["snow"], "#c9d3d8", 0.6)


def block(g, x, y, w=12, h=10, fill=None, rot=0.0):
    if rot:
        g.rot(rot, x + w / 2, y + h / 2)
    g.rect(x, y, w, h, fill or "#dff0f6", "#7fb0c6", 1)
    g.line(x + 2, y + 2, x + w - 3, y + 2, "#ffffff", 1)
    if rot:
        g.end()


def mist(g, x, y, h=34):
    for i in range(5):
        g.ellipse(x + (i % 2) * 3 - 1.5, y - 4 - i * h / 5.0, 4 + i * 1.5, 3.5 + i * 0.7, COL["mist"], "#b9c9d1", 0.7, 0.9)


def tag(g, x, y, s, col=None, size=8.5, anchor="start"):
    g.text(x, y, s, size, col or "#8a3a12", True, anchor)


def frame(g, x, y, title):
    g.rect(x, y, 180, 110, "#ffffff", "#d6cdbd", 0.8, 4)
    g.text(x + 4, y + 11, title, 8.5, NOTE)


# ---------------------------------------------------------------- idea scenes (x, y = the scene's top left)
def hill(g, x, y):
    g.rect(x + 2, y + 100, 176, 8, COL["ice"], COL["ice_edge"], 0.8)
    g.poly([(x + 2, y + 100), (x + 2, y + 44), (x + 70, y + 44), (x + 70, y + 100)], COL["snow"], "#b9c7cf", 1)
    g.path("M%.1f,%.1f L%.1f,%.1f" % (x + 70, y + 46, x + 178, y + 100), "none", COL["wood"], 5)
    g.line(x + 6, y + 100, x + 44, y + 48, COL["violet"], 1.8, "4 3")


def sled(g, x, y, deg=0.0, riders="", col=None):
    if deg:
        g.rot(deg, x, y)
    g.rect(x - 13, y - 6, 26, 6, col or COL["red"], INK, 1)
    g.path("M%.1f,%.1f q-4,0 -4,-5" % (x - 13, y), "none", INK, 1)
    for i, team in enumerate(riders):
        pawn(g, x - 8 + i * 6, y - 6, team, 0.42)
    if deg:
        g.end()


def s_ga1(g, x, y):
    frame(g, x, y, "출발대: 2초마다 한 대, 넷까지")
    hill(g, x, y)
    sled(g, x + 26, y + 72, -54, "", COL["violet"])
    sled(g, x + 56, y + 44, 0, "wbw")
    pawn(g, x + 36, y + 44, "b")
    g.circle(x + 66, y + 30, 3.2, COL["gold"], INK, 0.8)
    g.line(x + 66, y + 33, x + 66, y + 38, INK, 0.8)
    tag(g, x + 96, y + 40, "종 · 덜컹 = 출발")
    tag(g, x + 20, y + 95, "사슬 ↑ 빈 썰매", COL["violet"])


def s_ga2(g, x, y):
    frame(g, x, y, "썰매는 실려 가고, 밀려나면 배로")
    hill(g, x, y)
    sled(g, x + 130, y + 76, 26.5, "wwb")
    flat(g, x + 94, y + 58, "b", 26.5)
    g.line(x + 142, y + 84, x + 160, y + 93, INK, 1, None, True)
    tag(g, x + 6, y + 24, "밀려난 흑: 배로 약 2초 늦게", NOTE)


def s_na1(g, x, y):
    frame(g, x, y, "썰매 없이 다이빙")
    hill(g, x, y)
    flat(g, x + 100, y + 60, "w", 26.5)
    g.ellipse(x + 140, y + 80, 10, 5, COL["snow"], "#b9c7cf", 1)


def s_na2(g, x, y):
    frame(g, x, y, "풍차가 날린 눈 더미에 걸림")
    hill(g, x, y)
    g.ellipse(x + 132, y + 76, 13, 7, COL["snow"], "#b9c7cf", 1)
    fallen(g, x + 128, y + 74, "w")
    g.circle(x + 150, y + 30, 11, "none", COL["iron"], 1.4)
    for a in range(0, 360, 90):
        g.line(x + 150, y + 30, x + 150 + 11 * math.cos(math.radians(a + 20)), y + 30 + 11 * math.sin(math.radians(a + 20)), COL["iron"], 1.4)
    for i in range(4):
        g.circle(x + 140 - i * 4, y + 46 + i * 6, 1.6, "#b9c7cf", "none")


def s_da1(g, x, y):
    frame(g, x, y, "위에서: 톱 뒤로 띠(2 m)가 갈라진다")
    g.rect(x + 2, y + 16, 176, 92, COL["ice"], COL["ice_edge"], 1)
    g.poly([(x + 40, y + 108), (x + 58, y + 108), (x + 96, y + 52), (x + 78, y + 52)], COL["water"], "#6fa6c2", 0.8)
    g.line(x + 49, y + 108, x + 111, y + 16, COL["iron"], 2.4)
    g.line(x + 96, y + 38, x + 104, y + 26, COL["red"], 1.2, "3 2")
    g.rect(x + 82, y + 40, 12, 12, COL["iron"], INK, 1)
    g.circle(x + 88, y + 46, 7, "none", COL["red"], 1.4)
    g.line(x + 96, y + 40, x + 104, y + 28, INK, 1, None, True)
    top_pawn(g, x + 30, y + 80, "w")
    top_pawn(g, x + 24, y + 92, "b")
    g.path("M%.1f,%.1f q20,-14 46,-4" % (x + 34, y + 78), "none", COL["keep"], 1.2, "3 2", True)
    tag(g, x + 112, y + 104, "흰 금 = 톱이 온다", "#8a3a12")


def s_da2(g, x, y):
    frame(g, x, y, "옆에서: 열린 띠를 전력으로 뛰어넘는다")
    water(g, x + 2, y + 86, 176, 22)
    ice(g, x + 2, y + 80, 70, 10)
    ice(g, x + 92, y + 80, 86, 10)
    g.rot(-24, x + 82, y + 88)
    g.rect(x + 72, y + 84, 20, 6, COL["glaze"], COL["ice_edge"], 1)
    g.end()
    flat(g, x + 82, y + 62, "w", -6)
    g.path("M%.1f,%.1f q14,-16 34,2" % (x + 62, y + 76), "none", COL["keep"], 1.2, "3 2", True)
    splash(g, x + 84, y + 96)
    tag(g, x + 4, y + 30, "띠 2 m · 전력 점프 2.5 m", "#2f6f8e")
    tag(g, x + 112, y + 104, "짧으면 물 8초", COL["red"])


def s_ra1(g, x, y):
    frame(g, x, y, "갈고리가 칸을 끌어간다")
    water(g, x + 2, y + 86, 176, 22)
    for dx in (10, 46, 82, 118):
        block(g, x + dx, y + 80, 30, 8, COL["ice"])
    g.line(x + 150, y + 76, x + 178, y + 60, COL["violet"], 2, "4 3")
    g.line(x + 148, y + 82, x + 150, y + 76, COL["iron"], 1.6)
    pawn(g, x + 60, y + 80, "w")
    g.path("M%.1f,%.1f q14,-22 30,0" % (x + 62, y + 66), "none", INK, 1, None, True)


def s_ra2(g, x, y):
    frame(g, x, y, "칸이 떠나면 물로")
    water(g, x + 2, y + 86, 176, 22)
    block(g, x + 10, y + 80, 30, 8, COL["ice"])
    block(g, x + 120, y + 80, 30, 8, COL["ice"])
    splash(g, x + 80, y + 88)
    tag(g, x + 66, y + 76, "물 5초", COL["red"])


def s_ma1(g, x, y):
    frame(g, x, y, "위에서: 매달려 돈다 (한 바퀴 8초)")
    g.rect(x + 2, y + 16, 176, 92, COL["ice"], COL["ice_edge"], 1)
    g.rect(x + 128, y + 16, 22, 92, COL["water"], "#6fa6c2", 0.8)
    cx, cy = x + 66, y + 62
    g.circle(cx, cy, 6, COL["gold"], INK, 1)
    for k in range(6):
        a = math.radians(k * 60 + 15)
        hx, hy = cx + 36 * math.cos(a), cy + 36 * math.sin(a)
        g.line(cx, cy, hx, hy, COL["iron"], 1.6)
        g.circle(hx, hy, 3, COL["orange"], INK, 0.8)
    a = math.radians(15)
    top_pawn(g, cx + 42 * math.cos(a), cy + 42 * math.sin(a), "w")
    a = math.radians(255)
    top_pawn(g, cx + 42 * math.cos(a), cy + 42 * math.sin(a), "b")
    g.path("M%.1f,%.1f A44,44 0 0 0 %.1f,%.1f" % (cx + 44, cy + 14, cx + 30, cy - 34), "none", INK, 1, None, True)
    g.poly([(x + 112, y + 24), (x + 122, y + 30), (x + 112, y + 36)], COL["gold"], INK, 0.8)
    tag(g, x + 4, y + 104, "물길 6.5 m →", "#2f6f8e")


def s_ma2(g, x, y):
    frame(g, x, y, "놓으면 물길 건너로 날아간다")
    g.rect(x + 2, y + 16, 176, 92, COL["ice"], COL["ice_edge"], 1)
    g.rect(x + 100, y + 16, 22, 92, COL["water"], "#6fa6c2", 0.8)
    cx, cy = x + 40, y + 62
    g.circle(cx, cy, 30, "none", COL["iron"], 1, 1.0, "3 3")
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (cx + 26, cy - 16, x + 110, y + 26, x + 150, y + 40), "none", COL["keep"], 1.4, "4 3", True)
    top_pawn(g, x + 154, y + 42, "w")
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (cx + 28, cy + 10, x + 90, y + 84, x + 108, y + 90), "none", COL["red"], 1.2, "3 2", True)
    splash(g, x + 110, y + 94)
    tag(g, x + 126, y + 104, "늦으면 물", COL["red"])


def moat_scene(g, x, y):
    water(g, x + 2, y + 86, 130, 22)
    ice(g, x + 2, y + 84, 26, 24)
    g.rect(x + 132, y + 54, 46, 54, COL["brick"], INK, 1)
    g.poly([(x + 124, y + 56), (x + 155, y + 34), (x + 180, y + 40), (x + 180, y + 56)], COL["snow"], INK, 1)
    g.line(x + 124, y + 56, x + 134, y + 56, COL["orange"], 3)


def s_ba1(g, x, y):
    frame(g, x, y, "조각이 정자를 돈다 — 뛰어 건넌다")
    moat_scene(g, x, y)
    block(g, x + 46, y + 82, 22, 6, COL["ice"])
    block(g, x + 90, y + 82, 22, 6, COL["ice"])
    g.line(x + 60, y + 100, x + 90, y + 100, "#2f6f8e", 1, None, True)
    pawn(g, x + 22, y + 84, "w")
    g.path("M%.1f,%.1f q14,-20 32,-4" % (x + 24, y + 70), "none", INK, 1, None, True)
    tag(g, x + 4, y + 30, "물길 6 m · 조각 2 × 2 m", "#2f6f8e")


def s_ba2(g, x, y):
    frame(g, x, y, "둘이 서면 기운다")
    moat_scene(g, x, y)
    g.rot(-16, x + 70, y + 86)
    block(g, x + 58, y + 82, 24, 6, COL["ice"])
    g.end()
    pawn(g, x + 66, y + 82, "w")
    flat(g, x + 84, y + 88, "b", 30)
    splash(g, x + 90, y + 92)
    tag(g, x + 4, y + 30, "가장자리로 물이 먼저 찰랑", "#2f6f8e")


def roof(g, x, y):
    water(g, x + 2, y + 90, 80, 18)
    g.rect(x + 82, y + 66, 96, 42, COL["brick"], INK, 1)
    g.poly([(x + 72, y + 66), (x + 130, y + 30), (x + 180, y + 40), (x + 180, y + 66)], COL["snow"], INK, 1)
    g.line(x + 72, y + 66, x + 84, y + 66, COL["orange"], 3.5)


def s_sa1(g, x, y):
    frame(g, x, y, "눈이 쏟아진 직후 처마(3 m)를")
    roof(g, x, y)
    g.rect(x + 140, y + 26, 16, 8, COL["iron"], INK, 1)
    g.line(x + 140, y + 30, x + 118, y + 38, INK, 1, None, True)
    for i in range(6):
        g.circle(x + 70 + (i % 3) * 4, y + 58 - i * 4, 1.4, "#b9c7cf", "none")
    hanging(g, x + 78, y + 66, "w")
    tag(g, x + 4, y + 30, "눈가루 = 쓸개가 온다")


def s_sa2(g, x, y):
    frame(g, x, y, "맞으면 물길로")
    roof(g, x, y)
    g.ellipse(x + 76, y + 70, 9, 6, COL["snow"], "#b9c7cf", 1)
    flat(g, x + 64, y + 86, "b", 60)
    splash(g, x + 60, y + 92)
    tag(g, x + 4, y + 30, "물 5초 + 2초", COL["red"])


def deck_y(lx):
    t = (lx - 2) / 176.0
    return (1 - t) ** 2 * 80 + 2 * (1 - t) * t * 38 + t ** 2 * 74


def bridge(g, x, y):
    water(g, x + 2, y + 92, 176, 16)
    top = " L".join("%.1f,%.1f" % (x + lx, y + deck_y(lx)) for lx in range(2, 179, 8))
    bot = " L".join("%.1f,%.1f" % (x + lx, y + deck_y(lx) + 7) for lx in range(178, 1, -8))
    g.path("M" + top + " L" + bot + " Z", COL["stone"], INK, 1)
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (x + 18, y + 108, x + 90, y + 36, x + 162, y + 108), "none", "#8f8574", 1)
    g.rect(x + 2, y + deck_y(2) + 7, 14, 108 - deck_y(2) - 7, COL["stone"], INK, 1)
    g.rect(x + 164, y + deck_y(178) + 7, 14, 108 - deck_y(178) - 7, COL["stone"], INK, 1)


def s_a1(g, x, y):
    frame(g, x, y, "모래 틈에 오른다")
    bridge(g, x, y)
    for lx in range(96, 170, 8):
        g.line(x + lx, y + deck_y(lx) - 0.5, x + lx + 6, y + deck_y(lx + 6) - 0.5, COL["glaze"], 3)
    g.line(x + 60, y + 22, x + 176, y + 22, COL["iron"], 2)
    g.rect(x + 104, y + 22, 14, 8, COL["iron"], INK, 1)
    for i in range(5):
        g.line(x + 106 + i * 2.5, y + 31, x + 104 + i * 3, y + 40, "#6fa6c2", 0.9, "2 2")
    g.rect(x + 70, y + 22, 12, 8, COL["tan"], INK, 1)
    for i in range(4):
        g.circle(x + 72 + i * 3, y + 34 + i * 3, 1.0, COL["tan"], "none")
    pawn(g, x + 50, y + deck_y(50), "w")
    pawn(g, x + 36, y + deck_y(36), "b")
    g.path("M%.1f,%.1f q14,-12 32,-14" % (x + 54, y + deck_y(54) - 18), "none", COL["keep"], 1.2, "3 2", True)
    tag(g, x + 120, y + 52, "빙판", "#2f6f8e")
    tag(g, x + 66, y + 19, "모래", NOTE, 8)
    tag(g, x + 104, y + 19, "뿌리개", NOTE, 8)


def s_a2(g, x, y):
    frame(g, x, y, "빙판에 걸리면 되밀린다")
    bridge(g, x, y)
    for lx in range(40, 170, 8):
        g.line(x + lx, y + deck_y(lx) - 0.5, x + lx + 6, y + deck_y(lx + 6) - 0.5, COL["glaze"], 3)
    flat(g, x + 60, y + deck_y(60) - 4, "w", -18)
    g.line(x + 52, y + deck_y(52) - 10, x + 26, y + deck_y(26) - 10, COL["red"], 1.2, "3 2", True)
    flat(g, x + 110, y + 82, "b", 70)
    splash(g, x + 112, y + 94)
    tag(g, x + 4, y + 30, "정자 지붕까지 약 4초", COL["red"])
    tag(g, x + 66, y + 104, "밀려 물로", COL["red"])


def s_ja1(g, x, y):
    frame(g, x, y, "그림자가 먼저 진다")
    bridge(g, x, y)
    g.line(x + 150, y + 14, x + 100, y + 18, COL["iron"], 3)
    g.line(x + 100, y + 18, x + 100, y + 22, INK, 1)
    block(g, x + 92, y + 22, 16, 10)
    g.ellipse(x + 100, y + deck_y(100) - 1, 11, 2.5, "#4a3a2c", "none", 0, 0.45)
    pawn(g, x + 56, y + deck_y(56), "w")


def s_ja2(g, x, y):
    frame(g, x, y, "엎드려 밑으로")
    bridge(g, x, y)
    g.line(x + 150, y + 14, x + 100, y + 18, COL["iron"], 3)
    g.line(x + 100, y + 18, x + 100, y + 22, INK, 1)
    block(g, x + 92, y + 22, 16, 10)
    flat(g, x + 100, y + deck_y(100) - 4, "w", -2)


def s_cha1(g, x, y):
    frame(g, x, y, "눈가루 띠 = 돌풍이 온다")
    bridge(g, x, y)
    g.rect(x + 84, y + deck_y(84) - 22, 6, 22, COL["red"], INK, 1)
    pawn(g, x + 96, y + deck_y(96), "w")
    g.circle(x + 26, y + 26, 11, "none", COL["iron"], 1.4)
    for i in range(6):
        g.line(x + 40 + i * 20, y + 28, x + 50 + i * 20, y + 28, "#9fb0ba", 1.4, "3 2")


def s_cha2(g, x, y):
    frame(g, x, y, "깃발 판 밖이면 밀려 물로")
    bridge(g, x, y)
    for i in range(6):
        g.line(x + 20 + i * 26, y + 30, x + 38 + i * 26, y + 30, "#9fb0ba", 2)
    flat(g, x + 150, y + 84, "b", 50)
    splash(g, x + 156, y + 94)


def s_ka1(g, x, y):
    frame(g, x, y, "덩어리가 홈을 타고 내려온다")
    bridge(g, x, y)
    g.line(x + 150, y + 12, x + 112, y + 16, COL["iron"], 3)
    g.line(x + 112, y + 16, x + 112, y + 22, INK, 1)
    block(g, x + 104, y + 22, 14, 10)
    block(g, x + 60, y + deck_y(66) - 10, 12, 9, None, 18)
    pawn(g, x + 30, y + deck_y(30), "w")
    g.path("M%.1f,%.1f q12,-26 28,-12" % (x + 32, y + deck_y(32) - 18), "none", INK, 1, None, True)
    tag(g, x + 120, y + 44, "크레인 종")


def s_ka2(g, x, y):
    frame(g, x, y, "맞으면 다리 밖 물로")
    bridge(g, x, y)
    block(g, x + 56, y + deck_y(62) - 10, 12, 9, None, 18)
    flat(g, x + 34, y + 92, "b", 60)
    splash(g, x + 30, y + 98)
    tag(g, x + 90, y + 104, "물 5초 + 1초", COL["red"])


def tower(g, x, y, chain=144):
    bank(g, x + 2, y + 86, 176, 22)
    g.rect(x + 84, y + 30, 50, 56, "none", COL["orange"], 1.4)
    for i in range(1, 5):
        g.line(x + 84, y + 30 + i * 11, x + 134, y + 30 + i * 11, COL["orange"], 1)
    for i in range(1, 4):
        g.line(x + 84 + i * 12.5, y + 30, x + 84 + i * 12.5, y + 86, COL["orange"], 1)
    g.rect(x + 78, y + 24, 70, 6, COL["wood"], INK, 1)
    g.line(x + chain, y + 86, x + chain, y + 20, COL["violet"], 2, "4 3")


def s_ta1(g, x, y):
    frame(g, x, y, "걸이를 잡고 실려 오른다")
    tower(g, x, y)
    g.rect(x + 138, y + 50, 12, 6, COL["violet"], INK, 0.8)
    hanging(g, x + 144, y + 56, "w")
    g.line(x + 162, y + 80, x + 162, y + 40, INK, 1, None, True)


def s_ta2(g, x, y):
    frame(g, x, y, "갑판(8.8 m)에서 내린다")
    tower(g, x, y)
    pawn(g, x + 120, y + 24, "w")
    g.rect(x + 138, y + 18, 12, 6, COL["violet"], INK, 0.8)


def s_pa1(g, x, y):
    frame(g, x, y, "썰매가 지나간 틈에 격자를")
    tower(g, x, y, 103)
    g.rect(x + 92, y + 30, 22, 56, COL["violet"], "none", 0, 0, 0.15)
    hanging(g, x + 122, y + 46, "w")
    g.rect(x + 92, y + 14, 22, 7, COL["violet"], INK, 0.8)
    g.line(x + 103, y + 40, x + 103, y + 26, COL["violet"], 1, None, True)
    tag(g, x + 4, y + 60, "6초마다 한 대", NOTE)


def s_pa2(g, x, y):
    frame(g, x, y, "쓸리면 둑으로")
    tower(g, x, y, 103)
    g.rect(x + 96, y + 50, 22, 7, COL["violet"], INK, 0.8)
    fallen(g, x + 64, y + 84, "b")
    g.path("M%.1f,%.1f q-14,10 -26,30" % (x + 98, y + 54), "none", COL["red"], 1, "3 2", True)
    tag(g, x + 4, y + 104, "약 5초", COL["red"])


SCENES = {"가": (s_ga1, s_ga2), "나": (s_na1, s_na2), "다": (s_da1, s_da2), "라": (s_ra1, s_ra2), "마": (s_ma1, s_ma2),
          "바": (s_ba1, s_ba2), "사": (s_sa1, s_sa2), "아": (s_a1, s_a2), "자": (s_ja1, s_ja2), "차": (s_cha1, s_cha2),
          "카": (s_ka1, s_ka2), "타": (s_ta1, s_ta2), "파": (s_pa1, s_pa2)}


# ---------------------------------------------------------------- catch-up scenes
MAT, RIB = 9.0, 6.0                          # top view, about 6 units a metre
ROW_RIGHT = 90 + (HATCH_ROWS * (MAT + RIB) + RIB) / 2.0


def dome_top(g, x, y):
    g.rect(x + 2, y + 16, 176, 92, COL["stone"], "#8f8574", 0.8)
    g.circle(x + 90, y + 63, 45, COL["snow"], "#9a8f80", 1.2)
    g.circle(x + 90, y + 63, 45, "none", COL["turf"], 3, 0.35)
    g.path("M%.1f,%.1f L%.1f,%.1f" % (x + 178, y + 62, x + 2, y + 62), "none", COL["red"], 1, "5 4", True)


def row_x(x, r):
    # rows from the right (where the path comes in) to the left
    return x + ROW_RIGHT - RIB - r * (MAT + RIB) - MAT


def mat_y(y, side):
    return y + 63 - MAT - 2 + side * (MAT + 4)


def mats(g, x, y, open_=(), worn=()):
    for r in range(HATCH_ROWS + 1):
        rx = x + ROW_RIGHT - r * (MAT + RIB) - RIB
        g.rect(rx, y + 63 - MAT - 6, RIB, 2 * MAT + 12, "#a49c90", "#7d7568", 0.6)
    for r in range(HATCH_ROWS):
        mx = row_x(x, r)
        for side in (0, 1):
            my = mat_y(y, side)
            if (r, side) in open_:
                g.rect(mx, my, MAT, MAT, "#1d1b22", INK, 0.8)
            else:
                g.rect(mx, my, MAT, MAT, COL["straw"], INK, 0.8)
                g.line(mx + 1.5, my + 2.5, mx + MAT - 1.5, my + 2.5, "#fbfcfd", 1.2)
                if (r, side) in worn:
                    g.circle(mx + 3, my + 6, 1.3, "#4a3a2c", "none")
                    g.circle(mx + 6, my + 4.5, 1.3, "#4a3a2c", "none")


def s_ca1(g, x, y):
    frame(g, x, y, "① 고른다 — 위에서 본 둥근 지붕")
    dome_top(g, x, y)
    mats(g, x, y)
    top_pawn(g, x + ROW_RIGHT - RIB / 2 - (MAT + RIB), y + 63, "w", 2.8)
    top_pawn(g, x + ROW_RIGHT - RIB / 2, y + 56, "b", 2.8)
    top_pawn(g, x + ROW_RIGHT - RIB / 2, y + 70, "w", 2.8)
    tag(g, x + 4, y + 104, "다섯 줄 × 둘 · 거적은 모두 같아 보인다", NOTE, 8)
    tag(g, x + 150, y + 30, "동쪽 둑 →", NOTE, 8)


def s_ca2(g, x, y):
    frame(g, x, y, "② 틀리면 — 옆에서 자른 창고")
    bank(g, x + 2, y + 96, 176, 12)
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f Z" % (x + 20, y + 96, x + 90, y + 2, x + 160, y + 96), COL["snow"], "#9a8f80", 1.2)
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f Z" % (x + 30, y + 96, x + 90, y + 18, x + 150, y + 96), "#5b4a3a", INK, 0.8)
    for i in range(4):
        for j in range(3 - i // 2):
            block(g, x + 104 + j * 13, y + 84 - i * 10, 12, 9)
    g.rect(x + 86, y + 48, 10, 3, "#1d1b22", INK, 0.6)
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (x + 90, y + 52, x + 70, y + 86, x + 30, y + 92), "none", COL["wood"], 4)
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (x + 90, y + 50, x + 66, y + 82, x + 14, y + 88), "none", COL["red"], 1.2, "3 2", True)
    g.rect(x + 20, y + 80, 12, 16, "#2b2119", INK, 0.8)
    flat(g, x + 46, y + 84, "b", 14, 0.6)
    block(g, x + 6, y + 86, 9, 8)
    tag(g, x + 4, y + 26, "반입문으로 덩어리와 함께", COL["red"], 8)
    tag(g, x + 104, y + 104, "약 5.5 ~ 10.3초", COL["red"], 8)


def s_ca3(g, x, y):
    frame(g, x, y, "③ 남는 것 — 김 기둥 · 밟은 자국")
    dome_top(g, x, y)
    holes = {(0, 0), (1, 1), (2, 1)}
    mats(g, x, y, open_=holes, worn={(0, 1), (1, 0), (2, 0)})
    for r, side in holes:
        for k in range(3):
            g.circle(row_x(x, r) + MAT / 2 + (k - 1) * 2.5, mat_y(y, side) + MAT / 2 - 3 - k * 4, 3 + k, COL["mist"], "#b9c9d1", 0.6, 0.9)
    tag(g, x + 4, y + 104, "다리 · 둑 · 얼음판에서 그 판 내내 보인다", COL["keep"], 8)


def stair_top(g, x, y, gone=()):
    g.rect(x + 2, y + 16, 176, 92, COL["stone"], "#8f8574", 0.8)
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f L%.1f,%.1f L%.1f,%.1f Z" % (x + 34, y + 16, x + 6, y + 62, x + 34, y + 108, x + 2, y + 108, x + 2, y + 16),
           COL["snow"], "#9a8f80", 1)
    g.text(x + 8, y + 66, "둔덕", 8, NOTE)
    for s in range(5):
        for side in (0, 1):
            bx, by = x + 150 - s * 22, y + 40 + side * 18
            if (s, side) in gone:
                g.ellipse(bx + 8, by + 8, 10, 7, "#e9e4d6", "#b9b09c", 0.8)
                continue
            block(g, bx, by, 16, 16)
    g.path("M%.1f,%.1f L%.1f,%.1f" % (x + 176, y + 58, x + 40, y + 58), "none", COL["red"], 1, "5 4", True)


def s_cb1(g, x, y):
    frame(g, x, y, "① 고른다 — 위에서 본 덩어리 계단")
    stair_top(g, x, y)
    top_pawn(g, x + 136, y + 48, "w", 3.2)
    tag(g, x + 4, y + 104, "다섯 단 × 둘, 단 높이 0.44 m", NOTE, 8)


def s_cb2(g, x, y):
    frame(g, x, y, "② 틀리면 — 진창이 되어 미끄러진다")
    bank(g, x + 2, y + 96, 176, 12)
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f L%.1f,%.1f Z" % (x + 150, y + 96, x + 156, y + 40, x + 178, y + 36, x + 178, y + 96), COL["snow"], "#9a8f80", 1)
    for s in range(5):
        for lv in range(s + 1):
            if s == 2 and lv == s:
                g.ellipse(x + 46 + s * 20 + 9, y + 92 - lv * 9 + 4, 11, 4, "#e9e4d6", "#b9b09c", 0.8)
                continue
            block(g, x + 46 + s * 20, y + 87 - lv * 9, 18, 9)
    flat(g, x + 30, y + 92, "b", 8, 0.6)
    g.path("M%.1f,%.1f q-20,4 -48,18" % (x + 96, y + 70), "none", COL["red"], 1, "3 2", True)
    tag(g, x + 4, y + 104, "약 6초", COL["red"], 8)


def s_cb3(g, x, y):
    frame(g, x, y, "③ 남는 것 — 진창 더미")
    stair_top(g, x, y, gone={(0, 1), (1, 0), (2, 1)})
    tag(g, x + 4, y + 104, "서 있는 덩어리가 곧 정답", COL["keep"], 8)


def sleds(g, x, y, slipped=None, gold=None):
    bank(g, x + 2, y + 96, 176, 12)
    g.path("M%.1f,%.1f L%.1f,%.1f" % (x + 30, y + 96, x + 150, y + 26), "none", COL["wood"], 5)
    g.line(x + 34, y + 90, x + 154, y + 20, COL["violet"], 1.6, "4 3")
    g.rect(x + 150, y + 20, 28, 76, "none", COL["orange"], 1.2)
    for i in range(3):
        if slipped == i:
            continue
        sled(g, x + 30 + i * 16, y + 94 - i * 2, 0, "", COL["gold"] if gold == i else COL["red"])


def s_cc1(g, x, y):
    frame(g, x, y, "① 고른다 — 셋 가운데 하나")
    sleds(g, x, y)
    pawn(g, x + 100, y + 96, "w")
    tag(g, x + 4, y + 30, "발치 셋 · 중간 판 셋", NOTE, 8)


def s_cc2(g, x, y):
    frame(g, x, y, "② 틀리면 — 썰매째 되미끄러진다")
    sleds(g, x, y, slipped=1)
    sled(g, x + 96, y + 62, -30, "w")
    g.line(x + 86, y + 74, x + 64, y + 88, COL["red"], 1.2, "3 2", True)
    tag(g, x + 4, y + 30, "약 7초", COL["red"], 8)


def s_cc3(g, x, y):
    frame(g, x, y, "③ 남는 것 — 빨간 깃발 · 금빛 걸쇠")
    sleds(g, x, y, slipped=1, gold=2)
    sled(g, x + 112, y + 104, 180, "")
    g.line(x + 112, y + 98, x + 112, y + 80, INK, 1)
    g.poly([(x + 112, y + 80), (x + 124, y + 84), (x + 112, y + 88)], COL["red"], INK, 0.6)


CSCENES = {"A": (s_ca1, s_ca2, s_ca3), "B": (s_cb1, s_cb2, s_cb3), "C": (s_cc1, s_cc2, s_cc3)}


# ---------------------------------------------------------------- the plan of option B with the beats
def plan_map(g, x0, y0, scale=1.5):
    o = load_b()
    X = lambda px: x0 + (px + 52) * scale
    Z = lambda pz: y0 + (130 - pz) * scale
    g.circle(X(0), Z(62), 50 * scale, COL["stone"], "#6b4a2a", 1.2)
    g.circle(X(0), Z(62), 40 * scale, COL["water"], "#6fa6c2", 0.8)
    g.circle(X(0), Z(62), 32 * scale, COL["ice"], COL["ice_edge"], 0.8)
    g.circle(X(0), Z(62), 11 * scale, COL["water"], "none", 0)
    g.circle(X(0), Z(62), 5 * scale, COL["brick"], INK, 0.8)
    g.rect(X(-18), Z(22), 36 * scale, 22 * scale, COL["stone"], "#6b4a2a", 1)
    g.rect(X(-24), Z(128), 48 * scale, 25 * scale, COL["stone"], "#6b4a2a", 1)
    g.rect(X(-6), Z(117), 12 * scale, 12 * scale, COL["wood"], INK, 1)
    g.circle(X(37), Z(92), 6.5 * scale, COL["turf"], INK, 0.8)
    way = o["way"]
    g.path("M" + " L".join("%.1f,%.1f" % (X(p[0]), Z(p[2])) for p in way), "none", COL["red"], 2.2)
    for n, (i, _name) in enumerate(o["beats"]):
        p = way[i]
        g.circle(X(p[0]), Z(p[2]), 7.5, "#ffffff", COL["red"], 1.5)
        g.text(X(p[0]), Z(p[2]) + 3.5, "①②③④⑤⑥⑦"[n], 9, COL["red"], True, "middle")
    g.text(X(0), Z(0) + 14, "입구", 10, INK, False, "middle")
    g.text(X(0), Z(130) - 4, "출구", 10, INK, False, "middle")
    yy = Z(0) + 30
    g.line(X(-50), yy, X(-40), yy, INK, 2)
    g.text(X(-38), yy + 4, "10 m · 구조 B (고르신 안)", 9, INK)


def time_strip(g, x, y, w):
    rows, total = budget(added=True)
    g.text(x, y, "권하는 짝으로 달려 보면 (손계산 · 장치 몫은 짐작 · 얼음 띠를 30 m 늘린 경우)", 15, INK, True)
    px = (w - 20) / 200.0
    bx, by, bh = x, y + 34, 30
    g.rect(bx + 150 * px, by - 12, 30 * px, bh + 24, "#e6f1df", "none", 0)
    g.text(bx + 165 * px, by - 15, "목표 150 ~ 180초", 10, COL["keep"], True, "middle")
    cur = bx
    for i, (k, run, t_run, t_up, t_ride, dev, fail) in enumerate(rows):
        parts = ((t_run, "#f4ecd8" if i % 2 == 0 else "#ebe0c6", 1.0), (t_up + t_ride, COL["violet"], 0.55),
                 (dev, COL["orange"], 0.75), (fail, COL["red"], 0.35))
        seg0 = cur
        for t, col, op in parts:
            if t > 0.05:
                g.rect(cur, by, t * px, bh, col, INK, 0.6, 0, op)
                cur += t * px
        seg = cur - seg0
        g.text(seg0 + seg / 2, by + 19, STRETCH_SHORT[k] if seg > 64 else STRETCH_SHORT[k].split(" ")[0], 9.5, INK, True, "middle")
        g.text(seg0 + seg / 2, by + bh + 13, "%d초" % round(t_run + t_up + t_ride + dev + fail), 9, NOTE, False, "middle")
    for t, lab, col in ((total, "보통 한 명 %d초" % round(total), INK), (total * CROWD, "열두 명 ×1.12 → %d초" % round(total * CROWD), "#2f6f4e")):
        g.line(bx + t * px, by - 6, bx + t * px, by + bh + 34, col, 1.6, "2 2")
        g.text(bx + t * px + (4 if t > total else -4), by + bh + 46, lab, 11, col, True, "start" if t > total else "end")
    base_rows, base = budget()
    a_alone = CATCH["A"][3]
    g.lines(x, by + bh + 70, "칸: 달리기(베이지) · 실려 가기와 손으로 오르기(보라) · 장치 몫(주황) · 실패할 확률 × 그 값(분홍). 구조 그대로면 %d초라 "
            "목표에 조금 모자라 얼음 띠(② 톱 마당 · ③ 스케이트 마당)를 15 m씩 늘린다(골라 주실 것 2). 선두 혼자 ⑥에서 평균 더 잃는 %d초는 넣지 않았다."
            % (round(base), round(a_alone)), 150, 10.5, NOTE)


# ---------------------------------------------------------------- the two sheets
RECOMMENDED = [k for k, _n, _b, rec, *_ in IDEAS if rec]


def sheet_ideas(path):
    W, cw, ch, gap = 1640, 386, 338, 12
    top = 300
    rows = (len(IDEAS) + 3) // 4
    H = top + rows * (ch + 12) + 40
    g = Svg(W, H)
    g.text(30, 36, "1-6 왕실 얼음 연못 (구조 B) — 장치 아이디어 열셋", 24, INK, True)
    g.text(30, 58, "제안 스케치 · 설계를 그린 것이지 게임 화면이 아니다 · 숫자는 손계산 · 사람이 달려 본 적 없음 · 장면은 대강의 실제 크기(폰 키 1.75 m) · "
                   "흰 폰 = 백 팀, 검은 폰 = 흑 팀 · 사람 · 기물 없이 기계가 한다 · 주황 = 잡는 면, 보라 = 실어 가는 것, 빨강 = 신호", 11.5, NOTE)
    plan_map(g, 26, 78, 1.42)
    tx = 250
    g.text(tx, 92, "비트 자리마다 들어갈 수 있는 아이디어 — 겨울 축제 전날, 얼음꾼 기계들이 연못을 잘라 쟁이며 축제를 차린다", 15, INK, True)
    rows_t = [("① 썰매 언덕 (입구 마당 6.6 m → 얼음 0)", "가 썰매 사슬과 출발대 · 나 배로 미끄럼판"),
              ("② 톱 레일 얼음판", "다 얼음 톱 — 갈라지는 띠 · 라 떠나가는 얼음 칸"),
              ("③ 스케이트 마당", "마 스케이트 회전 틀"),
              ("④ 정자 물길 · 처마 (0 → 3 m)", "바 떠도는 얼음 조각 + 사 처마의 눈 쓸기"),
              ("⑤ 아치 돌다리 (3 → 5.2 → 4.4 m)", "아 얼음물 뿌리개 — 빙판 다리 · 자 크레인이 나르는 덩어리 · 차 송풍 풍차의 눈바람 · 카 홈을 타고 내려오는 덩어리"),
              ("⑥ 얼음 창고 둔덕 (6.6 m)", "따라붙는 구간 후보 A 빙고 반입 구멍의 짚 거적 · B 속 녹은 덩어리 계단 (다음 그림)"),
              ("⑦ 활강대 탑 (4.4 → 8.8 m)", "파 격자와 지나가는 썰매 · 타 사슬 걸이 매달리기 · 따라붙는 구간 후보 C 썰매 걸이 고르기")]
    for i, (a, b) in enumerate(rows_t):
        yy = 118 + i * 23
        g.rect(tx, yy - 16, 1360, 22, "#f3ecdc" if i % 2 == 0 else PAPER, "none", 0)
        g.text(tx + 8, yy, a, 12.5, INK, True)
        g.text(tx + 300, yy, b, 12.5)
    g.text(tx, 276, "권하는 짝: ① 가 · ② 다 · ③ 마 · ④ 바 + 사 · ⑤ 아 · ⑥ 따라붙는 구간 A · ⑦ 파", 14, "#8a3a12", True)
    g.text(tx, 293, "동작: 타기 → 점프(갈라진 띠) → 잡기 · 놓기 → 점프 · 균형 → 벽타기 → 박자 달리기(빙판 오르막) → 고르기 → 벽타기 · 박자. "
                    "얼음 위(② ~ ④)는 미끌미끌 — 국왕 집무실 잉크의 코드", 12, INK)
    for i, (key, name, beat, rec, who, act, warn, risk) in enumerate(IDEAS):
        cx = 30 + (i % 4) * (cw + gap)
        cy = top + 12 + (i // 4) * (ch + 12)
        g.rect(cx, cy, cw, ch, "#fffaf0" if rec else "#ffffff", "#c9a23f" if rec else "#9a8f80", 2 if rec else 1, 8)
        g.text(cx + 12, cy + 22, "%s  %s%s" % (key, name, "  (권함)" if rec else ""), 15, INK, True)
        g.text(cx + cw - 12, cy + 22, beat, 11, COL["red"], True, "end")
        s1, s2 = SCENES[key]
        g.scene(s1, cx + 8, cy + 32)
        g.scene(s2, cx + 198, cy + 32)
        yy = cy + 160
        for lab, txt in (("무엇이", who), ("폰은", act), ("바닥 예고", warn), ("걸리는 점", risk)):
            g.text(cx + 12, yy, lab, 10.5, "#8a3a12" if lab == "걸리는 점" else "#2f6f4e", True)
            yy = g.lines(cx + 74, yy, txt, 29, 10.5, INK, False, 14) + 3
        assert yy < cy + ch, (key, yy - cy)
    last = len(IDEAS) % 4
    if last:
        px0 = 30 + last * (cw + gap)
        py0 = top + 12 + (len(IDEAS) // 4) * (ch + 12)
        pw = W - 30 - px0
        g.rect(px0, py0, pw, ch, "#ffffff", "#9a8f80", 1, 8)
        time_strip(g, px0 + 16, py0 + 28, pw - 32)
        fl = FLOW[(12, True)]
        fn = FLOW[(12, False)]
        f6 = FLOW[(6, True)]
        f6n = FLOW[(6, False)]
        g.text(px0 + 16, py0 + 214, "흐름 모델 (300판씩 · 0 ~ 3초 안에 같이 출발 · 장치 몫과 실패는 사람마다 ×0.6 ~ 1.4)", 13, INK, True)
        lines = [
            "열두 명: ⑥에 1등으로 닿은 사람이 1등으로 나가는 판 %d %% (정답을 숨기지 않으면 %d %%). 1등과 3등의 차 ⑥ %.1f초 → 나갈 때 %.1f초 (숨기지 않으면 %.1f초)."
            % (round(100 * fl["first_kept"]), round(100 * fn["first_kept"]), fl["third6"], fl["third_out"], fn["third_out"]),
            "여섯 명: 같은 판 %d %% (%d %%). 1등과 3등의 차 %.1f초 → %.1f초 (%.1f초). 꼴찌까지의 폭은 %.0f초 → %.0f초 — 뒤처진 사람은 쉬운 길의 몫."
            % (round(100 * f6["first_kept"]), round(100 * f6n["first_kept"]), f6["third6"], f6["third_out"], f6n["third_out"], f6["spread6"], f6["spread_out"]),
            "① 썰매: 기다림 평균 %.1f초(가장 길 때 %.1f초), 열두 명 중 %d %%가 자리를 못 얻어 배로 내려간다. 가운데 사람 %d초(얼음 띠를 늘리기 전)."
            % (fl["sled_wait"], fl["sled_wait_max"], round(100 * fl["belly"]), round(fl["median"])),
        ]
        yy = py0 + 236
        for t in lines:
            yy = g.lines(px0 + 16, yy, t, 112, 11, INK, False, 16) + 4
    g.text(30, H - 16, "자료: ArtSource/PawnRush/RoyalIcePond/royal_ice_pond_ideas.py (길 · 높이는 royal_ice_pond_options.json의 안 B). "
                       "장치의 박자 · 크기는 설계서에서 정한다.", 11, NOTE)
    g.save(path)


def number_panel(g, x, y, w, key):
    gap, caught, never, alone, buckets = CATCH[key]
    g.rect(x, y, w, 200, "#ffffff", "#d6cdbd", 0.8, 6)
    g.text(x + 10, y + 18, "10초 앞선 선두가 나갈 때 남은 앞섬", 11.5, INK, True)
    labs = ["0초 (따라잡힘)", "3초 아래", "3 ~ 6초", "6 ~ 10초"]
    bw = (w - 40) / 4.0
    for i, (lab, p) in enumerate(zip(labs, buckets)):
        bx = x + 20 + i * bw
        h = 110 * p
        g.rect(bx + 6, y + 140 - h, bw - 12, h, COL["keep"] if i == 0 else "#c9a56a", INK, 0.6)
        g.text(bx + bw / 2, y + 136 - h, "%d %%" % round(100 * p), 10.5, INK, True, "middle")
        g.text(bx + bw / 2, y + 154, lab, 9, NOTE, False, "middle")
    g.line(x + 20, y + 140, x + w - 20, y + 140, INK, 0.8)
    g.text(x + 10, y + 174, "기대 격차 %.1f초 · 따라잡힘 %d %% (기준: 2.5초 아래 · 절반 넘게)" % (gap, round(100 * caught)), 10.5,
           COL["keep"] if gap < 2.5 and caught > 0.5 else COL["red"], True)
    g.text(x + 10, y + 191, "선두 혼자 평균 %.1f초 더 잃음(구간의 %d %%) · 안 틀릴 확률 %.0f %%" % (alone, round(100 * alone / SECTION), 100 * never), 10, NOTE)


def sheet_catchup(path):
    W, rh = 1640, 330
    H = 92 + 3 * (rh + 14) + 10
    g = Svg(W, H)
    g.text(30, 36, "1-6 왕실 얼음 연못 (구조 B) — 따라붙는 구간 후보 셋: 고른다 · 틀리면 · 남는 것", 24, INK, True)
    g.text(30, 58, "앞서 간 사람이 틀려 가며 정답을 드러내고, 뒷사람은 그 흔적을 보고 지나간다 · 손계산 · 사람이 달려 본 적 없음 · "
                   "10초 앞선 선두를 둘만 달리는 모형으로 따라가 봄(catch-up.md) · 빛 · 김은 코드로", 11.5, NOTE)
    for j, (key, name, where, rec, what, wrong, left, stand, risk) in enumerate(CATCHUPS):
        cx, cy, cw = 30, 76 + j * (rh + 14), W - 60
        g.rect(cx, cy, cw, rh, "#fffaf0" if rec else "#ffffff", "#c9a23f" if rec else "#9a8f80", 2 if rec else 1, 8)
        g.text(cx + 14, cy + 26, "%s  %s%s" % (key, name, "  (권함)" if rec else ""), 17, INK, True)
        g.text(cx + 14, cy + 46, where, 12, COL["red"], True)
        g.lines(cx + 14, cy + 68, what, 30, 11.5, "#4a4036", False, 17)
        sx = cx + 330
        for k, sc in enumerate(CSCENES[key]):
            g.scene(sc, sx + k * 276, cy + 14, 1.5)
        yy0 = cy + 14 + 165 + 20
        for col, pairs in enumerate(((("틀리면", wrong), ("남는 것", left)), (("서는 자리", stand), ("걸리는 점", risk)))):
            yy = yy0
            for lab, txt in pairs:
                g.text(sx + col * 420, yy, lab, 11, "#8a3a12" if lab == "걸리는 점" else "#2f6f4e", True)
                yy = g.lines(sx + col * 420 + 66, yy, txt, 30, 11, INK, False, 15) + 6
            assert yy < cy + rh, (key, yy - cy)
        number_panel(g, cx + cw - 360, cy + 14, 346, key)
    g.save(path)


# ---------------------------------------------------------------- main
def main():
    rows, total = budget()
    rows_a, total_a = budget(added=True)
    out = ["1-6 왕실 얼음 연못 - 장치 단계의 덧셈 (R1120, 구조 B). royal_ice_pond_ideas.py가 쓴다.",
           "손계산 · 모형이다. 아무도 달려 보지 않았다. 장치 몫과 실패 확률은 짐작이고, 박자는 설계서에서 정한다.",
           "움직임: 달리기 %.1f m/s, 손으로 오르기 %.1f m/s + 꼭대기 %.2f초, 썰매 %.0f m/s, 배로 미끄럼 %.0f m/s(짐작), 물 %.0f초." % (RUN, CLIMB, TOP_OUT, SLED, BELLY, WATER), "",
           "시간 손계산 (권하는 짝, 다 드러난 뒤의 보통 한 명)",
           "  구간 | 달리는 길 | 달리기 | 손으로 오르기 | 썰매 | 장치 몫 | 실패 몫 | 장치"]
    for (k, run, t_run, t_up, t_ride, dev, fail), (_k, run_a, *_r) in zip(rows, rows_a):
        out.append("  %s | %.0f m%s | %.1f초 | %.1f초 | %.1f초 | %.1f초 | %.1f초 | %s" % (
            STRETCH_NAME[k], run, (" (+%.0f m)" % (run_a - run)) if run_a > run else "", t_run, t_up, t_ride, dev, fail, DEVICE_LABEL.get(k, "-")))
    out.append("  합: 구조 그대로 %.0f초 · 얼음 띠 +%.0f m면 %.0f초 -> 열두 명 x%.2f -> %.0f초" % (total, sum(ADDED.values()), total_a, CROWD, total_a * CROWD))
    out.append("")
    out.append("따라붙는 구간 (10초 앞선 선두, 둘만 달리는 모형)")
    for key, name, *_rest in CATCHUPS:
        gap, caught, never, alone, buckets = CATCH[key]
        out.append("  %s %s: 선두 혼자 %.1f초 더 잃음(구간 %.0f초의 %.0f %%) · 나갈 때 기대 격차 %.2f초 · 따라잡히는 판 %.0f %% · 한 번도 안 틀릴 확률 %.1f %% · "
                   "남은 앞섬 0초 %.0f %% / 3초 아래 %.0f %% / 3 ~ 6초 %.0f %% / 6 ~ 10초 %.0f %%" % (
                       key, name, alone, SECTION, 100 * alone / SECTION, gap, 100 * caught, 100 * never, *[100 * b for b in buckets]))
    out.append("  A의 틀린 값(줄마다): " + " · ".join("%.1f초" % hatch_cost(r) for r in range(HATCH_ROWS)))
    out.append("")
    out.append("흐름 모델 (%d판씩, 0 ~ 3초 안에 같이 출발, 장치 A로)" % ROUNDS)
    for n in (12, 6):
        for hidden in (True, False):
            r = FLOW[(n, hidden)]
            out.append("  %d명 · %s: 가운데 사람 %.1f초 · 1등과 3등의 차 ⑥에 닿을 때 %.1f초 -> 나갈 때 %.1f초 · 꼴찌까지의 폭 %.1f초 -> %.1f초 · "
                       "⑥에 1등으로 닿은 사람이 1등으로 나가는 판 %.0f %% · 그 사람이 밟은 열린 거적 %.1f개 · 썰매 기다림 평균 %.1f초(가장 길 때 %.1f초) · "
                       "배로 내려간 사람 %.0f %%" % (
                           n, "감춰진 정답" if hidden else "숨긴 것 없음", r["median"], r["third6"], r["third_out"], r["spread6"], r["spread_out"],
                           100 * r["first_kept"], r["first_wrong"], r["sled_wait"], r["sled_wait_max"], 100 * r["belly"]))
    text = "\r\n".join(out) + "\r\n"
    with io.open(os.path.join(HERE, "royal_ice_pond_ideas_numbers.txt"), "w", encoding="utf-8", newline="") as f:
        f.write(text)
    print(text)
    if len(sys.argv) >= 3:
        sheet_ideas(sys.argv[1])
        sheet_catchup(sys.argv[2])
        print("drawn", sys.argv[1], sys.argv[2])


if __name__ == "__main__":
    main()

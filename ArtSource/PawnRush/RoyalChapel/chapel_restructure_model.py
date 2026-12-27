# 3-6 Royal Chapel - the restructure proposal's numbers (R1186, 2026-12-23).
#
# The user asked for two new beats (the baptismal font's whirlpool, the rose window's bridge of light) and a new structure
# round them. This works out, before anything is built, whether the two beats hold up against what a pawn can do, and what
# the recommended structure (option A of chapel_restructure_options.json, the nave crossed twice as an X) costs in time:
#   light    the rose window's petals thrown along the bridge by parallel sunlight: where each patch of light is and how
#            fast it goes, and whether a pawn can cross at all - the set of places it could stand on, grown step by step
#   view     where the window stands in a runner's view, on the wall ahead and where the picture has it
#   font     the two rings of dishes against the jump, and the three ways across
#   bells    the hidden answer, exactly: as built (one gate) and as proposed (two gates, a true bell opens its gate for good)
#   way      metres run with no device, the built route and the new ones
#   time     a hand-counted budget; flow: a small model of twelve pawns, 400 rounds
# Nobody has run any of it. Movement numbers: the skill's references/numbers.md. Odds of falling are guesses.
#
# Usage (needs numpy; Blender's own Python has it, about 20 s): python -I -X utf8 chapel_restructure_model.py [numbers.txt]
import io, itertools, json, math, os, random, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
RUN, SPRINT, STAMINA, CLIMB, CROWD = 2.5, 3.6, 8.0, 1.2, 1.12
JUMP = 1.5                                            # m: the gap a running jump clears

# ================================================================== the bridge of light
# Section frame: x east, y up, z north. The bridge runs at 45 degrees from the west gallery to the east gallery; s metres
# along it, d to its left. The window stands on the east wall, its middle on the bridge's own line beyond its far end, and
# the low sun shines through it straight back down the bridge.
BX0, BZ0, BX1, BZ1, BY = -25.0, 51.0, 1.0, 77.0, 7.4
LONG = math.hypot(BX1 - BX0, BZ1 - BZ0)
WALL_X = 5.0
R_EYE, R_IN, R_OUT, PETALS = 1.6, 3.7, 8.2, 12         # the window's small middle rose (no shutter covers it), its ring of petals
R_MID = (R_IN + R_OUT) / 2
REACH = (WALL_X - BX0) * math.sqrt(2)                  # metres from the bridge's start to the window, along the bridge
TOP_AT, FOOT_AT = 2.0, 35.0                            # where the ring's top and foot fall on the bridge (s)
SUN = 2 * R_MID / (FOOT_AT - TOP_AT)                   # the sun's slope (metres down for a metre along)
WINDOW_UP = SUN * (REACH - (TOP_AT + FOOT_AT) / 2)     # the window's middle over the bridge
WINDOW_Z = BZ0 + (WALL_X - BX0)
MID_SPEED = 3.2                                        # m/s of a patch at the bridge's middle: between run and sprint
CRACK = 0.6                                            # s a pane still holds after its light has gone (the user's number)
CELL = 2.0                                             # m: one pane of the lattice
PATTERNS = {"한 장씩": "101010101010", "두 장씩": "110110110110", "길고 짧게": "110010110010", "셋과 하나": "111001001110"}
GRID, STEP = 0.24, 0.2                                 # m, s of the reach model


def omega(mid=MID_SPEED):
    return mid * SUN / R_MID                           # rad/s of the shutter wheel


def on_bridge(u, v):
    """Where a window point (u toward the bridge's left, v up, from the window's middle) lands on the bridge."""
    d = u / math.sqrt(2)
    return REACH + d - (v + WINDOW_UP) / SUN, d


def patch_speed(phi, mid=MID_SPEED):
    dd = R_MID * math.cos(phi) / math.sqrt(2)
    return omega(mid) * math.hypot(dd + R_MID * math.sin(phi) / SUN, dd)


def disc(r):
    n = int(r / GRID + 1e-6)
    return [(i, j) for i in range(-n, n + 1) for j in range(-n, n + 1) if (i * i + j * j) * GRID * GRID <= r * r + 1e-6]


RUN_STEP, SPRINT_STEP = disc(RUN * STEP), disc(SPRINT * STEP)


def grow(a, offsets):
    out = np.full_like(a, -9.0)
    H, W = a.shape
    for i, j in offsets:
        x0, x1, y0, y1 = max(0, i), min(H, H + i), max(0, j), min(W, W + j)
        np.maximum(out[x0:x1, y0:y1], a[x0 - i:x1 - i, y0 - j:y1 - j], out=out[x0:x1, y0:y1])
    return out


HALF = math.ceil(R_OUT / math.sqrt(2) / CELL) * CELL   # half the lattice's width
_S, _D = np.meshgrid((np.arange(int((LONG + 2.0) / GRID)) + 0.5) * GRID - 1.0, (np.arange(int(2 * HALF / GRID)) + 0.5) * GRID - HALF, indexing="ij")
START, END = _S < 0, _S >= LONG
_u = math.sqrt(2) * (np.floor(_D / CELL) + 0.5) * CELL
_v = SUN * (REACH - (np.floor(_S / CELL) + 0.5) * CELL + (np.floor(_D / CELL) + 0.5) * CELL) - WINDOW_UP
_r, _a = np.hypot(_u, _v), np.arctan2(_u, _v)
RING, EYE = (_r >= R_IN) & (_r <= R_OUT), _r <= R_EYE


def lit(t, pattern, way, om):
    k = np.floor((way * _a - om * t) / (2 * math.pi / PETALS) + 0.5).astype(int) % PETALS
    return (RING & pattern[k]) | EYE


def solid(t, pattern, way, om):
    """A pane holds while its middle is lit and CRACK seconds after; the galleries at both ends always hold."""
    out = START | END
    for i in range(4):
        out = out | lit(t - CRACK * i / 3, pattern, way, om)
    return out


def crossing(pattern, way, t0, sprint, mid=MID_SPEED, jumps=False, limit=45.0):
    """The earliest a pawn waiting on the west gallery from t0 can stand on the east one, if it reads the light perfectly
    and nobody touches it: every place it could be, with the most breath it could have left there, grown step by step."""
    pattern, om = np.array([c == "1" for c in pattern]), omega(mid)
    here = np.where(START, STAMINA, -9.0)
    air = [np.full_like(here, -9.0)] * 2

    def move(a):
        b = grow(a, RUN_STEP)
        if sprint:
            c = grow(a, SPRINT_STEP) - STEP
            b = np.maximum(b, np.where(c >= 0, c, -9.0))
        return b
    t = 0.0
    while t < limit:
        t += STEP
        m = [move(here)] + ([move(a) for a in air] if jumps else [])
        air = m[:2] if jumps else air
        here = np.where(START, STAMINA, np.where(solid(t0 + t, pattern, way, om), np.maximum.reduce(m), -9.0))
        if (here[END] >= 0).any():
            return t
    return None


def span(xs):
    xs = [x for x in xs if x is not None]
    return "못 건넘" if not xs else f"{min(xs):.0f} ~ {max(xs):.0f}초"


def light_report(P):
    om = omega()
    P("## 1. 빛다리 — 창의 꽃잎이 다리 위로 비치는 셈")
    P(f"- 다리: ({BX0:g}, {BY:g}, {BZ0:g}) → ({BX1:g}, {BY:g}, {BZ1:g}), 길이 {LONG:.1f} m · 폭 {2 * HALF:g} m, 45°, 유리칸 {CELL:g} m. 창: 동쪽 벽 x {WALL_X:g}, 가운데 (y {BY + WINDOW_UP:.1f}, z {WINDOW_Z:g}), 꽃잎 고리 반지름 {R_IN:g} ~ {R_OUT:g} m, 꽃잎 {PETALS}장. 해의 높이 {math.degrees(math.atan(SUN)):.1f}°")
    P(f"- 셔터 바퀴 한 바퀴 {2 * math.pi / om:.1f}초(초당 {math.degrees(om):.1f}°). 빛 조각의 빠르기: 시작 쪽 {patch_speed(math.radians(15)):.1f} · 가운데 {patch_speed(math.pi / 2):.1f} · 끝 쪽 {patch_speed(math.radians(165)):.1f} m/s (달리기 {RUN}, 질주 {SPRINT})")
    a, b = on_bridge(R_IN, 0), on_bridge(R_OUT, 0)
    h = R_MID * math.radians(180 / PETALS)
    P(f"- 다리 가운데의 빛 조각: 길이 {2 * h / SUN:.1f} m, 폭 {b[1] - a[1]:.1f} m. 앞으로 가는 빛과 되돌아오는 빛은 가운데에서 {2 * R_MID / math.sqrt(2):.1f} m 떨어져 있고 양 끝에서 만난다. 한 줄에서 앞뒤 빛의 한가운데 사이는 {2 * math.pi / 6 * R_MID / SUN:.1f} m(무늬 '한 장씩')")
    panes = int(round(float(EYE.sum()) * GRID * GRID / CELL ** 2))
    P(f"- 창 한가운데 작은 장미(반지름 {R_EYE:g} m)는 날개가 가리지 않아 다리 한가운데 유리 {panes}칸({panes * CELL * CELL:.0f} m²)이 늘 켜져 있다(쉬는 섬 · 중간 체크포인트) — 앞으로 가는 빛 줄까지 {(R_IN - R_EYE) / math.sqrt(2):.1f} m(달리며 점프 {JUMP} m)")
    P("- 서쪽 회랑에서 아무 때나 출발해, 빛을 완벽하게 읽고 아무도 밀지 않을 때 가장 빨리 건너는 시간(점프 없이, 무늬 넷 × 도는 방향 둘 × 출발 때 셋):")
    slow = []
    for mid in (MID_SPEED, 3.8, 4.6):
        got = {}
        for sprint in (True, False):
            got[sprint] = [crossing(p, w, 2 * math.pi / omega(mid) * i / 3 + .37, sprint, mid) for p in PATTERNS.values() for w in (1, -1) for i in range(3)]
        slow.append(got)
        P(f"  - 가운데 빛 {mid:g} m/s(한 바퀴 {2 * math.pi / omega(mid):.0f}초): 질주를 섞어 {span(got[True])}, 달리기만 {span(got[False])}" + (f" — {sum(x is None for x in got[True] + got[False])}번 못 건넘" if None in got[True] + got[False] else ""))
    P(f"  - 빛 한 조각을 처음부터 끝까지 따라가면 {math.pi / om:.0f}초(바퀴 반 바퀴)")
    P("")
    run = [x for x in slow[0][False] if x is not None]
    return dict(ride=math.pi / om, run=sum(run) / len(run), turn=2 * math.pi / om)


def bearing(fx, fz, tx, tz, heading=45.0):
    a = math.degrees(math.atan2(tx - fx, tz - fz)) - heading
    return (a + 180) % 360 - 180


def view_report(P):
    P("## 2. 창이 달리는 사람의 눈에 들어오는가 (카메라 세로 화각 60° → 16:9에서 좌우 46°)")
    spots = [("시작", BX0, BZ0), ("가운데", (BX0 + BX1) / 2, (BZ0 + BZ1) / 2), ("3/4", BX0 + (BX1 - BX0) * .75, BZ0 + (BZ1 - BZ0) * .75)]
    for label, wx, wz in (("다리 끝 너머 옆벽(이 안)", WALL_X, WINDOW_Z), ("그림처럼 출발 쪽 왼쪽 벽", BX0 - 4, BZ0 + 14)):
        P(f"- {label}: " + " · ".join(f"{n}에서 {side(bearing(x, z, wx, wz))}" for n, x, z in spots))
    P("")


def side(a):
    return "정면" if abs(a) < 1 else f"{'왼쪽' if a < 0 else '오른쪽'} {abs(a):.0f}°"


# ================================================================== the font
OUT_R, IN_R, DISH, OUT_N, IN_N, OUT_V, IN_V, BOWL, WATER_R = 8.6, 4.5, 3.0, 12, 6, 1.5, 1.3, 1.6, 11.5
GEYSER, FLIGHT, STAIR, STAIR_RISE = 7.0, 1.8, 14.2, 5.1


def font_report(P):
    P("## 3. 세례반 — 접시 두 고리와 세 길")
    go, gi = 2 * OUT_R * math.sin(math.pi / OUT_N) - DISH, 2 * IN_R * math.sin(math.pi / IN_N) - DISH
    P(f"- 바깥 고리 반지름 {OUT_R} m · 접시 {OUT_N}개 · 시계 방향 {OUT_V} m/s(한 바퀴 {2 * math.pi * OUT_R / OUT_V:.0f}초), 안쪽 고리 {IN_R} m · {IN_N}개 · 반시계 방향 {IN_V} m/s(한 바퀴 {2 * math.pi * IN_R / IN_V:.0f}초), 접시 지름 {DISH} m")
    P(f"- 틈: 바깥 접시끼리 {go:.2f} m · 안쪽 접시끼리 {gi:.2f} m · 두 고리 사이 가장 가까울 때 {OUT_R - IN_R - DISH:.2f} m · 안쪽 접시에서 천사 물받이까지 {IN_R - DISH / 2 - BOWL:.2f} m (달리며 점프 {JUMP} m)")
    reach = DISH + JUMP
    off = math.sqrt(max(0.0, reach ** 2 - (OUT_R - IN_R) ** 2))
    mid = (OUT_R + IN_R) / 2
    rel = (OUT_V / OUT_R + IN_V / IN_R) * mid
    pitch = 2 * math.pi * mid / OUT_N
    P(f"- 고리를 갈아탈 수 있는 때: 접시 하나가 스치는 동안 {2 * off / rel:.1f}초, 다음 접시까지 {2 * pitch / rel:.1f}초마다. 두 접시는 서로 {OUT_V + IN_V:.1f} m/s로 엇갈린다")
    arc = lambda deg, r: math.radians(deg) * r
    stair = arc(90, STAIR)
    P(f"- 층계: 동쪽 발치에서 북쪽 발코니까지 {stair:.0f} m, {STAIR_RISE} m 오름({math.degrees(math.atan(STAIR_RISE / stair)):.1f}°)")
    hop = 0.7                                             # how much of a clean hop-along's pace a pawn keeps
    ways = [
        ("바깥 접시에 앉아서 (270°)", 1.5 + arc(270, OUT_R) / OUT_V + 1.0 + stair / RUN, 0),
        ("바깥 접시를 앞으로 뛰어가며 (270°)", 1.5 + arc(270, OUT_R) / (OUT_V + RUN * hop) + 1.0 + stair / RUN, 0),
        ("안쪽 고리로 거꾸로 (90°, 갈아타기 두 번)", 1.5 + 1.0 + 0.6 + arc(90, IN_R) / (IN_V + RUN * hop * .5) + 1.0 + 0.6 + 1.0 + stair / RUN, 0),
        ("가운데 간헐천 (갈아타기 한 번 + 물받이에서 버티기)", 1.5 + 1.0 + 0.6 + 0.8 + GEYSER / 2 + FLIGHT + 0.5, 0)]
    for name, sec, _ in ways:
        P(f"  - {name}: {sec:.0f}초")
    plain = (ways[0][1] + ways[1][1]) / 2                  # an ordinary pawn hops half the time and sits the other half
    P(f"  - 보통 사람(바깥 접시, 절반은 앉아서): {plain:.0f}초")
    g = ways[3][1]
    P(f"  - 간헐천에 못 타고 밀려나면 약 9초를 잃는다 → 한 번에 탈 확률이 절반이면 평균 {g + 9:.0f}초로 안쪽 고리와 비슷하다(잘하면 {ways[2][1] - g:.0f}초 이득, 못하면 손해)")
    up = STAIR_RISE + 0.5 + 1.6
    P(f"- 간헐천이 던지는 높이: 물받이에서 발코니까지 {STAIR_RISE + .5:.1f} m, 꼭대기 {up:.1f} m → 위로 {math.sqrt(2 * 9.81 * up):.1f} m/s, 착지할 때 아래로 {math.sqrt(2 * 9.81 * 1.6):.1f} m/s(9 m/s를 넘으면 넘어진다)")
    P("")
    return dict(outer=plain, inner=ways[2][1], geyser=g)


# ================================================================== the bells
def bells(gates, ropes, cost, lead=10.0):
    caught = left = loss = never = 0.0
    n = 0
    for wrong in itertools.product(range(ropes), repeat=gates):   # a pawn alone at a gate tries 0 .. ropes - 1 wrong ropes, alike
        c = sum(wrong) * cost
        n += 1
        caught += c >= lead
        left += max(0.0, lead - c)
        loss += c
        never += c == 0
    return caught / n, left / n, loss / n, never / n


def bell_report(P):
    P("## 4. 진짜 종 — 10초 앞선 선두가 따라잡히는가")
    for name, g, r, c in (("지금 (유리막 하나 · 줄 셋)", 1, 3, 6.0), ("제안 (유리막 둘 · 줄 셋씩)", 2, 3, 6.0), ("유리막 셋 · 줄 셋씩", 3, 3, 6.0)):
        a, b, l, z = bells(g, r, c)
        P(f"- {name}: 선두가 잃는 시간 평균 {l:.0f}초, 따라잡히는 판 {a * 100:.0f} %, 남는 격차 평균 {b:.1f}초, 한 번도 안 틀릴 확률 {z * 100:.0f} %")
    P("  (스킬의 기준: 따라잡히는 판이 절반을 넘고, 남는 격차가 2.5초 아래. 금 간 종 한 번에 6초는 짐작 — 봇의 던져짐 · 넘어짐 · 되돌아오기에서)")
    P("")


# ================================================================== the way
# The built route (RoyalChapelRules.Route.cs: RouteX / RouteY / RouteZ and RouteLeg), and which of its beats have a device.
BUILT = [(0, 0, 0), (0, 0, 12), (0, 0, 18), (0, 0, 21), (0, -8, 44.5), (0, -8, 58), (0, -8, 62), (-5.5, -8, 65.75), (-5.5, 3.4, 66), (-4.5, 1, 73.5), (-3.4, 1, 80),
         (-3.4, 1, 89), (-3.4, 2.2, 103), (0, 2.2, 111), (0, 2.2, 113.6), (0, 7, 114.8), (0, 12, 116.4), (0, 12, 117.6), (15, 12, 117.6), (15, 12, 101), (13, 12, 101),
         (-13, 12, 101), (-15, 12, 101), (-15, 12, 124), (-10, 12, 125), (0, 15, 156), (0, 15, 160), (0, 17, 166), (0, 17, 175)]
BUILT_FREE = [(0, 1, "발코니"), (2, 3, "드럼 뒤"), (4, 7, "신랑"), (9, 11, "오르간 다락"), (12, 14, "북쪽 페이지"), (16, 20, "동쪽 회랑"), (21, 24, "서쪽 회랑"), (25, 28, "제단")]


def leg(way, a, b):
    return sum(math.dist(way[i], way[i + 1]) for i in range(a, b))


def way_report(P):
    data = json.load(io.open(os.path.join(HERE, "chapel_restructure_options.json"), encoding="utf-8"))
    P("## 5. 장치 없이 달리기만 하는 길")
    total = leg(BUILT, 0, len(BUILT) - 1)
    parts = [(leg(BUILT, a, b), n) for a, b, n in BUILT_FREE]
    P(f"- 지금 지어진 맵: 길 {total:.0f} m 가운데 {sum(p for p, _ in parts):.0f} m({sum(p for p, _ in parts) / total * 100:.0f} %), 가장 긴 곳 {max(parts)[0]:.0f} m({max(parts)[1]}) — " + " · ".join(f"{n} {p:.0f}" for p, n in parts))
    for o in data["options"]:
        way = o["way"]
        total = leg(way, 0, len(way) - 1)
        parts = [(leg(way, a, b), n) for a, b, n in o["free"]]
        P(f"- {o['name']}: 길 {total:.0f} m 가운데 {sum(p for p, _ in parts):.0f} m({sum(p for p, _ in parts) / total * 100:.0f} %), 가장 긴 곳 {max(parts)[0]:.0f} m({max(parts)[1]}) — " + " · ".join(f"{n} {p:.0f}" for p, n in parts))
    P("")


# ================================================================== the time, by hand (option A)
def lengths():
    data = json.load(io.open(os.path.join(HERE, "chapel_restructure_options.json"), encoding="utf-8"))
    way, legs = data["options"][0]["way"], data["options"][0]["legs"]
    out = {}
    for a, b, _, name in legs:
        out[name] = out.get(name, 0.0) + leg(way, a, b)
    return out


def again(p, cost):
    """Seconds lost on average to a try that fails with odds p, every failure costing `cost` and then another try."""
    return p / (1 - p) * cost


LIGHT_OK = .55                                         # guess: an ordinary pawn crosses the whole bridge at the first go
FALL = 3.3                                             # s from the fall to standing at the checkpoint again and stepping on light


def budget(font, light):
    L = lengths()
    run = lambda *names: sum(L[n] for n in names) / RUN
    return [
        ("① 세례반 소용돌이", run("입구 발코니") + font["outer"] + run("북쪽 발코니"), [("물에 빠짐 50 % × 7초", 3.5)]),
        ("② 고해실 회전 드럼", run("고해실 회전 드럼", "드럼 뒤"), [("방석 · 예고 · 반 바퀴", 3.0), ("칸이 차서 다음 드럼 30 % × 3초", 0.9)]),
        ("③ 촛농 미끄럼길", L["촛농 미끄럼길"] / (RUN + 3.0) + run("신랑 바닥"), [("촛농 방울 40 % × 1.5초", 0.6)]),
        ("④ 오르간 파이프 벽", 10.4 / CLIMB + 0.9, [("곡 기다림", 3.0), ("바람에 떨어짐 30 % × 6초", again(.3, 6))]),
        ("서쪽 회랑", run("서쪽 회랑"), []),
        ("⑤ 장미창 빛다리", light["run"], [("그림자에 빠짐 — 반쪽마다 26 % × 7초", 2 * again(1 - math.sqrt(LIGHT_OK), light["run"] / 4 + FALL))]),
        ("동쪽 회랑", run("동쪽 회랑"), []),
        ("⑥ 종탑 · 진짜 종", run("종탑 · 진짜 종"), [("줄 잡기 · 유리 깨짐 두 번", 5.0), ("금 간 종 두 번 × 6초(혼자일 때)", 12.0)]),
        ("⑦ 제단", run("제단"), [("계단 몸싸움", 1.0)])]


def time_report(P, font, light):
    P("## 6. 시간 손계산 — 안 가, 보통 플레이어 한 명 (떨어질 확률은 짐작)")
    P("| 비트 | 이동 | 장치가 더하는 것 | 합 (초) |")
    P("| --- | --- | --- | --- |")
    total = 0.0
    for name, move, extra in budget(font, light):
        e = sum(v for _, v in extra)
        total += move + e
        P(f"| {name} | {move:.1f} | {e:.1f}" + (" — " + " · ".join(f"{k} {v:.1f}" for k, v in extra) if extra else "") + f" | {move + e:.0f} |")
    P(f"| **합** | | | **{total:.0f}** (열두 명 × {CROWD} → {total * CROWD:.0f}) |")
    P("")
    return total


# ================================================================== twelve pawns
def flow(font, light, gates=2, hidden=True, forever=True, runs=400, n=12, seed=7):
    rng = random.Random(seed)
    mid, sin, sout, kept, last10 = [], [], [], 0, []
    step = light["turn"] / PETALS
    L = lengths()
    for _ in range(runs):
        P = [dict(t0=rng.uniform(0, 25), v=rng.uniform(.9, 1.1), k=rng.uniform(0, 1)) for _ in range(n)]
        for p in P:                                                       # k: 1 skilled, 0 not
            t = p["t0"]
            if p["k"] > .6 and rng.random() < .6:                         # the geyser
                t += font["geyser"] / p["v"]
                while rng.random() > .35 + .4 * p["k"]:
                    t += 9
            else:
                t += (font["inner"] if p["k"] > .35 else font["outer"]) / p["v"]
                while rng.random() < .5 - .35 * p["k"]:
                    t += 7
            p["t"] = t
        drums = [0.0, 0.0, 0.0]                                           # the drums take three at a time
        batch = [[-1e9, 0], [-1e9, 0], [-1e9, 0]]
        for p in sorted(P, key=lambda q: q["t"]):
            d = min(range(3), key=lambda i: 0 if batch[i][0] >= p["t"] and batch[i][1] < 3 else 1 + max(drums[i] - p["t"], 0))
            if not (batch[d][0] >= p["t"] and batch[d][1] < 3):
                go = max(p["t"] + 1.0, drums[d] + 1.0)
                batch[d], drums[d] = [go, 0], go + 2.4
            batch[d][1] += 1
            p["t"] = batch[d][0] + 2.4 + 2.0
        for p in P:
            p["t"] += (L["촛농 미끄럼길"] / 5.5 + L["신랑 바닥"] / RUN) / p["v"] + rng.uniform(0, 2)   # the chute, the nave
            p["t"] += 9.6 + rng.uniform(1, 5)                             # the pipes
            while rng.random() < .45 - .3 * p["k"]:
                p["t"] += 6
            p["t"] += L["서쪽 회랑"] / RUN / p["v"]
        pattern = PATTERNS[rng.choice(list(PATTERNS))]
        phase = rng.uniform(0, light["turn"])
        for p in P:                                                       # the light: board a patch, maybe fall
            half = (light["run"] - 2.0 * p["k"]) / 2
            i = math.ceil((p["t"] + phase) / step)
            while pattern[i % PETALS] != "1":
                i += 1
            t = i * step - phase + rng.uniform(0, .8)
            for _ in range(2):                                            # the lit middle is a checkpoint: each half on its own
                while rng.random() > math.sqrt(LIGHT_OK - .2 + .4 * p["k"]):
                    t += rng.uniform(0, half) + FALL
                t += half
            p["t"] = t + L["동쪽 회랑"] / RUN / p["v"]
        for g in range(gates):                                            # the bells: the true rope of three, known once rung
            true, tried, known, rung = rng.randrange(3), set(), 1e9 if hidden else -1e9, -1e9
            heap = sorted(((p["t"], i, 0) for i, p in enumerate(P)))
            walk = L["종탑 · 진짜 종"] / RUN / gates
            while heap:
                t, i, _ = heap.pop(0)
                if known <= t and forever:
                    P[i]["t"] = t + walk
                    continue
                if known <= t:                                            # the true rope is known, but each ring lets two through
                    start = max(t + 1.0, rung)
                    rung = start + 1.5
                    P[i]["t"] = start + walk
                    continue
                left = [r for r in range(3) if r not in tried] or [true]
                r = rng.choice(left)
                tried.add(r)
                if r == true:
                    known = min(known, t + 2.5)
                    rung = t + 3.0
                    P[i]["t"] = t + 2.5 + walk
                else:
                    heap.append((t + 6.0, i, 0))
                    heap.sort()
        for p in P:
            p["t"] += L["제단"] / RUN / p["v"] + rng.uniform(0, 1)
        times = sorted(p["t"] - p["t0"] for p in P)
        mid.append(times[len(times) // 2])
        t0, t1 = [p["t0"] for p in P], [p["t"] for p in P]
        sin.append(max(t0) - min(t0))
        sout.append(max(t1) - min(t1))
        kept += min(range(n), key=lambda i: t0[i]) == min(range(n), key=lambda i: t1[i])
    avg = lambda a: sum(a) / len(a)
    return avg(mid), avg(sin), avg(sout), kept / runs


def flow_report(P, font, light):
    P("## 7. 열두 명 흐름 모형 (400판, 짐작한 확률 — 아무도 달려 보지 않았다)")
    P("| | 가운데 사람의 시간 | 맨 앞 ~ 맨 뒤: 들어올 때 → 나갈 때 | 들어올 때 1등이 나갈 때도 1등 |")
    P("| --- | --- | --- | --- |")
    for name, kw in (("유리막 둘 · 진짜 종이 영영 연다(제안)", dict()), ("유리막 하나 · 울릴 때마다 2초(지금 것 그대로)", dict(gates=1, forever=False)), ("숨은 답이 없을 때", dict(hidden=False))):
        m, a, b, k = flow(font, light, **kw)
        P(f"| {name} | {m:.0f}초 | {a:.0f} → {b:.0f}초 | {k * 100:.0f} % |")
    P("")


def main():
    rows = []
    P = rows.append
    P("왕실 예배당 다시 짜기(R1186, 2026-12-23) — chapel_restructure_model.py가 셈한 값. 설계 숫자이고 아무도 달려 보지 않았다.")
    P("")
    light = light_report(P)
    view_report(P)
    font = font_report(P)
    bell_report(P)
    way_report(P)
    time_report(P, font, light)
    flow_report(P, font, light)
    text = "\n".join(rows) + "\n"
    print(text)
    if len(sys.argv) > 1:
        io.open(sys.argv[1], "w", encoding="utf-8", newline="\n").write(text)


if __name__ == "__main__":
    main()

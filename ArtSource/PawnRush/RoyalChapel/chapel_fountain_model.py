"""The Royal Chapel, 2026-12-25: the numbers behind the fountain court (R1186, proposal 3.16).

    python chapel_fountain_model.py [numbers.txt]

Having played v7 the user found a flood of candle wax out of place in a chapel and asked for clean water: the font as the
fountain before one goes in, one more ring round it, the stair of waves on both sides, a reason for there being three drums,
and seven censers that all swing from side to side, to be leapt as they cross. This works out, by hand-sized models only:

    1  the room, one ring wider, and what moves with it
    2  the stair of waves, twice
    3  three doors of which one turns at a time
    4  the censers: how long one can leap as two of them cross, and how long the way over takes

The font with its third ring is chapel_fountain_font.cs's, over the game's own dishes. Nobody has run any of it.
"""
import importlib.util
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
_spec = importlib.util.spec_from_file_location("stair", os.path.join(HERE, "chapel_stair_ideas_model.py"))
STAIR = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(STAIR)


def quantile(xs, q):
    xs = sorted(xs)
    return xs[min(len(xs) - 1, int(q * len(xs)))]


# ---------------------------------------------------------------- 1  the room
# Rings InnerR, OuterR and one as far out again; the room's walls, the pool, the landings and the stairs' inner edge go out with it.
STEP = 8.7 - 4.3
RINGS = (4.3, 8.7, 8.7 + STEP)
DISHES = (5, 10, 15)
ROOM_IN, POOL, STAIR_IN = 16.5 + STEP, 11.5 + STEP, 13 + STEP
STAIR_MID = 14.75 + STEP
STAIR_LONG = 19.05
ROOM_Z0, DRUM_R, OLD_DRUM_Z = 1.5, 2.4, 40.0
FACADE = ROOM_Z0 + 2 * ROOM_IN                  # the room's north wall, now the chapel's front with the three doors in it
SHIFT = FACADE + DRUM_R - OLD_DRUM_Z            # so far north goes all that comes after the drums
STAIR_A1 = 24.0                                 # the stairs' heads, either side of north
STAIR_A0 = STAIR_A1 + math.degrees(STAIR_LONG / STAIR_MID)


# ---------------------------------------------------------------- 2  the stair, twice
def stairs(n=300):
    rng = random.Random(21)
    rows = []
    for name, span in (("흩어져서 (90초에 걸쳐)", 90), ("뭉쳐서 (10초 안에)", 10)):
        for heads in (12, 6):
            got = [r[0] for _ in range(n) for r in STAIR.crowd(sorted(rng.uniform(0, span) for _ in range(heads)), rng)]
            rows.append((name, heads, quantile(got, .5), quantile(got, .9)))
    return rows


# ---------------------------------------------------------------- 3  three doors, one turning at a time
# The drums as they are, two halves back to back, but turned by the water: a bowl over each fills in the order below, and the one whose
# bowl is full makes half a turn with whoever stands in it. One of the three turns every DOOR_EVERY seconds.
TURN, DOOR_X, DOOR_ORDER, DOOR_ROOM, DOOR_EVERY = 1.6, (-5.8, 0.0, 5.8), (0, 1, 2, 1), 3, 2.8
STAIRHEAD, WALK = 7.0, 2.8


def arrivals(kind, rng):
    span = 30 if kind == "흩어져서" else 8
    return sorted((rng.random() * span, rng.choice((-1, 1))) for _ in range(12))


def as_built(arr, rng):
    """Every drum turns for whoever kneels in it: .5 s, half a turn, .3 s."""
    free, out = [0, 0, 0], []
    for t, side in arr:
        best = None
        for d in range(3):
            at = t + (abs(DOOR_X[d] - side * STAIRHEAD) + 5) / WALK
            go = free[d] if free[d] and at <= free[d] - 1.9 else max(at, free[d]) + .3 + 2.4
            if best is None or go < best[0]:
                best = (go, d)
        free[best[1]] = best[0]
        out.append(best[0] + .6 - t)
    return out


def one_door(arr, rng, every=DOOR_EVERY):
    """Every `every` seconds the next of DOOR_ORDER turns, with the three at the most who are in it."""
    load, out, phase = {}, [], rng.random() * every * len(DOOR_ORDER)
    for t, side in arr:
        here = t + phase
        k = int(here // every)
        while True:
            end = (k + 1) * every
            at = here + (abs(DOOR_X[DOOR_ORDER[k % len(DOOR_ORDER)]] - side * STAIRHEAD) + 5) / WALK
            if at <= end - .2 and load.get(k, 0) < DOOR_ROOM:
                load[k] = load.get(k, 0) + 1
                out.append(end + TURN + .3 + .6 - here)
                break
            k += 1
    return out


def doors(n=400):
    rng = random.Random(3)
    rows = []
    for kind in ("흩어져서", "뭉쳐서"):
        a = [z for _ in range(n) for z in as_built(arrivals(kind, rng), rng)]
        b = [z for _ in range(n) for z in one_door(arrivals(kind, rng), rng)]
        rows.append((kind, quantile(a, .5), quantile(a, .9), quantile(b, .5), quantile(b, .9)))
    return rows


# ---------------------------------------------------------------- 4  the censers
# Seven bowls in a row along the way, PITCH apart, all swinging square to it: PERIOD is the pendulum's own on a chain CHAIN long. Each is a
# quarter of a beat behind the one before, so that the crossings run on towards the altar, STEP_ON after each other. A pawn that
# leaps keeps its bowl's speed (RagdollPawn.carryVel) and is AIR in the air.
COUNT, PLATE, PITCH, PERIOD, LAG = 7, 1.4, 3.5, 6.0, 270
CHAIN = 9.81 * (PERIOD / (2 * math.pi)) ** 2
SWING = [2.0 + .6 * i / (COUNT - 1) for i in range(COUNT)]
AIR, TAKE, LAND = .6, PLATE - .1, PLATE - .25
STEP_ON = (LAG - 180) / 360 * PERIOD
OMEGA = 2 * math.pi / PERIOD
# name, pace, how far his leap goes, how well he judges the moment (seconds, one sigma), how long he takes to look
PLAYERS = (("처음 하는 사람", 2.5, 1.5, .30, .5), ("보통", 3.0, 1.8, .20, .35), ("잘하는 사람", 3.6, 2.2, .10, .2))


def across(i, t):
    return SWING[i] * math.sin(OMEGA * t - math.radians(LAG) * i)


def across_speed(i, t):
    return SWING[i] * OMEGA * math.cos(OMEGA * t - math.radians(LAG) * i)


def lands(i, t, reach):
    """Whether a leap from censer i at t comes down on the next one."""
    miss = across(i + 1, t + AIR) - across(i, t) - across_speed(i, t) * AIR
    return math.hypot(miss, PITCH) - TAKE - LAND <= reach


def windows(i, reach, dt=.01):
    n = int(round(PERIOD / dt))
    on = [lands(i, k * dt, reach) for k in range(n)]
    out = []
    for k in range(n):
        if on[k] and not on[k - 1]:
            m = 0
            while m < n and on[(k + m) % n]:
                m += 1
            out.append((k * dt, m * dt))
    return out


def old_window(reach, swing=3.5, period=7.5, gap=.78, dt=.01):
    """v4's: swinging along the way, neighbours in opposite beat, GAP apart where they come together."""
    w, pitch, n = 2 * math.pi / period, 2 * (swing + PLATE) + gap, int(round(period / dt))
    ok = 0
    for k in range(n):
        t = k * dt
        s = swing * math.sin(w * t) + swing * w * math.cos(w * t) * AIR
        ok += abs(pitch - swing * math.sin(w * (t + AIR)) - s) - TAKE - LAND <= reach
    return ok * dt


def cross(player, rng, table):
    _, pace, reach, judge, look = player
    t = start = rng.random() * PERIOD
    falls = 0
    while True:
        t += look + 2 * AIR                     # onto the first: the ledge is as wide as its swing
        i, ready = 0, t + (2 * PLATE - .9) / pace + look / 2
        while i < COUNT - 1:
            aim = min(a + m / 2 + math.ceil((ready - a - m / 2) / PERIOD) * PERIOD for a, m in table[i])
            go = aim + rng.gauss(0, judge)
            if not lands(i, go, reach):
                break
            t, i = go + AIR, i + 1
            ready = t + (2 * PLATE - .9) / pace + look / 2
        else:
            return ready + AIR - start, falls
        falls += 1
        t = go + .8 + 1.5 + 1.5 + 3 / pace      # down, back at the gallery, up to its edge


def censers(n=600):
    rng = random.Random(5)
    rows = []
    for player in PLAYERS:
        table = [windows(i, player[2]) for i in range(COUNT - 1)]
        got = [cross(player, rng, table) for _ in range(n)]
        times = [g[0] for g in got]
        rows.append((player[0], quantile(times, .5), quantile(times, .9), sum(g[1] for g in got) / n, table[0][0][1], table[-1][0][1]))
    return rows


def opposite():
    """The same with neighbours in plain opposite beat, everybody level with everybody at once."""
    global LAG
    keep, LAG = LAG, 180
    try:
        return censers()
    finally:
        LAG = keep


def main():
    say = []
    say.append("왕실 예배당 분수 안뜰 — 셈 (2026-12-25, 손으로 만든 모형, 사람이 달려 본 것이 아님)\n")
    say.append(f"1  방: 고리 셋 {RINGS[0]:.1f} / {RINGS[1]:.1f} / {RINGS[2]:.1f} m, 접시 {DISHES[0]} + {DISHES[1]} + {DISHES[2]}. 방 너비 {2 * 16.5:.0f} -> {2 * ROOM_IN:.1f} m, 물 지름 23 -> {2 * POOL:.1f} m")
    say.append(f"   북쪽 벽(정문)은 z {FACADE:.1f}, 그 벽의 반 너비 {ROOM_IN * math.tan(math.pi / 8):.2f} m(문 셋의 반 너비 {DOOR_X[2] + 2.75:.2f} m). 뒤의 모든 자리가 북쪽으로 {SHIFT:.1f} m, 출구 z 136 -> {136 + SHIFT:.1f}")
    say.append(f"   층계는 북에서 {STAIR_A1:.0f}도 ~ {STAIR_A0:.0f}도, 좌우 같음. 길이 {STAIR_LONG:.1f} m(지금과 같음)\n")
    say.append("2  층계 (물결의 박자 · 조개 다섯은 지금과 같음)")
    for name, heads, mid, nine in stairs():
        say.append(f"   {name} 한 층계에 {heads}명: 중앙값 {mid:.1f}초 · 열에 아홉 {nine:.1f}초 안")
    say.append(f"\n3  세 문: {DOOR_EVERY}초마다 하나씩 돎, 왼 - 가운데 - 오른 - 가운데, 한 번에 {DOOR_ROOM}명, 도는 데 {TURN}초 (층계 머리에서 문 밖까지)")
    for kind, a, a9, b, b9 in doors():
        say.append(f"   {kind}: 지금(셋 다 언제나) {a:.1f}초 (열에 아홉 {a9:.1f}) -> 하나씩 {b:.1f}초 ({b9:.1f})")
    say.append(f"\n4  향로 일곱: 간격 {PITCH} m, 좌우 {SWING[0]:.1f} -> {SWING[-1]:.1f} m, 한 번 오감 {PERIOD:.0f}초(사슬 {CHAIN:.1f} m 진자의 제 주기), 만남은 {STEP_ON:.1f}초마다 하나씩 앞으로, 놓치면 {PERIOD / 2:.0f}초 뒤")
    for name, mid, nine, falls, w0, w1 in censers():
        say.append(f"   {name}: 중앙값 {mid:.1f}초 · 열에 아홉 {nine:.1f}초 안 · 떨어짐 {falls:.1f}번 · 뛸 수 있는 동안 {w0:.2f} -> {w1:.2f}초")
    say.append(f"   흔들림 끝에서 사슬이 기우는 각도 {math.degrees(math.asin(SWING[0] / CHAIN)):.0f} ~ {math.degrees(math.asin(SWING[-1] / CHAIN)):.0f}도")
    say.append("   견줌 — 이웃끼리 딱 반대로(반 박자) 흔들리면: " + " / ".join(f"{name} {mid:.1f}초 · 떨어짐 {falls:.1f}번" for name, mid, _, falls, _, _ in opposite()))
    say.append(f"   견줌 — v4 공중그네: 달려 뛸 수 있는 동안 {old_window(1.5):.2f}초, 뛸 곳 넷, 서 있어도 잃는 것 없음")
    text = "\n".join(say) + "\n"
    print(text)
    if len(sys.argv) > 1:
        with open(sys.argv[1], "w", encoding="utf-8", newline="\n") as f:
            f.write(text)


if __name__ == "__main__":
    main()

"""The Royal Chapel, 2026-12-24: the numbers behind the ideas for the baptistery's way up (R1131, proposal 3.15).

    python chapel_stair_ideas_model.py [numbers.txt]

Having played v5 the user found the way up from the font's east landing to the north balcony too short and too easy, so that the
angel's fountain, which throws one straight up there, hardly saves anything; they thought of wax running down it with certain
footholds only, and asked what would suit a chapel best. This works out, by hand-sized models only:

    0  the stair as it stands, and the fountain
    1  idea A: the great candle that boils over - waves of wax down the stair, giant shells to stand in while they pass
    2  idea B: the user's own words as they are - wax that never stops running, footholds that stand still in it
    3  idea C: no wax - shells that fill with water and tip over

Nobody has run any of it. The pawn's numbers are the game's own (RoyalChapelRules, numbers.md); the players are guesses.
The pictures (chapel_stair_ideas_scenes.py) read the layout from here.
"""
import math
import random
import sys

G = 9.81
RUN, SPRINT = 2.5, 3.6
JUMP_AIR = .69

# ---------------------------------------------------------------- 0  the stair as it stands (RoyalChapelRules.Font)
LANDING_Y, LOFT_Y, STAIR_A0, STAIR_A1, STAIR_IN, STAIR_MID, ROOM_IN = -.5, 5.0, 84.0, 10.0, 13.0, 14.75, 16.5
LONG = math.radians(STAIR_A0 - STAIR_A1) * STAIR_MID
RISE = LOFT_Y - LANDING_Y
JET_WARN, JET_UP, HIPS = 2.0, 11.9, .256
BOTS_NOW = 8.6                  # what the bots of v5 took for it (35 of them, four whole courses)
COURSE_NOW = 138.9              # and for the whole course (medians)


def jet_seconds():
    """From the angel's basin up and over onto the balcony."""
    return (JET_UP + math.sqrt(JET_UP * JET_UP - 2 * G * RISE)) / G


def quantile(xs, q):
    xs = sorted(xs)
    return xs[min(len(xs) - 1, int(q * len(xs)))]


# Three players: how fast they go, how long before they set off, how well they judge what is coming (seconds, one sigma), the
# room they leave themselves, how often a hop onto a small foothold fails.
PLAYERS = (("처음 하는 사람", RUN, .55, .45, .55, .16), ("보통", 3.0, .35, .30, .25, .08), ("잘하는 사람", SPRINT, .20, .12, .05, .03))

# ---------------------------------------------------------------- 1  the wave and the shells
# Every PERIOD the great candle at the stair's head boils over. The wave's front comes down at FRONT, WAVE long; whoever it meets
# outside a shell goes down with it at CARRY until it has gone by and needs GET_UP. SHELLS of them stand on the stair, by the
# wall and by the pool in turn (ACROSS from one side's to the other's), GAP apart up it, ROOM in each.
# Looked over on 12-24: 3 to 6 shells, a wave every 3.6 to 4.5 s. With five and 4.2 s one shell a wave is safe for everybody and
# two are a gamble for the middling player; with four he never gets two, with six he always does; three lose the beginner.
PERIOD, FRONT, WAVE, CARRY, GET_UP = 4.2, 6.0, 3.0, 3.4, .7
SHELLS, ROOM, ACROSS = 5, 2, 1.8
GAP = LONG / (SHELLS + 1)
STEP_IN = .15                   # turning in behind a shell
UNDER = WAVE / (FRONT - CARRY)  # how long one goes down with it, and how far
WASHED = CARRY * UNDER


def passes(s, k):
    """When wave k's front comes to s metres up the stair."""
    return k * PERIOD + (LONG - s) / FRONT


def coming(s, t):
    """The first wave whose front has yet to come to s."""
    return math.ceil((t - (LONG - s) / FRONT) / PERIOD - 1e-9)


def way(s, to):
    """How far it is from s metres up to shell `to` (0: the landing, SHELLS + 1: the balcony)."""
    side = 0.0
    if 0 < to <= SHELLS and s > .1:
        at = s / GAP
        side = ACROSS / 2 if abs(at - round(at)) > .02 else ACROSS if (to - round(at)) % 2 else 0.0
    return math.hypot(to * GAP - s, side)


def choose(rng, player, s, ready, k, full=()):
    """The farthest shell he believes he reaches before wave k does, or None."""
    _, pace, _, judge, spare, _ = player
    off = rng.gauss(0, judge)
    for to in range(SHELLS + 1, math.floor(s / GAP + .02), -1):
        if to in full:
            continue
        have = passes(to * GAP, k) - ready
        if have + off > way(s, to) / pace + STEP_IN + spare:
            return to
    return None


def run(rng, player, s, ready, k, to):
    """He goes for shell `to`: (when, how far up, whether wave k took him)."""
    takes = way(s, to) / (player[1] * rng.uniform(.92, 1.04)) + STEP_IN
    if ready + takes <= passes(to * GAP, k):
        return ready + takes, to * GAP, False
    up = (to * GAP - s) / takes                             # where the front meets him
    t = (LONG + FRONT * k * PERIOD - s + up * ready) / (FRONT + up)
    x = min(LONG, s + up * (t - ready))
    return t + UNDER + GET_UP, max(0.0, x - WASHED), True


def climb(rng, player, start):
    """One pawn alone from the landing: (seconds, waves that took him)."""
    t, s, swept = start, 0.0, 0
    for _ in range(400):
        k = coming(s, t)
        t = max(t, passes(s, k - 1) + WAVE / FRONT)         # one is going over his shell: he stays in it
        ready = t + player[2] * rng.uniform(.7, 1.4)
        to = choose(rng, player, s, ready, coming(s, ready))
        if to is None:
            back = math.floor(s / GAP + .02) * GAP          # out in the open: down into the shell below
            t = max(ready + (s - back) / player[1], passes(back, k) + WAVE / FRONT)
            s = back
            continue
        t, s, hit = run(rng, player, s, ready, coming(s, ready), to)
        swept += hit
        if s >= LONG - 1e-6:
            return t - start, swept
    return t - start, swept


def waves(n=4000, seed=9):
    rng = random.Random(seed)
    rows = []
    for player in PLAYERS:
        got = [climb(rng, player, rng.uniform(0, PERIOD)) for _ in range(n)]
        times = [g[0] for g in got]
        rows.append((player[0], quantile(times, .1), quantile(times, .5), quantile(times, .9), sum(g[1] for g in got) / n))
    return rows


def crowd(arrivals, rng):
    """Pawns coming to the landing at `arrivals`; three squeeze into a shell for two every other time, the rest are shoved out."""
    pawns = [dict(t0=a, t=a, s=0.0, who=rng.choices(PLAYERS, (.3, .5, .2))[0], swept=0, shoved=0, done=None) for a in arrivals]
    k = coming(0.0, min(arrivals))
    for k in range(k, k + 200):
        left = [p for p in pawns if p["done"] is None]
        if not left:
            break
        inside = {}
        for p in sorted(left, key=lambda p: -p["s"]):
            front = passes(p["s"], k)
            if p["t"] >= front:                             # not there yet
                continue
            ready = max(p["t"], passes(p["s"], k - 1) + WAVE / FRONT) + p["who"][2] * rng.uniform(.7, 1.4)
            full = [i for i, them in inside.items() if len(them) >= ROOM + 1]
            to = choose(rng, p["who"], p["s"], ready, k, full) if ready < front else None
            if to is None:
                back = math.floor(p["s"] / GAP + .02)
                p["s"], p["t"] = back * GAP, max(ready, passes(back * GAP, k) + WAVE / FRONT)
                if back:
                    inside.setdefault(back, []).append(p)
                continue
            p["t"], p["s"], hit = run(rng, p["who"], p["s"], ready, k, to)
            p["swept"] += hit
            if p["s"] >= LONG - 1e-6:
                p["done"] = p["t"] - p["t0"]
            elif not hit:
                inside.setdefault(to, []).append(p)
        for i, them in inside.items():
            rng.shuffle(them)
            while len(them) > ROOM + (rng.random() < .5):
                p = them.pop()
                p["shoved"] += 1
                p["t"], p["s"] = passes(i * GAP, k) + UNDER + GET_UP, max(0.0, i * GAP - WASHED)
    return [(p["done"], p["swept"], p["shoved"]) for p in pawns if p["done"] is not None]


def crowds(n=300, seed=21):
    rng = random.Random(seed)
    rows = []
    for name, make in (("흩어져서 (열둘이 90초에 걸쳐)", lambda: sorted(rng.uniform(5, 95) for _ in range(12))),
                       ("뭉쳐서 (열둘이 10초 안에)", lambda: sorted(rng.uniform(0, 10) for _ in range(12)))):
        got = [r for _ in range(n) for r in crowd(make(), rng)]
        times = [g[0] for g in got]
        rows.append((name, quantile(times, .5), quantile(times, .9), sum(g[1] for g in got) / len(got), sum(g[2] for g in got) / len(got)))
    return rows


# ---------------------------------------------------------------- 2  footholds in wax that never stops
STONES = 8                      # a hop apart
STONE_GAP = LONG / (STONES + 1)
STONE_REST = (.55, .35, .20)    # what each player needs on one before the next hop
SLIDE = 3.0                     # the chute's wax


def stones(n=4000, seed=5):
    rng = random.Random(seed)
    out = []
    for (name, _, _, _, _, miss), rest in zip(PLAYERS, STONE_REST):
        times, misses = [], 0
        for _ in range(n):
            t, at = 0.0, 0
            while at <= STONES:
                t += JUMP_AIR + rest * rng.uniform(.7, 1.5)
                if rng.random() < miss:     # in the wax: down past the one he came from
                    misses += 1
                    t += 2 * STONE_GAP / SLIDE + .4
                    at = max(0, at - 1)
                else:
                    at += 1
            times.append(t)
        out.append((name, quantile(times, .5), quantile(times, .9), misses / n))
    return out


# ---------------------------------------------------------------- 3  shells that fill and tip
# BOWLS of them up the wall; each stands and fills for FILL, goes over and comes back for TIPPED, LAG after the one below it (the
# other way about, with the tipping coming down to meet him, not even the good player got up). Whoever is still in it is poured
# into the one below.
BOWLS, FILL, TIPPED, LAG = 8, 3.2, 1.4, .9


def bowls(n=4000, seed=13):
    rng = random.Random(seed)
    beat = FILL + TIPPED
    rows = []

    def left(i, when):
        """How long till shell i goes over."""
        return FILL - (when - i * LAG) % beat

    for name, _, react, judge, spare, miss in PLAYERS:
        times, poured = [], 0
        for _ in range(n):
            t = start = rng.uniform(0, beat)
            at = 0                          # 0: the landing
            for _step in range(400):
                t += react * rng.uniform(.8, 1.5)
                if at and left(at, t) <= 0:
                    poured += 1
                    t += 1.3
                    at -= 1
                    continue
                if at == BOWLS:
                    t += JUMP_AIR
                    break
                room = left(at + 1, t + JUMP_AIR)
                if room + rng.gauss(0, judge) < react + JUMP_AIR * .4 + spare and (not at or left(at, t) > .6):
                    t += .15
                    continue
                t += JUMP_AIR
                if room <= 0 or rng.random() < miss:
                    poured += 1
                    t += 1.3
                    at = max(0, at - 1)
                else:
                    at += 1
            times.append(t - start)
        rows.append((name, quantile(times, .5), quantile(times, .9), poured / n))
    return rows


def report():
    say = []
    add = say.append
    add("왕실 예배당 세례당 오르막 — 아이디어의 셈 (2026-12-24, 손으로 만든 모형, 사람이 달려 본 것이 아님)")
    add("")
    jet = jet_seconds()
    add(f"0  지금: 가운데 길이 {LONG:.1f} m, 높이 {RISE:.1f} m, 기울기 {math.degrees(math.atan2(RISE, LONG)):.1f}도, 폭 3.5 ~ 4.9 m")
    add(f"   달려서 {LONG / RUN:.1f}초, 질주로 {LONG / SPRINT:.1f}초. 봇 35명 중앙값 {BOTS_NOW}초, 떨어짐 0")
    add(f"   천사 분수: 예고 {JET_WARN:.0f}초 + 나는 데 {jet:.1f}초 = {JET_WARN + jet:.1f}초 -> 지금 아끼는 시간 {BOTS_NOW - JET_WARN - jet:.1f}초(봇), 질주하는 사람은 {LONG / SPRINT - JET_WARN - jet:.1f}초")
    add("")
    add(f"1  가. 촛농 물결: {PERIOD}초마다, 앞머리 {FRONT:.0f} m/s, 길이 {WAVE:.0f} m. 조개 {SHELLS}개({GAP:.1f} m마다 벽 쪽 · 못 쪽 번갈아, {ROOM}명 자리). 휩쓸리면 {WASHED:.1f} m 되밀리고 {UNDER + GET_UP:.1f}초")
    mids = []
    for name, early, mid, late, hit in waves():
        mids.append(mid)
        add(f"   {name:<8} 빠르면 {early:4.1f} · 중앙값 {mid:4.1f}초 · 열에 아홉 {late:4.1f}초 안 · 휩쓸림 {hit:.1f}번")
    for name, mid, late, hit, shoved in crowds():
        add(f"   {name}: 중앙값 {mid:.1f}초 · 열에 아홉 {late:.1f}초 안 · 휩쓸림 {hit:.1f}번 · 조개에서 밀려남 {shoved:.1f}번")
    add(f"   분수가 아끼는 시간: 보통 {mids[1] - JET_WARN - jet:.0f}초 · 잘하는 사람 {mids[2] - JET_WARN - jet:.0f}초. 온 구간 중앙값 {COURSE_NOW:.0f}초 -> {COURSE_NOW + mids[1] - BOTS_NOW:.0f}초쯤")
    add("")
    add(f"2  나. 말씀 그대로: 멈추지 않고 흐르는 촛농({SLIDE:.0f} m/s)에 안 미끄러지는 발판 {STONES}개({STONE_GAP:.1f} m마다)")
    for name, mid, late, miss in stones():
        add(f"   {name:<8} 중앙값 {mid:4.1f}초 · 열에 아홉 {late:4.1f}초 안 · 헛디딤 {miss:.1f}번")
    add("")
    add(f"3  다. 조개 물받이 {BOWLS}개: {FILL}초 차고 {TIPPED}초 기욺, 쏟아지면 바로 아래 조개로")
    for name, mid, late, hit in bowls():
        add(f"   {name:<8} 중앙값 {mid:4.1f}초 · 열에 아홉 {late:4.1f}초 안 · 쏟아짐 {hit:.1f}번")
    return "\n".join(say) + "\n"


if __name__ == "__main__":
    text = report()
    if len(sys.argv) > 1:
        with open(sys.argv[1], "w", encoding="utf-8", newline="\n") as f:
            f.write(text)
    sys.stdout.reconfigure(encoding="utf-8")
    print(text)

"""The Royal Chapel, 2026-12-24: the numbers behind the fifth round of ideas (R1186, proposal 3.14).

    python chapel_ideas_v5_model.py [numbers.txt]

The user played v4 and asked for three places to be thought over anew: the wax chute (one dive goes all the way down, the drips
might as well not be there), the organ's first act (it reads as nothing) and the censers (too easy, and nobody sees censers).
This works out, by hand-sized models only, what the three proposed devices would do:

    1  the votive candles as a pinball slope     a pawn as a disc sliding down a slope full of glass candles and empty sockets
    2  the three keyboards                       a runner after the key that is about to sound
    3  the censers as Newton's cradle            the pendulum's beat, the windows, the row

Nobody has run any of it. The pawn's numbers are the game's own (numbers.md; RagdollPawn's dive), the players are guesses.
The sheet (chapel_ideas_v5.py) reads the layouts from here.
"""
import math
import random
import sys

G = 9.81
RUN, SPRINT = 2.5, 3.6
JUMP_RISE, JUMP_AIR = .87, .69

# ---------------------------------------------------------------- 1  the slope of votive candles
# The chute as it stands (RoyalChapelRules): 23.5 m on the plan, 8 m down, 10 m between its walls; the wax on it runs 3 m/s.
PLAN, DROP, HALF, FLOW = 23.5, 8.0, 5.0, 3.0
TILT = math.atan2(DROP, PLAN)
LONG = math.hypot(PLAN, DROP)
MU = .08                                    # a dive's friction on a slope this steep
DIVE_ADD, DIVE_MAX, DIVE_LAST, DIVE_AGAIN = 3.0, 8.0, 1.4, .35   # it is up again after 1.4 s however fast it goes
UP_TIME = .45                               # getting up, sliding on
PAWN_R = .3

CUP_R, CUP_TALL = .85, 1.25                 # a glass
# It throws whoever touches it off to the side it was touched on, and on down the slope: so one can aim for a glass's left or
# right. (Thrown straight off the glass, as a pinball's bumper does, a pawn that meets one head on only hops on top of it.)
KICK_SIDE, KICK_ON, LIMP, UP_AGAIN = 4.2, 2.4, .45, .35
HOLE_R = .85
ROW0, ROW_STEP, ROWS = 4.0, 3.5, 6
COLS_ODD, COLS_EVEN = (-3.7, 0.0, 3.7), (-1.75, 1.75)


def lattice():
    """Every socket: (row, u across, w down the slope)."""
    out = []
    for r in range(ROWS):
        for u in (COLS_ODD if r % 2 == 0 else COLS_EVEN):
            out.append((r, u, ROW0 + r * ROW_STEP))
    return out


# Which sockets stand empty. One pattern here for the picture; in the game the seed would pick one of several looked over.
# Tried on 12-24 with two to four of them, five patterns each: with three, who only dives falls in four times of ten, who picks
# his line twice or so.
HOLES = {(1, 1.75), (3, -1.75), (4, 3.7)}


def cups_and_holes(empty=None):
    cups, holes = [], []
    for r, u, w in lattice():
        (holes if (r, u) in (HOLES if empty is None else empty) else cups).append((u, w))
    return cups, holes


def meets(u, w, du, dw, cu, cw, r):
    """How far along (du, dw) from (u, w) one comes to the round (cu, cw, r), or None."""
    x, y = cu - u, cw - w
    along = x * du + y * dw
    off = x * x + y * y - along * along
    if along <= 0 or off >= r * r:
        return None
    return max(0.0, along - math.sqrt(r * r - off))


def free_run(u, w, angle, cups, holes, far=9.0):
    """How far one slides from (u, w) at `angle` off straight down before touching anything, and what that is."""
    du, dw = math.sin(angle), math.cos(angle)
    best, what = far, "free"
    if dw > 0 and (LONG - w) / dw < best:
        best, what = far, "end"
    if abs(du) > 1e-6:
        s = (math.copysign(HALF - PAWN_R, du) - u) / du
        if s < best and w + dw * s < LONG:
            best, what = max(0.0, s), "wall"
    for rounds, r, name in ((holes, HOLE_R, "hole"), (cups, CUP_R + PAWN_R, "cup")):
        for cu, cw in rounds:
            s = meets(u, w, du, dw, cu, cw, r)
            if s is not None and s < best:
                best, what = s, name
    return best, what


def slide(rng, looks, cups, holes, trace=None, start=None):
    """One pawn from the top: (seconds, touches, fell). looks: it picks a line each time it is on its feet; else straight down."""
    dt = .02
    u, w = (rng.uniform(-4.0, 4.0) if start is None else start), 0.0
    vu, vw = 0.0, SPRINT
    t, state, clock, bumps, rising = 0.0, "up", 0.0, 0, UP_TIME
    touched = -1.0
    while t < 40:
        t += dt
        clock += dt
        if state == "up" and clock >= DIVE_AGAIN:
            angle = rng.gauss(0, math.radians(3))
            if looks:
                best = None
                for k in range(-11, 12):
                    a = math.radians(k * 5)
                    far, what = free_run(u, w, a, cups, holes)
                    worth = far * math.cos(a) - (6 if what == "hole" else 0)
                    if best is None or worth > best[0]:
                        best = (worth, a)
                angle = best[1] + rng.gauss(0, math.radians(7))
            along = max(0.0, vu * math.sin(angle) + vw * math.cos(angle))
            speed = max(along, min(along + DIVE_ADD, DIVE_MAX))
            vu, vw = speed * math.sin(angle), speed * math.cos(angle)
            state, clock = "dive", 0.0
        elif state in ("dive", "bump") and clock >= (DIVE_LAST if state == "dive" else LIMP):
            state, clock, rising = "rise", 0.0, UP_TIME if state == "dive" else UP_AGAIN
        elif state == "rise" and clock >= rising:
            state, clock = "up", 0.0
        # the wax under it runs down at FLOW: friction works against what it does over the wax
        ru, rw = vu, vw - FLOW
        over = math.hypot(ru, rw)
        if state in ("dive", "bump"):
            grip = (MU if state == "dive" else .2) * G * math.cos(TILT)
            if over > 1e-6:
                k = min(1.0, grip * dt / over)
                vu, vw = vu - ru * k, vw - rw * k
            vw += G * math.sin(TILT) * dt
        else:                               # on its feet, running down
            au, aw = 0 - vu, (FLOW + RUN) - vw
            k = min(1.0, 7.0 * dt / max(1e-6, math.hypot(au, aw)))
            vu, vw = vu + au * k, vw + aw * k
        u, w = u + vu * dt, w + vw * dt
        if abs(u) > HALF - PAWN_R:
            u = math.copysign(HALF - PAWN_R, u)
            vu = -.35 * vu
        for cu, cw in holes:
            if abs(w - cw) < HOLE_R and math.hypot(u - cu, w - cw) < HOLE_R - .1:
                if trace is not None:
                    trace.append((u, w, t, "fell"))
                return t, bumps, True
        for cu, cw in cups:
            du, dw = u - cu, w - cw
            if abs(dw) > CUP_R + PAWN_R:
                continue
            d = math.hypot(du, dw)
            if d < CUP_R + PAWN_R:
                nu, nw = du / d, dw / d
                if t - touched > .2:
                    side = math.copysign(1.0, du if abs(du) > .08 else rng.uniform(-1, 1))
                    if abs(cu + side * (CUP_R + PAWN_R)) > HALF - PAWN_R:
                        side = -side                                  # no way through between this glass and the wall
                    vu, vw = side * KICK_SIDE, max(KICK_ON, .35 * vw)
                    bumps += 1
                    touched = t
                    state, clock = "bump", 0.0
                u, w = cu + nu * (CUP_R + PAWN_R), cw + nw * (CUP_R + PAWN_R)
        if trace is not None:
            trace.append((u, w, t, state))
        if w >= LONG:
            return t, bumps, False
    return t, bumps, True


def quantile(xs, q):
    xs = sorted(xs)
    return xs[min(len(xs) - 1, int(q * len(xs)))]


def pinball(n=300, seed=11, empty=None):
    cups, holes = cups_and_holes(empty)
    rng = random.Random(seed)
    rows = []
    for name, looks, c, h in (("지금(아무것도 없는 비탈에 다이빙)", False, [], []), ("핀볼 · 그냥 아래로 다이빙", False, cups, holes), ("핀볼 · 보고 방향을 고름", True, cups, holes)):
        done, bumps, falls, whole = [], [], 0, []
        for _ in range(n):
            total = 0.0
            for _again in range(30):
                t, b, fell = slide(rng, looks, c, h)
                bumps.append(b)
                total += t
                if not fell:
                    done.append(t)
                    break
                falls += 1
                total += 1.5 + 1.0          # the pit, back at the top, a step to the edge
            whole.append(total)
        rows.append((name, quantile(done, .5), quantile(done, .9), sum(bumps) / len(bumps), falls / (falls + len(done)), quantile(whole, .5), quantile(whole, .9)))
    return rows


# ---------------------------------------------------------------- 2  three keyboards
KEY_WIDE, KEY_DEEP, KEYS, STEP = 1.2, 3.0, 8, 2.65   # the ranks' step as it stands: three of them from the floor to the ledge
BLACK_WIDE, BLACK_DEEP, BLACK_TALL = .62, 1.8, .45
BLACK_AFTER = (0, 1, 3, 4, 5)               # C D | E F G | A B C: the black ones stand after these white ones
# (glows before it goes down, stays down) for the notes that take one onto the 2nd keyboard, the 3rd and the ledge
TEMPO = ((.8, 1.6), (.7, 1.15), (.6, .8))
KEY_DOWN, KEY_UP = .25, .5


def keyboards(n=4000, seed=3, late=.35, pace=3.1, blocked=.12):
    """A runner after the sounding key: seconds on each keyboard, notes missed."""
    rng = random.Random(seed)
    out = []
    for glow, hold in TEMPO:
        times, misses = [], 0
        beat = glow + KEY_DOWN + hold       # the next key glows as this one comes up
        for _ in range(n):
            at, key = rng.uniform(.5, KEYS - .5) * KEY_WIDE, rng.randrange(KEYS)
            t = -rng.uniform(0, beat)       # he comes somewhere in the note that sounds now
            first = True
            while True:
                centre = (key + .5) * KEY_WIDE
                way = max(0.0, abs(at - centre) - (KEY_WIDE / 2 - .3))
                left = beat - (0 if not first else -t) - late
                reach = way <= left * pace and left > .2
                if reach and rng.random() > blocked:
                    times.append(t + beat + KEY_UP)
                    break
                misses += 1
                at += math.copysign(min(way, max(0.0, left) * pace), centre - at)
                t += beat
                first = False
                key = (key + rng.choice((-3, -2, -1, 1, 2, 3))) % KEYS
        out.append((glow, hold, beat, quantile(times, .5), quantile(times, .9), misses / n))
    return out


# ---------------------------------------------------------------- 3  the censers as Newton's cradle
# The way over as it stands: 32.5 m from the east gallery's edge to the altar's foot.
SPAN, BALLS, BALL_R, CHAIN = 32.5, 7, 1.5, 12.0
NEAR = .6                                    # between the end censer at the end of its swing and the ledge
SWING = (SPAN - BALLS * 2 * BALL_R) / 2 - NEAR
PLATE_R = 1.3


def cradle():
    a = math.asin(SWING / CHAIN)
    period = 2 * math.pi * math.sqrt(CHAIN / G) * (1 + a * a / 16)
    rise = CHAIN * (1 - math.cos(a))
    speed = math.sqrt(2 * G * rise)
    reach = 1.4                              # a running jump's gap, taken short
    edge = NEAR + (BALL_R - PLATE_R)         # plate's edge to the ledge, at its nearest
    window = 2 * math.acos(1 - (reach - edge) / SWING) / (2 * math.pi) * period
    row = (BALLS - 2) * 2 * BALL_R           # from the first of the still ones to the last censer
    return dict(angle=math.degrees(a), period=period, beat=period / 2, rise=rise, speed=speed, window=window, row=row, need=row / period, whole=period * 1.5)


def ship(long=18.0, r=3.2):
    """The other last course: one censer of 6.4 m for everybody."""
    half = SPAN / 2 - r - .5
    a = math.asin(half / long)
    rise = long * (1 - math.cos(a))
    return dict(half=half, angle=math.degrees(a), rise=rise, speed=math.sqrt(2 * G * rise), period=2 * math.pi * math.sqrt(long / G) * (1 + a * a / 16))


def ski(first=9.5, up=13.0, gap=5.5, drop=1.7):
    """The other slide: from the top in one dive to the lip, and over."""
    run = first / math.cos(TILT)
    slow = G * math.sin(TILT) - MU * G * math.cos(TILT)
    v = math.sqrt((SPRINT + DIVE_ADD) ** 2 + 2 * slow * run)
    a = math.radians(up)
    vx, vy = v * math.cos(a), v * math.sin(a)
    t = (vy + math.sqrt(vy * vy + 2 * G * drop)) / G
    return dict(lip=v, air=t, far=vx * t, gap=gap)


def lines():
    out = ["왕실 예배당 다섯째 아이디어(제안서 3.14)의 셈 — 손으로 만든 모형이고, 사람이 달려 본 것이 아니다.", ""]
    out.append(f"1. 봉헌초 핀볼: 비탈 {LONG:.1f} m, {math.degrees(TILT):.1f}도, 폭 {2 * HALF:.0f} m. 유리 초 {len(cups_and_holes()[0])}개(지름 {2 * CUP_R:.1f} m), 빈 자리 {len(cups_and_holes()[1])}곳(지름 {2 * HOLE_R:.1f} m).")
    for name, mid, slow, bumps, fell, whole, whole90 in pinball():
        out.append(f"   {name}: 한 번에 내려가면 {mid:.1f}초(열에 아홉 {slow:.1f}초 안), 부딪침 {bumps:.1f}번, 빠질 확률 {fell * 100:.0f} %, 빠진 것까지 {whole:.1f}초(열에 아홉 {whole90:.1f}초 안)")
    out.append("")
    out.append(f"2. 건반 세 단: 흰건반 {KEYS}개(폭 {KEY_WIDE} m, 깊이 {KEY_DEEP} m), 한 단 {STEP} m.")
    total = 0
    for k, (glow, hold, beat, mid, slow, miss) in enumerate(keyboards()):
        total += mid
        out.append(f"   {k + 1}단 → {'선반' if k == 2 else str(k + 2) + '단'}: 빛남 {glow}초 + 내려와 있음 {hold}초, 음 하나 {beat:.2f}초. 보통 {mid:.1f}초(열에 아홉 {slow:.1f}초 안), 놓치는 음 {miss:.2f}개")
    out.append(f"   세 단 합 약 {total:.0f}초")
    out.append("")
    c = cradle()
    out.append(f"3. 향로 요람: 향로 {BALLS}개(지름 {2 * BALL_R:.0f} m), 사슬 {CHAIN:.0f} m, 끝 향로가 {SWING:.2f} m({c['angle']:.0f}도) 튄다. {c['beat']:.2f}초마다 '딱', 부딪칠 때 초당 {c['speed']:.1f} m, 끝에서 {c['rise']:.2f} m 올라감.")
    out.append(f"   올라탈 수 있는 틈 {c['window']:.1f}초(한 바퀴 {c['period']:.1f}초마다), 멈춘 줄 {c['row']:.0f} m를 한 바퀴 안에 지나려면 초당 {c['need']:.1f} m(달리기 2.5), 잘하면 올라타서 내리기까지 {c['whole']:.1f}초.")
    j, s = ski(), ship()
    out.append("")
    out.append(f"대안. 촛농 스키점프: 턱에서 초당 {j['lip']:.1f} m, {j['air']:.2f}초 날아 {j['far']:.1f} m — 틈 {j['gap']:.1f} m는 뛰어서는(질주 점프와 다이빙으로 3.8 m) 못 건넌다.")
    out.append(f"   거대 향로 하나: 지름 6.4 m, 사슬 18 m, 좌우 {s['half']:.1f} m({s['angle']:.0f}도), 한 번 오가는 데 {s['period']:.1f}초, 가장 빠를 때 초당 {s['speed']:.1f} m, 끝이 가운데보다 {s['rise']:.1f} m 높다.")
    return out


if __name__ == "__main__":
    text = "\n".join(lines())
    print(text)
    if len(sys.argv) > 1:
        with open(sys.argv[1], "w", encoding="utf-8", newline="\n") as f:
            f.write(text + "\n")

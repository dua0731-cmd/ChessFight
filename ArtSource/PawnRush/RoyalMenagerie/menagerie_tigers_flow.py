# R1121 1-7 Royal Menagerie, beat 1 after the user's look in Unity (12-22: down a little faster, up much faster, not always
# the same way, no 90 degree turn - slow down and bite). A flow model of the tigers' lane, the device as it was before that
# change ("before") beside the device now ("now"), the same guessed pawns and the same seed on both; and how wide a way the
# tigers leave. menagerie_tiger.py is the record of picking the device (12-20: "do not rerun it") and walks one runner only;
# this one follows menagerie_elephants.py. The device rules are the C#'s (RoyalMenagerieTimes "1 tigers",
# MeatLineTiger.FixedUpdate), copied by hand: change one, change the other. The hill's hummocks (0.2 m) are left out.
#
# The pawns are a guess, not people: they run the carpet (the lane's middle) at 2.5 m/s with a side of their own, step out
# round a tiger lying in their way, and when a run whose tell has begun is going to meet them some notice it (the less time
# it leaves, the fewer: menagerie_layout.miss) and sprint through or wait it out, the others run on. Nobody has run the
# lane; this only compares two devices and gives numbers for the budget.
#
#   "C:/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" menagerie_tigers_flow.py
#
# Writes menagerie_tigers_flow_numbers.txt here.
import math
import os
import random

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "menagerie_tigers_flow_numbers.txt")

# ---------------------------------------------------------------- the place (RoyalMenagerieTimes)
CZ, RAIL, FOOT, HILL_R, HILL_Y = 54.0, 25.5, 34.0, 47.5, 4.4
LANE_R, ROUND = (RAIL + FOOT) / 2.0, 3.0
B0, B1, GATE_B = 206.0, 262.0, 265.0
LINE_B = (216.0, 224.8, 233.6, 242.4, 251.2, 260.0)
BEND = (0.0, 0.0, 0.0, 0.0, 20.0, 30.0)
ORDER = (0, 3, 1, 4, 2, 5)
TIG_L, TIG_W = 4.2, 1.35
TOP = HILL_R + TIG_L / 2 - .3
REACH_W, REACH_L = TIG_W / 2 + .15, TIG_L / 2 + .15       # the knock's box (MeatLineTiger.FixedUpdate)
BOARD_X0 = -16.8

# ---------------------------------------------------------------- the pawn (menagerie_layout.py)
RUN, SPRINT, PAWN_R, DOWN = 2.5, 3.6, .35, 1.2
KNOCK = DOWN + 1.6                 # s a bowled-over pawn loses (the C#: down 1.6 s, then rolling and getting up)
TIMING_ERR = .3
DT = .04
WINDOW = 600.0                     # s of the zoo's clock the rounds start in


def ease(x):
    x = max(0.0, min(1.0, x))
    return x * x * (3 - 2 * x)


def pt(b, r):
    a = math.radians(b)
    return math.sin(a) * r, CZ + math.cos(a) * r


def polar(x, z):
    return math.degrees(math.atan2(x, z - CZ)) % 360.0, math.hypot(x, z - CZ)


def yaw_of(dx, dz):
    return math.degrees(math.atan2(dx, dz))


def profile(r):
    slope = HILL_Y / (HILL_R - FOOT - ROUND)
    x, run = r - FOOT, HILL_R - FOOT
    if x <= 0:
        return 0.0
    if x >= run:
        return HILL_Y
    if x < ROUND:
        return slope * x * x / (2 * ROUND)
    if x > run - ROUND:
        return HILL_Y - slope * (run - x) ** 2 / (2 * ROUND)
    return slope * (x - ROUND / 2)


def thash(k, turn, salt):
    m = (1 << 64) - 1
    h = ((turn & m) * 0x9E3779B97F4A7C15 + (k + 1) * 0xBF58476D1CE4E5B9 + (salt + 1) * 0x94D049BB133111EB) & m
    h ^= h >> 30
    h = h * 0xBF58476D1CE4E5B9 & m
    h ^= h >> 27
    h = h * 0x94D049BB133111EB & m
    h ^= h >> 31
    return (h >> 40) / 16777216.0


class Table:
    """Even radii from TOP down to RAIL, the ground track's metres from the top (flat, as LineDistance)."""

    def __init__(self, k):
        n = 800
        self.rs = [TOP + (RAIL - TOP) * i / n for i in range(n + 1)]
        self.d = [0.0]
        last = pt(self.bearing(k, TOP), TOP)
        for r in self.rs[1:]:
            p = pt(self.bearing(k, r), r)
            self.d.append(self.d[-1] + math.hypot(p[0] - last[0], p[1] - last[1]))
            last = p

    @staticmethod
    def bearing(k, r):
        return LINE_B[k] + BEND[k] * ease((r - FOOT) / (TOP - FOOT))

    def dist(self, r):
        f = max(0.0, min(1.0, (TOP - r) / (TOP - RAIL))) * 800
        i = min(int(f), 799)
        return self.d[i] + (self.d[i + 1] - self.d[i]) * (f - i)

    def radius(self, d):
        return find(self.d, self.rs, d)


def find(xs, ys, x):
    """ys at x along rising xs."""
    if x <= xs[0]:
        return ys[0]
    if x >= xs[-1]:
        return ys[-1]
    lo, hi = 0, len(xs) - 1
    while hi - lo > 1:
        mid = (lo + hi) // 2
        if xs[mid] <= x:
            lo = mid
        else:
            hi = mid
    return ys[lo] + (ys[hi] - ys[lo]) * (x - xs[lo]) / max(1e-9, xs[hi] - xs[lo])


TABLES = [Table(k) for k in range(6)]


# A state: (x, z, yaw deg, stage, knocks, half: 0 down 1 up, s since the half's tell began). Stage: "top", "down", "catch",
# "eat", "turn", "up". `solid lying`: catch, eat, turn.
class Now:
    """12-22 after the user's look (RoyalMenagerieTimes.Tiger as it is)."""
    name = "now"
    WIGGLE, V_DOWN, CATCH, EAT, TURN, V_UP, V_BANK, CATCH_TOP, EAT_TOP = 1.2, 9.0, .45, 1.6, 1.0, 8.5, 7.5, .4, 1.4
    V_FROM, ACC_DOWN, ACC_UP, BRK_DOWN, BRK_UP = 3.0, 18.0, 12.0, 12.0, 10.0
    V_CATCH, SLIDE, V_CATCH_TOP, SLIDE_TOP = 4.5, .9, 3.0, .45
    TURN_FROM, TURN_FOR, BEAT = .25, .6, .3
    SWAY_MIN, SWAY_MOST, SWAY_BENT, EASY = .25, .9, .7, .7
    STOP = RAIL + 1.15 + 1.85
    LIE_R = STOP + TIG_L / 2        # how far out from the middle its lying body reaches

    def __init__(self):
        self.down_t, self.up_t = [], []
        for k in range(6):
            for up, keep in ((False, self.down_t), (True, self.up_t)):
                tb = TABLES[k]
                stop = tb.dist(self.STOP)
                length = stop - tb.dist(TOP - self.SLIDE_TOP) if up else tb.dist(self.STOP + self.SLIDE)
                t, n = [0.0], 300
                for i in range(n):
                    d = (i + .5) * length / n
                    off = math.sqrt(self.V_FROM ** 2 + 2 * (self.ACC_UP if up else self.ACC_DOWN) * d)
                    end = self.V_CATCH_TOP if up else self.V_CATCH
                    brake = math.sqrt(end * end + 2 * (self.BRK_UP if up else self.BRK_DOWN) * max(0.0, length - d))
                    own = self.V_DOWN
                    if up:
                        own = self.V_UP + (self.V_BANK - self.V_UP) * ease((tb.radius(stop - d) - (FOOT - .75)) / 1.5)
                    t.append(t[-1] + length / n / min(own, off, brake))
                keep.append(t)
        self.cycle = [self.WIGGLE + self.down_t[k][-1] + self.CATCH + self.EAT + self.TURN + self.up_t[k][-1]
                      + self.CATCH_TOP + self.EAT_TOP for k in range(6)]
        self.off = [ORDER.index(k) * self.cycle[k] / 6 for k in range(6)]

    def sway(self, k, turn, up, r):
        lo = self.STOP if up else self.STOP + self.SLIDE
        hi = TOP - self.SLIDE_TOP if up else TOP
        x = max(0.0, min(1.0, (r - lo) / (hi - lo)))
        s, salt = math.sin(math.pi * x), 2 if up else 1
        most = self.SWAY_MIN + (self.SWAY_MOST - self.SWAY_MIN) * thash(k, turn, salt)
        most *= -1 if thash(k, turn, salt + 10) < .5 else 1
        if BEND[k]:
            most *= self.SWAY_BENT
        return most * (s * s if thash(k, turn, salt + 20) < .5 else 1.3 * math.sin(2 * math.pi * x) * s)

    def line(self, k, r):
        x = max(0.0, min(1.0, (r - FOOT) / (TOP - FOOT)))
        soft = x * x * x * (x * (6 * x - 15) + 10)
        return pt(LINE_B[k] + BEND[k] * (ease(x) + (soft - ease(x)) * self.EASY), r)

    def at(self, k, r, side):
        x, z = self.line(k, r)
        if side:
            a, b = self.line(k, r - .05), self.line(k, r + .05)
            y = math.radians(yaw_of(a[0] - b[0], a[1] - b[1]) + 90)
            x, z = x + math.sin(y) * side, z + math.cos(y) * side
        return x, z

    def turn(self, k, n):
        """Turn n of tiger k: its states every DT from the turn's start."""
        tracks = {}
        for up in (False, True):
            r0, r1 = (self.STOP, TOP - self.SLIDE_TOP) if up else (TOP, self.STOP + self.SLIDE)
            rs, ds, last = [], [], None
            for i in range(121):
                r = r0 + (r1 - r0) * i / 120
                p = self.at(k, r, self.sway(k, n, up, r))
                p = (p[0], p[1], profile(polar(*p)[1]))
                rs.append(r)
                ds.append(0.0 if last is None else ds[-1] + math.dist(p, last))
                last = p
            tracks[up] = (ds, rs)
        beat = (thash(k, n, 0) * 2 - 1) * self.BEAT
        wiggle, eat = self.WIGGLE + beat, self.EAT - beat
        yin = LINE_B[k] + 180.0
        down, up_t = self.down_t[k], self.up_t[k]
        even = [i / 300 for i in range(301)]
        out = []
        for i in range(int(self.cycle[k] / DT) + 2):
            u = min(i * DT, self.cycle[k] - 1e-6)
            told = u
            if u < wiggle:
                out.append((*self.at(k, TOP, 0), 0.0, "top", False, 0, told))
                continue
            u -= wiggle
            for up, times, stage in ((False, down, "down"),):
                if u < times[-1]:
                    ds, rs = tracks[up]
                    r = find(ds, rs, find(times, even, u) * ds[-1])
                    out.append((*self.pose(k, n, up, r), stage, True, 0, told))
                    break
            else:
                u -= down[-1]
                if u < self.CATCH:
                    s = self.V_CATCH * u - self.V_CATCH ** 2 / (4 * self.SLIDE) * u * u if u < 2 * self.SLIDE / self.V_CATCH else self.SLIDE
                    out.append((*self.at(k, self.STOP + self.SLIDE - s, 0), yin, "catch", True, 0, told))
                    continue
                u -= self.CATCH
                if u < eat:
                    out.append((*self.at(k, self.STOP, 0), yin, "eat", False, 0, told))
                    continue
                u -= eat
                told = u
                if u < self.TURN:
                    f = ease((u - self.TURN_FROM) / self.TURN_FOR)
                    out.append((*self.at(k, self.STOP, 0), yin + 180 * f, "turn",
                                self.TURN_FROM <= u <= self.TURN_FROM + self.TURN_FOR, 1, told))
                    continue
                u -= self.TURN
                if u < up_t[-1]:
                    ds, rs = tracks[True]
                    r = find(ds, rs, find(up_t, even, u) * ds[-1])
                    out.append((*self.pose(k, n, True, r), "up", True, 1, told))
                    continue
                out.append((*self.at(k, TOP, 0), 0.0, "top", False, 1, told))
        return out

    def pose(self, k, n, up, r):
        x, z = self.at(k, r, self.sway(k, n, up, r))
        a, b = self.at(k, r - .1, self.sway(k, n, up, r - .1)), self.at(k, r + .1, self.sway(k, n, up, r + .1))
        d = (b[0] - a[0], b[1] - a[1]) if up else (a[0] - b[0], a[1] - b[1])
        return x, z, yaw_of(*d)


class Before(Now):
    """12-22 before the user's look: on its line, a skid round to lie beside it along the rail, 0.4 s up again."""
    name = "before"
    WIGGLE, V_DOWN, SKID, EAT, RISE, V_UP, V_BANK, EAT_TOP = 1.0, 8.0, .3, 1.6, .4, 6.5, 4.5, 1.4
    STOP, PIN, ASIDE = RAIL + TIG_L / 2 + .1, RAIL + TIG_W / 2 + .05, 1.95
    LIE_R = PIN + TIG_W / 2

    def __init__(self):
        self.run_down = [TABLES[k].dist(self.STOP) / self.V_DOWN for k in range(6)]
        self.run_up = [(FOOT - self.STOP) / self.V_UP + TABLES[k].dist(FOOT) / self.V_BANK for k in range(6)]
        self.cycle = [self.WIGGLE + self.run_down[k] + self.SKID + self.EAT + self.RISE + self.run_up[k] + self.EAT_TOP for k in range(6)]
        self.off = [ORDER.index(k) * self.cycle[k] / 6 for k in range(6)]

    def on(self, k, r, side):
        x, z = pt(Table.bearing(k, r), r)
        y = math.radians(LINE_B[k] + 90.0)       # YawUp: along the rail toward the greater bearings
        return x + math.sin(y) * side, z + math.cos(y) * side

    def heading(self, k, r, up):
        a, b = pt(Table.bearing(k, r - .05), r - .05), pt(Table.bearing(k, r + .05), r + .05)
        return yaw_of(b[0] - a[0], b[1] - a[1]) if up else yaw_of(a[0] - b[0], a[1] - b[1])

    def turn(self, k, n):
        tb, out = TABLES[k], []
        for i in range(int(self.cycle[k] / DT) + 2):
            u = min(i * DT, self.cycle[k] - 1e-6)
            told = u
            if u < self.WIGGLE:
                out.append((*self.on(k, TOP, 0), 0.0, "top", False, 0, told))
                continue
            u -= self.WIGGLE
            if u < self.run_down[k]:
                r = tb.radius(tb.dist(self.STOP) * u / self.run_down[k])
                out.append((*self.on(k, r, 0), self.heading(k, r, False), "down", True, 0, told))
                continue
            u -= self.run_down[k]
            if u < self.SKID:
                f = ease(u / self.SKID)
                out.append((*self.on(k, self.STOP + (self.PIN - self.STOP) * f, -self.ASIDE * f), LINE_B[k] + 180 - 90 * f, "catch", True, 0, told))
                continue
            u -= self.SKID
            if u < self.EAT:
                out.append((*self.on(k, self.PIN, -self.ASIDE), LINE_B[k] + 90, "eat", False, 0, told))
                continue
            u -= self.EAT
            told = u
            if u < self.RISE:
                f = ease(u / self.RISE)
                out.append((*self.on(k, self.PIN + (self.STOP - self.PIN) * f, -self.ASIDE * (1 - f)), LINE_B[k] + 90 - 90 * f, "turn", True, 1, told))
                continue
            u -= self.RISE
            if u < self.run_up[k]:
                lane = (FOOT - self.STOP) / self.V_UP
                r = self.STOP + u * self.V_UP if u < lane else tb.radius(max(0.0, tb.dist(FOOT) - (u - lane) * self.V_BANK))
                out.append((*self.on(k, r, 0), self.heading(k, r, True), "up", True, 1, told))
                continue
            out.append((*self.on(k, TOP, 0), 0.0, "top", False, 1, told))
        return out


class Zoo:
    def __init__(self, device):
        self.dev, self.turns = device, {}

    def state(self, k, t):
        since = t - self.dev.off[k]
        n = math.floor(since / self.dev.cycle[k])
        key = (k, n)
        if key not in self.turns:
            self.turns[key] = self.dev.turn(k, n)
        return self.turns[key][int((since - n * self.dev.cycle[k]) / DT)], n


def meets(s, x, z, half_w, half_l, r=PAWN_R):
    """A pawn's circle and a tiger's box (from above)."""
    dx, dz = x - s[0], z - s[1]
    if dx * dx + dz * dz > (half_l + half_w + r) ** 2:
        return False
    a = math.radians(s[2])
    ahead, side = dx * math.sin(a) + dz * math.cos(a), dx * math.cos(a) - dz * math.sin(a)
    ox, oz = max(0.0, abs(side) - half_w), max(0.0, abs(ahead) - half_l)
    return ox * ox + oz * oz < r * r


NEAR_LANE = 2.6    # deg either side of a line a run can meet a pawn in (its reach, its sway)


class Pawn:
    def __init__(self, k, rng, start, dev):
        self.k, self.rng, self.start = k, rng, start
        self.side = rng.uniform(-1.2, 1.2)
        self.b, self.r = B0, LANE_R + self.side
        self.care = rng.uniform(.6, 1.6)         # how often it misses a tell, over the usual
        self.room = rng.uniform(.25, .8)         # how far from a lying tiger's rump it passes
        self.dev = dev
        self.told, self.hit_by = {}, set()       # (line, turn, half): True noticed, False missed
        self.busy_until, self.ready_at, self.next_look = -1.0, -1.0, 0.0
        self.does = "run"
        self.entered = self.left = None
        self.lost = self.waited = 0.0
        self.hits = []

    def aim_r(self, t, zoo):
        """Where in the lane it wants to be: its own side, or out past the rump of a tiger lying ahead as it gets there."""
        want = LANE_R + self.side
        for k in range(6):
            ds = math.radians(LINE_B[k] - self.b) * self.r
            if -1.4 < ds < 4.5:
                s, _ = zoo.state(k, t + max(0.0, ds) / RUN)
                now, _ = zoo.state(k, t)
                if s[3] in ("catch", "eat", "turn") or now[3] in ("catch", "eat", "turn"):
                    want = max(want, self.dev.LIE_R + PAWN_R + self.room)
        return min(want, FOOT - .3)

    def ahead(self, t, zoo, v):
        """The first run going to meet it if it runs on at v: (s from now, line, turn, half), with a little to spare."""
        k0 = [k for k in range(6) if -NEAR_LANE - 1 < LINE_B[k] - self.b < 13.0]
        if not k0:
            return None
        want, tau, r, b = self.aim_r(t, zoo), 0.0, self.r, self.b
        while tau < 2.4:
            x, z = pt(b, r)
            for k in k0:
                if abs(LINE_B[k] - b) < 6:
                    s, n = zoo.state(k, t + tau)
                    if s[4] and s[6] >= tau and (k, n, s[5]) not in self.hit_by and meets(s, x, z, REACH_W + .15, REACH_L + .3):
                        return tau, k, n, s[5]
            tau += .08
            step = max(-1.4 * .08, min(1.4 * .08, want - r))
            r += step
            b += math.degrees(math.sqrt(max(0.0, (v * .08) ** 2 - step * step)) / r)
        return None

    def step(self, t, zoo, pawns):
        if t < self.start or self.left is not None:
            return
        if self.entered is None:
            self.entered = t
        # bowled over? (MeatLineTiger.FixedUpdate: once a run)
        x, z = pt(self.b, self.r)
        for k in range(6):
            if abs(LINE_B[k] - self.b) > 9:
                continue
            s, n = zoo.state(k, t)
            key = (k, n, s[5])
            if s[4] and key not in self.hit_by and meets(s, x, z, REACH_W, REACH_L):
                self.hit_by.add(key)
                self.hits.append((k, s[3]))
                self.lost += max(0.0, t + KNOCK - max(t, self.busy_until))
                self.busy_until = t + KNOCK
                a = math.radians(s[2])
                dx, dz, far = math.sin(a), math.cos(a), 2.4
                if s[3] == "turn" and self.dev.name == "now":
                    m = math.hypot(x - s[0], z - s[1]) or 1.0
                    dx, dz, far = (x - s[0]) / m, (z - s[1]) / m, 1.6
                self.b, self.r = polar(x + dx * far, z + dz * far)
                self.r = max(RAIL + PAWN_R, min(FOOT + .5, self.r))
                self.does, self.next_look = "run", 0.0
                break
        if t < self.busy_until:
            return
        if t >= self.next_look:
            self.next_look = t + .12
            meet = self.ahead(t, zoo, RUN)
            self.does = "run"
            if meet is not None:
                lead, k, n, half = meet
                key = (k, n, half)
                if key not in self.told:
                    miss = min(.9, self.care * TIMING_ERR / (TIMING_ERR + max(0.0, lead - .25)))
                    self.told[key] = self.rng.random() >= miss
                    self.ready_at = t + self.rng.uniform(.2, .4)
                if self.told[key] and t >= self.ready_at:
                    inside = abs(math.radians(LINE_B[k] - self.b) * self.r) < REACH_W + PAWN_R + .1
                    self.does = "sprint" if self.ahead(t, zoo, SPRINT) is None or inside else "wait"
        speed = {"run": RUN, "sprint": SPRINT, "wait": 0.0}[self.does]
        if self.does == "wait":
            self.waited += DT
            return
        for o in pawns:
            if o is not self and o.entered is not None and o.left is None and 0 < math.radians(o.b - self.b) * self.r < .8 and abs(o.r - self.r) < .6:
                speed *= .75
                break
        want = self.aim_r(t, zoo)
        step = max(-1.6 * DT, min(1.6 * DT, want - self.r))
        self.r += step
        b = self.b + math.degrees(math.sqrt(max(0.0, (speed * DT) ** 2 - step * step)) / self.r)
        x, z = pt(b, self.r)
        for k in range(6):                      # a tiger's body is in the way: slide out along it
            if abs(LINE_B[k] - b) < 9:
                s, _ = zoo.state(k, t)
                if s[3] in ("catch", "eat", "turn") and meets(s, x, z, TIG_W / 2, TIG_L / 2):
                    self.r = min(FOOT + .5, self.r + 2.0 * DT)
                    return
        self.b = b
        if self.b >= B1:
            self.left = t


class Nobody(Now):
    """No tigers: the lane run plain, for the base."""
    name = "none"
    LIE_R = 0.0

    def turn(self, k, n):
        return [(*pt(LINE_B[k], TOP), 0.0, "top", False, 0, 0.0)] * (int(self.cycle[k] / DT) + 2)


def mean(a):
    a = list(a)
    return sum(a) / max(1, len(a))


def pct(a, q):
    a = sorted(a)
    return a[min(len(a) - 1, int(q * len(a)))]


def flow(zoo, n, spread, rounds, seed=1121):
    rng = random.Random(seed)
    all_, first, last, gap_in, gap_out, kept = [], [], [], [], [], 0
    lead_out = []
    for _ in range(rounds):
        t0 = rng.uniform(0.0, WINDOW)
        seeds = [rng.random() for _ in range(n)]
        starts = sorted(t0 + rng.uniform(0.0, spread) for _ in range(n))
        pawns = [Pawn(i, random.Random(seeds[i]), starts[i], zoo.dev) for i in range(n)]
        t = math.floor(t0 / DT) * DT
        while any(p.left is None for p in pawns) and t < t0 + 120:
            for p in pawns:
                p.step(t, zoo, pawns)
            t += DT
        done = [p for p in pawns if p.left is not None]
        all_ += done
        order = sorted(done, key=lambda p: p.entered)
        first.append(order[0])
        last.append(order[-1])
        gap_in.append(order[-1].entered - order[0].entered)
        gap_out.append(max(p.left for p in done) - min(p.left for p in done))
        lead_out.append(1 if min(done, key=lambda p: p.left) is order[0] else 0)
    took = lambda ps: [p.left - p.entered for p in ps]
    hits = [h for p in all_ for h in p.hits]
    return {
        "runs": len(all_), "unfinished": rounds * n - len(all_),
        "time s": mean(took(all_)), "9 in 10 within s": pct(took(all_), .9),
        "first in: time s": mean(took(first)), "last in: time s": mean(took(last)),
        "hit %": 100 * mean(1 if p.hits else 0 for p in all_), "hit twice %": 100 * mean(1 if len(p.hits) > 1 else 0 for p in all_),
        "hits a run": mean(len(p.hits) for p in all_),
        "first in: hit %": 100 * mean(1 if p.hits else 0 for p in first), "last in: hit %": 100 * mean(1 if p.hits else 0 for p in last),
        "lost s (all)": mean(p.lost for p in all_), "lost s (those hit)": mean(p.lost for p in all_ if p.hits),
        "stood waiting s": mean(p.waited for p in all_),
        "first in: lost + waited s": mean(p.lost + p.waited for p in first), "last in: lost + waited s": mean(p.lost + p.waited for p in last),
        "spread in s": mean(gap_in), "spread out s": mean(gap_out),
        "rounds the spread shrank %": 100 * mean(1 if o < i else 0 for i, o in zip(gap_in, gap_out)),
        "first in is first out %": 100 * mean(lead_out),
        "hits by stage %": {s: round(100 * sum(1 for h in hits if h[1] == s) / max(1, len(hits))) for s in ("down", "catch", "turn", "up")},
    }


def corners(s):
    a = math.radians(s[2])
    f, g = (math.sin(a), math.cos(a)), (math.cos(a), -math.sin(a))
    for i in range(9):
        for e in (-1, 1):
            q = (i / 4 - 1) * TIG_L / 2
            yield s[0] + f[0] * q + g[0] * e * TIG_W / 2, s[1] + f[1] * q + g[1] * e * TIG_W / 2


def ways(zoo, seconds=WINDOW):
    """The widest free way past each tiger, rail to bank foot (its solid box; m), over the clock."""
    past = {"catch": 99.0, "eat": 99.0, "turn": 99.0, "down": 99.0, "up": 99.0}
    under = {2.0: 0, 2.5: 0, 3.5: 0}
    lying_n, pair, close = [0] * 7, 0, 0
    run_len, tight_len, longest, tightest, pair_len, pair_most = [0.0] * 6, [0.0] * 6, 0.0, 0.0, 0.0, 0.0
    lie_len, lie_now, two_min = [], [0.0] * 6, 99.0
    n = int(seconds / DT)
    for i in range(n):
        t = i * DT
        lies, boxes = [], []
        for k in range(6):
            s, _ = zoo.state(k, t)
            boxes.append(s)
            lies.append(s[3] in ("catch", "eat", "turn"))
            gap = FOOT - RAIL
            if s[3] != "top" and math.hypot(s[0], s[1] - CZ) < FOOT + 2.4:
                rs = [polar(x, z)[1] for x, z in corners(s)]
                if min(rs) < FOOT:
                    gap = max(min(rs) - RAIL, FOOT - max(rs))
                    past[s[3]] = min(past[s[3]], gap)
            for w in under:
                under[w] += gap < w
            run_len[k] = run_len[k] + DT if gap < 3.5 else 0.0
            tight_len[k] = tight_len[k] + DT if gap < 3.0 else 0.0
            longest, tightest = max(longest, run_len[k]), max(tightest, tight_len[k])
            if lies[k]:
                lie_now[k] += DT
            elif lie_now[k]:
                lie_len.append(lie_now[k])
                lie_now[k] = 0.0
        lying_n[sum(lies)] += 1
        two = [k for k in range(5) if lies[k] and lies[k + 1]]
        pair += bool(two)
        pair_len = pair_len + DT if two else 0.0
        pair_most = max(pair_most, pair_len)
        near = 99.0
        for k in two:                          # between two neighbours: their boxes' nearest points
            a, b = list(corners(boxes[k])), list(corners(boxes[k + 1]))
            near = min(near, min(math.dist(p, q) for p in a for q in b))
        two_min = min(two_min, near)
        close += near < .5
    return {
        "narrowest way past one slowing to bite m": past["catch"], "past one eating m": past["eat"],
        "past one turning round / getting up m": past["turn"],
        "as one runs down through m": past["down"], "as one runs up through m": past["up"],
        "a tiger is at the rail, s a turn": mean(lie_len),
        "a line under 2.0 m, % of the time": 100 * under[2.0] / n / 6, "under 2.5 m %": 100 * under[2.5] / n / 6,
        "under 3.5 m %": 100 * under[3.5] / n / 6,
        "longest a line stays under 3.0 m s": tightest, "longest under 3.5 m s": longest,
        "two neighbours at the rail at once, %": 100 * pair / n, "longest so s": pair_most,
        "nearest two such neighbours come m": two_min, "nearer than 0.5 m, % of the time": 100 * close / n,
        "how many are there at once (0 .. 6), %": [round(100 * q / n, 1) for q in lying_n],
    }


def fmt(d):
    out = []
    for k, v in d.items():
        out.append("  %-46s %s" % (k, "%.2f" % v if isinstance(v, float) else v))
    return "\n".join(out)


def length(ps):
    return sum(math.dist(a, b) for a, b in zip(ps, ps[1:]))


def main():
    lines = ["R1121 1 tigers: the lane before and after the user's look (12-22; flow model, guessed pawns, nobody ran it)", ""]
    zoos = [Zoo(Before()), Zoo(Now())]
    for z in zoos:
        d = z.dev
        lines.append("%-6s: a turn %.2f s (bent lines %.2f, %.2f), stops with its middle at %.2f m, lying reaches %.2f m (rail 25.5, carpet 29.75, bank foot 34)"
                     % (d.name, d.cycle[0], d.cycle[4], d.cycle[5], d.STOP, d.LIE_R))
    # the way (RoyalMenagerieBuilder.Course Way): the lane from its start to the paddock's west gate
    b, way = B0, []
    while b <= B1 + .01:
        way.append(pt(b, LANE_R))
        b += 8.0
    lane = length(way)
    tail = length([way[-1], pt(GATE_B, RAIL), (-20.5, CZ), (BOARD_X0, CZ)])
    lines.append("the way: lane %.1f m, on to the west gate %.1f m; pawns run %.1f, sprint %.1f m/s, bowled over %.1f s"
                 % (lane, tail, RUN, SPRINT, KNOCK))
    lines.append("")
    base = flow(Zoo(Nobody()), 6, 4.0, 60)["time s"]
    lines.append("no tigers, 6 pawns: the lane in %.2f s" % base)
    lines.append("")
    for n, spread, rounds in ((1, 0.0, 200), (6, 4.0, 200), (12, 6.0, 60)):
        rows = [flow(z, n, spread, rounds) for z in zoos]
        lines.append("%d pawn%s (in over %.0f s, %d rounds)%36s%16s" % (n, "" if n == 1 else "s", spread, rounds, "before", "now"))
        for key in rows[0]:
            vals = [("%.2f" % r[key]) if isinstance(r[key], float) else " ".join("%s %d" % q for q in r[key].items()) if isinstance(r[key], dict) else str(r[key]) for r in rows]
            lines.append("  %-34s %32s %32s" % (key, *vals))
        if n > 1:
            for z, r in zip(zoos, rows):
                move = (lane + tail) / RUN
                wait = r["time s"] - base - r["lost s (all)"]
                lines.append("  budget row 1, %s: %.0f m, move %.1f, wait and going round %.1f, lost %.1f, read 0.5: %.1f s"
                             % (z.dev.name, lane + tail, move, wait, r["lost s (all)"], move + wait + r["lost s (all)"] + .5))
        lines.append("")
    for z in zoos:
        lines.append("the way the tigers leave, %s (%.0f s of the clock; solid boxes, rail to bank foot 8.5 m)" % (z.dev.name, WINDOW))
        lines.append(fmt(ways(z)))
        lines.append("")
    text = "\n".join(lines)
    with open(OUT, "w", encoding="utf-8", newline="\n") as f:
        f.write(text + "\n")
    print(text)


if __name__ == "__main__":
    main()

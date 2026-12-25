"""Ways laid by a course's own measures, for places where a record has nothing to teach but one moment of a clock.

ways(key) gives them as lists of looks 0.05 s apart: (x, y, z of the hips in cm, kind, keys, how fast it goes there in m/s, how long
one can stand there in 0.01 s; on a part that moves also its name and type, and where its own frame's middle is as the look has it).
build_routes.py puts them in beside people's and the bots' own.

  mid_2-6   The portrait gallery's skylight walk: 21 slats, of which a band of four lies flat and travels west at two metres a second,
            a new one every six seconds. Whoever goes at its pace is on it all the way over; the one record of a crossing went by
            jumps from the band's tail to its front and was open for a blink once in six seconds (12-24: twelve bots stood at the
            walk's east end for good).
            Its portrait rooms: five partitions with two portraits each, a door and a chute, which is which another every match. A
            way from each to each; which one is the door the bots find out (RouteCourse.Portraits.cs).
  early_1-4 The stables' tack wall: three columns of five straps, one lifted away every 1.75 s for four seconds in an order that
            comes round every 26.25 s. Straight up its middle one gets for three seconds of that; going round what is away, or
            waiting under it, for twenty. The quickest way for every moment, and of those the few that serve most of them
            (RoutePilot.Climbs.cs climbs them by the clock).
  late_3-5  The cabinet's intake belt: it feeds north at 1.3 m/s up to the abacus, under two rollers that throw back whoever comes
            on his feet, and under a punch. The records there are all tries: a dive, a stand, a throw back. Three steps in five
            lanes: from the floor before it on to the belt and under the first roller, under the second, under the punch.
            Its number board: eight flaps that swing out one after another once in nine seconds, a stair for as long as one runs
            up it. The records go up it from one moment only, and a bot at a time; a whole climb at the flaps' own pace is open
            to whoever steps on in the first two seconds, three bots to a round.
"""
import math

GROUND, MOVER, AIR, DIVE, UP, CLIMB, LOOSE = range(7)
K_SPRINT, K_GRAB, K_JUMP, K_DIVE = 1, 2, 4, 8
STEP = .05                                         # s between two looks
STAND = 25.6                                       # cm the hips stand over the floor


def line(points, y, speed, side=0., shut=None):
    """Along a line of points (x, z), `side` cm to its left; between the two points `shut` one cannot stand."""
    legs, along, marks = [], 0., [0.]
    for (x0, z0), (x1, z1) in zip(points, points[1:]):
        d = math.hypot(x1 - x0, z1 - z0)
        legs.append((along, x0, z0, (x1 - x0) / d, (z1 - z0) / d))
        along += d
        marks.append(along)
    n = max(1, round(along / (speed * 100 * STEP)))
    out = []
    for i in range(n + 1):
        s = along * i / n
        a, x0, z0, ux, uz = [q for q in legs if q[0] <= s][-1]
        clear = 0 if shut and marks[shut[0]] - 20 <= s <= marks[shut[1]] + 20 else 320
        out.append((x0 + ux * (s - a) - uz * side, y, z0 + uz * (s - a) + ux * side, GROUND, K_SPRINT if speed > 2.5 else 0, speed, clear))
    return out


# ------------------------------------------------------------------ the portrait gallery

def gallery():
    y = 1850 + STAND
    out = [line([(1090, 12773), (1000, 12800), (-1000, 13400), (-1085, 13426)], y, 2.05, side, (1, 2)) for side in (-140, -50, 50, 140)]
    out.append(line([(-1085, 13426), (-1105, 13560), (-1100, 13880), (-960, 13960)], y, 3.5))
    before = [(-960, 13960)]
    for z, doors in ((14300, (-300, 0)), (14650, (0, 300)), (15000, (-300, 0)), (15350, (0, 300)), (15700, (-150, 150))):
        # (square to the canvas, and on into the next room behind it)
        out += [line([p, (x, z - 55), (x, z + 160)], y, 3.5) for p in before for x in doors]
        before = [(x, z + 160) for x in doors]
    out += [line([(x, z), (x * .5, 15950)], y, 3.5, side) for x, z in before for side in (-60, 60)]
    return out


# ------------------------------------------------------------------ the stables' tack wall (KnightStablesTimes)

ORDER = (1, 4, 0, 2, 2, 0, 1, 1, 0, 4, 2, 3, 1, 2, 0, 0, 2, 4, 1, 0, 0, 3, 2, 1, 1, 3, 0, 1, 2, 2)      # (column, row) pairs
HOOK, GONE, TURN = .7, 4., 1.75
ROUND = TURN * 15
ROW, PITCH = .9, 4 / 3                              # m
FOOT, WALL_Z, WALL_X = 7., 8162, 3300 + 400 / 6     # the catwalk (m); the hips on the wall and its west column's middle (cm)
DT = .1                                             # s between two steps of the search
CLIMB_V, SIDE_V = 1.1, .8                           # m/s: a tenth less than the hands do, for whoever comes a little late
EARLY = .2                                          # s before and after a moment that have to be good as well


def tack():
    turn = {(ORDER[2 * n], ORDER[2 * n + 1]): n for n in range(15)}
    steps = round(ROUND / DT)

    def away(c, r, t):
        u = (t - turn[c, r] * TURN) % ROUND
        return HOOK <= u < HOOK + GONE
    # what a strap does round a moment: 0 it hangs, 1 it is away, 2 it is lifted
    state = {(c, r, k): (2 if away(c, r, k * DT + EARLY) and not away(c, r, k * DT - EARLY) else 1 if away(c, r, k * DT - EARLY) or away(c, r, k * DT + EARLY) else 0)
             for c in range(3) for r in range(5) for k in range(steps)}
    known = {}

    def off(i, j, k):
        """no hold for a body `i` steps along and `j` up at a moment (WayDangers.Stables.cs TackDanger)"""
        k %= steps
        if (i, j, k) not in known:
            x, up = i * SIDE_V * DT, j * CLIMB_V * DT
            bad = False
            for c in range(3):
                dx = abs(x - c * PITCH)
                for r in range(5):
                    dy, s = abs(up - ROW * r), state[c, r, k]
                    bad = bad or s == 2 and dx < .9 and dy < 1.05 or s == 1 and dx < .75 and dy < (ROW - .14) / 2 + .45
            # (between two columns there is a hold only while both straps beside it hang)
            c, part = divmod(x / PITCH, 1)
            if c < 2 and .35 < part < .65:
                bad = bad or any(abs(up + .5 - ROW * r - .45) < .6 and (state[int(c), r, k] or state[int(c) + 1, r, k]) for r in range(5))
            known[i, j, k] = bad
        return known[i, j, k]
    wide, high = int(2 * PITCH / (SIDE_V * DT)) + 1, int(4.1 / (CLIMB_V * DT)) + 1

    def quickest(i0, k0):
        if off(i0, 0, k0):
            return None
        layers = [{(i0, 0): None}]
        for n in range(1, 80):
            new = {}
            for i, j in layers[-1]:
                for q in ((i, j + 1), (i + 1, j), (i - 1, j), (i, j)):
                    if q in new or not 0 <= q[0] < wide:
                        continue
                    if q[1] >= high:
                        way = [q, (i, j)]
                        for m in range(n - 1, 0, -1):
                            way.append(layers[m][way[-1]])
                        return way[::-1]
                    if not off(q[0], q[1], k0 + n):
                        new[q] = (i, j)
            if not new:
                return None
            layers.append(new)
        return None
    out = []
    for foot in (3500, 3460, 3540):
        i0 = round((foot - WALL_X) / 100 / (SIDE_V * DT))
        ways = {k: w for k in range(steps) for w in (quickest(i0, k),) if w}
        good = {k: {j for j in range(steps) if not any(off(i, h, j + n) for n, (i, h) in enumerate(w[:-1]))} for k, w in ways.items()}
        left = set(ways)
        while left:
            k = max(good, key=lambda k: len(good[k] & left) * (1 if len(ways[k]) < 65 else .6))
            if len(good[k] & left) < 4:
                break
            left -= good[k]
            out.append(climb(foot, ways[k]))
    return out


def climb(foot, way):
    """Up to the wall's foot, along a way over it, and over its lip as people do."""
    y = FOOT * 100 + STAND
    rows = [(foot, y, 8110 + 9 * i, GROUND, K_GRAB, 1.5, 300) for i in range(5)]
    at = [(WALL_X + i * SIDE_V * DT * 100, y + 2 + j * CLIMB_V * DT * 100) for i, j in way]
    for (x0, y0), (x1, y1) in zip(at, at[1:]):
        rows += [(x0, y0, WALL_Z, CLIMB, K_GRAB, 0, -1), ((x0 + x1) / 2, (y0 + y1) / 2, WALL_Z, CLIMB, K_GRAB, 0, -1)]
    x, top = at[-1]
    for i in range(1, 7):
        rows.append((x, top + (1184 - top) * i / 6, WALL_Z, CLIMB, K_GRAB, 0, -1))
    rows += [(x, 1185, 8175, CLIMB, K_GRAB, 0, -1), (x, 1183, 8195, CLIMB, K_GRAB, 0, -1), (x, 1180, 8212, CLIMB, K_GRAB, 0, -1)]
    rows += [(x, 1150 + STAND, 8228 + 6 * i, GROUND, 0, 1.2, 300) for i in range(3)]
    return rows


# ------------------------------------------------------------------ the king's cabinet (KingsCabinetHall)

BELT_Z0, BELT_Z1, BELT_TOP, BELT_V = 2300, 3700, 220, 1.3
# cm on from where the feet leave the belt, look by look: people's own dives there, lying and getting up (the last two)
BELT_DIVE = [33, 74, 112, 146, 174, 197, 220, 242, 263, 283]


def belt():
    def hips(z):
        return 29 + BELT_TOP * min(1., max(0., (z - BELT_Z0) / (BELT_Z1 - BELT_Z0)))

    def run(x, z, to, own=3.3, start=0.):
        """On the feet from z to `to`; the belt's own speed on top"""
        out, v = [], start
        while z < to:
            out.append((x, hips(z), z, GROUND, K_SPRINT, v + (BELT_V if z > BELT_Z0 else 0), 300))
            v = min(own, v + 11 * STEP)
            z += (v + (BELT_V if z > BELT_Z0 else 0)) * 100 * STEP
        return out, z

    def under(x, z0, at):
        """A run up from z0, down at `at` and up again behind the roller"""
        out, z = run(x, z0, at, start=1.)
        out.append((x, hips(at), at, GROUND, K_SPRINT | K_DIVE, 4.6, 300))
        for i, d in enumerate(BELT_DIVE):
            out.append((x, hips(at + d), at + d, UP if i >= len(BELT_DIVE) - 2 else DIVE, K_SPRINT, 4., -1))
        return out + [(x, hips(at + BELT_DIVE[-1] + 18 * i), at + BELT_DIVE[-1] + 18 * i, GROUND, K_SPRINT, 3.5, 300) for i in (1, 2)]
    out = []
    for x in (-100, -50, 0, 50, 100):
        out += [under(x, 2150, 2440), under(x, 2760, 2980), run(x, 3300, 3800, start=1.)[0]]
        out.append(line([(x, 3790), (x * 1.6, 3835)], BELT_TOP + STAND, 2.5))
    return out


FLAPS, FLAP_PITCH, FLAP_RISE, FLAP_X, FLAP_Z = 8, 120, 55, -480, 5220     # (their hinges' places as they are swung out, cm)
FLAP = "Content/Cabinet (the yard's floor at section y 0)/KC board flap %d"
# cm the hips are up from where the feet leave a flap to where they come down on the next one, look by look
HOP = [10, 30, 46, 58, 68, 75, 79, 78, 72, 62]


def board():
    floor = BELT_TOP + STAND
    top = lambda k: 275 + FLAP_RISE * k + 25
    x_of = lambda k: FLAP_X + FLAP_PITCH * k

    def on(k, x, z, keys=0, v=1.6):
        return (x, top(k), z, MOVER, keys, v, -1, (FLAP % (k + 1), "BoardFlap"), (x_of(k), 275 + FLAP_RISE * k, FLAP_Z))

    def hop(x0, z0, y0, x1, z1, n=len(HOP)):
        """Off the floor or a flap at (x0, z0) and down at (x1, z1)"""
        return [(x0 + (x1 - x0) * (i + 1) / (n + 1), y0 + HOP[i], z0 + (z1 - z0) * (i + 1) / (n + 1), AIR, 0, 2., -1) for i in range(n)]

    def climb_on(k0, k1, z, x0=-25):
        """From x0 (cm from its middle) on flap k0 to where one comes down on flap k1, or on to the ledge behind the last"""
        out = []
        for k in range(k0, k1):
            x0, n = (x0 if k == k0 else -25), max(3, round((11 - x0) / 9) + 1 if k == k0 else 5)
            out += [on(k, x_of(k) + x0 + (max(11, x0 + 9) - x0) * i / (n - 1), z, K_JUMP if i == n - 1 and k + 1 < FLAPS else 0) for i in range(n)]
            if k + 1 < FLAPS:
                out += hop(out[-1][0], z, top(k), x_of(k + 1) - 25, z)
        if k1 < FLAPS:
            return out + [on(k1, x_of(k1) - 25 + 9 * i, z) for i in range(3)]
        k = FLAPS - 1
        out = out[:-5] + [on(k, x_of(k) - 25 + 11 * i, z + 9 * i) for i in range(5)]
        return out + [(395 + 14 * i, 660 + STAND, 5225 + 12 * i, GROUND, 0, 2.5, 320) for i in range(4)]
    z, out = 5168, [climb_on(1, 8, 5168), climb_on(3, 8, 5168), climb_on(5, 8, 5168)]
    # on to the first flap: from the floor south of it, and from under the second one's place; and on up from there
    for x, z0, x1 in ((-500, 5096, -500), (-450, 5096, -485), (-355, 5180, -455)):
        enter = [(x, floor, z0, GROUND, 0, .2, 300)] * 4 + [(x, floor, z0, GROUND, K_JUMP, 1., 300)] + hop(x, z0, floor, x1, z)[:9]
        out += [enter + climb_on(0, k, z, x1 - FLAP_X) for k in (2, 4, 8)]
    # along the floor before the board to where one waits for it
    out += [line([(150, 5102), (-150, 5102)], floor, 3.), line([(-150, 5102), (-460, 5098)], floor, 3.), line([(-60, 5125), (-360, 5110), (-470, 5098)], floor, 3.)]
    return out


def cabinet():
    return belt() + board()


WAYS = {"mid_2-6": gallery, "early_1-4": tack, "late_3-5": cabinet}


def ways(key):
    return WAYS[key]() if key in WAYS else []


if __name__ == "__main__":
    import sys
    for k in sys.argv[1:] or WAYS:
        w = ways(k)
        print(k, len(w), "ways,", sum(map(len, w)), "looks;", " ".join("%.1f s" % ((len(r) - 1) * STEP) for r in w))

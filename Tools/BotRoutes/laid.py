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
  mid_2-7   The alchemy lab, all of it: no record gets past its stem. What there is a clock to the bots do by that (the wind, the
            joints, the pots: LabFloors.cs; the steam jumps, the worm, the rings of steam: RoutePilot.Steam.cs); this is the way between, what
            is left to the end from everywhere, and the floor to dive over.
            Its last part is laid out along one line since 12-28 (the circles, the tank, the exit: axis(), fork());
            lab_fork_routes.py puts that into the book there is.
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


# ------------------------------------------------------------------ the alchemy lab (RoyalAlchemyLabBuilder)

STILL, WEST, EAST, TANK = (0, 46), (-29, 50), (29, 42), (-3.5, 66)      # m
GRAVITY = 9.81


def polar(c, r, deg, y):
    a = math.radians(deg)
    return c[0] + r * math.cos(a), y, c[1] + r * math.sin(a)


def axis(side, on, y=17.6):
    """The pressure fork's line, through the cooling tank's middle to the flask: m to its right, m on (RoyalAlchemyLabBuilder.OnAxis)"""
    return TANK[0] + .96 * side + .28 * on, y, TANK[1] - .28 * side + .96 * on


def path(points, speed, side=0., looks=40):
    """Over floor that rises, from point to point ((x, height, z) in m), in pieces of so many looks: one can go on from the end of each"""
    marks = [0.]
    for p, q in zip(points, points[1:]):
        marks.append(marks[-1] + math.hypot(q[0] - p[0], q[2] - p[2]) * 100)
    rows = line([(x * 100, z * 100) for x, _, z in points], 0, speed, side)
    for i, r in enumerate(rows):
        s = marks[-1] * i / (len(rows) - 1)
        j = min(len(points) - 2, max(k for k in range(len(marks)) if marks[k] <= s + .01))
        up = points[j][1] + (points[j + 1][1] - points[j][1]) * (s - marks[j]) / (marks[j + 1] - marks[j])
        rows[i] = (r[0], up * 100 + STAND) + r[2:]
    n = max(1, round(len(rows) / looks))
    return [rows[len(rows) * i // n:len(rows) * (i + 1) // n + 1] for i in range(n)]


def thrown(a, b, over):
    """Thrown by the steam from a to b ((x, height, z) in m), `over` b at its highest (LaunchPad.ArcVelocity)"""
    vy = math.sqrt(2 * GRAVITY * (b[1] + over - a[1]))
    secs = vy / GRAVITY + math.sqrt(2 * over / GRAVITY)
    n = round(secs / STEP)
    v = math.hypot(b[0] - a[0], b[2] - a[2]) / secs

    def at(k):
        t = secs * k / n
        return (a[0] + (b[0] - a[0]) * k / n) * 100, (a[1] + vy * t - GRAVITY * t * t / 2) * 100 + STAND, (a[2] + (b[2] - a[2]) * k / n) * 100
    return [at(0) + (GROUND, 0, .2, 320)] * 4 + [at(k) + (AIR, 0, v, -1) for k in range(1, n)] + [at(n) + (GROUND, 0, 1., 320)] * 3


def lab():
    out = []
    # to the stem, up it, over the plate and the west bridge on to the athanor
    for x in (-1.2, 0, 1.2):
        out += path([(x, 0, .3), (x, 0, 7), (x, 4.4, 30), (x * .6, 4.4, 32)], 3.3)
        out += path([(x * .6, 4.4, 31.9), (-1.8, 4.4, 32.7), (-3.57, 4.4, 33), (-5.27, 4.4, 33.57), (-27.7, 4.4, 42.95)], 3.3, x * 50)
    # round its flue, the short way and the long one, and out on the pier into either circle
    short = [(-27.7, 4.4, 42.95), (-25.2, 4.4, 46.4), (-24.3, 4.4, 50), (-25.1, 4.4, 53.4), (-24.5, 4.4, 55.4), (-22.9, 4.4, 56.2)]
    long = [(-27.7, 4.4, 42.95), (-31.3, 4.4, 44.6), (-34.1, 4.4, 47), (-35, 4.4, 50), (-34.1, 4.4, 53), (-32, 4.4, 55.2), (-29.2, 4.4, 56), (-22.9, 4.4, 56.2)]
    for side in (-40, 40):
        out += path(short, 3.3, side) + path(long, 3.3, side)
    west = [(-19.87, 4.4, 54.52), (-19.87, 4.4, 58.12)]
    for c in west:
        out += path([(-22.9, 4.4, 56.2), (-21, 4.4, 56.2), c], 2.8)
    # the neck ring, the east bridge, up the worm in three lanes
    for a, b in zip(west, (polar(STILL, 10, 84, 8.8), polar(STILL, 12, 84, 8.8))):
        out.append(thrown(a, b, 1.6))
        for side in (-40, 40):
            out += path([b, (3.9, 8.8, 56.35), (24.6, 8.8, 49.95), (25.9, 8.8, 50.3)], 3.3, side)
    foot, into = polar(EAST, 8, 109.13, 8.8), (.3277, -.9448)
    for lane in (-.75, 0, .75):
        def by(before, y):
            return (foot[0] + .9448 * lane - into[0] * before) * 100, y * 100 + STAND, (foot[2] + .3277 * lane - into[1] * before) * 100
        out += path([(25.9, 8.8, 50.3), (foot[0] + .9448 * lane - into[0] * .72, 8.8, foot[2] + .3277 * lane - into[1] * .72)], 2.)
        out.append([by(.72 - .08 * i, 8.8) + (GROUND, K_GRAB, 1.5, 300) for i in range(5)] + [by(.33, 9.3 + .06 * i) + (CLIMB, K_GRAB, 0, -1) for i in range(66)]
                   + [by(.2 - .2 * i, 13.4) + (CLIMB, K_GRAB, 0, -1) for i in range(3)] + [by(-.5 - .08 * i, 13.2) + (GROUND, 0, 1.5, 300) for i in range(4)])
        # round the athanor's top past the pots, and out on its pier into either circle
        out += path([(foot[0] + .9448 * lane + into[0] * .6, 13.2, foot[2] + .3277 * lane + into[1] * .6)] + [polar(EAST, 6, d, 13.2) for d in range(105, -99, -12)] + [(26.5, 13.2, 36.3), (21.5, 13.2, 37)], 3.2)
    east = [(18.5, 13.2, 35.6), (18.5, 13.2, 39.2)]
    for c in east:
        out += path([(21.5, 13.2, 37), (19.6, 13.2, 37.3), c], 2.8)
    return out + fork(east)


def fork(east):
    """From the two steam jumps on the east pier's head on: the top deck, the pressure fork in one line (12-28), and out"""
    # half round the still on the top deck to the forked landing
    out, over = [], axis(0, -14.7)
    for a, b, first in zip(east, (polar(STILL, 6, 247, 17.6), polar(STILL, 6.55, 232.5, 17.6)), (232, 220)):
        out.append(thrown(a, b, 1.6))
        out += path([b] + [polar(STILL, 5.8, d, 17.6) for d in range(first, 168, -12)] + [(-6.1, 17.6, 47.93), (-6.7, 17.6, 49.4), over], 3.4)
    # over the pressure fork by any of its circles, off the tank's lid by any of its three, and out
    land, ring = axis(0, -2.3), (0, 17.6, 78)
    for k in (-1.5, -.5, .5, 1.5):
        a = math.radians(16.76 * k)
        c = axis(12.35 * math.sin(a), -12.35 * math.cos(a))
        out += path([over, axis(5.5 * math.sin(a), -13.6), c], 3.2)
        out.append(thrown(c, land, 3.))
    for c in (axis(-2.5, .9), axis(0, 2.2), axis(2.5, .9)):
        out += path([land, c], 2.4)
        out.append(thrown(c, ring, 2.))
    for x in (-1.5, 0, 1.5):
        out += path([ring, (x, 17.6, 78.9), (x, 17.6, 80.6)], 3.2)
    return out


WAYS = {"mid_2-6": gallery, "early_1-4": tack, "late_3-5": cabinet, "mid_2-7": lab}


def ways(key):
    return WAYS[key]() if key in WAYS else []


if __name__ == "__main__":
    import sys
    for k in sys.argv[1:] or WAYS:
        w = ways(k)
        print(k, len(w), "ways,", sum(map(len, w)), "looks;", " ".join("%.1f s" % ((len(r) - 1) * STEP) for r in w))

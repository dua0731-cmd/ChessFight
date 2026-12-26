"""The bots' prepared routes out of people's ways through the courses (R1152). See README.md.

  python build_routes.py prep people_runs.jsonl.gz <work folder> [--maps early_1-1,...]
        <work>/<key>.visits.txt : the ways of each course, for the game to mark
  ChessFight.exe -batchmode -nographics -botMatch pawnrush -botBrain route -botPilot <key>
        -botRouteAnnotate <work>/<key>.visits.txt <work>/<key>.marks.txt
        what people stood on, what met them and how long each spot stayed clear, at the recorded match's seed and clock
  python build_routes.py check <work folder> [--maps ...]
        are the marks right: what share of the steps stood on something the marks know, which moving parts "met" a person
        who walked on untouched
  python build_routes.py make people_runs.jsonl.gz <work folder> --out <Assets/Resources/BotRoutes> [--maps ...]
        <out>/<key>.bytes : the clips a bot plays (no person, no match, no time in them)
"""
import argparse, bisect, collections, gzip, heapq, json, math, os, re, struct, sys
import laid as laid_ways

SIX = ["early_1-1", "early_1-2", "mid_2-1", "mid_2-4", "late_3-2", "final_warroom"]


def key_of(sec):
    """'Early_1-1_RoyalWaterGarden' -> 'early_1-1' (the bench's course keys)."""
    p = sec.lower().split("_")
    return p[0] + "_" + p[1]


def runs(path):
    op = gzip.open if path.endswith(".gz") else open
    with op(path, "rt", encoding="utf-8") as f:
        for l in f:
            if l.strip():
                yield json.loads(l)


def prep(a):
    os.makedirs(a.work, exist_ok=True)
    out, count = {}, collections.Counter()
    for i, v in enumerate(runs(a.runs)):
        k = key_of(v["sec"])
        if k not in a.maps:
            continue
        c = v["c"]
        n = len(c["t"])
        # (a two-player match of an old build ran at 18 m/s: other rules, not a way a bot could take)
        fast = sorted((abs(c["vx"][j]) ** 2 + abs(c["vz"][j]) ** 2) ** .5 for j in range(n) if c["fl"][j] & 1)
        if fast and fast[int(.98 * (len(fast) - 1))] > 1100:
            print(f"left out: visit {i} of {k}, {fast[int(.98 * (len(fast) - 1))] / 100:.1f} m/s on the ground")
            continue
        f = out.get(k)
        if f is None:
            f = out[k] = open(os.path.join(a.work, k + ".visits.txt"), "w", encoding="ascii", newline="\n")
        # (the file's own start_clock is the first guess of an online match; the obstacle clock is written with every row)
        start = v["oc0"] - c["t"][0] / 1000 if v.get("oc0") is not None else float(v["start_clock"] or 0)
        f.write(f"V {i} {v['sec']} {v['seed']} {v['slot']} {v['size'] or 6} {start!r} {n}\n")
        for j in range(n):
            f.write(f"{c['t'][j]} {c['x'][j]} {c['y'][j]} {c['z'][j]} {c['fl'][j] or 0} {c['st'][j] or 0}\n")
        count[k] += 1
    for f in out.values():
        f.close()
    for k in a.maps:
        print(k, count[k], "visits")


offs = []                                          # (visit, its clock's shift in ms, steps found on a moving part without and with it, asked)


def read_marks(path):
    """visit index -> (movers [(type, how, m/s, path)], rows [(support, lx, ly, lz, hit, clear)])"""
    out, rows, stand = {}, None, 0.
    with open(path, encoding="utf-8") as f:
        for l in f:
            c = l.split()
            if c[0] == "H":
                stand = float(c[1])
            elif c[0] == "V":
                rows = []
                movers = []
                out[int(c[1])] = movers, rows
                if len(c) > 7:
                    offs.append((int(c[1]), int(c[4]), int(c[5]), int(c[6]), int(c[7])))
            elif c[0] == "M":
                movers.append((c[2], c[3], float(c[4]), " ".join(c[5:])))
            elif c[0] != "END":
                rows.append(tuple(map(int, c)))
    return stand, out


def read_visits(path):
    out, v = {}, None
    with open(path, encoding="ascii") as f:
        for l in f:
            c = l.split()
            if c[0] == "V":
                v = []
                out[int(c[1])] = c, v
            else:
                v.append(tuple(map(int, c)))
    return out


def check(a):
    for k in a.maps:
        m = os.path.join(a.work, k + ".marks.txt")
        if not os.path.exists(m):
            print(k, "no marks")
            continue
        offs.clear()
        stand, marks = read_marks(m)
        shifts = " ".join(f"{i}:{ms:+d}ms {a}>{b}/{n}" for i, ms, a, b, n in offs)
        visits = read_visits(os.path.join(a.work, k + ".visits.txt"))
        sup, met, on, lost = collections.Counter(), collections.Counter(), collections.Counter(), collections.Counter()
        up = rows = 0
        for i, (movers, r) in marks.items():
            for row, w in zip(visits[i][1], r):
                rows += 1
                fl, st = row[4], row[5]
                if st == 0 and fl & 1 and not fl & 2:
                    up += 1
                    sup["still" if w[0] == -1 else "nothing" if w[0] < 0 else "moving"] += 1
                    if w[0] >= 0:
                        on[movers[w[0]][0]] += 1
                    if w[0] == -3:
                        lost[(round(row[1] / 100), round((row[2]) / 100, 1), round(row[3] / 100))] += 1
                    if w[4] >= 0:
                        met[movers[w[4]][0] + " " + movers[w[4]][1]] += 1
        print(f"== {k}: {len(marks)} of {len(visits)} visits, {rows} rows, hips {stand} m over the floor; on their feet {up}: "
              + ", ".join(f"{n} {100 * c / max(1, up):.1f}%" for n, c in sup.most_common()))
        print("   the clock's shift, visit by visit (steps found on a moving part without > with it / asked):", shifts)
        print("   stood on:", ", ".join(f"{n} {c}" for n, c in on.most_common(12)))
        print("   met while on their feet:", ", ".join(f"{n} {c}" for n, c in met.most_common(12)))
        print("   nothing known under them, most:", ", ".join(f"{p} {c}" for p, c in lost.most_common(12)))


# ---------------------------------------------------------------------- make

STEP = 50                                          # ms between a clip's rows
GROUND, MOVER, AIR, DIVE, UP, CLIMB, LOOSE, BAD = range(8)
QUIET = 30                                         # 0.1 s: a spot that stays clear this long is one to stop at
K_SPRINT, K_GRAB, K_JUMP, K_DIVE, K_USE, K_THROWN, K_HOLD = 1, 2, 4, 8, 16, 32, 64


class Row:
    __slots__ = "t x y z vx vy vz kind sup lx ly lz hit clear mx mz keys aim ride".split()


def kinds(c, marks, tube=None):
    n = len(c["t"])
    k = [0] * n
    down = False
    for i in range(n):
        st, fl, sup = c["st"][i] or 0, c["fl"][i] or 0, marks[i][0]
        if fl & 256 and any(all(q[2 * j] < c[a][i] < q[2 * j + 1] for j, a in enumerate("xyz")) for q in tube or ()):
            fl &= ~256                              # (carried through one of the course's own tubes, or in a pouch)
        if fl & (4 | 128 | 256 | 1024):             # (256: flown there by a skill or the test build's F1, no way for a bot)
            k[i] = BAD
        elif st == 1:
            k[i] = DIVE if fl & 2 and not down else BAD
        elif st == 2:
            k[i] = BAD if down else UP
        elif fl & 2:
            k[i] = DIVE
        elif fl & 64:
            k[i] = CLIMB
        elif fl & 1:
            k[i] = MOVER if sup >= 0 else GROUND if sup == -1 else LOOSE
        else:
            k[i] = AIR
        down = st != 0 and k[i] == BAD
    # a foot that leaves the floor for a tenth of a second is still running; the same for a step on something unknown
    i = 0
    while i < n:
        j = i
        while j < n and k[j] == k[i]:
            j += 1
        if 0 < i and j < n and k[i] in (AIR, LOOSE) and j - i <= (2 if k[i] == AIR else 4) and k[i - 1] in (GROUND, MOVER) and k[j] in (GROUND, MOVER) \
                and not any(c["pr"][q] & 1 for q in range(i, j)):
            for q in range(i, j):
                k[q] = k[i - 1]
        i = j
    return k


# A round shaft lying on its side and rolling where it lies (the wardrobe's scepters). The marker knows it by a box round it,
# whose corners go up and down as it rolls: every other half second whoever walks along it stands on "something unknown", and
# all the ways over it were cut to pieces there. m of looks that may be such: under .75 s, beside one that is on it.
ROLL = re.compile(r"RW scepter [EW]$")


def rolled(c, movers, marks):
    on = {i for i, m in enumerate(movers) if ROLL.search(m[3])}
    if not on or not any(m[0] in on for m in marks):
        return marks
    out, i, n = list(marks), 0, len(marks)
    while i < n:
        j = i
        while j < n and marks[j][0] == -3 and (c["fl"][j] or 0) & 1:
            j += 1
        if j == i:
            i += 1
            continue
        a, b = marks[i - 1] if i else None, marks[j] if j < n else None
        was = a if a and a[0] in on else b if b and b[0] in on else None
        if was and j - i <= 15 and (not b or b[0] < 0 or b[0] == was[0]):
            to = b if b and b[0] == was[0] else was
            for q in range(i, j):
                f = (q - i + 1) / (j - i + 1)
                out[q] = (was[0], *(round(was[w] + (to[w] - was[w]) * f) for w in (1, 2, 3)), marks[q][4], marks[q][5])
        i = j
    return out


# Where a course was built anew: whoever ran there before that day ran over something else (the marks tell where the floor is
# gone, not that a wall stands there now). course: (the first day of the new place, [x from, to, z from, to; m]). The carriage
# yard's log pond with the two crane rafts, and its storage row with the wall of five stamping gateways behind it (R1175).
CHANGED = {"early_1-2": ("2026-12-26", [(-40, 40, 101, 108), (-40, 40, 117.5, 129.6)])}


def pieces(v, marks, tube=None):
    """A visit as runs of rows STEP ms apart, cut where the person was held, knocked down, fell or came back."""
    c = v["c"]
    n = len(c["t"])
    k = kinds(c, marks, tube)
    since, boxes = CHANGED.get(key_of(v["sec"]), ("", ()))
    if boxes and v.get("day", since) < since:
        for i in range(n):
            if any(x0 <= c["x"][i] / 100 <= x1 and z0 <= c["z"][i] / 100 <= z1 for x0, x1, z0, z1 in boxes):
                k[i] = BAD
    t = c["t"]
    known = [-1] * n                                # how long the spot stays clear, from the looks every fifth row
    for i in range(n):
        if marks[i][0] == -1:
            a = marks[i - i % 5][5]
            b = marks[min(n - 1, i - i % 5 + 5)][5]
            known[i] = min(a, b) if a >= 0 and b >= 0 else max(a, b)
    out, run = [], []

    def close():
        if len(run) >= 4:
            out.append(run[:])
        run.clear()

    i = 0
    tg = t[0]
    while i < n - 1:
        gap = t[i + 1] - t[i]
        far = math.dist((c["x"][i], c["y"][i], c["z"][i]), (c["x"][i + 1], c["y"][i + 1], c["z"][i + 1]))
        if k[i] == BAD or k[i + 1] == BAD or gap > 450 or gap <= 0 or far > 200 + 1.8 * gap:
            close()
            i += 1
            tg = t[i]
            continue
        while tg < t[i + 1]:
            f = (tg - t[i]) / gap
            q = i if f < .5 else i + 1
            m = marks[q]
            r = Row()
            r.t = tg
            for a in ("x", "y", "z", "vx", "vy", "vz"):
                setattr(r, a, c[a][i] + (c[a][i + 1] - c[a][i]) * f)
            r.kind, r.sup = k[q], m[0] if k[q] == MOVER else -1
            r.lx, r.ly, r.lz = m[1:4]
            if k[q] == MOVER and k[i] == k[i + 1] == MOVER and marks[i][0] == marks[i + 1][0] >= 0:
                r.lx, r.ly, r.lz = (marks[i][w] + (marks[i + 1][w] - marks[i][w]) * f for w in (1, 2, 3))
            elif k[q] == MOVER and m[0] < 0:        # (a hop over it taken for running: where it was)
                r.kind = AIR
            r.hit, r.clear = m[4], known[q] if k[q] == GROUND else -1
            r.mx, r.mz = c["mx"][q], c["mz"][q]
            h = c["held"][q] or 0
            r.keys = (K_SPRINT if h & 1 else 0) | (K_GRAB if h & 2 else 0) | (K_USE if h & 8 else 0) \
                | (K_THROWN if (c["fl"][q] or 0) & 256 else 0) | (K_HOLD if (c["fl"][q] or 0) & 8 else 0)
            r.aim = c["ay"][q] if c["ay"][q] is not None else c["yaw"][q]
            r.ride = False
            run.append(r)
            tg += STEP
        # what was pressed between the two looks
        pr = c["pr"][i + 1]
        if run and pr & 3:
            run[-1].keys |= (K_JUMP if pr & 1 else 0) | (K_DIVE if pr & 2 else 0)
        i += 1
    close()
    return out


# A wheel that carries over whoever holds a paddle of it (the carriage yard's): lying on its top with a hand on it is still
# the ride. The way goes from the floor in front of it to the floor behind in one piece - in the air, for the match: there
# the bot takes hold of a paddle itself (RouteCourse.Wheels.cs). s of a hand on it that make a ride:
WHEEL, HELD = "VerticalWaterwheel", .8


def over_wheels(run, movers):
    n = len(run)
    i = 0
    while i < n:
        j = i
        while j < n and run[j].kind == run[i].kind and run[j].sup == run[i].sup:
            j += 1
        if run[i].kind == MOVER and movers[run[i].sup][0] == WHEEL:
            for r in run[i:j]:
                r.kind, r.sup, r.ride = AIR, -1, True
        i = j


def flat(a, b):
    return math.hypot(a.x - b.x, a.z - b.z)


# What leaps off with whoever gets on top of it (the stables' training knights): when it goes is the rider's doing, so a ride is
# one piece from the floor before it to the floor after it.
LEAPER = "TrainingKnight"


def cuts_of(run, movers):
    """Where a way through may be left and joined: quiet still floor (after a landing, before the next jump with room for a
    run-up, every two seconds between) and the moment a moving part has been stood on."""
    cut = []
    n = len(run)
    i = 0
    while i < n:
        k, s = run[i].kind, run[i].sup
        j = i
        while j < n and run[j].kind == k and run[j].sup == s:
            j += 1
        if k == GROUND:
            q = [x for x in range(i, j) if run[x].clear >= QUIET]
            if q:
                a = q[0]
                # (the last one leaves a run-up: a metre and a half, or half a second)
                b = q[-1]
                if j < n:
                    while b > a and (flat(run[b], run[j - 1]) < 150 and j - 1 - b < 24 or j - 1 - b < 8):
                        b -= 1
                    while b > a and run[b].clear < QUIET:
                        b -= 1
                cut.append(a)
                last = a
                for x in q:
                    if x - last >= 40 and b - x >= 20:
                        cut.append(x)
                        last = x
                if b - last >= 6:
                    cut.append(b)
        elif k == MOVER and j - i >= 3 and movers[s][0] != LEAPER:
            a = min(i + 2, j - 1)
            cut.append(a)
            if j - 1 - a >= 24:
                cut.append(j - 1 - 10)
        i = j
    return cut


class Clip:
    pass


def speed(r):
    return math.hypot(r.vx, r.vz) / 100


# where a course is over when that is not its exit: the audience hall's crown
ENDS = {"final_audiencehall": (0, 5.2, 42.3)}
WALK = 3.                                          # m: two clips this far apart on floor people walked on are joined by a walk


# Courses built the same on both sides of a line for a stretch, where the records know one side only: the banquet hall's
# chandeliers, two lines of ropes 5.2 m apart (left and right of x 0) of which one a rank falls with its rider, the kitchen's five
# spit racks, two roasts each (z 101 and 103) of which one swings round - which one is another every match -, the stables' five rows
# of two knights on the bridge, one of which bucks, and the drill yard's safety nets either side of its bridge, each with a ladder
# up to every crossbar (people had climbed the north ones only). The ways there are put in the other way round as well. (the line:
# across "x" or "z", where; the stretch: x from, to, y from, to, z from, to; cm; how far over a floor of it one walks to the other
# side, m)
MIRROR = {"early_1-3": ("z", 5000, (-1800, 1800, 690, 1130, 4400, 5600), 3.),
          "early_1-4": ("z", 9900, (800, 3060, 1150, 1700, 9420, 10380), 4.2),
          "mid_2-4": ("x", 0, (-560, 560, 1450, 99999, 200, 99999), 6.5),
          "mid_2-5": ("z", 10200, (-950, 3080, 120, 420, 9940, 10460), 3.2)}


def in_mirror(key, r):
    if key not in MIRROR:
        return False
    x0, x1, y0, y1, z0, z1 = MIRROR[key][2]
    return x0 < r.x < x1 and y0 < r.y < y1 and z0 < r.z < z1


def mirrored(key, clips):
    """The clips of that stretch the other way round (none on moving parts: which one is over there nobody knows)."""
    axis, line = MIRROR[key][:2]
    out = {}
    for c in clips:
        if not all(in_mirror(key, r) and r.kind != MOVER for r in c.rows):
            continue
        d = Clip()
        d.rows = []
        for r in c.rows:
            q = Row()
            for a in Row.__slots__:
                setattr(q, a, getattr(r, a))
            q.hit = -1
            if axis == "x":
                q.x, q.vx, q.mx, q.aim = 2 * line - r.x, -r.vx, -(r.mx or 0), -(r.aim or 0) % 360
            else:
                q.z, q.vz, q.mz, q.aim = 2 * line - r.z, -r.vz, -(r.mz or 0), (180 - (r.aim or 0)) % 360
            d.rows.append(q)
        d.num, d.sec, d.moves, d.a, d.b, d.prev, d.next, d.bot = c.num, c.sec, c.moves, d.rows[0], d.rows[-1], None, None, c.bot
        out[id(c)] = d
    for c in clips:
        d = out.get(id(c))
        if d is not None and c.next is not None and id(c.next) in out:
            d.next = out[id(c.next)]
            d.next.prev = d
    return list(out.values())


# Devices built alike side by side, of which the records know some only: every way over one of them is put in for the others as
# well. The rampart: six siege ladders, pushed off the wall by turns every twelve seconds (people went up three of them), and two
# siege towers half a cycle apart, whose doors on the wall lie further north by the slant of that wall.
# course: [(the parts' names - their number or letter in the brackets -, all of them in a row, cm east from one to the next,
#           cm north for a way that touches still floor north of that line, the line)]
ROWS = {"early_1-2": [(r"Timber crane ([WE])/Log raft$", "WE", 1900, 0, 0)],
        "early_1-4": [(r"KS training knight (\d)$", "123", 600, 0, 0)],
        "early_1-5": [(r"RR siege ladder (\d)$", "123456", 400, 0, 0), (r"RR siege tower ([AB])( bridge)?$", "AB", 750, 208, 5000)],
        # (the vault's wall of drawers: five files alike, each drawer with a time of its own to come out)
        "late_3-3": [(r"RV face drawer (\d)-\d$", "01234", 200, 0, 0)],
        # (the wardrobe's two rails: eight robes come round the same way one after the other, and which of them hang there is
        # another matter every match. A way on one recorded robe alone was open once a round, or never)
        "late_3-4": [(r"RW (?:robe|hanger) 1-(\d)$", "12345678", 0, 0, 0), (r"RW (?:robe|hanger) 2-(\d)$", "12345678", 0, 0, 0)]}
# Floor one can walk about on all over: the mound before those ladders, the walk above them and to the towers, the middle wall's;
# the carriage yard's two banks of the log pond.
# course: [(x from, to, z from, to, the hips' height, how far one walks; cm)]
OPEN = {"early_1-2": [(-1900, 1900, 9560, 10120, 27, 1200), (-1900, 1900, 10760, 11080, 27, 900)],
        "early_1-4": [(-900, 1000, 5880, 6500, 27, 900), (-900, 1500, 3700, 4250, 27, 900)],
        "early_1-5": [(-2950, -250, 750, 1420, 176, 900), (-3000, 1400, 1870, 2550, 626, 600), (1300, 3400, 1850, 2620, 626, 900), (900, 3500, 5900, 6800, 1428, 600)],
        "late_3-3": [(-560, 560, 9530, 10060, 426, 600)],
        "late_3-4": [(-1400, 1400, 330, 790, 27, 1500), (-1400, 1400, 830, 1090, 267, 1500), (-1400, 1400, 1130, 1390, 507, 1500), (-1400, 1400, 1430, 1690, 747, 900)]}
# Rooms alike of which only some lead on, others every match: the wardrobe's nine on three storeys, each with a ladder up its back
# wall. A way up in one is put in for all of them; which it is this time the bots find out (RouteCourse.Closets.cs).
# course: ([the middle of a room's doorway: x, its floor's height, z], half a room's width, how far before the doorways and behind
#          them such a way keeps, how far inside it may begin, the least it goes up; cm)
ROOMS = {"late_3-4": ([(x, 240 * s, 800 + 300 * s) for s, row in enumerate(((-1050, -350, 350, 1050), (-700, 0, 700), (-350, 350))) for x in row],
                      220, 320, 300, 90, 180)}
ROOMED = 9                                         # ways up that are put into every room, the quickest


# Mouths that take whoever walks into one along a tube and let them go at its other end (the king's cabinet's three): one of them
# leads on, another every match. The way through the one that did is put in for all of them, its run-up led over to the other's
# mouth; which it is this time the bots find out (RouteCourse.Tubes.cs).
# course: (the box of the whole ride: x from, to, y from, to, z from, to; the mouths' middles on the floor: x, z; cm)
TUBES = {"late_3-5": ((-400, 500, 1750, 2500, 3550, 5080), [(-186, 3696), (25, 3720), (234, 3681)])}

# Where a course's own device takes people over a stretch: the menagerie's three kangaroos, in whose pouches they come over the
# ha-ha; the jewel workshop's three lights and its two prisms' branches. That is a way too, not somebody's skill.
# course: [(x from, to, y from, to, z from, to; cm)]
CARRIED = {"early_1-7": [(2600, 4300, 440, 1900, 6800, 8900), (-2600, -500, 880, 1700, 8800, 10300)],
           "mid_2-8": [(1000, 2900, 0, 900, 3000, 4650), (700, 2900, 450, 1300, 6150, 7750), (-150, 2900, 880, 1750, 9750, 11100),
                       (2100, 3200, 1380, 2100, 11450, 12800), (300, 2100, 1760, 2400, 12600, 13600)]}
# Its orangutans' hands go when somebody stands in their squares, not by the clock: the marker knows them at rest, where they are
# the step's floor, and whoever is lifted stands on something unknown to it. Carried as well.
# course: (the hands' names, the box they lift people in: x from, to, y from, to, z from, to; cm)
LIFTS = {"early_1-7": (re.compile(r"RM orangutan \d's hand \d$"), CARRIED["early_1-7"][1])}


def lifted(key, c, movers, marks):
    if key not in LIFTS:
        return c, marks
    name, box = LIFTS[key]
    on = {i for i, m in enumerate(movers) if name.search(m[3])}
    out, fl = list(marks), list(c["fl"])
    for i, m in enumerate(marks):
        if m[0] in on:
            out[i] = (-1, 0, 0, 0, *m[4:])
        elif m[0] == -3 and (fl[i] or 0) & 1 and all(box[2 * j] < c[a][i] < box[2 * j + 1] for j, a in enumerate("xyz")):
            fl[i] = 256
    return {**c, "fl": fl}, out


# Floors of boards laid end to end over an abyss, of which some are always missing, others from second to second (the portrait
# gallery's frame beam: 14 boards, three gaps two boards wide that creep toward the runners). A record is one crossing at one
# moment; its steps are cut up instead, from the middle of every board on: a run on to the next one, a running jump over one that
# is gone, a jump and a dive over two. Which goes when the match looks itself, board by board (WayBlink), and joins them.
# course: [(the boards' names, the first middle and the last (x, y, z of the hips; cm), their number, the hips over a board's
#           middle, the sideways places of the runs)]
BOARDS = {"mid_2-6": [("Content/PG frame beam/PG beam board %d", (-1000, 1427, 10400), (1000, 1427, 11000), 14, 33, (-45, 45))]}
# metres on from where the feet leave the floor and the hips' height over it, look by look: people's own on that beam (their
# jumps are all alike: 12 looks in the air at a sprint; 7 and a dive of 14 with two to get up)
JUMPED = [(.19, .15), (.39, .36), (.55, .50), (.73, .62), (.89, .72), (1.07, .78), (1.24, .81), (1.43, .80), (1.61, .76), (1.79, .68), (1.97, .56), (2.15, .40), (2.33, .20)]
DIVED = [(.18, .08), (.36, .29), (.55, .46), (.74, .60), (.92, .70), (1.10, .77), (1.28, .81), (1.52, .82), (1.85, .81), (2.18, .77), (2.50, .71), (2.83, .61),
         (3.16, .46), (3.50, .27), (3.83, .07), (4.12, -.05), (4.37, -.05), (4.60, -.05), (4.83, -.05), (5.03, -.05), (5.23, -.05), (5.43, -.05), (5.60, -.03), (5.75, -.01)]


def boarded(key, paths, at, add):
    """The steps over such floors: from every board (and the floor before the first) one, two or three on."""
    out = []
    for name, first, last, count, over, sides in BOARDS[key]:
        ex, ez = last[0] - first[0], last[2] - first[2]
        length = math.hypot(ex, ez) / 100
        ux, uz, board = ex / length / 100, ez / length / 100, length / count
        part = [at[name % (j + 1)] if name % (j + 1) in at else add(name % (j + 1)) for j in range(count)]
        num = list(range(len(paths)))

        def row(s, up, kind, keys, side, v):
            r = Row()
            r.t = r.sup = r.hit = -1
            j = int(s // board)
            r.x, r.y, r.z = first[0] + ux * s * 100 - uz * side, first[1] + up * 100, first[2] + uz * s * 100 + ux * side
            r.vx, r.vy, r.vz = ux * v * 100, 0, uz * v * 100
            r.kind, r.keys, r.lx, r.ly, r.lz, r.ride = kind, keys, 0, 0, 0, False
            r.mx, r.mz, r.aim, r.clear = round(ux * 100), round(uz * 100), math.degrees(math.atan2(ux, uz)) % 360, -1
            if kind == GROUND:
                if 0 <= j < count:
                    r.kind, r.sup = MOVER, part[j]
                    r.lx, r.ly, r.lz = -side, over + up * 100, (s - (j + .5) * board) * 100
                else:
                    r.clear = 320
            return r

        def put(rows):
            c = Clip()
            c.num, c.rows, c.bot, c.steps = num, rows, False, True
            c.sec, c.a, c.b, c.prev, c.next = (len(rows) - 1) * STEP / 1000, rows[0], rows[-1], None, None
            c.moves = sum(1 for p, q in zip(rows, rows[1:]) if p.kind in (GROUND, MOVER) and q.kind in (GROUND, MOVER) and (p.kind, p.sup) != (q.kind, q.sup))
            out.append(c)

        def runs(s0, s1, side, keys=K_SPRINT):
            n = max(1, round((s1 - s0) / .175))
            return [row(s0 + (s1 - s0) * i / n, 0, GROUND, keys, side, 3.5) for i in range(n + 1)]
        for side in sides:
            for j in range(-1, count):
                mid, edge = (j + .5) * board, (j + 1) * board
                put(runs(mid, mid + board, side))
                if j + 1 < count:
                    # (off 0.35 m before the edge, down half a metre behind the next one)
                    off = edge - .35
                    r = runs(mid, off, side)
                    r[-1].keys |= K_JUMP
                    r += [row(off + s, up, AIR, K_SPRINT, side, 3.6) for s, up in JUMPED]
                    r += runs(off + 2.5, max(off + 2.6, mid + 2 * board), side)
                    put(r)
                if j + 2 < count:
                    off = edge - .45
                    r = runs(mid, off, side)
                    r[-1].keys |= K_JUMP
                    for i, (s, up) in enumerate(DIVED):
                        kind = AIR if i < 8 else UP if i >= 22 else DIVE
                        r.append(row(off + s, up, kind, (K_SPRINT if i < 8 else 0) | (K_DIVE if i == 6 else 0), side, 3.6 if i < 8 else 6 if i < 15 else 4))
                    r += runs(off + 5.89, off + 6.06, side)
                    put(r)
    return out


def laid(key, paths, part):
    """The ways that are laid by the course's own measures (laid.py). part(name, type): a moving part's number."""
    out = []
    for way in laid_ways.ways(key):
        c = Clip()
        c.rows, c.bot, c.steps = [], False, True
        for i, (x, y, z, kind, keys, v, clear, *on) in enumerate(way):
            x0, _, z0 = way[max(0, i - 1)][:3]
            x1, _, z1 = way[min(len(way) - 1, i + 1)][:3]
            d = math.hypot(x1 - x0, z1 - z0)
            # (up a wall it looks north, into it)
            ux, uz = ((x1 - x0) / d, (z1 - z0) / d) if d > 1 and kind != CLIMB else (0, 1)
            r = Row()
            r.t = r.sup = r.hit = -1
            r.x, r.y, r.z, r.vx, r.vy, r.vz = x, y, z, ux * v * 100, 0, uz * v * 100
            r.kind, r.keys, r.lx, r.ly, r.lz, r.ride = kind, keys, 0, 0, 0, False
            r.mx, r.mz, r.aim, r.clear = round(ux * 100), round(uz * 100), math.degrees(math.atan2(ux, uz)) % 360, clear
            if on:
                r.sup = part(*on[0])
                r.lx, r.ly, r.lz = x - on[1][0], y - on[1][1], z - on[1][2]
            c.rows.append(r)
        c.num = list(range(len(paths)))
        c.sec, c.a, c.b, c.prev, c.next = (len(way) - 1) * STEP / 1000, c.rows[0], c.rows[-1], None, None
        stand = [(r.kind, r.sup) for r in c.rows if r.kind in (GROUND, MOVER)]
        c.moves = sum(1 for p, q in zip(stand, stand[1:]) if p != q)
        out.append(c)
    return out


def rowed(key, clips, paths, at, add):
    """The ways over one of a row's devices, for each of the others."""
    out = []
    for name, ids, east, north, line in ROWS.get(key, ()):
        name = re.compile(name)
        which = {}                                  # (a part's number in its row, by its place in the list)
        for j, p in enumerate(paths):
            m = name.search(p)
            if m:
                which[j] = ids.index(m.group(1))

        def on(c, r):
            """the row's devices a look has to do with (what it stands on or has hold of, not what it brushes against)"""
            j = c.num[r.sup] if r.kind == MOVER else c.num[r.hit] if r.kind == CLIMB and r.hit >= 0 else None
            return which.get(j)
        firm = lambda c: all(on(c, r) is None for r in (c.a, c.b)) and c.b.kind == GROUND
        for c in clips:
            uses = {on(c, r) for r in c.rows} - {None}
            if not uses:
                continue
            for d in range(-len(ids) + 1, len(ids)):
                if d == 0 or not all(0 <= u + d < len(ids) for u in uses):
                    continue
                up = north * d if any(r.kind == GROUND and r.z > line for r in c.rows) else 0
                chain, q, before = [c], c.next, None
                here = not east and not north       # (the next one comes by the same place)
                # (up on the sill of the wall a way is not done with yet: on till it stands where the others are walked about on)
                while not here and chain[-1].b.kind == GROUND and spot(key, chain[-1].b) is None and q is not None and not ({on(q, r) for r in q.rows} - {None}) and len(chain) < 3:
                    chain.append(q)
                    q = q.next
                for one in chain:
                    if (east or north) and any(r.kind == MOVER and on(one, r) is None for r in one.rows):
                        break                       # (on to something that moves and is no part of the row: over there it is not)
                    e = Clip()
                    e.num = [at_other(paths, at, add, name, ids, j, d) for j in one.num]
                    e.rows = []
                    for r in one.rows:
                        w = Row()
                        for a in Row.__slots__:
                            setattr(w, a, getattr(r, a))
                        w.x, w.z = r.x + east * d, r.z + up
                        if r.hit >= 0 and e.num[r.hit] is None:
                            w.hit = -1
                        e.rows.append(w)
                    e.num = [0 if j is None else j for j in e.num]
                    e.sec, e.moves, e.a, e.b, e.prev, e.next, e.bot = one.sec, one.moves, e.rows[0], e.rows[-1], before, one.next if here else None, one.bot
                    if before is not None:
                        before.next = e
                    before = e
                    out.append(e)
    return out


def roomed(key, clips):
    """The ways up in one of a course's rooms, for each of the others."""
    rooms, half, before, behind, inside, rise = ROOMS[key]
    ups = []
    for c in clips:
        h = next((r for r in c.rows if r.kind == CLIMB), None)
        if h is None or c.a.kind != GROUND or c.b.kind != GROUND or c.b.y - c.a.y < rise:
            continue
        m = next((m for m in rooms if abs(h.x - m[0]) <= half and 0 <= h.y - m[1] <= 120 and 0 <= h.z - m[2] <= 230), None)
        if m is not None and c.a.z - m[2] <= inside and all(abs(r.x - m[0]) <= half + 150 and -before <= r.z - m[2] <= behind and r.kind != MOVER for r in c.rows):
            ups.append((c, m))
    out = []
    for c, m in sorted(ups, key=lambda u: u[0].sec)[:ROOMED]:
        for o in rooms:
            if o == m:
                continue
            e = Clip()
            e.num, e.rows = c.num, []
            for r in c.rows:
                w = Row()
                for a in Row.__slots__:
                    setattr(w, a, getattr(r, a))
                w.x, w.y, w.z, w.hit = r.x + o[0] - m[0], r.y + o[1] - m[1], r.z + o[2] - m[2], -1
                e.rows.append(w)
            e.sec, e.moves, e.a, e.b, e.prev, e.next, e.bot = c.sec, c.moves, e.rows[0], e.rows[-1], None, None, c.bot
            out.append(e)
    return out


def tubed(key, clips):
    """The ways through the tube that led on, for each of the other mouths."""
    out = []
    for c in clips:
        i = next((j for j, r in enumerate(c.rows) if r.kind == AIR and r.keys & K_THROWN), None)
        if i is None or any(r.kind != GROUND for r in c.rows[:i]):
            continue
        m = min(TUBES[key][1], key=lambda m: math.hypot(c.rows[i].x - m[0], c.rows[i].z - m[1]))
        run = [0.]
        for p, q in zip(c.rows[:i], c.rows[1:i + 1]):
            run.append(run[-1] + flat(p, q))
        for o in TUBES[key][1]:
            if o == m:
                continue
            e = Clip()
            e.num, e.rows = c.num, []
            for j, r in enumerate(c.rows):
                w = Row()
                for a in Row.__slots__:
                    setattr(w, a, getattr(r, a))
                # (over to the other mouth by and by, and back within the first second of the ride)
                f = run[j] / max(1., run[i]) if j <= i else max(0., 1 - (j - i) / 20)
                w.x, w.z = r.x + (o[0] - m[0]) * f, r.z + (o[1] - m[1]) * f
                e.rows.append(w)
            e.sec, e.moves, e.a, e.b, e.prev, e.next, e.bot = c.sec, c.moves, e.rows[0], e.rows[-1], None, None, c.bot
            out.append(e)
    return out


def at_other(paths, at, add, name, ids, j, d):
    """the place in the list of the part that is d further on in the row than part j (None: there is none; j itself: not of it)"""
    m = name.search(paths[j])
    if not m:
        return j
    k = ids.index(m.group(1)) + d
    if not 0 <= k < len(ids):
        return None
    p = paths[j][:m.start(1)] + ids[k] + paths[j][m.end(1):]
    return at[p] if p in at else add(p, j)


def spot(key, r):
    """the open floor a look stands on (None: none)"""
    for i, (x0, x1, z0, z1, y, far) in enumerate(OPEN.get(key, ())):
        if r.kind == GROUND and x0 <= r.x <= x1 and z0 <= r.z <= z1 and abs(r.y - y) < 25:
            return i
    return None


def carry(was, now):
    """What the bots learned about the pieces of an earlier file (score_routes.py's .tries.json) for the same pieces of a new one."""
    from score_routes import clips as parts_of
    if not os.path.exists(was + ".tries.json"):
        return
    with open(was, "rb") as f:
        old = f.read()
    with open(now, "rb") as f:
        new = f.read()
    with open(was + ".tries.json", encoding="utf-8") as f:
        tries = json.load(f)
    # (a piece's own rows are its name; the numbers of the parts in them may be others now, so those are left out)
    def name(data, c):
        o, end, out = c[1], c[2], []
        while o < end:
            out.append(data[o:o + 13])
            o += 15 + (6 if data[o + 6] == 1 else 0)
        return b"".join(out)
    by = {name(old, c): i for i, c in enumerate(parts_of(old))}
    kept = {}
    for j, c in enumerate(parts_of(new)):
        i = by.get(name(new, c))
        if i is not None and str(i) in tries:
            kept[j] = tries[str(i)]
    with open(now + ".tries.json", "w", encoding="utf-8") as f:
        json.dump(kept, f)
    print(f"   what was learned about {len(kept)} of {len(tries)} pieces is carried over")


def make(a):
    os.makedirs(a.out, exist_ok=True)
    with open(os.path.join(HERE, "sections.json"), encoding="utf-8") as f:
        sections = {s["id"]: s for s in json.load(f)}
    raw = collections.defaultdict(dict)
    for i, v in enumerate(runs(a.runs)):
        k = key_of(v["sec"])
        if k in a.maps:
            raw[k][i] = v
    for key in a.maps:
        mf = os.path.join(a.work, key + ".marks.txt")
        if not os.path.exists(mf):
            print(key, "no marks")
            continue
        stand, marks = read_marks(mf)
        for n, d in enumerate(a.bots):
            f, m = (os.path.join(d, key + e) for e in (".jsonl.gz", ".marks.txt"))
            if os.path.exists(f) and os.path.exists(m):
                raw[key].update({(n + 1) * 1000000 + i: v for i, v in enumerate(runs(f))})
                marks.update({(n + 1) * 1000000 + i: v for i, v in read_marks(m)[1].items()})
        course(key, raw[key], marks, stand, sections, a)


ALIKE = 3                                          # of the bots' own ways from one place to another, this many


def few(clips, why):
    """All of people's clips and the quickest of the bots' own from place to place (bots_runs.py: hours of them)."""
    def place(c, r):
        if r.kind == MOVER:
            return c.num[r.sup], int(r.lx // 60), int(r.ly // 60), int(r.lz // 60)
        return -1, int(r.x // 60), int(r.y // 60), int(r.z // 60)
    by = collections.defaultdict(list)
    for c in clips:
        if c.bot:
            by[place(c, c.a), place(c, c.b)].append(c)
    out = {id(c) for v in by.values() for c in sorted(v, key=lambda c: c.sec + .6 * c.moves)[:ALIKE]}
    why["ways of the bots like others"] += sum(map(len, by.values())) - len(out)
    keep = [c for c in clips if not c.bot or id(c) in out]
    for c in keep:
        if c.next is not None and c.next.bot and id(c.next) not in out:
            c.next = None
    return keep


def course(key, visits, marks, stand, sections, a):
    paths, types, how = [], [], []                  # the movers of all visits by their place in the course
    at = {}
    clips = []
    why = collections.Counter()
    exit_z = None
    for i, (movers, rows) in marks.items():
        v = visits.get(i)
        if v is None or len(rows) != len(v["c"]["t"]):
            why["visits without marks"] += 1
            continue
        exit_z = ENDS.get(key, sections[v["sec"]]["exit"])[2]
        exit_y = ENDS.get(key, sections[v["sec"]]["exit"])[1]
        num = []
        for ty, ex, _, path in movers:
            if path not in at:
                at[path] = len(paths)
                paths.append(path)
                types.append(ty)
                how.append(ex)
            num.append(at[path])
        v["c"], rows = lifted(key, v["c"], movers, rows)
        for run in pieces(v, rolled(v["c"], movers, rows), [TUBES[key][0]] if key in TUBES else CARRIED.get(key)):
            over_wheels(run, movers)
            cut = cuts_of(run, movers)
            before = None
            for c0, c1 in zip(cut, cut[1:]):
                r = run[c0:c1 + 1]
                c = Clip()
                c.rows, c.num, c.bot = r, num, bool(v.get("bot"))
                c.sec = (len(r) - 1) * STEP / 1000
                c.a, c.b = r[0], r[-1]
                same = c.a.kind == c.b.kind and c.a.sup == c.b.sup
                gone = (math.dist((c.a.lx, c.a.ly, c.a.lz), (c.b.lx, c.b.ly, c.b.lz)) if c.a.kind == MOVER
                        else math.dist((c.a.x, c.a.y, c.a.z), (c.b.x, c.b.y, c.b.z))) / 100 if same else 99   # (straight up a wall is a way)
                loose = sum(1 for x in r if x.kind == LOOSE)
                moves = 0
                was = c.a
                for x in r:
                    if x.kind in (GROUND, MOVER):
                        if (x.kind, x.sup) != (was.kind, was.sup):
                            moves += 1
                        was = x
                c.moves = moves
                if loose > 3:
                    why["on something unknown"] += 1
                    before = None
                    continue
                if any(x.ride for x in r) and sum(1 for x in r if x.kind == AIR and x.keys & K_HOLD) * STEP < HELD * 1000:
                    why["over a wheel without a hand on it"] += 1
                    before = None
                    continue
                if gone < .5 and c.sec > .3 and moves == 0:
                    why["standing about"] += 1       # (a wait: the bot has its own; the next goes on from here)
                    continue
                if any(how[num[x.sup]] != "exact" for x in r if x.kind == MOVER):
                    why["on something only watched"] += 1
                    before = None
                    continue
                c.prev, c.next = before, None
                if before is not None:
                    before.next = c
                clips.append(c)
                before = c
    if not clips:
        print(key, "no clips", dict(why))
        return
    if any(c.bot for c in clips):
        clips = few(clips, why)
    beside = MIRROR[key][3] if key in MIRROR else 0
    if key in MIRROR:
        other = mirrored(key, clips)
        clips += other
        print(f"{key}: {len(other)} clips put in the other way round as well")
    def lay(p, type):
        if p not in at:
            at[p] = len(paths)
            paths.append(p)
            types.append(type)
            how.append("exact")
        return at[p]
    if key in BOARDS:
        other = boarded(key, paths, at, lambda p: lay(p, "BeamBoard"))
        clips += other
        print(f"{key}: {len(other)} steps put in over its boards")
    other = laid(key, paths, lay)
    if other:
        clips += other
        print(f"{key}: {len(other)} ways laid by its measures")
    if key in ROWS:
        def add(p, like):
            at[p] = len(paths)
            paths.append(p)
            types.append(types[like])
            how.append(how[like])
            return at[p]
        other = rowed(key, clips, paths, at, add)
        clips += other
        print(f"{key}: {len(other)} clips put in for the other devices of a row as well")
    if key in ROOMS:
        other = roomed(key, clips)
        clips += other
        print(f"{key}: {len(other)} clips put in for the other rooms of a kind as well")
    if key in TUBES:
        other = tubed(key, clips)
        clips += other
        print(f"{key}: {len(other)} clips put in for the other mouths of its tubes as well")
    for i, c in enumerate(clips):
        c.i = i
        c.goal = c.b.kind == GROUND and c.b.z / 100 >= exit_z - 1.5 and abs(c.b.y / 100 - exit_y) < 1.5
        c.goes = next((j for j, r in enumerate(c.rows) if r.kind not in (GROUND, MOVER)), len(c.rows))
        c.run_up = sum(flat(p, q) for p, q in zip(c.rows[:c.goes], c.rows[1:c.goes])) / 100
        c.cost = c.sec + .6 * c.moves
    # the still floor people walked on: half-metre squares with their heights (cm / 10)
    floor = collections.defaultdict(set)
    for i, (movers, rows) in marks.items():
        v = visits.get(i)
        if v is None or len(rows) != len(v["c"]["t"]):
            continue
        q = v["c"]
        for x, y, z, fl, st, m in zip(q["x"], q["y"], q["z"], q["fl"], q["st"], rows):
            if m[0] == -1 and (fl or 0) & 1 and not st:
                floor[int(x // 50), int(z // 50)].add(round(y / 10))

    def walked(b, p):
        n = max(1, int(flat(b, p) // 25))
        for j in range(n + 1):
            x, y, z = (getattr(b, w) + (getattr(p, w) - getattr(b, w)) * j / n for w in "xyz")
            if not any(abs(h * 10 - y) <= 30 for dx in (-1, 0, 1) for dz in (-1, 0, 1)
                       for h in floor.get((int(x // 50) + dx, int(z // 50) + dz), ())):
                return False
        return True

    # (what the game found no floor under between a piece's end and a start: RouteCourse.WriteBarred)
    barred = set()
    for d in a.barred:
        f = os.path.join(d, key + ".barred.txt")
        if os.path.exists(f):
            with open(f, encoding="utf-8") as q:
                barred |= {tuple(map(int, l.split())) for l in q if l.strip()}
    place = lambda r: (round(r.x), round(r.y), round(r.z))

    # who may follow whom
    cell = collections.defaultdict(list)
    for c in clips:
        if c.a.kind == GROUND:
            cell[0, int(c.a.x // 120), int(c.a.z // 120)].append(c)
        else:
            cell[1, c.num[c.a.sup]].append(c)
    back = collections.defaultdict(list)
    for e in clips:
        e.succ = []
        b = e.b
        if e.goal:
            continue
        wide = b.kind == GROUND and in_mirror(key, b)
        here = spot(key, b)
        far = OPEN[key][here][5] / 100 if here is not None else 0
        if b.kind == GROUND:
            reach = 6 if wide else 3
            deep = 3
            if here is not None:
                reach = deep = int(far / 1.2) + 1
            near = [s for dx in range(-reach, reach + 1) for dz in range(-deep, deep + 1) for s in cell.get((0, int(b.x // 120) + dx, int(b.z // 120) + dz), ())]
        else:
            near = cell.get((1, e.num[b.sup]), ())
        for s in near:
            if s is e:
                continue
            p = s.a
            if s is e.next:
                e.succ.append((0., s))
                continue
            if b.kind == GROUND:
                d, dy = flat(b, p) / 100, abs(b.y - p.y) / 100
            else:
                d, dy = math.hypot(b.lx - p.lx, b.lz - p.lz) / 100, abs(b.ly - p.ly) / 100
            # (over there on a floor of the stretch: whether it goes all the way the match looks itself, RouteCourse.Over)
            both = here is not None and spot(key, p) == here
            if barred and b.kind == GROUND and place(b) + place(p) in barred:
                why["links without floor"] += 1
                continue
            if b.kind == GROUND and 1.2 < d <= (beside if wide and in_mirror(key, p) else far if both else WALK) and dy <= .35 and b.clear >= QUIET and p.clear >= QUIET \
                    and (speed(p) < 4 or s.run_up >= 1) and (wide and in_mirror(key, p) or both or walked(b, p)):
                e.succ.append((.4 + d / 3.5, s))        # (0.74 s and more: the bot walks over there itself)
                continue
            if d > 1.2 or dy > .35:
                continue
            vb, vp = speed(b), speed(p)
            cos = (b.vx * p.vx + b.vz * p.vz) / 10000 / (vb * vp) if vb > 1 and vp > 1 else 1
            if vp > 4 and s.run_up < 1 and (vb < vp - 1.5 or cos < .8):
                continue
            e.succ.append((max(0., d - .3) / 3.5 + (1 - cos) * .2, s))
        for w, s in e.succ:
            back[s.i].append((w, e))
    # seconds to the end from each clip's start, by the best chain of them
    g = [math.inf] * len(clips)
    heap = [(c.cost, c.i) for c in clips if c.goal]
    for d, i in heap:
        g[i] = d
    heapq.heapify(heap)
    while heap:
        d, i = heapq.heappop(heap)
        if d > g[i]:
            continue
        for w, e in back[i]:
            nd = d + w + e.cost
            if nd < g[e.i] - 1e-9:
                g[e.i] = nd
                heapq.heappush(heap, (nd, e.i))
    # the best from each start's neighbourhood; a clip a good deal slower than that is not worth its place
    keep = []
    for c in clips:
        if g[c.i] == math.inf:
            why["leads nowhere"] += 1
            continue
        near = [s for dx in (-1, 0, 1) for dz in (-1, 0, 1) for s in cell.get((0, int(c.a.x // 120) + dx, int(c.a.z // 120) + dz), ())] \
            if c.a.kind == GROUND else cell.get((1, c.num[c.a.sup]), ())
        here = sorted(g[s.i] for s in near if (flat(s.a, c.a) if c.a.kind == GROUND else math.hypot(s.a.lx - c.a.lx, s.a.lz - c.a.lz)) <= 120
                      and abs(s.a.y - c.a.y) < 60 or s is c)
        c.behind = g[c.i] - here[0]
        c.rank = bisect.bisect_left(here, g[c.i])
        if c.behind <= a.slack and not c.bot or c.rank < 4 or getattr(c, "steps", False):
            keep.append(c)
        else:
            why["much slower than others from there"] += 1
    # and what those go on with best: quicker ones may start beside it that they have no floor to (half of the clock tower's
    # clips led nowhere in the file, their only way on left out as a slow one, 12-24)
    had = {c.i for c in keep}
    for c in keep:
        for _, i in sorted((w + g[s.i], s.i) for w, s in c.succ if g[s.i] < math.inf)[:2]:
            if i not in had:
                had.add(i)
                keep.append(clips[i])
                why["much slower than others from there"] -= 1
                why["(kept: the way on from others)"] += 1
    keep.sort(key=lambda c: c.i)
    new = {c.i: j for j, c in enumerate(keep)}
    used = sorted({c.num[r.sup] for c in keep for r in c.rows if r.kind == MOVER} | {c.num[r.hit] for c in keep for r in c.rows if r.hit >= 0})
    mv = {m: j for j, m in enumerate(used)}
    o = bytearray(b"CFR1")
    o += struct.pack("<ffH", stand, exit_z, len(used))
    for m in used:
        for t in (paths[m], types[m]):
            b = t.encode()
            o += struct.pack("<H", len(b)) + b
    o += struct.pack("<I", len(keep))
    rows = 0
    for c in keep:
        succ = sorted((w + g[s.i], new[s.i], w) for w, s in c.succ if s.i in new)[:a.links if spot(key, c.b) is None else 2 * a.links]
        o += struct.pack("<HffBB", len(c.rows), g[c.i] - c.cost, c.behind, 1 if c.goal else 0, len(succ))
        for _, s, w in succ:
            o += struct.pack("<HB", s, min(255, round(w * 100)))
        for r in c.rows:
            rows += 1
            o += struct.pack("<hhhBBbbB", round(r.x), round(r.y), round(r.z), r.kind, r.keys, max(-100, min(100, r.mx)), max(-100, min(100, r.mz)),
                             round((r.aim or 0) % 360 / 2) % 180)
            o += struct.pack("<h", max(-1, min(320, r.clear)))
            o += struct.pack("<BB", 1 + min(253, mv[c.num[r.sup]]) if r.kind == MOVER else 0, 1 + min(253, mv[c.num[r.hit]]) if r.hit >= 0 else 0)
            if r.kind == MOVER:
                o += struct.pack("<hhh", round(r.lx), round(r.ly), round(r.lz))
    f = os.path.join(a.out, key + ".bytes")
    with open(f, "wb") as q:
        q.write(o)
    if a.tries:
        carry(os.path.join(a.tries, key + ".bytes"), f)
    first = sorted((g[c.i], c.i) for c in keep if c.a.kind == GROUND)
    x0, y0, z0 = next(sections[visits[i]["sec"]]["entry"] for i in marks if i in visits)
    low = min((c.a.z / 100 for c in keep if c.a.kind == GROUND and abs(c.a.y / 100 - y0) < 1.5), default=z0)
    entry = [c for c in keep if c.a.kind == GROUND and c.a.z / 100 < max(low, z0) + 4 and abs(c.a.y / 100 - y0) < 1.5]
    print(f"== {key}: {len(clips)} clips, {len(keep)} kept" + (f" ({sum(c.bot for c in keep)} of them the bots' own)" if any(c.bot for c in clips) else "")
          + f", {rows} rows, {len(o)} bytes; {len(used)} moving parts; left out: {dict(why)}")
    if entry:
        e = min(entry, key=lambda c: g[c.i])
        print(f"   from the entry {g[e.i]:.1f} s at best; {sum(1 for c in keep if c.goal)} ways into the end")
        line, c, n = [], e, 0
        while c is not None and n < 200:
            line.append(f"({c.a.x / 100:.0f},{c.a.y / 100:.1f},{c.a.z / 100:.0f}){'' if c.a.kind == GROUND else '*'}{'b' if c.bot else ''}{c.sec:.1f}")
            c = min((s for w, s in c.succ if s.i in new), key=lambda s: g[s.i], default=None)
            n += 1
        print("   ", " ".join(line))
    # where one can stand and wait, and how many ways on from there (places with one alone are where bots will queue)
    spots = collections.Counter()
    for c in keep:
        if c.a.kind == GROUND and c.a.clear >= 300:
            spots[round(c.a.x / 400) * 4, round(c.a.z / 400) * 4] += 1
    print("   still places with clips from them (4 m squares):", " ".join(f"({x},{z}):{n}" for (x, z), n in sorted(spots.items(), key=lambda q: q[0][1])))


HERE = os.path.dirname(os.path.abspath(__file__))


def main():
    p = argparse.ArgumentParser()
    s = p.add_subparsers(dest="cmd", required=True)
    q = s.add_parser("prep")
    q.add_argument("runs")
    q.add_argument("work")
    q = s.add_parser("check")
    q.add_argument("work")
    q = s.add_parser("make")
    q.add_argument("runs")
    q.add_argument("work")
    q.add_argument("--out", required=True)
    q.add_argument("--slack", type=float, default=4., help="s a clip may be slower than the best one from its place")
    q.add_argument("--tries", help="folder of an earlier make whose pieces were tried (score_routes.py): the same pieces keep that")
    q.add_argument("--barred", type=lambda s: s.split(","), default=[], help="folders of <key>.barred.txt: links the game found no floor under (a bench with -botRouteWhy)")
    q.add_argument("--links", type=int, default=16, help="the most pieces a piece may go on with (64 and a short bench with -botRouteWhy: to have them looked at)")
    q.add_argument("--bots", type=lambda s: s.split(","), default=[], help="folders of <key>.jsonl.gz (bots_runs.py) and <key>.marks.txt: the bots' own runs as well")
    for q in s.choices.values():
        q.add_argument("--maps", default=",".join(SIX))
    a = p.parse_args()
    a.maps = a.maps.split(",")
    {"prep": prep, "check": check, "make": make}[a.cmd](a)


if __name__ == "__main__":
    main()

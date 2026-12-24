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
import argparse, bisect, collections, gzip, heapq, json, math, os, struct, sys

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


def kinds(c, marks):
    n = len(c["t"])
    k = [0] * n
    down = False
    for i in range(n):
        st, fl, sup = c["st"][i] or 0, c["fl"][i] or 0, marks[i][0]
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


def pieces(v, marks):
    """A visit as runs of rows STEP ms apart, cut where the person was held, knocked down, fell or came back."""
    c = v["c"]
    n = len(c["t"])
    k = kinds(c, marks)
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
            if k[q] == MOVER and k[i] == k[i + 1] == MOVER and marks[i][0] == marks[i + 1][0]:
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


def cuts_of(run):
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
        elif k == MOVER and j - i >= 3:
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


# Courses built the same left and right of their middle (x 0) for a stretch, where the records know one side only: the banquet
# hall's chandeliers, two lines of ropes 5.2 m apart of which one a rank falls with its rider - which one is another every
# match. The ways there are put in the other way round as well. (lowest hips, furthest from the middle, from z on; cm)
MIRROR = {"mid_2-4": (1450, 560, 200)}
BESIDE = 6.5                                       # m: how far over a floor of that stretch one walks to the other side


def in_mirror(key, r):
    m = MIRROR.get(key)
    return m is not None and r.y > m[0] and abs(r.x) < m[1] and r.z > m[2]


def mirrored(key, clips):
    """The clips of that stretch the other way round (none on moving parts: which one is over there nobody knows)."""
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
            q.x, q.vx, q.mx, q.hit = -r.x, -r.vx, -(r.mx or 0), -1
            q.aim = -(r.aim or 0) % 360
            d.rows.append(q)
        d.num, d.sec, d.moves, d.a, d.b, d.prev, d.next = c.num, c.sec, c.moves, d.rows[0], d.rows[-1], None, None
        out[id(c)] = d
    for c in clips:
        d = out.get(id(c))
        if d is not None and c.next is not None and id(c.next) in out:
            d.next = out[id(c.next)]
            d.next.prev = d
    return list(out.values())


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
        course(key, raw[key], marks, stand, sections, a)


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
        for run in pieces(v, rows):
            over_wheels(run, movers)
            cut = cuts_of(run)
            before = None
            for c0, c1 in zip(cut, cut[1:]):
                r = run[c0:c1 + 1]
                c = Clip()
                c.rows, c.num = r, num
                c.sec = (len(r) - 1) * STEP / 1000
                c.a, c.b = r[0], r[-1]
                same = c.a.kind == c.b.kind and c.a.sup == c.b.sup
                gone = (math.dist((c.a.lx, c.a.ly, c.a.lz), (c.b.lx, c.b.ly, c.b.lz)) if c.a.kind == MOVER else flat(c.a, c.b)) / 100 if same else 99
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
    if key in MIRROR:
        other = mirrored(key, clips)
        clips += other
        print(f"{key}: {len(other)} clips put in the other way round as well")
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
        if b.kind == GROUND:
            reach = 6 if wide else 3
            near = [s for dx in range(-reach, reach + 1) for dz in range(-3, 4) for s in cell.get((0, int(b.x // 120) + dx, int(b.z // 120) + dz), ())]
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
            if b.kind == GROUND and 1.2 < d <= (BESIDE if wide and in_mirror(key, p) else WALK) and dy <= .35 and b.clear >= QUIET and p.clear >= QUIET \
                    and (speed(p) < 4 or s.run_up >= 1) and (wide and in_mirror(key, p) or walked(b, p)):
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
        if c.behind <= a.slack or c.rank < 4:
            keep.append(c)
        else:
            why["much slower than others from there"] += 1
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
        succ = sorted((w + g[s.i], new[s.i], w) for w, s in c.succ if s.i in new)[:16]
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
    first = sorted((g[c.i], c.i) for c in keep if c.a.kind == GROUND)
    x0, y0, z0 = next(sections[visits[i]["sec"]]["entry"] for i in marks if i in visits)
    low = min((c.a.z / 100 for c in keep if c.a.kind == GROUND and abs(c.a.y / 100 - y0) < 1.5), default=z0)
    entry = [c for c in keep if c.a.kind == GROUND and c.a.z / 100 < max(low, z0) + 4 and abs(c.a.y / 100 - y0) < 1.5]
    print(f"== {key}: {len(clips)} clips, {len(keep)} kept, {rows} rows, {len(o)} bytes; {len(used)} moving parts; left out: {dict(why)}")
    if entry:
        e = min(entry, key=lambda c: g[c.i])
        print(f"   from the entry {g[e.i]:.1f} s at best; {sum(1 for c in keep if c.goal)} ways into the end")
        line, c, n = [], e, 0
        while c is not None and n < 200:
            line.append(f"({c.a.x / 100:.0f},{c.a.y / 100:.1f},{c.a.z / 100:.0f}){'' if c.a.kind == GROUND else '*'}{c.sec:.1f}")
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
    for q in s.choices.values():
        q.add_argument("--maps", default=",".join(SIX))
    a = p.parse_args()
    a.maps = a.maps.split(",")
    {"prep": prep, "check": check, "make": make}[a.cmd](a)


if __name__ == "__main__":
    main()

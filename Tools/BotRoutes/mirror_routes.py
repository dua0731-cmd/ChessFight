"""The other way round, and the other rows, of what was only gone along on some stones (R1152):
python mirror_routes.py <lib folder> <out folder>

The stair hall's glass stones: seven rows of two squares, one of each two gives way, another one every match. The records know
only 26 of the 128 ways over them - nobody ever jumped straight on from the fifth row to the sixth -, and for the others no
chain of pieces was left once the squares were known: then no piece of the whole course led to its end any more, and all twelve
bots lost their way at once, wherever they were (seed 5002, t 141: 90 s of help each, two never got through; 12-24). The stones
are the same left and right of the middle (x 0), and so are the dais before them and the balcony behind: every piece over the
stones is put in the other way round as well. The rows are all alike, too: a jump from one row to the next that has fewer than
MANY pieces gets those of the other rows. Pieces that end and begin on one and the same square go on into each other.
Everything else of the file stays as it is, the old pieces with their numbers (score_routes.py goes on counting); a .tries.json
is taken along.
"""
import argparse, glob, json, math, os
from twin_routes import Clip, MOVER, STEP, read, write

GROUND = 0
MANY = 4                                            # pieces for each jump from one square to one of the next row
QUIET = 30                                          # 0.1 s: a spot that stays clear this long is one to walk to (build_routes.py)
# course: the stretch that is the same left and right (z from, z to, lowest hips; m), its squares (x from, x to, first z, side, apart, rows)
STRETCH = {"mid_2-1": ((92., 125., 15.9), (.6, 2.4, 101.05, 1.8, 2.85, 7))}
# floor all over, wherever one walks on it: the dais (middle, radius) and the balcony (x, z from, z to)
DAIS, BALCONY = (0., 92., 7.4), (7.5, 121.4, 127.8)


def square(r, s):
    """the glass square a look stands on (None: none)"""
    x0, x1, z0, side, apart, rows = s
    x, z = r[0] / 100, r[2] / 100
    if r[3] != GROUND or not x0 - .05 <= abs(x) <= x1 + .05:
        return None
    i = math.floor((z - z0 + .05) / apart)
    return (i, x > 0) if 0 <= i < rows and z <= z0 + i * apart + side + .05 else None


def open_floor(r):
    x, z = r[0] / 100, r[2] / 100
    if math.hypot(x - DAIS[0], z - DAIS[1]) < DAIS[2]:
        return 1
    return 2 if abs(x) < BALCONY[0] and BALCONY[1] < z < BALCONY[2] else 0


def pace(c, a, b):
    p, q = c.rows[a], c.rows[b]
    n = max(1, b - a) * STEP * 100
    return (q[0] - p[0]) / n, (q[2] - p[2]) / n


def mirror(f, stretch, squares, tried):
    z0, z1, low = stretch
    old = len(f.clips)
    inside = [all(r[3] != MOVER and z0 * 100 <= r[2] <= z1 * 100 and r[1] >= low * 100 for r in c.rows) for c in f.clips]
    treads = [any(square(r, squares) is not None for r in c.rows) for c in f.clips]
    twin = {}
    for i in range(old):
        if not (inside[i] and treads[i]):
            continue
        c, d = f.clips[i], Clip()
        d.i, d.togo, d.behind, d.goal, d.more = len(f.clips), c.togo, c.behind, c.goal, c.more
        d.rows = [[-r[0], r[1], r[2], r[3], r[4], -r[5], r[6], (180 - r[7]) % 180, r[8], 0, 0, None] for r in c.rows]
        d.next = []
        twin[i] = d.i
        f.clips.append(d)
        if str(i) in tried:
            tried[str(d.i)] = tried[str(i)]
    # the jumps from row to row: the other rows' pieces where a jump has only a few (a run-up on one square, off it, on the next)
    apart = round(squares[4] * 100)
    steps = {}
    for c in f.clips:
        on = [square(r, squares) for r in c.rows]
        was = [q for q, before in zip(on, [None] + on) if q is not None and q != before]
        if len(was) == 2 and on[0] == was[0] and on[-1] == was[1] and was[1][0] == was[0][0] + 1:
            steps.setdefault((was[0][1], was[1][1]), {}).setdefault(was[0][0], []).append(c)
    shifted = 0
    for (a, b), rows in steps.items():
        for row in range(squares[5] - 1):
            have = len(rows.get(row, []))
            others = sorted((c for r, cs in rows.items() if r != row for c in cs if c.i < old + len(twin)), key=lambda c: (c.more + len(c.rows) * STEP, c.i))
            for c in others[:max(0, MANY - have)]:
                off = (row - next(r for r, cs in rows.items() if c in cs)) * apart
                d = Clip()
                d.i, d.togo, d.behind, d.goal, d.more = len(f.clips), 9000., c.behind, c.goal, c.more
                d.rows = [[r[0], r[1], r[2] + off] + r[3:9] + [0, 0, None] for r in c.rows]
                d.next = []
                f.clips.append(d)
                shifted += 1
                if str(c.i) in tried:
                    tried[str(d.i)] = tried[str(c.i)]
    links = {c.i: dict(c.next) for c in f.clips}
    links = {i: {s: w / 100 for s, w in v.items()} for i, v in links.items()}

    def link(a, b, w):
        if a != b and (b not in links[a] or links[a][b] > w):
            links[a][b] = w
    for i, d in twin.items():
        for s, w in f.clips[i].next:
            if s in twin:
                link(d, twin[s], w / 100)
    # who goes on into whom now: the pieces that end or begin on the stones, on the dais before them or the balcony behind
    ends = [c for c in f.clips if not c.goal and c.rows[-1][3] == GROUND and c.rows[-1][1] >= low * 100 and z0 * 100 <= c.rows[-1][2] <= BALCONY[2] * 100]
    begins = [c for c in f.clips if c.rows[0][3] == GROUND and c.rows[0][1] >= low * 100 and z0 * 100 <= c.rows[0][2] <= BALCONY[2] * 100]
    new = set(range(old, len(f.clips)))
    more = 0
    for e in ends:
        b = e.rows[-1]
        on = square(b, squares)
        vb = pace(e, max(0, len(e.rows) - 4), len(e.rows) - 1)
        for s in begins:
            if s is e or s.i in links[e.i]:
                continue
            p = s.rows[0]
            same = on is not None and on == square(p, squares)
            if not same and e.i not in new and s.i not in new:
                continue                              # (the builder has looked at those two)
            d, dy = math.hypot(b[0] - p[0], b[2] - p[2]) / 100, abs(b[1] - p[1]) / 100
            if dy > .35 or on != square(p, squares):
                continue
            vp = pace(s, 0, min(3, len(s.rows) - 1))
            v, u = math.hypot(*vb), math.hypot(*vp)
            goes = next((j for j, r in enumerate(s.rows) if r[3] != GROUND), len(s.rows))
            run_up = sum(math.hypot(x[0] - y[0], x[2] - y[2]) for x, y in zip(s.rows[:goes], s.rows[1:goes])) / 100
            if d <= 1.2:
                cos = (vb[0] * vp[0] + vb[1] * vp[1]) / (v * u) if v > 1 and u > 1 else 1
                if u > 4 and run_up < 1 and (v < u - 1.5 or cos < .8):
                    continue
                link(e.i, s.i, max(0., d - .3) / 3.5 + (1 - cos) * .2)
                more += 1
            elif (same or open_floor(b) and open_floor(b) == open_floor(p) and d <= 3.) and min(b[8], p[8]) >= QUIET and (u < 4 or run_up >= 1):
                link(e.i, s.i, .4 + d / 3.5)          # (0.74 s and more: the bot walks over there itself)
                more += 1
    # (the best first; a piece's first way on may be better now than what its number says)
    secs = [(len(c.rows) - 1) * STEP for c in f.clips]
    moves = []
    for c in f.clips:
        n, was = 0, None
        for r in c.rows:
            if r[3] in (GROUND, MOVER):
                here = (r[3], r[9])
                n += was is not None and here != was
                was = here
        moves.append(n)
    togo = [c.togo for c in f.clips]
    for _ in range(60):
        some = False
        for c in f.clips:
            if c.goal:
                continue
            for s, w in links[c.i].items():
                g = w + secs[s] + .6 * moves[s] + togo[s]
                if g < togo[c.i] - .01:
                    togo[c.i] = g
                    some = True
        if not some:
            break
    for c in f.clips:
        c.togo = togo[c.i]
        here = sorted(links[c.i].items(), key=lambda x: x[1] + secs[x[0]] + .6 * moves[x[0]] + togo[x[0]])
        c.next = [(s, min(255, round(w * 100))) for s, w in here[:48]]
    return len(twin), shifted, more


def main():
    a = argparse.ArgumentParser()
    a.add_argument("lib")
    a.add_argument("out")
    a = a.parse_args()
    os.makedirs(a.out, exist_ok=True)
    for path in sorted(glob.glob(os.path.join(a.lib, "*.bytes"))):
        key = os.path.basename(path)[:-6]
        data = open(path, "rb").read()
        tries = path + ".tries.json"
        tried = json.load(open(tries)) if os.path.exists(tries) else {}
        if key in STRETCH:
            f = read(data)
            old = len(f.clips)
            n, shifted, more = mirror(f, *STRETCH[key], tried)
            data = write(f)
            read(data)
            print(f"== {key}: {old} pieces, {n} put in the other way round, {shifted} for other rows, {more} new links beside theirs; the longest list of next ones {max(len(c.next) for c in f.clips)}")
        open(os.path.join(a.out, key + ".bytes"), "wb").write(data)
        if tried:
            json.dump(tried, open(os.path.join(a.out, key + ".bytes.tries.json"), "w"))


if __name__ == "__main__":
    main()

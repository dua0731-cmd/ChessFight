"""A course's routes after a wall was put in it (R1177): python detour_routes.py <course>.bytes <out>.bytes

The grand stair hall's central landing got a podium and a wall across its right side (StairHallVault.Podium, Wall), and the
records are from before them: people cut straight across. Until there are records of the new landing, the pieces that go
through either are taken out, and the way round the wall's west end is put in as plain runs on the floor (four lanes, from
seven places along the stair's head), joined to the pieces before and after by build_routes.py's rules. Every other piece
stays as it is, but numbers move up where one went; the seconds to the end are counted again over the landing's pieces.
"""
import argparse, math
from twin_routes import Clip, MOVER, STEP, read, write

GROUND = 0
WALLS = [(8.05, 14.0, 51.15, 57.7), (-6.0, 8.05, 57.0, 57.7)]      # x0, x1, z0, z1 (StairHallVault.Podium, Wall)
TOP, BODY = 8 + 1.7 + .5, .3                                       # hips over this pass; the pawn's half width
QUEEN = (0., 63., 1.3 + .4)
LANDING = (-14.5, 16.5, 50.5, 69.5, 7.6, 11.)                      # where pieces are joined anew
FLOOR, PACE = 827, 3.3                                             # hips (cm), m/s of a held sprint
FROM = [-6., -4., -2., 0., 2., 4., 6.]
LANES = [(-7.0, 60.0), (-7.8, 60.5), (-8.8, 59.6), (-10.0, 60.9)]  # x round the wall's end, z past the queen
TO = (8.6, 63.6)


def through(a, b, tall=None):
    """Whether the straight line between two places (m) goes into a wall."""
    n = max(1, int(math.dist(a, b) / .05))
    for i in range(n + 1):
        x, z = (p + (q - p) * i / n for p, q in zip(a, b))
        if any(x0 - BODY < x < x1 + BODY and z0 - BODY < z < z1 + BODY for x0, x1, z0, z1 in WALLS):
            return True
    return False


def at(r):
    return r[0] / 100, r[2] / 100


def blocked(c):
    return any(min(r[1], s[1]) / 100 < TOP and through(at(r), at(s)) for r, s in zip(c.rows, c.rows[1:]))


def on_landing(r):
    x0, x1, z0, z1, y0, y1 = LANDING
    return x0 < r[0] / 100 < x1 and z0 < r[2] / 100 < z1 and y0 < r[1] / 100 < y1


def rounded(p, times=3):
    """The corners cut (Chaikin), the ends kept."""
    for _ in range(times):
        q = [p[0]]
        for a, b in zip(p, p[1:]):
            q += [tuple(u * .75 + v * .25 for u, v in zip(a, b)), tuple(u * .25 + v * .75 for u, v in zip(a, b))]
        p = q + [p[-1]]
    return p


def looks(line):
    """A line on the floor (m) as looks STEP s apart at a sprint."""
    step, left, out = PACE * STEP, 0., []
    for a, b in zip(line, line[1:]):
        d = math.dist(a, b)
        if d < 1e-6:
            continue
        ux, uz = (b[0] - a[0]) / d, (b[1] - a[1]) / d
        s = left
        while s < d:
            aim = round(math.degrees(math.atan2(ux, uz)) % 360 / 2) % 180
            out.append([round((a[0] + ux * s) * 100), FLOOR, round((a[1] + uz * s) * 100), GROUND, 1, round(ux * 100), round(uz * 100), aim, 300, 0, 0, None])
            s += step
        left = s - d
    return out


def runs():
    """The new pieces' looks: from the stair's head to the wall's end, a lane each; round it; past the queen to the foot."""
    out = []

    def add(line, cuts):
        r = looks(rounded(line))
        marks = [min(range(len(r)), key=lambda i: math.dist(at(r[i]), p)) for p in cuts]
        for a, b in zip([0] + marks, marks + [len(r) - 1]):
            if b - a >= 4:
                out.append(r[a:b + 1])
    for k, (x, z) in enumerate(LANES):
        for i, f in enumerate(FROM):
            if (i + k) % 2 == 0:
                add([(f, 53.1), (x + 1.2, 55.0), (x, 56.6)], [])
        add([(x, 56.6), (x, 59.0), (x + 2.6, z), (0., z), (3.4, z + .3), TO], [(x + 1.2, 59.6), (1.2, z)])
    return out


def main():
    p = argparse.ArgumentParser()
    p.add_argument("book")
    p.add_argument("out")
    p = p.parse_args()
    f = read(open(p.book, "rb").read())
    old = len(f.clips)
    gone = {c.i for c in f.clips if blocked(c)}
    kept = [c for c in f.clips if c.i not in gone]
    number = {c.i: j for j, c in enumerate(kept)}
    links = [{number[s]: w for s, w in c.next if s in number} for c in kept]
    usual = sorted(c.more for c in kept if any(on_landing(r) for r in c.rows))
    for rows in runs():
        c = Clip()
        c.rows, c.next, c.goal, c.behind, c.more, c.togo = rows, [], 0, 0., usual[len(usual) // 2], math.inf
        kept.append(c)
        links.append({})
    for j, c in enumerate(kept):
        c.i = j
    assert not any(blocked(c) for c in kept)
    assert all(math.dist(at(r), QUEEN[:2]) > QUEEN[2] for c in kept[old - len(gone):] for r in c.rows)

    def pace(c, a, b):
        n = max(1, b - a) * STEP
        return tuple((c.rows[b][q] - c.rows[a][q]) / 100 / n for q in (0, 2))
    begins = [c for c in kept if c.rows[0][3] == GROUND and on_landing(c.rows[0])]
    cut = 0
    for c in kept:
        e = c.rows[-1]
        if c.goal or e[3] != GROUND or not on_landing(e):
            continue
        for s in list(links[c.i]):                    # (a walk from one to the other that the wall is in now)
            b = kept[s].rows[0]
            if b[3] == GROUND and through(at(e), at(b)):
                del links[c.i][s]
                cut += 1
        vb = pace(c, max(0, len(c.rows) - 4), len(c.rows) - 1)
        for s in begins:
            b = s.rows[0]
            d, dy = math.dist(at(e), at(b)), abs(e[1] - b[1]) / 100
            if s is c or s.i in links[c.i] or dy > .35 or d > 3 or through(at(e), at(b)):
                continue
            vp = pace(s, 0, min(3, len(s.rows) - 1))
            u, v = math.hypot(*vb), math.hypot(*vp)
            cos = (vb[0] * vp[0] + vb[1] * vp[1]) / (u * v) if u > 1 and v > 1 else 1
            if d <= 1.2:
                w = max(0., d - .3) / 3.5 + (1 - cos) * .2
            elif v < 4:
                w = .4 + d / 3.5
            else:
                continue
            links[c.i][s.i] = min(255, round(w * 100))

    def cost(c):
        n, was = 0, None
        for r in c.rows:
            if r[3] in (GROUND, MOVER):
                n += was is not None and (r[3], r[9]) != was
                was = r[3], r[9]
        return (len(c.rows) - 1) * STEP + .6 * n
    costs = [cost(c) for c in kept]
    # The seconds to the end again for the pieces on the landing and before it; past it nothing changed.
    before = {c.i: c.togo for c in kept}
    early = [c for c in kept if not c.goal and (c.rows[-1][2] < 6950 and c.rows[-1][1] < 1000)]
    for c in early:
        c.togo = math.inf
    for _ in range(200):
        some = False
        for c in early:
            g = min((w / 100 + costs[s] + kept[s].togo for s, w in links[c.i].items()), default=math.inf)
            if g < c.togo - 1e-4:
                c.togo, some = g, True
        if not some:
            break
    dead = {c.i for c in kept if c.togo == math.inf}
    live = [c for c in kept if c.i not in dead]
    again = {c.i: j for j, c in enumerate(live)}
    for c in live:
        c.next = sorted(((again[s], w) for s, w in links[c.i].items() if s in again),
                        key=lambda x: x[1] / 100 + cost(live[x[0]]) + live[x[0]].togo)[:16]
    grow = [c.togo - before[c.i] for c in live if before[c.i] != math.inf and c in early]
    # how much slower a piece is than the best from its place
    for c in live:
        if c in early and c.rows[0][3] == GROUND:
            g = [cost(s) + s.togo for s in live if s.rows[0][3] == GROUND and math.dist(at(s.rows[0]), at(c.rows[0])) <= 1.2 and abs(s.rows[0][1] - c.rows[0][1]) < 60]
            c.behind = cost(c) + c.togo - min(g)
    f.clips = live
    data = write(f)
    read(data)
    open(p.out, "wb").write(data)
    print(f"{old} pieces, {len(gone)} through the wall taken out, {len(kept) - old + len(gone)} put in, {len(dead)} left without a way on dropped, "
          f"{cut} links through it cut; {len(live)} now; the way from before the landing longer by {sorted(grow)[len(grow) // 2]:.1f} s (median)")


if __name__ == "__main__":
    main()

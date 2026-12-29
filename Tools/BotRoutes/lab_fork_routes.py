"""The alchemy lab's routes after its pressure fork was laid out in one line (R1122, 12-28): python lab_fork_routes.py <mid_2-7>.bytes <out>.bytes

The cooling tank went from beside the way to between the forked landing and the exit, and the east steam jumps come down a
little further on along the top deck. Every piece up there is laid by laid.py (no record gets that far), so the old ones are
taken out - whatever has a look on that floor - and laid.py's are put in; the pieces up to the east steam jumps stay as they
are, and go on into the new throws. The seconds to the end are counted again for all.
"""
import argparse, heapq, math
import laid
from twin_routes import Clip, STEP, read, write

UP = 1700                                                             # hips (cm): the top deck's floor and on
EAST = [(18.5, 13.2, 35.6), (18.5, 13.2, 39.2)]                       # the east steam jumps


def rows_of(way):
    """laid.py's looks as the file has them (build_routes.py: laid, course)"""
    out = []
    for i, (x, y, z, kind, keys, v, clear, *on) in enumerate(way):
        assert not on
        (x0, _, z0), (x1, _, z1) = way[max(0, i - 1)][:3], way[min(len(way) - 1, i + 1)][:3]
        d = math.hypot(x1 - x0, z1 - z0)
        ux, uz = ((x1 - x0) / d, (z1 - z0) / d) if d > 1 else (0, 1)
        out.append([round(x), round(y), round(z), kind, keys, round(ux * 100), round(uz * 100), round(math.degrees(math.atan2(ux, uz)) % 360 / 2) % 180, clear, 0, 0, None])
    return out


def pace(c, a, b):
    n = max(1, b - a) * STEP
    return tuple((c.rows[b][q] - c.rows[a][q]) / 100 / n for q in (0, 2))


def main():
    p = argparse.ArgumentParser()
    p.add_argument("book")
    p.add_argument("out")
    p = p.parse_args()
    f = read(open(p.book, "rb").read())
    old = len(f.clips)
    kept = [c for c in f.clips if all(r[1] < UP for r in c.rows)]
    number = {c.i: j for j, c in enumerate(kept)}
    links = [{number[s]: w for s, w in c.next if s in number} for c in kept]
    first = len(kept)
    for way in laid.fork(EAST):
        c = Clip()
        c.rows, c.next, c.behind, c.more, c.togo = rows_of(way), [], 0., 1.4, math.inf
        c.goal = int(c.rows[-1][2] >= 7850)
        kept.append(c)
        links.append({})
    for j, c in enumerate(kept):
        c.i = j
    for c in kept:
        e = c.rows[-1]
        if c.goal or (c.i < first and not 1300 < e[1] < 1400) or e[3] != laid.GROUND:
            continue
        for s in kept[first:]:
            b = s.rows[0]
            d, dy = math.hypot(b[0] - e[0], b[2] - e[2]) / 100, abs(b[1] - e[1]) / 100
            if s is c or d > .7 or dy > .4:
                continue
            u, v = pace(c, max(0, len(c.rows) - 4), len(c.rows) - 1), pace(s, 0, min(3, len(s.rows) - 1))
            nu, nv = math.hypot(*u), math.hypot(*v)
            cos = (u[0] * v[0] + u[1] * v[1]) / (nu * nv) if nu > 1 and nv > 1 else 1
            links[c.i][s.i] = min(255, round((max(0., d - .3) / 3.5 + (1 - cos) * .2) * 100))
    cost = [(len(c.rows) - 1) * STEP + .6 * sum(1 for a, b in zip(c.rows, c.rows[1:]) if a[3] != b[3] and b[3] == laid.MOVER) for c in kept]
    go = [math.inf] * len(kept)                                       # s from a piece's start to the end
    back = [[] for _ in kept]
    for i, l in enumerate(links):
        for s, w in l.items():
            back[s].append((i, w / 100))
    heap = [(cost[c.i], c.i) for c in kept if c.goal]
    for d, i in heap:
        go[i] = d
    heapq.heapify(heap)
    while heap:
        d, i = heapq.heappop(heap)
        if d > go[i]:
            continue
        for e, w in back[i]:
            if d + w + cost[e] < go[e] - 1e-9:
                go[e] = d + w + cost[e]
                heapq.heappush(heap, (go[e], e))
    lost = [i for i, g in enumerate(go) if g == math.inf]
    live = [c for c in kept if go[c.i] < math.inf]
    again = {c.i: j for j, c in enumerate(live)}
    for c in live:
        c.next = sorted(((again[s], w) for s, w in links[c.i].items() if s in again), key=lambda x: x[1] / 100 + go[live[x[0]].i])[:16]
        c.togo = go[c.i] - cost[c.i]
        if c.i >= first:
            a = c.rows[0]
            c.behind = go[c.i] - min(go[s.i] for s in live if math.hypot(s.rows[0][0] - a[0], s.rows[0][2] - a[2]) <= 120 and abs(s.rows[0][1] - a[1]) < 60)
    f.clips = live
    data = write(f)
    read(data)
    open(p.out, "wb").write(data)
    print(f"{old} pieces, {old - first} of the old fork taken out, {len(kept) - first} put in, {len(lost)} without a way on dropped "
          f"({sum(i >= first for i in lost)} of the new); {len(live)} now; {min(go[c.i] for c in live if c.rows[0][2] < 400):.1f} s from the entry at best")


if __name__ == "__main__":
    main()

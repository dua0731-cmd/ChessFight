"""The royal wardrobe's routes after its two lanes were made to meet (R1202): python wardrobe_fork_routes.py <late_3-4>.bytes <out>.bytes

The records are from before the tray and the cushion between the chests: people went from hat box to hat box straight up the
east lane and over the old scepter into the third chest. Until there are records of the new places, the pieces over what is no
longer there are taken out and the new way is put in by calculation: hat boxes 2 and 3, the tray past the jar and the scent
bottle, hat box 6 into the second chest; out through its north door onto the porch, along the slantwise scepter, over the
cushion, hat box 9 into the third chest. The jumps are the records' own from hat box to hat box, turned and drawn to length.
Only the east lane: the west's second chest has had no piece to begin with (its wall is climbed past the staff).
The places are RoyalWardrobeRules.Meets.cs's; every other piece stays as it is, but numbers move up where one went; the
seconds to the end are counted again up to the third chest.
"""
import argparse, math
from detour_routes import at, rounded
from twin_routes import Clip, MOVER, STEP, read, write

GROUND, AIR = 0, 2
FLOOR, PACE = 746, 3.3                                                # hips (cm) over the chests, m/s of a held sprint
RUN = .78                                                             # m of floor a jump starts before the rim
SHAFT_UP, SHAFT_PACE = 25, 2.6                                        # the scepter's top over the floors (cm); m/s along it
PADS = {2: (7.3, 35.2), 3: (5.75, 37.85), 6: (5.6, 44.7), 9: (4.72, 63.25)}
OLD = [(35.32, 46.9), (56.0, 65.6)]                                   # z the east lane's old hat boxes and scepter lay over
HOPS = (574, 836, 437, 643)                                           # records' jumps from one old hat box to the next
SCEPTER = ((7.0, 57.75), -56.4, 6.25)                                 # RoyalWardrobeRules.ScepterX0/Z0, ScepterYaw, ScepterLong (east)
CUT = 55.7                                                            # the second chest's pieces end here, before its north door


def in_old(r):
    return r[0] > 0 and r[1] < 1100 and any(a < r[2] / 100 < b for a, b in OLD)


def looks(line, pace=PACE, up=0, part=0):
    """A line (m) as looks STEP s apart, on the floor or on a part."""
    step, left, out = pace * STEP, 0., []
    for a, b in zip(line, line[1:]):
        d = math.dist(a, b)
        if d < 1e-6:
            continue
        ux, uz = (b[0] - a[0]) / d, (b[1] - a[1]) / d
        s = left
        while s < d:
            aim = round(math.degrees(math.atan2(ux, uz)) % 360 / 2) % 180
            out.append([round((a[0] + ux * s) * 100), FLOOR + up, round((a[1] + uz * s) * 100), MOVER if part else GROUND, 1, round(ux * 100), round(uz * 100), aim,
                        -1 if part else 300, part, 0, (0, 0, 0) if part else None])
            s += step
        left = s - d
    return out


def leave(middle, radius, a, b):
    """The place on the way from a to b (m) RUN before the rim of a round floor."""
    d = math.dist(a, b)
    ux, uz = (b[0] - a[0]) / d, (b[1] - a[1]) / d
    s = 0.
    while math.dist((a[0] + ux * s, a[1] + uz * s), middle) < radius:
        s += .01
    return a[0] + ux * (s - RUN), a[1] + uz * (s - RUN)


def jump(rows, a, b):
    """A record's jump laid from a to b (m), with no more of its run-up than fits before the rim."""
    off = next(k for k, r in enumerate(rows) if r[3] == AIR) - 1
    rows = rows[next(k for k in range(off + 1) if math.dist(at(rows[k]), at(rows[off])) <= RUN - .1):]
    p, q = at(rows[0]), at(rows[-1])
    turn = math.atan2(b[0] - a[0], b[1] - a[1]) - math.atan2(q[0] - p[0], q[1] - p[1])
    size = math.dist(a, b) / math.dist(p, q)
    c, s = math.cos(turn), math.sin(turn)

    def lay(x, z):
        return x * c + z * s, z * c - x * s
    out = []
    for r in rows:
        x, z = lay((r[0] / 100 - p[0]) * size, (r[2] / 100 - p[1]) * size)
        mx, mz = lay(r[5], r[6])
        aim = round((r[7] * 2 + math.degrees(turn)) % 360 / 2) % 180
        out.append([round((a[0] + x) * 100), r[1], round((a[1] + z) * 100), r[3], r[4], max(-100, min(100, round(mx))), max(-100, min(100, round(mz))), aim, r[8], 0, 0, None])
    return out


def pieces(f, part):
    """The new pieces' looks, in the order one goes them; every place is hit by several, a little apart."""
    out = []
    hops = [f.clips[i].rows for i in HOPS]
    (sx, sz), yaw, long = SCEPTER
    ux, uz = math.sin(math.radians(yaw)), math.cos(math.radians(yaw))

    def along(u):
        return sx + u * ux, sz + u * uz
    for k, h in enumerate(hops):
        o = (k - 1.5) * .12
        tray = (3.25 + o, 39.55)
        off = leave((0., 41.2), 4.4, (3.35 + o, 42.2), (5.6, 44.6))
        inside, door = (6.95 + o, 47.15), (7.5 + o * .5, 57.0)
        out += [jump(h, (7.35, 34.95), (5.8, 37.75)), jump(h, (5.8, 37.75), tray), looks(rounded([tray, (3.35 + o, 41.2), (3.35 + o, 42.2), off])),
                jump(h, off, (5.55, 44.6)), jump(h, (5.55, 44.6), inside)]
        out.append(looks(rounded([(7.45 + o, CUT - .3), door, (7.5 + o * .5, 57.6), along(.15)]), 2.8))
        out.append(looks([along(.15), along(long + .35)], SHAFT_PACE, SHAFT_UP, part))
        edge = leave((0., 62.4), 2.6, (.95, 62.4 + o * .5), (4.72, 63.25))
        out.append(looks(rounded([along(long + .35), (.95, 61.95), (.95, 62.4 + o * .5), edge]), 2.6))
        out += [jump(h, edge, (4.72, 63.25)), jump(h, (4.72, 63.25), (6.3 + o * .5, 65.75))]
    return out


def main():
    p = argparse.ArgumentParser()
    p.add_argument("book")
    p.add_argument("out")
    p = p.parse_args()
    f = read(open(p.book, "rb").read())
    old = len(f.clips)
    part = [n for n, _ in f.parts].index("Content/RW scepter E") + 1
    new = pieces(f, part)
    shaft = {c.i for c in f.clips if any(r[3] == MOVER and r[9] == part for r in c.rows)}
    # Pieces that end on the old scepter end at the door now; the rest over what is gone go.
    gone, short = set(), 0
    for c in f.clips:
        if not any(in_old(r) for r in c.rows) and c.i not in shaft:
            continue
        keep = next((k for k, r in enumerate(c.rows) if r[2] / 100 > CUT or r[3] == MOVER), len(c.rows)) if c.i in shaft and c.rows[0][2] / 100 < CUT - 1 else 0
        if keep >= 5:
            c.rows, c.next = c.rows[:keep], []
            short += 1
        else:
            gone.add(c.i)
    kept = [c for c in f.clips if c.i not in gone]
    number = {c.i: j for j, c in enumerate(kept)}
    links = [{number[s]: w for s, w in c.next if s in number} for c in kept]
    usual = sorted(c.more for c in kept if any(r[0] > 0 and 2500 < r[2] < 7000 for r in c.rows))
    first = len(kept)
    for rows in new:
        c = Clip()
        c.rows, c.next, c.goal, c.behind, c.more, c.togo = rows, [], 0, 0., usual[len(usual) // 2], math.inf
        kept.append(c)
        links.append({})
    for j, c in enumerate(kept):
        c.i = j

    def pace(c, a, b):
        n = max(1, b - a) * STEP
        return tuple((c.rows[b][q] - c.rows[a][q]) / 100 / n for q in (0, 2))

    def near(r):
        return r[0] > 0 and 3200 < r[2] < 7000 and 600 < r[1] < 900
    begins = [c for c in kept if near(c.rows[0]) and c.rows[0][3] != AIR]
    for c in kept:
        e = c.rows[-1]
        if c.goal or e[3] == AIR or not near(e):
            continue
        vb = pace(c, max(0, len(c.rows) - 4), len(c.rows) - 1)
        for s in begins:
            if max(c.i, s.i) < first and c.next:       # (two old pieces: as they were)
                continue
            b = s.rows[0]
            d, dy = math.dist(at(e), at(b)), abs(e[1] - b[1]) / 100
            if s is c or s.i in links[c.i] or dy > .4 or d > .7:
                continue
            vp = pace(s, 0, min(3, len(s.rows) - 1))
            u, v = math.hypot(*vb), math.hypot(*vp)
            cos = (vb[0] * vp[0] + vb[1] * vp[1]) / (u * v) if u > 1 and v > 1 else 1
            links[c.i][s.i] = min(255, round((max(0., d - .3) / 3.5 + (1 - cos) * .2) * 100))

    def cost(c):
        n, was = 0, None
        for r in c.rows:
            if r[3] in (GROUND, MOVER):
                n += was is not None and (r[3], r[9]) != was
                was = r[3], r[9]
        return (len(c.rows) - 1) * STEP + .6 * n
    costs = [cost(c) for c in kept]
    before = {c.i: c.togo for c in kept}
    early = [c for c in kept if not c.goal and c.rows[-1][2] < 6640]
    for c in early:
        c.togo = math.inf
    for _ in range(400):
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
        c.next = sorted(((again[s], w) for s, w in links[c.i].items() if s in again), key=lambda x: x[1] / 100 + cost(live[x[0]]) + live[x[0]].togo)[:16]
    grow = [c.togo - before[c.i] for c in live if before[c.i] != math.inf and c in early]
    for c in live:
        if c in early and c.rows[0][3] == GROUND:
            g = [cost(s) + s.togo for s in live if s.rows[0][3] == GROUND and math.dist(at(s.rows[0]), at(c.rows[0])) <= 1.2 and abs(s.rows[0][1] - c.rows[0][1]) < 60]
            c.behind = cost(c) + c.togo - min(g)
    f.clips = live
    data = write(f)
    read(data)
    open(p.out, "wb").write(data)
    lost = [c.i for c in kept if c.i in dead]
    print(f"{old} pieces, {len(gone)} over what is gone taken out, {short} cut short at the door, {len(new)} put in, {len(dead)} left without a way on dropped "
          f"({sum(i >= first for i in lost)} of the new); {len(live)} now; the way longer by {sorted(grow)[len(grow) // 2]:.1f} s (median)")


if __name__ == "__main__":
    main()

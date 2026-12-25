"""One moving part for another just like it (R1152): python twin_routes.py <lib folder> <out folder> [--only couple]

The banquet hall's four waiters go one behind the other, each with the same tray and the same tower of plates. A piece was
gone along on one of them, so a bot with that piece in mind waited for that very one - 13 s, or 26 s once the procession is
slow - while the other three went by (12-24). Here every piece that rides one of them is put in for the others as well, and
goes on into the pieces that begin on the same one, whichever the record was on. Everything else of the file stays as it is,
the old pieces with their numbers (score_routes.py goes on counting); a .tries.json is taken along.

The same for the hall's seven couples: one after another stands still before the dais, every 6.7 s, and three of them had
been gone along on - bots stood there 90 s where a person takes 12 (12-24). --only: just the group with that in its name, for
a file that has the others' already.
"""
import argparse, glob, json, math, os, re, struct

TWINS = {"mid_2-4": [(r"BH waiter (\d+)$", 4), (r"BH couple (\d+)$", 7)]}   # course: the parts' names with their number in the brackets, how many
MOVER = 1
STEP = .05


class Clip:
    pass


def read(data):
    f = Clip()
    f.mark = data[:4]
    f.head = data[4:12]
    o = 12

    def text():
        nonlocal o
        n, = struct.unpack_from("<H", data, o)
        o += 2 + n
        return data[o - n:o].decode()
    n, = struct.unpack_from("<H", data, o)
    o += 2
    f.parts = [(text(), text()) for _ in range(n)]
    n, = struct.unpack_from("<I", data, o)
    o += 4
    f.clips = []
    for i in range(n):
        c = Clip()
        c.i = i
        rows, c.togo, c.behind, c.goal, k = struct.unpack_from("<HffBB", data, o)
        o += struct.calcsize("<HffBB")
        c.next = []
        for _ in range(k):
            c.next.append(struct.unpack_from("<HB", data, o))
            o += 3
        c.more = 0.
        if f.mark == b"CFR2":
            c.more, = struct.unpack_from("<f", data, o)
            o += 4
        c.rows = []
        for _ in range(rows):
            r = list(struct.unpack_from("<hhhBBbbBhBB", data, o))
            o += 15
            r.append(struct.unpack_from("<hhh", data, o) if r[3] == MOVER else None)
            o += 6 if r[3] == MOVER else 0
            c.rows.append(r)
        f.clips.append(c)
    assert o == len(data)
    return f


def write(f):
    o = bytearray(b"CFR2") + f.head + struct.pack("<H", len(f.parts))
    for pair in f.parts:
        for t in pair:
            b = t.encode()
            o += struct.pack("<H", len(b)) + b
    o += struct.pack("<I", len(f.clips))
    for c in f.clips:
        o += struct.pack("<HffBB", len(c.rows), c.togo, c.behind, c.goal, len(c.next))
        for s, w in c.next:
            o += struct.pack("<HB", s, w)
        o += struct.pack("<f", c.more)
        for r in c.rows:
            o += struct.pack("<hhhBBbbBhBB", *r[:11])
            if r[3] == MOVER:
                o += struct.pack("<hhh", *r[11])
    return bytes(o)


def main():
    a = argparse.ArgumentParser()
    a.add_argument("lib")
    a.add_argument("out")
    a.add_argument("--only", default="")
    a = a.parse_args()
    os.makedirs(a.out, exist_ok=True)
    for path in sorted(glob.glob(os.path.join(a.lib, "*.bytes"))):
        key = os.path.basename(path)[:-6]
        data = open(path, "rb").read()
        tries = path + ".tries.json"
        tried = json.load(open(tries)) if os.path.exists(tries) else {}
        if key in TWINS:
            f = read(data)
            old = len(f.clips)
            for name, count in TWINS[key]:
                if a.only in name:
                    twins(f, re.compile(name), count, tried)
            data = write(f)
            read(data)
            print(f"== {key}: {old} pieces, {len(f.clips)} with the twins'; {sum(len(c.next) for c in f.clips)} links")
        open(os.path.join(a.out, key + ".bytes"), "wb").write(data)
        if tried:
            json.dump(tried, open(os.path.join(a.out, key + ".bytes.tries.json"), "w"))


def twins(f, name, count, tried):
    # the group's parts by number; one that no piece knows yet is put in
    num = {}
    for j, (p, t) in enumerate(f.parts):
        m = name.search(p)
        if m:
            num[j] = int(m.group(1))
    if not num:
        return
    first = next(iter(num))
    for k in range(1, count + 1):
        if k not in num.values():
            p, t = f.parts[first]
            m = name.search(p)
            num[len(f.parts)] = k
            f.parts.append((p[:m.start(1)] + str(k) + p[m.end(1):], t))
    part = {k: j for j, k in num.items()}

    def shifted(j, s):
        return part[(num[j] - 1 + s) % count + 1] if j in num else j
    rides = [any(r[3] == MOVER and r[9] - 1 in num for r in c.rows) for c in f.clips]
    old = len(f.clips)
    clone = {(i, 0): i for i in range(old)}
    for i in range(old):
        if not rides[i]:
            continue
        for s in range(1, count):
            c, d = f.clips[i], Clip()
            d.i, d.togo, d.behind, d.goal, d.more = len(f.clips), c.togo, c.behind, c.goal, c.more
            d.rows = [r[:9] + [shifted(r[9] - 1, s) + 1 if r[9] else 0, shifted(r[10] - 1, s) + 1 if r[10] else 0, r[11]] for r in c.rows]
            d.next = []
            clone[i, s] = d.i
            f.clips.append(d)
            if str(i) in tried:
                tried[str(d.i)] = tried[str(i)]

    def on(r):
        return r[9] - 1 if r[3] == MOVER and r[9] - 1 in num else None

    def pace(c, a, b):
        p, q = c.rows[a], c.rows[b]
        p, q = (p[11], q[11]) if p[3] == q[3] == MOVER and p[9] == q[9] else (p, q)
        n = max(1, b - a) * STEP * 100
        return (q[0] - p[0]) / n, (q[2] - p[2]) / n
    begins = {}                                       # the pieces that begin on one of them, old numbers
    for i in range(old):
        j = on(f.clips[i].rows[0])
        if j is not None:
            begins.setdefault(j, []).append(i)
    links = {i: {} for i in range(len(f.clips))}

    def link(a, b, w):
        if a != b and (b not in links[a] or links[a][b] > w):
            links[a][b] = w
    for i in range(old):
        c = f.clips[i]
        end = on(c.rows[-1])
        for s, w in c.next:
            start = on(f.clips[s].rows[0])
            for k in range(count if rides[i] else 1):
                me = clone[i, k]
                if start is not None:
                    link(me, clone[s, k], w)          # (over on the same one)
                elif rides[s]:
                    for q in range(count):
                        link(me, clone[s, q], w)      # (from the floor: whichever comes)
                else:
                    link(me, s, w)
        if end is None or c.goal:
            continue
        # on from here into what was gone along on another one of them (as build_routes.py joins two on one part)
        last = c.rows[-1][11]
        vb = pace(c, max(0, len(c.rows) - 4), len(c.rows) - 1)
        for j, list_ in begins.items():
            if j == end:
                continue
            by = (num[end] - num[j]) % count          # (their waiter shifted by this is ours)
            for s in list_:
                p = f.clips[s].rows[0][11]
                d, dy = math.hypot(last[0] - p[0], last[2] - p[2]) / 100, abs(last[1] - p[1]) / 100
                if d > 1.2 or dy > .35:
                    continue
                vp = pace(f.clips[s], 0, min(3, len(f.clips[s].rows) - 1))
                b, v = math.hypot(*vb), math.hypot(*vp)
                cos = (vb[0] * vp[0] + vb[1] * vp[1]) / (b * v) if b > 1 and v > 1 else 1
                if v > 4 and (b < v - 1.5 or cos < .8):
                    continue
                w = min(255, round((max(0., d - .3) / 3.5 + (1 - cos) * .2) * 100))
                for k in range(count):
                    link(clone[i, k], clone[s, (by + k) % count], w)
    # (the best first; a piece's first way on may be better now than what its number says)
    secs = [(len(c.rows) - 1) * STEP for c in f.clips]
    moves = []
    for c in f.clips:
        n, was = 0, None
        for r in c.rows:
            if r[3] in (0, MOVER):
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
                g = w / 100 + secs[s] + .6 * moves[s] + togo[s]
                if g < togo[c.i] - .01:
                    togo[c.i] = g
                    some = True
        if not some:
            break
    for c in f.clips:
        c.togo = togo[c.i]
        c.next = sorted(links[c.i].items(), key=lambda x: x[1] / 100 + secs[x[0]] + .6 * moves[x[0]] + togo[x[0]])[:48]


if __name__ == "__main__":
    main()

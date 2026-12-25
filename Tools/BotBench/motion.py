"""How the bots move, beside how people move on the same course (R1152): python motion.py <run folder>... [--people people_runs.jsonl.gz]

Reads trace.bin.gz of runs made with --extra "-botHostBenchTrace" (BenchTrace.cs), and the people's runs made by
Tools/BotRoutes/people_runs.py (private: they stay on the PC). Everything is a minute on the floor, on the feet:
turn     the way they go swings round by over 110 degrees within a third of a second
swerve   by 45 to 110
dither   two of those the opposite way within .7 s
halt     a stop of less than .7 s
crawl    of the time, at .4 to 1.4 m/s
stands   stops of over 1.5 s, and how long the middle one is
"""
import argparse, collections, gzip, json, math, os, struct, zlib

STEP = .0475                 # s: a trace may hold more looks than the people's
SWING = .36                  # s in which a turn is one turn


def trace(path):
    """The head and each body's looks (t, state, flags, x, y, z, vx, vy, vz, yaw, ...) of a trace, also of one cut short."""
    d, data = zlib.decompressobj(31), open(path, "rb").read()
    try:
        raw = d.decompress(data) + d.flush()
    except zlib.error:
        raw = b""
    n = struct.unpack_from("<i", raw, 6)[0]
    head, p, rows = json.loads(raw[10:10 + n]), 10 + n, collections.defaultdict(list)
    look = struct.Struct("<BBH3f3ff2ffBBh3f")
    try:
        while p < len(raw):
            kind = raw[p]
            p += 1
            if kind == 1:
                t, _, count = struct.unpack_from("<fdB", raw, p)
                p += 13
                for _ in range(count):
                    r = look.unpack_from(raw, p)
                    p += look.size
                    rows[r[0]].append((t,) + r[1:])
            elif kind == 2:
                p += 4 + struct.unpack_from("<hH", raw, p)[1]
            elif kind == 3:
                p += 3 + raw[p + 2]
            else:
                break
    except struct.error:
        pass
    return head, rows


def off(a, b):
    return (a - b + 180) % 360 - 180


def one(rows):
    """What one run was like: rows of (t, on its feet on the floor, vx, vz)."""
    got = collections.Counter()
    got["stands"] = []
    if len(rows) < 60:
        return got
    way = []
    for i, (t, ok, vx, vz) in enumerate(rows):
        speed = math.hypot(vx, vz)
        way.append(math.degrees(math.atan2(vx, vz)) if ok and speed > 1.2 else None)
        if ok:
            got["rows"] += 1
            got["crawl"] += .4 <= speed <= 1.4
            if i and rows[i - 1][1] and t - rows[i - 1][0] < .2:
                got["s"] += t - rows[i - 1][0]
    i, last = 0, None
    while i < len(rows) - 1:
        k, most = i, 0.
        for j in range(i + 1, len(rows)):
            if way[i] is None or rows[j][0] - rows[i][0] > SWING:
                break
            if way[j] is not None and abs(off(way[j], way[i])) > abs(most):
                k, most = j, off(way[j], way[i])
        if abs(most) > 45:
            got["turn" if abs(most) > 110 else "swerve"] += 1
            got["dither"] += last is not None and rows[i][0] - last[0] < .7 and last[1] * most < 0
            last = rows[k][0], most
            i = k
        i += 1
    since = None
    for i, (t, ok, vx, vz) in enumerate(rows):
        if ok and math.hypot(vx, vz) < .35:
            since = i if since is None else since
        elif since is not None:
            took = rows[i - 1][0] - rows[since][0]
            got["halt"] += ok and took < .7 and since > 0 and rows[since - 1][1]
            if took >= 1.5:
                got["stands"].append(took)
            since = None
    return got


def show(name, runs):
    runs = [r for r in runs if r["rows"]]
    if not runs:
        return
    minutes, rows = sum(r["s"] for r in runs) / 60 or 1, sum(r["rows"] for r in runs)
    stands = sorted(s for r in runs for s in r["stands"])
    each = " ".join(f"{k} {sum(r[k] for r in runs) / minutes:5.1f}" for k in ("turn", "swerve", "dither", "halt"))
    print(f"{name:32s} {minutes:5.1f} min  {each}  crawl {100 * sum(r['crawl'] for r in runs) / rows:3.0f}%"
          f"  stands {len(stands) / minutes:4.1f} of {stands[len(stands) // 2] if stands else 0:4.1f} s")


def main():
    a = argparse.ArgumentParser()
    a.add_argument("runs", nargs="+")
    a.add_argument("--people")
    a = a.parse_args()
    people = collections.defaultdict(list)
    if a.people:
        with gzip.open(a.people, "rt") as f:
            for l in f:
                o = json.loads(l)
                c = o["c"]
                people[o["sec"].lower()].append(one([(t / 1000, s == 0 and bool(b & 1), x / 100, z / 100) for t, s, b, x, z in zip(c["t"], c["st"], c["fl"], c["vx"], c["vz"])]))
    bots, them = [], []
    for run in a.runs:
        key = os.path.basename(run.rstrip("/\\")).rsplit("_", 1)[0]
        key = "final_audiencehall" if key.startswith("final_audiencehall") else key       # (its two versions)
        head, looks = trace(os.path.join(run, "trace.bin.gz"))
        s = next(s for s in head["sections"] if s and s["id"].lower().startswith(key))
        first, end = s["at"][2] + s["entry"][2] - 2, s["at"][2] + s["exit"][2] + .5
        got = []
        for rows in looks.values():
            kept, last = [], -1.
            for r in rows:
                if r[5] > end:
                    break
                if r[5] >= first and r[0] - last >= STEP:
                    kept.append((r[0], r[1] == 0 and bool(r[2] & 1), r[6], r[8]))
                    last = r[0]
            got.append(one(kept))
        show(os.path.basename(run.rstrip("/\\")), got)
        bots += got
        same = [r for sec, v in people.items() if sec.startswith(key) for r in v]
        show("   people", same)
        them += same
    if len(a.runs) > 1:
        show("all bots", bots)
        show("all people", them)


if __name__ == "__main__":
    main()

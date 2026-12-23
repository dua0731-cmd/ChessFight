"""What the bots' own runs teach the prepared routes (R1152): python score_routes.py <lib folder> <out folder> <bench out> [<bench out> ...]

A piece is how a person went; whether a bot gets along it as well shows only when bots try. This reads the host_world.jsonl
of bench runs made with the route files in <lib folder> (run_bench.py --extra "-botHostBenchLog -botRoutes <lib folder>") and
writes the same files to <out folder> with one more number a piece: the seconds it cost over what it takes - waiting for its
start, being slower than the person, falls and misses. RouteCourse adds it when it works out the way to the end, so the next
runs keep to the pieces that work. Numbers of earlier rounds count on, a little less each time.

  --explore    a piece nobody has tried yet costs nothing extra (the next runs try it); without it, as much as the usual one
  --new-climbs a piece that goes up a wall by the hands counts as not tried yet (the runs were of bots that could not do it)
  --new-ropes  the same for the pieces that took hold of a swinging rope, or missed one, in these runs
"""
import argparse, collections, glob, json, os, struct

COST = {"fall": 8, "respawn": 8, "fell": 8, "long_fall": 8, "missed": 4, "no_rope": 4, "off_line": 2.5, "slow": 2.5, "blocked": 2.5,
        "aside": 1.5, "closed": 1.5, "down": 1}
PRIOR, PRIOR_COST = 2., .6                         # a piece starts out as if tried twice at this cost
OLD = .5                                           # what a try of the round before still counts


def clips(data):
    """(where its links end, where its rows begin and end, its More, whether it goes up a wall) for each clip of a CFR1 or CFR2 file"""
    mark = data[:4]
    o = 12
    parts, = struct.unpack_from("<H", data, o)
    o += 2
    for _ in range(parts * 2):
        n, = struct.unpack_from("<H", data, o)
        o += 2 + n
    count, = struct.unpack_from("<I", data, o)
    o += 4
    out = []
    for i in range(count):
        rows, togo, behind, goal, n = struct.unpack_from("<HffBB", data, o)
        o += struct.calcsize("<HffBB") + 3 * n
        more = 0.
        at = o
        if mark == b"CFR2":
            more, = struct.unpack_from("<f", data, o)
            o += 4
        body = o
        climbs = False
        for _ in range(rows):
            climbs |= data[o + 6] == 5
            o += 15 + (6 if data[o + 6] == 1 else 0)
        out.append((at, body, o, more, climbs))
    assert o == len(data), (o, len(data))
    return out


def main():
    a = argparse.ArgumentParser()
    a.add_argument("lib")
    a.add_argument("out")
    a.add_argument("runs", nargs="+")
    a.add_argument("--explore", action="store_true")
    a.add_argument("--new-climbs", action="store_true")
    a.add_argument("--new-ropes", action="store_true")
    a = a.parse_args()
    os.makedirs(a.out, exist_ok=True)
    logs = collections.defaultdict(list)
    for root in a.runs:
        for f in glob.glob(os.path.join(root, "**", "host_world.jsonl"), recursive=True):
            logs[os.path.basename(os.path.dirname(f)).rsplit("_", 1)[0]].append(f)
    for lib in sorted(glob.glob(os.path.join(a.lib, "*.bytes"))):
        key = os.path.basename(lib)[:-6]
        data = open(lib, "rb").read()
        cs = clips(data)
        tries = json.load(open(lib + ".tries.json")) if os.path.exists(lib + ".tries.json") else {}
        good, cost = collections.Counter(), collections.Counter()
        for i, (g, c) in tries.items():
            good[int(i)] += g * OLD
            cost[int(i)] += c * OLD
        new = collections.Counter()
        afresh = {i for i in range(len(cs)) if a.new_climbs and cs[i][4]}
        for f in logs.get(key, []):
            for l in open(f, encoding="utf-8"):
                if '"route_piece"' in l:
                    d = json.loads(l)
                    good[d["piece"]] += 1
                    new["gone along"] += 1
                    cost[d["piece"]] += min(12., d["wait"]) + max(0., d["took"] - d["secs"])
                elif a.new_ropes and '"route_rope"' in l and '"wheel"' not in l:
                    afresh.add(json.loads(l)["piece"])
                elif '"route_drop"' in l:
                    d = json.loads(l)
                    under_way = d["going"] or d["leaping"]
                    # (a fall on the way to its start or while it waited there: half is the place before's, "from")
                    waited = not under_way and d["why"] in ("fall", "respawn") and "from" in d
                    if d["piece"] >= 0 and (under_way or waited) and d["why"] in COST:
                        cost[d["piece"]] += COST[d["why"]]
                        new[d["why"] + (" waiting" if waited else "")] += 1
                    if waited and d["from"] >= 0:
                        cost[d["from"]] += COST[d["why"]] * .5
        tried = {i for i in range(len(cs)) if (good[i] or cost[i]) and i not in afresh}
        more = [(cost[i] + PRIOR * PRIOR_COST) / (good[i] + PRIOR) for i in range(len(cs))]
        usual = sorted(more[i] for i in tried)[len(tried) // 2] if tried else 0.
        for i in range(len(cs)):
            if i not in tried:
                more[i] = 0. if a.explore or i in afresh else usual
        o = bytearray(b"CFR2") + data[4:cs[0][0]]
        for i, (at, body, end, _, _) in enumerate(cs):
            o += struct.pack("<f", min(30., more[i])) + data[body:end]
            if i + 1 < len(cs):
                o += data[end:cs[i + 1][0]]
        open(os.path.join(a.out, key + ".bytes"), "wb").write(o)
        clips(bytes(o))
        json.dump({str(i): (round(good[i], 2), round(cost[i], 2)) for i in sorted(tried)}, open(os.path.join(a.out, key + ".bytes.tries.json"), "w"))
        worst = sorted(tried, key=lambda i: -cost[i])[:10]
        print(f"== {key}: {len(logs.get(key, []))} runs, {len(cs)} pieces, {len(tried)} tried; {dict(new)}; the usual extra {usual:.1f} s")
        print("   dearest (piece: went well, s lost in all):", ", ".join(f"{i}: {good[i]:.0f}, {cost[i]:.0f}" for i in worst))


if __name__ == "__main__":
    main()

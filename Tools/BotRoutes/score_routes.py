"""What the bots' own runs teach the prepared routes (R1152): python score_routes.py <lib folder> <out folder> <bench out>[=weight] [...]

A piece is how a person went; whether a bot gets along it as well shows only when bots try. This reads the host_world.jsonl
of bench runs made with the route files in <lib folder> (run_bench.py --extra "-botHostBenchLog -botRoutes <lib folder>") and
writes the same files to <out folder> with one more number a piece: the seconds it cost over what it takes - waiting for its
start, being slower than the person, falls and misses. RouteCourse adds it when it works out the way to the end, so the next
runs keep to the pieces that work. Numbers of earlier rounds count on, a little less each time.

What a loss cost is read from the run: the time until the bot is on a piece again (or loses the next one), and how much further
back that is by the book. A miss on the banquet's first tray is 25 s, one on the far side of a gap nothing (a fixed 4 s for both
had bots choose the same bad pieces for ever, 12-24). Off a rope and down on the far side is gone well, whatever the pilot called
it, and so is the last piece of a bot that came over the end (it has no line of its own). Lines after the bot left the course are
about the next one's pieces.

  --explore    a piece nobody has tried yet costs nothing extra (the next runs try it); without it, as much as the usual one
  --new-climbs a piece that goes up a wall by the hands counts as not tried yet (the runs were of bots that could not do it)
  --new-ropes  the same for the pieces that took hold of a swinging rope, or missed one, in these runs
  --afresh     the numbers of earlier rounds are left out (counted another way, or of quite other bots)
"""
import argparse, collections, glob, json, os, struct

LOSSES = {"fall", "respawn", "fell", "long_fall", "missed", "no_rope", "off_line", "slow", "blocked", "aside", "closed", "down"}
STEP = .05                                         # s from look to look (RouteBook.Step)
MOST = 45.                                         # one loss counts no more than this
NOTHING = 3.                                       # a miss that cost less than this was none
PRIOR, PRIOR_COST = 2., .6                         # a piece starts out as if tried twice at this cost
OLD = .5                                           # what a try of the round before still counts


def clips(data):
    """(where its links end, where its rows begin and end, its More, whether it goes up a wall, its rows, the s to go after it, the
    clips that follow it) for each clip of a CFR1 or CFR2 file"""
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
        o += struct.calcsize("<HffBB")
        after = [struct.unpack_from("<H", data, o + 3 * k)[0] for k in range(n)]
        o += 3 * n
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
        out.append((at, body, o, more, climbs, rows, togo, after))
    assert o == len(data), (o, len(data))
    return out


def told(f):
    """each bot's lines about pieces in a run, up to where it left the piloted course, and when that was (None: it did not)"""
    out = {}
    b = json.load(open(os.path.join(os.path.dirname(f), "bench.json"), encoding="utf-8"))
    for x in b["bots"]:
        out[x["bot"]] = next((v["out"] for v in x["visits"] if v["s"] == b["pilot_idx"] and v["out"] > 0), None)
    by = collections.defaultdict(list)
    for l in open(f, encoding="utf-8"):
        if '"route_piece"' in l or '"route_drop"' in l or '"route_rope"' in l:
            d = json.loads(l)
            if d["piece"] >= 0 and (out.get(d["bot"]) is None or d["t"] <= out[d["bot"]]):
                by[d["bot"]].append(d)
    return by, out


def loss(d, later, left, end):
    """what it cost a bot to lose its piece (d)"""
    t, g = d["t"], left(d)
    for x in later:
        if x["ev"] == "route_piece":
            s = max(0., x["t"] - x["took"] - t) + left(x) - g
        elif x["ev"] == "route_drop" and x["t"] > t + .3:
            s = x["t"] - t + left(x) - g
        else:
            continue
        return min(MOST, max(0., s))
    return min(MOST, max(0., end - t - g)) if end else MOST


def main():
    a = argparse.ArgumentParser()
    a.add_argument("lib")
    a.add_argument("out")
    a.add_argument("runs", nargs="+")
    a.add_argument("--explore", action="store_true")
    a.add_argument("--new-climbs", action="store_true")
    a.add_argument("--new-ropes", action="store_true")
    a.add_argument("--afresh", action="store_true")
    a = a.parse_args()
    os.makedirs(a.out, exist_ok=True)
    logs = collections.defaultdict(list)
    for run in a.runs:
        root, _, w = run.partition("=")
        for f in glob.glob(os.path.join(root, "**", "host_world.jsonl"), recursive=True):
            if not os.path.exists(os.path.join(os.path.dirname(f), "bench.json")):
                print("left out, broken off:", f)      # (nothing tells when its bots left the course)
                continue
            logs[os.path.basename(os.path.dirname(f)).rsplit("_", 1)[0]].append((f, float(w or 1)))
    for lib in sorted(glob.glob(os.path.join(a.lib, "*.bytes"))):
        key = os.path.basename(lib)[:-6]
        data = open(lib, "rb").read()
        cs = clips(data)
        tries = json.load(open(lib + ".tries.json")) if os.path.exists(lib + ".tries.json") and not a.afresh else {}
        good, cost = collections.Counter(), collections.Counter()
        for i, (g, c) in tries.items():
            good[int(i)] += g * OLD
            cost[int(i)] += c * OLD
        new = collections.Counter()
        afresh = {i for i in range(len(cs)) if a.new_climbs and cs[i][4]}

        def left(d):
            """the seconds to go by the book where a line's piece begins (gone along) or was lost"""
            _, _, _, _, _, rows, togo, _ = cs[d["piece"]]
            return togo + max(0, rows - 1 - (max(0, d.get("row", 0)) if d["ev"] == "route_drop" else 0)) * STEP

        for f, w in logs.get(key, []):
            by, out = told(f)
            for bot, lines in by.items():
                lines = [d for d in lines if d["piece"] < len(cs)]
                for i, d in enumerate(lines):
                    p = d["piece"]
                    if d["ev"] == "route_piece":
                        good[p] += w
                        new["gone along"] += 1
                        cost[p] += w * (min(12., d["wait"]) + max(0., d["took"] - d["secs"]))
                    elif d["ev"] == "route_rope":
                        if a.new_ropes and "wheel" not in d:
                            afresh.add(p)
                    elif d["why"] in LOSSES:
                        under_way = d["going"] or d["leaping"]
                        # (a fall on the way to its start or while it waited there: half is the place before's, "from")
                        waited = not under_way and d["why"] in ("fall", "respawn") and "from" in d
                        if not under_way and not waited:
                            continue
                        s = loss(d, lines[i + 1:], left, out.get(bot))
                        rode = any(x["ev"] == "route_rope" and x["what"] == "off" and x["piece"] == p and d["t"] - x["t"] < 4. for x in lines[max(0, i - 3):i])
                        if d["why"] == "missed" and s < NOTHING or rode and d["why"] in ("missed", "no_rope") and not d["leaping"]:
                            good[p] += w
                            new["over all the same"] += 1
                        else:
                            new[d["why"] + (" waiting" if waited else "")] += 1
                        cost[p] += w * s * (.5 if waited else 1.)
                        if waited and 0 <= d["from"] < len(cs):
                            cost[d["from"]] += w * s * .5
                # (over the end: one of those that follow the last one did it)
                last = next((d for d in reversed(lines) if d["ev"] != "route_rope"), None)
                if out.get(bot) and last is not None and last["ev"] == "route_piece" and cs[last["piece"]][7]:
                    new["over the end"] += 1
                    for p in cs[last["piece"]][7]:
                        good[p] += w / len(cs[last["piece"]][7])
        tried = {i for i in range(len(cs)) if (good[i] or cost[i]) and i not in afresh}
        more = [(cost[i] + PRIOR * PRIOR_COST) / (good[i] + PRIOR) for i in range(len(cs))]
        usual = sorted(more[i] for i in tried)[len(tried) // 2] if tried else 0.
        for i in range(len(cs)):
            if i not in tried:
                more[i] = 0. if a.explore or i in afresh else usual
        o = bytearray(b"CFR2") + data[4:cs[0][0]]
        for i, (at, body, end, *_) in enumerate(cs):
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

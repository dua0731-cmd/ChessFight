"""The bench runs of a folder side by side (R1150): python sum_bench.py <out> [--stuck 12] [--json file]

A row a course and a tag: how many bots got through it by themselves, how long that took, what went wrong, what the bots'
work cost. `stuck` counts bots that got no further for 20 s or more. Then where they stood stuck.
"""
import argparse, collections, glob, json, os, statistics


def med(v):
    return statistics.median(v) if v else float("nan")


def load(root):
    for f in sorted(glob.glob(os.path.join(root, "**", "bench.json"), recursive=True)):
        with open(f, encoding="utf-8") as i:
            d = json.load(i)
        d["tag"] = os.path.relpath(f, root).split(os.sep)[0]
        d["file"] = f
        yield d


def courses(d):
    """(section index, id, name) the run is judged on: the piloted one, or every obstacle course of a match."""
    last = len(d["sections"]) - 1
    for s in d["sections"]:
        if d["pilot_idx"] >= 0 and s["idx"] != d["pilot_idx"]:
            continue
        if s["game"] and d["pilot_idx"] < 0:
            continue
        yield s["idx"], s["id"], s["name"], s["idx"] == last


def main():
    a = argparse.ArgumentParser()
    a.add_argument("root")
    a.add_argument("--stuck", type=int, default=14)
    a.add_argument("--json")
    a = a.parse_args()
    rows, places, runs = collections.OrderedDict(), collections.defaultdict(list), collections.defaultdict(list)
    for d in load(a.root):
        runs[d["tag"]].append(d)
        for idx, sid, name, final in courses(d):
            r = rows.setdefault((sid, d["tag"]), collections.defaultdict(list))
            r["name"] = name
            for b in d["bots"]:
                if b["person"]:
                    continue
                v = [x for x in b["visits"] if x["s"] == idx]
                if not v and d["pilot_idx"] < 0:
                    continue                                    # (a match: it never got here)
                v = v[0] if v else {"in": 0, "out": -1, "falls": b["falls"], "downs": b["downs"], "backs": b["backs"]}
                through = b["crown"] >= 0 if final else v["out"] >= 0 or b["best"] > idx
                end = b["crown"] if final else v["out"]
                r["through"].append(through)
                if through and end >= 0:
                    r["time"].append(end - v["in"])
                r["falls"].append(v["falls"])
                r["downs"].append(v["downs"])
                r["backs"].append(v["backs"])
                still = [s for s in b["still"] if s["s"] == idx]
                r["stuck"].append(bool(still))
                for s in still:
                    places[(sid, d["tag"])].append((s["beat"], s["at"], s["for"], through))
            if d["pilot_idx"] >= 0 and d["brains"]:
                r["bot_avg"].append(d["bot_ms"].get("avg", 0))
                r["bot_p99"].append(d["bot_ms"].get("p99", 0))
    print("| course | bots | n | through | % | median s | falls | downs | stuck 20 s+ | R | bot ms avg / p99 |")
    print("|---|---|---|---|---|---|---|---|---|---|---|")
    out = []
    for (sid, tag), r in sorted(rows.items(), key=lambda x: (x[0][0], x[0][1])):
        n = len(r["through"])
        if n == 0:
            continue
        t = sum(r["through"])
        mean = lambda k: sum(r[k]) / n
        print(f"| {sid} {r['name']} | {tag} | {n} | {t} | {100 * t / n:.0f} | {med(r['time']):.0f} | {mean('falls'):.2f} | {mean('downs'):.2f} | "
              f"{sum(r['stuck'])} | {sum(r['backs'])} | {med(r['bot_avg']):.2f} / {med(r['bot_p99']):.1f} |")
        out.append({"course": sid, "name": r["name"], "tag": tag, "n": n, "through": t, "median_s": med(r["time"]), "falls": mean("falls"),
                    "downs": mean("downs"), "stuck": sum(r["stuck"]), "backs": sum(r["backs"]), "bot_avg": med(r["bot_avg"]), "bot_p99": med(r["bot_p99"])})
    for tag, ds in runs.items():
        n = t = 0
        for d in ds:
            for b in d["bots"]:
                if not b["person"] and d["pilot_idx"] < 0:
                    n += 1
                    t += b["crown"] >= 0
        if n:
            print(f"\n{tag}: whole matches, {t} of {n} bots on the crown; furthest section (index: bots) "
                  + ", ".join(f"{k}: {v}" for k, v in sorted(collections.Counter(b["best"] for d in ds for b in d["bots"] if not b["person"]).items())))
        real = [d for d in ds if d["real_time"]]
        for d in real:
            f, b = d["frames"], d["bot_ms"]
            print(f"\n{tag} seed {d['seed']}, real time {d['seconds']:.0f} s, {'bots' if d['brains'] else 'no brains'}: {1000 / max(.01, f['avg']):.0f} fps, frame ms "
                  f"p50 {f['p50']} p95 {f['p95']} p99 {f['p99']} max {f['max']}; over 33 {f['over33']} 50 {f['over50']} 100 {f['over100']} 250 {f['over250']}; "
                  f"bot ms avg {b['avg']} p99 {b['p99']} max {b['max']}")
    print(f"\nstuck, {a.stuck} places with the most bot seconds:")
    spots = []
    for (sid, tag), v in places.items():
        by = collections.defaultdict(list)
        for beat, at, secs, through in v:
            by[(beat, round(at[0] / 6), round(at[1] / 4), round(at[2] / 6))].append((at, secs, through))
        for (beat, *_), w in by.items():
            c = [sum(x[0][i] for x in w) / len(w) for i in range(3)]
            spots.append((sum(x[1] for x in w), sid, tag, beat, c, len(w), sum(not x[2] for x in w)))
    for secs, sid, tag, beat, c, n, lost in sorted(spots, reverse=True)[:a.stuck]:
        print(f"  {secs:6.0f} s  {tag}  {sid} / {beat}  at ({c[0]:.1f}, {c[1]:.1f}, {c[2]:.1f})  {n} times, {lost} never through")
    if a.json:
        with open(a.json, "w", encoding="utf-8") as o:
            json.dump({"rows": out, "stuck": [list(s) for s in sorted(spots, reverse=True)]}, o, ensure_ascii=False, indent=1)


if __name__ == "__main__":
    main()

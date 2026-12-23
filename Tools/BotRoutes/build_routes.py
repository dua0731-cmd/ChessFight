"""The bots' prepared routes out of people's ways through the courses (R1152). See README.md.

  python build_routes.py prep people_runs.jsonl.gz <work folder> [--maps early_1-1,...]
        <work>/<key>.visits.txt : the ways of each course, for the game to mark
  ChessFight.exe -batchmode -nographics -botMatch pawnrush -botBrain route -botPilot <key>
        -botRouteAnnotate <work>/<key>.visits.txt <work>/<key>.marks.txt
        what people stood on, what met them and how long each spot stayed clear, at the recorded match's seed and clock
  python build_routes.py make <work folder> --out <Assets/Resources/BotRoutes> [--maps ...]
        <out>/<key>.bytes : the clips a bot plays (no person, no match, no time in them)
"""
import argparse, collections, gzip, json, os, sys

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
        f.write(f"V {i} {v['sec']} {v['seed']} {v['slot']} {v['size'] or 6} {float(v['start_clock'] or 0)!r} {n}\n")
        for j in range(n):
            f.write(f"{c['t'][j]} {c['x'][j]} {c['y'][j]} {c['z'][j]} {c['fl'][j] or 0} {c['st'][j] or 0}\n")
        count[k] += 1
    for f in out.values():
        f.close()
    for k in a.maps:
        print(k, count[k], "visits")


def main():
    p = argparse.ArgumentParser()
    s = p.add_subparsers(dest="cmd", required=True)
    q = s.add_parser("prep")
    q.add_argument("runs")
    q.add_argument("work")
    q.add_argument("--maps", default=",".join(SIX))
    a = p.parse_args()
    a.maps = a.maps.split(",")
    prep(a)


if __name__ == "__main__":
    main()

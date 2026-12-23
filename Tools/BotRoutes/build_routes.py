"""The bots' prepared routes out of people's ways through the courses (R1152). See README.md.

  python build_routes.py prep people_runs.jsonl.gz <work folder> [--maps early_1-1,...]
        <work>/<key>.visits.txt : the ways of each course, for the game to mark
  ChessFight.exe -batchmode -nographics -botMatch pawnrush -botBrain route -botPilot <key>
        -botRouteAnnotate <work>/<key>.visits.txt <work>/<key>.marks.txt
        what people stood on, what met them and how long each spot stayed clear, at the recorded match's seed and clock
  python build_routes.py check <work folder> [--maps ...]
        are the marks right: what share of the steps stood on something the marks know, which moving parts "met" a person
        who walked on untouched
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


def read_marks(path):
    """visit index -> (movers [(type, how, m/s, path)], rows [(support, lx, ly, lz, hit, clear)])"""
    out, rows, stand = {}, None, 0.
    with open(path, encoding="utf-8") as f:
        for l in f:
            c = l.split()
            if c[0] == "H":
                stand = float(c[1])
            elif c[0] == "V":
                rows = []
                movers = []
                out[int(c[1])] = movers, rows
            elif c[0] == "M":
                movers.append((c[2], c[3], float(c[4]), " ".join(c[5:])))
            elif c[0] != "END":
                rows.append(tuple(map(int, c)))
    return stand, out


def read_visits(path):
    out, v = {}, None
    with open(path, encoding="ascii") as f:
        for l in f:
            c = l.split()
            if c[0] == "V":
                v = []
                out[int(c[1])] = c, v
            else:
                v.append(tuple(map(int, c)))
    return out


def check(a):
    for k in a.maps:
        m = os.path.join(a.work, k + ".marks.txt")
        if not os.path.exists(m):
            print(k, "no marks")
            continue
        stand, marks = read_marks(m)
        visits = read_visits(os.path.join(a.work, k + ".visits.txt"))
        sup, met, on, lost = collections.Counter(), collections.Counter(), collections.Counter(), collections.Counter()
        up = rows = 0
        for i, (movers, r) in marks.items():
            for row, w in zip(visits[i][1], r):
                rows += 1
                fl, st = row[4], row[5]
                if st == 0 and fl & 1 and not fl & 2:
                    up += 1
                    sup["still" if w[0] == -1 else "nothing" if w[0] < 0 else "moving"] += 1
                    if w[0] >= 0:
                        on[movers[w[0]][0]] += 1
                    if w[0] == -3:
                        lost[(round(row[1] / 100), round((row[2]) / 100, 1), round(row[3] / 100))] += 1
                    if w[4] >= 0:
                        met[movers[w[4]][0] + " " + movers[w[4]][1]] += 1
        print(f"== {k}: {len(marks)} of {len(visits)} visits, {rows} rows, hips {stand} m over the floor; on their feet {up}: "
              + ", ".join(f"{n} {100 * c / max(1, up):.1f}%" for n, c in sup.most_common()))
        print("   stood on:", ", ".join(f"{n} {c}" for n, c in on.most_common(12)))
        print("   met while on their feet:", ", ".join(f"{n} {c}" for n, c in met.most_common(12)))
        print("   nothing known under them, most:", ", ".join(f"{p} {c}" for p, c in lost.most_common(12)))


def main():
    p = argparse.ArgumentParser()
    s = p.add_subparsers(dest="cmd", required=True)
    q = s.add_parser("prep")
    q.add_argument("runs")
    q.add_argument("work")
    q = s.add_parser("check")
    q.add_argument("work")
    for q in s.choices.values():
        q.add_argument("--maps", default=",".join(SIX))
    a = p.parse_args()
    a.maps = a.maps.split(",")
    {"prep": prep, "check": check}[a.cmd](a)


if __name__ == "__main__":
    main()

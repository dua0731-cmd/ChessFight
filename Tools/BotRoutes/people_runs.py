"""People's ways through the Pawn Rush courses, out of the play records (R1156).

  python people_runs.py <folder> [<folder> ...] --out people_runs.jsonl.gz [--bots <folder>]

Reads every pr_*_host*.jsonl(.gz) below the folders (Docs/Network/PLAY_RECORDS.md) and writes one line a visit: one
person in one course, in the course's own frame, with the inputs. No name, no key, no seat code: a match is a number, a
person in it a number. (start_clock and oc0 stay: the obstacles' places are functions of that clock. In an online match it
is Steam's server time, so the file tells when the match was: one more reason it never leaves the team.) A seat whose player did not agree to records has no rows in the files, and has
none here. With --bots <folder> the seats that were bots go to <folder>/<course key>.jsonl.gz (the form build_routes.py make
takes with --bots): where people's ways leave a hole, a bot of the same match may have found one. Every course is laid with yaw 0 one behind the other (PawnRushRound.Build), so its place in a match follows
from the courses before it (sections.json: entry and exit out of the prefabs) - checked against the records' own section
numbers: the table's `entry z` says how far from the entry plane the records change to the course.
"""
import argparse, bisect, collections, glob, gzip, hashlib, json, os, statistics, sys

CORRIDOR = 10.0
HERE = os.path.dirname(os.path.abspath(__file__))


def lines(path):
    op = gzip.open if path.endswith(".gz") else open
    with op(path, "rt", encoding="utf-8", errors="replace") as f:
        try:
            for l in f:
                if l.startswith("{"):
                    try:
                        yield json.loads(l)
                    except ValueError:
                        pass                       # (the last line of a file a crash left)
        except (EOFError, OSError):
            return


def places(names, sections):
    """Each course's offset in the match: world = local + offset. None from the first unknown name on."""
    at, out = [0.0, 0.0, 0.0], []
    for i, n in enumerate(names):
        s = sections.get(n)
        if s is None:
            break
        if i > 0:
            at = [at[0], at[1], at[2] + CORRIDOR]
        o = [at[k] - s["entry"][k] for k in range(3)]
        out.append((s, o))
        at = [o[k] + s["exit"][k] for k in range(3)]
    return out


def trace(path):
    """Where the people of a file went: seat -> (seconds, the places at 20 evenly spaced times). For telling one match
    written by two recorders (the bot build's own and the game's, with other gaps between rows) from two of one seed."""
    codes, people, way = [], set(), collections.defaultdict(list)
    for l in lines(path):
        ev = l.get("ev")
        if ev == "seat_info" and l.get("human"):
            people.add(l.get("bot"))
        elif ev == "rec_info":
            codes = l.get("seats") or codes
        elif ev == "rec":
            for i, r in enumerate(l.get("p") or []):
                if r and i < len(codes) and codes[i] in people:
                    way[codes[i]].append((l["t"], r[0], r[2]))
    out = {}
    for c, w in way.items():
        times = [x[0] for x in w]
        span = times[-1] - times[0]
        if len(w) > 20:
            out[c] = span, [w[min(bisect.bisect_left(times, times[0] + j * span / 19), len(w) - 1)][1:] for j in range(20)]
    return out


def same_way(a, b):
    both = set(a) & set(b)
    return bool(both) and all(abs(a[c][0] - b[c][0]) < 6 and
                              sum(abs(p[0] - q[0]) + abs(p[1] - q[1]) for p, q in zip(a[c][1], b[c][1])) / 20 < 3 for c in both)


def main():
    a = argparse.ArgumentParser()
    a.add_argument("folders", nargs="+")
    a.add_argument("--out", required=True)
    a.add_argument("--bots", help="a folder for the bots' own ways, one file a course")
    a = a.parse_args()
    with open(os.path.join(HERE, "sections.json"), encoding="utf-8") as f:
        sections = {s["name"]: s for s in json.load(f)}
    files = []
    for d in a.folders:
        for ext in ("jsonl", "jsonl.gz"):
            files += glob.glob(os.path.join(d, "**", f"pr_*.{ext}"), recursive=True)
    files = sorted(set(os.path.abspath(f) for f in files if not os.path.basename(f).endswith(f"_pc.jsonl.gz") and "_pc" not in os.path.basename(f)))
    best = {}                                       # the same match once: its longest file
    for f in files:
        head = next(iter(lines(f)), None)
        if not head or head.get("ev") != "match_start":
            continue
        # (the bot build's own recorder numbers its matches from 0 in every run and writes no start_clock: a seed played
        # again had the same key, and only its longest play was kept)
        key = (head.get("seed"), round(float(head.get("start_clock") or 0), 1), head.get("match")) if head.get("kind") else (os.path.basename(f).replace(".gz", ""),)
        size = sum(1 for _ in lines(f))
        if key not in best or size > best[key][0]:
            best[key] = (size, f, head)
    seeds, twice = collections.defaultdict(list), 0      # one match, two recorders: the game's own file stays
    for key, v in best.items():
        seeds[(v[2].get("seed"), tuple(v[2].get("sections") or []))].append((not v[2].get("kind"), -v[0], key))
    for group in seeds.values():
        if len(group) > 1 and any(g[0] for g in group):
            kept = []
            for own, _, key in sorted(group, key=lambda g: g[:2]):
                w = trace(best[key][1])
                if own and any(same_way(w, k) for k in kept):
                    del best[key]
                    twice += 1
                else:
                    kept.append(w)
    out = gzip.open(a.out, "wt", encoding="utf-8", compresslevel=9)
    others = {}                                     # course key -> the file of the bots' ways
    table = collections.OrderedDict()
    visits = 0
    for m, (key, (size, f, head)) in enumerate(sorted(best.items(), key=lambda x: str(x[1][2].get("utc")))):
        where = places(head.get("sections") or [], sections)
        seats, codes, beats, rows = {}, [], {}, collections.defaultdict(list)
        marks = collections.defaultdict(list)
        for l in lines(f):
            ev = l.get("ev")
            if ev == "seat_info":
                seats[l.get("bot")] = l
            elif ev == "rec_info":
                codes = l.get("seats") or codes
            elif ev == "beat_name":
                beats[l.get("id")] = l.get("name")
            elif ev in ("fall", "down"):
                marks[l.get("bot")].append((l.get("t"), ev, l.get("cause")))
            elif ev == "rec":
                for i, r in enumerate(l.get("p") or []):
                    if r and i < len(codes):
                        rows[codes[i]].append((l["t"], l.get("oc"), r))
        for n, code in enumerate(codes):
            info = seats.get(code) or {}
            bot = not info.get("human")
            if bot and not a.bots or not bot and (str(info.get("input", "")).startswith("script") or info.get("consent") is False):
                continue
            mine = rows.get(code) or []
            top, start = -1, 0
            cuts = []                               # (section, first row, end row)
            for i, (t, oc, r) in enumerate(mine):
                sec = r[16]
                if sec is not None and sec > top and r[17] is not None and not str(beats.get(r[17], "")).startswith("구간 사이"):
                    if top >= 0:
                        cuts.append((top, start, i))
                    top, start = sec, i
            if top >= 0:
                cuts.append((top, start, len(mine)))
            for sec, i0, i1 in cuts:
                if sec >= len(where) or i1 - i0 < 20:
                    continue
                s, o = where[sec]
                part = mine[i0:i1]
                c = collections.defaultdict(list)
                for t, oc, r in part:
                    c["t"].append(round(1000 * t))
                    for k, col in enumerate("xyz"):
                        c[col].append(round(100 * (r[k] - o[k])))
                        c["v" + col].append(round(100 * r[3 + k]))
                    c["yaw"].append(round(r[6]))
                    c["mx"].append(round(100 * r[7]))
                    c["mz"].append(round(100 * r[8]))
                    c["ay"].append(None if r[9] is None else round(r[9]))
                    c["held"].append(r[11])
                    pr = r[12] or [0] * 7
                    c["pr"].append(sum(1 << b for b, v in enumerate(pr) if v))
                    c["st"].append(r[13])
                    c["fl"].append(r[14])
                    c["sta"].append(round(r[15]) if isinstance(r[15], (int, float)) else 0)
                    c["beat"].append(r[17])
                    c["pc"].append(r[19] if len(r) > 19 else 0)
                t0, t1 = part[0][0], part[-1][0]
                used = sorted(set(c["beat"]) - {None})
                through = i1 < len(mine)
                if bot:
                    key = "_".join(s["id"].lower().split("_")[:2])
                    if key not in others:
                        os.makedirs(a.bots, exist_ok=True)
                        others[key] = gzip.open(os.path.join(a.bots, key + ".jsonl.gz"), "wt", encoding="utf-8", newline="\n")
                    others[key].write(json.dumps({"v": 1, "bot": True, "sec": s["id"], "seed": head.get("seed"), "slot": sec, "size": head.get("team_size"),
                                                  "start_clock": head.get("start_clock"), "oc0": part[0][1], "through": through, "c": c}, separators=(",", ":")) + "\n")
                    continue
                json.dump({"v": 1, "sec": s["id"], "name": s["name"], "src": "p", "m": m, "who": n, "team": info.get("team", 0),
                           "size": head.get("team_size"), "seed": head.get("seed"), "slot": sec, "start_clock": head.get("start_clock"),
                           "oc0": part[0][1], "day": str(head.get("utc") or "")[:10], "build": str(head.get("build") or "")[:8], "through": through,
                           "beats": {str(b): str(beats.get(b, ""))[len(s["name"]) + 3:] for b in used},
                           "marks": [x for x in marks.get(code, []) if x[0] is not None and t0 <= x[0] <= t1], "c": c},
                          out, ensure_ascii=False, separators=(",", ":"))
                out.write("\n")
                visits += 1
                row = table.setdefault(s["id"], {"n": 0, "through": 0, "min": 0.0, "z": [], "x": []})
                row["n"] += 1
                row["through"] += through
                row["min"] += (t1 - t0) / 60
                row["z"].append(c["z"][0] / 100 - s["entry"][2])
                row["x"].append(abs(c["x"][0] / 100 - s["entry"][0]))
    out.close()
    for f in others.values():
        f.close()
    print("| course | visits | through | minutes | entry z (median, worst) | |x| at the entry (worst) |")
    print("|---|---|---|---|---|---|")
    for k, r in sorted(table.items()):
        print(f"| {k} | {r['n']} | {r['through']} | {r['min']:.0f} | {statistics.median(r['z']):.1f}, {max(r['z'], key=abs):.1f} | {max(r['x']):.1f} |")
    print(f"{len(best)} matches ({twice} written twice left out), {visits} visits, {os.path.getsize(a.out)} bytes, sha256 "
          + hashlib.sha256(open(a.out, "rb").read()).hexdigest()[:12])


if __name__ == "__main__":
    main()

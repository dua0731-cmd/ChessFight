"""What the bots on prepared ways ran into (R1152): python route_log.py <bench out folder> [--top 14] [--bot <run>/<bot>]

Reads host_world.jsonl of runs made with --extra "-botHostBenchLog" (route_piece, route_drop, route_miss, route_none,
route_lost). First the counts, then the pieces that went wrong most (with the place in the course), then where time went:
waiting, and pieces that took longer than the person's. --bot: one bot's way, a line a piece.
"""
import argparse, collections, glob, json, os


def main():
    a = argparse.ArgumentParser()
    a.add_argument("root")
    a.add_argument("--top", type=int, default=14)
    a.add_argument("--bot")
    a = a.parse_args()
    for tagged in sorted({os.path.relpath(os.path.dirname(os.path.dirname(f)), a.root) for f in glob.glob(os.path.join(a.root, "**", "host_world.jsonl"), recursive=True)}):
        by = collections.defaultdict(list)
        for f in sorted(glob.glob(os.path.join(a.root, tagged, "*", "host_world.jsonl"))):
            run = os.path.basename(os.path.dirname(f))
            by[run.rsplit("_", 1)[0]].append((run, f))
        for key, files in by.items():
            one(tagged, key, files, a)


def one(tag, key, files, a):
    drops, late, places, misses, none, lost = (collections.Counter() for _ in range(6))
    waits, over, seen = collections.Counter(), collections.Counter(), collections.Counter()
    where = {}
    bots = set()
    for run, f in files:
        for l in open(f, encoding="utf-8"):
            if '"route_' not in l:
                continue
            d = json.loads(l)
            ev, bot = d["ev"], run + "/" + str(d.get("bot"))
            bots.add(bot)
            if a.bot == bot:
                print("  ", " ".join(f"{k}={v}" for k, v in d.items() if k != "bot"))
            p = d.get("pos")
            sq = f"({round(p[0] / 4) * 4},{round(p[1])},{round(p[2] / 4) * 4})" if p else ""
            if ev == "route_piece":
                seen[d["piece"]] += 1
                waits[d["from"]] += d["wait"]
                over[d["piece"]] += d["took"] - d["secs"]
                where.setdefault(d["piece"], sq)
            elif ev == "route_drop":
                state = "air" if d["leaping"] else "on" if d["going"] else "waiting"
                drops[d["why"] + "/" + state] += 1
                if d["piece"] >= 0 and d["why"] not in ("section", "goal"):
                    places[d["piece"], d["why"], sq] += 1
            elif ev == "route_miss":
                misses[d["piece"], d["row"], d["what"], sq] += 1
            elif ev == "route_none":
                none[d["from"], sq] += 1
            elif ev == "route_lost":
                lost[sq] += 1
    print(f"\n== {tag} {key}: {len(files)} runs, {len(bots)} bots, {sum(seen.values())} pieces gone along")
    print("  let go of a piece (why/state):", ", ".join(f"{k} {n}" for k, n in drops.most_common()))
    print("  pieces that went wrong (piece, why, where):", ", ".join(f"{k[0]} {k[1]} {k[2]} x{n} of {seen[k[0]]}" for k, n in places.most_common(a.top)))
    print("  landed off (piece, look, what, where):", ", ".join(f"{k[0]}:{k[1]} {k[2]} {k[3]} x{n}" for k, n in misses.most_common(a.top)))
    print("  no piece goes on (from piece, where):", ", ".join(f"{k[0]} {k[1]} x{n}" for k, n in none.most_common(a.top)))
    print("  no piece near (the eyes steer):", ", ".join(f"{k} x{n}" for k, n in lost.most_common(a.top)))
    print("  waited, s a bot (after piece):", ", ".join(f"{k} {where.get(k, '')} {n / max(1, len(bots)):.1f}" for k, n in waits.most_common(a.top)))
    print("  slower than the person, s a bot (piece):", ", ".join(f"{k} {where.get(k, '')} {n / max(1, len(bots)):.1f}" for k, n in over.most_common(a.top)))


if __name__ == "__main__":
    main()

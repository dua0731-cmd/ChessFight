"""What the bots on prepared ways ran into (R1152): python route_log.py <bench out folder> [--top 14] [--bot <run>/<bot>]

Reads host_world.jsonl of runs made with --extra "-botHostBenchLog" (route_piece, route_drop, route_miss, route_none,
route_lost, route_rope, route_help). First the counts, then the pieces that went wrong most (with the place in the course; a
leap that came down wrong: how fast it left, and how far off it was - short, to the right, below), then where time went:
waiting, pieces that took longer than the person's, and bots the way planner had to help. --bot: one bot's way, a line a piece.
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
    ropes, helps, helped = collections.Counter(), collections.Counter(), 0.
    came = collections.defaultdict(list)
    where = {}
    bots = set()
    walks = []
    for run, f in files:
        for l in open(f, encoding="utf-8"):
            if '"route_' not in l:
                continue
            d = json.loads(l)
            ev, bot = d["ev"], run + "/" + str(d.get("bot"))
            if not ev.startswith("route_"):
                continue
            if "bot" in d:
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
                k = d["piece"], d["row"], d["what"], sq
                misses[k] += 1
                m = d["meant"]
                came[k].append((d["v"], d["off"], m[0] - p[0], m[1] - p[1], m[2] - p[2], bool(d.get("tired"))))
            elif ev == "route_none":
                none[d["from"], sq] += 1
            elif ev == "route_lost":
                lost[sq] += 1
            elif ev == "route_rope":
                ropes[d["piece"], d["what"]] += 1
            elif ev == "route_help":
                helps[d["why"], sq] += 1
            elif ev == "route_help_end":
                helped += d["secs"]
            elif ev == "route_walks":
                walks.append(f"{d['no_floor']} of {d['asked']}")
    print(f"\n== {tag} {key}: {len(files)} runs, {len(bots)} bots, {sum(seen.values())} pieces gone along")
    print("  let go of a piece (why/state):", ", ".join(f"{k} {n}" for k, n in drops.most_common()))
    print("  pieces that went wrong (piece, why, where):", ", ".join(f"{k[0]} {k[1]} {k[2]} x{n} of {seen[k[0]]}" for k, n in places.most_common(a.top)))
    print("  landed off (piece:look, what, where):")
    for k, n in misses.most_common(a.top):
        c = came[k]
        mean = [sum(x[i] for x in c) / len(c) for i in range(5)]
        print(f"    {k[0]}:{k[1]} {k[2]} {k[3]} x{n} of {seen[k[0]] + n}: left at {mean[0]:.1f} m/s, {mean[1]:.1f} m off; it should have been ({mean[2]:+.1f}, {mean[3]:+.1f}, {mean[4]:+.1f}) m from there"
              + (f"; {sum(x[5] for x in c)} out of breath" if any(x[5] for x in c) else ""))
    print("  no piece goes on (from piece, where):", ", ".join(f"{k[0]} {k[1]} x{n}" for k, n in none.most_common(a.top)))
    print("  no piece near (the eyes steer):", ", ".join(f"{k} x{n}" for k, n in lost.most_common(a.top)))
    if walks:
        print("  walks between pieces with no floor under them:", "; ".join(walks))
    if ropes:
        print("  ropes (piece, what):", ", ".join(f"{k[0]} {k[1]} x{n}" for k, n in ropes.most_common(a.top)))
    if helps:
        print(f"  helped by the way planner, {helped / max(1, len(bots)):.0f} s a bot (why, where):", ", ".join(f"{k[0]} {k[1]} x{n}" for k, n in helps.most_common(a.top)))
    print("  waited, s a bot (after piece):", ", ".join(f"{k} {where.get(k, '')} {n / max(1, len(bots)):.1f}" for k, n in waits.most_common(a.top)))
    print("  slower than the person, s a bot (piece):", ", ".join(f"{k} {where.get(k, '')} {n / max(1, len(bots)):.1f}" for k, n in over.most_common(a.top)))


if __name__ == "__main__":
    main()

"""The bots' own ways through a course as recordings to make prepared routes from (R1152), as people_runs.py's. See README.md.

  python bots_runs.py <out.jsonl.gz> <bench run folder> [<folder> ...]
        every folder below those with a trace.bin.gz (BotHostBench -botHostBenchTrace): the course the bots were set down in,
        one line a bot. Nothing of a person is in them: no names, no match, no date.
  python bots_runs.py --what <bench run folder> ...
        only how far they got

Where no recording leads on, bots that work their way out live (WayPilot) or on the pieces there are still get through now and
then; what one of them did there is a piece for all of them. build_routes.py make takes such files with --bots.
"""
import argparse, collections, glob, gzip, json, math, os, struct, sys, zlib

ROW = struct.Struct("<BBH3f3ff2ffBBh3f")
APART = .04                                        # s between two rows (a trace has one a physics step or two)
RIDING = 1024                                      # (a trace's own flag, on a moving part: in a play record it says something else)


def trace(path):
    """(head, seats, rows by seat: (t, clock, state, flags, x, y, z, vx, vy, vz, yaw, mx, mz, aim, held, pressed)); also of a file cut short."""
    d = zlib.decompressobj(31)
    with open(path, "rb") as f:
        data = f.read()
    raw = b""
    try:
        raw = d.decompress(data) + d.flush()
    except zlib.error:
        pass
    if raw[:6] != b"CFTR1\n":
        raise ValueError("no trace: " + path)
    n = struct.unpack_from("<i", raw, 6)[0]
    head = json.loads(raw[10:10 + n])
    p = 10 + n
    seats, rows = {}, collections.defaultdict(list)
    try:
        while p < len(raw):
            k = raw[p]
            p += 1
            if k == 1:
                t, oc, c = struct.unpack_from("<fdB", raw, p)
                p += 13
                for _ in range(c):
                    r = ROW.unpack_from(raw, p)
                    p += ROW.size
                    rows[r[0]].append((t, oc) + r[1:15])
            elif k == 2:
                _, l = struct.unpack_from("<hH", raw, p)
                p += 4 + l
            elif k == 3:
                i, team, l = struct.unpack_from("<BBB", raw, p)
                p += 3
                seats[i] = team, raw[p:p + l].decode("utf-8", "replace")
                p += l
            else:
                break
    except struct.error:
        pass
    return head, seats, rows


def ways(folder):
    """The runs of a bench folder: one a bot, in the course's own place."""
    head, seats, rows = trace(os.path.join(folder, "trace.bin.gz"))
    first = sorted(r[0][6] for r in rows.values() if r)
    if not first:
        return
    z0 = first[len(first) // 2]
    slot, sec = min(((i, s) for i, s in enumerate(head["sections"]) if s), key=lambda q: abs(q[1]["at"][2] + q[1]["entry"][2] - z0))
    ax, ay, az = sec["at"]
    end = sec["exit"][2] + 3
    for s, r in sorted(rows.items()):
        c = collections.defaultdict(list)
        due, keys = -1e9, 0
        for t, oc, state, fl, x, y, z, vx, vy, vz, yaw, mx, mz, aim, held, pressed in r:
            if z - az > end:
                break
            keys |= pressed
            if t < due and not pressed & 3:
                continue
            due = t + APART - .002
            pressed, keys = keys, 0
            c["t"].append(round(t * 1000))
            for k, v in (("x", x - ax), ("y", y - ay), ("z", z - az), ("vx", vx), ("vy", vy), ("vz", vz), ("mx", mx), ("mz", mz)):
                c[k].append(round(v * 100) if math.isfinite(v) else 0)
            c["yaw"].append(round(yaw))
            c["ay"].append(round(aim) if math.isfinite(aim) else None)
            c["held"].append(held)
            c["pr"].append(pressed)
            c["st"].append(state)
            c["fl"].append(fl & ~RIDING)
        if len(c["t"]) < 20:
            continue
        yield {"v": 1, "bot": True, "sec": sec["id"], "seed": head["seed"], "slot": slot, "size": head["team_size"], "start_clock": head["start_clock"],
               "oc0": r[0][1], "through": z - az > end, "c": c}


def main():
    p = argparse.ArgumentParser()
    p.add_argument("out")
    p.add_argument("folders", nargs="*")
    p.add_argument("--what", action="store_true")
    a = p.parse_args()
    if a.what:
        a.folders.insert(0, a.out)
    runs = sorted({os.path.dirname(f) for d in a.folders for f in glob.glob(os.path.join(d, "**", "trace.bin.gz"), recursive=True)})
    o = None if a.what else gzip.open(a.out, "wt", encoding="utf-8", newline="\n")
    total = 0
    for d in runs:
        try:
            w = list(ways(d))
        except (ValueError, OSError) as e:
            print(d, e, file=sys.stderr)
            continue
        total += len(w)
        far = sorted(max(v["c"]["z"]) / 100 for v in w)
        if w:
            print(f"{d}: {w[0]['sec']}, {len(w)} ways, {sum(v['c']['t'][-1] - v['c']['t'][0] for v in w) / 60000:.0f} min, through {sum(v['through'] for v in w)}, furthest z " + " ".join(f"{x:.0f}" for x in far))
        if o:
            for v in w:
                o.write(json.dumps(v, separators=(",", ":")) + "\n")
    if o:
        o.close()
        print(total, "ways written")


if __name__ == "__main__":
    main()

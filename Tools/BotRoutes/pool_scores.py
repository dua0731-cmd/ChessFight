"""Several counts of the same pieces added up (R1152):
python pool_scores.py <lib folder> <out folder> <tries folder> [<tries folder> ...] [--not <course>:<piece>,<piece> ...]

score_routes.py keeps the numbers of one row of runs, each round before counting half. With only three runs a round a piece that
was tried twice may look good or bad by chance; here the .tries.json of whole rows are added up as they are (each made with
--afresh). A piece and its other way round (mirror_routes.py) count as one: what the bots learned on the left holds on the right.
What nobody tried costs the usual extra of the course, as in score_routes.py.

  --not  pieces whose numbers in the first folder do not count: the bots of those runs went along them another way
"""
import argparse, collections, glob, json, os, struct
from score_routes import PRIOR, PRIOR_COST, clips
from twin_routes import read


def tries(folder, key):
    path = os.path.join(folder, key + ".bytes.tries.json")
    return {int(i): v for i, v in json.load(open(path)).items()} if os.path.exists(path) else {}


def pairs(f):
    """the pieces that are the same but for left and right"""
    way = {}
    for c in f.clips:
        way.setdefault(tuple(tuple(r[:6]) for r in c.rows), c.i)
    out = []
    for c in f.clips:
        j = way.get(tuple((-r[0], r[1], r[2], r[3], r[4], -r[5]) for r in c.rows))
        if j is not None and j < c.i:
            out.append((j, c.i))
    return out


def main():
    a = argparse.ArgumentParser()
    a.add_argument("lib")
    a.add_argument("out")
    a.add_argument("tries", nargs="+")
    a.add_argument("--not", dest="without", nargs="*", default=[])
    a = a.parse_args()
    os.makedirs(a.out, exist_ok=True)
    without = {}
    for x in a.without:
        key, _, numbers = x.partition(":")
        without[key] = {int(n) for n in numbers.split(",")}
    for path in sorted(glob.glob(os.path.join(a.lib, "*.bytes"))):
        key = os.path.basename(path)[:-6]
        data = bytearray(open(path, "rb").read())
        cs = clips(bytes(data))
        good, cost = collections.Counter(), collections.Counter()
        for k, folder in enumerate(a.tries):
            for i, (g, c) in tries(folder, key).items():
                if i < len(cs) and not (k == 0 and i in without.get(key, ())):
                    good[i] += g
                    cost[i] += c
        same = pairs(read(bytes(data)))
        for i, j in same:
            good[i] = good[j] = good[i] + good[j]
            cost[i] = cost[j] = cost[i] + cost[j]
        tried = {i for i in range(len(cs)) if good[i] or cost[i]}
        more = [(cost[i] + PRIOR * PRIOR_COST) / (good[i] + PRIOR) for i in range(len(cs))]
        usual = sorted(more[i] for i in tried)[len(tried) // 2] if tried else 0.
        for i, c in enumerate(cs):
            struct.pack_into("<f", data, c[0], min(30., more[i] if i in tried else usual))
        open(os.path.join(a.out, key + ".bytes"), "wb").write(data)
        json.dump({str(i): (round(good[i], 2), round(cost[i], 2)) for i in sorted(tried)}, open(os.path.join(a.out, key + ".bytes.tries.json"), "w"))
        print(f"== {key}: {len(cs)} pieces, {len(tried)} tried, {len(same)} the other way round of another; the usual extra {usual:.1f} s")


if __name__ == "__main__":
    main()

"""The bots' numbers set by matches between them (R1152; dy, 12-25: bots with slightly different numbers against each other, the
better ones' kept). See README.md.

  python evolve.py --player D:/x/ChessFight.exe --out D:/bench/evo [--maps early_1-1] [--rounds 8] [--games 24] [--jobs 4]
                   [--extra "-botRoutes D:/repo/Assets/Resources/BotRoutes"]
  python evolve.py ... --versus genes.txt [--games 24]      a team with these against a team as written, each seed twice, sides changed
  python evolve.py --out D:/bench/evo --show                what the rows say so far

In a match the seats W1 and B1 (and so on) are the same character of the same skill (BotPersona.ForSlot). One of them gets every number
of BotGenes a little more, the other the same amount less, all numbers at once and each pair its own: whatever else a match is like it is
like for both, and what is left between them is the numbers' doing. What counts is seconds of the race: its own time, and what it cost
the others (a body put down loses 2.6 s, one gone over an edge 5: measured, 12-25; counted a little higher, as they are to fight). After
a round of matches a curve for each number is laid through all pairs so far and the middle they are drawn round moves a step up it.
"""
import argparse, collections, json, math, os, random, re, shlex, subprocess, sys, time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import run_bench
import numpy as np

# name (as enum Gene in BotGenes.cs, the same order), how far apart they are drawn (the logarithm's spread), the least and the most
GENES = [
    ("Go", .4, .4, 2.6), ("Bold", .4, .4, 2.6), ("Rest", .4, .3, 2.2), ("HitFast", .18, .75, 1.6), ("Flight", .22, .5, 1.4), ("Arms", .25, .5, 1.6),
    ("Wide", .3, .4, 1.6), ("Wind", .6, .4, 4.5), ("Lead", .12, .7, 1.3), ("LeapLag", .22, .6, 1.7),
    ("Dodge", .45, .35, 2.8), ("DodgeHigh", .3, .3, 1.6), ("DodgeNear", .15, .7, 1.4),
    ("HopMean", .3, .45, 1.9), ("HopBreath", .45, .5, 3.5), ("HopFrom", .18, .65, 1.45), ("HopTurn", .2, .55, 1.5), ("HopOnto", .22, .6, 1.7),
    ("Social", .4, .3, 2.6), ("Revenge", .35, .4, 2.2), ("Grab", .4, .3, 2.2), ("Edge", .35, .4, 2.2), ("Cool", .35, .4, 2.0), ("Chase", .3, .5, 2.0),
    ("Press", .35, .4, 2.2), ("Worth", .25, .55, 1.7), ("GetUp", .3, .6, 2.0),
    ("Sure", .25, .3, 1.9),
]
NAMES = [g[0] for g in GENES]
SD = np.array([g[1] for g in GENES])
LO, HI = np.log([g[2] for g in GENES]), np.log([g[3] for g in GENES])
DOWN, FALL = 3.0, 6.0          # s that one put down, one sent over an edge counts for
SEATS = [t + str(k) for k in range(1, 7) for t in "WB"]
KEEP = ("way_pounce", "way_incoming", "way_evade", "way_noevade", "route_leap", "route_hop", "route_fell", "route_piece", "route_drop", "route_rope", "route_take", "route_lock", "route_boat", "route_miss", "route_own", "bot_turn", "ev=down", "ev=fall", "ev=summary", "Exception")     # the lines of a match's logs that are kept


def write_genes(path, rows):
    with open(path, "w", newline="\n") as f:
        f.write("# " + " ".join(NAMES) + "\n")
        for who, x in rows.items():
            f.write(who + " " + " ".join(f"{math.exp(v):.4f}" for v in x) + "\n")


def read_rows(path):
    """What write_genes wrote, {who: numbers}; numbers there were none of yet when it did: 0 (a factor of 1)."""
    rows = {}
    for line in open(path):
        w = line.split()
        if w and w[0][0] != "#":
            rows[w[0]] = np.array(([math.log(float(v)) for v in w[1:]] + [0.0] * len(NAMES))[:len(NAMES)])
    return rows


def read_genes(path):
    """A file of one line, "* 1.2 .9 ...", or name=value words in any order (those that are not there: 1)."""
    x = np.zeros(len(NAMES))
    for line in open(path):
        w = line.split()
        if not w or w[0][0] == "#":
            continue
        if "=" in line:
            for p in w:
                n, _, v = p.partition("=")
                x[NAMES.index(n)] = math.log(float(v))
        else:
            for i, v in enumerate(w[1:1 + len(NAMES)]):
                x[i] = math.log(float(v))
    return x


def results(out):
    """What everybody did in one match: bench.json and the lines of player.log and host_world.jsonl."""
    b = json.load(open(os.path.join(out, "bench.json")))
    R = {}
    for o in b["bots"]:
        v = next((x for x in o["visits"] if x["s"] == b["pilot_idx"]), None)
        through = bool(v) and v["out"] > 0
        R[o["bot"]] = dict(t=v["out"] if through else b["race_clock"] + 20.0, through=through, skill=o["skill"], pounces=0, landed=0)
    dives = collections.defaultdict(list)
    for l in open(os.path.join(out, "player.log"), encoding="utf-8", errors="replace"):
        if "ev=down " in l and "src=dive" in l:
            kv = dict(x.split("=", 1) for x in l.split() if "=" in x)
            dives[kv.get("seat")].append((float(kv["t"]), kv.get("target")))
        elif "ev=summary" in l:
            kv = dict(x.split("=", 1) for x in l.split() if "=" in x)
            r = R.get(kv.get("seat"))
            if r is not None:
                for k in ("casts", "castsHit", "downs", "downsGiven", "falls", "kills", "grabs", "throws", "dives", "tackles", "emotes"):
                    r[k] = float(kv.get(k, 0))
    world = os.path.join(out, "host_world.jsonl")
    if os.path.exists(world):
        for l in open(world, encoding="utf-8", errors="replace"):
            if '"way_pounce"' in l:
                o = json.loads(l)
                r = R.get(o["bot"])
                if r is None:
                    continue
                r["pounces"] += 1
                r["landed"] += any(0 <= t - o["t"] < 1.7 and who == o["on"] for t, who in dives[o["bot"]])
    for r in R.values():
        r["score"] = -r["t"] + DOWN * r.get("downsGiven", 0) + FALL * r.get("kills", 0)
    return R


def trim(a, out):
    for f in ("host_world.jsonl", "player.log"):      # (a hundred kilobytes a match is enough)
        p = os.path.join(out, f)
        if os.path.exists(p) and not a.keep:
            lines = [l for l in open(p, encoding="utf-8", errors="replace") if any(w in l for w in KEEP)]
            open(p, "w", encoding="utf-8").writelines(lines)


class Still:
    """A match that an evolve.py stopped since had started."""

    def __init__(self, pid):
        self.pid, self.returncode = pid, None

    def poll(self):
        try:
            os.kill(self.pid, 0)
        except OSError:
            self.returncode = 0
        return self.returncode

    def kill(self):
        os.kill(self.pid, 9)


class Games:
    """Matches some at a time; only what this started is ever stopped."""

    def __init__(self, a):
        self.a, self.running = a, []
        self.env = dict(os.environ)
        if run_bench.WINE:
            self.env.update(WINEDEBUG="-all", WINEDLLOVERRIDES="mscoree,mshtml=")
        self.b = argparse.Namespace(film=False, real=False, frame=60, team=6, seconds=a.seconds, small_clock=False, extra="", width=1920)

    def play(self, todo, each):
        """todo: (tag, map, seed, genes file, whatever); each(out, whatever) when one is done."""
        todo = list(todo)
        while todo or self.running:
            while todo and len(self.running) < self.a.jobs:
                tag, key, seed, genes, what = todo.pop(0)
                out = os.path.abspath(os.path.join(self.a.out, tag, f"{key}_{seed}"))
                if os.path.exists(os.path.join(out, "bench.json")):
                    each(out, what)
                    continue
                os.makedirs(out, exist_ok=True)
                pid = os.path.join(out, "pid.txt")
                if os.name != "nt" and os.path.exists(pid):
                    old = Still(int(open(pid).read()))
                    if old.poll() is None:
                        self.running.append((old, out, what, time.time()))
                        continue
                c = run_bench.command(os.path.abspath(self.a.player), key, seed, out, self.b)
                c += ["-botHostBenchLog", "-botGenes", run_bench.seen(os.path.abspath(genes))] + shlex.split(self.a.extra)
                p = subprocess.Popen(c, cwd=os.path.dirname(os.path.abspath(self.a.player)), env=self.env,
                                     creationflags=0x4000 if os.name == "nt" else 0, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
                open(pid, "w").write(str(p.pid))
                self.running.append((p, out, what, time.time()))
                time.sleep(1.5)
            time.sleep(1)
            for r in self.running[:]:
                p, out, what, at = r
                if p.poll() is None and time.time() - at < max(1500, self.a.seconds * 5):
                    continue
                if p.poll() is None:
                    p.kill()
                self.running.remove(r)
                if os.path.exists(os.path.join(out, "bench.json")):
                    each(out, what)
                else:
                    print(f"{time.strftime('%H:%M:%S')} no bench.json in {out}, exit {p.returncode}", flush=True)


def fit(rows, mean):
    """A line and a bend for each number through the differences between the two of every pair: what a step of its spread is worth at
    `mean` (s), how sure that is, and where along it things are best."""
    A, y = [], []
    for r in rows:
        w, b = np.array(r["w"]), np.array(r["b"])
        A.append(np.concatenate([(w - b) / SD, (w * w - b * b) / SD ** 2 * .5, [1.0 if r["map"] == m else 0.0 for m in sorted({q["map"] for q in rows})]]))
        y.append(r["W"]["score"] - r["B"]["score"])
    A, y = np.array(A), np.array(y)
    d = len(NAMES)
    noise = max(float(np.var(y)), 1.0)
    # (what is known beforehand: a step of its spread is worth a second or so, a bend less; and one who hung somewhere for half a minute
    # says less than he seems to)
    prior = np.concatenate([np.full(d, 1 / 1.2 ** 2), np.full(d, 1 / .4 ** 2), np.full(A.shape[1] - 2 * d, 1 / 30.0 ** 2)])
    k = np.ones(len(y))
    for _ in range(8):
        cov = np.linalg.inv((A.T * k) @ A / noise + np.diag(prior))
        c = cov @ (A.T @ (k * y)) / noise
        left = y - A @ c
        noise = max(float(np.sum(k * left ** 2) / max(1.0, k.sum() - 1.0)), 1.0)
        k = np.minimum(1.0, 1.4 * math.sqrt(noise) / np.maximum(np.abs(left), .1))
    at = mean / SD
    slope = c[:d] + c[d:2 * d] * at
    J = np.concatenate([np.eye(d), np.diag(at)], axis=1)
    se = np.sqrt(np.diag(J @ cov[:2 * d, :2 * d] @ J.T))
    return slope, se, math.sqrt(noise)


def load(path):
    rows = [json.loads(l) for l in open(path)] if os.path.exists(path) else []
    for r in rows:
        for side in "wb":                       # (from before a number was added, or with one that is gone)
            if side in r:
                r[side] = (r[side] + [0.0] * len(NAMES))[:len(NAMES)]
    return rows


def show(rows, mean, out=sys.stdout):
    slope, se, noise = fit(rows, mean)
    print(f"{len(rows)} pairs, {noise:.1f} s of noise between two", file=out)
    print(f"{'':10s} {'now':>5s}  a step up is worth", file=out)
    for i in np.argsort(-np.abs(slope / se)):
        print(f"{NAMES[i]:10s} {math.exp(mean[i]):5.2f}  {slope[i]:+5.2f} +- {se[i]:.2f} s", file=out)


def evolve(a):
    os.makedirs(a.out, exist_ok=True)
    data, state = os.path.join(a.out, "rows.jsonl"), os.path.join(a.out, "state.json")
    st = json.load(open(state)) if os.path.exists(state) else {"round": 0, "mean": [0.0] * len(NAMES), "way": []}
    games, maps = Games(a), a.maps.split(",")
    while st["round"] < a.rounds:
        n, mean = st["round"], np.array((st["mean"] + [0.0] * len(NAMES))[:len(NAMES)])
        rows = load(data)
        have = {(r["map"], r["seed"]) for r in rows}
        todo = []
        for g in range(a.games):
            key, seed = maps[g % len(maps)], a.seed0 + n * 1000 + g
            folder = os.path.join(a.out, f"r{n}")
            os.makedirs(folder, exist_ok=True)
            genes = os.path.join(folder, f"{key}_{seed}.genes.txt")
            # (a match that was drawn for before is played as it was drawn)
            if os.path.exists(genes):
                x = read_rows(genes)
            else:
                rng, x = np.random.default_rng(seed), {}
                for k in range(1, 7):
                    step = rng.normal(size=len(NAMES)) * SD
                    x[f"W{k}"], x[f"B{k}"] = np.clip(mean + step, LO, HI), np.clip(mean - step, LO, HI)
                write_genes(genes, x)
            if (key, seed) not in have:
                todo.append((f"r{n}", key, seed, genes, (key, seed, x)))

        def each(out, what):
            key, seed, x = what
            R = results(out)
            with open(data, "a") as f:
                for k in range(1, 7):
                    f.write(json.dumps(dict(round=n, map=key, seed=seed, k=k, w=[round(float(v), 4) for v in x[f"W{k}"]], b=[round(float(v), 4) for v in x[f"B{k}"]],
                                            W=R[f"W{k}"], B=R[f"B{k}"])) + "\n")
            trim(a, out)
            print(f"{time.strftime('%H:%M:%S')} round {n} {key} {seed}: through {sum(r['through'] for r in R.values())}/12, middle {np.median([r['t'] for r in R.values()]):.0f} s, "
                  f"{sum(r['downsGiven'] for r in R.values()):.0f} put down, {sum(r['pounces'] for r in R.values())} pounces, {sum(r['landed'] for r in R.values())} landed", flush=True)

        games.play(todo, each)
        rows = load(data)
        slope, se, _ = fit(rows, mean)
        # (a second a step moves it by .6 of one, never by more than .7, and by less the less it is sure of)
        sure = (slope / se) ** 2
        move = np.clip(.6 * slope * sure / (1 + sure), -.7, .7) * SD
        show(rows, mean)
        st["way"].append([round(float(v), 4) for v in mean])
        st["mean"] = [float(v) for v in np.clip(mean + move, LO + .5 * SD * (LO < 0), HI - .5 * SD)]
        st["round"] = n + 1
        json.dump(st, open(state + ".tmp", "w"))
        os.replace(state + ".tmp", state)
        write_genes(os.path.join(a.out, f"after_{n}.txt"), {"*": st["mean"]})
        print(f"{time.strftime('%H:%M:%S')} round {n} done; now " + " ".join(f"{k}={math.exp(v):.2f}" for k, v in zip(NAMES, st["mean"])), flush=True)


def versus(a):
    """The settled numbers against others (--against; those as written without it): a team each, sides changed."""
    x, one = read_genes(a.versus), read_genes(a.against) if a.against else np.zeros(len(NAMES))
    folder = os.path.join(a.out, a.tag)
    os.makedirs(folder, exist_ok=True)
    files = {}
    for side in "WB":
        files[side] = os.path.join(folder, f"{side}.genes.txt")
        write_genes(files[side], {s: x if s[0] == side else one for s in SEATS})
    todo = [(os.path.join(a.tag, side), key, a.seed0 + g, files[side], (side, key, a.seed0 + g)) for g in range(a.games) for key in a.maps.split(",") for side in "WB"]
    data = os.path.join(folder, "rows.jsonl")
    done = {(r["side"], r["map"], r["seed"]) for r in load(data)}

    def each(out, what):
        if what in done:
            return
        R = results(out)
        trim(a, out)
        open(data, "a").write(json.dumps(dict(side=what[0], map=what[1], seed=what[2], bots=R)) + "\n")
        print(f"{time.strftime('%H:%M:%S')} {what}: " + told(load(data)), flush=True)

    Games(a).play(todo, each)
    print(told(load(data), True))


def told(rows, full=False):
    K = [("score", "score", 1), ("t", "s to the end", 1), ("downsGiven", "put down", 1), ("kills", "sent over an edge", 1), ("downs", "went down", 1), ("falls", "falls", 1),
         ("pounces", "pounces", 1), ("landed", "of them landed", 1), ("castsHit", "skills hit", 1)]
    D = collections.defaultdict(list)
    M = collections.defaultdict(lambda: [0.0, 0.0])
    first = 0
    by = collections.defaultdict(list)
    for r in rows:
        mine = [b for s, b in r["bots"].items() if s[0] == r["side"]]
        his = [b for s, b in r["bots"].items() if s[0] != r["side"]]
        for k, _, _ in K:
            m, h = np.mean([b.get(k, 0) for b in mine]), np.mean([b.get(k, 0) for b in his])
            D[k].append(m - h); M[k][0] += m / len(rows); M[k][1] += h / len(rows)
        by[(r["map"], r["seed"])].append(D["score"][-1])
        first += min(b["t"] for b in mine) < min(b["t"] for b in his)
    if not full:
        s = D["score"]
        return f"{len(s)} matches, score {np.mean(s):+.1f} +- {np.std(s) / math.sqrt(len(s)):.1f} s a bot, time {np.mean(D['t']):+.1f}, first in {first}"
    lines = [f"{len(rows)} matches; the first one in was the new team's in {first}"]
    for k, name, _ in K:
        d = np.array(D[k])
        lines.append(f"  {name:20s} new {M[k][0]:7.2f}   old {M[k][1]:7.2f}   {d.mean():+6.2f} +- {d.std() / math.sqrt(len(d)):.2f}")
    return "\n".join(lines)


def main():
    a = argparse.ArgumentParser()
    a.add_argument("--player")
    a.add_argument("--out", required=True)
    a.add_argument("--maps", default="early_1-1")
    a.add_argument("--rounds", type=int, default=8)
    a.add_argument("--games", type=int, default=24)
    a.add_argument("--jobs", type=int, default=4)
    a.add_argument("--seconds", type=int, default=300)
    a.add_argument("--seed0", type=int, default=20000)
    a.add_argument("--extra", default="")
    a.add_argument("--keep", action="store_true", help="the matches' whole logs")
    a.add_argument("--versus", help="a file of numbers")
    a.add_argument("--against", help="the other team's file of numbers (all as written without it)")
    a.add_argument("--tag", default="versus")
    a.add_argument("--show", action="store_true")
    a = a.parse_args()
    if a.show:
        st = json.load(open(os.path.join(a.out, "state.json"))) if os.path.exists(os.path.join(a.out, "state.json")) else {"mean": [0.0] * len(NAMES)}
        return show(load(os.path.join(a.out, "rows.jsonl")), np.array((st["mean"] + [0.0] * len(NAMES))[:len(NAMES)]))
    if not a.player:
        sys.exit("--player: the ChessFight.exe to play with")
    versus(a) if a.versus else evolve(a)


if __name__ == "__main__":
    main()

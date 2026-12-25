"""What makes a dive at somebody land, learnt from the bots' own dives (R1152, 12-25). See README.md.

  python chance.py D:/bench/evo [more folders] [--write Assets/Scripts/BotPlay/BotChance.cs]

Every folder below that holds a match (player.log and host_world.jsonl, whole or as evolve.py keeps them) gives its dives: what the one
that threw itself saw at that moment (way_pounce) and whether that one lay on the floor by it within 1.7 s. A small net (as many numbers
in as FEATURES names, HIDDEN cells, one out) is trained on them, looked at on matches it has not learnt from, and its numbers are written
into BotChance.cs between its two marks.
"""
import argparse, collections, json, os, sys
import numpy as np

FEATURES = ["leap", "air", "d", "al", "ac", "own", "up", "vy", "when", "sees", "turn"]
MOST = dict(d=(.3, 6.5), al=(-5, 5), ac=(0, 5), own=(-4, 5), up=(-1.8, 1.8), vy=(-6, 6), when=(0, 1.4), sees=(0, 180), turn=(0, 120))
HIDDEN = 8


def dives(folder):
    """(what it saw, did it land, the match) of every dive in the matches below a folder."""
    out = []
    for here, _, files in os.walk(folder):
        if "host_world.jsonl" not in files or "player.log" not in files or "bench.json" not in files:
            continue
        down = collections.defaultdict(list)
        for l in open(os.path.join(here, "player.log"), encoding="utf-8", errors="replace"):
            if "ev=down " in l and "src=dive" in l:
                kv = dict(x.split("=", 1) for x in l.split() if "=" in x)
                down[kv.get("seat")].append((float(kv["t"]), kv.get("target")))
        for l in open(os.path.join(here, "host_world.jsonl"), encoding="utf-8", errors="replace"):
            if '"way_pounce"' not in l or '"when"' not in l:
                continue
            o = json.loads(l)
            out.append((o, any(0 <= t - o["t"] < 1.7 and x == o["on"] for t, x in down[o["bot"]]), here))
    return out


def row(o):
    v = []
    for f in FEATURES:
        x = float(o[f])
        if f in MOST:
            lo, hi = MOST[f]
            x = (min(hi, max(lo, x)) - (lo + hi) / 2) / ((hi - lo) / 2)      # (-1 to 1)
        if f == "vy" and not o["air"]:
            x = 0.0
        v.append(x)
    return v


def forward(W, X):
    h = np.tanh(X @ W[0] + W[1])
    return h, 1 / (1 + np.exp(-(h @ W[2] + W[3])))


def train(X, y, seed=0, steps=1500, l2=2e-3, rate=.02):
    rng = np.random.default_rng(seed)
    W = [rng.normal(size=(X.shape[1], HIDDEN)) * .5, np.zeros(HIDDEN), rng.normal(size=HIDDEN) * .5, np.array(np.log(y.mean() / (1 - y.mean())))]
    m, v = [np.zeros_like(w) for w in W], [np.zeros_like(w) for w in W]
    for k in range(1, steps + 1):
        h, p = forward(W, X)
        e = (p - y) / len(y)
        b = np.outer(e, W[2]) * (1 - h * h)
        G = [X.T @ b + l2 * W[0], b.sum(0), h.T @ e + l2 * W[2], np.array(e.sum())]
        for i, g in enumerate(G):
            m[i] = .9 * m[i] + .1 * g
            v[i] = .999 * v[i] + .001 * g * g
            W[i] = W[i] - rate * (m[i] / (1 - .9 ** k)) / (np.sqrt(v[i] / (1 - .999 ** k)) + 1e-8)
    return W


def auc(p, y):
    r = np.empty(len(p))
    r[np.argsort(p)] = np.arange(1, len(p) + 1)
    n = y.sum()
    return (r[y == 1].sum() - n * (n + 1) / 2) / (n * (len(y) - n))


def main():
    a = argparse.ArgumentParser()
    a.add_argument("folders", nargs="+")
    a.add_argument("--write")
    a = a.parse_args()
    D = [d for f in a.folders for d in dives(f)]
    X, y = np.array([row(o) for o, _, _ in D]), np.array([h for _, h, _ in D], float)
    runs = {r: i for i, r in enumerate(sorted({r for _, _, r in D}))}
    fold = np.array([runs[r] % 6 for _, _, r in D])
    print(f"{len(y)} dives in {len(runs)} matches, landed {100 * y.mean():.0f} %")
    p = np.zeros(len(y))
    for k in range(6):
        p[fold == k] = np.mean([forward(train(X[fold != k], y[fold != k], s), X[fold == k])[1] for s in range(2)], axis=0)
    print(f"told apart in matches it has not learnt from: {auc(p, y):.3f} (.5: not at all, 1: always)")
    for lo in np.arange(0, 1, .1):
        m = (p >= lo) & (p < lo + .1)
        if m.sum() > 10:
            print(f"  it says {100 * lo:3.0f} - {100 * lo + 10:3.0f} %: {m.sum():4d} dives, landed {100 * y[m].mean():.0f} %")
    for c in (.25, .3, .35, .4, .45, .5):
        m = p >= c
        print(f"  only those of {c:.2f} and more: {100 * m.mean():.0f} % of them, landed {100 * y[m].mean():.0f} %")
    if a.write:
        W = train(X, y, 0, 2500)
        def say(name, w):
            v = [f"{float(x):.4f}f" for x in np.ravel(w)]
            return f"        static readonly float[] {name} =\n        {{\n" + "".join("            " + ", ".join(v[i:i + HIDDEN]) + ",\n" for i in range(0, len(v), HIDDEN)) + "        };\n"
        text = open(a.write, encoding="utf-8").read()
        head, rest = text.split("// <chance.py>", 1)
        tail = rest.split("// </chance.py>", 1)[1]
        with open(a.write, "w", encoding="utf-8", newline="\n") as f:
            f.write(head + "// <chance.py>\n" + f"        // ({len(y)} dives of {len(runs)} matches, {100 * y.mean():.0f} % landed; in matches it had not learnt from it told those that would from the others {auc(p, y):.2f}: .5 not at all, 1 always)\n"
                    + say("In", W[0]) + say("InAt", W[1]) + say("Out", W[2]) + f"        const float OutAt = {float(W[3]):.4f}f;\n        // </chance.py>" + tail)


if __name__ == "__main__":
    main()

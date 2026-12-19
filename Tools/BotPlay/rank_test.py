# The exam for "do the bots find hard what people find hard?": rank agreement (Spearman) of falls a beat, bots against people.
# Usage: python rank_test.py "<section name>=<run folder name>" [...]      people's side: people_beats.py (the section logs on this PC)
# Beats past the last one any bot fell on are left out (the bots say nothing about them). Read both numbers: the second leaves
# out the beats nobody falls on, which are easy to agree on. A 90 % range comes from resampling the beats.
import collections, contextlib, glob, io, json, os, random, runpy, statistics as st, sys
HERE = os.path.dirname(os.path.abspath(__file__))
with contextlib.redirect_stdout(io.StringIO()):
    people = runpy.run_path(os.path.join(HERE, 'people_beats.py'))['beats']
P = {b: st.mean(f for f, _, _ in v) for b, v in people.items() if len(v) >= 8}
def rk(x):
    s = sorted(range(len(x)), key=lambda i: x[i]); r = [0] * len(x); i = 0
    while i < len(s):
        j = i
        while j + 1 < len(s) and x[s[j + 1]] == x[s[i]]: j += 1
        for k in range(i, j + 1): r[s[k]] = (i + j) / 2
        i = j + 1
    return r
def rho(q):
    if len(q) < 3: return float('nan')
    a, b = rk([x for x, _ in q]), rk([y for _, y in q]); ma, mb = st.mean(a), st.mean(b)
    d = (sum((x - ma) ** 2 for x in a) * sum((y - mb) ** 2 for y in b)) ** .5
    return sum((x - ma) * (y - mb) for x, y in zip(a, b)) / d if d else float('nan')
sys.stdout.reconfigure(encoding='utf-8'); rows = []
for arg in sys.argv[1:]:
    sec, run = arg.split('=', 1); falls = collections.Counter(); bots = set()
    for p in glob.glob(f'C:/cf-gfx/botplay/runs/{run}/i*/pr_*.jsonl'):
        for l in io.open(p, encoding='utf-8'):
            if '"ev":"fall"' in l:
                o = json.loads(l)
                if o.get('section') == sec: falls[str(o.get('beat'))] += 1
            elif '"ev":"bot_summary"' in l: bots.add((p, json.loads(l).get('bot')))
    far = max((int(b.split()[0]) for b in falls if b.split()[0].isdigit()), default=-1)
    for full, m in P.items():
        k = full.split(' / ', 1)
        if k[0] == sec and k[-1].split()[0].isdigit() and int(k[-1].split()[0]) <= far:
            rows.append((full, m, falls[k[-1]] / max(1, len(bots))))
for full, m, b in rows: print(f'{m:5.2f} people | {b:5.2f} bots | {full}')
q = [(m, b) for _, m, b in rows]; hard = [x for x in q if x[0] > 0 or x[1] > 0]; random.seed(1)
bs = sorted(x for x in (rho([random.choice(q) for _ in q]) for _ in range(2000)) if x == x)
print(f'beats {len(q)}: agreement {rho(q):.2f} (90 % range {bs[len(bs)//20]:.2f} to {bs[-len(bs)//20]:.2f}) | without the beats nobody falls on ({len(hard)}): {rho(hard):.2f}')

# People's own per-beat results, every section log on this PC (read-only). Folder names (people) are never printed.
import csv, glob, io, os, sys, collections, statistics
getattr(sys.stdout,'reconfigure',lambda **k:None)(encoding='utf-8')
D = os.path.join(os.environ['USERPROFILE'], 'AppData/LocalLow/DefaultCompany/ChessFighter')
files = [(p, 'owner') for p in glob.glob(D + '/PawnRush/sections_*.csv')] + \
        [(p, 'tester:' + os.path.basename(os.path.dirname(p))) for p in glob.glob(D + '/PlayLogs/*/sections_*.csv')]
run = collections.defaultdict(lambda: dict(falls=0, secs=0.0, inside=None))   # (file, beat) -> one person's run
who = {}
for p, w in files:
    for r in csv.DictReader(io.open(p, encoding='utf-8-sig')):
        k = (p, r['beat']); who[k] = w; t = float(r['seconds']); e = r['event']; x = run[k]
        if e == 'enter': x['inside'] = t
        elif e == 'exit' and x['inside'] is not None: x['secs'] += t - x['inside']; x['inside'] = None
        elif e.startswith('fall'): x['falls'] += 1
beats = collections.defaultdict(list)
for k, x in run.items(): beats[k[1]].append((x['falls'], x['secs'], who[k]))
sec = collections.defaultdict(lambda: [set(), 0, set()])
for (p, b), x in run.items():
    s = sec[b.split(' / ')[0]]; s[0].add(p); s[1] += x['falls']; s[2].add(who[(p, b)])
print('files', len(files), 'beats', len(beats), 'beats with 10+ runs', sum(len(v) >= 10 for v in beats.values()))
for s, v in sorted(sec.items(), key=lambda kv: -len(kv[1][0])): print(f'{len(v[0]):3d} runs {v[1]:4d} falls {len(v[2]):2d} people | {s}')
print('--- hardest beats, 10+ runs (mean falls a run, owner / testers)')
rows = []
for b, v in beats.items():
    if len(v) < 10: continue
    o = [f for f, _, w in v if w == 'owner']; t = [f for f, _, w in v if w != 'owner']
    rows.append((statistics.mean(f for f, _, _ in v), b, len(v), statistics.mean(o) if o else None, len(t), statistics.mean(t) if t else None))
for m, b, n, o, nt, t in sorted(rows, reverse=True)[:16]:
    print(f'{m:5.2f} | n={n:2d} owner {o if o is None else round(o,2)} testers({nt}) {t if t is None else round(t,2)} | {b}')

"""Compare whole Pawn Rush matches section by section.

python -I full_cmp.py <runs dir> <run> [<run> ...]
For each run (its first instance's pr_*.jsonl): the end (reason, time), then per section index: its name, the median
time the bots came in, the median time spent there (to the next section's entry), falls, rescues by why, and the run's
fps median and frames over 50 ms. Prints no player or bot names.
"""
import collections
import glob
import json
import os
import statistics
import sys


def load(path):
    out = []
    with open(path, encoding='utf-8', errors='replace') as f:
        for line in f:
            try:
                out.append(json.loads(line))
            except ValueError:
                pass
    return out


def summary(runs_dir, run):
    files = sorted(glob.glob(os.path.join(runs_dir, run, 'i0', 'pr_*.jsonl')))
    if not files:
        print(run, 'no log')
        return
    evs = load(files[0])
    names, enter = {}, collections.defaultdict(dict)
    falls, rescues = collections.Counter(), collections.defaultdict(collections.Counter)
    fps, over50, end = [], 0, None
    for e in evs:
        ev = e.get('ev')
        if ev == 'section':
            names[e['idx']] = e['name']
            enter[e['idx']].setdefault(e['bot'], e['t'])
        elif ev == 'fall' and 'idx' in e:
            falls[e['idx']] += 1
        elif ev == 'rescue':
            rescues[e.get('idx', -1)][e.get('why', '?')] += 1
        elif ev == 'frame_stats':
            fps.append(e.get('fps', 0))
            over50 += e.get('over50', 0)
        elif ev == 'match_end':
            end = e
    print('==', run, '| end', (end['reason'], round(end['t'], 1)) if end else None,
          '| fps median', round(statistics.median(fps), 1) if fps else '-', '| frames over 50 ms', over50)
    idxs = sorted(names)
    for n, i in enumerate(idxs):
        ins = enter[i]
        med_in = statistics.median(ins.values()) if ins else float('nan')
        spent = []
        if n + 1 < len(idxs):
            nxt = enter[idxs[n + 1]]
            spent = [nxt[b] - t for b, t in ins.items() if b in nxt]
        sp = (round(statistics.median(spent)), round(max(spent))) if spent else ('-', '-')
        print('  %d %-14s in %5.0f s | spent median %s max %s (n %d) | falls %d | rescues %s'
              % (i, names[i][:14], med_in, sp[0], sp[1], len(spent), falls[i], dict(rescues[i]) or '-'))


if __name__ == '__main__':
    for r in sys.argv[2:]:
        summary(sys.argv[1], r)

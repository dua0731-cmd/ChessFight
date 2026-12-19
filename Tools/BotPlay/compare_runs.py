"""Compare two sets of bot self-play logs seed by seed (AI bot test).

Usage: python compare_runs.py --a <folder>[,<folder>...] --b <folder>[,<folder>...] [--until 300] [--out compare.md]

Stage 0 uses it for "headless vs rendered": --a the headless runs, --b the runs with a graphics device. Later it can
compare two bot brains or two game versions. For every seed found on both sides it counts, up to --until race
seconds, the falls, knockdowns, stuck lines, checkpoints and the furthest section any bot entered. A seed played
several times on one side shows the spread between those plays, the noise that the physics' own run-to-run
differences make. A B value is "inside" when it lies within A's range, widened by the larger of 2 standard deviations
and 10 % of A's mean. A match that ended or was stopped before --until is left out. Standard library only.
"""
import argparse
import glob
import json
import os
import statistics
from collections import defaultdict

MEASURES = ('falls', 'downs', 'stuck', 'checkpoints', 'furthest')


def counts(path, until):
    """The measures up to `until` race seconds; seed None when the match did not run that long (cut short)."""
    c = dict.fromkeys(MEASURES, 0)
    seed = None
    headless = None
    reached = 0.0
    with open(path, encoding='utf-8') as f:
        for line in f:
            line = line.strip()
            if not line:
                continue
            try:
                e = json.loads(line)
            except json.JSONDecodeError:
                continue
            k = e.get('ev')
            if k == 'match_start':
                seed = e.get('seed')
                headless = e.get('headless')
                continue
            reached = max(reached, e.get('t', 0))
            if e.get('t', 0) > until:
                continue
            if k == 'fall':
                c['falls'] += 1
            elif k == 'down':
                c['downs'] += 1
            elif k == 'stuck':
                c['stuck'] += 1
            elif k == 'checkpoint':
                c['checkpoints'] += 1
            elif k == 'section':
                c['furthest'] = max(c['furthest'], e.get('idx', 0))
    if reached < until - 1.0:
        seed = None   # ended (or was stopped) before `until`: its counts would be short
    return seed, headless, c


def gather(folders, until):
    by_seed = defaultdict(list)
    kinds = set()
    for folder in folders.split(','):
        for path in sorted(glob.glob(os.path.join(folder, '**', 'pr_*.jsonl'), recursive=True)):
            seed, headless, c = counts(path, until)
            if seed is not None:
                by_seed[seed].append(c)
                kinds.add(headless)
    return by_seed, kinds


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--a', required=True)
    ap.add_argument('--b', required=True)
    ap.add_argument('--until', type=float, default=300)
    ap.add_argument('--out')
    a = ap.parse_args()
    A, kinds_a = gather(a.a, a.until)
    B, kinds_b = gather(a.b, a.until)
    seeds = sorted(set(A) & set(B))
    lines = [f'# Compare runs: A = {a.a} (headless {sorted(kinds_a, key=str)}), '
             f'B = {a.b} (headless {sorted(kinds_b, key=str)}), first {a.until:.0f} s of each match\n']
    if not seeds:
        lines.append('No seed is on both sides.')
    inside = total = 0
    for seed in seeds:
        lines.append(f'## Seed {seed}: A played {len(A[seed])} times, B {len(B[seed])} times\n')
        lines.append('| measure | A values | A mean | A sd | B values | B inside A? |')
        lines.append('|---|---|---|---|---|---|')
        for m in MEASURES:
            av = [c[m] for c in A[seed]]
            bv = [c[m] for c in B[seed]]
            mean = statistics.mean(av)
            sd = statistics.stdev(av) if len(av) > 1 else 0.0
            margin = max(2 * sd, .1 * abs(mean))
            lo, hi = min(av) - margin, max(av) + margin
            ok = [lo <= v <= hi for v in bv]
            inside += sum(ok)
            total += len(ok)
            verdict = ', '.join('yes' if o else 'NO' for o in ok)
            lines.append(f'| {m} | {av} | {mean:.1f} | {sd:.1f} | {bv} | {verdict} |')
        lines.append('')
    if total:
        lines.append(f'**{inside} of {total} B values inside A\'s spread.** Few plays a seed make the spread rough: '
                     'read a NO next to a wide A range as "look again", not as a difference.')
        lines.append('')
        # A ragdoll match is chaotic: any tiny difference (another random draw, a thread's timing) sends the same seed
        # down another path, while plays on one side can be nearly bit-exact (no spread at all). So also look across
        # seeds: a real difference between A and B pushes most seeds the same way.
        lines.append('## Across seeds: B against A\'s mean, in % (+ = more in B)\n')
        lines.append('| measure | each seed | mean | seeds higher / lower |')
        lines.append('|---|---|---|---|')
        for m in MEASURES:
            diffs = []
            for seed in seeds:
                am = statistics.mean(c[m] for c in A[seed])
                bm = statistics.mean(c[m] for c in B[seed])
                if am:
                    diffs.append(100.0 * (bm - am) / am)
            if not diffs:
                continue
            up = sum(1 for d in diffs if d > 0)
            down = sum(1 for d in diffs if d < 0)
            lines.append(f'| {m} | {", ".join(f"{d:+.0f}" for d in diffs)} | {statistics.mean(diffs):+.1f} | {up} / {down} |')
    text = '\n'.join(lines) + '\n'
    if a.out:
        with open(a.out, 'w', encoding='utf-8') as f:
            f.write(text)
        print('wrote', a.out)
    else:
        print(text)


if __name__ == '__main__':
    main()

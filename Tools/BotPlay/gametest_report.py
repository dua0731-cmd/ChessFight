"""The game-test report (PLAN_1219.md W3): what the bots' whole matches say about the game, for the people who make it.

  python gametest_report.py <run dir or glob> [...] [--md out.md]

Per section: matches, time across (median, p90), falls a bot by skill group and the three worst beats, rescues by why
and their hot spots (2 m cells), where bots stood still (stuck lines), matches where the section took 3x its median.
Then the errors the game threw (grouped), slow frames, how matches ended. Bots are counted, never named; no player
names or ids.
"""
import collections
import glob
import os
import statistics
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from scoreboard import events  # noqa: E402


def cell(p):
    return '(%d, %d, %d)' % (round(p[0] / 2) * 2, round(p[1]), round(p[2] / 2) * 2) if p else '?'


def main(argv):
    md = None
    if '--md' in argv:
        i = argv.index('--md')
        md, argv = argv[i + 1], argv[:i] + argv[i + 2:]
    logs = []
    for pat in argv:
        for run in sorted(glob.glob(pat)):
            logs += sorted(glob.glob(os.path.join(run, 'i*', 'pr_*.jsonl')))
    across = collections.defaultdict(list)          # section -> [(seconds, log)]
    falls = collections.defaultdict(collections.Counter)    # section -> skill -> falls
    bots_in = collections.defaultdict(collections.Counter)  # section -> skill -> bots
    beats = collections.defaultdict(collections.Counter)
    resc = collections.defaultdict(collections.Counter)
    hot = collections.defaultdict(collections.Counter)
    stuck = collections.defaultdict(collections.Counter)
    errors = collections.Counter()
    ends = collections.Counter()
    sides = collections.Counter()
    times = []
    slow = collections.Counter()
    matches = 0
    for log in logs:
        names, skill, enter = [], {}, collections.defaultdict(dict)
        for e in events(log):
            k = e.get('ev')
            if k == 'match_start':
                if enter:
                    pass
                names = e.get('sections', [])
                matches += 1
            elif k == 'bot_info':
                skill[e['bot']] = e.get('skill', '?')
            elif k == 'section':
                i = e['idx']
                if e['bot'] not in enter[i]:
                    enter[i][e['bot']] = e['t']
                    if i < len(names):
                        bots_in[names[i]][skill.get(e['bot'], '?')] += 1
                    if i - 1 in enter and e['bot'] in enter[i - 1] and i - 1 < len(names):
                        across[names[i - 1]].append((e['t'] - enter[i - 1][e['bot']], log))
            elif k == 'fall' and 'idx' in e and e['idx'] < len(names):
                n = names[e['idx']]
                falls[n][skill.get(e.get('bot'), '?')] += 1
                beats[n][str(e.get('beat', '?'))[:40]] += 1
            elif k == 'rescue' and 0 <= e.get('idx', -1) < len(names):
                n = names[e['idx']]
                resc[n][e.get('why', '?')] += 1
                hot[n][cell(e.get('from'))] += 1
            elif k == 'stuck' and 0 <= e.get('idx', -1) < len(names):
                stuck[names[e['idx']]][cell(e.get('pos') or e.get('at'))] += 1
            elif k == 'error':
                errors[(e.get('type', ''), (e.get('msg') or '')[:120])] += 1
            elif k == 'slow_frame':
                slow[names[e['idx']] if 0 <= e.get('idx', -1) < len(names) else '?'] += 1
            elif k == 'match_end':
                ends[e.get('reason', '?')] += 1
                times.append(e.get('t', 0))
                if e.get('reason') == 'crown':
                    sides[e.get('winner')] += 1
                enter = collections.defaultdict(dict)
    out = ['# Game-test report: %d logs, %d matches' % (len(logs), matches), '',
           'Match ends: %s; match time median %.0f s; crown wins white %d, black %d.' % (dict(ends), statistics.median(times) if times else 0, sides.get(0, 0), sides.get(1, 0)), '',
           '| section | crossings | time median / p90 s | falls a bot (novice / average / good) | worst beats (falls) | rescues | rescue hot spots | stood still at | slow sections |',
           '|---|---|---|---|---|---|---|---|---|']
    order = sorted(set(list(across) + list(falls) + list(bots_in)), key=lambda n: -sum(falls[n].values()) / max(1, sum(bots_in[n].values())))
    for n in order:
        ts = sorted(s for s, _ in across[n])
        med = statistics.median(ts) if ts else 0
        p90 = ts[int(.9 * (len(ts) - 1))] if ts else 0
        by = ' / '.join('%.2f' % (falls[n][g] / bots_in[n][g]) if bots_in[n][g] else '-' for g in ('novice', 'average', 'good'))
        out.append('| %s | %d | %.0f / %.0f | %s | %s | %s | %s | %s | %d |' % (
            n, len(ts), med, p90, by, ', '.join('%s %d' % kv for kv in beats[n].most_common(3)) or '-',
            ' '.join('%s %d' % kv for kv in resc[n].most_common()) or '-',
            ', '.join('%s x%d' % kv for kv in hot[n].most_common(3)) or '-',
            ', '.join('%s x%d' % kv for kv in stuck[n].most_common(3)) or '-', slow[n]))
    out += ['', '## Errors the game threw (grouped)', '']
    out += ['- %d x %s: %s' % (c, t, m) for (t, m), c in errors.most_common(15)] or ['- none']
    text = '\n'.join(out)
    # (r12-s21: the PC's queue runs this where its own folder is not on the path - ModuleNotFoundError)
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    from why_stuck import section_text  # (the cloud task's view of why bots stood still)
    text += '\n' + section_text(argv)
    from people_gates import section_text as gates_text  # (dives and their gates by skill: the people layer's numbers)
    text += '\n' + gates_text(argv)
    sys.stdout.reconfigure(encoding='utf-8')
    print(text)
    if md:
        open(md, 'w', encoding='utf-8').write(text + '\n')


if __name__ == '__main__':
    main(sys.argv[1:])

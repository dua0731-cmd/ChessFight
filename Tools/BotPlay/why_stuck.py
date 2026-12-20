"""Why bots stood still: for the cloud task, which cannot read the logs (docs/bot-status.md section 1).

  python why_stuck.py <run dir or glob> [...] [--md out.md]

Also called by scoreboard.py and gametest_report.py, whose --md file then ends with this section.

For each section with rescues, its worst hot spots (2 m cells). For each spot: rescues by why, what the bots' stuck
lines said (intent, pawn state, along / route), and the way and social lines each bot wrote in the 30 s before its
rescue (event and its one telling field), counted. Bots are counted, never named; no player names or ids.
"""
import collections
import glob
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from scoreboard import events  # noqa: E402

# (r12-s22: the kitchen's rescues sat in its pans, whose own rule logs kitchen_*: the section rules' lines are kept too)
KEEP = ('way_', 'soc', 'mg_', 'net_rebase', 'fall', 'eyes_hold', 'hold', 'kitchen_', 'vault_', 'stables_', 'rampart_',
        'knight_', 'route_', 'garden_')
TELL = ('why', 'what', 'on', 'kind', 'state', 'act', 'from_kind', 'link', 'how')
LOOK_BACK = 30.0


def cell(p):
    try:
        return '(%d, %d, %d)' % (round(p[0] / 2) * 2, round(p[1]), round(p[2] / 2) * 2)
    except (TypeError, IndexError, ValueError):
        return '?'


def desc(e):
    k = e.get('ev', '?')
    for f in TELL:
        v = e.get(f)
        if isinstance(v, (str, int)) and not isinstance(v, bool):
            return '%s.%s=%s' % (k, f, str(v)[:24])
    return k


# (for the example lines only: a few numbers that tell a wait apart - in how many s its pick comes, the claims, its breath)
EXTRA = ('in_s', 'claims', 'sta', 'misses', 'd', 'up', 'v', 'mv')


def extra(e):
    xs = ['%s %s' % (f, e[f]) for f in EXTRA if isinstance(e.get(f), (int, float)) and not isinstance(e.get(f), bool)]
    return ' (' + ', '.join(xs) + ')' if xs else ''


class Spot:
    def __init__(self):
        self.why = collections.Counter()
        self.intent = collections.Counter()
        self.state = collections.Counter()
        self.before = collections.Counter()     # event descriptions, each counted once a rescue
        self.last = collections.Counter()       # the last way line before the rescue
        self.along = []
        self.example = None                     # one rescued bot's last lines, in order, with seconds before the rescue


def read(path, spots):
    names = []
    recent = collections.defaultdict(lambda: collections.deque(maxlen=60))
    stuck_at = {}
    t = 0.0
    for e in events(path):
        k = e.get('ev') or ''
        if isinstance(e.get('t'), (int, float)):
            t = e['t']
        bot = e.get('bot')
        if k == 'match_start':
            names = e.get('sections', names) or names
            recent.clear()
            stuck_at.clear()
            continue
        if bot is not None and k.startswith(KEEP):
            recent[bot].append((t, desc(e), extra(e)))
        if k == 'stuck':
            stuck_at[bot] = e
        elif k == 'rescue':
            i = e.get('idx', -1)
            name = names[i] if isinstance(i, int) and 0 <= i < len(names) else str(i)
            s = spots[name][cell(e.get('from'))]
            s.why[e.get('why', '?')] += 1
            st = stuck_at.pop(bot, None)
            if st is not None:
                s.intent[str(st.get('intent'))[:40]] += 1
                s.state[str(st.get('state'))] += 1
                if isinstance(st.get('along'), (int, float)) and isinstance(st.get('route_m'), (int, float)):
                    s.along.append('%.0f/%.0f' % (st['along'], st['route_m']))
            seen = set()
            lastway = None
            for (tt, d, _x) in recent.get(bot, ()):
                if t - tt <= LOOK_BACK:
                    seen.add(d)
                    if d.startswith('way_'):
                        lastway = d
            for d in seen:
                s.before[d] += 1
            if s.example is None:
                s.example = ['-%.0f %s%s' % (t - tt, d, x) for (tt, d, x) in list(recent.get(bot, ()))[-10:] if t - tt <= 60.0]
            s.last[lastway or 'none'] += 1
            recent.pop(bot, None)


def collect(patterns):
    spots = collections.defaultdict(lambda: collections.defaultdict(Spot))
    for pat in patterns:
        for run in sorted(glob.glob(pat)):
            for log in sorted(glob.glob(os.path.join(run, 'i*', 'pr_*.jsonl')) + glob.glob(os.path.join(run, 'i*', 'pr_*.jsonl.gz'))):
                read(log, spots)
    return spots


def text(spots, sections=6, cells=3):
    out = ['', '## Why bots stood still (rescues, measured)', '']
    order = sorted(spots, key=lambda n: -sum(sum(s.why.values()) for s in spots[n].values()))
    if not order:
        return '\n'.join(out + ['- no rescues'])
    for n in order[:sections]:
        total = sum(sum(s.why.values()) for s in spots[n].values())
        out.append('### %s: %d rescues' % (n, total))
        for c, s in sorted(spots[n].items(), key=lambda kv: -sum(kv[1].why.values()))[:cells]:
            out.append('- **%s** %s' % (c, ' '.join('%s %d' % kv for kv in s.why.most_common())))
            if s.intent:
                out.append('  - intent: %s; state: %s; along/route: %s' % (
                    ', '.join('%s x%d' % kv for kv in s.intent.most_common(3)),
                    ', '.join('%s x%d' % kv for kv in s.state.most_common(2)), ' '.join(s.along[:6])))
            out.append('  - last way line: %s' % ', '.join('%s x%d' % kv for kv in s.last.most_common(3)))
            out.append('  - in the 30 s before: %s' % ', '.join('%s x%d' % kv for kv in s.before.most_common(6)))
            if s.example:
                out.append('  - one bot, its last lines (s before the rescue): %s' % ' > '.join(s.example))
        out.append('')
    return '\n'.join(out)


def section_text(patterns):
    """For the other reports: never fails them."""
    try:
        return text(collect(patterns))
    except Exception as ex:  # noqa: BLE001
        return '\n## Why bots stood still\n\n- why_stuck.py failed: %s\n' % type(ex).__name__


def main(argv):
    md = None
    if '--md' in argv:
        i = argv.index('--md')
        md, argv = argv[i + 1], argv[:i] + argv[i + 2:]
    t = text(collect(argv))
    sys.stdout.reconfigure(encoding='utf-8')
    print(t)
    if md:
        with open(md, 'w', encoding='utf-8') as f:
            f.write(t + '\n')


if __name__ == '__main__':
    main(sys.argv[1:])

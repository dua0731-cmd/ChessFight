"""The scoreboard (PLAN_1219.md section 4): one row a section over section pilots and whole matches.

  python scoreboard.py <run dir or glob> [...] [--before <run dir or glob> ...] [--md out.md]

A row: runs, bots in, bots through with no rescue (a rescue is a failure), rescues by why, time across (median, slowest;
from the section's map when the pilot waited for it), falls a bot and the two worst beats, stuck and idle lines, the way
map (no way / partial), and errors. A section pilot counts only its own section. A footer a run: its end, fps, speed.
No player names or ids are printed (bots are counted, not named).
"""
import collections
import glob
import gzip
import json
import os
import statistics
import sys

SKIP = ('"ev":"rec"', '"ev":"pos"', '"ev":"fx"', '"ev":"way_plan"')


def events(path):
    with (gzip.open if path.endswith('.gz') else open)(path, 'rt', encoding='utf-8', errors='replace') as fh:
        for line in fh:
            if any(s in line for s in SKIP):
                continue
            try:
                yield json.loads(line)
            except ValueError:
                pass


class Row:
    def __init__(self):
        self.runs = 0
        self.bots = 0
        self.clean = 0
        self.through = 0
        self.times = []
        self.rescues = collections.Counter()
        self.falls = 0
        self.beats = collections.Counter()
        self.stuck = 0
        self.idle = 0
        self.ways = set()
        self.errors = 0


def read_log(path, rows, foot):
    names, enter, ready = [], collections.defaultdict(dict), {}
    rescued = collections.defaultdict(set)
    resc = collections.defaultdict(collections.Counter)
    falls = collections.Counter()
    beats = collections.defaultdict(collections.Counter)
    stuck, idle = collections.Counter(), collections.Counter()
    ways, errors = {}, []
    fps, over50, speed = [], 0, []
    end = None
    for e in events(path):
        k = e.get('ev')
        if k == 'match_start':
            names = e.get('sections', names)
        elif k == 'section':
            enter[e['idx']].setdefault(e['bot'], e['t'])
        elif k == 'way_map':
            s = e.get('sec')
            if s is not None and s not in ready:
                ready[s] = e['t']
                fs = e.get('from_start_s')
                ways[s] = 'NO WAY' if fs is not None and fs >= 9999 else ('partial' if e.get('partial_at') else 'way')
        elif k == 'rescue':
            i = e.get('idx', -1)
            resc[i][e.get('why', '?')] += 1
            rescued[i].add(e.get('bot'))
        elif k == 'fall' and 'idx' in e:
            falls[e['idx']] += 1
            beats[e['idx']][str(e.get('beat', '?'))[:28]] += 1
        elif k == 'stuck':
            stuck[e.get('idx', -1)] += 1
        elif k == 'way_idle':
            idle[e.get('sec', -1)] += 1
        elif k == 'error':
            errors.append((e.get('t', 0), e.get('type', ''), (e.get('msg') or '')[:90]))
        elif k == 'frame_stats':
            fps.append(e.get('fps', 0))
            over50 += e.get('over50', 0)
            if isinstance(e.get('speed'), (int, float)):
                speed.append(e['speed'])
        elif k == 'match_end':
            end = e
    if not enter:
        foot.append((path, end, fps, over50, speed, errors, 'no section entered'))
        return
    pilot = end is not None and str(end.get('reason', '')).startswith('pilot')
    idxs = sorted(enter)
    if pilot:
        idxs = idxs[:1]
    for i in idxs:
        name = names[i] if i < len(names) else 'section %d' % i
        r = rows[name]
        r.runs += 1
        ins = enter[i]
        r.bots += len(ins)
        nxt = enter.get(i + 1, {})
        for b, t in ins.items():
            if b in nxt:
                r.through += 1
                if b not in rescued[i]:
                    r.clean += 1
                r.times.append(nxt[b] - max(t, ready.get(i, t)))
        r.rescues.update(resc[i])
        r.falls += falls[i]
        r.beats.update(beats[i])
        r.stuck += stuck[i]
        r.idle += idle[i]
        if i in ways:
            r.ways.add(ways[i])
        r.errors += len(errors) if pilot else 0
    foot.append((path, end, fps, over50, speed, errors, 'pilot' if pilot else 'match'))


def collect(patterns):
    rows, foot = collections.defaultdict(Row), []
    for pat in patterns:
        for run in sorted(glob.glob(pat)):
            for inst in sorted(glob.glob(os.path.join(run, 'i*'))):
                logs = sorted(glob.glob(os.path.join(inst, 'pr_*.jsonl')) + glob.glob(os.path.join(inst, 'pr_*.jsonl.gz')))
                for log in logs:
                    read_log(log, rows, foot)
    return rows, foot


def pct(a, b):
    return 100.0 * a / b if b else float('nan')


def table(rows, before=None):
    out = ['| section | runs | bots | clean % | through % | time med / max s | rescues | falls a bot | worst beats | stuck / idle | way | errors |',
           '|---|---|---|---|---|---|---|---|---|---|---|---|']
    for name in sorted(rows, key=lambda n: pct(rows[n].clean, rows[n].bots)):
        r = rows[name]
        clean = pct(r.clean, r.bots)
        med = statistics.median(r.times) if r.times else float('nan')
        cell_clean = '%.0f' % clean
        cell_time = '%.0f / %.0f' % (med, max(r.times)) if r.times else '-'
        if before is not None and name in before:
            b = before[name]
            cell_clean += ' (%+.0f)' % (clean - pct(b.clean, b.bots))
            if r.times and b.times:
                cell_time += ' (%+.0f)' % (med - statistics.median(b.times))
        worst = ', '.join('%s %.1f' % (k, v / max(r.bots, 1)) for k, v in r.beats.most_common(2))
        out.append('| %s | %d | %d | %s | %.0f | %s | %s | %.2f | %s | %d / %d | %s | %d |' % (
            name, r.runs, r.bots, cell_clean, pct(r.through, r.bots), cell_time,
            ' '.join('%s %d' % kv for kv in r.rescues.most_common()) or '-', r.falls / max(r.bots, 1), worst or '-',
            r.stuck, r.idle, '/'.join(sorted(r.ways)) or '-', r.errors))
    return '\n'.join(out)


def footer(foot):
    out = ['', '| run | kind | end | fps median | frames over 50 ms | sim speed | errors |', '|---|---|---|---|---|---|---|']
    for path, end, fps, over50, speed, errors, kind in foot:
        run = os.path.basename(os.path.dirname(os.path.dirname(path))) + '/' + os.path.basename(os.path.dirname(path))
        out.append('| %s | %s | %s | %s | %d | %s | %d %s |' % (
            run, kind, '%s %.0f s' % (end.get('reason'), end.get('t', 0)) if end else 'none',
            '%.1f' % statistics.median(fps) if fps else '-', over50,
            '%.2f' % statistics.median(speed) if speed else '-', len(errors),
            ('(' + errors[0][1] + ': ' + errors[0][2] + ')') if errors else ''))
    return '\n'.join(out)


def main(argv):
    md = None
    if '--md' in argv:
        i = argv.index('--md')
        md = argv[i + 1]
        argv = argv[:i] + argv[i + 2:]
    now, before = argv, None
    if '--before' in argv:
        i = argv.index('--before')
        now, before = argv[:i], argv[i + 1:]
    rows, foot = collect(now)
    brows = collect(before)[0] if before else None
    text = table(rows, brows) + '\n' + footer(foot)
    # (r12-s21: the PC's queue runs this where its own folder is not on the path - ModuleNotFoundError)
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    from why_stuck import section_text  # (the cloud task's view of why bots stood still)
    text += '\n' + section_text(now)
    from people_gates import section_text as gates_text  # (dives, their gates and falls after a shove)
    text += '\n' + gates_text(now)
    sys.stdout.reconfigure(encoding='utf-8')
    print(text)
    if md:
        with open(md, 'w', encoding='utf-8') as f:
            f.write(text + '\n')


def safe_main(argv):
    """(r11-s20, the first sweep the PC's queue ran: "No report was made", cause unseen from the cloud. A failure now
    still writes the --md file, with the error, so the results file shows why.)"""
    try:
        main(argv)
    except Exception:  # noqa: BLE001
        import traceback
        text = '## scoreboard.py failed\n\n```\n%s```\n' % traceback.format_exc()
        if '--md' in argv:
            with open(argv[argv.index('--md') + 1], 'w', encoding='utf-8') as f:
                f.write(text)
        print(text.encode('ascii', 'replace').decode('ascii'))
        # (exit 0: the queue then takes the --md file, error and all)


if __name__ == '__main__':
    safe_main(sys.argv[1:])

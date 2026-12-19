"""Sword Fight bot matches, headless, and their report (the PC's run queue, kind `sword`: docs/bot-status.md section 7).

  python -I sword_run.py <tag> [--seed N] [--instances 1-6] [--matches 1-50] [--extra=-bot... flags]

The game build is build_way1 (its bot DLL has SwordBotRunner: -botMatch sword). The players are started by run_bots.py
(imported, --mode sword), into C:/cf-gfx/botplay/runs/<tag>/i<k>/. The report goes to
C:/cf-gfx/botplay/runs/sword_report_<tag>.md: matches, ends, scores, and per skill level what the bots did (cuts, hits,
falls, time down and at the edge). Team size: -botTeamSize N in --extra (1-6), 3 if not given. Standard library only;
every number is measured, not verified.
"""
import collections
import glob
import json
import os
import statistics
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from sweep_all import RUNS  # noqa: E402
import run_bots  # noqa: E402

EXE = 'C:/cf-gfx/botplay/build_way1/ChessFightBots.exe'


def parse(argv):
    tag, seed, instances, matches, extra = None, 50000, 6, 2, []
    i = 0
    while i < len(argv):
        a = argv[i]
        if a.startswith('--extra='):
            extra.append(a[len('--extra='):])
            extra += argv[i + 1:]
            break
        if a in ('--seed', '--instances', '--matches') and i + 1 < len(argv):
            v = int(argv[i + 1])
            if a == '--seed':
                seed = v
            elif a == '--instances':
                instances = max(1, min(6, v))
            else:
                matches = max(1, min(50, v))
            i += 2
            continue
        if tag is None and not a.startswith('-'):
            tag = a
        i += 1
    words = ' '.join(extra).split()
    team = 3
    if '-botTeamSize' in words:
        k = words.index('-botTeamSize')
        if k + 1 < len(words) and words[k + 1].isdigit():
            team = max(1, min(6, int(words[k + 1])))
            del words[k:k + 2]
    return tag or 'sword', seed, instances, matches, team, words


def read(path):
    with open(path, encoding='utf-8', errors='replace') as fh:
        for line in fh:
            try:
                yield json.loads(line)
            except ValueError:
                pass


def med(xs):
    return statistics.median(xs) if xs else float('nan')


def report(out, tag, team, seed):
    ends, winners, scores, clocks, walls, errors = collections.Counter(), collections.Counter(), [], [], [], collections.Counter()
    sizes = collections.Counter()
    per = collections.defaultdict(list)          # skill -> bot_summary lines
    by_style = collections.defaultdict(list)     # style -> bot_summary lines
    pieces = collections.defaultdict(lambda: [0, 0])   # piece -> [falls, play_s]
    wins_by_skill = collections.Counter()
    fails = []
    logs = sorted(glob.glob(os.path.join(out, 'i*', 'sw_*.jsonl')))
    pair_games = collections.defaultdict(lambda: [0, 0, 0])   # 'a vs b' (a <= b by rank) -> [a wins, b wins, draws]
    rank = {'novice': 0, 'average': 1, 'good': 2}
    for log in logs:
        bots, end, sides = [], None, {}
        for e in read(log):
            k = e.get('ev')
            if k == 'match_start':
                sizes[e.get('team_size')] += 1
            if k == 'bot_info':
                sides.setdefault(e.get('team'), []).append(e.get('skill', '?'))
            if k == 'bot_summary':
                bots.append(e)
            elif k == 'match_end':
                end = e
            elif k == 'error':
                errors[(e.get('type', ''), (e.get('msg') or '')[:100])] += 1
        if end is None:
            ends['no end'] += 1
            continue
        ends[end.get('reason')] += 1
        winners[end.get('winner')] += 1
        scores.append(end.get('white', 0) + end.get('black', 0))
        clocks.append(end.get('clock', 0))
        walls.append(end.get('wall_s', 0))
        if len(sides.get(0, [])) == 1 and len(sides.get(1, [])) == 1:
            w, b_ = sides[0][0], sides[1][0]
            lo, hi = sorted((w, b_), key=lambda x: rank.get(x, 9))
            g = pair_games['%s vs %s' % (lo, hi)]
            win = end.get('winner')
            if win == 'draw':
                g[2] += 1
            else:
                won = w if win == 'white' else b_
                g[0 if (won == lo and lo != hi) or (lo == hi and win == 'white') else 1] += 1
        for b in bots:
            per[b.get('skill', '?')].append(b)
            by_style[b.get('style', '?')].append(b)
            pc = pieces[b.get('piece') or '?']
            pc[0] += b.get('falls', 0)
            pc[1] += b.get('play_s', 0)
    for m in glob.glob(os.path.join(out, 'i*', 'matches.jsonl')):
        for e in read(m):
            if e.get('reason') == 'fail':
                fails.append(e.get('why', ''))
    o = ['# Sword Fight bots: %s (measured, not verified)' % tag, '',
         '- Matches: %d logs, %s a side, seed %d; ends %s; winners %s.' % (
             len(logs), '/'.join(str(k) for k in sorted(sizes, key=str)) or team, seed, dict(ends) or '-', dict(winners) or '-'),
         '- Falls a match (both sides): median %.0f; match clock median %.0f s; wall a match median %.0f s.' % (
             med(scores), med(clocks), med(walls))]
    if fails:
        o.append('- Runner failures: %s' % '; '.join(sorted(set(fails))[:5]))
    o += ['', '| level | bots | cuts a min | hits a min | hits a cut | knocked down a min | falls a min | down % | at the edge % | m a min | lapses a min |',
          '|---|---|---|---|---|---|---|---|---|---|---|']
    for skill in ('novice', 'average', 'good'):
        bs = per.get(skill, [])
        play = sum(b.get('play_s', 0) for b in bs) / 60.0
        if not bs or play <= 0:
            continue
        tot = lambda f: sum(b.get(f, 0) for b in bs)  # noqa: E731
        o.append('| %s | %d | %.1f | %.2f | %.2f | %.2f | %.2f | %.0f | %.0f | %.0f | %.2f |' % (
            skill, len(bs), tot('cuts') / play, tot('hits') / play, tot('hits') / max(tot('cuts'), 1), tot('struck') / play,
            tot('falls') / play, 100 * tot('down_s') / (play * 60), 100 * tot('edge_s') / (play * 60), tot('moved_m') / play,
            tot('lapses') / play))
    o += ['', '| style | bots | cuts a min | charges a min | step-backs a min | backing off a min | circling a min | victims picked a min | looks over a downed foe a min | whiffs a min | hits a cut | falls a min |',
          '|---|---|---|---|---|---|---|---|---|---|---|---|']
    for style, bs in sorted(by_style.items()):
        play = sum(b.get('play_s', 0) for b in bs) / 60.0
        if play <= 0:
            continue
        tot = lambda f: sum(b.get(f, 0) for b in bs)  # noqa: E731
        o.append('| %s | %d | %.1f | %.2f | %.2f | %.2f | %.2f | %.2f | %.2f | %.2f | %.2f | %.2f |' % (
            style, len(bs), tot('cuts') / play, tot('charges') / play, tot('dodges') / play, tot('retreats') / play,
            tot('circles') / play, tot('hunts') / play, tot('hovers') / play, tot('whiffs') / play,
            tot('hits') / max(tot('cuts'), 1), tot('falls') / play))
    if any(b.get('holds', 0) or b.get('kites', 0) or b.get('waits', 0) or b.get('regroups', 0) or b.get('avoids', 0)
           for bs in by_style.values() for b in bs):
        o += ['', 'Play types (-botSwordTypes): their own moves a minute.', '',
              '| type | bots | holds (counter) | kites (kiter) | waits (opportunist) | regroups (team) | avoids (survivor) | last push s a bot | hits a min | knocked down a min | falls a min |',
              '|---|---|---|---|---|---|---|---|---|---|---|']
        for style, bs in sorted(by_style.items()):
            play = sum(b.get('play_s', 0) for b in bs) / 60.0
            if play <= 0:
                continue
            tot = lambda f: sum(b.get(f, 0) for b in bs)  # noqa: E731
            o.append('| %s | %d | %.2f | %.2f | %.2f | %.2f | %.2f | %.1f | %.2f | %.2f | %.2f |' % (
                style, len(bs), tot('holds') / play, tot('kites') / play, tot('waits') / play, tot('regroups') / play,
                tot('avoids') / play, tot('push_s') / len(bs), tot('hits') / play, tot('struck') / play, tot('falls') / play))
    if pair_games:
        o += ['', '| one a side: levels | matches | first wins | second wins | draws | first win % |', '|---|---|---|---|---|---|']
        for k, (a, b_, d) in sorted(pair_games.items()):
            n = a + b_ + d
            o.append('| %s | %d | %d | %d | %d | %.0f |' % (k, n, a, b_, d, 100.0 * a / n if n else float('nan')))
        o.append('')
        o.append('(For equal levels "first" is white.)')
    reacts = collections.defaultdict(list)
    for skill, bs in per.items():
        reacts[skill] = [b.get('react_s', 0) for b in bs if b.get('react_s')]
    if any(reacts.values()):
        o += ['', '- Reaction (set, a look every): ' + ', '.join('%s %.2f s' % (k, med(v)) for k, v in sorted(reacts.items()) if v)]
    o += ['', '| piece | falls a min |', '|---|---|']
    for p, (falls, play) in sorted(pieces.items(), key=lambda kv: -kv[1][0] / max(kv[1][1], 1)):
        if play > 0:
            o.append('| %s | %.2f |' % (p, falls / (play / 60.0)))
    other = [b for bs in per.values() for b in bs]
    if other:
        o += ['', '- Charges a min %.2f, ultimates a min %.2f, king guards a min %.2f (all bots).' % (
            sum(b.get('charges', 0) for b in other) / max(sum(b.get('play_s', 0) for b in other) / 60.0, 1e-6),
            sum(b.get('ults', 0) for b in other) / max(sum(b.get('play_s', 0) for b in other) / 60.0, 1e-6),
            sum(b.get('guards', 0) for b in other) / max(sum(b.get('play_s', 0) for b in other) / 60.0, 1e-6))]
    o += ['', '## Errors (grouped)', '']
    o += ['- %d x %s: %s' % (c, t, m) for (t, m), c in errors.most_common(10)] or ['- none']
    # the players' own logs: errors the game threw (first lines only)
    thrown = collections.Counter()
    for pl in glob.glob(os.path.join(out, 'i*', 'player.log')):
        with open(pl, encoding='utf-8', errors='replace') as fh:
            lines = fh.read().splitlines()
        for n, line in enumerate(lines):
            if 'Exception' in line or line.startswith('Error') or '[BotPlay] sword:' in line:
                thrown[line.strip()[:140]] += 1
    o += ['', '## Player log errors (grouped)', '']
    o += ['- %d x %s' % (c, t) for t, c in thrown.most_common(12)] or ['- none']
    # (sw2: no match log at all and nothing to see why - the last lines of one player's log, with any [BotPlay] line)
    if not logs:
        pls = sorted(glob.glob(os.path.join(out, 'i*', 'player.log')))
        o += ['', '## No match log: player log of i0', '']
        if pls:
            with open(pls[0], encoding='utf-8', errors='replace') as fh:
                lines = [ln.rstrip() for ln in fh.read().splitlines() if ln.strip()]
            bp = [ln for ln in lines if '[BotPlay]' in ln][:8]
            o += ['```'] + [ln[:160] for ln in bp + ['...'] + lines[-20:]] + ['```']
        else:
            o.append('- no player.log')
    return '\n'.join(o) + '\n'


def main(argv):
    tag, seed, instances, matches, team, extra = parse(argv)
    out = '%s/%s' % (RUNS, tag)
    sys.argv = ['run_bots.py', '--exe', EXE, '--out', out, '--instances', str(instances), '--matches', str(matches),
                '--seed', str(seed), '--team-size', str(team), '--tag', tag, '--mode', 'sword', '--extra=' + ' '.join(extra)]   # (sw1: '--extra', '-bot...' was argparse's exit 2)
    code = 1
    try:
        code = run_bots.main()
    except SystemExit as ex:   # (argparse in run_bots: a bad argument ends there; the report still says so)
        code = ex.code if isinstance(ex.code, int) else 2
    finally:
        try:
            text = report(out, tag, team, seed) + '\n- run_bots.py exit: %s\n' % code
        except Exception as ex:  # noqa: BLE001
            import traceback
            text = '# Sword Fight bots: %s\n\nreport failed:\n\n```\n%s```\n' % (tag, traceback.format_exc())
        with open('%s/sword_report_%s.md' % (RUNS, tag), 'w', encoding='utf-8') as f:
            f.write(text)
        print(text.encode('ascii', 'replace').decode('ascii'))
    return code


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))

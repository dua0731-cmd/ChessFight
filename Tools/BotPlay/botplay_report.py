"""Summarise bot self-play logs (AI bot test, stage 0).

Usage: python botplay_report.py <run folder> [<run folder> ...] [--out report.md]

Reads every pr_*.jsonl match log (one JSON object a line, written by ChessFight.BotPlay.PawnRushBotRunner) and
prints a Markdown report: matches and results, speed, time and trouble per section, where bots fall, get stuck
or need a rescue, mini-game stand-ins, errors. Standard library only.
"""
import glob
import json
import os
import statistics
import sys
from collections import Counter, defaultdict


def load(path):
    events = []
    with open(path, encoding='utf-8') as f:
        for line in f:
            line = line.strip()
            if not line:
                continue
            try:
                events.append(json.loads(line))
            except json.JSONDecodeError:
                events.append({'ev': 'bad_line', 't': 0})
    return events


def q(values, p):
    if not values:
        return float('nan')
    s = sorted(values)
    k = (len(s) - 1) * p
    lo, hi = int(k), min(int(k) + 1, len(s) - 1)
    return s[lo] + (s[hi] - s[lo]) * (k - lo)


def fmt(x, digits=1):
    return '-' if x != x else f'{x:.{digits}f}'


def spot(pos, grid=4.0):
    return tuple(round(c / grid) * grid for c in pos) if pos else None


def main(argv):
    out = None
    if '--out' in argv:
        i = argv.index('--out')
        out = argv[i + 1]
        argv = argv[:i] + argv[i + 2:]
    files = []
    for folder in argv:
        files += sorted(glob.glob(os.path.join(folder, 'pr_*.jsonl')))
    if not files:
        print('no pr_*.jsonl files in', argv)
        return 1

    matches = []
    section_time = defaultdict(list)       # section name -> seconds a bot spent from entering it to entering the next
    section_seen = Counter()               # section name -> matches it was drawn in
    section_falls = Counter()
    section_downs = Counter()
    section_stucks = Counter()
    section_rescues = Counter()
    section_passes = Counter()             # bot passes through a section (entered it)
    section_crossed = Counter()            # passes that reached the next section (the last: the crown platform)
    section_clean = Counter()              # crossed with no rescue in that section (stage 1 asks 90 % or more)
    section_stuck_passes = Counter()       # passes with at least one stuck note in that section
    section_open = Counter()               # passes still inside when the crown was taken (or the match not over)
    after_fall_downs = [0]                 # 'down' notes of bodies already dead (between a fall and its respawn)
    path_info = {}
    falls_by_cause = Counter()
    hotspots = Counter()                   # (kind, section, beat, spot) -> count
    errors = Counter()
    error_first = {}
    standins = []
    finish_times = []
    speeds = []
    promotions = Counter()
    cost_sim = Counter()                   # section name -> simulated seconds while most bots were in it
    cost_wall = Counter()                  # ... and the real seconds that took (from the samples' running speed)

    for path in files:
        ev = load(path)
        start = next((e for e in ev if e['ev'] == 'match_start'), None)
        end = next((e for e in ev if e['ev'] == 'match_end'), None)
        if start is None:
            continue
        names = start.get('sections', [])
        for n in names:
            section_seen[n] += 1
        for e in ev:
            if e['ev'] == 'section_info':
                path_info[e['name']] = (e.get('path'), e.get('route_m'), e.get('kind'))
        # Simulation cost by section: each 'pos' sample has the running speed (simulated / real seconds since the
        # round was built, 2 decimals), so real time at a sample = simulated time / speed (race clock + 3 s lead).
        # Summed over the stretches where most bots are in one section; rough (a few %), but shows the heavy ones.
        prev = None
        for e in ev:
            if e['ev'] != 'pos' or not e.get('sim_per_wall'):
                continue
            sim = e['t'] + 3.0
            wall = sim / e['sim_per_wall']
            where = Counter(int(p[3]) for p in e.get('p', []) if len(p) > 3)
            idx = where.most_common(1)[0][0] if where else -1
            if prev is not None and prev[2] == idx and 0 <= idx < len(names) and wall > prev[1]:
                cost_sim[names[idx]] += sim - prev[0]
                cost_wall[names[idx]] += wall - prev[1]
            prev = (sim, wall, idx)
        # per bot: when it entered each section index
        entered = defaultdict(dict)
        first_on = {}
        rescued_in = set()                 # (bot, section index) with a rescue
        stuck_in = set()                   # (bot, section index) with a stuck note

        # A body lying outside every beat volume (often the floor under a course): name the section the bot is in.
        def outside(e, names=names):
            idx = e.get('idx', -1)
            return names[idx] + ' (outside its beats)' if 0 <= idx < len(names) else None
        dead = set()                       # bots between a fall and its respawn
        for e in ev:
            k = e['ev']
            if k == 'respawn' or k == 'rescue':
                dead.discard(e.get('bot'))
            if k == 'section':
                entered[e['bot']][e['idx']] = e['t']
                section_passes[e['name']] += 1
            elif k == 'down' and e.get('bot') in dead:
                after_fall_downs[0] += 1   # the dead body landing (e.g. on the floor under a course), not a knockdown
            elif k == 'fall':
                dead.add(e.get('bot'))
                falls_by_cause[e.get('cause')] += 1
                if e.get('section'):
                    section_falls[e['section']] += 1
                # 'from' = the last place the bot stood (the runner notes it every 0.25 s), where the fall began
                hotspots[('fall:' + str(e.get('cause')), e.get('section'), e.get('beat'), spot(e.get('from') or e.get('pos')))] += 1
            elif k == 'down':
                if e.get('section'):
                    section_downs[e['section']] += 1
                hotspots[('down', e.get('section') or outside(e), e.get('beat'), spot(e.get('pos')))] += 1
            elif k == 'stuck':
                stuck_in.add((e.get('bot'), e.get('idx')))
                if e.get('section'):
                    section_stucks[e['section']] += 1
                hotspots[('stuck:' + str(e.get('why', '?')), e.get('section') or outside(e), e.get('beat'),
                          spot(e.get('pos')))] += 1
            elif k == 'rescue':
                rescued_in.add((e.get('bot'), e.get('idx')))
                idx = e.get('idx', -1)
                name = names[idx] if 0 <= idx < len(names) else None
                if name:
                    section_rescues[name] += 1
                hotspots[('rescue:' + str(e.get('why', '?')), name, None, spot(e.get('from')))] += 1
            elif k == 'error':
                key = e.get('type', '') + ': ' + e.get('msg', '')
                errors[key] += 1
                where = (e.get('stack') or '').split('\n')[0]
                if e.get('when') == 'setup':
                    where = 'while the round was built; ' + where
                error_first.setdefault(key, (os.path.basename(path), where))
            elif k == 'minigame_standin':
                standins.append((e.get('name'), e.get('game'), e.get('team'), e.get('waited')))
            elif k == 'bot_summary':
                if e.get('first_on', -1) is not None and e.get('first_on', -1) >= 0:
                    first_on[e['bot']] = e['first_on']
            elif k == 'promotion':
                promotions[e.get('piece')] += 1
        for bot, times in entered.items():
            for idx, t in times.items():
                if idx >= len(names):
                    continue
                nxt = times.get(idx + 1)
                if nxt is None and idx == len(names) - 1:
                    nxt = first_on.get(bot)
                if nxt is not None and nxt >= t:
                    section_time[names[idx]].append(nxt - t)
                if nxt is not None:
                    section_crossed[names[idx]] += 1
                    if (bot, idx) not in rescued_in:
                        section_clean[names[idx]] += 1
                elif end is None or end.get('reason') == 'crown':
                    # The other team took the crown (or the match is not over) while this bot was still inside: it had
                    # no fair chance to cross, so it is left out of crossed % and clean %. At a timeout it counts.
                    section_open[names[idx]] += 1
                if (bot, idx) in stuck_in:
                    section_stuck_passes[names[idx]] += 1
        if end:
            matches.append({'file': os.path.basename(path), 'seed': start.get('seed'), 'reason': end.get('reason'),
                            'winner': end.get('winner'), 'clock': end.get('clock'), 'wall': end.get('wall_s'),
                            'speed': end.get('sim_per_wall'), 'errors': end.get('errors'), 'sections': names})
            speeds.append(end.get('sim_per_wall') or 0)
            if end.get('reason') == 'crown':
                finish_times.append(end.get('clock'))
        else:
            matches.append({'file': os.path.basename(path), 'seed': start.get('seed'), 'reason': 'unfinished',
                            'winner': None, 'clock': None, 'wall': None, 'speed': None, 'errors': None, 'sections': names})

    lines = []
    w = lines.append
    w('# Bot self-play report (stage 0)\n')
    w(f'Logs: {", ".join(argv)} - {len(files)} match files.\n')
    reasons = Counter(m['reason'] for m in matches)
    winners = Counter(m['winner'] for m in matches if m['reason'] == 'crown')
    w('## Matches\n')
    w(f'- Results: ' + ', '.join(f'{k} {v}' for k, v in reasons.most_common()))
    w(f'- Crown wins: white {winners.get(0, 0)}, black {winners.get(1, 0)}')
    if finish_times:
        w(f'- Race length to the crown (s): median {fmt(statistics.median(finish_times))}, '
          f'min {fmt(min(finish_times))}, max {fmt(max(finish_times))}')
    if speeds:
        w(f'- Simulated seconds per real second: median {fmt(statistics.median(speeds), 2)}, '
          f'min {fmt(min(speeds), 2)}, max {fmt(max(speeds), 2)}')
    w('')
    w('| seed | result | winner | race s | real s | speed | errors | sections |')
    w('|---|---|---|---|---|---|---|---|')
    for m in matches:
        win = {0: 'white', 1: 'black'}.get(m['winner'], '-')
        w(f"| {m['seed']} | {m['reason']} | {win} | {fmt(m['clock'] or float('nan'))} | {fmt(m['wall'] or float('nan'))} | "
          f"{fmt(m['speed'] or float('nan'), 2)} | {m['errors']} | {' / '.join(m['sections'])} |")
    w('')
    w('## Sections\n')
    w('Time = from a bot entering the section to entering the next one (the last: to standing on the crown). '
      'Per pass = per bot that entered the section. Open = passes still inside when the other team took the crown '
      '(or the match was not over): left out of crossed % and clean %; a timeout counts as not crossed. '
      'Crossed = reached the next section (the last: the crown platform); clean = crossed with no rescue in the '
      'section (stage 1 asks 90 % or more); stuck % = passes with at least one stuck note (stage 1 asks below 5 %).\n')
    w('| section | drawn | route | passes | open | crossed % | clean % | stuck % | time median s | p90 s | falls/pass | '
      'downs/pass | stuck | rescues |')
    w('|---|---|---|---|---|---|---|---|---|---|---|---|---|---|')
    for name, n in section_seen.most_common():
        times = section_time.get(name, [])
        passes = section_passes.get(name, 0)
        judged = passes - section_open.get(name, 0)
        info = path_info.get(name, (None, None, None))
        route = f"{'path' if info[0] else 'straight'} {fmt(info[1] or float('nan'), 0)} m"
        per = (lambda c: fmt(c / passes, 2) if passes else '-')
        pct = (lambda c: fmt(100.0 * c / passes, 0) if passes else '-')
        pct_judged = (lambda c: fmt(100.0 * c / judged, 0) if judged > 0 else '-')
        w(f'| {name} | {n} | {route} | {passes} | {section_open.get(name, 0)} | '
          f'{pct_judged(section_crossed.get(name, 0))} | '
          f'{pct_judged(section_clean.get(name, 0))} | {pct(section_stuck_passes.get(name, 0))} | '
          f'{fmt(q(times, .5))} | {fmt(q(times, .9))} | '
          f'{per(section_falls.get(name, 0))} | {per(section_downs.get(name, 0))} | {section_stucks.get(name, 0)} | '
          f'{section_rescues.get(name, 0)} |')
    w('')
    if cost_wall:
        w('## Simulation speed by section\n')
        w('Simulated seconds per real second while most bots were in the section (all players of the batch running '
          'at once). Lower = heavier to simulate. From the running speed in the position samples: rough.\n')
        w('| section | simulated s | speed |')
        w('|---|---|---|')
        for name in sorted(cost_wall, key=lambda n: cost_sim[n] / cost_wall[n]):
            if cost_sim[name] >= 60:
                w(f'| {name} | {cost_sim[name]:.0f} | {cost_sim[name] / cost_wall[name]:.2f}x |')
        w('')
    w('## Falls by cause\n')
    w(', '.join(f'{k} {v}' for k, v in falls_by_cause.most_common()) or 'none')
    w('')
    w(f'Bodies already dead that landed (a "down" between a fall and its respawn): {after_fall_downs[0]}. '
      'They are not knockdowns and are left out of downs/pass and the trouble spots.')
    w('')
    w('## Trouble spots (4 m grid, most first)\n')
    w('| kind | section | beat | spot (x, y, z) | count |')
    w('|---|---|---|---|---|')
    for (kind, section, beat, where), c in hotspots.most_common(30):
        w(f'| {kind} | {section or "-"} | {beat or "-"} | {where} | {c} |')
    w('')
    w('## Mini-game stand-ins (stage 0: bots do not play the games yet)\n')
    if standins:
        games = Counter((s[0], s[1]) for s in standins)
        for (name, game), c in games.most_common():
            w(f'- {name} ({game}): {c}')
    else:
        w('- none reached')
    w('')
    if promotions:
        w('## Promotions\n')
        w(', '.join(f'{k} {v}' for k, v in promotions.most_common()))
        w('')
    w('## Errors (kinds, most first)\n')
    if errors:
        for key, c in errors.most_common(20):
            where = error_first[key]
            w(f'- {c} x `{key[:160]}` (first in {where[0]}; {where[1][:120]})')
    else:
        w('- none')
    text = '\n'.join(lines) + '\n'
    if out:
        with open(out, 'w', encoding='utf-8') as f:
            f.write(text)
        print('wrote', out)
    else:
        sys.stdout.write(text)
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))

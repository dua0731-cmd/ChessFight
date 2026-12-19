"""The eyes' report (Tools/BotPlay/EYES_SPEC.md, step 1, 2026-12-17): how bots crossed one section, run by run.

Usage:
  python eyes_report.py <run folder> [<run folder> ...] [--label NAME ...] [--out report.md]

Each folder is a run_bots.py run (i0/, i1/, ... with pr_*.jsonl) of a pilot: -botPilot garden or -botPilot <section key>.
The section is pilot_info's (a section pilot) or the garden (brain_info's garden_idx). A bot crossed it at its first
"section" line past it, or its garden_done line (the garden), or its first_on (the last section: the crown's gold circle).
Per run: matches and how they ended, the crossing rate and time (from entering the section; median and p90), falls a bot
by beat and cause, stuck and rescue lines (and where), and with -botEyes the eyes_* lines: plans by kind, jumps, dives,
stuck, edge stops, mismatches by mover type, the verify counts by type / kind / way, the index per section.
Standard library only.
"""
import argparse
import collections
import glob
import json
import os
import statistics


def read(path):
    with open(path, encoding='utf-8') as h:
        for line in h:
            line = line.strip()
            if not line:
                continue
            try:
                yield json.loads(line)
            except json.JSONDecodeError:
                continue


def q(values, p):
    if not values:
        return None
    s = sorted(values)
    i = min(len(s) - 1, max(0, int(round(p * (len(s) - 1)))))
    return s[i]


def fmt(v, nd=1):
    return '-' if v is None else f'{v:.{nd}f}'


def match_rows(path):
    """One match log: what the report needs."""
    m = {'file': os.path.basename(path), 'bots': {}, 'falls': [], 'stuck': [], 'rescue': [], 'eyes': collections.Counter(),
         'plans': collections.Counter(), 'jumps': collections.Counter(), 'mismatch': collections.Counter(),
         'verify': collections.Counter(), 'verify_miss': collections.Counter(), 'index': [], 'errors': 0, 'eyes_stuck': [],
         'eyes_errors': [], 'edge': 0, 'summ': [], 'info': None, 'land': []}
    sections = []
    target = None
    garden = False
    final = False
    enter = {}
    cross = {}
    for e in read(path):
        ev = e.get('ev')
        t = e.get('t', 0.0)
        if ev == 'match_start':
            sections = e.get('sections') or []
            m['seed'] = e.get('seed')
            m['build'] = e.get('build')
        elif ev == 'brain_info':
            m['brain'] = e.get('brain')
            if e.get('pilot') == 'garden':
                target = e.get('garden_idx', 0)
                garden = True
        elif ev == 'pilot_info':
            target = e.get('idx')
            final = bool(e.get('final'))
            m['pilot'] = e
        elif ev == 'section':
            b, i = e.get('bot'), e.get('idx')
            if target is None:
                continue
            if i == target and b not in enter:
                enter[b] = t
            if i is not None and i > target and b not in cross:
                cross[b] = t
        elif ev == 'garden_done' and garden:
            b = e.get('bot')
            if b not in cross:
                cross[b] = t
        elif ev == 'fall':
            m['falls'].append(e)
        elif ev == 'stuck':
            m['stuck'].append(e)
        elif ev == 'rescue':
            m['rescue'].append(e)
        elif ev == 'error':
            m['errors'] += 1
        elif ev == 'bot_summary':
            m['bots'][e.get('bot')] = e
        elif ev == 'match_end':
            m['end'] = e
        elif ev == 'eyes_info':
            m['info'] = e
        elif ev == 'eyes_summary':
            m['summ'].append(e)
        elif ev and ev.startswith('eyes_'):
            m['eyes'][ev] += 1
            if ev == 'eyes_plan':
                m['plans'][e.get('kind')] += 1
            elif ev == 'eyes_jump':
                m['jumps'][e.get('why') + ('+dive' if e.get('dive') else '')] += 1
            elif ev == 'eyes_mismatch':
                m['mismatch'][(e.get('type'), e.get('kind'), e.get('how'))] += 1
            elif ev == 'eyes_verify':
                k = (e.get('type'), e.get('kind'), e.get('how'))
                m['verify'][k] += e.get('checks', 0)
                m['verify_miss'][k] += e.get('misses', 0)
            elif ev == 'eyes_index':
                m['index'].append(e)
            elif ev == 'eyes_stuck':
                m['eyes_stuck'].append(e)
            elif ev == 'eyes_error':
                m['eyes_errors'].append(e)
            elif ev == 'eyes_edge':
                m['edge'] += 1
            elif ev == 'eyes_land':
                m['land'].append(e)
    m['target'] = target
    m['final'] = final or (target is not None and sections and target == len(sections) - 1 and not garden)
    m['name'] = sections[target] if target is not None and 0 <= target < len(sections) else '?'
    for b, s in m['bots'].items():
        if m['final'] and b not in cross and s.get('first_on', -1) is not None and s.get('first_on', -1) >= 0:
            cross[b] = s['first_on']
    m['enter'] = enter
    m['cross'] = cross
    return m


def run_summary(folder):
    files = sorted(glob.glob(os.path.join(folder, '**', 'pr_*.jsonl'), recursive=True))
    ms = [match_rows(f) for f in files]
    ms = [m for m in ms if m.get('end')]   # finished matches only
    r = {'folder': folder, 'matches': len(ms), 'reasons': collections.Counter(m['end'].get('reason') for m in ms)}
    bots = crossed = 0
    times = []
    falls_beat = collections.Counter()
    falls_cause = collections.Counter()
    falls_in = 0
    stuck_where = collections.Counter()
    rescue_n = stuck_n = 0
    eyes = collections.Counter()
    plans = collections.Counter()
    jumps = collections.Counter()
    mism = collections.Counter()
    ver = collections.Counter()
    vmiss = collections.Counter()
    spw = []
    errors = 0
    eyes_stuck = []
    eyes_errors = collections.Counter()
    names = collections.Counter()
    summ = collections.Counter()
    land = []
    for m in ms:
        names[m['name']] += 1
        target = m['target']
        for b, s in m['bots'].items():
            bots += 1
            if b in m['cross']:
                crossed += 1
                t0 = m['enter'].get(b, 0.0)
                times.append(max(0.0, m['cross'][b] - t0))
        for f in m['falls']:
            if f.get('idx') != target:
                continue
            falls_in += 1
            falls_beat[f.get('beat') or '?'] += 1
            falls_cause[f.get('cause') or '?'] += 1
        for s in m['stuck']:
            if s.get('idx') == target:
                stuck_n += 1
                stuck_where[s.get('beat') or '?'] += 1
        for s in m['rescue']:
            if s.get('idx') == target:
                rescue_n += 1
        eyes.update(m['eyes'])
        plans.update(m['plans'])
        jumps.update(m['jumps'])
        mism.update(m['mismatch'])
        ver.update(m['verify'])
        vmiss.update(m['verify_miss'])
        spw.append(m['end'].get('sim_per_wall', 0))
        errors += m['errors']
        eyes_stuck += m['eyes_stuck']
        land += [e for e in m['land'] if e.get('sec') == target]
        for e in m['eyes_errors']:
            eyes_errors[(e.get('what'), (e.get('msg') or '')[:90])] += 1
        for s in m['summ']:
            for k in ('plans', 'goes', 'waits', 'approaches', 'retreats', 'stucks', 'holds', 'commits', 'jumps', 'leaps', 'hops',
                      'dives', 'reactive', 'edge_stops', 'lands', 'land_falls'):
                summ[k] += s.get(k, 0)
            summ['wait_s'] += s.get('wait_s', 0)
    r.update(bots=bots, crossed=crossed, times=times, falls_in=falls_in, falls_beat=falls_beat, falls_cause=falls_cause,
             stuck=stuck_n, stuck_where=stuck_where, rescues=rescue_n, eyes=eyes, plans=plans, jumps=jumps, mismatch=mism,
             verify=ver, verify_miss=vmiss, spw=spw, errors=errors, eyes_stuck=eyes_stuck, eyes_errors=eyes_errors,
             names=names, summ=summ, first=ms[0] if ms else None, land=land)
    return r


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('folders', nargs='+')
    ap.add_argument('--label', action='append', default=[])
    ap.add_argument('--out')
    a = ap.parse_args()
    labels = a.label + [os.path.basename(os.path.normpath(f)) for f in a.folders[len(a.label):]]
    runs = [run_summary(f) for f in a.folders]
    out = []
    out.append('| run | section | matches | ended | bots | crossed | rate | time med s | time p90 s | falls/bot | stuck | rescues | sim/wall |')
    out.append('|---|---|---|---|---|---|---|---|---|---|---|---|---|')
    for lab, r in zip(labels, runs):
        n = max(1, r['bots'])
        ended = ', '.join(f'{k} {v}' for k, v in r['reasons'].most_common())
        out.append(f"| {lab} | {', '.join(r['names'])} | {r['matches']} | {ended} | {r['bots']} | {r['crossed']} | "
                   f"{100.0 * r['crossed'] / n:.0f}% | {fmt(statistics.median(r['times']) if r['times'] else None)} | "
                   f"{fmt(q(r['times'], .9))} | {r['falls_in'] / n:.2f} | {r['stuck']} | {r['rescues']} | "
                   f"{fmt(statistics.median(r['spw']) if r['spw'] else None, 2)} |")
    for lab, r in zip(labels, runs):
        n = max(1, r['bots'])
        out.append('')
        out.append(f'### {lab}')
        out.append(f"falls in the section by beat (a bot): " +
                   ', '.join(f'{k} {v / n:.2f}' for k, v in r['falls_beat'].most_common()) or 'none')
        out.append(f"falls by cause: " + ', '.join(f'{k} {v}' for k, v in r['falls_cause'].most_common()))
        if r['stuck']:
            out.append('stuck lines by beat: ' + ', '.join(f'{k} {v}' for k, v in r['stuck_where'].most_common()))
        if r['errors']:
            out.append(f"error lines: {r['errors']}")
        if r['eyes']:
            out.append('eyes lines: ' + ', '.join(f'{k} {v}' for k, v in sorted(r['eyes'].items())))
            out.append('plans adopted: ' + ', '.join(f'{k} {v}' for k, v in r['plans'].most_common()))
            out.append('jumps: ' + ', '.join(f'{k} {v}' for k, v in r['jumps'].most_common()))
            if r['summ']:
                out.append('pilot totals: ' + ', '.join(f'{k} {v:.0f}' for k, v in r['summ'].items()))
            if r['eyes_errors']:
                out.append('eyes errors: ' + '; '.join(f'{k[0]} {k[1]} x{v}' for k, v in r['eyes_errors'].most_common(5)))
            if r['eyes_stuck']:
                causes = collections.Counter(e.get('cause') for e in r['eyes_stuck'])
                out.append('eyes_stuck causes: ' + ', '.join(f'{k} {v}' for k, v in causes.most_common(8)))
                then = collections.Counter(e.get('then', 'route') for e in r['eyes_stuck'])
                out.append('eyes_stuck then: ' + ', '.join(f'{k} {v}' for k, v in then.most_common()))
            if r['land']:
                # own jumps in the section: how they ended (a fall or respawn before landing is 'fell')
                by = collections.defaultdict(lambda: [0, 0])
                for e in r['land']:
                    fell = e.get('on') in ('fall', 'respawn')
                    by[e.get('why')][1 if fell else 0] += 1
                out.append('own jumps (landed / fell before landing): ' +
                           ', '.join(f'{k} {v[0]}/{v[1]}' for k, v in sorted(by.items(), key=lambda kv: -sum(kv[1]))))
            if r['verify']:
                out.append('')
                out.append('| mover type | kind | way | checks | misses | rate |')
                out.append('|---|---|---|---|---|---|')
                for k, c in sorted(r['verify'].items(), key=lambda kv: (-kv[1], kv[0])):
                    miss = r['verify_miss'][k]
                    out.append(f'| {k[0]} | {k[1]} | {k[2]} | {c} | {miss} | {100.0 * miss / max(1, c):.2f}% |')
                ex = sum(c for k, c in r['verify'].items() if k[2] == 'exact')
                exm = sum(r['verify_miss'][k] for k in r['verify'] if k[2] == 'exact')
                out.append(f'exact checks: {ex}, misses {exm} ({100.0 * exm / max(1, ex):.3f}%)')
            first = r['first']
            if first and first['index']:
                out.append('')
                out.append('eyes_index (first match): ')
                for e in first['index']:
                    out.append(f"- {e.get('idx')} {e.get('name')}: exact_obstacle {e.get('exact_obstacle')}, exact_motion "
                               f"{e.get('exact_motion')}, watched_body {e.get('watched_body')}, watched_transform "
                               f"{e.get('watched_transform')}, watched_dynamic {e.get('watched_dynamic')}, quiet bodies "
                               f"{e.get('quiet_bodies')}, quiet colliders {e.get('quiet_colliders')}; {e.get('types')}")
            if first and first['info']:
                out.append(f"eyes_info: {first['info'].get('reach')} pawn_height {first['info'].get('pawn_height')}")
    text = '\n'.join(out)
    print(text)
    if a.out:
        with open(a.out, 'w', encoding='utf-8') as h:
            h.write(text + '\n')


if __name__ == '__main__':
    main()

"""The people layer's gates, per skill: for the cloud task (docs/bot-status.md section 1), which reads only summaries.

  python people_gates.py <run dir or glob> [...]

From each bot's eyes_summary line: travel dives a minute of live race time (hops + air hops), how many came due, and
why the due ones did not go (hop_state: in the air or down, hop_slow, hop_breath, hop_busy and its parts, hop_ahead,
hop_turn, hop_floor, hop_edge, hop_lane); and social acts a minute (starts, shoves, dives, grabs). Bots are counted,
never named. Also called by gametest_report.py; a failure in it never fails that report.
"""
import collections
import glob
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from scoreboard import events  # noqa: E402

GATES = ('hop_state', 'hop_slow', 'hop_breath', 'hop_busy', 'hop_ahead', 'hop_turn', 'hop_floor', 'hop_edge', 'hop_lane')
BUSY = ('hop_b_off', 'hop_b_deck', 'hop_b_leap', 'hop_b_hold', 'hop_b_rest', 'hop_b_board', 'hop_b_other')
SOC = ('soc_starts', 'soc_shoves', 'soc_dives', 'soc_grabs', 'soc_throws')
# the social think's gates (SmartBot.WaySocial.WsThink): where a think stopped short of an act
SOCG = ('soc_thinks', 'soc_g_state', 'soc_g_calm', 'soc_g_brawl', 'soc_g_cool', 'soc_g_budget', 'soc_g_none', 'soc_g_far', 'soc_g_roll')


def skill_of(persona):
    p = str(persona or '').lower()
    for s in ('novice', 'average', 'good'):
        if s in p:
            return s
    return '?'


FALLS = collections.defaultdict(collections.Counter)   # section -> all / foe / mate (falls with "by", r13)
BEFORE = collections.defaultdict(collections.Counter)  # section / beat -> the faller's last way line in the 3 s before
HUMAN = collections.defaultdict(collections.Counter)   # skill -> the human touch's counts (PawnRushBotRunner.Human.cs)
STYLE = collections.defaultdict(collections.Counter)   # style -> walk shape, time near a foe, social acts (r17)
PADS = collections.Counter()                           # promotion pads: pad_go, pad_off by why, promotions (-botPads)
TYPE = collections.defaultdict(collections.Counter)    # play type (-botMind, docs/play-types.md) -> mind_summary + human + acts
HFIELDS = ('steps', 'looks', 'hops', 'flees', 'still_s', 'live_s', 'path_m', 'turn_deg', 'spd_n', 'spd_sum', 'spd_sq', 'near_s', 'still_wait', 'still_edge', 'still_leap', 'still_lost')


def collect(patterns):
    FALLS.clear()
    BEFORE.clear()
    HUMAN.clear()
    STYLE.clear()
    TYPE.clear()
    PADS.clear()
    by = collections.defaultdict(collections.Counter)
    for pat in patterns:
        for run in sorted(glob.glob(pat)):
            for log in sorted(glob.glob(os.path.join(run, 'i*', 'pr_*.jsonl')) + glob.glob(os.path.join(run, 'i*', 'pr_*.jsonl.gz'))):
                last = {}
                acts = collections.defaultdict(collections.Counter)   # bot -> its social acts this match
                kind = {}                                             # bot -> its play type this match
                for e in events(log):
                    k = e.get('ev') or ''
                    if k.startswith('way_') and e.get('bot') is not None and isinstance(e.get('t'), (int, float)):
                        last[e['bot']] = (e['t'], k + ('.' + str(e.get('why')) if isinstance(e.get('why'), str) and e.get('why') else ''))
                    if k == 'way_social':
                        acts[e.get('bot')][str(e.get('act'))] += 1
                    if k in ('pad_go', 'promotion'):
                        PADS[k] += 1
                    if k == 'pad_off':
                        PADS['off_' + str(e.get('why'))] += 1
                    if k == 'mind_type':
                        kind[e.get('bot')] = e.get('type') or '?'
                    if k == 'mind_summary':
                        ty = TYPE[e.get('type') or '?']
                        ty['bots'] += 1
                        for f, v in e.items():
                            if isinstance(v, (int, float)) and f not in ('t', 'rank'):
                                ty['m_' + f] += v
                        continue
                    if k == 'human':
                        if e.get('bot') in kind:
                            ty = TYPE[kind[e.get('bot')]]
                            for f in ('flees', 'near_s', 'live_s', 'path_m', 'turn_deg', 'still_lost', 'still_leap'):
                                if isinstance(e.get(f), (int, float)):
                                    ty['h_' + f] += e[f]
                            ty.update({'a_' + a: n for a, n in acts.get(e.get('bot'), {}).items()})
                        h = HUMAN[e.get('skill') or '?']
                        st = STYLE[e.get('style') or '?']
                        h['bots'] += 1
                        st['bots'] += 1
                        for f in HFIELDS:
                            if isinstance(e.get(f), (int, float)):
                                h[f] += e[f]
                                st[f] += e[f]
                        st.update(acts.pop(e.get('bot'), collections.Counter()))
                        continue
                    if k == 'match_end':
                        acts.clear()
                        kind.clear()
                    if k == 'fall':
                        lw = last.get(e.get('bot'))
                        t = e.get('t')
                        what = lw[1] if lw and isinstance(t, (int, float)) and t - lw[0] <= 3.0 else 'nothing'
                        BEFORE['%s / %s' % (e.get('section') or '?', e.get('beat') or '?')][what] += 1
                    if k == 'fall' and 'by' in e:
                        f = FALLS[e.get('section') or '?']
                        f['all'] += 1
                        f[e.get('by')] += 1
                        continue
                    if e.get('ev') != 'eyes_summary' or 'hop_due' not in e:
                        continue
                    c = by[skill_of(e.get('persona'))]
                    c['bots'] += 1
                    for k in ('hops', 'air_hops', 'hop_due', 'hop_live_s') + GATES + BUSY + SOC + SOCG:
                        v = e.get(k)
                        if isinstance(v, (int, float)):
                            c[k] += v
                    cb = e.get('soc_calm_by')
                    if isinstance(cb, str):
                        for i, x in enumerate(cb.split(',')):
                            if x.strip().isdigit():
                                c['calm_by_%d' % i] += int(x)
    return by


def human_text():
    if not HUMAN:
        return ''
    out = ['', '', '### The look of a person (measured; JY 12-20: no dead stops, moves not mechanical, flight)', '',
           '| skill | bots | still s a min (out of queues) | of it waiting on the plan | by an edge | before a jump | lost (no way) | steps a min | looks round a min | hops a min | flights a min |',
           '|---|---|---|---|---|---|---|---|---|---|---|']
    for sk in ('novice', 'average', 'good', '?'):
        h = HUMAN.get(sk)
        if not h or h['live_s'] <= 0:
            continue
        m = h['live_s'] / 60.0
        out.append('| %s | %d | %.1f | %.1f | %.1f | %.1f | %.1f | %.1f | %.1f | %.1f | %.2f |' % (sk, h['bots'], h['still_s'] / m, h['still_wait'] / m, h['still_edge'] / m, h['still_leap'] / m, h['still_lost'] / m, h['steps'] / m, h['looks'] / m,
                                                               h['hops'] / m, h['flees'] / m))
    if any(st['path_m'] for st in STYLE.values()):
        out += ['', 'By style. Turn = degrees turned for every 10 m walked on open floor (a ruler line is 0); pace spread = the spread of '
                'walking speed against its mean; near a foe = seconds a minute within 2.5 m of an opponent; social acts a minute by kind.', '',
                '| style | bots | turn / 10 m | pace spread | near a foe s/min | flights /min | hunts | shoves | toys | revenge | grudge/feud | rescues |',
                '|---|---|---|---|---|---|---|---|---|---|---|---|']
        for sty, st in sorted(STYLE.items()):
            if st['live_s'] <= 0:
                continue
            m = st['live_s'] / 60.0
            mean = st['spd_sum'] / st['spd_n'] if st['spd_n'] else 0.0
            var = st['spd_sq'] / st['spd_n'] - mean * mean if st['spd_n'] else 0.0
            spread = (max(var, 0.0) ** .5) / mean if mean else 0.0
            out.append('| %s | %d | %.0f | %.2f | %.1f | %.2f | %.2f | %.2f | %.2f | %.2f | %.2f | %.2f |' % (
                sty, st['bots'], 10.0 * st['turn_deg'] / st['path_m'] if st['path_m'] else 0.0, spread, st['near_s'] / m, st['flees'] / m,
                st['hunt'] / m, st['shove'] / m, st['toy'] / m, st['revenge'] / m, (st['grudge'] + st['feud']) / m, st['rescue'] / m))
    return '\n'.join(out)


def pads_text():
    if not PADS:
        return ''
    return '\n\n### Promotion pads (measured)\n\n- ' + ', '.join('%s %d' % kv for kv in sorted(PADS.items()))


def types_text():
    if not TYPE:
        return pads_text()
    out = ['', '', '### Play types (-botMind, docs/play-types.md; measured)', '',
           'Per a live minute. Intents: the three it spent most time on. Still without a reason: dead still, not waiting on '
           'the plan, not by an edge, not watching. Social acts from way_social.', '',
           '| type | bots | intent changes /min | top intents (share of time) | still no reason s/min | of it lost (no way) | still with a reason s/min | '
           'falls /min | fumbled timed goes % | flights /min | near a foe s/min | shoves | hunts | paybacks | revenge |',
           '|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|']
    for ty, c in sorted(TYPE.items()):
        live = c['m_live_s']
        if live <= 0:
            continue
        m = live / 60.0
        secs = {k[4:]: v for k, v in c.items() if k.startswith('m_s_')}
        tot = sum(secs.values()) or 1
        top = ', '.join('%s %.0f%%' % (k, 100.0 * v / tot) for k, v in sorted(secs.items(), key=lambda kv: -kv[1])[:3])
        hm = c['h_live_s'] / 60.0 if c['h_live_s'] else m
        out.append('| %s | %d | %.2f | %s | %.1f | %.1f | %.1f | %.2f | %.0f | %.2f | %.1f | %.2f | %.2f | %.2f | %.2f |' % (
            ty, c['bots'], c['m_changes'] / m, top, c['m_still_nowhy'] / m, c['h_still_lost'] / (c['h_live_s'] / 60.0 if c['h_live_s'] else m),
            c['m_still_why'] / m, c['m_falls'] / m,
            100.0 * c['m_fumbles'] / c['m_timed_goes'] if c['m_timed_goes'] else 0.0,
            c['h_flees'] / hm, c['h_near_s'] / hm, c['a_shove'] / hm, c['a_hunt'] / hm, c['a_payback'] / hm, c['a_revenge'] / hm))
    whys = collections.Counter()
    for c in TYPE.values():
        for k, v in c.items():
            if k.startswith('m_why_'):
                whys[k[6:]] += v
    if whys:
        out += ['', '- why the intents changed: ' + ', '.join('%s %d' % kv for kv in whys.most_common())]
    gangs = ', '.join('%s %d' % (ty, c['m_gangs']) for ty, c in sorted(TYPE.items()) if c['m_gangs'])
    if gangs:
        out += ['- went for the race leader (gang-ups): ' + gangs]
    return '\n'.join(out) + pads_text()


def before_text():
    if not BEFORE:
        return ''
    out = ['', '', '### Falls: the faller\'s last way line in the 3 s before, worst beats (measured)', '']
    for beat, c in sorted(BEFORE.items(), key=lambda kv: -sum(kv[1].values()))[:6]:
        out.append('- **%s** %d: %s' % (beat, sum(c.values()), ', '.join('%s %d' % kv for kv in c.most_common(6))))
    return '\n'.join(out)


def falls_text():
    if not FALLS:
        return before_text() + human_text() + types_text()
    out = ['', '', '### Falls after another bot put it down (6 s before; measured)', '',
           '| section | falls | after a foe | after a teammate |', '|---|---|---|---|']
    for sec, f in sorted(FALLS.items(), key=lambda kv: -kv[1]['all'])[:10]:
        out.append('| %s | %d | %d | %d |' % (sec, f['all'], f['foe'], f['mate']))
    return '\n'.join(out) + before_text() + human_text() + types_text()


def text(by):
    out = ['', '## People layer: dives and their gates (measured)', '']
    if not by:
        return '\n'.join(out + ['- no eyes_summary lines']) + falls_text()
    out += ['| skill | bots | live min | dives a min | due a min | went % | ' + ' | '.join(g[4:] for g in GATES) + ' | social starts a min | shoves a min |',
            '|' + '---|' * (8 + len(GATES))]
    for s in ('novice', 'average', 'good', '?'):
        c = by.get(s)
        if not c or c['hop_live_s'] <= 0:
            continue
        mins = c['hop_live_s'] / 60.0
        dives = c['hops'] + c['air_hops']
        due = c['hop_due'] or 1
        out.append('| %s | %d | %.0f | %.1f | %.1f | %.0f | %s | %.2f | %.2f |' % (
            s, c['bots'], mins, dives / mins, c['hop_due'] / mins, 100.0 * dives / due,
            ' | '.join('%.0f%%' % (100.0 * c[g] / due) for g in GATES), c['soc_starts'] / mins, c['soc_shoves'] / mins))
    allc = collections.Counter()
    for c in by.values():
        allc.update(c)
    busy = sum(allc[b] for b in BUSY) or 1
    out += ['', '- hop_busy by part: ' + ', '.join('%s %.0f%%' % (b[6:], 100.0 * allc[b] / busy) for b in BUSY)]
    th = allc['soc_thinks']
    if th:
        out.append('- social thinks %d: stopped at %s; acts %d' % (th, ', '.join('%s %.0f%%' % (g[6:], 100.0 * allc[g] / th) for g in SOCG[1:]), allc['soc_starts']))
        cb = sum(allc['calm_by_%d' % i] for i in range(9))
        if cb:
            names = ('calm', 'off_map', 'deck', 'leap', 'hold_rope', 'rest', 'board', 'edge', 'not_quiet')
            out.append('- not calm, by why (WayPilot.CalmWhy): ' + ', '.join('%s %.0f%%' % (names[i], 100.0 * allc['calm_by_%d' % i] / cb) for i in range(9) if allc['calm_by_%d' % i]))
    return '\n'.join(out) + falls_text()


def section_text(patterns):
    """For the other reports: never fails them."""
    try:
        return text(collect(patterns))
    except Exception as ex:  # noqa: BLE001
        return '\n## People layer\n\n- people_gates.py failed: %s\n' % type(ex).__name__


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    print(section_text(sys.argv[1:]))

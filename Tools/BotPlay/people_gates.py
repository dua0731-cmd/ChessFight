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


def skill_of(persona):
    p = str(persona or '').lower()
    for s in ('novice', 'average', 'good'):
        if s in p:
            return s
    return '?'


FALLS = collections.defaultdict(collections.Counter)   # section -> all / foe / mate (falls with "by", r13)


def collect(patterns):
    FALLS.clear()
    by = collections.defaultdict(collections.Counter)
    for pat in patterns:
        for run in sorted(glob.glob(pat)):
            for log in sorted(glob.glob(os.path.join(run, 'i*', 'pr_*.jsonl')) + glob.glob(os.path.join(run, 'i*', 'pr_*.jsonl.gz'))):
                for e in events(log):
                    if e.get('ev') == 'fall' and 'by' in e:
                        f = FALLS[e.get('section') or '?']
                        f['all'] += 1
                        f[e.get('by')] += 1
                        continue
                    if e.get('ev') != 'eyes_summary' or 'hop_due' not in e:
                        continue
                    c = by[skill_of(e.get('persona'))]
                    c['bots'] += 1
                    for k in ('hops', 'air_hops', 'hop_due', 'hop_live_s') + GATES + BUSY + SOC:
                        v = e.get(k)
                        if isinstance(v, (int, float)):
                            c[k] += v
    return by


def falls_text():
    if not FALLS:
        return ''
    out = ['', '', '### Falls after another bot put it down (6 s before; measured)', '',
           '| section | falls | after a foe | after a teammate |', '|---|---|---|---|']
    for sec, f in sorted(FALLS.items(), key=lambda kv: -kv[1]['all'])[:10]:
        out.append('| %s | %d | %d | %d |' % (sec, f['all'], f['foe'], f['mate']))
    return '\n'.join(out)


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

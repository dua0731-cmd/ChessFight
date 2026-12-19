"""Guard and pace rows of a water garden pilot batch (STAGE2B_SPEC.md 2.3 and 2.4), judged against a reference batch.

Usage:
  python guard_rows.py <run_dir> [--ref <ref_run_dir>] [--json]

Reads a run_bots.py run made with -botPilot garden (i*/pr_*.jsonl, i*/player.log) and prints the rows every Stage 2b
batch has to keep, as Markdown:
  C1  every match ends pilot_done with 12 of 12 out
  C2  bots through without a rescue >= 80 %; safety-net rescues
  C3  success of every obstacle key (drums, boat hops with >= 50 tries, gates and robots at 100 %)
  C4  falls by stage
  C5  stuck notes inside the garden (those of bots already out, standing in the next section, are printed apart);
      bar pinches (bot_carried)
  C6  the social table (answered within 10 s, grabs, hunters' social time, skills and emotes a match; holds over 2 s
      broken up by a teammate are printed and not judged: 2 to 8 of 27 to 39 holds a batch on 12-06, its swing from
      batch to batch is larger than any limit drawn from one batch)
  C7  exceptions and error kinds in the logs
  P1  the garden median of bots through without a rescue (and the 20 % trimmed mean), the stage medians
With --ref the limits are derived from that batch as the spec says (2.3: success floors = its rate - 3 points, falls
Drums 1.4 x, Boats 1.2 x, Quay + 4, others <= 3; stuck 1.4 x; the C6 rows 80 % of it; P1 <= its P1 + 10 %), and each
row says pass or FAIL. Without --ref the rows are printed with no verdict (a baseline). A count that is small in the
reference gets the room two such counts differ by on their own: the limit is never under ref + 2 * sqrt(2 * ref)
(stuck was 3 in one 8-match batch and 12 in the next with nothing changed). A success rate likewise: each key is
held to its own rate in the reference minus 3 points, or minus two standard deviations of the difference of two such
rates with those numbers of tries where that is more (144 tries at 94 %: 5.6 points).

The counts are those of the 12-05/12-06 checkers (recount.py, accept.py, check6.py), ported; guard_extras and
pace_rows come from tells.py. Standard library only.
"""
import argparse
import collections
import glob
import json
import os
import statistics
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import tells  # noqa: E402


def med(v):
    v = [x for x in v if x is not None]
    return statistics.median(v) if v else None


def trimmed(v, cut=.2):
    v = sorted(x for x in v if x is not None)
    k = int(len(v) * cut)
    v = v[k:len(v) - k] if len(v) > 2 * k else v
    return sum(v) / len(v) if v else None


def social(evs):
    """One match's social counts (recount.py's rules): contacts x on y (a tackle, a grab, a headbutt after which the
    target went down within 1.2 s), knock-downs answered by a contact back within 10 s, holds over 2 s and how many a
    teammate of the held one broke up, the hunters' share of social time."""
    info = {e['bot']: e for e in evs if e.get('ev') == 'bot_info'}
    team = {b: i.get('team') for b, i in info.items()}
    kind = {b: i.get('social') for b, i in info.items()}
    contacts = collections.defaultdict(list)
    limp = collections.defaultdict(list)
    botdown = collections.defaultdict(list)
    butt = []
    for e in evs:
        x = e.get('ev'); t = e.get('t', 0)
        if x in ('bot_tackle', 'soc_grab'):
            contacts[(e['bot'], e.get('victim'))].append(t)
        elif x == 'soc_skill' and e.get('skill') == 'headbutt' and e.get('on'):
            butt.append((t, e['bot'], e['on']))
        elif x == 'down':
            limp[e['bot']].append(t)
        elif x == 'bot_down':
            botdown[e['bot']].append(t)
    for t, b, o in butt:
        if any(t <= d <= t + 1.2 for d in botdown.get(o, [])):
            contacts[(b, o)].append(t)
    hurts = [(e['t'], e['bot'], e.get('by'), e.get('kind')) for e in evs if e.get('ev') == 'soc_hurt']
    downs_by = [(t, v, a) for t, v, a, k in hurts if k == 'down' and a]
    answered = sum(1 for t, v, a in downs_by if any(t < ct <= t + 10.0 for ct in contacts.get((v, a), [])))
    # acts -> holds (a Drag act, cut at the captor's own limp)
    acts = collections.defaultdict(list); open_ = {}
    for e in evs:
        x = e.get('ev')
        if x == 'soc_start':
            b = e['bot']
            if b in open_:
                o = open_.pop(b); acts[b].append((o[0], e['t'], o[1], o[2], '#overlap'))
            open_[b] = (e['t'], e.get('act'), e.get('on'))
        elif x == 'soc_end':
            b = e['bot']; o = open_.pop(b, None)
            if o is None: acts[b].append((e['t'] - (e.get('s') or 0), e['t'], e.get('act'), e.get('on'), e.get('why')))
            else: acts[b].append((o[0], e['t'], o[1], o[2], e.get('why')))
    for b, o in open_.items():
        acts[b].append((o[0], o[0], o[1], o[2], '#open'))
    holds = []
    for cap, seq in acts.items():
        for t0, t1, a, on, why in seq:
            if a != 'Drag': continue
            cut = [d for d in limp.get(cap, []) if t0 + .05 < d < t1]
            te = min(cut) if cut else t1
            holds.append((cap, on, t0, te, te - t0, 'knocked_down' if cut else why))
    touches = [(t, a, b) for (a, b), ts in contacts.items() for t in ts]
    touches += [(t, by, v) for t, v, by, k in hurts if k in ('down', 'grab') and by]
    h2 = broken = 0
    for cap, vic, t0, t1, sec, why in holds:
        if sec <= 2: continue
        h2 += 1
        broken += any(b == cap and a != vic and team.get(a) == team.get(vic)
                      and (t0 <= t <= t1 + .05 or (why in ('knocked_down', 'lost_grip') and t0 <= t <= t1 + .3))
                      for t, a, b in touches)
    hunt = [0.0, 0.0]
    for e in evs:
        if e.get('ev') == 'smart_summary' and kind.get(e['bot']) == 'hunter' and (e.get('garden_s') or 0) > 0:
            hunt[0] += e.get('social_s', 0); hunt[1] += e['garden_s']
    return dict(attacked=len(downs_by), answered=answered, grabs=sum(1 for e in evs if e.get('ev') == 'soc_grab'),
                holds2=h2, broken=broken, hunter_share=100 * hunt[0] / hunt[1] if hunt[1] > 0 else None,
                skills=sum(1 for e in evs if e.get('ev') == 'soc_skill'), emotes=sum(1 for e in evs if e.get('ev') == 'soc_emote'),
                refused=sum(1 for e in evs if e.get('ev') == 'soc_skill_refused'),
                ff=sum(1 for e in evs if e.get('ev') == 'soc_ff'))


def rows(run_dir):
    matches = tells.load_run(run_dir)
    if not matches:
        raise SystemExit(f'no match logs under {run_dir}')
    R = dict(run=os.path.basename(os.path.normpath(run_dir)), n=len(matches), seeds=[m['seed'] for m in matches])
    per = []
    secs = []; bots = through = 0
    errors = collections.Counter()
    hop_falls = 0; hops_by_stage = collections.Counter(); downs_geyser = 0
    for m in matches:
        evs = m['evs']
        end = next((e for e in evs if e.get('ev') == 'match_end'), {})
        done = {e['bot']: e.get('seconds') for e in evs if e.get('ev') == 'garden_done'}
        resc = collections.Counter(e.get('bot') for e in evs if e.get('ev') == 'rescue')
        bots += len(m['names']); through += sum(1 for b in done if resc[b] == 0)
        secs += [s for b, s in done.items() if resc[b] == 0 and s is not None]
        for e in evs:
            if e.get('ev') == 'error':
                errors[(e.get('type'), (e.get('msg') or '')[:90])] += 1
        # falls within 2 s after a dive-hop (2b-10), dive-hops by stage, knock-downs by a geyser
        hop_t = collections.defaultdict(list)
        for e in evs:
            x = e.get('ev')
            if x == 'soc_divehop':
                hop_t[e['bot']].append(e['t']); hops_by_stage[e.get('stage')] += 1
            elif x == 'fall' and any(0 <= e['t'] - t <= 2.0 for t in hop_t.get(e.get('bot'), [])):
                hop_falls += 1
            elif x == 'bot_down' and (e.get('cause') == 'geyser' or e.get('key') == 'geyser'):
                downs_geyser += 1
        s = social(evs)
        garden = next((e.get('sections') or [None] for e in evs if e.get('ev') == 'match_start'), [None])[0]
        stuck = [e for e in evs if e.get('ev') == 'stuck']
        s.update(seed=m['seed'], reason=end.get('reason'), out=len(done), net=sum(resc.values()),
                 stuck=sum(1 for e in stuck if e.get('section') == garden), stuck_out=sum(1 for e in stuck if e.get('section') != garden),
                 pinch=sum(1 for e in evs if e.get('ev') == 'bot_carried'),
                 gmed=med([v for b, v in done.items() if resc[b] == 0]), errors=end.get('errors'))
        per.append(s)
    R['per'] = per
    R['c1'] = sum(1 for p in per if p['reason'] == 'pilot_done' and p['out'] == 12)
    R['through'] = 100 * through / max(1, bots)
    R['net'] = sum(p['net'] for p in per)
    g = tells.guard_extras(matches)
    keys = g['keys']
    drums = {k: v for k, v in keys.items() if k.startswith('drum:')}
    boats = {k: v for k, v in keys.items() if k.startswith('boat:') and '>' in k}
    R['drum_min'] = min((v['rate'] for v in drums.values()), default=None)
    R['drum_min_key'] = min(drums, key=lambda k: drums[k]['rate']) if drums else None
    R['quay0'] = boats.get('boat:quay>0', {}).get('rate')
    big = {k: v for k, v in boats.items() if k != 'boat:quay>0' and v['go'] >= 50}
    R['boat_min'] = min((v['rate'] for v in big.values()), default=None)
    R['boat_min_key'] = min(big, key=lambda k: big[k]['rate']) if big else None
    gr = [v for k, v in keys.items() if k.startswith('gate:') or k.startswith('robot:')]
    R['gate_robot'] = min((v['rate'] for v in gr), default=None)
    R['key_rates'] = {k: (v['go'], round(100 * v['rate'], 1)) for k, v in sorted(keys.items())}
    R['keys'] = {k: (v['go'], v['rate']) for k, v in keys.items()}
    R['falls'] = {k: v['all'] for k, v in g['falls'].items()}
    R['falls_free'] = {k: v['free'] for k, v in g['falls'].items()}
    R['bar_downs'] = sum(v for k, v in g['bot_down'].items() if k.split(':')[0] == 'bar')
    R['bot_down'] = sum(g['bot_down'].values())
    R['stuck'] = sum(p['stuck'] for p in per); R['pinch'] = sum(p['pinch'] for p in per)
    R['stuck_out'] = sum(p['stuck_out'] for p in per)
    att = sum(p['attacked'] for p in per)
    R['answered'] = 100 * sum(p['answered'] for p in per) / att if att else None
    R['grabs'] = sum(p['grabs'] for p in per)
    h2 = sum(p['holds2'] for p in per)
    R['holds2'] = h2; R['broken'] = sum(p['broken'] for p in per)
    R['rescued'] = 100 * R['broken'] / h2 if h2 else None
    hs = [p['hunter_share'] for p in per if p['hunter_share'] is not None]
    R['hunter'] = [round(h, 1) for h in hs]
    R['hunter_in'] = sum(1 for h in hs if 20 <= h <= 30)
    R['skills'] = med([p['skills'] for p in per]); R['emotes'] = max(p['emotes'] for p in per)
    R['refused'] = sum(p['refused'] for p in per); R['ff'] = sum(p['ff'] for p in per)
    # exceptions in the player logs
    exc = 0
    for f in glob.glob(run_dir.rstrip('/\\') + '/i*/player.log'):
        with open(f, encoding='utf-8', errors='replace') as fh:
            exc += sum(1 for line in fh if 'Exception' in line)
    R['exceptions'] = exc
    R['errors'] = {f'{k[0]}: {k[1]}': v for k, v in errors.items()}
    p = tells.pace_rows(matches)
    R['P1'] = p['P1']; R['P1_n'] = p['n']; R['P1_trim'] = trimmed(secs); R['stage'] = p['stage']
    R['hop_falls'] = hop_falls; R['hops_by_stage'] = dict(hops_by_stage); R['downs_geyser'] = downs_geyser
    return R


def pct(x, nd=1):
    return '-' if x is None else f'{100 * x:.{nd}f} %'


def num(x, nd=1):
    return '-' if x is None else (f'{x:.{nd}f}' if isinstance(x, float) else str(x))


def room(ref, times):
    """A count's limit from the reference batch's count: times x it, and never under what two such counts differ by on
    their own (two standard deviations of the difference of two Poisson counts)."""
    return max(times * ref, ref + 2 * (2 * ref) ** .5)


def report(R, B=None):
    out = []
    w = out.append
    n = R['n']
    w(f"### Guard rows: {R['run']} ({n} matches, seeds {' '.join(str(s) for s in R['seeds'])})"
      + (f" against {B['run']}" if B else ' (no reference: a baseline)'))
    w('')
    w('| row | value | limit | verdict |')
    w('|---|---|---|---|')

    def row(name, value, limit='', ok=None):
        w(f"| {name} | {value} | {limit} | {'' if ok is None else 'pass' if ok else '**FAIL**'} |")

    row('C1 pilot_done, 12 of 12 out', f"{R['c1']} of {n}", f'{n} of {n}', R['c1'] == n)
    row('C2 through without a rescue; safety-net rescues', f"{R['through']:.0f} %; {R['net']}",
        '>= 80 %' + (f"; <= {B['net'] + 4 * n // 8}" if B else ''), R['through'] >= 80 and (B is None or R['net'] <= B['net'] + 4 * n // 8))
    if B:
        # each key against its own floor; the row shows the key nearest to (or furthest under) its floor in each group
        short = {}
        for k, (go, rate) in R['keys'].items():
            if k not in B['keys']: continue
            bgo, brate = B['keys'][k]
            if k.startswith('gate:') or k.startswith('robot:'):
                short[k] = (rate - 1.0, 1.0)
            elif k.startswith('drum:') or k == 'boat:quay>0' or (k.startswith('boat:') and '>' in k and go >= 50 and bgo >= 50):
                pool = (go * rate + bgo * brate) / max(1, go + bgo)
                sd = (pool * (1 - pool) * (1 / max(1, go) + 1 / max(1, bgo))) ** .5
                floor = brate - max(.03, 2 * sd)
                short[k] = (rate - floor, floor)
        def worst(pred):
            ks = [k for k in short if pred(k)]
            return min(ks, key=lambda k: short[k][0]) if ks else None
        wd = worst(lambda k: k.startswith('drum:')); wb = worst(lambda k: k.startswith('boat:') and k != 'boat:quay>0')
        fails = sorted(k for k, (m, _) in short.items() if m < -1e-9)
        ok = not fails
        show = lambda k: '-' if k is None else f"{pct(R['keys'][k][1])} ({k}, floor {pct(short[k][1])})"
        row('C3 the drum key nearest its floor; boat:quay>0; the other boat hop (>= 50 tries) nearest its floor; gates and robots',
            f"{show(wd)}; {show('boat:quay>0' if 'boat:quay>0' in short else None)}; {show(wb)}; {pct(R['gate_robot'], 0)}",
            'every key >= its floor' + (f" (under: {', '.join(fails)})" if fails else ''), ok)
    else:
        row('C3 lowest drum key; boat:quay>0; lowest other boat hop (>= 50 tries); gates and robots',
            f"{pct(R['drum_min'])} ({R['drum_min_key']}); {pct(R['quay0'])}; {pct(R['boat_min'])} ({R['boat_min_key']}); {pct(R['gate_robot'], 0)}")
    f = R['falls']
    others = {k: v for k, v in f.items() if k not in ('Drums', 'Boats', 'Quay')}
    worst = max(others.values(), default=0)
    if B:
        bf = B['falls']
        ld, lb, lq = room(bf.get('Drums', 0), 1.4), room(bf.get('Boats', 0), 1.2), bf.get('Quay', 0) + 4 * n // 8
        ok = f.get('Drums', 0) <= ld and f.get('Boats', 0) <= lb and f.get('Quay', 0) <= lq and worst <= 3 * n // 8
        lim = f'{ld:.1f}; {lb:.1f}; {lq}; {3 * n // 8}'
    else:
        ok = None; lim = ''
    row('C4 falls: Drums; Boats; Quay; the most on any other stage',
        f"{f.get('Drums', 0)}; {f.get('Boats', 0)}; {f.get('Quay', 0)}; {worst} ({', '.join(f'{k} {v}' for k, v in sorted(others.items())) or 'none'})",
        lim, ok)
    ls = room(B['stuck'], 1.4) if B else None
    row('C5 stuck in the garden; bar pinches', f"{R['stuck']}; {R['pinch']}", (f"<= {ls:.1f}; " if B else '') + f'<= {30 * n // 8}',
        R['stuck'] <= ls and R['pinch'] <= 30 * n // 8 if B else None)
    if B:
        la = .8 * B['answered'] if B['answered'] is not None else None
        lg = .8 * B['grabs']
        ok = ((la is None or (R['answered'] or 0) >= la) and R['grabs'] >= lg
              and R['hunter_in'] >= 2 * n / 8 and 30 <= (R['skills'] or 0) <= 70 and R['emotes'] <= 1)
        lim = f">= {num(la)} %; >= {lg:.0f}; (not judged; ref {num(B['rescued'])} %); >= {2 * n // 8} of {n}; 30-70; <= 1"
    else:
        ok = None; lim = ''
    row('C6 answered in 10 s; grabs; holds over 2 s a teammate broke up; hunters at 20-30 % social time; skills a match (median); most emotes in a match',
        f"{num(R['answered'])} %; {R['grabs']}; {num(R['rescued'])} % ({R['broken']} of {R['holds2']}); {R['hunter_in']} of {len(R['hunter'])} ({', '.join(str(h) for h in R['hunter'])}); {num(R['skills'])}; {R['emotes']}",
        lim, ok)
    new = [k for k in R['errors'] if B is not None and k not in B['errors']]
    row('C7 exceptions in the player logs; error kinds in the match logs',
        f"{R['exceptions']}; {len(R['errors'])}" + (f" (new: {'; '.join(new)})" if new else ''),
        '0; no new kind' if B else '0', R['exceptions'] == 0 and not new)
    row('P1 garden median, no rescue (20 % trimmed mean)', f"{num(R['P1'])} s ({num(R['P1_trim'])} s; n {R['P1_n']})",
        f"<= {1.1 * B['P1']:.1f} s" if B and B['P1'] else '', R['P1'] is not None and R['P1'] <= 1.1 * B['P1'] if B and B['P1'] else None)
    w('')
    st = R['stage']
    w('Stage medians (s): ' + ', '.join(f"{k} {num(st.get(k))}" + (f" ({st[k] - B['stage'][k]:+.1f})" if B and st.get(k) is not None and B['stage'].get(k) is not None else '')
                                         for k in tells.STAGE_ORDER if k in st))
    w('')
    w(f"Others: stuck notes of bots already out of the garden {R['stuck_out']}; knock-downs {R['bot_down']} (by a bar {R['bar_downs']}); "
      f"skill presses the game refused {R['refused']}; friendly-fire lines {R['ff']}; "
      f"falls within 2 s after a dive-hop {R['hop_falls']}; dive-hops by stage {R['hops_by_stage'] or 'none'}; contact-free falls "
      f"{', '.join(f'{k} {v}' for k, v in sorted(R['falls_free'].items())) or 'none'}.")
    w('')
    w('Per match: ' + '; '.join(f"{p['seed']}: {p['reason']}, out {p['out']}, median {num(p['gmed'])} s, rescues {p['net']}, stuck {p['stuck']}, grabs {p['grabs']}, skills {p['skills']}"
                              for p in R['per']) + '.')
    w('')
    w('Obstacle keys (tries, success %): ' + ', '.join(f'{k} {v[0]}/{v[1]}' for k, v in R['key_rates'].items()) + '.')
    return '\n'.join(out)


def main():
    ap = argparse.ArgumentParser(description=__doc__.split('\n')[0])
    ap.add_argument('run_dir')
    ap.add_argument('--ref', help='the reference batch: the limits are derived from it')
    ap.add_argument('--json', action='store_true', help='print the values as JSON instead of the table')
    a = ap.parse_args()
    R = rows(a.run_dir)
    B = rows(a.ref) if a.ref else None
    if a.json:
        print(json.dumps(R, ensure_ascii=False, indent=1, default=str))
    else:
        print(report(R, B))


if __name__ == '__main__':
    main()

"""The laundry's knight road in a run: per bot, from its team's stand-in to the gate passage and the next section.
Usage: python -I knight_sum.py <run dir> [<run dir> ...]   (prints no names or ids: bots by their bot name only)"""
import glob, gzip, json, os, sys, collections

LAUNDRY = '왕궁 세탁장'


def events(run):
    files = sorted(glob.glob(os.path.join(run, 'i0', 'pr_*.jsonl')) + glob.glob(os.path.join(run, 'i0', 'pr_*.jsonl.gz')))
    if not files:
        return
    f = files[0]
    op = gzip.open if f.endswith('.gz') else open
    with op(f, 'rt', encoding='utf-8') as fh:
        for line in fh:
            if '"ev":"rec"' in line:
                continue
            try:
                yield json.loads(line)
            except ValueError:
                pass


def main(run):
    standin, arrive = {}, {}
    laundry = None
    start, out, nxt, rescue, stuck = {}, {}, {}, collections.Counter(), collections.Counter()
    team_of = {}
    hops, lands, wet, dives, aborts = (collections.Counter() for _ in range(5))
    land_bad = collections.Counter()
    offs = []
    roads = []
    fps = []
    for e in events(run):
        ev = e.get('ev')
        if ev == 'knight_road':
            roads.append(e)
        elif ev == 'minigame_arrive' and e.get('name') == LAUNDRY:
            laundry = e.get('idx', laundry)
            arrive.setdefault(e['team'], e['t'])
        elif ev == 'minigame_standin' and e.get('name') == LAUNDRY:
            standin[e['team']] = e['t']
        elif ev == 'section':
            team_of[e['bot']] = e['team']
            if laundry is not None and e.get('idx') == laundry + 1 and e['bot'] not in nxt:
                nxt[e['bot']] = e['t']
            if e.get('name') == LAUNDRY:
                laundry = e['idx']
        elif ev == 'knight_start':
            start.setdefault(e['bot'], (e['t'], e.get('lane'), e.get('road')))
            team_of[e['bot']] = e['team']
        elif ev == 'knight_out':
            out.setdefault(e['bot'], e)
        elif ev == 'knight_hop':
            hops[e['bot']] += 1
        elif ev == 'knight_land':
            if e.get('ok'):
                lands[e['bot']] += 1
                offs.append(e.get('off_m', 0))
            else:
                land_bad[(e.get('to'), e.get('on'))] += 1
        elif ev == 'knight_wet':
            wet[e['bot']] += 1
        elif ev == 'knight_dive':
            dives[e['bot']] += 1
        elif ev == 'knight_abort':
            aborts[e['bot']] += 1
        elif ev in ('rescue', 'stuck') and laundry is not None and e.get('idx') == laundry:
            (rescue if ev == 'rescue' else stuck)[e['bot']] += 1
        elif ev == 'fps' and 'fps' in e:
            fps.append(e['fps'])
    print('==', os.path.basename(run.rstrip('/\\')), '| laundry idx', laundry, '| stand-in', {k: round(v, 1) for k, v in standin.items()})
    for r in roads:
        print('  road team', r.get('team'), 'found', r.get('found'), 'lanes', r.get('lanes'), 'tubs', r.get('tubs'), 'half', r.get('half'),
              'flight', r.get('flight'), 'scale', r.get('scale'))
    bots = sorted(set(start) | set(nxt) | set(rescue), key=lambda b: (team_of.get(b, 9), b))
    print('  bot   team lane  start>out  standin>next  hops ok wet dive abort rescue stuck')
    leave = []
    for b in bots:
        tm = team_of.get(b)
        s = start.get(b)
        o = out.get(b)
        si = standin.get(tm)
        n = nxt.get(b)
        so = '%6.1f' % (o['t'] - s[0]) if (o and s) else '     -'
        sn = '%6.1f' % (n - si) if (n is not None and si is not None) else '     -'
        if n is not None and si is not None:
            leave.append(n - si)
        print('  %-5s %4s %4s  %s     %s     %4d %2d %3d %4d %5d %6d %5d' % (
            b, tm, s[1] if s else '-', so, sn, hops[b], lands[b], wet[b], dives[b], aborts[b], rescue[b], stuck[b]))
    if leave:
        leave.sort()
        print('  stand-in -> next section: n %d, min %.1f, median %.1f, max %.1f' % (len(leave), leave[0], leave[len(leave) // 2], leave[-1]))
    if offs:
        offs.sort()
        print('  good landings: %d, off the aim median %.2f m, max %.2f m' % (len(offs), offs[len(offs) // 2], offs[-1]))
    if land_bad:
        print('  landings elsewhere (aim, on):', dict(land_bad.most_common(8)))
    if fps:
        print('  fps median %.1f' % sorted(fps)[len(fps) // 2])


if __name__ == '__main__':
    for r in sys.argv[1:]:
        main(r)

# What the PC that runs the physics had and what a joining PC drew of it (SwordOnlineSync), set side by side.
#   python compare.py <folder with rows.csv, moments.csv>   -> report.txt there, exit code 1 when they part
import bisect, collections, csv, io, math, os, sys

folder = sys.argv[1]
VIEWER_MAX_LAG = 450      # ms a change may take to show (line + a 10 Hz text + the playback delay)
out = []
def say(s=''): out.append(s)

def read(name):
    path = os.path.join(folder, name)
    return open(path, encoding='utf-8', errors='replace').read().splitlines() if os.path.exists(path) else []

lines = read('rows.csv')
head = lines[0].split(';')
TEXT = {'round', 'side', 'case', 'piece', 'pawn', 'stage', 'detail', 'edge', 'edgeD', 'third', 'thirdD', 'phase'}
rows = collections.defaultdict(list)      # (round, side, id) -> rows in time order
for l in lines[1:]:
    v = l.split(';')
    if len(v) != len(head) or v[0] == 'round': continue
    r = {}
    for k, x in zip(head, v):
        r[k] = x if k in TEXT else float(x)
    rows[(r['round'], r['side'], int(r['id']))].append(r)

rounds = []
for k in rows:
    # (the rounds where the host's role moves are not compared: their own checks are in notes.txt, printed below)
    if k[0] not in rounds and not k[0].startswith('change'): rounds.append(k[0])
ids = sorted({k[2] for k in rows})
faults = []
def fault(case, what): faults.append((case, what))

def runs(rs, key):
    """[(value, start ms)] of a value over the rows."""
    res = []
    for r in rs:
        v = key(r)
        if not res or res[-1][0] != v: res.append((v, r['t']))
    return res

# what is told by the state packets / the match text, and seen as soon as it is there
STEPS = [
    ('F stage', lambda r: r['stage']), ('E stage', lambda r: r['edge']), ('third stage', lambda r: r['third']),
    ('F detail', lambda r: r['detail']), ('E detail', lambda r: r['edgeD']), ('third detail', lambda r: r['thirdD']),
    ('crown swords', lambda r: int(r['crown'])), ('dark on', lambda r: int(r['darkOn'])), ('dark up', lambda r: int(r['darkUp'])),
    ('submerged', lambda r: int(r['sub'])), ('shade below', lambda r: int(r['shade'])), ('camera below', lambda r: int(r['below'])),
    ('third target', lambda r: int(r['ttarget'])), ('ultimate on', lambda r: int(r['ultOn'])), ('rush ultimate on', lambda r: int(r['rushOn'])),
    ('ultimate phase', lambda r: '%d %s %d' % (r['plan'], r['phase'], r['note'])), ('ultimate target', lambda r: int(r['ptarget'])),
    ('alive', lambda r: int(r['alive'])), ('pawn state', lambda r: r['pawn']), ('sword seen', lambda r: int(r['vis'])),
    ('sword put away', lambda r: int(r['away'])), ('taken by the dark', lambda r: int(r['taken'])), ('slowed', lambda r: int(r['slow'] > 0)), ('pinned', lambda r: int(r['pin'] > 0)),
]
SHORT = 130   # ms: a value that lasted less than this may be missed by a packet stream without being wrong

def steady(seq, end):
    """The runs that lasted, in order, equal neighbours joined."""
    res = []
    for i, (v, t) in enumerate(seq):
        stop = seq[i + 1][1] if i + 1 < len(seq) else end
        if stop - t < SHORT: continue
        if res and res[-1][0] == v: continue
        res.append((v, t))
    return res

lags = collections.defaultdict(list)
cases = []
for rnd in rounds:
    seen = []
    for r in rows[(rnd, 'H', ids[0])]:
        if r['case'] and (not seen or seen[-1] != r['case']): seen.append(r['case'])
    for c in seen: cases.append((rnd, c))

summary = []
for rnd, case in cases:
    bad = 0
    bodyworst, bodymean, swordworst, camworst = [], [], [], []
    for i in ids:
        H = [r for r in rows[(rnd, 'H', i)] if r['case'] == case]
        allC = rows[(rnd, 'C', i)]
        if not H or not allC: continue
        t0, t1 = H[0]['t'], H[-1]['t']
        C = [r for r in allC if t0 <= r['t'] <= t1 + 600]
        if not C: fault(case, 'P%d: no frames on the joining PC' % i); continue
        who = 'P%d %s' % (i, H[0]['piece'])
        for name, key in STEPS:
            h, c = steady(runs(H, key), t1), steady(runs(C, key), C[-1]['t'])
            # what the joining PC still showed of the case before, and already shows of the next one, is not this case's
            while c and h and c[0][0] != h[0][0] and len(c) > 1 and c[0][1] - t0 < 1: c = c[1:]
            hv, cv = [v for v, _ in h], [v for v, _ in c]
            n = min(len(hv), len(cv))
            if hv != cv[:len(hv)] and not (len(hv) > 1 and cv == hv[:-1] and t1 - h[-1][1] < 400):
                fault(case, '%s %s: host %s | joining %s' % (who, name, hv, cv)); bad += 1
                continue
            for (v, th), (_, tc) in list(zip(h, c))[1:]:
                lags[name].append(tc - th)
                if tc - th > VIEWER_MAX_LAG or tc - th < -60:
                    fault(case, '%s %s -> %s: %+.0f ms on the joining PC' % (who, name, v, tc - th)); bad += 1
        # the bodies: where the joining PC drew them against where the host had them at the moment it says it draws
        times = [r['t'] for r in rows[(rnd, 'H', i)]]
        R = rows[(rnd, 'H', i)]
        for r in C:
            b = r['body']
            k = bisect.bisect_left(times, b)
            if k <= 0 or k >= len(times): continue
            a, z = R[k - 1], R[k]
            if z['t'] - a['t'] > 60 or a['alive'] != z['alive'] or not r['alive'] or not a['alive']: continue
            f = (b - a['t']) / max(1e-6, z['t'] - a['t'])
            def near(p):
                if math.dist([a[x] for x in p], [z[x] for x in p]) > 0.8: return None   # (a teleport between the two frames)
                return math.dist([a[x] + (z[x] - a[x]) * f for x in p], [r[x] for x in p])
            d = near(('hx', 'hy', 'hz'))
            if d is not None: bodymean.append(d); bodyworst.append((d, who, r['t']))
            if r['vis'] and a['vis'] and z['vis']:
                d = near(('sx', 'sy', 'sz'))
                if d is not None: swordworst.append((d, who, r['t']))
            d = near(('cx', 'cy', 'cz'))
            if d is not None and int(r['below']) == int(a['below']): camworst.append((d, who, r['t'], int(a['below'])))
        # the aims and the points of a running skill: against the host's row at the same time into the same stage
        for st, tm, keys in (('stage', 'stageT', ('dx', 'dz', 'px', 'pz', 'reach')), ('edge', 'edgeT', ('eax', 'eay', 'eaz', 'elx', 'elz')),
                             ('third', 'thirdT', ('tax', 'tay', 'taz', 'tdx', 'tdz')), ('phase', 'planT', ('ppx', 'ppz', 'pdx', 'pdz'))):
            byname = collections.defaultdict(list)
            for r in H:
                if r[st] != 'None': byname[r[st]].append(r)
            worst = (0, None)
            for r in C:
                if r[st] == 'None' or r[st] not in byname: continue
                # the host's rows it can be a picture of: what it said between the line's delay and a little earlier
                near = [h for h in byname[r[st]] if r['t'] - 420 <= h['t'] <= r['t'] + 20]
                if not near: continue
                clock = min(abs(h[tm] - r[tm]) for h in near)
                near = [h for h in near if abs(h[tm] - r[tm]) <= clock + 0.07]
                h = min(near, key=lambda h: sum((h[k] - r[k]) ** 2 for k in keys))
                d = math.sqrt(sum((h[k] - r[k]) ** 2 for k in keys))
                if d > worst[0]: worst = (d, '%s into %s %.2f (host %s, joining %s)' % (r[tm], r[st], h[tm], ' '.join('%.2f' % h[k] for k in keys), ' '.join('%.2f' % r[k] for k in keys)))
            if worst[0] > 0.35: fault(case, '%s %s aim/point: %.2f apart at %s' % (who, st, worst[0], worst[1])); bad += 1
    bodyworst.sort(reverse=True); swordworst.sort(reverse=True); camworst.sort(reverse=True)
    def top(w): return '%.3f m (%s, %.0f)' % w[0][:3] if w else '-'
    def p99(w): return '%.3f' % w[len(w) // 100][0] if w else '-'
    summary.append('%-14s %-5s bodies mean %.3f worst %s p99 %s | swords worst %s p99 %s | camera point worst %s p99 %s' % (
        case, 'SAME' if not bad else 'PARTS', sum(bodymean) / max(1, len(bodymean)), top(bodyworst), p99(bodyworst), top(swordworst), p99(swordworst), top(camworst), p99(camworst)))

# the moments and the sounds
moments = collections.defaultdict(list)
for l in read('moments.csv'):
    v = l.split(';')
    if len(v) < 14: continue
    moments[(v[0], v[1], v[2])].append(dict(t=float(v[3]), body=float(v[4]), kind=v[5], by=int(float(v[6])), target=int(float(v[7])),
                                            at=(float(v[8]), float(v[9]), float(v[10])), dir=(float(v[11]), float(v[12])), size=float(v[13]), order=v[14] if len(v) > 14 else ''))
say('== moments and sounds ==')
for rnd, case in cases:
    H, C = moments[(rnd, 'H', case)], moments[(rnd, 'C', case)] + [m for m in moments[(rnd, 'C', '')]]
    def names(ms, pre): return collections.Counter((m['kind'], m['by'], m['target'], m['order']) for m in ms if m['kind'].startswith(pre))
    def sounds(ms, pre): return collections.Counter(m['kind'] for m in ms if m['kind'].startswith(pre))
    notes = []
    for pre in ('sf:', 'rush:', 'cut'):
        h, c = names(H, pre), names(moments[(rnd, 'C', case)], pre)
        for k in (h - c): notes.append('not on the joining PC: %s by P%d on P%d' % k[:3])
        for k in (c - h): notes.append('only on the joining PC: %s by P%d on P%d' % k[:3])
    for pre in ('snd:', 'rsnd:', 'usnd:'):
        h, c = sounds(H, pre), sounds(moments[(rnd, 'C', case)], pre)
        for k, n in (h - c).items(): notes.append('sound not on the joining PC: %s x%d (host %d)' % (k, n, h[k]))
        for k, n in (c - h).items(): notes.append('sound only on the joining PC: %s x%d (host %d)' % (k, n, h[k]))
    # when a moment shows, against the bodies of that moment
    late = []
    left = list(moments[(rnd, 'C', case)])
    for m in H:
        if m['kind'][:3] not in ('sf:', 'rus'): continue
        for o in left:
            if (o['kind'], o['by'], o['target'], o['order']) == (m['kind'], m['by'], m['target'], m['order']):
                late.append((o['body'] - m['t'], m['kind'])); left.remove(o)
                # what it says: where, which way, how large
                if math.dist(o['at'], m['at']) > 0.06: notes.append('%s by P%d: at %s on the host, %s on the joining PC' % (m['kind'], m['by'], m['at'], o['at']))
                if math.dist(o['dir'], m['dir']) > 0.05: notes.append('%s by P%d: way %s on the host, %s on the joining PC' % (m['kind'], m['by'], m['dir'], o['dir']))
                # (a knight's move to its left: no size below nothing on the wire, the joining PC draws 0 as that, KnightMoonHopFx)
                leftward = m['kind'] == 'sf:KnightMoonHop' and m['size'] < 0 and o['size'] == 0
                if abs(o['size'] - m['size']) > 0.02 and not leftward: notes.append('%s by P%d: size %.2f on the host, %.2f on the joining PC' % (m['kind'], m['by'], m['size'], o['size']))
                break
    far = ''
    if late:
        worst = max(late, key=lambda x: abs(x[0]))
        far = ' | %d moments, against the bodies %+.0f ms mean, worst %+.0f ms (%s)' % (len(late), sum(x[0] for x in late) / len(late), *worst)
        if abs(worst[0]) > 120: fault(case, 'a moment %+.0f ms from its bodies: %s' % worst)
    say('%-14s host %d, joining %d%s' % (case, len(H), len(moments[(rnd, 'C', case)]), far))
    for n in notes:
        say('      ' + n)
        fault(case, n)

say()
say('== how long a change takes to show on the joining PC (ms: mean, worst) ==')
for k, v in lags.items(): say('%-18s %5.0f %5.0f   (%d)' % (k, sum(v) / len(v), max(v), len(v)))
say()
say('== cases ==')
for s in summary: say(s)
say()
say('== where they part (%d) ==' % len(faults))
for c, f in faults: say('%-14s %s' % (c, f))
moved = [l for l in read('notes.txt') if l.startswith('change') and ('LEFT OVER' in l or 'SETTLED' in l or 'its F' in l or ' is out' in l)]
if moved:
    say()
    say('== the host role moved in the middle of skills ==')
    for l in moved: say(l)
notes = [l for l in read('notes.txt') if 'ERROR' in l or 'left:' in l or 'no ultimate' in l or 'never' in l]
if notes:
    say(); say('== errors ==')
    for l in notes[:40]: say(l)
text = '\n'.join(out) + '\n'
open(os.path.join(folder, 'report.txt'), 'w', encoding='utf-8').write(text)
sys.stdout.reconfigure(encoding='utf-8', errors='replace')
print(text)
sys.exit(1 if faults else 0)

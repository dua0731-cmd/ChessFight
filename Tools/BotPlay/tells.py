"""Robot-tell counters for the water garden pilot (Stage 2b item 2b-1).

Usage:
  python tells.py <run_dir> [--baseline tells_baseline.json] [--out report.md]
  python tells.py <run_dir> --legacy out.txt            # measure.py's sections A-H, K, M as text
  python tells.py <run_dir> --check-legacy ref.txt      # compare those sections with a saved measure.py output
  python tells.py <run_dir> --json                      # the row values as JSON (what tells_baseline.json holds)

Reads a run folder's i*/pr_*.jsonl (a run_bots.py run with -botPilot garden) and counts the tell rows T1-T15 of
STAGE2B_SPEC.md section 2.5, the guard extras (2.3) and the pace rows (2.4). Optional lines (pos index 6 `along`,
`bot_run`, `bot_look`, `soc_gang*`, `soc_ff`, `soc_push`, `mv`, smart_summary `swivel_s`) are read when present; rows
whose lines are missing print as skipped.

Built from the Stage 2b research scripts (read only, not imported): 2b-human-movement-researcher/measure.py
(sections A-M, ported line for line so the legacy text matches), pooled.py, rates.py, gang2.py, and
2b-motion-mapper/tells.py, gosync.py, gang.py.

pilot_report.py calls robot_tells_section(run_dir, baseline_path) for its "## 로봇 티" section.
Standard library only.
"""
import argparse
import bisect
import collections
import glob
import json
import math
import os
import random
import statistics as st
import sys

ZOFF = 61.0                    # garden frame = world z - 61
CHECKED = 'ABDEFGHKM'          # the sections 2b-1 validates against measure.py's output
NULL_REPS = 200                # circular shifts for the tell rows' null (section 2.5)
OPEN_GROUND = ('Plaza', 'Canal', 'Ramp', 'Exit')
CONTACT_EVS = ('bot_dive', 'bot_tackle', 'soc_skill', 'soc_grab', 'soc_drag', 'soc_throw', 'soc_push', 'soc_dunk',
               'bot_knockoff')
HERE = os.path.dirname(os.path.abspath(__file__))


# ------------------------------------------------------------------ helpers (measure.py)
def load(path):
    evs = []
    for line in open(path, encoding='utf-8'):
        try:
            evs.append(json.loads(line))
        except Exception:
            pass
    return evs


def q(v, p):
    if not v:
        return float('nan')
    v = sorted(v)
    k = (len(v) - 1) * p
    f = math.floor(k); c = math.ceil(k)
    return v[f] if f == c else v[f] + (v[c] - v[f]) * (k - f)


def fmt(v, nd=2):
    return 'nan' if v != v else f'{v:.{nd}f}'


def summ(v, nd=2):
    if not v:
        return 'n=0'
    return (f"n={len(v)} p10={fmt(q(v,.1),nd)} med={fmt(q(v,.5),nd)} p90={fmt(q(v,.9),nd)} mean={fmt(sum(v)/len(v),nd)} "
            f"sd={fmt(st.pstdev(v),nd) if len(v)>1 else 'nan'}")


def stage_at(x, y, z):
    # GardenModel.StageAt, garden frame
    if z < -62 or z > 76 or x < -40 or x > 40: return 'None'
    if z < -18.5: return 'Plaza'
    if z < -12.5 and y < 1.2: return 'Canal'
    if x < -26.8 and z < -1 and y < 1.8 + 1.2: return 'Ramp'
    if x < -25.2 and z < 9 and y > .9: return 'WestLanding'
    if -25.2 <= x <= 25.2 and -2 < z < 11: return 'Drums'
    if x > 25.2 and z < 10: return 'EastLanding'
    if x > 26.5 and z < 24: return 'Lock'
    if z < 33.2 and (x > 10 or (x > 7.5 and z < 27)): return 'Dyke'
    if z < 33.2: return 'Quay'
    if z < 48.5: return 'Boats'
    if z < 60.5: return 'GateYard'
    return 'Exit'


def load_run(run_dir):
    matches = []
    for f in sorted(glob.glob(run_dir.rstrip('/\\') + '/i*/pr_*.jsonl')):
        evs = load(f)
        names = [e['bot'] for e in evs if e.get('ev') == 'bot_info']
        info = {e['bot']: e for e in evs if e.get('ev') == 'bot_info'}
        seed = next((e['seed'] for e in evs if e.get('ev') == 'match_start'), None)
        pos = [(e['t'], e['p']) for e in evs if e.get('ev') == 'pos']
        if not names:
            continue
        matches.append(dict(file=f, seed=seed, evs=evs, names=names, info=info, pos=pos))
    return matches


def tracks(m):
    if 'tr' not in m:
        tr = {n: [] for n in m['names']}
        for t, p in m['pos']:
            for i, n in enumerate(m['names']):
                if i >= len(p): continue
                x, y, z, sec, state, wait = p[i][:6]
                tr[n].append((t, x, y, z - ZOFF, int(sec), int(state), int(wait)))
        m['tr'] = tr
    return m['tr']


def match_len(m):
    return max(e.get('t', 0) for e in m['evs'])


# ------------------------------------------------------------------ measure.py sections, ported
LINES = [
    ('Plaza z=-50', 'z', -50, (-12, 12), 'Plaza'),
    ('Plaza z=-40', 'z', -40, (-12, 12), 'Plaza'),
    ('Plaza z=-30', 'z', -30, (-12, 12), 'Plaza'),
    ('Plaza z=-22', 'z', -22, (-12, 12), 'Plaza'),
    ('Canal x=-8', 'x', -8, (-19, -12), 'Canal'),
    ('Canal x=-15', 'x', -15, (-19, -12), 'Canal'),
    ('Canal x=-22', 'x', -22, (-19, -12), 'Canal'),
    ('Ramp z=-7', 'z', -7, (-36, -26.5), 'Ramp'),
    ('Lock z=15', 'z', 15, (26.5, 35.5), 'Lock'),
    ('Lock z=20', 'z', 20, (26.5, 35.5), 'Lock'),
    ('Dyke x=30', 'x', 30, (23.5, 33.5), 'Dyke'),
    ('Dyke x=20', 'x', 20, (23.5, 33.5), 'Dyke'),
    ('Dyke x=12', 'x', 12, (23.5, 33.5), 'Dyke'),
    ('Yard z=52', 'z', 52, (-15, 15), 'GateYard'),
    ('Yard z=57', 'z', 57, (-15, 15), 'GateYard'),
]
EXTRA_LINES = [('Exit z=66', 'z', 66, (-15, 15), 'Exit')]     # pooled.py's exit line, T1 info only
STAGE_ORDER = ['Plaza', 'Canal', 'Ramp', 'WestLanding', 'Drums', 'EastLanding', 'Lock', 'Dyke', 'Quay', 'Boats',
               'GateYard', 'Exit']


def train(m, kinds, filt=None):
    out = collections.defaultdict(list)
    for e in m['evs']:
        if e.get('ev') in kinds and 'bot' in e and (filt is None or filt(e)):
            out[e['bot']].append(e['t'])
    return out


def coincid(trains, w, T, rel=None):
    # share of events with another bot's event within +-w s (rel(b1, b2, t) True = a causal pair, left out)
    allev = sorted((t, b) for b, ts in trains.items() for t in ts)
    hit = 0
    for i, (t, b) in enumerate(allev):
        j = i - 1; ok = False
        while j >= 0 and t - allev[j][0] <= w:
            if allev[j][1] != b and (rel is None or not rel(b, allev[j][1], t)): ok = True; break
            j -= 1
        j = i + 1
        while not ok and j < len(allev) and allev[j][0] - t <= w:
            if allev[j][1] != b and (rel is None or not rel(b, allev[j][1], t)): ok = True; break
            j += 1
        hit += ok
    return hit, len(allev)


def bins3(trains, T, k=3):
    b = collections.defaultdict(set)
    for bot, ts in trains.items():
        for t in ts: b[int(t)].add(bot)
    return sum(1 for s in b.values() if len(s) >= k)


def legacy(matches):
    """measure.py's sections A-H, K and M. Returns (text lines, results by section)."""
    out = []
    P = lambda *a: out.append(' '.join(str(x) for x in a))
    R = {}
    P('matches', len(matches), [m['seed'] for m in matches])

    # A. the start
    P('\n== A. start: distance moved by the first samples (t=1.03, 2.03 s) ==')
    d1all, d2all, conv = [], [], []
    for m in matches:
        for n, s in tracks(m).items():
            if len(s) < 3: continue
            t0, x0, y0, z0 = s[0][:4]
            t1, x1, y1, z1 = s[1][:4]
            t2, x2, y2, z2 = s[2][:4]
            d1all.append(math.hypot(x1 - x0, z1 - z0)); d2all.append(math.hypot(x2 - x0, z2 - z0))
            conv.append(abs(x0) - abs(x1))
    P('d(1.0 s) m:', summ(d1all))
    P('d(2.0 s) m:', summ(d2all))
    P('lateral move toward x=0 in the first second (m):', summ(conv))
    per_match = []
    for m in matches:
        v = [math.hypot(s[1][1]-s[0][1], s[1][3]-s[0][3]) for s in tracks(m).values() if len(s) > 2]
        per_match.append((m['seed'], sum(1 for d in v if d > 2.5), len(v), st.pstdev(v) if v else float('nan')))
        P(f"  seed {m['seed']}: moved>2.5 m by 1.03 s: {sum(1 for d in v if d>2.5)}/{len(v)}; spread of d1 sd={st.pstdev(v):.2f}")
    R['A'] = dict(d1=d1all, conv=conv, per_match=per_match)

    # B. lateral spread at lines
    P('\n== B. lateral spread where bots cross the same line (1 Hz, linear interpolation, active only) ==')
    cross_all = collections.defaultdict(list)
    for mi, m in enumerate(matches):
        for n, s in tracks(m).items():
            seen = set()
            for a, b in zip(s, s[1:]):
                ta, xa, ya, za, _, sta, _ = a
                tb, xb, yb, zb, _, stb, _ = b
                if sta != 0 or stb != 0: continue
                if math.hypot(xb - xa, zb - za) > 6: continue
                for name, axis, c, rng_, lab in LINES + EXTRA_LINES:
                    if name in seen: continue
                    ua, ub = (za, zb) if axis == 'z' else (xa, xb)
                    if (ua - c) * (ub - c) > 0 or ua == ub: continue
                    f = (c - ua) / (ub - ua)
                    lat = (xa + f * (xb - xa)) if axis == 'z' else (za + f * (zb - za))
                    if not (rng_[0] <= lat <= rng_[1]): continue
                    seen.add(name)
                    cross_all[name].append((mi, n, ta + f * (tb - ta), lat))
    # 2b-6 (skeptic correction M13): buddy pairs (bot_buddy, side by side or trailing) are left out of the pair rows
    buddy = collections.defaultdict(list)
    for mi, m in enumerate(matches):
        for e in m['evs']:
            if e.get('ev') == 'bot_buddy':
                buddy[mi].append((frozenset((e['bot'], e['mate'])), e['t'], e['t'] + float(e.get('s', 0))))
    def is_buddy(mi, a, b, t):
        k = frozenset((a, b))
        return any(k == kk and t0 - 1 <= t <= t1 + 2 for kk, t0, t1 in buddy[mi])
    RB = {}
    nbud = 0
    for name, axis, c, rng_, lab in LINES + EXTRA_LINES:
        v = cross_all[name]
        lats = [x[3] for x in v]
        if not lats:
            if (name, axis, c, rng_, lab) in LINES: P(name, 'no crossings')
            continue
        per = collections.defaultdict(list)
        for mi, n, t, lat in v: per[mi].append((t, lat, n))
        sds, iqrs, within, pairgap = [], [], [], []
        for mi, arr in per.items():
            L = [a[1] for a in arr]
            if len(L) > 2:
                sds.append(st.pstdev(L)); iqrs.append(q(L, .75) - q(L, .25))
                med = q(L, .5)
                within.append(sum(1 for x in L if abs(x - med) <= .25) / len(L))
            arr.sort()
            for i in range(len(arr)):
                for j in range(i + 1, len(arr)):
                    if arr[j][0] - arr[i][0] > 2.0: break
                    if is_buddy(mi, arr[i][2], arr[j][2], arr[i][0]):
                        nbud += 1
                        continue
                    pairgap.append(abs(arr[j][1] - arr[i][1]))
        close = sum(1 for g in pairgap if g < .5) / max(1, len(pairgap))
        RB[name] = dict(n=len(lats), iqr=q(iqrs, .5), close=close, pairs=len(pairgap))
        if (name, axis, c, rng_, lab) not in LINES:
            continue
        P(f"{name:12s} crossings={len(lats):3d} lateral sd per match med={fmt(q(sds,.5))} IQR per match med={fmt(q(iqrs,.5))} "
          f"share within 0.25 m of the match median={fmt(q(within,.5))} | pairs crossing <2 s apart: n={len(pairgap)} gap med={fmt(q(pairgap,.5))} p25={fmt(q(pairgap,.25))} share<0.5 m={fmt(close)}")
    if nbud: P(f"(buddy pairs left out of the pair rows: {nbud})")
    R['B'] = RB

    # C. heading change, speed, straightness
    P('\n== C. per-second heading change, speed and straightness (active, not teleport, by stage) ==')
    by_stage_turn = collections.defaultdict(list); by_stage_speed = collections.defaultdict(list)
    straight = collections.defaultdict(list); stops = collections.defaultdict(lambda: [0, 0])
    for m in matches:
        for n, s in tracks(m).items():
            steps = []
            for a, b in zip(s, s[1:]):
                ta, xa, ya, za, _, sta, wa = a
                tb, xb, yb, zb, _, stb, wb = b
                dt = tb - ta
                if dt <= 0: continue
                d = math.hypot(xb - xa, zb - za)
                ok = sta == 0 and stb == 0 and d < 6
                steps.append((ok, (xb - xa) / dt, (zb - za) / dt, stage_at(xa, ya, za), d / dt))
            for i, (ok, vx, vz, stg, sp) in enumerate(steps):
                if not ok: continue
                by_stage_speed[stg].append(sp)
                stops[stg][1] += 1
                if sp < .3: stops[stg][0] += 1
                if i > 0 and steps[i - 1][0] and sp > 1.0 and steps[i - 1][4] > 1.0:
                    h0 = math.atan2(steps[i - 1][1], steps[i - 1][2]); h1 = math.atan2(vx, vz)
                    by_stage_turn[stg].append(abs((math.degrees(h1 - h0) + 180) % 360 - 180))
            for i in range(len(steps) - 3):
                w = steps[i:i + 4]
                if not all(x[0] and x[4] > 1.0 for x in w): continue
                px = sum(x[1] for x in w); pz = sum(x[2] for x in w)
                straight[w[0][3]].append(math.hypot(px, pz) / sum(x[4] for x in w))
    RC = {}
    for stg in STAGE_ORDER:
        tv = by_stage_turn[stg]; sv = by_stage_speed[stg]
        if not sv: continue
        big = sum(1 for d in tv if d > 45) / max(1, len(tv)); huge = sum(1 for d in tv if d > 90) / max(1, len(tv))
        P(f"{stg:11s} speed m/s {summ(sv)} | stopped(<0.3 m/s) {stops[stg][0]}/{stops[stg][1]}")
        P(f"{'':11s} heading change/s deg med={fmt(q(tv,.5),0)} p90={fmt(q(tv,.9),0)} >45deg {big:.0%} >90deg {huge:.0%} (n={len(tv)}) | straightness(4 s) med={fmt(q(straight[stg],.5))} p10={fmt(q(straight[stg],.1))}")
        RC[stg] = dict(turn=q(tv, .5), straight=q(straight[stg], .5))
    allsp = [v for s in by_stage_speed.values() for v in s if v > .3]
    hist = collections.Counter(round(v * 2) / 2 for v in allsp)
    P('speed histogram (0.5 m/s bins, moving seconds):', sorted(hist.items()))
    R['C'] = RC

    # D. synchrony (measure.py's baseline: 20 shifts, seed 7)
    P('\n== D. synchrony: events by different bots close in time (observed vs a circular-shift baseline) ==')
    rng = random.Random(7)
    RD = {}
    for label, kinds, filt in [
        ('soc_start (activity starts)', {'soc_start'}, None),
        ('soc_start+soc_end (activity switches)', {'soc_start', 'soc_end'}, None),
        ('bot_go (leaves a wait at an obstacle)', {'bot_go'}, None),
        ('bot_dive (all dives)', {'bot_dive'}, None),
        ('soc_divehop', {'soc_divehop'}, None),
        ('bot_wait end (wait over)', {'bot_wait'}, None),
    ]:
        O = {'w0': [0, 0], 'w01': [0, 0], 'w05': [0, 0]}; B = {'w0': [0, 0], 'w01': [0, 0], 'w05': [0, 0]}
        b3o = b3b = 0
        for m in matches:
            T = match_len(m)
            tr = train(m, kinds, filt)
            for key, w in (('w0', .001), ('w01', .1), ('w05', .5)):
                h, n = coincid(tr, w, T); O[key][0] += h; O[key][1] += n
            b3o += bins3(tr, T)
            for rep in range(20):
                sh = {b: sorted(((t + off) % T) for t in ts) for b, ts in tr.items() for off in [rng.uniform(0, T)]}
                for key, w in (('w0', .001), ('w01', .1), ('w05', .5)):
                    h, n = coincid(sh, w, T); B[key][0] += h / 20; B[key][1] += n / 20
                b3b += bins3(sh, T) / 20
        P(f"{label}: n={O['w01'][1]} | same frame: obs {O['w0'][0]/max(1,O['w0'][1]):.1%} vs base {B['w0'][0]/max(1,B['w0'][1]):.1%}"
          f" | within 0.1 s: obs {O['w01'][0]/max(1,O['w01'][1]):.1%} vs base {B['w01'][0]/max(1,B['w01'][1]):.1%}"
          f" | within 0.5 s: obs {O['w05'][0]/max(1,O['w05'][1]):.1%} vs base {B['w05'][0]/max(1,B['w05'][1]):.1%}"
          f" | 1-s bins with 3+ bots: obs {b3o} vs base {b3b:.1f} (8 matches)")
        RD[label.split(' ')[0]] = dict(n=O['w0'][1], same=O['w0'][0] / max(1, O['w0'][1]), b3=b3o, b3null=b3b)
    P("\nsame obstacle, different bots, 'bot_go' within 0.2 s / 0.5 s (pairs per obstacle family):")
    fam = collections.Counter(); fam2 = collections.Counter(); famn = collections.Counter()
    for m in matches:
        gos = sorted((e['t'], e['at'], e['bot']) for e in m['evs'] if e.get('ev') == 'bot_go')
        for i, (t, at, b) in enumerate(gos):
            famn[at.split(':')[0]] += 1
            for j in range(i + 1, len(gos)):
                if gos[j][0] - t > .5: break
                if gos[j][1] == at and gos[j][2] != b:
                    if gos[j][0] - t <= .2: fam[at.split(':')[0]] += 1
                    fam2[at.split(':')[0]] += 1
    for k in famn:
        P(f'  {k}: go events {famn[k]}, pairs <=0.2 s {fam[k]}, pairs <=0.5 s {fam2[k]}')
    P('\ndeparture phase spread at periodic obstacles (circular sd of t mod period, per match and key, s):')
    RD['phase'] = {}
    for famk, Pp in PERIOD.items():
        sds = phase_sds(matches, 'bot_go', famk, Pp)
        P(f"  {famk}: keys {len(sds)}, circular sd of go-phase med={fmt(q(sds,.5))} s p10={fmt(q(sds,.1))} p90={fmt(q(sds,.9))} (uniform would be ~{Pp/math.sqrt(12):.2f}+)")
        RD['phase'][famk] = q(sds, .5)
    R['D'] = RD

    # E. waits
    P('\n== E. waits ==')
    wl = collections.defaultdict(list)
    for m in matches:
        for e in m['evs']:
            if e.get('ev') == 'bot_wait':
                wl[e['at'].split(':')[0] if not e['at'].endswith('_first') else e['at']].append(e['s'])
    for k, v in sorted(wl.items(), key=lambda kv: -len(kv[1])):
        P(f'  {k:14s} {summ(v)}')
    fl = collections.defaultdict(list)
    for m in matches:
        for e in m['evs']:
            if e.get('ev') == 'bot_wait' and e['at'].endswith('_first'):
                inf = m['info'].get(e['bot'], {})
                fl[(inf.get('skill'), inf.get('style'))].append(e['s'])
    P('  first-look waits by skill/style:')
    for k, v in sorted(fl.items()):
        P(f'    {k}: {summ(v)}')
    idle = collections.defaultdict(list); nn = collections.defaultdict(list); queue_n = collections.Counter()
    for m in matches:
        tr = tracks(m)
        ws = collections.defaultdict(list)
        for e in m['evs']:
            if e.get('ev') == 'bot_wait':
                ws[e['bot']].append((e['t'] - e['s'], e['t'], e['at']))
        for b, ivs in ws.items():
            s = tr.get(b, [])
            for (t0, t1, k) in ivs:
                pts = [p for p in s if t0 + .05 <= p[0] <= t1 - .05 and p[5] == 0]
                for a, c in zip(pts, pts[1:]):
                    idle[k.split(':')[0]].append(math.hypot(c[1] - a[1], c[3] - a[3]) / (c[0] - a[0]))
        for t, p in m['pos']:
            here = collections.defaultdict(list)
            for i, b in enumerate(m['names']):
                for (t0, t1, k) in ws.get(b, []):
                    if t0 <= t <= t1:
                        here[k].append((b, p[i][0], p[i][2] - ZOFF))
            for k, L in here.items():
                fk = k.split(':')[0]
                queue_n[len(L)] += 1
                if len(L) < 2: continue
                for (b, x, z) in L:
                    # one bot can hold two overlapping waits on the same key; skip when no other bot is there
                    d = min((math.hypot(x - x2, z - z2) for (b2, x2, z2) in L if b2 != b), default=None)
                    if d is not None: nn[fk].append(d)
    P('  movement while waiting (m/s between 1 Hz samples inside a wait):')
    for k, v in sorted(idle.items(), key=lambda kv: -len(kv[1])):
        still = sum(1 for x in v if x < .1) / max(1, len(v))
        P(f'    {k:14s} {summ(v)} share <0.1 m/s {still:.0%}')
    P('  nearest waiting neighbour at the same obstacle key (m):')
    for k, v in sorted(nn.items(), key=lambda kv: -len(kv[1])):
        P(f'    {k:14s} {summ(v)} share <0.6 m {sum(1 for x in v if x<.6)/max(1,len(v)):.0%}')
    P('  bots waiting at one key at a sample (count of samples):', sorted(queue_n.items()))
    R['E'] = dict(fl=fl,
                  still={k: sum(1 for x in v if x < .1) / len(v) for k, v in idle.items() if v},
                  near={k: sum(1 for x in v if x < .6) / len(v) for k, v in nn.items() if v})

    # F. gang-ups
    P('\n== F. gang-ups ==')
    tot_min = 0; gang_eps = 0; maxc = collections.Counter(); turns = 0; gang_by_stage = collections.Counter()
    for m in matches:
        tot_min += match_len(m) / 60
        open_ = {}; ivs = collections.defaultdict(list)
        for e in m['evs']:
            if e.get('ev') == 'soc_start' and e.get('act') in ('Hunt', 'Toy', 'Drag') and e.get('on'):
                open_[e['bot']] = (e['t'], e['on'], e.get('stage'))
            elif e.get('ev') == 'soc_end' and e['bot'] in open_:
                t0, on, stg = open_.pop(e['bot']); ivs[on].append((t0, e['t'], e['bot'], stg))
        for v, L in ivs.items():
            L.sort()
            pts = []
            for (t0, t1, b, stg) in L:
                pts.append((t0, 1, b, stg)); pts.append((t1, -1, b, stg))
            pts.sort()
            cur = set(); in_gang = False; peak = 0
            for i, (t, d, b, stg) in enumerate(pts):
                if d == 1: cur.add(b)
                else: cur.discard(b)
                # (2b-5: the count is read after every change at one instant - one bot's act switch, a soc_end and a
                # soc_start in the same frame, no longer splits an episode)
                if i + 1 < len(pts) and pts[i + 1][0] == t: continue
                n = len(cur)
                if n >= 2 and not in_gang:
                    in_gang = True; gang_eps += 1; peak = n; gang_by_stage[stg] += 1
                elif n >= 2: peak = max(peak, n)
                elif n < 2 and in_gang:
                    in_gang = False; maxc[peak] += 1
            for a, b2 in zip(L, L[1:]):
                if b2[2] != a[2] and 0 <= b2[0] - a[1] <= 10: turns += 1
    P(f"  episodes with 2+ concurrent attackers (Hunt/Toy/Drag) on one victim: {gang_eps} in {tot_min:.1f} match-min = {gang_eps/tot_min:.2f}/min; peak sizes {dict(maxc)}; by stage {dict(gang_by_stage)}")
    P(f'  hand-overs (another bot starts on the same victim <=10 s after one ended): {turns} = {turns/tot_min:.2f}/min')
    R['F'] = dict(eps=gang_eps, minutes=tot_min, rate=gang_eps / tot_min, peak=max(maxc) if maxc else 0)

    # G. activity starts by stage
    P('\n== G. activity starts by garden stage ==')
    c = collections.Counter()
    for m in matches:
        for e in m['evs']:
            if e.get('ev') == 'soc_start': c[(e.get('stage'), e.get('act'))] += 1
    for k, v in sorted(c.items(), key=lambda kv: str(kv[0])): P('  ', k, v)
    c2 = collections.Counter()
    for m in matches:
        for e in m['evs']:
            if e.get('ev') == 'bot_dive': c2[(e.get('stage'), e.get('why'))] += 1
    P('  dives by stage and why:', sorted(c2.items(), key=lambda kv: str(kv[0])))
    R['G'] = c

    # H. dive-hops
    P('\n== H. dive-hop gaps (same bot, consecutive soc_divehop) ==')
    gaps = collections.defaultdict(list); cnt = collections.Counter(); nb = collections.Counter()
    for m in matches:
        for b in m['names']:
            soc = m['info'][b].get('social'); nb[soc] += 1
            ts = sorted(e['t'] for e in m['evs'] if e.get('ev') == 'soc_divehop' and e['bot'] == b)
            cnt[soc] += len(ts)
            for a, c_ in zip(ts, ts[1:]):
                if c_ - a < 15: gaps[soc].append(c_ - a)
    for soc in cnt:
        P(f'  {soc:10s} hops {cnt[soc]} over {nb[soc]} bot-matches ({cnt[soc]/nb[soc]:.1f} each); gap<15 s {summ(gaps[soc])}')

    # K. waiting spots (slot comb)
    P('\n== K. waiting spots: lateral position histogram (slot comb?) ==')
    RK = {}
    for fam_, (ax, c0, k) in SLOTS.items():
        vals = []
        for m in matches:
            tr = tracks(m)
            for e in m['evs']:
                if e.get('ev') == 'bot_wait' and e['at'].startswith(fam_ + ':') and e['s'] > 1.0:
                    t0, t1 = e['t'] - e['s'], e['t']
                    for p in tr.get(e['bot'], []):
                        if t0 + .3 <= p[0] <= t1 and p[5] == 0:
                            vals.append(p[1] if ax == 'x' else p[3])
        comb = [c0 + k * (L + d) for L in (-1, 0, 1) for d in (-.2, .2)]
        near = sum(1 for v in vals if min(abs(v - c) for c in comb) <= .1)
        h = collections.Counter(round((v - c0) / .1) * .1 for v in vals)
        P(f'  {fam_}: samples {len(vals)}, within 0.1 m of the 6 slot values {near}/{len(vals)} = {near/max(1,len(vals)):.0%}; slots {[round(c,2) for c in comb]}')
        P('   offset histogram (0.1 m):', sorted((round(a, 1), b) for a, b in h.items() if b >= 3))
        RK[fam_] = dict(vals=vals, comb=comb, share=near / max(1, len(vals)))
    R['K'] = RK

    # M. per-bot median speed on open ground
    P('\n== M. per-bot median speed on open ground (Plaza, Canal, Ramp, GateYard, Exit), moving seconds ==')
    pb = collections.defaultdict(list)
    for m in matches:
        for b, s in tracks(m).items():
            v = []
            for a, c_ in zip(s, s[1:]):
                if a[5] or c_[5]: continue
                d = math.hypot(c_[1]-a[1], c_[3]-a[3]) / (c_[0]-a[0])
                if stage_at(a[1], a[2], a[3]) in OPEN_GROUND and 1.0 < d < 6:
                    v.append(d)
            if len(v) > 10:
                pb[m['info'][b].get('social')].append(q(v, .5))
    allm = [x for v in pb.values() for x in v]
    P('  all bots:', summ(allm))
    for k, v in pb.items(): P(f'  {k}: {summ(v)}')
    R['M'] = dict(sd=st.pstdev(allm) if len(allm) > 1 else float('nan'))
    return out, R


PERIOD = {'gate': 4.5, 'robot': 4.5, 'drum': 6.0}
SLOTS = {'gate': ('x', 31.0, 1.4), 'robot': ('z', 28.0, .7)}


def phase_sds(matches, ev, famk, P):
    sds = []
    for m in matches:
        per = collections.defaultdict(list)
        for e in m['evs']:
            if e.get('ev') == ev and str(e.get('at', '')).startswith(famk + ':') and not e.get('emergency'):
                per[e['at']].append(e['t'])
        for k, ts in per.items():
            if len(ts) < 4: continue
            C = sum(math.cos(2 * math.pi * t / P) for t in ts) / len(ts)
            S = sum(math.sin(2 * math.pi * t / P) for t in ts) / len(ts)
            sds.append(math.sqrt(-2 * math.log(max(math.hypot(C, S), 1e-9))) * P / (2 * math.pi))
    return sds


def split_sections(text):
    out = {}; cur = None
    for line in text.splitlines():
        if line.startswith('== ') and len(line) > 4 and line[4] == '.':
            cur = line[3]; out[cur] = []
        if cur:
            out[cur].append(line.rstrip())
    return {k: '\n'.join(v).strip() for k, v in out.items()}


# ------------------------------------------------------------------ tell rows
def relations(m):
    """pair -> sorted times the two were attacker and target (any logged bot/victim, on, by, captor, from link)."""
    names = set(m['names']); rel = collections.defaultdict(list)
    for e in m['evs']:
        b = e.get('bot')
        if b not in names: continue
        for k in ('victim', 'on', 'by', 'captor', 'from', 'of'):
            o = e.get(k)
            if isinstance(o, str) and o in names and o != b:
                rel[frozenset((b, o))].append(e['t'])
    for v in rel.values(): v.sort()
    def is_rel(a, b, t):
        ts = rel.get(frozenset((a, b)))
        if not ts: return False
        i = bisect.bisect_right(ts, t + .001)
        return i > 0 and ts[i - 1] >= t - 2.0
    return is_rel


def shift_null(matches, kinds, fn, rng, reps=NULL_REPS, filt=None):
    tot = 0.0; n = 0.0
    for m in matches:
        T = match_len(m); tr = train(m, kinds, filt)
        for _ in range(reps):
            sh = {b: sorted(((t + off) % T) for t in ts) for b, ts in tr.items() for off in [rng.uniform(0, T)]}
            a, b = fn(sh, T); tot += a / reps; n += b / reps
    return tot, n


def gang_detail(matches):
    """gang2.py's concurrent-activity episodes and contact piles, plus S2's hunter-centred rate and the soc_gang lines."""
    durs = []; holder = 0; eps = []; piles = collections.Counter(); hunter_eps = 0; hunter_min = 0.0
    gang_lines = sum(1 for m in matches for e in m['evs'] if str(e.get('ev', '')).startswith('soc_gang'))
    ff = sum(1 for m in matches for e in m['evs'] if e.get('ev') == 'soc_ff')
    accidental = 0; gang_turns = []; gang_sizes = []
    for m in matches:
        T = match_len(m)
        hunters = {b for b in m['names'] if m['info'][b].get('social') == 'hunter'}
        hunter_min += len(hunters) * T / 60
        gangs = collections.defaultdict(list)     # victim -> [(t0, t1)]
        ends = [e for e in m['evs'] if e.get('ev') == 'soc_gang_end']
        for e in ends:
            # (turns count gangs that had 2+ members; a call nobody joined is not an episode)
            if (e.get('size') or 0) >= 2: gang_turns.append(e.get('turns') or 0)
            gang_sizes.append(e.get('size') or 0)
        for e in m['evs']:
            if e.get('ev') == 'soc_gang' and e.get('victim'):
                nxt = next((x for x in ends if x['t'] >= e['t'] and (x.get('victim') in (None, e['victim']))), None)
                gangs[e['victim']].append((e['t'], nxt['t'] if nxt else e['t'] + 30))
        open_ = {}; ivs = collections.defaultdict(list)
        for e in m['evs']:
            if e.get('ev') == 'soc_start' and e.get('act') in ('Hunt', 'Toy', 'Drag') and e.get('on'):
                open_[e['bot']] = (e['t'], e['on'], e['act'])
            elif e.get('ev') == 'soc_end' and e['bot'] in open_:
                t0, on, act = open_.pop(e['bot']); ivs[on].append((t0, e['t'], e['bot'], act))
        for v, L in ivs.items():
            pts = sorted([(a, 1, b, act) for (a, z, b, act) in L] + [(z, -1, b, act) for (a, z, b, act) in L])
            cur = {}; start = None; acts = set(); bots = set()
            for i, (t, d, b, act) in enumerate(pts):
                if d == 1: cur[b] = act
                else: cur.pop(b, None)
                if d == 1 and len(cur) >= 2 and start is not None: acts.add(act)
                if i + 1 < len(pts) and pts[i + 1][0] == t: continue      # (as in F: one instant at a time)
                if len(cur) >= 2:
                    if start is None: start = t; acts = set(); bots = set()
                    acts |= set(cur.values()); bots |= set(cur)
                elif start is not None:
                    durs.append(t - start); holder += 'Drag' in acts
                    hunter_eps += bool(bots & hunters)
                    if not any(a <= start <= z for a, z in gangs.get(v, [])): accidental += 1
                    start = None
        hits = collections.defaultdict(list)
        for e in m['evs']:
            ev = e.get('ev'); v = e.get('victim') or e.get('on')
            if ev in ('bot_dive', 'bot_tackle', 'soc_grab', 'soc_skill') and v:
                hits[v].append((e['t'], e['bot'], ev))
        for v, L in hits.items():
            L.sort(); i = 0
            while i < len(L):
                j = i; bs = {L[i][1]}
                while j + 1 < len(L) and L[j + 1][0] - L[j][0] <= 3.0:
                    j += 1; bs.add(L[j][1])
                if len(bs) >= 2: piles[len(bs)] += 1
                i = j + 1
    durs.sort()       # gang2.py's nearest-rank median
    return dict(n=len(durs), len_med=durs[int(round((len(durs) - 1) * .5))] if durs else None, holder=holder / max(1, len(durs)),
                hunter_rate=hunter_eps / hunter_min if hunter_min else None, piles=dict(piles),
                pile_max=max(piles) if piles else 0, gang_lines=gang_lines, ff=ff, accidental=accidental,
                turns2=(sum(1 for x in gang_turns if x >= 2) / len(gang_turns)) if gang_turns else None,
                gang_size_max=max(gang_sizes) if gang_sizes else None)


def comb_excess(vals, comb, half=.1, bw=.5):
    """M14: share within .1 m of the six lane values minus the share the batch's own x histogram (smoothed at .5 m) puts
    there."""
    if not vals: return None, None, None
    obs = sum(1 for v in vals if min(abs(v - c) for c in comb) <= half) / len(vals)
    cdf = lambda x: .5 * (1 + math.erf(x / (bw * math.sqrt(2))))
    exp = sum(sum(cdf(c + half - v) - cdf(c - half - v) for c in comb) for v in vals) / len(vals)
    return obs, exp, obs - exp


def equal_waits(matches, rng, reps=NULL_REPS):
    """T8b: pairs of bot_wait with the same key, two bots, durations equal to .01 s; null = durations permuted within
    each key over the batch."""
    rows = [(mi, e['at'], e['bot'], round(e['s'], 2)) for mi, m in enumerate(matches) for e in m['evs']
            if e.get('ev') == 'bot_wait']
    def count(rs):
        a = collections.Counter((mi, k, s) for mi, k, b, s in rs)
        b = collections.Counter((mi, k, s, bt) for mi, k, bt, s in rs)
        return sum(n * (n - 1) // 2 for n in a.values()) - sum(n * (n - 1) // 2 for n in b.values())
    obs = count(rows)
    byk = collections.defaultdict(list)
    for i, r in enumerate(rows): byk[r[1]].append(i)
    tot = 0
    for _ in range(reps):
        new = list(rows)
        for k, idx in byk.items():
            durs = [rows[i][3] for i in idx]; rng.shuffle(durs)
            for i, d in zip(idx, durs): new[i] = rows[i][:3] + (d,)
        tot += count(new)
    return obs, tot / reps


def mv_rows(matches):
    """T15 and T9 from `mv` lines: [x, z, bodyYaw, moveYaw or -1, camYaw, speed, motor, grounded, act] per bot (the
    2b-2 layout; the list key is taken as 'm' or 'p').

    T15 counts the keys motor's own stretches only (motor == 2, MotorKind.Free), since 12-14: outside them the camera
    is a follower of the body that no bot steers by, and counting "camera off the body" there counted a tumbling body
    and a sharp turn as a glance (s2c_keysb16: 5.4 of the 6.0 glances a minute came from stretches the keyboard did not
    have; a held strafe key was .09). A glance is now the camera's own out-and-back: it leaves its heading by more than
    35 degrees and is back within 20 degrees of it .25-2.1 s later, on the keys. The rates stay per bot-minute of the
    whole match (the recorder's 1.5 glances a minute is of play, not of open ground), so a motor that seldom has the
    pawn fails low, which is the truth; keys_share says how seldom. The heading jumps are given on the keys and off
    them: exact steering has them too (7.5 % in s2c_keysb16), so that number alone never showed the motor."""
    dang = lambda a, b: abs((a - b + 180) % 360 - 180)
    have = False; jumps = moving = jk = mk = 0; flicks = glances = fl_rest = 0; swivel = 0.0; minutes = 0.0; keys_s = 0.0
    for m in matches:
        mv = [(e['t'], e.get('m') or e.get('p')) for e in m['evs'] if e.get('ev') == 'mv']
        if not mv: continue
        have = True; minutes += len(m['names']) * match_len(m) / 60
        for i in range(len(m['names'])):
            s = [(t, p[i]) for t, p in mv if p and i < len(p)]
            prev = None
            for t, r in s:
                spd, myaw, cam, body = r[5], r[3], r[4], r[2]
                if prev is not None and t - prev[0] >= .095:
                    pt, pr = prev
                    on = r[6] == 2 and pr[6] == 2
                    if on: keys_s += t - pt
                    if spd > 1.0 and pr[5] > 1.0 and myaw >= 0 and pr[3] >= 0:
                        moving += 1; mk += on
                        if dang(myaw, pr[3]) >= 35: jumps += 1; jk += on
                    dcam = dang(cam, pr[4])
                    if dcam >= 90 * (t - pt) / .4 and dcam >= 30:
                        if on: flicks += 1
                        else: fl_rest += 1
                    if spd < .3 and pr[5] < .3:
                        swivel += (t - pt) if dang(body, pr[2]) > 45 * (t - pt) / .5 else 0
                    prev = (t, r)
                elif prev is None:
                    prev = (t, r)
            # glances: the camera's own out-and-back, starting on the keys
            j = 0; n = len(s)
            while j < n:
                t0, r0 = s[j]
                if r0[6] != 2: j += 1; continue
                out = None; k = j + 1; done = False
                while k < n and s[k][0] - t0 <= 2.6:
                    d = dang(s[k][1][4], r0[4])
                    if out is None:
                        if s[k][0] - t0 > .5: break
                        if d > 35: out = s[k][0]
                    elif d < 20:
                        done = s[k][0] - out >= .25
                        break
                    k += 1
                if done: glances += 1; j = k + 1
                else: j += 1
    if not have: return None
    return dict(jump_share=jk / mk if mk else None, jump_rest=(jumps - jk) / max(1, moving - mk), keys_share=mk / max(1, moving),
                flicks=flicks / minutes, glances=glances / minutes, flicks_rest=fl_rest / minutes,
                glances_keys_min=glances / (keys_s / 60) if keys_s > 0 else None, swivel=swivel)


def hop_no(matches):
    """Why a chain's dive did not go (smart_summary's hop_no, flag hops since 12-14): seconds a hunter's or a joker's
    run by stage and cause, the dives there, and the dives a minute of the seconds DiveHop was asked on that stage.
    None when no summary carries the field."""
    sec = collections.defaultdict(lambda: collections.Counter()); dives = collections.Counter(); runs = 0; have = False
    for m in matches:
        hj = set()
        for e in m['evs']:
            if e.get('ev') == 'smart_summary' and 'hop_no' in e:
                have = True
                if e.get('social') in ('hunter', 'joker'):
                    hj.add(e['bot']); runs += 1
                    for part in (e['hop_no'] or '').split(';'):
                        if ':' not in part: continue
                        st, rest = part.split(':', 1)
                        for kv in rest.split(','):
                            k, v = kv.split('=')
                            sec[st][k] += float(v)
        for e in m['evs']:
            if e.get('ev') == 'soc_divehop' and e.get('bot') in hj: dives[e.get('stage')] += 1
    if not have or not runs: return None
    # Dives a minute of travelling alone, the recorder's own measure (15 a minute, M): the seconds DiveHop was asked on
    # the stages with hops, less those it stood and waited, had an opponent within 2.5 m or had just respawned.
    hs = ('Plaza', 'Canal', 'Ramp', 'WestLanding', 'EastLanding', 'Quay', 'GateYard')
    alone = sum(v for st in hs for k, v in sec[st].items() if k not in ('wait', 'opp', 'respawn')) / runs
    return {'runs': runs, 'alone_s': alone, 'alone_rate': 60 * sum(dives[st] for st in hs) / runs / alone if alone > 0 else None,
            'stages': {st: {'dives': dives[st] / runs, 'asked_s': sum(c.values()) / runs,
                                           'no': {k: v / runs for k, v in c.most_common()}} for st, c in sec.items()}}


# M1's spread check: each WithMotion field (bot_info, 2b-2) and mrng's first draws, by (match, team): the share of
# teams whose six values span under 25 % of the field's range (independent draws: about .5 %; target <= 5 %).
MOTION_FIELDS = {'start_react': (.12, 1.2), 'cam_rate': (250, 450), 'tap_cool': (3, 8), 'lane_habit': (-.85, .85),
                 'drift_tau': (4, 9), 'route_look': (3, 4.5), 'queue_gap': (.7, 1.3), 'first_look_bot': (.714, 1.286),
                 'late_lean': (.6, 1.4), 'flick_pace': (.8, 1.15), 'flick_at': (30, 50), 'pursuit_tau': (.1, .25),
                 'cam_noise': (2, 4), 'key_hold': (.1, .2), 'strafe_use': (.2, .6), 'stop_slop': (.03, .12),
                 'glance_rate': (.8, 2), 'm_lane0': (0, 1), 'm_cam0': (0, 1)}


def motion_spread(matches, reps=2000):
    """M1: per (match, team), a field's six values spanning under 25 % of its range. The null is the same share for six
    values drawn from the batch's own pool of that field (so a skewed field like start_react is not blamed for its
    shape); a linear-seed lattice shows as an observed share well above the null."""
    pools = collections.defaultdict(list); teams_vals = []
    for m in matches:
        for team in (0, 1):
            rows = [i for i in m['info'].values() if i.get('team') == team]
            if len(rows) < 6: continue
            tv = {}
            for f, (lo, hi) in MOTION_FIELDS.items():
                vals = [r.get(f) for r in rows if r.get(f) is not None]
                if len(vals) == len(rows): tv[f] = vals; pools[f].extend(vals)
            teams_vals.append(tv)
    if not pools: return None
    rng = random.Random(20261206)
    obs = collections.Counter(); null = {}; n_t = collections.Counter()
    for tv in teams_vals:
        for f, vals in tv.items():
            lo, hi = MOTION_FIELDS[f]; n_t[f] += 1
            if max(vals) - min(vals) < .25 * (hi - lo): obs[f] += 1
    for f, pool in pools.items():
        lo, hi = MOTION_FIELDS[f]; k = 0
        for _ in range(reps):
            d = [rng.choice(pool) for _ in range(6)]
            if max(d) - min(d) < .25 * (hi - lo): k += 1
        null[f] = k / reps
    tot = sum(n_t.values())
    share = sum(obs.values()) / max(1, tot); null_share = sum(null[f] * n_t[f] for f in n_t) / max(1, tot)
    worst = max(n_t, key=lambda f: obs[f] / n_t[f] - null[f])
    return dict(teams=len(teams_vals), share=share, null=null_share, worst=worst,
                worst_share=obs[worst] / n_t[worst], worst_null=null[worst])


def counters(matches, R):
    """Every row's numbers (a dict of plain values; None = the lines are missing)."""
    V = {}
    rng = random.Random(20261206)
    evs_all = lambda kind: [e for m in matches for e in m['evs'] if e.get('ev') == kind]
    has = lambda kind: any(e.get('ev') == kind for m in matches for e in m['evs'])
    nm = len(matches)
    V['matches'] = nm
    V['lines'] = {k: has(k) for k in ('bot_run', 'bot_look', 'soc_gang', 'soc_ff', 'soc_push', 'mv')}
    V['lines']['along'] = any(len(p[0]) > 6 for m in matches for t, p in m['pos'][:1] if p)
    # T1, T2
    B = R['B']
    t1 = ['Plaza z=-30', 'Plaza z=-22', 'Canal x=-15', 'Canal x=-22', 'Ramp z=-7']
    V['T1'] = {'iqr': [B.get(k, {}).get('iqr') for k in t1],
               'info': [B.get(k, {}).get('iqr') for k in ('Yard z=57', 'Exit z=66')]}
    V['T2'] = {'close': [B.get(k, {}).get('close') for k in t1]}
    # T3
    pm = R['A']['per_match']
    V['T3'] = {'sd': [x[3] for x in pm], 'past': sum(x[1] for x in pm) / max(1, sum(x[2] for x in pm)),
               'pull': q(R['A']['conv'], .5)}
    # T4 (same frame, causal pairs left out) and T13
    t4 = {}
    for key, kinds in (('wait', {'bot_wait'}), ('go', {'bot_go'}), ('act', {'soc_start'})):
        h = n = hr = 0
        for m in matches:
            tr = train(m, kinds); rel = relations(m)
            a, b = coincid(tr, .001, 0, rel); h += a; n += b
            hr += coincid(tr, .001, 0)[0]
        nh, nn_ = shift_null(matches, kinds, lambda sh, T: coincid(sh, .001, T), rng)
        t4[key] = h / max(1, n); t4[key + '_raw'] = hr / max(1, n); t4[key + '_null'] = nh / max(1, nn_)
    V['T4'] = t4
    b3 = sum(bins3(train(m, {'soc_start'}), 0) for m in matches)
    b3n, _ = shift_null(matches, {'soc_start'}, lambda sh, T: (bins3(sh, T), 0), rng)
    V['T13'] = {'bins': b3, 'null': b3n}
    # T5 (bot_run when logged, else bot_go) with M12's ceilings
    ev5 = 'bot_run' if V['lines']['bot_run'] else 'bot_go'
    margins = [m['info'][b].get('margin') for m in matches for b in m['names'] if m['info'][b].get('margin') is not None]
    mbar = sum(margins) / len(margins) if margins else .2
    V['T5'] = {'src': ev5, 'gate': q(phase_sds(matches, ev5, 'gate', 4.5), .5),
               'robot': q(phase_sds(matches, ev5, 'robot', 4.5), .5),
               'drum': q(phase_sds(matches, ev5, 'drum', 6.0), .5),
               'gate_ceil': (1.71 - 2 * mbar) / math.sqrt(12), 'robot_ceil': (1.30 - 2 * mbar) / math.sqrt(12)}
    # T6, T7
    obs, exp, exc = comb_excess(R['K']['gate']['vals'], R['K']['gate']['comb'])
    near = R['E']['near']; still = R['E']['still']
    V['T6'] = {'comb': obs, 'comb_chance': exp, 'comb_excess': exc, 'robot_comb': R['K']['robot']['share'],
               'near': [near.get(k) for k in ('gate', 'robot', 'drum')]}
    V['T7'] = {'still': [still.get(k) for k in ('gate', 'robot')]}
    # T8
    cells = {k: v for k, v in R['E']['fl'].items() if len(v) >= 8}
    cv = {f'{k[0]}/{k[1]}': st.pstdev(v) / (sum(v) / len(v)) for k, v in cells.items()}
    norm = [x / q(v, .5) for v in cells.values() for x in v]
    V['T8'] = {'cv': cv, 'med': {f'{k[0]}/{k[1]}': q(v, .5) for k, v in cells.items()},
               'pooled': st.pstdev(norm) / (sum(norm) / len(norm)) if norm else None,
               'ok_cells': sum(1 for x in cv.values() if x >= .30), 'cells': len(cv)}
    o, nl = equal_waits(matches, rng)
    V['T8b'] = {'pairs': o, 'null': nl}
    # T9
    sw = [e.get('swivel_s') for e in evs_all('smart_summary') if e.get('swivel_s') is not None]
    wait_min = sum(e.get('s', 0) for e in evs_all('bot_wait')) / 60
    mvr = mv_rows(matches)
    V['T9'] = {'swivel': sum(sw) if sw else (mvr['swivel'] if mvr else None),
               'taps': (sum(1 for e in evs_all('bot_look') if e.get('tap')) / wait_min) if V['lines']['bot_look'] and wait_min else None}
    if V['T9']['swivel'] is None and V['T9']['taps'] is None:
        V['T9'] = None
    # T10 (rates.py window: inside garden_in..garden_out, bots with > 5 s there)
    hop_n = collections.Counter(); gmin = collections.Counter(); stages = set()
    for m in matches:
        gin = {}; gout = {}
        for e in m['evs']:
            if e.get('ev') == 'smart_summary':
                gin[e['bot']] = e.get('garden_in', 0); gout[e['bot']] = e.get('garden_out', 0)
        for b in gin:
            gs = (gout[b] or 0) - gin[b]
            if gs <= 5: continue
            soc = m['info'].get(b, {}).get('social')
            gmin[soc] += gs / 60
            for e in m['evs']:
                if e.get('ev') == 'soc_divehop' and e.get('bot') == b and gin[b] <= e['t'] <= (gout[b] or 1e9):
                    hop_n[soc] += 1; stages.add(e.get('stage'))
    V['T10'] = {'overall': sum(hop_n.values()) / max(1e-9, sum(gmin.values())),
                'by_kind': {k: hop_n[k] / gmin[k] for k in gmin if gmin[k] > 0}, 'stages': len(stages)}
    V['hop_no'] = hop_no(matches)
    V['T10']['alone_rate'] = V['hop_no']['alone_rate'] if V['hop_no'] else None
    V['T10']['alone_s'] = V['hop_no']['alone_s'] if V['hop_no'] else None
    # T11
    per = []
    for m in matches:
        c = collections.Counter(e.get('stage') for e in m['evs'] if e.get('ev') == 'soc_start')
        per.append(c)
    tot = collections.Counter()
    for c in per: tot.update(c)
    V['T11'] = {'lockdyke': sum(1 for c in per if c['Lock'] + c['Dyke'] > 0), 'drums': sum(1 for c in per if c['Drums']),
                'boats': sum(1 for c in per if c['Boats']),
                'by_stage': {k: tot[k] for k in ('Drums', 'Lock', 'Dyke', 'Quay', 'Boats')}}
    # T12
    g = gang_detail(matches)
    mins = R['F']['minutes']
    V['T12'] = {'rate': R['F']['rate'], 'peak': max(R['F']['peak'], g['pile_max']), 'act_peak': R['F']['peak'],
                'len_med': g['len_med'], 'holder': g['holder'], 'hunter_rate': g['hunter_rate'],
                'accidental': g['accidental'] / mins, 'piles': g['piles'],
                'turns2': g['turns2'], 'ff': (g['ff'] / nm) if V['lines']['soc_ff'] or g['gang_lines'] else None,
                'gang_lines': g['gang_lines']}
    # T14
    share = []
    for m in matches:
        for b, s in tracks(m).items():
            v = []
            for a, c_ in zip(s, s[1:]):
                if a[5] or c_[5]: continue
                d = math.hypot(c_[1]-a[1], c_[3]-a[3]) / (c_[0]-a[0])
                if stage_at(a[1], a[2], a[3]) in OPEN_GROUND and 1.0 < d < 6: v.append(d)
            if len(v) > 10: share.append(sum(1 for d in v if d > 3.0) / len(v))
    C = R['C']; t14s = ['Plaza', 'Canal', 'Ramp', 'GateYard']
    V['T14'] = {'sprint_p10': q(share, .1), 'sprint_p90': q(share, .9), 'spread': (q(share, .9) - q(share, .1)) * 100,
                'turn': [C.get(k, {}).get('turn') for k in t14s], 'straight': [C.get(k, {}).get('straight') for k in t14s]}
    V['T15'] = mvr
    V['guard'] = guard_extras(matches)
    V['motion_spread'] = motion_spread(matches)
    V['pace'] = pace_rows(matches)
    return V


# ------------------------------------------------------------------ guard extras and pace rows
def guard_extras(matches):
    """Contact-free success by key and falls by stage (2.3 G3 rule, M16's contact), dash_travel and emote starts by
    stage, bot_down by key (and by cause when logged)."""
    keys = collections.defaultdict(collections.Counter)
    falls = collections.defaultdict(lambda: [0, 0])
    starts = collections.defaultdict(collections.Counter)
    downs = collections.Counter()
    for m in matches:
        team = {b: m['info'][b].get('team') for b in m['names']}
        hit = collections.defaultdict(list)        # victim -> times an opponent touched it
        last = {}
        mv = [(e['t'], e.get('m') or e.get('p')) for e in m['evs'] if e.get('ev') == 'mv']
        for e in m['evs']:
            ev = e.get('ev'); b = e.get('bot')
            if ev in CONTACT_EVS:
                v = e.get('victim') or e.get('on')
                if v in team and team.get(b) != team.get(v): hit[v].append(e['t'])
            elif ev == 'soc_hurt' and e.get('by') in team and team.get(e.get('by')) != team.get(b):
                hit[b].append(e['t'])
        for t, p in mv:            # an opponent within .8 m in mv
            if not p: continue
            for i, a in enumerate(m['names']):
                for j in range(i + 1, len(m['names'])):
                    if j < len(p) and team[a] != team[m['names'][j]] and math.hypot(p[i][0] - p[j][0], p[i][1] - p[j][1]) < .8:
                        hit[a].append(t); hit[m['names'][j]].append(t)
        for v in hit.values(): v.sort()
        def touched(b, t):
            ts = hit.get(b, ()); i = bisect.bisect_right(ts, t)
            return i > 0 and ts[i - 1] >= t - 3.0
        for e in m['evs']:
            ev = e.get('ev'); b = e.get('bot'); t = e.get('t', 0)
            if ev == 'bot_stage':
                last[b] = e.get('to')
            elif ev == 'bot_go':
                keys[e.get('at')]['go'] += 1
            elif ev == 'bot_fail':
                keys[e.get('key')]['fail'] += 1
                if touched(b, t): keys[e.get('key')]['fail_contact'] += 1
            elif ev == 'fall':
                f = falls[last.get(b, '?')]; f[0] += 1
                if not touched(b, t): f[1] += 1
            elif ev == 'soc_skill' and e.get('skill') == 'dash_travel':
                starts['dash_travel'][last.get(b, '?')] += 1
            elif ev == 'soc_emote':
                starts['emote'][last.get(b, '?')] += 1
            elif ev == 'bot_down':
                downs[(e.get('key') or 'none') + (':' + e['cause'] if e.get('cause') else '')] += 1
    rates = {}
    for k, c in keys.items():
        if not k or not c['go']: continue
        tries = c['go'] - c['fail_contact']
        rates[k] = dict(go=c['go'], fail=c['fail'], fail_contact=c['fail_contact'],
                        rate=(c['go'] - c['fail']) / c['go'], free=(c['go'] - c['fail']) / tries if tries > 0 else None)
    return dict(keys=rates, falls={k: {'all': v[0], 'free': v[1]} for k, v in falls.items()},
                dash_travel=dict(starts['dash_travel']), emote=dict(starts['emote']), bot_down=dict(downs))


def pace_rows(matches):
    """P1 (garden median of bots through without a rescue), stage medians over seats before their first rescue (M17),
    and per-key wait medians at the Quay and the Boats (M17)."""
    secs = []; stage_t = collections.defaultdict(list); waits = collections.defaultdict(list)
    for m in matches:
        done = {}; rescued = collections.Counter(); first_rescue = {}
        for e in m['evs']:
            ev = e.get('ev')
            if ev == 'garden_done': done[e['bot']] = e.get('seconds')
            elif ev == 'rescue':
                rescued[e['bot']] += 1; first_rescue.setdefault(e['bot'], e['t'])
            elif ev == 'bot_wait' and str(e.get('at', '')).startswith('boat'):
                waits[e['at']].append(e['s'])
        for b, s in done.items():
            if rescued[b] == 0 and s is not None: secs.append(s)
        spent = collections.defaultdict(collections.Counter); last = {}; at = {}
        for e in m['evs']:
            if e.get('ev') != 'bot_stage': continue
            b = e['bot']; t = e['t']
            if b in first_rescue and t > first_rescue[b]: continue
            if b in last and last[b] in STAGE_ORDER: spent[b][last[b]] += t - at[b]
            last[b] = e.get('to'); at[b] = t
        for b, c in spent.items():
            for k, v in c.items(): stage_t[k].append(v)
    return dict(P1=q(secs, .5), n=len(secs), stage={k: q(v, .5) for k, v in stage_t.items()},
                boat_wait={k: q(v, .5) for k, v in waits.items()})


# ------------------------------------------------------------------ the report section
def _f(x, nd=2, pct=False):
    if x is None or (isinstance(x, float) and x != x): return '-'
    return f'{100 * x:.{max(0, nd - 2)}f}%' if pct else f'{x:.{nd}f}'


def _all(xs, lo=None, hi=None):
    if not xs or any(x is None or x != x for x in xs): return None
    return all((lo is None or x >= lo) and (hi is None or x <= hi) for x in xs)


def _rows(V, ref, nm):
    """(id, label, value text, v3 text, target, tag, pass) for every counter."""
    out = []
    def row(i, label, show, target, tag, ok):
        v = V.get(i); r = (ref or {}).get(i)
        out.append((i, label, show(v) if v else '줄 없음', show(r) if r else '-', target, tag, ok(v, r) if v else None))
    lst = lambda xs, **k: ' '.join(_f(x, **k) for x in xs)
    row('T1', '줄 건널 때 옆 위치 IQR (광장 -30, -22, 수로 -15, -22, 경사로; 마당·출구 참고)',
        lambda v: f"{lst(v['iqr'])} m ({lst(v['info'])})", '.5-1.5 m each', 'G', lambda v, r: _all(v['iqr'], .5, 1.5))
    row('T2', '2초 안에 같은 줄을 .5 m 안으로 건넌 쌍', lambda v: lst(v['close'], pct=True), '<= 50 % each', 'G',
        lambda v, r: _all(v['close'], None, .5))
    row('T3', '출발: 판별 1초 거리 SD; 1.03초에 2.5 m 넘은 몫; 첫 1초 가운데 쏠림',
        lambda v: f"{_f(q(v['sd'], .5))} m (>= .5 m in {sum(1 for x in v['sd'] if x >= .5)}/{len(v['sd'])}); "
                  f"{_f(v['past'], pct=True)}; {_f(v['pull'])} m",
        'SD >= .5 m in >= 6 of 8; 15-45 %; <= .6 m (M11)', 'E',
        lambda v, r: sum(1 for x in v['sd'] if x >= .5) >= .75 * len(v['sd']) and .15 <= v['past'] <= .45 and v['pull'] <= .6)
    row('T4', '같은 프레임: 기다림 끝; bot_go; 활동 시작 (원인 쌍 뺌; 귀무)',
        lambda v: f"{_f(v['wait'], 3, True)}; {_f(v['go'], 3, True)}; {_f(v['act'], 3, True)} "
                  f"(raw {_f(v['act_raw'], 3, True)}; null {_f(v['wait_null'], 3, True)}, {_f(v['go_null'], 3, True)}, {_f(v['act_null'], 3, True)})",
        '<= 2 %; <= 2 %; <= 1 %', 'G', lambda v, r: v['wait'] <= .02 and v['go'] <= .02 and v['act'] <= .01)
    row('T5', '출발 위상 원형 SD: 문, 로봇 (드럼 참고; 천장)',
        lambda v: f"{_f(v['gate'])}, {_f(v['robot'])} s (drum {_f(v['drum'])}; ceiling {_f(v['gate_ceil'])}, {_f(v['robot_ceil'])}; {v['src']})",
        'gates >= .40 s, robots >= .24 s (M12)', 'G',
        lambda v, r: _all([v['gate']], .40) and _all([v['robot']], .24))
    def t6ok(v, r):
        if v['comb_excess'] is None or not r: return None
        lim = [None if x is None else .6 * x for x in r['near']]
        return v['comb_excess'] <= .05 and all(a is not None and b is not None and a <= b for a, b in zip(v['near'], lim))
    row('T6', '문 기다림 빗살 (우연 보정); 이웃 < .6 m: 문, 로봇, 드럼 (로봇 빗살 참고)',
        lambda v: f"{_f(v['comb'], pct=True)} - chance {_f(v['comb_chance'], pct=True)} = {_f(v['comb_excess'], 3, True)}; "
                  f"{lst(v['near'], pct=True)} (robot comb {_f(v['robot_comb'], pct=True)})",
        'excess <= 5 points; each <= .6 x reference (M14)', 'G', t6ok)
    row('T7', '기다리는 동안 가만히 선 표본: 문, 로봇', lambda v: lst(v['still'], pct=True), '20-50 % each', 'G',
        lambda v, r: _all(v['still'], .2, .5))
    def t8ok(v, r):
        meds = None
        if r and r.get('med'):
            meds = all(abs(v['med'][k] / r['med'][k] - 1) <= .15 for k in v['med'] if k in r['med'])
        base = v['pooled'] is not None and v['pooled'] >= .30 and v['ok_cells'] >= .75 * v['cells']
        return base and (meds if meds is not None else True)
    row('T8', '첫 보기 기다림 CV: 칸 묶음; CV >= .30 칸 수',
        lambda v: f"pooled {_f(v['pooled'])}; {v['ok_cells']}/{v['cells']} cells (CV {_f(min(v['cv'].values()) if v['cv'] else None)}-{_f(max(v['cv'].values()) if v['cv'] else None)})",
        'pooled >= .30 and >= 6 of 8 cells; medians within 15 % of v3 (M15)', 'E', t8ok)
    row('T8b', '똑같은 기다림 길이 (같은 키, 두 봇)', lambda v: f"{v['pairs']} (null {_f(v['null'], 1)})", '<= 2 x null', 'G',
        lambda v, r: v['pairs'] <= 2 * v['null'])
    def t9ok(v, r):
        if v['swivel'] is not None and v['swivel'] > 0: return False
        if v['taps'] is not None and not 2 <= v['taps'] <= 8: return False
        return None if v['swivel'] is None or v['taps'] is None else True
    row('T9', '선 채로 몸 돌리기 초; 기다림 분당 톡',
        lambda v: f"{_f(v['swivel'], 1)} s; {_f(v['taps'], 1)}", '0; 2-8', 'M; G', t9ok)
    def t10ok(v, r):
        hj = [x for k, x in v['by_kind'].items() if k in ('hunter', 'joker')]
        ot = [x for k, x in v['by_kind'].items() if k not in ('hunter', 'joker')]
        # (12-14: with the hop_no counters of flag hops the hunters and jokers are judged by the recorder's own measure,
        # dives a minute of travelling alone (15, M; the band 8-20 is a judgement). Their 3-8 a minute of the whole run
        # was a guess: a hunter travels alone for about 21 s of a 157 s run, s2d_hops16. Without the counters the old
        # rule stands.)
        if v.get('alone_rate') is not None:
            return bool(8 <= v['alone_rate'] <= 20) and _all(ot, .5, 2) and v['stages'] >= 6
        return _all(hj, 3, 8) and _all(ot, .5, 2) and v['stages'] >= 6
    row('T10', '다이브 홉 봇-분당 (사냥꾼·장난꾼 / 나머지); 홉 나온 구간 수; 사냥꾼·장난꾼이 혼자 달리는 1분당 (그 시간, 초)',
        lambda v: f"{_f(v['overall'])} (" + ', '.join(f"{k} {_f(x, 1)}" for k, x in sorted(v['by_kind'].items())) + f"); {v['stages']}; "
                  f"{_f(v.get('alone_rate'), 1)} ({_f(v.get('alone_s'), 1)})",
        'alone 8-20 (without counters: hunters, jokers 3-8); others .5-2; >= 6', 'M / G', t10ok)
    s8 = lambda n: max(1, math.ceil(n * nm / 8))
    row('T11', '구간별 활동 시작 판 수: 수문/둑, 드럼, 배',
        lambda v: f"{v['lockdyke']}, {v['drums']}, {v['boats']} of {nm} (" + ', '.join(f"{k} {x}" for k, x in v['by_stage'].items()) + ')',
        'Lock|Dyke >= 6 of 8; Drums >= 4 of 8; Boats >= 4 of 8', 'G',
        lambda v, r: v['lockdyke'] >= s8(6) and v['drums'] >= s8(4) and v['boats'] >= s8(4))
    def t12ok(v, r):
        parts = [1 <= v['rate'] <= 2, v['peak'] <= 3, 5 <= v['len_med'] <= 18, v['holder'] >= .5, v['accidental'] <= .3]
        if not all(parts): return False
        if v['turns2'] is None or v['ff'] is None: return None      # no soc_gang / soc_ff lines yet
        return v['turns2'] >= .5 and v['ff'] <= 1
    row('T12', '몰려 때리기: 분당; 최대 크기; 길이 중앙값; 잡는 봇 몫; 차례 2+ 몫; 우연 분당; 팀킬 판당 (사냥꾼 기준)',
        lambda v: f"{_f(v['rate'])}/min; {v['peak']}; {_f(v['len_med'])} s; {_f(v['holder'], pct=True)}; "
                  f"{_f(v['turns2'], pct=True)}; {_f(v['accidental'])}/min; {_f(v['ff'], 1)} (hunter {_f(v['hunter_rate'])}/min vs M 1.6)",
        '1-2/min; <= 3; 5-18 s; >= 50 %; >= 50 %; <= .3/min; <= 1', 'M / G', t12ok)
    row('T13', '1초 칸에 3+ 봇이 활동 시작', lambda v: f"{v['bins']} (null {_f(v['null'], 1)})", '<= 1.5 x null', 'G',
        lambda v, r: v['bins'] <= 1.5 * v['null'])
    row('T14', '전력질주 몫 p10-p90 폭; 초당 방향 바뀜 (광장, 수로, 경사로, 정문 마당); 4초 곧음',
        lambda v: f"{_f(v['spread'], 1)} pts; {lst(v['turn'], nd=0)} deg/s; {lst(v['straight'])}",
        'spread >= 20 pts (2b-8); 10-25 deg/s and .85-.95 (2b-13)', 'G',
        lambda v, r: v['spread'] >= 20 and _all(v['turn'], 10, 25) and _all(v['straight'], .85, .95))
    # (12-14: counted on the keys motor's own stretches; the floor on its share of the moving steps is a judgement, G -
    # a motor that has the pawn for a tenth of a run cannot be what JY sees. Old baselines lack the new fields.)
    row('T15', '손놀림 (mv, 키보드가 쥔 구간만): 키보드가 쥔 몫; .1초 방향 튐 몫 (그 밖 구간); 카메라 휙 분당; 힐끗 분당 (키보드 1분당)',
        lambda v: f"{_f(v.get('keys_share'), pct=True)}; {_f(v['jump_share'], pct=True)} ({_f(v.get('jump_rest'), pct=True)}); "
                  f"{_f(v['flicks'], 1)}; {_f(v['glances'], 2)} ({_f(v.get('glances_keys_min'), 1)})",
        '>= 30 %; 3-15 %; 4-15; .8-2', 'G; G; G; M',
        lambda v, r: None if v.get('keys_share') is None else bool(
            v['keys_share'] >= .3 and v['jump_share'] is not None and .03 <= v['jump_share'] <= .15
            and 4 <= v['flicks'] <= 15 and .8 <= v['glances'] <= 2))
    return out


def robot_tells_section(run_dir_or_values, baseline_path=None, ref_name=None):
    """The "## 로봇 티" markdown section: one row per counter with the value, the v3 baseline, the target with its tag
    and pass or fail, then the guard extras and the pace rows. Takes a run folder or counters() output."""
    V = run_dir_or_values
    if isinstance(V, str):
        ms = load_run(V); _, R = legacy(ms); V = counters(ms, R)
    base = None
    bp = baseline_path or os.path.join(HERE, 'tells_baseline.json')
    if os.path.exists(bp):
        bj = json.load(open(bp, encoding='utf-8'))
        base = bj['runs'].get(ref_name or bj.get('ref', 's2_a_v3'))
    nm = V['matches']
    lines = []; w = lines.append
    w('## 로봇 티')
    w('')
    w(f"판 {nm}. 기준 = {ref_name or 's2_a_v3'}. 근거: M 녹화, E 추정, G 판단. 판정: 통과/실패, 줄 없음 = 그 로그 줄이 없는 옛 판.")
    w('')
    w('| 줄 | 세는 것 | 값 | 기준(v3) | 목표 | 근거 | 판정 |')
    w('|---|---|---|---|---|---|---|')
    for i, label, val, ref, target, tag, ok in _rows(V, base, nm):
        verdict = '통과' if ok is True else ('실패' if ok is False else ('줄 없음' if val == '줄 없음' else '-'))
        w(f'| {i} | {label} | {val} | {ref} | {target} | {tag} | {verdict} |')
    hn = V.get('hop_no')
    if hn:
        w('')
        w(f"### 연속 다이빙이 안 나간 까닭 (사냥꾼·장난꾼 {hn['runs']} 번의 달리기, 한 번당 초)")
        w('')
        w('| 구간 | 다이빙 | 물어본 시간 | 물어본 1분당 다이빙 | 막은 것 (초) |')
        w('|---|---|---|---|---|')
        for st in STAGE_ORDER:
            x = hn['stages'].get(st)
            if not x or x['asked_s'] < .05: continue
            w(f"| {st} | {x['dives']:.2f} | {x['asked_s']:.1f} | {60 * x['dives'] / x['asked_s']:.1f} | "
              + ', '.join(f'{k} {v:.1f}' for k, v in x['no'].items() if v >= .05) + ' |')
    g = V['guard']
    w('')
    w('### 가드 추가 줄')
    w('')
    fam = collections.defaultdict(list)
    for k, r in g['keys'].items():
        fam[k.split(':')[0] if not k.startswith('boat:quay') else 'boat:quay'].append(r)
    parts = []
    for f, rs in sorted(fam.items()):
        free = [r['free'] for r in rs if r['free'] is not None and r['go'] >= 50]
        allr = [r['rate'] for r in rs if r['go'] >= 50]
        if allr:
            parts.append(f"{f} {100 * min(allr):.0f}-{100 * max(allr):.0f}% (접촉 없이 {100 * min(free):.0f}-{100 * max(free):.0f}%)")
    w('- 성공률 (시도 50+ 키, 범위): ' + '; '.join(parts))
    w('- 떨어짐 구간별 (전체/접촉 없이): ' + ', '.join(f"{k} {v['all']}/{v['free']}" for k, v in sorted(g['falls'].items(), key=lambda kv: -kv[1]['all'])))
    w('- dash_travel 시작 구간별: ' + (', '.join(f'{k} {v}' for k, v in sorted(g['dash_travel'].items(), key=lambda kv: -kv[1])) or '없음'))
    w('- 이모트 시작 구간별: ' + (', '.join(f'{k} {v}' for k, v in sorted(g['emote'].items(), key=lambda kv: -kv[1])) or '없음'))
    w('- bot_down 키별: ' + ', '.join(f'{k} {v}' for k, v in sorted(g['bot_down'].items(), key=lambda kv: -kv[1])[:10]))
    ms_ = V.get('motion_spread')
    if ms_:
        w(f"- M1 움직임 수 퍼짐 (팀 여섯 값이 범위의 25 % 안에 몰린 몫; null = 같은 판 값에서 뽑은 여섯; 목표 <= null + 5 점): "
          f"{100 * ms_['share']:.1f} % (null {100 * ms_['null']:.1f} %), 가장 몰린 {ms_['worst']} "
          f"{100 * ms_['worst_share']:.0f} % (null {100 * ms_['worst_null']:.0f} %; 팀 {ms_['teams']}) "
          f"{'통과' if ms_['share'] <= ms_['null'] + .05 else '실패'}")
    p = V['pace']
    w('')
    w('### 속도 줄')
    w('')
    bp1 = (base or {}).get('pace', {}).get('P1')
    w(f"- P1 구조 없이 통과한 봇의 정원 중앙값: {_f(p['P1'], 1)}초 (n {p['n']}; v3 {_f(bp1, 1)}초; 목표 <= 151.8초) "
      f"{'통과' if p['P1'] is not None and p['P1'] <= 151.8 else '실패'}")
    bs = (base or {}).get('pace', {}).get('stage', {})
    w('- 구간 중앙값 (첫 구조 전까지, 초; 괄호 v3): ' + ', '.join(
        f"{k} {_f(p['stage'][k], 1)} ({_f(bs.get(k), 1)})" for k in STAGE_ORDER if k in p['stage']))
    w('- 배 키별 기다림 중앙값 (초): ' + ', '.join(f'{k} {_f(v, 2)}' for k, v in sorted(p['boat_wait'].items())))
    return '\n'.join(lines) + '\n'


def _jsonable(v):
    if isinstance(v, float): return None if v != v else round(v, 4)
    if isinstance(v, dict): return {str(k): _jsonable(x) for k, x in v.items()}
    if isinstance(v, (list, tuple)): return [_jsonable(x) for x in v]
    return v


def main():
    ap = argparse.ArgumentParser(description=__doc__.split('\n')[0])
    ap.add_argument('run_dir')
    ap.add_argument('--baseline', help='tells_baseline.json (default: next to this script)')
    ap.add_argument('--ref', help='baseline run to compare with (default: the file\'s "ref")')
    ap.add_argument('--out', help='write the markdown here')
    ap.add_argument('--legacy', help="write measure.py's sections A-H, K, M as text here ('-' = stdout)")
    ap.add_argument('--check-legacy', help="compare sections %s with a saved measure.py output" % CHECKED)
    ap.add_argument('--json', action='store_true', help='print the row values as JSON')
    ap.add_argument('--add-to-baseline', metavar='NAME', help="store this run's rows in the baseline file as NAME")
    a = ap.parse_args()
    ms = load_run(a.run_dir)
    if not ms:
        sys.exit(f'no i*/pr_*.jsonl under {a.run_dir}')
    lines, R = legacy(ms)
    text = '\n'.join(lines) + '\n'
    if a.legacy:
        if a.legacy == '-': sys.stdout.write(text)
        else: open(a.legacy, 'w', encoding='utf-8', newline='\n').write(text)
    if a.check_legacy:
        ref = split_sections(open(a.check_legacy, encoding='utf-8').read()); mine = split_sections(text)
        bad = 0
        for s in CHECKED:
            same = ref.get(s) == mine.get(s)
            bad += not same
            print(f'section {s}: {"same" if same else "DIFFERENT"}')
        if bad: sys.exit(1)
        return
    if a.legacy and not (a.json or a.out):
        return
    V = counters(ms, R)
    if a.add_to_baseline:
        bp = a.baseline or os.path.join(HERE, 'tells_baseline.json')
        bj = json.load(open(bp, encoding='utf-8')) if os.path.exists(bp) else {'ref': 's2_a_v3', 'runs': {}}
        bj['runs'][a.add_to_baseline] = _jsonable(V)
        open(bp, 'w', encoding='utf-8', newline='\n').write(json.dumps(bj, ensure_ascii=False, indent=1) + '\n')
        print(f'{a.add_to_baseline} -> {bp}')
        return
    if a.json:
        print(json.dumps(_jsonable(V), ensure_ascii=False, indent=1))
        return
    md = robot_tells_section(_jsonable(V), a.baseline, a.ref)
    if a.out:
        open(a.out, 'w', encoding='utf-8', newline='\n').write(md)
    sys.stdout.buffer.write(md.encode('utf-8'))


if __name__ == '__main__':
    main()

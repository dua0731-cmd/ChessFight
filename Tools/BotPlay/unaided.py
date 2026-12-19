# Honest crossing table of bot runs: a bot the runner had to move on ("rescue") did NOT cross by itself.
import json, glob, io, sys, os, collections, statistics
sys.stdout.reconfigure(encoding='utf-8')
R = 'C:/cf-gfx/botplay/runs/'
for name in sys.argv[1:]:
    files = sorted(glob.glob(R + name + '/i*/pr_*.jsonl'))
    if not files: print(name, 'no logs yet'); continue
    bots = ok = helped = 0; times = []; falls = collections.Counter(); nf = 0; ends = []; land = collections.Counter(); landrows = []; sect = ''; stuck = 0; errs = 0
    for p in files:
        tgt = None; garden = False; enter = {}; cross = {}; resc = collections.defaultdict(list); names = []; B = set(); fl = []
        for l in io.open(p, encoding='utf-8'):
            try: o = json.loads(l)
            except Exception: continue
            ev = o.get('ev'); b = o.get('bot'); t = o.get('t', 0)
            if 'sections' in o and not names: names = o['sections']
            if ev == 'brain_info' and o.get('pilot') == 'garden': tgt = o.get('garden_idx', 0); garden = True
            elif ev == 'pilot_info': tgt = o.get('idx')
            elif ev == 'section':
                if o.get('idx') == tgt: enter.setdefault(b, t)
                elif tgt is not None and o.get('idx', -1) > tgt: cross.setdefault(b, t)
            elif ev == 'garden_done' and garden: cross.setdefault(b, t)
            elif ev == 'rescue': resc[b].append(t)
            elif ev == 'fall': fl.append(o)
            elif ev == 'bot_summary': B.add(b)
            elif ev == 'match_end': ends.append(o.get('reason'))
            elif ev == 'eyes_land': landrows.append(o)
            elif ev == 'eyes_stuck': stuck += 1
            elif ev == 'eyes_error': errs += 1
        sect = names[tgt] if names and tgt is not None and tgt < len(names) else '?'
        for b in B or set(enter):
            bots += 1; c = cross.get(b)
            h = [x for x in resc.get(b, []) if c is None or x <= c]
            if c is not None and not h: ok += 1; times.append(c - enter.get(b, 0))
            elif c is not None: helped += 1
        for o in fl:
            if o.get('idx', tgt) not in (None, tgt): continue
            c = cross.get(o.get('bot'))
            if c is not None and o.get('t', 0) > c: continue
            nf += 1; falls[str(o.get('beat') or o.get('stage') or o.get('at') or '?')] += 1
    print(f'\n== {name} | {sect} | ends {dict(collections.Counter(ends))}')
    print(f'   bots {bots} | crossed by themselves {ok} ({100*ok/max(1,bots):.0f}%) | moved on by the runner {helped} | not across {bots-ok-helped} | median s of the unaided {statistics.median(times) if times else None} | falls/bot {nf/max(1,bots):.2f} | eyes_stuck {stuck} | eyes_error {errs}')
    for k, v in falls.most_common(8): print(f'     {v/max(1,bots):5.2f} falls/bot  {k}')
    if landrows:
        good = [o for o in landrows if o.get('landed') or o.get('ok') or o.get('res') == 'landed']
        print('   eyes_land keys', sorted(landrows[0].keys())); print('   sample', json.dumps(landrows[0], ensure_ascii=False)[:300])

"""Vault pilots side by side up to a cut time: falls by beat, downs, rescues, checkpoints reached, frames, partial switches.
Usage: python -I vault_cmp.py <cut seconds> <run dir> [<run dir> ...]   (bots by bot name only)"""
import collections, glob, json, os, sys

SECTION = '왕실 금고실'


def main(cut, run):
    files = sorted(glob.glob(os.path.join(run, 'i0', 'pr_*.jsonl')))
    if not files:
        print('==', run, 'no log')
        return
    falls, downs = collections.Counter(), 0
    resc, cps, fps, worst, over50 = 0, {}, [], 0, 0
    sw = collections.Counter()
    partial = None
    last_t = 0.0
    for line in open(files[0], encoding='utf-8'):
        if '"ev":"rec"' in line:
            continue
        try:
            e = json.loads(line)
        except ValueError:
            continue
        t = e.get('t', 0.0)
        last_t = max(last_t, t)
        k = e.get('ev')
        if k == 'way_partial':
            partial = e.get('what')
        if t > cut:
            continue
        if k == 'fall' and e.get('section') == SECTION:
            falls[str(e.get('beat'))[:1]] += 1
        elif k == 'down' and e.get('section') == SECTION:
            downs += 1
        elif k == 'rescue':
            resc += 1
        elif k == 'checkpoint':
            cps[e['bot']] = max(cps.get(e['bot'], 0), e['order'])
        elif k == 'frame_stats':
            fps.append(e.get('fps', 0))
            worst = max(worst, e.get('worst_ms', 0))
            over50 += e.get('over50', 0)
        elif k == 'way_partial_route':
            sw['to_route' if e.get('route') else 'to_way'] += 1
    s = sorted(fps)
    print('== %s (to %.0f s; log to %.0f s)' % (os.path.basename(run.rstrip('/\\')), cut, last_t))
    print('  partial: %s' % partial)
    print('  falls %d by beat %s | downs %d | rescues %d | switches %s' % (sum(falls.values()), dict(sorted(falls.items())), downs, resc, dict(sw)))
    print('  checkpoints %s' % sorted(collections.Counter(cps.values()).items(), reverse=True))
    if s:
        print('  fps median %.1f lowest %.1f | worst %d ms | over 50 ms %d' % (s[len(s) // 2], s[0], worst, over50))


if __name__ == '__main__':
    for r in sys.argv[2:]:
        main(float(sys.argv[1]), r)

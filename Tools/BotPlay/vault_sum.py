"""A section pilot (or a whole match) through one section: falls by beat, rescues, time across, frames, the partial way.
Usage: python -I vault_sum.py <section name> <run dir> [<run dir> ...]   (no names or ids printed: bots by bot name)"""
import glob, gzip, json, os, sys, collections


def events(run):
    files = sorted(glob.glob(os.path.join(run, 'i0', 'pr_*.jsonl')) + glob.glob(os.path.join(run, 'i0', 'pr_*.jsonl.gz')))
    if not files:
        return
    f = files[0]
    with (gzip.open if f.endswith('.gz') else open)(f, 'rt', encoding='utf-8') as fh:
        for line in fh:
            if '"ev":"rec"' in line:
                continue
            try:
                yield json.loads(line)
            except ValueError:
                pass


def main(name, run):
    idx = None
    ready = None
    falls = collections.Counter()
    rescues = collections.Counter()
    stucks = 0
    enter, leave = {}, {}
    fps, worst, over50 = [], 0, 0
    slow = 0
    proute = collections.Counter()
    end = None
    mapline = None
    hits = 0
    for e in events(run):
        k = e.get('ev')
        if k == 'match_start':
            secs = e.get('sections', [])
            idx = secs.index(name) if name in secs else None
        elif k == 'way_map' and idx is not None and e.get('sec') == idx and mapline is None:
            ready = e['t']
            mapline = e
        elif k == 'fall' and e.get('section') == name:
            falls[str(e.get('beat'))] += 1
        elif k == 'rescue' and e.get('idx') == idx:
            rescues[e.get('why')] += 1
        elif k == 'stuck' and e.get('idx') == idx:
            stucks += 1
        elif k == 'section' and idx is not None:
            if e['idx'] == idx:
                enter.setdefault(e['bot'], e['t'])
            elif e['idx'] == idx + 1:
                leave.setdefault(e['bot'], e['t'])
        elif k == 'frame_stats':
            fps.append(e.get('fps', 0))
            worst = max(worst, e.get('worst_ms', 0))
            over50 += e.get('over50', 0)
        elif k == 'slow_frame':
            slow += 1
        elif k == 'way_partial_route':
            proute['to_route' if e.get('route') else 'to_way'] += 1
        elif k == 'way_hit':
            hits += 1
        elif k == 'match_end':
            end = (e.get('reason'), round(e.get('t', 0), 1))
    print('==', os.path.basename(run.rstrip('/\\')), '| section idx', idx, '| end', end)
    if mapline:
        print('  map at %.1f s: from_start %s, partial_at %s from %s m (%s goals) | %s' % (
            mapline['t'], mapline.get('from_start_s'), mapline.get('partial_at'), mapline.get('partial_from_m'),
            mapline.get('partial_goals'), mapline.get('route_way', '')[:110]))
    print('  falls %d %s' % (sum(falls.values()), dict(falls.most_common(6))))
    print('  rescues %s | stuck %d | way_hit %d | partial switches %s' % (dict(rescues), stucks, hits, dict(proute)))
    t0 = ready if ready is not None else 0.0
    across = sorted(round(leave[b] - max(t0, enter.get(b, t0)), 1) for b in leave)
    print('  out of the section: %d bots, seconds from the map (or entry): %s' % (len(across), across))
    if fps:
        s = sorted(fps)
        print('  fps median %.1f, lowest %.1f | worst frame %d ms | frames over 50 ms %d | slow_frame lines %d' % (s[len(s) // 2], s[0], worst, over50, slow))


if __name__ == '__main__':
    for r in sys.argv[2:]:
        main(sys.argv[1], r)

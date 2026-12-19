"""Bunching at the mini-game sections by phase: before the team's stand-in, its first 10 s after, later.
Share of a team's samples in that section within 1.5 m of another pawn, moving and still apart.
usage: python -I depart_bunch.py <run dir> [<run dir> ...]   (no names or ids printed)"""
import glob, gzip, json, math, os, sys, collections


def open_rec(run):
    files = sorted(glob.glob(os.path.join(run, 'i0', 'pr_*.jsonl')) + glob.glob(os.path.join(run, 'i0', 'pr_*.jsonl.gz')))
    f = files[0]
    return (gzip.open if f.endswith('.gz') else open)(f, 'rt', encoding='utf-8')


def main(run):
    seats = []
    sec, team = {}, {}
    names = {}
    standin = {}          # (team, section name) -> t
    tot = collections.Counter()
    near = collections.Counter()
    departs = []
    with open_rec(run) as fh:
        for line in fh:
            if '"ev":"rec_info"' in line:
                seats = json.loads(line)['seats']
                continue
            if '"ev":"section"' in line:
                e = json.loads(line)
                sec[e['bot']] = e['idx']
                team[e['bot']] = e['team']
                names[e['idx']] = e.get('name', '?')
                continue
            if '"ev":"minigame_standin"' in line:
                e = json.loads(line)
                standin[(e['team'], e.get('name'))] = e['t']
                continue
            if '"ev":"depart"' in line:
                departs.append(json.loads(line).get('after', 0))
                continue
            if '"ev":"rec"' not in line:
                continue
            e = json.loads(line)
            t = e['t']
            P = e['p']
            for i, a in enumerate(P):
                if a is None or a[13] != 0:
                    continue
                s = seats[i]
                si = sec.get(s)
                tm = team.get(s)
                if si is None or tm is None:
                    continue
                nm = names.get(si)
                st = standin.get((tm, nm))
                if st is None:
                    # (a mini-game section is one with a stand-in for some team; the other team's may come later)
                    if (1 - tm, nm) not in standin:
                        continue
                    phase = 'before'
                else:
                    phase = 'before' if t < st else ('0-10s' if t < st + 10 else '10s+')
                moving = math.hypot(a[3], a[5]) >= .5
                is_near = False
                for j, b in enumerate(P):
                    if j == i or b is None:
                        continue
                    if abs(a[1] - b[1]) < 1.5 and math.hypot(b[0] - a[0], b[2] - a[2]) < 1.5:
                        is_near = True
                        break
                for k in ((nm, phase, moving), ('ALL', phase, moving)):
                    tot[k] += 1
                    if is_near:
                        near[k] += 1
    print('==', os.path.basename(run.rstrip('/\\')))
    if departs:
        departs.sort()
        print('  depart: n %d, after min %.2f median %.2f max %.2f s' % (len(departs), departs[0], departs[len(departs) // 2], departs[-1]))
    secs = sorted({k[0] for k in tot}, key=lambda n: (n == 'ALL', n))
    print('  %-14s %-24s %-24s %-24s' % ('', 'before (mov|still)', '0-10s after (mov|still)', '10s+ after (mov|still)'))
    for nm in secs:
        cells = []
        for ph in ('before', '0-10s', '10s+'):
            m = (nm, ph, True)
            s = (nm, ph, False)
            cells.append('%3.0f%% (%4d) | %3.0f%% (%4d)' % (100.0 * near[m] / max(1, tot[m]), tot[m], 100.0 * near[s] / max(1, tot[s]), tot[s]))
        print('  %-14s %s' % (nm, '  '.join(cells)))


if __name__ == '__main__':
    for r in sys.argv[1:]:
        main(r)

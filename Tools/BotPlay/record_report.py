"""Read play records (RigWork/ai-bot-test/human_ref/RECORD_FORMAT.md) and print, for the people's seats and for the
bots: samples, seconds covered, presses a minute by button, and time and falls by beat, with the beat names of the
game's own per-beat logs (sections_*.csv) so both can be laid side by side.

Usage:
  python record_report.py <run folder or pr_*.jsonl[.gz]> [...] [--history "<folder>/sections_*.csv"] [--section 왕실]
                          [--out report.md]

  Reads the game's own records too (R1116 PawnRushPlayRecord, the same format): the gzipped pr_*_host.jsonl.gz each
  test build writes to %USERPROFILE%/AppData/LocalLow/DefaultCompany/ChessFighter/PlayRecords, or the ones the log
  sharing brought to PlayLogs. A host file holds every seat; a pc file has no rec lines and is skipped.

  --history   the game's per-beat CSVs (each PC keeps them under
              %USERPROFILE%/AppData/LocalLow/DefaultCompany/ChessFighter/PawnRush/sections_*.csv): a third column set
  --section   only beats whose name starts with this (default: every beat met in the records)

Seconds in a beat come from the samples (each sample counts 1/hz to the beat its pawn is in); a match's figure is the
sum over that match, and the table shows the median over matches (person) or over bot-matches (bots). Falls are the
runner's fall lines, put on their section and beat. Standard library only.
"""
import argparse
import collections
import csv
import glob
import gzip
import json
import os
import statistics
import sys

PRESSES = ['jump', 'shove', 'skill', 'ability', 'ability2', 'ability3', 'emote']


def files_of(paths):
    out = []
    for p in paths:
        if os.path.isdir(p):
            out += sorted(glob.glob(os.path.join(p, '**', 'pr_*.jsonl'), recursive=True)
                          + glob.glob(os.path.join(p, '**', 'pr_*.jsonl.gz'), recursive=True))
        else:
            out += sorted(glob.glob(p))
    return out


class Match:
    def __init__(self, path):
        self.path = path
        self.seed = None
        self.hz = 0.0
        self.seats = []
        self.humans = set()
        self.beats = {}
        self.samples = collections.Counter()          # seat -> samples
        self.presses = collections.defaultdict(lambda: [0] * len(PRESSES))
        self.in_beat = collections.defaultdict(collections.Counter)   # seat -> beat name -> seconds
        self.falls = collections.defaultdict(collections.Counter)     # seat -> beat name -> falls
        self.first_t = {}
        self.last_t = {}
        self.has_rec = False
        self.ended = None
        opener = gzip.open if path.endswith('.gz') else open
        with opener(path, 'rt', encoding='utf-8') as f:
            try:
                for line in f:
                    line = line.strip()
                    if not line:
                        continue
                    try:
                        e = json.loads(line)
                    except ValueError:
                        continue      # a line cut by a closed window
                    self.read(e)
            except (EOFError, OSError):
                pass                  # a gzip file cut short: keep what was read

    def read(self, e):
        ev = e.get('ev')
        if ev == 'match_start':
            self.seed = e.get('seed')
        elif ev == 'seat_info' and e.get('human'):
            self.humans.add(e.get('bot'))
        elif ev == 'rec_info':
            self.hz = float(e.get('hz') or 0)
            self.seats = e.get('seats') or []
            self.humans |= set(e.get('humans') or [])
        elif ev == 'beat_name':
            self.beats[e['id']] = e['name']
        elif ev == 'rec' and self.seats:
            self.has_rec = True
            dt = 1.0 / self.hz if self.hz > 0 else 0.0
            t = e.get('t', 0.0)
            for seat, row in zip(self.seats, e.get('p') or []):
                if row is None:
                    continue
                self.samples[seat] += 1
                self.first_t.setdefault(seat, t)
                self.last_t[seat] = t
                pr = row[12] or []
                acc = self.presses[seat]
                for i, n in enumerate(pr[:len(PRESSES)]):
                    acc[i] += n
                beat = row[17]
                if beat is not None and beat >= 0:
                    self.in_beat[seat][self.beats.get(beat, f'#{beat}')] += dt
        elif ev == 'fall':
            sec, beat = e.get('section'), e.get('beat')
            name = f'{sec} / {beat}' if sec else '?'
            self.falls[e.get('bot')][name] += 1
        elif ev in ('match_end', 'quit'):
            self.ended = ev


def median(xs):
    return statistics.median(xs) if xs else None


def fmt(x, d=1):
    return '-' if x is None else f'{x:.{d}f}'


def history(pattern):
    """The game's per-beat CSVs: per match, seconds in each beat (enter to exit, summed) and falls."""
    secs = collections.defaultdict(list)
    falls = collections.defaultdict(list)
    files = sorted(glob.glob(pattern))
    for path in files:
        try:
            with open(path, encoding='utf-8-sig', newline='') as f:
                rows = list(csv.DictReader(f))
        except (OSError, UnicodeDecodeError):
            continue
        s = collections.Counter()
        n = collections.Counter()
        opened = {}
        for r in rows:
            beat, event = r.get('beat'), (r.get('event') or '')
            try:
                t = float(r.get('seconds') or 0)
            except ValueError:
                continue
            if event == 'enter':
                opened[beat] = t
            elif event == 'exit' and beat in opened:
                s[beat] += t - opened.pop(beat)
            elif event == 'fall':
                n[beat] += 1
        for beat in set(s) | set(n):
            secs[beat].append(s[beat])
            falls[beat].append(n[beat])
    return len(files), secs, falls


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('paths', nargs='+')
    ap.add_argument('--history', default='')
    ap.add_argument('--section', default='')
    ap.add_argument('--out', default='')
    a = ap.parse_args()

    matches = [m for m in (Match(p) for p in files_of(a.paths)) if m.has_rec]
    if not matches:
        print('no record lines (rec) in', a.paths)
        return 1
    out = []
    say = out.append
    say(f'# Play record report: {len(matches)} match(es) with a record')
    say('')
    for m in matches:
        say(f'- {os.path.basename(m.path)}: seed {m.seed}, {m.hz:g} Hz, people {sorted(m.humans) or "none"}, '
            f'ended by {m.ended or "nothing (file cut)"}')
    say('')

    groups = {'person': [], 'bots': []}   # (match, seat)
    for m in matches:
        for seat in m.seats:
            groups['person' if seat in m.humans else 'bots'].append((m, seat))

    say('## Samples, seconds, presses a minute')
    say('')
    say('| who | pawn-matches | samples | seconds covered | samples a second | ' + ' | '.join(PRESSES) + ' |')
    say('|---|---|---|---|---|' + '---|' * len(PRESSES))
    for who, items in groups.items():
        if not items:
            continue
        n = sum(m.samples[s] for m, s in items)
        secs = sum(m.last_t.get(s, 0) - m.first_t.get(s, 0) + (1.0 / m.hz if m.hz else 0) for m, s in items if m.samples[s])
        tot = [0] * len(PRESSES)
        for m, s in items:
            for i, v in enumerate(m.presses[s]):
                tot[i] += v
        per_min = [v / (secs / 60.0) if secs > 0 else 0 for v in tot]
        say(f'| {who} | {len(items)} | {n} | {secs:.1f} | {n / secs if secs else 0:.1f} | ' +
            ' | '.join(f'{x:.1f}' for x in per_min) + ' |')
    say('')

    beats = []
    for m in matches:
        for b in m.beats.values():
            if b not in beats and b.startswith(a.section):
                beats.append(b)
    hist_n, hist_s, hist_f = history(a.history) if a.history else (0, {}, {})
    say('## Time and falls by beat (median seconds a pawn-match; falls a pawn-match, mean)')
    say('')
    head = '| beat | person s | person falls | bots s | bots falls |'
    line = '|---|---|---|---|---|'
    if a.history:
        head += f' history s ({hist_n} files) | history falls | history n |'
        line += '---|---|---|'
    say(head)
    say(line)
    for b in beats:
        cells = [b]
        for who in ('person', 'bots'):
            items = groups[who]
            s = [m.in_beat[seat][b] for m, seat in items if m.in_beat[seat][b] > 0]
            f = [m.falls[seat][b] for m, seat in items]
            cells += [fmt(median(s)), fmt(sum(f) / len(f), 2) if f else '-']
        if a.history:
            hs = hist_s.get(b, [])
            hf = hist_f.get(b, [])
            cells += [fmt(median(hs)), fmt(sum(hf) / len(hf), 2) if hf else '-', str(len(hs))]
        say('| ' + ' | '.join(cells) + ' |')
    say('')
    text = '\n'.join(out)
    if a.out:
        with open(a.out, 'w', encoding='utf-8') as f:
            f.write(text + '\n')
    sys.stdout.buffer.write((text + '\n').encode('utf-8'))
    return 0


if __name__ == '__main__':
    sys.exit(main())

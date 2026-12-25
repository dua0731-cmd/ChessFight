# Writes the finished temporary sounds of both maps: of every sound the piece a person picked, or else the first by the numbers.
#   python -I finish.py <this folder> <takes folder> <picked folder> <out folder> [--picks picks.json] [--only a,b]
# <picked folder> is pick.py's (its report.json says where each piece lies in the raw takes); picks.json is the page's {sound: n},
# 0 = none of them, draw again. Writes <out>/<map>/<name>.wav, or <name>1.wav, <name>2.wav ... for a sound that wants several takes,
# exactly as long and as loud as the maps' lists say, and <out>/<map>/_loudness.md for whoever evens out the game's sounds.
import argparse, json, os, sys
import numpy as np, soundfile


def pieces_of(best, rest, n, want):
    """The picked piece and, if several are wanted, its closest relatives: same raw take first, then same prompt."""
    first = best[n - 1]
    letter = lambda r: r['take'].rsplit('_', 1)[1][0]
    others = [r for r in best + rest if r is not first]
    others.sort(key=lambda r: (r['take'] != first['take'], letter(r) != letter(first), r['score']))
    return ([first] + others)[:want]


def main():
    a = argparse.ArgumentParser()
    a.add_argument('here'); a.add_argument('takes'); a.add_argument('picked'); a.add_argument('out')
    a.add_argument('--picks', default=''); a.add_argument('--only', default='')
    o = a.parse_args()
    sys.path.insert(0, o.here)
    import cut
    from pick import write_wav
    load = lambda p: json.load(open(p, encoding='utf-8'))
    sounds, report, picks = load(os.path.join(o.here, 'sounds.json'))['sounds'], load(os.path.join(o.picked, 'report.json')), load(o.picks) if o.picks else {}
    only, rows, again, never = [n for n in o.only.split(',') if n], {}, [], []
    for s in sounds:
        name = s['name']
        if only and name not in only: continue
        n = picks.get(name)
        if n == 0: again.append(name)
        if name not in report: never.append(name)
        if n == 0 or name not in report: continue
        found = pieces_of(report[name]['best'], report[name]['rest'], n or 1, s['takes'])
        folder = os.path.join(o.out, s['map'])
        os.makedirs(folder, exist_ok=True)
        for k, r in enumerate(found, 1):
            x, sr = soundfile.read(os.path.join(o.takes, r['take'] + '.flac'))
            x = cut.clean(x, sr)
            c = min(cut.candidates(x, sr, s), key=lambda c: abs(c['start'] - r['start']))
            y = cut.piece(x, sr, s, c)
            file = f"{name}{k if s['takes'] > 1 else ''}.wav"
            write_wav(os.path.join(folder, file), y, sr)
            peak, now = float(cut.db(np.abs(y).max())), float(cut.db(np.sqrt((y * y).mean()))) if s['loop'] else cut.loudest(y, sr)
            rows.setdefault(s['map'], []).append((file, len(y) / sr, s, peak, now, r['take'], c['start'], bool(n)))
        if len(found) < s['takes']: print(f"{name}: only {len(found)} of {s['takes']} takes found")
    for m, files in rows.items():
        with open(os.path.join(o.out, m, '_loudness.md'), 'w', encoding='utf-8', newline='\n') as f:
            f.write('# 임시 소리의 크기\n\n크기는 두 맵의 목록(`level_db`)대로 맞춰 두었다. 한 번 나는 소리는 가장 큰 0.1초, 반복음은 전체의 크기다. '
                    '팀 기준(한 번 나는 소리는 봉우리 -1 dB, 반복음은 전체 -20 dB)으로 바꾸려면 마지막 칸만큼 키우면 된다.\n\n'
                    '| 파일 | 길이 | 반복 | 크기 | 목록 | 봉우리 | 팀 기준까지 |\n|---|---|---|---|---|---|---|\n')
            for file, long, s, peak, now, take, start, by_ear in files:
                f.write(f"| `{file}` | {long:.2f}초 | {'예' if s['loop'] else ''} | {now:.1f} dB | {s['level_db']} dB | {peak:.1f} dB | +{(-20 - now) if s['loop'] else (-1 - peak):.1f} dB |\n")
        with open(os.path.join(o.out, m, '_from.json'), 'w', encoding='utf-8') as f:
            json.dump({file: dict(take=take, start=round(start, 4), by_ear=by_ear) for file, _, _, _, _, take, start, by_ear in files}, f, indent=0)
        print(f'{m}: {len(files)} files')
    if again: print('draw again:', ', '.join(again))
    if never: print('not drawn yet:', ', '.join(never))


if __name__ == '__main__': main()

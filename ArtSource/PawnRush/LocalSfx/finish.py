# Writes the finished temporary sounds of both maps: of every sound the piece a person picked, or else the report's own choice
# (`use`, or simply the first).
#   python -I finish.py <this folder> <takes folder> <picked folder> <out folder> [--picks picks.json] [--only a,b]
# <picked folder> is pick.py's (its report.json says where each piece lies in the raw takes); picks.json is the page's {sound: n},
# 0 = none of them, draw again. Writes <out>/<map>/<name>.wav, or <name>1.wav, <name>2.wav ... for a sound that wants several takes,
# exactly as long as the maps' lists say and as loud as the team's files are (cut.py, filed), and <out>/<map>/_loudness.md with what
# the game has to multiply each by to play it as loud as the lists want.
import argparse, json, os, sys
import numpy as np, soundfile


def pieces_of(best, rest, n, want):
    """The picked piece and, if several are wanted, good ones that sound like it: from the same raw take or at least the same prompt."""
    first = best[n - 1]
    letter = lambda r: r['take'].rsplit('_', 1)[1][0]
    others = [r for r in best + rest if r is not first]
    others.sort(key=lambda r: r['score'] + 4 * (r['take'] != first['take']) + 4 * (letter(r) != letter(first)))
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
        found = pieces_of(report[name]['best'], report[name]['rest'], n or report[name].get('use', 1), s['takes'])
        folder = os.path.join(o.out, s['map'])
        os.makedirs(folder, exist_ok=True)
        for k, r in enumerate(found, 1):
            x, sr = soundfile.read(os.path.join(o.takes, r['take'] + '.flac'))
            x = cut.ready(x, sr, s)
            c = min(cut.candidates(x, sr, s), key=lambda c: abs(c['start'] - r['start']))
            y = cut.filed(cut.piece(x, sr, s, c, level=False), sr, s)
            file = f"{name}{k if s['takes'] > 1 else ''}.wav"
            write_wav(os.path.join(folder, file), y, sr)
            rows.setdefault(s['map'], []).append((file, len(y) / sr, s, float(cut.db(np.abs(y).max())), cut.volume(y, sr, s), r['take'], c['start'], bool(n)))
        if len(found) < s['takes']: print(f"{name}: only {len(found)} of {s['takes']} takes found")
    for m, files in rows.items():
        with open(os.path.join(o.out, m, '_loudness.md'), 'w', encoding='utf-8', newline='\n') as f:
            f.write(f'# 임시 소리의 크기\n\n파일은 팀 기준으로 크게 두었다: 한 번 나는 소리는 봉우리 -1 dB, 반복음은 전체 -20 dB. 게임은 파일을 줄일 수만 있고 키우지 못하기 때문이다. '
                    f'마지막 칸은 목록의 크기(`level_db`)로 들리게 하려면 게임에서 곱할 값이다(효과음 설정 {cut.EFFECTS}, 반복음은 전체, 나머지는 가장 큰 0.4초로 잼). '
                    '1이 넘으면 파일이 그만큼 작아서 다 틀어도 목록보다 조금 작게 들린다.\n\n'
                    '| 파일 | 길이 | 반복 | 봉우리 | 목록의 크기 | 곱할 값 |\n|---|---|---|---|---|---|\n')
            for file, long, s, peak, volume, take, start, by_ear in files:
                f.write(f"| `{file}` | {long:.2f}초 | {'예' if s['loop'] else ''} | {peak:.1f} dB | {s['level_db']} dB | {volume:.2f} |\n")
        with open(os.path.join(o.out, m, '_from.json'), 'w', encoding='utf-8') as f:
            json.dump({file: dict(take=take, start=round(start, 4), by_ear=by_ear) for file, _, _, _, _, take, start, by_ear in files}, f, indent=0)
        print(f'{m}: {len(files)} files')
    if again: print('draw again:', ', '.join(again))
    if never: print('not drawn yet:', ', '.join(never))


if __name__ == '__main__': main()

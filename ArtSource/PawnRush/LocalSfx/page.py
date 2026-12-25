# Builds the page where the sounds are heard device by device and changed: page.html filled in, with its sounds and pictures beside it.
#   python -I page.py <this folder> <picked folder> <out folder> [--now <folder of the game's present sounds>] [--pictures <folder>] [--only a,b]
# devices.json says which sounds belong to which device; a device's picture is that of the first of its sounds that has one.
# <picked folder> is pick.py's (its WAVs and report.json). The page belongs on a private artifact: wardrobe pictures and unpicked
# takes do not go into this public repository. Sounds are made equally loud here so that they can be compared; the game's own
# loudness is in sounds.json (level_db).
import argparse, json, os, shutil, wave
import numpy as np, soundfile
from scipy.signal import resample_poly

SHOT, LOOP, TOP = -13.0, -23.0, 10 ** (-1 / 20)      # dBFS: loudest 100 ms of a one-shot, RMS of a loop, highest peak
MAPS = [('rampart', '룩 성벽길'), ('wardrobe', '옷방')]


def level(y, sr, loop):
    if loop: g = 10 ** (LOOP / 20) / max(np.sqrt((y * y).mean()), 1e-9)
    else:
        n = min(len(y), int(sr * .1))
        c = np.concatenate([[0.0], np.cumsum(y * y)])
        g = 10 ** (SHOT / 20) / max(np.sqrt((c[n:] - c[:-n]).max() / n), 1e-9)
    y = y * g
    return y * min(1.0, TOP / max(np.abs(y).max(), 1e-9))


def peaks(y, n=240):
    e = np.linspace(0, len(y), n + 1).astype(int)
    v = np.array([np.abs(y[a:max(b, a + 1)]).max() for a, b in zip(e, e[1:])])
    return [int(round(100 * p)) for p in v / max(v.max(), 1e-9)]


def main():
    a = argparse.ArgumentParser()
    a.add_argument('here'); a.add_argument('picked'); a.add_argument('out')
    a.add_argument('--now'); a.add_argument('--pictures'); a.add_argument('--only', default='')
    o = a.parse_args()
    with open(os.path.join(o.here, 'sounds.json'), encoding='utf-8') as f: table = json.load(f)
    with open(os.path.join(o.here, 'titles.json'), encoding='utf-8') as f: titles = json.load(f)        # name: title, when, present sound
    with open(os.path.join(o.picked, 'report.json'), encoding='utf-8') as f: report = json.load(f)
    with open(os.path.join(o.here, 'devices.json'), encoding='utf-8') as f: devices = json.load(f)
    only = [n for n in o.only.split(',') if n]
    sounds = {s['name']: s for s in table['sounds']}
    for d in ('s', 'p'): os.makedirs(os.path.join(o.out, d), exist_ok=True)

    def clip(path, name, n, loop):
        y, sr = soundfile.read(path)
        if y.ndim > 1: y = y.mean(1)
        if sr != 48000: y = resample_poly(y, 48000, sr)
        y = level(y, 48000, loop)
        file = f's/{name}.wav'
        with wave.open(os.path.join(o.out, file), 'wb') as w:
            w.setnchannels(1); w.setsampwidth(2); w.setframerate(48000)
            w.writeframes((y * 32767).round().astype('<i2').tobytes())
        return dict(n=n, file=file, peaks=peaks(y))

    def card(name):
        loop, (label, when, now) = sounds[name]['loop'], (titles[name] + [None])[:3]
        clips = [clip(os.path.join(o.picked, r['file']), f'{name}_{i}', i, loop) for i, r in enumerate(report[name]['best'], 1)]
        if o.now and now: clips.append(clip(os.path.join(o.now, now + '.wav'), 'now_' + now, 0, loop))
        return dict(name=name, title=label, when=when, loop=loop, use=report[name].get('use', 1), clips=clips)

    maps = []
    for key, title in MAPS:
        shown = []
        for device, names in devices[key]:
            names = [n for n in names if n in report and (not only or n in only)]
            if not names: continue
            shown.append(dict(title=device, sounds=[card(n) for n in names]))
            pictures = [p for p in (os.path.join(o.pictures or '', n + '.jpg') for n in names) if os.path.exists(p)]
            if pictures:
                shown[-1]['picture'] = f'p/{os.path.basename(pictures[0])}'
                shutil.copyfile(pictures[0], os.path.join(o.out, shown[-1]['picture']))
        if shown: maps.append(dict(id=key, title=title, devices=shown))
    with open(os.path.join(o.here, 'page.html'), encoding='utf-8') as f: page = f.read()
    data = json.dumps(maps, ensure_ascii=False, separators=(',', ':')).replace('<', '\\u003c')
    with open(os.path.join(o.out, 'index.html'), 'w', encoding='utf-8') as f: f.write(page.replace('/*DATA*/', data))
    every = [s for m in maps for d in m['devices'] for s in d['sounds']]
    print(sum(len(m['devices']) for m in maps), 'devices,', len(every), 'sounds,', sum(len(s['clips']) for s in every), 'clips')


if __name__ == '__main__': main()

# Lays pieces of raw takes over each other, for a sound that is two things at once (a thump and a ring, a creak and a rush of
# air): the model draws each of them well but seldom both. It only cuts, fades and adds what was drawn. Runs anywhere.
#   python -I mix.py <this folder> <takes folder> [sound,sound]
# Every entry of a sound's `mixes` in sounds.json becomes one more take, <sound>_m1.flac, _m2 ..., which pick.py treats like any
# other. {"seconds": 5, "parts": [...]}, a part: {"take": "RwRingFace_a2", "starts": [0.55, 2.52], "long": 0.7, "at": 0.1, "every": 0.75,
# "db": -6, "fade": [0.05, 0.3], "band": [250, 8000]} = its pieces, each `long` seconds from one of `starts` on, lie from `at` on, one
# every `every` seconds; each is as loud to the ear as every other one of the mix, plus `db`; `fade`: seconds in and out; `band`: only
# what lies between two frequencies (Hz). `at` and `db` may also be lists, one number for each piece.
import json, os, sys
import numpy as np, soundfile


def between(x, sr, low, high):
    """x with what lies under `low` and over `high` Hz falling off by 12 dB an octave."""
    n = len(x) + sr // 4
    f = np.maximum(np.fft.rfftfreq(n, 1 / sr), 1e-3)
    return np.fft.irfft(np.fft.rfft(x, n) / np.sqrt((1 + (low / f) ** 4) * (1 + (f / high) ** 4)), n)[:len(x)]


def mixed(mix, take, cut):
    """One mix as samples; take(name) -> a whole take, cleaned."""
    sr = cut.RATE
    out = np.zeros(int(mix['seconds'] * sr))
    for p in mix['parts']:
        x = take(p['take'])
        if 'band' in p: x = between(x, sr, *p['band'])
        rise, fall = (max(1, int(s * sr)) for s in p.get('fade', (.003, .05)))
        each = lambda v, k: v[k] if isinstance(v, list) else v
        for k, start in enumerate(p['starts']):
            y = x[int(start * sr):int((start + p['long']) * sr)].copy()
            y *= 10 ** ((each(p.get('db', 0), k) - 20 - cut.loudest(cut.aloud(y, sr), sr)) / 20)
            y[:rise] *= np.sin(np.linspace(0, np.pi / 2, rise))
            y[-fall:] *= np.cos(np.linspace(0, np.pi / 2, fall))
            at = int((each(p.get('at', 0), k) + k * p.get('every', 0)) * sr)
            y = y[:max(0, len(out) - at)]
            out[at:at + len(y)] += y
    return out * .7 / max(np.abs(out).max(), 1e-9)


def main():
    here, takes, *only = sys.argv[1:]
    sys.path.insert(0, here)
    import cut
    with open(os.path.join(here, 'sounds.json'), encoding='utf-8') as f: sounds = json.load(f)['sounds']
    known = {}

    def take(name):
        if name not in known: known[name] = cut.highpass(cut.clean(*soundfile.read(os.path.join(takes, name + '.flac'))), cut.RATE)
        return known[name]

    for s in sounds:
        if only and s['name'] not in only[0].split(','): continue
        for n, mix in enumerate(s.get('mixes', []), 1):
            soundfile.write(os.path.join(takes, f"{s['name']}_m{n}.flac"), mixed(mix, take, cut), cut.RATE, subtype='PCM_24')
            print(f"{s['name']}_m{n}: " + ', '.join(p['take'] for p in mix['parts']))


if __name__ == '__main__': main()

# Finds the usable pieces in a raw take and cuts them to a game sound's length. numpy only, no files: match_clap.py on
# the PC and pick.py must see exactly the same pieces. See README.md.
#   candidates(x, sr, sound) -> [dict(start, end, <numbers>)], best numbers first; piece(x, sr, sound, c) -> the finished sound
# A sound's shape says what a good piece is: hit (one blow that dies away), act (a movement that fills its time), rise (grows to
# its end), swell (comes and goes), loop (steady, closes on itself).
import numpy as np

HOP = .0025                 # s between two points of the loudness curve
FADE = {'hit': .35, 'act': .10, 'rise': .04, 'swell': .25}      # share of the piece that fades out at its end


def db(v): return 20 * np.log10(np.maximum(v, 1e-7))


def curve(x, sr, win=.01):
    """Loudness in dB every HOP seconds, over windows of `win` seconds centred there."""
    n, h = max(1, int(sr * win)), int(sr * HOP)
    c = np.concatenate([[0.0], np.cumsum(np.concatenate([np.zeros(n // 2), x, np.zeros(n)]) ** 2)])
    i = np.arange(0, len(x), h)
    return db(np.sqrt((c[i + n] - c[i]) / n))


def loudest(x, sr, win=.1):
    """The level (dBFS) of the loudest `win` seconds, the two lists' measure of a one-shot."""
    n = min(len(x), int(sr * win))
    c = np.concatenate([[0.0], np.cumsum(x * x)])
    return float(db(np.sqrt((c[n:] - c[:-n]).max() / n)))


def highpass(x, sr, hz=35.0):
    """Takes away the inaudible rumble under `hz` (and any constant offset), which only eats headroom."""
    n = 1 << int(np.ceil(np.log2(len(x) + sr // 4)))
    f = np.fft.rfftfreq(n, 1 / sr)
    return np.fft.irfft(np.fft.rfft(x, n) * (1 / np.sqrt(1 + (hz / np.maximum(f, 1e-3)) ** 6)), n)[:len(x)]


def onsets(e, top, floor):
    """Where a sound starts: the loudness jumps by 9 dB within 20 ms to within 20 dB of the take's loudest point."""
    k = int(.02 / HOP)
    before = np.array([e[max(0, i - k):i].min() if i else -140.0 for i in range(len(e))])
    ahead = np.array([e[i:i + k].max() for i in range(len(e))])
    jump = ahead - before
    ok = (jump > 9) & (ahead > max(top - 20, floor + 9))
    found, i = [], 0
    while i < len(e):
        if ok[i]:
            j = i
            while j < len(e) and ok[j]: j += 1
            # the first point of this stretch that has left the quiet before it
            rise = next((q for q in range(i, j) if e[q] > before[i] + 6), i)
            if not found or rise - found[-1] > int(.06 / HOP): found.append(rise)
            i = j
        else: i += 1
    return found


def one_shots(x, sr, sound):
    shape, want = sound['shape'], sound['seconds']
    e = curve(x, sr)
    top, floor = float(e.max()), float(np.percentile(e, 10))
    if top < -50: return []
    n, starts = int(want / HOP), onsets(e, top, floor)
    if shape in ('act', 'rise', 'swell'):
        # a movement may begin softly, or run on: also try a grid of starts, never deeper than 30 dB under the top
        starts = sorted(set(starts) | {i for i in range(0, max(1, len(e) - n // 2), max(1, int(.1 / HOP))) if e[i] > top - 30})
    found = []
    for s in starts:
        w = e[s:s + n]
        if len(w) < .7 * n: continue
        peak, at = float(w.max()), int(np.argmax(w))
        if peak < top - 16: continue
        before = float(e[max(0, s - int(.06 / HOP)):max(1, s - 1)].max()) if s > 2 else -140.0
        third = max(1, len(w) // 3)
        parts = [float(db(np.sqrt((10 ** (w[i * third:(i + 1) * third] / 10)).mean()))) for i in range(3)]
        c = dict(start=s * HOP, late=at * HOP, before=before - peak, end_level=float(w[-max(1, int(.02 / HOP)):].mean()) - peak,
                 filled=float((w > peak - 26).mean()), starts_at=float(w[:max(1, int(.03 / HOP))].max()) - peak,
                 slope=parts[2] - parts[0], middle=parts[1] - max(parts[0], parts[2]), level=peak,
                 blows=sum(1 for o in starts if shape == 'hit' and s + int(.12 / HOP) < o < s + n and e[o:o + 8].max() > peak - 10))
        p = 0.0
        p += .5 * max(0.0, c['before'] + 22)                          # it starts in the tail of the sound before it
        p += .15 * (top - peak)
        if shape == 'hit':
            p += 60 * max(0.0, c['late'] - .05) + 4 * c['blows'] + .3 * max(0.0, c['end_level'] + 24)
        elif shape == 'act':
            p += 14 * max(0.0, .75 - c['filled']) + .5 * max(0.0, -c['starts_at'] - 12) + .1 * max(0.0, c['end_level'] + 14)
        elif shape == 'rise':
            p += .8 * max(0.0, 6 - c['slope']) + 10 * max(0.0, .6 - c['filled']) + 8 * max(0.0, .5 - c['late'] / want)
        elif shape == 'swell':
            p += .8 * max(0.0, 5 - c['middle']) + 14 * abs(c['late'] / want - .5) + .3 * max(0.0, c['end_level'] + 14)
        c['penalty'] = round(p, 3)
        found.append(c)
    # overlapping pieces: keep the better one
    kept = []
    for c in sorted(found, key=lambda c: c['penalty']):
        if all(abs(c['start'] - k['start']) > .5 * want for k in kept): kept.append(c)
    for c in kept: c['end'] = c['start'] + want
    return kept


def seam(want): return min(1.0, max(.15, want * .12))


def loops(x, sr, sound):
    want = sound['seconds']
    e = curve(x, sr, .05)
    long = curve(x, sr, .4)
    need = want + seam(want)
    top = float(np.percentile(long, 95))
    if top < -65: return []
    found = []
    last = len(x) / sr - need - .3
    for start in np.arange(.4, max(.41, last), .25):
        a, b = int(start / HOP), int((start + need) / HOP)
        w, l = e[a:b], long[a:b]
        if len(w) < .98 * (b - a): continue
        c = dict(start=round(float(start), 4), end=round(float(start + want), 4), spread=float(np.std(l)), jump=float(abs(l[:40].mean() - l[-40:].mean())),
                 dip=float(np.median(l) - l.min()), burst=float(w.max() - np.median(w)), level=float(np.median(l)))
        c['penalty'] = round(1.2 * c['spread'] + .5 * c['jump'] + .25 * max(0, c['dip'] - 4) + .12 * max(0, c['burst'] - 10) + .1 * (top - c['level']), 3)
        found.append(c)
    kept = []
    for c in sorted(found, key=lambda c: c['penalty']):
        if all(abs(c['start'] - k['start']) > .5 * want for k in kept): kept.append(c)
    return kept


def candidates(x, sr, sound):
    x = highpass(np.asarray(x, float), sr)
    return loops(x, sr, sound) if sound['loop'] else one_shots(x, sr, sound)


def begins(x, sr, c, n):
    """The sample to cut at: 2 ms before the piece first comes within 30 dB of its own peak, so that it is heard at once."""
    i = max(0, int((c['start'] - .012) * sr))
    w = np.abs(x[i:i + n])
    near = w[:int(.08 * sr)] > w.max() * 10 ** (-30 / 20)
    return max(0, i + (int(np.argmax(near)) if near.any() else int(.012 * sr)) - int(.002 * sr))


def piece(x, sr, sound, c, level=True):
    """The finished sound: cut, faded (or its two ends blended into a loop) and, with `level`, at the list's loudness."""
    x = highpass(np.asarray(x, float), sr)
    want, n = sound['seconds'], int(round(sound['seconds'] * sr))
    if sound['loop']:
        k = int(seam(want) * sr)
        i = int(c['start'] * sr)
        y = x[i:i + n + k].copy()
        t = np.linspace(0, np.pi / 2, k)
        # the end runs on into what followed it in the take, while the beginning comes up: no seam to hear
        y[:k] = y[:k] * np.sin(t) + y[n:n + k] * np.cos(t)
        y = y[:n]
        now = float(db(np.sqrt((y * y).mean())))
    else:
        i = begins(x, sr, c, n)
        y = x[i:i + n].copy()
        y = np.pad(y, (0, n - len(y)))
        a, b = min(n, int(.002 * sr)), max(int(.012 * sr), int(FADE[sound['shape']] * n))
        y[:a] *= np.linspace(0, 1, a)
        y[-b:] *= np.cos(np.linspace(0, np.pi / 2, b)) ** (1 if sound['shape'] != 'hit' else .7)
        now = loudest(y, sr)
    if not level: return y
    y = y * 10 ** ((sound['level_db'] - now) / 20)
    return y * min(1.0, 10 ** (-1 / 20) / max(np.abs(y).max(), 1e-9))

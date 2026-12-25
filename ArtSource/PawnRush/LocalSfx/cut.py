# Cleans a raw take, finds the usable pieces in it and cuts them to a game sound's length. numpy only, no files: match_clap.py
# on the PC and pick.py must see the same pieces. See README.md.
#   x = ready(x, sr, sound), once for a whole take, before anything else (match_clap.py: clean is enough to find the same pieces)
#   candidates(x, sr, sound) -> [dict(start, end, <numbers>)], best numbers first; piece(x, sr, sound, c) -> the finished sound;
#   filed(piece(x, sr, sound, c, level=False), sr, sound) -> the same as loud as a file of the game should be
# A sound's shape says what a good piece is: hit (one blow that dies away), act (a movement that fills its time), rise (grows to
# its end), swell (comes and goes), loop (steady, closes on itself).
import numpy as np

RATE = 48000                # the model's; clean() counts on it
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


def aloud(y, sr):
    """y as the ear weighs it (the A curve): what lies under 200 Hz counts for little, and on small speakers for nothing."""
    n = len(y) + sr // 4
    q = np.fft.rfftfreq(n, 1 / sr) ** 2
    g = 1.259 * 12194 ** 2 * q * q / ((q + 20.6 ** 2) * np.sqrt((q + 107.7 ** 2) * (q + 737.9 ** 2)) * (q + 12194 ** 2))
    return np.fft.irfft(np.fft.rfft(y, n) * g, n)[:len(y)]


def dull(y, sr, loop):
    """By how many dB a sound is quieter to the ear than by the level that the game goes by (see volume)."""
    level = (lambda v: float(db(np.sqrt((v * v).mean())))) if loop else (lambda v: loudest(v, sr, .4))
    return level(y) - level(aloud(y, sr))


def lows(x, sr, less):
    """x with what lies under about 150 Hz turned down by `less` dB."""
    if not less: return x
    n = len(x) + sr
    return np.fft.irfft(np.fft.rfft(x, n) * 10 ** (-less / 20 / (1 + (np.fft.rfftfreq(n, 1 / sr) / 150) ** 3)), n)[:len(x)]


def highpass(x, sr, hz=35.0):
    """Takes away the inaudible rumble under `hz` (and any constant offset), which only eats headroom."""
    n = 1 << int(np.ceil(np.log2(len(x) + sr // 4)))
    f = np.fft.rfftfreq(n, 1 / sr)
    return np.fft.irfft(np.fft.rfft(x, n) * (1 / np.sqrt(1 + (hz / np.maximum(f, 1e-3)) ** 6)), n)[:len(x)]


def shaped(x, n, gains):
    """x with each of its short spectra (Hann windows of n samples, a quarter apart) multiplied by gains(spectra)."""
    hop, w = n // 4, np.hanning(n + 1)[:-1]
    y = np.concatenate([np.zeros(n), x, np.zeros(2 * n)])
    S = np.fft.rfft(y[np.arange(n)[None] + hop * np.arange((len(y) - n) // hop + 1)[:, None]] * w)
    z = np.fft.irfft(S * gains(S), n) * w / 1.5
    out = np.zeros(len(y) + n)
    for k in range(4):
        part = z[k::4].ravel()
        out[k * hop:k * hop + len(part)] += part
    return out[n:n + len(x)]


def spread(v, k, axis=0):
    """Running mean over 2k+1 neighbours."""
    v = np.moveaxis(v, axis, 0)
    c = np.cumsum(np.concatenate([np.zeros((1,) + v.shape[1:], v.dtype), v[:1].repeat(k, 0), v, v[-1:].repeat(k, 0)]), 0)
    return np.moveaxis((c[2 * k + 1:] - c[:-2 * k - 1]) / (2 * k + 1), 0, axis)


def whine(S):
    """Gains that take the decoder's own whine down to the noise around it: thin lines that stand on the multiples of 50 Hz (its
    frame rate) with a phase that does not move. A ringing metal or glass is not on that grid to the hertz and stays."""
    c = np.arange(3000 // 50, (S.shape[1] - 12) // 4) * 4       # windows of 80 ms: 12.5 Hz a bin, so every 50 Hz is a bin of its own
    line, P = spread(np.abs(S[:, c]) ** 2, 4), np.abs(S) ** 2
    still = np.abs(spread(S[:, c], 4)) ** 2 > .5 * line
    around = spread(sum(P[:, c + d] for d in (-6, -2, 2, 6)) / 4, 4)
    g, G = np.where(still & (line > 2.5 * around), np.sqrt(around / np.maximum(line, 1e-20)), 1.0), np.ones(S.shape)
    for d in (-1, 0, 1): G[:, c + d] = g
    return G


def edge(S):
    """Gains against the hiss that the decoder piles up near the top of metal sounds: a band 1-2 kHz wide somewhere over 10 kHz, up
    to 25 dB louder than all the rest. A take that has one is held over 10 kHz to the level of 6-9.5 kHz, falling off to the top."""
    P = spread(np.abs(S) ** 2, 2)                               # windows of 20 ms: 50 Hz a bin
    ref, bands = P[:, 120:190].mean(1), db(P[:, 160:360].mean(0).reshape(10, 20).mean(1)) / 2      # 8, 9 ... 17 kHz, over the whole take
    if max(bands[k] - min(db(ref.mean()) / 2, bands[:k].min()) for k in range(2, 10)) < 12: return np.ones(S.shape)
    f = np.arange(S.shape[1]) * 50.0
    cap = ref[:, None] * 10 ** ((3 - 2.25 * (f - 10000) / 1000) / 10)
    return np.where(f > 10000, np.sqrt(np.minimum(1.0, cap / np.maximum(spread(P, 3, 1), 1e-20))), 1.0)


def clean(x, sr):
    """A whole raw take without what the model's decoder adds to it."""
    if sr != RATE: raise ValueError(f'{sr} Hz')
    return shaped(shaped(np.asarray(x, float), 3840, whine), 960, edge)


def humless(x, sr):
    """A wind or a room's air without a thin tone that stands in it from beginning to end: the model now and then hums one."""
    w, starts = np.hanning(sr + 1)[:-1], range(0, len(x) - sr, sr // 2)                             # windows of 1 s: 1 Hz a bin
    P = db(np.median([np.abs(np.fft.rfft(x[i:i + sr] * w))[:8100] for i in starts], 0))
    over = P - np.median(np.lib.stride_tricks.sliding_window_view(np.pad(P, 40, mode='edge'), 81), -1)
    X, f = np.fft.rfft(x), np.fft.rfftfreq(len(x), 1 / sr)
    for i in range(80, 8000):
        if (i % 50 or i < 3000) and over[i] > 14 and over[i] == over[i - 6:i + 7].max():               # from 3 kHz on clean() has seen to the 50 Hz grid
            near = np.flatnonzero(np.abs(f - i) < 1.5)
            X *= 1 - .98 * np.exp(-((f - f[near[np.argmax(np.abs(X[near]))]]) / 3) ** 2)
    return np.fft.irfft(X, len(x))


def ready(x, sr, sound):
    """A whole raw take as the pieces are cut from it."""
    x = clean(x, sr)
    return humless(x, sr) if sound.get('air') else x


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


def faint(level):
    """A take that is almost silent holds more of the model's own noise than of the sound."""
    return .4 * max(0.0, -45 - level)


def swells(w):
    """How often the loudness (over 0.2 s, so that the flutter of a noise does not count) comes and goes: stretches within 12 dB of
    its peak with more than 0.1 s between them."""
    slow = db(spread(10 ** (w / 10), int(.1 / HOP))) / 2
    return 1 + int((np.diff(np.flatnonzero(slow > slow.max() - 12)) > .1 / HOP).sum())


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
        p = faint(peak)
        p += .5 * max(0.0, c['before'] + 22)                          # it starts in the tail of the sound before it
        p += .15 * (top - peak)
        if shape == 'hit':
            p += 60 * max(0.0, c['late'] - .05) + 4 * c['blows'] + .3 * max(0.0, c['end_level'] + 24)
        elif shape == 'act':
            p += 14 * max(0.0, .75 - c['filled']) + .5 * max(0.0, -c['starts_at'] - 12) + .1 * max(0.0, c['end_level'] + 14)
        elif shape == 'rise':
            p += .8 * max(0.0, 6 - c['slope']) + 10 * max(0.0, .6 - c['filled']) + 8 * max(0.0, .5 - c['late'] / want)
        elif shape == 'swell':
            c['swells'] = swells(w)
            p += .8 * max(0.0, 5 - c['middle']) + 14 * abs(c['late'] / want - .5) + .3 * max(0.0, c['end_level'] + 14) + 6 * (c['swells'] - 1)
            p += 14 * max(0.0, .6 - c['filled'])                  # one short puff in the middle of a long movement
        c['penalty'] = round(p, 3)
        found.append(c)
    # overlapping pieces: keep the better one
    kept = []
    for c in sorted(found, key=lambda c: c['penalty']):
        if all(abs(c['start'] - k['start']) > .5 * want for k in kept): kept.append(c)
    for c in kept: c['end'] = c['start'] + want
    return kept


def seam(want): return min(1.0, max(.15, want * .12))


def apart(y, sr):
    """By how many dB the first and the last 20 ms of a loop differ; the maps' own checks refuse more than 9."""
    a, b = (float(db(np.sqrt((v * v).mean()))) for v in (y[:sr // 50], y[-(sr // 50):]))
    return abs(a - b)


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
        c['penalty'] = round(1.2 * c['spread'] + .5 * c['jump'] + .25 * max(0, c['dip'] - 4) + .12 * max(0, c['burst'] - 10) + .1 * (top - c['level']) + faint(c['level']), 3)
        found.append(c)
    kept = []
    for c in sorted(found, key=lambda c: c['penalty']):
        if all(abs(c['start'] - k['start']) > .5 * want for k in kept): kept.append(c)
    return kept


def candidates(x, sr, sound):
    x = highpass(np.asarray(x, float), sr)
    return loops(x, sr, sound) if sound['loop'] else one_shots(x, sr, sound)


def begins(x, sr, c, n, hit):
    """The sample to cut at: 2 ms before the piece first comes within 30 dB of its own peak, so that it is heard at once. A blow
    may not hang back either: its first 12 dB under the peak come after 10 ms at most."""
    i = max(0, int((c['start'] - .012) * sr))
    w = np.abs(x[i:i + n])
    near = w[:int(.08 * sr)] > w.max() * 10 ** (-30 / 20)
    at = i + (int(np.argmax(near)) if near.any() else int(.012 * sr)) - int(.002 * sr)
    if hit: at = max(at, i + int(np.argmax(w > w.max() * 10 ** (-12 / 20))) - int(.010 * sr))
    return max(0, at)


def piece(x, sr, sound, c, level=True):
    """The finished sound: cut, faded (or its two ends blended into a loop) and, with `level`, at the list's loudness. A sound that
    is more than 10 dB duller to the ear than it measures (noted in c) gets its lows turned down until it is not."""
    x = highpass(np.asarray(x, float), sr)
    want, n = sound['seconds'], int(round(sound['seconds'] * sr))
    i = int(c['start'] * sr) if sound['loop'] else begins(x, sr, c, n, sound['shape'] == 'hit')
    c['dull'] = round(dull(x[i:i + n], sr, sound['loop']), 1)
    x = lows(x, sr, next((k for k in range(0, 30, 2) if dull(lows(x[i:i + n], sr, k), sr, sound['loop']) <= 10), 30))
    if sound['loop']:
        k = int(seam(want) * sr)
        i = int(c['start'] * sr)
        y = x[i:i + n + k].copy()
        t = np.linspace(0, np.pi / 2, k)
        # the end runs on into what followed it in the take, while the beginning comes up: no seam to hear
        y[:k] = y[:k] * np.sin(t) + y[n:n + k] * np.cos(t)
        y = y[:n]
        # a ring may begin anywhere: with a stroke of the sound right on the seam it begins in its quietest 50 ms instead, where its ends are alike
        if apart(y, sr) > 9:
            quiet = np.argsort(curve(np.concatenate([y, y[:sr // 20]]), sr, .05)[:int(want / HOP)], kind='stable')
            y = next((z for z in (np.roll(y, -int(HOP * sr) * int(q)) for q in quiet) if apart(z, sr) <= 9), y)
        now = float(db(np.sqrt((y * y).mean())))
    else:
        i = begins(x, sr, c, n, sound['shape'] == 'hit')
        y = x[i:i + n].copy()
        y = np.pad(y, (0, n - len(y)))
        a, b = min(n, int(.002 * sr)), max(int(.012 * sr), int(FADE[sound['shape']] * n))
        y[:a] *= np.linspace(0, 1, a)
        y[-b:] *= np.cos(np.linspace(0, np.pi / 2, b)) ** (1 if sound['shape'] != 'hit' else .7)
        now = loudest(y, sr)
    if not level: return y
    y = y * 10 ** ((sound['level_db'] - now) / 20)
    return y * min(1.0, 10 ** (-1 / 20) / max(np.abs(y).max(), 1e-9))


EFFECTS = .8                # the settings' effects volume, at which the lists' loudness is meant


def volume(y, sr, sound):
    """What the game has to multiply a file by so that it is heard as loud as the list wants (PAWN_RUSH_AUDIO.md section 0: a loop
    by the whole of it, all else by its loudest 0.4 s, at the settings' effects volume). Over 1 the file is too quiet: the game
    can only turn a file down."""
    now = float(db(np.sqrt((y * y).mean()))) if sound['loop'] else loudest(y, sr, .4)
    return 10 ** ((sound['level_db'] - now) / 20) / EFFECTS


def held(y, sr, top, reach=.004):
    """y with what goes over `top` pulled down under it, the gain moving within `reach` seconds before and after."""
    k = int(reach * sr)
    need = np.pad(np.minimum(1.0, top / np.maximum(np.abs(y), 1e-9)), 2 * k, constant_values=1.0)
    low = np.lib.stride_tricks.sliding_window_view(need, 2 * k + 1).min(1)
    w = np.hanning(2 * k + 3)[1:-1]
    return y * np.convolve(low, w / w.sum(), 'valid')


def filed(y, sr, sound, top=10 ** (-1 / 20)):
    """A finished piece as loud as the team's files are: a loop at -20 dB, all else with its peak at -1 dB. Where one short spike
    would leave the rest too quiet for the game (volume over .85), the spike is held down, by 8 dB at most."""
    y = y / max(np.abs(y).max(), 1e-9) * top
    if sound['loop']: y = y * min(1.0, .1 / np.sqrt((y * y).mean()))
    push, out = 1.0, y
    for _ in range(3):          # holding the spike costs a little loudness, so the next round adds what is missing
        push = min(push * max(1.0, volume(out, sr, sound) / .85), 10 ** (8 / 20))
        if push == 1: break
        out = held(y * push, sr, top)
    return out

# R1184 (user 12-25: "먼저 빈자리 항목이랑 먼저 넣을 것부터 ... 일레븐 랩스에 시안 받아 와, 사운드는 우리 매칭 분위기 느낌으로"):
# trims and levels the ElevenLabs drafts of raw_R1184/ (prompts.md) into drafts_R1184/<kind>_<n>.wav for the listening
# page and measures them. Prompt a is the matchmaking-UI one, b the wood-and-steel one, c a second try where a or b came out
# near silent or not as asked (SOURCES drops those). d, e, f = AGAIN: the kinds the user asked other drafts of, numbered on from the first ones. Nothing goes into the game.
#   uv run --no-project --python <Blender's python> --with miniaudio --with numpy python -I drafts_r1184.py <this folder> <project root>
import os, sys, json, wave, numpy as np, miniaudio

S, ROOT = sys.argv[1], sys.argv[2]
sys.path.insert(0, os.path.join(ROOT, 'ArtSource/Loading/SwordPick/Sound'))
from coin2 import rings

SR = 44100
# kind: (loudest 10 ms in dB, longest length s, family). hit = one impact at once, swell = a whoosh that builds, tone = may ring.
KINDS = dict(
    hover=(-27, .16, 'hit'), click=(-14, .18, 'hit'), tab=(-15, .30, 'swell'), open=(-11, .80, 'swell'),
    close=(-13, .45, 'swell'), toggle=(-17, .18, 'hit'), confirm=(-10, .50, 'hit'), item=(-15, .25, 'hit'),
    land=(-12, .30, 'hit'), page=(-16, .30, 'swell'), message=(-15, .55, 'tone'), invite=(-12, .95, 'tone'),
    startnet=(-16, 1.07, 'swell'), startsword=(-14, .95, 'tone'), flight=(-18, .58, 'swell'), modestamp=(-9, .60, 'hit'),
    partyjoin=(-12, .70, 'tone'), partyleave=(-15, .60, 'tone'), buy=(-11, .95, 'tone'), wear=(-13, .45, 'swell'),
    error=(-15, .40, 'hit'), curtainclose=(-12, .75, 'swell'), curtainopen=(-13, .75, 'swell'),
    gamestart=(-10, .80, 'swell'))   # the title's 클릭해서 시작: the plate springs up, .3 s later the silent curtain closes for .6 s


def load(name):
    d = miniaudio.decode_file(os.path.join(S, 'raw_R1184', name + '.mp3'), output_format=miniaudio.SampleFormat.FLOAT32,
                              nchannels=1, sample_rate=SR)
    x = np.frombuffer(d.samples, dtype=np.float32).astype(np.float64)
    return x - x.mean()


def env(x):
    n = SR // 100
    return np.sqrt(np.convolve(x * x, np.ones(n) / n, mode='same') + 1e-12)


def onset(x, part=.08):
    e = env(x)
    return max(0, int(np.where(e > e.max() * part)[0][0]) - int(.002 * SR))


def heard(x):
    # Loudness as the ear weighs it (A-weighting), dB: a low thump and a high tick of one level do not sound alike.
    f = np.fft.rfftfreq(16384, 1 / SR) + 1e-9
    a = 1.26 * 12194 ** 2 * f ** 4 / ((f * f + 20.6 ** 2) * np.sqrt((f * f + 107.7 ** 2) * (f * f + 737.9 ** 2)) * (f * f + 12194 ** 2))
    return 10 * np.log10((np.abs(np.fft.rfft(x, 16384)) ** 2 * a * a).sum() / 16384 + 1e-12)


def sword(a, b, c):
    # The picture: a slash at 0, one at .12 s, the clash at .22 s.
    out = np.zeros(int(1.0 * SR))
    for name, at, gain in ((a, 0, .5), (b, .12, .55), (c, .22, 1)):
        x = load(name); x = x[onset(x):]; x = x / env(x).max() * gain
        i = int(at * SR); n = min(len(x), len(out) - i); out[i:i + n] += x[:n]
    return out


SOURCES = dict(
    hover='a1 a2 c1 c2', tab='a1 a2 b2 c1 c2', close='a2 c1 c2 b1 b2', confirm='a1 a2 b2 c1 c2', item='a1 c1 c2 b1 b2',
    curtainopen='a1 a2 c1 c2', startnet='a1 a2 b1 b2 c1 c2')
AGAIN = ('open', 'land', 'message', 'invite', 'hover')   # user 12-25: "창 열기, 메달 착지, 메시지, 파티 초대 다른 시안"; hover after hearing the picks in use
for k in AGAIN[:4]: SOURCES[k] = 'a1 a2 b1 b2 d1 d2 e1 e2 f1 f2'
SOURCES['hover'] = 'a1 a2 c1 c2 h1 h2 i1 i2 j1 k2 f2 g2 m1 n1 n2 o1 o2'   # the rest of d ~ k: near silent, or a low thump small speakers do not play
SOURCES['gamestart'] = 'a2 b3 c1'   # the best of three takes of each
UI_C = {'close', 'item'}       # the second try was a UI prompt here, a wood or steel one elsewhere


def sources(kind):
    if kind == 'startsword': return ['a1', 'a2', 'layers 1', 'layers 2']
    return SOURCES.get(kind, 'a1 a2 b1 b2').split()


def takes(kind):
    if kind == 'startsword':
        return [load('startsword_a1'), load('startsword_a2'), sword('swish_layer1', 'swish_layer2', 'clash_layer1'),
                sword('swish_layer2', 'swish_layer1', 'clash_layer2')]
    return [load(f'{kind}_{v}') for v in sources(kind)]


report = {}
for kind, (level, longest, family) in KINDS.items():
    rows = []
    for n, x in enumerate(takes(kind), 1):
        raw_peak = 20 * np.log10(np.abs(x).max() + 1e-9)
        if kind == 'hover': longest = .12 if n < 5 else .16 if n < 13 else .2   # the first four stay as the user heard them
        x = x[onset(x):]
        e = env(x); hit = int(np.argmax(e))
        loud = e >= e.max() * 10 ** (-42 / 20)
        # One impact ends at its first silence; a run (two knocks, tiles, slash then clash) at its last sound.
        quiet = np.where(~loud[hit:])[0]
        last = hit + int(quiet[0]) if family == 'hit' and kind != 'error' and len(quiet) else int(np.where(loud)[0][-1])
        end = min(len(x), last + int(.02 * SR), int(longest * SR))
        cut = 20 * np.log10(e[min(end, len(e)) - 1] / e.max() + 1e-9)
        y = x[:end].copy()
        i = int(.002 * SR); y[:i] *= np.linspace(0, 1, i)
        o = min(len(y), int((.03 if longest < .35 else .07) * SR)); y[-o:] *= np.linspace(1, 0, o) ** 1.5
        y *= 10 ** (level / 20) / env(y).max()
        if kind == 'hover' and n > 4: y *= 10 ** (min(9, -2 - heard(y)) / 20)   # as loud to the ear as the first four
        limited = np.abs(y).max() > .89
        if limited: y = np.where(np.abs(y) > .6, np.sign(y) * (.6 + .29 * np.tanh((np.abs(y) - .6) / .29)), y)
        f = np.fft.rfftfreq(len(y), 1 / SR); P = np.abs(np.fft.rfft(y)) ** 2; P /= P.sum()
        low, high = P[f < 200].sum(), P[f >= 2000].sum()
        e = env(y); hit = int(np.argmax(e))
        ring = len(rings(y))
        flags = []
        if raw_peak < -30: flags.append('원본이 거의 무음')
        if ring and family != 'tone': flags.append('울림 있음')
        if family == 'hit' and hit / SR > .06: flags.append('늦게 울림')
        if cut > -18: flags.append('끝이 잘림')
        # The matchmaking screen's own hits carry a low thump under a crisp top (RevealTick, RevealSlam, RevealCount).
        body = 1 - abs(min(low, .55) - .45) - abs(min(high, .35) - .25)
        s = 3 * len(flags) + (0 if family == 'tone' else ring) + (hit / SR * 8 if family == 'hit' else 0) - body * 1.5 + (raw_peak < -24)   # a quiet original brings its noise up
        v = sources(kind)[n - 1]
        rows.append(dict(n=n, source=v, ui=v[0] == 'a' or (v[0] == 'c' and kind in UI_C), length=round(len(y) / SR, 2), hit=round(hit / SR, 3), low=round(float(low), 2),
                         high=round(float(high), 2), raw_peak=round(float(raw_peak), 1), ring=ring, flags=flags, score=round(float(s), 2)))
        p = os.path.join(S, 'drafts_R1184', f'{kind}_{n}.wav'); os.makedirs(os.path.dirname(p), exist_ok=True)
        with wave.open(p, 'wb') as w:
            w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
            w.writeframes((np.clip(y, -1, 1) * 32767).astype('<i2').tobytes())
    best = min([r for r in rows if kind not in AGAIN or r['source'][0] in 'defghijklmno'], key=lambda r: r['score'])['n']
    if kind == 'hover': best = 14   # user 12-25: "너무 딱딱해 약간 물렁한 사운드"; of m ~ o the slowest attack in the middle range
    report[kind] = dict(best=best, takes=rows)
    print(f'{kind:13s} best {best} | ' + ' | '.join(
        f"{r['n']}: {r['length']:.2f}s hit {r['hit']:.2f} lo {r['low']:.2f} hi {r['high']:.2f} rp {r['raw_peak']:.0f} {'R' * min(r['ring'], 3)} {','.join(r['flags'])}" for r in rows))
json.dump(report, open(os.path.join(S, 'drafts_R1184', 'report.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)

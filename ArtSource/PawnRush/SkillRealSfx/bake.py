# R1227 (user 12-28: "사운드가 쫀득하지 않고 ai로 만든 사운드 같아서 별로야 재밌고 우리 게임이랑 잘 어울리는 사운드로 만화풍 같은 실사풍 ...
# 단 폰은 제외야"): the knight's, bishop's, rook's and queen's skill sounds. Takes: ElevenLabs sound effects (prompts.json), in
# raw/<kind>_<n>.mp3 (not in git). Measures every take, picks by the numbers (the AI cannot listen) or by picks.json
# ({"kn_jump": [2, 4]}: the takes, best first), cuts, evens the loudness and writes Assets/Resources/PawnRushSkillRealSfx/<Name><i>.wav.
#   uv run --no-project --python <uv Python 3.12+> --with miniaudio --with numpy python -I bake.py <this folder> <project root> [kinds,]
import os, sys, json, wave, hashlib, numpy as np, miniaudio
S, ROOT = sys.argv[1], sys.argv[2]
SR = 44100
OUT_REL = 'Assets/Resources/PawnRushSkillRealSfx'
OUT = os.path.join(ROOT, OUT_REL)
LOUD, PEAK = -20.0, .97      # loudest .2 s (dB, what lies over 150 Hz counted), highest peak

# kind: (file, how many clips, longest s, lead kept before the loudest point s, one event only, middle of its energy Hz lo hi)
K = {
 'kn_ready': ('KnReady', 1, 1.1, .5, 0, 500, 3000),
 'kn_jump': ('KnJump', 1, .75, .06, 0, 80, 1500),
 'kn_dive': ('KnDive', 1, .6, .35, 0, 150, 2500),
 'kn_stomp': ('KnStomp', 2, .8, .02, 1, 60, 900),
 'kn_flatpress': ('KnFlatPress', 2, .25, .03, 1, 250, 2500),
 'kn_unflat': ('KnUnflat', 1, .5, .04, 1, 200, 2000),
 'kn_shackle': ('KnShackle', 2, .45, .05, 0, 200, 3000),
 'kn_land': ('KnLand', 1, .5, .02, 0, 100, 1800),
 'kn_scrape': ('KnScrape', 2, .4, .12, 0, 300, 5000),
 'kn_snort': ('KnSnort', 2, .6, .1, 0, 150, 3500),
 'kn_kick_hit': ('KnKickHit', 2, .8, .02, 1, 70, 1200),
 'kn_kick_miss': ('KnKickMiss', 1, .5, .15, 1, 150, 2500),
 'bp_flask_throw': ('BpFlaskThrow', 1, .6, .03, 1, 250, 2500),
 'bp_splash': ('BpSplash', 1, 1.0, .03, 0, 300, 5000),
 'bp_slip': ('BpSlip', 1, .7, .08, 0, 400, 3000),
 'bp_step': ('BpStep', 3, .35, .03, 0, 250, 4500),
 'rk_grow': ('RkGrow', 1, .75, .28, 0, 100, 1800),
 'rk_ready': ('RkReady', 1, .7, .02, 1, 50, 500),
 'rk_step': ('RkStep', 4, .4, .02, 1, 50, 500),
 'rk_lift': ('RkLift', 1, .6, .3, 0, 150, 2500),
 'rk_letgo': ('RkLetGo', 1, .3, .04, 1, 250, 2500),
 'rk_throw': ('RkThrow', 1, .8, .25, 0, 100, 1800),
 'rk_crash': ('RkCrash', 2, .9, .02, 0, 200, 2500),
 'rk_shrink': ('RkShrink', 1, .8, .1, 0, 100, 1800),
 'rk_build_start': ('RkBuildStart', 1, .45, .04, 1, 200, 3500),
 'rk_brick': ('RkBrick', 4, .25, .01, 1, 300, 3500),
 'rk_trap': ('RkTrap', 1, .7, .04, 1, 60, 900),
 'rk_done': ('RkDone', 1, .8, .04, 1, 60, 900),
 'rk_fail': ('RkFail', 1, .8, .04, 0, 300, 3500),
 'rk_crumble': ('RkCrumble', 1, 1.9, .3, 0, 100, 2000),
 'qn_breath': ('QnBreath', 1, .6, .37, 0, 300, 4000),
 'qn_shout': ('QnShout', 1, 1.2, .02, 0, 60, 900),
 'qn_pop': ('QnPop', 3, .3, .01, 1, 200, 2000),
 'cc_dizzy': ('CcDizzy', 1, .95, .05, 0, 80, 1200),
 'cc_tiny': ('CcTiny', 1, .55, .28, 0, 400, 3000),
}
LOOPS = {'bp_strain'}
db = lambda v: 20 * np.log10(max(float(v), 1e-9))

def load(p):
    d = miniaudio.decode_file(p, output_format=miniaudio.SampleFormat.FLOAT32, nchannels=1, sample_rate=SR)
    return hp(np.frombuffer(d.samples, dtype=np.float32).astype(np.float64), 40.0, 4)

def hp(x, hz, n=2):
    f = np.fft.rfftfreq(len(x), 1 / SR)
    return np.fft.irfft(np.fft.rfft(x) * (f ** n / (f ** n + hz ** n)), len(x))

def env(x, w=.005):
    n = max(1, int(SR * w))
    return np.sqrt(np.convolve(x * x, np.ones(n) / n, 'same') + 1e-14)

def loudest(x, w=.2):
    x = hp(x, 150.0); n = int(SR * w)
    if len(x) < n: x = np.concatenate([x, np.zeros(n - len(x))])
    c = np.cumsum(np.concatenate([[0.0], x * x]))
    return db(np.sqrt(((c[n:] - c[:-n]) / n).max()))

def ring(x):
    # how much of the energy after the hit sits in one narrow line over 1.5 kHz (a coin-like ring), 0..1
    h = int(np.argmax(env(x))); y = x[h + int(.05 * SR):h + int(.35 * SR)]
    if len(y) < 4096: return 0.0
    p = np.abs(np.fft.rfft(y * np.hanning(len(y)), 1 << 15)) ** 2; f = np.fft.rfftfreq(1 << 15, 1 / SR)
    hi = p * (f > 1500); i = int(np.argmax(hi)); w = 24
    return float(hi[max(0, i - w):i + w].sum() / max(p.sum(), 1e-12))

def ends(e, h, level, gap=.14):
    # where the sound is over: quiet for gap seconds, so a second brick or a wobble after a short dip stays in
    up = np.where(e[h:] >= level)[0]; g = np.where(np.diff(up) > gap * SR)[0]
    return h + int(up[g[0]] if len(g) else up[-1])

def measure(x, kind):
    _, _, longest, lead, once, lo, hi = K[kind]
    e = env(x); top = e.max(); on = int(np.where(e > top * .1)[0][0]); h = int(np.argmax(e))
    p = np.abs(np.fft.rfft(x)) ** 2; f = np.fft.rfftfreq(len(x), 1 / SR)
    mid = float(f[np.searchsorted(np.cumsum(p), p.sum() / 2)])
    hop = int(.01 * SR); d = np.array([e[i:i + hop].max() for i in range(0, len(e) - hop, hop)]) / top
    ev = sum(1 for i in range(1, len(d) - 1) if d[i] > .45 and d[i] == d[max(0, i - 7):i + 8].max())
    floor = db(top) - db(np.percentile(e, 10)); tail = (ends(e, h, top * .03) - h) / SR
    cut = (e[-int(.03 * SR):].max() / top)                      # still sounding where the take ends
    m = dict(onset=on / SR, hit=h / SR, mid=mid, events=ev, clear=floor, tail=tail, ring=ring(x), peak=db(np.abs(x).max()), endlevel=float(cut))
    s = 1.5 * max(0, np.log2(lo / max(mid, 1)), np.log2(mid / hi)) + 4 * m['ring'] + .05 * max(0, -14 - m['peak'])
    if m['peak'] < -45: s += 50
    if kind in LOOPS:
        n = int(.25 * SR); r = [db(np.sqrt((x[i:i + n] ** 2).mean())) for i in range(0, len(x) - n, n)]
        m['spread'] = float(np.std(r)); m['score'] = s + m['spread']; return m
    if once: s += 1.5 * max(0, ev - 1)
    s += 3 * max(0, (h - on) / SR - max(lead, .04)) * 4 + 2.0 * max(0, tail - longest) + 2 * cut
    m['score'] = s
    return m

def limited(y, gain):
    y = y * 10 ** (gain / 20); w = int(.0015 * SR)
    a = np.abs(np.concatenate([np.zeros(w), y, np.zeros(w)]))
    pk = np.lib.stride_tricks.sliding_window_view(a, 2 * w + 1).max(axis=1)
    g = np.minimum(1.0, PEAK / np.maximum(pk, 1e-9)); back = np.exp(-1 / (.05 * SR))
    for i in range(1, len(g)): g[i] = min(g[i], 1 - (1 - g[i - 1]) * back)
    k = np.concatenate([np.full(w // 2, g[0]), g, np.full(w - w // 2 - 1, g[-1])])
    return y * np.convolve(k, np.ones(w) / w, 'valid')

def cut(x, m, kind):
    _, _, longest, lead, _, _, _ = K[kind]
    if kind in LOOPS: y = x.copy()
    else:
        e = env(x); top = e.max(); h = int(np.argmax(e)); on = int(m['onset'] * SR)
        a = max(0, on - int(.002 * SR)); fin = .0015
        if h - a > lead * SR: a = h - int(lead * SR); fin = min(.2, max(.002, lead * .6))
        b = min(len(x), ends(e, h, top * 10 ** (-42 / 20)) + int(.01 * SR), a + int(longest * SR))
        y = x[a:b].copy(); fi = min(len(y), max(2, int(fin * SR))); y[:fi] *= np.sin(np.linspace(0, np.pi / 2, fi)) ** 2
        fo = min(len(y) // 2, int(min(.18, .35 * len(y) / SR) * SR)) if b == a + int(longest * SR) or b == len(x) else min(len(y) // 3, int(.03 * SR))
        y[-fo:] *= np.cos(np.linspace(0, np.pi / 2, fo)) ** 2
    y = limited(y / np.abs(y).max() * .5, 0)
    for _ in range(3): y = limited(y, min(9.0, LOUD - loudest(y)))
    return y

META = open(os.path.join(ROOT, 'Assets/Resources/RoyalMenagerieSfx/RmRooHop0.wav.meta'), encoding='utf-8').read().split('\n', 2)[2]
def meta(rel, body):
    p = os.path.join(ROOT, rel) + '.meta'
    if os.path.exists(p): return
    with open(p, 'w', newline='\n') as f: f.write(f"fileFormatVersion: 2\nguid: {hashlib.md5(('chessfight:' + rel).encode()).hexdigest()}\n" + body)
def write(p, y):
    with wave.open(p, 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((np.clip(y, -1, 1) * 32767).astype('<i2').tobytes())

os.makedirs(OUT, exist_ok=True); os.makedirs(os.path.join(S, 'takes'), exist_ok=True)
meta(OUT_REL, 'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
pp = os.path.join(S, 'picks.json'); picks = json.load(open(pp)) if os.path.exists(pp) else {}
only = tuple(sys.argv[3].split(',')) if len(sys.argv) > 3 else ()
rp = os.path.join(S, 'report.json'); rep = json.load(open(rp)) if only and os.path.exists(rp) else {}
game = json.load(open(os.path.join(S, 'game.json'))) if os.path.exists(os.path.join(S, 'game.json')) else {}   # (bake_game.py's)
for kind, (name, count, *_r) in K.items():
    if only and not kind.startswith(only): continue
    if name in game: rep.pop(kind, None); continue
    t = {}
    for n in range(1, 13):
        p = os.path.join(S, 'raw', f'{kind}_{n}.mp3')
        if os.path.exists(p): x = load(p); t[n] = (measure(x, kind), x); write(os.path.join(S, 'takes', f'{kind}_{n}.wav'), cut(x, t[n][0], kind))
    order = picks.get(kind) or sorted(t, key=lambda n: t[n][0]['score'])[:count]
    out = []
    for i, n in enumerate(order):
        y = cut(t[n][1], t[n][0], kind); f = name + (str(i) if len(order) > 1 else '')
        write(os.path.join(OUT, f + '.wav'), y); meta(f'{OUT_REL}/{f}.wav', META)
        out.append(dict(file=f, take=n, length=round(len(y) / SR, 3), hit=round(int(np.argmax(env(y))) / SR, 3), loud=round(loudest(y), 1), crest=round(db(np.abs(y).max()) - loudest(y), 1)))
    rep[kind] = dict(clips=out, takes={n: {a: round(b, 3) for a, b in m.items()} for n, (m, _) in t.items()})
    print(f"{kind:15s}", ' '.join(f"{o['file']}<-{o['take']} {o['length']}s hit{o['hit']} {o['loud']}dB" for o in out), '|', ' '.join(f"{n}:{m['score']:.1f}(mid{m['mid']:.0f} ev{m['events']} r{m['ring']:.2f} t{m['tail']:.2f} on{m['onset']:.2f} h{m['hit']:.2f})" for n, (m, _) in t.items()))
json.dump(rep, open(rp, 'w'), indent=1)
if not only:   # clips no take is picked for any more
    keep = {c['file'] for v in rep.values() for c in v['clips']} | {n + (str(i) if len(c) > 1 else '') for n, c in game.items() for i in range(len(c))}
    for f in os.listdir(OUT):
        if f.split('.')[0] not in keep: os.remove(os.path.join(OUT, f)); print('gone', f)

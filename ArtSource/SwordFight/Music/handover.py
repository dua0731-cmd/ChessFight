"""R1016 (2026-12-06): measures and previews Sword Fight's music hand-over - the entrance (matching) music going out and
the match music coming in on its next downbeat over two bars (Game/SwordMusicCarry.cs + Game/SwordFightMusic.cs).

  measure   mixes EntranceMusicLoop and MatchMusicLoop (Assets/Resources/SwordFightMusic) as the game does, on each of
            the entrance loop's 12 bar lines, and finds how far ahead of the downbeat the match loop must start so the
            two songs' hits line up (onset correlation): that is SwordFightMusic.LoopHit. 12-06: .027 s (corr .29;
            the old .003 gave -.07 - every drum hit of the match music ~24 ms late, heard as a flam).
  preview   writes the listening takes of the 12-06 page (https://claude.ai/artifact/WTz5L3iDLNjVUwwXUrfCVZ) to OUT:
            A_now (LoopHit .003), B_onbeat (.027), C_onbeat_4bars (cross over four bars), D_onbeat_filter (.027 + the
            match music through a low-pass opening 500 Hz -> 22 kHz over the cross; the user picked D). Not new sound:
            the user's two takes at the game's volumes and curves.

The entrance loop's grid bar line is 2.6 ms before its first sample (bake.py cut it 3 ms ahead of the hit it found at
32.2417 s, the grid bar 17 being 32.2361 s); re-bake either take and run measure again.

Needs only numpy: run with Blender's Python from the repository root:
  "C:/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" -I ArtSource/SwordFight/Music/handover.py measure
  "C:/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" -I ArtSource/SwordFight/Music/handover.py preview OUT
"""
import os, sys, wave
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
R = os.path.join(HERE, '../../../Assets/Resources/SwordFightMusic/')
BAR = 240 / 132
E_BAR0 = 32.2361 - 32.2387                 # entrance loop time of its grid bar line
VOL_E = .7 * .7819                         # GameSettings.Music default x LoadingScreenView NewEntranceGain
VOL_M = .7 * .4829 * 1.413                 # x SwordFightMusic.Gain x Boost


def load(p):
    w = wave.open(p)
    return w.getframerate(), np.frombuffer(w.readframes(w.getnframes()), np.int16).astype(np.float64).reshape(-1, w.getnchannels()) / 32768


SR, EL = load(R + 'EntranceMusicLoop.wav')
_, ML = load(R + 'MatchMusicLoop.wav')


def onset(m, hop=48, n=512):
    fr = np.lib.stride_tricks.sliding_window_view(m, n)[::hop] * np.hanning(n)
    f = np.fft.rfftfreq(n, 1 / SR)
    S = np.log1p(100 * np.abs(np.fft.rfft(fr, axis=1))[:, (f >= 30) & (f < 16000)])
    return np.maximum(0, np.diff(S, axis=0)).sum(1)


def measure():
    res = {}
    n = int(4 * BAR * SR)
    for k in range(12):
        hand = E_BAR0 + k * BAR
        if hand < 0: hand += len(EL) / SR
        i = int(round(hand * SR))
        oe = onset(np.concatenate([EL, EL])[i:i + n].mean(1))
        for lead in range(-10, 61):
            j = int(round(lead / 1000 * SR))
            mm = ML[j:j + n] if j >= 0 else np.concatenate([np.zeros((-j, 2)), ML])[:n]
            om = onset(mm.mean(1))
            c = min(len(oe), len(om))
            res.setdefault(lead, []).append(np.corrcoef(oe[:c], om[:c])[0, 1])
    best = sorted(((np.mean(v), L) for L, v in res.items()), reverse=True)
    for c, L in best[:5]: print('LoopHit %.3f s  onset correlation %.3f' % (L / 1000, c))
    print('(old .003: %.3f)' % np.mean(res[3]))


def lowpass_sweep(x, f0, f1, t0, t1):
    """Unity AudioLowPassFilter-like 2-pole low-pass (Q 1), cutoff rising f0 -> f1 (log) over samples t0..t1."""
    y = x.copy(); z1 = np.zeros(2); z2 = np.zeros(2)
    for i in range(0, min(t1, len(x)), 32):
        u = min(1, max(0, (i - t0) / max(1, t1 - t0)))
        w0 = 2 * np.pi * min(f0 * (f1 / f0) ** u, SR * .45) / SR
        al, c = np.sin(w0) / 2, np.cos(w0)
        b0, b1, a1, a2 = (1 - c) / 2 / (1 + al), (1 - c) / (1 + al), -2 * c / (1 + al), (1 - al) / (1 + al)
        for s in range(i, min(i + 32, len(x))):
            v = x[s]; o = b0 * v + z1; z1 = b1 * v - a1 * o + z2; z2 = b0 * v - a2 * o; y[s] = o
    return y


def render(lead, bars, sweep=False, before=4, after=3, k=6):
    H = bars * BAR
    n = int((before * BAR + H + after * BAR) * SR)
    hand = int(before * BAR * SR)
    t = (np.arange(n) - hand) / SR
    e_at = int(round((E_BAR0 + (k - before) * BAR) * SR))
    e = np.concatenate([EL, EL])[e_at:e_at + n]
    m = np.zeros((n, 2)); ms = hand - int(round(lead * SR)); m[ms:] = ML[:n - ms]
    u = np.clip(t / H, 0, 1)[:, None]
    fe = np.cos(u * np.pi / 2); fe[t > H + .05] = 0
    if sweep: m = lowpass_sweep(m, 500., 22000., hand, hand + int(H * SR))
    return e * VOL_E * fe + m * VOL_M * np.sin(u * np.pi / 2)


def preview(out):
    takes = {'A_now': render(.003, 2), 'B_onbeat': render(.027, 2), 'C_onbeat_4bars': render(.027, 4),
             'D_onbeat_filter': render(.027, 2, sweep=True)}
    peak = max(np.abs(v).max() for v in takes.values())
    os.makedirs(out, exist_ok=True)
    for name, v in takes.items():
        with wave.open(os.path.join(out, name + '.wav'), 'wb') as w:
            w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR)
            w.writeframes(np.rint(np.clip(v / peak * 10 ** (-1 / 20), -1, 1) * 32767).astype('<i2').tobytes())
        print(name, '%.1f s' % (len(v) / SR))


if len(sys.argv) >= 2 and sys.argv[1] == 'measure': measure()
elif len(sys.argv) >= 3 and sys.argv[1] == 'preview': preview(sys.argv[2])
else: sys.exit('handover.py measure | preview OUT')

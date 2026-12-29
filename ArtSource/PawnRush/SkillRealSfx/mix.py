# Lays the sounds a film run logged ("[FxSheet] sound ...", PawnRushFxSheet) on one track a shot: its peak (over 1 = the mix breaks up).
#   python -I mix.py <project root> <log> [more logs]      (needs numpy)
import sys, re, wave, os, numpy as np
R = sys.argv[1]; SR = 44100
def clip(n):
    for d in ('PawnRushSkillRealSfx', 'PawnRushSkillSfx'):
        p = f'{R}/Assets/Resources/{d}/{n}.wav'
        if os.path.exists(p):
            w = wave.open(p); x = np.frombuffer(w.readframes(w.getnframes()), '<i2').astype(float).reshape(-1, w.getnchannels()).mean(1) / 32768
            if w.getframerate() != SR: x = np.interp(np.arange(0, len(x), w.getframerate() / SR), np.arange(len(x)), x)
            return x
for log in sys.argv[2:]:
    now = []
    for l in open(log, encoding='utf-8', errors='replace'):
        m = re.match(r'\[FxSheet\] sound ([\d.]+) (.+?) level ([\d.]+)(?: pitch ([\d.]+))?', l)
        if m: now.append(m.groups())
        m = re.match(r'\[FxSheet\] clip (\S+)', l)
        if m and now:
            y = np.zeros(SR * 9); miss = set()
            for t, n, v, p in now:
                skill = n.startswith('skill:'); x = clip(n.replace('skill:', '').replace('Real/', ''))
                if x is None: miss.add(n); continue
                if skill:   # (PawnRushSkillSfx.Prepare: the loudest .3 s to -21 dB)
                    k = min(len(x), int(.3 * SR)); c = np.cumsum(np.concatenate([[0], x * x])); x = x * min(8, 10 ** (-21 / 20) / np.sqrt(((c[k:] - c[:-k]) / k).max()), .98 / np.abs(x).max())
                x = np.interp(np.arange(0, len(x), float(p or 1)), np.arange(len(x)), x) * float(v); a = int(float(t) * SR); y[a:a + len(x)] += x[:len(y) - a]
            i = int(np.argmax(np.abs(y))); print(f'{m.group(1):14s} peak {np.abs(y[i]):.2f} at {i / SR:.2f}s, over 1 for {1000 * (np.abs(y) > 1).sum() / SR:.1f} ms', 'not found:' if miss else '', *miss); now = []

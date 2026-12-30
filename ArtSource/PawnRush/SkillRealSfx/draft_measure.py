import sys, glob, os, numpy as np
S, pat = sys.argv[1:3]; src = open(S + '/bake.py', encoding='utf-8').read().split('\nMETA =')[0]; sys.argv = ['x', S, '.']; exec(src)
for p in sorted(glob.glob(S + '/raw/' + pat)) + [S + '/raw/qn_shout_%d.mp3' % i for i in (1, 2, 3, 4)]:
    if not os.path.exists(p): continue
    x = load(p); e = env(x); top = e.max(); on = np.where(e > top * .1)[0][0]; h = int(np.argmax(e)); P = np.abs(np.fft.rfft(x)) ** 2; f = np.fft.rfftfreq(len(x), 1 / SR); mid = f[np.searchsorted(np.cumsum(P), P.sum() / 2)]
    print(f'{os.path.basename(p):18s} len {len(x)/SR:.2f} on {on/SR:.2f} hit {h/SR:.2f} end {ends(e,h,top*.03)/SR:.2f} mid {mid:5.0f} low<200 {100*P[f<200].sum()/P.sum():3.0f}% ring {ring(x):.2f} peak {db(np.abs(x).max()):.0f}')

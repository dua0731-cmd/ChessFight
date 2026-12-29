# Clips the user picked by ear, baked as the draft page played them: game.json {"QnShout": [{"src": "dq_burst", "take": 4, "low": 220, "longest": .6, "wait": 0, "gain": 0}]}
# (wait: silence before it, s; gain: dB). Run after bake.py, which leaves these names alone.
#   uv run --no-project --python <uv Python> --with miniaudio --with numpy python -I bake_game.py <this folder> <project root> [<out folder>]
import sys, os
S, ROOT = sys.argv[1:3]; DEST = sys.argv[3] if len(sys.argv) > 3 else None
src = open(S + '/bake.py', encoding='utf-8').read(); sys.argv = ['x', S, ROOT]
exec(src.split('\nMETA =')[0]); exec('META =' + src.split('\nMETA =')[1].split('\nos.makedirs')[0]); exec(open(S + '/game_cut.py', encoding='utf-8').read())
DEST = DEST or OUT; os.makedirs(DEST, exist_ok=True)
for name, cl in json.load(open(S + '/game.json')).items():
    for i, c in enumerate(cl):
        y = np.concatenate([np.zeros(int(c.get('wait', 0) * SR)), (layers(c['layers']) if 'layers' in c else piece(c['src'], c['take'], c['longest'], c['low'])) * 10 ** (c.get('gain', 0) / 20)])
        f = name + (str(i) if len(cl) > 1 else ''); write(f'{DEST}/{f}.wav', y); print(f, f'{len(y)/SR:.2f}s peak {np.abs(y).max():.2f} loud {loudest(y):.1f}')
        if DEST == OUT: meta(f'{OUT_REL}/{f}.wav', META)

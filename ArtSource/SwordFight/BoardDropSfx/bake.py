# 12-06: the board drop sounds (SwordFightMatch.Board HearBoard) from the picked takes (raw/, page.py's listening page)
# into Assets/Resources/SwordFightSkillSfx/BoardWarn.wav and BoardDrop.wav, which SwordFightSkillSfx loads with the
# other match sounds (and matches to their loudness, Prepare). Mono 44.1 kHz 16-bit; the lead-in cut to 5 ms before the
# sound starts (1/16 of its loudest, the rule SwordFightSkillSfx.Prepare cuts by, so the cut printed here is what
# SwordFightMatch.DropLead waits), the end faded out over 80 ms.
# The user picked WB_2 and DB_2 by ear on the listening page (12-06, "나무 삐꺽 wb2랑 db2로 넣어줘"), then from the second
# round WC_3 and DC_2 ("wc3 dc2 해서 사운드를 좀 크게 해서 자연스럽게"): WC_3 starts at full rattle, so the warning eases in
# over 60 ms instead of starting with a click.
#   uv run --no-project --python "C:/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" --with miniaudio --with numpy python -I bake.py <this folder> <project root> [warn take] [drop take]
import os, sys, wave, numpy as np, miniaudio

S, ROOT = sys.argv[1], sys.argv[2]
WARN = sys.argv[3] if len(sys.argv) > 3 else 'WC_3'
DROP = sys.argv[4] if len(sys.argv) > 4 else 'DC_2'
SR = 44100


def load(p):
    d = miniaudio.decode_file(p, output_format=miniaudio.SampleFormat.FLOAT32, nchannels=1, sample_rate=SR)
    return np.frombuffer(d.samples, dtype=np.float32).astype(np.float64)


def bake(take, name, ease_in=0.0):
    x = load(os.path.join(S, 'raw', take + '.mp3'))
    n = int(SR * .005)
    start = max(0, int(np.where(np.abs(x) > np.abs(x).max() / 16)[0][0]) - n)
    x = x[start:]
    rise = min(len(x), int(SR * ease_in))
    if rise: x[:rise] *= np.linspace(0, 1, rise)
    fade = min(len(x), int(SR * .08))
    x[-fade:] *= np.linspace(1, 0, fade)
    x *= 0.95 / max(np.abs(x).max(), 1e-9)
    out = os.path.join(ROOT, 'Assets/Resources/SwordFightSkillSfx', name + '.wav')
    with wave.open(out, 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype('<i2').tobytes())
    print(name, '<-', take, f'{len(x) / SR:.2f} s, cut {start / SR:.3f} s of lead-in')


bake(WARN, 'BoardWarn', 0.06)
bake(DROP, 'BoardDrop')

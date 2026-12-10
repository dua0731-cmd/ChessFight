# Turns the ElevenLabs takes in ArtSource/Emotes/Bishop/Sfx/*.mp3 into the game's clips
# Assets/Resources/Emotes/Sfx/<name>.wav: mono, 16-bit, 44.1 kHz, no leading silence (the cue plays on the hit),
# one event only where the take holds several, peak 0.9. Loudness per cue is set in code, not here (Unity
# normalises these clips on import, see PawnEmoteImporter.OnPreprocessAudio).
#
#   blender -b --factory-startup --python ArtSource/Emotes/Bishop/process_sfx.py
import aud, glob, os, wave
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
SRC = os.path.join(HERE, "Sfx")
DST = os.path.join(REPO, "Assets", "Resources", "Emotes", "Sfx")
PEAK = 0.9

# Takes that hold several hits (or a stray sound before the real one): keep only the loudest event.
ONE = {"bishop_tok", "bishop_bell_ding", "bishop_handbell", "bishop_string", "bishop_book_slam", "bishop_pop",
       "bishop_halo_pop", "bishop_flame", "bishop_boing", "bishop_bell_long", "bishop_clash", "bishop_bell_deep"}
# Longest a clip may be, in seconds (everything else: as long as the sound).
CAP = {"bishop_bell_ding": 1.0, "bishop_handbell": 0.9, "bishop_bell_long": 1.4, "bishop_bell_deep": 1.2,
       "bishop_ring": 0.9, "bishop_table": 0.8, "bishop_blow": 0.7, "bishop_string": 0.6, "bishop_flame": 0.6,
       "bishop_spill": 1.8, "bishop_coins": 1.2, "bishop_keys": 0.8, "bishop_paper": 0.7, "bishop_sweep": 0.6,
       "bishop_coin_roll": 1.0, "bishop_sigh_long": 1.0, "bishop_sigh_small": 0.45, "bishop_rain": 1.5,
       "bishop_thunder": 1.0, "bishop_lightning": 1.3, "bishop_rub": 1.2, "bishop_cute_slide": 0.7, "bishop_fizzle": 0.6, "bishop_boing": 0.7}


def envelope(mono, rate):
    win = int(rate * 0.005)
    return win, np.array([np.abs(mono[i:i + win]).max() for i in range(0, len(mono), win)])


def cut(name, mono, rate):
    win, env = envelope(mono, rate)
    peak = env.max()
    if name in ONE:
        top = int(np.argmax(env))
        quiet = int(0.06 / 0.005)                      # this much silence separates two events
        a = top
        while a > 0 and env[max(0, a - quiet):a].max() > peak * 0.08:
            a -= 1
        b = top
        while b < len(env) - 1 and env[b + 1:b + 1 + quiet].max() > peak * 0.08:
            b += 1
        b = min(len(env), b + int(0.12 / 0.005))       # keep a little of the tail
    else:
        on = np.nonzero(env > peak * 0.08)[0]
        a = int(on[0])
        b = min(len(env), int(on[-1]) + int(0.15 / 0.005))
    start = max(0, a * win - int(rate * 0.004))
    end = min(len(mono), (b + 1) * win)
    if name in CAP:
        end = min(end, start + int(CAP[name] * rate))
    out = mono[start:end].copy()
    fi = min(len(out), int(rate * 0.002))
    fo = min(len(out), int(rate * (0.15 if name in CAP else 0.03)))
    out[:fi] *= np.linspace(0, 1, fi)
    out[-fo:] *= np.linspace(1, 0, fo)
    return out * (PEAK / max(1e-6, float(np.abs(out).max())))


for path in sorted(glob.glob(os.path.join(SRC, "bishop_*.mp3"))):
    name = os.path.splitext(os.path.basename(path))[0]
    sound = aud.Sound(path)
    rate = int(sound.specs[0])
    data = np.asarray(sound.data(), dtype=np.float32)
    out = cut(name, data.mean(axis=1), rate)
    with wave.open(os.path.join(DST, name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes((np.clip(out, -1, 1) * 32767).astype("<i2").tobytes())
    print("SFX %-22s %.2f s (take %.2f s, raw peak %.2f)" % (name, len(out) / rate, len(data) / rate,
                                                            float(np.abs(data).max())))

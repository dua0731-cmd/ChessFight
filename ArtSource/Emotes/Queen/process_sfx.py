# Turns the ElevenLabs takes in ArtSource/Emotes/Queen/Sfx/*.mp3 into the game's clips
# Assets/Resources/Emotes/Sfx/<name>.wav: mono, 16-bit, 44.1 kHz, no leading silence (the cue plays on the hit),
# one event only where the take holds several, peak 0.9. Loudness per cue is set in code, not here (Unity
# normalises these clips on import, see PawnEmoteImporter.OnPreprocessAudio).
#
#   blender -b --factory-startup --python ArtSource/Emotes/Queen/process_sfx.py
import aud, glob, os, sys, wave
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
SRC = os.path.join(HERE, "Sfx")
DST = os.path.join(REPO, "Assets", "Resources", "Emotes", "Sfx")
PEAK = 0.9

# Takes that hold several hits (or a stray sound before the real one): keep only the loudest event.
ONE = {"queen_heel", "queen_snap", "queen_fan_close", "queen_fan_open", "queen_tick", "queen_wood_snap",
       "queen_puff", "queen_screen_shut", "queen_glass_crack", "queen_spot", "queen_trip", "queen_blow",
       "queen_creak", "queen_silk"}
# Longest a clip may be, in seconds (everything else: as long as the sound).
CAP = {"queen_bell_ding": 1.2, "queen_bell_note": 1.0, "queen_creak": 0.6, "queen_spot": 0.5,
       "queen_fan_flutter": 1.8, "queen_fan_tremble": 1.2, "queen_wind": 2.0}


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


# Only this part (seconds) of the take is used. queen_blow: the take is a soft breathy "puff" followed by a spoken
# "hoo"; the user asked for the first sound only.
RANGE = {"queen_blow": (0.08, 0.62)}

ONLY = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []   # names to redo; none = all

for path in sorted(glob.glob(os.path.join(SRC, "queen_*.mp3"))):
    name = os.path.splitext(os.path.basename(path))[0]
    if ONLY and name not in ONLY:
        continue
    sound = aud.Sound(path)
    rate = int(sound.specs[0])
    data = np.asarray(sound.data(), dtype=np.float32)
    mono = data.mean(axis=1)
    if name in RANGE:
        mono = mono[int(RANGE[name][0] * rate):int(RANGE[name][1] * rate)]
    out = cut(name, mono, rate)
    with wave.open(os.path.join(DST, name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes((np.clip(out, -1, 1) * 32767).astype("<i2").tobytes())
    print("SFX %-22s %.2f s (take %.2f s, raw peak %.2f)" % (name, len(out) / rate, len(data) / rate,
                                                            float(np.abs(data).max())))

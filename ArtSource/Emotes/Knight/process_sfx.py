# Turns the ElevenLabs takes in ArtSource/Emotes/Knight/Sfx/*.mp3 into the game's clips
# Assets/Resources/Emotes/Sfx/<name>.wav: mono, 16-bit, 44.1 kHz, no leading silence (the cue plays on the hit),
# one event only where a take holds several, peak 0.9. Loudness per cue is set in code (KnightEmotePlayer.Cues).
# Copied from ../Queen/process_sfx.py (R946) with the knight's lists.
#
#   blender -b --factory-startup --python ArtSource/Emotes/Knight/process_sfx.py
import aud, glob, os, wave
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
SRC = os.path.join(HERE, "Sfx")
DST = os.path.join(REPO, "Assets", "Resources", "Emotes", "Sfx")
PEAK = 0.9

# Takes that may hold several hits: keep only the loudest event.
ONE = {"knight_tok", "knight_knock", "knight_crunch", "knight_clank", "knight_boing", "knight_ching", "knight_bonk",
       "knight_stomp", "knight_flag", "knight_scrape", "knight_ironhit", "knight_ting", "knight_snort"}
# Longest a clip may be, in seconds (everything else: as long as the sound).
CAP = {"knight_clop": 0.45, "knight_tok": 0.35, "knight_knock": 0.4, "knight_gallop": 1.0, "knight_whoosh": 0.55,
       "knight_snort": 0.8, "knight_longsnort": 1.0, "knight_fanfare": 1.6, "knight_toot": 0.7, "knight_flag": 0.5,
       "knight_clank": 0.7, "knight_helm": 0.8, "knight_woodrattle": 0.6, "knight_ironhit": 1.1, "knight_sandbag": 0.8,
       "knight_flagdown": 0.8, "knight_wreath": 0.7, "knight_stomp": 0.9, "knight_ching": 0.6, "knight_boing": 0.7,
       "knight_haythud": 0.9, "knight_rustle": 0.6, "knight_rope": 0.6, "knight_sniff": 0.7, "knight_crunch": 0.3,
       "knight_shake": 0.6, "knight_steam": 0.6, "knight_scrape": 0.4, "knight_neigh": 1.3, "knight_fire": 1.2,
       "knight_woodsmash": 0.8, "knight_wallboom": 1.3, "knight_rubble": 1.2, "knight_skid": 0.6, "knight_ting": 0.5,
       "knight_bonk": 0.7}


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
    end = min(len(mono), (b + 1) * win, start + int(CAP[name] * rate))
    out = mono[start:end].copy()
    fi = min(len(out), int(rate * 0.002))
    fo = min(len(out), int(rate * 0.08))
    out[:fi] *= np.linspace(0, 1, fi)
    out[-fo:] *= np.linspace(1, 0, fo)
    return out * (PEAK / max(1e-6, float(np.abs(out).max())))


for path in sorted(glob.glob(os.path.join(SRC, "knight_*.mp3"))):
    name = os.path.splitext(os.path.basename(path))[0]
    sound = aud.Sound(path)
    rate = int(sound.specs[0])
    data = np.asarray(sound.data(), dtype=np.float32)
    mono = data.mean(axis=1)
    out = cut(name, mono, rate)
    with wave.open(os.path.join(DST, name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes((np.clip(out, -1, 1) * 32767).astype("<i2").tobytes())
    rms = float(np.sqrt(np.mean(out ** 2)))
    print("SFX %-22s %.2f s rate %d (take %.2f s, raw peak %.2f, rms %.2f)" % (
        name, len(out) / rate, rate, len(data) / rate, float(np.abs(data).max()), rms))

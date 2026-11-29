# Turns the ElevenLabs takes in ArtSource/Emotes/Rook/Sfx/rook_*.mp3 into the game's clips
# Assets/Resources/Emotes/Sfx/rook_*.wav: mono, 16-bit, 44.1 kHz, no leading silence (the cue plays on the hit),
# one event only where the take holds several, capped to the room the emote's timeline gives it, peak 0.9.
# Loudness per cue is set in RookEmotePlayer.Cues, not here. Same method as Queen/process_sfx.py.
#
#   blender -b --factory-startup --python ArtSource/Emotes/Rook/process_sfx.py
#
# Takes: ElevenLabs Sound Effects v3, flow "Rook emote SFX R948" (9r87WGO65YZzFKxfX5yV), prompts in Sfx/prompts.md.
import aud, glob, os, wave
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
SRC = os.path.join(HERE, "Sfx")
DST = os.path.join(REPO, "Assets", "Resources", "Emotes", "Sfx")
PEAK = 0.9

# Takes that may hold several hits: keep only the loudest event (and its tail).
ONE = {"cute_bonk", "cute_brace", "cute_land", "thud", "slam", "flag", "clang", "clank", "tok", "tick", "crack", "snap", "drum", "cannon", "bigcannon",
       "hop", "boing", "brickpop", "poof"}
# Longest a clip may be, seconds.
CAP = {"cute_tumble": 1.4, "cute_drop": 0.6, "cute_loose": 0.5, "cute_scoot": 0.5, "cute_brace": 0.4, "cute_bonk": 0.4, "cute_land": 0.9, "cute_rise": 0.8, "cute_sink": 0.8,
       "grind": 0.5, "slide": 0.5, "thud": 0.6, "slam": 1.3, "rumble": 0.8, "flag": 0.6, "flutter": 0.9,
       "chain": 0.5, "clang": 1.2, "clank": 0.5, "tok": 0.45, "tick": 0.2, "brickpop": 0.4, "poof": 0.6,
       "crack": 0.55, "crackle": 0.75, "crumble": 1.5, "snap": 0.18, "sparkle": 0.9, "kettle": 1.25, "drum": 0.55,
       "cannon": 0.9, "bigcannon": 2.4, "fuse": 0.68, "whistle": 0.45, "firework": 1.5, "rattle": 0.4, "spin": 1.15,
       "hop": 0.35, "whoosh": 0.5, "boing": 0.7, "sigh": 0.8}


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
        while a > 0 and env[max(0, a - quiet):a].max() > peak * 0.05:
            a -= 1
        b = top
        while b < len(env) - 1 and env[b + 1:b + 1 + quiet].max() > peak * 0.03:
            b += 1
        b = min(len(env), b + int(0.2 / 0.005))        # keep a little of the tail
    else:
        on = np.nonzero(env > peak * 0.04)[0]
        a = int(on[0])
        b = min(len(env), int(on[-1]) + int(0.15 / 0.005))
    start = max(0, a * win - int(rate * 0.004))
    end = min(len(mono), (b + 1) * win, start + int(CAP[name] * rate))
    out = mono[start:end].copy()
    fi = min(len(out), int(rate * 0.002))
    fo = min(len(out), int(rate * min(0.15, CAP[name] * 0.25)))
    out[:fi] *= np.linspace(0, 1, fi)
    out[-fo:] *= np.linspace(1, 0, fo)
    return out * (PEAK / max(1e-6, float(np.abs(out).max()))), start / rate


for path in sorted(glob.glob(os.path.join(SRC, "rook_*.mp3"))):
    name = os.path.splitext(os.path.basename(path))[0][len("rook_"):]
    sound = aud.Sound(path)
    rate = int(sound.specs[0])
    data = np.asarray(sound.data(), dtype=np.float32)
    mono = data.mean(axis=1)
    out, skipped = cut(name, mono, rate)
    with wave.open(os.path.join(DST, "rook_" + name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes((np.clip(out, -1, 1) * 32767).astype("<i2").tobytes())
    # how loud the clip is on average against its peak: a very low number is mostly quiet with one spike
    rms = float(np.sqrt(np.mean(out ** 2)))
    print("SFX %-10s %.2f s (take %.2f s, raw peak %.2f, cut from %.2f s, rms %.2f, rate %d)"
          % (name, len(out) / rate, len(mono) / rate, float(np.abs(mono).max()), skipped, rms, rate))

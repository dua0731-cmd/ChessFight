# R1003 (12-04): the hinged royal vault door's sounds. Turns the ElevenLabs takes in Sound/takes/<Take>_<n>.mp3 into
# Assets/Resources/RoyalVaultSfx/<Clip>.wav (mono, 16-bit, 44.1 kHz, peak 0.891 like the other Rv clips), the take
# picked per clip in CLIPS (game clip: take name, take number). No shut take came as a groan then a boom (all four boom
# at once), so the shutting swing is a second swing groan (RvDoorClose) and RvDoorShut the boom alone.
# Leading silence cut (the cue plays on the door's beat), a short fade at the end, CAP the longest. Prints each clip's
# length, its loudest hit and its last strong hit (s into the clip - the beats RoyalVaultShow.Devices lines up with the
# door: the bolts drawn, the slam, the bolts home) and an AudioSource volume that puts it at the old door's loudness
# (RoyalVaultShow.Volume).
#
#   blender -b --factory-startup --python ArtSource/PawnRush/RoyalVaultModels/Sound/door_sfx.py [-- all]
#   "-- all": every take, written to Sound/takes/wav/ to compare, not into the game.
import aud, glob, os, sys, wave
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", "..", "..", ".."))
SRC = os.path.join(HERE, "takes")
DST = os.path.join(REPO, "Assets", "Resources", "RoyalVaultSfx")
PEAK = 0.891
TARGET_DB = -20.1      # the old RvDoorShut's loudness at its volume (-18.2 dB rms x 0.801)
CLIPS = {"RvDoorUnlock": ("RvDoorUnlock", 1), "RvDoorOpen": ("RvDoorOpen", 1), "RvDoorClose": ("RvDoorOpen", 4),
         "RvDoorShut": ("RvDoorShut", 3), "RvDoorLock": ("RvDoorLock", 2)}
CAP = {"RvDoorUnlock": 1.6, "RvDoorOpen": 2.6, "RvDoorClose": 2.6, "RvDoorShut": 2.2, "RvDoorLock": 1.4}
GATE = {"RvDoorOpen": .03, "RvDoorClose": .03}   # a groan swells in: start where it is heard, not where it is loud


def envelope(mono, rate):
    win = int(rate * .005)
    return win, np.array([np.abs(mono[i:i + win]).max() for i in range(0, len(mono), win)])


def cut(name, mono, rate):
    win, env = envelope(mono, rate)
    peak = env.max()
    on = np.nonzero(env > peak * GATE.get(name, .08))[0]
    start = max(0, int(on[0]) * win - int(rate * .004))
    end = min(len(mono), (int(on[-1]) + 1) * win + int(rate * .15), start + int(CAP.get(name, 3.) * rate))
    out = mono[start:end].copy()
    fi, fo = int(rate * .002), min(len(out), int(rate * .12))
    out[:fi] *= np.linspace(0, 1, fi)
    out[-fo:] *= np.linspace(1, 0, fo)
    out *= PEAK / max(1e-6, float(np.abs(out).max()))
    _, e = envelope(out, rate)
    hit = float(np.argmax(e)) * .005
    last = float(np.nonzero(e > e.max() * .7)[0][-1]) * .005
    rms = 20 * np.log10(float(np.sqrt(np.mean(out ** 2))) + 1e-9)
    vol = min(1., 10 ** ((TARGET_DB - rms) / 20))
    return out, hit, last, rms, vol


def write(path, out, rate):
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes((np.clip(out, -1, 1) * 32767).astype("<i2").tobytes())


every = "all" in sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else False
if every:
    jobs = [(os.path.splitext(os.path.basename(p))[0].rsplit("_", 1)[0], p) for p in sorted(glob.glob(os.path.join(SRC, "RvDoor*_*.mp3")))]
else:
    jobs = [(name, os.path.join(SRC, "%s_%d.mp3" % take)) for name, take in CLIPS.items()]
for name, path in jobs:
    stem = os.path.splitext(os.path.basename(path))[0]
    sound = aud.Sound(path)
    rate = int(sound.specs[0])
    data = np.asarray(sound.data(), dtype=np.float32)
    out, hit, last, rms, vol = cut(name, data.mean(axis=1), rate)
    if rate != 44100:
        print("WARNING", stem, "rate", rate)
    if every:
        os.makedirs(os.path.join(SRC, "wav"), exist_ok=True)
        write(os.path.join(SRC, "wav", stem + ".wav"), out, rate)
    else:
        write(os.path.join(DST, name + ".wav"), out, rate)
    print("SFX %-13s %-15s %.2f s  loudest %.2f s  last hit %.2f s  rms %.1f dB  vol %.3f" % (name, stem, len(out) / rate, hit, last, rms, vol))

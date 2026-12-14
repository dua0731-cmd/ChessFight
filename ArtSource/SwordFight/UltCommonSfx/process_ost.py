# R1028: turns the picked take raw/OST_1.mp3 (user 12-08 "1": the stitched cue, see prompts.md round 5) into the game's
# two clips in Assets/Resources/SwordFightUltSfx: UltCommonRise.wav (0 - 5.9 s: the cast blast, the night's four rising
# drops, the aura bed and its pulses; played at the key) and UltCommonLift.wav (5.9 s - end: the final hit and the night
# lifting; played when the night starts to go, PawnRushSkillFx.SwordLook.cs). Stereo, 16-bit, 44.1 kHz, both at the same
# gain so they join: the cue's loudest 0.3 s at -16 dBFS RMS, peaks at most 0.95.
#
#   blender -b --factory-startup --python ArtSource/SwordFight/UltCommonSfx/process_ost.py
import aud, os, wave
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
SRC = os.path.join(HERE, "raw", "OST_1.mp3")
DST = os.path.join(REPO, "Assets", "Resources", "SwordFightUltSfx")
SPLIT = 5.9          # s: where the rise ends and the lift begins (just before the 6 s final hit)
TARGET_DB = -16.0
PEAK = 0.95

sound = aud.Sound(SRC)
rate = int(sound.specs[0])
data = np.asarray(sound.data(), dtype=np.float32)
if data.ndim == 1:
    data = np.stack([data, data], axis=1)
data = data[:, :2]

win = int(rate * 0.3)
power = np.convolve((data ** 2).mean(axis=1), np.ones(win) / win, mode="valid")
rms = float(np.sqrt(power.max()))
gain = min(10 ** (TARGET_DB / 20) / max(rms, 1e-6), PEAK / float(np.abs(data).max()))
data = data * gain

cut = int(SPLIT * rate)
rise, lift = data[:cut].copy(), data[cut:].copy()
fo = int(rate * 0.25)                          # the rise's own end, for an ult that outlasts it
rise[-fo:] *= np.linspace(1, 0, fo)[:, None]
fi = int(rate * 0.004)                         # no click where the lift starts
lift[:fi] *= np.linspace(0, 1, fi)[:, None]
on = np.nonzero(np.abs(lift).max(axis=1) > 10 ** (-60 / 20))[0]
lift = lift[:on[-1] + 1] if on.size else lift

os.makedirs(DST, exist_ok=True)
for name, clip in (("UltCommonRise", rise), ("UltCommonLift", lift)):
    with wave.open(os.path.join(DST, name + ".wav"), "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes((np.clip(clip, -1, 1) * 32767).astype("<i2").tobytes())
    print("OST %-14s %.2f s, peak %.2f" % (name, len(clip) / rate, float(np.abs(clip).max())))
print("OST gain %.2f (cue loudest 0.3 s was %.1f dB RMS)" % (gain, 20 * np.log10(max(rms, 1e-9))))

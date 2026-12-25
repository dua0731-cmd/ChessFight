"""Packs finished sounds of the rook rampart for the game (R1153; the list: Docs/PawnRush/PAWN_RUSH_ROOK_RAMPART_SFX.md).

python3 pack.py <folder of finished WAVs> <the zip to write>

Every file is named as RookRampartSound.cs names the sound, a 1, 2 or 3 behind it for several takes. How loud each is heard and where its
blow falls are the game's to measure, so a file goes in as it is: this script only refuses what the game would not play (a name it does
not know, stereo, silence, clipping, a loop that does not close) or nobody would hear (nearly all of it too deep: the game measures every
pitch alike, the ear does not), writes the .meta beside each (mono, PCM, preloaded, not normalised, as the other maps' sounds) and packs
them as Assets/Resources/RookRampartSfx/... for join/pc/rampart_pass.ps1 (-Run put takes pass<N>_*.zip).
"""

import hashlib
import os
import re
import sys
import wave
import zipfile

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "../../../.."))
FOLDER = "Assets/Resources/RookRampartSfx"
CODE = "Assets/Scripts/PawnRush/RookRampartSound.cs"
TEMPLATE = "Assets/Resources/RoyalClockTowerSfx/CtTick.wav.meta"
FOLDER_META = "fileFormatVersion: 2\nguid: {guid}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"


def guid(path):
    return hashlib.md5(("chessfight:" + path).encode()).hexdigest()


def known(root=ROOT):
    """name -> whether it is a loop, out of the code's own table"""
    code = open(os.path.join(root, CODE), encoding="utf-8").read()
    return {n: kind == "Loop" for n, kind in re.findall(r'\{ "(Rr\w+)", (Blow|Run|Loop)\(', code)}


def read(path):
    with wave.open(path) as w:
        assert w.getsampwidth() == 2, "not 16 bit"
        x = np.frombuffer(w.readframes(w.getnframes()), "<i2").reshape(-1, w.getnchannels()) / 32768
        return x, w.getframerate()


def db(v):
    return 20 * np.log10(max(float(v), 1e-9))


DEEP = 13  # dB: the loudest file that still counts as heard loses 12 (the knight's landing, a low thud)


def lost(y, rate):
    """how much quieter the ear takes a sound than its plain level says (dB, A-weighting)"""
    f = np.fft.rfftfreq(len(y), 1 / rate)
    s = np.abs(np.fft.rfft(y)) ** 2
    a = 1.2589 * 12194**2 * f**4 / ((f**2 + 20.6**2) * np.sqrt((f**2 + 107.7**2) * (f**2 + 737.9**2)) * (f**2 + 12194**2))
    return 10 * np.log10(max(s.sum(), 1e-12) / max((s * a * a).sum(), 1e-12))


def faults(name, x, rate, loop):
    out = []
    if x.shape[1] != 1:
        out.append(f"{x.shape[1]} channels")
    y = x[:, 0]
    if db(np.sqrt((y * y).mean())) < -60:
        out.append("silent")
    if (np.abs(y) > 0.999).sum() > 3:
        out.append("clips")
    if rate not in (44100, 48000):
        out.append(f"{rate} Hz")
    if lost(y, rate) > DEEP:
        out.append(f"too deep to be heard ({lost(y, rate):.0f} dB quieter to the ear than it measures)")
    if loop:
        k = max(1, rate // 50)
        step = abs(db(np.sqrt((y[-k:] ** 2).mean())) - db(np.sqrt((y[:k] ** 2).mean())))
        if step > 9:
            out.append(f"the loop's ends differ by {step:.0f} dB")
    else:
        loud = np.abs(y) > np.abs(y).max() * 0.05
        if loud.argmax() / rate > 0.25:
            out.append(f"starts {loud.argmax() / rate:.2f} s late")
    return out


def main(source, target):
    names = known()
    assert len(names) == 36, len(names)
    meta = open(os.path.join(ROOT, TEMPLATE), encoding="utf-8").read()
    files, bad = [], 0
    for f in sorted(os.listdir(source)):
        if not f.endswith(".wav"):
            continue
        name = re.sub(r"[123]$", "", f[:-4])
        if name not in names:
            print("REFUSED", f, "- the game knows no such sound")
            bad += 1
            continue
        x, rate = read(os.path.join(source, f))
        said = faults(name, x, rate, names[name])
        print(
            ("LOOK AT " if said else "ok      ")
            + f"{f:24s} {len(x) / rate:5.2f} s  peak {db(np.abs(x).max()):5.1f} dB  {'loop' if names[name] else ''}  {', '.join(said)}"
        )
        files.append(f)
    if bad:
        raise SystemExit(f"{bad} files refused, nothing packed")
    with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED) as z:
        z.writestr(FOLDER + ".meta", FOLDER_META.format(guid=guid(FOLDER)))
        for f in files:
            path = f"{FOLDER}/{f}"
            z.write(os.path.join(source, f), path)
            z.writestr(path + ".meta", re.sub(r"(?m)^guid: \w+", "guid: " + guid(path), meta))
    takes = {re.sub(r"[123]$", "", f[:-4]) for f in files}
    print(f"{len(files)} files of {len(takes)} sounds in {target}; still borrowed: {', '.join(n for n in names if n not in takes)}")


if __name__ == "__main__":
    main(*sys.argv[1:3])

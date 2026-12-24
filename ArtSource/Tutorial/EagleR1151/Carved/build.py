"""Builds the third royal eagle's game files from main's eagle (R1105): python build.py

Needs bpy, numpy, scipy, scikit-image, numba and Pillow, and main's files in <work>/source (work.py). They are in the history:
  for f in Models/TU_Eagle.fbx Textures/TU_EagleCarved_BaseColor.png Textures/TU_EagleCarved_Normal.png Textures/TU_EagleCarved_MetalSmooth.png; do
    git show 60c97d59:Assets/Art/Tutorial/$f | git lfs smudge > <work>/source/$(basename $f); done"""

import subprocess
import sys
import time

import work

STEPS = (
    "load",  # main's eagle out of its FBX
    "lines",  # where its carved feathers part
    "wings",  # the skin cut there
    "faces_cut",  # the eyes and the mouth cut out
    "sheet",  # the textures: the moving parts' colours in the free strip
    "bird",  # the feathers' hidden blades, the eyes, lids and mouth, and which bone each point follows
    "export",  # the game's files
)


def main():
    for step in STEPS:
        t = time.time()
        subprocess.run([sys.executable, f"{work.HERE}/{step}.py"], check=True)
        print(f"-- {step} {time.time() - t:.0f} s", flush=True)


if __name__ == "__main__":
    main()

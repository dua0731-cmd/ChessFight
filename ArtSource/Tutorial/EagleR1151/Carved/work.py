"""Where the third royal eagle's files are (R1151, dy 2026-12-24): these scripts, the rig's scripts next door, and a work folder
outside the repository (EAGLE_WORK, /tmp/eagle_carved if it is not set).

<work>/source   main's eagle (R1105) as it was: TU_Eagle.fbx and TU_EagleCarved_{BaseColor,Normal,MetalSmooth}.png
<work>/sheet    the new textures (sheet.py)
<work>/out      what goes into the game (export.py)
"""

import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
RIG = os.path.dirname(HERE)  # shapes.py, pose.py, rlib.py
WORK = os.path.abspath(os.environ.get("EAGLE_WORK", "/tmp/eagle_carved"))
SOURCE, SHEET, OUT = (os.path.join(WORK, n) for n in ("source", "sheet", "out"))
for p in (RIG, HERE):
    if p in sys.path:
        sys.path.remove(p)
    sys.path.insert(0, p)
for p in (SOURCE, SHEET, OUT):
    os.makedirs(p, exist_ok=True)


def at(name):
    """A file in the work folder."""
    return os.path.join(WORK, name)

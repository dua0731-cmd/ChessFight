"""Where things are: the repository, and a work folder outside it (the pieces' files, what is made of them on the way, pictures to look at).

The generated pieces are not in the repository. The work folder holds
    glb/<piece>.glb        what ../local3d makes of a piece's picture (stage 3 to 5 of ../PLAN.md)
    sheet/<material>.jpg   the material sheets
    view/<name>.jpg        the views through the windows
    grey/                  the grey box, dumped by ../grey/build.sh
"""

import os
import subprocess
import sys

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.environ.get("RW_REPO")  # another folder to write into, laid out like the repository
if not REPO:
    REPO = subprocess.run(["git", "-C", HERE, "rev-parse", "--show-toplevel"], capture_output=True, check=True, text=True).stdout.strip()
WORK = os.environ.get("RW_WORK", os.path.join(os.path.expanduser("~"), "wardrobe_work"))
GLB, SHEETS, VIEWS, GREY = (os.path.join(WORK, n) for n in ("glb", "sheet", "view", "grey"))
OUT = os.path.join(WORK, "out")
os.makedirs(OUT, exist_ok=True)

# the rampart's helpers for soups of triangles and for reducing and baking (soup.py, parts.py, light.py), under their own names
RAMPART = os.path.join(HERE, "..", "..", "RookRampartModels", "join")
if RAMPART not in sys.path:
    sys.path.append(RAMPART)


def out(name):
    path = os.path.join(OUT, name)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    return path

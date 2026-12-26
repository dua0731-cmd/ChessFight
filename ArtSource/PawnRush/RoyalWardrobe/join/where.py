"""Where things are: the repository, and a work folder outside it (the pieces' files, what is made of them on the way, pictures to look at).

The generated pieces are not in the repository. The work folder (RW_WORK) holds
    glb/<piece>_<take>_<kit>.glb   what the local 3D kit makes of a piece's picture (../orders)
    sheet/<material>.png           the material sheets
    grey/                          the grey box, dumped by ../grey/build.sh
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
GLB, SHEETS, GREY, FLECKS = (os.path.join(WORK, n) for n in ("glb", "sheet", "grey", "flecks"))
OUT = os.path.join(WORK, "game")
os.makedirs(OUT, exist_ok=True)


def out(name):
    path = os.path.join(OUT, name)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    return path

"""Where things are: the repository, a work folder outside it (pictures, cut stones, the built renderer), and the game's own files."""

import os
import subprocess

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.environ.get("RR_REPO")  # another folder to write into, laid out like the repository
if not REPO:
    REPO = subprocess.run(["git", "-C", HERE, "rev-parse", "--show-toplevel"], capture_output=True, check=True, text=True).stdout.strip()
WORK = os.environ.get("RR_WORK", os.path.join(os.path.expanduser("~"), "rampart_work"))
OUT = os.path.join(WORK, "out")
REF = os.path.join(WORK, "ref")
os.makedirs(OUT, exist_ok=True)
os.makedirs(REF, exist_ok=True)


def out(name):
    return os.path.join(OUT, name)


def asset(path):
    """A file of the game (path from the repository's root) as a real file: pulled out of LFS when the checkout only holds its pointer."""
    here = os.path.join(REPO, path)
    if os.path.getsize(here) > 500:
        return here
    dst = os.path.join(REF, os.path.basename(path))
    if not os.path.exists(dst):
        git = ["git", "-C", REPO, "lfs"]
        subprocess.run(git + ["fetch", "origin", "main", "--include=" + path], check=True, capture_output=True)
        with open(here, "rb") as f:
            real = subprocess.run(git + ["smudge"], stdin=f, capture_output=True, check=True).stdout
        with open(dst + str(os.getpid()), "wb") as f:
            f.write(real)
        os.replace(f.name, dst)  # two runs at once must not see half a file
    return dst

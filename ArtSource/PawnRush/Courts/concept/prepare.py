"""Lay out the painting folder on the PC: orders, prompts and reference pictures, all read out of git without touching the working copy.

python prepare.py <repository> <painting folder> [<revision>]
"""

import os
import shutil
import subprocess
import sys

CONCEPT = "ArtSource/PawnRush/Courts/concept"
REVEAL = "Assets/Resources/Loading/CourseReveal"


def git(repo, *args, data=None):
    return subprocess.run(["git", "-C", repo, *args], input=data, capture_output=True, check=True).stdout


def main(repo, out, rev="origin/claude/project-thread-qddmtj"):
    for sub in ("ref", "prompts", "out"):
        os.makedirs(os.path.join(out, sub), exist_ok=True)
    for path in git(repo, "ls-tree", "-r", "--name-only", rev, CONCEPT).decode().split():
        rel = path[len(CONCEPT) + 1:]
        data = git(repo, "show", f"{rev}:{path}")
        if rel.endswith(".img"):  # a look sheet: a plain JPEG kept out of the large-file store
            rel = rel[:-4] + ".jpg"
        target = os.path.join(out, rel)
        os.makedirs(os.path.dirname(target), exist_ok=True)
        with open(target, "wb") as f:
            f.write(data)
    for path in git(repo, "ls-tree", "--name-only", rev, REVEAL + "/").decode().split():
        if not path.endswith(".jpg"):
            continue
        data = git(repo, "show", f"{rev}:{path}")
        if data.startswith(b"version https://git-lfs"):
            data = git(repo, "lfs", "smudge", data=data)
        with open(os.path.join(out, "ref", os.path.basename(path)), "wb") as f:
            f.write(data)
        print(os.path.basename(path), len(data))
    subprocess.run([sys.executable, os.path.join(out, "orders.py")], check=True)
    print("free on C: %.1f GB" % (shutil.disk_usage(out).free / 1e9))


if __name__ == "__main__":
    main(*sys.argv[1:])

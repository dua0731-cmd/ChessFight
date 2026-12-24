"""The bird's bones for the harness, one a line: name parent x y z (in the root's space as Unity reads the file: x mirrored)."""

import os
import sys

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import work
import carved_gen as G

bones, lines, done = G.all_bones(), [], set()


def add(name):
    if name in done:
        return
    head, _, parent = bones[name]
    if parent:
        add(parent)
    done.add(name)
    lines.append(f"{name} {parent or '-'} {-head[0]:.6f} {head[1]:.6f} {head[2]:.6f}")


for n in bones:
    add(n)
os.makedirs(work.at("gamepose"), exist_ok=True)
with open(work.at("gamepose/skel.txt"), "w") as f:
    f.write("\n".join(lines))

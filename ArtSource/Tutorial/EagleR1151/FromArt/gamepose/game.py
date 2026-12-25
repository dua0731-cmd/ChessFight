"""The harness' input and output (run.sh): python game.py skel <folder> writes the bird's bones for it; Poses reads what the game's code made of them, as
pose2.py's {bone: (J, A, P)}: a point p of a bone at rest goes to P + A (p - J), in Blender's axes (the ground z = 0 stays the game's y = 0)."""

import json
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import rig2 as G

ROOT = np.diag([-1.0, 1, 1])  # the model at rest -> the space of its root in Unity (the file's node comes in turned back: Blender's axes, x mirrored)
WORLD = np.array([[-1.0, 0, 0], [0, 0, -1], [0, 1, 0]])  # Unity's world -> Blender's axes


def skeleton(folder):
    """One bone a line, parents first: name parent, its joint, the way it goes from there."""
    lines = []
    for name, (head, tail, parent) in G.BONES.items():
        d = (tail - head) / np.linalg.norm(tail - head)
        assert parent is None or any(x.startswith(parent + " ") for x in lines), name
        lines.append(" ".join([name, parent or "-", *(f"{x:.6f}" for x in (*ROOT @ head, *ROOT @ d))]))
    os.makedirs(folder, exist_ok=True)
    open(os.path.join(folder, "skel.txt"), "w").write("\n".join(lines))


def turn(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


class Poses:
    def __init__(self, path):
        self.all = json.load(open(path))
        self.way = {n: (t - h) / np.linalg.norm(t - h) for n, (h, t, _) in G.BONES.items()}

    def __getitem__(self, name):
        out = {}
        for n, q in self.all[name]["bones"].items():
            d = self.way[n]
            out[n] = (G.BONES[n][0], WORLD @ turn(q[:4]) @ ROOT @ (np.eye(3) + (q[7] - 1) * np.outer(d, d)), WORLD @ np.array(q[4:7]))
        return out


if __name__ == "__main__":
    skeleton(sys.argv[2])

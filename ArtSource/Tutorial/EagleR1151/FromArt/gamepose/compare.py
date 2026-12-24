"""The plain poses of poses.json (their names begin with =) against pose2.py given the same numbers: how far off a bone is turned (degrees), placed (mm) and
stretched at most; for a face and the slow glare the face's bones and the ridges' pads as well (the crest never keeps still in the game, a dazed eye rolls: left out)."""

import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import game
import pose as Q
import pose2 as P

OWN = ("Eye", "Lid", "Brow", "Mouth", "Crest", "Jaw", "Medal")


def wear(b, name):
    """The face of a pose called =face_<name>... or =glare_<seconds>, put into the numbers; what to leave out then."""
    what, _, which = name[1:].partition("_")
    if what == "glare":
        face, shut = P.glare(float(which))
    else:
        face, shut = P.FACES[which.split("_")[0]], 0.0
    for k, x in face.items():
        b["f_" + k] += x
    for s in "LR":
        lid, under = (b["f_" + k] + b[f"f_{k}{s}"] for k in ("lid", "under"))
        b["f_lid" + s] += (62 - lid) * shut
        b["f_under" + s] += (max(under, 14) - under) * shut
    return ("Crest", "Medal") + (("Eye", "LidUp_R") if which.startswith("dazed") else ())


def main(folder):
    poses = game.Poses(os.path.join(folder, "poses.json"))
    worst = np.zeros(3)
    for name in poses.all:
        if name[0] != "=":
            continue
        numbers = poses.all[name]["b"]
        b = Q.Bird()
        for k, x in numbers.items():
            b[k] = x
        for s in "LR":
            b["flex" + s] = {i: -b["load"] * (25 - 20 * i / 8) for i in range(9)}
        leave = wear(b, name) if name.startswith(("=face", "=glare")) else OWN
        mine, theirs, off = P.solve(b), poses[name], []
        pads = np.abs(np.array(P.PADS) - np.array(poses.all[name]["pads"]) / 100).max()
        for n in mine:
            if n.startswith(leave):
                continue
            (_, A, X), (_, E, Y) = mine[n], theirs[n]
            long = lambda M: np.linalg.norm(M @ poses.way[n])
            U, V = (np.linalg.svd(M) for M in (A, E))
            R = (U[0] @ U[2]).T @ (V[0] @ V[2])
            off.append((np.degrees(np.arccos(np.clip((np.trace(R) - 1) / 2, -1, 1))), np.linalg.norm(X - Y) * 1000, abs(long(A) - long(E)), n))
        a = [max(off, key=lambda q: q[i]) for i in range(3)]
        worst = np.maximum(worst, [a[i][i] for i in range(3)])
        print(f"{name:18s} turn {a[0][0]:.3f} ({a[0][3]}), place {a[1][1]:.2f} mm ({a[1][3]}), length {a[2][2]:.4f} ({a[2][3]})" + (f", pads {pads:.3f}" if leave is not OWN else ""))
    print("worst", worst.round(3))


if __name__ == "__main__":
    main(sys.argv[1])

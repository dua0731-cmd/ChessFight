"""How low the bird's parts reach (m): python low.py <folder> intro/i 236 400 4 through the frames of a run, python low.py <folder> stand board ... in single poses"""

import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.dirname(HERE), HERE]
import pose2 as P
import shots

KIND = {"Head": "head", "Torso": "body", "LegL": "legL", "LegR": "legR", "Medal": "medal", "Ball": "body", "Collar": "body", "WingL": "wingL", "WingR": "wingR"}


def main():
    folder, names = sys.argv[1], sys.argv[2:]
    if len(names) == 4 and names[1].isdigit():
        names = [names[0] + str(k) for k in range(int(names[1]), int(names[2]) + 1, int(names[3]))]
    bird = P.bird()
    parts = {}
    for i, t in enumerate(bird["tags"]):
        if str(t) in KIND:
            parts.setdefault(KIND[str(t)], []).append(np.unique(bird["f"][bird["tag"] == i]))
    parts = {k: np.concatenate(x) for k, x in parts.items()}
    print(f"{'':16s}middle" + "".join(f"{k:>8s}" for k in parts))
    for k in names:
        fr = shots.poses(folder, k)
        v = P.skin(fr)[0]
        print(f"{k:16s}{fr['Body'][2][2]:6.2f}" + "".join(f"{v[i, 2].min():8.3f}" for i in parts.values()))


if __name__ == "__main__":
    main()

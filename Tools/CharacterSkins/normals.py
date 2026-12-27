"""The shading of new skin: soft across it, crisp where it folds sharply."""
import numpy as np

CRISP = 30.          # degrees between two faces from which their edge stays an edge (the game's GameCharacters.SmoothAngle)


def unit(a):
    return a / np.maximum(1e-20, np.linalg.norm(a, axis=-1, keepdims=True))


def corner_normals(points, faces):
    """For each face one normal at every corner."""
    points = np.asarray(points, float)
    big = np.array([np.cross(p[1:-1] - p[0], p[2:] - p[0]).sum(0) for p in (points[list(f)] for f in faces)])      # as long as the
    way = unit(big)                                                                                                # face is large
    start = np.r_[0, np.cumsum([len(f) for f in faces])]
    group = list(range(start[-1]))

    def root(c):
        while group[c] != c:
            group[c] = group[group[c]]
            c = group[c]
        return c

    sides = {}
    for i, f in enumerate(faces):
        for k, a in enumerate(f):
            b = f[(k + 1) % len(f)]
            sides.setdefault((min(a, b), max(a, b)), []).append((i, a, start[i] + k, start[i] + (k + 1) % len(f)))
    soft = np.cos(np.radians(CRISP))
    for pair in sides.values():
        if len(pair) == 2 and way[pair[0][0]] @ way[pair[1][0]] >= soft:
            (_, a, here, there), (_, b, begin, end) = pair
            same, across = (begin, end) if a == b else (end, begin)
            group[root(here)] = root(same)
            group[root(there)] = root(across)
    at = np.array([root(c) for c in range(start[-1])])
    total = np.zeros((start[-1], 3))
    np.add.at(total, at, np.repeat(big, np.diff(start), axis=0))
    return np.split(unit(total)[at], start[1:-1])

"""The shading of a body: soft across the skin, crisp where it folds sharply, and hands and boots round all over."""
import numpy as np

CRISP = 30.          # degrees between two faces from which their edge stays an edge (the game's GameCharacters.SmoothAngle)
ROUND, STEPS = 45., 16   # on hands and boots each normal takes on its neighbours', never across a fold this sharp (its Flow)


def unit(a):
    return a / np.maximum(1e-20, np.linalg.norm(a, axis=-1, keepdims=True))


def face_normals(points, faces):
    """Each face's direction, as long as twice its area."""
    out = np.empty((len(faces), 3))
    for i, f in enumerate(faces):
        p = points[list(f)]
        out[i] = np.cross(p[1:-1] - p[0], p[2:] - p[0]).sum(0)
    return out


def corner_normals(points, faces, limb):
    """One normal for each corner, face after face. limb: which points are of a hand or a boot."""
    points = np.asarray(points, float)
    big = face_normals(points, faces)
    way = unit(big)
    start = np.r_[0, np.cumsum([len(f) for f in faces])]
    group = np.arange(start[-1])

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
            (_, a, here, there), (_, b, start_, end_) = pair
            same, across = (start_, end_) if a == b else (end_, start_)
            group[root(here)] = root(same)
            group[root(there)] = root(across)
    at = np.array([root(c) for c in range(start[-1])])
    owner = np.repeat(np.arange(len(faces)), np.diff(start))
    total = np.zeros((start[-1], 3))
    np.add.at(total, at, big[owner])
    total = unit(total)

    corner = np.concatenate([np.asarray(f) for f in faces])
    knots = np.unique(at[limb[corner]])
    if len(knots):
        number = -np.ones(start[-1], int)
        number[knots] = np.arange(len(knots))
        link = [(number[at[c]], number[at[d]]) for pair in sides.values() for _, _, c, d in pair]
        link = np.array([(a, b) for a, b in link if a >= 0 and b >= 0 and a != b])
        now, limit = total[knots], np.cos(np.radians(ROUND))
        for _ in range(STEPS):
            near = (now[link[:, 0]] * now[link[:, 1]]).sum(1) >= limit
            a, b = link[near].T
            more = now.copy()
            np.add.at(more, a, now[b])
            np.add.at(more, b, now[a])
            now = unit(more)
        total[knots] = now
    return total[at]

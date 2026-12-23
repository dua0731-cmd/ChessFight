"""The front of the rampart (its first three walls' worth) out of the generated pieces, on the grey box's own numbers, drawn in the round's light.

    python3 place.py <pieces folder> <picture name> <view> [draft]

Positions and sizes are RookRampartBuilder's; nothing here moves a surface that is walked on. Game frame: x east, y up, z north.
"""

import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(os.path.dirname(HERE), "preview")]
sys.dont_write_bytecode = True
import soup as S  # noqa: E402
import wall as W  # noqa: E402

MOUND = (-30.0, -2.0, 7.5, 16.5, 1.5)  # x0, x1, z0, z1, top; its ramp starts 5 m farther out
LADDERS = [-26.0, -22.0, -18.0, -14.0, -10.0, -6.0]
SEAMS = (0.0, 1.08, 2.36, 3.64, 4.92, 6.2, 7.1, 8.4)  # foot, four courses, collar, merlons
WALLS = {  # name: (outer face from, to, x of the first merlon along it, its last)
    "W": ((-36.0, 16.5), (0.0, 16.5), 0.0),
    "E": ((15.0, 16.5), (36.0, 16.5), 1.0),
    "W wing": ((-66.0, 37.5), (-36.0, 16.5), 2.0),
    "E wing": ((36.0, 16.5), (66.0, 37.5), 2.0),
}
TOWERS = [(-36.0, 21.75, 6.3, 11.0), (36.0, 21.75, 6.3, 11.0), (-66.0, 42.0, 7.5, 12.0), (66.0, 42.0, 7.5, 12.0)]
GATE = (0.0, 15.0, 4.5, 16.5, 8.4)


def ground_height(x, z):
    """the meadow and the bank of earth: soft shoulders, the grey box's top and ramp"""
    x0, x1, z0, z1, top = MOUND
    ramp = np.clip((z - (z0 - 5)) / 5, 0, 1)
    ramp = ramp - 0.05 * np.sin(ramp * 2 * np.pi)  # rounded foot and shoulder, never more than 8 cm off the ramp
    s = lambda t: np.clip(t, 0, 1) ** 2 * (3 - 2 * np.clip(t, 0, 1))  # noqa: E731
    side = s((x - x0 + 0.1) / 0.9) * s((x1 + 0.1 - x) / 0.9)
    wave = 0.035 * np.sin(x * 0.9 + 1.7 * np.sin(z * 0.6)) + 0.03 * np.sin(z * 1.3 + x * 0.35)
    return top * ramp * side + wave * ramp * side


def earth(x, z):
    """1 on the bank and on the way from the entry to it, 0 on the lawn; ragged at its edge"""
    x0, x1, z0, z1, _ = MOUND
    d = np.maximum(np.maximum(x0 - x, x - x1), np.maximum(z0 - 5.2 - z, z - z1 - 2))
    d = d + 0.25 * np.sin(x * 1.7 + 0.6 * np.sin(z * 2.1)) + 0.18 * np.sin(z * 2.6 + x)
    return np.clip(0.5 - d / 0.8, 0, 1)


def at(q, x, y, z, yaw=0.0):
    """a piece to its place in the game, facing south at yaw 0; yaw in degrees, clockwise from above as in Unity"""
    M = S.turn(-yaw).astype(np.float32)
    return S.Soup(q.P @ M.T + np.array([x, y, -z], np.float32), q.N @ M.T, q.UV)


def walk(st, m, name, tile=4.0):
    """the slabs of the wall walk and the wall's inner face, plain planes with the slab picture on them"""
    p, q, _ = WALLS[name]
    length, yaw = along(p, q)
    P = np.array([(x, 6.01, -z) for z in (1.35, 10.5) for x in (0, length)] + [(x, y, -10.5) for y in (6.01, -0.5) for x in (0, length)], np.float32)
    T = np.array([(0, 1, 3), (0, 3, 2), (5, 4, 6), (5, 6, 7)])
    uv = np.concatenate([np.stack([P[:4, 0], P[:4, 2]], 1), np.stack([P[4:, 0], P[4:, 1]], 1)]) / tile
    st.S.add(P @ S.turn(-yaw).astype(np.float32).T + np.array([p[0], 0, -p[1]], np.float32), T, m, UV=uv)


def along(p, q):
    """length and yaw of a wall whose outer face runs from p to q (seen from outside: left to right)"""
    d = np.array(q) - np.array(p)
    return float(np.hypot(*d)), float(np.degrees(np.arctan2(-d[1], d[0])))


def curtain(parts, name, seed, mound=True):
    """the outside of one curtain wall in its place: foot roll, four courses, collar, merlons"""
    p, q, first = WALLS[name]
    length, yaw = along(p, q)
    rng = np.random.default_rng(seed)
    both = lambda a: a + [r.turned() for r in a]  # noqa: E731
    rows, used, below = [], [], ()
    x0, x1 = -0.3, length + 0.3  # the ends lie inside the towers and the gate
    foot = both(parts["foot"])
    on_bank = name == "W" and mound
    laid, below, _ = W.lay(foot, x0, x1, (), (), rng)
    rows.append((laid, SEAMS[2] - SEAMS[1] if on_bank else 0.0))  # on the bank the foot roll takes the lowest course's place, a hand deep in the earth
    for i in range(1 if on_bank else 0, 4):
        laid, below, mine = W.lay(both(parts["courses"]), x0, x1, below, used, rng)
        used = (used + mine)[-60:]
        rows.append((laid, SEAMS[1 + i]))
    laid, _, _ = W.lay(both(parts["collar"]), x0, x1, below, (), rng)
    rows.append((laid, SEAMS[5]))
    s = W.build(rows, x0, x1)
    last = -1
    for x in np.arange(first, length + 0.01, 4.0):
        k = int(rng.choice([j for j in range(2 * len(parts["merlons"])) if j != last]))
        m, last = parts["merlons"][k // 2], k
        m = m.mirrored() if k % 2 else m
        s = s + S.Soup(m.P + np.array([x, SEAMS[6], 0], np.float32), m.N, m.UV)
    # x along the wall from p, z = 0 its outer face
    c = at(s, 0, 0, 0, yaw)
    c.P = c.P + np.array([p[0], 0, -p[1]], np.float32)
    return c

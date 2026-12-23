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


def along(p, q):
    """length and yaw of a wall whose outer face runs from p to q (seen from outside: left to right)"""
    d = np.array(q) - np.array(p)
    return float(np.hypot(*d)), float(np.degrees(np.arctan2(-d[1], d[0])))

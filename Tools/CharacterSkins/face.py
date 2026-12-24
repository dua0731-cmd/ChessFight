"""Eyes, glints and cheeks: thin sheets that lie on the head, flat to the eye, as the game's have always been."""
import json
import os

import numpy as np

from skin import CHEEK, EYE, GLINT, LASH, LEFT, RIGHT

OUTLINES = os.path.join(os.path.dirname(os.path.abspath(__file__)), "outlines.json")
HEIGHT = {CHEEK: .0016, EYE: .0026, LASH: .0031, GLINT: .0038}    # how far each lies off the skin: one over the other
SUNK = .004                                           # how deep a sheet's edge goes into the head


def outline(piece, part, top=np.inf):
    """The game's own shape of a face part on the piece's left: its middle (x, z) and the points round it. Two middles, left and
    right, stand for a part that is not mirrored on the other side: the rook's glints both sit to its left. top: where a crown
    begins that hides what is higher."""
    with open(OUTLINES, encoding="utf-8") as file:
        shape = json.load(file)[piece][part]
    middle, points = np.array(shape["middle"]), np.array(shape["points"])
    points[:, 1] = np.minimum(points[:, 1], top - middle[..., 1].min())
    return middle, points


def oval(width, height, turn, points=24):
    """An oval's outline, turned by that many degrees."""
    t = 2 * np.pi * np.arange(points) / points
    a, b = np.array([np.cos(np.radians(turn)), np.sin(np.radians(turn))]), np.array([-np.sin(np.radians(turn)), np.cos(np.radians(turn))])
    return width * np.cos(t)[:, None] * a + height * np.sin(t)[:, None] * b


class Head:
    """The faces a sheet can lie on, found by looking at the head straight from the front."""

    def __init__(self, points, faces):
        points = np.asarray(points, float)
        triangles = np.array([(f[0], f[k], f[k + 1]) for f in faces for k in range(1, len(f) - 1)])
        a, b, c = (points[triangles[:, k]] for k in range(3))
        way = np.cross(b - a, c - a)
        out = (a + b + c) / 3 * [1, 1, 0]
        way[(way * out).sum(1) < 0] *= -1
        soft = np.zeros_like(points)
        for k in range(3):
            np.add.at(soft, triangles[:, k], way)
        soft /= np.maximum(np.linalg.norm(soft, axis=1, keepdims=True), 1e-12)
        self.a, self.b, self.c = a, b, c
        self.ways = soft[triangles]
        self.size = (b[:, 2] - c[:, 2]) * (a[:, 0] - c[:, 0]) + (c[:, 0] - b[:, 0]) * (a[:, 2] - c[:, 2])

    def at(self, x, z, off):
        """The point of the head that is seen at (x, z), moved off its surface."""
        a, b, c = self.a, self.b, self.c
        with np.errstate(divide="ignore", invalid="ignore"):
            u = ((b[:, 2] - c[:, 2]) * (x - c[:, 0]) + (c[:, 0] - b[:, 0]) * (z - c[:, 2])) / self.size
            v = ((c[:, 2] - a[:, 2]) * (x - c[:, 0]) + (a[:, 0] - c[:, 0]) * (z - c[:, 2])) / self.size
            w = 1 - u - v
            inside = (u > -1e-6) & (v > -1e-6) & (w > -1e-6) & (np.abs(self.size) > 1e-12)
            y = np.where(inside, u * a[:, 1] + v * b[:, 1] + w * c[:, 1], np.inf)
        if not inside.any():
            raise ValueError(f"the head has nothing at {x:.3f}, {z:.3f}")
        i = int(np.argmin(y))
        way = u[i] * self.ways[i, 0] + v[i] * self.ways[i, 1] + w[i] * self.ways[i, 2]
        return np.array([x, y[i], z]) + way / np.linalg.norm(way) * off


def lay(skin, head, stripe, name, middle, shape, weights=lambda z: {"Head": 1.0}):
    """One part on both sides of the face."""
    rings, rim_drop = ((.6, 1), .0004) if stripe in (GLINT, LASH) else ((.4, .75, .94, 1), .0009)
    off = HEIGHT[stripe]
    for side in (LEFT, RIGHT):
        part = name + ("L" if side == LEFT else "R")
        points = shape * [side, 1]
        x, z = middle * [side, 1] if middle.ndim == 1 else middle[0 if side == LEFT else 1]
        put = lambda a, b, lift: skin.point(head.at(x + a, z + b, lift), weights(z + b), part)
        turn = (points[:, 0] * np.roll(points[:, 1], -1) - points[:, 1] * np.roll(points[:, 0], -1)).sum()
        points = points if turn > 0 else points[::-1]
        n, last = len(points), None
        centre = put(0, 0, off)
        for r in rings:
            now = [put(r * a, r * b, off - (rim_drop if r == 1 else 0)) for a, b in points]
            for i in range(n):
                j = (i + 1) % n
                skin.face((centre, now[i], now[j]) if last is None else (last[i], now[i], now[j], last[j]), stripe)
            last = now
        sunk = [put(a, b, -SUNK) for a, b in points]
        for i in range(n):
            j = (i + 1) % n
            skin.face((last[i], sunk[i], sunk[j], last[j]), stripe)

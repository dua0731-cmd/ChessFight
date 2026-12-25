"""New skin for a part of a body: points, faces with their colour, and the thin sheets of a face (eyes, glints, cheeks) that lie on it.
Metres, z up, looking along -y."""
import numpy as np

from fbxbody import CHEEK, EYE, GLINT

LEFT, RIGHT = 1, -1                                   # the side of the body, as x goes
HEIGHT = {CHEEK: .0016, EYE: .0026, GLINT: .0038}     # how far each sheet lies off the skin: one over the other
SUNK = .004                                           # how deep a sheet's edge goes into the skin


class Skin:
    """sheets: for each point the sheet that it is of, (colour, side), or None."""

    def __init__(self):
        self.points, self.sheets, self.faces, self.stripes = [], [], [], []

    def point(self, at, sheet=None):
        self.points.append(np.asarray(at, float))
        self.sheets.append(sheet)
        return len(self.points) - 1

    def face(self, corners, stripe):
        self.faces.append(tuple(corners))
        self.stripes.append(stripe)

    def finish(self):
        self.points = np.array(self.points)
        self.faces = _outward(self.points, self.faces)
        return self


def oval(width, height, turn, points=24):
    """An oval's outline, turned by that many degrees."""
    t, turn = 2 * np.pi * np.arange(points) / points, np.radians(turn)
    return (width * np.cos(t)[:, None] * [np.cos(turn), np.sin(turn)]
            + height * np.sin(t)[:, None] * [-np.sin(turn), np.cos(turn)])


class Front:
    """Faces that a sheet can lie on, found by looking at them straight from the front."""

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
        """The point that is seen at (x, z), moved off the surface."""
        a, b, c = self.a, self.b, self.c
        with np.errstate(divide="ignore", invalid="ignore"):
            u = ((b[:, 2] - c[:, 2]) * (x - c[:, 0]) + (c[:, 0] - b[:, 0]) * (z - c[:, 2])) / self.size
            v = ((c[:, 2] - a[:, 2]) * (x - c[:, 0]) + (a[:, 0] - c[:, 0]) * (z - c[:, 2])) / self.size
            w = 1 - u - v
            inside = (u > -1e-6) & (v > -1e-6) & (w > -1e-6) & (np.abs(self.size) > 1e-12)
            y = np.where(inside, u * a[:, 1] + v * b[:, 1] + w * c[:, 1], np.inf)
        if not inside.any():
            raise ValueError(f"there is no skin at {x:.3f}, {z:.3f}")
        i = int(np.argmin(y))
        way = u[i] * self.ways[i, 0] + v[i] * self.ways[i, 1] + w[i] * self.ways[i, 2]
        return np.array([x, y[i], z]) + way / np.linalg.norm(way) * off


def lay(skin, front, stripe, middle, outline):
    """One sheet on either side of the face. middle: (x, z) on its left; outline: the points round it."""
    rings, rim_drop = {GLINT: ((.6, 1), .0004), CHEEK: ((.4, .75, .94, 1), .0009), EYE: ((.25, .5, .72, .88, .96, 1), .0009)}[stripe]
    off = HEIGHT[stripe]
    for side in (LEFT, RIGHT):
        x, z = np.asarray(middle) * [side, 1]
        points = np.asarray(outline) * [side, 1]
        turn = (points[:, 0] * np.roll(points[:, 1], -1) - points[:, 1] * np.roll(points[:, 0], -1)).sum()
        points = points if turn > 0 else points[::-1]
        put = lambda a, b, lift: skin.point(front.at(x + a, z + b, lift), (stripe, side))
        centre, last = put(0, 0, off), None
        for r in rings:
            now = [put(r * a, r * b, off - (rim_drop if r == 1 else 0)) for a, b in points]
            for i in range(len(points)):
                j = (i + 1) % len(points)
                skin.face((centre, now[i], now[j]) if last is None else (last[i], now[i], now[j], last[j]), stripe)
            last = now
        sunk = [put(a, b, -SUNK) for a, b in points]
        for i in range(len(points)):
            j = (i + 1) % len(points)
            skin.face((last[i], sunk[i], sunk[j], last[j]), stripe)


def _outward(points, faces):
    """Each closed part's faces wound one way, and that way outward."""
    faces = [list(f) for f in faces]
    sides = {}
    for i, f in enumerate(faces):
        for a, b in zip(f, f[1:] + f[:1]):
            sides.setdefault((min(a, b), max(a, b)), []).append(i)
    waiting = set(range(len(faces)))
    while waiting:
        first = waiting.pop()
        part, front = [first], [first]
        while front:
            f = faces[front.pop()]
            for a, b in zip(f, f[1:] + f[:1]):
                for j in sides[(min(a, b), max(a, b))]:
                    if j not in waiting:
                        continue
                    g = faces[j]
                    if (a, b) in zip(g, g[1:] + g[:1]):
                        faces[j] = g[::-1]
                    waiting.remove(j)
                    part.append(j)
                    front.append(j)
        middle = points[[v for i in part for v in faces[i]]].mean(0)
        volume = 0.
        for i in part:
            p = points[faces[i]] - middle
            volume += (p[0] * np.cross(p[1:-1], p[2:])).sum()
        if volume < 0:
            for i in part:
                faces[i] = faces[i][::-1]
    return [tuple(f) for f in faces]

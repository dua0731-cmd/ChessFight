"""A chess piece's skin: points with their bone weights, faces with their colour, and the shapes every piece is built from.

Metres, z up; the piece looks along -y and its left side is +x, which is how the body files are read. A limb is described once,
for the left side: "*Arm" stands for LeftArm there and for RightArm on the other side, where the shape is mirrored.
"""
import numpy as np

BODY, LIMB, EYE, GLINT, CHEEK, LASH = range(6)           # the colour stripes of the characters' atlas (CFCharacter.shader)
AROUND = 32                                  # points in a ring of the body
TUBE = 16                                    # points in a ring of an arm or a boot
CORNERS = np.radians(-135 + 22.5 * np.arange(TUBE))      # where they lie, seen from outside: 0 toward the back, 90 up
DOOR = range(-1, 4), 4                       # what an arm or a leg grows out of: these columns of the body, a little behind the
                                             # middle, and so many rows high
LEFT, RIGHT = 1, -1


def unit(a):
    return np.asarray(a, float) / max(1e-12, np.linalg.norm(a))


def ramp(a, b, x):
    """0 below a, 1 above b, soft at both ends."""
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def blend(a, b, t):
    """Bone weights part of the way from one set to another."""
    out = {}
    for weights, share in ((a, 1 - t), (b, t)):
        for bone, w in weights.items():
            out[bone] = out.get(bone, 0) + w * share
    return {bone: w for bone, w in out.items() if w > 1e-4}


def by_height(table, z):
    """The body's weights at a height, from rows of (height, weights)."""
    heights = [row[0] for row in table]
    if z <= heights[0]:
        return dict(table[0][1])
    if z >= heights[-1]:
        return dict(table[-1][1])
    i = int(np.searchsorted(heights, z)) - 1
    return blend(table[i][1], table[i + 1][1], (z - heights[i]) / (heights[i + 1] - heights[i]))


def upright(hips, waist, chest, head):
    """A piece's bones by height, for the matches: with the hips up to the first height, bent over the waist up to the second, with
    the chest up to the third and with the head from the last on. The game draws a piece smaller than it is here, about the ground
    (RagdollPawn.PieceScale), but on the pawn's joints: its neck joint, .609 up, then lies at .609 / that scale. The head has to
    leave the chest there, over the arms; where it left lower down, the body turned with it past the arms, which hang on the chest,
    and the skin between them was crushed."""
    spine = "Hips", "Spine", "Spine1", "Spine2"
    rows = []
    for t in np.linspace(0, 1, 7):
        k, over = divmod(3 * float(ramp(0, 1, t)), 1)
        k, over = (int(k), over) if k < 3 else (2, 1.0)
        rows.append((hips + (waist - hips) * t, blend({spine[k]: 1.0}, {spine[k + 1]: 1.0}, over)))
    for t in np.linspace(0, 1, 9)[0 if chest > waist else 1:]:
        rows.append((chest + (head - chest) * t, blend({"Spine2": 1.0}, {"Head": 1.0}, float(ramp(0, 1, t)))))
    return rows


def corners(columns, high):
    """CORNERS for an opening of another size than DOOR: along its bottom, up behind, back along its top and down in front."""
    wide = len(columns) - 1
    around = 2 * (wide + high)
    return 2 * np.pi * np.arange(around) / around - np.pi / 2 - np.pi * wide / around


def circle(centre, radius, way=CORNERS):
    """A ring of an arm, which runs along x."""
    return np.asarray(centre) + radius * np.c_[np.zeros(len(way)), np.cos(way), np.sin(way)]


def curve(points, steps):
    """A soft line through points, that many steps from each to the next."""
    p = np.asarray(points, float)
    p = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]])
    out = []
    for a, b, c, d in zip(p, p[1:], p[2:], p[3:]):
        near, far = np.linalg.norm(c - b) / np.linalg.norm(b - a), np.linalg.norm(c - b) / np.linalg.norm(d - c)
        begin, end = ((b - a) * near + (c - b)) / 2, ((c - b) + (d - c) * far) / 2
        for t in np.arange(steps) / steps:
            out.append(b * (1 + 2 * t) * (1 - t) ** 2 + begin * t * (1 - t) ** 2 + c * t * t * (3 - 2 * t) - end * t * t * (1 - t))
    return np.array(out + [p[-2]])


def dome(middle, wide, high, turns):
    """(height, radius) up a ball: degrees from its widest place."""
    return [(middle + high * np.sin(t), wide * np.cos(t)) for t in np.radians(turns)]


def boot_ring(z, y, width, depth, corner=2.2, x=.148):
    """A ring of a boot: a soft-cornered oval whose outline turns by the same angle at every point, so no facet stands out."""
    c, s = np.cos(CORNERS), np.sin(CORNERS)
    u, v = np.abs(s * width) ** (1 / (corner - 1)), np.abs(c * depth) ** (1 / (corner - 1))
    k = (u ** corner + v ** corner) ** (-1 / corner)
    return np.c_[x + width * np.sign(s) * u * k, y + depth * np.sign(c) * v * k, np.full(TUBE, z)]


class Skin:
    def __init__(self):
        self.points, self.weights, self.parts = [], [], []
        self.faces, self.stripes = [], []

    def point(self, at, weights, part):
        self.points.append(np.asarray(at, float))
        self.weights.append(weights)
        self.parts.append(part)
        return len(self.points) - 1

    def face(self, corners, stripe):
        self.faces.append(tuple(corners))
        self.stripes.append(stripe)

    # ---- the body

    def body(self, rows, weights, doors, bottom, crown=None):
        """Rings stacked from the underside up, closed at both ends, or left open on top when there is no crown to close them.
        rows: (height, half width, half depth), or with two depths: in front and behind; weights: by height; doors: the rows from
        which an opening is left on either side, or {row: (its columns, how many rows high)}. Returns the openings' rims,
        {(row, side): points}, in the order of CORNERS, and under "top" the last ring."""
        doors = doors if isinstance(doors, dict) else dict.fromkeys(doors, DOOR)
        inside = {(row + i, column) for row, (columns, high) in doors.items() for side in (LEFT, RIGHT)
                  for column in _door(columns, side)[1:-1] for i in range(1, high)}
        angle = 2 * np.pi * np.arange(AROUND) / AROUND
        ring = np.full((len(rows), AROUND), -1)
        for i, (z, width, *depth) in enumerate(rows):
            for j in range(AROUND):
                if (i, j) not in inside:
                    deep = depth[-1] if np.sin(angle[j]) > 0 else depth[0]
                    ring[i, j] = self.point((width * np.cos(angle[j]), deep * np.sin(angle[j]), z), weights(z), "body")
        for i in range(len(rows) - 1):
            holes = [set(_door(columns, side)) for row, (columns, high) in doors.items() if row <= i < row + high for side in (LEFT, RIGHT)]
            for j in range(AROUND):
                k = (j + 1) % AROUND
                if not any(j in c and k in c for c in holes):
                    self.face((ring[i, j], ring[i, k], ring[i + 1, k], ring[i + 1, j]), BODY)
        low = self.point((0, 0, bottom), weights(bottom), "body")
        top = None if crown is None else self.point((0, 0, crown), weights(crown), "body")
        for j in range(AROUND):
            k = (j + 1) % AROUND
            self.face((low, ring[0, k], ring[0, j]), BODY)
            if top is not None:
                self.face((top, ring[-1, j], ring[-1, k]), BODY)
        rims = {(row, side): _rim(ring, row, _door(columns, side), high) for row, (columns, high) in doors.items() for side in (LEFT, RIGHT)}
        return {**rims, "top": [int(i) for i in ring[-1]]}

    def move_rim(self, rim, to, side, weights=None):
        for i, p in zip(rim, to):
            self.points[i] = p * [side, 1, 1]
            if weights is not None:
                self.weights[i] = weights(p[2])

    def join(self, ring, other):
        """A band of faces between two rings of any number of points, both told the same way round the body."""
        def turns(points):
            way = np.arctan2(*np.array([self.points[i][:2] for i in points]).T[::-1]) / (2 * np.pi)
            start = int(np.argmin(np.mod(way, 1)))
            points = points[start:] + points[:start]
            way = np.unwrap(np.r_[way[start:], way[:start]], period=1)
            return points + points[:1], np.r_[way, way[0] + 1] - np.floor(way[0])

        (low, a), (high, b) = turns(list(ring)), turns(list(other))
        i = j = 0
        while i + 1 < len(low) or j + 1 < len(high):
            if j + 1 == len(high) or i + 1 < len(low) and a[i] + a[i + 1] <= b[j] + b[j + 1]:
                self.face((low[i], low[i + 1], high[j]), BODY)
                i += 1
            else:
                self.face((low[i], high[j + 1], high[j]), BODY)
                j += 1

    def rise(self, ring, rows, weights, part="body"):
        """More rings on top of one: each a point over every point of the one below. Returns the last."""
        for row in rows:
            now = [self.point(p, weights(p[2]), part) for p in row]
            for j in range(len(ring)):
                k = (j + 1) % len(ring)
                self.face((ring[j], ring[k], now[k], now[j]), BODY)
            ring = now
        return ring

    def close(self, ring, at, weights, part="body"):
        end = self.point(at, weights(at[2]), part)
        for j in range(len(ring)):
            self.face((ring[j], ring[(j + 1) % len(ring)], end), BODY)

    # ---- limbs

    def tube(self, rim, rings, tip, side, part):
        """Rings that grow out of a rim and close in a tip. rings: (points, weights, stripe of the band that leads there);
        tip: the same with one point."""
        for points, weights, stripe in rings:
            now = [self.point(p * [side, 1, 1], _sided(weights, side), part) for p in points]
            for k in range(len(rim)):
                j = (k + 1) % len(rim)
                self.face((rim[k], rim[j], now[j], now[k]), stripe)
            rim = now
        at, weights, stripe = tip
        end = self.point(np.asarray(at) * [side, 1, 1], _sided(weights, side), part)
        for k in range(len(rim)):
            self.face((rim[k], rim[(k + 1) % len(rim)], end), stripe)

    def boots(self, rims, row, under, rings):
        """Two soft boots out of the underside, whose height at a distance from the middle `under` tells. rings: (height, middle,
        half width, half depth, how much it goes with the foot): the weight fades from the foot to the hips over the boot's own
        dome, so a boot stretches and swings and never comes off."""
        opening = boot_ring(0, .0290, .0715, .0755, 2.0, .1465)
        opening[:, 2] = [under(np.hypot(x, y)) for x, y in opening[:, :2]]
        hips, foot = {"Hips": 1.0}, {"*Foot": 1.0}
        for side in (LEFT, RIGHT):
            self.move_rim(rims[row, side], opening, side)
            self.tube(rims[row, side], [(boot_ring(z, y, w, d), blend(hips, foot, share), LIMB) for z, y, w, d, share in rings],
                      ((.148, -.002, 0), foot, LIMB), side, "boot")

    # ---- the whole

    def finish(self):
        """Every face turned outward and every point on the four bones that hold it most, as the engine blends them."""
        self.faces = _outward(np.array(self.points), self.faces)
        for i, weights in enumerate(self.weights):
            most = sorted(weights.items(), key=lambda q: -q[1])[:4]
            total = sum(w for _, w in most)
            self.weights[i] = {bone: w / total for bone, w in most}
        return self

    def limbs(self):
        """Which points hang on a hand or a foot: the game shades those rounder (GameCharacters.RoundParts)."""
        return np.array([max(w, key=w.get).endswith(("Hand", "Foot", "ToeBase")) for w in self.weights])


def _door(columns, side):
    return [(c if side == LEFT else AROUND // 2 - c) % AROUND for c in columns]


def _rim(ring, row, c, high):
    top = row + high
    return ([ring[row, k] for k in c[:-1]] + [ring[row + k, c[-1]] for k in range(high)]
            + [ring[top, k] for k in c[:0:-1]] + [ring[top - k, c[0]] for k in range(high)])


def _sided(weights, side):
    name = "Left" if side == LEFT else "Right"
    return {name + bone[1:] if bone[0] == "*" else bone: w for bone, w in weights.items()}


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

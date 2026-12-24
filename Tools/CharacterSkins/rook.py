"""The rook's face.

Its eyes are a little squarer (user, 2026-12-25: "눈이 살짝만 더 네모나야 돼. 지금은 그 눈 라운드에 베벨이 너무 많이 되어 있어서 눈이 너무 순해
보이는데 아주 살짝만 더 그거 해줘야 되고"). An eye is a rectangle with round corners that lies on the tower; only the corners change.
The eye's size, its place, its glint and its domed shading stay. Of three the user took the middle one on 2026-12-25 ("룩도 그냥
2번으로 할게. 여전히 고민 중이긴 하지만 지금은 이걸로 결정하고 쭉 갈 거야"); the others are in instead.py.

Its face stays on the tower (user, 2026-12-25: "룩도 새 모델링은 눈이 몸에 계속 파묻히는 버그가 있는데 … 다른 거랑 똑같은 방식으로 맞춰줘"). The
other pieces have theirs on a round head that turns as one. The rook's lies on the tower's wall, and that was one row of boards half a
metre high: when the body bent they stayed straight and the face did not, so it stood off the wall or sank into it. Now the wall has
points on the way up and bends with the face."""
import numpy as np

from fbxbody import BODY, CHEEK, EYE, GLINT

CORNER = .475                    # the corners' radius over the eye's half width; it was .72
# The wall's new rows of points, closer together behind the face: there the wall may lie no more than a twentieth of a millimetre
# off its bend, for a cheek is only a tenth to four tenths of one off the wall.
ROWS = np.r_[np.arange(.40, .56, .03), np.arange(.568, .77, .012), .80, .825]


def reach(way, high, corner):
    """How far a rectangle, 1 and `high` in half, reaches in a direction, and which way its edge looks there (from its upright side,
    0, to its level one, a right angle)."""
    c, s = np.abs(np.cos(way)), np.abs(np.sin(way))
    x, y = 1 - corner, high - corner                                    # the middle of the corner's round
    along = c * x + s * y
    far = along + np.sqrt(np.maximum(0, along ** 2 - x ** 2 - y ** 2 + corner ** 2))
    look = np.arctan2(far * s - y, far * c - x)
    side, top = s <= y * c, c * high <= x * s
    return (np.where(side, 1 / np.maximum(c, 1e-9), np.where(top, high / np.maximum(s, 1e-9), far)),
            np.where(side, 0, np.where(top, np.pi / 2, look)))


def eyes(body):
    """Returns how round the corners were."""
    was = []
    for points, stripes, faces in body.parts():
        if stripes != {EYE}:
            continue
        x, y, z = body.points[points].T
        out, turn = np.hypot(x, y), np.arctan2(x, -y)                   # the tower is round: across an eye is round it
        wall, middle, level = np.median(out), (turn.min() + turn.max()) / 2, (z.min() + z.max()) / 2
        wide = np.ptp(turn) / 2 * wall
        across, up = (turn - middle) * wall / wide, (z - level) / wide
        way, high = np.arctan2(up, across), up.max()
        old = _corner(way, np.hypot(across, up), high)
        was.append(old)
        if abs(old - CORNER) < .03:
            continue                                                    # done already
        (far, look), (now, looks) = reach(way, high, old), reach(way, high, CORNER)
        turned, lifted = middle + across * now / far * wide / wall, level + up * now / far * wide
        out += _tower(body, turned, lifted) - _tower(body, turn, z)     # as far off the tower as it was
        body.points[points] = np.c_[out * np.sin(turned), -out * np.cos(turned), lifted].round(9)      # as in Body.add
        # Each normal goes round the tower with its point, and turns with the edge that it leans to.
        place = dict(zip(points.tolist(), range(len(points))))
        lean = (looks - look) * np.sign(across * up)
        for f in faces:
            i = [place[p] for p in body.faces[f]]
            n = body.normals[f]
            forward = n[:, 0] * np.sin(turn[i]) - n[:, 1] * np.cos(turn[i])
            a, b = n[:, 0] * np.cos(turn[i]) + n[:, 1] * np.sin(turn[i]), n[:, 2]
            a, b = a * np.cos(lean[i]) - b * np.sin(lean[i]), a * np.sin(lean[i]) + b * np.cos(lean[i])
            body.normals[f] = np.c_[forward * np.sin(turned[i]) + a * np.cos(turned[i]), a * np.sin(turned[i]) - forward * np.cos(turned[i]), b]
    if len(was) != 2:
        raise ValueError(f"the rook has {len(was)} eyes")
    return max(was)


def _boards(body):
    """The wall's faces while it is one row of boards from the hem to the battlements; none once it has its rows."""
    return [i for i, f in enumerate(body.faces) if body.stripes[i] == BODY and np.ptp(body.points[list(f), 2]) > .3]


def _tower(body, turn, z):
    """How far from the middle the tower's flat boards are, in every direction and height."""
    boards = _boards(body)
    look, on = np.array([body.normals[i][0] for i in boards]), np.array([body.points[body.faces[i][0]] for i in boards])
    toward = np.sin(turn)[:, None] * look[:, 0] - np.cos(turn)[:, None] * look[:, 1]
    away = (look * on).sum(1) - np.asarray(z)[:, None] * look[:, 2]
    return np.where(toward > .5, away / np.maximum(toward, .5), np.inf).min(1)


def wall(body):
    """Gives the wall its rows. Every point of it and of the face hangs on the bones by its height alone, evenly from what holds the
    hem to what holds the battlements. The shape stays."""
    high = body.points[:, 2]
    boards = _boards(body)
    if not boards:
        return                                                          # done already
    ends = np.unique(np.concatenate([body.faces[i] for i in boards]))
    turn, upper = np.arctan2(body.points[ends, 0], body.points[ends, 1]), high[ends] > high[ends].mean()
    hem, top = (ends[row][np.argsort(turn[row])].tolist() for row in (~upper, upper))
    if len(hem) != len(top) or np.abs(np.sort(turn[~upper]) - np.sort(turn[upper])).max() > .01:
        raise ValueError("the rook's wall is not one row of boards")
    below, above = body.hold[hem[0]], body.hold[top[0]]

    def share(z):
        return (z - high[hem[0]]) / (high[top[0]] - high[hem[0]])

    def hold(z):
        return {bone: below.get(bone, 0) * (1 - share(z)) + above.get(bone, 0) * share(z) for bone in {**below, **above}}

    first, around = len(body.points), len(hem)
    rows = [hem, *([first + k * around + i for i in range(around)] for k in range(len(ROWS))), top]
    points = [body.points[hem] + (body.points[top] - body.points[hem]) * share(z) for z in ROWS]
    faces, normals = [], []
    for i in range(around):
        j = (i + 1) % around
        old, = [b for b in boards if {hem[i], hem[j]} <= set(body.faces[b])]
        corners = body.faces[old]
        onward = corners[(corners.index(hem[i]) + 1) % len(corners)] == hem[j]
        # Every other board is cut along the other diagonal: then the game's smoothing (GameCharacters.Smooth), which weighs the faces
        # at a corner by their size, finds as much on both sides of it, and a shine runs straight up the wall.
        halves = ((0, 1, 2), (0, 2, 3)) if i % 2 else ((0, 1, 3), (1, 2, 3))
        for low, up in zip(rows, rows[1:]):
            ring = low[i], low[j], up[j], up[i]
            for half in halves:
                face = tuple(ring[k] for k in half)
                faces.append(face if onward else face[::-1])
                normals.append(np.repeat(body.normals[old][:1], 3, axis=0))  # a board is flat, and so is its shading in the file
    body.add(np.concatenate(points), [hold(z) for z in ROWS for _ in hem], faces, [BODY] * len(faces), normals)
    body.drop(boards)
    for points, stripes, _ in body.parts():
        if stripes <= {EYE, GLINT, CHEEK}:
            for i in points:
                body.hold[i] = hold(body.points[i, 2])


def _corner(way, far, high):
    """The radius of an eye's corners, from its outline."""
    ray = np.round(way * 48 / np.pi).astype(int)
    edge = [np.flatnonzero(ray == r)[np.argmax(far[ray == r])] for r in np.unique(ray)]
    tries = np.linspace(.2, .98, 391)
    return float(tries[np.argmin([((reach(way[edge], high, t)[0] - far[edge]) ** 2).sum() for t in tries])])


def as_shared(body, shared):
    """The Pawn Rush rook hangs on its bones as the other one does: its own weights had its face on the head alone, off the wall when
    that bent, and its arms came out of the body in a fall."""
    if body.points.shape != shared.points.shape or np.abs(body.points - shared.points).max() > 1e-5:
        raise ValueError("the two rooks are not the same body")
    body.hold = [dict(held) for held in shared.hold]

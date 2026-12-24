"""The rook's eyes, a little squarer (user, 2026-12-25: "눈이 살짝만 더 네모나야 돼. 지금은 그 눈 라운드에 베벨이 너무 많이 되어 있어서
눈이 너무 순해 보이는데 아주 살짝만 더 그거 해줘야 되고"). An eye is a rectangle with round corners that lies on the tower; only the
corners change. The eye's size, its place, its glint and its domed shading stay.

The user has seen three and chosen none yet (the same day: "룩은 지금은 안 고를게. 애매하네. 다 괜찮아가지고"), so CORNER is None and the
eyes stay as they are."""
import numpy as np

from fbxbody import EYE

CORNER = None                    # the corners' radius over the eye's half width: .72 now; the three to choose from are .59, .475, .36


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
        turned = middle + across * now / far * wide / wall
        body.points[points] = np.c_[out * np.sin(turned), -out * np.cos(turned), level + up * now / far * wide]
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


def _corner(way, far, high):
    """The radius of an eye's corners, from its outline."""
    ray = np.round(way * 48 / np.pi).astype(int)
    edge = [np.flatnonzero(ray == r)[np.argmax(far[ray == r])] for r in np.unique(ray)]
    tries = np.linspace(.2, .98, 391)
    return float(tries[np.argmin([((reach(way[edge], high, t)[0] - far[edge]) ** 2).sum() for t in tries])])


def as_shared(body, shared):
    """The Pawn Rush rook hangs on its bones as the other one does: its own weights had its face on the head alone, so that the eyes
    sank into the tower's wall when that bent, and its arms came out of the body in a fall."""
    if body.points.shape != shared.points.shape or np.abs(body.points - shared.points).max() > 1e-5:
        raise ValueError("the two rooks are not the same body")
    body.hold = [dict(held) for held in shared.hold]

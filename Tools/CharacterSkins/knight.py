"""The knight's mane sways (user, 2026-12-24): each of its six tufts hangs on a bone of its own under the head, which PieceMane
swings. A tuft's shape stays as it is, and so does the way its root hangs on the body.

The fifth from the brow touches the neck in one point, so the file counts it as a part of the neck; it was left out at first and stood
still among the others (user, 2026-12-25: "저 갈기 하나만 물리가 적용이 안 됐더라고"). So a tuft is known by the edges that its faces
share, not by its points, and a point that the neck has too stays with the neck."""
import numpy as np

from fbxbody import BODY, LEAST, put_bone, ramp

# root and tip of every tuft, from the brow to the nape
MANE = np.array([((0, .045, 1.150), (0, .186, 1.227)), ((0, .105, 1.120), (0, .290, 1.135)), ((0, .155, 1.020), (0, .351, .981)),
                 ((0, .165, .880), (0, .364, .801)), ((0, .145, .745), (0, .329, .696)), ((0, .125, .610), (0, .264, .567))])
ROOT, LOOSE = .02, .62           # over a tuft's length: from where its own bone holds it too, and from where it alone does


def mane(body):
    if body.scene.model("Mane1"):
        return                                                             # done already
    for k, (root, tip) in enumerate(MANE):
        put_bone(body.scene, f"Mane{k + 1}", "Head", root, tip)
    sheets, found = _sheets(body), []
    used = np.zeros(len(body.points), int)
    for points in sheets:
        used[points] += 1
    for points in sheets:
        at = body.points[points]
        middle, size = at.mean(0), np.ptp(at, axis=0)
        if abs(middle[0]) > .01 or middle[1] < .03 or size[0] > .2:
            continue                                                       # a tuft is a small part, behind, in the middle
        k = int(np.argmin(np.linalg.norm(MANE.mean(1) - middle, axis=1)))
        found.append(k)
        root, along = MANE[k, 0], MANE[k, 1] - MANE[k, 0]
        for i, much in zip(points, ramp(ROOT, LOOSE, (at - root) @ along / (along @ along)).round(6).tolist()):
            if much > LEAST and used[i] == 1:
                body.hold[i] = {**{bone: share * (1 - much) for bone, share in body.hold[i].items()}, f"Mane{k + 1}": much}
    if sorted(found) != list(range(len(MANE))):
        raise ValueError(f"the mane's tufts are not where they were: found {found}")


def _sheets(body):
    """The points of every stretch of body-coloured skin that hangs together over its faces' edges."""
    faces = [f for f, stripe in zip(body.faces, body.stripes) if stripe == BODY]
    above, first = list(range(len(faces))), {}

    def top(i):
        while above[i] != i:
            above[i] = above[above[i]]
            i = above[i]
        return i

    for i, f in enumerate(faces):
        for a, b in zip(f, f[1:] + f[:1]):
            above[top(i)] = top(first.setdefault((min(a, b), max(a, b)), i))
    sheets = {}
    for i, f in enumerate(faces):
        sheets.setdefault(top(i), set()).update(f)
    return [np.array(sorted(points)) for points in sheets.values()]

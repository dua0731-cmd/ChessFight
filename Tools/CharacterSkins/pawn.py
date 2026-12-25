"""The pawn's shoes without the short cream leg on top (user, 2026-12-25: "그냥 원래 지금 게임 상태에서 다리만 투명하게 하는 게 제일
베스트인 것 같아"). The leg leaves a hole, and the game draws no back faces. A flat lid still looked open (user, the same day: "윗부분이
뚫려 있는 것처럼 보여. 그걸 막아야 되지 않을까?"), so the shoe's own round goes on over it: the two rings of faces that ran up to the
leg go with it, and a dome that leaves the shoe at the shoe's own slope closes the rest. A slit that each sole has always had, 3 cm
long, closes on the way.

Art/Pawn/Pawn.fbx stays whole: the ragdoll's feet are measured on it. What is drawn from that file loses its legs where it is baked,
by the same rule (PawnLegs.cs)."""
from collections import Counter

import numpy as np

from fbxbody import BODY, LIMB
from normals import unit

NECK = 2                                          # rings of the shoe's faces that go with the leg
RINGS = (.84, .66, .47, .27)                      # the dome's, over the hole's size
HIGH, LEAN, STEEP = .25, .32, 1.                  # its middle over the edge, in the hole's radii; how it still rises to the heel there;
                                                  # and the most that it falls at the edge: more would make a hump of it


def no_legs(body):
    """Returns how many faces of the legs went."""
    legs, gone = 0, []
    for _, stripes, faces in body.parts():
        if stripes != {BODY, LIMB}:
            continue                                                       # a shoe with its leg is the only part of two colours
        shoe = [f for f in faces if body.stripes[f] == LIMB]
        off = [f for f in faces if body.stripes[f] == BODY]
        legs += len(off)
        for _ in range(NECK):
            at = {a for a, _ in _hole(body, shoe, off)}
            off += [f for f in shoe if at.intersection(body.faces[f])]
            shoe = [f for f in shoe if not at.intersection(body.faces[f])]
        hole = _hole(body, shoe, off)
        edge = [a for a, _ in hole]
        look = {a: body.normals[f][k] for f in shoe for k, a in enumerate(body.faces[f])}        # soft there: one for each point
        heel = body.points[edge].mean(0) - body.points[list({a for f in shoe for a in body.faces[f]})].mean(0)
        points, normals, triangles = dome(body.points[edge], np.array([look[a] for a in edge]), [edge.index(b) for _, b in hole], heel[:2])
        new = edge + list(range(len(body.points), len(body.points) + len(points) - len(edge)))
        patch, sole = _patches(body, shoe, hole)
        body.add(points[len(edge):], [dict(body.hold[edge[0]])] * (len(points) - len(edge)),
                 [tuple(new[i] for i in t) for t in triangles] + patch, [LIMB] * (len(triangles) + len(patch)),
                 [normals[list(t)] for t in triangles] + sole)
        gone += off
    if gone:
        body.drop(gone)
    return legs


def _hole(body, shoe, off):
    """The sides of the shoe's faces that a face which goes shares, as (from, to)."""
    sides = {frozenset(side) for f in off for side in _sides(body.faces[f])}
    return [side for f in shoe for side in _sides(body.faces[f]) if frozenset(side) in sides]


def _patches(body, shoe, hole):
    """Faces for what else is open in the shoe, a slit in the sole, and their normals: two faces of the model lie over each other
    there instead of side by side. Its sides are those that no face shares from across."""
    sides = Counter(side for f in shoe for side in _sides(body.faces[f]))
    after = {b: a for a, b in sides if sides[a, b] > sides[b, a] and (a, b) not in hole}
    faces, looks = [], []
    while after:
        way = [min(after)]
        while way[-1] in after:
            way.append(after.pop(way[-1]))
        a, *rest = way[:-1]
        look = unit(sum(body.normals[f][k] for f in shoe for k, b in enumerate(body.faces[f]) if b in way))
        for b, c in zip(rest, rest[1:]):
            if np.cross(body.points[b] - body.points[a], body.points[c] - body.points[a]) @ look > 0:
                faces.append((a, b, c))
                looks.append(np.tile(look, (3, 1)))
    return faces, looks


def _sides(face):
    return list(zip(face, face[1:] + face[:1]))


def dome(edge, look, after, heel):
    """Closes a hole seen from above: points of its edge, the shoe's normals there, which point comes after each, and the way to the
    heel. Every way from the middle to the edge is one cubic, so that the toe's slope goes on over the hole and rounds off at the
    heel. Returns points and normals, the edge's first, and triangles."""
    n, middle = len(edge), edge.mean(0)
    out = edge[:, :2] - middle[:2]
    wide = np.hypot(*out.T)
    high = middle[2] + HIGH * wide.mean()
    lean = LEAN * out @ unit(heel)
    fall = np.minimum(STEEP * wide, (look[:, :2] * out).sum(1) / look[:, 2])
    down = edge[:, 2] - high
    points = [edge]
    for u in RINGS:
        z = high + u * lean + u ** 2 * (3 * down - 2 * lean + fall) + u ** 3 * (lean - fall - 2 * down)
        points.append(np.c_[middle[:2] + u * out, z])
    points = np.r_[tuple(points) + ([[*middle[:2], high]],)]
    triangles = []
    for ring in range(len(RINGS)):
        for i, j in enumerate(after):
            a, b, c, d = ring * n + i, ring * n + j, (ring + 1) * n + i, (ring + 1) * n + j
            triangles += [(b, a, c), (b, c, d)]
    last = len(RINGS) * n
    triangles += [(last + j, last + i, last + n) for i, j in enumerate(after)]
    normals = np.zeros_like(points)
    for t in triangles:
        p = points[list(t)]
        normals[list(t)] += np.cross(p[1] - p[0], p[2] - p[0])
    return points, np.r_[look, unit(normals[n:])], triangles

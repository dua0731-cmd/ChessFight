"""The pawn's shoes without the short cream leg on top (user, 2026-12-25: "그냥 원래 지금 게임 상태에서 다리만 투명하게 하는 게 제일
베스트인 것 같아"). The game draws no back faces, so the hole that the leg leaves in the shoe is closed with a flat lid of the shoe's
colour.

Art/Pawn/Pawn.fbx stays whole: the ragdoll's feet are measured on it. What is drawn from that file loses its legs where it is baked,
by the same rule (PawnLegs.cs)."""
import numpy as np

from fbxbody import BODY, LIMB


def no_legs(body):
    """Returns how many faces went."""
    legs = []
    for _, stripes, faces in body.parts():
        if stripes != {BODY, LIMB}:
            continue                                                       # a shoe with its leg is the only part of two colours
        leg = [f for f in faces if body.stripes[f] == BODY]
        sides = {frozenset(edge) for f in leg for edge in _edges(body.faces[f])}
        rim = [edge for f in faces if body.stripes[f] == LIMB for edge in _edges(body.faces[f]) if frozenset(edge) in sides]
        middle = len(body.points)
        body.add([body.points[[a for a, _ in rim]].mean(0)], [dict(body.hold[rim[0][0]])], [(b, a, middle) for a, b in rim],
                 [LIMB] * len(rim), [np.tile([0., 0., 1.], (3, 1))] * len(rim))
        legs += leg
    if legs:
        body.drop(legs)
    return len(legs)


def _edges(face):
    return list(zip(face, face[1:] + face[:1]))

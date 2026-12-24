"""Where a piece's body bends: how every point hangs on the hips, the spine and the head, by its height alone.

The game draws a piece smaller than its file, about the ground (RagdollPawn.PieceScale, R668), but on the pawn's joints: the waist is
.327 m up and the neck .609. The weights had been set at the file's own size, so the head carried everything from the drawn waist up:
climbing a wall, the queen's body swung with her head and broke at the waist (user, 2026-12-25: "벽을 타고 오를 때 허리가 막 좌우로
실룩거려"). Here the bends are where the joints are. The rook keeps its own: its tower is one wall without a point between the hem and
the battlements, which its first weights already took into account.
"""
import numpy as np

from fbxbody import ramp, whole

SPINE = "Hips", "Spine", "Spine1", "Spine2"
OVER_PAWN = dict(Knight=1.08, Bishop=1.12, Queen=1.16, King=1.2)     # RagdollPawn.PieceHeightOverPawn; the pawn is a metre high

# Metres as the game draws them: the waist bends from the first height to the second, the neck from the third to the fourth. The bishop's
# neck does half of it there, under the collar, and half inside the head, so that the collar in between keeps its shape.
BENDS = dict(Queen=(.207, .447, .505, .713), King=(.207, .447, .500, .622), Bishop=(.207, .447, .446, .524, .569, .610),
             Knight=(.207, .400, .400, .635))


def bend(body, piece):
    """What hangs on an arm, a hand, a foot or a tuft of the mane stays on it; the rest of every point goes by its height."""
    high = body.points[:, 2] * OVER_PAWN[piece] / (body.points[:, 2].max() - body.points[:, 2].min())
    low_waist, high_waist, *neck = BENDS[piece]
    neck = np.mean([ramp(low, top, high) for low, top in zip(neck[::2], neck[1::2])], axis=0)
    for i, (along, head) in enumerate(zip(3 * ramp(low_waist, high_waist, high), neck)):
        own = {bone: share for bone, share in whole(body.hold[i]).items() if bone not in SPINE and bone != "Head"}
        rest = max(0., 1 - sum(own.values()))
        k = min(2, int(along))
        for bone, share in ((SPINE[k], (1 - along + k) * (1 - head)), (SPINE[k + 1], (along - k) * (1 - head)), ("Head", head)):
            own[bone] = share * rest
        body.hold[i] = own

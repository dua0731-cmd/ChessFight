"""G6's own clips for pg_rig.py (pg-top, 2026-12-13; the user: "기물에 리깅을 넣어서 자연스럽게 애니메이션을 넣어", then
"기물 애니메이션을 다듬어서 더 사실적이게 움직이게"). pg_rig.ZONE_CLIPS adds them to the servant every time it is exported.

crank: the servant at the louvers' crank winds it with his free left hand (the right holds the canvas roll across his
chest): one turn a second, eight keys round the turn so the hand keeps to the handle's circle (about 30 cm across, in
front of his left hip at the height of the axle) instead of cutting corners. The work is in the body: on the push (the
handle going down and away) the waist and shoulder lean in and turn with it, on the pull they come back; knees a little
bent, the weight rocking once each half turn (a small bob down at the bottom and the top of the turn, where the push
changes), the head following the handle a little.
PortraitGalleryDressing.FxTop plays it while the louvers turn (their clock) and lets the servant's idle take over between.
"""
import math

import fdy_rig as F


def crank_clips():
    keys = []
    n = 8
    for i in range(n):
        a = 2 * math.pi * i / n                       # 0: the handle at the top, turning away from him (push) first
        s, c = math.sin(a), math.cos(a)
        push = max(0.0, s)                            # the half turn he pushes on
        bob = abs(math.sin(2 * a))                    # down twice a turn, where the push changes
        keys.append({
            # the hand round the circle: shoulder pitch for up / down, its yaw and the elbow for near / far
            "upper_arm.L": [-44 + 10 * c, 0, 4 + 5 * s],   # a smaller circle: the sleeve is one skin with the coat (pg-floor v2)
            "forearm.L": [-24 - 11 * s, 0, 0],
            "hand.L": [8 * c, 0, -5 * s],
            # the body: lean and turn into the push, back on the pull
            "chest": [-3 - 5 * push, 0, 3 + 6 * s],
            "spine": [-1 - 3 * push, 0, 2 + 3 * s],
            "hips": [1 * push, 0, 1.5 * s],
            "head": [4 - 3 * c, 0, 6 + 4 * s],
            "neck": [1, 0, 2 + 2 * s],
            # knees soft, the weight rocking with the bob
            "thigh.L": [-8 - 4 * bob, 0, 0], "shin.L": [10 + 6 * bob, 0, 0],
            "thigh.R": [-6 - 3 * bob, 0, 0], "shin.R": [8 + 5 * bob, 0, 0],
            "root_loc": [0, 0, -.012 * bob],
        })
    return {"crank": F._loop(1.0, keys)}

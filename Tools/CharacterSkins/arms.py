"""The arm of the pieces with a wide body: it grows out of the body's side round a soft root and ends in a cuff and a round mitten."""
import numpy as np

from pawn import ROOT, ROOT_SHARE
from skin import BODY, CORNERS, LIMB, blend, circle

CUFF = [(0, .0576), (.0048, .0600), (.0228, .0600), (.0278, .0575), (.0300, .0500)]      # how far from the wrist, how thick
HAND_WIDE, HAND_ROUND = .0785, .0805                 # half the mitten's length along the arm, and its radius across


class Arm:
    def __init__(self, outline, shoulder, opening, thick, sleeve, cuff, hand):
        """outline: the body's half width, its depth in front and its depth behind, by height; shoulder: what the arm turns about,
        inside the body; opening: half the width of the hole it grows out of, its height up and down; thick: the arm's radius there;
        sleeve: its rings from there on, (x, radius, how much it goes with the hand); cuff: where it begins; hand: the mitten's middle."""
        self.outline, self.shoulder, self.opening, self.thick = outline, np.array(shoulder), opening, thick
        self.sleeve, self.cuff, self.hand = sleeve, cuff, np.array(hand)

    def wall(self, across, up):
        """The body's side round the arm: a distance around it and up from the arm's middle."""
        z = self.shoulder[2] + up
        wide, front, back = self.outline(z)
        a = np.arcsin(self.shoulder[1] / back) + across / wide
        return np.array([wide * np.cos(a), (back if a > 0 else front) * np.sin(a), z])

    def root(self, f, way=CORNERS):
        """The arm's root: 0 on the body, 1 on the arm, a quarter round between them."""
        turn, thick = f * np.pi / 2, self.thick
        half, up, down = self.opening
        out = []
        for c, s in zip(np.cos(way), np.sin(way)):
            high = up if s > 0 else down
            lift = np.hypot((half - thick) * c, (high - thick) * s) * (1 - np.cos(turn)) + .002 * f
            out.append(self.wall((half + (thick - half) * np.sin(turn)) * c, (high + (thick - high) * np.sin(turn)) * s) + [lift, 0, 0])
        return np.array(out)

    def grow(self, skin, rim, side, weights, way=lambda f: CORNERS):
        """way: where a ring's points lie around the arm, for how far the root has turned."""
        skin.move_rim(rim, self.root(0, way(0)), side, weights)
        chest, arm, hand = weights(self.shoulder[2]), {"*Arm": 1.0}, {"*Hand": 1.0}
        ring = lambda x, r: circle(self.shoulder * [0, 1, 1] + [x, 0, 0], r, way(1))
        rings = [(self.root(f, way(f)), blend(chest, arm, share), BODY) for f, share in zip(ROOT, ROOT_SHARE)]
        rings += [(ring(x, r), blend(arm, hand, share), BODY) for x, r, share in self.sleeve]
        rings += [(ring(self.cuff + x, r), hand, LIMB) for x, r in CUFF]
        for turn in np.radians((47, 62, 78, 94, 110, 126, 142, 157, 169)):
            rings.append((circle(self.hand - [HAND_WIDE * np.cos(turn), 0, 0], HAND_ROUND * np.sin(turn), way(1)), hand, LIMB))
        skin.tube(rim, rings, (self.hand + [HAND_WIDE, 0, 0], hand, LIMB), side, "arm")

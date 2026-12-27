"""The rook's eyes and the bishops that the user nearly took on 2026-12-25 and may still take ("나중에 바꿀 수도 있으니까 나중에 다시 물어봐.
비숍이랑 같이"), to look at next to the chosen ones:

    python Tools/CharacterSkins/make.py rook bishop --instead 1 --out <folder>        or 2

1 is the rook with the eyes "1번" of picture 29 and the bishop "새 1번" of picture 38, 2 the rook with the eyes "3번" and the bishop
"새 2번". These bishops have the first bishop's own collar, wider and flatter, on a waist as slim or slimmer, and a smaller head.

Numbers taken for good belong in rook.py and bishop.py, and then this file goes. A bishop with a smaller head is lower, and the game
draws him by his height, so these change along with it: RagdollPawn.PieceHeightOverPawn and LobbyStage.MatchTall (1.12 to 1.10 or
1.09), BishopEmotePlayer.BlendHeight (1.447 to 1.4212 or 1.4082), LobbyStage.MenuTall."""
import bishop
import rook

CORNERS = {1: .59, 2: .36}
SLIMMER, HEADS, RAISES = {1: 1, 2: .97 / .98}, {1: .964, 2: .946}, {1: .0120, 2: .0200}
# the waist's upper half and the collar, as in bishop.TURNED: height, radius
COLLARS = {
    1: [(.6301, .0924), (.6416, .0938), (.6531, .0953), (.6646, .0967), (.6761, .0981), (.6776, .0985), (.6789, .0994), (.6798, .1006),
        (.6804, .1021), (.6929, .1651), (.6940, .1687), (.6961, .1718), (.7023, .1792), (.7042, .1809), (.7064, .1821), (.7089, .1826),
        (.7114, .1824), (.7167, .1814), (.7186, .1807), (.7203, .1796), (.7216, .1782), (.7318, .1638), (.7421, .1494), (.7523, .1350),
        (.7626, .1206), (.7728, .1062), (.7731, .1058), (.7904, .0800)],
    2: [(.6301, .0915), (.6421, .0929), (.6540, .0943), (.6659, .0957), (.6779, .0971), (.6794, .0975), (.6807, .0984), (.6816, .0996),
        (.6822, .1011), (.6950, .1657), (.6959, .1687), (.6974, .1715), (.7022, .1783), (.7042, .1803), (.7066, .1817), (.7093, .1823),
        (.7121, .1821), (.7148, .1814), (.7167, .1808), (.7183, .1797), (.7196, .1783), (.7298, .1639), (.7401, .1495), (.7503, .1350),
        (.7606, .1206), (.7708, .1062), (.7711, .1058), (.7884, .0800)]}


def take(number):
    rook.CORNER = CORNERS[number]
    waist = [(z, r * SLIMMER[number]) for z, r in bishop.TURNED if z < COLLARS[number][0][0]]
    bishop.TURNED = waist + COLLARS[number]
    bishop.HEAD, bishop.RAISE = HEADS[number], RAISES[number]

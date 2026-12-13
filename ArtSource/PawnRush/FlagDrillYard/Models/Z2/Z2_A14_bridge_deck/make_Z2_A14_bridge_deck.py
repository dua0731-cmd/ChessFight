"""Z2_A14 bridge deck, made by hand in Blender (R1080 12-13, the user "남은 모델링 작업 이어가" - "구조적 모델링"): the crossbar
bridge's fixed decks between the bars were the grey box's grey slabs (FlagDrillYardBuilder.Bridge: "FDY bridge fixed
deck", 4 m wide z 48 .. 52, 0.5 thick under BridgeY 10.5).

One 2 m bay of the bridge as concept FD_C2 draws it: honey planks laid across the bridge (the crossbar decks' timber), two
heavy dark beams along its sides with iron plates and rivets, cross joists and a boarded soffit under it (the runners on
the safety nets 3.5 m below look up at it). FlagDrillYardDressing.Z2 lays the bays along each fixed deck (Z2Run: 4 / 2 / 8
/ 2 / 4 m -> 2 / 1 / 4 / 1 / 2 bays) and up the west ramp from the gallery's walk (one bay, stretched to 3 m and tilted).

Origin: the deck's top (BridgeY) at the bay's middle; x along the bridge, y across (game z), the walked top 1 cm over the
origin, the sides 6 mm outside the slab's (z2_floor).

  blender -b --factory-startup --python make_Z2_A14_bridge_deck.py -- [--render 1]
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import z2_make_common as C  # noqa: E402
import z2_floor as F  # noqa: E402

NAME = 'Z2_A14_bridge_deck'
L, W, T = 2.0, 4.0, 0.5
BEAM_W = 0.32


def main():
    opt = C.args()
    C.reset()
    k = F.kit(HERE, NAME, beam=True)
    p = C.Parts()
    top, half_w = F.TOP, W / 2 + F.OUT
    # the side beams: full depth, flush with the planks' top
    for s in (-1, 1):
        y = s * (half_w - BEAM_W / 2)
        p.box(k['beam'], (0.0, y, (top - T - F.OUT) / 2), (L, BEAM_W, top + T + F.OUT), bevel=0.03)
        # iron plates on the outer face, near each end, two rivets each
        for x in (-0.62, 0.62):
            p.plate(k['iron'], k['iron'], (x, s * (half_w + 0.006), top - 0.22), (0.26, 0.012, 0.3), (0, s, 0), rivets=2)
    # planks across between the beams (0.2 wide, a 1.5 cm gap, every other one a shade lower), 6 cm thick
    inner = half_w - BEAM_W
    n = int(L / 0.2)
    for i in range(n):
        x = -L / 2 + (i + 0.5) * L / n
        p.box(k['plank'], (x, 0.0, top - 0.03 - (0.004 if i % 2 else 0.0)), (L / n - 0.015, 2 * inner, 0.06), bevel=0.012)
    # a filler under the planks' gaps (dark), so the gaps read without seeing through
    p.box(k['beam'], (0.0, 0.0, top - 0.075), (L, 2 * inner, 0.03))
    # cross joists under, and the boarded soffit at the slab's foot
    for x in (-0.5, 0.5):
        p.box(k['beam'], (x, 0.0, (top - 0.09 - (T - 0.06)) / 2), (0.22, 2 * inner, T - 0.15 + top), bevel=0.02)
    n2 = 10
    for j in range(n2):
        y = -inner + (j + 0.5) * 2 * inner / n2
        p.box(k['plank'], (0.0, y, -T - F.OUT + 0.025), (L, 2 * inner / n2 - 0.012, 0.05), bevel=0.01)
    # end boards closing the bay between planks and soffit (bays meet face to face; at a deck's end they face the bar)
    for sx in (-1, 1):
        p.box(k['beam'], (sx * (L / 2 - 0.015), 0.0, (top - 0.06 - T - F.OUT + 0.05) / 2), (0.03, 2 * inner, T + F.OUT - 0.11 + top))
    ob = p.build(NAME)
    C.finish(ob, HERE, NAME, opt, view=(0.9, -1.0, 0.35))


main()

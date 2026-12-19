"""How many water garden seeds have a neighbouring boat lane pair that never comes within reach, for several reaches
(recount of the pilot's boat lane finding, 2026-12-05 evening). Standard library only; uses boat_lanes_check.py.

  python boat_lanes_reach.py 1000 1500     round seeds 1000..2499

boat_lanes_check.py counted a plain sprint jump only (3.6 m/s for its 0.69 s flight: 2.48 m). A person can also dive
in the air: 3 m/s more and a little lift, which the game itself works out as MiniGameScale.BellTowers.DiveReach(0) =
5.38 m (Core/MiniGameScale.cs; the carriage yard's 3.4 m gaps are built for it). Reach here = how far apart along the
lanes two boat middles may be for a hop from one lane to the next (lanes 3.6 m apart, decks 2.4 m wide and 6 m long,
so 1.2 m of water across):
  5.1    the smart bot's safe hop (take-off and landing near the deck middles)
  7.1    plain sprint jump, deck end to deck end, 0.3 m from each end
  10.47  sprint jump + air dive, deck end to deck end, 0.3 m from each end
  11.24  the same with no margin at all
Result on the 12-05 game for seeds 1000..2499: 24.7% / 18.5% / 5.5% / 2.5% of the gardens had a pair that never came
within reach. So "nobody can ever cross" was 2.5% to 5.5% of the gardens, not 16%; another 13% could be crossed only
with the jump-and-dive from a deck's end. All of it is calculated from the game's numbers: nobody has tried it in Unity.
2026-12-12: main's R1025 makes neighbouring lanes always run opposite ways (boat_lanes_check.py follows it), so every
pair now comes alongside every 4-6 s and this script should print 0% for every reach; it stays as the record's tool.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import boat_lanes_check as lanes_check  # noqa: E402

SPRINT, DIVE_BOOST, JUMP, AIR_DIVE_LIFT, BELLY_DROP = 3.6, 3.0, 4.9, .55, .3   # MiniGameScale.BellTowers
RISE_G = 9.81 * 1.4
FALL_G = RISE_G * 1.15
LANE_STEP, DECK_WIDTH, DECK_LENGTH = 3.6, 2.4, 6.0   # RoyalWaterGardenBuilder.LaneZ, GardenModel.DeckHalfZ / DeckHalfX


def flight(up, drop=0.0):
    apex = up * up / (2 * RISE_G)
    return up / RISE_G + math.sqrt(2 * max(0.0, apex + drop) / FALL_G)


def middles_apart(reach, margin):
    """The widest gap between two boat middles a jump of `reach` crosses, `margin` metres from each deck end."""
    across = LANE_STEP - DECK_WIDTH + 2 * margin
    return DECK_LENGTH - 2 * margin + math.sqrt(max(0.0, reach * reach - across * across))


def main():
    start, count = (int(sys.argv[1]), int(sys.argv[2])) if len(sys.argv) >= 3 else (1000, 1500)
    plain = SPRINT * flight(JUMP)
    dive = (SPRINT + DIVE_BOOST) * flight(JUMP + AIR_DIVE_LIFT, BELLY_DROP)
    print(f'plain sprint jump {plain:.2f} m, sprint jump + air dive {dive:.2f} m')
    reaches = [('smart bot safe hop', 5.1), ('plain jump, deck end to end', middles_apart(plain, .3)),
               ('jump + dive, deck end to end', middles_apart(dive, .3)), ('jump + dive, no margin', middles_apart(dive, 0.0))]
    never = [0] * len(reaches)
    for seed in range(start, start + count):
        lanes = lanes_check.lanes_for_round(seed)
        for n, (_, tol) in enumerate(reaches):
            if min(lanes_check.window_share(lanes[i], lanes[i + 1], tol, seconds=96.0, step=.2) for i in range(3)) == 0:
                never[n] += 1
    print(f'{count} round seeds from {start}: gardens with a lane pair that never comes within reach')
    for (name, tol), n in zip(reaches, never):
        print(f'  {name} (middles up to {tol:.2f} m apart): {n} = {100 * n / count:.1f}%')


if __name__ == '__main__':
    main()

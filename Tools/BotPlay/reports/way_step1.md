# Step 1 of the 12-17 plan: the way planner (2026-12-17, evening)

The plan (approach_check_1217.md): (1) a general planner from platform to platform in time; (2) few human limits tuned overnight
to people's table; (3) an exam on maps not tuned on. This is the report on step 1.

Everything below is MEASURED with a bot DLL compiled outside Unity and swapped into the test build build_eyes3
(swap_bot_dll.py), flags `-botEyes -botWay`, practised people, no relief, 6 a side, `-botPilot <map>` from the map's start.
Nobody has watched it in Unity or Steam: nothing here is verified. A real Unity build could not be made tonight: the build
script waits while any bot game runs, and the other session's RL training (bc2, 4 games, since 18:30) is still running.

Counted with unaided.py: a bot that the runner moved on (a rescue) has failed.

## Result

| map | runs | games | by themselves | median s | falls a bot | bar |
|---|---|---|---|---|---|---|
| garden | w_g3, w_g4 | 3 | 34 / 36 (94 %) | 116-120 | 1.17 (boats 0.58) | 90 %, boats at most 2: met |
| garden, all fixes | w_g5 | 2 | 24 / 24 (100 %) | 114.2 | 1.08 (boats 0.58) | met |
| stair hall | w_s6 | 2 | 23 / 24 (96 %) | 142.6 | 2.62 | 50 % on two of four: met |
| observatory | w_o1 | 2 | 18 / 24 (75 %) | 158.1 | 5.33 | met |
| carriage yard | w_c1 | 2 | 0 / 24 | - | - | needs grab and push |
| banquet hall | w_b1 | 2 | 0 / 24 | - | - | needs climb, grab, ropes |

Before this step (build_eyes3, one-line planner, approach_check_1217.md): garden 5/48, stair hall 0, observatory 1, carriage
yard 0, banquet hall 0. The stair hall at the start of tonight (w_s1): 0/24 and 11.6 falls a bot.

The observatory was not looked at before its run: nothing was fixed for it.

## What made the difference (each found in the logs, then fixed in the bot files only)

Garden
- Robot arm: the arm knocks within HandReach (1.1 m) of the hand, 0.2 m beyond the ball the planner knew. New SweepDanger
  (WayDangers.Devices.cs) reads the game's own arm law (RoyalWaterGardenRules). 7 arm falls in w_g4 at nodes marked free.
- Stamina: the pilot sprinted whenever stamina was above 0.04, so it never rested and hovered at 0.04 in the lock's current
  (the w_g4 rescue). Steer now keeps the pilot's own sprint hysteresis (off under 35 %, on over 80 %).
- Swept leaps: judged against the speed the pilot asked for, not the planned speed.
- Jumps checked early (before the run-up) against the timetable; a leap that must go is re-aimed at good floor; bail off a
  sinking deck from 3.5 s before it sinks (was 2.2).

Stair hall
- Islands (WayMap.cs Islands): the floor flood follows steps, so floor across a gap that no route line crosses got no nodes.
  The other square of every glass pair was such a floor: when a square broke, every bot near the dais had no way (bursts of
  no_way right after each way_glass). Now every rim node looks 16 ways up to 3.5 m and floods what it finds (w_s4: each
  square 56-64 nodes and 79-92 links).
- Jump pad: the pad throws at its first touch, at its rim, so a jump aimed at its middle was thrown 0.8-1.1 m short and fell
  (121 of 239 throws in w_s1). Throw links now start from the floor beside the pad (side throws), the pilot hops on from there,
  and nothing jumps onto a pad's top (NotOntoPads).
- Dives: 77 dives measured from the 20 Hz record: pressed at the top of the jump, the hips come down 3.9 m on (median) and slide
  on the chest 1.5 m more (2.0 at p90). The planner had put the landing at the nearest floor across (2.4-3.5 m), so onto the
  1.8 m glass squares 197 of 209 dives slid off. A dive link now lands at DiveReach(dy, 3.6 m/s) and needs floor from 0.5 m
  short to 2 m beyond; beside the best-scored landing the planner keeps the best one a plain jump reaches. Falls a bot 12.6
  (w_s5) to 2.6 (w_s6).

## Why the carriage yard and the banquet hall get 0

The planner's field is built backward from the map's end. Where a move it does not have is needed (grab a wheel handle, push
the gate, climb, hold a rope), no node before that place has a way, so the planner gives up from the start (no_way 880-980 a
game) and the old one-line pilot drives. Their moving platforms all read "dead" (decks 50/50 and 20/20) for the same reason.
Needed, from the map reports (workflow_2b/maps_1217): carriage yard - grab and ride the lifting waterwheel, grab and push the
final gate, the conveyor belt as a mover; banquet hall - climb (plate stack, fountain tiers, ladder), grab (ladder, rope
chandeliers, the queen's collar), the kettledrums and the tablecloth as timed carriers. And a way to go as far as a way exists
when part of a map has none.

## Next

1. A real Unity build when no bot game runs, then the same runs again on it.
2. Steps 2 and 3 need these two maps: step 2 tunes on the garden and the carriage yard, step 3 examines the stair hall and the
   banquet hall. So the moves above come first (about 1-2 days), then step 2.

## Runs (C:/cf-gfx/botplay/runs)

w_g3, w_g4 (garden), w_s1-w_s6 (stair hall; w_s3/w_s4 20 s map checks), w_o1 (observatory), w_c1 (carriage yard), w_b1
(banquet hall), w_g5 (garden, all fixes). Seeds 1000 + 1000 i unless noted (w_g4 3000/4002, w_g5 5000/6000).

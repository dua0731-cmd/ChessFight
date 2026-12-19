# Is this the best way to build the bots? Check of 2026-12-17 (afternoon)

Asked by the owner. Method: four readers (own record, the eyes' design, prices of the alternatives, outside work), then three
designers working apart and one claim checker (workflow wf_1556fecc-b1e), then new runs and recounts by the coordinator.
Everything here is measured in headless runs or read from logs; nothing is verified in Unity or Steam.

## Verdict

Right road, wrong planner, wrong yardstick. All three designers, working apart, said "right road, change the target or order"
(confidence 64, 60, 60). Keep: rules that plan over the known future of the obstacles, one set of eyes for every map, people's
data to set skill and errors. Change: the planner (below), and what "good" means (people's per-beat table, not "fewer falls").

## Correction

`eyes_step1.md` and the 07:50 notes say eyes2 "crossed 48/48". 44 of those 48 were moved past the boats by the runner's rescue
(fall_loop, after 8 falls). By themselves: 4 of 48. Count rescues as failures from now on: `unaided.py`.

## New runs (build_eyes3, 4 matches = 48 bots each, 300 s, practised settings, relief off)

| map | eyes: crossed by itself | moved on by the runner | falls a bot | route bot: by itself | falls a bot |
|---|---|---|---|---|---|
| water garden | 5 | 43 | 10.79 | not run | - |
| carriage yard | 0 | 39 | 3.04 | 0 | 20.56 |
| grand stair hall | 0 | 23 | 15.33 | 0 | 35.75 |
| banquet hall | 0 | 0 | 3.29 | 0 | 18.08 |
| observatory | 1 | 32 | 14.06 | 1 | 26.90 |

For scale: the garden brain on the garden, same settings: 192 of 192 by themselves, 0.69 falls (r7_f2).

- **The seeing half carries over.** Exact poses on the four new maps: 165,888 checks, 0 misses. Movers it has to learn by
  watching do not: 1,340 of 2,083 checks missed in the carriage yard (RoamingCarriage), 5,790 of 13,298 in the stair hall
  (RollingSpawner, PendulumSwing).
- **The planning half does not work on any map.** It walks one route line and only chooses when to start. Most give-ups
  (eyes_stuck) name a gap: 768 of 1,470 in the carriage yard, 797 of 1,448 stair hall, 885 of 1,704 banquet, 457 of 510
  observatory.
- **On the boats the leap is no longer the main problem; staying on is.** 521 leaps in the boat zone, 376 landed on a boat, and
  223 of those (59 %) were in the water within 2.5 s (median 1.22 s), 133 of them without another jump. build_eyes3's fixes did
  remove slow take-offs (0 leaps more than 0.35 m/s under plan), yet boat falls only went from 11.75 to 10.02 a bot.
  The garden brain plans boat to boat with the time of each hop (SmartBot.PlanBoats / Hops / TryHop, with a crowd check); the
  eyes have no such idea.

## People's table is a good yardstick (people_beats.py, 78 section logs)

Mean falls a run, hardest first: banquet waltz 5.62, garden boats 5.04, stair hall glass stones 4.15, carriage yard loading shed
2.83, east wing under repair 1.55, garden drums 1.38, stair hall curved stairs 1.25, carriage yard canal 0.89.
- The owner's runs and the testers' runs rank 29 beats alike: Spearman 0.85.
- First rough exam on the four maps the eyes were not built on (rank_test.py): 0.82 over 19 beats (90 % range 0.61-0.94), but
  0.57 without the beats nobody falls on. The plain route bot gets 0.75 and 0.51. So the order of hard spots is partly right
  already, and not yet because the bots are like people.

## Why not another method

- Reinforcement learning: from scratch 0 crossings in 1,189 tries on the drums; cloned start about 5 %, against 96 % for the
  rules. Training ran at 92-143 steps a second here, and what is learned is lost when a map changes. Outside: on unseen maps a planner
  steering a learned body reached 85.9 %, end-to-end learning 69.6 % (GameRLand3D, arXiv 2112.11731).
- Copying people: 16 minutes of one person's movement exist; the nearest outside example used 48.6 hours from 28 people.
- Models that play from the screen (Lumine 2, NitroGen, Open-P2P): one player needs an RTX 5090 or a paused game, and none
  publishes precise-timing results.
- A brain written for each map works (the garden) and is the fall-back: about a day a map, again after each change.
- No study found measures any kind of bot against people's failures in a real-time physics game. The exam below is ours to set.

## Plan

1. Planner from platform to platform in time, general (the garden brain's boat planning, fed by the eyes' exact movers): get on,
   ride, get off; other pawns as movers; jump reach fitted from the 20 Hz records. Pass: garden 90 % by themselves and at most 2
   boat falls a practised bot; two of the other four maps at 50 % by themselves.
2. Few human limits, none named after a map (misjudged timing that grows with how far ahead, reaction, press noise, margin, learning
   over tries), tuned overnight by an optimiser to people's table on the garden and the carriage yard.
3. Exam on maps not tuned on (stair hall, banquet hall): agreement 0.6 without the beats nobody falls on, and clearly above the
   route bot's 0.51.
- If 1 fails: the coding AI writes a plan per map. If 3 fails: bots are kept for stuck and impossible spots only, and people's
  logs alone say what is hard.
- Parked: reinforcement learning, the garden-only movement fit. Later, with the owner's word (game code): record every player's
  movement in team tests, and find out why the match log wrote nothing on 12-09.

## Open

The people logs predate the easy ways of R1055-R1059. Runs were in practised mode without relief, people's 12-09 runs were mostly
newcomers with relief. 300 s cut many bots off. The war room, library and vault were not run.

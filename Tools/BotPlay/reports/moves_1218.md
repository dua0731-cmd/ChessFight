# The moves before step 2: grab, push, climb, ropes, timed carriers (2026-12-18, night)

JY on 12-17, asked "before step 2, build the grab, push, climb and rope moves the carriage yard and the banquet hall need?":
"응. 진행해줘". Step 1 (way_step1.md) had left these two maps at 0 of 24: the planner had no way across them.

Everything below is MEASURED with a bot DLL compiled outside Unity and swapped into the test build build_eyes3
(swap_bot_dll.py), flags `-botEyes -botWay`, practised people, no relief, 6 a side, `-botPilot <map>` from the map's start,
2 games a run, 300 s. Nobody has watched it in Unity or Steam: nothing here is verified. Counted with unaided.py: a bot the
runner moved on (a rescue) has failed.

Note for step 3: the banquet hall was to be one of the two exam maps. The moves were built and checked on it, so it is no
longer a clean exam of the planner. The planner and the moves are general (nothing in them names a map), but a clean exam
needs a map nobody looked at: the observatory has not been looked at since step 1 (nothing was fixed for it).

## Result

| map | run | by themselves | finished (incl. runner) | median s alone | falls a bot | rescues |
|---|---|---|---|---|---|---|
| carriage yard, step 1 | w_c1 | 0 / 24 | - | - | - | - |
| carriage yard | w_c11 | 24 / 24 | 24 | 105.3 | 2.50 | 0 |
| carriage yard | w_c12 | 24 / 24 | 24 | 95.0 | 1.75 | 0 |
| carriage yard | w_c13 | 19 / 24 | 24 | 102.2 | 1.67 | 5 |
| carriage yard | w_c14 | 23 / 24 | 24 | 117.0 | 1.12 | 1 |
| carriage yard, final DLL | w_c15 | 21 / 24 | 24 | 117.0 | 1.17 | 3 |
| banquet hall, step 1 | w_b1 | 0 / 24 | - | - | - | - |
| banquet hall | w_b13 | 3 / 24 | 7 | 275 | 10.17 | 3+10 |
| banquet hall | w_b14 | 7 / 24 | 20 | 205 | 3.79 | 14 |
| banquet hall | w_b15 - w_b19 | 0 - 7 / 24 | 0 - 11 | | 2.6 - 5.5 | |
| banquet hall, final DLL | w_b20 | 9 / 24 (38 %) | 14 | 215 | 1.67 | 14 |
| garden (step 1 map), final DLL | w_g6 | 24 / 24 | 24 | 113.2 | 1.17 (boats 0.38) | 0 |

Two games a run move these counts by two or three bots: the carriage yard's 19 - 24 of 24 are one result. Its rescues are
all at one place, the pool under the lifting wheel (checkpoint 4, 124 - 129 s), where the field arrives together. The
garden check (w_g6) is the same as step 1's w_g5 (24 / 24, 114.2 s, 1.08 falls): the changes made for these two maps did
not undo the garden.

The banquet hall's bots that do not finish are mostly still in the chandelier ropes when the 300 s end: the ropes, not a
wall, are what is left there.

## What was built (bot files only; no game code changed)

Carriage yard
- Riding the lifting waterwheel by its paddles (WayMap.Hands.cs, WayPilot.Hands.cs): links from the apron edge to where the
  release throws; the pilot faces the wheel, walks in, holds the button only as it jumps (a held button grips neighbours or
  the rim, locks the facing and anchors the jump), and times the jump so the palm meets the paddle board (PalmMeets).
- Pushing the final gate (PushGate): links in front of it to behind it.
- A crowd at the wheel: a bot whose spot has somebody on it moves to a free spot of the same kind (FreeSpot).

Banquet hall
- Springs (WayMap.Springs.cs): the timpani launch pads as timed throws (on the pad as it fires).
- Ropes (WayMap.Ropes.cs, WayPilot.Ropes.cs): the chandeliers as timed links (take on the beat, hang, let go at the planned
  moment); a fallen or proven loose chandelier is taken off the map as it happens.
- Leap climbs (WayMap.Climb.cs): a wall across a gap taken by a run and a jump with the button held (the ladder to the
  loft).
- Holding a ride's handhold (WayPilot.Holds.cs): on something that carries a grab-only part (the queen's collar), held
  while the ride lasts, let go 0.6 s before the run to the edge.
- Walking round on a platform (WayPilot.DeckWay.cs): on a deck whose floor does not run straight across (the waiter's tray
  round the plate stack), round by one spot that sees both ends; walk times for the deck's choices counted that way.

## What the logs showed, and the fix (each found in the logs first)

- Waltz, 10 falls a bot (w_b13): bots stood on the turning couples and were thrown off. Now they hold the collar: 46 - 56
  holds a run, waltz falls 10.1 -> 1.5 a bot (the rest of that beat's falls are falls from the ropes above it).
- Fountain tiers (w_b13): the third 2.83 m tier begun with a fifth of the stamina, fallen from half way (37 off_wall). A
  climb now waits for breath enough for all of it (a wall goes by at about 0.85 m/s, 1/8 of the stamina a second).
- Plate stack (w_b13): bots pressed against the stack for seconds on the way to a climb on its far side (a straight line
  through it), and hopped at the wall the moment they came to its foot at 3 m/s. Now round the stack (DeckWay), slowing
  as they come, hopping only once stopped against it.
- A step off the stack top onto the table, level with it, was counted a failed leap (66 cancels); now an arrival.
- Ropes: the hands take the nearest rope in reach. At a candle beam the rope before ends its swing as the next begins, and
  13 of 24 takes in w_b15 were of the wrong rope (the bot flew back). Now the button is held only while the planned rope is
  the nearest, and the planner keeps only takes where it is nearer than any other by 0.1 m: wrong takes 0 - 2 of 52 - 83.
- Ropes: a bot facing 120 degrees away 0.5 m off the spot (w_b13) missed. Tried in w_b15 - w_b19: waiting for the next
  swing, a queue at each rope, waiting behind the spot, then beside it. A careful bot is a slow one: a queue at each rope
  kept most of the field there past the 300 s (w_b15: 0 by themselves). What stayed: a facing up to 100 degrees off is
  enough (the hands are 0.22 m ahead of the hips and reach 0.7 m); a swing is let go by only when far off or with the back
  to it; aside only for somebody standing on the spot itself; takes planned facing the way of travel (+2 s on the other).
- After the ropes, a bump on the great chandelier's rim or at the balcony knocks a bot off: not fixed.

## On the real build (step 7: build_way1, 12-18 01:53, game main e3d05c93; one run of 2 games a map)

| map | run | by themselves | finished (incl. runner) | median s alone | falls a bot | rescues | step 1 |
|---|---|---|---|---|---|---|---|
| garden | w1_g | 24 / 24 | 24 | 113.2 | 1.17 | 0 | 24 / 24 (w_g5) |
| carriage yard | w1_c | 22 / 24 | 24 | 109.1 | 0.75 | 2 | 0 / 24 |
| stair hall | w1_s | 22 / 24 | 24 | 146.9 | 2.50 | 2 | 23 / 24 (w_s6) |
| observatory | w1_o | 18 / 24 | 22 | 152.7 | 5.50 | 6 | 18 / 24 (w_o1) |
| banquet hall | w1_b | 7 / 24 | 9 | 252.7 | 1.62 | 26 | 0 / 24 |

build_eyes3, where the DLL was swapped, was built from the same game (main e3d05c93) and the bot code is the same, so these
runs and the ones above differ by chance only (banquet 7 here, 9 in w_b20). 19 of the banquet's 26 rescues are "no progress"
at checkpoints 207 and 208, the ropes (10 in w_b20); 15 bots were still inside when the 300 s ended.

Agreement with people's falls a beat (rank_test.py; people_beats.py, 78 section logs):
- exam maps, banquet w1_b + stair hall w1_s: 0.77 over 13 beats, 0.71 without the beats nobody falls on (8 beats, 90 % range
  0.39 to 0.95). The same with w_b20 + w_s6: 0.75 and 0.49 (6 beats). One run a map moves the second number by 0.2, so the
  step-3 bar (0.6, and clearly above the route bot's 0.51) is read only on more games a map.
- tuning maps, garden w1_g + carriage yard w1_c: 0.71 over 9 beats, 0.61 without (7).
- The order is near, the size is not: people fall 5.6 times a run in the waltz and 4.2 on the glass stones; the bots 1.4 and
  0.7. Making the bots fail where and as often as people do is step 2's work.

## Open

- The ropes: 286 swings were still let go by in w_b20 (148 with the back to the rope, close to the spot). The bots that
  land from the rope before walk back to the next rope's spot and arrive facing the wrong way.
- Crowds on narrow floors (the great chandelier's rim, the balcony, the candle beams): bots bump each other off.
- The carriage yard's median went from 95 s (w_c12) to 117 s (w_c14) with the crowd switch: more cancels (no_spot 9 and 27).
- Every map was run once (2 games) on the real build: read the counts as plus or minus 2 - 3 bots.

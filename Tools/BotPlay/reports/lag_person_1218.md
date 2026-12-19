# 2026-12-18 - the way planner's lag, and the person layer on every map

MEASURED, not verified (JY has not played it). JY 12-18 ~04:40 on build_play1: "렉이 너무 심해서 처음만 보고 바로 껐어 ...
걔네들끼리 동선이 다르지도 않고, 서로 방해도 안하는거 같고." JY: "네, 렉부터 시작해", then (asleep) "keep going for hours".

## Lag

Same answers as before (verify mode `-botWayVerify`: keep, clear, touch, deck 0 differences in 22 000 / 8.5 M / 12.7 M checks
on the garden and 41 000 / 15.3 M / 25.1 M on the carriage yard; lag_c3 = lag_c1 position for position over 90 s):

| carriage yard, 90 s, seed 1000 | before (lag_c1) | after (lag_c10) |
|---|---|---|
| map tick | 20.2 ms | 1.6 ms |
| plan (search) | 15.6 ms | 4.4 ms |
| slowest search | - | 74 ms (101 before the step poses) |
| map ticks over 25 ms | - | 43 (82 before FreshFirst 12) |

What changed (bot files only):
- Danger marks: a box test on prepared shapes (`BotEyes.Prepare/Touches`), a mover's marks kept between steps when its
  pose repeats, decks culled by a box that reaches a body's height down, the clear windows read 64 steps at a time
  (`ClearFast`), a mark a step already has is not looked for again (exact: `Put` would leave it).
- Flights: answers kept per (link, 0.05 s step) for the exact movers (`FlightOpenKept`, 2^18 slots), and on a miss the
  movers' poses come from the eyes' pose cache (`MeetsMoverStep`); a mover farther than all its shapes reach is passed in
  one test (`Beyond`).
- Real time only (simulated runs keep none of these; `-botWayBudgets` / `-botWayBudget plan|cut|fresh` turn them on there):
  the way's work of a frame kept to 5 ms (`PlanRoom`; one plan-less bot a frame may go past it, `ForceRoom`), a search
  stops at 20 ms and takes the safest place found (`SearchCutMs`), a fresh danger's batch laid 12 steps at once and the
  rest 3 ms a tick, the next section's map brought up to the clock 3 ms a tick once the team's first bot is 25 s from its
  section's end (`WayMap.Warm`, `WayWorld.Warm`). The maps are still made at the go (a stop of ~2.7 s there): made in the
  wait before it (`-botWayEarly`, 0.4 s before the go) the war room came out with 20 757 nodes for 41 022 and the stair
  hall with 50 035 for 49 953 (rt5) - something in them is set at the go.

Whole match, seed 96441 (JY's course: carriage yard, drawbridge, stair hall, procession, war room, throne hall E):
- simulated: prebuild 3215 -> 2999 ms, the crown 489.7 -> 482.2 s, slowest search 132 -> 76 ms, searches over 25 ms 72 -> 19.
- real time (rt3, headless, `-botFps 60`): during play 48 - 60 fps, the worst frame of each 5 s 17 - 44 ms, one of 85 ms at
  the start (8 plan-less bots in one frame: now one a frame). The way's share at the carriage yard's busiest: 230 - 420 ms
  a second.
- Budgets' cost (simulated, seed 96441, 5 games at once): all 513 s, the search cut alone (12 ms) 499, fresh 489, plan
  budget 497, none 482 (another run without: 493 - one run is +-10 s). The cut was raised to 20 ms.
- Found: a windowless real-time run with an uncapped frame rate (frames of 1 - 5 ms) saw another course (the carriage yard
  with 3 regions for 18, a war room with 18 decks for none). JY's window (runs/jy_full) saw the right one. Real-time tests
  without a window now pass `-botFps 60`.

## The person layer on every map (`-botWayNoSocial`, `-botWayNoTaste`: off)

- Route taste (`WayPilot.TasteFor`): each bot likes the ground its own way (smooth noise, 3 - 8 m cells, weight 0.4 - 1.3
  added to the walk's price as Risk is). Stair hall, mean distance between two bots' paths: none 0.84 m, weight 0.2 - 0.65
  0.97 m, three times that 2.65 m (stuck 42 for 27); the default is now 0.4 - 1.3.
- `SmartBot.WaySocial.cs`: the garden person layer's part that any section has, on the same persona numbers - a shove or
  grab on one in its way (Scuffle), a hunter's or joker's chase (Aggression), revenge on whoever knocked it down (Revenge),
  a hold of 0.7 - 2 s that hauls its catch back and may end in a throw (Toy), a tackle from 1.2 - 2.8 m. Only where its way
  is calm (`WayPilot.Calm`: on the floor, nothing timed, nothing coming over it for 1.5 s) and the floor to the other one is
  open (`OpenLine`), within its social budget (Budget, BudgetRefill).
- Travel dive-hops for practised bots (the garden gait's habit): about 8 a minute on calm open floor along its way, 7 in 10
  from a jump.
- f10 (seed 96441, taste and the first rates): 102 social acts a match for 12 bots (65 shoves, 12 hunts, 25 revenge), 20
  holds, 22 tackles, 9 throws; the crown 495 s (482 - 493 without).
- First version everywhere (p runs): the stair hall 50 falls for 21, the banquet 39 rescues for 19, crown +31 to +172 s.
  Now taste is off within 1 m of an edge (all of it 3 m in), a social act needs 1 m to the edge where it stands and 0.8 m
  along the floor to the other one.

Three whole courses, simulated, off (`-botWayNoTaste -botWayNoSocial`) -> on:

| seed (first section) | crown s | falls | stuck | rescues | social acts / holds / tackles | dive-hops |
|---|---|---|---|---|---|---|
| 1000 (garden) | 564 -> 594 | 84 -> 93 | 10 -> 19 | 1 -> 2 | 84 / 10 / 18 | 251 |
| 2002 (carriage yard; banquet) | 681 -> 605 | 84 -> 69 | 45 -> 39 | 19 -> 13 | 81 / 19 / 16 | 223 |
| 11500 (garden) | 605 -> 572 | 98 -> 111 | 17 -> 13 | 2 -> 4 | 65 / 9 / 13 | 211 |

Mean distance between two bots' paths, off -> on: garden 1.00 -> 1.42 and 0.99 -> 1.51 m, stair hall 0.75 -> 1.24 and
0.80 -> 1.22 m, banquet 0.63 -> 1.06 m, carriage yard 3.03 -> 2.37 m.

## Second round: each bot's sprint rhythm and its restlessness in a wait (12-18 ~10:45 - 11:30)

- Sprint rhythm (`-botWayNoRhythm` off): every way bot let go of the sprint key at 35 % of its breath and took it again at
  80 %, all in step. Now each its own: lets go at 10 - 40 %, takes it again 10 - 60 % higher (JY's garden recording, the
  gait fit: 15 % and 25 %).
- Restless in a wait (`-botWayNoFidget` off): 3 bots in 10 stand still; the others jump on the spot 0.1 - 0.6 times a
  second where their plan waits on the floor (not before a boarding), with 1.5 s or more of the wait left, 0.7 m or more
  from an edge, nothing coming over the spot for 1.2 s. A way bot waits about a tenth of a match (63 s of 594).
- A breath reserve before leaps (`-botWayReserve`, off): within 6 s of a planned leap it kept 35 %. Four garden runs with
  it: 65 falls, 12 moved on; without: 51, 7. The banquet's waltz: 17, 29, 59 falls with it, 29 and 68 without - one run
  is no measure there.

Whole courses (simulated), r = taste + social + hops, s = + rhythm, w = + rhythm, reserve, restless:

| seed | r crown | s crown | w crown | r / s / w falls | w restless jumps |
|---|---|---|---|---|---|
| 1000 | 594 | 584 | 630 | 93 / 138 / 95 | 32 |
| 2002 | 605 | 808 | 651 | 69 / 108 / 72 | 9 |
| 11500 | 572 | 569 | 576 | 111 / 78 / 90 | 32 |

Real time, seed 96441 (JY's course), headless at 60 fps:

| run | what | carriage yard first out | crown | fps mean (lowest) | worst frame | frames over 50 ms |
|---|---|---|---|---|---|---|
| rt3 | lag cut, no person layer | 143 s | 539 s | - (48) | 85 ms | - |
| rt5 | + taste, social, hops (maps before the go: wrong) | 94 s | 499 s | 59.7 (48.3) | 74 ms | 2 |
| rt6 | + rhythm, restless; maps at the go (right) | 93 s | 485 s | 59.5 (46.5) | 83 ms | 3 |

rt6: 92 social acts, 22 holds, 12 tackles, 9 throws, 198 dive-hops, 14 restless jumps; the stop at the go 2.7 s.

## Third round: a bot that stood still for a minute (fixed; the route taste's fault)

`way_idle` (new): a line every 8 s while a bot stays within 0.6 m of one spot. In six garden runs (gI) it showed the bots
that stood 40 - 60 s at the garden's east lock (27.6, 3.8, 71.9) and west landing (-25.9, 1.8, 63.6): a plan, not lost,
"rest", one step - the search found resting on its spot cheaper than any walk. A rest's waiting was priced at 1 a second,
a walk at Risk plus the bot's taste, up to 2.3 a second, so a bot that disliked all the ground round it (taste weight
over 1, the second version's 0.4 - 1.3) stood. Four prices for the wait, six garden runs each (seeds 1000 2500 11500
7000 3100 4200), and the banquet's course (seed 2002) once:

| a rest's wait, a second | stood (way_idle) | moved on | falls | west landing | last out, summed | banquet first out |
|---|---|---|---|---|---|---|
| 1 (gI, before) | 4 bots | 8 | 66 | 15 | 996 s | 351 s (w2002) |
| 1 + its most taste (gJ) | 0 | 0 | 62 | 6 | 877 s | 457 s (x2002) |
| 1 + the taste where it stands (gK) | 2 (by edges: taste cut to 0) | 2 | 55 | 6 | 844 s | 382 s (y2002) |
| 1 .. its most taste + 0.1 (gL) | 1 | 12 | 80 | 37 | 974 s | - |
| 1 + the taste where it stands, before the edge's cut (gM, kept) | 1 (not taste's) | 1 | 61 | 11 | 845 s | 351 s (m2002) |

`WayMap.TasteRest` (gM). The one left stood at the west landing after a fall: respawned there, it waited for Bobbing
platform P1, which had gone, for 60 s until moved on (gM3100; the same in gI3100 and gL3100).

## Fourth round: pressed against a step (fixed)

way_idle found a bot standing 8 - 24 s in the banquet at (16.3, 7.3, 257.8) with a walk plan of 43 steps (x2002, m2002):
its move pressed into a 0.7 m step while it slid about along it at up to 2 m/s, so `Blocked` (a jump after 0.55 s below
0.5 m/s) never fired. Now `Blocked` jumps when the bot got less than 0.4 m in 0.7 s with its move pressed. Six gardens:
falls 61 -> 58, moved on 1 -> 0, the rest equal; the banquet's course (seed 2002): crown 665 s both, no bot stood at the
step (bk2002); seed 3002 the same as before (bk3002).

Real time, seed 96441, the DLL before this round (rt7): crown 483 s, carriage yard first out 90 s and last out 141 s
(rt6: 156), the stair hall's last out 364 s (rt6: 399), 59.4 fps on average (45.9 at the lowest), worst frame 93 ms, 3
frames over 50 ms, no way_idle line.

## Fifth round: the king's study's first gap (fixed)

The royal library ("왕의 서재") has no way map across it (its typewriter door is shut when the map is made), so the route
bot walks it (`RouteBot`, the runner's `RouteOnly`). Its start table ends 2 m short of the dispatch table (the course's
"Dispatch table after jump"); the route bot jumped when the floor 1.6 m ahead ended, at 3.6 m/s - 2.5 m in the air -
and came down in the gap: 125 falls a match there, every bot carried over by a `fall_loop` rescue (m3002, bk3002).
Now the route bot runs on to the floor's last 0.2 m (`EdgeAhead`), sprints at a gap it sees 1.6 or 3.2 m ahead, and
dives at the jump's top when the far side is past its jump's reach (`FarSide`, `RoyalVaultRules.JumpReach`).

| seed 3002 course | falls in the study | rescues in the study | crown |
|---|---|---|---|
| before (m3002, bk3002) | 125, 125 | 43, 43 | 811 s, 825 s |
| now (rg3002) | 0 | 32 | 765 s |

A study pilot (`-botPilot library`, lib2): 1 fall, all 12 over the gap by themselves (7 jumps, 5 dives), all past both
books to the seal island. Seed 1000's course (rg1000): the moat drawbridge's route-walked corridors fell as before
(none); its observatory (a way section) 70 falls, within the 41 - 70 of the last six versions.

## Sixth round: the memory typewriter (a skill)

The typewriter (`TypewriterStairs`): five rows of round keys (1.4 m round, 2.8 m a row on, each row 0.32 m over the one
before) up to its inner sill; a row is crossed on the key its clue names (the clues stand along the route before it),
any other key or the bed between them throws the pawn back at 12 m/s. The bots walked straight at it and were thrown
back until the net moved them on. `SmartBot.Typewriter.cs`: in a route-walked section, near a typewriter, the bot is
told the named keys (`TypewriterStairs.IsSafe` - as one who read the clues), walks (no sprint) at the named key of the
first row ahead of it, hops when that key's rim is near, and hops off the last row onto the sill (walked, a foot found
the bed between the round key and the sill's edge: 58 of 60 throws at the last row in the first try, lib3).

| study pilot, seed 3002 (150 s) | over the typewriter by itself | thrown at the typewriter | past the door (cp 4) |
|---|---|---|---|
| route bot only (lib2) | 0 of 12 | - (stuck, rescued) | 0 |
| keys, walked onto the sill (lib3) | 2 of 12 | 247 | 2 |
| keys, hopped onto the sill (lib4) | 12 of 12 | 0 | 12 (first at 45 s) |

| seed 3002 course | study falls | study rescues | study stucks | crown |
|---|---|---|---|---|
| this morning's fix (m3002) | 125 | 43 | 54 | 811 s |
| + gap from the edge (rg3002) | 0 | 32 | 43 | 765 s |
| + typewriter keys (tw3002) | 0 | 8 (the chess board) | 14 | 631 s |

Seed 5005's course (no study; tw5005 against fz5005): crown 555 s / 594 s, rescues 21 / 23 - no change elsewhere.

## Seventh round: the giant chess board (a skill)

The study's last beat (`GiantChessCourse`): an 8 x 8 board of 10 m squares on which two giants replay a game. A piece
fills its square; the square a flying piece will land on lights red, then the squares the moved piece attacks light red
and strike - whoever stands on one is thrown back hard. The route walked straight down the board into the pieces.
`SmartBot.Chess.cs`: on a board, the bot reads the plates the course shows (the red warning plates, the gold borders of
the squares a piece holds) and steers as a person would: of 16 ways, the one that goes on furthest with no piece in the
next 4.5 m and no red square ahead; on a red square, the one that leaves it soonest for a quiet square; with nothing
better than its quiet square, it waits for the red ahead to strike.

| study pilot, seed 3002 | over the board by itself | thrown on the board | stuck there | moved on |
|---|---|---|---|---|
| route (libC, 240 s) | 3 of 12 (164 - 179 s) | 72 | 15 | 9 |
| chess skill (lib5) | 12 of 12 (11 by 101 s) | 6 | 1 | 0 |
| chess skill, seed 3101 (lc3101) | 10 of 12 (by 93 s) | 8 | 2 | 2 |
| chess skill, seed 3202 (lc3202) | 12 of 12 (by 136 s) | 23 | 1 | 0 |
| chess skill, seed 3303 (lc3303) | 12 of 12 (by 160 s) | 11 | 1 | 0 |

(Over the typewriter by itself in all four: 48 of 48.)

| whole course | study: bots' time through it | study downs / stucks / moved on | crown |
|---|---|---|---|
| seed 3002, typewriter only (tw3002) | 149 - 165 s | 75 / 14 / 8 | 631 s |
| seed 3002, + chess (ch3002) | 114 - 144 s | 32 / 6 / 2 | 607 s |

Courses without the study run the same code paths (the typewriter and chess steps find nothing there): crown 555 / 563 s
for seed 5005 (tw5005 / ch5005), 668 / 816 s for seed 8008 (fz8008 / ch8008), 936 / 990 s for seed 4004 (fz4004 /
ch4004). Those gaps are run-to-run spread under parallel load: the garden alone, unchanged, differs by 5 - 9 s between
the runs, and ch8008's crown waited on three white bots caught in the war room's lower floor (아래층 · 돌아가는 계단, where
a fall off its conveyor lands). (`WarRoomComplete.prefab`, despite its name, is the library's course - RoyalLibrarySection
- not the war room's: the war room has no chess board.)

Real time, seed 3002, this version (rt8, alone): crown 628 s (simulated 631 s), 59.8 fps on average, 56.7 at the lowest,
worst frame 80 ms, 4 frames over 33 ms and 2 over 50 ms (rt7, seed 96441, the version of the third round: 59.4, 45.9,
93 ms, 49, 3).
With the chess skill too (rt9, JY's build build_play1, alone): crown 656 s, 59.8 fps on average, 51.6 at the lowest,
worst frame 76 ms, 6 frames over 33 ms and 2 over 50 ms - no cost to see.

Still carried over by rescues in the study (no skill yet):
- at the foot of the typewriter's inner descent (z 539.5 in this course) every bot rescued to the study's checkpoint 3 was
  knocked down every 1 - 1.5 s, 20 s and more, until the next rescue. Likely a course defect, worth a look in Unity:
  `RoyalLibrarySection.Build` puts the course's own checkpoints at the tables' height (`Flat(Local(cp.position))`,
  y 0), and checkpoint 3 stands on the typewriter's inner descent, whose top there is 0.8 m higher (the eyes' floor:
  18.6 over 17.8 at z 536.8). A pawn put there is under the descent, on the typewriter's base (17.0), in the space
  under the sill and the descent that joins the keyboard well - and the typewriter throws back any pawn standing in
  its well (`TypewriterStairs.CheckSupport` -> `Hit`, once a second). A player who respawns at checkpoint 3 may meet
  the same. (Game code not touched.)
- the giant chess board: walked straight at, blocked by the pieces.

## Eighth round: the war room (국왕 작전실) - wait for the conveyor, ride it clear of the shots, push the great door

Before (wr0 / wr0b, the section alone, seeds 5005 / 8008): all 12 fell to the lower floor at the start and 12 of 12
were moved on by the rescue. Built (commit 9a81194e): `SmartBot.Conveyor.cs` (the shuttle's ends from its driver, the
floor's edges by raycast; wait at the edge, board when the deck stays or from the drum, ride a spot of its own that
scans the deck for the cannons' blasts in the next 4.5 s and any turret streak it has seen charging, stand ready while
it arrives, hop over the far drum), `SmartBot.Gate.cs` (a shut PushGate on the route: walk to a leaf, hold it and walk
it open, let go and walk through), `SmartBot.WayBack.cs` + `WayWorld.BackOf` (a back map for a section with no way of
its own: from the lower floor up the stairs to the route).

| run (5005 / 8008) | falls to the lower floor | knock-downs on the deck | moved on | through the door alone | median s | last s |
|---|---|---|---|---|---|---|
| wr6 | 18 / 17 | 36 / 31 | 3 / 2 | 9 / 10 | 60.9 / 59.6 | |
| wr8 | 23 / 9 | 39 / 31 | 2 / 0 | 10 / 12 | 91.9 / 40.7 | |
| wr9 | 10 / 5 | 25 / 26 | 1 / 0 | 11 / 12 | 58.2 / 38.7 | 125.1 / 124.6 |

Full courses (try_full.sh, all of the course): the war room's moved-on count went from 11 (ch5005), 9 (ch8008) and 6
(fz8008) to 0 in all four new courses (wn5005, wl5005, wn8008, wl8008); crowns 558 / 518 s (5005), 798 / 704 s (8008).
Left there: turret streaks still down a few on the deck; the south stair's door onto the start floor catches a climber.

Two more in this round (commit 4fbec970): the person's seat is fair game for the way-map social acts (`WsFair`: in
JY's 14:41 game he dove at the bots 74 times and no bot shoved him, went after him or paid him back - the seat has no
way planner, and fair game needed one), and an own line on wide open floor (`WayPilot.OwnLine`), off unless
`-botWayOwnLine`: it cut "within 1.5 m of another while running" from 45 to 41 % (5005) and 54 to 47 % (8008) but
"in line behind another" hardly moved (24 -> 23 %, 17 -> 17 %), and falls rose in the stair hall (29 -> 36) and the
banquet (68 -> 90). Bunching is a matter of pace and timing (all start together and wait at the same timed things),
not of lanes.

## Ninth round: the garden's fight core on every map (v2), travel dives by skill, a first look at each new jump

JY (12-18 15:47, on build_play1): "before, in the garden, they fought and traded blows like people, with no lag and
light". The garden's person layer (`SmartBot.Social.cs`, `Gang.cs`, ~2,500 lines) runs only with `-botPilot garden`;
the full course runs `SmartBot.Eyes.cs`, whose social layer (`SmartBot.WaySocial.cs`) was a 350-line cut of it. His
15:20 game (a normal one, to the end, seat W1) is the yardstick (scratchpad person_vs_bots.py, sec_rhythm.py,
fight_sum.py):

| his 15:20 game | JY | the bots |
|---|---|---|
| still | 36 % | 21 % |
| sprinting | 31 % | 41 % |
| within 1.5 m of another | 17 % | 40 % |
| dives a minute | 19.6 | 3.2 |
| jumps a minute | 17.1 | 11.1 |
| knocked down a minute | 16.5 | 4.8 |
| falls a minute | 2.0 | 1.1 |
| knock-downs answered within 10 s | 28 / 60 (47 %) | 16 / 64 (25 %) |
| dives a minute: garden / stair hall / observatory | 28.9 / 17.7 / 15.8 | 3.7 / 4.7 / 3.4 |
| still: stair hall / observatory | 38 / 30 % | 4 / 7 % |

Built (bot files only; each with a switch back):
- v2 fight core (`-botWayFightV1`: v1): grudges per racer, heat, one revenge roll as it gets up (near / far), kept over
  a timed stretch; Toy, Rescue, Feud, grudge hunts; the chain cap (4 knock-downs a pair in 30 s: 20 s walk-off). A
  payback, a rescue or a grudge goes for its one wherever it stands (`WsFair` loose).
- The chase under way needs only the next 1.6 m clear for 0.6 s (`WayPilot.ShortClear`) and holds still for 1.5 s at
  most for something passing; v1's whole-line `OpenLine` + `Calm` ended 12 of 19 paybacks in fv1000 ("not_calm").
- Travel dives (`-botWayHopV1`: the first rate): every bot by its own mean gap (good 2.4 - 3.6 s, average 3 - 5,
  novice 7 - 11) wherever it is not busy (`WayPilot.Busy`), from 1.6 m/s, a dive from the ground when there is no room
  for the jump first; counters of why a due dive did not go (`hop_*` in smart_summary).
- Look first (`-botWayNoLook`): the first time it comes to a jump, a ride or a rope it stops 0.3 - 2.6 m short and looks
  for its persona's FirstLook x 0.5 - 1.2 (novice 2.5 s, average 1.5, good 0.8), then plans from there.
- The social layer's time in real time: `soc_ms_s` in frame_stats (all bots summed, ms a second), beside `way_ms_s`.

Full courses (try_full.sh, simulated), v2 first cut (fv) -> chase only (fx1000: no look, hop v1) -> all of it (fw) ->
the final (fh: dives from 1.6 m/s and from the ground):

| seed 1000 / 5005 / 8008 | fv | fx1000 | fw | fh |
|---|---|---|---|---|
| answered within 10 s | 25 / 18 / 21 % | 39 % | 31 / 30 / 21 % | 35 / 42 / 30 % |
| feuds (3+ on one in 30 s) | 4 / 3 / 2 | 15 | 10 / 6 / 4 | 14 / 11 / 6 |
| pairs trading both ways | 14 / 10 / 10 | 23 | 17 / 13 / 17 | 22 / 18 / 11 |
| grabs | 10 / 10 / 11 | 20 | 19 / 9 / 23 | 14 / 16 / 7 |
| crown | 621 / 559 / 797 s | 621 s | 661 / 575 / 701 s | 617 / 563 / 656 s |
| falls | 118 / 39 / 134 | 150 | 130 / 49 / 82 | 119 / 66 / 61 |
| moved on | 3 / 13 / 39 | 3 | 4 / 13 / 28 | 5 / 14 / 26 |
| dives a minute: garden | 3.7 / 3.7 / 3.2 | 2.9 | 4.3 / 4.1 / 4.9 | 5.5 / 5.3 / 5.4 |
| dives a minute: stair hall | 4.4 / 3.9 / - | 5.1 | 6.5 / 6.4 / - | 7.9 / 7.9 / - |
| still in the stair hall | 3 / 7 % | 4 % | 9 / 9 % | 9 / 11 % |
| within 1.5 m while running | 38.5 / 39.5 / 47.4 % | 34.9 % | 36.4 / 45.2 / 50.7 % | 34.6 / 42.2 / - % |

- More fights mean more knock-downs and more falls where a fall is near (the stair hall 29 -> 54 on 1000, the garden
  10 -> 17 on 5005); JY fell 2.0 times a minute, the bots 1.1 - closer to him, not further.
- The banquet's waltz (8008): 123 falls (fv) -> 65 (fw) -> 49 (fh); its social acts went down (29 v1 -> 22 v2), so the
  first figure was not the fights'. Every fall there is "kill" from the queens' shoulders (5 m up).
- Why a due travel dive did not go (fh, % of the due ones): busy 29 - 35 (a leap's run-up, a boarding plan, a deck, a
  rope), not grounded or diving 19, under 1.6 m/s 17 - 30, no clear floor 3 - 13, someone in the lane 3 - 7. The stair
  hall pilot (hs1 -> hs2, 240 s, two seeds): dives a bot-minute 4.5 -> 5.4, falls 88 -> 89.
- Still a third of JY's dives, half his time standing in hard places; bunching unchanged (pace and timing, eighth round).
- Lag (real time, `-botRealtime -botFps 60`, the stair hall pilot, 224 s, seed 1000, both at once; scratchpad
  frame_sum.py): the old fights (rtv1: `-botWayFightV1 -botWayHopV1 -botWayNoLook`) 59.3 fps, 5 frames over 50 ms (all
  in the first second: the maps made at the go), the social layer 0.4 ms a second for all 12 bots (at most 1.7), the
  way 33 ms a second; the new (rtv2) 59.2 fps, the same 5 frames, 0.4 ms (at most 2.1), 33 ms. In the same runs:
  knock-downs 172 -> 305, answered within 10 s 25 -> 39 %, dives a bot-minute 2.1 -> 4.5, 136 looks.

## Open (measured, in every version, not the person layer's)

- A bot off the map (no node within 1.6 m) is steered by the eyes pilot, which stood 16 s in the carriage yard at
  (17.5, 0, 107.7) (x2002).
- After a fall at the garden's west landing a bot may stand in a "rest" plan for 50 s and more (fz4004: W3 and B3 while
  B4 boarded Bobbing platform P1 from a metre away; gM3100 B6). Cause: `WayMap.HopFailed` prices every boarding from the
  floor to P1 up to 6 more after failed ones, the landing's static V does not, so "rest and board later" wins every
  replan. Tried and dropped: impatience (after 12 s on one spot, +0.25 a second on any rest, at most 8): six gardens
  falls 58 -> 66, moved on 0 -> 7, last out summed 846 -> 965 s - the bots paced and fell at the landing instead of
  standing (gN). The boarding there is hard (fall_loop rescues at the landing); a fix belongs in V (the failures) or
  in the boarding itself.
- The king's study: its first gap, its typewriter and its giant chess board fixed (fifth to seventh rounds); what is
  left there: the respawn under the descent ramp (a course defect, above).
- The laundry mini-game: 6 - 12 moved on every course that has it (the stations); the war room: 0 since the eighth
  round (was 6 - 11); the royal vault: 108 falls in fz4004 (four new courses fz4004 - fz8008).
- The garden's west landing (seed 11500 above all): bots board Bobbing platform P1 in a crowd of 5 - 6 within 2 s and fall
  again and again (7 moved on in w11500).
- The banquet: the chandeliers' rope queue holds most of the field (14 - 39 stuck a match, q2002 32 without the person
  layer), the waltz 17 - 123 falls a match (49 in fh8008, ninth round).

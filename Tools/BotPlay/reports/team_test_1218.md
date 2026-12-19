# 2026-12-18 - the team test's play records (four people) and JY's two games with the bots

MEASURED, not verified. Seats only: no names or Steam ids are copied here.

Sources:
- The team test (18:00 meeting; a Steam test build with main's R1116 PawnRushPlayRecord). JY's PC was the physics host
  ("물리 담당") in all three rounds, so its host files hold every seat at 20 Hz:
  `PlayRecords/pr_20261218-193220-2d53_c80af1e9-{0,1,2}_host.jsonl.gz`. The log sharing also brought the three other
  players' pc files (camera, raw keys, frame rate, their own settings) for rounds 0 and 1 to JY's PlayLogs; round 2
  was cut when three players left at about 337 s, and its pc files did not come. Unpacked copies: runs/team1218_r0..r2.
- JY's two games on build_play1 (code 73e4a9e6) after the meeting: `pr_8779_20261218_202533` (473 s) and
  `pr_7651_20261218_203355` (875 s); copies in runs/jyplay1218a and runs/jyplay1218b.
- The game's console showed "Script error (PawnRushPlayRecord): Start() can not take parameters." twice: the recorder's
  file-start method was named Start(round, kind). It is called directly, so the files were written (above); main's
  03b35ff3 renamed it StartFile.

## The team test

| round | sections | length | ended |
|---|---|---|---|
| 0 | 나이트 마구간, 정문 의장 광장, 왕실 시계탑, 왕의 행차 회랑, 왕실 금고실, 국왕 알현실 E | 859 s | team 1 won |
| 1 | 깃발 연무뜰, 정문 의장 광장, 왕궁 주방, 왕의 행차 회랑, 왕실 옷방, 국왕 알현실 E | 730 s | team 0 won |
| 2 | 깃발 연무뜰, 정문 의장 광장, 왕실 초상화 회랑, 왕의 행차 회랑, 왕실 옷방, 국왕 알현실 E | 343 s | three left |

Three a side: four people (W1, B1, W2, B2; JY is B2 and the host) and two room bots (W3, B3) that stand
(SteamPawnRushLink.FixedUpdate gives bots no input).

## People and bots side by side (person_vs_bots.py, fight_sum.py)

| | people, team test (r0 / r1 / r2) | JY in the bot games (a / b) | bots in the bot games (a / b) |
|---|---|---|---|
| still | 29 / 36 / 45 % | 24 / 48 % | 29 / 28 % |
| sprint | 24 / 21 / 19 % | 34 / 21 % | 40 / 33 % |
| within 1.5 m of another pawn | 14 / 12 / 15 % (6 pawns) | 14 / 22 % (12 pawns) | 46 / 48 % |
| dives a minute | 12.2 / 12.5 / 8.0 | 24.5 / 16.4 | 5.5 / 2.9 |
| jumps a minute | 24.9 / 17.1 / 14.7 | 22.5 / 17.3 | 15.8 / 11.5 |
| knocked down by an opponent (likely attacker), a minute each | 1.4 / 1.7 / 0.75 | by bots 2.7 / 2.1 | - |
| answered within 10 s | 20/80, 25/83, 3/17 = 27 % | 8/21, 21/31 | each other 50/131, 49/164 = 38 / 30 % |
| feuds (3+ on one in 30 s) | 5 / 4 / 1 | - | 16 / 19 (12 pawns) |

- The two recorders count a "down" differently: the bot build logs every Active to Ragdoll change (own dive landings
  included: 31 / 61 % of JY's downs came within 1 s of JY's own dive), the game's recorder logs RagdollPawn.KnockedDown
  with a cause (9 / 12 % within 1 s of the person's own dive). Compare hits with fight_sum's likely attacker instead.
- Bunching is the clearest gap: bots are within 1.5 m of another pawn 46-48 % of the time; JY in the same 12-pawn
  games 14-22 %, the four people 12-15 %.
- Dives: bots 3-5.5 a minute, people 8-12.5 (JY against the bots 16-25).
- Answering: people answered 27 % of each other's hits within 10 s; the bots answer each other 30-38 % (the 47 % of the
  ninth round was JY answering bots).

## JY's two games: frames (frame_sum.py)

| | a (seed 8779, 473 s) | b (seed 7651, 875 s) |
|---|---|---|
| frames a second, mean | 139 | 94 |
| frames over 33 / 50 ms | 213 / 11 of 66 264 | 1 092 / 225 of 82 175 |
| worst frame | 2.7 s (the go) | 9.2 s (the go); after the first 10 s 0.18 s |
| way planner, ms a second | 65 | 164 |
| social (fights), ms a second | 0.5 | 0.4 |

Game b, t 326-776 s: almost every 5 s window had 5-15 frames over 33 ms and 1-5 over 50 ms (52-67 ms), and the way
planner took 186-221 ms a second (25-100 before; 3 at t 837). All twelve pawns were in 대연회장 at t 400; W2 and B2
stayed in it (between 4 왈츠 and 7 샹들리에) until about t 800, and the stretch ends when they leave it, while five
bots were still in 왕실 금고실. The game had 280 falls: 왕실 금고실 163 (1 금화 더미와 보석 80, 2 금화 다리와 망치 74), 대연회장 110
(왈츠 105). The game's way_cost top marks: fill mover BanquetWaiter (BH waiter 1-4) 2.3-2.6 s each over 7 556 calls,
loose mover VaultScalePan 1.8 s over 1 831, fresh danger RoamingCarriage 0.64-0.76 s each, fill mover WaltzCouple
0.13 s; 9 271 searches at 1.8 ms. Those marks add up to far less than the stretch's 186-221 ms a second (about 85 s in
all), so the cost is elsewhere in the planner (re-plans after the waltz's falls, map ticks, or the garbage collector).

## Game b's stall: found and cut (21:00-21:15)

The way_end line of game b: map ticks 5.6 ms on average over 22 579 ticks (126 s in all; game a 1.2 ms, 16 s), plans
17 s; the logged map ticks over 25 ms were the decks' solve (`WayMap.Solve`, once a second a map): 왕실 금고실's 32 ms
on average (to 42), 대연회장's 26 ms.

- 왕실 금고실's map has no way from its start (from_start_s 9999: the node nearest the route's start has none), so the
  runner walks that section by the route's rules (RouteOnly) and no bot plans on the map. But by the code WayWorld.Warm
  kept it "used" - ticked, with its solve - while a team had a bot within 25 s of 대연회장's end (the next map after the
  chess hall's mini-game); the stretch t 326-776 is when W2 and B2 were still in 대연회장. Now a map with no way is
  neither warmed nor ticked (`-botWayTickNoWay`: as before).
- The decks' solve is done a slice of steps at a time in real time (`WayMap.SolveBudgetMs` 3 ms a tick; the readers keep
  the last solve's values until a pass ends; `-botWaySolveAll`: all at once, as before). Simulated runs solve all at
  once, as they did.

대연회장 pilot, real time, 240 s, seed 7651, both at once (solve_old2 with -botWaySolveAll, solve_new2):

| | all at once | in slices |
|---|---|---|
| frames over 33 ms (racing) | 217 | 19 |
| frames over 50 ms (racing) | 11 | 0 |
| worst frame (racing) | 54 ms | 37 ms |
| map ticks over 25 ms | 89 (to 45 ms; solve 2.0 s of them) | 1 (35 ms) |
| way planner, ms a second | 112 | 112 |
| falls / checkpoints / plans | 22 / 102 / 633 | 18 / 92 / 643 |

The same work, spread out; the bots play as before (the differences are run to run). The 왕실 금고실 pilot could not
show it: in a pilot nothing warms the map, so it was never ticked (way_end maps 0).

## The go's stop: every map a piece at a time (21:15 - 23:25)

Still there after the stall's fix: the go. In real time every section's maps were made when the race started
(WayPrebuild): game a stopped 2.7 s there, game b 9.2 s. Now (bot code only):

- Every map is made a piece at a time in the frame's leftover way budget (3 ms), the first section's too: its floor
  (the flood 64 seeds, 128 cells or 16 rims a piece; the jumps 16 edge nodes a piece; the ropes 8 nodes a piece), then
  the timetable, the dangers and the solve rounds. A map a bot waits for gets 8 ms a frame and is brought on to the
  clock in pieces (CatchUp) before it is handed over. Meanwhile the bots walk the section's route (Unready) and still
  go at the start signal.
- A section map with no way (왕실 금고실, 국왕 작전실) gets its back map made in pieces as soon as that is known. Made when
  the first bot fell there, it stopped the race for 150 - 370 ms.
- A cut search's plan is kept, not searched again 0.2 s later. That alone halved the yard's searching at its peak
  (rtb, 356 - 424 -> 180 - 252 ms a second).
- The watched-flight cache is gone: the yard's flights meet no watched mover (watch_calls 0 - 1 a match).

Real time, 60 fps cap, two matches at once on this PC (measured):

| run | what | stop at the go | frames over 50 ms | fps | way ms/s |
|---|---|---|---|---|---|
| rtfull_old | before the stall's fix | 10.6 s | 651 | 46.8 | 185 |
| rtc_old | stall fixed, all maps at the go | 10.4 s | 65 | 52.4 | 130 |
| rtc_new | later maps in pieces, cut plans kept | 0.85 s | 32 | 54.9 | 109 |
| rte_7651 / rte_4242 | + caught up in pieces | 0.90 / 0.84 s (the floors) | 20 / 11 | 53.8 / 58.5 | 135 / 65 |
| rtg_4242 | + floors in pieces, back maps early | 0.03 s | 15 | 58.6 | 66 |
| rth_7651 | + the ropes in pieces | 0.02 s | (running) | | |

After the go, rtg_4242 (whole match) and rth_7651 and rth_1234 (first 80 s) had no frame of 150 ms or more
(slow_frame). Their longest build piece was 42 ms (max_piece). rtd's two frames of 0.57 and 0.78 s in the yard at
72 - 76 s (no way spike, no back map there) did not come back in the five later matches that passed the yard.

Still there:

- Before the go: a frame of 0.75 - 2.4 s while the round is built (its sections, the 12 pawns). It is the game's own,
  before any bot work (slow_frame: way 0 ms, 70 collections in one frame).
- The yard's searching: 38 - 46 fps at 40 - 90 s with 12 bots (plan 160 - 300 ms a second), the same as JY's own
  games (43 - 47).
- A game error once in rtg_4242, at a 대계단 현관홀 checkpoint: "Destroying components immediately is not permitted
  during physics trigger/contact". The bot code has no DestroyImmediate.

## The yard's searching, and bunching (23:25 - 00:10)

The yard's frames (38 - 46 fps with 12 bots) are its searches at the hoist's foot. The foot is a plateau: the way to
the end (V) is about the same all round it, so a search spreads over every node within its 4 s walk before it settles
on a rest, and a boarding that needs a long wait is found only once that whole plateau is behind it. Cut searches are
about 62 % of the yard's search time.

A shorter cut for a bot whose last search was cut (5 ms, not 20) was tried and taken out: it missed boardings.

| yard pilot, seed 7651, 150 s | fps after 35 s | plan ms a s | cut searches | stuck | rescued | board plans | bots home |
|---|---|---|---|---|---|---|---|
| yard_cutfull (20 ms) | 51.1 | 86 | 416 | 8 | 3 | 17 | 10 (97 - 136 s) |
| yard_cutshort (5 ms) | 53.0 | 64 | 917 | 15 | 8 | 6 | 9 (93 - 146 s) |

Holding the maps ahead for a frame after a frame of 22 ms or more was tried and taken out too. In rti_hold against
rti_nohold (seed 7651) the yard's 40 - 75 s ran at 37 - 44 fps against 38 - 41, and 왕실 금고실's back map came at
129 s against 87 s.

Bunching (bunch_where.py: share of a bot's samples within 1.5 m and 1.5 m of height of another pawn). Half of it was
the two mini-game sections: the six bots of a team waited the stand-in's 60 s on three marks 1.5 m apart, two to a
mark. They now wait along the station's entry strip, 2.4 m apart in two staggered rows, each a little off its mark
(PawnRushBotRunner.StationSpot).

| | before: rth_1234 / rtg_4242 | after: rtj_1234 / rtj_4242 |
|---|---|---|
| all | 51 % | 41 / 44 % |
| standing still | 62 - 65 % | 35 / 30 % |
| moving | 44 - 47 % | 44 / 50 % |
| 정문 쇠살문 누각 (MgCapstan) | 70 - 76 % | 47 / 41 % |
| 왕궁 세탁장 (MgKnightPads) | 71 - 74 % | 55 / 46 % |
| 왕실 마차뜰 | 51 - 52 % | 37 / 61 % |
| 국왕 작전실 | 59 - 65 % | 65 / 66 % |
| 대계단 현관홀 | 18 - 21 % | 27 / 21 % |

People in the team test were 12 - 22 %. Both rtj matches went to the crown (544 s and 610 s) with no new game
error.

A rest priced away from the other pawns (WayMap.Crowd: 0.3 a second more at another's feet, none 1.6 m off; the
safest-place pick the same) is a test for now, -botWayCrowd. Seed 7651, 150 s: the yard 41 % near with it, 51 %
without; 11 bots stuck against 6, all but one at the waterwheel, where five came at once to its three spots and gave
up their places after 8 s (no_spot) until they rode. The yard alone moves from 37 % to 61 % between two matches with no
change there, so one run a side cannot tell. A second pair (seed 4242) was thrown out: another program took the PC
and both ran at 1 fps.

rtj_4242 had three frames of 194, 554 and 401 ms at 560 s in 국왕 작전실 with no way work and no collection;
rte_4242, the same seed, had one of 369 ms at 564 s. slow_frame now also logs bots_ms (all the bots' work in the
frame) and eyes_ms, to tell the bots' work from the game's.

## The laundry's knight road (00:15 - 01:25, 12-19)

From the stand-in (or its own arrival, if later) to the next section, the bots took 15 - 29 s in every mini-game section
but 왕궁 세탁장 (MgKnightPads): 66 - 122 s there in every match (rth, rtg, rtj, rte, rtd), and 15 - 20 "stuck" a
match. Its game done, the way to the gate is still the knight's road: tubs standing out of the water a knight's move
apart (middles 5 m apart, about 2 m of water between), a pad in each middle - Space on it throws the pawn 7 m/s up with
its run kept, on a fixed arc (launchSteer 0), 1.43 s in the air. The route led the bots off the entrance floor into the
water, MgWaterReturn put them back on it 1.2 s later, again and again, until the safety net's rescue at 60 s: every
bot, every match. (The jump reaches the pads for a bot too: RagdollPawn.SetInput hands a jump to
MiniGameHooks.JumpIntercept for every pawn.)

PawnRushBotRunner.Knight.cs (bot code only; -botNoKnightRoad: the route, as before): after the team's game, a bot
takes a road of its own - the nearest first tub, two at most a road - walks onto its first tub from the entrance
floor's edge, and hops tub to tub: to a spot 1 m behind the pad's middle on the line to the next tub, a short pause,
a sprint at it, the jump where its arc (its run for 1.43 s) comes down a little short of the next tub's middle, and a
late dive only should the arc come down in the water. An outer road's last tub hops across to a gold one; from a gold
tub the last hop lands on the gate passage, and the route has the bot again. A bot put back on a tub after a fall goes
on from there.

Section pilots of seed 1234 (-botPilot KnightPads, -botMiniGameSeconds 10, real time, 60 fps; the section's id is
Mid_J_KnightPads - "PalaceLaundry" matched no seed):

| | stand-in -> next section | rescued | knight hops | in the water |
|---|---|---|---|---|
| kn0, the route (-botNoKnightRoad) | 66 - 106 s, median 90 s (11 of 12; stopped at 126 s) | every bot | - | - |
| kn1, the knight road | 19 - 55 s, median 25 s | none | 54 (42 landed on their tub) | 7 |

Air time 1.40 - 1.42 s a hop (the sum said 1.43); landings 0.15 - 1.0 m off the tub's middle (median 0.47 m). The
bots ran at 3.5 - 4.2 m/s and so jumped at the earliest the rule allows, 0.4 m before the pad's middle.

All 7 falls in were two bots on one gold tub: two roads end on each, and two bots that set off in the same moment for
it (each checked it was free as it set off) both came down on it, then pushed each other for its last hop's spot (W3
and W6 on e7 for 4.5 s, B3 and B5 on c7 for 24 s) until one or both fell in - and again once put back on it, side by
side. Three changes since, NOT yet measured: a bot running at or in the air to a tub claims it (no one sets off for
a landing within 1.5 m of a claimed one); on one tub the bot nearer a spot has it and the other waits where it stands;
and the last hop's aim is the gate passage, which lies 0.38 m under the tubs' tops (a floor only within 0.3 m of their
height was looked for, so the aim fell back on the gate strip's 0.7 m, and two bots dove at it).

Measured at 01:54 (same pilot, real time, 60 fps):

| | stand-in -> next section | rescued | knight hops | in the water | dives |
|---|---|---|---|---|---|
| kn2, seed 1234 | 19.5 - 31.8 s, median 23.7 s | none | 53 (41 landed on their tub) | 0 | 0 |
| kn3, seed 4242 | 20.5 - 32.8 s, median 24.7 s | none | 53 (41 landed on their tub) | 0 | 0 |

The pilots ended at 44.4 s and 45.2 s (kn1: 67.2 s). Every last hop aimed at the gate passage (knight_exit
passage=true). One bot's last hop flew past the station's area and so logged no knight_out (its run ended without a
line); it is logged now with far=true.

## 왕실 금고실: a way to the break (02:00, 12-19; -botWayPartial, a test)

The vault's map knows no way from its start (from_start 9999 in every run): its field runs back from the route's end,
and the route's first 108 m (164 m in rth) have no node with a way (route_way). The runner walks such a section by
the route's rules whole (RouteOnly), so its bots met the coin stacks, the gem pendulums, the turning coins and their
hammers without timing any of them: 14.5 falls a bot in JY's game against JY's 4, 154 of 159 on beats 1 and 2.

-botWayPartial: a map with no way from its start still leads as far as its way goes. The nodes with no way just before
the route's first stretch with a way are goals of their own, at the greatest seconds of the real way and 60 more
(nothing past the break looks worse than anything before it), and the field is relaxed from them (WayMap.FindPartial,
once the map is whole - its decks in - in WayWorld.Built; again after each refield). A bot on that field, before the
break, is the planner's; at the break (within 0.6 s of its seconds) or off the way the route's rules have it; past
the break, on the real way, the planner has it again (PawnRushBotRunner.RouteOnlyFor, way_partial_route lines).
-botPilotReady holds a section pilot's bots at its start till its map is made (16 s for the vault's in a pilot).

The first try computed the goals with the floor's field, before the decks were in, and found none (way_partial is
logged now with its reason). Its two runs, vp0 and vp1 (seed 7651, both the route as before), are the baseline: 101 and
104 falls in their first 110 s (45/62 on beat 1, 59/39 on beat 2), 0 and 2 rescues, and by then 3 bots at the
vault's checkpoint 403, 7 at 402, 2 at 401. Another program took the PC at 01:58 (the runs fell to 1 fps) and they
were stopped; the try of the partial way waits for the PC.

Measured from 02:21 (vault pilots, seed 7651, -botPilot RoyalVault -botPilotReady, real time 60 fps, two at a time):

| | out of the vault (12 bots), median | falls | rescues | fps |
|---|---|---|---|---|
| vp2 / vp3, the route as before | 194 - 383 s, 306 s / 238 - 423 s, 322 s | 145 / 180 | 33 / 31 | 54 |
| vp6 / vp7, -botWayPartial | 11 out by 480 s: 215 - 443 s / 220 - 434 s | 134 / 122 | 27 / 16 | 46 |
| vp9, the climb helper (below) | 145 - 325 s, 246 s | 143 | 18 | 56 |
| vp8, -botWayPartial and the climb helper | 146 - 439 s, 350 s | 182 | 8 | 47 |
| vs1 / vs2, the climb and the scales helpers | 90 - 246 s, 187 s / 97 - 249 s, 170 s | 142 / 144 | 8 / 8 | 56 |
| vb1 / vb2, the bridge, climb and scales helpers | 96 - 159 s, 130 s / 98 - 184 s, 132 s | 32 / 71 | 0 / 3 | 54 |
| vc1 / vc2, the coin field, bridge, climb and scales helpers | 104 - 157 s, 129 s / 107 - 152 s, 128 s | 15 / 12 | 0 / 0 | 54 |

The partial way: the second try (vp2: "no_goals") looked only 3 m before the break at the route's height - the route
climbs the face there, over the landing at its foot. It now goes back from the break to the first 2.5 m of the route
with floor of no way within 2.5 m of its line and from 4 m under it to 1.2 m over it (the landing), and it is done in
the map's build before the decks are judged dead, the decks solved again for it (vp4 on: from_start 149 s, 32790 nodes
with a way against 17217, 34 dead decks against 44); a map with only that way stays NoWay (vp4/vp5 had it as a way,
and nobody let the route have the bots at the face). Its first 110 s had half the falls (42 - 52 against 95 - 103),
but on the bridge after that the planner fell more than the route (vp8: 123 falls on beat 2 against vp9's 64), the
crossing was no faster, and ticking the vault's map took 0.2 s of every second (54 -> 46 fps). It stays off.

The climb face (PawnRushBotRunner.VaultClimb.cs; -botNoVaultClimb: the route as before): the route's rules never hold
Grab, so a bot stood at the face's foot until its rescue (vp6's W2: 40 s). Now as the game's own vault test bot does it
(RoyalVaultBotTest.ClimbFace, the careful rule): a free foot of ten, the one whose file clears soonest after the walk
(ClimbClearIn), the stamina for the climb and 1.5 s more, the file's lamp green and a clear path from a latch 0.2 s on
(ClimbPathClear, 0.3 s either side), after the bot's own 0.2 - 0.5 s; Grab and the move into the face. vp8/vp9: every
bot up on its first try but one (12 + 13 tops, 6.3 - 13.2 s from the landing, 4.9 - 5 s on the wall), no punch.

Every one of vp9's 12 no_progress rescues was at the great scales (local z 132, "저울 앞"): each hop there is a jump
and a dive over 3.3 m onto pans the riders' weight moves, which neither the route nor the planner does.

The great scales (PawnRushBotRunner.VaultScales.cs; -botNoVaultScales: the route as before): as RoyalVaultBotTest's
Scales and ScaleHopAhead, the careful rule - a column (the one fewer bots make for), two places a floor in single file,
a queue behind the lip; the bot on a floor's first place hops when a jump and a dive carries onto the next floor as the
scales will stand when it comes down (the live VaultScales state stepped on by RoyalVaultRules.ScaleStep, the hopping
bot off its pan) with 0.05 - 0.1 m of rise to spare (none after 6 s there) and a place there is free; a sprint to the
edge, the jump within 0.2 m of it, the dive as late as still carries. vs1/vs2: 22 of 23 bots over in 9.3 - 13.4 s
(three hops, three dives each), 1 fall; no no_progress rescue left in the vault; the crossing's median 246 s -> 170 -
187 s. What is left: the falls on the bridge (77 - 81 a run) and in the coin field (48 - 61). Of vp9's bridge falls 43
were from coin 3's south part (local z 87 - 89, hammer 2's zone), 39 of them 1 - 2 s after a knockdown there: the
route's bots walk under the dial hammer blind.

The bridge (PawnRushBotRunner.VaultBridge.cs; -botNoVaultBridge: the route as before): as RoyalVaultBotTest's Hammer,
the careful rule - three lanes (the middle line, 0.8 m either side), a front place a lane at J1's north edge (a queue
on J1's ends), a place a lane on each coin's middle; from each a bot goes on only when the way ahead goes: a hop onto
a coin while the coins either side stay calm through it (rims at most 1 m/s), a hammer's zone and its seam while the
body's pass under the head fits inside one clear window (0.1 / 0.2 s margins, by bot), the way timed over the turning
coins at the moments the body is there (BridgeWalk), and the next place free; at the sprint while its stamina holds
0.6 of the bar; on a coin its move set against the coin's carry (AgainstCarry); the margins dropped after 15 s at one
place. vb1/vb2: 24 of 24 over the bridge in 16.6 - 52.7 s, no fall on it (77 - 81 a run before), no rescue but 3
fall_loop ones in the coin field; the crossing's median 170 - 187 s -> 130 - 132 s. Left: the coin field (26 / 68
falls) and the roof (3 - 5). (After vb1/vb2: the check on its way now takes the same start as the decision - without
it a bot that set off standing gave up every other frame for about 0.15 s.)

The coin field (PawnRushBotRunner.VaultCoins.cs; -botNoVaultCoins: the route as before): as RoyalVaultBotTest's
Towers, HopHeld and GuardDodge - a lane a bot (x -3.2 or +3.2), every other bot careful (the run's pace, 0.25 s of
margin, a free next top, a lane switch on the rest pair) and the rest on the sprint rule (the sprint while stamina
holds 0.3 of the bar, 0.1 s of margin); from 1.2 m before a top's edge a hop only when the next top will be under the
landing (TowerHopOk for the pistons' rows, CoinHopGoes for the gems' gaps) and free, the jump within 0.2 m of the
edge; a guard's shot read from its phase (RoyalVaultRules.GuardFireAt, GuardShotLine) and stepped out of, 1.2 m aside
on the top or a hop on. vc1/vc2 (seed 7651, real time, 60 fps): falls in the coin field 9 / 6 (vb1/vb2: 26 / 68), now
mostly off the rest pair (top 4: 8 of 9, 4 of 6); guard hits 8 / 1 against 119 dodges; the field's time (the vault's
entry to the bridge's start) median 50.6 / 48.1 s (51.3 / 53.3 s), its slowest 67.6 / 55.1 s (81.0 / 126.9 s); the
crossing's median 129 / 128 s (130 / 132 s), no rescue. (After vc1/vc2: a run no longer starts on J1 itself - one that
did ended in the same frame with no input, every frame, and logged 100 - 130 start/through pairs a run.)

## Whole matches with the knight road (03:12 - 03:22, 12-19)

Seeds 1234 and 4242 (no vault in either), real time, 60 fps, against the same seeds before the knight road:

| | rtj_1234 / rtj_4242 | rtv_1234 / rtv_4242 |
|---|---|---|
| the crown | 544 s / 610 s | 526 s / 540 s |
| 왕궁 세탁장 (entry -> next section, median) | 126 s / 124 s, 12 / 12 no_progress rescues | 69 s / 52 s, none |
| 대계단 현관홀 (median) | 174 s / 172 s, 40 / 44 falls | 185 s / 175 s, 47 / 45 falls |
| fps median, frames over 50 ms | 60 / 60, 5 / 13 | 60 / 59.9, 15 / 17 |

The other sections moved by up to 34 s either way from match to match. 대계단 현관홀 is now the biggest piece of a match.
Its falls are mostly on beat 3 (30 / 39): 20 / 29 on or by the curving stair (φ 260 - 372, its inner edge open to the
hall floor 12 m down), 7 / 8 by the jump pad, 3 / 2 on the floating stones; 26 / 33 of them with no knockdown in the
2.5 s before, so not the chandeliers' knockdowns. Why the bots go over that edge is the next thing to find.

## Next

1. The yard's searching: a wait that reads the hoist's and the carriages' timetable, in place of searching the
   plateau again and again.
2. Bunching, toward the people's 12-22 %: the crowd test on more seeds; the bots moving together (the yard's moving
   bots 46 - 50 % near); the waterwheel's queue.
3. Seed 4242's slow frames at 560 s in 국왕 작전실 (bots_ms now logged).
4. The vault: the roof's falls (3 - 5 a run) and the coin field's last ones (off the rest pair). 국왕 작전실's first
   34 m (the conveyor) need no partial way: ConveyorStep has them.
5. 대계단 현관홀: the curving stair's open inner edge (above). The vault's helpers each hold one map's rules; a fix on
   the way's side would carry to every map with an open edge.

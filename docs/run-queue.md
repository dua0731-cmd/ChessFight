# Run queue

This file is owned by the cloud task; the Windows PC only reads it. The protocol is in `docs/bot-status.md`
section 7.

## How a line works

- Format: `- <id> | sweep or match | <args> | <note>`.
- Batches run top to bottom.
- A batch is done when `docs/results/<id>.md` exists.
- To run a batch again, give it a new id.

## Queue

- r11-mr16 | match | --batches 2 --seed 46000 | round 11 check (7786db6c): banquet rope-early, wardrobe trunk doors and robes, net_rebase
- r11-s20 | sweep | --drafts --seed 22000 | round 11, every section and mini-game; copy the scoreboard's new last section "Why bots stood still" into the results file whole
- r12-mr17 | match | --batches 2 --seed 47000 | round 12 check: a cut search goes ahead ("time_ahead", WayMap.Search) for the carriage yard plaza (r11-mr16: no_progress 30, all way_idle time_safest); copy the report's last section "Why bots stood still" into the results file whole
- r12-s21 | sweep | --drafts --seed 23000 | round 12, every section and mini-game (r11-s20 made no report: if scoreboard.py fails now, its --md file holds the error); copy the last section "Why bots stood still" into the results file whole
- r12-mr18 | match | --batches 2 --seed 47000 --extra=-botWayCutAhead 0 | A/B for r12-mr17: the same seed with round 12's cut-ahead off, to see whether it raised the observatory's falls (handle beat 118 -> 181) or the carriage yard's (0.3 -> 0.55 a bot); copy the last section "Why bots stood still" whole
- r12-mr19 | match | --batches 2 --seed 47000 --extra=-botWayNoCutAhead | A/B for r12-mr17 (r12-mr18 was refused for its "0"): the same seed with round 12's cut-ahead off, to see whether it raised the observatory's falls (handle beat 118 -> 181) or the carriage yard's (0.3 -> 0.55 a bot); copy the last section "Why bots stood still" whole
- r12-s22 | sweep | --drafts --seed 23000 | r12-s21 again (its report failed: why_stuck was not on the path, fixed in scoreboard.py); copy the last section "Why bots stood still" whole
- r12-mr20 | match | --batches 2 --seed 47000 | round 12b: cut-ahead never stops on an edge (Edge < 0.5); against r12-mr17 (on) and r12-mr19 (off), same seed: carriage yard rescues and falls, observatory falls; copy the last section "Why bots stood still" whole
- sw1 | sword | --seed 50000 --instances 6 --matches 2 | Sword Fight bots round 1: first run of SwordBotRunner (it builds the Sword Fight scene itself in build_way1); 3 a side; copy sword_report_sw1.md whole, with its player log errors
- r12-s23 | sweep | --keys Mid_2-5_RoyalKitchen,Mid_2-2_RoyalClockTower --seed 24000 | kitchen (r12-s22: 0 % clean, rescues in the pans) and clock tower; why_stuck.py now keeps the section rules' lines (kitchen_* and others); copy the last section "Why bots stood still" whole
- sw2 | sword | --seed 50000 --instances 6 --matches 2 | sw1 again: sword_run.py passed --extra to run_bots.py as two words (argparse exit 2), fixed; copy sword_report whole, with its player log errors
- r13-s24 | sweep | --keys Mid_2-5_RoyalKitchen --seed 24000 | round 13 kitchen pans: a bot keeps its pan run in the air over a rim (against r12-s23, same seed: 8 % clean, 12 rescues); copy the last section "Why bots stood still" whole
- r13-s25 | sweep | --keys Mid_2-5_RoyalKitchen --seed 25000 | round 13 kitchen pans, a second seed; copy the last section "Why bots stood still" whole
- sw3 | sword | --seed 51000 --instances 6 --matches 2 | Sword Fight round 2 (styles, step-backs, whiffs, 0.2-0.32 s looks), 3 a side; copy sword_report whole, with its player log errors
- sw4 | sword | --seed 52000 --instances 6 --matches 5 --extra=-botSwordPairs 1 | Sword Fight round 2, one a side over the nine level pairs: win rate by level pair; copy sword_report whole
- r13-s26 | sweep | --keys Mid_2-5_RoyalKitchen --seed 25000 | kitchen with the pan run's new lines (kitchen_pan_run, kitchen_pan_drop: which bound a bot under way left by); same seed as r13-s25 (33 % clean, 8 rescues); copy the last section "Why bots stood still" whole
- sw5 | sword | --seed 53000 --instances 6 --matches 2 | sw3 again with pieces picked in each bot's own order (bishops and knights too); copy sword_report whole
- r13-s27 | sweep | --keys Mid_2-5_RoyalKitchen --seed 25000 | kitchen: a bot under way keeps its pan run standing on a rim (r13-s26, same seed: drops why=high, 33 % clean, 8 rescues); copy the last section "Why bots stood still" whole
- sw6 | sword | --seed 54000 --instances 6 --matches 8 --extra=-botSwordPairs 1 | Sword Fight round 3: aim wobble by level (novice x1.6, good x0.5), pieces picked; one a side over the nine level pairs, 48 duels; copy sword_report whole
- r13-s28 | sweep | --keys Mid_2-5_RoyalKitchen --seed 24000 | kitchen round 13 on the other seed (r13-s24: 33 %, 8 rescues); copy the last section "Why bots stood still" whole
- r13-s29 | sweep | --drafts --seed 26000 | round 13, every section and mini-game; copy the last section "Why bots stood still" whole
- sw7 | sword | --seed 55000 --instances 6 --matches 8 --extra=-botSwordPairs 1 | round 3 again, another 48 duels: level pairs and white's edge (sw6: white 29 of 48); copy sword_report whole
- r13-mr21 | match | --batches 2 --seed 48000 | round 13 whole matches; the report now ends with "People layer: dives and their gates" (people_gates.py): copy it and "Why bots stood still" whole
- sw8 | sword | --seed 56000 --instances 6 --matches 2 --extra=-botTeamSize 5 | Sword Fight round 3, 5 a side (every piece once): whole matches end, styles and levels in a crowd; copy sword_report whole
- r13-s30 | sweep | --keys Late_3-4_RoyalWardrobe,Mid_2-2_RoyalClockTower,Late_3-5_KingsCabinet --seed 27000 | the three weakest bot sections after r13-s29 (wardrobe 25 %, clock tower 33 %, King's cabinet 50 %): causes; copy the last section "Why bots stood still" whole
- r13-s31 | sweep | --keys Late_3-4_RoyalWardrobe --seed 28000 | wardrobe robe waits: new way_robe lines every 15 s of waiting (wait_none / wait_pick, in_s, claims); copy the last section "Why bots stood still" whole
- r13-s32 | sweep | --keys Mid_2-2_RoyalClockTower --seed 27000 | clock tower (r13-s30: 0 % clean, 6.6 pendulum-pit falls a bot): fall lines now say whether a bot put the faller down in the 6 s before; the reports end with "Falls after another bot put it down"; copy that and "Why bots stood still" whole
- r13-s33 | sweep | --keys Late_3-4_RoyalWardrobe --seed 28000 | wardrobe: a bot with a robe pass picked waits its turn up to 130 s before the net moves it (r13-s31 same seed: 58 % clean, 3 of 4 rescues robe waits with a pick); copy the last section "Why bots stood still" whole
- r13-s34 | sweep | --keys Mid_2-2_RoyalClockTower --seed 27000 | clock tower: the reports now list, for the worst beats, the faller's last way line in the 3 s before each fall; copy "Falls: the faller's last way line" and "Why bots stood still" whole
- r14-s35 | sweep | --keys Mid_2-2_RoyalClockTower --seed 27000 | round 14: the pendulum's lens marked against the whole body (TowerPendulumDanger); against r13-s34, same seed: 25 % clean, 61 pit falls, 30 right after a way_hit; copy "Falls: the faller's last way line" and "Why bots stood still" whole
- r14-s36 | sweep | --keys Mid_2-2_RoyalClockTower --seed 29000 | round 14 clock tower, a second seed; copy the same sections whole
- r14-mr22 | match | --batches 2 --seed 49000 | round 14 whole matches (kitchen pans, clock tower pendulum); copy "Why bots stood still", "People layer" and its falls sections whole
- r15-mr23 | match | --batches 2 --seed 49100 | round 15: shoves and grabs x1.6 (-botSocialScale), two riders a robe pass (-botRobeOne off-switch); knocked down a minute, wardrobe and banquet rescues; copy "Why bots stood still" and "People layer" whole
- r15-s37 | sweep | --keys Late_3-4_RoyalWardrobe --seed 28000 | round 15 wardrobe, two riders a robe pass (against r13-s31: 58 % clean, 92 % through); copy "Why bots stood still" whole
- r15-s38 | sweep | --keys Late_3-4_RoyalWardrobe --seed 28000 --extra=-botRobeOne | the same with one rider a pass, for the A/B; copy "Why bots stood still" whole
- r15-s39 | sweep | --keys Mid_2-4_GrandBanquetHall,Final_WarRoom,Mid_2-1_GrandStairHall --seed 31000 | banquet, war room and grand stair causes: "Why bots stood still" now shows one rescued bot's last lines in order; copy it whole
- r16-s40 | sweep | --keys Early_1-1_RoyalWaterGarden,Mid_2-1_GrandStairHall,Mid_2-4_GrandBanquetHall,Late_3-4_RoyalWardrobe --seed 32000 | round 16, the look of a person (PawnRushBotRunner.Human.cs: no dead stops, wobbling lines, flight; troublemakers hunt): the report's "The look of a person" and "Why bots stood still"; copy them whole
- r16-s41 | sweep | --keys Early_1-1_RoyalWaterGarden,Mid_2-1_GrandStairHall,Mid_2-4_GrandBanquetHall,Late_3-4_RoyalWardrobe --seed 32000 --extra=-botNoStill -botNoWobble -botNoFlee -botSocialScale 1 | the same with the touches off, for the A/B; copy the same sections whole
- sw9 | sword | --seed 57000 --instances 6 --matches 2 | Sword Fight round 4: backing off when outnumbered or hurt, circling; 3 a side; copy sword_report whole
- sw10 | sword | --seed 57000 --instances 6 --matches 2 --extra=-botSwordNoMoves | the same with round 4's moves off, for the A/B; copy sword_report whole
- r18-s42 | sweep | --keys Mid_2-4_GrandBanquetHall --seed 33000 | round 18: back onto the way (WayPilot.Back.cs) - a bot where the map knows no way on walks or hops to the nearest floor that leads on; banquet table end (12, 5, 240); count way_back and the no_progress rescues at (12, 5); copy "Why bots stood still" whole
- r18-s43 | sweep | --keys Mid_2-4_GrandBanquetHall --seed 33000 --extra=-botWayNoBack | the same with -botWayNoBack, for the A/B; copy "Why bots stood still" whole
- sw11 | sword | --seed 57000 --instances 6 --matches 2 | rerun of sw9 (it did not compile: round 16's Human.cs, fixed in this push); Sword Fight round 4: backing off when outnumbered or hurt, circling; 3 a side; copy sword_report whole
- sw12 | sword | --seed 57000 --instances 6 --matches 2 --extra=-botSwordNoMoves | rerun of sw10: round 4's moves off, for the A/B; copy sword_report whole
- r16-s44 | sweep | --keys Early_1-1_RoyalWaterGarden,Mid_2-1_GrandStairHall,Mid_2-4_GrandBanquetHall,Late_3-4_RoyalWardrobe --seed 32000 | rerun of r16-s40 (did not compile): round 16, the look of a person, now with round 17's walk-shape and social columns; copy "The look of a person" and "Why bots stood still" whole
- r16-s45 | sweep | --keys Early_1-1_RoyalWaterGarden,Mid_2-1_GrandStairHall,Mid_2-4_GrandBanquetHall,Late_3-4_RoyalWardrobe --seed 32000 --extra=-botNoStill -botNoWobble -botNoFlee -botSocialScale 1 | rerun of r16-s41: the touches off, for the A/B; copy the same sections whole
- r15-s46 | sweep | --keys Late_3-4_RoyalWardrobe --seed 28000 | rerun of r15-s37 (did not compile): wardrobe, two riders a robe pass; copy "Why bots stood still" whole
- r15-s47 | sweep | --keys Late_3-4_RoyalWardrobe --seed 28000 --extra=-botRobeOne | rerun of r15-s38: one rider a pass, for the A/B; copy "Why bots stood still" whole
- r18-s48 | sweep | --keys Mid_2-4_GrandBanquetHall --seed 33000 | rerun of r18-s42 (did not compile): round 18, back onto the way; count way_back and the no_progress rescues at (12, 5); copy "Why bots stood still" whole
- r18-s49 | sweep | --keys Mid_2-4_GrandBanquetHall --seed 33000 --extra=-botWayNoBack | rerun of r18-s43: -botWayNoBack, for the A/B; copy "Why bots stood still" whole
- sw13 | sword | --seed 57000 --instances 6 --matches 2 | Sword Fight round 5: backing off and circling with cool-downs (sw11 halved the cuts), a victim (a hurt or downed foe near: aggressive and chargers pick on it); against sw11 (round 4) and sw12 (no moves); copy sword_report whole
- sw14 | sword | --seed 57000 --instances 6 --matches 2 --extra=-botSwordNoCool -botSwordNoMalice | round 5 off (= round 4), the same seed as sw11, to see how far a run moves on its own; copy sword_report whole
- r19-s50 | sweep | --keys Early_1-1_RoyalWaterGarden,Mid_2-1_GrandStairHall,Mid_2-4_GrandBanquetHall,Late_3-4_RoyalWardrobe --seed 32000 | round 19: the human touch now reaches the waits on the plan (a deck coming, a timed leap, a rest): looks round and hops; "The look of a person" splits still seconds into waiting / by an edge, and the turn is read off half-metre chords; against r16-s44 (same seed); copy "The look of a person" and "Why bots stood still" whole
- r19-s51 | sweep | --keys Early_1-1_RoyalWaterGarden,Mid_2-1_GrandStairHall,Mid_2-4_GrandBanquetHall,Late_3-4_RoyalWardrobe --seed 32000 --extra=-botNoWaitTouch | the same with -botNoWaitTouch, for the A/B; copy the same sections whole
- r20-s52 | sweep | --keys Early_1-1_RoyalWaterGarden,Mid_2-1_GrandStairHall,Mid_2-4_GrandBanquetHall,Late_3-4_RoyalWardrobe --seed 32000 --extra=-botMind | round 20, bots as people (JY 12-20 "the forest"; docs/play-types.md): seven play types, a mood, one intent at a time (PawnRushBotRunner.Mind.cs); against r19-s50 (same seed, no -botMind); copy "Play types", "The look of a person" and "Why bots stood still" whole
- r20-mr24 | match | --batches 2 --seed 49200 --extra=-botMind | round 20 in whole matches: must still reach the crown with no more rescues than r15-mr23 (35); copy "Play types", "The look of a person", "People layer" and "Why bots stood still" whole
- sw15 | sword | --seed 57000 --instances 6 --matches 2 --extra=-botSwordTypes | Sword Fight round 6, play types (docs/play-types.md): rusher, counter, kiter, opportunist, team, survivor, showoff, each with its own moves; 3 a side, the same seed as sw13; copy sword_report whole (the new "Play types" table too)
- sw16 | sword | --seed 58000 --instances 6 --matches 8 --extra=-botSwordPairs 1 -botSwordTypes | round 6 one a side over the nine level pairs: do levels still part (sw4/6/7: good beat novice 82 %) with types dealt; copy sword_report whole
- r20-s53 | sweep | --keys Early_1-1_RoyalWaterGarden,Mid_2-1_GrandStairHall,Mid_2-4_GrandBanquetHall,Late_3-4_RoyalWardrobe --seed 34000 --extra=-botMind | round 20b: -botMind with a payback when a foe knocks it down (not only when it falls), other seed for other types (r20-s52 dealt no troll or follower); copy "Play types", "The look of a person" and "Why bots stood still" whole
- r20-s54 | sweep | --keys Early_1-1_RoyalWaterGarden,Mid_2-1_GrandStairHall,Mid_2-4_GrandBanquetHall,Late_3-4_RoyalWardrobe --seed 34000 | the same seed without -botMind, for the A/B; copy the same sections whole
- r20-mr25 | match | --batches 2 --seed 49200 | r20-mr24's seed without -botMind, for the A/B: mr24 had 56 rescues (wardrobe 27, mostly robe wait_pick at (2, 31, 482)) and one timeout against r15-mr23's 35 on another seed; is it the mind or the seed? "Why bots stood still" now shows in_s, claims, sta, d on way_robe lines; copy it and "People layer" whole
- r21-s55 | sweep | --keys Late_3-4_RoyalWardrobe --seed 34000 --extra=-botMind | round 21 wardrobe: past 25 s of waiting a bot squeezes onto a claimed robe pass (r20-s53: picks 102 s off, 11 no_progress rescues); against r21-s56 and r20-s53; copy "Why bots stood still" whole
- r21-s56 | sweep | --keys Late_3-4_RoyalWardrobe --seed 34000 --extra=-botMind -botRobeWaitAll | the same with -botRobeWaitAll (waits as long as it takes), for the A/B; copy "Why bots stood still" whole

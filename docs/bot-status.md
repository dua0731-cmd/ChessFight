# Pawn Rush bots: status for the cloud task

Written 2026-12-19 (evening, KST) by the Windows-PC session. Every number here is **measured** in headless bot runs on
JY's PC. Nothing is **verified**: in this project "verified" means JY saw it working in Unity or Steam.

## 0. JY's priorities (12-19 ~20:00 KST, relayed by the Windows-PC session)

JY wants both of these within about a day:

**JY played both modes with the round 24 mind (12-20 ~13:40-14:05): "꽤 많이 사람같아졌고"** (they have become quite
human-like). The bot work goes on: keep going with the open items, and JY's look stays the judge. JY now starts the
next stage in a separate chat, the reason the bots were built: AI-vs-AI runs to analyze the game, find problems and
plan more fun, beginning with a rework of the Pawn Rush skills (the most important and fun part for JY). Skills stay
out of the Pawn Rush bots until that rework settles; keep each play type's skill column, since the reworked skills
will be tried by the bots later. The skill chat does not touch bot files or this branch.

**For the skill chat (PC session, 12-20 ~15:10).** JY asked the skill chat for 5 a side whole matches to read for the
skill rework; the PC queued `sk-mr41` / `sk-mr42` (seeds 49500 / 49600, `-botTeamSize 5`). Leave them in the queue.
Two things the skill chat measured on r24-mr37..39 (36 matches, 6 a side) that are yours: team 0 won 24 and team 1
won 12 (a side bias to look into), and the bots took a promotion pad 12 times out of 144 on offer (they stay pawns;
fine without skills, but the reworked skills will need bots that take the pads).
People, measured by the PC on the 12-18 team test's three host records (4 people + 2 idle game bots, 3 a side,
128 person-minutes, aggregates only): falls 0.55 a person-minute; 23 % of falls came within 6 s of an opponent putting
that person down (bots today: 3 %); 66 % within 6 s of any knock-down; put down by an opponent 1.41 a person-minute
(bots 0.4). People knock each other into falls far more often: a target for the malice and the knock-downs.

**Side bias still there? (skill chat, 12-20 ~20:10, relayed by the PC session).** After the turning order (e34e5129),
team 0 won 13 : 9 (2 draws) in sk-mr41/42 (6 a side) and 15 : 9 in sk-mr43/44 (5 a side, pads on). The share of
matches won by the team first into mini-game 1 swings by sample: 69 % (r24, before the fix), 46 % (sk-mr41/42), 71 %
(sk-mr43/44); matches never turned round 17 % against 50 %. 24 matches cannot settle it: please check whether a
team-0 edge remains after the fix (sides, spawn spots, pads, anything else ordered by team).

**Sword Fight: the game's own dummy brain also drives our bots (PC session, 12-20 ~14:00).** JY played a Sword Fight
match with the bots (PLAY_sword_with_bots.bat, -botSeat W1) and saw them use skills, the ultimate and charges. Our
SwordBrain presses no skill keys. The cause is in the game: `SwordFightGame.StepBots` (FixedUpdate at -90) gives every
fighter added with bot = true a `SwordReworkBot` (Assets/Scripts/RagdollLab/SwordReworkBot.cs, the team's dummy AI)
whenever `SwordReworkNow.Has(SwordFeature.Bots)`. It sets the input and presses the skills' keys (PressKey, PressEdge,
PressUlt), and charges. SwordBotRunner runs at -80, so our SetInput replaces its move and click each step, but its
skill presses stay. So every sword batch so far measured a mix of two brains: ours for moving and cutting, the game's
for skills and the ultimate. Read the sword results with that in mind. JY's answer (12-20 ~14:10): keep it ("그대로 둬"). The Sword
Fight bots keep the game's skill and ultimate use; game code stays unchanged.

**Keep going (JY, 12-20 ~05:40):** "나 이제 잘껀데 계속 켜둘테니까 (점심 이후에도) 쭉쭉 진행해. 토큰 90%넘어도 계속해도 돼"
(I am going to sleep; the PC stays on, also after lunch; keep going. Going past 90 % of the weekly tokens is fine.)
The PC will not shut down. The 90 % weekly cap is lifted; the plan's own limit (reset 12-23 05:00 UTC) still stops all
work when it is reached.

**JY played with the bots (12-20 ~02:30), now the TOP priority.** JY, in their words: "애들 움직임이 너무 기계적이고,
멈칫하고, 사람처럼 악의적으로 상대를 괴롭히려 하거나 도망치려 하는 그런 모습이 안 보여. 수치만 비교하는 게 다가 아니야."
(The moves are too mechanical. They hesitate. No sign of people's malicious harassment or of running away. Comparing
numbers is not all.) JY said the same on 12-18, so this is the second time.

**JY's correction (12-20 ~05:30): the forest, not the leaves.** JY, in their words: "내가 사람다운 행동을 괴롭힘,
도망이라고 말한건 숲은 말 못하고 나뭇잎만 말한거같아. 그리고 사람마다 플레이 유형이 달라서, 아직은 스킬을 완성하지 못해
넣을 수 없지만 아무튼 그런거도 고려해줬으면 좋겠어" (Calling human behaviour "harassing" and "running away" named only the
leaves, not the forest. And every person has a different play type; skills cannot go in yet because they are not
finished, but consider that too.)

Rounds 16-19 answered the leaves. They laid touches over the path follower: a step or a hop after 0.4 s still, a few
degrees of drift, a side-step from a closer and hunt multipliers; in Sword Fight backing off, circling and a target for
3-5 s. Keep what measures well, but stop treating the look of a person as a list of touches. The forest:

- **A person, not a path follower with extras.** At every moment each bot wants one thing. That comes from who it is,
  how it feels and what it sees. Examples:
  - get ahead of the pack, or beat that player to the rope;
  - pay back the one who threw me;
  - watch how the others take this jump first, or wait for the crowd to thin;
  - catch up because I am last;
  - mess with whoever comes up the stairs.
  The way planner and the pilot are its hands and feet: they serve the intent, not the other way round.
  - An intent lasts seconds. It changes on events: hit, passed, fell twice, now leading, now last.
  - It shows in the body: where the bot looks, how fast it goes, how near it keeps to others.
- **Readable.** Someone watching a bot for half a minute can say what it is up to and what kind of player it is. It
  stays the same person all match. That is JY's test.
- **Others matter.** People play against people. They watch others, compare their place, copy a route someone just
  made, follow the pack or avoid it, gang up on the leader, and team up for a moment. Not only a victim table.
- **Mood over a match.** Frustration after falls: the bot rushes, takes bad jumps, or gives up on winning and plays
  around. Confidence after a clean run, playing safe when leading, a last push near the end.
- **Mistakes come from the mind,** not from noise on the inputs: a jump misjudged in a hurry, a grab missed while
  looking at someone, a chase that ends off the edge.
- **Stillness with a reason.** A person stops to size up a jump, to watch someone's attempt or to wait for a swing,
  and looks at that thing while doing it. A frozen body with no reason is what JY calls hesitating.

**Play types: each person plays differently.**
- **Today.**
  - Pawn Rush: a bot is skill (novice / average / good) x style (careful / rusher / troublemaker) x social kind
    (hunter, racer, answerer, returner, joker, bystander, novice).
  - Sword Fight: skill x style (aggressive / careful / charger / plain).
  - These are numbers that move odds, and JY cannot see them in play.
- **Make each type a whole person:** what it is there for, how it moves, how it treats others, how it takes a fall,
  and later which skills it would take and how. Refine these examples against people's play as far as the docs have it
  (persona_calibration.md; aggregates only, never names).
- **Pawn Rush examples:**
  - the winner: here to be first; fast lines, risky shortcuts, ignores others unless blocked, angry when knocked down;
  - the troll: here for chaos; goes where people are, grabs and throws, camps at ledges, does not care about rank;
  - the safe player: waits for the clear moment, keeps off edges near others, rarely falls, slow;
  - the newcomer: unsure, watches and copies others, stops at new obstacles looking at them, many mistakes, better on
    the second try;
  - the goof: wanders, tries odd routes and props, gets distracted;
  - the hothead: plays normally until wronged, then hunts that one player;
  - the follower: sticks with the pack or with one player.
- **Sword Fight examples:**
  - the rusher;
  - the counter-fighter: waits and punishes;
  - the hit-and-run kiter;
  - the opportunist: joins fights late, picks off the hurt;
  - the team player: stays with friends, covers them;
  - the survivor: avoids fights until late;
  - the showoff.
- **A lobby mixes them.**
  - A bot is a type plus a skill level (a good troll, a novice winner) plus its own quirks.
  - A type can turn with the mood: a winner who falls far behind turns troll.

**Skills: later, but plan for them.** Skills stay out for now (JY's rule; they are not finished). A play type also
decides which skills a person picks and how they use them: a winner takes the ones that make it faster, a troll the
ones that disrupt people, a safe player defensive ones. Give every type a place for that now (unused fields), so
skills plug in later without a redesign. Do not build skill use now.

**How to go about it.**
- **Design first.** Write the play types and the intent layer as a short design, `docs/play-types.md`, with a Korean
  list of the types that JY can read and correct (JY is a planner). Do not wait for JY's answer: build behind a `-bot`
  flag and measure. JY reads it at lunch (12-20 ~12:00 KST); the PC runs the queue until then.
- **Keep the clearing.** Whole matches must still reach the crown, with no more rescues than now.
- **The earlier items stay as examples** of what a person does. They should now come out of the intent, not be laid
  on top:
  - no freezing;
  - not mechanical: speed and line vary, turns overshoot and correct, bursts;
  - malice aimed at someone: pick a victim, follow, grab at ledges, block, ambush, revenge, hover over a fallen
    player;
  - running away: dodge, sprint off, change lane, keep off edges near a harasser; in Sword Fight back off when hurt or
    outnumbered and come back.
- **Measures support JY's eyes, they do not replace them.** Add:
  - whether a bot's type can be told from its measures (if the types are not apart in the numbers, they will not be
    by eye);
  - intents a minute and why they changed;
  - still seconds without a reason.
- **JY's own look decides.** The PC opens a match for JY at any time: `C:/cf-gfx/botplay/build_way1/PLAY_with_bots.bat`
  and `PLAY_sword_with_bots.bat` (-botSeat W1 in SwordBotRunner, 658a6cd8).

1. **Pawn Rush bots roughly finished:**
   - Keep going on the open problems in section 5: the three rescue rooms first, then dives and knock-downs.
2. **Next: Sword Fight bots** (new). Make bots that play Sword Fight like people, in the same way as the Pawn Rush
   bots:
   - **Inputs:** a bot uses only a player's inputs (move, slash, guard, charge on `GameKey.Grab`, dodge).
   - **Knowledge:** it uses only what a player can see.
   - **Variety:** novice / average / good levels and styles, reusing `BotPersona`.
   - **Mistakes:** human mistakes and reaction times.
   - **Locked rules:** Sword Fight's rules are LOCKED (HANDOFF section 4 rule 16, `SwordVariant.Final`). The bot never
     changes them, and never brings back 다듬은 판 / 확장판.
   - **Bot files only:** game code is not changed. The bots go in `Assets/Scripts/BotPlay`; reading game objects and
     private fields by reflection is fine.
   - **PC tests:** queue them with the new kind `sword` (section 7). You write `Tools/BotPlay/sword_run.py`; the PC
     runs it headless in `build_way1`.
   **Targets (JY agreed 12-19 ~21:30).** There are no human Sword Fight logs: the game records only Pawn Rush, so these
   are proposed targets. JY judges the end result by playing against the bots.
   - **Whole matches:** they end normally, with no stalls, no standing still and no odd loops.
   - **Levels:** good beats novice about 80 % of the time, but not always. Equal levels are about 50/50.
   - **Reactions:** about 0.2-0.3 s late, like people. Sometimes a late guard or a misread.
   - **Styles:** each style fights its own way, for example aggressive, careful and charge-heavy. Each uses slash,
     guard, charge and dodge in a human-like mix, not one repeated pattern.
   - **Mistakes:** whiffs, and now and then a fall from the edge.
   - **Reports:** `sword_report` should show these: win rate by level pair, actions a minute by style, reaction times,
     and falls.

   **Pawn Rush targets, for the record** (people's numbers are from real play logs):
   - Keep: every match to the crown, and every mini-game done by the bots.
   - Rescues near 0. A teleport looks like cheating in a real match.
   - Dives 8-12.5 a minute; now 4-5.
   - Knocked down by others 0.75-1.7 a minute; now about 0.5.
   - Novice vs good about 15 % apart in room time; now 5-10 %.
   - The cost per bot is low enough for a host PC to run several bots without lag.
   **Speed (JY, 12-20 ~00:50): JY wants Pawn Rush roughly done today. Work on several problems in parallel, not one
   at a time.**
   - **Each round:** fix several rooms and problems at once: banquet, wardrobe, war room, grand stair and
     knock-downs.
   - **Flags:** each fix gets its own `-bot...` flag (on by default, or an off-switch).
   - **One batch for all of them:** queue one whole-match batch plus a few targeted sweeps (`--keys`). Read every fix
     from the same results. Back out only the fixes that made things worse.
   - **Short checks:** prefer short targeted sweeps on the rooms you changed to full `--drafts` sweeps. Keep the queue
     full, because the PC runs batches back to back.
   - **Queue checks:** the PC now looks at the queue every 5 minutes.

   **Skip the draft maps (JY, 12-20 ~01:00).** The new maps are still grey-box drafts. Their level design may change,
   and many parts are hard even for people. The bots do not need to clear them, and work on them was not needed.
   - **The drafts** (`*` in the course picker, HANDOFF line 109; the random draw never picks them):
     - Early_1-5_RookRampart (룩 성벽길)
     - Early_1-4_KnightStables (나이트 마구간)
     - Early_1-3_FlagDrillYard (깃발 연무뜰)
     - Mid_2-2_RoyalClockTower (왕실 시계탑)
     - Mid_2-6_PortraitGallery (왕실 초상화 회랑)
     - Mid_2-5_RoyalKitchen (왕궁 주방)
     - 3-3 국왕 집무실 (Late_3-5_KingsCabinet)
   - **Stop all fixes for these maps**, including the clock tower pendulum and the kitchen pans. Keep what is already
     in, unless it hurts the other maps.
   - **No sweeps with `--drafts`.** Sweep only finished sections with `--keys`.
   - **Whole matches already use the random draw**, so they never meet drafts. Their weak rooms are banquet,
     wardrobe, war room, grand stair and laundry. That is the work now, with dives and knock-downs.

3. **Later, not this task:** putting the bots into the team's real multiplayer games. That needs game code, and JY
   will ask 승규님 for it once 1 and 2 are roughly done.

## 1. The split

- **Cloud task:** analysis and code fixes, pushed to this branch (`bot-cloud`).
- **Windows PC:** pulls `bot-cloud`, compiles the bot DLL into the game build, runs the batches listed in
  `docs/run-queue.md` and pushes one summary per batch to `docs/results/<id>.md`. It no longer fixes bot code itself,
  except to keep the runs working.
- The queue protocol is in section 7.

## 2. What is on this branch

- **Parent:** `main` 8a3d849c (R1117). The bots' game build (`build_way1`) was made from this commit.
  - `origin/main` is now 902a556c: R1116 renames `PawnRushPlayRecord.Start` to `StartFile`, and R1118 adds clock
    tower and stables fixes.
  - Those two commits are **not** in the build. Rebuilding the game from a newer main is JY's decision.
- **Bot code** from JY's local branch `JY-bot-selfplay` at 7786db6c (round 11):
  - `Assets/Scripts/BotPlay`: the bot runtime. This is what the PC compiles.
  - `Assets/Scripts/BotPlayEditor`: the editor batch entry.
  - `Assets/Scripts/BotPlayRL`: another session's reinforcement-learning experiment. Leave it alone.
  - `Tools/BotPlay`: runners and reports. The plan of record is `Tools/BotPlay/PLAN_1219.md`.
- **Case note:** `docs/` (lower case, as asked) sits next to the repo's `Docs/`. On Windows both open as one folder.
  Keep the run files in `docs/`.

## 3. Rules, all still in force (JY's)

1. Game code is never changed for the bots. Change bot files only: `Assets/Scripts/BotPlay*` and `Tools/BotPlay`.
   - The PC takes only `Assets/Scripts/BotPlay`, `Assets/Scripts/BotPlayEditor` and `Tools/BotPlay` from this
     branch. Anything else is ignored.
2. Don't touch `Assets/Scripts/BotPlayRL`.
3. Bots may use only what a player could know.
   - Reading game objects and private fields by reflection is fine for what a player can see.
   - No hidden future or random state. For example, `TrainingKnight.Wild` was taken out for this reason.
4. Bots must play like people: varied skill and character, mistakes, and harassing others with grabs, shoves and
   dives.
5. Runs are headless. Never use `-botSound`.
6. Measured is not verified. Write "measured" in reports.
7. No player names, Steam ids, `Player.log` or PlayLogs content, record `pk`/`party` fields or seat_info `pc` values
   in code, notes or results.
8. Sword Fight's rules are locked (HANDOFF section 4 rule 16). Never bring back 다듬은 판 or 확장판.
9. Nothing is committed to `main`.

## 4. Latest results

### Whole matches

Each batch is 6 instances × 2 = 12 matches, run in simulated time. Each team has 1 novice, 3 average and 2 good bots.
Flags: `-botWayPrebuild -botWayBudgets -botFrame 60 -botMaxMatchSeconds 900 -botWayPartial`.

| batch | bot code | ends | median match | mini-games |
|---|---|---|---|---|
| mr12 | 304a2eee | crown 12 | 630 s | every mini-game played was done by the bots, 0 late |
| mr14 | 56c22765 | crown 12 | 663 s | 47 done, 0 late |
| mr15 | d0fc98fc | crown 11 (1 instance killed from outside, exit 0x40010004) | 616 s | 45 done, 0 late |

Weak sections, by rescues in 12 matches (mr14 → mr15):

- **Banquet (대연회장):** no_progress 29 → 28, fall_loop 22 → 13; median 255 → 268 s.
- **Wardrobe (왕실 옷방):** no_progress 24 → 11, fall_loop 5 → 8.
- **Carriage yard (왕실 마차뜰):** no_progress 56 → 33, nearly all at the plaza spot (0, 0, 102).
- **Grand stair (대계단 현관홀):** fall_loop 5 → 7. Falls a bot (novice/average/good): 7.75/3.83/4.56 → 8.12/4.71/3.19.

Full tables: `docs/results/mr14.md`, `docs/results/mr15.md`.

### People layer

Measured on mr14, per bot (novice / average / good):

| measure | novice | average | good | people |
|---|---|---|---|---|
| room time vs the match's median | 1.13 | 1.04 | 0.97 | groups 15 % apart |
| falls | 6.9 | 5.7 | 5.6 | — |
| rescues | 1.29 | 1.06 | 1.04 | — |
| dives a minute | 3.7 | 4.8 | 5.0 | 8 – 12.5 |
| knocked down by others a minute | 0.49 | 0.59 | 0.50 | 0.75 – 1.7 |

Social acts started a minute, by style: troublemaker 1.23, careful 0.94, rusher 0.78.

### Section sweeps

Each sweep is 12 bots a section, pilot runs of up to 420 s, in simulated time.

- **s18** (seed 19000, code 0798cb90): 11 sections clean 100 %. Weakest clean %:
  - portrait gallery 0 (through 92)
  - clock tower 0 (through 100, 5.8 falls a bot)
  - wardrobe 8, banquet 17, kitchen 17
  - carriage yard 58, flag yard 67, stables 75, rampart 75
- **s19a / s19b** (seeds 20000 / 21000, code d0fc98fc), clean %:
  - banquet 58 / 58: s18's 17 was the seed.
  - kitchen 33 / 17: it was 50–75 until s17, so this is likely a real drop.
  - wardrobe 42 / 58 (through 100 / 83).

Tables: `docs/results/s18.md`, `docs/results/s19a.md`, `docs/results/s19b.md`.

## 5. Open problems, biggest first

1. **Banquet.**
   - **Loft rope takes (z 195.4):** 35 falls, 29 of them while the bot waited on the take node at the edge.
     Round 11's `WayPilot.RopeEarly` is meant to fix this; untested.
   - **Beam rope queues** (z 213 and z 240): 8 no_progress.
   - **Table (x 11.6, cp 201):** 6 `way_lost no_way`. Nobody has taken this one.
   - **Climb-backs:** bots fall off the loft into the screens passage, which is not a kill floor, and climb back for
     85–100 s. This inflated no_progress. Round 11's `net_rebase` should fix the counting; untested.
2. **Wardrobe.**
   - **Lane 0 scepter:** the west lane's second chest is the staff chest. Its ledge at the end of the shaft has no
     floor on the map (walls only), so it gets no link. It is logged as `way_scepter_link a=-2 why=no_floor_before`.
     Bots use the east lane only.
   - **Trunk doors:** they are solid for 3 s of every 11 s. A map flooded in that window had no way over the chest
     lanes. Round 11's `BotEyes.Switched` treats them as passable; untested.
   - **Rail 1 robes:** puffs last 1.4 s of every 3.6 s and the turn is 14.5 s, so there are dry spells. Round 11
     takes only clean passes up to 6 turns ahead; untested.
   - **Other time sinks** (s11, bot-seconds): ironing ridges about 750, shears about 700, terraces about 500.
3. **Dives:** 3.7–5.9 a minute against people's 8–12.5.
   - `WayPilot.DiveRoom` refuses slopes (about 40 a match) and big drops (about 4).
   - `hop_busy` takes about 135 s a match and being in the air about 70 s.
   - `HopMean` is novice 3.5 / average 1.7 / good 1.2 s.
   - The guard exists because bots kept falling off the stair's beat 3 after their own dives.
4. **Knock-downs by others:** 0.45–0.59 a minute against people's 0.75–1.7.
   - About half of the ~115 social thinks a minute stop at `WayPilot.Calm`.
   - `SocialOk` queue and loose acts are rare: about 100 in 12 matches.
   - `WsBrawled` caps brawls.
5. **Carriage yard plaza (0, 0, 102):** no_progress 33 in mr15.
   - Brawls were capped in 0798cb90, and s18 had no social acts near its rescues there.
6. **Kitchen:** clean % fell to 17–33 % (no_progress 8–11). The suspect is the pan rule
   (`PawnRushBotRunner.KitchenPans`), whose region was fixed in round 8 and whose rim handling changed in round 9.
7. **Clock tower:** falls into the pendulum pit. In one case a bot was hit while resting on a node the planner had
   marked dangerous. The bell-ring knock-downs on the west beam are handled by `BellDanger`.
8. **Average vs good gap:** about 5–10 % in room time; the target is 15 % between groups.
9. **Mini-games F/G/H/I** (`MgLate.cs`):
   - Paths avoid only round obstacles, not walls or fence posts.
   - No skills are used.
   - The KingEscort rook push was changed after sm1; it played 67–112 s in mr12.

**Game-side, for JY rather than bot work:**

- `HallCarpet.png` is missing in the grand stair hall, which logs an error every run.
- The portrait gallery's hall floor under the boards has no way back and no respawn.
- The clock tower's bell beams are about 36 m long and the bell rings every 7.5 s.
- One "Destroying components immediately is not permitted during physics trigger/contact" error in mr15.

## 6. Round 11: in 7786db6c, not yet run

- `WayPilot.RopeEarly.cs`: a rope link starts within 1.3 m of its take node, so queueing and waiting back apply at
  every take. `-botWayNoRopeEarly` turns it off.
- `BotEyes.Switched.cs`, plus a hook in `WayMap.FloodSteps`: the wardrobe trunk's doorway counts as passable when the
  map floods.
- `WayPilot.Robes.cs`:
  - Only clean passes, up to 6 turns ahead; one shift is held through the spray.
  - The wait counts as queued for the safety net, up to 40 s.
  - Bots waiting on a hand link are exempt from StageTrust.
- `PawnRushBotRunner.SafetyNet`, the `net_rebase` line: a bot 20 m or more behind its best, with no fall for 2 s, gets
  its best moved down, so the way back counts as progress. This happens at most twice a section.

The first two queued batches check this round.

## 7. Run queue protocol

- `docs/run-queue.md` belongs to the cloud task. The PC never edits it.
- **One batch a line under `## Queue`:** `- <id> | <kind> | <args> | <note>`
  - **id:** letters, digits, `-` and `_`, unique.
  - **Done:** a batch is done when `docs/results/<id>.md` exists. To run the same batch again, use a new id.
  - **kind:** `sweep` runs sections with `Tools/BotPlay/sweep_all.py` and is scored by `scoreboard.py`. `match` runs
    whole matches with `Tools/BotPlay/mass_run.py` (6 matches a batch) and is scored by `gametest_report.py`.
- **Allowed args:**
  - **sweep:** `--keys a,b,c`, `--seed N`, `--drafts`, `--secs N` (up to 900).
  - **match:** `--batches N` (1–4), `--seed N`, `--instances N` (1–6).
  - **both:** `--extra=<flags>`, a space-separated list of `-bot…` flags with number values.
  - Quoting is optional: `--extra=-botFoo 0 -botBar` works too (fixed 12-19 19:35; r12-mr18 was refused only for this, so queue it again under a new id).
  - The PC always adds `-botWayPartial`. It refuses `-botSound` and anything else.
- **kind `sword`:**
  - **Command:** the PC runs `python -I Tools/BotPlay/sword_run.py <tag> [--seed N] [--instances 1-6] [--matches 1-50]
    [--extra=-bot... flags]` with the working directory `Tools/BotPlay`. `-botWayPartial` is always added; ignore it if
    it is not needed.
  - **Builds:** a build is the bot DLL from `Assets/Scripts/BotPlay` swapped into `C:/cf-gfx/botplay/build_way1`.
  - **Report:** the script must write `C:/cf-gfx/botplay/runs/sword_report_<tag>.md`. The PC copies that report into
    the results file.
  - **Launching the game:** use `run_bots.py`'s way of starting the game. A new file that adds `subprocess`,
    `os.remove`, `rmtree`, network or `Process.Start` calls makes the PC refuse the batch until JY looks at it. So
    import and reuse `run_bots.py` and `sweep_all.py` helpers rather than adding new process calls.
- **Section keys:**
  - Sections: `Early_1-1_RoyalWaterGarden Early_1-2_RoyalCarriageYard Early_1-3_FlagDrillYard Early_1-4_KnightStables
    Early_1-5_RookRampart Mid_2-1_GrandStairHall Mid_2-2_RoyalClockTower Mid_2-4_GrandBanquetHall Mid_2-5_RoyalKitchen
    Mid_2-6_PortraitGallery Late_3-1_RoyalLibrary Late_3-2_RoyalObservatory Late_3-3_RoyalVault Late_3-4_RoyalWardrobe
    Late_3-5_KingsCabinet Final_WarRoom Final_AudienceHall_E_ThroneStair`
  - Mini-games: `Early_A_Paint Early_C_Drawbridge Early_D_Capstan Mid_B_Planks Mid_E_Bells Mid_F_EnPassant
    Mid_J_KnightPads Late_G_KingEscort Late_H_Checkmate Late_I_CheckBlock`
  - `--drafts` without `--keys` runs every section and draft.
- **Order:** batches run in queue order. At the start of each batch the PC takes the bot code at the `bot-cloud` tip,
  and the result file names that commit.
  - If the code does not compile, the result file says so, with the compiler errors, and the batch is skipped.
- **When the queue is empty**, the PC checks again every 5 minutes.
- **Wall time:** a 12-match `match` batch takes about 35–45 minutes; a full sweep (`--drafts`) about 40 minutes.
- **Waiting:** runs no longer wait for other programs on the PC (JY, 12-19: the bot runs come first). The PC loop still waits for other bot work, so two batches never run at once.

## 8. How a batch runs on the PC (for reference)

- **Game build:** `C:/cf-gfx/botplay/build_way1/ChessFightBots.exe`, made from main 8a3d849c with `build_bots.ps1` in
  the project copy at `C:\cf-gfx\proj`.
- **After a pull:** only the bot DLL is recompiled from `Assets/Scripts/BotPlay` and swapped into the build
  (`swap_bot_dll.py`, about a minute).
- **Logs stay on the PC:** `C:/cf-gfx/botplay/runs/<id>_<section or bNN>/i<k>/pr_*.jsonl`, one JSON event a line.
  - **Main events:** `bot_info`, `section`, `fall`, `stuck`, `rescue` (`why` fall_loop / no_progress), `net_rebase`,
    `way_*` (planner and pilot), `mg_*` (mini-games), `eyes_summary` (per-bot counters), `way_social`.
  - Only summaries are pushed.
- **Safety net** (`PawnRushBotRunner.SafetyNet`):
  - A `stuck` line after 20 s without a new best.
  - A rescue to the next checkpoint after 60 s without a new best: `fall_loop` if the bot fell since its best,
    otherwise `no_progress`.
  - Queues, social holds and robe waits pause the clock.
- **What the results show:**
  - **Sweep:** per section, clean % (through with no rescue), through %, time median/max, rescues by reason, and falls
    a bot.
  - **Match:** per section, crossings, time median/p90, falls by skill, worst beats, rescues, rescue hot spots and
    stood-still spots; then the game's errors, grouped.

## 9. Cloud task log

- 12-19 ~17:20 KST, 22dbef1: `Tools/BotPlay/why_stuck.py`. `scoreboard.py` and `gametest_report.py` now end with a
  "Why bots stood still" section: per section and rescue hot spot, rescues by why, the stuck lines' intent and state,
  and the way and social lines each bot wrote in the 30 s before its rescue. A failure in it never fails a report.
- Queued after round 11's two batches: `r11-mr17` (one match batch, seed 47000) to read rescue causes for the carriage
  yard plaza, kitchen and banquet. No bot C# changed by the cloud task yet.
- Looked at, not started: the wardrobe's west lane (staff chest) needs a new sideways wall-climb link from the tray to
  the ledge, the ledge flooded on the map, and a pilot timed against the staff (`R.StaffSweeps`). Large; worth doing
  only if the west lane matters for the wardrobe's numbers.
- Next steps: read "Why bots stood still" in r11-mr16 / r11-s20 / r11-mr17, then fix the biggest unowned cause
  (carriage yard plaza, no_progress 33 in mr15; kitchen 8-11 no_progress in sweeps). Gate a fix behind a `-bot` flag when
  a queued batch is not meant to test it.
- 12-19 ~18:40 KST, round 12 (`WayMap.Search`): r11-mr16 (12 matches, measured) against mr15:
  - Banquet: no_progress 28 → 13, fall_loop 13 → 6, median 268 → 199 s. Round 11's rope-early likely did it; s20 checks.
  - Wardrobe: no_progress 11 → 4, fall_loop 8 → 5, but median 244 → 276 s and ironing-board falls 31 → 61. Four
    no_progress at (2, 31, 482), intent "예복 기다리기": the robe wait still runs past the net.
  - Grand stair fall_loop 7 → 4. Carriage yard plaza unchanged: no_progress 30, every one after `way_idle` "time_safest"
    at along 101-104 of 210, so every search there was cut at its 20 ms and the bot rested where it stood.
  - Fix: a cut search now goes to the place nearest the end it reached that stays clear 2.5 s, when that is 1.5 s
    nearer than where the bot stands (plan "time_ahead", logged as `search_aheads`). `-botWayNoCutAhead` turns it off.
  - The old `r11-mr17` became `r12-mr17` (2 batches, same seed) to test it. Not compiled here: the Linux compile
    script does not build the bot assembly.
- 12-19 ~19:10 KST: r11-s20, the first sweep the PC's queue ran, ran all 27 sections (exit 0) but its results file
  says "No report was made". scoreboard.py works on a made-up log here, so the cause is on the PC (the queue's sweep
  step, or something Windows-only). `scoreboard.py` now writes any failure into its `--md` file and exits 0. Queued
  `r12-s21` (all sections, seed 23000) after r12-mr17. **For the PC session:** if r12-s21 also has no report, the
  queue's sweep step (`cloud_queue.py`, not on this branch) needs a look.
- 12-19 ~19:20 KST, r12-mr17 (12 matches, seed 47000, measured) against r11-mr16: carriage yard plaza no_progress 30 → 0
  (median 141 → 139 s); all rescues in the match 70 → 30 (banquet 19 → 10, observatory 2, wardrobe 9, war room 4).
  Falls rose in the observatory (handle beat 118 → 181) and the carriage yard (0.30 → 0.55 a bot): seed or cut-ahead,
  so `r12-mr18` runs the same seed with `-botWayCutAhead 0` (new: the queue takes only flags with a number).
  - Wardrobe: (2, 35, 546) and (2, 31, 482) no_progress, intent "예복 기다리기" with no way line for 30 s: no clean
    robe pass in `RobeTurnsAhead` (6) turns, so the bot waits past the 40 s queue pause. Not changed yet.
  - War room: 4 no_progress at along 4-5 of 54, after `way_partial_route`: bots stand at the start on a partial map.
- 12-19 ~19:40 KST: r12-s21's report failed with `ModuleNotFoundError: why_stuck`: the queue runs the reports where their
  own folder is not on the path. scoreboard.py and gametest_report.py now put it there. r12-mr18 was refused ("argument
  0 is not allowed"); the PC has since fixed that (section 7). Requeued as `r12-mr19` (`--extra=-botWayNoCutAhead`) and `r12-s22` (s21 again).
- 12-19 ~20:10 KST, r12-mr19 (seed 47000, cut-ahead off) against r12-mr17 (on), measured: carriage yard no_progress 32
  against 0, falls a bot 0.17 against 0.55 (warehouse beat 0 against 10); all rescues 72 against 30; observatory handle
  falls 141 against 181. Cut-ahead stays on. Round 12b: its pick is never a node on an edge (`Edge < 0.5`), queued as
  `r12-mr20` on the same seed.
- 12-19 ~20:10 KST: dy asked for the Sword Fight bots to start now, alongside Pawn Rush (both at once).
- 12-19 ~20:40 KST, Sword Fight bots round 1 (cloud, not run yet):
  - `BotPlay/SwordBotRunner.cs` (`-botMatch sword`): build_way1 has only PawnRush_Round, so the runner takes the
    ragdoll prefab from that scene, then makes a scene as `Assets/Scenes/SwordFight.unity` has it (PhysicsProfile, the
    14 x 14 m platform, a camera, `SwordFightGame`). Offline the game plays `SwordVariant.Final`; nothing about the
    rules is touched. Every fighter is a bot; `LocalId` is an id nobody has, so no keyboard input reaches any pawn.
  - `BotPlay/SwordBrain.cs`: each bot is the game's own offline dummy brain (`RagdollLab/SwordReworkBot`, player
    inputs and skill keys only) with a people layer: it acts every `React` s (novice 0.30, average 0.20, good 0.13,
    ±15 % a bot) and looks away 0.5-1.3 s now and then (novice every ~9 s, average ~18, good ~40). Levels are dealt
    from one shuffled deck a match, the same for both sides.
  - Logs a match: `sw_<seed>_<time>.jsonl` (bot_info, phase, piece, score, struck, fall, ult, bot_summary, match_end).
  - `Tools/BotPlay/sword_run.py` (kind `sword`) starts the players through `run_bots.py` (new `--mode sword`; no new
    process calls) and writes `sword_report_<tag>.md`: ends, scores and per level cuts, hits, knock-downs, falls, time
    down and at the edge. Team size: `-botTeamSize N` in `--extra`, 3 if not given.
  - Not compiled here (no Unity on Linux for the bot assembly). Queued `sw1`.
- 12-19 ~20:50 KST, r12-s22 (all sections, seed 23000, round 12b, measured): banquet 100 % clean (s19: 58), carriage
  yard 100 %. Worst: kitchen 0 % (no_progress 9, fall_loop 5, all at the pans, x 36, z 328-332), portrait gallery 0 %
  (23 no_progress, bots on the hall floor under the boards: off the map, the game-side gap in section 5), clock tower
  8 % (fall_loop 12, pendulum pit), King's cabinet 42 %. `why_stuck.py` now also keeps the section rules' lines
  (kitchen_*, vault_*, stables_*, rampart_*, knight_*, route_*, garden_*); `r12-s23` reads the kitchen and clock tower.
- 12-19 ~21:10 KST: r12-mr20 (round 12b, same seed): carriage yard rescues still 0, but falls 0.70 / 0.87 / 0.45 and the
  warehouse waterwheel beat 18 (mr17: 10, mr19 off: 0). The edge rule did not help; cut-ahead's bots now cross the
  warehouse wheel and fall there now and then instead of standing. All rescues 37 (mr17 30, mr19 72). Kept as is.
- sw1 never started the game: `sword_run.py` handed `--extra -bot…` to run_bots.py as two words (argparse, exit 2).
  The bot DLL with the sword runner compiled (40eb8619). Fixed; `sw2` queued.
- 12-19 ~21:20 KST, round 13 (kitchen): r12-s23 showed every pan rescue after kitchen_pan_wait / _go again and again.
  A hop over a rim lifts the feet past `HobY + 0.45`, so the strip test dropped the bot's pan run in the air and the
  planner (which judges the pans dead) took it back. Now a bot with a run keeps it in the air up to `HobY + 1.8`.
  Queued `r13-s24` (same seed as s23) and `r13-s25`. Clock tower (s23: 8 % clean, 5.7 pendulum-pit falls a bot) is next.
- 12-19 ~22:30 KST, Sword Fight round 2 (cloud, not run yet; sw2 had not reported after an hour, likely a stuck
  match: the runner now ends a match after 900 real seconds and lifts a stuck pause). `SwordBrain`:
  - Looks every 0.32 / 0.25 / 0.20 s (novice / average / good, ±15 % a bot), JY's 0.2-0.3 s.
  - Styles dealt at random: aggressive (cuts sooner, no pauses), careful (steps back more), charger (rolls for a charge
    every ~0.6 s instead of 2.5-4.5 s), plain. Through reflection on the dummy brain's own timers.
  - Steps back out of a cut it sees start within 2.4 m (Final has no dodge key: walking out of reach is the dodge),
    by style and level; it checks the floor behind, except a novice now and then (a fall from the edge).
  - Whiffs: a click at 2.0-2.9 m, mostly the novice's.
  - `-botSwordPairs 1`: one a side, levels from the nine pairs by seed; the report gives win rate by level pair and
    actions a minute by style. Queued `sw3` (3 a side) and `sw4` (pairs).
- 12-19 ~22:40 KST: sw2 ran 72 min with no match log: the sword runner never started. A
  `[RuntimeInitializeOnLoadMethod]` added after the build is not called (the player lists them when built; the PC
  swaps only the bot DLL), so the game sat in PawnRush_Round. The sword runner now starts from
  `PawnRushBotRunner.Boot` (the build's own). **For the PC:** a new bot file can never add its own
  `RuntimeInitializeOnLoadMethod`. `sword_report` now shows the player log's [BotPlay] lines and tail when no match log
  exists. sw3 and sw4 (queued) take this fix.
- 12-19 ~22:50 KST: round 13 kitchen, measured: r13-s24 (seed 24000) 33 % clean, rescues 8 (r12-s23 same seed: 8 %,
  12); r13-s25 (seed 25000) 33 %, 8. Bots still wait / go / wait at the pans, mixed with shoves. New lines
  `kitchen_pan_run` and `kitchen_pan_drop` (which bound a bot under way left by); `r13-s26` repeats s25's seed with them.
- 12-19 ~23:00 KST, sw3 (Sword Fight round 2, 3 a side, 12 matches, measured): **all 12 ended normally** (result,
  240 s; 43 s wall a match), 6-6. Per bot a minute: cuts 12.6-13.2, hits 6.7 / 7.4 / 8.4 (novice / average / good),
  knocked down 8.9 / 7.8 / 7.2, falls 2.0 / 1.9 / 1.7, down 24-26 % of the time. Styles differ as meant: careful steps
  back 3.9 a min (aggressive 0.8), charger charges 4.9 a min (others 2.5-3.2), aggressive cuts most (14.9) and lands the
  most a cut (0.70). The levels are close together; sw4 (one a side) gives win rates.
  - Every side was king, queen and rook: the dummies take the first free piece. The runner now has each bot ask for
    pieces in its own random order first (`PieceRequest`, before the match's dummy pick in the same step).
- 12-19 ~23:10 KST: r13-s26 (kitchen, seed 25000): every rescue after `kitchen_pan_drop why=high` - also on the ground,
  a bot standing on a pan's rim (0.6 m) lost its run. A bot with a run now keeps it up to 0.85 m grounded, 1.8 m in
  the air. `r13-s27` repeats the seed.
- 12-19 ~23:20 KST, sw4 (one a side, 30 duels, all king - before the piece fix) and sw5 (3 a side, pieces picked),
  measured:
  - Level pairs (sw4): average beat novice 7 of 9, good beat novice 5 of 7 (1 draw), good beat average 3 of 5 (1
    draw); novice vs novice 1-2, average vs average 3-1, good vs good 2-0. Novice is clearly weaker; good vs average close.
  - sw5: bishops and knights now picked; 12 of 12 ended normally (8-4). The player logs have 3213 x
    "InvalidOperationException: Instancing is not supported." (new with bishops / knights: a skill's instanced drawing
    under -nographics; game-side, no effect on the counts seen).
  - Round 3: the dummy's aim wobble (±7°, the same for all) is scaled by level when it rolls a new one: novice ×1.6,
    good ×0.5. `sw6`: 48 duels over the nine pairs.
- 12-19 ~23:30 KST, r13-s27 (kitchen, seed 25000, measured): **83 % clean, 2 rescues** (r13-s26 same seed: 33 %, 8;
  r12-s22: 0 %). Queued `r13-s28` (seed 24000) and `r13-s29` (every section, seed 26000).
- 12-19 ~23:40 KST, sw6 (round 3, 48 duels, measured): good beat novice 10 of 11, good beat average 9 of 12, average
  beat novice 6 of 10; hits a cut 0.52 / 0.57 / 0.66. JY's target "good beats novice about 80 %" is met or a little
  past (small samples). White won 29 of 48: same-level duels went 4-1 to white twice - seed or a side edge; `sw7` adds
  48 more duels.
- 12-19 ~23:50 KST: `Tools/BotPlay/people_gates.py`, called at the end of gametest_report.py: per skill, travel dives
  a minute of live race time, dives due, and which gate stopped the due ones (state, slow, breath, busy and its parts,
  ahead, turn, floor, edge, lane), plus social starts and shoves a minute. For JY's targets (dives 8-12.5 a minute,
  knocked down 0.75-1.7). Queued `r13-mr21`.
- 12-20 ~00:00 KST, r13-s28 (kitchen, seed 24000): 75 % clean, 3 rescues, none at the pans (r13-s24: 33 %, 8).
  r13-s29 (all sections, seed 26000, measured): kitchen 100 % clean. Worst now: portrait gallery 0 % (game-side gap),
  wardrobe 25 % (robe waits at (2, 34, 644) with no clean pass, swept at the start (-2, 27, 492)), clock tower 33 %
  (through 75 %, pendulum pit 4.8 falls a bot), King's cabinet 50 % (7 no_progress, scattered, sorting board waits),
  war room 83 % (way_lost no_map at along 39 of 54), stables and rampart 75 %.
- sw7 (48 more duels, measured): with sw6, good beat novice 18 of 22 (2 draws: 82 %), good beat average 17 of 23,
  average beat novice 11 of 20 (2 draws). JY's "good beats novice about 80 %" holds. Equal levels: white won 21 of 31
  (novice 8-2, average 5-5, good 8-3) - maybe a side edge in the 1 v 1 start squares, maybe chance; worth a look if
  it holds up (game-side, not the bots).
- 12-20 ~00:30 KST, r13-mr21 (12 matches, measured): all to the crown; rescues 40 (banquet 14: rope takes and
  climb-backs; wardrobe 10: 7 robe waits; war room 7 at the start: climbs not ready). People layer (new): dives a
  minute of live race time 5.9 / 7.8 / 8.2 (novice / average / good); of due dives, the gates were busy 35-36 % (off the
  map 42 %, a leap 39 %, boarding 19 %), in the air or down 21 %, too slow 14-18 %, floor 8-9 %. Social starts 0.85-0.93
  a minute. A robe wait now logs every 15 s what it waits for (`way_robe` wait_none / wait_pick); `r13-s31` reads it.
- 12-20 ~00:50 KST: sw8 (5 a side, 12 matches): all ended normally, all five pieces used, 70 falls a match. r13-s30
  (seed 27000): clock tower 0 % clean, through 42 %, 6.6 pendulum-pit falls a bot; King's cabinet 42 % (3 rescues at the
  scroll bar after missed throws); wardrobe 17 %. The clock tower's rescue lines show shoves and throws by the pit, so
  `fall` lines now carry `by` (none / foe / mate: another bot put the faller down in the 6 s before, from SmartBot's
  new LandedOn) and both reports end with "Falls after another bot put it down" per section. `r13-s32` repeats the seed.
- 12-20 ~01:00 KST, r13-s31 (wardrobe, seed 28000): 58 % clean; 3 of 4 rescues were robe waits **with a pass picked**
  (`way_robe wait_pick`): a queue of riders, one a pass, moved on by the net after its 40 s queue pause. The net now
  holds up to 130 s for a bot waiting on a picked robe pass (`WayPilot.RobeWaitingPick`). `r13-s33` repeats the seed.
- 12-20 ~01:10 KST, r13-s32 (clock tower, seed 27000): 25 % clean, 92 falls, only 3 after another bot put the faller
  down: the pendulum pit's falls are the bots' own (rescue lines: leaps up and jumps that miss). The reports now also
  list, for the worst beats, each faller's last way line in the 3 s before (`people_gates.py`); `r13-s34` reads it.
- 12-20 ~01:15 KST, r13-s33 (wardrobe, seed 28000, net held 130 s for robe waits): no robe-wait rescue, but only 25 %
  through by the sweep's end (r13-s31: 92 %). The queue at the rails (one rider a clean pass) is the limit; the net's
  move-on was carrying the waiting bots past it. Reverted to the 40 s pause. Next idea, not started: more riders a pass
  or more passes (the robe's top and the puff timing decide - needs a look at RobeIntoSpray and the robe's size).
- 12-20 ~01:30 KST, round 14 (clock tower): r13-s34 showed the pendulum pit's 61 falls as 30 right after a `way_hit`
  and 14 after a jump's landing. The lens hits whatever its box (BobR + 0.15 in the swing plane, BobT / 2 + 0.2 across)
  meets, the whole body; the map's own marks follow it as a solid at the feet. `TowerPendulumDanger` (WayDangers.Clock)
  marks a place whose pawn, feet to head, the lens's box meets, sampled through each moment. `-botWayNoPendulumBody`
  turns it off. Queued `r14-s35` (same seed as s34) and `r14-s36`.
- 12-20 ~00:40 KST, round 14 measured: r14-s35 (seed 27000, against r13-s34): falls 100 → 60, pit falls 61 → 37, falls
  right after a way_hit 30 → 11, through 75 → 83 %; but clean 25 → 0 % and no_progress 9 → 15 (bots standing on the
  climb at (-4..-12, 7-13, 274), leaps up and jumps). r14-s36 (seed 29000, no baseline): 25 % clean, 50 % through, pit
  falls 70 (27 after a way_hit, 20 after a jump's landing). Kept; the pit still needs work: in-air lens hits and the
  landings after jumps.
- 12-20 ~01:30 KST, round 15 (JY: several fixes a round; drafts skipped - the clock tower's pendulum change from round
  14 stays, the jump-height add-on was backed out):
  - Knock-downs (target 0.75-1.7 a minute, bots ~0.5): the roll for a shove or grab on someone near ×1.6
    (`-botSocialScale N`, 1 = before).
  - Wardrobe: two riders may claim a robe pass (`-botRobeOne` = one, as before); r15-s37 / s38 are the A/B.
  - Banquet, war room and grand stair: no change yet (the rope, table and start-climb causes need more than the
    summaries show).
- 12-20 ~02:50 KST, round 16 (JY's play test: mechanical, hesitating, no malice, no flight). Not run yet:
  - `PawnRushBotRunner.Human.cs`, a last hand on each bot's input where nothing precise is under way (WayPilot.Busy
    false, on the ground, 1.3 m or more from an edge): after 0.4-1 s still it steps and back, looks round or hops
    (`-botNoStill`; at a rope or robe queue only looks and hops); on open floor its line drifts a few degrees on two
    slow waves a bot and the pace eases off now and then, the aim leading into turns (`-botNoWobble`); an opponent
    closing in fast within 3.5 m, facing it, is side-stepped at a sprint (`-botNoFlee`; careful often, troublemakers
    seldom). Logged as `human` lines (steps, looks, hops, flees, still_s, live_s) and `human_flee`; the reports' new
    table "The look of a person" has still seconds a minute out of queues.
  - Malice: a troublemaker is a chaser too, every chaser hunts SocialScale times as often, troublemakers for 8 s.
  - Sword Fight round 4 (`SwordBrain.Moves`, `-botSwordNoMoves`): backs off from two or more opponents within 4 m
    (fewer friends) for about a second, keeps away when hurt past 60, and non-aggressive bots circle at 1.8-3.2 m.
  - A/B pairs queued: r16-s40 / s41 (four non-draft sections), sw9 / sw10.

- 2026-12-20 03:20 KST (cloud) - Round 17 measures only (no behaviour change): the `human` line now also gives the bot's style,
  metres walked on open floor, degrees turned, pace spread and seconds within 2.5 m of a foe; people_gates.py adds a table by
  style: turn a 10 m (a ruler line is 0), pace spread, near a foe s/min, flights, and social acts a minute (hunts, shoves, toys,
  revenge, grudge/feud, rescues). These are JY's measures for "mechanical" and "malice"; batches still queued pick them up.

- 2026-12-20 04:30 KST (cloud) - r15-mr23 (round 15, 12 matches, all to the crown, 151 min wall: twice r14-mr22's 79 min;
  match median 624 s against 558 s). Measured against r14-mr22: rescues 35 against 38 (banquet 19 against 10, wardrobe 10
  against 14); shoves a live minute novice/average/good .52/.45/.39 against .40/.43/.33 (social x1.6 gives about +15%, not
  +60%: most social starts are held by the gates); dives a minute 5.5/7.6/7.8 against 6.1/7.8/8.3. Falls a foe caused are still
  about 1 a section. Wardrobe robe pick waits (wait_pick) still end in rescues; the wardrobe A/B r15-s37/s38 decides two riders.
  Banquet's extra rescues are rope climb-backs and table no_way at x 12 (way_lost.no_way for 45 s), the same spots as before.
  Round 15 kept for now; banquet no_way at (12, 5) is the next fix.

- 2026-12-20 04:50 KST (cloud) - Round 18, back onto the way (WayPilot.Back.cs, `-botWayNoBack` off): a bot whose node has no
  way on to the end (no_way) used to give up and stand until the 60 s rescue (banquet table end (12, 5, 240), 4 rescues in
  r15-mr23, 45 s of way_lost no_way each). Now it walks (or hops up a step) to the nearest node within 6 m that does lead on,
  with floor under every half metre of the line, for up to 3 s, then plans as ever; logged way_back. A/B queued: r18-s42 / r18-s43.

- 2026-12-20 05:10 KST (cloud) - Round 16's Human.cs did not compile on the PC (BotPersona is a struct: four null checks), so
  r15-s37, r15-s38, r15-s39, r16-s40, r16-s41, sw9 and sw10 did not run. Fixed; the cloud session now compile-checks
  Assets/Scripts/BotPlay with Roslyn against the Unity 2021 references before each push (all runtime assemblies in one, with
  stubs for the few Unity 6 UI calls; errors in BotPlay files only). Requeued as sw11/sw12, r16-s44/s45, r15-s46/s47; r15-s39
  is dropped (its banquet and grand stair are in r16-s44, the banquet's no-way stand in r18-s42/s43).

- 2026-12-20 05:00 KST (cloud) - sw11 (Sword round 4) against sw12 (no moves), 12 matches each, 3 a side, seed 57000, measured:
  round 4 halved the fighting (cuts a min 8.5 - 9.2 against 13.1 - 14.6; knocked down a min 3.4 - 4.5 against 8.4 - 8.5) and
  careful bots fell more (2.39 against 1.84 a min) - backing off 3.7 - 6.4 times a minute, asked again at every look. It did
  open the levels and styles up: knocked down a min novice 4.52 / good 3.38 (none: 8.47 / 8.47), hits a cut .38 / .49;
  aggressive never backs or circles, careful backs off 6.4 a min. Round 5 (SwordBrain.cs): cool-downs (2.5 - 4 s after
  backing off, 1.2 - 2.5 s after a circle; -botSwordNoCool), backing off only with 1.1 m of floor to the edge 1.8 m on,
  and malice - a hurt (over 50) or downed foe within 7 m becomes the target for 3 - 5 s, often for aggressive and chargers
  (-botSwordNoMalice); bot_summary adds hunts and hovers. Queued sw13 / sw14.

- 2026-12-20 05:15 KST (cloud) - r16-s44 (round 16 human touches on) against r16-s45 (off), seed 32000, one run a section,
  measured: still seconds a minute out of queues on 5.3 / 7.1 / 5.1 (novice / average / good) against off 6.8 / 4.5 / 3.4 - no
  better; the touch acted seldom (steps 0.2, looks 0.3 - 1.0 a minute) because the bots stand still where the plan waits (Busy:
  a deck coming, a timed leap, a rest) or by an edge, where it was kept out. Flights 0.25 - 0.95 a min (careful 1.34,
  troublemaker 0.19); time within 2.5 m of a foe 13 - 15 s/min against 10 - 12; shoves rusher 0.70 against 0.35. Rescues 10
  against 4 (wardrobe 5 / 4, grand stair 3 fall loops / 0 - way_hit and swept falls), falls a bot wardrobe 4.67 / 7.00, grand
  stair 5.50 / 4.08, through % wardrobe 92 / 67: one run each, noise as big as the change. The turn a 10 m (900 degrees) read the
  hips' shaking: now read off half-metre chords. Round 19: the touch reaches the plan's waits (WayPilot.WaitsOnPlan: resting, a
  deck coming, a timed leap more than 1 s off) - looks round, and hops where the edge is 0.8 m or more away (-botNoWaitTouch);
  the human line splits still seconds into waiting and by an edge. Queued r19-s50 / r19-s51.

- 2026-12-20 05:15 KST (cloud) - Wardrobe A/B, seed 28000, one run each, measured: two riders a robe pass (r15-s46) 42 % clean,
  100 % through, 9 rescues (robe wait_pick 2, a scuffle on the start climbs at (-4, 28, 396) 4 - hits and revenge rolls) against
  one rider (r15-s47, -botRobeOne) 58 % clean, 92 % through, 4 rescues (wait_pick 1, falls at the ironing board 2). No clear
  gain from two riders; kept (through 100 %), to be read again in the next whole-match batch.

- 2026-12-20 05:45 KST (cloud) - Round 20, bots as people (JY's correction, "the forest"): design in `docs/play-types.md`
  (seven Pawn Rush play types with a Korean list for JY: 승부사 winner, 훼방꾼 troll, 안전주의자 safe, 뉴비 newcomer,
  장난꾸러기 goof, 다혈질 hothead, 따라쟁이 follower; Sword Fight types listed for the next step). Code
  `PawnRushBotRunner.Mind.cs` behind `-botMind`: a type a bot from its persona and the seed, a mood (frustration from falls,
  more when a foe did it, fading over a minute; confidence from clean sections), one intent at a time picked again on
  events (fell, put down, new section, took the lead, fell last, time): race, catch_up, keep_lead, payback (hunts the foe
  that put it down: SmartBot.MindVictim), mess, careful, watch (a newcomer stops on open floor to size up the next hard part,
  looking at it), follow (eyes on and pace of the bot ahead), fool, play_around (frustrated and last). It sets the pace and
  sprint on open floor, the gaze (aim up to 60 degrees off the walk toward what it wants) and the social odds
  (SmartBot.MindSocial); never a bot busy with a jump, deck or rope. Logs mind_type, mind, mind_summary; people_gates adds
  "Play types" (intents, still with and without a reason, falls, flights, near a foe, shoves, hunts, paybacks by type).
  Measures cannot judge it alone: JY's eyes decide (PLAY_with_bots.bat with -botMind). Queued r20-s52 and r20-mr24.
  Also: WayPilot.Back logs way_back_none (why: none_near / no_floor) - r18-s48 shows the banquet spot (12, 9, 304) never
  found a way back.

- 2026-12-20 06:00 KST (cloud) - sw13 (Sword round 5: cool-downs, malice) against sw14 (round 5 off), 12 matches each,
  seed 57000, measured: cuts a min about the same (9 against 9; no moves at all, sw12: 13.6); careful falls 1.86 against
  2.19; aggressive hits a cut .62 against .54; victims picked 11 a min for aggressive (it is nearly always on one), but the
  levels closed up again (knocked down a min novice 4.60 / good 4.47 against 4.09 / 3.97). Round 6 (JY's "forest"): play
  types for Sword Fight behind -botSwordTypes (SwordPersona.Types, SwordBrain.TypeMoves; Korean table in
  docs/play-types.md): rusher, counter (waits at the edge of reach, in when the other's cut ends), kiter (out after its own
  cut), opportunist (keeps off a fresh target nobody of its side is on), team (back to a friend when alone), survivor (keeps
  away while more than two foes are left), showoff (circles close, charges). bot_summary adds holds, kites, waits,
  regroups, avoids; the report a "Play types" table. Queued sw15 (3 a side) and sw16 (one a side, level pairs).

- 2026-12-20 05:35 KST (cloud) - Round 19 A/B, seed 32000, measured: the wait touch on (r19-s50) against off (r19-s51):
  still seconds a minute 4.3 / 5.3 / 4.5 against 4.4 / 5.2 / 5.8 (no gain); of them waiting on the plan only 0.5 - 0.8 and by
  an edge 0.9 - 3.0 - the rest (about 3 s a minute) is still with neither, which -botMind now counts as still without a
  reason. Rescues 15 against 6 (banquet rope queue 6 against 0, wardrobe 9 against 5). Backed out: the wait touch is off by
  default (-botWaitTouch turns it on). The turn read off chords: 260 - 280 degrees a 10 m by style.

- 2026-12-20 05:45 KST (cloud) - r20-s52 (-botMind, seed 32000; the wait touch was still on in that build), measured against
  r19-s50 (the same without -botMind): rescues 6 against 15 (wardrobe 3 / 9, banquet 3 / 6), through % wardrobe 58 / 75,
  slower (garden median 209 s against 139: the types' own pace). The types come apart in the numbers: shoves a minute goof
  .72, hothead .56, newcomer .36, winner .24, safe .09; flights safe 1.34, newcomer .85, winner .40, goof .36; intents
  goof fool 61 % / race 39 %, safe careful 82 % / keep_lead 18 %, winner race 94 %; intent changes a minute 0.7 - 5.1, mostly on
  time, took_lead, new_section, next_part (a newcomer's look before the next hard part) and fell_last. Paybacks 0: a foe
  rarely makes a bot fall; now a knock-down by a foe (SmartBot.HurtBy) can start one too. This seed dealt no troll or
  follower. Queued r20-s53 / s54 (seed 34000, with and without).

- 2026-12-20 05:55 KST (cloud) - Mind: mistakes from the mind (JY's forest list). WayPilot.MindHurry (0 - 1, set by the mind:
  frustration over 0.4, or a winner or hothead catching up / paying back) takes a window one step tighter over 0.5 and adds up
  to 0.15 to the fumble chance of a timed go; a safe player hurries less. mind_summary adds fumbles and timed goes; "Play
  types" a fumbled % column. In r20-s53 (queued, -botMind).

- 2026-12-20 06:05 KST (cloud) - For JY's own look: `-botMindLabels` (with `-botMind`) puts each bot's play type and intent
  over its head in Korean (e.g. "훼방꾼 / 훼방 → 1등 B2", "다혈질 / 복수 → W3", "(짜증)" when frustrated). Off in every
  measured run. **For the PC session:** a `PLAY_with_bots_mind.bat` beside `PLAY_with_bots.bat`, the same with
  `-botMind -botMindLabels` (and one with `-botMind` alone, no labels, for JY's blind look: can JY tell the types apart?),
  would let JY see round 20 at lunch.

- 2026-12-20 06:10 KST (cloud) - Sword Fight types: the last push - behind on the score with under 30 s left (the HUD's clock
  and score), or in sudden death, every type stops holding back and goes in, cutting sooner (SwordBrain.LastPush; bot_summary
  push_s). In sw15 / sw16 (not run yet).

- 2026-12-20 06:20 KST (cloud) - r20-mr24 (-botMind, 12 matches, seed 49200; 29 min wall - the PC is fast again), measured:
  11 to the crown, 1 timeout; rescues 56 (wardrobe 27: robe wait_pick at (2, 31, 482) 7, fall loops 16; garden 10, banquet
  8, grand stair 7, observatory 4) against r15-mr23's 35 on seed 49100 - not yet a fair A/B (another seed deals other
  sections and robes): r20-mr25 queued, the same seed without -botMind. All seven types are apart in the numbers: shoves a min
  troll .99, goof .91, hothead .62, follower .54, newcomer .32, winner .31, safe .16; hunts troll .51 (others .01 - .11);
  flights safe 1.12, newcomer 1.10, troll .28, winner .35; intents follower follow 58 %, goof fool 60 %, troll mess 100 %,
  winner race 93 %, safe careful 92 %. Still without a reason 1.8 - 4.3 s a min (winner 4.3). Paybacks 2 in 12 matches (from
  falls; the knock-down trigger came after this build). The way_robe wait line now carries sta (breath) and d (from its
  spot); why_stuck's example lines show in_s, claims, sta, d.

- 2026-12-20 06:25 KST (cloud) - sw15 (Sword types, 3 a side, seed 57000; built before the last push), measured: the types
  fight apart - hits a min rusher 8.3, counter 6.0, team 5.2, opportunist 4.9, kiter 4.5, showoff 4.2, survivor 3.5; knocked
  down a min showoff 7.1, rusher 6.0 ... survivor 3.3; falls a min survivor 1.48 ... opportunist 2.22; own moves a min:
  counter holds 6.6, kiter kites 4.5, opportunist waits 9.3, team regroups 3.7, survivor avoids 10.8. Cuts a min 8 - 12.5 (no
  moves: 13.6). Every match ended normally, 6 / 6. sw16 (levels one a side, with types) next.

- 2026-12-20 06:15 KST (cloud) - sw16 (Sword types, one a side over the level pairs, 48 duels, seed 58000), measured: the levels
  still part with types dealt - good beat novice 8 of 11 (73 %; styles, sw4/6/7: 82 %), good beat average 6 of 10, average
  beat novice 7 of 11; knocked down a min novice 6.66, average 5.28, good 4.45. Types now decide part of a duel, as people's
  play would; the ordering holds.

- 2026-12-20 06:35 KST (cloud) - -botMind A/B on seed 34000 (r20-s53 on, r20-s54 off), measured: rescues 15 against 16
  (wardrobe 12 / 8, grand stair 1 / 7, garden 1 / 0, banquet 1 / 1); falls a bot lower with the mind (wardrobe 2.08 / 4.17,
  grand stair 3.50 / 5.75: the types' own pace); paybacks now start (knocked 32 intent changes; winner .28 a min, hothead .19),
  gang-ups on the race leader troll 4, winner 16. Follower still without a reason 12.6 s a min (4 bots; to look into). The
  wardrobe's no_progress (11) were robe waits: with four claims on the rail the first free pass was 102 s off (in_s 102,
  claims 4). Round 21 (WayPilot.Robes): past 25 s a bot squeezes onto a nearer claimed pass (way_robe pick squeezed true;
  -botRobeWaitAll: as before). Queued r21-s55 / s56.

- 2026-12-20 06:50 KST (cloud) - r20-mr25 (seed 49200 without -botMind), measured: 12 crowns, 23 rescues (wardrobe 10,
  banquet 6, grand stair 3, observatory 2, garden 1, carriage yard 1) against r20-mr24 with the mind: 11 crowns, 56 rescues
  (wardrobe 27, garden 10). The mind costs the clearing as it stood in mr24. Garden's extra rescues: bots waiting at the boats
  (28, 4, 76 - 82) in scuffles - shove, grab, revenge rolls - then 40 s with no way line. Changes (round 21 mind): social
  odds capped at 2.2 (a troll could reach 6.6) and never raised in a queue; at a wait on the plan the mind leaves the aim to
  the pilot; with the robe squeeze. Queued r21-mr26 on the same seed. -botMind stays off by default until a whole-match run
  shows no more rescues than without.

- 2026-12-20 06:58 KST (cloud) - r21-s55 (wardrobe, -botMind, robe squeeze), measured: 5 rescues against r20-s53's 12 (58 %
  clean, 100 % through), but the robe waits are still there: a pick 101 s off with one claim - the maid's puffs leave no
  clean pass for 100 s, the queue is not the limit. Round 21b: past 25 s the bot also takes a pass a puff may catch (the
  risk of a fall, as a person would). Queued r21-s57.

- 2026-12-20 07:35 KST (cloud) - r21-mr26 (round 21 mind, seed 49200), measured: 12 crowns, 53 rescues (banquet 19, wardrobe
  14, grand stair 7, garden 6, observatory 6, war room 1) against r20-mr25 without the mind 23 - the cap on social odds did
  not bring it back. Banquet (12, 9, 304): no_way, and way_back_none says the floor that leads on is 1 m off and 2.4 m up:
  round 21c climbs it (WayPilot.Back: hands on, into the wall, up, a hop over 1.2 m; -botWayNoBackClimb). To find which
  part of the mind costs the clearing: -botMindNoSocial / NoPace / NoGaze / NoWatch / NoHurry, and ablations r21-mr27 (no
  mind, the new baseline) to mr30 queued on the same seed. The types still part in mr26 (shoves troll .96 / goof .92 / ... /
  winner .21; flights safe 1.44 / newcomer 1.13 / ... / troll .27; paybacks hothead .24, winner .22; gang-ups troll 47,
  winner 70 in 12 matches; fumbled timed goes newcomer 17 %, hothead 10 %, others 7 - 9 %).

- 2026-12-20 07:40 KST (cloud) - r21-s57 (wardrobe, -botMind, robe risk past 25 s), measured: no robe-wait rescue left (1
  no_progress on the start climbs, 4 fall loops at the boards and the ironing board); 58 % clean, 100 % through, falls 4.17 a
  bot. The long robe waits (r20-s53: 11, r21-s55: 2) are gone in this run.

- 2026-12-20 08:05 KST (cloud) - r21-mr27 (no mind; robe risk and climb back in), measured: 12 crowns, 34 rescues (wardrobe
  14, banquet 10, grand stair 5, observatory 3, chess hall 1, war room 1) against r20-mr25's 23 on the same seed. Wardrobe:
  fall loops from risky robe passes taken every 2 s (pick in_s 1.3, miss, pick, miss) - the risk came as soon as the best
  clean pass was far. `-botRobeRiskLate` (off while the ablations run): the risk only after 25 s at the rail and before two
  misses; A/B r22-s58 / s59. The banquet climb back tried every 5 s at (12, 5, 236) and never got up (d 0.4, up 2.4): that
  wall does not take a climb; one rescue.

- 2026-12-20 09:00 KST (cloud) - Mind ablations on seed 49200, measured (12 matches each, all to the crown): no mind
  (r21-mr27) 34 rescues; the mind without its social hand (r21-mr28) 56 (garden boats 9, wardrobe 22); the mind without its
  body - pace, gaze, watching stops (r21-mr29) 36, garden 0. So the body costs the clearing, not the malice: a bot slowed
  by its type under a plan made at full speed (and its sprint turned off or on against the plan) comes late or early to
  every timed window - the garden's boats most. Round 22: the mind's pace goes to the planner (WayPilot.MindPace, plan speed
  times the pace) and the sprint stays the pilot's (only catch_up and payback may hold it). Queued r22-mr31.

- 2026-12-20 09:25 KST (cloud) - r21-mr30 (the mind without hurry, seed 49200), measured: 12 crowns, 54 rescues (wardrobe 24,
  grand stair 11, banquet 8, garden 8, the king's study 3). With mr28 (no social, 56) and mr29 (no body, 36): the body is what
  costs the clearing; hurry and malice do not. Round 22 (MindPace) in r22-mr31.

- 2026-12-20 09:35 KST (cloud) - Wardrobe A/B seed 34000, measured: -botRobeRiskLate (r22-s58) 7 rescues (6 fall loops), 50 %
  clean, falls 3.25 a bot, against the risk whenever the best clean pass is far (r22-s59) 6 rescues, 58 % clean, falls 5.00.
  No clear difference in one run each; left off by default for now.

- 2026-12-20 10:05 KST (cloud) - r22-mr31 (mind with its pace told to the plan, seed 49200), measured: 12 crowns, 50 rescues
  (wardrobe 22, banquet 10, garden 9, grand stair 7, chess hall 2) - MindPace did not bring it back. The body's other parts,
  the gaze and the watching stops, are next: r22-mr32 (-botMindNoGaze) and r22-mr33 (-botMindNoWatch) queued. The types
  still part (shoves troll 1.17 / goof .92 ... winner .30; flights safe 1.34, newcomer 1.19 ... troll .27; paybacks hothead
  and winner .26, troll .19; gang-ups troll 43, winner 101).

- 2026-12-20 10:45 KST (cloud) - r22-mr32 (the mind without its gaze), measured: 11 crowns, 1 timeout, 55 rescues - not the
  gaze. Left: the pace (or the watching stops, r22-mr33 running). Round 23: the type's pace only where WayPilot.Calm (its
  floor, quiet for 1.5 s around, an edge a metre off, no deck in its plan), the plan's own pace elsewhere
  (-botMindPaceAnywhere: as round 22). Queued r23-mr34.

- 2026-12-20 11:10 KST (cloud) - r22-mr33 (the mind without its watching stops), measured: 12 crowns, 58 rescues (wardrobe 30,
  banquet 10, garden 8, grand stair 5, war room 3, observatory 2). Not the watching. Of the body only the pace is left:
  r23-mr34 (pace only where calm) is the test.

- 2026-12-20 11:40 KST (cloud) - **r23-mr34 (round 23 mind, seed 49200), measured: 12 crowns, 33 rescues** (banquet 12, garden
  7, wardrobe 6, grand stair 5, observatory 2, war room 1) against no mind r21-mr27's 34 on the same seed - the clearing is
  back, and the types still part: shoves a min troll 1.02, goof .86, follower .48, hothead .40, safe .23, winner .22, newcomer
  .20; flights safe 1.22, newcomer .97 ... troll .28; hunts troll .26 (others .02 - .17); intents follow 53 %, fool 59 %,
  mess 98 %, careful 88 - 91 %, race 70 - 91 %; still without a reason 0.7 - 3.0 s a min; gang-ups on the race leader troll
  31, winner 67; paybacks .02 - .18 a min. The cost was the type's pace under the plan's timing; round 23 keeps it to calm
  floor. A second seed A/B (r23-mr35 / mr36) is queued; if it holds, -botMind becomes the default.
  **For JY's look now:** `-botMind -botMindLabels` on PLAY_with_bots (labels over each bot: type and intent in Korean).

- 2026-12-20 12:30 KST (cloud) - Second seed (49300), measured: the mind (r23-mr35) 12 crowns, 42 rescues (banquet 11, grand
  stair 10, observatory 8, wardrobe 6, garden 5, war room 2), match median 603 s; no mind (r23-mr36) 12 crowns, 32 (grand stair 8,
  banquet 8, wardrobe 7, war room 5, garden 3, observatory 1), 567 s. The mind still costs about ten rescues on this seed; the
  observatory's extra ones are brawls at its waits (a bot hit four and five times running, revenge rolls on two or three foes).
  -botMind stays off by default. Round 24: social odds capped at 1.6, and a payback or gang-up only with open floor between
  (WsFair not loose). Queued r24-mr37 on seed 49300.

- 2026-12-20 13:05 KST (cloud) - **r24-mr37 (round 24 mind, seed 49300), measured: 12 crowns, 26 rescues** (observatory 9,
  banquet 6, grand stair 4, wardrobe 4, garden 3) against no mind r23-mr36's 32 on the same seed; with seed 49200 (33 against
  34) the mind keeps the clearing on two seeds. The types still part (shoves troll .92, goof .85, follower .63 ... safe .28,
  newcomer .28; flights safe 1.56, follower 1.28, newcomer 1.05 ... troll .33). **The mind is now on by default**
  (`-botNoMind` turns it off; `-botMindLabels` shows type and intent over each bot), and **Sword Fight deals play types by
  default** (`-botSwordStyles`: the four styles). The observatory's 9 (no mind: 1) are the next thing to look at.
  Queued r24-mr38 (default, seed 49200) and sw17.

- 2026-12-20 13:40 KST (cloud) - r24-mr38 (the mind by default, seed 49200), measured: 12 crowns, 42 rescues (wardrobe 11, grand
  stair 10, banquet 9, garden 8, war room 2, observatory 2) against r23-mr34's 33 and no mind r21-mr27's 34 on the same seed.
  Runs of one seed move by about ten (no mind on 49200: r20-mr25 23, r21-mr27 34), so over the last three mind runs (33, 26,
  42; mean 34) against the last three without (34, 32, 23; mean 30) the mind is within that spread. Kept on; the garden boats
  (8) are its usual extra. sw17 (types by default, seed 59000): every match ended (white 8, black 4); the types as in sw15
  (hits a min rusher 9.4 ... survivor 3.8; last push 6 - 16 s a bot).

- 2026-12-20 13:55 KST (cloud) - way_quiet (WayPilot.Back.cs): every 10 s a bot's feet have moved under a metre, one line of
  the pilot's state (lost and why, deck, leap, holding, rope, resting, no plan, boards, walking; the plan's why, V, the move
  asked for, the pawn's state) - for the garden boats' 40 s stands after scuffles. r24-s60 (the garden alone, the mind on):
  100 % clean, no rescue, nothing to read yet. Queued r24-mr39 / mr40 (seed 49400, with and without the mind).

- 2026-12-20 15:20 KST (cloud) - r24-mr39 (the mind by default, seed 49400), measured: 12 crowns, 53 rescues spread over many
  spots (banquet 16, garden 12, grand stair 10, observatory 8, the king's study 4, laundry 3); way_quiet lines: mostly
  "no_plan" or "walking" with the node unknown (v -1) and the full move asked - pushing into something off the map's floor.
  r24-mr40 (same seed without the mind) still to come for the ledger. For the skill chat: **promotion pads** - round 25
  (`-botPads`, PawnRushBotRunner.Pads.cs, off by default so sk-mr41/42 run as asked): in a mini-game section a pawn of the
  pad's team, the pad unused and within 14 m on about its floor, goes and stands on it until the cards come (one bot a pad,
  a safe player or newcomer half the time, given up after 9 s); the mind shows it as 승급하기; logged pad_go / pad_off;
  people_gates adds "Promotion pads". Queued r25-mr43. The side bias (team 0 won 24 of 36 in r24-mr37..39) is next.

- 2026-12-20 15:30 KST (cloud) - Side bias (the skill chat: team 0 won 24 of 36 in r24-mr37..39): the runner stepped the bots
  in one order every frame, team 0's first, so team 0 always got the frame's planning room (WayWorld.PlanRoom, a 20 ms
  budget a frame) and the first claim on a rope, a robe or a pad. The order now turns by one each frame (on by default,
  `-botFixedOrder`: as before). Batches from this push on (sk-mr41/42 if not started) have it; the wins by team in the next
  whole-match batches will show whether that was the cause.

- 2026-12-20 15:50 KST (cloud) - r24-mr40 (seed 49400 without the mind), measured: 12 crowns, rescues wardrobe 11, grand stair
  7, banquet 5, war room 4, king's study 3, observatory 2 (and less elsewhere) against the mind's 53 (banquet 16, garden 12).
  Ledger, mind against no mind, by seed: 49200 33 / 42 against 34; 49300 26 against 32; 49400 53 against about 32 - the mind
  costs some eight rescues in twelve matches on average, mostly at the banquet's ropes and the garden's boats where bots
  scuffle. Queued r25-mr44 (seed 49400, the mind without its social hand) to see if that is the part. People's knock-downs
  by an opponent (1.41 a person-minute against the bots' 0.4) pull the other way; the next social change has to raise
  knock-downs on open floor while keeping scuffles out of the waits.

- 2026-12-20 16:20 KST (cloud) - r25-mr43 (seed 49400, `-botPads`), measured: 12 crowns; 48 pad runs, **34 promotions**
  (16 runs given up after 9 s, 32 ended as the pad was used) - the skill chat counted 12 taken of 144 on offer before; rescues
  40 (banquet 12, observatory 8, wardrobe 8, grand stair 7, king's study 3, garden 2) against r24-mr39's 53 on the same seed
  without pads. The pads cost no clearing, so **round 26: pads on by default** (`-botNoPads`: as before). r25-mr44 had already
  started without them; r25-mr45 and the skill chat's sk-mr43/44 run with them (r25-mr45 is now read against r25-mr43).
  gametest_report now prints crown wins by side on the match-ends line, for the side-bias check.

- 2026-12-20 16:45 KST (cloud) - Round 26b, from r25-mr43's banquet (12 rescues): (1) a bot waiting for a rope at the
  loft's rim logged way_rope what=early ten times a second before its fall_loop rescue - when the rope step let a frame go
  (the feet off the ground a moment), the plan started the same link again, a new leap each frame, so the turn's queue and
  its 24 / 60 s give-ups began anew every time. Now a link already under way is never started again over itself
  (WayPilot.Follow; `-botWayRestartLinks`: as before; bot_summary rope_early, link_restarts_held). (2) at (14, 9, 304) a
  bot climbed back (way_back how=climb) for a top 0.4 m off and 2.2 m up every 5 s for 20 s and was rescued: the third climb
  for the same top within 20 s now puts it out of reach for that bot - the next nearest or none (WayPilot.Back.cs;
  `-botWayBackClimbRetry`: as before). Queued r26-s61 (banquet sweep) and r26-mr46 (seed 49400 against r25-mr43's 40).

- 2026-12-20 16:55 KST (cloud) - r25-mr44 (seed 49400, the mind without its social hand, no pads), measured: 12 crowns, 40
  rescues (grand stair 10, wardrobe 10, banquet 6, observatory 6, garden 5, king's study 3). Seed 49400 now: mind 53
  (r24-mr39), mind with pads 40 (r25-mr43), mind without social 40 (r25-mr44), no mind 32 (r24-mr40). The banquet fell
  from 16 to 6 without the social hand, but the pads run, with the social hand on, also came to 40 - the spread between
  same-seed runs (about 10) is as big as the gap, so the social hand is not shown to be the mind's cost. It stays on (the
  people tables need more knock-downs, not fewer); round 26b's rope fix goes at the banquet's own rim loop instead.

- 2026-12-20 17:15 KST (cloud) - r25-mr45 (seed 49400, social x2.4), measured - it ran on 799c7cce, so with pads by default
  and round 26b too: 12 crowns, 31 rescues (grand stair 8, observatory 6, wardrobe 6, banquet 4, laundry 4, garden 3)
  against r25-mr43's 40 (banquet 12). Shoves a bot-minute rose only a fifth (careful .42 -> .51, rusher .49 -> .54,
  troublemaker .65 -> .81) for 1.5 times the odds: the gates (calm floor, open line, the target's state) hold the count, not
  the chance. Falls after a foe stay about a dozen in 12 matches. r26-mr46 (round 26 defaults, x1.6, same seed) separates
  the two: the banquet's drop with 26b in both, the social scale alone between them.

- 2026-12-20 19:35 KST (cloud) - sk-mr43 (the skill chat's, 5 a side, seed 49700, round 26 defaults), measured: 12 crowns,
  crown wins white 6, black 6 (the first count since the turning order: no side bias left in this batch), 28 rescues,
  match time median 569 s. It took 137 min of wall time (batches 5106 s and 3117 s against the usual 700 - 900 s) with no
  slow section in the game's own clock: the PC was slow, not the bot code (it compiled and every match ended).

- 2026-12-20 20:00 KST (cloud) - sk-mr44 (5 a side, seed 49800), measured: 26 min wall again (the PC back to speed), 25
  rescues, 36 promotions from 48 pad runs. The new social-gate lines: of 144988 social thinks, 23 % stopped on the pawn's
  state (in the air, diving, grabbing), 39 % on a way that was not calm, 28 % with nobody fit near, 4 % on the cool-down,
  1027 acts. Not calm, by why: off the map's nodes 30 %, a leap under way 31 %, the edge 18 %, a boarding 11 %, something
  coming 9 %. So more knock-downs will not come from the odds (r25-mr45): the levers are who counts as near and fit, and
  the off-map share (a bot whose node is unknown 30 % of its not-calm thinks is worth a look on its own).
  Crown wins by side in sk-mr44: white 9, black 3 - with sk-mr43's 6 / 6, 15 of 24 to white since the turning order
  (24 of 36 before). Too few matches to call the side bias gone; keep counting in every whole-match batch.

- 2026-12-20 20:15 KST (cloud) - The skill chat's side-bias question (above, 12-20 ~20:10). Looked through the bot code for
  anything ordered by team: the personas are mirrored by slot (the same skills and social kinds on both sides), the step
  order turns each frame (e34e5129), claims of ropes, robes and pads go to whoever steps first (so they turn too), and the
  lane offset is +-0.2 m. One thing was not mirrored: **the play types (the mind) were drawn by the bot's index**, so in a
  given match the two sides had different types (a side with two trolls against one with two safe players). Round 26c:
  drawn by slot, so both sides get the same types (`-botMindNoMirror`: as before). Nothing else in the bot code favours
  team 0; the game's own spawn spots and pad places are not ours to change. 15 : 9 after the fix (p about 0.3 for a fair
  coin) cannot tell yet: queued r26-mr47, 24 matches 5 a side on fresh seeds, for the side count alone.

- 2026-12-20 20:20 KST (cloud) - r26-s61 (banquet sweep, round 26b), measured: 12 bots, 75 % clean, 100 % through, 3
  fall_loop rescues (rope takes at the loft, (+-2, 23, 196 - 204)). way_rope what=early now comes once a take (the bots'
  last lines show one, 20 - 50 s before), not ten a second: the restart loop is gone. Two of the three still fell off the
  loft's rim after a knock (way_hit, revenge rolls) while queued for a rope - scuffles at the rim are the rest of it.

- 2026-12-20 20:35 KST (cloud) - r26-mr46 (seed 49400, round 26 defaults: pads, 26b, social x1.6), measured: 12 crowns,
  44 rescues (banquet 14, observatory 9, carriage yard 9, grand stair 7, garden 4), 34 promotions. Against r25-mr45 (the
  same code with social x2.4): 31 rescues, banquet 4. Shoves a bot-minute came out the same at x1.6 and x2.4 (troublemaker
  .86 / .81, careful .55 / .51): the scale does nothing past the gates, so it stays x1.6. Seed 49400 has now given 31, 40,
  40, 44 and 53 rescues over five runs of near the same code - the spread of one 12-match batch is +-10, so a single batch
  cannot rank changes that move a few rescues; the 26b loop fix stands on its own lines (r26-s61: early once a take).
  New spot: the carriage yard's gate at (-2 - 0, 8, 172), 9 no_progress rescues in what looks like one match - bots on the
  gate's rings ("성문 밀기", way_quiet leap_push with the full move asked), some grabbed there, way_cancel no_gate after
  40 s, back to it. Watch whether it comes again before touching the push.

- 2026-12-20 20:50 KST (cloud) - R27 trial, `-botSocialWide` (off by default): the target of a shove used to have to be
  calm (on open floor, 1 m from any edge, nothing coming) - that is why 28 % of social thinks found nobody fit near. With
  the flag a foe on its feet on this map's floor counts too when by an edge, waiting for a leap's moment, resting or about
  to board (not on a deck, holding, roped, in the air or off the map). Queued r27-mr48 (seed 49400), r27-mr49 / r27-mr50
  (seed 50000 with and without) - read the falls after a foe, shoves and rescues.

- 2026-12-20 21:35 KST (cloud) - r26-mr47 (24 matches 5 a side, seed 49900, round 26c: play types mirrored), measured:
  23 crowns and 1 timeout; **crown wins white 9, black 14**. Since the turning order, 5 a side: sk-mr43 6 / 6, sk-mr44
  9 / 3, r26-mr47 9 / 14 - white 24, black 23. No team-0 edge shows in 47 crowns (for the skill chat's question). 75
  promotions from 96 pad runs, 73 rescues (about 36 a 12 matches).

- 2026-12-21 02:30 KST (cloud) - r27-mr48 (seed 49400, `-botSocialWide`), measured: 122 min wall (batch 1 5459 s - the PC
  slow again; nothing came between 21:29 and 02:25). 12 crowns, white 7 / black 5. Falls within 6 s of a foe's knock-down
  25 of 908 falls (2.8 %) against 12 of 786 (r26-mr46) and 11 of 861 (r25-mr45) - doubled, still far from people's 23 %.
  Shoves a bot-minute up a quarter (troublemaker .92, careful .67); nobody fit near 24 % of thinks (28 % before). But 63
  rescues (banquet 16, observatory 13, wardrobe 11, carriage yard 11, grand stair 7, war room 5) - above every earlier run
  on this seed (31 - 53). The wider target costs clearing; r27-mr49 / mr50 (seed 50000 with and without) will say whether
  that holds on another seed before anything goes on by default.

- 2026-12-21 15:05 KST (cloud) - r27-mr49 (seed 50000, `-botSocialWide`) came at 02:57: 12 crowns (white 9 / black 3), 62
  rescues (banquet 18, wardrobe 16, garden 10), 20 falls of 743 within 6 s of a foe's knock-down. Nothing from the PC since
  (r27-mr50, the same seed without the flag, is next in the queue). The cloud loop stops polling until the PC runs again;
  the next session picks up at r27-mr50: compare it with r27-mr49 before `-botSocialWide` goes anywhere near default.

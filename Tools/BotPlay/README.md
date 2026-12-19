# Bot self-play (AI bot test, path B)

Bots play whole Pawn Rush matches against each other, offline, one match after another, and every match leaves a
JSONL log. A report script turns the logs into a Markdown summary. Stage 0 (2026-12-04): the bots only follow the
way on (no skills, no fighting, no mini-games: a team's mini-game counts as done a fixed time after it arrives).
Since 2026-12-05 the royal water garden has its own brain (SmartBot: one maneuver a beat, people's reactions and
mistakes, grabs, revenge, rescues) and a pilot mode that plays only the garden; sections 5 to 7 below are about it.

Code: `Assets/Scripts/BotPlay` (runtime, `ChessFight.BotPlay`), `Assets/Scripts/BotPlayEditor` (batch entries).
Nothing runs unless the command line has `-botMatch pawnrush`; a normal game start is unchanged.

Run these in a COPY of the project (never in an Editor someone has open).

## 1. In the Editor's Play Mode (no build; slower, good for a first look)

```
Unity.exe -batchmode -nographics -projectPath <copy> -executeMethod ChessFight.BotPlay.Editor.BotPlayBatch.Run ^
  -botMatch pawnrush -botMatches 1 -botSeed 1000 -botOut C:/cf-gfx/botplay/runs/editor -logFile C:/cf-gfx/botplay/logs/editor.log
```

## 2. The headless player (fast; several at once)

Build once (only the match scene goes in):

```
Unity.exe -batchmode -nographics -projectPath <copy> -executeMethod ChessFight.BotPlay.Editor.BotPlayBatch.BuildPlayer ^
  -botBuildOut C:/cf-gfx/botplay/build/ChessFightBots.exe -logFile C:/cf-gfx/botplay/logs/build.log
```

The player is built under its own product name (`ChessFighterBots`: its saved settings and data folder are apart
from the real game's) and without Unity's sound system, so it cannot make a sound (`-botBuildAudio` keeps the sound
system, for a build someone wants to hear with `-botSound`). Both project settings are put back when the build ends;
Unity still rewrites `ProjectSettings/AudioManager.asset` with fields of its own version, so put that file back from
git afterwards. The build writes `<exe>_Data/botplay_build.txt` (sound on or off, the product, the time, the main
commit of the copy) and the runner logs it at boot and in every `match_start`.

Run N copies, M matches each:

```
python Tools/BotPlay/run_bots.py --exe C:/cf-gfx/botplay/build/ChessFightBots.exe --out C:/cf-gfx/botplay/runs/night1 --instances 6 --matches 10
python Tools/BotPlay/botplay_report.py C:/cf-gfx/botplay/runs/night1/i0 C:/cf-gfx/botplay/runs/night1/i1 --out report.md
```

`run_bots.py` starts the players at below-normal priority (`--priority normal` to change), so the PC stays usable,
and writes `throughput.json` (matches an hour, speed of each player, peak memory). `speed_test.py` runs it for 1, 2,
4, 6 and 8 players and writes a table (`speed.md`).

To watch one match in a window: run the player without `-batchmode -nographics` and add `-botRealtime`, `-botOverlay`
(names, intents, follow keys) and `-logFile <file>`. A build without the sound system stays silent whatever the
arguments.

To prove a run sent no sound: `pwsh Tools/BotPlay/audio_peak.ps1 -Name ChessFightBots -Seconds 600 -Out peaks.json`,
started BEFORE the players. It polls the Windows audio sessions (the volume mixer's bars) of every process of that
name: exit code 0 = no audio session or every peak 0, 3 = some sound, 4 = no such process was seen.

## 3. Headless vs rendered

`-nographics` gives the player no graphics device. What differs from a game with a screen:

- The ballroom mini-game's mirror (`MiniGameMirrorProbe`) renders a cube map once, which crashes without a device:
  the runner removes it when headless (`headless_skip` in the log).
- Shaders report "not supported", so the effects that check this switch themselves off with a warning (the royal
  observatory's beam, flare, iris, meteor and petal effects), and the grand stair hall's carpet material logs an
  error (`계단 카펫 텍스처`, its main texture reads back empty). The obstacles themselves are separate components.

To check that the physics does not care, play the same seeds with a graphics device (`run_bots.py --graphics`, still
batch mode) and compare the first minutes:

```
python Tools/BotPlay/compare_runs.py --a C:/cf-gfx/botplay/runs/speed --b C:/cf-gfx/botplay/runs/rendered --until 300
```

A seed played several times on one side shows the run-to-run spread (PhysX is not bit-exact between runs).

## 4. What the report measures

- **Matches:** result (crown, timeout), winner, race length, simulated seconds per real second, errors.
- **Sections** (one row a section, all matches): a *pass* is one bot entering it. *Open* passes were still inside
  when the other team took the crown, so they are left out of *crossed %* (reached the next section; the last: the
  crown platform) and *clean %* (crossed with no rescue there); at a timeout a bot still inside counts as not
  crossed. *Stuck %* = passes with a stuck note. Stage 1 asks clean 90 % or more and stuck below 5 %.
- **Simulation speed by section:** how fast the batch ran while most bots were in a section (heavy sections show).
- **Trouble spots:** falls (where the bot last stood), downs, stuck notes and rescues on a 4 m grid. A body outside
  every beat volume (often the floor under a course) is named "(outside its beats)" after the bot's section.
- **Mini-game stand-ins** and **errors** (each kind once a match, with the first file).

`reports/` keeps stage 0's baseline (2026-12-04): `stage0_v0.md` (54 matches, 6 players x 9), `stage0_speed.md`
(1-8 players at once) and `stage0_headless_vs_rendered_300s.md` (6 seeds). Compare later builds with these.

## 5. The water garden pilot

```
python Tools/BotPlay/run_bots.py --exe <exe> --out C:/cf-gfx/botplay/runs/<name> --instances 4 --matches 2 --seed 1000 ^
  --extra "-botPilot garden -botPilotSeconds 420 -botHuman start"
python -X utf8 Tools/BotPlay/pilot_report.py C:/cf-gfx/botplay/runs/<name> --out report.md
python -X utf8 Tools/BotPlay/guard_rows.py C:/cf-gfx/botplay/runs/<name> --ref C:/cf-gfx/botplay/runs/<the batch before>
```

`-botPilot garden` plays only rounds that start with the royal water garden (others are passed over, so
`--instances 4 --matches 2 --seed 1000` plays seeds 1000 1002 2000 2001 3000 3001 4002 4004) and ends a match when
all twelve are past the garden. The mini-game stand-ins are off there, so the garden's easy way never opens.

- `pilot_report.py`: who got through and how fast (by skill), time and falls per beat, tries and failures per
  obstacle, waits, fights, the safety net, and tells.py's "robot tell" rows at the end.
- `tells.py`: the rows T1-T15 that tell a bot from a person (lateral spread, same-frame starts, standing swivels,
  dive-hop rates, gang-ups, headings; STAGE2B_SPEC.md 2.5), against a stored baseline (`tells_baseline.json`;
  `--add-to-baseline <name>` stores a run, `--ref <name>` picks the one to compare with).
  Since 12-14 T15 counts the keys motor's own stretches (and its share of the moving steps), and T10 judges hunters
  and jokers by dives a minute of travelling alone when the log has flag hops' `hop_no` counters (seconds by
  stage and cause for every frame a chain's dive did not go; the report prints them as a table).
- `guard_rows.py`: the rows every change has to keep (all twelve out, obstacle success, falls, stuck, the social
  table, exceptions, the garden's median time), with the limits derived from a reference batch.
- `boat_lanes_check.py <seeds>`: the boat lanes a round seed rolls (the game's RollBoatLanes, R1025: neighbouring
  lanes always opposite ways) and how often a hop between two lanes is open; the lanes it prints are the ones in the
  log's `race_start` line (`boat_lanes`: way, speed, offset a lane).

## 6. People-like movement (Stage 2b)

Each item is behind its own flag: `-botHuman start,look,gang,lane,idle,sync,hops,keys` (or `all`; default none).
A batch with one more flag is judged against the batch before it (guard_rows.py and its tell rows); a flag that
fails stays off. `-botMoveLog 10` adds an `mv` line ten times a second with every bot's place, headings and camera
(the keyboard-and-camera rows T14 and T15 read it).

## 7. What the bot checks against the game

- A skill key is a cast only once the game took it (`RagdollPawn.SkillUses` went up): `soc_skill` is logged then;
  a press the game did not take within 0.5 s is a `soc_skill_refused` line. A headbutt is pressed only at a target
  the game would take (not guarded after a respawn or a get-up, in sight).
- `skill_hit` lines are the game's own (`RagdollPawn.SkillHitTaken`): who hit whom with what and what it did.
- After a respawn and after a rescue the runner calls `RagdollPawn.RespawnGuard()`, as the match host does (R1034).

## Settings (command line)

| setting | default | meaning |
|---|---|---|
| `-botMatch pawnrush` | off | turns the runner on |
| `-botMatches` | 1 | matches, then the program ends |
| `-botSeed` | 1000 | first round seed; match i uses seed + i (the seed picks the sections) |
| `-botTeamSize` | 6 | pawns a team |
| `-botOut` | persistentDataPath/BotPlay | log folder |
| `-botFrame` | 30 | game frames a simulated second; the run goes as fast as the PC can |
| `-botRealtime` | off | real time (for watching) |
| `-botSound` | off | keep the game's sound (muted by default: several players at once are loud) |
| `-botMiniGameSeconds` | 60 | stage 0 stand-in for the mini-games |
| `-botMaxMatchSeconds` | 1500 | a longer match ends as "timeout" |
| `-botStuckSeconds` / `-botRescueSeconds` | 20 / 60 | no progress: a "stuck" note / moved to the next checkpoint ("rescue") |
| `-botSampleSeconds` | 1 | every bot's position this often |
| `-botTag` | | a label in every log (the build or change under test) |
| `-botBrain smart\|route` | smart | smart: SmartBot in the water garden (the route bot elsewhere); route: stage 0's route bot everywhere |
| `-botPilot garden` | off | the water garden pilot (section 5) |
| `-botPilotSeconds` | 600 | a pilot match's time limit (simulated) |
| `-botPersonas` | mixed | each team: one novice, three average, two good; or novice / average / good for everyone |
| `-botMemory <folder>` | off | keep each bot's obstacle memory there between runs |
| `-botHuman <list>` | none | the Stage 2b items to switch on (section 6) |
| `-botMoveLog <Hz>` | 0 | an `mv` line this often |
| `-botOverlay` | off | in a window: labels and keys (Tab / 1-6 / Shift+1-6 follow, [ ] speed, P pause, V labels) |
| `-botShots <folder>` / `-botShotEvery` | off / 8 | with the overlay: save the screen every so many seconds |

## The log (one JSON object a line, `pr_<seed>_<time>.jsonl`)

`match_start` (seed, sections), `section_info`, `finish_info`, `race_start`, `section` (a bot entered a section),
`checkpoint`, `fall` (cause: kill, drop, water, enemy_zone, below_world, not_finite, flung; section and beat where
it died or, below every beat, where it last stood (`place`: here / last_stood); `pos` where it died, `from` where it
last stood),
`respawn`, `down` (knocked over), `stuck`, `rescue`, `minigame_arrive`, `minigame_standin`, `promotion`, `pos`
(every bot's position, section, state), `error` (each new error or exception once; `"when": "setup"` for those
raised while the round was being built, written right after `match_start`), `bot_summary`, `match_end` (reason,
winner, race clock, speed, errors counted). `matches.jsonl` in the same folder has one line a match.
## 6. A person among the bots, and the play record (2026-12-14)

`-botSeat W1` gives that seat to the keyboard and mouse (the game's own keys, orbit camera, stamina bar; real time; no
rescue teleport); the other seats are bots that see it as a player. `-botRecord <Hz>` (20 by default with a seat)
writes a `rec` line with every pawn's motion, input and state and the garden's obstacles into the match log; the
format is `RigWork/ai-bot-test/human_ref/RECORD_FORMAT.md`. `-botSeatScript route` drives the seat from a script
through the same input path (headless checks). The reader:

    python -X utf8 Tools/BotPlay/record_report.py C:/cf-gfx/botplay/runs/<name> --section "왕실 수로" ^
        --history "%USERPROFILE%/AppData/LocalLow/DefaultCompany/ChessFighter/PawnRush/sections_*.csv"

prints samples, seconds, presses a minute by button, and time and falls by beat for the people and the bots, beside
the game's own per-beat logs.

## 8. Bots fitted to people's logs (2026-12-14, human_ref/PEOPLE_FIT_SPEC.md)

- `-botPeople new|practised|mixed` with `-botPeopleFile people_fit.txt`: the execution numbers (timing noise, fumble,
  aim noise, margin, patience, reaction, lookahead, height margin, the boat plan's depth) run from a NEW value to a
  PRACTISED one by the bot's tries of each kind of obstacle (BotPeople.cs, SmartBot.People.cs); Caution adds nothing,
  and the boat plan's slack has no floor (a NEW bot jumps at a window that only just looks open). Without
  `-botMemory` every match starts from fresh memories. Absent: today's play (replay check).
- `-botPilotRelief <s>`: the garden pilot gives the section's relief (the game's SectionRelief) that long after the go;
  logged as `pilot_relief`. People's evening: 175 s.
- Lines: `people_info` (every number in force), `people_skill` (a bot's experience and numbers on entering a kind).
- In `run_bots.py --extra` give paths with forward slashes.

## 9. Bots that move the way JY's play record shows (2026-12-14, human_ref/MOVE_FIT_SPEC.md)

- `-botGait` with `-botGaitFile gait_fit.txt` (BotGait.cs, SmartBot.Gait.cs). Absent: today's play (replay check).
  - A: every bot holds the sprint key on plain travel (the canal's walk included) while its stamina is above
    `sprint_floor`.
  - B: a practised bot (`-botPeople practised`; under `mixed` by its start) travels by diving on the plain stages,
    about three in five a jump and a dive in the air, the gap from one to the next at least `gap_min`, with DiveHop's
    tests of floor, opponents, hazards and the stage's ground rules (a slide in the lock or on the dyke ends short of
    the next gate's or arm's waiting line). Each logs `bot_dive` with `why` travel, so `gait.py` counts it.
  - C: the canal's geyser test takes the people-fit's margin (kind geyser) plus `geyser_shift` as time.
- Every number is in the file; `dive = 0`, `sprint = 0` and `geyser_margin = 0` switch a part off.
- Lines: `gait_info` (every number in force); `smart_summary` gains `gait_dives`, `gait_air` and `gait_no`
  (by stage, why a due travel dive did not go: `workflow_2b/check_1214/gait_no.py`).
- Round 2 (2026-12-15, spec section 6): no part-A sprint on the drums and boats, on their run-ups, near a gate's or an
  arm's waiting line, or from the lock's last gate to the arms for a bot that does not cross by a dive (sprinting
  there moved NEW bots' arrival in the arms' cycle); a travel dive also when exhausted (`dive_exhausted`); with
  `cross = 1` a practised bot crosses an arm's window or a gate's opening by a dive when the dive's measured carry fits
  it (`carry.*`), logged as `bot_go` with `how` dive and `bot_dive` with `cross`; a window that no longer fits at
  the dive point gives `bot_back` with `why` dive_window.
- Round 3 (2026-12-15, spec section 7; every number off by default):
  - The drum queue: `drum_meter` holds a bot `drum_hold` m behind its ready spot while that many others stand near it
    (wait key `drum_meter`); `drum_space` is the go spacing on the west landing in seconds, kept with a queue behind;
    `drum_abort` sends a timed-out run-up that is short back (`bot_back` why short_runup); `west_landing_water` 9: no
    travel dive on the west landing or onto it.
  - Beat 2 (`b2_lines`): JY's entry past geyser 0 and the corner round geyser 5's west side, with the slide-end checks
    there; `sprint_back_canal`: a NEW bot's canal walk sprints at the pool's rate.
  - Crossings from a jump (`cross_jump`, practised): the run speed per stage, the jump `cross_air_delay` s before the
    dive point, the lock's dive just past the gate (`cross_at.lock` < 0, held past the plane by `cross_hold_past`),
    crossing bots waiting `cross_wait.*` m back; `cross_hold` lets a crossing that is early stop a moment instead of
    giving up (`bot_back` dive_window carries `held`).
  - `tap_up`: the share of gait dives after which the bot taps to get up (JY about .05).
  - Measuring: under the switch `bot_tackle` is credited only when the victim was not in its own dive, and a travel
    dive that knocks over someone who was up logs `gait_tackle`.
  - Two fitted files: `gait_fit.txt` (practised) and `gait_fit_new.txt` (newcomer bots: the drum spacing on).
- Round 4 (2026-12-15, spec section 8; every number off by default, both fitted files carry them):
  - `drum_queue`: held bots stand `drum_hold` m behind the drum's ready spot, outside the counting circle, side by side
    `drum_slot` m apart away from the ramp's top; they go nearest first, one each `drum_release_gap` s, once fewer than
    `drum_meter` others are near the ready spot; within .6 m of its place a held bot stands still. `gait_drum_go`
    logs each release.
  - `cross_clean`: no travel dive inside a committed crossing; a lock crossing past the gate's plane ends without a
    give-up (`gait_cross_end` past_plane; a pending one dropped logs `dropped`). `cross_dyke_zmin`: no dyke crossing
    committed from the lock-exit corner (its slide stops on the corner inside arm 0's band).
  - `dive_game_cd`: the bot keeps the game's own dive cooldown after a get-up; a press that starts no dive logs
    `gait_dive_miss`. A crossing's hold logs `gait_hold`.
  - The round-3 credit rule (`tackle_credit`, on) now gates only the `bot_tackle` line, not the tackle's effects.
  - `soc_free`: the gait's dive rhythm leaves the social layer's aimed dives alone, and no travel dive cuts into a
    social act. `dive_mate_clear`: no travel dive with a teammate in its path.
  - `gait_fit_new.txt` keeps the queue on. (Round 4 shipped `gait_fit.txt` with the queue off but `drum_meter` 2, which
    still held every waiting bot at one point - fixed in the fix round below.)
- Round 4 fixes (2026-12-16, spec section 9 A; every number keeps round 4's play by default):
  - `dive_skill`: no gait dive press during the bot's own skill (the 첫 두걸음 dash cleared the press: gait_dive_miss).
  - `cross_tin` 2: the lock crossing's entry time takes the lead only while the pawn is short of the zone.
    `cross_hold_lock` 0: the crossing hold never at the lock.
  - `dyke_wall`: a bot behind the dyke's north wall walks round its west end; a committed arm run with under .5 m
    of progress in 3 s gives up (`gait_arm_stuck`).
  - `drum_fix`: a held bot that goes down leaves the drum queue; a held bot dives at no one.
  - `hunt_close`: a hunt's close shove from .4 m. `cross_dyke_arm0`: the corner gate for arm 0 only.
  - `soc_free` 2: a travel dive is blocked inside a social act only while its target is within 3.1 m.
  - `revenge_keep` and `cross_dyke_slide` (an arm-0 slide-end test) are built but off: neither helped (spec section 9).
  - `gait_fit.txt`: `drum_meter` 0 (no drum hold for practised bots; JY's west-landing visit is 2.0 s), `soc_free` 2,
    `before_social` 0, all fixes on. `gait_fit_new.txt`: the queue, `soc_free` 2, all fixes on.
- Step 4, tackling (2026-12-16, spec section 9 B; build_gait17): `tackle` 1 lets a practised bot dive at an
  opponent who runs into its path (plain stages, not the drums or boats), with `p0 + p1 x Aggression`, a reroll per
  victim, the slide, hazard and teammate tests before the roll, `tackle_water` (no tackle at a victim within that
  many m of water) and `tackle_first` (the test runs before the social acts, not only in GaitDive). smart_summary's
  `gait_tackle_no` counts why a chance went without a dive. `gait_fit.txt` = arm T4 (p0 .7, p1 .3, range 3.2,
  vmin .2, cone 75, reroll .7, water 1.5); `gait_fit_new.txt` has no tackling. The bands were not met (spec
  section 9 B; the slide hazard test and busy states refuse most chances).
- Section 10, take the brakes off (2026-12-16, spec section 10; build_gait18-21; every number off by default):
  `cross_nodash`, `cross_giveup_run` (a give-up clears the gate's swing; no next-gate commit while a crossing is
  pending or in another gate's swing), `dyke_wall` 2 (out of the pillar 2-3 pocket after 2 s), `drum_held_nosocial`,
  `gap_up`, `landings`, `travel_rhythm`, the GaitTackle rewrite (`tackle_rhythm`, `tackle_air`, `tackle_stop`,
  `tackle_wait`, `tackle_pile`, `tackle_gate_m`, `tackle_bar_clear`), `revenge_keep` with Max, `revenge_log`
  (soc_revenge_lost lines), `grudge_aim` (a due travel dive aimed at the grudge's target), and build 21's gate fixes:
  `gate_safe_dive` (on the lock no dive but the crossing dive starts or ends within that many m of a gate's plane unless
  the gate stays up `gate_safe_s`), `cross_block` (a pending crossing or go starts nothing else) and `cross_close_m`
  (a lock crossing dive is committed only from close in). `gait_fit.txt` = arm Q9 (runs r6_q9 and r6_q9s on
  build_gait21, 32 matches): 3 gate hits (off 6), revenge 1.01 / 1.28 of switch-off a garden second, arm-0 waits
  6.7 / 7.0 s, plain dives 15.7 a minute (round 5's P2 14.25), up-gap 1.14 / 1.24 s; every guard kept. Missed: plain
  dives 18, up-gap 1.0, the tackle bands. `gait_fit_new.txt` = arm N (round 5's N1 + steps 6 and 7).
- Section 11, a repair round (2026-12-16, spec section 11; build_gait22-23; every number off by default): `fix_pile`
  (the pile test counts knock-downs only), `gate_pre` (1: the gate test before anything is booked in every press path;
  2: also no aimed dive while its hands hold on or its skill runs), `grudge_filter` (a grudge dive takes the tackle's
  victim tests), `tackle_fallback`, `revenge_newest`, `cross_next_check`, `giveup_side`, `victim_cross` (no aimed dive
  at a bot in a crossing or by a gate), `pile_any`, the cross_block line once a spell (gait_cross_block) and counters
  gait_grudge_holds / gait_cross_blocks; tried and left out of the files: `gate_safe_time` / `gate_away` (step 2),
  `getup_wait` (step 3, JY's get-up-to-press times: up-gap 1.15 -> 1.6 s), `ready_nodive` / `west_ready_m` (step 4).
  `gait_fit.txt` = arm F2 (runs r7_f2, r7_f2s; 32 matches): gate hits 0 (Q9 3), dive lines with no dive .28 a match
  (Q9 7.0; off 3.6), up-gap 1.05 s, plain dives 15.0 a minute (Q9 15.7), revenge .73 of off pooled, pile-ons 5.4
  (P2 4.19: missed), Lock dives 7.3 a minute (Q9 9.9: fewer). `gait_fit_new.txt` = arm N2 (NEW beat 6 +6.0 s
  against off, N +8.4).
- Not in it: crossing the drums and the boats by a dive; tackles as often as a person's.

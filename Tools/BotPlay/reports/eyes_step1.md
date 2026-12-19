# Eyes step 1 - state at the forced stop (2026-12-17 07:45)

> **Correction, 2026-12-17 14:10:** "crossed 48/48" for eyes2_smoke counts bots the runner moved past the boats after 8 falls. By themselves only 4 of 48 crossed. build_eyes3 was run since: 5 of 48. See `approach_check_1217.md`.

Spec: `Tools/BotPlay/EYES_SPEC.md`. Status: **built, partly measured, not done.** No step-1 done condition is met yet.
Nothing here is "verified". Only headless smoke runs were measured.

## 1. What is built (bot files only)

New files:
- `Assets/Scripts/BotPlay/BotEyes.cs`: the index of movers and their poses.
  - Exact movers: Obstacle (protected Evaluate, an open delegate checked against Invoke, `t + phase`) and ObstacleMotion (private Evaluate).
  - Watched movers: other bodies, kept as a 45 s record with period finding and extrapolation.
  - Quiet bodies are scanned and promoted when they move.
  - Verify every 0.5 s. A pose off by 0.15 m or 8 deg marks the mover untrusted for 3 s. Logs `eyes_mismatch` and `eyes_verify`.
  - Prepare and Tick are wrapped in try/catch and log `eyes_error`.
  - Shapes: box, sphere, capsule and, since eyes2, **cylinder**, for meshes named "*cylinder*" with round extents.
  - Hazards: the bounds of WaterZone and KillVolume.
  - `eyes_index` and `eyes_end`.
- `Assets/Scripts/BotPlay/BotEyes.Query.cs`: the queries.
  - Near, Overlap (a capsule against the shapes at time t), FloorAt (static ray plus mover tops) and StaticFloor (cached 0.2 m cells; skips solids overhead, NaN over water).
  - InZone, Carry, Hazard and IsMover.
  - Geometry: segment to box, cylinder and capsule.
- `Assets/Scripts/BotPlay/EyesPilot.cs`: the planner. It replans every 0.1 s over 14 m or the person's lookahead, in 0.05 s steps.
  - Go now; Approach (1 m short of a gap, 0.5 m short of other dangers); Wait with delays 0-6 s; Retreat; **Hold** (eyes3); Stuck, which hands over to the route bot.
  - Leaps over gaps (a jump, or a jump and a dive); jumps up rises over 0.35 m; hops low sweepers; a reflex hop.
  - Ground velocity is carried into the flight. In-air speed model and landing rule: see eyes3 below.
  - Person layer: reaction, timing noise and margin, from people_fit Generic or the persona.
  - Lines: `eyes_plan`, `eyes_jump`, `eyes_dive`, `eyes_edge`, `eyes_stuck`, `eyes_land` (eyes3), `eyes_summary`.
- `Assets/Scripts/BotPlay/SmartBot.Eyes.cs`: EyesStep. It handles down and held states, garden bookkeeping (`garden_done`, `bot_stage`), the struggle, and falls back to the route bot on exceptions.
- `Tools/BotPlay/eyes_report.py`: the per-run report.
  - Crossing, time, falls by beat and cause, stuck, rescues, eyes line counts.
  - The verification table, eyes_index, and the landed or fell rate of own jumps.
- The .meta files for the four new .cs files.

Edited:
- `BotPlayConfig.cs`: `-botEyes`, and `-botPilot <key>` for any section.
- `BotWorld.cs`: the `Eyes` field.
- `BotPeople.cs`: `Generic()`.
- `SmartBot.cs`: hands the step to EyesStep when eyes are on; resets the pilot on fall and respawn.
- `PawnRushBotRunner.cs`: the section pilot.
  - Seed skip of at most 400. Start at the section's first checkpoint (`PilotSpot`), else at its route start.
  - `pilot_done` or `pilot_timeout`. No mini-game stand-ins. Crown authority is off.
  - Rescue is limited to the pilot section. The `pilot_info` and `eyes_info` lines.
  - Eyes are made at race start and ticked every frame. The eyes routes come from Navigate.

All edits are guarded: with no -botEyes and no section key, the code paths are the old ones. **T0 is still unmeasured.**
The last compile, `botplay_compile_main.py bot`, printed ALL OK (28 sources, 0 warnings).

## 2. Builds in C:/cf-gfx/botplay

- `build_eyes1`: deleted, superseded.
- `build_eyes2`: smoke-tested (below). It is **superseded; delete it** once nothing runs from it.
- `build_eyes3`: built at 07:42 from the current tree files (main e3d05c93; proj_mirror go clean). **Not run yet.**

## 3. Measurements so far (garden, headless)

Flags for all garden eyes runs:

    -botPilot garden -botPilotSeconds 240|300 -botHuman start -botPeople practised -botPeopleFile <tree>/Tools/BotPlay/people_fit.txt -botGait -botGaitFile <tree>/Tools/BotPlay/gait_fit.txt -botEyes

| run | build | matches | ended | crossed | time med s | time p90 s | falls/bot | boats | drums | stuck | rescues |
|---|---|---|---|---|---|---|---|---|---|---|---|
| r7_f2 (garden brain, reference) | gait23 | 16 | pilot_done 16 | 192/192 | 111.3 | 133.9 | 0.69 | 0.33 | 0.30 | 1 | 0 |
| eyes1_smoke | eyes1 | 1 | pilot_timeout 240 s | 6/12 | - | - | 25.3 | 9.4 | 15.8 | - | - |
| eyes2_smoke | eyes2 | 4 (seeds 1000-4000) | pilot_done 4 | 48/48 | 160.8 | 209.6 | 12.02 | 11.75 | 0.27 | 67 | 44 |

**Exact predictions** (T1 garden part):
- eyes2: 23,846 checks, **0 misses**. By type: GardenBoat 11,075; ObstacleMotion.Translate 7,482; RobotSweep 2,865; Gate 1,322; Rotate 1,102.
- eyes1: 7,257 checks, 0 misses.
- No eyes_mismatch and no eyes_error lines. The 3 "error" lines are the game's own HallCarpet.png texture warning at setup.

**eyes_index** (eyes2, seed 1000):
- garden: exact_obstacle 10, exact_motion 16.
- drawbridge: quiet only.
- grand stair hall: exact_motion 8, plus 2 quiet PendulumSwing, which are promoted to watched when they move.
- ballroom: quiet only.
- observatory: exact_obstacle 19 (StarPetal 10, IrisLeaf 8, RollingPlanet 1) and exact_motion 10.
- throne stair: no movers.

**T0, T2, T3 and T4 did not run.** T1 has only the garden data above. War room, observatory and throne pilots did not run.

## 4. Evaluate audit (Obstacle subclasses)

- Kept watched, because Evaluate is not pure: RoamingCarriage and TimedGate.
- Pure until the section's easy way or relief opens: BanquetWaiter, ClocheLift, WaltzCouple, GardenBoat (Moor), HoistPallet, the waterwheels. Relief does not open in pilots.
- Possible game bug, not touched: BanquetPlate keeps rocking after Relieve.
- SpinningBar (RagdollLab) is a MonoBehaviour, not an Obstacle. It is watched in step 1; making it exact is a step-2 item.

## 5. What was found and fixed

eyes1 to eyes2:
- Cylinders were seen as their bounds box, so the drums' corners hid the 1.2 m water gaps. The cylinder shape fixed this: drum falls went from 15.8 to 0.27 per bot.
- Rises from 0.35 to 0.77 m were walked as steps. They are now planned jumps; a static lip is left to the ledge jump.
- Jumps off boats now carry the boat's velocity.
- A ride into water or a kill volume fails the plan (Hazard).
- A landing needs floor 0.15 m behind it.
- The ledge probe ignores movers.

eyes2 boats: 11.75 falls per bot (564 falls in 48 crossings). Causes found:
1. Leaps taken slower than planned. A Go adopted while the bot stood at its approach spot made it jump at once. Example: bot W2, seed 1000, t 74.5; the plan gap was 2.42 m, the real jump 1.4 m.
2. About 77 falls with no jump: bots crowding the quay edge pushed each other into the water.
3. Stuck handed over to the route bot, which walks off a boat.
4. Committed goes kept running at a gap they could not jump.
5. Retreat walked from a boat toward the quay, over water.
6. Edge jumps used a crude floor-in-reach check.

Fixes in **build_eyes3 (not measured)**:
- Each plan stores its take-off speed (FirstV). A planned leap fires only within 0.35 m/s of that speed. At an edge it is a real flight simulation from the current speed (EdgeLeap, landing safe for 1 s), else a stop.
- New Hold kind: stand and keep looking for up to 20 s, then Stuck for 5 s.
- Retreat only from the course's floor, along floor.
- A commit is kept only for mover-timing failures.
- Approach stops 1 m short of a gap.
- Sim acceleration lowered from 22 to 18, matching the recorded hips (3.2 m/s at 0.2 s in r7_f2).
- In-air speed drifts toward the sprint at 3 m/s² up and 1.5 m/s² down.
- The reflex hop uses the plain radius.
- New `eyes_land` line, and eyes_report shows landed or fell per jump kind.

## 6. Deviations from the spec (conservative choices)

- Eyes are made at race start, so watched movers have no pre-race record.
- SpinningBar is watched, not exact.
- The capsule is 1.8 m tall, with a 0.15 m lift.
- Hops have no timing noise.
- The watched record holds 45 s.
- A cylinder shape was added beyond the spec's box, sphere, capsule and mesh-bounds list.
- Hold was added before Stuck.
- Approach stops 1 m short of a gap.
- The T0 plan reuses r7_f2 as the reference, not a rerun of build_gait23.

## 7. Next steps (in this order)

1. Smoke build_eyes3 on the garden with the same flags (4 instances, 1 match each, seed 1000, 300 s), adding `-botRecord 20`.
   - Check boat falls per bot, `own jumps landed/fell`, and the "eyes_stuck then" counts.
   - Iterate until boat falls are well below eyes2's. A route-brain garden run (arm C) shows the bar.
   - Then delete build_eyes2, keeping one eyes build.
2. T0: the final eyes build **without** -botEyes against build_gait23, with r7_f2's flags:

       -botPilot garden -botPilotSeconds 420 -botHuman start -botPeople practised -botPeopleFile <people_fit> -botRecord 20 -botGait -botGaitFile <gait_fit>

   - Run `--instances 4 --matches 1 --seed 1000` on both builds.
   - Compare with `workflow_2b/check_1215/verify_r3/steps12/firstdiff.py` and the eyes_report rows. Same-build PhysX replays agree for about 100 s, so judge against that.
3. T1: -botEyes pilots of 2 matches × 4 instances with `-botPilot Observatory`, `WarRoom` and `Throne`. Report the eyes_verify table and mismatches by type.
4. T2 on the garden, at most 4 instances, seed sets 1000/5000/9000/13000, joined with join_runs.py:
   - A: the garden brain (r7_f2/r7_f2s, or a rerun);
   - B: A plus -botEyes;
   - C: `-botBrain route`.
5. T3 war room (`-botPilot WarRoom`) and T4 throne stair (`-botPilot Throne`): eyes against route, 2 matches × 4 instances. Note what happens at the push gate.
6. Fill sections 3 and 4 of this report, then the step-2 list:
   - per-map hints (the push-gate hold, the boats' ride-and-wait);
   - habit re-keying;
   - SpinningBar exact;
   - mesh hulls;
   - a pre-race eyes record;
   - spreading wait spots so bots do not crowd one edge.

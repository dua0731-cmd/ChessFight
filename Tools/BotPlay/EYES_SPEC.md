# Eyes, step 1: a general perception and decision layer for every race section

Status: approved by JY on 2026-12-17 ("네, 시작해") after the feasibility check in reports/eyes_feasibility.md.
Step 1 is the core only, about 3 days. Per-map hints, grabs, hidden answers and mini-games are step 2 or later.

## Goal

A bot crosses any race section by itself. It sees the moving things near its route, predicts them, and chooses
wait / go / jump / dive. It reacts with a person's reaction time, timing noise and margin. There is no per-map code in
step 1, apart from the section pilot (test harness).

The benchmark is the water garden. There the eyes bot runs against the hand-built garden brain (the best we have) and
against the route bot (stage 0). The first new map is the war room (국왕 작전실, slot 4). The throne stair (final) is a
sanity run.

## Facts this design rests on (checked in the code)

- `ObstacleClock.Now` (Assets/Scripts/Gameplay/Obstacles/ObstacleClock.cs) is the one clock every obstacle reads
  (154 scripts).
- Base class `Obstacle` (Assets/Scripts/Gameplay/Obstacles/Obstacle.cs) carries THE RULE: "a pose is a pure function
  of ObstacleClock time".
  - Each subclass writes only `protected abstract void Evaluate(double time, out Vector3 position, out Quaternion
    rotation)`. The time passed is the clock plus the protected `phase` (see `Awake`/`Step`; confirm in the file).
  - `JumpsBetween(from, to)` marks cuts. 32 files subclass it.
  - Reflection on `Evaluate` + `phase` therefore gives the exact future pose of every Obstacle subclass, with one
    code path.
- `ObstacleMotion` (ImportedObstacles) has a private Evaluate. `GardenModel.Mover.At(time)` already reproduces it from
  public fields plus the private `origin`/`rotation` read by reflection. Reuse it.
- Some movers are neither: custom drivers (for example `LibraryShuttleDriver`), spawners (`RollingSpawner`,
  `ChandelierRain`, `MeteorShower`) and character-reactive parts. These need the watched fallback below.
- The runner already gives the route (`Route(si, team)` = the section's `ProgressPath.World(team)`, else entry to
  exit), the bot's distance along it, respawn and fall events, and `Driver.Teleport`.
- `RouteBot` (steer at a carrot on the route, sprint by stamina, jump at block / gap / ledge / climb) is the baseline
  the eyes pilot extends.

## Flags

- `-botEyes`: smart bots use the eyes pilot on every race section, the garden included, instead of the garden brain
  and RouteBot. Mini-game stations stay as they are (stand-ins).
  - Without the flag, nothing may change: the same decisions and the same random draws. Guard T0 checks this.
- `-botPilot <key>`: `garden` keeps today's meaning. Any other key is a case-insensitive substring of a section's id or
  display name (for example `WarRoom`, `Observatory`, `ThroneStair`).
  - Seeds are skipped until the round contains that section, as the garden pilot does (at most 400).
  - When the bots are spawned, each one is teleported to the target section's start: its first checkpoint spot for
    the bot's team, else the route's first point. Its respawn is set there.
  - The pilot ends with `pilot_done` when every bot is past the section (MaxSection > index), and with
    `pilot_timeout` at `-botPilotSeconds`.
  - Mini-game stand-ins are not needed in a section pilot.

## Perception: `BotEyes` (one per world, shared by all bots)

1. **Index.** Index the movers of a section when a bot first enters it (or all sections once the round is built):
   - **Exact, Obstacle.** Every `Obstacle` component. Pose(t) = Evaluate(t + phase), through reflection; cache the
     MethodInfo, or an open delegate if that works in the player.
   - **Exact, ObstacleMotion.** Every `ObstacleMotion`, through `GardenModel.Mover.At`.
   - **Watched.** Any other non-pawn Rigidbody (kinematic or dynamic) with non-trigger colliders under the section
     that moves, and any moving transform with colliders. Rescan about once a second for new bodies (spawned rolls,
     meteors, falling pieces).
   - **Shapes.** Each mover's non-trigger colliders, stored in the mover root's local space: box, sphere and capsule
     exact; a mesh as its local bounds box. Pawns are never movers.
   - Log `eyes_index` per section: counts by kind and by component type.
2. **Prediction.**
   - Exact movers: a pure function, cached per mover at quantized absolute times (0.05 s, bounded cache).
   - Watched movers: a 20 Hz pose ring buffer (about 30 s).
     - Periodic replay when a period P in [0.4, 20] s explains the buffer (mean error < 0.05 m over at least 2
       periods).
     - Otherwise velocity extrapolation up to 0.6 s, with an uncertainty radius that grows with the look-ahead.
     - Dynamic bodies: ballistic extrapolation.
3. **Predict and verify.**
   - About every 0.5 s, for movers near any bot, compare the pose predicted for "now" with the real transform.
   - Over 0.15 m or 8 degrees: the mover is untrusted for 3 s and the watched fallback is used.
   - Log `eyes_mismatch` (type, error) at most once per mover per 10 s.
   - This also catches the easy way (relief) changing a motion at runtime. On a mismatch, clear that mover's cache.
4. **Queries.**
   - `Overlap(feet, t, radius, height, margin)` returns the first mover whose shapes meet the bot's capsule at time
     t, with that shape's top height (so low sweepers can be hopped).
   - `FloorAt(p, t)` returns the highest floor under p within 3.5 m at time t, and whether it is a mover top.
     - Static floor: a raycast that skips pawns, triggers and every indexed mover collider.
     - Moving floor: the top faces of mover shapes at time t.
     - Water (`WaterZone`) and kill volumes count as no floor.
   - Keep the cost low:
     - Movers within about 20 m only.
     - Decisions at 10 Hz per bot.
     - Steering every physics step reuses the last plan.

## Decision: `EyesPilot` (one per bot)

- **Every physics step.** Steer as RouteBot does: carrot 2.5-4 m along the route, small wobble, sprint by stamina.
  Then apply the current plan (go / wait / retreat / jump at / dive at).
- **Every 0.1 s, replan:**
  1. Take the route polyline ahead, up to about 14 m or 4 s at sprint speed.
  2. For start delays d = 0, 0.2, ... 6 s, simulate walking it at the expected speed in 0.1 s samples:
     - At each sample, check `Overlap` (radius 0.35 + margin, height 1.8) and `FloorAt`.
     - Stop at the first safe stop past the danger: no predicted overlap for 1.5 s, floor under it, at least 1 m
       past the last conflict. Or stop at the end of the probe.
     - **A gap of length L:**
       - L within the jump reach at that speed: jump at the edge, with floor at the landing point at landing time.
       - L within jump plus dive reach: also dive at the apex. Take the reach from the game (for example
         `RoyalVaultRules.JumpReach` / `JumpDiveReach` if public) or from the pawn's jump physics. Record the
         numbers used.
       - A moving floor that will be there counts as floor, so boarding a ride falls out of the same simulation.
     - **A sweeper overlap with a low shape top** (below the hop clearance; measure it): a hop timed about
       0.15-0.25 s before contact.
  3. Pick the smallest feasible d.
     - d = 0: go.
     - d > 0: wait where it stands, if that spot stays safe until the go time plus 0.5 s.
     - Otherwise retreat to the nearest safe point behind (search back up to 6 m).
     - Nothing feasible within 6 s: log `eyes_stuck`, then go with RouteBot's rules.
  4. **Person layer:**
     - Reaction: a plan change takes effect after the person's reaction time (0.18-0.35 s).
     - Go-time noise: a normal with sigma = the person's timing noise (0.05-0.2 s); being early can get the bot hit,
       on purpose.
     - Margin: 0.1-0.4 m added to the radius.
     - Use the generic per-tier keys of people_fit.txt when -botPeople is on (reaction, timing_noise, margin,
       lookahead); otherwise use defaults per persona.
  5. **Hysteresis.** A committed go is kept unless a hit is predicted within 0.6 s and backing off is possible. No
     flip-flopping.
- **Riding.** On a mover's top, keep going with it. Step or jump off when the simulation from the current point says
  the next floor is reachable.
- **Intent strings** (Korean, for the overlay): 다음 구간으로 / 장애물 기다리기 / 물러서기 / 건너기 / 뛰어넘기 /
  다이브로 건너기 / 올라타기.
- **Log lines:** eyes_plan (on change: kind, d, cause type, gap length), eyes_jump, eyes_dive, eyes_stuck,
  eyes_mismatch, eyes_index.

## Integration

- `BotWorld` gets `Eyes` (null without -botEyes). The runner creates it after `BuildForMatch`. Each frame it gives a
  smart bot its section's route polyline and its distance along it.
- `SmartBot.Step`: with `world.Eyes != null`, a new `SmartBot.Eyes.cs` path takes over:
  - down → `Down(pawn)`; held → `Struggle()`;
  - otherwise the pilot's input, through the stage-free person pieces that are safe to keep.
  - The garden-keyed habit hooks (Gait, Social, Gang, Keys) stay off in eyes mode in step 1. Re-keying them to
    situations (waiting at a sweeper, on a moving floor, at a drop, near water) is step 2.
  - If a small, safe piece fits (for example the gait's generic sprint rhythm), list it.
- New files go in tree/Assets/Scripts/BotPlay:
  - BotEyes*.cs, EyesPilot.cs and SmartBot.Eyes.cs.
  - Edit BotPlayConfig.cs, BotWorld.cs, PawnRushBotRunner.cs and SmartBot.cs only where needed.
- Summaries go in a tool, tree/Tools/BotPlay/eyes_report.py:
  - per section: crossing rate, time median and p90, falls by cause, stuck, rescues;
  - eyes_* line counts and mismatch types.

## Tests (measured; nothing counts as verified until JY sees it)

- **T0, the flag off changes nothing.** Run a garden pilot batch on the new build without -botEyes, with the same
  flags and seeds as a build_gait23 batch. Use the flags of JY's last seat run without the seat:
  `-botPilot garden -botHuman start -botPeople practised -botPeopleFile <people_fit.txt> -botGait -botGaitFile <gait_fit.txt> -botTeamSize 6`.
  Compare the two with guard_rows.py (or the key rows); they must agree.
- **T1, the eyes see right.** Run a short pilot with -botEyes on the garden, the war room, the observatory and the
  throne stair.
  - Report `eyes_index` counts and the mismatch rate by type.
  - Exact movers must mismatch in under 1 % of checks; name every type that does not.
  - Audit the Evaluate of the Obstacle subclasses for side effects (field writes, sounds, effects). Calling them at
    future times must be harmless; report any that are not and keep those watched.
- **T2, garden benchmark** (16 bots or more, two seed sets as in RESUME "How one step is measured"):
  - A: the garden brain (T0's flags);
  - B: the same flags plus -botEyes;
  - C: `-botBrain route`.
  - Report: pilot_done rate, crossing time median and p90, falls per bot by stage and cause, stuck and rescues.
- **T3, war room:** `-botPilot WarRoom`, eyes against route. Report the crossing rate, time, falls, and where bots
  stop. The push gate needs a hold action, a step-2 hint; say what happens there.
- **T4, throne stair:** `-botPilot Throne`, eyes against route (reaching the gold circle).
- **Step 1 is done (measured) when:**
  1. T0 agrees;
  2. exact predictions hold (T1);
  3. on the garden, the eyes beat the route bot clearly on falls and are not worse on crossing;
  4. in the war room, the eyes are not worse than the route bot.
- The gap to the garden brain is reported, not required.

## Rules for whoever builds this

- **Bot files only:**
  - Touch tree/Assets/Scripts/BotPlay* and tree/Tools/BotPlay. Never edit game code, in chess5555 or in the build
    copy.
  - Never switch chess5555's branch.
  - No worktrees.
  - Do not commit; the parent commits with commit_botplay.py.
  - Never push.
- **Build and measure** as in RESUME "How one step is measured":
  - Compile check: `python RigWork/ai-bot-test/botplay_compile_main.py bot` (ALL OK).
  - Mirror into C:\cf-gfx\proj.
  - Build: `pwsh RigWork/ai-bot-test/build_bots.ps1 -Out C:/cf-gfx/botplay/build_eyesN/ChessFightBots.exe -Log ...`.
  - Run `python RigWork/ai-bot-test/proj_mirror.py go` after every build.
  - Unity batch work happens only in C:\cf-gfx\proj, and no bot player may be running during a build.
- **Every run is headless and silent from the first frame:** never -botSound, never a window.
  - Stop only the processes you started, by their id.
- **Builds:**
  - Do not delete build_gait23 or build_seat4_snd.
  - Keep at most one eyes build of your own: delete a superseded build_eyesN of yours once nothing runs from it.
  - Never delete runs, logs or results.
- **Docs:** do not read HANDOFF.md or Docs/Project whole; grep them for a term if needed.

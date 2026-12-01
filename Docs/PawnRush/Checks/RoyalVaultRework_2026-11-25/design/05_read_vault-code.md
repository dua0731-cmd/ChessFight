## Royal Vault: map of the R725 implementation and the cost of reworking its layout

This was read-only work. No repository file was changed and I ran no Unity or git write. The only command I ran against the copy was a robocopy `/L` dry run, which lists changes without copying anything; its log is at C:\Users\Admin\AppData\Local\Temp\claude\96c7c0e27746a940\5e544952-6df6-4735-aa85-613ba25d7168\scratchpad\robocopy_dryrun.log.

I read in full:
- `RoyalVaultRules.cs`
- all 8 builder partials, plus `RoyalVaultSection` and `RoyalVaultLook`
- the 6 `Vault*` parts and `Run-RoyalVault.ps1`
- the 14 "Royal vault" Core tests and their helpers
- in `RoyalVaultValidation.cs` and `RoyalVaultBotTest.cs`: every device controller, the routes, the records and the acceptance code.

### 0. Headlines
1. **Device timing is isolated and reusable; geometry is not.**
   - The rule "the builder, validators and bots never retype a number" holds for device timings and device z positions.
   - It does not hold for layout geometry. The tier heights 0/4/8/12 are hard-coded in three places:
     - `RoyalVaultBuilder.cs:39` (`Tier0..3`)
     - `RoyalVaultValidation.cs:83` (`FloorBottom`/`FloorLow`/`FloorHigh`)
     - `RoyalVaultBotTest.cs:184` (`Level(tier) = ExitY*tier/3`)
   - The validator and the bots also carry as literals: platform x-extents, rail openings (`RoyalVaultValidation.cs:784-803`), spawn and park grids (`BotTest:671-689`, `:860-872`), camera views (`BotTest:2543-2561`, `Validation:2140-2174`), `CorridorOpenZ` 8 (`BotTest:162`), and a full copy of the beat boxes (`BotTest:74-88`, identical to `Course.cs:127-141`).
   - This duplicated geometry, not the devices, is the main hidden cost of a layout rework.
2. **Reusable almost verbatim:**
   - Components: `VaultMover`, `VaultCue`, `VaultPlate`, `VaultBeltSurface`, `VaultSlats`, `RoyalVaultLook`, `RoyalVaultSection`.
   - Rules blocks: V03 bulkheads, V04 hammers, V05 press timing, V06 belt speeds, V08 drawers, V09 plates.
   - Builder functions: `Bulkhead()`, `Hammer()`, the press die/crush/wave, the drawer loop, the plate loop, `TreasureRoom()`, and all helpers.
   - About 1,250 lines of validator framework and about 1,300 lines of bot harness core.
3. **Four places where the concept art collides with vault contracts. These decide the cost.**
   - **(a) The pawn climbing the vault block.** The vault enforces "nothing climbable" three ways: E3 (`Validation:503-513`), the `"RV "` prefix in `SectionValidator.cs:27-28`, and E14 naming. No editor bot harness drives `CharacterCommand.Grab` or climbing.
   - **(b) A round press in a wide plaza, and belts flanking a walkway.**
     - SectionValidator rule 1 (`Course01Validator.cs:138-171`) requires an obstacle's reach to cover the whole walkable width on its line.
     - R725 deliberately removed v0.1's free middle path between the belts (vault doc §5).
   - **(c) No time-lock door in the art.**
     - V10 is about 550 lines across all files.
     - It was also one of plan A's five must-haves (vault doc §5).
   - **(d) Fork 2 merges at a different place.**
     - In the art the risky upper vault blocks lead to the round balcony, so fork 2 merges on the terrace and the plates sit on the safe branch only.
     - R725 merges at J2, before the plates.
     - Following the art rewrites the checkpoints, the route, the fork-2 model, the bot routes and the acceptance lines.
4. **The test copy was already re-synced today, not by me** (§4). The repo's `ValidateEdit` passed there at 15:34.
5. **Size.** About 3,000–3,500 of the roughly 8,700 vault lines would be touched (§5.4).

### 1. Module map

#### 1.1 `RoyalVaultRules` (Core, 666 lines). Groups and who reads them
- **`Cue` enum, L17.** Read by `VaultCue`, every `Watch` lambda in the Cues partial, `Validation` P8 `Want()` (`L1729-1744`), and the Core cue checks.
- **Frame/layout, L21-33.**
  - Contents: `ExitY`, `ExitZ`, `PitBottom`, `RunSpeed`, `SprintSpeed`, `BodyHalf`; z marks `ForecourtZ1`…`ArchZ`; `CorridorX`; `StairSlope`; `CheckpointZ[7]`; `RouteX/Y/Z[28]`.
  - Readers:
    - `RoyalVaultSection.cs:17-18` (Exit) and every builder partial, including `Course.Checkpoints` and `ProgressRoute`
    - Validation E5, E9 and E13 (`FloorTop = ExitY`)
    - bots: `ParseArgs` finish lines, `Progress()` (`J1Z0`/`WalkZ1`/`J2Z0`), `DoorLineZ`, `Level()`
    - Core test "layout and route".
- **Helpers, L36-52** (`Wrap`, `Smooth`, `Hyp`, `Blink`). Generic.
- **V01 towers, L54-90.**
  - `JumpAirSeconds` (L85-90) is generic Pawn Rush jump physics and is reused by the bots' `JumpFeet` model (`BotTest:1228-1247`).
  - Readers:
    - builder: `Fork1` `Towers`/`Forecourt`/`JunctionOne`, plus the take-off openings (`Fork1:24-28`); `Cues` `GoldEdges`; `Course` CP1 and the rest pier
    - validation: E4, E5, E6 and E7
    - bots: the `Towers` step (`BotTest:984-1135`) and `AssertReachable`
    - Core test "towers".
- **V02 hurdles, L92-141.**
  - Builder: `Fork1` `Hurdle` (L146-201), `Course` `Spans`, `Cues` bar strip.
  - Validation: P1 and `Collect`.
  - Bots: `HurdleLine`/`Jump`/`Flight`/`Meets`/`CleanShare` (`BotTest:1137-1286`), `AddFork1`, `AssertReachable`, `HurdleChains`.
  - Core tests "hurdles", "hurdle knock" and "clock".
- **V03 bulkheads, L143-189.**
  - Builder: `Fork1` `Bulkhead` (L207-238), `Cues` L83-95, `Spans`.
  - Validation: P1, P7, P8.
  - Bots: `Bulkhead` (`BotTest:1290-1335`).
  - Core test "bulkheads" checks timing only, with no layout dependence.
- **V04 hammers, L191-238.**
  - Builder: the `Hammers` partial, lamps (`Cues:98-107`), `Spans`.
  - Validation: P1, P2 and `Plan`.
  - Bots: `Hammer` (`BotTest:1339-1370`), `AddHammers`, the `HammerPassOf` tracking in `Watch`.
  - Core test "dial hammers".
  - `HammerBodyTop` also feeds `PressHeadroom` (L250).
- **V05 press, L240-306.**
  - Builder: `Fork2` `Press` (L69-123).
  - `VaultPressWave` reads its geometry at L119-122 and its timing at L98-102.
  - Validation: P1, P3.
  - Bots: `Press` (`BotTest:1488-1518`), `PressLongestCross`.
  - Core test "crown press", plus the helper `VaultPressCrossing` (`NetworkCoreTests.cs:216-229`).
  - `PressSafeToCross` (L292-301) is band-shaped and crosses along z.
- **V06 belts, L308-372.**
  - Builder: `Fork2` `Belts` (L51-60).
  - `VaultBeltSurface:24` and `VaultSlats:37-44`.
  - Validation: P6, the P8 slat check, E8.
  - Bots: `Belts`/`ChooseBelt` (`BotTest:1461-1484`), `OnBelt`.
  - Core test "belts".
- **V07 pad, L374-399.**
  - Builder: `Fork2` `Approach` (L40-43), `Course.PadFlight`, `Cues` pad rim.
  - Validation: E9 (CP3 before the pad), E15, P10.
  - Bots: `Pad` and `Flight` (`BotTest:1373-1422`).
  - Core tests "pad" and "layout".
- **V08 drawers and shelf, L401-462.**
  - Builder: `Fork2` `Shelf` (L144-186), `Cues` faces (L139-147), `Spans`.
  - Validation: P1, E8.
  - Bots: `Drawer` (`BotTest:1427-1457`), `AddShelf`, `ShelfDrop`.
  - Core tests "drawers" and "layout".
- **Fork-2 time model, L464-528.**
  - Used only by the bots' `ForkModel` (`BotTest:2923-2952`) and Core test "fork 2 balance"; never in play.
  - Fully layout-specific, with literals inside: `Hyp(1.5, …)`, `Hyp(5,3)`, the point (0,8,129), a 4 m drop.
- **V09 plates, L530-567.**
  - Builder: `Bridge`.
  - `VaultPlate:110/116/51`.
  - `Cues` rims.
  - Validation: E4, P1, P4; `Collect` finds each plate by `PlateZ0`/`PlatePitch`.
  - Bots: `PlateEntry`/`Plates` (`BotTest:1522-1586`), `PlatesTerms`.
  - Core test "plates".
- **V10 door, L569-664.**
  - Builder: the `Door` partial; also `Shell` (north walls at `DoorZ0`/`DoorZ1`), `KillVolumes` (`DoorZ0`), `Signs`.
  - `Cues` countdowns.
  - Validation: P1, P5, P8 view.
  - Bots: `Door` (`BotTest:1590-1646`), `door.csv`.
  - Core test "door".

#### 1.2 Builder partials and their beats (1,240 lines)
- **`RoyalVaultBuilder.cs` (227 lines).**
  - `Build` (L46-68) order: build Content inactive → Shell → Fork1 → Hammers → Fork2 → Bridge → Door → Course → Cues → `Describe(…, Beats())` → `SetActive(true)`, so every Obstacle wakes in its final pose.
  - `Shell` (L75-113): walls x −28.6..16.6, z 0..`DoorZ1`, y −40..30; shadowless roofs; 18 pier pictures; "Start" at (0,0,3).
  - Helpers (L115-225) are all generic: `FloorNC` (CourseFloor + NoClimb), `Slab`, `Block`, `Rail` (1.2 m), `Picture` (no collider), `FlightZ`/`Walk`/`RailAlongZ`, `Stair` (16 risers, up only, +4 m over 12 m), `Part`, `Root`, `Built`.
- **`Fork1` (256 lines).**
  - `Forecourt` L33-42.
  - `Towers` L49-67: cylinders standing from the pit; a rest slab with rails and take-off openings.
  - `Corridor` L78-94, with 2.4 m guard rails (L98).
  - `Hurdle` L146-201: a `Spinner` plus a heavily tuned `YardImpact` (box judging, cooldown, let-through zone).
  - `Bulkhead` L207-238: pockets, two `VaultMover` panels, a shove-only shell, O-O / O-O-O labels.
  - `JunctionOne` L243-254.
- **`Hammers` (61 lines).**
  - Walkway slab L15 (8 m wide, no rails).
  - `Hammer` L23-59: dial picture at x −5.9 on a pedestal; `Spinner` about +x with `SetPhase`; full-width head box with `CameraSeeThrough`; two arms; axle; hit shell (`alongShare` 1, `maxPush` 3.8).
- **`Fork2` (188 lines).**
  - `Approach` with the pad, L29-44.
  - `Belts` and landing, L51-60.
  - `Press` L69-123: cabinets, neck, die `VaultMover`, crown pictures, screw, one crush shell with its lane, a `VaultPressWave` root, stair 2.
  - `Shelf` and drawers, L144-186.
- **`Bridge` (49 lines).** J2, ten `VaultPlate` roots (the east row turned 180°), hinge pictures, stair 3.
- **`Door` (103 lines).**
  - Terrace.
  - `DoorWall` octagon, L34-53.
  - `DoorDisc` L61-86: a rolling disc mover plus a sibling shove mover.
  - `TreasureRoom` L90-101: 12 m wide, flush with the Late corridor; arch and "7".

#### 1.3 `Vault*` parts: generic or layout-specific
- **`VaultMover` (102 lines). Generic.**
  - `Configure` (L43-51) takes a `Func<double,double>` for the slide and another for the turn, so position is a pure function of the clock.
  - Its `CameraSeeThrough` parts are on only while it moves (L80-100).
- **`VaultCue` (124 lines). Generic.** It is driven by a `Func<double, Cue>`: a lamp at L39-45, or text at L48-53.
- **`VaultPlate` (149 lines). Nearly generic.**
  - It builds its deck in `Configure` (L54-60) because Edit-mode validators never run `Awake`.
  - Its only coupling to the rules is `PlateAngle(row)` and `PlateSlipAngle`.
- **`VaultBeltSurface` (28 lines). Generic.** It hands riders `BeltSpeed(belt)` along `transform.forward` (L24). The belt boxes are axis-aligned, so that is the section's +z.
- **`VaultSlats` (48 lines).** Moves slats along the parent's z only (L42-44).
- **`VaultPressWave` (171 lines). Band-specific.**
  - It is a copy of `SlamChest`'s shockwave with band geometry (the circular original is `SlamChest.cs:304`).
  - It takes its geometry from `PressX`/`Z`/`DieAcross`/`Along`/`BandOut` (L119-122) and pushes along `section.forward` (L124).
- **`RoyalVaultLook` and `RoyalVaultSection`. Generic.**

#### 1.4 Signals (Cues) and signs (Labels)
- The Cues partial runs last (`Build` L63).
- Cues are "Cue …" pictures with no collider:
  - Static gold edges, L32-77. The hurdle-bar strip rides the `Spinner` root.
  - `VaultCue` lamps: bulkhead floor strips L83-95; hammer lamps L98-107; press band, belt mouths, slats and drawer faces L111-148; plate rims riding their plates L151-163.
  - Door countdowns are `VaultCue` text, L168-185.
- Every lambda copies its loop index before capturing it.
- No gameplay part refers to a cue.
- Labels come from `RoyalVaultLook.Sign` → `YardKit.Label` ("Label <text>", ink colour, yaw 0, no collider). Their positions are literals:
  - `Course.Signs` L150-167
  - O-O / O-O-O at `Fork1:236-237`
  - "7" at `Door:100`.

#### 1.5 Course plumbing (`Course.cs`)
- **Checkpoints, L28-39.** `b.Checkpoint(n, (literal x, tier, CheckpointZ[n]), 0, literal width)`. CP0 gets a second trigger box (`Reach`, L44-51). In a round they are numbered 400..406.
- **Kill volumes, L54-58.** A pit box at y −8..−4 over x −28..16 and z 0.6..`DoorZ0` (1.5 s respawn), plus a catch-all far below.
- **`ProgressPath`, L79-87.** One route for both teams, built from `RouteX/Y/Z`. The `Legs` beat names (L63-75) must match the point count; otherwise it logs an error, which E0 catches.
- **`ObstacleSpan`, L95-112.** Spans run across x and probe the floor at the tier.
  - They sit on the mover root when the mover's Edit-mode pose is on the measured line: hurdles, hammers, the door disc.
  - They are static "RV span …" roots when the mover rests off the line: bulkheads, press, drawers.
  - Plates and belts have none.
- **`IntendedGap`, L116-121.** Only the pad's flight. SectionValidator forbids any other gap over 1.5 m along the path (`SectionValidator.cs:48-61`).
- **`SectionBeats`, L127-141.** Twelve axis-aligned boxes; the first match wins, so the shelf box comes before the belts. The same boxes drive E10 and the bots' beat attribution.

### 2. Bot harness (`RoyalVaultBotTest.cs`, 3,026 lines)

**Lifecycle** (copied from `CarriageYardBotTest`).
- An `[InitializeOnLoad]` hook (L356-361).
- `RunPlayBatch` (L366-407): writes the report and CSV headers, force-reimports the section prefab (R661), opens an empty scene, sets SessionState keys, and enters Play after 2 s of editor idle.
- `OnPlayMode` (L425-450) subscribes to `YardKit.HitGiven`, `KillVolume.Entered` and `Checkpoint.Reached`.
- `Tick` phases (L462-509): `Build` → wait for the start time → `StartRun` → drive/watch until every bot is done or the limit passes → `EndRun` → `Place` the next run → `Finish`.
- `StopPlay`/`CompleteExit` (L3003-3024) end the batch editor with its exit code.
- Never `-quit`. Limits: 3600 s total, 240 s per full run, 60 s per beat run (L65).

**`Build`** (L511-577).
- `PhysicsProfile` at 120 Hz with 24 solver iterations.
- `PawnRushCourseSkills` added by reflection, because the editor assembly does not reference RagdollLab.
- The vault is placed under an inactive holder, then `Configure(4, seed, 6, clock)` runs before it wakes.
- `AssertReachable` runs.
- 12 RagdollPawn bodies, teams alternating.

**Personalities.**
- **Run (bots 0-3):** blind; walks into every device and never sprints (`Sprint = policy != Run`, L914).
- **Sprint (4-7):** times each device at 3.6 m/s with small margins.
- **Jumper (8-11):** times each device at 2.5 m/s with wide margins; waits for a free tower top and switches lanes.
- Thresholds are at L170-181.
- After 2 falls or 3 knockdowns at one beat, a bot uses the Jumper rules there (L1649-1659).

**Route model.**
- `Node {Step, At, Device, Reach 1.5}` (L191-206).
- `Step` values: `Pass`, `Towers`, `BulkheadWait`, `HammerWait`, `Pad`, `Flight`, `DrawerWait`, `Belts`, `PressWait`, `PlateWait`, `Plates`, `DoorWait`, `Hurdle` (L188).
- `Resume(cp)` (L716-728) builds the way from any checkpoint with `AddFork1`, `AddHammers`, `AddFork2`, `AddPlates`, `AddDoor`, `AddRoom` (L732-828).
- `FromBelts` (L832-842) and `OnThrown` (L2197-2215) re-route bots dropped onto the belts or thrown by the pad.
- `Steer` (L925-957) runs one controller per step. Every controller follows the same template: go to the wait line, wait until a rules query (`…ClearFor`, `PressSafeToCross`, `PlateFlatFor`, `DoorPassableFor`) meets the policy's need, then go through.
- Branches per run (`Place`, L644-668): `Risky1 = (i+run)%2==0`, `Risky2 = (i/2+run)%2==0`, lane ±`TowerLaneX`. The start time is jittered 0–3 s so devices are met at different phases.

**Watches.**
- Stuck: under 0.4 m of progress in 4 s while not waiting.
- Flung: judged with a per-beat floor table (`Floors()`, L1868-1886).
- Pinned: inside a solid for 1.5 s, under the press die, or in the door disc (L1891-1933).
- Unstick: a jump after pressing for 0.5 s without progress (L1662-1670).
- Falls respawn at the highest checkpoint reached, through `delayCall` (L2117-2181).

**Per-beat metrics.**
- `BeatVisit` holds in/out time, waits, time lost, downs, falls and hits (L208-214).
- A beat is found through `section.BeatAt`, or else the `SpecBeats` copy (L1969-1987).
- The device behind a hit is found by its "RV …" ancestor name (`Kind`, L2044-2059; `DeviceBeat`, L2081-2093).

**Outputs** (in `Logs/RoyalVaultBots`).
- `crossings.csv` with 43 device-named columns (L52-55), `beats.csv`, `door.csv`, `hits.csv` (with the back push), `trace.csv`.
- `report.txt`: Summary, BeatTable, HurdleChains, Waits, ACCEPTANCE, ForkModel, anomalies.
- The exit code is 1 only for Play errors.

**ACCEPTANCE lines** (L2769-2920; spec v2 §5.3).
- **Global:** 0 stuck, flung, pinned, unrecovered falls and Play errors; at least 95 % of crossings through; in full runs, the leader at 70–90 s per run and the median at 105–140 s.
- **Per beat:**
  - towers: falls J 10–35 %, S ≤45 %, R ≤65 %; Jumper clean time 10–16 s
  - corridor: hurdle downs 15–55 %, 0 falls, bulkhead wait ≤2.5 s, median 18–32 s
  - J1, J2 and terrace: 0 hits, 0 falls
  - hammers: downs J ≤20 %, S ≤35 %, R ≥30 %; falls ≤10 %; waits; 0 double hits
  - press: downs J ≤15 %, R ≥25 %; wait 0.3–2.5 s; belt time 4–10 s; 0 pinches
  - risky branch: drops J 5–30 %, R ≥40 %; at least 98 % of launches land; at most 2 % abyss falls
  - plates: falls J ≤25 %, S ≤40 %, R ≥40 %; median 7–14 s; wait ≤3 s
  - door: wait 1.5–4.5 s; at least 2 bots per opening; 0 pinches
- **Fork balance:**
  - fork 1: corridor minus towers ≥3 s for S and J
  - fork 2: safe minus risky ≥0 for J and ≥−0.5 for S; drops ≥1
- Plus `mix` and `walk` lines.

**Beat isolation (`-Beat`).**
- The `Probe` enum (L186) and `ParseArgs` (L592-603) map each probe to a seed checkpoint and a finish line:
  - fork1: CP0 → z = `J1Z0`+1
  - hammers: CP2 → `WalkZ1`+1
  - fork2safe and fork2risky: CP3 → `J2Z0`+2, with the branch forced (L660)
  - plates: CP4
  - door: CP5
  - walk and full: CP0 → the exit
- Plus the probe spawn grids (`SpawnSpot`) and park spots (`ParkSpot`).

**What must change when the beats change.**
- The probe definitions: `Probe`, `ParseArgs`, `SpawnSpot`, `ParkSpot`, and the `-Beat` ValidateSet in `Run-RoyalVault.ps1:5`.
- The beat tables: beat names, `BeatOrder`, `SpecBeats`, `Floors`, `Level`.
- The routes and controllers: `Add*` routes, the `Step` controllers, `Kind`/`Device`/`DeviceBeat`.
- The wait kinds and CSV columns: `AddWait`, the CSV header and the `EndRun` row (L2348-2353).
- `Progress` fork times (L1682-1691).
- Layout-bound helpers: `ShelfDrop`, `OnBelt`, `PlatesTerms`, `Detour`.
- The reporting and checks: `AssertReachable` (L2221-2305), `Acceptance`, `ForkModel`, `View`.
- Unchanged: lifecycle, Build/Place skeleton, Drive, Unstick, the core watches, fall/respawn/checkpoint hooks, record writers, report structure, helpers, picture capture.

### 3. Validation (`RoyalVaultValidation.cs`, 2,255 lines)

**Layout-agnostic.**
- **E1** (L423-463): both prefabs' stored `id`, name, kind, entry, exit and exit yaw must equal `RoyalVaultSection`. If `ExitY`/`ExitZ` change, edit the `exit:` line in both `.prefab` files.
- **E2** (L467-499): materials. **E3** (L503-513): no-climb everywhere, which encodes the "nothing climbable" rule.
- **E10–E14** (L1015-1075). E13 also checks level floors 0.6 m into the entry and before the exit, at x −5.5/0/5.5.
- `SectionValidator.Run` (L1123-1130), P9.
- Frameworks: report tallies (L116-215), the play lifecycle (L1134-1317), frozen-clock probing (L1500-1588), the cue engine (L1729-1791), picture capture.

**Partly layout-bound.**
- **E9** (L962-1011): checkpoint order against `CheckpointZ` is generic; the CP0 reach box before z 8 (L991), CP3 before the pad and Start at (0,0,3) are layout.
- **E6/E7** (L736-923): the `Edge`, `Beyond` and `Barrier` machinery is generic; the edge lists `RailedEdges` (L775-805, literal openings) and `PitEdges` are layout.

**Layout- or device-specific.**
- E4 tops list (L517-553); E5 branch polylines (L576-643); E8 shelf→belt drops (L927-958); E15 pad.
- `Collect` (L1359-1496): finds parts by name and nearest rules z, assumes fixed arrays of 2, and expects cue counts {4,2,1,2,2,10,3} (L1486).
- `Plan`, then P1–P8 and P10 per device; the overview cameras.

**Constraints for the rework.**
- E6/E7 use axis-aligned bounds and `ObstacleSpan` runs across x. Keep platforms axis-aligned in the section frame; the art's diagonal is only the isometric camera.
- A round balcony needs a ring-edge variant in E6/E7 (about 30 lines), or a rectangular railed slab with a round picture.
- E7 fails any solid between a platform edge and the pit kill volume at y −8..−4. "Deep vault" props must be colliderless pictures, or solid only below y −8.

**Today's baseline** (`<copy>/Logs/RoyalVaultValidation/vault_edit.txt`, 15:34): PASS.
- 4 spinners, 9 movers, 10 plates, 2 belts, 1 press wave
- 24 cues, 2 slat drivers, 12 knocks, 10 spans
- 7 checkpoints, 2 kill volumes
- 165 colliders and 600 renderers (242 model, 337 cue), 138 solids
- SectionValidator: 0 errors.

### 4. `Run-RoyalVault.ps1`

**Parameters** (L1-11).
- `-What ValidateEdit|Validate|Bots`
- `-Copy 'C:\유니티\ChessFight_TestCopy'`
- `-UnityEditor` (6000.3.11f1)
- `-Beat walk|fork1|hammers|fork2safe|fork2risky|plates|door|full`
- `-Runs 1..10`, `-Seed`, `-Pieces pawn|mix`
- `-RoundSeed` (needs the vault in the pool)
- `-NoCapture`
- The file is UTF-8 with BOM (bytes EF BB BF checked).

**Steps.**
1. Refuse to run if `<copy>/Temp/UnityLockfile` is locked (L34-38).
2. `robocopy <repo> <copy> /MIR /XD .git Temp Logs obj .vs .vscode [+Library once the copy has one] /XF *.csproj *.sln *.slnx /R:1 /W:1 /MT:16 /NP /NFL /NDL | Out-Null` (L39-47).
   - The first sync copies the repo's Library; later syncs never touch the copy's Library.
   - An exit code of 8 or more throws (L48).
3. Delete the `ilpp.pid`, `EditorInstance.json`, `ArtifactDB-lock` and `SourceAssetDB-lock` files in the copy's Library (L51-53; PITFALLS #53).
4. Start Unity `-batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.<RoyalVaultValidation.RunEditBatch | RunPlayBatch | RoyalVaultBotTest.RunPlayBatch>` with its arguments and `-logFile <copy>/Logs/royalvault_unity.log -Wait` (L80-84).
5. Print the tail of this run's report (or of the Unity log), and exit with Unity's code (L85-94).

**robocopy behaviour.**
- The `/XD` and `/XF` names match at any depth. Example: `ArtSource\PawnRush\Library` and three `textures\library` folders are skipped. They are outside Assets, so this is harmless.
- Excluded items in the copy survive (its Library, Logs, Temp, csproj files, `ChessFight_TestCopy.slnx`).
- `/MIR` overwrites any differing file, including ones where the repo's copy is older, and prints no change list.

**Outputs.**
- `Logs/RoyalVaultValidation/{vault.txt, vault_edit.txt, vault_play.txt (11-20), *.png}`
- `Logs/RoyalVaultBots/*`: re-created on every run. Only the 11-20 fork2risky seed-13 report survives; the R725 full-run baselines exist only in the vault doc §7.
- `Logs/royalvault_unity.log`: overwritten on every run.

**The copy is already up to date.** Your note (last synced 11-20, 64 commits behind) is out of date:
- The copy was synced at about 15:31 today. Its ArtSource and Tools folders were written at 15:31:33.
- A `RunEditBatch` run then ran on the copy. In the Unity log (15:34:06): 1,889 "Start importing" lines, an Initial Refresh of 133.95 s, and 22.3 s of script compilation. Result: PASS.
- Five sampled files are hash-identical in the repo and the copy: `RoyalVaultRules.cs`, `GrandBanquetHallBuilder.cs`, `HANDOFF.md`, the script itself, and `PawnRushSections.asset`.
- No Unity holds the copy now. Only the user's Editor (since 15:01) and the Hub are running.

**What the next sync will do** (dry run at 15:43).
- It copies 47 files (141 KB). All are texture `.meta` files under `Assets/Resources/Gfx/Height` (28), `Gfx/Sets` (18) and `Gfx/Sky/sky.exr.meta`.
- The copy's Unity rewrote these at 15:33 (it added platform blocks such as WebGL). The sync reverts them, and the next Unity start reimports those 47 textures, a few seconds. This back-and-forth repeats on every sync and is harmless.
- The one "extra" is the copy's `.slnx`, which is excluded and kept.
- My estimates for later runs:
  - ValidateEdit: about 1–1.5 min.
  - Validate: about 2–3 min.
  - Beat probes: 60 s per run, so 8 runs take about 4–5 min (the 11-20 probe did).
  - Walk or full: up to 240 s per run, so 4 runs take about 6–16 min, plus about 1 min of startup.
- Coordinate with whoever ran at 15:31. The script only guards against a Unity that is still running.

### 5. Recommended code plan

#### 5.1 Decisions that set the cost (for the user or lead)
- **D1 Frame and tiers.**
  - Keep the main axis +z, platforms axis-aligned, and the entry at (0,0,0).
  - Move tier heights and platform extents into Rules, and make the validator and bots read them; this ends the triple hard-coding.
  - If the safe branch goes down into a plaza (as in the art), `Level`, `Floors`, `finishY` and `ShelfDrop` assume rising tiers and must change. The up-only `Stair` helper also needs a descending variant.
  - Keeping exit (0, 12, 196) avoids any prefab edit.
- **D2 Coin stacks.**
  - Replace `TowerZ`/`TowerTop`/`TowerLaneX`/`TowerRest` with a table of stacks (x, z, diameter, top).
  - Keep R725's measured limits (vault doc §5): 0.5 m steps (0.55 m made bots fall back), gaps of about 0.85 m, and two lanes so 12 pawns do not queue on one line.
  - Cost: Rules ~+40, builder ~35, rims ~10, E4/E5/E7 ~40, bot controller ~150 (stack graph), Core test ~35.
- **D3 Gold bars.** The art shows bars across the path on brackets, not hub spinners.
  - Replace V02 with a bar driven by `VaultMover` (rising and falling, or rolling) and a knock shell like the bulkheads'.
  - This drops ~50 Rules lines, ~95 builder lines, ~250 bot lines (`Hurdle*` controllers and `HurdleChains`), ~80 Core test lines and the P1 hurdle check.
  - It adds ~40 Rules, ~40 builder, ~80 bot, ~40 test and ~20 validation lines.
- **D4 Bulkheads.** Verbatim; only `BulkheadZ`/`CorridorX` move.
- **D5 Hammers.**
  - The mechanics stay as they are.
  - Reshape them in about 20 lines to match the art: a dial wheel at the walkway's back edge, one arm from its hub, a mallet head.
  - The head must still cover the walkable width (SectionValidator rule 1): either keep `HammerAcross` equal to the walkway width, or narrow the walkway.
- **D6 Risky access to the vault block.**
  - **(a) Knight pad.** Reuse V07 with re-derived numbers.
  - **(b) Stepped blocks.** Reuse D2's stack table; this is the cheapest.
  - **(c) A real climb face, as drawn.** The most expensive:
    - exempt one specially named face from E3, from SectionValidator's `"RV "` prefix and from E14; `ObstacleSpan.Probe.Face` already exists for climb faces (`Course01Validator.cs:175-183`)
    - add a bot `Climb` step that holds Grab and moves into the wall (`RagdollPawn.cs:2143-2169`, stamina-limited)
    - no harness has done this before, and there is no clock timing to test.
  - Upper-level "chests" can be the V08 drawers with new positions. Where a swept pawn lands then changes, so E8, `ForkTwoDropCost` and `ShelfDrop` change.
- **D7 Safe branch.**
  - **(a) Cheap:** keep the full-width band press and `VaultPressWave` verbatim. Draw the round medallion as a picture and narrow the plaza at the band.
  - **(b) Round press:** a radial mode in `VaultPressWave`, a radial `PressSafeToCross` and a new Core test, roughly 150–200 lines.
  - Belts: the V06 speed profiles stay verbatim. Belts flanking a free middle strip re-open the free path R725 removed. If belts must be re-oriented, `VaultBeltSurface` and `VaultSlats` need a direction (about +20 lines).
  - Plates: V09 verbatim. A fixed middle strip between the panels makes them avoidable.
- **D8 Merge point.**
  - Merging on the terrace (as in the art) rewrites `CheckpointZ`, the route and `Legs`, the beats, the bot routes (`AddPlates` moves into `AddSafe`), the whole fork-2 model (L464-528) with its Core test and `ForkModel`, and the fork-2 acceptance lines.
  - Keeping R725's J2 merge saves about 150–250 lines.
- **D9 Door.**
  - Dropping V10 (as in the art) removes about 550 lines:
    - Rules L569-664
    - `Door.cs` L29-86 and the door countdowns in `Cues.cs`
    - the door sign in `Course.cs`
    - about 170 validation lines (P5, the countdown view, door parts in `Collect`)
    - about 110 bot lines (`Door`, `door.csv`, door acceptance)
    - Core test "door".
  - It also loses the terrace regroup beat and one of plan A's five must-haves.
  - Keep `TreasureRoom`, the arch and "7" (R690).
- **D10 Deep vault.** Colliderless grey pictures, or solids only below y −8.

#### 5.2 File by file
- **Rules** (666 lines): about 250–350 lines changed or new.
  - **Keep verbatim:** `Cue`, the helpers, `JumpAirSeconds`, V03, the V04 functions, the V05 timing, V06, the V08 functions, the V09 functions.
  - **Edit positions:** `HammerAxleZ`, `BulkheadZ`, `PressX`/`Z`, `DrawerZ`/`Shelf*`, the plate geometry.
  - **Rewrite:**
    - L19-33 into a layout table (tiers, extents, checkpoints)
    - the route: preferably computed from that table rather than the three hand-typed arrays
    - V01 → stacks; V02 → bars; the V07 numbers; the fork-2 model.
  - **Drop:** V10, if decided.
- **Builder:** about 650–800 of 1,240 lines changed or new.
  - **Keep:**
    - `Build` and helpers (`Builder.cs` L46-68, L115-225)
    - `Bulkhead` (`Fork1:207-238`), the `Hammer` core (`Hammers:23-59`)
    - the press die, crush and wave (`Fork2:77-120`), the drawer loop (`Fork2:157-185`), the plate loop (`Bridge:32-40`)
    - `TreasureRoom`.
  - **Rewrite:** `Shell`, every platform, the stacks, the low path and bars, the upper blocks, the plaza, the terrace/balcony, the arch curtains, the pit dressing.
  - **Re-split** the partials by the new beats.
  - **`Course.cs`:** keep the structure; rewrite all its data (about 120 lines).
  - **`Cues.cs`:** keep the per-device functions; rewrite `GoldEdges` (about 40 lines); add bar cues (about 20).
- **Components:** 0–100 lines, only for belt/slat direction, a radial press wave, or an optional `Func`-driven `VaultPlate`.
- **Validation:** about 500–650 lines touched.
  - Keep the roughly 1,250-line framework and the agnostic checks.
  - Rewrite the data in E4/E5/E6/E7/E9 (~200), E8 (~30), `Collect`/`Plan`/P-checks (~250) and the cameras.
  - Drop the hurdle and door checks (~170).
- **Bot test:** about 900–1,200 lines touched.
  - Keep about 1,300 lines.
  - Replace `SpecBeats` with `RoyalVaultBuilder.Beats()`, which is public (`Course.cs:127`) and reachable from the editor assembly.
  - Replace `Level` and `Floors` with tiers read from Rules.
  - Rewrite routes, probes, spawn, park and views (~330), and the stack controller (~150).
  - Add a bar controller (~80) and an access controller (~40 for a pad or steps; 100+ for climbing).
  - Adapt the kept controllers (~60), `AssertReachable` (~80), and `Acceptance`/`ForkModel`/`Waits`/CSV columns (~200).
  - Drop the hurdle code (~250) and the door code (~110).
- **Core tests** (about 710 lines): about 300–400 touched.
  - "bulkheads" stays verbatim.
  - Hammers, press, belts, drawers, plates and clock need 1–3 line edits each.
  - Rewrite towers → stacks, layout and route, pad, and fork-2 balance.
  - Replace hurdles and hurdle knock with one bars test; drop door.
- **Run-RoyalVault.ps1:** 2–4 lines (the `-Beat` set at L5 and the header). **Prefabs:** no change unless the exit moves.
- **Keep:** the section Id and GUIDs (the drafts entry `43b7501a…`, `Strings.txt:401`), and SectionValidator's `"RV "` rule unless climbing is chosen.

#### 5.3 Order (Rules first)
0. Settle D1–D10 with the user in one round. Optionally run one R725 `-What Bots -Beat full -Runs 4 -Seed 7` on the synced copy and rename `Logs/RoyalVaultBots`, so CSV baselines exist (about 10–15 min).
1. **Rules and Core tests together.** Layout table, tiers, route and checkpoints first; then stacks and the device blocks. Run `Tools/run-tests-linux.sh --compile` (or Test-NetworkCore plus Test-NetworkCompile) after each step.
2. **Static build**, like R725's M0a: shell, platforms, rails, stairs, stacks and blocks, plaza, terrace, room, Course data, static spans, gold cues. Update the E1–E10, E13 and E14 data plus SectionValidator, then run `ValidateEdit` on the copy.
3. **Bot skeleton** for the new beats (probes, routes, beats, spawn/park). Run `-Beat walk` first; R725 measured the tower crossing first because it was the riskiest number.
4. **Devices one at a time**, reusing the R725 builders, each with its P-checks (`Validate`) and its beat probe: bulkheads → bars → hammers → press → belts → upper route and drawers → plates.
5. **Full runs** with seeds 7 and 23, then `-Pieces mix`. Write the new acceptance windows before running. Tune only through Rules knobs, with the Core tests first.
6. **Docs:** rewrite the vault doc, merge and delete `REWORK_NOTES`, update HANDOFF, REQUIREMENTS and VALIDATION; then commit and push.

#### 5.4 Total
About 3,000–3,500 lines touched out of about 8,700 vault lines:

| Part | Lines now |
|---|---|
| Rules | 666 |
| Builder | 1,240 + 97 |
| Parts | 622 |
| Validation | 2,255 |
| Bots | 3,026 |
| Core tests | ~710 |
| Script | 94 |

- **Cheapest path that still follows the art:** band press, pad or steps instead of climbing, J2 merge kept, door dropped, `VaultMover` bars. About 2,500–3,000 lines.
- **Most faithful path:** climb face, round press, terrace merge. About 3,800–4,500 lines, plus the unknown risk of a climbing bot.
- In both cases the R725 frameworks carry over unchanged: validator and bot lifecycle, records, cue system, movers, look.

**Files:**
- C:\유니티\ChessFight\Assets\Scripts\Core\RoyalVaultRules.cs
- C:\유니티\ChessFight\Assets\Scripts\PawnRush\RoyalVaultBuilder*.cs
- C:\유니티\ChessFight\Assets\Scripts\PawnRush\Vault*.cs
- C:\유니티\ChessFight\Assets\Scripts\PawnRushEditor\RoyalVaultValidation.cs
- C:\유니티\ChessFight\Assets\Scripts\PawnRushEditor\RoyalVaultBotTest.cs
- C:\유니티\ChessFight\Tests\Network\NetworkCoreTests.cs (lines 162-242 and 1024-1650)
- C:\유니티\ChessFight\Tools\Run-RoyalVault.ps1
- C:\유니티\ChessFight\Assets\Scripts\PawnRush\SectionValidator.cs
- C:\유니티\ChessFight_TestCopy\Logs\royalvault_unity.log
- C:\유니티\ChessFight_TestCopy\Logs\RoyalVaultValidation\vault_edit.txt
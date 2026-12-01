## Pawn movement numbers, wall climbing and obstacle components for the Royal Vault rework

I read the code and docs only. Nothing in the repo was changed. Every number below is from code or docs with file:line. Anything marked "computed" I worked out from those formulas; nobody measured it.

### Main findings

1. **Climbing works on almost any face by default.** The R725 vault blocks it everywhere, in three places, and all three would have to change for a climbable block:
   - NoClimbSurface on every solid;
   - validator check E3;
   - SectionValidator's "RV " name-prefix rule.

   The vault bots never grab or climb (`RoyalVaultBotTest.cs:33`), so a climbing route needs a new bot policy before it can be fun-validated.
2. **The camera does not turn with a climber in Pawn Rush.** The clock tower doc (`:123`) and HANDOFF (`:345`) say it does, citing `LabCamera.climbTurn` (`LabCamera.cs:163-172`). But every Pawn Rush scene uses OrbitCamera, which has no such code: I checked `PawnRush_Round`, `_Sections`, `_MapTest` and `_Courses` .unity, plus `PlaytestSpawner.cs:30`. Climb keys still work against the wall: W is up, A/D move along it (`RagdollPawn.cs:2118-2128`). OrbitCamera only has a 0.45 m shoulder offset (`OrbitCamera.cs:27-28`).
3. **The press, belts and doors have a hidden cost if made round or looped.** A round crown-press medallion needs a new circular shock wave. `VaultPressWave` only does a straight band; the logic to copy is `SlamChest.Shock`. Emerald loads that knock pawns off a belt need a small new looping mover. Everything else in the concept art maps onto existing parts.

---

## A. Movement and physics numbers (Pawn Rush)

**Where the numbers live.** The shared values are in `Assets/Settings/RagdollTuning.asset`, the only tuning asset (`RagdollPawn.cs:343`). Pawn Rush overrides some of them through `PawnRushPhysicsParams.cs`. `PawnRushCourseSkills` hands these to every pawn using the code defaults (`PawnRushCourseSkills.cs:30, 101-106`).

**Body**
- Height 1.00 m, hips 0.256 m, leg 0.179 m, mass 50 kg (`Docs/RagdollLab/README.md:251-258`; `RagdollPawn.cs:76`; `RagdollLabBuilder.cs:39`).
- Head ball about 0.195 m (`RagdollTuning.cs:216-217`); skirt 0.28 m across (`RagdollPawn.cs:1949-1950`).
- The vault's timing rules treat a pawn as 0.3 m half-length (`BodyHalf`, `RoyalVaultRules.cs:21`) and 1.2 m tall for hammer and press clearance (`HammerBodyTop`, `:197`, `:250`).

**Running**

| Value | Number | Source |
|---|---|---|
| Run / sprint speed | 2.5 / 3.6 m/s | `RagdollTuning.asset:29-30` |
| Acceleration / stop deceleration | 22 / 29 m/s² | `:31`, `:86` |
| Air control | 0.4 (air acceleration × 0.4) | `:34`; `RagdollPawn.cs:1278`, `:1316` |
| Overspeed cap | × 1.1 | `:97` |
| Top speed formula | (run → sprint) × piece Move, or a speed lane's speed if higher | `RagdollPawn.cs:140-149` |

**Stamina** (one 8 s pool shared by sprint, climb, dive and struggle: `RagdollTuning.asset:114`)
- Sprint costs 1 per second, so a full bar is about 8 s or 28.8 m of sprinting (`:148`).
- Running it dry blocks sprinting until 30 % (2.4) is back (`:149`; `RagdollPawn.cs:1687-1711`).
- Recovery is 2 per second, starting 0.8 s after the last spend, and only while standing and not sprinting (`:124`, `:150`; `RagdollPawn.cs:1714-1721`).
- The vault spec's sprinting bots average about 3.1 m/s once stamina runs out (`SPEC_v2.md:726`).

**Jump**
- 4.9 m/s up; gravity × 1.4 rising and × 1.61 falling (`PawnRushPhysicsParams.cs:20-22`; applied at `RagdollPawn.PawnRushPhysics.cs:138-148`). Computed apex 0.87 m.
- Measured in the lab (R513): hips peak 1.07–1.09 m over the floor, about 0.83 m of rise; air time 0.63–0.66 s; every jump the same height (`Docs/Player/RAGDOLL.md:422-433`).
- The jump is always the same height (`jumpExact`). A press up to 0.12 s before landing still counts (`PawnRushPhysicsParams.cs:29-30`; `RagdollPawn.PawnRushPhysics.cs:52-82`). Coyote time is 0.12 s (`RagdollPawn.cs:748`).
- Air time formula: `RoyalVaultRules.JumpAirSeconds` (`RoyalVaultRules.cs:85-90`).

Jump reach:

| Landing | Air time | Run | Sprint | King |
|---|---|---|---|---|
| Same height | 0.69 s computed (0.63–0.66 measured) | 1.72 m (1.6 m measured) | 2.48 m (about 2.3 m measured) | 1.38 m |
| 0.5 m higher | 0.574 s | 1.44 m | 2.07 m | 1.15 m |
| 0.8 m higher (computed) | 0.454 s | 1.14 m | 1.63 m | — |
| 1 m lower (computed) | 0.844 s | 2.11 m | 3.04 m | — |

The 0.5 m row is from `SPEC_v2.md:403` and `:1035`.

- **Required gaps:** at most 1.5 m (`Course01Validator.cs:28`; `SectionValidator.cs:118-147`). Only spots marked `IntendedGap` may be wider. The R725 towers use 0.85 m.
- **Rise per hop:** 0.5 m is the proven value. 0.55 m made bots fall back, both on the plan-A towers (`PAWN_RUSH_ROYAL_VAULT.md:98`) and on the R661 conveyor (`CargoConveyor.cs` header). Course 01 used jump stairs of 0.3, 0.45 and 0.6 m.
- **Feet over a 0.5 m bar:** from 0.12 s to 0.57 s after take-off (`RoyalVaultRules.cs:130-141`).
- **Jump then dive** (computed, not measured): diving in the air sets horizontal speed to the current speed + 3, capped at 8 m/s, with +0.55 m/s up (`RagdollPawn.cs:1021-1022`, `:1041`). That carries about 2.9 m at a run and about 3.7 m sprinting. Gaps above 1.5 m therefore become dive-only, not impossible.

**Stepping and ledges**
- A walk-up lip of up to 0.25 m is climbed automatically (`stepUpHeight`, `PawnRushPhysicsParams.cs:34`; code `RagdollPawn.PawnRushPhysics.cs:191-240`).
- Ledge help: when a jump's feet are within 0.2 m under a top and rising slower than 1 m/s, the pawn is carried over at 1.5 m/s or more (`:37-41`). The practical ceiling is about feet apex + 0.2 m, so roughly 1.0 m in theory.
- `standOnFeet` stops the pawn tipping over an edge it steps off; `lipNoRecoil` stops it bouncing back off a low lip (`:46`, `:54`; `RagdollPawn.PawnRushPhysics.cs:251-290`).
- The vault's floor check requires steps under 0.31 m on walking routes (`RoyalVaultValidation.cs:26-28`). Vault stairs use 0.25 m risers on 0.75 m treads (`RoyalVaultBuilder.cs:39-42`).

**Slopes**
- Design limit 19.5° (`CourseBuilder.cs:74-75`); vault stairs are 18.4°.
- Faces steeper than 55° can be climbed (`RagdollTuning.asset:128`; `RagdollPawn.cs:1962`).
- Pawn Rush keeps full body strength on slopes (`PawnRushPhysicsParams.cs:129-132`).
- A dive slides further downhill (friction 0.08: `RagdollTuning.asset:160`; `RagdollPawn.cs:894-897`).

**Dive** (Pawn Rush values: `PawnRushPhysicsParams.cs:75-125`)
- +3 m/s forward, 2.2 m/s up, at most 8 m/s; costs 0.6 stamina; 0.35 s cooldown (`RagdollTuning.asset:165-166`).
- Measured ground dive: 3.45–3.60 m from a run, 4.21–4.38 m sprinting (`RAGDOLL.md:430`).
- Stays down at least 0.3 s, of which 0.1 s lying; gets up below 3 m/s and after 0.7 s at most; keeps 0.9 of its speed and skids for 0.5 s after getting up.
- A diving body never gets knocked down by landing on a floor, from any height (`RagdollPawn.cs:3320-3322`).

**Knockdowns and staggers**
- **Knockdown:** any impact of 9 m/s or more (`RagdollTuning.asset:25`; `RagdollPawn.cs:3335-3339`). Floor landings are divided by 1.27 to undo the extra gravity (`RagdollPawn.PawnRushPhysics.cs:154-159`), so a fall from more than about 4.1 m knocks the pawn down (clock tower doc `:127`). A 4 m drop lands at 8.85 m/s and does not (`SPEC_v2.md:519`).
- **Stagger:** an impact of 2.2 m/s or more on anything but the feet or hips (`RagdollTuning.asset:47`; `RagdollPawn.cs:3340-3347`). The body goes to 0.3 stiffness for 0.5 s (`asset:45-46`). Running into a wall at a run therefore staggers.
- **Getting up:** stays down 0.6 s, stands in 0.1 s, then waits 0.1 s before running (`PawnRushPhysicsParams.cs:116-121`; `RagdollPawn.cs:887-950`).
- **Hits with a hold time** (from `IHitReceiver.ApplyHit` / `TakeHit`, `RagdollPawn.cs:3382-3408`): the hold counts only time spent lying down (`:924-935`). Holds in use:
  - YardImpact default 0.9 s; R725 hurdle, hammer and press 1.0 s; drawer 1.8 s;
  - SlamChest shock 1.3 s; dive tackle 1.2 s.
- **No chains:** a second hazard within 1.5 s of a knockdown only pushes (`YardKit.ChainGrace`, `YardKit.cs:479-485`).
- **Pawn bumps:** both bounce 0.2 × their closing speed, at most 1.5 m/s (`asset:48-49`).

**Falls and respawns**
- `KillVolume` respawns at the last checkpoint after 1.5 s (`KillVolume.cs:17-19`).
- `FallDistanceRespawn`: dropping 8 m below the last floor stood on reports at once (delay 0). Climbing a wall does not count as standing on a floor (`FallDistanceRespawn.cs:6-24`; `PlaytestSpawner.cs:287-301`).
- A respawn refills stamina and clears exhaustion (`RagdollPawn.cs:3510-3511`).
- The R725 kill volumes sit at y −8..−4 under the pit and −42..−40 far below (`SPEC_v2.md:345-346`).

**Pieces**
- Weight, move and climb per piece (`ChessPieces.cs:46-62`):

| Piece | Weight | Move | Climb | Notes |
|---|---|---|---|---|
| Pawn | 1 | 1 | 1 | |
| Rook | 1.5 | 1 | 0.7 | |
| Bishop | 1 | 1 | 1 | |
| Knight | 0.8 | 1 | 1 | |
| Queen | 2 | 1 | 1 | |
| King | 3 | 0.8 | 1 | Immune to squash and stagger |

- Pushes move a piece 1 / weight as far (`RagdollPawn.Piece.cs:30-36`; `RagdollPawn.cs:3395-3396`).
- Every piece keeps the pawn's ragdoll and size. Only the drawn model is taller, 1.04–1.2 × (`RagdollPawn.Piece.cs:10-14`; `RagdollPawn.PieceScale.cs:20-28`).
- By the late obstacle each team may have 2 promoted pieces: queen, rook, bishop or knight (`StationPromotion.cs` header). The king is only reachable through the map test (`SPEC_v2.md:1952`; `PawnRushSkillParams.cs:11`).
- Skills that can skip obstacles:
  - pawn step 1.5 m;
  - knight leap 1.5–9 m onto a standing enemy up to 2 m higher;
  - rook chain 10.5 m;
  - bishop rope 7 m.

  (`PawnRushSkillParams.cs:28-34`, `:59-70`, `:114-123`, `:144`.)
- The grappling hook is effectively off in Pawn Rush: one hook zone is placed far below the course (`SectionPlaytest.cs:91-95`).

---

## B. Wall climbing (R780 clock tower)

**Can a pawn climb any wall by default? Yes.** A face can be climbed when all of these hold (`ClimbableHit`, `RagdollPawn.cs:1953-1963`):
- it has neither `NoClimbSurface` nor `GrabOnlySurface`;
- it is not another pawn or a free (non-kinematic) body;
- it is steeper than 55°.

Moving kinematic obstacles count too. A `NoClimbSurface` or `GrabOnlySurface` face in front hides any climbable face behind it (`WallRay`, `:1967-1986`). `NoClimbSurface` marks every collider on its GameObject and also stops ledge grips (`NoClimbSurface.cs:6-15`; `PawnHand.cs:100`).

**Starting a climb** needs grab held, stamina above 0, the climb cooldown over, and either being in the air or holding W (`RagdollPawn.cs:2143-2146`). The face must be within 0.53 m of the chest (`:2010-2038`). A jump at a face with grab held latches on.

**While climbing**, the body is placed kinematically 0.23 m off the face.

| Move | Speed or cost | Source |
|---|---|---|
| Up / down / sideways | 1.2 / 1.6 / 0.9 m/s × piece climb | `asset:111-113`; `RagdollPawn.cs:2215-2217` |
| Stamina | 1 per second while moving, 0 while hanging still | `asset:115-116`; `:2165` |
| Wall lunge (Space) | 1 m in 0.3 s, 1.2 stamina, 0.4 s cooldown; not slowed for rooks | `asset:117-120`; `:2155-2164`, `:2218-2236` |
| Top-out | 0.45 s, only where the face ends below the chest | `asset:129`; `:2469-2525` |
| Corners | 0.4 s, with A/D | `:388`, `:2237-2249`, `:2290-2359` |
| Moving faces | the climber is carried, and keeps that speed when letting go | `RideWall`, `:2418-2451` |

A top-out also needs a floor within 1.5 m, at most 0.25 m above the chest, a 0.4 m landing inside the edge, and 0.9 m of headroom.

**What stops it:**
- letting go of grab (0.25 s cooldown) (`:2149-2153`);
- stamina running out: the pawn drops with a 1.2 s cooldown (`:2166-2171`);
- the face gone for more than 0.15 s: drops with 0.4 s cooldown (`:2204-2209`);
- climbing down onto a floor (`:2251-2257`);
- a knockdown;
- any `YardImpact` hit, which always lets go (`YardImpact.cs:178`; `RagdollPawn.cs:3392`);
- `ClimbPeel` (`ClimbPeel.cs:7-10`, `:61`).

Impacts from walls do not hurt a climber (`:3334`).

**Limits:**
- one full stamina bar climbs 9.6 m for a pawn, 6.7 m for a rook;
- empty to full takes 0.8 + 4 s.

A lunge-every-time climb is about 2.1 m/s at about 1.3 stamina per metre (computed). The comment at `:133` says a winded pawn cannot start a climb, but the code only checks stamina above 0 and the cooldown (`:2143`).

**How the clock tower doc arrived at its numbers.** It did not measure them. It read them from code (`DESIGN_v0.1.md:111-130`) and ran a flow model (`Tools/RoyalClockTower/clocktower_flow.py`, 300 rounds with estimated failure rates, `:287`). Rules it set:
- required climbs at most 55 % of a pawn's bar and 80 % of a rook's (`:134`);
- no way to climb down from a top (`:132`);
- a thin ledge sticking out cannot be climbed onto from below; a climb only tops out where its face ends (`:45`);
- a non-climbable band above a climbable one makes the hands let go (`:13`);
- rest stops placed between climbs.

The automatic check fires rays at faces that should and should not be climbable (`RoyalClockTowerValidation.cs:160-189`). The builder makes a climbable face by leaving `NoClimbSurface` off; the colour paint has no collider (`RoyalClockTowerBuilder.cs:185-186`, `:381-382`).

The user played it once (R781): five design changes, no complaint about how climbing itself works. No bot has ever climbed there.

**How the R725 vault prevents climbing:**
- Every solid gets `NoClimbSurface` (`RoyalVaultBuilder.cs:30-31`, `:136-155`).
- Check E3 (`RoyalVaultValidation.cs:24`, `:501-512`).
- `SectionValidator` treats every collider named "RV ..." as must-be-unclimbable (`SectionValidator.cs:27-28`, `:77-83`, `:111-116`).
- Check E14 requires every solid to be named "RV ", "Cue " or "Label " (`:38`, `:1060-1068`).
- The spec's reason: so a short jump onto a tower cannot turn into a climb (`SPEC_v2.md:1132`).

**Could a climbable vault block be the risky route? Yes, mechanically.** The clock tower (R780/R781) and course 01 are precedents. Course 01 had climbable faces with 0.8 m set-back ledges and pendulums sweeping across them, measured by `ObstacleSpan` face probes (`Course01v4Builder.Sections.cs:159-169`; `.Final.cs:35-50`).

A 4 m face would take (computed):
- pawn: about 3.3 s + 0.45 s and 3.3 stamina (42 %);
- rook: about 4.8 s + 0.45 s and 4.8 stamina (60 %);
- for comparison, walking a 4 m-high stair at a run takes about 5.1 s.

So the climb gains little time by itself. The time gain has to come from a shorter path.

What a climbable block would need:
1. A separate solid face object without `NoClimbSurface`, nearer to the pawn than any blocking face. It cannot be named "RV ...", or E3, E14 and the "RV " entry in `SectionValidator` must be changed.
2. A walkable top at least 0.65 m deep where the face ends.
3. Handholds drawn as grey pictures with no collider, so they stay grey and don't snag the climb.
4. `NoClimbSurface` kept on every other face.
5. A climb policy for the bots (grab + W, as in `LabAutoTest.ClimbMoves.cs:13-24`) and a face-ray check in validation.

Where the risk can come from:
- `ClimbPeel` strips;
- `VaultMover` drawers that slide out of the face (`RatchetStep`-style);
- a pendulum sweeping across the face;
- a pit beside it.

A fall of 4 m or less back onto the plaza does not knock the pawn down.

---

## C. Reusable components

**Rules that apply to all of them**
- Every pose is a pure function of `ObstacleClock` time. Moving parts subclass `Obstacle`, with only `Evaluate` to write (`Obstacle.cs:8-17`, `:38`). Riders read the motion through `IMovingSurface` (`IMovingSurface.cs:12-19`). Only the authority PC moves characters (`ObstacleClock.cs:21-26`). (HANDOFF rule 7.)
- Hits are queued and given in `FixedUpdate`, never inside a physics callback (HANDOFF rule 14).
- Vault builder rules (`RoyalVaultBuilder.cs:30-34`):
  - configure every mover on an inactive object;
  - no obstacle nested inside another;
  - no static floor under a mover;
  - only collider-less pictures ride on movers.
- Moving platforms: ramp time at least speed / 6, or riders get thrown off (`MovingPlatform.cs:16-17`).
- State-driven movers (`PushGate`, `TiltingPad`, imported `WeightedBridge`/`SpringPillar`) are offline-only or need network state. The vault check E11 forbids them (`RoyalVaultValidation.cs:35`).
- Section helpers:
  - `CourseFloor` marks walkable tops;
  - `ObstacleSpan` must cover the full path width, with floor or face probes (`ObstacleSpan.cs` header);
  - `IntendedGap` exempts a gap from the 1.5 m rule;
  - `ProgressPath`, `CourseCheckpoint`, and `KillVolume` / `FallDistanceRespawn`.

**Movers**

| Component | What it does | Key settings |
|---|---|---|
| `Spinner` | Constant rotation | axis, degrees/s (`Spinner.cs:14-24`) |
| `Pendulum` | Swing back and forth | axis, amplitude × sin(period) (`Pendulum.cs:16-27`) |
| `Oscillator` | Sine slide | (`:14`) |
| `MovingPlatform` | Travel with ramps and pauses, optional spin | (`:45-54`) |
| `OrbitPlatform` | Circular path | (`:25`) |
| `PhaseToggle` | Solid only during part of each cycle | (`:26`) |
| `VaultMover` | Any slide and/or turn from a `RoyalVaultRules` function; see-through while moving | Functions must be continuous; copy loop variables into lambdas (`VaultMover.cs:9-23`, `:43-51`) |
| `VaultPlate` | Floor plate hinged on its outer edge, inner edge lifts; slippery over 12°, pull 6 m/s² capped at 4 m/s | (`VaultPlate.cs:10-20`, `:28`, `:106-139`) |
| `TiltingWoodenBridge` | Long-side hinge or drawbridge-style end hinge | (`:22-53`) |
| `RatchetStep` | Block slides out 0.9 m, rises 2.5 m, 8 s cycle | (`:15-23`) |
| `RollingPlanet` | Rolling ball crossing, radius 2.2, dwell 1.2 s, crossing 6 s | (`:16-37`) |
| `LaunchPad` | Fixed arc, same throw for everyone with `sameThrow`, plain 1 g in flight | (`LaunchPad.cs:7-25`, `:88`; `RoyalVaultRules.cs:376-389`) |
| `RopeLine` | Grab, climb W/S, jump off with rope speed + 3.5 up | (`RopeLine.cs:7-17`, `:46`) |

**Surfaces**

| Component | What it does | Source |
|---|---|---|
| `VaultBeltSurface` | Belt speed from the clock, at any point of the box; safe only because the belts are NoClimb and covered on the sides | `VaultBeltSurface.cs:7-14`, `:24` |
| `ConveyorBeltSurface` | Constant speed along local x, only on the top band (the R685 fix) | `:17-31` |
| `ISpeedSurface` | Speed lane | `ISpeedSurface.cs:3-9` |
| `GrabOnlySurface` / `GrabHandle` | Grip and pull, never climb | |
| Backwards floor speed | At most 1.5 m/s (R518) | `RoyalVaultRules.cs:310-313` |

**Hits**

`YardImpact` is the shared hit shell (`YardImpact.cs:15-32`). Its defaults (`:40-100`):
- push 6 m/s + 0.6 × part speed + lift 2.5, capped at 13;
- knocks down from 3 m/s for 0.9 s; cooldown 0.7 s;
- 0.7 of the push along the part's motion; 0.6 of any push towards the way on is kept;
- knocked-down pawns pass through the part for 0.6 s (`ghostSeconds`).

Other options: `replaceSpeed`, `downPush`/`downBack`, `staggerCooldown`, `minSpeed`, `judgePart`, `lane`. It only hits when the face is coming at the pawn (`:335-388`). It is made with `YardKit.Shell` (`YardKit.cs:421`).

R725 settings that already work:

| Obstacle | Source |
|---|---|
| Hurdle | `RoyalVaultBuilder.Fork1.cs:146-201` |
| Bulkhead (shove only) | `:207-238` |
| Hammer | `.Hammers.cs:23-59` |
| Press crush | `.Fork2.cs:87-116` |
| Drawer | `:144-186` |

Other hit components:
- `VaultPressWave`: band-shaped shock; pawns in the air or standing on something are spared (`VaultPressWave.cs:9-27`, `:117-157`).
- `SlamChest` / `CargoSlam`: round shock of radius 6, wave 0.35 s, push 4 + lift 2, knockdown 1.3 s, crush push 6 (`CargoSlam.cs:17-60`). `LowerOnChains()` keeps the chains on and eases the drop (`:124-125`; `SlamChest.cs:237-240`). Its look uses coloured materials, so in the grey vault reuse its logic, not its look.
- `ClimbPeel`: pushes 2 m/s, makes the climber let go, no knockdown (`ClimbPeel.cs:17-22`).
- `RobotSweep`, `StableCharger` (charges across the way with warning), `ConveyorCrate`/`CargoConveyor` (loads on a 0.45 m belt), `StackRow`, `CraneCrate`, `RollingCargo`.
- `RollingSpawner`: rolled carpet you jump (stagger 6 + 1 up) or statue you dodge (knockdown 10 + 3 up).
- Water-garden spin bars: low bars 0.25–0.55 m with 4.5 m reach at 95–105°/s, to jump; a tall bar 0.1–1.2 m at 67.5°/s, to wait out. They are `ObstacleMotion` with `shove` off, pushing only by physics (`RoyalWaterGardenBuilder.Beats.cs:19-31`, `:69-113`; `RoyalWaterGardenBuilder.cs:146-158`).

**Cues:** `VaultCue` (Off / Go / Warn at 4 Hz / Stop: `VaultCue.cs:9-20`) and `VaultSlats` (belt stripes).

**Avoid:**
- `TimedGate`: opens once at the race start.
- The imported obstacles (`PendulumSwing`, `FloorPiston`, `CommandStampPress`, `ClosingBook` and others): tuned for capsule characters, often state-driven or tied to the library.

---

## D. Concept-art elements mapped to components

| Element | Existing fit | New work |
|---|---|---|
| Rising coin stacks | Static cylinders + `CourseFloor` + NoClimb (R725 towers, `Fork1.cs:49-67`). Moving stacks: `MovingPlatform` or `VaultMover` | Rules functions and builder only. Keep rises ≤ 0.5 m, gaps ≤ 1.5 m (0.85 m proven) |
| Gold bars on brackets | Static: no component. Timed (lifting/dropping bar, or swinging barrier): `VaultMover` + `YardImpact` with hurdle settings | Rules functions and builder. A bar spinning on its own axis would never trigger `YardImpact`, since its surface never moves towards the pawn |
| Vault-door bulkheads | R725 bulkhead: `VaultMover` slide + shove-only `YardImpact`. Hinged swing: `VaultMover` turn | None |
| Dial hammers | R725 hammer (`Spinner` about the axle across the walkway, which is already the dial's axis) or `Pendulum`, + `YardImpact` (knocks down from 2.5 m/s, max push 3.8, pushes straight back) | None. A head narrower than the walkway breaks the full-width (`ObstacleSpan`) rule unless the walkway narrows to match |
| Crown box on chains over a round medallion | `VaultMover` drop + `YardImpact` crush; chains and frame as grey pictures | A circular wave (port `SlamChest.Shock` or add a radius mode to `VaultPressWave`). The route must be funnelled across the medallion: plan A's round press was dodged sideways (`PAWN_RUSH_ROYAL_VAULT.md:101`) |
| Emerald belts beside the walkway | `VaultBeltSurface` / `ConveyorBeltSurface` / `ISpeedSurface` | Emerald loads that knock pawns off need a looping mover (like `ConveyorCrate`); `VaultMover` cannot loop because its function must be continuous |
| Tilting vault-door panels | Floor that flips riders off: `VaultPlate` / `TiltingWoodenBridge`. Doors closing over the walkway: `VaultMover` turn + `YardImpact` with pass-through | None |
| Climbable vault blocks | Built-in climbing; optional `ClimbPeel`, `RatchetStep`-style drawers, kinematic moving faces | Validator changes (E3, E14, "RV " rule), a face-ray check, a bot climb policy |
| Open arch | Static | Dropping the door removes its rules, test P5, bot logic and Core tests |
| Deep vault below | Pictures + `KillVolume` | None. Keep any visible floor more than 9 m down, or under a kill volume |
| Scales and chest on the terrace | Pictures | A working seesaw would be state-driven, which E11 forbids |

# General "eyes" for every Pawn Rush race: feasibility check (2026-12-17)

Question (JY, 12-17): can one general perception layer let the bot play any race map like a person, instead of one
hand-built model per map (GardenModel)? How long would it take? RL on the drums is paused (cloned body 5-14 % against
the rule body's 96 %), so this is the next direction to decide.

Method: read-only survey of the game code by three helpers, with key claims spot-checked. Nothing was run or changed.
Coverage figures are estimates from reading code, not measurements. Nothing here was seen by JY in Unity or Steam.

## Findings

1. One shared clock. `ObstacleClock.Now` (Assets/Scripts/Gameplay/Obstacles/ObstacleClock.cs) drives the obstacles and
   154 scripts read it. Every mover is deterministic: a pure function of the clock, sometimes plus the section seed.
2. The future pose is mostly private. 32 files subclass `Obstacle`, whose `Evaluate(time)` is protected abstract;
   `ObstacleMotion`'s is private (GardenModel's `Mover.At` already reads it by reflection). Some maps expose public pure
   queries: `RoyalVaultRules` (its header names bots as a customer), `StarPetal.Folded`, `IrisLeaf.CycleAt`,
   `MeteorShower.At`, `ClosingBook.Fold`, `BanquetWaltz.Pose`, `ClocheLift.Heights`, `RopeLine.Point`,
   `SortingYardRules`, `StackRow.TripAt`, `PendulumSwing.EvaluateAngle`, `KnightCavalryCharge.Evaluate`, `TurretVolleys`,
   `RoamingFleet.At`, `GiantChessReplay.Locate`.
3. Hazard kinds and what a generic eye can do:
   - Periodic movers (wheels, cranes, hoists, pendulums, vents, stamps, books, petals, irises, cannons, drawers, doors):
     learnable by watching the collider for one cycle, or exact through the formula. Generic.
   - Seeded "random" movers (carriages, rolling statues, chandelier rain, slam places, meteors, turret volleys, ramp
     coins): not learnable by watching, but each shows a warning (red strip, glowing hole, shadow, ring, laser line).
     Needs a warning reader per hazard kind, or the seed.
   - Ride / grab / hold actions (waiter trays, cloche lifts, queen collar, chandelier ropes, lifting wheel, hoists, push
     gates, timpani heads, conveyor carriage, jump pads): the eye sees them move; the bot must be told to board or grab.
   - Hidden answers (stair-hall glass squares, banquet loose chandelier, study typewriter keys): per-map hint.
   - Player-reactive parts (vault scales and guards, study door, chess start): per-map hint.
   - Technique spots (sprint jump + dive gaps, wind drift, chocolate flow, ball balance): per-map hint.
4. Share a generic eye would cover (helper estimates): carriage yard 55-60 %, stair hall ~65 %, banquet hall 40-45 %,
   war room ~75 %, study ~50 %, observatory ~65 %, vault ~50 % (~90 % if RoyalVaultRules is used), throne stair ~90 %
   (no hazards at all; it needs a finish-and-fight policy: a majority of the team on the gold circle for 1.5 s).
5. Easy way (R1055-R1059): only in the sections before a mini-game (slots 0 and 2). After a 5 s notice it changes
   speeds and shapes at runtime, so the eye must relearn the cycles then.
6. Hits all end in `IHitReceiver.ApplyHit` on the authority PC, with no shared event (`YardKit.HitGiven`,
   `RollingSpawner.Hit`, `ChandelierRain.Hit`, `ClosingBook.Crushed` are per map). The runner already hears falls and
   respawns (KillVolume, FallDistanceRespawn, WaterZone, Checkpoint events).
7. Bot side today: off the garden, RouteBot follows the section's ProgressPath and jumps at blocks, gaps and ledges; it
   does not react to moving hazards. The habit layer is not map-free yet: ~170 `GardenStage.` uses in SmartBot.cs and
   the Motor, Gait and Social partials; ~39 of 95 gait_fit keys and ~6 people_fit keys are garden-named.
8. Mini-games (10): all rule games (rope, capstan, paint, planks, bells, statues, tubs, sled, chess hunts, checks). Each
   needs its own small logic. Today the runner force-completes them (MiniGameStandIns).
9. Route bots per section (stage0_v0, older maps): banquet hall worst (median 781 s, 92.8 falls a pass), study and
   vault crossed only 38-39 % of passes, observatory 94 %; garden, yard and stair 100 % after long fall loops.

## Proposed plan (rough)

- Step 1 (~3 days): the eyes core. Watch the movers near the route and learn their cycles, read floors and gaps ahead,
  decide wait / go / jump / dive. Re-key the habit layer from garden stages to situations (waiting at a sweeper, on a
  moving floor, at a drop, near water). Test on the garden against the garden brain as the benchmark, then on one new
  map (war room or observatory).
- Step 2 (~0.5-1 day a map): per-map hints (ride and grab spots, hidden answers, technique gaps, warning readers), then
  batch measurements. 8 maps: about 1-1.5 weeks.
- Mini-games (optional, about 1 week): a small rule logic each; they can stay force-completed meanwhile.
- Total: races about 2 weeks; with mini-games about 3 weeks. Human-likeness reuses the fitted habits; JY's watching
  sets the pace.
- Scale from history: the garden model and the first pilot took about 1 day (12-05); the human-likeness tuning took
  the next 11 days.

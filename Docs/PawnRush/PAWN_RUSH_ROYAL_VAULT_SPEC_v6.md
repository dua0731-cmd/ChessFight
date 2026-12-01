# Royal Vault spec v6: one way through, bigger, gems, a coin bridge, a drawer gauntlet and the great scales

Build spec for the rework the user asked for on 2026-11-29 after playing v5 (R927) in Unity. It replaces the layout parts of
[spec v5](PAWN_RUSH_ROYAL_VAULT_SPEC_v5.md); what v6 does not mention stays as v5 built it (the code wins over v5's text).
Request tag for new comments: **R928**.

## 0. What the user asked (2026-11-29, with ten pictures: concept art and screenshots)

1. "'맵의 두번째 갈림길에서 오른쪽 길'과 … '첫번째 갈림길에서의 왼쪽길'을 없애고 재구성해." - fork 2's safe branch (bridge
   belt, crown press, leaves, stair 2, east gallery) and fork 1's safe branch (the low path: belt, bars, vault doors) go.
2. Coins (fork 1's right way): "코인 2열~3열 사이, 4열~5열 사이에 … 각기 다르게 생긴 '보석'이 왔다갔다 하면서 방해하는 모습으로
   바꾸어주고 기존에 5~6열에 있던 장애물은 6~7열 사이로 옮겨줘(이것도 보석으로 바꾸어서 만들어)."
3. The hammer walkway: "바닥을 코인 3개를 이어놓은 다리로 … 그 코인은 모두 지속적으로 회전하고 3개의 회전 속도가 모두 다르도록."
   Then the roof after the climb ("옆에서 '툭 튀어나오는 장애물' 구간"): "더 넓게 만들고 양쪽에 해당 장애물을 배치해. 그리고
   양쪽에서 바람방출기까지 달아서 고난이도로 재구성해봐."
4. Fork 3: "'거대한 저울'의 저울판을 뛰어넘으며 건너야 하는 코스로 … 거대한 저울판이 총 4개 있고 서로 가로-세로끼리에 존재하는
   저울들끼리 무게의 영향을 받아 오르내리도록 하고 플레이어들끼리의 몸싸움을 유도해."
5. "구간별로 사이즈를 전체적으로 키워줘. 지금 너무 맵의 전체 틀 크기에 비해 그 안의 길들의 크기가 너무 작아."
6. The minting line corridor (the picture taken from the ramp's top): "너무 재미도 없고 '왜 있는거지' 싶은 부분이야. 아예 없애든가
   다른 형태로 재구성해봐."

Standing rules (unchanged): grey box - one grey material, signals only on `Cue …` objects, signs `Label …`, no decorative
colour (gems are grey shapes that differ in shape); every number in `RoyalVaultRules`; motion is a pure function of
`ObstacleClock` - **except the great scales**, which the user wants moved by weight: a `StateDrivenMover:` (HANDOFF rule 7)
sent by the host as an `ISectionNetPart` (the pattern of `TiltingPad`, `WeightedBridge`); hits only on
`ObstacleClock.Authority`; the vault stays a draft (slot 5 `drafts`), no protocol change; about 2:30 for a person (bot
median 115-140 s, leader 85-105 s); judge by bots on the test copy; commit locally only.

## 1. The course (one way, no forks)

Frame: +z the way on, entry (0, 0, 0). **Hall x -13..13** (was -22..26), `SouthWallZ1` 0.6, north wall at `NorthWallZ0`
153.5 with the mint hall's mouth |x| <= 8; mint hall and corridor as v5 (half 8 and 6). Tiers: Ground 0, Gallery 4, Roof 8,
Terrace 6, **Finale 8** (the old Mint tier; `ExitY` 8). No `RoofHigh`, no old `Finale` 12.

| # | Beat (key · HUD label) | z | y | What it is |
|---|---|---|---|---|
| A | forecourt · "0 앞뜰" | 0.6..18 | 0 | full hall width; CP0 (0, 0, 9) |
| B | coins · "1 금화 더미와 보석" | 18..60.65 | 0.5..3.5 | two lanes of coin stacks, pistons on rows 5-7, three gem pendulums; CP1 on the rest pair (row 4) |
| C | j1 · "쉼터" | 60.65..66.65 | 4 | regroup slab x -8..8; CP2 (0, 4, 63.65) |
| D | bridge · "2 금화 다리와 망치" | 66.65..94.85 | 4 | three turning coins Ø9, two dial hammers at their seams |
| E | climb · "3 서랍장 벽" | 94.85..100.85 | 4 -> 8 | landing x -6..6 (CP3 (0, 4, 97.5)), climb face x -5..5, five files |
| F | roof · "3 서랍과 바람" | 100.85..124 | 8 | apron (CP4), then the gauntlet: drawers from both sides, wind jets from both sides |
| G | terrace · "저울 앞" | 124..132 | 6 | 2 m drop onto the regroup slab x -9..9; CP5 (0, 6, 128) |
| H | scales · "4 거대한 저울" | 132..147.5 | 6 +-0.5 | four pans Ø6.5 in a 2 x 2, moved by their riders' weight |
| I | mintlanding · "조폐소 마루" | 147.5..153.5 | 6 | slab x -9..9; CP6 (0, 6, 150.5) |
| J | ramp · "5 금화 비탈길" | 153.5..165.5 | 6 -> 8 | v5's coin chute ramp and rolls, moved |
| K | balcony · "5 원형 금고문" | 165.5..172.0 | 8 | ramp top x -8..8 (CP7 (0, 8, 168.25)), the door wall z 171.0..172.0 |
| L | board · "5 체스 함정판" | 172.0..184.0 | 8 | v5's board, moved; its kill volume y 3..4 |
| M | runout · "6 7랭크 아치" | 184.0..200.0 | 8 | arch z 195.4..196.0, exit **(0, 8, 200)** |

Checkpoints CP0..CP7 (the round makes them 400..407), all shared, numbers rise along the one way. Kill volumes: the pit
(the hall's footprint and on under the mint hall to the board, y -8..-4), the board's own (y Finale-5..Finale-4), the catch
far below. Progress route: one polyline up the middle (east coin lane, the coins' centres, the climb's vertical leg, the
walk, the drop's vertical leg, the scales' spine as an `IntendedGap`, ramp, doorway x 0, the board on file e, exit); every
leg named by its beat.

Removed: the low path (belt, bars V02', vault doors V03', stair 1, J1's wing), the bridge belt, the court and crown press
V05, the strip's leaves V09' and belt, landing 2, stair 2, the east gallery and its rolls, the hop, V2, the chest and the
slot wall, the chandeliers V16, the carts V17, the stamps V18, the pan lift V19, the scales beam picture, the fork models.
Components that only they used go too if nothing else in the repo uses them: `VaultPlate`, `VaultPressWave`,
`VaultBeltSurface`, `VaultSlats`, `VaultTipDeck` (with their .meta files). Kept: `VaultMover`, `VaultCue`,
`VaultDrawerPunch`, `YardImpact`, `RollingSpawner` (shared).

## 2. Coins and gems (B)

- Lanes at x +-3.2 (`TowerLaneX`); `TowerGap` 0.85, `TowerStep` 0.5 as now; diameters **{5.4, 5.1, 4.8, 7.5, 4.5, 4.35, 4.2}**
  (x 1.5; the rest pair row 4: two Ø7.5 stacks 6.4 apart, a 3.9 m neck at x 0). Row centres follow `TowerZ` from the
  forecourt's edge 18: 21.55, 27.65, 33.45, 40.45, 47.3, 52.575, 57.7; J1's edge 60.65. Take-off and landing openings
  recomputed for the king's reach as now.
- Pistons on rows 5..7 as now (0.35 m, 4 s, a row 1 s on, the east lane 2 s on).
- **Gems (V14', replacing the key):** three pendulums on the middle line x 0, each over the middle of a gap between rows
  (z = `TowerFarZ(k)` + `TowerGap`/2), swinging about z across both lanes: angle = `GemAmplitude`·sin(2π(t + `GemPhase[i]`)/`GemPeriod[i]`).
  A rigid shaft `GemShaft` 8 m, amplitude 40°; the pivot's height puts the gem's centre `GemOverTop` 0.75 m over the higher
  row's top where it crosses a lane line.

| Gem | Gap | z | Shape (grey, NoClimb convex solid) | Period |
|---|---|---|---|---|
| G1 "ruby" | rows 2-3 | 30.625 | brilliant cut: a wide crown cone over a pointed pavilion, Ø1.5, 1.6 tall | 3.4 s |
| G2 "emerald" | rows 4-5 | 44.625 | emerald cut: a chamfered slab 1.8 wide, 1.3 tall | 4.0 s |
| G3 "diamond" | rows 6-7 | 55.175 | octahedron 1.5 across, 1.5 tall (the old key's place moved one gap on) | 4.0 s |

  All at most 0.6 deep along z. Hit as the key's (one shell a gem, push 6 along its swing, lift 1.5, knockdown 1 s). Lane
  lamps as the key's on the take-off row's far edge of each lane (rows 2, 4, 6; row 6's ride its piston). Chains, hook and
  setting are pictures.
- Timing (Core test): for G2 and G3 choose `GemPhase` so that in each lane every 4 s there is a window of at least 0.8 s in
  which the piston hop is OK and the gem stays clear of that lane for the hop; G1 gives each lane a clear window of at least
  1.0 s every period. Print the windows.

## 3. The coin bridge and the hammers (D)

- Three coins "RV bridge coin 1..3": Ø9 (`BridgeCoinDiameter`), 1 m thick, tops at Gallery, centres on x 0 at z **71.45,
  80.75, 90.05**; rims 0.3 m apart (`BridgeSeam`) from J1's edge, from each other and from the landing. Each a `VaultMover`
  turning about +y, degrees = Wrap(`BridgeCoinSpeed[i]`·t, 360) with speeds **{+12, -18, +26} deg/s** (rims 0.94, 1.41,
  2.04 m/s): all turn all the time, each at its own speed, neighbours opposite ways. CourseFloor, NoClimb, no rails. A gear
  and a pillar under each and chains between them are pictures. Core test: the seam gap at |x| <= 2 is at most 1.3 m.
- J1's north edge and the landing's south edge are open only for |x| <= 2.5 (the seam's crossing width), railed beyond.
- Hammers V04: mechanism and numbers as now, axles over the two seams: `HammerAxleZ` {76.1, 85.4}, `HammerAxleX` 0. The rest
  cell between them is coin 2, which turns. A hit throws off the bridge (pit, CP2). The floor turns, so the warning is on
  lamps by each axle's posts (no floor patch).

## 4. The climb (E) and the roof gauntlet (F)

- Landing slab x -6..6, z 94.85..100.85 at Gallery, railed W and E. Climb face at z 100.85: `FaceX0`/`X1` -5/5, **five
  files** (`ClimbFileX` -4, -2, 0, 2, 4), everything else of V13 as now (band, drawers, lamps, `VaultDrawerPunch` per file).
- Roof at 8: apron x -5..5, z 100.85..103 (CP4 covers it, spots at z 102), then the walk **x -3..3** to z 124 on the vault
  block (solid from `VaultBlockBottom` up). Cells 3 m long with 1 m joints (railed both sides), from z 104:

| Cell | z | West side | East side |
|---|---|---|---|
| D1 | 104..107 | cabinet, its drawer shoots +x | open edge |
| W1 | 108..111 | open edge | wind jet, blows -x |
| D2 | 112..115 | open edge | cabinet, its drawer shoots -x |
| W2 | 116..119 | wind jet, blows +x | open edge |
| D3 | 120..123 | cabinet, its drawer shoots +x | open edge |

- Drawers V08 (mechanism as now): `DrawerLong` 2.6 along z, travel = the walk's width 6 (to the far edge, never past it),
  out 1.4 s, hold 0.4, back 1.4, rest 2.4 (cycle 5.6), phases {0, 1.9, 3.7}; a sweep knocks down and carries the body off
  the open edge (pit, CP4). Cabinets 6.5 m deep (x 3..9.5 or -9.5..-3), 3.5 m tall, on piers; lamps by each drawer as now.
- **Wind jets V21 (new, `VaultWindJet`):** a wall 0.6 thick, 3 m tall on the cell's side with a nozzle picture; its box is
  the cell x the walk's width x 2.5 m tall. Cycle `WindCycle` 4.4 s: idle 2.1, warning 0.7, blowing 1.6; phases {0, 2.2}.
  While blowing, the authority carries every character in the box across the walk at `WindDrift` 3.2 m/s (x1.2 in the
  air) through `ImportedObstacleActor.Blow` (else `Accelerate`): off the open edge unless they lean into it or cross while
  it is idle. Cue: the nozzle's lamp (Warn, then Stop) and streak pictures shown while it blows.
- North edge z 124 open: a 2 m drop onto the terrace.

## 5. The terrace (G) and the great scales (H)

- Terrace slab x -9..9, z 124..132 at 6, railed W, E and S (but under the walk's end); its north edge open only at the two
  launch lips |x -+ 3.75| <= 1.6 (the mint landing's south edge the same).
- **Scales V22 (new, `VaultScales` + four pans):** round decks Ø6.5 (`ScalePanDiameter`), 0.4 thick, centres x +-3.75, z
  136.05 (south row) and 143.45 (north row): 0.8 m from the terrace, 0.9 m between rows, 1.0 m between columns, 0.8 m to
  the mint landing (a round rim: 0.3 m more 1.4 m off a pan's middle line); level top = Terrace. No rails. A NoClimb post
  Ø1.0 at (0, 139.75); cross beam, chains, hooks are
  pictures that tilt with the state. Gold rims and lips are static cues.
- State: roll R and pitch P in -1..1. Pan (c, n), c = -1 west / +1 east, n = -1 south / +1 north:
  top = Terrace - `ScaleArm`·(c·R + n·P), `ScaleArm` 0.25 - a pan sinks when its side is heavier; pans in the same row or
  column move against each other, the diagonal one the most (+-0.5 m at most).
- Targets: R* = clamp(`ScaleGain`·(wE - wW) + `ScaleSway`·sin(2πt/7.0), -1, 1), P* = clamp(`ScaleGain`·(wN - wS) +
  `ScaleSway`·sin(2πt/5.5 + π/2), -1, 1), with w the riders on that side's pans (1 each), `ScaleGain` 0.5, `ScaleSway`
  0.35 (the empty scales rock gently on the clock, so one player alone still meets moving pans).
- Dynamics (authority, each FixedUpdate, pure Core function `ScaleStep`): a'' = ω²(a* - a) - 2ζω·a', ω 3.0 rad/s, ζ 0.45,
  a clamped to +-1 (speed zeroed at a stop).
- Riders: characters grounded over a deck (an overlap box over it, `ImportedObstacleActor.Grounded`).
- Net: `ISectionNetPart`, 4 bytes (R and P, 16 bits each over -1..1); the others ease to the host's values. The class
  comment says `StateDrivenMover:`. Each pan is a kinematic body moved by `MovePosition` and an `IMovingSurface`.
- Always crossable (Core test): neighbouring pans differ at most 0.5 m, a ledge and a pan at most 0.5 m; gaps at most
  1.3 m within 1.4 m of a pan's middle line (ledge) and within 1 m of it (pan to pan). A fall goes to the pit (CP5).

## 6. The mint and the finale (I-M)

- Mint landing x -9..9, z 147.5..153.5 at 6 (rails W, E; north = the hall's north wall beside the mouth, railed beside the
  ramp's mouth inside it).
- Ramp x -4..4, z 153.5..165.5, 6 -> 8 with its rolls (v5 numbers; holes by the top, grate by the foot).
- Balcony = the ramp's top, x -8..8, z 165.5..171.0 at 8 (the pits beside the ramp railed).
- Round door V10' in the wall z 171.0..172.0 as v5, with **`DoorCentreAbove` 1.2**: the floor cuts the round opening, the
  sill is flat for |x| <= 2.08 (v5: 0.48). Passable while the disc's rim is `BodyHalf` past the middle line at every body
  height: `DoorPassHeight` = min(`DoorCentreAbove`, `HammerBodyTop`), `DoorPassWidth` = the opening's half chord there +
  `BodyHalf`. The disc's bottom runs under the floor inside the sill and the wall's foot (R725 did the same).
- Board V20 as v5 at z 172.0..184.0, y 8; runout to 195.4, arch to 196.0, exit (0, 8, 200). Both prefabs' `exit:` lines follow.
- No minting line, no pan lift, no scale room.

## 7. Validation and bots

- Validator: keep E0-E16 / P1-P16's scheme; drop the checks of removed devices; add - gems (as the key's, three), bridge
  coins (pose against the Rules at sampled clocks, seam gaps, hammers over the seams), the gauntlet (open edges and rails by
  cell, drawers from both sides, each jet's cue and a trial: a body in a blowing cell goes off the open edge, one in an idle
  cell stays), the scales (level pose; a test hook that sets the riders: the pans settle where `ScaleStep` says; bounds;
  WriteNet/ReadNet round trip), the finale at 8, the doorway's flat sill.
- Bots: one route. Controllers kept and adapted: coins with pistons and three gems, hammers on turning coins (hold against
  the turn), climb (five files), roof drawers from both sides; new: wind cells (cross while idle, the Run blind), the drop,
  the scales (hop when the next top is within reach, wait otherwise), then ramp, door, board as now. Probes: walk, coins,
  bridge, climb, roof, scales, finale, full.
- Acceptance (written before running): stuck / flung / pinned / unrecovered / Play errors 0; through >= 95 %; full: leader
  85-105 s, finisher median 115-140 s. Coins: Jumper falls 10-35 %, Run >= 40 %. Gems: Jumper knocked <= 15 %, Run >= 30 %.
  Bridge: Jumper falls <= 15 %, Run >= 40 %. Roof: Jumper falls <= 20 %, Run >= 50 %. Scales (alone and twelve together):
  Jumper falls <= 15 %, Run 20-60 %, nobody stalled longer than 20 s. Ramp, door, board as v5.

## 8. Build order

Rules and Core tests -> builder and components (first the hall, coins, gems, bridge, climb, roof; then terrace, scales,
mint, finale, course, cues) -> validator and bots -> Unity copy checks and bot runs -> tune -> docs, local commit.
House rules as v5 §8 (no Unity, no commits by builders, LF, mkmeta for new files, English comments, report deviations).

## 9. What was built, and where it differs from this spec (R928, 2026-11-29; R929, 11-30)

Built as §1-§7 say unless listed here; the code wins, every number is `RoyalVaultRules`'. From the step hand-offs
(Rules, two builders, validator, bots), the lead's fixes after them and the change after the first build (below).
Nothing here was run by a person; the copy checks and the bot runs (bot proxies) are reported in [the vault
doc](PAWN_RUSH_ROYAL_VAULT.md) §5 and §7.3, their reports in `Checks/RoyalVaultRework_2026-11-25/v6/` (R929's in `v7/`).
The R929 change (the last part of this section) made the bridge's floors gold coins on shared stop-and-go slots, sped up
the hammers, rebuilt the climb face as 7 x 5 random drawers and raised everything after it by 1.6 m; where it changes a
line below, that line is R928's history.

The change after the first build (the user, 2026-11-29)
- The request, verbatim: "4개의 저울판이 너무 가까이 붙어있어. 유저가 점프+슬라이딩을 통해서만 각각의 저울판을 건널 수 있는
  너비로 수정해줘." (the pans are too close; make them so far apart that a player can cross from pan to pan only by a jump
  and a slide, i.e. the dive).
- **`ScaleGap` 3.3 m on every middle line of the scales** - the terrace to a south pan, a column's two pans, a row's two
  pans, a north pan to the mint landing (§5 had 0.8 / 0.9 / 1.0 / 0.8 m). Pans at x -+4.9 (`ScalePanX` = radius +
  `ScaleGap` / 2), z 138.55 / 148.35, the post at (0, 143.45); off the middle lines the round rims make the gaps wider
  (about 3.62 m 1 m off a line, 3.72 m at a lip's end).
- The chasm runs z 132..154.9 (`ChasmZ1` is derived from the scales) and everything north of it moved 7.4 m and is
  derived from it: mint landing 154.9..160.9 (CP6 z 157.9), `NorthWallZ0` 160.9, ramp 160.9..172.9 (holes z 172.5, grate
  z 161.3), balcony 172.9..178.4 (CP7 z 175.65), door wall 178.4..179.4 (`DoorZ` 178.9), board 179.4..191.4, runout from
  191.4, arch 202.8..203.4, **exit (0, 8, 207.4)** (R929: y 9.6) - both prefabs' `exit:` lines too. The route is about
  215.3 m (R929: 216.9 m). §1's table and §6 hold the old numbers north of the terrace.
- The Rules model the Pawn Rush dive (mirroring `PawnRushPhysicsParams` and `RagdollPawn.Dive`): `DiveBoost` 3,
  `DiveLift` 2.2, `DiveMaxSpeed` 8, `DiveAfter` 0.2 s, `DiveChest` 0.4 m; `JumpReach(rise, v)` (a jump alone),
  `JumpDiveReach(rise, v, after)` (closed form), `ScaleDiveReach` (hips + chest), `ScaleDiveOk`. Removed:
  `ScaleHopMax`, `ScaleLedgeHopHalf`, `ScaleRowHopHalf`, `ScaleColumnHopHalf` (so the first Rules item below is history).
- Reach onto -0.5 / 0 / +0.5 m (Core NOTE): a jump alone at a sprint 2.79 / 2.48 / 2.07 m - always short of 3.3; a jump
  and a dive: king run 3.94 / 3.54 / 3.01, run 4.36 / 3.91 / 3.33, king sprint 4.67 / 4.20 / 3.57, sprint 5.27 / 4.73 /
  4.03 m. Every hop of the scales is a jump and a dive; a pan standing high asks for the sprint too (the king's at
  least). The careful-run model is 100.6 s at 2.5 m/s (93.2..109.4), 123.9 s at 2.0, 79.6 s at 3.6; the scales beat 9.2
  s at a run (R929: 116.3 s at a run, below).
- Core tests: the scales, layout and board tests follow (still 17 vault tests; Core 242 + 148 sessions pass).
- Validator: E5's scales lines check every gap against a sprint's jump and dive onto the worst step (`ScaleDiveReach`,
  4.03 m) and lie outside the 1.5 m rule; the lip-end lines run at `ScaleLipHalf` - 0.1 (the lip's end is a rail's).
- Bots: every scales hop is a jump and a dive - Shove (the left click) pressed `DiveDelay` after the take-off: for the
  careful bots the latest dive that still lands the chest `DiveSpare` 0.3 m past the far edge, never later than 0.5 s;
  for the Run `DiveAfter` 0.2 s. Both careful policies time the scales at the sprint; `RunUp` 0.8 -> 1.5 m. New probe
  `scalesjump` (`Tools/Run-RoyalVault.ps1 -Beat scalesjump`): the same bots jumping without the dive, accepted when no hop
  comes down on the next pan (measured: 0 of 53).
- **A shared pawn fix the bots found** (`Assets/Scripts/RagdollLab/RagdollPawn.cs`, the Pawn Rush dive): a dive that came
  to rest across an edge - its chest on the floor, its hips over the drop - found no floor under the hips, counted as aloft
  for ever and lay frozen (a bot for 60 s at the mint landing's edge). Now a dive stuck still for `DiveStuckTime` (0.3 s)
  gets up even when "aloft" (standing on the edge or falling off it). It also concerns the grand stair hall's dive gaps
  (PITFALLS #121; not checked by a person).

Rules
- **`ScaleColumnHopHalf` 0.95, not 1 m** (§5 "gaps at most 1.3 m ... within 1 m of it (pan to pan)"; superseded by the
  3.3 m dive gaps above, the constant is gone). That held between a column's two pans (0.9 m apart: 1.215 m at 1 m off the
  line), not between a row's two pans (1.0 m apart: 1.315 m at 1 m; 1.3 m is reached at 0.976 m); `ScaleRowHopHalf` stayed
  1.0 and `ScaleLedgeHopHalf` 1.4 (1.117 m).
- **`GemPhase` {0, 1.85, 0}** (§2 left the phases open): "the gem passes, then go" - each gem sweeps back over a lane early
  in that lane's piston window and stays away to its end. Emerald and diamond: 1.27 s at a run on both lanes (asked
  >= 0.8 s; 1.24 / 1.25 s at the king's 2.0 m/s), out of the pistons' own 1.82 s (rows 4->5) and 2.13 s (6->7). Ruby: a
  lane clear for a run hop 1.52 s of its 3.4 s (asked >= 1.0 s; least over the paces 1.38 s). Alternatives measured by the
  Rules step: {2.4, 0.7} (the gems would cost a careful player nothing) and {1.4, 3.55} (at the 0.8 s floor). The Core
  test pins 1.27 +-0.02 s.
- **`ClimbPhase` {0, 1.6, 3.2, 0, 1.6}** (gone in R929: every cell punches in hashed slots of its own) for the five
  files (§4 "everything else as now": still 1.6 s apart): file k is in step with file k - 3, so neighbours are never out
  together but two files can be out at once (v5's three: one). Evenly spread phases {0, 1.6, 3.2, 0.8, 2.4} would free a
  file sooner; not chosen.
- **`DialX` -5.5, not -4** (changed by the south builder): v5's formula (the head's west end - 0.8) hung the dial picture
  over the coins' west parts 1.5-2 m above them. Now `BridgeCoinX - BridgeCoinDiameter / 2 - 1`, a metre outside the rims;
  the hammer posts stand outside it at x -+6.45, 3.03 m clear of every rim. The hammers' Core test pins it.
- Heights over the finale's floor kept from v5 as the floor came down from 12 to 8: `MintHallTop` 16, `BoardWallTop` 14,
  `RunoutWallTop` 15.5, the arch's lintel y 14..15.5 (R929, the floor at 9.6: 17.6, 15.6, 17.1 and 15.6..17.1 - `Finale`
  plus 8, 6 and 7.5). `EntryReachHalf` 13 (the hall is -+13); J1's crown circle Ø5 (the slab is 6 m deep).
- Openings recomputed for the king (onto +0.5 m it carries 1.149 m): `TowerTakeoffHalf` 1.2, `J1LandingHalf` 1.05; every
  row-to-row hop is within the king's reach 0.75 m either side of the lane line (v5: 0.5 m). CP1's box 12.8 x 3.9 m (v5's
  8.8 x 2.36 scaled to the Ø7.5 rest pair), inside both tops and the 3.91 m neck.
- Beat boxes take their hall's full width and tile z, so a pawn knocked sideways still counts to the beat it left; the
  climb's box runs 0.6 m past the face up to y 8.6 (a climber topping out; R929: 10.2, `FaceTop` + 0.6). The route's
  drop leg stands 0.6 m past the walk's edge (P18/P19 at z 124.6); the spine leg P20-P21 is named by the scales' beat.
- Door: `DoorPassWidth` 2.7 (the opening's half chord 1.2 m up + `BodyHalf`; a property now), passable 4.86 s of 10;
  `DoorSillHalf` 2.078 added.
- `ScaleStep` zeroes only a speed into a stop (one away from it is kept).
- Named for numbers the spec gives in words: `BridgeHopHalf` 2 / `BridgeHopMax` 1.3, `ScaleRiseMax` 0.5 (= 2 `ScaleArm`),
  `ScaleLipHalf` 1.6, `WindWallThick` 0.6, `WindWallTall` 3, `CabinetDeep` 6.5, `CabinetTall` 3.5, `RoofCellLong` 3,
  `RoofJoint` 1, `GauntletZ0` 104, `KingLevelReach` 1.379 (`ScaleHopMax` 1.3 too, until the dive gaps removed it). New
  queries for the bots and the model: `DrawerBlocked`, `DrawerSafeToCross`, `DrawerPassLong`, `WindSafeToCross`,
  `WindPassLong`, `ScaleHopOk`, and with the dive gaps `ScaleDiveReach` / `ScaleDiveOk`.
- v5's fork models are gone; `CarefulRunSeconds` (one careful clean run alone, beat by beat) and `CoinsCarefulSeconds`
  take their place in the Core tests and the bot report (the test holds 95..125 s at a run; it is 100.6 s with the dive
  gaps, 97.2 s before them).
- Core tests: 17 vault tests (23 in v5).

Builders
- **The hammers' spans stand on static roots** ("RV span hammer 1 / 2" on the coin before each seam, 0.2 m south of the
  hanging head's footprint: z 74.8 / 84.1), not on the hammers' roots: the axles now stand over the seams, where there is no
  floor, and SectionValidator would find none under a span on the root. On that line the coin's half chord (3.005 m) is
  still inside the head's 3.2 m; the builder logs an error if that stops holding.
- **Two spans for the wind jets** (across the walk at each jet's cell's middle), which the plan did not list: their boxes
  take the walk's whole width, as the drawers' sweeps do. Ten spans in all.
- **No spans on moving floors** (piston rows, bridge coins, scale pans, board tiles) **or on the gems**, as v5: a span on a
  floor's root hides that floor from the validator's rays.
- **The door's whole sill:** no slot is cut in the floor. The sill is one slab across the opening's full width (x -+2.4)
  and the kinematic disc runs through it and the wall's foot, as R725's did (a real slot would be a 0.4 m gap to step over
  when the door is open). Flat for |x| <= 2.10 m as built (`DoorSillHalf` 2.078), the opening's lowest polygon sides rising
  beside it; the polygon sides wholly under the floor are left out.
- **The coins' markings are Ink, not gold:** Ink is the vault's mark for a floor's own travel (v5's belt slats), gold
  means an edge or a top to land on. A gold rim round each coin's top was added (as on the fixed stacks and the pans).
  The marks: 16 dashes, a hub, one hand and chevrons pointing the turn, one, two or three a group by the coin's rank of
  speed. R929 removed the marks - a coin that stops and turns either way tells nothing by them; a lamp on each coin
  tells instead - and gave the coins a gold coin's relief.
- **Cabinet end lamps** ("Cue roof drawer lamp 1..3", `DrawerCue`) on both ends of each cabinet, facing the joints: the
  drawer's face lamp lies along the walk and is seen edge-on from the joint before the cell. The wind lamps likewise have a
  plate on each end of the wall besides a disc in each nozzle. The end plates sit at y 9.45..10.85, over the joints' rail
  caps.
- The wind walls (y 3..11) and their 2.4 m housings are solid from `VaultBlockBottom`, one NoClimb mass down to the block's
  bottom like the cabinets' plinths; the wall's face on the walk is as planned.
- The climb landing is railed beside the face (5 < |x| < 6, where the spec was silent) and the face has NoClimb cheeks
  at its ends (x -+5..5.3, y 4..7; R929: 4..8.6): the landing is a metre wider than the face either side, and a side
  climb up a plate's 0.2 m end would dodge the punches. The apron's W/E rails stand on the cheeks.
- The bridge's chains are static pictures under the seams (between the pillars), not a drive chain; the gears and spindles
  ride the coins.
- The scales: only the yoke (an X of four arms on the post, y 14; R929: 15.6) tilts, set from the pans' drawn heights;
  each pan's four hangers (to a hook 7.34 m over its middle), shackles and band ride the pan. The pans' and the coins'
  colliders are their 96-sided picture meshes, not `YardKit.Cylinder`'s 20 sides (4-5.5 cm inside the rim, widening the
  off-line gaps).
- The gems' hit: `YardImpact` judges facing by its `solid` box's nearest face, so each gem's shell (its own mesh grown 0.1 m)
  judges by a thin trigger plate through the stone's middle, on an object of its own ("RV gem <name> (hit) side"), with the
  stone in `alsoSolid` and `judgePart` on. The gantry over each pivot is a wall-to-wall picture beam without posts (a struck
  pawn flies along the swing).
- Signs: the door's and the board's beat signs stand on the door wall over the lamps, where everybody waits, not where the
  board begins; the terrace's "저울 앞" stands over the scales' two signs on their line at z 131.4 (from the terrace's
  middle the near sign covered them; moved by the lead). 26 signs.
- The balcony is a 1 m slab over the open pit (v5's was a block). The mint hall's deep floor and the piers under the ramp
  and the balcony are built in the north partials (the main file's deep vault ends at the north wall).
- The vault block's two NoClimb pieces stop at y 7 under the slabs (apron, walk) to 8, so their sides are the block for
  y 3..7 and the slab for 7..8 (R929: 3..8.6 and 8.6..9.6).
- Files: the builder partials Fork1 -> Coins and Walkway -> Bridge (renamed with their .meta), Court and Strip deleted,
  Roof new; `VaultPlate`, `VaultPressWave`, `VaultBeltSurface`, `VaultSlats`, `VaultTipDeck` deleted with their .meta;
  new `VaultWindJet`, `VaultScales`, `VaultScalePan`. Both prefabs stayed LF (`.gitattributes` unity-yaml), a one-line
  diff each (`exit: {x: 0, y: 8, z: 207.4}` since the dive gaps, `y: 9.6` since R929; `z: 200` before them).

Validator and bots
- The validator keeps the E0-E16 / P1-P16 scheme and gives the removed devices' numbers to v6's: P4 the bridge's coins, P5
  the gems, P6 the wind jets, P7 the wind trials, P12 the scales' trials, P13 the scales' net round trip, P15 the roof
  drawers. Its ground probe takes a hit on a face that does not look up as no floor (a ray grazing a turning coin's rim read
  its foot 1 m down; the lead's fix), and its face ray at the hall's north wall from the mint landing runs at x
  `MintLandingX0` + 0.2, west of the mint hall's west wall on the same line.
- The wind trials use capsule probes, which `ImportedObstacleActor` never finds grounded: the jets carry them at the air
  speed (3.84 m/s), not a pawn's 3.2 m/s. The scales' net checks read `VaultScales`' private fields by reflection.
- **No `walk` probe** (§7 lists it): with one way it was the same run as `full`. The probes are coins, bridge, climb, roof,
  scales, scalesjump (added with the dive gaps), finale and full (`Tools/Run-RoyalVault.ps1 -Beat`).
- §7's scales line "Run 20-60 %" was written for the 0.8-1.0 m gaps; with the 3.3 m dive gaps the blind Run fell 75 % with
  twelve together and 0 % alone (seed 23) - to be judged again after the user plays it.
- Kept besides §7's acceptance lines: the climb's R927 lines (Run punched 25-50 %, Jumper <= 10 %, latch to standing on
  the roof 3.4-5 s - R929: 4.53-6.91 s for the 5.6 m face, failed top-outs 0), the quiet floors' hits and falls 0
  (forecourt, j1, terrace, mintlanding, runout), ramp, door and board as v5, and `mix`'s piece lines.
- The bridge's careful timing walks the coins against their carry (the plain v5 timing sends the Jumper into zone 2 about
  0.4 s late); the careful bots wait for hammer 1 at front places east of the middle line and for hammer 2 in the rest cell
  west of it. Every bot hops the bridge's four gaps.
- **The Run's 100 % piston failure:** the Rules' model still says a blind runner meets a failing hop on rows 5..7 in 100 %
  of the crossings (spec v5 3.1 expected about 78 %; the 0.45 m rule is stricter than the physics), so the coins' Run line
  (>= 40 % falling) is judged by the bots, not by the model.

Consequences of this spec's own numbers (kept; for the runs and the user to judge)
- The rest cell between the hammers' zones is 2.35 m (v5 5.05 m), the middle of coin 2, which turns; chaining both zones
  takes 4.0 m/s (R929, the hammers at 76 deg/s: 5.1 m/s).
- The king (2.0 m/s) cannot hold its place at coin 3's rim (2.04 m/s; R929: on no turning rim, 2.36..4.71 m/s); a seam
  is within the king's level hop (1.379 m) only within 2.13 m of the middle line.
- The gems are faster than v5's key (6.6 m/s at the bottom): 10.3 / 8.8 m/s at the bottom, 7.6 / 6.5 m/s at a lane's line.
- A blow carries 5.12 m of the 6 m walk, so a body within 0.88 m of the jet's wall stays on; a sprinter holds on the floor
  but not in the air (3.84 m/s).
- Steady walkers pass all five roof cells without stopping from 0-1.7 % of the start times (the drawers alone 27 / 21 % at
  2.0 / 2.5 m/s).
- The careful model is 100.6 s at a run and 79.6 s at a sprint (with the dive gaps), under the bot targets (median
  115-140 s, leader 85-105 s): it has no carry, rolls, waits at the scales or other players. The bots came in inside the
  targets (`full` seeds 7 / 23: median 118.6 / 127.5 s, leaders 88-102 s; the vault doc §7.3). R929: the model 116.3 s
  at a run and 86.6 s at a sprint, the bots' median 155.3 / 150.0 s - over the targets (the R929 part below).
- With the stamina out (a run's pace only), the bots' own reckoning gives a careful Jumper (0.1 m margin of rise) the hops
  south pan -> north pan and north pan -> mint landing 0 % of the time (24 % / 10 % at no margin): the scales want the
  sprint's stamina kept for them.

The R929 change (the user, 2026-11-29 night; built and measured 11-30)
- The request, verbatim: "(2) 금화 다리와 망치 구간에서, 발판을 '금화' 모형으로 만들어야 하고 현재 그 발판과 망치의 회전 속도가 너무 느리니까 더 빠르게 만들어줘. 또한 발판이 돌아가다
  랜덤한 타이밍에 멈추고, 이후 다시 원래방향 or 반대방향으로 회전하도록 만들어줘. (3) 서랍장 벽이 3열 중에 2열에 있는 칸들밖에 안 튀어나와. 모든 칸이 랜덤하게 튀어나오도록 바꿔. 그리고 3열만 만드니까
  너무 낮고 쉽게 클리어 하는데 세로로 총 7열(7칸)로 만든 상태로 재구성해줘." In short: (2) make the bridge's floors gold coins, turn them and the
  hammers faster, and let the coins stop at random moments and turn on the same way or the other; (3) only the drawers
  of two of the wall's three rows punched - make every cell punch at random, and rebuild the wall seven cells tall
  (three were too low and easy).
- **The coins' look:** grey gold coins - 72 reeds round the rim, a raised inner rim, 48 beads, an eight-pointed star of
  two squares with a boss, 8 rays; the relief stands 0.04 m proud, so the walking top stays flat. Every count is a
  multiple of 8, so a coin looks the same every 45 deg (the cut, below). v6's Ink marks and chevrons are gone (a coin
  that stops and turns either way tells nothing by its marks); the gold rim stays; each coin carries a lamp on its top's
  middle ("Cue bridge coin n lamp", `BridgeCoinCue`: green still, blinking 0.6 s before it turns, red turning).
- **Turning and stopping (R929b, shared slots):** the three coins share fixed 7 s slots (`BridgeSlot`, offset
  `BridgeSlotPhase` 0.3705 s off the clock - PITFALLS #122). Each slot is one spin and one stop drawn from a fixed
  integer hash (SplitMix64, `VaultHash` with `BridgeSalt` "RVBC", no seed: every PC and every round the same). The
  spin's length (`BridgeMoves` 3 or 3.75 s between 0.3 s ramps, `BridgeRamp`) and whether it comes before or after the
  stop are shared, so the three stop together for 2.95..3.7 s (`BridgeStopMin` / `BridgeStopMax`; still about 48 % of
  the time); each coin draws its own way, the same or the other at even odds. A spin turns whole eighths (`BridgeStep`
  45 deg): 2 / 3 / 4 of them in a 3 s spin (30 / 45 / 60 deg/s), 3 / 4 / 5 in a 3.75 s one (36 / 48 / 60 deg/s), coin 1
  < 2 < 3 always (`BridgeEighths`; `BridgeCoinSpeed` {36, 48, 60} keeps the magnitudes). Rims 2.36..4.71 m/s (v6: 0.94 /
  1.41 / 2.04 m/s, never still). Two slots in a row may join their stops (up to 7.4 s) or their spins.
- **The cut:** every slot ends with each coin at rest on a multiple of 45 deg and the next slot counts from 0 again. The
  coin's look and its collider repeat every 45 deg (the validator checks the deck mesh's 8-fold to 1 cm, worst 2 mm), so
  the jump shows nothing, and `VaultMover`'s new `cuts` (`BridgeCoinCut`) tells `Obstacle.JumpsBetween` that the moment
  is a cut, not a move: it carries no rider.
- **Why shared stops (R929a to R929b):** with each coin stopping on its own (R929a: 6.3 s slots, stops 1.0..2.5 s) the
  coins either side of a seam were seldom calm together, and the bots' own reckoning put a careful crossing at 50-74 s.
  Shared stops and 7 s slots cut that.
- **Carry:** only while turning - across the way 2.36..4.71 m/s at the rims by the seams, along it 1.05..2.09 m/s within
  2 m of the middle line. That is over R518's 1.5 m/s line for a moving floor (kept for the user's "faster"; for the
  user to judge). The king holds its place on no turning rim, a sprinter on none turning 48 or 60 deg/s.
- **The hammers:** `HammerDegreesPerSecond` 76 (v6: 60). A turn takes 4.74 s, at body height 1.53 s, clear 3.20 s
  (`HammerClearWindow` 3.205): the fastest whole degree a second at which a runner passes the head's reach and its own
  body (`HammerPassLong` 6.75 m) inside one clear window with 0.25 s to spare at each end (77: 0.23 s). Chaining both
  zones takes 5.1 m/s; the king must sprint (2.88 m/s) to pass a zone inside one window. The lamps per turn: red 1.53,
  blinking 1, green 1, dark 1.20 s.
- **The climb face, 7 x 5 drawers:** `ClimbFiles` 5 x `ClimbRows` 7 cells of `ClimbCellTallCm` 80 - the face y 4..9.6
  (`FaceTop`, 5.6 m), x -5..5, every cell a drawer ("RV face drawer f-r": a climbable front "Climb drawer f-r" 2 x 0.8 x
  0.2 m, a 0.6 m NoClimb body, a handle picture, its own `VaultDrawerPunch` with `File` and `Row`); no fixed plates.
  Each cell punches once in each 20 s slot of its own (`ClimbCellSlot`; the slots offset by a hash per cell,
  `ClimbCellPhase` 0..20 s, so the face never rests as a whole), at a hashed moment 1.0..18.5 s into the slot
  (`ClimbCellPunchAt`): warned 1 s, out 0.3, held 0.6, in 0.6 s (`ClimbAway` 1.5), 0.35 m. About 1.75 punches a second
  over the whole face. 0.8 m is the largest round cell that leaves a rook 15 % of its stamina at the top (0.85 m would
  use 88.5 %).
- **The face's cues:** a cell lamp on each drawer's front (`ClimbCellCue`: blinking in the 1 s before it punches, red
  while out or moving), a file lamp over each file at y 9.7 (`ClimbLampY`; `ClimbFileCue`: green when a pawn taking hold
  now meets no punch to the top, `ClimbSafeMargin` 0.25 s either side; blinking 0.5 s before that path shuts,
  `ClimbFileWarnSeconds`; red otherwise); no gold on the face. The sign "룩은 서랍이 막 들어갔을 때" became "깜빡이는 서랍은 곧 튀어나옴".
- **The climb's numbers:** a pawn climbs the 5.6 m in 5.12 s on 58.3 % of its stamina, a rook in 7.12 s on 83.3 % (16.7
  % left) - over the generation rule's 55 % / 80 % (bent by the user's seven rows; for the user to judge). A pawn taking
  hold blind on the middle file is punched in 45.9 % of its climbs (a rook 57.0 %); a careful pawn finds a clear file in
  0.03 s on average (2.27 s at most; none clear at once 5.3 % of the time). A punch off rows 5-6 drops the climber
  4.1..5.6 m: a knockdown on the landing, which the Rules accept (the validator's E7 and P11). `ClimbPhase`, `ClimbRest`
  and `ClimbGoSeconds` are gone.
- **The tiers 1.6 m higher:** `Roof` = `FaceTop` 9.6, `Terrace` = `Roof` - 2 = 7.6, `Finale` = `Terrace` + 2 = 9.6 (v6:
  8 / 6 / 8). Everything after the wall follows: `MintHallTop` 17.6, `BoardWallTop` 15.6, `RunoutWallTop` 17.1, the
  arch's lintel 15.6..17.1, the board's kill volume y 4.6..5.6, CP4 y 9.6, CP5 and CP6 7.6, CP7 9.6, the climb beat's
  box up to y 10.2 (`FaceTop` + 0.6), **the exit (0, 9.6, 207.4)** and both prefabs' `exit:` lines. The route is 216.9 m
  (about 217).
- **The careful model:** at the bridge it waits until the coin a hop lands on (or leaves, onto the landing) keeps its
  rim at most 1 m/s (`BridgeCalmRim`) through the hop (`BridgeHopLong` 0.9 m), at a seam together with the hammer's
  window (a king, who cannot pass a zone inside one window at a run, sprints it); at the climb it takes the soonest
  clear file (`ClimbClearIn`). 116.3 s at a run (100.5..132.1 s; 120.0 s on the Unix-scale clock), 134.1 s at 2.0 m/s,
  86.6 s at 3.6; the bridge beat 28.9 s at a run (v6: 15.3 s). The test holds 105..135 s, its 100 starts 0.977 s apart
  (97 s: the hashed slots repeat on no period).
- **Core tests:** the bridge, hammers, climb, layout, careful-run and clock tests rewritten for R929 (still 17 vault
  tests; Core 242 and 148 sessions pass). The bridge and climb tests compare their statistics near clock 0 and near
  1.76e9 s; the clock test checks the hashed coins and drawers by the time into their slots and the slots' numbers.
- **Validator:** E3 (35 climbable fronts, their bodies NoClimb), E7 (off the apron's south edge, the climb's top, the
  landing 5.6 m down - a knockdown's fall accepted), E8 (`CoinRule`, `CoinRepeats`, `E8Climb`), E10, E11 (VaultMover
  100, VaultDrawerPunch 35, handles 35, VaultCue 122: hammer 4, file 5, cell 35, coin 3, roof drawer 6, tower 8, gem 6,
  wind 2, door lamp 3, countdown 2, board 48), E15, E16 (164 face rays); P1 (every cell's front; the coins either side
  of and at two slot edges each, `CoinEdge`), P2, P8 (the cell and coin lamps), P10 (the face's bottom row in, its span
  probing those fronts), P11 (15 probes on rows 0, 3 and 6, landing as the Rules' `LandingImpact` has it). Edit (143
  check lines) and Play (119) pass on the copy, 11-30.
- **Bots:** the bridge in three lanes (the middle line and 0.8 m either side), places at J1's front and on each coin's
  middle; the careful bots hop a gap only while the coins either side stay calm through the hop (margins Jumper 0.10 s,
  Sprint 0.05 s) and a seam only with their pass under the head inside one clear window (0.20 / 0.10 s), both timing and
  crossing at the sprint while their stamina holds 0.6 of the bar; after 15 s at one place a stall break takes the
  careful model's rule (`bridge_breaks`). The climb: the Run takes hold at once, the others on the soonest clear file
  (`LatchLag` 0.2 s, margins Jumper 0.35 s, Sprint 0.15 s; the Sprint's lunging way at 2.05 m/s counted too), a foot
  freed once its climber's hips pass 6.8 m, stamina up to 97 % of the bar. crossings.csv has 70 columns (new:
  coin_turn_wait, bridge_breaks, top_stamina, punch_downs), climbs.csv 20 (new: clear_for_s, punch_row, top_stamina,
  landing_down). `Tools/Run-RoyalVault.ps1` is unchanged.
- **Measured (bot proxies, 11-30, `Checks/RoyalVaultRework_2026-11-25/v7/`):** `full` seeds 7 / 23 - 100 % through,
  finishers' median 155.3 / 150.0 s (the target 115-140 s; v6 118.6 / 127.5 s), the leaders 102.2 and 120.6 / 119.0 and
  105.4 s, stuck 3 / 6 (4 s each), flung, pinned and unrecovered falls 0; the bridge: Jumper falls 0 %, Run 100 %; the
  climb: Run punched 62.5 / 100 %, Jumper 12.5 %, latch to standing 4.95 s. The `bridge` probe: 95.8 % through, a
  crossing 41.5 s (Sprint), 64.2 s (Jumper), 79.4 s (Run) median, most of it waiting for hammer 1. `scales`,
  `scalesjump`, `coins` and `mix` were not run again. The vault doc's §7.3 has the table; nobody has played R929 yet.

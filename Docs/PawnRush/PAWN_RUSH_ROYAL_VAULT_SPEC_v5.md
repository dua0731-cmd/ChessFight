# Royal Vault spec v5: the 2:30 vault (c4 layout + v4 difficulty + Act 3 "the Royal Mint")

Status: the build spec for the next build, written 2026-11-28. Nothing here has been built, measured or played. It replaces spec
v3's layout where they differ (spec v3 stays the record of the 11-25 build). Every number is an estimate until the bots measure it.

User's words (2026-11-28):
- "현재 만들어지고 있는 금고실 맵의 난이도가 너무 낮아" — with a course-plan PDF for ideas only, keeping our generation rules.
- "해당 맵의 예상 플레이 시간은 약 2분 30초 걸리게 만들어줘. 지금까지 나온 장애물 구간 말고 새로운 아이디어를 더 추가해도 좋아."
- "작업 마지막 단계에서, 커밋만 하고 내가 승인 전까지 메인에 푸쉬는 하지 마"

Reading order for a builder: this file, then `PAWN_RUSH_ROYAL_VAULT_LEVEL_v4.md` (the why of each v4 device, Korean),
the rework's handoff notes (merged into `PAWN_RUSH_ROYAL_VAULT.md` and deleted at R927; its review findings are the table in that document's §13, c4's model is `Checks/RoyalVaultRework_2026-11-25/model_c4/`), and the code.

## 0. Targets and fixed rules

- **Time:** a typical human finisher about 150 s. Bot proxies (the bots read every timing perfectly; people take about
  1.1-1.2 x): bot **leader 85-100 s**, bot **median of finishers 115-140 s**. Close the gap with waits and failure first,
  length last (spec v3 D11).
- **Kept from spec v3 and the project (do not change):**
  - section contract: entry (0, 0, 0) on a 12 m threshold, +z the way on;
  - R690 ending: a level floor -> an open arch with "7" -> 4 m level -> exit;
  - all motion a pure function of `ObstacleClock` (no state machines, no `ISectionNetPart`); hits only on `ObstacleClock.Authority`;
  - grey-box: one grey material, game signals only on `Cue ...` objects (CueRed / CueGreen / CueGold / Ink), signs `Label ...`;
  - every solid NoClimb and named `RV ...`, except the climb face's `Climb ...` parts; every pit has a kill volume;
  - movement: run 2.5, sprint 3.6 (stamina 8 s), king 2.0 m/s; jump up 4.9 m/s, rise gravity x1.4, fall x1.61, apex 0.874 m;
    a +0.5 m rise is reachable at a run over 1.44 m (0.55 failed); a flat jump carries 1.72 m at a run, 2.48 m at a sprint;
    gaps <= 1.5 m; stairs and walking slopes <= 19.5 deg; backward floors <= 1.5 m/s and never forward (R518);
  - climbing: faces steeper than 55 deg without NoClimb, 1.2 m/s, rook x0.7, top-out 0.45 s; a required climb <= 55 % of a
    pawn's stamina and <= 80 % of a rook's;
  - checkpoint numbering D12 (before a fork lower than inside it; risky below safe; merges above);
  - slot-5 `drafts` only: no round pool, no protocol bump. Course Prefab Test key is now **0** (tenth entry).

## 1. Base layout: c4

Apply `Docs/PawnRush/Checks/RoyalVaultRework_2026-11-25/model_c4/c4_rules.patch` to `Assets/Scripts/Core/RoyalVaultRules.cs`
(the patch's base equals the current file). Summary:
- J1 to x 10; the dial walkway x -3..3 (straight north of the coin lanes); V1 / V2 x -5..5; cabinet x -1..5 (ledge -5..-1);
  chest x 1..5; drop opening x -5..1;
- bridge x 10..16, z 48.7..51.7; court and strip x 16..24 (strip belt 19..21); press X 20; landing 2 x 16..25.7;
  stair 2 x 19.7..25.7 (new Stair2X0/X1); the east gallery x 19.7..25.7 at y 6 from z 101 to 113 (GalleryZ1);
- terrace: east part x 5..25.7, z 113..121; west part x -16..5 from z 109;
- CP2 x -3, CP3 x 0, **CP4 on V2** (a roof-drawer sweep respawns at CP3 and climbs again), CP7 (4, 6, 117) box 28 x 3 x 6.

The hall no longer ends at z 121: Act 3 goes on north (section 4). The old runout, arch and exit at z 121..137 go away.

## 2. Review fixes (all of them; findings in the rework notes §8)

| # | Change |
|---|---|
| C-F1 | `BarLetThrough` 1.0 -> 2.0 s (= BarCooldown). Push stays -z |
| C-F2 | `ClimbGoSeconds` 2.2 -> 2.4; climb sign adds "룩은 서랍이 막 들어갔을 때" |
| C-F3 | `VaultDrawerPunch`: comment that refused hits are counted (or count only applied ones) |
| B-G1 | hammer floor patches cover each zone: a box x WalkX0+0.3..WalkX1-0.3, z axle +- HammerZoneHalf |
| B-G2 | `CheckpointBoxZ[1]` 4.4 -> 2.36 (CP1 inside the rest pair); E9 to match |
| B-G3 | a J1 west rail over stair 1's rail, full 1.2 m above J1 |
| B-G4 | the hop slot's mouth: a wall from the terrace's underside to RoofHigh + RailTall, no flat top inside the slot |
| B-G5 | the hammer head picture covers its box collider (a drum circumscribing the box, or a box-shaped head) |
| S-F2 | **every rail gets a 45 deg NoClimb ridge cap** (a square bar of side 0.3 turned 45 deg about the rail's long axis, centred on the rail top's middle line; sloped rails along their slope): no flat 0.3 m tops to walk on |
| S-N1 | fix the D12 comment in the Rules (stuck-back offers the highest checkpoint not ahead; the nearest one outside the beats) |
| R-F1 .. R-F6 | the six bot-harness bugs (falls credited to the standing beat; door half switch steering; device lines only for crossings that met the device; fork-1 finish needs feet on the gallery tier; climb feet and queue 0.8-1 m inside the landing's open sides; `Stage = None` after a fall on the wall) |

## 3. v4 devices (exact numbers)

### 3.1 Hydraulic coin rows (fork 1 risky)
- Rows 5, 6, 7 (both lanes) ride pistons; rows 1-3 and the rest pair stay fixed.
- `TowerTop(k, side, t) = base_k + TowerPistonAmp * sin(2 pi (t + phase) / TowerPistonPeriod)`, with
  TowerPistonAmp 0.35 m, TowerPistonPeriod 4.0 s, phase = (k - 5) * 1.0 s + (side east ? 2.0 s : 0).
- A hop k -> k+1 works when the rise at landing is <= 0.45 m (with the take-off stack's climb added to the jump). Provide
  `TowerHopOk(k, side, t, v)` and the lamp `TowerCue(k, side, t)`: Go while a run hop pressed now lands within 0.45 m, Warn in
  the last 0.5 s of Go, Stop otherwise. Cue rings ride each moving stack. The J1 landing from row 7 obeys the same test.
- Builder: each moving stack is a VaultMover (vertical travel) carrying its top part (a convex cylinder 1.0 m tall, CourseFloor,
  NoClimb) and a piston picture below. Kill volume as now.
- Expected: careful +1.5-1.7 s; blind crossings falling at least once in rows 5-7: about 78 % (they respawn at CP1).

### 3.2 Gold key pendulum (fork 1 risky)
- Pivot (0, 9.3, 40.875) (the middle of the gap between rows 5 and 6), shaft 6.0 m, bit box 1.4 (x) x 1.2 (y) x 0.6 (z) whose
  centre is 6.0 m below the pivot at the bottom; swings in the x-y plane about the z axis, `KeyAngle(t) = 40 deg * sin(2 pi t / 4.0)`.
- Bottom speed 6.6 m/s. Over a lane line (x +-2.2) about 0.82 s per period (two passes); a careful window of about 1.1 s after
  each pass; a blind hop through its plane is hit about 44 % of the time.
- Hit: one YardImpact shell round the bit, along the swing (alongShare 1), knockback 6, maxPush 6, lift 1.5, always a knockdown
  (1.0 s), let-through while overlapping. A hit throws the pawn off its stack into the pit (CP1).
- `KeyClearFor(laneX, t)`; a Cue lamp at each lane's edge on row 5: Stop while the bit is within reach of that lane's line,
  Go when the next pass is >= 0.9 s away, Warn between.
- Pictures: a bow ring at the pivot, the shaft, the bit's teeth; a gantry beam over the coin field. NoClimb on everything.

### 3.3 Low-path conveyor (fork 1 safe)
- The low path's floor z 18..29.5 becomes a backward belt along z at `LowBeltSpeed` -1.0 m/s (VaultBeltSurface + VaultSlats with
  ink slats), ending 1.5 m before door 1. The lifting bars stay as they are (on the belt).
- Expected: run +2.9-3.1 s, sprint +1.2 s; fork 1 stays low path - coins >= 3 s.

### 3.4 Hammer knock-off (fork 2 risky)
- The two hammer shells push mostly sideways, away from the head's middle line (x = HammerAxleX): alongShare 0.25, knockback
  5.5, maxPush 5.5, lift 1.0, knockdown always (HammerKnockdown 1.0). The walkway has no rails, so a hit throws the pawn off
  into the pit (CP2). The rest cell between the zones stays untouched.
- Rules constant `HammerSidePush` 5.5 (the builder reads it).

### 3.5 Gallery rolls (fork 2 safe)
- A `RollingSpawner` on the east gallery: lanes x 21.2 and 24.2 (width 2.6), holes z 112.0, drain z 102.0 (a grate in front of
  stair 2's top: nothing rolls down the stair), flat profile at y 6, speed 4.5 m/s, warning 0.8 s, a roll every 1.6-2.4 s,
  big = a gold coin on edge (diameter 1.6 m, step aside), small = a gold bar log (diameter 0.5 m, jump it). Hits: the big one
  knocks down and pushes back (-z) 5 + up 1, the small one staggers 3 + up 1. Railed gallery: no falls.
- If RollingSpawner has no code-side configuration, add a `Configure(...)` (defaults unchanged for the grand stair).

## 4. Act 3: the Royal Mint, and the finale (new)

Heights: Act 3 starts at the terrace (y 6), climbs to y 8 by the coin chute ramp, and to y 12 by the scale pans; the finale is at
y 12. The hall's shell (walls x -22.6..-22 and 26..26.6) runs on to z 144; from z 144 a stone mint hall x -8..8 (walls
|x| 8..8.6), from z 187 the board and runout corridor x -6..6 (walls |x| 6..6.6). Deep-vault pictures stay below y -8; a kill
volume covers every pit.

### 4.1 Fork 3 at the terrace's north edge (z 121)
- The terrace's north edge is railed except the chandelier launch lip (x -10..-6, gold lip) and the two cart docks
  (x 9.0..11.6 and 15.0..17.6).
- The chasm z 121..136.8 over x -22..26 is open pit (kill volume; falls respawn at CP7).

### 4.2 Fork 3 risky (west): the chandelier crossing
- Three hanging chandeliers on the line x -8, centres z 124.0, 128.9, 133.8, round decks diameter 3.8 m, top y 6.0, 0.3 m
  thick; edge gaps 1.1 m on the line (launch lip -> 1 -> 2 -> 3 -> the mint landing at z 136.8), all level (no rise).
- Each tips about the z axis toward -x (west) on a 6.0 s cycle: level 4.7 s (Warn in its last 0.7 s), tilt 0.4 s to 35 deg,
  hold 0.5 s, back 0.4 s. Chandelier k's events come k * 0.9 s earlier (a wave toward the walker: nobody chains all three).
- Steeper than 12 deg the deck is wet and pulls its riders downhill (as VaultPlate): they slide off into the pit (CP7).
- Rules: `ChandelierAngle(k, t)`, `ChandelierLevelFor(k, t)`, `ChandelierCue(k, t)` (Go while level with >= 1.2 s left,
  Warn, Stop while tipped). Cue rims ride each deck.
- Component: a new `VaultTipDeck` (an Obstacle turning about its own centre, a cylinder deck, the wet slide assist of
  VaultPlate), or VaultPlate generalised; chains and the crown frame are pictures up to y 26.
- Expected: careful sprint about 7.8 s, careful run about 13.5 s; blind about 83 % fall once.

### 4.3 Fork 3 safe (east): the treasure carts
- Two tracks along z: track A deck x 9.0..11.6 (centre 10.3), track B deck x 15.0..17.6 (centre 16.3). Each cart is a deck
  2.6 (x) x 3.0 (z) x 0.3 with top y 6.0 (flush with both docks) and NoClimb side rims 0.25 thick x 0.5 tall along its x edges
  (open ends for boarding).
- A cart shuttles between the south dock (deck z 121.0..124.0) and the north dock (deck z 133.8..136.8): 12.8 m, cycle 15 s:
  docked south 2.5 s, north 5.0 s (`SortingYardRules.Profile`, ramp 1.0 s), docked north 2.5 s, south 5.0 s. Track B is 7.5 s
  later. A VaultMover along z (riders carried through IMovingSurface).
- Dock lamps (Cue) at both ends of each track: Go while the cart is docked there with >= 1.0 s left, Warn in the last 1.0 s,
  Stop while it is away. Rail pictures under each track.
- Rules: `CartZ(track, t)`, `CartDockedFor(track, end, t)`, `CartCue(track, end, t)`.
- Expected: mean wait about 3.9 s, ride 5 s, crossing about 10-11 s; falls only if a pawn jumps off or is pushed off.

### 4.4 The mint landing (merge, CP8)
- x -16..25.7, z 136.8..144, y 6. Railed on its west and north edges except the ramp mouth (x -4..4).

### 4.5 The coin chute ramp (y 6 -> 8)
- x -4..4, z 144..156, a walking slope from y 6 to y 8 (9.5 deg), railed on both sides (ridge-capped).
- A `RollingSpawner`: three lanes x -2.667, 0, 2.667 (width 2.6), holes z 155.6 at the top, drain z 144.4 at the foot (a grate:
  the rolls sink there), profile (156, 8), (155.6, 8), (144.4, 6), (144, 6), speed 4.5 m/s, warning 0.8 s, a roll every
  1.4-2.2 s, big = gold coin (step aside), small = gold bar (jump); hits as 3.5 but the big push 6 back down the ramp + up 2.
  RollingSchedule's rules keep a lane free to step aside into.
- Top landing y 8: x -6..6, z 156..158.

### 4.6 The minting line (y 8)
- x -6..6, z 158..176, walls |x| 6..6.6 from y 8 to 14.
- Three stamp dies across the full width: each 12.0 (x) x 2.5 (z) x 1.2 (y), centres z 161.25, 166.25, 171.25; up bottom y 11.0,
  down bottom y 8.0 (drop 3.0). Pockets with no die above: z 162.5..165.0 and 167.5..170.0.
- Cycle 3.8 s: up 2.2 s (Warn in its last 0.6 s), fall 0.25 s, sit 0.35 s, rise 1.0 s (eased). Stamp k's events come k * 1.2 s
  **later** (the wave moves on with the walker: pocket to pocket).
- Hit: one crush shell per die as the crown press's crush (knockdown 1.0 s, push out of the die's z band toward the nearer
  side, alongShare 0, solid = the die box, let-through; 0.15 m beyond and 0.3 m under the die).
- Floor band lamps under each die (Cue): Stop while the die falls, sits or rises, Warn in the last 0.6 s of the up hold, Go
  otherwise. Pictures: coin blanks on the floor, the stamping frame and fly-wheels above.
- Rules: `StampBottom(k, t)`, `StampClearFor(k, t)`, `StampCue(k, t)`.
- Expected: careful 7-10 s; blind stamped at least once about 76 % (1.2 stamps on average).

### 4.7 The scale room and the two pans (y 8 -> 12)
- Room x -8..8, z 176..182.5 at y 8, walls |x| 8..8.6 up to y 20.
- Two pans, centres (x -3.2, z 180) and (x +3.2, z 180), diameter 4.6 m, deck 0.3 m thick; down: top y 8.3 (a 0.3 m step up);
  up: top y 12.0. Each deck rides on a NoClimb column of its own diameter that always fills its footprint below the deck (the
  floor has round holes the columns slide through): nothing can stand under a raised pan, no hole ever opens.
- Cycle 8.0 s per pan: down 2.6 s, rise 2.0 s (eased), up 2.0 s, descend 1.4 s (eased); pan B is 4.0 s later.
- The balcony's south edge (z 182.5) meets the raised pans' north edges (z 182.3): step off north while a pan is up. The
  balcony's south edge is railed except the two pan landings.
- Pictures: the great balance beam above, tilting with the pans (the art's scales), chains to each pan.
- Rules: `PanTop(p, t)`, `PanBoardFor(p, t)` (down with time left), `PanUpFor(p, t)`, `PanCue(p, t)`.
- Expected: about 3.8 s with two pans.

### 4.8 The balcony (CP9) and the round vault door
- Balcony x -8..8, z 182.5..187, y 12.
- A wall x -8..8, z 187..188, y 12..20 (NoClimb) with a round opening of radius 2.4 (centre (0, 14.4, 187.5)), closed by a disc
  of radius 2.8 that rolls east into a pocket in the wall (x 2.4..8.0). Period 10 s: open 4.0 s (its last 1.0 s a closing
  warning), closing 1.0 s, closed 4.0 s, opening 1.0 s. Countdown lamps "3 · 2 · 1" over the door (Cue). The closing disc
  shoves anyone in the doorway out along +-z (no knockdown, no pin: let-through as the door leaves' `shoveThrough`).
- Reuse R725's time-lock door: `git show HEAD:Assets/Scripts/PawnRush/RoyalVaultBuilder.Door.cs` and its rules in
  `git show HEAD:Assets/Scripts/Core/RoyalVaultRules.cs` (DoorPeriod and friends), scaled to these numbers.
- Expected: mean wait about 2.5 s; everyone bunches up and runs onto the board together.

### 4.9 The chess trap board (y 12)
- x -6..6, z 188..200: 8 files (x in 1.5 m steps) x 8 ranks (z in 1.5 m steps). Rank 1 (z 188..189.5) and rank 8
  (z 198.5..200) are fixed floor; ranks 2-7 are 48 tiles 1.48 x 0.3 x 1.48, each on a VaultMover turning down 90 deg about its
  west edge. Walls |x| 6..6.6 from y 12 to 18. A kill volume right under the board (y 7..8) for a quick respawn at CP9.
- Pattern period 3.2 s: warning 0.9 s (the tiles' rims blink red, Cue), open stroke 0.25 s, open hold 1.15 s, close stroke
  0.25 s, rest 0.65 s.
- Pattern n = floor((t + BoardPhase) / 3.2) chooses a kind and a centre from a fixed integer hash of n (no Random): rook rank
  (one rank 2..7, about 20 %), rook file (one file across ranks 2..7, 25 %), bishop (both diagonals through a centre square in
  ranks 2..7, 30 %), knight (the centre and its knight squares within ranks 2..7, 25 %). Never two rook ranks in a row.
- Rules: `BoardPattern(n)`, `BoardTileOpen(file, rank, t)` (0..1 open), `BoardTileWarn(file, rank, t)`, `BoardCue(file, rank, t)`.
  Core test: every pattern leaves ranks 1 and 8 shut, never opens more than 27 tiles, and a pawn standing anywhere has a shut
  neighbour or a shut tile within 2 m at every moment (so a warned tile can be left in the 0.9 s at a run).
- Expected: careful +4-5 s; blind 40-55 % fall once.

### 4.10 Runout, arch, exit
- Runout x -6..6, z 200..211.4, y 12, level. Arch z 211.4..212 (piers |x| 6..7, lintel y 18..19.5, "7"). 4 m level to the
  **exit (0, 12, 216)**. Both prefabs' `exit:` lines change to `{x: 0, y: 12, z: 216}`.

## 5. Checkpoints, kill volumes, beats, route

- Checkpoints: CP0..CP7 as c4; **CP8** the mint landing (cover floor x -16..25.7, z 136.8..144, y 6; spot (0, 6, 140));
  **CP9** the balcony (cover floor x -8..8, z 182.5..187, y 12; spot (0, 12, 184.5)).
- Falls: coins rows 1-3 -> CP0, rows 5-7 and the key -> CP1, hammers -> CP2, climb punches and roof sweeps -> CP3, the hop ->
  CP4 (or CP3), safe fork 2 -> CP5 / CP6, fork 3 -> CP7, anything in the mint -> CP8, the board -> CP9.
- Kill volumes: the pit x -22..26, y -8..-4, z 0.6..188; the board's own y 7..8 under z 188..200; the catch-all far below.
- Beats (first match wins, min.y near the floor): forecourt, coins, lowpath, j1, walkway, climb, roof, court, strip, stair
  (with the gallery), terrace, chandeliers (x -12..-4, z 121..136.8), carts (x 7..20, z 121..136.8), mintlanding, ramp,
  mintline, scales, balcony (with the door), board, runout.
- Progress path (one route up the middle, white = black): the c4 route to the terrace, then (0, 6, 115) -> (0, 6, 136.8) over the
  chasm (a spine leg, exempt from the 'near a floor' rule) -> (0, 6, 144) -> (0, 8, 156) -> (0, 8, 176) -> (0, 8, 180) ->
  (0, 12, 180) (vertical: the pans) -> (0, 12, 187.5) -> (0, 12, 200) -> (0, 12, 216). Core test: points on every branch
  (risky and safe of each fork) project onto it in z order.

## 6. Validation and bots

- Validator: poses for every new mover (pistons, key, chandeliers, carts, stamps, pans, door, tiles) as rules values; one hit
  source per moving part; cues by kind; kill-volume coverage (E7) for the chasm and the board; E6 rails and their ridge caps;
  checkpoints, beats, route, exit; the board's "always a nearby shut tile" property in Play; P-trials for the stamps' crush
  (no pinch), the pans (no one under a raised pan), the door's closing shove (no pin) and the chandeliers' slide (onto nothing
  but the pit, never onto a neighbour).
- Bots: new probes `fork3risky`, `fork3safe`, `mint` (ramp + mint line + scales + door), `board`, and `full`; controllers for
  the piston hops, the key, standing on the low-path belt, gallery and ramp rolls (lane choice from RollingSchedule), the
  chandeliers, the carts (board when docked with time left, alight at the far dock), the stamps (pocket to pocket), the pans
  (board when down, step off when up), the door, the board (a path over shut tiles for the next 1.5 s, sidestep when warned).
  The Run stays blind and gives up after its usual number of falls.
- Fork balance in the report measured from a common start to a common end: fork 2 from arriving on J1 to crossing z 121;
  fork 3 from leaving the terrace (z 121) to standing on the mint landing.

## 7. Acceptance (bot proxies, written before running)

- Global: 0 stuck, flung, pinned, unrecovered; >= 95 % through within 300 s; leader 85-100 s; median 115-140 s.
- Fork 1: low path - coins >= 3 s (Sprint, Jumper). Coins: Jumper falls 10-35 %, Sprint <= 45 %.
- Fork 2 (J1 -> z 121): safe - risky >= 2 s (Sprint), >= 3 s (Jumper); Run risky slower than safe; walkway falls Jumper
  <= 10 %, Run >= 30 %.
- Fork 3: chandeliers clean median <= carts median - 1 s (Sprint); chandelier falls Jumper <= 15 %, Run >= 40 %; cart falls
  <= 5 %; cart wait mean 2-5 s.
- Ramp: Run knockdowns 30-70 %, Jumper <= 15 %. Mint line: Jumper stamped <= 10 %, Run >= 40 %, pinches 0. Pans: missed
  step-offs <= 10 %, nobody under a pan. Door: pins 0, mean wait 1.5-4 s. Board: Jumper falls <= 10 %, Run 30-60 %.
- Earlier lines (bars, doors, hammers, climb, roof, press, leaves) as spec v3 §6 with the R841 climb-time line 3.4-5 s.

## 8. Build order and house rules for the builders

1. Rules and Core tests (`Tools/Test-NetworkCore.ps1` passes).
2. Builder and components; both prefabs' exit lines; compile with the private compile excluding the validator and bot files.
3. Validator and bots in parallel; each compiles.
4. Unity copy runs (the lead does this): ValidateEdit, Validate, probes, full seeds 7 and 23, `-Pieces mix`.
5. Tune toward section 7 through Rules constants only, Core tests first.

House rules: no commit, stage, stash, reset or revert; LF line endings; new `.meta` files with `python Tools/Generators/mkmeta.py`
then LF; English code comments; keep "R841" as the request tag in new code (the lead renames it at commit time); keep the
section a draft.

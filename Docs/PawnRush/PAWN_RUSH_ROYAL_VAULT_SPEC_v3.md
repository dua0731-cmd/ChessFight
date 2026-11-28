# Royal Vault spec v3: the concept-art rework (R927)

> **Superseded by [spec v5](PAWN_RUSH_ROYAL_VAULT_SPEC_v5.md) (built 2026-11-29, uncommitted, not yet played by the user):** where the two differ the code follows spec v5 (the c4 layout, the v4 devices, Act 3 and the exit (0, 12, 216)); this file stays as the record of the 11-25 build. The Korean overview is [PAWN_RUSH_ROYAL_VAULT.md](PAWN_RUSH_ROYAL_VAULT.md).

Status: the build spec for the 11-23 rework, written 2026-11-25. It replaces spec v2's layout (R725) where the two differ;
spec v2 stays as the record of R725 and of every device's tuning history. Nothing here has been played by a person.

Scope the user chose (2026-11-25): rebuild the layout and flow after the concept art
(`ConceptArt/RoyalVaultRework/vault_concept.webp`), keep every model the one grey material, gameplay signals only on
separate `Cue …` objects, redo the bot fun validation, stay a slot-5 draft (Course Prefab Test key 9; no round pool, no
protocol bump), commit and push when done.

How this spec was made: four readers (map rules, vault code, movement and components, the art and the user's taste), three
independent layouts (art-first, fun-first, reuse-first) and two judges (fun, engineering). This is the art-first skeleton
with the judges' grafts and must-fixes. Every time below is an estimate until the bots measure it.

## 0. Decisions

| # | Decision | Why |
|---|---|---|
| D1 | Fork 2 splits at J1, as drawn: straight on is the dial walkway, a climb and the roof (near, hard); sideways is a bridge to the crown-press court, the leaf strip and a stair (far, easy). Both merge on the terrace. | The art shows the bridge leaving J1 before the hammers (crops y5, c_mid). The user asked to follow the art's flow. Alternative kept as a knob in §9: split at the walkway's end. |
| D2 | One climbable face in the vault: the drawer face of vault block V1. Its parts are named `Climb …`, not `RV …`, so SectionValidator's "RV must be unclimbable" rule stays as it is; E3 and E14 exempt the prefix; new check E16 rays the faces. | The art draws a pawn climbing that face; R787 asks for wall climbing. |
| D3 | The face is a chest of drawers: three 2 m files, each with one drawer in a band 1.5–2.5 m above the foot that punches out 0.35 m and makes a climber let go (no knockdown). A lamp per file says when a whole pass fits. | A plain 4 m climb was called bland (R781). Drawers are what the drawn handles belong to. |
| D4 | Hammers in the same phase, as drawn, with a 5 m rest cell: nobody can chain both, everyone stops once between them. | R725's half-turn pair let sprinters chain 94 % (a green wave). Same phase needs 4.8 m/s to chain. |
| D5 | The crown press keeps R725's band die, drawn as a crown chest on four chains from a gantry over a round medallion; the court is exactly the die's width. | A round die on a round dais can be walked round. The band is proven (VaultPressWave as is). |
| D6 | The strip is a backward emerald belt between two leaf lanes. The leaves are hinged at the belt edges and their outer (rail-side) edges rise to 60 deg, as drawn; riders slide onto the belt. | A fixed marble strip beside the leaves would be a free lane (R653). The art's pose and hinge. |
| D7 | The low path's three gold bars lift and drop between their bearing posts (low: jump it; high: run under it). Switch `BarLift = 0` makes them static at the low pose. | Static bars are no threat (R301); the lifting rule reads at a glance. |
| D8 | The low path's door slabs are vault-door leaves parked open along the wall, as drawn, that swing shut over their own half on R725's bulkhead timing (one half always open, shove only). | The art's pose; a static slab leaves a free lane. Different behaviour from the leaves (gate vs tipping floor, B18). |
| D9 | No time-lock door. The ending is terrace (merge) -> level runout -> open arch with "7" -> 4 m level -> exit. | The art's open arch; R690. Regroup comes from J1, the hammer cell, the press and the terrace. |
| D10 | Tiers 0 / 4 / 8 (8.5) / 6 and exit (0, 6, 137). Both prefabs' `exit:` lines change (E1). | The art's shallow rise; 4 m tiers keep R725's proven 0.5 m coin steps. |
| D11 | Time targets stay (bot leader 70–90 s, median 105–140 s). Expected shortfall is closed by failure first (§9), length last. | User: late slot harder (R711, R721); P61. |
| D12 | Checkpoint numbers: before the fork 0–2, risky branch 3–4, safe branch 5–6, merge 7. | Stuck-back (`SteamPawnRushLink.Unstuck.BackSpot`) offers every checkpoint with order <= the pawn's; safe numbers above risky ones keep a safe pawn off the roof. |

## 1. Frame, tiers, footprint

- Section frame: x across (east +), y up, +z the way on, metres. Entry (0, 0, 0), exit (0, 6, 137), exitYaw 0.
- Tiers: Ground 0 (forecourt, low path), Gallery 4 (J1, walkway, climb landing, bridge, court, strip), Roof 8 (V1),
  RoofHigh 8.5 (V2), Terrace 6 (terrace, runout, exit).
- Shell: hall walls x −22.6..−22 (west) and 26..26.6 (east), south wall z 0..0.6 outside the 12 m entry (|x| > 6),
  north wall z 121..121.6 outside the runout (|x| > 6); y −40..30. Entrance lintel from y 6.5 (the Mid corridor lid).
  Runout walls |x| 6..6.6 from y 6 to 13.5 (exit floor + the Late corridor's 7.5 m lid).
- Footprint: nothing solid outside z 0..137 except the south walls at |x| >= 6, z <= 0.6.
- Pit: kill volume x −22..26, y −8..−4, z 0.6..121, 1.5 s respawn; catch-all far below y −42..−40 (R725). Deep-vault
  dressing (pillars, treasure piles, knight heads, banners, piers under every platform) is colliderless grey pictures
  only, all below y −8, with the deep floor picture at y −30. Nothing flat within 12 m under a path.

## 2. Layout, beat by beat

All extents are axis-aligned boxes in the section frame. "Rail" = 1.2 m NoClimb rail, 0.3 m thick, standing just outside
the floor edge it guards. Every solid is NoClimb and named `RV …` unless it is a `Climb …` part.

### 2.1 Forecourt (beat `forecourt`, CP0)
- Floor x −22..8, z 0.6..18, top y 0; sill under the entry x −6..6, z 0..0.6.
- North edge z 18: open for the coin take-offs |x ∓ 2.2| <= 1.0 and for the low path x −22..−16; railed elsewhere.
  East edge x 8 railed. The west edge is the hall wall.
- Pictures: king carpet (purple in the art, grey here) x −5..5, z 4..12; balustrade posts and lanterns on the rails.
- CP0: `CoverFloor` over x −22..8, z 0.6..18, plus R725's entry reach box (x −14..14, y 0.3..3, z 0.6..2.6).
- Start (0, 0, 3). Signs: title "왕실 금고실"; "1. 첫 갈림"; "← 금고 회랑: 길고 안전"; "금화 더미: 짧고 위험".

### 2.2 Coin stacks, risky fork 1 (beat `coins`)
- Two lanes at x = ±2.2. Row k = 1..7 stands one 0.5 m step higher than the last; row 4 is the rest; J1 (y 4) is the
  eighth step. Edge gap along the lane line 0.85 m everywhere. Diameters shrink after the rest (harder near the top).

| Row | Ø (m) | Top y | Centre z | Near edge | Far edge |
|---|---|---|---|---|---|
| 1 | 3.6 | 0.5 | 20.65 | 18.85 | 22.45 |
| 2 | 3.4 | 1.0 | 25.00 | 23.30 | 26.70 |
| 3 | 3.2 | 1.5 | 29.15 | 27.55 | 30.75 |
| 4 rest | 5.0 (two overlapping stacks at x ±2.2) | 2.0 | 34.10 | 31.60 | 36.60 |
| 5 | 3.0 | 2.5 | 38.95 | 37.45 | 40.45 |
| 6 | 2.9 | 3.0 | 42.75 | 41.30 | 44.20 |
| 7 | 2.8 | 3.5 | 46.45 | 45.05 | 47.85 |
| J1 edge | — | 4.0 | — | 48.70 | — |

- Stacks are static ridged cylinders (grey ridges as pictures) standing up from y −4 (no solid below the kill volume's
  top), NoClimb, `CourseFloor` tops. Gold Cue rim on every top. The rest pair overlaps 0.6 m, a 2.37 m neck at x 0.
- CP1: `CheckpointBox` centred (0, 2, 34.10), size 8.8 × 3 × 4.4 (its bottom centre is on both stacks).
- No rails. Falls go to the kill volume: rows 1–3 respawn at CP0, rest and rows 5–7 at CP1.

### 2.3 Low path, safe fork 1 (beat `lowpath`)
- Floor x −22..−16, z 18..41.5, y 0 (the forecourt's west part carried on). West: the hall wall. East: rail at x −16
  (a gold curb picture on it).
- **Bars** (V02', D7) at z 20.5 / 24.0 / 27.5, each a Ø0.4 × 6.0 m bar across x −22..−16 between two bearing posts in the
  wall and rail lines. Low pose: centre 0.25 m (top 0.45). High pose: centre 1.55 m (bottom 1.35). Cycle 3.6 s: low 1.3,
  rise 0.5 (smoothstep), high 1.3, fall 0.5. Bar k runs 1.2·k s *ahead* of bar 1 (phases 0, +1.2, +2.4 in the
  `Wrap(t + phase)` convention), so a walker meets changing states, not a green wave.
  Hit: only while the bar moves; knockdown 1.0 s; push 2.5 m/s straight back (−z), no lift; per-body cooldown 2.0 s; ghost
  (let-through) 1.0 s so a knocked-down pawn under a falling bar is not pinned.
- **Doors** (V03', D8): hinge lines z 31.0 and 35.5. Each door has two leaves 3.0 m long, 3.4 m tall, 0.4 m thick: the
  west leaf hinged at x −22, the east leaf at x −16. Parked open along +z (z_h..z_h + 3) against the wall or rail; angle
  = 90° × R725 `BulkheadOut(b, side, t)` (cycle 6, leg 1.3, ramp 0.3; the halves of a door half a cycle apart; door 2
  phase +3.0). One 3 m half is always open. Shove only (no knockdown), push <= 2.5 m/s. The re-opening stroke must not
  pin a pawn against the wall or rail (push it along +z, out of the parking zone); Play check P7 counts pins.
- **Stair 1**: x −22..−16, z 41.5..53.5, 0 -> 4 (16 risers of 0.25 m on 0.75 m treads), wall west, rail east.
- Cues: a gold line riding each bar; bar lamps on the posts (Stop moving, Warn the last 0.8 s of a hold, Go otherwise);
  door floor strips per half (R725 bulkhead strips: Go / Warn 1 s / Stop); "O-O" / "O-O-O" labels at the doors.
- No checkpoint (no falls possible).

### 2.4 J1, the merge and fork 2 (beat `j1`, CP2)
- Main slab x −16..8, z 48.7..58.7, y 4. Wing x −22..−16, z 53.5..58.7 (the stair arrives at its south edge).
- Openings: south edge — the coin landings |x ∓ 2.2| <= 0.85 (`J1LandingHalf`: row 7 is Ø2.8, so 0.85 m off the lane
  line is the most a king's 1.15 m reach onto +0.5 m allows); wing south edge — the stair; north edge — the walkway
  mouth x −14..−8; east edge — the bridge mouth z 50.7..53.7. Rails everywhere else (the stair's east rail at x −16
  doubles as J1's west rail).
- Pictures: crown circle Ø6 at (−3, 4, 54). Gold edges at the walkway and bridge mouths.
- CP2: `CoverFloor` over the main slab, plus a second box over the wing.
- Sign: "2. 둘째 갈림: ↑ 망치 · 벽타기 짧음 / → 왕관 프레스 길고 안전".

### 2.5 Dial walkway, risky (beat `walkway`)
- Floor x −14..−8 (6 m), z 58.7..81.0, y 4. No rails (finial-post pictures every 3 m).
- **Hammers** (V04, D4): R725 mechanics. Axles across x at y 8.4 (4.4 m up), z 65.5 and 77.5, centred x −11; head radius
  2.9–4.3, 2.2 m along, `HammerAcross` 6.4 (the walkway + 0.2 each side); 60 °/s; `HammerPairSeconds` 0 (same phase).
  Body-height zones z 62.02..68.98 and 74.02..80.98; rest cell 68.98..74.02 (5.04 m). Hit: R725 verbatim (knockdown from
  2.5 m/s for 1.0 s, push <= 3.8 m/s straight back, alongShare 1).
- Look: each dial is a Ø7 × 0.8 disc with bezel, ticks and crown hub standing at x −15 (beside the west edge), centred on
  the axle, **riding the Spinner root** so it visibly turns; a U-frame with trunnions (pictures); crank rods from the hub to
  the head; the head drawn as a gold drum over R725's box collider. Dials and frames are pictures (no colliders), so E7
  sees no ledge beside the walkway. CameraSeeThrough on the head.
- Cues: R725's hammer floor lamps over each zone (the art's strike patches). Sign: "체스 시계: 망치가 지나가면 한 칸".
- Falls respawn at CP2.

### 2.6 Climb landing and the drawer face, risky (beat `climb`, CP3)
- Landing x −14..−8, z 81.0..87.0, y 4, unrailed; crown-circle picture.
- CP3: `CoverFloor` over the landing.
- Vault block V1: x −16..−6, z 87..103, solid from y 3 to 8 (piers below as pictures). Its south face is NoClimb except
  the climb face x −14..−8, y 4..8 at z 87.
- **Climb face** (D2, D3) — the only climbable surface:
  - `Climb face low`: x −14..−8, y 4.0..5.5, a 0.2 m plate at z 86.8..87.0 in front of V1's NoClimb body.
  - `Climb face high`: x −14..−8, y 6.5..8.0, same plane.
  - `Climb drawer k` (k = 0, 1, 2): the drawer fronts filling the band y 5.5..6.5 at x −14+2k..−12+2k, flush with the
    face (z 86.8..87.0) when in, 0.35 m out (z 86.45..86.65) when out. Each rides its own VaultMover root together with a
    NoClimb drawer body behind it (`RV face drawer body k`, 0.6 m deep) whose top is no floor (no CourseFloor) and is too
    shallow (0.35 m) to top out on. Nothing NoClimb stands in front of any climbable part, and no gaps between the fronts.
  - Drawer cycle 4.8 s: rest 3.3, out 0.3, hold 0.6, in 0.6; file phases 0, +1.6, +3.2 (at most one file is out at a
    time). Hit (YardImpact on the front, reaching 0.25 m in front): only while punching out; push 2.5 m/s toward −z plus
    0.5 up; no knockdown; a climber always lets go and drops <= 2.5 m onto the landing.
  - Gold handhold pictures (`Cue handle …`): three rows per file, on the fixed plates and riding the drawer fronts.
  - File lamps `Cue file lamp k` at the face top (y 8.1), facing −z: Stop while the drawer is out or moving; Warn in the
    last 1.0 s of the rest; Go while the next punch is >= `ClimbGoSeconds` (2.2 s) away; Off between.
  - A pawn climbs 4 m in 3.33 s + 0.45 s top-out (42 % stamina); a rook in 4.76 s (60 %). Band exposure: a climber who
    latches at the foot has its body in the band from about 0.42 s to 2.08 s.
- Sign: "벽타기: 잡기를 누른 채 앞으로 · 램프가 초록일 때".

### 2.7 Roof, risky (beat `roof`, CP4)
- V1 top y 8: apron x −16..−6, z 87..91.4; ledge x −16..−12, z 91.4..103. Open (unrailed) west edge; the apron's east
  edge (x −6, z 87..91.4) is railed because CP4 respawns there.
- Cabinet (the green chest of drawers) `RV roof cabinet`: x −12..−6, z 91.4..103, y 8..11.6, NoClimb.
- **Roof drawers** (V08 moved): three drawers at z 92.9, 97.1, 101.3 (2.4 m long, pitch 4.2), face in at x −12 (the
  cabinet face), out at x −16 (4 m, the ledge's full width), cycle 4.8 s (rest 2.4, out 1.0, hold 0.4, in 1.0, ramp
  0.25), **phases 0, +1.6, +3.2** (the wave runs toward the walker; R725's −1.5 was a green wave), knockdown 1.8 s from
  3 m/s, shell 0.3 m past the face. Sweeps go off the open west edge into the pit (respawn CP4). Safe cells between the
  drawers 1.8 m.
- CP4: `CoverFloor` over the apron.
- **Hop**: gap z 103.0..103.85 across x −16..−6 (a real pit slot), then V2 at y 8.5.
- V2: x −16..−6, z 103.85..109, top 8.5, solid from y 3. Crown chest prop `RV crown chest` x −10..−6, z 104.5..108.5,
  y 8.5..10.5 (NoClimb, crown pictures on top). North edge: drop opening x −16..−10 (gold lip), rail x −10..−6. East edge
  railed. West edge open.
- **Drop**: 2.5 m from V2 onto the terrace (y 6) at z >= 109.
- Cues: R725 drawer face lamps; gold lips at the hop and the drop.

### 2.8 Safe branch: bridge and crown-press court (beat `court`, CP5, CP6)
- **Bridge**: x 8..14, z 50.7..53.7, y 4, rails both sides; a backward emerald belt: riders are carried toward −x
  (back to J1) at 1.0 m/s (`VaultBeltSurface` and `VaultSlats` turned to run along x; emerald-cube pictures on the slats).
- **Court**: x 14..22, z 49..67, y 4; rails on the west edge (open for the bridge at z 50.7..53.7), east edge and south
  edge. No floor outside x 14..22 here.
- **Crown press** (V05, D5): `PressX` 18, `PressZ` 59, die 8 (x) × 1.6 (y) × 4.0 (z) — the court's full width; drop 3.8;
  period 5.0 s (sit 0.4, rise 1.0, warn 1.2, fall 0.25; up 2.15); wave band out 1.8 (band z 55.2..62.8), wave 0.3 s, push
  4, lift 2, knockdown 1.0; crush push 6, 0.15 beyond, 0.3 below. VaultPressWave as is.
- Look: the die is the crown chest (crown pictures on top); four chain pictures ride it and run up into a gantry beam
  (pictures: posts outside the rails at the band's corners, beam at y 15.5..16.5); the round medallion Ø8 is a floor
  picture under the die. Cues: R725's press band lamps (PressCue).
- CP5: `CheckpointBox` centred (18, 4, 52.0), size 8 × 3 × 4 (south of the band).
- CP6: `CheckpointBox` centred (18, 4, 65.0), size 8 × 3 × 4 (north of the band, right before the leaves).
- Sign: "왕관 프레스: 상자가 떨어질 때 띠 밖에서".

### 2.9 Safe branch: the leaf strip, landing and stair (beats `strip`, `stair`)
- **Strip** z 67..91: west leaves x 14..17, belt x 17..19, east leaves x 19..22. Rails at x 13.7..14 and 22..22.3.
- **Leaves** (V09', D6): two per side, z 67..79 and 79..91 (`PlateLong` 11.97, `PlatePitch` 12), 3 m wide (`PlateWide`
  2.97). Each leaf is a `VaultPlate` placed so its hinge is the belt edge (x 17 west, x 19 east) and the rail-side edge
  lifts. R725 timing: cycle 8, flat 5.2, raise 1.0, hold 0.8, lower 1.0; `PlateAngleMax` 60; warn 1.6; slip above 12°.
  West row 0, east row 1, half a cycle apart: one side is always flat. Raised leaves are NoClimb (VaultPlate builds them
  so). A raised leaf leaves an open hole between the rail and its edge; a fall there respawns at CP6 (a few metres back).
- **Belt**: x 17..19, z 67..91, −1.2 m/s along z (R518: <= 1.5), slats and emerald pictures.
- Cues: leaf rims riding the leaves (PlateCue); belt slats. Sign: "파일 바꾸기: 판이 들리면 옆 판으로".
- **Landing** x 12..24, z 91..95, y 4 (king carpet picture), rails east and west.
- **Stair 2**: x 12..24, z 95..101, 4 -> 6 (8 risers of 0.25 on 0.75), rails both sides, brazier pictures.

### 2.10 Terrace, runout, arch, exit (beats `terrace`, `runout`, CP7)
- **Terrace** y 6: east part x −6..24, z 101..121; west part x −16..−6, z 109..121. Rails: south edge x −6..12 at z 101;
  the slot mouth x −6, z 103..103.85; west edge x −16; east edge x 24; north edge z 121 outside the runout (|x| > 6).
  V1's and V2's east faces (x −6) are NoClimb walls above it.
- Props as pictures: the scales-and-chest balcony at the west end (x −16..−11, z 114..121); nothing near CP7's box centre.
- CP7: `CheckpointBox` centred (4, 6, 113), size 28 × 3 × 8 (on clear floor).
- **Runout** x −6..6, z 121..132.4, y 6, level, nothing in it.
- **Arch** z 132.4..133.0: open 12 m wide × 6 m tall (piers |x| 6..7, lintel y 12..13.5), "7" on the lintel, tied-back
  curtain pictures. 4 m level z 133..137. Exit (0, 6, 137).

### 2.11 Progress path (one route, white = black)
Points (x, y, z) and leg labels:

| # | Point | Leg into it |
|---|---|---|
| P0 | (0, 0, 0) | — |
| P1 | (0, 0, 9) | forecourt |
| P2 | (2.2, 0, 17.6) | forecourt |
| P3–P9 | (2.2, top, centre) of rows 1–7 | coins |
| P10 | (2.2, 4, 49.3) | coins |
| P11 | (−11, 4, 58.7) | j1 |
| P12 | (−11, 4, 81.0) | walkway |
| P13 | (−11, 4, 86.6) | climb |
| P14 | (−11, 8, 86.6) | climb (vertical leg, skipped by the gap check) |
| P15 | (−11, 8, 89.2) | roof |
| P16 | (−14, 8, 91.4) | roof |
| P17 | (−14, 8, 103.0) | roof |
| P18 | (−14, 8.5, 104.3) | roof |
| P19 | (−13, 8.5, 108.8) | roof |
| P20 | (−13, 8.5, 109.6) | roof (over the terrace) |
| P21 | (−13, 6, 109.6) | terrace (vertical drop) |
| P22 | (0, 6, 115) | terrace |
| P23 | (0, 6, 133) | runout |
| P24 | (0, 6, 137) | runout |

Length about 161 m (R725 200.9). Widest gap: the hop, 0.85 m.

### 2.12 Beats (first match wins; min.y near the floor for RoundPrewarm)
1 `forecourt` x −22..8, y −1..6, z 0..18 · 2 `coins` x −4.8..4.8, y −1..6, z 18..48.7 · 3 `lowpath` x −22..−16, y −1..8,
z 18..53.5 · 4 `j1` x −22..8, y 3..10, z 48.7..58.7 · 5 `walkway` x −14..−8, y 3..12, z 58.7..81 · 6 `climb` x −14..−8,
y 3..8.6, z 81..87.6 · 7 `roof` x −16..−6, y 7..12, z 87..109 · 8 `court` x 8..22.3, y 3..17, z 48.7..67 · 9 `strip`
x 13.7..22.3, y 3..10, z 67..91 · 10 `stair` x 12..24, y 3..10, z 91..101 · 11 `terrace` x −16..24, y 5..12, z 101..121 ·
12 `runout` x −6..6, y 5..14, z 121..137. Every checkpoint spot and the whole climb face lie inside a beat.

### 2.13 Obstacle spans
Static `RV span …` roots (box across x at the device line, probing the floor at the tier) for the bars, doors, press and
roof drawers; spans on the mover roots for the hammers (R725); a `Face`-probe span for the climb drawers that probes a
fixed climbable band (the low plate, y 4.75), across x −14..−8. Leaves and belts: none (R725).

## 3. Rules (`RoyalVaultRules`, Core, Unity-free)

Keep verbatim: `Cue`, `Wrap`, `Smooth`, `Hyp`, `Blink`, `JumpAirSeconds`, V03 timing (`BulkheadZ` values change),
V04 functions, V05 functions, `BeltRideSeconds`, V08 functions, V09 functions. Remove V02 hurdles, V07 pad, V10 door
and the R725 fork-2 model. Add a layout block that the builder, validators and bots read instead of retyping numbers.

- **Layout**: `ExitX` 0, `ExitY` 6, `ExitZ` 137; tiers `Ground` 0, `Gallery` 4, `Roof` 8, `RoofHigh` 8.5, `Terrace` 6;
  every extent of §2 as named constants (forecourt, low path, stair 1, J1 + wing, walkway, landing, V1, apron, cabinet,
  hop, V2, chest, drop opening, bridge, court, strip, landing 2, stair 2, terrace parts, runout, arch); `CheckpointX/Y/Z`
  (8 entries, §2); `RouteX/Y/Z` (P0–P24) and the beat names per leg.
- **V01 coins**: `TowerLaneX` 2.2, `TowerGap` 0.85, `TowerStep` 0.5, `TowerFieldZ0` 18, `TowerCount` 7, `TowerRest` 4,
  `TowerDiameter(k)` from the §2.2 table, `TowerZ(k)`, `TowerTop(k)`, `TowerFieldZ1` (= J1Z0 = 48.7), `TowerTakeoffHalf`
  1.0 (forecourt), `J1LandingHalf` 0.85, per-row `TowerGapOffLine` / `EdgeGapOffLine`.
- **V02' bars**: `BarZ` {20.5, 24.0, 27.5}, `BarPhase` {0, 1.2, 2.4}, `BarCycle` 3.6, `BarLowHold` 1.3, `BarMove` 0.5,
  `BarHighHold` 1.3, `BarDiameter` 0.4, `BarLowCentre` 0.25, `BarHighCentre` 1.55, `BarLift` 1 (0 = static low),
  `BarKnockdown` 1.0, `BarPush` 2.5, `BarCooldown` 2.0, `BarLetThrough` 1.0, `BarWarnSeconds` 0.8; `BarCentre(k, t)`,
  `BarMoving(k, t)`, `BarLowFor(k, t)`, `BarHighFor(k, t)`, `BarCue(k, t)`; the jump window over a 0.45 m bar.
- **V03' doors**: R725 timing; `BulkheadZ` {31.0, 35.5}; `BulkheadLeafLength` 3.0, `BulkheadLeafAngle(b, side, t)` = 90 ×
  `BulkheadOut`; `BulkheadBlocked(b, x, t)` for x across the low path's middle (−3..3): blocked when the leaf of that
  side reaches across past the body's near edge (leaf length × sin angle > distance from its hinge line − BodyHalf);
  `BulkheadClearFor`, `BulkheadCue` as R725.
- **V04 hammers**: `HammerAxleZ` {65.5, 77.5}, `HammerAxleX` −11, `HammerAcross` 6.4, `HammerPairSeconds` 0.
- **V05 press**: `PressX` 18, `PressZ` 59, `PressDieAlong` 4.0, `PressPeriod` 5.0; the rest R725.
- **V06' belts**: belt 0 the bridge (constant −1.0 m/s along +x), belt 1 the strip (constant −1.2 m/s along +z);
  `BeltSpeed`, `BeltTravel` (closed form), `BeltCue` (Stop: always running back), `BeltRideSeconds`.
- **V08 roof drawers**: `DrawerZ` {92.9, 97.1, 101.3}, `DrawerPhase` {0, 1.6, 3.2}, `ShelfX0` −16, `ShelfX1` −12, open
  edge z 91.4..103; the rest R725 (`DrawerFaceX` = `ShelfX1` − travel × out).
- **V09' leaves**: `PlateCount` 2, `PlateZ0` 67, `PlatePitch` 12, `PlateLong` 11.97, `PlateWide` 2.97, `PlateAngleMax` 60,
  hinge lines x 17 (row 0) and 19 (row 1); the rest R725.
- **V13 climb face**: `FaceZ` 87, `FaceX0` −14, `FaceX1` −8, `FaceFoot` 4, `FaceTop` 8, `ClimbFiles` 3, `ClimbFileWide`
  2.0, `ClimbBandLow` 5.5, `ClimbBandHigh` 6.5, `ClimbDrawerTravel` 0.35, cycle 4.8 (`ClimbRest` 3.3, `ClimbOut` 0.3,
  `ClimbHold` 0.6, `ClimbIn` 0.6), `ClimbPhase` {0, 1.6, 3.2}, `ClimbPunchPush` 2.5, `ClimbPunchLift` 0.5,
  `ClimbWarnSeconds` 1.0, `ClimbGoSeconds` 2.2; `ClimbDrawerOut(k, t)`, `ClimbDrawerFrontZ(k, t)`, `ClimbPunchIn(k, t)`,
  `ClimbFileCue(k, t)`; climbing numbers `ClimbUpSpeed` 1.2, `ClimbTopOut` 0.45, `StaminaSeconds` 8, `ClimbSeconds(h,
  scale)`, `ClimbStaminaShare(h, scale)`.
- **Fork models** (Core tests and the bots' report only): ideal-play seconds for each branch of both forks at speed v
  from a start clock t0 (coins vs low path; walkway + climb + roof vs bridge + court + strip + stair), and the
  "one failure" variants (one hammer knockdown, one drawer sweep).

## 4. Validation (`RoyalVaultValidation`)
Edit checks: E1 prefab fields = `Describe` (both prefabs, new exit); E2 materials (grey + cue colours); E3 NoClimb on
every solid except `Climb …`; E4 tops; E5 a floor under every walking route of both forks; E6 railed edges; E7 pit edges
see only the kill volume; E8 every roof-drawer sweep ends over the kill volume and every raised leaf dumps onto the belt;
E9 checkpoints rise along each branch, boxes centred on clear floor, Start on the forecourt; E10 beats cover every floor
sample, every CP spot and the climb face; E11 no state-driven movers; E12 no FinishZone; E13 entry floor and exit floor
(y 6); E14 names (`RV`, `Climb`, `Cue`, `Label`); E15 dropped (pad); **E16 face rays** (the clock tower's pattern): the
climb face is climbable at three heights (low plate, drawer fronts, high plate) and not climbable on V1's other faces,
V2, the cabinet, the chest, the drawer bodies, the hammer heads, the door leaves, the coin sides, the raised leaves and
the court rails. Play checks per device: spans and hit shells, hammer phase and zones, press, leaves dump onto the belt,
belt speeds, door leaves never pin, cues match the Rules, SectionValidator in play, a probe climber is punched off and
lands on the landing.

## 5. Bot harness (`RoyalVaultBotTest`)
- Personalities stay (Run blind and never sprinting; Sprint 3.6 m/s timing devices with small margins; Jumper 2.5 m/s
  with wide margins). Beats come from `RoyalVaultBuilder.Beats()`; floors and levels from the Rules tiers.
- Steps: `Towers` (coins), `BarWait` (jump at low with >= 0.6 s left, run under at high with >= 0.9 s left), `DoorWait`
  (BulkheadClearFor), `HammerWait`, **`Climb`** (go to a file; Jumper/Sprint wait for its Go lamp, Run climbs at once;
  hold Grab and move into the face until standing on the roof, Sprint also lunges; retry after a drop), `DrawerWait`,
  `Hop`, `Drop`, `BridgeBelt`, `PressWait`, `Leaves` (walk a flat leaf, cross the belt on Warn), `Stair`.
- Probes (`Run-RoyalVault.ps1 -Beat`): `walk | fork1 | hammers | climb | roof | fork2risky | fork2safe | strip | full`.
- Records: per-beat visits, waits, downs, falls, hits; climb seconds, punches, stamina at the climb; crossings.csv
  columns per device.

## 6. Acceptance (written before running)
- Global: 0 stuck, flung, pinned, unrecovered; >= 95 % of crossings through; full runs: bot leader 70–90 s, median
  105–140 s (the targets of spec v2 §5.3; expected short, reported honestly).
- Fork 1: low path − coins >= 3 s for Sprint and Jumper; coin falls Jumper 10–35 %, Sprint <= 45 %, Run <= 65 %.
- Fork 2: safe − risky >= 3 s for Jumper and >= 2 s for Sprint; risky >= safe in expectation for Run; a careful risky run
  with one hammer knockdown or one drawer sweep is slower than a clean safe run.
- Hammers: everyone stops at least once in the cell; downs Jumper <= 20 %, Run >= 30 %; walkway falls <= 10 %.
- Climb: Run punched 25–50 %, Jumper <= 10 %; climb 3.6–5 s; no failed top-outs.
- Roof: sweeps Jumper 5–30 %, Run >= 30 %; hop falls <= 10 %.
- Press: downs Jumper <= 15 %, Run >= 25 %; 0 pinches. Leaves: falls Jumper <= 25 %; slides Run >= 30 %.
- Bars: downs Run 15–55 %, Jumper <= 15 %; 0 pins. Doors: 0 pins; wait <= 2.5 s.

## 7. Build order
1. Rules + Core tests (`Tools/Test-NetworkCore.ps1`).
2. Builder (static shell first), components (belt and slat direction), both prefabs' exit lines; compile.
3. Validation and bots against the builder's part names; `Run-RoyalVault.ps1` probe set; compile.
4. Copy: ValidateEdit, Validate, `-Beat walk`, `-Beat climb` first, then each device probe, then full runs (seeds 7, 23)
   and `-Pieces mix`.
5. Tune through Rules knobs only, Core tests first.

## 8. Expected times (estimates)
Leader (Sprint, risky twice) about 55–62 s; median about 75–90 s — short of §6, like R725. Failure knobs first (§9).

## 9. Knobs
| Risk | Knob |
|---|---|
| Too short or easy | hammers 60 -> 72 °/s (same phase still unchainable); roof `DrawerRest` 2.4 -> 2.0; climb `ClimbRest` 3.3 -> 2.7; press period 5.0 -> 4.5; `PlateWarnSeconds` 1.6 -> 1.2; a crown-chest second climb on V2 (2.5 m, climb-rest-climb, R775) |
| Walkway push-offs > 10 % | 1.2 m rails on the rest cell only |
| Climb bland / too hard | `ClimbGoSeconds`, band height, `ClimbRest`, a fourth file |
| Bars pin or fling | `BarLift` 0 (static), high bottom 1.35 -> 1.5, move 0.5 -> 0.6 s |
| Doors pin | deeper parking recess (0.8 m) or R725's sliding bulkheads |
| Safe branch too slow for Run | bridge belt −1.0 -> −0.6 m/s, strip belt −1.2 -> −0.9 |
| Players spread at the end | fork 2 at the walkway's end (fun proposal), or R725's door behind the arch |

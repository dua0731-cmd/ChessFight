# Royal Vault rework: the reuse-first proposal (build cost and risk first)

I worked read-only: no repository file was changed and nothing was run. I opened the four art crops and read RoyalVaultRules.cs, the Builder, Hammers, Fork1, Fork2, Bridge, Door and Course partials, the parts of RoyalVaultBotTest that drive the bots and the tower controller, the face-ray check and climb rules in SectionValidator and RoyalClockTowerValidation, PawnUnstuck.Back, and the vault doc, rework notes and design v0.1.

**Unverified:** all times and percentages below are estimates. Some come from the R725 bot measurements and some from my own walking arithmetic; nothing was measured on this layout.

**The idea in one line.** Every R725 machine that matches the art stays as it is in the Rules and is moved into the art's layout. The risky line runs straight up the middle: coin stacks, dial gallery, a 4 m wall climb, a vault-block roof with drawers, then a 2 m drop to the terrace. The safe routes go round the sides: the low path on the west; on the east a bridge, the crown-press court, the emerald belts and the door leaves, then a stair.

What this means for cost and risk:
- **No new moving part, no network state, no protocol change.**
- **One new use of an engine feature:** climbing, on one static face.
- **Three R725 devices removed:** the hub hurdles, the knight pad and the time-lock door. These are about 1,050 lines and the three hardest-tuned risks.

## 1. Pitch, top view and height profile

**Pitch.** The vault is a single straight line of nerve: you jump coin stacks over the abyss, time the turning dial-hammers, climb the vault wall and walk its roof past drawers that sweep you into the deep, then drop down in front of the "7" arch.

Every slower but safer alternative is a visible detour beside that line:
- the railed low path along the west wall (gold bars to jump, castling vault doors);
- the east column: a narrow bridge into the court where the chained crown box falls on the round medallion, the emerald belts running back, and two big vault-door leaves that tip.

**Reused as they are:**
- The section frame, the forecourt, the coin stacks, the low path's corridor and stair, J1, the hammer gallery and both bulkheads keep R725's coordinates. The only change in that stretch is the dial re-dress.
- The press, belts, drawers and plates keep R725's rules and components, moved to new positions.

What is gone, and why:
- **The door.** The art has an open arch.
- **The pad.** The art shows a climb instead.
- **The hub hurdles.** The art shows bars lying on brackets.

**Top view.** Section frame: z goes up the page, x across (east is +), metres. The drawing shows layout, not exact scale.
```
 z      x: -28   -22     -14     -4  0  4  8  12      20  24
 130                             [ EXIT (0,6,130) ]
 126.6                           | 4 m runout x±6 |
 125.4 ==========================[ ARCH "7" 12x6 ]=========================
 112   +---- PLAZA / TERRACE y6  x-8..22 (CP7) ------ 6 m clear before arch ----+
       | scales+chest x-8..-4                                                   |
       +-------[drop 2 m x-1..4]----------------------------[stair top x12..20]-+
 105-112          BLOCK B y8 x-4..6 (crown chest W)    STAIRS 4->6 z104-110
 104-105          gap 1.0 m on ledge line x0..4        CARPET landing z100-104
 88-104   LEDGE y8 x0..4 |CABINET x4..8.2| 3 drawers  LEAVES 2 rows x3 z88-100
          open W edge z90.3-101.9 -> abyss             LANDING (CP6) z86-88
 84-88            APRON y8 x-4..4 (CP4)                BELTS W x12-16 / E x16-20 z72-86
 84               CLIMB FACE x-4..4, 4 m               COURT x12..20 z54-72, press die z65
 81-84            FOOT CELL (CP3)                        band z61.2-68.8, CP5 z57
 60-81            GALLERY y4 x-4..4, hammers 65.5/77.5   BRIDGE x8..12 z55-59
                  dials D8 at x-5.9 (now turning)
 50-60  J1 y4 x-22..8 (CP2 at -7,55) --------------------------------+
 38-50  STAIR 1 (0->4) x-22..-14     STACKS rows 5-7 (lanes x±2.2)
 31-36  BULKHEADS z31.4/35.4         REST y2 x-4..4 z32.2-35.8 (CP1)
 13-21  BARS z13.0/16.6/20.2         STACKS rows 1-3
 0.6-38 LOW PATH x-22..-14 y0        (abyss)              (abyss)
 0-18   FORECOURT x-14..14 y0 (CP0 at 0,0,9); low-path mouth on its W edge z0.6-8
 0      ENTRY (0,0,0), 12 m threshold, Mid corridor lid 6.5
```

**Height profile.**

The risky line, x about 0:
```
 y 8 |                                apron ledge(3 drawers)  gap  block B
 y 6 |                                  |                      |     |  \ drop  plaza ---- arch -- exit
 y 4 |                 J1 ----gallery---| climb 4 m
 y 2 |           rest                   
 y 0 | forecourt  stacks (+0.5 per row)
       z 0   18    34    50  60  65.5 77.5 84 88          104 105   112     125.4  130
     kill volume y -8..-4 under everything; catch-all at y -42..-40
```

The other lines:
- **Safe line, x about 16:** J1 (4) → bridge (4) → court with the press at z 65 (4) → belts, z 72–86 (4) → leaves, z 88–100 (4) → carpet (4) → stair, z 104–110 (4 → 6) → plaza (6).
- **Low path, x about −18:** forecourt (0) → corridor (0) → stair 1, z 38–50 (0 → 4) → J1 (4).

The total rise is 0 → 6, with an 8 m peak on the roof. This follows the art's shallow rise rather than v0.1's +10–12 m, because the newest input wins. The drama comes from the depth below. The exit therefore moves from (0, 12, 196) to (0, 6, 130), which is one `exit:` line in each of the two prefabs (check E1).

## 2. Beat by beat

Shared notes for the table:
- Every motion is the existing R725 function of ObstacleClock.
- The wording of R725's signals is unchanged: Off, Go green, Warn red blinking at 4 Hz, Stop red. Gold marks take-off and landing edges.
- Checkpoints use CoverFloor / CheckpointBox. Each box is centred on clear floor.

| Beat | z | x | y | What it is | Obstacles and exact parameters | Signals | CP | Art element |
|---|---|---|---|---|---|---|---|---|
| 0 Forecourt | 0–18 (sill 0–0.6) | −14..14 | 0 | Start, R725 slab | None | Title and fork sign; gold take-off lips at x ±2.2 ± 1.0 on the north edge | CP0 (0, 0, 9), width 26, plus the R725 entry reach box | Forecourt, purple carpet as a grey 2 cm inlay, balustrades as 1.2 m rails |
| 1R Coin stacks | 18–50 | −4..4 | 0→4 | V01 verbatim | See note 1R | Gold rims and lips (R725) | CP1 on the rest (0, 2, 34), width 8 | Coin stacks; the rest is drawn as the art's stacks 4 and 5 side by side |
| 1S Low path | 0.6–50 | −22..−14 | 0→4 | R725 corridor, 8 m between 1.2 m rails | See note 1S | Gold line on each bar; bulkhead floor strips Go / Warn 1 s / Stop; O-O / O-O-O labels | None (no falls) | Wall gallery, 3 bars, long chest, 2 groups of door slabs |
| J1 | 50–60 | −22..8 | 4 | R725 slab | None. North opening x −4..4 (as in R725); new east opening z 55–59 | Fork-2 sign; Ø6 crown inlay | CP2 (−7, 4, 55), width 30 | Merge platform and crown circle |
| 2R Dial gallery | 60–84 | −4..4 | 4 | R725 walkway, unrailed; WalkZ1 83 → 84 | See note 2R | R725 floor lamps under each sweep (the art's strike patches): Stop at body height, Warn 1 s before, Go 1 s after | CP3 on the foot cell (0, 4, 82.5), width 8 (box z 81–84) | Dials, spindles, mallets, strike patches, crown circle at the walkway's end |
| 3R Wall and roof | 84–112 | −4..8.2 | 4→8 | Vault blocks A and B | See note 3R | Gold hand-holds and top lip (Cue pictures with no collider); drawer faces Warn / Stop (R725); gold lips at the gap and at the drop | CP4 on the apron (0, 8, 86), width 8 | Climbing pawn, roof route, chests |
| 2S Bridge and press court | 54–72 (bridge z 55–59) | Bridge 8..12, court 12..20 | 4 | 4 × 4 m railed bridge; 8 m court | See note 2S | Cue ring on the medallion's rim using PressCue: Go / Warn / Stop | CP5 (16, 4, 57), width 8 (box z 54.5–60.5, before the wait line at 60.9) | Bridge, chained crown box, round medallion, gantry |
| 3S Belts, leaves, stair | 72–110 | 12..20 | 4→6 | See note 3S | See note 3S | R725 belt-mouth strips and moving slats, with emerald-cube pictures riding the slats; plate rims ride their plates | CP6 on the landing (16, 4, 87), width 8 | Emerald belts, tilted vault-door leaves, king carpet, stair |
| 4 Plaza and arch | 110–130 | −8..22, then ±6 | 6 | Merge 2, regroup slab 30 × 13.4 m | None. Nothing stands in z 119.4–125.4. Terrace props sit at x −8..−4 | "7" on the lintel | CP7 (7, 6, 117), width 30 | Terrace with scales and chest, curtained arch |

**Note 1R, coin stacks.**
- Two lanes at x ±2.2. Rows k = 1..7 at z 20.65, 25.10, 29.55, [rest], 38.45, 42.90 and 47.35.
- Each stack is Ø3.6 with a 0.85 m gap. Tops rise 0.5 m per row, and J1 is the eighth step.
- Row 4 is the rest, 8 × 3.6 m at y 2.
- Static, so it needs no span. Falls go back to CP0 or CP1.

**Note 1S, low path.**
- **Three static gold bars** at z 13.0, 16.6 and 20.2. Each is a Ø0.4 capsule log at y 0.2–0.6 (top 0.6 m), 7.8 m long, with NoClimb. Two bearing blocks, 0.5 × 0.9 × 0.8 m, sit in the rail line.
- **Long chest:** 3.5 × 1.0 × 0.8 m, in the west rail line at z 23.5–27.
- **Bulkheads:** V03 verbatim at z 31.4 and 35.4.
  - Two panels of 4 × 3 × 0.8 m, each sliding 4 m.
  - Cycle 6 s: leg 1.3, ramp 0.3, rest 1.7. The two halves run 3 s apart, and bulkhead 2 runs 3 s after bulkhead 1.
  - Shove only, at most 4.5 m/s. Warning 1 s.
- **Stair 1:** z 38–50, 16 risers of 0.25 m on 0.75 m treads (verbatim).

**Note 2R, dial gallery.**
- V04 verbatim. Axles at (0, 8.4, 65.5) and (0, 8.4, 77.5).
- Head 8.4 × 1.4 × 2.2 m at radius 2.9–4.3. 60°/s, the two hammers half a turn (3 s) apart, sweeping toward −z at the bottom.
- Body-height zones z 62.0–69.0 and 74.0–81.0. The rest cell is z 69–74.
- Knockdown at 2.5 m/s or more for 1.0 s; push at most 3.8 m/s, straight back.
- **The Ø8 dials now ride their Spinner roots**, so they turn. The head is drawn as a gold drum on a spindle from the hub over the unchanged box collider.

**Note 3R, wall and roof.**
- **Climb face:** a 0.2 m box at z 84.0–84.2, x −4..4, y 4..8, named `Climb vault face`, with no NoClimbSurface. It is the only climbable collider in the vault, and the NoClimb block body starts behind it at z 84.2.
  - A pawn climbs it in 3.33 s plus a 0.45 s top-out, using 42 % of its stamina.
  - A rook needs 4.76 s, 60 % of its 6.7 m bar. Both are inside the clock-tower limits (55 % and 80 %).
- **Apron:** x −4..4, z 84.2–88.
- **Ledge:** x 0..4, z 88–104.
  - Cabinet (the chest of drawers): x 4..8.2, y 7.4..11, z 90.3–102.1.
  - Three V08 drawers at z 92.0, 96.2 and 100.4. Each is 2.4 m long, travels 4 m westward and runs a 4.8 s cycle: rest 2.4, out 1.0, hold 0.4, in 1.0, ramp 0.25.
  - **Phases 0, +1.6 and +3.2 s.** The wave runs against the walker; R725's −1.5 s lag was a green wave at a run.
  - Knockdown at 3 m/s or more for 1.8 s. Each sweep pushes the pawn west off the open west edge (z 90.3–101.9) into the abyss.
- **Gap:** 1.0 m and level, at z 104–105.
- **Block B:** x −4..6, z 105–112. The crown chest at x −4..−1 is a NoClimb prop.
- **Drop:** an opening at x −1..4 on the north edge, 2 m down to the plaza.

**Note 2S, bridge and press court.**
- V05 with PressX 16 and PressZ 65.
- **The die becomes a squarer crown box: 8 × 4.0 × 1.6 m** (DieAlong 2.4 → 4.0), dropping 3.8 m.
- **Period 5.0 s** (4.5 → 5.0): sit 0.4, rise 1.0, up 2.15, warn 1.2, fall 0.25.
- The band is z 61.2–68.8, which matches the Ø8 medallion.
- Wave 0.3 s, push 4, lift 2, knockdown 1.0 s; crush 6 m/s.
- A run's safe-entry window is 1.44 s per 5 s (R725's was 1.58 s per 4.5 s).
- NoClimb cabinets at x 10.5..12 and 20..21.5, z 60–70, up to y 9, make the band the court's full width.
- Four chain pictures ride the die and slide into a gantry beam at y 15–16.4, so the chains visibly hold the box.

**Note 3S, belts, leaves and stair.**
- **Belts (V06):** z 72–86.
  - West belt x 12..16, always −1.0 m/s.
  - East belt x 16..20: 0 or −1.5 m/s in 5 s halves, ramps 0.5 s, warning 1 s.
- **Landing:** z 86–88.
- **Leaves (V09):** PlateZ0 88, PlateCount 3, giving 2 rows of 3 plates of 4 × 4 m (z 88–100).
  - Rows are hinged at x 12 and x 20 and run 4 s apart.
  - 8 s cycle: flat 5.2, raise 1, hold 0.8 at 50°, lower 1. Warning 1.6 s. Slippery above 12°.
- **Carpet:** z 100–104.
- **Stair:** z 104–110, 8 risers of 0.25 m on 0.75 m treads (18.4°). The stair top is z 110–112 at y 6.

## 3. Forks

### Fork 1, at the forecourt

**Risky way: the stacks.**
- From CP0 to the J1 landing (2.2, 4, 50.6) is about 42 m, with 8 jumps over the abyss.
- Estimated times:

| Bot | Time |
|---|---|
| Jumper, clean | 13–16 s (R725 measured the tower beat at 10–16 s) |
| Sprint | about 11 s |
| Run | about 13 s, plus falls |

- Falls cost about 5–7 s each: back to CP0 from rows 1–3, or CP1 from rows 5–7.

**Safe way: the low path.**
- About 63 m to the J1 landing (−18, 4, 50).
- Times: Jumper about 30 s, Sprint about 22 s, Run about 31 s. The Run figure includes bar staggers and bulkhead shoves.
- No falls.

**Balance:** safe minus risky is at least 11 s for every bot type, which meets R725's line of at least 3 s.

**Why the short way is harder:**
- every stack is a jump with a pit below;
- the take-off openings are only 2 m wide per lane;
- fall rates were measured in R725.

The low path only costs tempo.

### Fork 2, at J1 (the art's fork position)

**Risky way.** Gallery, then climb, then roof, then drop.
- From the J1 landing it is 73 m, 6 m of it vertical.
- Fixed costs: hammer waits about 3 s, the climb 3.8 s, drawer waits about 3 s, the gap and drop about 0.8 s.

**Safe way.** Bridge, court, belts, leaves, stair.
- From the J1 landing it is 92.5 m.
- Costs: press wait about 1.6 s, belts about 1.5 s, leaves about 0.7 s.

The fork's mouths are about equally near the stacks' landing: the gallery is 9.7 m away, the bridge 8.7 m.

**Times from the J1 landing to the plaza** (estimates):

| Bot | Risky | Safe | Safe minus risky |
|---|---|---|---|
| Jumper (2.5 m/s) | 37.1 s | 40.8 s | +3.7 s |
| Sprint (about 3.1 m/s) | 31.8 s | 33.6 s | +1.8 s |
| Run (blind) | about 42 s | about 43 s | about 0 |

- Run's risky time includes hammer downs (R725: 97 % per hammer, about 4.5 s each) and drawer sweeps (about 30 % × 6.6 s).
- Run's safe time includes press downs (about 75 % × 3 s) and leaf falls (about 40 % × 4 s).
- Players arriving from the low path are further from the bridge: risky 41.4 s, safe 48.1 s.

**Why the short way is really harder (B1, the R722 complaint):**
- it holds four things that cost a careful player time: two knockback hammers, a stamina-limited climb, a 4 m drawer ledge whose sweeps drop you into the pit, and the gap;
- the safe way's only fall device sits 2 m after a checkpoint, so a fall costs about 4 s;
- **one hammer knockdown (about 4.5 s) or one sweep (about 6.6 s) already makes a careful risky run slower than a clean safe run** (41.6 or 43.7 s against 40.8 s).

That last point becomes an acceptance line (§8).

**Merges and 6v6 mixing:**
- **J1 (30 × 10 m):** everyone, after fork 1.
- **The plaza (30 × 13.4 m):** everyone, before the arch.
- **Choke points where the teams jostle:** the bridge (4 m), the climb face (8 m wide, about 8 climbers at once), the drawer cells (1.8 m, room for one standing pawn) and the stacks' 2 m take-offs.
- **The two fork-2 branches stay in sight of each other** across an abyss at least 3.8 m wide: from the cabinet face at x 8.2 to the court cabinet at x 10.5, and more beside the open belts and leaves. This keeps the branches visible to each other (B12) and makes cross-jumps impossible. The roof's east side is the cabinet, and the safe column is railed.

## 4. Below the paths

- **Kill volume over the pit:** x −28..24, y −8..−4, z 0.6–125.4, respawning after 1.5 s. A catch-all box sits at x −40..36, y −42..−40, z −10..140.
- **E7 still holds.** Rays 1 m outside every platform edge meet only the kill volume. Under the ledge's open edge (x < 0, z 90–102) there is no block body. The vault blocks are solid only inside their footprints.
- **The deep vault is grey pictures with no collider:**
  - R725's 2 × 2 m piers under every slab;
  - shelves of chests, pillars and knight statues on the hall walls and the pit floor at y −12 or lower.
  - Nothing flat stands between y −10 and the walkways near a route, so nothing reads as a lower floor.
  - Chandeliers, candles and banners are left to the art pass (stage-3 rules).

**Respawns:**

| Where the pawn falls | Respawn |
|---|---|
| Stacks rows 1–3 | CP0 |
| Rest and rows 5–7 | CP1 |
| Gallery (pushed off by others) | CP2, as in R725 |
| Drop from the climb face | Lands on the foot cell, no kill (CP3 holds) |
| Swept off the ledge, or missing the gap | CP4 (apron) |
| Leaves | CP6 (2 m back) |

The low path, J1, court, belts, plaza and runout have no expected falls.

**Checkpoint order and stuck-back.** Every way's checkpoints rise in number: risky CP2 → 3 → 4 → 7, safe CP2 → 5 → 6 → 7.

The two branches are separated by the abyss, so a pawn only ever reaches its own branch's checkpoints. PawnUnstuck.Back chooses only among checkpoints the pawn has reached, so it never sends a pawn to the other branch.

The ProgressPath runs along the stacks and the safe column, as in R725. A check in the validator should confirm that a pawn stuck on the gallery is sent back to CP2.

## 5. Ending (R690)

The ending runs:
1. The plaza: the merge, with CP7.
2. At least 12 m of level floor after the last strong device: the leaves end at z 100, the drawers at z 102.
3. Nothing in the 6 m before the arch.
4. The open arch: 12 × 6 m at z 125.4–126.6, no door, "7" on the lintel, tied-back curtains as grey pictures on the piers.
5. 4 m of level floor (x ±6, walls 6..6.6 up to y 13.5, which is the Late corridor's 7.5 m lid).
6. The exit at (0, 6, 130).

The art's inner hall is the ending section, not vault geometry.

**No regroup device survives.** V10 is dropped because the art shows an open arch. The plaza only mixes the two fork-2 streams, which arrive within about 2–4 s of each other for careful players. Risk and knob are in §9.

## 6. Totals

- **Path lengths:**

| Route | Length |
|---|---|
| Risky and risky | about 136 m (6 m vertical) |
| Safe and safe | about 191 m (+40 %) |
| Mixed routes | 152–169 m |
| ProgressPath (stacks lane, then the safe column) | about 152 m (R725: 200.9 m) |

- **Floor footprint:** x −28.6..24.6 by z 0–130, so 53 × 130 m.
- **Heights:** 0 / 4 / 8 / 6.
- **Checkpoints:** 8 (CP0–CP7; 800-numbered... in a round, 400–407).
- **Beats:** 9.
- **Expected times** (my walking arithmetic, calibrated on R725's 206 m giving a 64–71 s bot leader):

| | Bots | Humans (×1.1) |
|---|---|---|
| Leader | about 50–56 s | about 55–62 s |
| Median | about 66–74 s | about 73–81 s |

  That is 12–15 s under R725 (which included a 3.9 s average door wait) and well short of v0.1's 80 s leader and 120 s median.
- **Why it is shorter:** the art's two side-by-side forks are compact, and the door is gone.
- **What I propose:** accept the shorter vault, since a full round is already over 13 minutes against v1.0's 8–10 minutes. If the user wants v0.1's times, use knob K-len (§9: about +5–6 s on the leader and +7–9 s on the median for about 60 lines). Adding plain metres goes against P61.

## 7. Concept art mapping

| Art element | Verdict | Reason |
|---|---|---|
| Forecourt, carpet, balustrades, lanterns | Kept | Grey inlay, 1.2 m rails, picture posts |
| 6 staggered coin stacks with shrinking diameters | Changed to 2 lanes × 7 rows of Ø3.6, the rest drawn as two fat stacks (the art's stacks 4 and 5) | Measured R725 limits: 0.5 m steps (0.55 made bots fall), 0.85 m gaps, two lanes so 12 players do not queue, a rest checkpoint so falls stay cheap. The art hides the 7th step. Varied diameters are a later knob |
| Low path along the left wall | Kept (R725 corridor and stair) | The art does not show the climb to J1; the 12 m stair stays |
| 3 gold bars on bearing blocks | Kept, static, top lowered from about 1 m to 0.6 m | A hip-high bar cannot be jumped (feet reach 0.87 m). Static removes about 475 lines of hurdle tuning |
| Long green chest | Kept as a prop in the rail line | Decor only |
| 2 groups of vault-door slabs | Kept as R725 castling bulkheads drawn as framed doors with a crown boss | Static slabs leaving a free lane would be pointless (R301). The art's panel orientation is ambiguous |
| Merge platform and crown circle | Kept (J1, CP2) | |
| Fork 2 at J1: a side bridge and the gallery straight on | Kept | Brief 4's reading. Crop c_full shows the J1 → court walkway |
| Two dials with spindles and mallets | Kept with V04 motion; the dials now turn with the hammer | The mallet must cover the full width (span rule). It is drawn as a drum over R725's collider, so no new tuning |
| Strike patches | Kept as R725's floor lamps | |
| Pawn climbing the block's handle face | Kept: a real 4 m climb with gold Cue hand-holds | It is the art's clearest new element and the user asked for climbing (R787, B13). The engine feature is static, so there is no online risk |
| Roof over the vault blocks with chests | Kept; R725's drawers slide out of the chest of drawers | The art draws drawer handles; V08 is measured. Sweeps fall into the abyss, not onto the belts, which removes the drop-onto-belts special cases |
| Roof → terrace link | Kept as a 2 m drop | The art's likeliest reading; landing at about 8 m/s does not knock down |
| Bridge | Kept, 4 m wide, railed | |
| Light-blue strip with an emerald at the court entry | Kept only as a flush picture | No readable function |
| Crown box on 4 chains over a round medallion | Kept: V05 band press with an 8 × 4 m crown box, chains and gantry; band = medallion | The press must cover the full width with no walking past it (B2), so the court is the die's 8 m wide. A round wave would cost 150–200 new lines |
| Three belts with a marble strip between B and C | Changed: two side-by-side belts that are the floor (V06) | A fixed strip is a free lane (R653, R725's own finding). Emerald cubes ride the slats |
| Order: press, then belts, then leaves | Kept | |
| Two tilted leaves flanking a strip | Changed: V09, two rows of 3 plates hinged on the outer edges, inner edge lifting over the walk; no strip | An outward lean over a fixed strip tips riders inward and leaves a free lane. The leaves behave as a tipping floor, while the low path's doors are a gate (B18) |
| King carpet, 5-step stair | Kept as a carpet landing and an 8-riser 2 m stair | |
| Side terrace with scales and chest | Kept as props at the plaza's west end, off the path | |
| Open curtained arch | Kept (12 × 6 m) and "7" added | R690 rule |
| Inner hall with statues | Not vault geometry | It is the ending section (footprint rule) |
| Deep vault below | Kept as pictures | |
| No time-lock door | Door dropped | Follows the art |
| Almost no rails | Partly | The risky gallery and ledge are unrailed; safe routes keep rails for zero falls |
| Fallen pawns at the door slabs and court entry | Consistent | Bulkhead shoves and press knockdowns |

## 8. Build plan

**Reused unchanged:**
- **Components:** VaultMover, VaultCue, VaultPlate, VaultBeltSurface, VaultSlats, VaultPressWave, RoyalVaultLook, RoyalVaultSection.
- **Rules blocks:** V01, V03, V04, V06 speeds, V08 timing, V09 timing, plus the helpers and JumpAirSeconds.
- **Builder code:** Towers, Bulkhead, the Hammer core, the press die, crush and wave, the drawer loop, the plate loop, and the Stair, FlightZ and Slab helpers.
- **Validator:** the roughly 1,250-line framework, E2, E10–E13, P2, P3, P4, P6–P8.
- **Bot harness:** the lifecycle, Drive, the watches, the records, and the controllers for towers, bulkheads, hammers, press, belts, drawers and plates.

**Changed constants only:**
- **Press:** PressX/Z 16 / 65, DieAlong 4.0, Period 5.0.
- **Belts:** x 12 / 16 / 20, z 72–86.
- **Drawers:** ShelfX0/X1 0 / 4; DrawerZ 92.0, 96.2, 100.4; phases 0, +1.6, +3.2; open edge 90.3–101.9.
- **Plates:** PlateZ0 88, PlateCount 3, centre x 16 (BridgeHalf becomes a centre parameter).
- **Hammers:** WalkZ1 84.
- **Exit:** ExitY / ExitZ 6 / 130.
- **Tiers** move into Rules (Ground 0, Gallery 4, Roof 8, Plaza 6), so the validator and bots stop hard-coding them.

**New parts, all low risk:**

| New part | Physics or online risk |
|---|---|
| The climb face | Engine climbing. No host state, no new component. The camera faces it, because OrbitCamera follows from behind and the face points −z |
| Static bars | None |
| Roof blocks and gap | None (static) |
| Dial riding its Spinner | None (a picture on a mover) |
| Chain pictures riding the die | None |
| Court cabinets, plaza and arch at y 6 | None |

**Removed:**
- V02 hurdles: Rules about 50, builder about 95, bots about 250, tests about 80.
- V07 pad: about 100, plus E15, P10 and IntendedGap.
- V10 door: about 550.
- ForkTwoDropCost and the drop-onto-belts re-routing (ShelfDrop, FromBelts).

**Validation:**
- E1: the new exit line in both prefabs.
- E3 skips `Climb ` objects; E14 accepts a `Climb ` prefix. SectionValidator's `RV ` rule is untouched because the face is not named `RV`.
- **New E16 face-ray check** (copy of RoyalClockTowerValidation.Faces, about 30 lines):
  - climbable: three rays at the face;
  - not climbable: the block's sides, the cabinet, the drawers, the crown chest, block B's north face, the court cabinets, the dials, the hammer heads, the bulkhead panels and the stack sides.
- E8 becomes "every drawer sweep lands in the kill volume".
- Rewrite the data in E4–E7, E9, Collect, Plan and the cameras. Drop P5 and P10.

**Bot harness:**
- **Probes:** walk, fork1, gallery, **climb**, **roof**, court, leaves, fork2safe, fork2risky, full. Update the `-Beat` ValidateSet in Run-RoyalVault.ps1 to match.
- **New Climb step (about 80 lines):**
  1. At the foot cell, send Move +z, Aim +z and **Grab** (CharacterCommand already has Grab) until the bot stands on the roof (y above 7.6).
  2. After a stamina drop, retry after 1.3 s.
  3. The stuck watch counts height gained.
  4. Write CSV columns for climb seconds, drops and stamina at the start of the climb.
- **Other new steps:** BarJump (about 15 lines, jump 0.9 m before each bar), GapJump (about 20), Drop (about 10).
- Use RoyalVaultBuilder.Beats() instead of the SpecBeats copy. Read Floors and Level from the Rules tiers.

**New acceptance lines:**
- **Global:** 0 stuck, flung, pinned or unrecovered; at least 95 % pass; leader 50–65 s and median 65–90 s for bots. The v0.1 numbers stay recorded as a reference.
- **Climb:** Jumper first-try success at least 95 %; Sprint stamina drops at most 20 %; 3.6–4.5 s per climb; no failed top-outs.
- **Roof:** sweeps Jumper 5–30 %, Run at least 30 %; gap falls at most 10 %; no pinches.
- **Leaves:** falls Jumper at most 25 %, Sprint at most 40 %, Run at least 30 %.
- **Kept from R725:** stacks, press, belts and hammers.
- **Fork 1:** safe minus risky at least 3 s for Sprint and Jumper.
- **Fork 2:**
  - safe minus risky at least 2 s for Jumper and at least 0 for Sprint;
  - **a risky run with one knockdown or one sweep, minus a clean safe run, is at least 0 for Jumper.**

**Core tests:**
- Bulkheads, belts, towers and clock stay verbatim.
- Hammers, press, drawers and plates need constant edits.
- Rewrite "layout and route" and "fork 2 balance".
- Replace "hurdles" and "hurdle knock" with a test that the static bars are reachable.
- Drop "pad" and "door".
- Add "climb" (at most 55 % of a pawn's stamina and 80 % of a rook's) and "gap" (within a king's reach of 1.38 m).

**Size:** about 2,300–2,800 lines touched. That is below brief 2's cheapest path (2,500–3,000) and includes the climb.

**Order:**
1. Rules and Core tests (`Tools/run-tests-linux.sh --compile`).
2. Static build, then ValidateEdit with E1–E16.
3. Bot walk probe.
4. **Climb probe first among the devices**, because it is the only unknown.
5. Each moved device with its P-check and probe.
6. Full runs with seeds 7 and 23, then `-Pieces mix`.
7. Docs.
8. Commit and push.

Course Prefab Test opens the vault with **key 9**; several docs still say 7.

## 9. Fun risks and knobs

| Risk | What to watch | Knob |
|---|---|---|
| Section too short (§6) | Bot leader under 50 s, median under 65 s | First add failure: hammers 60 → 72°/s with a 2.5 s pair (R725 knob), PlateWarn 1.6 → 1.2. Then **K-len**: a block C with drawers 4–5 on a second ledge (+9 m of roof), +1 plate per row and +5 m of stair-top walk; ExitZ about 139 |
| Fork-2 balance (Jumper +3.7, Sprint +1.8 estimated) | The fork-2 lines in §8 | Bridge length (court x offset); DrawerRest 2.4 → 2.0 (slows the roof); WestBeltSpeed −1.0 → −1.2; the climb height |
| A failed risky run still faster than a safe one | The B1 line | Hammer knockdown 1.0 → 1.3 s; DrawerRest |
| Climb feels bland, or sprinters arrive winded | Climb drops and seconds | Face 4.0 → 3.6 m; shift the drawer phases so the ledge starts later; if still bland, a ClimbPeel strip later |
| Queue at the 1.8 m drawer cells (6v6) | Waits on the roof | DrawerZ spacing 4.2 → 4.8 |
| Static bars feel dull | Low-path time | Bar 2 becomes a lifting bar (VaultMover, shove only) |
| Leaves too deadly for the "safe" way | Leaf falls | PlateAngleMax 50 → 40; PlateCycle 8 → 8.8 |
| No regroup at the end | Spread at the plaza in 6v6 | Accept, as the art does. Otherwise a V03 panel pair across the arch, which is not in the art |
| Wayfinding at J1 and at the wall | Human test | Two signed mouths; the crown box and gantry tall enough to see from J1; gold hand-holds; the sign "잡기 누른 채 앞으로" |
| Camera near the dial | Pictures of the gallery | CameraSeeThrough on the dial |
| Pawn landing on pawn at the drop | Drop knockdowns | The drop is only 2 m (about 8 m/s), below the knockdown limit |

**Key files:**
- C:\유니티\ChessFight\Assets\Scripts\Core\RoyalVaultRules.cs
- C:\유니티\ChessFight\Assets\Scripts\PawnRush\RoyalVaultBuilder.cs and its partials (.Fork1, .Hammers, .Fork2, .Bridge, .Door, .Course, .Cues)
- C:\유니티\ChessFight\Assets\Scripts\PawnRushEditor\RoyalVaultValidation.cs
- C:\유니티\ChessFight\Assets\Scripts\PawnRushEditor\RoyalVaultBotTest.cs (Drive at line 876; Towers at 984)
- C:\유니티\ChessFight\Assets\Scripts\PawnRushEditor\RoyalClockTowerValidation.cs (Faces, lines 160–194)
- C:\유니티\ChessFight\Assets\Scripts\PawnRush\SectionValidator.cs (the `RV ` rule, lines 27–28)
- C:\유니티\ChessFight\Assets\Scripts\Core\PawnUnstuck.cs (Back, lines 66–86)
- C:\유니티\ChessFight\Assets\Scripts\RagdollLab\LabAutoTest.ClimbMoves.cs (Grab + Move climb input)
- C:\유니티\ChessFight\Tests\Network\NetworkCoreTests.cs
- C:\유니티\ChessFight\Tools\Run-RoyalVault.ps1
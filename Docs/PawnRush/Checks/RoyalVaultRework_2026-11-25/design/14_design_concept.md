# Royal Vault rework proposal: concept-art fidelity first (one proposal)

**Status:** read-only work; no repository file was changed. I checked the numbers below in `RoyalVaultRules.cs`, `SectionValidator.cs`, `Course01Validator.cs` (span and climb checks), `CourseBuilder.cs` (Checkpoint, CoverFloor, CheckpointBox), spec v2 (§1.3, §1.12, §2.5–2.7, §5.3), vault doc §3–§8, design v0.1, the clock tower doc's climb table, and the concept-art crops (`c_*.png` and `sub_art/y*.png`).

## 1. Pitch, top view, profile

**Pitch.** The vault becomes the hall the picture shows instead of a straight line of beats.
- **Fork 1** splits at the forecourt. The coin stacks go straight on and up over the deep vault. The vault-wall gallery goes left, past three sliding gold bars and two pairs of swinging vault doors.
- **Fork 2** splits on the crown-circle merge (J1), before any hammer, as drawn:
  - **Near and hard:** straight on along the dial gallery. Two turning vault dials swing gold mallets over an unrailed walkway. Then you climb the handle-studded face of a green vault block while its drawers punch out, cross the block roofs and drop onto the terrace.
  - **Far and easy:** sideways over a gem conveyor bridge. Cross the round crown dais between drops of the chained crown box, walk the marble strip, and change between the two big vault-door leaves. Then the king-carpet landing and stairs.
- **End:** both branches merge on the scales terrace, then a level treasure room, the open curtained "7" arch and the exit. No time-lock door.
- Everything stays grey. Every drawn element has a gameplay role or is a colliderless picture.

**Levels:**
- L0 = y 0 (forecourt, gallery).
- L1 = y 3 (J1, dial walkway, bridge, dais, strip).
- L2 = y 7 to 7.5 (vault-block roofs).
- L3 = y 5 (terrace, runout, exit).

The art's rise is shallow and its drama is the depth below, so the exit drops from (0, 12, 196) to **(0, 5, 140)**. That means editing the `exit:` line in both prefabs (E1) and `ExitY`/`ExitZ`.

**Top view** (z up the page, x across, metres, not to scale):

```
z140 ─────────── EXIT (0,5,140) |x|<=6 ─────────────
z136              [ARCH "7" 12x6, curtains]
z124-136          [runout / treasure room x±6, y5] CP5
z112-124  [TERRACE / merge x -14..26, y5, CP4; scales balcony x -14..-8 (props)]
            ^ drop 2.5 m (gold lip x -10..-5)      ^ stair top x 10..20, z 98..112 (y5)
z104.85-112 [V2 roof x -12..-4, y7.5]              | stairs z 92..98 (y3->5) x 10..20
            hop 0.85 m, +0.5                       | carpet landing z 88..92 (CP3)
z92-104   [V1 roof x -12..-2, y7, crown chest]     | strip x 12.5..17.5, y3, z 57.5..88
z92  ====CLIMB FACE x -10..-4 (4 m, 3 drawers)==== |  leaves W/E z 68..76 over a gap,
z86-92    [climb landing x -12..-2, y3] CP2        |  return belts x 10.3..12.5 / 17.5..19.7
z48-86    [DIAL WALKWAY x -10..-4, y3, no rails]   | dais r5, centre (15,3,52.5), crown box
          dials at x -11; H1 axle z 58, H2 z 74    | landing x 10..20, z 42..47.5
z38-48 [J1 x -12..6, y3; wing x -22..-12 z45.5..48] CP1 ==bridge belt x 6..14, z 39..42 ==>
z18-38  LOW PATH x -22..-16 y0       COINS S1..S6 x -4.4..+2.1 (tops 0.5 .. 2.5)
        bars z20/23/26, doors z29/33, stair z36.5..45.5 (y0->3)
z0.6-18 [FORECOURT x -22..8, y0, carpet] CP0
z0       entry 12 m (0,0,0)
```

**Height profile** (risky line above, safe line below):

```
risky: 0 ─coins 0.5/1/1.5/2/2.5─ J1 3 ── walkway 3 ── climb 3→7 ─ V1 7 ─hop─ V2 7.5 ─drop─ terrace 5 ── exit 5
safe : 0 ── gallery 0 ── stair 0→3 ─ J1 3 ─ bridge 3 ─ dais 3 ─ strip 3 ─ stairs 3→5 ─ stair top 5 ─ terrace 5
pit  : kill box y -8..-4 under everything; deep-vault pictures only, all below y -8; catch-all -42..-40
```

## 2. Beat by beat

All timing lives in `RoyalVaultRules` as pure functions of ObstacleClock. Cue colours: Go green, Warn red blinking at 4 Hz, Stop red; gold marks static edges.

| Beat | z | x | y | What | Obstacle parameters | Signals | CP | Art element |
|---|---|---|---|---|---|---|---|---|
| 0 Forecourt | 0.6–18 | −22..8 | 0 | Wide marble court with a carpet picture. Take-off lip at z 18 open only for x −2.2..0.2; rail stubs elsewhere. The gallery mouth x −22..−16 stays open. | none | Gold lip; signs "1. 첫 갈림" and "← 금고 회랑: 길고 안전" | **CP0** (−7, 0, 9), CoverFloor over the whole court | Forecourt, king carpet, balustrades |
| 1a Coins (risky) | 18.85–37.2 | −4.4..2.1 | 0.5→2.5 | 6 static ridged coin stacks over the pit, staggered as drawn, edge gaps 0.85 m. See the stack table below. Then a +0.5 m hop onto J1. | 6 rises of 0.5 m. Required hops within king reach (≤1.15 m on +0.5). | Gold rim on every top; J1 lip x −2.4..0.4 open, stubs elsewhere | falls → CP0 | 6 coin stacks, shrinking diameters, a side-by-side pair |
| 1b Gallery (safe) | 18–36.5 | −22..−16 (6 m wide) | 0 | Against the treasure-shelf wall (pictures). Rail on the open side: 2.4 m beside the bars, 1.2 m elsewhere. The long green chest is a picture recessed into the wall. | **Bars B1–B3:** see bars below. **Doors D1/D2:** see doors below. | Gold strip on each bar top; R725 door floor strips per half (Go/Warn/Stop) | none (no falls possible) | 3 gold bars on bearing blocks; 2 door groups parked parallel to the wall |
| 1b Stair 1 | 36.5–45.5 | −22..−16 | 0→3 | 12 risers of 0.25 m on 0.75 m treads (18.4°), rails both sides, onto J1's wing | none | none | none | Hidden in the art behind door group 2 |
| J1 merge | 38–48 (wing 45.5–48) | −12..6 + wing −22..−12 | 3 | 28 m wide where both forks meet; the 6v6 crowds mix here. The bridge leaves its SE corner (x 6, z 39–42); the walkway leaves its north edge (x −10..−4). | none | Crown-circle picture at (−3, 43) | **CP1** (−3, 3, 43), CoverFloor main slab, plus a second box over the wing | Purple crown circle; fork 2 at J1 |
| 2 Dial gallery (risky) | 48–86 | −10..−4 (6 m) | 3 | No rails; finial-post pictures every 3 m. Two dials (disc Ø6.4, 0.8 thick, hub at y 6.4) on pit pedestals at x −11. | **Hammers H1/H2:** see hammers below. | `Cue strike patch i` on the floor over each zone (HammerCue) | falls → CP1 | Two dials with mallets; purple strike patches |
| 3r Climb | 86–92 landing; face at z 92 | landing −12..−2; face −10..−4 | 3 → 7 | **Climb face** 6 × 4 m on the south side of vault block V1; it is the only climbable surface in the vault. | **Face drawers F1–F3:** see climb face below. | 8 gold `Cue handle k` pictures in 3 rows ("climb here"); drawer fronts Warn 1.0 s before, Stop while out | **CP2** (−7, 3, 89), CoverFloor landing. Face falls land here (≤2.5 m, no knockdown). | Climb face with handles, a pawn climbing it, purple circle at its foot |
| 3r Roofs | 92–112 | V1 −12..−2; V2 −12..−4 | 7 / 7.5 | V1 roof has the crown-chest prop (solid, NoClimb, x −12..−9.5, z 96–100), which narrows the way to 7.5 m. Hop over a 0.85 m gap, +0.5 m, onto V2. V2's balustrade is open at x −10..−5, a 2.5 m drop onto the terrace. Roof edges have no rails. | static | Gold hop lips; gold drop lip | falls → CP2 (re-climb) | Rooftop route over the vault blocks, chests on top, drop hidden behind a banner |
| 3s Bridge belt (safe) | 39–42 | 6..14 | 3 | Gem conveyor, 3 m wide, rails both sides | Runs −x (back toward J1) at **1.0 m/s**; emerald pictures ride on it | Ink slats moving (VaultSlats along x) | none | Belt A and the light-blue strip at the court entry |
| 3s Press dais | landing 42–47.5; dais centre (15, 3, 52.5) | landing 10..20; dais r 5.0 | 3 | **Round** dais railed all round except the S entry and N exit gaps (3 m each). The crown box (4.2 × 4.2 × 2.0 plus a crown picture) hangs on 4 chain pictures from a gantry at y ≥ 10. | **Crown press:** see press below. | `Cue medallion ring` (PressCue, radial) | none | Chained crown box over the round crown medallion; gantry |
| 3s Strip and leaves | 57.5–88 | strip 12.5..17.5 (5 m); emerald belts outside the rails | 3 | Marble strip with a gap at z 68–76, bridged by two vault-door leaves; the return belts lie outside the leaves. | **Leaves and return belts:** see leaves below. | `Cue leaf rim W/E` (PlateCue, VaultCue riding the plate); return-belt slats | none (slide-offs land on the return belts) | Belts B/C with emeralds; two big leaves hinged at the strip edges, raised outward at 60–70° |
| 4s Carpet and stairs | 88–92 carpet, 92–98 stairs, 98–112 stair top | 10..20 | 3→5 | Carpet landing, 8 risers of 0.25 m on 0.75 m treads (18.4°), 10 m wide; braziers are pictures | none | none | **CP3** (15, 3, 90), CoverFloor carpet | King-carpet landing, 5-step stair |
| 5 Terrace (merge) | 112–124 | −14..26 | 5 | 40 × 12 m terrace. Round scales balcony at x −14..−8 (scales and chest as props, kept away from the CP box centre). Risky arrivals land at x −10..−5; safe arrivals come from x 10..20. | none (12+ m runout follows) | none | **CP4** (6, 5, 118), CoverFloor | Scales and chest terrace, curved balustrade |
| 6 Runout, arch, exit | 124–136 runout, arch at 136, 136–140 level | ±6 | 5 | Level treasure room; open arch 12 m wide × 6 m tall with curtain pictures and "7"; 4 m level; exit (0, 5, 140), exitYaw 0. No obstacle in the last 16 m. | none | Label "7" on the lintel | **CP5** (0, 5, 130), CoverFloor | Curtained arch. The inner hall is the next (ending) section. |

**Coin stacks (beat 1a).** Centres (x, z), diameter, top height:

| Stack | Centre | Ø | Top |
|---|---|---|---|
| S1 | (−1.0, 20.65) | 3.6 | 0.5 |
| S2 | (0.0, 24.99) | 3.6 | 1.0 |
| S3 | (−1.0, 29.12) | 3.2 | 1.5 |
| S4 | (−2.6, 32.62) | 2.8 | 2.0 |
| S5 | (0.7, 32.57) | 2.8 | 2.0 |
| S6 | (−1.0, 35.80) | 2.8 | 2.5 |

- S4 and S5 are the drawn side-by-side pair, 0.5 m apart. S4→S6 is 0.76 m and S5→S6 is 0.85 m. J1's edge is at z 38.05 (S6 + 0.85).
- Same-level side hops inside the pair are allowed.

**Bars B1–B3 (beat 1b).**
- Rest centres at z 20 / 23 / 26. Each is a 5.8 m bar (Ø0.3, top **0.5 m**, the R725 value, not the art's hip height) on two bearing-block carriages (top 0.4 m). The blocks are part of the mover.
- Motion: a VaultMover slides along z, offset 0.9·sin(2πt/2.4 + φ). Period 2.4 s, φ = 0 / 0.8 / 1.6 s, peak 2.36 m/s. Closest bar-to-bar clearance 0.9 m.
- YardImpact: knockdown when the bar comes at the pawn at ≥1.2 m/s, for 0.9 s; downBack 1.5 m/s; slower contact staggers; per-body cooldown 2.4 s; ghost 1.2 s.

**Doors D1/D2 (beat 1b).**
- Hinge lines at z 29 and 33. Each door is two leaves, 3.0 × 3.4 × 0.4 m. The W leaf is hinged at x −21.8, the E leaf at x −16.2.
- Parked parallel to the path along +z (the drawn pose), each in a 0.5 m wall or rail recess. They swing 90° to close their own half.
- Angle = 90° × R725 `BulkheadOut`, with cycle 6.0, leg 1.6, ramp 0.4. The two leaves of a door run half a cycle apart; D2 runs half a cycle after D1. One 3 m half is always open. Tip peak 3.9 m/s.
- Shove only (knockdownSpeed 99, push 2.5 m/s along the path).

**Hammers H1/H2 (beat 2).**
- R725 V04 mechanics with art geometry. A Spinner turns about +x. The **dial disc and its bezel turn with it**, and crank rods run from the hub to the head ends. Axle 3.4 m above the floor, at z 58 and 74.
- Head: a gold drum Ø1.4 spanning the walkway (6.4 m, x −10.2..−3.8). Inner 1.9, outer 3.3 from the axle, so 0.1 m floor clearance.
- **72°/s**, a 5.0 s turn (R725's "harder" knob). Body zone half ≈ 2.96 m, so the zones are z 55–61 and 71–77, with a 10 m rest cell between.
- **H2 lags H1 by 4.0 s** (a 0.8-turn offset). A sprinter (≈3.0 s to zone 2) and a runner (≈4.4 s) both wait about 1–2 s, so there is no half-turn green wave (spec: sprinters chained 94 %).
- Knock: R725 verbatim. knockdownSpeed 2.5, maxPush 3.8, alongShare 1 (straight back −z, never sideways off the edge), ghost 2.04 s, cooldown 3.0. CameraSeeThrough on the head.

**Climb face (beat 3r).**
- `VC climb face`, 6 × 4 m on V1's south side; all other block faces are `RV` and NoClimb.
- **Face drawers F1–F3** are 2.0 m wide each (x −10..−8, −8..−6, −6..−4, so the face's width is covered) and sit in the band y 4.4–5.2, 1.4–2.2 m above the landing.
- They punch out 0.5 m toward −z. The front is climbable; the top is bevelled 45° so it cannot be topped out onto.
- Cycle 4.2 s: in 2.4, out 0.3 (1.7 m/s), hold 0.8, back 0.7. Phases 0 / 1.4 / 2.8, so one drawer moves at a time, as a wave.
- YardImpact shell reaching 0.25 m in front: push 2.5 m/s toward −z plus 0.5 up, no knockdown. The climber lets go (YardImpact always does) and drops ≤2.5 m.
- Pawn climb ≈ 2.6 s and 2.1 stamina (latch at chest about 1.2 m, top-out when the chest reaches 3.75 m). A rook takes ≈ 3.5 s.

**Crown press (beat 3s).**
- The box drops 3.8 m. Cycle **5.0 s**: sit 0.4 → rise 1.0 → up 2.15 → warn 1.2 → fall 0.25.
- **Radial wave** of radius 5.0 at landing: push 4 m/s outward plus lift 2, knockdown 1.0 s, everyone on the dais floor, rails stop them. Crush shell under the box: R725 values, push 6 outward.
- The S→N chord crossing (7.1 m) passes 3.5 m from the centre, outside the box; only the wave threatens it.
- Start windows: [0.3, 1.9) s at a run (32 %) and [0.3, 2.7) s sprinting.
- Waiting on the landing is outside the wave (hips ≥5.3 m from the centre).

**Leaves and return belts (beat 3s).**
- Two leaves, W x 12.5..15 and E x 15..17.5, each 2.5 × 8 m. They are hinged on their **outer** edges (the strip edges), and the inner edge lifts to **60°**, leaning outward as drawn.
- This is VaultPlate verbatim with PlateCount 1: cycle 8.0, flat 5.2, raise 1.0, hold 0.8, lower 1.0, rows half a cycle apart, warn 1.6, slip over 12°.
- Pawns slide outward onto the **return belts** (2.2 m wide, at y 2.6, −z at 1.5 m/s). The belts are railed on the outside and toward the strip, and open only at their south end, so they carry a slid pawn back to z 67. Failing costs time, not a respawn.

**Checkpoint notes.**
- Every CP box is centred on clear floor (N5); props sit away from box centres.
- In a round the CPs become 400–405.

## 3. Forks

Bot times are estimates from distances and the R725 device numbers, not measurements.

**Fork 1** (forecourt edge z 18 → walkway mouth (−7, 3, 48)).
- **Path lengths:** coins ≈ 22 m of hops plus 11 m across J1 = 33 m. Gallery 18.5 + stair 9.5 + J1 traverse ≈ 13.5 = 41.5 m.
- **Clean times:**

| Bot | Coins | Gallery | Notes |
|---|---|---|---|
| Jumper | ≈ 18.5 s | ≈ 24 s (+ bar timing about 2 s, door wait about 1 s) | Coins falls about 20–35 % |
| Sprint | ≈ 13.5 s | ≈ 18 s | Coins falls ≤ 45 % |
| Run | ≈ 12 s | ≈ 21 s + bar knockdowns (35–50 %) | Coins falls about 50–65 % |

- **Why the short way is harder:**
  - Six jumps over the pit with no rest, and the stacks shrink to 2.8 m tops at the end, so the jump approach angle gets tighter.
  - A fall goes back to CP0 (1.5 s plus about 7 s back to S1). The expected cost for Run is above the 6 s it saves.
  - The gallery is railed, nothing on it throws a pawn into the pit, and every device on it only knocks down or shoves.
  - Acceptance kept from R725: coins at least 3 s faster than the gallery for Sprint and Jumper, and more falls.
- **Merge:** both arrive on J1's west half (coins at its south edge x −2.4..0.4, gallery at the wing's south edge), as drawn. The crowds mix on 28 × 10 m.

**Fork 2** (J1 → terrace).
- **Path lengths:**
  - Risky (walkway 38 + landing 6 + climb 4 + roofs 20 + drop 2.7) ≈ 71 m to the terrace at x −7.
  - Safe (bridge 8 + landing 7 + dais 10.5 + strip 30.5 + carpet and stairs 10 + stair top 14) ≈ 80 m, plus about 7 m more to reach the arch axis.
  - So the safe branch is about 20–25 % longer to the arch.
- **Clean times to the runout:**

| Bot | Risky | Safe | Breakdown |
|---|---|---|---|
| Jumper | ≈ 39 s | ≈ 46 s | Safe: bridge belt 5.3 s, press wait 1.2 s, leaf wait about 1 s |
| Sprint | ≈ 30 s | ≈ 33 s | Risky: hammer waits about 2 s, drawer wait 0.7 s, climb 2.6 s |
| Run (blind) | ≈ 42–48 s | ≈ 45–50 s | Risky: about 2 hammer knockdowns (+6 s), drawer peel 35–50 % (+3 s), some walkway falls. Safe: press knockdowns (+2 s), leaf slide (+6 s). |

- **Why the short way is harder:**
  - The walkway is the only unrailed timing beat. The hammers push straight back, but in 6v6 any shove sends a pawn into the pit, back to CP1, for +15–20 s and a fresh fork choice.
  - The climb needs stamina. A pawn that sprinted the walkway may arrive empty: climbing needs stamina above 0, and it costs 1 per second while moving.
  - A drawer peel costs a re-climb (+3–4 s). A roof fall goes back to CP2 (+10–12 s).
  - On the safe branch no single failure costs more than about 6 s: the press wave stays inside the dais rails, and a leaf slide lands on the return belt.
  - This fixes R725's round-0 finding that the safe fork-2 branch was faster for Sprint.
- **Merge:** on the terrace (x −14..26). The risky branch lands on its west end, the safe branch enters from the stair top at its east end. Both routes are visible to each other the whole way: the roofs at y 7–7.5 overlook the strip 20–30 m east, as in the art.

## 4. Pit and below

- **Kill height.** Kill box y −8..−4 under x −30..32, z 0.6..136, with 1.5 s respawn, plus a catch-all at −42..−40. The fall from L1 is 7 m (≈1.1 s).
- **Respawn mapping:**
  - coins → CP0
  - walkway → CP1
  - roofs and climb landing edges → CP2
  - safe branch: no pit falls (railed); the carpet takes CP3
  - terrace → CP4; runout → CP5
- **Deep vault:** pillars, treasure piles, tiered balconies, banners and knight heads, all **colliderless pictures below y −8**. No horizontal grey plane within 12 m under any path. The deep floor picture sits at y −30 so nothing reads as a walkable floor, and E7's "edge ray hits a kill volume" holds.
- **Stage-3 rules:** no chandeliers or water now (stage-3 rule; art pass).
- `FallDistanceRespawn` is attached nowhere, so every pit needs its kill box, as above.

## 5. Ending

- The sequence follows R690: terrace (CP4) → 12 m level treasure room (CP5) → open arch 12 × 6 m with "7" → 4 m level → exit (0, 5, 140), 12 m wide. The Late corridor and the ending attach unchanged.
- **The time-lock door is dropped:** the art shows an open arch and the user's newest input wins. That removes about 550 lines of V10.
- **Regrouping comes from three things instead of a door:**
  - The hammers and the press bunch each branch on their clock.
  - The branches are balanced to within about 3–7 s for careful players.
  - Both merge on a 40 m terrace.
- **Fallback** if 6v6 spread is too large: an optional "rank-7 gate" in the arch (an R725 rolling disc, 15 s cycle). It is listed only as a knob, not built.

## 6. Totals

| Item | Value |
|---|---|
| Progress path (risky fork 1 + risky fork 2) | ≈ 150 m |
| All-safe path | ≈ 215 m (+43 %) |
| Mixed paths | 175–190 m |
| Footprint | x −22..26 (48 m) × z 0..140 |
| Height | 0 → 7.5 (roofs), exit +5 |
| Checkpoints | 6 (CP0–CP5) |
| Beats | 12 boxes (§8) |

**Expected times (bots, estimated):**
- Leader (Sprint, risky ×2, clean, with stamina limits) ≈ **56–62 s**.
- Median of all ≈ **80–92 s**.
- Humans at ≈1.1×: leader ≈ 62–68 s, median ≈ 88–101 s.

**This misses the targets by 10–20 %, the same as R725:**
- Bot windows: leader 70–90 s, median 105–140 s.
- Human targets: about 80 / 120 s.

Per P61 and B17, close the gap by failure first (§9 knobs 1–4). Only after that, use the length knobs (§9 knob 9).

## 7. Concept-art mapping

| Art element | Verdict | Reason |
|---|---|---|
| Forecourt, carpet, balustrades | Kept | Carpet is a picture; balustrades become rail stubs either side of the take-off |
| 6 coin stacks, shrinking, staggered, pair at 4/5 | Kept | Tops rise 0.5 m per stack instead of the drawn last top sitting below J1, because 0.55 m steps made bots fall back and a 1.8 m step is impossible |
| Gallery level with the forecourt | Kept, plus a hidden stair | J1 at +3 m needs a stair (18.4°), placed where the art hides the join |
| 3 gold bars on bearing blocks | Changed | They slide along the path; static bars are dead hurdles and need a moving threat (B2). Top 0.5 m, not hip height, so a jump clears it. |
| Door slabs parallel to the wall | Kept as the parked pose; they swing shut | A static slab leaves a free lane (R301). R725's bulkhead timing keeps one 3 m half open. |
| J1 crown circle, fork 2 at J1 | Kept | Structural correction from the art: the hammers are on the risky branch only |
| Dials with gold mallets over purple patches | Kept; the mallet becomes a drum | A short mallet breaks the full-width rule (ObstacleSpan), so the drum spans the walkway. The dial visibly turns (B7). Patches become cues. |
| Hammers drawn in the same pose | Changed: 0.8-turn offset | No green wave (B14) |
| Unrailed walkway | Kept | It is the risky branch's real cost |
| Climb face with handles, a pawn climbing | Kept as the only climbable face | Wall climbing is wanted (R787, B13). Drawers make it a timing climb, not a bland one (B10). |
| Roofs with chests and treasure | Kept | Chest is a solid narrowing prop; treasure is pictures. A hop and a drop give it play. |
| Chained crown box over a round medallion, gantry | Kept, round | Radial wave; the court is a railed round dais so the press cannot be walked past (B2) |
| 3 belts (A at the court front, B and C along the strip) | Kept | A becomes the backward bridge (tempo). B and C carry emeralds as machinery outside the rails, and the return belts under the leaves catch slide-offs. No walkable belt runs forward. |
| Two tilted leaves at the strip | Kept | One leaf per side, 60° outward lean as drawn. They change file (VaultPlate) and are distinct from the swinging fork-1 doors (B18). |
| Carpet landing, 5-step stair | Kept | 8 risers of 0.25 m to reach L3 = +2 m |
| Scales and chest balcony | Kept as props | A working scale is state-driven, which E11 forbids |
| Open curtained arch | Kept | Arch 12 × 6 m; "7" kept (R690) |
| Inner hall with statues | Not in this section | It is the ending section (footprint rule) |
| Deep vault: pillars, treasure, chandeliers, candles, banners | Pictures below y −8; chandeliers and candles dropped | Grey box, stage-3 rule, E7 |
| Fallen pawns at the gallery door and the court entry | Read as hints | Doors shove and the press wave knocks down at exactly those spots |
| R725 knight pad, shelf drawers, hub-spun hurdles | Dropped | Not in the art (B6) |
| R725 tower rest platform, J2 merge | Dropped | Not in the art |

## 8. Build plan

**Reused as is or nearly:**
- `VaultMover` for the bars (new slide function), the door leaves (turn = 90°·BulkheadOut), the crown box and the face drawers.
- `VaultCue`, `RoyalVaultLook`, `RoyalVaultSection`, and the builder helpers (`FloorNC`, `Slab`, `Rail`, `Picture`, `FlightZ`, `Stair`).
- The V03 timing, the V04 functions (new constants), V09 (PlateCount 1, PlateLong 8, PlateWide 2.5, PlateAngleMax 60) and the V06 belt speeds.
- The crush shell, `TreasureRoom` and arch, and the validator and bot frameworks (lifecycle, records, cue engine, watches).

**New work, with physics and online risk:**
1. **Climb face** (highest risk).
   - `VC ` name prefix, exempt from E3, E14 and SectionValidator's `"RV "` rule.
   - A face-ray check: the face must be climbable at y 3.5–6.5 over x −10..−4, and every other face on the blocks must not be.
   - A bot `Climb` step (grab + W, the `LabAutoTest.ClimbMoves` pattern). No harness has climbed before.
   - Rules: `FaceDrawerOut`, `FaceDrawerClearFor(k, t)`.
   - The ObstacleSpan for the drawers is a `Face` probe (probeY 4.8, face +z).
2. **Radial press wave:** a radius mode in `VaultPressWave` (port of `SlamChest.Shock`, about 80 lines), plus `PressSafeToCrossChord` and a Core test.
3. **Belt and slat direction parameter** for the x-running bridge (+20 lines).
4. **Sliding-bar rules:** `BarOffset`, `BarComingAt`, and a jump-window query reusing the hurdle feet window for a 0.5 m bar.
5. **Return-belt geometry:** rails with a south exit, and E8 adapted (leaf slide → belt landing).

All motion is a pure function of ObstacleClock. There is no `ISectionNetPart`, no protocol change, and the vault stays a draft (key 9).

**Removed:** V02 spinners, V07 pad, V08 shelf, V10 door, the J2 fork-2 model. That is about 900 lines across Rules, builder, validation and bots.

**Validation changes:**
- E4–E7 and E9 data, plus a ring-edge variant for the dais in E6/E7.
- E13 exit floor at y 5 and E1 exit values.
- `Collect`/`Plan`/P-checks for bars, door leaves, hammers, face drawers, radial press and leaves; cameras.
- A door-leaf pinch check in Play (§9).

**Bot changes:**
- Beats from `RoyalVaultBuilder.Beats()` instead of the copy. Floors and levels read from a Rules level table, which ends the triple hard-coding of 0/4/8/12.
- Steps: `BarHop`, `DoorWait` (= BulkheadWait), `HammerWait`, `Climb`, `Hop`/`Drop`, `BridgeBelt`, `PressRadialWait`, `LeafWait` (= PlateWait), and `ReturnBelt` recovery.
- Probes `fork1|hammers|climb|roofs|fork2safe|walk|full` (`Run-RoyalVault.ps1 -Beat` set).
- Acceptance redone with these new lines:
  - climb peel 15–40 % for Run;
  - roof falls ≤ 10 % for Jumper;
  - press-wave downs: Run ≥ 25 %, Jumper ≤ 15 %;
  - leaf slides: Run ≥ 30 %;
  - fork 2: risky faster for Sprint and Jumper by ≥ 2 s;
  - a fork-2 failure costs more than the clean saving.

**Beat boxes (12),** each with min.y set near its floor (N4 prewarm): forecourt, coins, gallery, J1, walkway, climb landing+face (y 3–7.6, listed before the roofs), roofs, bridge+dais, strip+leaves, carpet/stairs/stair top, terrace, runout.

**Order:** Rules and Core tests → static shell (validate edit) → bot skeleton with `-Beat walk` → devices one at a time (doors → bars → hammers → climb → press → leaves) → full runs on seeds 7 and 23, then `-Pieces mix` (rook climb at 0.7×) → docs.

## 9. Fun risks and knobs

| # | Risk | Knob (first try) |
|---|---|---|
| 1 | Too short or too easy (§6) | Hammer 72 → 80°/s; drawer cycle 4.2 → 3.6 s; press 5.0 → 4.5 s; leaf cycle 8 → 7.2 s |
| 2 | Walkway falls feel unfair in 6v6 | 1.2 m rail on the rest cell only (x −10.3, z 61–71) |
| 3 | Coin queue on the S6 single top | S6 Ø2.8 → 3.4, or add a 7th stack beside S6 |
| 4 | Climb bland or too punishing | Drawer out 0.3 → 0.4 s (slower, readable); band height; add a 4th drawer row |
| 5 | Stamina-empty pawns stuck at the face | Accept as a decision, or a 2 m rest ledge at y 5 |
| 6 | Door leaf pins a pawn against the wall on reopening | Deeper recess (0.5 → 0.8 m); ghost 0.6 s; push along +z only |
| 7 | Press cannot be read on a round dais | Ring cue plus a lowered-chain rattle (art pass); wave radius 5.0 → 4.6 |
| 8 | Safe route much slower for Run | Bridge belt −1.0 → −0.6 m/s; leaf flat 5.2 → 5.6 s |
| 9 | Still short after knobs 1–4 | Third roof block (+12 m); walkway +8 m |
| 10 | Spread at the end without a door | Optional rank-7 disc in the arch (§5) |
| 11 | Camera pulls in under the leaves or gantry | CameraSeeThrough on the leaves; gantry ≥ 7 m over the dais |

**Open decisions for the user:**
- Exit at y 5 (art) rather than v0.1's +10–12 m.
- Climbing on one face.
- No door.
- Mallets drawn as drums spanning the walkway.
- Bars at 0.5 m.

**Stale-number reminder:** the vault's Course Prefab Test key is 9 (docs say 7, the notes say 8); protocol v62.

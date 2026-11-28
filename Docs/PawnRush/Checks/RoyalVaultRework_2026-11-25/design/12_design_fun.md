# Royal Vault rework: fun-first layout proposal

I read the four concept-art crops, the sub_art crops for the bridge, upper route, merge-to-plaza, terrace, plaza-to-walk, tilted leaves, panels, bars, dials and walkway floor, `RoyalVaultRules.cs`, the vault doc, the rework notes and design v0.1 §0-6. I changed no file.

## 0. Where this proposal departs from the art or from R725

| # | Decision | Fun or rule reason |
|---|---|---|
| D1 | **Fork 2 splits at the end of the dial gallery** (the "Vault Foot"), not at J1. The dial hammers are shared by everyone. The bridge to the press court leaves from the Vault Foot. | Splitting at J1 would make the branches about 85 m long, 60 % of the section. The user objected to long splits ("갈리면 안 돼", R805). Everyone should also meet the vault's signature machine (B16; a must-have in v0.1). The 6v6 scrum in the hammer cell then involves all 12 players. The art's composition is unchanged: a press court beside the gallery's end, reached by a sideways bridge. |
| D2 | **A real climb face** (the drawer wall, 4 m) plus a second short climb (the crown chest, 2.5 m) on the risky branch. | The art shows a pawn climbing, R787 asks for "벽타기 적극 활용", R775 asks for climb-rest-climb, and R781 found a plain climb bland. |
| D3 | **The time-lock door (V10) is dropped.** The arch is open, as drawn. | Art; also B10 (end at the climax, no waiting at the end). Regrouping now comes from J1, the forced stop in the hammer cell, the press necks and a 37 m wide merge terrace (§5). |
| D4 | **Exit moves to (0, 8, 150)**, from R725's (0, 12, 196). | The art's rise is shallow: L0 0, L1 +4, rooftop and arch level +8. The cost is two `exit:` lines (both prefabs) and E1. |
| D5 | **Every static-looking slab or bar in the art gets clock motion.** Bars lift and drop; doors swing shut; leaves fold up. | Static art props leave free lanes (B2: R301, R653). |
| D6 | **Grey throughout.** The one colour cue that needs explaining is the gold handholds, drawn as `Cue` pictures (§8 has the full cue list). | User rule of 11-18; B9: players must see that they can climb. |

## 1. Pitch, top view, profile

**Pitch.** You enter the royal vault on a marble forecourt and see the whole machine at once. On the right, coin stacks climb over a bottomless treasury. On the left, a railed gallery with lifting gold bars and vault doors that slam shut. Both routes meet on the crown-circle platform. Two great vault dials turn together on the gallery and swing their mallets across it, so everyone must stop once between them: the chess clock.

At the foot of a green vault block you choose:
- **Climb (near and hard):** climb the drawer wall while its files punch out, run the rooftop pier past chest drawers that sweep you into the pit, and scale the crown chest.
- **Go round (far and easy):** cross a railed bridge into the court where the crown box drops on its chains, run the emerald conveyor while the vault-door leaves fold up and tip you onto the belt, then climb the stair.

Both routes land on one wide terrace, which runs under the open curtained arch marked "7".

**Top view.** This is a schematic, not to scale. +z is up the page; metres, section frame. Entry (0, 0, 0); exit (0, 8, 150).

```
 z         x: -22    -14  -11 -6.5 -3.5  0     8    13     18  23
 150                                  [EXIT (0,8,150), floor |x|<=6]
 146                        ====== open ARCH "7" (x -6..6, 6 m tall) ======
 132-146  [TERRACE y8  x -14..23   CP5  merge; scales+chest balcony at west end]
 124-132             |  pier  |                        /// STAIR y4->8 x14..23 ///
 120-124             |CROWN CHEST lid y10.5|           [LANDING y4 z115-120 CP4]
 112-120             |  pier  |#parapet#               | WL | belt | EL |
 100-112             |  pier  |=chest bank=  drawers   |leaf|-1.2  |leaf| emerald strip
  96-100             |  pier  |              z101.5/105.5/109.5  z95-115
  93-96         [ apron y8  x -14..-4 ]                 [apron z93.5-95]
  93            ^^^^ DRAWER WALL climb face x -14..-4, y4..8, 4 files ^^^^
  85-93         [ VAULT FOOT y4 x -14..-2 CP3 ]==BRIDGE x-2..8==( PRESS DISC r5 @(13,89) )
  61-85    (dial)|| DIAL GALLERY x -12..-6.5 y4, axles z66.5 / 78.5 ||  (open edges)
  50.65-61 [ J1 y4  x -22..10  CP2  crown circle ...................... ]
  18-50.65 |LOW GALLERY|                             o   o    coin lanes x1.8 / 6.2
           |x-22..-16  |  bars z20.5/24.5/28.5 y0     o   o    rows 1-3 (d3.6)
           |rails      |  stair 0->2, doors z37.5/41.5 ( O )   crown coin d7, CP1
           |           |  y2, stair 2->4             o   o    rows 5-7 (d3.2, spinning)
  0-18     [ FORECOURT y0  x -22..10  CP0  king carpet ]
  0                          [ entry x -6..6 ]
```

**Height profile**, y against progress:

```
 y 10.5                                     _ crown chest lid
 y  8                 risky: climb 4m ┌─pier──┘└─pier─┬─TERRACE─ARCH─EXIT
 y  4        ┌─J1─gallery─VAULT FOOT──┘                │
             │coins 0.5..3.5          └─bridge─disc─strip─landing─stair(4->8)┘ safe
 y  2   safe:│ doors (y2)
 y  0 ─FORECOURT─ bars (y0)
 y -4..-8  pit kill volume (trigger only)       y -12..-40  deep vault: colliderless grey pictures
```

## 2. Beat by beat

All motion is a pure function of `ObstacleClock`. Timings go in `RoyalVaultRules`. "Cue" means a separate `Cue …` picture in Go/Warn/Stop/gold; nothing else is coloured.

| Beat | z | x | y | What it is (art element) | Obstacles and parameters | Signals | CP |
|---|---|---|---|---|---|---|---|
| **B0 Forecourt** | 0–18 | −22..10 | 0 | Marble forecourt with the king carpet, balustrades and lanterns (as pictures). | None. The north edge (z 18) is a 1.2 m balustrade except the gallery mouth (x −22..−16) and two coin take-off openings (x 0.8–2.8 and 5.2–7.2). | Gold edges on the take-off openings. Signs: "1. 첫 갈림", "← 금괴 회랑: 길고 안전", "금화 더미: 짧고 위험 →". | **CP0**: CoverFloor on the forecourt, plus the entry reach box. |
| **B1a Coin field** (risky) | 18–50.65 | −0.2..8 | 0.5 → 3.5, then J1 at 4 | Coin stacks over the void (art 2a). Two lanes at x 1.8 / 6.2. | Static cylinders, NoClimb, no rails. Gap 0.85 m on the lane lines; +0.5 m per row; 8 jumps. Centres along z:<br>• rows 1–3 (Ø3.6): 20.65, 25.10, 29.55<br>• row 4, the **crown coin** (Ø7.0, at x 4.0, top 2.0, the rest stop): 34.92<br>• rows 5–7 (Ø3.2, harder): 40.09, 44.14, 48.19<br>• J1's edge: 50.64, open only at the lanes (±1 m).<br>The top coins of rows 5–7 spin at ±24°/s, alternating by row, and the two lanes turn opposite ways like meshing gears. Rim speed 0.67 m/s. Knob: 0. | Gold rims on every top and on every take-off and landing edge. Ridged rims as grey pictures. | **CP1** on the crown coin (CheckpointBox centred on the bare top). |
| **B1b Low gallery** (safe) | 18–50.65 | −22..−16 (6 m) | 0 → 2 → 4 | The wall gallery, with the long green chest as a picture (art 2b). 1.2 m rails on the pit side, wall on the west. | **Lifting gold bars ×3** at z 20.5 / 24.5 / 28.5, y 0. Each bar is Ø0.4 × 5.8 m between bearing posts in wall and rail recesses.<br>• LOW pose: top 0.45 m (jump it). HIGH pose: bottom 1.35 m (run under it).<br>• Cycle 3.6 s: hold 1.3, move 0.5 (smoothstep), hold 1.3, move 0.5. Phases 0 / 1.2 / 2.4 s, a rolling wave.<br>• A moving bar hits: knockdown 1.0 s, push 2.5 m/s straight back (−z), no lift, per-body cooldown 2.0 s, ghost 1.0 s.<br>**Stair 1** z 29.5–35.5 (0 → 2, 8 × 0.25 m, 18.4°).<br>**Swinging vault double doors ×2**, hinge lines z 37.5 / 41.5, y 2. Leaves 2.9 m wide × 3 m tall. Open, they lie along the side walls in 0.6 m recesses (the art's pose); they swing shut across the gallery, sweeping back toward −z.<br>• Cycle 5.0 s: open 2.2, close 0.8, shut 1.2, open 0.8. Door B runs +2.5 s behind door A.<br>• Shove only (no knockdown), 3 m/s toward −z. The leaves stop 0.2 m short of the middle (no pinch).<br>**Stair 2** z 44.65–50.65 (2 → 4). | Bar lamps on the bearing posts: Go = holding with ≥1 s left; Warn = last 0.8 s; Stop = moving. A static gold line along each bar rides the bar.<br>Door floor strips: Go / Warn 1.0 s / Stop (as R725's bulkheads).<br>Signs: "금괴 봉: 낮으면 넘고 · 높으면 밑으로", "O-O / O-O-O". | None (railed: no falls). |
| **J1 Merge** | 50.65–61 | −22..10 | 4 | Merge platform with the crown circle (art 3). 32 × 10.35 m scrum platform. | None. 1.2 m rails everywhere except the coin lanes, the gallery stair and the dial-gallery mouth (x −12..−6.5). | Crown circle as a picture. | **CP2**: CoverFloor. |
| **B2 Dial gallery** (shared) | 61–85 | −12..−6.5 (5.5 m) | 4 | Two vault dials (Ø7.0) standing at the back edge (x −13), hubs at y 8.4 (art 3). | Each dial turns about its own axis (x). An angled spindle from the hub cranks a **mallet drum** around that axis. This is R725's V04 geometry verbatim: axle 4.4 m up, head radius 2.9–4.3, head 2.2 m along × **5.9 m across** (the walkway's full width), 60°/s, head sweeping −z at the bottom, knockdown 1.0 s, push back ≤3.8 m/s.<br>Axles at z 66.5 / 78.5. Zones 63.0–70.0 and 75.0–82.0. Rest cell 5.04 m long, no rails.<br>**Both dials in the same phase**, as drawn (`HammerPairSeconds` 0). At 60°/s a hammer is clear for 4.06 s, but chaining both needs 5.27 s even at a sprint, so **everyone stops once in the cell**. No green wave, and a forced 6v6 scrum. | The purple strike patches become floor lamps under each head (Stop while the head is at body height, Warn in the last 1 s, Go for 1 s after it lifts).<br>Sign: "2. 체스 시계: 망치가 지나가면 한 칸". | Falls go to CP2. |
| **B3 Vault Foot** (fork 2) | 85–93 | −14..−2 | 4 | The crown circle at the base of the climb (art 4a). | None. North: the drawer wall. East edge (x −2): the bridge mouth (z 87.25–90.75). Rails on the south and west except the gallery mouth. | Sign: "3. 둘째 갈림: ↑ 벽타기 짧음 / → 왕관 프레스 길고 안전". A gold edge on the bridge mouth. | **CP3**: CoverFloor, centred clear of the face. |
| **B4a Drawer wall** (risky) | face at z 93 | −14..−4 | 4 → 8 | The vault block's handle face (art 4a). | **Climb face**, 10 m × 4 m, split into 4 **files** of 2.5 m (a–d). Each file has two drawer fronts (2.3 × 0.9 m) at y 5.9–6.8 and 6.9–7.8; the lower 1.9 m of the face is plain.<br>Drawer motion:<br>• the fronts are flush and climbable when shut<br>• a file's drawers punch out 0.8 m (−z) in 0.3 s, hold 0.6, return 0.6, rest 4.9, so the file cycle is 6.4 s<br>• file offsets 0 / 1.6 / 3.2 / 4.8 s, a wave from a to d.<br>A punch makes the climber let go: push 2.5 m/s −z + 0.5 up, no knockdown. The fall is ≤4 m, so it never knocks a pawn down; the pawn retries at once.<br>Climb cost: pawn 3.3 s + 0.45 s top-out, 42 % stamina; rook 60 %; lunging about 1.9 s. Everything else on the block is NoClimb. | **Gold handhold pictures** (8 per file, 3 rows).<br>A file lamp above each file: Go = ≥3.8 s before the punch (a full climb fits); Off; Warn = last 1.0 s; Stop = out.<br>Sign: "열린 파일: 램프가 초록일 때 오르기". | Falls land on CP3's floor. |
| **B4a' Rooftop pier** (risky) | 93–132 | apron −14..−4 (z 93–96), then pier −11..−6.5 (4.5 m) | 8; crown chest lid 10.5 | The rooftop with the crown chest, green chest and gold pile (art 4a). The west edge is open to the pit. | **Chest-bank drawers ×3** (R725 V08 timing verbatim: cycle 4.8 s, knockdown 1.8 s, shell 0.3 m past the face).<br>• The bank is at x −6.5..−3.5, z 100–112, top 10.2; drawers at z 101.5 / 105.5 / 109.5, 2.4 m long, phases 0 / −1.5 / −3.0.<br>• They sweep **west** the full 4.5 m, off the open edge into the pit (respawn at CP3, which means re-climbing). The safe standing gap between drawers is about 1.0 m.<br>**Crown chest**: a static block across the pier at z 120–124, south face 2.5 m climbable (pawn 2.1 s), lid at y 10.5, then a 2.5 m drop back to y 8 (no knockdown).<br>z 112–132: a NoClimb parapet (top 11) on the east, so there is no way round. | Drawer faces Warn / Stop (R725). Gold handholds on the chest. A gold drop edge on the lid. | Falls go to CP3. |
| **B4b Bridge and press court** (safe) | 84–95 | bridge −2..8 (z 87.25–90.75); disc centred (13, 89), r 5 | 4 | The bridge (art 4b), then the chained crown box over the round medallion (art 4b). | Bridge: 10 m long, 3.5 m wide, 1.2 m rails.<br>Disc: 1.0 m rim parapet except the west neck (x 8) and the north-east neck at the rim point (16.08, 92.94). There is no floor outside r 5, so there is no way round.<br>**Crown box**, 3.6 × 3.6 × 2.4 m, hung on 4 chains (pictures) from a gantry beam at y 12.5:<br>• drop 3.8 m; period **5.5 s**: sit 0.4, rise 1.0, up 2.65, warn 1.2, fall 0.25<br>• crush shell +0.15 m (0.3 m below), radial push 6 m/s<br>• **radial shock wave**: r 1.8 → 5.3 in 0.3 s, knockdown 1.0 s, push 4 m/s + lift 2. Pawns in the air or standing on something are spared, so a skilled player can jump the wave.<br>The crossing chord is 9.0 m (3.6 s at a run) and passes 2.2 m from the centre, under the box's north edge. A runner's go window is 0.3–1.8 s after each landing. | Rim ring of Cue segments: Stop during the wave; Go while a runner can still cross before the next landing; Warn from too late through the fall.<br>Sign: "체크: 상자가 떨어질 때 원 밖이나 공중". | None (railed). |
| **B4c Emerald strip** (safe) | apron 93.5–95; strip 95–115; landing 115–120; stair 120–132 | 14..23 | 4 → 8 | The emerald belts and the tilted vault-door leaves (art 4b), then the king-carpet landing and the stairs. | Lanes: **west leaf** x 14–17 \| **belt** x 17–20 at −1.2 m/s with emerald pictures \| **east leaf** x 20–23.<br>Leaves (2 × 10 m per side, moving together): hinged at the belt edges (the art's inner hinge). They fold up to **65°** (the drawn pose); riders slide onto the belt and are carried back. VaultPlate's slip rule (>12°, 6 m/s², capped at 4 m/s) toward the hinge.<br>• Cycle 7.0 s: flat 4.0, raise 1.0, hold 1.2, lower 0.8. West and east are 3.5 s apart, so one is never raised while the other is (each is up for 3.0 s).<br>Fixed 1.2 m outer rails at x 13.7 / 23.3, outside the leaves' sweep: no falls.<br>**Stair** 16 × 0.25 / 0.75 (R725 recipe). | Leaf rims riding the leaves: Warn 1.2 s / Stop. Ink slats on the belt.<br>Sign: "파일 바꾸기: 판이 들리면 옆 판으로". | **CP4** on the landing (carpet). |
| **B5 Terrace and arch** | 132–150 | terrace −14..23; arch and runout −6..6 | 8 | The scales-and-chest terrace, the curtained arch and the start of the inner hall (art 5). | None. Pier and stair both arrive at z 132. The arch at z 146 is 12 m wide and 6 m tall, open, with "7" and curtains as pictures. 4 m level runout, then the exit. | "7" label. | **CP5**: CoverFloor; the box is centred away from the scales balcony picture (x −14..−11). |

## 3. Forks

### Fork 1 (forecourt → J1's gallery mouth): near-hard coin field, far-easy low gallery

Path lengths are from (−6, 0, 12). The coin field is about 57 m with 8 jumps over the pit. The low gallery is about 62 m: railed, 3 bars, 2 doors and 2 short stairs, plus a further 8 m detour west at the start. I estimated these times from the movement numbers; nothing was measured.

| Personality | Coins, clean | Coins, expected | Gallery | Safe − risky |
|---|---|---|---|---|
| Run (blind, 2.5 m/s) | 26.5 s | ~33 s (a fall to CP0 or CP1 in about 50 % of runs costs ~12 s) | 28.9 s (about 1 bar knockdown, 1–2 door shoves) | +2.4 clean; **−4 expected**, so the coins are worse for the blind |
| Sprint (3.6 m/s, reads cues) | 17.3 s | — | 21.6 s | **+4.3** |
| Jumper (careful, 2.5 m/s) | 24 s | — | 28.7 s | **+4.7** |

Why the short way is really harder:
- It is the only route with pit falls.
- The tops get smaller after the crown coin, and the spinning tops move your take-off point.
- One person per top makes 6v6 shoving lethal there.
- The gallery's failures cost about 2 s each and never kill.

The routes merge on J1 (32 m wide), the first mixing point.

### Fork 2 (Vault Foot (−8, 4, 89) → arch): near-hard climb, far-easy court

The climb route is 58.6 m walked plus 4 m and 2.5 m of climbing. The court route is 89 m, about 15 m further east and back.

| Personality | Climb route, clean | Climb route, expected | Court route | Safe − risky |
|---|---|---|---|---|
| Run | 30.4 s | ~36.4 s (wall punch about 44 % at +4 s; drawer sweep 25–35 % at +14 s via CP3 and a re-climb) | 39.3 s (press knockdown 72 %, one leaf dump) | +8.9 clean, **+2.9 expected** |
| Sprint (lunges up the wall; wall punch about 25 %) | 24.5 s | — | 28.4 s | **+3.9** |
| Jumper | 33.9 s | — | 38.9 s | **+5.0** |

Why the climb is really harder:
- Every failure there sends you down or into the pit.
- A drawer sweep (+14 s) makes the climb route about 9 s slower than going round, which satisfies the rule that a failed risky run is slower (P61's drawer lesson).
- The court route has no falls at all; it only loses time (press knockdowns, belt dumps, 12.65 m of stair).

Mixing points:
- the Vault Foot queue (4 files take 4 climbers at a time);
- the press necks (waiting for the box);
- the pier (4.5 m wide: shoving into the drawers);
- the terrace (37 × 14 m merge).

The two branches stay in sight of each other across the pit: the pier at y 8 overlooks the court and strip 17 m east.

## 4. Pit and below

- Everything under the elevated paths is an open pit.
- **Kill volume**: a trigger box at y −8..−4 over x −30..30, z 0.6..146, with 1.5 s respawn. The far-below catch-all stays at y −42..−40. Rays from 1 m outside every unrailed edge (coins, gallery, pier west edge) must hit it (E7).
- **Deep vault**: pillars, treasure mounds, knight heads and banners as **colliderless** grey pictures, tops ≤ y −12 (at least 16 m under L1), sparse and small so nothing reads as a walkable floor. Supports directly under platforms are pictures too. No chandeliers or candles (stage-3 rule; an art-pass matter).
- **Respawn mapping**:

| Fall from | Respawn |
|---|---|
| Coin rows 1–3 | CP0 |
| Crown coin and rows 5–7 | CP1 |
| Hammer zones and cell | CP2 |
| Drawer wall | none (it drops you onto CP3's floor) |
| Pier, drawers, crown chest | CP3 |
| Gallery, J1, bridge, court, strip, landing, stair, terrace | cannot fall: all railed |

## 5. Ending (R690) and regrouping

- **Runout**: the last strong devices end at z 115 (strip) and z 124 (crown chest). The arch at z 146 follows 31 m and 22 m later, against a minimum of 12–18 m.
- **Terrace**: y 8, z 132–146, CP5. Nothing stands in the 6 m before the arch.
- **Arch**: 12 × 6 m, no door, "7" on it, then 4 m level, then the exit (0, 8, 150), with walls |x| 6..6.6 up to y 15.5.
- **No rolling door survives** (art; B10). Regrouping comes instead from:
  - J1 (both fork-1 routes);
  - the same-phase hammers, which hold everyone once in the cell;
  - the press necks;
  - balanced fork-2 medians, so the two groups arrive mixed;
  - the wide terrace.
- **Fallback**: if the bots show a big spread, R725's V10 door code is in git history and could go *behind* the arch line. That conflicts with the art, so it is a fallback only.

## 6. Totals

| Measure | Value |
|---|---|
| Progress path, risky–risky | **≈ 166 m** |
| Progress path, safe–safe | **≈ 195 m** (+17 %) |
| Mixed routes | ≈ 173 / 188 m |
| Floor footprint | x −22.6..23.3 (≈ 46 m) × z 0..150 |
| Height | 0 → 8 m (lid 10.5) |
| Beats / checkpoints | 10 beats, 6 checkpoints |

Expected times:

| Measure | Bots (estimate) | Humans (≈1.1–1.2×) | Target |
|---|---|---|---|
| Leader | 60–66 s (Sprint, risky both times) | ~66–75 s | ~80 s (human) |
| Median | 82–90 s | ~95–110 s | ~120 s (human) |

R725's bots measured a leader of 64–71 s and a median of 82–85 s. The leader in particular comes out short, as R725's did: the path is about 35 m shorter (no door wait, no 12 m height). Two levers, measured before any choice:
- **Failure, not metres** (P61): the climb faces are new to humans and should cost them more than 1.1× the bots.
- **Stretch knobs** in Rules: strip 20 → 24 m, a 4th rooftop drawer, bridge +2 m, or a third dial (+12 m of gallery; the art shows two). Together these add about 8–10 s.

## 7. Concept-art elements: kept, changed, dropped

| Element | Verdict | Reason |
|---|---|---|
| Forecourt, carpet, balustrades, lanterns | Kept (pictures and rails) | — |
| 6 coin stacks, staggered, shrinking, no rest, last top below J1 | **Changed**: 7 rows × 2 lanes plus a Ø7 crown coin rest; shrinking Ø3.6 → 3.2; spinning tops on rows 5–7; reaches J1 by a 0.5 m hop | 0.5 m steps (0.55 failed in R725); single-file queues (B12); cheap failure (CP1); gear-like rotation (R721, B19) |
| Low path flush with the forecourt | **Changed**: rises 0 → 2 → 4 in two 6 m flights | L1 must be +4 for the coin steps; stairs ≤ 19.5° |
| 3 gold bars on bearing blocks | Kept in number and shape; **motion added** (lift and drop) | Static hurdles have no threat or timing (B2, B10); the bearing posts become lift posts (B7) |
| Long green chest | Kept as a wall-side picture | — |
| Vault-door slabs parallel to the path | Kept as the *open* pose; **they swing shut** | A static free lane is pointless (R301); a different behaviour from the leaves (B18) |
| J1 crown circle, finials | Kept (CP2); rails added on non-route edges | A scrum platform should not kill |
| Fork 2 at J1 via the bridge | **Changed**: bridge leaves from the Vault Foot | D1: an 85 m split; hammers for all |
| Dials, spindle, mallet, strike patches, same pose | Kept: dials turn, the spindle cranks the mallet; same phase; patches become lamps. **The head widened to 5.9 m** | Full-width hazard (SectionValidator rule 1, B2) |
| Handhold climb face with a climbing pawn | **Kept literally**; the handles are drawer files that punch out | R787, R781, B9 |
| Rooftop chests, crown chest | Kept: chest-bank drawers (V08); the crown chest is a second climb | Avoids an empty connector (B10); climb-rest-climb (R775) |
| Rooftop → terrace drop | Changed: the pier is flush with the terrace; the drop happens off the chest lid instead | Simpler; same feel |
| Bridge, urn, light-blue strip | Kept (railed; the strip is a picture) | — |
| Chained crown box over a round medallion, gantry | **Kept**: disc court, radial wave (new), chains and gantry as pictures | The court is narrowed to the disc so the press cannot be walked past (R725 §5 lesson) |
| 3 belts (A across the court, B and C flanking a marble strip) | **Changed**: one emerald belt down the strip's middle | Belts beside a free strip are a bypass (R725 §5, R653) |
| Tilted leaves (inner hinge, raised, leaning outward) | **Kept hinge and pose**: the leaves are the run lanes and fold up as drawn | Tips riders onto the belt (time loss, no falls); a different behaviour from the doors (B18) |
| Purple landing, 5-step stair | Landing kept (CP4); stair 16 × 0.25 m | A 4 m rise at ≤ 19.5° |
| Semicircular scales-and-chest balcony | Changed: the full-width merge terrace, with the balcony as a picture at its west end | Scrum width; working scales would be state-driven (E11) |
| Open curtained arch | Kept, plus "7" | R690 |
| Inner hall, statues | Not vault geometry | It is the ending section (footprint rule) |
| Time-lock door | **Dropped** | Art; B10 |
| Deep vault | Kept as colliderless pictures | E7; grey forms must not read as floors |
| Chandeliers, candles | Dropped for now | Stage-3 rule; art pass |
| Rails "almost absent" | Kept on the risky routes (coins, gallery, pier); **added** on the safe routes and platforms | P43: the safe way is safe |
| Purple markings | Become CP0, CP2, CP3, CP4 and the hammer lamps | B14 |
| Fallen pawns at the doors and court entry | Realised: the doors shove; the press wave reaches the neck | — |

## 8. Build plan

**Reused nearly verbatim**
- Components: `VaultMover`, `VaultCue`, `VaultPlate`, `VaultBeltSurface`, `VaultSlats`, `RoyalVaultLook`, `RoyalVaultSection`. The plate needs no code change: the builder simply puts the hinge on the belt side.
- Rules: V04 (with constants changed), V05 timing (constants), V06 (one constant belt), V08, V09's angle maths (constants), `JumpAirSeconds`, the helpers.
- Builder: all helpers (`Slab`, `Block`, `Rail`, `Picture`, `Stair`, `Part`…), the `Hammer()` core with a new look (dial, angled spindle, drum), the press die and crush, the drawer loop, the plate loop, `TreasureRoom()` → arch and runout.
- About 1,250 lines of validator framework and 1,300 lines of bot harness core.

**Dropped**
- V02 hub hurdles, V07 pad, the old shelf, V10 door, the old fork-2 model.
- About 1,000 lines across Rules, builder, validation, bots and tests.

**New**

| Part | How it is built | Physics / online risk |
|---|---|---|
| V01′ stack table | Rows, Ø, lanes; spinning tops as `Spinner` on the top coin | Low (the spin rate is a knob, 0 = static) |
| V02′ lifting bars | `VaultMover` along y + `YardImpact` (no lift, push −z) | **Medium**: lifting a pawn standing on the bar, or pinning under the low pose. Knobs: high bottom 1.5, move 0.6 s, low pose resting on the floor saddles |
| V03′ swinging doors | `VaultMover` turn about y + shove-only `YardImpact`, recesses | Low–medium (pinch at the meeting gap) |
| V05′ radial wave | Radius mode in `VaultPressWave` (port `SlamChest.Shock`) + radial `PressSafeToCross` + Core test, ~150–200 lines | Low |
| V13 drawer wall | 4 files × 2 `VaultMover` drawers. Thin climbable front plates + NoClimb bodies; `YardImpact` push (climbers let go). The fixed face is a separate collider **without** NoClimb | **High (new)**: moving climbable faces carry climbers (`RideWall`); punches are judged on the authority or local pawn only |
| V11 leaves | `VaultPlate` ×4, inner hinge, 65° | Medium (launch from the outer edge; knob 65 → 50) |
| Crown chest | Static climb block | Low |

- Nothing needs an `ISectionNetPart`. No protocol bump (draft; slot-5 drafts; key 9 unchanged).
- Prefabs: both `exit:` lines → (0, 8, 150); E1.

**Validation**
- Climbable colliders are named **`Climb …`**, not `RV …`, so SectionValidator's "RV must not be climbable" rule stays untouched.
- E14 accepts the `Climb ` prefix. E3 exempts `Climb …` only.
- Add a face-ray check modelled on `RoyalClockTowerValidation.cs:160-194`:
  - the drawer wall, drawer fronts and chest face are climbable;
  - the block sides, bank, parapet, dial pedestals, gantry posts, coin sides and raised leaves are not.
- Rewrite the data in E4 (tops), E5 (branch polylines, one per fork branch), E6/E7 (railed and pit edges; disc rim as a ring or a polygon of rails), E9 (CP order 0..5) and E13 (exit floor at y 8).
- Rewrite `Collect`, `Plan` and the P checks per device.
- Spans:
  - bars and doors: across x;
  - hammers: on the mover root;
  - rooftop drawers: static roots;
  - press: a span across z at x 13, using a trigger disc for the wave as its covering collider;
  - drawer wall: `Probe.Face`;
  - leaves and belt: none (as R725's plates and belts).
- Beats: set each box's min.y near its floor (RoundPrewarm). The bot harness should read `RoyalVaultBuilder.Beats()` rather than keep a copy.
- ProgressPath follows the risky route. The climb legs are purely vertical; the chest leg too.

**Bot harness**
- New steps:
  - `Climb` (hold Grab + W at the face; wait for the file's Go; Sprint lunges);
  - `Bars` (jump when LOW with ≥0.6 s of hold left, run under when HIGH);
  - `Doors` (BulkheadClearFor template);
  - `PressRadial`;
  - `Leaves` (stay on the flat leaf; switch on Warn by crossing the belt);
  - `Coins` (stack graph + spin compensation: take off along the line to the next centre).
- Probes: `walk | fork1 | hammers | climb | fork2risky | fork2safe | strip | full`.
- Move the tier and extent literals into Rules (ends the triple hard-coding).
- **Build the climb step first; it is the largest unknown.**

**Acceptance lines (to write before running)**
- Fork 1: gallery − coins ≥ 3 s for S and J.
- Fork 2: safe − risky ≥ 3 s for J and ≥ 2 s for S; risky − safe ≥ 0 *expected* for Run.
- Climb: Run punched 30–50 %, J ≤ 10 %.
- Hammer cell: push-offs ≤ 10 %.
- Press: Run downs ≥ 25 %, J ≤ 15 %.
- Leaves: Run dumps ≥ 40 %.
- 0 stuck / flung / pinned.

**Order of work**
1. Rules and Core tests: layout table, route, device blocks.
2. Static build + `ValidateEdit`.
3. `-Beat walk`.
4. Climb (with the face-ray check).
5. Bars → doors → hammers → press → leaves → drawers → coin spin.
6. Full runs with seeds 7 and 23, then `-Pieces mix` (king reach 1.15 m covers the 0.85 m gaps).

**Size**: about 3,500–4,000 lines touched.

## 9. Fun risks and knobs

| Risk | Watch in bots | Knob (Rules) |
|---|---|---|
| Drawer wall too punishing or too easy for first-timers | Run punch rate | Punch only the top row; `FileRest` 4.9 → 5.6 / 4.2; lamp Go threshold 3.8 s |
| Climb never chosen (the wall looks scary) or always chosen | Branch split per personality | Bridge length; press period 5.5 ↔ 5.0; strip 20 ↔ 24 m |
| Failed climb not slower than going round | Swept-run − safe-run | Drawer knockdown 1.8 → 2.2; add CP3b on the pier (cheaper) or keep none |
| Hammer cell choke or push-offs | Wait time, falls | `HammerPairSeconds` 0 → 1.0 (allows a sprinter chain); cell rails; 60 → 72°/s if too easy |
| Bars launch or pin pawns | Flung / pinned counts | High bottom 1.35 → 1.5; move 0.5 → 0.6 s; low pose resting on the floor |
| Door pinch, door shove too strong | Pinned, hits | Meeting gap 0.2 → 0.4 m; push 3 → 2 m/s; cycle 5.0 → 5.5 |
| Press trivial (jumping the wave) or too long a wait | Downs, waits | Wave lift; period 5.5 → 5.0; wave r 5.3 |
| Leaves fling, or the belt lane is too cheap | Flung, lane time | Angle 65 → 50; raise 1.0 → 1.2 s; belt −1.2 → −1.5 (R518 maximum) |
| Coin spin breaks riding or bot jumps | Fall rate rows 5–7 | Spin 24 → 0°/s; Ø3.2 → 3.6 |
| Coins too easy for careful players (R725: J 0–12 %) | Jumper falls | Rows 5–7 Ø3.2 → 3.0 (gap stays 0.85) |
| Wayfinding: bridge or climb not read at the Vault Foot | Human test; camera pictures | Gold edges and signs; a bridge-mouth arrow at eye height |
| Spread without a door | Bot arrival spread at the terrace | Fork-2 medians equal; R725 V10 door as a fallback behind the arch |
| Section short of the time targets | Leader and median | Stretch knobs (§6); a third dial |
| Camera in the court and beside the bank | Captures | Bank top 2.2 m over the pier; no overhangs on the walkways |

**Open decisions for the lead or user**
1. Fork 2 at the gallery end (this proposal) or at J1 (art-literal). The art-literal version puts the hammers on the risky branch only and makes the split about 85 m long.
2. Exit (0, 8, 150): this needs a prefab edit.
3. The climb-face exemption (`Climb …` prefix, E3 and E14).
4. Dropping the door.
5. Whether to accept the ~10 s leader shortfall or stretch the section.

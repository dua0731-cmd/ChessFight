## Pawn Rush map rules for the Royal Vault rework (main 81821e42, read-only)

**Headline facts**
- No commit after R725 touched the vault's code, prefabs or tests. Only the rework-notes commit c3d1a583 did.
- The vault is still the only draft in slot index 4: `Assets/Settings/PawnRushSections.asset:44-51`, GUID `43b7501a58bad1451f94d5cf7bb95486`.
- Its Course Prefab Test key is **9**.
- The protocol is now **v62** (`Assets/Scripts/Network/SteamSession.cs:186-196`), not the v59 the vault docs mention.
- The project copy `C:\유니티\ChessFight_TestCopy` (with its Library) and Unity 6000.3.11f1 are both on this PC.

**Biggest conflict with the art.** The concept art shows a pawn climbing a vault-block face that has gold handholds (zoom c_mid.png at about x 600, y 240). Both R725 and the shared validator forbid that:
- `SectionValidator.cs:28` requires every collider named `RV …` to carry NoClimbSurface.
- RoyalVaultValidation check E3 (`RoyalVaultValidation.cs:24`, around 501-512) requires NoClimbSurface on every solid's own GameObject.
- The vault rule says "nothing in the vault is climbable" (spec v2 lines 22-27).

A climbable face needs one of two things, plus E3 relaxed for that face: a name outside the `RV ` prefix (the clock tower uses `CT …`), or a change to the shared validator (documented in PAWN_RUSH_SECTIONS §7).

**Side finding: the "new" art is probably not new.** Design v0.1 §2 (`PAWN_RUSH_ROYAL_VAULT_DESIGN_v0.1.md:93-122`) describes an attached concept image that matches this one almost item by item:
- start carpet; knee-high gold bars, then two pairs of green panels; coin towers over the abyss;
- a crown-circle merge; two vault dials with hammer arms; a green block with a crown box on top;
- a chained crown box over a crown circle; two emerald belts; a big hinged plate;
- stairs, a scales-and-chest terrace, the curtain arch, an inner room.

v0.1 read the block as having side stairs ("윗길"). The new art clearly shows a climber on it.

---

### (1) MUST: engine contract or validator-enforced

Each item ends with how R725 meets it (**R725 ok**, **R725 partly**, **R725 no**).

1. **Section root.**
   - The prefab root carries `PawnRushSection` (id, displayName, `kind = Obstacle`/0, entry, exit, exitYaw, beats) plus the vault's own root component. That component's Awake builds `Content` and calls `Describe` (`PawnRushSection.cs:97-106`; `RoyalVaultSection.cs:13-27`).
   - Root-only prefab built in code: AI tools do not hand-write nested prefab YAML (DECISIONS P24, line 79).
   - R725 ok.
2. **Prefab YAML must equal the code.** `PawnRushRound` places sections and reads `ExitWorld` while they are still inactive, before Awake (`PawnRushRound.cs:177-196`).
   - So the YAML `id`, `displayName`, `kind`, `entry`, `exit` and `exitYaw` must equal what `Describe` sets (PITFALLS #68, line 76).
   - This applies to both `Late_3-3_RoyalVault.prefab` and the map-test twin `PawnRushMaps/RoyalVault.prefab` (vault check E1).
   - Today: id `Late_3-3_RoyalVault`, displayName 왕실 금고실, kind 0, entry (0,0,0), exit (0,12,196), exitYaw 0, `beats: []` (filled by Describe at Awake).
   - R725 ok.
3. **Entry.** The middle of a 12 m threshold, on the floor, facing +z (`PawnRushSection.cs:48-53`).
   - Walls and rails start at |x| ≥ 6 (PAWN_RUSH_SECTIONS.md:118).
   - The corridor into slot 4 follows a slot-3 mini-game, so it has the **Mid** style: lid 6.5 m, walls |x| 6..6.6, floor-body top 0 (`SectionCorridor.cs:25,36-41,51-52,62-75`).
   - The vault's opening must therefore be ≥ 6.5 m tall and level with corridor y 0.
   - E13 measures the floor 0.6 m in at x −5.5/0/5.5 within 0.06 m (`RoyalVaultValidation.cs:1030-1053`).
   - R725 ok: entrance lintel from 6.5 m, south walls at x −28..−6 and 6..16.
4. **Exit.** A level floor 12 m wide (|x| ≤ 6) facing +z, so the **Late** corridor (lid 7.5, walls |x| 6..6.6) and then the ending (`Final_AudienceHall_Temp`, a 12 m wide floor) attach.
   - Keep exitYaw 0; all sections use it.
   - Validator: floor at the exit 0.5 m back, found by a ray from 1 m above, 2 m long (`SectionValidator.cs:87-92`). The same check applies to the entry 0.5 m in.
   - R725 ok: room walls |x| 6..6.6 up to y 19.5 (12 + 7.5).
5. **Footprint.** Nothing solid outside z ∈ [0, exitZ], apart from the south wing walls at |x| ≥ 6 and z ≤ 0.6.
   - The corridors occupy the 10 m before and after, and the next section starts at exit + 10 (E13).
   - So the art's "inner hall behind the arch" is the ending section, not vault geometry. Only a short runout after the arch belongs to the vault.
   - R725 ok.
6. **ProgressPath required** (`SectionValidator.cs:50`).
   - White and black lengths must match within 0.1 m (`:56`; `Course01Validator.cs:28`).
   - No gap over 1.5 m (+0.05). A gap means no floor within 4 m below a path point (a ray from 1 m above, 5 m long). A long gap is measured between the two floor colliders (`SectionValidator.cs:121-147`).
   - Points inside an `IntendedGap` box are skipped (`:136`; `IntendedGap.cs:21-25`).
   - Legs with under 0.01 m of flat travel count as a climb and are skipped (`:130`). **A wall-climb leg must therefore be purely vertical (same x, z) or sit inside an IntendedGap.**
   - Leg labels: `Legs.Length == route.Length`.
   - R725 ok: one path, 200.9 m, widest gap 0.85 m, one IntendedGap for the pad flight.
7. **Obstacle reach (ObstacleSpan).** Every span group must cover the whole walkable width where it stands (`SectionValidator.cs:38-46`; `Course01Validator.cs:138-171`).
   - Walkable means a CourseFloor top within ±0.6 m of `probeY`, and not blocked by a wall whose top is above probeY + 0.3 with its bottom below probeY + 1.5 (`:173-198`).
   - The scan runs ±30 m in 0.1 m steps with 0.05 m tolerance.
   - `across` is a world direction and `probeY` a world height (`ObstacleSpan.cs:13-20`). They work as section-local values only because Validate Sections places every section unrotated at (0, 0, 20000) (`SectionPrefabMenu.cs:179`).
   - Colliders under an ObstacleSpan, ObstacleContext or ObstacleMotion are ignored as "obstacle" (`Course01Validator.cs:200-202`).
   - R725 ok: spans on hurdles, bulkheads, hammers, press, drawers, door.
8. **Checkpoints.**
   - Build with `CourseBuilder.Checkpoint`: a trigger width × 3 × 2 plus six spots (`CourseBuilder.cs:183-196`).
   - Section-local numbers 0..99. The round makes them slot × 100 + n, so 400+ in slot index 4 (`PawnRushSection.cs:60,143`).
   - Numbers must rise along the way, because only a higher order replaces the current one (`Checkpoint.cs:6-8`).
   - Every spot needs floor within +1 / −1.5 m (`SectionValidator.cs:64-73`).
   - **The offline respawn is the bottom centre of the first BoxCollider** (`Checkpoint.cs:20-28`).
   - R725 ok on these points; whole-floor coverage is new item N5.
9. **KillVolume present** (`SectionValidator.cs:86`).
   - Box trigger, read axis-aligned: rotate the parent, not the volume (`KillVolume.cs:13`). Respawn after 1.5 s (`:18`).
   - **`FallDistanceRespawn` (the 8 m drop rule) is attached to no prefab, scene or code anywhere today.** Only listeners exist; the banquet hall's comment assumes it works.
   - The match link's world FallLimit is y −40 (`SteamPawnRushLink.cs:74`), which a raised late section rarely reaches.
   - So every pit or deep-vault floor needs its own kill volume above anything solid. E7 checks this: rays from 1 m outside every platform edge must hit a kill volume.
   - R725 ok: pit volume y −8..−4 and a far-below one at −42..−40.
10. **No-climb.**
    - The ragdoll climbs any solid steeper than 55° (`NoClimbSurface.cs:6-11`).
    - At runtime, NoClimbSurface marks only colliders on its own GameObject (`:27-31`). The validator, however, also accepts it on a parent (`SectionValidator.cs:111-116`). Put it on each collider's own object, as E3 does.
    - `CourseBuilder` with noClimb does this already (`CourseBuilder.cs:241`).
    - `KitOf` returns null for the vault (`SectionValidator.cs:98-108`), so the material-based climb checks are skipped. Do not add the vault kit there: all of its materials are the same grey.
    - R725 ok: nothing is climbable. This is the conflict with the art described above.
11. **Motion purity.** Every mover is a pure function of `ObstacleClock` (HANDOFF §4 rule 7, `HANDOFF.md:281`; DECISIONS G2, line 172).
    - Enforced by `Tools/run-tests-linux.sh:220-241`: a kinematic body using MovePosition must read ObstacleClock or inherit `Obstacle`, unless it carries a `StateDrivenMover:` comment and is offline-only.
    - Hits are judged only where `ObstacleClock.Authority` holds or on the locally simulated pawn.
    - Anything a player's state changes needs an `ISectionNetPart` (≤ 96 bytes per round, PAWN_RUSH_SECTIONS.md:120) and a protocol bump once in the pool (rule 9, `HANDOFF.md:283`).
    - R725 ok: all clock-driven, no ISectionNetPart (E11).
12. **No `FinishZone` in an obstacle section.** `CrownFinish.Bind` takes the first FinishZone in the round (`CrownFinish.cs:99-110`).
    - R725 ok (E12).
13. **Beats are engine data, not only HUD labels.** Since R786, `TryProgress` (`PawnRushRound.cs:343-372`) uses them for stuck-back.
    - `StuckWatch.Back` (`Core/PawnUnstuck.cs:72-87`) ignores checkpoints whose spots lie outside every beat, so every CP spot, and every place a pawn can stand or climb, must be inside a beat box.
    - The first matching box wins (`PawnRushSection.cs:149-155`).
    - Beats also drive the standings (`PawnRushStandingsHud.cs:180-200`), sound gating (`SectionSoundGate.cs:23-28`, ear +1.5 m / +6 m up) and the loading prewarm (N4).
    - ProgressPath.Along takes the nearest 3D point (`ProgressPath.cs:54-73`), so the path order sets checkpoint order for stuck-back.
    - R725 ok: E10 puts every floor sample in a beat.
14. **Wire range.** In the cumulative round, section exits must stay within ±8188 m across and ±260 m in height (`PawnRushRound.cs:241-260`; WirePoint limits ±8388 / ±320 m).
    - R725 ok: +12 m.
15. **Names the round reads.**
    - Keep the prefab name prefixed `Late_`. Since JY-gfx, `GfxSections.CourseOf` picks the course from the GameObject name (`GfxSections.cs:37-43`).
    - Keep the id stable: corridor kits and `FramesItsEnd` match on ids (`MiniGamePalaceArt.CorridorModels.cs:112-128`; `SectionCorridor.cs:101`).
16. **Engineering rules.**
    - Core (`RoyalVaultRules`) stays Unity-free (rule 4).
    - New files get a `.meta` from `Tools/Generators/mkmeta.py`, converted to LF (rule 11; PITFALLS #92).
    - Child parts are built in `Configure`, not Awake, because Edit-mode validators never run Awake (PITFALLS #90).
    - Copy loop variables before lambdas (PITFALLS #91).
    - Validators freeze the clock and wait for FixedUpdate (PITFALLS #94).
    - One YardImpact shell per moving part (PITFALLS #95).
    - Never run `Tools/Generators/gen_pawnrush_sections.py`: it rewrites the R300-era 7-slot asset.
    - The end-of-work tests (Test-NetworkCore, Test-NetworkCompile or `run-tests-linux.sh --compile`) must pass; the 14 "Royal vault" Core tests pin R725 constants, from `NetworkCoreTests.cs:1024` on.

### (2) SHOULD: design conventions and fun rules

1. **Grey rule (user, 11-17/18; memory grey-box-maps; vault doc §6, lines 112-117).**
   - Every model wears `RoyalVaultLook.Greybox` (`M_VaultGreybox` #BDB9B1).
   - Signals are separate `Cue …` objects in CueRed #FF4A3A, CueGreen #59FF73, CueGold #E2B23C, plus Ink #292433.
   - Cue states: Off / Go green / Warn red at 4 Hz / Stop red. Gold marks static jump and landing edges.
   - Signs are `Label …` objects (YardKit.Label ink, yaw 0, no collider). Solids and pictures are `RV …` (E14).
   - The R780 and R816 drafts do NOT follow this; see N11. If climbing is added, gold handholds as Cue pictures fit both the art and this rule.
2. **Fork rule (DECISIONS P43, line 98; v0.1 line 75; concept art v2 line 79).**
   - Near-and-hard versus far-and-easy, and both branches pass the section's devices, then merge at once.
   - No flat side bypass around a hazard (R653).
   - Main way 8–12 m wide, required way ≥ 2.4 m, regroup platforms ≥ 28 m (v0.1 line 88).
3. **Rules already settled (v0.1 lines 68-77).**
   - An obstacle you can side-step by walking is pointless (R301 wind).
   - Timed devices need enough exposure.
   - Paired devices run half a period apart, so there is no "green-light wave".
   - R680 speeds and periods are the floor: periods shorter, warning time and hit speed unchanged.
   - Longer courses spread players, so add regroup devices (R288/R301; PAWN_RUSH_SECTIONS §10, lines 294-312).
   - A ride floor never pushes back faster than 1.5 m/s (R518).
   - Failures should be cheap and landings generous (J, R685-687).
   - Rules should read as chess (R687).
4. **Movement numbers.**
   - Stairs ≤ 19.5° (`CourseBuilder.cs:74-76`), built as visible steps plus a hidden walking slope; the vault's recipe is 16 × 0.25/0.75 = 18.4° (spec 1.12, lines 578-587). The ragdoll walks 14°; relief ramps use ≤ 13°.
   - Auto step-up 0.25 m and ledge assist 0.2 m; jump 4.9 m/s (`PawnRushPhysicsParams.cs:20,34,37`).
   - Reach on a +0.5 m hop: 1.44 m running, 2.07 m sprinting, **1.15 m as a king** (spec lines 403, 1035). Late runners may be promoted pieces, so keep required jumps within king reach, and test pieces with keys 1-6 in the map test.
   - Concept art v2 line 73: required gap ≤ 1.5 m, jump lip ≤ 0.6 m.
5. **Climbing (if used; clock tower doc lines 111-147).**
   - Climb 1.2 up / 1.6 down / 0.9 sideways m/s; stamina 8 s (≈ 9.6 m per climb, no cost while hanging still); rook climbs at 0.7×.
   - Required climbs ≤ 55% of a pawn's 9.6 m (≈ 5.3 m) and ≤ 80% of a rook's 6.7 m. The art's roughly two-storey block can only be an optional risky route, or needs ledges.
   - There is no "climb down from the top" move.
   - Add a face-ray check like the clock tower's (`RoyalClockTowerValidation.cs:160-194`).
6. **R690 ending (vault doc line 31; spec D1/0.2#2, lines 87 and 144-147; ART_PHASES lines 22-25; concept art v2 lines 85-100).**
   - Sequence: level runout (spec: no obstacle in the last 12 m; concept v2: 12–18 m after the last strong device, terrace 12 × 6 m with a CP, nothing in the 6 m before the arch) → open arch ≥ 12 m wide and ≥ 5 m tall (R725: 12 × 6), no door, "7" on it → 4 m level → exit.
   - Upper-palace boundary: marble and purple velvet in the art phase.
   - Not the mini-game boundary's 4 steps down and entry band.
7. **Six-beat rhythm and time (concept art v2 lines 36-47; v0.1 lines 9-19, 79-91).**
   - Path 200–260 m (safe route +20–25%); height 0 → +10..12; floor 40–70 × 130–200 m; 6 beats; CP 5–6.
   - Leader about 1:20 and median about 2:00. The 4-minute section budget in concept v2 line 13 is still an open decision (v0.1 line 322).
   - Do not fill time with long-period gates.
8. **Bot acceptance targets (spec §5.3, lines 1829-1850).**
   - Global: 0 stuck/flung/pinned, ≥ 95% pass, leader 70–90 s, median 105–140 s.
   - Per-beat limits, plus fork balance: towers at least 3 s faster than the corridor for careful bots.
   - R725 left the leader and median short (vault doc §7, lines 171-176).
9. **Camera.** Moving parts that sweep between the camera and the pawn get `CameraSeeThrough`, enabled while moving (R725 does this). Avoid low overhangs over walkways, because the camera pulls in (R725's belt-under-shelf note, vault doc line 190).
10. **Stage-3 art rules (ART_PHASES lines 71-82):** no water, no chandeliers. The art's chandeliers and candles in the deep vault are an art-pass matter, not grey-box.

### (3) New since R725 (64 commits R726-R833 plus JY-gfx), and what the rework must do

- **N1 – R727, R733, R827 (protocol v60 → v61 → v62).**
  - The observatory moved into the pool, so the vault is the only slot-5 draft.
  - Future pool step: append after the observatory, protocol v62 → v63, `FramesItsEnd` at `SectionCorridor.cs:101` (vault doc §10 step 4).
  - Vault doc §10 steps 2-3 are stale. The course table is written automatically from `prefabs` only (`PawnRushCourseTableWriter.cs:55-56`), and the version numbers are old. For the draft: nothing.
- **N2 – R729.** A fall is credited to the last beat the pawn was in (`SectionPlaytest.cs:54-56`). Beats no longer need to reach down into the pit.
- **N3 – R730.** A far fog runs from round start (`PawnRushRound.cs:124-133`). Any haze of the vault's own must go through ZoneLight (N6), not straight into RenderSettings.
- **N4 – R732 RoundPrewarm** (behind the match loading screen only).
  - It tours the entry (+3 m), each beat's middle at `beat.min.y + 2.5` (`RoundPrewarm.cs:27,157`) and the exit.
  - R725's beats start at y −9, so the camera would sit in the pit. Set each beat's min.y near its floor.
  - Only SetActive-false renderers are pre-drawn (`:186-193`). VaultCue toggles `renderer.enabled`; this is fine for a draft.
- **N5 – R733 (and R825's lesson).**
  - Checkpoint triggers cover the whole floor: `CourseBuilder.CoverFloor` / `CheckpointBox` (`CourseBuilder.cs:202-222`).
  - Keep each box centred on clear floor, because the offline respawn is the box's bottom centre. The banquet hall respawned inside its fountain.
  - R725 uses 2 m strips plus a CP0 reach box, so redo all of them. Keep scales, chests and the press medallion away from box centres.
- **N6 – R734 ZoneLight / ZoneLightMixer.** Needed only if the vault gets its own sun, ambient or fog: `ZoneLight.Add` plus a per-frame `Ease` (PAWN_RUSH_SECTIONS.md:114; DECISIONS P62). Grey box: nothing.
- **N7 – R747-R758 localization.**
  - `SignText.TranslateUnder` runs when a round is built (`PawnRushRound.cs:204`; `SignText.cs:7-28`). Any Hangul TextMesh text is its own lookup key, and a missing key stays Korean with no error.
  - The Course Prefab Test does not sweep, and `Find-Untranslated.ps1` scans only `Loc.T` / `Loc.F` calls.
  - Draft: no entries needed. "왕실 금고실" is already at `Strings.txt:401`.
  - At pool time: add each sign's full text as a row (columns ko, en, zh-Hans, ru; `Strings.txt:6`, block at line 1001), and keep English lines under about 12.6 m.
  - Countdown words that code writes later ("열림", "닫힘") will not translate unless the code calls `Loc.T`.
- **N8 – R763-R764 corridor kits.** None for the vault, so it gets the code picture (`CorridorModels.cs:112-128`). Nothing to do.
- **N9 – R783-R784 relief ways.** Slot 5 and drafts are excluded (PAWN_RUSH_RELIEF_WAYS.md §3, lines 34-42). Nothing to do.
- **N10 – R786 stuck-back.** See MUST 13: every checkpoint spot and every climb face inside beats; the path along the way.
- **N11 – R780 clock tower and R816 banquet hall drafts.**
  - Key numbers shifted; the vault is 9.
  - Their style:
    - The palette is `RoyalClockTowerLook`: grey floor, orange = climb, slate = no-climb, violet = mover, green = rest, blue = way down, red = comb.
    - Both drafts share it; prefixes are `CT …` and `BH …`.
    - There are no `Cue` objects: the colour sits on the models.
  - Validators: `RoyalClockTowerValidation` (SectionValidator, inventory, face rays, a 14.5 s Play sample, pictures) and `GrandBanquetHallValidation`, run through `Tools/Run-RoyalClockTower.ps1` and `Tools/Run-GrandBanquetHall.ps1`.
  - Checkpoints use CoverFloor (clock tower) and CheckpointBox (banquet hall).
  - Copy their validation pattern, not their palette.
- **N12 – R810-R827 LOD and polygon work.** Far-LOD switching (`LodSwitch` 20 m at bias 1, about 40 m at the default bias 2) applies to modelled FBX dressing only. The polygon audit counted pool prefabs only. Grey cubes: nothing.
- **N13 – JY-gfx.**
  - `GameGfx.InScope` covers only PawnRush_Round, PawnRush_Course01 and PawnRush_Sections (`GameGfx.cs:21-24`). The Course Prefab Test scene PawnRush_Courses is not dressed at all.
  - `GameSurfaces` gives Gfx Lit twins only to URP Lit material assets (`GameSurfaces.cs:233-241`). `Arena.Lit` runtime materials are left alone, so the grey material needs nothing.
  - In a round, a section whose name contains `Late_` gets `GfxMapLights.Course3Default` ("a plain darker interior") and a rig with a shadow-only sun lid over its whole box (`GfxMapLights.cs:148-158,286-296,915-960`). A grey vault in a round would read dark; decide at pool time between a map entry and accepting the default.
- **N14 – R824/R826.** HANDOFF and REQUIREMENTS were condensed. The R725 log now lives in `Docs/Archive/HANDOFF_LOG_R497_R809.md`.

### (4) How a draft is registered and opened today

**Registration**
1. A root-only prefab in `Assets/Prefabs/PawnRushSections/` carries `PawnRushSection` (YAML equal to `Describe`) and the vault root (`buildIfEmpty: 1`, Awake builds it).
2. The section set lists it under slot index 4 ("장애물 3 (후반 · 윗궁)", kind 0) in **`drafts`**, after `prefabs` (WarRoom `059960ab…`, Library `c4dcbac7…`, Observatory `6450fa13…`) (`PawnRushSections.asset:44-51`; `PawnRushSectionSet.cs:22-25`).
3. A build hook in `SectionPrefabMenu.Report` builds it for Validate Sections (`SectionPrefabMenu.cs:190-192`). The drafts are included at lines 123-126.
4. A round never draws it, because `Options` reads only `prefabs` (`PawnRushSectionSet.cs:35-58`). The course table ignores it too, so there is no protocol or table change.

Reusing the same prefab and GUID keeps the key number and every link.

**Opening it**
- Menu **ChessFight → Pawn Rush → Open Course Prefab Test** (`CoursePrefabMenu.cs:26`, scene `Assets/Scenes/PawnRush_Courses.unity`) → Play → **key 9**.
  - Order: 1 garden, 2 carriage yard | 3 stair hall, 4 clock tower, 5 banquet hall | 6 war room, 7 library, 8 observatory, **9 vault** (`CoursePrefabTest.cs:57-74,130-131`).
  - Key 0 is the 10th entry; there are no keys beyond 10, and inserting anything earlier shifts the number.
  - It builds as slot index 4 (CP 400+), with a new TickCount seed on each build, 6 a side, entry at the origin, the pawn 4 m in (needs a floor there), no corridors, offline (`:76-114`).
  - Keys: F8 rebuild with a new seed, F5 switch team, R / Backspace.
- Batch check: `CoursePrefabMenu.RunPlayBatch` passes when the pawn stands within 12 m of the entry and the console shows no errors (`:144,168,176`).
- Map-test twin: right-click `Assets/Prefabs/PawnRushMaps/RoyalVault.prefab` → **ChessFight → Test In Pawn Rush Map Test**. Never right-click the section prefab (rule 12).
  - Or use Open Map Test and `]` / `[`.
  - It builds as slot 0 (CP 0-6), starting at the child "Start" (0, 0, 3).
- Checks:
  - Menus Validate → Sections, Validate → Royal Vault (Edit) / (Play) (`RoyalVaultValidation.cs:341,1134`), and Validate → Royal Vault Bots (Play) (`RoyalVaultBotTest.cs:363`).
  - Command line: `./Tools/Run-RoyalVault.ps1 -What ValidateEdit|Validate|Bots` on the project copy.

### Stale numbers to fix in docs and memory

The vault's key is written as **7** in all of these:
- `HANDOFF.md:342`
- `PAWN_RUSH_ROYAL_VAULT.md:3,13`
- `PAWN_RUSH_SECTIONS.md:90` (the menu table; line 101 already says 9)
- `README.md:46`
- `DECISIONS.md:117` (P61)
- spec v2 line 3
- the memory file royal-vault-map.md

The rework notes say 8 (line 27).

Vault doc §10 and spec §4.2 still carry old protocol numbers, the old pool order (no observatory) and `SectionCorridor:98`, which is now line 101.

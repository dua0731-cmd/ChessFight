{
 "scores": [
  {
   "proposal": "A",
   "concept_fidelity": 8,
   "fun": 6,
   "rules_and_physics": 5,
   "feasibility": 5.5,
   "total": 5.9,
   "fatal_problems": [
    "The crown press never touches the route. The S->N chord runs 3.5 m from the dais centre (body edge at 3.2 m). The 4.2 m box reaches only 2.97 m at its corner, plus a 0.15 m crush shell (3.12 m). Only the radial wave is left, and it spares airborne pawns. The die is side-stepped by the layout itself; vault doc §5 (line 101) records that the round plan-A press was dodged the same way.",
    "There is an unintended pit hole on the branch A calls fall-free. The strip gap at z 68-76 is bridged only by the two leaves. When one inner edge rises to 60°, its half (x 12.5-15 or 15-17.5) has no floor under it. A pawn bumped off the flat leaf falls to the pit and respawns at CP1 on J1, about 30 s back. This breaks A's own safe-branch balance.",
    "The hammer offset does not remove the green wave. At 72°/s with A's drum, the zone half is 2.96 m (zones 55.04-60.96 and 71.04-76.96) and each zone is clear 3.30 s of every 5 s. If H2 is H1 delayed 4.0 s, a sprinter who leaves as H1 clears reaches zone 2 at +4.44 s. That is 0.44 s after H2 cleared, with 2.86 s of clearance left, so it chains with no wait. With the opposite sign the runner chains instead. The claim that 'both wait about 1-2 s' is false."
   ],
   "best_ideas": [
    "Most faithful to the art's flow: fork 2 at J1 by the sideways bridge, the merge on the terrace, 6 staggered stacks including the drawn side-by-side pair S4/S5, and door leaves parked along the wall as drawn.",
    "Coin geometry checks out: every edge gap is 0.76-0.85 m and each hop rises 0.5 m, inside king reach (1.15 m onto +0.5 m).",
    "Climb-face drawers with 45° bevelled tops, so nobody can top out onto a moving part. Climb time is counted from a jump latch (about 2.6 s and 2.1 stamina), not from the floor.",
    "A backward emerald belt on the fork-2 bridge (−1.0 m/s) taxes the safe branch's entry and uses the art's belt A.",
    "The deep vault is colliderless pictures below y −8, with the deep floor picture at y −30 so it never reads as a floor."
   ]
  },
  {
   "proposal": "B",
   "concept_fidelity": 6.5,
   "fun": 7.5,
   "rules_and_physics": 6.5,
   "feasibility": 5,
   "total": 6.3,
   "fatal_problems": [
    "The rooftop drawers reuse R725's phases 0 / −1.5 / −3.0 s at a 4.0 m pitch (z 101.5 / 105.5 / 109.5). At 2.5 m/s one pitch takes 1.6 s, so after one wait a walker passes the other two right behind them. This is the green wave that proposal C identified in R725 (DrawerPhase {0, −1.5} at a 3.8 m pitch), and it is the risky branch's main threat.",
    "The drawer-wall fronts punch 0.8 m out and have flat tops at y 6.8 and 7.8, only 0.2 m under the apron. A climber can top out onto an out drawer (0.8 m deep, more than the 0.4 m landing a top-out needs, open headroom) and ride it back in. That gives a moving-ledge shortcut and a fling risk on the vault's one climbable face.",
    "Fork 2 is moved off J1. In the art the bridge plainly leaves J1's front-right corner, before the hammers (crops y5 and c_mid). B replaces the clearest structural element of the user's newest input; that change needs the user's yes.",
    "By B's own fork-2 estimate the climb route stays 2.9 s faster in expectation even for blind runners (36.4 vs 39.3 s). That fails B's own line 'risky − safe ≥ 0 expected for Run', so the far way is dominated.",
    "The swinging doors push a fixed 3 m/s toward −z. On the 0.8 s reopening stroke the back of the leaf sweeps toward the 0.6 m wall recess, and the −z push drives pawns into the leaf: a pinch."
   ],
   "best_ideas": [
    "Same-phase hammers (HammerPairSeconds 0), matching the drawn pose. With R725 geometry each zone is clear 4.06 s of every 6 s. Chaining both needs 18.96 m in 4.06 s (4.67 m/s), above the 3.6 m/s sprint, so every speed stops once in the 5.04 m cell. No speed gets a green wave.",
    "The drawer-file climb face: 4 files of 2.5 m with drawers only in the upper 1.9 m band. A file's lamp shows Go only when a full climb fits (at least 3.8 s). A punch makes the climber let go, and the fall of 4 m or less does not knock it down. Gold handholds are Cue pictures.",
    "Leaves hinged at the belt edge with the outer edge rising to 65°, as drawn. Riders slide onto a middle belt running back at −1.2 m/s, which costs time but never a fall. One side is always flat (up 3.0 s, sides 3.5 s apart). VaultPlate only needs a rotated root.",
    "Lifting gold bars with a one-line rule: low means jump (top 0.45 m), high means run under (bottom 1.35 m). They hit only while moving.",
    "A Ø7 crown-coin rest (CP1) and smaller Ø3.2 tops on rows 5-7 make the near way harder while every gap stays 0.85 m.",
    "The disc press is railed in, and the route chord passes 2.2 m from the centre, under the box's corner.",
    "Build the bot's Climb step first; add the acceptance line 'risky − safe ≥ 0 expected for Run'."
   ]
  },
  {
   "proposal": "C",
   "concept_fidelity": 6.5,
   "fun": 4.5,
   "rules_and_physics": 8,
   "feasibility": 8.5,
   "total": 7.1,
   "fatal_problems": [
    "The section is too short, and C moves the target instead of meeting it. Bot leader 50-56 s and median 66-74 s against windows of 70-90 and 105-140 s; C proposes new windows of 50-65 and 65-90. That goes against the late slot's 'make it harder / too easy' feedback (R711, R721) and R788's playtime rule. With a 136 m risky path the shortfall is structural.",
    "The R725 hammers are kept verbatim (HammerPairSeconds 3.0 at 60°/s, axles 12 m apart). H2 clears at T+3.00 and a sprinter reaches zone 2 at T+3.33 with 3.73 s of its 4.06 s clearance left. The measured 94 % sprinter chain stays the default on the risky branch's main device.",
    "The near way of fork 1 stays easy. The R725 towers are verbatim (Jumper falls 0-12 % against a 10-35 % target), while the far way swaps its timed hurdles for static 0.6 m bars. C's own estimate puts the far way at least 11 s slower for every bot type, Run included. The low path is dominated, and the short way is not clearly the harder one, which is the R722/R723 complaint. The static climb face adds no timing threat either (R781 'bland')."
   ],
   "best_ideas": [
    "The art-literal skeleton at the lowest cost (about 2,300-2,800 lines): fork 1 at the forecourt; fork 2 at J1 with a side bridge; the risky line straight up the middle (stacks, dials, climb, drawer ledge, 1 m gap, 2 m drop); the safe column on the east; the merge on the plaza before the arch.",
    "The climb face is a separate 0.2 m collider (z 84.0-84.2) named 'Climb …', in front of the NoClimb block body. SectionValidator's 'RV ' rule stays untouched; only E3 and E14 get an exemption, plus a face-ray check E16 copied from RoyalClockTowerValidation lines 160-194.",
    "Drawer phases 0 / +1.6 / +3.2 s at a 4.2 m pitch make the wave run against the walker; R725's −1.5 s lag was a green wave at a run. Sweeps go into the abyss and respawn at CP4, one step back, so failure stays cheap.",
    "The press court is exactly the die's 8 m width, closed by NoClimb cabinets. With an 8 × 4 m crown box and a 5.0 s period the run window checks out at [0.3, 1.74) s, 1.44 s per cycle.",
    "Checkpoints are numbered per branch (risky 2→3→4→7, safe 2→5→6→7), with at least 3.8 m of abyss between the branches. StuckWatch.Back uses only checkpoints the pawn has reached, so it never crosses branches.",
    "Acceptance line: 'a risky run with one knockdown or one sweep, minus a clean safe run, is ≥ 0 for Jumper'. Tiers (0 / 4 / 8 / 6) move into Rules for the validator and the bots.",
    "Weights used for every total: rules_and_physics 0.35, feasibility 0.25, concept_fidelity 0.20, fun 0.20 (engineer lens)."
   ]
  }
 ],
 "winner": "C",
 "grafts": [
  "From B: HammerPairSeconds 3.0 → 0 (same phase, as drawn). On C's geometry (zones 62.02-68.98 and 74.02-80.98, clear 4.06 s of every 6 s) chaining needs 4.67 m/s, so every bot stops once in the 5.04 m cell. At the 72°/s knob it needs 5.6 m/s, so the fix still holds. Update the Core test that pins HammerPairSeconds to half a turn.",
  "From B, with A's bevel: replace C's static face with drawer files. Drawers sit only in the upper ~1.9 m band of the 4 m face; the lower part stays plain for hanging waits, which cost no stamina. Use a per-file Go lamp (only when at least 3.8 s remain before the punch), a punch of 0.8 m in 0.3 s that makes the climber let go (push 2.5 m/s, no knockdown), and 45° bevelled or NoClimb drawer tops. Gold handholds are Cue pictures.",
  "From B: tilted leaves as drawn. Hinge them at the walkway or belt edge, raise the outer edge to 50-65°, and let riders slide onto a backward belt (≤ 1.5 m/s). This costs time, not falls, and needs only a rotated VaultPlate root. Keep one side flat at all times: non-flat time below half the cycle offset, 3.0 < 3.5 s in B.",
  "From B: make at least bar 2 a lifting bar (low: top 0.45 m, jump; high: bottom 1.35 m, run under; 3.6 s cycle; hits only while moving). Any bar left static uses R725's people-tested 0.5 m top, not 0.6 m.",
  "From B: smaller Ø3.2 tops on rows 5-7, with the gap kept at 0.85 m, and the rest drawn as a crown coin. This hardens the near way for careful bots (R725 Jumper falls 0-12 %).",
  "From A: a backward emerald belt on the fork-2 bridge (about −1.0 m/s, emerald pictures), so the safe branch's entry costs tempo. Make the bridge mouth readable from J1 with a gold edge and a sign.",
  "From A and B: the dial disc and bezel ride the Spinner root, so the dial visibly turns with its crank. The mallet is drawn as a drum spanning the walkway over R725's unchanged head collider.",
  "From B: acceptance line 'risky − safe ≥ 0 expected for Run' at both forks. Probe the climb before any other device.",
  "From A: the deep-vault floor picture at y −30 or lower, and nothing flat within 12 m under any path."
 ],
 "must_fix": [
  "Hammer pairing. Do not ship C's verbatim 3.0 s half-turn pair: H2 clears at T+3.00 and a sprinter arrives at T+3.33 with 3.73 s left, the 94 % chain R725 measured. A's 4.0 s lag at 72°/s chains one speed class too. Use same phase (0 s) and add a Core test that sweeps constant speeds 2.5-3.6 m/s and asserts no speed passes both zones without a stop. Add the R725-planned 1.2 m rails on the rest cell if push-offs exceed 10 %.",
  "Drawer rows. Phases must run against the walker: R725's {0, −1.5} at 3.8 m and B's 0 / −1.5 / −3.0 at 4.0 m both chain at 2.5 m/s (1.52-1.6 s per pitch). Keep C's 0 / +1.6 / +3.2 at 4.2 m, and add a Core test that no speed in 2.5-3.6 m/s passes all drawers without a stop.",
  "The climb face, part 1: a separate thin collider (C's 0.2 m box at z 84.0-84.2) in front of the NoClimb body, named outside 'RV ' (for example 'Climb …'), with exemptions only in E3 (RoyalVaultValidation lines 501-512) and E14. Add a face-ray check modelled on RoyalClockTowerValidation lines 160-194. It must find the face climbable at three heights, and these unclimbable: block sides, cabinet, drawers, dials, hammer heads, bulkhead panels, stack sides, gantry, chains, leaves and court cabinets.",
  "The climb face, part 2: put the face's volume (y 4 to 8.5) inside a beat box. If the ProgressPath uses the climb, the climb leg must be purely vertical (SectionValidator skips legs under 0.01 m of flat travel). Add a Core test that the climb stays under 55 % of a pawn's stamina and 80 % of a rook's (4 m gives 42 % and 60 %). Build the bot Climb step (Grab plus forward, the LabAutoTest.ClimbMoves pattern) before any other device.",
  "Time. Keep the windows at leader 70-90 s and median 105-140 s; do not adopt C's 50-65 / 65-90 without the user's decision. Estimated leaders are A 56-62 s, B 60-66 s and C 50-56 s. Close the gap with failure first: same-phase hammers, a timed climb, lifting bars, smaller late tops. Use length knobs only after that (C's K-len, a block C with +9 m of roof, about +5-6 s on the leader).",
  "Exit. Any new exit (A (0,5,140), B (0,8,150), C (0,6,130)) needs the `exit:` line edited in both Late_3-3_RoyalVault.prefab and PawnRushMaps/RoyalVault.prefab (check E1). E13's exit floor probe moves to the new y. Room walls stay at |x| 6..6.6 up to exitY + 7.5. Keep at least 4 m of level floor after the arch: C's arch ends at z 126.6, so an exit at z 130 leaves only 3.4 m.",
  "Leaves. No raised leaf may open a hole in the walkway. A's strip gap at z 68-76 drops pawns to the pit (respawn at CP1, about 30 s back); add a catch floor or belt under it. Riders must slide only onto floor that is designed for them. If R725-style plates are kept, a checkpoint must sit right before them (C's CP6 at z 87).",
  "Press. The crossing must pass inside the die's reach; A's chord, 3.5 m from the centre, clears the 4.2 m box and its 0.15 m shell. Declare the ObstacleSpan reach honestly: the declared reach is what gets checked, so for a round press it must equal the wave radius. A round press also needs a radial VaultPressWave mode (a port of SlamChest.Shock), a radial PressSafeToCross and a Core test (about 150-200 lines). Otherwise keep C's band die, which is the court's full 8 m.",
  "Doors. Keep R725's sliding bulkheads (0 pinches measured) drawn as framed vault doors. If swinging leaves are chosen, the push must follow each stroke's face motion (A/B push a fixed −z or +z), the recess must be at least 0.8 m, and a Play pinch check must be added for the reopening stroke.",
  "Fork balance. Write the acceptance lines before running: corridor − stacks ≥ 3 s for Sprint and Jumper; expected risky ≥ safe for blind Run at both forks; and a risky run with one knockdown or sweep must be slower than a clean safe run for Jumper. Under C's estimate (+11-17 s for every type) the low path is dominated; B's fork 2 fails the Run line by 2.9 s. Measure before trusting any of these estimates.",
  "Coins. Keep two lanes (R725: one lane queues the 12 pawns), 0.85 m gaps on the lane line, 0.5 m rises (0.55 m made bots fall back), and every required hop within king reach (1.15 m onto +0.5 m, 1.38 m level). A's single cluster with Ø2.8 single tops (S4-S6) and no rest is not acceptable as written.",
  "Checkpoints and beats. Build checkpoints with CourseBuilder.CoverFloor or CheckpointBox, each box centred on clear floor, because offline respawn is the first box's bottom centre (the banquet hall respawned pawns into its fountain). Keep scales, chests and the medallion away from box centres, and number checkpoints rising per branch. Set each beat's min.y near its floor: RoundPrewarm puts the camera at min.y + 2.5, and R725's y −9 put it in the pit. Every checkpoint spot and the climb face must lie inside a beat. Bots read RoyalVaultBuilder.Beats() and the Rules tiers, which ends the 0/4/8/12 hard-coding at Builder.cs:39, Validation.cs:83 and BotTest.cs:184.",
  "Kill volumes. One pit box at y −8..−4 over the whole footprint up to the arch, plus the −42..−40 catch-all. No mesh relies on FallDistanceRespawn: it is attached nowhere. Deep-vault props are colliderless and below y −8, so E7's edge rays hit only the kill volume.",
  "Docs. The vault's Course Prefab Test key is 9, not 7 (HANDOFF:342, the vault doc lines 3 and 13, SECTIONS:90, README:46, DECISIONS:117, spec v2 line 3, memory royal-vault-map.md) and not 8 (rework notes line 27). The protocol is v62. The vault stays a draft: no protocol bump."
 ],
 "open_questions": [
  "Where does fork 2 split? At J1 as drawn (A and C), which puts the dial hammers on the near way only and splits for about 70-90 m? Or at the foot of the vault block after the hammers (B), where everyone meets the dials and the split is shorter, as R805's 'don't split players for long' asks?",
  "What playtime is wanted? Keep the bot targets of leader 70-90 s and median 105-140 s (v0.1: about 80 / 120 s for people) and add failure or length? Or accept a shorter vault (C: about 55-62 s leader for people) because a full round already runs long? C's claim of over 13 minutes against 8-10 was not verified.",
  "How high should the vault rise? The art's shallow rise (exit y 5-8 m) or v0.1's +10-12 m? Any change edits the exit line in both prefabs; keeping (0, 12, 196) avoids that.",
  "The crown press: a round railed disc with a radial shock wave as drawn (new code, about 150-200 lines), or R725's band press drawn as a crown box on chains over the medallion (proven, cheaper)?",
  "The tilted leaves: as drawn (hinged at the walkway edge, tipping riders onto a backward belt, so a mistake costs time) or R725's plates (tipping riders into the pit, back to a checkpoint just before)?",
  "The gold bars and door slabs: static on brackets and parked as drawn (no threat), or moving (lifting or sliding bars; doors that swing shut, or R725 sliding bulkheads drawn as doors)?",
  "There is no time-lock door in the art. Accept that players arrive spread out at the arch, or keep a regroup gate as a fallback?",
  "Climbing: confirm that only the one handhold face is exempt from 'nothing in the vault is climbable'. Is B's second short climb (the 2.5 m crown chest) wanted too?"
 ]
}
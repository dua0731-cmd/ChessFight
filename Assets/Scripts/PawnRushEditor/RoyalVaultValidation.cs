using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using N = ChessFight.PawnRush.RoyalVaultBuilder.Names;
using Object = UnityEngine.Object;
using R = ChessFight.Network.RoyalVaultRules;
using RollingSchedule = ChessFight.Network.RollingSchedule;
using SeededSchedule = ChessFight.Network.SeededSchedule;

namespace ChessFight.PawnRush.Editor
{
    // R928: the royal vault's own checks (왕실 금고실), rewritten for spec v6 (Docs/PawnRush/PAWN_RUSH_ROYAL_VAULT_SPEC_v6.md):
    // one way through and no forks - the coin stacks under three gem pendulums, the bridge of three turning coins under the
    // dial hammers, the climb face, the roof gauntlet of drawers and wind jets from both sides, the drop, the great scales (the
    // vault's one state-driven part), the coin chute ramp, the round door and the chess trap board - on R725's framework.
    // R929: the bridge's gold coins on their stop-and-go slots (BridgeCoinAngle, cut at the slots' edges, an 8-fold look, a
    // lamp each), the faster hammers, the climb face as ClimbRows x ClimbFiles drawers punching at random, and the tiers after
    // it 1.6 m higher (Roof 9.6, Terrace 7.6, Finale 9.6).
    // R958: the coin field's six guards (RoyalVaultRules.Guards; VaultGuards, the vault's second state-driven part, an
    // ISectionNetPart of GuardNetBytes a guard) - their ledges, figures, aims, cues, sight lines and net state (E8), counted
    // (E4, E11, E15, E16), and in Play their sweep, their round on probe characters and who they watch (P8, P17-P19).
    // Every timing and layout number comes from RoyalVaultRules or from the built geometry; the tolerances and the probes'
    // margins are this file's own, written where they are used. Parts are found by RoyalVaultBuilder.Names and, in Play,
    // given their index by where they stand, so a part driven by another index's rule shows. Not a play test, and nothing
    // goes online.
    //
    // Edit (ChessFight > Pawn Rush > Validate > Royal Vault (Edit), RunEditBatch): both prefabs' stored values, then the section
    // prefab built by RoyalVaultBuilder in a scratch scene at (0, 0, 20000) without waking it (Awake does not run in Edit mode,
    // so every part stands in its rest pose: the pistons at their rows' rest tops, the gems hanging, the bridge's coins
    // unturned, the hammers hanging, the face and roof drawers in, the scales' pans level, the round door shut, the tiles flat;
    // E5, E7, E8 and E16 put parts in another pose for one check and back), and
    //   E1  both prefabs' id, display name, kind, entry, exit and exit yaw equal RoyalVaultSection's and the Rules' (PITFALLS #68)
    //   E2  every model renderer wears the one grey-box material, every cue only the cue materials, signs are ink; the roofs
    //       (the hall's, the mint hall's, the board's, the runout's) cast no shadow; each hammer head drawn as its box
    //   E3  NoClimbSurface on every solid's own object but the climb face's "Climb ..." parts, which have none on or above them
    //   E4  every walkable top is solid CourseFloor (the coin stacks and the piston rows' tops, the ramp's walking slope); every
    //       moving floor - a piston row, a bridge coin, a scale pan, a tile - carries its one CourseFloor deck; the climb face
    //       and its drawers, the cabinets, the roof drawers, the wind walls, the gems, the hammer heads, the scales' post, the
    //       vault block, the round door and (R958) the guards' ledges are not floor; the scales carry no solid but their four
    //       decks
    //   E5  floor along the one way's walking lines across every beat: steps under 0.31 m, seams under 0.1 m, the meant gaps
    //       as wide as the Rules have them - the coin lanes on and off their lines and along the openings' edges, the bridge's
    //       edge gaps and seams on and off its middle line, the scales' hops on each column and across each row with the pans
    //       level and posed at their four diagonal extremes - every lip as the Rules have it, every gap within the 1.5 m gap
    //       rule and its reach (the king's onto a coin step, BridgeHopMax, ScaleHopMax); the five climb files to the face and
    //       from its top to the walk; the walk; off the walk's north edge the terrace Roof - Terrace down; the doorway's sill
    //       flat at Finale DoorSillHalf either side of the middle
    //   E6  rails RailTall high on every floor's edge over the pit but its listed openings (the builders' edge tables: the
    //       take-offs, the coin landings, the bridge's crossing, the launch lips, the ramp's mouth; the ramp's sides along its
    //       slope); on the roof walk by cell from RoofEdgeAt - every joint railed both sides, a cell's device side closed by its
    //       own cabinet or wind wall, its other side open; every rail wears one NoClimb ridge cap turned 45° on its top's middle
    //       line (v5 S-F2)
    //   E7  a kill volume under 1 m off every floor's edge over the pit, every stack's, every bridge coin's and every scale
    //       pan's (level and at its extremes) and the walk's open sides, nothing solid on the way down - or a lower floor that
    //       is walked on, reached on the feet (LandingImpact under LandingKnockdown: the terrace under the walk's end; R929: off
    //       the apron's south edge, the climb's top, the climb landing Roof - Gallery down, a knockdown's fall as the Rules have
    //       a punch off the face's top rows); the chasm round the pans, the mint hall's pits beside the ramp, the board with every
    //       tile open (its own volume); the kill volumes where the Rules have them; nothing solid in the pit but the walls and
    //       the posts; the deep vault's pictures under DressingTop, without colliders
    //   E8  the machines as built against the Rules: a pawn swept, blown or walking off a roof cell's open edge falls into the
    //       pit's kill volume; each gem's stone filling the Rules' box, its shell GemShellBeyond past it, its judging plate;
    //       the bridge's coins and the hammers over their seams (R929: each coin's mover on its own coin's BridgeCoinAngle and
    //       BridgeCoinCut, its look and deck repeating every 45°, its counts multiples of 8, so a slot's cut shows nothing); R929
    //       the climb face's 35 drawers, each on its cell, moved by its own cell's ClimbCellOut, its punch its own; the gauntlet's cabinets, drawers (in: the face on the walk's
    //       edge; out: on the open edge, never past it, over the whole walk) and wind walls and boxes; the scales level, their
    //       post, their net state through WriteNet / ReadNet and back; R958 the guards (E8Guards): configured on Content with
    //       their six aims, each ledge the Rules' box against its wall and touching nothing else, each figure on its feet and its
    //       aim on its shoulder looking across the hall, its musket out to the Rules' muzzle, pictures only, its cues; every
    //       point over its rows' tops a pawn's chest high its own and in its sight; their state through WriteNet / ReadNet
    //   E9  CP0..CP7 on RoyalVaultRules.Checkpoint*, numbered up along the way, each in its beat, their triggers over the floor
    //       they stand on or the Rules' box, each box centred on clear floor, every spot on its checkpoint's floor; the map
    //       test's Start
    //   E10 the built beats the Rules' 13, every floor sample of E5 inside a beat and every beat sampled, every checkpoint and
    //       spot and the whole climb face inside a beat; the progress path the Rules' 27-point route, each leg named by its
    //       beat, and every stretch of it with no floor under it (SectionValidator's rays) under 1.5 m or inside the one
    //       IntendedGap, the scales' spine (RouteChasmLeg), which reaches no further
    //   E11 the machines spec v6 has, counted by kind (and the floors and the rails of the builders' tables); every moving part
    //       on the clock an Obstacle (VaultMover, Spinner); the ramp's RollingSpawner the only ISectionPart, in the section's
    //       frame with its hole glows; the great scales and (R958) the guards the ISectionNetParts, 4 + 24 bytes, within what the
    //       course state carries (PawnRushNetState.MaxPartBytes)
    //   E12 no FinishZone
    //   E13 the corridor joins: every solid between the entry and the exit, nothing in either corridor's way, the floors level
    //       0.6 m in (Ground at the entry, ExitY at the exit)
    //   E14 every renderer and solid named "RV ", "Climb ", "Cue " or "Label ", every trigger a checkpoint, kill volume, knock,
    //       knock's judging or let-through zone, face drawer's punch or wind jet's box; no "RV placeholder" left
    //   E15 the cues where spec v6 and the builders put them (the list at E15CuePlaces)
    //   E16 face rays (RoyalClockTowerValidation's): the climb face can be held on every cell's drawer front (R929: ClimbRows x
    //       ClimbFiles), with no gap across or up it; its cheeks, the vault block's faces (off the seam at Roof - 1 between the
    //       block and the slab on it), the stacks', the turning coins', the pans' and the post's sides, the hammer
    //       heads and posts, the gems, the cabinets, a roof drawer out, the wind walls, a face drawer's body out, the rails,
    //       the walls, the round door and its doorway, and (R958) the guards' ledges cannot be
    // plus the section checks every section gets (SectionValidator.Run: the route's meant gaps lent IntendedGaps where the
    // builder has none - E10 fails for each), and no error logged while building (E0).
    //
    // Play (Validate > Royal Vault (Play), RunPlayBatch): the vault alone, its entry put on (100, 5, 200) and configured as slot
    // 5 before it wakes, its rolls' schedule starting StartLead before the frozen clock (-vaultRoundSeed N: a whole round
    // instead, which must have drawn the vault), at 120 Hz. After a second the shared clock is frozen at chosen times
    // (ObstacleClock.Use) and every part is read once it has stood there for three physics steps and two frames (PITFALLS #94):
    //   P1  every mover's pose equals RoyalVaultRules, each against its own index: the hammers (HammerAngle, HammerHeadZ), the
    //       face drawers (R929: every cell's front at ClimbCellFrontZ), the roof drawers (DrawerFaceX, from both sides), the
    //       pistons (TowerTop of row and lane), the gems (GemAngle about z, GemX, GemY), the bridge's coins (BridgeCoinAngle
    //       about +y; R929: also either side of and at their slots' edges, where the pose before is a multiple of 45° and the
    //       one after 0, and each mover cuts exactly where BridgeCoinCut does), the scales' pans (ScalePanTop of the scales' own state, within ScaleRiseMax of level; the yoke with
    //       them), the vault door's leaf and its shove (R1003: DoorAngle about the hinge's axis), the tiles (BoardTileOpen about their
    //       hinges); the rolls where their RollingSchedule (the section's seed and the spawner's salt) has them
    //   P2  every moving part's one hit source with the Rules' numbers (PITFALLS #95) and none on the moving floors (the
    //       pistons, the bridge's coins, the pans) or the vault door's plate and plug, the roll spawner set up as the Rules, every span
    //       on its device's line as wide as its sweep; R929: every face drawer's punch its own cell's (file and row)
    //   P3  the hammers in the same phase; at the bottom each head sweeps the seam's crossing HammerAxleAbove - HammerOuter
    //       over the coins, moving -z; at HammerBodyHalfAngle its lowest corner is HammerBodyTop over them at its zone's edge
    //   P4  the bridge's coins turned: their edge gaps and seams on and off the middle line as the Rules have them at every
    //       pose read (the turning decks stay round on their axes)
    //   P5  each gem crossing a lane's line: its stone's middle GemOverTop over the higher row's top, the stone inside the gap
    //       between the rows
    //   P6  the wind jets blowing exactly while WindBlowing, along WindDirection, their streaks shown only then
    //   P7  probe bodies in a blowing cell are carried off its open edge into the pit's kill volume; in an idle cell they stay
    //   P8  every cue shows its rule's state (by kind; R929: every face drawer's lamp ClimbCellCue, every file lamp the pawn's
    //       ClimbFileCue, every bridge coin's lamp BridgeCoinCue; R958 every guard's lamp GuardCue of its guard's state and its
    //       "!" GuardSpotting, and VaultGuards' laser, flash and tracer hidden while the guards watch), the countdowns their
    //       words, the roll holes glow through their warnings, the static cues stay lit in gold
    //   P9  no error logged in Play
    //   P10 SectionValidator with the parts awake, at a frozen time that keeps every span's line clear (the hammer heads off
    //       their spans' lines, every roof drawer short of the walk's middle line, no roll on the rolls' span) with the round
    //       door shut (R1003: its span a still root on the doorway's middle), every board tile shut (the route crosses file e's tiles)
    //       and, R929, the climb face's bottom row in (its span probes those fronts)
    //   P11 probe climbers on each file of the climb face, R929: on its bottom, middle and top rows (ClimbTrialRows), are punched
    //       off by their own cell's drawer during its out stroke (ClimbCellPunching) with ClimbPunchPush toward -z and
    //       ClimbPunchLift up, no knockdown, once, at a punch no other drawer their bodies touch shares, and land on the climb
    //       landing as the Rules' LandingImpact of their drop has it (on their feet off the low rows; off the top rows perhaps
    //       a knockdown's fall, as the Rules say)
    //   P12 the great scales held with test riders (VaultScales.Hold): their state where ScaleStep takes it, settled on its
    //       target, the riders counted, every pan at ScalePanTop of the state and within ScaleRiseMax of level
    //   P13 the scales' live state through WriteNet / ReadNet and back, NetBytes (4) each way
    //   P14 the vault door (R1003: a leaf on a hinge): shut, the leaf fills the opening over the floor; passable, a
    //       DoorPassWidth way DoorPassHeight over the sill is clear; swinging, it turns about the hinge's axis as fast as
    //       DoorAngle has it and its shove covers it; probes in its closing sweep are shoved along the sweep, never knocked
    //       down, pinned nor flung, and end clear of the shut leaf
    //   P15 the roof drawers at full stroke: each face on the walk's far, open edge and never past it, its box over the walk's
    //       whole width; never past that edge at any sample
    //   P16 the board: never more tiles away than the pattern opens, every point within 2 m of a shut tile or a fixed rank at
    //       every sample; a probe on a tile as it opens and one falling through a closing tile's hole reach the board's own
    //       kill volume, never batted out
    //   P17 R958: the guards with nobody in their bands, the clock held: every one watching, its gun on its sweep (GuardGaze)
    //       and its muzzle where GuardMuzzle has it, its lamp dark, no "!", no laser, flash or tracer
    //   P18 R958: the guards' round - probes met on the middle line (in nobody's band) and moved into their lanes onto rows 2,
    //       3 and 6, one for every guard: each guard tracks its own at once, locks GuardSpotSeconds + GuardAimSeconds later,
    //       fires GuardLockSeconds after the lock, hits it once (Struck) within GuardWarning + 0.6 s with GuardPush along the
    //       shot, GuardLift up and a GuardKnockdown knockdown, its shot flying on to the first solid, and watches again
    //       GuardReloadSeconds on; its lamp, "!", laser, flash and tracer show its state every frame and every look of the round
    //       is seen; the live state through WriteNet / ReadNet and back
    //   P19 R958: who the guards watch - probes first met on rows 1, 4 and 5 (a pawn back at a checkpoint) are out of sight
    //       GuardGraceSeconds, then tracked at once and shot; nobody goes for one on row 7 or the forecourt, and the west rows
    //       5-6 guard never for the one on the east lane of its rows
    // with pictures of the vault from above and of each beat beside the report (-vaultNoCapture: none). The probe bodies of
    // P7, P11, P14, P16, P18 and P19 are stand-ins (a capsule each), not ragdolls, and P12's riders are the scales' test hook:
    // whether a pawn climbs, is blown off, rides, is pinned or dodges a guard's shot is the bots' to measure
    // (RoyalVaultBotTest) and a person's to see.
    //
    // Report Logs/RoyalVaultValidation/vault.txt (the last run; vault_edit.txt and vault_play.txt keep each mode's last).
    // Exit 0 only when every check passed. Batch, on the copy (Tools/Run-RoyalVault.ps1 -What ValidateEdit | Validate),
    // without -quit (both exit by themselves):
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RoyalVaultValidation.RunEditBatch -logFile <file>
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RoyalVaultValidation.RunPlayBatch
    //         [-vaultRoundSeed 12] [-vaultNoCapture] -logFile <file>
    [InitializeOnLoad]
    public static class RoyalVaultValidation
    {
        const string ActiveKey = "ChessFight.R725.Vault.ValidatePlay";
        const string ExitKey = "ChessFight.R725.Vault.ValidateExit";
        const string CodeKey = "ChessFight.R725.Vault.ValidateCode";
        const string Folder = "Logs/RoyalVaultValidation";
        const string Report = "vault.txt";
        public const string SectionPrefab = "Assets/Prefabs/PawnRushSections/Late_3-3_RoyalVault.prefab";
        public const string MapPrefab = "Assets/Prefabs/PawnRushMaps/RoyalVault.prefab";
        const string SetPath = "Assets/Settings/PawnRushSections.asset";
        const string ClimbPrefix = "Climb ";
        const float RuntimeLimit = 900f, Settle = 1f;
        // R725's walking limits: the most the floor may change between samples 0.25 m apart (a 0.25 m step and a little), and a
        // seam between two floors that is no gap to jump.
        const float MaxStep = .31f, Seam = .1f;
        // The project's movement rules (spec v3 0, kept by v6): the steepest walking slope, degrees; the widest gap a way may
        // ask a pawn to jump is SectionValidator's (Course01Validator.MaxRequiredGap).
        const double WalkingSlope = 19.5;
        static double MaxGap => Course01Validator.MaxRequiredGap;
        // R928: the reach the scales' walking lines carry (their gaps are a jump and a dive's, not the 1.5 m rule's).
        const string DiveName = "every scale gap within a sprint's jump and dive onto the worst step (ScaleDiveReach)";
        // Where the Play check puts the vault's entry (spec v2 5.4), and the frozen clock's first time (the Core tests' large
        // clock, so the movers are read at the scale a match's shared clock runs at).
        static readonly Vector3 PlayEntry = new Vector3(100f, 5f, 200f);
        const double T0 = 1762000003.25;
        // R927: the section's start clock in Play, StartLead before T0. A RollingSpawner writes every roll from the section's
        // start up to the clock (RollingSchedule.Advance): a start at scene time (about 1 s) and a frozen clock at T0 would have
        // it write some 900 million rolls in one physics step. StartLead also puts rolls on the ramp by T0.
        const double StartLead = 30;
        // R928: P1, P6, P8 and P16 read 70 times 0.23 s apart: 16 s, more than the round door's period, three of a hammer's
        // turns (R929), two of the roof drawers' and the gems' cycles, three of the wind's, five board patterns and both of the
        // scales' sways, most of a climb cell's slot (each of the 35 punches once in it, at a random time) and two or three
        // of each bridge coin's slots; the step falls on both halves of the cues' 4 Hz blink. Nudge: half the gap of a finite
        // difference.
        const int Samples = 70;
        const double SampleStep = .23, Nudge = .02;

        static readonly List<string> failures = new List<string>();
        static readonly List<string> errors = new List<string>();
        static readonly Dictionary<string, Tally> tallies = new Dictionary<string, Tally>();
        static readonly List<string> tallyOrder = new List<string>();
        static readonly Queue<Action> pictures = new Queue<Action>();
        static PawnRushSection section;
        static Transform frame, content;
        static Camera captureCamera;
        static int phase, roundSeed;
        static double beganAt, phaseAt, playRequestedAt, editorIdleAt;
        static bool stopping;

        static RoyalVaultValidation()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += CompleteExit;
        }

        // ================================================================== tallies and the report

        // A check sampled many times: how many samples, how many broke it, the worst (or the first broken) one.
        sealed class Tally
        {
            public bool Flag, AtLeast;
            public int Samples, Bad;
            public double Limit, Worst = double.NaN;
            public string Unit = "", WorstAt = "", FirstBad = "";
        }

        static Tally Get(string name, double limit, string unit, bool flag, bool atLeast)
        {
            if (!tallies.TryGetValue(name, out var tally))
            {
                tallies[name] = tally = new Tally { Limit = limit, Unit = unit, Flag = flag, AtLeast = atLeast };
                tallyOrder.Add(name);
            }
            return tally;
        }

        // One sample of a measured check: it passes while `value` is at most `limit` (or at least it, `atLeast`).
        static void Measure(string name, double value, double limit, string at, string unit = " m", bool atLeast = false)
        {
            var tally = Get(name, limit, unit, false, atLeast);
            tally.Samples++;
            if (double.IsNaN(value)) value = atLeast ? double.NegativeInfinity : double.PositiveInfinity;
            if (double.IsNaN(tally.Worst) || (atLeast ? value < tally.Worst : value > tally.Worst))
            {
                tally.Worst = value;
                tally.WorstAt = at;
            }
            if (atLeast ? value >= limit : value <= limit) return;
            if (tally.Bad == 0) tally.FirstBad = F(value) + unit + " at " + at;
            tally.Bad++;
        }

        // One sample of a yes-or-no check.
        static void Expect(string name, bool ok, string at)
        {
            var tally = Get(name, 0, "", true, false);
            tally.Samples++;
            if (ok) return;
            if (tally.Bad == 0) tally.FirstBad = at;
            tally.Bad++;
        }

        static void Check(bool ok, string failure)
        {
            if (ok) return;
            failures.Add(failure);
            Log("FAIL: " + failure);
        }

        // Every tally into the report, a failure for each one broken.
        static void Flush()
        {
            foreach (var name in tallyOrder)
            {
                var t = tallies[name];
                string line = (t.Bad == 0 ? "PASS  " : "FAIL  ") + name + ": " + t.Samples + " sample" + (t.Samples == 1 ? "" : "s");
                if (!t.Flag)
                    line += ", " + (t.AtLeast ? "least " : "worst ") + F(t.Worst) + t.Unit + " (limit " + F(t.Limit) + t.Unit + ") at " + t.WorstAt;
                if (t.Bad > 0) line += "; " + t.Bad + " bad, the first " + t.FirstBad;
                Log(line);
                if (t.Bad > 0) failures.Add(name + ": " + t.Bad + " of " + t.Samples + ", the first " + t.FirstBad);
            }
            tallies.Clear();
            tallyOrder.Clear();
        }

        static void Header(string mode, string what)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R958 royal vault, " + mode + " checks (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "): " + what + "\n");
        }

        static void Log(string value)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), value + "\n");
            if (value.Length > 0) Debug.Log("[RoyalVault] " + value);
        }

        // The tallies, the result and every failure; the report is also kept as vault_<mode>.txt. The number of failures.
        static int End(string mode)
        {
            Flush();
            Log("");
            Log("Royal vault " + mode + " result: " + (failures.Count == 0 ? "PASS" : "FAIL (" + failures.Count + ")"));
            foreach (var f in failures) Log("  " + f);
            try { File.Copy(Path.Combine(Folder, Report), Path.Combine(Folder, "vault_" + mode.ToLowerInvariant() + ".txt"), true); }
            catch (IOException) { }
            return failures.Count;
        }

        static void OnLog(string condition, string stack, LogType type)
        {
            // The render pipeline's editor package about its own ray-tracing shader on the first capture in batch mode (R516,
            // MiniGamePrefabValidation): not the game's.
            if (condition != null && condition.StartsWith("Host type is not matching any asset type") && condition.Contains(".urtshader")) return;
            // The Editor opening its own search index as it starts, nothing of the game in the stack (R1194; as KnightStablesValidation does).
            if (type == LogType.Exception && stack != null && stack.Contains("UnityEditor.Search.SearchDatabase")) return;
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception)
                errors.Add(condition + "\n" + stack);
        }

        // ================================================================== the section frame

        static Vector3 L(Vector3 world) => frame.InverseTransformPoint(world);
        static Vector3 W(Vector3 local) => frame.TransformPoint(local);
        static Vector3 LDir(Vector3 world) => frame.InverseTransformDirection(world);
        static Quaternion LRot(Quaternion world) => Quaternion.Inverse(frame.rotation) * world;
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        static Vector3 P(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);

        static string F(double v) => double.IsInfinity(v) ? (v > 0 ? "inf" : "-inf") : v.ToString("0.###", CultureInfo.InvariantCulture);
        static string V(Vector3 v) => "(" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + ")";
        static string Clock(double t) => "clock T0 + " + (t - T0).ToString("0.00", CultureInfo.InvariantCulture) + " s";
        static string Name(Transform t) => t.parent != null && t.parent != content && t.parent != frame ? t.parent.name + "/" + t.name : t.name;
        static bool Same(float a, double b) => Math.Abs(a - b) < 1e-4;

        // A collider's box in the section frame: a box collider's own corners, anything else its world bounds' corners.
        static Bounds SectionBox(Collider c)
        {
            var corners = c is BoxCollider box ? Corners(box) : new Vector3[8];
            if (!(c is BoxCollider))
            {
                var b = c.bounds;
                for (int i = 0; i < 8; i++)
                    corners[i] = L(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z));
            }
            var result = new Bounds(corners[0], Vector3.zero);
            for (int i = 1; i < 8; i++) result.Encapsulate(corners[i]);
            return result;
        }

        // A box collider's eight corners in the section frame; the top face's are those with (i & 2) != 0.
        static Vector3[] Corners(BoxCollider box)
        {
            var h = box.size * .5f;
            var corners = new Vector3[8];
            for (int i = 0; i < 8; i++)
                corners[i] = L(box.transform.TransformPoint(box.center + new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z)));
            return corners;
        }

        static Vector3 Centre(Collider c) => c is BoxCollider box ? box.transform.TransformPoint(box.center) : c.bounds.center;

        // A moving part's collider, which the floor rays look past: an Obstacle's or an ObstacleSpan's child without CourseFloor
        // (Course01Validator.IsObstacle's rule, with the vault's movers; the moving floors' decks count as floor).
        static bool Moving(Collider c) =>
            c.GetComponent<CourseFloor>() == null && (c.GetComponentInParent<Obstacle>() != null || c.GetComponentInParent<ObstacleSpan>() != null);

        // The first solid under a section-frame point, `depth` down, that is not a moving part's.
        static bool Down(Vector3 local, float depth, out RaycastHit hit)
        {
            var hits = Physics.RaycastAll(W(local), -frame.up, depth, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (Moving(h.collider)) continue;
                hit = h;
                return true;
            }
            hit = default;
            return false;
        }

        // The top of the floor under a point expected near `local.y` (section frame), or NaN.
        static float FloorAt(Vector3 local) =>
            Down(new Vector3(local.x, local.y + 1.6f, local.z), 3.2f, out var hit) ? L(hit.point).y : float.NaN;

        static List<string> Solids(Vector3 centre, Vector3 half)
        {
            var found = new List<string>();
            foreach (var c in Physics.OverlapBox(W(centre), half, frame.rotation, ~0, QueryTriggerInteraction.Ignore))
                found.Add(Name(c.transform));
            return found;
        }

        static bool Overlaps(Vector3 centre, Vector3 half, Collider target)
        {
            foreach (var c in Physics.OverlapBox(W(centre), half, frame.rotation, ~0, QueryTriggerInteraction.Ignore))
                if (c == target) return true;
            return false;
        }

        static List<Transform> Named(string name) =>
            content.GetComponentsInChildren<Transform>(true).Where(t => t.name == name).ToList();

        static Collider NamedCollider(string name) =>
            Named(name).Select(t => t.GetComponent<Collider>()).FirstOrDefault(c => c != null && !c.isTrigger);

        // The collider called `name` under `root`, else (noted) the largest one of the same kind (trigger or solid).
        static Collider Part(Transform root, string name, bool trigger = false)
        {
            Collider best = null;
            float size = -1f;
            foreach (var c in root.GetComponentsInChildren<Collider>(true))
            {
                if (c.isTrigger != trigger) continue;
                if (c.name == name) return c;
                var b = c.bounds.size;
                if (b.x * b.y * b.z > size) { size = b.x * b.y * b.z; best = c; }
            }
            if (best != null) Log("note: " + Name(root) + " has no " + name + "; read " + Name(best.transform) + " instead");
            return best;
        }

        static bool IsCue(Transform t)
        {
            for (; t != null && t != content && t != frame; t = t.parent)
                if (t.name.StartsWith("Cue ")) return true;
            return false;
        }

        // NoClimbSurface or GrabOnlySurface on it or above it (SectionValidator's walk): a face no hand may climb.
        static bool Unclimbable(Transform t)
        {
            for (; t != null; t = t.parent)
                if (t.GetComponent<NoClimbSurface>() != null || t.GetComponent<GrabOnlySurface>() != null) return true;
            return false;
        }

        // What the climber itself refuses (RagdollPawn.ClimbableHit): NoClimbSurface or GrabOnlySurface marks the colliders on
        // its own object only.
        static bool Refused(Collider c) => c.GetComponent<NoClimbSurface>() != null || c.GetComponent<GrabOnlySurface>() != null;

        static bool Shown(Renderer r) => r.enabled && r.gameObject.activeInHierarchy;
        static string MaterialName(Renderer r) => r.sharedMaterial != null ? r.sharedMaterial.name : "none";
        static bool Near(Color a, Color b) => Mathf.Abs(a.r - b.r) < .02f && Mathf.Abs(a.g - b.g) < .02f && Mathf.Abs(a.b - b.b) < .02f;
        static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

        static int Nearest(double[] values, float at)
        {
            int best = 0;
            for (int i = 1; i < values.Length; i++)
                if (Math.Abs(values[i] - at) < Math.Abs(values[best] - at)) best = i;
            return best;
        }

        // The first frozen time at or after T0 that lies `into` seconds into a cycle of `period` (RoyalVaultRules.Wrap's cycles).
        static double Next(double into, double period) => T0 + R.Wrap(into - T0, period);

        // R928: how far inside its round a round collider may lie, diameter d: MapLook's RoundSides sides (CourseBuilder's
        // stacks, the TrueRound piston tops and bridge coins, the scales' pans), or a YardKit cylinder's own primitive's
        // PrimitiveSides (the scales' post).
        const int RoundSides = 96, PrimitiveSides = 20;

        static double Sagitta(double diameter, int sides = RoundSides) => diameter / 2 * (1 - Math.Cos(Math.PI / sides));

        // How far two boxes' corners lie apart at most (each axis, both ends).
        static double BoxOff(Bounds a, Bounds b) =>
            Math.Max(Math.Max(Math.Max(Math.Abs(a.min.x - b.min.x), Math.Abs(a.max.x - b.max.x)), Math.Max(Math.Abs(a.min.y - b.min.y), Math.Abs(a.max.y - b.max.y))),
                     Math.Max(Math.Abs(a.min.z - b.min.z), Math.Abs(a.max.z - b.max.z)));

        // A mesh's box in a root's own frame, the mesh drawn or collided by the object `at` (its place, scale and turn taken in).
        static Bounds MeshBox(Transform root, Transform at, Mesh mesh)
        {
            var corners = mesh.vertices;
            var box = new Bounds(root.InverseTransformPoint(at.TransformPoint(corners[0])), Vector3.zero);
            foreach (var v in corners) box.Encapsulate(root.InverseTransformPoint(at.TransformPoint(v)));
            return box;
        }

        // R928 (v6 5): the great scales' root under Content, and pan (column, row)'s root under it, or null.
        static Transform ScalesRoot => content != null ? content.Find(N.Scales) : null;

        static Transform PanRoot(int column, int row)
        {
            var scales = ScalesRoot;
            return scales != null ? scales.Find(N.ScalePan(column, row)) : null;
        }

        static readonly int[] Columns = { R.ScaleWest, R.ScaleEast }, Rows = { R.ScaleSouth, R.ScaleNorth };

        // The poses E5 and E7 put the pans in: level, and the four diagonal extremes (roll and pitch at their stops: one pan
        // ScaleRiseMax up, its diagonal one as far down, the other two level).
        static readonly Vector2[] ScalePoses = { Vector2.zero, new Vector2(1f, 1f), new Vector2(1f, -1f), new Vector2(-1f, 1f), new Vector2(-1f, -1f) };

        static string PoseName(Vector2 pose) => pose == Vector2.zero ? "level" : "roll " + F(pose.x) + ", pitch " + F(pose.y);

        // How far each pan moves from level at a pose (ScalePanTop's), for PosedMany.
        static List<KeyValuePair<Transform, Vector3>> PanMoves(Vector2 pose)
        {
            var moves = new List<KeyValuePair<Transform, Vector3>>();
            foreach (int row in Rows)
                foreach (int column in Columns)
                    moves.Add(new KeyValuePair<Transform, Vector3>(PanRoot(column, row),
                        new Vector3(0f, R.ScalePanTop(column, row, pose.x, pose.y) - R.ScalePanTop(column, row, 0f, 0f), 0f)));
            return moves;
        }

        // Several parts each moved for one Edit-mode check and back (Awake never runs there, so nothing else moves them).
        static void PosedMany(List<KeyValuePair<Transform, Vector3>> moves, Action check)
        {
            var kept = moves.Select(m => m.Key != null ? m.Key.localPosition : Vector3.zero).ToArray();
            try
            {
                foreach (var m in moves)
                    if (m.Key != null) m.Key.localPosition += m.Value;
                Physics.SyncTransforms();
                check();
            }
            finally
            {
                for (int i = 0; i < moves.Count; i++)
                    if (moves[i].Key != null) moves[i].Key.localPosition = kept[i];
                Physics.SyncTransforms();
            }
        }

        // Whether `cue` rides `root` (a mover's root, wherever it stands: the cue is under it).
        static bool RidesOn(Transform cue, Transform root)
        {
            if (root == null) return false;
            for (var t = cue; t != null && t != content; t = t.parent)
                if (t == root) return true;
            return false;
        }

        // The places along the way of the gems' pivots, the bridge's coins and the wind jets' cells (a part's index by where it
        // stands).
        static double[] GemPivotZs => Enumerable.Range(0, R.GemCount).Select(R.GemPivotZ).ToArray();
        static double[] BridgeCoinZs => Enumerable.Range(0, R.BridgeCoinCount).Select(R.BridgeCoinZ).ToArray();
        static double[] WindMiddles => Enumerable.Range(0, R.WindPhase.Length).Select(i => (R.WindZ0(i) + R.WindZ1(i)) / 2).ToArray();

        // The roof drawer in cell c, and the wind jet in cell c (-1 when the cell has none).
        static int DrawerOfCell(int c) => Array.IndexOf(R.DrawerCell, c);

        static int JetOfCell(int c) => Array.IndexOf(R.WindCell, c);

        // ================================================================== Edit

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Vault (Edit)", false, 206)]
        public static void RunEditMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            int bad = RunEdit(false);
            EditorUtility.DisplayDialog("Royal Vault (Edit)", bad == 0 ? "왕실 금고실 Edit 검사 통과 (오류 0)"
                : "왕실 금고실 Edit 검사 실패 " + bad + "개 - " + Folder + "/" + Report + "를 보세요", "확인");
        }

        public static void RunEditBatch()
        {
            int bad;
            try { bad = RunEdit(true); }
            catch (Exception e)
            {
                Log("FAIL: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                bad = 1;
            }
            if (Application.isBatchMode) EditorApplication.Exit(bad == 0 ? 0 : 1);
        }

        static int RunEdit(bool batch)
        {
            failures.Clear(); errors.Clear(); tallies.Clear(); tallyOrder.Clear(); platforms.Clear();
            Header("Edit", "both prefabs' stored values; the vault built by RoyalVaultBuilder in a scratch scene at (0, 0, 20000) without waking " +
                   "(every part in its rest pose), E1-E16 and the section checks (SectionValidator).\nNot a play test and not online.");
            E1Prefabs();
            var scratch = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, batch ? NewSceneMode.Single : NewSceneMode.Additive);
            Application.logMessageReceived += OnLog;
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SectionPrefab);
                if (prefab == null) { Check(false, "no section prefab at " + SectionPrefab); return End("Edit"); }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scratch);
                go.transform.position = new Vector3(0f, 0f, 20000f);
                var vault = go.GetComponent<RoyalVaultSection>();
                section = go.GetComponent<PawnRushSection>();
                if (vault == null || section == null) { Check(false, SectionPrefab + " lacks RoyalVaultSection or PawnRushSection"); return End("Edit"); }
                RoyalVaultBuilder.Build(vault);
                frame = section.transform;
                content = frame.Find(RoyalVaultSection.ContentName);
                if (content == null) { Check(false, "RoyalVaultBuilder.Build left no " + RoyalVaultSection.ContentName); return End("Edit"); }
                Physics.SyncTransforms();
                Inventory();
                E1Built();
                E2Materials();
                E3NoClimb();
                E4Floors();
                E5Branches();
                E5Drop();
                E6Rails();
                E6Gauntlet();
                E6Caps();
                E7KillVolumes();
                E7Coverage();
                E8Sweeps();
                E8Gems();
                E8Bridge();
                E8Climb();
                E8Gauntlet();
                E8Scales();
                E8Guards();
                E9Checkpoints();
                E10Beats();
                E10RouteGaps();
                E11E12Parts();
                E13Corridor();
                E14Names();
                E15CuePlaces();
                E16Faces();
                Sections();
                Check(errors.Count == 0, "E0 " + errors.Count + " error(s) logged while building and checking, the first: " + (errors.Count > 0 ? errors[0].Split('\n')[0] : ""));
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                if (!batch) EditorSceneManager.CloseScene(scratch, true);
            }
            return End("Edit");
        }

        // What there is, counted (E11 judges the counts).
        static int Count<T>() where T : Component => content.GetComponentsInChildren<T>(true).Length;

        static void Inventory()
        {
            Log("Built: " + Count<Spinner>() + " spinners, " + Count<VaultMover>() + " movers, " + Count<VaultScales>() + " scales with " + Count<VaultScalePan>() + " pans, " +
                Count<VaultGuards>() + " guards' root(s), " +
                Count<VaultWindJet>() + " wind jets, " + Count<RollingSpawner>() + " roll spawner(s), " + Count<VaultCue>() + " cues, " + Count<YardImpact>() + " knocks, " +
                Count<VaultDrawerPunch>() + " punches, " + Count<ObstacleSpan>() + " spans, " + Count<IntendedGap>() + " meant gaps, " + Count<CourseCheckpoint>() + " checkpoints, " +
                Count<KillVolume>() + " kill volumes, " + Count<CourseFloor>() + " floors, " + Count<Collider>() + " colliders, " + Count<Renderer>() + " renderers");
        }

        // ------------------------------------------------------------------ E1 the prefabs

        static void E1Prefabs()
        {
            foreach (var path in new[] { SectionPrefab, MapPrefab })
            {
                // Unity keeps a prefab's imported values until it is imported again (CarriageYardBotTest, R661).
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null) { Check(false, "E1 no prefab at " + path); continue; }
                var s = asset.GetComponent<PawnRushSection>();
                var vault = asset.GetComponent<RoyalVaultSection>();
                Check(vault != null, "E1 " + path + ": no RoyalVaultSection");
                if (s == null) { Check(false, "E1 " + path + ": no PawnRushSection"); continue; }
                var stored = new SerializedObject(s);
                var yawProperty = stored.FindProperty("exitYaw");
                float yaw = yawProperty != null ? yawProperty.floatValue : float.NaN;
                Vector3 entry = s.EntryLocal.position, exit = s.ExitLocal.position;
                Check(s.Id == RoyalVaultSection.Id, "E1 " + path + ": id " + s.Id + ", not " + RoyalVaultSection.Id);
                Check(s.DisplayName == RoyalVaultSection.DisplayName, "E1 " + path + ": display name " + s.DisplayName + ", not " + RoyalVaultSection.DisplayName);
                Check(s.Kind == PawnRushSection.SlotKind.Obstacle, "E1 " + path + ": kind " + s.Kind + ", not Obstacle");
                Check((entry - RoyalVaultSection.Entry).sqrMagnitude < 1e-8f, "E1 " + path + ": entry " + V(entry) + ", not " + V(RoyalVaultSection.Entry));
                Check((exit - RoyalVaultSection.Exit).sqrMagnitude < 1e-8f, "E1 " + path + ": exit " + V(exit) + ", not " + V(RoyalVaultSection.Exit));
                Check(Mathf.Abs(yaw) < 1e-4f, "E1 " + path + ": exit yaw " + F(yaw) + ", not 0");
                if (vault != null)
                {
                    var build = new SerializedObject(vault).FindProperty("buildIfEmpty");
                    Check(build != null && build.boolValue, "E1 " + path + ": RoyalVaultSection does not build itself when empty (buildIfEmpty)");
                    Check(!vault.HasContent, "E1 " + path + ": baked Content in a root-only prefab (it would go stale)");
                }
                Log("E1 " + path + ": " + s.Id + " \"" + s.DisplayName + "\", " + s.Kind + ", entry " + V(entry) + ", exit " + V(exit) + ", exit yaw " + F(yaw));
            }
        }

        static void E1Built()
        {
            float yaw = Mathf.DeltaAngle(section.ExitLocal.rotation.eulerAngles.y, 0f);
            Check(section.Id == RoyalVaultSection.Id && section.DisplayName == RoyalVaultSection.DisplayName && section.Kind == PawnRushSection.SlotKind.Obstacle &&
                  (section.EntryLocal.position - RoyalVaultSection.Entry).sqrMagnitude < 1e-8f && (section.ExitLocal.position - RoyalVaultSection.Exit).sqrMagnitude < 1e-8f &&
                  Mathf.Abs(yaw) < 1e-3f,
                  "E1 the builder's Describe gives " + section.Id + ", " + section.Kind + ", entry " + V(section.EntryLocal.position) + ", exit " + V(section.ExitLocal.position) +
                  ", not the prefab's values");
            Check((RoyalVaultSection.Exit - P(R.ExitX, R.ExitY, R.ExitZ)).sqrMagnitude < 1e-8f, "E1 RoyalVaultSection.Exit " + V(RoyalVaultSection.Exit) + " is not the Rules' exit");
            // R927 (v5 4.10): R690's ending at Finale - the exit on the middle line at the runout's floor, its north end, past the
            // arch - and the runout's slab reaching it.
            Check(Math.Abs(R.ExitY - R.Finale) < 1e-9 && Math.Abs(R.ExitX) < 1e-9 && R.ExitZ > R.ArchZ1, "E1 the Rules' exit " + V(P(R.ExitX, R.ExitY, R.ExitZ)) +
                  " is not on the middle line at Finale past the arch (z " + F(R.ArchZ1) + ")");
            var runout = NamedCollider(N.Runout);
            Check(runout != null && Math.Abs(SectionBox(runout).max.z - R.ExitZ) < .02 && Math.Abs(SectionBox(runout).max.y - R.ExitY) < .02,
                  "E1 the runout's slab does not end at the exit's z " + F(R.ExitZ) + " on ExitY " + F(R.ExitY) + (runout == null ? " (no " + N.Runout + ")" : ": " +
                  V(SectionBox(runout).min) + ".." + V(SectionBox(runout).max)));
        }

        // ------------------------------------------------------------------ E2 the grey box

        static void E2Materials()
        {
            string grey = RoyalVaultLook.Greybox.name;
            var cueMaterials = new[] { RoyalVaultLook.CueRed.name, RoyalVaultLook.CueGreen.name, RoyalVaultLook.CueGold.name, RoyalVaultLook.Ink.name };
            int models = 0, cueRenderers = 0;
            foreach (var r in content.GetComponentsInChildren<Renderer>(true))
            {
                if (r.GetComponent<TextMesh>() != null) continue;
                bool cue = IsCue(r.transform);
                if (cue) cueRenderers++;
                else models++;
                foreach (var m in r.sharedMaterials)
                {
                    string n = m != null ? m.name : "none";
                    if (cue) Expect("E2 cues wear only CueRed, CueGreen, CueGold or Ink", Array.IndexOf(cueMaterials, n) >= 0, Name(r.transform) + " wears " + n);
                    else Expect("E2 every model wears " + grey, n == grey, Name(r.transform) + " wears " + n);
                }
            }
            Check(RoyalVaultLook.Greybox.mainTexture == null, "E2 " + grey + " has a texture");
            var colours = new[] { (Color)RoyalVaultLook.InkColor, (Color)RoyalVaultLook.GreenColor, (Color)RoyalVaultLook.RedColor };
            foreach (var text in content.GetComponentsInChildren<TextMesh>(true))
            {
                if (text.name.StartsWith("Label ")) Expect("E2 signs in ink", Near(text.color, RoyalVaultLook.InkColor), Name(text.transform) + " in " + Hex(text.color));
                else if (IsCue(text.transform)) Expect("E2 cue words in ink, green or red", colours.Any(c => Near(text.color, c)), Name(text.transform) + " in " + Hex(text.color));
                else Expect("E2 every text a sign (\"Label ...\") or a cue", false, Name(text.transform));
            }
            foreach (string roof in Roofs)
            {
                var r = Named(roof).Select(t => t.GetComponent<Renderer>()).FirstOrDefault(x => x != null);
                Check(r != null && r.shadowCastingMode == ShadowCastingMode.Off, "E2 " + roof + (r == null ? " is missing" : " casts shadows"));
            }
            // R927 (v5 B-G5): each hammer's head drawn as the box it is - its collider and its picture one object - so the hammer
            // never hits where nothing is drawn.
            foreach (var t in Named(N.HammerHead))
            {
                var r = t.GetComponent<Renderer>();
                Expect("E2 every hammer head drawn as its box collider (B-G5)", r != null && t.GetComponent<BoxCollider>() != null && MaterialName(r) == grey,
                       Name(t) + (r == null ? " has no picture" : " wears " + MaterialName(r)));
            }
            Check(Named(N.HammerHead).Count == R.HammerAxleZ.Length, "E2 " + Named(N.HammerHead).Count + " hammer heads (" + R.HammerAxleZ.Length + " wanted)");
            Log("E2: " + models + " model renderers, " + cueRenderers + " cue renderers");
        }

        // ------------------------------------------------------------------ E3 one climbable face

        // Spec v3 D2: every solid is NoClimb on its own object (NoClimbSurface marks the colliders there only) but the climb
        // face's "Climb ..." parts - R929: a drawer front a cell, ClimbFiles x ClimbRows - which have none on them or above them.
        static void E3NoClimb()
        {
            int solids = 0, climb = 0;
            foreach (var c in content.GetComponentsInChildren<Collider>(true))
            {
                if (c.isTrigger) continue;
                solids++;
                if (c.name.StartsWith(ClimbPrefix))
                {
                    climb++;
                    Expect("E3 no NoClimbSurface or GrabOnlySurface on a \"Climb \" part or above it", !Unclimbable(c.transform), Name(c.transform));
                    continue;
                }
                Expect("E3 NoClimbSurface on every other solid's own object", c.GetComponent<NoClimbSurface>() != null, Name(c.transform));
            }
            var wanted = new List<string>();
            for (int f = 0; f < R.ClimbFiles; f++)
                for (int r = 0; r < R.ClimbRows; r++) wanted.Add(N.ClimbDrawerFront(f, r));
            foreach (var n in wanted) Check(NamedCollider(n) != null, "E3 no " + n);
            Check(climb == wanted.Count, "E3 " + climb + " \"Climb \" solids (" + wanted.Count + " wanted: a drawer front a cell, ClimbFiles x ClimbRows)");
            // R929: every drawer's body behind its front NoClimb on its own object (the "every other solid" rule, by name).
            for (int f = 0; f < R.ClimbFiles; f++)
                for (int r = 0; r < R.ClimbRows; r++)
                {
                    var body = NamedCollider(N.ClimbDrawerBody(f, r));
                    Expect("E3 every face drawer's body NoClimb", body != null && body.GetComponent<NoClimbSurface>() != null, body != null ? Name(body.transform) : "no " + N.ClimbDrawerBody(f, r));
                }
            Log("E3: " + solids + " solids, " + climb + " of them the climb face's");
        }

        // ------------------------------------------------------------------ E4 walkable tops

        // R928 (v6 1): the one way's floors by name, and every coin row's top by row and lane (a static stack's, or the top riding
        // a piston row's root).
        static IEnumerable<string> WalkableTops()
        {
            foreach (var n in new[] { "RV entrance sill", N.Forecourt, N.J1, N.Landing, N.Apron, N.RoofWalk, N.Terrace, N.MintLanding, N.Balcony, N.DoorSill,
                                      N.BoardRank(1), N.BoardRank(R.BoardRanks), N.Runout })
                yield return n;
            for (int k = 1; k <= R.TowerCount; k++)
                for (int side = -1; side <= 1; side += 2) yield return N.Coin(k, side);
        }

        // A moving floor's root and the deck it must carry: one solid CourseFloor, named `deck`.
        static void Deck(Transform root, string what, string deck, ref int decks)
        {
            if (root == null) { Check(false, "E4 no " + what); return; }
            var floors = root.GetComponentsInChildren<CourseFloor>(true).Where(f => f.GetComponent<Collider>() != null && !f.GetComponent<Collider>().isTrigger).ToList();
            Expect("E4 every moving floor carries its one deck (solid CourseFloor) before waking: the piston rows, the bridge's coins, the scales' pans, the tiles",
                   floors.Count == 1 && (deck == null || floors[0].name == deck), Name(root) + ": " + string.Join(", ", floors.Select(f => f.name)) + (floors.Count == 0 ? "no deck" : ""));
            decks += floors.Count;
        }

        static void E4Floors()
        {
            var names = WalkableTops().ToList();
            foreach (var n in names)
            {
                var found = Named(n);
                Check(found.Count > 0, "E4 no " + n);
                foreach (var t in found)
                {
                    var c = t.GetComponent<Collider>();
                    Expect("E4 the layout's walkable tops are solid CourseFloor", c != null && !c.isTrigger && t.GetComponent<CourseFloor>() != null, Name(t));
                }
            }
            // R927 (v5 4.5): the coin chute ramp is one walking slope, RampDegrees (under the 19.5 degree rule).
            var ramp = content.GetComponentsInChildren<CourseFloor>(true).Where(f => f.name == N.Ramp).ToList();
            Check(ramp.Count == 1 && ramp[0].sloped && ramp[0].GetComponent<Collider>() != null && !ramp[0].GetComponent<Collider>().isTrigger,
                  "E4 " + N.Ramp + ": " + ramp.Count + " walking slopes (one sloped solid CourseFloor wanted)");
            if (ramp.Count == 1)
            {
                float slope = Vector3.Angle(LDir(ramp[0].transform.up), Vector3.up);
                Measure("E4 the coin chute ramp's slope RampDegrees (0.1°)", Math.Abs(slope - R.RampDegrees), .1, N.Ramp + " at " + F(slope) + "°", "°");
                Check(R.RampDegrees <= WalkingSlope, "E4 the Rules' ramp is " + F(R.RampDegrees) + "°, steeper than a walking slope (" + F(WalkingSlope) + "°)");
            }
            Check(content.GetComponentsInChildren<CourseFloor>(true).Count(f => f.sloped) == 1, "E4 " + content.GetComponentsInChildren<CourseFloor>(true).Count(f => f.sloped) +
                  " walking slopes in the vault (the ramp's alone wanted: spec v6 has no stair)");
            // R928 (v6): the moving floors - the piston rows' tops, the bridge's turning coins, the scales' pans, the board's tiles.
            int decks = 0, roots = 0;
            for (int k = R.TowerPistonFirst; k <= R.TowerCount; k++)
                for (int side = -1; side <= 1; side += 2) { roots++; Deck(content.Find(N.CoinPiston(k, side)), N.CoinPiston(k, side), N.Coin(k, side), ref decks); }
            for (int i = 0; i < R.BridgeCoinCount; i++) { roots++; Deck(content.Find(N.BridgeCoin(i)), N.BridgeCoin(i), N.BridgeCoinDeck, ref decks); }
            foreach (int row in Rows)
                foreach (int column in Columns) { roots++; Deck(PanRoot(column, row), N.ScalePan(column, row), N.ScalePanDeck, ref decks); }
            for (int file = 1; file <= R.BoardFiles; file++)
                for (int rank = 2; rank < R.BoardRanks; rank++) { roots++; Deck(content.Find(N.BoardTile(file, rank)), N.BoardTile(file, rank), N.BoardTileBox, ref decks); }
            // Every floor that rides something rides one of those roots (a floor under a moving part's root that no check reads
            // would be a floor nobody times).
            foreach (var floor in content.GetComponentsInChildren<CourseFloor>(true))
            {
                bool rides = floor.GetComponentInParent<Obstacle>() != null || floor.GetComponentInParent<VaultScalePan>() != null;
                if (!rides) continue;
                var root = floor.GetComponentInParent<VaultScalePan>() != null ? floor.GetComponentInParent<VaultScalePan>().transform : floor.GetComponentInParent<Obstacle>().transform;
                bool known = root.name.StartsWith("RV coin piston ") || root.name.StartsWith("RV bridge coin ") || root.name.StartsWith("RV scale pan ") || root.name.StartsWith("RV board tile ");
                Expect("E4 every moving floor is a piston row's, a bridge coin's, a scale pan's or a tile's", known, Name(floor.transform) + " rides " + Name(root));
            }
            // No floor where none is meant: the climb face and its drawers (a drawer body's top too shallow to top out on), the
            // cabinets and their drawers, the wind walls, the gems' stones, the hammer heads, the scales' post, the vault block
            // under the roof's slabs, the vault door's plate and plug (R1003); R958 the guards' ledges (up the walls, out of every
            // way's reach).
            var none = new List<string> { N.RoofDrawerBox, N.GemStone, N.HammerHead, N.ScalePost, N.VaultBlock, N.VaultDoorDisc, N.VaultDoorPlug,
                                          RoyalVaultBuilder.VaultDoorFace, RoyalVaultBuilder.VaultDoorWheelGuard, RoyalVaultBuilder.VaultDoorKeeper, RoyalVaultBuilder.VaultDoorCam };
            for (int f = 0; f < R.ClimbFiles; f++)
                for (int r = 0; r < R.ClimbRows; r++) { none.Add(N.ClimbDrawerBody(f, r)); none.Add(N.ClimbDrawerFront(f, r)); }
            for (int i = 0; i < R.DrawerZ.Length; i++) none.Add(N.Cabinet(i));
            for (int i = 0; i < R.WindPhase.Length; i++) none.Add(N.WindWall(i));
            for (int g = 0; g < R.GuardCount; g++) none.Add(N.GuardLedge(g));
            foreach (var n in none)
            {
                var found = Named(n);
                Check(found.Count > 0, "E4 no " + n);
                foreach (var t in found)
                    Expect("E4 no CourseFloor on the climb face, its drawers, the cabinets, the roof drawers, the wind walls, the gems, the hammer heads, the scales' post, " +
                           "the vault block, the round door or the guards' ledges", t.GetComponent<CourseFloor>() == null, Name(t));
            }
            // R928 (v6 5): the scales carry no solid but their four decks - the yoke, the chains, the hooks and the rims are
            // pictures, so nothing solid of them stands on a hop line.
            var scales = ScalesRoot;
            Check(scales != null, "E4 no " + N.Scales);
            int scaleSolids = 0;
            if (scales != null)
                foreach (var c in scales.GetComponentsInChildren<Collider>(true))
                {
                    scaleSolids++;
                    Expect("E4 the scales carry no solid but their four decks (the yoke, the chains and the hooks are pictures)",
                           c.name == N.ScalePanDeck && !c.isTrigger && c.GetComponent<CourseFloor>() != null && c.transform.parent != null &&
                           c.transform.parent.GetComponent<VaultScalePan>() != null, Name(c.transform));
                }
            Log("E4: " + names.Count + " named tops and the ramp, " + decks + " decks on " + roots + " moving floors, " + none.Count + " parts that must not be floor, " +
                scaleSolids + " colliders under " + N.Scales);
        }


        // ------------------------------------------------------------------ E5 floor along the way

        // A line a pawn walks (section frame, its points' y the floor it expects there): the gaps the Rules put along it (null:
        // none, only seams), how much the floor rises or falls across each (Lip, or Lips one a gap), and the longest any gap on
        // it may be besides the 1.5 m rule (Reach, NaN: none). R927 (v5): `Slack`, how much wider than the Rules' round a gap
        // may measure because a round deck's collider is a polygon (up to its sagitta at each round edge). R928: `Poses`, moving
        // floors put in another pose for the walk (the scales' pans at an extreme) and back; `Level`, the height every floor
        // sample on it must stand at (the doorway's flat sill).
        sealed class Branch
        {
            public string Name;
            public Vector3[] Points;
            public double[] Gaps, Slack, Lips;
            public double Lip;
            public double Reach = double.NaN;
            public string ReachName = "";
            public List<KeyValuePair<Transform, Vector3>> Poses;
            public string PoseName = "";
            public double Level = double.NaN;
            // The walk's sample spacing (m): finer where a meant gap is narrow (a bridge seam's 0.3 m), so no sample steps over it.
            public float Step = .25f;
        }

        struct Spot
        {
            public Vector3 At;
            public int Kind;
            public float Y;
            public string What;
        }

        struct Gap
        {
            public float Width, Lip;
            public Vector3 From, To;
        }

        static readonly List<Vector3> floorSamples = new List<Vector3>();

        static Branch Line(string name, params Vector3[] points) => new Branch { Name = name, Points = points };

        // R928 (v6 1): the one way's walking lines, beat by beat.
        static List<Branch> Branches()
        {
            var list = new List<Branch>();
            double lane = R.TowerLaneX, ground = R.Ground, gallery = R.Gallery, roof = R.Roof, terrace = R.Terrace, finale = R.Finale;
            // A: across the forecourt from the entry's sill to its north rail, and along that rail.
            foreach (double x in new[] { -R.EntryHalf + .5, 0, R.EntryHalf - .5 })
                list.Add(Line("the forecourt x " + F(x), P(x, ground, .3), P(x, ground, R.ForecourtZ1 - .5)));
            list.Add(Line("the forecourt along its north edge", P(R.ForecourtX0 + .5, ground, R.ForecourtZ1 - .5), P(R.ForecourtX1 - .5, ground, R.ForecourtZ1 - .5)));
            // B: each coin lane on its line and up to 0.75 m either side of it (where the Rules keep every row-to-row hop within
            // the king's reach), the forecourt to J1: every gap where the Rules put it (the forecourt's edge, row to row, J1's
            // edge), one TowerStep up each.
            foreach (int side in new[] { -1, 1 })
                foreach (double off in new[] { -.75, -.5, 0, .5, .75 })
                {
                    double x = side * lane + off, d = Math.Abs(off);
                    var gaps = new List<double> { R.EdgeGapOffLine(1, d) };
                    var slack = new List<double> { Sagitta(R.TowerDiameter(1)) };
                    for (int k = 1; k < R.TowerCount; k++)
                    {
                        gaps.Add(R.TowerGapOffLine(k, d));
                        slack.Add(Sagitta(R.TowerDiameter(k)) + Sagitta(R.TowerDiameter(k + 1)));
                    }
                    gaps.Add(R.EdgeGapOffLine(R.TowerCount, d));
                    slack.Add(Sagitta(R.TowerDiameter(R.TowerCount)));
                    list.Add(new Branch
                    {
                        Name = "coins x " + F(x), Gaps = gaps.ToArray(), Slack = slack.ToArray(), Lip = R.TowerStep, Reach = R.KingReach, ReachName = "every coin gap within the king's reach (KingReach)",
                        Points = new[] { P(x, ground, R.ForecourtZ1 - 2), P(x, ground, R.TowerFieldZ0), P(x, gallery, R.TowerFieldZ1), P(x, gallery, R.TowerFieldZ1 + 2) },
                    });
                }
            // The openings' edges: the take-offs TowerTakeoffHalf off a lane line onto row 1, the landings J1LandingHalf off it
            // from the last row onto J1 - the most the king's reach allows - each 1 cm inside the edge, where its rail begins.
            foreach (int side in new[] { -1, 1 })
                foreach (int way in new[] { -1, 1 })
                {
                    double takeoff = R.TowerTakeoffHalf - .01, landing = R.J1LandingHalf - .01;
                    double x = side * lane + way * takeoff;
                    list.Add(new Branch
                    {
                        Name = "coin take-off x " + F(x), Gaps = new[] { R.EdgeGapOffLine(1, takeoff) }, Slack = new[] { Sagitta(R.TowerDiameter(1)) }, Lip = R.TowerStep,
                        Reach = R.KingReach, ReachName = "every coin gap within the king's reach (KingReach)",
                        Points = new[] { P(x, ground, R.ForecourtZ1 - 2), P(x, ground, R.TowerFieldZ0), P(x, R.TowerTop(1), R.TowerZ(1)) },
                    });
                    x = side * lane + way * landing;
                    list.Add(new Branch
                    {
                        Name = "coin landing x " + F(x), Gaps = new[] { R.EdgeGapOffLine(R.TowerCount, landing) }, Slack = new[] { Sagitta(R.TowerDiameter(R.TowerCount)) },
                        Lip = R.TowerStep, Reach = R.KingReach, ReachName = "every coin gap within the king's reach (KingReach)",
                        Points = new[] { P(x, R.TowerTop(R.TowerCount), R.TowerZ(R.TowerCount)), P(x, gallery, R.TowerFieldZ1), P(x, gallery, R.TowerFieldZ1 + 2) },
                    });
                }
            // C: J1 from each coin landing to the bridge's crossing, and across.
            double j1 = (R.J1Z0 + R.J1Z1) / 2;
            foreach (int side in new[] { -1, 1 })
                list.Add(Line("J1, coin landing " + (side < 0 ? "W" : "E") + " to the bridge", P(side * lane, gallery, R.J1Z0 + .6), P(R.BridgeCoinX, gallery, R.J1Z1 - .5)));
            list.Add(Line("J1 across", P(R.J1X0 + .5, gallery, j1), P(R.J1X1 - .5, gallery, j1)));
            // D: the bridge (v6 3), J1 over the three turning coins to the climb landing, on the middle line and a metre and
            // BridgeHopHalf either side of it: the edge gaps (BridgeEdgeGap) and the seams (BridgeSeamGap) the round rims there,
            // all level, each within BridgeHopMax; and from the ends of J1's and the landing's openings (BridgeCrossHalf) onto
            // coin 1 and off coin 3, an edge gap each. The hanging hammer heads are movers, looked past.
            double coin = Sagitta(R.BridgeCoinDiameter);
            foreach (double off in new[] { -R.BridgeHopHalf, -1, 0, 1, R.BridgeHopHalf })
            {
                double x = R.BridgeCoinX + off, d = Math.Abs(off);
                list.Add(new Branch
                {
                    Name = "the bridge x " + F(x), Gaps = new[] { R.BridgeEdgeGap(d), R.BridgeSeamGap(d), R.BridgeSeamGap(d), R.BridgeEdgeGap(d) },
                    Slack = new[] { coin, 2 * coin, 2 * coin, coin }, Lip = 0, Reach = R.BridgeHopMax, ReachName = "every bridge gap within BridgeHopMax", Step = .1f,
                    Points = new[] { P(x, gallery, R.J1Z1 - 1), P(x, gallery, R.LandingZ0 + 1) },
                });
            }
            foreach (int side in new[] { -1, 1 })
            {
                double d = R.BridgeCrossHalf - .01, x = R.BridgeCoinX + side * d;
                list.Add(new Branch
                {
                    Name = "J1's crossing's edge onto coin 1 x " + F(x), Gaps = new[] { R.BridgeEdgeGap(d) }, Slack = new[] { coin }, Lip = 0, Step = .1f,
                    Points = new[] { P(x, gallery, R.J1Z1 - 1), P(x, gallery, R.BridgeCoinZ(0)) },
                });
                list.Add(new Branch
                {
                    Name = "coin 3 onto the landing's crossing's edge x " + F(x), Gaps = new[] { R.BridgeEdgeGap(d) }, Slack = new[] { coin }, Lip = 0, Step = .1f,
                    Points = new[] { P(x, gallery, R.BridgeCoinZ(R.BridgeCoinCount - 1)), P(x, gallery, R.LandingZ0 + 1) },
                });
            }
            // E: the climb landing across, and each of the five climb files from the crossing to the face's stand line; after the
            // climb, from the face's top over the apron onto the walk.
            double landingZ = (R.LandingZ0 + R.LandingZ1) / 2;
            list.Add(Line("the climb landing across", P(R.LandingX0 + .5, gallery, landingZ), P(R.LandingX1 - .5, gallery, landingZ)));
            for (int k = 0; k < R.ClimbFiles; k++)
            {
                double x = R.ClimbFileX(k), walk = Math.Max(R.RoofWalkX0 + .5, Math.Min(R.RoofWalkX1 - .5, x));
                list.Add(Line("climb file " + k + ": the crossing to the face", P(R.BridgeCoinX, gallery, R.LandingZ0 + .3), P(x, gallery, landingZ), P(x, gallery, R.ClimbStandZ)));
                list.Add(Line("climb file " + k + ": the face's top onto the walk", P(x, roof, R.ApronZ0 + .3), P(walk, roof, R.ApronZ1 + .6)));
            }
            // F: the apron across; the walk on its middle line and half a metre in from its edges from the apron to its open north
            // edge (the drawers in their cabinets, the wind's boxes triggers); each cell across.
            double apron = (R.ApronZ0 + R.ApronZ1) / 2;
            list.Add(Line("the apron across", P(R.ApronX0 + .5, roof, apron), P(R.ApronX1 - .5, roof, apron)));
            foreach (double x in new[] { R.RoofWalkX0 + .5, R.RoofWalkX, R.RoofWalkX1 - .5 })
                list.Add(Line("the roof walk x " + F(x), P(x, roof, R.ApronZ0 + .5), P(x, roof, R.RoofZ1 - .2)));
            for (int c = 0; c < R.RoofCellCount; c++)
            {
                double z = (R.RoofCellZ0(c) + R.RoofCellZ1(c)) / 2;
                list.Add(Line("roof cell " + (c + 1) + " across", P(R.RoofWalkX0 + .1, roof, z), P(R.RoofWalkX1 - .1, roof, z)));
            }
            // G: the terrace from under the drop to each launch lip, and along its north edge (E5Drop: the drop itself).
            foreach (int column in Columns)
                list.Add(Line("the terrace, the drop to the " + (column < 0 ? "west" : "east") + " launch lip", P(R.RoofWalkX, terrace, R.TerraceZ0 + .6),
                              P(R.ScalePanCentreX(column), terrace, R.TerraceZ1 - .3)));
            list.Add(Line("the terrace along its north edge", P(R.TerraceX0 + .5, terrace, R.TerraceZ1 - .5), P(R.TerraceX1 - .5, terrace, R.TerraceZ1 - .5)));
            // H: the great scales (v6 5), level and at their four diagonal extremes - on each column's line and within 1 m of it
            // from the terrace over its two pans onto the mint landing (the ledge gaps ScaleLedgeGap, the gap between the rows
            // ScaleRowGap), from each ledge onto its pan as far as a launch lip's end (ScaleLipHalf) off the line, and across each
            // row within 1 m of its line (ScaleColumnGap): every gap the round rims there, every lip the two tops' difference at
            // that pose (within ScaleRiseMax). R928 (the user's "점프+슬라이딩" gaps): every gap is a dive's - within a sprint's
            // jump and dive onto the worst step (ScaleDiveReach); that a jump alone falls short is the Rules' (Core test).
            double pan = Sagitta(R.ScalePanDiameter), dive = R.ScaleDiveReach(R.ScaleRiseMax, R.SprintSpeed);
            foreach (var pose in ScalePoses)
            {
                var moves = PanMoves(pose);
                string posed = PoseName(pose);
                foreach (int column in Columns)
                {
                    double south = R.ScalePanTop(column, R.ScaleSouth, pose.x, pose.y), north = R.ScalePanTop(column, R.ScaleNorth, pose.x, pose.y);
                    foreach (double off in new[] { -1, -.5, 0, .5, 1 })
                    {
                        double x = R.ScalePanCentreX(column) + off, d = Math.Abs(off);
                        list.Add(new Branch
                        {
                            Name = "the scales' " + (column < 0 ? "west" : "east") + " column x " + F(x), Gaps = new[] { R.ScaleLedgeGap(d), R.ScaleRowGap(d), R.ScaleLedgeGap(d) },
                            Slack = new[] { pan, 2 * pan, pan }, Lips = new[] { Math.Abs(south - terrace), Math.Abs(north - south), Math.Abs(terrace - north) },
                            Reach = dive, ReachName = DiveName, Poses = moves, PoseName = posed,
                            Points = new[] { P(x, terrace, R.TerraceZ1 - 1), P(x, terrace, R.MintLandingZ0 + 1) },
                        });
                    }
                    foreach (double off in new[] { .1 - R.ScaleLipHalf, R.ScaleLipHalf - .1 })   // inside the lip: its end is a rail's
                    {
                        double x = R.ScalePanCentreX(column) + off, d = Math.Abs(off);
                        list.Add(new Branch
                        {
                            Name = "the terrace onto the scales' " + (column < 0 ? "west" : "east") + " south pan x " + F(x), Gaps = new[] { R.ScaleLedgeGap(d) }, Slack = new[] { pan },
                            Lips = new[] { Math.Abs(south - terrace) }, Reach = dive, ReachName = DiveName, Poses = moves, PoseName = posed,
                            Points = new[] { P(x, terrace, R.TerraceZ1 - 1), P(x, terrace, R.ScaleSouthZ) },
                        });
                        list.Add(new Branch
                        {
                            Name = "the scales' " + (column < 0 ? "west" : "east") + " north pan onto the mint landing x " + F(x), Gaps = new[] { R.ScaleLedgeGap(d) }, Slack = new[] { pan },
                            Lips = new[] { Math.Abs(terrace - north) }, Reach = dive, ReachName = DiveName, Poses = moves, PoseName = posed,
                            Points = new[] { P(x, terrace, R.ScaleNorthZ), P(x, terrace, R.MintLandingZ0 + 1) },
                        });
                    }
                }
                foreach (int row in Rows)
                {
                    double west = R.ScalePanTop(R.ScaleWest, row, pose.x, pose.y), east = R.ScalePanTop(R.ScaleEast, row, pose.x, pose.y);
                    foreach (double off in new[] { -1, -.5, 0, .5, 1 })
                    {
                        double z = R.ScalePanCentreZ(row) + off;
                        list.Add(new Branch
                        {
                            Name = "the scales' " + (row < 0 ? "south" : "north") + " row z " + F(z), Gaps = new[] { R.ScaleColumnGap(Math.Abs(off)) }, Slack = new[] { 2 * pan },
                            Lips = new[] { Math.Abs(east - west) }, Reach = dive, ReachName = DiveName, Poses = moves, PoseName = posed,
                            Points = new[] { P(R.ScalePanCentreX(R.ScaleWest), terrace, z), P(R.ScalePanCentreX(R.ScaleEast), terrace, z) },
                        });
                    }
                }
            }
            // I, J, K: across the mint landing from each lip to the ramp's foot; up the coin chute ramp (its sides and its middle)
            // over the balcony to the door wall (R1003: short of the hinge's post and the shut leaf in front of it); the mint landing
            // and the balcony across.
            foreach (int column in Columns)
                list.Add(Line("the mint landing, the " + (column < 0 ? "west" : "east") + " lip to the ramp", P(R.ScalePanCentreX(column), terrace, R.MintLandingZ0 + .3),
                              P(R.ScalePanCentreX(column) / 2, terrace, R.RampZ0 - .5)));
            foreach (double x in new[] { R.RampX0 + .5, (R.RampX0 + R.RampX1) / 2, R.RampX1 - .5 })
                list.Add(Line("the mint landing, the ramp and the balcony x " + F(x), P(x, terrace, R.MintLandingZ0 + 1), P(x, terrace, R.RampZ0), P(x, finale, R.RampZ1),
                              P(x, finale, R.DoorHingeZ - .5)));
            double mintZ = (R.MintLandingZ0 + R.MintLandingZ1) / 2, balconyZ = (R.BalconyZ0 + R.BalconyZ1) / 2;
            list.Add(Line("the mint landing across", P(R.MintLandingX0 + .5, terrace, mintZ), P(R.MintLandingX1 - .5, terrace, mintZ)));
            list.Add(Line("the balcony across", P(R.BalconyX0 + .5, finale, balconyZ), P(R.BalconyX1 - .5, finale, balconyZ)));
            // K (v6 6): through the round door's opening on its middle and near the sill's flat ends (the shut leaf's plate and
            // plug looked past) from the balcony onto the board's rank 1, and across the sill: flat at Finale DoorSillHalf either side.
            foreach (double x in new[] { -R.DoorSillHalf + .1, 0, R.DoorSillHalf - .1 })
                list.Add(new Branch { Name = "the balcony through the round door x " + F(x), Level = finale, Points = new[] { P(x, finale, R.DoorWallZ0 - .5), P(x, finale, R.DoorWallZ1 + .5) } });
            list.Add(new Branch { Name = "the doorway's sill across", Level = finale, Step = .05f, Points = new[] { P(-R.DoorSillHalf, finale, R.DoorZ), P(R.DoorSillHalf, finale, R.DoorZ) } });
            // L, M: along every file's middle over the board (its tiles shut; the lines between files lie on the tiles' seams)
            // onto the runout, and up the runout to the exit.
            for (int file = 1; file <= R.BoardFiles; file++)
                list.Add(Line("the board's file " + (char)('a' + file - 1), P(R.BoardSquareX(file), finale, R.BoardZ0 + .2), P(R.BoardSquareX(file), finale, R.RunoutZ0 + 1)));
            foreach (double x in new[] { -R.RunoutHalf + .5, R.ExitX, R.RunoutHalf - .5 })
                list.Add(Line("the runout x " + F(x), P(x, finale, R.RunoutZ0 + .3), P(x, R.ExitY, R.ExitZ - .2)));
            return list;
        }

        // What a branch point stands over: 1 a floor (CourseFloor), 0 nothing within 1.6 m under it, 2 something else first.
        static int Ground(Vector3 p, out float y, out string what)
        {
            y = float.NaN;
            what = null;
            if (!Down(new Vector3(p.x, p.y + 1.6f, p.z), 3.2f, out var hit)) return 0;
            bool floor = hit.collider.GetComponent<CourseFloor>() != null;
            // R928: a ray grazing a round deck's rim (the turning bridge coins' 96-sided decks, 1 m deep) can report the deck's
            // side at its foot, a metre under its top: that is the deck's edge, not a floor to stand on.
            if (floor && Vector3.Dot(hit.normal, frame.up) < .5f) return 0;
            y = L(hit.point).y;
            if (floor) return 1;
            what = Name(hit.collider.transform) + " (top " + F(y) + ")";
            return 2;
        }

        // The edge between a floor point and one off it, to a millimetre or so.
        static Vector3 Refine(Vector3 floor, Vector3 off)
        {
            for (int k = 0; k < 12; k++)
            {
                var mid = (floor + off) * .5f;
                if (Ground(mid, out _, out _) == 1) floor = mid;
                else off = mid;
            }
            return (floor + off) * .5f;
        }

        static List<Spot> Walk(Branch branch)
        {
            var spots = new List<Spot>();
            for (int i = 1; i < branch.Points.Length; i++)
            {
                Vector3 a = branch.Points[i - 1], b = branch.Points[i];
                int n = Mathf.Max(1, Mathf.CeilToInt(Flat(b - a).magnitude / branch.Step));
                for (int k = i == 1 ? 0 : 1; k <= n; k++)
                {
                    var p = Vector3.Lerp(a, b, (float)k / n);
                    int kind = Ground(p, out float y, out string what);
                    spots.Add(new Spot { At = p, Kind = kind, Y = y, What = what });
                }
            }
            return spots;
        }

        // The gaps along a walked line: each stretch between two floor samples with none between them, its ends refined to the
        // floors' edges (the seams under Seam among them).
        static List<Gap> GapsOf(List<Spot> spots)
        {
            var gaps = new List<Gap>();
            int last = -1;
            for (int i = 0; i < spots.Count; i++)
            {
                if (spots[i].Kind != 1) continue;
                if (last >= 0 && last < i - 1)
                {
                    Vector3 from = Refine(spots[last].At, spots[last + 1].At), to = Refine(spots[i].At, spots[i - 1].At);
                    gaps.Add(new Gap { Width = Flat(to - from).magnitude, Lip = Mathf.Abs(spots[i].Y - spots[last].Y), From = from, To = to });
                }
                last = i;
            }
            return gaps;
        }

        static void E5Branches()
        {
            floorSamples.Clear();
            foreach (var branch in Branches())
            {
                if (branch.Poses != null && branch.Poses.Any(m => m.Key == null)) { Check(false, "E5 " + branch.Name + ": a moving floor it poses is not built"); continue; }
                if (branch.Poses != null) PosedMany(branch.Poses, () => E5Branch(branch));
                else E5Branch(branch);
            }
        }

        static void E5Branch(Branch branch)
        {
            var spots = Walk(branch);
            int floors = 0, wrong = 0, last = -1;
            float step = 0f;
            string firstWrong = null, stepAt = "", name = branch.Name + (branch.PoseName.Length > 0 ? " (" + branch.PoseName + ")" : "");
            for (int i = 0; i < spots.Count; i++)
            {
                var s = spots[i];
                if (s.Kind == 2)
                {
                    wrong++;
                    if (firstWrong == null) firstWrong = s.What + " at " + V(s.At);
                }
                if (s.Kind != 1) continue;
                floors++;
                floorSamples.Add(new Vector3(s.At.x, s.Y, s.At.z));
                if (!double.IsNaN(branch.Level))
                    Measure("E5 every point of a level line at its height (the doorway's sill and its floors at Finale, 0.01 m)", Math.Abs(s.Y - branch.Level), .01, name + " at " + V(s.At));
                if (last >= 0 && last == i - 1)
                {
                    float d = Mathf.Abs(s.Y - spots[last].Y);
                    if (d > step) { step = d; stepAt = V(s.At); }
                }
                last = i;
            }
            var gaps = GapsOf(spots);
            var real = gaps.Where(g => g.Width > Seam).ToList();
            Check(wrong == 0, "E5 " + name + ": " + wrong + " point(s) over something that is not floor, the first " + firstWrong);
            Check(spots.Count > 0 && spots[0].Kind == 1 && spots[spots.Count - 1].Kind == 1, "E5 " + name + ": does not start and end on floor");
            Check(step <= MaxStep, "E5 " + name + ": a step of " + F(step) + " m at " + stepAt);
            string list = string.Join(", ", real.Select(g => F(g.Width) + " m from " + V(g.From)));
            if (branch.Gaps == null)
                Check(real.Count == 0, "E5 " + name + ": gaps where none is meant (only seams under " + F(Seam) + " m): " + list);
            else
            {
                Check(real.Count == branch.Gaps.Length, "E5 " + name + ": " + real.Count + " gap(s) (" + branch.Gaps.Length + " meant): " + list);
                for (int i = 0; i < Math.Min(real.Count, branch.Gaps.Length); i++)
                {
                    string at = name + " gap " + (i + 1) + " from " + V(real[i].From) + ", " + F(real[i].Width) + " m (the Rules " + F(branch.Gaps[i]) + ")";
                    // A round deck's polygon collider lies up to its sagitta inside the Rules' round: the gap may be that much wider.
                    double slack = branch.Slack != null && i < branch.Slack.Length ? branch.Slack[i] : 0, off = real[i].Width - branch.Gaps[i];
                    Measure("E5 every meant gap as wide as the Rules have it (0.03 m; a round deck's polygon allowed for)", off < 0 ? -off : Math.Max(0, off - slack), .03, at);
                    double lip = branch.Lips != null && i < branch.Lips.Length ? branch.Lips[i] : branch.Lip;
                    Measure("E5 every meant gap's lip as the Rules have it (0.05 m)", Math.Abs(real[i].Lip - lip), .05, at + ", lip " + F(real[i].Lip) + " m (the Rules " + F(lip) + ")");
                    if (branch.Lips != null) Measure("E5 every scale hop's lip within ScaleRiseMax", real[i].Lip, R.ScaleRiseMax + .01, at + ", lip " + F(real[i].Lip) + " m");
                }
            }
            // R928: the scales' gaps are dives (the user's 3.3 m "점프+슬라이딩" gaps; their branches carry a Reach of a jump and a
            // dive): outside the 1.5 m rule, as the progress path's spine over them is an IntendedGap.
            if (branch.ReachName != DiveName)
                foreach (var g in real) Measure("E5 every gap on a walking line within the 1.5 m gap rule", g.Width, MaxGap, name + " from " + V(g.From));
            if (!double.IsNaN(branch.Reach))
                foreach (var g in real) Measure("E5 " + branch.ReachName, g.Width, branch.Reach, name + " from " + V(g.From));
            Log("E5 " + name + ": " + spots.Count + " points, " + floors + " on floor, " + real.Count + " gap(s)" + (real.Count > 0 ? " (" + string.Join(", ", real.Select(g => F(g.Width))) + " m)" : "") +
                ", " + (gaps.Count - real.Count) + " seam(s), largest step " + F(step) + " m");
        }

        // The drop (spec v6 4): off the walk's whole open north edge the first floor down is the terrace's, Roof - Terrace down
        // (under LandingKnockdown at RoyalVaultRules.LandingImpact: the Core test's).
        static void E5Drop()
        {
            int points = 0;
            for (double x = R.RoofWalkX0 + .25; x <= R.RoofWalkX1 - .25 + 1e-6; x += .5)
            {
                points++;
                var from = P(x, R.Roof + .5, R.RoofZ1 + .3);
                bool hit = Down(from, (float)(R.Roof - R.Terrace) + 2f, out var h);
                string at = "x " + F(x) + (hit ? ": " + Name(h.collider.transform) + " at y " + F(L(h.point).y) : ": nothing");
                Expect("E5 off the walk's open north edge the terrace's floor first", hit && h.collider.name == N.Terrace, at);
                if (hit) Measure("E5 off the walk's open north edge the terrace Roof - Terrace down (0.03 m)", Math.Abs(L(h.point).y - R.Terrace), .03, at);
            }
            Measure("E5 the drop lands on the feet (LandingImpact of Roof - Terrace under LandingKnockdown)", R.LandingImpact(R.Roof - R.Terrace), R.LandingKnockdown, "the drop", " m/s");
            Log("E5 drop: " + points + " points off the walk's north edge (x " + F(R.RoofWalkX0) + ".." + F(R.RoofWalkX1) + "), " + F(R.Roof - R.Terrace) + " m down to the terrace");
        }


        // ------------------------------------------------------------------ E6, E7 the pit's edges

        // A floor's edge: a line along x (a north or south edge, at z `At`) or along z (west or east, at x `At`) from `From` to
        // `To`, on a top at `Top`, `Out` the sign of the way off it; `Open` holds pairs of along-coordinates meant to stay open.
        // R927 (v5): `TopTo`, the top at `To` when the edge runs up a walking slope (the coin chute ramp's sides; NaN: level);
        // `Always`, railed even where other floor lies within reach under it.
        sealed class Edge
        {
            public string Name;
            public bool AlongX, Always;
            public float At, From, To, Top, Out, TopTo = float.NaN;
            public double[] Open = new double[0];

            public Vector3 Point(float s)
            {
                float top = float.IsNaN(TopTo) || To <= From ? Top : Mathf.Lerp(Top, TopTo, (s - From) / (To - From));
                return AlongX ? new Vector3(s, top, At) : new Vector3(At, top, s);
            }

            public Vector3 Outward => AlongX ? new Vector3(0f, 0f, Out) : new Vector3(Out, 0f, 0f);

            public bool Opening(float s, float margin)
            {
                for (int i = 0; i + 1 < Open.Length; i += 2)
                    if (s >= Open[i] - margin && s <= Open[i + 1] + margin) return true;
                return false;
            }
        }

        static readonly Dictionary<string, Bounds> platforms = new Dictionary<string, Bounds>();

        // A named floor's box (section frame); false, and one failure, when it is not there.
        static bool Platform(string name, out Bounds b)
        {
            if (platforms.TryGetValue(name, out b)) return b.size.sqrMagnitude > 0f;
            var c = NamedCollider(name);
            b = c != null ? SectionBox(c) : new Bounds();
            platforms[name] = b;
            Check(c != null, "E6/E7: no " + name);
            return c != null;
        }

        static Edge North(string name, Bounds b, params double[] open) => new Edge { Name = name + " N", AlongX = true, At = b.max.z, From = b.min.x, To = b.max.x, Top = b.max.y, Out = 1f, Open = open };
        static Edge South(string name, Bounds b, params double[] open) => new Edge { Name = name + " S", AlongX = true, At = b.min.z, From = b.min.x, To = b.max.x, Top = b.max.y, Out = -1f, Open = open };
        static Edge West(string name, Bounds b, params double[] open) => new Edge { Name = name + " W", AlongX = false, At = b.min.x, From = b.min.z, To = b.max.z, Top = b.max.y, Out = -1f, Open = open };
        static Edge East(string name, Bounds b, params double[] open) => new Edge { Name = name + " E", AlongX = false, At = b.max.x, From = b.min.z, To = b.max.z, Top = b.max.y, Out = 1f, Open = open };

        // A stretch of an edge given by the Rules (a platform's edge only partly walkable or partly over the pit).
        static Edge Stretch(string name, bool alongX, double at, double from, double to, double top, int outward) =>
            new Edge { Name = name, AlongX = alongX, At = (float)at, From = (float)from, To = (float)to, Top = (float)top, Out = outward };

        // R928 (v6 4): the roof walk's joints, j = 0..RoofCellCount - the first from the apron, the last to the walk's open north
        // edge - each its z from and to.
        static List<KeyValuePair<int, Vector2>> RoofJoints()
        {
            var joints = new List<KeyValuePair<int, Vector2>>();
            for (int j = 0; j <= R.RoofCellCount; j++)
            {
                double z0 = j == 0 ? R.ApronZ1 : R.RoofCellZ1(j - 1), z1 = j < R.RoofCellCount ? R.RoofCellZ0(j) : R.RoofZ1;
                joints.Add(new KeyValuePair<int, Vector2>(j, new Vector2((float)z0, (float)z1)));
            }
            return joints;
        }

        // The launch lips' stretches along the chasm's ledges (|x -+ ScalePanX| <= ScaleLipHalf), as pairs.
        static double[] LaunchLips()
        {
            var lips = new List<double>();
            foreach (int column in Columns)
            {
                lips.Add(R.ScalePanCentreX(column) - R.ScaleLipHalf);
                lips.Add(R.ScalePanCentreX(column) + R.ScaleLipHalf);
            }
            return lips.ToArray();
        }

        // R928 (v6, the builders' edge tables): every floor's edge over the pit that is railed, with its openings - the
        // forecourt's north edge (but the two coin take-offs; its other edges are the hall's walls); J1's four (the coin
        // landings south, the bridge's crossing north); the climb landing's four (the crossing south; north beside the face,
        // which with its cheeks closes the rest: a point off it is inside the vault block); the apron's west, east and north
        // (beside the walk); the walk's joints, both sides (RoofEdgeAt: Rail); the terrace's four (the vault block's north face
        // under the walk's end closes its south edge's middle; the two launch lips open north); the mint landing's four (the lips
        // south; north the ramp's mouth, the hall's north wall beyond the mint hall's); the coin chute ramp's sides up its slope;
        // the balcony's south edge beside the ramp (its west and east the mint hall's walls); the board's and the runout's sides.
        static List<Edge> RailedEdges()
        {
            var list = new List<Edge>();
            double lane = R.TowerLaneX, takeoff = R.TowerTakeoffHalf, landing = R.J1LandingHalf, cross = R.BridgeCrossHalf, mid = R.BridgeCoinX;
            if (Platform(N.Forecourt, out var forecourt)) list.Add(North("forecourt", forecourt, -lane - takeoff, -lane + takeoff, lane - takeoff, lane + takeoff));
            if (Platform(N.J1, out var j1))
            {
                list.Add(South("J1", j1, -lane - landing, -lane + landing, lane - landing, lane + landing));
                list.Add(North("J1", j1, mid - cross, mid + cross));
                list.Add(West("J1", j1));
                list.Add(East("J1", j1));
            }
            if (Platform(N.Landing, out var climbLanding))
            {
                list.Add(South("climb landing", climbLanding, mid - cross, mid + cross));
                list.Add(North("climb landing", climbLanding));
                list.Add(West("climb landing", climbLanding));
                list.Add(East("climb landing", climbLanding));
            }
            if (Platform(N.Apron, out var apron))
            {
                // Its west and east edges from past the landing's north rails (the landing reaches a metre past the apron's
                // sides, so a point a metre off the apron's first RailThick lies on those rails' outer faces).
                double from = R.ApronZ0 + R.RailThick + .05;
                list.Add(Stretch("apron W", false, R.ApronX0, from, R.ApronZ1, R.Roof, -1));
                list.Add(Stretch("apron E", false, R.ApronX1, from, R.ApronZ1, R.Roof, 1));
                list.Add(North("apron", apron, R.RoofWalkX0, R.RoofWalkX1));
            }
            foreach (var joint in RoofJoints())
                foreach (int side in new[] { R.SideWest, R.SideEast })
                    list.Add(Stretch("roof joint " + (joint.Key + 1) + (side < 0 ? " W" : " E"), false, R.RoofWalkX + side * R.RoofWalkHalf, joint.Value.x, joint.Value.y, R.Roof, side));
            var lips = LaunchLips();
            if (Platform(N.Terrace, out var terrace))
            {
                list.Add(West("terrace", terrace));
                list.Add(East("terrace", terrace));
                list.Add(South("terrace", terrace));
                list.Add(North("terrace", terrace, lips));
            }
            if (Platform(N.MintLanding, out var mintLanding))
            {
                list.Add(West("mint landing", mintLanding));
                list.Add(East("mint landing", mintLanding));
                list.Add(South("mint landing", mintLanding, lips));
                list.Add(North("mint landing", mintLanding, R.RampX0 - R.RailThick, R.RampX1 + R.RailThick));
            }
            foreach (int side in new[] { -1, 1 })
                list.Add(new Edge
                {
                    Name = "coin chute ramp " + (side < 0 ? "W" : "E"), AlongX = false, At = (float)(side < 0 ? R.RampX0 : R.RampX1), From = (float)R.RampZ0,
                    To = (float)R.RampZ1, Top = (float)R.Terrace, TopTo = (float)R.Finale, Out = side,
                });
            if (Platform(N.Balcony, out var balcony))
            {
                list.Add(South("balcony", balcony, R.RampX0 - R.RailThick, R.RampX1 + R.RailThick));
                list.Add(West("balcony", balcony));
                list.Add(East("balcony", balcony));
            }
            list.Add(Stretch("board W", false, R.BoardX0, R.BoardZ0, R.BoardZ1, R.Finale, -1));
            list.Add(Stretch("board E", false, R.BoardX1, R.BoardZ0, R.BoardZ1, R.Finale, 1));
            if (Platform(N.Runout, out var runout)) { list.Add(West("runout", runout)); list.Add(East("runout", runout)); }
            return list;
        }

        // Every floor edge a pawn can fall off (the coin stacks, the bridge's coins and the pans are walked round separately):
        // the railed ones, the apron's south edge (where the climb tops out, over the climb landing), each roof cell's open side
        // (RoofEdgeAt: Open, toward which its drawer sweeps or its jet blows) and the walk's open north edge (the drop onto the
        // terrace).
        const string ApronSouth = "apron S (over the climb landing)";

        static List<Edge> PitEdges()
        {
            var list = RailedEdges();
            list.Add(Stretch(ApronSouth, true, R.ApronZ0, R.ApronX0, R.ApronX1, R.Roof, -1));
            for (int c = 0; c < R.RoofCellCount; c++)
            {
                int side = -R.RoofCellSide[c];
                list.Add(Stretch("roof cell " + (c + 1) + " open " + (side < 0 ? "W" : "E"), false, R.RoofWalkX + side * R.RoofWalkHalf, R.RoofCellZ0(c), R.RoofCellZ1(c), R.Roof, side));
            }
            list.Add(Stretch("roof walk N (the drop)", true, R.RoofZ1, R.RoofWalkX0, R.RoofWalkX1, R.Roof, 1));
            return list;
        }

        static IEnumerable<float> Along(Edge e, float step)
        {
            int n = Mathf.Max(1, Mathf.FloorToInt((e.To - e.From) / step));
            float used = (e.To - e.From) / n;
            for (int i = 0; i < n; i++) yield return e.From + used * (i + .5f);
        }

        // What lies under a point 1 m off an edge (section frame, at its floor's top): 0 the pit (a kill volume below and
        // nothing solid on the way), 1 something within 2 m under the top or the point inside a solid (a neighbouring floor,
        // a stack, a wall), 3 a walkable floor (CourseFloor) further down, `drop` metres under the top (the climb landing under
        // the apron, the terrace under the walk's end), 2 something else solid further down before any kill volume, or no
        // kill volume at all (`what`).
        static int Beyond(Vector3 at, out string what) => Beyond(at, out what, out _);

        static int Beyond(Vector3 at, out string what, out float drop)
        {
            what = null;
            drop = 0f;
            var origin = W(at + Vector3.up);
            if (Physics.CheckSphere(origin, .05f, ~0, QueryTriggerInteraction.Ignore)) return 1;
            var hits = Physics.RaycastAll(origin, -frame.up, 90f, ~0, QueryTriggerInteraction.Collide);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (h.collider.isTrigger)
                {
                    if (h.collider.GetComponent<KillVolume>() != null) return 0;
                    continue;
                }
                if (Moving(h.collider)) continue;
                if (h.distance <= 3f) return 1;
                drop = h.distance - 1f;
                what = "falls " + F(drop) + " m onto " + Name(h.collider.transform) + " at y " + F(L(h.point).y);
                return h.collider.GetComponent<CourseFloor>() != null ? 3 : 2;
            }
            what = "no kill volume under it";
            return 2;
        }

        // A barrier on the edge line at height y: a thin probe from 0.4 m inside the edge to 0.4 m outside it meets a solid.
        static bool Barrier(Edge e, Vector3 p, float y)
        {
            var half = e.AlongX ? new Vector3(.05f, .005f, .4f) : new Vector3(.4f, .005f, .05f);
            foreach (var c in Physics.OverlapBox(W(new Vector3(p.x, y, p.z)), half, frame.rotation, ~0, QueryTriggerInteraction.Ignore))
                if (!Moving(c)) return true;
            return false;
        }

        static void E6Rails()
        {
            float high = (float)R.RailTall - .055f;
            foreach (var edge in RailedEdges())
            {
                int railed = 0, open = 0, beside = 0;
                foreach (float s in Along(edge, .25f))
                {
                    if (edge.Opening(s, .15f)) { open++; continue; }
                    var p = edge.Point(s);
                    if (!edge.Always && Beyond(p + edge.Outward, out _) == 1) { beside++; continue; }
                    railed++;
                    // From the top at this point (p.y: the edge's Top, or up a walking slope its height there - TopTo).
                    bool atFloor = Barrier(edge, p, p.y + .25f), tall = Barrier(edge, p, p.y + high);
                    Expect("E6 rails RailTall high on the regroup platforms' edges over the pit", atFloor && tall,
                           edge.Name + " at " + V(p) + (atFloor ? "" : ", open at the floor") + (tall ? "" : ", lower than " + F(high) + " m"));
                }
                Log("E6 " + edge.Name + ": " + railed + " points over the pit checked, " + open + " in its openings, " + beside + " beside other floor or a wall");
            }
        }

        // The first solid (not a mover's) that Barrier's probe meets on the edge line at height y, or null.
        static Collider BarrierAt(Edge e, Vector3 p, float y)
        {
            var half = e.AlongX ? new Vector3(.05f, .005f, .4f) : new Vector3(.4f, .005f, .05f);
            foreach (var c in Physics.OverlapBox(W(new Vector3(p.x, y, p.z)), half, frame.rotation, ~0, QueryTriggerInteraction.Ignore))
                if (!Moving(c)) return c;
            return null;
        }

        // R928 (v6 4): the walk's cells by RoyalVaultRules.RoofEdgeAt, the whole length of each - the device side closed by the
        // cell's own cabinet or wind wall from the floor to over RailTall (Barrier's probe meets it there, and nothing else
        // first), the other side open (nothing on its edge: E7 and E8 judge the fall); each cell's device the one the Rules'
        // tables give it (DrawerCell and DrawerSide, WindCell and WindSide).
        static void E6Gauntlet()
        {
            float high = (float)R.RailTall - .055f;
            for (int c = 0; c < R.RoofCellCount; c++)
            {
                double z0 = R.RoofCellZ0(c), z1 = R.RoofCellZ1(c), middle = (z0 + z1) / 2;
                int drawer = DrawerOfCell(c), jet = JetOfCell(c);
                Check(R.RoofCellWind[c] ? jet >= 0 && R.WindSide[jet] == R.RoofCellSide[c] && drawer < 0 : drawer >= 0 && R.DrawerSide[drawer] == R.RoofCellSide[c] && jet < 0,
                      "E6 roof cell " + (c + 1) + ": the Rules' device tables do not give it one " + (R.RoofCellWind[c] ? "jet" : "drawer") + " on side " + R.RoofCellSide[c]);
                int closed = 0, open = 0;
                foreach (int side in new[] { R.SideWest, R.SideEast })
                {
                    var edge = Stretch("roof cell " + (c + 1) + (side < 0 ? " W" : " E"), false, R.RoofWalkX + side * R.RoofWalkHalf, z0, z1, R.Roof, side);
                    var kind = R.RoofEdgeAt(middle, side);
                    string device = kind == R.RoofEdge.Cabinet && drawer >= 0 ? N.Cabinet(drawer) : kind == R.RoofEdge.Jet && jet >= 0 ? N.WindWall(jet) : null;
                    Expect("E6 every roof cell has its device on its side and its other side open (RoofEdgeAt)",
                           side == R.RoofCellSide[c] ? kind != R.RoofEdge.Open && kind != R.RoofEdge.Rail : kind == R.RoofEdge.Open, edge.Name + ": " + kind);
                    foreach (float s in Along(edge, .25f))
                    {
                        var p = edge.Point(s);
                        Expect("E6 every roof cell's edges as RoofEdgeAt has them along the whole cell", R.RoofEdgeAt(s, side) == kind, edge.Name + " at z " + F(s) + ": " + R.RoofEdgeAt(s, side));
                        Collider low = BarrierAt(edge, p, p.y + .25f), tall = BarrierAt(edge, p, p.y + high);
                        if (kind == R.RoofEdge.Open)
                        {
                            open++;
                            Expect("E6 every roof cell's open side open (nothing on its edge over the floor)", low == null && tall == null,
                                   edge.Name + " at " + V(p) + ": " + (low != null ? Name(low.transform) : tall != null ? Name(tall.transform) : ""));
                            continue;
                        }
                        closed++;
                        Expect("E6 every roof cell's device side closed by its own cabinet or wind wall from the floor to RailTall",
                               device != null && low != null && tall != null && low.name == device && tall.name == device,
                               edge.Name + " at " + V(p) + ": " + (low != null ? Name(low.transform) : "nothing") + " low, " + (tall != null ? Name(tall.transform) : "nothing") + " high, wanted " + (device ?? "a device"));
                    }
                }
                Log("E6 roof cell " + (c + 1) + " (z " + F(z0) + ".." + F(z1) + "): " + (R.RoofCellWind[c] ? N.WindWall(jet) : drawer >= 0 ? N.Cabinet(drawer) : "nothing") + " on the " +
                    (R.RoofCellSide[c] < 0 ? "west" : "east") + " side, " + closed + " points closed, " + open + " points open");
            }
        }

        // A box collider in the section frame: its middle, its axes (unit) and its size along them.
        struct Frame
        {
            public Vector3 Centre, Right, Up, Forward, Size;

            public Vector3 Axis(int i) => i == 0 ? Right : i == 1 ? Up : Forward;
            public float Along(int i) => i == 0 ? Size.x : i == 1 ? Size.y : Size.z;
        }

        static Frame BoxFrame(BoxCollider box)
        {
            var t = box.transform;
            var scale = YardKit.Abs(t.lossyScale);
            return new Frame
            {
                Centre = L(t.TransformPoint(box.center)), Right = LDir(t.right).normalized, Up = LDir(t.up).normalized, Forward = LDir(t.forward).normalized,
                Size = Vector3.Scale(box.size, scale),
            };
        }

        // Every rail's own box (its cap aside): "RV rail ...", the flat ones and the ramp's sloped ones.
        static List<BoxCollider> Rails() =>
            content.GetComponentsInChildren<BoxCollider>(true).Where(c => !c.isTrigger && c.name.StartsWith("RV rail ") && !c.name.EndsWith(" cap")).ToList();

        // R927 (v5 S-F2): every rail wears one NoClimb ridge cap - a square bar turned 45 degrees about the rail's long axis
        // (along its slope on the ramp), on the middle line of its top, as long as it and RailCapSide a side - so no rail top is
        // a flat path.
        static void E6Caps()
        {
            var rails = Rails();
            var caps = content.GetComponentsInChildren<BoxCollider>(true).Where(c => c.name.EndsWith(" cap")).ToList();
            int capped = 0;
            foreach (var rail in rails)
            {
                string who = Name(rail.transform);
                var mine = caps.Where(c => c.name == N.Cap(rail.name) && c.transform.parent == rail.transform.parent).ToList();
                Expect("E6 every rail wears one ridge cap (S-F2)", mine.Count == 1, who + ": " + mine.Count + " caps");
                if (mine.Count != 1) continue;
                capped++;
                var cap = mine[0];
                Expect("E6 every ridge cap a NoClimb solid", !cap.isTrigger && cap.GetComponent<NoClimbSurface>() != null, Name(cap.transform));
                Frame r = BoxFrame(rail), c = BoxFrame(cap);
                // The rail's long axis: the longer of its two across the floor; the cap's: its longest.
                int railLong = r.Along(0) >= r.Along(2) ? 0 : 2, capLong = c.Size.x >= c.Size.y && c.Size.x >= c.Size.z ? 0 : c.Size.y >= c.Size.z ? 1 : 2;
                Vector3 along = r.Axis(railLong), capAlong = c.Axis(capLong);
                Measure("E6 every ridge cap along its rail's long axis (0.5°)", Vector3.Angle(along, capAlong) > 90f ? 180f - Vector3.Angle(along, capAlong) : Vector3.Angle(along, capAlong),
                        .5, who, "°");
                // Turned 45 degrees about that axis: each of its short axes 45 degrees off the rail's up.
                int capShort = capLong == 0 ? 1 : 0;
                float tilt = Vector3.Angle(c.Axis(capShort), r.Up);
                tilt = Mathf.Min(tilt, 180f - tilt);
                Measure("E6 every ridge cap turned 45° about its rail's long axis (0.5°)", Mathf.Abs(tilt - 45f), .5, who + ": " + F(tilt) + "°", "°");
                var top = r.Centre + r.Up * (r.Size.y * .5f);
                Measure("E6 every ridge cap on the middle line of its rail's top (0.01 m)", (c.Centre - top).magnitude, .01, who + ": " + V(c.Centre) + " against " + V(top));
                Measure("E6 every ridge cap as long as its rail (0.01 m)", Math.Abs(c.Along(capLong) - r.Along(railLong)), .01, who);
                float side0 = c.Along(capShort), side1 = c.Along(3 - capLong - capShort);
                Measure("E6 every rail's ridge cap RailCapSide a side (0.005 m)", Math.Max(Math.Abs(side0 - R.RailCapSide), Math.Abs(side1 - R.RailCapSide)), .005, who);
            }
            foreach (var cap in caps)
                Expect("E6 every ridge cap belongs to a rail", rails.Any(r => N.Cap(r.name) == cap.name && r.transform.parent == cap.transform.parent), Name(cap.transform));
            Log("E6 caps: " + rails.Count + " rails, " + capped + " capped, " + caps.Count + " caps");
        }

        static void E7KillVolumes()
        {
            int pit = 0, beside = 0, lower = 0;
            foreach (var edge in PitEdges())
                foreach (float s in Along(edge, .5f))
                {
                    var p = edge.Point(s) + edge.Outward;
                    int kind = Beyond(p, out string what, out float drop);
                    if (kind == 1) { beside++; continue; }
                    if (edge.Name == ApronSouth)
                    {
                        // R929: the climb's top over its landing, Roof - Gallery (5.6 m) down - a knockdown's fall (LandingImpact
                        // over LandingKnockdown), as the Rules have a punch off the face's top rows: the landing, never the pit.
                        lower++;
                        Expect("E7 off the apron's south edge (the climb's top) the climb landing, Roof - Gallery down (0.05 m)",
                               kind == 3 && what != null && what.Contains(" onto " + N.Landing + " ") && Math.Abs(drop - (R.Roof - R.Gallery)) < .05,
                               edge.Name + " at " + V(p) + ": " + what);
                        continue;
                    }
                    if (kind == 3)
                    {
                        // Off it onto a lower floor that is walked on: on its feet (RoyalVaultRules.LandingImpact, the Core test's).
                        lower++;
                        Measure("E7 a fall off an edge onto a lower floor lands on its feet (LandingImpact under LandingKnockdown)", R.LandingImpact(drop), R.LandingKnockdown,
                                edge.Name + " at " + V(p) + ": " + what, " m/s");
                        continue;
                    }
                    pit++;
                    Expect("E7 a kill volume under 1 m off every floor's edge over the pit", kind == 0, edge.Name + " at " + V(p) + ": " + what);
                }
            for (int k = 1; k <= R.TowerCount; k++)
                for (int side = -1; side <= 1; side += 2)
                {
                    string name = N.Coin(k, side);
                    var stack = NamedCollider(name);
                    if (stack == null) continue;   // E4 says so
                    var b = SectionBox(stack);
                    float r = b.extents.x + 1f;
                    for (int a = 0; a < 24; a++)
                    {
                        float angle = a * 15f * Mathf.Deg2Rad;
                        var p = new Vector3(b.center.x + r * Mathf.Cos(angle), b.max.y, b.center.z + r * Mathf.Sin(angle));
                        int kind = Beyond(p, out string what);
                        if (kind == 1) { beside++; continue; }
                        pit++;
                        Expect("E7 a kill volume under 1 m off every coin stack", kind == 0, name + " at " + V(p) + ": " + what);
                    }
                }
            // R928 (v6 3, 5): round each moving deck as off a stack - the bridge's coins, the scales' pans level and at their four
            // diagonal extremes - at its top, 1 m out: the pit (or a lower floor walked on, landed on the feet), never a solid on
            // the way down.
            int moving = 0;
            for (int i = 0; i < R.BridgeCoinCount; i++)
            {
                var root = content.Find(N.BridgeCoin(i));
                var deck = root != null ? Part(root, N.BridgeCoinDeck) : null;
                if (deck == null) { Check(false, "E7 no " + N.BridgeCoin(i) + " deck"); continue; }
                moving += RoundDeck(N.BridgeCoin(i), deck, ref pit, ref beside, ref lower);
            }
            foreach (var pose in ScalePoses)
                PosedMany(PanMoves(pose), () =>
                {
                    foreach (int row in Rows)
                        foreach (int column in Columns)
                        {
                            var pan = PanRoot(column, row);
                            var deck = pan != null ? Part(pan, N.ScalePanDeck) : null;
                            if (deck == null) { Check(false, "E7 no " + N.ScalePan(column, row) + " deck"); continue; }
                            moving += RoundDeck(N.ScalePan(column, row) + " (" + PoseName(pose) + ")", deck, ref pit, ref beside, ref lower);
                        }
                });
            // Nothing solid in the pit but the walls - the hall's, the mint hall's, the door wall's foot, the board's shaft and the
            // runout's - and the posts the hammers' axles and the scales' yoke stand on (all from the pit's depth); the deep vault
            // is pictures under DressingTop (spec v3 1).
            foreach (var c in content.GetComponentsInChildren<Collider>(true))
            {
                if (c.isTrigger) continue;
                var b = SectionBox(c);
                if (b.min.y < R.KillY1 - .01) Expect("E7 nothing solid in the pit but the walls and the posts", PitWall(c.name), Name(c.transform) + " down to y " + F(b.min.y));
            }
            int deep = 0;
            foreach (var r in content.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.name.StartsWith("RV deep ") && !r.name.StartsWith("RV pier ")) continue;
                deep++;
                float top = SectionBoxOf(r).max.y;
                Expect("E7 the deep vault's pictures under DressingTop, without colliders", top <= R.DressingTop + .01 && r.GetComponent<Collider>() == null,
                       Name(r.transform) + " up to y " + F(top));
            }
            // R928 (v6 1): the kill volumes where the Rules have them - the pit's under the hall and on under the mint hall to the
            // board, the board's own right under its tiles, and the one far below that catches what gets past them.
            KillBox("RV kill volume (pit)", Box(P(R.HallX0, R.KillY0, R.KillZ0), P(R.HallX1, R.KillY1, R.KillZ1)), true);
            KillBox("RV kill volume (board)", Box(P(R.BoardX0, R.BoardKillY0, R.BoardZ0), P(R.BoardX1, R.BoardKillY1, R.BoardZ1)), true);
            KillBox("RV kill volume (far below)", Box(P(R.HallX0, R.CatchY0, 0), P(R.HallX1, R.PitBottom, R.ExitZ)), false);
            Log("E7: " + pit + " points 1 m off floor, stack and deck edges over the pit (" + moving + " of them round the moving decks), " + lower + " over a lower floor, " +
                beside + " beside other floor or a wall; " + deep + " deep-vault pictures");
        }

        // A kill volume's box (section frame) the Rules' (`exact`), or at least over it (the one far below: its y the Rules', its
        // footprint the hall's and the corridor's and more).
        static void KillBox(string name, Bounds want, bool exact)
        {
            var found = Named(name).Select(t => t.GetComponent<BoxCollider>()).Where(c => c != null && c.isTrigger && c.GetComponent<KillVolume>() != null).ToList();
            Check(found.Count == 1, "E7 " + found.Count + " kill volumes named " + name + " (one wanted)");
            if (found.Count != 1) return;
            var b = SectionBox(found[0]);
            double off = exact ? BoxOff(b, want)
                               : Math.Max(Math.Max(Math.Abs(b.min.y - want.min.y), Math.Abs(b.max.y - want.max.y)),
                                          Math.Max(Math.Max(b.min.x - want.min.x, want.max.x - b.max.x), Math.Max(b.min.z - want.min.z, want.max.z - b.max.z)));
            Measure("E7 the kill volumes where the Rules have them (0.02 m)", off, .02, name + " " + V(b.min) + ".." + V(b.max) + ", wanted " + V(want.min) + ".." + V(want.max));
        }

        // The solids that stand from the pit's bottom: the hall's walls, the mint hall's, the door wall's foot, the board's shaft
        // and the runout's walls, the hammers' posts and the scales' post.
        static bool PitWall(string name) =>
            name.StartsWith("RV wall ") || name.StartsWith("RV mint wall ") || name == "RV door wall foot" || name.StartsWith("RV board wall ") ||
            name.StartsWith("RV board shaft ") || name.StartsWith("RV runout wall ") || name.StartsWith("RV hammer post ") || name == N.ScalePost ||
            name.StartsWith("RV fall floor ");

        // One point 1 m off a moving deck's edge (E7's judgement); the number of points judged.
        static void OffDeck(string name, Vector3 p, ref int pit, ref int beside, ref int lower)
        {
            int kind = Beyond(p, out string what, out float drop);
            if (kind == 1) { beside++; return; }
            if (kind == 3)
            {
                lower++;
                Measure("E7 a fall off an edge onto a lower floor lands on its feet (LandingImpact under LandingKnockdown)", R.LandingImpact(drop), R.LandingKnockdown,
                        name + " at " + V(p) + ": " + what, " m/s");
                return;
            }
            pit++;
            Expect("E7 a kill volume under 1 m off every moving deck's edge (the bridge's coins, the scales' pans level and at their extremes)", kind == 0, name + " at " + V(p) + ": " + what);
        }

        // Round a round deck (its collider's box: a bridge coin, a scale pan), 1 m out, every 15 degrees.
        static int RoundDeck(string name, Collider deck, ref int pit, ref int beside, ref int lower)
        {
            var b = SectionBox(deck);
            float r = Mathf.Max(b.extents.x, b.extents.z) + 1f;
            for (int a = 0; a < 24; a++)
            {
                float angle = a * 15f * Mathf.Deg2Rad;
                OffDeck(name, new Vector3(b.center.x + r * Mathf.Cos(angle), b.max.y, b.center.z + r * Mathf.Sin(angle)), ref pit, ref beside, ref lower);
            }
            return 24;
        }

        // ------------------------------------------------------------------ E7 the pits' kill volumes (v6)

        // R928 (v6 1, 5, 6): the open pit round the great scales' pans (the chasm: every point over it the pit's kill volume's or
        // over a pan or the post) and the mint hall's pits beside the ramp are the pit's kill volume's, with nothing solid on
        // the way down; the board with every tile open (its tiles hang in the west BoardTileThick of their squares) is its own
        // kill volume's - a quick respawn at CP7, not a fall to the pit - and nothing stands in its shaft between the tiles and
        // that volume.
        static void E7Coverage()
        {
            int chasm = 0, overDeck = 0;
            for (double x = R.HallX0 + .5; x < R.HallX1; x += 1)
                for (double z = R.ChasmZ0 + .5; z < R.ChasmZ1; z += 1)
                {
                    var p = P(x, R.Terrace, z);
                    int kind = Beyond(p, out string what);
                    if (kind == 1) { overDeck++; continue; }
                    chasm++;
                    Expect("E7 the chasm's open pit round the pans over the pit's kill volume, nothing solid on the way down", kind == 0, V(p) + ": " + what);
                }
            int mint = 0;
            for (double z = R.RampZ0 + .5; z < R.RampZ1; z += 1)
                foreach (int side in new[] { -1, 1 })
                    foreach (double x in new[] { (R.RampX1 + R.RailThick + R.MintHallHalf) / 2, R.MintHallHalf - .5 })
                    {
                        var p = P(side * x, R.RollProfile(R.RampRollProfileZ, R.RampRollProfileY, z), z);
                        mint++;
                        Expect("E7 the mint hall's pits beside the ramp over the pit's kill volume", Beyond(p, out string what) == 0, V(p) + ": " + (what ?? "beside something"));
                    }
            // The board, every tile open.
            var tiles = new List<Transform>();
            for (int file = 1; file <= R.BoardFiles; file++)
                for (int rank = 2; rank < R.BoardRanks; rank++)
                {
                    var tile = content.Find(N.BoardTile(file, rank));
                    if (tile != null) tiles.Add(tile);
                }
            Check(tiles.Count == R.BoardFiles * (R.BoardRanks - 2), "E7 " + tiles.Count + " board tiles (" + R.BoardFiles * (R.BoardRanks - 2) + " wanted)");
            int board = 0;
            PosedAll(tiles, Quaternion.AngleAxis(-(float)R.BoardTileDegrees, Vector3.forward), () =>
            {
                for (int file = 1; file <= R.BoardFiles; file++)
                    for (int rank = 2; rank < R.BoardRanks; rank++)
                    {
                        double x = R.BoardSquareX(file), z = R.BoardSquareZ(rank), half = R.BoardSquare / 2 - R.BodyHalf - .05;
                        // East of the hanging tile: the square's middle and its east half; along z its middle and both sides.
                        foreach (double dx in new[] { 0, half })
                            foreach (double dz in new[] { -half, 0, half })
                            {
                                board++;
                                var p = P(x + dx, R.Finale, z + dz);
                                string volume = FirstKillVolume(p, out string what);
                                Expect("E7 under every open tile the board's own kill volume, nothing solid on the way down", volume == "RV kill volume (board)",
                                       N.BoardTile(file, rank) + " open, at " + V(p) + ": " + (volume ?? what ?? "nothing"));
                            }
                    }
            });
            var shaft = Solids(P((R.BoardX0 + R.BoardX1) / 2, (R.BoardKillY1 + R.Finale - R.BoardTileThick) / 2, (R.BoardZ0 + R.BoardZ1) / 2),
                               P((R.BoardX1 - R.BoardX0) / 2 - .05, (R.Finale - R.BoardTileThick - R.BoardKillY1) / 2 - .05, R.BoardSquare * (R.BoardRanks - 2) / 2 - .05));
            Check(shaft.Count == 0, "E7 solids in the board's shaft between its tiles and its kill volume: " + string.Join(", ", shaft));
            Log("E7 coverage: " + chasm + " points over the chasm's pit (" + overDeck + " over a pan, the post or a ledge), " + mint + " in the mint hall's pits, " + board +
                " under the board's open tiles");
        }

        // The name of the first kill volume straight down from a point 1 m over `at` (section frame) with nothing solid but a
        // moving part's on the way, or null (`what` says why).
        static string FirstKillVolume(Vector3 at, out string what)
        {
            what = null;
            var hits = Physics.RaycastAll(W(at + Vector3.up), -frame.up, 90f, ~0, QueryTriggerInteraction.Collide);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (h.collider.isTrigger)
                {
                    if (h.collider.GetComponent<KillVolume>() != null) return h.collider.name;
                    continue;
                }
                if (Moving(h.collider)) continue;
                what = "meets " + Name(h.collider.transform) + " at y " + F(L(h.point).y);
                return null;
            }
            what = "no kill volume under it";
            return null;
        }

        // ------------------------------------------------------------------ E8 the machines as built (v6)

        // R928 (v6 4): a pawn leaving a roof cell's open edge - its body just past the edge, walking off, or thrown off by the
        // cell's device: a drawer's shell at its full push and lift (the builder's, read off the shell), a jet's wind at
        // WindDrift x WindAirScale - falling under the Pawn Rush gravity must end in the pit's kill volume, meeting nothing on
        // the way. Its body clear of the joints' rails at the cell's ends (a body within BodyHalf of a cell's end meets a joint
        // rail's end as it goes: that is the bots' to judge).
        static void E8Sweeps()
        {
            var shell = Named(N.Hit(N.RoofDrawer(0))).Select(t => t.GetComponent<YardImpact>()).FirstOrDefault(i => i != null);
            Check(shell != null, "E8 no " + N.Hit(N.RoofDrawer(0)));
            float push = shell != null ? shell.maxPush : (float)R.SprintSpeed, lift = shell != null ? shell.lift : 0f, wind = (float)(R.WindDrift * R.WindAirScale);
            int pit = 0, cases = 0;
            const float dt = .01f;
            float radius = (float)R.BodyHalf;
            for (int c = 0; c < R.RoofCellCount; c++)
            {
                int side = -R.RoofCellSide[c];   // the open edge's
                bool blown = R.RoofCellWind[c];
                var speeds = new[] { .5f, (float)R.RunSpeed, blown ? wind : push };
                for (double z = R.RoofCellZ0(c) + R.BodyHalf + .05; z <= R.RoofCellZ1(c) - R.BodyHalf - .05 + 1e-6; z += .25)
                    for (int si = 0; si < speeds.Length; si++)
                    {
                        cases++;
                        bool thrown = si == speeds.Length - 1;
                        var p = P(R.RoofWalkX + side * (R.RoofWalkHalf + R.BodyHalf + .01), R.Roof + radius + .05, z);
                        var v = new Vector3(side * speeds[si], thrown && !blown ? lift : 0f, 0f);
                        string fail = null;
                        bool done = false;
                        for (int k = 0; k < 800 && !done; k++)
                        {
                            float g = (float)(v.y > 0f ? R.RiseGravity : R.FallGravity);
                            var next = p + v * dt + Vector3.down * (.5f * g * dt * dt);
                            var d = next - p;
                            var hits = Physics.SphereCastAll(W(p), radius, frame.TransformDirection(d.normalized), d.magnitude, ~0, QueryTriggerInteraction.Collide);
                            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                            foreach (var h in hits)
                            {
                                if (h.collider.isTrigger)
                                {
                                    if (h.collider.GetComponent<KillVolume>() == null) continue;
                                    done = true;
                                    if (h.collider.name == "RV kill volume (pit)") pit++;
                                    else fail = "falls into " + h.collider.name;
                                    break;
                                }
                                if (Moving(h.collider)) continue;
                                fail = (Mathf.Abs(LDir(h.normal).y) < .3f ? "meets " : "lands on ") + Name(h.collider.transform) + " at " + V(L(h.point));
                                done = true;
                                break;
                            }
                            if (done) continue;
                            p = next;
                            v += Vector3.down * (g * dt);
                        }
                        if (!done) fail = "still falling after 8 s";
                        Expect("E8 a pawn swept, blown or walking off a roof cell's open edge falls into the pit's kill volume", fail == null,
                               "cell " + (c + 1) + " z " + F(z) + ", " + F(speeds[si]) + " m/s " + (side < 0 ? "west" : "east") + ": " + fail);
                    }
            }
            Log("E8: off every roof cell's open edge at 0.5, " + F(R.RunSpeed) + " m/s and the device's throw (the drawer's push " + F(push) + " m/s with its lift " + F(lift) +
                " m/s, the wind's " + F(wind) + " m/s): " + cases + " falls, " + pit + " into the pit's kill volume");
        }

        // R928 (v6 2, V14'): each gem - its VaultMover root on the Rules' pivot; its one solid the stone, a convex NoClimb mesh
        // drawn as it is solid, its middle GemShaft under the pivot, filling the Rules' box GemWide x GemTall x GemDeep (its
        // vertices' box that box: spec v6 2, at most 0.6 m deep along the way); its one shell the same mesh grown GemShellBeyond
        // past that box on every side; its judging plate (the shell's YardImpact.solid) a thin trigger across the swing through
        // the stone's middle, over the shell's height and depth.
        static void E8Gems()
        {
            for (int i = 0; i < R.GemCount; i++)
            {
                string who = N.Gem(i);
                var root = content.Find(who);
                if (root == null) { Check(false, "E8 no " + who); continue; }
                Measure("E8 every gem's pivot where the Rules have it (0.02 m)", (L(root.position) - P(R.GemPivotX, R.GemPivotY(i), R.GemPivotZ(i))).magnitude, .02, who);
                Expect("E8 every gem swings on a VaultMover of its own", root.GetComponent<VaultMover>() != null, who);
                var stone = root.Find(N.GemStone);
                var solid = stone != null ? stone.GetComponent<MeshCollider>() : null;
                Check(solid != null && solid.convex && !solid.isTrigger && solid.sharedMesh != null && solid.GetComponent<NoClimbSurface>() != null,
                      "E8 " + who + " has no convex NoClimb solid " + N.GemStone);
                if (solid == null || solid.sharedMesh == null) continue;
                var filter = stone.GetComponent<MeshFilter>();
                Expect("E8 every gem's stone drawn as it is solid (its picture's mesh its collider's)", filter != null && filter.sharedMesh == solid.sharedMesh, who);
                var box = MeshBox(root, stone, solid.sharedMesh);
                var want = new Bounds(new Vector3(0f, -(float)R.GemShaft, 0f), P(R.GemWide[i], R.GemTall[i], R.GemDeep));
                Measure("E8 every gem's stone filling the Rules' box GemWide x GemTall x GemDeep, GemShaft under the pivot (0.01 m)", BoxOff(box, want), .01,
                        who + ": " + V(box.min) + ".." + V(box.max) + " in its root's frame");
                var shells = root.GetComponentsInChildren<YardImpact>(true);
                Check(shells.Length == 1, "E8 " + who + " has " + shells.Length + " shells (one wanted)");
                if (shells.Length != 1) continue;
                var reach = shells[0].GetComponent<MeshCollider>();
                Check(reach != null && reach.isTrigger && reach.convex && reach.sharedMesh == solid.sharedMesh, "E8 " + who + "'s shell is not the stone's mesh as a convex trigger");
                if (reach != null && reach.sharedMesh != null)
                {
                    var grown = new Bounds(want.center, want.size + Vector3.one * (float)(2 * R.GemShellBeyond));
                    var shellBox = MeshBox(root, reach.transform, reach.sharedMesh);
                    Measure("E8 every gem's shell GemShellBeyond past the Rules' box on every side (0.01 m)", BoxOff(shellBox, grown), .01, who + ": " + V(shellBox.min) + ".." + V(shellBox.max));
                }
                var plate = shells[0].solid;
                Check(plate != null && plate.isTrigger, "E8 " + who + "'s shell judges by no trigger plate (YardImpact.solid)");
                if (plate == null) continue;
                var pb = LocalBox(root, plate);
                Expect("E8 every gem's judging plate a thin trigger across the swing through the stone's middle, over the shell's height and depth",
                       pb.size.x <= .05f && Mathf.Abs(pb.center.x) <= .01f && Mathf.Abs(pb.center.y + (float)R.GemShaft) <= .01f && Mathf.Abs(pb.center.z) <= .01f &&
                       pb.size.y >= R.GemTall[i] + 2 * R.GemShellBeyond && pb.size.z >= R.GemDeep + 2 * R.GemShellBeyond,
                       who + ": " + V(pb.min) + ".." + V(pb.max) + " in its root's frame");
            }
            Log("E8: " + R.GemCount + " gems' stones, shells and plates against GemWide, GemTall, GemDeep and GemShellBeyond");
        }

        // R928 (v6 3): each bridge coin's root on its top's middle (BridgeCoinX, Gallery, BridgeCoinZ), turning on a VaultMover of
        // its own, its deck BridgeCoinDiameter round and BridgeCoinThick deep under it; each hammer's axle over its seam
        // (HammerAxleZ is BridgeSeamZ) HammerAxleAbove over the coins, its head HammerAcross x (HammerOuter - HammerInner) x
        // HammerAlong hanging across the seam's crossing; its posts a body's width and more clear of every coin's rim.
        static void E8Bridge()
        {
            double round = Sagitta(R.BridgeCoinDiameter), r = R.BridgeCoinDiameter / 2;
            for (int i = 0; i < R.BridgeCoinCount; i++)
            {
                string who = N.BridgeCoin(i);
                var root = content.Find(who);
                var deck = root != null ? Part(root, N.BridgeCoinDeck) : null;
                if (deck == null) { Check(false, "E8 no " + who + " with its deck"); continue; }
                var b = SectionBox(deck);
                Measure("E8 every bridge coin's root on its top's middle where the Rules have it (0.02 m)", (L(root.position) - P(R.BridgeCoinX, R.Gallery, R.BridgeCoinZ(i))).magnitude, .02, who);
                Measure("E8 every bridge coin's deck BridgeCoinDiameter round (its polygon allowed for), BridgeCoinThick deep, its top at Gallery (0.02 m)",
                        Math.Max(Math.Max(Math.Max(0, Math.Abs(b.size.x - R.BridgeCoinDiameter) - 2 * round), Math.Max(0, Math.Abs(b.size.z - R.BridgeCoinDiameter) - 2 * round)),
                                 Math.Max(Math.Abs(b.size.y - R.BridgeCoinThick), Math.Abs(b.max.y - R.Gallery))), .02, who + " " + V(b.min) + ".." + V(b.max));
                var mover = root.GetComponent<VaultMover>();
                Expect("E8 every bridge coin turns on a VaultMover of its own", mover != null, who);
                if (mover != null) CoinRule(mover, i, who);
                CoinRepeats(root, who);
            }
            for (int i = 0; i < R.HammerAxleZ.Length; i++)
            {
                string who = N.Hammer(i);
                var root = content.Find(who);
                if (root == null) { Check(false, "E8 no " + who); continue; }
                Measure("E8 every hammer's axle over its seam (HammerAxleZ = BridgeSeamZ), HammerAxleAbove over the coins (0.02 m)",
                        (L(root.position) - P(R.HammerAxleX, R.Gallery + R.HammerAxleAbove, R.BridgeSeamZ(i))).magnitude, .02, who + " at " + V(L(root.position)));
                if (Part(root, N.HammerHead) is BoxCollider head)
                {
                    var f = BoxFrame(head);
                    var hb = SectionBox(head);
                    Measure("E8 every hammer head HammerAcross x (HammerOuter - HammerInner) x HammerAlong, hanging (HammerInner..HammerOuter under the axle) (0.02 m)",
                            Math.Max(Math.Max(Math.Abs(f.Size.x - R.HammerAcross), Math.Abs(f.Size.y - (R.HammerOuter - R.HammerInner))),
                                     Math.Max(Math.Abs(f.Size.z - R.HammerAlong), Math.Abs(hb.min.y - (R.Gallery + R.HammerAxleAbove - R.HammerOuter)))), .02, who);
                    Expect("E8 every hammer head hangs across the seam's whole crossing (BridgeCrossHalf either side)", hb.min.x <= R.BridgeCoinX - R.BridgeCrossHalf &&
                           hb.max.x >= R.BridgeCoinX + R.BridgeCrossHalf && hb.min.z <= R.HammerAxleZ[i] && hb.max.z >= R.HammerAxleZ[i], who + " " + V(hb.min) + ".." + V(hb.max));
                }
                else Check(false, "E8 " + who + " has no box head");
                foreach (string end in new[] { " W", " E" })
                {
                    var post = NamedCollider("RV hammer post " + (i + 1) + end);
                    if (post == null) { Check(false, "E8 no RV hammer post " + (i + 1) + end); continue; }
                    var pb = SectionBox(post);
                    double clear = double.MaxValue;
                    for (int c = 0; c < R.BridgeCoinCount; c++)
                    {
                        double dx = Math.Max(0, Math.Max(pb.min.x - R.BridgeCoinX, R.BridgeCoinX - pb.max.x)), dz = Math.Max(0, Math.Max(pb.min.z - R.BridgeCoinZ(c), R.BridgeCoinZ(c) - pb.max.z));
                        clear = Math.Min(clear, Math.Sqrt(dx * dx + dz * dz) - r);
                    }
                    Measure("E8 every hammer post a body's width and more clear of every coin's rim", clear, 2 * R.BodyHalf, "RV hammer post " + (i + 1) + end, " m", true);
                }
            }
            Log("E8: " + R.BridgeCoinCount + " bridge coins and " + R.HammerAxleZ.Length + " hammers over their seams");
        }

        // R929: coin i's mover runs its own coin's rule - about +y, no slide, its turn BridgeCoinAngle(i) and its cut
        // BridgeCoinCut(i) (VaultMover's cuts, read back) at RuleSamples clock times RuleStep apart from T0, over several of the
        // coins' slots and across their edges (the step pairs that cross one counted).
        const int RuleSamples = 400;
        const double RuleStep = .137;

        static void CoinRule(VaultMover mover, int i, string who)
        {
            var cut = MoverCuts(mover);
            Expect("E8 every bridge coin's mover turns about +y and does not slide", Vector3.Angle(LDir(mover.transform.TransformDirection(mover.Axis)), Vector3.up) < .1f &&
                   mover.Travel.sqrMagnitude < 1e-12f, who + ": axis " + V(mover.Axis) + ", travel " + V(mover.Travel));
            Expect("E8 every bridge coin's mover cuts (BridgeCoinCut)", cut != null, who);
            double worst = 0;
            int cuts = 0, wrong = 0;
            for (int k = 0; k < RuleSamples; k++)
            {
                double t = T0 + k * RuleStep;
                worst = Math.Max(worst, Math.Abs(Mathf.DeltaAngle((float)mover.DegreesAt(t), (float)R.BridgeCoinAngle(i, t))));
                bool want = R.BridgeCoinCut(i, t, t + RuleStep);
                if (want) cuts++;
                if (cut != null && cut(t, t + RuleStep) != want) wrong++;
            }
            Measure("E8 every bridge coin's mover turns by its own coin's BridgeCoinAngle (0.01°)", worst, .01, who + " over " + RuleSamples + " clock times", "°");
            Expect("E8 every bridge coin's mover cuts exactly where its own coin's BridgeCoinCut does", cut != null && wrong == 0 && cuts > 0,
                   who + ": " + wrong + " of " + RuleSamples + " steps wrong, " + cuts + " slot edges crossed");
        }

        // R929 (V13): the climb face as built - every cell's drawer a VaultMover root on its front's middle (ClimbFileX, the
        // row's middle, ClimbFaceFrontZ + ClimbPlate / 2), sliding ClimbDrawerTravel toward -z by its own cell's ClimbCellOut
        // (RuleSamples times RuleStep apart, through its punches) and never cutting; its front the cell (ClimbFileWide by the
        // row's height by ClimbPlate, its face at ClimbFaceFrontZ), its NoClimb body ClimbDrawerBodyDeep deep behind it; its
        // punch its own cell's (VaultDrawerPunch File and Row) - the 35 fronts side by side and one over another fill the face,
        // FaceX0..FaceX1 by FaceFoot..FaceTop.
        static void E8Climb()
        {
            int built = 0, punched = 0;
            for (int f = 0; f < R.ClimbFiles; f++)
                for (int r = 0; r < R.ClimbRows; r++)
                {
                    string who = N.ClimbDrawer(f, r);
                    var root = content.Find(who);
                    var mover = root != null ? root.GetComponent<VaultMover>() : null;
                    if (mover == null) { Check(false, "E8 no " + who + " with its VaultMover"); continue; }
                    built++;
                    double y0 = R.ClimbCellY0(r), y1 = R.ClimbCellY1(r);
                    Measure("E8 every face drawer's root on its cell's front middle (0.005 m)",
                            (L(root.position) - P(R.ClimbFileX(f), (y0 + y1) / 2, R.ClimbFaceFrontZ + R.ClimbPlate / 2)).magnitude, .005, who + " at " + V(L(root.position)));
                    Expect("E8 every face drawer slides ClimbDrawerTravel toward -z, turns not and never cuts",
                           (LDir(root.TransformDirection(mover.Travel)) - new Vector3(0f, 0f, -(float)R.ClimbDrawerTravel)).magnitude < 1e-4f && mover.Axis == Vector3.zero &&
                           MoverCuts(mover) == null, who + ": travel " + V(mover.Travel));
                    double worst = 0;
                    for (int k = 0; k < RuleSamples; k++)
                    {
                        double t = T0 + k * RuleStep, want = R.ClimbCellOut(f, r, t);
                        if (want > 0) punched++;
                        worst = Math.Max(worst, Math.Abs(mover.AlongAt(t) - want));
                    }
                    Measure("E8 every face drawer moves by its own cell's ClimbCellOut (0.0001)", worst, 1e-4, who + " over " + RuleSamples + " clock times", "");
                    var front = NamedCollider(N.ClimbDrawerFront(f, r));
                    var body = NamedCollider(N.ClimbDrawerBody(f, r));
                    if (front != null)
                        Measure("E8 every face drawer's front its cell, ClimbPlate thick, its face at ClimbFaceFrontZ (0.005 m)",
                                BoxOff(SectionBox(front), Box(P(R.ClimbFileX(f) - R.ClimbFileWide / 2, y0, R.ClimbFaceFrontZ), P(R.ClimbFileX(f) + R.ClimbFileWide / 2, y1, R.FaceZ))),
                                .005, N.ClimbDrawerFront(f, r));
                    if (body != null)
                        Measure("E8 every face drawer's body behind its front, ClimbDrawerBodyDeep deep (0.005 m)",
                                BoxOff(SectionBox(body), Box(P(R.ClimbFileX(f) - R.ClimbFileWide / 2, y0, R.FaceZ), P(R.ClimbFileX(f) + R.ClimbFileWide / 2, y1, R.FaceZ + R.ClimbDrawerBodyDeep))),
                                .005, N.ClimbDrawerBody(f, r));
                    Check(front != null && body != null, "E8 " + who + " lacks its front or its body");
                    var punch = root.GetComponentInChildren<VaultDrawerPunch>(true);
                    Expect("E8 every face drawer's punch runs its own cell (VaultDrawerPunch File and Row)", punch != null && punch.File == f && punch.Row == r,
                           who + (punch != null ? ": file " + punch.File + ", row " + punch.Row : ": no punch"));
                }
            Check(built == FaceCells, "E8 " + built + " face drawers (" + FaceCells + " wanted: ClimbFiles x ClimbRows)");
            Check(punched > 0, "E8 no face drawer out at any of the " + RuleSamples + " clock times read");
            Check(Math.Abs(R.ClimbCellY0(R.ClimbRows) - R.FaceTop) < 1e-9 && Math.Abs(R.ClimbCellY0(0) - R.FaceFoot) < 1e-9 && Math.Abs(R.FaceTop - R.Roof) < 1e-9,
                  "E8 the Rules' rows do not run from FaceFoot to FaceTop (the roof)");
            Log("E8 climb face: " + built + " drawers, " + R.ClimbFiles + " files x " + R.ClimbRows + " rows of " + F(R.ClimbCellTall) + " m from y " + F(R.FaceFoot) + " to " +
                F(R.FaceTop) + ", " + punched + " drawer-times out of " + built * RuleSamples + " read");
        }

        // R929 (the user's gold coins): a bridge coin's look and deck repeat every BridgeStep (45°) about its axis, so the cut at
        // a slot's edge (BridgeCoinCut: the coin set back by a multiple of 45° while it stands still) shows nothing - every kind
        // of picture riding it off the axis (its reeds, beads, rays, gear teeth, rim segments, by name less a ring's segment
        // number) counted in multiples of 360 / BridgeStep, every such picture with a twin of its kind BridgeStep round the axis
        // (0.01 m), and its deck's collider the same round turned BridgeStep (every vertex on another, 1 mm).
        static void CoinRepeats(Transform root, string who)
        {
            int fold = (int)Math.Round(360 / R.BridgeStep);
            var turn = Quaternion.AngleAxis((float)R.BridgeStep, Vector3.up);
            var parts = root.GetComponentsInChildren<Renderer>(true).Where(r => r.GetComponent<TextMesh>() == null)
                            .Select(r => new KeyValuePair<string, Vector3>(Stem(r.name), root.InverseTransformPoint(r.bounds.center))).ToList();
            foreach (var kind in parts.GroupBy(p => p.Key))
            {
                bool central = kind.All(p => new Vector2(p.Value.x, p.Value.z).magnitude < .01f);
                Expect("E8 every bridge coin's repeated pictures counted in multiples of 360 / BridgeStep", central || kind.Count() % fold == 0,
                       who + ": " + kind.Count() + " \"" + kind.Key + "\" (multiples of " + fold + " wanted)");
            }
            int lonely = 0;
            string first = "";
            foreach (var p in parts)
            {
                var twin = turn * p.Value;
                if (parts.Any(q => q.Key == p.Key && (q.Value - twin).magnitude < .01f)) continue;
                if (lonely++ == 0) first = p.Key + " at " + V(p.Value);
            }
            Expect("E8 every picture riding a bridge coin has a twin of its kind BridgeStep round its axis (its look repeats every 45°)", lonely == 0,
                   who + ": " + parts.Count + " pictures, " + lonely + " without a twin" + (lonely > 0 ? ", the first " + first : ""));
            var deck = Part(root, N.BridgeCoinDeck) as MeshCollider;
            var mesh = deck != null ? deck.sharedMesh : null;
            if (mesh == null) { Check(false, "E8 " + who + "'s deck has no round mesh collider"); return; }
            // R929: within 1 cm (the first run read 80 of 390 vertices more than 1 mm off a 96-sided deck that repeats exactly every
            // 45 deg on paper; a cut that moves the round under a rider by less than 1 cm cannot be felt). The worst is reported.
            var points = mesh.vertices.Select(v => root.InverseTransformPoint(deck.transform.TransformPoint(v))).ToList();
            float worst = points.Max(v => Mathf.Sqrt(points.Min(q => (q - turn * v).sqrMagnitude)));
            Measure("E8 every bridge coin's deck the same round turned BridgeStep (its collider's every vertex near another, 0.01 m)", worst, .01,
                    who + ": " + points.Count + " vertices");
        }

        // A name less a ring segment's trailing number (YardKit.Ring names its segments "<name> <i>").
        static string Stem(string name)
        {
            int i = name.Length;
            while (i > 0 && char.IsDigit(name[i - 1])) i--;
            return i < name.Length && i > 1 && name[i - 1] == ' ' ? name.Substring(0, i - 1) : name;
        }

        // R928 (v6 4): the gauntlet as built - each cabinet CabinetDeep out from the walk's edge on its drawer's side, CabinetTall
        // over the walk, its cell long; each drawer's box DrawerLong long on its cell's middle, in its cabinet with its face on
        // the walk's edge at rest (DrawerFaceX at DrawerOut 0) and, moved DrawerTravel as its VaultMover moves it at DrawerOut 1,
        // its face on the walk's far, open edge, never past it, the box over the walk's whole width; each wind wall WindWallThick
        // out from the walk's edge on its jet's side, WindWallTall over the walk, its cell long; each wind box the cell by the
        // walk's width by WindBoxTall from the walk's top, its VaultWindJet running its own jet and blowing along WindDirection.
        static void E8Gauntlet()
        {
            for (int i = 0; i < R.DrawerZ.Length; i++)
            {
                int side = R.DrawerSide[i], cell = R.DrawerCell[i];
                double edge = R.RoofWalkX + side * R.RoofWalkHalf, far = R.RoofWalkX - side * R.RoofWalkHalf, back = edge + side * R.CabinetDeep;
                double z0 = R.RoofCellZ0(cell), z1 = R.RoofCellZ1(cell);
                string who = N.RoofDrawer(i);
                var cabinet = NamedCollider(N.Cabinet(i));
                if (cabinet != null)
                    Measure("E8 every cabinet CabinetDeep out from the walk's edge on its drawer's side, CabinetTall over the walk, its cell long (0.02 m)",
                            BoxOff(SectionBox(cabinet), Box(P(Math.Min(edge, back), R.Roof, z0), P(Math.Max(edge, back), R.Roof + R.CabinetTall, z1))), .02,
                            N.Cabinet(i) + " " + V(SectionBox(cabinet).min) + ".." + V(SectionBox(cabinet).max));
                else Check(false, "E8 no " + N.Cabinet(i));
                Measure("E8 every roof drawer on its cell's middle (DrawerZ)", Math.Abs(R.DrawerZ[i] - (z0 + z1) / 2), .001, who);
                var root = content.Find(who);
                var box = root != null ? Part(root, N.RoofDrawerBox) : null;
                if (box == null) { Check(false, "E8 no " + who + " with its box"); continue; }
                var rest = SectionBox(box);
                Measure("E8 every roof drawer in: its face on the walk's edge on its cabinet's side (DrawerFaceX at rest), DrawerLong long on its cell's middle (0.02 m)",
                        Math.Max(Math.Abs((side > 0 ? rest.min.x : rest.max.x) - edge), Math.Max(Math.Abs(rest.size.z - R.DrawerLong), Math.Abs(rest.center.z - R.DrawerZ[i]))), .02,
                        who + " " + V(rest.min) + ".." + V(rest.max));
                Expect("E8 every roof drawer in lies in its cabinet (off the walk)", side > 0 ? rest.min.x >= edge - .02 : rest.max.x <= edge + .02, who + " " + V(rest.min) + ".." + V(rest.max));
                Posed(root, P(-side * R.DrawerTravel, 0, 0), Quaternion.identity, () =>
                {
                    var out1 = SectionBox(box);
                    double face = side > 0 ? out1.min.x : out1.max.x;
                    Measure("E8 every roof drawer out: its face on the walk's far, open edge (0.02 m)", Math.Abs(face - far), .02, who + " out: face x " + F(face));
                    Measure("E8 every roof drawer out: its face never past the open edge", side * (far - face), .005, who + " out: face x " + F(face));
                    Measure("E8 every roof drawer out covers the walk's whole width (0.02 m)", Math.Max(0, Math.Max(out1.min.x - R.RoofWalkX0, R.RoofWalkX1 - out1.max.x)), .02,
                            who + " out " + V(out1.min) + ".." + V(out1.max));
                });
            }
            for (int i = 0; i < R.WindPhase.Length; i++)
            {
                int side = R.WindSide[i];
                double edge = R.RoofWalkX + side * R.RoofWalkHalf, outer = edge + side * R.WindWallThick, z0 = R.WindZ0(i), z1 = R.WindZ1(i);
                Check(R.WindCell[i] >= 0 && R.RoofCellWind[R.WindCell[i]] && Math.Abs(z0 - R.RoofCellZ0(R.WindCell[i])) < 1e-9, "E8 wind jet " + (i + 1) + "'s cell is no wind cell of the Rules'");
                var wall = NamedCollider(N.WindWall(i));
                if (wall != null)
                {
                    var b = SectionBox(wall);
                    Measure("E8 every wind wall WindWallThick out from the walk's edge on its jet's side, WindWallTall over the walk, its cell long, down past the walk (0.02 m)",
                            Math.Max(Math.Max(Math.Max(Math.Abs(b.min.x - Math.Min(edge, outer)), Math.Abs(b.max.x - Math.Max(edge, outer))), Math.Max(Math.Abs(b.min.z - z0), Math.Abs(b.max.z - z1))),
                                     Math.Max(Math.Abs(b.max.y - (R.Roof + R.WindWallTall)), Math.Max(0, b.min.y - R.Roof))), .02, N.WindWall(i) + " " + V(b.min) + ".." + V(b.max));
                }
                else Check(false, "E8 no " + N.WindWall(i));
                var jet = content.Find(N.WindJet(i));
                var wind = jet != null ? jet.GetComponent<VaultWindJet>() : null;
                var trigger = jet != null ? jet.GetComponent<BoxCollider>() : null;
                if (wind == null || trigger == null || !trigger.isTrigger) { Check(false, "E8 no " + N.WindJet(i) + " with its VaultWindJet and its trigger box"); continue; }
                Measure("E8 every wind box the cell by the walk's width by WindBoxTall from the walk's top (0.02 m)",
                        BoxOff(SectionBox(trigger), Box(P(R.RoofWalkX0, R.Roof, z0), P(R.RoofWalkX1, R.Roof + R.WindBoxTall, z1))), .02,
                        N.WindJet(i) + " " + V(SectionBox(trigger).min) + ".." + V(SectionBox(trigger).max));
                Expect("E8 every wind jet runs its own jet's rule and blows along WindDirection, toward its cell's open edge",
                       wind.Jet == i && Vector3.Angle(LDir(wind.Way), P(R.WindDirection(i), 0, 0)) < 1f && R.WindDirection(i) == -R.RoofCellSide[R.WindCell[i]],
                       N.WindJet(i) + ": jet " + wind.Jet + ", way " + V(LDir(wind.Way)));
            }
            Log("E8: " + R.DrawerZ.Length + " cabinets and drawers (in and out), " + R.WindPhase.Length + " wind walls and boxes");
        }

        // R928 (v6 5, V22): the great scales level (Edit: Awake has not run, so every pan stands where the builder put it, its
        // level pose): one VaultScales on the post's line at the pans' level, its four pans in its order, each VaultScalePan of
        // its own column and row on a kinematic body without gravity, its root on its deck's top middle at (ScalePanCentreX,
        // ScalePanTop at rest = Terrace, ScalePanCentreZ), its deck ScalePanDiameter round and ScalePanThick deep; the post
        // ScalePostDiameter round at (ScalePostX, ScalePostZ) from the pit's depth to over the pans; the net state
        // ScaleNetBytes through WriteNet and ReadNet and back.
        const int ScaleNetBytes = 4;   // spec v6 5: roll and pitch, 16 bits each over -1..1

        static void E8Scales()
        {
            var root = ScalesRoot;
            var scales = root != null ? root.GetComponent<VaultScales>() : null;
            if (scales == null) { Check(false, "E8 no " + N.Scales + " with its VaultScales"); return; }
            Measure("E8 the scales' root on the post's line at the pans' level (0.02 m)", (L(root.position) - P(R.ScalePostX, R.Terrace, R.ScalePostZ)).magnitude, .02, N.Scales);
            double round = Sagitta(R.ScalePanDiameter);
            foreach (int row in Rows)
                foreach (int column in Columns)
                {
                    string who = N.ScalePan(column, row);
                    var pan = PanRoot(column, row);
                    var component = pan != null ? pan.GetComponent<VaultScalePan>() : null;
                    var body = pan != null ? pan.GetComponent<Rigidbody>() : null;
                    if (component == null) { Check(false, "E8 no " + who + " with its VaultScalePan"); continue; }
                    Expect("E8 every pan its own column and row, the scales' own in their order (VaultScales.Pan)",
                           component.Column == column && component.Row == row && scales.Pan(column, row) == component, who + ": column " + component.Column + ", row " + component.Row);
                    Expect("E8 every pan on a kinematic body without gravity", body != null && body.isKinematic && !body.useGravity, who);
                    Measure("E8 every pan level: its root on its deck's top middle at (ScalePanCentreX, Terrace, ScalePanCentreZ) (0.01 m)",
                            (L(pan.position) - P(R.ScalePanCentreX(column), R.ScalePanTop(column, row, 0f, 0f), R.ScalePanCentreZ(row))).magnitude, .01, who + " at " + V(L(pan.position)));
                    Check(Math.Abs(R.ScalePanTop(column, row, 0f, 0f) - R.Terrace) < 1e-4, "E8 the Rules' level pan top is not Terrace");
                    var deck = Part(pan, N.ScalePanDeck);
                    if (deck == null) continue;
                    var b = SectionBox(deck);
                    Measure("E8 every pan's deck ScalePanDiameter round (its polygon allowed for), ScalePanThick deep, its top on its root (0.02 m)",
                            Math.Max(Math.Max(Math.Max(0, Math.Abs(b.size.x - R.ScalePanDiameter) - 2 * round), Math.Max(0, Math.Abs(b.size.z - R.ScalePanDiameter) - 2 * round)),
                                     Math.Max(Math.Abs(b.size.y - R.ScalePanThick), Math.Abs(b.max.y - L(pan.position).y))), .02, who + " " + V(b.min) + ".." + V(b.max));
                }
            var post = NamedCollider(N.ScalePost);
            if (post != null)
            {
                var pb = SectionBox(post);
                double flats = 2 * Sagitta(R.ScalePostDiameter, PrimitiveSides);
                Measure("E8 the scales' post ScalePostDiameter round (its 20 sides allowed for) at (ScalePostX, ScalePostZ) (0.02 m)",
                        Math.Max(Math.Max(Math.Abs(pb.center.x - R.ScalePostX), Math.Abs(pb.center.z - R.ScalePostZ)),
                                 Math.Max(Math.Max(0, Math.Abs(pb.size.x - R.ScalePostDiameter) - flats), Math.Max(0, Math.Abs(pb.size.z - R.ScalePostDiameter) - flats))), .02,
                        N.ScalePost + " " + V(pb.min) + ".." + V(pb.max));
                Expect("E8 the scales' post from the pit's depth to over the pans", pb.min.y <= R.KillY0 && pb.max.y >= R.Terrace + R.RailTall, N.ScalePost + " y " + F(pb.min.y) + ".." + F(pb.max.y));
            }
            else Check(false, "E8 no " + N.ScalePost);
            // The net state: NetBytes the spec's, and each test pair of angles through the block and back within one 16-bit step.
            Check(scales.NetBytes == ScaleNetBytes, "E8 the scales' NetBytes " + scales.NetBytes + " (" + ScaleNetBytes + " wanted)");
            FieldInfo roll = ScalesField("roll"), pitch = ScalesField("pitch");
            if (roll == null || pitch == null) { Check(false, "E8 VaultScales has no private roll / pitch field to set for the net check (renamed?)"); return; }
            var writer = new GameObject("RV validator scales (net writer)").AddComponent<VaultScales>();
            try
            {
                foreach (float a in NetTestAngles)
                    foreach (float b in new[] { a, -a, .5f * a })
                    {
                        roll.SetValue(writer, a);
                        pitch.SetValue(writer, b);
                        if (!NetTrip(writer, out float readRoll, out float readPitch, out int wrote, out int read)) return;
                        string at = "roll " + F(a) + ", pitch " + F(b) + " -> " + F(readRoll) + ", " + F(readPitch);
                        Expect("E8 the scales' net state NetBytes each way (WriteNet, ReadNet)", wrote == ScaleNetBytes && read == ScaleNetBytes, at + ": wrote " + wrote + ", read " + read + " bytes");
                        Measure("E8 the scales' roll and pitch through WriteNet and ReadNet and back within one 16-bit step over -1..1", Math.Max(Math.Abs(readRoll - a), Math.Abs(readPitch - b)),
                                NetStep / 2 + 1e-6, at);
                    }
            }
            finally
            {
                Object.DestroyImmediate(writer.gameObject);
            }
            Log("E8: the scales' four pans level on their centres, the post, " + NetTestAngles.Length * 3 + " net round trips");
        }

        // R928 (v6 5): the scales' state through their net block and back - `scales` writes its roll and pitch (WriteNet) into a
        // NetBytes block, a fresh VaultScales reads it (ReadNet: its host's angles) - the angles read and the bytes each side
        // used. The reader's host angles are private: reflection reaches them, and a renamed field makes this check fail, not
        // pass.
        static readonly float[] NetTestAngles = { -1f, -.73f, -.25f, 0f, .125f, .5f, .9999f, 1f };
        const float NetStep = 2f / 65535f;   // spec v6 5: 16 bits over -1..1

        static FieldInfo ScalesField(string name) => typeof(VaultScales).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);

        static bool NetTrip(VaultScales scales, out float roll, out float pitch, out int wrote, out int read)
        {
            roll = pitch = float.NaN;
            wrote = read = -1;
            FieldInfo remoteRoll = ScalesField("remoteRoll"), remotePitch = ScalesField("remotePitch");
            if (remoteRoll == null || remotePitch == null) { Check(false, "the net check: VaultScales has no private remoteRoll / remotePitch field (renamed?)"); return false; }
            // The block one byte into a longer buffer, so a part writing or reading past its bytes shows in the counts.
            var buffer = new byte[scales.NetBytes + 2];
            var block = new ChessFight.Network.NetBlock(buffer, 1, scales.NetBytes);
            scales.WriteNet(ref block);
            wrote = block.Written;
            var reader = new GameObject("RV validator scales (net reader)").AddComponent<VaultScales>();
            try
            {
                var back = new ChessFight.Network.NetBlock(buffer, 1, scales.NetBytes);
                reader.ReadNet(ref back);
                read = back.Written;
                roll = (float)remoteRoll.GetValue(reader);
                pitch = (float)remotePitch.GetValue(reader);
            }
            finally
            {
                Object.DestroyImmediate(reader.gameObject);
            }
            return true;
        }

        // ------------------------------------------------------------------ E8 the guards (R958)

        // R958 (RoyalVaultRules.Guards): the coin field's six guards as built. Their VaultGuards straight under Content at the
        // section's origin, configured on Content (the section frame the Rules' numbers are in) with the six aims in guard order,
        // GuardNetBytes a guard; nothing solid under it but the six ledges. For each guard: its ledge the Rules' box against its
        // wall's inner face (0.01 m), a solid NoClimb box and no floor, overlapping no solid (0.005 m in) and touching its hall
        // wall and no other (0.01 m out); its figure on its feet (GuardX, GuardLedgeY, GuardZ), unturned, standing on the ledge's
        // top, its body inside the ledge's edges and clear of the wall, about GuardTall tall, pictures only in the grey box; its
        // aim on the figure at its shoulder (GuardPivotX/Y/Z), at rest looking straight across the hall and upright, its musket
        // along the aim's +z out to GuardBarrel and its muzzle (VaultGuards': aim + forward GuardBarrel) where RoyalVaultRules.
        // GuardMuzzle has it; its lamp a VaultCue lamp riding the aim in CueRed, its "!" a VaultCue text on the figure, and
        // VaultGuards' laser (a LineRenderer), flash and tracer under the root in CueRed, hidden, without colliders. Every point
        // over its rows' tops a pawn's chest high (GuardGaze's pawn: its Position GuardPawnHips over the top, its chest
        // GuardAimLift over that) - on the lane's line at the near edge, the middle and the far edge, across at the outer and
        // inner edges, a body's half in - is that guard's alone (GuardWatching) and in its sight: nothing solid on the line from
        // its shoulder but its own ledge (no pawn is about in Edit), with the piston rows at rest and at both ends of their
        // travel, odd rows against even. Their states through WriteNet and ReadNet and back: each phase, its time into it within
        // half a GuardNetTick, its gun's point within half a GuardNetStep each way.
        const int GuardNetAll = R.GuardCount * R.GuardNetBytes;
        const double GuardPawnHips = .5, GuardTall = 1.8, GuardTallSlack = .2;

        static void E8Guards()
        {
            var all = content.GetComponentsInChildren<VaultGuards>(true);
            Check(all.Length == 1, "E8 " + all.Length + " VaultGuards in the vault (one wanted)");
            var root = content.Find(N.Guards);
            var guards = root != null ? root.GetComponent<VaultGuards>() : null;
            if (guards == null) { Check(false, "E8 no " + N.Guards + " with its VaultGuards straight under " + RoyalVaultSection.ContentName); return; }
            Check(guards.Frame == content, "E8 the guards' frame is " + (guards.Frame != null ? Name(guards.Frame) : "none") + ", not " + RoyalVaultSection.ContentName +
                  " (the section frame the Rules' numbers are in)");
            Check(L(content.position).sqrMagnitude < 1e-8f && Quaternion.Angle(LRot(content.rotation), Quaternion.identity) < .001f && Vector3.Distance(content.lossyScale, frame.lossyScale) < 1e-4f,
                  "E8 " + RoyalVaultSection.ContentName + " does not stand on the section's frame (the guards would read the Rules' numbers off it)");
            Expect("E8 the guards' root at the section's origin, unturned", L(root.position).sqrMagnitude < 1e-8f && Quaternion.Angle(LRot(root.rotation), Quaternion.identity) < .001f,
                   Name(root) + " at " + V(L(root.position)));
            Check(guards.NetBytes == GuardNetAll, "E8 the guards' NetBytes " + guards.NetBytes + " (" + GuardNetAll + " wanted: GuardNetBytes a guard)");
            var ledgeNames = Enumerable.Range(0, R.GuardCount).Select(N.GuardLedge).ToList();
            foreach (var c in root.GetComponentsInChildren<Collider>(true))
                Expect("E8 the guards' only solids their six ledges, straight under their root (the figures, the aims and the cues are pictures)",
                       ledgeNames.Contains(c.name) && !c.isTrigger && c.transform.parent == root, Name(c.transform));
            var ledges = new Collider[R.GuardCount];
            for (int g = 0; g < R.GuardCount; g++)
            {
                int side = R.GuardSide(g);
                string who = N.Guard(g);
                // Its ledge.
                var ledge = ledges[g] = NamedCollider(N.GuardLedge(g));
                if (ledge == null) { Check(false, "E8 no " + N.GuardLedge(g)); continue; }
                var lb = SectionBox(ledge);
                double wall = side * R.HallX1, edge = side * (R.HallX1 - R.GuardLedgeDeep);
                var want = Box(P(Math.Min(wall, edge), R.GuardLedgeY - R.GuardLedgeThick, R.GuardZ(g) - R.GuardLedgeHalf), P(Math.Max(wall, edge), R.GuardLedgeY, R.GuardZ(g) + R.GuardLedgeHalf));
                Measure("E8 every guard's ledge the Rules' box against its wall's inner face (0.01 m)", BoxOff(lb, want), .01, N.GuardLedge(g) + " " + V(lb.min) + ".." + V(lb.max));
                Expect("E8 every guard's ledge a solid NoClimb box, no floor", ledge is BoxCollider && !ledge.isTrigger && ledge.GetComponent<NoClimbSurface>() != null &&
                       ledge.GetComponent<CourseFloor>() == null, Name(ledge.transform));
                string self = Name(ledge.transform), hallWall = side < 0 ? "RV wall W" : "RV wall E";
                var inside = Solids(lb.center, lb.extents - Vector3.one * .005f).Where(n => n != self).ToList();
                var touching = Solids(lb.center, lb.extents + Vector3.one * .01f).Where(n => n != self).ToList();
                Expect("E8 every guard's ledge overlaps no solid (0.005 m in)", inside.Count == 0, self + ": " + string.Join(", ", inside));
                Expect("E8 every guard's ledge touches its hall wall and no other solid (0.01 m out)", touching.Count == 1 && touching[0] == hallWall,
                       self + ": " + (touching.Count == 0 ? "nothing" : string.Join(", ", touching)) + " (" + hallWall + " wanted)");
                // Its figure.
                var figure = root.Find(N.Guard(g));
                var aim = guards.Aim(g);
                if (figure == null || aim == null)
                {
                    Check(false, "E8 no " + (figure == null ? who : N.GuardAim(g)) + " (VaultGuards' aim " + (g + 1) + ": " + (aim != null ? Name(aim) : "none") + ")");
                    continue;
                }
                Measure("E8 every guard's figure on its feet (GuardX, GuardLedgeY, GuardZ) (0.01 m)", (L(figure.position) - P(R.GuardX(g), R.GuardLedgeY, R.GuardZ(g))).magnitude, .01,
                        who + " at " + V(L(figure.position)));
                Expect("E8 every guard's figure unturned (round about y: its aim alone turns)", Quaternion.Angle(LRot(figure.rotation), Quaternion.identity) < .01f, who);
                var pictures = figure.GetComponentsInChildren<Renderer>(true).Where(r => !IsCue(r.transform) && r.GetComponent<TextMesh>() == null).ToList();
                foreach (var r in pictures)
                    Expect("E8 every guard's figure and aim pictures in the grey box", MaterialName(r) == RoyalVaultLook.Greybox.name, Name(r.transform) + " wears " + MaterialName(r));
                var solids = figure.GetComponentsInChildren<Collider>(true);
                Expect("E8 every guard's figure, aim and cues without a collider", solids.Length == 0, who + ": " + string.Join(", ", solids.Select(c => Name(c.transform))));
                if (pictures.Count > 0)
                {
                    var fb = SectionBoxOf(pictures[0]);
                    foreach (var r in pictures.Skip(1)) fb.Encapsulate(SectionBoxOf(r));
                    var body = pictures.Where(r => !RidesOn(r.transform, aim)).ToList();
                    var bb = body.Count > 0 ? SectionBoxOf(body[0]) : fb;
                    foreach (var r in body.Skip(1)) bb.Encapsulate(SectionBoxOf(r));
                    Measure("E8 every guard stands on its ledge's top (0.01 m)", Math.Abs(fb.min.y - R.GuardLedgeY), .01, who + " from y " + F(fb.min.y));
                    Measure("E8 every guard about GuardTall (1.8 m) tall, its shako's top (0.2 m)", Math.Abs(fb.max.y - R.GuardLedgeY - GuardTall), GuardTallSlack,
                            who + " " + F(fb.max.y - R.GuardLedgeY) + " m tall");
                    Expect("E8 every guard's body (but its turning aim) on its ledge, inside its edges", bb.min.x >= lb.min.x - .01f && bb.max.x <= lb.max.x + .01f &&
                           bb.min.z >= lb.min.z - .01f && bb.max.z <= lb.max.z + .01f, who + "'s body " + V(bb.min) + ".." + V(bb.max) + ", its ledge " + V(lb.min) + ".." + V(lb.max));
                    Expect("E8 every guard clear of its wall (0.05 m)", (side < 0 ? -fb.min.x : fb.max.x) <= R.HallX1 - .05, who + " " + V(fb.min) + ".." + V(fb.max));
                }
                // Its aim and musket.
                Expect("E8 every guard's aim on its figure, named so", aim.parent == figure && aim.name == N.GuardAim(g), Name(aim));
                Measure("E8 every guard's aim at its shoulder (GuardPivotX, GuardPivotY, GuardPivotZ) (0.01 m)",
                        (L(aim.position) - P(R.GuardPivotX(g), R.GuardPivotY, R.GuardPivotZ(g))).magnitude, .01, N.GuardAim(g) + " at " + V(L(aim.position)));
                Measure("E8 every guard's aim at rest looking straight across the hall, upright (0.1°)",
                        Math.Max(Vector3.Angle(LDir(aim.forward), new Vector3(-side, 0f, 0f)), Vector3.Angle(LDir(aim.up), Vector3.up)), .1, N.GuardAim(g) + " forward " + V(LDir(aim.forward)), "°");
                R.GuardMuzzle(g, R.GuardPivotX(g) - side * 10, R.GuardPivotY, R.GuardPivotZ(g), out double mx, out double my, out double mz);
                Measure("E8 every guard's muzzle at rest (its aim + forward GuardBarrel) where RoyalVaultRules.GuardMuzzle has it for a point straight across (0.01 m)",
                        (L(aim.position + aim.forward * (float)R.GuardBarrel) - P(mx, my, mz)).magnitude, .01, who);
                var musket = aim.Find(N.GuardMusket(g));
                var mesh = musket != null && musket.GetComponent<MeshFilter>() != null ? musket.GetComponent<MeshFilter>().sharedMesh : null;
                if (mesh == null) Check(false, "E8 no " + N.GuardMusket(g) + " on " + N.GuardAim(g));
                else
                {
                    var mb = MeshBox(aim, musket, mesh);
                    Measure("E8 every guard's musket along its aim's +z out to the muzzle GuardBarrel on (0.01 m)",
                            Math.Max(Math.Abs(mb.max.z - R.GuardBarrel), Math.Max(Math.Abs(mb.center.x), Math.Abs(mb.center.y))), .01, N.GuardMusket(g) + " " + V(mb.min) + ".." + V(mb.max) + " on its aim");
                }
                // Its cues: the lamp and the "!" (GuardCues), VaultGuards' laser, flash and tracer (Configure).
                var lamp = Named(N.GuardLamp(g)).FirstOrDefault();
                var lampCue = lamp != null ? lamp.GetComponent<VaultCue>() : null;
                var looks = lamp != null ? lamp.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
                Expect("E8 every guard's lamp a VaultCue lamp riding its aim, in CueRed, no collider", lampCue != null && !lampCue.IsText && RidesOn(lamp, aim) && looks.Length > 0 &&
                       looks.All(r => MaterialName(r) == RoyalVaultLook.CueRed.name) && lamp.GetComponentsInChildren<Collider>(true).Length == 0, lamp != null ? Name(lamp) : "no " + N.GuardLamp(g));
                var alert = Named(N.GuardAlert(g)).FirstOrDefault();
                var alertCue = alert != null ? alert.GetComponent<VaultCue>() : null;
                Expect("E8 every guard's \"!\" a VaultCue text on its figure", alertCue != null && alertCue.IsText && alert.GetComponent<TextMesh>() != null && alert.parent == figure,
                       alert != null ? Name(alert) : "no " + N.GuardAlert(g));
                foreach (string part in new[] { N.GuardLaser(g), N.GuardFlash(g), N.GuardShot(g) })
                {
                    var t = root.Find(part);
                    var r = t != null ? t.GetComponent<Renderer>() : null;
                    Expect("E8 VaultGuards' laser (a LineRenderer), flash and tracer of every guard under its root, in CueRed, hidden until they show, no collider",
                           r != null && !r.enabled && r.sharedMaterials.Length > 0 && r.sharedMaterials.All(m => m != null && m.name == RoyalVaultLook.CueRed.name) &&
                           t.GetComponentsInChildren<Collider>(true).Length == 0 && (part != N.GuardLaser(g) || r is LineRenderer), t != null ? Name(t) : "no " + part);
                }
            }
            // Their sight lines, the piston rows at rest and at both ends of their travel (odd rows against even).
            int sights = 0;
            var pistons = new List<KeyValuePair<Transform, int>>();
            for (int k = R.TowerPistonFirst; k <= R.TowerCount; k++)
                for (int s = -1; s <= 1; s += 2) pistons.Add(new KeyValuePair<Transform, int>(content.Find(N.CoinPiston(k, s)), k));
            foreach (int pose in new[] { 0, 1, -1 })
            {
                var moves = pistons.Where(p => p.Key != null)
                                   .Select(p => new KeyValuePair<Transform, Vector3>(p.Key, new Vector3(0f, pose * PistonPose(p.Value) * (float)R.TowerPistonAmp, 0f))).ToList();
                PosedMany(moves, () =>
                {
                    for (int g = 0; g < R.GuardCount; g++)
                        if (ledges[g] != null) sights += GuardSight(g, pose, ledges[g]);
                });
            }
            // Their states through their net block and back.
            int trips = 0;
            var writer = new GameObject("RV validator guards (net writer)").AddComponent<VaultGuards>();
            try
            {
                double now = ObstacleClock.Now;
                foreach (R.GuardPhase phase in Enum.GetValues(typeof(R.GuardPhase)))
                    foreach (double into in new[] { 0, .3, 1.05, 1.9 })
                    {
                        var held = new R.GuardState[R.GuardCount];
                        for (int g = 0; g < R.GuardCount; g++) writer.Hold(g, held[g] = GuardTestState(g, phase, now - into, trips + g));
                        // The block one byte into a longer buffer, so a part writing or reading past its bytes shows in the counts.
                        var buffer = new byte[GuardNetAll + 2];
                        var block = new ChessFight.Network.NetBlock(buffer, 1, writer.NetBytes);
                        writer.WriteNet(ref block);
                        var reader = new GameObject("RV validator guards (net reader)").AddComponent<VaultGuards>();
                        try
                        {
                            var back = new ChessFight.Network.NetBlock(buffer, 1, writer.NetBytes);
                            reader.ReadNet(ref back);
                            string trip = phase + ", " + F(into) + " s into it";
                            Expect("E8 the guards' net state NetBytes each way (WriteNet, ReadNet)", block.Written == GuardNetAll && back.Written == GuardNetAll,
                                   trip + ": wrote " + block.Written + ", read " + back.Written + " bytes");
                            for (int g = 0; g < R.GuardCount; g++)
                            {
                                var s = reader.State(g);
                                string at = N.Guard(g) + " " + trip;
                                Expect("E8 every guard's phase through WriteNet and ReadNet and back (no target on the reading PC)", s.Phase == held[g].Phase && s.Target == -1, at + ": read " + s.Phase);
                                Measure("E8 every guard's time into its phase through WriteNet and ReadNet and back (half a GuardNetTick)", Math.Abs(s.Since - held[g].Since),
                                        R.GuardNetTick / 2 + 1e-6, at, " s");
                                if (phase != R.GuardPhase.Watch)
                                    Measure("E8 every guard's gun's point through WriteNet and ReadNet and back (half a GuardNetStep each way)",
                                            Math.Max(Math.Abs(s.AimX - held[g].AimX), Math.Max(Math.Abs(s.AimY - held[g].AimY), Math.Abs(s.AimZ - held[g].AimZ))), R.GuardNetStep / 2 + 1e-6,
                                            at + ": " + V(P(held[g].AimX, held[g].AimY, held[g].AimZ)) + " -> " + V(P(s.AimX, s.AimY, s.AimZ)));
                            }
                        }
                        finally
                        {
                            Object.DestroyImmediate(reader.gameObject);
                        }
                        trips++;
                    }
            }
            finally
            {
                Object.DestroyImmediate(writer.gameObject);
            }
            Log("E8: the guards' six ledges, figures and aims, " + sights + " sight lines, " + trips + " net round trips");
        }

        // Which way a piston row goes in E8's posed sight lines: the even rows up, the odd down (and back the other way).
        static int PistonPose(int k) => k % 2 == 0 ? 1 : -1;

        // Guard g's sight lines with the piston rows posed (`pose`: 0 at rest, else PistonPose times it): from its shoulder to a
        // pawn's chest over every point of its rows' tops E8 samples, each its own (GuardWatching) and with nothing solid on the
        // line but `ledge`. The number of lines.
        static int GuardSight(int g, int pose, Collider ledge)
        {
            int side = R.GuardSide(g), lines = 0;
            var from = W(P(R.GuardPivotX(g), R.GuardPivotY, R.GuardPivotZ(g)));
            string posed = pose == 0 ? "the pistons at rest" : pose > 0 ? "the even piston rows up, the odd down" : "the odd piston rows up, the even down";
            foreach (int row in new[] { R.GuardNearRow(g), R.GuardFarRow(g) })
            {
                double r = R.TowerDiameter(row) / 2 - R.BodyHalf, z = R.TowerZ(row), lane = side * R.TowerLaneX;
                double top = R.TowerTop(row) + (R.TowerMoves(row) ? pose * PistonPose(row) * R.TowerPistonAmp : 0), hips = top + GuardPawnHips, chest = hips + R.GuardAimLift;
                var spots = new[]
                {
                    ("near edge", lane, z - r), ("middle", lane, z), ("far edge", lane, z + r),
                    ("outer edge", side * (R.TowerLaneX + r), z), ("inner edge", side * Math.Max(R.BodyHalf, R.TowerLaneX - r), z),
                };
                foreach (var (what, x, at) in spots)
                {
                    lines++;
                    string line = N.Guard(g) + " to row " + row + "'s " + what + " " + V(P(x, chest, at)) + " (" + posed + ")";
                    int watcher = R.GuardWatching(x, hips, at);
                    Expect("E8 every point over a guard's rows' tops its own (GuardWatching)", watcher == g, line + ": watched by " + (watcher < 0 ? "nobody" : N.Guard(watcher)));
                    var to = W(P(x, chest, at));
                    var hits = Physics.RaycastAll(from, (to - from).normalized, (to - from).magnitude, ~0, QueryTriggerInteraction.Ignore);
                    var blocking = hits.Where(h => h.collider != ledge && h.collider.GetComponentInParent<ICharacterDriver>() == null).OrderBy(h => h.distance)
                                       .Select(h => Name(h.collider.transform) + " " + F(h.distance) + " m on").ToList();
                    Expect("E8 every guard sees a pawn's chest over every point of its rows' tops: nothing solid between its shoulder and it but its own ledge", blocking.Count == 0,
                           line + ": " + string.Join(", ", blocking));
                }
            }
            return lines;
        }

        // A guard's test state for the net check: `phase` begun at `since`, its gun on a pawn's chest over one of its rows (which
        // row, where along it and how high - a piston row's travel - by k).
        static R.GuardState GuardTestState(int g, R.GuardPhase phase, double since, int k)
        {
            int side = R.GuardSide(g), row = k % 2 == 0 ? R.GuardNearRow(g) : R.GuardFarRow(g);
            double r = R.TowerDiameter(row) / 2 - R.BodyHalf, along = (k % 5) / 2.0 - 1, across = (k / 5) % 2 == 0 ? 0 : .5;
            return new R.GuardState
            {
                Phase = phase, Since = since, Target = phase == R.GuardPhase.Track || phase == R.GuardPhase.Lock ? 7 : -1,
                AimX = side * (R.TowerLaneX + across * r), AimY = R.TowerTop(row) + GuardPawnHips + R.GuardAimLift + (k % 3 - 1) * R.TowerPistonAmp, AimZ = R.TowerZ(row) + along * r,
            };
        }

        // A part put in another pose for one Edit-mode check and back (Awake never runs there, so nothing else moves it).
        static void Posed(Transform part, Vector3 move, Quaternion turn, Action check)
        {
            if (part == null) return;
            Vector3 position = part.localPosition;
            Quaternion rotation = part.localRotation;
            try
            {
                part.localPosition = position + move;
                part.localRotation = rotation * turn;
                Physics.SyncTransforms();
                check();
            }
            finally
            {
                part.localPosition = position;
                part.localRotation = rotation;
                Physics.SyncTransforms();
            }
        }

        // Several parts each turned `turn` for one check and back (the board's tiles all open).
        static void PosedAll(List<Transform> parts, Quaternion turn, Action check)
        {
            var kept = parts.Select(p => p.localRotation).ToArray();
            try
            {
                foreach (var p in parts) p.localRotation = p.localRotation * turn;
                Physics.SyncTransforms();
                check();
            }
            finally
            {
                for (int i = 0; i < parts.Count; i++) parts[i].localRotation = kept[i];
                Physics.SyncTransforms();
            }
        }

        // ------------------------------------------------------------------ E9 checkpoints

        // R928 (v6 1): the beat each checkpoint stands in, CP0..CP7 - the forecourt, the coins' rest pair, J1, the climb landing,
        // the roof's apron, the terrace, the mint landing, the balcony.
        static readonly int[] CheckpointBeat =
            { R.BeatForecourt, R.BeatCoins, R.BeatJ1, R.BeatClimb, R.BeatRoof, R.BeatTerrace, R.BeatMintLanding, R.BeatBalcony };

        static int BeatOf(Vector3 p) => R.BeatAt(p.x, p.y + .1, p.z);

        static bool BoxNear(Bounds a, Vector3 min, Vector3 max, float tolerance) =>
            (a.min - min).magnitude <= tolerance && (a.max - max).magnitude <= tolerance;

        static Bounds Box(Vector3 min, Vector3 max)
        {
            var b = new Bounds();
            b.SetMinMax(min, max);
            return b;
        }

        static void E9Checkpoints()
        {
            var cps = content.GetComponentsInChildren<CourseCheckpoint>(true).OrderBy(c => c.Number).ToArray();
            int count = R.CheckpointX.Length;
            Check(cps.Select(c => c.Number).SequenceEqual(Enumerable.Range(0, count)),
                  "E9 checkpoints " + string.Join(", ", cps.Select(c => c.Number)) + " (0.." + (count - 1) + " wanted)");
            Check(CheckpointBeat.Length == count, "E9 the validator knows " + CheckpointBeat.Length + " checkpoints' beats, the Rules have " + count + " checkpoints");
            float tall = (float)R.CheckpointBoxTall;
            var ground = new Dictionary<int, Vector3>();
            foreach (var cp in cps)
            {
                int n = cp.Number;
                var boxes = cp.GetComponents<BoxCollider>();
                Check(boxes.Length > 0 && boxes.All(b => b.isTrigger), "E9 CP" + n + ": not all of its boxes are triggers");
                if (boxes.Length == 0 || n < 0 || n >= count) continue;
                var first = SectionBox(boxes[0]);
                // Its ground point: the transform stands over it by half its first box (CourseBuilder.Checkpoint).
                var at = L(cp.transform.position) - Vector3.up * first.extents.y;
                ground[n] = at;
                var want = P(R.CheckpointX[n], R.CheckpointY[n], R.CheckpointZ[n]);
                Measure("E9 checkpoints on RoyalVaultRules.Checkpoint (0.05 m)", (at - want).magnitude, .05, "CP" + n + " at " + V(at));
                Check(Mathf.Abs(Mathf.DeltaAngle(LRot(cp.transform.rotation).eulerAngles.y, 0f)) < .5f, "E9 CP" + n + " is turned (yaw 0 wanted)");
                // The first box: over the whole floor the point stands on (box size 0 in the Rules: CheckpointFloor*), else the
                // Rules' box centred on the point, CheckpointBoxTall from the floor.
                Vector3 min, max;
                if (R.CheckpointBoxX[n] > 0)
                {
                    var half = P(R.CheckpointBoxX[n] / 2, 0, R.CheckpointBoxZ[n] / 2);
                    min = want - half;
                    max = want + half + Vector3.up * tall;
                }
                else
                {
                    min = new Vector3((float)R.CheckpointFloorX0[n], want.y, (float)R.CheckpointFloorZ0[n]);
                    max = new Vector3((float)R.CheckpointFloorX1[n], want.y + tall, (float)R.CheckpointFloorZ1[n]);
                    Check(Down(want + Vector3.up * .5f, 1f, out _), "E9 CP" + n + " stands on no floor");
                }
                Expect("E9 checkpoint triggers over their floor or the Rules' box (0.05 m)", BoxNear(first, min, max, .05f),
                       "CP" + n + ": " + V(first.min) + ".." + V(first.max) + ", wanted " + V(min) + ".." + V(max));
                if (R.CheckpointBoxX[n] > 0)
                {
                    // Centred on clear floor: floor under the middle at the point's height, the middle half of the box empty.
                    Measure("E9 a checkpoint box's middle on its floor (0.06 m)", Math.Abs(FloorAt(want) - want.y), .06, "CP" + n);
                    var inside = Solids(want + Vector3.up * (tall * .5f), P(R.CheckpointBoxX[n] / 4, tall * .5f - .05f, R.CheckpointBoxZ[n] / 4));
                    Expect("E9 a checkpoint box's middle half clear of solids", inside.Count == 0, "CP" + n + ": " + string.Join(", ", inside));
                }
                for (int i = 0; i < cp.SpotCount; i++)
                {
                    var spot = L(cp.SpotWorld(i));
                    Measure("E9 every respawn spot on its checkpoint's floor (0.06 m)", Math.Abs(FloorAt(spot) - want.y), .06, "CP" + n + " spot " + (i + 1) + " at " + V(spot));
                }
                if (n < CheckpointBeat.Length)
                    Check(BeatOf(at) == CheckpointBeat[n], "E9 CP" + n + " in the beat " + (BeatOf(at) >= 0 ? R.BeatName[BeatOf(at)] : "none") + ", not " + R.BeatName[CheckpointBeat[n]]);
                Log("E9 CP" + n + " at " + V(at) + " (" + R.BeatName[Math.Max(0, BeatOf(at))] + "), " + cp.SpotCount + " spots, " + boxes.Length + " box(es), the first " +
                    V(first.min) + ".." + V(first.max));
            }
            // The one extra box: CP0's across the entry (a pawn turning early); every other checkpoint has one box.
            var extra = new Dictionary<int, Bounds>
            {
                { 0, Box(P(-R.EntryReachHalf, R.Ground + R.EntryReachY0, R.ForecourtZ0), P(R.EntryReachHalf, R.Ground + R.EntryReachY1, R.EntryReachZ1)) },
            };
            foreach (var cp in cps)
            {
                var boxes = cp.GetComponents<BoxCollider>();
                bool more = extra.TryGetValue(cp.Number, out var reach);
                Check(boxes.Length == (more ? 2 : 1), "E9 CP" + cp.Number + " has " + boxes.Length + " boxes (" + (more ? 2 : 1) + " wanted)");
                if (more && boxes.Length >= 2)
                    Expect("E9 the extra checkpoint boxes as the Rules have them (0.05 m)", BoxNear(SectionBox(boxes[1]), reach.min, reach.max, .05f),
                           "CP" + cp.Number + ": " + V(SectionBox(boxes[1]).min) + ".." + V(SectionBox(boxes[1]).max) + ", wanted " + V(reach.min) + ".." + V(reach.max));
            }
            // Numbered up along the one way (D12: the stuck-back offers every checkpoint up to the pawn's own): their places along
            // the route rise with their numbers.
            var along = ground.OrderBy(g => g.Key).Select(g => new KeyValuePair<int, double>(g.Key, R.RouteAlong(g.Value.x, g.Value.y, g.Value.z))).ToList();
            bool rising = true;
            for (int i = 1; i < along.Count; i++) rising &= along[i].Value > along[i - 1].Value;
            Check(rising, "E9 along the way the checkpoints stand at " + string.Join(", ", along.Select(a => "CP" + a.Key + " " + F(a.Value) + " m")) + " (rising with their numbers wanted)");
            Log("E9 along the way: " + string.Join(", ", along.Select(a => "CP" + a.Key + " " + F(a.Value) + " m")));
            var starts = frame.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Start").ToArray();
            Check(starts.Length == 1, "E9 " + starts.Length + " Start objects (one wanted: the map test starts there)");
            if (starts.Length == 1)
            {
                var at = L(starts[0].position);
                float yaw = Mathf.DeltaAngle(LRot(starts[0].rotation).eulerAngles.y, 0f);
                Check(Vector3.Distance(at, P(R.StartX, R.Ground, R.StartZ)) < .05f && Mathf.Abs(yaw) < .5f, "E9 Start at " + V(at) + ", yaw " + F(yaw) + " (the Rules: " +
                      V(P(R.StartX, R.Ground, R.StartZ)) + ", yaw 0)");
                bool on = Down(at + Vector3.up * .5f, 1f, out var under);
                Check(on && under.collider.name == N.Forecourt, "E9 Start is not on the forecourt (" + (on ? Name(under.collider.transform) : "nothing") + " under it)");
            }
            Check(frame.GetComponentsInChildren<SpawnPoint>(true).Length == 0, "E9 the vault has spawn points: the map test would start there, not at Start");
        }

        // ------------------------------------------------------------------ E10 .. E14

        static void E10Beats()
        {
            var beats = section.Beats ?? new SectionBeat[0];
            Check(beats.Length == R.BeatName.Length, "E10 " + beats.Length + " beats (" + R.BeatName.Length + " wanted)");
            for (int i = 0; i < Math.Min(beats.Length, R.BeatName.Length); i++)
            {
                var b = beats[i];
                Check(b.name == R.BeatLabel[i] && (b.min - P(R.BeatX0[i], R.BeatY0[i], R.BeatZ0[i])).magnitude < 1e-3f && (b.max - P(R.BeatX1[i], R.BeatY1[i], R.BeatZ1[i])).magnitude < 1e-3f,
                      "E10 beat " + i + " is \"" + b.name + "\" " + V(b.min) + ".." + V(b.max) + ", not the Rules' " + R.BeatName[i]);
            }
            // The built boxes are the Rules' (above); a sample on a beat's very edge may fall either side of it between the floats
            // here and the Rules' doubles, so a sample only has to lie inside one.
            var seen = new Dictionary<string, int>();
            foreach (var p in floorSamples)
            {
                string name = section.BeatAt(W(p));
                Expect("E10 every floor sample inside a beat", name != null, V(p));
                if (name == null) continue;
                seen.TryGetValue(name, out int count);
                seen[name] = count + 1;
            }
            Log("E10 floor samples by beat: " + string.Join(", ", seen.Select(s => s.Key + " " + s.Value)));
            foreach (var label in R.BeatLabel) Check(seen.ContainsKey(label), "E10 no floor sample of E5 in the beat \"" + label + "\"");
            foreach (var cp in content.GetComponentsInChildren<CourseCheckpoint>(true))
            {
                Expect("E10 every checkpoint inside a beat", section.BeatAt(cp.transform.position) != null, "CP" + cp.Number);
                for (int i = 0; i < cp.SpotCount; i++) Expect("E10 every respawn spot inside a beat", section.BeatAt(cp.SpotWorld(i)) != null, "CP" + cp.Number + " spot " + (i + 1));
            }
            // The whole climb face, on its plane and where a climber's hips are, in the climb beat: R929, every row's foot and
            // middle and the face's top (FaceTop), with a drawer out ClimbDrawerTravel nearer too.
            int face = 0;
            var heights = new List<double> { R.FaceTop };
            for (int r = 0; r < R.ClimbRows; r++) { heights.Add(R.ClimbCellY0(r)); heights.Add((R.ClimbCellY0(r) + R.ClimbCellY1(r)) / 2); }
            for (double x = R.FaceX0; x <= R.FaceX1 + 1e-6; x += .5)
                foreach (double y in heights)
                    foreach (double z in new[] { R.ClimbStandZ, R.ClimbFaceFrontZ, R.ClimbFaceFrontZ - R.ClimbDrawerTravel })
                    {
                        face++;
                        string name = section.BeatAt(W(P(x, y, z)));
                        Expect("E10 the whole climb face in the climb beat", name == R.BeatLabel[R.BeatClimb], V(P(x, y, z)) + " in " + (name ?? "no beat"));
                    }
            // The progress path: the Rules' route for both teams, each leg named by its beat and inside it.
            var path = content.GetComponentInChildren<ProgressPath>(true);
            Check(path != null, "E10 no ProgressPath");
            if (path != null)
            {
                Check(path.Count == R.RouteX.Length, "E10 the progress path has " + path.Count + " points (" + R.RouteX.Length + " wanted)");
                for (int i = 0; i < Math.Min(path.Count, R.RouteX.Length); i++)
                {
                    Vector3 white = L(path.Point(i, Teams.White)), black = L(path.Point(i, Teams.Black));
                    Measure("E10 the progress path on the Rules' route, both teams (0.01 m)", Math.Max((white - P(R.RouteX[i], R.RouteY[i], R.RouteZ[i])).magnitude, (black - white).magnitude),
                            .01, "P" + i + " at " + V(white));
                    if (i + 1 >= path.Count || i >= R.RouteLeg.Length) continue;
                    string leg = path.Section(i), want = R.BeatLabel[R.RouteLeg[i]];
                    var next = L(path.Point(i + 1, Teams.White));
                    var mid = (white + next) * .5f;
                    // In its beat as the Core test has it: at its start, its end or its middle (a leg may cross a beat's edge).
                    bool inside = section.BeatAt(W(white)) == want || section.BeatAt(W(next)) == want || section.BeatAt(W(mid)) == want;
                    Expect("E10 every leg of the progress path named by its beat and in it", leg == want && inside,
                           "P" + i + "-P" + (i + 1) + " \"" + leg + "\", its middle " + V(mid) + " in " + (section.BeatAt(W(mid)) ?? "no beat") + ", the Rules " + want);
                }
            }
            Log("E10: " + floorSamples.Count + " floor samples, " + face + " climb face points; beats " + string.Join(" | ", beats.Select(b => b.name)));
        }

        // ------------------------------------------------------------------ E10 the route's gaps (SectionValidator's rule)

        // A stretch of the progress path with no floor under it (SectionValidator's rays: 1 m over a point, 5 m down, every
        // 0.05 m along each leg that is not a straight climb): its ends (section frame), the leg it starts on, how much of it
        // no IntendedGap holds.
        sealed class RouteGap
        {
            public Vector3 From, To;
            public int Leg;
            public float Unmarked;
        }

        static readonly List<RouteGap> routeGaps = new List<RouteGap>();

        static List<RouteGap> RouteGaps()
        {
            var gaps = new List<RouteGap>();
            var path = content != null ? content.GetComponentInChildren<ProgressPath>(true) : null;
            if (path == null) return gaps;
            var intended = frame.GetComponentsInChildren<IntendedGap>(true);
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 a = L(path.Point(i - 1, Teams.White)), c = L(path.Point(i, Teams.White));
                if (Flat(c - a).magnitude < .01f) continue;   // a straight climb: SectionValidator leaves it out
                float length = Vector3.Distance(a, c);
                RouteGap open = null;
                for (float d = 0f; d <= length; d += .05f)
                {
                    var p = Vector3.Lerp(a, c, d / length);
                    if (Physics.Raycast(W(p + Vector3.up), -frame.up, 5f, ~0, QueryTriggerInteraction.Ignore)) { open = null; continue; }
                    if (open == null) gaps.Add(open = new RouteGap { From = p, Leg = i - 1 });
                    open.To = p;
                    if (!intended.Any(g => g != null && g.Contains(W(p)))) open.Unmarked += .05f;
                }
            }
            return gaps;
        }

        // Where spec v6 means the route to have no floor under it: the scales' spine (RouteChasmLeg, P20-P21, between the pans'
        // two columns: the way hops from pan to pan either side of it). The board's leg runs over file e's tiles
        // (RoyalVaultRules.RouteX, P25), not on the 2 cm seam between files d and e, so with its tiles shut it has floor all the
        // way; the bridge's seams on the middle line are BridgeSeam wide, under the rule.
        static string Meant(RouteGap g) => g.Leg == R.RouteChasmLeg ? "the scales' spine (spec v6 1: an IntendedGap, exempt from the 1.5 m rule)" : null;

        // R927 (v5 5), kept by v6: SectionValidator's 1.5 m rule along the progress path - and Validate Sections, which runs it on
        // every section built as the vault is here - holds only where the builder marks the meant gaps with IntendedGaps. Every
        // stretch longer than MaxRequiredGap that none holds fails here, named; Sections lends the meant ones validator
        // IntendedGaps so that SectionValidator's own report shows what else it finds. The builder's one IntendedGap is the
        // chasm's: over the spine leg's open stretch (the terrace's edge to the mint landing's) and no more than half a metre
        // past either edge, so it hides no other gap.
        static void E10RouteGaps()
        {
            routeGaps.Clear();
            routeGaps.AddRange(RouteGaps());
            foreach (var g in routeGaps)
            {
                float length = Flat(g.To - g.From).magnitude + .05f;
                string meant = Meant(g), at = "P" + g.Leg + "-P" + (g.Leg + 1) + " from " + V(g.From) + " to " + V(g.To);
                Log("E10 the progress path has no floor under it for " + F(length) + " m (" + F(g.Unmarked) + " m of it in no IntendedGap), " + at + (meant != null ? ": " + meant : ""));
                if (g.Unmarked <= MaxGap + .05) continue;
                Check(false, "E10 the progress path has no floor under it for " + F(g.Unmarked) + " m that no IntendedGap holds, " + at + ": " +
                             (meant != null ? meant + " - mark it with an IntendedGap in RoyalVaultBuilder.Course" : "a gap the route must not have") +
                             " (SectionValidator and Validate Sections fail on it)");
            }
            var gaps = frame.GetComponentsInChildren<IntendedGap>(true);
            Check(gaps.Length == 1, "E10 " + gaps.Length + " IntendedGaps in the vault (one wanted: the chasm's)");
            foreach (var gap in gaps)
            {
                // The spine's open stretch on the route (RouteChasmLeg at the Rules' x), every 0.05 m inside it; nothing past the edges.
                Vector3 a = P(R.RouteX[R.RouteChasmLeg], R.RouteY[R.RouteChasmLeg], R.ChasmZ0), c = P(R.RouteX[R.RouteChasmLeg + 1], R.RouteY[R.RouteChasmLeg + 1], R.ChasmZ1);
                int inside = 0, points = 0;
                for (float d = .05f; d < (c - a).magnitude; d += .05f, points++)
                    if (gap.Contains(W(Vector3.Lerp(a, c, d / (c - a).magnitude)))) inside++;
                Check(points > 0 && inside == points, "E10 " + Name(gap.transform) + " holds " + inside + " of " + points + " points of the chasm's spine (z " + F(R.ChasmZ0) + ".." + F(R.ChasmZ1) + ")");
                foreach (double z in new[] { R.ChasmZ0 - .5 - .05, R.ChasmZ1 + .5 + .05 })
                    Check(!gap.Contains(W(P(R.RouteX[R.RouteChasmLeg], R.Terrace, z))), "E10 " + Name(gap.transform) + " reaches past the chasm's edge to z " + F(z) + " (it would hide a gap there)");
                Log("E10 " + Name(gap.transform) + " (\"" + gap.Why + "\") at " + V(L(gap.transform.position)) + ": the chasm's spine inside it");
            }
        }

        // The validator's own IntendedGaps over the meant stretches no builder one holds (SectionValidator runs with them, and they
        // go after); none if every stretch is marked.
        static List<GameObject> LendMeantGaps(List<RouteGap> gaps)
        {
            var lent = new List<GameObject>();
            foreach (var g in gaps)
            {
                if (g.Unmarked <= 0f || Meant(g) == null) continue;
                var go = new GameObject("RV validator meant gap");
                var along = Flat(g.To - g.From);
                go.transform.SetPositionAndRotation(W((g.From + g.To) * .5f), frame.rotation * (along.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(along.normalized) : Quaternion.identity));
                go.transform.SetParent(frame, true);
                go.AddComponent<IntendedGap>().Configure(new Vector3(1f, 4f, along.magnitude + 1f), "validator: " + Meant(g));
                lent.Add(go);
            }
            return lent;
        }

        // R928 (v6, Course.Spans): a span for each device across the way - the hammers (2), the climb face, the roof drawers
        // (3), the wind jets (2), the ramp's rolls and the round door; none on the moving floors or the gems.
        static int SpansWanted => R.HammerAxleZ.Length + 1 + R.DrawerZ.Length + R.WindPhase.Length + 1 + 1;

        // R929: the climb face's cells, every one a drawer.
        const int FaceCells = R.ClimbFiles * R.ClimbRows;

        static void E11E12Parts()
        {
            // What spec v6 has: the piston rows, the gems, the bridge's coins, the face drawers, the roof drawers, the vault door's
            // leaf (R1003: its shove a child of it, no mover of its own) and the board's tiles move on VaultMovers; the hammers spin; the scales' four pans ride the one
            // VaultScales and (R958) the six guards are the one VaultGuards (the two ISectionNetParts); the two wind jets blow; the
            // ramp's one roll spawner; a hit shell for every
            // moving part that hits (the gems, the hammers, the roof drawers, the door's shove, the tiles; none on the moving
            // floors); R929: a punch and a handle a face drawer, ClimbRows x ClimbFiles of them; a lamp or a text for every machine's cue (CueCounts); the spans; the chasm's one
            // IntendedGap; eight checkpoints; three kill volumes (the pit, the board, far below); and the builders' floor and
            // rail tables - the sill, the forecourt, every coin row's top, J1, the bridge's coins, the landing, the apron and the
            // walk; the terrace, the pans, the mint landing, the ramp, the balcony, the door's sill, the board's ranks and tiles,
            // the runout; rails on the forecourt (3), J1 (7), the landing (6), the apron (4), every joint (2 each), the terrace
            // (7), the mint landing (7), the ramp (2) and the balcony (2).
            int tiles = R.BoardFiles * (R.BoardRanks - 2), joints = R.RoofCellCount + 1;
            var counts = new (string What, int Found, int Wanted)[]
            {
                ("movers", Count<VaultMover>(), 2 * PistonRows + R.GemCount + R.BridgeCoinCount + FaceCells + R.DrawerZ.Length + 1 + tiles),
                ("spinners", Count<Spinner>(), R.HammerAxleZ.Length),
                ("scales", Count<VaultScales>(), 1),
                ("scale pans", Count<VaultScalePan>(), VaultScales.Pans),
                ("guards' roots", Count<VaultGuards>(), 1),
                ("guards' ledges", Enumerable.Range(0, R.GuardCount).Count(g => NamedCollider(N.GuardLedge(g)) != null), R.GuardCount),
                ("wind jets", Count<VaultWindJet>(), R.WindPhase.Length),
                ("roll spawners", Count<RollingSpawner>(), 1),
                ("knocks", Count<YardImpact>(), R.GemCount + R.HammerAxleZ.Length + R.DrawerZ.Length + 1 + tiles),
                ("face drawer punches", Count<VaultDrawerPunch>(), FaceCells),
                ("face drawer handles", Named(N.ClimbDrawerHandle).Count, FaceCells),
                ("cue lamps and texts", Count<VaultCue>(), CueCounts().Values.Sum()),
                ("spans", Count<ObstacleSpan>(), SpansWanted),
                ("meant gaps", Count<IntendedGap>(), 1),
                ("checkpoints", Count<CourseCheckpoint>(), R.CheckpointX.Length),
                ("kill volumes", Count<KillVolume>(), 3),
                ("floors", Count<CourseFloor>(), 2 + 2 * R.TowerCount + 1 + R.BridgeCoinCount + 3 + 1 + VaultScales.Pans + 3 + 1 + 2 + tiles + 1),
                ("rails", Rails().Count, 3 + 7 + 6 + 4 + 2 * joints + 7 + 7 + 2 + 2),
            };
            foreach (var c in counts) Check(c.Found == c.Wanted, "E11 " + c.Found + " " + c.What + " (" + c.Wanted + " wanted)");
            foreach (var o in content.GetComponentsInChildren<Obstacle>(true))
                Expect("E11 every moving part on the clock an Obstacle (VaultMover, Spinner)", o is VaultMover || o is Spinner, Name(o.transform) + " is a " + o.GetType().Name);
            // R928 (v6 5), R958: the great scales and the guards are the parts the host sends (StateDrivenMovers: the weight on the
            // pans and the pawns the guards see, not the clock) - four bytes and GuardNetBytes a guard - written and read in the
            // hierarchy's order on every PC, within what the course state carries for a round's sections (MaxPartBytes).
            var net = frame.GetComponentsInChildren<ISectionNetPart>(true);
            Check(net.Length == 2 && net.Count(p => p is VaultScales) == 1 && net.Count(p => p is VaultGuards) == 1, "E11 " + net.Length +
                  " ISectionNetParts in the vault (the great scales and the guards wanted: " + string.Join(", ", net.Select(p => ((Component)p).name)) + ")");
            int bytes = net.Sum(p => p.NetBytes);
            Check(bytes == ScaleNetBytes + GuardNetAll, "E11 the vault's net state is " + bytes + " bytes (" + (ScaleNetBytes + GuardNetAll) +
                  " wanted: the scales' roll and pitch, 16 bits each, and GuardNetBytes a guard)");
            Check(bytes <= ChessFight.Network.PawnRushNetState.MaxPartBytes, "E11 the vault's net state (" + bytes + " bytes) is over what the course state carries for a round's " +
                  "sections (PawnRushNetState.MaxPartBytes " + ChessFight.Network.PawnRushNetState.MaxPartBytes + ")");
            // The round's seed reaches the rolls alone (RoyalVaultSection): the ramp's spawner is the only ISectionPart.
            int parts = frame.GetComponentsInChildren<ISectionPart>(true).Length;
            Check(parts == 1 && frame.GetComponentsInChildren<ISectionPart>(true).All(p => p is RollingSpawner), "E11 " + parts + " ISectionParts in the vault (the ramp's roll spawner alone wanted)");
            var spawner = content.Find(N.RampRolls);
            Check(spawner != null && spawner.GetComponent<RollingSpawner>() != null, "E11 no " + N.RampRolls + " with its RollingSpawner");
            if (spawner != null)
            {
                Expect("E11 the roll spawner in the section's frame (its rolls' lanes, holes and profile are section coordinates)",
                       L(spawner.position).sqrMagnitude < 1e-6f && Quaternion.Angle(LRot(spawner.rotation), Quaternion.identity) < .01f, Name(spawner) + " at " + V(L(spawner.position)));
                for (int i = 1; i <= R.RampRollLaneX.Length; i++)
                    Check(spawner.Find(N.RampRollGlow + " " + i) != null, "E11 " + N.RampRolls + " has no " + N.RampRollGlow + " " + i + " (its hole's glow, built in Configure)");
            }
            int finish = frame.GetComponentsInChildren<FinishZone>(true).Length;
            Check(finish == 0, "E12 " + finish + " FinishZone in the vault (the round's finish is the ending's)");
            Log("E11, E12: " + string.Join(", ", counts.Select(c => c.Found + " " + c.What)) + "; " + net.Length + " online part(s) of " + bytes + " bytes (" +
                string.Join(", ", net.Select(p => ((Component)p).name + " " + p.NetBytes)) + ", in that order), " + parts + " ISectionPart, " + finish + " finish zones");
        }

        static void E13Corridor()
        {
            float half = SectionCorridor.Half, exitZ = (float)R.ExitZ, length = SectionCorridor.Length, entryY = (float)R.Ground, exitY = (float)R.ExitY;
            foreach (var c in content.GetComponentsInChildren<Collider>(true))
            {
                if (c.isTrigger) continue;
                var b = SectionBox(c);
                bool inside = b.min.z >= -.02f && b.max.z <= exitZ + .02f;
                bool wing = b.max.z <= (float)R.SouthWallZ1 + .02f && b.min.z >= -SectionCorridor.Wall - .02f && (b.min.x >= half - .02f || b.max.x <= -half + .02f);
                Expect("E13 every solid between the entry and the exit (or a south wall beside the entrance)", inside || wing,
                       Name(c.transform) + " z " + F(b.min.z) + ".." + F(b.max.z) + ", x " + F(b.min.x) + ".." + F(b.max.x));
            }
            foreach (float x in new[] { -5.5f, 0f, 5.5f })
            {
                Measure("E13 floor 0.6 m into the entry, level with the corridor (0.06 m)", Mathf.Abs(FloorAt(new Vector3(x, entryY, .6f)) - entryY), .06, "x " + F(x));
                Measure("E13 floor 0.6 m before the exit, level with the corridor (0.06 m)", Mathf.Abs(FloorAt(new Vector3(x, exitY, exitZ - .6f)) - exitY), .06, "x " + F(x));
            }
            // The corridors' walked box (SectionCorridorValidation's) before the entry and after the exit.
            var walked = new Vector3(half - .1f, 1.5f, length * .5f - .1f);
            var before = Solids(new Vector3(0f, entryY + 1.65f, -length * .5f), walked);
            var after = Solids(new Vector3(0f, exitY + 1.65f, exitZ + length * .5f), walked);
            Check(before.Count == 0, "E13 vault solids in the corridor before the entry: " + string.Join(", ", before));
            Check(after.Count == 0, "E13 vault solids in the corridor after the exit: " + string.Join(", ", after));
        }

        static bool VaultName(string n) => n.StartsWith("RV ") || n.StartsWith(ClimbPrefix) || n.StartsWith("Cue ") || n.StartsWith("Label ");

        static void E14Names()
        {
            foreach (var r in content.GetComponentsInChildren<Renderer>(true))
                Expect("E14 every renderer named \"RV \", \"Climb \", \"Cue \" or \"Label \"", VaultName(r.name), Name(r.transform));
            // R725 fun pass: a trigger a knock judges by (YardImpact.solid: R928, the gems' plates across their swing) or lists
            // with its solids (alsoSolid) only judges or widens the box that keeps a knocked-down body let through; it collides
            // with nothing and nobody hears it. A face drawer's punch box is read by its VaultDrawerPunch alone and a wind jet's
            // box by its VaultWindJet (overlap queries, not trigger events).
            var impacts = content.GetComponentsInChildren<YardImpact>(true);
            var rooms = new HashSet<Collider>(impacts.Where(k => k.alsoSolid != null).SelectMany(k => k.alsoSolid).Where(c => c != null && c.isTrigger));
            foreach (var k in impacts)
                if (k.solid != null && k.solid.isTrigger) rooms.Add(k.solid);
            foreach (var c in content.GetComponentsInChildren<Collider>(true))
            {
                if (!c.isTrigger) Expect("E14 every solid named \"RV \", \"Climb \", \"Cue \" or \"Label \"", VaultName(c.name), Name(c.transform));
                else Expect("E14 every trigger a Checkpoint, KillVolume, YardImpact, VaultDrawerPunch or VaultWindJet, or a knock's judging or let-through zone",
                            c.GetComponent<Checkpoint>() != null || c.GetComponent<KillVolume>() != null || c.GetComponent<YardImpact>() != null || c.GetComponent<VaultDrawerPunch>() != null ||
                            c.GetComponent<VaultWindJet>() != null || (rooms.Contains(c) && VaultName(c.name) && c.GetComponents<MonoBehaviour>().Length == 0),
                            Name(c.transform));
            }
            var placeholders = content.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("RV placeholder")).Select(t => t.name).ToArray();
            Check(placeholders.Length == 0, "E14 " + placeholders.Length + " \"RV placeholder\" object(s) left: " + string.Join(", ", placeholders.Take(10)));
        }

        // ------------------------------------------------------------------ E15 the cues' places (v6)

        // A cue's pictures' box (section frame): every renderer under the cue's object, or nothing.
        static bool CueBox(string name, out Bounds box, out Transform cue)
        {
            box = new Bounds();
            var found = Named(name);
            cue = found.FirstOrDefault();
            Check(found.Count == 1, "E15 " + found.Count + " objects named " + name + " (one wanted)");
            if (cue == null) return false;
            var renderers = cue.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) { Check(false, "E15 " + name + " draws nothing"); return false; }
            box = SectionBoxOf(renderers[0]);
            foreach (var r in renderers.Skip(1)) box.Encapsulate(SectionBoxOf(r));
            return true;
        }

        // A gold lip on a floor's edge at `edge` (its north edge: the lip's max z there; its south edge: its min z), from x0 to x1,
        // on the floor at y.
        static void LipAt(string name, double x0, double x1, double edge, bool north, double y)
        {
            if (!CueBox(name, out var b, out _)) return;
            double z = north ? b.max.z : b.min.z;
            Measure("E15 every gold lip on its floor's edge, its opening's width (0.02 m)",
                    Math.Max(Math.Max(Math.Abs(b.min.x - x0), Math.Abs(b.max.x - x1)), Math.Max(Math.Abs(z - edge), Math.Abs(b.min.y - y) - .1)), .02, name + " " + V(b.min) + ".." + V(b.max));
        }

        // A rim inside a round top (centre x, z, radius r) and on it (y), riding `root` if one is given.
        static void RimOn(string name, Transform root, double x, double z, double r, double y, string tally)
        {
            if (!CueBox(name, out var b, out var cue)) return;
            if (root != null) Expect("E15 every rim on a moving top rides it (the piston rows', the bridge's coins', the pans')", RidesOn(cue, root), Name(cue));
            Measure(tally, Math.Max(Math.Max(Math.Max(b.max.x - (x + r), (x - r) - b.min.x), Math.Max(b.max.z - (z + r), (z - r) - b.min.z)), Math.Abs(b.min.y - y) - .1), .02,
                    name + " " + V(b.min) + ".." + V(b.max));
        }

        // R928: every cue where spec v6 and the builders put it (P8 checks what each shows when), 0.02 m:
        //   gold lips  the forecourt's take-offs, J1's coin landings, J1's and the landing's crossing, the walk's drop, the
        //              terrace's and the mint landing's launch lips: on their floor's edge, their opening's width
        //   rims       on every fixed stack's top; riding every piston row's top (its hop ring), every bridge coin (its gold
        //              rim), every scale pan and every tile: inside its top, on it
        //   lamps      J1's behind its landings; each gem's on its take-off row's top toward its far edge (riding the piston
        //              where the row has one); R929: each bridge coin's on its boss, riding it; each hammer's sleeve round its
        //              posts on the seam's line, outside the bridge, under the axle; each file's over its file at ClimbLampY in
        //              front of the face; R929: each face drawer's riding it on its front's lower half, and its grey handle;
        //              each roof drawer's riding its face and on its cabinet's two ends over the joints' rails; each
        //              wind jet's in its nozzles and on its wall's two ends, its streaks inside its box; the round door's three
        //              over the opening, 3 · 2 · 1 from the west, and its two countdowns either side
        static void E15CuePlaces()
        {
            const double near = .02;
            float lift = .1f;   // how far over a floor a lamp may stand (lamps are a few centimetres thick)
            double lane = R.TowerLaneX, cross = R.BridgeCrossHalf, mid = R.BridgeCoinX;
            // Gold lips.
            foreach (int side in new[] { -1, 1 })
            {
                string s = side < 0 ? "W" : "E";
                LipAt("Cue forecourt lip " + s, side * lane - R.TowerTakeoffHalf, side * lane + R.TowerTakeoffHalf, R.ForecourtZ1, true, R.Ground);
                LipAt("Cue J1 lip " + s, side * lane - R.J1LandingHalf, side * lane + R.J1LandingHalf, R.J1Z0, false, R.Gallery);
            }
            LipAt("Cue J1 lip bridge", mid - cross, mid + cross, R.J1Z1, true, R.Gallery);
            LipAt("Cue landing lip bridge", mid - cross, mid + cross, R.LandingZ0, false, R.Gallery);
            LipAt("Cue drop lip", R.RoofWalkX0, R.RoofWalkX1, R.RoofZ1, true, R.Roof);
            foreach (int column in Columns)
            {
                string s = column < 0 ? "W" : "E";
                double x = R.ScalePanCentreX(column);
                LipAt("Cue terrace lip " + s, x - R.ScaleLipHalf, x + R.ScaleLipHalf, R.TerraceZ1, true, R.Terrace);
                LipAt("Cue mint landing lip " + s, x - R.ScaleLipHalf, x + R.ScaleLipHalf, R.MintLandingZ0, false, R.Terrace);
            }
            // Rims: the fixed stacks', the piston rows' rings, the bridge coins' gold rims (and their lamps), the pans'.
            for (int k = 1; k <= R.TowerCount; k++)
                for (int side = -1; side <= 1; side += 2)
                {
                    string s = side < 0 ? "W" : "E";
                    if (R.TowerMoves(k))
                        RimOn("Cue coin ring " + s + k, content.Find(N.CoinPiston(k, side)), side * lane, R.TowerZ(k), R.TowerDiameter(k) / 2, R.TowerTop(k),
                              "E15 every hop ring rides its piston row, inside its top, on it (0.02 m)");
                    else
                        RimOn("Cue coin rim " + s + k, null, side * lane, R.TowerZ(k), R.TowerDiameter(k) / 2, R.TowerTop(k), "E15 every fixed stack's rim inside its top, on it (0.02 m)");
                }
            for (int i = 0; i < R.BridgeCoinCount; i++)
            {
                RimOn("Cue bridge coin " + (i + 1), content.Find(N.BridgeCoin(i)), mid, R.BridgeCoinZ(i), R.BridgeCoinDiameter / 2, R.Gallery,
                      "E15 every bridge coin's gold rim rides it, inside its top, on it (0.02 m)");
                // R929: its lamp (BridgeCoinCue) on its boss, on the axis, riding it.
                string lamp = "Cue bridge coin " + (i + 1) + " lamp";
                if (CueBox(lamp, out var cl, out var coinCue))
                {
                    Expect("E15 every bridge coin's lamp rides it", RidesOn(coinCue, content.Find(N.BridgeCoin(i))), Name(coinCue));
                    Measure("E15 every bridge coin's lamp on its axis, on its top, within a metre of the axis (0.02 m)",
                            Math.Max(Math.Max(Math.Abs(cl.center.x - mid), Math.Abs(cl.center.z - R.BridgeCoinZ(i))), Math.Max(Math.Abs(cl.min.y - R.Gallery) - lift, cl.extents.x - 1)),
                            near, lamp + " " + V(cl.min) + ".." + V(cl.max));
                }
            }
            foreach (int row in Rows)
                foreach (int column in Columns)
                    RimOn("Cue scale pan rim " + (row < 0 ? "S" : "N") + (column < 0 ? "W" : "E"), PanRoot(column, row), R.ScalePanCentreX(column), R.ScalePanCentreZ(row),
                          R.ScalePanDiameter / 2, R.Terrace, "E15 every scale pan's rim rides it, inside its top, on it (0.02 m)");
            int rims = 0;
            for (int file = 1; file <= R.BoardFiles; file++)
                for (int rank = 2; rank < R.BoardRanks; rank++)
                {
                    string tile = N.BoardTile(file, rank), rim = "Cue board rim " + tile.Substring(tile.Length - 2);
                    var found = Named(rim);
                    Expect("E15 a rim riding every tile", found.Count == 1 && RidesOn(found[0], content.Find(tile)), rim + ": " + found.Count);
                    if (found.Count != 1) continue;
                    rims++;
                    var renderers = found[0].GetComponentsInChildren<Renderer>(true);
                    if (renderers.Length == 0) continue;
                    var b = SectionBoxOf(renderers[0]);
                    foreach (var r in renderers.Skip(1)) b.Encapsulate(SectionBoxOf(r));
                    double x0 = R.BoardSquareX(file) - R.BoardTile / 2, z0 = R.BoardSquareZ(rank) - R.BoardTile / 2;
                    Measure("E15 every tile's rim on its top's edges (0.02 m)", Math.Max(Math.Max(Math.Abs(b.min.x - x0), Math.Abs(b.max.x - (x0 + R.BoardTile))),
                            Math.Max(Math.Max(Math.Abs(b.min.z - z0), Math.Abs(b.max.z - (z0 + R.BoardTile))), Math.Abs(b.min.y - R.Finale) - lift)), near, rim + " " + V(b.min) + ".." + V(b.max));
                }
            // J1's lamps behind its landing lips; the gems' lane lamps.
            for (int side = -1; side <= 1; side += 2)
            {
                string lamp = "Cue J1 lamp " + (side < 0 ? "W" : "E");
                if (CueBox(lamp, out var b, out _))
                    Measure("E15 J1's lamps behind its landing openings, their width, on J1 (0.02 m)",
                            Math.Max(Math.Max(Math.Abs(b.min.x - (side * lane - R.J1LandingHalf)), Math.Abs(b.max.x - (side * lane + R.J1LandingHalf))),
                                     Math.Max(Math.Max(R.J1Z0 - b.min.z, b.max.z - (R.J1Z0 + .5)), Math.Abs(b.min.y - R.Gallery) - lift)), near, lamp + " " + V(b.min) + ".." + V(b.max));
                for (int i = 0; i < R.GemCount; i++)
                {
                    int row = R.GemRow[i];
                    string gem = "Cue gem lamp " + R.GemName[i] + (side < 0 ? " W" : " E");
                    if (!CueBox(gem, out var g, out var gemCue)) continue;
                    if (R.TowerMoves(row)) Expect("E15 the gems' lane lamps ride their take-off row's pistons", RidesOn(gemCue, content.Find(N.CoinPiston(row, side))), Name(gemCue));
                    double x = side * lane, z = R.TowerZ(row), r = R.TowerDiameter(row) / 2;
                    Measure("E15 the gems' lane lamps on their take-off row's tops between their middles and their far edges (0.02 m)",
                            Math.Max(Math.Max(Math.Max(g.max.x - (x + r), (x - r) - g.min.x), Math.Max(z - g.min.z, g.max.z - (z + r))), Math.Abs(g.min.y - R.TowerTop(row)) - lift),
                            near, gem + " " + V(g.min) + ".." + V(g.max));
                }
            }
            // The hammers' lamps: a sleeve round each post, on the seam's line, outside the bridge, from over the coins to under the
            // axle.
            for (int i = 0; i < R.HammerAxleZ.Length; i++)
                foreach (string end in new[] { " W", " E" })
                {
                    string lamp = "Cue hammer lamp " + (i + 1) + end;
                    var post = NamedCollider("RV hammer post " + (i + 1) + end);
                    if (!CueBox(lamp, out var b, out _) || post == null) { Check(post != null, "E15 no RV hammer post " + (i + 1) + end); continue; }
                    var pb = SectionBox(post);
                    Measure("E15 every hammer lamp round its post on the seam's line, outside the bridge, between the coins' top and the axle (0.02 m)",
                            Math.Max(Math.Max(Math.Abs(b.center.x - pb.center.x), Math.Abs(b.center.z - R.HammerAxleZ[i])),
                                     Math.Max(Math.Max(R.Gallery - b.min.y, b.max.y - (R.Gallery + R.HammerAxleAbove)), R.BridgeCoinDiameter / 2 + 1 - Math.Abs(b.center.x - mid))),
                            near, lamp + " " + V(b.min) + ".." + V(b.max));
                }
            // The climb face's lamps (R929): each file's over its file at ClimbLampY just in front of the fronts; each cell's riding
            // its drawer, on the front's face (at most LipThick-ish proud of it), inside its file and in its cell's lower half -
            // the edge a climber below it sees; and each drawer's handle, a grey picture riding it on its front.
            for (int f = 0; f < R.ClimbFiles; f++)
            {
                double x = R.ClimbFileX(f), front = R.ClimbFaceFrontZ, wide = R.ClimbFileWide;
                if (CueBox(N.ClimbFileLamp(f), out var b, out _))
                    Measure("E15 every file lamp over its file at ClimbLampY in front of the face (0.02 m)",
                            Math.Max(Math.Max(Math.Abs(b.center.x - x), Math.Abs(b.center.y - R.ClimbLampY)), b.max.z - front), near, N.ClimbFileLamp(f) + " " + V(b.min) + ".." + V(b.max));
                for (int r = 0; r < R.ClimbRows; r++)
                {
                    var drawer = content.Find(N.ClimbDrawer(f, r));
                    string lamp = N.ClimbCellLamp(f, r);
                    if (CueBox(lamp, out var c, out var cellCue))
                    {
                        Expect("E15 every face drawer's lamp rides its drawer", RidesOn(cellCue, drawer), Name(cellCue));
                        double y0 = R.ClimbCellY0(r), half = (y0 + R.ClimbCellY1(r)) / 2;
                        Measure("E15 every face drawer's lamp on its front's lower half, inside its file, at most 0.05 m proud of the face (0.02 m)",
                                Math.Max(Math.Max(Math.Abs(c.center.x - x), c.size.x - wide), Math.Max(Math.Max(y0 - c.min.y, c.max.y - half), Math.Max(c.max.z - front, front - .05 - c.min.z))),
                                near, lamp + " " + V(c.min) + ".." + V(c.max));
                    }
                    var handles = drawer != null ? drawer.GetComponentsInChildren<Transform>(true).Where(t => t.name == N.ClimbDrawerHandle).ToList() : new List<Transform>();
                    Expect("E15 every face drawer carries one handle, a picture with no collider, on its front", handles.Count == 1 && handles[0].GetComponent<Collider>() == null &&
                           handles[0].GetComponent<Renderer>() != null && SectionBoxOf(handles[0].GetComponent<Renderer>()).max.z <= front + near,
                           (drawer != null ? Name(drawer) : "no " + N.ClimbDrawer(f, r)) + ": " + handles.Count + " handle(s)");
                }
            }
            // The gauntlet's lamps: each roof drawer's face lamp riding it and its cabinet's end lamps; each wind jet's lamps in its
            // nozzles and on its wall's ends, and its streaks inside its box.
            float over = (float)(R.Roof + R.RailTall + R.RailThick / 2);   // the joints' rails' caps' top
            for (int i = 0; i < R.DrawerZ.Length; i++)
            {
                int side = R.DrawerSide[i], cell = R.DrawerCell[i];
                double edge = R.RoofWalkX + side * R.RoofWalkHalf;
                string face = "Cue roof drawer face " + (i + 1), ends = "Cue roof drawer lamp " + (i + 1);
                if (CueBox(face, out var f, out var faceCue))
                {
                    Expect("E15 every roof drawer's face lamp rides its drawer", RidesOn(faceCue, content.Find(N.RoofDrawer(i))), Name(faceCue));
                    Measure("E15 every roof drawer's face lamp on its face, along its length (0.02 m)",
                            Math.Max(Math.Abs(f.center.x - edge) - .03, Math.Max(R.DrawerZ[i] - R.DrawerLong / 2 - f.min.z, f.max.z - (R.DrawerZ[i] + R.DrawerLong / 2))), near, face + " " + V(f.min) + ".." + V(f.max));
                }
                if (CueBox(ends, out var e, out _))
                    Measure("E15 every cabinet's end lamps on its two ends at the walk's edge, over the joints' rails (0.02 m)",
                            Math.Max(Math.Max(Math.Abs(e.min.z - R.RoofCellZ0(cell)) - .03, Math.Abs(e.max.z - R.RoofCellZ1(cell)) - .03),
                                     Math.Max(Math.Abs((side > 0 ? e.min.x : e.max.x) - edge), Math.Max(over - e.min.y, side * (edge - e.center.x)))), near, ends + " " + V(e.min) + ".." + V(e.max));
            }
            for (int i = 0; i < R.WindPhase.Length; i++)
            {
                int side = R.WindSide[i];
                double edge = R.RoofWalkX + side * R.RoofWalkHalf;
                string lamp = "Cue wind " + (i + 1) + " lamp", streaks = "Cue wind " + (i + 1) + " streaks";
                if (CueBox(lamp, out var b, out _))
                    Measure("E15 every wind jet's lamps in its nozzles on the wall's face and on the wall's two ends (0.02 m)",
                            Math.Max(Math.Max(Math.Abs(b.min.z - R.WindZ0(i)) - .03, Math.Abs(b.max.z - R.WindZ1(i)) - .03),
                                     Math.Max(Math.Abs((side > 0 ? b.min.x : b.max.x) - edge) - .03, Math.Max(R.Roof - b.min.y, b.max.y - (R.Roof + R.WindWallTall)))), near,
                            lamp + " " + V(b.min) + ".." + V(b.max));
                if (CueBox(streaks, out var s, out _))
                    Measure("E15 every wind jet's streaks inside its box (0.02 m)",
                            Math.Max(Math.Max(Math.Max(R.RoofWalkX0 - s.min.x, s.max.x - R.RoofWalkX1), Math.Max(R.Roof - s.min.y, s.max.y - (R.Roof + R.WindBoxTall))),
                                     Math.Max(R.WindZ0(i) - s.min.z, s.max.z - R.WindZ1(i))), near, streaks + " " + V(s.min) + ".." + V(s.max));
            }
            // R958: each guard's lamp riding its aim on its shako's front - over its head, in front of its shoulder, on its middle
            // line - and its "!" straight over its head, about GuardAlertOver over its shoulder (some 0.4 m over the shako; R958b:
            // the head over the gun, no longer round it), facing -z (toward the pawns coming on, as the signs do).
            const double GuardAlertOver = 1.15, GuardAlertSlack = .3;
            var guardRoot = content.Find(N.Guards);
            var guards = guardRoot != null ? guardRoot.GetComponent<VaultGuards>() : null;
            for (int g = 0; g < R.GuardCount; g++)
            {
                var aim = guards != null ? guards.Aim(g) : null;
                if (aim == null) { Check(false, "E15 no aim for " + N.Guard(g)); continue; }
                if (CueBox(N.GuardLamp(g), out var b, out var lampCue))
                {
                    var on = aim.InverseTransformPoint(W(b.center));
                    Expect("E15 every guard's lamp rides its aim", RidesOn(lampCue, aim), Name(lampCue));
                    Expect("E15 every guard's lamp on its shako's front: over its head, in front of its shoulder, on its middle line", on.y > .3f && on.y < .7f && on.z > .1f && on.z < .4f &&
                           Mathf.Abs(on.x) < .02f, N.GuardLamp(g) + " at " + V(on) + " on its aim");
                }
                var alerts = Named(N.GuardAlert(g));
                Check(alerts.Count == 1, "E15 " + alerts.Count + " objects named " + N.GuardAlert(g) + " (one wanted)");
                if (alerts.Count != 1) continue;
                Vector3 at = L(alerts[0].position), shoulder = L(aim.position);
                Measure("E15 every guard's \"!\" straight over its head (0.02 m)", Math.Max(Mathf.Abs(at.x - shoulder.x), Mathf.Abs(at.z - shoulder.z)), near,
                        N.GuardAlert(g) + " at " + V(at) + ", the shoulder " + V(shoulder));
                Measure("E15 every guard's \"!\" about GuardAlertOver over its shoulder (0.3 m)", Math.Abs(at.y - shoulder.y - GuardAlertOver), GuardAlertSlack,
                        N.GuardAlert(g) + " " + F(at.y - shoulder.y) + " m over the shoulder");
                Measure("E15 every guard's \"!\" facing -z like the signs (0.5°)", Quaternion.Angle(LRot(alerts[0].rotation), Quaternion.identity), .5, N.GuardAlert(g), "°");
            }
            // The round door's lamps and countdowns.
            float top = (float)(R.Finale + R.DoorCentreAbove + R.DoorOpeningRadius);
            var lampX = new float[4];
            for (int n = 1; n <= 3; n++)
                if (CueBox("Cue door lamp " + n, out var b, out _))
                {
                    lampX[n] = b.center.x;
                    Expect("E15 the door's lamps over the opening on the wall's south face", b.min.y > top && Mathf.Abs(b.center.x) <= R.DoorOpeningRadius && b.max.z <= R.DoorWallZ0 + near &&
                           b.min.z >= R.DoorWallZ0 - .3, "Cue door lamp " + n + " " + V(b.min) + ".." + V(b.max));
                }
            Expect("E15 the door's lamps read 3 · 2 · 1 from the west", lampX[3] < lampX[2] && lampX[2] < lampX[1], "x " + F(lampX[3]) + ", " + F(lampX[2]) + ", " + F(lampX[1]));
            foreach (int side in new[] { -1, 1 })
            {
                var found = Named("Cue door countdown " + (side < 0 ? "W" : "E"));
                var text = found.Count == 1 ? found[0].GetComponent<TextMesh>() : null;
                var cue = found.Count == 1 ? found[0].GetComponent<VaultCue>() : null;
                Check(text != null && cue != null && cue.IsText, "E15 no countdown text cue " + (side < 0 ? "W" : "E") + " (" + found.Count + " found)");
                if (text == null) continue;
                var at = L(text.transform.position);
                Expect("E15 the door's countdowns either side of the opening on the wall's south face", at.x * side > R.DoorOpeningRadius && Math.Abs(at.z - R.DoorWallZ0) <= .1 && at.y > R.Finale,
                       Name(text.transform) + " at " + V(at));
            }
            Log("E15: the cues' places checked, " + rims + " tile rims");
        }

        // ------------------------------------------------------------------ E16 face rays

        // RoyalClockTowerValidation's rays: from where a pawn would stand, toward a face, the first solid within FaceReach.
        // A face to climb must be the named "Climb ..." part, held (no NoClimbSurface or GrabOnlySurface on it or above it)
        // and upright (the boxes' faces are); a face that must not be climbed must be the named part, refused by the climber
        // itself (NoClimbSurface or GrabOnlySurface on the collider's own object: RagdollPawn.ClimbableHit).
        const float FaceReach = 4f;
        static int faceRays, faceBad;

        static void FaceRay(string what, bool climb, string wanted, Vector3 from, Vector3 dir)
        {
            faceRays++;
            bool hit = Physics.Raycast(W(from), frame.TransformDirection(dir), out var h, FaceReach, ~0, QueryTriggerInteraction.Ignore);
            bool named = hit && h.collider.name == wanted;
            bool ok = climb
                ? hit && named && h.collider.name.StartsWith(ClimbPrefix) && !Unclimbable(h.collider.transform) && Mathf.Abs(LDir(h.normal).y) < .01f
                : hit && named && Refused(h.collider);
            if (!ok) faceBad++;
            string got = hit ? Name(h.collider.transform) + (climb ? (Unclimbable(h.collider.transform) ? " (cannot be held)" : " (can be held)") : Refused(h.collider) ? " (refused)" : " (can be held)") +
                               " at " + F(h.distance) + " m, normal " + V(LDir(h.normal))
                             : "nothing within " + F(FaceReach) + " m";
            Expect(climb ? "E16 the climb face can be held there" : "E16 faces that must not be climbed are refused", ok, what + ": " + got + ", wanted " + wanted);
            Log("E16 " + (ok ? "ok    " : "WRONG ") + what + " from " + V(from) + ": " + got + ", wanted " + wanted + (climb ? " to climb" : " refused"));
        }

        static void E16Faces()
        {
            faceRays = faceBad = 0;
            Vector3 n1 = Vector3.forward, s1 = Vector3.back, e1 = Vector3.right, w1 = Vector3.left;
            float stand = (float)R.ClimbStandZ;
            Func<int, float> rowMid = r => (float)((R.ClimbCellY0(r) + R.ClimbCellY1(r)) / 2);
            int topRow = R.ClimbRows - 1, midRow = R.ClimbRows / 2, midFile = R.ClimbFiles / 2;
            // R929: the climb face on every cell's front (its middle), at its two sides (low, middle and top rows), across the
            // fronts' seams between files (the same rows) and between rows (the middle file), and just under its top: no gap a
            // hand could slip through, nothing NoClimb in front of it.
            for (int f = 0; f < R.ClimbFiles; f++)
                for (int r = 0; r < R.ClimbRows; r++)
                    FaceRay("cell " + N.Cell(f, r) + ", its drawer front", true, N.ClimbDrawerFront(f, r), new Vector3((float)R.ClimbFileX(f), rowMid(r), stand), n1);
            var rays = new[] { 0, midRow, topRow };
            foreach (float x in new[] { (float)R.FaceX0 + .05f, (float)R.FaceX1 - .05f })
                foreach (int r in rays)
                    FaceRay("the face's side at x " + F(x) + ", row " + r, true, N.ClimbDrawerFront(R.ClimbFileAt(x), r), new Vector3(x, rowMid(r), stand), n1);
            for (int f = 1; f < R.ClimbFiles; f++)
                foreach (int r in rays)
                {
                    float seam = (float)(R.FaceX0 + f * R.ClimbFileWide);
                    FaceRay("the fronts' seam between files " + (f - 1) + " and " + f + ", row " + r + ", west of it", true, N.ClimbDrawerFront(f - 1, r), new Vector3(seam - .02f, rowMid(r), stand), n1);
                    FaceRay("the fronts' seam between files " + (f - 1) + " and " + f + ", row " + r + ", east of it", true, N.ClimbDrawerFront(f, r), new Vector3(seam + .02f, rowMid(r), stand), n1);
                }
            float middle = (float)R.ClimbFileX(midFile);
            for (int r = 1; r < R.ClimbRows; r++)
            {
                float seam = (float)R.ClimbCellY0(r);
                FaceRay("the fronts' seam between rows " + (r - 1) + " and " + r + ", under it", true, N.ClimbDrawerFront(midFile, r - 1), new Vector3(middle, seam - .02f, stand), n1);
                FaceRay("the fronts' seam between rows " + (r - 1) + " and " + r + ", over it", true, N.ClimbDrawerFront(midFile, r), new Vector3(middle, seam + .02f, stand), n1);
            }
            FaceRay("just under the face's top", true, N.ClimbDrawerFront(midFile, topRow), new Vector3(middle, (float)R.FaceTop - .02f, stand), n1);
            FaceRay("just over the face's foot", true, N.ClimbDrawerFront(midFile, 0), new Vector3(middle, (float)R.FaceFoot + .02f, stand), n1);

            // R928 (v6 4): the face's cheeks beside its ends (R929: on the low and middle rows; over the cheeks' tops at Roof - 1
            // the apron's rails stand, from the top row up), the landing's north rails beside the face; the vault block's faces
            // over the pit beside the walk (a cell's open side: low on the block, high on the walk's slab - never at Roof - 1, the
            // seam between the two), its north face over the terrace and the apron's piece's sides.
            foreach (int side in new[] { -1, 1 })
            {
                string s = side < 0 ? "W" : "E";
                float cheek = (float)(side < 0 ? R.FaceX0 - R.RailThick / 2 : R.FaceX1 + R.RailThick / 2);
                FaceRay("the climb face's cheek " + s + ", row 0", false, "RV climb face cheek " + s, new Vector3(cheek, rowMid(0), stand), n1);
                FaceRay("the climb face's cheek " + s + ", row " + midRow, false, "RV climb face cheek " + s, new Vector3(cheek, rowMid(midRow), stand), n1);
                FaceRay("the apron's rail " + s + " over the cheek, row " + topRow, false, "RV rail apron " + s, new Vector3(cheek, rowMid(topRow), stand), n1);
                FaceRay("the apron's rail " + s + " over the cheek", false, "RV rail apron " + s, P(cheek, R.Roof + .6, R.ClimbStandZ), n1);
                FaceRay("the landing's north rail " + s + " beside the face", false, "RV rail landing N-" + s, P(side * (R.FaceX1 + R.LandingX1) / 2, R.Gallery + .6, R.ClimbStandZ), n1);
                FaceRay("the vault block's apron piece's " + s + " side", false, N.VaultBlock, P(side * (R.ApronX1 + 1), R.Roof - 2, (R.ApronZ0 + R.ApronZ1) / 2), side < 0 ? e1 : w1);
            }
            for (int c = 0; c < R.RoofCellCount; c++)
            {
                int open = -R.RoofCellSide[c];
                float z = (float)((R.RoofCellZ0(c) + R.RoofCellZ1(c)) / 2), x = (float)(R.RoofWalkX + open * (R.RoofWalkHalf + 1.5));
                var toward = open < 0 ? e1 : w1;
                FaceRay("roof cell " + (c + 1) + "'s open side, the vault block (low)", false, N.VaultBlock, P(x, R.Roof - 2, z), toward);
                FaceRay("roof cell " + (c + 1) + "'s open side, the walk's slab", false, N.RoofWalk, P(x, R.Roof - .5, z), toward);
            }
            FaceRay("the vault block's north face, from the terrace", false, N.VaultBlock, P(R.RoofWalkX, R.Terrace + .6, R.TerraceZ0 + 1), s1);
            // The gauntlet's devices: each cabinet's face over its drawer, a roof drawer half out, each wind wall.
            for (int i = 0; i < R.DrawerZ.Length; i++)
            {
                int side = R.DrawerSide[i];
                FaceRay("roof cabinet " + (i + 1) + "'s face, over its drawer", false, N.Cabinet(i), P(R.RoofWalkX, R.Roof + R.CabinetTall - .5, R.DrawerZ[i]), side > 0 ? e1 : w1);
            }
            Posed(content.Find(N.RoofDrawer(0)), P(-R.DrawerSide[0] * R.DrawerTravel / 2, 0, 0), Quaternion.identity, () =>
                FaceRay("roof drawer 1's face, half out", false, N.RoofDrawerBox, P(R.RoofWalkX - R.DrawerSide[0] * (R.RoofWalkHalf - .5), R.Roof + 1, R.DrawerZ[0]), R.DrawerSide[0] > 0 ? e1 : w1));
            for (int i = 0; i < R.WindPhase.Length; i++)
                FaceRay("wind wall " + (i + 1) + ", from its cell", false, N.WindWall(i), P(R.RoofWalkX, R.Roof + 1, (R.WindZ0(i) + R.WindZ1(i)) / 2), R.WindSide[i] > 0 ? e1 : w1);
            // A face drawer's body, out (its neighbours in): the strip of its side between its front and the face - R929, the
            // middle cell's from the west and the east, and the top row's middle drawer's from the west.
            foreach (var cell in new[] { new Vector2Int(midFile, midRow), new Vector2Int(midFile, topRow) })
            {
                int f = cell.x, r = cell.y;
                Posed(content.Find(N.ClimbDrawer(f, r)), new Vector3(0f, 0f, -(float)R.ClimbDrawerTravel), Quaternion.identity, () =>
                {
                    float z = (float)(R.ClimbFaceFrontZ - (R.ClimbDrawerTravel - R.ClimbPlate) / 2), x = (float)R.ClimbFileX(f), half = (float)R.ClimbFileWide / 2;
                    FaceRay("face drawer " + N.Cell(f, r) + "'s body, out, from the west", false, N.ClimbDrawerBody(f, r), new Vector3(x - half - .3f, rowMid(r), z), e1);
                    if (r == midRow) FaceRay("face drawer " + N.Cell(f, r) + "'s body, out, from the east", false, N.ClimbDrawerBody(f, r), new Vector3(x + half + .3f, rowMid(r), z), w1);
                });
            }
            // The bridge: the hammer heads hanging over the seams, their posts, each turning coin's side.
            for (int i = 0; i < R.HammerAxleZ.Length; i++)
            {
                FaceRay("hammer " + (i + 1) + "'s head", false, N.HammerHead, P(R.HammerAxleX, R.Gallery + .8, R.HammerAxleZ[i] - 3), n1);
                FaceRay("hammer " + (i + 1) + "'s west post", false, "RV hammer post " + (i + 1) + " W", P(R.BridgeCoinX - R.BridgeCoinDiameter / 2 - .5, R.Gallery + 1, R.HammerAxleZ[i]), w1);
                FaceRay("hammer " + (i + 1) + "'s east post", false, "RV hammer post " + (i + 1) + " E", P(R.BridgeCoinX + R.BridgeCoinDiameter / 2 + .5, R.Gallery + 1, R.HammerAxleZ[i]), e1);
            }
            for (int i = 0; i < R.BridgeCoinCount; i++)
                FaceRay("bridge coin " + (i + 1) + "'s side", false, N.BridgeCoinDeck, P(R.BridgeCoinX + R.BridgeCoinDiameter / 2 + 1.5, R.Gallery - R.BridgeCoinThick / 2, R.BridgeCoinZ(i)), w1);
            // The coin stacks' sides, each from the floor before it, and J1's edge from the last row.
            for (int s = -1; s <= 1; s += 2)
            {
                double x = s * R.TowerLaneX;
                FaceRay("coin row 1's side (" + (s < 0 ? "W" : "E") + "), from the forecourt", false, N.Coin(1, s), P(x, R.Ground + .3, R.ForecourtZ1 + .2), n1);
                for (int k = 2; k <= R.TowerCount; k++)
                    FaceRay("coin row " + k + "'s side (" + (s < 0 ? "W" : "E") + "), from row " + (k - 1), false, N.Coin(k, s),
                            P(x, R.TowerTop(k - 1) + .3, R.TowerZ(k) - R.TowerDiameter(k) / 2 - .4), n1);
                FaceRay("J1's south face (" + (s < 0 ? "W" : "E") + "), from row " + R.TowerCount, false, N.J1, P(x, R.TowerTop(R.TowerCount) + .3, R.J1Z0 - .4), n1);
            }
            // R928 (v6 2): each gem's stone, hanging.
            for (int i = 0; i < R.GemCount; i++)
                FaceRay("the gem " + R.GemName[i] + ", hanging", false, N.GemStone, P(R.GemPivotX - 1.5, R.GemPivotY(i) - R.GemShaft, R.GemPivotZ(i)), e1);
            // The scales: a pan's deck's side from the terrace's lip, the post from between the pans.
            foreach (int column in Columns)
                FaceRay("the scales' " + (column < 0 ? "west" : "east") + " south pan's side, from the lip", false, N.ScalePanDeck,
                        P(R.ScalePanCentreX(column), R.Terrace - R.ScalePanThick / 2, R.TerraceZ1 + .1), n1);
            FaceRay("the scales' post", false, N.ScalePost, P(R.ScalePostX - 1.5, R.Terrace + 1, R.ScalePostZ), e1);
            // The rails a pawn presses against, the hall's walls and the mint hall's, the ramp's, the door wall's, the board's and
            // the runout's.
            FaceRay("the forecourt's north rail", false, "RV rail forecourt N-mid", P(R.BridgeCoinX, R.Ground + .6, R.ForecourtZ1 - 1), n1);
            FaceRay("the hall's west wall, from the forecourt", false, "RV wall W", P(R.ForecourtX0 + 1, R.Ground + 1.5, (R.ForecourtZ0 + R.ForecourtZ1) / 2), w1);
            FaceRay("J1's north rail", false, "RV rail J1 N-E", P((R.BridgeCrossHalf + R.J1X1) / 2, R.Gallery + .6, R.J1Z1 - 1), n1);
            FaceRay("J1's west rail", false, "RV rail J1 W", P(R.J1X0 + 1, R.Gallery + .6, (R.J1Z0 + R.J1Z1) / 2), w1);
            FaceRay("the climb landing's west rail", false, "RV rail landing W", P(R.LandingX0 + 1, R.Gallery + .6, (R.LandingZ0 + R.LandingZ1) / 2), w1);
            FaceRay("the apron's east rail", false, "RV rail apron E", P(R.ApronX1 - 1, R.Roof + .6, (R.ApronZ0 + R.ApronZ1) / 2), e1);
            FaceRay("a roof joint's west rail", false, "RV rail roof joint 2 W", P(R.RoofWalkX0 + 1, R.Roof + .6, (R.RoofCellZ1(0) + R.RoofCellZ0(1)) / 2), w1);
            FaceRay("the terrace's north rail", false, "RV rail terrace N-mid", P(R.ScalePostX, R.Terrace + .6, R.TerraceZ1 - 1), n1);
            FaceRay("the terrace's west rail", false, "RV rail terrace W", P(R.TerraceX0 + 1, R.Terrace + .6, (R.TerraceZ0 + R.TerraceZ1) / 2), w1);
            // R928: west of the mint hall's west wall (x -8.6..-8), which stands on the same line from the mouth on.
            FaceRay("the hall's north wall, from the mint landing", false, "RV wall N-W", P(R.MintLandingX0 + .2, R.Terrace + 1, R.MintLandingZ1 - 1), n1);
            FaceRay("the mint landing's north rail beside the ramp", false, "RV rail mint landing N-W", P((-R.MintHallHalf + R.RampX0) / 2, R.Terrace + .6, R.MintLandingZ1 - 1), n1);
            double rampZ = (R.RampZ0 + R.RampZ1) / 2;
            FaceRay("the coin chute ramp's west rail", false, "RV rail ramp W", P(R.RampX0 + 1, R.RollProfile(R.RampRollProfileZ, R.RampRollProfileY, rampZ) + .6, rampZ), w1);
            FaceRay("the balcony's south rail beside the ramp", false, "RV rail balcony S-W", P((R.BalconyX0 + R.RampX0) / 2, R.Finale + .6, R.BalconyZ0 + 1), s1);
            FaceRay("the mint hall's west wall, from the balcony", false, "RV mint wall W", P(R.BalconyX0 + .5, R.Finale + 1, (R.BalconyZ0 + R.BalconyZ1) / 2), w1);
            FaceRay("the door wall's west part, from the balcony", false, "RV door wall W", P(R.BalconyX0 + 2, R.Finale + 1, R.DoorWallZ0 - 1), n1);
            FaceRay("the board's west wall", false, "RV board wall W", P(R.BoardX0 + 1, R.Finale + 1, (R.BoardZ0 + R.BoardZ1) / 2), w1);
            FaceRay("the runout's west wall", false, "RV runout wall W", P(-R.RunoutHalf + 1, R.Finale + 1, (R.RunoutZ0 + R.ArchZ0) / 2), w1);
            // The vault door (R1003: a leaf on a hinge): shut, its plate from the balcony and the hinge's post from west of it;
            // open, the plug's back from the balcony's middle and the doorway's sides from its middle (the polygon's sides over
            // the floor; R928: the floor cuts the opening, so the lowest ones are the sill's neighbours).
            var leaf = content.Find(N.VaultDoor);
            var hinge = P(R.DoorHingeX, R.Finale, R.DoorHingeZ);
            if (leaf != null)
            {
                Posed(leaf, hinge - leaf.localPosition, Quaternion.Inverse(leaf.localRotation), () =>
                {
                    // R1003 (12-04): the leaf's face part over the plate, beside the handle wheel's guard.
                    FaceRay("the vault door's face, shut, from the balcony", false, RoyalVaultBuilder.VaultDoorFace, P(-2.2, R.Finale + R.DoorCentreAbove, R.DoorHingeZ - 1), n1);
                    FaceRay("the vault door's hinge post, from the balcony west of it", false, N.VaultDoorHinge + " post", P(R.DoorHingeX - 1.5, R.Finale + 2.5, R.DoorHingeZ), e1);
                });
                var open = Quaternion.Euler(0f, -(float)R.DoorSwingDegrees, 0f);
                Posed(leaf, hinge - leaf.localPosition, Quaternion.Inverse(leaf.localRotation) * open, () =>
                {
                    FaceRay("the vault door's plug, open, from the balcony's middle", false, N.VaultDoorPlug, P(1, R.Finale + R.DoorCentreAbove + 2, R.DoorHingeZ - R.DoorHingeX), e1);   // over the cam
                    var middle = P(0, R.Finale + R.DoorCentreAbove, R.DoorZ);
                    foreach (int i in new[] { 2, 6, 9, 15 })
                    {
                        float a = i * 22.5f * Mathf.Deg2Rad;
                        FaceRay("the doorway's side at " + F(i * 22.5) + "°, the door open", false, "RV doorway corner " + i, middle, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f));
                    }
                });
            }
            else Check(false, "E16 no " + N.VaultDoor);
            // R958: each guard's ledge, from the hall's side of it (its inner face, its thickness's middle).
            for (int g = 0; g < R.GuardCount; g++)
            {
                int side = R.GuardSide(g);
                FaceRay("guard " + (g + 1) + "'s ledge, from the hall", false, N.GuardLedge(g), P(side * (R.HallX1 - R.GuardLedgeDeep - 1), R.GuardLedgeY - R.GuardLedgeThick / 2, R.GuardZ(g)),
                        side < 0 ? w1 : e1);
            }
            Check(faceBad == 0, "E16 face rays: " + faceRays + " rays, " + faceBad + " wrong");
            Log("E16: " + faceRays + " face rays, " + faceBad + " wrong");
        }

        // SectionValidator on the built vault (Validate Sections' run), with validator IntendedGaps lent over any meant stretch the
        // builder left unmarked (E10 has failed for each already) and taken away after.
        static void Sections()
        {
            var lent = LendMeantGaps(routeGaps);
            try
            {
                var notes = new List<string>();
                var found = SectionValidator.Run(section, notes);
                foreach (var n in notes) Log("SectionValidator: " + n);
                foreach (var e in found) Check(false, "SectionValidator: " + e);
                Log("SectionValidator: " + found.Count + " error(s)" + (lent.Count > 0 ? " (" + lent.Count + " meant gap(s) lent)" : ""));
            }
            finally
            {
                foreach (var go in lent) Object.DestroyImmediate(go);
            }
        }

        // ================================================================== Play

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Vault (Play)", false, 207)]
        public static void RunPlayMenu() => RunPlayBatch();

        public static void RunPlayBatch()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Header("Play", "the vault in Play Mode (its entry on " + V(PlayEntry) + ", slot 5, its rolls from " + F(StartLead) + " s before the frozen clock), the shared clock " +
                   "frozen at chosen times, P1-P16, probe bodies, and pictures.\nNot a play test (no pawn runs it) and not online.");
            AssetDatabase.ImportAsset(SectionPrefab, ImportAssetOptions.ForceUpdate);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(CodeKey, 0);
            playRequestedAt = editorIdleAt = EditorApplication.timeSinceStartup;
            EditorApplication.update -= BeginPlayWhenIdle;
            EditorApplication.update += BeginPlayWhenIdle;
        }

        static void BeginPlayWhenIdle()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now - playRequestedAt > 120f)
            {
                EditorApplication.update -= BeginPlayWhenIdle;
                SessionState.SetBool(ActiveKey, false);
                Log("FAIL: Editor startup did not settle before Play Mode");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { editorIdleAt = now; return; }
            if (now - editorIdleAt < 2f) return;
            EditorApplication.update -= BeginPlayWhenIdle;
            Log("Beginning Play Mode after Editor startup settled");
            EditorApplication.isPlaying = true;
        }

        static int Arg(string name, int fallback)
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], out int value) ? value : fallback;
        }

        static bool NoCapture => Array.IndexOf(Environment.GetCommandLineArgs(), "-vaultNoCapture") >= 0;

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                ResetPlay();
                roundSeed = Arg("-vaultRoundSeed", 0);
                beganAt = phaseAt = EditorApplication.timeSinceStartup;
                Application.logMessageReceived += OnLog;
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
                RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
                RenderSettings.ambientMode = AmbientMode.Skybox;
                RenderSettings.ambientIntensity = 1f;
                DynamicGI.UpdateEnvironment();
                var sun = new GameObject("Validation sun").AddComponent<Light>();
                sun.type = LightType.Directional; sun.intensity = 1.2f; sun.color = Color.white; sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                RenderSettings.sun = sun;
                captureCamera = new GameObject("Validation camera").AddComponent<Camera>();
                captureCamera.clearFlags = CameraClearFlags.Skybox;
                captureCamera.nearClipPlane = .1f; captureCamera.farClipPlane = 500f;
                captureCamera.enabled = true;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) CompleteExit();
        }

        static void ResetPlay()
        {
            failures.Clear(); errors.Clear(); tallies.Clear(); tallyOrder.Clear(); pictures.Clear(); platforms.Clear();
            phase = 0; stopping = false; section = null; frame = null; content = null;
            Array.Clear(hammers, 0, hammers.Length); Array.Clear(heads, 0, heads.Length); Array.Clear(hammerShells, 0, hammerShells.Length);
            Array.Clear(faceDrawers, 0, faceDrawers.Length); Array.Clear(fronts, 0, fronts.Length); Array.Clear(drawerBodies, 0, drawerBodies.Length); Array.Clear(punches, 0, punches.Length);
            Array.Clear(roofDrawers, 0, roofDrawers.Length); Array.Clear(roofBoxes, 0, roofBoxes.Length); Array.Clear(roofShells, 0, roofShells.Length);
            Array.Clear(pistons, 0, pistons.Length); Array.Clear(pistonTops, 0, pistonTops.Length);
            // R928 (v6)
            Array.Clear(gems, 0, gems.Length); Array.Clear(gemStones, 0, gemStones.Length); Array.Clear(gemShells, 0, gemShells.Length);
            Array.Clear(bridgeCoins, 0, bridgeCoins.Length); Array.Clear(coinDecks, 0, coinDecks.Length);
            scales = null; yoke = null;
            Array.Clear(scalePans, 0, scalePans.Length); Array.Clear(panDecks, 0, panDecks.Length);
            Array.Clear(windJets, 0, windJets.Length); Array.Clear(windStreaks, 0, windStreaks.Length);
            vaultDisc = null; vaultShove = null; vaultDiscBody = null; vaultPlugBody = null; vaultShoveShell = null; vaultLeafParts = new List<Collider>();
            Array.Clear(tiles, 0, tiles.Length); Array.Clear(tileBoxes, 0, tileBoxes.Length); Array.Clear(tileShells, 0, tileShells.Length);
            spawner = null; rolls.Clear(); rollEmerge = 0;
            // R958
            vaultGuards = null; guardStrikes.Clear();
            Array.Clear(guardAims, 0, guardAims.Length); Array.Clear(guardLasers, 0, guardLasers.Length);
            Array.Clear(guardFlashes, 0, guardFlashes.Length); Array.Clear(guardTracers, 0, guardTracers.Length);
            Array.Clear(headRead, 0, headRead.Length); Array.Clear(discRead, 0, discRead.Length);
            bridgeTop = float.NaN;
            cues.Clear(); statics.Clear(); spans.Clear();
            cueStates.Clear(); probes.Clear(); trials.Clear(); trialHits.Clear(); trialFalls.Clear();
            probeIndex = 0; probeWaiting = false; trialIndex = 0; trialStage = 0; spanMargin = double.NaN; spanLimit = "";
            slippery = null;
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying || stopping) return;
            // R516: the Editor's Error Pause stops Play on a render pipeline message that is not the game's.
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;
            try
            {
                if (EditorApplication.timeSinceStartup - beganAt > RuntimeLimit)
                    throw new InvalidOperationException("the vault check exceeded " + RuntimeLimit + " seconds");
                if (pictures.Count > 0) { pictures.Dequeue()(); return; }   // one picture a frame, the clock still held
                double now = EditorApplication.timeSinceStartup;
                switch (phase)
                {
                    case 0:
                        Place();
                        phase = 1; phaseAt = now;
                        return;
                    case 1:
                        if (now - phaseAt < Settle) return;
                        Physics.SyncTransforms();
                        Collect();
                        Shells();
                        Plan();
                        phase = 2;
                        return;
                    case 2:
                        if (Probing()) phase = 3;
                        return;
                    case 3:
                        Evaluate();
                        PlanTrials();
                        phase = 4;
                        return;
                    case 4:
                        if (!Trials()) phase = 5;
                        return;
                    case 5:
                        Finish();
                        return;
                }
            }
            catch (Exception e)
            {
                Log("FAIL: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                failures.Add("the check stopped: " + e.GetType().Name + ": " + e.Message);
                ObstacleClock.Use(null);
                End("Play");
                StopPlay(1);
            }
        }

        // ------------------------------------------------------------------ the vault in Play

        static void Place()
        {
            // The round scenes' physics (PhysicsProfile: 120 Hz, 24 iterations), so the probe bodies move as pawns would.
            new GameObject("Physics profile (vault check)").AddComponent<PhysicsProfile>();
            Log("Physics " + (1f / Time.fixedDeltaTime).ToString("0", CultureInfo.InvariantCulture) + " Hz, " + Physics.defaultSolverIterations + " solver iterations");
            // R990: P8 judges the gameplay cues as the builder draws them. The dressed vault's show (RoyalVaultShow: effects
            // and sounds) hides most of them on purpose - the gold landing rims (R1) and the red and green lamps but the round
            // door's (Q1, the user 12-02) - so the check runs without it; the models and the lighting still hang.
            RoyalVaultShow.Enabled = false;
            Log("The vault's show (RoyalVaultShow) off for this check: its hidden cues are checked as the builder draws them");
            if (roundSeed != 0) { PlaceRound(); return; }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SectionPrefab);
            if (prefab == null) throw new InvalidOperationException("no section prefab at " + SectionPrefab);
            // Under an inactive holder, so it is placed and configured before anything in it wakes (PawnRushRound's way).
            var holder = new GameObject("Royal vault check");
            holder.SetActive(false);
            var go = Object.Instantiate(prefab, holder.transform);
            go.name = prefab.name;
            section = go.GetComponent<PawnRushSection>();
            if (section == null) throw new InvalidOperationException(SectionPrefab + " has no PawnRushSection");
            section.PlaceEntryOn(new Pose(PlayEntry, Quaternion.identity));
            section.Configure(4, 1, 6, T0 - StartLead);   // the rolls' schedules from StartLead before the frozen clock
            holder.SetActive(true);
            frame = section.transform;
            Log("The vault alone: entry on " + V(PlayEntry) + ", root at " + V(frame.position) + ", slot 5 (checkpoints 400.." + (400 + R.CheckpointX.Length - 1) + ")");
        }

        // Option B (-vaultRoundSeed): a whole round from the section set, which must have drawn the vault in slot 5.
        static void PlaceRound()
        {
            var go = new GameObject("Royal vault check round");
            go.SetActive(false);
            var round = go.AddComponent<PawnRushRound>();
            var so = new SerializedObject(round);
            so.FindProperty("set").objectReferenceValue = AssetDatabase.LoadAssetAtPath<PawnRushSectionSet>(SetPath);
            so.FindProperty("buildOnAwake").boolValue = false;
            so.FindProperty("startSpots").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            go.SetActive(true);
            round.Build(roundSeed);
            // Every section's seeded parts (the vault's rolls, the grand stair's) from StartLead before the frozen clock: from
            // scene time they would write a roll every two seconds since 1970 in their first step at T0.
            round.SetStartClock(T0 - StartLead);
            Log("Round seed " + roundSeed + ": " + string.Join(" | ", round.Sections.Select(s => (s.Slot + 1) + " " + s.Id)));
            section = round.Sections.FirstOrDefault(s => s != null && s.GetComponent<RoyalVaultSection>() != null);
            if (section == null)
            {
                var late = round.Sections.FirstOrDefault(s => s != null && s.Slot == 4);
                throw new InvalidOperationException("slot 5 drew " + (late != null ? late.Id : "nothing") + ", not the royal vault (round seed " + roundSeed + ")");
            }
            frame = section.transform;
            Log("The vault in the round: slot " + (section.Slot + 1) + ", root at " + V(frame.position));
        }

        // The parts the Play checks read, each found by what it is and given its index by where it stands, so a part driven by
        // another index's rule shows (its name is checked against the index too).
        static readonly Transform[] hammers = new Transform[R.HammerAxleZ.Length];
        static readonly Collider[] heads = new Collider[R.HammerAxleZ.Length];
        static readonly YardImpact[] hammerShells = new YardImpact[R.HammerAxleZ.Length];
        // R929: the climb face's drawers by cell (file, row), their fronts, bodies and punches.
        static readonly Transform[,] faceDrawers = new Transform[R.ClimbFiles, R.ClimbRows];
        static readonly Collider[,] fronts = new Collider[R.ClimbFiles, R.ClimbRows], drawerBodies = new Collider[R.ClimbFiles, R.ClimbRows];
        static readonly VaultDrawerPunch[,] punches = new VaultDrawerPunch[R.ClimbFiles, R.ClimbRows];
        static readonly HashSet<int> facesSeenOut = new HashSet<int>();
        static readonly Transform[] roofDrawers = new Transform[R.DrawerZ.Length];
        static readonly Collider[] roofBoxes = new Collider[R.DrawerZ.Length];
        static readonly YardImpact[] roofShells = new YardImpact[R.DrawerZ.Length];
        static readonly List<ObstacleSpan> spans = new List<ObstacleSpan>();
        // The piston rows (row TowerPistonFirst + i, lane 0 the west one) and their tops. R928 (v6): the gems, their stones and
        // shells; the bridge's coins and their decks; the great scales, their pans (VaultScales' order) and decks and the yoke;
        // the wind jets and their streaks; the round door's disc and its shove; the board's tiles (1-based file and rank), their
        // boxes and shells; the ramp's roll spawner; the bridge's top (coin 2's middle, the hammers' rest cell).
        const int PistonRows = R.TowerCount - R.TowerPistonFirst + 1;
        static readonly Transform[,] pistons = new Transform[PistonRows, 2];
        static readonly Collider[,] pistonTops = new Collider[PistonRows, 2];
        static readonly Transform[] gems = new Transform[R.GemCount];
        static readonly Collider[] gemStones = new Collider[R.GemCount];
        static readonly YardImpact[] gemShells = new YardImpact[R.GemCount];
        static readonly Transform[] bridgeCoins = new Transform[R.BridgeCoinCount];
        static readonly Collider[] coinDecks = new Collider[R.BridgeCoinCount];
        // R929: each bridge coin's mover's cut rule (VaultMover's own, read back), and the poses read either side of a slot's edge.
        static readonly Func<double, double, bool>[] coinCuts = new Func<double, double, bool>[R.BridgeCoinCount];
        static readonly float[,] coinEdge = new float[R.BridgeCoinCount, 2];
        static readonly bool[,] coinEdgeRead = new bool[R.BridgeCoinCount, 2];
        static readonly double[] coinEdgeAt = new double[R.BridgeCoinCount];
        static VaultScales scales;
        static readonly VaultScalePan[] scalePans = new VaultScalePan[VaultScales.Pans];
        static readonly Collider[] panDecks = new Collider[VaultScales.Pans];
        static Transform yoke;
        static readonly VaultWindJet[] windJets = new VaultWindJet[R.WindPhase.Length];
        static readonly GameObject[] windStreaks = new GameObject[R.WindPhase.Length];
        static Transform vaultDisc, vaultShove;
        static Collider vaultDiscBody, vaultPlugBody;
        static List<Collider> vaultLeafParts = new List<Collider>();
        static YardImpact vaultShoveShell;
        static readonly Transform[,] tiles = new Transform[R.BoardFiles + 1, R.BoardRanks + 1];
        static readonly Collider[,] tileBoxes = new Collider[R.BoardFiles + 1, R.BoardRanks + 1];
        static readonly YardImpact[,] tileShells = new YardImpact[R.BoardFiles + 1, R.BoardRanks + 1];
        static RollingSpawner spawner;
        static float bridgeTop = float.NaN;
        // R958: the guards (VaultGuards), each guard's aim (VaultGuards' own order, each checked to stand at its own guard's
        // shoulder) and the laser, flash and tracer VaultGuards made for it.
        static VaultGuards vaultGuards;
        static readonly Transform[] guardAims = new Transform[R.GuardCount];
        static readonly LineRenderer[] guardLasers = new LineRenderer[R.GuardCount];
        static readonly Renderer[] guardFlashes = new Renderer[R.GuardCount], guardTracers = new Renderer[R.GuardCount];

        // R958: the guard whose shoulder (GuardPivotX, GuardPivotZ) is nearest a section point across the floor.
        static int GuardAt(Vector3 local)
        {
            int best = 0;
            double near = double.MaxValue;
            for (int g = 0; g < R.GuardCount; g++)
            {
                double dx = local.x - R.GuardPivotX(g), dz = local.z - R.GuardPivotZ(g), d = dx * dx + dz * dz;
                if (d < near) { near = d; best = g; }
            }
            return best;
        }

        // A piston row's index along z (rows TowerPistonFirst..TowerCount) nearest a section z.
        static int PistonRowAt(float z)
        {
            int best = R.TowerPistonFirst;
            for (int k = R.TowerPistonFirst + 1; k <= R.TowerCount; k++)
                if (Math.Abs(R.TowerZ(k) - z) < Math.Abs(R.TowerZ(best) - z)) best = k;
            return best;
        }

        // A tile root's file and rank (it stands on its tile's west edge, so its tile's middle is BoardTile / 2 east of it).
        static void TileAt(Transform root, out int file, out int rank)
        {
            var at = L(root.position);
            file = R.BoardFileAt(at.x + R.BoardTile / 2);
            rank = R.BoardRankAt(at.z);
        }

        enum CueKind { Hammer, File, Cell, Coin, RoofDrawer, Tower, Gem, Wind, DoorLamp, Countdown, Board, Guard, GuardAlert }

        // A live cue: its kind and the index (and side or rank) its rule takes - a piston row's ring Index k and Side the lane,
        // a gem's lamp Index the gem and Side the lane, a board rim Index the file and Side the rank; R929: a face drawer's lamp
        // Index the file and Side the row, a bridge coin's lamp Index the coin; R958: a guard's lamp and "!" Index the guard.
        sealed class CueRef
        {
            public string Name;
            public CueKind Kind;
            public int Index, Side;
            public Renderer[] Renderers;
            public TextMesh Text;
        }

        // R928: how many cues of each kind spec v6 has (E11 counts the VaultCues, P8 each kind): a lamp on each post of each
        // hammer, a lamp a file and (R929) a lamp a face drawer and a lamp a bridge coin, a face lamp and an end lamp (two
        // plates) a roof drawer, a ring a piston row and lane and J1's two
        // edge lamps (TowerCue), each gem's lamp on each lane, a lamp a wind jet (its nozzles and its wall's ends), the round
        // door's countdown lamps (3 · 2 · 1, DoorLampCue n = 1..DoorLamps) and its two countdown texts (R725's, either side of
        // the opening), a rim a tile; R958 a lamp and a "!" a guard.
        const int DoorLamps = 3, DoorTexts = 2;

        static Dictionary<CueKind, int> CueCounts() => new Dictionary<CueKind, int>
        {
            { CueKind.Hammer, 2 * R.HammerAxleZ.Length }, { CueKind.File, R.ClimbFiles }, { CueKind.Cell, FaceCells }, { CueKind.Coin, R.BridgeCoinCount },
            { CueKind.RoofDrawer, 2 * R.DrawerZ.Length }, { CueKind.Tower, 2 * PistonRows + 2 },
            { CueKind.Gem, 2 * R.GemCount }, { CueKind.Wind, R.WindPhase.Length }, { CueKind.DoorLamp, DoorLamps }, { CueKind.Countdown, DoorTexts },
            { CueKind.Board, R.BoardFiles * (R.BoardRanks - 2) }, { CueKind.Guard, R.GuardCount }, { CueKind.GuardAlert, R.GuardCount },
        };

        static readonly List<CueRef> cues = new List<CueRef>();
        // Every other cue picture (no VaultCue over it; the ramp's hole glows and the wind's streaks aside): always shown in gold.
        static readonly List<Renderer> statics = new List<Renderer>();
        static int partsFound, partsWanted;

        // One part the Play checks need: counted, and a failure when it is missing.
        static void Need(bool ok, string what)
        {
            partsWanted++;
            if (ok) partsFound++;
            else Check(false, "P1 no " + what);
        }

        static void Named(Transform t, string wanted) => Expect("P1 every part named as the index it stands at", t.name == wanted, Name(t) + " stands as " + wanted);

        // A moving part's hit: exactly one YardImpact under its root (PITFALLS #95), named after its part.
        static YardImpact OneShell(Transform root)
        {
            var shells = root.GetComponentsInChildren<YardImpact>(true);
            Expect("P2 one hit shell a moving part", shells.Length == 1, Name(root) + ": " + shells.Length);
            if (shells.Length > 0) Expect("P2 every shell named after its part", shells[0].name == N.Hit(root.name), Name(shells[0].transform));
            return shells.FirstOrDefault();
        }

        // A moving floor - a piston row, a bridge coin, a scale pan - and the vault door's plate and plug (R1003: its shove is
        // their sibling under the leaf) carry no hit shell.
        static void NoShell(Transform root) =>
            Expect("P2 no hit shell on the moving floors (the piston rows, the bridge's coins, the scales' pans) or the vault door's plate and plug",
                   root.GetComponentsInChildren<YardImpact>(true).Length == 0, Name(root));

        // R929: a VaultMover's cut rule (its private `cuts`, which it keeps to itself, read back by reflection), or null.
        static readonly FieldInfo moverCuts = typeof(VaultMover).GetField("cuts", BindingFlags.NonPublic | BindingFlags.Instance);

        static Func<double, double, bool> MoverCuts(VaultMover mover) => moverCuts != null ? moverCuts.GetValue(mover) as Func<double, double, bool> : null;

        static void Collect()
        {
            content = frame.Find(RoyalVaultSection.ContentName);
            if (content == null) throw new InvalidOperationException("the vault woke without its " + RoyalVaultSection.ContentName);
            foreach (var spinner in content.GetComponentsInChildren<Spinner>(true))
            {
                var t = spinner.transform;
                var at = L(t.position);
                int i = Nearest(R.HammerAxleZ, at.z);
                if (Mathf.Abs(at.x - (float)R.HammerAxleX) < .5f && Mathf.Abs(at.z - (float)R.HammerAxleZ[i]) < .5f && hammers[i] == null)
                {
                    hammers[i] = t;
                    heads[i] = Part(t, N.HammerHead);
                    hammerShells[i] = OneShell(t);
                    Named(t, N.Hammer(i));
                }
                else Check(false, "P1 a spinner nobody expects: " + Name(t) + " at " + V(at));
            }
            var gemZ = GemPivotZs;
            var coinZ = BridgeCoinZs;
            foreach (var mover in content.GetComponentsInChildren<VaultMover>(true))
            {
                var t = mover.transform;
                var at = L(t.position);
                string n = t.name;
                // R929: every mover but the bridge's coins moves without a cut (VaultMover's cuts: null).
                var cut = MoverCuts(mover);
                if (!n.StartsWith("RV bridge coin ")) Expect("P1 no mover but the bridge's coins cuts (VaultMover's cuts null)", cut == null, Name(t));
                if (n.StartsWith("RV face drawer "))
                {
                    // R929: its cell by where it stands - the file by x, the row by y (the root on its front's middle).
                    int f = R.ClimbFileAt(at.x), r = R.ClimbRowAt(at.y);
                    if (f < 0 || r < 0 || faceDrawers[f, r] != null) { Check(false, "P1 a face drawer out of its place: " + Name(t) + " at " + V(at)); continue; }
                    faceDrawers[f, r] = t;
                    fronts[f, r] = Part(t, N.ClimbDrawerFront(f, r));
                    drawerBodies[f, r] = Part(t, N.ClimbDrawerBody(f, r));
                    punches[f, r] = t.GetComponentInChildren<VaultDrawerPunch>(true);
                    Expect("P2 a face drawer's one hit its punch (no YardImpact), named after it", t.GetComponentsInChildren<YardImpact>(true).Length == 0 &&
                           t.GetComponentsInChildren<VaultDrawerPunch>(true).Length == 1 && punches[f, r].name == N.Hit(t.name), Name(t));
                    Named(t, N.ClimbDrawer(f, r));
                }
                else if (n.StartsWith("RV roof drawer "))
                {
                    int i = Nearest(R.DrawerZ, at.z);
                    if (roofDrawers[i] != null) { Check(false, "P1 two roof drawers at z " + F(R.DrawerZ[i])); continue; }
                    roofDrawers[i] = t;
                    roofBoxes[i] = Part(t, N.RoofDrawerBox);
                    roofShells[i] = OneShell(t);
                    Named(t, N.RoofDrawer(i));
                }
                else if (n.StartsWith("RV coin piston "))
                {
                    int s = at.x < 0f ? 0 : 1, side = s == 0 ? -1 : 1, k = PistonRowAt(at.z), i = k - R.TowerPistonFirst;
                    if (pistons[i, s] != null) { Check(false, "P1 two piston rows at " + V(at)); continue; }
                    pistons[i, s] = t;
                    pistonTops[i, s] = Part(t, N.Coin(k, side));
                    NoShell(t);
                    Named(t, N.CoinPiston(k, side));
                }
                else if (n.StartsWith("RV gem "))
                {
                    int i = Nearest(gemZ, at.z);
                    if (gems[i] != null) { Check(false, "P1 two gems at z " + F(gemZ[i])); continue; }
                    gems[i] = t;
                    gemStones[i] = Part(t, N.GemStone);
                    gemShells[i] = OneShell(t);
                    Named(t, N.Gem(i));
                }
                else if (n.StartsWith("RV bridge coin "))
                {
                    int i = Nearest(coinZ, at.z);
                    if (bridgeCoins[i] != null) { Check(false, "P1 two bridge coins at z " + F(coinZ[i])); continue; }
                    bridgeCoins[i] = t;
                    coinDecks[i] = Part(t, N.BridgeCoinDeck);
                    coinCuts[i] = cut;
                    Expect("P1 every bridge coin's mover cuts (BridgeCoinCut)", cut != null, Name(t));
                    NoShell(t);
                    Named(t, N.BridgeCoin(i));
                }
                else if (n == N.VaultDoor && vaultDisc == null)
                {
                    // R1003: the leaf; its shove a child of it (turning with it), the plate and the plug without a shell.
                    vaultDisc = t;
                    vaultDiscBody = Part(t, N.VaultDoorDisc);
                    vaultPlugBody = Part(t, N.VaultDoorPlug);
                    vaultShove = t.Find(N.VaultDoorShove);
                    if (vaultShove != null) vaultShoveShell = OneShell(vaultShove);
                    vaultLeafParts = t.GetComponentsInChildren<Collider>(true).Where(c => !c.isTrigger).ToList();
                    foreach (var part in vaultLeafParts) NoShell(part.transform);
                    // R1003 (12-04): no part of the leaf lets the follow camera through (it would end up inside the leaf).
                    Expect("P2 the vault door's leaf never see-through for the camera (no CameraSeeThrough on it)",
                           t.GetComponentsInChildren<ChessFight.Game.CameraSeeThrough>(true).Length == 0, Name(t));
                    Expect("P2 the vault door's leaf collides where its model stands proud: the face, the wheel's guard, the cam and ten keepers",
                           new[] { RoyalVaultBuilder.VaultDoorFace, RoyalVaultBuilder.VaultDoorWheelGuard, RoyalVaultBuilder.VaultDoorCam }.All(p => vaultLeafParts.Any(c => c.name == p)) &&
                           vaultLeafParts.Count(c => c.name == RoyalVaultBuilder.VaultDoorKeeper) == 10, Name(t) + ": " + vaultLeafParts.Count + " colliders");
                }
                else if (n.StartsWith("RV board tile "))
                {
                    TileAt(t, out int file, out int rank);
                    if (file < 1 || !R.BoardTileRank(rank) || tiles[file, rank] != null) { Check(false, "P1 a board tile out of its place: " + Name(t) + " at " + V(at)); continue; }
                    tiles[file, rank] = t;
                    tileBoxes[file, rank] = Part(t, N.BoardTileBox);
                    tileShells[file, rank] = OneShell(t);
                    Named(t, N.BoardTile(file, rank));
                }
                else Check(false, "P1 a mover nobody expects: " + Name(t));
            }
            // R928 (v6 5): the great scales and their pans, each given its column and row by where it stands.
            var all = content.GetComponentsInChildren<VaultScales>(true);
            Check(all.Length == 1, "P1 " + all.Length + " VaultScales in the vault (one wanted)");
            if (all.Length > 0)
            {
                scales = all[0];
                yoke = scales.transform.Find(N.ScaleYoke);
                Named(scales.transform, N.Scales);
            }
            foreach (var pan in content.GetComponentsInChildren<VaultScalePan>(true))
            {
                var at = L(pan.transform.position);
                int column = at.x < R.ScalePostX ? R.ScaleWest : R.ScaleEast, row = at.z < R.ScalePostZ ? R.ScaleSouth : R.ScaleNorth, i = VaultScales.Index(column, row);
                if (scalePans[i] != null) { Check(false, "P1 two scale pans at " + V(at)); continue; }
                scalePans[i] = pan;
                panDecks[i] = Part(pan.transform, N.ScalePanDeck);
                NoShell(pan.transform);
                Named(pan.transform, N.ScalePan(column, row));
                Expect("P1 every scale pan runs its own column and row, the scales' own", pan.Column == column && pan.Row == row && scales != null && scales.Pan(column, row) == pan,
                       Name(pan.transform) + ": column " + pan.Column + ", row " + pan.Row);
            }
            // The wind jets by their cells.
            var windZ = WindMiddles;
            foreach (var jet in content.GetComponentsInChildren<VaultWindJet>(true))
            {
                var box = jet.GetComponent<BoxCollider>();
                var at = L(box != null ? jet.transform.TransformPoint(box.center) : jet.transform.position);
                int i = Nearest(windZ, at.z);
                if (windJets[i] != null) { Check(false, "P6 two wind jets in cell z " + F(windZ[i])); continue; }
                windJets[i] = jet;
                Named(jet.transform, N.WindJet(i));
                Expect("P6 every wind jet runs its own jet's rule", jet.Jet == i, Name(jet.transform) + " runs jet " + jet.Jet);
                var streaks = content.Find("Cue wind " + (i + 1) + " streaks");
                windStreaks[i] = streaks != null ? streaks.gameObject : null;
            }
            foreach (var s in content.GetComponentsInChildren<RollingSpawner>(true))
            {
                if (s.name != N.RampRolls || spawner != null) { Check(false, "P1 a roll spawner nobody expects: " + Name(s.transform)); continue; }
                spawner = s;
            }
            // R958: the guards - VaultGuards' aims, each at its own guard's shoulder (its index by where it stands), and the laser,
            // flash and tracer it made for each guard (before the cues: a guard's lamp is given its guard by the aim it rides).
            var allGuards = content.GetComponentsInChildren<VaultGuards>(true);
            Check(allGuards.Length == 1, "P1 " + allGuards.Length + " VaultGuards in the vault (one wanted)");
            if (allGuards.Length > 0)
            {
                vaultGuards = allGuards[0];
                Named(vaultGuards.transform, N.Guards);
                for (int g = 0; g < R.GuardCount; g++)
                {
                    var aim = vaultGuards.Aim(g);
                    if (aim == null) continue;
                    int at = GuardAt(L(aim.position));
                    if (at != g) { Check(false, "P1 VaultGuards' aim " + (g + 1) + " stands at " + N.Guard(at) + "'s shoulder: " + Name(aim) + " at " + V(L(aim.position))); continue; }
                    guardAims[g] = aim;
                    Named(aim, N.GuardAim(g));
                    Transform laser = vaultGuards.transform.Find(N.GuardLaser(g)), flash = vaultGuards.transform.Find(N.GuardFlash(g)), shot = vaultGuards.transform.Find(N.GuardShot(g));
                    guardLasers[g] = laser != null ? laser.GetComponent<LineRenderer>() : null;
                    guardFlashes[g] = flash != null ? flash.GetComponent<Renderer>() : null;
                    guardTracers[g] = shot != null ? shot.GetComponent<Renderer>() : null;
                }
            }
            spans.AddRange(content.GetComponentsInChildren<ObstacleSpan>(true));
            CollectCues();
            bridgeTop = FloorAt(P(R.BridgeCoinX, R.Gallery, R.BridgeCoinZ(1)));
            for (int i = 0; i < hammers.Length; i++)
                if (hammers[i] != null && !float.IsNaN(bridgeTop))
                    Measure("P1 hammer axles where RoyalVaultRules has them, over their seams (0.02 m)",
                            Math.Max(Vector3.Distance(L(hammers[i].position), new Vector3((float)R.HammerAxleX, bridgeTop + (float)R.HammerAxleAbove, (float)R.HammerAxleZ[i])),
                                     Math.Abs(R.HammerAxleZ[i] - R.BridgeSeamZ(i))), .02, Name(hammers[i]));

            partsFound = partsWanted = 0;
            for (int i = 0; i < hammers.Length; i++) Need(hammers[i] != null && heads[i] != null && hammerShells[i] != null, "hammer " + (i + 1) + " with its head and shell");
            for (int f = 0; f < R.ClimbFiles; f++)
                for (int r = 0; r < R.ClimbRows; r++)
                    Need(faceDrawers[f, r] != null && fronts[f, r] != null && drawerBodies[f, r] != null && punches[f, r] != null,
                         "face drawer " + N.Cell(f, r) + " with its front, body and punch");
            for (int i = 0; i < roofDrawers.Length; i++) Need(roofDrawers[i] != null && roofBoxes[i] != null && roofShells[i] != null, "roof drawer " + (i + 1) + " with its box and shell");
            for (int i = 0; i < PistonRows; i++)
                for (int s = 0; s < 2; s++) Need(pistons[i, s] != null && pistonTops[i, s] != null, N.CoinPiston(R.TowerPistonFirst + i, s == 0 ? -1 : 1) + " with its top");
            for (int i = 0; i < gems.Length; i++) Need(gems[i] != null && gemStones[i] != null && gemShells[i] != null, N.Gem(i) + " with its stone and shell");
            for (int i = 0; i < bridgeCoins.Length; i++) Need(bridgeCoins[i] != null && coinDecks[i] != null, N.BridgeCoin(i) + " with its deck");
            Need(scales != null && yoke != null, N.Scales + " with its yoke");
            foreach (int row in Rows)
                foreach (int column in Columns)
                {
                    int i = VaultScales.Index(column, row);
                    Need(scalePans[i] != null && panDecks[i] != null && scalePans[i].GetComponent<Rigidbody>() != null, N.ScalePan(column, row) + " with its deck and body");
                }
            for (int i = 0; i < windJets.Length; i++) Need(windJets[i] != null && windStreaks[i] != null, N.WindJet(i) + " with its streaks");
            Need(vaultDisc != null && vaultDiscBody != null && vaultPlugBody != null, N.VaultDoor + " with its plate and plug");
            Need(vaultShove != null && vaultShoveShell != null, N.VaultDoorShove + " under the leaf with its shell");
            for (int file = 1; file <= R.BoardFiles; file++)
                for (int rank = 2; rank < R.BoardRanks; rank++)
                    Need(tiles[file, rank] != null && tileBoxes[file, rank] != null && tileShells[file, rank] != null, N.BoardTile(file, rank) + " with its box and shell");
            Need(spawner != null, N.RampRolls);
            for (int g = 0; g < R.GuardCount; g++)
                Need(vaultGuards != null && guardAims[g] != null && guardLasers[g] != null && guardFlashes[g] != null && guardTracers[g] != null,
                     N.Guard(g) + " with its aim, laser, flash and tracer");
            Need(!float.IsNaN(bridgeTop), "the bridge's floor (coin 2's top)");
            foreach (var pair in CueCounts())
            {
                int n = cues.Count(c => c.Kind == pair.Key);
                Check(n == pair.Value, "P8 " + n + " " + pair.Key.ToString().ToLowerInvariant() + " cues (" + pair.Value + " wanted)");
            }
            Log("Found " + partsFound + " of " + partsWanted + " parts; " + cues.Count + " live cues, " + statics.Count + " static cue renderers, " + spans.Count + " spans; the bridge's top y " +
                F(bridgeTop) + "; clock " + F(ObstacleClock.Now) + " before freezing");
        }

        // Every VaultCue given its kind and the index its rule takes from where it stands (or the part it rides), every other cue
        // picture to the static ones - but the ramp's hole glows, which their spawner shows (Rolls reads them), the wind's
        // streaks, which their jet shows (WindJets reads them), and (R958) VaultGuards' laser, flash and tracer (GuardLooks).
        static void CollectCues()
        {
            var doorLamps = new List<CueRef>();
            var windZ = WindMiddles;
            foreach (var cue in content.GetComponentsInChildren<VaultCue>(true))
            {
                var t = cue.transform;
                string n = t.name;
                var renderers = cue.GetComponentsInChildren<Renderer>(true);
                var text = cue.GetComponent<TextMesh>();
                var at = renderers.Length > 0 && text == null ? L(renderers[0].bounds.center) : L(t.position);
                var c = new CueRef { Name = Name(t), Renderers = renderers, Text = text };
                if (cue.IsText)
                {
                    if (n.StartsWith("Cue guard ") && n.EndsWith(" alert"))
                    {
                        // R958: the guard it stands over.
                        c.Kind = CueKind.GuardAlert;
                        c.Index = GuardAt(at);
                        Named(t, N.GuardAlert(c.Index));
                    }
                    else if (n.StartsWith("Cue door countdown ")) c.Kind = CueKind.Countdown;
                    else { Check(false, "P8 a text cue nobody reads: " + c.Name); continue; }
                    Check(text != null, "P8 " + c.Name + " has no TextMesh");
                }
                else if (n.StartsWith("Cue guard ") && n.EndsWith(" lamp"))
                {
                    // R958: the guard whose aim it rides.
                    c.Kind = CueKind.Guard;
                    c.Index = Array.FindIndex(guardAims, a => a != null && RidesOn(t, a));
                    if (c.Index < 0) { Check(false, "P8 a guard's lamp on no guard's aim: " + c.Name + " at " + V(at)); continue; }
                    Named(t, N.GuardLamp(c.Index));
                }
                else if (n.StartsWith("Cue door lamp ")) { c.Kind = CueKind.DoorLamp; doorLamps.Add(c); }
                else if (n.StartsWith("Cue hammer lamp ")) { c.Kind = CueKind.Hammer; c.Index = Nearest(R.HammerAxleZ, at.z); c.Side = at.x < (float)R.HammerAxleX ? -1 : 1; }
                else if (n.StartsWith("Cue file lamp ")) { c.Kind = CueKind.File; c.Index = R.ClimbFileAt(at.x); }
                else if (n.StartsWith("Cue face drawer "))
                {
                    // R929: the cell of the drawer it rides (its root on its front's middle).
                    var owner = cue.GetComponentInParent<VaultMover>(true);
                    var where = owner != null ? L(owner.transform.position) : at;
                    c.Kind = CueKind.Cell;
                    c.Index = R.ClimbFileAt(where.x);
                    c.Side = R.ClimbRowAt(where.y);
                    if (owner == null || c.Index < 0 || c.Side < 0) { Check(false, "P8 a face drawer lamp on no drawer of the face: " + c.Name + " at " + V(at)); continue; }
                }
                else if (n.StartsWith("Cue bridge coin ") && n.EndsWith(" lamp"))
                {
                    // R929: the coin it rides.
                    var owner = cue.GetComponentInParent<VaultMover>(true);
                    c.Kind = CueKind.Coin;
                    if (owner == null) { Check(false, "P8 a bridge coin lamp on no coin: " + c.Name); continue; }
                    c.Index = Nearest(BridgeCoinZs, L(owner.transform.position).z);
                }
                else if (n.StartsWith("Cue roof drawer face ") || n.StartsWith("Cue roof drawer lamp ")) { c.Kind = CueKind.RoofDrawer; c.Index = Nearest(R.DrawerZ, at.z); }
                else if (n.StartsWith("Cue coin ring "))
                {
                    // The hop onto the row it rides (TowerCue k, the piston's row and lane).
                    var owner = cue.GetComponentInParent<VaultMover>(true);
                    var where = owner != null ? L(owner.transform.position) : at;
                    c.Kind = CueKind.Tower;
                    c.Index = PistonRowAt(where.z);
                    c.Side = where.x < 0f ? -1 : 1;
                }
                else if (n.StartsWith("Cue J1 lamp ")) { c.Kind = CueKind.Tower; c.Index = R.TowerCount + 1; c.Side = at.x < 0f ? -1 : 1; }
                else if (n.StartsWith("Cue gem lamp "))
                {
                    // "Cue gem lamp <GemName> W|E": the gem by its name, the lane by where the lamp stands.
                    string rest = n.Substring("Cue gem lamp ".Length);
                    int space = rest.IndexOf(' ');
                    c.Kind = CueKind.Gem;
                    c.Index = Array.IndexOf(R.GemName, space > 0 ? rest.Substring(0, space) : rest);
                    c.Side = at.x < 0f ? -1 : 1;
                    if (c.Index < 0) { Check(false, "P8 a gem lamp of no gem: " + c.Name); continue; }
                }
                else if (n.StartsWith("Cue wind ") && n.EndsWith(" lamp")) { c.Kind = CueKind.Wind; c.Index = Nearest(windZ, at.z); }
                else if (n.StartsWith("Cue board rim "))
                {
                    var owner = cue.GetComponentInParent<VaultMover>(true);
                    c.Kind = CueKind.Board;
                    if (owner == null) { Check(false, "P8 a board rim on no tile: " + c.Name); continue; }
                    TileAt(owner.transform, out c.Index, out c.Side);
                    if (c.Index < 1 || !R.BoardTileRank(c.Side)) { Check(false, "P8 a board rim off the tiles: " + c.Name + " at " + V(at)); continue; }
                }
                else { Check(false, "P8 a cue nobody reads: " + c.Name); continue; }
                if (c.Kind == CueKind.File && c.Index < 0) { Check(false, "P8 a file lamp off the climb face: " + c.Name + " at " + V(at)); continue; }
                cues.Add(c);
            }
            // The countdown lamps read 3 · 2 · 1 from the west: lamp n by its place.
            var west = doorLamps.OrderBy(c => c.Renderers.Length > 0 ? L(c.Renderers[0].bounds.center).x : 0f).ToList();
            for (int i = 0; i < west.Count; i++) west[i].Index = DoorLamps - i;
            foreach (var r in content.GetComponentsInChildren<Renderer>(true))
            {
                if (!IsCue(r.transform) || r.GetComponentInParent<VaultCue>(true) != null || r.GetComponent<TextMesh>() != null) continue;
                if (r.name.StartsWith(N.RampRollGlow + " ") || UnderStreaks(r.transform)) continue;
                // R958: VaultGuards' laser, flash and tracer show only as a guard aims and fires (GuardLooks reads them).
                if (r.GetComponentInParent<VaultGuards>(true) != null) continue;
                statics.Add(r);
            }
        }

        // Whether a cue picture is one of a wind jet's streaks ("Cue wind n streaks" over it).
        static bool UnderStreaks(Transform t)
        {
            for (; t != null && t != content; t = t.parent)
                if (t.name.StartsWith("Cue wind ") && t.name.EndsWith(" streaks")) return true;
            return false;
        }

        // A static cue's own look: gold.
        static bool StaticLook(Renderer r) => MaterialName(r).StartsWith(RoyalVaultLook.CueGold.name);

        // ------------------------------------------------------------------ P2 hit shells and spans

        // R927 (v5): the fastest the vault door's leaf moves (m/s; R1003: its furthest point, DoorSweep from the hinge's axis),
        // and the fastest a tile's free edge swings (m/s): their shells never knock down.
        static double DoorLeafPeak()
        {
            double peak = 0, h = .005, reach = R.DoorSwingDegrees * Math.PI / 180 * R.DoorSweep;
            for (double u = 0; u < R.DoorPeriod; u += .005)
                peak = Math.Max(peak, Math.Abs(R.DoorOpen(T0 + u + h) - R.DoorOpen(T0 + u - h)) / (2 * h) * reach);
            return peak;
        }

        // A box collider's bounds in another transform's frame (its eight corners).
        static Bounds BoxIn(Transform space, BoxCollider box)
        {
            var bounds = new Bounds(space.InverseTransformPoint(box.transform.TransformPoint(box.center - box.size * .5f)), Vector3.zero);
            for (int i = 1; i < 8; i++)
            {
                var corner = box.center + Vector3.Scale(box.size * .5f, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                bounds.Encapsulate(space.InverseTransformPoint(box.transform.TransformPoint(corner)));
            }
            return bounds;
        }

        // R1003: how far the vault door's shove falls short of covering the leaf, in the leaf's frame (metres, 0 or less:
        // covered): past the plate's free edge, from the plate's face to the plug's back, from under the floor to a standing
        // piece's jump over it, and up to the hinge's post but not into it.
        static double ShoveShort(Bounds b)
        {
            // R1003 (12-04): from the leaf's frontmost part (its keepers) to its backmost (the cam).
            double front = R.DoorLeafZ0, rear = R.DoorPlugZ1;
            if (vaultDisc != null)
                foreach (var c in vaultLeafParts)
                {
                    var p = PartIn(vaultDisc, c);
                    front = Math.Min(front, p.min.z);
                    rear = Math.Max(rear, p.max.z);
                }
            return Math.Max(Math.Max(Math.Max(b.min.x + R.DoorHingeX + R.DoorRadius, b.min.z - front), Math.Max(rear - b.max.z, b.min.y)),
                            Math.Max(R.HammerBodyTop + R.JumpApex - b.max.y, Math.Abs(b.max.x + R.DoorHingeRadius)));
        }

        // A leaf part's bounds in the leaf's frame: a box's eight corners, or a mesh collider's mesh bounds' eight corners.
        static Bounds PartIn(Transform space, Collider c)
        {
            if (c is BoxCollider box) return BoxIn(space, box);
            var local = c is MeshCollider mesh && mesh.sharedMesh != null ? mesh.sharedMesh.bounds : new Bounds(c.transform.InverseTransformPoint(c.bounds.center), Vector3.zero);
            var bounds = new Bounds(space.InverseTransformPoint(c.transform.TransformPoint(local.min)), Vector3.zero);
            for (int i = 1; i < 8; i++)
            {
                var corner = local.center + Vector3.Scale(local.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                bounds.Encapsulate(space.InverseTransformPoint(c.transform.TransformPoint(corner)));
            }
            return bounds;
        }

        static double TileEdgePeak()
        {
            double peak = 0, h = .002;
            for (double u = h; u < R.BoardPeriod - h; u += .002)
                peak = Math.Max(peak, Math.Abs(R.BoardStroke(u + h) - R.BoardStroke(u - h)) / (2 * h) * R.BoardTileDegrees * Math.PI / 180 * R.BoardTile);
            return peak;
        }

        static string Numbers(YardImpact s) =>
            "push " + F(s.knockbackForce) + "/" + F(s.maxPush) + ", knockdown " + F(s.knockdownSpeed) + " m/s for " + F(s.knockdownSeconds) + " s, min " + F(s.minSpeed) + ", lift " + F(s.lift) +
            ", along " + F(s.alongShare) + ", cooldown " + F(s.cooldown) + ", ghost " + F(s.ghostSeconds) + (s.lane != null ? ", lane " + V(LDir(s.lane.forward)) : "") +
            (s.course != null ? ", course" : "") + (s.solid != null ? ", solid " + s.solid.name : "") + (s.shoveThrough ? ", shove-through" : "");

        // A box collider's box in a root's own frame (a moving part's shell against its part, whatever its pose).
        static Bounds LocalBox(Transform root, BoxCollider box)
        {
            var h = box.size * .5f;
            var result = new Bounds(root.InverseTransformPoint(box.transform.TransformPoint(box.center - h)), Vector3.zero);
            for (int i = 1; i < 8; i++)
                result.Encapsulate(root.InverseTransformPoint(box.transform.TransformPoint(box.center + new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z))));
            return result;
        }

        static void Shells()
        {
            const float tight = 1e-4f;
            // R927 (v5 3.4): the hammers' knock-off - mostly sideways, off the rail-less bridge (R928, v6 3: into the pit, CP2).
            double pass = 2 * R.HammerBodyHalfAngle / R.HammerDegreesPerSecond;
            foreach (var s in hammerShells)
                if (s != null)
                    Expect("P2 the hammers' hit as the Rules have it (HammerSidePush flat and at most, HammerAlongShare along the sweep and the rest out from the head's middle " +
                           "line, HammerLift up, every hit a knockdown of HammerKnockdown, let through for a whole pass at body height)",
                           Same(s.knockbackForce, R.HammerSidePush) && Same(s.maxPush, R.HammerSidePush) && Mathf.Abs(s.speedScale) < tight && Same(s.alongShare, R.HammerAlongShare) &&
                           s.lane == null && Same(s.lift, R.HammerLift) && Mathf.Abs(s.knockdownSpeed - s.minSpeed) < tight && Same(s.knockdownSeconds, R.HammerKnockdown) &&
                           s.ghostSeconds >= pass - tight && s.solid != null && s.course == frame,
                           Name(s.transform) + ": " + Numbers(s));
            // The roof drawers' (R725's, one a side now): every hit a knockdown, along the stroke toward the open edge, its box
            // DrawerShellBeyond ahead of the drawer's face (DrawerReachX: the Rules time a body against that reach).
            for (int i = 0; i < roofShells.Length; i++)
            {
                var s = roofShells[i];
                if (s == null) continue;
                Expect("P2 the roof drawers' hit as the Rules have it (DrawerKnockdown, every hit a knockdown, straight along the stroke)",
                       Same(s.knockdownSeconds, R.DrawerKnockdown) && Mathf.Abs(s.minSpeed - s.knockdownSpeed) < tight && Mathf.Abs(s.alongShare - 1f) < tight,
                       Name(s.transform) + ": " + Numbers(s));
                var box = s.GetComponent<BoxCollider>();
                if (box == null || !(roofBoxes[i] is BoxCollider drawer) || roofDrawers[i] == null) continue;
                Bounds sb = LocalBox(roofDrawers[i], box), db = LocalBox(roofDrawers[i], drawer);
                int side = R.DrawerSide[i];
                double ahead = side > 0 ? db.min.x - sb.min.x : sb.max.x - db.max.x;
                Measure("P2 a roof drawer's shell DrawerShellBeyond ahead of its face (0.01 m)", Math.Abs(ahead - R.DrawerShellBeyond), .01, Name(s.transform) + ": " + F(ahead) + " m");
            }
            // The face drawers' punches (R929: one a cell, each running its own cell's rule).
            var wantPush = new Vector3(0f, (float)R.ClimbPunchLift, -(float)R.ClimbPunchPush);
            for (int f = 0; f < R.ClimbFiles; f++)
            for (int r = 0; r < R.ClimbRows; r++)
            {
                var p = punches[f, r];
                if (p == null || fronts[f, r] == null) continue;
                Expect("P2 every face drawer's punch runs its own cell's rule (file and row)", p.File == f && p.Row == r,
                       Name(p.transform) + " runs cell " + N.Cell(p.File, p.Row) + ", stands at " + N.Cell(f, r));
                Measure("P2 a face drawer's punch ClimbPunchPush toward -z and ClimbPunchLift up (0.001 m/s)", (LDir(p.Push) - wantPush).magnitude, .001, Name(p.transform), " m/s");
                var box = p.GetComponent<BoxCollider>();
                if (box == null) { Check(false, "P2 " + Name(p.transform) + " has no box"); continue; }
                Bounds pb = SectionBox(box), fb = SectionBox(fronts[f, r]);
                Measure("P2 a face drawer's punch box over its front, from the front's back to ClimbPunchReach in front of it (0.02 m)",
                        Math.Max(Math.Max(Math.Abs(pb.max.z - fb.max.z), Math.Abs(pb.min.z - (fb.min.z - (float)R.ClimbPunchReach))),
                                 Math.Max(Math.Max(Math.Abs(pb.min.x - fb.min.x), Math.Abs(pb.max.x - fb.max.x)), Math.Max(Math.Abs(pb.min.y - fb.min.y), Math.Abs(pb.max.y - fb.max.y)))),
                        .02, Name(p.transform));
                Check(box.isTrigger, "P2 " + Name(p.transform) + "'s box is not a trigger");
            }
            // R928 (v6 2): the gems' hits.
            for (int i = 0; i < gemShells.Length; i++)
            {
                var s = gemShells[i];
                if (s == null || gemStones[i] == null) continue;
                Expect("P2 every gem's hit as the Rules have it (GemPush flat and at most, GemLift up, along the swing, every hit a knockdown of GemKnockdown, judged by its plate " +
                       "at the part it touches, the knocked-down let through the stone, the race's forward cut)",
                       Same(s.knockbackForce, R.GemPush) && Same(s.maxPush, R.GemPush) && Mathf.Abs(s.speedScale) < tight && Same(s.lift, R.GemLift) && Mathf.Abs(s.alongShare - 1f) < tight &&
                       s.lane == null && Mathf.Abs(s.knockdownSpeed - s.minSpeed) < tight && Same(s.knockdownSeconds, R.GemKnockdown) && s.judgePart && s.solid != null && s.solid.isTrigger &&
                       s.alsoSolid != null && s.alsoSolid.Contains(gemStones[i]) && s.ghostSeconds > tight && s.course == frame,
                       Name(s.transform) + ": " + Numbers(s));
            }
            ShellsFinale(tight);
            if (spawner != null) RollSetup();
            Spans();
        }

        // R927 (v5 4.8, 4.9): the vault door shove's and the tiles' shells.
        static void ShellsFinale(float tight)
        {
            if (vaultShoveShell != null)
            {
                var s = vaultShoveShell;
                double fastest = DoorLeafPeak();
                Expect("P2 the vault door's shove as the Rules have it (R1003: DoorShovePush at most, the faster the leaf the harder, DoorShoveLift up, along the leaf's sweep: " +
                       "alongShare 1, never a knockdown (over the leaf's fastest, " + F(fastest) + " m/s), whoever it shoves let through the leaf for a swing: shoveThrough with " +
                       "the plate and the plug among its solids; whoever is still inside it at rest pushed out of its face: liftOut DoorShovePush along -z)",
                       s.knockbackForce > 0f && s.knockbackForce <= s.maxPush && Same(s.maxPush, R.DoorShovePush) && s.speedScale > 0f && Same(s.lift, R.DoorShoveLift) &&
                       Mathf.Abs(s.alongShare - 1f) < tight && s.lane == null && s.knockdownSpeed > fastest && s.shoveThrough && s.ghostSeconds >= R.DoorSwing - tight &&
                       s.solid != null && s.alsoSolid != null && vaultDiscBody != null && vaultPlugBody != null && s.alsoSolid.Contains(vaultDiscBody) &&
                       vaultLeafParts.All(c => s.alsoSolid.Contains(c)) && s.course == frame && Same(s.liftOut, R.DoorShovePush) && s.liftOutAlong == Vector3.back,
                       Name(s.transform) + ": " + Numbers(s));
                var box = s.GetComponent<BoxCollider>();
                if (box != null && vaultDisc != null)
                {
                    var cb = BoxIn(vaultDisc, box);
                    Measure("P2 the vault door's shove over the leaf in its frame: past the plate's free edge, from its face to the plug's back, from under the floor to a " +
                            "standing piece's jump over it, up to the hinge's post (0.02 m)", ShoveShort(cb), .02, Name(s.transform) + " " + V(cb.min) + ".." + V(cb.max));
                }
            }
            double edge = TileEdgePeak();
            int tileShellsRead = 0;
            for (int file = 1; file <= R.BoardFiles; file++)
                for (int rank = 2; rank < R.BoardRanks; rank++)
                {
                    var s = tileShells[file, rank];
                    if (s == null || !(tileBoxes[file, rank] is BoxCollider tile)) continue;
                    tileShellsRead++;
                    Expect("P2 every tile's one shell a let-through (no push, the body's own speed across taken off, pushed down, never a knockdown (over the free edge's " +
                           "fastest, " + F(edge) + " m/s), let through its tile: shoveThrough)",
                           Mathf.Abs(s.knockbackForce) < tight && Mathf.Abs(s.maxPush) < tight && Mathf.Abs(s.speedScale) < tight && s.lift < 0f && s.replaceSpeed && s.shoveThrough &&
                           s.knockdownSpeed > edge && s.solid == tile && s.ghostSeconds > tight,
                           Name(s.transform) + ": " + Numbers(s));
                    var box = s.GetComponent<BoxCollider>();
                    if (box == null) continue;
                    // In the tile's own frame: over its square's middle, BodyHalf in from every edge of the tile, reaching over its top.
                    Bounds sb = LocalBox(tiles[file, rank], box), tb = LocalBox(tiles[file, rank], tile);
                    Measure("P2 every tile's shell BodyHalf in from its tile's edges (nobody beside the square is in it) and over its top (0.01 m)",
                            Math.Max(Math.Max(R.BodyHalf - (sb.min.x - tb.min.x), R.BodyHalf - (tb.max.x - sb.max.x)),
                                     Math.Max(Math.Max(R.BodyHalf - (sb.min.z - tb.min.z), R.BodyHalf - (tb.max.z - sb.max.z)), tb.max.y - sb.max.y)), .01, Name(s.transform));
                }
            Log("P2: " + tileShellsRead + " tile shells read; the vault door's leaf at most " + F(DoorLeafPeak()) + " m/s, a tile's free edge " + F(edge) + " m/s");
        }

        // R927 (v5 4.5): the ramp's roll spawner set up as the Rules have it (RollingSpawner's fields as its Setup wrote them, read
        // through its serialized state; its schedule's rules RollingSpawner.OnSection made).
        static void RollSetup()
        {
            var so = new SerializedObject(spawner);
            var lanes = R.RampRollLaneX;
            var zs = R.RampRollProfileZ;
            var ys = R.RampRollProfileY;
            var bad = new List<string>();
            Action<string, double> real = (field, want) =>
            {
                var p = so.FindProperty(field);
                if (p == null || Math.Abs(p.floatValue - want) > 1e-4) bad.Add(field + " " + (p != null ? F(p.floatValue) : "missing") + " (" + F(want) + ")");
            };
            var laneX = so.FindProperty("laneX");
            if (laneX == null || laneX.arraySize != lanes.Length) bad.Add("laneX has " + (laneX != null ? laneX.arraySize : 0) + " lanes (" + lanes.Length + ")");
            else for (int j = 0; j < lanes.Length; j++) if (Math.Abs(laneX.GetArrayElementAtIndex(j).floatValue - lanes[j]) > 1e-4) bad.Add("lane " + j);
            var profile = so.FindProperty("profile");
            if (profile == null || profile.arraySize != zs.Length) bad.Add("profile has " + (profile != null ? profile.arraySize : 0) + " corners (" + zs.Length + ")");
            else
                for (int j = 0; j < zs.Length; j++)
                {
                    var corner = profile.GetArrayElementAtIndex(j).vector2Value;
                    if (Math.Abs(corner.x - zs[j]) > 1e-4 || Math.Abs(corner.y - ys[j]) > 1e-4) bad.Add("profile corner " + j + " " + corner);
                }
            var stairs = so.FindProperty("stairs");
            if (stairs != null && stairs.arraySize != 0) bad.Add(stairs.arraySize + " stair stretches");
            real("laneWidth", R.RollLaneWide);
            real("holeZ", R.RampRollHoleZ);
            real("drainZ", R.RampRollDrainZ);
            real("speed", R.RollSpeed);
            real("warning", R.RollWarning);
            real("minGap", R.RampRollMinGap);
            real("maxGap", R.RampRollMaxGap);
            real("statueDiameter", R.RollBigDiameter);
            real("statueLength", R.RollBigThick);
            real("statuePush", R.RampRollBigPush);
            real("statueLift", R.RampRollBigLift);
            real("statueKnockdown", R.RollBigKnockdown);
            real("carpetDiameter", R.RollSmallDiameter);
            real("carpetLength", R.RollSmallLength);
            real("carpetPush", R.RollSmallPush);
            real("carpetLift", R.RollSmallLift);
            real("carpetKnockdown", 0);   // the small one staggers
            var salt = so.FindProperty("salt");
            if (salt == null || salt.intValue != R.RampRollSalt) bad.Add("salt " + (salt != null ? salt.intValue.ToString() : "missing") + " (" + R.RampRollSalt + ")");
            var rules = R.RampRollRules();
            var settings = spawner.Schedule != null ? spawner.Schedule.Settings : null;
            if (settings == null || settings.Lanes != rules.Lanes || Math.Abs(settings.MinGap - rules.MinGap) > 1e-6 || Math.Abs(settings.MaxGap - rules.MaxGap) > 1e-6)
                bad.Add("its schedule's rules " + (settings != null ? settings.Lanes + " lanes, " + F(settings.MinGap) + ".." + F(settings.MaxGap) + " s" : "missing"));
            // The strike's reach past a roll (RollingSpawner's own constant), which RoyalVaultRules.RollStrikeReach mirrors for the bots.
            var reach = typeof(RollingSpawner).GetField("StrikeReach", BindingFlags.NonPublic | BindingFlags.Static);
            if (reach == null || Math.Abs(Convert.ToDouble(reach.GetValue(null), CultureInfo.InvariantCulture) - R.RollStrikeReach) > 1e-4)
                bad.Add("RollingSpawner.StrikeReach " + (reach != null ? F(Convert.ToDouble(reach.GetValue(null), CultureInfo.InvariantCulture)) : "missing") + " (RollStrikeReach " + F(R.RollStrikeReach) + ")");
            Expect("P2 the ramp's roll spawner set up as the Rules have it (lanes, holes, drain, profile, speed, warning, gaps, salt, the coin's and the bar's sizes and hits, the strike's reach)",
                   bad.Count == 0, Name(spawner.transform) + (bad.Count > 0 ? ": " + string.Join(", ", bad) : ""));
        }

        // Every span on its device's line, as wide as its sweep across the way, probing the device's floor or face (the builder's
        // section heights: ObstacleSpan's probe height is a world one, true only where the section stands at y 0). R928 (v6): the
        // hammers' static spans on the coin before each seam, just south of the hanging head's footprint (the axles stand over
        // the seams, where there is no floor), where that coin is narrower than the head; the climb face's on its bottom row's
        // drawer fronts (R929); the
        // roof drawers' and the wind jets' across their cells' middles (the walk's width); the ramp rolls' across the ramp (every
        // lane inside it); the vault door's on a still root on the doorway's middle (R1003: the swinging leaf would carry it off
        // its line; the doorway's width).
        static void Spans()
        {
            int good = 0;
            foreach (var span in spans)
            {
                var t = span.transform;
                var at = L(t.position);
                string n = t.name;
                Vector3 line;
                double half, probe;
                var kind = ObstacleSpan.Probe.Floor;
                double width = double.NaN;   // the device's own width across, measured
                int k;
                if (n.StartsWith("RV span hammer ") && int.TryParse(n.Substring("RV span hammer ".Length), out k) && k >= 1 && k <= R.HammerAxleZ.Length)
                {
                    double foot = R.HammerAxleZ[k - 1] - R.HammerAlong / 2, off = at.z - R.BridgeCoinZ(k - 1), r = R.BridgeCoinDiameter / 2;
                    double chord = Math.Sqrt(Math.Max(0, r * r - off * off));
                    Expect("P2 every hammer's span on the coin before its seam, within half a metre south of the hanging head, where that coin is narrower than the head",
                           at.z < foot && foot - at.z <= .5 && chord > 0 && chord <= R.HammerAcross / 2, Name(t) + " at z " + F(at.z) + " (the head from z " + F(foot) + ", the coin " +
                           F(2 * chord) + " m across there)");
                    line = P(R.HammerAxleX, 0, at.z); half = R.HammerAcross / 2; probe = R.Gallery;
                    if (heads[k - 1] is BoxCollider head) width = head.size.x * Mathf.Abs(head.transform.lossyScale.x);
                }
                else if (n == "RV span climb face")
                {
                    line = P((R.FaceX0 + R.FaceX1) / 2, 0, R.ClimbStandZ); half = (R.FaceX1 - R.FaceX0) / 2; probe = R.ClimbProbeY; kind = ObstacleSpan.Probe.Face;
                    var made = fronts.Cast<Collider>().Where(f => f != null).Select(SectionBox).ToList();
                    if (made.Count > 0) width = made.Max(b => b.max.x) - made.Min(b => b.min.x);
                }
                else if (n.StartsWith("RV span roof drawer ") && int.TryParse(n.Substring("RV span roof drawer ".Length), out k) && k >= 1 && k <= R.DrawerZ.Length)
                {
                    line = P(R.RoofWalkX, 0, R.DrawerZ[k - 1]); half = R.RoofWalkHalf; probe = R.Roof;
                    if (roofBoxes[k - 1] is BoxCollider drawer) width = drawer.size.x * Mathf.Abs(drawer.transform.lossyScale.x);
                }
                else if (n.StartsWith("RV span wind jet ") && int.TryParse(n.Substring("RV span wind jet ".Length), out k) && k >= 1 && k <= R.WindPhase.Length)
                {
                    line = P(R.RoofWalkX, 0, (R.WindZ0(k - 1) + R.WindZ1(k - 1)) / 2); half = R.RoofWalkHalf; probe = R.Roof;
                    var box = windJets[k - 1] != null ? windJets[k - 1].GetComponent<BoxCollider>() : null;
                    if (box != null) width = SectionBox(box).size.x;
                }
                else if (n == "RV span ramp rolls")
                {
                    double z = (R.RampRollHoleZ + R.RampRollDrainZ) / 2;
                    line = P((R.RampX0 + R.RampX1) / 2, 0, z); half = (R.RampX1 - R.RampX0) / 2; probe = R.RollProfile(R.RampRollProfileZ, R.RampRollProfileY, z);
                    var floor = NamedCollider(N.Ramp);
                    if (floor != null) width = SectionBox(floor).size.x;
                    foreach (double x in R.RampRollLaneX)
                        Expect("P2 every roll lane inside its span", x - R.RollLaneWide / 2 >= line.x - half - .02 && x + R.RollLaneWide / 2 <= line.x + half + .02, Name(t) + ": lane x " + F(x));
                }
                else if (n == "RV span vault door")
                {
                    line = P(0, 0, R.DoorZ); half = R.DoorOpeningRadius; probe = R.Finale;
                    Collider w = NamedCollider("RV door wall W"), e = NamedCollider("RV door wall E");
                    if (w != null && e != null) width = SectionBox(e).min.x - SectionBox(w).max.x;   // the opening's width
                }
                else { Check(false, "P2 a span nobody expects: " + Name(t)); continue; }
                good++;
                Measure("P2 every span on its device's line across the way (0.02 m)",
                        Math.Max(Math.Max(Math.Abs(at.x - line.x), Math.Abs(at.z - line.z)), Math.Max(Math.Abs(span.ReachMin + half), Math.Abs(span.ReachMax - half))), .02,
                        Name(t) + " at " + V(at) + ", " + F(span.ReachMin) + ".." + F(span.ReachMax));
                Expect("P2 every span across the way, probing its device's floor or face", span.Kind == kind && Math.Abs(span.ProbeY - probe) < .01 &&
                       Vector3.Angle(span.Across, Vector3.right) < 1f && (kind != ObstacleSpan.Probe.Face || Vector3.Angle(span.FaceDirection, Vector3.forward) < 1f),
                       Name(t) + ": " + span.Kind + " at " + F(span.ProbeY));
                Measure("P2 every device as wide across as its span (0.05 m)", Math.Abs(width - 2 * half), .05, Name(t) + ": " + F(width) + " m against " + F(2 * half) + " m");
            }
            Check(good == SpansWanted, "P2 " + good + " spans read (" + SpansWanted + " wanted)");
            Check(vaultDisc == null || vaultDisc.GetComponentInChildren<ObstacleSpan>(true) == null, "P2 the vault door's span is on its leaf (R1003: a still root on the doorway's middle; the swinging leaf would carry it off its line)");
        }

        // ------------------------------------------------------------------ the frozen clock

        sealed class ProbeAt
        {
            public double Clock;
            public Action<double> Act;
        }

        static readonly List<ProbeAt> probes = new List<ProbeAt>();
        static int probeIndex, probeFrame;
        static bool probeWaiting;
        static double probeFixed, spanMargin;
        static string spanLimit = "";

        static void Add(double clock, Action<double> act) => probes.Add(new ProbeAt { Clock = clock, Act = act });

        // R927 (v5): the ramp's rolls' schedule as its spawner draws it (RollingSchedule from the section's seed and the spawner's
        // salt with the Rules' rules, from the section's start), written past the planned times: P1 finds every roll where its
        // schedule has it, P8 each hole's glow through its warnings, P10 a time with no roll on the rolls' span. The spawner's
        // own emerge (how long a roll rises out of its hole) is its field's.
        static readonly List<RollingSchedule.Roll> rolls = new List<RollingSchedule.Roll>();
        static double rollEmerge;
        // P10 looks this far on from T0 for its clear time (the door shut, every tile shut, the hammer heads off their spans'
        // lines, the roof drawers short of the walk's middle and no roll on the rolls' span, all at once).
        const double ClearWindow = 600;

        static void PlanRolls(double until)
        {
            rolls.Clear();
            var schedule = new RollingSchedule(SeededSchedule.Hash(section.Seed, R.RampRollSalt), section.StartClock, R.RampRollRules());
            schedule.Advance(until);
            for (int j = 0; j < schedule.Count; j++) rolls.Add(schedule[j]);
            var emerge = spawner != null ? new SerializedObject(spawner).FindProperty("emerge") : null;
            rollEmerge = emerge != null ? emerge.floatValue : 0;
            Log("Rolls: the section's seed " + section.Seed + ", its start " + Clock(section.StartClock) + "; " + rolls.Count + " ramp rolls written up to " + Clock(until));
        }

        // A roll's place (section frame) `age` seconds after it leaves its hole, and how long it shows: RollingSpawner.Pose's rule
        // (rising out of the hole over its emerge, then down its lane at RollSpeed on its profile, sinking into the grate past the
        // drain) with the Rules' numbers.
        static double RollDuration => (R.RampRollHoleZ - (R.RampRollDrainZ - 1)) / R.RollSpeed;

        static Vector3 RollAt(RollingSchedule.Roll e, double age)
        {
            double r = (e.Statue ? R.RollBigDiameter : R.RollSmallDiameter) / 2, z = R.RampRollHoleZ - Math.Max(0, age) * R.RollSpeed, y;
            if (age < 0)
            {
                double u = Math.Max(0, Math.Min(1, 1 + age / Math.Max(.01, rollEmerge)));
                y = R.RollProfile(R.RampRollProfileZ, R.RampRollProfileY, R.RampRollHoleZ) - r - .1 + u * (2 * r + .1);
            }
            else
            {
                y = R.RollProfile(R.RampRollProfileZ, R.RampRollProfileY, z) + r;
                if (z < R.RampRollDrainZ) y -= (R.RampRollDrainZ - z) * (2 * r + .3);
            }
            return P(R.RampRollLaneX[e.Lane], y, z);
        }

        static void Plan()
        {
            probes.Clear();
            probeIndex = 0;
            probeWaiting = false;
            PlanRolls(T0 + ClearWindow + 10);
            for (int k = 0; k < Samples; k++)
            {
                int n = k;
                Add(T0 + SampleStep * n, t => Sample(n, t));
            }
            double after = T0 + SampleStep * Samples + 1;
            // P3: each hammer just before, at and just after the bottom of its swing, and at both ends of its body-height arc.
            double turn = 360 / R.HammerDegreesPerSecond;
            for (int i = 0; i < hammers.Length; i++)
            {
                int h = i;
                double bottom = Next(R.Wrap(-R.HammerPhase(h), turn), turn);
                Add(bottom - Nudge, t => HeadZ(h, 0));
                Add(bottom, t => HammerBottom(h, t));
                Add(bottom + Nudge, t => HeadZ(h, 1));
                foreach (int sign in new[] { -1, 1 })
                {
                    int s = sign;
                    double angle = s > 0 ? R.HammerBodyHalfAngle : 360 - R.HammerBodyHalfAngle;
                    Add(Next(R.Wrap(angle / R.HammerDegreesPerSecond - R.HammerPhase(h), turn), turn), t => HammerEdge(h, t, s));
                }
            }
            // P4: the bridge's coins at eight poses, BridgeProbeEvery apart (R929: over two of each coin's slots, turning and still).
            const double BridgeProbeEvery = 1.7;
            for (int j = 0; j < 8; j++) Add(after + j * BridgeProbeEvery, Seams);
            // R929 P1: each bridge coin either side of and at two of its slots' edges (BridgeSlotIndex steps there): the cut.
            for (int i = 0; i < R.BridgeCoinCount; i++)
                for (int j = 0; j < 2; j++)
                {
                    int coin = i, which = j;
                    double edge = Next(R.Wrap(-R.BridgeSlotPhase[coin], R.BridgeSlot[coin]), R.BridgeSlot[coin]) + (1 + j) * R.BridgeSlot[coin];
                    Add(edge - Nudge, t => CoinEdge(coin, which, 0, edge, t));
                    Add(edge, t => BridgeCoins(t, Clock(t) + " (bridge coin " + (coin + 1) + "'s slot edge)"));
                    Add(edge + Nudge, t => CoinEdge(coin, which, 1, edge, t));
                }
            // P5: each gem crossing each lane's line, both ways, in its first period after T0.
            for (int i = 0; i < R.GemCount; i++)
                foreach (int side in new[] { -1, 1 })
                {
                    int gem = i, lane = side;
                    foreach (double t in LaneCrossings(gem, lane)) Add(t, at => GemCrossing(gem, lane, at));
                }
            // P15: each roof drawer in the middle of its hold, out.
            for (int i = 0; i < R.DrawerZ.Length; i++)
            {
                int d = i;
                Add(Next(R.Wrap(R.DrawerRest + R.DrawerOutSeconds + R.DrawerHold / 2 - R.DrawerPhase[d], R.DrawerCycle), R.DrawerCycle), t => DrawerOutFull(d, t));
            }
            // P13: the scales' live state through their net block, at three times.
            for (int j = 0; j < 3; j++) Add(after + 20 + j * 2.9, ScalesNet);
            // P14: the vault door shut, just passable, wide open and about to close; swinging both ways (a reading either side of
            // each swing's middle); its shove over the leaf through the closing swing.
            double period = R.DoorPeriod, swing = R.DoorSwing, hold = R.DoorOpenHold;
            Add(Next(2 * swing + hold + R.DoorShutHold / 2, period), DoorShut);
            Add(Next(R.DoorPassableStart + Nudge, period), t => DoorPasses(t, true));
            Add(Next((R.DoorPassableStart + R.DoorPassableEnd) / 2, period), t => DoorPasses(t, false));
            Add(Next(R.DoorPassableEnd - Nudge, period), t => DoorPasses(t, true));
            var swinging = new[] { swing / 2, swing + hold + swing / 2 };
            for (int r = 0; r < 2; r++)
            {
                double mid = Next(swinging[r], period);
                int a = 2 * r, b = 2 * r + 1;
                Add(mid - Nudge, t => DiscPose(a, t));
                Add(mid + Nudge, t => DiscPose(b, t));
            }
            for (double u = swing + hold; u <= 2 * swing + hold + 1e-9; u += .1) Add(Next(u, period), ShoveCovers);
            // P16: the board in the middle of the open hold of the next ten patterns (the most tiles away at once).
            double open = Next(R.BoardWarn + R.BoardOpenStroke + R.BoardOpenHold / 2 - R.BoardPhase, R.BoardPeriod);
            for (int j = 0; j < 10; j++) Add(open + j * R.BoardPeriod, t => Board(t, Clock(t)));
            // Pictures: a face drawer out (R929: the middle cell in the middle of its hold), the gems at the end of their swings
            // over the coins, a wind jet blowing, the round door open, a board pattern open (the hammers, a roof drawer out and
            // the door shut are taken with their probes).
            double held = NextPunch(R.ClimbFiles / 2, R.ClimbRows / 2, T0) + R.ClimbOut + R.ClimbHold / 2;
            Add(held, t => Picture("climb_face_drawer_out", P(R.BridgeCoinX + 3, R.Gallery + 2.5, R.LandingZ0 + .5), P(0, (R.FaceFoot + R.FaceTop) / 2, R.FaceZ), 70f));
            Add(Next(R.GemPeriod[1] / 4 - R.GemPhase[1], R.GemPeriod[1]),
                t => Picture("gems_and_pistons", P(R.TowerLaneX + 8, R.TowerTop(R.GemRow[1]) + 6, R.GemPivotZ(1) - 8), P(0, R.TowerTop(R.GemRow[1]) + 1, R.GemPivotZ(1)), 70f));
            Add(Next(R.WindIdleSeconds + R.WindWarnSeconds + R.WindBlowSeconds / 2 - R.WindPhase[0], R.WindCycle),
                t => Picture("wind_blowing", P(R.RoofWalkX, R.Roof + 3, R.WindZ0(0) - 4), P(R.RoofWalkX, R.Roof + 1, (R.WindZ0(0) + R.WindZ1(0)) / 2), 70f));
            Add(Next(swing + hold / 2, period), t => Picture("door_open", P(0, R.Finale + 2, R.BalconyZ0 + .5), P(0, R.Finale + R.DoorCentreAbove, R.DoorZ), 66f));
            Add(open, t => Picture("board_open", P(0, R.Finale + 5, R.BoardZ0 - 1), P(0, R.Finale, (R.BoardZ0 + R.BoardZ1) / 2), 66f));
            // P10: SectionValidator at the time that keeps every span's line clearest.
            double clear = SpanClearTime(out spanMargin, out spanLimit);
            Check(spanMargin > .1, "P10 no time within " + F(ClearWindow) + " s keeps every span's line clear by more than " + F(spanMargin) + " m (" + spanLimit + ")");
            Add(clear, SectionsInPlay);
            Log("Planned " + probes.Count + " frozen clock times from T0 = " + F(T0));
        }

        // R928 (v6 2): the times, in gem i's first period after T0, at which its stone's middle crosses the lane line on `side`
        // (GemX = side x TowerLaneX), both ways - found every millisecond and halved down to a microsecond.
        static List<double> LaneCrossings(int i, int side)
        {
            var found = new List<double>();
            double x = side * R.TowerLaneX, from = T0, step = .001;
            Func<double, double> off = t => R.GemX(i, t) - x;
            for (double t = from; t < from + R.GemPeriod[i]; t += step)
            {
                double a = off(t), b = off(t + step);
                if (a == 0 || Math.Sign(a) == Math.Sign(b)) continue;
                double lo = t, hi = t + step;
                for (int k = 0; k < 12; k++)
                {
                    double mid = (lo + hi) / 2;
                    if (Math.Sign(off(mid)) == Math.Sign(a)) lo = mid;
                    else hi = mid;
                }
                found.Add((lo + hi) / 2);
            }
            return found;
        }

        // Steps the probes: the clock frozen at the next one's time, then, once every part has stood there three physics steps
        // and two frames (cues and the wind's streaks read the clock in Update), its reading. True once all are read.
        static bool Probing()
        {
            if (probeIndex >= probes.Count)
            {
                ObstacleClock.Use(null);
                return true;
            }
            var step = probes[probeIndex];
            if (!probeWaiting)
            {
                double at = step.Clock;
                ObstacleClock.Use(() => at);
                probeWaiting = true;
                probeFixed = Time.fixedTimeAsDouble;
                probeFrame = Time.frameCount;
                return false;
            }
            if (Time.frameCount < probeFrame + 2 || Time.fixedTimeAsDouble < probeFixed + 3 * Time.fixedDeltaTime - 1e-6) return false;
            Physics.SyncTransforms();
            step.Act(step.Clock);
            probeWaiting = false;
            probeIndex++;
            return false;
        }

        // ------------------------------------------------------------------ P1, P6, P8 at every sample

        // The samples' times rise, so the roll spawner (which forgets a roll once it has drained) shows here every roll its
        // schedule has: the rolls are read in the samples only.
        static void Sample(int k, double t)
        {
            string at = Clock(t);
            Hammers(t, at);
            FaceDrawers(t, at);
            RoofDrawers(t, at);
            Pistons(t, at);
            Gems(t, at);
            BridgeCoins(t, at);
            Scales(t, at);
            WindJets(t, at);
            VaultDoor(t, at);
            Board(t, at);
            Rolls(t, at);
            GuardLooks(t, at);
            Cues(t, at);
            if (k == 0) Overviews();
        }

        // R929: every cell's drawer front at ClimbCellFrontZ of its own cell, in its file and its row (its punches at random
        // times of its own, so neighbours may be out together); the cells seen out are counted for the log.
        static void FaceDrawers(double t, string at)
        {
            for (int f = 0; f < R.ClimbFiles; f++)
                for (int r = 0; r < R.ClimbRows; r++)
                {
                    if (fronts[f, r] == null) continue;
                    var box = SectionBox(fronts[f, r]);
                    float off = Mathf.Max(Mathf.Max(Mathf.Abs(box.min.z - (float)R.ClimbCellFrontZ(f, r, t)), Mathf.Abs(box.center.x - (float)R.ClimbFileX(f))),
                                          Mathf.Max(Mathf.Abs(box.min.y - (float)R.ClimbCellY0(r)), Mathf.Abs(box.max.y - (float)R.ClimbCellY1(r))));
                    Measure("P1 face drawer fronts at ClimbCellFrontZ of their own cells, in their files and rows (0.02 m)", off, .02, "face drawer " + N.Cell(f, r) + " at " + at);
                    if (R.ClimbCellOut(f, r, t) > .5) facesSeenOut.Add(f * R.ClimbRows + r);
                }
        }

        // R929: the start of cell (f, r)'s next punch (its out stroke) at or after `from`, past one under way there.
        static double NextPunch(int f, int r, double from)
        {
            double p = from;
            while (R.ClimbCellPunching(f, r, p)) p += .05;
            return p + R.ClimbCellPunchIn(f, r, p);
        }

        // R928 (v6 4): every roof drawer's face (its box's side toward the walk: the cabinet's side is DrawerSide) at DrawerFaceX
        // on its cell's middle; never past the walk's far, open edge (P15).
        static void RoofDrawers(double t, string at)
        {
            for (int i = 0; i < roofBoxes.Length; i++)
            {
                if (roofBoxes[i] == null) continue;
                int side = R.DrawerSide[i];
                var box = SectionBox(roofBoxes[i]);
                double face = side > 0 ? box.min.x : box.max.x, far = R.RoofWalkX - side * R.RoofWalkHalf;
                Measure("P1 roof drawer faces at DrawerFaceX, each from its own side, on its cell's middle (0.02 m)",
                        Math.Max(Math.Abs(face - R.DrawerFaceX(i, t)), Math.Abs(box.center.z - R.DrawerZ[i])), .02, N.RoofDrawer(i) + " at " + at);
                Measure("P15 a roof drawer's face never past the walk's open edge", side * (far - face), .005, N.RoofDrawer(i) + " at " + at + ": face x " + F(face));
            }
        }

        static void Hammers(double t, string at)
        {
            double r = (R.HammerInner + R.HammerOuter) / 2;
            var angles = new float[hammers.Length];
            bool all = true;
            for (int i = 0; i < hammers.Length; i++)
            {
                if (hammers[i] == null || heads[i] == null) { all = false; continue; }
                double a = R.HammerAngle(i, t) * Math.PI / 180;
                Vector3 axle = L(hammers[i].position), head = L(Centre(heads[i]));
                var want = axle + new Vector3(0f, (float)(-r * Math.Cos(a)), (float)(-r * Math.Sin(a)));
                float off = Mathf.Max(Mathf.Abs(head.z - (float)R.HammerHeadZ(i, t)), (head - want).magnitude);
                Measure("P1 hammer heads on HammerHeadZ and HammerAngle (0.05 m)", off, .05, "hammer " + (i + 1) + " at " + at);
                // The head's own angle: hanging is 0, a positive turn sweeps it toward -z at the bottom.
                angles[i] = Mathf.Atan2(-(head.z - axle.z), -(head.y - axle.y)) * Mathf.Rad2Deg;
            }
            if (!all) return;
            for (int i = 1; i < angles.Length; i++)
                Measure("P3 the hammers in the same phase (0.5°)", Mathf.Abs(Mathf.DeltaAngle(angles[0], angles[i])), .5, at, "°");
        }

        // R927 (v5 3.1): every piston row's top at TowerTop of its own row and lane.
        static void Pistons(double t, string at)
        {
            for (int i = 0; i < PistonRows; i++)
                for (int s = 0; s < 2; s++)
                {
                    if (pistonTops[i, s] == null) continue;
                    int k = R.TowerPistonFirst + i, side = s == 0 ? -1 : 1;
                    var b = SectionBox(pistonTops[i, s]);
                    Measure("P1 the piston rows' tops at TowerTop of their row and lane, on their lines (0.02 m)",
                            Math.Max(Math.Abs(b.max.y - R.TowerTop(k, side, t)), Math.Max(Math.Abs(b.center.x - side * R.TowerLaneX), Math.Abs(b.center.z - R.TowerZ(k)))), .02,
                            N.CoinPiston(k, side) + " at " + at);
                }
        }

        // R928 (v6 2): every gem turned by its own GemAngle about z on its pivot, its stone's middle at GemX, GemY.
        static void Gems(double t, string at)
        {
            for (int i = 0; i < gems.Length; i++)
            {
                if (gems[i] == null || gemStones[i] == null) continue;
                string who = N.Gem(i) + " at " + at;
                float turn = Vector3.SignedAngle(Vector3.down, LRot(gems[i].rotation) * Vector3.down, Vector3.forward);
                Measure("P1 the gems turned GemAngle about z, each its own (0.5°)", Mathf.Abs(Mathf.DeltaAngle(turn, (float)R.GemAngle(i, t))), .5, who, "°");
                Measure("P1 the gems on their pivots, their stones' middles at GemX, GemY (0.02 m)",
                        Math.Max((L(gems[i].position) - P(R.GemPivotX, R.GemPivotY(i), R.GemPivotZ(i))).magnitude,
                                 (L(gemStones[i].transform.position) - P(R.GemX(i, t), R.GemY(i, t), R.GemPivotZ(i))).magnitude), .02, who);
            }
        }

        // R928 (v6 3): every bridge coin turned by its own BridgeCoinAngle about +y (Unity's turn: +z toward +x) on its axis, its
        // top at Gallery, turning about +y only.
        static void BridgeCoins(double t, string at)
        {
            for (int i = 0; i < bridgeCoins.Length; i++)
            {
                if (bridgeCoins[i] == null) continue;
                string who = N.BridgeCoin(i) + " at " + at;
                var turn = LRot(bridgeCoins[i].rotation);
                var forward = turn * Vector3.forward;
                float angle = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
                Measure("P1 the bridge's coins turned BridgeCoinAngle about +y, each its own (0.5°)", Mathf.Abs(Mathf.DeltaAngle(angle, (float)R.BridgeCoinAngle(i, t))), .5, who, "°");
                Measure("P1 the bridge's coins turn about +y only (0.5°)", Vector3.Angle(turn * Vector3.up, Vector3.up), .5, who, "°");
                Measure("P1 the bridge's coins on their axes, their tops at Gallery (0.02 m)",
                        Math.Max((L(bridgeCoins[i].position) - P(R.BridgeCoinX, R.Gallery, R.BridgeCoinZ(i))).magnitude,
                                 coinDecks[i] != null ? Math.Abs(SectionBox(coinDecks[i]).max.y - R.Gallery) : 0), .02, who);
                // R929: its mover cuts over the last sample's step exactly where its schedule starts a new slot.
                if (coinCuts[i] != null)
                    Expect("P1 every bridge coin's mover cuts exactly where BridgeCoinCut does", coinCuts[i](t - SampleStep, t) == R.BridgeCoinCut(i, t - SampleStep, t), who);
            }
        }

        // R929 P1: bridge coin i's angle read Nudge before (side 0) or after (side 1) a slot's edge (its `which`th probed one):
        // against BridgeCoinAngle as every sample, and kept for Evaluate - the pose before must stand on a multiple of
        // BridgeStep, the one after at 0 (the slot's turn starting again), so the cut moves the look by whole steps; and the
        // mover must cut across the edge and nowhere either side of it.
        static void CoinEdge(int i, int which, int side, double edge, double t)
        {
            if (bridgeCoins[i] == null) return;
            BridgeCoins(t, Clock(t) + " (bridge coin " + (i + 1) + (side == 0 ? " before" : " after") + " its slot's edge)");
            var forward = LRot(bridgeCoins[i].rotation) * Vector3.forward;
            float angle = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            string who = N.BridgeCoin(i) + " " + (side == 0 ? "before" : "after") + " its slot's edge at " + Clock(edge);
            double step = R.BridgeStep, rules = R.BridgeCoinAngle(i, t), whole = Math.Round(rules / step) * step;
            Measure("P1 at a slot's edge every bridge coin stands on a multiple of BridgeStep before it and at 0 after it (0.5°)",
                    side == 0 ? Math.Abs(Mathf.DeltaAngle(angle, (float)whole)) : Math.Abs(Mathf.DeltaAngle(angle, 0f)), .5, who + ": " + F(angle) + "°", "°");
            Expect("P1 the Rules start a new slot at every slot's edge probed (BridgeCoinCut across it)", R.BridgeCoinCut(i, edge - Nudge, edge + Nudge) &&
                   !R.BridgeCoinCut(i, edge - 2 * Nudge, edge - Nudge) && !R.BridgeCoinCut(i, edge + Nudge, edge + 2 * Nudge), who);
            if (coinCuts[i] != null && side == 1)
                Expect("P1 every bridge coin's mover cuts across its slot's edge and not either side of it", coinCuts[i](edge - Nudge, edge + Nudge) &&
                       !coinCuts[i](edge - 2 * Nudge, edge - Nudge) && !coinCuts[i](edge + Nudge, edge + 2 * Nudge), who);
            coinEdge[i, side] = angle;
            coinEdgeRead[i, side] = true;
            coinEdgeAt[i] = edge;
            if (side == 1 && coinEdgeRead[i, 0])
            {
                // The look across the edge: the jump between the two poses a whole number of BridgeStep (the look repeats).
                double jump = R.Wrap(coinEdge[i, 0] - coinEdge[i, 1], step);
                Measure("P1 a bridge coin's cut at a slot's edge moves its look by whole BridgeSteps (0.5°)", Math.Min(jump, step - jump), .5,
                        N.BridgeCoin(i) + " across its slot's edge at " + Clock(edge) + ": " + F(coinEdge[i, 0]) + "° to " + F(coinEdge[i, 1]) + "°", "°");
                Log("P1 " + N.BridgeCoin(i) + " across its slot's edge " + (which + 1) + " at " + Clock(edge) + ": " + F(coinEdge[i, 0]) + "° before, " + F(coinEdge[i, 1]) +
                    "° after (slots " + R.BridgeSlotIndex(i, edge - Nudge) + " and " + R.BridgeSlotIndex(i, edge + Nudge) + ")");
                coinEdgeRead[i, 0] = coinEdgeRead[i, 1] = false;
            }
        }

        // R928 (v6 5): the great scales at every sample - their state within -1..1, every pan's body (the physics' pose, not the
        // drawn one) at ScalePanTop of that state over its centre and within ScaleRiseMax of level, no rider counted while
        // nobody stands on them, the yoke tilted to the plane through the pans' hangers (VaultScales'), 1°.
        static void Scales(double t, string at)
        {
            if (scales == null) return;
            float roll = scales.Roll, pitch = scales.Pitch;
            Expect("P1 the scales' state within -1..1", Math.Abs(roll) <= 1f && Math.Abs(pitch) <= 1f, at + ": roll " + F(roll) + ", pitch " + F(pitch));
            foreach (int row in Rows)
                foreach (int column in Columns)
                {
                    var pan = scalePans[VaultScales.Index(column, row)];
                    if (pan == null) continue;
                    string who = N.ScalePan(column, row) + " at " + at;
                    var body = pan.GetComponent<Rigidbody>();
                    var p = L(body != null ? body.position : pan.transform.position);
                    double top = R.ScalePanTop(column, row, roll, pitch);
                    Measure("P1 every scale pan at ScalePanTop of the scales' state, over its centre (0.02 m)",
                            Math.Max(Math.Abs(p.y - top), Math.Max(Math.Abs(p.x - R.ScalePanCentreX(column)), Math.Abs(p.z - R.ScalePanCentreZ(row)))), .02, who + ": y " + F(p.y) + ", the state's " + F(top));
                    Measure("P1 every scale pan within ScaleRiseMax of level", Math.Abs(p.y - R.Terrace), R.ScaleRiseMax + .01, who);
                    Expect("P1 the scales count no rider while nobody stands on them", scales.Riders(column, row) == 0, who + ": " + scales.Riders(column, row) + " rider(s)");
                }
            if (yoke == null) return;
            float spanX = R.ScalePanCentreX(R.ScaleEast) - R.ScalePanCentreX(R.ScaleWest), spanZ = R.ScalePanCentreZ(R.ScaleNorth) - R.ScalePanCentreZ(R.ScaleSouth);
            var normal = new Vector3(2f * R.ScaleArm * roll / spanX, 1f, 2f * R.ScaleArm * pitch / spanZ).normalized;
            Measure("P1 the scales' yoke tilted with the pans (the plane through their hangers, 1°)", Vector3.Angle(LDir(yoke.up), normal), 1, at + ": roll " + F(roll) + ", pitch " + F(pitch), "°");
        }

        // R928 (v6 4): every wind jet blowing exactly while WindBlowing (its own clock rule), along WindDirection, its streaks
        // shown exactly then, in CueRed.
        static void WindJets(double t, string at)
        {
            for (int i = 0; i < windJets.Length; i++)
            {
                var jet = windJets[i];
                if (jet == null) continue;
                string who = N.WindJet(i) + " at " + at;
                bool blowing = R.WindBlowing(i, t);
                Expect("P6 every wind jet blowing exactly while WindBlowing", jet.Blowing == blowing, who + ": " + (jet.Blowing ? "blowing" : "calm") + ", the Rules " + (blowing ? "blowing" : "calm"));
                Expect("P6 every wind jet blows along WindDirection", Vector3.Angle(LDir(jet.Way), P(R.WindDirection(i), 0, 0)) < 1f, who + ": " + V(LDir(jet.Way)));
                var streaks = windStreaks[i];
                if (streaks == null) continue;
                Expect("P6 every wind jet's streaks shown exactly while it blows", streaks.activeInHierarchy == blowing, who + ": streaks " + (streaks.activeInHierarchy ? "shown" : "hidden"));
                if (blowing)
                    foreach (var r in streaks.GetComponentsInChildren<Renderer>(true))
                        Expect("P6 the wind's streaks in CueRed", MaterialName(r).StartsWith(RoyalVaultLook.CueRed.name), Name(r.transform) + " wears " + MaterialName(r));
            }
        }

        // R1003 (V10'): the vault door's leaf on the hinge's axis at the floor, turned DoorAngle about y; its shove riding it
        // (on the leaf's root, turning with it).
        static void VaultDoor(double t, string at)
        {
            if (vaultDisc == null) return;
            var c = L(vaultDisc.position);
            Measure("P1 the vault door's leaf on the hinge's axis at the floor (0.02 m)", (c - P(R.DoorHingeX, R.Finale, R.DoorHingeZ)).magnitude, .02, at);
            var turn = LRot(vaultDisc.rotation);
            Measure("P1 the vault door's leaf turned DoorAngle about y (0.5°)", Quaternion.Angle(turn, Quaternion.Euler(0f, (float)R.DoorAngle(t), 0f)), .5, at, "°");
            if (vaultShove == null) return;
            Measure("P1 the vault door's shove on the leaf's root (0.02 m)", (L(vaultShove.position) - c).magnitude, .02, at);
            Measure("P1 the vault door's shove turns with the leaf (0.5°)", Quaternion.Angle(LRot(vaultShove.rotation), turn), .5, at, "°");
        }

        // A tile's hinge: its square's west edge less the gap between tiles, BoardTileThick under the floor, on its rank's middle.
        static Vector3 TileHinge(int file, int rank) =>
            P(R.BoardSquareX(file) - R.BoardSquare / 2 + (R.BoardSquare - R.BoardTile) / 2, R.Finale - R.BoardTileThick, R.BoardSquareZ(rank));

        // Spec v5 4.9: "a pawn standing anywhere has a shut neighbour or a shut tile within 2 m at every moment" (the Core test's
        // number; a runner covers it in the warning, BoardWarn x RunSpeed).
        const double BoardRefuge = 2;

        // R927 (v5 4.9): every tile turned by its own BoardTileOpen about its hinge; P16 none away but where the running pattern
        // opens one, never more than it opens, and every point of the board (every 0.5 m) within BoardRefuge of a refuge - a
        // fixed rank, or a tile measured shut that the running pattern leaves shut.
        static void Board(double t, string at)
        {
            var move = R.BoardPattern(R.BoardPatternAt(t));
            int away = 0, opens = R.BoardOpenCount(move);
            var refuge = new bool[R.BoardFiles + 1, R.BoardRanks + 1];
            string pattern = move.Kind + " (file " + move.File + ", rank " + move.Rank + ")";
            for (int file = 1; file <= R.BoardFiles; file++)
                for (int rank = 1; rank <= R.BoardRanks; rank++)
                {
                    if (!R.BoardTileRank(rank)) { refuge[file, rank] = true; continue; }
                    var root = tiles[file, rank];
                    if (root == null) continue;
                    string who = N.BoardTile(file, rank) + " at " + at;
                    float turn = Vector3.SignedAngle(Vector3.right, LRot(root.rotation) * Vector3.right, Vector3.forward);
                    Measure("P1 the board's tiles turned by BoardTileOpen about their hinges (0.5°)", Mathf.Abs(Mathf.DeltaAngle(turn, (float)(-R.BoardTileDegrees * R.BoardTileOpen(file, rank, t)))),
                            .5, who, "°");
                    Measure("P1 the board's tiles on their hinges (0.02 m)", (L(root.position) - TileHinge(file, rank)).magnitude, .02, who);
                    bool down = Mathf.Abs(turn) > .5f;
                    if (down)
                    {
                        away++;
                        Expect("P16 a tile away only where the running pattern opens one", R.BoardOpens(move, file, rank), who + ": the pattern " + pattern);
                    }
                    refuge[file, rank] = !down && !R.BoardOpens(move, file, rank);
                }
            Expect("P16 never more tiles away than the pattern opens", away <= opens, at + ": " + away + " away, " + pattern + " opens " + opens);
            double worst = 0;
            var worstAt = Vector3.zero;
            for (double x = R.BoardX0 + .25; x < R.BoardX1; x += .5)
                for (double z = R.BoardZ0 + .25; z < R.BoardZ1; z += .5)
                {
                    double near = double.MaxValue;
                    for (int file = 1; file <= R.BoardFiles; file++)
                        for (int rank = 1; rank <= R.BoardRanks; rank++)
                        {
                            if (!refuge[file, rank]) continue;
                            double dx = Math.Max(0, Math.Abs(x - R.BoardSquareX(file)) - R.BoardSquare / 2), dz = Math.Max(0, Math.Abs(z - R.BoardSquareZ(rank)) - R.BoardSquare / 2);
                            near = Math.Min(near, Math.Sqrt(dx * dx + dz * dz));
                        }
                    if (near > worst) { worst = near; worstAt = P(x, R.Finale, z); }
                }
            Measure("P16 every point of the board within 2 m of a fixed rank or of a shut tile its pattern leaves shut", worst, BoardRefuge, at + " (" + pattern + "), the farthest " + V(worstAt));
        }

        // R927 (v5 4.5): P1 every roll the spawner shows where its schedule has it (the nearest of its kind within 0.03 m) and
        // every roll its schedule has shown (but on the edge of showing); P8 every hole glowing, blinking, through the warning
        // before a roll comes out of it, and dark otherwise.
        static void Rolls(double t, string at)
        {
            if (spawner == null) return;
            double duration = RollDuration, emerge = rollEmerge;
            var showing = rolls.Where(e => t - e.Time >= -emerge && t - e.Time <= duration).ToList();
            var matched = new HashSet<long>();
            foreach (Transform roll in spawner.transform)
            {
                bool coin = roll.name == N.RampRoll + " coin";
                if (!roll.gameObject.activeSelf || !coin && roll.name != N.RampRoll + " bar") continue;
                var body = roll.GetComponent<Rigidbody>();
                var p = L(body != null ? body.position : roll.position);
                double best = double.PositiveInfinity;
                long serial = -1;
                foreach (var e in showing)
                {
                    if (e.Statue != coin) continue;
                    double d = (RollAt(e, t - e.Time) - p).magnitude;
                    if (d < best) { best = d; serial = e.Serial; }
                }
                Measure("P1 every roll where its RollingSchedule has it (the section's seed, the spawner's salt; 0.03 m)", best, .03, Name(roll) + " at " + V(p) + ", " + at);
                if (serial >= 0 && best <= .03) matched.Add(serial);
            }
            foreach (var e in showing)
            {
                double age = t - e.Time;
                if (age < -emerge + .02 || age > duration - .02) continue;   // on the edge of showing: either way
                Expect("P1 every roll its schedule has out shown by its spawner", matched.Contains(e.Serial),
                       N.RampRolls + "' roll " + e.Serial + (e.Statue ? " (a coin)" : " (a bar)") + " in lane " + (e.Lane + 1) + ", " + F(age) + " s out, at " + at);
            }
            for (int lane = 0; lane < R.RampRollLaneX.Length; lane++)
            {
                var glow = spawner.transform.Find(N.RampRollGlow + " " + (lane + 1));
                if (glow == null) continue;   // E11 says so
                int ln = lane;
                bool warned = rolls.Any(e => e.Lane == ln && t - e.Time >= -R.RollWarning && t - e.Time < 0), want = warned && R.Blink(t);
                var r = glow.GetComponent<Renderer>();
                Expect("P8 the roll holes glow through their warnings, blinking, in CueRed", glow.gameObject.activeSelf == want && (r == null || MaterialName(r).StartsWith(RoyalVaultLook.CueRed.name)),
                       Name(glow) + " at " + at + ": " + (warned ? "warned" : "not warned") + (warned ? (R.Blink(t) ? " (lit)" : " (dark)") : "") + ", " + (glow.gameObject.activeSelf ? "shown" : "hidden"));
            }
        }

        static readonly Dictionary<string, int> cueStates = new Dictionary<string, int>();

        // The state a cue's own rule gives it at t (each by its kind and the index where it stands), and a countdown's words.
        static R.Cue Want(CueRef c, double t, out string words)
        {
            words = null;
            switch (c.Kind)
            {
                case CueKind.Hammer: return R.HammerCue(c.Index, t);
                case CueKind.File: return R.ClimbFileCue(c.Index, t);
                case CueKind.Cell: return R.ClimbCellCue(c.Index, c.Side, t);
                case CueKind.Coin: return R.BridgeCoinCue(c.Index, t);
                case CueKind.RoofDrawer: return R.DrawerCue(c.Index, t);
                case CueKind.Tower: return R.TowerCue(c.Index, c.Side, t);
                case CueKind.Gem: return R.GemCue(c.Index, c.Side, t);
                case CueKind.Wind: return R.WindCue(c.Index, t);
                case CueKind.DoorLamp: return R.DoorLampCue(c.Index, t);
                case CueKind.Board: return R.BoardCue(c.Index, c.Side, t);
                // R958: a guard's lamp and "!" read its state (the authority's), not the clock.
                case CueKind.Guard: return vaultGuards != null ? R.GuardCue(vaultGuards.State(c.Index)) : R.Cue.Off;
                case CueKind.GuardAlert:
                    words = vaultGuards != null && R.GuardSpotting(vaultGuards.State(c.Index), t) ? "!" : "";
                    return R.Cue.Stop;
                default:
                    words = R.DoorSign(t, out var look);
                    return look;
            }
        }

        // The cue vocabulary (RoyalVaultRules.Cue): Off hidden, Go green, Warn red only while Blink, Stop red; R927 (v5 4.8,
        // R725's) a countdown's words in their colour - ink (Off), green, red - hidden only while a Warn blinks off. The static
        // cues are always lit in gold. R958: `only` - the cues of one kind or a few (the guards' trials read theirs every frame);
        // the static cues then aside.
        static void Cues(double t, string at, Func<CueRef, bool> only = null)
        {
            bool lit = R.Blink(t);
            string red = RoyalVaultLook.CueRed.name, green = RoyalVaultLook.CueGreen.name;
            foreach (var c in cues)
            {
                if (only != null && !only(c)) continue;
                var want = Want(c, t, out string words);
                string key = c.Kind + " " + want;
                cueStates.TryGetValue(key, out int seen);
                cueStates[key] = seen + 1;
                if (c.Text != null)
                {
                    var tr = c.Renderers.Length > 0 ? c.Renderers[0] : null;
                    bool shown = tr == null || Shown(tr), ok = c.Text.text == (words ?? "");
                    if (ok && !string.IsNullOrEmpty(words))
                    {
                        var colour = c.Text.color;
                        switch (want)
                        {
                            case R.Cue.Go: ok = shown && Near(colour, RoyalVaultLook.GreenColor); break;
                            case R.Cue.Stop: ok = shown && Near(colour, RoyalVaultLook.RedColor); break;
                            case R.Cue.Warn: ok = lit ? shown && Near(colour, RoyalVaultLook.RedColor) : !shown; break;
                            default: ok = shown && Near(colour, RoyalVaultLook.InkColor); break;
                        }
                    }
                    Expect(c.Kind == CueKind.GuardAlert ? "P8 every guard's \"!\" while it spots a pawn (GuardSpotting of its state), in red"
                                                        : "P8 the round door's countdowns show DoorSign's words in their colour", ok,
                           c.Name + " at " + at + ": wanted \"" + words + "\" " + want + ", shows \"" + c.Text.text + "\" in " + Hex(c.Text.color) + (shown ? "" : " (hidden)"));
                    continue;
                }
                bool all = c.Renderers.Length > 0 && c.Renderers.All(Shown), none = c.Renderers.All(x => !Shown(x));
                string material = all ? MaterialName(c.Renderers[0]) : "";
                bool good;
                switch (want)
                {
                    case R.Cue.Off: good = none; break;
                    case R.Cue.Go: good = all && material.StartsWith(green); break;
                    case R.Cue.Stop: good = all && material.StartsWith(red); break;
                    default: good = lit ? all && material.StartsWith(red) : none; break;
                }
                Expect("P8 " + c.Kind.ToString().ToLowerInvariant() + " cues show their rule's state", good, c.Name + " at " + at + ": wanted " + want +
                       (want == R.Cue.Warn ? (lit ? " (lit)" : " (dark)") : "") + ", shows " + (all ? material : none ? "nothing" : "some of it"));
            }
            if (only != null) return;
            foreach (var r in statics) Expect("P8 the static cues always lit in gold", Shown(r) && StaticLook(r), Name(r.transform) + " at " + at + " wears " + MaterialName(r));
        }

        // R958: what each guard shows of its state at t, VaultGuards' own look (every PC's): its laser exactly while GuardLaser
        // (blinking while locked) from its muzzle (its aim + forward GuardBarrel) to its gun's point, thin while it follows a
        // pawn and thick while locked; its tracer exactly while its shot flies (Reload, GuardShotGone short of ShotEnd), centred
        // TracerLong / 2 behind the shot's point on its line; its flash at its muzzle and only within FlashSeconds (and a step)
        // of its shot. Its lamp and "!" are VaultCues (Cues).
        static void GuardLooks(double t, string at)
        {
            if (vaultGuards == null) return;
            bool lit = R.Blink(t);
            float step = Time.fixedDeltaTime;
            for (int g = 0; g < R.GuardCount; g++)
            {
                var aim = guardAims[g];
                if (aim == null) continue;
                var s = vaultGuards.State(g);
                string who = N.Guard(g) + " " + s.Phase + " at " + at;
                var muzzle = aim.position + aim.forward * (float)R.GuardBarrel;
                var laser = guardLasers[g];
                if (laser != null)
                {
                    bool locked = s.Phase == R.GuardPhase.Lock, want = R.GuardLaser(s, t) && (!locked || lit), good = Shown(laser) == want;
                    if (good && want)
                        good = (laser.GetPosition(0) - muzzle).magnitude < .01f && (laser.GetPosition(1) - W(P(s.AimX, s.AimY, s.AimZ))).magnitude < .01f &&
                               Mathf.Abs(laser.startWidth - (locked ? VaultGuards.LaserThick : VaultGuards.LaserThin)) < 1e-4f;
                    Expect("P18 every guard's laser exactly while GuardLaser (blinking while locked), from its muzzle to its gun's point, thick while locked", good,
                           who + ": wanted " + (want ? "on" : "off") + ", shows " + (Shown(laser) ? "on " + V(L(laser.GetPosition(0))) + " to " + V(L(laser.GetPosition(1))) + ", " + F(laser.startWidth) + " m" : "off"));
                }
                var tracer = guardTracers[g];
                if (tracer != null)
                {
                    double gone = R.GuardShotGone(s, t);
                    bool want = s.Phase == R.GuardPhase.Reload && t >= s.Since && gone < vaultGuards.ShotEnd(g), good = Shown(tracer) == want;
                    if (good && want)
                    {
                        R.GuardShotLine(g, s, out double mx, out double my, out double mz, out double dx, out double dy, out double dz);
                        var centre = W(P(mx + dx * gone, my + dy * gone, mz + dz * gone)) - frame.TransformDirection(P(dx, dy, dz)) * (VaultGuards.TracerLong * .5f);
                        good = (tracer.transform.position - centre).magnitude < .02f;
                    }
                    Expect("P18 every guard's tracer exactly while its shot flies, down the shot's line (GuardShotGone, short of ShotEnd)", good,
                           who + ": wanted " + (want ? "on, " + F(gone) + " m on" : "off") + ", shows " + (Shown(tracer) ? "on at " + V(L(tracer.transform.position)) : "off"));
                }
                var flash = guardFlashes[g];
                if (flash != null)
                {
                    double since = s.Phase == R.GuardPhase.Reload ? t - s.Since : double.PositiveInfinity;
                    bool may = since >= -1e-6 && since < VaultGuards.FlashSeconds + step + 1e-4;
                    Expect("P18 every guard's flash at its muzzle only just after its shot (FlashSeconds and a step)", !Shown(flash) || (may && (flash.transform.position - muzzle).magnitude < .01f),
                           who + ": shown " + F(since) + " s after the shot at " + V(L(flash.transform.position)));
                }
            }
        }

        // ------------------------------------------------------------------ P3, P4, P5, P10, P13, P14, P15, P16 at their own times

        static readonly float[,] headZ = new float[R.HammerAxleZ.Length, 2];
        static readonly bool[,] headRead = new bool[R.HammerAxleZ.Length, 2];

        static void HeadZ(int i, int which)
        {
            if (heads[i] == null) return;
            headZ[i, which] = L(Centre(heads[i])).z;
            headRead[i, which] = true;
        }

        // R928 (v6 3): at the bottom of its swing a hammer's head passes HammerAxleAbove - HammerOuter over the coins and meets
        // every point across the seam's crossing (BridgeCrossHalf either side of the middle line) at 0.5 m over them.
        static void HammerBottom(int i, double t)
        {
            if (heads[i] == null || hammers[i] == null || float.IsNaN(bridgeTop)) return;
            string at = "hammer " + (i + 1) + " at " + Clock(t);
            var head = SectionBox(heads[i]);
            float gap = head.min.y - bridgeTop;
            Measure("P3 hammer heads pass HammerAxleAbove - HammerOuter over the bridge's coins (0.03 m)", Mathf.Abs(gap - (float)(R.HammerAxleAbove - R.HammerOuter)), .03, at);
            float z = L(hammers[i].position).z, y = bridgeTop + .5f;
            int points = 0, hit = 0;
            for (double x = R.BridgeCoinX - R.BridgeCrossHalf; x <= R.BridgeCoinX + R.BridgeCrossHalf + 1e-3; x += .5)
            {
                points++;
                if (Overlaps(new Vector3((float)x, y, z), new Vector3(.05f, .05f, .05f), heads[i])) hit++;
            }
            Check(points > 0 && hit == points, "P3 " + at + ": its head meets " + hit + " of " + points + " points across the seam's crossing at 0.5 m");
            Log("P3 " + at + " (angle " + F(R.HammerAngle(i, t)) + "°): the head meets " + hit + " of " + points + " points across the crossing's " +
                F(2 * R.BridgeCrossHalf) + " m at 0.5 m, its lowest point " + F(gap) + " m over the coins");
            if (i == 0) Picture("hammers", P(R.BridgeCoinX + 7, R.Gallery + 5, R.HammerAxleZ[0] - 8), P(R.BridgeCoinX, R.Gallery + 1, (R.HammerAxleZ[0] + R.HammerAxleZ[R.HammerAxleZ.Length - 1]) / 2), 70f);
        }

        // At the end of the arc where some of the head is below HammerBodyTop (HammerBodyHalfAngle either way of hanging down):
        // its lowest corner is HammerBodyTop over the coins, HammerZoneHalf - HammerBodyMargin from the axle along the way - the
        // zone the Rules time runners against is the built head's.
        static void HammerEdge(int i, double t, int sign)
        {
            if (!(heads[i] is BoxCollider box) || hammers[i] == null || float.IsNaN(bridgeTop)) return;
            string at = "hammer " + (i + 1) + (sign > 0 ? " leaving" : " entering") + " body height at " + Clock(t) + " (angle " + F(R.HammerAngle(i, t)) + "°)";
            var lowest = Corners(box).OrderBy(c => c.y).First();
            float axle = L(hammers[i].position).z;
            Measure("P3 at HammerBodyHalfAngle a head's lowest corner is HammerBodyTop over the coins (0.03 m)", Mathf.Abs(lowest.y - bridgeTop - (float)R.HammerBodyTop), .03, at);
            Measure("P3 at HammerBodyHalfAngle a head's lowest corner is at its zone's edge (HammerZoneHalf - HammerBodyMargin, 0.03 m)",
                    Mathf.Abs(Mathf.Abs(lowest.z - axle) - (float)(R.HammerZoneHalf - R.HammerBodyMargin)), .03, at);
        }

        // R928 (v6 3) P4: the bridge with its coins turned - along the middle line and a metre and BridgeHopHalf either side of it,
        // J1 to the landing: four gaps, the edge gaps and the seams the Rules' round rims there (BridgeEdgeGap, BridgeSeamGap;
        // the decks' polygons allowed for), so the turning decks stay round on their axes.
        static void Seams(double t)
        {
            string at = Clock(t);
            double coin = Sagitta(R.BridgeCoinDiameter);
            foreach (double off in new[] { -R.BridgeHopHalf, -1, 0, 1, R.BridgeHopHalf })
            {
                double x = R.BridgeCoinX + off, d = Math.Abs(off);
                var line = new Branch { Name = "the bridge x " + F(x), Step = .1f, Points = new[] { P(x, R.Gallery, R.J1Z1 - 1), P(x, R.Gallery, R.LandingZ0 + 1) } };
                var real = GapsOf(Walk(line)).Where(g => g.Width > Seam).ToList();
                var want = new[] { R.BridgeEdgeGap(d), R.BridgeSeamGap(d), R.BridgeSeamGap(d), R.BridgeEdgeGap(d) };
                var slack = new[] { coin, 2 * coin, 2 * coin, coin };
                Check(real.Count == want.Length, "P4 " + line.Name + " at " + at + ": " + real.Count + " gap(s) (" + want.Length + " meant): " +
                      string.Join(", ", real.Select(g => F(g.Width) + " m from " + V(g.From))));
                for (int i = 0; i < Math.Min(real.Count, want.Length); i++)
                {
                    double miss = real[i].Width - want[i];
                    Measure("P4 the bridge's edge gaps and seams with its coins turned as the Rules have them (0.03 m; the decks' polygons allowed for)",
                            miss < 0 ? -miss : Math.Max(0, miss - slack[i]), .03, line.Name + " gap " + (i + 1) + " at " + at + ": " + F(real[i].Width) + " m (the Rules " + F(want[i]) + ")");
                    Measure("P4 the bridge level across its gaps with its coins turned (0.03 m)", real[i].Lip, .03, line.Name + " gap " + (i + 1) + " at " + at);
                }
            }
        }

        // R928 (v6 2) P5: gem i's stone crossing the lane line on `side`: its middle on the line, GemOverTop over the higher row's
        // (rest) top, on the pivot's z; the stone's depth inside the gap between the rows on the lane line (it never reaches
        // either stack's edge).
        static void GemCrossing(int i, int side, double t)
        {
            if (gemStones[i] == null) return;
            string at = N.Gem(i) + " over the " + (side < 0 ? "west" : "east") + " lane at " + Clock(t);
            int row = R.GemRow[i];
            var middle = L(gemStones[i].transform.position);
            Measure("P5 each gem crossing a lane's line GemOverTop over the higher row's top (0.03 m)",
                    Math.Max(Math.Max(Math.Abs(middle.x - side * R.TowerLaneX), Math.Abs(middle.z - R.GemPivotZ(i))), Math.Abs(middle.y - (R.TowerTop(row + 1) + R.GemOverTop))), .03,
                    at + ": its middle " + V(middle));
            var b = SectionBox(gemStones[i]);
            double near = R.TowerFarZ(row), far = R.TowerFarZ(row) + R.TowerGap;
            Measure("P5 each gem's stone inside the gap between its rows on the lane line", Math.Max(near - b.min.z, b.max.z - far), 0, at + ": z " + F(b.min.z) + ".." + F(b.max.z) +
                    " in the gap " + F(near) + ".." + F(far));
        }

        // R928 (v6 4) P15: roof drawer i at the middle of its hold (DrawerOut 1): its face on the walk's far, open edge and never
        // past it, its box over the walk's whole width.
        static void DrawerOutFull(int i, double t)
        {
            if (roofBoxes[i] == null) return;
            string at = N.RoofDrawer(i) + " at " + Clock(t);
            Check(R.DrawerOut(i, t) >= .999, "P15 the drawer-out probe missed " + at + "'s hold");
            int side = R.DrawerSide[i];
            var b = SectionBox(roofBoxes[i]);
            double face = side > 0 ? b.min.x : b.max.x, far = R.RoofWalkX - side * R.RoofWalkHalf;
            Measure("P15 every roof drawer at full stroke: its face on the walk's open edge (0.02 m)", Math.Abs(face - far), .02, at + ": face x " + F(face));
            Measure("P15 every roof drawer at full stroke: its face never past the open edge", side * (far - face), .005, at + ": face x " + F(face));
            Measure("P15 every roof drawer at full stroke over the walk's whole width (0.02 m)", Math.Max(0, Math.Max(b.min.x - R.RoofWalkX0, R.RoofWalkX1 - b.max.x)), .02, at);
            if (i == 0) Picture("roof_drawer_out", P(R.RoofWalkX + R.DrawerSide[0] * 1.5, R.Roof + 4, R.DrawerZ[0] - 6), P(R.RoofWalkX, R.Roof + 1, R.DrawerZ[0]), 66f);
        }

        // R928 (v6 5) P13: the scales' live state through their net block and back (NetTrip), within one 16-bit step over -1..1,
        // NetBytes each way.
        static void ScalesNet(double t)
        {
            if (scales == null) return;
            float roll = scales.Roll, pitch = scales.Pitch;
            if (!NetTrip(scales, out float readRoll, out float readPitch, out int wrote, out int read)) return;
            string at = Clock(t) + ": roll " + F(roll) + ", pitch " + F(pitch) + " -> " + F(readRoll) + ", " + F(readPitch);
            Expect("P13 the scales' net state NetBytes each way (WriteNet, ReadNet)", wrote == ScaleNetBytes && read == ScaleNetBytes, at + ": wrote " + wrote + ", read " + read + " bytes");
            Measure("P13 the scales' live roll and pitch through WriteNet and ReadNet and back within one 16-bit step over -1..1", Math.Max(Math.Abs(readRoll - roll), Math.Abs(readPitch - pitch)),
                    NetStep / 2 + 1e-6, at);
        }

        // R927 (v5 4.8, R725's) P14: shut, the leaf fills the opening over the floor (every point inside its round over the sill
        // and the floor, through the wall's depth, in its plate or its plug - R1003; R928: the floor cuts the opening,
        // DoorCentreAbove under its radius).
        static void DoorShut(double t)
        {
            if (vaultDiscBody == null) return;
            string at = Clock(t);
            Check(R.DoorOpen(t) <= 0, "P14 the shut probe missed the shut time (" + at + ")");
            double depth = (R.DoorWallZ1 - R.DoorWallZ0) / 2 + .3, c = R.Finale + R.DoorCentreAbove;
            int points = 0, hit = 0;
            foreach (double s in new[] { 0, .4, .8, 1.2, 1.6, 2.0, R.DoorOpeningRadius - .1 })
                for (int a = 0; a < (s > 0 ? 12 : 1); a++)
                {
                    double angle = a * 30 * Math.PI / 180, y = c + s * Math.Sin(angle);
                    if (y < R.Finale + .05) continue;   // under the floor: the sill's, not the opening's
                    points++;
                    var point = P(s * Math.Cos(angle), y, R.DoorZ);
                    if (Overlaps(point, P(.05, .05, depth), vaultDiscBody) || (vaultPlugBody != null && Overlaps(point, P(.05, .05, depth), vaultPlugBody))) hit++;
                }
            Check(points > 0 && hit == points, "P14 shut (" + at + "): the leaf misses " + (points - hit) + " of " + points + " points in the opening");
            Log("P14 shut (" + at + "): the leaf fills " + hit + " of " + points + " points in the opening");
            Picture("door_shut", P(0, R.Finale + 2, R.BalconyZ0 + .5), P(0, R.Finale + R.DoorCentreAbove, R.DoorZ), 66f);
        }

        // Passable: a DoorPassWidth way through the doorway DoorPassHeight over the floor is clear. At its first and last moments
        // that is the way DoorClearWidth measures there, from the opening's west side (the Rules' round, inside the built
        // polygon) to the swinging leaf (R1003: its plate or plug, DoorLeafWest; a box DoorPassWidth less 0.12 m long); wide
        // open, a DoorPassWidth box from DoorPassHeight up a metre in the doorway's middle.
        static void DoorPasses(double t, bool tight)
        {
            string at = Clock(t);
            Check(R.DoorPassableFor(t) > 0, "P14 the passable probe missed the passable time (" + at + ")");
            double depth = (R.DoorWallZ1 - R.DoorWallZ0) / 2 + .3, pass = R.DoorPassWidth, y = R.DoorPassHeight - R.DoorCentreAbove;
            Vector3 centre, half;
            if (tight)
            {
                double side = Math.Sqrt(R.DoorOpeningRadius * R.DoorOpeningRadius - y * y);
                centre = P(-side + pass / 2, R.Finale + R.DoorPassHeight, R.DoorZ);
                half = P(pass / 2 - .06, .02, depth);
            }
            else
            {
                centre = P(0, R.Finale + R.DoorPassHeight + .5, R.DoorZ);
                half = P(pass / 2, .5, depth);
            }
            var inWay = Solids(centre, half);
            Check(inWay.Count == 0, "P14 passable (" + at + "): a " + F(2 * half.x) + " m way through the doorway meets " + string.Join(", ", inWay));
            Log("P14 passable (" + at + ", DoorClearWidth " + F(R.DoorClearWidth(t)) + " m): a " + F(2 * half.x) + " x " + F(2 * half.y) + " m box at " + V(centre) +
                (inWay.Count == 0 ? " passes" : " is blocked"));
        }

        static readonly Vector3[] discPos = new Vector3[4];
        static readonly Quaternion[] discRot = new Quaternion[4];
        static readonly double[] discAt = new double[4];
        static readonly bool[] discRead = new bool[4];

        static void DiscPose(int slot, double t)
        {
            if (vaultDisc == null) return;
            discPos[slot] = L(vaultDisc.position);
            discRot[slot] = LRot(vaultDisc.rotation);
            discAt[slot] = t;
            discRead[slot] = true;
        }

        // R1003: swinging shut, the shove turns with the leaf and covers it (in the leaf's frame, ShoveShort) at every reading.
        static void ShoveCovers(double t)
        {
            if (vaultShoveShell == null || vaultDisc == null) return;
            var box = vaultShoveShell.GetComponent<BoxCollider>();
            if (box == null) return;
            string at = Clock(t);
            Measure("P14 swinging, the vault door's shove turns with the leaf (0.5°)", Quaternion.Angle(box.transform.rotation, vaultDisc.rotation), .5, at, "°");
            Measure("P14 swinging, the vault door's shove covers the leaf (0.02 m)", ShoveShort(BoxIn(vaultDisc, box)), .02, at);
        }

        // The frozen time within ClearWindow that keeps every span's line clearest, with the round door shut (its span rides the
        // disc: R725's convention, the shut disc skipped and the sill found under it) and every board tile shut (the route
        // crosses file e's tiles). SectionValidator's floor probes take a solid that is no span's own part for a wall there
        // (Course01Validator.Walkable); R928 (v6): no hammer head over its span's line low enough to be one (HammerClear), every
        // roof drawer's face short of the walk's middle line (each span's own place, from which the validator measures both
        // ways), no roll within its round of the rolls' span's line. R929: and the climb face's bottom row in - its span probes
        // those fronts from the stand line, which a front punched out stands behind (the probe would start inside it and meet
        // the drawer's NoClimb body). `margin` is the clearance left, metres, and `limit` what leaves it.
        static bool BottomRowAway(double t)
        {
            for (int f = 0; f < R.ClimbFiles; f++)
                if (R.ClimbCellOut(f, 0, t) > 0) return true;
            return false;
        }

        static double SpanClearTime(out double margin, out string limit)
        {
            double best = T0, most = double.NegativeInfinity;
            limit = "nothing";
            double line = (R.RampRollHoleZ + R.RampRollDrainZ) / 2;
            var hammerLines = new double[R.HammerAxleZ.Length];
            for (int i = 0; i < hammerLines.Length; i++)
            {
                var span = spans.FirstOrDefault(s => s != null && s.name == "RV span hammer " + (i + 1));
                hammerLines[i] = span != null ? L(span.transform.position).z : R.HammerAxleZ[i] - R.HammerAlong / 2;
            }
            int from = 0;
            for (double u = 0; u < ClearWindow; u += .01)
            {
                double t = T0 + u;
                if (R.DoorOpen(t) > 0 || R.BoardStroke(R.BoardPatternTime(t)) > 0 || BottomRowAway(t)) continue;
                double m = double.PositiveInfinity;
                string w = "nothing";
                for (int i = 0; i < hammerLines.Length; i++)
                {
                    double x = HammerClear(i, t, hammerLines[i]);
                    if (x < m) { m = x; w = N.Hammer(i); }
                }
                for (int i = 0; i < R.DrawerZ.Length; i++)
                {
                    double x = R.DrawerSide[i] * (R.DrawerFaceX(i, t) - R.RoofWalkX);
                    if (x < m) { m = x; w = N.RoofDrawer(i); }
                }
                double duration = RollDuration;
                while (from < rolls.Count && rolls[from].Time < t - duration - 1) from++;
                for (int j = from; j < rolls.Count && rolls[j].Time <= t + rollEmerge; j++)
                {
                    var e = rolls[j];
                    double age = t - e.Time;
                    if (age < -rollEmerge || age > duration) continue;
                    double x = Math.Abs(R.RampRollHoleZ - Math.Max(0, age) * R.RollSpeed - line) - (e.Statue ? R.RollBigDiameter : R.RollSmallDiameter) / 2;
                    if (x < m) { m = x; w = N.RampRolls + "' roll " + e.Serial; }
                }
                if (m > most) { most = m; best = t; limit = w; }
            }
            margin = most;
            return best;
        }

        // How far hammer i's head - its box as the Rules swing it, as world bounds (Walkable reads a collider's bounds) - stays
        // off its span's line `z` along the way while any of it is low enough for SectionValidator's floor probe to take it for
        // a wall there (its bottom under the probe's floor + 1.5 m); a head higher than that clears the line by its height over
        // that.
        static double HammerClear(int i, double t, double z)
        {
            double a = R.HammerAngle(i, t) * Math.PI / 180, r = (R.HammerInner + R.HammerOuter) / 2, c = Math.Cos(a), s = Math.Sin(a);
            double tall = (R.HammerOuter - R.HammerInner) / 2, along = R.HammerAlong / 2;
            double cy = R.Gallery + R.HammerAxleAbove - r * c, cz = R.HammerAxleZ[i] - r * s;
            double hy = tall * Math.Abs(c) + along * Math.Abs(s), hz = along * Math.Abs(c) + tall * Math.Abs(s);
            double low = cy - hy, clear = Math.Max(z - (cz + hz), (cz - hz) - z), wall = R.Gallery + 1.5;
            return low >= wall ? Math.Max(clear, low - wall) : clear;
        }

        // P10: SectionValidator with every part awake. ObstacleSpan's probe height, across and face directions are world ones
        // and the builder wrote the section's (true only where the section stands at y 0 without a turn, as in Edit), so for
        // this run each span is given the world's for where the vault stands and is handed its own back after.
        sealed class KeptSpan
        {
            public ObstacleSpan Span;
            public Vector3 Across, Face;
            public float ProbeY;
        }

        static void SectionsInPlay(double t)
        {
            var kept = new List<KeptSpan>();
            Check(R.DoorOpen(t) <= 0 && R.BoardStroke(R.BoardPatternTime(t)) <= 0 && !BottomRowAway(t),
                  "P10 the clear time " + Clock(t) + " has the round door open, a tile away or a drawer of the climb face's bottom row out");
            try
            {
                foreach (var span in spans)
                {
                    if (span == null) continue;
                    var at = L(span.transform.position);
                    kept.Add(new KeptSpan { Span = span, Across = span.Across, Face = span.FaceDirection, ProbeY = span.ProbeY });
                    span.Configure(frame.TransformDirection(span.Across), span.ReachMin, span.ReachMax, span.Kind, W(new Vector3(at.x, span.ProbeY, at.z)).y,
                                   frame.TransformDirection(span.FaceDirection), span.Group);
                }
                var notes = new List<string>();
                var found = SectionValidator.Run(section, notes);
                foreach (var n in notes) Log("SectionValidator (Play): " + n);
                foreach (var e in found) Check(false, "P10 SectionValidator in Play: " + e);
                Log("P10 SectionValidator in Play at " + Clock(t) + " (every span's line clear by " + F(spanMargin) + " m, the least by " + spanLimit +
                    "; the round door shut, every tile shut): " + found.Count + " error(s)");
            }
            finally
            {
                foreach (var k in kept) k.Span.Configure(k.Across, k.Span.ReachMin, k.Span.ReachMax, k.Span.Kind, k.ProbeY, k.Face, k.Span.Group);
            }
        }

        // ------------------------------------------------------------------ after the probes

        static void Evaluate()
        {
            for (int i = 0; i < hammers.Length; i++)
            {
                if (!headRead[i, 0] || !headRead[i, 1]) continue;
                float v = (headZ[i, 1] - headZ[i, 0]) / (float)(2 * Nudge);
                Check(v < 0f, "P3 hammer " + (i + 1) + "'s head moves " + F(v) + " m/s along z at the bottom (-z wanted)");
                Log("P3 hammer " + (i + 1) + " at the bottom moves " + F(v) + " m/s along z");
            }
            // P14 (R1003): swinging, the leaf - read either side of a swing's middle - turns about the hinge's axis (its root
            // stays put) as fast as DoorAngle has it, both ways.
            for (int r = 0; r < 2; r++)
            {
                int a = 2 * r, b = a + 1;
                if (!discRead[a] || !discRead[b]) continue;
                float dt = (float)(discAt[b] - discAt[a]);
                float yawA = Vector3.SignedAngle(Vector3.forward, discRot[a] * Vector3.forward, Vector3.up);
                float yawB = Vector3.SignedAngle(Vector3.forward, discRot[b] * Vector3.forward, Vector3.up);
                float turned = Mathf.DeltaAngle(yawA, yawB) / dt, want = (float)((R.DoorAngle(discAt[b]) - R.DoorAngle(discAt[a])) / dt);
                float slip = (discPos[b] - discPos[a]).magnitude / dt;
                string way = r == 0 ? "swinging open" : "swinging shut", when = way + " at " + Clock((discAt[a] + discAt[b]) / 2);
                Measure("P14 the vault door's leaf turns about the hinge's axis: its root stays put (0.05 m/s)", slip, .05, when, " m/s");
                Measure("P14 the vault door's leaf turns as fast as DoorAngle has it (2°/s)", Mathf.Abs(turned - want), 2, when, "°/s");
                Log("P14 " + way + ": the leaf turns " + F(turned) + "°/s (DoorAngle " + F(want) + "°/s), its free edge " +
                    F(Mathf.Abs(turned) * Mathf.Deg2Rad * (float)R.DoorSweep) + " m/s");
            }
            Log("P8 cue states seen: " + string.Join(", ", cueStates.OrderBy(k => k.Key).Select(k => k.Key + " " + k.Value)));
            Log("P1 face drawers seen out in the samples: " + facesSeenOut.Count + " of " + FaceCells + " cells");
        }

        // ------------------------------------------------------------------ P7, P11, P14, P16 probe bodies

        // A stand-in character for the trials (P7, P11, P14, P16): one upright capsule that the vault's hits find as a character
        // (an ICharacterDriver with an IHitReceiver, its "hips" the capsule's own body) and that takes them as a Pawn Rush pawn
        // does - a push is a change of speed, a drop lets go of the wall - falling with the Pawn Rush gravity (RiseGravity
        // rising, FallGravity falling). Holding: kinematic on the climb face, as RagdollPawn.ApplyClimbPose makes a climber (which
        // is why VaultDrawerPunch, not a YardImpact, punches it). Walk: R927, a flat speed (world) it keeps across the floor
        // while set. Not a ragdoll: it never steps up, stands up or grips.
        sealed class Probe : MonoBehaviour, ICharacterDriver, IHitReceiver
        {
            public Rigidbody Body;
            public bool Holding;
            public Vector3 Walk;
            public int Hits;
            public Vector3 FirstPush;
            public float FirstDown = -1f;
            public bool FirstDrop;
            public double FirstAt = double.NaN;
            public Collider Landed;
            public Vector3 LandedAt;
            public float LandedSpeed, LandedTime = -1f;

            public Transform FollowTarget => transform;

            public void SetCommand(in CharacterCommand command) { }

            public void Teleport(Vector3 position, Quaternion rotation)
            {
                var shape = GetComponent<CapsuleCollider>();
                transform.SetPositionAndRotation(position + Vector3.up * (shape != null ? shape.height * .5f : 0f), rotation);
                if (Body != null && !Body.isKinematic) Body.linearVelocity = Vector3.zero;
            }

            public void ApplyHit(Vector3 push, float knockdownSeconds, float staminaDamage, bool dropFromWallOrRide)
            {
                Hits++;
                if (Hits == 1)
                {
                    FirstPush = push;
                    FirstDown = knockdownSeconds;
                    FirstDrop = dropFromWallOrRide;
                    FirstAt = ObstacleClock.Now;
                }
                if (Holding && dropFromWallOrRide)
                {
                    Holding = false;
                    Body.isKinematic = false;
                }
                if (!Body.isKinematic) Body.linearVelocity += push;
            }

            void FixedUpdate()
            {
                if (Body == null || Body.isKinematic) return;
                double scale = Body.linearVelocity.y > 0f ? R.RiseGravity / R.Gravity : R.FallGravity / R.Gravity;
                Body.AddForce(Physics.gravity * (float)(scale - 1), ForceMode.Acceleration);
                if (Walk.sqrMagnitude > 0f) Body.linearVelocity = new Vector3(Walk.x, Body.linearVelocity.y, Walk.z);
            }

            // Only noted here (HANDOFF absolute rule 14): the first floor it comes down on, where, and how fast.
            void OnCollisionEnter(Collision c)
            {
                if (Landed != null || Body == null || Body.isKinematic || c.collider == null) return;
                for (int i = 0; i < c.contactCount; i++)
                {
                    var contact = c.GetContact(i);
                    if (Vector3.Dot(contact.normal, Vector3.up) < .5f) continue;
                    Landed = c.collider;
                    LandedAt = contact.point;
                    LandedSpeed = Mathf.Abs(c.relativeVelocity.y);
                    LandedTime = Time.time;
                    return;
                }
            }
        }

        // A trial after the probes: the clock set running from `From` (or held there), the bodies put in two physics steps
        // later (the movers have jumped to the new time by then: Obstacle takes a clock jump as a cut), followed every frame for
        // `Seconds` at most (or until `Done`), then judged and taken out.
        sealed class Trial
        {
            public string Name;
            public double From;
            public bool Hold;
            public float Seconds;
            public Action Begin, Follow, Judge;
            public Func<bool> Done;
        }

        static readonly List<Trial> trials = new List<Trial>();
        static int trialIndex, trialStage;
        static double trialFixed, trialPlacedAt;

        // A hit given to a probe in the trials (YardKit.HitGiven): to whom, by whom, the push (lift aside) and the knockdown.
        sealed class TrialHit
        {
            public ICharacterDriver Driver;
            public Component Source;
            public Vector3 Push;
            public float Down;
        }

        static readonly List<TrialHit> trialHits = new List<TrialHit>();
        // R927 (v5): every kill volume a probe fell into in the trials (KillVolume.Entered), by whom.
        static readonly List<KeyValuePair<ICharacterDriver, string>> trialFalls = new List<KeyValuePair<ICharacterDriver, string>>();

        static void OnTrialHit(ICharacterDriver driver, Component source, Vector3 push, float knockdown) =>
            trialHits.Add(new TrialHit { Driver = driver, Source = source, Push = push, Down = knockdown });

        static void OnTrialFall(ICharacterDriver driver, KillVolume volume) =>
            trialFalls.Add(new KeyValuePair<ICharacterDriver, string>(driver, volume != null ? volume.name : "?"));

        static List<TrialHit> HitsOn(Probe probe) => trialHits.Where(h => ReferenceEquals(h.Driver, probe)).ToList();

        static void PlanTrials()
        {
            trials.Clear();
            // R928 (v6): the wind (each jet blowing and idle), the climb face's punches (R929: three rows of every file), the
            // great scales held, the round door's closing shove, the board's tiles; R958 the guards.
            for (int i = 0; i < R.WindPhase.Length; i++)
            {
                trials.Add(WindTrial(i, true));
                trials.Add(WindTrial(i, false));
            }
            foreach (int row in ClimbTrialRows)
                for (int f = 0; f < R.ClimbFiles; f++) trials.Add(ClimbTrial(f, row));
            for (int h = 0; h < ScaleHolds.Length; h++) trials.Add(ScaleTrial(h));
            trials.Add(VaultDoorTrial());
            trials.Add(BoardTrial(false));
            trials.Add(BoardTrial(true));
            // R958: the guards watching nobody, their round on probes moved into their bands, and who they watch.
            trials.Add(GuardSweepTrial());
            trials.Add(GuardRoundTrial());
            trials.Add(GuardWatchTrial());
            trialIndex = 0;
            trialStage = 0;
            YardKit.HitGiven -= OnTrialHit;
            YardKit.HitGiven += OnTrialHit;
            KillVolume.Entered -= OnTrialFall;
            KillVolume.Entered += OnTrialFall;
            if (vaultGuards != null)
            {
                vaultGuards.Struck -= OnGuardStruck;
                vaultGuards.Struck += OnGuardStruck;
            }
            Log("Planned " + trials.Count + " trials with probe bodies: " + string.Join(", ", trials.Select(t => t.Name)));
        }

        static bool Trials()
        {
            if (trialIndex >= trials.Count)
            {
                ObstacleClock.Use(null);
                YardKit.HitGiven -= OnTrialHit;
                KillVolume.Entered -= OnTrialFall;
                if (vaultGuards != null) vaultGuards.Struck -= OnGuardStruck;
                return false;
            }
            var trial = trials[trialIndex];
            switch (trialStage)
            {
                case 0:
                    double from = trial.From;
                    if (trial.Hold) ObstacleClock.Use(() => from);
                    else
                    {
                        double anchor = Time.timeAsDouble;
                        ObstacleClock.Use(() => from + (Time.timeAsDouble - anchor));
                    }
                    trialFixed = Time.fixedTimeAsDouble;
                    trialStage = 1;
                    return true;
                case 1:
                    if (Time.fixedTimeAsDouble < trialFixed + 2 * Time.fixedDeltaTime - 1e-6) return true;
                    Physics.SyncTransforms();
                    trial.Begin();
                    Physics.SyncTransforms();
                    trialPlacedAt = Time.timeAsDouble;
                    trialStage = 2;
                    return true;
                default:
                    trial.Follow?.Invoke();
                    if (Time.timeAsDouble - trialPlacedAt < trial.Seconds && !(trial.Done != null && trial.Done())) return true;
                    trial.Judge();
                    trialIndex++;
                    trialStage = 0;
                    return true;
            }
        }

        // R725's pinch rule for the probes (P14): held more than SqueezeDepth inside a solid that does not let it through for
        // SqueezeSeconds, or still in it at the end once that has lasted EndGrace (a let-through ending leaves a probe a frame
        // inside the part, pushed out over the next steps), is pinned.
        const float SqueezeDepth = .05f, SqueezeSeconds = .2f, EndGrace = .1f;

        // A capsule BodyHalf round and `tall` tall, upright in the section frame at a section point: a loose body, or a probe
        // character (`character`). R928: `frictionless` gives it no grip on the floor (P7's: the wind's drift joins a pawn's own
        // frame, so its footing does not hold it against the wind).
        static PhysicsMaterial slippery;

        static Rigidbody Capsule(string name, Vector3 centre, float tall, bool character, bool holding = false, bool frictionless = false)
        {
            var go = new GameObject(name);
            go.transform.SetPositionAndRotation(W(centre), frame.rotation);
            var shape = go.AddComponent<CapsuleCollider>();
            shape.radius = (float)R.BodyHalf;
            shape.height = tall;
            shape.direction = 1;
            if (frictionless)
            {
                if (slippery == null)
                    slippery = new PhysicsMaterial("RV validator probe (frictionless)")
                    {
                        dynamicFriction = 0f, staticFriction = 0f, frictionCombine = PhysicsMaterialCombine.Minimum, bounciness = 0f, bounceCombine = PhysicsMaterialCombine.Minimum,
                    };
                shape.sharedMaterial = slippery;
            }
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 60f;
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            rb.collisionDetectionMode = holding ? CollisionDetectionMode.ContinuousSpeculative : CollisionDetectionMode.ContinuousDynamic;
            rb.isKinematic = holding;
            if (character)
            {
                var probe = go.AddComponent<Probe>();
                probe.Body = rb;
                probe.Holding = holding;
            }
            return rb;
        }

        // What is under a body's middle (its own collider aside): the first collider straight down within 3 m, or null.
        static Collider Under(Rigidbody body)
        {
            var hits = Physics.RaycastAll(body.position, -frame.up, 3f, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
                if (h.rigidbody != body) return h.collider;
            return null;
        }

        static void Remove(IEnumerable<Rigidbody> bodies)
        {
            foreach (var b in bodies)
                if (b != null) Object.Destroy(b.gameObject);
        }

        // How far a body's collider is inside another collider (0 if not, or either is missing).
        static float Into(Collider part, Collider body)
        {
            if (part == null || body == null || !part.bounds.Intersects(body.bounds)) return 0f;
            Transform a = part.transform, b = body.transform;
            return Physics.ComputePenetration(part, a.position, a.rotation, body, b.position, b.rotation, out _, out float depth) ? depth : 0f;
        }

        // As Into, but 0 while the pair ignores each other (a YardImpact letting the body through that collider holds nobody).
        static float Holds(Collider part, Collider body) =>
            part != null && body != null && Physics.GetIgnoreCollision(part, body) ? 0f : Into(part, body);

        // R929 P11: the probe climber's body (ClimbBodyTall, as the Rules model a climber) hugging file f's face over row r - on
        // the bottom, middle and top rows (ClimbTrialRows) of every file: centred on the row's middle, or with its bottom
        // ClimbFootClear over the face's foot where that is higher (the bottom row), so it reaches into the rows beside r by
        // the part of its height the cell lacks.
        static readonly int[] ClimbTrialRows = { 0, R.ClimbRows / 2, R.ClimbRows - 1 };
        const float ClimbLead = .6f, ClimbFall = 2f, ClimbFootClear = .05f, ClimbQuiet = .5f;

        static double ClimberMiddle(int r) => Math.Max((R.ClimbCellY0(r) + R.ClimbCellY1(r)) / 2, R.FaceFoot + ClimbFootClear + R.ClimbBodyTall / 2);

        // The other rows of its file that a climber over row r reaches into.
        static List<int> ClimberRows(int r)
        {
            double lo = ClimberMiddle(r) - R.ClimbBodyTall / 2, hi = lo + R.ClimbBodyTall;
            var rows = new List<int>();
            for (int q = 0; q < R.ClimbRows; q++)
                if (q != r && R.ClimbCellY0(q) < hi && R.ClimbCellY1(q) > lo) rows.Add(q);
            return rows;
        }

        // The first punch of cell (f, r) from T0 on at which no other drawer the climber over it reaches is away (out or moving)
        // from ClimbLead before it to ClimbQuiet after its out stroke: the punch it meets can only be its own cell's, and nothing
        // else of the face moves through it as it is let go.
        static double ClimbTrialPunch(int f, int r)
        {
            var others = ClimberRows(r);
            double p = NextPunch(f, r, T0);
            for (int n = 0; n < 200; n++)
            {
                bool quiet = true;
                for (double u = p - ClimbLead - .1; u <= p + R.ClimbOut + ClimbQuiet && quiet; u += .02)
                    foreach (int q in others)
                        if (R.ClimbCellAway(f, q, u)) { quiet = false; break; }
                if (quiet) return p;
                p = NextPunch(f, r, p + R.ClimbOut + .05);
            }
            Check(false, "P11 no punch of cell " + N.Cell(f, r) + " without a neighbouring drawer away in 200 of its slots");
            return p;
        }

        // P11: a probe climber put on cell (f, r)'s front (held there, kinematic, its front 2 cm off the face) ClimbLead before
        // the cell's drawer punches: the punch must come from that cell's own VaultDrawerPunch while its drawer punches out
        // (ClimbCellPunching), once, with ClimbPunchPush toward -z and ClimbPunchLift up, no knockdown and a let-go; then it must
        // come down on the climb landing, never into the pit, landing (as RagdollPawn judges it) as the Rules' LandingImpact of
        // its drop has it - on its feet off the low rows, off the top rows perhaps a knockdown's fall (the Rules' "falls").
        static Trial ClimbTrial(int f, int r)
        {
            Rigidbody body = null;
            Probe probe = null;
            int before = 0;
            float tall = (float)R.ClimbBodyTall, low = float.MaxValue;
            double middle = ClimberMiddle(r), bottom = middle - R.ClimbBodyTall / 2, punch = ClimbTrialPunch(f, r);
            string cell = N.Cell(f, r);
            return new Trial
            {
                Name = "climber on cell " + cell, From = punch - ClimbLead, Seconds = ClimbLead + (float)R.ClimbOut + ClimbFall,
                Begin = () =>
                {
                    var centre = P(R.ClimbFileX(f), middle, R.ClimbFaceFrontZ - R.BodyHalf - .02);
                    body = Capsule("P11 climber " + cell, centre, tall, true, true);
                    probe = body.GetComponent<Probe>();
                    before = punches[f, r] != null ? punches[f, r].Punched : 0;
                    low = float.MaxValue;
                },
                Follow = () =>
                {
                    if (body != null) low = Mathf.Min(low, L(body.position).y - tall * .5f);
                },
                Done = () => probe != null && probe.Landed != null && Time.time - probe.LandedTime > .3f,
                Judge = () =>
                {
                    string who = "cell " + cell + " (the climber's bottom at y " + F(bottom) + ")";
                    if (probe == null) { Check(false, "P11 no climber for " + who); return; }
                    var own = punches[f, r];
                    var sources = HitsOn(probe).Select(h => h.Source).ToList();
                    Expect("P11 a probe climber on the face is punched off", probe.Hits > 0, who + ": never hit");
                    if (probe.Hits > 0)
                    {
                        Expect("P11 the punch is its own cell's drawer's, while it punches out (ClimbCellPunching)",
                               own != null && sources.Count > 0 && sources.All(x => x == own) && R.ClimbCellPunching(f, r, probe.FirstAt),
                               who + ": by " + string.Join(", ", sources.Select(x => x != null ? Name(x.transform) : "nothing")) + " at " + Clock(probe.FirstAt));
                        var want = new Vector3(0f, (float)R.ClimbPunchLift, -(float)R.ClimbPunchPush);
                        Measure("P11 the punch ClimbPunchPush toward -z and ClimbPunchLift up (0.02 m/s)", (LDir(probe.FirstPush) - want).magnitude, .02, who + ": " + V(LDir(probe.FirstPush)), " m/s");
                        Expect("P11 the punch is a let-go, no knockdown", probe.FirstDown == 0f && probe.FirstDrop, who + ": knockdown " + F(probe.FirstDown) + " s, drop " + probe.FirstDrop);
                        Expect("P11 once a punch", probe.Hits == 1 && own != null && own.Punched - before == 1,
                               who + ": " + probe.Hits + " hit(s), the punch counted " + (own != null ? own.Punched - before : 0));
                        var on = probe.Landed != null ? L(probe.LandedAt) : Vector3.zero;
                        bool landing = probe.Landed != null && probe.Landed.name == N.Landing && on.x >= R.LandingX0 && on.x <= R.LandingX1 && on.z >= R.LandingZ0 && on.z <= R.LandingZ1;
                        Expect("P11 a punched climber lands on the climb landing", landing, who + ": " + (probe.Landed != null ? Name(probe.Landed.transform) + " at " + V(on) : "nothing in " + F(ClimbFall) + " s"));
                        if (probe.Landed != null)
                        {
                            // Its drop: from its bottom, plus the punch's lift, onto the landing.
                            double drop = bottom - R.Gallery + R.ClimbPunchLift * R.ClimbPunchLift / (2 * R.RiseGravity), rules = R.LandingImpact(drop);
                            double got = probe.LandedSpeed / Math.Sqrt(R.FallGravity / R.Gravity);
                            Measure("P11 a punched climber lands as the Rules' LandingImpact of its drop has it (as RagdollPawn judges a landing, 0.6 m/s)", Math.Abs(got - rules), .6,
                                    who + ": " + F(got) + " m/s from " + F(drop) + " m, the Rules " + F(rules) + " m/s", " m/s");
                            if (Math.Abs(rules - R.LandingKnockdown) > .6)
                                Expect("P11 a punched climber on its feet where its drop's LandingImpact is under LandingKnockdown, knocked down where it is over",
                                       (got < R.LandingKnockdown) == (rules < R.LandingKnockdown), who + ": " + F(got) + " m/s, the Rules " + F(rules) + " m/s (knockdown at " + F(R.LandingKnockdown) + ")");
                        }
                        Expect("P11 a punched climber never falls into the pit", low >= (float)R.Gallery - .3f, who + ": down to y " + F(low));
                    }
                    Log("P11 " + who + ": " + probe.Hits + " hit(s)" + (probe.Hits > 0 ? " at " + Clock(probe.FirstAt) + ", push " + V(LDir(probe.FirstPush)) : "") +
                        ", lands on " + (probe.Landed != null ? Name(probe.Landed.transform) + " at " + V(L(probe.LandedAt)) + " at " + F(probe.LandedSpeed) + " m/s" : "nothing"));
                    Remove(new[] { body });
                    trialHits.Clear();
                },
            };
        }

        // ------------------------------------------------------------------ the probes followed (v5)

        // R927 (v5): what a trial follows of a probe every frame - where it started, how long it has been held more than
        // SqueezeDepth inside a solid that does not let it through (and the deepest), its fastest flat speed, how high and how
        // low its bottom went (section y).
        sealed class Watched
        {
            public Rigidbody Body;
            public Probe Probe;
            public Vector3 Start;
            public float Squeezed, Longest, Deepest, Fastest, Highest = float.MinValue, Lowest = float.MaxValue, StartBottom;
        }

        static Watched Watch(Rigidbody body)
        {
            var shape = body.GetComponent<CapsuleCollider>();
            var start = L(body.position);
            return new Watched { Body = body, Probe = body.GetComponent<Probe>(), Start = start, StartBottom = start.y - shape.height * .5f };
        }

        // How far a probe is inside any of `solids` (0 while one lets it through: YardImpact's ignored pairs).
        static float Depth(Watched w, IEnumerable<Collider> solids)
        {
            var shape = w.Body != null ? w.Body.GetComponent<CapsuleCollider>() : null;
            float depth = 0f;
            if (shape != null)
                foreach (var c in solids) depth = Mathf.Max(depth, Holds(shape, c));
            return depth;
        }

        static void Follow(Watched w, float dt, IEnumerable<Collider> solids)
        {
            if (w == null || w.Body == null) return;
            float depth = Depth(w, solids), bottom = L(w.Body.position).y - w.Body.GetComponent<CapsuleCollider>().height * .5f;
            w.Deepest = Mathf.Max(w.Deepest, depth);
            w.Squeezed = depth > SqueezeDepth ? w.Squeezed + dt : 0f;
            w.Longest = Mathf.Max(w.Longest, w.Squeezed);
            w.Fastest = Mathf.Max(w.Fastest, Flat(LDir(w.Body.linearVelocity)).magnitude);
            w.Highest = Mathf.Max(w.Highest, bottom);
            w.Lowest = Mathf.Min(w.Lowest, bottom);
        }

        static string Story(Watched w) =>
            "squeezed " + F(w.Longest) + " s at most (deepest " + F(w.Deepest) + " m), fastest " + F(w.Fastest) + " m/s flat, up " + F(w.Highest - w.StartBottom) + " m, down to y " +
            F(w.Lowest) + (w.Body != null ? ", ends at " + V(L(w.Body.position)) : "");

        // ------------------------------------------------------------------ P7, P12 probe bodies (v6)

        // R928 P7 (spec v6 4, 7): probe characters standing in jet i's cell - on the walk's middle line and a metre either side of
        // it - with no grip (frictionless capsules: VaultWindJet pushes a body that cannot be carried up to the drift itself, its
        // way for anything not a pawn; a pawn's footing would not hold it either, the drift joining its own frame). Blowing (put
        // in WindLead before the blow, followed through it and their fall): each is carried toward the cell's open edge, never
        // toward the wall, never lifted, off the edge into the pit's kill volume, and the jet counts every one (Carried).
        // Idle (put in as the calm starts, followed until WindIdleEnd before the blow): none moves more than WindStill, none
        // falls, the jet carries nobody.
        const float WindLead = .3f, WindFall = 3f, WindStill = .05f, WindIdleEnd = .3f;

        static Trial WindTrial(int i, bool blowing)
        {
            var bodies = new List<Watched>();
            var out1 = new Dictionary<Watched, float>();
            var back = new Dictionary<Watched, float>();
            int carriedBefore = 0, way = R.WindDirection(i);
            float tall = (float)R.HammerBodyTop, last = 0f;
            double z = (R.WindZ0(i) + R.WindZ1(i)) / 2, calm = R.WindIdleSeconds + R.WindWarnSeconds;
            double from = blowing ? Next(R.Wrap(calm - R.WindPhase[i], R.WindCycle), R.WindCycle) - WindLead : Next(R.Wrap(-R.WindPhase[i], R.WindCycle), R.WindCycle) + .05;
            return new Trial
            {
                Name = N.WindJet(i) + (blowing ? " blowing" : " idle"), From = from,
                Seconds = blowing ? WindLead + (float)R.WindBlowSeconds + WindFall : (float)calm - .05f - WindIdleEnd,
                Begin = () =>
                {
                    carriedBefore = windJets[i] != null ? windJets[i].Carried : 0;
                    foreach (double dx in new[] { -way, 0, way })
                    {
                        var w = Watch(Capsule("P7 probe " + (bodies.Count + 1) + " in " + N.WindJet(i), P(R.RoofWalkX + dx, R.Roof + tall * .5f + .01f, z), tall, true, false, true));
                        bodies.Add(w);
                        out1[w] = float.MinValue;
                        back[w] = 0f;
                    }
                    last = Time.time;
                },
                Follow = () =>
                {
                    float dt = Time.time - last;
                    last = Time.time;
                    foreach (var w in bodies)
                    {
                        Follow(w, dt, Enumerable.Empty<Collider>());
                        if (w.Body == null) continue;
                        float x = L(w.Body.position).x;
                        out1[w] = Mathf.Max(out1[w], way * (x - (float)R.RoofWalkX));
                        back[w] = Mathf.Min(back[w], way * (x - w.Start.x));
                    }
                },
                Done = () => blowing && bodies.All(w => w.Probe == null || trialFalls.Any(f => ReferenceEquals(f.Key, w.Probe))),
                Judge = () =>
                {
                    var jet = windJets[i];
                    foreach (var w in bodies)
                    {
                        if (w.Body == null || w.Probe == null) continue;
                        string who = w.Body.name + (blowing ? " as it blows" : " while it idles");
                        var fell = trialFalls.Where(f => ReferenceEquals(f.Key, w.Probe)).Select(f => f.Value).FirstOrDefault();
                        if (blowing)
                        {
                            Expect("P7 a probe in a blowing cell is carried off its open edge into the pit's kill volume", fell == "RV kill volume (pit)" && out1[w] > R.RoofWalkHalf + R.BodyHalf,
                                   who + ": " + (fell ?? "no kill volume") + ", out to " + F(out1[w]) + " m from the middle line toward the open edge; " + Story(w));
                            Expect("P7 the wind never carries a probe toward its wall, nor lifts it", back[w] >= -.1f && w.Highest - w.StartBottom <= .1f,
                                   who + ": " + F(back[w]) + " m toward the wall at most; " + Story(w));
                        }
                        else
                        {
                            float moved = Flat(L(w.Body.position) - w.Start).magnitude;
                            Expect("P7 a probe in an idle cell stays where it stands", fell == null && moved <= WindStill && w.Lowest >= w.StartBottom - .05f,
                                   who + ": moved " + F(moved) + " m" + (fell != null ? ", fell into " + fell : "") + "; " + Story(w));
                        }
                        Log("P7 " + who + ": out to " + F(out1[w]) + " m toward the open edge, " + (fell != null ? "into " + fell : "no fall") + ", " + Story(w));
                    }
                    int carried = jet != null ? jet.Carried - carriedBefore : -1;
                    if (blowing) Expect("P7 a blowing jet counts every probe it carries (VaultWindJet.Carried)", carried == bodies.Count, N.WindJet(i) + ": " + carried + " of " + bodies.Count);
                    else Expect("P7 an idle jet carries nobody", carried == 0, N.WindJet(i) + ": " + carried);
                    Remove(bodies.Select(w => w.Body));
                    trialHits.Clear();
                    trialFalls.Clear();
                },
            };
        }

        // R928 P12 (spec v6 5, 7): the great scales held with test riders (VaultScales.Hold: south-west, south-east, north-west,
        // north-east), the clock held at the trial's time (the sway's targets fixed), for ScaleHoldSeconds: their roll and pitch
        // where RoyalVaultRules.ScaleStep takes them from where they stood, step for step at the physics' rate (VaultScales'
        // own arithmetic); settled on their targets (ScaleRollTarget, ScalePitchTarget); the held riders counted;
        // every pan at ScalePanTop of the state and within ScaleRiseMax of level all the while. A lone rider, a crowd on the
        // east pans (the roll at its stop) and one on the north-west pan (both at their stops: the diagonal pans ScaleRiseMax
        // off level).
        static readonly int[][] ScaleHolds = { new[] { 1, 0, 0, 0 }, new[] { 0, 3, 0, 3 }, new[] { 0, 0, 4, 0 } };
        const float ScaleHoldSeconds = 4f;
        const double ScaleTrialsAt = 400;   // after T0: clear of the samples and the probes

        static Trial ScaleTrial(int h)
        {
            var held = ScaleHolds[h];
            float roll0 = 0f, rollSpeed0 = 0f, pitch0 = 0f, pitchSpeed0 = 0f, widest = 0f;
            double fixed0 = 0, from = T0 + ScaleTrialsAt + h * 10;
            string riders = "(" + string.Join(", ", held) + ")";
            return new Trial
            {
                Name = "the scales held with riders " + riders, From = from, Hold = true, Seconds = ScaleHoldSeconds,
                Begin = () =>
                {
                    if (scales == null) return;
                    roll0 = scales.Roll;
                    rollSpeed0 = scales.RollSpeed;
                    pitch0 = scales.Pitch;
                    pitchSpeed0 = scales.PitchSpeed;
                    fixed0 = Time.fixedTimeAsDouble;
                    scales.Hold(held[VaultScales.SouthWest], held[VaultScales.SouthEast], held[VaultScales.NorthWest], held[VaultScales.NorthEast]);
                },
                Follow = () =>
                {
                    foreach (var pan in scalePans)
                    {
                        var body = pan != null ? pan.GetComponent<Rigidbody>() : null;
                        if (body != null) widest = Mathf.Max(widest, Mathf.Abs(L(body.position).y - (float)R.Terrace));
                    }
                },
                Judge = () =>
                {
                    if (scales == null) { Check(false, "P12 no scales to hold"); return; }
                    string who = "the scales held with riders " + riders;
                    float dt = Time.fixedDeltaTime;
                    int steps = (int)Math.Round((Time.fixedTimeAsDouble - fixed0) / dt);
                    int west = held[VaultScales.SouthWest] + held[VaultScales.NorthWest], east = held[VaultScales.SouthEast] + held[VaultScales.NorthEast];
                    int south = held[VaultScales.SouthWest] + held[VaultScales.SouthEast], north = held[VaultScales.NorthWest] + held[VaultScales.NorthEast];
                    float rollTarget = R.ScaleRollTarget(east, west, from), pitchTarget = R.ScalePitchTarget(north, south, from);
                    float roll = roll0, rollSpeed = rollSpeed0, pitch = pitch0, pitchSpeed = pitchSpeed0;
                    for (int s = 0; s < steps; s++)
                    {
                        R.ScaleStep(ref roll, ref rollSpeed, rollTarget, dt);
                        R.ScaleStep(ref pitch, ref pitchSpeed, pitchTarget, dt);
                    }
                    string state = who + ": roll " + F(scales.Roll) + ", pitch " + F(scales.Pitch) + " after " + steps + " steps (ScaleStep: " + F(roll) + ", " + F(pitch) + "; the targets " +
                                   F(rollTarget) + ", " + F(pitchTarget) + ")";
                    Measure("P12 the held scales' state where ScaleStep takes it, step for step (0.005)", Math.Max(Math.Abs(scales.Roll - roll), Math.Abs(scales.Pitch - pitch)), .005, state, "");
                    Measure("P12 the held scales settled on their targets (0.03)", Math.Max(Math.Abs(scales.Roll - rollTarget), Math.Abs(scales.Pitch - pitchTarget)), .03, state, "");
                    foreach (int row in Rows)
                        foreach (int column in Columns)
                        {
                            int i = VaultScales.Index(column, row);
                            Expect("P12 the scales count the held riders", scales.Riders(column, row) == held[i], who + ": " + N.ScalePan(column, row) + " counts " + scales.Riders(column, row));
                            var pan = scalePans[i];
                            var body = pan != null ? pan.GetComponent<Rigidbody>() : null;
                            if (body == null) continue;
                            float y = L(body.position).y;
                            Measure("P12 every held pan at ScalePanTop of the state (0.02 m)", Math.Abs(y - R.ScalePanTop(column, row, scales.Roll, scales.Pitch)), .02,
                                    who + ": " + N.ScalePan(column, row) + " at y " + F(y));
                        }
                    Measure("P12 every held pan within ScaleRiseMax of level all the while", widest, R.ScaleRiseMax + .01, who);
                    Log("P12 " + state + ", the pans at most " + F(widest) + " m off level");
                    scales.Release();
                },
            };
        }

        // P14 (R1003): probe characters standing in the vault door's closing sweep as the leaf starts to close (DoorTrialLead
        // before the closing swing) - in front of the doorway (its middle and its west side, DoorSpotAhead off the wall), in the
        // wedge against the wall west of the opening, out on the balcony where the leaf's middle passes, and beside the open
        // leaf - are shoved by its shove along the sweep (the way the leaf comes there), never knocked down, never squeezed
        // against the leaf, the hinge or the doorway's walls, corners and sill, nor flung (faster flat than twice
        // DoorShovePush, or higher than JumpApex), and end clear of the shut leaf (outside its plate and plug; those it shut
        // on pushed out of its face, liftOut).
        // First run (12-04): the two in front of the doorway rode the push 0.35 m into the bore and the leaf shut on them.
        const float DoorTrialLead = .4f, DoorTrialAfter = 1.5f, DoorSpotAhead = .45f;

        static Trial VaultDoorTrial()
        {
            var bodies = new List<Watched>();
            List<Collider> solids = null, leafParts = null;
            float tall = (float)R.HammerBodyTop, last = 0f;
            double close = Next(R.DoorSwing + R.DoorOpenHold, R.DoorPeriod);
            var hinge = P(R.DoorHingeX, 0, R.DoorHingeZ);
            var spots = new[]
            {
                P(0, 0, R.DoorWallZ0 - DoorSpotAhead), P(-2, 0, R.DoorWallZ0 - DoorSpotAhead), P(-R.DoorOpeningRadius - .1, 0, R.DoorWallZ0 - DoorSpotAhead),
                P(0, 0, R.DoorWallZ0 - 2.5), P(R.DoorHingeX - 2.15, 0, R.DoorHingeZ - 3),
            };
            return new Trial
            {
                Name = "the vault door closing", From = close - DoorTrialLead, Seconds = DoorTrialLead + (float)R.DoorSwing + DoorTrialAfter,
                Begin = () =>
                {
                    leafParts = vaultLeafParts.Where(c => c != null).ToList();
                    solids = content.GetComponentsInChildren<Collider>(true)
                                    .Where(c => !c.isTrigger && (c.name.StartsWith("RV door wall ") || c.name.StartsWith("RV doorway corner ") || c.name == N.DoorSill ||
                                                                 c.name.StartsWith(N.VaultDoorHinge))).ToList();
                    solids.AddRange(leafParts);
                    foreach (var spot in spots)
                        bodies.Add(Watch(Capsule("P14 probe " + (bodies.Count + 1), P(spot.x, R.Finale + tall * .5f + .01f, spot.z), tall, true)));
                    last = Time.time;
                },
                Follow = () =>
                {
                    float dt = Time.time - last;
                    last = Time.time;
                    foreach (var w in bodies) Follow(w, dt, solids);
                },
                Judge = () =>
                {
                    foreach (var w in bodies)
                    {
                        if (w.Body == null || w.Probe == null) continue;
                        var hits = HitsOn(w.Probe);
                        var end = L(w.Body.position);
                        var push = hits.Count > 0 ? Flat(LDir(hits[0].Push)) : Vector3.zero;
                        var off = Flat(w.Start - hinge);
                        var sweep = new Vector3(off.z, 0f, -off.x).normalized;   // the way the closing leaf (DoorAngle rising) moves there
                        string who = w.Body.name + " in the closing sweep at " + V(w.Start);
                        Expect("P14 probes in the vault door's closing sweep are shoved by its shove along the sweep",
                               hits.Count > 0 && hits.All(h => h.Source == vaultShoveShell) && push.sqrMagnitude > 1e-4f && Vector3.Dot(push.normalized, sweep) >= .5f,
                               who + ": " + hits.Count + " hit(s)" + (hits.Count > 0 ? " by " + string.Join(", ", hits.Select(h => Name(h.Source.transform)).Distinct()) + ", the first " + V(push) : "") +
                               ", the sweep " + V(sweep));
                        Expect("P14 the vault door's shove never knocks down", hits.All(h => h.Down <= 0f), who + ": knockdowns " + string.Join(", ", hits.Select(h => F(h.Down))));
                        float depth = Depth(w, solids);
                        Expect("P14 probes in the closing sweep are never pinned by the vault door", w.Longest < SqueezeSeconds && (depth <= .02f || w.Squeezed < EndGrace), who + ": " + Story(w));
                        Expect("P14 probes in the closing sweep are never flung by the vault door", w.Fastest <= 2 * R.DoorShovePush && w.Highest - w.StartBottom <= R.JumpApex, who + ": " + Story(w));
                        var shape = w.Body.GetComponent<CapsuleCollider>();
                        float inLeaf = shape != null ? leafParts.Select(c => Into(shape, c)).DefaultIfEmpty(0f).Max() : 0f;
                        Expect("P14 probes in the closing sweep end clear of the shut leaf (0.02 m)", inLeaf <= .02f, who + ": " + F(inLeaf) + " m into it, ends at " + V(end));
                        Log("P14 " + who + ": " + hits.Count + " shove(s), the first " + V(push) + ", " + Story(w));
                    }
                    Remove(bodies.Select(w => w.Body));
                    trialHits.Clear();
                },
            };
        }

        // P16 (v5 4.9): a probe character standing on the first tile a pattern opens (put there in its warning) falls through as
        // the tile opens - an opening tile comes at nobody: no hit - into the board's own kill volume (a quick respawn at CP7);
        // and one let drop into that tile's hole just before it closes is passed on by the closing tile (its shell: no push
        // across, never a knockdown, let through) into the same volume. Neither is batted out (never faster flat than
        // BoardBatted, never over where it started) nor caught on the board. The pattern is the first to start a period after
        // T0 + BoardFrom.
        const float BoardBatted = 1f, BoardLead = .3f, BoardDrop = .1f, BoardFrom = 2f;

        static Trial BoardTrial(bool closing)
        {
            Watched w = null;
            float tall = (float)R.HammerBodyTop, last = 0f;
            double start = Next(-R.BoardPhase, R.BoardPeriod);
            while (start < T0 + BoardFrom) start += R.BoardPeriod;
            var move = R.BoardPattern(R.BoardPatternAt(start + R.BoardWarn / 2));
            int file = 0, rank = 0;
            for (int f = 1; f <= R.BoardFiles && file == 0; f++)
                for (int r = 2; r < R.BoardRanks && file == 0; r++)
                    if (R.BoardOpens(move, f, r)) { file = f; rank = r; }
            double close = start + R.BoardWarn + R.BoardOpenStroke + R.BoardOpenHold;
            string tile = file > 0 ? N.BoardTile(file, rank) : "no tile";
            return new Trial
            {
                Name = (closing ? "a probe dropping through " : "a probe on ") + tile + (closing ? " as it closes" : " as it opens"),
                From = closing ? close - BoardDrop : start + BoardLead, Seconds = closing ? BoardDrop + (float)R.BoardCloseStroke + 1.5f : (float)(R.BoardWarn + R.BoardOpenStroke) + 1.5f,
                Begin = () =>
                {
                    if (file == 0) { Check(false, "P16 the board's trial pattern (" + move.Kind + ") opens no tile"); return; }
                    // Standing on the tile's middle; or in its hole, its top just under the floor.
                    var centre = closing ? P(R.BoardSquareX(file), R.Finale - tall * .5f - .02f, R.BoardSquareZ(rank)) : P(R.BoardSquareX(file), R.Finale + tall * .5f + .01f, R.BoardSquareZ(rank));
                    w = Watch(Capsule("P16 probe " + (closing ? "in the hole of " : "on ") + tile, centre, tall, true));
                    last = Time.time;
                },
                Follow = () =>
                {
                    float dt = Time.time - last;
                    last = Time.time;
                    if (file > 0) Follow(w, dt, new[] { tileBoxes[file, rank] }.Where(c => c != null));
                },
                Done = () => w != null && w.Body != null && L(w.Body.position).y < R.BoardKillY1 - 2,
                Judge = () =>
                {
                    if (w == null || w.Body == null || w.Probe == null) return;
                    string who = w.Body.name;
                    var hits = HitsOn(w.Probe);
                    bool fell = trialFalls.Any(f => ReferenceEquals(f.Key, w.Probe) && f.Value == "RV kill volume (board)");
                    Expect("P16 a probe falling through an opening or a closing tile reaches the board's own kill volume", fell,
                           who + ": " + (trialFalls.Where(f => ReferenceEquals(f.Key, w.Probe)).Select(f => f.Value).FirstOrDefault() ?? "no kill volume") + ", " + Story(w));
                    if (closing)
                        Expect("P16 a closing tile's hit on a body in its hole is a let-through (its own tile's shell, no push across, never a knockdown)",
                               hits.All(h => h.Source == tileShells[file, rank] && h.Down <= 0f && Flat(h.Push).magnitude <= BoardBatted),
                               who + ": " + string.Join("; ", hits.Select(h => Name(h.Source.transform) + " " + V(h.Push) + ", down " + F(h.Down))));
                    else Expect("P16 an opening tile comes at nobody", hits.Count == 0, who + ": " + hits.Count + " hit(s)");
                    Expect("P16 a probe falling through the board is never batted out", w.Fastest <= BoardBatted && w.Highest <= w.StartBottom + .05f, who + ": " + Story(w));
                    Log("P16 " + who + ": " + hits.Count + " hit(s), " + (fell ? "into the board's kill volume" : "not into the board's kill volume") + ", " + Story(w));
                    Remove(new[] { w.Body });
                    trialHits.Clear();
                    trialFalls.Clear();
                },
            };
        }

        // ------------------------------------------------------------------ P17, P18, P19 the guards (R958)

        // A guard's hit on someone (VaultGuards.Struck, the authority's): by which guard, on whom, at what clock time.
        sealed class GuardStrike
        {
            public int Guard;
            public GameObject Who;
            public double At;
        }

        static readonly List<GuardStrike> guardStrikes = new List<GuardStrike>();

        static void OnGuardStruck(int g, ChessFight.ProtectKing.ImportedObstacleActor actor) =>
            guardStrikes.Add(new GuardStrike { Guard = g, Who = actor != null ? actor.gameObject : null, At = ObstacleClock.Now });

        // A probe character a guards' trial puts on the coin field (still: it never walks): the guard whose own it is (-1:
        // nobody's), the coin row under it (0: the forecourt) and its lane; where it is put first and where it stands after its
        // move (section frame, its middle - its Position for the guards); when it was put and moved (the Rules' clock); whether
        // the guards had it out of their sight just after they met it.
        sealed class GuardProbe
        {
            public int Guard = -1, Row, Side;
            public string Where;
            public Vector3 Start, Stand;
            public Rigidbody Body;
            public Probe Probe;
            public bool Moved, GraceSeen;
            public double PlacedAt = double.NaN, MovedAt = double.NaN;
        }

        // What a guard did in a guards' trial: its phases' first moments (the Rules' clock, its states' Since), its state as it
        // fired, its counts before the trial, the worst distance of its gun's point off its own probe's chest while it tracked,
        // the worst angle of its gun off the locked point through the lock, and the first time (before anyone was hit) it went
        // for anything but its own probe - or, with none, did anything but watch.
        sealed class GuardRound
        {
            public double TrackAt = double.NaN, LockAt = double.NaN, ShotAt = double.NaN, BackAt = double.NaN;
            public R.GuardState Shot;
            public int ShotsBefore, HitsBefore;
            public float AimOff, LockTurn;
            public string Wrong;
            // What it was seen showing in the trial's frames (GuardLooksWanted, and the flash).
            public readonly HashSet<string> Looks = new HashSet<string>();
        }

        // A guard's round as a player sees it, every look of it caught in a frame at least once (GuardLooks and Cues judge each
        // frame): its lamp blinking (lit and dark) while it turns and aims, steady while locked; its "!"; its laser thin while it
        // follows and thick while locked; its tracer. Its flash lasts FlashSeconds and is only logged.
        static readonly string[] GuardLooksWanted = { "lamp blinking lit", "lamp blinking dark", "lamp steady", "\"!\"", "laser thin", "laser thick", "tracer" };

        // The guards' trials' numbers: their clock (after T0, clear of the samples, the probes and the other trials); the probes'
        // height (a capsule whose middle stands GuardPawnHips over its feet, as GuardGaze's pawn); how far P18's probes step from
        // the middle line into their lanes and how far apart along the way the two of a row stand; how near its own probe's
        // chest a tracking guard's gun's point must be; the slack a hit has over GuardWarning; how long the sweep is held, how
        // long each trial may last, how long P19 runs on after its last hit and how long after guard 1 sees its probe P18 takes
        // its pictures (its thin laser steady on the probe by then). P18's rows (2, 3, 6: the middle line between
        // their lanes is open pit, where a probe first met there touches nothing and stays on it exactly) and P19's (1, 4 - the
        // rest pair, CP1's - and 5) between them give every row the guards watch a probe.
        const double GuardTrialsAt = 500;
        const float GuardProbeTall = 1f, GuardStepIn = 2f, GuardProbeApart = .5f, GuardOwnReach = .5f, GuardHitSlack = .6f, GuardSweepHold = 1f,
                    GuardRoundSeconds = 4.5f, GuardWatchSeconds = 5.5f, GuardAfterHit = .3f, GuardPictureAt = .7f;
        static readonly int[] GuardRoundRows = { 2, 3, 6 }, GuardWatchRows = { 1, 4, 5 };

        // Where a probe's middle stands on row `row`'s top (its lane `side`; 0 the forecourt) at clock t: a piston row's top where
        // it is then.
        static double GuardStandY(int row, int side, double t) => (row == 0 ? R.Ground : R.TowerTop(row, side, t)) + GuardProbeTall / 2 + .02;

        static GuardProbe GuardProbeAt(string check, int guard, int row, int side, Vector3 at, double t)
        {
            var p = new GuardProbe { Guard = guard, Row = row, Side = side, Start = at, Stand = at, PlacedAt = t };
            p.Where = (row == 0 ? "the forecourt " : "row " + row + " ") + (side < 0 ? "W" : "E");
            p.Body = Capsule(check + " probe on " + p.Where + (guard >= 0 ? " (" + N.Guard(guard) + "'s)" : " (nobody's)"), at, GuardProbeTall, true);
            p.Probe = p.Body.GetComponent<Probe>();
            // A dark picture of it for the pictures (no collider: the probe's own capsule is its body).
            var look = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.DestroyImmediate(look.GetComponent<Collider>());
            look.name = p.Body.name + " (look)";
            look.transform.SetParent(p.Body.transform, false);
            look.transform.localScale = new Vector3(2 * (float)R.BodyHalf, GuardProbeTall / 2, 2 * (float)R.BodyHalf);
            look.GetComponent<Renderer>().sharedMaterial = RoyalVaultLook.Ink;
            return p;
        }

        // A probe put somewhere else at once (section frame, its middle), standing still.
        static void Put(Rigidbody body, Vector3 at)
        {
            var world = W(at);
            body.transform.position = world;
            body.position = world;
            body.linearVelocity = Vector3.zero;
        }

        // Where a guard aims on a probe: its chest, GuardAimLift over its middle (section frame).
        static Vector3 ChestOf(GuardProbe p) => L(p.Body.transform.position) + new Vector3(0f, (float)R.GuardAimLift, 0f);

        static void FreshRounds(GuardRound[] rounds)
        {
            for (int g = 0; g < R.GuardCount; g++)
                rounds[g] = new GuardRound { ShotsBefore = vaultGuards != null ? vaultGuards.Shots(g) : 0, HitsBefore = vaultGuards != null ? vaultGuards.Hits(g) : 0 };
        }

        // Every frame of a guards' trial: each guard's phases' first moments; until the first hit (and, for a guard, its own
        // shot) what its gun goes for - the probe nearest its point, which must be its own, within GuardOwnReach - and how far
        // its point is off that probe's chest while it tracks; a guard with no probe of its own must watch all along until then;
        // how far each gun is turned off the locked point through its lock; then the guards' looks and cues at the clock's time.
        static void GuardFrame(List<GuardProbe> probes, GuardRound[] rounds, string trial)
        {
            if (vaultGuards == null) return;
            double t = ObstacleClock.Now;
            string at = trial + ", " + Clock(t);
            bool quiet = guardStrikes.Count == 0;
            for (int g = 0; g < R.GuardCount; g++)
            {
                var s = vaultGuards.State(g);
                var round = rounds[g];
                if (round == null) continue;
                if (s.Phase == R.GuardPhase.Track && double.IsNaN(round.TrackAt)) round.TrackAt = s.Since;
                if (s.Phase == R.GuardPhase.Lock && double.IsNaN(round.LockAt)) round.LockAt = s.Since;
                if (s.Phase == R.GuardPhase.Reload && double.IsNaN(round.ShotAt))
                {
                    round.ShotAt = s.Since;
                    round.Shot = s;
                }
                if (!double.IsNaN(round.ShotAt) && s.Phase != R.GuardPhase.Reload && double.IsNaN(round.BackAt)) round.BackAt = s.Since;
                // What it shows now (whether that is what it should show is GuardLooks' and Cues' to judge, below).
                var lamp = cues.FirstOrDefault(c => c.Kind == CueKind.Guard && c.Index == g);
                var alert = cues.FirstOrDefault(c => c.Kind == CueKind.GuardAlert && c.Index == g);
                var cue = R.GuardCue(s);
                if (lamp != null && cue != R.Cue.Off) round.Looks.Add(cue == R.Cue.Stop ? "lamp steady" : lamp.Renderers.Any(Shown) ? "lamp blinking lit" : "lamp blinking dark");
                if (alert != null && alert.Text != null && alert.Text.text == "!") round.Looks.Add("\"!\"");
                if (guardLasers[g] != null && Shown(guardLasers[g])) round.Looks.Add(s.Phase == R.GuardPhase.Lock ? "laser thick" : "laser thin");
                if (guardTracers[g] != null && Shown(guardTracers[g])) round.Looks.Add("tracer");
                if (guardFlashes[g] != null && Shown(guardFlashes[g])) round.Looks.Add("flash");
                var point = new Vector3((float)s.AimX, (float)s.AimY, (float)s.AimZ);
                if (!probes.Any(p => p.Guard == g))
                {
                    if (quiet && s.Phase != R.GuardPhase.Watch && round.Wrong == null)
                        round.Wrong = s.Phase + " at " + Clock(t) + " on " + V(point) + " with no probe of its own in its band";
                    continue;
                }
                if (s.Phase != R.GuardPhase.Track && s.Phase != R.GuardPhase.Lock) continue;
                GuardProbe nearest = null;
                float best = float.MaxValue;
                foreach (var p in probes)
                {
                    if (p.Body == null) continue;
                    float d = (ChestOf(p) - point).magnitude;
                    if (d < best) { best = d; nearest = p; }
                }
                bool own = nearest != null && nearest.Guard == g && best <= GuardOwnReach, before = quiet && double.IsNaN(round.ShotAt);
                if (before && !own && round.Wrong == null)
                    round.Wrong = s.Phase + " at " + Clock(t) + " on " + V(point) + ", the nearest probe " +
                                  (nearest != null ? "on " + nearest.Where + " (" + (nearest.Guard >= 0 ? N.Guard(nearest.Guard) + "'s" : "nobody's") + ") " + F(best) + " m off" : "none");
                if (before && own && s.Phase == R.GuardPhase.Track) round.AimOff = Mathf.Max(round.AimOff, best);
                var aim = guardAims[g];
                if (s.Phase == R.GuardPhase.Lock && double.IsNaN(round.ShotAt) && aim != null)
                    round.LockTurn = Mathf.Max(round.LockTurn, Vector3.Angle(aim.forward, W(point) - aim.position));
            }
            GuardLooks(t, at);
            Cues(t, at, c => c.Kind == CueKind.Guard || c.Kind == CueKind.GuardAlert);
        }

        // R958 P17 (RoyalVaultRules.Guards): the guards with nobody in their bands, the clock held GuardSweepHold (VaultGuards
        // turns a gun GuardTurnSpeed degrees a second): every guard watching, its gun on its sweep's point GuardGaze (0.5°), its
        // muzzle (its aim + forward GuardBarrel) where the Rules' GuardMuzzle has it for that point (0.01 m), its aim still at
        // its shoulder; its lamp dark, no "!", no laser, flash or tracer.
        static Trial GuardSweepTrial()
        {
            double from = T0 + GuardTrialsAt;
            return new Trial
            {
                Name = "the guards watching nobody", From = from, Hold = true, Seconds = GuardSweepHold,
                Begin = () => { if (vaultGuards != null) vaultGuards.Release(); },
                Judge = () =>
                {
                    if (vaultGuards == null) { Check(false, "P17 no guards to watch"); return; }
                    string at = "the guards watching nobody, " + Clock(from);
                    for (int g = 0; g < R.GuardCount; g++)
                    {
                        var s = vaultGuards.State(g);
                        Expect("P17 every guard with nobody in its band watches", s.Phase == R.GuardPhase.Watch, N.Guard(g) + ": " + s.Phase);
                        var aim = guardAims[g];
                        if (aim == null) continue;
                        R.GuardGaze(g, from, out double x, out double y, out double z);
                        Measure("P17 every watching guard's gun on its sweep's point, GuardGaze (0.5°)", Vector3.Angle(aim.forward, W(P(x, y, z)) - aim.position), .5,
                                N.Guard(g) + " at " + at + ", the point " + V(P(x, y, z)), "°");
                        R.GuardMuzzle(g, x, y, z, out double mx, out double my, out double mz);
                        Measure("P17 every guard's muzzle (its aim + forward GuardBarrel) where RoyalVaultRules.GuardMuzzle has it (0.01 m)",
                                (L(aim.position + aim.forward * (float)R.GuardBarrel) - P(mx, my, mz)).magnitude, .01, N.Guard(g) + " at " + at);
                        Measure("P17 every guard's aim still at its shoulder (0.005 m)", (L(aim.position) - P(R.GuardPivotX(g), R.GuardPivotY, R.GuardPivotZ(g))).magnitude, .005, N.Guard(g));
                    }
                    GuardLooks(from, at);
                    Cues(from, at, c => c.Kind == CueKind.Guard || c.Kind == CueKind.GuardAlert);
                    Log("P17 the guards watching nobody at " + Clock(from) + ": " + string.Join(", ", Enumerable.Range(0, R.GuardCount).Select(g => N.Guard(g) + " " + vaultGuards.State(g).Phase)));
                },
            };
        }

        // R958 P18: the guards' round. A probe character for every guard on one of its rows (GuardRoundRows: rows 2, 3 and 6; the
        // west's GuardProbeApart back along the way, the east's as far on), put on the middle line - in nobody's band: a guard
        // sees only its own side of it - and, once the guards have met it there (a physics step on), moved GuardStepIn into its
        // lane onto the row's top (no jump of GuardJump: no grace), standing still. Each guard tracks its own probe at once
        // (within a physics step of the move), its gun's point on the probe's chest (0.05 m); locks GuardSpotSeconds +
        // GuardAimSeconds after it saw it (within a step), its gun on the locked point (1°); fires GuardLockSeconds after the lock
        // (the Rules' moment exactly); hits its probe once (Struck), as the shot reaches it (no later than its flight to the
        // locked point and a step) and within GuardWarning + GuardHitSlack of seeing it, the probe's first hit: GuardPush along
        // the shot across the floor and GuardLift up (0.02 m/s), a GuardKnockdown knockdown that lets go; its shot flies on past
        // the probe to the first solid (ShotEnd, GuardShotReach at most); it counts one shot and one hit and watches again
        // GuardReloadSeconds after its shot (within a step). Until then it goes for nothing but its own probe. Its lamp, "!",
        // laser, flash and tracer show its state every frame (P8's vocabulary, GuardLooks), and every look of its round is seen
        // at least once (GuardLooksWanted); at the end the guards' live state goes through WriteNet and ReadNet and back.
        // Pictures (the probes drawn dark) as guard 1 aims: the coin field from the forecourt, and guard 1 and its probe close.
        static Trial GuardRoundTrial()
        {
            const string check = "P18";
            var probes = new List<GuardProbe>();
            var rounds = new GuardRound[R.GuardCount];
            double from = T0 + GuardTrialsAt + 10, placedFixed = 0;
            bool pictured = false;
            return new Trial
            {
                Name = "the guards' round on probes stepping into their bands", From = from, Seconds = GuardRoundSeconds,
                Begin = () =>
                {
                    if (vaultGuards != null) vaultGuards.Release();
                    guardStrikes.Clear();
                    FreshRounds(rounds);
                    double t = ObstacleClock.Now;
                    for (int g = 0; g < R.GuardCount; g++)
                    {
                        int side = R.GuardSide(g), row = GuardRoundRows[R.GuardPair(g)];
                        probes.Add(GuardProbeAt(check, g, row, side, P(0, GuardStandY(row, side, t), R.TowerZ(row) + side * GuardProbeApart), t));
                    }
                    placedFixed = Time.fixedTimeAsDouble;
                },
                Follow = () =>
                {
                    if (probes.Any(p => !p.Moved))
                    {
                        // Met on the middle line by now (a physics step has run): into their lanes, onto their rows' tops, still.
                        if (Time.fixedTimeAsDouble <= placedFixed + 1e-6) return;
                        double t = ObstacleClock.Now;
                        foreach (var p in probes)
                        {
                            p.Stand = P(p.Side * GuardStepIn, GuardStandY(p.Row, p.Side, t), p.Start.z);
                            if (p.Body != null) Put(p.Body, p.Stand);
                            p.Moved = true;
                            p.MovedAt = t;
                        }
                        Physics.SyncTransforms();
                        return;
                    }
                    GuardFrame(probes, rounds, "the guards' round");
                    if (!pictured && !double.IsNaN(rounds[0].TrackAt) && ObstacleClock.Now - rounds[0].TrackAt >= GuardPictureAt)
                    {
                        // Every guard holding its thin laser on its probe: the coin field from the forecourt, and guard 1 close.
                        pictured = true;
                        Picture("guards_aiming", P(0, R.Ground + 6.5, R.ForecourtZ1 - 4), P(0, R.TowerTop(R.TowerRest) + 1.5, R.GuardZ(1)), 80f);
                        Picture("guard_laser", P(R.TowerLaneX - 1, R.GuardLedgeY + 1.5, R.TowerZ(1)), P((R.GuardX(0) - R.TowerLaneX) / 2, R.GuardLedgeY - 1, R.GuardZ(0) - 1), 70f);
                    }
                },
                Done = () => rounds.All(r => r != null && !double.IsNaN(r.BackAt)),
                Judge = () =>
                {
                    GuardJudge(check, probes, rounds, false);
                    GuardsNet(check);
                    if (vaultGuards != null) vaultGuards.Release();
                    Remove(probes.Select(p => p.Body));
                    guardStrikes.Clear();
                    trialHits.Clear();
                    trialFalls.Clear();
                },
            };
        }

        // R958 P19: who the guards watch. Probe characters standing still where the guards first meet them, as they meet a pawn
        // back at a checkpoint (CP1 is on the rest pair, inside the middle guards' bands): on a row of every guard's pair
        // (GuardWatchRows: rows 1, 4 and 5, on their lanes' lines) but the west rows 5-6 guard's, whose rows get only the east
        // lane's probe; and, nobody's, on row 7 of both lanes (half a metre in from its near edge, where the guards still gather
        // the pawns about them) and on the forecourt before the west take-off. The guards have the first ones out of their sight
        // at once (VaultGuards.InGrace a physics step on), track each its own when its GuardGraceSeconds' grace ends (within the
        // meeting's physics step and the next) and shoot it as P18's round has it. Until the first hit nobody goes for a
        // nobody's probe and the west rows 5-6 guard watches all along (a guard sees only its own side of the middle line); the
        // nobody's probes are never out of sight (met outside every band) and never struck.
        static Trial GuardWatchTrial()
        {
            const string check = "P19";
            var probes = new List<GuardProbe>();
            var rounds = new GuardRound[R.GuardCount];
            double from = T0 + GuardTrialsAt + 20, placedFixed = 0;
            bool graceRead = false;
            int lonely = R.GuardsPerWall - 1;   // the west rows 5-6 guard: only the east lane's probe on its rows
            return new Trial
            {
                Name = "who the guards watch: probes first met in their bands, and nobody's", From = from, Seconds = GuardWatchSeconds,
                Begin = () =>
                {
                    if (vaultGuards != null) vaultGuards.Release();
                    guardStrikes.Clear();
                    FreshRounds(rounds);
                    double t = ObstacleClock.Now;
                    for (int g = 0; g < R.GuardCount; g++)
                    {
                        if (g == lonely) continue;
                        int side = R.GuardSide(g), row = GuardWatchRows[R.GuardPair(g)];
                        probes.Add(GuardProbeAt(check, g, row, side, P(side * R.TowerLaneX, GuardStandY(row, side, t), R.TowerZ(row)), t));
                    }
                    double seven = R.TowerZ(R.TowerCount) - R.TowerDiameter(R.TowerCount) / 2 + .5;
                    foreach (int side in new[] { R.SideWest, R.SideEast })
                        probes.Add(GuardProbeAt(check, -1, R.TowerCount, side, P(side * R.TowerLaneX, GuardStandY(R.TowerCount, side, t), seven), t));
                    probes.Add(GuardProbeAt(check, -1, 0, R.SideWest, P(-R.TowerLaneX, GuardStandY(0, R.SideWest, t), R.ForecourtZ1 - .4), t));
                    placedFixed = Time.fixedTimeAsDouble;
                },
                Follow = () =>
                {
                    if (!graceRead)
                    {
                        if (Time.fixedTimeAsDouble <= placedFixed + 1e-6) return;
                        // A physics step on: the guards have met every probe.
                        foreach (var p in probes)
                        {
                            var actor = p.Body != null ? ChessFight.ProtectKing.ImportedObstacleActor.Find(p.Body.GetComponent<Collider>()) : null;
                            p.GraceSeen = vaultGuards != null && actor != null && vaultGuards.InGrace(actor);
                        }
                        graceRead = true;
                    }
                    GuardFrame(probes, rounds, "who the guards watch");
                },
                Done = () => guardStrikes.Count > 0 && probes.Where(p => p.Guard >= 0).All(p => p.Body != null && guardStrikes.Any(x => x.Who == p.Body.gameObject)) &&
                             ObstacleClock.Now - guardStrikes.Max(x => x.At) > GuardAfterHit,
                Judge = () =>
                {
                    GuardJudge(check, probes, rounds, true);
                    foreach (var p in probes)
                    {
                        string who = "the probe on " + p.Where + (p.Guard >= 0 ? " (" + N.Guard(p.Guard) + "'s)" : " (nobody's)");
                        if (p.Guard >= 0)
                        {
                            Expect("P19 a pawn first met inside a guard's band (back at a checkpoint) is out of the guards' sight at once (VaultGuards.InGrace)", p.GraceSeen, who);
                            continue;
                        }
                        int struck = p.Body != null ? guardStrikes.Count(x => x.Who == p.Body.gameObject) : 0;
                        Expect("P19 nobody watches row 7 or the forecourt: a probe there is never out of sight, never struck", !p.GraceSeen && struck == 0,
                               who + ": " + (p.GraceSeen ? "out of sight, " : "") + struck + " strike(s)");
                    }
                    Log("P19 probes: " + string.Join(", ", probes.Select(p => p.Where + (p.Guard >= 0 ? " (" + N.Guard(p.Guard) + "'s)" : " (nobody's)") + (p.GraceSeen ? " in grace" : ""))));
                    if (vaultGuards != null) vaultGuards.Release();
                    Remove(probes.Select(p => p.Body));
                    guardStrikes.Clear();
                    trialHits.Clear();
                    trialFalls.Clear();
                },
            };
        }

        // A guards' trial judged (P18, P19): every guard with a probe of its own tracked it when it should (`graced`, P19:
        // GuardGraceSeconds after it was put - the meeting's physics step and the next; else within a physics step of its move),
        // locked, fired and hit it as P18 has it and went for nothing but it until its shot, and (P18) watched again
        // GuardReloadSeconds after the shot; a guard without one watched until the first hit. Each guard's story to the log.
        static void GuardJudge(string check, List<GuardProbe> probes, GuardRound[] rounds, bool graced)
        {
            if (vaultGuards == null) { Check(false, check + " no guards"); return; }
            double step = Time.fixedDeltaTime;
            for (int g = 0; g < R.GuardCount; g++)
            {
                var own = probes.FirstOrDefault(p => p.Guard == g);
                var round = rounds[g];
                if (round == null) continue;
                string who = N.Guard(g) + (own != null ? " and its probe on " + own.Where : " (no probe of its own)");
                Expect(check + " until its shot a guard goes for nothing but the pawn in its own band (its own side, its own rows); one with nobody there watches",
                       round.Wrong == null, who + ": " + round.Wrong);
                if (own == null || own.Body == null) continue;
                if (double.IsNaN(round.TrackAt)) { Expect(check + " every guard tracks the still pawn in its band", false, who + ": never tracked"); continue; }
                double seen = graced ? own.PlacedAt + R.GuardGraceSeconds : own.MovedAt, lead = graced ? 2 * step : step, late = round.TrackAt - seen;
                Expect(check + " a guard never tracks a pawn before it may (out of its band, or in a grace)", late >= -1e-6, who + ": tracked " + F(late) + " s before");
                Measure(graced ? check + " a pawn first met inside its guard's band is tracked as its GuardGraceSeconds' grace ends (the meeting's physics step and the next)"
                               : check + " a guard tracks a pawn the moment it comes into its band (a physics step)", late, lead + 1e-4,
                        who + ": tracked " + F(late) + " s after " + (graced ? "it was put and the grace ran" : "its move"), " s");
                if (double.IsNaN(round.LockAt)) { Expect(check + " every guard locks on its still pawn", false, who + ": never locked"); continue; }
                double aimed = round.LockAt - round.TrackAt - (R.GuardSpotSeconds + R.GuardAimSeconds);
                Measure(check + " every guard locks GuardSpotSeconds + GuardAimSeconds after it saw its pawn (within a physics step)", Math.Abs(aimed - step / 2), step / 2 + 1e-4,
                        who + ": " + F(round.LockAt - round.TrackAt) + " s", " s");
                Measure(check + " every guard's gun's point on its pawn's chest while it tracks it (0.05 m)", round.AimOff, .05, who);
                Measure(check + " every guard's gun on the locked point through the lock (1°)", round.LockTurn, 1, who, "°");
                if (double.IsNaN(round.ShotAt)) { Expect(check + " every guard fires at its still pawn", false, who + ": never fired"); continue; }
                Measure(check + " every guard fires GuardLockSeconds after the lock (the Rules' moment exactly)", Math.Abs(round.ShotAt - round.LockAt - R.GuardLockSeconds), 1e-4,
                        who + ": " + F(round.ShotAt - round.LockAt) + " s", " s");
                R.GuardShotLine(g, round.Shot, out double mx, out double my, out double mz, out _, out _, out _);
                double reach = P(round.Shot.AimX - mx, round.Shot.AimY - my, round.Shot.AimZ - mz).magnitude;
                var strikes = guardStrikes.Where(x => x.Who == own.Body.gameObject).ToList();
                var mine = strikes.Where(x => x.Guard == g).ToList();
                Expect(check + " every guard's shot hits its still pawn, once, and nothing else does (Struck)", strikes.Count == 1 && mine.Count == 1,
                       who + ": " + strikes.Count + " strike(s)" + (strikes.Count > 0 ? " by " + string.Join(", ", strikes.Select(x => N.Guard(x.Guard))) : ""));
                double flight = double.NaN;
                if (mine.Count > 0)
                {
                    double at = mine[0].At;
                    flight = at - round.ShotAt;
                    Expect(check + " a guard's hit never before its shot", flight >= -1e-6, who + ": " + F(flight) + " s after the shot");
                    Measure(check + " a guard's hit as its shot reaches the pawn: no later than its flight to the locked point at GuardShotSpeed and a physics step", flight - reach / R.GuardShotSpeed,
                            step + 1e-4, who + ": struck " + F(flight) + " s after the shot, the locked point " + F(reach) + " m from the muzzle", " s");
                    Measure(check + " a still pawn is hit within GuardWarning + GuardHitSlack of its guard seeing it", at - round.TrackAt, R.GuardWarning + GuardHitSlack, who + ": " + F(at - round.TrackAt) + " s",
                            " s");
                    Expect(check + " the guard's hit the probe's first", own.Probe != null && own.Probe.Hits >= 1 && Math.Abs(own.Probe.FirstAt - at) < 1e-6,
                           who + ": " + (own.Probe != null ? own.Probe.Hits + " hit(s), the first at " + Clock(own.Probe.FirstAt) : "no probe") + ", the guard's at " + Clock(at));
                }
                var push = own.Probe != null && own.Probe.Hits > 0 ? LDir(own.Probe.FirstPush) : Vector3.zero;
                if (own.Probe != null && own.Probe.Hits > 0)
                {
                    R.GuardPushWay(g, round.Shot, out double px, out double pz);
                    var want = new Vector3((float)(px * R.GuardPush), (float)R.GuardLift, (float)(pz * R.GuardPush));
                    Measure(check + " a guard's hit GuardPush along its shot across the floor and GuardLift up (0.02 m/s)", (push - want).magnitude, .02, who + ": " + V(push) + ", wanted " + V(want), " m/s");
                    Expect(check + " a guard's hit a GuardKnockdown knockdown that lets go of a wall or a ride", Mathf.Abs(own.Probe.FirstDown - (float)R.GuardKnockdown) < 1e-4f && own.Probe.FirstDrop,
                           who + ": knockdown " + F(own.Probe.FirstDown) + " s, let go " + own.Probe.FirstDrop);
                }
                int shots = vaultGuards.Shots(g) - round.ShotsBefore, hits = vaultGuards.Hits(g) - round.HitsBefore;
                Expect(check + " every guard counts its one shot and its one hit (VaultGuards.Shots, Hits)", shots == 1 && hits == 1, who + ": " + shots + " shot(s), " + hits + " hit(s)");
                float end = vaultGuards.ShotEnd(g);
                Expect(check + " every guard's shot flies on past its pawn to the first solid, GuardShotReach at most (ShotEnd)", end > reach && end <= R.GuardShotReach + 1e-3,
                       who + ": it ends " + F(end) + " m on, the pawn " + F(reach) + " m");
                var unseen = GuardLooksWanted.Where(x => !round.Looks.Contains(x)).ToList();
                Expect(check + " every guard's round seen whole: its lamp blinking (lit and dark) as it turns and aims and steady while locked, its \"!\", its laser thin, then thick, its tracer",
                       unseen.Count == 0, who + ": never seen " + string.Join(", ", unseen));
                if (!graced)
                {
                    if (double.IsNaN(round.BackAt)) Expect(check + " every guard watches again GuardReloadSeconds after its shot", false, who + ": still reloading");
                    else Measure(check + " every guard watches again GuardReloadSeconds after its shot (within a physics step)", Math.Abs(round.BackAt - round.ShotAt - R.GuardReloadSeconds - step / 2),
                                 step / 2 + 1e-4, who + ": " + F(round.BackAt - round.ShotAt) + " s", " s");
                }
                Log(check + " " + who + ": tracked " + F(late) + " s after " + (graced ? "its grace" : "its move") + ", locked " + F(round.LockAt - round.TrackAt) + " s later, fired " +
                    F(round.ShotAt - round.LockAt) + " s after, struck it " + (double.IsNaN(flight) ? "never" : F(flight) + " s after the shot (" + F(round.ShotAt + flight - round.TrackAt) + " s after it saw it)") +
                    "; the locked point " + F(reach) + " m from the muzzle, the shot on to " + F(end) + " m; push " + V(push) + (graced || double.IsNaN(round.BackAt) ? "" : "; watching again " +
                    F(round.BackAt - round.ShotAt) + " s after the shot") + "; aim off " + F(round.AimOff) + " m, gun off " + F(round.LockTurn) + "° in the lock; " +
                    (round.Looks.Contains("flash") ? "its flash caught in a frame" : "its flash never caught in a frame"));
            }
        }

        // R958 P18: the guards' live state through their net block (WriteNet) into a fresh VaultGuards (ReadNet) and back:
        // NetBytes each way, every guard's phase, its time into it within half a GuardNetTick (GuardNetTick x 63 at most) and,
        // but while it watches, its gun's point within half a GuardNetStep each way.
        static void GuardsNet(string check)
        {
            if (vaultGuards == null) return;
            double now = ObstacleClock.Now, cap = now - 63.5 * R.GuardNetTick;
            var buffer = new byte[GuardNetAll + 2];
            var block = new ChessFight.Network.NetBlock(buffer, 1, vaultGuards.NetBytes);
            vaultGuards.WriteNet(ref block);
            var reader = new GameObject("RV validator guards (net reader)").AddComponent<VaultGuards>();
            try
            {
                var back = new ChessFight.Network.NetBlock(buffer, 1, vaultGuards.NetBytes);
                reader.ReadNet(ref back);
                Expect(check + " the guards' live state NetBytes each way (WriteNet, ReadNet)", block.Written == GuardNetAll && back.Written == GuardNetAll,
                       "wrote " + block.Written + ", read " + back.Written + " bytes");
                for (int g = 0; g < R.GuardCount; g++)
                {
                    R.GuardState a = vaultGuards.State(g), b = reader.State(g);
                    string at = N.Guard(g) + " " + a.Phase + " at " + Clock(now);
                    Expect(check + " every guard's live phase through WriteNet and ReadNet", a.Phase == b.Phase, at + ": read " + b.Phase);
                    Measure(check + " every guard's live time into its phase through WriteNet and ReadNet (half a GuardNetTick)", Math.Abs(Math.Max(b.Since, cap) - Math.Max(a.Since, cap)),
                            R.GuardNetTick / 2 + 1e-6, at, " s");
                    if (a.Phase != R.GuardPhase.Watch)
                        Measure(check + " every guard's live gun's point through WriteNet and ReadNet (half a GuardNetStep each way)",
                                Math.Max(Math.Abs(b.AimX - a.AimX), Math.Max(Math.Abs(b.AimY - a.AimY), Math.Abs(b.AimZ - a.AimZ))), R.GuardNetStep / 2 + 1e-6, at);
                }
            }
            finally
            {
                Object.Destroy(reader.gameObject);
            }
        }

        // ------------------------------------------------------------------ pictures

        // R928 (v6 1): the vault from above, then the way beat by beat - the entrance, the coins and the gems, J1 and the bridge,
        // the climb face, the roof gauntlet, the terrace and the great scales, the mint landing and the ramp, the board from the
        // doorway, the runout and its arch.
        static void Overviews()
        {
            if (NoCapture) return;
            pictures.Enqueue(() => TopView("overview_top"));
            Picture("from_entrance", P(0, R.Ground + 3.5, R.StartZ - 1), P(0, R.Ground + 2, R.TowerFieldZ0 + 20), 70f);
            Picture("coins", P(R.ForecourtX1 - 2, R.Ground + 7, R.ForecourtZ1 - 4), P(0, R.Ground + 2.5, R.TowerZ(R.TowerRest)), 66f);
            Picture("j1_bridge", P(R.J1CircleX, R.Gallery + 6, R.J1Z0 - 2), P(R.BridgeCoinX, R.Gallery, R.BridgeCoinZ(1)), 70f);
            Picture("bridge", P(R.HallX1 - 2, R.Gallery + 6, R.BridgeZ0), P(R.BridgeCoinX, R.Gallery + 1, (R.BridgeZ0 + R.BridgeZ1) / 2), 70f);
            Picture("climb_face", P(R.BridgeCoinX + 2, R.Gallery + 2, R.LandingZ0), P(0, (R.FaceFoot + R.FaceTop) / 2, R.FaceZ), 72f);
            Picture("roof", P(R.ApronX1 + 4, R.Roof + 6, R.ApronZ0 - 1), P(R.RoofWalkX, R.Roof, (R.ApronZ1 + R.RoofZ1) / 2), 66f);
            Picture("terrace_scales", P(0, R.Terrace + 6, R.TerraceZ0 + 1), P(0, R.Terrace, (R.ChasmZ0 + R.ChasmZ1) / 2), 74f);
            Picture("mint_ramp", P(0, R.Terrace + 3, R.MintLandingZ0 + 1), P(0, R.Finale + 1.5, R.RampZ1), 70f);
            Picture("board", P(0, R.Finale + 4, R.DoorWallZ1 + .2), P(0, R.Finale, (R.BoardZ0 + R.BoardZ1) / 2), 70f);
            Picture("runout_arch", P(R.ExitX, R.Finale + 2.5, R.RunoutZ0 + 1), P(R.ExitX, R.Finale + 2, R.ExitZ), 70f);
        }

        static void Picture(string name, Vector3 eye, Vector3 target, float fieldOfView)
        {
            if (NoCapture) return;
            pictures.Enqueue(() => CaptureView(name, eye, target, Vector3.up, fieldOfView, false, 1536, 1024));
        }

        // The whole vault from straight above, the way on up the picture, with its roofs (R927: the hall's, the mint hall's, the
        // board's and the runout's) and anything else that starts over the runout's walls not
        // drawn.
        static readonly string[] Roofs = { "RV roof", "RV mint roof", "RV board roof", "RV runout roof" };

        static void TopView(string name)
        {
            var hidden = new List<Renderer>();
            foreach (var r in content.GetComponentsInChildren<Renderer>(false))
                if (r.enabled && (SectionBoxOf(r).min.y > R.RunoutWallTop - .1 || Array.IndexOf(Roofs, r.name) >= 0)) { r.enabled = false; hidden.Add(r); }
            try
            {
                var middle = P((R.HallX0 + R.HallX1) / 2, 0, R.ExitZ / 2);
                CaptureView(name, middle + Vector3.up * 80f, middle, Vector3.forward, (float)R.ExitZ / 2 + 4f, true, 1024, 1536);
            }
            finally
            {
                foreach (var r in hidden) r.enabled = true;
            }
        }

        static Bounds SectionBoxOf(Renderer r)
        {
            var b = r.bounds;
            var result = new Bounds(L(b.min), Vector3.zero);
            result.Encapsulate(L(b.max));
            return result;
        }

        // One picture from `eye` toward `target` (the section's frame) into the report's folder; orthographic with
        // `fieldOfView` as its half height when `flat`.
        static void CaptureView(string name, Vector3 eye, Vector3 target, Vector3 up, float fieldOfView, bool flat, int width, int height)
        {
            if (frame == null || captureCamera == null) return;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { Log("NOT RUN: capture " + name + " (null graphics device)"); return; }
            captureCamera.transform.position = W(eye);
            captureCamera.transform.rotation = Quaternion.LookRotation(W(target) - W(eye), frame.TransformDirection(up));
            captureCamera.orthographic = flat;
            if (flat) captureCamera.orthographicSize = fieldOfView;
            else captureCamera.fieldOfView = fieldOfView;
            captureCamera.aspect = (float)width / height;
            var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var before = RenderTexture.active;
            Texture2D picture = null;
            try
            {
                texture.Create();
                var request = new RenderPipeline.StandardRequest { destination = texture };
                if (GraphicsSettings.currentRenderPipeline != null)
                {
                    if (!RenderPipeline.SupportsRenderRequest(captureCamera, request)) { Log("NOT RUN: capture " + name + " (render request unsupported)"); return; }
                    RenderPipeline.SubmitRenderRequest(captureCamera, request);
                }
                else { captureCamera.targetTexture = texture; captureCamera.Render(); captureCamera.targetTexture = null; }
                RenderTexture.active = texture;
                picture = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0f, 0f, texture.width, texture.height), 0, 0);
                picture.Apply();
                string path = Path.Combine(Folder, name + ".png");
                File.WriteAllBytes(path, picture.EncodeToPNG());
                Log("Captured " + path + " (" + Clock(ObstacleClock.Now) + ")");
            }
            finally
            {
                RenderTexture.active = before;
                if (picture != null) Object.DestroyImmediate(picture);
                texture.Release(); Object.DestroyImmediate(texture);
            }
        }

        // ------------------------------------------------------------------ the end

        static void Finish()
        {
            foreach (var e in errors) Log("ERROR logged in Play: " + e.Split('\n')[0]);
            Check(errors.Count == 0, "P9 " + errors.Count + " error(s) logged in Play");
            int bad = End("Play");
            StopPlay(bad == 0 ? 0 : 1);
        }

        static void StopPlay(int code)
        {
            stopping = true;
            ObstacleClock.Use(null);
            YardKit.HitGiven -= OnTrialHit;
            KillVolume.Entered -= OnTrialFall;
            if (vaultGuards != null) vaultGuards.Struck -= OnGuardStruck;
            Application.logMessageReceived -= OnLog;
            EditorApplication.update -= Tick;
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            SessionState.SetInt(CodeKey, code);
            EditorApplication.isPlaying = false;
        }

        static void CompleteExit()
        {
            if (!SessionState.GetBool(ExitKey, false)) return;
            SessionState.SetBool(ExitKey, false);
            if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(CodeKey, 1));
        }
    }
}

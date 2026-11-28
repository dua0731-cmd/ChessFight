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
    // R927: the royal vault's own checks (왕실 금고실), rewritten for the concept-art rework (spec v3 4,
    // Docs/PawnRush/PAWN_RUSH_ROYAL_VAULT_SPEC_v3.md) on R725's framework, then for the 2:30 vault (spec v5 6,
    // PAWN_RUSH_ROYAL_VAULT_SPEC_v5.md: the c4 layout, the v4 devices, Act 3 "the Royal Mint"). Every timing and layout number
    // comes from RoyalVaultRules or from the built geometry; none is typed here twice. Parts are found by
    // RoyalVaultBuilder.Names and, in Play, given their index by where they stand, so a part driven by another index's rule
    // shows. Not a play test, and nothing goes online.
    //
    // Edit (ChessFight > Pawn Rush > Validate > Royal Vault (Edit), RunEditBatch): both prefabs' stored values, then the section
    // prefab built by RoyalVaultBuilder in a scratch scene at (0, 0, 20000) without waking it (Awake does not run in Edit mode,
    // so every part stands in its rest pose: bars low, door leaves parked, hammers hanging, drawers in, die and stamps up,
    // leaves, chandeliers and tiles flat, pistons at their rows' rest tops, the key hanging, carts at the south dock, pans
    // down, the round door shut; E5, E7, E8 and E16 put parts in another pose for one check and back), and
    //   E1  both prefabs' id, display name, kind, entry, exit and exit yaw equal RoyalVaultSection's and the Rules' (PITFALLS #68)
    //   E2  every model renderer wears the one grey-box material, every cue only the cue materials, signs are ink; the roofs
    //       (the hall's, the mint hall's, the board's, the runout's) cast no shadow
    //   E3  NoClimbSurface on every solid's own object but the climb face's "Climb ..." parts, which have none on or above them
    //   E4  every walkable top is solid CourseFloor (the coin stacks and the piston rows' tops, both stairs' and the coin chute
    //       ramp's walking slopes, the leaf, chandelier, cart, pan and tile decks, the scale room's floor round the holes too);
    //       the face drawers and plates, the cabinet, the chest, the key's bit, the stamps, the pans' columns, the carts' rims
    //       and the round door are not
    //   E5  floor along every walking route of every fork: steps under 0.31 m, seams under 0.1 m, the meant gaps (the coin
    //       stacks', on and half a metre off each lane line and along the openings' edges, the hop, the chandeliers' on and
    //       off their line, a raised pan's step-off) as wide as the Rules have them (a round deck's 20-sided collider allowed
    //       for), within the 1.5 m gap rule and every coin gap within the king's reach; the carts flush with both docks, the
    //       pans boarded by a 0.25 m step (the pawn's step-up); off the drop opening, the terrace RoofHigh - Terrace down
    //   E6  rails RailTall high on every regroup platform's edge over the pit but its listed openings (J1's west edge over stair
    //       1's rail, v5 B-G3, everywhere; the coin chute ramp's sides along its slope); every rail, the V2 parapets, the hop
    //       slot's wall and the carts' rims wear a NoClimb ridge cap turned 45° on the top's middle line (v5 S-F2); the hop
    //       slot's mouth a wall from the terrace's underside to RoofHigh + RailTall (v5 B-G4)
    //   E7  a kill volume under 1 m off every platform, stack and moving deck's edge (the chandeliers level, the carts at both
    //       docks, the pans up), nothing solid on the way down - or a lower floor that is walked on, reached on the feet
    //       (LandingImpact under LandingKnockdown: the climb landing under the apron, the terrace under V2's edges, the scale
    //       room under the balcony and a raised pan); the hop is a real pit slot; the chasm, the mint hall's pits and the board
    //       with every tile open covered by a kill volume (the board by its own); nothing solid in the pit but the walls; the
    //       deep vault's pictures under DressingTop, without colliders
    //   E8  a pawn swept or walking off the ledge's open edge falls into the kill volume (the hall's west wall the only thing it
    //       may touch on the way); every leaf lifted to PlateAngleMax leans toward the belt, its low edge on the belt's edge at
    //       the belt's height, and leaves a hole to the pit by its rail; every chandelier tipped to ChandelierAngleMax leans
    //       west, its middle line still at ChandelierTop (the gaps along it unchanged)
    //   E9  CP0..CP9 on RoyalVaultRules.Checkpoint*, numbered up along each way through (D12: fork 2's risky ones under its safe
    //       ones; none on fork 3's branches), their triggers over the floor they stand on or the Rules' boxes, each box centred
    //       on clear floor, every spot on its checkpoint's floor; the map test's Start
    //   E10 the built beats the Rules', every floor sample of E5 inside its Rules beat and every beat sampled, every checkpoint
    //       and spot and the whole climb face inside a beat; the progress path the Rules' route, each leg named by its beat,
    //       and every stretch of it with no floor under it (SectionValidator's rays) under 1.5 m or inside an IntendedGap;
    //       the one IntendedGap the chasm's, over its spine leg and no further
    //   E11 the machines spec v5 has, counted by kind (the chasm's IntendedGap too), every moving part an Obstacle on the
    //       clock (VaultMover, Spinner, VaultPlate, VaultTipDeck), the rolls' RollingSpawners the only ISectionParts, in the
    //       section's frame with their hole glows, no ISectionNetPart
    //   E12 no FinishZone
    //   E13 the corridor joins: every solid between the entry and the exit, nothing in either corridor's way, the floors level
    //       0.6 m in (Ground at the entry, ExitY at the exit)
    //   E14 every renderer and solid named "RV ", "Climb ", "Cue " or "Label ", every trigger a checkpoint, kill volume, knock,
    //       knock's let-through zone or face drawer's punch; no "RV placeholder" left
    //   E15 the cues where spec v5 puts them: the hammer patches over their zones (B-G1), the stamp bands under their dies' crush,
    //       the hop rings and the key lamps riding the piston rows, J1's lamps behind its landings, the chandelier, pan and
    //       tile rims riding their decks, the cart lamps behind their docks' lips, the door lamps 3 · 2 · 1 from the west over
    //       the opening and the countdowns beside it, the gold lips on the launch, the docks and the pan landings
    //   E16 face rays (RoyalClockTowerValidation's): the climb face can be held on its low plate, its drawer fronts and its high
    //       plate in every file, with no gap across or up it; V1's other faces, V2, the cabinet, a roof drawer, the crown
    //       chest, a face drawer's body (out), the hammer heads (drawn as their boxes, B-G5), the door leaves (parked and shut),
    //       the coin stacks' sides, the key's bit, the raised leaves, the rails, the walls, the chandelier and cart decks' and
    //       rims' sides, the stamps (down), the pans' columns (up), the balcony's face, the round door and its doorway and the
    //       board's walls cannot be
    // plus the section checks every section gets (SectionValidator.Run: the route's meant gaps lent IntendedGaps where the
    // builder has none - E10 fails for each), and no error logged while building. (R725's E15, the launch pad, went with the
    // pad.)
    //
    // Play (Validate > Royal Vault (Play), RunPlayBatch): the vault alone, its entry put on (100, 5, 200) and configured as slot
    // 5 before it wakes, its rolls' schedules starting StartLead before the frozen clock (-vaultRoundSeed N: a whole round
    // instead, which must have drawn the vault), at 120 Hz. After a second the shared clock is frozen at chosen times
    // (ObstacleClock.Use) and every part is read once it has stood there for three physics steps and two frames (PITFALLS #94):
    //   P1  every mover's pose equals RoyalVaultRules, each against its own index: the bars (BarCentre), the door leaves and
    //       their shoves (BulkheadLeafAngle about their hinges), the hammers (HammerAngle), the face drawers
    //       (ClimbDrawerFrontZ, never two out), the roof drawers (DrawerFaceX), the die (PressDieBottom), the leaves (PlateAngle),
    //       the pistons (TowerTop of row and lane), the key (KeyAngle, KeyBitX, KeyBitY), the chandeliers (ChandelierAngle), the
    //       carts (CartZ), the stamps (StampBottom), the pans (PanTop, their columns filling the holes), the balance beam (the
    //       pans' slope), the round door and its shove (DoorOpen, rolled as it travels), the tiles (BoardTileOpen about their
    //       hinges); the rolls where their RollingSchedule (the section's seed and the spawner's salt) has them
    //   P2  every moving part's one hit source with the Rules' numbers (PITFALLS #95) and none on the moving floors (pistons,
    //       chandeliers, carts, pans, the beam), the rolls' spawners set up as the Rules, every span on its device's line as
    //       wide as its sweep
    //   P3  the hammers in the same phase; at the bottom each head sweeps the walkway's whole width HammerAxleAbove -
    //       HammerOuter over it, moving -z; at HammerBodyHalfAngle its lowest corner is HammerBodyTop over the walkway at the
    //       edge of its zone (HammerZoneHalf - HammerBodyMargin)
    //   P4  the die and each stamp down meet every point across their floor at 0.5 m; up, the PressHeadroom under them is clear
    //   P5  one row of leaves flat at every sample, a lifted leaf leaning toward the belt; at a row's hold its low edges lie on
    //       the belt's edges and the holes by the rails open onto the pit; loose bodies put on the raised leaves slide onto
    //       the belt
    //   P6  the belts carry riders at BeltSpeed along their own axes (the bridge's +x, the strip's and the low path's +z)
    //   P7  the doors: the way between a door's leaves as the Rules swing them, never under a body's width at their closest,
    //       one half wide open while no leaf moves; probe characters standing in a parking quarter as its leaf reopens are
    //       never pinned against the leaf, the wall or the rail, nor flung
    //   P8  every cue shows its rule's state (by kind), the countdowns their words, the roll holes glow through their warnings,
    //       the slats follow BeltTravel along their belt's axis only, the gold cues stay lit
    //   P9  no error logged in Play
    //   P10 SectionValidator with the parts awake, at a frozen time that keeps every span's line clear (the bulkhead doors'
    //       leaves off their halves' middles, the roof drawers in, the die and the stamps up, no roll on a rolls' span) with
    //       the round door shut (its span rides the disc, R725's convention) and every board tile shut (the route crosses
    //       file e's tiles)
    //   P11 probe climbers on each file of the climb face, low, in and high in the band, are punched off by their own file's
    //       drawer during its out stroke (ClimbPunching) with ClimbPunchPush toward -z and ClimbPunchLift up, no knockdown,
    //       once, and land on their feet on the climb landing
    //   P12 probe characters under a falling stamp are crushed once by its own shell, knocked down and pushed out of its band
    //       toward the nearer side (dead centre -z), never pinned under it, against the line's walls, nor flung; one in a
    //       pocket is never stamped
    //   P13 under a pan up or down only its own column (no hole round it); raised, flush with the balcony, its step-off gap
    //       on the landing within the Rules'; a probe on a pan rides it up and steps off onto the balcony
    //   P14 the round door: shut, the disc fills the doorway; passable, a DoorPassWidth way DoorPassHeight over the floor is
    //       clear; it rolls without slipping; closing, its shove leads the rim; probes in the doorway as it closes are shoved
    //       out along -+z, never knocked down, pinned nor flung
    //   P15 a chandelier's deck wet exactly while steeper than ChandelierSlipAngle, its middle line at ChandelierTop at every
    //       tilt; loose bodies on a tipped deck slide off into the pit, never onto a neighbour, the terrace or the landing
    //   P16 the board: never more tiles away than the pattern opens, every point within 2 m of a shut tile or a fixed rank at
    //       every sample; a probe on a tile as it opens and one falling through a closing tile's hole reach the board's own
    //       kill volume, never batted out
    // with pictures of the vault from above and of each beat beside the report (-vaultNoCapture: none). The probe bodies of
    // P5, P7 and P11-P16 are stand-ins (a capsule each), not ragdolls: whether a pawn climbs, tops out, rides or is pinned is
    // the bots' to measure (RoyalVaultBotTest) and a person's to see.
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
        // R725's walking limits: the most the floor may change between samples 0.25 m apart (a stair's 0.25 m riser and a
        // little), and a seam between two floors that is no gap to jump.
        const float MaxStep = .31f, Seam = .1f;
        // The project's movement rules (spec v3 0, kept by v5): the steepest stair or walking slope, degrees; the widest gap a
        // way may ask a pawn to jump is SectionValidator's (Course01Validator.MaxRequiredGap).
        const double WalkingSlope = 19.5;
        static double MaxGap => Course01Validator.MaxRequiredGap;
        // Where the Play check puts the vault's entry (spec v2 5.4), and the frozen clock's first time (the Core tests' large
        // clock, so the movers are read at the scale a match's shared clock runs at).
        static readonly Vector3 PlayEntry = new Vector3(100f, 5f, 200f);
        const double T0 = 1762000003.25;
        // R927 (v5): the section's start clock in Play, StartLead before T0. A RollingSpawner writes every roll from the
        // section's start up to the clock (RollingSchedule.Advance): a start at scene time (about 1 s) and a frozen clock at
        // T0 would have it write some 900 million rolls in one physics step. StartLead also puts rolls on the gallery and the
        // ramp by T0.
        const double StartLead = 30;
        // P1, P5-P8, P15 and P16 read 70 times 0.23 s apart: 16 s, more than a cart's cycle and the round door's period, two
        // of the leaves', the pans' and every shorter cycle, five board patterns; the step falls on both halves of the cues'
        // 4 Hz blink. Nudge: half the gap of a finite difference.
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
            File.WriteAllText(Path.Combine(Folder, Report), "R927 royal vault, " + mode + " checks (" +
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
        // (Course01Validator.IsObstacle's rule, with the vault's movers; leaf decks count as floor).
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

        // How far across from its hinge line a door leaf's box reaches: the Rules' reach (its free end) plus the half of its
        // thickness that turns with it (the builder centres the thickness on the hinge line).
        static double LeafReach(int b, int side, double t) =>
            R.BulkheadLeafReach(b, side, t) + R.BulkheadLeafThick / 2 * Math.Cos(R.BulkheadLeafAngle(b, side, t) * Math.PI / 180);

        // The way across the low path between a door's two leaves, as the Rules swing them.
        static double DoorWay(int b, double t) => 2 * R.BulkheadHalfWidth - LeafReach(b, -1, t) - LeafReach(b, 1, t);

        // The first frozen time at or after T0 that lies `into` seconds into a cycle of `period` (RoyalVaultRules.Wrap's cycles).
        static double Next(double into, double period) => T0 + R.Wrap(into - T0, period);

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
                E6Caps();
                E7KillVolumes();
                E7Coverage();
                E8Sweeps();
                E8Leaves();
                E8Chandeliers();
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
            Log("Built: " + Count<Spinner>() + " spinners, " + Count<VaultMover>() + " movers, " + Count<VaultPlate>() + " leaves, " + Count<VaultTipDeck>() + " tipping decks, " +
                Count<VaultBeltSurface>() + " belts, " + Count<VaultPressWave>() + " press wave, " + Count<RollingSpawner>() + " roll spawners, " + Count<VaultCue>() + " cues, " +
                Count<VaultSlats>() + " slat drivers, " + Count<YardImpact>() + " knocks, " + Count<VaultDrawerPunch>() + " punches, " + Count<ObstacleSpan>() + " spans, " +
                Count<IntendedGap>() + " meant gaps, " + Count<CourseCheckpoint>() + " checkpoints, " + Count<KillVolume>() + " kill volumes, " + Count<Collider>() + " colliders, " +
                Count<Renderer>() + " renderers");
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
        // face's "Climb ..." parts - its two plates and a drawer front a file - which have none on them or above them.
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
            var wanted = new List<string> { N.ClimbFaceLow, N.ClimbFaceHigh };
            for (int k = 0; k < R.ClimbFiles; k++) wanted.Add(N.ClimbDrawerFront(k));
            foreach (var n in wanted) Check(NamedCollider(n) != null, "E3 no " + n);
            Check(climb == wanted.Count, "E3 " + climb + " \"Climb \" solids (" + wanted.Count + " wanted: the two plates and a drawer front a file)");
            Log("E3: " + solids + " solids, " + climb + " of them the climb face's");
        }

        // ------------------------------------------------------------------ E4 walkable tops

        static IEnumerable<string> WalkableTops()
        {
            foreach (var n in new[] { "RV entrance sill", N.Forecourt, N.LowBelt, N.LowPath, N.J1, N.J1Wing, N.Walkway, N.Landing, N.V1, N.V2, N.BridgeBelt, N.Court,
                                      N.StripBelt, N.Landing2, N.Gallery, N.Terrace, N.TerraceWest, N.MintLanding, N.RampTop, N.MintLine, N.ScaleRoom, N.Balcony,
                                      N.DoorSill, N.BoardRank(1), N.BoardRank(R.BoardRanks), N.Runout })
                yield return n;
            for (int k = 1; k <= R.TowerCount; k++)
                for (int side = -1; side <= 1; side += 2) yield return N.Coin(k, side);
        }

        // A moving part's root (a direct child of Content) and the decks it must carry: one solid CourseFloor, named `deck`.
        static void Deck(Transform root, string what, string deck, ref int decks)
        {
            if (root == null) { Check(false, "E4 no " + what); return; }
            var floors = root.GetComponentsInChildren<CourseFloor>(true).Where(f => f.GetComponent<Collider>() != null && !f.GetComponent<Collider>().isTrigger).ToList();
            Expect("E4 every moving floor carries its one deck (solid CourseFloor) before waking: the leaves, the piston rows, the chandeliers, the carts, the pans, the tiles",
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
            foreach (string stair in new[] { N.Stair1, N.Stair2 })
            {
                var slopes = content.GetComponentsInChildren<CourseFloor>(true).Where(f => f.sloped && f.name.StartsWith(stair + " ")).ToList();
                Check(slopes.Count == 1, "E4 " + stair + ": " + slopes.Count + " walking slopes (one wanted)");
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
            var plates = content.GetComponentsInChildren<VaultPlate>(true);
            int decks = 0;
            foreach (var plate in plates) Deck(plate.transform, Name(plate.transform), VaultPlate.DeckName, ref decks);
            Check(plates.Length == 2 * R.PlateCount, "E4 " + plates.Length + " leaves (" + 2 * R.PlateCount + " wanted)");
            // R927 (v5 3.1, 4.2-4.9): the moving floors of the piston rows, fork 3, the scale room and the board.
            for (int k = R.TowerPistonFirst; k <= R.TowerCount; k++)
                for (int side = -1; side <= 1; side += 2) Deck(content.Find(N.CoinPiston(k, side)), N.CoinPiston(k, side), N.Coin(k, side), ref decks);
            for (int k = 0; k < R.ChandelierZ.Length; k++) Deck(content.Find(N.Chandelier(k)), N.Chandelier(k), N.ChandelierDeck, ref decks);
            for (int track = 0; track < R.CartX0.Length; track++) Deck(content.Find(N.Cart(track)), N.Cart(track), N.CartDeck, ref decks);
            for (int p = 0; p < R.PanX.Length; p++) Deck(content.Find(N.Pan(p)), N.Pan(p), N.PanDeck, ref decks);
            for (int file = 1; file <= R.BoardFiles; file++)
                for (int rank = 2; rank < R.BoardRanks; rank++) Deck(content.Find(N.BoardTile(file, rank)), N.BoardTile(file, rank), N.BoardTileBox, ref decks);
            // No floor where none is meant: the drawer bodies' tops (too shallow to stand on), the face, the cabinet, the chest;
            // R927 (v5): the key's bit, the stamps' dies, the pans' columns, the carts' rims and their caps, the round door's disc.
            var none = new List<string> { N.Cabinet, N.Chest, N.ClimbFaceLow, N.ClimbFaceHigh, N.KeyBit, N.StampBox, N.PanColumn, N.CartRim + " W", N.CartRim + " E",
                                          N.Cap(N.CartRim + " W"), N.Cap(N.CartRim + " E"), N.VaultDoorDisc };
            for (int k = 0; k < R.ClimbFiles; k++) { none.Add(N.ClimbDrawerBody(k)); none.Add(N.ClimbDrawerFront(k)); }
            foreach (var n in none)
            {
                var found = Named(n);
                Check(found.Count > 0, "E4 no " + n);
                foreach (var t in found)
                    Expect("E4 no CourseFloor on the climb face, its drawers, the cabinet, the chest, the key's bit, the stamps, the pans' columns, the carts' rims or the round door",
                           t.GetComponent<CourseFloor>() == null, Name(t));
            }
            Log("E4: " + names.Count + " named tops, 2 stairs and the ramp, " + decks + " moving decks, " + none.Count + " parts that must not be floor");
        }

        // ------------------------------------------------------------------ E5 floor along the branches

        // A line a pawn walks (section frame, its points' y the floor it expects there): the gaps the Rules put along it (null:
        // none, only seams), how much the floor rises across each, and whether each must lie within the king's reach. R927 (v5):
        // `Slack`, how much wider than the Rules' round a gap may measure because a round deck's collider is the primitive's
        // 20-sided one (up to its sagitta at each round edge); `Pose`, a moving floor put in another pose for the walk (a cart at
        // the north dock, a pan up) and back.
        sealed class Branch
        {
            public string Name;
            public Vector3[] Points;
            public double[] Gaps, Slack;
            public double Lip;
            public bool KingReach;
            public Transform Pose;
            public Vector3 PoseMove;
            // The walk's sample spacing (m): finer where a meant gap is narrower than the usual 0.25 m, so no sample steps over it
            // (a raised pan's 0.2 m step-off gap on its middle line).
            public float Step = .25f;
        }

        // How far inside its round a 20-sided collider's side may lie: the primitive cylinder's sagitta, diameter d.
        static double Sagitta(double diameter) => diameter / 2 * (1 - Math.Cos(Math.PI / 20));

        // Row k's stack's sagitta if it rides a piston (a 20-sided collider), else 0.
        static double PistonSagitta(int k) => R.TowerMoves(k) ? Sagitta(R.TowerDiameter(k)) : 0;

        // The gap between a flat edge at z `edge` and a round deck at z `centre` (round `radius`), `off` metres off the deck's
        // middle line; and between two decks' rounds.
        static double FlatToRound(double edge, double centre, double radius, double off) => Math.Abs(centre - edge) - Math.Sqrt(Math.Max(0, radius * radius - off * off));

        static double RoundToRound(double a, double b, double radius, double off) => Math.Abs(b - a) - 2 * Math.Sqrt(Math.Max(0, radius * radius - off * off));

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

        static List<Branch> Branches()
        {
            var list = new List<Branch>();
            double lane = R.TowerLaneX, ground = R.Ground, gallery = R.Gallery;
            // Fork 1, risky: each lane on its line and half a metre either side of it (the Core test's king lines), the forecourt
            // to J1; every gap where the Rules put it (the forecourt's edge, row to row, J1's edge) and within the king's reach.
            foreach (int side in new[] { -1, 1 })
                foreach (double off in new[] { -.5, 0, .5 })
                {
                    double x = side * lane + off, d = Math.Abs(off);
                    var gaps = new List<double> { R.EdgeGapOffLine(1, d) };
                    for (int k = 1; k < R.TowerCount; k++) gaps.Add(R.TowerGapOffLine(k, d));
                    gaps.Add(R.EdgeGapOffLine(R.TowerCount, d));
                    // The pistons' stacks (rows TowerMoves) are YardKit cylinders, a 20-sided collider each; the still rows' are
                    // CourseBuilder's round ones: a gap beside a piston's stack may be up to its sagitta wider.
                    var slack = new List<double> { PistonSagitta(1) };
                    for (int k = 1; k < R.TowerCount; k++) slack.Add(PistonSagitta(k) + PistonSagitta(k + 1));
                    slack.Add(PistonSagitta(R.TowerCount));
                    list.Add(new Branch
                    {
                        Name = "coins x " + F(x), Gaps = gaps.ToArray(), Slack = slack.ToArray(), Lip = R.TowerStep, KingReach = true,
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
                        Name = "coin take-off x " + F(x), Gaps = new[] { R.EdgeGapOffLine(1, takeoff) }, Lip = R.TowerStep, KingReach = true,
                        Points = new[] { P(x, ground, R.ForecourtZ1 - 2), P(x, ground, R.TowerFieldZ0), P(x, R.TowerTop(1), R.TowerZ(1)) },
                    });
                    x = side * lane + way * landing;
                    list.Add(new Branch
                    {
                        Name = "coin landing x " + F(x), Gaps = new[] { R.EdgeGapOffLine(R.TowerCount, landing) }, Lip = R.TowerStep, KingReach = true,
                        Points = new[] { P(x, R.TowerTop(R.TowerCount), R.TowerZ(R.TowerCount)), P(x, gallery, R.TowerFieldZ1), P(x, gallery, R.TowerFieldZ1 + 2) },
                    });
                }
            // Fork 1, safe: from the forecourt into the low path on its middle line, its halves' middles and near its sides, past
            // the bars and doors (movers, looked past), up stair 1 onto J1's wing and east onto J1.
            double wingZ = (R.WingZ0 + R.WingZ1) / 2, quarter = R.BulkheadHalfWidth / 2;
            foreach (double x in new[] { R.LowPathX0 + .5, R.LowPathX - quarter, R.LowPathX, R.LowPathX + quarter, R.LowPathX1 - .5 })
                list.Add(Line("low path x " + F(x), P(x, ground, R.ForecourtZ1 - 4), P(x, ground, R.LowPathZ1), P(x, gallery, R.Stair1Z1), P(x, gallery, wingZ),
                              P(R.J1X0 + 2, gallery, wingZ)));
            // J1 to both mouths, then the risky branch: the walkway under the hammers to the climb face's foot ...
            double mouthZ = (R.BridgeZ0 + R.BridgeZ1) / 2;
            list.Add(Line("J1, coin landing to the walkway", P(lane, gallery, R.J1Z0 + .6), P(R.HammerAxleX, gallery, R.WalkZ0 + .5)));
            list.Add(Line("J1, coin landing to the bridge", P(lane, gallery, R.J1Z0 + .6), P(R.J1X1 + .5, gallery, mouthZ)));
            list.Add(Line("J1, stair 1 to the bridge", P(R.LowPathX, gallery, wingZ), P(R.J1X1 + .5, gallery, mouthZ)));
            foreach (double x in new[] { R.WalkX0 + .5, R.HammerAxleX, R.WalkX1 - .5 })
                list.Add(Line("walkway x " + F(x), P(x, gallery, R.J1Z0 + 2), P(x, gallery, R.WalkZ0), P(x, gallery, R.LandingZ1 - .4)));
            // ... and from the climb's top: the apron, the ledge, the hop (the one meant gap) and V2 to the drop opening.
            foreach (double x in new[] { R.ShelfX0 + .5, R.ShelfX, R.ShelfX1 - .5 })
                list.Add(new Branch
                {
                    Name = "roof x " + F(x), Gaps = new[] { R.HopZ1 - R.HopZ0 }, Lip = R.RoofHigh - R.Roof,
                    Points = new[] { P(x, R.Roof, R.V1Z0 + .5), P(x, R.Roof, R.HopZ0), P(x, R.RoofHigh, R.HopZ1), P(x, R.RoofHigh, R.V2Z1 - .2) },
                });
            double apronZ = (R.V1Z0 + R.ApronZ1) / 2;
            list.Add(Line("apron", P(R.V1X0 + .5, R.Roof, apronZ), P(R.V1X1 - .5, R.Roof, apronZ)));
            // Fork 2, safe: over the bridge, through the court, along the strip's rows, its belt and its leaves' outer lines onto
            // landing 2; c4: from landing 2 up stair 2 (x Stair2X0..X1, against the hall's east wall) along the east gallery
            // onto the terrace's east part.
            foreach (double z in new[] { R.BridgeZ0 + .5, mouthZ, R.BridgeZ1 - .5 })
                list.Add(Line("bridge z " + F(z), P(R.J1X1 - 2, gallery, z), P(R.CourtX0 + 1, gallery, z)));
            foreach (double x in new[] { R.StripX0 + .5, R.StripRowX(0), (R.StripBeltX0 + R.StripBeltX1) / 2, R.StripRowX(1), R.StripX1 - .5 })
                list.Add(Line("court, strip and landing 2 x " + F(x), P(x, gallery, R.CourtZ0 + 1), P(x, gallery, R.Landing2Z1 - .5)));
            foreach (double x in new[] { R.Stair2X0 + .5, (R.Stair2X0 + R.Stair2X1) / 2, R.Stair2X1 - .5 })
                list.Add(Line("stair 2, the east gallery and the terrace x " + F(x), P(x, gallery, R.Landing2Z0 + .5), P(x, gallery, R.Stair2Z0), P(x, R.Terrace, R.Stair2Z1),
                              P(x, R.Terrace, R.GalleryZ1), P(x, R.Terrace, R.TerraceZ1 - .5)));
            // The merge (CP7) and fork 3's start: from under the drop to the chandeliers' launch lip, from the gallery's top to
            // both cart docks, and along the terrace's north edge from its west rail to its east one.
            double edge = R.TerraceZ1 - .5, galleryX = (R.Stair2X0 + R.Stair2X1) / 2;
            list.Add(Line("drop landing to the launch lip", P((R.DropX0 + R.DropX1) / 2, R.Terrace, R.V2Z1 + .6), P(R.CheckpointX[7], R.Terrace, R.CheckpointZ[7]),
                          P(R.ChandelierX, R.Terrace, edge)));
            for (int track = 0; track < R.CartX0.Length; track++)
                list.Add(Line("the gallery's top to cart dock " + (track == 0 ? "A" : "B"), P(galleryX, R.Terrace, R.GalleryZ1 + .5), P(R.CartX(track), R.Terrace, edge)));
            list.Add(Line("the terrace along its north edge", P(R.TerraceWestX0 + .5, R.Terrace, edge), P(R.TerraceX1 - .5, R.Terrace, edge)));

            // Fork 3, risky (v5 4.2): from the launch lip over the three chandeliers (level) onto the mint landing, on their
            // middle line and half a metre either side of it: four gaps, each the Rules' round off that line, all level.
            double r = R.ChandelierDiameter / 2, round = Sagitta(R.ChandelierDiameter);
            foreach (double off in new[] { -.5, 0, .5 })
            {
                double d = Math.Abs(off), x = R.ChandelierX + off;
                var gaps = new List<double> { FlatToRound(R.TerraceZ1, R.ChandelierZ[0], r, d) };
                var slack = new List<double> { round };
                for (int k = 1; k < R.ChandelierZ.Length; k++) { gaps.Add(RoundToRound(R.ChandelierZ[k - 1], R.ChandelierZ[k], r, d)); slack.Add(2 * round); }
                gaps.Add(FlatToRound(R.MintLandingZ0, R.ChandelierZ[R.ChandelierZ.Length - 1], r, d));
                slack.Add(round);
                list.Add(new Branch
                {
                    Name = "the chandeliers x " + F(x), Gaps = gaps.ToArray(), Slack = slack.ToArray(), Lip = 0,
                    Points = new[] { P(x, R.Terrace, R.TerraceZ1 - 1), P(x, R.ChandelierTop, R.MintLandingZ0 + 1) },
                });
            }
            // Fork 3, safe (v5 4.3): onto each cart at the south dock from the terrace, off it at the north dock onto the mint
            // landing (the cart put there): flush both ways, on its middle line and half a metre inside its rims.
            for (int track = 0; track < R.CartX0.Length; track++)
                foreach (double off in new[] { -.5, 0, .5 })
                {
                    double x = R.CartX(track) + off;
                    string cart = (track == 0 ? "A" : "B") + " x " + F(x);
                    list.Add(Line("the terrace onto cart " + cart + " (docked south)", P(x, R.Terrace, R.TerraceZ1 - 1), P(x, R.CartTop, R.CartSouthZ0 + R.CartLong - .3)));
                    var north = Line("cart " + cart + " (docked north) onto the mint landing", P(x, R.CartTop, R.CartNorthZ0 + .3), P(x, R.Terrace, R.MintLandingZ0 + 1));
                    north.Pose = content.Find(N.Cart(track));
                    north.PoseMove = P(0, 0, R.CartTravel);
                    list.Add(north);
                }
            // The mint (v5 4.4-4.6): across the mint landing, up the coin chute ramp (its three lanes' middles), over its top
            // landing and along the minting line (the dies up, looked past) to the scale room's south strip; along the landing.
            foreach (double x in new[] { R.RampX0 + .5, (R.RampX0 + R.RampX1) / 2, R.RampX1 - .5 })
                list.Add(Line("the mint landing, the ramp and the minting line x " + F(x), P(x, R.Terrace, R.MintLandingZ0 + 1), P(x, R.Terrace, R.RampZ0), P(x, R.Mint, R.RampZ1),
                              P(x, R.Mint, R.MintLineZ1), P(x, R.Mint, R.ScaleRoomZ0 + 1.2)));
            list.Add(Line("the mint landing along its middle", P(R.MintLandingX0 + .5, R.Terrace, (R.MintLandingZ0 + R.MintLandingZ1) / 2),
                          P(R.MintLandingX1 - .5, R.Terrace, (R.MintLandingZ0 + R.MintLandingZ1) / 2)));
            // The scale room (v5 4.7): onto each pan down (a 0.25 m step up through its hole's rim, the pawn's step-up), on its line and a metre either
            // side; off each pan up onto the balcony through its landing, the step-off gap the Rules' round there; between the
            // pans to the room's north strip.
            double pr = R.PanDiameter / 2, panRound = Sagitta(R.PanDiameter);
            for (int p = 0; p < R.PanX.Length; p++)
                foreach (double off in new[] { -1.0, 0, 1.0 })
                {
                    double x = R.PanX[p] + off;
                    string pan = (p == 0 ? "A" : "B") + " x " + F(x);
                    list.Add(Line("the scale room onto pan " + pan + " (down)", P(x, R.Mint, R.ScaleRoomZ0 + .3), P(x, R.PanDownTop, R.PanZ)));
                    list.Add(new Branch
                    {
                        Name = "pan " + pan + " (up) onto the balcony", Gaps = new[] { R.BalconyZ0 - R.PanZ - Math.Sqrt(pr * pr - off * off) }, Slack = new[] { panRound },
                        Lip = 0, Points = new[] { P(x, R.PanUpTop, R.PanZ), P(x, R.Finale, R.BalconyZ0 + 1) }, Pose = content.Find(N.Pan(p)),
                        PoseMove = P(0, R.PanUpTop - R.PanDownTop, 0), Step = .05f,
                    });
                }
            list.Add(Line("the scale room between the pans", P(0, R.Mint, R.ScaleRoomZ0 + .3), P(0, R.Mint, R.ScaleRoomZ1 - .1)));
            // The finale (v5 4.8-4.10): over the balcony, through the round door's opening on its sill's middle (the disc, shut,
            // looked past), along every file's middle over the board (its tiles shut; the lines between files lie on the tiles'
            // seams) onto the runout, and up the runout to the exit.
            foreach (double x in new[] { -.25, 0, .25 })
                list.Add(Line("the balcony through the round door x " + F(x), P(x, R.Finale, R.BalconyZ0 + .5), P(x, R.Finale, R.DoorWallZ0), P(x, R.Finale, R.BoardZ0 + .5)));
            for (int file = 1; file <= R.BoardFiles; file++)
                list.Add(Line("the board's file " + (char)('a' + file - 1), P(R.BoardSquareX(file), R.Finale, R.BoardZ0 + .2), P(R.BoardSquareX(file), R.Finale, R.RunoutZ0 + 1)));
            foreach (double x in new[] { -R.RunoutHalf + .5, R.ExitX, R.RunoutHalf - .5 })
                list.Add(Line("the runout x " + F(x), P(x, R.Finale, R.RunoutZ0 + .3), P(x, R.ExitY, R.ExitZ - .2)));
            return list;
        }

        // What a branch point stands over: 1 a floor (CourseFloor), 0 nothing within 1.6 m under it, 2 something else first.
        static int Ground(Vector3 p, out float y, out string what)
        {
            y = float.NaN;
            what = null;
            if (!Down(new Vector3(p.x, p.y + 1.6f, p.z), 3.2f, out var hit)) return 0;
            y = L(hit.point).y;
            if (hit.collider.GetComponent<CourseFloor>() != null) return 1;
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

        static void E5Branches()
        {
            floorSamples.Clear();
            foreach (var branch in Branches())
            {
                if (branch.PoseMove != Vector3.zero && branch.Pose == null) { Check(false, "E5 " + branch.Name + ": its moving floor is not built"); continue; }
                if (branch.Pose != null) Posed(branch.Pose, branch.PoseMove, Quaternion.identity, () => E5Branch(branch));
                else E5Branch(branch);
            }
        }

        static void E5Branch(Branch branch)
        {
            {
                var spots = Walk(branch);
                var gaps = new List<Gap>();
                int floors = 0, wrong = 0, last = -1;
                float step = 0f;
                string firstWrong = null, stepAt = "";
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
                    if (last >= 0 && last == i - 1)
                    {
                        float d = Mathf.Abs(s.Y - spots[last].Y);
                        if (d > step) { step = d; stepAt = V(s.At); }
                    }
                    else if (last >= 0)
                    {
                        Vector3 from = Refine(spots[last].At, spots[last + 1].At), to = Refine(s.At, spots[i - 1].At);
                        gaps.Add(new Gap { Width = Flat(to - from).magnitude, Lip = Mathf.Abs(s.Y - spots[last].Y), From = from, To = to });
                    }
                    last = i;
                }
                var real = gaps.Where(g => g.Width > Seam).ToList();
                Check(wrong == 0, "E5 " + branch.Name + ": " + wrong + " point(s) over something that is not floor, the first " + firstWrong);
                Check(spots.Count > 0 && spots[0].Kind == 1 && spots[spots.Count - 1].Kind == 1, "E5 " + branch.Name + ": does not start and end on floor");
                Check(step <= MaxStep, "E5 " + branch.Name + ": a step of " + F(step) + " m at " + stepAt);
                string list = string.Join(", ", real.Select(g => F(g.Width) + " m from " + V(g.From)));
                if (branch.Gaps == null)
                    Check(real.Count == 0, "E5 " + branch.Name + ": gaps where none is meant (only seams under " + F(Seam) + " m): " + list);
                else
                {
                    Check(real.Count == branch.Gaps.Length, "E5 " + branch.Name + ": " + real.Count + " gap(s) (" + branch.Gaps.Length + " meant): " + list);
                    for (int i = 0; i < Math.Min(real.Count, branch.Gaps.Length); i++)
                    {
                        string at = branch.Name + " gap " + (i + 1) + " from " + V(real[i].From) + ", " + F(real[i].Width) + " m (the Rules " + F(branch.Gaps[i]) + ")";
                        // A round deck's 20-sided collider lies up to its sagitta inside the Rules' round: the gap may be that much wider.
                        double slack = branch.Slack != null && i < branch.Slack.Length ? branch.Slack[i] : 0, off = real[i].Width - branch.Gaps[i];
                        Measure("E5 every meant gap as wide as the Rules have it (0.03 m; a round deck's 20-sided collider allowed for)",
                                off < 0 ? -off : Math.Max(0, off - slack), .03, at);
                        Measure("E5 every meant gap's lip as the Rules have it (0.05 m)", Math.Abs(real[i].Lip - branch.Lip), .05, at + ", lip " + F(real[i].Lip) + " m");
                    }
                }
                foreach (var g in real) Measure("E5 every gap on a walking line within the 1.5 m gap rule", g.Width, MaxGap, branch.Name + " from " + V(g.From));
                if (branch.KingReach)
                    foreach (var g in real) Measure("E5 every coin gap within the king's reach (KingReach)", g.Width, R.KingReach, branch.Name + " from " + V(g.From));
                Log("E5 " + branch.Name + ": " + spots.Count + " points, " + floors + " on floor, " + real.Count + " gap(s)" + (real.Count > 0 ? " (" + string.Join(", ", real.Select(g => F(g.Width))) + " m)" : "") +
                    ", " + (gaps.Count - real.Count) + " seam(s), largest step " + F(step) + " m" + (branch.Pose != null ? " (" + Name(branch.Pose) + " moved " + V(branch.PoseMove) + ")" : ""));
            }
        }

        // The drop (spec v3 2.7): off the opening's whole width the first floor down is the terrace's, RoofHigh - Terrace down
        // (under LandingKnockdown at RoyalVaultRules.LandingImpact: the Core test's).
        static void E5Drop()
        {
            int points = 0;
            for (double x = R.DropX0 + .25; x <= R.DropX1 - .25 + 1e-6; x += .5)
            {
                points++;
                var from = P(x, R.RoofHigh + .5, R.V2Z1 + .3);
                bool hit = Down(from, (float)(R.RoofHigh - R.Terrace) + 2f, out var h);
                string at = "x " + F(x) + (hit ? ": " + Name(h.collider.transform) + " at y " + F(L(h.point).y) : ": nothing");
                Expect("E5 off the drop opening the terrace's floor first", hit && h.collider.name == N.TerraceWest, at);
                if (hit) Measure("E5 off the drop opening the terrace RoofHigh - Terrace down (0.03 m)", Math.Abs(L(h.point).y - R.Terrace), .03, at);
            }
            Log("E5 drop: " + points + " points off the opening (x " + F(R.DropX0) + ".." + F(R.DropX1) + "), " + F(R.RoofHigh - R.Terrace) + " m down to the terrace");
        }

        // ------------------------------------------------------------------ E6, E7 the pit's edges

        // A platform's edge: a line along x (a north or south edge, at z `At`) or along z (west or east, at x `At`) from `From` to
        // `To`, on a top at `Top`, `Out` the sign of the way off it; `Open` holds pairs of along-coordinates meant to stay open.
        // R927 (v5): `TopTo`, the top at `To` when the edge runs up a walking slope (the coin chute ramp's sides; NaN: level);
        // `Always`, railed even where other floor lies within reach under it (J1's west edge over stair 1, v5 B-G3).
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

        // The leaves' decks of one row (0 west, 1 east), together: the strip's outer edge on that side.
        static bool DeckRow(int row, out Bounds all)
        {
            all = new Bounds();
            bool any = false;
            foreach (var plate in content.GetComponentsInChildren<VaultPlate>(true))
            {
                if (Nearest(R.PlateHingeX, L(plate.transform.position).x) != row || plate.Deck == null) continue;
                var b = SectionBox(plate.Deck);
                if (!any) all = b;
                else all.Encapsulate(b);
                any = true;
            }
            return any;
        }

        // The regroup platforms' edges over the pit and their openings (spec v3 2, c4, spec v5 4): the forecourt's take-offs and
        // the low path, the low path's belt and floor, J1's coin landings, walkway mouth and bridge mouth (its west edge over
        // stair 1 railed even over the stair: B-G3), the apron's railed east edge, V2's drop opening, the bridge, the court
        // (open for the bridge), the strip's rails, landing 2 (open for the strip and stair 2), the east gallery, the terrace's
        // two parts (open for the gallery, the launch lip and the cart docks), the mint landing (open for the ramp; its south
        // edge is the chasm's, PitEdges), the ramp's sides up its slope, its top landing, the minting line, the scale room (its
        // south edge beside the line's walls), the balcony (open for the pans' landings), the board's sides and the runout.
        static List<Edge> RailedEdges()
        {
            var list = new List<Edge>();
            double lane = R.TowerLaneX, takeoff = R.TowerTakeoffHalf, landing = R.J1LandingHalf;
            if (Platform(N.Forecourt, out var forecourt))
            {
                list.Add(North("forecourt", forecourt, R.ForecourtX0, R.LowPathX1, -lane - takeoff, -lane + takeoff, lane - takeoff, lane + takeoff));
                list.Add(East("forecourt", forecourt));
            }
            if (Platform(N.LowBelt, out var lowBelt)) list.Add(East("low path belt", lowBelt));
            if (Platform(N.LowPath, out var low)) list.Add(East("low path", low));
            if (Platform(N.J1, out var j1))
            {
                list.Add(South("J1", j1, -lane - landing, -lane + landing, lane - landing, lane + landing));
                list.Add(North("J1", j1, R.WalkX0, R.WalkX1));
                list.Add(East("J1", j1, R.BridgeZ0, R.BridgeZ1));
                list.Add(West("J1", j1));
                var overStair = Stretch("J1 W over stair 1 (B-G3)", false, R.J1X0, R.J1Z0, R.WingZ0, R.Gallery, -1);
                overStair.Always = true;
                list.Add(overStair);
            }
            if (Platform(N.J1Wing, out var wing)) list.Add(North("J1 wing", wing));
            list.Add(Stretch("apron E", false, R.V1X1, R.V1Z0, R.ApronZ1, R.Roof, 1));
            if (Platform(N.V2, out var v2)) { list.Add(North("V2", v2, R.DropX0, R.DropX1)); list.Add(East("V2", v2)); }
            if (Platform(N.BridgeBelt, out var bridge)) { list.Add(South("bridge", bridge)); list.Add(North("bridge", bridge)); }
            if (Platform(N.Court, out var court))
            {
                list.Add(West("court", court, R.BridgeZ0, R.BridgeZ1));
                list.Add(East("court", court));
                list.Add(South("court", court));
            }
            if (DeckRow(0, out var west)) list.Add(West("strip", west));
            if (DeckRow(1, out var east)) list.Add(East("strip", east));
            if (Platform(N.Landing2, out var landing2))
            {
                list.Add(West("landing 2", landing2));
                list.Add(East("landing 2", landing2));
                list.Add(South("landing 2", landing2, R.StripX0, R.StripX1));
                list.Add(North("landing 2", landing2, R.Stair2X0, R.Stair2X1));
            }
            if (Platform(N.Gallery, out var gallery)) { list.Add(West("east gallery", gallery)); list.Add(East("east gallery", gallery)); }
            if (Platform(N.Terrace, out var terrace))
            {
                list.Add(South("terrace", terrace, R.Stair2X0, R.Stair2X1));
                list.Add(East("terrace", terrace));
                var docks = new List<double>();
                for (int track = 0; track < R.CartX0.Length; track++) { docks.Add(R.CartX0[track]); docks.Add(R.CartX1[track]); }
                list.Add(North("terrace", terrace, docks.ToArray()));
            }
            if (Platform(N.TerraceWest, out var terraceWest))
            {
                list.Add(West("terrace west", terraceWest));
                list.Add(North("terrace west", terraceWest, R.ChandelierLipX0, R.ChandelierLipX1));
                list.Add(South("terrace west", terraceWest));
                list.Add(Stretch("terrace west E (the notch)", false, R.TerraceX0, R.TerraceWestZ0, R.TerraceZ0, R.Terrace, 1));
            }
            if (Platform(N.MintLanding, out var mintLanding))
            {
                list.Add(West("mint landing", mintLanding));
                list.Add(East("mint landing", mintLanding));
                list.Add(North("mint landing", mintLanding, R.RampX0, R.RampX1));
            }
            foreach (int side in new[] { -1, 1 })
                list.Add(new Edge
                {
                    Name = "coin chute ramp " + (side < 0 ? "W" : "E"), AlongX = false, At = (float)(side < 0 ? R.RampX0 : R.RampX1), From = (float)R.RampZ0,
                    To = (float)R.RampZ1, Top = (float)R.Terrace, TopTo = (float)R.Mint, Out = side,
                });
            if (Platform(N.RampTop, out var rampTop))
            {
                list.Add(South("ramp top", rampTop, R.RampX0, R.RampX1));
                list.Add(West("ramp top", rampTop));
                list.Add(East("ramp top", rampTop));
            }
            if (Platform(N.MintLine, out var line)) { list.Add(West("minting line", line)); list.Add(East("minting line", line)); }
            // The scale room's floor is many pieces round the holes (some reaching under the balcony): its edges the Rules'.
            list.Add(Stretch("scale room S", true, R.ScaleRoomZ0, R.ScaleRoomX0, R.ScaleRoomX1, R.Mint, -1));
            list.Add(Stretch("scale room W", false, R.ScaleRoomX0, R.ScaleRoomZ0, R.ScaleRoomZ1, R.Mint, -1));
            list.Add(Stretch("scale room E", false, R.ScaleRoomX1, R.ScaleRoomZ0, R.ScaleRoomZ1, R.Mint, 1));
            if (Platform(N.Balcony, out var balcony))
            {
                var landings = new List<double>();
                foreach (double x in R.PanX) { landings.Add(x - R.PanLandingHalf); landings.Add(x + R.PanLandingHalf); }
                list.Add(South("balcony", balcony, landings.ToArray()));
                list.Add(West("balcony", balcony));
                list.Add(East("balcony", balcony));
            }
            list.Add(Stretch("board W", false, R.BoardX0, R.BoardZ0, R.BoardZ1, R.Finale, -1));
            list.Add(Stretch("board E", false, R.BoardX1, R.BoardZ0, R.BoardZ1, R.Finale, 1));
            if (Platform(N.Runout, out var runout)) { list.Add(West("runout", runout)); list.Add(East("runout", runout)); }
            return list;
        }

        // Every platform edge a pawn can fall off (the coin stacks and the moving decks are walked round separately): the railed
        // ones, the walkway's and the landing's sides (unrailed, D4's walkway), the apron's south edge (where the climb tops
        // out, over the landing in the middle), V1's and V2's open west edges (the roof drawers sweep off there), the mint
        // landing's south edge over the chasm (open for fork 3's landings).
        static List<Edge> PitEdges()
        {
            var list = RailedEdges();
            if (Platform(N.Walkway, out var walk)) { list.Add(West("walkway", walk)); list.Add(East("walkway", walk)); }
            if (Platform(N.Landing, out var landing)) { list.Add(West("climb landing", landing)); list.Add(East("climb landing", landing)); }
            list.Add(Stretch("apron S", true, R.V1Z0, R.V1X0, R.V1X1, R.Roof, -1));
            list.Add(Stretch("V1 W (apron and ledge)", false, R.V1X0, R.V1Z0, R.V1Z1, R.Roof, -1));
            if (Platform(N.V2, out var v2)) list.Add(West("V2", v2));
            if (Platform(N.MintLanding, out var mintLanding)) list.Add(South("mint landing (the chasm)", mintLanding));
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
        // a stack, a wall), 3 a walkable floor (CourseFloor) further down, `drop` metres under the top (the terrace under V2's
        // railed edges, the climb landing under the apron), 2 something else solid further down before any kill volume, or no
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

        // R927 (v5 S-F2): every rail - and the V2 parapets, the hop slot's wall and the carts' rims - wears one NoClimb ridge cap:
        // a square bar turned 45 degrees about the rail's long axis (along its slope on a stair or the ramp), on the middle line
        // of its top, as long as it, so no rail top is a flat path. A rail's cap is RailCapSide a side; a rim's is the builder's,
        // as long as its half diagonal covers the rim's top. (B-G4) the hop slot's mouth a wall from the terrace's underside to
        // RoofHigh + RailTall, its top capped, nothing else in the slot.
        static void E6Caps()
        {
            var rails = content.GetComponentsInChildren<BoxCollider>(true)
                               .Where(c => !c.isTrigger && !c.name.EndsWith(" cap") && (c.name.StartsWith("RV rail ") || c.name == N.SlotWall || c.name.StartsWith(N.CartRim + " ")))
                               .ToList();
            var caps = content.GetComponentsInChildren<BoxCollider>(true).Where(c => c.name.EndsWith(" cap")).ToList();
            int capped = 0;
            foreach (var rail in rails)
            {
                string who = Name(rail.transform);
                var mine = caps.Where(c => c.name == N.Cap(rail.name) && c.transform.parent == rail.transform.parent).ToList();
                Expect("E6 every rail, parapet, the hop slot's wall and every cart rim wears one ridge cap (S-F2)", mine.Count == 1, who + ": " + mine.Count + " caps");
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
                float side0 = c.Along(capShort), side1 = c.Along(3 - capLong - capShort), thick = r.Along(railLong == 0 ? 2 : 0);
                if (rail.name.StartsWith(N.CartRim + " "))
                    Measure("E6 a cart rim's cap covers its top's corners (its half diagonal at least half the rim's thickness)", thick / 2 - Mathf.Min(side0, side1) * Mathf.Sqrt(2f) / 2, 0, who);
                else
                    Measure("E6 every rail's ridge cap RailCapSide a side (0.005 m)", Math.Max(Math.Abs(side0 - R.RailCapSide), Math.Abs(side1 - R.RailCapSide)), .005, who);
            }
            foreach (var cap in caps)
                Expect("E6 every ridge cap belongs to a rail", rails.Any(r => N.Cap(r.name) == cap.name && r.transform.parent == cap.transform.parent), Name(cap.transform));
            // B-G4.
            var slot = NamedCollider(N.SlotWall);
            var terraceWest = NamedCollider(N.TerraceWest);
            Check(slot != null, "E6 no " + N.SlotWall);
            if (slot != null && terraceWest != null)
            {
                Bounds s = SectionBox(slot), under = SectionBox(terraceWest);
                Measure("E6 the hop slot's mouth walled from the terrace's underside to RoofHigh + RailTall across HopZ0..HopZ1 (0.02 m, B-G4)",
                        Math.Max(Math.Max(Math.Abs(s.min.y - under.min.y), Math.Abs(s.max.y - (R.RoofHigh + R.RailTall))),
                                 Math.Max(Math.Max(Math.Abs(s.min.z - R.HopZ0), Math.Abs(s.max.z - R.HopZ1)), Math.Max(Math.Abs(s.min.x - R.V1X1), Math.Abs(s.max.x - (R.V1X1 + R.RailThick))))),
                        .02, N.SlotWall + " " + V(s.min) + ".." + V(s.max));
                var inSlot = Solids(P((R.V1X0 + R.V1X1) / 2, (R.KillY1 + R.RoofHigh + 2) / 2, (R.HopZ0 + R.HopZ1) / 2),
                                    P((R.V1X1 - R.V1X0) / 2 - .05, (R.RoofHigh + 2 - R.KillY1) / 2, (R.HopZ1 - R.HopZ0) / 2 - .05));
                Check(inSlot.Count == 0, "E6 solids inside the hop slot (B-G4: no flat top in it): " + string.Join(", ", inSlot));
            }
            Log("E6 caps: " + rails.Count + " rails, parapets, walls and rims, " + capped + " capped, " + caps.Count + " caps");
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
                    if (kind == 3)
                    {
                        // Off it onto a lower floor that is walked on: on its feet (RoyalVaultRules.LandingImpact, the Core test's).
                        lower++;
                        Measure("E7 a fall off an edge onto a lower floor lands on its feet (LandingImpact under LandingKnockdown)", R.LandingImpact(drop), R.LandingKnockdown,
                                edge.Name + " at " + V(p) + ": " + what, " m/s");
                        continue;
                    }
                    pit++;
                    Expect("E7 a kill volume under 1 m off every platform edge", kind == 0, edge.Name + " at " + V(p) + ": " + what);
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
            // R927 (v5): round each moving deck as off a stack - the chandeliers (level), the carts at both docks, the pans up -
            // at its top, 1 m out: the pit (or a lower floor walked on, landed on the feet), never a solid on the way down.
            var decks = new List<KeyValuePair<string, Collider>>();
            for (int k = 0; k < R.ChandelierZ.Length; k++)
            {
                var tip = content.Find(N.Chandelier(k));
                var deck = tip != null ? tip.GetComponent<VaultTipDeck>() : null;
                if (deck != null && deck.Deck != null) decks.Add(new KeyValuePair<string, Collider>(N.Chandelier(k), deck.Deck));
            }
            int moving = 0;
            foreach (var d in decks) moving += RoundDeck(d.Key, d.Value, ref pit, ref beside, ref lower);
            for (int track = 0; track < R.CartX0.Length; track++)
            {
                var cart = content.Find(N.Cart(track));
                var deck = cart != null ? Part(cart, N.CartDeck) : null;
                if (deck == null) { Check(false, "E7 no " + N.Cart(track) + " deck"); continue; }
                string name = N.Cart(track);
                moving += CartDeck(name + " (docked south)", deck, ref pit, ref beside, ref lower);
                Posed(cart, P(0, 0, R.CartTravel), Quaternion.identity, () => moving += CartDeck(name + " (docked north)", deck, ref pit, ref beside, ref lower));
            }
            for (int p = 0; p < R.PanX.Length; p++)
            {
                var pan = content.Find(N.Pan(p));
                var deck = pan != null ? Part(pan, N.PanDeck) : null;
                if (deck == null) { Check(false, "E7 no " + N.Pan(p) + " deck"); continue; }
                string name = N.Pan(p) + " (up)";
                Posed(pan, P(0, R.PanUpTop - R.PanDownTop, 0), Quaternion.identity, () => moving += RoundDeck(name, deck, ref pit, ref beside, ref lower));
            }
            // The hop is a real pit slot (spec v3 2.7): straight down its middle line, only the kill volume.
            int slot = 0;
            for (double x = R.V1X0 + .3; x <= R.V1X1 - .3 + 1e-6; x += .5)
            {
                slot++;
                var p = P(x, R.Roof, (R.HopZ0 + R.HopZ1) / 2);
                Expect("E7 the hop a pit slot down to the kill volume", Beyond(p, out string what) == 0, V(p) + ": " + (what ?? "beside something"));
            }
            // Nothing solid in the pit but the walls - the hall's, the mint hall's, the door wall's foot, the board's shaft and the
            // runout's (v5 4: all standing from the pit's bottom); the deep vault is pictures under DressingTop (spec v3 1).
            foreach (var c in content.GetComponentsInChildren<Collider>(true))
            {
                if (c.isTrigger) continue;
                var b = SectionBox(c);
                if (b.min.y < R.KillY1 - .01) Expect("E7 nothing solid in the pit but the walls", PitWall(c.name), Name(c.transform) + " down to y " + F(b.min.y));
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
            Log("E7: " + pit + " points 1 m off platform, stack and deck edges over the pit (" + moving + " of them round the moving decks), " + lower + " over a lower floor, " +
                beside + " beside other floor or a wall; " + slot + " down the hop slot; " + deep + " deep-vault pictures");
        }

        // The walls that stand from the pit's bottom (the hall's, the mint hall's, the door wall's foot, the board's shaft and the
        // runout's): the only solids reaching into the pit.
        static bool PitWall(string name) =>
            name.StartsWith("RV wall ") || name.StartsWith("RV mint wall ") || name == "RV door wall foot" || name.StartsWith("RV board wall ") ||
            name.StartsWith("RV board shaft ") || name.StartsWith("RV runout wall ");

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
            Expect("E7 a kill volume under 1 m off every moving deck's edge (chandeliers, carts at both docks, pans up)", kind == 0, name + " at " + V(p) + ": " + what);
        }

        // Round a round deck (its collider's box: a chandelier, a pan), 1 m out, every 15 degrees.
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

        // Round a cart's deck (a box), 1 m out from each side, every half metre.
        static int CartDeck(string name, Collider deck, ref int pit, ref int beside, ref int lower)
        {
            var b = SectionBox(deck);
            int n = 0;
            for (float z = b.min.z + .25f; z < b.max.z; z += .5f)
                foreach (float x in new[] { b.min.x - 1f, b.max.x + 1f }) { OffDeck(name, new Vector3(x, b.max.y, z), ref pit, ref beside, ref lower); n++; }
            for (float x = b.min.x + .25f; x < b.max.x; x += .5f)
                foreach (float z in new[] { b.min.z - 1f, b.max.z + 1f }) { OffDeck(name, new Vector3(x, b.max.y, z), ref pit, ref beside, ref lower); n++; }
            return n;
        }

        // ------------------------------------------------------------------ E7 the pits' kill volumes (v5 4)

        // R927 (v5 4.1, 4.5-4.7, 4.9): the open pit under fork 3's chasm (but for the decks over it) and the mint hall's pits beside
        // the ramp and the minting line are the pit's kill volume's, with nothing solid on the way down; the board with every
        // tile open (its tiles hang in the west BoardTileThick of their squares) is its own kill volume's - a quick respawn at
        // CP9, not an 8 m fall - and nothing stands in its shaft between the tiles and that volume.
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
                    Expect("E7 the chasm's open pit over the pit's kill volume, nothing solid on the way down", kind == 0, V(p) + ": " + what);
                }
            int mint = 0;
            var pits = new List<Vector3>();
            for (double z = R.RampZ0 + .5; z < R.RampZ1; z += 1)
                foreach (double x in new[] { -R.MintHallHalf + .5, (R.RampX0 - R.RailThick - R.MintHallHalf) / 2 })
                {
                    pits.Add(P(x, R.RollProfile(R.RampRollProfileZ, R.RampRollProfileY, z), z));
                    pits.Add(P(-x, R.RollProfile(R.RampRollProfileZ, R.RampRollProfileY, z), z));
                }
            for (double z = R.RampZ1 + .5; z < R.MintLineZ1; z += 1)
                foreach (int side in new[] { -1, 1 }) pits.Add(P(side * (R.MintLineX1 + R.WallThick + R.MintHallHalf) / 2, R.Mint, z));
            foreach (var p in pits)
            {
                mint++;
                Expect("E7 the mint hall's pits beside the ramp and the minting line over the pit's kill volume", Beyond(p, out string what) == 0, V(p) + ": " + (what ?? "beside something"));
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
            Log("E7 coverage: " + chasm + " points over the chasm's pit (" + overDeck + " over a deck or cart), " + mint + " in the mint hall's pits, " + board +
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

        // ------------------------------------------------------------------ E8 the ledge's sweeps, the leaves' dumps

        // A pawn leaving the ledge's open west edge (ShelfOpenZ0..ShelfOpenZ1) - its body just past the edge, walking off or
        // swept at the roof drawer shell's full push and lift (the builder's, read off the shell) - falling under the Pawn
        // Rush gravity: it must end in the kill volume, and the only solid it may meet on the way is the hall's west wall,
        // which it slides down.
        static void E8Sweeps()
        {
            var shell = Named(N.Hit(N.RoofDrawer(0))).Select(t => t.GetComponent<YardImpact>()).FirstOrDefault(i => i != null);
            Check(shell != null, "E8 no " + N.Hit(N.RoofDrawer(0)));
            float fastest = shell != null ? shell.maxPush : (float)R.SprintSpeed, lift = shell != null ? shell.lift : 0f;
            var speeds = new[] { .5f, (float)R.RunSpeed, fastest };
            int pit = 0, wall = 0, cases = 0;
            const float dt = .01f;
            float radius = (float)R.BodyHalf;
            for (double z = R.ShelfOpenZ0 + .1; z <= R.ShelfOpenZ1 - .1 + 1e-6; z += .25)
                for (int si = 0; si < speeds.Length; si++)
                {
                    cases++;
                    float speed = speeds[si];
                    bool swept = si == speeds.Length - 1;
                    var p = P(R.ShelfX0 - R.BodyHalf - .01, R.Roof + radius + .05, z);
                    var v = new Vector3(-speed, swept ? lift : 0f, 0f);
                    string fail = null;
                    bool done = false, touched = false;
                    var walls = new HashSet<Collider>();
                    for (int k = 0; k < 800 && !done; k++)
                    {
                        float g = (float)(v.y > 0f ? R.RiseGravity : R.FallGravity);
                        var next = p + v * dt + Vector3.down * (.5f * g * dt * dt);
                        var d = next - p;
                        var hits = Physics.SphereCastAll(W(p), radius, frame.TransformDirection(d.normalized), d.magnitude, ~0, QueryTriggerInteraction.Collide);
                        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                        bool stopped = false;
                        foreach (var h in hits)
                        {
                            if (h.collider.isTrigger)
                            {
                                if (h.collider.GetComponent<KillVolume>() == null) continue;
                                done = true;
                                pit++;
                                break;
                            }
                            if (walls.Contains(h.collider)) continue;
                            var normal = LDir(h.normal);
                            if (Mathf.Abs(normal.y) < .3f && h.collider.name == "RV wall W")
                            {
                                // Against the wall: no more speed into it; it slides down it.
                                walls.Add(h.collider);
                                touched = true;
                                v = new Vector3(0f, v.y, 0f);
                                stopped = true;
                                break;
                            }
                            fail = (Mathf.Abs(normal.y) < .3f ? "meets " : "lands on ") + Name(h.collider.transform) + " at " + V(L(h.point));
                            done = true;
                            break;
                        }
                        if (done || stopped) continue;
                        p = next;
                        v += Vector3.down * (g * dt);
                    }
                    if (!done) fail = "still falling after 8 s";
                    if (touched) wall++;
                    Expect("E8 a pawn swept or walking off the ledge falls into the kill volume", fail == null,
                           "z " + F(z) + ", " + F(speed) + " m/s west: " + fail);
                }
            Log("E8: off the ledge from z " + F(R.ShelfOpenZ0) + " to " + F(R.ShelfOpenZ1) + " at " + string.Join(", ", speeds.Select(s => F(s))) + " m/s west (the fastest the roof " +
                "drawer's push, with its lift): " + cases + " falls, " + pit + " into the kill volume, " + wall + " of them down the hall's west wall");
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

        // A leaf lifted to PlateAngleMax: VaultPlate turns its root about local +z (Evaluate), lifting the deck's free edge.
        static void Raised(VaultPlate plate, Action check) =>
            Posed(plate.transform, Vector3.zero, Quaternion.AngleAxis((float)R.PlateAngleMax, Vector3.forward), check);

        // Each leaf lifted to PlateAngleMax (spec v3 D6): its up leans toward the belt, so riders slide over the hinge; its low
        // edge lies on the belt's edge at the belt's height, and just past it is the belt; by the rail it leaves a hole to the
        // pit. VaultPlate's riders and the Play check P5's loose bodies do the sliding.
        static void E8Leaves()
        {
            var belt = NamedCollider(N.StripBelt);
            if (belt == null) { Check(false, "E8 no " + N.StripBelt); return; }
            var beltBox = SectionBox(belt);
            double beltMid = (R.StripBeltX0 + R.StripBeltX1) / 2;
            foreach (var plate in content.GetComponentsInChildren<VaultPlate>(true))
            {
                var deck = plate.Deck as BoxCollider;
                if (deck == null) continue;   // E4 says so
                int row = Nearest(R.PlateHingeX, L(plate.transform.position).x);
                double hinge = R.PlateHingeX[row];
                int toBelt = Math.Sign(beltMid - hinge);
                string who = Name(plate.transform);
                Raised(plate, () =>
                {
                    var up = LDir(deck.transform.up);
                    var corners = Corners(deck).Where((c, i) => (i & 2) != 0).OrderBy(c => c.y).ToArray();
                    float midZ = SectionBox(deck).center.z;
                    Expect("E8 a lifted leaf leans toward the belt", up.x * toBelt > 0f, who + ": up " + V(up));
                    Measure("E8 a lifted leaf's low edge on the hinge line, the belt's edge (0.02 m)", Math.Max(Math.Abs(corners[0].x - hinge), Math.Abs(corners[1].x - hinge)), .02, who);
                    Measure("E8 a lifted leaf's low edge at the belt's height (0.02 m)", Math.Max(Math.Abs(corners[0].y - beltBox.max.y), Math.Abs(corners[1].y - beltBox.max.y)), .02, who);
                    bool past = Down(P(hinge + toBelt * .1, R.Gallery + 1.6, midZ), 3.2f, out var h);
                    Expect("E8 just past a lifted leaf's low edge the belt", past && h.collider == belt, who + ": " + (past ? Name(h.collider.transform) : "nothing"));
                    var hole = P(row == 0 ? R.StripX0 + .3 : R.StripX1 - .3, R.Gallery, midZ);
                    Expect("E8 a lifted leaf leaves a hole to the pit by its rail", Beyond(hole, out string what) == 0, who + " at " + V(hole) + ": " + (what ?? "beside something"));
                });
                Measure("E8 the belt's edge on the leaves' hinge line (0.02 m)", Math.Abs((toBelt > 0 ? beltBox.min.x : beltBox.max.x) - hinge), .02, who);
            }
            Measure("E8 the belt's top level with the hinges (0.02 m)", Math.Abs(beltBox.max.y - R.Gallery), .02, N.StripBelt);
            Log("E8: " + Count<VaultPlate>() + " leaves lifted to " + F(R.PlateAngleMax) + "° in turn, the belt x " + F(beltBox.min.x) + ".." + F(beltBox.max.x) + " at y " + F(beltBox.max.y));
        }

        // R927 (v5 4.2): each chandelier tipped to ChandelierAngleMax as VaultTipDeck turns it (about local +z through its deck's
        // top centre): it leans west (its up toward -x, the west rim its low edge), and its middle line along z stays at
        // ChandelierTop - the turning line is the line the walkers jump along, so the gaps along it never change and a slide
        // goes off the west rim, away from its neighbours; P15's loose bodies do the sliding. Its deck stands where the Rules
        // have it, ChandelierDiameter round and ChandelierThick deep.
        static void E8Chandeliers()
        {
            for (int k = 0; k < R.ChandelierZ.Length; k++)
            {
                var root = content.Find(N.Chandelier(k));
                var tip = root != null ? root.GetComponent<VaultTipDeck>() : null;
                if (tip == null || tip.Deck == null) { Check(false, "E8 no " + N.Chandelier(k) + " with its VaultTipDeck and deck"); continue; }
                string who = N.Chandelier(k);
                var b = SectionBox(tip.Deck);
                // Its box across: the 20-sided collider's, between its flats' width (twice the sagitta under the round) and the round.
                double round = R.ChandelierDiameter, flats = round - 2 * Sagitta(round);
                Func<float, double> across = s => s < flats ? flats - s : s > round ? s - round : 0;
                Measure("E8 every chandelier's deck where the Rules have it, ChandelierDiameter round, ChandelierThick deep, its top ChandelierTop (0.03 m)",
                        Math.Max(Math.Max(Math.Abs(b.center.x - R.ChandelierX), Math.Abs(b.center.z - R.ChandelierZ[k])),
                                 Math.Max(Math.Max(across(b.size.x), across(b.size.z)),
                                          Math.Max(Math.Abs(b.max.y - R.ChandelierTop), Math.Abs(b.size.y - R.ChandelierThick)))), .03, who + " " + V(b.min) + ".." + V(b.max));
                Expect("E8 every chandelier's VaultTipDeck slips past ChandelierSlipAngle and is ChandelierDiameter round",
                       Same(tip.SlipAngle, R.ChandelierSlipAngle) && Same(tip.Diameter, R.ChandelierDiameter), who + ": slip " + F(tip.SlipAngle) + "°, " + F(tip.Diameter) + " m");
                Posed(root, Vector3.zero, Quaternion.AngleAxis((float)R.ChandelierAngleMax, Vector3.forward), () =>
                {
                    var up = LDir(tip.Deck.transform.up);
                    Expect("E8 a tipped chandelier leans west", up.x < 0f, who + ": up " + V(up));
                    var tipped = SectionBox(tip.Deck);
                    double r = R.ChandelierDiameter / 2;
                    foreach (double dz in new[] { -(r - .3), 0, r - .3 })
                    {
                        var at = P(R.ChandelierX, R.ChandelierTop, R.ChandelierZ[k] + dz);
                        float y = FloorAt(at);
                        Measure("E8 a tipped chandelier's middle line still at ChandelierTop (0.03 m)", Math.Abs(y - R.ChandelierTop), .03, who + " at " + V(at) + ": y " + F(y));
                    }
                    // Half a radius either side of the line: the deck's top as far under and over ChandelierTop as the tilt has it.
                    double half = r / 2, rise = half * Math.Tan(R.ChandelierAngleMax * Math.PI / 180);
                    float west = FloorAt(P(R.ChandelierX - half, R.ChandelierTop, R.ChandelierZ[k])), east = FloorAt(P(R.ChandelierX + half, R.ChandelierTop, R.ChandelierZ[k]));
                    Measure("E8 a tipped chandelier's west side the low one, its top ChandelierAngleMax off level (0.05 m)",
                            Math.Max(Math.Abs(west - (R.ChandelierTop - rise)), Math.Abs(east - (R.ChandelierTop + rise))), .05, who + ": west y " + F(west) + ", east y " + F(east));
                    Measure("E8 a tipped chandelier keeps its rims' z (the gaps along its line unchanged, 0.03 m)",
                            Math.Max(Math.Abs(tipped.min.z - b.min.z), Math.Abs(tipped.max.z - b.max.z)), .03, who);
                });
            }
            Log("E8: " + R.ChandelierZ.Length + " chandeliers tipped to " + F(R.ChandelierAngleMax) + "° in turn");
        }

        // ------------------------------------------------------------------ E9 checkpoints

        // The ways through the vault as beats in order (the risky and safe branch of each of the three forks, spec v5); a
        // checkpoint's numbers must rise along every one.
        static readonly int[][] ForkOne = { new[] { R.BeatCoins }, new[] { R.BeatLowPath } };
        static readonly int[][] ForkTwo = { new[] { R.BeatWalkway, R.BeatClimb, R.BeatRoof }, new[] { R.BeatCourt, R.BeatStrip, R.BeatStair } };
        static readonly int[][] ForkThree = { new[] { R.BeatChandeliers }, new[] { R.BeatCarts } };
        static readonly string[][] ForkNames = { new[] { "coins", "low path" }, new[] { "roof", "court" }, new[] { "chandeliers", "carts" } };

        static List<int[]> WayList()
        {
            var ways = new List<int[]>();
            for (int a = 0; a < 2; a++)
                for (int b = 0; b < 2; b++)
                    for (int c = 0; c < 2; c++)
                    {
                        var way = new List<int> { R.BeatForecourt };
                        way.AddRange(ForkOne[a]);
                        way.Add(R.BeatJ1);
                        way.AddRange(ForkTwo[b]);
                        way.Add(R.BeatTerrace);
                        way.AddRange(ForkThree[c]);
                        way.AddRange(new[] { R.BeatMintLanding, R.BeatRamp, R.BeatMintLine, R.BeatScales, R.BeatBalcony, R.BeatBoard, R.BeatRunout });
                        ways.Add(way.ToArray());
                    }
            return ways;
        }

        static List<string> WayNameList()
        {
            var names = new List<string>();
            for (int a = 0; a < 2; a++)
                for (int b = 0; b < 2; b++)
                    for (int c = 0; c < 2; c++) names.Add(ForkNames[0][a] + ", " + ForkNames[1][b] + " and " + ForkNames[2][c]);
            return names;
        }

        static readonly int[][] Ways = WayList().ToArray();
        static readonly string[] WayNames = WayNameList().ToArray();

        static int BeatOf(Vector3 p) => R.BeatAt(p.x, p.y + .1, p.z);

        static bool BoxNear(Bounds a, Vector3 min, Vector3 max, float tolerance) =>
            (a.min - min).magnitude <= tolerance && (a.max - max).magnitude <= tolerance;

        static Bounds Box(Vector3 min, Vector3 max)
        {
            var b = new Bounds();
            b.SetMinMax(min, max);
            return b;
        }

        // The floors the Rules' cover-floor checkpoints (box size 0) cover, x0, z0, x1, z1: CP0 the forecourt, CP2 J1's main
        // slab, CP3 the climb landing, CP4 V2 (c4: a roof-drawer sweep respawns at CP3 and climbs again), CP8 the mint landing,
        // CP9 the balcony (spec v5 5).
        static bool CoverFloor(int n, out Vector2 min, out Vector2 max)
        {
            min = max = Vector2.zero;
            switch (n)
            {
                case 0: min = new Vector2((float)R.ForecourtX0, (float)R.ForecourtZ0); max = new Vector2((float)R.ForecourtX1, (float)R.ForecourtZ1); return true;
                case 2: min = new Vector2((float)R.J1X0, (float)R.J1Z0); max = new Vector2((float)R.J1X1, (float)R.J1Z1); return true;
                case 3: min = new Vector2((float)R.WalkX0, (float)R.LandingZ0); max = new Vector2((float)R.WalkX1, (float)R.LandingZ1); return true;
                case 4: min = new Vector2((float)R.V2X0, (float)R.V2Z0); max = new Vector2((float)R.V2X1, (float)R.V2Z1); return true;
                case 8: min = new Vector2((float)R.MintLandingX0, (float)R.MintLandingZ0); max = new Vector2((float)R.MintLandingX1, (float)R.MintLandingZ1); return true;
                case 9: min = new Vector2((float)R.BalconyX0, (float)R.BalconyZ0); max = new Vector2((float)R.BalconyX1, (float)R.BalconyZ1); return true;
                default: return false;
            }
        }

        static void E9Checkpoints()
        {
            var cps = content.GetComponentsInChildren<CourseCheckpoint>(true).OrderBy(c => c.Number).ToArray();
            int count = R.CheckpointX.Length;
            Check(cps.Select(c => c.Number).SequenceEqual(Enumerable.Range(0, count)),
                  "E9 checkpoints " + string.Join(", ", cps.Select(c => c.Number)) + " (0.." + (count - 1) + " wanted)");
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
                // The first box: over the whole floor the point stands on (box size 0 in the Rules: CoverFloor), else the Rules'
                // box centred on the point, CheckpointBoxTall from the floor.
                Vector3 min, max;
                if (R.CheckpointBoxX[n] > 0)
                {
                    var half = P(R.CheckpointBoxX[n] / 2, 0, R.CheckpointBoxZ[n] / 2);
                    min = want - half;
                    max = want + half + Vector3.up * tall;
                }
                else if (CoverFloor(n, out var floorMin, out var floorMax))
                {
                    min = new Vector3(floorMin.x, want.y, floorMin.y);
                    max = new Vector3(floorMax.x, want.y + tall, floorMax.y);
                    Check(Down(want + Vector3.up * .5f, 1f, out _), "E9 CP" + n + " stands on no floor");
                }
                else
                {
                    Check(false, "E9 CP" + n + ": a cover-floor checkpoint (box size 0) the validator knows no floor for");
                    continue;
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
                Log("E9 CP" + n + " at " + V(at) + " (" + R.BeatName[Math.Max(0, BeatOf(at))] + "), " + cp.SpotCount + " spots, " + boxes.Length + " box(es), the first " +
                    V(first.min) + ".." + V(first.max));
            }
            // The extra boxes: CP0's across the entry (a pawn turning west early), CP2's over the wing (the low path's arrival).
            var extra = new Dictionary<int, Bounds>
            {
                { 0, Box(P(-R.EntryReachHalf, R.Ground + R.EntryReachY0, R.ForecourtZ0), P(R.EntryReachHalf, R.Ground + R.EntryReachY1, R.EntryReachZ1)) },
                { 2, Box(P(R.WingX0, R.Gallery, R.WingZ0), P(R.WingX1, R.Gallery + R.CheckpointBoxTall, R.WingZ1)) },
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
            // Numbered up along every way through (D12: the stuck-back offers every checkpoint up to the pawn's own).
            for (int w = 0; w < Ways.Length; w++)
            {
                var way = Ways[w];
                var on = ground.Where(g => Array.IndexOf(way, BeatOf(g.Value)) >= 0)
                               .OrderBy(g => Array.IndexOf(way, BeatOf(g.Value))).ThenBy(g => g.Value.z).Select(g => g.Key).ToList();
                bool rising = true;
                for (int i = 1; i < on.Count; i++) rising &= on[i] > on[i - 1];
                Check(rising, "E9 along " + WayNames[w] + " the checkpoints come " + string.Join(", ", on) + " (rising wanted)");
                Log("E9 along " + WayNames[w] + ": CP " + string.Join(", ", on));
            }
            foreach (var g in ground) Check(Ways.Any(way => Array.IndexOf(way, BeatOf(g.Value)) >= 0), "E9 CP" + g.Key + " lies on no way through (beat " + BeatOf(g.Value) + ")");
            var risky = ground.Where(g => BeatOf(g.Value) == R.BeatWalkway || BeatOf(g.Value) == R.BeatClimb || BeatOf(g.Value) == R.BeatRoof).Select(g => g.Key).ToList();
            var safe = ground.Where(g => BeatOf(g.Value) == R.BeatCourt || BeatOf(g.Value) == R.BeatStrip || BeatOf(g.Value) == R.BeatStair).Select(g => g.Key).ToList();
            Check(risky.Count > 0 && safe.Count > 0 && risky.Max() < safe.Min(), "E9 fork 2's risky checkpoints " + string.Join(", ", risky) + " not all under its safe ones " +
                  string.Join(", ", safe) + " (D12: a safe pawn must never be offered the roof)");
            // R927 (v5 5): fork 3's branches have none (their falls respawn at CP7, its start); its merge's is CP8, the balcony's CP9.
            var forkThree = ground.Where(g => BeatOf(g.Value) == R.BeatChandeliers || BeatOf(g.Value) == R.BeatCarts).Select(g => g.Key).ToList();
            Check(forkThree.Count == 0, "E9 checkpoints on fork 3's branches: " + string.Join(", ", forkThree) + " (spec v5 5: none, their falls respawn at CP7)");
            foreach (var pair in new[] { new[] { 7, R.BeatTerrace }, new[] { 8, R.BeatMintLanding }, new[] { 9, R.BeatBalcony } })
                if (ground.TryGetValue(pair[0], out var cpAt))
                    Check(BeatOf(cpAt) == pair[1], "E9 CP" + pair[0] + " in the beat " + (BeatOf(cpAt) >= 0 ? R.BeatName[BeatOf(cpAt)] : "none") + ", not " + R.BeatName[pair[1]]);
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
            // The whole climb face, on its plane and where a climber's hips are, in the climb beat.
            int face = 0;
            for (double x = R.FaceX0; x <= R.FaceX1 + 1e-6; x += .5)
                for (double y = R.FaceFoot; y <= R.FaceTop + 1e-6; y += .5)
                    foreach (double z in new[] { R.ClimbStandZ, R.ClimbFaceFrontZ })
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

        // Where spec v5 means the route to have no floor under it: the chasm's spine (P22-P23, RouteChasmLeg, between fork 3's
        // branches: "exempt from the near-a-floor rule"). The board's leg runs over file e's tiles (RoyalVaultRules.RouteX, P30),
        // not on the 2 cm seam between files d and e, so with its tiles shut it has floor all the way.
        static string Meant(RouteGap g) => g.Leg == R.RouteChasmLeg ? "the chasm's spine (spec v5 5: exempt from the 1.5 m rule)" : null;

        // R927 (v5 5): SectionValidator's 1.5 m rule along the progress path - and Validate Sections, which runs it on every section
        // built as the vault is here - holds only where the builder marks the meant gaps with IntendedGaps. Every stretch longer
        // than MaxRequiredGap that none holds fails here, named; Sections lends the meant ones validator IntendedGaps so that
        // SectionValidator's own report shows what else it finds. The builder's one IntendedGap is the chasm's: over the spine
        // leg's open stretch (the terrace's edge to the mint landing's) and no more than half a metre past either edge, so it
        // hides no other gap.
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
                // The spine's open stretch on the route (P22-P23 at the Rules' x), every 0.05 m inside it; nothing past the edges.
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

        static void E11E12Parts()
        {
            // What spec v5 has: the bars, two leaves and two shoves a door, the face drawers, the roof drawers, the die, the piston
            // rows, the key, the carts, the stamps, the pans, the balance beam, the round door and its shove and the board's
            // tiles move on VaultMovers; the hammers spin; the leaves and the chandeliers tip; three belts, one press wave, two
            // roll spawners; a hit shell for every moving part that hits (not the moving floors); a lamp or a text for every
            // machine's cue (CueCounts); the chasm's one IntendedGap; three kill volumes (the pit, the board, far below).
            int pistons = 2 * (R.TowerCount - R.TowerPistonFirst + 1), tiles = R.BoardFiles * (R.BoardRanks - 2);
            var counts = new (string What, int Found, int Wanted)[]
            {
                ("movers", Count<VaultMover>(), R.BarZ.Length + 2 * 2 * R.BulkheadZ.Length + R.ClimbFiles + R.DrawerZ.Length + 1 + pistons + 1 + R.CartX0.Length +
                                                R.StampZ.Length + R.PanX.Length + 1 + 2 + tiles),
                ("spinners", Count<Spinner>(), R.HammerAxleZ.Length),
                ("leaves", Count<VaultPlate>(), 2 * R.PlateCount),
                ("tipping decks", Count<VaultTipDeck>(), R.ChandelierZ.Length),
                ("belts", Count<VaultBeltSurface>(), R.BeltCount),
                ("slat drivers", Count<VaultSlats>(), R.BeltCount),
                ("press waves", Count<VaultPressWave>(), 1),
                ("roll spawners", Count<RollingSpawner>(), 2),
                ("knocks", Count<YardImpact>(), R.BarZ.Length + 2 * 2 * R.BulkheadZ.Length + R.HammerAxleZ.Length + R.DrawerZ.Length + 1 + 1 + R.StampZ.Length + 1 + tiles),
                ("face drawer punches", Count<VaultDrawerPunch>(), R.ClimbFiles),
                ("cue lamps and texts", Count<VaultCue>(), CueCounts().Values.Sum()),
                ("spans", Count<ObstacleSpan>(), R.BarZ.Length + R.BulkheadZ.Length + R.HammerAxleZ.Length + 1 + R.DrawerZ.Length + 1 + 2 + R.StampZ.Length + 1),
                ("meant gaps", Count<IntendedGap>(), 1),
                ("checkpoints", Count<CourseCheckpoint>(), R.CheckpointX.Length),
                ("kill volumes", Count<KillVolume>(), 3),
            };
            foreach (var c in counts) Check(c.Found == c.Wanted, "E11 " + c.Found + " " + c.What + " (" + c.Wanted + " wanted)");
            foreach (var o in content.GetComponentsInChildren<Obstacle>(true))
                Expect("E11 every moving part an Obstacle on the clock (VaultMover, Spinner, VaultPlate, VaultTipDeck)", o is VaultMover || o is Spinner || o is VaultPlate || o is VaultTipDeck,
                       Name(o.transform) + " is a " + o.GetType().Name);
            int net = frame.GetComponentsInChildren<ISectionNetPart>(true).Length, parts = frame.GetComponentsInChildren<ISectionPart>(true).Length;
            Check(net == 0, "E11 " + net + " ISectionNetPart in the vault (every part runs on the shared clock)");
            // The round's seed reaches the rolls alone (RoyalVaultSection): the spawners are the only ISectionParts.
            Check(parts == Count<RollingSpawner>() && frame.GetComponentsInChildren<ISectionPart>(true).All(p => p is RollingSpawner),
                  "E11 " + parts + " ISectionParts in the vault (the two roll spawners alone wanted)");
            foreach (var kv in new[] { new KeyValuePair<string, string>(N.GalleryRolls, N.GalleryRollGlow), new KeyValuePair<string, string>(N.RampRolls, N.RampRollGlow) })
            {
                var spawner = content.Find(kv.Key);
                Check(spawner != null && spawner.GetComponent<RollingSpawner>() != null, "E11 no " + kv.Key + " with its RollingSpawner");
                if (spawner == null) continue;
                Expect("E11 every roll spawner in the section's frame (its rolls' lanes, holes and profile are section coordinates)",
                       L(spawner.position).sqrMagnitude < 1e-6f && Quaternion.Angle(LRot(spawner.rotation), Quaternion.identity) < .01f, Name(spawner) + " at " + V(L(spawner.position)));
                int lanes = kv.Key == N.GalleryRolls ? R.GalleryRollLaneX.Length : R.RampRollLaneX.Length;
                for (int i = 1; i <= lanes; i++) Check(spawner.Find(kv.Value + " " + i) != null, "E11 " + kv.Key + " has no " + kv.Value + " " + i + " (its hole's glow, built in Configure)");
            }
            int finish = frame.GetComponentsInChildren<FinishZone>(true).Length;
            Check(finish == 0, "E12 " + finish + " FinishZone in the vault (the round's finish is the ending's)");
            Log("E11, E12: " + string.Join(", ", counts.Select(c => c.Found + " " + c.What)) + "; " + net + " online parts, " + parts + " ISectionPart, " + finish + " finish zones");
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
            // R725 fun pass: a trigger a knock lists with its solids (YardImpact.alsoSolid) only widens the box that keeps a
            // knocked-down body let through; it collides with nothing and nobody hears it. A face drawer's punch box is read by
            // its VaultDrawerPunch alone (an overlap query, not trigger events).
            var rooms = new HashSet<Collider>(content.GetComponentsInChildren<YardImpact>(true).Where(k => k.alsoSolid != null)
                                                     .SelectMany(k => k.alsoSolid).Where(c => c != null && c.isTrigger));
            foreach (var c in content.GetComponentsInChildren<Collider>(true))
            {
                if (!c.isTrigger) Expect("E14 every solid named \"RV \", \"Climb \", \"Cue \" or \"Label \"", VaultName(c.name), Name(c.transform));
                else Expect("E14 every trigger a Checkpoint, KillVolume, YardImpact or VaultDrawerPunch, or a knock's let-through zone",
                            c.GetComponent<Checkpoint>() != null || c.GetComponent<KillVolume>() != null || c.GetComponent<YardImpact>() != null || c.GetComponent<VaultDrawerPunch>() != null
                            || (rooms.Contains(c) && VaultName(c.name) && c.GetComponents<MonoBehaviour>().Length == 0),
                            Name(c.transform));
            }
            var placeholders = content.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("RV placeholder")).Select(t => t.name).ToArray();
            Check(placeholders.Length == 0, "E14 " + placeholders.Length + " \"RV placeholder\" object(s) left: " + string.Join(", ", placeholders.Take(10)));
        }

        // ------------------------------------------------------------------ E15 the cues' places (v5)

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

        // How far behind its dock's edge a cart lamp may reach into the dock's floor: a step's length.
        const double DockLamp = .6;

        static bool Rides(Transform cue, string root)
        {
            for (var t = cue; t != null && t != content; t = t.parent)
                if (t.name == root && t.parent == content) return true;
            return false;
        }

        // R927 (v5): every cue where the spec and the Rules put it (P8 checks what each shows when):
        //   B-G1  each hammer's patch over its zone: across the walkway to within BodyHalf of its sides, axle -+ HammerZoneHalf
        //   4.6   each stamp's band under its die and the crush's reach along z, across the line
        //   3.1   a ring riding each piston row's top, inside it; J1's lamps behind its landing openings, on J1
        //   3.2   the key's lane lamps on row KeyRow's tops (riding them), toward their far edges
        //   4.2   a rim riding each chandelier's deck, inside it; the gold lips on the launch and on the mint landing opposite
        //   4.3   at each cart dock a gold lip on the floor's edge and a lamp behind it, the dock's width
        //   4.7   a rim riding each pan's deck; the gold lips on the balcony's edge at the pans' landings
        //   4.8   the door's three lamps over the opening on the wall's south face, 3 · 2 · 1 from the west, and its two
        //         countdowns either side of the opening
        //   4.9   a rim riding each tile, on its top's edges
        static void E15CuePlaces()
        {
            const double near = .02;
            float lift = .1f;   // how far over a floor a lamp may stand (lamps are a few centimetres thick)
            for (int i = 0; i < R.HammerAxleZ.Length; i++)
                if (CueBox("Cue hammer patch " + (i + 1), out var b, out _))
                    Measure("E15 every hammer patch covers its zone (B-G1: across to within BodyHalf of the walkway's sides, axle -+ HammerZoneHalf, 0.02 m)",
                            Math.Max(Math.Max(b.min.x - (R.WalkX0 + R.BodyHalf), (R.WalkX1 - R.BodyHalf) - b.max.x),
                                     Math.Max(Math.Abs(b.min.z - (R.HammerAxleZ[i] - R.HammerZoneHalf)), Math.Abs(b.max.z - (R.HammerAxleZ[i] + R.HammerZoneHalf)))), near,
                            "Cue hammer patch " + (i + 1) + " " + V(b.min) + ".." + V(b.max));
            double reach = R.StampAlong / 2 + R.StampCrushBeyond;
            for (int k = 0; k < R.StampZ.Length; k++)
                if (CueBox("Cue stamp band " + (k + 1), out var b, out _))
                    Measure("E15 every stamp band under its die and its crush's reach, across the line (0.02 m)",
                            Math.Max(Math.Max(Math.Abs(b.min.x - R.MintLineX0), Math.Abs(b.max.x - R.MintLineX1)),
                                     Math.Max(Math.Max(Math.Abs(b.min.z - (R.StampZ[k] - reach)), Math.Abs(b.max.z - (R.StampZ[k] + reach))), Math.Abs(b.min.y - R.Mint) - lift)),
                            near, "Cue stamp band " + (k + 1) + " " + V(b.min) + ".." + V(b.max));
            for (int k = R.TowerPistonFirst; k <= R.TowerCount; k++)
                for (int side = -1; side <= 1; side += 2)
                {
                    string ring = "Cue coin ring " + (side < 0 ? "W" : "E") + k;
                    if (!CueBox(ring, out var b, out var cue)) continue;
                    Expect("E15 every piston row's hop ring rides its piston", Rides(cue, N.CoinPiston(k, side)), Name(cue));
                    double x = side * R.TowerLaneX, z = R.TowerZ(k), r = R.TowerDiameter(k) / 2;
                    Measure("E15 every hop ring inside its row's top, on it (0.02 m)", Math.Max(Math.Max(Math.Max(b.max.x - (x + r), (x - r) - b.min.x), Math.Max(b.max.z - (z + r), (z - r) - b.min.z)),
                            Math.Abs(b.min.y - R.TowerTop(k)) - lift), near, ring + " " + V(b.min) + ".." + V(b.max));
                }
            for (int side = -1; side <= 1; side += 2)
            {
                string lamp = "Cue J1 lamp " + (side < 0 ? "W" : "E");
                if (CueBox(lamp, out var b, out _))
                    Measure("E15 J1's lamps behind its landing openings, their width, on J1 (0.02 m)",
                            Math.Max(Math.Max(Math.Abs(b.min.x - (side * R.TowerLaneX - R.J1LandingHalf)), Math.Abs(b.max.x - (side * R.TowerLaneX + R.J1LandingHalf))),
                                     Math.Max(Math.Max(R.J1Z0 - b.min.z, b.max.z - (R.J1Z0 + .5)), Math.Abs(b.min.y - R.Gallery) - lift)), near, lamp + " " + V(b.min) + ".." + V(b.max));
                string key = "Cue key lamp " + (side < 0 ? "W" : "E");
                if (CueBox(key, out var k5, out var keyCue))
                {
                    if (R.TowerMoves(R.KeyRow)) Expect("E15 the key's lane lamps ride row KeyRow's pistons", Rides(keyCue, N.CoinPiston(R.KeyRow, side)), Name(keyCue));
                    double x = side * R.TowerLaneX, z = R.TowerZ(R.KeyRow), r = R.TowerDiameter(R.KeyRow) / 2;
                    Measure("E15 the key's lane lamps on row KeyRow's tops between their middles and their far edges (0.02 m)",
                            Math.Max(Math.Max(Math.Max(k5.max.x - (x + r), (x - r) - k5.min.x), Math.Max(z - k5.min.z, k5.max.z - (z + r))), Math.Abs(k5.min.y - R.TowerTop(R.KeyRow)) - lift),
                            near, key + " " + V(k5.min) + ".." + V(k5.max));
                }
            }
            // Riding their moving decks: the chandeliers', the pans' and the tiles' rims.
            for (int k = 0; k < R.ChandelierZ.Length; k++)
                if (CueBox("Cue chandelier rim " + (k + 1), out var b, out var cue))
                {
                    Expect("E15 every chandelier's rim rides its deck", Rides(cue, N.Chandelier(k)), Name(cue));
                    double r = R.ChandelierDiameter / 2;
                    Measure("E15 every chandelier's rim inside its deck, on it (0.02 m)", Math.Max(Math.Max(b.max.x - (R.ChandelierX + r), (R.ChandelierX - r) - b.min.x),
                            Math.Max(Math.Max(b.max.z - (R.ChandelierZ[k] + r), (R.ChandelierZ[k] - r) - b.min.z), Math.Abs(b.min.y - R.ChandelierTop) - lift)), near, Name(cue));
                }
            for (int p = 0; p < R.PanX.Length; p++)
            {
                string side = p == 0 ? "A" : "B";
                if (CueBox("Cue pan rim " + side, out var b, out var cue))
                {
                    Expect("E15 every pan's rim rides its deck", Rides(cue, N.Pan(p)), Name(cue));
                    double r = R.PanDiameter / 2;
                    Measure("E15 every pan's rim inside its deck, on it (0.02 m)", Math.Max(Math.Max(b.max.x - (R.PanX[p] + r), (R.PanX[p] - r) - b.min.x),
                            Math.Max(Math.Max(b.max.z - (R.PanZ + r), (R.PanZ - r) - b.min.z), Math.Abs(b.min.y - R.PanDownTop) - lift)), near, Name(cue));
                }
                if (CueBox("Cue balcony lip " + side, out var lip, out _))
                    Measure("E15 a gold lip on the balcony's edge at each pan's landing, its width (0.02 m)",
                            Math.Max(Math.Max(Math.Abs(lip.min.x - (R.PanX[p] - R.PanLandingHalf)), Math.Abs(lip.max.x - (R.PanX[p] + R.PanLandingHalf))),
                                     Math.Max(Math.Max(Math.Abs(lip.min.z - R.BalconyZ0), lip.max.z - (R.BalconyZ0 + .3)), Math.Abs(lip.min.y - R.Finale) - lift)), near, "Cue balcony lip " + side);
            }
            int rims = 0;
            for (int file = 1; file <= R.BoardFiles; file++)
                for (int rank = 2; rank < R.BoardRanks; rank++)
                {
                    string tile = N.BoardTile(file, rank), rim = "Cue board rim " + tile.Substring(tile.Length - 2);
                    var found = Named(rim);
                    Expect("E15 a rim riding every tile", found.Count == 1 && Rides(found[0], tile), rim + ": " + found.Count);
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
            // Fork 3's gold lips and the cart docks' lamps.
            if (CueBox("Cue chandelier lip", out var launch, out _))
                Measure("E15 the chandeliers' gold launch lip on the terrace's edge, the lip's width (0.02 m)",
                        Math.Max(Math.Max(Math.Abs(launch.min.x - R.ChandelierLipX0), Math.Abs(launch.max.x - R.ChandelierLipX1)), Math.Max(Math.Abs(launch.max.z - R.TerraceZ1), Math.Abs(launch.min.y - R.Terrace) - lift)),
                        near, "Cue chandelier lip");
            if (CueBox("Cue chandelier landing lip", out var landing, out _))
                Measure("E15 the chandeliers' gold landing lip on the mint landing's edge (0.02 m)",
                        Math.Max(Math.Max(Math.Abs(landing.min.x - R.ChandelierLipX0), Math.Abs(landing.max.x - R.ChandelierLipX1)), Math.Max(Math.Abs(landing.min.z - R.MintLandingZ0), Math.Abs(landing.min.y - R.Terrace) - lift)),
                        near, "Cue chandelier landing lip");
            for (int track = 0; track < R.CartX0.Length; track++)
            {
                string cart = "Cue cart " + (track == 0 ? "A" : "B");
                foreach (string end in new[] { " lip S", " lip N", " lamp S", " lamp N" })
                {
                    if (!CueBox(cart + end, out var b, out _)) continue;
                    bool south = end.EndsWith("S"), lip = end.StartsWith(" lip");
                    // Each on its dock's floor (the terrace's for boarding, the mint landing's for alighting), the dock's width: a lip
                    // on the floor's edge, a lamp within a step behind it (DockLamp).
                    double edge = south ? R.TerraceZ1 : R.MintLandingZ0, near0 = south ? edge - b.max.z : b.min.z - edge, far0 = south ? edge - b.min.z : b.max.z - edge;
                    double off = lip ? Math.Abs(near0) : Math.Max(Math.Max(0, -near0), Math.Max(0, far0 - DockLamp));
                    Measure("E15 at each cart dock a gold lip on the floor's edge and a lamp just behind it on that floor, the dock's width (0.02 m)",
                            Math.Max(Math.Max(Math.Abs(b.min.x - R.CartX0[track]), Math.Abs(b.max.x - R.CartX1[track])), Math.Max(off, Math.Abs(b.min.y - R.Terrace) - lift)), near,
                            cart + end + " " + V(b.min) + ".." + V(b.max));
                }
            }
            // The round door's lamps and countdowns.
            float over = (float)(R.Finale + R.DoorCentreAbove + R.DoorOpeningRadius);
            var lampX = new float[4];
            for (int n = 1; n <= 3; n++)
                if (CueBox("Cue door lamp " + n, out var b, out _))
                {
                    lampX[n] = b.center.x;
                    Expect("E15 the door's lamps over the opening on the wall's south face", b.min.y > over && Mathf.Abs(b.center.x) <= R.DoorOpeningRadius && b.max.z <= R.DoorWallZ0 + near &&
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
            float stand = (float)R.ClimbStandZ, low = (float)((R.FaceFoot + R.ClimbBandLow) / 2), band = (float)((R.ClimbBandLow + R.ClimbBandHigh) / 2);
            float high = (float)((R.ClimbBandHigh + R.FaceTop) / 2), bandLow = (float)R.ClimbBandLow, bandHigh = (float)R.ClimbBandHigh;
            // The climb face at its three heights in every file, at its two sides, across the fronts' seams and over the band's
            // edges: no gap a hand could slip through, nothing NoClimb in front of it.
            for (int k = 0; k < R.ClimbFiles; k++)
            {
                float x = (float)R.ClimbFileX(k);
                FaceRay("file " + k + ", the low plate", true, N.ClimbFaceLow, new Vector3(x, low, stand), n1);
                FaceRay("file " + k + ", its drawer front", true, N.ClimbDrawerFront(k), new Vector3(x, band, stand), n1);
                FaceRay("file " + k + ", the high plate", true, N.ClimbFaceHigh, new Vector3(x, high, stand), n1);
            }
            foreach (float x in new[] { (float)R.FaceX0 + .05f, (float)R.FaceX1 - .05f })
            {
                FaceRay("the face's side at x " + F(x) + ", low", true, N.ClimbFaceLow, new Vector3(x, low, stand), n1);
                FaceRay("the face's side at x " + F(x) + ", in the band", true, N.ClimbDrawerFront(R.ClimbFileAt(x)), new Vector3(x, band, stand), n1);
                FaceRay("the face's side at x " + F(x) + ", high", true, N.ClimbFaceHigh, new Vector3(x, high, stand), n1);
            }
            for (int k = 1; k < R.ClimbFiles; k++)
            {
                float seam = (float)(R.FaceX0 + k * R.ClimbFileWide);
                FaceRay("the fronts' seam " + k + ", west of it", true, N.ClimbDrawerFront(k - 1), new Vector3(seam - .02f, band, stand), n1);
                FaceRay("the fronts' seam " + k + ", east of it", true, N.ClimbDrawerFront(k), new Vector3(seam + .02f, band, stand), n1);
            }
            float middle = (float)R.ClimbFileX(R.ClimbFiles / 2);
            FaceRay("just under the band", true, N.ClimbFaceLow, new Vector3(middle, bandLow - .02f, stand), n1);
            FaceRay("just inside the band's foot", true, N.ClimbDrawerFront(R.ClimbFiles / 2), new Vector3(middle, bandLow + .02f, stand), n1);
            FaceRay("just inside the band's top", true, N.ClimbDrawerFront(R.ClimbFiles / 2), new Vector3(middle, bandHigh - .02f, stand), n1);
            FaceRay("just over the band", true, N.ClimbFaceHigh, new Vector3(middle, bandHigh + .02f, stand), n1);

            // V1's other faces (beside the climb face, its sides, over the terrace, into the hop slot) and V2's.
            float v1z = (float)((R.V1Z0 + R.V1Z1) / 2), v2z = (float)((R.V2Z0 + R.V2Z1) / 2), slot = (float)((R.HopZ0 + R.HopZ1) / 2), side = (float)R.Roof - 1f;
            FaceRay("V1's south face west of the climb face", false, N.V1, new Vector3((float)R.FaceX0 - 1f, band, stand), n1);
            FaceRay("V1's south face east of the climb face", false, N.V1, new Vector3((float)R.FaceX1 + 1f, band, stand), n1);
            FaceRay("V1's west face", false, N.V1, new Vector3((float)R.V1X0 - 1f, band, v1z), e1);
            FaceRay("V1's east face", false, N.V1, new Vector3((float)R.V1X1 + 1f, band, v1z), w1);
            FaceRay("V1's east face over the pit, beside the ledge", false, N.V1, P(R.V1X1 + 1, R.Terrace + 1, (R.ApronZ1 + R.V1Z1) / 2), w1);
            FaceRay("V1's north face, in the hop slot", false, N.V1, new Vector3((float)R.ShelfX, side, slot), s1);
            FaceRay("V2's south face, in the hop slot", false, N.V2, new Vector3((float)R.ShelfX, side, slot), n1);
            FaceRay("V2's west face", false, N.V2, new Vector3((float)R.V2X0 - 1f, side, v2z), e1);
            FaceRay("V2's north face, the drop's (from the terrace)", false, N.V2, P((R.DropX0 + R.DropX1) / 2, R.Terrace + 1, R.V2Z1 + 1), s1);
            FaceRay("V2's east face over the pit (its parapet first)", false, "RV rail V2 E", P(R.V2X1 + 1, R.Terrace + 1, v2z), w1);
            // The roof cabinet (between its drawers, and its north face from V2), a roof drawer's face, the crown chest.
            FaceRay("the roof cabinet's west face", false, N.Cabinet, P(R.ShelfX, R.Roof + 2, (R.DrawerZ[0] + R.DrawerZ[1]) / 2), e1);
            FaceRay("the roof cabinet's north face, from V2", false, N.Cabinet, P((R.CabinetX0 + R.CabinetX1) / 2, R.RoofHigh + 1, R.V2Z0 + .3), s1);
            // A roof drawer's face half out over the ledge (in, it lies flush with the cabinet's face).
            Posed(content.Find(N.RoofDrawer(0)), new Vector3(-(float)R.DrawerTravel / 2, 0f, 0f), Quaternion.identity, () =>
                FaceRay("roof drawer 1's face, half out", false, N.RoofDrawerBox, P(R.ShelfX0 + .5, R.Roof + 1, R.DrawerZ[0]), e1));
            FaceRay("the crown chest's west face", false, N.Chest, P(R.ChestX0 - 1.5, R.RoofHigh + 1, (R.ChestZ0 + R.ChestZ1) / 2), e1);
            FaceRay("the crown chest's south face", false, N.Chest, P((R.ChestX0 + R.ChestX1) / 2, R.RoofHigh + 1, R.ChestZ0 - .4), n1);
            // A face drawer's body, out (its neighbours in): the strip of its side between its front and the face.
            int file = R.ClimbFiles / 2;
            Posed(content.Find(N.ClimbDrawer(file)), new Vector3(0f, 0f, -(float)R.ClimbDrawerTravel), Quaternion.identity, () =>
            {
                float z = (float)(R.ClimbFaceFrontZ - (R.ClimbDrawerTravel - R.ClimbPlate) / 2), x = (float)R.ClimbFileX(file), half = (float)R.ClimbFileWide / 2;
                FaceRay("face drawer " + file + "'s body, out, from the west", false, N.ClimbDrawerBody(file), new Vector3(x - half - .3f, band, z), e1);
                FaceRay("face drawer " + file + "'s body, out, from the east", false, N.ClimbDrawerBody(file), new Vector3(x + half + .3f, band, z), w1);
            });
            // The hammer heads, hanging.
            for (int i = 0; i < R.HammerAxleZ.Length; i++)
                FaceRay("hammer " + (i + 1) + "'s head", false, N.HammerHead, P(R.HammerAxleX, R.Gallery + .8, R.HammerAxleZ[i] - 3), n1);
            // The door leaves, parked along the wall and the rail, and one shut across its half.
            for (int b = 0; b < R.BulkheadZ.Length; b++)
            {
                var at = P(R.LowPathX, R.Ground + 1.5, R.BulkheadZ[b] + R.BulkheadLeafLength / 2);
                FaceRay("door " + (b + 1) + "'s west leaf, parked", false, N.DoorLeafBox, at, w1);
                FaceRay("door " + (b + 1) + "'s east leaf, parked", false, N.DoorLeafBox, at, e1);
            }
            Posed(content.Find(N.DoorLeaf(0, -1)), Vector3.zero, Quaternion.Euler(0f, 90f, 0f), () =>
                FaceRay("door 1's west leaf, shut", false, N.DoorLeafBox, P(R.LowPathX - R.BulkheadHalfWidth / 2, R.Ground + 1.5, R.BulkheadZ[0] - 1.5), n1));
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
            // The leaves, raised, from the belt.
            double beltMid = (R.StripBeltX0 + R.StripBeltX1) / 2;
            foreach (var plate in content.GetComponentsInChildren<VaultPlate>(true))
            {
                if (plate.Deck == null) continue;
                int row = Nearest(R.PlateHingeX, L(plate.transform.position).x);
                float z = SectionBox(plate.Deck).center.z;
                Raised(plate, () => FaceRay(Name(plate.transform) + " raised, from the belt", false, VaultPlate.DeckName, P(beltMid, R.Gallery + .8, z), row == 0 ? w1 : e1));
            }
            // The rails a pawn presses against on the safe branch, the low path's, J1's; the hall's wall and the runout's.
            float rail = (float)R.Gallery + .6f;
            FaceRay("the court's west rail", false, "RV rail court W-N", new Vector3((float)R.CourtX0 + 1f, rail, (float)((R.BridgeZ1 + R.CourtZ1) / 2)), w1);
            FaceRay("the court's east rail", false, "RV rail court E", new Vector3((float)R.CourtX1 - 1f, rail, (float)((R.CourtZ0 + R.PressBandZ0) / 2)), e1);
            FaceRay("the court's south rail", false, "RV rail court S", new Vector3((float)R.PressX, rail, (float)R.CourtZ0 + 1f), s1);
            FaceRay("the strip's west rail", false, "RV rail strip W", new Vector3((float)R.StripX0 + .5f, rail, (float)((R.StripZ0 + R.StripZ1) / 2)), w1);
            FaceRay("the strip's east rail", false, "RV rail strip E", new Vector3((float)R.StripX1 - .5f, rail, (float)((R.StripZ0 + R.StripZ1) / 2)), e1);
            FaceRay("the bridge's south rail", false, "RV rail bridge S", new Vector3((float)((R.BridgeX0 + R.BridgeX1) / 2), rail, (float)((R.BridgeZ0 + R.BridgeZ1) / 2)), s1);
            FaceRay("the bridge's north rail", false, "RV rail bridge N", new Vector3((float)((R.BridgeX0 + R.BridgeX1) / 2), rail, (float)((R.BridgeZ0 + R.BridgeZ1) / 2)), n1);
            FaceRay("J1's north rail", false, "RV rail J1 N-E", P((R.WalkX1 + R.J1X1) / 2, R.Gallery + .6, R.J1Z1 - 1), n1);
            FaceRay("J1's west rail over stair 1 (B-G3)", false, "RV rail J1 W", P(R.J1X0 + 1, R.Gallery + .6, (R.J1Z0 + R.WingZ0) / 2), w1);
            FaceRay("the low path's rail", false, "RV rail low path E", P(R.LowPathX1 - 1, R.Ground + .6, (R.BarZ[2] + R.BulkheadZ[0]) / 2), e1);
            FaceRay("the hall's west wall, from the low path", false, "RV wall W", P(R.LowPathX0 + 1, R.Ground + 1.5, (R.BarZ[2] + R.BulkheadZ[0]) / 2), w1);
            FaceRay("the east gallery's west rail", false, "RV rail gallery W", P(R.Stair2X0 + 1, R.Terrace + .6, (R.Stair2Z1 + R.GalleryZ1) / 2), w1);

            // R927 (v5): the key's bit (hanging), fork 3's decks and rims, Act 3's walls, rails and machines.
            FaceRay("the gold key's bit, hanging", false, N.KeyBit, P(R.KeyPivotX - 1.5, R.KeyPivotY - R.KeyShaft, R.KeyPivotZ), e1);
            FaceRay("the terrace's north rail", false, "RV rail terrace N-2", P((R.ChandelierLipX1 + R.CartX0[0]) / 2, R.Terrace + .6, R.TerraceZ1 - 1), n1);
            FaceRay("chandelier 1's deck's side, from the launch lip", false, N.ChandelierDeck, P(R.ChandelierX, R.ChandelierTop - R.ChandelierThick / 2, R.TerraceZ1 - .3), n1);
            for (int track = 0; track < R.CartX0.Length; track++)
                FaceRay("cart " + (track == 0 ? "A" : "B") + "'s west rim, from its deck", false, N.CartRim + " W",
                        P(R.CartX(track), R.CartTop + R.CartRimTall / 2, R.CartSouthZ0 + R.CartLong / 2), w1);
            FaceRay("the hall's north wall, from the mint landing", false, "RV wall N-W", P(-R.MintHallHalf - 2, R.Terrace + 1, R.MintLandingZ1 - 1), n1);
            FaceRay("the mint landing's north rail beside the ramp", false, "RV rail mint landing N-W", P((-R.MintHallHalf + R.RampX0) / 2, R.Terrace + .6, R.MintLandingZ1 - 1), n1);
            FaceRay("the coin chute ramp's west rail", false, "RV rail ramp W", P(R.RampX0 + 1, R.RollProfile(R.RampRollProfileZ, R.RampRollProfileY, 150) + .6, 150), w1);
            FaceRay("the minting line's west wall", false, "RV minting line wall W", P(R.MintLineX0 + 1, R.Mint + 1, (R.MintLineZ0 + R.MintLineZ1) / 2), w1);
            FaceRay("the minting line's east wall", false, "RV minting line wall E", P(R.MintLineX1 - 1, R.Mint + 1, (R.MintLineZ0 + R.MintLineZ1) / 2), e1);
            FaceRay("the mint hall's west wall, from the scale room", false, "RV mint wall W", P(R.ScaleRoomX0 + .5, R.Mint + 1, R.PanZ), w1);
            FaceRay("the balcony's face, from the scale room between the pans", false, N.Balcony, P(0, R.Mint + 1, R.BalconyZ0 - 1), n1);
            FaceRay("the door wall's west part, from the balcony", false, "RV door wall W", P(R.BalconyX0 + 2, R.Finale + 1, R.DoorWallZ0 - 1), n1);
            FaceRay("the board's west wall", false, "RV board wall W", P(R.BoardX0 + 1, R.Finale + 1, (R.BoardZ0 + R.BoardZ1) / 2), w1);
            FaceRay("the runout's west wall", false, "RV runout wall W", P(-R.RunoutHalf + 1, R.Finale + 1, (R.RunoutZ0 + R.ArchZ0) / 2), w1);
            // A stamp's die down, from the pocket after it; a pan's column with the pan up, from the room's floor beside its hole;
            // a pan's deck's side with the pan down (the 0.25 m step).
            for (int k = 0; k + 1 < R.StampZ.Length; k++)
            {
                int kk = k;
                Posed(content.Find(N.Stamp(kk)), P(0, -R.StampDrop, 0), Quaternion.identity, () =>
                    FaceRay("stamp " + (kk + 1) + "'s die, down, from the pocket after it", false, N.StampBox, P(0, R.Mint + .6, R.StampPocketZ0(kk) + .5), s1));
            }
            for (int p = 0; p < R.PanX.Length; p++)
            {
                int pp = p;
                double outside = R.PanX[pp] - Math.Sign(R.PanX[pp]) * (R.PanDiameter / 2 + .6);
                var toward = R.PanX[pp] > outside ? e1 : w1;
                FaceRay("pan " + (pp == 0 ? "A" : "B") + "'s deck's side, down", false, N.PanDeck, P(outside, R.PanDownTop - R.PanThick / 2, R.PanZ), toward);
                Posed(content.Find(N.Pan(pp)), P(0, R.PanUpTop - R.PanDownTop, 0), Quaternion.identity, () =>
                    FaceRay("pan " + (pp == 0 ? "A" : "B") + "'s column, the pan up", false, N.PanColumn, P(outside, R.Mint + .6, R.PanZ), toward));
            }
            // The round door: its disc shut, from the balcony; open, the doorway's sides from its middle.
            var disc = content.Find(N.VaultDoor);
            var shut = P(0, R.Finale + R.DoorCentreAbove, R.DoorZ);
            if (disc != null)
            {
                Posed(disc, shut - disc.localPosition, Quaternion.Inverse(disc.localRotation), () =>
                    FaceRay("the round door's disc, shut, from the balcony", false, N.VaultDoorDisc, P(0, R.Finale + R.DoorCentreAbove, R.DoorWallZ0 - 1), n1));
                var open = Quaternion.AngleAxis(-(float)(R.DoorTravel / R.DoorRadius * 180 / Math.PI), Vector3.forward);
                Posed(disc, shut + P(R.DoorTravel, 0, 0) - disc.localPosition, Quaternion.Inverse(disc.localRotation) * open, () =>
                {
                    var middle = P(0, R.Finale + R.DoorCentreAbove, R.DoorZ);
                    foreach (int i in new[] { 2, 6, 10, 14 })
                    {
                        float a = i * 22.5f * Mathf.Deg2Rad;
                        FaceRay("the doorway's side at " + F(i * 22.5) + "°, the door open", false, "RV doorway corner " + i, middle, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f));
                    }
                });
            }
            else Check(false, "E16 no " + N.VaultDoor);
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
            Array.Clear(bars, 0, bars.Length); Array.Clear(barLogs, 0, barLogs.Length); Array.Clear(barShells, 0, barShells.Length);
            Array.Clear(doorLeaves, 0, doorLeaves.Length); Array.Clear(doorShoves, 0, doorShoves.Length); Array.Clear(doorBoxes, 0, doorBoxes.Length);
            Array.Clear(leafShells, 0, leafShells.Length); Array.Clear(shoveShells, 0, shoveShells.Length);
            Array.Clear(hammers, 0, hammers.Length); Array.Clear(heads, 0, heads.Length); Array.Clear(hammerShells, 0, hammerShells.Length);
            Array.Clear(faceDrawers, 0, faceDrawers.Length); Array.Clear(fronts, 0, fronts.Length); Array.Clear(drawerBodies, 0, drawerBodies.Length); Array.Clear(punches, 0, punches.Length);
            Array.Clear(roofDrawers, 0, roofDrawers.Length); Array.Clear(roofBoxes, 0, roofBoxes.Length); Array.Clear(roofShells, 0, roofShells.Length);
            Array.Clear(plates, 0, plates.Length); Array.Clear(decks, 0, decks.Length);
            Array.Clear(belts, 0, belts.Length); Array.Clear(beltBoxes, 0, beltBoxes.Length); Array.Clear(slatDrivers, 0, slatDrivers.Length);
            Array.Clear(headRead, 0, headRead.Length);
            die = null; dieBox = null; crush = null; wave = null;
            // R927 (v5)
            Array.Clear(pistons, 0, pistons.Length); Array.Clear(pistonTops, 0, pistonTops.Length);
            goldKey = null; keyBit = null; keyShell = null;
            Array.Clear(chandeliers, 0, chandeliers.Length); Array.Clear(carts, 0, carts.Length); Array.Clear(cartDecks, 0, cartDecks.Length);
            Array.Clear(stamps, 0, stamps.Length); Array.Clear(stampBoxes, 0, stampBoxes.Length); Array.Clear(stampShells, 0, stampShells.Length);
            Array.Clear(pans, 0, pans.Length); Array.Clear(panDecks, 0, panDecks.Length); Array.Clear(panColumns, 0, panColumns.Length);
            beam = null; vaultDisc = null; vaultShove = null; vaultDiscBody = null; vaultShoveShell = null;
            Array.Clear(tiles, 0, tiles.Length); Array.Clear(tileBoxes, 0, tileBoxes.Length); Array.Clear(tileShells, 0, tileShells.Length);
            Array.Clear(spawners, 0, spawners.Length); Array.Clear(rollEmerge, 0, rollEmerge.Length);
            Array.Clear(discRead, 0, discRead.Length);
            foreach (var list in rolls) list.Clear();
            mintTop = scaleUnder = float.NaN;
            cues.Clear(); gold.Clear(); spans.Clear();
            foreach (var list in slats) list.Clear();
            foreach (var list in slatAlong) list.Clear();
            foreach (var list in slatCross) list.Clear();
            slatClock = double.NaN;
            cueStates.Clear(); probes.Clear(); trials.Clear(); trialHits.Clear(); trialFalls.Clear();
            probeIndex = 0; probeWaiting = false; trialIndex = 0; trialStage = 0; spanMargin = double.NaN; spanLimit = "";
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
        static readonly Transform[] bars = new Transform[R.BarZ.Length];
        static readonly Collider[] barLogs = new Collider[R.BarZ.Length];
        static readonly YardImpact[] barShells = new YardImpact[R.BarZ.Length];
        static readonly Transform[,] doorLeaves = new Transform[R.BulkheadZ.Length, 2], doorShoves = new Transform[R.BulkheadZ.Length, 2];
        static readonly Collider[,] doorBoxes = new Collider[R.BulkheadZ.Length, 2];
        static readonly YardImpact[,] leafShells = new YardImpact[R.BulkheadZ.Length, 2], shoveShells = new YardImpact[R.BulkheadZ.Length, 2];
        static readonly Transform[] hammers = new Transform[R.HammerAxleZ.Length];
        static readonly Collider[] heads = new Collider[R.HammerAxleZ.Length];
        static readonly YardImpact[] hammerShells = new YardImpact[R.HammerAxleZ.Length];
        static readonly Transform[] faceDrawers = new Transform[R.ClimbFiles];
        static readonly Collider[] fronts = new Collider[R.ClimbFiles], drawerBodies = new Collider[R.ClimbFiles];
        static readonly VaultDrawerPunch[] punches = new VaultDrawerPunch[R.ClimbFiles];
        static readonly Transform[] roofDrawers = new Transform[R.DrawerZ.Length];
        static readonly Collider[] roofBoxes = new Collider[R.DrawerZ.Length];
        static readonly YardImpact[] roofShells = new YardImpact[R.DrawerZ.Length];
        static readonly VaultPlate[,] plates = new VaultPlate[2, R.PlateCount];
        static readonly Collider[,] decks = new Collider[2, R.PlateCount];
        static readonly VaultBeltSurface[] belts = new VaultBeltSurface[R.BeltCount];
        static readonly Collider[] beltBoxes = new Collider[R.BeltCount];
        static readonly VaultSlats[] slatDrivers = new VaultSlats[R.BeltCount];
        static readonly List<ObstacleSpan> spans = new List<ObstacleSpan>();
        static Transform die;
        static Collider dieBox;
        static YardImpact crush;
        static VaultPressWave wave;
        static float groundTop, walkwayTop, courtTop;
        // R927 (v5): the piston rows (row TowerPistonFirst + i, lane 0 the west one) and their tops; the gold key, its bit and its
        // shell; the chandeliers; the carts and their decks; the stamps, their dies and shells; the pans, their decks and
        // columns; the balance beam; the round door's disc and its shove; the board's tiles (1-based file and rank), their boxes
        // and shells; the rolls' spawners (0 the gallery's, 1 the ramp's); the minting line's floor and the scale room floor's
        // underside.
        const int PistonRows = R.TowerCount - R.TowerPistonFirst + 1;
        static readonly Transform[,] pistons = new Transform[PistonRows, 2];
        static readonly Collider[,] pistonTops = new Collider[PistonRows, 2];
        static Transform goldKey;
        static Collider keyBit;
        static YardImpact keyShell;
        static readonly VaultTipDeck[] chandeliers = new VaultTipDeck[R.ChandelierZ.Length];
        static readonly Transform[] carts = new Transform[R.CartX0.Length];
        static readonly Collider[] cartDecks = new Collider[R.CartX0.Length];
        static readonly Transform[] stamps = new Transform[R.StampZ.Length];
        static readonly Collider[] stampBoxes = new Collider[R.StampZ.Length];
        static readonly YardImpact[] stampShells = new YardImpact[R.StampZ.Length];
        static readonly Transform[] pans = new Transform[R.PanX.Length];
        static readonly Collider[] panDecks = new Collider[R.PanX.Length], panColumns = new Collider[R.PanX.Length];
        static Transform beam, vaultDisc, vaultShove;
        static Collider vaultDiscBody;
        static YardImpact vaultShoveShell;
        static readonly Transform[,] tiles = new Transform[R.BoardFiles + 1, R.BoardRanks + 1];
        static readonly Collider[,] tileBoxes = new Collider[R.BoardFiles + 1, R.BoardRanks + 1];
        static readonly YardImpact[,] tileShells = new YardImpact[R.BoardFiles + 1, R.BoardRanks + 1];
        static readonly RollingSpawner[] spawners = new RollingSpawner[2];
        static float mintTop, scaleUnder;

        static readonly string[] SpawnerNames = { N.GalleryRolls, N.RampRolls }, RollNames = { N.GalleryRoll, N.RampRoll }, GlowNames = { N.GalleryRollGlow, N.RampRollGlow };

        // The carts' tracks' middle lines, and a belt's floor.
        static double[] CartMiddles() => Enumerable.Range(0, R.CartX0.Length).Select(R.CartX).ToArray();

        static string BeltName(int b) => b == R.BeltBridge ? N.BridgeBelt : b == R.BeltStrip ? N.StripBelt : N.LowBelt;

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

        enum CueKind { Bar, Door, Hammer, File, RoofDrawer, Press, Belt, Leaf, Tower, Key, Chandelier, Cart, Stamp, Pan, DoorLamp, Countdown, Board }

        // A live cue: its kind and the index (and side, end or rank) its rule takes - a piston row's ring Index k and Side the
        // lane, a cart lamp Index the track and Side the end, a board rim Index the file and Side the rank.
        sealed class CueRef
        {
            public string Name;
            public CueKind Kind;
            public int Index, Side;
            public Renderer[] Renderers;
            public TextMesh Text;
        }

        // How many cues of each kind spec v5 has (E11 counts the VaultCues, P8 each kind): a lamp each side of each bar, a strip
        // each half of each door, a patch a hammer, a lamp a file and a roof drawer, the press band, a strip across each belt's
        // mouth, a rim a leaf; R927 (v5) a ring a piston row and lane and J1's two edge lamps (TowerCue), the key's lamp on each
        // lane, a rim a chandelier, a lamp at each end of each cart track, a band a stamp, a rim a pan, the round door's
        // countdown lamps (3 · 2 · 1, DoorLampCue n = 1..DoorLamps) and its two countdown texts (R725's, either side of the
        // opening), a rim a tile.
        const int DoorLamps = 3, DoorTexts = 2;

        static Dictionary<CueKind, int> CueCounts() => new Dictionary<CueKind, int>
        {
            { CueKind.Bar, 2 * R.BarZ.Length }, { CueKind.Door, 2 * R.BulkheadZ.Length }, { CueKind.Hammer, R.HammerAxleZ.Length }, { CueKind.File, R.ClimbFiles },
            { CueKind.RoofDrawer, R.DrawerZ.Length }, { CueKind.Press, 1 }, { CueKind.Belt, R.BeltCount }, { CueKind.Leaf, 2 * R.PlateCount },
            { CueKind.Tower, 2 * PistonRows + 2 }, { CueKind.Key, 2 }, { CueKind.Chandelier, R.ChandelierZ.Length }, { CueKind.Cart, 2 * R.CartX0.Length },
            { CueKind.Stamp, R.StampZ.Length }, { CueKind.Pan, R.PanX.Length }, { CueKind.DoorLamp, DoorLamps }, { CueKind.Countdown, DoorTexts },
            { CueKind.Board, R.BoardFiles * (R.BoardRanks - 2) },
        };

        static readonly List<CueRef> cues = new List<CueRef>();
        static readonly List<Renderer> gold = new List<Renderer>();
        static readonly List<Transform>[] slats = { new List<Transform>(), new List<Transform>(), new List<Transform>() };
        static int partsFound, partsWanted;

        // One part the Play checks need: counted, and a failure when it is missing.
        static void Need(bool ok, string what)
        {
            partsWanted++;
            if (ok) partsFound++;
            else Check(false, "P1 no " + what);
        }

        static void Named(Transform t, string wanted) => Expect("P1 every part named as the index it stands at", t.name == wanted, Name(t) + " stands as " + wanted);

        // A moving part's hit: exactly one YardImpact under its root (PITFALLS #95), named after its part (the die's is
        // VaultPressWave's CrushName, which the wave finds it by).
        static YardImpact OneShell(Transform root, string name = null)
        {
            var shells = root.GetComponentsInChildren<YardImpact>(true);
            Expect("P2 one hit shell a moving part", shells.Length == 1, Name(root) + ": " + shells.Length);
            if (shells.Length > 0) Expect("P2 every shell named after its part", shells[0].name == (name ?? N.Hit(root.name)), Name(shells[0].transform));
            return shells.FirstOrDefault();
        }

        // R927 (v5): a moving floor - a piston row, a chandelier, a cart, a pan - the balance beam and the round door's disc (its
        // shove rides the sibling) carry no hit shell.
        static void NoShell(Transform root) =>
            Expect("P2 no hit shell on the moving floors (the piston rows, the chandeliers, the carts, the pans), the beam or the round door's disc",
                   root.GetComponentsInChildren<YardImpact>(true).Length == 0, Name(root));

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
            var middles = CartMiddles();
            foreach (var mover in content.GetComponentsInChildren<VaultMover>(true))
            {
                var t = mover.transform;
                var at = L(t.position);
                string n = t.name;
                if (n.StartsWith("RV bar "))
                {
                    int k = Nearest(R.BarZ, at.z);
                    if (bars[k] != null) { Check(false, "P1 two bars at z " + F(R.BarZ[k])); continue; }
                    bars[k] = t;
                    barLogs[k] = Part(t, N.BarLog);
                    barShells[k] = OneShell(t);
                    Named(t, N.Bar(k));
                }
                else if (n.StartsWith("RV door "))
                {
                    int b = Nearest(R.BulkheadZ, at.z), s = at.x < (float)R.LowPathX ? 0 : 1, side = s == 0 ? -1 : 1;
                    bool shove = n.Contains(" shove ");
                    if ((shove ? doorShoves[b, s] : doorLeaves[b, s]) != null) { Check(false, "P1 two door " + (shove ? "shoves" : "leaves") + " at " + V(at)); continue; }
                    if (shove)
                    {
                        doorShoves[b, s] = t;
                        shoveShells[b, s] = OneShell(t);
                        Named(t, N.DoorShove(b, side));
                    }
                    else
                    {
                        doorLeaves[b, s] = t;
                        doorBoxes[b, s] = Part(t, N.DoorLeafBox);
                        leafShells[b, s] = OneShell(t);
                        Named(t, N.DoorLeaf(b, side));
                    }
                }
                else if (n.StartsWith("RV face drawer "))
                {
                    int k = R.ClimbFileAt(at.x);
                    if (k < 0 || faceDrawers[k] != null) { Check(false, "P1 a face drawer out of its place: " + Name(t) + " at " + V(at)); continue; }
                    faceDrawers[k] = t;
                    fronts[k] = Part(t, N.ClimbDrawerFront(k));
                    drawerBodies[k] = Part(t, N.ClimbDrawerBody(k));
                    punches[k] = t.GetComponentInChildren<VaultDrawerPunch>(true);
                    Expect("P2 a face drawer's one hit its punch (no YardImpact), named after it", t.GetComponentsInChildren<YardImpact>(true).Length == 0 &&
                           t.GetComponentsInChildren<VaultDrawerPunch>(true).Length == 1 && punches[k].name == N.Hit(t.name), Name(t));
                    Named(t, N.ClimbDrawer(k));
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
                else if (n == N.PressDie && die == null)
                {
                    die = t;
                    dieBox = Part(t, N.PressDieBox);
                    crush = OneShell(t, VaultPressWave.CrushName);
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
                else if (n == N.Key && goldKey == null)
                {
                    goldKey = t;
                    keyBit = Part(t, N.KeyBit);
                    keyShell = OneShell(t);
                }
                else if (n.StartsWith("RV cart "))
                {
                    int track = Nearest(middles, at.x);
                    if (carts[track] != null) { Check(false, "P1 two carts on track " + track); continue; }
                    carts[track] = t;
                    cartDecks[track] = Part(t, N.CartDeck);
                    NoShell(t);
                    Named(t, N.Cart(track));
                }
                else if (n.StartsWith("RV stamp "))
                {
                    int k = Nearest(R.StampZ, at.z);
                    if (stamps[k] != null) { Check(false, "P1 two stamps at z " + F(R.StampZ[k])); continue; }
                    stamps[k] = t;
                    stampBoxes[k] = Part(t, N.StampBox);
                    stampShells[k] = OneShell(t);
                    Named(t, N.Stamp(k));
                }
                else if (n.StartsWith("RV scale pan "))
                {
                    int p = Nearest(R.PanX, at.x);
                    if (pans[p] != null) { Check(false, "P1 two pans at x " + F(R.PanX[p])); continue; }
                    pans[p] = t;
                    panDecks[p] = Part(t, N.PanDeck);
                    panColumns[p] = Part(t, N.PanColumn);
                    NoShell(t);
                    Named(t, N.Pan(p));
                }
                else if (n == N.ScalesBeam && beam == null)
                {
                    beam = t;
                    NoShell(t);
                    Expect("P2 the balance beam is pictures only (no collider)", t.GetComponentsInChildren<Collider>(true).Length == 0, Name(t));
                }
                else if (n == N.VaultDoorShove && vaultShove == null)
                {
                    vaultShove = t;
                    vaultShoveShell = OneShell(t);
                }
                else if (n == N.VaultDoor && vaultDisc == null)
                {
                    vaultDisc = t;
                    vaultDiscBody = Part(t, N.VaultDoorDisc);
                    NoShell(t);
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
            foreach (var tip in content.GetComponentsInChildren<VaultTipDeck>(true))
            {
                var t = tip.transform;
                int k = Nearest(R.ChandelierZ, L(t.position).z);
                if (chandeliers[k] != null) { Check(false, "P1 two chandeliers at z " + F(R.ChandelierZ[k])); continue; }
                chandeliers[k] = tip;
                NoShell(t);
                Named(t, N.Chandelier(k));
            }
            foreach (var plate in content.GetComponentsInChildren<VaultPlate>(true))
            {
                var at = L(plate.transform.position);
                int row = Nearest(R.PlateHingeX, at.x);
                var deck = plate.Deck != null ? plate.Deck : plate.GetComponentsInChildren<CourseFloor>(true).Select(f => f.GetComponent<Collider>()).FirstOrDefault(c => c != null);
                float cz = deck != null ? SectionBox(deck).center.z : at.z;
                int i = Mathf.RoundToInt((cz - (float)(R.PlateZ0 + R.PlatePitch / 2)) / (float)R.PlatePitch);
                if (i < 0 || i >= R.PlateCount || plates[row, i] != null) { Check(false, "P1 a leaf out of its place: " + Name(plate.transform) + " at " + V(at)); continue; }
                plates[row, i] = plate;
                decks[row, i] = deck;
                Named(plate.transform, N.Leaf(row, i));
                Expect("P1 every leaf runs its own row's rule", plate.Row == row, Name(plate.transform) + " runs row " + plate.Row + ", stands in row " + row);
                Expect("P2 no hit shell on a leaf (it tips its riders off)", plate.GetComponentsInChildren<YardImpact>(true).Length == 0, Name(plate.transform));
            }
            foreach (var surface in content.GetComponentsInChildren<VaultBeltSurface>(true))
            {
                int b = surface.Belt;
                if (b < 0 || b >= R.BeltCount || belts[b] != null) { Check(false, "P6 a belt nobody expects: " + Name(surface.transform) + " (belt " + b + ")"); continue; }
                belts[b] = surface;
                beltBoxes[b] = surface.GetComponent<Collider>();
                Named(surface.transform, BeltName(b));
            }
            foreach (var driver in content.GetComponentsInChildren<VaultSlats>(true))
            {
                int b = driver.Belt;
                if (b < 0 || b >= R.BeltCount || slatDrivers[b] != null) { Check(false, "P8 slats nobody expects: " + Name(driver.transform)); continue; }
                slatDrivers[b] = driver;
            }
            foreach (var spawner in content.GetComponentsInChildren<RollingSpawner>(true))
            {
                int i = Array.IndexOf(SpawnerNames, spawner.name);
                if (i < 0 || spawners[i] != null) { Check(false, "P1 a roll spawner nobody expects: " + Name(spawner.transform)); continue; }
                spawners[i] = spawner;
            }
            spans.AddRange(content.GetComponentsInChildren<ObstacleSpan>(true));
            wave = content.GetComponentInChildren<VaultPressWave>(true);
            CollectCues(middles);
            groundTop = FloorAt(P(R.LowPathX, R.Ground, (R.BarZ[R.BarZ.Length - 1] + R.BulkheadZ[0]) / 2));
            walkwayTop = FloorAt(P(R.HammerAxleX, R.Gallery, (R.HammerAxleZ[0] + R.HammerAxleZ[R.HammerAxleZ.Length - 1]) / 2));
            courtTop = FloorAt(P(R.PressX, R.Gallery, (R.CourtZ0 + R.PressBandZ0) / 2));
            mintTop = FloorAt(P((R.MintLineX0 + R.MintLineX1) / 2, R.Mint, (R.StampPocketZ0(0) + R.StampPocketZ1(0)) / 2));
            var room = NamedCollider(N.ScaleRoom);
            scaleUnder = room != null ? SectionBox(room).min.y : float.NaN;
            for (int i = 0; i < hammers.Length; i++)
                if (hammers[i] != null && !float.IsNaN(walkwayTop))
                    Measure("P1 hammer axles where RoyalVaultRules has them (0.02 m)",
                            Vector3.Distance(L(hammers[i].position), new Vector3((float)R.HammerAxleX, walkwayTop + (float)R.HammerAxleAbove, (float)R.HammerAxleZ[i])), .02, Name(hammers[i]));

            partsFound = partsWanted = 0;
            for (int k = 0; k < bars.Length; k++) Need(bars[k] != null && barLogs[k] != null && barShells[k] != null, "bar " + (k + 1) + " with its log and shell");
            for (int b = 0; b < R.BulkheadZ.Length; b++)
                for (int s = 0; s < 2; s++)
                {
                    string which = "door " + (b + 1) + (s == 0 ? " W" : " E");
                    Need(doorLeaves[b, s] != null && doorBoxes[b, s] != null && leafShells[b, s] != null, which + " leaf with its box and shell");
                    Need(doorShoves[b, s] != null && shoveShells[b, s] != null, which + " shove with its shell");
                }
            for (int i = 0; i < hammers.Length; i++) Need(hammers[i] != null && heads[i] != null && hammerShells[i] != null, "hammer " + (i + 1) + " with its head and shell");
            for (int k = 0; k < faceDrawers.Length; k++) Need(faceDrawers[k] != null && fronts[k] != null && drawerBodies[k] != null && punches[k] != null, "face drawer " + k + " with its front, body and punch");
            for (int i = 0; i < roofDrawers.Length; i++) Need(roofDrawers[i] != null && roofBoxes[i] != null && roofShells[i] != null, "roof drawer " + (i + 1) + " with its box and shell");
            Need(die != null && dieBox != null && crush != null, "press die with its box and crush shell");
            Need(wave != null, "press wave");
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < R.PlateCount; i++) Need(plates[row, i] != null && decks[row, i] != null, "leaf " + N.Leaf(row, i) + " with its deck");
            for (int b = 0; b < R.BeltCount; b++)
            {
                Need(belts[b] != null && beltBoxes[b] != null, "belt " + b + " (" + BeltName(b) + ")");
                Need(slatDrivers[b] != null && slats[b].Count > 0, "belt " + b + "'s slats");
            }
            for (int i = 0; i < PistonRows; i++)
                for (int s = 0; s < 2; s++) Need(pistons[i, s] != null && pistonTops[i, s] != null, N.CoinPiston(R.TowerPistonFirst + i, s == 0 ? -1 : 1) + " with its top");
            Need(goldKey != null && keyBit != null && keyShell != null, N.Key + " with its bit and shell");
            for (int k = 0; k < chandeliers.Length; k++) Need(chandeliers[k] != null && chandeliers[k].Deck != null, N.Chandelier(k) + " with its deck");
            for (int track = 0; track < carts.Length; track++) Need(carts[track] != null && cartDecks[track] != null, N.Cart(track) + " with its deck");
            for (int k = 0; k < stamps.Length; k++) Need(stamps[k] != null && stampBoxes[k] != null && stampShells[k] != null, N.Stamp(k) + " with its die and shell");
            for (int p = 0; p < pans.Length; p++) Need(pans[p] != null && panDecks[p] != null && panColumns[p] != null, N.Pan(p) + " with its deck and column");
            Need(beam != null, N.ScalesBeam);
            Need(vaultDisc != null && vaultDiscBody != null, N.VaultDoor + " with its disc");
            Need(vaultShove != null && vaultShoveShell != null, N.VaultDoorShove + " with its shell");
            for (int file = 1; file <= R.BoardFiles; file++)
                for (int rank = 2; rank < R.BoardRanks; rank++)
                    Need(tiles[file, rank] != null && tileBoxes[file, rank] != null && tileShells[file, rank] != null, N.BoardTile(file, rank) + " with its box and shell");
            for (int i = 0; i < spawners.Length; i++) Need(spawners[i] != null, SpawnerNames[i]);
            Need(!float.IsNaN(groundTop) && !float.IsNaN(walkwayTop) && !float.IsNaN(courtTop) && !float.IsNaN(mintTop) && !float.IsNaN(scaleUnder),
                 "the low path's, the walkway's, the court's, the minting line's or the scale room's floor");
            foreach (var pair in CueCounts())
            {
                int n = cues.Count(c => c.Kind == pair.Key);
                Check(n == pair.Value, "P8 " + n + " " + pair.Key.ToString().ToLowerInvariant() + " cues (" + pair.Value + " wanted)");
            }
            Log("Found " + partsFound + " of " + partsWanted + " parts; " + cues.Count + " live cues, " + string.Join(" + ", slats.Select(s => s.Count)) + " belt slats, " + gold.Count +
                " static gold cue renderers, " + spans.Count + " spans; floors: low path y " + F(groundTop) + ", walkway y " + F(walkwayTop) + ", court y " + F(courtTop) +
                ", minting line y " + F(mintTop) + ", the scale room's underside y " + F(scaleUnder) + "; clock " + F(ObstacleClock.Now) + " before freezing");
        }

        // Every VaultCue given its kind and the index its rule takes from where it stands (or the part it rides), every belt slat
        // to its belt, every other cue picture to the static gold ones - but the rolls' hole glows, which their spawners show
        // (Rolls reads them).
        static void CollectCues(double[] middles)
        {
            var doorLamps = new List<CueRef>();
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
                    if (!n.StartsWith("Cue door countdown ")) { Check(false, "P8 a text cue nobody reads: " + c.Name); continue; }
                    c.Kind = CueKind.Countdown;
                    Check(text != null, "P8 " + c.Name + " has no TextMesh");
                }
                else if (n.StartsWith("Cue bar lamp ")) { c.Kind = CueKind.Bar; c.Index = Nearest(R.BarZ, at.z); }
                else if (n.StartsWith("Cue door lamp ")) { c.Kind = CueKind.DoorLamp; doorLamps.Add(c); }
                else if (n.StartsWith("Cue door ")) { c.Kind = CueKind.Door; c.Index = Nearest(R.BulkheadZ, at.z); c.Side = at.x < (float)R.LowPathX ? -1 : 1; }
                else if (n.StartsWith("Cue hammer patch ")) { c.Kind = CueKind.Hammer; c.Index = Nearest(R.HammerAxleZ, at.z); }
                else if (n.StartsWith("Cue file lamp ")) { c.Kind = CueKind.File; c.Index = R.ClimbFileAt(at.x); }
                else if (n.StartsWith("Cue roof drawer face ")) { c.Kind = CueKind.RoofDrawer; c.Index = Nearest(R.DrawerZ, at.z); }
                else if (n == "Cue press band") c.Kind = CueKind.Press;
                else if (n == "Cue bridge belt") { c.Kind = CueKind.Belt; c.Index = R.BeltBridge; }
                else if (n == "Cue strip belt") { c.Kind = CueKind.Belt; c.Index = R.BeltStrip; }
                else if (n == "Cue low belt") { c.Kind = CueKind.Belt; c.Index = R.BeltLow; }
                else if (n.StartsWith("Cue leaf rim "))
                {
                    var owner = cue.GetComponentInParent<VaultPlate>(true);
                    c.Kind = CueKind.Leaf;
                    c.Index = Nearest(R.PlateHingeX, owner != null ? L(owner.transform.position).x : at.x);
                }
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
                else if (n.StartsWith("Cue key lamp ")) { c.Kind = CueKind.Key; c.Side = at.x < 0f ? -1 : 1; }
                else if (n.StartsWith("Cue chandelier rim "))
                {
                    var owner = cue.GetComponentInParent<VaultTipDeck>(true);
                    c.Kind = CueKind.Chandelier;
                    c.Index = Nearest(R.ChandelierZ, owner != null ? L(owner.transform.position).z : at.z);
                }
                else if (n.StartsWith("Cue cart ") && n.Contains(" lamp "))
                {
                    c.Kind = CueKind.Cart;
                    c.Index = Nearest(middles, at.x);
                    c.Side = at.z < (R.ChasmZ0 + R.ChasmZ1) / 2 ? R.CartSouth : R.CartNorth;
                }
                else if (n.StartsWith("Cue stamp band ")) { c.Kind = CueKind.Stamp; c.Index = Nearest(R.StampZ, at.z); }
                else if (n.StartsWith("Cue pan rim "))
                {
                    var owner = cue.GetComponentInParent<VaultMover>(true);
                    c.Kind = CueKind.Pan;
                    c.Index = Nearest(R.PanX, owner != null ? L(owner.transform.position).x : at.x);
                }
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
                if (r.name.StartsWith("Cue bridge slat ")) slats[R.BeltBridge].Add(r.transform);
                else if (r.name.StartsWith("Cue strip slat ")) slats[R.BeltStrip].Add(r.transform);
                else if (r.name.StartsWith("Cue low slat ")) slats[R.BeltLow].Add(r.transform);
                else if (GlowNames.Any(g => r.name.StartsWith(g + " "))) continue;
                else gold.Add(r);
            }
        }

        // ------------------------------------------------------------------ P2 hit shells and spans

        // The fastest a door leaf's free end moves as the Rules swing it (m/s): its shells must never knock down.
        static double LeafTipPeak()
        {
            double peak = 0, h = .005;
            for (double u = 0; u < R.BulkheadCycle; u += .005)
            {
                double t = T0 + u, turn = (R.BulkheadLeafAngle(0, -1, t + h) - R.BulkheadLeafAngle(0, -1, t - h)) / (2 * h);
                peak = Math.Max(peak, Math.Abs(turn) * Math.PI / 180 * R.BulkheadLeafLength);
            }
            return peak;
        }

        // R927 (v5): the fastest the round door's disc slides (m/s), and the fastest a tile's free edge swings (m/s): their
        // shells never knock down.
        static double DoorDiscPeak()
        {
            double peak = 0, h = .005;
            for (double u = 0; u < R.DoorPeriod; u += .005)
                peak = Math.Max(peak, Math.Abs(R.DoorOpen(T0 + u + h) - R.DoorOpen(T0 + u - h)) / (2 * h) * R.DoorTravel);
            return peak;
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

        // Which way a shell sends a body dead on its part's line (YardImpact: across its lane, to the centreSide's side).
        static Vector3 DeadCentre(YardImpact s) =>
            s.lane != null ? Vector3.Cross(Vector3.up, Flat(LDir(s.lane.forward)).normalized) * Mathf.Sign(s.centreSide) : Vector3.zero;

        static void Shells()
        {
            const float tight = 1e-4f;
            for (int k = 0; k < bars.Length; k++)
            {
                var s = barShells[k];
                if (s == null) continue;
                Expect("P2 the bars' hit as the Rules have it (BarPush, BarKnockdown, BarCooldown, BarLetThrough; a knockdown whenever it hits; straight back, no lift)",
                       Same(s.knockbackForce, R.BarPush) && Same(s.maxPush, R.BarPush) && Same(s.knockdownSeconds, R.BarKnockdown) && Same(s.cooldown, R.BarCooldown) &&
                       Same(s.ghostSeconds, R.BarLetThrough) && Mathf.Abs(s.knockdownSpeed - s.minSpeed) < tight && Mathf.Abs(s.lift) < tight && Mathf.Abs(s.alongShare - 1f) < tight &&
                       s.lane != null && Vector3.Angle(LDir(s.lane.forward), Vector3.back) < 1f && s.solid != null,
                       Name(s.transform) + ": " + Numbers(s));
            }
            double tip = LeafTipPeak();
            for (int b = 0; b < R.BulkheadZ.Length; b++)
                for (int si = 0; si < 2; si++)
                {
                    var leaf = leafShells[b, si];
                    var shove = shoveShells[b, si];
                    foreach (var s in new[] { leaf, shove })
                        if (s != null)
                            Expect("P2 the door leaves only shove, at BulkheadPush (their knockdown speed over the leaf tip's fastest, " + F(tip) + " m/s)",
                                   Same(s.maxPush, R.BulkheadPush) && s.knockdownSpeed > tip && s.solid != null && doorBoxes[b, si] != null && s.solid == doorBoxes[b, si],
                                   Name(s.transform) + ": " + Numbers(s));
                    if (leaf != null) Expect("P2 a leaf's shutting shell keeps the race's forward cut (course)", leaf.course == frame, Name(leaf.transform));
                    if (shove != null)
                        Expect("P2 a leaf's reopening shove pushes along +z, out of the parking zone, uncut (lane the section's way, no course)",
                               shove.lane != null && Vector3.Angle(LDir(shove.lane.forward), Vector3.forward) < 1f && shove.course == null && Mathf.Abs(shove.alongShare - 1f) < tight,
                               Name(shove.transform) + ": " + Numbers(shove));
                    if (shove != null)
                        Expect("P2 a leaf's reopening shove lets whoever it pushes through the leaf for the rest of the stroke (shoveThrough, ghostSeconds >= BulkheadLeg)",
                               shove.shoveThrough && shove.ghostSeconds >= R.BulkheadLeg - tight, Name(shove.transform) + ": shoveThrough " + shove.shoveThrough + ", ghost " + F(shove.ghostSeconds) + " s");
                    if (leaf != null)
                        Expect("P2 a leaf's shutting shell lets nobody through (it shoves them out of the quarter it sweeps)", !leaf.shoveThrough, Name(leaf.transform));
                }
            // R927 (v5 3.4): the hammers' knock-off - mostly sideways, off the rail-less walkway.
            double pass = 2 * R.HammerBodyHalfAngle / R.HammerDegreesPerSecond;
            foreach (var s in hammerShells)
                if (s != null)
                    Expect("P2 the hammers' hit as the Rules have it (HammerSidePush flat and at most, HammerAlongShare along the sweep and the rest out from the head's middle " +
                           "line, HammerLift up, every hit a knockdown of HammerKnockdown, let through for a whole pass at body height)",
                           Same(s.knockbackForce, R.HammerSidePush) && Same(s.maxPush, R.HammerSidePush) && Mathf.Abs(s.speedScale) < tight && Same(s.alongShare, R.HammerAlongShare) &&
                           s.lane == null && Same(s.lift, R.HammerLift) && Mathf.Abs(s.knockdownSpeed - s.minSpeed) < tight && Same(s.knockdownSeconds, R.HammerKnockdown) &&
                           s.ghostSeconds >= pass - tight && s.solid != null && s.course == frame,
                           Name(s.transform) + ": " + Numbers(s));
            foreach (var s in roofShells)
                if (s != null)
                    Expect("P2 the roof drawers' hit as the Rules have it (DrawerKnockdown, every hit a knockdown, straight across the ledge)",
                           Same(s.knockdownSeconds, R.DrawerKnockdown) && Mathf.Abs(s.minSpeed - s.knockdownSpeed) < tight && Mathf.Abs(s.alongShare - 1f) < tight,
                           Name(s.transform) + ": " + Numbers(s));
            if (crush != null && dieBox != null)
            {
                Expect("P2 the press's one crush shell as the Rules have it (PressCrushPush, PressKnockdown, out from the die's middle line)",
                       crush.name == VaultPressWave.CrushName && Same(crush.maxPush, R.PressCrushPush) && Same(crush.knockdownSeconds, R.PressKnockdown) &&
                       Mathf.Abs(crush.alongShare) < tight && crush.solid == dieBox, Name(crush.transform) + ": " + Numbers(crush));
                var box = crush.GetComponent<BoxCollider>();
                if (box != null)
                {
                    Bounds cb = SectionBox(box), db = SectionBox(dieBox);
                    double across = R.PressDieAcross / 2 + R.PressCrushBeyond, along = R.PressDieAlong / 2 + R.PressCrushBeyond;
                    Measure("P2 the crush shell reaches PressCrushBeyond past the die's faces and ends (0.02 m)",
                            Math.Max(Math.Max(Math.Abs(cb.min.x - (R.PressX - across)), Math.Abs(cb.max.x - (R.PressX + across))),
                                     Math.Max(Math.Abs(cb.min.z - (R.PressZ - along)), Math.Abs(cb.max.z - (R.PressZ + along)))), .02, Name(crush.transform));
                    Measure("P2 the crush shell reaches PressCrushBelow under the die (0.02 m)", Math.Abs(cb.min.y - (db.min.y - R.PressCrushBelow)), .02, Name(crush.transform));
                }
            }
            if (wave != null)
            {
                var so = new SerializedObject(wave);
                var configured = so.FindProperty("crush");
                var floor = so.FindProperty("floorLocalY");
                Expect("P2 the press wave knows the die's crush and the court's floor", configured != null && configured.objectReferenceValue == crush && floor != null &&
                       Same(floor.floatValue, R.Gallery), Name(wave.transform));
            }
            var wantPush = new Vector3(0f, (float)R.ClimbPunchLift, -(float)R.ClimbPunchPush);
            for (int k = 0; k < punches.Length; k++)
            {
                var p = punches[k];
                if (p == null || fronts[k] == null) continue;
                Check(p.File == k, "P2 face drawer " + k + "'s punch runs file " + p.File + "'s rule");
                Measure("P2 a face drawer's punch ClimbPunchPush toward -z and ClimbPunchLift up (0.001 m/s)", (LDir(p.Push) - wantPush).magnitude, .001, Name(p.transform), " m/s");
                var box = p.GetComponent<BoxCollider>();
                if (box == null) { Check(false, "P2 " + Name(p.transform) + " has no box"); continue; }
                Bounds pb = SectionBox(box), fb = SectionBox(fronts[k]);
                Measure("P2 a face drawer's punch box over its front, from the front's back to ClimbPunchReach in front of it (0.02 m)",
                        Math.Max(Math.Max(Math.Abs(pb.max.z - fb.max.z), Math.Abs(pb.min.z - (fb.min.z - (float)R.ClimbPunchReach))),
                                 Math.Max(Math.Max(Math.Abs(pb.min.x - fb.min.x), Math.Abs(pb.max.x - fb.max.x)), Math.Max(Math.Abs(pb.min.y - fb.min.y), Math.Abs(pb.max.y - fb.max.y)))),
                        .02, Name(p.transform));
                Check(box.isTrigger, "P2 " + Name(p.transform) + "'s box is not a trigger");
            }
            ShellsV5(tight);
            for (int i = 0; i < spawners.Length; i++)
                if (spawners[i] != null) RollSetup(i);
            Spans();
        }

        // R927 (v5): the gold key's, the stamps', the round door shove's and the tiles' shells.
        static void ShellsV5(float tight)
        {
            if (keyShell != null && keyBit is BoxCollider bit)
            {
                var s = keyShell;
                Expect("P2 the key's hit as the Rules have it (KeyPush flat and at most, KeyLift up, along the swing, every hit a knockdown of KeyKnockdown, judged by the " +
                       "bit at the part it touches, the knocked-down let through the bit)",
                       Same(s.knockbackForce, R.KeyPush) && Same(s.maxPush, R.KeyPush) && Mathf.Abs(s.speedScale) < tight && Same(s.lift, R.KeyLift) && Mathf.Abs(s.alongShare - 1f) < tight &&
                       s.lane == null && Mathf.Abs(s.knockdownSpeed - s.minSpeed) < tight && Same(s.knockdownSeconds, R.KeyKnockdown) && s.judgePart && s.solid == bit &&
                       s.ghostSeconds > tight && s.course == frame,
                       Name(s.transform) + ": " + Numbers(s));
                var box = s.GetComponent<BoxCollider>();
                if (box != null && goldKey != null)
                {
                    // In the key's own frame, whatever its swing: KeyShellBeyond past every face of the bit.
                    Bounds sb = LocalBox(goldKey, box), kb = LocalBox(goldKey, bit);
                    double beyond = R.KeyShellBeyond;
                    Measure("P2 the key's shell KeyShellBeyond past every face of its bit (0.01 m)",
                            Math.Max(Math.Max(Math.Abs(kb.min.x - sb.min.x - beyond), Math.Abs(sb.max.x - kb.max.x - beyond)),
                                     Math.Max(Math.Max(Math.Abs(kb.min.y - sb.min.y - beyond), Math.Abs(sb.max.y - kb.max.y - beyond)),
                                              Math.Max(Math.Abs(kb.min.z - sb.min.z - beyond), Math.Abs(sb.max.z - kb.max.z - beyond)))), .01, Name(s.transform));
                    Measure("P2 the key's bit KeyBitWide x KeyBitTall x KeyBitDeep, KeyShaft under the pivot (0.01 m)",
                            Math.Max(Math.Max(Math.Abs(kb.size.x - R.KeyBitWide), Math.Abs(kb.size.y - R.KeyBitTall)), Math.Max(Math.Abs(kb.size.z - R.KeyBitDeep), (kb.center - new Vector3(0f, -(float)R.KeyShaft, 0f)).magnitude)),
                            .01, Name(bit.transform));
                }
            }
            for (int k = 0; k < stampShells.Length; k++)
            {
                var s = stampShells[k];
                if (s == null || stampBoxes[k] == null) continue;
                var dead = DeadCentre(s);
                Expect("P2 every stamp's one crush shell as the crown press's (StampCrushPush flat and at most, StampKnockdown, out of the die's z band to the nearer side: across " +
                       "its lane, alongShare 0, dead centre -z; the die's box solid; the knocked-down let through; the race's forward cut)",
                       Same(s.knockbackForce, R.StampCrushPush) && Same(s.maxPush, R.StampCrushPush) && Mathf.Abs(s.speedScale) < tight && Same(s.knockdownSeconds, R.StampKnockdown) &&
                       Mathf.Abs(s.alongShare) < tight && s.lane != null && Vector3.Angle(Flat(LDir(s.lane.forward)), Vector3.right) < 1f && dead.z < -.99f && s.solid == stampBoxes[k] &&
                       s.ghostSeconds > tight && s.course == frame,
                       Name(s.transform) + ": " + Numbers(s) + ", dead centre " + V(dead));
                var box = s.GetComponent<BoxCollider>();
                if (box == null) continue;
                Bounds cb = SectionBox(box), db = SectionBox(stampBoxes[k]);
                double across = R.StampAcross / 2 + R.StampCrushBeyond, along = R.StampAlong / 2 + R.StampCrushBeyond, x = (R.MintLineX0 + R.MintLineX1) / 2;
                Measure("P2 every stamp's crush shell StampCrushBeyond past its die's faces and ends (0.02 m)",
                        Math.Max(Math.Max(Math.Abs(cb.min.x - (x - across)), Math.Abs(cb.max.x - (x + across))),
                                 Math.Max(Math.Abs(cb.min.z - (R.StampZ[k] - along)), Math.Abs(cb.max.z - (R.StampZ[k] + along)))), .02, Name(s.transform));
                Measure("P2 every stamp's crush shell StampCrushBelow under its die (0.02 m)", Math.Abs(cb.min.y - (db.min.y - R.StampCrushBelow)), .02, Name(s.transform));
                Measure("P2 every stamp's die StampAcross (but a hair) by StampTall by StampAlong (0.03 m)",
                        Math.Max(Math.Abs(db.size.x - R.StampAcross), Math.Max(Math.Abs(db.size.y - R.StampTall), Math.Abs(db.size.z - R.StampAlong))), .03, Name(stampBoxes[k].transform));
            }
            if (vaultShoveShell != null)
            {
                var s = vaultShoveShell;
                double fastest = DoorDiscPeak();
                Expect("P2 the round door's shove as the Rules have it (DoorShovePush flat and at most, DoorShoveLift up, out along -+z: alongShare 0, never a knockdown (over the " +
                       "disc's fastest, " + F(fastest) + " m/s), whoever it shoves let through the disc for the roll: shoveThrough with the disc among its solids)",
                       Same(s.knockbackForce, R.DoorShovePush) && Same(s.maxPush, R.DoorShovePush) && Mathf.Abs(s.speedScale) < tight && Same(s.lift, R.DoorShoveLift) &&
                       Mathf.Abs(s.alongShare) < tight && s.lane == null && s.knockdownSpeed > fastest && s.shoveThrough && s.ghostSeconds >= R.DoorRoll - tight &&
                       s.solid != null && s.alsoSolid != null && vaultDiscBody != null && s.alsoSolid.Contains(vaultDiscBody) && s.course == frame,
                       Name(s.transform) + ": " + Numbers(s));
                var box = s.GetComponent<BoxCollider>();
                if (box != null)
                {
                    // Over the doorway's depth and BodyHalf either side of the wall, from under the floor to over a jumping piece.
                    var cb = SectionBox(box);
                    Measure("P2 the round door's shove over the doorway's depth BodyHalf either side, from the floor to a standing piece's jump over it (0.02 m)",
                            Math.Max(Math.Max(cb.min.z - (R.DoorWallZ0 - R.BodyHalf), (R.DoorWallZ1 + R.BodyHalf) - cb.max.z),
                                     Math.Max(cb.min.y - R.Finale, R.Finale + R.HammerBodyTop + R.JumpApex - cb.max.y)), .02, Name(s.transform) + " " + V(cb.min) + ".." + V(cb.max));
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
            Log("P2: " + tileShellsRead + " tile shells read; the round door's disc at most " + F(DoorDiscPeak()) + " m/s, a tile's free edge " + F(edge) + " m/s");
        }

        // R927 (v5 3.5, 4.5): a roll spawner set up as the Rules have it (RollingSpawner's fields as its Setup wrote them, read
        // through its serialized state; its schedule's rules RollingSpawner.OnSection made).
        static void RollSetup(int i)
        {
            var spawner = spawners[i];
            bool gallery = i == 0;
            var so = new SerializedObject(spawner);
            var lanes = gallery ? R.GalleryRollLaneX : R.RampRollLaneX;
            var zs = gallery ? R.GalleryRollProfileZ : R.RampRollProfileZ;
            var ys = gallery ? R.GalleryRollProfileY : R.RampRollProfileY;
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
            real("holeZ", gallery ? R.GalleryRollHoleZ : R.RampRollHoleZ);
            real("drainZ", gallery ? R.GalleryRollDrainZ : R.RampRollDrainZ);
            real("speed", R.RollSpeed);
            real("warning", R.RollWarning);
            real("minGap", gallery ? R.GalleryRollMinGap : R.RampRollMinGap);
            real("maxGap", gallery ? R.GalleryRollMaxGap : R.RampRollMaxGap);
            real("statueDiameter", R.RollBigDiameter);
            real("statueLength", R.RollBigThick);
            real("statuePush", gallery ? R.GalleryRollBigPush : R.RampRollBigPush);
            real("statueLift", gallery ? R.GalleryRollBigLift : R.RampRollBigLift);
            real("statueKnockdown", R.RollBigKnockdown);
            real("carpetDiameter", R.RollSmallDiameter);
            real("carpetLength", R.RollSmallLength);
            real("carpetPush", R.RollSmallPush);
            real("carpetLift", R.RollSmallLift);
            real("carpetKnockdown", 0);   // the small one staggers
            var salt = so.FindProperty("salt");
            int wantSalt = gallery ? R.GalleryRollSalt : R.RampRollSalt;
            if (salt == null || salt.intValue != wantSalt) bad.Add("salt " + (salt != null ? salt.intValue.ToString() : "missing") + " (" + wantSalt + ")");
            var rules = gallery ? R.GalleryRollRules() : R.RampRollRules();
            var settings = spawner.Schedule != null ? spawner.Schedule.Settings : null;
            if (settings == null || settings.Lanes != rules.Lanes || Math.Abs(settings.MinGap - rules.MinGap) > 1e-6 || Math.Abs(settings.MaxGap - rules.MaxGap) > 1e-6)
                bad.Add("its schedule's rules " + (settings != null ? settings.Lanes + " lanes, " + F(settings.MinGap) + ".." + F(settings.MaxGap) + " s" : "missing"));
            // The strike's reach past a roll (RollingSpawner's own constant), which RoyalVaultRules.RollStrikeReach mirrors for the bots.
            var reach = typeof(RollingSpawner).GetField("StrikeReach", BindingFlags.NonPublic | BindingFlags.Static);
            if (reach == null || Math.Abs(Convert.ToDouble(reach.GetValue(null), CultureInfo.InvariantCulture) - R.RollStrikeReach) > 1e-4)
                bad.Add("RollingSpawner.StrikeReach " + (reach != null ? F(Convert.ToDouble(reach.GetValue(null), CultureInfo.InvariantCulture)) : "missing") + " (RollStrikeReach " + F(R.RollStrikeReach) + ")");
            Expect("P2 the rolls' spawners set up as the Rules have them (lanes, holes, drain, profile, speed, warning, gaps, salt, the coin's and the bar's sizes and hits, the strike's reach)",
                   bad.Count == 0, Name(spawner.transform) + (bad.Count > 0 ? ": " + string.Join(", ", bad) : ""));
        }

        // Every span on its device's line, as wide as its sweep across the way, probing the device's floor or face (the
        // builder's section heights: ObstacleSpan's probe height is a world one, true only where the section stands at y 0).
        // R927 (v5): the rolls' spans across the floor the rolls run on (the gallery's, the ramp's; every lane inside them), the
        // stamps' across the line (their dies' width), the round door's on its disc (R725's convention: it rides the disc, so
        // its line is the disc's; the doorway's width).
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
                if ((k = Array.IndexOf(bars, t)) >= 0)
                {
                    line = P(R.LowPathX, 0, R.BarZ[k]); half = R.BarLength / 2; probe = R.Ground;
                    if (barLogs[k] != null) width = SectionBox(barLogs[k]).size.x;
                }
                else if ((k = Array.IndexOf(hammers, t)) >= 0)
                {
                    line = P(R.HammerAxleX, 0, R.HammerAxleZ[k]); half = R.HammerAcross / 2; probe = R.Gallery;
                    if (heads[k] is BoxCollider head) width = head.size.x * Mathf.Abs(head.transform.lossyScale.x);
                }
                else if (n.StartsWith("RV span door ") && int.TryParse(n.Substring("RV span door ".Length), out k) && k >= 1 && k <= R.BulkheadZ.Length)
                {
                    line = P(R.LowPathX, 0, R.BulkheadZ[k - 1]); half = R.BulkheadHalfWidth; probe = R.Ground;
                    width = 2 * Math.Min(R.BulkheadHalfWidth, R.BulkheadLeafLength);   // each leaf shut covers its own half
                }
                else if (n == "RV span climb face")
                {
                    line = P((R.FaceX0 + R.FaceX1) / 2, 0, R.ClimbStandZ); half = (R.FaceX1 - R.FaceX0) / 2; probe = R.ClimbProbeY; kind = ObstacleSpan.Probe.Face;
                    var made = fronts.Where(f => f != null).Select(SectionBox).ToList();
                    if (made.Count > 0) width = made.Max(b => b.max.x) - made.Min(b => b.min.x);
                }
                else if (n.StartsWith("RV span roof drawer ") && int.TryParse(n.Substring("RV span roof drawer ".Length), out k) && k >= 1 && k <= R.DrawerZ.Length)
                {
                    line = P(R.ShelfX, 0, R.DrawerZ[k - 1]); half = (R.ShelfX1 - R.ShelfX0) / 2; probe = R.Roof;
                    if (roofBoxes[k - 1] is BoxCollider drawer) width = drawer.size.x * Mathf.Abs(drawer.transform.lossyScale.x);
                }
                else if (n == "RV span press")
                {
                    line = P(R.PressX, 0, R.PressZ); half = R.PressDieAcross / 2; probe = R.Gallery;
                    if (dieBox != null) width = SectionBox(dieBox).size.x;
                }
                else if (n == "RV span gallery rolls" || n == "RV span ramp rolls")
                {
                    bool gallery = n == "RV span gallery rolls";
                    double z = gallery ? (R.GalleryRollHoleZ + R.GalleryRollDrainZ) / 2 : (R.RampRollHoleZ + R.RampRollDrainZ) / 2;
                    line = gallery ? P((R.Stair2X0 + R.Stair2X1) / 2, 0, z) : P((R.RampX0 + R.RampX1) / 2, 0, z);
                    half = gallery ? (R.Stair2X1 - R.Stair2X0) / 2 : (R.RampX1 - R.RampX0) / 2;
                    probe = gallery ? R.Terrace : R.RollProfile(R.RampRollProfileZ, R.RampRollProfileY, z);
                    var floor = NamedCollider(gallery ? N.Gallery : N.Ramp);
                    if (floor != null) width = SectionBox(floor).size.x;
                    foreach (double x in gallery ? R.GalleryRollLaneX : R.RampRollLaneX)
                        Expect("P2 every roll lane inside its span", x - R.RollLaneWide / 2 >= line.x - half - .02 && x + R.RollLaneWide / 2 <= line.x + half + .02, Name(t) + ": lane x " + F(x));
                }
                else if (n.StartsWith("RV span stamp ") && int.TryParse(n.Substring("RV span stamp ".Length), out k) && k >= 1 && k <= R.StampZ.Length)
                {
                    line = P((R.MintLineX0 + R.MintLineX1) / 2, 0, R.StampZ[k - 1]); half = R.StampAcross / 2; probe = R.Mint;
                    if (stampBoxes[k - 1] != null) width = SectionBox(stampBoxes[k - 1]).size.x;
                }
                else if (t == vaultDisc)
                {
                    line = P(at.x, 0, R.DoorZ); half = R.DoorOpeningRadius; probe = R.Finale;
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
            int wanted = R.BarZ.Length + R.BulkheadZ.Length + R.HammerAxleZ.Length + 1 + R.DrawerZ.Length + 1 + 2 + R.StampZ.Length + 1;
            Check(good == wanted, "P2 " + good + " spans read (" + wanted + " wanted)");
            Check(vaultDisc == null || vaultDisc.GetComponent<ObstacleSpan>() != null, "P2 the round door's span is not on its disc (R725's convention: SectionValidator skips the shut disc)");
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
        static double probeFixed, minWay, spanMargin;
        static string spanLimit = "";

        static void Add(double clock, Action<double> act) => probes.Add(new ProbeAt { Clock = clock, Act = act });

        // The middle of a leaf row's hold at PlateAngleMax, at or after T0.
        static double HoldMiddle(int row) => Next(R.Wrap(R.PlateFlat + R.PlateRaise + R.PlateHold / 2 - R.PlatePhase(row), R.PlateCycle), R.PlateCycle);

        // R927 (v5): the rolls' schedules as their spawners draw them (RollingSchedule from the section's seed and the spawner's
        // salt with the Rules' rules, from the section's start), written past the planned times: P1 finds every roll where
        // its schedule has it, P8 each hole's glow through its warnings, P10 a time with no roll on the rolls' spans. The
        // spawner's own emerge (how long a roll rises out of its hole) is its field's.
        static readonly List<RollingSchedule.Roll>[] rolls = { new List<RollingSchedule.Roll>(), new List<RollingSchedule.Roll>() };
        static readonly double[] rollEmerge = new double[2];
        // P10 looks this far on from T0 for its clear time (the door shut, every tile shut, the stamps up and no roll on a span
        // all at once: R927's scratch run found 0.37 m within 150 s for seed 1, and within 600 s for every seed tried).
        const double ClearWindow = 600;

        static bool Gallery(int i) => i == 0;

        static void PlanRolls(double until)
        {
            for (int i = 0; i < rolls.Length; i++)
            {
                rolls[i].Clear();
                var schedule = new RollingSchedule(SeededSchedule.Hash(section.Seed, Gallery(i) ? R.GalleryRollSalt : R.RampRollSalt), section.StartClock,
                                                   Gallery(i) ? R.GalleryRollRules() : R.RampRollRules());
                schedule.Advance(until);
                for (int j = 0; j < schedule.Count; j++) rolls[i].Add(schedule[j]);
                var emerge = spawners[i] != null ? new SerializedObject(spawners[i]).FindProperty("emerge") : null;
                rollEmerge[i] = emerge != null ? emerge.floatValue : 0;
            }
            Log("Rolls: the section's seed " + section.Seed + ", its start " + Clock(section.StartClock) + "; " + rolls[0].Count + " gallery and " + rolls[1].Count + " ramp rolls written up to " + Clock(until));
        }

        // A roll's place (section frame) `age` seconds after it leaves its hole, and how long it shows: RollingSpawner.Pose's
        // rule (rising out of the hole over its emerge, then down its lane at RollSpeed on its profile, sinking into the grate
        // past the drain) with the Rules' numbers.
        static double RollDuration(int i) => ((Gallery(i) ? R.GalleryRollHoleZ : R.RampRollHoleZ) - ((Gallery(i) ? R.GalleryRollDrainZ : R.RampRollDrainZ) - 1)) / R.RollSpeed;

        static Vector3 RollAt(int i, RollingSchedule.Roll e, double age)
        {
            double[] lanes = Gallery(i) ? R.GalleryRollLaneX : R.RampRollLaneX, zs = Gallery(i) ? R.GalleryRollProfileZ : R.RampRollProfileZ, ys = Gallery(i) ? R.GalleryRollProfileY : R.RampRollProfileY;
            double hole = Gallery(i) ? R.GalleryRollHoleZ : R.RampRollHoleZ, drain = Gallery(i) ? R.GalleryRollDrainZ : R.RampRollDrainZ;
            double r = (e.Statue ? R.RollBigDiameter : R.RollSmallDiameter) / 2, z = hole - Math.Max(0, age) * R.RollSpeed, y;
            if (age < 0)
            {
                double u = Math.Max(0, Math.Min(1, 1 + age / Math.Max(.01, rollEmerge[i])));
                y = R.RollProfile(zs, ys, hole) - r - .1 + u * (2 * r + .1);
            }
            else
            {
                y = R.RollProfile(zs, ys, z) + r;
                if (z < drain) y -= (drain - z) * (2 * r + .3);
            }
            return P(lanes[e.Lane], y, z);
        }

        static void Plan()
        {
            probes.Clear();
            probeIndex = 0;
            probeWaiting = false;
            // The doors' way at its narrowest as the Rules swing them, for P7.
            minWay = double.MaxValue;
            for (double u = 0; u < R.BulkheadCycle; u += .005)
                for (int b = 0; b < R.BulkheadZ.Length; b++) minWay = Math.Min(minWay, DoorWay(b, T0 + u));
            Check(minWay >= 2 * R.BodyHalf, "P7 the Rules' doors leave " + F(minWay) + " m at their closest, under a body's width");
            PlanRolls(T0 + ClearWindow + 10);
            for (int k = 0; k < Samples; k++)
            {
                int n = k;
                Add(T0 + SampleStep * n, t => Sample(n, t));
            }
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
            // P4: the die sitting on the court, and in the middle of its time up; R927 (v5 4.6): each stamp the same on the line.
            double press = R.PressPeriod, up = press - R.PressFall - R.PressWarnSeconds - R.PressSit - R.PressRise;
            Add(Next(R.PressSit / 2, press), PressDown);
            Add(Next(R.PressSit + R.PressRise + up / 2, press), PressUp);
            double stampUp = (R.StampSit + R.StampRise + R.StampCycle - R.StampFall - R.StampWarnSeconds) / 2;
            for (int k = 0; k < R.StampZ.Length; k++)
            {
                int kk = k;
                Add(Next(R.StampSit / 2 - R.StampPhase(kk), R.StampCycle), t => StampDown(kk, t));
                Add(Next(stampUp - R.StampPhase(kk), R.StampCycle), t => StampUp(kk, t));
            }
            // P5: each row of leaves in the middle of its hold.
            for (int row = 0; row < 2; row++)
            {
                int r = row;
                Add(HoldMiddle(r), t => LeafRaised(r, t));
            }
            // P7: the doors' way through half a cycle at 0.05 s (each door swaps once), finer than the samples.
            for (double u = 0; u < R.BulkheadCycle / 2; u += .05) Add(T0 + SampleStep * Samples + u, t => Doors(t, Clock(t)));
            // P13: each pan in the middle of its time down and of its time up.
            for (int p = 0; p < R.PanX.Length; p++)
            {
                int pp = p;
                Add(Next(R.PanDown / 2 - R.PanPhase[pp], R.PanCycle), t => PanPose(pp, t, false));
                Add(Next(R.PanDown + R.PanRise + R.PanUp / 2 - R.PanPhase[pp], R.PanCycle), t => PanPose(pp, t, true));
            }
            // P14: the round door shut, just passable, wide open and about to close; rolling both ways (a reading either side of
            // each roll's middle); its shove through the closing roll.
            double period = R.DoorPeriod, roll = R.DoorRoll, hold = R.DoorOpenHold;
            Add(Next(2 * roll + hold + R.DoorShutHold / 2, period), DoorShut);
            Add(Next(R.DoorPassableStart + Nudge, period), t => DoorPasses(t, true));
            Add(Next((R.DoorPassableStart + R.DoorPassableEnd) / 2, period), t => DoorPasses(t, false));
            Add(Next(R.DoorPassableEnd - Nudge, period), t => DoorPasses(t, true));
            var rolling = new[] { roll / 2, roll + hold + roll / 2 };
            for (int r = 0; r < 2; r++)
            {
                double mid = Next(rolling[r], period);
                int a = 2 * r, b = 2 * r + 1;
                Add(mid - Nudge, t => DiscPose(a, t));
                Add(mid + Nudge, t => DiscPose(b, t));
            }
            for (double u = roll + hold; u <= 2 * roll + hold + 1e-9; u += .1) Add(Next(u, period), ShoveLeads);
            // P16: the board in the middle of the open hold of the next ten patterns (the most tiles away at once).
            double open = Next(R.BoardWarn + R.BoardOpenStroke + R.BoardOpenHold / 2 - R.BoardPhase, R.BoardPeriod);
            for (int j = 0; j < 10; j++) Add(open + j * R.BoardPeriod, t => Board(t, Clock(t)));
            // Pictures: a face drawer out (file 1 in the middle of its hold), a roof drawer out; R927 (v5) the key at the end of a
            // swing over the piston rows, chandelier 1 tipped, the carts, a stamp down, pan A up, the round door open, a board
            // pattern open.
            int file = R.ClimbFiles / 2;
            Add(Next(R.Wrap(R.ClimbRest + R.ClimbOut + R.ClimbHold / 2 - R.ClimbPhase[file], R.ClimbCycle), R.ClimbCycle),
                t => Picture("climb_face_drawer_out", P(R.HammerAxleX + 3, R.Gallery + 2.5, R.LandingZ0 + 1), P(R.HammerAxleX, R.Gallery + 2, R.FaceZ), 60f));
            Add(Next(R.Wrap(R.DrawerRest + R.DrawerOutSeconds + R.DrawerHold / 2 - R.DrawerPhase[0], R.DrawerCycle), R.DrawerCycle),
                t => Picture("roof_drawer_out", P(R.V1X1 + 4, R.Roof + 5, R.V1Z0 + 1), P(R.ShelfX, R.Roof + 1, R.DrawerZ[0] + 3), 66f));
            Add(Next(R.KeyPeriod / 4 - R.KeyPhase, R.KeyPeriod),
                t => Picture("key_and_pistons", P(R.TowerLaneX + 7, R.TowerTop(R.KeyRow) + 5, R.TowerZ(R.KeyRow) - 6), P(0, R.TowerTop(R.KeyRow) + 1, R.KeyPivotZ), 66f));
            Add(Next(R.ChandelierLevel + R.ChandelierTilt + R.ChandelierHold / 2 - R.ChandelierPhase[0], R.ChandelierCycle),
                t => Picture("chandelier_tipped", P(R.ChandelierX + 6, R.Terrace + 4, R.TerraceZ1 - 3), P(R.ChandelierX, R.Terrace, R.ChandelierZ[1]), 66f));
            Add(Next(R.CartDock + R.CartMove / 2 - R.CartPhase[0], R.CartCycle),
                t => Picture("carts", P((R.CartX(0) + R.CartX(1)) / 2, R.Terrace + 6, R.TerraceZ1 - 4), P((R.CartX(0) + R.CartX(1)) / 2, R.Terrace, (R.ChasmZ0 + R.ChasmZ1) / 2), 66f));
            Add(Next(R.StampSit / 2 - R.StampPhase(1), R.StampCycle),
                t => Picture("stamp_down", P(0, R.Mint + 2.5, R.MintLineZ0 - 1), P(0, R.Mint + 1, R.StampZ[1]), 66f));
            Add(Next(R.PanDown + R.PanRise + R.PanUp / 2 - R.PanPhase[0], R.PanCycle),
                t => Picture("pan_up", P(0, R.Mint + 2, R.ScaleRoomZ0 + .5), P(R.PanX[0], R.Finale, R.BalconyZ0), 70f));
            Add(Next(roll + hold / 2, period), t => Picture("door_open", P(0, R.Finale + 2, R.BalconyZ0 + .5), P(0, R.Finale + 2.4, R.DoorZ), 66f));
            Add(open, t => Picture("board_open", P(0, R.Finale + 5, R.BoardZ0 - 1), P(0, R.Finale, (R.BoardZ0 + R.BoardZ1) / 2), 66f));
            // P10: SectionValidator at the time that keeps every span's line clearest.
            double clear = SpanClearTime(out spanMargin, out spanLimit);
            Check(spanMargin > .1, "P10 no time within " + F(ClearWindow) + " s keeps every span's line clear by more than " + F(spanMargin) + " m (" + spanLimit + ")");
            Add(clear, SectionsInPlay);
            Log("Planned " + probes.Count + " frozen clock times from T0 = " + F(T0) + "; the doors' narrowest way " + F(minWay) + " m");
        }

        // Steps the probes: the clock frozen at the next one's time, then, once every part has stood there three physics steps
        // and two frames (cues and slats read the clock in Update), its reading. True once all are read.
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

        // ------------------------------------------------------------------ P1, P5-P8 at every sample

        // The samples' times rise, so the rolls' spawners (which forget a roll once it has drained) show here every roll their
        // schedules have: the rolls are read in the samples only.
        static void Sample(int k, double t)
        {
            string at = Clock(t);
            Bars(t, at);
            Doors(t, at);
            Hammers(t, at);
            FaceDrawers(t, at);
            RoofDrawers(t, at);
            Die(t, at);
            Leaves(t, at);
            Belts(t, at);
            Pistons(t, at);
            GoldKey(t, at);
            Chandeliers(t, at);
            Carts(t, at);
            Stamps(t, at);
            Pans(t, at);
            VaultDoor(t, at);
            Board(t, at);
            Rolls(t, at);
            Cues(t, at);
            Slats(t, at);
            if (k == 0) Overviews();
        }

        static void Bars(double t, string at)
        {
            if (float.IsNaN(groundTop)) return;
            for (int k = 0; k < bars.Length; k++)
            {
                if (bars[k] == null) continue;
                var p = L(bars[k].position);
                float want = groundTop + (float)R.BarCentre(k, t);
                Measure("P1 bars at BarCentre over the low path, on their lines (0.02 m)",
                        Mathf.Max(Mathf.Abs(p.y - want), Mathf.Max(Mathf.Abs(p.x - (float)R.LowPathX), Mathf.Abs(p.z - (float)R.BarZ[k]))), .02, "bar " + (k + 1) + " at " + at);
                if (barLogs[k] != null) Measure("P1 bars' logs at BarCentre (0.02 m)", Mathf.Abs(SectionBox(barLogs[k]).center.y - want), .02, "bar " + (k + 1) + " at " + at);
            }
        }

        static Vector3 Hinge(int b, int s) => P(s == 0 ? R.LowPathX0 : R.LowPathX1, R.Ground, R.BulkheadZ[b]);

        // The leaves and their shoves turned by BulkheadLeafAngle (the west leaf toward +x, the east one toward -x); the way
        // between a door's leaves as the Rules swing them, never under its narrowest; while no leaf of it moves, one half wide
        // open and the other shut (spec v3 D8 as the Rules hold it: a leaf is away from its parking 4.6 s of every 6).
        static void Doors(double t, string at)
        {
            for (int b = 0; b < R.BulkheadZ.Length; b++)
            {
                for (int s = 0; s < 2; s++)
                {
                    int side = s == 0 ? -1 : 1;
                    double want = -side * R.BulkheadLeafAngle(b, side, t);
                    foreach (var root in new[] { doorLeaves[b, s], doorShoves[b, s] })
                    {
                        if (root == null) continue;
                        float yaw = LRot(root.rotation).eulerAngles.y;
                        Measure("P1 door leaves and their shoves turned by BulkheadLeafAngle (0.5°)", Mathf.Abs(Mathf.DeltaAngle(yaw, (float)want)), .5, Name(root) + " at " + at, "°");
                        Measure("P1 door leaves and their shoves on their hinges (0.02 m)", (L(root.position) - Hinge(b, s)).magnitude, .02, Name(root) + " at " + at);
                    }
                }
                if (doorBoxes[b, 0] == null || doorBoxes[b, 1] == null) continue;
                float west = SectionBox(doorBoxes[b, 0]).max.x, east = SectionBox(doorBoxes[b, 1]).min.x, way = east - west;
                string which = "door " + (b + 1) + " at " + at;
                Measure("P7 the way between a door's leaves as the Rules swing them (0.03 m)", Math.Abs(way - DoorWay(b, t)), .03, which + ": " + F(way) + " m");
                Measure("P7 a door always leaves a body's way (its narrowest as the Rules swing it)", way, minWay - .03, which, " m", true);
                double outW = R.BulkheadOut(b, -1, t), outE = R.BulkheadOut(b, 1, t);
                bool still = (outW <= 1e-9 || outW >= 1 - 1e-9) && (outE <= 1e-9 || outE >= 1 - 1e-9);
                if (!still) continue;
                Measure("P7 while no leaf moves one half is wide open (BulkheadHalfWidth less the parked leaf's half thickness)", way,
                        R.BulkheadHalfWidth - R.BulkheadLeafThick / 2 - .03, which, " m", true);
                float shut = outW > .5 ? west - (float)R.LowPathX0 : (float)R.LowPathX1 - east;
                Measure("P7 while no leaf moves the other half is shut (its leaf across it)", shut, R.BulkheadHalfWidth - .03, which, " m", true);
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

        static void FaceDrawers(double t, string at)
        {
            int outNow = 0;
            for (int k = 0; k < fronts.Length; k++)
            {
                if (fronts[k] == null) continue;
                var box = SectionBox(fronts[k]);
                float off = Mathf.Max(Mathf.Max(Mathf.Abs(box.min.z - (float)R.ClimbDrawerFrontZ(k, t)), Mathf.Abs(box.center.x - (float)R.ClimbFileX(k))),
                                      Mathf.Max(Mathf.Abs(box.min.y - (float)R.ClimbBandLow), Mathf.Abs(box.max.y - (float)R.ClimbBandHigh)));
                Measure("P1 face drawer fronts at ClimbDrawerFrontZ, in their files and the band (0.02 m)", off, .02, "face drawer " + k + " at " + at);
                if (box.min.z < (float)R.ClimbFaceFrontZ - .02f) outNow++;
            }
            Expect("P1 never more than one face drawer out", outNow <= 1, at + ": " + outNow + " out");
        }

        static void RoofDrawers(double t, string at)
        {
            for (int k = 0; k < roofBoxes.Length; k++)
            {
                if (roofBoxes[k] == null) continue;
                var box = SectionBox(roofBoxes[k]);
                float off = Mathf.Max(Mathf.Abs(box.min.x - (float)R.DrawerFaceX(k, t)), Mathf.Abs(box.center.z - (float)R.DrawerZ[k]));
                Measure("P1 roof drawer faces at DrawerFaceX (0.02 m)", off, .02, "roof drawer " + (k + 1) + " at " + at);
            }
        }

        static void Die(double t, string at)
        {
            if (dieBox == null || float.IsNaN(courtTop)) return;
            var box = SectionBox(dieBox);
            Measure("P1 press die bottom at PressDieBottom over the court (0.02 m)", Mathf.Abs(box.min.y - (courtTop + (float)R.PressDieBottom(t))), .02, at);
            Measure("P1 press die over PressX, PressZ (0.02 m)", Mathf.Max(Mathf.Abs(box.center.x - (float)R.PressX), Mathf.Abs(box.center.z - (float)R.PressZ)), .02, at);
        }

        // The way a lifted leaf leans: toward the belt (the hinge is the belt's edge, the rail-side edge lifts).
        static int TowardBelt(int row) => Math.Sign((R.StripBeltX0 + R.StripBeltX1) / 2 - R.PlateHingeX[row]);

        static void Leaves(double t, string at)
        {
            bool any = false;
            var flat = new[] { true, true };
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < R.PlateCount; i++)
                {
                    var deck = decks[row, i];
                    if (deck == null || plates[row, i] == null) continue;
                    any = true;
                    string which = N.Leaf(row, i);
                    // The deck's local +x runs from the hinge to the rail-side edge on both rows: its rise is the lift.
                    Vector3 free = LDir(deck.transform.right), up = LDir(deck.transform.up);
                    float angle = Mathf.Asin(Mathf.Clamp(free.y, -1f, 1f)) * Mathf.Rad2Deg;
                    Measure("P1 leaf angles at PlateAngle, each row its own (0.5°)", Mathf.Abs(angle - (float)R.PlateAngle(row, t)), .5, which + " at " + at, "°");
                    if (Mathf.Abs(angle) <= .5f) continue;
                    flat[row] = false;
                    Expect("P5 a lifted leaf leans toward the belt", up.x * TowardBelt(row) > 0f, which + " at " + at + ": up " + V(up));
                }
            if (any) Expect("P5 one row of leaves flat at every sample", flat[0] || flat[1], at);
        }

        static void Belts(double t, string at)
        {
            for (int b = 0; b < R.BeltCount; b++)
            {
                if (belts[b] == null || beltBoxes[b] == null) continue;
                var axis = b == R.BeltBridge ? Vector3.right : Vector3.forward;
                var bounds = beltBoxes[b].bounds;
                var v = LDir(belts[b].PointVelocity(bounds.center + frame.up * (bounds.extents.y + .1f)));
                Measure("P6 belts carry riders at BeltSpeed along their own axis (0.01 m/s)", (v - axis * (float)R.BeltSpeed(b, t)).magnitude, .01,
                        BeltName(b) + " at " + at + ": " + V(v), " m/s");
                Measure("P6 belts run along their own axis (the bridge's +x, the strip's and the low path's +z)", Vector3.Angle(LDir(belts[b].Direction), axis), .5,
                        BeltName(b) + " at " + at, "°");
            }
        }

        // ------------------------------------------------------------------ P1, P15, P16 the v5 machines at every sample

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

        // R927 (v5 3.2): the key turned KeyAngle about z on its pivot, its bit's centre at KeyBitX, KeyBitY.
        static void GoldKey(double t, string at)
        {
            if (goldKey == null || keyBit == null) return;
            float turn = Vector3.SignedAngle(Vector3.down, LRot(goldKey.rotation) * Vector3.down, Vector3.forward);
            Measure("P1 the gold key turned KeyAngle about z (0.5°)", Mathf.Abs(Mathf.DeltaAngle(turn, (float)R.KeyAngle(t))), .5, at, "°");
            Measure("P1 the gold key on its pivot, its bit at KeyBitX, KeyBitY (0.02 m)",
                    Math.Max((L(goldKey.position) - P(R.KeyPivotX, R.KeyPivotY, R.KeyPivotZ)).magnitude, (L(Centre(keyBit)) - P(R.KeyBitX(t), R.KeyBitY(t), R.KeyPivotZ)).magnitude), .02, at);
        }

        // R927 (v5 4.2): every chandelier tipped by its own ChandelierAngle on its centre; P15 its deck wet (a slippery physics
        // material, VaultTipDeck's) exactly while steeper than ChandelierSlipAngle, its middle line at ChandelierTop at every tilt.
        static void Chandeliers(double t, string at)
        {
            double r = R.ChandelierDiameter / 2;
            for (int k = 0; k < chandeliers.Length; k++)
            {
                var tip = chandeliers[k];
                if (tip == null || tip.Deck == null) continue;
                string who = N.Chandelier(k) + " at " + at;
                double want = R.ChandelierAngle(k, t);
                float turn = Vector3.SignedAngle(Vector3.up, LDir(tip.Deck.transform.up), Vector3.forward);
                Measure("P1 the chandeliers tipped by ChandelierAngle, each its own (0.5°)", Mathf.Abs(Mathf.DeltaAngle(turn, (float)want)), .5, who, "°");
                Measure("P1 the chandeliers on their centres (0.02 m)", (L(tip.transform.position) - P(R.ChandelierX, R.ChandelierTop, R.ChandelierZ[k])).magnitude, .02, who);
                var m = tip.Deck.sharedMaterial;
                bool steep = Math.Abs(want) > R.ChandelierSlipAngle, wet = m != null && m.dynamicFriction <= .1f && m.staticFriction <= .1f;
                Expect("P15 a chandelier's deck wet exactly while steeper than ChandelierSlipAngle", tip.Slipping == steep && wet == steep,
                       who + ": " + F(want) + "°, " + (wet ? "wet" : "dry") + (tip.Slipping ? ", slipping" : ""));
                foreach (double dz in new[] { -(r - .3), 0, r - .3 })
                {
                    float y = FloorAt(P(R.ChandelierX, R.ChandelierTop, R.ChandelierZ[k] + dz));
                    Measure("P15 a chandelier's middle line at ChandelierTop at every tilt (0.03 m)", Math.Abs(y - R.ChandelierTop), .03, who + ", z " + F(R.ChandelierZ[k] + dz) + ": y " + F(y));
                }
            }
        }

        // R927 (v5 4.3): every cart's deck at its own track's CartZ, flush with the docks.
        static void Carts(double t, string at)
        {
            for (int track = 0; track < carts.Length; track++)
            {
                if (cartDecks[track] == null) continue;
                var b = SectionBox(cartDecks[track]);
                Measure("P1 the carts' decks at CartZ on their tracks, flush with the docks (0.02 m)",
                        Math.Max(Math.Abs(b.center.z - R.CartZ(track, t)), Math.Max(Math.Abs(b.center.x - R.CartX(track)), Math.Abs(b.max.y - R.CartTop))), .02, N.Cart(track) + " at " + at);
            }
        }

        // R927 (v5 4.6): every stamp's die's bottom at its own StampBottom over the minting line.
        static void Stamps(double t, string at)
        {
            if (float.IsNaN(mintTop)) return;
            for (int k = 0; k < stamps.Length; k++)
            {
                if (stampBoxes[k] == null) continue;
                var b = SectionBox(stampBoxes[k]);
                Measure("P1 the stamps' dies' bottoms at StampBottom over the minting line, on their lines (0.02 m)",
                        Math.Max(Math.Abs(b.min.y - (mintTop + R.StampBottom(k, t))), Math.Max(Math.Abs(b.center.x - (R.MintLineX0 + R.MintLineX1) / 2), Math.Abs(b.center.z - R.StampZ[k]))),
                        .02, N.Stamp(k) + " at " + at);
            }
        }

        // R927 (v5 4.7): every pan's deck at its own PanTop over its hole, its column from the deck down past the floor's
        // underside at every height; the balance beam tilted with the pans' tops.
        static void Pans(double t, string at)
        {
            for (int p = 0; p < pans.Length; p++)
            {
                if (panDecks[p] == null || panColumns[p] == null) continue;
                Bounds d = SectionBox(panDecks[p]), c = SectionBox(panColumns[p]);
                string who = N.Pan(p) + " at " + at;
                Measure("P1 the pans' decks at PanTop over their holes (0.02 m)",
                        Math.Max(Math.Abs(d.max.y - R.PanTop(p, t)), Math.Max(Math.Abs(d.center.x - R.PanX[p]), Math.Abs(d.center.z - R.PanZ))), .02, who);
                if (!float.IsNaN(scaleUnder))
                    Measure("P1 the pans' columns from their decks down past the floor's underside (0.02 m)", Math.Max(Math.Abs(c.max.y - d.min.y), c.min.y - scaleUnder), .02, who);
            }
            if (beam != null)
            {
                float turn = Vector3.SignedAngle(Vector3.right, LRot(beam.rotation) * Vector3.right, Vector3.forward);
                double want = Math.Atan2(R.PanTop(1, t) - R.PanTop(0, t), R.PanX[1] - R.PanX[0]) * 180 / Math.PI;
                Measure("P1 the balance beam tilted with the pans (their tops' slope, 0.5°)", Mathf.Abs(Mathf.DeltaAngle(turn, (float)want)), .5, at, "°");
            }
        }

        // R927 (v5 4.8, R725's): the round door's disc at DoorOpen along its pocket, rolled as far as it slid, its axle along z;
        // its shove on the disc's centre, never turning.
        static void VaultDoor(double t, string at)
        {
            if (vaultDisc == null) return;
            var c = L(vaultDisc.position);
            Measure("P1 the round door's disc at DoorOpen along its pocket (0.02 m)", (c - P(R.DoorTravel * R.DoorOpen(t), R.Finale + R.DoorCentreAbove, R.DoorZ)).magnitude, .02, at);
            var turn = LRot(vaultDisc.rotation);
            float roll = Vector3.SignedAngle(Vector3.up, turn * Vector3.up, Vector3.forward);
            float wantRoll = (float)(-R.DoorOpen(t) * R.DoorTravel / R.DoorRadius * 180 / Math.PI);
            Measure("P1 the round door's disc rolled as far as it slid (0.5°)", Mathf.Abs(Mathf.DeltaAngle(roll, wantRoll)), .5, at, "°");
            Measure("P1 the round door's axle along z (0.5°)", Vector3.Angle(turn * Vector3.forward, Vector3.forward), .5, at, "°");
            if (vaultShove == null) return;
            Measure("P1 the round door's shove on the disc's centre (0.02 m)", (L(vaultShove.position) - c).magnitude, .02, at);
            Measure("P1 the round door's shove never turns (0.5°)", Quaternion.Angle(LRot(vaultShove.rotation), Quaternion.identity), .5, at, "°");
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

        // R927 (v5 3.5, 4.5): P1 every roll a spawner shows where its schedule has it (the nearest of its kind within 0.03 m) and
        // every roll its schedule has shown (but on the edge of showing); P8 every hole glowing, blinking, through the warning
        // before a roll comes out of it, and dark otherwise.
        static void Rolls(double t, string at)
        {
            for (int i = 0; i < spawners.Length; i++)
            {
                var spawner = spawners[i];
                if (spawner == null) continue;
                double duration = RollDuration(i), emerge = rollEmerge[i];
                var showing = rolls[i].Where(e => t - e.Time >= -emerge && t - e.Time <= duration).ToList();
                var matched = new HashSet<long>();
                foreach (Transform roll in spawner.transform)
                {
                    bool coin = roll.name == RollNames[i] + " coin";
                    if (!roll.gameObject.activeSelf || !coin && roll.name != RollNames[i] + " bar") continue;
                    var body = roll.GetComponent<Rigidbody>();
                    var p = L(body != null ? body.position : roll.position);
                    double best = double.PositiveInfinity;
                    long serial = -1;
                    foreach (var e in showing)
                    {
                        if (e.Statue != coin) continue;
                        double d = (RollAt(i, e, t - e.Time) - p).magnitude;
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
                           SpawnerNames[i] + "'s roll " + e.Serial + (e.Statue ? " (a coin)" : " (a bar)") + " in lane " + (e.Lane + 1) + ", " + F(age) + " s out, at " + at);
                }
                int lanes = (Gallery(i) ? R.GalleryRollLaneX : R.RampRollLaneX).Length;
                for (int lane = 0; lane < lanes; lane++)
                {
                    var glow = spawner.transform.Find(GlowNames[i] + " " + (lane + 1));
                    if (glow == null) continue;   // E11 says so
                    int ln = lane;
                    bool warned = rolls[i].Any(e => e.Lane == ln && t - e.Time >= -R.RollWarning && t - e.Time < 0), want = warned && R.Blink(t);
                    var r = glow.GetComponent<Renderer>();
                    Expect("P8 the roll holes glow through their warnings, blinking, in CueRed", glow.gameObject.activeSelf == want && (r == null || MaterialName(r).StartsWith(RoyalVaultLook.CueRed.name)),
                           Name(glow) + " at " + at + ": " + (warned ? "warned" : "not warned") + (warned ? (R.Blink(t) ? " (lit)" : " (dark)") : "") + ", " + (glow.gameObject.activeSelf ? "shown" : "hidden"));
                }
            }
        }

        static readonly Dictionary<string, int> cueStates = new Dictionary<string, int>();

        // The state a cue's own rule gives it at t (each by its kind and the index where it stands), and a countdown's words.
        static R.Cue Want(CueRef c, double t, out string words)
        {
            words = null;
            switch (c.Kind)
            {
                case CueKind.Bar: return R.BarCue(c.Index, t);
                case CueKind.Door: return R.BulkheadCue(c.Index, c.Side, t);
                case CueKind.Hammer: return R.HammerCue(c.Index, t);
                case CueKind.File: return R.ClimbFileCue(c.Index, t);
                case CueKind.RoofDrawer: return R.DrawerCue(c.Index, t);
                case CueKind.Press: return R.PressCue(t);
                case CueKind.Belt: return R.BeltCue(c.Index, t);
                case CueKind.Leaf: return R.PlateCue(c.Index, t);
                case CueKind.Tower: return R.TowerCue(c.Index, c.Side, t);
                case CueKind.Key: return R.KeyCue(c.Side, t);
                case CueKind.Chandelier: return R.ChandelierCue(c.Index, t);
                case CueKind.Cart: return R.CartCue(c.Index, c.Side, t);
                case CueKind.Stamp: return R.StampCue(c.Index, t);
                case CueKind.Pan: return R.PanCue(c.Index, t);
                case CueKind.DoorLamp: return R.DoorLampCue(c.Index, t);
                case CueKind.Board: return R.BoardCue(c.Index, c.Side, t);
                default:
                    words = R.DoorSign(t, out var look);
                    return look;
            }
        }

        // The cue vocabulary (RoyalVaultRules.Cue): Off hidden, Go green, Warn red only while Blink, Stop red; R927 (v5 4.8,
        // R725's) a countdown's words in their colour - ink (Off), green, red - hidden only while a Warn blinks off. The gold
        // edges and handholds are always lit.
        static void Cues(double t, string at)
        {
            bool lit = R.Blink(t);
            string red = RoyalVaultLook.CueRed.name, green = RoyalVaultLook.CueGreen.name, golden = RoyalVaultLook.CueGold.name;
            foreach (var c in cues)
            {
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
                    Expect("P8 the round door's countdowns show DoorSign's words in their colour", ok,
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
            foreach (var r in gold) Expect("P8 the static gold cues always lit in gold", Shown(r) && MaterialName(r).StartsWith(golden), Name(r.transform) + " at " + at);
        }

        static readonly List<float>[] slatAlong = { new List<float>(), new List<float>(), new List<float>() }, slatCross = { new List<float>(), new List<float>(), new List<float>() };
        static double slatClock = double.NaN;

        // The belt slats: ink, shown, and moved between two samples by their belt's own BeltTravel along its axis (modulo the
        // belt's length), and not at all across it.
        static void Slats(double t, string at)
        {
            string ink = RoyalVaultLook.Ink.name;
            for (int b = 0; b < R.BeltCount; b++)
            {
                var axis = slatDrivers[b] != null ? LDir(content.TransformDirection(slatDrivers[b].Axis)).normalized : (b == R.BeltBridge ? Vector3.right : Vector3.forward);
                Measure("P8 the slats run along their belt's axis (the bridge's +x, the strip's and the low path's +z)", Vector3.Angle(axis, b == R.BeltBridge ? Vector3.right : Vector3.forward), .5,
                        BeltName(b), "°");
                double length = R.BeltLength(b);
                for (int j = 0; j < slats[b].Count; j++)
                {
                    var slat = slats[b][j];
                    var r = slat.GetComponent<Renderer>();
                    Expect("P8 belt slats shown in ink", r != null && Shown(r) && MaterialName(r).StartsWith(ink), Name(slat) + " at " + at);
                    var p = L(slat.position);
                    float along = Vector3.Dot(p, axis), cross = (p - axis * along).magnitude;
                    if (!double.IsNaN(slatClock) && j < slatAlong[b].Count)
                    {
                        double moved = along - slatAlong[b][j], want = R.BeltTravel(b, t) - R.BeltTravel(b, slatClock);
                        double off = R.Wrap(moved - want + length / 2, length) - length / 2;
                        Measure("P8 belt slats move by BeltTravel (0.03 m)", Math.Abs(off), .03, Name(slat) + " at " + at);
                        Measure("P8 belt slats move only along their belt (0.005 m)", Math.Abs(cross - slatCross[b][j]), .005, Name(slat) + " at " + at);
                    }
                    if (j < slatAlong[b].Count) { slatAlong[b][j] = along; slatCross[b][j] = cross; }
                    else { slatAlong[b].Add(along); slatCross[b].Add(cross); }
                }
            }
            slatClock = t;
        }

        // ------------------------------------------------------------------ P3, P4, P5, P10, P13, P14, P16 at their own times

        static readonly float[,] headZ = new float[R.HammerAxleZ.Length, 2];
        static readonly bool[,] headRead = new bool[R.HammerAxleZ.Length, 2];

        static void HeadZ(int i, int which)
        {
            if (heads[i] == null) return;
            headZ[i, which] = L(Centre(heads[i])).z;
            headRead[i, which] = true;
        }

        static void HammerBottom(int i, double t)
        {
            if (heads[i] == null || hammers[i] == null || float.IsNaN(walkwayTop)) return;
            string at = "hammer " + (i + 1) + " at " + Clock(t);
            var head = SectionBox(heads[i]);
            float gap = head.min.y - walkwayTop;
            Measure("P3 hammer heads pass HammerAxleAbove - HammerOuter over the walkway (0.03 m)", Mathf.Abs(gap - (float)(R.HammerAxleAbove - R.HammerOuter)), .03, at);
            float z = L(hammers[i].position).z, y = walkwayTop + .5f;
            int points = 0, hit = 0;
            for (double x = R.WalkX0 + .1; x <= R.WalkX1 - .1 + 1e-3; x += .4)
            {
                points++;
                if (Overlaps(new Vector3((float)x, y, z), new Vector3(.05f, .05f, .05f), heads[i])) hit++;
            }
            Check(points > 0 && hit == points, "P3 " + at + ": its head meets " + hit + " of " + points + " points across the walkway at 0.5 m");
            Log("P3 " + at + " (angle " + F(R.HammerAngle(i, t)) + "°): the head meets " + hit + " of " + points + " points across the walkway's " +
                F(R.WalkX1 - R.WalkX0) + " m at 0.5 m, its lowest point " + F(gap) + " m over it");
            if (i == 0) Picture("hammers", P(R.WalkX1 + 4, R.Gallery + 5, R.WalkZ0 - 2), P(R.HammerAxleX, R.Gallery + 1, (R.HammerAxleZ[0] + R.HammerAxleZ[R.HammerAxleZ.Length - 1]) / 2), 70f);
        }

        // At the end of the arc where some of the head is below HammerBodyTop (HammerBodyHalfAngle either way of hanging down):
        // its lowest corner is HammerBodyTop over the walkway, HammerZoneHalf - HammerBodyMargin from the axle along the way -
        // the zone the Rules time runners against is the built head's.
        static void HammerEdge(int i, double t, int sign)
        {
            if (!(heads[i] is BoxCollider box) || hammers[i] == null || float.IsNaN(walkwayTop)) return;
            string at = "hammer " + (i + 1) + (sign > 0 ? " leaving" : " entering") + " body height at " + Clock(t) + " (angle " + F(R.HammerAngle(i, t)) + "°)";
            var lowest = Corners(box).OrderBy(c => c.y).First();
            float axle = L(hammers[i].position).z;
            Measure("P3 at HammerBodyHalfAngle a head's lowest corner is HammerBodyTop over the walkway (0.03 m)", Mathf.Abs(lowest.y - walkwayTop - (float)R.HammerBodyTop), .03, at);
            Measure("P3 at HammerBodyHalfAngle a head's lowest corner is at its zone's edge (HammerZoneHalf - HammerBodyMargin, 0.03 m)",
                    Mathf.Abs(Mathf.Abs(lowest.z - axle) - (float)(R.HammerZoneHalf - R.HammerBodyMargin)), .03, at);
        }

        static void PressDown(double t)
        {
            if (dieBox == null || float.IsNaN(courtTop)) return;
            string at = Clock(t);
            Check(R.PressLowered(t) >= .999, "P4 the die-down probe missed the landing (" + at + ")");
            int points = 0, hit = 0;
            for (double x = R.CourtX0 + .1; x <= R.CourtX1 - .1 + 1e-3; x += .5)
            {
                points++;
                if (Overlaps(new Vector3((float)x, courtTop + .5f, (float)R.PressZ), new Vector3(.05f, .05f, .05f), dieBox)) hit++;
            }
            Check(points > 0 && hit == points, "P4 die down (" + at + "): " + hit + " of " + points + " points across the court at 0.5 m meet it");
            Log("P4 die down (" + at + "): " + hit + " of " + points + " points across the court's " + F(R.CourtX1 - R.CourtX0) + " m meet it at 0.5 m");
            Picture("press_down", P(R.PressX, R.Gallery + 2.5, R.PressBandZ0 - 6), P(R.PressX, R.Gallery + 1.5, R.PressZ), 70f);
        }

        static void PressUp(double t)
        {
            if (dieBox == null || float.IsNaN(courtTop)) return;
            string at = Clock(t);
            Check(R.PressLowered(t) <= .001, "P4 the die-up probe missed the top (" + at + ")");
            float tall = (float)R.PressHeadroom;
            var under = Solids(new Vector3((float)R.PressX, courtTop + .05f + tall / 2, (float)R.PressZ),
                               new Vector3((float)R.PressDieAcross / 2 - .05f, tall / 2, (float)R.PressDieAlong / 2));
            Check(under.Count == 0, "P4 die up (" + at + "), something in the " + F(tall) + " m under it: " + string.Join(", ", under));
            Log("P4 die up (" + at + "): the " + F(tall) + " m under it is clear, its bottom " + F(SectionBox(dieBox).min.y - courtTop) + " m over the court");
        }

        // A row of leaves at its hold: each lifted to PlateAngleMax, its low edge on the hinge line (the belt's edge) at the
        // belt's height with the belt just past it, and the hole by its rail open onto the pit.
        static void LeafRaised(int row, double t)
        {
            string at = Clock(t);
            Check(Math.Abs(R.PlateAngle(row, t) - R.PlateAngleMax) < 1e-6, "P5 the leaf-hold probe missed row " + row + "'s hold (" + at + ")");
            var belt = beltBoxes[R.BeltStrip];
            if (belt == null) return;
            var beltBox = SectionBox(belt);
            double hinge = R.PlateHingeX[row];
            for (int i = 0; i < R.PlateCount; i++)
            {
                if (!(decks[row, i] is BoxCollider deck)) continue;
                string who = N.Leaf(row, i) + " at " + at;
                var low = Corners(deck).Where((c, n) => (n & 2) != 0).OrderBy(c => c.y).Take(2).ToArray();
                float midZ = SectionBox(deck).center.z;
                Measure("P5 a raised leaf's low edge on the belt's edge at the belt's height (0.03 m)",
                        Math.Max(Math.Max(Math.Abs(low[0].x - hinge), Math.Abs(low[1].x - hinge)), Math.Max(Math.Abs(low[0].y - beltBox.max.y), Math.Abs(low[1].y - beltBox.max.y))), .03, who);
                bool past = Down(P(hinge + TowardBelt(row) * .1, R.Gallery + 1.6, midZ), 3.2f, out var h);
                Expect("P5 just past a raised leaf's low edge the belt", past && h.collider == belt, who + ": " + (past ? Name(h.collider.transform) : "nothing"));
                var hole = P(row == 0 ? R.StripX0 + .3 : R.StripX1 - .3, R.Gallery, midZ);
                Expect("P5 a raised leaf leaves a hole to the pit by its rail", Beyond(hole, out string what) == 0, who + " at " + V(hole) + ": " + (what ?? "beside something"));
            }
            Picture("leaves_raised_" + (row == 0 ? "W" : "E"), P((R.StripX0 + R.StripX1) / 2, R.Gallery + 6, R.StripZ0 - 4), P((R.StripX0 + R.StripX1) / 2, R.Gallery, R.StripZ0 + 9), 66f);
        }

        // R927 (v5 4.6) P4: a stamp sitting on the line meets every point across it at 0.5 m; up, the PressHeadroom under it is
        // clear (a standing piece passes under it).
        static void StampDown(int k, double t)
        {
            if (stampBoxes[k] == null || float.IsNaN(mintTop)) return;
            string at = N.Stamp(k) + " at " + Clock(t);
            Check(R.StampLowered(k, t) >= .999, "P4 the stamp-down probe missed " + at + "'s landing");
            int points = 0, hit = 0;
            for (double x = R.MintLineX0 + .1; x <= R.MintLineX1 - .1 + 1e-3; x += .5)
            {
                points++;
                if (Overlaps(P(x, mintTop + .5, R.StampZ[k]), new Vector3(.05f, .05f, .05f), stampBoxes[k])) hit++;
            }
            Check(points > 0 && hit == points, "P4 " + at + " down: " + hit + " of " + points + " points across the minting line at 0.5 m meet it");
            Log("P4 " + at + " down: " + hit + " of " + points + " points across the line's " + F(R.MintLineX1 - R.MintLineX0) + " m meet it at 0.5 m");
        }

        static void StampUp(int k, double t)
        {
            if (stampBoxes[k] == null || float.IsNaN(mintTop)) return;
            string at = N.Stamp(k) + " at " + Clock(t);
            Check(R.StampLowered(k, t) <= .001, "P4 the stamp-up probe missed " + at + "'s top");
            float tall = (float)R.PressHeadroom;
            var under = Solids(P((R.MintLineX0 + R.MintLineX1) / 2, mintTop + .05f + tall / 2, R.StampZ[k]), P(R.StampAcross / 2 - .05, tall / 2, R.StampAlong / 2));
            Check(under.Count == 0, "P4 " + at + " up, something in the " + F(tall) + " m under it: " + string.Join(", ", under));
            Log("P4 " + at + " up: the " + F(tall) + " m under it is clear, its bottom " + F(SectionBox(stampBoxes[k]).min.y - mintTop) + " m over the line");
        }

        // R927 (v5 4.7) P13: a pan down or up. Under its deck only its own column, from the deck down through the floor (the
        // floor's holes filled at every height: nothing stands under a raised pan); round its column no gap in the floor wider
        // than HoleMost, a third of BodyHalf (the 24-sided hole round the 20-sided column, every 3 degrees, through the slab's
        // middle). Up: its top flush with the balcony, and the step-off gap across its landing (on its line and PanLandingHalf
        // either side) the Rules' round's, measured along the floor rays (the 20-sided deck's sagitta allowed for).
        const double HoleMost = R.BodyHalf / 3;

        static void PanPose(int p, double t, bool up)
        {
            if (panDecks[p] == null || panColumns[p] == null || float.IsNaN(scaleUnder)) return;
            string who = N.Pan(p) + (up ? " up" : " down") + " at " + Clock(t);
            Check(up ? R.PanUpFor(p, t) > 0 : R.PanBoardFor(p, t) > 0, "P13 the " + (up ? "up" : "down") + " probe missed " + who);
            var d = SectionBox(panDecks[p]);
            double r = R.PanDiameter / 2, x = R.PanX[p], z = R.PanZ, top = R.Mint;
            // Under the deck: from the floor's underside to the deck, inside its round, only the column.
            float bottom = scaleUnder + .05f, deck = d.min.y - .05f;
            var under = Physics.OverlapBox(W(P(x, (bottom + deck) / 2, z)), P(r * .6, (deck - bottom) / 2, r * .6), frame.rotation, ~0, QueryTriggerInteraction.Ignore)
                               .Where(c => c != panColumns[p]).Select(c => Name(c.transform)).ToList();
            Check(under.Count == 0, "P13 " + who + ": under its deck besides its column " + string.Join(", ", under));
            int ring = 0, filled = 0;
            for (int a = 0; a < 24; a++)
                for (float y = bottom; y <= deck; y += .25f)
                {
                    double angle = a * 15 * Math.PI / 180;
                    ring++;
                    if (Overlaps(P(x + (r - .08) * Math.Cos(angle), y, z + (r - .08) * Math.Sin(angle)), new Vector3(.02f, .02f, .02f), panColumns[p])) filled++;
                }
            Check(ring > 0 && filled == ring, "P13 " + who + ": its column fills " + filled + " of " + ring + " points round its deck's edge from the floor's underside up");
            // Round the column, through the slab: the widest stretch of no solid outward from inside the column's round.
            double widest = 0, widestAt = 0, mid = top - (top - scaleUnder) / 2;
            for (int a = 0; a < 120; a++)
            {
                double angle = a * 3 * Math.PI / 180, run = 0;
                for (double s = r - .1; s <= r + .3; s += .005)
                {
                    bool solid = Physics.CheckSphere(W(P(x + s * Math.Cos(angle), mid, z + s * Math.Sin(angle))), .002f, ~0, QueryTriggerInteraction.Ignore);
                    run = solid ? 0 : run + .005;
                    if (run > widest) { widest = run; widestAt = angle * 180 / Math.PI; }
                }
            }
            Measure("P13 no hole round a pan's column wider than a third of BodyHalf, up or down", widest, HoleMost, who + ", at " + F(widestAt) + "°");
            if (up)
            {
                Measure("P13 a raised pan flush with the balcony (0.02 m)", Math.Abs(d.max.y - R.Finale), .02, who);
                double slack = Sagitta(R.PanDiameter);
                foreach (double off in new[] { -R.PanLandingHalf + .05, 0, R.PanLandingHalf - .05 })
                {
                    // Along z from the deck's middle onto the balcony: the gap between the last point on the deck and the first on the balcony.
                    var from = P(x + off, R.Finale, z);
                    Vector3 last = from, first = from;
                    bool onDeck = true, across = false;
                    for (double s = 0; s <= R.BalconyZ0 - z + .6; s += .005)
                    {
                        var q = P(x + off, R.Finale, z + s);
                        bool hit = Down(q + Vector3.up * .5f, 1f, out var h) && Mathf.Abs(L(h.point).y - (float)R.Finale) < .05f, deckHit = hit && h.collider == panDecks[p];
                        if (onDeck)
                        {
                            if (deckHit) { last = q; continue; }
                            onDeck = false;
                        }
                        if (hit && !deckHit) { first = q; across = true; break; }
                    }
                    double gap = across ? first.z - last.z : double.PositiveInfinity, want = R.BalconyZ0 - z - Math.Sqrt(r * r - off * off);
                    double miss = gap < want ? want - gap : Math.Max(0, gap - want - slack);
                    Measure("P13 a raised pan's step-off gap across its landing the Rules' (0.03 m; its 20-sided deck's sagitta allowed for)", miss, .03,
                            who + " at x " + F(x + off) + ": " + F(gap) + " m (the Rules " + F(want) + ")");
                    Measure("P13 a raised pan's step-off gap within the 1.5 m gap rule", gap, MaxGap, who + " at x " + F(x + off));
                }
                if (p == 0) Picture("pan_up_close", P(x + 3, R.Finale + 2, R.BalconyZ0 + 2), P(x, R.Finale, z), 66f);
            }
            Log("P13 " + who + ": deck top y " + F(d.max.y) + ", its column filling " + filled + " of " + ring + " points, the widest gap round it " + F(widest) + " m");
        }

        // R927 (v5 4.8, R725's) P14: shut, the disc fills the opening (every point inside its round, through the wall's depth).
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
                    double angle = a * 30 * Math.PI / 180;
                    points++;
                    if (Overlaps(P(s * Math.Cos(angle), c + s * Math.Sin(angle), R.DoorZ), P(.05, .05, depth), vaultDiscBody)) hit++;
                }
            Check(hit == points, "P14 shut (" + at + "): the disc misses " + (points - hit) + " of " + points + " points in the opening");
            Log("P14 shut (" + at + "): the disc fills " + hit + " of " + points + " points in the opening");
            Picture("door_shut", P(0, R.Finale + 2, R.BalconyZ0 + .5), P(0, R.Finale + 2.4, R.DoorZ), 66f);
        }

        // Passable: a DoorPassWidth way through the doorway DoorPassHeight over the floor is clear. At its first and last moments
        // that is the way DoorClearWidth measures there, from the opening's west side (the Rules' round, inside the built
        // polygon) to the rolling disc's rim (a box DoorPassWidth less 0.12 m long); wide open, a DoorPassWidth box from
        // DoorPassHeight up a metre in the doorway's middle.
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

        // Closing, the shove's leading (west) face never behind the disc's rim at any height a body stands in the doorway.
        static void ShoveLeads(double t)
        {
            if (vaultShoveShell == null || vaultDisc == null) return;
            var box = vaultShoveShell.GetComponent<BoxCollider>();
            if (box == null) return;
            var c = L(vaultDisc.position);
            float face = SectionBox(box).min.x, r = (float)R.DoorRadius;
            foreach (double h in new[] { .1, .5, 1.0, 1.5, 2.0 })
            {
                float dy = c.y - (float)(R.Finale + h);
                float rim = c.x - Mathf.Sqrt(Mathf.Max(0f, r * r - dy * dy));
                Measure("P14 closing, the shove's leading face never behind the disc's rim at a body's height (0.01 m)", face - rim, .01, Clock(t) + " at " + F(h) + " m");
            }
        }

        // The frozen time within ClearWindow that keeps every span's line clearest, with the round door shut (its span rides the
        // disc: R725's convention, the shut disc skipped and the sill found under it) and every board tile shut (the route
        // crosses file e's tiles): no bulkhead leaf over its half's middle, every roof drawer's face east of the ledge's middle
        // line, the die and every stamp PressHeadroom up, no roll within its round of a rolls' span's line. SectionValidator's
        // floor probes take a solid that is no span's own part for a wall there (Course01Validator.Walkable); `margin` is the
        // clearance left, metres, and `limit` what leaves it.
        static double SpanClearTime(out double margin, out string limit)
        {
            double best = T0, most = double.NegativeInfinity;
            limit = "nothing";
            var line = new[] { (R.GalleryRollHoleZ + R.GalleryRollDrainZ) / 2, (R.RampRollHoleZ + R.RampRollDrainZ) / 2 };
            var from = new int[rolls.Length];
            for (double u = 0; u < ClearWindow; u += .01)
            {
                double t = T0 + u;
                if (R.DoorOpen(t) > 0 || R.BoardStroke(R.BoardPatternTime(t)) > 0) continue;
                double m = R.PressDieBottom(t) - R.PressHeadroom;
                string w = "the press";
                for (int b = 0; b < R.BulkheadZ.Length; b++)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        double x = R.BulkheadHalfWidth - LeafReach(b, side, t);
                        if (x < m) { m = x; w = "door " + (b + 1); }
                    }
                for (int i = 0; i < R.DrawerZ.Length; i++)
                {
                    double x = R.DrawerFaceX(i, t) - R.ShelfX;
                    if (x < m) { m = x; w = N.RoofDrawer(i); }
                }
                for (int k = 0; k < R.StampZ.Length; k++)
                {
                    double x = R.StampBottom(k, t) - R.PressHeadroom;
                    if (x < m) { m = x; w = N.Stamp(k); }
                }
                for (int i = 0; i < rolls.Length; i++)
                {
                    double duration = RollDuration(i), hole = Gallery(i) ? R.GalleryRollHoleZ : R.RampRollHoleZ;
                    while (from[i] < rolls[i].Count && rolls[i][from[i]].Time < t - duration - 1) from[i]++;
                    for (int j = from[i]; j < rolls[i].Count && rolls[i][j].Time <= t + rollEmerge[i]; j++)
                    {
                        var e = rolls[i][j];
                        double age = t - e.Time;
                        if (age < -rollEmerge[i] || age > duration) continue;
                        double x = Math.Abs(hole - Math.Max(0, age) * R.RollSpeed - line[i]) - (e.Statue ? R.RollBigDiameter : R.RollSmallDiameter) / 2;
                        if (x < m) { m = x; w = SpawnerNames[i] + "' roll " + e.Serial; }
                    }
                }
                if (m > most) { most = m; best = t; limit = w; }
            }
            margin = most;
            return best;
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
            Check(R.DoorOpen(t) <= 0 && R.BoardStroke(R.BoardPatternTime(t)) <= 0, "P10 the clear time " + Clock(t) + " has the round door open or a tile away");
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
            // P14 (R725's): rolling, the disc's lowest point - followed through both readings either side of a roll's middle -
            // stays put: it rolls without slipping, both ways.
            for (int r = 0; r < 2; r++)
            {
                int a = 2 * r, b = a + 1;
                if (!discRead[a] || !discRead[b]) continue;
                float dt = (float)(discAt[b] - discAt[a]);
                var mid = Quaternion.Slerp(discRot[a], discRot[b], .5f);
                var bottom = Quaternion.Inverse(mid) * (Vector3.down * (float)R.DoorRadius);
                Vector3 pa = discPos[a] + discRot[a] * bottom, pb = discPos[b] + discRot[b] * bottom;
                float slip = (pb.x - pa.x) / dt, speed = (discPos[b].x - discPos[a].x) / dt;
                string way = r == 0 ? "rolling open" : "rolling shut";
                Measure("P14 the round door's disc rolls without slipping: its lowest point stays put (0.1 m/s)", Mathf.Abs(slip), .1, way + " at " + Clock((discAt[a] + discAt[b]) / 2), " m/s");
                Log("P14 " + way + ": the centre moves " + F(speed) + " m/s along x, the lowest point " + F(slip) + " m/s");
            }
            Log("P8 cue states seen: " + string.Join(", ", cueStates.OrderBy(k => k.Key).Select(k => k.Key + " " + k.Value)));
        }

        // ------------------------------------------------------------------ P5, P7, P11 probe bodies

        // A stand-in character for the trials (P7, P11-P14, P16): one upright capsule that the vault's hits find as a character
        // (an ICharacterDriver with an IHitReceiver, its "hips" the capsule's own body) and that takes them as a Pawn Rush pawn
        // does - a push is a change of speed, a drop lets go of the wall - falling with the Pawn Rush gravity (RiseGravity
        // rising, FallGravity falling). Holding: kinematic on the climb face, as RagdollPawn.ApplyClimbPose makes a climber (which
        // is why VaultDrawerPunch, not a YardImpact, punches it). Walk: R927, a flat speed (world) it keeps across the floor
        // while set (P13's step off a pan). Not a ragdoll: it never steps up, stands up or grips.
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
            for (int row = 0; row < 2; row++) trials.Add(LeafTrial(row));
            for (int b = 0; b < R.BulkheadZ.Length; b++)
                for (int side = -1; side <= 1; side += 2) trials.Add(DoorTrial(b, side));
            for (int j = 0; j < ClimbHeights.Length; j++)
                for (int k = 0; k < R.ClimbFiles; k++) trials.Add(ClimbTrial(k, j));
            // R927 (v5): the stamps' crush, the pans' ride, the round door's closing shove, the chandeliers' slide, the board's tiles.
            for (int k = 0; k < R.StampZ.Length; k++) trials.Add(StampTrial(k));
            for (int p = 0; p < R.PanX.Length; p++) trials.Add(PanTrial(p));
            trials.Add(VaultDoorTrial());
            for (int k = 0; k < R.ChandelierZ.Length; k++) trials.Add(ChandelierTrial(k));
            trials.Add(BoardTrial(false));
            trials.Add(BoardTrial(true));
            trialIndex = 0;
            trialStage = 0;
            YardKit.HitGiven -= OnTrialHit;
            YardKit.HitGiven += OnTrialHit;
            KillVolume.Entered -= OnTrialFall;
            KillVolume.Entered += OnTrialFall;
            Log("Planned " + trials.Count + " trials with probe bodies: " + string.Join(", ", trials.Select(t => t.Name)));
        }

        static bool Trials()
        {
            if (trialIndex >= trials.Count)
            {
                ObstacleClock.Use(null);
                YardKit.HitGiven -= OnTrialHit;
                KillVolume.Entered -= OnTrialFall;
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

        // A capsule BodyHalf round and `tall` tall, upright in the section frame at a section point: a loose body, or a probe
        // character (`character`).
        static Rigidbody Capsule(string name, Vector3 centre, float tall, bool character, bool holding = false)
        {
            var go = new GameObject(name);
            go.transform.SetPositionAndRotation(W(centre), frame.rotation);
            var shape = go.AddComponent<CapsuleCollider>();
            shape.radius = (float)R.BodyHalf;
            shape.height = tall;
            shape.direction = 1;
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

        // P5: loose bodies put on a row's raised leaves at its hold (the clock held there, the decks wet: VaultPlate) slide
        // down over the hinge, and the first thing under them off their leaf is the belt; none falls through the hole by the
        // rail. Six a leaf, each at its own place along it (1.8 m apart) and a quarter, half or three quarters up its slope:
        // R927's first run had them in two lines of three, and an upper one came to rest leaning on a lower one that stood in
        // the crease (plain capsules: the belt carries characters only), its middle still over the leaf.
        static Trial LeafTrial(int row)
        {
            var bodies = new List<Rigidbody>();
            var start = new Dictionary<Rigidbody, Collider>();
            var after = new Dictionary<Rigidbody, string>();
            var lowest = new Dictionary<Rigidbody, float>();
            float tall = (float)R.HammerBodyTop, radius = (float)R.BodyHalf;
            return new Trial
            {
                Name = "leaves " + (row == 0 ? "W" : "E") + " raised", From = HoldMiddle(row), Hold = true, Seconds = 3f,
                Begin = () =>
                {
                    for (int i = 0; i < R.PlateCount; i++)
                    {
                        var deck = decks[row, i];
                        if (deck == null || plates[row, i] == null) continue;
                        var hinge = L(plates[row, i].transform.position);
                        Vector3 slope = LDir(deck.transform.right), normal = LDir(deck.transform.up);
                        float midZ = SectionBox(deck).center.z;
                        for (int k = 0; k < 6; k++)
                        {
                            float u = new[] { .25f, .5f, .75f }[k % 3], dz = -.375f + .15f * k;
                            var surface = new Vector3(hinge.x, hinge.y, midZ + dz * (float)R.PlateLong) + slope * (u * (float)R.PlateWide);
                            var centre = surface + normal * (radius + .03f) + Vector3.up * (tall * .5f - radius);
                            var body = Capsule("P5 body " + (bodies.Count + 1), centre, tall, false);
                            bodies.Add(body);
                            start[body] = deck;
                            lowest[body] = float.MaxValue;
                        }
                    }
                },
                Follow = () =>
                {
                    foreach (var body in bodies)
                    {
                        if (body == null) continue;
                        lowest[body] = Mathf.Min(lowest[body], L(body.position).y - tall * .5f);
                        if (after.ContainsKey(body)) continue;
                        var under = Under(body);
                        if (under != start[body]) after[body] = under != null ? under.name : "nothing";
                    }
                },
                Judge = () =>
                {
                    foreach (var body in bodies)
                    {
                        if (body == null) continue;
                        int leaf = Mathf.Clamp(Mathf.FloorToInt((L(body.position).z - (float)R.PlateZ0) / (float)R.PlatePitch), 0, R.PlateCount - 1);
                        string who = body.name + " by " + N.Leaf(row, leaf);
                        after.TryGetValue(body, out string first);
                        Expect("P5 a body on a raised leaf slides off it onto the belt", first == N.StripBelt, who + ": first off its leaf " + (first ?? "still on it after 3 s"));
                        Expect("P5 a body on a raised leaf never falls into the pit", lowest[body] >= (float)R.Gallery - .3f, who + ": down to y " + F(lowest[body]));
                        Log("P5 " + who + ": off its leaf onto " + (first ?? "nothing yet") + ", ends at " + V(L(body.position)));
                    }
                    Remove(bodies);
                },
            };
        }

        // P7 (spec v3 2.3: "the re-opening stroke must not pin a pawn"): probe characters standing in a leaf's parking quarter
        // (between its hinge, the wall or rail and its free end's reach) as it starts to reopen - near the wall and further
        // out, near the hinge line and toward the leaf's end - are shoved out by the leaf's shells; none may be squeezed
        // against the leaf, the wall or the rail (more than SqueezeDepth in for SqueezeSeconds, or still in it at the end), nor
        // flung (faster flat than twice BulkheadPush, or higher than a pawn's own jump, JumpApex). A probe the reopening shove
        // lets through the leaf (YardImpact.shoveThrough: the pair ignores each other) is not held by it, so only the wall or
        // rail can squeeze it then (R927: the first run counted the let-through leaf passing over a probe as a squeeze). The
        // trial runs on DoorAfter past the stroke (the leaf rests BulkheadRest before it shuts again); a probe the leaf takes
        // back while it still overlaps it (the let-through ends) is pushed out over the next steps, so "still in at the end"
        // only counts once it has lasted EndGrace (R927's second run: one probe 0.12 m in the parked leaf, one frame long).
        const float DoorLead = .4f, DoorAfter = 1.3f, SqueezeDepth = .05f, SqueezeSeconds = .2f, EndGrace = .1f;

        static Trial DoorTrial(int b, int side)
        {
            int s = side < 0 ? 0 : 1;
            var bodies = new List<Rigidbody>();
            var squeezed = new Dictionary<Rigidbody, float>();
            var longest = new Dictionary<Rigidbody, float>();
            var deepest = new Dictionary<Rigidbody, float>();
            var fastest = new Dictionary<Rigidbody, float>();
            var highest = new Dictionary<Rigidbody, float>();
            Collider fixedSide = null;
            float tall = (float)R.HammerBodyTop, last = 0f;
            double reopen = T0;
            // The leaf starts back from shut: the first time it leaves BulkheadOut 1.
            for (double t = T0; t < T0 + 2 * R.BulkheadCycle; t += .01)
                if (R.BulkheadOut(b, side, t) >= 1 - 1e-9 && R.BulkheadOut(b, side, t + .01) < 1 - 1e-9) { reopen = t + .01; break; }
            return new Trial
            {
                Name = "door " + (b + 1) + (side < 0 ? " W" : " E") + " reopening", From = reopen - DoorLead, Seconds = DoorLead + (float)R.BulkheadLeg + DoorAfter,
                Begin = () =>
                {
                    fixedSide = NamedCollider(side < 0 ? "RV wall W" : "RV rail low path E");
                    var hinge = Hinge(b, s);
                    float inward = -side;
                    foreach (var spot in new[] { new Vector2(.55f, .75f), new Vector2(.55f, 2.35f), new Vector2(1.25f, 1.55f), new Vector2(1.95f, .75f), new Vector2(1.95f, 2.35f) })
                    {
                        var centre = hinge + new Vector3(inward * spot.x, (float)R.Ground - hinge.y + tall * .5f + .01f, spot.y);
                        var body = Capsule("P7 probe " + (bodies.Count + 1), centre, tall, true);
                        bodies.Add(body);
                        squeezed[body] = longest[body] = deepest[body] = fastest[body] = 0f;
                        highest[body] = float.MinValue;
                    }
                    last = Time.time;
                },
                Follow = () =>
                {
                    float dt = Time.time - last;
                    last = Time.time;
                    var leaf = doorBoxes[b, s];
                    foreach (var body in bodies)
                    {
                        if (body == null) continue;
                        var shape = body.GetComponent<CapsuleCollider>();
                        float depth = Math.Max(Holds(shape, leaf), Into(shape, fixedSide));
                        deepest[body] = Mathf.Max(deepest[body], depth);
                        squeezed[body] = depth > SqueezeDepth ? squeezed[body] + dt : 0f;
                        longest[body] = Mathf.Max(longest[body], squeezed[body]);
                        fastest[body] = Mathf.Max(fastest[body], Flat(LDir(body.linearVelocity)).magnitude);
                        highest[body] = Mathf.Max(highest[body], L(body.position).y - tall * .5f - (float)R.Ground);
                    }
                },
                Judge = () =>
                {
                    var leaf = doorBoxes[b, s];
                    foreach (var body in bodies)
                    {
                        if (body == null) continue;
                        var shape = body.GetComponent<CapsuleCollider>();
                        var probe = body.GetComponent<Probe>();
                        float end = Math.Max(Holds(shape, leaf), Into(shape, fixedSide));
                        int shoves = HitsOn(probe).Count;
                        string who = body.name + " by door " + (b + 1) + (side < 0 ? " W" : " E");
                        Expect("P7 probes in a parking quarter as its leaf reopens are never pinned against the leaf, the wall or the rail",
                               longest[body] < SqueezeSeconds && (end <= .02f || squeezed[body] < EndGrace),
                               who + ": squeezed " + F(longest[body]) + " s (deepest " + F(deepest[body]) + " m), " + F(end) + " m in at the end for " + F(squeezed[body]) + " s");
                        Expect("P7 probes in a parking quarter as its leaf reopens are never flung",
                               fastest[body] <= 2 * R.BulkheadPush && highest[body] <= R.JumpApex, who + ": " + F(fastest[body]) + " m/s flat, " + F(highest[body]) + " m up");
                        Log("P7 " + who + ": " + shoves + " shove(s), squeezed " + F(longest[body]) + " s at most (deepest " + F(deepest[body]) + " m), fastest " + F(fastest[body]) +
                            " m/s, highest " + F(highest[body]) + " m, ends at " + V(L(body.position)));
                    }
                    Remove(bodies);
                    trialHits.Clear();
                },
            };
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

        // P11: the probe climber's body (ClimbBodyTall, as the Rules model a climber) hugging file k's face at three heights:
        // its top just into the band from below, filling it, its bottom just in it from above.
        static readonly double[] ClimbHeights =
        {
            R.ClimbBandLow - R.ClimbBodyTall / 2 + .15, (R.ClimbBandLow + R.ClimbBandHigh) / 2, R.ClimbBandHigh + R.ClimbBodyTall / 2 - .15,
        };
        const float ClimbLead = .6f, ClimbFall = 2f;

        // P11: a probe climber put on file k's face (held there, kinematic, its front 2 cm off the face) ClimbLead before its
        // drawer punches: the punch must come from its own file's VaultDrawerPunch while the drawer punches out, once, with
        // ClimbPunchPush toward -z and ClimbPunchLift up, no knockdown and a let-go; then it must come down on its feet (the
        // landing as RagdollPawn judges it, under LandingKnockdown) on the climb landing, never into the pit.
        static Trial ClimbTrial(int k, int j)
        {
            Rigidbody body = null;
            Probe probe = null;
            int before = 0;
            float tall = (float)R.ClimbBodyTall, low = float.MaxValue, bottom = (float)(ClimbHeights[j] - R.ClimbBodyTall / 2);
            double punch = T0;
            while (R.ClimbPunching(k, punch)) punch += .05;
            punch += R.ClimbPunchIn(k, punch);
            string height = j == 0 ? "low" : j == 1 ? "in the band" : "high";
            return new Trial
            {
                Name = "climber on file " + k + ", " + height, From = punch - ClimbLead, Seconds = ClimbLead + (float)R.ClimbOut + ClimbFall,
                Begin = () =>
                {
                    var centre = P(R.ClimbFileX(k), ClimbHeights[j], R.ClimbFaceFrontZ - R.BodyHalf - .02);
                    body = Capsule("P11 climber " + k + " " + height, centre, tall, true, true);
                    probe = body.GetComponent<Probe>();
                    before = punches[k] != null ? punches[k].Punched : 0;
                    low = float.MaxValue;
                },
                Follow = () =>
                {
                    if (body != null) low = Mathf.Min(low, L(body.position).y - tall * .5f);
                },
                Done = () => probe != null && probe.Landed != null && Time.time - probe.LandedTime > .3f,
                Judge = () =>
                {
                    string who = "file " + k + ", " + height + " (its bottom at y " + F(bottom) + ")";
                    if (probe == null) { Check(false, "P11 no climber for " + who); return; }
                    var sources = HitsOn(probe).Select(h => h.Source).ToList();
                    Expect("P11 a probe climber on the face is punched off", probe.Hits > 0, who + ": never hit");
                    if (probe.Hits > 0)
                    {
                        bool own = punches[k] != null && sources.Count > 0 && sources.All(x => x == punches[k]);
                        Expect("P11 the punch is its own file's drawer's, while it punches out (ClimbPunching)", own && R.ClimbPunching(k, probe.FirstAt),
                               who + ": by " + string.Join(", ", sources.Select(x => x != null ? Name(x.transform) : "nothing")) + " at " + Clock(probe.FirstAt));
                        var want = new Vector3(0f, (float)R.ClimbPunchLift, -(float)R.ClimbPunchPush);
                        Measure("P11 the punch ClimbPunchPush toward -z and ClimbPunchLift up (0.02 m/s)", (LDir(probe.FirstPush) - want).magnitude, .02, who + ": " + V(LDir(probe.FirstPush)), " m/s");
                        Expect("P11 the punch is a let-go, no knockdown", probe.FirstDown == 0f && probe.FirstDrop, who + ": knockdown " + F(probe.FirstDown) + " s, drop " + probe.FirstDrop);
                        Expect("P11 once a punch", probe.Hits == 1 && punches[k] != null && punches[k].Punched - before == 1,
                               who + ": " + probe.Hits + " hit(s), the punch counted " + (punches[k] != null ? punches[k].Punched - before : 0));
                        var on = probe.Landed != null ? L(probe.LandedAt) : Vector3.zero;
                        bool landing = probe.Landed != null && probe.Landed.name == N.Landing && on.x >= R.WalkX0 && on.x <= R.WalkX1 && on.z >= R.LandingZ0 && on.z <= R.LandingZ1;
                        Expect("P11 a punched climber lands on the climb landing", landing, who + ": " + (probe.Landed != null ? Name(probe.Landed.transform) + " at " + V(on) : "nothing in " + F(ClimbFall) + " s"));
                        if (probe.Landed != null)
                            Measure("P11 a punched climber lands on its feet (its landing as RagdollPawn judges it, under LandingKnockdown)",
                                    probe.LandedSpeed / Math.Sqrt(R.FallGravity / R.Gravity), R.LandingKnockdown, who + " from " + F(bottom - on.y) + " m", " m/s");
                        Expect("P11 a punched climber never falls into the pit", low >= (float)R.Gallery - .3f, who + ": down to y " + F(low));
                    }
                    Log("P11 " + who + ": " + probe.Hits + " hit(s)" + (probe.Hits > 0 ? " at " + Clock(probe.FirstAt) + ", push " + V(LDir(probe.FirstPush)) : "") +
                        ", lands on " + (probe.Landed != null ? Name(probe.Landed.transform) + " at " + V(L(probe.LandedAt)) + " at " + F(probe.LandedSpeed) + " m/s" : "nothing"));
                    Remove(new[] { body });
                    trialHits.Clear();
                },
            };
        }

        // ------------------------------------------------------------------ P12-P16 probe bodies (v5)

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

        // P12 (v5 4.6): probe characters standing under a stamp as it falls - by each wall and in the line's middle, on the
        // die's middle line and StampAcrossOff either side of it - and one in the pocket beside it. Every one under the die is
        // crushed once, by its own stamp's shell, while the die falls, knocked down for StampKnockdown and pushed out of the
        // die's z band to the nearer side (dead centre -z), StampCrushPush (the race's forward share of it toward +z); never
        // squeezed into the die or the line's walls (SqueezeDepth for SqueezeSeconds, or still in at the end past EndGrace),
        // nor flung (faster flat than twice StampCrushPush, or higher than JumpApex); and it ends out of the die's band. The
        // pocket's is never touched. The trial runs from StampLead before the fall through the sit and the rise and
        // StampAfter on.
        const float StampLead = .3f, StampAfter = .5f, StampAcrossOff = .8f;

        static Trial StampTrial(int k)
        {
            var bodies = new List<Watched>();
            Watched pocket = null;
            List<Collider> solids = null;
            float tall = (float)R.HammerBodyTop, last = 0f;
            double fall = Next(R.StampCycle - R.StampFall - R.StampPhase(k), R.StampCycle);
            return new Trial
            {
                Name = N.Stamp(k) + " falling", From = fall - StampLead, Seconds = StampLead + (float)(R.StampFall + R.StampSit + R.StampRise) + StampAfter,
                Begin = () =>
                {
                    solids = new[] { NamedCollider("RV minting line wall W"), NamedCollider("RV minting line wall E"), stampBoxes[k] }.Where(c => c != null).ToList();
                    double edge = R.MintLineX1 - R.BodyHalf - .05;
                    foreach (double x in new[] { -edge, 0, edge })
                        foreach (double dz in new[] { -StampAcrossOff, 0, StampAcrossOff })
                            bodies.Add(Watch(Capsule("P12 probe " + (bodies.Count + 1), P(x, mintTop + tall * .5f + .01f, R.StampZ[k] + dz), tall, true)));
                    // The pocket after the die (the last die's before it), between the crushed probes' lines, which slide into it.
                    int i = k < R.StampZ.Length - 1 ? k : k - 1;
                    pocket = Watch(Capsule("P12 pocket probe", P(-edge / 2, mintTop + tall * .5f + .01f, (R.StampPocketZ0(i) + R.StampPocketZ1(i)) / 2), tall, true));
                    last = Time.time;
                },
                Follow = () =>
                {
                    float dt = Time.time - last;
                    last = Time.time;
                    foreach (var w in bodies) Follow(w, dt, solids);
                    Follow(pocket, dt, solids);
                },
                Judge = () =>
                {
                    var shell = stampShells[k];
                    foreach (var w in bodies)
                    {
                        if (w.Body == null || w.Probe == null) continue;
                        var hits = HitsOn(w.Probe);
                        var end = L(w.Body.position);
                        double dz = w.Start.z - R.StampZ[k];
                        int side = dz > .01 ? 1 : -1;
                        var push = hits.Count > 0 ? Flat(LDir(hits[0].Push)) : Vector3.zero;
                        string who = w.Body.name + " under " + N.Stamp(k) + " at " + V(w.Start);
                        Expect("P12 a probe under a falling stamp is crushed once, by its own stamp's shell, while it falls",
                               hits.Count == 1 && shell != null && hits[0].Source == shell && R.StampAt(k, w.Probe.FirstAt) == R.PressStage.Falling,
                               who + ": " + hits.Count + " hit(s)" + (hits.Count > 0 ? " by " + Name(hits[0].Source.transform) + " at " + Clock(w.Probe.FirstAt) + " (" + R.StampAt(k, w.Probe.FirstAt) + ")" : ""));
                        if (hits.Count == 0) continue;
                        Expect("P12 the crush knocks down for StampKnockdown", Mathf.Abs(hits[0].Down - (float)R.StampKnockdown) < 1e-3f, who + ": " + F(hits[0].Down) + " s");
                        double want = side < 0 ? R.StampCrushPush : R.StampCrushPush * (shell != null ? shell.forwardShare : 1f);
                        Expect("P12 the crush pushes out of the die's band to the nearer side (dead centre -z), straight along z",
                               Math.Sign(push.z) == side && Mathf.Abs(push.x) <= .1f * Mathf.Abs(push.z), who + ": push " + V(push));
                        Measure("P12 the crush StampCrushPush out of the band (the race's forward share of it toward +z; 0.3 m/s)", Math.Abs(push.magnitude - want), .3, who + ": " + F(push.magnitude) + " m/s", " m/s");
                        float depth = Depth(w, solids);
                        Expect("P12 a crushed probe is never pinned under the die or against the line's walls", w.Longest < SqueezeSeconds && (depth <= .02f || w.Squeezed < EndGrace), who + ": " + Story(w));
                        Expect("P12 a crushed probe is never flung", w.Fastest <= 2 * R.StampCrushPush && w.Highest - w.StartBottom <= R.JumpApex, who + ": " + Story(w));
                        Expect("P12 a crushed probe ends out of the die's band", end.z <= R.StampBandZ0(k) + .05 || end.z >= R.StampBandZ1(k) - .05, who + ": ends at z " + F(end.z) +
                               " (the band " + F(R.StampBandZ0(k)) + ".." + F(R.StampBandZ1(k)) + ")");
                        Log("P12 " + who + ": crushed at " + Clock(w.Probe.FirstAt) + ", push " + V(push) + ", " + Story(w));
                    }
                    if (pocket != null && pocket.Probe != null)
                    {
                        int hits = HitsOn(pocket.Probe).Count;
                        Expect("P12 a probe in a pocket is never stamped", hits == 0 && pocket.Longest < SqueezeSeconds, pocket.Body.name + " beside " + N.Stamp(k) + ": " + hits + " hit(s), " + Story(pocket));
                        Log("P12 the pocket's probe beside " + N.Stamp(k) + ": " + hits + " hit(s), " + Story(pocket));
                    }
                    Remove(bodies.Select(w => w.Body).Concat(new[] { pocket != null ? pocket.Body : null }));
                    trialHits.Clear();
                },
            };
        }

        // P13 (v5 4.7): a probe character standing on a pan as it rises (put on it PanLead before the rise, south of its middle)
        // rides it up to PanUpTop; walking north at RunSpeed from PanStep after the pan reaches the top, it steps off across its
        // landing onto the balcony and stands there - never dropping below the deck it rode (into the hole, the step-off gap or
        // the pit), never squeezed into the pan's deck or column.
        const float PanLead = .5f, PanStep = .2f, PanAfter = .8f;

        static Trial PanTrial(int p)
        {
            Watched w = null;
            Collider balcony = null;
            float tall = (float)R.HammerBodyTop, last = 0f, rode = float.MinValue;
            double top = Next(R.PanDown + R.PanRise - R.PanPhase[p], R.PanCycle), walkAt = top + PanStep;
            int stage = 0;   // riding, walking, stopped
            double stoppedAt = 0;
            return new Trial
            {
                Name = "a probe riding " + N.Pan(p), From = top - R.PanRise - PanLead, Seconds = PanLead + (float)(R.PanRise + R.PanUp) + PanAfter,
                Begin = () =>
                {
                    balcony = NamedCollider(N.Balcony);
                    w = Watch(Capsule("P13 probe on " + N.Pan(p), P(R.PanX[p], R.PanDownTop + tall * .5f + .01f, R.PanZ - .5), tall, true));
                    last = Time.time;
                },
                Follow = () =>
                {
                    float dt = Time.time - last;
                    last = Time.time;
                    Follow(w, dt, new[] { panDecks[p], panColumns[p] }.Where(c => c != null));
                    if (w == null || w.Body == null || w.Probe == null) return;
                    var at = L(w.Body.position);
                    if (stage == 0)
                    {
                        rode = Mathf.Max(rode, at.y - tall * .5f);
                        if (ObstacleClock.Now >= walkAt) { stage = 1; w.Probe.Walk = frame.forward * (float)R.RunSpeed; }
                    }
                    else if (stage == 1 && at.z >= R.BalconyZ0 + .8)
                    {
                        stage = 2;
                        stoppedAt = Time.timeAsDouble;
                        w.Probe.Walk = Vector3.zero;
                    }
                },
                Done = () => stage == 2 && Time.timeAsDouble - stoppedAt > .4,
                Judge = () =>
                {
                    if (w == null || w.Body == null) return;
                    string who = w.Body.name;
                    var under = Under(w.Body);
                    var end = L(w.Body.position);
                    Expect("P13 a probe on a pan rides it up to PanUpTop", rode >= R.PanUpTop - .05, who + ": up to y " + F(rode));
                    Expect("P13 a probe on a raised pan steps off north across its landing onto the balcony", stage == 2 && under != null && under == balcony && end.z >= R.BalconyZ0 + .3,
                           who + ": " + (stage == 2 ? "stopped" : "still walking") + " on " + (under != null ? Name(under.transform) : "nothing") + " at " + V(end));
                    Expect("P13 a probe riding a pan never drops below its deck nor is squeezed into it", w.Lowest >= R.PanDownTop - .1 && w.Longest < SqueezeSeconds, who + ": " + Story(w));
                    Log("P13 " + who + ": rode up to y " + F(rode) + ", " + Story(w));
                    Remove(new[] { w.Body });
                    trialHits.Clear();
                },
            };
        }

        // P14 (v5 4.8): probe characters standing in the doorway as the round door starts to close (DoorTrialLead before the
        // closing roll), DoorSpotX either side of the middle and DoorSpotZ either side of the wall's middle plane, are shoved by
        // its shove, out along -+z to the side they stand on, never knocked down, never squeezed against the disc or the
        // doorway's walls, corners and sill, nor flung (faster flat than twice DoorShovePush, or higher than JumpApex), and end
        // clear of the disc's way (DoorThick / 2 + BodyHalf off the middle plane).
        const float DoorTrialLead = .4f, DoorTrialAfter = 1f, DoorSpotX = .35f, DoorSpotZ = .35f;

        static Trial VaultDoorTrial()
        {
            var bodies = new List<Watched>();
            List<Collider> solids = null;
            float tall = (float)R.HammerBodyTop, last = 0f;
            double close = Next(R.DoorRoll + R.DoorOpenHold, R.DoorPeriod);
            return new Trial
            {
                Name = "the round door closing", From = close - DoorTrialLead, Seconds = DoorTrialLead + (float)R.DoorRoll + DoorTrialAfter,
                Begin = () =>
                {
                    solids = content.GetComponentsInChildren<Collider>(true)
                                    .Where(c => !c.isTrigger && (c.name.StartsWith("RV door wall ") || c.name.StartsWith("RV doorway corner ") || c.name == N.DoorSill)).ToList();
                    if (vaultDiscBody != null) solids.Add(vaultDiscBody);
                    foreach (double x in new[] { -DoorSpotX, DoorSpotX })
                        foreach (double dz in new[] { -DoorSpotZ, DoorSpotZ })
                            bodies.Add(Watch(Capsule("P14 probe " + (bodies.Count + 1), P(x, R.Finale + tall * .5f + .01f, R.DoorZ + dz), tall, true)));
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
                        int side = w.Start.z > R.DoorZ ? 1 : -1;
                        var push = hits.Count > 0 ? Flat(LDir(hits[0].Push)) : Vector3.zero;
                        string who = w.Body.name + " in the doorway at " + V(w.Start);
                        Expect("P14 probes in the doorway as the round door closes are shoved by its shove out along -+z, to the side they stand on",
                               hits.Count > 0 && hits.All(h => h.Source == vaultShoveShell) && Math.Sign(push.z) == side && Mathf.Abs(push.x) <= .2f * Mathf.Abs(push.z),
                               who + ": " + hits.Count + " hit(s)" + (hits.Count > 0 ? " by " + string.Join(", ", hits.Select(h => Name(h.Source.transform)).Distinct()) + ", the first " + V(push) : ""));
                        Expect("P14 the round door's shove never knocks down", hits.All(h => h.Down <= 0f), who + ": knockdowns " + string.Join(", ", hits.Select(h => F(h.Down))));
                        float depth = Depth(w, solids);
                        Expect("P14 probes in the doorway are never pinned by the closing door", w.Longest < SqueezeSeconds && (depth <= .02f || w.Squeezed < EndGrace), who + ": " + Story(w));
                        Expect("P14 probes in the doorway are never flung by the closing door", w.Fastest <= 2 * R.DoorShovePush && w.Highest - w.StartBottom <= R.JumpApex, who + ": " + Story(w));
                        Expect("P14 probes in the doorway end clear of the disc's way", Math.Abs(end.z - R.DoorZ) >= R.DoorThick / 2 + R.BodyHalf, who + ": ends at " + V(end));
                        Log("P14 " + who + ": " + hits.Count + " shove(s), the first " + V(push) + ", " + Story(w));
                    }
                    Remove(bodies.Select(w => w.Body));
                    trialHits.Clear();
                },
            };
        }

        // P15 (v5 4.2): loose bodies put on chandelier k's deck held at its tipped hold (ChandelierAngleMax, the deck wet: the clock
        // held there) slide off it; the first thing under each off its deck is nothing - the pit (CP7), never a neighbouring
        // deck, the terrace or the mint landing - and each falls on past ChandelierTop - 2 m. Six a deck (in the deck's own
        // frame, x across the line - east up the slope - and z along it): on its middle, up its high side, down its low side,
        // toward either neighbour, and up toward a neighbour. Plain capsules: the deck's slide assist (VaultTipDeck) pulls
        // characters only, so these slide by the wet deck alone.
        static readonly Vector2[] DeckSpots = { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(-.8f, 0f), new Vector2(0f, 1.1f), new Vector2(0f, -1.1f), new Vector2(.9f, .9f) };

        static Trial ChandelierTrial(int k)
        {
            var bodies = new List<Rigidbody>();
            var after = new Dictionary<Rigidbody, string>();
            var lowest = new Dictionary<Rigidbody, float>();
            float tall = (float)R.HammerBodyTop, radius = (float)R.BodyHalf;
            double hold = Next(R.ChandelierLevel + R.ChandelierTilt + R.ChandelierHold / 2 - R.ChandelierPhase[k], R.ChandelierCycle);
            return new Trial
            {
                Name = N.Chandelier(k) + " tipped", From = hold, Hold = true, Seconds = 3f,
                Begin = () =>
                {
                    var tip = chandeliers[k];
                    if (tip == null || tip.Deck == null) return;
                    var normal = LDir(tip.Deck.transform.up);
                    foreach (var spot in DeckSpots)
                    {
                        var surface = L(tip.transform.TransformPoint(new Vector3(spot.x, 0f, spot.y)));
                        var body = Capsule("P15 body " + (bodies.Count + 1), surface + normal * (radius + .03f) + Vector3.up * (tall * .5f - radius), tall, false);
                        bodies.Add(body);
                        lowest[body] = float.MaxValue;
                    }
                },
                Follow = () =>
                {
                    var deck = chandeliers[k] != null ? chandeliers[k].Deck : null;
                    foreach (var body in bodies)
                    {
                        if (body == null) continue;
                        lowest[body] = Mathf.Min(lowest[body], L(body.position).y - tall * .5f);
                        if (after.ContainsKey(body)) continue;
                        var under = Under(body);
                        if (under != deck) after[body] = under != null ? Name(under.transform) : "nothing";
                    }
                },
                Judge = () =>
                {
                    Check(bodies.Count == DeckSpots.Length, "P15 " + N.Chandelier(k) + ": " + bodies.Count + " bodies put on its deck (" + DeckSpots.Length + " wanted)");
                    foreach (var body in bodies)
                    {
                        if (body == null) continue;
                        after.TryGetValue(body, out string first);
                        string who = body.name + " on " + N.Chandelier(k);
                        Expect("P15 a body on a tipped chandelier slides off into the pit, never onto a neighbour, the terrace or the landing",
                               first == "nothing" && lowest[body] < R.ChandelierTop - 2, who + ": first off its deck " + (first ?? "still on it after 3 s") + ", down to y " + F(lowest[body]));
                        Log("P15 " + who + ": off its deck onto " + (first ?? "nothing yet") + ", down to y " + F(lowest[body]) + ", ends at " + V(L(body.position)));
                    }
                    Remove(bodies);
                },
            };
        }

        // P16 (v5 4.9): a probe character standing on the first tile a pattern opens (put there in its warning) falls through as
        // the tile opens - an opening tile comes at nobody: no hit - into the board's own kill volume (a quick respawn at CP9);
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
                Done = () => w != null && w.Body != null && L(w.Body.position).y < R.BoardKillY0 - 1,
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

        // ------------------------------------------------------------------ pictures

        static void Overviews()
        {
            if (NoCapture) return;
            pictures.Enqueue(() => TopView("overview_top"));
            Picture("from_entrance", P(0, R.Ground + 3.5, R.StartZ - 1), P(0, R.Ground + 2, R.TowerFieldZ0 + 20), 70f);
            Picture("fork1", P(-6, R.Ground + 9, R.CarpetZ0), P(-8, R.Ground + 1, R.LowPathZ0 + 12), 70f);
            Picture("coins", P(R.ForecourtX1 + 1, R.Ground + 6, R.ForecourtZ1 - 4), P(0, R.Ground + 2.5, R.TowerZ(R.TowerRest)), 66f);
            Picture("low_path", P(R.LowPathX, R.Ground + 3, R.LowPathZ0 - 3), P(R.LowPathX, R.Ground + 1, R.LowPathZ1), 70f);
            Picture("j1_fork2", P(R.J1CircleX, R.Gallery + 6, R.J1Z0 - 3), P(R.J1CircleX, R.Gallery, R.J1Z1 + 4), 70f);
            Picture("walkway", P(R.WalkX1 + 4, R.Gallery + 5, R.WalkZ0), P(R.HammerAxleX, R.Gallery + 1, (R.WalkZ0 + R.WalkZ1) / 2), 70f);
            Picture("climb_face", P(R.HammerAxleX + 2, R.Gallery + 2, R.LandingZ0), P(R.HammerAxleX, R.Gallery + 2, R.FaceZ), 60f);
            Picture("roof", P(R.V1X1 + 5, R.Roof + 6, R.V1Z0 - 1), P(R.ShelfX, R.Roof, (R.V1Z0 + R.V2Z1) / 2), 66f);
            Picture("court", P(R.BridgeX0, R.Gallery + 7, R.CourtZ0 - 2), P(R.PressX, R.Gallery, R.PressZ), 66f);
            Picture("strip", P((R.StripX0 + R.StripX1) / 2, R.Gallery + 5, R.StripZ0 - 5), P((R.StripX0 + R.StripX1) / 2, R.Gallery, R.StripZ1), 66f);
            Picture("terrace", P(R.Landing2X0, R.Terrace + 4, R.TerraceZ0 - 1), P(R.ExitX, R.Terrace + 1, R.TerraceZ1), 70f);
            // R927 (v5 4): fork 3 over the chasm, the coin chute ramp and the minting line, the scale room and the balcony, the
            // board from the doorway, the runout and its arch.
            Picture("fork3", P(2, R.Terrace + 6, R.TerraceZ1 - 5), P(2, R.Terrace, R.ChasmZ1), 74f);
            Picture("mint", P(0, R.Terrace + 3, R.MintLandingZ0 + 1), P(0, R.Mint + 1.5, R.MintLineZ0 + 4), 70f);
            Picture("scales", P(0, R.Mint + 2.5, R.MintLineZ1 - 3), P(0, R.Mint + 2, R.BalconyZ0), 70f);
            Picture("board", P(0, R.Finale + 4, R.DoorWallZ1 + .2), P(0, R.Finale, (R.BoardZ0 + R.BoardZ1) / 2), 70f);
            Picture("runout_arch", P(R.ExitX, R.Finale + 2.5, R.RunoutZ0 + 1), P(R.ExitX, R.Finale + 2, R.ExitZ), 70f);
        }

        static void Picture(string name, Vector3 eye, Vector3 target, float fieldOfView)
        {
            if (NoCapture) return;
            pictures.Enqueue(() => CaptureView(name, eye, target, Vector3.up, fieldOfView, false, 1536, 1024));
        }

        // The whole vault from straight above, the way on up the picture, with its roofs (R927: the hall's, the mint hall's, the
        // board's and the runout's) and anything else that starts over the runout's walls (the chandeliers' crown frame) not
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

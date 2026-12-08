using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using N = ChessFight.PawnRush.RoyalWardrobeBuilder.Names;
using Object = UnityEngine.Object;
using R = ChessFight.Network.RoyalWardrobeRules;

namespace ChessFight.PawnRush.Editor
{
    // R967: the royal wardrobe's own checks (왕실 옷방), on the vault's framework (RoyalVaultValidation), for the grey box of
    // level design draft v0.2. Two runs, both on a copy of the project in batch mode (Tools/Run-RoyalWardrobe.ps1):
    //   Edit  both prefabs' stored values and the section set's draft entry; the wardrobe built by RoyalWardrobeBuilder in a
    //         scratch scene without waking (every part in its rest pose); what is there (E2), that every solid is unclimbable
    //         (E3), that no mover is nested and none carries two shells (E4), the section checks (SectionValidator, E5),
    //         that the silk slide is one surface with neither a slot nor a step between its parts (E6), that the shut shears
    //         are one way from the balcony to the cutting table (E7), and where the cushions and pendulums stand (E8).
    //   Play  the wardrobe alone in Play Mode, the shared clock frozen at chosen times: every mover is kinematic and stands
    //         where RoyalWardrobeRules says for that time and seed (P1-P8), no error is logged (P9), and pictures are taken.
    // THE STAGE (R969): all three acts have their machines (act 3: the wardrobe terraces with their ladders, roof doors,
    // hat-box piles and racks, and the King's Door), so no finding of the section checks is expected any more. Play also
    // judges three wardrobes itself (P10: nobody climbs in this run) and looks at what their roof doors and piles do.
    // R1027 (the user's revision): the shears are the first beat and the way itself, the silk way is one span, the pearls
    // run straight north under pendulums with bouncing cushions between the strings. So the pins' checks are gone, the pit
    // the open shears leave at both ends is measured on the built arms (P3), the pendulums' bobs are read (P4), and the
    // stand-in body is thrown by the cushions and struck by a pendulum (P11).
    // Every timing and layout number comes from RoyalWardrobeRules or from the built geometry; the tolerances are the
    // checks' own. Not a play test with people and not online.
    [InitializeOnLoad]
    public static class RoyalWardrobeValidation
    {
        const string ActiveKey = "ChessFight.R967.Wardrobe.ValidatePlay";
        const string ExitKey = "ChessFight.R967.Wardrobe.ValidateExit";
        const string CodeKey = "ChessFight.R967.Wardrobe.ValidateCode";
        const string Folder = "Logs/RoyalWardrobeValidation";
        const string Report = "wardrobe.txt";
        public const string SectionPrefab = "Assets/Prefabs/PawnRushSections/Late_3-4_RoyalWardrobe.prefab";
        public const string MapPrefab = "Assets/Prefabs/PawnRushMaps/RoyalWardrobe.prefab";
        const string SetPath = "Assets/Settings/PawnRushSections.asset";

        // Play: the section's entry stands here, the clock is frozen from T0 on, the round started StartLead before it.
        static readonly Vector3 PlayEntry = new Vector3(100f, 30f, 200f);
        const double T0 = 1762000003.25, StartLead = 30;
        const int PlaySeed = 7, Slot = 4;
        const float Settle = 1f, RuntimeLimit = 600f, PoseTolerance = .03f;
        // The builder's own sizes the poses are read against (RoyalWardrobeBuilder's private constants).
        const float TileThick = .3f, StowedDrop = 40f;
        // North of this the machines are not built yet at this stage: nothing is, since act 3 (R969).
        static float StageNorth => (float)R.HallZ1 + 100f;
        // P10, P11 (R969): how long after judging the wardrobes the check looks (roof door and pile have settled by then).
        const float DoorsWait = 1.4f;
        // More of the builder's own sizes: how far a drum pin's middle stands out of the drum, and the pin's height.
        const float DrumPinOut = .25f, DrumPinRise = .12f;

        static readonly List<string> failures = new List<string>(), errors = new List<string>(), expected = new List<string>();
        static readonly Queue<Action> pictures = new Queue<Action>();
        static PawnRushSection section;
        static Transform frame, content;
        static Camera captureCamera;
        static int phase, shot, waitedSteps;
        static double beganAt, phaseAt, playRequestedAt, editorIdleAt, heldAt;
        static float waitFrom;
        static bool stopping, posed;

        static RoyalWardrobeValidation()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += CompleteExit;
        }

        // ------------------------------------------------------------------ the report

        static void Header(string mode, string what)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1027 royal wardrobe, " + mode + " checks (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "): " + what + "\n");
        }

        static void Log(string value)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), value + "\n");
            if (value.Length > 0) Debug.Log("[RoyalWardrobe] " + value);
        }

        static void Check(bool ok, string failure)
        {
            if (ok) return;
            failures.Add(failure);
            Log("FAIL " + failure);
        }

        static void Pass(string what) => Log("PASS " + what);

        static int End(string mode)
        {
            Log("");
            if (expected.Count > 0)
            {
                Log(expected.Count + " finding(s) expected at this stage:");
                foreach (var e in expected) Log("  " + e);
            }
            Log("Royal wardrobe " + mode + " result: " + (failures.Count == 0 ? "PASS" : "FAIL (" + failures.Count + ")"));
            foreach (var f in failures) Log("  " + f);
            try { File.Copy(Path.Combine(Folder, Report), Path.Combine(Folder, "wardrobe_" + mode.ToLowerInvariant() + ".txt"), true); }
            catch (IOException) { }
            return failures.Count;
        }

        static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            // The render pipeline's own message in batch mode, not the game's (the vault's checks leave it out too).
            if (condition.Contains("Host type is not matching")) return;
            errors.Add(condition);
        }

        static Vector3 W(Vector3 local) => frame.TransformPoint(local);
        static Vector3 L(Vector3 world) => frame.InverseTransformPoint(world);
        static float F(double v) => (float)v;
        static string Fmt(Vector3 p) => string.Format(CultureInfo.InvariantCulture, "({0:0.00}, {1:0.00}, {2:0.00})", p.x, p.y, p.z);
        static string Clock(double t) => "clock T0 + " + (t - T0).ToString("0.00", CultureInfo.InvariantCulture) + " s";

        // ------------------------------------------------------------------ Edit

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Wardrobe (Edit)", false, 209)]
        public static void RunEditMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            int bad = RunEdit(false);
            EditorUtility.DisplayDialog("Royal Wardrobe (Edit)", bad == 0 ? "왕실 옷방 Edit 검사 통과 (오류 0)"
                : "왕실 옷방 Edit 검사 실패 " + bad + "개 - " + Folder + "/" + Report + "를 보세요", "확인");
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
            failures.Clear(); errors.Clear(); expected.Clear();
            Header("Edit", "both prefabs' stored values; the wardrobe built by RoyalWardrobeBuilder in a scratch scene at (0, 0, 20000) without " +
                   "waking (every part in its rest pose), E1-E8 and the section checks (SectionValidator).\nNot a play test and not online.");
            E1Prefabs();
            var scratch = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, batch ? NewSceneMode.Single : NewSceneMode.Additive);
            Application.logMessageReceived += OnLog;
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SectionPrefab);
                if (prefab == null) { Check(false, "E1 no section prefab at " + SectionPrefab); return End("Edit"); }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scratch);
                go.transform.position = new Vector3(0f, 0f, 20000f);
                var wardrobe = go.GetComponent<RoyalWardrobeSection>();
                section = go.GetComponent<PawnRushSection>();
                if (wardrobe == null || section == null) { Check(false, "E1 " + SectionPrefab + " lacks RoyalWardrobeSection or PawnRushSection"); return End("Edit"); }
                RoyalWardrobeBuilder.Build(wardrobe);
                frame = section.transform;
                content = frame.Find(RoyalWardrobeSection.ContentName);
                if (content == null) { Check(false, "E1 RoyalWardrobeBuilder.Build left no " + RoyalWardrobeSection.ContentName); return End("Edit"); }
                Physics.SyncTransforms();
                E2Inventory();
                E3NoClimb();
                E4Movers();
                E5Sections();
                E6Slide();
                E7Shears();
                E8Pearls();
                Check(errors.Count == 0, "E0 " + errors.Count + " error(s) logged while building and checking, the first: " + (errors.Count > 0 ? errors[0].Split('\n')[0] : ""));
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                if (!batch) EditorSceneManager.CloseScene(scratch, true);
            }
            return End("Edit");
        }

        // Both prefabs are root-only with the two components, their stored entry and exit are the Rules', and the set lists the
        // section prefab among the late obstacle slot's drafts (never among a slot's prefabs: a round does not draw it yet).
        static void E1Prefabs()
        {
            foreach (string path in new[] { SectionPrefab, MapPrefab })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) { Check(false, "E1 no prefab at " + path); continue; }
                var root = prefab.GetComponent<PawnRushSection>();
                Check(root != null && prefab.GetComponent<RoyalWardrobeSection>() != null, "E1 " + path + " lacks PawnRushSection or RoyalWardrobeSection");
                Check(prefab.transform.childCount == 0, "E1 " + path + " is not root-only (" + prefab.transform.childCount + " children)");
                if (root == null) continue;
                Check((root.ExitLocal.position - RoyalWardrobeSection.Exit).magnitude < 1e-4f, "E1 " + path + " stores exit " + Fmt(root.ExitLocal.position) + ", the Rules say " + Fmt(RoyalWardrobeSection.Exit));
                Check((root.EntryLocal.position - RoyalWardrobeSection.Entry).magnitude < 1e-4f && root.Id == RoyalWardrobeSection.Id,
                      "E1 " + path + " stores entry " + Fmt(root.EntryLocal.position) + " (the Rules say " + Fmt(RoyalWardrobeSection.Entry) + ") and id " + root.Id);
            }
            var set = AssetDatabase.LoadAssetAtPath<PawnRushSectionSet>(SetPath);
            var section = AssetDatabase.LoadAssetAtPath<GameObject>(SectionPrefab);
            if (set == null || section == null) { Check(false, "E1 no section set at " + SetPath); return; }
            int drafted = 0, drawn = 0;
            for (int s = 0; s < set.SlotCount; s++)
            {
                var slot = set[s];
                if (slot == null) continue;
                if (slot.prefabs != null && slot.prefabs.Contains(section)) drawn++;
                if (slot.drafts != null && slot.drafts.Contains(section)) drafted += s == Slot ? 1 : 100;
            }
            Check(drafted == 1 && drawn == 0, "E1 the set lists the wardrobe " + (drafted % 100) + " time(s) in slot " + Slot + "'s drafts, " + (drafted / 100) + " in another slot's, " + drawn + " among the prefabs a round draws");
            if (failures.Count == 0)
                Pass("E1 both prefabs are root-only with the Rules' entry " + Fmt(RoyalWardrobeSection.Entry) + " and exit " + Fmt(RoyalWardrobeSection.Exit) +
                     "; the set drafts the wardrobe in slot " + Slot);
        }

        static int Count<T>(string prefix = null) where T : Component =>
            content.GetComponentsInChildren<T>(true).Count(c => prefix == null || c.name.StartsWith(prefix, StringComparison.Ordinal));

        // What is there.
        static void E2Inventory()
        {
            int before = failures.Count;
            int tiles = R.SpanCount * 2 * R.RunnerTiles, bolts = R.SpanCount * 2, irons = R.IronX.Length, pendulums = 2 * R.PendulumCount;
            Check(Count<WardrobeMover>("RW silk tile ") == tiles, "E2 " + Count<WardrobeMover>("RW silk tile ") + " silk tiles, " + tiles + " wanted");
            Check(Count<WardrobeMover>("RW bolt ") == bolts, "E2 " + Count<WardrobeMover>("RW bolt ") + " bolts, " + bolts + " wanted");
            Check(Count<WardrobeMover>("RW shear blade ") == 2, "E2 " + Count<WardrobeMover>("RW shear blade ") + " shear arms, 2 wanted");
            // An arm of the shears: a blade, a shank and the parts of its finger ring.
            Check(Count<Collider>(N.BladeBody) == 2 && Count<Collider>(N.ShankBody) == 2 && Count<Collider>(N.RingBody) == 2 * R.RingSegments,
                  "E2 the shears' arms have " + Count<Collider>(N.BladeBody) + " blades, " + Count<Collider>(N.ShankBody) + " shanks and " + Count<Collider>(N.RingBody) +
                  " ring parts (2, 2 and " + 2 * R.RingSegments + " wanted)");
            Check(Count<WardrobeMover>("RW iron ") == irons, "E2 " + Count<WardrobeMover>("RW iron ") + " irons, " + irons + " wanted");
            Check(Count<WardrobeMover>("RW pendulum ") == pendulums, "E2 " + Count<WardrobeMover>("RW pendulum ") + " pendulums, " + pendulums + " wanted");
            Check(Count<WardrobeCushion>() == R.CushionCount, "E2 " + Count<WardrobeCushion>() + " cushions, " + R.CushionCount + " wanted");
            // Act 2: two rails of hangers and robes, the travelling brush, the comb, the drum's pins and key, the dancers, the pearls.
            int robes = 2 * R.RobeCount, teeth = R.TeethCount, dancers = R.DancerCount, drumPins = R.Songs[0].Length;
            int pearls = R.ClusterCount * (R.ClusterPearls[0] + R.ClusterPearls[1]);
            Check(Count<WardrobeMover>("RW hanger ") == robes, "E2 " + Count<WardrobeMover>("RW hanger ") + " hangers, " + robes + " wanted");
            Check(Count<WardrobeMover>("RW robe ") == robes, "E2 " + Count<WardrobeMover>("RW robe ") + " robes, " + robes + " wanted");
            Check(Count<Collider>("Climb robe ") == robes, "E2 " + Count<Collider>("Climb robe ") + " robes to climb, " + robes + " wanted");
            Check(Count<WardrobeMover>("RW comb tooth ") == teeth, "E2 " + Count<WardrobeMover>("RW comb tooth ") + " teeth, " + teeth + " wanted");
            Check(Count<WardrobeMover>("RW drum pin ") == drumPins, "E2 " + Count<WardrobeMover>("RW drum pin ") + " drum pins, " + drumPins + " wanted");
            Check(Count<WardrobeMover>("RW dancer ") == dancers, "E2 " + Count<WardrobeMover>("RW dancer ") + " dancers, " + dancers + " wanted");
            Check(Count<WardrobeMover>("RW pearl ") == pearls, "E2 " + Count<WardrobeMover>("RW pearl ") + " pearls, " + pearls + " wanted");
            // Act 3: a rack a gallery, two wardrobes a storey - a ladder, a roof door and a pile each - and their doors.
            int racks = R.Storeys, wardrobes = R.Storeys * 2;
            Check(Count<WardrobeMover>("RW garment rack ") == racks, "E2 " + Count<WardrobeMover>("RW garment rack ") + " racks, " + racks + " wanted");
            Check(Count<Collider>("Climb ladder ") == wardrobes, "E2 " + Count<Collider>("Climb ladder ") + " ladders to climb, " + wardrobes + " wanted");
            Check(Count<Rigidbody>("RW roof door ") == wardrobes && Count<Rigidbody>("RW hat-box pile ") == wardrobes, "E2 " + Count<Rigidbody>("RW roof door ") + " roof doors and " +
                  Count<Rigidbody>("RW hat-box pile ") + " piles, " + wardrobes + " of each wanted");
            var doorPart = content.GetComponentInChildren<WardrobeDoors>(true);
            Check(Count<WardrobeDoors>() == 1 && doorPart != null && doorPart.Storeys == R.Storeys && doorPart.NetBytes == R.Storeys,
                  "E2 " + Count<WardrobeDoors>() + " WardrobeDoors (1 wanted), of " + (doorPart != null ? doorPart.Storeys : 0) + " storeys and " + (doorPart != null ? doorPart.NetBytes : 0) +
                  " bytes (" + R.Storeys + " of each wanted)");
            int movers = tiles + bolts + 2 + irons + robes * 2 + 1 + 1 + drumPins + teeth + dancers + pearls + pendulums + racks;
            Check(Count<WardrobeMover>() == movers, "E2 " + Count<WardrobeMover>() + " movers in all, " + movers + " wanted");
            int shells = bolts + irons + dancers + pendulums + racks;
            Check(Count<YardImpact>() == shells, "E2 " + Count<YardImpact>() + " hit shells, " + shells + " wanted (a bolt, an iron, a dancer, a pendulum, a rack each)");
            Check(Count<WardrobeSteam>() == irons, "E2 " + Count<WardrobeSteam>() + " steam rings, " + irons + " wanted");
            Check(Count<WardrobeBrush>() == 4, "E2 " + Count<WardrobeBrush>() + " brushes and covers, 4 wanted (a brush and a cover a rail)");
            Check(Count<WardrobePluck>() == teeth, "E2 " + Count<WardrobePluck>() + " plucks, " + teeth + " wanted (one a tooth)");
            Check(Count<WardrobeString>() == 2, "E2 " + Count<WardrobeString>() + " pearl strings, 2 wanted");
            int lamps = 2 * bolts + 4 + irons + teeth + wardrobes;
            Check(Count<VaultCue>() == lamps, "E2 " + Count<VaultCue>() + " cue lamps, " + lamps + " wanted (a crank and its repeater a runner, the shears' four, irons, notes, wardrobes)");
            Check(Count<CourseCheckpoint>() == R.CheckpointX.Length, "E2 " + Count<CourseCheckpoint>() + " checkpoints, " + R.CheckpointX.Length + " wanted");
            Check(Count<KillVolume>() == 3 && Count<ProgressPath>() == 1 && Count<WardrobeRound>() == 1, "E2 kill volumes " + Count<KillVolume>() + " (3), progress paths " + Count<ProgressPath>() + " (1), rounds " + Count<WardrobeRound>() + " (1)");
            foreach (string name in new[] { N.Doorway, N.Balcony, N.Boss, N.Table, N.BoardRest, N.Board, N.LowLanding, N.Island, N.WestLanding, N.Sill(false), N.Sill(true), N.Drum,
                                            N.Barrel, N.ClaspLanding, N.Cushion(0), N.Cushion(1), N.Cushion(2), N.ClaspRest, N.ClaspTongue, N.Gallery(0), N.Gallery(1), N.Gallery(2),
                                            N.Gallery(3), N.Gallery(4), N.Gallery(R.Storeys), N.Doors, N.Dais, N.DoorSill, "Start" })
                Check(content.Find(name) != null, "E2 '" + name + "' was not built");
            var path = content.GetComponentInChildren<ProgressPath>(true);
            Check(path != null && path.Count == R.RouteX.Length, "E2 the progress path has " + (path != null ? path.Count : 0) + " points, the Rules " + R.RouteX.Length);
            if (failures.Count == before)
                Pass("E2 2 shear arms (a blade, a shank, a ring of " + R.RingSegments + " parts each), " + tiles + " silk tiles, " + bolts + " bolts, " + irons + " irons; " + robes +
                     " hangers and robes, 4 brushes and covers; " + teeth + " teeth, " + drumPins + " drum pins, " + dancers + " dancers; " + pearls + " pearls on 2 strings, " + pendulums +
                     " pendulums, " + R.CushionCount + " cushions; " + wardrobes + " wardrobes (ladder, roof door, pile) and " + racks + " racks; " + Count<YardImpact>() + " hit shells, " +
                     Count<VaultCue>() + " cue lamps, " + R.CheckpointX.Length + " checkpoints and every named floor are there");
        }

        // Every solid is "RW ..." and unclimbable, but the robes and the wardrobes' ladders: "Climb ..." solids that nothing
        // on them or above them makes unclimbable or hold-only.
        static void E3NoClimb()
        {
            int solids = 0, climbs = 0, bad = 0;
            string first = "";
            foreach (var c in content.GetComponentsInChildren<Collider>(true))
            {
                if (c.isTrigger) continue;
                solids++;
                if (c.name.StartsWith("Climb ", StringComparison.Ordinal))
                {
                    climbs++;
                    if (c.GetComponentInParent<NoClimbSurface>() == null && c.GetComponentInParent<GrabOnlySurface>() == null) continue;
                    bad++;
                    if (first.Length == 0) first = "'" + c.name + "' (meant to be climbed, but marked unclimbable or hold-only)";
                    continue;
                }
                bool named = c.name.StartsWith("RW ", StringComparison.Ordinal), unclimbable = c.GetComponent<NoClimbSurface>() != null;
                if (named && unclimbable) continue;
                bad++;
                if (first.Length == 0) first = "'" + c.name + "' (" + (named ? "no NoClimbSurface" : "not named RW ...") + ")";
            }
            Check(bad == 0, "E3 " + bad + " of " + solids + " solids are neither unclimbable 'RW ...' parts nor 'Climb ...' robes or ladders, the first: " + first);
            if (bad == 0) Pass("E3 " + (solids - climbs) + " solids are named 'RW ...' and carry NoClimbSurface; the " + climbs + " 'Climb ...' robes and ladders can be climbed");
        }

        // No Obstacle is nested in another, each mover has a kinematic-to-be body and at most one hit shell.
        static void E4Movers()
        {
            int before = failures.Count, movers = 0;
            foreach (var mover in content.GetComponentsInChildren<Obstacle>(true))
            {
                movers++;
                var parent = mover.transform.parent != null ? mover.transform.parent.GetComponentInParent<Obstacle>(true) : null;
                Check(parent == null, "E4 '" + mover.name + "' is nested in the mover '" + (parent != null ? parent.name : "") + "'");
                Check(mover.GetComponent<Rigidbody>() != null, "E4 '" + mover.name + "' has no Rigidbody");
                int shells = mover.GetComponentsInChildren<YardImpact>(true).Length;
                Check(shells <= 1, "E4 '" + mover.name + "' carries " + shells + " hit shells");
            }
            if (failures.Count == before) Pass("E4 none of the " + movers + " movers is nested in another, and none carries more than one hit shell");
        }

        // The section checks. What they find north of the lower landing is expected at this stage and only listed.
        static void E5Sections()
        {
            var notes = new List<string>();
            var found = SectionValidator.Run(section, notes);
            foreach (var n in notes) Log("SectionValidator: " + n);
            int real = 0;
            foreach (var e in found)
            {
                if (NorthOfStage(e)) { expected.Add("SectionValidator: " + e); continue; }
                real++;
                Check(false, "E5 SectionValidator: " + e);
            }
            Log("SectionValidator: " + found.Count + " finding(s), " + real + " of them real");
            if (real == 0) Pass("E5 the section checks find nothing wrong (" + found.Count + " findings)");
        }

        // Whether a finding names a place north of what this stage builds: its first "(x, y, z)" in the section frame or in
        // the world (the scratch section stands at z 20000).
        static bool NorthOfStage(string finding)
        {
            int open = finding.IndexOf('(');
            while (open >= 0)
            {
                int close = finding.IndexOf(')', open);
                if (close < 0) break;
                var parts = finding.Substring(open + 1, close - open - 1).Split(',');
                if (parts.Length == 3 && float.TryParse(parts[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float z) &&
                    float.TryParse(parts[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                {
                    float local = z > 10000f ? z - frame.position.z : z;
                    return local > StageNorth;
                }
                open = finding.IndexOf('(', close);
            }
            return false;
        }

        // The silk slide is one surface. Rays straight down along three of its lines, a tenth of a degree apart: every one
        // finds a slide part (no slot between parts), the heights never jump from one ray to the next (no step: the fall
        // alone is under a centimetre there), they stay within SlideNear of the Rules' silk (a part's top is that surface
        // folded once), and the two ends meet the board and the landing.
        const float SlideStep = .03f, SlideNear = .1f, SlideEnd = .02f;

        static void E6Slide()
        {
            int before = failures.Count, parts = 0, rays = 0, misses = 0, steps = 0, far = 0;
            float worstStep = 0f, worstFar = 0f;
            foreach (var c in content.GetComponentsInChildren<Collider>(true))
                if (c.name == N.SlidePart) parts++;
            Check(parts == R.SlideSegments, "E6 " + parts + " slide parts, " + R.SlideSegments + " wanted");
            double half = R.SlideWide / 2 - .15;
            foreach (double radius in new[] { R.SlideRadius - half, R.SlideRadius, R.SlideRadius + half })
            {
                float last = float.NaN;
                for (double a = .05; a < 90; a += .1)
                {
                    float top = SlideHit(a, radius);
                    rays++;
                    if (float.IsNaN(top)) { misses++; last = float.NaN; continue; }
                    float off = Mathf.Abs(top - F(R.SlideTop(a, radius)));
                    worstFar = Mathf.Max(worstFar, off);
                    if (off > SlideNear) far++;
                    if (!float.IsNaN(last))
                    {
                        float step = Mathf.Abs(top - last);
                        worstStep = Mathf.Max(worstStep, step);
                        if (step > SlideStep) steps++;
                    }
                    last = top;
                }
                float head = SlideHit(.05, radius), foot = SlideHit(89.95, radius);
                Check(Mathf.Abs(head - F(R.Ground)) < SlideEnd, "E6 the slide's head stands " + head.ToString("0.000", CultureInfo.InvariantCulture) + " at radius " + radius + ", the board " + R.Ground);
                Check(Mathf.Abs(foot - F(R.LowY)) < SlideEnd, "E6 the slide's foot stands " + foot.ToString("0.000", CultureInfo.InvariantCulture) + " at radius " + radius + ", the landing " + R.LowY);
            }
            Check(misses == 0, "E6 " + misses + " of " + rays + " rays down the slide find no part (a slot)");
            Check(steps == 0, "E6 " + steps + " step(s) over " + SlideStep + " m between rays a tenth of a degree apart, the worst " + worstStep.ToString("0.000", CultureInfo.InvariantCulture) + " m");
            Check(far == 0, "E6 " + far + " ray(s) find the silk over " + SlideNear + " m from the Rules', the worst " + worstFar.ToString("0.000", CultureInfo.InvariantCulture) + " m");
            if (failures.Count == before)
                Pass("E6 the slide's " + parts + " parts are one surface: " + rays + " rays, no slot, the largest step " + worstStep.ToString("0.000", CultureInfo.InvariantCulture) +
                     " m, within " + worstFar.ToString("0.000", CultureInfo.InvariantCulture) + " m of the Rules' silk, both ends level with their floors");
        }

        // The height (section frame) a ray straight down finds the slide at plan angle `degrees`, `radius` from its centre;
        // NaN if it finds no slide part. The bumpers standing on it are looked through.
        static float SlideHit(double degrees, double radius)
        {
            var from = W(new Vector3(F(R.SlideX(degrees, radius)), F(R.Ground) + 3f, F(R.SlideZ(degrees, radius))));
            float found = float.NaN;
            foreach (var hit in Physics.RaycastAll(from, Vector3.down, 14f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.name != N.SlidePart) continue;
                float y = L(hit.point).y;
                if (float.IsNaN(found) || y > found) found = y;
            }
            return found;
        }

        // ------------------------------------------------------------------ E7, E8: the shears, the cushions and pendulums

        // How far apart the rays down the shut shears' way are, how far its floor may stand off the ground tier (the boss
        // stands proud, a shank a hair under), and how much more pit a finger ring built of flat parts may leave than the
        // Rules' oval.
        const float WalkStep = .05f, WalkLevel = .04f, RingFlat = .06f, SeamSkip = .002f;

        // The built arms' ends along the way (section frame z): the rings' southernmost corner and the blades' northernmost.
        static void ArmEnds(out float south, out float north)
        {
            south = float.MaxValue;
            north = float.MinValue;
            foreach (int side in new[] { R.SideWest, R.SideEast })
            {
                var arm = content.Find(N.Blade(side));
                if (arm == null) continue;
                foreach (var filter in arm.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.sharedMesh == null || filter.GetComponent<Collider>() == null) continue;
                    foreach (var corner in filter.sharedMesh.vertices)
                    {
                        float z = L(filter.transform.TransformPoint(corner)).z;
                        south = Mathf.Min(south, z);
                        north = Mathf.Max(north, z);
                    }
                }
            }
        }

        // The shut shears are the way: from the balcony onto a finger ring, up its shank, over the screw's boss and along a
        // blade onto the cutting table. Rays straight down along the Rules' route there miss the floor only at the two
        // ends, by no more than the Rules' gap, and find it level; and the built arms end that gap from both floors.
        // The rays are asked at the scene's origin, and of the section's own colliders one at a time. The scratch section
        // stands 20 km out so that nothing of an open scene answers a ray, and that far out a ray finds the parts of a
        // Rigidbody centimetres from where they are (measured R1027: an arm's parts 7 cm north, its fixed neighbours
        // exactly - PITFALLS #132), which a check of fixed floors never notices and this one does. A ray that misses is
        // asked again SeamSkip to either side along the way: the line where two parts meet is no slot.
        static void E7Shears()
        {
            int before = failures.Count, rays = 0, gaps = 0;
            float longest = 0f, run = 0f, off = 0f, south, north;
            string where = "";
            Vector3 home = frame.position;
            frame.position = Vector3.zero;
            Physics.SyncTransforms();
            try
            {
                var reach = new Bounds(W(new Vector3(F(R.PivotX), F(R.Ground), F(R.PivotZ))), new Vector3(2f * F(R.BalconyHalf) + 4f, 6f, 2f * F(R.TableZ1)));
                var floors = new List<Collider>();
                foreach (var part in content.GetComponentsInChildren<Collider>())
                    if (!part.isTrigger && part.bounds.Intersects(reach)) floors.Add(part);
                for (int i = 0; i < R.RouteLeg.Length; i++)
                {
                    if (R.RouteLeg[i] != R.BeatShears) continue;
                    Vector3 a = new Vector3(F(R.RouteX[i]), F(R.RouteY[i]), F(R.RouteZ[i])), c = new Vector3(F(R.RouteX[i + 1]), F(R.RouteY[i + 1]), F(R.RouteZ[i + 1]));
                    int steps = Mathf.Max(1, Mathf.CeilToInt((c - a).magnitude / WalkStep));
                    float stride = (c - a).magnitude / steps;
                    Vector3 skip = (c - a).normalized * SeamSkip;
                    for (int s = 1; s <= steps; s++)
                    {
                        Vector3 p = Vector3.Lerp(a, c, s / (float)steps);
                        rays++;
                        if (FloorUnder(floors, p, out float top) || FloorUnder(floors, p + skip, out top) || FloorUnder(floors, p - skip, out top))
                        {
                            run = 0f;
                            off = Mathf.Max(off, Mathf.Abs(top - F(R.Ground)));
                            continue;
                        }
                        if (run == 0f)
                        {
                            gaps++;
                            where += (where.Length > 0 ? ", " : "") + "(" + D(p.x) + ", " + D(p.z) + ")";
                        }
                        run += stride;
                        longest = Mathf.Max(longest, run);
                    }
                }
                ArmEnds(out south, out north);
            }
            finally
            {
                frame.position = home;
                Physics.SyncTransforms();
            }
            Check(rays > 0 && gaps == 2 && longest <= F(R.ShearGap) + 2f * WalkStep, "E7 " + rays + " rays down the shut shears' way miss the floor in " + gaps + " place(s), " +
                  D(longest) + " m at most, from " + where + " (2 places wanted, the two ends, of the Rules' " + R.ShearGap + " m)");
            Check(off <= WalkLevel, "E7 the shut shears' way stands up to " + D(off) + " m off the ground tier (" + WalkLevel + " at most)");
            float handle = south - F(R.BalconyZ1), tip = F(R.TableZ0) - north;
            Check(Mathf.Abs(handle - F(R.ShearGap)) < .01f && Mathf.Abs(tip - F(R.ShearGap)) < .01f, "E7 the shut shears' rings end " + D(handle) + " m from the balcony and its blades " +
                  D(tip) + " m from the table, " + R.ShearGap + " wanted at both");
            if (failures.Count == before)
                Pass("E7 the shut shears are one way: " + rays + " rays down the Rules' route from the balcony over a ring, its shank, the boss and a blade to the table (asked at the " +
                     "scene's origin) miss the floor only at the two ends (from " + where + ", " + D(longest) + " m at most), the floor stands within " + D(off) +
                     " m of the ground tier, and the arms end " + D(handle) + " m from the balcony and " + D(tip) + " m from the table");
        }

        // What a ray straight down at a section point finds of `floors`: the highest of their tops, in the section frame.
        static bool FloorUnder(List<Collider> floors, Vector3 p, out float top)
        {
            var ray = new Ray(W(p + Vector3.up * 2f), frame.TransformDirection(Vector3.down));
            top = float.MinValue;
            foreach (var floor in floors)
                if (floor.Raycast(ray, out var hit, 4f)) top = Mathf.Max(top, L(hit.point).y);
            return top > float.MinValue;
        }

        // The pearls' new parts where the Rules say. A cushion: its pad's top and size, and the stop it throws on to - the
        // next pad's middle, or past the last one a floor of the clasp rest's height. A pendulum: its pivot, and its bob
        // hanging straight under it with its rim PendulumClear over the pearls' tops there.
        static void E8Pearls()
        {
            int before = failures.Count;
            float half = F(R.CushionSide / 2);
            for (int i = 0; i < R.CushionCount; i++)
            {
                var root = content.Find(N.Cushion(i));
                var cushion = root != null ? root.GetComponent<WardrobeCushion>() : null;
                if (cushion == null) { Check(false, "E8 no " + N.Cushion(i) + " with a WardrobeCushion"); continue; }
                var top = new Vector3(F(R.CushionX(i)), F(R.CushionTop(i)), F(R.CushionZ(i)));
                Check((L(root.position) - top).magnitude < .01f && cushion.Index == i, "E8 " + root.name + " (index " + cushion.Index + ") stands at " + Fmt(L(root.position)) +
                      ", the Rules say " + Fmt(top));
                // The pad: floor at its middle and just inside its four corners, none a step outside them.
                int on = Mathf.Abs(Down(top + Vector3.up * 2f) - top.y) < .01f ? 1 : 0, outside = 0;
                foreach (int sx in new[] { -1, 1 })
                    foreach (int sz in new[] { -1, 1 })
                    {
                        if (Mathf.Abs(Down(L(root.TransformPoint(new Vector3(sx * (half - .05f), 2f, sz * (half - .05f))))) - top.y) < .01f) on++;
                        if (!(Mathf.Abs(Down(L(root.TransformPoint(new Vector3(sx * (half + .1f), 2f, sz * (half + .1f))))) - top.y) < 1f)) outside++;
                    }
                Check(on == 5 && outside == 4, "E8 " + root.name + "'s pad is not " + R.CushionSide + " m square with its top at " + top.y + ": " + on + " of 5 rays on it find it, " +
                      outside + " of 4 a step outside it find nothing");
                var next = L(cushion.Next);
                double far = R.CushionNextAlong(i);
                var want = i + 1 < R.CushionCount ? new Vector3(F(R.CushionX(i + 1)), F(R.CushionTop(i + 1)), F(R.CushionZ(i + 1)))
                                                  : new Vector3(F(R.NeckPointX(far, 0)), F(R.ClaspRestTop), F(R.NeckPointZ(far, 0)));
                float floor = Down(next + Vector3.up * 2f);
                Check((next - want).magnitude < .01f && Mathf.Abs(floor - next.y) < .01f, "E8 " + root.name + " throws on to " + Fmt(next) + " (the Rules say " + Fmt(want) +
                      "), where the floor stands at " + D(floor));
            }
            for (int neck = 0; neck < 2; neck++)
                for (int i = 0; i < R.PendulumCount; i++)
                {
                    var root = content.Find(N.Pendulum(neck, i));
                    var bob = root != null ? root.Find(N.BobBody) : null;
                    if (bob == null) { Check(false, "E8 no " + N.Pendulum(neck, i) + " with its " + N.BobBody); continue; }
                    var pivot = new Vector3(F(R.PendulumPivotX(neck, i)), F(R.PendulumPivotY(neck, i)), F(R.PendulumPivotZ(neck, i)));
                    Check((L(root.position) - pivot).magnitude < .01f, "E8 " + root.name + " hangs from " + Fmt(L(root.position)) + ", the Rules say " + Fmt(pivot));
                    Vector3 hangs = L(bob.position), size = bob.GetComponent<Collider>() != null ? bob.GetComponent<Collider>().bounds.size : Vector3.zero;
                    float over = hangs.y - F(R.PendulumDisc / 2) - F(R.PearlTop(R.PendulumAlong(neck, i)));
                    Check(Mathf.Abs(over - F(R.PendulumClear)) < .01f && Mathf.Abs(hangs.x - pivot.x) < .01f && Mathf.Abs(hangs.z - pivot.z) < .01f,
                          "E8 " + root.name + "'s bob hangs at " + Fmt(hangs) + ", its rim " + D(over) + " m over the pearls' tops (" + R.PendulumClear + " wanted, straight under the pivot)");
                    Check(Mathf.Abs(size.x - F(R.PendulumDisc)) < .1f && Mathf.Abs(size.y - F(R.PendulumDisc)) < .1f && Mathf.Abs(size.z - F(R.PendulumThick)) < .02f,
                          "E8 " + root.name + "'s bob is " + Fmt(size) + " (" + R.PendulumDisc + " across and " + R.PendulumThick + " thick wanted)");
                }
            if (failures.Count == before)
                Pass("E8 the " + R.CushionCount + " cushions' pads stand where the Rules say (tops " + R.CushionTop(0) + ", " + R.CushionTop(1) + ", " + R.CushionTop(2) +
                     "), each throws on to the next pad's middle and the last onto the clasp rest; the " + 2 * R.PendulumCount + " pendulums hang from the Rules' pivots, their bobs' rims " +
                     R.PendulumClear + " m over the pearls");
        }

        // ------------------------------------------------------------------ Play

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Wardrobe (Play)", false, 210)]
        public static void RunPlayMenu() => RunPlayBatch();

        public static void RunPlayBatch()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Header("Play", "the wardrobe alone in Play Mode at " + Fmt(PlayEntry) + ", seed " + PlaySeed + ", the clock frozen at chosen times: P1-P8 the movers' poses against " +
                   "RoyalWardrobeRules (P3 with the pit the shears leave at both ends, measured on the built arms), P10 three wardrobes judged by hand, P11 every hit and the " +
                   "cushions' throws tried on a stand-in body, P9 no error logged, and pictures.\nNot a play test with people and not online.");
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

        static bool NoCapture => Array.IndexOf(Environment.GetCommandLineArgs(), "-wardrobeNoCapture") >= 0;

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                failures.Clear(); errors.Clear(); expected.Clear(); pictures.Clear();
                phase = 0; shot = 0; stopping = false; posed = false; section = null; frame = null; content = null;
                beganAt = phaseAt = EditorApplication.timeSinceStartup;
                Application.logMessageReceived += OnLog;
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
                RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
                RenderSettings.ambientMode = AmbientMode.Skybox;
                RenderSettings.ambientIntensity = 1.15f;
                DynamicGI.UpdateEnvironment();
                var sun = new GameObject("Validation sun").AddComponent<Light>();
                sun.type = LightType.Directional; sun.intensity = 1.2f; sun.color = Color.white; sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(55f, -25f, 0f);
                RenderSettings.sun = sun;
                captureCamera = new GameObject("Validation camera").AddComponent<Camera>();
                captureCamera.clearFlags = CameraClearFlags.Skybox;
                captureCamera.nearClipPlane = .1f; captureCamera.farClipPlane = 600f;
                captureCamera.enabled = true;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) CompleteExit();
        }

        // The frozen times: what each shows, and which pictures are taken at it.
        struct Shot
        {
            public double At;
            public string What;
            public Action Pictures;
        }

        static Shot[] shots;

        static void Tick()
        {
            if (!EditorApplication.isPlaying || stopping) return;
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;
            try
            {
                if (EditorApplication.timeSinceStartup - beganAt > RuntimeLimit)
                    throw new InvalidOperationException("the wardrobe check exceeded " + RuntimeLimit + " seconds");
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
                        Kinematic();
                        Plan();
                        phase = 2; shot = -1;
                        return;
                    case 2:
                        if (shot >= 0 && !posed)
                        {
                            if (!Held()) return;
                            Poses(shots[shot].At, shots[shot].What);
                            shots[shot].Pictures?.Invoke();
                            // Its pictures are taken over the next frames (the queue, above), the clock still held at this
                            // shot's time: only then does the clock go on to the next one.
                            posed = true;
                            return;
                        }
                        shot++;
                        posed = false;
                        if (shot >= shots.Length) { phase = 3; return; }
                        Hold(shots[shot].At);
                        return;
                    case 3:
                        Doors();
                        phase = 4; phaseAt = now;
                        return;
                    case 4:
                        if (now - phaseAt < DoorsWait) return;
                        DoorsJudged();
                        phase = 5;
                        return;
                    case 5:
                        PlanTrials();
                        trialIndex = 0; trialStage = 0; trialsPassed = 0;
                        YardKit.HitGiven += OnTrialHit;
                        phase = 6;
                        return;
                    case 6:
                        if (!RunTrials()) return;
                        YardKit.HitGiven -= OnTrialHit;
                        if (trialsPassed == trials.Count) Pass("P11 all " + trials.Count + " hits and throws found the stand-in body as the Rules say (the list above)");
                        phase = 7;
                        return;
                    case 7:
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

        static void Place()
        {
            new GameObject("Physics profile (wardrobe check)").AddComponent<PhysicsProfile>();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SectionPrefab);
            if (prefab == null) throw new InvalidOperationException("no section prefab at " + SectionPrefab);
            ObstacleClock.Use(() => T0);
            var holder = new GameObject("Royal wardrobe check");
            holder.SetActive(false);
            var go = Object.Instantiate(prefab, holder.transform);
            go.name = prefab.name;
            section = go.GetComponent<PawnRushSection>();
            section.PlaceEntryOn(new Pose(PlayEntry, Quaternion.identity));
            section.Configure(Slot, PlaySeed, 6, T0 - StartLead);
            holder.SetActive(true);
            frame = section.transform;
            content = frame.Find(RoyalWardrobeSection.ContentName);
            if (content == null) throw new InvalidOperationException("the wardrobe did not build its " + RoyalWardrobeSection.ContentName);
            // For the pictures only: the roof is taken off, and the tall walls cast no shadow over the hall.
            foreach (var renderer in content.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.name == "RW roof") renderer.enabled = false;
                else if (renderer.name.StartsWith("RW tower", StringComparison.Ordinal) || renderer.name.StartsWith("RW wall", StringComparison.Ordinal) ||
                         renderer.name.Contains("lintel"))
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            Log("Placed at " + Fmt(PlayEntry) + ", slot " + Slot + ", seed " + PlaySeed + ", the round's start " + StartLead + " s before T0");
        }

        // P1: every mover's body is kinematic, and the round's seed has reached the wardrobe.
        static void Kinematic()
        {
            int movers = 0, loose = 0;
            foreach (var mover in content.GetComponentsInChildren<Obstacle>(true))
            {
                movers++;
                if (!mover.GetComponent<Rigidbody>().isKinematic) loose++;
            }
            Check(loose == 0, "P1 " + loose + " of " + movers + " movers are not kinematic");
            var round = content.GetComponent<WardrobeRound>();
            Check(round != null && round.Seed == PlaySeed, "P1 the wardrobe's seed is " + (round != null ? round.Seed : -1) + ", the round's " + PlaySeed);
            if (loose == 0 && round != null && round.Seed == PlaySeed) Pass("P1 all " + movers + " movers are kinematic; the round's seed " + PlaySeed + " reached the wardrobe");
        }

        static void Plan()
        {
            // The shears lie shut at the round's first look (T0 + 0.2) and are held open a little later. The bolts: the west
            // runner about half way out. The pendulums: the first pair at the outer end of its swing (the cushions' way
            // open), then over the middle line (shut).
            double open = Or(Next(T0 + .3, .05, R.ShearCycle, t => R.ShearAngle(t) >= R.ShearOpen && R.ShearAngle(t + .4) >= R.ShearOpen), T0 + 3.8);
            double bolts = Or(Next(open + .1, .05, 2 * R.RunnerCycle, t => Math.Abs(R.RunnerLaid(0, R.SideWest, t, PlaySeed) - .5) < .1), T0 + 5.1);
            double pluck = PluckTime(bolts + .5);
            double apart = Or(Next(pluck + .1, .02, 2 * R.PendulumPeriod[0], t => R.PendulumAngle(0, t) < -.95 * R.PendulumAmplitude), pluck + 2);
            double over = Or(Next(apart, .02, 2 * R.PendulumPeriod[0], t => R.PendulumAngle(0, t) > .98 * R.PendulumAmplitude), apart + 2);
            float ex = F(R.EntryX), px = F(R.PivotX), pz = F(R.PivotZ), nx = F(R.NeckFromX);
            shots = new[]
            {
                new Shot { At = T0 + .2, What = "the round's first look, the shears shut", Pictures = () =>
                {
                    Top("01_top_whole_hall");
                    Picture("02_south_half_from_the_west", new Vector3(-6f, 38f, 2f), new Vector3(24f, 0f, 52f), 58f);
                    Picture("03_doorway_at_pawn_height", new Vector3(ex, 1.6f, 1.5f), new Vector3(px, 1f, pz), 62f);
                    Picture("04_shears_shut_from_the_balcony", new Vector3(px - 5.5f, 6.5f, 6.5f), new Vector3(px + .5f, 0f, pz + 2f), 62f);
                    Picture("05_shears_shut_from_above", new Vector3(px, 34f, pz - 8f), new Vector3(px, 0f, pz + 1f), 50f);
                } },
                new Shot { At = open, What = "the shears held open", Pictures = () =>
                {
                    Picture("06_shears_open_from_the_balcony", new Vector3(px - 5.5f, 6.5f, 6.5f), new Vector3(px + .5f, 0f, pz + 2f), 62f);
                    Picture("07_shears_open_from_above", new Vector3(px, 34f, pz - 8f), new Vector3(px, 0f, pz + 1f), 50f);
                    Picture("08_shears_open_at_pawn_height", new Vector3(px, 1.6f, F(R.BalconyZ1) - 1.5f), new Vector3(px, .5f, pz), 70f);
                } },
                new Shot { At = bolts, What = "the bolts on the move", Pictures = () =>
                {
                    Picture("09_silk_way_from_the_table", new Vector3(px - 6f, 7.5f, F(R.TableZ0) + 3.5f), new Vector3(px + .5f, 0f, 60f), 62f);
                    Picture("10_silk_way_from_above", new Vector3(px + 10f, 24f, F(R.TableZ1)), new Vector3(px, 0f, 57f), 58f);
                    Picture("11_ironing_board", new Vector3(33.5f, 6.5f, 66f), new Vector3(22f, .8f, 80f), 62f);
                    Picture("12_board_at_pawn_height", new Vector3(px, 1.6f, F(R.BoardZ0) + .6f), new Vector3(px, 1f, 84f), 62f);
                } },
                new Shot { At = bolts + 1.3, What = "the slide and the robe well", Pictures = () =>
                {
                    Picture("13_slide_from_the_well", new Vector3(-2f, 3f, 81f), new Vector3(17f, -3.5f, 93f), 60f);
                    Picture("14_slide_from_above", new Vector3(30f, 14f, 101f), new Vector3(15f, -3f, 90f), 58f);
                    Picture("15_robe_well_from_the_lower_landing", new Vector3(12f, -4.6f, 98.5f), new Vector3(-6f, -3.2f, 95.5f), 66f);
                    Picture("16_robe_rails_from_above", new Vector3(-7f, 24f, 75f), new Vector3(-7f, -3f, 97f), 58f);
                    Picture("17_hand_over_from_the_island", new Vector3(-4.6f, -2.9f, 92.4f), new Vector3(-12f, -1.2f, 95.5f), 70f);
                } },
                new Shot { At = pluck, What = "a tooth of the comb plucked", Pictures = () =>
                {
                    Picture("18_music_box_from_the_south_gate", new Vector3(-22.5f, 1.3f, 101.6f), new Vector3(-25.5f, .4f, 113f), 70f);
                    Picture("19_music_box_from_above", new Vector3(-22.5f, 30f, 95f), new Vector3(-22.5f, 0f, 115f), 55f);
                    Picture("20_comb_and_dancer_close", new Vector3(-33.5f, 5.5f, 108f), new Vector3(-25f, 0f, 116f), 60f);
                } },
                new Shot { At = apart, What = "the pearls, the first pendulums swung apart", Pictures = () =>
                {
                    Picture("21_pearls_from_the_clasp_landing", new Vector3(nx, 2f, F(R.ClaspZ1) - 3.5f), new Vector3(nx, 1.5f, 145f), 70f);
                    Picture("22_pearls_from_above", new Vector3(nx, 30f, 128f), new Vector3(nx, 0f, 141f), 55f);
                    Picture("23_pendulums_from_the_side", new Vector3(4f, 9f, 133f), new Vector3(nx, 3f, 142f), 60f);
                    Picture("24_cushions_close", new Vector3(nx + 3f, 3.2f, F(R.ClaspZ1) + .5f), new Vector3(nx, .6f, 141f), 62f);
                    Picture("25_north_half", new Vector3(33f, 44f, 100f), new Vector3(-8f, 4f, 148f), 58f);
                } },
                new Shot { At = over, What = "the first pendulums over the cushions' way", Pictures = () =>
                {
                    Picture("26_pendulums_over_the_cushions", new Vector3(nx, 2f, F(R.ClaspZ1) - 3.5f), new Vector3(nx, 1.5f, 145f), 70f);
                    Picture("27_pendulums_over_the_cushions_from_above", new Vector3(nx, 30f, 128f), new Vector3(nx, 0f, 141f), 55f);
                } },
            };
        }

        // `value`, or `fallback` when the Rules never bring the moment asked for.
        static double Or(double value, double fallback) => double.IsNaN(value) ? fallback : value;

        // A clock time after `from` at which some tooth of the comb stands nearly full up (the song is the seed's).
        static double PluckTime(double from)
        {
            int song = R.Song(PlaySeed);
            for (double t = from; t < from + R.DrumTurn; t += .01)
                for (int k = 2; k < R.TeethCount - 2; k++)
                    if (R.ToothLift(song, k, t) > .9) return t;
            return from;
        }

        // Freezes the clock at `at`; Held says when every mover has stood there three physics steps and two frames.
        static void Hold(double at)
        {
            heldAt = at;
            ObstacleClock.Use(() => heldAt);
            waitFrom = Time.fixedTime;
            waitedSteps = 0;
        }

        static bool Held()
        {
            waitedSteps++;
            return Time.fixedTime - waitFrom >= 3f * Time.fixedDeltaTime && waitedSteps >= 3;
        }

        // P2-P5: at a frozen time every mover stands where the Rules say.
        static void Poses(double t, string what)
        {
            int before = failures.Count, read = 0;
            Physics.SyncTransforms();
            for (int s = 0; s < R.SpanCount; s++)
                foreach (int side in new[] { R.SideWest, R.SideEast })
                {
                    float length = F(R.SpanLength(s)), tile = length / R.RunnerTiles;
                    Vector3 from = new Vector3(F(R.LaneFromX(s, side)), F(R.Ground), F(R.LaneFromZ(s, side))), way = new Vector3(F(R.SpanUx(s)), 0f, F(R.SpanUz(s)));
                    for (int j = 0; j < R.RunnerTiles; j++)
                    {
                        var root = content.Find(N.Tile(s, side, j));
                        if (root == null) { Check(false, "P2 no " + N.Tile(s, side, j)); continue; }
                        bool laid = R.RunnerTileLaid(s, side, j, t, PlaySeed);
                        Vector3 want = from + way * ((j + .5f) * tile) + Vector3.down * (TileThick * .5f + (laid ? 0f : StowedDrop));
                        Near("P2 " + root.name + (laid ? " (laid)" : " (stowed)"), L(root.position), want, t);
                        read++;
                    }
                    var bolt = content.Find(N.Bolt(s, side));
                    if (bolt == null) { Check(false, "P2 no " + N.Bolt(s, side)); continue; }
                    float radius = F((R.RollBare + (R.RollDiameter - R.RollBare) * (1 - R.RunnerLaid(s, side, t, PlaySeed))) / 2);
                    Near("P2 " + bolt.name, L(bolt.position), from + way * F(R.RunnerRollAt(s, side, t, PlaySeed)) + Vector3.up * radius, t);
                    Check(Mathf.Abs(bolt.localScale.y - radius * 2f / F(R.RollDiameter)) < .01f, "P2 " + bolt.name + " is scaled " + bolt.localScale.y.ToString("0.000", CultureInfo.InvariantCulture) +
                          ", its radius " + radius + " wants " + (radius * 2f / F(R.RollDiameter)).ToString("0.000", CultureInfo.InvariantCulture) + " (" + Clock(t) + ")");
                    read++;
                }
            // P3: the shears' two arms about the screw, and the pit they leave at both ends, measured on the built arms: from
            // the balcony's edge to the rings' southernmost corner, and from the blades' northernmost corner to the table.
            double angle = R.ShearAngle(t);
            foreach (int side in new[] { R.SideWest, R.SideEast })
            {
                var blade = content.Find(N.Blade(side));
                if (blade == null) { Check(false, "P3 no " + N.Blade(side)); continue; }
                float yaw = Mathf.DeltaAngle(0f, (Quaternion.Inverse(frame.rotation) * blade.rotation).eulerAngles.y), want = side * F(angle);
                Check(Mathf.Abs(Mathf.DeltaAngle(yaw, want)) < .05f, "P3 " + blade.name + " stands open " + yaw.ToString("0.00", CultureInfo.InvariantCulture) + " degrees, the Rules say " +
                      want.ToString("0.00", CultureInfo.InvariantCulture) + " (" + Clock(t) + ")");
                Near("P3 " + blade.name + "'s screw", L(blade.position), new Vector3(F(R.PivotX), F(R.Ground), F(R.PivotZ)), t);
                read++;
            }
            ArmEnds(out float south, out float north);
            float handleGap = south - F(R.BalconyZ1), tipGap = F(R.TableZ0) - north, handleWant = F(R.ShearHandleGap(angle)), tipWant = F(R.ShearTipGap(angle));
            Check(Mathf.Abs(tipGap - tipWant) < .02f, "P3 the blades end " + D(tipGap) + " m from the table, the Rules say " + D(tipWant) + " (" + Clock(t) + ")");
            Check(handleGap > handleWant - .02f && handleGap < handleWant + RingFlat, "P3 the rings end " + D(handleGap) + " m from the balcony, the Rules say " + D(handleWant) + " (" + Clock(t) + ")");
            if (angle >= R.ShearOpen - 1e-6)
            {
                float leap = F(R.LongestLeap);
                Check(handleGap > leap && tipGap > leap, "P3 held open, the shears leave " + D(handleGap) + " m of pit at the balcony and " + D(tipGap) + " m at the table: the longest leap is " + D(leap));
                if (handleGap > leap && tipGap > leap)
                    Pass("P3 held open " + R.ShearOpen + " degrees, the built shears leave " + D(handleGap) + " m of pit at the balcony and " + D(tipGap) + " m at the table, both over the longest leap (" +
                         D(leap) + " m): nobody gets on, nobody gets across");
            }
            else if (angle <= 0)
            {
                Check(handleGap < .2f && tipGap < .2f, "P3 shut, the shears leave " + D(handleGap) + " m at the balcony and " + D(tipGap) + " m at the table (" + R.ShearGap + " wanted)");
                if (handleGap < .2f && tipGap < .2f) Pass("P3 shut, the built shears lie " + D(handleGap) + " m from the balcony and " + D(tipGap) + " m from the table: a step on, a step off");
            }
            // P4: the pendulums - each root at its pivot, turned so that its bob hangs where the Rules say.
            float inward = 0f;
            for (int neck = 0; neck < 2; neck++)
                for (int i = 0; i < R.PendulumCount; i++)
                {
                    var root = content.Find(N.Pendulum(neck, i));
                    var bob = root != null ? root.Find(N.BobBody) : null;
                    if (bob == null) { Check(false, "P4 no " + N.Pendulum(neck, i) + " with its " + N.BobBody); continue; }
                    double along = R.PendulumAlong(neck, i), aside = R.PendulumBobAside(neck, i, t);
                    Near("P4 " + root.name + "'s pivot", L(root.position), new Vector3(F(R.PendulumPivotX(neck, i)), F(R.PendulumPivotY(neck, i)), F(R.PendulumPivotZ(neck, i))), t);
                    Near("P4 " + root.name + "'s bob", L(bob.position), new Vector3(F(R.NeckPointX(along, aside)), F(R.PendulumBobY(neck, i, t)), F(R.NeckPointZ(along, aside))), t);
                    if (neck == 0 && i == 0) inward = F(aside - R.PendulumPivotAside(neck, i));
                    read++;
                }
            for (int i = 0; i < R.IronX.Length; i++)
            {
                var iron = content.Find(N.Iron(i));
                if (iron == null) { Check(false, "P5 no " + N.Iron(i)); continue; }
                Near("P5 " + iron.name, L(iron.position), new Vector3(F(R.IronXAt(i, t)), F(R.Ground), F(R.IronZAt(i, t))), t);
                var steam = iron.GetComponentInChildren<WardrobeSteam>(true);
                Check(steam != null && steam.Steaming == R.IronSteaming(i, t), "P5 " + iron.name + "'s steam does not follow the Rules (" + Clock(t) + ")");
                read++;
            }
            int away = 0, lifted = 0, strung = 0;
            // P6: the hangers and their robes on the two rails (a robe whose hanger is empty this round is put away), and
            // the brushes' heads.
            for (int rail = 1; rail <= 2; rail++)
            {
                var middle = new Vector3(F(R.RailX(rail)), 0f, F(R.RailZ));
                for (int k = 0; k < R.RobeCount; k++)
                {
                    Transform hanger = content.Find(N.Hanger(rail, k)), robe = content.Find(N.Robe(rail, k));
                    if (hanger == null || robe == null) { Check(false, "P6 no " + N.Hanger(rail, k) + " or no " + N.Robe(rail, k)); continue; }
                    double a = R.RobeAngle(rail, k, t), rad = a * Math.PI / 180.0;
                    var hung = middle + new Vector3(F(R.RailRadius * Math.Cos(rad)), F(R.Hem(rail, a)), F(R.RailRadius * Math.Sin(rad)));
                    bool empty = R.RobeEmpty(rail, k, PlaySeed);
                    if (empty) away++;
                    Near("P6 " + hanger.name, L(hanger.position), hung, t);
                    Near("P6 " + robe.name + (empty ? " (put away)" : ""), L(robe.position), empty ? middle + Vector3.down * StowedDrop : hung, t);
                    var outward = Quaternion.Inverse(frame.rotation) * robe.forward;
                    Check(Vector3.Angle(outward, new Vector3(F(Math.Cos(rad)), 0f, F(Math.Sin(rad)))) < .5f, "P6 " + robe.name + " does not hang flat along its rail (" + Clock(t) + ")");
                    read += 2;
                }
                var brush = content.Find(N.Brush(rail));
                if (brush == null) { Check(false, "P6 no " + N.Brush(rail)); continue; }
                double at = R.BrushAngle(rail);
                Near("P6 " + brush.name, L(brush.position), new Vector3(F(R.RailPointX(rail, at)), F(R.Hem(rail, at) + R.BrushBottom(rail, t)), F(R.RailPointZ(at))), t);
                read++;
            }
            // P7: the comb's teeth (the tip's height over the way), the drum's pins and the dancers.
            int song = R.Song(PlaySeed);
            float reach = F(R.ToothRoot - R.ToothTip);
            var box = new Vector3(F(R.MusicX), F(R.Ground), F(R.MusicZ));
            for (int k = 0; k < R.TeethCount; k++)
            {
                var tooth = content.Find(N.Tooth(k));
                if (tooth == null) { Check(false, "P7 no " + N.Tooth(k)); continue; }
                double lift = R.ToothLift(song, k, t);
                if (lift > .05) lifted++;
                float tip = L(tooth.TransformPoint(new Vector3(0f, 0f, reach))).y, want = F(R.Ground + R.PluckRise * lift);
                Check(Mathf.Abs(tip - want) < .01f, "P7 " + tooth.name + "'s tip stands " + tip.ToString("0.000", CultureInfo.InvariantCulture) + ", the Rules say " +
                      want.ToString("0.000", CultureInfo.InvariantCulture) + " (" + Clock(t) + ")");
                read++;
            }
            for (int p = 0; p < R.Songs[0].Length; p++)
            {
                var pin = content.Find(N.DrumPin(p));
                if (pin == null) { Check(false, "P7 no " + N.DrumPin(p)); continue; }
                double rad = R.DrumPinAngle(song, p, t) * Math.PI / 180.0;
                float r = F(R.DrumRadius) + DrumPinOut;
                Near("P7 " + pin.name, L(pin.position), box + new Vector3(r * F(Math.Cos(rad)), DrumPinRise, r * F(Math.Sin(rad))), t);
                read++;
            }
            for (int d = 0; d < R.DancerCount; d++)
            {
                var dancer = content.Find(N.Dancer(d));
                if (dancer == null) { Check(false, "P7 no " + N.Dancer(d)); continue; }
                double rad = R.DancerAngle(d, t) * Math.PI / 180.0;
                var out3 = new Vector3(F(Math.Cos(rad)), 0f, F(Math.Sin(rad)));
                Near("P7 " + dancer.name, L(dancer.position), box + out3 * F(R.DancerRadius), t);
                Check(Vector3.Angle(Quaternion.Inverse(frame.rotation) * dancer.forward, -out3) < .5f, "P7 " + dancer.name + " does not face the drum (" + Clock(t) + ")");
                read++;
            }
            // P8: the pearls - on their strings where the Rules say, or put away.
            for (int neck = 0; neck < 2; neck++)
                for (int c = 0; c < R.ClusterCount; c++)
                    for (int p = 0; p < R.ClusterPearls[neck]; p++)
                    {
                        var pearl = content.Find(N.Pearl(neck, c, p));
                        if (pearl == null) { Check(false, "P8 no " + N.Pearl(neck, c, p)); continue; }
                        double along = R.PearlAlong(neck, c, p, t);
                        bool on = R.PearlOn(neck, along);
                        if (on) strung++;
                        var want = on ? new Vector3(F(R.PearlX(neck, along, t)), F(R.PearlTop(along)), F(R.PearlZ(neck, along, t))) : new Vector3(F(R.NeckFromX), -StowedDrop, F(R.NeckFromZ));
                        Near("P8 " + pearl.name + (on ? "" : " (put away)"), L(pearl.position), want, t);
                        read++;
                    }
            // The racks on their galleries' front strips.
            for (int g = 0; g < R.Storeys; g++)
            {
                var rack = content.Find(N.Rack(g));
                if (rack == null) { Check(false, "P8 no " + N.Rack(g)); continue; }
                Near("P8 " + rack.name, L(rack.position), new Vector3(F(R.RackX(g, t)), F(R.GalleryY(g)), F(R.GalleryZ0(g) + R.RackStrip / 2)), t);
                read++;
            }
            if (failures.Count == before)
                Pass("P2-P8 " + read + " movers stand where the Rules say at " + Clock(t) + " (" + what + "): shears open " + angle.ToString("0.0", CultureInfo.InvariantCulture) +
                     " degrees (" + D(handleGap) + " m of pit at the balcony, " + D(tipGap) + " m at the table), irons at z " + R.IronZAt(0, t).ToString("0.0", CultureInfo.InvariantCulture) + " and " +
                     R.IronZAt(1, t).ToString("0.0", CultureInfo.InvariantCulture) + "; " + away + " robes put away, the travelling brush " +
                     R.Brush2Bottom(t).ToString("0.00", CultureInfo.InvariantCulture) + " m up; " + lifted + " teeth lifted; " + strung + " pearls on their strings, the first pendulums " +
                     D(inward) + " m toward the middle line");
        }

        // ------------------------------------------------------------------ P10, the wardrobes

        static WardrobeDoors doors;
        static int trueSide, otherTrue;
        static Quaternion trueLid, falseLid;
        static Vector3 truePile, falsePile;

        // Nobody climbs in this run, so the check judges three wardrobes itself: the lowest storey's two, and the next
        // storey's true one. Before that: which is true is the Rules' (the round's seed), and nothing has been judged.
        static void Doors()
        {
            doors = content.GetComponentInChildren<WardrobeDoors>(true);
            if (doors == null) { Check(false, "P10 no WardrobeDoors"); return; }
            int before = failures.Count;
            for (int k = 0; k < R.Storeys; k++)
            {
                bool west = R.TrueWest(k, PlaySeed);
                Check(doors.True(k, R.SideWest) == west && doors.True(k, R.SideEast) == !west, "P10 storey " + (k + 1) + "'s true wardrobe is not the Rules' (seed " + PlaySeed + ")");
                Check(!doors.Judged(k, R.SideWest) && !doors.Judged(k, R.SideEast), "P10 storey " + (k + 1) + " has a wardrobe judged before anyone climbed");
            }
            trueSide = R.TrueWest(0, PlaySeed) ? R.SideWest : R.SideEast;
            otherTrue = R.TrueWest(1, PlaySeed) ? R.SideWest : R.SideEast;
            trueLid = content.Find(N.Lid(0, trueSide)).rotation;
            falseLid = content.Find(N.Lid(0, -trueSide)).rotation;
            truePile = content.Find(N.Pile(0, trueSide)).position;
            falsePile = content.Find(N.Pile(0, -trueSide)).position;
            doors.Judge(0, trueSide);
            doors.Judge(0, -trueSide);
            doors.Judge(1, otherTrue);
            if (failures.Count == before) Pass("P10 before anyone climbs every wardrobe is shut and the true ones are the Rules' for seed " + PlaySeed);
        }

        // DoorsWait later: the true wardrobe's roof door stands open and its lamp's wardrobe is proven, the false one's pile
        // fills it to the doorway, nothing else moved, the state fits its bytes - and pictures.
        static void DoorsJudged()
        {
            if (doors == null) return;
            int before = failures.Count;
            Physics.SyncTransforms();
            Check(doors.Proven(0, trueSide) && doors.Blocked(0, -trueSide) && doors.Proven(1, otherTrue) && !doors.Judged(1, -otherTrue) && doors.Opened == 2 && doors.Spills == 1,
                  "P10 after judging three wardrobes: opened " + doors.Opened + " (2), spills " + doors.Spills + " (1)");
            float swung = Quaternion.Angle(trueLid, content.Find(N.Lid(0, trueSide)).rotation);
            Check(Mathf.Abs(swung - F(R.LidOpen)) < 1f, "P10 the true wardrobe's roof door has swung " + swung.ToString("0.0", CultureInfo.InvariantCulture) + " degrees, " + R.LidOpen + " wanted");
            Vector3 came = L(content.Find(N.Pile(0, -trueSide)).position) - L(falsePile);
            Check((came - Vector3.back * F(R.WardrobeIn)).magnitude < .02f, "P10 the false wardrobe's pile came " + Fmt(came) + ", " + R.WardrobeIn + " m toward the doorway wanted");
            Check(Quaternion.Angle(falseLid, content.Find(N.Lid(0, -trueSide)).rotation) < .1f && (content.Find(N.Pile(0, trueSide)).position - truePile).magnitude < .01f,
                  "P10 the false wardrobe's roof door or the true one's pile moved");
            // Down through the two roof doors' openings: the open one lets a ray through to the wardrobe's floor, the shut
            // one stops it at the gallery's height.
            float y0 = F(R.GalleryY(0)), y1 = F(R.GalleryY(1)), z = F(R.StoreyFrontZ(0) + R.WardrobeIn - R.HatchDeep / 2 - R.LadderThick);
            float open = Down(new Vector3(trueSide * F(R.DoorX), y1 + 1f, z)), shut = Down(new Vector3(-trueSide * F(R.DoorX), y1 + 1f, z));
            Check(Mathf.Abs(open - y0) < .05f, "P10 a ray down the open roof door stops at " + open.ToString("0.00", CultureInfo.InvariantCulture) + ", the wardrobe's floor " + y0 + " wanted");
            Check(Mathf.Abs(shut - y1) < .05f, "P10 a ray down the shut roof door stops at " + shut.ToString("0.00", CultureInfo.InvariantCulture) + ", the gallery " + y1 + " wanted");
            // Into the two doorways at a pawn's chest: the blocked one stops a ray at the doorway, the open one at the ladder.
            float chest = y0 + F(R.PawnChest), front = F(R.StoreyFrontZ(0));
            float blocked = Into(new Vector3(-trueSide * F(R.DoorX), chest, front - 1f)), free = Into(new Vector3(trueSide * F(R.DoorX), chest, front - 1f));
            Check(blocked < 1.3f, "P10 the false wardrobe's doorway is not blocked: a ray goes " + blocked.ToString("0.00", CultureInfo.InvariantCulture) + " m in from 1 m before it");
            Check(Mathf.Abs(free - (1f + F(R.WardrobeIn - R.LadderThick))) < .05f, "P10 a ray into the true wardrobe goes " + free.ToString("0.00", CultureInfo.InvariantCulture) + " m, to its ladder " +
                  (1 + R.WardrobeIn - R.LadderThick) + " wanted");
            // The state as the host would send it: a byte a storey, the judged wardrobes' halves settled, the others 0.
            var bytes = new byte[R.Storeys];
            var block = new ChessFight.Network.NetBlock(bytes, 0, bytes.Length);
            doors.WriteNet(ref block);
            int both = R.DoorCode(DoorsWait) | (R.DoorCode(DoorsWait) << 4), one = R.DoorCode(DoorsWait) << (otherTrue < 0 ? 0 : 4);
            Check(block.Written == R.Storeys && Mathf.Abs((bytes[0] & 15) - (both & 15)) <= 2 && Mathf.Abs((bytes[0] >> 4) - (both >> 4)) <= 2 &&
                  (bytes[1] & (otherTrue < 0 ? 0xF0 : 0x0F)) == 0 && Mathf.Abs(((bytes[1] >> (otherTrue < 0 ? 0 : 4)) & 15) - (one >> (otherTrue < 0 ? 0 : 4))) <= 2 &&
                  bytes[2] == 0 && bytes[3] == 0 && bytes[4] == 0,
                  "P10 the wardrobes' state is " + BitConverter.ToString(bytes) + " (" + block.Written + " bytes)");
            if (failures.Count == before)
                Pass("P10 judged by hand: storey 1's true wardrobe (" + (trueSide < 0 ? "west" : "east") + ") opened its roof door " + swung.ToString("0", CultureInfo.InvariantCulture) +
                     " degrees and is proven, its false one's pile filled it to the doorway, storey 2's true one opened; nothing else moved; state " + BitConverter.ToString(bytes));
            float south = F(R.TerraceZ0);
            Picture("28_terraces_from_the_south", new Vector3(-3f, 9f, south - 17f), new Vector3(0f, 7f, south + 10f), 62f);
            Picture("29_lowest_gallery_at_pawn_height", new Vector3(trueSide * -7.5f, y0 + 1.3f, F(R.GalleryZ0(0)) + .6f), new Vector3(0f, y0 + 1.2f, front + 1f), 72f);
            Picture("30_true_wardrobe_from_its_doorway", new Vector3(trueSide * F(R.DoorX) - trueSide * 1.2f, y0 + 1.1f, front - 1.6f), new Vector3(trueSide * F(R.DoorX), y0 + 1.6f, front + 2f), 70f);
            Picture("31_terraces_from_above", new Vector3(17f, 31f, south - 5f), new Vector3(0f, 7f, south + 12f), 55f);
            Picture("32_mirror_dais_and_the_Kings_Door", new Vector3(-5.5f, F(R.ExitY) + 2.2f, F(R.GalleryZ1(R.Storeys)) - 1.5f), new Vector3(1f, F(R.ExitY) + 4.5f, F(R.DaisZ1) + 1f), 68f);
        }

        // The height (section frame) a ray straight down from `from` (section frame) stops at.
        static float Down(Vector3 from) => Physics.Raycast(W(from), Vector3.down, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore) ? L(hit.point).y : float.NaN;

        // How far a ray north from `from` (section frame) goes before it stops.
        static float Into(Vector3 from) =>
            Physics.Raycast(W(from), frame.TransformDirection(Vector3.forward), out var hit, 30f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : float.PositiveInfinity;

        // ------------------------------------------------------------------ P11, the hits on a stand-in body

        // A stand-in character for the trials: one upright capsule, its middle where a pawn's hips are, that the wardrobe's
        // hits find as a character (an ICharacterDriver with an IHitReceiver) and that takes them as a pawn does - a push is
        // a change of speed, a drop lets go of the wall. Holding: kinematic, as RagdollPawn.ApplyClimbPose makes a climber
        // (which is why a WardrobeBrush or the WardrobeDoors, not a YardImpact, reaches it). The vault's checks' Probe, kept
        // small. Not a ragdoll: it never steps, stands up or grips - what a hit FEELS like only a person can tell.
        // R1027: a cushion finds it too - it can be thrown (ILaunchable: its speed is set to the throw, as RagdollPawn.Launch
        // sets every body's) and it steers (IMiniGamePawn.MoveInput: `Steer`, which a cushion reads as it lands; nothing else
        // of that interface means anything on a capsule).
        sealed class Probe : MonoBehaviour, ICharacterDriver, IHitReceiver, ILaunchable, IMiniGamePawn
        {
            public Rigidbody Body;
            public bool Holding;
            public int Hits, Launches;
            public Vector3 FirstPush, FirstLaunch, Steer;
            public float FirstDown = -1f, FirstAt = -1f;
            public bool FirstDrop;

            // The ground point under it, and a throw.
            public Vector3 LaunchFrom => transform.position - Vector3.up * F(R.PawnHips);

            public void Launch(Vector3 velocity)
            {
                Launches++;
                if (Launches == 1) FirstLaunch = velocity;
                if (!Body.isKinematic) Body.linearVelocity = velocity;
            }

            public bool Down => false;
            public bool Diving => false;
            public Vector3 MoveInput => Steer;
            public bool SprintHeld => false;
            public bool GrabHeld => false;
            public bool Sprinting => false;
            public float Stamina01 => 1f;
            public void SpendStamina(float amount) { }
            public Vector3 HipsVelocity => Body.linearVelocity;
            public Collider Held(int hand) => null;
            public Vector3 HandPosition(int hand) => transform.position;
            public bool SkillDashing => false;
            public int SkillUses => 0;
            public bool Carried => false;
            public float KnightLandedAt => -1f;
            public Vector3 KnightLandedWhere => Vector3.zero;
            public void AddVelocity(Vector3 change) { if (!Body.isKinematic) Body.linearVelocity += change; }
            public void HoldStill(float seconds) { }

            public Transform FollowTarget => transform;

            public void SetCommand(in CharacterCommand command) { }

            public void Teleport(Vector3 position, Quaternion rotation) => transform.SetPositionAndRotation(position, rotation);

            public void ApplyHit(Vector3 push, float knockdownSeconds, float staminaDamage, bool dropFromWallOrRide)
            {
                Hits++;
                if (Hits == 1)
                {
                    FirstPush = push;
                    FirstDown = knockdownSeconds;
                    FirstDrop = dropFromWallOrRide;
                    FirstAt = Time.time;
                }
                if (Holding && dropFromWallOrRide)
                {
                    Holding = false;
                    Body.isKinematic = false;
                }
                if (!Body.isKinematic) Body.linearVelocity += push;
            }
        }

        // A trial: the clock set running from `From`, the stand-in put in three physics steps later (the movers have cut to
        // the new time by then), watched for `Seconds` at most - or until `Done`, or a moment after its first hit - then
        // judged (null: as the Rules say) and taken out.
        sealed class Trial
        {
            public string Name;
            public double From;
            public float Seconds;
            public bool WholeTime;
            public Func<Probe> Begin;
            public Func<bool> Done;
            public Func<Probe, string> Judge;
        }

        // A hit given in a trial (YardKit.HitGiven): by whom, the push as its giver reports it, the knockdown.
        struct TrialHit
        {
            public Component Source;
            public Vector3 Push;
            public float Down;
        }

        static readonly List<Trial> trials = new List<Trial>();
        static readonly List<TrialHit> trialHits = new List<TrialHit>();
        static int trialIndex, trialStage, trialsPassed;
        static float trialAt;
        static double trialReal;
        static Probe trialProbe;

        static void OnTrialHit(ICharacterDriver driver, Component source, Vector3 push, float down)
        {
            if (trialProbe != null && ReferenceEquals(driver, trialProbe)) trialHits.Add(new TrialHit { Source = source, Push = push, Down = down });
        }

        // The stand-in, its soles on `feet` (section frame).
        static Probe Stand(Vector3 feet, bool holding)
        {
            float hips = F(R.PawnHips);
            var go = new GameObject("Wardrobe check stand-in");
            go.transform.position = W(feet + Vector3.up * hips);
            var shape = go.AddComponent<CapsuleCollider>();
            shape.radius = .14f;
            shape.height = hips * 2f;
            var body = go.AddComponent<Rigidbody>();
            body.mass = 1f;
            body.freezeRotation = true;
            body.isKinematic = holding;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var probe = go.AddComponent<Probe>();
            probe.Body = body;
            probe.Holding = holding;
            return probe;
        }

        // The first clock time from `from` on (within `span`) at which `when` holds.
        static double Next(double from, double step, double span, Func<double, bool> when)
        {
            for (double t = from; t < from + span; t += step)
                if (when(t)) return t;
            return double.NaN;
        }

        // The hit of a trial given by a part whose root's name starts so (a YardImpact shell under a mover, a WardrobePluck).
        static bool HitBy(string root, out TrialHit found)
        {
            foreach (var hit in trialHits)
                for (var t = hit.Source != null ? hit.Source.transform : null; t != null && t != content; t = t.parent)
                    if (t.name.StartsWith(root, StringComparison.Ordinal)) { found = hit; return true; }
            found = default;
            return false;
        }

        static string D(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);

        // Whether the stand-in stands on the clasp rest or its tongue: over it, its soles at the rest's height.
        static bool OnClaspRest(Probe p)
        {
            Vector3 at = L(p.transform.position);
            return at.x > F(R.ClaspRestX0) && at.x < F(R.ClaspRestX1) && at.z > F(R.ClaspTongueZ0) && at.z < F(R.ClaspRestZ1) &&
                   Mathf.Abs(at.y - F(R.ClaspRestTop + R.PawnHips)) < .1f;
        }

        // A push in the section's frame.
        static Vector3 InFrame(Vector3 world) => frame.InverseTransformDirection(world);

        static void PlanTrials()
        {
            trials.Clear();
            double basis = T0 + 20;
            int seed = PlaySeed, song = R.Song(PlaySeed);

            // 1 A pendulum's bob at the bottom of its swing strikes whoever stands on the string under its pivot: along its
            // way, with a lift, and down. The stand-in hovers at the pearls' tops there (no pearl is sure to be under it at
            // that moment), so the strike is judged and not the fall after it.
            {
                const int neck = 0, first = 0;
                double low = Next(basis, .002, R.PendulumPeriod[first] + .1, t => R.PendulumAngle(first, t) >= 0 && R.PendulumAngle(first, t - .002) < 0);
                double along = R.PendulumAlong(neck, first), aside = R.PendulumPivotAside(neck, first);
                var at = new Vector3(F(R.NeckPointX(along, aside)), F(R.PearlTop(along)) + .06f, F(R.NeckPointZ(along, aside)));
                // Toward the middle line: east of the west string.
                var inward = new Vector3(F(R.NeckPointX(along, aside + 1) - R.NeckPointX(along, aside)), 0f, F(R.NeckPointZ(along, aside + 1) - R.NeckPointZ(along, aside)));
                trials.Add(new Trial
                {
                    Name = "a pendulum's bob at the bottom of its swing on a pawn on the west string", From = low - .45, Seconds = 1.2f,
                    Begin = () =>
                    {
                        var p = Stand(at, false);
                        p.Body.useGravity = false;
                        return p;
                    },
                    Judge = p =>
                    {
                        if (!HitBy("RW pendulum ", out var hit)) return "the bob did not hit (hits " + p.Hits + ")";
                        float pushed = Vector3.Dot(InFrame(hit.Push), inward);
                        if (Mathf.Abs(pushed - F(R.PendulumHit)) > .3f) return "pushed " + D(pushed) + " m/s toward the middle line, " + R.PendulumHit + " wanted";
                        if (Mathf.Abs(InFrame(p.FirstPush).y - F(R.PendulumLift)) > .3f) return "lifted " + D(InFrame(p.FirstPush).y) + " m/s, " + R.PendulumLift + " wanted";
                        return hit.Down < .5f ? "knocked down " + D(hit.Down) + " s (about 0.8 wanted)" : null;
                    },
                });
            }
            // 2 - 4 The cushions. A pawn that steers on is thrown from pad to pad and onto the clasp rest, wherever on the
            // first pad it came down (begun when both pairs of pendulums are clear of its three flights); one that does not
            // steer bounces on the spot; one that steers aside is thrown that way.
            {
                Func<int, float, float, Vector3> onPad = (i, x, z) => new Vector3(F(R.NeckPointX(R.CushionAlong(i) + z, x)), F(R.CushionTop(i)) + .02f, F(R.NeckPointZ(R.CushionAlong(i) + z, x)));
                var onward = new Vector3(F(R.NeckPointX(1, 0) - R.NeckPointX(0, 0)), 0f, F(R.NeckPointZ(1, 0) - R.NeckPointZ(0, 0)));
                var east = new Vector3(F(R.NeckPointX(0, 1) - R.NeckPointX(0, 0)), 0f, F(R.NeckPointZ(0, 1) - R.NeckPointZ(0, 0)));
                // Pair i's bobs' rims half a metre or more from the middle line for the whole of from..to after `t`.
                Func<int, double, double, double, bool> clear = (i, t, from, to) =>
                {
                    for (double at = t + from; at <= t + to; at += .02)
                        if (R.PendulumBobAside(0, i, at) + R.PendulumDisc / 2 > -.5) return false;
                    return true;
                };
                double air = R.CushionAir;
                double go = Next(basis, .02, 80, t => clear(0, t, 0, air + .3) && clear(1, t, air, 2 * air + .3));
                trials.Add(new Trial
                {
                    Name = "a pawn steering on from the first cushion (" + R.CushionCount + " throws, onto the clasp rest)", From = go, Seconds = 6f,
                    Begin = () =>
                    {
                        var p = Stand(onPad(0, .5f, -.6f), false);
                        p.Steer = frame.TransformDirection(onward);
                        return p;
                    },
                    Done = () => trialProbe != null && trialProbe.Launches >= R.CushionCount && OnClaspRest(trialProbe) && Mathf.Abs(trialProbe.Body.linearVelocity.y) < .2f,
                    Judge = p =>
                    {
                        if (p.Hits > 0) return "was hit on its way (" + p.Hits + " hit(s))";
                        if (p.Launches != R.CushionCount) return "was thrown " + p.Launches + " time(s), " + R.CushionCount + " wanted (it ended at " + Fmt(L(p.transform.position)) + ")";
                        return OnClaspRest(p) ? null : "did not land on the clasp rest: it ended at " + Fmt(L(p.transform.position));
                    },
                });
                trials.Add(new Trial
                {
                    Name = "a pawn that does not steer, on the second cushion (it bounces on the spot)", From = basis, Seconds = 3.2f, WholeTime = true,
                    Begin = () => Stand(onPad(1, .4f, .3f), false),
                    Judge = p =>
                    {
                        if (p.Launches < 2) return "was thrown " + p.Launches + " time(s) in 3.2 s (2 or more wanted)";
                        Vector3 first = InFrame(p.FirstLaunch), drift = L(p.transform.position) - onPad(1, .4f, .3f);
                        if (Mathf.Abs(first.y - F(R.CushionUp)) > .01f || new Vector2(first.x, first.z).magnitude > .01f) return "was thrown " + Fmt(first) + " m/s, " + R.CushionUp + " straight up wanted";
                        return new Vector2(drift.x, drift.z).magnitude > .1f ? "drifted " + D(new Vector2(drift.x, drift.z).magnitude) + " m off its spot" : null;
                    },
                });
                trials.Add(new Trial
                {
                    Name = "a pawn steering aside on the third cushion (thrown that way)", From = basis, Seconds = .6f,
                    Begin = () =>
                    {
                        var p = Stand(onPad(2, 0f, 0f), false);
                        p.Steer = frame.TransformDirection(east);
                        return p;
                    },
                    Done = () => trialProbe != null && trialProbe.Launches > 0,
                    Judge = p =>
                    {
                        if (p.Launches == 0) return "was not thrown";
                        Vector3 first = InFrame(p.FirstLaunch);
                        float aside = Vector3.Dot(first, east), on = Vector3.Dot(first, onward);
                        return Mathf.Abs(aside - F(R.CushionCarry)) > .01f || Mathf.Abs(on) > .01f || Mathf.Abs(first.y - F(R.CushionUp)) > .01f
                            ? "was thrown " + Fmt(first) + " m/s, " + R.CushionCarry + " east and " + R.CushionUp + " up wanted" : null;
                    },
                });
            }
            // 5 A bolt winding its silk back knocks down whoever it meets on its lane.
            {
                int side = R.SpanPushWest[0] ? R.SideWest : R.SideEast;
                float length = F(R.SpanLength(0));
                var from = new Vector3(F(R.LaneFromX(0, side)), F(R.Ground), F(R.LaneFromZ(0, side)));
                var way = new Vector3(F(R.SpanUx(0)), 0f, F(R.SpanUz(0)));
                double back = Next(basis, .01, 2 * R.RunnerCycle + 1, t => R.RunnerLaid(0, side, t, seed) < .5 && R.RunnerLaid(0, side, t - .01, seed) >= .5);
                trials.Add(new Trial
                {
                    Name = "a bolt winding back along its lane", From = back - .5, Seconds = 1.6f,
                    Begin = () => Stand(from + way * (length * .42f) + Vector3.up * .01f, false),
                    Judge = p =>
                    {
                        if (!HitBy("RW bolt ", out var hit)) return "the bolt did not hit (hits " + p.Hits + ")";
                        float along = Vector3.Dot(InFrame(hit.Push), -way);
                        if (along < 3f) return "pushed " + D(along) + " m/s along the bolt's way (over 3 wanted)";
                        return hit.Down < .5f ? "knocked down " + D(hit.Down) + " s (about 1 wanted)" : null;
                    },
                });
            }
            // 6 A sliding iron throws along its way and up.
            {
                float z = F(R.IronZ0) + 1.5f;
                double slide = Next(basis, .01, 30, t => R.IronNorth(0, t) && R.IronMoving(0, t) && R.IronZAt(0, t) > z && R.IronZAt(0, t - .01) <= z);
                trials.Add(new Trial
                {
                    Name = "an iron sliding north", From = slide - .5, Seconds = 1.6f,
                    Begin = () => Stand(new Vector3(F(R.IronXAt(0, slide + .15)), F(R.Ground) + .01f, z + F(R.IronLong) * .5f + .9f), false),
                    Judge = p =>
                    {
                        if (!HitBy("RW iron ", out var hit)) return "the iron did not hit (hits " + p.Hits + ")";
                        Vector3 push = InFrame(p.FirstPush);
                        if (InFrame(hit.Push).z < 2.5f) return "pushed " + D(InFrame(hit.Push).z) + " m/s north (" + R.IronHitAlong + " wanted)";
                        return Mathf.Abs(push.y - F(R.IronHitUp)) > .3f ? "lifted " + D(push.y) + " m/s, " + R.IronHitUp + " wanted" : null;
                    },
                });
            }
            // 7 - 10 The brushes and a cover: whoever hangs in their box lets go (a kinematic body, as a climber is).
            {
                double a1 = R.BrushAngle(1), a2 = R.BrushAngle(2), cover = R.ScraperAngle(2);
                Func<Probe, string> dropped = p =>
                {
                    if (p.Hits == 0) return "was not brushed off";
                    if (!p.FirstDrop || p.Holding) return "was hit, but did not let go";
                    float flat = new Vector2(p.FirstPush.x, p.FirstPush.z).magnitude;
                    return Mathf.Abs(flat - F(R.BrushPush)) > .1f ? "nudged " + D(flat) + " m/s, " + R.BrushPush + " wanted" : null;
                };
                trials.Add(new Trial
                {
                    Name = "the low brush on a pawn hanging at the hem", From = basis, Seconds = .6f,
                    Begin = () => Stand(new Vector3(F(R.RailPointX(1, a1)), F(R.Hem(1, a1)) + .6f, F(R.RailPointZ(a1)) + .3f), true), Judge = dropped,
                });
                trials.Add(new Trial
                {
                    Name = "rail 2's cover on a pawn standing on a shelf", From = basis, Seconds = .6f,
                    Begin = () => Stand(new Vector3(F(R.RailPointX(2, cover)), F(R.Hem(2, cover) + R.RobeTall) + .02f, F(R.RailPointZ(cover)) - .5f), true), Judge = dropped,
                });
                // The shelf at rail 2's south point lies inward of the rail's line: north of it.
                var shelf = new Vector3(F(R.RailPointX(2, a2)), F(R.Hem(2, a2) + R.RobeTall) + .02f, F(R.RailPointZ(a2)) + .5f);
                double up = Next(basis, .05, 2 * R.Brush2Cycle, t => R.Brush2Bottom(t) >= R.Brush2Travel - 1e-6 && R.Brush2Bottom(t + 1.2) >= R.Brush2Travel - 1e-6);
                double down = Next(basis, .05, 2 * R.Brush2Cycle, t => R.Brush2Bottom(t) <= 1e-6 && R.Brush2Bottom(t + 1.2) <= 1e-6);
                trials.Add(new Trial { Name = "the travelling brush, up, on a pawn standing on a shelf", From = up, Seconds = .6f, Begin = () => Stand(shelf, true), Judge = dropped });
                trials.Add(new Trial
                {
                    Name = "the travelling brush, down, leaves a pawn on a shelf alone", From = down, Seconds = .8f, WholeTime = true, Begin = () => Stand(shelf, true),
                    Judge = p => p.Hits > 0 ? "was brushed off the shelf with the head down" : null,
                });
            }
            // 11 A plucked tooth throws whoever stands on it up, by the radius.
            {
                const int tooth = 5;
                const double radius = 5;
                double rad = R.ToothAngle(tooth) * Math.PI / 180.0;
                var at = new Vector3(F(R.MusicX + radius * Math.Cos(rad)), F(R.Ground) + .01f, F(R.MusicZ + radius * Math.Sin(rad)));
                double pluck = Next(basis, .01, R.DrumTurn + 1, t => R.SincePluck(song, tooth, t) < R.SincePluck(song, tooth, t - .01));
                trials.Add(new Trial
                {
                    Name = "a plucked tooth under a pawn 5 m from the drum's middle", From = pluck - .6, Seconds = 1.5f,
                    Begin = () => Stand(at, false),
                    Judge = p =>
                    {
                        if (!HitBy("RW comb tooth ", out var hit)) return "the tooth did not throw it (hits " + p.Hits + ")";
                        float want = F(R.PluckSpeedAt(radius));
                        return Mathf.Abs(hit.Push.y - want) > .2f ? "thrown up " + D(hit.Push.y) + " m/s, " + D(want) + " wanted" : null;
                    },
                });
            }
            // 12 A dancer's skirt pushes inward, toward the drum.
            {
                const int tooth = 5;
                double angle = R.Wrap(R.ToothAngle(tooth), 360), rad = angle * Math.PI / 180.0;
                var outward = new Vector3(F(Math.Cos(rad)), 0f, F(Math.Sin(rad)));
                var at = new Vector3(F(R.MusicX), F(R.Ground) + .01f, F(R.MusicZ)) + outward * F(R.DancerRadius);
                double near = Next(basis, .02, R.DancerTurn + 1, t => Math.Abs(R.Wrap(R.DancerAngle(0, t) - (angle - 22) + 180, 360) - 180) < .3);
                trials.Add(new Trial
                {
                    Name = "a dancer's skirt on a pawn in its way", From = near, Seconds = 3f,
                    Begin = () => Stand(at, false),
                    Done = () => HitBy("RW dancer ", out _),
                    Judge = p =>
                    {
                        if (!HitBy("RW dancer ", out var hit)) return "the skirt did not push (hits " + p.Hits + ")";
                        Vector3 push = InFrame(hit.Push);
                        float inward = Vector3.Dot(push, -outward);
                        return inward < F(R.SkirtPush) - .4f || inward > F(R.SkirtPush) + .4f ? "pushed " + D(inward) + " m/s toward the drum, " + R.SkirtPush + " wanted" : null;
                    },
                });
            }
            // 13 A rack sweeps the front strip of its gallery.
            {
                double east = Next(basis, .01, 2 * R.RackCycle, t => R.RackX(0, t) > 0 && R.RackX(0, t - .01) <= 0 && R.RackX(0, t + .1) > R.RackX(0, t));
                trials.Add(new Trial
                {
                    Name = "the lowest gallery's rack on a pawn in its strip", From = east - .5, Seconds = 1.6f,
                    Begin = () => Stand(new Vector3(1.6f, F(R.GalleryY(0)) + .01f, F(R.GalleryZ0(0) + R.RackStrip / 2)), false),
                    Judge = p =>
                    {
                        if (!HitBy("RW garment rack ", out var hit)) return "the rack did not hit (hits " + p.Hits + ")";
                        Vector3 push = InFrame(p.FirstPush);
                        if (InFrame(hit.Push).x < 3f) return "pushed " + D(InFrame(hit.Push).x) + " m/s east (" + R.RackHit + " wanted)";
                        return Mathf.Abs(push.y - F(R.RackLift)) > .3f ? "lifted " + D(push.y) + " m/s, " + R.RackLift + " wanted" : null;
                    },
                });
            }
            // 14, 15 The third storey's two wardrobes, with a body JudgeAt up each ladder: the false one throws it out and is
            // blocked, the true one opens and leaves it alone.
            {
                const int storey = 2;
                int right = R.TrueWest(storey, seed) ? R.SideWest : R.SideEast;
                Func<int, Vector3> onLadder = side => new Vector3(side * F(R.DoorX), F(R.GalleryY(storey) + R.JudgeAt) + .08f - F(R.PawnHips),
                                                                  F(R.StoreyFrontZ(storey) + R.WardrobeIn) - .4f);
                trials.Add(new Trial
                {
                    Name = "a pawn up the false wardrobe's ladder", From = basis, Seconds = .8f,
                    Begin = () => Stand(onLadder(-right), true),
                    Judge = p =>
                    {
                        if (doors == null || !doors.Blocked(storey, -right)) return "the false wardrobe was not judged";
                        if (p.Hits == 0 || !p.FirstDrop) return "was not thrown off the ladder";
                        Vector3 push = InFrame(p.FirstPush);
                        if (Mathf.Abs(push.z + F(R.SpillPush)) > .1f) return "thrown " + D(-push.z) + " m/s out of the doorway, " + R.SpillPush + " wanted";
                        return Mathf.Abs(p.FirstDown - F(R.SpillDown)) > .05f ? "down " + D(p.FirstDown) + " s, " + R.SpillDown + " wanted" : null;
                    },
                });
                trials.Add(new Trial
                {
                    Name = "a pawn up the true wardrobe's ladder", From = basis, Seconds = .8f, WholeTime = true,
                    Begin = () => Stand(onLadder(right), true),
                    Judge = p => doors == null || !doors.Proven(storey, right) ? "the true wardrobe did not open" : p.Hits > 0 ? "was hit on the true ladder" : null,
                });
            }
        }

        // Runs the trials one at a time; true once the last one is done.
        static bool RunTrials()
        {
            if (trialIndex >= trials.Count) return true;
            var trial = trials[trialIndex];
            switch (trialStage)
            {
                case 0:
                    if (double.IsNaN(trial.From))
                    {
                        Check(false, "P11 " + trial.Name + ": the Rules never bring that moment");
                        trialIndex++;
                        return false;
                    }
                    double from = trial.From;
                    trialReal = Time.timeAsDouble;
                    ObstacleClock.Use(() => from + (Time.timeAsDouble - trialReal));
                    trialAt = Time.fixedTime;
                    trialStage = 1;
                    return false;
                case 1:
                    if (Time.fixedTime - trialAt < 3f * Time.fixedDeltaTime) return false;
                    trialHits.Clear();
                    trialProbe = trial.Begin();
                    trialAt = Time.time;
                    trialStage = 2;
                    return false;
                default:
                    float watched = Time.time - trialAt;
                    bool hit = trialProbe.Hits > 0 && Time.time - trialProbe.FirstAt > .15f;
                    bool done = watched >= trial.Seconds || (trial.Done != null ? trial.Done() : !trial.WholeTime && hit);
                    if (!done) return false;
                    string wrong = trial.Judge(trialProbe);
                    Check(wrong == null, "P11 " + trial.Name + ": " + wrong);
                    if (wrong == null)
                    {
                        trialsPassed++;
                        Log("P11 ok: " + trial.Name + (trialProbe.Hits > 0 ? " - first push " + Fmt(InFrame(trialProbe.FirstPush)) + " m/s" +
                            (trialProbe.FirstDown > 0f ? ", down " + D(trialProbe.FirstDown) + " s" : "") + (trialProbe.FirstDrop ? ", lets go" : "") : " - no hit") +
                            (trialProbe.Launches > 0 ? ", thrown " + trialProbe.Launches + " time(s), first " + Fmt(InFrame(trialProbe.FirstLaunch)) + " m/s, ends at " +
                            Fmt(L(trialProbe.transform.position)) : ""));
                    }
                    Object.Destroy(trialProbe.gameObject);
                    trialProbe = null;
                    trialIndex++;
                    trialStage = 0;
                    return false;
            }
        }

        static void Near(string name, Vector3 got, Vector3 want, double t)
        {
            Check((got - want).magnitude < PoseTolerance, name + " stands at " + Fmt(got) + ", the Rules say " + Fmt(want) + " (" + Clock(t) + ")");
        }

        // ------------------------------------------------------------------ pictures

        static void Picture(string name, Vector3 eye, Vector3 target, float fieldOfView)
        {
            if (NoCapture) return;
            pictures.Enqueue(() => CaptureView(name, eye, target, Vector3.up, fieldOfView, false, 1536, 1024));
        }

        // The whole hall from straight above, north up.
        static void Top(string name)
        {
            if (NoCapture) return;
            var middle = new Vector3(0f, 0f, F(R.HallZ1) * .5f);
            pictures.Enqueue(() => CaptureView(name, middle + Vector3.up * 120f, middle, Vector3.forward, F(R.HallZ1) * .5f + 4f, true, 1024, 2048));
        }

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
                else
                {
                    captureCamera.targetTexture = texture;
                    captureCamera.Render();
                    captureCamera.targetTexture = null;
                }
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
                texture.Release();
                Object.DestroyImmediate(texture);
            }
        }

        // ------------------------------------------------------------------ the end

        static void Finish()
        {
            foreach (var e in errors) Log("ERROR logged in Play: " + e.Split('\n')[0]);
            Check(errors.Count == 0, "P9 " + errors.Count + " error(s) logged in Play");
            if (errors.Count == 0) Pass("P9 no error was logged in Play");
            int bad = End("Play");
            StopPlay(bad == 0 ? 0 : 1);
        }

        static void StopPlay(int code)
        {
            stopping = true;
            ObstacleClock.Use(null);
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

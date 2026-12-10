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
    //         that the silk slide is one surface from the clasp platform down to the merge floor (E6), that the shears float
    //         and stand a jump from the ways when open, out of reach when shut and clear of every pearl (E7), and the pearl
    //         ways, their pendulums, the dress's wrinkles and its way off (E8).
    //   Play  the wardrobe alone in Play Mode, the shared clock frozen at chosen times: every body is kinematic and every
    //         mover stands where RoyalWardrobeRules says for that time and seed (P1, P3-P8), three wardrobes are judged by
    //         hand and go back as they were (P10), the hits, the pearls' shake and stumble are tried on a stand-in body
    //         (P11), no error is logged (P9), and pictures are taken.
    // R1055 (the user's revision of 12-10): the wardrobes first (four, three, two a storey, and each goes back as it was),
    // the pearl ways next with the floating shears between them, a fall lands on the dress the irons press, the slide and the
    // dress meet on the merge floor, then the rotating robe rails and the gate. The cushions, the music box, the cutting
    // table, the ironing board, the robe well, the stair and the King's Door are gone, and their checks with them.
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
        // The builder's own sizes the poses are read against (RoyalWardrobeBuilder's private constants): how far below its
        // rail an empty hanger's robe waits.
        const float StowedDrop = 60f;
        // P10: how long after judging the wardrobes the check looks (roof door and pile have settled, the true ones not yet
        // shut), and when it looks again (every one of them back at rest).
        const float DoorsWait = 1.4f;
        static float ResetWait => F(R.SpillCycle) + .6f;
        // The pearls the shake trials stand on (way 0, the inner string): clear of the pendulums and of the open shears.
        const int ShakePearl = 8;

        static readonly List<string> failures = new List<string>(), errors = new List<string>(), expected = new List<string>();
        static readonly Queue<Action> pictures = new Queue<Action>();
        static PawnRushSection section;
        static Transform frame, content;
        static Camera captureCamera;
        static int phase, shot, waitedSteps;
        static double beganAt, phaseAt, playRequestedAt, editorIdleAt, heldAt;
        static float waitFrom, doorsAt;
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
            File.WriteAllText(Path.Combine(Folder, Report), "R1055 royal wardrobe, " + mode + " checks (" +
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
        static string D(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);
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
                // The shears and the pearls are bodies: their rays and overlaps are asked with the section at the scene's
                // origin. 20 km out a ray finds the parts of a Rigidbody centimetres from where they are (measured R1027:
                // an arm's parts 7 cm north, its fixed neighbours exactly - PITFALLS #132).
                AtOrigin(() =>
                {
                    E7Shears();
                    E8Pearls();
                });
                Check(errors.Count == 0, "E0 " + errors.Count + " error(s) logged while building and checking, the first: " + (errors.Count > 0 ? errors[0].Split('\n')[0] : ""));
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                if (!batch) EditorSceneManager.CloseScene(scratch, true);
            }
            return End("Edit");
        }

        static void AtOrigin(Action check)
        {
            Vector3 home = frame.position;
            frame.position = Vector3.zero;
            Physics.SyncTransforms();
            try { check(); }
            finally
            {
                frame.position = home;
                Physics.SyncTransforms();
            }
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

        // The ridge cells some iron passes over (each a mover), and the irons that shuttle (each with its steam).
        static int PressedCells()
        {
            int n = 0;
            for (int r = 0; r < R.RidgeRows; r++)
                for (int c = 0; c < R.RidgeCols; c++)
                    if (R.RidgePasses(r, c) > 0) n++;
            return n;
        }

        static int Shuttles() => Enumerable.Range(0, R.IronCount).Count(i => R.IronSlide[i] > 0);

        // What is there.
        static void E2Inventory()
        {
            int before = failures.Count;
            int irons = R.IronCount, pendulums = 2 * R.PendulumCount, pearls = 4 * R.PearlsPerStrand, robes = 2 * R.RobeCount, racks = R.Storeys,
                wardrobes = R.WardrobeTotal, cells = R.RidgeRows * R.RidgeCols, pressed = PressedCells(), shuttles = Shuttles();
            Check(Count<WardrobeMover>("RW shear blade ") == 2, "E2 " + Count<WardrobeMover>("RW shear blade ") + " shear arms, 2 wanted");
            // An arm of the shears: a blade, the cross piece, a shank and the parts of its finger ring.
            Check(Count<Collider>(N.BladeBody) == 2 && Count<Collider>(N.CrossBody) == 2 && Count<Collider>(N.ShankBody) == 2 && Count<Collider>(N.RingBody) == 2 * R.RingSegments,
                  "E2 the shears' arms have " + Count<Collider>(N.BladeBody) + " blades, " + Count<Collider>(N.CrossBody) + " cross pieces, " + Count<Collider>(N.ShankBody) +
                  " shanks and " + Count<Collider>(N.RingBody) + " ring parts (2, 2, 2 and " + 2 * R.RingSegments + " wanted)");
            // The pearl ways: four strings of pearls, each pearl a body WardrobePearls moves, and the strings drawn.
            var shaker = content.GetComponentInChildren<WardrobePearls>(true);
            Check(Count<Rigidbody>("RW pearl ") == pearls && Count<Collider>(N.PearlBody) == pearls, "E2 " + Count<Rigidbody>("RW pearl ") + " pearl bodies and " +
                  Count<Collider>(N.PearlBody) + " pearls to stand on, " + pearls + " wanted");
            Check(Count<WardrobePearls>() == 1 && shaker != null && shaker.Count == pearls && shaker.NetBytes == R.ShakeNetBytes,
                  "E2 " + Count<WardrobePearls>() + " WardrobePearls (1 wanted), of " + (shaker != null ? shaker.Count : 0) + " pearls and " + (shaker != null ? shaker.NetBytes : 0) +
                  " bytes (" + pearls + " and " + R.ShakeNetBytes + " wanted)");
            Check(Count<WardrobeString>() == 4, "E2 " + Count<WardrobeString>() + " pearl strings, 4 wanted");
            Check(Count<WardrobeMover>("RW pendulum ") == pendulums, "E2 " + Count<WardrobeMover>("RW pendulum ") + " pendulums, " + pendulums + " wanted");
            // The dress: its wrinkles' cells (those an iron passes over move) and the irons.
            Check(Count<Collider>(N.RidgeBody) == cells && Count<WardrobeMover>("RW ridge ") == pressed, "E2 " + Count<Collider>(N.RidgeBody) + " ridge cells (" + cells + " wanted), " +
                  Count<WardrobeMover>("RW ridge ") + " of them moving (" + pressed + " wanted: the cells an iron passes over)");
            Check(Count<WardrobeMover>("RW iron ") == irons, "E2 " + Count<WardrobeMover>("RW iron ") + " irons, " + irons + " wanted");
            Check(Count<WardrobeSteam>() == shuttles, "E2 " + Count<WardrobeSteam>() + " steam rings, " + shuttles + " wanted (one a shuttle)");
            // The robe rails.
            Check(Count<WardrobeMover>("RW hanger ") == robes, "E2 " + Count<WardrobeMover>("RW hanger ") + " hangers, " + robes + " wanted");
            Check(Count<WardrobeMover>("RW robe ") == robes, "E2 " + Count<WardrobeMover>("RW robe ") + " robes, " + robes + " wanted");
            Check(Count<Collider>("Climb robe ") == robes, "E2 " + Count<Collider>("Climb robe ") + " robes to climb, " + robes + " wanted");
            Check(Count<WardrobeBrush>() == 4, "E2 " + Count<WardrobeBrush>() + " brushes and covers, 4 wanted (a brush and a cover a rail)");
            // The terraces: a rack a gallery under a storey, and the wardrobes - a ladder, a roof door and a pile each.
            Check(Count<WardrobeMover>("RW garment rack ") == racks, "E2 " + Count<WardrobeMover>("RW garment rack ") + " racks, " + racks + " wanted");
            Check(Count<Collider>("Climb ladder ") == wardrobes, "E2 " + Count<Collider>("Climb ladder ") + " ladders to climb, " + wardrobes + " wanted");
            Check(Count<Rigidbody>("RW roof door ") == wardrobes && Count<Rigidbody>("RW hat-box pile ") == wardrobes, "E2 " + Count<Rigidbody>("RW roof door ") + " roof doors and " +
                  Count<Rigidbody>("RW hat-box pile ") + " piles, " + wardrobes + " of each wanted");
            var doorPart = content.GetComponentInChildren<WardrobeDoors>(true);
            Check(Count<WardrobeDoors>() == 1 && doorPart != null && doorPart.Count == wardrobes && doorPart.NetBytes == wardrobes,
                  "E2 " + Count<WardrobeDoors>() + " WardrobeDoors (1 wanted), of " + (doorPart != null ? doorPart.Count : 0) + " wardrobes and " + (doorPart != null ? doorPart.NetBytes : 0) +
                  " bytes (" + wardrobes + " of each wanted)");
            int movers = 2 + pendulums + irons + pressed + robes * 2 + 1 + racks;
            Check(Count<WardrobeMover>() == movers, "E2 " + Count<WardrobeMover>() + " movers in all, " + movers + " wanted");
            int shells = irons + pendulums + racks;
            Check(Count<YardImpact>() == shells, "E2 " + Count<YardImpact>() + " hit shells, " + shells + " wanted (an iron, a pendulum, a rack each)");
            int lamps = 6 + irons + wardrobes + 1;
            Check(Count<VaultCue>() == lamps, "E2 " + Count<VaultCue>() + " cue lamps, " + lamps + " wanted (the shears' six on the walls, the irons, the wardrobes, the gate)");
            Check(Count<CourseCheckpoint>() == R.CheckpointX.Length, "E2 " + Count<CourseCheckpoint>() + " checkpoints, " + R.CheckpointX.Length + " wanted");
            Check(Count<KillVolume>() == 1 && Count<ProgressPath>() == 1 && Count<WardrobeRound>() == 1, "E2 kill volumes " + Count<KillVolume>() + " (1), progress paths " +
                  Count<ProgressPath>() + " (1), rounds " + Count<WardrobeRound>() + " (1)");
            foreach (string name in new[] { N.Doorway, N.Gallery(0), N.Gallery(1), N.Gallery(2), N.Gallery(R.Storeys), N.Clasp, N.Dress, N.MergeFloor, N.Island, N.WestLanding,
                                            N.WestTongue, N.Gate, N.Doors, N.PearlWays, "Start" })
                Check(content.Find(name) != null, "E2 '" + name + "' was not built");
            var path = content.GetComponentInChildren<ProgressPath>(true);
            Check(path != null && path.Count == R.RouteX.Length, "E2 the progress path has " + (path != null ? path.Count : 0) + " points, the Rules " + R.RouteX.Length);
            if (failures.Count == before)
                Pass("E2 " + wardrobes + " wardrobes (" + string.Join(", ", R.WardrobeCount) + " a storey: ladder, roof door, pile) and " + racks + " racks; " + pearls +
                     " pearls on 4 strings and " + pendulums + " pendulums; 2 shear arms (a blade, a cross piece, a shank, a ring of " + R.RingSegments + " parts each); " + cells +
                     " ridge cells (" + pressed + " pressed by an iron) and " + irons + " irons (" + shuttles + " steaming); " + robes + " hangers and robes, 4 brushes and covers; " +
                     Count<YardImpact>() + " hit shells, " + Count<VaultCue>() + " cue lamps, " + R.CheckpointX.Length + " checkpoints and every named floor are there");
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

        // The section checks: every one of them is real at this stage.
        static void E5Sections()
        {
            var notes = new List<string>();
            var found = SectionValidator.Run(section, notes);
            foreach (var n in notes) Log("SectionValidator: " + n);
            foreach (var e in found) Check(false, "E5 SectionValidator: " + e);
            Log("SectionValidator: " + found.Count + " finding(s)");
            if (found.Count == 0) Pass("E5 the section checks find nothing wrong");
        }

        // The silk slide is one surface. Rays straight down along three of its lines, a tenth of a degree apart: every one
        // finds a slide part (no slot between parts), the heights never jump from one ray to the next (no step: the fall
        // alone is under a centimetre there), they stay within SlideNear of the Rules' silk (a part's top is that surface
        // folded once), and the two ends meet the clasp platform and the merge floor.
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
                Check(Mathf.Abs(head - F(R.ClaspY)) < SlideEnd, "E6 the slide's head stands " + head.ToString("0.000", CultureInfo.InvariantCulture) + " at radius " + radius + ", the platform " + R.ClaspY);
                Check(Mathf.Abs(foot - F(R.Ground)) < SlideEnd, "E6 the slide's foot stands " + foot.ToString("0.000", CultureInfo.InvariantCulture) + " at radius " + radius + ", the merge floor " + R.Ground);
            }
            Check(misses == 0, "E6 " + misses + " of " + rays + " rays down the slide find no part (a slot)");
            Check(steps == 0, "E6 " + steps + " step(s) over " + SlideStep + " m between rays a tenth of a degree apart, the worst " + worstStep.ToString("0.000", CultureInfo.InvariantCulture) + " m");
            Check(far == 0, "E6 " + far + " ray(s) find the silk over " + SlideNear + " m from the Rules', the worst " + worstFar.ToString("0.000", CultureInfo.InvariantCulture) + " m");
            if (failures.Count == before)
                Pass("E6 the slide's " + parts + " parts are one surface: " + rays + " rays, no slot, the largest step " + worstStep.ToString("0.000", CultureInfo.InvariantCulture) +
                     " m, within " + worstFar.ToString("0.000", CultureInfo.InvariantCulture) + " m of the Rules' silk, its head level with the platform and its foot with the merge floor");
        }

        // The height (section frame) a ray straight down finds the slide at plan angle `degrees`, `radius` from its centre;
        // NaN if it finds no slide part. The bumpers standing on it are looked through.
        static float SlideHit(double degrees, double radius)
        {
            var from = W(new Vector3(F(R.SlideX(degrees, radius)), F(R.ClaspY) + 3f, F(R.SlideZ(degrees, radius))));
            float found = float.NaN;
            foreach (var hit in Physics.RaycastAll(from, Vector3.down, 14f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.name != N.SlidePart) continue;
                float y = L(hit.point).y;
                if (float.IsNaN(found) || y > found) found = y;
            }
            return found;
        }

        // ------------------------------------------------------------------ E7, E8: the shears, the pearls, the dress

        // How much more gap a finger ring built of flat parts may leave than the Rules' oval, how far apart the rays along a
        // string are and how near the pearls' tops they must find the way.
        const float RingFlat = .06f, WalkStep = .05f, WalkLevel = .04f;

        // The built shears' reach across (section frame x from the screw): the most any solid part of either arm reaches
        // west (negative) and east.
        static void ShearReach(out float west, out float east)
        {
            west = 0f;
            east = 0f;
            foreach (int side in new[] { R.SideWest, R.SideEast })
            {
                var arm = content.Find(N.Blade(side));
                if (arm == null) continue;
                foreach (var filter in arm.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.sharedMesh == null || filter.GetComponent<Collider>() == null) continue;
                    foreach (var corner in filter.sharedMesh.vertices)
                    {
                        float x = L(filter.transform.TransformPoint(corner)).x - F(R.PivotX);
                        west = Mathf.Min(west, x);
                        east = Mathf.Max(east, x);
                    }
                }
            }
        }

        // The shears float (the user, 12-10: held by nothing): no fixed solid stands in a column round the screw from over
        // the dress up to them, or hangs over them up to the roof. Their arms turn about the screw, the west one ShearStack
        // under the east one. Measured on the built arms: laid shut they stand out of reach of both ways (over the longest
        // leap); held open each way's nearest part, a ring on one side and a blade's tip on the other, stands a jump from it
        // (over nothing, under a sprinting jump) - and no part of them touches a pearl.
        static void E7Shears()
        {
            int before = failures.Count, held = 0, touching = 0;
            string what = "", touched = "";
            var screw = new Vector3(F(R.PivotX), F(R.ShearTop), F(R.PivotZ));
            foreach (var span in new[] { new Vector2(F(R.Ground) + .5f, F(R.ShearTop - R.BladeThick) - .05f), new Vector2(F(R.ShearTop) + .2f, F(R.ShellTop) - .2f) })
            {
                var centre = W(new Vector3(screw.x, (span.x + span.y) * .5f, screw.z));
                foreach (var c in Physics.OverlapBox(centre, new Vector3(1.5f, (span.y - span.x) * .5f, 1.5f), frame.rotation, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (c.attachedRigidbody != null || !c.transform.IsChildOf(content)) continue;
                    held++;
                    if (what.Length == 0) what = c.name;
                }
            }
            Check(held == 0, "E7 " + held + " fixed solid(s) stand under the shears' screw or hang over it, the first: '" + what + "'");
            var arms = new[] { content.Find(N.Blade(R.SideWest)), content.Find(N.Blade(R.SideEast)) };
            if (arms[0] == null || arms[1] == null) { Check(false, "E7 an arm of the shears was not built"); return; }
            for (int i = 0; i < 2; i++)
            {
                var want = screw - (i == 0 ? Vector3.up * F(R.ShearStack) : Vector3.zero);
                Check((L(arms[i].position) - want).magnitude < .005f, "E7 " + arms[i].name + " turns about " + Fmt(L(arms[i].position)) + ", the Rules say " + Fmt(want));
            }
            var rest = arms.Select(a => a.localRotation).ToArray();
            float shutWest, shutEast, openWest, openEast;
            try
            {
                ShearReach(out shutWest, out shutEast);
                for (int i = 0; i < 2; i++) arms[i].localRotation = rest[i] * Quaternion.AngleAxis((i == 0 ? R.SideWest : R.SideEast) * F(R.ShearOpen), Vector3.up);
                Physics.SyncTransforms();
                ShearReach(out openWest, out openEast);
                var pearls = content.GetComponentsInChildren<Collider>(true).Where(c => c.name == N.PearlBody).ToList();
                foreach (var arm in arms)
                    foreach (var part in arm.GetComponentsInChildren<Collider>(true))
                    {
                        if (part.isTrigger) continue;
                        foreach (var pearl in pearls)
                        {
                            if (!part.bounds.Intersects(pearl.bounds)) continue;
                            if (!Physics.ComputePenetration(part, part.transform.position, part.transform.rotation, pearl, pearl.transform.position, pearl.transform.rotation, out _, out _))
                                continue;
                            touching++;
                            if (touched.Length == 0) touched = part.name + " and " + pearl.transform.parent.name;
                        }
                    }
            }
            finally
            {
                for (int i = 0; i < 2; i++) arms[i].localRotation = rest[i];
                Physics.SyncTransforms();
            }
            float edge = F(R.WayEdge), shutGap = Mathf.Min(edge - shutEast, edge + shutWest), openGap = Mathf.Min(edge - openEast, edge + openWest);
            float shutWant = F(R.ShearGap(0)), openWant = F(R.ShearGap(R.ShearOpen)), leap = F(R.LongestLeap), sprint = F(R.SprintLeap);
            Check(shutGap > shutWant - .01f && shutGap < shutWant + RingFlat, "E7 laid shut the shears stand " + D(shutGap) + " m from the nearer way, the Rules say " + D(shutWant));
            Check(openGap > openWant - .01f && openGap < openWant + RingFlat, "E7 held open the shears stand " + D(openGap) + " m from the nearer way, the Rules say " + D(openWant));
            Check(shutGap > leap, "E7 laid shut the shears stand " + D(shutGap) + " m from a way: the longest leap (" + D(leap) + " m) reaches them");
            Check(openGap > 0f && openGap < sprint, "E7 held open the shears stand " + D(Mathf.Min(edge - openEast, edge + openWest)) + " m from a way: a jump wants more than 0 and under " + D(sprint) + " m");
            Check(Mathf.Abs((edge - openEast) - (edge + openWest)) < RingFlat, "E7 held open the shears stand " + D(edge - openEast) + " m from the east way and " + D(edge + openWest) +
                  " m from the west one: not alike");
            Check(touching == 0, "E7 held open " + touching + " part(s) of the shears overlap a pearl, the first: " + touched);
            if (failures.Count == before)
                Pass("E7 the shears float: nothing fixed stands under their screw or hangs over it; laid shut they stand " + D(shutGap) + " m from the ways (over the longest leap, " +
                     D(leap) + " m), held open " + R.ShearOpen + " degrees " + D(edge + openWest) + " m from the west way and " + D(edge - openEast) + " m from the east one (a jump, under " +
                     D(sprint) + " m) and touch no pearl");
        }

        // The pearl ways, the pendulums over them, the dress under them.
        static void E8Pearls()
        {
            int before = failures.Count, placed = 0;
            float rise = F(R.PearlFlatRise), way = F(R.WayY);
            // Every pearl on its string, its root the ball's middle, its flat top at WayY.
            for (int w = 0; w < 2; w++)
                for (int s = 0; s < 2; s++)
                    for (int p = 0; p < R.PearlsPerStrand; p++)
                    {
                        var root = content.Find(N.Pearl(w, s, p));
                        if (root == null) { Check(false, "E8 no " + N.Pearl(w, s, p)); continue; }
                        var want = new Vector3(F(R.StrandX(w, s)), way - rise, F(R.PearlZs[p]));
                        Check((L(root.position) - want).magnitude < .005f, "E8 " + root.name + " stands at " + Fmt(L(root.position)) + ", the Rules say " + Fmt(want));
                        placed++;
                    }
            // Along each string from the top gallery to the clasp platform, rays straight down every WalkStep (from under the
            // pendulums' bobs): the way is the pearls' tops at WayY with a hair between two pearls of a run, and a jump of
            // RunGap between runs - PearlRuns.Length - 1 of them.
            string walks = "";
            for (int w = 0; w < 2; w++)
                for (int s = 0; s < 2; s++)
                {
                    float x = F(R.StrandX(w, s)), run = 0f, hair = 0f, worstJump = 0f;
                    int jumps = 0;
                    for (float z = F(R.NeckZ0) - .5f; z <= F(R.NeckZ1) + .5f; z += WalkStep)
                    {
                        float top = Down(new Vector3(x, way + .25f, z));
                        if (!(Mathf.Abs(top - way) <= WalkLevel)) { run += WalkStep; continue; }
                        if (run > .5f)
                        {
                            jumps++;
                            worstJump = Mathf.Max(worstJump, Mathf.Abs(run - F(R.RunGap)));
                        }
                        else hair = Mathf.Max(hair, run);
                        run = 0f;
                    }
                    Check(jumps == R.PearlRuns.Length - 1 && worstJump <= 2f * WalkStep, "E8 along string " + w + "-" + s + " the way has " + jumps + " jumps (" + (R.PearlRuns.Length - 1) +
                          " wanted), the worst " + D(worstJump) + " m off the Rules' " + R.RunGap);
                    Check(hair <= F(R.PearlPitch - R.PearlFlat) + 2f * WalkStep, "E8 along string " + w + "-" + s + " a gap of " + D(hair) + " m between two pearls of a run");
                    walks += (walks.Length > 0 ? ", " : "") + jumps;
                }
            // The pendulums: each hangs from its pivot, its bob straight under it, its rim PendulumClear over the pearls' tops.
            for (int w = 0; w < 2; w++)
                for (int i = 0; i < R.PendulumCount; i++)
                {
                    var root = content.Find(N.Pendulum(w, i));
                    var bob = root != null ? root.Find(N.BobBody) : null;
                    if (bob == null) { Check(false, "E8 no " + N.Pendulum(w, i) + " with its " + N.BobBody); continue; }
                    var pivot = new Vector3(F(R.PendulumPivotX(w, i)), F(R.PendulumPivotY(i)), F(R.PendulumPivotZ(i)));
                    Check((L(root.position) - pivot).magnitude < .01f, "E8 " + root.name + " hangs from " + Fmt(L(root.position)) + ", the Rules say " + Fmt(pivot));
                    Vector3 hangs = L(bob.position), size = bob.GetComponent<Collider>() != null ? bob.GetComponent<Collider>().bounds.size : Vector3.zero;
                    float over = hangs.y - F(R.PendulumDisc / 2) - way;
                    Check(Mathf.Abs(over - F(R.PendulumClear)) < .01f && Mathf.Abs(hangs.x - pivot.x) < .01f && Mathf.Abs(hangs.z - pivot.z) < .01f,
                          "E8 " + root.name + "'s bob hangs at " + Fmt(hangs) + ", its rim " + D(over) + " m over the pearls' tops (" + R.PendulumClear + " wanted, straight under the pivot)");
                    Check(Mathf.Abs(size.x - F(R.PendulumDisc)) < .1f && Mathf.Abs(size.y - F(R.PendulumDisc)) < .1f && Mathf.Abs(size.z - F(R.PendulumThick)) < .02f,
                          "E8 " + root.name + "'s bob is " + Fmt(size) + " (" + R.PendulumDisc + " across and " + R.PendulumThick + " thick wanted)");
                }
            // The dress: every wrinkle's cell stands RidgeTall over it, and between the rows lies the dress itself.
            int ridges = 0, flat = 0;
            for (int r = 0; r < R.RidgeRows; r++)
                for (int c = 0; c < R.RidgeCols; c++)
                {
                    if (Mathf.Abs(Down(new Vector3(F(R.RidgeX(c)), F(R.Ground) + 1.2f, F(R.RidgeZ(r)))) - F(R.Ground + R.RidgeTall)) < .01f) ridges++;
                    if (Mathf.Abs(Down(new Vector3(F(R.RidgeX(c)), F(R.Ground) + 1.2f, F(R.RidgeZ(r) + R.RidgePitch / 2))) - F(R.Ground)) < .01f) flat++;
                }
            int cells = R.RidgeRows * R.RidgeCols;
            Check(ridges == cells && flat == cells, "E8 " + ridges + " of " + cells + " rays find a wrinkle's top " + R.RidgeTall + " m up, and " + flat + " of " + cells +
                  " find the dress between the rows");
            // Its north end: a ray north at a pawn's chest from 2 m inside the dress gets out through its way off, and
            // everywhere east of it stops at a wall (the dress's own, or the hall's east of it) within those 2 m.
            int through = 0, stopped = 0, outs = 0, walls = 0;
            float chest = F(R.Ground + R.PawnChest), from = F(R.DressZ1) - 2f;
            for (float x = F(R.DressExitX0) + .5f; x <= F(R.DressX1) - .5f; x += .5f)
            {
                float go = Into(new Vector3(x, chest, from));
                if (x < F(R.DressExitX1) - .3f) { outs++; if (go > 3f) through++; }
                else if (x > F(R.DressExitX1) + .3f) { walls++; if (go < 2.05f) stopped++; }
            }
            Check(through == outs && stopped == walls, "E8 the dress's north end: " + through + " of " + outs + " rays get out through its way off, " + stopped + " of " + walls +
                  " stop at its wall");
            if (failures.Count == before)
                Pass("E8 " + placed + " pearls stand on their strings with their tops at " + R.WayY + "; along each string the way jumps " + walks + " times, " + R.RunGap +
                     " m each; the " + 2 * R.PendulumCount + " pendulums hang from the Rules' pivots, their bobs' rims " + R.PendulumClear + " m over the pearls; the dress's " + cells +
                     " cells stand " + R.RidgeTall + " m up, and its one way off is open and the rest of its north end walled");
        }

        // The height (section frame) a ray straight down from `from` (section frame) stops at.
        static float Down(Vector3 from) => Physics.Raycast(W(from), frame.TransformDirection(Vector3.down), out var hit, 30f, ~0, QueryTriggerInteraction.Ignore) ? L(hit.point).y : float.NaN;

        // How far a ray north from `from` (section frame) goes before it stops.
        static float Into(Vector3 from) =>
            Physics.Raycast(W(from), frame.TransformDirection(Vector3.forward), out var hit, 30f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : float.PositiveInfinity;

        // ------------------------------------------------------------------ Play

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Wardrobe (Play)", false, 210)]
        public static void RunPlayMenu() => RunPlayBatch();

        public static void RunPlayBatch()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Header("Play", "the wardrobe alone in Play Mode at " + Fmt(PlayEntry) + ", seed " + PlaySeed + ", the clock frozen at chosen times: P1 every body kinematic, " +
                   "P3-P8 the movers' poses against RoyalWardrobeRules (P3 with the gap the shears leave to the ways, measured on the built arms), P10 three wardrobes judged by hand " +
                   "and back as they were, P11 every hit and the pearls' shake and stumble tried on a stand-in body, P9 no error logged, and pictures.\nNot a play test with people and not online.");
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
                        doorsAt = Time.time;   // the doors' phases run on the game's time
                        phase = 4;
                        return;
                    case 4:
                        if (Time.time - doorsAt < DoorsWait) return;
                        DoorsJudged();
                        phase = 5;
                        return;
                    case 5:
                        if (Time.time - doorsAt < ResetWait) return;
                        DoorsBack();
                        phase = 6;
                        return;
                    case 6:
                        PlanTrials();
                        trialIndex = 0; trialStage = 0; trialsPassed = 0;
                        YardKit.HitGiven += OnTrialHit;
                        phase = 7;
                        return;
                    case 7:
                        if (!RunTrials()) return;
                        YardKit.HitGiven -= OnTrialHit;
                        if (trialsPassed == trials.Count) Pass("P11 all " + trials.Count + " trials found the stand-in body as the Rules say (the list above)");
                        phase = 8;
                        return;
                    case 8:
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
                if (renderer.name.StartsWith("RW roof", StringComparison.Ordinal)) renderer.enabled = false;
                else if (renderer.name.StartsWith("RW wall", StringComparison.Ordinal) || renderer.name.Contains("lintel"))
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            Log("Placed at " + Fmt(PlayEntry) + ", slot " + Slot + ", seed " + PlaySeed + ", the round's start " + StartLead + " s before T0");
        }

        // P1: every body of the wardrobe is kinematic (the movers', the pearls', the roof doors' and the piles'), and the
        // round's seed has reached the wardrobe.
        static void Kinematic()
        {
            int bodies = 0, loose = 0;
            foreach (var body in content.GetComponentsInChildren<Rigidbody>(true))
            {
                bodies++;
                if (!body.isKinematic) loose++;
            }
            Check(loose == 0, "P1 " + loose + " of " + bodies + " bodies are not kinematic");
            var round = content.GetComponent<WardrobeRound>();
            Check(round != null && round.Seed == PlaySeed, "P1 the wardrobe's seed is " + (round != null ? round.Seed : -1) + ", the round's " + PlaySeed);
            if (loose == 0 && round != null && round.Seed == PlaySeed) Pass("P1 all " + bodies + " bodies are kinematic; the round's seed " + PlaySeed + " reached the wardrobe");
        }

        static void Plan()
        {
            // The shears laid shut, then held open; the first pendulums swung their furthest toward the middle; the irons a
            // little later (cells pressed behind them); the north part a moment after.
            double shut = Or(Next(T0, .05, R.ShearCycle, t => R.ShearAngle(t) <= 0 && R.ShearAngle(t + .5) <= 0), T0 + .2);
            double open = Or(Next(shut, .05, R.ShearCycle, t => R.ShearAngle(t) >= R.ShearOpen && R.ShearAngle(t + .4) >= R.ShearOpen), shut + 6);
            double swung = Or(Next(open + .1, .02, 2 * R.PendulumPeriod[0], t => R.PendulumAngle(0, t) > .95 * R.PendulumAmplitude), open + 2);
            double pressed = swung + 3.1, north = pressed + 1.3;
            float top = F(R.TopY), way = F(R.WayY), pz = F(R.PivotZ), z0 = F(R.NeckZ0), mid = F(R.WayMiddle);
            shots = new[]
            {
                new Shot { At = shut, What = "the shears laid shut", Pictures = () =>
                {
                    Top("01_top_whole_hall");
                    Picture("02_terraces_from_the_doorway", new Vector3(0f, 5.5f, 1.2f), new Vector3(0f, 4.6f, 14f), 72f);
                    Picture("03_doorway_at_pawn_height", new Vector3(0f, 1.6f, 1.5f), new Vector3(0f, 2.2f, 9f), 66f);
                    Picture("04_pearl_ways_from_the_top_gallery", new Vector3(0f, top + 2.4f, F(R.TopZ0) + .4f), new Vector3(0f, way - 1.5f, pz + 4f), 78f);
                    Picture("05_shears_shut_from_above", new Vector3(0f, 24f, pz - 9f), new Vector3(0f, way, pz + 1f), 60f);
                } },
                new Shot { At = open, What = "the shears held open", Pictures = () =>
                {
                    Picture("06_shears_open_from_above", new Vector3(0f, 24f, pz - 9f), new Vector3(0f, way, pz + 1f), 60f);
                    Picture("07_shears_open_from_the_west_way", new Vector3(F(R.StrandX(0, 0)), way + 1.6f, F(R.RingCrossZ) - 3.5f), new Vector3(0f, way - .5f, F(R.RingCrossZ) + 2f), 72f);
                    Picture("08_shears_open_from_the_east_way", new Vector3(F(R.StrandX(1, 0)), way + 1.6f, F(R.TipCrossZ) - 4f), new Vector3(0f, way - .5f, F(R.TipCrossZ)), 72f);
                } },
                new Shot { At = swung, What = "the first pendulums swung toward the middle", Pictures = () =>
                {
                    Picture("09_west_way_from_the_top_gallery", new Vector3(-mid, way + 1.8f, z0 - 1.2f), new Vector3(-mid, way + .5f, z0 + 14f), 70f);
                    Picture("10_pendulums_from_the_middle", new Vector3(0f, way + 4f, z0 + .5f), new Vector3(-F(R.PendulumAside), way + 3f, F(R.PendulumZ[0]) + 3f), 70f);
                    Picture("11_pearl_ways_from_the_clasp", new Vector3(0f, way + 2.4f, F(R.ClaspZ1) - .4f), new Vector3(0f, way - 1f, pz), 78f);
                } },
                new Shot { At = pressed, What = "the irons on the dress", Pictures = () =>
                {
                    Picture("12_dress_from_above", new Vector3(0f, 24f, 10f), new Vector3(0f, 0f, 36f), 75f);
                    Picture("13_dress_at_pawn_height", new Vector3(-9.6f, 1.5f, 18f), new Vector3(-9.6f, .5f, 36f), 70f);
                    Picture("14_dress_way_off_and_its_iron", new Vector3(-4f, 3.8f, 43f), new Vector3(-11f, .5f, 55f), 66f);
                } },
                new Shot { At = north, What = "the slide, the merge floor and the robe rails", Pictures = () =>
                {
                    Picture("15_slide_from_the_clasp", new Vector3(-1.5f, way + 1.9f, F(R.ClaspZ0) + 1f), new Vector3(-8f, 1.5f, F(R.SlideFootZ)), 72f);
                    Picture("16_merge_from_the_dress_way_off", new Vector3(-11f, 1.6f, 55f), new Vector3(-18f, 1.6f, 64f), 72f);
                    // From high in the north part itself (its south wall stands at z 56: an eye south of it saw that wall), over both rails.
                    Picture("17_robe_rails_from_above", new Vector3(-30f, 27f, 58f), new Vector3(-30f, 0f, 65.5f), 62f);
                    Picture("18_hand_over_from_the_island", new Vector3(F(R.MidX1) - .5f, F(R.MidY) + 1.5f, F(R.MidZ0) + .6f), new Vector3(-34f, F(R.MidY) + 2.5f, F(R.RailZ) + 1f), 72f);
                    Picture("19_west_landing_and_the_gate", new Vector3(-38f, F(R.WestY) + 3.5f, 57.5f), new Vector3(F(R.GateX), F(R.WestY) + 2f, F(R.GateZ)), 66f);
                } },
            };
        }

        // `value`, or `fallback` when the Rules never bring the moment asked for.
        static double Or(double value, double fallback) => double.IsNaN(value) ? fallback : value;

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

        // P3-P8: at a frozen time every mover stands where the Rules say.
        static void Poses(double t, string what)
        {
            int before = failures.Count, read = 0;
            Physics.SyncTransforms();
            // P3: the shears' two arms about the screw, and the gap they leave to each way, measured on the built arms.
            double angle = R.ShearAngle(t);
            foreach (int side in new[] { R.SideWest, R.SideEast })
            {
                var blade = content.Find(N.Blade(side));
                if (blade == null) { Check(false, "P3 no " + N.Blade(side)); continue; }
                float yaw = Mathf.DeltaAngle(0f, (Quaternion.Inverse(frame.rotation) * blade.rotation).eulerAngles.y), want = side * F(angle);
                Check(Mathf.Abs(Mathf.DeltaAngle(yaw, want)) < .05f, "P3 " + blade.name + " stands open " + yaw.ToString("0.00", CultureInfo.InvariantCulture) + " degrees, the Rules say " +
                      want.ToString("0.00", CultureInfo.InvariantCulture) + " (" + Clock(t) + ")");
                Near("P3 " + blade.name + "'s screw", L(blade.position), new Vector3(F(R.PivotX), F(R.ShearTop) - (side == R.SideWest ? F(R.ShearStack) : 0f), F(R.PivotZ)), t);
                read++;
            }
            ShearReach(out float west, out float east);
            float edge = F(R.WayEdge), gap = Mathf.Min(edge - east, edge + west), gapWant = F(R.ShearGap(angle));
            Check(gap > gapWant - .02f && gap < gapWant + RingFlat, "P3 the shears stand " + D(gap) + " m from the nearer way, the Rules say " + D(gapWant) + " (" + Clock(t) + ")");
            if (angle >= R.ShearOpen - 1e-6)
            {
                Check(gap > 0f && gap < F(R.SprintLeap), "P3 held open, the shears stand " + D(gap) + " m from a way: not a jump (under " + D(F(R.SprintLeap)) + " m)");
                if (gap > 0f && gap < F(R.SprintLeap)) Pass("P3 held open " + R.ShearOpen + " degrees, the built shears stand " + D(edge + west) + " m from the west way and " + D(edge - east) + " m from the east one: a jump either way");
            }
            else if (angle <= 0)
            {
                Check(gap > F(R.LongestLeap), "P3 laid shut, the shears stand " + D(gap) + " m from a way: within the longest leap (" + D(F(R.LongestLeap)) + " m)");
                if (gap > F(R.LongestLeap)) Pass("P3 laid shut, the built shears stand " + D(gap) + " m from the ways: out of reach");
            }
            // P4: the pendulums - each root at its pivot, turned so that its bob hangs where the Rules say.
            for (int w = 0; w < 2; w++)
                for (int i = 0; i < R.PendulumCount; i++)
                {
                    var root = content.Find(N.Pendulum(w, i));
                    var bob = root != null ? root.Find(N.BobBody) : null;
                    if (bob == null) { Check(false, "P4 no " + N.Pendulum(w, i) + " with its " + N.BobBody); continue; }
                    Near("P4 " + root.name + "'s pivot", L(root.position), new Vector3(F(R.PendulumPivotX(w, i)), F(R.PendulumPivotY(i)), F(R.PendulumPivotZ(i))), t);
                    Near("P4 " + root.name + "'s bob", L(bob.position), new Vector3(F(R.PendulumBobX(w, i, t)), F(R.PendulumBobY(i, t)), F(R.PendulumPivotZ(i))), t);
                    read++;
                }
            // P5: the irons - where, which way they face, and the shuttles' steam.
            for (int i = 0; i < R.IronCount; i++)
            {
                var iron = content.Find(N.Iron(i));
                if (iron == null) { Check(false, "P5 no " + N.Iron(i)); continue; }
                Near("P5 " + iron.name, L(iron.position), new Vector3(F(R.IronXAt(i, t)), F(R.Ground), F(R.IronZAt(i, t))), t);
                float yaw = (Quaternion.Inverse(frame.rotation) * iron.rotation).eulerAngles.y;
                Check(Mathf.Abs(Mathf.DeltaAngle(yaw, F(R.IronYaw(i, t)))) < .2f, "P5 " + iron.name + " faces " + yaw.ToString("0.0", CultureInfo.InvariantCulture) + " degrees, the Rules say " +
                      R.IronYaw(i, t).ToString("0.0", CultureInfo.InvariantCulture) + " (" + Clock(t) + ")");
                var steam = iron.GetComponentInChildren<WardrobeSteam>(true);
                if (R.IronSlide[i] > 0) Check(steam != null && steam.Steaming == R.IronSteaming(i, t), "P5 " + iron.name + "'s steam does not follow the Rules (" + Clock(t) + ")");
                read++;
            }
            int away = 0;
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
            // P7: the dress's wrinkles - each moving cell as high as the irons have left it.
            int flat = 0;
            for (int r = 0; r < R.RidgeRows; r++)
                for (int c = 0; c < R.RidgeCols; c++)
                {
                    if (R.RidgePasses(r, c) == 0) continue;
                    var cell = content.Find(N.Ridge(r, c));
                    if (cell == null) { Check(false, "P7 no " + N.Ridge(r, c)); continue; }
                    if (R.RidgeFlat(r, c, t) > .99) flat++;
                    Near("P7 " + cell.name, L(cell.position), new Vector3(F(R.RidgeX(c)), F(R.RidgeTop(r, c, t) - R.RidgeTall), F(R.RidgeZ(r))), t);
                    read++;
                }
            // P8: the pearls at rest on their strings (nobody has landed), and the racks on their galleries' front strips.
            for (int w = 0; w < 2; w++)
                for (int s = 0; s < 2; s++)
                    for (int p = 0; p < R.PearlsPerStrand; p++)
                    {
                        var pearl = content.Find(N.Pearl(w, s, p));
                        if (pearl == null) { Check(false, "P8 no " + N.Pearl(w, s, p)); continue; }
                        Near("P8 " + pearl.name, L(pearl.position), new Vector3(F(R.StrandX(w, s)), F(R.WayY - R.PearlFlatRise), F(R.PearlZs[p])), t);
                        read++;
                    }
            for (int g = 0; g < R.Storeys; g++)
            {
                var rack = content.Find(N.Rack(g));
                if (rack == null) { Check(false, "P8 no " + N.Rack(g)); continue; }
                Near("P8 " + rack.name, L(rack.position), new Vector3(F(R.RackX(g, t)), F(R.GalleryY(g)), F(R.GalleryZ0(g) + R.RackStrip / 2)), t);
                read++;
            }
            if (failures.Count == before)
                Pass("P3-P8 " + read + " movers and pearls stand where the Rules say at " + Clock(t) + " (" + what + "): shears open " + angle.ToString("0.0", CultureInfo.InvariantCulture) +
                     " degrees (" + D(gap) + " m from the nearer way), irons at (" + R.IronXAt(0, t).ToString("0.0", CultureInfo.InvariantCulture) + ", " +
                     R.IronZAt(0, t).ToString("0.0", CultureInfo.InvariantCulture) + ") .. (" + R.IronXAt(3, t).ToString("0.0", CultureInfo.InvariantCulture) + ", " +
                     R.IronZAt(3, t).ToString("0.0", CultureInfo.InvariantCulture) + "), " + flat + " wrinkle cells pressed flat; " + away + " robes put away, the travelling brush " +
                     R.Brush2Bottom(t).ToString("0.00", CultureInfo.InvariantCulture) + " m up");
        }

        // ------------------------------------------------------------------ P10, the wardrobes

        static WardrobeDoors doors;
        static int trueLow, falseLow, trueNext;
        static Quaternion trueLid, falseLid;
        static Vector3 truePile, falsePile;

        static Transform Part(Func<int, int, string> name, int index) => content.Find(name(R.WardrobeStorey(index), R.WardrobeSlot(index)));

        // The first wardrobe of a storey that is (or is not) true for the play seed.
        static int First(int storey, bool truth)
        {
            for (int slot = 0; slot < R.WardrobeCount[storey]; slot++)
                if (R.TrueWardrobe(storey, slot, PlaySeed) == truth) return R.WardrobeIndex(storey, slot);
            return -1;
        }

        // Nobody climbs in this run, so the check judges three wardrobes itself: a true and a false one of the lowest storey,
        // and a true one of the next. Before that: which are true is the Rules' (the round's seed), and all are at rest.
        static void Doors()
        {
            doors = content.GetComponentInChildren<WardrobeDoors>(true);
            if (doors == null) { Check(false, "P10 no WardrobeDoors"); return; }
            int before = failures.Count;
            for (int i = 0; i < R.WardrobeTotal; i++)
            {
                int k = R.WardrobeStorey(i), s = R.WardrobeSlot(i);
                Check(doors.True(i) == R.TrueWardrobe(k, s, PlaySeed), "P10 wardrobe " + (k + 1) + "-" + (s + 1) + " is not true as the Rules say (seed " + PlaySeed + ")");
                Check(doors.Phase(i) == R.DoorRest, "P10 wardrobe " + (k + 1) + "-" + (s + 1) + " is judged before anyone climbed");
            }
            trueLow = First(0, true);
            falseLow = First(0, false);
            trueNext = First(1, true);
            if (trueLow < 0 || falseLow < 0 || trueNext < 0) { Check(false, "P10 the lowest storey lacks a true or a false wardrobe, or the next one a true one"); return; }
            trueLid = Part(N.Lid, trueLow).rotation;
            falseLid = Part(N.Lid, falseLow).rotation;
            truePile = Part(N.Pile, trueLow).position;
            falsePile = Part(N.Pile, falseLow).position;
            doors.Judge(trueLow);
            doors.Judge(falseLow);
            doors.Judge(trueNext);
            if (failures.Count == before) Pass("P10 before anyone climbs every wardrobe is at rest and the true ones are the Rules' for seed " + PlaySeed);
        }

        static string Name(int index) => (R.WardrobeStorey(index) + 1) + "-" + (R.WardrobeSlot(index) + 1);

        // DoorsWait later: the true wardrobes' roof doors stand open, the false one's pile fills it to the doorway, nothing
        // else moved, the lamps say so, the state fits its bytes - and pictures.
        static void DoorsJudged()
        {
            if (doors == null) return;
            int before = failures.Count;
            Physics.SyncTransforms();
            Check(doors.Open(trueLow) && doors.Spilling(falseLow) && doors.Open(trueNext) && doors.Opened == 2 && doors.Spills == 1,
                  "P10 after judging three wardrobes: opened " + doors.Opened + " (2), spills " + doors.Spills + " (1)");
            Check(doors.Lamp(trueLow) == R.Cue.Go && doors.Lamp(falseLow) == R.Cue.Stop && doors.Lamp(trueNext) == R.Cue.Go,
                  "P10 the lamps show " + doors.Lamp(trueLow) + ", " + doors.Lamp(falseLow) + ", " + doors.Lamp(trueNext) + " (Go, Stop, Go wanted)");
            int dark = 0;
            for (int i = 0; i < R.WardrobeTotal; i++)
                if (i != trueLow && i != falseLow && i != trueNext && doors.Lamp(i) != R.Cue.Off) dark++;
            Check(dark == 0, "P10 " + dark + " wardrobe(s) nobody judged show a lit lamp");
            float swung = Quaternion.Angle(trueLid, Part(N.Lid, trueLow).rotation);
            Check(Mathf.Abs(swung - F(R.LidOpen)) < 1f, "P10 the true wardrobe's roof door has swung " + swung.ToString("0.0", CultureInfo.InvariantCulture) + " degrees, " + R.LidOpen + " wanted");
            Vector3 came = L(Part(N.Pile, falseLow).position) - L(falsePile);
            Check((came - Vector3.back * F(R.WardrobeIn)).magnitude < .02f, "P10 the false wardrobe's pile came " + Fmt(came) + ", " + R.WardrobeIn + " m toward the doorway wanted");
            Check(Quaternion.Angle(falseLid, Part(N.Lid, falseLow).rotation) < .1f && (Part(N.Pile, trueLow).position - truePile).magnitude < .01f,
                  "P10 the false wardrobe's roof door or the true one's pile moved");
            // Down through the two roof doors' openings: the open one lets a ray through to the wardrobe's floor, the shut
            // one stops it at the gallery's height. Into the two doorways at a pawn's chest: the spilled one stops a ray at
            // the doorway, the open one at the ladder.
            float y0 = F(R.GalleryY(0)), y1 = F(R.GalleryY(1)), z = F(R.StoreyFrontZ(0) + R.WardrobeIn - R.LadderThick - (R.HatchDeep - R.LadderThick) / 2);
            float tx = F(R.WardrobeX[0][R.WardrobeSlot(trueLow)]), fx = F(R.WardrobeX[0][R.WardrobeSlot(falseLow)]);
            float open = Down(new Vector3(tx, y1 + 1f, z)), shut = Down(new Vector3(fx, y1 + 1f, z));
            Check(Mathf.Abs(open - y0) < .05f, "P10 a ray down the open roof door stops at " + D(open) + ", the wardrobe's floor " + y0 + " wanted");
            Check(Mathf.Abs(shut - y1) < .05f, "P10 a ray down the shut roof door stops at " + D(shut) + ", the gallery " + y1 + " wanted");
            float chest = y0 + F(R.PawnChest), front = F(R.StoreyFrontZ(0));
            float blocked = Into(new Vector3(fx, chest, front - 1f)), free = Into(new Vector3(tx, chest, front - 1f));
            Check(blocked < 1.3f, "P10 the false wardrobe's doorway is not blocked: a ray goes " + D(blocked) + " m in from 1 m before it");
            Check(Mathf.Abs(free - (1f + F(R.WardrobeIn - R.LadderThick))) < .05f, "P10 a ray into the true wardrobe goes " + D(free) + " m, to its ladder " +
                  (1 + R.WardrobeIn - R.LadderThick) + " wanted");
            // The state as the host would send it: a byte a wardrobe, the judged ones open about DoorsWait, the others 0.
            var bytes = new byte[R.WardrobeTotal];
            var block = new ChessFight.Network.NetBlock(bytes, 0, bytes.Length);
            doors.WriteNet(ref block);
            int want = R.DoorCode(R.DoorOpen, DoorsWait), odd = 0;
            for (int i = 0; i < bytes.Length; i++)
            {
                bool judged = i == trueLow || i == falseLow || i == trueNext;
                if (judged ? R.DoorPhase(bytes[i]) != R.DoorOpen || Mathf.Abs((bytes[i] & R.DoorTenthsCap) - (want & R.DoorTenthsCap)) > 2 : bytes[i] != 0) odd++;
            }
            Check(block.Written == R.WardrobeTotal && odd == 0, "P10 the wardrobes' state is " + BitConverter.ToString(bytes) + " (" + block.Written + " bytes)");
            if (failures.Count == before)
                Pass("P10 judged by hand: wardrobe " + Name(trueLow) + " (true) opened its roof door " + swung.ToString("0", CultureInfo.InvariantCulture) + " degrees under a green lamp, " +
                     Name(falseLow) + " (false) filled with its hat boxes under a red one, " + Name(trueNext) + " (true) opened; nothing else moved or lit; state " + BitConverter.ToString(bytes));
            Picture("20_terraces_judged", new Vector3(0f, 5.5f, 1.2f), new Vector3(0f, 3f, 12f), 72f);
            Picture("21_true_wardrobe_from_its_doorway", new Vector3(tx - 1.2f, y0 + 1.1f, front - 1.6f), new Vector3(tx, y0 + 1.6f, front + 2f), 70f);
            Picture("22_false_wardrobe_spilled", new Vector3(fx + 1.2f, y0 + 1.1f, front - 1.8f), new Vector3(fx, y0 + 1f, front + 1f), 70f);
            Picture("23_terraces_from_above", new Vector3(14f, 22f, 2f), new Vector3(0f, 4f, 13f), 60f);
        }

        // ResetWait after judging: every judged wardrobe is back as it was - roof doors shut, the pile behind its wall, all at
        // rest and sent as 0 - and the false one, climbed again, spills again (it stays false).
        static void DoorsBack()
        {
            if (doors == null) return;
            int before = failures.Count;
            Physics.SyncTransforms();
            Check(doors.Phase(trueLow) == R.DoorRest && doors.Phase(falseLow) == R.DoorRest && doors.Phase(trueNext) == R.DoorRest,
                  "P10 " + ResetWait.ToString("0.0", CultureInfo.InvariantCulture) + " s after judging the phases are " + doors.Phase(trueLow) + ", " + doors.Phase(falseLow) + ", " +
                  doors.Phase(trueNext) + " (all at rest wanted)");
            Check(Quaternion.Angle(trueLid, Part(N.Lid, trueLow).rotation) < .5f, "P10 the true wardrobe's roof door is not shut again (" +
                  Quaternion.Angle(trueLid, Part(N.Lid, trueLow).rotation).ToString("0.0", CultureInfo.InvariantCulture) + " degrees)");
            Check((Part(N.Pile, falseLow).position - falsePile).magnitude < .01f, "P10 the false wardrobe's pile is not back behind its wall (" +
                  D((Part(N.Pile, falseLow).position - falsePile).magnitude) + " m off)");
            var bytes = new byte[R.WardrobeTotal];
            var block = new ChessFight.Network.NetBlock(bytes, 0, bytes.Length);
            doors.WriteNet(ref block);
            Check(bytes.All(b => b == 0), "P10 the wardrobes' state at rest is " + BitConverter.ToString(bytes) + " (all 0 wanted)");
            doors.Judge(falseLow);
            doors.Judge(trueLow);
            Check(doors.Spills == 2 && doors.Spilling(falseLow) && doors.Opened == 3 && doors.Open(trueLow), "P10 judged again: spills " + doors.Spills + " (2), opened " + doors.Opened + " (3)");
            if (failures.Count == before)
                Pass("P10 " + ResetWait.ToString("0.0", CultureInfo.InvariantCulture) + " s after judging every wardrobe is back as it was (roof doors shut, the pile behind its wall, " +
                     "state all 0); climbed again, the false one spills again and the true one opens again");
        }

        // ------------------------------------------------------------------ P11, the trials on a stand-in body

        // A stand-in character for the trials: one upright capsule, its middle where a pawn's hips are, that the wardrobe's
        // hits find as a character (an ICharacterDriver with an IHitReceiver) and that takes them as a pawn does - a push is
        // a change of speed, a drop lets go of the wall. Holding: kinematic, as RagdollPawn.ApplyClimbPose makes a climber
        // (which is why a WardrobeBrush or the WardrobeDoors, not a YardImpact, reaches it). It can be staggered
        // (IStatusReceiver: a shaking pearl's stumble) and reports its hips' speed (IMiniGamePawn: how WardrobePearls sees a
        // landing; nothing else of that interface means anything on a capsule). The vault's checks' Probe, kept small. Not a
        // ragdoll: it never steps, stands up or grips - what a hit FEELS like only a person can tell.
        sealed class Probe : MonoBehaviour, ICharacterDriver, IHitReceiver, IMiniGamePawn, IStatusReceiver
        {
            public Rigidbody Body;
            public bool Holding;
            public int Hits, Staggers;
            public Vector3 FirstPush;
            public float FirstDown = -1f, FirstAt = -1f, StaggerSeconds = -1f;
            public bool FirstDrop;

            public bool Down => false;
            public bool Diving => false;
            public Vector3 MoveInput => Vector3.zero;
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

            public bool Squash(float seconds, float immunity) => false;

            public bool Stagger(float seconds)
            {
                Staggers++;
                if (Staggers == 1) StaggerSeconds = seconds;
                return true;
            }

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

        // The hit of a trial given by a part whose root's name starts so (a YardImpact shell under a mover).
        static bool HitBy(string root, out TrialHit found)
        {
            foreach (var hit in trialHits)
                for (var t = hit.Source != null ? hit.Source.transform : null; t != null && t != content; t = t.parent)
                    if (t.name.StartsWith(root, StringComparison.Ordinal)) { found = hit; return true; }
            found = default;
            return false;
        }

        // A push in the section's frame.
        static Vector3 InFrame(Vector3 world) => frame.InverseTransformDirection(world);

        static void PlanTrials()
        {
            trials.Clear();
            double basis = T0 + 20;
            int seed = PlaySeed;
            var shaker = content.GetComponentInChildren<WardrobePearls>(true);

            // 1 A pendulum's bob at the bottom of its swing, going inward, strikes whoever stands under its pivot: toward the
            // middle line, with a lift, and down. The stand-in hovers at the pearls' tops there, so the strike is judged and
            // not the fall after it.
            {
                const int first = 0;
                double low = Next(basis, .002, R.PendulumPeriod[first] + .1, t => R.PendulumAngle(first, t) >= 0 && R.PendulumAngle(first, t - .002) < 0);
                var at = new Vector3(F(R.PendulumPivotX(0, first)), F(R.WayY) + .06f, F(R.PendulumPivotZ(first)));
                trials.Add(new Trial
                {
                    Name = "a pendulum's bob at the bottom of its swing on a pawn on the west way", From = low - .45, Seconds = 1.2f,
                    Begin = () =>
                    {
                        var p = Stand(at, false);
                        p.Body.useGravity = false;
                        return p;
                    },
                    Judge = p =>
                    {
                        if (!HitBy("RW pendulum ", out var hit)) return "the bob did not hit (hits " + p.Hits + ")";
                        float pushed = InFrame(hit.Push).x;   // toward the middle line: east of the west way
                        if (Mathf.Abs(pushed - F(R.PendulumHit)) > .3f) return "pushed " + D(pushed) + " m/s toward the middle line, " + R.PendulumHit + " wanted";
                        if (Mathf.Abs(InFrame(p.FirstPush).y - F(R.PendulumLift)) > .3f) return "lifted " + D(InFrame(p.FirstPush).y) + " m/s, " + R.PendulumLift + " wanted";
                        return hit.Down < .5f ? "knocked down " + D(hit.Down) + " s (about 0.8 wanted)" : null;
                    },
                });
            }
            // 2 - 4 The pearls (the west way's inner string). A pawn that lands on a pearl shakes it and keeps its feet; one
            // standing on the next pearl when someone lands stumbles once, nudged the way its pearl leans; one three pearls
            // along is left alone. Each begins ten seconds of clock after the last, so no shake of one is alive in the next.
            if (shaker == null) Check(false, "P11 no WardrobePearls");
            else
            {
                Func<int, Vector3> top = k => new Vector3(F(R.StrandX(0, 0)), F(R.WayY) + .01f, F(R.PearlZs[k]));
                var landed = content.Find(N.Pearl(0, 0, ShakePearl));
                Vector3 rest = landed != null ? landed.localPosition : Vector3.zero;
                Quaternion restTurn = landed != null ? landed.localRotation : Quaternion.identity;
                int shakesBefore = 0;
                float moved = 0f;
                trials.Add(new Trial
                {
                    Name = "a pawn landing on a pearl from a metre up", From = basis + 10, Seconds = 1.2f, WholeTime = true,
                    Begin = () =>
                    {
                        moved = 0f;
                        shakesBefore = shaker.Shakes;
                        return Stand(top(ShakePearl) + Vector3.up, false);
                    },
                    Done = () =>
                    {
                        if (landed != null) moved = Mathf.Max(moved, (landed.localPosition - rest).magnitude, Quaternion.Angle(landed.localRotation, restTurn) * .01f);
                        return false;
                    },
                    Judge = p =>
                    {
                        if (shaker.Shakes - shakesBefore != 1) return "set off " + (shaker.Shakes - shakesBefore) + " shake(s), 1 wanted";
                        int code = R.ShakeCode(0, 0, ShakePearl);
                        if (!Enumerable.Range(0, R.ShakeEvents).Any(e => shaker.Code(e) == code)) return "the shake is not on the pearl it landed on";
                        if (moved < .01f) return "its pearl did not move (" + D(moved) + ")";
                        return p.Staggers > 0 ? "stumbled on its own landing" : null;
                    },
                });
                trials.Add(new Trial
                {
                    Name = "a pawn on the next pearl when someone lands", From = basis + 20, Seconds = 1f, WholeTime = true,
                    Begin = () =>
                    {
                        var p = Stand(top(ShakePearl + 1), false);
                        shaker.Shake(0, 0, ShakePearl);
                        return p;
                    },
                    Judge = p =>
                    {
                        if (p.Staggers != 1) return "stumbled " + p.Staggers + " time(s), once wanted";
                        if (Mathf.Abs(p.StaggerSeconds - F(R.StumbleSeconds)) > .01f) return "stumbled " + D(p.StaggerSeconds) + " s, " + R.StumbleSeconds + " wanted";
                        float want = R.WaySide(0) * R.StumbleOutward(ShakePearl, ShakePearl + 1) * F(R.StumbleNudge);
                        Vector3 push = InFrame(p.FirstPush);
                        if (p.Hits == 0 || Mathf.Abs(push.x - want) > .05f || Mathf.Abs(push.y) > .01f || Mathf.Abs(push.z) > .01f)
                            return "was nudged " + Fmt(push) + " m/s, " + want + " across wanted";
                        return p.FirstDown != 0f || p.FirstDrop ? "was knocked down or let go" : null;
                    },
                });
                trials.Add(new Trial
                {
                    Name = "a pawn three pearls along when someone lands", From = basis + 30, Seconds = 1f, WholeTime = true,
                    Begin = () =>
                    {
                        var p = Stand(top(ShakePearl + 3), false);
                        shaker.Shake(0, 0, ShakePearl);
                        return p;
                    },
                    Judge = p => p.Staggers > 0 || p.Hits > 0 ? "stumbled " + p.Staggers + " time(s), was hit " + p.Hits + " time(s)" : null,
                });
            }
            // 5 The shuttle on the dress throws whoever stands in its way along its way, and up.
            {
                const float x = -3f;
                double slide = Next(basis, .01, 2 * R.IronCycle(0), t => R.IronOut(0, t) && R.IronMoving(0, t) && R.IronXAt(0, t) > x && R.IronXAt(0, t - .01) <= x);
                trials.Add(new Trial
                {
                    Name = "the shuttle iron going east", From = slide - .5, Seconds = 1.6f,
                    Begin = () => Stand(new Vector3(F(R.IronXAt(0, slide + .15) + R.IronLong / 2) + .9f, F(R.Ground) + .01f, F(R.IronShuttleZ) + .3f), false),
                    Judge = p =>
                    {
                        if (!HitBy("RW iron ", out var hit)) return "the iron did not hit (hits " + p.Hits + ")";
                        Vector3 push = InFrame(p.FirstPush);
                        if (InFrame(hit.Push).x < 2.5f) return "pushed " + D(InFrame(hit.Push).x) + " m/s east (" + R.IronHitAlong + " wanted)";
                        if (hit.Down < .5f) return "not knocked down (" + D(hit.Down) + " s)";
                        return Mathf.Abs(push.y - F(R.IronHitUp)) > .3f ? "lifted " + D(push.y) + " m/s, " + R.IronHitUp + " wanted" : null;
                    },
                });
            }
            // 6 - 9 The brushes and a cover: whoever hangs in their box lets go (a kinematic body, as a climber is).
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
            // 10 A rack sweeps the front strip of its gallery.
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
            // 11, 12 The top storey's two wardrobes, with a body JudgeAt up each ladder: the false one throws it out, the true
            // one opens and leaves it alone.
            {
                int storey = R.Storeys - 1, right = -1, wrong = -1;
                for (int slot = 0; slot < R.WardrobeCount[storey]; slot++)
                    if (R.TrueWardrobe(storey, slot, seed)) right = slot;
                    else wrong = slot;
                Func<int, Vector3> onLadder = slot => new Vector3(F(R.WardrobeX[storey][slot]), F(R.GalleryY(storey) + R.JudgeAt) + .08f - F(R.PawnHips),
                                                                  F(R.StoreyFrontZ(storey) + R.WardrobeIn) - .4f);
                if (right < 0 || wrong < 0) Check(false, "P11 the top storey lacks a true or a false wardrobe");
                else
                {
                    int falseIndex = R.WardrobeIndex(storey, wrong), trueIndex = R.WardrobeIndex(storey, right);
                    trials.Add(new Trial
                    {
                        Name = "a pawn up the top storey's false wardrobe's ladder", From = basis, Seconds = .8f,
                        Begin = () => Stand(onLadder(wrong), true),
                        Judge = p =>
                        {
                            if (doors == null || !doors.Spilling(falseIndex)) return "the false wardrobe did not spill";
                            if (p.Hits == 0 || !p.FirstDrop) return "was not thrown off the ladder";
                            Vector3 push = InFrame(p.FirstPush);
                            if (Mathf.Abs(push.z + F(R.SpillPush)) > .1f) return "thrown " + D(-push.z) + " m/s out of the doorway, " + R.SpillPush + " wanted";
                            return Mathf.Abs(p.FirstDown - F(R.SpillDown)) > .05f ? "down " + D(p.FirstDown) + " s, " + R.SpillDown + " wanted" : null;
                        },
                    });
                    trials.Add(new Trial
                    {
                        Name = "a pawn up the top storey's true wardrobe's ladder", From = basis, Seconds = .8f, WholeTime = true,
                        Begin = () => Stand(onLadder(right), true),
                        Judge = p => doors == null || !doors.Open(trueIndex) ? "the true wardrobe did not open" : p.Hits > 0 ? "was hit on the true ladder" : null,
                    });
                }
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
                            (trialProbe.Staggers > 0 ? ", staggered " + trialProbe.Staggers + " time(s) for " + D(trialProbe.StaggerSeconds) + " s" : ""));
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
            var middle = new Vector3(F(R.HallWestX + R.HallHalf) * .5f, 0f, F(R.HallZ1) * .5f);
            float half = Mathf.Max(F(R.HallHalf - R.HallWestX), F(R.HallZ1)) * .5f + 3f;
            pictures.Enqueue(() => CaptureView(name, middle + Vector3.up * 120f, middle, Vector3.forward, half, true, 1536, 1536));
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

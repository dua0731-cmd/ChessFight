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
    //         that nothing joins the two lanes of chests, their floors are whole and a ring's gate lets nobody past but
    //         through its ring (E6), the way onto the scepter and the big trunk's gaps (E7), that the robes' way round
    //         is clear (E8), the shears' places (E9), that the hall's dressing is pictures only, keeps clear of the
    //         course and cannot be reached (E10, R1061), the ironing board with its wrinkles and irons (E11) and the
    //         scent bottles either side of the rails with the giant maids behind them (E12, R1062), no slot beside the
    //         king's sleeves (E13, R1154).
    //   Play  the wardrobe alone in Play Mode, the shared clock frozen at chosen times: every body is kinematic and every
    //         mover stands where RoyalWardrobeRules says for that time and seed (P1, P3-P8), three wardrobes are judged by
    //         hand and go back as they were (P10), what every machine does to people is tried on a stand-in body (P11), the
    //         big trunk's lid thrown open keeps clear of the walls' dressing (P12, R1061), the irons, the wrinkles and
    //         the bottles' puffs are where the clock puts them (P13, R1062), the big trunk's dividers are seen where they
    //         stop people (P14, R1154), no error is logged (P9), and pictures are taken.
    // R1057 (the user's plan of 12-11): after the wardrobes two lanes of three jewelry chests, then the robe rails three
    // times over. The pearl ways, the shears, the dress and its irons, the slide and the merge floor are gone, and their
    // checks with them (they are in the commits up to R1055). R1062 (the user's plan of 12-14): two rails, the ironing
    // board between them, a scent bottle and a giant maid either side of each, and the hall wider round them.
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
            File.WriteAllText(Path.Combine(Folder, Report), "R1062 royal wardrobe, " + mode + " checks (" +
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
            // The Editor opening its own search index as it starts, nothing of the game in the stack (R1194; as KnightStablesValidation does).
            if (type == LogType.Exception && stackTrace != null && stackTrace.Contains("UnityEditor.Search.SearchDatabase")) return;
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
                   "waking (every part in its rest pose), E1-E13 and the section checks (SectionValidator).\nNot a play test and not online.");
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
                // Rays and overlaps are asked with the section at the scene's origin. 20 km out a ray finds the parts of a
                // Rigidbody centimetres from where they are (measured R1027 - PITFALLS #144).
                AtOrigin(() =>
                {
                    E6Lanes();
                    E7ScepterAndTrunk();
                    E8Robes();
                    E9Shears();
                    E10Hall();
                    E11Ironing();
                    E12Perfume();
                    E13SleeveSlots();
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
        // section prefab once, in the late obstacle slot: among the prefabs a round draws (since R1112) or, kept back, its drafts.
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
                if (slot.prefabs != null && slot.prefabs.Contains(section)) drawn += s == Slot ? 1 : 100;
                if (slot.drafts != null && slot.drafts.Contains(section)) drafted += s == Slot ? 1 : 100;
            }
            Check(drafted + drawn == 1, "E1 the set lists the wardrobe " + (drawn % 100) + " time(s) among slot " + Slot + "'s prefabs and " + (drafted % 100) + " among its drafts, " + ((drawn + drafted) / 100) + " in another slot");
            if (failures.Count == 0)
                Pass("E1 both prefabs are root-only with the Rules' entry " + Fmt(RoyalWardrobeSection.Entry) + " and exit " + Fmt(RoyalWardrobeSection.Exit) +
                     "; the set lists the wardrobe in slot " + Slot + (drawn == 1 ? ", drawn in rounds" : ", among the drafts"));
        }

        static int Count<T>(string prefix = null) where T : Component =>
            content.GetComponentsInChildren<T>(true).Count(c => prefix == null || c.name.StartsWith(prefix, StringComparison.Ordinal));

        // What is there.
        static void E2Inventory()
        {
            int before = failures.Count;
            int robes = R.RailCount * R.RobeCount, racks = R.Storeys, wardrobes = R.WardrobeTotal;
            void Movers(string prefix, int want, string what) =>
                Check(Count<WardrobeMover>(prefix) == want, "E2 " + Count<WardrobeMover>(prefix) + " " + what + ", " + want + " wanted");
            // The two lanes of chests.
            for (int lane = 0; lane < R.Lanes; lane++)
                for (int chest = 0; chest < R.ChestsPerLane; chest++)
                    Check(content.GetComponentsInChildren<Transform>(true).Any(c => c.name == N.Chest(lane, chest) + " pedestal"), "E2 no " + N.Chest(lane, chest));
            for (int i = 0; i < R.RingCount; i++)
                Check(content.Find(N.Ring(i)) != null && content.Find(N.Ring(i)).GetComponent<WardrobeMover>() != null && content.Find(N.Ring(i)).GetComponent<WardrobeTouch>() != null,
                      "E2 " + N.Ring(i) + " is not a mover that drives people off");
            for (int lane = 0; lane < R.Lanes; lane++)
            {
                Check(content.Find(N.Scepter(lane)) != null && content.Find(N.Scepter(lane)).GetComponent<WardrobeMover>() != null, "E2 no " + N.Scepter(lane));
                Check(content.Find(N.Porch(lane)) != null, "E2 no " + N.Porch(lane));
            }
            for (int k = 0; k < R.PadCount; k++) Check(content.Find(N.Pad(k)) != null, "E2 no " + N.Pad(k));
            var scent = content.GetComponentInChildren<WardrobeScent>(true);
            Check(content.Find(N.Tray) != null && content.Find(N.Cushion) != null && Count<WardrobeScent>() == 1 && scent != null && scent.NetBytes == R.BottleCount,
                  "E2 the tray, the cushion or the tray's scent bottles are missing");
            Check(content.Find(N.Crown) != null, "E2 no crown");
            Check(content.Find(N.Staff) != null && content.Find(N.Staff).GetComponent<WardrobeMover>() != null && content.Find(N.Staff).GetComponent<WardrobeTouch>() != null,
                  "E2 " + N.Staff + " is not a mover that drives people off");
            Movers("RW tiara ", R.TiaraCount, "tiaras");
            Movers("RW earring chain ", R.EarringCount, "earring chains");
            for (int i = 0; i < R.EarringCount; i++)
                Check(content.Find(N.Earring(i)) != null && content.Find(N.Earring(i)).GetComponentInChildren<YardImpact>(true) != null, "E2 no " + N.Earring(i) + " with its shell");
            Check(Count<WardrobeTouch>() == R.RingCount + 2 + R.TiaraCount, "E2 " + Count<WardrobeTouch>() + " parts that drive people off, " + (R.RingCount + 2 + R.TiaraCount) + " wanted");
            var trunk = content.GetComponentInChildren<WardrobeTrunk>(true);
            Check(Count<WardrobeTrunk>() == 1 && trunk != null && content.Find(N.TrunkLid) != null && content.Find(N.TrunkShell) != null, "E2 " + Count<WardrobeTrunk>() + " big trunks, 1 wanted, with its lid and shell");
            foreach (string door in new[] { N.TrunkDoorS, N.TrunkDoorN })
                Check(content.Find(door) != null && !content.Find(door).GetComponent<BoxCollider>().enabled, "E2 the trunk's door '" + door + "' is missing or shut to begin with");
            // The robe rails, a maid's scent bottle either side of each, and the ironing board between them.
            int pressed = 0;
            for (int row = 0; row < R.RidgeRows; row++)
                for (int col = 0; col < R.RidgeCols; col++)
                {
                    Check(content.Find(N.Ridge(row, col)) != null, "E2 no " + N.Ridge(row, col));
                    if (R.RidgePasses(row, col) > 0) pressed++;
                }
            Movers("RW ridge ", pressed, "wrinkles an iron presses");
            Movers("RW iron ", R.IronCount, "irons");
            Check(Count<WardrobeSpray>() == 2 * R.RailCount, "E2 " + Count<WardrobeSpray>() + " scent bottles, " + 2 * R.RailCount + " wanted");
            Movers("RW hanger ", robes, "hangers");
            Movers("RW robe ", robes, "robes");
            Check(Count<Collider>("Climb robe ") == robes, "E2 " + Count<Collider>("Climb robe ") + " robes to climb, " + robes + " wanted");
            Check(content.GetComponentsInChildren<Transform>(true).Count(t => t.name == N.RobeLook) == robes, "E2 not every robe looks like one");
            // The terraces: a rack a gallery under a storey, and the wardrobes - a ladder, a roof door and a pile each.
            Movers("RW garment rack ", racks, "racks");
            Check(Count<Collider>("Climb ladder ") == wardrobes, "E2 " + Count<Collider>("Climb ladder ") + " ladders to climb, " + wardrobes + " wanted");
            Check(Count<Rigidbody>("RW roof door ") == wardrobes && Count<Rigidbody>("RW hat-box pile ") == wardrobes, "E2 " + Count<Rigidbody>("RW roof door ") + " roof doors and " +
                  Count<Rigidbody>("RW hat-box pile ") + " piles, " + wardrobes + " of each wanted");
            var doorPart = content.GetComponentInChildren<WardrobeDoors>(true);
            Check(Count<WardrobeDoors>() == 1 && doorPart != null && doorPart.Count == wardrobes && doorPart.NetBytes == wardrobes,
                  "E2 " + Count<WardrobeDoors>() + " WardrobeDoors (1 wanted), of " + (doorPart != null ? doorPart.Count : 0) + " wardrobes and " + (doorPart != null ? doorPart.NetBytes : 0) +
                  " bytes (" + wardrobes + " of each wanted)");
            // The two pairs of shears: two arms each, a blade, a shank and a loop of LoopSegments parts an arm, a boss a pair.
            Movers("RW shears ", 2 * R.ShearCount, "shears' arms");
            Check(Count<Collider>(N.BladeBody) == 2 * R.ShearCount && Count<Collider>(N.ShankBody) == 2 * R.ShearCount && Count<Collider>(N.LoopBody) == 2 * R.ShearCount * R.LoopSegments,
                  "E2 " + Count<Collider>(N.BladeBody) + " blades, " + Count<Collider>(N.ShankBody) + " shanks and " + Count<Collider>(N.LoopBody) + " loop parts (" + 2 * R.ShearCount + ", " +
                  2 * R.ShearCount + " and " + 2 * R.ShearCount * R.LoopSegments + " wanted)");
            // Rings, the scepter, the crown, tiaras, the earrings' arms, drops and chains, the trunk's shell and lid, the shears' arms, hangers and robes, racks.
            int movers = R.RingCount + R.Lanes + 2 + R.TiaraCount + 1 + 2 * R.EarringCount + 2 + 2 * R.ShearCount + 2 * robes + racks + R.IronCount + pressed;
            Check(Count<WardrobeMover>() == movers, "E2 " + Count<WardrobeMover>() + " movers in all, " + movers + " wanted");
            int shells = R.EarringCount + racks + R.IronCount;
            Check(Count<YardImpact>() == shells, "E2 " + Count<YardImpact>() + " hit shells, " + shells + " wanted (an earring, a rack, an iron each)");
            int lamps = wardrobes + 2 * R.RingCount + 4 * R.Lanes + 2 + 1 + 4 + 3 * R.ShearCount + 1 + R.IronCount + 2 * R.RailCount;
            Check(Count<VaultCue>() == lamps, "E2 " + Count<VaultCue>() + " cue lamps, " + lamps + " wanted (the wardrobes, two a ring, each scepter's four, the crown's two, the earrings', the trunk's four, three a pair of shears, the gate, an iron's each, a scent bottle's each)");
            Check(Count<CourseCheckpoint>() == R.CheckpointX.Length, "E2 " + Count<CourseCheckpoint>() + " checkpoints, " + R.CheckpointX.Length + " wanted");
            int volumes = 4 + R.RailCount + R.RingCount;
            Check(Count<KillVolume>() == volumes && Count<ProgressPath>() == 1 && Count<WardrobeRound>() == 1, "E2 kill volumes " + Count<KillVolume>() + " (" + volumes + "), progress paths " +
                  Count<ProgressPath>() + " (1), rounds " + Count<WardrobeRound>() + " (1)");
            var names = new List<string> { N.Doorway, N.Gallery(0), N.Gallery(1), N.Gallery(2), N.Fork, N.HallFloor, N.ChamberFloor, N.Gate, N.Doors, N.Trunk, N.Landing, N.IronNose, "Start" };
            for (int rail = 0; rail < R.RailCount; rail++)
                foreach (int side in new[] { R.SideWest, R.SideEast }) names.Add(N.Perfume(rail, side));
            for (int i = 0; i < R.ShearCount; i++) names.Add(N.Boss(i));
            for (int lane = 0; lane < R.Lanes; lane++) names.Add(N.Board(lane));
            names.Add(N.StaffTray);
            for (int floor = 0; floor <= R.RailCount; floor++)
            {
                names.Add(N.Rest(floor));
                if (floor > 0) names.Add(N.Tongue(floor, true));
                if (floor < R.RailCount) names.Add(N.Tongue(floor, false));
            }
            foreach (string name in names) Check(content.Find(name) != null, "E2 '" + name + "' was not built");
            var path = content.GetComponentInChildren<ProgressPath>(true);
            Check(path != null && path.Count == R.RouteX.Length, "E2 the progress path has " + (path != null ? path.Count : 0) + " points, the Rules " + R.RouteX.Length);
            if (failures.Count == before)
                Pass("E2 " + wardrobes + " wardrobes (" + string.Join(", ", R.WardrobeCount) + " a storey: ladder, roof door, pile) and " + racks + " racks; two lanes of " + R.ChestsPerLane +
                     " chests, " + R.PadCount + " hat boxes, a tray and a cushion between them, a scepter each: " + R.RingCount + " rings, the staff, the crown; " + R.TiaraCount + " tiaras, " + R.EarringCount + " earrings, the big trunk; " + R.ShearCount + " pairs of shears; " + R.RailCount + " rails of " +
                     R.RobeCount + " hangers and robes with " + 2 * R.RailCount + " scent bottles; the ironing board's " + R.RidgeRows * R.RidgeCols + " wrinkles (" + pressed + " pressed) and " + R.IronCount + " irons; " + Count<YardImpact>() + " hit shells, " + Count<VaultCue>() + " cue lamps, " + volumes + " kill volumes, " + R.CheckpointX.Length +
                     " checkpoints and every named floor are there");
        }

        // Every solid is "RW ..." and unclimbable, but the robes, the wardrobes' ladders and the staff chest's walls (R1101):
        // "Climb ..." solids that nothing on them or above them makes unclimbable or hold-only.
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
            Check(bad == 0, "E3 " + bad + " of " + solids + " solids are neither unclimbable 'RW ...' parts nor 'Climb ...' robes, ladders or walls, the first: " + first);
            if (bad == 0) Pass("E3 " + (solids - climbs) + " solids are named 'RW ...' and carry NoClimbSurface; the " + climbs + " 'Climb ...' robes, ladders and staff chest walls can be climbed");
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

        // ------------------------------------------------------------------ E6-E8: the lanes, the scepter and the trunk, the robes

        // Whether something solid is at a point of the section's frame.
        static bool SolidAt(float x, float y, float z) => Physics.CheckSphere(W(new Vector3(x, y, z)), .02f, ~0, QueryTriggerInteraction.Ignore);

        // The two lanes: nothing joins them but the tray and the cushion (R1202), what leads onto those and off them, and no
        // leap gets from one to the other past them; every floor of theirs is level with the
        // fork but where it is open on purpose; and each gate of the ring chest lets nobody past but through its ring, over
        // its open slot.
        static void E6Lanes()
        {
            int before = failures.Count;
            float y = F(R.ChestY), west = float.NegativeInfinity, east = float.PositiveInfinity;
            foreach (var c in content.GetComponentsInChildren<Collider>(true))
            {
                if (c.isTrigger) continue;
                Vector3 lo = L(c.bounds.min), hi = L(c.bounds.max);
                if (hi.y < y - 1f || hi.z < F(R.ForkZ1) + .2f || lo.z > F(R.LandZ0) - .1f) continue;
                if (MeetPart(c.transform)) continue;
                if (hi.x < 0f) west = Mathf.Max(west, hi.x);
                else if (lo.x > 0f) east = Mathf.Min(east, lo.x);
                else Check(false, "E6 '" + c.name + "' lies across the middle, between the lanes");
            }
            float drop = east - west;
            string first = "";
            float meets = 0f;
            for (int k = 0; k < R.PadCount; k++)
            {
                float found = Down(new Vector3(F(R.PadX[k]), y + .2f, F(R.PadZ[k])));
                if (!(Mathf.Abs(found - y) < .011f)) { meets++; first = N.Pad(k) + "'s lid is at " + D(found); }
            }
            foreach (var at in new[] { new Vector3(-3.6f, 0f, F(R.VanityZ)), new Vector3(3.6f, 0f, F(R.VanityZ)), new Vector3(0f, 0f, F(R.VanityZ - R.VanityRadius) + .3f), new Vector3(0f, 0f, F(R.CushionZ)), new Vector3(0f, 0f, F(R.CushionZ + R.CushionRadius) - .3f) })
            {
                float found = Down(new Vector3(at.x, y + .2f, at.z));
                if (!(Mathf.Abs(found - y) < .011f)) { meets++; first = "at " + Fmt(at) + " the tray or the cushion is at " + D(found); }
            }
            Check(meets == 0f, "E6 " + meets + " places where the lanes meet are not level with the chests, the last: " + first);
            Check(drop > F(R.LongestLeap), "E6 the drop between the lanes is " + D(drop) + " m, the longest leap " + D(F(R.LongestLeap)));

            int rays = 0, bad = 0;
            first = "";
            for (int lane = 0; lane < R.Lanes; lane++)
            {
                float mid = F(R.LaneMid(lane));
                for (float z = F(R.TopZ1) - .5f; z < F(R.LandZ0) + .5f; z += .1f)
                {
                    int chest = -1;
                    for (int c = 0; c < R.ChestsPerLane; c++)
                        if (z > R.ChestZ0[lane][c] && z < R.ChestZ1[lane][c]) chest = c;
                    // Between two chests: the hat boxes and the porches (above, and E7).
                    if (chest < 0 && z > R.ChestZ1[lane][0] - .05 && z < R.ChestZ0[lane][2] + .05) continue;
                    bool staff = lane == R.LaneWest && chest == 1;
                    foreach (float across in chest >= 0 ? new[] { -2.9f, -1.8f, 0f, 1.8f, 2.9f } : new[] { -1.3f, -.5f, 0f, .5f, 1.3f })
                    {
                        float x = mid + across, found = Down(new Vector3(x, y + .2f, z));
                        // What the floor is there: the chests' level, a hole, or the staff chest's tray lower down.
                        float want = y;
                        bool hole = false;
                        if (lane == R.LaneWest && chest == 0)
                            for (int i = 0; i < R.RingCount; i++)
                                if (Math.Abs(z - R.RingZ[i]) < R.RingSlot && Math.Abs(x - R.RingX(i)) < R.RingDoor) hole = true;
                        if (staff && z < R.TrayZ1 - .05) want = F(R.ChestY - R.TraySink);
                        else if (staff && z < R.PitZ1 + .05)
                        {
                            if (z < R.TrayZ1 + .05 || z > R.PitZ1 - .05) continue;
                            hole = true;
                        }
                        rays++;
                        // A hole: nothing near (the staff's spindle stands in the pit, its top under the floors).
                        if (hole ? float.IsNaN(found) || found < y - .3f : Mathf.Abs(found - want) < .011f) continue;
                        bad++;
                        if (first.Length == 0) first = "at " + Fmt(new Vector3(x, y, z)) + " the floor is " + D(found) + (hole ? " (open wanted)" : " (" + D(want) + " wanted)");
                    }
                }
            }
            Check(bad == 0, "E6 " + bad + " of " + rays + " rays down on the lanes find another floor than the Rules', the first: " + first);

            // The gates: across the chest and over its rims, up to the fence's top, only the opening is open.
            int points = 0, open = 0;
            float lm = F(R.LaneMid(R.LaneWest));
            for (int i = 0; i < R.RingCount; i++)
                for (float x = lm - 3.8f; x <= lm + 3.8f; x += .1f)
                    foreach (float h in new[] { .3f, .9f, 1.4f, 1.9f, 2.3f })
                    {
                        bool rim = Mathf.Abs(x - lm) > F(R.ChestIn), door = Mathf.Abs(x - F(R.RingX(i))) < F(R.RingDoor) + .05f;
                        if (door || (rim && Mathf.Abs(x - lm) > F(R.ChestHalf) && h < F(R.ChestRim))) continue;
                        points++;
                        if (SolidAt(x, y + h, F(R.RingZ[i]))) continue;
                        open++;
                        if (open == 1) first = "gate " + (i + 1) + " at " + Fmt(new Vector3(x, y + h, F(R.RingZ[i])));
                    }
            Check(open == 0, "E6 " + open + " of " + points + " points of the gates' fences are open, the first: " + first);
            if (failures.Count == before)
                Pass("E6 nothing joins the two lanes but the tray and the cushion: the drop between them is " + D(drop) + " m (the longest leap " + D(F(R.LongestLeap)) + "); " + rays +
                     " rays find their floors level with the fork, the hat boxes' lids, the tray and the cushion with them, the staff chest's tray and pit and the rings' slots open as the Rules say; the " + R.RingCount + " gates are shut but for their openings (" + points + " points)");
        }

        // Whether a part belongs to where the lanes meet (RoyalWardrobeBuilder.Meets.cs): it may lie between the lanes.
        static bool MeetPart(Transform part)
        {
            for (var t = part; t != null && t != content; t = t.parent)
                if (t.name.StartsWith(N.Tray, StringComparison.Ordinal) || t.name.StartsWith(N.Cushion, StringComparison.Ordinal) || t.name.StartsWith(N.Scent, StringComparison.Ordinal) ||
                    t.name.StartsWith("RW hat box ", StringComparison.Ordinal) || t.name == N.Scepter(R.LaneWest) || t.name == N.Scepter(R.LaneEast)) return true;
            return false;
        }

        // The scepters' ways: a step up onto each from its porch and down off its round end onto the cushion, no hole between that a pawn could drop into; the
        // staff chest (R1101): its tray and its ledge, the pit between them longer than a leap up onto the ledge, its long walls
        // climbed inside only and ridged on top, the staff's heads as the Rules say; and the big trunk's dividers, each open
        // on its own side, DividerGap wide, and its two doorways open.
        static void E7ScepterAndTrunk()
        {
            int before = failures.Count;
            float y = F(R.ChestY), hole = 0f, worst = 0f, high = 0f, low = 99f, lowMost = 0f;
            for (int lane = 0; lane < R.Lanes; lane++)
            {
                low = 99f;
                for (double along = -.7; along < R.ScepterLong(lane) + 1.5; along += .02)
                {
                    float found = Down(new Vector3(F(R.ScepterX(lane, along)), y + 1.5f, F(R.ScepterZ(lane, along))));
                    bool gone = float.IsNaN(found) || found < y - .3f;
                    hole = gone ? hole + .02f : 0f;
                    worst = Mathf.Max(worst, hole);
                    if (gone) continue;
                    high = Mathf.Max(high, found - y);
                    if (along > .1 && along < R.ScepterLong(lane) - .1) low = Mathf.Min(low, found - y);
                }
                Check(Mathf.Abs(low - F(R.ScepterLip)) < .03f, "E7 the " + N.Scepter(lane) + "'s top is " + D(low) + " m over the floors, " + R.ScepterLip + " wanted");
                lowMost = Mathf.Max(lowMost, low);
            }
            Check(worst < .3f, "E7 the way onto a scepter and off it has a hole " + D(worst) + " m long");
            Check(high < .55f, "E7 a scepter stands " + D(high) + " m over the floors: more than a hop");

            // The staff chest: the tray, the pit, the ledge along its middle.
            float sm = F(R.LaneMid(R.LaneWest)), tray = y - F(R.TraySink), trayEnd = float.NaN, ledge = float.NaN;
            for (float z = F(R.ChestZ0[R.LaneWest][1]) + .6f; z < F(R.ChestZ1[R.LaneWest][1]); z += .02f)
            {
                float found = Down(new Vector3(sm + 1f, y + 1f, z));
                if (float.IsNaN(trayEnd) && !(Mathf.Abs(found - tray) < .011f)) trayEnd = z;
                if (!float.IsNaN(trayEnd) && float.IsNaN(ledge) && Mathf.Abs(found - y) < .011f) ledge = z;
            }
            float pit = ledge - trayEnd, leap = F(R.TrayLeap);
            Check(Mathf.Abs(trayEnd - F(R.TrayZ1)) < .05f && Mathf.Abs(ledge - F(R.PitZ1)) < .05f && pit > leap + .4f,
                  "E7 the staff chest's tray ends at " + D(trayEnd) + " (" + D(F(R.TrayZ1)) + "), its ledge begins at " + D(ledge) + " (" + D(F(R.PitZ1)) + "): a pit of " + D(pit) + " m, the longest leap up onto the ledge " + D(leap));
            // Its long walls, from inside and from outside, at the heights a climber is at; and their tops.
            int faces = 0, wrong = 0;
            string bad = "";
            foreach (int side in new[] { R.SideWest, R.SideEast })
                for (float z = F(R.TrayZ1) - 1.2f; z <= F(R.PitZ1) + 1.2f; z += .4f)
                    foreach (float h in new[] { -1.4f, -.8f, 0f, .6f, 1.1f })
                        foreach (bool outside in new[] { false, true })
                        {
                            float from = sm + side * (outside ? F(R.ChestHalf) + .5f : F(R.ChestIn) - .5f);
                            var dir = frame.TransformDirection(new Vector3(outside ? -side : side, 0f, 0f));
                            faces++;
                            bool climbed = Physics.Raycast(W(new Vector3(from, y + h, z)), dir, out var hit, 1f, ~0, QueryTriggerInteraction.Ignore) &&
                                           hit.collider.name.StartsWith("Climb ", StringComparison.Ordinal) && hit.collider.GetComponent<NoClimbSurface>() == null;
                            if (climbed != !outside)
                            {
                                wrong++;
                                if (bad.Length == 0) bad = (outside ? "outside" : "inside") + " the " + (side < 0 ? "west" : "east") + " wall at " + Fmt(new Vector3(from, y + h, z)) + (climbed ? " is climbed" : " is not climbed");
                            }
                        }
            int ridges = 0, flat = 0;
            foreach (int side in new[] { R.SideWest, R.SideEast })
                for (float z = F(R.ChestZ0[R.LaneWest][1]) + .1f; z < F(R.ChestZ1[R.LaneWest][1]); z += .5f)
                    foreach (float u in new[] { .05f, .2f, .35f })
                    {
                        ridges++;
                        if (Physics.Raycast(W(new Vector3(sm + side * (F(R.ChestIn) + u), y + 3f, z)), frame.TransformDirection(Vector3.down), out var top, 3f, ~0, QueryTriggerInteraction.Ignore) &&
                            Vector3.Dot(top.normal, frame.up) < .6f) continue;
                        flat++;
                    }
            Check(wrong == 0, "E7 " + wrong + " of " + faces + " rays at the staff chest's long walls find them otherwise climbed than inside only, the first: " + bad);
            Check(flat == 0, "E7 " + flat + " of " + ridges + " rays down on the staff chest's walls find a top one stands on");
            // The staff's heads, as it stands at clock 0 (its north head the orb's).
            var staff = content.Find(N.Staff);
            int heads = 0;
            if (staff != null)
                foreach (var zone in staff.GetComponentsInChildren<BoxCollider>(true))
                {
                    if (!zone.isTrigger || !zone.name.EndsWith(" head", StringComparison.Ordinal)) continue;
                    heads++;
                    Vector3 lo = L(zone.bounds.min), hi = L(zone.bounds.max);
                    float reach = Mathf.Max(Mathf.Abs(lo.z - F(R.StaffZ)), Mathf.Abs(hi.z - F(R.StaffZ))), inner = Mathf.Min(Mathf.Abs(lo.z - F(R.StaffZ)), Mathf.Abs(hi.z - F(R.StaffZ)));
                    Check(Mathf.Abs(reach - F(R.StaffReach)) < .02f && Mathf.Abs(inner - F(R.StaffReach - R.StaffHead)) < .02f && Mathf.Abs(hi.x - lo.x - F(R.StaffWide)) < .02f &&
                          Mathf.Abs(lo.y - F(R.ChestY - R.StaffLow)) < .02f && Mathf.Abs(hi.y - F(R.ChestY + R.StaffHigh)) < .02f,
                          "E7 a staff head reaches " + D(inner) + " to " + D(reach) + " from its middle, " + D(lo.y) + " to " + D(hi.y) + " up: not as the Rules say");
                }
            Check(heads == 2, "E7 the staff has " + heads + " heads, 2 wanted");

            float tm = F(R.LaneMid(R.LaneEast)), inside = F(R.ChestIn);
            for (int d = 0; d < R.DividerZ.Length; d++)
            {
                int clear = 0, all = 0;
                float from = 99f, to = -99f;
                for (float x = tm - inside + .02f; x < tm + inside; x += .02f)
                {
                    all++;
                    if (SolidAt(x, y + .4f, F(R.DividerZ[d])) || SolidAt(x, y + 1.1f, F(R.DividerZ[d]))) continue;
                    clear++;
                    from = Mathf.Min(from, x);
                    to = Mathf.Max(to, x);
                }
                float middle = (from + to) * .5f;
                Check(Mathf.Abs(clear * .02f - F(R.DividerGap)) < .08f && Mathf.Abs(middle - F(R.DividerGapX(d))) < .06f, "E7 divider " + (d + 1) + " is open " + D(clear * .02f) + " m at x " + D(middle) +
                      ", the Rules say " + R.DividerGap + " at " + D(F(R.DividerGapX(d))));
            }
            foreach (float z in new[] { F(R.TrunkZ0) + .2f, F(R.TrunkZ1) - .2f })
                Check(!SolidAt(tm, y + .4f, z) && !SolidAt(tm - 1.3f, y + .4f, z) && !SolidAt(tm + 1.3f, y + .4f, z) && SolidAt(tm + 2.2f, y + 1.9f, z) && SolidAt(tm - 2.2f, y + 1.9f, z),
                      "E7 the trunk's doorway at z " + D(z) + " is not as the Rules say");
            if (failures.Count == before)
                Pass("E7 both scepters lie " + D(lowMost) + " m over the floors at their ends, their orbs no more than " + D(high) + " m, no hole over " + D(worst) +
                     " m at their ends; the staff chest's pit is " + D(pit) + " m (the longest leap up onto its ledge " + D(leap) + "), its long walls climbed inside only (" + faces +
                     " rays) and ridged on top (" + ridges + "), the staff's two heads as the Rules say; the trunk's " + R.DividerZ.Length + " dividers are open " + R.DividerGap + " m by turns on either side");
        }

        // The robes' way round each rail: nothing stands in it or in that of whoever rides a shelf, and the hems pass HemOver
        // over the lower tongue's floor and the upper one's.
        static void E8Robes()
        {
            int before = failures.Count, looked = 0;
            var found = new Collider[64];
            float tall = F(R.RobeTall), thick = F(R.RobeThick), rider = F(R.PawnTall) + .1f;
            for (int rail = 0; rail < R.RailCount; rail++)
            {
                for (int deg = 0; deg < 360; deg += 3)
                {
                    var turn = Quaternion.Euler(0f, F(R.RailYaw(rail, deg)), 0f);
                    var foot = new Vector3(F(R.RailPointX(rail, deg)), F(R.Hem(rail, deg)), F(R.RailPointZ(rail, deg)));
                    var half = new Vector3(F(R.RobeWide) * .5f, (tall + rider) * .5f, thick * .5f);
                    var at = foot + turn * new Vector3(0f, (tall + rider) * .5f, 0f);
                    int n = Physics.OverlapBoxNonAlloc(W(at), half, found, frame.rotation * turn, ~0, QueryTriggerInteraction.Ignore);
                    looked++;
                    for (int i = 0; i < n; i++)
                    {
                        string name = found[i].name;
                        if (name.StartsWith("Climb robe ", StringComparison.Ordinal) || name == N.Shelf) continue;
                        Check(false, "E8 '" + name + "' stands in the way of rail " + (rail + 1) + "'s robes " + deg + " degrees round");
                        deg = 360;
                        break;
                    }
                }
                foreach (bool up in new[] { false, true })
                {
                    double deg = up ? 180 : 0;
                    float floor = Down(new Vector3(F(R.RailPointX(rail, deg)), F(R.Hem(rail, deg)) + .4f, F(R.RailPointZ(rail, deg)))), over = F(R.Hem(rail, deg)) - floor;
                    Check(Mathf.Abs(over - F(R.HemOver)) < .02f, "E8 rail " + (rail + 1) + "'s hems pass " + D(over) + " m over the " + (up ? "upper" : "lower") + " tongue, " + R.HemOver + " wanted");
                }
            }
            if (failures.Count == before)
                Pass("E8 the robes' way round the " + R.RailCount + " rails is clear, and that of whoever rides them (" + looked + " places); the hems pass " + R.HemOver + " m over every tongue");
        }

        // The two pairs of shears as they lie shut (their rest pose): the first's loops a step from the landing, the second's
        // from the cutting table, the points a step from each other, the bosses over the screws - by the parts' bounds (a
        // ray at a moving body's part this far from the origin is centimetres off: PITFALLS #144).
        static void E9Shears()
        {
            int before = failures.Count;
            float lowLoop = float.MaxValue, highLoop = float.MinValue, tip0 = float.MinValue, tip1 = float.MaxValue, top = float.MinValue;
            for (int i = 0; i < R.ShearCount; i++)
                foreach (int side in new[] { -1, 1 })
                {
                    var arm = content.Find(N.ShearArm(i, side));
                    if (arm == null) { Check(false, "E9 no " + N.ShearArm(i, side)); continue; }
                    foreach (var c in arm.GetComponentsInChildren<Collider>(true))
                    {
                        Vector3 lo = L(c.bounds.min), hi = L(c.bounds.max);
                        top = Mathf.Max(top, hi.y);
                        if (c.name == N.LoopBody && i == 0) lowLoop = Mathf.Min(lowLoop, lo.z);
                        if (c.name == N.LoopBody && i == 1) highLoop = Mathf.Max(highLoop, hi.z);
                        if (c.name == N.BladeBody && i == 0) tip0 = Mathf.Max(tip0, hi.z);
                        if (c.name == N.BladeBody && i == 1) tip1 = Mathf.Min(tip1, lo.z);
                    }
                }
            Check(Mathf.Abs(lowLoop - F(R.LandZ1 + R.ShearGap)) < .03f, "E9 the first pair's loops begin " + D(lowLoop - F(R.LandZ1)) + " m from the landing, " + R.ShearGap + " wanted");
            Check(Mathf.Abs(F(R.TableZ0 - R.ShearGap) - highLoop) < .03f, "E9 the second pair's loops end " + D(F(R.TableZ0) - highLoop) + " m from the cutting table, " + R.ShearGap + " wanted");
            Check(Mathf.Abs(tip1 - tip0 - F(R.TipGap)) < .03f, "E9 the two pairs' points lie " + D(tip1 - tip0) + " m apart, " + R.TipGap + " wanted");
            Check(Mathf.Abs(top - F(R.ShearY)) < .01f, "E9 the arms' tops lie at " + D(top) + ", the floors at " + R.ShearY);
            for (int i = 0; i < R.ShearCount; i++)
            {
                var boss = content.Find(N.Boss(i));
                if (boss == null) continue;
                var c = boss.GetComponent<Collider>();
                Vector3 mid = L(c.bounds.center), size = c.bounds.size;
                Check(Mathf.Abs(mid.x - F(R.ShearX)) < .02f && Mathf.Abs(mid.z - F(R.ShearZ[i])) < .02f && Mathf.Abs(size.x - 2f * F(R.BossRadius)) < .05f &&
                      Mathf.Abs(L(c.bounds.max).y - F(R.ShearY + R.BossProud)) < .01f, "E9 boss " + (i + 1) + " is not over its screw, " + R.BossRadius + " m round, a hair over the arms");
            }
            var mouth = content.Find(N.Landing + " rail NE");
            Check(mouth != null && Mathf.Abs(L(mouth.GetComponent<Collider>().bounds.min).x - F(R.LandMouth)) < .02f, "E9 the landing's north edge is not open " + R.LandMouth + " m either side");
            // R1102: the table's south edge is open as far either side as the landing's, and railed beyond.
            Transform sw = content.Find(N.Table + " rail SW"), se = content.Find(N.Table + " rail SE");
            Check(sw != null && se != null && Mathf.Abs(L(se.GetComponent<Collider>().bounds.min).x - F(R.TableMouth)) < .02f && Mathf.Abs(L(sw.GetComponent<Collider>().bounds.max).x + F(R.TableMouth)) < .02f &&
                  Mathf.Abs(L(se.GetComponent<Collider>().bounds.min).z - F(R.TableZ0)) < .02f, "E9 the cutting table's south edge is not open " + R.TableMouth + " m either side and railed beyond");
            if (failures.Count == before)
                Pass("E9 the two pairs of shears lie shut from the landing to the cutting table: loops " + D(lowLoop - F(R.LandZ1)) + " and " + D(F(R.TableZ0) - highLoop) + " m from their floors, the points " +
                     D(tip1 - tip0) + " m apart, the bosses over the screws; the landing's and the table's edges are open " + R.ShearMouth + " m either side, railed beyond");
        }

        // The height (section frame) a ray straight down from `from` (section frame) stops at.
        static float Down(Vector3 from) => Physics.Raycast(W(from), frame.TransformDirection(Vector3.down), out var hit, 30f, ~0, QueryTriggerInteraction.Ignore) ? L(hit.point).y : float.NaN;

        // How far a ray north from `from` (section frame) goes before it stops.
        static float Into(Vector3 from) =>
            Physics.Raycast(W(from), frame.TransformDirection(Vector3.forward), out var hit, 30f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : float.PositiveInfinity;

        // ------------------------------------------------------------------ E10: the hall as a room

        // The course's own parts that stand on a wall or against it by design: the shell, the doorway and the terraces (they
        // fill the hall from wall to wall), the last platform with its rails and the gate's frame (on the north wall). The
        // hall's dressing is not measured against them. Nor against the signs (text drawn over everything).
        static bool OnTheWalls(string name)
        {
            if (name.StartsWith("RW wall", StringComparison.Ordinal) || name.Contains("lintel") || name.StartsWith("RW roof", StringComparison.Ordinal) || name.StartsWith(N.HallFloor, StringComparison.Ordinal) || name == N.Doorway) return true;
            if (name.StartsWith("RW gallery ", StringComparison.Ordinal) || name.StartsWith("RW storey ", StringComparison.Ordinal) || name.StartsWith("RW rail top gallery", StringComparison.Ordinal)) return true;
            if (name.StartsWith("RW wardrobe ", StringComparison.Ordinal) && (name.EndsWith(" back", StringComparison.Ordinal) || name.EndsWith(" pile housing", StringComparison.Ordinal))) return true;
            if (name.StartsWith(N.Rest(R.RailCount), StringComparison.Ordinal) || name.StartsWith("RW gate frame", StringComparison.Ordinal)) return true;
            return name.StartsWith("Label ", StringComparison.Ordinal);
        }

        // The course: every renderer outside the hall's dressing but what stands on the walls by design, and but the models
        // of Play (RoyalWardrobeDressing, RoyalWardrobeRobe): each lies over its own grey part, the hall's as the course's,
        // and ArtSource/PawnRush/RoyalWardrobe/join holds them to it.
        static List<MeshRenderer> CourseBeside(Transform hall)
        {
            var course = new List<MeshRenderer>();
            foreach (var renderer in content.GetComponentsInChildren<MeshRenderer>(true))
                if (!renderer.transform.IsChildOf(hall) && !OnTheWalls(renderer.name) && !OfModel(renderer.transform)) course.Add(renderer);
            return course;
        }

        static bool OfModel(Transform part)
        {
            for (; part != null && part != content; part = part.parent)
                if (part.name.EndsWith(" (model)", StringComparison.Ordinal)) return true;
            return false;
        }

        const float WallCell = .25f, WallReach = 6f, WallRoomWanted = .03f;

        // Seen along a wall ("W", "E", "S", "N"): how much room there is between the wall's dressing and the course where
        // the course comes nearest - a map of both, WallCell a cell, each cell holding how far the dressing stands out from
        // the wall's face there and how near the course comes to it. By their own triangles, each cut into the map's rows
        // (a part's box is too loose - a lid's end, a half round thrown open, has corners its box has and it has not - and so
        // is a whole triangle of a leaning plank or a console: it is nearer the wall at one height than at another).
        // float.MaxValue: nothing of the course within WallReach of the wall where it is dressed.
        static float WallRoom(Transform hall, List<MeshRenderer> course, string side, out string what, out float farthest)
        {
            what = "nothing of the course within " + D(WallReach) + " m";
            farthest = 0f;
            var wall = hall.Find(N.HallWall(side));
            if (wall == null || wall.childCount == 0)
            {
                Check(false, "E10 '" + N.HallWall(side) + "' is missing or empty");
                return float.MaxValue;
            }
            // The long walls are the nave's (the robe chamber's stand far from every way: E10 looks at them part by part); the
            // north wall is as wide as the chamber.
            float half = F(side == "N" ? R.WideHalf : R.HallHalf), south = F(R.WallThick), north = F(R.HallZ1 - R.WallThick), top = F(R.ShellTop);
            bool along = side == "W" || side == "E";
            // A point's place on this wall: along it, up it, and out from its face.
            Func<Vector3, Vector3> onWall = p => side == "W" ? new Vector3(p.z, p.y, p.x + half) : side == "E" ? new Vector3(p.z, p.y, half - p.x)
                : side == "S" ? new Vector3(p.x + half, p.y, p.z - south) : new Vector3(p.x + half, p.y, north - p.z);
            int across = Mathf.CeilToInt((along ? F(R.HallZ1) : half * 2f) / WallCell), up = Mathf.CeilToInt(top / WallCell);
            var dress = new float[across, up];
            var near = new float[across, up];
            var who = new int[across, up];
            for (int i = 0; i < across; i++)
                for (int j = 0; j < up; j++) near[i, j] = float.MaxValue;
            var points = new Dictionary<Mesh, Vector3[]>();
            var corners = new Dictionary<Mesh, int[]>();
            Vector3[] whole = new Vector3[8], over = new Vector3[8], cut = new Vector3[8];
            // Every triangle of a part, placed on the wall and cut into the map's rows: `put` gets the cells a piece lies
            // over and its nearest and farthest point from the wall's face.
            void Each(MeshFilter filter, Action<int, int, int, int, float, float> put)
            {
                var mesh = filter.sharedMesh;
                if (mesh == null) return;
                if (!points.TryGetValue(mesh, out var own))
                {
                    points[mesh] = own = mesh.vertices;
                    var all = new List<int>();
                    for (int s = 0; s < mesh.subMeshCount; s++) all.AddRange(mesh.GetTriangles(s));
                    corners[mesh] = all.ToArray();
                }
                var placed = new Vector3[own.Length];
                for (int k = 0; k < own.Length; k++) placed[k] = onWall(L(filter.transform.TransformPoint(own[k])));
                int[] tris = corners[mesh];
                for (int k = 0; k + 2 < tris.Length; k += 3)
                {
                    Vector3 a = placed[tris[k]], b = placed[tris[k + 1]], c = placed[tris[k + 2]];
                    float y0 = Mathf.Min(a.y, Mathf.Min(b.y, c.y)), y1 = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
                    if (y1 < 0f || y0 > top) continue;
                    int j0 = Mathf.Clamp(Mathf.FloorToInt(y0 / WallCell), 0, up - 1), j1 = Mathf.Clamp(Mathf.FloorToInt(y1 / WallCell), 0, up - 1);
                    for (int j = j0; j <= j1; j++)
                    {
                        // The part of the triangle in this row.
                        whole[0] = a; whole[1] = b; whole[2] = c;
                        int n = CutAt(whole, 3, j * WallCell, true, over);
                        n = CutAt(over, n, (j + 1) * WallCell, false, cut);
                        if (n == 0) continue;
                        float u0 = float.MaxValue, u1 = float.MinValue, d0 = float.MaxValue, d1 = float.MinValue;
                        for (int v = 0; v < n; v++)
                        {
                            u0 = Mathf.Min(u0, cut[v].x); u1 = Mathf.Max(u1, cut[v].x);
                            d0 = Mathf.Min(d0, cut[v].z); d1 = Mathf.Max(d1, cut[v].z);
                        }
                        put(Mathf.Clamp(Mathf.FloorToInt(u0 / WallCell), 0, across - 1), Mathf.Clamp(Mathf.FloorToInt(u1 / WallCell), 0, across - 1), j, j, d0, d1);
                    }
                }
            }
            float most = 0f;
            foreach (var filter in wall.GetComponentsInChildren<MeshFilter>(true))
                Each(filter, (i0, i1, j0, j1, nearest, outMost) =>
                {
                    most = Mathf.Max(most, outMost);
                    for (int i = i0; i <= i1; i++)
                        for (int j = j0; j <= j1; j++)
                            if (outMost > dress[i, j]) dress[i, j] = outMost;
                });
            farthest = most;
            for (int n = 0; n < course.Count; n++)
            {
                var bounds = course[n].bounds;
                Vector3 lo = L(bounds.min), hi = L(bounds.max);
                if (Mathf.Min(onWall(lo).z, onWall(hi).z) > WallReach || hi.y < 0f || lo.y > top) continue;
                var filter = course[n].GetComponent<MeshFilter>();
                if (filter == null) continue;
                int number = n;
                Each(filter, (i0, i1, j0, j1, nearest, outMost) =>
                {
                    if (nearest > WallReach) return;
                    for (int i = i0; i <= i1; i++)
                        for (int j = j0; j <= j1; j++)
                            if (nearest < near[i, j])
                            {
                                near[i, j] = nearest;
                                who[i, j] = number;
                            }
                });
            }
            float least = float.MaxValue;
            for (int i = 0; i < across; i++)
                for (int j = 0; j < up; j++)
                {
                    if (dress[i, j] <= 0f || near[i, j] == float.MaxValue) continue;
                    float gap = near[i, j] - dress[i, j];
                    if (gap >= least) continue;
                    least = gap;
                    what = "'" + course[who[i, j]].name + "' comes to " + D(near[i, j]) + " m of the wall " + D((i + .5f) * WallCell) + " m along it and " + D((j + .5f) * WallCell) +
                           " m up, where the dressing stands out " + D(dress[i, j]);
                }
            return least;
        }

        // A flat outline (its `count` corners in order) cut at height y, the part above it kept or the part below: its
        // corners into `into`, their number back.
        static int CutAt(Vector3[] outline, int count, float y, bool above, Vector3[] into)
        {
            int kept = 0;
            for (int k = 0; k < count; k++)
            {
                Vector3 p = outline[k], q = outline[(k + 1) % count];
                bool pIn = above ? p.y >= y : p.y <= y, qIn = above ? q.y >= y : q.y <= y;
                if (pIn) into[kept++] = p;
                if (pIn != qIn) into[kept++] = Vector3.Lerp(p, q, (y - p.y) / (q.y - p.y));
            }
            return kept;
        }

        // The hall's dressing (R1061): pictures only, under "RW hall"; seen along each wall, nothing of the course comes as
        // near the wall as the wall's dressing stands out from it (the chests' lids are the nearest); what hangs overhead
        // and what lies on the floor touches nothing of the course, and what lies where pawns fall is no higher than the
        // volume that catches them; and the balcony is out of a leap's reach of every floor.
        static void E10Hall()
        {
            int before = failures.Count;
            var hall = content.Find(N.Hall);
            if (hall == null) { Check(false, "E10 no '" + N.Hall + "' under the content"); return; }
            int colliders = hall.GetComponentsInChildren<Collider>(true).Length, bodies = hall.GetComponentsInChildren<Rigidbody>(true).Length,
                scripts = hall.GetComponentsInChildren<MonoBehaviour>(true).Length;
            Check(colliders == 0 && bodies == 0 && scripts == 0, "E10 the hall's dressing has " + colliders + " colliders, " + bodies + " bodies and " + scripts + " scripts: it is to be pictures only");
            var parts = hall.GetComponentsInChildren<MeshRenderer>(true);
            int unnamed = parts.Count(r => !r.name.StartsWith(N.Hall + " ", StringComparison.Ordinal));
            Check(parts.Length > 100 && unnamed == 0, "E10 " + parts.Length + " parts of the hall's dressing, " + unnamed + " of them not named '" + N.Hall + " ...'");
            long triangles = 0;
            var meshes = new HashSet<Mesh>();
            foreach (var part in parts)
            {
                var mesh = part.GetComponent<MeshFilter>().sharedMesh;
                meshes.Add(mesh);
                for (int s = 0; s < mesh.subMeshCount; s++) triangles += mesh.GetIndexCount(s) / 3;
            }
            var course = CourseBeside(hall);

            // Along each wall.
            float tightest = float.MaxValue;
            string tightestWhat = "";
            foreach (string side in new[] { "W", "E", "S", "N" })
            {
                float least = WallRoom(hall, course, side, out string what, out float farthest);
                Check(least >= WallRoomWanted, "E10 wall " + side + ": " + what + " - " + D(least) + " m between them, " + D(WallRoomWanted) + " wanted");
                Log("E10 wall " + side + ": the dressing stands out " + D(farthest) + " m at most; nearest the course: " + what + (least < float.MaxValue ? " (" + D(least) + " m between them)" : ""));
                if (least >= tightest) continue;
                tightest = least;
                tightestWhat = "wall " + side + ", " + what;
            }

            // Overhead and on the floor: each part's own box against the course's.
            int overhead = 0, lying = 0, touching = 0, tooTall = 0;
            string first = "";
            float lowest = float.MaxValue, fallHalf = F(R.RestHalf) + 1.5f, catchTop = F(R.CatchY1);
            foreach (string group in new[] { N.HallCeiling, N.HallThings })
            {
                var root = hall.Find(group);
                if (root == null || root.childCount == 0) { Check(false, "E10 '" + group + "' is missing or empty"); continue; }
                foreach (var part in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var bounds = part.bounds;
                    Vector3 lo = L(bounds.min), hi = L(bounds.max);
                    if (group == N.HallCeiling)
                    {
                        overhead++;
                        lowest = Mathf.Min(lowest, lo.y);
                    }
                    else
                    {
                        lying++;
                        // Where pawns fall: between the lanes, under the shears, under the rails.
                        float fromMiddle = lo.x <= 0f && hi.x >= 0f ? 0f : Mathf.Min(Mathf.Abs(lo.x), Mathf.Abs(hi.x));
                        if (fromMiddle < fallHalf && hi.y > catchTop + .05f)
                        {
                            tooTall++;
                            if (first.Length == 0) first = "'" + part.name + "' at " + Fmt((lo + hi) * .5f) + " stands " + D(hi.y) + " m high where pawns fall (the catch volume's top " + D(catchTop) + ")";
                        }
                        if (hi.y < .1f) continue;   // a runner: flat on the floor, under whatever stands there
                    }
                    bounds.Expand(.1f);
                    foreach (var other in course)
                    {
                        if (other.name == "RW crown chain" || !other.bounds.Intersects(bounds)) continue;   // the crown hangs from the ceiling
                        touching++;
                        if (first.Length == 0) first = "'" + part.name + "' at " + Fmt((lo + hi) * .5f) + " touches '" + other.name + "'";
                    }
                }
            }
            Check(touching == 0 && tooTall == 0, "E10 " + touching + " parts overhead or on the floor touch the course and " + tooTall + " stand too high where pawns fall, the first: " + first);
            int inChamber = Apart(hall, course, out string chamberFirst, out int chamberParts);
            Check(inChamber == 0, "E10 " + inChamber + " parts of the robe chamber's walls or of its maids touch the course, the first: " + chamberFirst);
            Check(lowest >= F(R.ChandelierFoot) - .01f && F(R.ChandelierFoot) > F(R.RailHubTop) + 1f, "E10 what hangs overhead comes down to " + D(lowest) + " m, the Rules say " + D(F(R.ChandelierFoot)) + " (the last rail's hub: " + D(F(R.RailHubTop)) + ")");

            // The balcony: from every floor a pawn can stand on, a leap falls short of it.
            float nearestReach = 0f, edge = F(R.BalconyEdge);
            string nearestFloor = "";
            foreach (var floor in content.GetComponentsInChildren<CourseFloor>(true))
            {
                var collider = floor.GetComponent<Collider>();
                if (collider == null || collider.isTrigger || floor.GetComponentInParent<Obstacle>(true) != null) continue;
                Vector3 lo = L(collider.bounds.min), hi = L(collider.bounds.max);
                if (hi.y + F(R.JumpRise) < F(R.BalconyY)) continue;   // nobody gets up to the balcony's level from here
                float got = F(R.BalconyReach(Mathf.Max(Mathf.Abs(lo.x), Mathf.Abs(hi.x)), hi.y));
                if (got <= nearestReach) continue;
                nearestReach = got;
                nearestFloor = floor.name;
            }
            float robe = F(R.BalconyReach(R.TopRobeX, R.TopRobeY));
            Check(nearestFloor.Length > 0 && nearestReach < edge - .5f && robe < F(R.ChamberBalconyEdge) - .5f, "E10 the balcony begins " + D(edge) + " m from the middle (" + D(F(R.ChamberBalconyEdge)) + " in the robe chamber); a leap from '" + nearestFloor + "' gets to " + D(nearestReach) + " and one from the top of a robe of the last rail to " + D(robe));

            if (failures.Count == before)
                Pass("E10 the hall's dressing is " + parts.Length + " pictures of " + meshes.Count + " meshes (" + triangles + " triangles drawn) and nothing else; along the walls the course comes no nearer than " +
                     D(tightest) + " m to it (" + tightestWhat + "); the " + overhead + " parts overhead (down to " + D(lowest) + " m) and the " + lying +
                     " on the floor touch nothing of the course, and none stands over the catch volume where pawns fall; nor do the " + chamberParts + " parts of the robe chamber's walls and its maids (but a maid's own bottle); the balcony (" + D(edge) + " m from the middle) is out of reach: a leap from '" +
                     nearestFloor + "' gets to " + D(nearestReach) + " m, one from the top of a robe of the last rail to " + D(robe) + " (the chamber's balcony: " + D(F(R.ChamberBalconyEdge)) + ")");
        }

        // The robe chamber's walls and the giant maids, part by part: how many touch something of the course (each part's
        // own box, a hand's breadth wider) - but the scent bottle a maid holds, which is in her hands.
        static int Apart(Transform hall, List<MeshRenderer> course, out string first, out int parts)
        {
            first = "";
            parts = 0;
            int touching = 0;
            foreach (string group in new[] { N.HallChamber, N.HallMaids })
            {
                var root = hall.Find(group);
                if (root == null || root.childCount == 0) { Check(false, "E10 '" + group + "' is missing or empty"); continue; }
                foreach (var part in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    parts++;
                    var bounds = part.bounds;
                    bounds.Expand(.1f);
                    foreach (var other in course)
                    {
                        if (!other.bounds.Intersects(bounds)) continue;
                        if (other.transform.parent != null && other.transform.parent.name.StartsWith("RW perfume ", StringComparison.Ordinal)) continue;
                        touching++;
                        if (first.Length == 0) first = "'" + part.name + "' at " + Fmt(L(bounds.center)) + " touches '" + other.name + "'";
                    }
                }
            }
            return touching;
        }

        // The ironing board (R1062): its floor from the first rail's tongue to its nose, its long sides open and its south
        // edge railed but at the tongue; every wrinkle standing in its row; every iron on the dress, within the board.
        static void E11Ironing()
        {
            int before = failures.Count;
            float y = F(R.BoardY), half = F(R.BoardHalf), mid = F(R.BoardZ0 + R.NoseZ0) * .5f;
            foreach (var at in new[] { new Vector2(0f, F(R.BoardZ0) + .5f), new Vector2(half - .4f, F(R.BoardZ0) + 1.2f), new Vector2(0f, F(R.BoardZ1) - .5f), new Vector2(F(R.NoseHalf) - .4f, F(R.BoardZ1) - .5f),
                                       new Vector2(-half + 2.4f, F(R.NoseZ0) - .4f) })
            {
                float floor = Down(new Vector3(at.x, y + 4f, at.y));
                Check(Mathf.Abs(floor - y) < .02f, "E11 the ironing board's floor at (" + D(at.x) + ", " + D(at.y) + ") lies at " + D(floor) + ", " + D(y) + " wanted");
            }
            foreach (int side in new[] { -1, 1 })
            {
                float beside = Down(new Vector3(side * (half + .5f), y + 4f, mid));
                Check(float.IsNaN(beside) || beside < y - 3f, "E11 something lies beside the board's " + (side < 0 ? "west" : "east") + " side at " + D(beside));
                Check(!SolidAt(side * (half - .15f), y + .6f, mid), "E11 the board's " + (side < 0 ? "west" : "east") + " side is railed");
                Check(SolidAt(side * (half - 1f), y + .6f, F(R.BoardZ0) + .15f), "E11 the board's south edge is not railed " + (side < 0 ? "west" : "east") + " of the tongue");
            }
            Check(!SolidAt(0f, y + .6f, F(R.BoardZ0) + .15f) && !SolidAt(0f, y + .6f, F(R.BoardZ1) - .15f), "E11 the board is railed where a tongue meets it");
            // The robe's trimmings are solid (R1154, 12-27: RoyalWardrobeBuilder.RobeTrim.cs), about as high as they are drawn, the
            // sleeves past the board's sides too; nobody comes back to life in them.
            foreach (var name in new[] { N.RobeBulk, N.RobeFur, N.RobeCloth })
            {
                var trim = content.Find(name);
                Check(trim != null && trim.TryGetComponent<MeshCollider>(out var solid) && solid.sharedMesh != null && !solid.isTrigger, "E11 '" + name + "' is no solid");
            }
            foreach (var (what, x, z, h) in new[] { ("the collar", -2.1f, 160.5f, .76f), ("the collar", 1.2f, 160.5f, .76f), ("the west sleeve", -5.4f, 162.6f, .8f), ("the east sleeve", 9f, 161.4f, 1.32f),
                                                    ("the east sleeve past the board", 10.2f, 160.2f, 1.08f), ("the west sleeve past the board", -10.2f, 159.3f, .65f), ("the south fur", 0f, 140.75f, .5f), ("the north fur", -2f, 163.6f, .5f) })
            {
                float up = Down(new Vector3(x, y + 4f, z)) - y;
                Check(Mathf.Abs(up - h) < .15f, "E11 " + what + " stands " + D(up) + " m over the board at (" + D(x) + ", " + D(z) + "), " + D(h) + " wanted");
            }
            foreach (int cp in new[] { R.CheckpointBoard, R.CheckpointNose })
                for (int i = -5; i <= 5; i += 2)
                {
                    float x = F(R.CheckpointX[cp]) + i * Mathf.Min(2f, (F(R.CheckpointWidth[cp]) - 1f) / 5f) * .5f, up = Down(new Vector3(x, y + 4f, F(R.CheckpointZ[cp]))) - y;
                    Check(Mathf.Abs(up) < .02f, "E11 CP" + cp + "'s spot at x " + D(x) + " lies " + D(up) + " m over the bare board");
                }
            int ridges = 0, folds = 0;
            for (int row = 0; row < R.RidgeRows; row++)
                for (int col = 0; col < R.RidgeCols; col++)
                {
                    var ridge = content.Find(N.Ridge(row, col));
                    var body = ridge != null ? ridge.GetComponentInChildren<Collider>() : null;
                    if (body == null) continue;
                    ridges++;
                    if (body.TryGetComponent<MeshFilter>(out var look) && look.sharedMesh != null && look.sharedMesh.name == N.RidgeFold) folds++;
                    Vector3 lo = L(body.bounds.min), hi = L(body.bounds.max);
                    Check(Mathf.Abs(hi.y - F(R.BoardY + R.RidgeTall)) < .01f && Mathf.Abs((lo.x + hi.x) * .5f - F(R.RidgeX(col))) < .01f && Mathf.Abs((lo.z + hi.z) * .5f - F(R.RidgeZ(row))) < .01f &&
                          lo.x > -half - .01f && hi.x < half + .01f && lo.z > F(R.FieldZ0) && hi.z < F(R.FieldZ1), "E11 " + N.Ridge(row, col) + " does not stand in its row on the dress");
                }
            Check(ridges == R.RidgeRows * R.RidgeCols, "E11 " + ridges + " wrinkles with a body, " + R.RidgeRows * R.RidgeCols + " wanted");
            for (int i = 0; i < R.IronCount; i++)
            {
                var iron = content.Find(N.Iron(i));
                var body = iron != null ? iron.Find(N.IronBody) : null;
                if (body == null) { Check(false, "E11 no " + N.Iron(i) + " with its body"); continue; }
                Vector3 lo = L(body.GetComponent<Collider>().bounds.min), hi = L(body.GetComponent<Collider>().bounds.max), at = L(iron.position);
                Check(Mathf.Abs(at.x - F(R.IronXAt(i, 0))) < .01f && Mathf.Abs(at.z - F(R.IronZAt(i, 0))) < .01f && Mathf.Abs(at.y - y) < .01f, "E11 " + N.Iron(i) + " rests at " + Fmt(at) + ", the Rules say (" +
                      D(F(R.IronXAt(i, 0))) + ", " + D(y) + ", " + D(F(R.IronZAt(i, 0))) + ")");
                Check(lo.x > -half && hi.x < half && lo.z > F(R.FieldZ0) && hi.z < F(R.FieldZ1) && lo.y > y && Mathf.Abs(hi.y - lo.y - F(R.IronTall)) < .01f, "E11 " + N.Iron(i) + "'s body is not on the dress within the board");
                Check(iron.GetComponentInChildren<YardImpact>(true) != null && iron.GetComponentInChildren<VaultCue>(true) != null, "E11 " + N.Iron(i) + " lacks its shell or its lamp");
            }
            // The gown laid on it (R1064): pictures only, nothing of it higher over the board than under an iron's sole,
            // within the board but for its skirt hanging down the open sides; the wrinkles drawn as its folds, and a pressed
            // wrinkle sinks under its cloth.
            var dress = content.Find(N.Dress);
            int pieces = 0, triangles = 0;
            float clothTop = 0f, hangs = 0f;
            if (dress == null || dress.childCount == 0) Check(false, "E11 no '" + N.Dress + "' on the board");
            else
            {
                Check(dress.GetComponentsInChildren<Collider>(true).Length == 0 && dress.GetComponentsInChildren<Rigidbody>(true).Length == 0, "E11 the dress has colliders or bodies: it is to be pictures only");
                foreach (var filter in dress.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.sharedMesh == null) { Check(false, "E11 '" + filter.name + "' has no mesh"); continue; }
                    pieces++;
                    triangles += filter.sharedMesh.triangles.Length / 3;
                    var drawn = filter.GetComponent<Renderer>().bounds;
                    Vector3 lo = L(drawn.min), hi = L(drawn.max);
                    clothTop = Mathf.Max(clothTop, hi.y - y);
                    hangs = Mathf.Max(hangs, y - lo.y);
                    Check(hi.y > y && hi.y <= y + RoyalWardrobeBuilder.IronLift - .005f, "E11 '" + filter.name + "' stands " + D(hi.y - y) + " m over the board, an iron's sole " + D(RoyalWardrobeBuilder.IronLift));
                    Check(lo.x > -half - .3f && hi.x < half + .3f && lo.z > F(R.BoardZ0) && hi.z < F(R.BoardZ1) && lo.y > y - RoyalWardrobeBuilder.DrapeLong - .6f,
                          "E11 '" + filter.name + "' reaches past the board: " + Fmt(lo) + " to " + Fmt(hi));
                }
                Check(pieces == 3, "E11 the dress is " + pieces + " meshes, 3 wanted (its cloth, its trimmings, its seams)");
            }
            Check(folds == R.RidgeRows * R.RidgeCols, "E11 " + folds + " wrinkles are drawn as the gown's folds, " + R.RidgeRows * R.RidgeCols + " wanted");
            Check(F(R.BoardY + R.RidgeTall - R.RidgeSink) < y + RoyalWardrobeBuilder.ClothLow, "E11 a pressed wrinkle does not sink under the gown's cloth");
            if (failures.Count == before)
                Pass("E11 the ironing board lies " + D(y) + " m up from the first rail's tongue to its nose (" + D(F(R.BoardDeep)) + " m by " + D(2f * half) + "), its long sides open and its south edge railed but at the tongue; " +
                     ridges + " wrinkles stand in " + R.RidgeRows + " rows and the " + R.IronCount + " irons rest on the dress; the gown is " + pieces + " pictures (" + triangles +
                     " triangles), " + D(clothTop) + " m over the board at most (an iron's sole " + D(RoyalWardrobeBuilder.IronLift) + "), its skirt hanging " + D(hangs) + " m down the sides, " +
                     folds + " wrinkles drawn as its folds");
        }

        // The king's sleeves lie over the ironing board's sides (R1154; bots were stuck there 12-27): between a sleeve and the
        // fur on the board's edge there is no slot a pawn sinks into. Rays down, a hand apart, inward from the sleeve's middle:
        // none finds a place lower than what lies on both sides of it.
        static void E13SleeveSlots()
        {
            int before = failures.Count, rays = 0;
            float worst = 0f;
            for (int side = -1; side <= 1; side += 2)
                for (float z = 156.4f; z < 160.45f; z += .1f)
                {
                    var high = new List<float>();
                    for (float x = 10.2f; x > 8.5f; x -= .05f, rays++)
                        high.Add(Physics.SphereCast(W(new Vector3(side * x, F(R.BoardY) + 2.2f, z)), .09f, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore) ? L(hit.point).y - F(R.BoardY) : -6f);
                    for (int i = 0; i < high.Count; i++)
                    {
                        float deep = Mathf.Min(high.Take(i + 1).Max(), high.Skip(i).Max()) - high[i];
                        worst = Mathf.Max(worst, deep);
                        Check(deep < .2f, "E13 beside the " + (side < 0 ? "west" : "east") + " sleeve at x " + D(side * (10.2f - .05f * i)) + ", z " + D(z) + " is a slot " + D(deep) + " m deep");
                    }
                }
            if (failures.Count == before) Pass("E13 no slot between the king's sleeves and the fur on the board's edge: " + rays + " rays, the deepest dip " + D(worst) + " m");
        }

        // P14 (R1154; the user, 12-27: the way through the big trunk was shut by a wall nobody saw, and open where a divider was
        // drawn): the dividers' model lies where they stop people - it spans each solid from end to end and leaves its gap free.
        static void DividersSeen()
        {
            var model = content.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name == "trunk_dividers (model)");
            if (model == null) { Log("P14 not judged: this copy of the project has no models"); return; }
            int before = failures.Count;
            var points = model.sharedMesh.vertices.Select(v => L(model.transform.TransformPoint(v))).ToArray();
            for (int d = 0; d < R.DividerZ.Length; d++)
            {
                float z = F(R.DividerZ[d]), gap = F(R.DividerGapX(d)), wide = F(R.DividerGap), mid = F(R.LaneMid(R.LaneEast)), inside = F(R.ChestIn), side = R.DividerSide(d);
                var own = points.Where(p => Mathf.Abs(p.z - z) < .4f).ToList();
                int inGap = own.Count(p => Mathf.Abs(p.x - gap) < wide * .5f - .12f);
                float near = own.Count == 0 ? 99f : own.Min(p => Mathf.Abs(p.x - (gap - side * wide * .5f))), far = own.Count == 0 ? 99f : own.Min(p => Mathf.Abs(p.x - (mid - side * inside)));
                Check(own.Count > 0 && inGap == 0 && near < .2f && far < .2f, "P14 divider " + (d + 1) + " is not seen where it stops people: " + own.Count + " points of its model, " + inGap + " of them in its gap at x " +
                      D(gap) + ", " + D(near) + " and " + D(far) + " m from its two ends");
            }
            if (failures.Count == before) Pass("P14 the big trunk's " + R.DividerZ.Length + " dividers are seen where they stop people, their gaps free");
        }

        // The scent bottles (R1062): one either side of each rail at the Rules' place, looking at the rail; its box holds
        // every place its scent reaches; and the giant maid behind each (a picture) stands where the Rules put her.
        static void E12Perfume()
        {
            int before = failures.Count, looked = 0;
            var hall = content.Find(N.Hall);
            var maids = hall != null ? hall.Find(N.HallMaids) : null;
            for (int rail = 0; rail < R.RailCount; rail++)
                foreach (int side in new[] { R.SideWest, R.SideEast })
                {
                    string name = N.Perfume(rail, side);
                    var root = content.Find(name);
                    var spray = root != null ? root.GetComponent<WardrobeSpray>() : null;
                    var box = root != null ? root.GetComponent<BoxCollider>() : null;
                    if (spray == null || box == null || !box.isTrigger) { Check(false, "E12 '" + name + "' is not a scent bottle with its box"); continue; }
                    var want = new Vector3(side * F(R.NozzleX), F(R.NozzleY(rail)), F(R.RailZ(rail)));
                    Vector3 looks = frame.InverseTransformDirection(root.forward);
                    Check((L(root.position) - want).magnitude < .01f && Vector3.Angle(looks, new Vector3(-side, 0f, 0f)) < .5f && spray.Rail == rail && spray.Side == side,
                          "E12 '" + name + "' stands at " + Fmt(L(root.position)) + " looking " + Fmt(looks) + ", the Rules say " + Fmt(want) + " looking at the rail");
                    Check(root.Find(N.PerfumeMist) != null && root.Find(N.PerfumeBulb) != null && root.Find(N.PerfumeBottle) != null && root.Find(N.PerfumeLamp(rail, side)) != null, "E12 '" + name + "' lacks its bottle, bulb, puff or lamp");
                    // Every place the Rules say its scent reaches lies in its box.
                    int outside = 0;
                    double centre = R.SprayDegrees(rail, side);
                    for (double off = -R.SprayHalf; off <= R.SprayHalf; off += 2.5)
                        for (double from = R.RailRadius - R.SprayIn; from <= R.RailRadius + R.RobeThick; from += .35)
                            for (double up = -R.SprayUnder; up <= R.RobeTall + R.PawnTall + R.SprayOver; up += .4)
                            {
                                double deg = centre + off, rad = deg * Math.PI / 180;
                                var p = new Vector3(F(R.RailSense[rail] * from * Math.Sin(rad)), F(R.Hem(rail, deg) + up), F(R.RailZ(rail) - from * Math.Cos(rad)));
                                if (!R.InSpray(rail, side, p.x, p.y, p.z)) continue;
                                looked++;
                                if ((box.ClosestPoint(W(p)) - W(p)).sqrMagnitude > 1e-6f) outside++;
                            }
                    Check(outside == 0, "E12 " + outside + " places '" + name + "''s scent reaches lie outside its box");
                    bool maid = false;
                    var stand = new Vector3(side * F(R.MaidX), F(R.MaidStool(rail)), F(R.RailZ(rail)));
                    if (maids != null)
                        foreach (Transform child in maids)
                            maid |= child.name == "RW hall maid" && (L(child.position) - stand).magnitude < .01f;
                    Check(maid, "E12 no maid stands behind '" + name + "' at " + Fmt(stand));
                }
            Check(R.NozzleX > R.RailRadius + R.RobeThick / 2 + 2 && R.MaidX - R.NozzleX > 4 && R.MaidX + .26 * R.MaidTall < R.WideHalf - R.BalconyDeep, "E12 the bottles and the maids do not fit between the rails and the chamber's walls");
            if (failures.Count == before)
                Pass("E12 " + 2 * R.RailCount + " scent bottles stand " + D(F(R.NozzleX)) + " m either side of the rails, " + D(F(R.NozzleY(0))) + " and " + D(F(R.NozzleY(R.RailCount - 1))) +
                     " m up, looking at them, each with its bottle, bulb, puff and lamp and a giant maid " + D(F(R.MaidTall)) + " m tall behind it; their boxes hold every place the scent reaches (" + looked + " looked at)");
        }

        // P12 (Play): the same along the two long walls with every mover where the clock puts it - the big trunk's lid thrown
        // open is the one that comes near (E10 sees it shut).
        static void HallClear(double at)
        {
            var hall = content.Find(N.Hall);
            if (hall == null) { Check(false, "P12 no '" + N.Hall + "' under the content"); return; }
            Physics.SyncTransforms();
            var course = CourseBeside(hall);
            int before = failures.Count;
            float tightest = float.MaxValue;
            string tightestWhat = "";
            foreach (string side in new[] { "W", "E" })
            {
                float least = WallRoom(hall, course, side, out string what, out float _);
                Check(least >= WallRoomWanted, "P12 wall " + side + ": " + what + " - " + D(least) + " m between them, " + D(WallRoomWanted) + " wanted (" + Clock(at) + ")");
                if (least >= tightest) continue;
                tightest = least;
                tightestWhat = "wall " + side + ", " + what;
            }
            int inChamber = Apart(hall, course, out string chamberFirst, out int _);
            Check(inChamber == 0, "P12 " + inChamber + " parts of the robe chamber's walls or of its maids touch the course, the first: " + chamberFirst + " (" + Clock(at) + ")");
            if (failures.Count == before)
                Pass("P12 with the big trunk's lid thrown open (" + D(F(1 - R.TrunkLid(at))) + " of its way, " + Clock(at) + ") the course comes no nearer than " + D(tightest) + " m to the long walls' dressing (" + tightestWhat + ")");
        }

        // ------------------------------------------------------------------ Play

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Wardrobe (Play)", false, 210)]
        public static void RunPlayMenu() => RunPlayBatch();

        public static void RunPlayBatch()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Header("Play", "the wardrobe alone in Play Mode at " + Fmt(PlayEntry) + ", seed " + PlaySeed + ", the clock frozen at chosen times: P1 every body kinematic, " +
                   "P3-P8 the movers' poses against RoyalWardrobeRules, P10 three wardrobes judged by hand and back as they were, P11 what every machine does to people tried on " +
                   "a stand-in body, P12 the big trunk's lid thrown open clear of the walls' dressing, P13 the irons, the wrinkles and the scent bottles' puffs by the clock, P9 no error logged, and pictures.\nNot a play test with people and not online.");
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
                        DividersSeen();
                        Plan();
                        phase = 2; shot = -1;
                        return;
                    case 2:
                        if (shot >= 0 && !posed)
                        {
                            if (!Held()) return;
                            Poses(shots[shot].At, shots[shot].What);
                            if (shot == 0) HallClear(shots[shot].At);   // the trunk's lid stands open at the first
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
            // For the pictures only: the roof is taken off and the hall's ceiling with it (HallPicture puts both back for
            // its own), and the tall walls and their dressing cast no shadow over the hall.
            foreach (var renderer in content.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.name == "RW roof") renderer.enabled = false;
                else if (renderer.name.StartsWith("RW wall", StringComparison.Ordinal) || renderer.name.Contains("lintel") || renderer.name.StartsWith(N.Hall + " ", StringComparison.Ordinal))
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            Roofed(false);
            Log("Placed at " + Fmt(PlayEntry) + ", slot " + Slot + ", seed " + PlaySeed + ", the round's start " + StartLead + " s before T0");
        }

        // P1: every body of the wardrobe is kinematic (the movers', the roof doors' and the piles'), and the round's seed has
        // reached the wardrobe.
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
            // The crown up and the earrings creeping; then the crown down, the earrings swung out and the trunk shut; then
            // the rings lying over and the trunk's lid coming up.
            double up = Or(Next(T0, .05, 60, t => R.CrownHeight(t) >= R.CrownLift && R.EarringShare(t) <= 0 && R.TrunkLid(t) <= 0 && R.RingLean(0, t, PlaySeed) < 25), T0 + .2);
            double shut = Or(Next(up, .05, 120, t => R.CrownHeight(t) <= 0 && R.EarringShare(t) >= 1 && R.TrunkShutAt(t) && R.TrunkShutAt(t + .3)), up + 8);
            double lean = Or(Next(shut, .02, 60, t => R.RingLean(0, t, PlaySeed) > 60 && R.TrunkLid(t) > .3 && R.TrunkLid(t) < .7), shut + 3);
            // The shears: the first pair wide open; and the moment its points meet the second's.
            double wide = Or(Next(lean, .02, 2 * R.ShearCycle, t => R.ShearAngle(0, t) >= R.ShearOpen && R.ShearAngle(0, t + .3) >= R.ShearOpen), lean + 4);
            double meet = Or(Next(wide, .02, 2 * R.ShearCycle, t => R.TipDistanceAt(t) < .6 && R.ShearAngle(0, t) > 2 && R.ShearAngle(1, t) < 1), wide + 4);
            double half = Or(Next(meet, .02, 2 * R.ShearCycle, t => R.ShearAngle(1, t) > 28 && R.ShearAngle(1, t) < 34 && R.ShearRate(1, t) < 0), meet + 6);
            // The first rail's maid on the side its robes go up puffing at a robe before her.
            int maid = R.RailUpSide(0);
            double puff = Or(Next(half, .02, 120, t => R.SprayShare(0, maid, t) >= 1 && R.SprayOn(0, maid, t + .3) &&
                                  Enumerable.Range(0, R.RobeCount).Any(k => !R.RobeEmpty(0, k, PlaySeed) && Math.Abs(R.RobeAngle(0, k, t) - 90) < 4)), half + 5);
            float y = F(R.ChestY), w = F(R.LaneMid(R.LaneWest)), e = F(R.LaneMid(R.LaneEast)), sz = F(R.LandZ1 + R.TableZ0) * .5f;
            shots = new[]
            {
                new Shot { At = up, What = "the crown up, the earrings close in, the trunk open", Pictures = () =>
                {
                    Top("01_top_south", 32f, 36f);
                    Top("02_top_north", 96f, 36f);
                    Picture("03_terraces_from_the_doorway", new Vector3(0f, 5.5f, 1.2f), new Vector3(0f, 4.6f, 14f), 72f);
                    Picture("04_the_fork_both_lanes", new Vector3(0f, y + 12f, 6f), new Vector3(0f, y - 3f, 34f), 70f);
                    Picture("05_the_fork_at_the_camera", new Vector3(0f, y + 2.4f, 12f), new Vector3(0f, y + .6f, 24f), 75f);
                    Picture("06_ring_chest", new Vector3(w, y + 2.6f, 15.6f), new Vector3(w, y + .8f, 24f), 66f);
                    Picture("07_ring_chest_from_above", new Vector3(w + 9f, y + 12f, 15f), new Vector3(w, y, 27f), 55f);
                    Picture("08_first_ring", new Vector3(F(R.RingX(0)), y + 1.7f, F(R.RingZ[0]) - 4.2f), new Vector3(F(R.RingX(0)), y + 1.1f, F(R.RingZ[0])), 60f);
                    Picture("09_scepter", new Vector3(w, y + 2.6f, 36.2f), new Vector3(w, y + .2f, 46f), 66f);
                    Picture("10_crown_up", new Vector3(w, y + 2.6f, 48.5f), new Vector3(w, y + 1f, 56f), 70f);
                    Picture("11_tiara_chest", new Vector3(e, y + 2.6f, 15.6f), new Vector3(e, y + .8f, 24f), 66f);
                    Picture("12_tiara_chest_from_above", new Vector3(e - 9f, y + 12f, 15f), new Vector3(e, y, 26f), 55f);
                    Picture("13_earrings_close_in", new Vector3(e, y + 3f, 32f), new Vector3(e, y + .8f, 40.5f), 66f);
                    Picture("14_trunk_open", new Vector3(e, y + 4.2f, 43.5f), new Vector3(e, y + .4f, 54f), 66f);
                    Picture("15_trunk_open_from_above", new Vector3(e - 10f, y + 13f, 44f), new Vector3(e, y, 54f), 55f);
                    Picture("16_lanes_from_the_side", new Vector3(0f, y + 8f, 61f), new Vector3(0f, y - 2f, 34f), 80f);
                    Picture("17_landing_and_rail_1", new Vector3(0f, y + 3f, 58f), new Vector3(0f, y + 3.4f, 72f), 72f);
                    Picture("18_rails_from_above", new Vector3(13.5f, 29f, 58f), new Vector3(-2f, 11f, 92f), 62f);
                    // The hall as a room (R1061), under its roof.
                    HallPicture("50_hall_from_the_doorway", new Vector3(0f, 1.5f, 1.2f), new Vector3(0f, 10f, 45f), 78f);
                    HallPicture("51_hall_from_the_fork", new Vector3(0f, y + 2.2f, 14.5f), new Vector3(0f, y + 2.8f, 70f), 78f);
                    HallPicture("52_hall_wall_from_the_east_lane", new Vector3(e, y + 1.8f, 30f), new Vector3(-F(R.HallHalf), y + 4.8f, 44f), 72f);
                    HallPicture("53_hall_from_the_shears", new Vector3(0f, y + 2f, 70f), new Vector3(0f, y + 4.8f, 120f), 78f);
                    HallPicture("54_hall_floor_under_the_shears", new Vector3(0f, y + 2.3f, 64f), new Vector3(0f, 0f, 82f), 78f);
                    HallPicture("55_hall_balcony_and_alcove", new Vector3(-6.5f, 20.4f, 74.5f), new Vector3(-F(R.HallHalf), 20.6f, 76.4f), 58f);
                    Picture("34_ironing_board_from_its_south_end", new Vector3(0f, F(R.BoardY) + 2.6f, F(R.BoardZ0) + .6f), new Vector3(0f, F(R.BoardY) + .4f, F(R.NoseZ0)), 74f);
                    Picture("35_ironing_board_from_above", new Vector3(15f, F(R.BoardY) + 17f, F(R.BoardZ0) - 5f), new Vector3(0f, F(R.BoardY), F(R.BoardZ0 + R.BoardZ1) * .5f), 60f);
                    Picture("36_rail_1_and_its_bottles", new Vector3(0f, F(R.RestY(0)) + 9f, F(R.TableZ0) - 6f), new Vector3(0f, F(R.NozzleY(0)), F(R.RailZ(0))), 78f);
                    HallPicture("58_maids_of_rail_1_from_the_table", new Vector3(0f, F(R.RestY(0)) + 1.9f, F(R.TableZ0) + 1f), new Vector3(0f, F(R.NozzleY(0)) + 1f, F(R.RailZ(0))), 84f);
                    HallPicture("59_east_maid_close", new Vector3(3f, F(R.NozzleY(0)) + 2f, F(R.RailZ(0)) - 9f), new Vector3(F(R.MaidX), F(R.NozzleY(0)) - 2f, F(R.RailZ(0))), 62f);
                    HallPicture("60_chamber_from_the_board", new Vector3(0f, F(R.BoardY) + 1.9f, F(R.FieldZ0) - 1f), new Vector3(0f, F(R.BoardY) + 5f, F(R.HallZ1)), 84f);
                    HallPicture("61_chamber_from_its_corner", new Vector3(-F(R.WideHalf) + 3f, 24f, F(R.WideZ0) + 3f), new Vector3(6f, 9f, F(R.RailZ(1))), 72f);
                    HallPicture("56_hall_north_end", new Vector3(0f, F(R.RestY(2)) + 1.9f, F(R.RailZ(1))), new Vector3(0f, F(R.ExitY) + 4.2f, F(R.HallZ1)), 75f);
                    HallPicture("57_hall_gate", new Vector3(0f, F(R.ExitY) + 1.8f, F(R.RestZ0(R.RailCount)) + .5f), new Vector3(0f, F(R.ExitY) + 5.2f, F(R.HallZ1)), 78f);
                } },
                new Shot { At = shut, What = "the crown down, the earrings swung out, the trunk shut", Pictures = () =>
                {
                    Picture("20_crown_down", new Vector3(w, y + 2.6f, 48.5f), new Vector3(w, y + 1f, 56f), 70f);
                    Picture("21_earrings_swung_out", new Vector3(e, y + 3f, 32f), new Vector3(e, y + .8f, 40.5f), 66f);
                    // Off the lane's middle and past the earring tree: its pole stood before the lens.
                    Picture("22_trunk_shut", new Vector3(e - 2.4f, y + 4.6f, 44.2f), new Vector3(e, y + 1f, 54f), 66f);
                    for (int rail = 0; rail < R.RailCount; rail++)
                    {
                        float ry = F(R.RestY(rail)), rz = F(R.RestZ1(rail));
                        Picture("23_rail_" + (rail + 1) + "_at_the_camera", new Vector3(0f, ry + 2.4f, rz - 4.5f), new Vector3(0f, ry + 2.2f, rz + 3f), 66f);
                    }
                    Picture("24_gate", new Vector3(0f, F(R.ExitY) + 2.6f, F(R.RestZ0(R.RailCount)) - 1f), new Vector3(0f, F(R.ExitY) + 3f, F(R.HallZ1)), 70f);
                } },
                new Shot { At = lean, What = "the first ring lying over, the trunk's lid on its way", Pictures = () =>
                {
                    Picture("25_first_ring_lying_over", new Vector3(F(R.RingX(0)), y + 1.7f, F(R.RingZ[0]) - 4.2f), new Vector3(F(R.RingX(0)), y + 1.1f, F(R.RingZ[0])), 60f);
                    Picture("26_trunk_lid_moving", new Vector3(e - 10f, y + 8f, 43f), new Vector3(e, y + 1f, 54f), 60f);
                    // Each rail's robe nearest its south point, from the front.
                    for (int rail = 0; rail < R.RailCount; rail++)
                    {
                        double best = 999, a = 0;
                        for (int k = 0; k < R.RobeCount; k++)
                        {
                            double deg = R.RobeAngle(rail, k, lean), off = Math.Abs(R.Wrap(deg + 180, 360) - 180);
                            if (R.RobeEmpty(rail, k, PlaySeed) || off >= best) continue;
                            best = off;
                            a = deg;
                        }
                        var foot = new Vector3(F(R.RailPointX(rail, a)), F(R.Hem(rail, a)), F(R.RailPointZ(rail, a)));
                        var front = Quaternion.Euler(0f, F(R.RailYaw(rail, a)), 0f) * Vector3.forward;
                        Picture("27_robe_of_rail_" + (rail + 1), foot + front * 4.6f + Vector3.up * 2f, foot + Vector3.up * 1.8f, 50f);
                    }
                } },
                new Shot { At = wide, What = "the first pair of shears wide open", Pictures = () =>
                {
                    Picture("40_shears_first_wide_open_from_above", new Vector3(13f, y + 19f, F(R.LandZ1) - 6f), new Vector3(0f, y, sz), 62f);
                    Picture("41_shears_first_wide_open_from_the_landing", new Vector3(0f, y + 2.6f, F(R.LandZ0) + .8f), new Vector3(0f, y + .3f, F(R.ShearZ[0]) + 4f), 72f);
                    // R1102: a blade and the other arm's handle, wide open, from straight above and from a pawn's eyes on the landing's corner.
                    Top("63_shears_first_wide_open_straight_down", F(R.ShearZ[0]), 19f);
                    Picture("64_shears_first_wide_open_blade_and_handle", new Vector3(-3.2f, y + 1.8f, F(R.LandZ1) - .6f), new Vector3(-6f, y + .2f, F(R.ShearZ[0])), 70f);
                } },
                new Shot { At = meet, What = "the first pair nearly shut, the second just opening: the points meet", Pictures = () =>
                {
                    Picture("42_shears_points_meet_from_above", new Vector3(13f, y + 19f, F(R.LandZ1) - 6f), new Vector3(0f, y, sz), 62f);
                    // Beside the boss's lamp post, not behind it (the lamp filled the first picture).
                    Picture("43_shears_points_meet_from_the_first_boss", new Vector3(1.7f, y + 2.4f, F(R.ShearZ[0]) - 1.2f), new Vector3(.4f, y + .2f, F(R.ShearZ[1])), 72f);
                    Top("44_shears_top", sz, 17f);
                } },
                new Shot { At = half, What = "the second pair half shut: its loops a jump from the cutting table", Pictures = () =>
                {
                    Picture("45_shears_second_half_shut_from_its_boss", new Vector3(1.7f, y + 2.6f, F(R.ShearZ[1]) - .8f), new Vector3(.4f, y + .3f, F(R.TableZ0) + 2f), 72f);
                    Picture("46_shears_second_half_shut_from_above", new Vector3(-13f, y + 17f, F(R.TableZ1) + 5f), new Vector3(0f, y, F(R.ShearZ[1])), 60f);
                } },
                new Shot { At = puff, What = "a maid of the first rail puffing scent at a robe before her", Pictures = () =>
                {
                    float ny = F(R.NozzleY(0)), rz = F(R.RailZ(0));
                    HallPicture("47_puff_of_scent_from_the_table", new Vector3(-maid * 3f, F(R.RestY(0)) + 2.2f, F(R.TableZ1) - .5f), new Vector3(maid * F(R.RailRadius), ny, rz), 72f);
                    // From the rail's middle: what a pawn behind the robe sees of it.
                    HallPicture("48_puff_of_scent_from_behind_the_robe", new Vector3(maid * 1f, ny + .8f, rz - 1.5f), new Vector3(maid * F(R.NozzleX), ny, rz), 78f);
                    HallPicture("49_maid_and_robes_from_the_side", new Vector3(maid * 9f, ny + 3f, rz - 13f), new Vector3(maid * 9f, ny - 1f, rz), 70f);
                    Picture("62_irons_at_work", new Vector3(-12f, F(R.BoardY) + 9f, F(R.FieldZ0) - 6f), new Vector3(0f, F(R.BoardY), F(R.IronOvalZ)), 62f);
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
            void At(string id, string name, Vector3 want, Quaternion? turn = null)
            {
                var part = content.Find(name);
                if (part == null) { Check(false, id + " no " + name); return; }
                Near(id + " " + name, L(part.position), want, t);
                if (turn.HasValue)
                {
                    float off = Quaternion.Angle(Quaternion.Inverse(frame.rotation) * part.rotation, turn.Value);
                    Check(off < .3f, id + " " + name + " is turned " + off.ToString("0.0", CultureInfo.InvariantCulture) + " degrees off the Rules (" + Clock(t) + ")");
                }
                read++;
            }
            float y = F(R.ChestY), w = F(R.LaneMid(R.LaneWest)), e = F(R.LaneMid(R.LaneEast));
            // P3: the rings, the staff, the scepters, the crown.
            for (int i = 0; i < R.RingCount; i++)
                At("P3", N.Ring(i), new Vector3(F(R.RingX(i)), y + F(R.RingRise), F(R.RingZ[i])), Quaternion.Euler(F(R.RingFace(i, t, PlaySeed)), 0f, 0f));
            for (int lane = 0; lane < R.Lanes; lane++)
                At("P3", N.Scepter(lane), new Vector3(F(R.ScepterX(lane, R.ScepterLong(lane) / 2)), F(R.ScepterY), F(R.ScepterZ(lane, R.ScepterLong(lane) / 2))),
                   Quaternion.Euler(0f, F(R.ScepterYaw(lane)), 0f) * Quaternion.Euler(0f, 0f, F(R.ScepterRoll(lane, t))));
            At("P3", N.Staff, new Vector3(w, F(R.StaffY), F(R.StaffZ)), Quaternion.Euler(0f, F(R.StaffAngle(t)), 0f));
            At("P3", N.Crown, new Vector3(w, y + F(R.CrownHeight(t)), F(R.CrownZ)));
            // P4: the tiaras, the earrings.
            for (int i = 0; i < R.TiaraCount; i++) At("P4", N.Tiara(i), new Vector3(e + F(R.TiaraX(i, t)), y, F(R.TiaraZ[i])));
            for (int i = 0; i < R.EarringCount; i++)
            {
                double a = R.EarringAngle(i, t) * Math.PI / 180, reach = R.EarringReach(t);
                At("P4", N.Earring(i), new Vector3(e + F(reach * Math.Sin(a)), y + F(R.EarringRise), F(R.EarringZ + reach * Math.Cos(a))));
            }
            // P5: the big trunk - its lid, its rattle, its doors.
            var lid = content.Find(N.TrunkLid);
            var shake = new Vector3(F(R.TrunkShakeX(t, PlaySeed)), 0f, F(R.TrunkShakeZ(t, PlaySeed)));
            At("P5", N.TrunkShell, new Vector3(e, y, F(R.TrunkZ0 + R.TrunkZ1) * .5f) + shake);
            float leans = Mathf.Abs(Mathf.DeltaAngle(0f, (Quaternion.Inverse(frame.rotation) * lid.rotation).eulerAngles.z)), shutShare = F(R.TrunkLid(t));
            Check(shutShare >= 1f ? leans < .3f : shutShare <= 0f ? leans > 95f : leans > .3f, "P5 the trunk's lid leans " + leans.ToString("0", CultureInfo.InvariantCulture) + " degrees, shut " + D(shutShare) + " by the Rules (" + Clock(t) + ")");
            foreach (string door in new[] { N.TrunkDoorS, N.TrunkDoorN })
                Check(content.Find(door).GetComponent<BoxCollider>().enabled == R.TrunkShutAt(t), "P5 '" + door + "' is " + (R.TrunkShutAt(t) ? "open though the trunk is shut" : "shut though the trunk is open") + " (" + Clock(t) + ")");
            // P6: the hangers and their robes on the three rails (a robe whose hanger is empty this round is put away).
            int away = 0;
            for (int rail = 0; rail < R.RailCount; rail++)
                for (int k = 0; k < R.RobeCount; k++)
                {
                    double a = R.RobeAngle(rail, k, t);
                    var hung = new Vector3(F(R.RailPointX(rail, a)), F(R.Hem(rail, a)), F(R.RailPointZ(rail, a)));
                    var turn = Quaternion.Euler(0f, F(R.RailYaw(rail, a)), 0f);
                    bool empty = R.RobeEmpty(rail, k, PlaySeed);
                    if (empty) away++;
                    At("P6", N.Hanger(rail, k), hung, turn);
                    At("P6", N.Robe(rail, k), empty ? new Vector3(0f, -StowedDrop, F(R.RailZ(rail))) : hung, turn);
                }
            // P7: the two pairs of shears - each arm turned as far as the Rules say, its handles as far from its floor's mouth
            // (R1102: the loops and the shanks, from the open part of the floor's edge), the points as far apart.
            for (int i = 0; i < R.ShearCount; i++)
            {
                double angle = R.ShearAngle(i, t);
                foreach (int side in new[] { -1, 1 })
                    At("P7", N.ShearArm(i, side), new Vector3(F(R.ShearX), F(R.ShearY), F(R.ShearZ[i])), Quaternion.Euler(0f, (R.ShearFace[i] > 0 ? 0f : 180f) + side * F(angle), 0f));
                var floor = content.Find(i == 0 ? N.Landing : N.Table);
                var arm = content.Find(N.ShearArm(i, 1));
                if (floor == null || arm == null) continue;
                var slab = floor.GetComponent<Collider>();
                // The floor's edge toward the pair, open ShearMouth either side of the middle line.
                float edge = i == 0 ? L(slab.bounds.max).z : L(slab.bounds.min).z, mouthHalf = F(R.ShearMouth), gap = float.MaxValue;
                float ToMouth(Vector3 local)
                {
                    var q = L(arm.TransformPoint(local));
                    return new Vector2(q.x - Mathf.Clamp(q.x, -mouthHalf, mouthHalf), q.z - edge).magnitude;
                }
                for (int k = 0; k < 72; k++) gap = Mathf.Min(gap, ToMouth(new Vector3(F(R.LoopX(5.0 * k, true)), 0f, F(R.LoopZ(5.0 * k, true)))));
                for (int k = 0; k < R.ShankOutlineX.Length; k++)
                {
                    int n = (k + 1) % R.ShankOutlineX.Length;
                    for (int m = 0; m <= 20; m++)
                        gap = Mathf.Min(gap, ToMouth(new Vector3(F(R.ShankOutlineX[k] + (R.ShankOutlineX[n] - R.ShankOutlineX[k]) * m / 20.0), 0f, F(R.ShankOutlineZ[k] + (R.ShankOutlineZ[n] - R.ShankOutlineZ[k]) * m / 20.0))));
                }
                Check(Mathf.Abs(gap - F(R.HandleGap(angle))) < .12f, "P7 pair " + (i + 1) + "'s handles are " + D(gap) + " m from its floor's mouth, " + D(F(R.HandleGap(angle))) + " by the Rules (" + Clock(t) + ")");
            }
            {
                Transform first = content.Find(N.ShearArm(0, R.ArmOn(0, 1))), second = content.Find(N.ShearArm(1, R.ArmOn(1, 1)));
                float apart = float.MaxValue;
                if (first != null && second != null)
                    for (int i = 0; i <= 4; i++)
                        for (int k = 0; k <= 4; k++)
                        {
                            float xi = F(R.BladeSeam / 2 + (R.BladeTip - R.BladeSeam / 2) * i / 4.0), xk = F(R.BladeSeam / 2 + (R.BladeTip - R.BladeSeam / 2) * k / 4.0);
                            var a = first.TransformPoint(new Vector3(R.ArmOn(0, 1) * xi, 0f, F(R.BladeLength)));
                            var c = second.TransformPoint(new Vector3(R.ArmOn(1, 1) * xk, 0f, F(R.BladeLength)));
                            apart = Mathf.Min(apart, (a - c).magnitude);
                        }
                Check(Mathf.Abs(apart - F(R.TipDistanceAt(t))) < .05f, "P7 the two pairs' east points are " + D(apart) + " m apart, " + D(F(R.TipDistanceAt(t))) + " by the Rules (" + Clock(t) + ")");
            }
            // P8: the racks on their galleries' front strips.
            for (int g = 0; g < R.Storeys; g++) At("P8", N.Rack(g), new Vector3(F(R.RackX(g, t)), F(R.GalleryY(g)), F(R.GalleryZ0(g) + R.RackStrip / 2)));
            // P13: the irons on their paths, and the wrinkles under them pressed as flat as the Rules say.
            for (int i = 0; i < R.IronCount; i++)
                At("P13", N.Iron(i), new Vector3(F(R.IronXAt(i, t)), F(R.BoardY), F(R.IronZAt(i, t))), Quaternion.Euler(0f, F(R.IronYaw(i, t)), 0f));
            int flat = 0;
            for (int row = 0; row < R.RidgeRows; row++)
                for (int col = 0; col < R.RidgeCols; col++)
                {
                    At("P13", N.Ridge(row, col), new Vector3(F(R.RidgeX(col)), F(R.RidgeTop(row, col, t) - R.RidgeTall), F(R.RidgeZ(row))));
                    if (R.RidgeFlat(row, col, t) >= 1) flat++;
                }
            // The scent bottles' puffs: shown while the Rules say one lasts.
            for (int rail = 0; rail < R.RailCount; rail++)
                foreach (int side in new[] { R.SideWest, R.SideEast })
                {
                    var bottle = content.Find(N.Perfume(rail, side));
                    var mist = bottle != null ? bottle.Find(N.PerfumeMist) : null;
                    if (mist == null) { Check(false, "P13 no puff under " + N.Perfume(rail, side)); continue; }
                    bool on = R.SprayShare(rail, side, t) > 0;
                    Check(mist.gameObject.activeSelf == on, "P13 " + N.Perfume(rail, side) + "'s puff is " + (on ? "hidden though one lasts" : "shown though none lasts") + " (" + Clock(t) + ")");
                }
            if (failures.Count == before)
                Pass("P3-P8, P13 " + read + " movers stand where the Rules say at " + Clock(t) + " (" + what + "): ring 1 leans " + R.RingLean(0, t, PlaySeed).ToString("0", CultureInfo.InvariantCulture) +
                     " degrees, the staff points " + R.StaffAngle(t).ToString("0", CultureInfo.InvariantCulture) + ", the scepters have rolled " + R.ScepterRoll(R.LaneWest, t).ToString("0", CultureInfo.InvariantCulture) + " and " +
                     R.ScepterRoll(R.LaneEast, t).ToString("0", CultureInfo.InvariantCulture) + ", the crown hangs " + D(F(R.CrownHeight(t))) + " m up, the trunk is " +
                     (R.TrunkShutAt(t) ? "shut" : "not shut") + ", the shears stand " + R.ShearAngle(0, t).ToString("0", CultureInfo.InvariantCulture) + " and " +
                     R.ShearAngle(1, t).ToString("0", CultureInfo.InvariantCulture) + " degrees open, their points " + D(F(R.TipDistanceAt(t))) + " m apart; " + away + " robes put away; " + flat + " wrinkles pressed flat");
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
                if (judged ? R.DoorPhase(bytes[i]) != R.DoorOpen || Math.Abs(R.DoorSince(bytes[i]) - R.DoorSince(want)) > .2 : bytes[i] != 0) odd++;
            }
            Check(block.Written == R.WardrobeTotal && odd == 0, "P10 the wardrobes' state is " + BitConverter.ToString(bytes) + " (" + block.Written + " bytes)");
            if (failures.Count == before)
                Pass("P10 judged by hand: wardrobe " + Name(trueLow) + " (true) opened its roof door " + swung.ToString("0", CultureInfo.InvariantCulture) + " degrees under a green lamp, " +
                     Name(falseLow) + " (false) filled with its hat boxes under a red one, " + Name(trueNext) + " (true) opened; nothing else moved or lit; state " + BitConverter.ToString(bytes));
            Picture("30_terraces_judged", new Vector3(0f, 5.5f, 1.2f), new Vector3(0f, 3f, 12f), 72f);
            Picture("31_true_wardrobe_from_its_doorway", new Vector3(tx - 1.2f, y0 + 1.1f, front - 1.6f), new Vector3(tx, y0 + 1.6f, front + 2f), 70f);
            Picture("32_false_wardrobe_spilled", new Vector3(fx + 1.2f, y0 + 1.1f, front - 1.8f), new Vector3(fx, y0 + 1f, front + 1f), 70f);
            Picture("33_terraces_from_above", new Vector3(14f, 22f, 2f), new Vector3(0f, 4f, 13f), 60f);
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
        // (which is why the WardrobeDoors, not a YardImpact, reaches it). It can be held off by a part that keeps touching it
        // (IMiniGamePawn.AddVelocity: WardrobeTouch; nothing else of that interface means anything on a capsule) and put
        // somewhere else (Teleport: the big trunk). The vault's checks' Probe, kept small. Not a ragdoll: it never steps,
        // stands up or grips - what a hit FEELS like only a person can tell.
        sealed class Probe : MonoBehaviour, ICharacterDriver, IHitReceiver, IMiniGamePawn, IStatusReceiver
        {
            public Rigidbody Body;
            public bool Holding;
            public int Hits, Staggers;
            public Vector3 FirstPush;
            public float FirstDown = -1f, FirstAt = -1f, StaggerSeconds = -1f;
            public bool FirstDrop;
            public int Teleports;
            public Vector3 TeleportedTo;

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

            // `position` is the ground point, as a pawn's is.
            public void Teleport(Vector3 position, Quaternion rotation)
            {
                Teleports++;
                TeleportedTo = position;
                Vector3 hips = position + Vector3.up * (float)R.PawnHips;
                transform.SetPositionAndRotation(hips, rotation);
                Body.position = hips;
                if (!Body.isKinematic) Body.linearVelocity = Vector3.zero;
            }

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
            float y = F(R.ChestY), w = F(R.LaneMid(R.LaneWest)), e = F(R.LaneMid(R.LaneEast));

            // 1-6 A ring, at each of its speeds, catches with its band whoever stands before it (and behind it): driven off to
            // the side they are on at that speed's push and down as long as that speed lays them. The moment is one when
            // the band is just about to pass the place.
            string[] speeds = { "slow", "even", "fast" };
            for (int p = 0; p < R.RingRates; p++)
                foreach (int way in new[] { -1, 1 })
                {
                    int pace = p, side = way, ring = 0;
                    bool onward = R.RingWay(ring, seed) > 0;
                    double at = Next(basis, .01, 40 * R.RingCycle, t =>
                    {
                        if (R.RingPace(ring, t, seed) != pace || R.RingPace(ring, t + 1.3, seed) != pace) return false;
                        double a = R.Wrap(R.RingFace(ring, t, seed), 180);
                        return side < 0 ? (onward ? a > 2 && a < 14 : a > 74 && a < 88) : onward ? a > 92 && a < 104 : a > 166 && a < 178;
                    });
                    trials.Add(new Trial
                    {
                        Name = "ring 1, " + speeds[pace] + ", on a pawn standing " + (side < 0 ? "before it" : "behind it"), From = at, Seconds = 2f,
                        Begin = () => Stand(new Vector3(F(R.RingX(ring)), y + .01f, F(R.RingZ[ring]) + side * .78f), false),
                        Judge = probe =>
                        {
                            if (!HitBy(N.Ring(ring), out var hit)) return "the ring did not touch it (hits " + probe.Hits + ")";
                            float off = InFrame(hit.Push).z * side;
                            if (Mathf.Abs(off - F(R.RingPush[pace])) > .1f) return "driven off at " + D(off) + " m/s, " + R.RingPush[pace] + " wanted";
                            return Mathf.Abs(hit.Down - F(R.RingDown[pace])) > .05f ? "down " + D(hit.Down) + " s, " + R.RingDown[pace] + " wanted" : null;
                        },
                    });
                }

            // 7, 8 The crown comes down on whoever is under its rim: out to whoever is on its outer half, in to its inner half.
            foreach (int inward in new[] { -1, 1 })
            {
                int toward = inward;
                float rim = F(R.CrownZ - R.CrownOuter + R.CrownBand / 2);
                trials.Add(new Trial
                {
                    Name = "the crown on a pawn under its rim's " + (toward < 0 ? "outer" : "inner") + " half",
                    From = Next(basis, .01, 2 * R.CrownCycle, t => R.CrownHeight(t) >= R.CrownLift && !R.CrownBites(t) && R.CrownBites(t + .3)), Seconds = 1.2f,
                    Begin = () => Stand(new Vector3(w, y + .01f, rim + toward * .12f), false),
                    Judge = probe =>
                    {
                        if (!HitBy(N.Crown, out var hit)) return "the crown did not touch it (hits " + probe.Hits + ")";
                        float off = InFrame(hit.Push).z * toward;
                        return Mathf.Abs(off - F(R.CrownPush)) > .1f ? "driven " + (toward < 0 ? "out" : "in") + " at " + D(off) + " m/s, " + R.CrownPush + " wanted" : null;
                    },
                });
            }

            // The queen's staff (R1101): a head coming along the west wall at whoever climbs it by the middle drops them off the
            // wall, along its sweep; whoever hangs over the tray is never reached, a whole turn long.
            {
                float wall = F(R.LaneMid(R.LaneWest) - R.ChestIn + R.ClimbHug);
                double comes = Next(basis, .01, R.StaffPeriod, t => !R.StaffSweeps(R.SideWest, R.StaffZ, t) && R.StaffSweeps(R.SideWest, R.StaffZ, t + .4));
                trials.Add(new Trial
                {
                    Name = "the staff's head on a pawn climbing the west wall by its middle", From = comes, Seconds = 1.2f,
                    Begin = () => Stand(new Vector3(wall, y - .3f, F(R.StaffZ)), true),
                    Judge = probe =>
                    {
                        if (!HitBy(N.Staff, out var hit)) return "the staff did not touch it (hits " + probe.Hits + ")";
                        if (!probe.FirstDrop) return "it was not made to let go of the wall";
                        float along = InFrame(hit.Push).z;
                        if (Mathf.Abs(along - F(R.StaffPush)) > .15f) return "driven along its sweep at " + D(along) + " m/s, " + R.StaffPush + " wanted";
                        return Mathf.Abs(hit.Down - F(R.StaffDown)) > .05f ? "down " + D(hit.Down) + " s, " + R.StaffDown + " wanted" : null;
                    },
                });
                trials.Add(new Trial
                {
                    Name = "a pawn climbing the west wall over the tray, a whole turn of the staff", From = basis, Seconds = F(R.StaffPeriod) + .5f, WholeTime = true,
                    Begin = () => Stand(new Vector3(wall, y - .6f, F(R.TrayZ1) - .3f), true),
                    Judge = probe => HitBy(N.Staff, out _) ? "the staff reached it" : null,
                });
            }

            // 9, 10 A tiara's tip coming at whoever stands in the gap beside it drives them out of its way; one going away does not.
            foreach (bool coming in new[] { true, false })
            {
                bool closing = coming;
                const int tiara = 0;
                double at = Next(basis, .01, 3 * R.TiaraPeriod[tiara], t => Math.Abs(R.TiaraX(tiara, t) - (closing ? .1 : .8)) < .02 && R.TiaraX(tiara, t + .05) > R.TiaraX(tiara, t) == closing);
                trials.Add(new Trial
                {
                    Name = "a tiara's tip " + (closing ? "coming at a pawn in the gap beside it" : "going away from a pawn beside it"), From = at, Seconds = 1f, WholeTime = !closing,
                    Begin = () => Stand(new Vector3(e + F(R.TiaraWide / 2 + (closing ? .6 : .98)), y + .01f, F(R.TiaraZ[tiara]) - .08f), false),
                    Judge = probe =>
                    {
                        bool touched = HitBy(N.Tiara(tiara), out var hit);
                        if (!closing) return touched ? "driven off by a tip that was going away" : null;
                        if (!touched) return "the tip did not touch it (hits " + probe.Hits + ")";
                        float off = -InFrame(hit.Push).z;
                        return Mathf.Abs(off - F(R.TiaraPush)) > .1f ? "driven back at " + D(off) + " m/s, " + R.TiaraPush + " wanted" : null;
                    },
                });
            }

            // 11, 12 An earring: creeping, it staggers; swung out and fast, it knocks down - and throws out from the pole.
            foreach (bool rushing in new[] { false, true })
            {
                bool fast = rushing;
                double at = Next(basis, .02, 3 * R.EarringCycle, t => fast ? R.EarringShare(t) >= 1 && R.EarringShare(t + 1.5) >= 1 : R.EarringShare(t) <= 0 && R.EarringShare(t + 2.4) <= 0);
                trials.Add(new Trial
                {
                    Name = "an earring, " + (fast ? "swung out and fast" : "creeping") + ", on a pawn in its way", From = at, Seconds = 2.2f,
                    Begin = () =>
                    {
                        double a = (R.EarringAngle(0, at) + (fast ? 70 : 45)) * Math.PI / 180, reach = R.EarringReach(at) + .1;
                        return Stand(new Vector3(e + F(reach * Math.Sin(a)), y + .01f, F(R.EarringZ + reach * Math.Cos(a))), false);
                    },
                    Judge = probe =>
                    {
                        if (!HitBy("RW earring ", out var hit)) return "no earring hit it (hits " + probe.Hits + ")";
                        if (hit.Down > 0f != fast) return (hit.Down > 0f ? "knocked down" : "only staggered") + " by a" + (fast ? " fast" : " creeping") + " one";
                        if (hit.Push.magnitude < (fast ? 3f : 1f)) return "pushed only " + D(hit.Push.magnitude) + " m/s";
                        // Out from the pole, wherever the drop caught it.
                        Vector3 push = InFrame(hit.Push), off = L(probe.transform.position) - new Vector3(e, y, F(R.EarringZ));
                        push.y = off.y = 0f;
                        float outward = Vector3.Dot(push.normalized, off.normalized);
                        return outward < .6f ? "thrown " + D(outward) + " of the way out from the pole, " + R.EarringOut + " or so wanted" : null;
                    },
                });
            }

            // 13, 14 The big trunk: whoever is in it when it slams is shoved about while it is shut and somewhere else in it
            // when it opens; whoever stands in its doorway is moved out of it, and the doorway shuts.
            var trunk = content.GetComponentInChildren<WardrobeTrunk>(true);
            double slam = Next(basis, .01, 2 * R.TrunkCycle, t => R.TrunkLid(t) <= 0 && R.TrunkLid(t + .4) > 0);
            var stood = new Vector3(e, y + .01f, F(R.TrunkSpotZ(6)));
            trials.Add(new Trial
            {
                Name = "a pawn in the big trunk through a slam", From = slam, Seconds = F(.4 + R.TrunkSlam + R.TrunkShut) + .8f, WholeTime = true,
                Begin = () => Stand(stood, false),
                Judge = probe =>
                {
                    if (probe.Hits == 0) return "nothing shoved it while the trunk was shut";
                    if (probe.Teleports != 1) return "was put somewhere else " + probe.Teleports + " time(s), once wanted";
                    var now = L(probe.TeleportedTo);
                    double nearest = 99;
                    for (int s = 0; s < R.TrunkSpots; s++)
                        nearest = Math.Min(nearest, (new Vector3(F(R.TrunkSpotX(s)), y, F(R.TrunkSpotZ(s))) - now).magnitude);
                    return nearest > .05 ? "was put at " + Fmt(now) + ", none of the trunk's places" : null;
                },
            });
            trials.Add(new Trial
            {
                Name = "a pawn in the big trunk's doorway as it slams", From = slam, Seconds = F(.4 + R.TrunkSlam) + 1f, WholeTime = true,
                Begin = () => Stand(new Vector3(e, y + .01f, F(R.TrunkZ0) + .15f), false),
                Judge = probe =>
                {
                    if (!content.Find(N.TrunkDoorS).GetComponent<BoxCollider>().enabled) return "the doorway did not shut";
                    float z = L(probe.transform.position).z;
                    return z > F(R.TrunkZ0) && z < F(R.TrunkZ0 + R.TrunkWall) ? "still stands in the doorway, at z " + D(z) : null;
                },
            });
            if (trunk == null) Check(false, "P11 no big trunk");

            // 15 A rack sweeps the front strip of its gallery.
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
            // An iron on a pawn standing in its way: thrown along the iron's way and knocked down.
            {
                float iz = F(R.IronShuttleZ[0]), by = F(R.BoardY);
                trials.Add(new Trial
                {
                    Name = "the south iron on a pawn standing in its way",
                    From = Next(basis, .01, 2 * R.IronCycle(0), t => R.IronXAt(0, t) < -4.5 && R.IronXAt(0, t + .1) > R.IronXAt(0, t) + .1), Seconds = 3f,
                    Begin = () => Stand(new Vector3(0f, by + .01f, iz), false),
                    Judge = p =>
                    {
                        if (!HitBy(N.Iron(0), out var hit)) return "the iron did not hit (hits " + p.Hits + ")";
                        if (InFrame(hit.Push).x < 2f) return "pushed " + D(InFrame(hit.Push).x) + " m/s east (" + R.IronHitAlong + " at the most)";
                        return hit.Down < .5f ? "down " + D(hit.Down) + " s: an iron knocks down" : null;
                    },
                });
            }
            // A scent bottle's puff on a pawn that hangs on the outer face of a robe before it: it lets go and is blown in
            // toward the rail's middle. And on one behind a robe: nothing.
            {
                int rail = 0, side = R.RailUpSide(0);
                float ny = F(R.NozzleY(rail) - R.PawnHips), rz = F(R.RailZ(rail));
                float front = side * F(R.RailRadius + R.RobeThick / 2 + .25), behind = side * F(R.RailRadius - R.RobeThick / 2 - .23);
                trials.Add(new Trial
                {
                    Name = "a puff of scent on a pawn hanging before rail 1's robes",
                    From = Next(basis, .01, 3 * R.SprayPeriod[rail], t => !R.SprayOn(rail, side, t) && R.SprayOn(rail, side, t + .4)), Seconds = 2f,
                    Begin = () => Stand(new Vector3(front, ny, rz), true),
                    Judge = p =>
                    {
                        if (p.Hits == 0 || !p.FirstDrop) return "it did not let go (hits " + p.Hits + ")";
                        if (!HitBy(N.Perfume(rail, side), out var hit)) return "the bottle did not report its hit";
                        Vector3 push = InFrame(hit.Push);
                        if (Mathf.Abs(push.x + side * F(R.SprayPush)) > .1f || Mathf.Abs(push.z) > .1f) return "blown " + Fmt(push) + " m/s, " + R.SprayPush + " toward the rail's middle wanted";
                        return Mathf.Abs(hit.Down - F(R.SprayDown)) > .05f ? "down " + D(hit.Down) + " s, " + R.SprayDown + " wanted" : null;
                    },
                });
                // The pawn hangs behind whichever robe is in the scent while a puff lasts, where that robe is 0.3 s in: a rail's
                // turn and its bottle's rhythm may keep every robe from the very side point through a puff (16 s and 5 s do).
                int shelterRobe = -1;
                double sheltered = Next(basis, .01, 40 * R.SprayPeriod[rail], t =>
                {
                    if (!R.SprayOn(rail, side, t) || !R.SprayOn(rail, side, t + .5)) return false;
                    for (int k = 0; k < R.RobeCount; k++)
                        if (!R.RobeEmpty(rail, k, seed) && Math.Abs(R.RobeAngle(rail, k, t + .3) - R.SprayDegrees(rail, side)) < R.SprayHalf - 6)
                        {
                            shelterRobe = k;
                            return true;
                        }
                    return false;
                });
                Vector3 shelter = new Vector3(behind, ny, rz);
                if (!double.IsNaN(sheltered))
                {
                    double a = R.RobeAngle(rail, shelterRobe, sheltered + .3), turn = a * Math.PI / 180.0, from = R.RailRadius - R.RobeThick / 2 - .23;
                    shelter = new Vector3(F(R.RailSense[rail] * from * Math.Sin(turn)), F(R.Hem(rail, a) + R.RobeTall / 2 - R.PawnHips), F(R.RailZ(rail) - from * Math.Cos(turn)));
                    if (!R.InSpray(rail, side, shelter.x, shelter.y + R.PawnHips, shelter.z)) sheltered = double.NaN;
                }
                trials.Add(new Trial
                {
                    Name = "a puff of scent on a pawn behind one of rail 1's robes", From = sheltered, Seconds = .45f, WholeTime = true,
                    Begin = () => Stand(shelter, true),
                    Judge = p => p.Hits > 0 ? "the puff found it behind the robe (hits " + p.Hits + ")" : null,
                });
            }
            // 16, 17 The top storey's two wardrobes, with a body JudgeAt up each ladder: the false one throws it out, the true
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

        // The hall's roof and what hangs under it (the ceiling's dressing): on, or off as for the other pictures.
        static void Roofed(bool on)
        {
            if (content == null) return;
            var roof = content.Find("RW roof");
            if (roof != null) roof.GetComponent<MeshRenderer>().enabled = on;
            var ceiling = content.Find(N.Hall + "/" + N.HallCeiling);
            if (ceiling != null) ceiling.gameObject.SetActive(on);
        }

        // A picture of the hall as a room: under its roof and its ceiling.
        static void HallPicture(string name, Vector3 eye, Vector3 target, float fieldOfView)
        {
            if (NoCapture) return;
            pictures.Enqueue(() =>
            {
                Roofed(true);
                try { CaptureView(name, eye, target, Vector3.up, fieldOfView, false, 1536, 1024); }
                finally { Roofed(false); }
            });
        }

        // A stretch of the hall from straight above, north up: `half` metres either way from z.
        static void Top(string name, float z, float half)
        {
            if (NoCapture) return;
            var middle = new Vector3(0f, 0f, z);
            pictures.Enqueue(() => CaptureView(name, middle + Vector3.up * 120f, middle, Vector3.forward, half, true, 1024, 1536));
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

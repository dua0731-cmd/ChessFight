using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using B = ChessFight.PawnRush.GrandBanquetHallBuilder;
using BE = ChessFight.Network.BanquetEasyRules;

namespace ChessFight.PawnRush.Editor
{
    // Checks for the grand banquet hall's grey box (대연회장, R816), written the royal clock tower's way.
    //   Edit: the prefab built by GrandBanquetHallBuilder in a scratch scene (every mover where it was built): the section
    //         checks (SectionValidator), what is there, which faces can be held (a ray at each face the design calls a wall
    //         to climb or one that must not be), and the waltz's arithmetic (where couple 0's queen stands still, how close
    //         two couples come).
    //   Play: the hall alone in Play Mode for 14 s: every waiter, cloche, couple and rope read each frame (how far
    //         they go), the cloche lifts' hoist lines and the chocolate's ripples (R828) followed, the tablecloth's pulls
    //         counted, errors logged, and pictures.
    // Nobody runs the course here: whether a pawn can ride a tray, hold a queen's collar or ride the timpani's throws is
    // for a person (R1027: the curtain is no longer a way; the timpani's arcs and the queens' collars are checked here;
    // R1045: the curtain is gone, the timpani are on the stage, and the rostrum a queen sets pawns down on is checked).
    // Last, the section's relief (R1059, GrandBanquetHallBuilder.Relief.cs): the hall's own easy way - the waiters standing
    // at the table and the counter, the lifts standing open 6 s, the waltz standing at its stops with a gate down, the
    // chandeliers holding at their ends, the wafer way up the fountain - looked at as it stands, sampled from the clock,
    // and walked.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.GrandBanquetHallValidation.RunBatch
    //         [-banquetNoCapture] -logFile <file>              (Tools/Run-GrandBanquetHall.ps1 does it on a copy of the project)
    // Results: Logs/GrandBanquetHallValidation/hall.txt and *.png.
    [InitializeOnLoad]
    public static class GrandBanquetHallValidation
    {
        const string ActiveKey = "ChessFight.R816.Banquet.Play", ExitKey = "ChessFight.R816.Banquet.Exit",
                     CodeKey = "ChessFight.R816.Banquet.Code", EditBadKey = "ChessFight.R816.Banquet.EditBad";
        const string Folder = "Logs/GrandBanquetHallValidation", Report = "hall.txt";
        public const string SectionPrefab = "Assets/Prefabs/PawnRushSections/Mid_2-4_GrandBanquetHall.prefab";
        // Offline the obstacle clock is the scene's time, so the pictures come about 14 s in: the drum rolling (the cloth
        // red) and the cloches up.
        const float WatchSeconds = 14f, RuntimeLimit = 560f;

        static readonly List<string> failures = new List<string>();
        static readonly List<string> errors = new List<string>();
        static readonly Queue<Action> pictures = new Queue<Action>();
        static readonly Dictionary<string, Vector2> ranges = new Dictionary<string, Vector2>();
        static readonly List<Renderer> shell = new List<Renderer>();
        static Transform frame, content;
        static Camera captureCamera;
        static double beganAt, playRequestedAt, editorIdleAt;
        static float watchFrom = -1f, samples;
        static int wraps;
        static readonly Dictionary<string, float> lastZ = new Dictionary<string, float>();
        static bool stopping, judged;

        static GrandBanquetHallValidation()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += CompleteExit;
        }

        // ------------------------------------------------------------------ the report

        static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        static string V(Vector3 v) => "(" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + ")";

        static void Log(string value)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), value + "\n");
            if (value.Length > 0) Debug.Log("[GrandBanquetHall] " + value);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failures.Add(name + ": " + detail);
        }

        static void OnLog(string condition, string stack, LogType type)
        {
            if (condition != null && condition.StartsWith("Host type is not matching any asset type") && condition.Contains(".urtshader")) return;
            if (type == LogType.Exception && stack != null && stack.Contains("UnityEditor.Search.SearchDatabase")) return;   // the Editor's own search index, as it starts
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception) errors.Add(condition + "\n" + stack);
        }

        static bool NoCapture => Array.IndexOf(Environment.GetCommandLineArgs(), "-banquetNoCapture") >= 0;

        // R845: "-banquetOnly <start>": only the held-clock pictures whose names start so (no hall or table-show pictures).
        static string Only
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(args, "-banquetOnly");
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
            }
        }

        // ------------------------------------------------------------------ Edit

        [MenuItem("ChessFight/Pawn Rush/Validate/Grand Banquet Hall (Edit + Play)", false, 209)]
        public static void RunMenu() => RunBatch();

        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R816 grand banquet hall checks (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "). Not a play test: no pawn runs it.\n");
            failures.Clear();
            errors.Clear();
            int bad;
            try { bad = RunEdit(); }
            catch (Exception e)
            {
                Log("FAIL: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                bad = 1;
            }
            SessionState.SetInt(EditBadKey, bad);
            AssetDatabase.ImportAsset(SectionPrefab, ImportAssetOptions.ForceUpdate);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(CodeKey, 0);
            playRequestedAt = editorIdleAt = EditorApplication.timeSinceStartup;
            EditorApplication.update -= BeginPlayWhenIdle;
            EditorApplication.update += BeginPlayWhenIdle;
        }

        static int RunEdit()
        {
            Log("");
            Log("== Edit: built in a scratch scene, every mover where it was built (the clock's 0)");
            var scratch = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Application.logMessageReceived += OnLog;
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SectionPrefab);
                if (prefab == null) { Check("E0 prefab", false, "none at " + SectionPrefab); return failures.Count; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scratch);
                var hall = go.GetComponent<GrandBanquetHallSection>();
                var section = go.GetComponent<PawnRushSection>();
                if (hall == null || section == null) { Check("E0 prefab", false, "no GrandBanquetHallSection or PawnRushSection on it"); return failures.Count; }
                B.Build(hall);
                frame = section.transform;
                content = frame.Find(GrandBanquetHallSection.ContentName);
                Physics.SyncTransforms();
                Inventory("E1");

                var notes = new List<string>();
                var found = SectionValidator.Run(section, notes);
                foreach (var n in notes) Log("      " + n);
                Check("E2 section checks (SectionValidator)", found.Count == 0, found.Count == 0 ? "no errors" : found.Count + " error(s)");
                foreach (var e in found) Log("        " + e);

                Check("E3 entry and exit", section.EntryLocal.position == GrandBanquetHallSection.Entry && section.ExitLocal.position == GrandBanquetHallSection.Exit,
                      "entry " + V(section.EntryLocal.position) + ", exit " + V(section.ExitLocal.position));
                Faces();
                WaltzArithmetic();
                Beams();
                LooseSeeds(section);
                Log("      the balcony from z " + F(B.BalconyZ0) + ", the chandeliers' landing z " + F(B.LandZ) + ", the great chandelier at z " + F(B.GreatZ) + ", rope pivots z " +
                    F(B.ScreenZ + B.RopeAlong[0]) + " .. " + F(B.ScreenZ + B.RopeAlong[B.RopeAlong.Length - 1]) + ", ends " + F(B.RopeLow[0]) + " .. " + F(B.RopeLow[B.RopeLow.Length - 1]) + " m");
                Check("E6 errors logged while building and checking", errors.Count == 0,
                      errors.Count + (errors.Count > 0 ? ", the first: " + errors[0].Split('\n')[0] : ""));
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
            }
            return failures.Count;
        }

        static void Inventory(string id)
        {
            int waiters = content.GetComponentsInChildren<BanquetWaiter>(true).Length, cloches = content.GetComponentsInChildren<ClocheLift>(true).Length,
                couples = content.GetComponentsInChildren<WaltzCouple>(true).Length, rostrum = content.Find("BH rostrum") != null ? 1 : 0,
                ropes = content.GetComponentsInChildren<RopeLine>(true).Length, tricks = content.GetComponentsInChildren<TableclothTrick>(true).Length,
                flows = content.GetComponentsInChildren<ChocolateFlow>(true).Length, lamps = content.GetComponentsInChildren<ClockLamp>(true).Length,
                ripples = content.GetComponentsInChildren<ChocolateRipples>(true).Length, hoists = content.GetComponentsInChildren<HoistLine>(true).Length,
                ladders = 0, posts = 0, beams = 0, loose = content.GetComponentsInChildren<LooseChandeliers>(true).Length,
                great = content.Find("BH great chandelier") != null ? 1 : 0, cps = content.GetComponentsInChildren<CourseCheckpoint>(true).Length,
                kills = content.GetComponentsInChildren<KillVolume>(true).Length, gaps = content.GetComponentsInChildren<IntendedGap>(true).Length,
                pads = content.GetComponentsInChildren<LaunchPad>(true).Length;
            foreach (Transform t in content)
            {
                if (t.name.EndsWith(" ladder") || t.name.StartsWith("BH fountain ladder")) ladders++;
                if (t.name == "BH dumbwaiter post") posts++;
                if (t.name.StartsWith("BH candle beam ")) beams++;
            }
            // R828: the loft's ladder is the only one (the fountain's are gone); the cloche lifts hang from a frame of three posts
            // on four cables and two chains. R905: a candle beam under each of the ropes' three handovers, each a checkpoint
            // (eleven with the eight there were), and the loose chandeliers' part. R1027: seven bigger couples, the timpani's
            // two drums (a LaunchPad on each head), a sixth kill volume (the buffet's east side). R1045: the curtain's twenty
            // pleats gone, the rostrum on the stage's front, a seventh kill volume (the orchestra's floor). R1176: an eighth (over the drop beside
            // the servery).
            Check(id + " what is there", waiters == 4 && cloches == 4 && couples == BanquetWaltz.Couples && rostrum == 1 && ropes == 10 && great == 1 && tricks == 1 && flows == 3 &&
                  ripples == 3 && ladders == 1 && posts == 3 && hoists == 6 && lamps == 4 && cps == B.CheckpointCount && kills == 8 && gaps == 6 &&
                  beams == B.BeamAfter.Length && loose == 1 && pads == 2,
                  "waiters " + waiters + " (4), cloche lifts' parts " + cloches + " (2 platters + 2 cloches), their frame's posts " + posts + " (3) and hoist lines " + hoists +
                  " (4 cables + 2 chains), couples " + couples + " (" + BanquetWaltz.Couples + "), the rostrum " + rostrum + " (1), kettledrums " + pads + " (2), chandeliers " + ropes + " (10) and the great one " + great +
                  " (1), candle beams " + beams + " (" + B.BeamAfter.Length + "), loose chandeliers' part " + loose + " (1), tablecloth tricks " + tricks +
                  " (1), chocolate tiers " + flows + " (3) with ripples " + ripples + " (3), ladders " + ladders +
                  " (the loft's only), lamps " + lamps + " (4), checkpoints " + cps + " (" + B.CheckpointCount + "), kill volumes " + kills + " (8), meant gaps " + gaps +
                  " (6); colliders " + content.GetComponentsInChildren<Collider>(true).Length);
        }

        // R905: each candle beam lies under a handover of both lines' ropes: the rope before ends over the board (a rider
        // hangs along the rope, its feet 0.9 m from its hands: they pass a little over the board), the rope after comes
        // BeamHoop over it.
        static void Beams()
        {
            int bad = 0;
            string detail = "";
            float lean = Mathf.Cos(B.RopeSwing * Mathf.Deg2Rad);
            foreach (int k in B.BeamAfter)
            {
                float y = B.BeamY(k), z = B.BeamZ(k), half = B.BeamW * .5f;
                float arrive = B.ScreenZ + B.RopeAlong[k] + B.RopeEnd(k), leave = B.ScreenZ + B.RopeAlong[k + 1] - B.RopeEnd(k + 1);
                bool floors = true;
                foreach (float x in B.LinesX)
                {
                    bool hit = Physics.Raycast(frame.TransformPoint(new Vector3(x, y + 2f, z)), -frame.up, out var h, 4f, ~0, QueryTriggerInteraction.Ignore);
                    floors &= hit && h.collider.name == "BH candle beam board" && Mathf.Abs(frame.InverseTransformPoint(h.point).y - y) < .02f;
                }
                float feet = B.RopeLow[k] - .9f * lean - y, hoop = B.RopeLow[k + 1] - y;
                bool ok = floors && Mathf.Abs(arrive - z) < half && Mathf.Abs(leave - z) < half && Mathf.Abs(hoop - B.BeamHoop) < .001f && feet > .2f && feet < .8f;
                if (!ok) bad++;
                detail += " after rope " + (k + 1) + ": top " + F(y) + " m, z " + F(z - half) + ".." + F(z + half) + (floors ? "" : " (NOT under both lines)") +
                          ", the rope before ends at z " + F(arrive) + " (a rider's feet " + F(feet) + " m over the board), the next at " + F(leave) +
                          " (its hoop " + F(hoop) + " m over it);";
            }
            Check("E8 the candle beams lie under the ropes' handovers", bad == 0, B.BeamAfter.Length + " beams, " + bad + " wrong;" + detail);
        }

        // R905: which chandelier of each pair is loose comes from the section's seed alone (the same on every PC).
        static void LooseSeeds(PawnRushSection section)
        {
            var loose = content.GetComponentInChildren<LooseChandeliers>(true);
            if (loose == null) { Check("E9 the loose chandeliers: one of each pair, from the section's seed", false, "no LooseChandeliers"); return; }
            string Pattern(int seed)
            {
                section.Configure(2, seed, 6, 0.0);
                loose.OnSection(section);
                string s = "";
                for (int k = 0; k < loose.Ranks; k++) s += loose.WestLoose(k) ? "W" : "E";
                return s;
            }
            string a = Pattern(816), other = Pattern(817), third = Pattern(4242), again = Pattern(816);
            Check("E9 the loose chandeliers: one of each pair, from the section's seed", loose.Ranks == B.RopeAlong.Length && a == again,
                  loose.Ranks + " pairs; the loose side of each with seed 816: " + a + ", 817: " + other + ", 4242: " + third + ", 816 again: " + again);
        }

        // A ray from a point toward a face: the first solid it meets must be one that can be held, or one that cannot.
        static void Faces()
        {
            int bad = 0, n = 0;
            void Face(string what, bool climb, Vector3 from, Vector3 dir)
            {
                n++;
                bool hit = Physics.Raycast(frame.TransformPoint(from), frame.TransformDirection(dir), out var h, 4f, ~0, QueryTriggerInteraction.Ignore);
                bool held = hit && h.collider.GetComponentInParent<NoClimbSurface>() == null && h.collider.GetComponentInParent<GrabOnlySurface>() == null;
                bool ok = hit && held == climb;
                if (!ok) bad++;
                Log((ok ? "      ok    " : "      WRONG ") + what + ": " + (hit ? h.collider.name + (held ? " (can be held)" : " (cannot)") + " at " + F(h.distance) + " m" : "nothing there") +
                    ", wanted " + (climb ? "a face to climb" : "a face that cannot be climbed"));
            }
            Vector3 n1 = Vector3.forward, s1 = Vector3.back, e1 = Vector3.right, w1 = Vector3.left;
            // R1176: the entrance's rails and cabinet, the counter's north side, the organ beside the big kettledrum
            Face("the landing's west rail", false, new Vector3(B.DoorX - 4f, B.EntryY + .5f, 1f), w1);
            Face("the stair's west rail", false, new Vector3(B.StepOffX0 + 2f, (B.EntryY + B.TrayY) * .5f + .5f, (B.LandingEnd + B.StairEnd) * .5f), w1);
            Face("the cabinet at the landing's east end", false, new Vector3(B.DoorX + 4f, B.EntryY + .5f, 1f), e1);
            Face("the counter's side", false, new Vector3(25f, 1.2f, B.CounterZ1 + 2f), s1);
            Face("the organ (from over the dance floor)", false, new Vector3(-18.5f, B.DrumSY + .5f, B.DrumSZ), w1);
            Face("the organ (from the big kettledrum's head)", false, new Vector3(B.DrumSX, B.DrumSY + .5f, B.DrumSZ), e1);
            Face("a plate stack (the second waiter's, by the counter)", true, new Vector3(27.4f, 3.7f, 5f), n1);
            Face("a waiter's body", false, new Vector3(32f, 3.5f, B.WaiterZ0 + B.WaiterLane / B.Waiters), w1);
            Face("the pantry's wall over the table's east edge", false, new Vector3(22f, 6f, 40f), e1);
            Face("the long table's east side", false, new Vector3(28.6f, 2f, 25f), w1);
            Face("the guests' chairs (from the dance floor)", false, new Vector3(10f, 1f, 30f), e1);
            Face("a cloche's band (not climbed)", false, new Vector3(19.6f, B.PlatterTop + B.ClocheOpen + .8f, B.ClocheZ), w1);
            Face("the dumbwaiter's middle post (not climbed)", false, new Vector3(B.GantryX[1] - .6f, 12f, B.ClocheZ), e1);
            Face("the dumbwaiter's west post (not climbed)", false, new Vector3(B.GantryX[0] + .6f, 12f, B.ClocheZ), w1);
            Face("the dais's front", false, new Vector3(0f, 5f, 54f), n1);
            Face("the queen's gown (couple 0, from the dais's edge)", true, new Vector3(-4.25f, 6f, 55.9f), s1);
            Face("the king (couple 0)", false, new Vector3(-4.25f, 4f, BanquetWaltz.Queen(0, 0.0).y - 2f * BanquetWaltz.Pair - BanquetWaltz.ShoulderR - .6f), n1);
            Face("the stage's front", false, new Vector3(-18.5f, 4f, 36f), w1);
            // R1045: the rostrum on the stage's front (a queen's shoulders high) and its rails are not climbed; the
            // kettledrums stand on the stage at its south end.
            Face("the rostrum's front (from over the dance floor)", false, new Vector3(-18.5f, 9f, B.StageZ1 - 4f), w1);
            Face("the rostrum's balustrade (from the rostrum)", false, new Vector3(B.RostrumX0 + 1.2f, B.RostrumY + .5f, B.StageZ1 - 4f), w1);
            Face("the rostrum's end rail (from the rostrum)", false, new Vector3(B.StageX1 - .4f, B.RostrumY + .5f, B.RostrumZ0 + 2f), s1);
            Face("the north kettledrum's side (from over the dance floor)", false, new Vector3(B.DrumNX + 3.5f, B.StageY + 1.5f, B.DrumNZ), w1);
            Face("the south kettledrum's side (from over the dance floor)", false, new Vector3(B.DrumSX + 3.5f, B.StageY + 1.5f, B.DrumSZ), w1);
            Face("the buffet's east side", false, new Vector3(-21.5f, 4f, 10f), w1);
            Face("the buffet's north side (from the pit)", false, new Vector3(-28f, 4f, 19.5f), s1);
            // R828: the chocolate is the way up again, every tier from its north (no ladders on the fountain).
            Face("chocolate tier 1 (its north side)", true, new Vector3(B.Fountain.x, 9f, B.Fountain.y + B.TierR[0] + 2f), s1);
            Face("chocolate tier 2", true, new Vector3(B.Fountain.x, 11f, B.Fountain.y + B.TierR[1] + 2f), s1);
            Face("chocolate tier 3 (its north side)", true, new Vector3(B.Fountain.x, 15f, B.Fountain.y + B.TierR[2] + 2f), s1);
            Face("the loft's ladder", true, new Vector3(B.Fountain.x, 18.5f, 8f), s1);
            Face("the loft's face beside its ladder", false, new Vector3(-20f, 18.5f, 8f), s1);
            Face("the head table's side", false, new Vector3(12f, 12f, B.TablesZ0 - 2f), n1);
            Face("the balcony's front (from the dais)", false, new Vector3(0f, 12f, B.BalconyZ0 - 2f), n1);
            Face("the dais's balustrade", false, new Vector3(5f, 10.9f, 54.5f), n1);
            Face("the dais gallery's west end", false, new Vector3(-9f, 11f, 58f), e1);
            // R1027: the dais's ends beyond the gallery screened off, the gallery's east nook filled by the china cabinet.
            Face("the dais's west screen (from over the dance floor)", false, new Vector3(-16f, 11.6f, B.DaisZ - 1f), n1);
            Face("the dais's east screen (from over the long table)", false, new Vector3(29f, 11.6f, B.DaisZ - 1f), n1);
            Face("the china cabinet (from the gallery)", false, new Vector3(B.CabinetX - 1.5f, 11.4f, 58.9f), e1);
            Face("the loft's east end", false, new Vector3(2f, 21f, 3f), e1);
            Check("E4 faces to climb and faces that must not be", bad == 0, n + " rays, " + bad + " wrong");
            // The openings: nothing in the boarding place's way down to the queen, nor over the cloches' landing.
            bool Open(Vector3 from, Vector3 dir, float length) => !Physics.Raycast(frame.TransformPoint(from), frame.TransformDirection(dir), length, ~0, QueryTriggerInteraction.Ignore);
            bool boarding = Open(new Vector3(BanquetWaltz.BoardX, 10.9f, 58f), s1, 2.4f), cloches = Open(new Vector3(B.ClocheX[0], 10.9f, 58f), s1, 2.4f);
            Check("E7 the balustrade's openings (the boarding place, the cloches)", boarding && cloches, "boarding " + (boarding ? "open" : "shut") + ", cloches " + (cloches ? "open" : "shut"));
        }

        // Couple 0's queen must stand still in front of the dais at 0 s (her shoulders 0.75 m off its face) and in front of the
        // stage's north end at BanquetWaltz.AlightAt (R1027; 0.8 m off it), her shoulders level with the gallery, and no two
        // couples' partners may come within two gowns' width and 0.4 m in a whole lap.
        static void WaltzArithmetic()
        {
            var stops = new List<(float t, Vector2 at)>();
            Vector2 prev = BanquetWaltz.Queen(0, 0.0);
            float prevSpeed = float.MaxValue;
            bool falling = true;
            const float dt = .01f;
            for (float t = dt; t < BanquetWaltz.Lap; t += dt)
            {
                var q = BanquetWaltz.Queen(0, t);
                float speed = (q - prev).magnitude / dt;
                if (falling && speed > prevSpeed && prevSpeed < .3f) stops.Add((t - dt, prev));
                falling = speed <= prevSpeed;
                prevSpeed = speed;
                prev = q;
            }
            var first = BanquetWaltz.Queen(0, 0.0);
            float r = BanquetWaltz.ShoulderR;
            bool board = Mathf.Abs(first.x - BanquetWaltz.BoardX) < .05f && Mathf.Abs(B.DaisZ - (first.y + r) - .75f) < .1f && Mathf.Approximately(BanquetWaltz.Shoulder, B.DaisY);
            (float t, Vector2 at) alight = (0f, Vector2.zero);
            foreach (var s in stops)
                if (s.at.x < BanquetWaltz.TrackW - 1f && s.at.y > B.StageZ0 + 1f && s.at.y < B.StageZ1 - 1f) { alight = s; break; }
            bool atStage = alight.t > 0f && Mathf.Abs((alight.at.x - r) - B.StageX1 - .8f) < .1f && Mathf.Abs(alight.t - BanquetWaltz.AlightAt) < .1f &&
                           (alight.at - BanquetWaltz.AlightQueen).magnitude < .1f;
            float closest = float.MaxValue;
            for (float t = 0f; t < BanquetWaltz.Lap; t += .05f)
                for (int i = 0; i < BanquetWaltz.Couples; i++)
                    for (int j = i + 1; j < BanquetWaltz.Couples; j++)
                    {
                        BanquetWaltz.Pose(i, t, out var mi, out float bi);
                        BanquetWaltz.Pose(j, t, out var mj, out float bj);
                        Vector2 di = BanquetWaltz.Pair * new Vector2(Mathf.Cos(bi), Mathf.Sin(bi)), dj = BanquetWaltz.Pair * new Vector2(Mathf.Cos(bj), Mathf.Sin(bj));
                        foreach (var a in new[] { mi + di, mi - di })
                            foreach (var c in new[] { mj + dj, mj - dj })
                                closest = Mathf.Min(closest, (a - c).magnitude);
                    }
            Log("      queen 0 stands still " + stops.Count + " times a lap of " + F(BanquetWaltz.Lap) + " s; the corner radius " + F(BanquetWaltz.Radius) + " m");
            Check("E5 the waltz: queen 0 still at the dais at 0 s, at the stage's north end later; couples apart", board && atStage && closest > 2f * r + .4f,
                  "at 0 s " + F(first.x) + ", " + F(first.y) + " (shoulders " + F(B.DaisZ - first.y - r) + " m off the dais, " + F(BanquetWaltz.Shoulder) + " m up); at the stage at " +
                  F(alight.t) + " s " + F(alight.at.x) + ", " + F(alight.at.y) + " (" + F(alight.at.x - r - B.StageX1) + " m off it); two partners of different couples never closer than " +
                  F(closest) + " m");
            Collars();
            Timpani();
            Rostrum();
        }

        // R1045 (the user 12-09: "왈츠에서 내릴 때도 떨어지는게 아니라 단상 높이를 높여서 걸어나가는걸로 해줘"): the rostrum on
        // the stage's front is a floor level with the queens' shoulders (E5: a standing queen's shoulder 0.8 m off its east
        // face), from just past the small kettledrum's rim to the stage's north end; that drum's head is level with it; its
        // balustrade is over a walker's jump and the opening onto the drum west of its end rail is wide; the orchestra's
        // floor under it ends a run (a kill volume no higher than the stage's floor + 0.6).
        static void Rostrum()
        {
            Bounds Local(Transform t)
            {
                var c = t != null ? t.GetComponent<Collider>() : null;
                if (c == null) return new Bounds(Vector3.zero, Vector3.zero);
                Vector3 a = frame.InverseTransformPoint(c.bounds.min), b = frame.InverseTransformPoint(c.bounds.max);
                var box = new Bounds(a, Vector3.zero);
                box.Encapsulate(b);
                return box;
            }
            Transform deck = content.Find("BH rostrum"), rail = content.Find("BH rostrum rail"), end = content.Find("BH rostrum end rail"),
                      kill = content.Find(B.OrchestraFloorKill);
            LaunchPad drum = null;
            foreach (var pad in content.GetComponentsInChildren<LaunchPad>(true))
                if (pad.name == "BH timpano N head") drum = pad;
            if (deck == null || rail == null || end == null || kill == null || drum == null)
            {
                Check("E12 the rostrum: level with the queens' shoulders, onto the small kettledrum", false,
                      "missing:" + (deck == null ? " the rostrum" : "") + (rail == null ? " its balustrade" : "") + (end == null ? " its end rail" : "") +
                      (kill == null ? " the orchestra floor's kill volume" : "") + (drum == null ? " the small drum's head" : ""));
                return;
            }
            Bounds d = Local(deck), r = Local(rail), e = Local(end), k = Local(kill);
            float head = frame.InverseTransformPoint(drum.Surface).y, rim = B.DrumNZ + B.DrumNR + B.DrumRim;
            float southGap = d.min.z - rim, opening = e.min.x - r.max.x, railOver = r.max.y - d.max.y;
            bool level = Mathf.Abs(d.max.y - BanquetWaltz.Shoulder) < .02f && Mathf.Abs(d.max.x - B.StageX1) < .02f && Mathf.Abs(head - d.max.y) < .05f;
            bool joined = southGap > -.01f && southGap < .1f && Mathf.Abs(d.max.z - B.StageZ1) < .02f && opening > 1.6f && railOver > 1f;
            bool floor = k.max.y <= B.StageY + .65f && k.min.x <= B.HallX0 + .01f && k.max.x >= B.StageX1 - .01f && kill.GetComponent<KillVolume>() != null;
            Check("E12 the rostrum: level with the queens' shoulders, onto the small kettledrum", level && joined && floor,
                  "top " + F(d.max.y) + " m (shoulders " + F(BanquetWaltz.Shoulder) + "), east face at x " + F(d.max.x) + " (stage front " + F(B.StageX1) + "), z " + F(d.min.z) + ".." + F(d.max.z) +
                  "; the small drum's head " + F(head) + " m, its rim " + F(southGap) + " m off the rostrum's south end; the opening onto it " + F(opening) +
                  " m, the balustrade " + F(railOver) + " m over the deck; the orchestra floor's kill volume " + F(k.min.y) + ".." + F(k.max.y) + " m, x " + F(k.min.x) + ".." + F(k.max.x));
        }

        // R1027: every queen holds a gold collar on her shoulders - a grab-only ring (GrabOnlySurface: held, not climbed)
        // round her axis from the gallery's height up - and her shoulders, the gown's top, are a floor there.
        static void Collars()
        {
            int n = 0, ok = 0;
            string bad = "";
            foreach (var couple in content.GetComponentsInChildren<WaltzCouple>(true))
            {
                n++;
                var collar = couple.transform.Find("BH queen collar");
                var gown = couple.transform.Find("BH queen gown");
                bool fine = collar != null && gown != null && collar.GetComponent<GrabOnlySurface>() != null && collar.GetComponent<Collider>() != null &&
                            couple.transform.Find("BH queen collar look") != null;
                if (fine)
                {
                    var c = collar.GetComponent<Collider>().bounds;
                    var g = gown.GetComponent<Collider>().bounds;
                    float bottom = frame.InverseTransformPoint(c.min).y, top = frame.InverseTransformPoint(g.max).y;
                    fine = Mathf.Abs(bottom - B.DaisY) < .05f && Mathf.Abs(top - B.DaisY) < .05f && c.extents.y > .3f;
                }
                if (fine) ok++; else bad += " " + couple.name;
            }
            Check("E10 the queens' gold collars: held (not climbed), on shoulders level with the gallery", n == BanquetWaltz.Couples && ok == n,
                  ok + " of " + n + " couples (" + BanquetWaltz.Couples + ")" + (bad.Length > 0 ? "; wrong:" + bad : ""));
        }

        // R1027: the timpani. The north drum throws everyone on it (as they stood) onto the south one and lands them before
        // the south one is struck; the south one throws onto the buffet north of the fountain's bowl; both arcs clear of
        // everything solid (rays along them, the drums' own colliders left out), both strike on the period.
        static void Timpani()
        {
            LaunchPad north = null, south = null;
            foreach (var pad in content.GetComponentsInChildren<LaunchPad>(true))
                if (pad.name == "BH timpano N head") north = pad; else if (pad.name == "BH timpano S head") south = pad;
            if (north == null || south == null) { Check("E11 the timpani", false, "no kettledrum heads"); return; }
            float g = -Physics.gravity.y;
            Vector3 Local(Vector3 world) => frame.InverseTransformPoint(world);
            Vector3 nLand = Local(north.Landing), sLand = Local(south.Landing), sHead = Local(south.Surface);
            bool aims = (nLand - sHead).magnitude < .05f && (sLand - new Vector3(B.TimpaniLandX, B.BuffetY, B.TimpaniLandZ)).magnitude < .05f &&
                        north.SameThrow && !south.SameThrow && Mathf.Approximately(north.Period, B.TimpaniPeriod) && Mathf.Approximately(south.Period, B.TimpaniPeriod);
            float flight = LaunchPad.ArcSeconds(B.DrumSY - B.DrumNY, B.DrumNClearance, g);
            bool before = flight < B.TimpaniLag - .2f;
            // the arcs, from the head's middle and from its four edges (a pawn's middle a head's radius less 0.4 m out)
            string hit = "";
            float Arc(LaunchPad pad, float radius)
            {
                float worst = float.MaxValue;
                foreach (var off in new[] { Vector3.zero, Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                {
                    Vector3 from = pad.Surface + frame.TransformVector(off * (radius - .4f)), to = pad.LandingFor(from);
                    Vector3 v = LaunchPad.ArcVelocity(from, to, pad.Clearance, g);
                    float seconds = LaunchPad.ArcSeconds(to.y - from.y, pad.Clearance, g);
                    Vector3 last = from + Vector3.up * .9f;
                    for (int i = 1; i <= 40; i++)
                    {
                        float t = seconds * i / 40f;
                        Vector3 p = from + v * t + .5f * Physics.gravity * t * t + Vector3.up * .9f;   // a pawn's middle
                        if (Physics.Linecast(last, p, out var h, ~0, QueryTriggerInteraction.Ignore) && !h.collider.name.StartsWith("BH timpano") &&
                            h.collider.name != "BH dessert buffet")
                            hit += " " + pad.name + " -> " + h.collider.name + " at " + V(Local(h.point));
                        last = p;
                    }
                    // how far over the landing's lip the middle of the pawn passes: the buffet's north edge, the south head's rim
                    float lipZ = pad == north ? B.DrumSZ + B.DrumSR : B.BuffetZ1, lipY = pad == north ? B.DrumSY : B.BuffetY;
                    for (int i = 1; i <= 200; i++)
                    {
                        float t = seconds * i / 200f;
                        Vector3 p = Local(from + v * t + .5f * Physics.gravity * t * t);
                        if (p.z <= lipZ) { worst = Mathf.Min(worst, p.y - lipY); break; }
                    }
                }
                return worst;
            }
            float overS = Arc(north, B.DrumNR), overBuffet = Arc(south, B.DrumSR);
            Check("E11 the timpani: the north drum throws onto the south one, it onto the buffet; the arcs clear", aims && before && hit.Length == 0 && overS > .3f && overBuffet > .3f,
                  "north lands " + V(nLand) + " (the south head " + V(sHead) + "), south lands " + V(sLand) + "; north to south " + F(flight) + " s (the south strikes " +
                  F(B.TimpaniLag) + " s after the north); feet over the south head's rim " + F(overS) + " m, over the buffet's lip " + F(overBuffet) + " m" +
                  (hit.Length > 0 ? "; in the way:" + hit : ""));
        }

        // ------------------------------------------------------------------ Play

        static void BeginPlayWhenIdle()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now - playRequestedAt > 120f)
            {
                EditorApplication.update -= BeginPlayWhenIdle;
                SessionState.SetBool(ActiveKey, false);
                Log("FAIL: the Editor did not settle before Play Mode");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { editorIdleAt = now; return; }
            if (now - editorIdleAt < 2f) return;
            EditorApplication.update -= BeginPlayWhenIdle;
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                failures.Clear(); errors.Clear(); pictures.Clear(); ranges.Clear(); shell.Clear(); lastZ.Clear(); lampLit.Clear();
                stopping = judged = false; watchFrom = -1f; samples = 0f; wraps = 0; showNext = -1; showTaken = 0; heldNext = -1; watchClock = -1.0; watchStep = 0f; watchedTime = 0f;
                looseStage = 0; looseSet = null; onLoose = onFast = null;
                easyStage = 0; onCloth = null;
                frame = content = null;
                beganAt = EditorApplication.timeSinceStartup;
                Application.logMessageReceived += OnLog;
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
                RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
                RenderSettings.ambientMode = AmbientMode.Skybox;
                RenderSettings.ambientIntensity = 1f;
                DynamicGI.UpdateEnvironment();
                var sun = new GameObject("Validation sun").AddComponent<Light>();
                sun.type = LightType.Directional; sun.intensity = 1.2f; sun.color = Color.white; sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
                RenderSettings.sun = sun;
                captureCamera = new GameObject("Validation camera").AddComponent<Camera>();
                captureCamera.clearFlags = CameraClearFlags.Skybox;
                captureCamera.nearClipPlane = .1f; captureCamera.farClipPlane = 600f;
                captureCamera.enabled = true;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) CompleteExit();
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying || stopping) return;
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;
            try
            {
                if (EditorApplication.timeSinceStartup - beganAt > RuntimeLimit) throw new InvalidOperationException("the check ran over " + RuntimeLimit + " s");
                if (frame == null) { Place(); return; }
                if (!judged)
                {
                    Watch();
                    if (Time.time - watchFrom < WatchSeconds) return;
                    Judge();
                    judged = true;
                    Pictures();
                    return;
                }
                if (pictures.Count > 0) { pictures.Dequeue()(); return; }
                if (Only == null && ShowPictures()) return;
                if (HeldPictures()) return;
                if (LooseTest()) return;
                if (EasyWayTest()) return;
                Finish();
            }
            catch (Exception e)
            {
                Log("FAIL: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                failures.Add("exception in the Play check");
                StopPlay(1);
            }
        }

        static void Place()
        {
            Log("");
            Log("== Play: the hall alone, its entry on the origin, watched for " + F(WatchSeconds) + " s of game time");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SectionPrefab);
            var holder = new GameObject("Course being checked");
            holder.SetActive(false);
            var go = Object.Instantiate(prefab, holder.transform);
            go.name = prefab.name;
            var section = go.GetComponent<PawnRushSection>();
            section.PlaceEntryOn(new Pose(Vector3.zero, Quaternion.identity));
            section.Configure(2, 816, 6, ObstacleClock.Now);
            holder.SetActive(true);
            Physics.SyncTransforms();
            frame = section.transform;
            content = frame.Find(GrandBanquetHallSection.ContentName);
            if (content == null) throw new InvalidOperationException("the prefab woke without building " + GrandBanquetHallSection.ContentName);
            foreach (var r in content.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("BH hall wall") || r.name.StartsWith("BH entry lintel") || r.name.StartsWith("BH exit lintel")) shell.Add(r);
            Inventory("P1");
            watchFrom = Time.time;
        }

        static void Note(string name, float value)
        {
            if (!ranges.TryGetValue(name, out var r)) r = new Vector2(value, value);
            ranges[name] = new Vector2(Mathf.Min(r.x, value), Mathf.Max(r.y, value));
        }

        // Each frame: every waiter's place along the lane (and its wraps), every cloche's height, every couple's middle
        // (its distance off the track's middle), and every rope's end.
        static void Watch()
        {
            // R845: each frame counts for the clock time since the last (frames are not even: a frame the shows move
            // many vertices in is longer), so a lamp's share is of the time, not of the frames.
            double clockNow = ObstacleClock.Now;
            watchStep = watchClock < 0.0 ? 0f : (float)(clockNow - watchClock);
            watchClock = clockNow;
            watchedTime += watchStep;
            foreach (var w in content.GetComponentsInChildren<BanquetWaiter>())
            {
                var p = frame.InverseTransformPoint(w.transform.position);
                Note(w.name, p.z);
                if (lastZ.TryGetValue(w.name, out float z) && p.z < z - 10f) wraps++;
                lastZ[w.name] = p.z;
            }
            foreach (var c in content.GetComponentsInChildren<ClocheLift>())
                Note(c.name, frame.InverseTransformPoint(c.transform.position).y);
            foreach (var c in content.GetComponentsInChildren<WaltzCouple>())
            {
                var p = frame.InverseTransformPoint(c.transform.position);
                Note("couple x", p.x);
                Note("couple z", p.z);
            }
            foreach (var rope in content.GetComponentsInChildren<RopeLine>())
                Note(rope.name, frame.InverseTransformPoint(rope.Point(rope.Length, ObstacleClock.Now)).z);
            foreach (var lamp in content.GetComponentsInChildren<ClockLamp>())
                if (lamp.Lit(ObstacleClock.Now)) lampLit[lamp.transform.parent.name] = (lampLit.TryGetValue(lamp.transform.parent.name, out float f) ? f : 0f) + watchStep;
            // R828: how far each hoist line's hook goes and how far the line's ends are from its hook and its pulley (a line
            // left behind would be metres off; one stretched a frame before this read, a few centimetres); how far down each
            // tier's ripples run.
            foreach (var line in content.GetComponentsInChildren<HoistLine>())
            {
                var t = line.transform;
                Vector3 low = t.position - t.up * t.lossyScale.y, high = t.position + t.up * t.lossyScale.y;
                Note("hoist ends off", Mathf.Max((low - line.HookPoint).magnitude, (high - line.PulleyPoint).magnitude));
                Note("hoist " + line.name, frame.InverseTransformPoint(line.HookPoint).y);
            }
            foreach (var r in content.GetComponentsInChildren<ChocolateRipples>())
                for (int i = 0; i < r.Count; i++) Note("ripples " + r.name, r.Ring(i).localPosition.y);
            // The dressed table's show (BanquetTableShow, 11-25): how far each plate tips and leaves its place, and how
            // many candles burn while the cloth lies and while it is away.
            foreach (var p in content.GetComponentsInChildren<BanquetPlate>())
            {
                var at = frame.InverseTransformPoint(p.transform.position);
                Note("plate tip", Vector3.Angle(frame.up, p.transform.up));
                Note("plate off", new Vector2(at.x - B.RunnerX, at.z - (B.TableZ0 + p.Along)).magnitude);
                Note("plate lift", at.y - (B.TableY + .06f));
            }
            var show = content.GetComponent<BanquetTableShow>();
            var trick = content.GetComponentInChildren<TableclothTrick>();
            if (show != null && trick != null && samples > 2f)
            {
                float u = trick.Phase(ObstacleClock.Now);
                if (u > .5f && u < trick.PullAt - .1f) Note("candles lying", show.Lit);
                // (the last candles are still dying for a moment after the cloth's end has gone into the hands)
                if (show.ClothAway && u > trick.PullAt + 1.4f) Note("candles away", show.Lit);
            }
            // R845: the cloche lifts' show - the pulleys' turn, the steam, the jolt.
            var liftShow = content.GetComponent<BanquetLiftShow>();
            if (liftShow != null && samples > 2f) { Note("lift turned", liftShow.Turned); Note("lift steam", liftShow.Steam); Note("lift jolt", liftShow.Jolted); }
            // R845: the stage's show (R1045: without the curtain) - the stage lights and the players.
            var stage = content.GetComponent<BanquetStageShow>();
            if (stage != null && samples > 2f)
            {
                Note("stage lit", stage.Lit);
                Note("stage players", stage.Playing);
            }
            var timpani = content.GetComponentInChildren<BanquetTimpaniShow>();
            if (timpani != null && timpani.Raised != null && timpani.Raised.Length == 2 && samples > 2f)
            {
                Note("mallet N", timpani.Raised[0]);
                Note("mallet S", timpani.Raised[1]);
            }
            samples++;
        }

        // The show's pictures: the table at these moments of the trick's cycle (each taken on the first frame past it).
        static readonly (float phase, string name)[] showMoments =
        {
            (1f, "lying"), (5.2f, "drum_roll"), (5.62f, "pull_a"), (5.82f, "pull_b"), (6.05f, "pull_c"), (6.6f, "away"),
            (8.1f, "lay_a"), (8.35f, "lay_b"), (8.7f, "lay_c"), (9.3f, "lay_d"), (9.85f, "lay_e"),
        };
        static int showNext = -1;
        static float showLast;

        // True while the show's pictures are still being taken.
        static bool ShowPictures()
        {
            if (NoCapture || content == null) return false;
            var show = content.GetComponent<BanquetTableShow>();
            var trick = content.GetComponentInChildren<TableclothTrick>();
            if (show == null || trick == null) return false;
            float u = trick.Phase(ObstacleClock.Now);
            if (showNext < 0)
            {
                // Begin with the moment that comes next in this cycle.
                showNext = 0;
                showTaken = 0;
                while (showNext < showMoments.Length && showMoments[showNext].phase <= u) showNext++;
                showNext %= showMoments.Length;
                showLast = u;
                return true;
            }
            if (showTaken >= showMoments.Length) return false;
            float want = showMoments[showNext].phase;
            bool passed = showLast <= u ? showLast < want && want <= u : want > showLast || want <= u;
            showLast = u;
            if (!passed) return true;
            string name = "show_" + (showNext + 1).ToString("00", CultureInfo.InvariantCulture) + "_" + showMoments[showNext].name;
            Log("      the show at " + F(u) + " s of the trick (wanted " + F(want) + "): candles burning " + show.Lit + " of " + show.Candles +
                ", the cloth " + (show.ClothAway ? "away" : "drawn " + F(show.Run.Slide(u)) + " m south"));
            Capture(name + "_wide", new Vector3(3f, 14f, 9f), new Vector3(20f, 4.6f, 31f), Vector3.up, 55f, false, 1536, 1024, true);
            Capture(name + "_near", new Vector3(10.5f, 9f, 17f), new Vector3(20f, 4.9f, 25.5f), Vector3.up, 55f, false, 1536, 1024, true);
            showNext = (showNext + 1) % showMoments.Length;
            showTaken++;
            return showTaken < showMoments.Length;
        }

        static int showTaken;

        // ------------------------------------------------------------------ R845: the shows at a held clock

        // The shows (BanquetStageShow ...) at chosen moments: the obstacle clock is held there (ObstacleClock.Use) for a
        // few frames, so every mover and every picture stands where that moment puts it, then the picture. `at` is the
        // clock (300 s: a whole number of the trick's 10 s; it was the curtain's 15 s too, until R1045).
        readonly struct Held
        {
            public readonly double at;
            public readonly string name;
            public readonly Vector3 eye, target;
            public readonly float fov, wait;
            public readonly Action before;

            // `before`: done as the clock is held (a show set off); `wait`: seconds of the scene's time before the picture.
            public Held(double clock, string picture, Vector3 from, Vector3 to, float fieldOfView, Action beforeIt = null, float waitFor = .12f)
            {
                at = clock; name = picture; eye = from; target = to; fov = fieldOfView; before = beforeIt; wait = waitFor;
            }
        }

        static readonly List<Held> held = new List<Held>();
        static int heldNext = -1, heldFrame;
        static double watchClock = -1.0;
        static float watchStep, watchedTime;
        static float heldTime;

        static void HeldMoments()
        {
            held.Clear();
            const double T = 300.0;
            // R1045: no curtain - the stage wide (the rostrum on its front, the timpani at its south end, the violinists), and
            // where a queen sets pawns down: level onto the rostrum at its north end, seen from over the dance floor and from
            // on the rostrum.
            held.Add(new Held(T + 3.0, "stage_01_wide", new Vector3(6f, 17f, 31f), new Vector3(-24.5f, 10f, 37f), 74f));
            var alight = BanquetWaltz.AlightQueen;
            held.Add(new Held(T + BanquetWaltz.AlightAt, "stage_02_alighting", new Vector3(-6f, 14.5f, alight.y - 6f), new Vector3(alight.x - 2f, B.RostrumY + .5f, alight.y), 62f));
            held.Add(new Held(T + BanquetWaltz.AlightAt, "stage_03_alighting_from_the_rostrum", new Vector3(B.StageX1 - 1.3f, B.RostrumY + 2.2f, alight.y - 7f),
                              new Vector3(alight.x, B.RostrumY + 1f, alight.y), 64f));
            // R1027: the timpani (3.2 s; the north drum struck at every 3.2 s of the clock - 300.8 - and the south 1.6 s later):
            // the north mallet up, the north stroke, the south stroke, and the timpanist close. R1045: on the stage.
            var drums = new Vector3((B.DrumNX + B.DrumSX) * .5f, B.RostrumY, (B.DrumNZ + B.DrumSZ) * .5f);
            held.Add(new Held(T + .7, "timpani_01_north_raised", new Vector3(-15.5f, 15.5f, 38f), drums, 62f));
            held.Add(new Held(T + .86, "timpani_02_north_stroke", new Vector3(-15.5f, 15.5f, 38f), drums, 62f));
            held.Add(new Held(T + 2.46, "timpani_03_south_stroke", new Vector3(-15f, 13f, 22f), drums, 62f));
            held.Add(new Held(T + 1.9, "timpani_04_timpanist", new Vector3(-17f, 12.5f, 31f), new Vector3(B.TimpanistX - 1f, B.StageY + B.PodiumH + 3.2f, B.TimpanistZ), 56f));
            held.Add(new Held(T + 1.2, "timpani_05_from_the_rostrum", new Vector3((B.RostrumX0 + B.RostrumGateX) * .5f, B.RostrumY + 2.2f, B.RostrumZ0 + 4f), drums, 66f));
            // The orchestra (always playing since R1027) at two moments of a bar, close.
            held.Add(new Held(T + 11.2, "stage_10_players_a", new Vector3(-17f, 14.5f, 44f), new Vector3(-27f, 10.5f, 40f), 58f));
            held.Add(new Held(T + 12.0, "stage_11_players_b", new Vector3(-17f, 14.5f, 44f), new Vector3(-27f, 10.5f, 40f), 58f));
            // The waltz: a bar's first beat (the gowns kick out) and its rise (beat 2 .. 3), from the floor and close.
            // (300 s is half a bar in: a bar's first beat at 300.8)
            held.Add(new Held(T + 0.8, "waltz_01_beat_one", new Vector3(12f, 10f, 17f), new Vector3(-4f, 5.5f, 30f), 62f));
            held.Add(new Held(T + 0.0, "waltz_02_rise", new Vector3(12f, 10f, 17f), new Vector3(-4f, 5.5f, 30f), 62f));
            var queen = BanquetWaltz.Queen(0, T + 0.8);
            BanquetWaltz.Pose(0, T + 0.8, out var middle, out _);
            var outward = (queen - middle).normalized;
            var near = new Vector3(queen.x, 6f, queen.y);
            held.Add(new Held(T + 0.8, "waltz_03_gown_close", near + new Vector3(outward.x * 6f - outward.y * 2f, .9f, outward.y * 6f + outward.x * 2f), near, 60f));
            // The west cloche lift (12.4 s; at 310 s its cycle starts): rising (the pulleys turn), arriving at the dais (the
            // jolt, the cloche lifting off), the steam, and the cloche lifting off again at the table.
            var dais = new Vector3(B.ClocheX[0], B.DaisY + 1f, B.ClocheZ);
            held.Add(new Held(314.7, "lift_01_rising_pulleys", new Vector3(B.ClocheX[0] + 2f, 15.2f, B.ClocheZ - 3.4f), new Vector3(B.ClocheX[0] + .6f, 16.3f, B.ClocheZ), 48f));
            held.Add(new Held(315.85, "lift_02_arriving", new Vector3(25f, 14.5f, 44f), dais, 55f));
            held.Add(new Held(316.4, "lift_03_steam", new Vector3(25f, 14.5f, 44f), dais, 55f));
            held.Add(new Held(317.2, "lift_04_steam_late", new Vector3(25f, 14.5f, 44f), dais, 55f));
            held.Add(new Held(316.4, "lift_05_steam_close", new Vector3(21.5f, 12.6f, 48.5f), dais + new Vector3(0f, .6f, 0f), 50f));
            // (11-26) just down at the table: the jolt hops up, never into the table
            held.Add(new Held(321.88, "lift_07_table_arrive_low", new Vector3(21.8f, 5.3f, 48.6f), new Vector3(B.ClocheX[0], B.TableY + .4f, B.ClocheZ), 55f));
            // (11-26) the platter at the table, cloche off, seen from above (the user saw the table through it)
            held.Add(new Held(311.5, "lift_08_platter_from_above", new Vector3(B.ClocheX[0] + 2.5f, B.TableY + 4.5f, B.ClocheZ - 3f), new Vector3(B.ClocheX[0], B.TableY, B.ClocheZ), 55f,
                              PlatterFaces));
            held.Add(new Held(322.2, "lift_06_table_open", new Vector3(23f, 8.5f, 45f), new Vector3(B.ClocheX[0], B.TableY + 1.2f, B.ClocheZ), 55f));
            // The chocolate fountain: whole and its crown, at two moments.
            var fountain = new Vector3(B.Fountain.x, 12.5f, B.Fountain.y);
            held.Add(new Held(T, "fountain_01_whole", fountain + new Vector3(8.5f, 2f, 4.8f), fountain, 58f));
            held.Add(new Held(T + 0.9, "fountain_02_whole_later", fountain + new Vector3(8.5f, 2f, 4.8f), fountain, 58f));
            held.Add(new Held(T, "fountain_03_crown", fountain + new Vector3(3.4f, 5.6f, 2.6f), fountain + new Vector3(0f, 4.4f, 0f), 46f));
            held.Add(new Held(T + 0.9, "fountain_04_tier", fountain + new Vector3(5.2f, 0f, 3f), fountain + new Vector3(0f, -1.5f, 0f), 50f));
            held.Add(new Held(T + 1.7, "fountain_05_side_close", fountain + new Vector3(4.2f, -2.6f, 2.2f), fountain + new Vector3(0f, -3.2f, 0f), 48f));
            held.Add(new Held(T + 0.4, "fountain_06_from_below", fountain + new Vector3(7.5f, -3.8f, 6f), fountain + new Vector3(0f, 1f, 0f), 60f));
            // The waiters' walk, the great chandelier's candles and crystals, the dais's candles, the
            // guests at the trick (the trick's 10 s: the drum 5 .. 5.6, the pull 5.6, laid again 8 ..), the hall's walls.
            held.Add(new Held(T + 1.0, "waiter_01_walk", new Vector3(22f, 5.5f, 9f), new Vector3(29.8f, 3.5f, 16f), 58f));
            held.Add(new Held(T + 1.25, "waiter_02_walk_step", new Vector3(22f, 5.5f, 9f), new Vector3(29.8f, 3.5f, 16f), 58f));
            held.Add(new Held(T, "great_01_candles", new Vector3(9f, 21.5f, B.GreatZ - 8f), new Vector3(0f, 18.2f, B.GreatZ), 52f));
            held.Add(new Held(T, "great_02_crystals", new Vector3(6.5f, 16.2f, B.GreatZ - 5f), new Vector3(3f, 16.8f, B.GreatZ - 1.5f), 50f));
            held.Add(new Held(T, "dais_01_candelabra", new Vector3(14f, 17f, 52f), new Vector3(12f, 15.5f, B.TablesZ0 + 3f), 55f));
            held.Add(new Held(T + 5.4, "guests_01_drum", new Vector3(22f, 8.5f, 20f), new Vector3(12.8f, 3.6f, 30f), 58f));
            held.Add(new Held(T + 5.9, "guests_02_pull", new Vector3(22f, 8.5f, 20f), new Vector3(12.8f, 3.6f, 30f), 58f));
            held.Add(new Held(T + 8.6, "guests_03_clap", new Vector3(22f, 8.5f, 20f), new Vector3(12.8f, 3.6f, 30f), 58f));
            held.Add(new Held(T, "hall_wall_01_sconces", new Vector3(-20f, 10f, 30f), new Vector3(-31f, 8.5f, 36f), 60f));
            // The long table's cue and folds (11-26): the drum early and late (the tug's folds, the red beating), the
            // pull's long folds, the folds it settles out of once laid (the trick's 10 s: drum 3.5 .. 5.5, pulled 5.5, laid by 10).
            var trickNear = new Vector3(16f, 7.5f, 15.5f);
            foreach (var (u, n) in new[] { (4.0, "table_01_drum_early"), (5.3, "table_02_drum_late"), (5.65, "table_03_pull"), (10.15, "table_04_settling") })
            {
                held.Add(new Held(T + u, n + "_near", trickNear, new Vector3(20f, 4.4f, 20.5f), 50f));
                held.Add(new Held(T + u, n + "_wide", new Vector3(10.5f, 9f, 17f), new Vector3(20f, 4.9f, 25.5f), 55f));
            }
            // R849 the magic on the magician's wand and on him (BanquetWandShow): at rest, the cue early and late, the
            // pull's flash and burst, the throw's smaller burst (the trick: cue 3.5 .. 5.5, pulled 5.5, thrown back 8.0)
            foreach (var (u, n) in new[] { (2.0, "wand_01_rest"), (4.2, "wand_02_cue_early"), (5.35, "wand_03_cue_late"), (5.62, "wand_04_pull"), (8.15, "wand_05_throw") })
            {
                held.Add(new Held(T + u, n + "_close", new Vector3(24f, 8f, 22f), new Vector3(19f, 6.2f, 15.5f), 50f));
                held.Add(new Held(T + u, n + "_wide", new Vector3(30f, 11f, 27f), new Vector3(19f, 5.4f, 16.5f), 58f));
            }
            // The candle flame close (11-26, BanquetShowKit.NewFlame): a table candelabrum, a wall sconce, the great
            // chandelier's rim, a hanging chandelier (its candles lit without a rider for the picture).
            held.Add(new Held(T, "candle_01_table", new Vector3(17.2f, 8f, 20.4f), new Vector3(15.25f, 7.4f, 22.4f), 42f));
            held.Add(new Held(T, "candle_02_sconce", new Vector3(-27.5f, 8.4f, 39f), new Vector3(-30.7f, 7.9f, 40.97f), 42f));
            held.Add(new Held(T, "candle_03_great", new Vector3(6.5f, 19.3f, B.GreatZ - 1.2f), new Vector3(4.26f, 18.65f, B.GreatZ + .56f), 40f));
            held.Add(new Held(T, "candle_04_hanging", new Vector3(-8.5f, 21f, 13.5f), new Vector3(-2.6f, 19.8f, B.ScreenZ + B.RopeAlong[1]), 42f,
                              () => ChandelierRideLights.CandlesOnlyWhenRidden = false, .6f));
            held.Add(new Held(T + 2.0, "hall_wall_02_banners", new Vector3(-12f, 22f, 26f), new Vector3(-31f, 24f, 36f), 60f));
            var only = Only;
            if (only != null) held.RemoveAll(h => Array.TrueForAll(only.Split(','), s => !h.name.StartsWith(s.Trim(), StringComparison.Ordinal)));
        }

        // True while the held pictures are still being taken.
        static bool HeldPictures()
        {
            if (NoCapture || content == null) return false;
            if (heldNext < 0) { HeldMoments(); heldNext = 0; heldFrame = -1; }
            if (heldNext >= held.Count)
            {
                if (ObstacleClock.Source != null) ObstacleClock.Use(null);
                return false;
            }
            var h = held[heldNext];
            if (heldFrame < 0)
            {
                double at = h.at;
                ObstacleClock.Use(() => at);
                heldFrame = Time.frameCount;
                heldTime = Time.time;
                h.before?.Invoke();
                return true;
            }
            // a few physics steps for the movers (their interpolation settles) and a frame for the pictures
            if (Time.frameCount - heldFrame < 6 || Time.time - heldTime < h.wait) return true;
            var waltz = content.GetComponent<BanquetWaltzShow>();
            if (waltz != null && h.name.StartsWith("waltz", StringComparison.Ordinal))
                Log("      " + h.name + ": gowns out " + F(100f * waltz.Flared) + " %, partners up " + F(waltz.Risen) + " m");
            var fountainShow = content.GetComponent<BanquetFountainShow>();
            if (fountainShow != null && h.name.StartsWith("fountain", StringComparison.Ordinal))
                Log("      " + h.name + ": drops running " + fountainShow.Falling + ", the surface slid " + F(fountainShow.Slid % 10f) + " m");
            var guests = content.GetComponent<BanquetGuestShow>();
            if (guests != null && h.name.StartsWith("guests", StringComparison.Ordinal)) Log("      " + h.name + ": guests turned up to " + F(guests.Moved) + " deg");
            var wand = content.GetComponent<BanquetWandShow>();
            if (wand != null && h.name.StartsWith("wand", StringComparison.Ordinal))
                Log("      " + h.name + ": wand bright " + F(wand.Brightness) + ", sparks shown " + wand.Sparks);
            var hallShow = content.GetComponent<BanquetHallShow>();
            if (hallShow != null && h.name.StartsWith("hall_wall", StringComparison.Ordinal)) Log("      " + h.name + ": banners' points out " + F(hallShow.Stirred) + " m");
            var lifts = content.GetComponent<BanquetLiftShow>();
            if (lifts != null && h.name.StartsWith("lift", StringComparison.Ordinal))
                Log("      " + h.name + ": steam puffs " + lifts.Steam + ", pulleys turned " + F(lifts.Turned) + " deg, jolt " + F(lifts.Jolted) + " m");
            var drumShow = content.GetComponentInChildren<BanquetTimpaniShow>();
            if (drumShow != null && drumShow.Raised != null && h.name.StartsWith("timpani", StringComparison.Ordinal))
                Log("      " + h.name + ": mallets raised N " + F(drumShow.Raised[0]) + ", S " + F(drumShow.Raised[1]));
            var stage = content.GetComponent<BanquetStageShow>();
            if (stage != null && h.name.StartsWith("stage", StringComparison.Ordinal))
                Log("      " + h.name + ": stage lights " + F(stage.Lit) + ", players " + stage.Musicians + " leaning up to " + F(stage.Playing) + " deg");
            Capture(h.name, h.eye, h.target, Vector3.up, h.fov, false, 1536, 1024, true);
            heldNext++;
            heldFrame = -1;
            return true;
        }

        static readonly Dictionary<string, float> lampLit = new Dictionary<string, float>();

        // ------------------------------------------------------------------ R905: the loose chandeliers

        // A stand-in for a pawn hanging from a chandelier's hoop: a body LooseChandeliers finds there (ILaunchable) and
        // can make let go (IHitReceiver). It rides the chandelier's picture, which turns with the rope.
        sealed class RideProbe : MonoBehaviour, ILaunchable, IHitReceiver
        {
            public int Drops;
            public Vector3 LaunchFrom => transform.position;
            public void Launch(Vector3 velocity) { }
            public void ApplyHit(Vector3 push, float knockdownSeconds, float staminaDamage, bool dropFromWallOrRide)
            {
                if (dropFromWallOrRide) Drops++;
            }
        }

        const int LooseRank = 1;   // the second pair, between the first two candle beams
        static int looseStage;
        static float looseAt, looseHomeY;
        static LooseChandeliers looseSet;
        static RideProbe onLoose, onFast;

        static RideProbe Rider(RopeLine rope, string name)
        {
            var look = rope.transform.Find("BH chandelier look");
            var go = new GameObject("R905 stand-in " + name);
            go.transform.SetParent(look != null ? look : rope.transform, false);
            go.transform.localPosition = Vector3.down * (rope.Length + .45f);
            go.AddComponent<SphereCollider>().radius = .25f;
            return go.AddComponent<RideProbe>();
        }

        // True while it runs (after the pictures: the hall is left relieved). A stand-in is hung on each chandelier of the
        // second pair. The loose one must run out as it passes the middle of its swing - its pivot down by its sink, its
        // swing stopped, its rider told to let go once, its hoop out of reach - while the one hung fast swings on with its
        // rider. Then the section's relief: wound back up, swinging, and a new rider on it for a whole swing brings
        // nothing down.
        static bool LooseTest()
        {
            if (content == null || looseStage >= 5) return false;
            float now = Time.time;
            if (looseStage == 0)
            {
                looseSet = content.GetComponentInChildren<LooseChandeliers>();
                if (looseSet == null || looseSet.Ranks <= LooseRank)
                {
                    Check("P20 a loose chandelier runs out with its rider", false, "no LooseChandeliers in the hall");
                    looseStage = 5;
                    return false;
                }
                string sides = "";
                for (int k = 0; k < looseSet.Ranks; k++) sides += looseSet.WestLoose(k) ? "W" : "E";
                // (a held picture lit every candle for its shot: as in the game again - lit only on a ridden or proven one)
                ChandelierRideLights.CandlesOnlyWhenRidden = true;
                Log("");
                Log("== Play: the loose chandeliers (R905); this round's loose side of each pair " + sides + ", a stand-in hung on both of pair " + (LooseRank + 1));
                onLoose = Rider(looseSet.Loose(LooseRank), "on the loose one");
                onFast = Rider(looseSet.Fast(LooseRank), "on the one hung fast");
                looseHomeY = looseSet.Loose(LooseRank).transform.localPosition.y;
                looseAt = now;
                looseStage = 1;
                return true;
            }
            var loose = looseSet.Loose(LooseRank);
            var fast = looseSet.Fast(LooseRank);
            if (looseStage == 1)
            {
                if (looseSet.Fallen(LooseRank))
                {
                    Log("      it gave way " + F(now - looseAt) + " s after the stand-ins were hung (a swing is " + F(B.RopePeriod) + " s)");
                    looseAt = now;
                    looseStage = 2;
                }
                else if (now - looseAt > B.RopePeriod + 1.5f)
                {
                    Check("P20 a loose chandelier runs out with its rider", false, "pair " + (LooseRank + 1) + "'s loose one still hangs " + F(now - looseAt) + " s after a stand-in was hung on it");
                    looseStage = 5;
                    return false;
                }
                return true;
            }
            if (looseStage == 2)
            {
                if (now - looseAt < LooseChandeliers.SinkSeconds + .9f) return true;
                float sunk = looseHomeY - loose.transform.localPosition.y;
                Vector3 end = frame.InverseTransformPoint(loose.Point(loose.Length, ObstacleClock.Now)), top = frame.InverseTransformPoint(loose.Top);
                float sway = new Vector2(end.x - top.x, end.z - top.z).magnitude;
                int others = 0;
                for (int k = 0; k < looseSet.Ranks; k++) if (k != LooseRank && looseSet.Fallen(k)) others++;
                Check("P20 a loose chandelier runs out with its rider through the middle of its swing; the one hung fast holds",
                      Mathf.Abs(sunk - looseSet.Sink(LooseRank)) < .05f && sway < .05f && !loose.enabled && fast.enabled && onLoose.Drops == 1 && onFast.Drops == 0 &&
                      looseSet.Falls == 1 && others == 0 && looseSet.Proven(LooseRank),
                      "down " + F(sunk) + " m (its sink " + F(looseSet.Sink(LooseRank)) + "), its end " + F(sway) + " m off straight under its pivot, its hoop " +
                      (loose.enabled ? "can still be taken" : "out of reach") + ", its rider told to let go " + onLoose.Drops + " time(s); the one hung fast " +
                      (fast.enabled ? "swings on" : "is off") + (looseSet.Proven(LooseRank) ? " and is proven" : " but is NOT marked proven") + ", its rider told " + onFast.Drops + " time(s); fallen in all " + looseSet.Falls + ", other pairs' " + others);
                if (!NoCapture)
                {
                    float z = B.ScreenZ + B.RopeAlong[LooseRank];
                    Capture("hall_17_chandelier_fallen", new Vector3(13f, 21.5f, z - 13f), new Vector3(0f, 16.5f, z), Vector3.up, 60f, false, 1536, 1024, false);
                    Capture("hall_18_from_a_candle_beam", new Vector3(0f, B.BeamY(B.BeamAfter[0]) + 1.7f, B.BeamZ(B.BeamAfter[0]) - .9f),
                            new Vector3(0f, 17.5f, z + 6f), Vector3.up, 74f, false, 1536, 1024, false);
                }
                Object.Destroy(onLoose.gameObject);
                looseSet.Relieve();
                looseAt = now;
                looseStage = 3;
                return true;
            }
            if (looseStage == 3)
            {
                if (now - looseAt < LooseChandeliers.RaiseSeconds + .6f) return true;
                float off = Mathf.Abs(looseHomeY - loose.transform.localPosition.y);
                Check("P21 the relief winds a fallen chandelier back up", looseSet.Relieved && off < .02f && loose.enabled && !looseSet.Fallen(LooseRank),
                      F(off) + " m off its pivot, its hoop " + (loose.enabled ? "to be taken again" : "still out of reach"));
                onLoose = Rider(loose, "on the relieved one");
                looseAt = now;
                looseStage = 4;
                return true;
            }
            // R1059: relieved, a swing holds 2.5 s at each end, and the one wound back up grows into its swing first
            if (now - looseAt < LooseChandeliers.GrowSeconds + B.RopePeriod + 2f * (float)BE.ChandelierHold + .6f) return true;
            Vector3 swung = frame.InverseTransformPoint(loose.Point(loose.Length, ObstacleClock.Now)) - frame.InverseTransformPoint(loose.Top);
            Check("P22 relieved, every chandelier holds: a rider on the one that fell, for a whole swing", !looseSet.Fallen(LooseRank) && onLoose.Drops == 0 && looseSet.Falls == 1,
                  "fallen " + (looseSet.Fallen(LooseRank) ? "again" : "no more") + ", its rider told to let go " + onLoose.Drops + " time(s), its end now " +
                  F(new Vector2(swung.x, swung.z).magnitude) + " m off straight under its pivot");
            looseStage = 5;
            return false;
        }

        // ------------------------------------------------------------------ R1059: the easy way

        static int easyStage, easyThrows;
        static float easyAt, bodyOff;
        static double easyClock;
        static RideProbe onCloth;
        // What the watch after the relief has seen (each the first time, walked across and pictured then): a waiter
        // standing at the long table with his tray lifted, one at the counter, a queen's gate down at each stop, a lift
        // standing open at the dais.
        static bool sawTable, sawCounter, sawLift, tableOk, counterOk;
        static readonly bool[] sawGate = new bool[2], gateOk = new bool[2];
        static string waiterTable = "", waiterCounter = "", liftSeen = "";
        static readonly string[] gateSeen = new string[2];
        // The longest the watch goes on: the lifts switch within 28.2 s of the relief and stand open at the dais within a
        // cycle (18.8 s) of that.
        const float EasyWatchLimit = 50f;

        // True while it runs (last: the hall is left with its relief given). The section's relief as a round gives it
        // (SectionRelief.Apply), a stand-in on the cloth. Then the frames are watched until a waiter has stood at the long
        // table and one at the counter, a queen's gate has been down at each stop, a lift has stood open at the dais, the
        // fountain's pieces are all there and a whole trick has gone by. Then: what the relief switched; the stands,
        // sampled from the clock (every pose is its function); the fountain's way walked; its pictures.
        static bool EasyWayTest()
        {
            if (content == null || easyStage >= 3) return false;
            float now = Time.time;
            var trick = content.GetComponentInChildren<TableclothTrick>();
            if (easyStage == 0)
            {
                Log("");
                Log("== Play: the easy way (R1059); the section's relief given as a round gives it (SectionRelief.Apply)");
                var go = new GameObject("R1059 stand-in on the cloth");
                go.transform.SetParent(frame, false);
                go.transform.localPosition = new Vector3(B.RunnerX, B.TableY + .02f, B.TableZ0 + 3f);
                go.AddComponent<SphereCollider>().radius = .25f;
                onCloth = go.AddComponent<RideProbe>();
                easyThrows = trick != null ? trick.Throws : -1;
                sawTable = sawCounter = sawLift = tableOk = counterOk = false;
                sawGate[0] = sawGate[1] = gateOk[0] = gateOk[1] = false;
                waiterTable = waiterCounter = liftSeen = gateSeen[0] = gateSeen[1] = "NOT seen";
                bodyOff = 0f;
                easyClock = ObstacleClock.Now;
                SectionRelief.EasyWays = true;   // R1131: the game sends eagles instead; this checks the easy way itself
                string what = SectionRelief.Apply(frame.GetComponent<PawnRushSection>());
                SectionRelief.EasyWays = false;
                Log("      " + (string.IsNullOrEmpty(what) ? "(nothing: the relief had been given)" : what));
                easyAt = now;
                easyStage = 1;
                return true;
            }
            if (easyStage == 1)
            {
                double clock = ObstacleClock.Now;
                float since = now - easyAt;
                EasyWatch(clock);
                bool seen = sawTable && sawCounter && sawGate[0] && sawGate[1] && sawLift;
                if (!(seen && FountainPlaced(out _, out _) && since >= (trick != null ? trick.Period : 0f) + 1f) && since < EasyWatchLimit) return true;
                Log("      watched " + F(since) + " s after the relief; " + liftSeen);
                if (onCloth != null) Object.Destroy(onCloth.gameObject);
                EasyRelieved(trick, clock);
                Check("P24 relieved, the waiters walk and stand: one at the long table, his tray lifted level with it; one at the counter, his tray level with its top - a walk from each tray finds a floor (at most 0.45 m between), no step up, room for a pawn; their bodies stay on the floor",
                      tableOk && counterOk && bodyOff < .03f,
                      "at the table: " + waiterTable + "; at the counter: " + waiterCounter + "; a body drawn off its root's lift by at most " + F(bodyOff) + " m");
                EasyLifts();
                EasyWaltz();
                EasyChandeliers();
                EasyFountain();
                if (!NoCapture && Only == null)
                {
                    void Shot(string name, Vector3 eye, Vector3 target, float fov) =>
                        pictures.Enqueue(() => Capture(name, eye, target, Vector3.up, fov, false, 1536, 1024, false));
                    Shot("easy_6_fountain_wafer_spiral", new Vector3(-14f, 18.5f, 21f), new Vector3(-27.7f, 12.5f, 9.2f), 55f);
                    Shot("easy_7_fountain_from_the_buffet", new Vector3(-27.7f, 9.8f, 19.5f), new Vector3(-27.7f, 11f, 9.2f), 66f);
                    Shot("easy_8_fountain_sugar_to_the_loft", new Vector3(-18.5f, 24f, 14.5f), new Vector3(-26.5f, 18.5f, 6.5f), 58f);
                }
                easyStage = 2;
                return true;
            }
            if (pictures.Count > 0) { pictures.Dequeue()(); return true; }
            easyStage = 3;
            return false;
        }

        // A frame after the relief: what stands now, looked at the first time it does - a waiter at the long table or at the
        // counter (a walk from his tray onto it), a queen at a stop with her gate down (a walk from her shoulders across it),
        // a lift open at the dais - and pictured.
        static void EasyWatch(double clock)
        {
            bool shots = !NoCapture && Only == null;
            foreach (var w in content.GetComponentsInChildren<BanquetWaiter>())
            {
                var body = w.GetComponent<BanquetWaiterBody>();
                if (body != null) bodyOff = Mathf.Max(bodyOff, Mathf.Abs(body.Drawn - w.Raised));
                if (!w.Eased || clock < w.EasedFrom + .1 || Math.Abs(w.Walked(clock, out _) - w.Walked(clock - .1, out _)) > 1e-6) continue;
                double along = w.Along(clock);
                bool table = Math.Abs(along - BE.TableStand) < .01, counter = Math.Abs(along - BE.CounterStand) < .01;
                if (!(table && !sawTable) && !(counter && !sawCounter)) continue;
                Physics.SyncTransforms();
                var root = frame.InverseTransformPoint(w.transform.position);
                float trayTop = root.y + B.TrayY, floorY = table ? B.TableY : B.TrayY;
                var pole = w.transform.Find(BanquetWaiterBody.PoleName);
                bool poled = pole != null && pole.gameObject.activeSelf;
                string walk = Crossing(new Vector3(root.x - B.StackR - .4f, floorY, root.z), new Vector3((table ? B.TableX1 : B.CounterX1) - 1f, floorY, root.z), .45f, out bool ok);
                ok &= Mathf.Abs(trayTop - floorY) < .03f && poled == table;
                string seen = w.name + " " + F(clock - easyClock) + " s after the relief, his tray's top at " + F(trayTop) + " m (" + (table ? "the table's " : "the counter's ") +
                              F(floorY) + "), " + (poled ? "a lift pole drawn" : "no lift pole") + "; the walk from it " + walk;
                if (table) { sawTable = true; tableOk = ok; waiterTable = seen; }
                else { sawCounter = true; counterOk = ok; waiterCounter = seen; }
                Log("      " + (table ? "at the table: " : "at the counter: ") + seen);
                if (!shots) continue;
                if (table) Capture("easy_1_waiter_lifts_his_tray_to_the_table", new Vector3(24.5f, 8.4f, root.z - 7.5f), new Vector3(26.6f, B.TableY, root.z + .5f), Vector3.up, 55f, false, 1536, 1024, false);
                else Capture("easy_2_waiter_stands_at_the_counter", new Vector3(21.5f, 6.2f, root.z + 6f), new Vector3(26.6f, B.TrayY, root.z - .5f), Vector3.up, 55f, false, 1536, 1024, false);
            }
            foreach (var g in content.GetComponentsInChildren<BanquetQueenGate>())
            {
                var c = g.Couple;
                if (c == null || g.Down(clock) < .999f || g.Down(clock - .1) < .999f) continue;
                BE.WaltzGate(clock, c.EasedFrom, BanquetWaltz.Period, BanquetWaltz.AlightAt, out int stop);
                if (stop < 0 || sawGate[stop]) continue;
                Physics.SyncTransforms();
                var t = c.transform;
                float p = BanquetWaltz.Pair, top = BanquetWaltz.Shoulder;
                Vector3 At(float x, float y, float z) => frame.InverseTransformPoint(t.TransformPoint(new Vector3(x, y, z)));
                // from her shoulders (clear of her collar) out across the gate to the floor beyond
                Vector3 a = At(p + BanquetWaltz.ShoulderR - .4f, top, 0f), b = At(p + BanquetQueenGate.HingeR + BanquetQueenGate.GateLong + .6f, top, 0f);
                a.y = b.y = top;
                string walk = Crossing(a, b, .1f, out bool ok);
                int others = 0;
                foreach (var o in content.GetComponentsInChildren<BanquetQueenGate>()) if (o != g && o.Down(clock) > 0f) others++;
                var rail = t.Find(BanquetQueenGate.RailName);
                float sunk = rail != null ? -rail.localPosition.y : float.NaN;
                ok &= others == 0 && sunk < .005f;
                sawGate[stop] = true;
                gateOk[stop] = ok;
                gateSeen[stop] = "couple " + (c.Couple + 1) + " " + F(clock - easyClock) + " s after the relief, her rail " + (rail == null ? "MISSING" : F(sunk) + " m under its height") +
                                 ", other gates down " + others + "; the walk from her shoulders across her gate " + walk;
                Log("      " + (stop == 0 ? "at the dais: " : "at the rostrum: ") + gateSeen[stop]);
                if (shots) Capture(stop == 0 ? "easy_3_queen_gate_at_the_dais" : "easy_4_queen_gate_at_the_rostrum", At(p + 6.5f, top + 3.2f, 1.8f), At(p + 1f, top + .6f, 0f), Vector3.up, 60f, false, 1536, 1024, false);
            }
            if (sawLift) return;
            foreach (var lift in content.GetComponentsInChildren<ClocheLift>())
            {
                if (lift.Which != ClocheLift.Part.Platter || !lift.Eased || clock < lift.EasedFrom + .1) continue;
                lift.Heights(clock, out float platter, out float cloche);
                lift.Heights(clock - .1, out float before, out float was);
                if (Mathf.Min(platter, before) < lift.Rise - 1e-3f || Mathf.Min(cloche, was) < lift.Open - 1e-3f) continue;
                sawLift = true;
                var at = frame.InverseTransformPoint(lift.transform.position);
                liftSeen = lift.name + " stood open at the dais " + F(clock - easyClock) + " s after the relief (its platter at " + F(at.y) + " m)";
                if (shots) Capture("easy_5_cloche_lift_open_at_the_dais", new Vector3(at.x + 3f, B.DaisY + 3.6f, B.ClocheZ - 10f), new Vector3(at.x, B.DaisY + .8f, B.ClocheZ + 1f), Vector3.up, 60f, false, 1536, 1024, false);
                break;
            }
        }

        // A walk from `a` to `b` (the section's frame, at the floor's height): a point every 5 cm, a floor looked for under
        // each (within 0.3 m of the line). Says the widest stretch with no floor, the highest step up from one floor to the
        // next, and where a pawn's body (a capsule 0.28 m round from 0.22 to 1.73 m over the floor) has no room; `ok` if
        // the widest stretch is at most `gap`, no step up is over 0.13 m and there is room all along.
        static string Crossing(Vector3 a, Vector3 b, float gap, out bool ok)
        {
            float length = (b - a).magnitude, widest = 0f, run = 0f, highest = 0f, lastY = float.NaN;
            int n = Mathf.Max(1, Mathf.CeilToInt(length / .05f)), blocked = 0;
            string firstBlock = "";
            for (int i = 0; i <= n; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, (float)i / n);
                float y = float.NaN;
                if (Physics.Raycast(frame.TransformPoint(p) + frame.up * .9f, -frame.up, out var hit, 1.6f, ~0, QueryTriggerInteraction.Ignore))
                    y = frame.InverseTransformPoint(hit.point).y;
                if (float.IsNaN(y) || Mathf.Abs(y - p.y) > .3f)
                {
                    if (i > 0) run += length / n;
                    widest = Mathf.Max(widest, run);
                    continue;
                }
                run = 0f;
                if (!float.IsNaN(lastY)) highest = Mathf.Max(highest, y - lastY);
                lastY = y;
                Vector3 feet = frame.TransformPoint(new Vector3(p.x, y, p.z));
                if (Physics.CheckCapsule(feet + frame.up * .5f, feet + frame.up * 1.45f, .28f, ~0, QueryTriggerInteraction.Ignore))
                {
                    blocked++;
                    if (firstBlock == "") firstBlock = " (the first at " + V(p) + ")";
                }
            }
            ok = widest <= gap && highest <= .13f && blocked == 0;
            return F(length) + " m: the widest stretch with no floor " + F(widest) + " m, the highest step up " + F(highest) + " m, no room for a pawn at " + blocked + " of " + (n + 1) + " points" + firstBlock;
        }

        // P23: what the relief did - the trick over (a stand-in on the cloth not thrown), every waiter, lift and couple
        // switched or to switch within its bound, every chandelier held, the small kettledrum aiming each throw, the
        // fountain's pieces laid; none of R960's decks.
        static void EasyRelieved(TableclothTrick trick, double clock)
        {
            bool stopped = trick != null && trick.Phase(clock) == trick.Phase(clock + 3.0);
            bool trickOver = trick != null && trick.Relieved && stopped && trick.Throws == easyThrows;
            int waiters = 0, waitersOk = 0, bodies = 0, lifts = 0, liftsOk = 0, couples = 0, couplesOk = 0, gates = 0, ropes = 0, held = 0;
            foreach (var w in content.GetComponentsInChildren<BanquetWaiter>())
            {
                waiters++;
                if (w.Eased && w.EasedFrom >= easyClock - 1e-6 && w.EasedFrom - easyClock <= BE.WaiterCycle + 1e-3) waitersOk++;
                if (w.GetComponent<BanquetWaiterBody>() != null) bodies++;
            }
            foreach (var l in content.GetComponentsInChildren<ClocheLift>())
            {
                lifts++;
                if (l.Eased && l.EasedFrom >= easyClock - 1e-6 && l.EasedFrom - easyClock <= 40.0) liftsOk++;
            }
            foreach (var c in content.GetComponentsInChildren<WaltzCouple>())
            {
                couples++;
                if (c.Eased && c.EasedFrom >= easyClock - 1e-6 && c.EasedFrom - easyClock <= 2.0 * BanquetWaltz.Period + 1e-3) couplesOk++;
                if (c.GetComponent<BanquetQueenGate>() != null) gates++;
            }
            foreach (var rope in content.GetComponentsInChildren<RopeLine>())
            {
                if (!rope.name.StartsWith("BH chandelier")) continue;
                ropes++;
                if (rope.Held && rope.HeldFrom <= clock && Mathf.Abs(rope.Hold - (float)BE.ChandelierHold) < 1e-4f) held++;
            }
            LaunchPad small = null;
            foreach (var pad in content.GetComponentsInChildren<LaunchPad>()) if (pad.name == B.SmallDrumHead) small = pad;
            FountainPlaced(out int placed, out int pieces);
            bool decks = frame.Find(ReliefWay.RootName) != null;
            Check("P23 relieved: the tablecloth trick is over; the waiters, cloche lifts and couples switch to their easy schedules (each at its own seam); every chandelier holds at its ends; the small kettledrum aims each throw; the fountain's way is laid; no decks",
                  trickOver && waiters == B.Waiters && waitersOk == waiters && bodies == waiters && lifts == 4 && liftsOk == lifts && couples == BanquetWaltz.Couples && couplesOk == couples &&
                  gates == couples && ropes == B.RopeAlong.Length * B.LinesX.Length && held == ropes && small != null && !small.SameThrow && pieces == BE.FountainWay().Count && !decks,
                  "the trick " + (trick == null ? "MISSING" : (trick.Relieved ? "relieved" : "NOT relieved") + ", its clock " + (stopped ? "stopped " : "RUNNING ") +
                  F(trick.Phase(clock)) + " s into its " + F(trick.Period) + " s, thrown since the relief " + (trick.Throws - easyThrows) + " (a stand-in stood on the cloth)") +
                  "; waiters eased " + waitersOk + "/" + waiters + " (with a body kept down " + bodies + "); lift parts eased " + liftsOk + "/" + lifts + "; couples eased " + couplesOk + "/" + couples +
                  " (with a gate " + gates + "); chandeliers held " + held + "/" + ropes + "; the small kettledrum " + (small == null ? "MISSING" : small.SameThrow ? "throws all alike" : "aims each throw") +
                  "; the fountain's pieces " + pieces + " (" + BE.FountainWay().Count + " on paper, " + placed + " placed)" + (decks ? "; R960's decks LAID" : ""));
        }

        // P25: the lifts' stands, from the clock (ClocheLift.Heights is its function): from each platter's seam, over three
        // easy cycles, how long it stands open at the table and at the dais (whole stands only), whether anything jumps at
        // the seam, and whether the other stands open at the dais while one does at the table.
        static void EasyLifts()
        {
            double cycle = BE.LiftPeriod(BE.EasyLiftBoard, BE.EasyLiftTop);
            const double step = .02;
            var platters = new List<ClocheLift>();
            var parts = content.GetComponentsInChildren<ClocheLift>();
            foreach (var l in parts) if (l.Which == ClocheLift.Part.Platter) platters.Add(l);
            // 0 moving, 1 open at the table, 2 open at the dais
            int State(ClocheLift l, double t, float slack)
            {
                l.Heights(t, out float p, out float c);
                if (c < l.Open - slack) return 0;
                if (p < slack) return 1;
                return p > l.Rise - slack ? 2 : 0;
            }
            bool ok = platters.Count == 2;
            string detail = "";
            double latest = double.NegativeInfinity;
            foreach (var l in platters)
            {
                if (!l.Eased) { ok = false; detail += " " + l.name + " NOT eased;"; continue; }
                double from = l.EasedFrom;
                latest = Math.Max(latest, from);
                l.Heights(from - 1e-4, out float p0, out float c0);
                l.Heights(from + 1e-4, out float p1, out float c1);
                float jump = Mathf.Abs(p1 - p0) + Mathf.Abs(c1 - c0);
                int twin = 0;
                float x = l.transform.localPosition.x;
                foreach (var c in parts)
                    if (c.Which == ClocheLift.Part.Cloche && Mathf.Abs(c.transform.localPosition.x - x) < .5f && c.Eased && Math.Abs(c.EasedFrom - from) < 1e-6) twin++;
                var stands = new int[3];
                var shortest = new[] { float.MaxValue, float.MaxValue, float.MaxValue };
                var longest = new float[3];
                int last = State(l, from, 1e-4f);
                double began = double.NaN;   // the stand the seam falls in is not a whole one
                for (int i = 1, n = (int)(3.0 * cycle / step); i <= n; i++)
                {
                    double t = from + i * step;
                    int s = State(l, t, 1e-4f);
                    if (s == last) continue;
                    if (last != 0 && !double.IsNaN(began))
                    {
                        float length = (float)(t - began);
                        stands[last]++;
                        shortest[last] = Mathf.Min(shortest[last], length);
                        longest[last] = Mathf.Max(longest[last], length);
                    }
                    began = t;
                    last = s;
                }
                ok &= jump < .01f && twin == 1 && stands[1] >= 2 && stands[2] >= 2 && shortest[1] >= 5.95f && shortest[2] >= 5.95f && longest[1] <= 6.05f && longest[2] <= 6.05f;
                detail += " " + l.name + ": switched " + F(from - easyClock) + " s after the relief" + (jump < .01f ? "" : ", JUMPING " + F(jump) + " m") + (twin == 1 ? "" : ", its cloche NOT with it") +
                          ", open at the table " + stands[1] + " times (" + F(shortest[1]) + ".." + F(longest[1]) + " s), at the dais " + stands[2] + " times (" + F(shortest[2]) + ".." + F(longest[2]) + " s);";
            }
            int together = 0, clash = 0;
            if (ok)
                for (double t = latest; t < latest + cycle; t += .05)
                    for (int k = 0; k < 2; k++)
                    {
                        if (State(platters[k], t, 1e-6f) != 1) continue;
                        together++;
                        if (State(platters[1 - k], t, 1e-3f) != 2) clash++;
                    }
            Check("P25 relieved, the cloche lifts stand open 6 s at the table and 6 s at the dais, switched with no jump; while one stands open at the table the other does at the dais",
                  ok && together > 0 && clash == 0, detail + " one open at the table and the other not at the dais at " + clash + " of " + together + " moments");
        }

        // P26: the waltz's stops - each stop's gate walked across when it was down (EasyWatch); from the clock, over four
        // dance periods from the seam, that only one gate is down at a time and that each stop's lamps are lit while its
        // gate is down and dark between; no jump where the dance switched.
        static void EasyWaltz()
        {
            var couples = content.GetComponentsInChildren<WaltzCouple>();
            var gates = content.GetComponentsInChildren<BanquetQueenGate>();
            var lamps = new[] { new List<ClockLamp>(), new List<ClockLamp>() };
            foreach (var lamp in content.GetComponentsInChildren<ClockLamp>())
            {
                int s = lamp.name.StartsWith("BH boarding lamp") ? 0 : lamp.name.StartsWith("BH alighting lamp") ? 1 : -1;
                if (s >= 0) lamps[s].Add(lamp);
            }
            bool eased = couples.Length == BanquetWaltz.Couples;
            float jump = 0f;
            foreach (var c in couples)
            {
                eased &= c.Eased;
                if (c.Eased) jump = Mathf.Max(jump, (c.Queen(c.EasedFrom + 1e-4) - c.Queen(c.EasedFrom - 1e-4)).magnitude);
            }
            var down = new int[2];
            var darkWhileDown = new int[2];
            var dark = new int[2];
            int twoDown = 0;
            const double step = .05;
            if (eased && gates.Length > 0)
            {
                double from = couples[0].EasedFrom, period = BanquetWaltz.Period;
                for (double t = from; t < from + 4.0 * period; t += step)
                {
                    int downs = 0, at = -1;
                    foreach (var g in gates)
                        if (g.Down(t) >= .999f)
                        {
                            downs++;
                            BE.WaltzGate(t, g.Couple.EasedFrom, period, BanquetWaltz.AlightAt, out at);
                        }
                    if (downs > 1) twoDown++;
                    for (int s = 0; s < 2; s++)
                    {
                        bool lit = lamps[s].Count > 0;
                        foreach (var lamp in lamps[s]) lit &= lamp.Lit(t);
                        if (!lit) dark[s]++;
                        if (downs > 0 && at == s)
                        {
                            down[s]++;
                            if (!lit) darkWhileDown[s]++;
                        }
                    }
                }
            }
            Check("P26 relieved, the waltz stands at its stops: at the dais and at the rostrum the standing queen's gate is down and her rail up; a walk from her shoulders across it finds a floor all the way, no step up over 0.13 m, room for a pawn; one gate down at a time; no jump where the dance switched; a stop's lamps lit while its gate is down, dark between",
                  eased && gateOk[0] && gateOk[1] && jump < .01f && twoDown == 0 && down[0] > 0 && down[1] > 0 && darkWhileDown[0] == 0 && darkWhileDown[1] == 0 && dark[0] > 0 && dark[1] > 0,
                  "at the dais: " + gateSeen[0] + "; at the rostrum: " + gateSeen[1] + "; the queens moved " + F(jump) + " m at the seam; from the clock, over four dance periods: a gate down at the dais " +
                  F(down[0] * step) + " s (its lamps dark then " + F(darkWhileDown[0] * step) + " s, dark in all " + F(dark[0] * step) + " s), at the rostrum " + F(down[1] * step) + " s (dark then " +
                  F(darkWhileDown[1] * step) + " s, in all " + F(dark[1] * step) + " s); two gates down at once " + F(twoDown * step) + " s");
        }

        // P27: every chandelier's held swing, from the clock (RopeLine.Angle is its function): over two held cycles from
        // its seam, its whole stands at each end; no jolt at the seam.
        static void EasyChandeliers()
        {
            const double step = .02;
            int ropes = 0, good = 0;
            float shortest = float.MaxValue, longest = 0f, jump = 0f;
            string bad = "";
            foreach (var rope in content.GetComponentsInChildren<RopeLine>())
            {
                if (!rope.name.StartsWith("BH chandelier")) continue;
                ropes++;
                if (!rope.Held) { bad += " " + rope.name + " NOT held;"; continue; }
                double from = rope.HeldFrom, cycle = rope.Period + 2.0 * rope.Hold;
                float j = Mathf.Abs(rope.Angle(from + 1e-4) - rope.Angle(from - 1e-4));
                jump = Mathf.Max(jump, j);
                int far = 0, near = 0, run = 0, runFrom = 0;
                float lo = float.MaxValue, hi = 0f, last = rope.Angle(from);
                for (int i = 1, n = (int)(2.0 * cycle / step); i <= n; i++)
                {
                    float a = rope.Angle(from + i * step);
                    bool still = Mathf.Abs(a - last) < 1e-6f;
                    last = a;
                    if (still)
                    {
                        if (run++ == 0) runFrom = i;
                        continue;
                    }
                    if (run > 0 && runFrom > 1)
                    {
                        float length = (run + 1) * (float)step;
                        lo = Mathf.Min(lo, length);
                        hi = Mathf.Max(hi, length);
                        if (rope.Angle(from + (i - 1) * step) > 0f) far++; else near++;
                    }
                    run = 0;
                }
                shortest = Mathf.Min(shortest, lo);
                longest = Mathf.Max(longest, hi);
                if (far > 0 && near > 0 && lo >= 2.45f && hi <= 2.55f && j < .002f) good++;
                else bad += " " + rope.name + " (stands far " + far + ", near " + near + ", " + F(lo) + ".." + F(hi) + " s, its seam " + F(j * Mathf.Rad2Deg) + " deg);";
            }
            Check("P27 relieved, every chandelier stands 2.5 s at each end of its swing, with no jolt where it switched",
                  ropes == B.RopeAlong.Length * B.LinesX.Length && good == ropes,
                  good + "/" + ropes + " ropes; their stands " + F(shortest) + ".." + F(longest) + " s; the most a rope turned at its seam " + F(jump * Mathf.Rad2Deg) + " deg" + bad);
        }

        // The fountain's pieces: how many there are and how many are in place (their colliders on).
        static bool FountainPlaced(out int placed, out int total)
        {
            placed = total = 0;
            var way = content.Find(B.EasyFountainName);
            if (way == null) return false;
            foreach (var piece in way.GetComponentsInChildren<BanquetFountainPiece>(true))
            {
                total++;
                if (piece.Placed) placed++;
            }
            return total > 0 && placed == total;
        }

        // P28: the fountain's way walked - a point every 0.25 m along BanquetEasyRules.FountainWalk, from the buffet's
        // floor to the loft's. Under each a floor at the line's height; no step up over 0.13 m from one point to the next;
        // no slope over 14.5 degrees across 1.5 m (13 on paper); room for a pawn's body. P29: nothing drawn in the way,
        // 0.35 m to either side of the walked line from 0.15 to 1.85 m over it (the way's own pieces not asked) - a corner
        // of a drawn thing's mesh in there is in the way.
        static void EasyFountain()
        {
            var way = content.Find(B.EasyFountainName);
            FountainPlaced(out int placed, out int total);
            int solid = 0, solids = 0;
            if (way != null)
                foreach (var piece in way.GetComponentsInChildren<BanquetFountainPiece>(true))
                    foreach (var c in piece.GetComponentsInChildren<Collider>(true))
                    {
                        solids++;
                        if (c.enabled) solid++;
                    }
            var walk = BE.FountainWalk(.25);
            var line = new List<Vector3>();
            foreach (var w in walk) line.Add(new Vector3((float)w[0], (float)w[1], (float)w[2]));
            float run = 0f, highest = 0f, steepest = 0f, lastY = float.NaN;
            int holes = 0, inRow = 0, longest = 0, blocked = 0;
            string firstHole = "", firstBlock = "";
            var trail = new List<Vector2>();   // (metres run on the level, floor height)
            for (int i = 0; i < line.Count; i++)
            {
                var p = line[i];
                if (i > 0) run += new Vector2(p.x - line[i - 1].x, p.z - line[i - 1].z).magnitude;
                float y = float.NaN;
                if (Physics.Raycast(frame.TransformPoint(p) + frame.up * .9f, -frame.up, out var hit, 1.6f, ~0, QueryTriggerInteraction.Ignore))
                    y = frame.InverseTransformPoint(hit.point).y;
                if (float.IsNaN(y) || Mathf.Abs(y - p.y) > .3f)
                {
                    holes++;
                    longest = Mathf.Max(longest, ++inRow);
                    if (firstHole == "") firstHole = " first at " + V(p) + (float.IsNaN(y) ? " (nothing under it)" : " (the floor " + F(y) + " m)");
                    continue;
                }
                inRow = 0;
                if (!float.IsNaN(lastY)) highest = Mathf.Max(highest, y - lastY);
                lastY = y;
                trail.Add(new Vector2(run, y));
                for (int k = trail.Count - 1; k >= 0; k--)
                {
                    if (run - trail[k].x < 1.5f - .01f) continue;
                    if (run - trail[k].x < 1.5f + .3f) steepest = Mathf.Max(steepest, Mathf.Atan2(y - trail[k].y, run - trail[k].x) * Mathf.Rad2Deg);
                    break;
                }
                Vector3 feet = frame.TransformPoint(new Vector3(p.x, y, p.z));
                if (Physics.CheckCapsule(feet + frame.up * .5f, feet + frame.up * 1.45f, .28f, ~0, QueryTriggerInteraction.Ignore))
                {
                    blocked++;
                    if (firstBlock == "") firstBlock = " first at " + V(p);
                }
            }
            Check("P28 relieved, the fountain's way is all there and walked from the buffet's floor to the loft: a floor under every step, no step up, no steep slope, room for a pawn",
                  way != null && total == BE.FountainWay().Count && placed == total && solids > 0 && solid == solids && longest <= 1 && highest <= .13f && steepest <= 14.5f && blocked == 0,
                  (way == null ? "NO " + B.EasyFountainName : total + " pieces (" + BE.FountainWay().Count + " on paper), placed " + placed + ", colliders on " + solid + "/" + solids) + "; " +
                  line.Count + " points along " + F(run) + " m on the level; without a floor " + holes + " (most in a row " + longest + ")" + firstHole + "; the highest step up " + F(highest) +
                  " m; the steepest 1.5 m " + F(steepest) + " degrees; no room for a pawn at " + blocked + firstBlock);

            var rooms = new List<Room>();
            for (int i = 0; i + 4 < line.Count; i += 4)
            {
                Vector3 a = line[i], b = line[i + 4], along = new Vector3(b.x - a.x, 0f, b.z - a.z);
                if (along.magnitude < .05f) continue;
                var toWorld = frame.localToWorldMatrix * Matrix4x4.TRS((a + b) * .5f + Vector3.up * 1f, Quaternion.LookRotation(along.normalized, Vector3.up), Vector3.one);
                rooms.Add(RoomOf("the walk " + V(a) + " -> " + V(b), toWorld, new Vector3(.35f, .85f + .5f * Mathf.Abs(b.y - a.y), along.magnitude * .5f)));
            }
            var found = new List<string>();
            int asked = 0;
            foreach (var r in content.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (way != null && r.transform.IsChildOf(way)) continue;
                if (r.name.StartsWith("BH steam puff") || r.name.EndsWith("_LOD1") || r.name.EndsWith("_LOD2")) continue;
                var box = r.bounds;
                if (box.size.sqrMagnitude < 1e-4f) continue;
                var near = rooms.FindAll(room => room.world.Intersects(box));
                if (near.Count == 0) continue;
                asked++;
                var corners = Corners(r);
                foreach (var room in near)
                {
                    int inside = 0;
                    Vector3 first = Vector3.zero;
                    if (corners == null) { inside = 1; first = box.center; }   // no mesh to ask: its box is all there is
                    else
                        foreach (var c in corners)
                        {
                            var q = room.toLocal.MultiplyPoint3x4(c);
                            if (Mathf.Abs(q.x) > room.half.x || Mathf.Abs(q.y) > room.half.y || Mathf.Abs(q.z) > room.half.z) continue;
                            if (inside++ == 0) first = c;
                        }
                    if (inside == 0) continue;
                    if (found.Count < 30)
                        found.Add(r.name + (corners == null ? " (by its box)" : " (" + inside + " corners, one at " + V(frame.InverseTransformPoint(first)) + ")") + " in " + room.name);
                    else if (found.Count == 30) found.Add("...");
                    break;
                }
            }
            Check("P29 nothing drawn stands in the fountain's way (0.35 m either side of the walked line, 0.15 to 1.85 m over it)",
                  found.Count == 0, rooms.Count + " stretches of the walk; drawn things near them " + asked + ", in the way " + found.Count + (found.Count > 0 ? ": " + string.Join("; ", found) : ""));
        }

        // A drawn thing's mesh corners in the world as it stands now (a skinned one baked), or null if it has none to ask.
        static Vector3[] Corners(Renderer r)
        {
            if (r is SkinnedMeshRenderer skinned)
            {
                var baked = new Mesh();
                skinned.BakeMesh(baked, true);
                var toWorld = r.transform.localToWorldMatrix;
                var verts = baked.vertices;
                var corners = new Vector3[verts.Length];
                for (int i = 0; i < verts.Length; i++) corners[i] = toWorld.MultiplyPoint3x4(verts[i]);
                Object.Destroy(baked);
                return corners;
            }
            var filter = r.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) return null;
            using (var data = Mesh.AcquireReadOnlyMeshData(filter.sharedMesh))
            {
                var md = data[0];
                if (md.vertexCount == 0) return null;
                var verts = new NativeArray<Vector3>(md.vertexCount, Allocator.Temp);
                md.GetVertices(verts);
                var toWorld = r.transform.localToWorldMatrix;
                var corners = new Vector3[verts.Length];
                for (int i = 0; i < verts.Length; i++) corners[i] = toWorld.MultiplyPoint3x4(verts[i]);
                verts.Dispose();
                return corners;
            }
        }

        // A box of walking room: where it is (world to its own frame), its half sizes there, and the box round it in the
        // world (for a first, cheap look).
        struct Room
        {
            public string name;
            public Matrix4x4 toLocal;
            public Vector3 half;
            public Bounds world;
        }

        static Room RoomOf(string name, Matrix4x4 toWorld, Vector3 half)
        {
            var world = new Bounds(toWorld.MultiplyPoint3x4(Vector3.zero), Vector3.zero);
            for (int i = 0; i < 8; i++)
                world.Encapsulate(toWorld.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? -half.x : half.x, (i & 2) == 0 ? -half.y : half.y, (i & 4) == 0 ? -half.z : half.z)));
            return new Room { name = name, toLocal = toWorld.inverse, half = half, world = world };
        }

        static void Judge()
        {
            bool Near(float a, float b, float within) => Mathf.Abs(a - b) <= within;
            int waiters = 0, waitersOk = 0, cloches = 0, clochesOk = 0, ropes = 0, ropesOk = 0;
            string worst = "";
            foreach (var kv in ranges)
            {
                if (kv.Key.StartsWith("BH waiter"))
                {
                    waiters++;
                    // 14 s at 2.2 m/s is 31 m, more than the 29 m lane: each covers at least 20 m and stays in the lane.
                    bool ok = kv.Value.x >= B.WaiterZ0 - .05f && kv.Value.y <= B.WaiterZ0 + B.WaiterLane + .05f && kv.Value.y - kv.Value.x > 20f;
                    if (ok) waitersOk++; else worst += " " + kv.Key + " " + F(kv.Value.x) + ".." + F(kv.Value.y);
                }
                else if (kv.Key.StartsWith("BH cloche"))
                {
                    // The platter from the table to the dais; the cloche from shut on the platter at the table to open over it
                    // at the dais.
                    cloches++;
                    bool platter = kv.Key.StartsWith("BH cloche platter");
                    float low = B.PlatterTop, high = B.DaisY + (platter ? 0f : B.ClocheOpen);
                    bool ok = Near(kv.Value.x, low, .06f) && Near(kv.Value.y, high, .06f);
                    if (ok) clochesOk++; else worst += " " + kv.Key + " " + F(kv.Value.x) + ".." + F(kv.Value.y);
                }
                else if (kv.Key.StartsWith("BH chandelier"))
                {
                    ropes++;
                    int k = kv.Key[kv.Key.Length - 1] - '1';
                    float mid = B.ScreenZ + B.RopeAlong[k];
                    bool ok = Near(kv.Value.x, mid - B.RopeEnd(k), .2f) && Near(kv.Value.y, mid + B.RopeEnd(k), .2f);
                    if (ok) ropesOk++; else worst += " " + kv.Key + " " + F(kv.Value.x) + ".." + F(kv.Value.y);
                }
            }
            Check("P2 waiters walk the lane (and are cut back to the kitchen)", waiters == B.Waiters && waitersOk == B.Waiters && wraps >= B.Waiters,
                  waitersOk + " of " + waiters + ", " + wraps + " cuts back to the kitchen" + worst);
            Check("P3 cloche lifts: platters from the table to the dais, cloches shut on them below and open over them above", cloches == 4 && clochesOk == 4,
                  clochesOk + " of " + cloches + worst);
            Check("P4 chandeliers' ends swing 4.18 m each way (5.14 m for the second line)", ropes == 10 && ropesOk == 10, ropesOk + " of " + ropes + worst);
            // R1045: the curtain is gone (R1027 had stood it open for good): nothing of it is built, and the orchestra's floor
            // ends a run all through the play (only the relief puts it out).
            var orchestraFloor = content.Find(B.OrchestraFloorKill);
            bool noCurtain = content.Find("BH pleat S1") == null && content.Find("BH pleat N1") == null && content.Find("BH curtain rail") == null;
            Check("P5 no stage curtain; the orchestra's floor ends a run", noCurtain && orchestraFloor != null && orchestraFloor.gameObject.activeInHierarchy,
                  (noCurtain ? "no curtain" : "the curtain is still built") + ", the orchestra floor's kill volume " +
                  (orchestraFloor == null ? "missing" : orchestraFloor.gameObject.activeInHierarchy ? "on" : "off"));
            var cx = ranges.TryGetValue("couple x", out var x) ? x : Vector2.zero;
            var cz = ranges.TryGetValue("couple z", out var z) ? z : Vector2.zero;
            Check("P6 the couples go round the whole floor", Near(cx.x, BanquetWaltz.TrackW, .1f) && Near(cx.y, BanquetWaltz.TrackE, .1f) &&
                  Near(cz.x, BanquetWaltz.TrackS, .1f) && Near(cz.y, BanquetWaltz.TrackN, .1f),
                  "middles x " + F(cx.x) + ".." + F(cx.y) + ", z " + F(cz.x) + ".." + F(cz.y));
            var trick = content.GetComponentInChildren<TableclothTrick>();
            Check("P7 the tablecloth is pulled every 10 s", trick != null && trick.Pulls >= 1,
                  "pulls " + (trick != null ? trick.Pulls : -1) + " (nobody on the cloth: throws " + (trick != null ? trick.Throws : -1) + ")");
            // The lamps: lit for 1.6 s of every stop's period (R1027: 6.7 s, a quarter of the time).
            string lit = "";
            bool lampsOk = lampLit.Count == 4;
            foreach (var kv in lampLit)
            {
                float share = kv.Value / Mathf.Max(.001f, watchedTime);
                lit += " " + kv.Key + " " + F(100f * share) + " %";
                lampsOk &= share > .2f && share < .45f;
            }
            Check("P9 the boarding and alighting lamps light as queens stop", lampsOk, lampLit.Count + " of 4 lit at all;" + lit);
            // R828: the cables' hooks (the platters' lugs) go from the table to the dais, the chains' (the cloches' handles) from
            // shut on the platter at the table to open over it at the dais, and every line stays on its hook and its pulley.
            int hoists = 0, hoistsOk = 0;
            string hoistWorst = "";
            foreach (var kv in ranges)
            {
                if (!kv.Key.StartsWith("hoist BH")) continue;
                hoists++;
                bool chain = kv.Key.Contains("chain");
                float handle = B.ClocheBand + 1.35f, low = B.PlatterTop + (chain ? handle : .07f), high = B.DaisY + (chain ? B.ClocheOpen + handle : .07f);
                bool ok = Near(kv.Value.x, low, .08f) && Near(kv.Value.y, high, .08f);
                if (ok) hoistsOk++; else hoistWorst += " " + kv.Key.Substring(6) + " " + F(kv.Value.x) + ".." + F(kv.Value.y);
            }
            float off = ranges.TryGetValue("hoist ends off", out var o) ? o.y : float.NaN;
            Check("P10 the cloche lifts hang from the frame: cables and chains follow them from the table to the dais", hoists == 6 && hoistsOk == 6 && off < .35f,
                  hoistsOk + " of " + hoists + " lines' hooks over the whole way, the farthest a line's end was from its hook or pulley " + F(off) + " m" + hoistWorst);
            int tiers = 0, tiersOk = 0;
            string rippleRuns = "";
            foreach (var r in content.GetComponentsInChildren<ChocolateRipples>())
            {
                tiers++;
                var run = ranges.TryGetValue("ripples " + r.name, out var v) ? v : new Vector2(float.NaN, float.NaN);
                float lowest = -ChocolateRipples.Half - .01f;   // a ring's middle: its top 1 cm under the rim, a tier's height on
                bool ok = Near(run.x, lowest, .1f) && Near(run.y, r.Height + lowest, .1f);
                if (ok) tiersOk++;
                rippleRuns += " " + r.name.Substring(3) + " " + F(run.x) + ".." + F(run.y) + " of " + F(r.Height) + " m";
            }
            Check("P11 the chocolate's ripples run down the whole of each tier, rim to foot", tiers == 3 && tiersOk == 3, tiersOk + " of " + tiers + ";" + rippleRuns);
            // 12-27: a climber's hips .45 m out from the bowl and from each tier, on its four sides, as PawnRushClimbSfx asks: the
            // chocolate's own loop is there and is the one picked, not the shared taps on stone.
            const string chocoClimb = "BanquetHallSfx/BhChocoClimb";
            var chocoFrame = content.GetComponentInParent<PawnRushSection>().transform;
            int climbs = 0;
            string chocoWrong = Resources.Load<AudioClip>(chocoClimb) != null ? "" : " no clip;";
            for (int k = -1; k < B.TierR.Length; k++)
            {
                float foot = k < 0 ? B.BuffetY : k == 0 ? B.BowlTop : B.TierTop[k - 1], top = k < 0 ? B.BowlTop : B.TierTop[k];
                float out_ = (k < 0 ? B.BowlR : B.TierR[k]) + .45f;
                for (int side = 0; side < 4; side++)
                {
                    var dir = Quaternion.Euler(0f, 90f * side, 0f) * Vector3.forward * out_;
                    var held = CourseSurfaceSound.Held(chocoFrame.TransformPoint(new Vector3(B.Fountain.x + dir.x, (foot + top) * .5f, B.Fountain.y + dir.z)), 1f);
                    if (held != null && held.climb == chocoClimb && held.climbGain > 0f) climbs++;
                    else chocoWrong += " " + (k < 0 ? "bowl" : "tier " + (k + 1)) + " side " + side + ";";
                }
            }
            Check("P30 climbing the fountain's bowl and tiers sounds of chocolate", climbs == 16 && chocoWrong.Length == 0, climbs + " of 16 spots;" + chocoWrong);
            // 11-25: the dressed table's show. The plates' colliders rock (a few degrees, never off their place, never
            // under the table) and every candle is out while the cloth is in the magician's hands and burns while it lies.
            var show = content.GetComponent<BanquetTableShow>();
            if (show == null) Log("NOT RUN: P12 the dressed table's show (no BanquetTableShow: the dressing is off or the trick is missing)");
            else
            {
                Vector2 R(string key) => ranges.TryGetValue(key, out var r) ? r : new Vector2(float.NaN, float.NaN);
                Vector2 tip = R("plate tip"), offPlace = R("plate off"), lift = R("plate lift"), lying = R("candles lying"), away = R("candles away");
                Check("P12 the dressed table's show: the plates rock where they stand, the candles go out and are lit with the cloth",
                      show.Plates == B.PlateZ.Length && show.Sheets > 0 && show.Candles > 0 && tip.y > 2f && tip.y < 8f && offPlace.y < .02f &&
                      lift.x > -.01f && lift.y < .2f && lying.x == show.Candles && away.y == 0f,
                      "plates " + show.Plates + ", tipped up to " + F(tip.y) + " deg, off their place " + F(offPlace.y) + " m, lifted " + F(lift.x) + ".." + F(lift.y) +
                      " m; cloth meshes " + show.Sheets + ", ware " + show.WarePieces + "; candles " + show.Candles + ", burning " + F(lying.x) + ".." + F(lying.y) +
                      " while the cloth lies and " + F(away.x) + ".." + F(away.y) + " while it is away");
            }
            // R845: the stage's show. R1045: the curtain is gone - the stage lit throughout and the four violinists playing
            // (the model's two bassists hidden).
            var stage = content.GetComponent<BanquetStageShow>();
            if (stage == null) Log("NOT RUN: P13 the stage's show (no BanquetStageShow: the dressing is off)");
            else
            {
                Vector2 R(string key) => ranges.TryGetValue(key, out var r) ? r : new Vector2(float.NaN, float.NaN);
                Vector2 playing = R("stage players"), stageLit = R("stage lit");
                int bassists = 0;
                var musicians = GrandBanquetHallDressing.ModelOn(content, "bh_musicians");
                if (musicians != null)
                    foreach (var t in musicians.GetComponentsInChildren<Renderer>())
                        if (t.name.StartsWith("BH bassist", StringComparison.Ordinal)) bassists++;
                Check("P13 the stage's show: the stage lit, the four violinists playing, no bassists",
                      stage.Musicians == 4 && playing.y > 1f && stageLit.x > .9f && stage.StageLights == 3 && bassists == 0,
                      "stage lights " + stage.StageLights + " at " + F(stageLit.x) + ".." + F(stageLit.y) + "; players " + stage.Musicians + " leaning up to " + F(playing.y) +
                      " deg; bassists drawn " + bassists + "; " + F(stage.Cost) + " ms a frame");
            }
            // R845: the waltz's show - the gowns and the partners found, every collider left as it was built.
            var waltzShow = content.GetComponent<BanquetWaltzShow>();
            if (waltzShow == null) Log("NOT RUN: P14 the waltz's show (no BanquetWaltzShow: the dressing is off)");
            else
                Check("P14 the waltz's show: the queens' gowns flare and the partners rise with the beat", waltzShow.Couples == BanquetWaltz.Couples &&
                      waltzShow.Partners == BanquetWaltz.Couples && waltzShow.Gowns > 0,
                      "couples " + waltzShow.Couples + ", partners " + waltzShow.Partners + ", skinned gowns " + waltzShow.Gowns);
            var fountainCheck = content.GetComponent<BanquetFountainShow>();
            if (fountainCheck == null) Log("NOT RUN: P16 the fountain's show (no BanquetFountainShow: the dressing is off)");
            else
                Check("P16 the fountain's show: chocolate sheets over every tier and round the crown, drops down them, rings across the pools, the chocolate sliding",
                      fountainCheck.Sheets == B.TierR.Length + 1 && fountainCheck.RipplesHidden == 3 * B.Ripples && fountainCheck.Drops == 21 && fountainCheck.Rings == 12 && fountainCheck.Surfaces > 0,
                      "chocolate sheets " + fountainCheck.Sheets + " (the builder's ripple rings drawn as their swells: " + fountainCheck.RipplesHidden + " hidden), drops " + fountainCheck.Drops + ", rings " + fountainCheck.Rings + ", chocolate surfaces " + fountainCheck.Surfaces);
            // R1027: the timpanist's show - both arms found, each mallet up and down over the period (watched from the pictures).
            var timpaniShow = content.GetComponentInChildren<BanquetTimpaniShow>();
            if (timpaniShow == null) Check("P17 the timpanist plays: both mallets rise over the period and come down on the stroke", false, "no BanquetTimpaniShow");
            else
            {
                Vector2 R(string key) => ranges.TryGetValue(key, out var r) ? r : new Vector2(float.NaN, float.NaN);
                Vector2 mn = R("mallet N"), ms = R("mallet S");
                Check("P17 the timpanist plays: both mallets rise over the period and come down on the stroke",
                      timpaniShow.Drums == 2 && mn.x < .15f && mn.y > .9f && ms.x < .15f && ms.y > .9f,
                      "drums " + timpaniShow.Drums + ", the north mallet raised " + F(mn.x) + " .. " + F(mn.y) + ", the south " + F(ms.x) + " .. " + F(ms.y));
            }
            ShowsChecks();
            var liftCheck = content.GetComponent<BanquetLiftShow>();
            if (liftCheck == null) Log("NOT RUN: P15 the cloche lifts' show (no BanquetLiftShow: the dressing is off)");
            else
            {
                Vector2 R(string key) => ranges.TryGetValue(key, out var r) ? r : new Vector2(float.NaN, float.NaN);
                Vector2 turned = R("lift turned"), steamed = R("lift steam"), jolt = R("lift jolt");
                Check("P15 the cloche lifts' show: the pulleys turn with the lines, steam rises as a cloche lifts off, the lifts jolt as they arrive",
                      liftCheck.Lifts == 2 && liftCheck.PulleyMeshes > 0 && turned.y > 1000f && steamed.y >= 4f && jolt.y > .01f && jolt.y < .06f,
                      "lifts " + liftCheck.Lifts + ", skinned frame meshes " + liftCheck.PulleyMeshes + ", pulleys turned up to " + F(turned.y) +
                      " deg, steam puffs up to " + F(steamed.y) + ", jolt up to " + F(jolt.y) + " m");
            }
            Log("      " + F(samples) + " frames watched");
        }

        // (11-26) Which way the platters' walked tops face: their triangles within 1 cm of the top and 2 m of the middle,
        // how many face up (seen from above) and how many down (seen from below only: the table shows through them).
        static void PlatterFaces()
        {
            foreach (var lift in content.GetComponentsInChildren<ClocheLift>())
            {
                if (lift.Which != ClocheLift.Part.Platter) continue;
                int up = 0, down = 0;
                foreach (var f in lift.GetComponentsInChildren<MeshFilter>())
                {
                    var m = f.sharedMesh;
                    if (m == null || !m.isReadable || !f.name.EndsWith("_LOD0")) continue;
                    var v = m.vertices;
                    var tr = m.triangles;
                    for (int i = 0; i + 2 < tr.Length; i += 3)
                    {
                        Vector3 a = f.transform.TransformPoint(v[tr[i]]), b = f.transform.TransformPoint(v[tr[i + 1]]), c = f.transform.TransformPoint(v[tr[i + 2]]);
                        var top = lift.transform.position.y;
                        if (Mathf.Abs(a.y - top) > .01f || Mathf.Abs(b.y - top) > .01f || Mathf.Abs(c.y - top) > .01f) continue;
                        var mid = (a + b + c) / 3f - lift.transform.position;
                        if (new Vector2(mid.x, mid.z).magnitude > 2f) continue;
                        if (Vector3.Cross(b - a, c - a).y > 0f) up++; else down++;
                    }
                    Log("      platter " + lift.name + " mesh " + f.name + ": top triangles facing up " + up + ", down " + down +
                        "; root y " + F(frame.InverseTransformPoint(lift.transform.position).y));
                    var rend = f.GetComponent<Renderer>();
                    string mats = "";
                    if (rend != null) foreach (var mm in rend.sharedMaterials) mats += " " + (mm != null ? mm.name + "/" + mm.shader.name + "/q" + mm.renderQueue : "null");
                    Log("        submeshes " + m.subMeshCount + ", renderer " + (rend == null ? "none" : rend.GetType().Name + " enabled " + rend.enabled + " visible " + rend.isVisible) + ", materials" + mats);
                    for (int s = 0; s < m.subMeshCount; s++) Log("        submesh " + s + ": " + m.GetSubMesh(s).indexCount / 3 + " triangles");
                }
            }
        }

        // R845: the shows' parts found and every skinned picture drawn by its part's LOD group (a skinned mesh out of
        // its group would be drawn at every level at once).
        static void ShowsChecks()
        {
            var grouped = new HashSet<Renderer>();
            foreach (var g in content.GetComponentsInChildren<LODGroup>(true))
                foreach (var lod in g.GetLODs())
                    if (lod.renderers != null)
                        foreach (var r in lod.renderers) if (r != null) grouped.Add(r);
            int skins = 0, loose = 0;
            string looseNames = "";
            foreach (var s in content.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (s.sharedMesh == null || !s.sharedMesh.name.EndsWith("(연출 뼈대)", StringComparison.Ordinal)) continue;
                skins++;
                if (s.name.Contains("_LOD") && !grouped.Contains(s)) { loose++; if (loose <= 3) looseNames += " " + s.name; }
            }
            Check("P17 the shows' skinned pictures are each drawn by their part's LOD group", skins > 0 && loose == 0,
                  skins + " skinned, " + loose + " outside a LOD group" + looseNames);
            var waiter = content.GetComponent<BanquetWaiterShow>();
            var great = content.GetComponent<BanquetGreatChandelierShow>();
            var dais = content.GetComponent<BanquetDaisShow>();
            var guests = content.GetComponent<BanquetGuestShow>();
            var hall = content.GetComponent<BanquetHallShow>();
            if (waiter == null || great == null || dais == null || guests == null || hall == null)
            {
                Log("NOT RUN: P18 the waiters', great chandelier's, dais's, guests' and walls' shows (the dressing is off)");
                return;
            }
            Check("P18 the waiters waddle, the great chandelier and the head tables' candles burn, the guests watch, the walls' sconces burn and banners stir",
                  waiter.Waiters == B.Waiters && great.Candles == 24 && great.Skinned > 0 && dais.Candles > 0 &&
                  guests.Guests == 9 && hall.Candles > 0 && hall.Banners > 0,
                  "waiters " + waiter.Waiters + "; great chandelier candles " + great.Candles + ", crystal meshes " + great.Skinned + "; head tables' candles " +
                  dais.Candles + "; guests " + guests.Guests + "; sconce candles " + hall.Candles + ", banners " + hall.Banners);
            var wand = content.GetComponent<BanquetWandShow>();
            Check("P19 the magician's wand is found (its tip raised beside him) and carries the magic",
                  wand != null && wand.Found && wand.TipInFrame.y > 3f && wand.TipInFrame.y < 9f,
                  wand == null ? "no wand show" : "tip " + wand.TipInFrame.ToString("F2") + ", bright " + F(wand.Brightness) + ", sparks " + wand.Sparks);
        }

        static void Pictures()
        {
            // What the moving pictures show at the moment of the pictures (the cloth is away for 2.2 s of its 10).
            var trick = content.GetComponentInChildren<TableclothTrick>();
            if (trick != null)
            {
                var cloth = trick.transform.Find("BH tablecloth/BH cloth");
                var shown = cloth != null ? cloth.GetComponent<Renderer>() : null;
                Log("      at the pictures: the trick " + F(trick.Phase(ObstacleClock.Now)) + " s into its 10 s, the cloth " +
                    (shown == null ? "missing" : shown.enabled ? "drawn at z " + F(frame.InverseTransformPoint(cloth.position).z) + ", scale z " + F(cloth.parent.localScale.z) : "away"));
            }
            if (NoCapture || Only != null) return;
            void Shot(string name, Vector3 eye, Vector3 target, float fov, bool hideShell = true) =>
                pictures.Enqueue(() => Capture(name, eye, target, Vector3.up, fov, false, 1536, 1024, hideShell));
            pictures.Enqueue(() => Capture("hall_00_top", new Vector3(0f, 120f, 36f), new Vector3(0f, 0f, 36f), Vector3.forward, 40f, true, 1024, 1152, true));
            Shot("hall_01_from_south_east", new Vector3(70f, 62f, -24f), new Vector3(-4f, 6f, 38f), 50f);
            Shot("hall_02_from_east", new Vector3(78f, 40f, 40f), new Vector3(-6f, 8f, 36f), 52f);
            Shot("entry_01_landing", new Vector3(B.DoorX, B.EntryY + 1.6f, .3f), new Vector3(B.DoorX - 3f, B.EntryY - .4f, 20f), 60f, false);
            Shot("entry_02_from_the_table", new Vector3(15f, 9f, 24f), new Vector3(18f, 3f, 4f), 62f, false);
            Shot("hall_15_girders", new Vector3(-7f, 20f, 8f), new Vector3(1f, 25f, 24f), 62f, false);
            Shot("hall_16_organ", new Vector3(-9f, 13f, 24f), new Vector3(-20f, 10f, 32f), 60f, false);
            Shot("hall_03_servery_waiters", new Vector3(14f, 8f, 1f), new Vector3(27f, 3f, 14f), 62f, false);
            Shot("hall_04_long_table", new Vector3(24f, 9.5f, 13f), new Vector3(19f, 5f, 40f), 60f, false);
            Shot("hall_05_cloches_dais", new Vector3(30f, 14f, 44f), new Vector3(17f, 8f, 56f), 55f);
            Shot("hall_06_waltz_from_dais", new Vector3(-4f, 14f, 60f), new Vector3(-6f, 3f, 36f), 66f, false);
            Shot("hall_07_stage_timpani", new Vector3(-6f, 17f, 30f), new Vector3(-24f, 10f, 36f), 66f, false);
            Shot("hall_08_buffet_fountain", new Vector3(-12f, 16f, 22f), new Vector3(-27f, 11f, 8f), 60f, false);
            Shot("hall_09_chandeliers", new Vector3(18f, 26f, 2f), new Vector3(0f, 19f, 36f), 62f, false);
            Shot("hall_10_balcony", new Vector3(14f, 22f, 50f), new Vector3(0f, 16f, B.BalconyZ0 + 3f), 55f, false);
            Shot("hall_11_dais_gallery", new Vector3(16f, 13.5f, 59f), new Vector3(-4.25f, 10.5f, 56.5f), 60f, false);
            Shot("hall_12_fountain_close", new Vector3(-19f, 13.5f, 16f), new Vector3(-27.7f, 12f, 9.2f), 60f, false);
            Shot("hall_13_from_the_loft", new Vector3(-2.6f, 21.6f, 4f), new Vector3(0f, 18f, 30f), 66f, false);
            Shot("hall_14_chandelier_close", new Vector3(-8.5f, 21f, 13.5f), new Vector3(-2.6f, 19.8f, B.ScreenZ + B.RopeAlong[1]), 42f, false);
            Shot("hall_15_great_chandelier", new Vector3(10f, 22f, 28f), new Vector3(0f, 18.5f, B.GreatZ), 52f, false);
            Shot("hall_16_cloche_lifts", new Vector3(20f, 9f, 41.5f), new Vector3(20f, 10.5f, B.ClocheZ), 66f, false);
            // R1027: the dais's screened ends and the china cabinet (the user's screenshots 1 and 2), a queen at the gallery
            Shot("hall_17_dais_west_screen", new Vector3(-10f, 13.5f, 50f), new Vector3(-14f, 11.5f, 56.5f), 60f, false);
            Shot("hall_18_china_cabinet", new Vector3(18.5f, 12.6f, 59f), new Vector3(25.2f, 11.4f, 58.9f), 58f, false);
            Shot("hall_19_boarding_queen", new Vector3(-4.25f, 12.6f, 61f), new Vector3(-4.25f, 10.6f, 53.4f), 62f, false);
        }

        static void Capture(string name, Vector3 eye, Vector3 target, Vector3 up, float fieldOfView, bool flat, int width, int height, bool hideShell)
        {
            if (frame == null || captureCamera == null) return;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { Log("NOT RUN: picture " + name + " (no graphics device)"); return; }
            captureCamera.transform.position = frame.TransformPoint(eye);
            captureCamera.transform.rotation = Quaternion.LookRotation(frame.TransformPoint(target) - frame.TransformPoint(eye), frame.TransformDirection(up));
            captureCamera.orthographic = flat;
            if (flat) captureCamera.orthographicSize = fieldOfView;
            else captureCamera.fieldOfView = fieldOfView;
            captureCamera.aspect = (float)width / height;
            var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var before = RenderTexture.active;
            Texture2D picture = null;
            if (hideShell) foreach (var r in shell) r.enabled = false;
            try
            {
                texture.Create();
                var request = new RenderPipeline.StandardRequest { destination = texture };
                if (GraphicsSettings.currentRenderPipeline != null)
                {
                    if (!RenderPipeline.SupportsRenderRequest(captureCamera, request)) { Log("NOT RUN: picture " + name + " (render request unsupported)"); return; }
                    RenderPipeline.SubmitRenderRequest(captureCamera, request);
                }
                else { captureCamera.targetTexture = texture; captureCamera.Render(); captureCamera.targetTexture = null; }
                RenderTexture.active = texture;
                picture = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0f, 0f, texture.width, texture.height), 0, 0);
                picture.Apply();
                File.WriteAllBytes(Path.Combine(Folder, name + ".png"), picture.EncodeToPNG());
                Log("      picture " + name + ".png");
            }
            finally
            {
                foreach (var r in shell) r.enabled = true;
                RenderTexture.active = before;
                if (picture != null) Object.DestroyImmediate(picture);
                texture.Release(); Object.DestroyImmediate(texture);
            }
        }

        static void Finish()
        {
            foreach (var e in errors) Log("ERROR logged in Play: " + e.Split('\n')[0]);
            Check("P8 errors logged in Play", errors.Count == 0, errors.Count.ToString());
            int bad = failures.Count + SessionState.GetInt(EditBadKey, 0);
            Log("");
            Log("Grand banquet hall result: " + (bad == 0 ? "PASS" : "FAIL (" + bad + ", Edit and Play together)"));
            StopPlay(bad == 0 ? 0 : 1);
        }

        static void StopPlay(int code)
        {
            stopping = true;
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

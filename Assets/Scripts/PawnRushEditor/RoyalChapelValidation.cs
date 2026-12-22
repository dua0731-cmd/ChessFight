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
using N = ChessFight.PawnRush.RoyalChapelBuilder.Names;
using Object = UnityEngine.Object;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush.Editor
{
    // R1131: the Royal Chapel's own checks (왕실 예배당), on the wardrobe's framework (RoyalWardrobeValidation), for the grey
    // box of the user's level design specification v1.0. Two runs, both on a copy of the project in batch mode
    // (Tools/Run-RoyalChapel.ps1):
    //   Edit  the prefab's stored values and the section set's draft entry; the chapel built by RoyalChapelBuilder in a
    //         scratch scene without waking: what is there and the state bytes (E2), that every solid is unclimbable (E3),
    //         the section checks (SectionValidator, E5), and rays with the section at the origin (E6): the drums' openings
    //         and shells, the screen, the wax's flow, the organ's face, a leaf on the south page and the open gutter, the
    //         glass across each bridge and its ledges.
    //   Play  the chapel alone in Play Mode: every body kinematic and the seed through (P1); each device set off by hand and
    //         watched through its phases - a drum turns half round, a pedal blows and rests, a leaf flips, lies as a bridge
    //         and comes back, a bell breaks its glass and it is whole again (P2-P5); bridge 1's second rope alone breaks
    //         the glass both its bells hold and it is whole again (P6); no error logged (P9); pictures.
    // Every timing and layout number comes from RoyalChapelRules or the built geometry; the tolerances are the checks' own.
    // Not a play test with people and not online (the bots are RoyalChapelBotTest).
    [InitializeOnLoad]
    public static class RoyalChapelValidation
    {
        const string ActiveKey = "ChessFight.R1131.Chapel.ValidatePlay";
        const string ExitKey = "ChessFight.R1131.Chapel.ValidateExit";
        const string CodeKey = "ChessFight.R1131.Chapel.ValidateCode";
        const string Folder = "Logs/RoyalChapelValidation";
        const string Report = "chapel.txt";
        public const string SectionPrefab = "Assets/Prefabs/PawnRushSections/Late_3-6_RoyalChapel.prefab";
        const string SetPath = "Assets/Settings/PawnRushSections.asset";
        const int LateSlot = 4;

        static readonly Vector3 PlayEntry = new Vector3(100f, 30f, 200f);
        const double T0 = 1762000003.25, StartLead = 30;
        const int PlaySeed = 7;
        const float Settle = 1f, RuntimeLimit = 400f;

        static readonly List<string> failures = new List<string>(), errors = new List<string>();
        static readonly Queue<Action> pictures = new Queue<Action>();
        static Transform frame, content;
        static PawnRushSection section;
        static Camera captureCamera;
        static int stage;
        static float stageAt;
        static double beganAt;
        static bool stopping;

        static RoyalChapelValidation()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += CompleteExit;
        }

        // ------------------------------------------------------------------ the report

        static void Header(string mode, string what)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1131 royal chapel, " + mode + " checks (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "): " + what + "\n");
        }

        static void Log(string value)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), value + "\n");
            if (value.Length > 0) Debug.Log("[RoyalChapel] " + value);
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
            Log("Royal chapel " + mode + " result: " + (failures.Count == 0 ? "PASS" : "FAIL (" + failures.Count + ")"));
            foreach (var f in failures) Log("  " + f);
            try { File.Copy(Path.Combine(Folder, Report), Path.Combine(Folder, "chapel_" + mode.ToLowerInvariant() + ".txt"), true); }
            catch (IOException) { }
            return failures.Count;
        }

        static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            if (condition.Contains("Host type is not matching")) return;
            errors.Add(condition);
        }

        static Vector3 W(Vector3 local) => frame.TransformPoint(local);
        static Vector3 L(Vector3 world) => frame.InverseTransformPoint(world);
        static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
        static float F(double v) => (float)v;
        static string D(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);
        static string Fmt(Vector3 p) => string.Format(CultureInfo.InvariantCulture, "({0:0.00}, {1:0.00}, {2:0.00})", p.x, p.y, p.z);

        // ------------------------------------------------------------------ Edit

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Chapel (Edit)", false, 213)]
        public static void RunEditMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            int bad = RunEdit(false);
            EditorUtility.DisplayDialog("Royal Chapel (Edit)", bad == 0 ? "왕실 예배당 Edit 검사 통과 (오류 0)"
                : "왕실 예배당 Edit 검사 실패 " + bad + "개 - " + Folder + "/" + Report + "를 보세요", "확인");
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
            failures.Clear(); errors.Clear();
            Header("Edit", "the prefab's stored values; the chapel built by RoyalChapelBuilder in a scratch scene at (0, 0, 20000) without waking, " +
                   "E1-E6 and the section checks (SectionValidator).\nNot a play test and not online.");
            E1Prefab();
            var scratch = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, batch ? NewSceneMode.Single : NewSceneMode.Additive);
            Application.logMessageReceived += OnLog;
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SectionPrefab);
                if (prefab == null) { Check(false, "E1 no section prefab at " + SectionPrefab); return End("Edit"); }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scratch);
                go.transform.position = new Vector3(0f, 0f, 20000f);
                var chapel = go.GetComponent<RoyalChapelSection>();
                section = go.GetComponent<PawnRushSection>();
                if (chapel == null || section == null) { Check(false, "E1 " + SectionPrefab + " lacks RoyalChapelSection or PawnRushSection"); return End("Edit"); }
                RoyalChapelBuilder.Build(chapel);
                frame = section.transform;
                content = frame.Find(RoyalChapelSection.ContentName);
                if (content == null) { Check(false, "E1 RoyalChapelBuilder.Build left no " + RoyalChapelSection.ContentName); return End("Edit"); }
                Physics.SyncTransforms();
                E2Inventory();
                E3NoClimb();
                E5Sections();
                Vector3 home = frame.position;
                frame.position = Vector3.zero;
                Physics.SyncTransforms();
                try { E6Rays(); }
                finally
                {
                    frame.position = home;
                    Physics.SyncTransforms();
                }
                Check(errors.Count == 0, "E0 " + errors.Count + " error(s) logged while building and checking, the first: " + (errors.Count > 0 ? errors[0].Split('\n')[0] : ""));
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                if (!batch) EditorSceneManager.CloseScene(scratch, true);
            }
            return End("Edit");
        }

        // E1: the prefab holds only its root, with the Rules' entry and exit; the late slot lists it as a draft.
        static void E1Prefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SectionPrefab);
            if (prefab == null) { Check(false, "E1 no prefab at " + SectionPrefab); return; }
            var root = prefab.GetComponent<PawnRushSection>();
            Check(root != null && prefab.GetComponent<RoyalChapelSection>() != null, "E1 " + SectionPrefab + " lacks PawnRushSection or RoyalChapelSection");
            Check(prefab.transform.childCount == 0, "E1 " + SectionPrefab + " is not root-only (" + prefab.transform.childCount + " children)");
            if (root != null)
            {
                Check((root.ExitLocal.position - RoyalChapelSection.Exit).magnitude < 1e-4f, "E1 the prefab stores exit " + Fmt(root.ExitLocal.position) + ", the Rules say " + Fmt(RoyalChapelSection.Exit));
                Check((root.EntryLocal.position - RoyalChapelSection.Entry).magnitude < 1e-4f && root.Id == RoyalChapelSection.Id,
                      "E1 the prefab stores entry " + Fmt(root.EntryLocal.position) + " (the Rules say " + Fmt(RoyalChapelSection.Entry) + ") and id " + root.Id);
            }
            var set = AssetDatabase.LoadAssetAtPath<PawnRushSectionSet>(SetPath);
            if (set == null) { Check(false, "E1 no section set at " + SetPath); return; }
            int drafted = 0, drawn = 0;
            for (int s = 0; s < set.SlotCount; s++)
            {
                var slot = set[s];
                if (slot == null) continue;
                if (slot.prefabs != null && slot.prefabs.Contains(prefab)) drawn++;
                if (slot.drafts != null && slot.drafts.Contains(prefab)) drafted += s == LateSlot ? 1 : 100;
            }
            Check(drafted == 1 && drawn == 0, "E1 the set lists the chapel " + (drafted % 100) + " time(s) in slot " + LateSlot + "'s drafts, " + (drafted / 100) + " in another slot's, " + drawn + " among the prefabs a round draws");
            if (failures.Count == 0)
                Pass("E1 the prefab is root-only with the Rules' entry " + Fmt(RoyalChapelSection.Entry) + " and exit " + Fmt(RoyalChapelSection.Exit) + "; the set drafts the chapel in slot " + LateSlot);
        }

        // E2: the devices, the checkpoints, the course parts; the state bytes; every body kinematic.
        static void E2Inventory()
        {
            int drums = content.GetComponentsInChildren<ChapelDrum>(true).Length, pedals = content.GetComponentsInChildren<ChapelPedal>(true).Length;
            int leaves = content.GetComponentsInChildren<ChapelLeaf>(true).Length, bells = content.GetComponentsInChildren<ChapelBell>(true).Length;
            int wax = content.GetComponentsInChildren<ChapelWax>(true).Length, flows = content.GetComponentsInChildren<ChapelWaxFlow>(true).Length;
            int pipes = content.GetComponentsInChildren<ChapelPipes>(true).Length;
            int cps = content.GetComponentsInChildren<CourseCheckpoint>(true).Length, kills = content.GetComponentsInChildren<KillVolume>(true).Length;
            int paths = content.GetComponentsInChildren<ProgressPath>(true).Length, gaps = content.GetComponentsInChildren<IntendedGap>(true).Length;
            Check(drums == RC.DrumCount && pedals == RC.PedalCount && leaves == RC.LeafCount && bells == RC.BellCount && wax == 1 && flows == 1 && pipes == 1,
                  "E2 devices: " + drums + " drums, " + pedals + " pedals, " + leaves + " leaves, " + bells + " bells, " + wax + " wax, " + flows + " flows, " + pipes + " pipes");
            Check(cps == RC.CheckpointX.Length && kills >= 1 && paths == 1 && gaps == 3, "E2 course: " + cps + " checkpoints, " + kills + " kill volumes, " + paths + " progress paths, " + gaps + " meant gaps");
            int bytes = section.GetComponentsInChildren<ISectionNetPart>(true).Sum(p => p.NetBytes);
            Check(bytes == RC.NetBytes, "E2 the state takes " + bytes + " bytes, the Rules " + RC.NetBytes);
            int bodies = 0, loose = 0;
            foreach (var body in content.GetComponentsInChildren<Rigidbody>(true))
            {
                bodies++;
                if (!body.isKinematic) loose++;
            }
            Check(loose == 0, "E2 " + loose + " of " + bodies + " bodies are not kinematic");
            Check(content.GetComponent<ChapelRound>() != null, "E2 no ChapelRound on Content");
            int renderers = content.GetComponentsInChildren<MeshRenderer>(true).Length, colliders = content.GetComponentsInChildren<Collider>(true).Count(c => !c.isTrigger);
            if (drums == RC.DrumCount && pedals == RC.PedalCount && leaves == RC.LeafCount && bells == RC.BellCount && pipes == 1 && bytes == RC.NetBytes && loose == 0)
                Pass("E2 3 drums, 3 pedals, 2 leaves, 5 bells, the wax and its flow, the pipes; 7 checkpoints, " + kills + " kill volumes, the progress path, 3 meant gaps; " +
                     bytes + " state bytes; " + bodies + " bodies all kinematic; " + renderers + " pictures, " + colliders + " solids");
        }

        // E3: every solid is unclimbable (NoClimbSurface), but the bells' grips, which are held (GrabOnlySurface), and the pipes'
        // screen's two stages, which are climbed (v2).
        static void E3NoClimb()
        {
            int solids = 0, grips = 0, climbed = 0;
            var bad = new List<string>();
            foreach (var c in content.GetComponentsInChildren<Collider>(true))
            {
                if (c.isTrigger) continue;
                solids++;
                if (c.GetComponent<GrabOnlySurface>() != null) { grips++; continue; }
                bool noClimb = c.GetComponent<NoClimbSurface>() != null;
                if (c.name == N.Screen(0) || c.name == N.Screen(1))
                {
                    if (noClimb) bad.Add(c.name + " (should be climbed)");
                    else climbed++;
                    continue;
                }
                if (!noClimb) bad.Add(c.name);
            }
            Check(bad.Count == 0, "E3 " + bad.Count + " solid(s) climbable where they should not be (or not where they should): " + string.Join(", ", bad.Take(8)));
            Check(grips == RC.BellCount && climbed == RC.PipeStages, "E3 " + grips + " grips, one a bell; " + climbed + " climbed stages");
            if (bad.Count == 0 && grips == RC.BellCount && climbed == RC.PipeStages)
                Pass("E3 all " + solids + " solids are unclimbable but the " + grips + " bell grips (held, never climbed) and the screen's " + climbed + " stages (climbed)");
        }

        // E5: the section checks every section passes.
        static void E5Sections()
        {
            var notes = new List<string>();
            var errs = SectionValidator.Run(section, notes);
            foreach (var n in notes) Log("  note: " + n);
            foreach (var e in errs) Check(false, "E5 " + e);
            if (errs.Count == 0) Pass("E5 SectionValidator: no error");
        }

        // A ray in the section frame: what it hits first (within `reach`), and where.
        static bool Ray(Vector3 from, Vector3 dir, float reach, out RaycastHit hit) =>
            Physics.Raycast(W(from), frame.TransformDirection(dir), out hit, reach, ~0, QueryTriggerInteraction.Ignore);

        static void E6Rays()
        {
            int before = failures.Count;
            float ground = F(RC.Ground), screen = F(RC.ScreenZ);
            // The drums: a ray into the middle of each one's loft opening runs into its grid wall; one just inside its shell
            // meets the shell short of the grid; beside the drums the screen.
            for (int k = 0; k < RC.DrumCount; k++)
            {
                float x = F(RC.DrumX[k]);
                bool hitGrid = Ray(V(x, ground + .6, screen - 5), Vector3.forward, 8f, out var h);
                Check(hitGrid && h.collider.name.EndsWith(" grid") && Mathf.Abs(L(h.point).z - (screen - F(RC.DrumGridThick) / 2)) < .05f,
                      "E6 a ray into drum " + k + "'s opening hits " + (hitGrid ? h.collider.name + " at " + Fmt(L(h.point)) : "nothing") + ", not its grid wall");
                bool hitShell = Ray(V(x + 2.1, ground + .6, screen - 5), Vector3.forward, 8f, out h);
                Check(hitShell && L(h.point).z < screen - .4f, "E6 a ray just inside drum " + k + "'s shell hits " + (hitShell ? h.collider.name + " at " + Fmt(L(h.point)) : "nothing"));
            }
            bool hitScreen = Ray(V(12, ground + 1, screen - 4), Vector3.forward, 8f, out var s);
            Check(hitScreen && Mathf.Abs(L(s.point).z - (screen - F(RC.ScreenThick) / 2)) < .05f, "E6 beside the drums a ray hits " + (hitScreen ? s.collider.name : "nothing") + ", not the screen");
            // The wax runs down the chute.
            var flow = content.GetComponentInChildren<ChapelWaxFlow>(true);
            float zm = F((RC.ChuteZ0 + RC.ChuteZ1) / 2);
            Vector3 v = flow != null ? frame.InverseTransformDirection(flow.PointVelocity(W(V(0, RC.ChuteY(zm) + .01, zm)))) : Vector3.zero;
            Check(Mathf.Abs(v.magnitude - F(RC.WaxFlow)) < .05f && v.z > 0f && v.y < 0f, "E6 the wax on the chute's middle runs at " + Fmt(v));
            Vector3 side = flow != null ? flow.PointVelocity(W(V(0, RC.ChuteY(zm) - 2, zm))) : Vector3.one;
            Check(side == Vector3.zero, "E6 under the chute's top the wax does not run");
            // The organ's face, the leaf on the south page, the open gutter.
            bool hitOrgan = Ray(V(0, RC.NaveY + 1, RC.OrganZ - 5), Vector3.forward, 8f, out var o);
            Check(hitOrgan && Mathf.Abs(L(o.point).z - F(RC.OrganZ)) < .05f, "E6 the organ's face: " + (hitOrgan ? o.collider.name + " at " + Fmt(L(o.point)) : "nothing"));
            for (int k = 0; k < RC.LeafCount; k++)
            {
                bool hitLeaf = Ray(V(RC.LeafMid(k), RC.SouthPageY + 3, RC.GutterZ0 - 3), Vector3.down, 5f, out var l);
                Check(hitLeaf && l.collider.name == N.Leaf(k) + " page" && Mathf.Abs(L(l.point).y - F(RC.SouthPageY + RC.LeafThick)) < .03f,
                      "E6 leaf " + k + " on the south page: " + (hitLeaf ? l.collider.name + " at " + Fmt(L(l.point)) : "nothing"));
            }
            bool gutterFloor = Ray(V(0, RC.SouthPageY + 3, (RC.GutterZ0 + RC.GutterZ1) / 2), Vector3.down, F(RC.SouthPageY - RC.DeepY) + 4f, out var g);
            Check(gutterFloor && L(g.point).y < F(RC.DeepY) + .1f, "E6 the gutter is open to the choir's floor: " + (gutterFloor ? g.collider.name + " at " + Fmt(L(g.point)) : "nothing"));
            // Each bridge: its glass across it, its ledges round the glass, its floor under the rope.
            for (int k = 0; k < RC.BridgeCount; k++)
            {
                RC.BridgePoint(k, RC.GlassAlong - 3, 0, out double x, out double y, out double z);
                RC.BridgePoint(k, RC.GlassAlong - 2.9, 0, out double x2, out double y2, out double z2);
                var dir = (V(x2, y2, z2) - V(x, y, z)).normalized;
                bool hitGlass = Ray(V(x, y + 1, z), dir, 6f, out var gl);
                Check(hitGlass && gl.collider.name == N.Glass(k) && Mathf.Abs(gl.distance - 3f) < .3f, "E6 bridge " + k + "'s glass: " + (hitGlass ? gl.collider.name + " at " + D(gl.distance) + " m" : "nothing"));
                foreach (int sd in new[] { -1, 1 })
                {
                    RC.BridgePoint(k, RC.GlassAlong, sd * (RC.BridgeHalf + RC.RailThick + RC.LedgeWide / 2), out x, out y, out z);
                    bool ledge = Ray(V(x, y + 2, z), Vector3.down, 3f, out var le);
                    Check(ledge && le.collider.name.Contains(" ledge ") && Mathf.Abs(L(le.point).y - F(y)) < .15f, "E6 bridge " + k + "'s ledge " + sd + ": " + (ledge ? le.collider.name + " at " + Fmt(L(le.point)) : "nothing"));
                    RC.BridgePoint(k, RC.GlassAlong, sd * (RC.BridgeHalf + RC.RailThick + RC.LedgeWide + .4), out x, out y, out z);
                    bool beyond = Ray(V(x, y + 2, z), Vector3.down, 8f, out var be);
                    Check(!beyond, "E6 bridge " + k + ": beyond its ledge " + sd + " there is " + (beyond ? be.collider.name : "nothing"));
                }
                // Each of its ropes: nothing to run into at walking height along the bridge, its own grip at a jump's height across.
                for (int i = 0; i < RC.BellCount; i++)
                {
                    if (RC.BellBridge[i] != k) continue;
                    RC.BridgePoint(k, RC.RopeAlong, RC.BellD[i], out x, out y, out z);
                    RC.BridgePoint(k, RC.RopeAlong, RC.BellD[i] + .1, out double ax, out _, out double az);
                    var across = new Vector3(F(ax - x), 0f, F(az - z)).normalized;
                    var on = new Vector3(across.z, 0f, -across.x);
                    if (Vector3.Dot(on, dir) < 0) on = -on;
                    bool rope = Ray(V(x, y + .3, z) - on * 2f, on, 4f, out var ro);
                    Check(!rope || !ro.collider.name.EndsWith(" grip"), "E6 bell " + i + "'s grip hangs at walking height (a pawn would run into it)");
                    bool jump = Ray(V(x, y + RC.RopeFoot + .3, z) - across * .9f, across, 1.8f, out var ju);
                    Check(jump && ju.collider.name == N.Bell(i) + " grip", "E6 a jump's height at bell " + i + "'s rope finds " + (jump ? ju.collider.name : "nothing") + ", not its grip");
                }
            }
            // The screen (v2): its two faces where the Rules put them, climbed; the rood loft shut west and north.
            for (int st = 0; st < RC.PipeStages; st++)
            {
                bool face = Ray(V(0, (RC.StageFoot(st) + RC.StageTop(st)) / 2, RC.StageFace(st) - 2), Vector3.forward, 3f, out var fa);
                Check(face && fa.collider.name == N.Screen(st) && Mathf.Abs(L(fa.point).z - F(RC.StageFace(st))) < .05f,
                      "E6 stage " + st + "'s face: " + (face ? fa.collider.name + " at " + Fmt(L(fa.point)) : "nothing"));
            }
            bool west = Ray(V(-RC.PipeHalf + 1, RC.RoodY + 1, (RC.PipeWallZ2 + RC.RoodZ1) / 2), Vector3.left, 8f, out var we);
            Check(west && we.collider.name == "RC west tower", "E6 west of the rood loft: " + (west ? we.collider.name : "nothing") + ", not the west tower");
            bool north = Ray(V(0, RC.RoodY + 1, RC.PipeWallZ2 + 1), Vector3.forward, 8f, out var no);
            Check(north && no.collider.name == "RC organ case", "E6 north of the rood loft: " + (north ? no.collider.name : "nothing") + ", not the organ's case");
            bool east = Ray(V(RC.PipeHalf - 1, RC.RoodY + 1, (RC.PipeWallZ2 + RC.RoodZ1) / 2), Vector3.right, F(RC.TribuneIn - RC.PipeHalf + 1), out var ea);
            Check(!east, "E6 east of the rood loft the way is open, not " + (east ? ea.collider.name : ""));
            if (failures.Count == before)
                Pass("E6 rays: the drums' openings lead to their grid walls and their shells close the rest, the screen beside them; the wax runs " + D(F(RC.WaxFlow)) +
                     " m/s down the chute's top; the organ's face; both leaves on the south page over the open gutter; each bridge's glass, its two ledges with nothing beyond, each rope's grip at a jump's height; the screen's two faces, the rood loft shut west and north and open east");
        }

        // ------------------------------------------------------------------ Play

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Chapel (Play)", false, 214)]
        public static void RunPlayMenu() => RunPlayBatch();

        public static void RunPlayBatch()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Header("Play", "the chapel alone in Play Mode at " + Fmt(PlayEntry) + ", seed " + PlaySeed + ": P1 every body kinematic, P2-P5 each device set off by hand " +
                   "and watched through its phases, P6 bridge 1's second rope alone breaks its shared glass, P9 no error logged, and pictures.\nNot a play test with people and not online.");
            AssetDatabase.ImportAsset(SectionPrefab, ImportAssetOptions.ForceUpdate);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(CodeKey, 0);
            requestedAt = idleAt = EditorApplication.timeSinceStartup;
            EditorApplication.update -= BeginPlayWhenIdle;
            EditorApplication.update += BeginPlayWhenIdle;
        }

        static double requestedAt, idleAt;

        static void BeginPlayWhenIdle()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now - requestedAt > 120f)
            {
                EditorApplication.update -= BeginPlayWhenIdle;
                SessionState.SetBool(ActiveKey, false);
                Log("FAIL: Editor startup did not settle before Play Mode");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { idleAt = now; return; }
            if (now - idleAt < 2f) return;
            EditorApplication.update -= BeginPlayWhenIdle;
            Log("Beginning Play Mode after Editor startup settled");
            EditorApplication.isPlaying = true;
        }

        static bool NoCapture => Array.IndexOf(Environment.GetCommandLineArgs(), "-chapelNoCapture") >= 0;

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                failures.Clear(); errors.Clear(); pictures.Clear();
                stage = 0; stopping = false; section = null; frame = null; content = null;
                beganAt = EditorApplication.timeSinceStartup;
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
                captureCamera.nearClipPlane = .1f; captureCamera.farClipPlane = 800f;
                captureCamera.enabled = true;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) CompleteExit();
        }

        static ChapelDrum[] drums;
        static ChapelPedal[] pedals;
        static ChapelLeaf[] leaves;
        static ChapelBell[] bells;

        static void Next(int to)
        {
            stage = to;
            stageAt = Time.time;
        }

        static float Waited => Time.time - stageAt;

        static void Tick()
        {
            if (!EditorApplication.isPlaying || stopping) return;
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;
            try
            {
                if (EditorApplication.timeSinceStartup - beganAt > RuntimeLimit)
                    throw new InvalidOperationException("the chapel check exceeded " + RuntimeLimit + " seconds");
                if (pictures.Count > 0) { pictures.Dequeue()(); return; }
                switch (stage)
                {
                    case 0:
                        Place();
                        Next(1);
                        return;
                    case 1:
                        if (Waited < Settle) return;
                        Physics.SyncTransforms();
                        Kinematic();
                        Overview();
                        Next(2);
                        return;
                    case 2:
                        // Set off every device at once.
                        foreach (var d in drums) d.SetOff();
                        foreach (var p in pedals) p.Fill();
                        foreach (var l in leaves) l.SetOff();
                        foreach (var b in bells) b.SetOff();
                        Next(3);
                        return;
                    case 3:
                        // Mid-way: a drum turning, a leaf lying as a bridge, the glass broken, a pedal blowing.
                        if (Waited < F(RC.LeafWarnSeconds + RC.LeafFlipSeconds) + .4f) return;
                        Midway();
                        Next(4);
                        return;
                    case 4:
                        if (Waited < 7f) return;
                        AllBack();
                        Next(5);
                        return;
                    case 5:
                        // Bridge 1's second rope alone: the one glass both its bells hold.
                        bells.First(b => b.BellIndex == 1).SetOff();
                        Next(6);
                        return;
                    case 6:
                        if (Waited < F(RC.BreakSince) + .5f) return;
                        SharedGlass(true);
                        Next(7);
                        return;
                    case 7:
                        if (Waited < F(RC.SwingOutSeconds + RC.SwingBackSeconds + RC.BellRestSeconds) + .3f) return;
                        SharedGlass(false);
                        Next(8);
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
            new GameObject("Physics profile (chapel check)").AddComponent<PhysicsProfile>();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SectionPrefab);
            if (prefab == null) throw new InvalidOperationException("no section prefab at " + SectionPrefab);
            ObstacleClock.Use(() => T0 + Time.timeSinceLevelLoad);
            var holder = new GameObject("Royal chapel check");
            holder.SetActive(false);
            var go = Object.Instantiate(prefab, holder.transform);
            go.name = prefab.name;
            section = go.GetComponent<PawnRushSection>();
            section.PlaceEntryOn(new Pose(PlayEntry, Quaternion.identity));
            section.Configure(LateSlot, PlaySeed, 6, T0 - StartLead);
            holder.SetActive(true);
            frame = section.transform;
            content = frame.Find(RoyalChapelSection.ContentName);
            if (content == null) throw new InvalidOperationException("the chapel did not build its " + RoyalChapelSection.ContentName);
            foreach (var renderer in content.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.name == "RC roof") renderer.enabled = false;
                else if (renderer.name.StartsWith("RC wall", StringComparison.Ordinal) || renderer.name.Contains("lintel") || renderer.name.StartsWith("RC organ screen", StringComparison.Ordinal))
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            drums = content.GetComponentsInChildren<ChapelDrum>();
            pedals = content.GetComponentsInChildren<ChapelPedal>();
            leaves = content.GetComponentsInChildren<ChapelLeaf>();
            bells = content.GetComponentsInChildren<ChapelBell>();
            Log("Placed at " + Fmt(PlayEntry) + ", slot " + (LateSlot + 1) + ", seed " + PlaySeed);
        }

        // P1: every body kinematic, the round's seed through.
        static void Kinematic()
        {
            int bodies = 0, loose = 0;
            foreach (var body in content.GetComponentsInChildren<Rigidbody>(true))
            {
                bodies++;
                if (!body.isKinematic) loose++;
            }
            Check(loose == 0, "P1 " + loose + " of " + bodies + " bodies are not kinematic");
            var round = content.GetComponent<ChapelRound>();
            Check(round != null && round.Seed == PlaySeed, "P1 the chapel's seed is " + (round != null ? round.Seed : -1) + ", the round's " + PlaySeed);
            Check(drums.Length == RC.DrumCount && pedals.Length == RC.PedalCount && leaves.Length == RC.LeafCount && bells.Length == RC.BellCount, "P1 the devices woke");
            Check(bells.Where(b => b.Bridge == 0).All(b => b.IsTrue) && bells.Where(b => b.Bridge == 1).Count(b => b.IsTrue) == 1, "P1 both of bridge 1's bells true, one of bridge 2's");
            Check(drums.All(d => d.Phase == RC.DrumIdle) && pedals.All(p => p.Phase == RC.PedalIdle) && leaves.All(l => l.Phase == RC.LeafIdle && l.Solid) && bells.All(b => b.Phase == RC.BellIdle && !b.GlassOpen),
                  "P1 every device at rest at the start");
            if (failures.Count == 0) Pass("P1 all " + bodies + " bodies kinematic; the seed " + PlaySeed + " through; every device at rest, the glass whole");
        }

        // P2-P5 mid-way: about 1.45 s after they were set off.
        static void Midway()
        {
            int before = failures.Count;
            foreach (var d in drums) Check(d.Phase == RC.DrumTurning, "P2 drum " + d.name + " should be turning, it is in phase " + d.Phase);
            foreach (var p in pedals) Check(p.Phase == RC.PedalUpdraft, "P3 pedal " + p.Index + " should be blowing, it is in phase " + p.Phase);
            foreach (var l in leaves)
            {
                Check(l.Phase == RC.LeafHold && l.Solid, "P4 leaf " + l.Index + " should lie as a bridge, it is in phase " + l.Phase);
                var body = l.GetComponentInChildren<Rigidbody>();
                float angle = Quaternion.Angle(l.transform.rotation, body.rotation);
                Check(Mathf.Abs(angle - F(RC.LeafRest)) < 1f, "P4 leaf " + l.Index + " is turned " + D(angle) + " degrees, the Rules " + D(F(RC.LeafRest)));
            }
            foreach (var b in bells)
            {
                if (!b.IsTrue)
                {
                    Check(!b.GlassOpen && b.Tried, "P5 cracked bell " + b.BellIndex + " opened its glass, or was not swung");
                    continue;
                }
                Check(b.GlassOpen, "P5 bell " + b.BellIndex + "'s glass should be broken " + D(b.Since) + " s into its swing");
                var glass = content.Find(N.Bridge(b.Bridge) + "/" + N.Glass(b.Bridge));
                Check(glass != null && !glass.GetComponent<Collider>().enabled, "P5 bell " + b.BellIndex + "'s glass still stops pawns while broken");
            }
            if (failures.Count == before) Pass("P2-P5 mid-way (" + D(Waited) + " s after): the drums turning, the pedals blowing, the leaves lying as bridges at " + D(F(RC.LeafRest)) + " degrees, the glass broken and open");
            Picture("mid_drums", V(0, 4, RC.ScreenZ - 9), V(0, 1, RC.ScreenZ), 60f);
            Picture("mid_organ", V(0, RC.NaveY + 4, RC.ForecourtZ0 - 2), V(0, RC.DeckY, RC.OrganZ), 65f);
            Picture("mid_book", V(-9, 8, RC.LeafZ0 - 6), V(0, 1.5, RC.GutterZ1), 60f);
            RC.BridgePoint(0, RC.RopeAlong - 8, 0, out double x, out double y, out double z);
            RC.BridgePoint(0, RC.GlassAlong + 2, 0, out double x2, out double y2, out double z2);
            Picture("mid_bell0", V(x, y + 3.5, z), V(x2, y2 + 1.5, z2), 60f);
        }

        // P6: bridge 1's second bell rung alone breaks the glass its first bell also holds, and the first, still at rest,
        // does not shut it again (12-22, "다리 1 먼저 손봐": two true ropes over one glass); then the glass is whole.
        static void SharedGlass(bool open)
        {
            int before = failures.Count;
            var first = bells.First(b => b.BellIndex == 0);
            var second = bells.First(b => b.BellIndex == 1);
            var glass = content.Find(N.Bridge(0) + "/" + N.Glass(0));
            Check(glass != null, "P6 bridge 1's glass is missing");
            if (glass == null) return;
            bool stops = glass.GetComponent<Collider>().enabled;
            if (open)
            {
                Check(first.Phase == RC.BellIdle && second.Phase != RC.BellIdle, "P6 the first bell is in phase " + first.Phase + ", the second in " + second.Phase);
                Check(!stops && first.BridgeGlassOpen && second.BridgeGlassOpen, "P6 the second rope's ring left bridge 1's glass " + (stops ? "whole" : "broken") + " (the first bell sees it " + (first.BridgeGlassOpen ? "broken" : "whole") + ")");
                if (failures.Count == before) Pass("P6 bridge 1's second rope alone broke the glass both its bells hold, " + D(Waited) + " s after; the first bell, at rest, left it broken");
            }
            else
            {
                Check(second.Phase == RC.BellIdle && second.Rings == 2 && first.Rings == 1, "P6 the second bell: phase " + second.Phase + ", rings " + second.Rings + "; the first rings " + first.Rings);
                Check(stops && !first.BridgeGlassOpen, "P6 bridge 1's glass is still broken " + D(Waited) + " s after the second rope's ring");
                if (failures.Count == before) Pass("P6 bridge 1's glass whole again " + D(Waited) + " s after, the second bell at rest");
            }
        }

        // About 8.45 s after: every device back at rest, and how it got there.
        static void AllBack()
        {
            int before = failures.Count;
            foreach (var d in drums)
            {
                Check(d.Phase == RC.DrumIdle && d.Facing == 1 && d.Turns == 1, "P2 drum " + d.name + ": phase " + d.Phase + ", facing " + d.Facing + ", turns " + d.Turns);
                var rotor = d.GetComponentInChildren<Rigidbody>();
                float turned = Quaternion.Angle(d.transform.rotation, rotor.rotation);
                Check(Mathf.Abs(turned - 180f) < 1f, "P2 drum " + d.name + " rests turned " + D(turned) + " degrees");
            }
            foreach (var p in pedals) Check(p.Phase == RC.PedalIdle && p.Charge == 0 && p.Blown == 1, "P3 pedal " + p.Index + ": phase " + p.Phase + ", charge " + p.Charge + ", blown " + p.Blown);
            foreach (var l in leaves)
            {
                Check(l.Phase == RC.LeafIdle && l.Solid && l.Flips == 1, "P4 leaf " + l.Index + ": phase " + l.Phase + ", flips " + l.Flips);
                var body = l.GetComponentInChildren<Rigidbody>();
                Check(Quaternion.Angle(l.transform.rotation, body.rotation) < 1f, "P4 leaf " + l.Index + " is back on the south page");
            }
            foreach (var b in bells)
                Check(b.Phase == RC.BellIdle && !b.GlassOpen && b.Rings == 1 && b.Tried && b.Cue == (b.Bridge == 0 ? RC.Cue.Go : b.IsTrue ? RC.Cue.Go : RC.Cue.Stop),
                      "P5 bell " + b.BellIndex + ": phase " + b.Phase + ", glass open " + b.GlassOpen + ", rings " + b.Rings + ", lamp " + b.Cue);
            if (failures.Count == before)
                Pass("P2-P5 " + D(Waited + F(RC.LeafWarnSeconds + RC.LeafFlipSeconds) + .4f) + " s after they were set off: every drum turned once and rests turned half round, every pedal blew once and is empty, every leaf flipped once and lies on the south page, every bell rang once and its glass is whole");
        }

        // The pictures at rest: the chapel from above in three stretches and from its ways.
        static void Overview()
        {
            Top("top_loft_nave", F(RC.OrganZ) * .5f, 40f);
            Top("top_book_belfry", F(RC.OrganZ + RC.ExitZ) * .5f - 30f, 42f);
            Top("top_altar", F(RC.ExitZ) - 30f, 32f);
            Picture("view_loft", V(0, 3, -1), V(0, 1, RC.ScreenZ), 70f);
            Picture("view_chute", V(0, 4, RC.ChuteZ0 - 1), V(0, RC.NaveY, RC.ChuteZ1), 70f);
            Picture("view_nave", V(0, RC.NaveY + 3, RC.ChuteZ1 + 1), V(0, RC.NaveY + 3, RC.OrganZ), 70f);
            Picture("view_deck", V(0, RC.DeckY + 3, RC.OrganZ + 2), V(0, RC.DeckY, RC.GutterZ1 + 4), 70f);
            RC.BridgePoint(0, -2, 0, out double x, out double y, out double z);
            RC.BridgePoint(0, 20, 0, out double x2, out double y2, out double z2);
            Picture("view_bridge0", V(x, y + 3, z), V(x2, y2 + 1.5, z2), 70f);
            RC.BridgePoint(1, -2, 0, out x, out y, out z);
            RC.BridgePoint(1, 20, 0, out x2, out y2, out z2);
            Picture("view_bridge1", V(x, y + 3, z), V(x2, y2 + 1.5, z2), 70f);
            Picture("view_altar", V(0, RC.BridgeY1[1] + 3, RC.BridgeZ1[1] - 3), V(0, RC.ExitY + 2, RC.ExitZ), 70f);
            Picture("view_pipes", V(0, RC.NorthPageY + 2.5, RC.PipeWallZ - 9), V(0, RC.PipeLedgeY + 1, RC.PipeWallZ), 75f);
            Picture("view_fold", V(15, RC.TribuneY + 2.5, RC.PipeWallZ + 2), V(0, RC.NorthPageY, 100), 75f);
            Picture("view_west_tribune", V(-15, RC.TribuneY + 2.5, 104), V(-6, RC.TribuneY + 1, 135), 75f);
            Picture("long_south", V(0, 27, 1.5), V(0, -6, 95), 72f);
            Picture("long_north", V(10, 28, RC.ExitZ - 2), V(-2, 0, 110), 72f);
        }

        // ------------------------------------------------------------------ pictures

        static void Picture(string name, Vector3 eye, Vector3 target, float fieldOfView)
        {
            if (NoCapture) return;
            pictures.Enqueue(() => CaptureView(name, eye, target, Vector3.up, fieldOfView, false, 1536, 1024));
        }

        static void Top(string name, float z, float half)
        {
            if (NoCapture) return;
            var middle = new Vector3(0f, 0f, z);
            pictures.Enqueue(() => CaptureView(name, middle + Vector3.up * 150f, middle, Vector3.forward, half, true, 1024, 1536));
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
                Log("Captured " + path);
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

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R983 (the 12-01 build test, Docs/Network/BUILD_TEST_2026-12-01.md §7-2 · §7-3 · §12: the round with the grand
    // banquet hall drew at half the frame rate everywhere on both PCs, and stopped for 0.11 s every 10.0 s - the
    // tablecloth trick's cycle - until the hall's relief). Lives in Tools/BanquetCostProbe, outside Assets:
    // Tools/BanquetCostProbe/Run-BanquetCostProbe.ps1 puts it into a COPY of the project (its own editor assembly) and runs it
    // in batch mode, so the open Editor is left alone:
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.BanquetCostProbe.RunPlayBatch
    // In Play, the course prefab test builds the grand banquet hall with its runtime dressing and shows. Then:
    //  1. Frames: the scripts' time a frame (the profiler's Update and LateUpdate markers) over 11 s (a whole tablecloth
    //     trick): 'as before' (BanquetShowKit.SeeEverything: every show runs and every sheet moves, as the game did before
    //     R983 wherever the camera was) and 'as a player' now (the camera drawn every frame, as a screen does), in the hall
    //     and 700 m away; the shows off; and the table and the fountain left out, each kind's share.
    //  2. The tablecloth: BanquetTableShow.Move timed for each sheet (its vertices, its LOD) at three moments of the trick -
    //     the laying's first frame (when the cloth comes back: before R983 it moved every sheet then, seen or not), the pull
    //     and the drum roll.
    //  3. Which sheets BanquetTableShow.Drawing names for a frame against what a render of the camera draws, near to far.
    // The times are the Editor's on this PC - for comparing, not a player's frame rate. Report:
    // <copy>/Logs/BanquetCostProbe/report.txt.
    [InitializeOnLoad]
    public static class BanquetCostProbe
    {
        const string K = "BanquetCostProbe.";

        // The hall's shows (what is only seen or heard) and its movers (what the course is made of), by kind.
        static readonly string[] ShowKinds =
        {
            "BanquetDaisShow", "BanquetFountainShow", "BanquetGreatChandelierShow", "BanquetGuestShow", "BanquetHallShow",
            "BanquetHearthFires", "BanquetLiftShow", "BanquetStageShow", "BanquetTableShow", "BanquetWaiterShow", "BanquetWaltzShow",
            "BanquetWandShow", "BanquetWayArrows", "CandleFlameFacing", "ChandelierLook", "ChandelierRideLights", "ChocolateRipples",
            "GrandBanquetHallSound", "PlateStackRattle", "ClockLamp",
        };

        static string Out => Path.Combine(Directory.GetCurrentDirectory(), "Logs", "BanquetCostProbe");

        static BanquetCostProbe()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(K + "Exit", false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += CompleteExit;
        }

        public static void RunPlayBatch()
        {
            Directory.CreateDirectory(Out);
            File.WriteAllText(Path.Combine(Out, "report.txt"), "Banquet cost probe (R983) " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n");
            Log("device: " + SystemInfo.processorType + " (" + SystemInfo.processorCount + " threads) | " + SystemInfo.graphicsDeviceName);
            SessionState.SetInt(K + "Failures", 0);
            EditorSceneManager.OpenScene(CoursePrefabMenu.TestScene, OpenSceneMode.Single);
            EditorSceneManager.playModeStartScene = null;
            SessionState.SetBool(K + "Active", true);
            SessionState.SetBool(K + "Exit", false);
            requested = idleAt = EditorApplication.timeSinceStartup;
            EditorApplication.update -= BeginWhenIdle;
            EditorApplication.update += BeginWhenIdle;
        }

        static double requested, idleAt;

        static void BeginWhenIdle()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now - requested > 300) { EditorApplication.update -= BeginWhenIdle; Fail("the Editor did not settle"); Finish(); return; }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { idleAt = now; return; }
            if (now - idleAt < 2) return;
            EditorApplication.update -= BeginWhenIdle;
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (!SessionState.GetBool(K + "Active", false)) return;
            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                stack.Clear();
                stack.Push(Job());
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode) Finish();
        }

        // ---- coroutine runner on EditorApplication.update ----

        static readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();

        static void Tick()
        {
            try
            {
                while (stack.Count > 0)
                {
                    var top = stack.Peek();
                    if (!top.MoveNext()) { stack.Pop(); continue; }
                    if (top.Current is IEnumerator inner) { stack.Push(inner); continue; }
                    return;
                }
                EndJob();
            }
            catch (Exception e) { Fail("exception: " + e); EndJob(); }
        }

        static IEnumerator Wait(double seconds)
        {
            double end = EditorApplication.timeSinceStartup + seconds;
            while (EditorApplication.timeSinceStartup < end) yield return null;
        }

        static void EndJob()
        {
            EditorApplication.update -= Tick;
            EditorApplication.isPlaying = false;
        }

        static void Finish()
        {
            if (!SessionState.GetBool(K + "Active", false)) return;
            int failures = SessionState.GetInt(K + "Failures", 0);
            Log(failures == 0 ? "RESULT PASS (probe ran; see the numbers)" : "RESULT FAIL (" + failures + ")");
            SessionState.SetBool(K + "Active", false);
            SessionState.SetBool(K + "Exit", true);
            if (!EditorApplication.isPlaying) CompleteExit();
        }

        static void CompleteExit()
        {
            if (!SessionState.GetBool(K + "Exit", false)) return;
            SessionState.SetBool(K + "Exit", false);
            if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(K + "Failures", 0) == 0 ? 0 : 1);
        }

        // ---- the job ----

        static IEnumerator Job()
        {
            yield return Wait(3);
            var test = Object.FindFirstObjectByType<CoursePrefabTest>();
            if (test == null) { Fail("no CoursePrefabTest"); yield break; }
            var list = typeof(CoursePrefabTest).GetField("entries", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(test) as IList;
            int found = -1;
            for (int i = 0; list != null && i < list.Count; i++)
            {
                var prefab = list[i].GetType().GetField("prefab").GetValue(list[i]) as GameObject;
                if (prefab != null && prefab.name.Contains("GrandBanquetHall")) { found = i; break; }
            }
            if (found < 0) { Fail("the grand banquet hall is not in the course test"); yield break; }
            test.Select(found);
            // The hall's dressing (models, shows, LODs, sounds) goes on over the first seconds.
            yield return Wait(12);
            var section = test.Current;
            if (section == null) { Fail("no section"); yield break; }
            Log("section: " + section.name);
            var cam = Camera.main;
            if (cam == null) { Fail("no main camera"); yield break; }
            // The follow camera and anything else on it would put it back.
            foreach (var b in cam.GetComponents<Behaviour>())
                if (b.enabled && !(b is Camera) && b.GetType().Namespace != null && b.GetType().Namespace.StartsWith("ChessFight")) b.enabled = false;

            // Everything of the hall that runs, by kind.
            var all = section.GetComponentsInChildren<MonoBehaviour>(true).Where(b => b != null && b.enabled).ToList();
            var byKind = all.GroupBy(b => b.GetType().Name).OrderByDescending(g => g.Count()).ToList();
            Log("components that run in the section, by kind (count):");
            Log("  " + string.Join(", ", byKind.Select(g => g.Key + " " + g.Count())));
            var shows = all.Where(b => ShowKinds.Contains(b.GetType().Name)).ToList();
            Log("shows: " + shows.Count + " components of " + shows.Select(b => b.GetType().Name).Distinct().Count() + " kinds");

            var frame = section.transform;
            var inside = new Pose(frame.TransformPoint(new Vector3(8f, 7f, 6f)), frame.rotation * Quaternion.LookRotation(new Vector3(.25f, -.2f, 1f)));
            var far = new Pose(frame.TransformPoint(new Vector3(0f, 40f, -700f)), frame.rotation * Quaternion.LookRotation(Vector3.back));

            Log("");
            Log("1. frames, " + F(Span) + " s each (a whole tablecloth trick and more); ms: scripts' Update + LateUpdate mean / 95% / max");
            Log("   'as before' = BanquetShowKit.SeeEverything (every show runs, every sheet moves: the hall's checks, and the game");
            Log("   before R983 wherever the camera was); 'as a player' = what a player's PC does now (the camera drawn every frame,");
            Log("   so the drawn sheets are the ones a player's screen draws)");
            BanquetShowKit.SeeEverythingSet = true;
            yield return Frames("as before, in the hall", cam, inside, null, false);
            BanquetShowKit.SeeEverythingSet = false;
            yield return Frames("as a player, in the hall", cam, inside, null, true);
            yield return Frames("as a player, 700 m away", cam, far, null, true);
            yield return Frames("700 m away, shows off", cam, far, shows, true);
            BanquetShowKit.SeeEverythingSet = true;
            yield return Frames("as before, in the hall, without BanquetTableShow", cam, inside, shows.Where(b => b is BanquetTableShow).ToList(), false);
            yield return Frames("as before, in the hall, without BanquetTableShow and BanquetFountainShow", cam, inside,
                                shows.Where(b => b is BanquetTableShow || b is BanquetFountainShow).ToList(), false);
            BanquetShowKit.SeeEverythingSet = null;

            Log("");
            Log("2. the tablecloth (BanquetTableShow.Move a sheet, ms, median of 5)");
            Sheets(section);

            Log("");
            Log("3. which sheets a frame will draw (BanquetTableShow.Drawing, R983) against what Unity draws (a render each)");
            yield return Lods(section, cam);
        }

        // From near to far over the table: the sheets Drawing names (in view, at the LOD seen from there) and the ones a
        // render of the camera then really draws (Renderer.isVisible). Drawn but not named would be a frame late; named but
        // not drawn is only work (a level's edge counts for both levels).
        static IEnumerator Lods(PawnRushSection section, Camera cam)
        {
            var show = section.GetComponentInChildren<BanquetTableShow>(true);
            const BindingFlags I = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            var type = typeof(BanquetTableShow);
            var drawing = type.GetMethod("Drawing", I);
            var planesField = type.GetField("planes", I);
            var sheets = type.GetField("sheets", I)?.GetValue(show) as IList;
            if (show == null || drawing == null || planesField == null || sheets == null) { Log("  (no BanquetTableShow.Drawing: the code before R983)"); yield break; }
            var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { name = "Banquet cost probe" };
            var was = cam.targetTexture;
            float fov = cam.fieldOfView;
            cam.fieldOfView = 60f;   // the game's camera (OrbitCamera)
            Type sheetType = null;
            var frame = section.transform;
            var table = frame.TransformPoint(new Vector3(GrandBanquetHallBuilder.RunnerX, GrandBanquetHallBuilder.TableY + .3f,
                                                         (GrandBanquetHallBuilder.TableZ0 + GrandBanquetHallBuilder.ClothZ1) * .5f));
            int late = 0;
            foreach (float d in new[] { 3f, 8f, 16f, 30f, 55f, 90f, 140f })
            {
                var eye = table + frame.rotation * new Vector3(-.35f * d, .3f * d + 1.5f, -.88f * d);
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(table - eye));
                yield return null;   // a new frame: what was drawn before is forgotten
                cam.targetTexture = target;
                var planes = (Plane[])planesField.GetValue(show);
                GeometryUtility.CalculateFrustumPlanes(cam, planes);
                var named = new List<bool>();
                foreach (var s in sheets) named.Add((bool)drawing.Invoke(show, new object[] { s, cam }));
                cam.Render();
                cam.targetTexture = was;
                int both = 0, onlyNamed = 0, onlyDrawn = 0;
                var drawnNames = new List<string>();
                for (int i = 0; i < sheets.Count; i++)
                {
                    sheetType = sheetType ?? sheets[i].GetType();
                    var renderer = sheetType.GetField("renderer").GetValue(sheets[i]) as Renderer;
                    bool drawn = renderer != null && renderer.isVisible;
                    if (drawn) drawnNames.Add(renderer.name);
                    if (drawn && named[i]) both++;
                    else if (named[i]) onlyNamed++;
                    else if (drawn) onlyDrawn++;
                }
                late += onlyDrawn;
                Log($"  {d:0} m: drawn and named {both} · named only {onlyNamed} · drawn only {onlyDrawn} | drawn: {string.Join(", ", drawnNames)}");
            }
            cam.fieldOfView = fov;
            Object.Destroy(target);
            if (late > 0) Fail("Drawing missed " + late + " sheets a render drew");
        }

        static readonly List<double> scripts = new List<double>(4096);
        const double Span = 11.0;

        // `Span` seconds of frames with the camera at `at`, `off` switched off; `draw`: the camera drawn into a picture every
        // frame (batch mode draws nothing by itself), so Renderer.isVisible is what a player's screen makes it.
        static IEnumerator Frames(string label, Camera cam, Pose at, List<MonoBehaviour> off, bool draw)
        {
            cam.transform.SetPositionAndRotation(at.position, at.rotation);
            var held = new List<MonoBehaviour>();
            if (off != null)
                foreach (var b in off)
                    if (b != null && b.enabled) { b.enabled = false; held.Add(b); }
            var target = draw ? new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { name = "Banquet cost probe frames" } : null;
            var was = cam.targetTexture;
            // Let what was switched settle (a show that comes back draws its first frame).
            for (int i = 0; i < 20; i++) { Draw(cam, target, was); yield return null; }
            var update = Recorder("Update.ScriptRunBehaviourUpdate", "BehaviourUpdate");
            var late = Recorder("PreLateUpdate.ScriptRunBehaviourLateUpdate", "LateBehaviourUpdate");
            bool markers = update.Valid || late.Valid;
            scripts.Clear();
            Draw(cam, target, was);
            yield return null;
            double end = EditorApplication.timeSinceStartup + Span;
            while (EditorApplication.timeSinceStartup < end)
            {
                Draw(cam, target, was);
                yield return null;
                scripts.Add((update.Valid ? update.LastValue : 0) / 1e6 + (late.Valid ? late.LastValue : 0) / 1e6);
            }
            if (update.Valid) update.Dispose();
            if (late.Valid) late.Dispose();
            if (target != null) Object.Destroy(target);
            foreach (var b in held) if (b != null) b.enabled = true;
            if (!markers) Log("  (no profiler markers: nothing measured)");
            Log($"  {label}: scripts {F(scripts.Average())} / {F(P(scripts, .95))} / {F(scripts.Max())} ms over {scripts.Count} frames");
        }

        static void Draw(Camera cam, RenderTexture target, RenderTexture was)
        {
            if (target == null) return;
            cam.targetTexture = target;
            cam.Render();
            cam.targetTexture = was;
        }

        // The first of these markers the profiler has, whatever its category (the player loop's markers are not all in
        // Scripts).
        static ProfilerRecorder Recorder(params string[] names)
        {
            var handles = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(handles);
            foreach (var n in names)
                foreach (var h in handles)
                {
                    if (ProfilerRecorderHandle.GetDescription(h).Name != n) continue;
                    var r = new ProfilerRecorder(h, 1, ProfilerRecorderOptions.Default);
                    r.Start();
                    if (r.Valid) return r;
                }
            return default;
        }

        // BanquetTableShow.Move, sheet by sheet, at three moments of the trick.
        static void Sheets(PawnRushSection section)
        {
            var show = section.GetComponentInChildren<BanquetTableShow>(true);
            if (show == null) { Fail("no BanquetTableShow"); return; }
            const BindingFlags I = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            var type = typeof(BanquetTableShow);
            var sheets = type.GetField("sheets", I)?.GetValue(show) as IList;
            var move = type.GetMethod("Move", I);
            var folds = type.GetMethod("Folds", I);
            var fullSpeed = type.GetField("FullSpeed", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (sheets == null || move == null || folds == null || fullSpeed == null) { Fail("BanquetTableShow's sheets / Move / Folds / FullSpeed not found"); return; }
            float full = Convert.ToSingle(fullSpeed.GetRawConstantValue());
            var run = show.Run;
            var moments = new (string name, float u)[]
            {
                ("laying's first frame", run.LayAt + .0005f),
                ("pull", run.PullAt + run.PullTime * .5f),
                ("drum roll", run.RollAt + (run.PullAt - run.RollAt) * .7f),
            };
            Type sheetType = null;
            foreach (var (name, u) in moments)
            {
                float slide = run.Slide(u), wave = Mathf.Clamp01(run.Speed(u) / full);
                folds.Invoke(show, new object[] { u });
                var byLod = new SortedDictionary<string, (int sheets, int vertices, double ms)>();
                double total = 0;
                var lines = new List<string>();
                foreach (var s in sheets)
                {
                    sheetType = sheetType ?? s.GetType();
                    var renderer = sheetType.GetField("renderer").GetValue(s) as Renderer;
                    var rest = sheetType.GetField("rest").GetValue(s) as Vector3[];
                    var times = new List<double>();
                    for (int k = 0; k < 5; k++)
                    {
                        var watch = System.Diagnostics.Stopwatch.StartNew();
                        move.Invoke(show, new object[] { s, slide, wave, u });
                        times.Add(watch.Elapsed.TotalMilliseconds);
                    }
                    times.Sort();
                    double ms = times[2];
                    total += ms;
                    string rname = renderer != null ? renderer.name : "?";
                    int at = rname.LastIndexOf("_LOD", StringComparison.Ordinal);
                    string lod = at >= 0 ? rname.Substring(at + 1) : "no LOD";
                    var e = byLod.TryGetValue(lod, out var v) ? v : (0, 0, 0.0);
                    byLod[lod] = (e.Item1 + 1, e.Item2 + (rest != null ? rest.Length : 0), e.Item3 + ms);
                    lines.Add($"    {rname}: {(rest != null ? rest.Length : 0):N0} vertices · {F(ms)} ms");
                }
                Log($"  {name} (u {F(u)} s, slide {F(slide)} m, wave {F(wave)}): every sheet {F(total)} ms");
                foreach (var kv in byLod) Log($"    {kv.Key}: {kv.Value.sheets} sheets · {kv.Value.vertices:N0} vertices · {F(kv.Value.ms)} ms");
                if (name.StartsWith("laying")) foreach (var l in lines) Log(l);
            }
        }

        static double P(List<double> values, double share)
        {
            if (values.Count == 0) return 0;
            var s = values.OrderBy(x => x).ToList();
            return s[Mathf.Min(s.Count - 1, (int)(s.Count * share))];
        }

        static string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);

        static void Log(string line)
        {
            Directory.CreateDirectory(Out);
            File.AppendAllText(Path.Combine(Out, "report.txt"), line + "\n");
            Debug.Log("[BanquetCostProbe] " + line);
        }

        static void Fail(string why)
        {
            SessionState.SetInt(K + "Failures", SessionState.GetInt(K + "Failures", 0) + 1);
            Log("FAIL " + why);
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using T = ChessFight.PawnRush.RoyalIcePondTimes;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1120 12-22: the royal ice pond's effects in Play on a copy of the project (Tools/Run-RoyalIcePondEffects.ps1), in the
    // course test's scene for the game's light: the saws' slot and ground ice, the floes sitting down under a landing pawn (the
    // real one) offline, on the online clock's size and as a client, the pavilion's snow and its plough. Numbers and pictures
    // in <copy>/Logs/RoyalIcePondEffects. The frames are a 60th of a second each whatever they take. Not people, not Steam.
    [InitializeOnLoad]
    public static partial class RoyalIcePondEffectsCheck
    {
        const string Active = "ChessFight.R1120.Effects", Bad = "ChessFight.R1120.EffectsBad", Exit = "ChessFight.R1120.EffectsExit";
        const string Section = "Assets/Prefabs/PawnRushSections/Early_1-6_RoyalIcePond.prefab", PawnPath = "Assets/Prefabs/RagdollPawn.prefab";
        const string LightScene = "Assets/Scenes/PawnRush_Courses.unity";
        static double Limit => Has("-ipOnline") ? 1200.0 : 420.0;
        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/RoyalIcePondEffects"));

        static readonly List<string> errors = new List<string>();
        static int failed, lastFrame;
        static double began;
        static IEnumerator script;
        static Transform frame;
        static Camera cam;
        static GameObject placed;

        static RoyalIcePondEffectsCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(Exit, false) && !EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.delayCall += Finish;
        }

        static bool Has(string arg) => Array.IndexOf(Environment.GetCommandLineArgs(), arg) >= 0;
        static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static void Log(string line)
        {
            File.AppendAllText(Path.Combine(Folder, "effects.txt"), line + "\n");
            Debug.Log("[IcePondEffects] " + line);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failed++;
        }

        public static void RunBatch()
        {
            Directory.CreateDirectory(Folder);
            foreach (var old in Directory.GetFiles(Folder)) File.Delete(old);
            File.WriteAllText(Path.Combine(Folder, "effects.txt"), "R1120 ice pond effects in Play, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "\n");
            int bad = 0;
            foreach (var path in Directory.GetFiles("Assets/Resources/RoyalIcePond/Fx", "*.shader"))
            {
                var s = AssetDatabase.LoadAssetAtPath<Shader>(path.Replace('\\', '/'));
                foreach (var m in ShaderUtil.GetShaderMessages(s))
                    if (m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) { bad++; Log("      " + s.name + ": " + m.message + " (" + Path.GetFileName(m.file) + ":" + m.line + ")"); }
            }
            foreach (var path in Directory.GetFiles("Assets/Resources/RoyalIcePond", "*.compute", SearchOption.AllDirectories))
            {
                var c = AssetDatabase.LoadAssetAtPath<ComputeShader>(path.Replace('\\', '/'));
                foreach (var m in ShaderUtil.GetComputeShaderMessages(c))
                    if (m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) { bad++; Log("      " + c.name + ": " + m.message + " (" + Path.GetFileName(m.file) + ":" + m.line + ")"); }
            }
            SessionState.SetInt(Bad, bad);
            EditorSceneManager.OpenScene(LightScene, OpenSceneMode.Single);
            foreach (var t in Object.FindObjectsByType<CoursePrefabTest>(FindObjectsInactive.Include, FindObjectsSortMode.None)) t.gameObject.SetActive(false);
            foreach (var t in Object.FindObjectsByType<PlaytestSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None)) t.gameObject.SetActive(false);
            SessionState.SetBool(Active, true);
            SessionState.SetBool(Exit, false);
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Active, false))
            {
                errors.Clear();
                failed = SessionState.GetInt(Bad, 0);
                began = EditorApplication.timeSinceStartup;
                script = Script();
                lastFrame = -1;
                Application.logMessageReceived += OnLog;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Exit, false)) Finish();
        }

        static void OnLog(string text, string stack, LogType type)
        {
            if (text != null && text.Contains(".urtshader") || stack != null && stack.Contains("UnityEditor.Search.")) return;
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception || type == LogType.Warning && text != null && (text.StartsWith("[Obstacle]") || text.StartsWith("[왕실 얼음 연못")))
                errors.Add(text + "\n" + stack);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying || Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            bool more = false;
            try
            {
                if (EditorApplication.timeSinceStartup - began > Limit) throw new InvalidOperationException("ran over " + Limit + " s");
                more = script.MoveNext();
            }
            catch (Exception e) { Check("run", false, e.ToString()); }
            if (more) return;
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            Check("no errors", errors.Count == 0, errors.Count == 0 ? "none" : errors.Count + ":\n" + string.Join("\n", errors.Take(8)));
            Log("took " + F(EditorApplication.timeSinceStartup - began) + " s in Play, " + F(Time.timeAsDouble) + " s of the game");
            Time.captureDeltaTime = 0f;
            RoyalIcePondLighting.Hold = -1f;
            RoyalIcePondLighting.Enabled = true;
            SessionState.SetInt(Bad, failed);
            SessionState.SetBool(Active, false);
            SessionState.SetBool(Exit, true);
            EditorApplication.isPlaying = false;
        }

        static void Finish()
        {
            SessionState.SetBool(Exit, false);
            int bad = SessionState.GetInt(Bad, 0);
            Log(bad == 0 ? "ALL PASS" : bad + " FAILED");
            if (Application.isBatchMode) EditorApplication.Exit(bad == 0 ? 0 : 1);
        }

        // ------------------------------------------------------------------ the run (a step a frame)

        static IEnumerator Wait(float seconds)
        {
            double until = Time.timeAsDouble + seconds;
            while (Time.timeAsDouble < until) yield return null;
        }

        // the obstacle clock put where a round of `cycle` stands at `at`
        static void Phase(double at, double cycle)
        {
            double now = ObstacleClock.Now;
            ObstacleClock.SceneOffset += T.Mod(at - now, cycle);
        }

        static IEnumerator Script()
        {
            Time.captureDeltaTime = 1f / 60f;
            RoyalIcePondWater.RunUnseen = RoyalIcePondWorks.RunUnseen = RoyalIcePondSlide.RunUnseen = RoyalIcePondSnow.RunUnseen = RoyalIcePondSaws.RunUnseen = true;
            // the pond's own light: in every picture here (its weight held at 1), but for the "before" ones of its own check
            bool light = !Has("-ipOnly") || Has("-ipLight");
            RoyalIcePondLighting.Hold = 1f;
            RoyalIcePondLighting.Enabled = !light;
            placed = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Section));
            frame = placed.GetComponentsInChildren<Transform>(true).First(t => t.name == RoyalIcePondBuilder.FrameName);
            cam = new GameObject("effects check camera").AddComponent<Camera>();
            cam.nearClipPlane = .05f;
            cam.farClipPlane = 400f;
            cam.enabled = false;
            var other = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(c => c != cam && c.CompareTag("MainCamera"));
            if (other != null) { cam.clearFlags = other.clearFlags; cam.backgroundColor = other.backgroundColor; other.enabled = false; }
#if CF_URP
            var extra = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam);
            extra.renderPostProcessing = true;
            extra.requiresDepthTexture = extra.requiresColorTexture = true;
#endif
            bool sky = !Has("-ipOnly") || Has("-ipSanta");
            bool saw = !Has("-ipOnly") || Has("-ipSaw"), floe = !Has("-ipOnly") || Has("-ipFloe"), snow = !Has("-ipOnly") || Has("-ipSnow"), slide = !Has("-ipOnly") || Has("-ipSlide"), works = !Has("-ipOnly") || Has("-ipWorks"), pond = !Has("-ipOnly") || Has("-ipWater");
            for (int i = 0; i < 30; i++) yield return null;
            var dressing = placed.GetComponentInChildren<RoyalIcePondDressing>();
            for (int i = 0; i < 600 && !(dressing.ZFixDone && dressing.SlotsCut); i++) yield return null;
            if (sky) { var s = FlyingSanta(); while (s.MoveNext()) yield return null; }
            if (light) { var s = Lighting(dressing); while (s.MoveNext()) yield return null; }
            if (pond) { var s = Pond(); while (s.MoveNext()) yield return null; }
            if (saw) { var s = Saws(dressing); while (s.MoveNext()) yield return null; }
            if (floe) { var s = Floes(); while (s.MoveNext()) yield return null; }
            if (!Has("-ipOnly") || Has("-ipSkate")) { var s = Skate(); while (s.MoveNext()) yield return null; }
            if (Has("-ipOnline")) { var s = Online(); while (s.MoveNext()) yield return null; }
            if (!Has("-ipOnly") || Has("-ipSweep")) { var s = Sweep(); while (s.MoveNext()) yield return null; }
            if (snow) { var s = Snow(); while (s.MoveNext()) yield return null; }
            if (slide) { var s = Slide(); while (s.MoveNext()) yield return null; }
            if (!Has("-ipOnly") || Has("-ipChute")) { var s = ChuteSnow(); while (s.MoveNext()) yield return null; }
            if (works) { var s = Works(); while (s.MoveNext()) yield return null; }
            if (Has("-ipSounds")) { var s = Sounds(); while (s.MoveNext()) yield return null; }
        }

        // The chute's shallow snow (12-26): shallow, ploughed by whoever slides, back after a while; no collider of its own.
        static IEnumerator ChuteSnow()
        {
            var works = placed.GetComponentInChildren<RoyalIcePondWorks>();
            var snow = placed.GetComponentInChildren<RoyalIcePondChuteSnow>();
            Check("the chute's snow made", snow != null, snow != null ? "yes" : "none");
            if (snow == null) yield break;
            RoyalIcePondWorks.CheckEye = cam.transform;
            var drawn = snow.GetComponentsInChildren<Renderer>();
            Check("the chute's snow is drawn", drawn.Length == 2 && drawn.All(r => r.enabled && r.sharedMaterial.shader.isSupported), string.Join(", ", drawn.Select(r => r.name + " " + r.enabled)));
            Check("the chute's snow is a picture only", snow.GetComponentsInChildren<Collider>(true).Length == 0, "no colliders");
            var lies = snow.Lies();
            Check("the chute's snow is shallow", lies.mean > .01f && lies.mean < .05f && lies.most < .1f, "mean " + F(lies.mean) + " m, most " + F(lies.most) + " m, boards showing " + F(lies.bare * 100f) + " %");
            Vector3 gate = T.Gate, way = (T.ChuteFoot - gate).normalized;
            void Look(string tag)
            {
                Shot("chute_" + tag + "_down", V(0f, 8.3f, 15.6f), V(-1.4f, .5f, 30f), 60f);
                Shot("chute_" + tag + "_up", T.ChuteFoot + V(0f, 1.5f, 3f), gate + way * 6f, 60f);
                Shot("chute_" + tag + "_close", gate + way * 5f + V(.7f, 1.3f, -.6f), gate + way * 7f + V(-.3f, 0f, 0f), 50f);
                Shot("chute_" + tag + "_foot", T.ChuteFoot + V(3.4f, 1.5f, 1.6f), T.ChuteFoot + V(0f, .4f, -1.4f), 50f);
            }
            Look("lies");
            Vector3 eye = V(0f, 8.3f, 15.6f), to = V(-1.4f, .5f, 30f);
            // (the best of three turns each: one turn alone swings by several ms when the PC is busy)
            float with = float.MaxValue, without = float.MaxValue;
            for (int turn = 0; turn < 3; turn++)
            {
                with = Mathf.Min(with, FrameTime(eye, to));
                foreach (var r in drawn) r.forceRenderingOff = true;
                without = Mathf.Min(without, FrameTime(eye, to));
                foreach (var r in drawn) r.forceRenderingOff = false;
            }
            Log("      the chute's snow: " + F(with - without) + " ms drawn more than " + F(without) + " (1600 x 900)");
            // a pawn slides down it by itself
            var pawn = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath), frame.TransformPoint(gate + way * 2.5f + Vector3.up * 1.4f), Quaternion.LookRotation(frame.TransformDirection(new Vector3(way.x, 0f, way.z))));
            var driver = pawn.GetComponentInChildren<ICharacterDriver>();
            driver.SetCommand(default);
            var feet = driver as ILaunchable ?? pawn.GetComponentInChildren<ILaunchable>();
            var bodies = pawn.GetComponentsInChildren<Rigidbody>().Where(b => !b.isKinematic).ToArray();
            var trail = new List<(Vector3 at, float deep)>();
            float before = lies.mean; bool shown = false;
            for (int i = 0; i < 260; i++)
            {
                if (i == 65) foreach (var b in bodies) b.linearVelocity = frame.TransformDirection(way) * 7f;
                if (i > 65 && frame.InverseTransformPoint(feet.LaunchFrom).y > .4f)
                    foreach (var b in bodies) if (Vector3.Dot(b.linearVelocity, frame.TransformDirection(way)) < 7f) b.linearVelocity += frame.TransformDirection(way) * .5f;
                yield return null;
                var here = frame.InverseTransformPoint(feet.LaunchFrom);
                if (i > 65 && here.z > gate.z + 3f && here.z < 29f) trail.Add((here, snow.DeepAt(here)));
                if (!shown && here.z > 23.5f) { shown = true; Shot("chute_slides", here + V(1.0f, 1.7f, 3.4f), here + Vector3.up * .3f, 55f); Shot("chute_slides_behind", here - way * 3.4f + Vector3.up * 1.6f, here + way, 55f); }
                if (here.y < .2f) break;
            }
            Object.Destroy(pawn);
            yield return null;
            float groove = trail.Count == 0 ? 1f : trail.Average(t => t.deep);
            Check("a slider ploughs a groove", trail.Count > 20 && groove < .012f, trail.Count + " places on its way, " + F(groove) + " m left on them (mean before " + F(before) + ")");
            for (int i = 0; i < 20; i++) yield return null;
            Look("groove");
            var w = Wait(16f); while (w.MoveNext()) yield return null;
            var again = snow.Lies();
            Check("it snows shut again", Mathf.Abs(again.mean - before) < .001f, "mean " + F(again.mean) + " m after 16 s");
            // what it costs to think of while it mends
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 100; i++) { snow.Press(frame.TransformPoint(gate + way * 5f), frame.TransformPoint(gate + way * 5.12f)); snow.Tick(1f / 60f, true); }
            Log("      a frame of ploughing and mending: " + F(watch.Elapsed.TotalMilliseconds / 100.0) + " ms");
        }

        // Santa, Rudolph and the sleigh over the pond (12-25): in nobody's way, the same on the online clock's size, no jump where
        // the round begins again, the reins on their rings; then pictures from beside it and from where players stand.
        static IEnumerator FlyingSanta()
        {
            RoyalIcePondSanta.RunUnseen = true;
            var s = placed.GetComponentInChildren<RoyalIcePondSanta>();
            Check("santa made", s != null && s.Drawn.Count(r => r is SkinnedMeshRenderer) == 6, s == null ? "none" : s.Drawn.Count + " renderers, " + s.Drawn.Count(r => r is SkinnedMeshRenderer) + " with bones, " + s.Drawn.Sum(r => r is SkinnedMeshRenderer k ? (long)k.sharedMesh.GetIndexCount(0) / 3 : 0L).ToString("N0", CultureInfo.InvariantCulture) + " triangles with the halves");
            if (s == null) yield break;
            Check("santa's bridge starts from nothing", s.Laid <= Time.timeAsDouble && s.Laid < 20f, F(s.Laid) + " s laid, " + F(Time.timeAsDouble) + " s after Play began");
            float laidWas = s.Laid;
            for (int i = 0; i < 30; i++) yield return null;
            Check("santa's bridge grows", s.Laid - laidWas > .4f && s.Laid - laidWas < .7f, F(s.Laid - laidWas) + " s more after 0.5 s");
            foreach (float laid in new[] { 0f, 4f, 11f })
            {
                RoyalIcePondSanta.CheckLaid = laid;
                Phase(18.0 + laid, RoyalIcePondSanta.Period);
                for (int i = 0; i < 3; i++) yield return null;
                Shot("santa_start_" + F(laid), V(0f, 9.6f, 6f), V(-14f, 13f, 60f), 60f);
            }
            RoyalIcePondSanta.CheckLaid = 99f;
            var solids = s.GetComponentsInChildren<Collider>(true).Length;
            Check("santa is a picture only", solids == 0, solids + " colliders");
            // what stands within 4 m of the round (the runners' middle to Santa's hat, 6 m up)
            var tall = placed.GetComponentsInChildren<Renderer>().Where(r => !r.transform.IsChildOf(s.transform) && r.bounds.size.magnitude < 40f && frame.InverseTransformPoint(r.bounds.max).y > 14f && r.enabled).ToArray();
            float near = 99f; string by = "none";
            for (int i = 0; i < 160; i++)
            {
                var p = frame.TransformPoint(RoyalIcePondSanta.Path(i / 160f));
                foreach (var hit in Physics.OverlapCapsule(p, p + Vector3.up * 6f, 4f)) { near = 0f; by = "collider " + hit.name + " at " + i; }
                foreach (var r in tall)
                {
                    float d = Mathf.Sqrt(Mathf.Min(r.bounds.SqrDistance(p), Mathf.Min(r.bounds.SqrDistance(p + Vector3.up * 3f), r.bounds.SqrDistance(p + Vector3.up * 6f))));
                    if (d < near) { near = d; by = r.name + " at " + i + "/160"; }
                }
            }
            Check("santa's way is clear", near >= 2.2f, "nearest " + F(near) + " m: " + by + " (" + tall.Length + " tall things)");
            var parts = s.GetComponentsInChildren<Transform>().ToArray();
            Vector3[] Where() => parts.Select(x => frame.InverseTransformPoint(x.position)).ToArray();
            float worst = 0f, step = 0f, gapLeast = 99f, gapMost = 0f; string far = "";
            double kept = ObstacleClock.SceneOffset;
            foreach (double at in new[] { 3.3, 17.9, 39.99 })
            {
                Phase(at, RoyalIcePondSanta.Period); s.SendMessage("LateUpdate"); var a = Where();
                ObstacleClock.SceneOffset += RoyalIcePondSanta.Period * 45000000.0; s.SendMessage("LateUpdate"); var b = Where();
                for (int i = 0; i < a.Length; i++) { float d = Vector3.Distance(a[i], b[i]); if (d > worst) { worst = d; far = parts[i].name; } }
                ObstacleClock.SceneOffset -= RoyalIcePondSanta.Period * 45000000.0;
            }
            Check("santa the same online", worst < .02f, "1.8 billion s later at most " + F(worst) + " m off " + far);
            Phase(39.995, RoyalIcePondSanta.Period); s.SendMessage("LateUpdate"); var end = Where();
            Phase(.005, RoyalIcePondSanta.Period); s.SendMessage("LateUpdate"); var start = Where();
            for (int i = 0; i < end.Length; i++) { float d = Vector3.Distance(end[i], start[i]); if (d > step) { step = d; far = parts[i].name; } }
            Check("santa's round closes", step < .3f, "over 0.01 s of the seam at most " + F(step) + " m (" + far + ")");
            for (int i = 0; i < 200; i++)
            {
                Phase(i * .2, RoyalIcePondSanta.Period); s.SendMessage("LateUpdate");
                gapLeast = Mathf.Min(gapLeast, s.RopeGap); gapMost = Mathf.Max(gapMost, s.RopeGap);
            }
            Check("santa's traces keep their length", gapMost - gapLeast < .9f, F(gapLeast) + " to " + F(gapMost) + " m");
            // beside the team: at places of the round (right = the pond's side)
            foreach (var (name, at, off, look, fov) in new (string, double, Vector3, Vector3, float)[]
            {
                ("side_low", 14.6, V(15f, -1f, 3f), V(0f, 2.8f, 4f), 60f), ("side_wave", 25.0, V(14f, -2f, 8f), V(0f, 3.4f, 4f), 60f),
                ("front", 25.4, V(9f, 2f, 23f), V(0f, 2.4f, 3f), 45f), ("behind", 26.5, V(5f, 6f, -17f), V(0f, 1.5f, 6f), 60f),
                ("nose", 14.6, V(7f, 5f, 19f), V(0f, 5f, 12f), 45f), ("santa_close", 25.2, V(7f, 6f, 8f), V(0f, 4.6f, .5f), 45f),
                ("outside", 5.0, V(-22f, 5f, -14f), V(0f, 0f, -4f), 60f),
            })
            {
                Phase(at, RoyalIcePondSanta.Period);
                for (int i = 0; i < 3; i++) yield return null;
                var way = Quaternion.LookRotation(Vector3.ProjectOnPlane(s.Sleigh.forward, Vector3.up).normalized);
                Vector3 mid = frame.InverseTransformPoint(s.Sleigh.position), wayIn = frame.InverseTransformDirection(way * Vector3.forward);
                var turn = Quaternion.LookRotation(wayIn);
                Shot("santa_" + name, mid + turn * off, mid + turn * look, fov);
            }
            // from where players stand, the camera a little down as it stands by itself, and looked up
            foreach (var (name, at, eye, target) in new (string, double, Vector3, Vector3)[]
            {
                ("play_entry", 26.0, V(0f, 9.6f, 6f), V(0f, 8f, 60f)), ("play_entry_up", 26.0, V(0f, 9.6f, 6f), V(8f, 17f, 60f)),
                ("play_saws", 21.0, V(-6.49f, 3.2f, 44.03f), V(-26f, 6.4f, 41f)), ("play_yard", 24.5, V(-20.8f, 2.6f, 72f), V(-44f, 10f, 66f)),
                ("play_pavilion", 33.0, V(-1.4f, 3f, 79.9f), V(0f, 8f, 50f)), ("play_pavilion_back", 12.0, V(-1.4f, 3f, 50f), V(0f, 9f, 79f)),
                ("play_tower", 34.0, V(24f, 12f, 90f), V(0f, 16f, 118f)), ("play_deck", 14.0, V(0f, 11f, 110f), V(0f, 13f, 60f)),
                ("above", 23.0, V(70f, 52f, -20f), V(-4f, 14f, 66f)), ("above_goes", 31.0, V(0f, 40f, -40f), V(0f, 16f, 66f)),
            })
            {
                Phase(at, RoyalIcePondSanta.Period);
                for (int i = 0; i < 3; i++) yield return null;
                Shot("santa_" + name, eye, target, 60f);
            }
            // its cost, seen whole
            float with = float.MaxValue, without = float.MaxValue;
            for (int turn = 0; turn < 3; turn++)
            {
                with = Mathf.Min(with, FrameTime(V(0f, 14f, 4f), V(0f, 18f, 66f)));
                foreach (var r in s.Drawn) r.forceRenderingOff = true;
                yield return null;
                without = Mathf.Min(without, FrameTime(V(0f, 14f, 4f), V(0f, 18f, 66f)));
                foreach (var r in s.Drawn) r.forceRenderingOff = false;
                yield return null;
            }
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 200; i++) s.SendMessage("LateUpdate");
            Log("      santa's cost: " + F(with - without) + " ms drawn more than " + F(without) + " (1600 x 900), " + F(watch.Elapsed.TotalMilliseconds / 200.0) + " ms of sums a frame");
            ObstacleClock.SceneOffset = kept;
            RoyalIcePondSanta.RunUnseen = false;
            RoyalIcePondSanta.CheckLaid = -1f;
        }

        // The light that comes from everywhere but the sun, on a face up / level / down (what a shaded wall is lit by).
        static float Ambient(out string words)
        {
            var way = new[] { Vector3.up, Vector3.forward, Vector3.back, Vector3.down };
            var got = new Color[4];
            RenderSettings.ambientProbe.Evaluate(way, got);
            float level = (got[1].grayscale + got[2].grayscale) * .5f;
            words = "up " + F(got[0].grayscale) + ", level " + F(level) + ", down " + F(got[3].grayscale) + " (" + RenderSettings.ambientMode + ", sky "
                    + (RenderSettings.skybox != null ? RenderSettings.skybox.name : "none") + ", noted anew " + ZoneLight.Renotes + ")";
            return level;
        }

        static float Ambient(string when)
        {
            float level = Ambient(out string words);
            Log("      ambient, " + when + ": " + words);
            return level;
        }

        // The pond's own light (12-25): the same views without it and with it, the game's grade and bloom in both; it may not be
        // darker anywhere ("너무 어두워졌어") nor burn the snow white ("눈뽕"). Then its cost, and its fade by the camera's place.
        static IEnumerator Lighting(RoyalIcePondDressing dressing)
        {
            var views = new (string name, Vector3 eye, Vector3 target, float fov)[]
            {
                ("entry", V(0f, 7f, -4f), V(0f, 5f, 60f), 62f),
                ("chute_top", V(0f, 9.6f, 14.5f), V(-3f, 3.2f, 50f), 62f),
                ("saws", V(-6.49f, 3.2f, 44.03f), V(-26f, 3.4f, 41f), 60f),
                ("skating_yard", V(-20.8f, 2.6f, 72f), V(-44f, 6.4f, 58f), 60f),
                ("pavilion", V(-1.4f, 3f, 79.9f), V(0f, 2.8f, 64f), 55f),
                ("bridge", V(25.23f, 6.9f, 70.29f), V(13.58f, 4f, 67.39f), 58f),
                ("ice_house", V(33.22f, 11f, 82.44f), V(33.45f, 6.6f, 96.3f), 62f),
                ("yard", V(22f, 7.5f, 106.5f), V(-8f, 8.5f, 112f), 62f),
                ("tower", V(24f, 12f, 90f), V(0f, 10f, 118f), 55f),
                ("deck", V(-3f, 10.6f, 111f), V(0f, 9f, 132f), 62f),
                ("market", V(-37.5f, 11.6f, 37.5f), V(-46f, 13f, 26f), 60f),
                ("pond_from_above", V(20f, 20f, 8f), V(-8f, 2f, 70f), 60f),
            };
            for (int i = 0; i < 20; i++) yield return null;
            float bare = Ambient("the scene's own");
            var was = new (float mean, float white)[views.Length];
            measure = true;
            for (int i = 0; i < views.Length; i++) { Shot("light_" + views[i].name + "_before", views[i].eye, views[i].target, views[i].fov); was[i] = (mean, white); }
            RoyalIcePondLighting.Enabled = true;
            RoyalIcePondLighting.AddTo(dressing);
            var mood = dressing.GetComponent<RoyalIcePondLighting>();
            for (int i = 0; i < 300 && !(mood != null && mood.Built); i++) yield return null;
            Check("light made", mood != null && mood.Built && mood.Bulbs > 500 && mood.PanesLit >= 16 && mood.LampCount >= 15,
                  mood == null ? "none" : mood.Bulbs + " fairy lights in " + mood.BulbTriangles.ToString("N0", CultureInfo.InvariantCulture) + " triangles, " + mood.PanesLit + " panes, " + mood.LampCount + " point lights");
            if (mood == null || !mood.Built) yield break;
            for (int i = 0; i < 20; i++) yield return null;
            float lit = Ambient("the pond's light on");
            float least = 9f, most = 0f, whiter = 0f; string table = "";
            for (int i = 0; i < views.Length; i++)
            {
                Shot("light_" + views[i].name + "_with", views[i].eye, views[i].target, views[i].fov);
                least = Mathf.Min(least, mean / was[i].mean); most = Mathf.Max(most, mean / was[i].mean); whiter = Mathf.Max(whiter, white - was[i].white);
                table += "\n        " + views[i].name + ": brightness " + F(was[i].mean) + " -> " + F(mean) + " of 255, burnt white " + F(was[i].white * 100f) + " -> " + F(white * 100f) + " %";
            }
            Check("light not darker", least >= .98f, "brightness x " + F(least) + " to x " + F(most) + table);
            Check("light burns no snow", whiter < .02f, "at most " + F(whiter * 100f) + " % more of a picture white");
            // -ipLooks <file>: other numbers tried, a look a line ("name exposure=.1 snowTint=1.06,.92,1.2"), each in the views it names
            int given = Array.IndexOf(Environment.GetCommandLineArgs(), "-ipLooks");
            if (given >= 0)
                foreach (var line in File.ReadAllLines(Environment.GetCommandLineArgs()[given + 1]))
                {
                    var words = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (words.Length < 2) continue;
                    var kept = JsonUtility.ToJson(mood);
                    foreach (var word in words.Skip(1))
                    {
                        var field = typeof(RoyalIcePondLighting).GetField(word.Split('=')[0]);
                        var n = word.Split('=')[1].Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                        field.SetValue(mood, n.Length == 1 ? n[0] : n.Length == 3 ? new Color(n[0], n[1], n[2]) : (object)new Vector4(n[0], n[1], n[2], n[3]));
                    }
                    mood.Refresh();
                    for (int i = 0; i < 8; i++) yield return null;
                    string means = "";
                    foreach (int i in new[] { 0, 3, 7, 10, 11 }) { Shot("look_" + words[0] + "_" + views[i].name, views[i].eye, views[i].target, views[i].fov); means += " " + views[i].name + " x " + F(mean / was[i].mean); }
                    Log("      look " + words[0] + ":" + means);
                    JsonUtility.FromJsonOverwrite(kept, mood);
                    mood.Refresh();
                    for (int i = 0; i < 4; i++) yield return null;
                }
            measure = false;
            // its cost: on and off in turn, the best of each (a frame's time wanders by more than it costs)
            var bulbs = placed.GetComponentsInChildren<Renderer>().Where(r => r.name.StartsWith("fairy lights") || r.name.StartsWith("lit lanterns")).ToArray();
            foreach (int k in new[] { 0, 11 })
            {
                float on = float.MaxValue, off = float.MaxValue;
                for (int turn = 0; turn < 3; turn++)
                {
                    on = Mathf.Min(on, FrameTime(views[k].eye, views[k].target));
                    RoyalIcePondLighting.Hold = 0f;
                    foreach (var r in bulbs) r.enabled = false;
                    for (int i = 0; i < 3; i++) yield return null;
                    off = Mathf.Min(off, FrameTime(views[k].eye, views[k].target));
                    RoyalIcePondLighting.Hold = 1f;
                    foreach (var r in bulbs) r.enabled = true;
                    for (int i = 0; i < 3; i++) yield return null;
                }
                Log("      its cost, " + views[k].name + ": " + F(on - off) + " ms more than " + F(off) + " (1600 x 900)");
                Ambient("after three times off and on");
            }
            // left to itself: nothing of it far off, all of it on the pond, and the scene's own light back again
            RoyalIcePondLighting.Hold = -1f;
            Color fogWas = RenderSettings.fogColor;
            string tagWas = cam.tag;
            cam.tag = "MainCamera";
            cam.enabled = true;
            cam.transform.position = frame.TransformPoint(V(0f, 6f, -70f));
            // (it eases by the wall's clock)
            for (float until = Time.unscaledTime + 5f; Time.unscaledTime < until;) yield return null;
            float far = mood.Weight;
            Color fogFar = RenderSettings.fogColor;
            float left = Ambient("70 m before the pond");
            cam.transform.position = frame.TransformPoint(V(0f, 9f, 20f));
            for (float until = Time.unscaledTime + 6f; Time.unscaledTime < until;) yield return null;
            float inside = mood.Weight, back = Ambient("back on the sled hill");
            // (12-25: shaded walls had gone black after this, which no picture's mean showed)
            Check("the sky's light lasts", bare > .02f && Mathf.Abs(left - bare) < .05f * bare && Mathf.Abs(back - lit) < .05f * lit,
                  "on a level face " + F(bare) + " of the scene's, " + F(left) + " once left; " + F(lit) + " on the pond, " + F(back) + " once back");
            Check("light by the camera's place", far < .01f && inside > .99f && Mathf.Abs(fogFar.r - fogWas.r) > .02f,
                  "weight " + F(far) + " 70 m before the pond, " + F(inside) + " on the sled hill; the haze " + fogWas + " there, " + fogFar + " outside");
            cam.enabled = false;
            cam.tag = tagWas;
            RoyalIcePondLighting.Hold = 1f;
            for (int i = 0; i < 10; i++) yield return null;
        }

        static IEnumerator Saws(RoyalIcePondDressing dressing)
        {
            var saws = placed.GetComponentInChildren<RoyalIcePondSaws>();
            Check("saws made", saws != null, saws != null ? "the ground ice is there" : "no RoyalIcePondSaws");
            if (saws == null) yield break;
            // what of the cart is in the turning blade's way (its own parts and the axle aside)
            foreach (var cart in placed.GetComponentsInChildren<IceSawCart>())
            {
                int hits = 0, tris = 0; string who = "";
                foreach (var mf in cart.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.name.StartsWith("ip saw blade") || mf.name.StartsWith("IP saw smear")) continue;
                    var r = mf.GetComponent<Renderer>();
                    if (r == null || !r.enabled || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                    var m = cart.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                    var v = mf.sharedMesh.vertices.Select(p => m.MultiplyPoint3x4(p)).ToArray();
                    var t = mf.sharedMesh.triangles;
                    int mine = 0;
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        tris++;
                        if (InBlade(v[t[i]], v[t[i + 1]], v[t[i + 2]])) mine++;
                    }
                    hits += mine;
                    if (mine > 0) who += " " + mf.name + "(" + mine + ")";
                }
                Check("saw " + (cart.Rail + 1) + " slot", hits == 0 && dressing.SlotTriangles > 0, hits + " of the cart's " + tris + " triangles in the blade's way" + who + "; cut " + dressing.SlotTriangles);
            }
            // cart 1 under way outwards, 6 m out
            Phase(T.SawShift[0] + T.SawPause + 1.0 / T.SawV, T.SawCycle);
            var w = Wait(5f / T.SawV); while (w.MoveNext()) yield return null;
            Vector3 Rail(float s, float x, float y) { var d = T.Dir(T.Rails[0]); var side = Vector3.Cross(Vector3.up, d); return T.RailPoint(0, s, y) + side * x; }
            float at = T.SawAt(ObstacleClock.Now, 0);
            Shot("saw_a_slot_front", Rail(at + 3.0f, 1.5f, 1.5f), Rail(at + .5f, 0f, .65f), 40f);
            Shot("saw_b_slot_close", Rail(at + 1.9f, .55f, 1.35f), Rail(at + .4f, 0f, .7f), 45f);
            Shot("saw_c_side", Rail(at + 1.2f, 4.2f, 1.7f), Rail(at - .6f, 0f, .25f), 50f);
            Shot("saw_d_behind", Rail(at - 5.2f, 1.7f, 2.3f), Rail(at - .8f, 0f, 0f), 50f);
            Shot("saw_e_game", Rail(at + 6.5f, 5.5f, 4.2f), Rail(at - 1f, 0f, .2f), 55f);
            Log("      " + saws.Count());
            w = Wait(.1f); while (w.MoveNext()) yield return null;
            at = T.SawAt(ObstacleClock.Now, 0);
            Shot("saw_c_side_2", Rail(at + 1.2f, 4.2f, 1.7f), Rail(at - .6f, 0f, .25f), 50f);
            // 2.6 s on: floating, melting; then coming up again
            w = Wait(1.5f); while (w.MoveNext()) yield return null;
            Shot("saw_f_open_water", Rail(3.5f, 3.4f, 2.4f), Rail(6.5f, 0f, -.2f), 50f);
            w = Wait(1.3f); while (w.MoveNext()) yield return null;
            Shot("saw_g_refreezing", Rail(3.5f, 3.4f, 2.4f), Rail(6.5f, 0f, -.2f), 50f);
            // 12-25: the strip goes in two and comes together again. No slab jumps: it opens and shuts in no less than a
            // quarter of a second anywhere on the rail (before, near the ends it snapped shut as the cart came back over it)
            float most = 0f, where = 0f; int rail = 0;
            for (int i = 0; i < T.Rails.Length; i++)
                for (int k = 0; k < T.StripSegments; k++)
                {
                    float s = (k + .5f) * T.RailLen / T.StripSegments, was = T.StripOpen(0.0, i, s);
                    for (int f = 1; f <= T.SawCycle * 60; f++)
                    {
                        float now = T.StripOpen(f / 60.0, i, s);
                        if (Mathf.Abs(now - was) > most) { most = Mathf.Abs(now - was); where = s; rail = i + 1; }
                        was = now;
                    }
                }
            Check("no slab jumps", most < .12f, "at most " + F(most * T.OpenSink) + " m in a 60th of a second (rail " + rail + ", " + F(where) + " m out)");
            var strip = saws.GetComponentsInChildren<MeshFilter>().Where(m => m.name == "IP saw strip halves").Select(m => m.sharedMesh).ToArray();
            Check("strips in two halves", strip.Length == T.Rails.Length, strip.Length + " strips, " + string.Join(" / ", strip.Select(m => m.vertexCount + " vertices")) + ", " + RoyalIcePondSaws.LumpsPerSaw + " lumps each");
            // the same place by the crossing, by the seconds since the cart went over it
            foreach (float after in new[] { -.15f, .1f, .28f, .42f, .6f, .9f, 1.6f, 3.2f, 3.55f, 3.75f, 3.95f, 4.3f, 6f })
            {
                Phase(T.SawShift[0] + T.SawPause + 7f / T.SawV + after, T.SawCycle);
                yield return null; yield return null;
                Shot("saw_s_" + ((int)Math.Round((after + 1f) * 100f)).ToString("000", CultureInfo.InvariantCulture) + "_over", Rail(4.2f, 2.3f, 2.5f), Rail(7.4f, 0f, -.15f), 50f);
                if (after > .2f) Shot("saw_t_" + ((int)Math.Round((after + 1f) * 100f)).ToString("000", CultureInfo.InvariantCulture) + "_close", Rail(5.6f, .5f, 1.5f), Rail(7.2f, -.1f, -.1f), 50f);
            }
            // what drawing the strips and what flies off them costs
            float drawn = DrawCost(saws.GetComponentsInChildren<Renderer>(), Rail(3.5f, 3.4f, 2.4f), Rail(6.5f, 0f, -.2f));
            Log("      drawing the strips and the chips, 1600 x 900 beside a rail: " + F(drawn) + " ms");
        }

        // the triangle meets the disc of the blade: |x| < 3 cm, 0.13 - 0.56 m from its axle
        static bool InBlade(Vector3 a, Vector3 b, Vector3 c)
        {
            if (Mathf.Min(a.x, Mathf.Min(b.x, c.x)) > .03f || Mathf.Max(a.x, Mathf.Max(b.x, c.x)) < -.03f) return false;
            for (int i = 0; i <= 12; i++)
                for (int j = 0; j <= 12 - i; j++)
                {
                    var p = a + (b - a) * (i / 12f) + (c - a) * (j / 12f);
                    float r = new Vector2(p.y - RoyalIcePondDressing.BladeY, p.z - RoyalIcePondDressing.BladeZ).magnitude;
                    if (Mathf.Abs(p.x) < .03f && r > .13f && r < .56f) return true;
                }
            return false;
        }

        static IEnumerator Floes()
        {
            var pawn = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath), frame.TransformPoint(V(0f, 6f, 64f)), Quaternion.identity);
            var driver = pawn.GetComponentInChildren<ICharacterDriver>();
            var feet = driver as ILaunchable ?? pawn.GetComponentInChildren<ILaunchable>();
            if (driver is ITeamAssignable member) member.AssignTeam(0);
            driver.SetCommand(default);
            var floes = placed.GetComponentsInChildren<PondFloe>().Where(f => f.Ring == 0).ToArray();
            double sceneOffset = ObstacleClock.SceneOffset;
            var peaks = new List<float>();
            foreach (string mode in new[] { "offline", "online", "client" })
            {
                if (mode == "offline") ObstacleClock.SceneOffset = 0.0;
                else ObstacleClock.UseOnlineSize(true);
                ObstacleClock.Authority = mode != "client";
                for (int i = 0; i < 20; i++) yield return null;
                var floe = floes.OrderBy(f => frame.InverseTransformPoint(f.transform.position).z).First();     // the southern one: open to the camera
                float before = floe.Dip, restY = floe.transform.position.y;
                int had = floe.Landings;
                Vector3 was = floe.transform.position;
                yield return null; yield return null; yield return null;
                Vector3 vel = (floe.transform.position - was) / (3f / 60f);
                const float drop = 1.5f;
                float fall = Mathf.Sqrt(2f * drop / 9.81f);
                Vector3 to = floe.transform.position + vel * .05f + Vector3.up * (drop + .05f);
                driver.Teleport(to, Quaternion.identity);
                yield return null;
                Vector3 off = to - feet.LaunchFrom;
                driver.Teleport(to + off, Quaternion.identity);
                foreach (var b in pawn.GetComponentsInChildren<Rigidbody>()) if (!b.isKinematic) b.linearVelocity = vel;
                float most = 0f, least = 1f, colliderMost = 0f, gap = 0f; int on = 0, back = 0;
                var curve = new List<string>();
                double t0 = Time.timeAsDouble;
                bool shot1 = false, shot2 = false;
                float landedAt = -1f;
                while (Time.timeAsDouble - t0 < 2.4)
                {
                    float t = (float)(Time.timeAsDouble - t0);
                    if (landedAt < 0f && floe.Landings > had) { landedAt = t; Log("      " + mode + ": landed after " + F(t) + " s (free fall " + F(fall) + ")"); }
                    most = Mathf.Max(most, floe.Dip);
                    colliderMost = Mathf.Max(colliderMost, restY - floe.transform.position.y);
                    if (floe.OnIt > 0) { on++; if (landedAt > 0f && t > landedAt + .5f) { least = Mathf.Min(least, floe.Dip); gap = Mathf.Max(gap, Mathf.Abs(floe.transform.InverseTransformPoint(feet.LaunchFrom).y - .05f)); } }
                    if (landedAt >= 0f && t - landedAt < 1.3f) curve.Add(F(floe.Dip * 100f));
                    if (landedAt >= 0f && !shot1 && t >= landedAt + .13f) { shot1 = true; FloeShot("floe_" + mode + "_1_down", floe); }
                    if (mode == "offline" && landedAt >= 0f && !shot2 && t >= landedAt + .45f) { shot2 = true; FloeShot("floe_" + mode + "_2_ring", floe); }
                    yield return null;
                }
                driver.Teleport(frame.TransformPoint(V(-20f, 1f, 40f)), Quaternion.identity);
                var w = Wait(2f); while (w.MoveNext()) { back++; yield return null; }
                peaks.Add(most);
                Check("floe dip " + mode, floe.Landings == had + 1 && most > .05f && most < .12f && Mathf.Abs(colliderMost - most) < .012f && Mathf.Abs(floe.Dip) < .006f && gap < .12f,
                      "clock " + F(ObstacleClock.Now) + ", landings " + (floe.Landings - had) + ", deepest " + F(most * 100f) + " cm (its collider " + F(colliderMost * 100f) + "), settles about " + F(least * 100f)
                      + " cm, feet off its top at most " + F(gap * 100f) + " cm, 2 s after leaving " + F(floe.Dip * 100f) + " cm, before " + F(before * 100f) + "; cm a frame: " + string.Join(" ", curve.Where((_, i) => i % 6 == 0)));
            }
            Check("floe dip the same on every clock", peaks.Max() - peaks.Min() < .02f, string.Join(" / ", peaks.Select(p => F(p * 100f) + " cm")));
            ObstacleClock.Authority = true;
            ObstacleClock.SceneOffset = sceneOffset;
            Object.Destroy(pawn);
        }

        // The ice way underfoot (12-26): the real pawn on the skating yard - from standing to a sprint, about turn at full
        // speed, then let go - as it was (all of 미끌미끌's grip, no scrabble), with the new grip alone, and with the feet
        // scrabbling. (The pawn's own assembly is not referenced here: read by name.)
        static IEnumerator Skate()
        {
            const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;
            float grip = IceFloor.WayGrip;
            var ways = new[] { ("before", 1f, false), ("grip", grip, false), ("feet", grip, true) };
            var starts = new List<float>(); var stops = new List<float>(); var bobs = new List<float>(); var tops = new List<float>(); var steps = new List<float>(); var busies = new List<float>();
            int fell = 0, hops = 0;
            foreach (var (name, hold, scrabble) in ways)
            {
                IceFloor.WayGrip = hold;
                Vector3 from = T.P(27f, 125f, 0f), way = (T.P(27f, 124f, 0f) - from).normalized;
                var body = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath), frame.TransformPoint(from + Vector3.up * 1f), Quaternion.LookRotation(frame.TransformDirection(way)));
                var driver = body.GetComponentInChildren<ICharacterDriver>();
                var pawn = body.GetComponentsInChildren<MonoBehaviour>().First(m => m.GetType().Name == "RagdollPawn");
                var type = pawn.GetType();
                type.GetField("FloorSlipFeetOn", Any).SetValue(null, scrabble);
                var feel = type.GetProperty("PawnRushPhysics", Any);
                if (feel != null) feel.SetValue(pawn, Activator.CreateInstance(feel.PropertyType));
                else { var field = type.GetField("PawnRushPhysics", Any); field.SetValue(pawn, Activator.CreateInstance(field.FieldType)); }
                var parts = (Rigidbody[])type.GetField("bodies", Any).GetValue(pawn);
                var amount = type.GetProperty("SlipFeet", Any); var state = type.GetProperty("State", Any); var hop = type.GetProperty("HopsCaught", Any);
                Vector3 At(int i) => frame.InverseTransformPoint(parts[i].position);
                float Along() => Vector3.Dot(frame.InverseTransformDirection(parts[0].linearVelocity), way);
                driver.SetCommand(default);
                for (int i = 0; i < 90; i++) yield return null;
                int hopsBefore = (int)hop.GetValue(pawn);
                CharacterCommand Go(float sign) => new CharacterCommand { Move = frame.TransformDirection(way) * sign, Sprint = sign != 0f };
                void Look(string tag, int i)
                {
                    if (name == "grip") return;
                    var p = At(0);
                    var side = Vector3.Cross(Vector3.up, way);
                    Shot("skate_" + name + "_" + tag + "_" + i.ToString("00"), p + side * 1.5f + way * .5f + Vector3.up * .15f, p + Vector3.down * .22f, 45f);
                    Shot("skate_" + name + "_" + tag + "_behind_" + i.ToString("00"), p - way * 2.4f + Vector3.up * 1f, p, 40f);
                }
                float full = -1f, low = 9f, high = -9f, stepSum = 0f; int stepN = 0; float top = 0f;
                float lastSpread = 0f, turned = -1f, busy = 0f, wide = 0f; int crossings = 0, early = 0;
                string amounts = "";
                void Read(int i)
                {
                    if ((state.GetValue(pawn)?.ToString() ?? "") == "Ragdoll") fell++;
                    float spread = Vector3.Dot(At(8) - At(10), way);
                    stepSum += Mathf.Abs(spread); stepN++;
                    if (spread * lastSpread < 0f) crossings++;
                    lastSpread = spread;
                    if (early < 42)
                    {
                        // the first 0.7 s from standing: how fast the feet go under the body, how far apart sideways
                        early++;
                        for (int f = 8; f <= 10; f += 2) busy += (parts[f].linearVelocity - parts[0].linearVelocity).magnitude * .5f / 42f;
                        wide = Mathf.Max(wide, Mathf.Abs(Vector3.Dot(At(8) - At(10), Vector3.Cross(Vector3.up, way))));
                    }
                    low = Mathf.Min(low, At(0).y); high = Mathf.Max(high, At(0).y);
                    if (i % 12 == 0) amounts += F((float)amount.GetValue(pawn)) + " ";
                }
                // from standing: 2.5 s of sprint
                driver.SetCommand(Go(1f));
                for (int i = 0; i < 150; i++)
                {
                    yield return null;
                    Read(i);
                    top = Mathf.Max(top, Along());
                    if (full < 0f && Along() >= 3.2f) full = i / 60f;
                    if (i >= 3 && i < 27 && i % 3 == 0) Look("start", i / 3 - 1);
                    if (i == 120 || i == 128) Look("run", i);
                }
                int startCrossings = crossings;
                // let go: how far it slides on
                Vector3 let = At(0);
                driver.SetCommand(default);
                float slid = 0f;
                for (int i = 0; i < 120; i++)
                {
                    yield return null;
                    Read(i);
                    slid = Vector3.Dot(At(0) - let, way);
                    if (i >= 3 && i < 27 && i % 3 == 0) Look("stop", i / 3 - 1);
                }
                // up to speed again, then about turn
                driver.SetCommand(Go(-1f));
                for (int i = 0; i < 120; i++) { yield return null; Read(i); }
                driver.SetCommand(Go(1f));
                for (int i = 0; i < 90; i++)
                {
                    yield return null;
                    Read(i);
                    if (turned < 0f && Along() > 0f) turned = i / 60f;
                    if (i >= 3 && i < 27 && i % 3 == 0) Look("turn", i / 3 - 1);
                }
                hops += (int)hop.GetValue(pawn) - hopsBefore;
                busies.Add(busy);
                starts.Add(full); stops.Add(slid); bobs.Add(high - low); tops.Add(top); steps.Add(stepSum / stepN);
                Log("      " + name + ": 3.2 m/s after " + F(full) + " s, top " + F(top) + " m/s, slides on " + F(slid) + " m, turned about after " + F(turned) + " s; hips up and down " + F((high - low) * 100f)
                    + " cm, the feet " + F(stepSum / stepN * 100f) + " cm apart along the way on average, passing each other " + startCrossings + " times in the first 2.5 s; in the first 0.7 s the feet go " + F(busy) + " m/s under the body, at most " + F(wide * 100f) + " cm apart sideways; scrabble every 0.2 s: " + amounts);
                Object.Destroy(body);
                yield return null;
            }
            IceFloor.WayGrip = grip;
            Check("the ice way is a little more slippery", starts.All(s => s > 0f) && stops[2] > stops[0] * 1.1f && stops[2] < stops[0] * 1.6f, "slides on " + string.Join(" / ", stops.Select(s => F(s) + " m")) + " (before / new grip / with the scrabble)");
            Check("the scrabble is in the feet only", Mathf.Abs(stops[2] - stops[1]) < .25f && Mathf.Abs(starts[2] - starts[1]) < .25f && tops[2] > tops[1] - .3f && bobs[2] < bobs[1] + .05f,
                  "with against without: slide " + F(stops[2] - stops[1]) + " m, start " + F(starts[2] - starts[1]) + " s, top speed " + F(tops[2] - tops[1]) + " m/s, hips' travel " + F((bobs[2] - bobs[1]) * 100f) + " cm");
            Check("the feet are plainly busier as it starts", busies[2] > busies[1] * 1.4f, string.Join(" / ", busies.Select(b => F(b) + " m/s")));
            Check("nobody falls or hops of itself", fell == 0 && hops == 0, fell + " frames down, " + hops + " hops");
        }

        static void FloeShot(string name, PondFloe floe)
        {
            var p = frame.InverseTransformPoint(floe.transform.position);
            Shot(name, p + V(1.6f, 1.7f, -4.2f), p + V(0f, .35f, 0f), 45f);
        }

        static IEnumerator Snow()
        {
            var snow = placed.GetComponentInChildren<RoyalIcePondSnow>();
            Check("snow made", snow != null, snow != null ? RoyalIcePondSnow.Count.ToString("N0") + " grains before the plough, " + RoyalIcePondSnow.Grains.ToString("N0") + " on the floor" : "no RoyalIcePondSnow");
            if (snow == null) yield break;
            var online = ObstacleClock.SceneOffset;
            ObstacleClock.UseOnlineSize(true);
            var w = Wait(4.2f); while (w.MoveNext()) yield return null;
            // the cart on the south side, coming to the west (-90 deg)
            for (int i = 0; i < 400 && Mathf.Abs(Mathf.DeltaAngle(T.SnowAngle(ObstacleClock.Now), -84f)) > 1f; i++) yield return null;
            Vector3 mid = V(T.C.x, 0f, T.C.y);
            float a = T.SnowAngle(ObstacleClock.Now);
            var cart = mid + T.Dir(a) * T.SnowR + Vector3.up * 3.6f;
            var on = V(Mathf.Sin(a * Mathf.Deg2Rad), 0f, -Mathf.Cos(a * Mathf.Deg2Rad));
            Shot("snow_a_whole", mid + V(-7f, 7.2f, -14f), mid + V(0f, 3.6f, 0f), 50f);
            Shot("snow_b_plough", cart + on * 3.6f + T.Dir(a) * 2.2f + Vector3.up * 1.7f, cart + on * .4f + T.Dir(a) * .4f + Vector3.down * .2f, 50f);
            Shot("snow_c_eave", mid + T.Dir(a + 14f) * 10.5f + Vector3.up * 2.4f, mid + T.Dir(a + 5f) * 5f + Vector3.up * 2.4f, 50f);
            Shot("snow_d_below", mid + T.Dir(a + 4f) * 11f + Vector3.up * 1.6f, mid + T.Dir(a + 2f) * 4.6f + Vector3.up * 3.1f, 60f);
            Shot("snow_e_behind", cart - on * 3.4f + Vector3.up * 2.1f, cart + Vector3.down * .3f, 55f);
            Shot("snow_f_top", mid + V(0f, 16f, -5f), mid + V(0f, 3f, 0f), 48f);
            var n = snow.Measure();
            Check("snow goes over the eave where it knocks", n.ploughed > 15000 && n.inTime > n.overEave * .7f,
                  "ploughed " + n.ploughed + ", powder " + n.powder + "; past the eave at climbing height " + n.overEave + ", of them in the knocking sector " + n.inTime);
            Check("nothing falls from above, all of it a picture", snow.GetComponentsInChildren<Collider>(true).Length == 0 && n.highest < T.PavCrownTop + 2f, "highest grain " + F(n.highest) + " m over the ice (the roof's crown " + F(T.PavCrownTop) + "), no colliders");
            // what drawing it takes, from behind someone on the roof (the best of three turns each) and from the floes
            var drawn = snow.GetComponentsInChildren<Renderer>();
            foreach (var (from, eye, to) in new[] { ("on the roof", mid + V(-5.6f, 5.4f, -3.4f), mid + V(0f, 3.6f, 0f)), ("from the floes", mid + V(-9f, 2.6f, -8f), mid + V(0f, 3f, 0f)) })
            {
                // with and without by turns, the middle of nine differences: the PC's own ups and downs fall out
                float Takes(IEnumerable<Renderer> what)
                {
                    var more = new List<float>();
                    for (int turn = 0; turn < 9; turn++)
                    {
                        float with = FrameTime(eye, to);
                        foreach (var r in what) r.forceRenderingOff = true;
                        more.Add(with - FrameTime(eye, to));
                        foreach (var r in what) r.forceRenderingOff = false;
                    }
                    more.Sort();
                    return more[more.Count / 2];
                }
                Log("      the pavilion's snow " + from + ": " + F(Takes(drawn)) + " ms of a frame of " + F(FrameTime(eye, to)) + " (1600 x 900)");
                if (from == "on the roof") foreach (var one in drawn) Log("        of it " + one.name + ": " + F(Takes(new[] { one })) + " ms");
            }
            Check("snow's cost", snow.Profile() < 2f, F(snow.Profile()) + " ms of the graphics card a frame (compute)");
            w = Wait(.12f); while (w.MoveNext()) yield return null;
            Shot("snow_c_eave_2", mid + T.Dir(a + 14f) * 10.5f + Vector3.up * 2.4f, mid + T.Dir(a + 5f) * 5f + Vector3.up * 2.4f, 50f);
            // someone walks and runs round it: footprints, that come back
            RoyalIcePondWorks.CheckEye = cam.transform;
            Vector3 OnRoof(float deg, float r) => mid + T.Dir(deg) * r + Vector3.up * T.PavRoofY(r);
            float start = T.SnowAngle(ObstacleClock.Now) - 130f;       // well before the cart, going the way it goes
            var pawn = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath), frame.TransformPoint(OnRoof(start, 2.3f) + Vector3.up * 1.1f), Quaternion.identity);
            var driver = pawn.GetComponentInChildren<ICharacterDriver>();
            var feet = driver as ILaunchable ?? pawn.GetComponentInChildren<ILaunchable>();
            driver.SetCommand(default);
            w = Wait(1f); while (w.MoveNext()) yield return null;
            int stepsBefore = snow.Steps;
            var path = new List<Vector3>();
            // the trail 1.1 m behind it, from the side and from above
            void Prints(string tag, Vector3 here)
            {
                var on = path.LastOrDefault(p => (p - here).magnitude > 1.1f);
                if (on == Vector3.zero) on = path[0];
                var o = V(on.x - mid.x, 0f, on.z - mid.z).normalized;
                Shot("snow_i_prints_" + tag, on + o * 1.5f + Vector3.up * 1.0f, on, 55f);
                Shot("snow_k_prints_" + tag + "_above", on + o * .5f + Vector3.up * 2.4f, on, 55f);
            }
            int walkShot = 0; float walked = 0f; var last = frame.InverseTransformPoint(feet.LaunchFrom); float at0 = Time.time;
            while (Time.time - at0 < 4f)
            {
                var here = frame.InverseTransformPoint(feet.LaunchFrom);
                var off = here - mid; off.y = 0f;
                walked += V(here.x - last.x, 0f, here.z - last.z).magnitude; last = here;
                path.Add(here);
                if (path.Count > 5 && Time.time - at0 > 1.9f && walkShot == 0) { walkShot = 1; Prints("walk", here); }
                float deg = Mathf.Atan2(off.z, off.x) * Mathf.Rad2Deg;
                var go = (mid + T.Dir(deg - 28f) * 2.35f - here); go.y = 0f;
                driver.SetCommand(new CharacterCommand { Move = frame.TransformDirection(go.normalized) * (Time.time - at0 < 2f ? .55f : 1f) });
                yield return null;
            }
            driver.SetCommand(default);
            float trod = snow.Trodden();
            Check("walking leaves footprints", snow.Steps - stepsBefore >= 6 && trod > .15f, (snow.Steps - stepsBefore) + " steps over " + F(walked) + " m, " + F(trod) + " m² pressed");
            var stood = frame.InverseTransformPoint(feet.LaunchFrom);
            Shot("snow_g_prints_top", stood + V(0f, 4.2f, -.6f), stood, 50f);
            var outw = V(stood.x - mid.x, 0f, stood.z - mid.z).normalized;
            Shot("snow_h_prints_game", stood + outw * 3.6f + Vector3.up * 2.1f, stood - outw * .6f, 55f);
            Prints("run", stood);
            Shot("snow_j_prints_whole", mid + V(0f, 11f, -4f), mid + V(0f, 3.8f, 0f), 45f);
            Object.Destroy(pawn);
            yield return null;
            w = Wait(12f); while (w.MoveNext()) yield return null;
            float later = snow.Trodden();
            w = Wait(9f); while (w.MoveNext()) yield return null;
            float gone = snow.Trodden();
            Check("the prints come back", later < trod && gone < .001f, F(trod) + " m² pressed, " + F(later) + " after 12 s, " + F(gone) + " after 21 s");
            ObstacleClock.SceneOffset = online;
        }

        // ------------------------------------------------------------------ the ice house's avalanche

        static Vector3 Roof(float s, float r, float over) => T.P(r, T.VaultA0 + T.Deg(s), RoofAvalanche.Floor(r) + over);

        static IEnumerator Until(int lane, float u)
        {
            for (int i = 0; i < 600; i++)
            {
                float left = (float)T.Mod(u - T.SlideSince(ObstacleClock.Now, lane), T.SlideCycle);
                if (left < 1.01f / 60f || left > T.SlideCycle - .001f) break;
                yield return null;
            }
        }

        static IEnumerator Slide()
        {
            var slide = placed.GetComponentInChildren<RoyalIcePondSlide>();
            var judge = placed.GetComponentInChildren<RoofAvalanche>();
            Check("avalanche made", slide != null && judge != null, slide != null ? RoyalIcePondSlide.Count.ToString("N0") + " grains" : "no RoyalIcePondSlide");
            Check("the straw mats are gone", !placed.GetComponentsInChildren<Transform>(true).Any(t => t.name.ToLowerInvariant().Contains("straw mat") || t.name.StartsWith("ip_z3_mat")), "nothing named after them");
            if (slide == null || judge == null) yield break;
            double sceneOffset = ObstacleClock.SceneOffset;
            // the roof is whole: a floor under every half metre of it
            int holes = 0, looked = 0;
            for (float s = .3f; s < T.Field; s += .5f)
                for (float r = T.StripR0 + .3f; r < T.StripR1 - .2f; r += .5f)
                {
                    looked++;
                    if (!Physics.Raycast(frame.TransformPoint(Roof(s, r, .6f)), Vector3.down, out var hit, .9f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(hit.distance - .58f) > .1f) holes++;
                }
            Check("the roof is whole", holes == 0, holes + " holes of " + looked + " places");
            foreach (string mode in new[] { "offline", "online" })
            {
                if (mode == "offline") ObstacleClock.SceneOffset = 0.0; else ObstacleClock.UseOnlineSize(true);
                // one pawn in the lane, one where it stays clear
                Phase(T.SlideCycle - 1.6 + T.SlideShift[0], T.SlideCycle);
                yield return null;
                var spots = new[] { Roof(4f, 46.5f, 1.2f), Roof((T.SlideS1[0] + T.SlideS0[1]) * .5f, 46.5f, 1.2f) };
                var pawns = spots.Select(p => Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath), frame.TransformPoint(p), Quaternion.identity)).ToArray();
                var feet = new ILaunchable[2];
                for (int i = 0; i < 2; i++)
                {
                    var driver = pawns[i].GetComponentInChildren<ICharacterDriver>();
                    feet[i] = driver as ILaunchable ?? pawns[i].GetComponentInChildren<ILaunchable>();
                    if (driver is ITeamAssignable member) member.AssignTeam(0);
                    driver.SetCommand(default);
                }
                int had = judge.Caught;
                float hitAt = -1f, offAt = -1f, lowest = 99f, moved = 0f;
                bool shot = false;
                Vector3 stood = Vector3.zero;
                for (int i = 0; i < 280; i++)
                {
                    float u = T.SlideSince(ObstacleClock.Now, 0);
                    var a = frame.InverseTransformPoint(feet[0].LaunchFrom); var b = frame.InverseTransformPoint(feet[1].LaunchFrom);
                    if (i == 80) stood = b;
                    if (i > 80) moved = Mathf.Max(moved, Vector3.Distance(b, stood));
                    if (hitAt < 0f && judge.Caught > had) hitAt = u;
                    if (offAt < 0f && hitAt >= 0f && a.y < T.VaultY - 1f) { offAt = u; }
                    if (mode == "offline" && hitAt >= 0f && !shot && u > hitAt + .22f) { shot = true; Shot("slide_p_carried", Roof(9.2f, 45.2f, 2.3f), Roof(3.5f, 45f, .4f), 55f); }
                    if (hitAt >= 0f) lowest = Mathf.Min(lowest, a.y);
                    if (offAt >= 0f && u > offAt + 1.2f && u < 7f) break;
                    yield return null;
                }
                Check("carried off " + mode, judge.Caught == had + 1 && hitAt > .5f && hitAt < 1.4f && offAt > 0f && moved < .25f,
                      "clock " + F(ObstacleClock.Now) + ": caught " + (judge.Caught - had) + " at u " + F(hitAt) + " s, off the roof at " + F(offAt) + " s, lowest " + F(lowest) + " m; the one in the clear middle moved " + F(moved) + " m");
                foreach (var p in pawns) Object.Destroy(p);
            }
            // the pictures, on the online clock's size
            var w = Until(0, 7.4f); while (w.MoveNext()) yield return null;
            void Views(string tag, params int[] which)
            {
                foreach (int k in which)
                    switch (k)
                    {
                        case 0: Shot("slide_" + tag + "_walk", Roof(-3.2f, 45.6f, 2.9f), Roof(8f, 47.2f, .6f), 60f); break;
                        case 1: Shot("slide_" + tag + "_pond", T.P(25f, 31f, 5.5f), Roof(5f, 46f, -1f), 55f); break;
                        case 2: Shot("slide_" + tag + "_whole", T.P(30f, 66f, 12f), Roof(6f, 45f, -1.5f), 55f); break;
                        case 3: Shot("slide_" + tag + "_wait", Roof(9.6f, 44.6f, 2.0f), Roof(3.4f, 49f, .7f), 62f); break;
                        case 4: Shot("slide_" + tag + "_water", T.P(27f, 28f, 1.4f), T.P(37f, 38f, 1.8f), 55f); break;
                    }
            }
            Views("1_cracks", 0, 3);
            foreach (var (u, tag, which) in new[] { (.42f, "2_goes", new[] { 0, 3 }), (.85f, "3_roof", new[] { 0, 1, 3 }), (1.35f, "4_edge", new[] { 0, 1, 2, 3 }),
                                                    (1.95f, "5_falls", new[] { 0, 1, 2 }), (2.7f, "6_water", new[] { 1, 2, 4 }), (3.4f, "7_after", new[] { 1, 2, 4 }), (5f, "8_back", new[] { 0, 2 }) })
            {
                w = Until(0, u); while (w.MoveNext()) yield return null;
                Views(tag, which);
                if (tag == "3_roof")
                {
                    var n = slide.Measure(0);
                    Check("the drawn snow is the snow that carries", n.inBand > n.onRoof * .72f && n.toe > T.SlideToeR(T.SlideSince(ObstacleClock.Now, 0)) - 1.1f,
                          "moving cells " + n.onRoof + ", in the carrying band " + n.inBand + ", deepest " + F(n.deepest) + " m, drawn r " + F(n.toe) + " - " + F(n.tail) + ", band " + F(T.SlideToeR(u)) + " - " + F(T.SlideTailR(u))
                          + "; grains " + n.grains + ", lumps " + n.lumps + ", powder " + n.powder);
                    int lives = n.grains + n.lumps + n.powder + n.afloat, drawn = slide.Drawn();
                    Check("every living grain is drawn, no other", drawn == lives && lives > 50000, drawn + " drawn of " + lives + " living (" + RoyalIcePondSlide.Count.ToString("N0") + " in all)");
                }
                if (tag == "4_edge" || tag == "5_falls")
                {
                    // what it takes from where it is widest, someone waiting beside it: with and without by turns, the middle of five
                    Vector3 eye = Roof(9.6f, 44.6f, 2f), to = Roof(3.4f, 49f, .7f);
                    var skin = slide.GetComponentsInChildren<Renderer>();
                    float Takes(Action<bool> off)
                    {
                        var more = new List<float>();
                        for (int turn = 0; turn < 5; turn++) { float with = FrameTime(eye, to); off(true); more.Add(with - FrameTime(eye, to)); off(false); }
                        more.Sort();
                        return more[2];
                    }
                    Log("      drawing it at " + F(u) + " s, 1600 x 900 from beside it: grains " + F(Takes(x => RoyalIcePondSlide.GrainsOff = x)) + " ms, snow " + F(Takes(x => { foreach (var r in skin) r.forceRenderingOff = x; })) + " ms of a frame of " + F(FrameTime(eye, to)));
                }
            }
            float cost = slide.Profile();
            Check("avalanche's cost", cost < 2f, F(cost) + " ms of the graphics card a frame (compute)");
            ObstacleClock.SceneOffset = sceneOffset;
        }

        // ------------------------------------------------------------------ the smaller works

        static IEnumerator UntilOf(double at, double cycle)
        {
            for (int i = 0; i < 700; i++)
            {
                double left = T.Mod(at - ObstacleClock.Now, cycle);
                if (left < 1.01 / 60.0 || left > cycle - .001) break;
                yield return null;
            }
        }

        // the solved water keeps its volume: nothing may go through a wall (a closed pond, the floes, the saws and the
        // paddles at work in it). The level's drift is the volume's over the open water.
        const float PondSeconds = 60f, MostDrift = .1f;   // m^3 a minute (0.02 mm of level)
        static IEnumerator Pond()
        {
            var water = placed.GetComponentInChildren<RoyalIcePondWater>();
            Check("the pond's water is solved", water != null && water.Ready, water != null ? water.WetCells + " cells" : "none");
            if (water == null) yield break;
            float cell = RoyalIcePondWater.Size / RoyalIcePondWater.Cells, area = water.WetCells * cell * cell;
            float first = water.Measure().volume, last = first, simulated = water.SimulatedSeconds;
            int reseats = water.Reseats;
            for (int i = 1; i <= 6; i++)
            {
                var w = Wait(PondSeconds / 6f); while (w.MoveNext()) yield return null;
                var n = water.Measure();
                last = n.volume;
                Log("      " + F(water.SimulatedSeconds - simulated) + " s of water: " + F(last - first) + " m3, highest wave " + F(n.highest * 100f) + " cm, mean flow " + F(n.speed * 100f) + " cm/s, fastest " + F(n.fastest * 100f) + " cm/s");
            }
            Check("the pond keeps its water", Mathf.Abs(last - first) < MostDrift, F(last - first) + " m3 in " + F(water.SimulatedSeconds - simulated) + " s = " + F((last - first) / area * 1000f) + " mm of level over " + F(area) + " m2, reseats " + (water.Reseats - reseats));
        }

        static IEnumerator Works()
        {
            var works = placed.GetComponentInChildren<RoyalIcePondWorks>();
            var bridge = placed.GetComponentInChildren<GlazeBridge>();
            Check("smaller works made", works != null && works.Flags == 3 && works.GlazeDrawn, works != null ? works.Flags + " flags, glaze " + works.GlazeDrawn : "none");
            if (works == null) yield break;
            Check("the grey patches are gone", !placed.GetComponentsInChildren<Renderer>().Any(r => r.enabled && r.name == "IP glaze"), "no 'IP glaze' drawn");
            RoyalIcePondWorks.CheckEye = cam.transform;
            double sceneOffset = ObstacleClock.SceneOffset;
            ObstacleClock.UseOnlineSize(true);
            Vector3 Deck(float x, float y, float d) => frame.InverseTransformPoint(bridge.transform.TransformPoint(new Vector3(x, bridge.Rise * (T.GlazeLen - d) / T.GlazeLen + y, T.GlazeLen - d)));
            void Bridge(string tag)
            {
                Shot("works_glaze_" + tag, Deck(-1.3f, 2.1f, 10.4f), Deck(.4f, .2f, 4f), 60f);
                Shot("works_glaze_" + tag + "_near", Deck(-.9f, 1.3f, 7.4f), Deck(.2f, 0f, 4.4f), 55f);
                Shot("works_glaze_" + tag + "_side", Deck(-8f, 1.6f, 8f), Deck(0f, -.4f, 4f), 50f);
            }
            // 12-25, the user: "얼음은 오른쪽 모래는 왼쪽에 배치해주고 얼음이 나오는 구멍 모래가 덮히는 연출 디테일 살려서"
            Vector3 iceAt = bridge.transform.InverseTransformPoint(bridge.SprayCart.position), sandAt = bridge.transform.InverseTransformPoint(bridge.SandCart.position);
            Check("the ice cart runs on the right of the bridge, the sand cart on the left", iceAt.x > T.BridgeW * .5f && sandAt.x < -T.BridgeW * .5f, "x " + F(iceAt.x) + " and " + F(sandAt.x) + " m");
            string[] moving = { "ip_z3_ice_flap (model)", "ip_z3_sand_hopper (model)", "ip_z3_sand_gate (model)", "ip_z3_sand_load (model)", "ip_z3_sand_disc (model)" };
            var hung = bridge.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToArray();
            Check("the carts' moving parts hang on them", moving.All(m => hung.Contains(m)), string.Join(", ", moving.Where(m => !hung.Contains(m)).DefaultIfEmpty("all five")));
            // the mouth and the chute from the deck, close: `d` = the cart's metres under the crown then
            void Mouth(string tag, float d)
            {
                Shot("works_mouth_" + tag, Deck(.35f, .95f, d + 1.7f), Deck(2.1f, .45f, d + .05f), 50f);
                Shot("works_mouth_" + tag + "_front", Deck(-.6f, .55f, d + .55f), Deck(2.3f, .55f, d + .05f), 42f);
            }
            void Chute(string tag, float d)
            {
                Shot("works_chute_" + tag, Deck(-.35f, 1.1f, d + 1.7f), Deck(-2.2f, .42f, d + .05f), 50f);
                Shot("works_chute_" + tag + "_front", Deck(.7f, .7f, d + .6f), Deck(-2.3f, .5f, d + .05f), 42f);
            }
            foreach (var (u, tag, ice, sandy) in new[] { (.06, "0_opens", true, false), (.50, "1_pours", true, false), (1.02, "2_pours", true, false), (1.75, "3_shut", true, false),
                                                         (3.45, "4_ready", false, true), (3.72, "5_tips", false, true), (4.20, "6_strews", false, true), (4.65, "7_strews", false, true), (8.75, "8_ready", true, false) })
            {
                var w = UntilOf(u, T.GlazeCycle); while (w.MoveNext()) yield return null;
                if (ice) Mouth(tag, T.CartAt(u, T.SheetV));
                if (sandy) Chute(tag, T.CartAt(T.Mod(u - T.GlazeHold, T.GlazeCycle), T.SandV));
                if (tag == "2_pours" || tag == "6_strews") Check("the pour is drawn while the cart runs (" + tag + ")", works.PourMade && works.PourDrawn, "u " + F((float)u));
            }
            foreach (var (u, tag) in new[] { (.75, "1_wave"), (1.55, "2_freezes"), (3.3, "3_ice"), (3.9, "4_breaks0"), (4.35, "4_breaks"), (4.75, "5_thrown"), (5.4, "5_thrown2"), (7.5, "6_sand") })
            {
                var w = UntilOf(u, T.GlazeCycle); while (w.MoveNext()) yield return null;
                Bridge(tag);
                if (tag == "1_wave" || tag == "4_breaks")
                    Log("      the pour alone (" + tag + "): " + F(DrawCost(bridge.GetComponentsInChildren<Renderer>().Where(r => r.name == "IP glaze (slush and sand from the carts)").ToArray(), Deck(-1.3f, 2.1f, 10.4f), Deck(.4f, .2f, 4f))) + " ms");
                if (tag == "4_breaks") Log("      grains alive " + works.LiveBits() + "; drawing them and the glaze " + F(DrawCost(works.GetComponentsInChildren<Renderer>().Concat(bridge.GetComponentsInChildren<Renderer>().Where(r => r.name.StartsWith("IP glaze ("))).ToArray(), Deck(-1.3f, 2.1f, 10.4f), Deck(.4f, .2f, 4f))) + " ms");
            }
            // the judgment is what is drawn: a pawn is washed down by the wave and slid by the ice, not on the sand - both clocks
            foreach (string mode in new[] { "offline", "online" })
            {
                if (mode == "offline") ObstacleClock.SceneOffset = 0.0; else ObstacleClock.UseOnlineSize(true);
                Phase(T.GlazeCycle - 2.2, T.GlazeCycle);
                yield return null;
                var one = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath), frame.TransformPoint(Deck(0f, 1.1f, 2.5f)), Quaternion.identity);
                var body = one.GetComponentInChildren<ICharacterDriver>(); body.SetCommand(default);
                var stands = body as ILaunchable ?? one.GetComponentInChildren<ILaunchable>();
                float Down() => T.GlazeLen - bridge.transform.InverseTransformPoint(stands.LaunchFrom).z;
                float onSand0 = 0f, onSand1 = 0f, afterWave = 0f, end = 0f;
                for (int i = 0; i < 330; i++)
                {
                    double u = T.Mod(ObstacleClock.Now, T.GlazeCycle);
                    if (i == 90) onSand0 = Down();
                    if (u > T.GlazeCycle - .1) onSand1 = Down();
                    if (u < 1.0) afterWave = Down();
                    if (u < 3.0) end = Down();
                    if (mode == "online" && i > 90 && u > .62 && u < .64) Shot("works_glaze_pawn", Deck(-3.2f, 1.6f, 6.4f), Deck(0f, .4f, 3f), 50f);
                    yield return null;
                }
                Check("the wave washes a pawn down, sand holds it, " + mode, Mathf.Abs(onSand1 - onSand0) < .15f && afterWave > onSand1 + .25f && end > afterWave + .1f,
                      "clock " + F(ObstacleClock.Now) + ": below the crown " + F(onSand0) + " - " + F(onSand1) + " m on the sand, " + F(afterWave) + " m after the wave, " + F(end) + " m after 3 s");
                Object.Destroy(one);
                // jumped at the right moment the wave runs under it
                Phase(T.GlazeCycle - 1.0, T.GlazeCycle);
                yield return null;
                one = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath), frame.TransformPoint(Deck(0f, 1.1f, 2.5f)), Quaternion.identity);
                body = one.GetComponentInChildren<ICharacterDriver>(); body.SetCommand(default);
                stands = body as ILaunchable ?? one.GetComponentInChildren<ILaunchable>();
                int waves = bridge.Waves; float top = 0f, rest = 0f; bool jumped = false; double over = 0, under = 0;
                for (int i = 0; i < 140; i++)
                {
                    double u = T.Mod(ObstacleClock.Now, T.GlazeCycle);
                    var sole = bridge.transform.InverseTransformPoint(stands.LaunchFrom);
                    float high = sole.y - bridge.Rise * sole.z / T.GlazeLen;
                    if (!jumped) rest = high;
                    top = Mathf.Max(top, high);
                    if (!jumped && u > .22 && u < 1.0) { jumped = true; body.SetCommand(new CharacterCommand { Jump = true }); }
                    else body.SetCommand(default);
                    if (jumped && high > T.WaveTop) { if (over == 0) over = u; under = u; }
                    yield return null;
                }
                Check("a jump clears the wave, " + mode, jumped && bridge.Waves == waves,
                      "feet " + F(rest) + " m over the deck standing, " + F(top) + " m at the top; over the wave's height from " + F(over) + " to " + F(under) + " s; shoves " + (bridge.Waves - waves));
                Object.Destroy(one);
            }
            ObstacleClock.UseOnlineSize(true);
            Shot("works_carousel", new Vector3(T.K.x + 9f, 3.2f, T.K.y - 8f), new Vector3(T.K.x, 1.6f, T.K.y), 60f);
            Shot("works_mill", new Vector3(T.Windmill.x + 13f, 5.5f, T.Windmill.z - 6f), new Vector3(T.Windmill.x + 1.8f, 6.8f, T.Windmill.z), 60f);
            foreach (var r in placed.GetComponentsInChildren<Renderer>())
                if (r.name.EndsWith("(cloth)"))
                {
                    var at = frame.InverseTransformPoint(r.transform.position);
                    var x = frame.InverseTransformDirection(r.transform.right); var z = frame.InverseTransformDirection(r.transform.forward);
                    string tag = r.name.Contains("mast") ? "mast" : r.name.Contains("gate") ? "gate" : "tower";
                    Shot("works_flag_" + tag, at + x * 1.2f - z * 3.6f - Vector3.up * 1f, at + x * 1f - Vector3.up * .1f, 45f);
                }
            cam.transform.position = frame.TransformPoint(T.P(33f, 200f, 1.7f));
            for (int i = 0; i < 100; i++) yield return null;
            Shot("works_smoke", T.P(33f, 200f, 1.7f), T.P(27f, 170f, .3f), 60f);
            // a pawn down the sled run and out over the ice
            var gate = T.Gate; var foot = T.ChuteFoot; var way = (foot - gate).normalized;
            var pawn = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath), frame.TransformPoint(gate + way * 3f + Vector3.up * 1.4f), Quaternion.LookRotation(frame.TransformDirection(new Vector3(way.x, 0f, way.z))));
            var driver = pawn.GetComponentInChildren<ICharacterDriver>();
            if (driver is ITeamAssignable member) member.AssignTeam(0);
            driver.SetCommand(default);
            var feet = driver as ILaunchable ?? pawn.GetComponentInChildren<ILaunchable>();
            int had = works.Shaved; float fastest = 0f; bool a1 = false, a2 = false; Vector3 was = feet.LaunchFrom;
            var bodies = pawn.GetComponentsInChildren<Rigidbody>().Where(b => !b.isKinematic).ToArray();
            for (int i = 0; i < 260; i++)
            {
                // (shoved down the run as the sled hill's gate shoves runners; it needs a second to be noticed)
                if (i == 65) foreach (var b in bodies) b.linearVelocity = frame.TransformDirection(way) * 7f;
                if (i > 65 && i < 200 && frame.InverseTransformPoint(feet.LaunchFrom).y > .4f)
                    foreach (var b in bodies) if (Vector3.Dot(b.linearVelocity, frame.TransformDirection(way)) < 7f) b.linearVelocity += frame.TransformDirection(way) * .5f;
                yield return null;
                var p = feet.LaunchFrom; float v = (p - was).magnitude * 60f; was = p; if (v < 30f) fastest = Mathf.Max(fastest, v);
                var here = frame.InverseTransformPoint(p);
                if (!a1 && works.Shaved > had + 60 && here.z > 24f) { a1 = true; Shot("works_chute", here + new Vector3(2.2f, 1.2f, 3.2f), here + Vector3.up * .5f, 50f); }
                if (a1 && !a2 && here.y < .25f) { a2 = true; Shot("works_ice", here + new Vector3(2.2f, 1.0f, 3.0f), here + Vector3.up * .5f, 50f); }
                if (a2 && i > 200) break;
            }
            Check("sliding shaves the ice", works.Shaved > had + 60, (works.Shaved - had) + " grains, fastest " + F(fastest) + " m/s, last at " + frame.InverseTransformPoint(was));
            Object.Destroy(pawn);
            yield return null;
            int landings = works.Landings;
            pawn = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath), frame.TransformPoint(T.P(28f, 252f, 3.4f)), Quaternion.identity);
            pawn.GetComponentInChildren<ICharacterDriver>().SetCommand(default);
            // (the works look for new characters once a second)
            for (int i = 0; i < 130 && works.Landings == landings; i++) yield return null;
            if (works.Landings == landings)
            {
                foreach (var body in pawn.GetComponentsInChildren<Rigidbody>()) if (!body.isKinematic) body.linearVelocity = Vector3.up * 6.5f;
                for (int i = 0; i < 130 && works.Landings == landings; i++) yield return null;
            }
            for (int i = 0; i < 8; i++) yield return null;
            Shot("works_landing", T.P(28f, 252f, .8f) + new Vector3(1.6f, 0f, 1.9f), T.P(28f, 252f, .4f), 50f);
            Check("a landing bursts", works.Landings > landings, (works.Landings - landings) + " landings");
            Object.Destroy(pawn);
            ObstacleClock.SceneOffset = sceneOffset;
        }

        // Milliseconds these renderers add to a frame seen from `eye` (12 frames with, 12 without, waited for).
        static float DrawCost(Renderer[] what, Vector3 eye, Vector3 target)
        {
            float with = FrameTime(eye, target);
            var on = what.Where(r => r.enabled).ToArray();
            foreach (var r in on) r.enabled = false;
            float without = FrameTime(eye, target);
            foreach (var r in on) r.enabled = true;
            return with - without;
        }

        // Milliseconds of a frame seen from `eye`: the best of 12, waited for.
        static float FrameTime(Vector3 eye, Vector3 target)
        {
            cam.transform.position = frame.TransformPoint(eye);
            cam.transform.rotation = Quaternion.LookRotation(frame.TransformPoint(target) - frame.TransformPoint(eye), Vector3.up);
            var texture = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            var one = new Texture2D(1, 1, TextureFormat.RGB24, false);
            var request = new RenderPipeline.StandardRequest { destination = texture };
            float Run()
            {
                float best = float.MaxValue;
                for (int k = 0; k < 13; k++)
                {
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
                    RenderTexture.active = texture;
                    one.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                    RenderTexture.active = null;
                    if (k > 0) best = Mathf.Min(best, (float)clock.Elapsed.TotalMilliseconds);
                }
                return best;
            }
            float took = Run();
            texture.Release();
            Object.DestroyImmediate(texture);
            Object.DestroyImmediate(one);
            return took;
        }

        // `measure`: the last picture's brightness (0 to 255) and how much of it is burnt white (0 to 1)
        static bool measure;
        static float mean, white;

        static void Shot(string name, Vector3 eye, Vector3 target, float fieldOfView)
        {
            const int width = 1600, height = 900;
            cam.transform.position = frame.TransformPoint(eye);
            cam.transform.rotation = Quaternion.LookRotation(frame.TransformPoint(target) - frame.TransformPoint(eye), Vector3.up);
            cam.fieldOfView = fieldOfView;
            cam.aspect = (float)width / height;
            var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var before = RenderTexture.active;
            texture.Create();
            var request = new RenderPipeline.StandardRequest { destination = texture };
            if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
            else { cam.targetTexture = texture; cam.Render(); cam.targetTexture = null; }
            RenderTexture.active = texture;
            var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
            picture.Apply();
            if (measure)
            {
                double sum = 0; int burnt = 0;
                var dots = picture.GetPixels32();
                foreach (var d in dots)
                {
                    sum += .2126 * d.r + .7152 * d.g + .0722 * d.b;
                    if (d.r >= 250 && d.g >= 250 && d.b >= 250) burnt++;
                }
                mean = (float)(sum / dots.Length);
                white = (float)burnt / dots.Length;
            }
            File.WriteAllBytes(Path.Combine(Folder, name + ".jpg"), picture.EncodeToJPG(92));
            RenderTexture.active = before;
            Object.DestroyImmediate(picture);
            texture.Release();
            Object.DestroyImmediate(texture);
        }
    }
}

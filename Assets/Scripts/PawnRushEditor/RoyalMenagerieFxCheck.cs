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
using T = ChessFight.PawnRush.RoyalMenagerieTimes;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1121 12-27: the royal menagerie's effects in Play on a copy of the project (Tools/Run-RoyalMenagerieFx.ps1), in the course
    // test's scene for the game's light, real pawns: the crabs' beach (its sand, the prints of crabs and pawns, what they throw
    // up), the elephants' and the crocodiles' warnings beside the flat rings they replace (the same instant drawn both ways), the
    // kangaroos, giraffes and orangutans. Numbers and pictures in <copy>/Logs/RoyalMenagerieFx. The frames are a 60th of a
    // second each whatever they take. Not people, not Steam.
    [InitializeOnLoad]
    public static partial class RoyalMenagerieFxCheck
    {
        const string Active = "ChessFight.R1121.Fx", Bad = "ChessFight.R1121.FxBad", Exit = "ChessFight.R1121.FxExit";
        const string Section = "Assets/Prefabs/PawnRushSections/Early_1-7_RoyalMenagerie.prefab", PawnPath = "Assets/Prefabs/RagdollPawn.prefab";
        const string LightScene = "Assets/Scenes/PawnRush_Courses.unity", Shaders = "Assets/Resources/RoyalMenagerie/Fx";
        const double Limit = 540.0;
        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/RoyalMenagerieFx"));

        static readonly List<string> errors = new List<string>();
        static int failed, lastFrame, most;
        static double began;
        static IEnumerator script;
        static Transform frame;
        static Camera cam;
        static GameObject placed;
        static RoyalMenagerieFx fx;
        static RoyalMenagerieSand sand;

        static RoyalMenagerieFxCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(Exit, false) && !EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.delayCall += Finish;
        }

        static bool Has(string arg) => Array.IndexOf(Environment.GetCommandLineArgs(), arg) >= 0;
        static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        static void Log(string line)
        {
            File.AppendAllText(Path.Combine(Folder, "effects.txt"), line + "\n");
            Debug.Log("[MenagerieFx] " + line);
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
            File.WriteAllText(Path.Combine(Folder, "effects.txt"), "R1121 menagerie effects in Play, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "\n");
            int bad = 0;
            void Told(string what, IEnumerable<ShaderMessage> all)
            {
                foreach (var m in all)
                    if (m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) { bad++; Log("      " + what + ": " + m.message + " (" + Path.GetFileName(m.file) + ":" + m.line + ")"); }
            }
            foreach (var path in Directory.GetFiles(Shaders, "*.shader")) { var s = AssetDatabase.LoadAssetAtPath<Shader>(path.Replace('\\', '/')); Told(s.name, ShaderUtil.GetShaderMessages(s)); }
            foreach (var path in Directory.GetFiles(Shaders, "*.compute")) { var c = AssetDatabase.LoadAssetAtPath<ComputeShader>(path.Replace('\\', '/')); Told(c.name, ShaderUtil.GetComputeShaderMessages(c)); }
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
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception || type == LogType.Warning && text != null && (text.StartsWith("[Obstacle]") || text.StartsWith("[왕실 동물원")))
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
                if (fx != null) most = Mathf.Max(most, fx.Alive);
                more = script.MoveNext();
            }
            catch (Exception e) { Check("run", false, e.ToString()); }
            if (more) return;
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            Log("      particles alive at most (without the beach's): " + most);
            Check("no errors", errors.Count == 0, errors.Count == 0 ? "none" : errors.Count + ":\n" + string.Join("\n", errors.Take(8)));
            Log("took " + F(EditorApplication.timeSinceStartup - began) + " s in Play, " + F(Time.timeAsDouble) + " s of the game");
            Time.captureDeltaTime = 0f;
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

        static IEnumerator Script()
        {
            Time.captureDeltaTime = 1f / 60f;
            CrabMotion.PoseUnseen = GiraffeMotion.PoseUnseen = CrocodileMotion.PoseUnseen = ElephantMotion.PoseUnseen = KangarooMotion.PoseUnseen = OrangutanMotion.PoseUnseen = true;
            if (Has("-rfOnlineClock")) ObstacleClock.UseOnlineSize(true);
            placed = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Section));
            frame = placed.GetComponentsInChildren<Transform>(true).First(t => t.name == RoyalMenagerieBuilder.FrameName);
            cam = new GameObject("effects check camera").AddComponent<Camera>();
            cam.nearClipPlane = .05f;
            cam.farClipPlane = 400f;
            cam.enabled = false;
            RoyalMenagerieFx.CheckEye = cam.transform;
            var other = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(c => c != cam && c.CompareTag("MainCamera"));
            if (other != null) { cam.clearFlags = other.clearFlags; cam.backgroundColor = other.backgroundColor; other.enabled = false; }
#if CF_URP
            var extra = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam);
            extra.renderPostProcessing = true;
            extra.requiresDepthTexture = extra.requiresColorTexture = true;
#endif
            for (int i = 0; i < 40; i++) yield return null;
            fx = placed.GetComponentInChildren<RoyalMenagerieFx>();
            sand = placed.GetComponentInChildren<RoyalMenagerieSand>();
            Check("made", fx != null && sand != null, (fx != null ? "effects" : "no effects") + ", " + (sand != null ? "sand, " + sand.Carpets + " carpets over the beach" : "no sand"));
            if (fx == null || sand == null) yield break;
            if (Has("-rfLight")) { var s = ZooLight(); while (s.MoveNext()) yield return null; RoyalMenagerieFx.CheckEye = null; yield break; }   // (RoyalMenagerieLightCheck.cs)
            if (Has("-rfSounds")) { var s = Sounds(); while (s.MoveNext()) yield return null; RoyalMenagerieFx.CheckEye = null; yield break; }   // (RoyalMenagerieSoundCheck.cs)
            bool all = !Has("-rfOnly");
            if (all || Has("-rfSand")) { var s = Beach(); while (s.MoveNext()) yield return null; }
            if (all || Has("-rfElephant")) { var s = Elephant(); while (s.MoveNext()) yield return null; }
            if (all || Has("-rfCroc")) { var s = Crocodile(); while (s.MoveNext()) yield return null; }
            if (all || Has("-rfRest")) { var s = Rest(); while (s.MoveNext()) yield return null; }
            RoyalMenagerieFx.CheckEye = null;
        }

        sealed class Pawn
        {
            public GameObject go;
            public ICharacterDriver driver;
            public ILaunchable one;
            public Vector3 Feet => frame.InverseTransformPoint(one.LaunchFrom);
        }

        static Pawn Place(Vector3 at, Vector3 faces)
        {
            var p = new Pawn { go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath), frame.TransformPoint(at + Vector3.up * .05f), Quaternion.LookRotation(frame.TransformDirection(faces), Vector3.up)) };
            p.driver = p.go.GetComponentInChildren<ICharacterDriver>();
            p.one = p.driver as ILaunchable ?? p.go.GetComponentInChildren<ILaunchable>();
            if (p.driver is ITeamAssignable member) member.AssignTeam(0);
            p.driver.SetCommand(default);
            return p;
        }

        static void Aim(Vector3 eye, Vector3 target, float fieldOfView)
        {
            cam.transform.position = frame.TransformPoint(eye);
            cam.transform.rotation = Quaternion.LookRotation(frame.TransformPoint(target) - frame.TransformPoint(eye), Vector3.up);
            cam.fieldOfView = fieldOfView;
        }

        // ------------------------------------------------------------------ ⑤ the beach

        static IEnumerator Beach()
        {
            Vector3 eye = T.P(28.6f, 45f, T.L2 + 2.3f), to = T.P(21f, 45.3f, T.L2 + .2f);
            Check("the sand is a picture only", sand.GetComponentsInChildren<Collider>(true).Length == 0, "no colliders");
            Aim(eye, to, 60f);
            var w = Wait(6f); while (w.MoveNext()) yield return null;
            var low = sand.FeetLow();
            Log("      crabs " + sand.Crabs + ", their feet's points at the lowest " + F(low.least) + " to " + F(low.most) + " m over the floor; the sand lies " + F(RoyalMenagerieSand.Lies) + " m");
            var trod = sand.Trodden();
            Check("the crabs leave prints", sand.CrabSteps > 40 && trod.pressed > .3f, sand.CrabSteps + " steps in 6 s, " + F(trod.pressed) + " m2 pressed, " + F(trod.heaped) + " m2 heaped, " + sand.Throws + " throws");
            void Both(string name)
            {
                Shot("sand_" + name);
                foreach (var r in sand.Drawn) r.forceRenderingOff = true;
                Shot("sand_" + name + "_before");
                foreach (var r in sand.Drawn) r.forceRenderingOff = false;
            }
            Both("game");
            Aim(T.P(27.6f, 41f, T.L2 + 1.5f), T.P(23.5f, 44f, T.L2 + .2f), 55f); yield return null; Both("low");
            Aim(T.P(24f, 45f, T.L2 + 11f), T.P(23.9f, 45.2f, T.L2), 70f); yield return null; Both("top");
            Aim(T.P(27.8f, 38f, T.L2 + 2f), T.P(22f, 37f, T.L2), 60f); yield return null; Both("edge");
            var crab = placed.GetComponentsInChildren<BeachCrab>().OrderBy(c => c.Index).ElementAt(1);
            Vector3 Crab() => frame.InverseTransformPoint(crab.transform.position);
            // close by its feet: six pictures a tenth of a second apart
            for (int k = 0; k < 6; k++)
            {
                Vector3 ahead = (T.P(26f, 45f) - T.P(23.5f, 45f)).normalized, beside = new Vector3(-ahead.z, 0f, ahead.x);
                Aim(Crab() + ahead * 1.1f + beside * 3.1f + Vector3.up * 1.15f, Crab() + beside * 1.25f + Vector3.up * .15f, 42f);
                for (int i = 0; i < 4; i++) yield return null;
                Shot("sand_crab_close_" + k);
            }
            // a pawn runs over it, away from the crabs
            var pawn = Place(T.P(26.7f, 52f, T.L2), T.P(26.7f, 45f) - T.P(26.7f, 52f));
            w = Wait(.8f); while (w.MoveNext()) yield return null;
            int before = sand.PawnSteps;
            for (int i = 0; i < 130; i++)
            {
                pawn.driver.SetCommand(new CharacterCommand { Move = Flat(frame.TransformDirection(T.P(26.7f, 38f) - pawn.Feet)).normalized });
                yield return null;
                if (i == 60 || i == 110) { Aim(pawn.Feet + new Vector3(2.2f, 1.6f, 1.6f), pawn.Feet + Vector3.up * .2f, 50f); yield return null; Shot("sand_pawn_" + i); }
            }
            pawn.driver.SetCommand(default);
            Aim(T.P(28.4f, 47f, T.L2 + 2.2f), T.P(26.6f, 44f, T.L2), 55f);
            for (int i = 0; i < 10; i++) yield return null;
            Shot("sand_pawn_trail");
            Check("a pawn leaves prints", sand.PawnSteps - before >= 6, (sand.PawnSteps - before) + " steps");
            Object.Destroy(pawn.go);
            // what it costs: the best of three turns each
            Aim(eye, to, 60f);
            yield return null;
            var costs = new Dictionary<string, float> { ["all"] = 99f, ["no grains"] = 99f, ["no sand at all"] = 99f };
            for (int turn = 0; turn < 3; turn++)
            {
                costs["all"] = Mathf.Min(costs["all"], FrameTime());
                sand.Drawn[1].forceRenderingOff = sand.Drawn[2].forceRenderingOff = true;
                costs["no grains"] = Mathf.Min(costs["no grains"], FrameTime());
                sand.Drawn[0].forceRenderingOff = true;
                costs["no sand at all"] = Mathf.Min(costs["no sand at all"], FrameTime());
                foreach (var r in sand.Drawn) r.forceRenderingOff = false;
            }
            Log("      drawn at 1600 x 900: " + string.Join(", ", costs.Select(c => c.Key + " " + F(c.Value) + " ms")));
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        // ------------------------------------------------------------------ the warnings

        static Renderer[] Fx() => frame.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("RM fx ") || r.name == "RM elephant's trunk shade" || r.name == "RM wet planks").ToArray();

        static IEnumerator Elephant()
        {
            var he = placed.GetComponentsInChildren<HuntingElephant>().First(e => e.Index == 3);
            Vector3 at = T.ElephantSpot(3) + new Vector3(-5f, 0f, 1.5f);
            var pawn = Place(at, Vector3.right);
            int warned = fx.Warned;
            var herd = placed.GetComponentsInChildren<HuntingElephant>();
            // from where no elephant stands between
            void Look()
            {
                Vector3 best = Vector3.zero;
                float most_ = -1f;
                for (int i = 0; i < 16; i++)
                {
                    float a = i / 16f * Mathf.PI * 2f, clear = 99f;
                    Vector3 from = pawn.Feet + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 4.4f;
                    foreach (var h in herd)
                        for (int k = 1; k <= 4; k++) clear = Mathf.Min(clear, Flat(h.At - Vector3.Lerp(pawn.Feet, from, k / 4f)).magnitude);
                    if (clear > most_) { most_ = clear; best = from; }
                }
                Aim(best + Vector3.up * 2.9f, pawn.Feet + Vector3.up * .4f, 58f);
            }
            void Both(string name)
            {
                Shot("elephant_" + name);
                Shot("elephant_" + name);      // twice: the Editor leaves a shader out of the first picture it is drawn in
                var mine = Fx();
                foreach (var r in mine) r.forceRenderingOff = true;
                he.RingElsewhere = false;
                he.PosePicture(he.Clock);
                Shot("elephant_" + name + "_before");
                he.RingElsewhere = true;
                he.PosePicture(he.Clock);
                foreach (var r in mine) r.forceRenderingOff = false;
            }
            var taken = new HashSet<string>();
            double until = Time.timeAsDouble + 25.0;
            HuntingElephant.Does Did() => he.Doing;
            float cost = -1f, without = -1f;
            while (Time.timeAsDouble < until && !taken.Contains("trumpet"))
            {
                Look();
                yield return null;
                float u = (float)(he.Clock - he.Since);
                bool First(string name, bool now) => now && taken.Add(name);
                if (First("follows", Did() == HuntingElephant.Does.Track && u > .37f)) Both("1_follows");      // (somebody near: it follows for T.NoticeT only)
                if (First("stops", Did() == HuntingElephant.Does.Lock && u > .12f)) Both("2_stops");
                if (First("breathes", Did() == HuntingElephant.Does.Lock && u > .27f))
                {
                    Both("3_breathes_in");
                    cost = FrameTime();
                    var mine = Fx(); foreach (var r in mine) r.forceRenderingOff = true;
                    without = FrameTime();
                    foreach (var r in mine) r.forceRenderingOff = false;
                    Aim(pawn.Feet + new Vector3(-1.2f, 5.6f, -1f), pawn.Feet, 55f); Shot("elephant_3_from_above");
                }
                if (First("about", Did() == HuntingElephant.Does.Lock && u > .4f)) Both("4_about_to_shut");
                if (First("shut", (Did() == HuntingElephant.Does.Hold || Did() == HuntingElephant.Does.Empty) && u > .1f)) Both("5_shut");
                if (First("trumpet", Did() == HuntingElephant.Does.Hold && u > T.LiftT + T.StareT + T.PullT + .7f))
                {
                    Aim(he.At + new Vector3(-7f, 3.6f, -5f), he.At + new Vector3(0f, 3.6f, 0f), 60f); Shot("elephant_6_trumpet");
                }
                if (Did() == HuntingElephant.Does.Empty && u > 1f) until = Math.Min(until, Time.timeAsDouble + .1);
            }
            Check("the elephant's warning", fx.Warned > warned && taken.Contains("about"), (fx.Warned - warned) + " drawn; pictures " + string.Join(", ", taken));
            Log("      the elephant's breath drawn at 1600 x 900: " + F(cost) + " ms, without " + F(without) + " ms");
            Object.Destroy(pawn.go);
            // walking: dust off its feet
            pawn = Place(T.ElephantSpot(3) + new Vector3(-6.6f, 0f, 1f), Vector3.right);
            until = Time.timeAsDouble + 12.0;
            HuntingElephant walker = null;
            float fastest = 0f;
            while (Time.timeAsDouble < until && walker == null) { yield return null; fastest = Mathf.Max(fastest, herd.Max(h => h.Speed)); walker = herd.FirstOrDefault(h => h.Speed > .5f); }
            for (int k = 0; k < 3 && walker != null; k++)
            {
                Vector3 beside = Quaternion.Euler(0f, walker.Yaw + 90f, 0f) * Vector3.forward;
                if (Flat(walker.At + beside * 6f).magnitude > Flat(walker.At - beside * 6f).magnitude) beside = -beside;
                Aim(walker.At + beside * 6f + Vector3.up * 1.5f, walker.At + Vector3.up * .9f, 60f);
                for (int i = 0; i < 14; i++) yield return null;
                Shot("elephant_7_walks_" + k);
            }
            Log("      an elephant walked: " + (walker != null) + ", the fastest " + F(fastest) + " m/s; they " + string.Join(", ", herd.Select(h => h.Doing.ToString())));
            Object.Destroy(pawn.go);
        }

        static IEnumerator Crocodile()
        {
            T.CrocReach(3, out float lo, out float hi);
            float side = T.CrocSide(3), along = Mathf.Lerp(lo, hi, 1f / 3f);
            Vector3 way = T.BridgeHeading(along), home = T.BridgeAt(along, side * (T.BridgeW * .5f - .65f));
            var pawn = Place(home, way);
            var crocs = placed.GetComponentsInChildren<BridgeCrocodile>();
            BridgeCrocodile by = null;
            int warned = fx.Warned;
            var taken = new HashSet<string>();
            double until = Time.timeAsDouble + 40.0, bit = double.NaN;
            Vector3 spot = home;
            void Both(string name)
            {
                Shot("crocodile_" + name);
                Shot("crocodile_" + name);
                var mine = Fx();
                foreach (var r in mine) r.forceRenderingOff = true;
                by.RingElsewhere = false;
                by.PosePicture(by.Clock);
                Shot("crocodile_" + name + "_before");
                by.RingElsewhere = true;
                by.PosePicture(by.Clock);
                foreach (var r in mine) r.forceRenderingOff = false;
            }
            while (Time.timeAsDouble < until)
            {
                if (by != null) spot = by.RingNow(by.Clock);
                Aim((by == null ? pawn.Feet : spot) - way * 3.2f + Vector3.up * 2.4f, (by == null ? pawn.Feet : spot) + way * .5f + Vector3.up * .15f, 55f);
                yield return null;
                if (by == null) by = crocs.FirstOrDefault(c => c.Doing == BridgeCrocodile.Does.Lock);
                if (by == null) continue;
                float u = (float)(by.Clock - by.Since);
                bool First(string name, bool now) => now && taken.Add(name);
                if (First("comes", by.Doing == BridgeCrocodile.Does.Lock && u > .12f)) Both("1_comes");
                if (First("stands", by.Doing == BridgeCrocodile.Does.Lock && u > .33f)) { Both("2_stands"); Log("      the ring " + F(by.RingNow(by.Clock).y - T.BridgeAt(along).y) + " m over the bridge as it rears"); }
                if (First("bites", by.Doing == BridgeCrocodile.Does.Bite && u > .08f)) Both("3_bites");
                if (double.IsNaN(bit) && by.Doing == BridgeCrocodile.Does.Recover) bit = Time.timeAsDouble;
                if (First("after", !double.IsNaN(bit) && Time.timeAsDouble > bit + .8)) Shot("crocodile_4_after");
                if (First("dries", !double.IsNaN(bit) && Time.timeAsDouble > bit + 3.5)) { Shot("crocodile_5_dries"); break; }
            }
            Check("the crocodile's warning", fx.Warned > warned && taken.Contains("stands") && taken.Contains("dries"), (fx.Warned - warned) + " drawn; pictures " + string.Join(", ", taken));
            Object.Destroy(pawn.go);
        }

        // ------------------------------------------------------------------ the kangaroos, the giraffes, the orangutans

        static IEnumerator Rest()
        {
            var roo = placed.GetComponentsInChildren<PouchKangaroo>().First(k => k.Index == 0);
            int landed = fx.Landed;
            foreach (float down in new[] { T.RooDownAt(0), 0f })
            {
                Vector3 at = KangarooTable.Stances[0].First(s => Mathf.Abs(s.Land - down) < .01f).At;
                float b = T.Bearing(at), r = T.Radius(at);
                for (int i = 0; i < 900; i++)
                {
                    Aim(T.P(b - 5.5f, r - 1.5f, at.y + 1.5f), at + Vector3.up * .8f, 60f);
                    yield return null;
                    float u = T.RooPhase(0, roo.Clock) - down;
                    if (u > .1f && u < .2f) break;
                }
                Shot("kangaroo_lands_" + (down > 0f ? "up" : "down"));
                for (int i = 0; i < 12; i++) yield return null;
                Shot("kangaroo_lands_" + (down > 0f ? "up" : "down") + "_later");
            }
            Check("the kangaroos' hops", fx.Landed > landed + 3, (fx.Landed - landed) + " landed or left");
            var giraffe = placed.GetComponentsInChildren<GiraffeMotion>().First(g => g.Index == 0);
            int thrown = fx.Thrown;
            Vector3 stand = frame.InverseTransformPoint(giraffe.Stand.position);
            for (int i = 0, k = 0; i < 1000 && k < 3; i++)
            {
                Vector3 mouth = frame.InverseTransformPoint(giraffe.MouthTip), off = Flat(mouth - stand).normalized;
                Aim(mouth + new Vector3(-off.z, 0f, off.x) * 2.6f + off * 1.6f + Vector3.up * 1.5f, mouth + Vector3.down * .25f, 50f);
                yield return null;
                float age = T.GirBiteAge(0, giraffe.Phase, giraffe.Pose.Cycle);
                if (k == 0 && age > .5f && age < .8f || k == 1 && giraffe.Phase > T.GirDown + .3f && giraffe.Phase < T.GirDown + 1f || k == 2 && giraffe.Pose.Chew > .9f && giraffe.Phase > T.GirDown + T.GirRise + 1.4f)
                    Shot("giraffe_" + new[] { "bites", "pulls", "chews" }[k++]);
            }
            Check("the giraffe's leaves", fx.Thrown > thrown, (fx.Thrown - thrown) + " leaves");
            var hand = placed.GetComponentsInChildren<OrangutanHand>().First(h => h.Orang == 0 && h.Hand == 1);
            landed = fx.Landed;
            var pawn = Place(hand.Home, Flat(T.P(0f, 0f) - hand.Home).normalized);
            bool laid = false;
            for (int i = 0; i < 1500 && !laid; i++)
            {
                Vector3 to = hand.Drop;
                Aim(to + Flat(hand.Home - to).normalized * 3.5f + Vector3.up * 1.8f, to + Vector3.up * .3f, 60f);
                bool was = hand.Judged;
                yield return null;
                laid = hand.Judged && !was;
            }
            for (int i = 0; i < 10; i++) yield return null;
            Shot("orangutan_lays_it_down");
            Log("      the orangutan's hand laid down: " + laid + ", riders " + hand.Riders);
            Object.Destroy(pawn.go);
        }

        // ------------------------------------------------------------------ pictures, as the camera stands

        static float FrameTime()
        {
            cam.aspect = 1600f / 900f;
            var texture = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            var one = new Texture2D(1, 1, TextureFormat.RGB24, false);
            var request = new RenderPipeline.StandardRequest { destination = texture };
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
            texture.Release();
            Object.DestroyImmediate(texture);
            Object.DestroyImmediate(one);
            return best;
        }

        static void Shot(string name)
        {
            const int width = 1600, height = 900;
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
            File.WriteAllBytes(Path.Combine(Folder, name + ".jpg"), picture.EncodeToJPG(92));
            RenderTexture.active = before;
            Object.DestroyImmediate(picture);
            texture.Release();
            Object.DestroyImmediate(texture);
        }
    }
}

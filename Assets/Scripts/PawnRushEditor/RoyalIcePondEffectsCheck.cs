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
    public static class RoyalIcePondEffectsCheck
    {
        const string Active = "ChessFight.R1120.Effects", Bad = "ChessFight.R1120.EffectsBad", Exit = "ChessFight.R1120.EffectsExit";
        const string Section = "Assets/Prefabs/PawnRushSections/Early_1-6_RoyalIcePond.prefab", PawnPath = "Assets/Prefabs/RagdollPawn.prefab";
        const string LightScene = "Assets/Scenes/PawnRush_Courses.unity";
        const double Limit = 420.0;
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
            bool saw = !Has("-ipOnly") || Has("-ipSaw"), floe = !Has("-ipOnly") || Has("-ipFloe"), snow = !Has("-ipOnly") || Has("-ipSnow"), slide = !Has("-ipOnly") || Has("-ipSlide"), works = !Has("-ipOnly") || Has("-ipWorks"), pond = !Has("-ipOnly") || Has("-ipWater");
            for (int i = 0; i < 30; i++) yield return null;
            var dressing = placed.GetComponentInChildren<RoyalIcePondDressing>();
            for (int i = 0; i < 600 && !(dressing.ZFixDone && dressing.SlotsCut); i++) yield return null;
            if (pond) { var s = Pond(); while (s.MoveNext()) yield return null; }
            if (saw) { var s = Saws(dressing); while (s.MoveNext()) yield return null; }
            if (floe) { var s = Floes(); while (s.MoveNext()) yield return null; }
            if (snow) { var s = Snow(); while (s.MoveNext()) yield return null; }
            if (slide) { var s = Slide(); while (s.MoveNext()) yield return null; }
            if (works) { var s = Works(); while (s.MoveNext()) yield return null; }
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

        static void FloeShot(string name, PondFloe floe)
        {
            var p = frame.InverseTransformPoint(floe.transform.position);
            Shot(name, p + V(1.6f, 1.7f, -4.2f), p + V(0f, .35f, 0f), 45f);
        }

        static IEnumerator Snow()
        {
            var snow = placed.GetComponentInChildren<RoyalIcePondSnow>();
            Check("snow made", snow != null, snow != null ? RoyalIcePondSnow.Count.ToString("N0") + " grains" : "no RoyalIcePondSnow");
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
            Check("snow falls where it knocks", n.falling > 60000 && n.ploughed > 30000 && n.inTime > n.overEave * .7f,
                  "falling " + n.falling + ", lying " + n.lying + ", ploughed " + n.ploughed + ", powder " + n.powder + "; past the eave at climbing height " + n.overEave + ", of them in the knocking sector " + n.inTime);
            Check("snow's cost", snow.Profile() < 2f, F(snow.Profile()) + " ms of the graphics card a frame (compute)");
            w = Wait(.12f); while (w.MoveNext()) yield return null;
            Shot("snow_c_eave_2", mid + T.Dir(a + 14f) * 10.5f + Vector3.up * 2.4f, mid + T.Dir(a + 5f) * 5f + Vector3.up * 2.4f, 50f);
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
                }
                if (tag == "5_falls") Log("      drawing it, 1600 x 900 from the pond: " + F(DrawCost(slide.GetComponentsInChildren<Renderer>(), T.P(25f, 31f, 5.5f), Roof(5f, 46f, -1f))) + " ms of the graphics card");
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
            foreach (var (u, tag) in new[] { (.75, "1_wave"), (1.55, "2_freezes"), (3.3, "3_ice"), (4.35, "4_breaks"), (4.75, "5_thrown"), (7.5, "6_sand") })
            {
                var w = UntilOf(u, T.GlazeCycle); while (w.MoveNext()) yield return null;
                Bridge(tag);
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
            float with = Run();
            var on = what.Where(r => r.enabled).ToArray();
            foreach (var r in on) r.enabled = false;
            float without = Run();
            foreach (var r in on) r.enabled = true;
            texture.Release();
            Object.DestroyImmediate(texture);
            Object.DestroyImmediate(one);
            return with - without;
        }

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
            File.WriteAllBytes(Path.Combine(Folder, name + ".jpg"), picture.EncodeToJPG(92));
            RenderTexture.active = before;
            Object.DestroyImmediate(picture);
            texture.Release();
            Object.DestroyImmediate(texture);
        }
    }
}

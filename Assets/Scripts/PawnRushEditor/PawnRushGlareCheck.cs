using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ChessFight.Game;
using ChessFight.Gameplay;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1120 / R1121 12-23 (the user: "눈뽕처럼 보이는 부분이 있어"): finds what bursts into a white ball on screen. The section
    // stands in the course test's scene in Play, a camera goes along its way as the game's does (5 m behind, turned all
    // round), and the colour before post processing is read back as floats in the screen's own format (B10G11R11). The other
    // checks' pictures are drawn into an 8-bit texture, and URP then draws everything in 8 bits: no value over 1 and no NaN
    // can live in them, so they never show a burst. URP's bloom takes min(65472, colour), which makes a NaN 65472.
    // For the worst places it names the renderer (renderers in the pixel switched off by halves until it goes), the triangle
    // with its normals, and which part of the material does it. Tools/Run-PawnRushGlare.ps1; results <copy>/Logs/PawnRushGlare.
    [InitializeOnLoad]
    public static class PawnRushGlareCheck
    {
        const string Active = "ChessFight.Glare.Active", Bad = "ChessFight.Glare.Bad", Exit = "ChessFight.Glare.Exit";
        const string LightScene = "Assets/Scenes/PawnRush_Courses.unity";
        const int Cell = 50;
        static int Width = 1600, Height = 900;     // -glareSize 3840x2160
        const double Limit = 400.0;
        // A lone pixel under this many times white leaves only a faint glow (bloom .25 spread over the picture).
        const float Burst = 1000f, Count = 100f;
        // The format's largest number is 65024; its NaN and infinity come back from ReadPixels as 65536 and more.
        const float Broken = 65500f;

        static readonly string[] Names = { "pond", "menagerie" };
        static readonly string[] Prefabs =
        {
            "Assets/Prefabs/PawnRushSections/Early_1-6_RoyalIcePond.prefab",
            "Assets/Prefabs/PawnRushSections/Early_1-7_RoyalMenagerie.prefab",
        };

        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/PawnRushGlare"));
        static int failed, lastFrame;
        static double began;
        static readonly Stack<IEnumerator> script = new Stack<IEnumerator>();
        static Camera cam;
        static GameObject placed;
        static RenderTexture target;
        static Texture2D reader;
        static float[] pixels;

        struct Pose3 { public string name; public Vector3 eye; public Quaternion look; public float fov; }
        struct Hot { public Pose3 pose; public int x, y, bad, over; public float max; public double weight, white; }

        static PawnRushGlareCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(Exit, false) && !EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.delayCall += Finish;
        }

        static string Arg(string name)
        {
            var all = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(all, name);
            return i >= 0 && i + 1 < all.Length ? all[i + 1] : "";
        }

        // -glareReal 1: the course test itself as the user plays it - its own pawn, camera, skills and course choice.
        static bool Real => Arg("-glareReal") == "1";
        static PlaytestSpawner spawner;

        static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        static string V(Vector3 v) => "(" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + ")";

        static void Log(string line)
        {
            File.AppendAllText(Path.Combine(Folder, "glare.txt"), line + "\n");
            Debug.Log("[Glare] " + line);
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
            File.WriteAllText(Path.Combine(Folder, "glare.txt"), "Glare in Play, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "\n");
            EditorSceneManager.OpenScene(LightScene, OpenSceneMode.Single);
            if (!Real) foreach (var t in Object.FindObjectsByType<CoursePrefabTest>(FindObjectsInactive.Include, FindObjectsSortMode.None)) t.gameObject.SetActive(false);
            if (!Real) foreach (var t in Object.FindObjectsByType<PlaytestSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None)) t.gameObject.SetActive(false);
            SessionState.SetInt(Bad, 0);
            SessionState.SetBool(Active, true);
            SessionState.SetBool(Exit, false);
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Active, false))
            {
                failed = 0;
                began = EditorApplication.timeSinceStartup;
                script.Clear();
                script.Push(Script());
                lastFrame = -1;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Exit, false)) Finish();
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying || Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            try
            {
                if (EditorApplication.timeSinceStartup - began > Limit) throw new InvalidOperationException("ran over " + Limit + " s");
                while (script.Count > 0)
                {
                    var top = script.Peek();
                    if (!top.MoveNext()) { script.Pop(); continue; }
                    if (top.Current is IEnumerator inner) { script.Push(inner); continue; }
                    return;
                }
            }
            catch (Exception e) { Check("run", false, e.ToString()); script.Clear(); }
            EditorApplication.update -= Tick;
            Log("took " + F(EditorApplication.timeSinceStartup - began) + " s in Play");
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

        // ------------------------------------------------------------------ the run

        static IEnumerator Script()
        {
            var size = Arg("-glareSize").Split('x');
            if (size.Length == 2) { Width = int.Parse(size[0], CultureInfo.InvariantCulture); Height = int.Parse(size[1], CultureInfo.InvariantCulture); }
            Log("      " + Width + " x " + Height);
            Time.captureDeltaTime = 1f / 60f;
            ShaderUtil.allowAsyncCompilation = false;       // no stand-in colours while a variant compiles
            cam = new GameObject("glare check camera").AddComponent<Camera>();
            cam.nearClipPlane = .1f;
            cam.farClipPlane = 1000f;
            cam.allowHDR = true;
            // the main camera, drawing: the game lays its reflection probes (GameProbes) before the camera drawing to the screen
            if (Real) cam.enabled = false; else cam.tag = "MainCamera";
            var other = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(c => c != cam && c.CompareTag("MainCamera"));
            if (other != null) { cam.clearFlags = other.clearFlags; cam.backgroundColor = other.backgroundColor; cam.nearClipPlane = other.nearClipPlane; cam.farClipPlane = other.farClipPlane; if (!Real) other.enabled = false; }
            // The settings window's 높음 has 4 samples a pixel; a camera with a target takes the lesser of its and the asset's.
            int samples = Arg("-glareMsaa") == "" ? 4 : int.Parse(Arg("-glareMsaa"), CultureInfo.InvariantCulture);
            PipelineSettings.SetMsaa(samples);
            PipelineSettings.SetShadows(3);
            target = new RenderTexture(new RenderTextureDescriptor(Width, Height, UnityEngine.Experimental.Rendering.GraphicsFormat.B10G11R11_UFloatPack32, 32) { msaaSamples = samples });
            target.Create();
#if CF_URP
            Log("      " + target.antiAliasing + " samples a pixel, the pipeline asset " + ((UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline).msaaSampleCount);
#endif
            reader = new Texture2D(Width, Height, TextureFormat.RGBAFloat, false, true);
            pixels = new float[Width * Height * 4];
            string only = Arg("-glareMap");
            for (int m = 0; m < Names.Length; m++)
                if (only == "" || only == Names[m]) yield return Map(m);
            target.Release();
            PipelineSettings.RestoreOwn();
        }

        static IEnumerator Map(int m)
        {
            string name = Names[m];
            var holder = new GameObject("glare: " + name);
            holder.SetActive(false);
            PawnRushSection section = null;
            if (Real)
            {
                var test = Object.FindFirstObjectByType<CoursePrefabTest>();
                spawner = Object.FindFirstObjectByType<PlaytestSpawner>();
                string wanted = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs[m]).name;
                for (int i = 0; i < 40 && (section == null || section.name != wanted); i++) { test.Select(i); section = test.Current; yield return null; }
                if (section == null || section.name != wanted) { Check(name + " in the course test", false, "not among its courses"); yield break; }
                placed = section.gameObject;
            }
            else
            {
                placed = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs[m]), holder.transform);
                section = placed.GetComponent<PawnRushSection>();
                // as the course prefab test puts it: the entry on the scene's origin, so the sun stands where the user saw it
                section.PlaceEntryOn(new Pose(Vector3.zero, Quaternion.identity));
                section.Configure(1, 7, 6, ObstacleClock.Now);
                holder.SetActive(true);
            }
            Physics.SyncTransforms();
            for (int i = 0; i < 150; i++) yield return null;
            Log("");
            Log("== " + name + ", " + section.DisplayName);
            var sun = RenderSettings.sun;
            if (sun != null) Log("      sun " + F(sun.intensity) + " toward " + V(-sun.transform.forward) + ", colour " + sun.color);
            Meshes();
            yield return Probes(m);
            if (m == 0 && Arg("-glareWalk") == "1") { yield return Walk(name, section); Object.Destroy(Real ? null : holder); yield break; }

            var hots = new List<Hot>();
            int shots = 0; float finite = 0f; int bad = 0, burst = 0;
            var poses = Arg("-glareSweep") == "0" ? Enumerable.Empty<Pose3>() : Poses(name, section);
            foreach (var pose in poses.Concat(Near(name)))
            {
                Render(pose, false);
                shots++;
                var found = Scan(pose, out float top);
                finite = Mathf.Max(finite, top);
                foreach (var h in found) { hots.Add(h); if (h.bad > 0) { if (++bad <= 6 && pose.name.StartsWith("near", StringComparison.Ordinal)) { Log("      seen at clock " + F(ObstacleClock.Now)); Blame(h, new Dictionary<string, int>()); Picture(pose, name + "_broken" + bad); } } else if (h.max >= Burst) burst++; }
                bool near = pose.name.StartsWith("near", StringComparison.Ordinal);
                Time.captureDeltaTime = near && !Real ? .1f : 1f / 60f;       // (the views by chance see a minute and more of the devices)
                if (shots % (near ? 2 : 8) == 0) yield return null;
            }
            Time.captureDeltaTime = 1f / 60f;
            Log("      " + shots + " views: places with NaN or infinite pixels " + bad + ", places over " + Burst + " " + burst + ", places over " + Count + " or white " + (hots.Count - bad - burst)
                + "; the brightest finite pixel " + F(finite));

            // the places seen before, named by hand (the same views before and after a fix)
            string file = Arg("-glarePoses");
            var kept = new List<Pose3>();
            if (file != "" && File.Exists(file))
                foreach (var line in File.ReadAllLines(file))
                {
                    var p = line.Split('\t');
                    if (p.Length < 10 || p[0] != name) continue;
                    float N(int i) => float.Parse(p[i], CultureInfo.InvariantCulture);
                    kept.Add(new Pose3 { name = p[1], eye = new Vector3(N(2), N(3), N(4)), look = new Quaternion(N(5), N(6), N(7), N(8)), fov = N(9) });
                }
            foreach (var pose in kept)
            {
                Render(pose, false);
                var found = Scan(pose, out float top);
                hots.AddRange(found);
                bad += found.Count(h => h.bad > 0); burst += found.Count(h => h.bad == 0 && h.max >= Burst); shots++; finite = Mathf.Max(finite, top);
                Log("      same view " + pose.name + ": NaN/infinite places " + found.Count(h => h.bad > 0) + ", brightest finite " + F(top));
                Picture(pose, "same_" + name + "_" + pose.name);
                yield return null;
            }

            if (m == 0) foreach (var h in hots.Where(h => h.bad > 0).OrderByDescending(h => h.bad).GroupBy(h => h.pose.name).Select(g => g.First()).Take(3).ToList()) Vary(h.pose);
            if (m == 1 && Arg("-glareBlades") != "") yield return Grass(section);

            // the worst of them, not twice from the same view
            var told = new Dictionary<string, int>();
            int n = 0; double until = EditorApplication.timeSinceStartup + 25.0;
            var worst = hots.Where(h => h.bad == 0 && h.white > 0).OrderByDescending(h => h.white).GroupBy(h => h.pose.name).Select(g => g.First()).Take(12)
                .Concat(hots.OrderByDescending(h => h.weight).GroupBy(h => h.pose.name).Select(g => g.First()));
            foreach (var h in worst)
            {
                if (EditorApplication.timeSinceStartup > until || n >= 40) break;
                string who = Blame(h, told);
                n++;
                if (who != null)
                {
                    string shot = name + "_" + n.ToString("00") + "_" + h.pose.name;
                    Picture(h.pose, shot);
                    var e = h.pose;
                    File.AppendAllText(Path.Combine(Folder, "poses.txt"), string.Join("\t", new[] { name, n.ToString("00") + "_" + e.name }.Concat(
                        new[] { e.eye.x, e.eye.y, e.eye.z, e.look.x, e.look.y, e.look.z, e.look.w, e.fov }.Select(v => v.ToString("R", CultureInfo.InvariantCulture)))) + "\n");
                }
                yield return null;
            }
            foreach (var t in told.OrderByDescending(t => t.Value)) Log("      x" + t.Value + "  " + t.Key);
            Check(name + " has no NaN or infinite pixel", bad == 0, bad + " places in " + shots + " views");
            Check(name + " has no burst", burst == 0, burst + " places over " + Burst + " times white, the brightest finite pixel " + F(finite));
            Object.Destroy(holder);
            yield return null;
        }

        // Along the way every 4 m, the eye 5 m behind the pawn's head as the orbit camera, turned six ways, two pitches.
        static IEnumerable<Pose3> Poses(string name, PawnRushSection section)
        {
            var path = section.GetComponentInChildren<ProgressPath>(true);
            List<Vector3> way = path != null && path.Count > 1 ? path.World(0) : new List<Vector3> { section.EntryWorld.position, section.EntryWorld.position + section.EntryWorld.forward * 60f };
            float length = ProgressPath.Length(way), walked = 0f, next = 1f;
            Log("      way " + F(length) + " m, " + way.Count + " points" + (path == null ? " (no progress path: straight on)" : ""));
            for (int i = 1; i < way.Count; i++)
            {
                Vector3 a = way[i - 1], b = way[i];
                float len = Vector3.Distance(a, b);
                while (next <= walked + len)
                {
                    var at = Vector3.Lerp(a, b, len > 1e-4f ? (next - walked) / len : 0f);
                    if (Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out var floor, 6f, ~0, QueryTriggerInteraction.Ignore)) at = floor.point;
                    var ahead = Vector3.ProjectOnPlane(b - a, Vector3.up);
                    float heading = ahead.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(ahead).eulerAngles.y : 0f;
                    var head = at + Vector3.up * 1.5f;
                    for (int k = 0; k < 6; k++)
                    {
                        float pitch = k % 2 == 0 ? 8f : 20f;
                        var look = Quaternion.Euler(pitch, heading + k * 60f, 0f);
                        float back = 5f;
                        if (Physics.SphereCast(head, .2f, look * Vector3.back, out var wall, back, ~0, QueryTriggerInteraction.Ignore)) back = Mathf.Max(.3f, wall.distance);
                        yield return new Pose3 { name = Mathf.RoundToInt(next) + "m_" + k * 60, eye = head + look * Vector3.back * back, look = look, fov = 60f };
                    }
                    next += 4f;
                }
                walked += len;
            }
        }

        // Views by chance round one place, -glareNear map,x0,z0,x1,z1,yaw0,yaw1,seconds: where the pawn stands, how the camera is turned.
        static IEnumerable<Pose3> Near(string name)
        {
            var a = Arg("-glareNear").Split(',');
            if (a.Length < 8 || a[0] != name) yield break;
            float N(int i) => float.Parse(a[i + 1], CultureInfo.InvariantCulture);
            var random = new System.Random(1);
            float R(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());
            double until = EditorApplication.timeSinceStartup + N(6);
            for (int i = 0; EditorApplication.timeSinceStartup < until; i++)
            {
                var at = new Vector3(R(N(0), N(2)), 0f, R(N(1), N(3)));
                if (Physics.Raycast(at + Vector3.up * 2.5f, Vector3.down, out var floor, 6f, ~0, QueryTriggerInteraction.Ignore)) at = floor.point;
                var look = Quaternion.Euler(R(-2f, 16f), R(N(4), N(5)), 0f);
                if (Real)
                {
                    // the pawn stands where the view is from, somewhere else every 30 views
                    if (i % 30 == 0) spawner.Driver.Teleport(at, Quaternion.Euler(0f, R(0f, 360f), 0f));
                    at = spawner.Driver.FollowTarget.position; at.y -= 1f;
                }
                yield return new Pose3 { name = "near" + i, eye = at + Vector3.up * 1.5f + look * Vector3.back * R(2f, 5f), look = look, fov = 60f };
            }
        }

        // The place's reflections as the game has them: the camera where a pawn starts, a probe laid before it and drawn a face a
        // frame. -glareKeepProbes 1: those of the map before stay (as when the course test goes from one course to the next).
        static IEnumerator Probes(int m)
        {
            if (Arg("-glareKeepProbes") != "1")
                foreach (var p in Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (p.name.StartsWith("Gfx probe", StringComparison.Ordinal)) Object.Destroy(p.gameObject);
            cam.transform.SetPositionAndRotation(new Vector3(0f, 2.5f, -1f), Quaternion.Euler(8f, 0f, 0f));
            double until = EditorApplication.timeSinceStartup + 2.5;
            for (int i = 0; i < 60 || EditorApplication.timeSinceStartup < until; i++) yield return null;
            foreach (var p in Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None)) Log("      probe " + p.name + " at " + V(p.transform.position) + ": " + Texels(p, out _));
        }

        // What a probe holds, by its mips; bad: its broken texels in all of them.
        static string Texels(ReflectionProbe p, out int all)
        {
            all = 0;
            var t = p.texture;
            if (t == null) return "no texture";
            string line = t.width + " px, " + t.graphicsFormat + ": ";
            for (int mip = 0; mip < t.mipmapCount; mip++)
            {
                int size = Mathf.Max(1, t.width >> mip), bad = 0; float top = 0f;
                var ask = AsyncGPUReadback.Request(t, mip, 0, size, 0, size, 0, 6, TextureFormat.RGBAFloat);
                ask.WaitForCompletion();
                if (ask.hasError) { line += "mip " + mip + " could not be read; "; continue; }
                for (int face = 0; face < ask.layerCount; face++)
                {
                    var d = ask.GetData<Vector4>(face);
                    for (int i = 0; i < d.Length; i++)
                    {
                        float v = Mathf.Max(d[i].x, Mathf.Max(d[i].y, d[i].z));
                        if (!(v < Broken) || float.IsNaN(d[i].x + d[i].y + d[i].z)) bad++; else top = Mathf.Max(top, v);
                    }
                }
                all += bad;
                line += "mip " + mip + " broken " + bad + ", brightest " + F(top) + "; ";
            }
            return line;
        }

        // -glareWalk 1: along the pond's way as a player walks it, a probe laid wherever none is within GameProbes.Spacing (the
        // game's own rule), each drawn again through half a minute of the devices until it holds a broken texel, if it ever does.
        static IEnumerator Walk(string name, PawnRushSection section)
        {
            var laid = new List<Vector3>();
            foreach (var pose in Poses(name, section).ToList())
            {
                if (laid.Any(x => (x - pose.eye).sqrMagnitude < GameProbes.Spacing * GameProbes.Spacing)) continue;
                laid.Add(pose.eye);
                cam.transform.SetPositionAndRotation(pose.eye, pose.look);
                var old = Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None).ToDictionary(x => x, x => x.transform.position);
                GameProbes.Now(cam);
                yield return null;
                var probe = Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None).FirstOrDefault(x => !old.TryGetValue(x, out var was) || was != x.transform.position);
                if (probe == null) { Log("      no probe laid at " + V(pose.eye)); continue; }
                string held = ""; int bad = 0, tries = 0;
                for (; tries < 30; tries++)
                {
                    held = Texels(probe, out bad);
                    if (bad > 0) break;
                    Time.captureDeltaTime = .07f;
                    probe.RenderProbe();
                    for (int i = 0; i < 16; i++) yield return null;       // (a face a frame, 14 frames)
                }
                Time.captureDeltaTime = 1f / 60f;
                Log("      walked to " + V(pose.eye) + ", drawn " + (tries + 1) + " times: " + held);
            }
        }

        // One line of the avalanche's shader changed at a time, nothing else added (a probe's own code changes how the shader is
        // compiled, and the fault went away with it): which change takes the broken pixels of this very frame away.
        static readonly (string name, string from, string to)[] Variants =
        {
            ("the shader as it is", "", ""),
            ("n = V in place of n = face", "n = face;", "n = V;"),
            ("face kept a number", "float3 face = normalize(cross(ddy(i.ws), ddx(i.ws)));",
                "float3 fc = cross(ddy(i.ws), ddx(i.ws)); float fl = dot(fc, fc); float3 face = fl > 1e-20 ? fc / sqrt(fl) : V;"),
            ("the snow's own normal: r at least 1", "_SlideMore.y / r +", "_SlideMore.y / max(r, 1) +"),
            ("the snow's own normal straight up", "n = TransformObjectToWorldNormal(normalize(n));", "n = float3(0, 1, 0);"),
            ("no sparkle", "sd.emission += sun.color * spark", "sd.emission += 0 * sun.color * spark"),
            ("no crumbs in the normal", "n = normalize(n - (along * (crumb.x * rough - nt.x * 0.4) + out_ * (crumb.y * rough - nt.y * 0.4)));", "n = normalize(n);"),
        };

        static void Vary(Pose3 pose)
        {
            Render(pose, false);
            bool Out(int i) => !(Mathf.Max(pixels[i], Mathf.Max(pixels[i + 1], pixels[i + 2])) < Broken);
            int All() { int n = 0; for (int i = 0; i < pixels.Length; i += 4) if (Out(i)) n++; return n; }
            Log("      variants " + pose.name + ": " + All() + " broken pixels in this frame");
            const string file = "Assets/Resources/RoyalIcePond/Fx/IP_SlideCover.shader";
            string text = File.ReadAllText(file).Replace("\r\n", "\n").Replace("#include \"IP_SlideCommon.hlsl\"", "#include \"Assets/Resources/RoyalIcePond/Fx/IP_SlideCommon.hlsl\"");
            var own = placed.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials).Where(x => x != null && x.shader.name == "ChessFight/Royal Ice Pond Avalanche").Distinct().ToList();
            var was = own.Select(x => x.shader).ToList();
            string[] numbers = { "_SlideU", "_SlideLane", "_SlideRun", "_SlideMore" };
            var kept = own.Select(x => numbers.Select(x.GetVector).ToArray()).ToList();
            var fields = own.Select(x => x.GetTexture("_FieldNow")).ToList();
            void Wear(int i, Shader worn) { own[i].shader = worn; own[i].SetTexture("_FieldNow", fields[i]); for (int k = 0; k < numbers.Length; k++) own[i].SetVector(numbers[k], kept[i][k]); }
            for (int v = 0; v < Variants.Length; v++)
            {
                if (Variants[v].from != "" && !text.Contains(Variants[v].from)) { Log("         " + Variants[v].name + ": that line is not in the shader now"); continue; }
                string s = text.Replace("Shader \"ChessFight/Royal Ice Pond Avalanche\"", "Shader \"Hidden/ChessFight/Glare Variant " + v + "\"");
                if (Variants[v].from != "") s = s.Replace(Variants[v].from, Variants[v].to);
                var shader = ShaderUtil.CreateShaderAsset(s, true);
                for (int i = 0; i < own.Count; i++) Wear(i, shader);
                Render(pose, false);
                var errors = ShaderUtil.GetShaderMessages(shader).Where(x => x.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).Select(x => x.message + " line " + x.line).ToArray();
                Log("         " + Variants[v].name + ": " + (errors.Length > 0 ? "did not compile: " + string.Join("; ", errors) : All() + " broken"));
            }
            for (int i = 0; i < own.Count; i++) Wear(i, was[i]);
            Render(pose, false);
            Log("         its own shader back: " + All() + " broken");
        }

        // The tigers' hill's grass by itself, -glareBlades <seconds>: views by chance toward the hill, each drawn twice in one frame,
        // with the blades and without; what only the blades make bright.
        static IEnumerator Grass(PawnRushSection section)
        {
            var blades = placed.GetComponentInChildren<RoyalMenagerieDressing.HillBlades>();
            if (blades == null) { Log("      no hill blades here"); yield break; }
            var random = new System.Random(3);
            float R(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());
            double until = EditorApplication.timeSinceStartup + float.Parse(Arg("-glareBlades"), CultureInfo.InvariantCulture);
            int views = 0, lit = 0, over10 = 0, over100 = 0, broken = 0;
            var worst = new List<(float max, Pose3 pose, int x, int y)>();
            Time.captureDeltaTime = .1f;
            var with = new float[pixels.Length];
            for (; EditorApplication.timeSinceStartup < until; views++)
            {
                var at = new Vector3(R(-14f, 0f), 0f, R(4f, 34f));
                if (Physics.Raycast(at + Vector3.up * 2.5f, Vector3.down, out var floor, 6f, ~0, QueryTriggerInteraction.Ignore)) at = floor.point;
                var look = Quaternion.Euler(R(-2f, 16f), R(-75f, 10f), 0f);
                var pose = new Pose3 { name = "grass" + views, eye = at + Vector3.up * 1.5f + look * Vector3.back * R(2f, 5f), look = look, fov = 60f };
                Render(pose, false);
                Array.Copy(pixels, with, pixels.Length);
                blades.enabled = false;
                Render(pose, false);
                blades.enabled = true;
                float max = 0f; int mx = 0, my = 0; int few = 0;
                for (int i = 0; i < with.Length; i += 4)
                {
                    float a = Mathf.Max(with[i], Mathf.Max(with[i + 1], with[i + 2])), b = Mathf.Max(pixels[i], Mathf.Max(pixels[i + 1], pixels[i + 2]));
                    if (a < 4f || a < b * 2f) continue;
                    few++;
                    if (a > 10f) over10++;
                    if (a > 100f) over100++;
                    if (!(a < Broken)) broken++;
                    if (a > max) { max = a; mx = i / 4 % Width; my = i / 4 / Width; }
                }
                if (few > 0) lit++;
                if (max > 10f) worst.Add((max, pose, mx, my));
                if (views % 2 == 1) yield return null;
            }
            Time.captureDeltaTime = 1f / 60f;
            Log("      the grass alone: " + views + " views, " + lit + " with a pixel the blades make over 4; pixels over 10: " + over10 + ", over 100: " + over100 + ", broken: " + broken);
            foreach (var w in worst.OrderByDescending(w => w.max).Take(6))
            {
                Log("         " + w.pose.name + " eye " + V(w.pose.eye) + " yaw " + F(w.pose.look.eulerAngles.y) + ": " + F(w.max) + " at pixel " + w.x + "," + w.y);
                Picture(w.pose, "grass_" + w.pose.name);
                yield return null;
            }
            Check("the hill's grass has no burst", over100 == 0 && broken == 0, over100 + " pixels over 100, " + broken + " broken in " + views + " views");
        }

        static void Render(Pose3 pose, bool post)
        {
            cam.transform.SetPositionAndRotation(pose.eye, pose.look);
            cam.fieldOfView = pose.fov;
            cam.aspect = (float)Width / Height;
#if CF_URP
            var extra = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam);
            extra.renderPostProcessing = post;
            extra.requiresDepthTexture = extra.requiresColorTexture = true;
#endif
            cam.allowMSAA = true;
            cam.targetTexture = target;
            cam.Render();
            cam.targetTexture = null;
            var before = RenderTexture.active;
            RenderTexture.active = target;
            reader.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0, false);
            RenderTexture.active = before;
            reader.GetRawTextureData<float>().CopyTo(pixels);
        }

        // Hot pixels gathered by cells of the picture, the worst cell of each cluster kept.
        static List<Hot> Scan(Pose3 pose, out float top)
        {
            var cells = new Dictionary<int, Hot>();
            top = 0f;
            for (int i = 0, p = 0; i < pixels.Length; i += 4, p++)
            {
                float r = pixels[i], g = pixels[i + 1], b = pixels[i + 2];
                float v = r > g ? r : g; if (b > v) v = b;
                bool pale = v > 10f && b > .45f * v && v < Broken;                            // (not gold's yellow)
                if (!pale && v < Count && r + g + b < Broken) { if (v > top) top = v; continue; }     // (a NaN fails both)
                bool broken = !(v < Broken) || !(r + g + b < 3f * Broken);
                if (!broken && v > top) top = v;
                int x = p % Width, y = p / Width, key = y / Cell * 1000 + x / Cell;
                bool had = cells.TryGetValue(key, out var h);
                if (!had) h = new Hot { pose = pose, x = x, y = y };
                if (broken) { if (h.bad == 0) { h.x = x; h.y = y; } h.bad++; h.weight += 65472; }
                else if (v < Count) { if (h.over == 0 && h.bad == 0 && v > h.max) { h.x = x; h.y = y; h.max = v; } h.white += v; }
                else { if (pale) h.white += v; h.over++; h.weight += v; if (h.bad == 0 && v > h.max) { h.x = x; h.y = y; } h.max = Mathf.Max(h.max, v); }
                cells[key] = h;
            }
            return cells.Values.Where(h => h.bad > 0 || h.over > 0 || h.white > 150).ToList();
        }

        // The brightest near a pixel; broken ones 1e12.
        static float Heat(int x, int y)
        {
            float best = 0f;
            for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                {
                    int px = x + dx, py = y + dy;
                    if (px < 0 || py < 0 || px >= Width || py >= Height) continue;
                    int i = (py * Width + px) * 4;
                    float s = pixels[i] + pixels[i + 1] + pixels[i + 2];
                    float v = Mathf.Max(pixels[i], Mathf.Max(pixels[i + 1], pixels[i + 2]));
                    best = Mathf.Max(best, v < Broken && s < 3f * Broken ? v : 1e12f);
                }
            return best;
        }

        static bool Covers(Renderer r, int x, int y)
        {
            var b = r.bounds;
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue; bool behind = false;
            for (int i = 0; i < 8; i++)
            {
                var p = cam.WorldToViewportPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                if (p.z < 0f) { behind = true; continue; }
                x0 = Mathf.Min(x0, p.x * Width); x1 = Mathf.Max(x1, p.x * Width); y0 = Mathf.Min(y0, p.y * Height); y1 = Mathf.Max(y1, p.y * Height);
            }
            if (x1 < x0) return false;
            return behind || x >= x0 - 4 && x <= x1 + 4 && y >= y0 - 4 && y <= y1 + 4;
        }

        // Who draws the hot pixel. Null when this very cause was told three times already (only counted then).
        static string Blame(Hot h, Dictionary<string, int> told)
        {
            Render(h.pose, false);
            float was = Heat(h.x, h.y);
            string kind = was >= 1e12f ? "NaN/infinite" : was >= Burst ? "burst" : "bright";
            string line = kind + " in view " + h.pose.name + " at pixel " + h.x + "," + h.y + " (" + h.bad + " broken, " + h.over + " over " + Count + ", max " + F(h.max) + ", white sum " + F(h.white) + ")";
            if (was < (h.white > 0 ? 8f : Count)) { Tell(told, "gone when drawn again (" + (h.bad > 0 ? "NaN" : "bright") + ")"); Log("      " + line + ": not there when drawn again"); return null; }
            bool Cool() { Render(h.pose, false); return Heat(h.x, h.y) < was * .2f; }
            var set = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled && !r.forceRenderingOff && Covers(r, h.x, h.y)).ToList();
            foreach (var r in set) r.forceRenderingOff = true;
            bool any = Cool();
            foreach (var r in set) r.forceRenderingOff = false;
            if (!any) { Tell(told, kind + ": no renderer (a pass, a decal or an instanced draw)"); Log("      " + line + ": still there with all " + set.Count + " renderers off"); return "none"; }
            int all = set.Count;
            while (set.Count > 1)
            {
                var half = set.Take(set.Count / 2).ToList();
                foreach (var r in half) r.forceRenderingOff = true;
                bool cool = Cool();
                foreach (var r in half) r.forceRenderingOff = false;
                set = cool ? half : set.Skip(set.Count / 2).ToList();
            }
            var it = set[0];
            it.forceRenderingOff = true;
            bool sure = Cool();
            it.forceRenderingOff = false;
            var tri = Triangle(it, h);
            var mats = it.sharedMaterials;
            var mat = tri.sub >= 0 && tri.sub < mats.Length ? mats[tri.sub] : mats.FirstOrDefault();
            string who = kind + ": " + it.name + " [" + (mat != null ? mat.name + ", " + mat.shader.name : "no material") + "]";
            Tell(told, who);
            if (told[who] > 3) return null;
            var tries = new StringBuilder();
            if (mat != null)
                foreach (var (label, change) in new (string, Action<Material>)[]
                {
                    ("sun's highlight off", x => { x.SetFloat("_SpecularHighlights", 0f); x.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); }),
                    ("sky reflection off", x => { x.SetFloat("_EnvironmentReflections", 0f); x.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); }),
                    ("no normal map", x => x.DisableKeyword("_NORMALMAP")),
                    ("smoothness x .5", x => x.SetFloat("_Smoothness", x.GetFloat("_Smoothness") * .5f)),
                })
                {
                    if (!mat.HasProperty("_Smoothness")) break;
                    var copies = mats.Select(x => x == mat ? new Material(x) : x).ToArray();
                    foreach (var c in copies.Where((c, i) => mats[i] == mat)) change(c);
                    it.sharedMaterials = copies;
                    Render(h.pose, false);
                    tries.Append("; " + label + " -> " + Say(Heat(h.x, h.y)));
                    it.sharedMaterials = mats;
                    foreach (var c in copies.Where((c, i) => mats[i] == mat)) Object.DestroyImmediate(c);
                }
            Log("      " + line);
            Log("         " + PathOf(it.transform) + (sure ? "" : " (NOT sure: still there with only it off)") + ", one of " + all);
            Log("         material " + (mat != null ? mat.name + " (" + mat.shader.name + ") smoothness " + (mat.HasProperty("_Smoothness") ? F(mat.GetFloat("_Smoothness")) : "-") + " metallic " + (mat.HasProperty("_Metallic") ? F(mat.GetFloat("_Metallic")) : "-") : "none") + tries);
            Log("         " + tri.text);
            return who;
        }

        static string Say(float heat) => heat >= 1e12f ? "NaN" : F(heat);
        static void Tell(Dictionary<string, int> told, string who) { told.TryGetValue(who, out int n); told[who] = n + 1; }

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (; t != null && t != placed.transform; t = t.parent) parts.Insert(0, t.name);
            return string.Join("/", parts.Skip(Mathf.Max(0, parts.Count - 5)));
        }

        // The renderer's triangle under the pixel (rays through the pixels round it), its corners' normals and tangents.
        static (int sub, string text) Triangle(Renderer r, Hot h)
        {
            var mesh = r is SkinnedMeshRenderer skin ? skin.sharedMesh : r.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null;
            if (mesh == null || r is SkinnedMeshRenderer) return (0, "no plain mesh (" + r.GetType().Name + ")");
            using var array = MeshUtility.AcquireReadOnlyMeshData(mesh);
            var data = array[0];
            using var v = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp);
            using var n = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp);
            using var t = new NativeArray<Vector4>(data.vertexCount, Allocator.Temp);
            data.GetVertices(v);
            bool hasN = data.HasVertexAttribute(VertexAttribute.Normal), hasT = data.HasVertexAttribute(VertexAttribute.Tangent);
            if (hasN) data.GetNormals(n);
            if (hasT) data.GetTangents(t);
            var points = v.ToArray(); var toLocal = r.transform.worldToLocalMatrix;
            float near = float.MaxValue; int sub = -1; string text = "no triangle of " + mesh.name + " met under the pixel";
            for (int s = 0; s < data.subMeshCount; s++)
            {
                if (data.GetSubMesh(s).topology != MeshTopology.Triangles) continue;
                using var index = new NativeArray<int>(data.GetSubMesh(s).indexCount, Allocator.Temp);
                data.GetIndices(index, s);
                var id = index.ToArray();
                for (int k = 0; k < 25; k++)
                {
                    var ray = cam.ScreenPointToRay(new Vector3((h.x + .5f + (k % 5 - 2) * .4f) * cam.pixelWidth / Width, (h.y + .5f + (k / 5 - 2) * .4f) * cam.pixelHeight / Height));
                    Vector3 o = toLocal.MultiplyPoint3x4(ray.origin), d = toLocal.MultiplyVector(ray.direction);
                    for (int i = 0; i + 2 < id.Length; i += 3)
                    {
                        Vector3 a = points[id[i]], e1 = points[id[i + 1]] - a, e2 = points[id[i + 2]] - a, p = Vector3.Cross(d, e2);
                        float det = Vector3.Dot(e1, p); if (Mathf.Abs(det) < 1e-14f) continue;
                        Vector3 q = o - a; float u = Vector3.Dot(q, p) / det; if (u < 0f || u > 1f) continue;
                        Vector3 c = Vector3.Cross(q, e1); float w = Vector3.Dot(d, c) / det; if (w < 0f || u + w > 1f) continue;
                        float at = Vector3.Dot(e2, c) / det; if (at <= 0f || at >= near) continue;
                        near = at; sub = s;
                        Vector3 na = n[id[i]], nb = n[id[i + 1]], nc = n[id[i + 2]], between = na * (1f - u - w) + nb * u + nc * w;
                        Vector4 ta = t[id[i]], tb = t[id[i + 1]], tc = t[id[i + 2]];
                        text = "mesh " + mesh.name + " triangle " + i / 3 + " of submesh " + s + ", " + F(at) + " m off, at " + V(r.transform.TransformPoint(a + e1 * u + e2 * w)) + "; sides " + F(e1.magnitude) + " " + F(e2.magnitude) + " " + F((e1 - e2).magnitude) + " m"
                             + "; normals " + (hasN ? V(na) + V(nb) + V(nc) + " length there " + F(between.magnitude) : "NONE") + "; tangents " + (hasT ? V(ta) + V(tb) + V(tc) : "NONE");
                    }
                }
            }
            return (sub, text);
        }

        // Normals a shader cannot make a length of 1 from: none at all, zero, or turned over within one triangle.
        static void Meshes()
        {
            var seen = new HashSet<Mesh>();
            var lines = new List<(int bad, string text)>();
            int meshes = 0;
            foreach (var r in placed.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled) continue;
                var mesh = r is SkinnedMeshRenderer skin ? skin.sharedMesh : r.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null;
                if (mesh == null || !seen.Add(mesh)) continue;
                meshes++;
                using var array = MeshUtility.AcquireReadOnlyMeshData(mesh);
                var data = array[0];
                if (!data.HasVertexAttribute(VertexAttribute.Normal)) { lines.Add((data.vertexCount, mesh.name + " on " + r.name + ": no normals")); continue; }
                using var native = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp);
                data.GetNormals(native);
                var n = native.ToArray();
                int zero = 0, turned = 0, flatTangent = 0;
                foreach (var x in n) if (!(x.sqrMagnitude > .01f)) zero++;
                if (data.HasVertexAttribute(VertexAttribute.Tangent))
                {
                    using var tangents = new NativeArray<Vector4>(data.vertexCount, Allocator.Temp);
                    data.GetTangents(tangents);
                    foreach (var x in tangents.ToArray()) if (!(((Vector3)x).sqrMagnitude > .01f)) flatTangent++;
                }
                for (int s = 0; s < data.subMeshCount; s++)
                {
                    if (data.GetSubMesh(s).topology != MeshTopology.Triangles) continue;
                    using var index = new NativeArray<int>(data.GetSubMesh(s).indexCount, Allocator.Temp);
                    data.GetIndices(index, s);
                    var id = index.ToArray();
                    for (int i = 0; i + 2 < id.Length; i += 3)
                        if (Vector3.Dot(n[id[i]], n[id[i + 1]]) < -.98f || Vector3.Dot(n[id[i + 1]], n[id[i + 2]]) < -.98f || Vector3.Dot(n[id[i + 2]], n[id[i]]) < -.98f) turned++;
                }
                if (zero + turned + flatTangent > 0)
                    lines.Add((zero * 100 + turned, mesh.name + " on " + r.name + " [" + string.Join(", ", r.sharedMaterials.Select(x => x != null ? x.name : "-")) + "]: zero normals " + zero + " of " + n.Length + ", triangles whose normal turns over " + turned + ", zero tangents " + flatTangent));
            }
            Log("      " + meshes + " meshes, " + lines.Count + " with normals or tangents that cannot be used:");
            foreach (var l in lines.OrderByDescending(l => l.bad).Take(40)) Log("         " + l.text);
        }

        // The view as the player gets it, post processing and all.
        static void Picture(Pose3 pose, string name)
        {
            Render(pose, true);
            var picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            var bytes = new byte[Width * Height * 3];
            for (int i = 0, o = 0; i < pixels.Length; i += 4)
                for (int k = 0; k < 3; k++)
                {
                    float v = pixels[i + k];
                    bytes[o++] = v > 0f ? (byte)Mathf.RoundToInt(Mathf.Clamp01(Mathf.LinearToGammaSpace(Mathf.Min(v, 1f))) * 255f) : (byte)0;
                }
            picture.LoadRawTextureData(bytes);
            picture.Apply();
            File.WriteAllBytes(Path.Combine(Folder, name + ".jpg"), picture.EncodeToJPG(88));
            Object.DestroyImmediate(picture);
        }
    }
}

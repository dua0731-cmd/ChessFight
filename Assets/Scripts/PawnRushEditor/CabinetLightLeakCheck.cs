using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using ChessFight.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1126 (2026-12-20, the user in Unity: "집무실을 고치니까 다른 맵(스크린샷은 초상화 회랑)이 조명이 어두워졌어. 인게임에서
    // 직접 확인하고 셋팅해줘"): does the King's cabinet's light (KingsCabinetLighting) stay in the scene after the cabinet is
    // gone? The course prefab test scene (PawnRush_Courses) in Play, courses switched as the user does (CoursePrefabTest.Select),
    // the main camera moved by hand (its OrbitCamera off) to fixed spots, and at each measured spot the scene-wide light written
    // down - the sun, the ambient probe (up, side, down), every ZoneLight and its weight, the mixer's noted scene light, fog,
    // lights on, global volumes - with a picture (1600 x 900, the game's post-processing) and the brightness of a stand-in
    // white pawn and of the floor in it. Cases (each its own Play session, so nothing carries over but what the game keeps):
    //   a  the gallery alone
    //   b  gallery, then the cabinet with the camera inside its building for 6 s, then the gallery again
    //   c  gallery, then the cabinet with the camera in its open yard only, then the gallery
    //   d  gallery, then the royal kitchen inside, then the gallery (the kitchen's light is built the same way)
    //   e  as b with the cabinet's own light off (KingsCabinetLighting.Enabled, its map taken out: the cabinet before cc4a7d43)
    //   t  a tour of the cabinet's rooms at the play camera's height (its own brightness)
    // each with the graphics upgrade on and off. Pictures and numbers only; nothing in the project changes.
    // Run it on the copy (Tools/Run-CabinetLightLeak.ps1), never in the user's open Editor:
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.CabinetLightLeakCheck.RunBatch
    //         -logFile <file> [-leakCases a,b,c,d,e,t] [-leakGfx on,off]
    // Results: Logs/CabinetLightLeak/report.txt, table.csv, *.png.
    [InitializeOnLoad]
    public static class CabinetLightLeakCheck
    {
        const string QueueKey = "R1126.LeakCheck.Queue", ActiveKey = "R1126.LeakCheck.Active", ExitKey = "R1126.LeakCheck.Exit",
                     FailKey = "R1126.LeakCheck.Fail";
        const string Folder = "Logs/CabinetLightLeak";
        const int Width = 1600, Height = 900;
        const double Limit = 400.0;

        static CabinetLightLeakCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += AfterPlay;
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Cabinet Light Leak Check (Play)", false, 240)]
        public static void RunMenu() => Start("a,b,c,d,e,t", "on,off");

        public static void RunBatch()
        {
            string cases = "a,b,c,d,e,t", gfx = "on,off";
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "-leakCases") cases = args[i + 1];
                if (args[i] == "-leakGfx") gfx = args[i + 1];
            }
            Start(cases, gfx);
        }

        // A probe written and read back, and each of the mixer's Restore writes on its own (what lowers the ambient light).
        public static void ProbeRoundTripBatch()
        {
            Directory.CreateDirectory(Folder);
            var sb = new StringBuilder("probe round trip (edit mode)\n");
            EditorSceneManager.OpenScene(CoursePrefabMenu.TestScene, OpenSceneMode.Single);
            void Line(string what) => sb.AppendLine($"{what}: mode {RenderSettings.ambientMode} x{F(RenderSettings.ambientIntensity)} up {F(Eval(RenderSettings.ambientProbe)[0])}");
            Line("scene");
            var p = RenderSettings.ambientProbe;
            RenderSettings.ambientProbe = p; Line("probe written back");
            RenderSettings.ambientMode = RenderSettings.ambientMode; Line("mode written back");
            RenderSettings.ambientProbe = p; Line("probe again");
            RenderSettings.ambientSkyColor = RenderSettings.ambientSkyColor; Line("sky colour written back");
            RenderSettings.ambientProbe = p; Line("probe again");
            RenderSettings.ambientLight = RenderSettings.ambientLight; Line("flat colour written back");
            RenderSettings.ambientProbe = p; Line("probe again");
            RenderSettings.ambientIntensity = .8f; Line("intensity .8");
            RenderSettings.ambientProbe = p; Line("probe again");
            File.WriteAllText(Path.Combine(Folder, "roundtrip.txt"), sb.ToString());
            EditorApplication.Exit(0);
        }

        static void Start(string cases, string gfx)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, "report.txt"), "R1126 cabinet light leak check (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "), course prefab test scene in Play, offline.\n");
            File.WriteAllText(Path.Combine(Folder, "table.csv"),
                "case,gfx,step,label,sun,sunIntensity,sunColor,sunShadows,mixerSun,mixerCaptured,mixerSun0,ambientMode,ambientIntensity," +
                "ambUp,ambSide,ambDown,probe0Up,zones,renotes,fog,lightsOn,volumes,meanLuma,pawnLuma,floorLuma,pawnPixels\n");
            File.WriteAllText(Path.Combine(Folder, "trace.txt"), "");
            var queue = new List<string>();
            foreach (var c in cases.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                foreach (var g in gfx.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                    queue.Add(c.Trim() + ":" + g.Trim());
            SessionState.SetString(QueueKey, string.Join(";", queue));
            SessionState.SetBool(FailKey, false);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CoursePrefabMenu.TestScene) == null) CoursePrefabMenu.BuildScene();
            EditorSceneManager.OpenScene(CoursePrefabMenu.TestScene, OpenSceneMode.Single);
            NextPlay();
        }

        // The next case in its own Play session, or the end.
        static void NextPlay()
        {
            var queue = SessionState.GetString(QueueKey, "");
            if (string.IsNullOrEmpty(queue))
            {
                Log("done");
                if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetBool(FailKey, false) ? 1 : 0);
                return;
            }
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            EditorSceneManager.playModeStartScene = null;
            EditorApplication.isPlaying = true;
        }

        static void AfterPlay()
        {
            if (!SessionState.GetBool(ExitKey, false)) return;
            SessionState.SetBool(ExitKey, false);
            EditorApplication.delayCall += NextPlay;
        }

        // ------------------------------------------------------------------ one case in Play

        static IEnumerator steps;
        static double wakeAt, began;
        static string caseName, gfxName;
        static Camera cam;
        static Vector3 eye, aim;
        static bool holdCamera;

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                var queue = SessionState.GetString(QueueKey, "").Split(';').ToList();
                var head = queue[0].Split(':');
                queue.RemoveAt(0);
                SessionState.SetString(QueueKey, string.Join(";", queue));
                caseName = head[0];
                gfxName = head.Length > 1 ? head[1] : "on";
                began = EditorApplication.timeSinceStartup;
                if (gfxName == "off") GameGfx.Set(false);
                if (caseName == "e")
                {
                    KingsCabinetLighting.Enabled = false;
                    GfxMapLights.Maps.RemoveAll(m => m.Key == KingsCabinetLighting.SectionKey);
                }
                Log("");
                Log($"== case {caseName}, graphics upgrade {gfxName}");
                steps = Case(caseName);
                wakeAt = 0;
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) AfterPlay();
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (EditorApplication.timeSinceStartup - began > Limit) throw new InvalidOperationException("ran over " + Limit + " s");
                if (holdCamera) Hold();
                Trace();
                if (EditorApplication.timeSinceStartup < wakeAt) return;
                if (!steps.MoveNext()) { Stop(); return; }
                if (steps.Current is float wait) wakeAt = EditorApplication.timeSinceStartup + wait;
            }
            catch (Exception e)
            {
                Log("FAIL  " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                SessionState.SetBool(FailKey, true);
                Stop();
            }
        }

        static void Stop()
        {
            EditorApplication.update -= Tick;
            holdCamera = false;
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            EditorApplication.isPlaying = false;
        }

        static CoursePrefabTest test;

        static IEnumerator Case(string c)
        {
            // the scene up and course 1 built (CoursePrefabTest.Start), as when the user presses Play
            yield return 3f;
            test = Object.FindFirstObjectByType<CoursePrefabTest>();
            if (test == null) throw new InvalidOperationException("no CoursePrefabTest in " + CoursePrefabMenu.TestScene);
            TakeCamera();
            yield return .5f;
            int step = 0;
            if (c == "t")
            {
                Open("KingsCabinet");
                yield return 2f;
                foreach (var (name, at, next) in CabinetTour())
                {
                    Place(at, next);
                    yield return 3f;
                    Measure(++step, "cabinet " + name, at, next);
                    yield return .2f;
                }
                yield break;
            }
            // the gallery first (the user's flow: course 1, then key 9)
            Open("PortraitGallery");
            yield return 2f;
            foreach (var s in GallerySpots(++step)) { Place(s.at, s.next); yield return 4f; Measure(step, "gallery " + s.name + " (first)", s.at, s.next); }
            if (c == "a") yield break;
            if (c == "b" || c == "e" || c == "c")
            {
                Open("KingsCabinet");
                yield return 1f;
                if (c == "c") Place(new Vector3(0f, 0f, 8f), new Vector3(0f, 0f, 20f));    // the open yard, 22 m short of the building
                else Place(new Vector3(-6f, 0f, 36.5f), new Vector3(6f, 0f, 40f));       // the reception, inside the building
                if (c != "c") { eye = Frame(new Vector3(0f, 3f, 50f)); aim = Frame(new Vector3(10f, 1.5f, 50f)); }   // as the brief: (0, 3, 50)
                yield return 6f;
                Measure(++step, c == "c" ? "cabinet yard" : "cabinet inside", Vector3.zero, Vector3.zero, false);
            }
            if (c == "d")
            {
                Open("RoyalKitchen");
                yield return 1f;
                Place(new Vector3(7f, 0f, 50f), new Vector3(7f, 0f, 62f));
                eye = Frame(new Vector3(7f, 3f, 56f)); aim = Frame(new Vector3(7f, 1.5f, 66f));
                yield return 6f;
                Measure(++step, "kitchen inside", Vector3.zero, Vector3.zero, false);
            }
            Open("PortraitGallery");
            yield return 2f;
            foreach (var s in GallerySpots(++step)) { Place(s.at, s.next); yield return 4f; Measure(step, "gallery " + s.name + " (after)", s.at, s.next); }
            // and once more a while later (anything that comes back late)
            yield return 6f;
            var last = GallerySpots(++step)[0];
            Place(last.at, last.next);
            yield return 2f;
            Measure(step, "gallery " + last.name + " (after +8 s)", last.at, last.next);
        }

        struct Spot { public string name; public Vector3 at, next; }

        static Spot[] GallerySpots(int step) => new[]
        {
            new Spot { name = "foyer", at = new Vector3(0f, 0f, 12f), next = new Vector3(0f, 0f, 24f) },
            new Spot { name = "hall", at = new Vector3(0f, 0f, 58f), next = new Vector3(0f, 0f, 70f) },
        };

        // The cabinet's rooms along the way (frame coordinates: where a pawn stands, a point further on that it faces).
        static List<(string, Vector3, Vector3)> CabinetTour()
        {
            Vector3 P(float r, float deg, float y, float cx, float cz)
            {
                var p = KingsCabinetBuilder.Polar(cx, cz, r, deg);
                return new Vector3(p.x, y, p.y);
            }
            float zs = (KingsCabinetBuilder.ScribeZ0 + KingsCabinetBuilder.ScribeZ1) * .5f;
            float zn = (KingsCabinetBuilder.NorthLegZ0 + KingsCabinetBuilder.NorthLegZ1) * .5f;
            float fx = KingsCabinetBuilder.FanX, fz = KingsCabinetBuilder.FanZ, fr = KingsCabinetBuilder.FanR;
            float mx = KingsCabinetBuilder.MoonX, mz = KingsCabinetBuilder.MoonZ, mr = KingsCabinetBuilder.MoonR;
            return new List<(string, Vector3, Vector3)>
            {
                ("yard", new Vector3(0f, 0f, 10f), new Vector3(0f, 0f, 22f)),
                ("reception", new Vector3(-8f, 0f, 36.5f), new Vector3(6f, 0f, 38f)),
                ("fan step 1", P(fr, 300f, KingsCabinetBuilder.Step1, fx, fz), P(fr, 335f, KingsCabinetBuilder.Step1, fx, fz)),
                ("fan step 2", P(fr, 15f, KingsCabinetBuilder.Step2, fx, fz), P(fr, 48f, KingsCabinetBuilder.Step2, fx, fz)),
                ("scriptorium floor", new Vector3(10f, KingsCabinetBuilder.LoftY, zs), new Vector3(-2f, KingsCabinetBuilder.LoftY, zs)),
                ("before the ink wall", new Vector3(-8f, KingsCabinetBuilder.LoftY, zs), new Vector3(KingsCabinetBuilder.InkWallX, KingsCabinetBuilder.LoftY, zs)),
                ("half-moon gallery", P(mr, 212f, KingsCabinetBuilder.UpperY, mx, mz), P(mr, 148f, KingsCabinetBuilder.UpperY, mx, mz)),
                ("ministers' gallery", new Vector3(-12f, KingsCabinetBuilder.UpperY, zn), new Vector3(0f, KingsCabinetBuilder.UpperY, zn)),
                ("the well (ledge)", new Vector3(6.5f, KingsCabinetBuilder.BenchY, 95f), new Vector3(20f, KingsCabinetBuilder.BenchY, 95f)),
                ("the King's room", new Vector3(12f, KingsCabinetBuilder.KingY, 108f), new Vector3(26f, KingsCabinetBuilder.KingY, 108f)),
            };
        }

        static void Open(string key)
        {
            var entries = typeof(CoursePrefabTest).GetField("entries", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(test) as IList;
            for (int i = 0; i < entries.Count; i++)
            {
                var prefab = entries[i].GetType().GetField("prefab").GetValue(entries[i]) as GameObject;
                if (prefab != null && prefab.name.Contains(key))
                {
                    test.Select(i);
                    Log($"   key {i + 1}: {prefab.name}");
                    return;
                }
            }
            throw new InvalidOperationException("no course named " + key);
        }

        // ------------------------------------------------------------------ the camera

        static void TakeCamera()
        {
            foreach (var o in Object.FindObjectsByType<OrbitCamera>(FindObjectsSortMode.None)) o.enabled = false;
            cam = Camera.main;
            if (cam == null) throw new InvalidOperationException("no main camera");
            holdCamera = true;
        }

        static Vector3 Frame(Vector3 local) => test.Current != null ? test.Current.transform.TransformPoint(local) : local;

        // The game's camera behind a pawn standing at `at` and facing `next` (6 m back, 2.2 m up, looking at its middle).
        static void Place(Vector3 at, Vector3 next)
        {
            var foot = Ground(Frame(at));
            var way = Frame(next) - Frame(at);
            way.y = 0f;
            way = way.sqrMagnitude > 1e-4f ? way.normalized : Vector3.forward;
            eye = foot - way * 6f + Vector3.up * 2.2f;
            aim = foot + Vector3.up * .6f;
            Hold();
        }

        static Vector3 Ground(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 2.5f, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore)) return hit.point;
            return p;
        }

        static void Hold()
        {
            if (cam == null) return;
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(aim - eye, Vector3.up));
            cam.fieldOfView = 60f;
        }

        // ------------------------------------------------------------------ measuring

        static readonly Type MixerType = typeof(ZoneLight).Assembly.GetType("ChessFight.Game.ZoneLightMixer");

        static object Mixer()
        {
            var f = MixerType?.GetField("runner", BindingFlags.Static | BindingFlags.NonPublic);
            return f?.GetValue(null);
        }

        static T MixerField<T>(object mixer, string name)
        {
            var f = MixerType?.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            return mixer != null && f != null ? (T)f.GetValue(mixer) : default;
        }

        static readonly Vector3[] Dirs = { Vector3.up, Vector3.right, Vector3.down };

        static float[] Eval(SphericalHarmonicsL2 sh)
        {
            var got = new Color[3];
            sh.Evaluate(Dirs, got);
            return got.Select(c => .2126f * c.r + .7152f * c.g + .0722f * c.b).ToArray();
        }

        static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        static string C(Color c) => $"({F(c.r)} {F(c.g)} {F(c.b)})";

        static void Measure(int step, string label, Vector3 pawnAt, Vector3 next, bool pawn = true)
        {
            Hold();
            var inv = CultureInfo.InvariantCulture;
            var sun = RenderSettings.sun;
            var mixer = Mixer();
            bool captured = MixerField<bool>(mixer, "captured");
            float sun0 = MixerField<float>(mixer, "sunIntensity0");
            var probe0 = MixerField<SphericalHarmonicsL2>(mixer, "probe0");
            var amb = Eval(RenderSettings.ambientProbe);
            var amb0 = captured ? Eval(probe0) : new float[] { -1f, -1f, -1f };
            var zoneList = typeof(ZoneLight).GetField("zones", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null) as IList;
            var zones = new StringBuilder();
            foreach (ZoneLight z in zoneList) zones.Append(zones.Length > 0 ? " | " : "").Append(z.Name).Append('=').Append(F(z.Weight));
            int lightsOn = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l => l.isActiveAndEnabled && l.intensity > 0f);
            var directional = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.type == LightType.Directional)
                .Select(l => $"{l.name}:{F(l.intensity)}{(l.isActiveAndEnabled ? "" : "(off)")}");
            var volumes = new StringBuilder();
#if CF_URP
            foreach (var v in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
                if (v.isActiveAndEnabled && v.isGlobal && v.weight > .001f)
                    volumes.Append(volumes.Length > 0 ? " | " : "").Append(v.name).Append('=').Append(F(v.weight)).Append("/p").Append(F(v.priority));
#endif
            string fog = RenderSettings.fog ? $"{RenderSettings.fogMode} {F(RenderSettings.fogStartDistance)}-{F(RenderSettings.fogEndDistance)} {C(RenderSettings.fogColor)}" : "off";
            string name = $"{caseName}_{gfxName}_{step:00}_{Slug(label)}";

            // the picture with a stand-in white pawn, and without it (the pawn's pixels are where the two differ)
            GameObject stand = pawn ? StandIn(Ground(Frame(pawnAt)), Frame(next) - Frame(pawnAt)) : null;
            var with = Render();
            float meanLuma = Mean(with, null), pawnLuma = -1f, floorLuma;
            int pawnPixels = 0;
            if (stand != null)
            {
                stand.SetActive(false);
                var without = Render();
                var mask = new bool[with.Length];
                for (int i = 0; i < with.Length; i++)
                {
                    var a = with[i]; var b = without[i];
                    mask[i] = Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b) > 24;
                    if (mask[i]) pawnPixels++;
                }
                pawnLuma = pawnPixels > 50 ? Mean(with, mask) : -1f;
                Object.Destroy(stand);
            }
            // the floor: the lower middle of the picture (in front of the pawn, toward the camera)
            floorLuma = Region(with, .3f, .7f, .05f, .25f);
            Save(with, name);

            string line = string.Join(",", new[]
            {
                caseName, gfxName, step.ToString(inv), Q(label), Q(sun != null ? sun.name : "-"), F(sun != null ? sun.intensity : -1f),
                Q(sun != null ? C(sun.color) : "-"), sun != null ? sun.shadows.ToString() : "-", Q(ZoneLight.Sun != null ? ZoneLight.Sun.name : "-"),
                captured.ToString(), F(sun0), RenderSettings.ambientMode.ToString(), F(RenderSettings.ambientIntensity),
                F(amb[0]), F(amb[1]), F(amb[2]), F(amb0[0]), Q(zones.ToString()), ZoneLight.Renotes.ToString(inv), Q(fog), lightsOn.ToString(inv),
                Q(volumes.ToString()), F(meanLuma), F(pawnLuma), F(floorLuma), pawnPixels.ToString(inv),
            });
            File.AppendAllText(Path.Combine(Folder, "table.csv"), line + "\n");
            Log($"   [{step}] {label}: sun {(sun != null ? sun.name + " " + F(sun.intensity) + " " + C(sun.color) + " " + sun.shadows : "-")}" +
                $" (directional: {string.Join(", ", directional)}); mixer captured {captured}, sun0 {F(sun0)}, probe0 up {F(amb0[0])}" +
                $"; ambient {RenderSettings.ambientMode} x{F(RenderSettings.ambientIntensity)} up/side/down {F(amb[0])}/{F(amb[1])}/{F(amb[2])}" +
                $"; zones [{zones}]; renotes {ZoneLight.Renotes}; fog {fog}; lights on {lightsOn}; volumes [{volumes}]" +
                $"; picture mean {F(meanLuma)}, white pawn {F(pawnLuma)} ({pawnPixels} px), floor {F(floorLuma)} -> {name}.png");
        }

        // Every change of the scene-wide light between ticks, one line each (what moved the ambient light and when).
        static string traced = "";

        static void Trace()
        {
            var mixer = Mixer();
            bool captured = MixerField<bool>(mixer, "captured");
            var amb = Eval(RenderSettings.ambientProbe);
            var amb0 = captured ? Eval(MixerField<SphericalHarmonicsL2>(mixer, "probe0")) : new float[] { -1f, -1f, -1f };
            var zoneList = typeof(ZoneLight).GetField("zones", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null) as IList;
            var zones = new StringBuilder();
            foreach (ZoneLight z in zoneList) zones.Append(zones.Length > 0 ? " | " : "").Append(z.Name).Append('=').Append(F(z.Weight));
            var sun = RenderSettings.sun;
            string now = $"probe up {F(amb[0])}, mode {RenderSettings.ambientMode}, captured {captured}, probe0 up {F(amb0[0])}, " +
                         $"sun {(sun != null ? F(sun.intensity) : "-")}, zones [{zones}], renotes {ZoneLight.Renotes}";
            if (now == traced) return;
            traced = now;
            File.AppendAllText(Path.Combine(Folder, "trace.txt"),
                $"{caseName}/{gfxName} frame {Time.frameCount} t {F(Time.unscaledTime)}: {now}\n");
        }

        static string Q(string s) => "\"" + s.Replace("\"", "'") + "\"";

        static string Slug(string s)
        {
            var sb = new StringBuilder();
            foreach (char ch in s.ToLowerInvariant()) sb.Append(char.IsLetterOrDigit(ch) ? ch : '_');
            return sb.ToString().Trim('_');
        }

        // The game's Pawn Rush pawn as modelled (GfxShots' stand-in), standing at `foot` facing `way`.
        static GameObject StandIn(Vector3 foot, Vector3 way)
        {
            var prefab = Resources.Load<GameObject>("PieceModels/PawnRush/Pawn");
            var skin = prefab != null ? prefab.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            if (skin == null || skin.sharedMesh == null) return null;
            var mesh = skin.sharedMesh;
            var size = mesh.bounds.size;
            var upright = size.z > size.y * 1.3f ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.identity;
            float scale = 1f / Mathf.Max(.01f, upright == Quaternion.identity ? size.y : size.z);
            way.y = 0f;
            if (way.sqrMagnitude < 1e-4f) way = Vector3.forward;
            var go = new GameObject("Leak check pawn");
            go.transform.SetPositionAndRotation(foot, Quaternion.LookRotation(-way.normalized, Vector3.up) * upright);   // facing the camera
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = skin.sharedMaterials;
            go.transform.position += Vector3.up * (foot.y - r.bounds.min.y);
            return go;
        }

        static Color32[] Render()
        {
            Hold();
            var texture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            var before = RenderTexture.active;
            float aspect = cam.aspect;
            Texture2D picture = null;
            try
            {
                texture.Create();
                cam.aspect = (float)Width / Height;
                var request = new RenderPipeline.StandardRequest { destination = texture };
                if (GraphicsSettings.currentRenderPipeline != null && RenderPipeline.SupportsRenderRequest(cam, request))
                    RenderPipeline.SubmitRenderRequest(cam, request);
                else { var t = cam.targetTexture; cam.targetTexture = texture; cam.Render(); cam.targetTexture = t; }
                RenderTexture.active = texture;
                picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
                picture.Apply();
                return picture.GetPixels32();
            }
            finally
            {
                cam.aspect = aspect;
                RenderTexture.active = before;
                if (picture != null) Object.DestroyImmediate(picture);
                texture.Release();
                Object.DestroyImmediate(texture);
            }
        }

        static float Luma(Color32 c) => .2126f * c.r + .7152f * c.g + .0722f * c.b;

        static float Mean(Color32[] px, bool[] mask)
        {
            double sum = 0; int n = 0;
            for (int i = 0; i < px.Length; i++)
                if (mask == null || mask[i]) { sum += Luma(px[i]); n++; }
            return n > 0 ? (float)(sum / n) : -1f;
        }

        // Mean luma of a region given in fractions of the picture (y from the bottom).
        static float Region(Color32[] px, float x0, float x1, float y0, float y1)
        {
            double sum = 0; int n = 0;
            for (int y = (int)(y0 * Height); y < (int)(y1 * Height); y++)
                for (int x = (int)(x0 * Width); x < (int)(x1 * Width); x++) { sum += Luma(px[y * Width + x]); n++; }
            return n > 0 ? (float)(sum / n) : -1f;
        }

        static void Save(Color32[] px, string name)
        {
            var t = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            try
            {
                t.SetPixels32(px);
                t.Apply();
                File.WriteAllBytes(Path.Combine(Folder, name + ".png"), t.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(t); }
        }

        static void Log(string value)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, "report.txt"), value + "\n");
            if (value.Length > 0) Debug.Log("[CabinetLightLeak] " + value);
        }
    }
}

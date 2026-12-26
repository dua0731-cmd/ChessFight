using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Reflection;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // Pictures of the royal jewel workshop (왕실 세공실) in Play Mode, so the Blender models are in them (R1123, 2026-12-22): the
    // ice pond's RoyalIcePondPlayShots. Play in an empty scene, the section prefab placed, the dressing given a moment, then
    // for each picture the obstacle clock held at a fixed time and a render, with what it drew. Offline, nobody in it, no
    // map lighting yet. Pictures only - nothing is judged, nothing in the project is changed. Run it on the copy
    // (Tools/Run-RoyalJewelWorkshop.ps1 -Shots [-Grey] [-NoLod] [-ZFight] [-ZFix] [-Pick names]), never in the user's Editor.
    // The views are jw_map.py's (stills/final), so a Unity picture lies beside its Blender one.
    // -Fps (-jwFps): after the pictures the camera flies the way and the frame times are written (its own window's size).
    // Results: Logs/RoyalJewelWorkshopShots/*.png and shots.txt.
    [InitializeOnLoad]
    public static partial class RoyalJewelWorkshopPlayShots
    {
        const string ActiveKey = "ChessFight.R1123.JewelShots.Play", ExitKey = "ChessFight.R1123.JewelShots.Exit",
                     PickKey = "ChessFight.R1123.JewelShots.Pick", MadeKey = "ChessFight.R1123.JewelShots.Made",
                     GreyKey = "ChessFight.R1123.JewelShots.Grey", NoLodKey = "ChessFight.R1123.JewelShots.NoLod",
                     ZFightKey = "ChessFight.R1123.JewelShots.ZFight", ZFixKey = "ChessFight.R1123.JewelShots.ZFix",
                     FpsKey = "ChessFight.R1123.JewelShots.Fps";
        const string Folder = "Logs/RoyalJewelWorkshopShots", Report = "shots.txt";
        const double Limit = 500.0;
        const int Width = 1600, Height = 900;

        // eye and target in the builder's frame (RoyalJewelWorkshopBuilder.FrameName: the ice at y 0, the bank's floors at 4.4)
        struct Shot
        {
            public string name, parts;
            public Vector3 eye, target;
            public float fov;
            public double time;
        }

        static Shot S(string name, string parts, double time, Vector3 eye, Vector3 target, float fov) =>
            new Shot { name = name, parts = parts, time = time, eye = eye, target = target, fov = fov };

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static readonly Shot[] All =
        {
            S("jw_jwx01", "map", 1.0, V(-4f, 7f, 0.8f), V(-17f, -7f, 7f), 66f),
            S("jw_jwx01b", "map", 1.0, V(-22f, 7f, 10f), V(-29f, -7f, 22f), 66f),
            S("jw_jwx02", "map", 1.0, V(18f, 9f, 57f), V(14f, 8f, 72f), 70f),
            S("jw_jwx03", "map", 1.0, V(31f, 13.5f, 72f), V(18f, 8f, 96f), 66f),
            S("jw_jwx04", "map", 1.0, V(27f, 28f, 119f), V(10f, 19f, 131f), 60f),
            S("jw_entry", "map", 1.0, V(4f, 5.5f, -4f), V(-16f, -1f, 14f), 66f),
            S("jw_claws", "map", 1.0, V(-15f, 7f, 7f), V(-25f, 1f, 24f), 66f),
            S("jw_saws", "map", 1.0, V(22f, 9.5f, 41f), V(28f, 4.4f, 56f), 66f),
            S("jw_row2", "map", 1.0, V(-4f, 13f, 92f), V(16f, 13f, 106f), 70f),
            S("jw_polish", "map", 1.0, V(12f, 26f, 104f), V(26f, 15f, 119f), 60f),
            S("jw_hall_south", "map", 1.0, V(-28f, 30f, 5f), V(14f, 6f, 90f), 72f),
            S("jw_hall_north", "map", 1.0, V(-26f, 33f, 132f), V(14f, 4f, 40f), 72f),
            S("jw_east_wall", "map", 1.0, V(-26f, 16f, 66f), V(32f, 21f, 78f), 70f),
            S("jw_yard", "map", 1.0, V(-28f, 14f, 33f), V(-2f, 0f, 8f), 72f),
            S("jw_crown", "map", 1.0, V(6f, 24f, 119f), V(0f, 20.8f, 129f), 55f),
            S("jw_start", "map", 1.0, V(0f, 3.2f, -3f), V(-3f, 1.4f, 12f), 70f),
            S("jw_sky", "map", 1.0, V(-3f, 3f, 45f), V(0f, 38f, 90f), 80f),
            S("jw_cushion", "map", 1.0, V(2.6f, 23.2f, 125.4f), V(0f, 21.6f, 128f), 45f),
            S("jw_crown_near", "map", 1.0, V(3.4f, 23.1f, 128.3f), V(0f, 22.5f, 128f), 40f),
            S("jw_crown_land", "map", 1.0, V(8.5f, 22.2f, 129.5f), V(0f, 22.2f, 128f), 60f),
            S("jw_end_over", "map", 1.0, V(12.8f, 25.4f, 124.2f), V(8.9f, 20.9f, 127.6f), 40f),
            S("jw_end_side", "map", 1.0, V(11.5f, 22.4f, 121.6f), V(8.6f, 20.9f, 127f), 45f),
            S("jw_end_shelf", "map", 1.0, V(19.5f, 19.4f, 111.5f), V(22.5f, 18.6f, 117.6f), 50f),
            S("jw_cap", "map", 1.0, V(20.6f, 3.2f, 40.4f), V(23.4f, 2.6f, 42.4f), 50f),
            S("jw_lintel", "map", 1.0, V(-4f, 22.2f, 130f), V(-4f, 23.4f, 137f), 75f),
            S("jw_under", "map", 1.0, V(2f, 1.5f, 78f), V(18f, 7f, 96f), 70f),
            S("jw_wall", "map", 1.0, V(-20f, 6f, 52f), V(-32f, 6f, 60f), 60f),
            S("jw_sieve", "map", 1.0, V(-6f, 3.2f, 1.5f), V(-13f, -0.5f, 7f), 60f),
            S("jw_arms", "map", 1.0, V(14f, 13.5f, 82f), V(18f, 15f, 94f), 55f),
            S("jw_mirror", "map", 1.0, V(14f, 12f, 68f), V(8f, 11f, 75f), 50f),
            S("jw_prism", "map", 1.0, V(22f, 15.8f, 108.5f), V(26.5f, 13.6f, 114.5f), 60f),
            S("jw_hoop", "map", 1.0, V(24f, 6.2f, 47f), V(30f, 6f, 53f), 62f),
            S("jw_pit2", "map", 1.0, V(-23.5f, 2.2f, 12f), V(-29f, -6f, 24f), 70f),
            S("jw_bench", "map", 1.0, V(27.5f, 15.3f, 111.5f), V(31.6f, 14f, 108.6f), 55f),
            S("jw_counter", "map", 1.0, V(1f, 2.2f, 8.5f), V(7f, 1.2f, 3.5f), 55f),
            S("jw_wells", "map", 1.0, V(14f, 4.6f, 88f), V(18f, 6.5f, 98f), 60f),
        };

        static IEnumerable<Shot> AllShots()
        {
            foreach (var s in All) yield return s;
            foreach (var f in typeof(RoyalJewelWorkshopPlayShots).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
                if (f.FieldType == typeof(Shot[]) && f.Name != nameof(All) && f.GetValue(null) is Shot[] list)
                    foreach (var s in list) yield return s;
        }

        static readonly List<Shot> todo = new List<Shot>();
        static GameObject placed;
        static Transform frame;
        static Camera camera;
        static double began, placedAt, waitUntil;
        static int index, frames, made;
        static bool grey, noLod, zfight, zfix, fps;

        static RoyalJewelWorkshopPlayShots()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += Finish;
        }

        static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        static void Log(string value)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), value + "\n");
            if (value.Length > 0) Debug.Log("[RoyalJewelWorkshopShots] " + value);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Jewel Workshop Pictures (Play)", false, 219)]
        public static void RunMenu() => Run("", false, false);

        public static void RunBatch()
        {
            string pick = "";
            bool withGrey = false, noLod = false;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-jwShots" && i + 1 < args.Length) pick = args[i + 1];
                if (args[i] == "-jwGrey") withGrey = true;
                if (args[i] == "-jwNoLod") noLod = true;
                if (args[i] == "-jwZFight") SessionState.SetBool(ZFightKey, true);   // step 8: RoyalJewelWorkshopZFight after the pictures
                if (args[i] == "-jwFps") SessionState.SetBool(FpsKey, true);
                if (args[i] == "-jwZFix") SessionState.SetBool(ZFixKey, true);       // the same without the pushes, and the pushes
            }
            Run(pick, withGrey, noLod);
        }

        static void Run(string pick, bool withGrey, bool noLod)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), "\nR1123 royal jewel workshop pictures in Play (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "), offline, nobody in it. Pick: " +
                (string.IsNullOrWhiteSpace(pick) ? "all" : pick) + (withGrey ? ", grey box (-jwGrey)" : "") + (noLod ? ", no far halves (-jwNoLod)" : "") + "\n");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetString(PickKey, pick ?? "");
            SessionState.SetBool(GreyKey, withGrey);
            SessionState.SetBool(NoLodKey, noLod);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(MadeKey, -1);
            EditorApplication.isPlaying = true;
        }

        static bool Wanted(Shot s, string[] tokens)
        {
            if (tokens.Length == 0) return true;
            var parts = s.parts.Split(' ');
            foreach (var t in tokens)
            {
                if (s.name.StartsWith(t, StringComparison.OrdinalIgnoreCase)) return true;
                foreach (var p in parts) if (string.Equals(p, t, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                var tokens = SessionState.GetString(PickKey, "").Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries);
                todo.Clear();
                foreach (var s in AllShots()) if (Wanted(s, tokens)) todo.Add(s);
                placed = null; frame = null; camera = null;
                index = -1; frames = 0; made = 0;
                grey = SessionState.GetBool(GreyKey, false);
                RoyalJewelWorkshopDressing.Enabled = !grey;
                noLod = SessionState.GetBool(NoLodKey, false);
                RoyalJewelWorkshopDressing.LodOn = !noLod;
                zfight = SessionState.GetBool(ZFightKey, false);
                SessionState.EraseBool(ZFightKey);
                fps = SessionState.GetBool(FpsKey, false);
                SessionState.EraseBool(FpsKey);
                flown = 0; flyTimes.Clear(); flyAt.Clear();
                zfix = SessionState.GetBool(ZFixKey, false);
                SessionState.EraseBool(ZFixKey);
                RoyalJewelWorkshopDressing.ZFixOn = !zfix;
                began = EditorApplication.timeSinceStartup;
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) Finish();
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (EditorApplication.timeSinceStartup - began > Limit) throw new InvalidOperationException("ran over " + Limit + " s");
                if (placed == null)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoyalJewelWorkshopValidation.SectionPrefab);
                    placed = Object.Instantiate(prefab);
                    placedAt = Time.timeAsDouble;
                    Stage();
                    return;
                }
                frames++;
                if (index < 0)
                {
                    if (frames < 10 || Time.timeAsDouble - placedAt < .5) return;
                    var content = placed.transform.Find(RoyalJewelWorkshopSection.ContentName) ?? placed.transform;
                    frame = content.Find(RoyalJewelWorkshopBuilder.FrameName) ?? content;
                    var dressing = placed.GetComponentInChildren<RoyalJewelWorkshopDressing>(true);
                    // and RoyalJewelWorkshopDressing.ZFix's pushes all in (spread over the first frames)
                    if (dressing != null && RoyalJewelWorkshopDressing.Enabled && !dressing.ZFixDone) return;
                    Log(grey ? "grey box (dressing off) - " + todo.Count + " pictures"
                        : dressing != null ? "dressing on: " + dressing.Models.Count + " models, " + dressing.Covered.Count +
                                             " grey pieces covered - " + todo.Count + " pictures"
                        : "NO DRESSING: the pictures show the grey box");
                    Next();
                    return;
                }
                if (index >= todo.Count)
                {
                    if (fps && Flying()) return;
                    if (zfight || zfix)
                    {
                        // step 8: faces in one plane over each other, as drawn now (the clock where the last picture held it)
                        var content = placed.transform.Find(RoyalJewelWorkshopSection.ContentName) ?? placed.transform;
                        Log(grey ? "z-fighting: skipped with -jwGrey" : RoyalJewelWorkshopZFight.Scan(content, Folder, zfix));
                        zfight = zfix = false;
                        RoyalJewelWorkshopDressing.ZFixOn = true;
                    }
                    Stop();
                    return;
                }
                if (frames < 4 || Time.timeAsDouble < waitUntil) return;
                Take(todo[index]);
                if (zfight || zfix)
                {
                    if (index == 0) FlickerControl(todo[index]);
                    Flicker(todo[index]);
                }
                Next();
            }
            catch (Exception e)
            {
                Log("FAIL  " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                Stop();
            }
        }

        // The game camera's height and lag along the section's progress path, one frame a step, drawn at 1920 x 1080: what a
        // frame costs with everything of the map in it but people, lights and effects. A copy in batch mode: compare runs
        // with each other (-Grey, -NoLod), not with the user's screen.
        const int FlySteps = 600;
        static int flown;
        static readonly List<double> flyTimes = new List<double>();
        static readonly List<Vector3> flyAt = new List<Vector3>();
        static readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
        static RenderTexture flyTo;

        static bool Flying()
        {
            var path = placed.GetComponentInChildren<ProgressPath>(true);
            if (path == null || flown > FlySteps)
            {
                if (flyTimes.Count > 0)
                {
                    var sorted = new List<double>(flyTimes);
                    sorted.Sort();
                    double sum = 0;
                    foreach (var t in sorted) sum += t;
                    int worst = flyTimes.IndexOf(sorted[sorted.Count - 1]);
                    Log("frames along the way" + (grey ? " (grey box)" : "") + (noLod ? " (no far halves)" : "") + ": " + sorted.Count + " at 1920 x 1080, average " +
                        F(sum / sorted.Count) + " ms (" + F(1000.0 * sorted.Count / sum) + " fps), median " + F(sorted[sorted.Count / 2]) + " ms, slowest 5 % over " +
                        F(sorted[sorted.Count * 95 / 100]) + " ms, worst " + F(sorted[sorted.Count - 1]) + " ms at " + flyAt[worst]);
                }
                if (flyTo != null) { camera.targetTexture = null; camera.enabled = false; flyTo.Release(); flyTo = null; }
                fps = false;
                return false;
            }
            if (flyTo == null)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                flyTo = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
                flyTo.Create();
                camera.targetTexture = flyTo;
                camera.aspect = 1920f / 1080f;
                camera.fieldOfView = 60f;
                ObstacleClock.Use(null);
            }
            else if (flown > 20)      // the first frames load shaders and textures
            {
                // wait until the graphics card is done with the last frame
                var before = RenderTexture.active;
                RenderTexture.active = flyTo;
                var one = new Texture2D(1, 1, TextureFormat.RGB24, false);
                one.ReadPixels(new Rect(0f, 0f, 1f, 1f), 0, 0);
                RenderTexture.active = before;
                Object.DestroyImmediate(one);
                flyTimes.Add(watch.Elapsed.TotalMilliseconds);
                flyAt.Add(frame.InverseTransformPoint(camera.transform.position));
            }
            float u = Mathf.Clamp01((flown - 20) / (float)(FlySteps - 20));
            Vector3 at = WayPoint(path, u), ahead = WayPoint(path, Mathf.Min(1f, u + .03f)), way = ahead - at;
            way.y = 0f;
            way = way.sqrMagnitude > .01f ? way.normalized : camera.transform.forward;
            camera.transform.position = at - way * 5f + Vector3.up * 3.2f;
            camera.transform.rotation = Quaternion.LookRotation(at + Vector3.up * 1.2f - camera.transform.position, Vector3.up);
            camera.enabled = true;
            flown++;
            watch.Restart();
            return true;
        }

        static Vector3[] way;

        static Vector3 WayPoint(ProgressPath path, float u)
        {
            if (way == null) way = path.World(0).ToArray();
            float total = 0f;
            for (int i = 1; i < way.Length; i++) total += Vector3.Distance(way[i - 1], way[i]);
            float left = u * total;
            for (int i = 1; i < way.Length; i++)
            {
                float d = Vector3.Distance(way[i - 1], way[i]);
                if (left <= d) return Vector3.Lerp(way[i - 1], way[i], d > 0f ? left / d : 0f);
                left -= d;
            }
            return way[way.Length - 1];
        }

        static void Next()
        {
            index++;
            frames = 0;
            if (index >= todo.Count) return;
            double at = todo[index].time;
            ObstacleClock.Use(() => at);
            waitUntil = Time.timeAsDouble + .15;
        }

        static void Stage()
        {
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
            var sun = new GameObject("Shots sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.25f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
            RenderSettings.sun = sun;
            camera = new GameObject("Shots camera").AddComponent<Camera>();
#if CF_URP
            var look = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();   // the game's own smoothing (GameLook)
            look.renderPostProcessing = true;
            look.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            look.antialiasingQuality = AntialiasingQuality.High;
#endif
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.nearClipPlane = .1f; camera.farClipPlane = 800f;
            camera.enabled = false;
        }

        static void Take(Shot s)
        {
            Vector3 eye = frame.TransformPoint(s.eye), target = frame.TransformPoint(s.target);
            camera.transform.position = eye;
            camera.transform.rotation = Quaternion.LookRotation(target - eye, Vector3.up);
            camera.fieldOfView = s.fov;
            camera.aspect = (float)Width / Height;
            string name = s.name + (grey ? "_grey" : "") + (noLod ? "_nolod" : "");
            var texture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            var before = RenderTexture.active;
            Texture2D picture = null;
            try
            {
                texture.Create();
                var request = new RenderPipeline.StandardRequest { destination = texture };
                if (GraphicsSettings.currentRenderPipeline != null && RenderPipeline.SupportsRenderRequest(camera, request))
                    RenderPipeline.SubmitRenderRequest(camera, request);
                else { camera.targetTexture = texture; camera.Render(); camera.targetTexture = null; }
                RenderTexture.active = texture;
                picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
                picture.Apply();
                File.WriteAllBytes(Path.Combine(Folder, name + ".png"), picture.EncodeToPNG());
                made++;
                Drawn(out long triangles, out int meshes, out string most);
                Log("      picture " + name + ".png (" + s.parts + ", clock " + F(s.time) + " s) - drew " +
                    triangles.ToString("N0", CultureInfo.InvariantCulture) + " triangles in " + meshes + " renderers" + most);
            }
            finally
            {
                RenderTexture.active = before;
                if (picture != null) Object.DestroyImmediate(picture);
                texture.Release();
                Object.DestroyImmediate(texture);
            }
        }

        // With -ZFight / -ZFix, what really flickers from each view (12-22, the user: "z-fighting검사 실시 해"): the same frame
        // drawn again with the near plane a few per cent off. Nothing moves on screen by that, only the depths round another
        // way, so a pixel that changes is two faces the depth test cannot tell apart. The sun's shadows are off for it: their
        // cascades are fitted to the near plane, so their edges changed too. flicker_<view>.png marks the pixels red.
        const int FlickerDraws = 8, FlickerStep = 10;

        // The test's own test: two boards of different sizes in one plane, a red and a white, before the first view's camera. It
        // must find them ("flicker CONTROL ..."); the map's counts mean nothing if it does not.
        static void FlickerControl(Shot s)
        {
            var boards = new List<Object>();
            try
            {
                for (int i = 0; i < 2; i++)
                {
                    var board = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    var paint = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = i == 0 ? Color.red : Color.white };
                    boards.Add(board); boards.Add(paint);
                    board.GetComponent<MeshRenderer>().sharedMaterial = paint;
                    var way = camera.transform.rotation * Quaternion.Euler(25f, 35f, 0f);
                    board.transform.SetPositionAndRotation(camera.transform.position + camera.transform.forward * 6f + way * new Vector3(i * .37f, i * .21f, 0f),
                                                           way * Quaternion.Euler(0f, 0f, i * 17f));
                    board.transform.localScale = new Vector3(2f + i * .7f, 1.5f + i * .4f, 1f);
                }
                Flicker(new Shot { name = "CONTROL " + s.name });
            }
            finally { foreach (var o in boards) Object.DestroyImmediate(o); }
        }

        static void Flicker(Shot s)
        {
#if CF_URP
            var look = camera.GetComponent<UniversalAdditionalCameraData>();
            var smoothing = look.antialiasing;
#endif
            float near = camera.nearClipPlane;
            var texture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            var picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            var active = RenderTexture.active;
            Color32[] first = null;
            var low = new Color32[0]; var high = new Color32[0];
            try
            {
#if CF_URP
                look.antialiasing = AntialiasingMode.None;
#endif
                RenderSettings.sun.shadows = LightShadows.None;
                texture.Create();
                for (int i = 0; i < FlickerDraws; i++)
                {
                    camera.nearClipPlane = near * (1f + i * .0137f);
                    var request = new RenderPipeline.StandardRequest { destination = texture };
                    if (GraphicsSettings.currentRenderPipeline != null && RenderPipeline.SupportsRenderRequest(camera, request))
                        RenderPipeline.SubmitRenderRequest(camera, request);
                    else { camera.targetTexture = texture; camera.Render(); camera.targetTexture = null; }
                    RenderTexture.active = texture;
                    picture.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
                    var now = picture.GetPixels32();
                    if (first == null) { first = now; low = (Color32[])now.Clone(); high = (Color32[])now.Clone(); continue; }
                    for (int k = 0; k < now.Length; k++)
                    {
                        low[k] = new Color32(Math.Min(low[k].r, now[k].r), Math.Min(low[k].g, now[k].g), Math.Min(low[k].b, now[k].b), 255);
                        high[k] = new Color32(Math.Max(high[k].r, now[k].r), Math.Max(high[k].g, now[k].g), Math.Max(high[k].b, now[k].b), 255);
                    }
                }
                int count = 0;
                var at = new Dictionary<(int, int), int>();
                for (int k = 0; k < first.Length; k++)
                {
                    int d = Math.Max(high[k].r - low[k].r, Math.Max(high[k].g - low[k].g, high[k].b - low[k].b));
                    if (d < FlickerStep) { first[k] = new Color32((byte)(first[k].r / 3), (byte)(first[k].g / 3), (byte)(first[k].b / 3), 255); continue; }
                    first[k] = new Color32(255, 30, 30, 255);
                    count++;
                    var cell = (k % Width / 40, (Height - 1 - k / Width) / 40);
                    at[cell] = (at.TryGetValue(cell, out int had) ? had : 0) + 1;
                }
                var most = new List<KeyValuePair<(int, int), int>>(at);
                most.Sort((x, y) => y.Value.CompareTo(x.Value));
                var sb = new StringBuilder("      flicker " + s.name + ": " + count + " pixels of " + Width * Height);
                for (int i = 0; i < most.Count && i < 6; i++)
                    sb.Append(i == 0 ? " - at " : ", ").Append(most[i].Key.Item1 * 40 + 20).Append('/').Append(most[i].Key.Item2 * 40 + 20)
                      .Append(" (").Append(most[i].Value).Append(')');
                Log(sb.ToString());
                if (count > 0)
                {
                    picture.SetPixels32(first);
                    picture.Apply();
                    File.WriteAllBytes(Path.Combine(Folder, "flicker_" + s.name.Replace(' ', '_') + (zfix ? "_nopush" : "") + ".png"), picture.EncodeToPNG());
                }
            }
            finally
            {
#if CF_URP
                look.antialiasing = smoothing;
#endif
                RenderSettings.sun.shadows = LightShadows.Soft;
                camera.nearClipPlane = near;
                RenderTexture.active = active;
                Object.DestroyImmediate(picture);
                texture.Release();
                Object.DestroyImmediate(texture);
            }
        }

        // (step 7, 12-21) `most`: the models that drew the most, by the hung model they belong to ("<fbx> (model)"; the Z4
        // market's props summed by part) - where the weight is.
        static void Drawn(out long triangles, out int meshes, out string most)
        {
            triangles = 0; meshes = 0;
            var by = new Dictionary<string, long>();
            foreach (var r in placed.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!r.enabled || !r.isVisible) continue;
                var mf = r.GetComponent<MeshFilter>();
                var m = mf != null ? mf.sharedMesh : null;
                if (m == null) continue;
                meshes++;
                long n = 0;
                for (int k = 0; k < m.subMeshCount; k++) n += m.GetIndexCount(k) / 3;
                triangles += n;
                string key = "grey box";
                for (var t = r.transform; t != null; t = t.parent)
                    if (t.name.EndsWith(" (model)", StringComparison.Ordinal)) { key = t.name.Substring(0, t.name.Length - 8); break; }
                by[key] = (by.TryGetValue(key, out var had) ? had : 0) + n;
            }
            var list = new List<KeyValuePair<string, long>>(by);
            list.Sort((x, y) => y.Value.CompareTo(x.Value));
            var sb = new StringBuilder(" - most:");
            for (int i = 0; i < list.Count && i < 6; i++)
                sb.Append(i == 0 ? " " : ", ").Append(list[i].Key).Append(' ').Append(list[i].Value.ToString("N0", CultureInfo.InvariantCulture));
            most = sb.ToString();
        }

        static void Stop()
        {
            EditorApplication.update -= Tick;
            ObstacleClock.Use(null);
            RoyalJewelWorkshopDressing.Enabled = true;
            RoyalJewelWorkshopDressing.LodOn = true;
            RoyalJewelWorkshopDressing.ZFixOn = true;
            SessionState.SetInt(MadeKey, made);
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            EditorApplication.isPlaying = false;
        }

        static void Finish()
        {
            SessionState.SetBool(ExitKey, false);
            int n = SessionState.GetInt(MadeKey, -1);
            Log(n > 0 ? n + " pictures in " + Folder : "NO PICTURES");
            if (Application.isBatchMode) EditorApplication.Exit(n > 0 ? 0 : 1);
        }
    }
}

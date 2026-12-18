using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // Pictures of the flag drill yard (깃발 연무뜰) in Play Mode, and its z-fighting scan (R1080 12-16; the portrait
    // gallery's PortraitGalleryPlayShots made for this map). FlagDrillYardBuilder adds FlagDrillYardDressing only while
    // playing, so this enters Play in an empty scene, places the section prefab, waits for the dressing (and
    // FlagDrillYardDressing.ZFix's pushes), then for each picture sets the obstacle clock to a fixed time, waits a few
    // physics steps and renders. Offline, nobody in it; state-driven devices (the sabre arches) stay as they start.
    // Pictures only - nothing in the project is changed. Run it on the copy (Tools/Run-FlagDrillYard.ps1 -Shots), never in
    // the user's open Editor.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.FlagDrillYardPlayShots.RunBatch
    //         -logFile <file> [-fdyShots fdy_02,zf_] [-fdyZFight] [-fdyZFix] [-fdyNoFix]
    // -fdyShots picks pictures by the start of their names (none: all; a token that starts none, e.g. "zf_none": none).
    // -fdyZFight: after the pictures, FlagDrillYardZFight as drawn (zfight.txt); -fdyZFix: the same without the pushes, and
    // the pushes from it (zfix.txt); -fdyNoFix: the pictures without the pushes too (the "before" pictures).
    // Results: Logs/FlagDrillYardShots/*.png and shots.txt.
    [InitializeOnLoad]
    public static class FlagDrillYardPlayShots
    {
        const string ActiveKey = "ChessFight.R1080.DrillShots.Play", ExitKey = "ChessFight.R1080.DrillShots.Exit",
                     PickKey = "ChessFight.R1080.DrillShots.Pick", MadeKey = "ChessFight.R1080.DrillShots.Made",
                     ZFightKey = "ChessFight.R1080.DrillShots.ZFight", ZFixKey = "ChessFight.R1080.DrillShots.ZFix",
                     NoFixKey = "ChessFight.R1080.DrillShots.NoFix";
        public const string Folder = "Logs/FlagDrillYardShots";
        const string Report = "shots.txt";
        const double Limit = 600.0;
        const int Width = 1600, Height = 900;

        // A picture: section-frame eye and target (x east, y up, z the way on), field of view, clock time.
        struct Shot
        {
            public string name;
            public Vector3 eye, target;
            public float fov;
            public double time;
        }

        static Shot S(string name, double time, Vector3 eye, Vector3 target, float fov) =>
            new Shot { name = name, time = time, eye = eye, target = target, fov = fov };

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // The validation's places (FlagDrillYardValidation.Pictures) first, then the z-fighting places (zf_*), close, at
        // the spots the scan named.
        static readonly Shot[] All =
        {
            S("fdy_01_overview", 3.6, V(78f, 84f, -42f), V(0f, 4f, 66f), 50f),
            S("fdy_02_parade_red_flag", 2.4, V(8f, 6.5f, 10f), V(-35f, 4.5f, 18f), 50f),
            S("fdy_04_mast_forest_halyards", 1.7, V(-3f, 2.2f, 35f), V(-3f, 1.2f, 62f), 70f),
            S("fdy_06_net_tower", 2.0, V(-3.5f, 5.5f, 99f), V(-18f, 4f, 99f), 65f),
            S("fdy_06d_gallery_north_end", 2.0, V(-15.6f, 6.2f, 100.5f), V(-18.6f, 6.4f, 94f), 60f),
            S("fdy_07b_gallery_west_face", 3.0, V(-29.5f, 12.5f, 97f), V(-25.5f, 4f, 74f), 60f),
            S("fdy_08_gallery_from_the_forest", 3.0, V(-6f, 15f, 78f), V(-22f, 9f, 74f), 65f),
            S("fdy_09_crossbars_canting", 3.6, V(-23f, 13.5f, 49f), V(4f, 10f, 50f), 60f),
            S("fdy_10_bridge_from_above", 3.6, V(0f, 30f, 30f), V(0f, 9f, 50f), 55f),
            S("fdy_12_stand_and_exit_from_above", 10.0, V(16f, 27f, 100f), V(0f, 12f, 122f), 55f),
            S("fdy_15_gate_banners", 3.6, V(6f, 3.5f, 13f), V(0f, 3.5f, 6f), 60f),
            S("fdy_17_gate_from_the_south", 3.6, V(0f, 2.2f, -9f), V(0f, 5.5f, 6f), 60f),
            // R1080 12-16: where the first scan found the most (zfight.txt before the pushes), close
            S("zf_01_arcade_east_face", 3.6, V(-9f, 5f, 84f), V(-17.8f, 4.5f, 88f), 55f),               // the bays' own mortar twice
            S("zf_02_arcade_bay_and_pier", 3.6, V(-12.5f, 4f, 91f), V(-17.8f, 3.8f, 93.5f), 50f),     // a pier over a bay's end
            S("zf_03_tower_frame_upper", 2.0, V(-22f, 5.5f, 101.5f), V(-27f, 4.2f, 99f), 55f),
            S("zf_04_net_on_the_landings", 2.0, V(-9.5f, 3.5f, 96f), V(-15f, 3f, 98.9f), 55f),         // the climbing net on the landing's face
            S("zf_05_officers_seats_rail", 10.0, V(15.5f, 16.2f, 106.5f), V(17.9f, 14.4f, 110.5f), 50f),
            S("zf_06_stand_edge", 10.0, V(-1f, 12.6f, 102.5f), V(-2.5f, 11.9f, 106f), 50f),          // a grey box's top slab on its sides
            S("zf_07_mast_top", 3.6, V(7.5f, 17f, 57.5f), V(6f, 15.1f, 60f), 40f),
            S("zf_08_gallery_paving_edge", 3.0, V(-30f, 9f, 91f), V(-25.8f, 8.3f, 93.9f), 50f),
            S("zf_09_east_gallery_edge", 3.6, V(31f, 11.6f, 71f), V(26f, 11f, 73.8f), 50f),
            S("zf_10_band_platform_edge", 3.6, V(28.5f, 3f, 26f), V(27.4f, 2.5f, 30f), 50f),
            // R1080 12-17: the user's Tripo A-pose people, close (Z1 hoisters on the halyard, the balcony instructor,
            // a Z2 colour guard row, a Z3 stand guard)
            S("pp_01_hoisters", 1.2, V(-5.6f, 2.0f, 36.6f), V(-7.6f, 1.2f, 39.6f), 45f),
            S("pp_02_instructor", 4.8, V(-31.2f, 6.4f, 16.2f), V(-35.2f, 5.5f, 18f), 40f),
            S("pp_02b_instructor_warning", 9.3, V(-31.2f, 6.4f, 16.2f), V(-35.2f, 5.5f, 18f), 40f),   // the red flag up
            S("pp_03_colour_guards", 3.6, V(-22f, 10.9f, 84.6f), V(-22f, 10.2f, 89f), 50f),
            S("pp_04_stand_guard", 3.6, V(0.8f, 13.7f, 106.6f), V(0f, 13.2f, 110f), 45f),
            // R1080 12-17: the stone walls against the concept panel (the south front from above and outside, as the
            // panel sees it, then straight on and close)
            S("wl_01_south_front_from_above", 3.6, V(22f, 12f, -10f), V(2f, 3f, 6f), 50f),
            S("wl_02_south_front_close", 3.6, V(-8f, 3f, -3f), V(-8f, 3f, 6f), 55f),
            // 12-17: the outer corner and the coping as the panel crop sees them (from outside, above)
            S("wl_03_outer_corner", 3.6, V(-47f, 12f, -9f), V(-38f, 5f, 2f), 50f),
        };

        static readonly List<Shot> todo = new List<Shot>();
        static GameObject placed;
        static Camera camera;
        static int index, frames, made;
        static double began, placedAt, waitUntil;
        static bool zfight, zfix;

        static FlagDrillYardPlayShots()
        {
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += Finish;
        }

        static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        static void Log(string value)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), value + "\n");
            if (value.Length > 0) Debug.Log("[FlagDrillYardShots] " + value);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Flag Drill Yard Pictures (Play)", false, 216)]
        public static void RunMenu() => Run("");

        public static void RunBatch()
        {
            string pick = "";
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-fdyShots" && i + 1 < args.Length) pick = args[i + 1];
                if (args[i] == "-fdyZFight") SessionState.SetBool(ZFightKey, true);
                if (args[i] == "-fdyZFix") SessionState.SetBool(ZFixKey, true);
                if (args[i] == "-fdyNoFix") SessionState.SetBool(NoFixKey, true);
            }
            Run(pick);
        }

        static void Run(string pick)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1080 flag drill yard pictures in Play (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "), offline, nobody in it. Pick: " +
                (string.IsNullOrWhiteSpace(pick) ? "all" : pick) + "\n");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetString(PickKey, pick ?? "");
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(MadeKey, -1);
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                var tokens = SessionState.GetString(PickKey, "").Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries);
                todo.Clear();
                foreach (var s in All)
                {
                    bool want = tokens.Length == 0;
                    foreach (var t in tokens) if (s.name.StartsWith(t, StringComparison.OrdinalIgnoreCase)) want = true;
                    if (want) todo.Add(s);
                }
                placed = null; camera = null;
                index = -1; frames = 0; made = 0;
                zfight = SessionState.GetBool(ZFightKey, false);
                SessionState.EraseBool(ZFightKey);
                zfix = SessionState.GetBool(ZFixKey, false);
                SessionState.EraseBool(ZFixKey);
                FlagDrillYardDressing.ZFixOn = !zfix && !SessionState.GetBool(NoFixKey, false);
                SessionState.EraseBool(NoFixKey);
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
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FlagDrillYardValidation.SectionPrefab);
                    placed = Object.Instantiate(prefab);
                    placedAt = Time.timeAsDouble;
                    Stage();
                    return;
                }
                frames++;
                // The section builds in Awake and dresses in Start, then the pushes go in over a few frames.
                if (index < 0)
                {
                    if (frames < 10 || Time.timeAsDouble - placedAt < .5) return;
                    var dressed = placed.GetComponentInChildren<FlagDrillYardDressing>(true);
                    if (dressed != null && !dressed.ZFixDone) return;
                    Log(dressed != null ? "dressing on (" + todo.Count + " pictures" + (FlagDrillYardDressing.ZFixOn ? ", with the pushes" : ", without the pushes") + ")"
                                        : "NO DRESSING: the pictures show the grey box");
                    Next();
                    return;
                }
                if (index >= todo.Count)
                {
                    if (zfight || zfix)
                    {
                        Log(FlagDrillYardZFight.Scan(placed.transform, Folder, zfix));
                        zfight = zfix = false;
                    }
                    FlagDrillYardDressing.ZFixOn = true;
                    Stop();
                    return;
                }
                // Movers read the clock in Update / FixedUpdate: a few physics steps at the picture's time.
                if (frames < 4 || Time.timeAsDouble < waitUntil) return;
                Take(todo[index]);
                Next();
            }
            catch (Exception e)
            {
                Log("FAIL  " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                FlagDrillYardDressing.ZFixOn = true;
                Stop();
            }
        }

        static void Next()
        {
            index++;
            frames = 0;
            if (index >= todo.Count)
            {
                // the scan at one moment of the clock (the parade's blocks and the halyards mid-way)
                ObstacleClock.Use(() => 3.6);
                return;
            }
            double at = todo[index].time;
            ObstacleClock.Use(() => at);
            waitUntil = Time.timeAsDouble + .15;
        }

        // A sun and the skybox's light (the yard is open to the sky).
        static void Stage()
        {
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
            var sun = new GameObject("Shots sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.25f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -40f, 0f);
            RenderSettings.sun = sun;
            camera = new GameObject("Shots camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.nearClipPlane = .1f; camera.farClipPlane = 800f;
            camera.enabled = false;
        }

        static void Take(Shot s)
        {
            var frame = placed.transform;
            Vector3 eye = frame.TransformPoint(s.eye), target = frame.TransformPoint(s.target);
            camera.transform.position = eye;
            camera.transform.rotation = Quaternion.LookRotation(target - eye, Vector3.up);
            camera.fieldOfView = s.fov;
            camera.aspect = (float)Width / Height;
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
                string name = s.name + (FlagDrillYardDressing.ZFixOn ? "" : "_nofix");
                File.WriteAllBytes(Path.Combine(Folder, name + ".png"), picture.EncodeToPNG());
                made++;
                Log("      picture " + name + ".png (clock " + F(s.time) + " s)");
            }
            finally
            {
                RenderTexture.active = before;
                if (picture != null) Object.DestroyImmediate(picture);
                texture.Release();
                Object.DestroyImmediate(texture);
            }
        }

        static void Stop()
        {
            EditorApplication.update -= Tick;
            ObstacleClock.Use(null);
            SessionState.SetInt(MadeKey, made);
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            EditorApplication.isPlaying = false;
        }

        static void Finish()
        {
            SessionState.SetBool(ExitKey, false);
            int n = SessionState.GetInt(MadeKey, -1);
            Log(n > 0 ? n + " pictures in " + Folder : n == 0 ? "no pictures (none picked)" : "NO RUN");
            // with nothing picked (a scan alone) a run that got here is a good run
            if (Application.isBatchMode) EditorApplication.Exit(n >= 0 ? 0 : 1);
        }
    }
}

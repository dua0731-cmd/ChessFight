using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif
using Object = UnityEngine.Object;
using T = ChessFight.PawnRush.RoyalKitchenTimes;

namespace ChessFight.PawnRush.Editor
{
    // Pictures of the royal kitchen (왕궁 주방) in Play Mode, so the Blender models are in them (R1097, 2026-12-14; the user:
    // "오키 유니티에 넣어"): RoyalKitchenBuilder adds RoyalKitchenDressing only while playing, so the Edit-mode validation's
    // pictures show the grey box alone. The portrait gallery's way (PortraitGalleryPlayShots): Play in an empty scene, the
    // section prefab placed, the dressing given a moment, then for each picture the obstacle clock held at a fixed time and a
    // render. Offline, nobody in it. Pictures only - nothing is judged, nothing in the project is changed. Run it on the copy
    // (Tools/Run-RoyalKitchen.ps1 -Shots), never in the user's open Editor.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RoyalKitchenPlayShots.RunBatch
    //         -logFile <file> [-rkShots k1,rk_04] [-rkGrey] [-rkNoLod]
    // -rkShots picks pictures by zone (k1 k2 k3) or by the start of a name; none: all. -rkGrey: the dressing off (the same
    // places with the grey box, to compare; names end in _grey). -rkNoLod: every model drawn whole.
    // Results: Logs/RoyalKitchenShots/*.png and shots.txt.
    [InitializeOnLoad]
    public static class RoyalKitchenPlayShots
    {
        const string ActiveKey = "ChessFight.R1097.KitchenShots.Play", ExitKey = "ChessFight.R1097.KitchenShots.Exit",
                     PickKey = "ChessFight.R1097.KitchenShots.Pick", MadeKey = "ChessFight.R1097.KitchenShots.Made",
                     GreyKey = "ChessFight.R1097.KitchenShots.Grey", NoLodKey = "ChessFight.R1097.KitchenShots.NoLod",
                     NoLightKey = "ChessFight.R1097.KitchenShots.NoLight", GameKey = "ChessFight.R1097.KitchenShots.Game";
        const string Folder = "Logs/RoyalKitchenShots", Report = "shots.txt";
        const double Limit = 600.0;
        const int Width = 1600, Height = 900;

        // eye and target in the kitchen's frame (floor 0; RoyalKitchenBuilder's coordinates), at a clock time
        struct Shot
        {
            public string name, zones;
            public Vector3 eye, target;
            public float fov;
            public double time;
        }

        static Shot S(string name, string zones, double time, Vector3 eye, Vector3 target, float fov) =>
            new Shot { name = name, zones = zones, time = time, eye = eye, target = target, fov = fov };

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // RoyalKitchenValidation's fourteen places first, then closer ones per zone.
        static readonly Shot[] All =
        {
            S("rk_01_overview", "k1 k2 k3", 6.5, V(96f, 74f, -42f), V(6f, 3f, 58f), 52f),
            S("rk_02_gallery_to_the_dresser", "k1", 1.0, V(-8f, 13.2f, 3f), V(-31f, 8f, 14f), 62f),
            S("rk_03_plate_racks_wet_plates", "k1", 2.7, V(-24.5f, 15.5f, 7.5f), V(-31f, 6f, 16f), 64f),
            S("rk_04_drum_tunnel", "k1", .6, V(-31f, 1.9f, 20.5f), V(-31f, 1.4f, 40f), 72f),
            S("rk_05_drums_crank_warning", "k1", 6.1, V(-17f, 10f, 30f), V(-31f, 2f, 42f), 60f),
            S("rk_06_pump_low", "k1", T.PumpCycle - .3, V(-26.6f, 9.8f, 50.5f), V(-31f, 2.6f, 58f), 64f),
            S("rk_07_pump_top", "k1", T.PumpLift + .2, V(-26.6f, 9.8f, 50.5f), V(-31f, 4.5f, 59f), 64f),
            S("rk_08_worktable_choppers", "k2", .5, V(-33f, 7.4f, 63f), V(8f, 4.4f, 63.1f), 60f),
            S("rk_09_board_over_the_pit", "k2", 6.5, V(19f, 13.5f, 50f), V(33f, 7f, 65f), 60f),
            S("rk_10_range_pans", "k2", .3, V(36f, 11.8f, 69f), V(36f, 7.4f, 85f), 66f),
            S("rk_11_mantel_roasts", "k3", 10.0, V(37f, 15.5f, 102f), V(10f, 11.5f, 102f), 60f),
            S("rk_12_mantel_from_above", "k3", 10.0, V(12f, 26f, 90f), V(10f, 11f, 102f), 56f),
            S("rk_13_pot_stair_serving", "k3", 10.0, V(-3f, 16.5f, 97.5f), V(-28f, 15f, 106f), 62f),
            S("rk_14_room_from_the_serving_gallery", "k1 k2 k3", 6.5, V(-31f, 23f, 110f), V(5f, 3f, 52f), 72f),
            // the room from outside (main 12-14, the user's free-camera pictures: the shell was see-through from out there)
            S("rk_out_low_south_east", "k1 k2 k3", 3.0, V(78f, 16f, -28f), V(5f, 6f, 50f), 55f),
            S("rk_out_above", "k1 k2 k3", 3.0, V(8f, 75f, 30f), V(8f, 0f, 62f), 62f),
            // K1 from a pawn's height: in at the servants' door, the dresser's tiers from below, a drum's mouth and its hoops,
            // the brush between drums, the sinks and the screen, the pump's ring and lever, the west wall's bays
            S("rk_k1_door_gallery", "k1", 1.0, V(0f, 11.6f, 1.5f), V(-20f, 9f, 8f), 70f),
            S("rk_k1_dresser_below", "k1", 2.7, V(-22f, 2f, 4f), V(-32f, 8f, 15f), 66f),
            S("rk_k1_drum_mouth", "k1", 6.1, V(-24f, 3.2f, 21.5f), V(-31f, 3f, 29f), 60f),
            S("rk_k1_brush_gap", "k1", .6, V(-31f, 1.4f, 27f), V(-31f, 1f, 32f), 70f),
            S("rk_k1_sinks_screen", "k1", 3.0, V(-22f, 4.5f, 24f), V(-34f, 2.5f, 44f), 62f),
            S("rk_k1_pump_close", "k1", T.PumpLift + .2, V(-25f, 7.5f, 53f), V(-31f, 6f, 56f), 60f),
            S("rk_k1_west_wall", "k1", 3.0, V(-20f, 9f, 60f), V(-38f, 11f, 80f), 66f),
            // K2 close (rk-mid): the worktable's front and leek bowls, a cleaver over the lane, the carried boards, the ash
            // trench and the range's hot face, the pots and the strip, the firewood stair, the east wall with the cooks'
            // props, the flagstones and a drain
            // R1097 kitchen light (12-17): the hearth's glow from a pawn's height, the west wall's high windows, the smoke
            // under the vault (RoyalKitchenLighting; no zone or grade here - the pictures' camera is not the game's)
            S("rk_light_hearth_front", "k3", 10.0, V(9f, 5f, 82f), V(9f, 3f, 102f), 64f),
            S("rk_light_west_windows", "k1 k2", 3.0, V(-6f, 12f, 48f), V(-38f, 18.4f, 52f), 60f),
            S("rk_light_vault_smoke", "k1 k2 k3", 3.0, V(10f, 8f, 14f), V(10f, 26f, 70f), 70f),
            S("rk_k2_worktable_front", "k2", 3.0, V(-6f, 8f, 52f), V(-14f, 4f, 63f), 62f),
            S("rk_k2_cleaver_lane", "k2", .5, V(-2f, 8.6f, 63.1f), V(6f, 4.8f, 63.1f), 58f),
            S("rk_k2_carried_boards", "k2", .5, V(17f, 9.5f, 57f), V(23.5f, 4.6f, 65f), 58f),
            S("rk_k2_trench_hot_face", "k2", 3.0, V(22f, 6f, 57f), V(32f, -1f, 70f), 62f),
            S("rk_k2_pots_strip", "k2", .3, V(30f, 17f, 52f), V(44f, 9f, 66f), 60f),
            S("rk_k2_firewood_stair", "k2", 3.0, V(25f, 13f, 82f), V(36f, 9f, 93f), 62f),
            S("rk_k2_east_wall_props", "k2", 3.0, V(14f, 9f, 18f), V(50f, 8f, 36f), 64f),
            S("rk_k2_floor_drain", "k2", 3.0, V(6f, 5f, 30f), V(8f, 0f, 42f), 60f),
        };

        static readonly List<Shot> todo = new List<Shot>();
        static GameObject placed;
        static Transform kitchen;
        static Camera camera;
        static double began, placedAt, waitUntil;
        static int index, frames, made;
        static bool grey, noLight, game;

        static RoyalKitchenPlayShots()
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
            if (value.Length > 0) Debug.Log("[RoyalKitchenShots] " + value);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Kitchen Pictures (Play)", false, 216)]
        public static void RunMenu() => Run("", false, false);

        public static void RunBatch()
        {
            string pick = "";
            bool withGrey = false, noLod = false;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-rkShots" && i + 1 < args.Length) pick = args[i + 1];
                if (args[i] == "-rkGrey") withGrey = true;
                if (args[i] == "-rkNoLod") noLod = true;
                if (args[i] == "-rkNoLight") SessionState.SetBool(NoLightKey, true);   // R1097 kitchen light: the models on URP Lit, to compare (names end in _nolight)
                // R1097 kitchen light (12-17, the user: "주방이 좀 어두워졌어"): the pictures as the game shows them - the camera the
                // screen's (MainCamera, on), so the places' light and grade follow it, and post-processing on (names end in _game)
                if (args[i] == "-rkGame") SessionState.SetBool(GameKey, true);
            }
            Run(pick, withGrey, noLod);
        }

        static void Run(string pick, bool withGrey, bool noLod)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), "\nR1097 royal kitchen pictures in Play (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "), offline, nobody in it. Pick: " +
                (string.IsNullOrWhiteSpace(pick) ? "all" : pick) + (withGrey ? ", grey box (-rkGrey)" : "") + (noLod ? ", no LOD" : "") + "\n");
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
            var zones = s.zones.Split(' ');
            foreach (var t in tokens)
            {
                if (s.name.StartsWith(t, StringComparison.OrdinalIgnoreCase)) return true;
                foreach (var z in zones) if (string.Equals(z, t, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                var tokens = SessionState.GetString(PickKey, "").Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries);
                todo.Clear();
                foreach (var s in All) if (Wanted(s, tokens)) todo.Add(s);
                placed = null; kitchen = null; camera = null;
                index = -1; frames = 0; made = 0;
                grey = SessionState.GetBool(GreyKey, false);
                RoyalKitchenDressing.Enabled = !grey;
                RoyalKitchenDressing.LodOn = !SessionState.GetBool(NoLodKey, false);
                noLight = SessionState.GetBool(NoLightKey, false);
                RoyalKitchenLighting.Enabled = !noLight;
                game = SessionState.GetBool(GameKey, false);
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
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoyalKitchenValidation.SectionPrefab);
                    placed = Object.Instantiate(prefab);
                    placedAt = Time.timeAsDouble;
                    Stage();
                    return;
                }
                frames++;
                if (index < 0)
                {
                    if (frames < 10 || Time.timeAsDouble - placedAt < .5) return;
                    kitchen = placed.transform.Find(RoyalKitchenSection.ContentName + "/" + RoyalKitchenBuilder.KitchenName) ?? placed.transform;
                    var dressing = placed.GetComponentInChildren<RoyalKitchenDressing>(true);
                    Log(grey ? "grey box (dressing off) - " + todo.Count + " pictures"
                        : dressing != null ? "dressing on: " + dressing.Covered.Count + " grey pieces covered, " + dressing.Lods.Count +
                                             " LOD groups, " + dressing.Culls.Count + " cull groups - " + todo.Count + " pictures"
                        : "NO DRESSING: the pictures show the grey box");
                    // R1097 kitchen light (12-17): what lights the models in these pictures (the stage's sun and lamp light only
                    // what is still URP Lit: the grey box, the FX)
                    var light = placed.GetComponentInChildren<RoyalKitchenLighting>(true);
                    if (!grey)
                        Log(light != null ? "kitchen light: " + light.Twinned + " materials on " + light.ModelRenderers + " model renderers drawn with "
                                            + RoyalKitchenLighting.ShaderName + " (fire, windows, hemisphere, smoke)"
                                          : "NO KITCHEN LIGHT: the models are on URP Lit under the stage's sun");
                    Next();
                    return;
                }
                if (index >= todo.Count) { Stop(); return; }
                if (frames < 4 || Time.timeAsDouble < waitUntil) return;
                Take(todo[index]);
                Next();
            }
            catch (Exception e)
            {
                Log("FAIL  " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                Stop();
            }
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
            sun.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
            RenderSettings.sun = sun;
            camera = new GameObject("Shots camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.nearClipPlane = .1f; camera.farClipPlane = 800f;
            camera.enabled = false;
            if (game)
            {
                camera.tag = "MainCamera";
                camera.enabled = true;
#if CF_URP
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
#endif
            }
            var lamp = new GameObject("Shots lamp").AddComponent<Light>();
            lamp.type = LightType.Point; lamp.range = 30f; lamp.intensity = 1.4f; lamp.shadows = LightShadows.None;
            lamp.transform.SetParent(camera.transform, false);
        }

        static void Take(Shot s)
        {
            Vector3 eye = kitchen.TransformPoint(s.eye), target = kitchen.TransformPoint(s.target);
            camera.transform.position = eye;
            camera.transform.rotation = Quaternion.LookRotation(target - eye, Vector3.up);
            camera.fieldOfView = s.fov;
            camera.aspect = (float)Width / Height;
            string name = s.name + (grey ? "_grey" : "") + (noLight ? "_nolight" : "") + (game ? "_game" : "");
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
                Log("      picture " + name + ".png (" + s.zones + ", clock " + F(s.time) + " s, mean brightness " + Brightness(picture) + ")");
            }
            finally
            {
                RenderTexture.active = before;
                if (picture != null) Object.DestroyImmediate(picture);
                texture.Release();
                Object.DestroyImmediate(texture);
            }
        }

        // R1097 kitchen light: the picture's mean brightness, Rec. 709 luma of its sRGB pixels (0 black .. 255 white), and
        // the share of it near black (< 16) and blown out (> 245) - a light far too dark or too strong shows in the numbers.
        static string Brightness(Texture2D picture)
        {
            var pixels = picture.GetPixels32();
            double sum = 0;
            int dark = 0, blown = 0;
            foreach (var p in pixels)
            {
                double y = .2126 * p.r + .7152 * p.g + .0722 * p.b;
                sum += y;
                if (y < 16) dark++;
                else if (y > 245) blown++;
            }
            int n = Mathf.Max(1, pixels.Length);
            return F(sum / n) + "/255, " + F(100.0 * dark / n) + " % near black, " + F(100.0 * blown / n) + " % blown";
        }

        static void Stop()
        {
            EditorApplication.update -= Tick;
            ObstacleClock.Use(null);
            RoyalKitchenDressing.Enabled = true;
            RoyalKitchenDressing.LodOn = true;
            RoyalKitchenLighting.Enabled = true;
            SessionState.SetBool(NoLightKey, false);
            SessionState.SetBool(GameKey, false);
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

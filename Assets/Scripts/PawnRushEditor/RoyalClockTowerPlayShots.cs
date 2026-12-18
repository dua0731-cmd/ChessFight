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
    // Pictures of the royal clock tower (왕실 시계탑) in Play Mode, so the Blender models are in them (R1098, 2026-12-14; the
    // user: "끝나면 보고하고 유니티에 조립해 느려지지 않게"): RoyalClockTowerBuilder adds RoyalClockTowerDressing only while playing,
    // so the Edit-mode validation's pictures show the grey box alone. The kitchen's RoyalKitchenPlayShots: Play in an empty
    // scene, the section prefab placed, the dressing given a moment, then for each picture the obstacle clock held at a
    // fixed time and a render. Offline, nobody in it. For "느려지지 않게" each picture also logs what its render drew
    // (the visible renderers' triangles and submeshes, Drawn below) - run once with -ctGrey to compare. Pictures
    // only - nothing is judged, nothing in the project is changed. Run it on the copy (Tools/Run-RoyalClockTower.ps1 -Shots),
    // never in the user's open Editor.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RoyalClockTowerPlayShots.RunBatch
    //         -logFile <file> [-ctShots z1,ct_04] [-ctGrey] [-ctNoLod]
    // -ctShots picks pictures by zone (z1 z2 z3) or by the start of a name; none: all. -ctGrey: the dressing off (the same
    // places with the grey box; names end in _grey). -ctNoLod: every model drawn whole.
    // Results: Logs/RoyalClockTowerShots/*.png and shots.txt.
    [InitializeOnLoad]
    public static class RoyalClockTowerPlayShots
    {
        const string ActiveKey = "ChessFight.R1098.TowerShots.Play", ExitKey = "ChessFight.R1098.TowerShots.Exit",
                     PickKey = "ChessFight.R1098.TowerShots.Pick", MadeKey = "ChessFight.R1098.TowerShots.Made",
                     GreyKey = "ChessFight.R1098.TowerShots.Grey", NoLodKey = "ChessFight.R1098.TowerShots.NoLod";
        const string Folder = "Logs/RoyalClockTowerShots", Report = "shots.txt";
        const double Limit = 600.0;
        const int Width = 1600, Height = 900;

        // eye and target in the section's frame (RoyalClockTowerBuilder's coordinates), at a clock time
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

        // RoyalClockTowerValidation's 25 places (the cutaways from outside, walls on), then the tower from further out: the
        // far halves (LOD1) and the small-part cull are what draws there.
        static readonly Shot[] All =
        {
            S("ct_01_tower_from_the_south_east", "z1 z3", 1.0, V(58f, 44f, -34f), V(0f, 10f, 40f), 50f),
            S("ct_02_tower_from_the_east", "z1", 1.25, V(74f, 20f, 36f), V(0f, 10.5f, 36f), 44f),
            S("ct_03_tower_from_the_west", "z1", 3.0, V(-74f, 22f, 36f), V(0f, 10.5f, 36f), 44f),
            S("ct_04_clock_yard_to_the_door", "z1", 1.0, V(-3f, 1.7f, 1.5f), V(4f, 4f, 18f), 68f),
            S("ct_05_pendulum_over_the_east_causeway", "z2", .9, V(4.6f, 1.7f, 19f), V(2.6f, 1.6f, 36f), 66f),
            S("ct_06_pendulum_pit_from_above", "z2", 1.25, V(13f, 6.6f, 20f), V(0f, .5f, 36f), 70f),
            S("ct_07_west_causeway_pawn_eye", "z2", 3.4, V(-3f, 1.7f, 47.5f), V(-3f, 1.8f, 30f), 66f),
            S("ct_08_stair_flights", "z2", 1.0, V(-5f, 6.5f, 30f), V(-9f, 5f, 20f), 68f),
            S("ct_09_drums_from_the_south_platform", "z2", 1.0, V(-5f, 11.75f, 18.5f), V(-6f, 9.6f, 36f), 66f),
            S("ct_10_drums_crank_warning", "z2", 5.6, V(7f, 12.5f, 28f), V(-6f, 8.5f, 34f), 62f),
            S("ct_11_oilers_ladders", "z2", 1.1, V(-4.5f, 12f, 49.8f), V(-10f, 12f, 52.7f), 66f),
            S("ct_12_store_roof_and_the_loft_stair", "z2", 7.0, V(-9.2f, 16.8f, 51f), V(-15.3f, 16.2f, 44f), 68f),
            S("ct_13_bell_frame_two_notches", "z3", 3.0, V(-15.3f, 20.2f, 39.6f), V(-9f, 17.8f, 28f), 74f),
            S("ct_14_bell_frame_ringing", "z3", 5.6, V(-5f, 21f, 37f), V(-12f, 17.8f, 25f), 72f),
            S("ct_15_bell_frame_from_above", "z1 z3", 5.6, V(-8f, 38f, 12f), V(-8f, 18f, 31f), 56f),
            S("ct_16_louvres_open", "z3", 1.0, V(5.2f, 20.2f, 23.4f), V(6f, 20.4f, 18f), 70f),
            S("ct_17_louvres_about_to_shut", "z3", 4.5, V(5.2f, 20.2f, 23.4f), V(6f, 20.4f, 18f), 70f),
            S("ct_18_louvres_shut", "z3", 6.0, V(5.2f, 20.2f, 23.4f), V(6f, 20.4f, 18f), 70f),
            S("ct_19_noon_chime_hammers", "z3", 10.0, V(0f, 24.6f, 19.6f), V(0f, 21.2f, 34f), 68f),
            S("ct_20_top_from_above", "z1 z3", 10.0, V(14f, 40f, 12f), V(0f, 22f, 37f), 58f),
            S("ct_21_sill_and_the_hop_onto_the_top", "z3", 10.0, V(10.5f, 24.2f, 21.5f), V(6f, 22f, 18f), 66f),
            S("ct_22_dial_from_the_bridge_hand_on_III", "z3", 8.0, V(1f, 11f, 73f), V(-1.5f, 14.5f, 54.5f), 62f),
            S("ct_23_dial_hand_stepping_to_IV", "z3", 10.15, V(-14f, 17f, 64f), V(-4f, 13f, 55.5f), 58f),
            S("ct_24_down_the_dial_from_XII", "z3", 3.0, V(.8f, 23.7f, 53.4f), V(-5f, 12f, 56.5f), 78f),
            S("ct_25_porch_gate_tower_and_bridge", "z3", 13.0, V(11f, 13f, 72f), V(-2f, 10f, 57f), 60f),
            S("ct_out_north_from_the_bridge_end", "z1 z3", 3.0, V(18f, 14f, 96f), V(0f, 14f, 40f), 55f),
            // (12-18) the great bell's hammer from the south: drawn back two notches, springing in, on the bell (the strike
            // at 12.9), its first bounce, and the bell rocked away from it. (The contact angle, RoyalClockTowerTimes
            // .HammerStrike, was read off pictures from (-6.3, 17.6, 24.5) looking north along the hammer's plane.)
            S("ct_bell_hammer_a_two_notches", "z3", 11.5, V(-4.6f, 17.4f, 24f), V(-6f, 17.2f, 31f), 52f),
            S("ct_bell_hammer_b_springing_in", "z3", 12.8, V(-4.6f, 17.4f, 24f), V(-6f, 17.2f, 31f), 52f),
            S("ct_bell_hammer_c_on_the_bell", "z3", 12.9, V(-4.6f, 17.4f, 24f), V(-6f, 17.2f, 31f), 52f),
            S("ct_bell_hammer_d_bounce", "z3", 13.0, V(-4.6f, 17.4f, 24f), V(-6f, 17.2f, 31f), 52f),
            S("ct_bell_hammer_e_bell_rocked", "z3", 13.4, V(-4.6f, 17.4f, 24f), V(-6f, 17.2f, 31f), 52f),
            S("ct_bell_hammer_f_contact_along_the_plane", "z3", 12.9, V(-6.6f, 18.2f, 24.5f), V(-6.6f, 18.2f, 31f), 30f),
            S("ct_bell_hammer_g_rest_along_the_plane", "z3", 14.0, V(-6.6f, 18.2f, 24.5f), V(-6.6f, 18.2f, 31f), 30f),
            S("ct_out_far_south_east", "z1 z2 z3", 3.0, V(120f, 70f, -80f), V(0f, 12f, 40f), 40f),
        };

        static readonly List<Shot> todo = new List<Shot>();
        static GameObject placed;
        static Transform content;
        static Camera camera;
        static double began, placedAt, waitUntil;
        static int index, frames, made;
        static bool grey;

        static RoyalClockTowerPlayShots()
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
            if (value.Length > 0) Debug.Log("[RoyalClockTowerShots] " + value);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Clock Tower Pictures (Play)", false, 217)]
        public static void RunMenu() => Run("", false, false);

        public static void RunBatch()
        {
            string pick = "";
            bool withGrey = false, noLod = false;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-ctShots" && i + 1 < args.Length) pick = args[i + 1];
                if (args[i] == "-ctGrey") withGrey = true;
                if (args[i] == "-ctNoLod") noLod = true;
            }
            Run(pick, withGrey, noLod);
        }

        static void Run(string pick, bool withGrey, bool noLod)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), "\nR1098 royal clock tower pictures in Play (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "), offline, nobody in it. Pick: " +
                (string.IsNullOrWhiteSpace(pick) ? "all" : pick) + (withGrey ? ", grey box (-ctGrey)" : "") + (noLod ? ", no LOD" : "") + "\n");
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
                placed = null; content = null; camera = null;
                index = -1; frames = 0; made = 0;
                grey = SessionState.GetBool(GreyKey, false);
                RoyalClockTowerDressing.Enabled = !grey;
                RoyalClockTowerDressing.LodOn = !SessionState.GetBool(NoLodKey, false);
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
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoyalClockTowerValidation.SectionPrefab);
                    placed = Object.Instantiate(prefab);
                    placedAt = Time.timeAsDouble;
                    Stage();
                    return;
                }
                frames++;
                if (index < 0)
                {
                    if (frames < 10 || Time.timeAsDouble - placedAt < .5) return;
                    content = placed.transform.Find(RoyalClockTowerSection.ContentName) ?? placed.transform;
                    var dressing = placed.GetComponentInChildren<RoyalClockTowerDressing>(true);
                    Log(grey ? "grey box (dressing off) - " + todo.Count + " pictures"
                        : dressing != null ? "dressing on: " + dressing.Covered.Count + " grey pieces covered, " + dressing.Lods.Count +
                                             " LOD groups, " + dressing.Culls.Count + " cull groups - " + todo.Count + " pictures"
                        : "NO DRESSING: the pictures show the grey box");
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
            var lamp = new GameObject("Shots lamp").AddComponent<Light>();
            lamp.type = LightType.Point; lamp.range = 30f; lamp.intensity = 1.4f; lamp.shadows = LightShadows.None;
            lamp.transform.SetParent(camera.transform, false);
        }

        static void Take(Shot s)
        {
            Vector3 eye = content.TransformPoint(s.eye), target = content.TransformPoint(s.target);
            camera.transform.position = eye;
            camera.transform.rotation = Quaternion.LookRotation(target - eye, Vector3.up);
            camera.fieldOfView = s.fov;
            camera.aspect = (float)Width / Height;
            string name = s.name + (grey ? "_grey" : "");
            var texture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            var before = RenderTexture.active;
            Texture2D picture = null;
            var watch = System.Diagnostics.Stopwatch.StartNew();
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
                watch.Stop();
                Drawn(out long triangles, out int meshes, out int submeshes);
                Log("      picture " + name + ".png (" + s.zones + ", clock " + F(s.time) + " s) - drew " +
                    triangles.ToString("N0", CultureInfo.InvariantCulture) + " triangles in " + meshes + " renderers (" + submeshes +
                    " submeshes), render + read " + watch.ElapsedMilliseconds + " ms");
            }
            finally
            {
                RenderTexture.active = before;
                if (picture != null) Object.DestroyImmediate(picture);
                texture.Release();
                Object.DestroyImmediate(texture);
            }
        }

        // What the picture's render drew: the section's renderers it found visible (Renderer.isVisible after the render -
        // frustum, LOD groups and the small-part cull applied; no other camera renders in batch mode), their triangles and
        // submeshes (about one draw each, before batching). The profiler's render counters read 0 for a render request.
        static void Drawn(out long triangles, out int meshes, out int submeshes)
        {
            triangles = 0; meshes = 0; submeshes = 0;
            foreach (var r in placed.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!r.enabled || !r.isVisible) continue;
                var mf = r.GetComponent<MeshFilter>();
                var m = mf != null ? mf.sharedMesh : null;
                if (m == null) continue;
                meshes++;
                submeshes += m.subMeshCount;
                for (int k = 0; k < m.subMeshCount; k++) triangles += m.GetIndexCount(k) / 3;
            }
        }

        static void Stop()
        {
            EditorApplication.update -= Tick;
            ObstacleClock.Use(null);
            RoyalClockTowerDressing.Enabled = true;
            RoyalClockTowerDressing.LodOn = true;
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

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
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // Pictures of the royal ice pond (왕실 얼음 연못) in Play Mode, so the Blender models are in them (R1120 step 5, 2026-12-21):
    // RoyalIcePondBuilder adds RoyalIcePondDressing only while playing, so the Edit-mode validation's pictures show the grey
    // box alone. The clock tower's RoyalClockTowerPlayShots: Play in an empty scene, the section prefab placed, the dressing
    // given a moment, then for each picture the obstacle clock held at a fixed time and a render, with what it drew
    // (triangles, renderers). Offline, nobody in it, no map lighting yet. Pictures only - nothing is judged, nothing in the
    // project is changed. Run it on the copy (Tools/Run-RoyalIcePond.ps1 -Shots [-Grey]), never in the user's open Editor.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RoyalIcePondPlayShots.RunBatch
    //         -logFile <file> [-ipShots entry] [-ipGrey]
    // -ipShots picks pictures by part or by the start of a name; none: all. -ipGrey: the dressing off (names end in _grey).
    // (step 7, 12-21) -ipNoLod: the models drawn whole, no far halves (RoyalIcePondDressing.LodOn; names end in _nolod).
    // (step 8, 12-21) -ipZFight: after the pictures, the faces in one plane over each other as drawn (RoyalIcePondZFight,
    // zfight.txt); -ipZFix: the same with RoyalIcePondDressing.ZFix's pushes off, and the pushes from it (zfix.txt).
    // Results: Logs/RoyalIcePondShots/*.png and shots.txt.
    // (step 6, 12-21) Each zone adds its pictures in its own partial file (RoyalIcePondPlayShots.Z2.cs ...) as a static
    // Shot[] field built with S(...) and V(...); AllShots() finds them all, this file's first.
    [InitializeOnLoad]
    public static partial class RoyalIcePondPlayShots
    {
        const string ActiveKey = "ChessFight.R1120.PondShots.Play", ExitKey = "ChessFight.R1120.PondShots.Exit",
                     PickKey = "ChessFight.R1120.PondShots.Pick", MadeKey = "ChessFight.R1120.PondShots.Made",
                     GreyKey = "ChessFight.R1120.PondShots.Grey", NoLodKey = "ChessFight.R1120.PondShots.NoLod",
                     ZFightKey = "ChessFight.R1120.PondShots.ZFight", ZFixKey = "ChessFight.R1120.PondShots.ZFix";
        const string Folder = "Logs/RoyalIcePondShots", Report = "shots.txt";
        const double Limit = 400.0;
        const int Width = 1600, Height = 900;

        // eye and target in the builder's frame (RoyalIcePondBuilder.FrameName: the ice at y 0, the bank's floors at 4.4)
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
            // the trial piece (12-21): the entry's walls, gate arch and gold-ball piers
            S("ip_e01_from_the_corridor", "entry", 1.0, V(0f, 6.9f, -10f), V(0f, 8.6f, 8f), 62f),
            S("ip_e02_from_the_entry", "entry", 1.0, V(0f, 7.0f, -4f), V(0f, 5f, 60f), 62f),
            S("ip_e03_gate_from_the_yard", "entry", 1.0, V(0f, 8f, 22f), V(0f, 10.4f, 0f), 55f),
            S("ip_e04_bank_pier_west", "entry", 1.0, V(-12.5f, 7.2f, 19.5f), V(-18f, 8.6f, 24.6f), 58f),
            S("ip_e05_entry_from_above", "entry", 1.0, V(24f, 17f, -9f), V(0f, 6f, 12f), 55f),
            S("ip_e06_walls_from_the_pond", "entry", 1.0, V(6f, 9f, 40f), V(0f, 7f, 6f), 60f),
            S("ip_e07_wall_close", "entry", 1.0, V(-14.6f, 6.8f, 12f), V(-18f, 6.6f, 12.5f), 50f),   // 12-21: the joints up close
        };

        static IEnumerable<Shot> AllShots()
        {
            foreach (var s in All) yield return s;
            foreach (var f in typeof(RoyalIcePondPlayShots).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
                if (f.FieldType == typeof(Shot[]) && f.Name != nameof(All) && f.GetValue(null) is Shot[] list)
                    foreach (var s in list) yield return s;
        }

        static readonly List<Shot> todo = new List<Shot>();
        static GameObject placed;
        static Transform frame;
        static Camera camera;
        static double began, placedAt, waitUntil;
        static int index, frames, made;
        static bool grey, noLod, zfight, zfix;

        static RoyalIcePondPlayShots()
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
            if (value.Length > 0) Debug.Log("[RoyalIcePondShots] " + value);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Ice Pond Pictures (Play)", false, 219)]
        public static void RunMenu() => Run("", false, false);

        public static void RunBatch()
        {
            string pick = "";
            bool withGrey = false, noLod = false;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-ipShots" && i + 1 < args.Length) pick = args[i + 1];
                if (args[i] == "-ipGrey") withGrey = true;
                if (args[i] == "-ipNoLod") noLod = true;
                if (args[i] == "-ipZFight") SessionState.SetBool(ZFightKey, true);   // step 8: RoyalIcePondZFight after the pictures
                if (args[i] == "-ipZFix") SessionState.SetBool(ZFixKey, true);       // the same without the pushes, and the pushes
            }
            Run(pick, withGrey, noLod);
        }

        static void Run(string pick, bool withGrey, bool noLod)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), "\nR1120 royal ice pond pictures in Play (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "), offline, nobody in it. Pick: " +
                (string.IsNullOrWhiteSpace(pick) ? "all" : pick) + (withGrey ? ", grey box (-ipGrey)" : "") + (noLod ? ", no far halves (-ipNoLod)" : "") + "\n");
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
                PickClips(tokens);   // (12-21) the water's clips, only when asked (RoyalIcePondPlayShots.Clips.cs)
                placed = null; frame = null; camera = null;
                index = -1; frames = 0; made = 0;
                grey = SessionState.GetBool(GreyKey, false);
                RoyalIcePondDressing.Enabled = !grey;
                noLod = SessionState.GetBool(NoLodKey, false);
                RoyalIcePondDressing.LodOn = !noLod;
                zfight = SessionState.GetBool(ZFightKey, false);
                SessionState.EraseBool(ZFightKey);
                zfix = SessionState.GetBool(ZFixKey, false);
                SessionState.EraseBool(ZFixKey);
                RoyalIcePondDressing.ZFixOn = !zfix;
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
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoyalIcePondValidation.SectionPrefab);
                    placed = Object.Instantiate(prefab);
                    placedAt = Time.timeAsDouble;
                    Stage();
                    return;
                }
                frames++;
                if (index < 0)
                {
                    if (frames < 10 || Time.timeAsDouble - placedAt < .5) return;
                    var content = placed.transform.Find(RoyalIcePondSection.ContentName) ?? placed.transform;
                    frame = content.Find(RoyalIcePondBuilder.FrameName) ?? content;
                    var dressing = placed.GetComponentInChildren<RoyalIcePondDressing>(true);
                    // and RoyalIcePondDressing.ZFix's pushes all in (spread over the first frames)
                    if (dressing != null && RoyalIcePondDressing.Enabled && !dressing.ZFixDone) return;
                    Log(grey ? "grey box (dressing off) - " + todo.Count + " pictures"
                        : dressing != null ? "dressing on: " + dressing.Models.Count + " models, " + dressing.Covered.Count +
                                             " grey pieces covered - " + todo.Count + " pictures"
                        : "NO DRESSING: the pictures show the grey box");
                    Next();
                    return;
                }
                if (index >= todo.Count)
                {
                    if (FilmClips()) return;
                    if (zfight || zfix)
                    {
                        // step 8: faces in one plane over each other, as drawn now (the clock where the last picture held it)
                        var content = placed.transform.Find(RoyalIcePondSection.ContentName) ?? placed.transform;
                        Log(grey ? "z-fighting: skipped with -ipGrey" : RoyalIcePondZFight.Scan(content, Folder, zfix));
                        zfight = zfix = false;
                        RoyalIcePondDressing.ZFixOn = true;
                    }
                    Stop();
                    return;
                }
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
            sun.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
            RenderSettings.sun = sun;
            camera = new GameObject("Shots camera").AddComponent<Camera>();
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
            RoyalIcePondDressing.Enabled = true;
            RoyalIcePondDressing.LodOn = true;
            RoyalIcePondDressing.ZFixOn = true;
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

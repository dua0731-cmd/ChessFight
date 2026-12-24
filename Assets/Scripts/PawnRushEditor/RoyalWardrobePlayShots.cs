#if CF_URP
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ChessFight.PawnRush.Editor
{
    // Pictures of the royal wardrobe (왕실 옷방) in Play, with its models on and in the round's own light and grade (R1154,
    // 2026-12-24): RoyalWardrobeBuilder adds RoyalWardrobeDressing only while playing, so RoyalWardrobeHallShots' Edit-mode
    // pictures show the grey box alone. RookRampartPlayShots' stage (R1153), with the wardrobe's own places: the ones the
    // previews outside Unity are taken from too (ArtSource/PawnRush/RoyalWardrobe/join/look.py), so that the two can lie side
    // by side. Nobody in it, nothing judged, nothing in the project changed.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RoyalWardrobePlayShots.RunBatch
    //         -logFile <file> [-rwShots hall,wall] [-rwGrey] [-rwNoLod] [-rwTime 40]
    // -rwShots: only these pictures. -rwGrey: the dressing off (names end in _grey). -rwNoLod: every model drawn whole.
    // -rwTime n: every place drawn n more times, each waited out on the GPU, its median in the report.
    // Results: Logs/RoyalWardrobeShots/*.png and shots.txt (with what each picture drew).
    [InitializeOnLoad]
    public static class RoyalWardrobePlayShots
    {
        const string ScenePath = "Assets/Scenes/PawnRush_Sections.unity", PrefabPath = "Assets/Prefabs/PawnRushSections/Late_3-4_RoyalWardrobe.prefab";
        const string Folder = "Logs/RoyalWardrobeShots";
        const string ActiveKey = "ChessFight.R1154.Shots.Active", CodeKey = "ChessFight.R1154.Shots.Code", StartKey = "ChessFight.R1154.Shots.Start";
        const float GiveUpSeconds = 600f;
        const int Width = 1600, Height = 900;

        readonly struct Shot
        {
            public readonly string name;
            public readonly Vector3 eye, target;
            public readonly float wide;

            public Shot(string name, Vector3 eye, Vector3 target, float wide)
            {
                this.name = name;
                this.eye = eye;
                this.target = target;
                this.wide = wide;
            }
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // Eye and target in the section's frame (x east, y up, z north), and how many degrees wide the picture is.
        static readonly Shot[] All =
        {
            new Shot("hall", V(-6.4f, 11.4f, 31.5f), V(-3.6f, 8.7f, 64f), 64f),
            new Shot("entry", V(0f, 6f, 1.5f), V(0f, 9.5f, 60f), 62f),
            new Shot("lane", V(-7.5f, 11.2f, 24f), V(-3f, 9f, 60f), 62f),
            new Shot("wall", V(9f, 12.5f, 30f), V(-15f, 13.5f, 52f), 60f),
            new Shot("front", V(9f, 13f, 41.3f), V(-15f, 13f, 41.3f), 66f),
            new Shot("land", V(0f, 11f, 84f), V(0f, 10f, 130f), 62f),
            new Shot("table", V(5f, 12f, 121f), V(-14f, 12f, 150f), 66f),
            new Shot("back", V(3f, 18.5f, 178f), V(0f, 12f, 120f), 66f),
        };

        static RoyalWardrobePlayShots()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Watchdog;
        }

        static string[] Args => Environment.GetCommandLineArgs();

        static string Arg(string name)
        {
            int at = Array.IndexOf(Args, name);
            return at >= 0 && at + 1 < Args.Length ? Args[at + 1] : "";
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Wardrobe Pictures (Play)", false, 219)]
        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            // The scene's own round, playtest and camera off: only the wardrobe comes in.
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == "Pawn Rush Round" || go.name == "Playtest" || go.name == "Main Camera") go.SetActive(false);
            EditorSceneManager.playModeStartScene = null;
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(CodeKey, 1);
            SessionState.SetFloat(StartKey, (float)EditorApplication.timeSinceStartup);
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (change == PlayModeStateChange.EnteredPlayMode) new GameObject("Royal wardrobe shots").AddComponent<Runner>();
            if (change != PlayModeStateChange.EnteredEditMode) return;
            SessionState.EraseBool(ActiveKey);
            if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(CodeKey, 1));
        }

        // A run that hangs must not keep a batch Unity open for ever.
        static void Watchdog()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (EditorApplication.timeSinceStartup - SessionState.GetFloat(StartKey, 0f) < GiveUpSeconds) return;
            SessionState.EraseBool(ActiveKey);
            Debug.LogError("[RoyalWardrobeShots] gave up after " + GiveUpSeconds + " s");
            if (Application.isBatchMode) EditorApplication.Exit(3);
            else EditorApplication.isPlaying = false;
        }

        sealed class Runner : MonoBehaviour
        {
            readonly StringBuilder report = new StringBuilder();
            Camera cam;
            GameObject section;

            IEnumerator Start()
            {
                bool grey = Args.Contains("-rwGrey");
                RoyalWardrobeDressing.Enabled = !grey;
                RoyalWardrobeDressing.LodOn = !Args.Contains("-rwNoLod");
                var only = Arg("-rwShots").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                int.TryParse(Arg("-rwTime"), out int timed);
                Directory.CreateDirectory(Folder);
                Application.targetFrameRate = 60;
                Line("R1154 royal wardrobe in Play, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + (grey ? ", GREY BOX" : "")
                     + (RoyalWardrobeDressing.LodOn ? "" : ", no LOD") + ", " + SystemInfo.graphicsDeviceName);
                Stage();
                section = Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
                section.name = "Late_3-4_RoyalWardrobe";
                var joins = GfxShots.Joins(section, section.name);
                for (int i = 0; i < 40; i++) yield return null;
                GameSurfaces.Dress(GameSurfaces.LitOn);
                GfxSections.Find();
                var rush = section.GetComponent<PawnRushSection>();
                if (rush != null) GfxGround.Now(rush);
                var dressing = section.GetComponentInChildren<RoyalWardrobeDressing>(true);
                Line(dressing == null ? "NO DRESSING on the section" : "models " + dressing.Models + ", grey pieces covered " + dressing.Covered.Count + ", with a far copy " + dressing.Lods.Count
                     + ", triangles near " + N(dressing.Near) + ", far " + N(dressing.Far) + (dressing.Missing.Length > 0 ? ", MISSING " + dressing.Missing : ""));
                Unpainted();
                // The devices stand where the clock has them: 4 seconds in, for every picture the same.
                ObstacleClock.Use(() => 4.0);
                for (int i = 0; i < 6; i++) yield return new WaitForFixedUpdate();
                int made = 0;
                foreach (var shot in All)
                {
                    if (only.Length > 0 && !only.Contains(shot.name)) continue;
                    var frame = section.transform;
                    var eye = frame.TransformPoint(shot.eye);
                    cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(frame.TransformPoint(shot.target) - eye, Vector3.up));
                    cam.fieldOfView = 2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(shot.wide * .5f * Mathf.Deg2Rad) * Height / Width);
                    var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                    target.Create();
                    GameProbes.Now(cam);
                    // A few frames at the place: the zone lights and the shadow cascades settle.
                    for (int i = 0; i < 10; i++) { Draw(target); yield return null; }
                    Save(target, Path.Combine(Folder, "rw_" + shot.name + (grey ? "_grey" : "") + ".png"));
                    made++;
                    string cost = "";
                    if (timed > 0)
                    {
                        var ms = new float[timed];
                        for (int i = 0; i < timed; i++)
                        {
                            var watch = System.Diagnostics.Stopwatch.StartNew();
                            Draw(target);
                            Wait(target);
                            ms[i] = (float)watch.Elapsed.TotalMilliseconds;
                            yield return null;
                        }
                        Array.Sort(ms);
                        cost = ", median " + ms[timed / 2].ToString("0.0", CultureInfo.InvariantCulture) + " ms";
                    }
                    Drawn(out long triangles, out int renderers);
                    Line("rw_" + shot.name + ": " + N(triangles) + " triangles in " + renderers + " renderers" + cost);
                    target.Release();
                    Destroy(target);
                }
                Line(made + " pictures");
                File.AppendAllText(Path.Combine(Folder, "shots.txt"), report.ToString() + "\n");
                ObstacleClock.Use(null);
                ZoneLight.Instant = false;
                RoyalWardrobeDressing.Enabled = RoyalWardrobeDressing.LodOn = true;
                if (joins != null) Destroy(joins);
                SessionState.SetInt(CodeKey, made > 0 && (grey || dressing != null && dressing.Models > 0 && dressing.Missing.Length == 0) ? 0 : 1);
                EditorApplication.isPlaying = false;
            }

            static string N(long v) => v.ToString("N0", CultureInfo.InvariantCulture);

            void Line(string text)
            {
                report.AppendLine(text);
                Debug.Log("[RoyalWardrobeShots] " + text);
            }

            // GfxShots' stage: the round's far fog, a camera that sees what the game's sees.
            void Stage()
            {
                if (!RenderSettings.fog)
                {
                    RenderSettings.fogMode = FogMode.Linear;
                    RenderSettings.fogStartDistance = PawnRushRound.FarFogStart;
                    RenderSettings.fogEndDistance = PawnRushRound.FarFogEnd;
                    RenderSettings.fog = true;
                }
                cam = new GameObject("Royal wardrobe shots camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
                GameShafts.CaptureCamera = cam;
                cam.nearClipPlane = .1f;
                cam.farClipPlane = 3000f;
                cam.allowHDR = true;
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality = AntialiasingQuality.High;
                data.renderShadows = true;
                ZoneLight.Instant = true;
            }

            void Draw(RenderTexture target)
            {
                var request = new RenderPipeline.StandardRequest { destination = target };
                if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
                else { cam.targetTexture = target; cam.Render(); cam.targetTexture = null; }
            }

            // One pixel read back: the GPU has finished the frame.
            static void Wait(RenderTexture target)
            {
                var small = RenderTexture.GetTemporary(1, 1, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(target, small);
                var before = RenderTexture.active;
                RenderTexture.active = small;
                var read = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                read.ReadPixels(new Rect(0f, 0f, 1f, 1f), 0, 0);
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(small);
                DestroyImmediate(read);
            }

            static void Save(RenderTexture target, string path)
            {
                var before = RenderTexture.active;
                RenderTexture.active = target;
                var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
                picture.Apply();
                RenderTexture.active = before;
                File.WriteAllBytes(path, picture.EncodeToPNG());
                DestroyImmediate(picture);
            }

            // What the last picture drew of the section: its visible renderers (frustum, LOD groups and the cull applied).
            void Drawn(out long triangles, out int renderers)
            {
                triangles = 0;
                renderers = 0;
                foreach (var r in section.GetComponentsInChildren<MeshRenderer>(false))
                {
                    if (!r.enabled || !r.isVisible) continue;
                    var filter = r.GetComponent<MeshFilter>();
                    var mesh = filter != null ? filter.sharedMesh : null;
                    if (mesh == null) continue;
                    renderers++;
                    for (int k = 0; k < mesh.subMeshCount; k++) triangles += mesh.GetIndexCount(k) / 3;
                }
            }

            // A model part whose material was not found keeps the FBX's own grey: named here.
            void Unpainted()
            {
                int n = 0;
                foreach (var r in section.GetComponentsInChildren<MeshRenderer>(true))
                    foreach (var m in r.sharedMaterials)
                        if (m == null || m.name.StartsWith("RW _", StringComparison.Ordinal) || m.name.StartsWith("RW |", StringComparison.Ordinal))
                        {
                            if (++n <= 8) Line("UNPAINTED " + r.name + ": " + (m != null ? m.name : "no material"));
                            break;
                        }
                Line(n + " parts without their material");
            }
        }
    }
}
#endif

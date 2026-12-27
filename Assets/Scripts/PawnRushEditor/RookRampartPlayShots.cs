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
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // Pictures of the rook rampart (룩 성벽길) in Play, with its models on and in the round's own sky, light and grade (R1153,
    // 2026-12-24): RookRampartBuilder adds RookRampartDressing only while playing, so RookRampartValidation's Edit-mode pictures
    // show the grey box alone. GfxShots' stage (the sections test scene, one section with the corridors a round joins it with),
    // but the eye goes to the places this map is judged by - first the picked concept's own - and the obstacle clock is held at
    // a time of its own for each. Nobody in it, nothing judged, nothing in the project changed.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RookRampartPlayShots.RunBatch
    //         -logFile <file> [-rrShots concept,yard] [-rrWalk] [-rrGrey] [-rrNoLod] [-rrTime 40]
    // -rrShots: only these pictures. -rrWalk: what a runner sees along the way (run01 ...) instead of the places judged.
    // -rrGrey: the dressing off (names end in _grey). -rrNoLod: every model drawn whole.
    // -rrTime n: every place drawn n more times, each waited out on the GPU, its median in the report.
    // -rrFilm: a film of each device with the game's own sound instead of the pictures (RookRampartPlayShots.Film.cs).
    // Results: Logs/RookRampartShots/*.png and shots.txt (with what each picture drew).
    [InitializeOnLoad]
    public static partial class RookRampartPlayShots
    {
        const string ScenePath = "Assets/Scenes/PawnRush_Sections.unity", PrefabPath = "Assets/Prefabs/PawnRushSections/Early_1-5_RookRampart.prefab";
        const string Folder = "Logs/RookRampartShots";
        const string ActiveKey = "ChessFight.R1153.Shots.Active", CodeKey = "ChessFight.R1153.Shots.Code", StartKey = "ChessFight.R1153.Shots.Start";
        const float GiveUpSeconds = 900f;

        readonly struct Shot
        {
            public readonly string name;
            public readonly double time;
            public readonly Vector3 eye, target;
            public readonly float fov, run;
            public readonly int width, height;

            // run: the clock, the devices and the particles run for this many seconds up to the picture's time, then all stand still.
            public Shot(string name, double time, Vector3 eye, Vector3 target, float fov, int width = 1600, int height = 900, float run = .3f)
            {
                this.run = run;
                this.name = name;
                this.time = time;
                this.eye = eye;
                this.target = target;
                this.fov = fov;
                this.width = width;
                this.height = height;
            }
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // Eye and target in the section's frame (x east, y up, z north); the first two are the concept pictures' own places.
        static readonly Shot[] All =
        {
            new Shot("concept", 3.9, V(-38.5f, 2.7f, -13.5f), V(-17f, 5.6f, 17f), 57f, 1536, 1024),
            new Shot("whole", 3.9, V(-126f, 58f, -20f), V(-6f, 2f, 62f), 46f, 1536, 1024),
            new Shot("runner", 1.0, V(-15f, 2.4f, 1f), V(-14f, 4.4f, 17f), 62f),
            new Shot("climb", 2.0, V(-20f, 4.4f, 9.6f), V(-15.5f, 6.4f, 17f), 60f),
            new Shot("walk", 2.0, V(-28f, 8.6f, 22.2f), V(0f, 6.2f, 21.5f), 60f),
            new Shot("holes", .3, V(-4.5f, 9f, 22.6f), V(8f, 5.6f, 22.4f), 60f),
            new Shot("under", 2.0, V(7f, 2.4f, 24.5f), V(7.9f, 2.4f, 18f), 60f),   // where one stands who fell through a lid
            new Shot("dust", 3.15, V(-4.5f, 9f, 22.6f), V(8f, 5.6f, 22.4f), 60f, run: 1.6f),   // half the lids fell shut a second ago, the others rattle
            new Shot("join", 2.0, V(-52f, 5.5f, 9f), V(-47f, 4.2f, 26f), 50f),
            new Shot("yard", 2.0, V(8f, 9f, 20f), V(24f, 9f, 60f), 60f),
            new Shot("siege", 8.0, V(24.5f, 8.4f, 21.6f), V(24.6f, 9.6f, 40f), 66f),
            new Shot("bridge", 14.0, V(24.4f, 17.2f, 66f), V(25.6f, 14.2f, 56f), 66f),
            new Shot("board", 6.0, V(20f, 17.6f, 62f), V(0f, 14.4f, 70f), 60f),
            new Shot("cranes", 4.0, V(-30f, 17.5f, 74f), V(-41f, 18f, 104f), 62f),
            new Shot("knight", 4.0, V(-32.5f, 16.6f, 80f), V(-37.5f, 14.4f, 90f), 58f),
            new Shot("gate", 4.0, V(-4.5f, 16f, 97.5f), V(.5f, 17.6f, 105f), 60f),   // the gatehouse's own, for ever shut
            new Shot("house", 4.0, V(-40f, 25.5f, 109f), V(-13f, 26.5f, 112f), 60f),
            new Shot("banner", 4.0, V(-23f, 24.2f, 108.5f), V(-15f, 26.4f, 112f), 60f),
            new Shot("gust", 2.2, V(-23f, 24.2f, 108.5f), V(-15f, 26.4f, 112f), 60f),
            new Shot("roof", 2.2, V(-27f, 35f, 88f), V(-4f, 36f, 108f), 60f),
            new Shot("keep", 4.0, V(-5f, 33f, 112f), V(0f, 32f, 147f), 60f),
            new Shot("last", 4.0, V(-12f, 36.5f, 111f), V(3f, 36.5f, 147f), 60f),
            // The court at the section's end (SectionCourt, R1178) from the bailey, from its own gate, and the gate's foot, where the
            // bridge's rails end.
            new Shot("citadel", 4.0, V(-44f, 20f, 112f), V(4f, 30f, 150f), 58f),
            new Shot("ward", 4.0, V(0f, 33.4f, 149.5f), V(0f, 34f, 177f), 70f),
            new Shot("gatefoot", 4.0, V(.4f, 31.9f, 141.2f), V(-3f, 30.7f, 144.1f), 42f),
            new Shot("back", 4.0, V(2f, 41f, 143f), V(-6f, 8f, 40f), 60f),
            // The land round the castle, from the walls one climbs (RookRampartLand); the last two look through the court's gate and
            // back at it from the court, where the land must still be there.
            new Shot("west", 2.0, V(-54f, 10.4f, 33f), V(-118f, -8f, -6f), 60f),
            new Shot("east", 2.0, V(54f, 10.4f, 33f), V(118f, -8f, -6f), 60f),
            new Shot("south", 2.0, V(0f, 9.8f, 20.5f), V(6f, -3f, -60f), 60f),
            new Shot("river", 2.0, V(-55f, 18.4f, 77f), V(-128f, -6f, 42f), 60f),
            new Shot("high", 2.0, V(-13.5f, 34.6f, 121f), V(-120f, 0f, 78f), 60f),
            new Shot("ridge", 2.0, V(-24f, 27f, 104f), V(-46f, 16f, 156f), 60f),
            new Shot("door", 2.0, V(.4f, 32.4f, 138f), V(-.2f, 32.6f, 150f), 60f),
            new Shot("beyond", 2.0, V(1.6f, 33f, 160f), V(-.4f, 32.4f, 147f), 60f),
        };

        // Where a pawn stands along the course and which way it runs (x, z); the game's camera hangs behind it.
        static readonly (Vector3 at, Vector2 way)[] Course =
        {
            (V(-10f, 0f, -14f), new Vector2(.1f, 1f)), (V(-14f, 0f, 0f), new Vector2(0f, 1f)), (V(-16f, 1.5f, 9f), new Vector2(-.1f, 1f)),
            (V(-24f, 6f, 21.5f), new Vector2(1f, 0f)), (V(-6f, 6f, 21.5f), new Vector2(1f, 0f)), (V(7f, 5.8f, 21.5f), new Vector2(1f, .05f)),
            (V(18f, 6f, 21.5f), new Vector2(.7f, .7f)), (V(21f, 6f, 27f), new Vector2(0f, 1f)), (V(24f, 14f, 62f), new Vector2(-1f, .35f)),
            (V(14f, 14f, 64f), new Vector2(-1f, .3f)), (V(0f, 14f, 68f), new Vector2(-1f, .1f)), (V(-14f, 14f, 74f), new Vector2(-1f, .2f)),
            (V(-28f, 14f, 75.5f), new Vector2(-1f, .1f)), (V(-40f, 14f, 77.5f), new Vector2(.1f, 1f)), (V(-41f, 20f, 90f), new Vector2(.05f, 1f)),
            (V(-41f, 22f, 103f), new Vector2(1f, .3f)), (V(-30f, 22f, 105.5f), new Vector2(1f, .25f)), (V(-18f, 22f, 108f), new Vector2(1f, .4f)),
            (V(-11f, 30f, 110f), new Vector2(.8f, .6f)), (V(-3f, 30f, 114f), new Vector2(.3f, 1f)), (V(0f, 30f, 124f), new Vector2(0f, 1f)),
            (V(0f, 30f, 136f), new Vector2(0f, 1f)), (V(0f, 30f, 118f), new Vector2(-.4f, -1f)), (V(-30f, 22f, 105.5f), new Vector2(-1f, -.3f)),
        };

        static Shot Behind(int i)
        {
            var (at, way) = Course[i];
            var ahead = new Vector3(way.x, 0f, way.y).normalized;
            return new Shot("run" + (i + 1).ToString("00", CultureInfo.InvariantCulture), 2.0 + i, at - ahead * 5.6f + Vector3.up * 3.4f, at + ahead * 2f + Vector3.up * 1.5f, 60f);
        }

        static RookRampartPlayShots()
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

        [MenuItem("ChessFight/Pawn Rush/Validate/Rook Rampart Pictures (Play)", false, 218)]
        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            // The scene's own round, playtest and camera off: only the rampart comes in.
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
            if (change == PlayModeStateChange.EnteredPlayMode) new GameObject("Rook rampart shots").AddComponent<Runner>();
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
            Debug.LogError("[RookRampartShots] gave up after " + GiveUpSeconds + " s");
            if (Application.isBatchMode) EditorApplication.Exit(3);
            else EditorApplication.isPlaying = false;
        }

        sealed partial class Runner : MonoBehaviour
        {
            readonly StringBuilder report = new StringBuilder();
            Camera cam;
            GameObject section;

            IEnumerator Start()
            {
                bool grey = Args.Contains("-rrGrey");
                RookRampartDressing.Enabled = !grey;
                RookRampartDressing.LodOn = !Args.Contains("-rrNoLod");
                var only = Arg("-rrShots").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                int.TryParse(Arg("-rrTime"), out int timed);
                Directory.CreateDirectory(Folder);
                Application.targetFrameRate = 60;
                Line("R1153 rook rampart in Play, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + (grey ? ", GREY BOX" : "")
                     + (RookRampartDressing.LodOn ? "" : ", no LOD") + ", " + SystemInfo.graphicsDeviceName);
                Stage();
                section = Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
                section.name = "Early_1-5_RookRampart";
                var joins = GfxShots.Joins(section, section.name);
                for (int i = 0; i < 40; i++) yield return null;
                Time.timeScale = 0f;
                GameSurfaces.Dress(GameSurfaces.LitOn);
                GameGrass.Grow();
                GfxSections.Find();
                var rush = section.GetComponent<PawnRushSection>();
                if (rush != null) GfxGround.Now(rush);
                var dressing = section.GetComponentInChildren<RookRampartDressing>(true);
                Line(dressing == null ? "NO DRESSING on the section" : "models " + dressing.Models + ", grey pieces covered " + dressing.Covered.Count + ", parts with a far copy "
                     + dressing.Lods.Count + ", triangles near " + N(dressing.Near) + ", far " + N(dressing.Far) + (dressing.Missing.Length > 0 ? ", MISSING" + dressing.Missing : ""));
                Unpainted();
                Standing();
                var land = section.GetComponentInChildren<RookRampartLand>(true);
                Line(land == null ? "no land round it" : "the land round it: " + land.Parts + " parts");
                int made = 0;
                bool filming = Args.Contains("-rrFilm");
                if (filming)
                {
                    yield return Film(only);
                    made = films;
                }
                foreach (var shot in filming ? new Shot[0] : Args.Contains("-rrWalk") ? Course.Select((_, i) => Behind(i)).ToArray() : All)
                {
                    if (only.Length > 0 && !only.Contains(shot.name)) continue;
                    double at = shot.time;
                    ObstacleClock.Use(() => at);
                    var frame = section.transform;
                    var eye = frame.TransformPoint(shot.eye);
                    cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(frame.TransformPoint(shot.target) - eye, Vector3.up));
                    cam.fieldOfView = shot.fov;
                    var target = new RenderTexture(shot.width, shot.height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                    target.Create();
                    GameProbes.Now(cam);
                    // The devices are bodies: they go to the clock's place in the physics step, so the time must run for that.
                    Time.captureDeltaTime = 1f / 30f;
                    Time.timeScale = 1f;
                    for (int i = Mathf.RoundToInt(shot.run * 30f); i >= 0; i--) { at = shot.time - i / 30.0; Draw(target); yield return null; }
                    for (int i = 0; i < 3; i++) yield return null;
                    Time.timeScale = 0f;
                    Time.captureDeltaTime = 0f;
                    // A few frames at the place: the devices, the zone lights, the shadow cascades settle.
                    for (int i = 0; i < 8; i++) { Draw(target); yield return null; }
                    Save(target, Path.Combine(Folder, "rr_" + shot.name + (grey ? "_grey" : "") + ".png"));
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
                    Line("rr_" + shot.name + ": clock " + at.ToString("0.0", CultureInfo.InvariantCulture) + " s, " + N(triangles) + " triangles in " + renderers + " renderers"
                         + (land != null && !land.Shown ? ", the land not drawn" : "") + cost);
                    target.Release();
                    Destroy(target);
                }
                Line(made + (filming ? " films" : " pictures"));
                File.AppendAllText(Path.Combine(Folder, "shots.txt"), report.ToString() + "\n");
                ObstacleClock.Use(null);
                ZoneLight.Instant = false;
                Time.timeScale = 1f;
                RookRampartDressing.Enabled = RookRampartDressing.LodOn = true;
                if (joins != null) Destroy(joins);
                SessionState.SetInt(CodeKey, made > 0 && (grey || dressing != null && dressing.Missing.Length == 0) ? 0 : 1);
                EditorApplication.isPlaying = false;
            }

            static string N(long v) => v.ToString("N0", CultureInfo.InvariantCulture);

            void Line(string text)
            {
                report.AppendLine(text);
                Debug.Log("[RookRampartShots] " + text);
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
                cam = new GameObject("Rook rampart shots camera").AddComponent<Camera>();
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
                        if (m == null || m.name.StartsWith("RR _", StringComparison.Ordinal) || m.name.StartsWith("RR |", StringComparison.Ordinal))
                        {
                            if (++n <= 8) Line("UNPAINTED " + r.name + ": " + (m != null ? m.name : "no material"));
                            break;
                        }
                Line(n + " parts without their material");
            }

            // Whether a model hangs where its grey piece stood: the two boxes' middles and sizes, for a few that tell a wrong
            // turn or scale at once.
            void Standing()
            {
                foreach (var (model, part) in new[] { ("outer", "outer gate"), ("inner", "keep"), ("ground", "lawn"), ("siege_tower", "siege_tower"), ("siege_wheel", "siege_wheel"),
                                                      ("ladder_a", "ladder_a"), ("trapdoor", "trapdoor"), ("crane_rook", "crane_rook"), ("knight", "knight"), ("trolley", "trolley") })
                {
                    var pivot = section.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == model + " (model)");
                    var r = pivot != null ? pivot.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(q => q.name == part) : null;
                    if (r == null) { Line("  " + model + "/" + part + ": NOT FOUND"); continue; }
                    var b = r.bounds;
                    Line("  " + model + "/" + part + " on " + pivot.parent.name + ": middle " + b.center.ToString("0.0") + ", size " + b.size.ToString("0.0"));
                }
            }
        }
    }
}
#endif

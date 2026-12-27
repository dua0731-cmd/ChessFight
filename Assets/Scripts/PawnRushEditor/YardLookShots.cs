#if CF_URP
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ChessFight.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // The practice yard in its own light and in a match's, from the same places in the same moment (JY 2026-12-25, whose rook rampart
    // looked so much better than what they had just played: "이거 그래픽이 갑자기 왜 이렇게 좋아졌어?"). The yard, the tutorial and the
    // lobby are outside GameGfx's scenes, so they have a sky, a sun and a grade of their own; GfxShots does the same for the maps.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.YardLookShots.RunBatch -logFile <file>
    //         [-yardOut folder] [-yardLooks now,match,...] [-yardScene PracticeYard]
    // The looks: now, as the game draws it; grade, only a match's colours; match, a match's sky, sun (its way too), haze and colours;
    // matchrook, with the rook rampart's own light over it; matchmatte, and every surface as matt as the rampart's stone.
    // Pictures: <folder>/<scene>_<place>_<look>.png. Nothing of the project changes.
    [InitializeOnLoad]
    public static class YardLookShots
    {
        const string ActiveKey = "YardLookShots.Active", CodeKey = "YardLookShots.Code", StartKey = "YardLookShots.Start";
        const string AllLooks = "now,grade,match,matchrook,matchmatte";
        const float GiveUpSeconds = 600f;
        const int Width = 1600, Height = 900;

        // Places in the yard (the tutorial's map is the same): what stands at their back is never in the picture.
        static readonly (string name, Vector3 eye, Vector3 target, float fov)[] Places =
        {
            ("north", new Vector3(4.5f, 2.6f, 19f), new Vector3(-3f, 2.6f, 48f), 60f),
            ("east", new Vector3(27f, 2.4f, -13f), new Vector3(53f, 1.6f, 3f), 60f),
            ("south", new Vector3(9.5f, 2.6f, -13.5f), new Vector3(-8f, .8f, -53f), 60f),
            ("west", new Vector3(-37.2f, 7.4f, -9f), new Vector3(-58f, 1.6f, -28f), 60f),
            ("floor", new Vector3(0f, 3.2f, -14f), new Vector3(2f, 1f, 10f), 60f),
        };

        static YardLookShots()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Watchdog;
        }

        static string Arg(string name, string otherwise)
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : otherwise;
        }

        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            EditorSceneManager.OpenScene("Assets/Scenes/" + Arg("-yardScene", "PracticeYard") + ".unity", OpenSceneMode.Single);
            EditorSceneManager.playModeStartScene = null;
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(CodeKey, 1);
            SessionState.SetFloat(StartKey, (float)EditorApplication.timeSinceStartup);
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (change == PlayModeStateChange.EnteredPlayMode) new GameObject("Yard look shots").AddComponent<Runner>();
            if (change != PlayModeStateChange.EnteredEditMode) return;
            SessionState.EraseBool(ActiveKey);
            if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(CodeKey, 1));
        }

        static void Watchdog()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (EditorApplication.timeSinceStartup - SessionState.GetFloat(StartKey, 0f) < GiveUpSeconds) return;
            SessionState.EraseBool(ActiveKey);
            Debug.LogError("[YardLookShots] gave up after " + GiveUpSeconds + " s");
            if (Application.isBatchMode) EditorApplication.Exit(3);
            else EditorApplication.isPlaying = false;
        }

        sealed class Runner : MonoBehaviour
        {
            readonly List<Behaviour> air = new List<Behaviour>();   // the scene's own clear air: its fog every frame and its volume
            Camera cam;
            Light sun;
            Color sunColour;
            float sunStrength, ambientStrength, fogStart, fogEnd;
            Quaternion sunWay;
            Material sky;
            AmbientMode ambient;
            Color fogColour;
            Volume grade;

            IEnumerator Start()
            {
                string folder = Arg("-yardOut", Path.Combine("Logs", "YardLookShots"));
                Directory.CreateDirectory(folder);
                ShaderUtil.allowAsyncCompilation = false;
                Application.targetFrameRate = 60;
                // The pawn stands, the eagles sit on their perches, the reflections are in (GameLook.Probe).
                yield return new WaitForSecondsRealtime(8f);
                Time.timeScale = 0f;
                string scene = SceneManager.GetActiveScene().name;
                var places = Places.ToList();
                var own = Camera.main;
                if (own != null)
                    places.Insert(0, ("start", own.transform.position, own.transform.position + own.transform.forward * 10f, own.fieldOfView));
                Stage();
                Keep();
                var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
                target.Create();
                int made = 0;
                var roots = SceneManager.GetActiveScene().GetRootGameObjects();
                // The rampart's light reaches as far as the rampart (RookRampartLight.Area): its middle over the yard's.
                transform.position = new Vector3(0f, 0f, -67.5f);
                foreach (string look in Arg("-yardLooks", AllLooks).Split(',').Select(l => l.Trim()).Where(l => l.Length > 0))
                {
                    // The last look out first, and the places' mixer done with it (ZoneLightMixer puts back what it found).
                    var keys = new Dictionary<string, string>();
                    GfxTrials.Set(gameObject, keys, roots);
                    for (int i = 0; i < 3; i++) yield return null;
                    Back();
                    if (look.StartsWith("match")) MatchLight();
                    if (look != "now") MatchGrade();
                    for (int i = 0; i < 3; i++) yield return null;
                    if (look == "matchrook" || look == "matchmatte") keys["rook"] = "1";
                    if (look == "matchmatte") keys["gloss"] = ".13";
                    GfxTrials.Set(gameObject, keys, roots);
                    for (int i = 0; i < 3; i++) yield return null;
                    foreach (var p in FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
                        if (p.mode == ReflectionProbeMode.Realtime) p.RenderProbe();   // the yard as it is lit now, in what shines
                    foreach (var (name, eye, at, fov) in places)
                    {
                        cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
                        cam.fieldOfView = fov;
                        for (int i = 0; i < 8; i++) { Draw(target); yield return null; }
                        Save(target, Path.Combine(folder, scene + "_" + name + "_" + look + ".png"));
                        made++;
                    }
                    Debug.Log($"[YardLookShots] {scene} {look}: sun {sun.intensity:0.00} {sun.color} {sun.transform.eulerAngles}, sky {RenderSettings.skybox.name}, ambient {RenderSettings.ambientMode} "
                              + $"{RenderSettings.ambientIntensity:0.00}, fog {RenderSettings.fogStartDistance:0}-{RenderSettings.fogEndDistance:0} m, own air {air.Count(a => a.enabled)}/{air.Count}, "
                              + $"volumes {string.Join(", ", FindObjectsByType<Volume>(FindObjectsSortMode.None).Where(v => v.enabled).Select(v => v.sharedProfile.name + " " + v.priority))}");
                }
                GfxTrials.Done();
                for (int i = 0; i < 3; i++) yield return null;
                Back();
                Debug.Log("[YardLookShots] " + made + " pictures in " + folder);
                ZoneLight.Instant = false;
                Time.timeScale = 1f;
                SessionState.SetInt(CodeKey, made > 0 ? 0 : 1);
                EditorApplication.isPlaying = false;
            }

            // A camera that sees what the player's sees (GameLook.Prepare leaves out the ones that draw into a texture).
            void Stage()
            {
                cam = new GameObject("Yard look shots camera").AddComponent<Camera>();
                cam.enabled = false;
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

            void Keep()
            {
                sun = RenderSettings.sun;
                sunColour = sun.color;
                sunStrength = sun.intensity;
                sunWay = sun.transform.rotation;
                sky = RenderSettings.skybox;
                ambient = RenderSettings.ambientMode;
                ambientStrength = RenderSettings.ambientIntensity;
                fogStart = RenderSettings.fogStartDistance;
                fogEnd = RenderSettings.fogEndDistance;
                fogColour = RenderSettings.fogColor;
                foreach (var b in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                    if (b.GetType().Name == "TutorialClearAir")
                    {
                        air.Add(b);
                        if (b.TryGetComponent<Volume>(out var volume)) air.Add(volume);
                    }
            }

            void Back()
            {
                if (grade != null) DestroyImmediate(grade.gameObject);
                foreach (var a in air) a.enabled = true;
                sun.color = sunColour;
                sun.intensity = sunStrength;
                sun.transform.rotation = sunWay;
                RenderSettings.skybox = sky;
                RenderSettings.ambientMode = ambient;
                RenderSettings.ambientIntensity = ambientStrength;
                RenderSettings.fog = true;
                RenderSettings.fogStartDistance = fogStart;
                RenderSettings.fogEndDistance = fogEnd;
                RenderSettings.fogColor = fogColour;
                DynamicGI.UpdateEnvironment();
            }

            // What GameSky does to a match's scene, on this one: it counts as one of them for this Play, with Unity's default sky and
            // plain white sun in the place of its own.
            void MatchLight()
            {
                var scenes = (string[])typeof(GameGfx).GetField("Scenes", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
                scenes[scenes.Length - 1] = SceneManager.GetActiveScene().name;
                foreach (var a in air) a.enabled = false;
                RenderSettings.fog = false;
                RenderSettings.skybox = new Material(Shader.Find("Skybox/Procedural")) { name = "Default-Skybox" };
                sun.color = Color.white;
                if (!GameSky.Apply()) Debug.LogError("[YardLookShots] the match's sky did not come in");
            }

            // GameGrade's volume, over the scene's own grade (the clear air's stands above it: off).
            void MatchGrade()
            {
                foreach (var a in air)
                    if (a is Volume) a.enabled = false;
                grade = new GameObject("Match's grade (trial)").AddComponent<Volume>();
                grade.isGlobal = true;
                grade.priority = GameGrade.Priority;
                grade.sharedProfile = GameGrade.Profile();
            }

            void Draw(RenderTexture target)
            {
                var request = new RenderPipeline.StandardRequest { destination = target };
                if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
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
        }
    }
}
#endif

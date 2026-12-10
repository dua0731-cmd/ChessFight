using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// R975 (사용자 "2번 째 사진 바닥을 실제 소드파이트 경기장을 찍어서 합성하여 그래픽 좋게 표현해줘"): stills of the Sword
    /// Fight arena's board for the loading screen's clash (LoadingScreenView.SwordPick, ④), taken from the real match scene
    /// (SwordFight.unity) played alone: the board as the arena builds it, with its lamps and the scene's own post-processing
    /// (the match's own camera renders them), the pieces hidden. Pictures: Logs/SwordArenaShot/*.png. Batch on the test copy
    /// so the Editor can keep this project open:
    ///   Unity -batchmode -projectPath &lt;copy&gt; -executeMethod ChessFight.RagdollLab.Editor.SwordArenaShot.RunPlayBatch -logFile &lt;file&gt;
    /// (exits by itself). Also from the menu.
    /// </summary>
    [InitializeOnLoad]
    public static class SwordArenaShot
    {
        const string ActiveKey = "ChessFight.R975.SwordArenaShot.Active";
        const string ExitKey = "ChessFight.R975.SwordArenaShot.Exit";
        const string Scene = "Assets/Scenes/SwordFight.unity";
        const double SettleSeconds = 5, RuntimeLimit = 120, StartLimit = 120;
        const int Width = 1920, Height = 1080;
        static double requestedAt, idleAt, beganAt;

        // each still: its name, where the camera stands and where it looks (in board half-sizes from the middle, y up), and
        // its field of view
        static readonly (string name, Vector3 at, Vector3 look, float fov)[] Shots =
        {
            ("low_white", new Vector3(0f, .45f, -1.55f), new Vector3(0f, 0f, .2f), 42f),
            ("low_black", new Vector3(0f, .45f, 1.55f), new Vector3(0f, 0f, -.2f), 42f),
            ("low_side", new Vector3(-1.55f, .45f, 0f), new Vector3(.2f, 0f, 0f), 42f),
            ("mid_corner", new Vector3(-1.2f, .75f, -1.2f), new Vector3(.1f, 0f, .1f), 44f),
            ("high_white", new Vector3(0f, 1.1f, -1.5f), new Vector3(0f, 0f, 0f), 46f),
        };

        static SwordArenaShot()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += CompleteExit;
        }

        // R977: the other job, the loading clash's 3D piece pictures (SwordClashFigures) saved as they come out
        const string FiguresKey = "ChessFight.R975.SwordArenaShot.Figures";

        [MenuItem("ChessFight/Sword Fight/Arena Stills For Loading (R975)", false, 41)]
        public static void RunMenu() => RunPlayBatch();

        [MenuItem("ChessFight/Sword Fight/Clash Figure Pictures (R977)", false, 42)]
        public static void RunFiguresMenu() => RunFiguresBatch();

        public static void RunFiguresBatch()
        {
            SessionState.SetBool(FiguresKey, true);
            Begin();
        }

        public static void RunPlayBatch()
        {
            SessionState.SetBool(FiguresKey, false);
            Begin();
        }

        static void Begin()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            requestedAt = idleAt = EditorApplication.timeSinceStartup;
            EditorApplication.update -= BeginPlayWhenIdle;
            EditorApplication.update += BeginPlayWhenIdle;
        }

        static void BeginPlayWhenIdle()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now - requestedAt > StartLimit)
            {
                EditorApplication.update -= BeginPlayWhenIdle;
                SessionState.SetBool(ActiveKey, false);
                Debug.LogError("[SwordArenaShot] FAIL: the Editor did not settle before Play Mode");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { idleAt = now; return; }
            if (now - idleAt < 2f) return;
            EditorApplication.update -= BeginPlayWhenIdle;
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                beganAt = EditorApplication.timeSinceStartup;
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) CompleteExit();
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;
            double age = EditorApplication.timeSinceStartup - beganAt;
            var arena = Object.FindFirstObjectByType<SwordFightArena>();
            bool late = age > RuntimeLimit;
            if (!late && (arena == null || age < SettleSeconds)) return;
            EditorApplication.update -= Tick;
            if (SessionState.GetBool(FiguresKey, false)) TakeFigures();
            else if (arena != null) Take(arena);
            else Debug.LogError("[SwordArenaShot] FAIL: no SwordFightArena in " + RuntimeLimit + " s");
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            EditorApplication.isPlaying = false;
        }

        static void Take(SwordFightArena arena)
        {
            // the pieces off the picture: only the board and the hall
            foreach (var pawn in Object.FindObjectsByType<SwordFightPawn>(FindObjectsSortMode.None))
                foreach (var r in pawn.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            foreach (var r in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) r.enabled = false;

            var cam = Camera.main;
            if (cam == null)
                foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
                    if (c.enabled && c.targetTexture == null && (cam == null || c.depth > cam.depth)) cam = c;
            if (cam == null) { Debug.LogError("[SwordArenaShot] FAIL: no camera"); return; }

            string folder = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "SwordArenaShot");
            Directory.CreateDirectory(folder);
            float half = arena.HalfSize;
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var keepAt = cam.transform.position;
            var keepTurn = cam.transform.rotation;
            float keepFov = cam.fieldOfView;
            var keepTarget = cam.targetTexture;
            var still = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            foreach (var s in Shots)
            {
                cam.transform.position = s.at * half;
                cam.transform.rotation = Quaternion.LookRotation(s.look * half - s.at * half, Vector3.up);
                cam.fieldOfView = s.fov;
                cam.targetTexture = rt;
                cam.Render();
                var was = RenderTexture.active;
                RenderTexture.active = rt;
                still.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                still.Apply();
                RenderTexture.active = was;
                File.WriteAllBytes(Path.Combine(folder, s.name + ".png"), still.EncodeToPNG());
                Debug.Log($"[SwordArenaShot] {s.name}.png (board half {half:0.00} m)");
            }
            cam.targetTexture = keepTarget;
            cam.transform.SetPositionAndRotation(keepAt, keepTurn);
            cam.fieldOfView = keepFov;
            Object.DestroyImmediate(still);
            rt.Release();
            Object.DestroyImmediate(rt);
        }

        // Every pickable piece in both skins on both sides, as the loading clash would show it: Logs/SwordArenaShot/
        // figure_<kind>_<team>_<side>.png (transparent).
        static void TakeFigures()
        {
            string folder = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "SwordArenaShot");
            Directory.CreateDirectory(folder);
            var figures = new ChessFight.Game.SwordClashFigures();
            foreach (var kind in ChessFight.Network.SwordMatchRules.Pickable)
                for (int team = 0; team < 2; team++)
                    for (int side = 0; side < 2; side++)
                    {
                        var picture = figures.Get(kind, team, side == 0) as RenderTexture;
                        if (picture == null) { Debug.LogError($"[SwordArenaShot] FAIL: no picture for {kind} team {team}"); continue; }
                        var was = RenderTexture.active;
                        RenderTexture.active = picture;
                        var still = new Texture2D(picture.width, picture.height, TextureFormat.RGBA32, false);
                        still.ReadPixels(new Rect(0, 0, picture.width, picture.height), 0, 0);
                        still.Apply();
                        RenderTexture.active = was;
                        string name = $"figure_{kind}_{team}_{(side == 0 ? "ours" : "theirs")}.png";
                        File.WriteAllBytes(Path.Combine(folder, name), still.EncodeToPNG());
                        Object.DestroyImmediate(still);
                        Debug.Log("[SwordArenaShot] " + name);
                    }
            figures.Dispose();
        }

        static void CompleteExit()
        {
            if (!SessionState.GetBool(ExitKey, false)) return;
            SessionState.SetBool(ExitKey, false);
            Debug.Log("[SwordArenaShot] done");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChessFight.Game;
using ChessFight.Network;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1135 ⑤: every skill the lobby's 기물 도감 has a piece do (CodexSkillShow), on the real lobby stage and seen as the page is (without
    // its HUD): a sheet of each - the piece on its stand as the key goes down, the camera's way out every fifth of a second,
    // the skill, the way home and the stand again - and what is left behind after the last: gravity, the physics step, the
    // lobby's lights and volumes must be as they were. The AI's own look, not a user check.
    // Tools/Run-CodexShowCapture.ps1 [-Only "sword_king,rush_"].
    [InitializeOnLoad]
    static class CodexShowCapture
    {
        const string ActiveKey = "ChessFight.R1135.CodexShow.Active", ExitKey = "ChessFight.R1135.CodexShow.Exit", CodeKey = "ChessFight.R1135.CodexShow.Code";
        const string Folder = "Logs/CodexShowCapture";
        const int Cols = 4, Rows = 6, CellW = 480, CellH = 270, Wide = 1280, High = 720;
        const float OutEvery = 0.2f, Out = 1.25f, Every = 0.3f, UltEvery = 0.85f, RuntimeLimit = 600f;
        // As NetworkHudView's CodexStand and CodexSpace on its 1280 x 720 page.
        static readonly Vector3 Stand = new Vector3(318f / 1280f, 1f - 484f / 720f, 137f / 720f);
        static readonly Rect Space = Rect.MinMaxRect(40f / 1280f, 1f - 520f / 720f, 608f / 1280f, 1f - 96f / 720f);

        static readonly List<(string name, PieceKind piece, int team, bool sword, string key)> run = new List<(string, PieceKind, int, bool, string)>();
        static readonly List<string> lines = new List<string>(), errors = new List<string>();
        static ISkillShow show;
        static LobbyStage stage;
        static RenderTexture page;
        static Texture2D sheet;
        static int index, cell;
        static bool playing;
        static float startedAt, shownAt, nextAt;
        static double beganAt, askedAt, idleAt, lastTick, worst;   // worst: the longest frame from the press until the picture is up (real ms)
        static Vector3 gravity;
        static float step;
        static string lights;

        static CodexShowCapture()
        {
            EditorApplication.playModeStateChanged += change =>
            {
                if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false)) Begin();
                if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) Leave();
            };
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.delayCall += Leave;
        }

        public static void RunPlayBatch()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.playModeStartScene = null;
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(CodeKey, 1);
            askedAt = idleAt = EditorApplication.timeSinceStartup;
            EditorApplication.update += WhenIdle;
        }

        static void WhenIdle()
        {
            double now = EditorApplication.timeSinceStartup;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) idleAt = now;
            if (now - idleAt < 2f && now - askedAt < 90f) return;
            EditorApplication.update -= WhenIdle;
            EditorApplication.isPlaying = true;
        }

        static void Begin()
        {
            beganAt = EditorApplication.timeSinceStartup;
            Directory.CreateDirectory(Folder);
            Application.logMessageReceived += OnLog;
            var argv = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(argv, "-captureOnly");
            string[] only = at >= 0 && at + 1 < argv.Length ? argv[at + 1].Split(',') : null;
            foreach (var piece in new[] { PieceKind.Pawn, PieceKind.Knight, PieceKind.Bishop, PieceKind.Rook, PieceKind.Queen })
                foreach (string key in new[] { "F", "E" }) Add("rush_", piece, 0, false, key, only);
            foreach (var piece in new[] { PieceKind.King, PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight })
                foreach (string key in new[] { "F", "E", "T", "Q" }) Add("sword_", piece, 1, true, key, only);
            stage = new GameObject("Lobby Stage").AddComponent<LobbyStage>();
            stage.Build();
            page = new RenderTexture(Wide, High, 24, RenderTextureFormat.ARGB32) { name = "Codex capture" };
            if (stage.View != null)
            {
                stage.View.targetTexture = page;
#if CF_URP
                // As GameLook.Prepare has it on the screen (it leaves out what is drawn into a texture).
                var data = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(stage.View);
                data.renderPostProcessing = true;
                data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality = UnityEngine.Rendering.Universal.AntialiasingQuality.High;
#endif
            }
            gravity = Physics.gravity;
            step = Time.fixedDeltaTime;
            lights = Lights();
            Time.captureDeltaTime = 1f / 60f;
            index = 0;
            playing = false;
            EditorApplication.update += Tick;
        }

        static void Add(string mode, PieceKind piece, int team, bool sword, string key, string[] only)
        {
            string name = (mode + piece + "_" + key).ToLowerInvariant();
            if (only == null || only.Any(o => o.Length > 0 && name.StartsWith(o.Trim().ToLowerInvariant()))) run.Add((name, piece, team, sword, key));
        }

        static string Lights() => string.Join(" ", Object.FindObjectsByType<Light>(FindObjectsSortMode.InstanceID).Select(l => l.name + "=" + l.intensity.ToString("0.###")))
            + " ambient=" + RenderSettings.ambientIntensity.ToString("0.###") + " " + RenderSettings.ambientLight + " fog=" + RenderSettings.fog;

        static void OnLog(string condition, string stack, LogType type)
        {
            if (condition != null && condition.Contains(".urtshader")) return;
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception) errors.Add((index < run.Count ? run[index].name + ": " : "") + condition + "\n" + stack);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (EditorApplication.timeSinceStartup - beganAt > RuntimeLimit) throw new InvalidOperationException("took too long");
                if (Time.frameCount < 60) return;
                if (index >= run.Count) { End(); return; }
                var shot = run[index];
                if (!playing)
                {
                    stage.Showcase(true, shot.piece, shot.team, () => Stand, true, shot.sword, -1);
                    if (standing++ < 75) return;   // on its stand, the hall behind it out of focus
                    standing = 0;
                    if (show == null) show = SkillTheatre.Open(() => Space);
                    sheet = new Texture2D(Cols * CellW, Rows * CellH, TextureFormat.RGB24, false);
                    cell = 0;
                    startedAt = Time.time;
                    shownAt = -1f;
                    worst = 0d;
                    lastTick = EditorApplication.timeSinceStartup;
                    Take();
                    show.Play(shot.piece, shot.team, shot.sword, shot.key);
                    playing = true;
                    if (!show.Playing) throw new InvalidOperationException("nothing plays (Resources/CodexShowCast?)");
                    return;
                }
                double at = EditorApplication.timeSinceStartup;
                if (shownAt < 0f) worst = Math.Max(worst, (at - lastTick) * 1000d);
                lastTick = at;
                if (stage.Seen != stage.View)
                {
                    if (shownAt < 0f) nextAt = shownAt = Time.time;
                    if (Time.time >= nextAt && cell < Cols * Rows - 1)
                    {
                        nextAt += Time.time - shownAt < Out ? OutEvery : shot.key == "Q" ? UltEvery : Every;
                        Take();
                    }
                }
                if (show.Playing) return;
                Take();
                sheet.Apply();
                File.WriteAllBytes(Path.Combine(Folder, shot.name + ".jpg"), sheet.EncodeToJPG(88));
                Object.DestroyImmediate(sheet);
                lines.Add($"{shot.name}: {(shownAt < 0f ? "NO PICTURE" : $"up after {shownAt - startedAt:0.00} s, {Time.time - shownAt:0.0} s long, {cell} moments")}, longest frame before it {worst:0} ms");
                if (shownAt < 0f) errors.Add(shot.name + ": no picture");
                playing = false;
                index++;
            }
            catch (Exception e) { errors.Add(e.ToString()); End(); }
        }

        static int standing;

        // The first moments at their full size: the step off the stand.
        static void Whole()
        {
            var was = RenderTexture.active;
            RenderTexture.active = page;
            var picture = new Texture2D(Wide, High, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, Wide, High), 0, 0);
            RenderTexture.active = was;
            File.WriteAllBytes(Path.Combine(Folder, run[index].name + "_" + cell + ".jpg"), picture.EncodeToJPG(88));
            Object.Destroy(picture);
        }

        // The page as it is seen now.
        static void Take()
        {
            stage.Seen.Render();
            if (cell < 5) Whole();
            var small = RenderTexture.GetTemporary(CellW, CellH, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(page, small);
            var was = RenderTexture.active;
            RenderTexture.active = small;
            sheet.ReadPixels(new Rect(0, 0, CellW, CellH), cell % Cols * CellW, (Rows - 1 - cell / Cols) * CellH);
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(small);
            cell++;
        }

        // This assembly does not see RagdollLab.
        static object Static(string type, string field)
        {
            var found = Type.GetType("ChessFight.RagdollLab." + type + ", ChessFight.RagdollLab")?.GetField(field);
            if (found == null) errors.Add("no " + type + "." + field);
            return found?.GetValue(null);
        }

        static int waited;

        static void End()
        {
            // The last one's effects go at the end of a frame.
            if (waited++ == 0) show?.Dispose();
            if (waited < 10) { index = run.Count; return; }
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            Time.captureDeltaTime = 0f;
            void Same(string what, bool so) { if (so) lines.Add("after: " + what + " as before"); else errors.Add("after: " + what + " changed"); }
            Same("gravity", Physics.gravity == gravity);
            Same("physics step", Mathf.Approximately(Time.fixedDeltaTime, step));
            Same("time", Mathf.Approximately(Time.timeScale, 1f));
            string now = Lights();
            Same("lights", now == lights);
            if (now != lights) { lines.Add(lights); lines.Add(now); }
            Same("sword rules", Static("SwordReworkNow", "Settings") == null);
            Same("pieces", Static("RagdollPawn", "All") is System.Collections.ICollection all && all.Count == 0);
            foreach (var e in errors.Distinct().Take(40)) lines.Add("ERROR " + e);
            lines.Add(errors.Count == 0 ? "PASS" : "FAIL: " + errors.Count + " errors");
            File.WriteAllLines(Path.Combine(Folder, "codex_show.txt"), lines);
            SessionState.SetInt(CodeKey, errors.Count == 0 ? 0 : 1);
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            EditorApplication.isPlaying = false;
        }

        static void Leave()
        {
            SessionState.SetBool(ExitKey, false);
            if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(CodeKey, 1));
        }
    }
}

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// 2026-12-31 (the third skills of the king, the rook, the bishop and the queen made again): the match scene (SwordFight.unity) played alone in
    /// Play Mode, in the reworked version, with SwordThirdFilmProbe on it, which films the four skills onto sheets and measures
    /// them (Logs/SwordThirdFilm/*.png, report.txt). Batch on the test copy so the Editor can keep this project open:
    /// Tools/Run-SwordThirdFilm.ps1, which runs
    ///   Unity -batchmode -projectPath &lt;copy&gt; -executeMethod ChessFight.RagdollLab.Editor.SwordThirdFilmCheck.RunPlayBatch -logFile &lt;file&gt;
    /// (exits by itself, never -quit: 0 when nothing failed). Also from the menu. Pictures, not a play test.
    /// </summary>
    [InitializeOnLoad]
    public static class SwordThirdFilmCheck
    {
        const string ActiveKey = "ChessFight.R1229.ThirdFilm.Active";
        const string ExitKey = "ChessFight.R1229.ThirdFilm.Exit";
        const string CodeKey = "ChessFight.R1229.ThirdFilm.Code";
        const string Scene = "Assets/Scenes/SwordFight.unity";
        const double RuntimeLimit = 180, StartLimit = 120;
        static double requestedAt, idleAt, beganAt;

        static SwordThirdFilmCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += CompleteExit;
        }

        [MenuItem("ChessFight/Sword Fight/Film The Third Skills (R1229)", false, 42)]
        public static void RunMenu() => RunPlayBatch();

        public static void RunPlayBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(CodeKey, 1);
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
                Debug.LogError("[SwordThirdFilm] FAIL: the Editor did not settle before Play Mode");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { idleAt = now; return; }
            if (now - idleAt < 2f) return;
            EditorApplication.update -= BeginPlayWhenIdle;
            Debug.Log("[SwordThirdFilm] entering Play Mode in " + Scene);
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                beganAt = EditorApplication.timeSinceStartup;
                new GameObject("Sword third film probe (R1229)").AddComponent<SwordThirdFilmProbe>();
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) CompleteExit();
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            // R516: the Editor's Error Pause would stop Play on a pipeline message that is not the game's.
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;
            bool late = EditorApplication.timeSinceStartup - beganAt > RuntimeLimit;
            if (!SwordThirdFilmProbe.Done && !late) return;
            if (late && !SwordThirdFilmProbe.Done) Debug.LogError("[SwordThirdFilm] FAIL: the film ran past " + RuntimeLimit + " s");
            int code = SwordThirdFilmProbe.Done && SwordThirdFilmProbe.Failures == 0 ? 0 : 1;
            EditorApplication.update -= Tick;
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            SessionState.SetInt(CodeKey, code);
            EditorApplication.isPlaying = false;
        }

        static void CompleteExit()
        {
            if (!SessionState.GetBool(ExitKey, false)) return;
            SessionState.SetBool(ExitKey, false);
            int code = SessionState.GetInt(CodeKey, 1);
            Debug.Log("[SwordThirdFilm] done, exit code " + code);
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }
    }
}

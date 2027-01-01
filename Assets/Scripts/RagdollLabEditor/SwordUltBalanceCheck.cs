using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// 2027-01-01 (R1033; the user: "궁극기 밸런스도 맞춰줘"): plays the arena skill test on the 4 v 4 board (2.5 m squares) with
    /// SwordUltBalanceProbe on it (each ultimate cast again and again, who was struck and who fell counted), then leaves. Batch on
    /// the test copy so the Editor can keep this project open: Tools/Run-SwordUltBalance.ps1, which runs
    ///   Unity -batchmode -projectPath &lt;copy&gt; -executeMethod ChessFight.RagdollLab.Editor.SwordUltBalanceCheck.RunPlayBatch -logFile &lt;file&gt;
    /// (exits by itself, never -quit). Not a play test with people and not online.
    /// </summary>
    [InitializeOnLoad]
    public static class SwordUltBalanceCheck
    {
        const string Scene = "Assets/Scenes/SkillTest/SwordFight_ArenaSkillTest/SwordFight_ArenaSkillTest.unity";
        const string ActiveKey = "ChessFight.R1033.UltBalance.Active", ExitKey = "ChessFight.R1033.UltBalance.Exit", CodeKey = "ChessFight.R1033.UltBalance.Code";
        const double RuntimeLimit = 900, StartLimit = 180;
        static double requestedAt, idleAt, beganAt;

        static SwordUltBalanceCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += CompleteExit;
        }

        public static void RunPlayBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            foreach (var stage in Object.FindObjectsByType<SwordFightArenaStage>(FindObjectsSortMode.None)) stage.cellSize = 2.5f;   // (a 4 v 4 match's board; this run's only, never saved)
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
                Debug.LogError("[SwordUltBalance] FAIL: the Editor did not settle before Play Mode");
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
                new GameObject("Sword ultimates balance probe (R1033)").AddComponent<SwordUltBalanceProbe>();
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) CompleteExit();
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            // R516: the Editor's Error Pause would stop Play on a message that is not the game's.
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;
            bool late = EditorApplication.timeSinceStartup - beganAt > RuntimeLimit;
            if (!SwordUltBalanceProbe.Done && !late) return;
            if (!SwordUltBalanceProbe.Done) Debug.LogError("[SwordUltBalance] FAIL: the check ran past " + RuntimeLimit + " s");
            EditorApplication.update -= Tick;
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            SessionState.SetInt(CodeKey, SwordUltBalanceProbe.Done && SwordUltBalanceProbe.Failures == 0 ? 0 : 1);
            EditorApplication.isPlaying = false;
        }

        static void CompleteExit()
        {
            if (!SessionState.GetBool(ExitKey, false)) return;
            SessionState.SetBool(ExitKey, false);
            if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(CodeKey, 1));
        }
    }
}

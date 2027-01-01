using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// 2026-12-31 (R1229): plays the Sword Fight skill test on the match's board with SwordPriorityProbe on it (every skill of the reworked version
    /// against every other and against the sword's cut, counted), then leaves: 0 when every move alone did what it should. Batch on
    /// the test copy so the Editor can keep this project open: Tools/Run-SwordPriority.ps1, which runs
    ///   Unity -batchmode -nographics -projectPath &lt;copy&gt; -executeMethod ChessFight.RagdollLab.Editor.SwordPriorityCheck.RunPlayBatch -logFile &lt;file&gt;
    /// (exits by itself, never -quit). Not a play test with people and not online.
    /// </summary>
    [InitializeOnLoad]
    public static class SwordPriorityCheck
    {
        const string Scene = "Assets/Scenes/SkillTest/SwordFight_ArenaSkillTest/SwordFight_ArenaSkillTest.unity";
        const string ActiveKey = "ChessFight.R1229.Priority.Active", ExitKey = "ChessFight.R1229.Priority.Exit", CodeKey = "ChessFight.R1229.Priority.Code";
        const double RuntimeLimit = 900, StartLimit = 180;
        static double requestedAt, idleAt, beganAt;

        static SwordPriorityCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += CompleteExit;
        }

        public static void RunPlayBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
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
                Debug.LogError("[SwordPriority] FAIL: the Editor did not settle before Play Mode");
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
                new GameObject("Sword priority probe (R1229)").AddComponent<SwordPriorityProbe>();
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
            if (!SwordPriorityProbe.Done && !late) return;
            if (!SwordPriorityProbe.Done) Debug.LogError("[SwordPriority] FAIL: the check ran past " + RuntimeLimit + " s");
            EditorApplication.update -= Tick;
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            SessionState.SetInt(CodeKey, SwordPriorityProbe.Done && SwordPriorityProbe.Failures == 0 ? 0 : 1);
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

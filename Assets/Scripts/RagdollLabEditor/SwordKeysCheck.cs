using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// 2026-12-31 (R1229): plays the Sword Fight skill test scene with SwordKeysProbe on it (the reworked version's keys, the
    /// bishop's slide, a picture of the skill tiles), then leaves: 0 when nothing failed. With a window, not in batch mode
    /// (the tiles are drawn into a game view only), on the test copy: Tools/Run-SwordKeys.ps1.
    /// </summary>
    [InitializeOnLoad]
    public static class SwordKeysCheck
    {
        const string ActiveKey = "ChessFight.R1229.Keys.Active", ExitKey = "ChessFight.R1229.Keys.Exit", CodeKey = "ChessFight.R1229.Keys.Code";
        const double Limit = 300;
        static double beganAt;

        static SwordKeysCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.update += Leave;
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene(SwordFightSkillTestMenu.ScenePath, OpenSceneMode.Single);
            PlayModeWindow.SetViewType(PlayModeWindow.PlayModeViewTypes.GameView);
            PlayModeWindow.SetCustomRenderingResolution(1280, 720, "Sword keys 1280x720");
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(CodeKey, 1);
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                beganAt = EditorApplication.timeSinceStartup;
                new GameObject("Sword keys probe (R1229)").AddComponent<SwordKeysProbe>();
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) EditorApplication.update += Leave;
        }

        /// <summary>Asked again each tick until it goes (asked once, the Editor stayed open on 12-31 and held the copy).</summary>
        static void Leave()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.Exit(SessionState.GetInt(CodeKey, 1));
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;
            bool late = EditorApplication.timeSinceStartup - beganAt > Limit;
            if (!SwordKeysProbe.Done && !late) return;
            EditorApplication.update -= Tick;
            if (!SwordKeysProbe.Done) Debug.LogError("[SwordKeys] FAIL: it ran past " + Limit + " s");
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            SessionState.SetInt(CodeKey, SwordKeysProbe.Done && SwordKeysProbe.Failures == 0 ? 0 : 1);
            EditorApplication.isPlaying = false;
        }
    }
}

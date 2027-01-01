using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// 2027-01-01 (R1028): plays the skill test on the match's board alone in Play Mode with SwordUltFilmProbe on it (the king's
    /// walk, moment by moment), or with RushKingFilmProbe Pawn Rush's own skill test scene (what must not change). Batch on the
    /// test copy so the Editor can keep this project open: Tools/Run-SwordUltFilm.ps1, which runs
    ///   Unity -batchmode -projectPath &lt;copy&gt; -executeMethod ChessFight.RagdollLab.Editor.SwordUltFilmCheck.RunPlayBatch -logFile &lt;file&gt;
    /// (exits by itself, never -quit: 0 when nothing failed). Pictures, not a play test.
    /// </summary>
    [InitializeOnLoad]
    public static class SwordUltFilmCheck
    {
        const string ActiveKey = "ChessFight.R1028.UltFilm.Active", ExitKey = "ChessFight.R1028.UltFilm.Exit",
            CodeKey = "ChessFight.R1028.UltFilm.Code", RushKey = "ChessFight.R1028.UltFilm.Rush";
        const string Scene = "Assets/Scenes/SkillTest/SwordFight_ArenaSkillTest/SwordFight_ArenaSkillTest.unity";
        const string RushScene = "Assets/Scenes/SkillTest/PawnRush_SkillTest/PawnRush_SkillTest.unity";
        const double RuntimeLimit = 1200, StartLimit = 120;
        static double requestedAt, idleAt, beganAt;

        static SwordUltFilmCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += CompleteExit;
        }

        [MenuItem("ChessFight/Sword Fight/Film King Walk (R1028)", false, 45)]
        public static void RunMenu() => Play(false);

        public static void RunPlayBatch() => Play(false);

        /// <summary>Pawn Rush's own instead (RushKingFilmProbe, Logs/RushKingFilm).</summary>
        public static void RunRushBatch() => Play(true);

        static void Play(bool rush)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(rush ? RushScene : Scene, OpenSceneMode.Single);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(RushKey, rush);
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
                Debug.LogError("[SwordUltFilm] FAIL: the Editor did not settle before Play Mode");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { idleAt = now; return; }
            if (now - idleAt < 1f) return;
            EditorApplication.update -= BeginPlayWhenIdle;
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                beganAt = EditorApplication.timeSinceStartup;
                if (SessionState.GetBool(RushKey, false)) new GameObject("Rush king film probe (R1028)").AddComponent<RushKingFilmProbe>();
                else new GameObject("Sword ultimate film probe (R1028)").AddComponent<SwordUltFilmProbe>();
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
            bool late = EditorApplication.timeSinceStartup - beganAt > RuntimeLimit, done = SwordSkillFilm.Done;
            if (!done && !late) return;
            if (late && !done) Debug.LogError("[SwordUltFilm] FAIL: the film ran past " + RuntimeLimit + " s");
            EditorApplication.update -= Tick;
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            SessionState.SetInt(CodeKey, done && SwordSkillFilm.Failures == 0 ? 0 : 1);
            EditorApplication.isPlaying = false;
        }

        static void CompleteExit()
        {
            if (!SessionState.GetBool(ExitKey, false)) return;
            SessionState.SetBool(ExitKey, false);
            int code = SessionState.GetInt(CodeKey, 1);
            Debug.Log("[SwordUltFilm] done, exit code " + code);
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }
    }
}

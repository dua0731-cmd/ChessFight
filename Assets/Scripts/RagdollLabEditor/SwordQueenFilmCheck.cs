using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// 2026-12-31 (R1229, the reworked queen's 암전 and 왕관 검진 made again): the skill test scene played alone in Play Mode
    /// with SwordQueenFilmProbe on it, which films the two skills onto sheets - 암전 also as the piece caught in it sees it -
    /// and measures them (Logs/SwordQueenFilm/*.png, report.txt). Batch on the test copy so the Editor can keep this project
    /// open: Tools/Run-SwordQueenFilm.ps1, which runs
    ///   Unity -batchmode -projectPath &lt;copy&gt; -executeMethod ChessFight.RagdollLab.Editor.SwordQueenFilmCheck.RunPlayBatch -logFile &lt;file&gt;
    /// (exits by itself, never -quit: 0 when nothing failed). Also from the menu. Pictures, not a play test.
    /// </summary>
    [InitializeOnLoad]
    public static class SwordQueenFilmCheck
    {
        const string ActiveKey = "ChessFight.R1229.QueenFilm.Active";
        const string ExitKey = "ChessFight.R1229.QueenFilm.Exit";
        const string CodeKey = "ChessFight.R1229.QueenFilm.Code";
        const string KingKey = "ChessFight.R1229.QueenFilm.King";
        const string Scene = "Assets/Scenes/SkillTest/SwordFight_SkillTest/SwordFight_SkillTest.unity";
        // (The king's floor light is the board square he stands on: he is filmed on the match's board.)
        const string KingScene = "Assets/Scenes/SkillTest/SwordFight_ArenaSkillTest/SwordFight_ArenaSkillTest.unity";
        const double RuntimeLimit = 240, StartLimit = 120;
        static double requestedAt, idleAt, beganAt;

        static SwordQueenFilmCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += CompleteExit;
        }

        [MenuItem("ChessFight/Sword Fight/Film Queen Dark And Crown (R1229)", false, 43)]
        public static void RunMenu() => RunPlayBatch();

        [MenuItem("ChessFight/Sword Fight/Film King Counter (R1229)", false, 44)]
        public static void RunKingMenu() => RunKingBatch();

        public static void RunPlayBatch() => Play(false);

        /// <summary>The king's counter instead (SwordKingFilmProbe, Logs/SwordKingFilm).</summary>
        public static void RunKingBatch() => Play(true);

        static void Play(bool king)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            // (-queenPart Board: her crown on the match's board as well: its wood is what the swords cut.)
            var said = System.Environment.GetCommandLineArgs();
            bool board = king;
            for (int i = 0; i + 1 < said.Length; i++) if (said[i] == "-queenPart" && said[i + 1] == "Board") board = true;
            EditorSceneManager.OpenScene(board ? KingScene : Scene, OpenSceneMode.Single);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(KingKey, king);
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
                Debug.LogError("[SwordQueenFilm] FAIL: the Editor did not settle before Play Mode");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { idleAt = now; return; }
            if (now - idleAt < 2f) return;
            EditorApplication.update -= BeginPlayWhenIdle;
            Debug.Log("[SwordQueenFilm] entering Play Mode in " + Scene);
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                beganAt = EditorApplication.timeSinceStartup;
                if (SessionState.GetBool(KingKey, false)) new GameObject("Sword king film probe (R1229)").AddComponent<SwordKingFilmProbe>();
                else new GameObject("Sword queen film probe (R1229)").AddComponent<SwordQueenFilmProbe>();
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
            bool king = SessionState.GetBool(KingKey, false), done = king ? SwordSkillFilm.Done : SwordQueenFilmProbe.Done;
            if (!done && !late) return;
            if (late && !done) Debug.LogError("[SwordQueenFilm] FAIL: the film ran past " + RuntimeLimit + " s");
            int code = done && (king ? SwordSkillFilm.Failures : SwordQueenFilmProbe.Failures) == 0 ? 0 : 1;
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
            Debug.Log("[SwordQueenFilm] done, exit code " + code);
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }
    }
}

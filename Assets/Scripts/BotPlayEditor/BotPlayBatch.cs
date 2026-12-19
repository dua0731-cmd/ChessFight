using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChessFight.BotPlay.Editor
{
    // AI bot test, stage 0: the Editor's two ways in, both for a COPY of the project in batch mode (the user's own
    // Editor is never used for these runs).
    //
    // Bot matches in the Editor's Play Mode (no build needed; the runner itself reads the -bot... settings):
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.BotPlay.Editor.BotPlayBatch.Run
    //         -botMatch pawnrush -botMatches 2 -botSeed 1000 -botOut <folder> -logFile <file>
    // A Windows player for the fast headless runs (only the match scene; run it with -batchmode -nographics):
    //   Unity -batchmode -quit -projectPath <copy> -executeMethod ChessFight.BotPlay.Editor.BotPlayBatch.BuildPlayer
    //         -botBuildOut C:/cf-gfx/botplay/build/ChessFightBots.exe -logFile <file>
    //   The player is built under its own product name (its own saved settings and LocalLow folder, apart from the real
    //   game's) and without Unity's sound system, so it is silent from its first frame; -botBuildAudio keeps the sound
    //   system (then -botSound at run time plays it). -botDevBuild: a development build.
    [InitializeOnLoad]
    public static class BotPlayBatch
    {
        const string ScenePath = "Assets/Scenes/" + PawnRushBotRunner.SceneName + ".unity";
        const string ActiveKey = "ChessFight.BotPlay.Run";
        // The Editor's master mute before a run set it (an Editor preference of the Windows user, shared by every
        // project's Editor): put back when the run ends, when the Editor quits, or at the next Editor start.
        const string MuteKey = "ChessFight.BotPlay.MuteBefore";
        // The bots' own product name: PlayerPrefs (GameSettings, Unity's saved window size and mode) and
        // persistentDataPath (Player.log, which the real game sends to teammates as its last run - SteamPlayLogs, R1013)
        // go by company and product name, and a bot run must neither read nor change the real game's.
        const string BotProductName = "ChessFighterBots";
        const string AudioSettingsPath = "ProjectSettings/AudioManager.asset";
        const double StartTimeout = 180, IdleSettle = 2;

        static double requestedAt, idleAt;

        static BotPlayBatch()
        {
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.quitting -= RestoreMute;
            EditorApplication.quitting += RestoreMute;
            if (!SessionState.GetBool(ActiveKey, false)) EditorApplication.delayCall += RestoreMute;
        }

        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-botMatch") < 0)
                Debug.LogWarning("[BotPlay] -botMatch is not on the command line: Play Mode will run the scene without bots.");
            // The Editor's own master mute (the Game view's Mute Audio): silent whatever the game's settings write.
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-botSound") < 0)
            {
                if (!EditorPrefs.HasKey(MuteKey)) EditorPrefs.SetInt(MuteKey, EditorUtility.audioMasterMute ? 1 : 0);
                EditorUtility.audioMasterMute = true;
            }
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            SessionState.SetBool(ActiveKey, true);
            requestedAt = idleAt = EditorApplication.timeSinceStartup;
            EditorApplication.update -= BeginPlayWhenIdle;
            EditorApplication.update += BeginPlayWhenIdle;
        }

        static void BeginPlayWhenIdle()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now - requestedAt > StartTimeout)
            {
                EditorApplication.update -= BeginPlayWhenIdle;
                SessionState.SetBool(ActiveKey, false);
                Debug.LogError("[BotPlay] the Editor did not settle before Play Mode");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { idleAt = now; return; }
            if (now - idleAt < IdleSettle) return;
            EditorApplication.update -= BeginPlayWhenIdle;
            Debug.Log("[BotPlay] entering Play Mode");
            EditorApplication.isPlaying = true;
        }

        static void RestoreMute()
        {
            if (!EditorPrefs.HasKey(MuteKey)) return;
            EditorUtility.audioMasterMute = EditorPrefs.GetInt(MuteKey, 0) == 1;
            EditorPrefs.DeleteKey(MuteKey);
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            // The Editor's Error Pause would stop a long run on a message that is not the game's.
            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                EditorApplication.update -= Unpause;
                EditorApplication.update += Unpause;
            }
            if (change == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.SetBool(ActiveKey, false);
                EditorApplication.update -= Unpause;
                RestoreMute();
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
        }

        static void Unpause()
        {
            if (EditorApplication.isPlaying && EditorApplication.isPaused) EditorApplication.isPaused = false;
        }

        public static void BuildPlayer()
        {
            string output = Arg("-botBuildOut", "C:/cf-gfx/botplay/build/ChessFightBots.exe");
            bool withAudio = Array.IndexOf(Environment.GetCommandLineArgs(), "-botBuildAudio") >= 0;
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = Array.IndexOf(Environment.GetCommandLineArgs(), "-botDevBuild") >= 0 ? BuildOptions.Development : BuildOptions.None,
            };
            // Two project settings for this build only, both put back below (the project's files are not meant to
            // change: the copy stays equal to main).
            string productBefore = PlayerSettings.productName;
            bool audioOffBefore = AudioDisabled;
            bool audioOff = audioOffBefore;
            BuildReport report = null;
            try
            {
                PlayerSettings.productName = BotProductName;
                // Project Settings > Audio > Disable Unity Audio: a player with no sound system cannot make a sound,
                // in whatever order the game and the runner write the volume.
                if (!withAudio) AudioDisabled = true;
                audioOff = AudioDisabled;
                if (!withAudio && !audioOff)
                    Debug.LogError("[BotPlay] could not switch Unity's sound system off for this build: no player built (-botBuildAudio builds one with sound)");
                else report = BuildPipeline.BuildPlayer(options);
            }
            finally
            {
                PlayerSettings.productName = productBefore;
                AudioDisabled = audioOffBefore;
                // (a build saves the project first, the two build-only values with it: the files get the old values back)
                AssetDatabase.SaveAssets();
            }
            if (report == null)
            {
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            var summary = report.summary;
            if (summary.result == BuildResult.Succeeded) WriteBuildNote(output, audioOff);
            Debug.Log($"[BotPlay] player build {summary.result}: {summary.outputPath}, {summary.totalSize / (1024 * 1024)} MB, " +
                      $"{summary.totalTime.TotalSeconds:0} s, {summary.totalErrors} errors, product {BotProductName}, sound system {(audioOff ? "off" : "on")}");
            if (Application.isBatchMode) EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        // Project Settings > Audio > Disable Unity Audio (AudioManager.asset's m_DisableAudio), in memory: the build
        // reads the setting from there, and this class does not save it.
        static bool AudioDisabled
        {
            get
            {
                var property = AudioProperty(out _);
                return property != null && property.boolValue;
            }
            set
            {
                var property = AudioProperty(out var settings);
                if (property == null || property.boolValue == value) return;
                property.boolValue = value;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        static SerializedProperty AudioProperty(out SerializedObject settings)
        {
            settings = null;
            var assets = AssetDatabase.LoadAllAssetsAtPath(AudioSettingsPath);
            if (assets == null || assets.Length == 0 || assets[0] == null) return null;
            settings = new SerializedObject(assets[0]);
            return settings.FindProperty("m_DisableAudio");
        }

        // One line in the player's data folder that the runner writes into its log and every match_start line
        // (PawnRushBotRunner.BuildNote): which kind of build played.
        static void WriteBuildNote(string output, bool audioOff)
        {
            try
            {
                string data = Path.Combine(Path.GetDirectoryName(output), Path.GetFileNameWithoutExtension(output) + "_Data");
                string note = $"audio={(audioOff ? "off" : "on")} product={BotProductName} built={DateTime.Now:yyyy-MM-ddTHH:mm} main={CopyHead()}";
                File.WriteAllText(Path.Combine(data, PawnRushBotRunner.BuildNoteFile), note);
            }
            catch (Exception e) { Debug.LogWarning("[BotPlay] no build note written: " + e.Message); }
        }

        // The commit this batch copy was last made equal to: the last line of its _COPY_STATE.txt names it
        // (RigWork/ai-bot-test/proj_mirror.py writes "... made equal to main <hash> ...").
        static string CopyHead()
        {
            try
            {
                string file = Path.Combine(Directory.GetCurrentDirectory(), "_COPY_STATE.txt");
                if (!File.Exists(file)) return "unknown";
                string[] lines = File.ReadAllLines(file);
                for (int i = lines.Length - 1; i >= 0; i--)
                {
                    var m = System.Text.RegularExpressions.Regex.Match(lines[i], @"equal to main ([0-9a-f]{7,40})");
                    if (m.Success) return m.Groups[1].Value;
                    if (lines[i].Trim().Length > 0) break;
                }
            }
            catch (Exception) { }
            return "unknown";
        }

        static string Arg(string name, string fallback)
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : fallback;
        }
    }
}

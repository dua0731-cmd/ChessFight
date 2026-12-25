using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // R1178: a whole Pawn Rush match of the host's own bots in the Editor's Play Mode, for a PC with no build at hand: the
    // match scene under the bot bench's switches (Tools/BotBench/README.md), which the bench reads from the command line
    // here as in a built player. A player quits when the bench is done; the Editor does not, so its bench.json is waited
    // for and the Editor closed. Not people, not online.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.BotMatchRun.RunBatch -logFile <log>
    //         -botMatch pawnrush -botSeed 5012 -botTeamSize 6 -botBrain route -botHostBench 600 -botMaxMatchSeconds 1200
    //         -botWayPartial -botRecord 0 -botOnlineSize -botFrame 60 -botHostBenchLog -botOut <folder>
    // (without -quit: Play Mode ends by itself)
    [InitializeOnLoad]
    public static class BotMatchRun
    {
        const string ScenePath = "Assets/Scenes/PawnRush_Round.unity";
        const string OnKey = "ChessFight.BotMatchRun.On", BeganKey = "ChessFight.BotMatchRun.Began";
        const double Settle = 2.0, RealLimit = 5400.0;

        static double idleSince;

        static BotMatchRun()
        {
            if (SessionState.GetBool(OnKey, false)) EditorApplication.update += Step;
        }

        public static void RunBatch()
        {
            string folder = Folder;
            if (folder == null || Array.IndexOf(Environment.GetCommandLineArgs(), "-botMatch") < 0)
            {
                Debug.LogError("[BotMatchRun] -botMatch pawnrush and -botOut <folder> are needed");
                EditorApplication.Exit(2);
                return;
            }
            Directory.CreateDirectory(folder);
            if (File.Exists(Result)) File.Delete(Result);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            SessionState.SetBool(OnKey, true);
            SessionState.SetString(BeganKey, EditorApplication.timeSinceStartup.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
            idleSince = EditorApplication.timeSinceStartup;
            EditorApplication.update += Step;
        }

        static string Folder
        {
            get
            {
                var words = Environment.GetCommandLineArgs();
                int at = Array.IndexOf(words, "-botOut");
                return at >= 0 && at + 1 < words.Length ? words[at + 1] : null;
            }
        }

        static string Result => Path.Combine(Folder, "bench.json");

        static void Step()
        {
            double now = EditorApplication.timeSinceStartup;
            if (EditorApplication.isPlaying)
            {
                if (File.Exists(Result)) Close(0, "done");
            }
            else if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) idleSince = now;
            else if (now - idleSince > Settle) EditorApplication.isPlaying = true;
            double began = double.Parse(SessionState.GetString(BeganKey, "0"), System.Globalization.CultureInfo.InvariantCulture);
            if (now - began > RealLimit) Close(1, "over " + RealLimit + " s and no bench.json");
        }

        static void Close(int code, string why)
        {
            SessionState.SetBool(OnKey, false);
            EditorApplication.update -= Step;
            Debug.Log("[BotMatchRun] " + why);
            EditorApplication.Exit(code);
        }
    }
}

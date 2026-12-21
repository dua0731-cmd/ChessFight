using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChessFight.Editor
{
    // Installs the two optional packages the prototype is gated on, opens the lab
    // scene and produces the Windows test build.
    //
    // Both packages are installed through the UPM Client API rather than pinned by
    // hand in manifest.json: Steamworks.NET is a git dependency and the Input
    // System version that matches the Editor is resolved by Unity. Commit the
    // manifest.json and packages-lock.json that installation writes.
    [InitializeOnLoad]
    public static class NetworkSetup
    {
        const string IntroScene = "Assets/Scenes/Intro.unity";
        const string LobbyScene = "Assets/Scenes/Lobby.unity";
        // Pawn Rush course 01, the lobby's 폰 러쉬 match scene from 10-08 to R508 (KingRush.unity is gone); kept in the
        // build as the prototype.
        const string PawnRushCourseScene = "Assets/Prototype/PawnRush/Scenes/PawnRush_Course01.unity";
        // The lobby's 폰 러쉬 match scene since R508: a round of random sections (PawnRushRound) ending in the war room.
        const string PawnRushRoundScene = "Assets/Scenes/PawnRush_Round.unity";
        const string RagdollTestScene = "Assets/Scenes/RagdollTest.unity";
        const string PawnRushVictoryScene = "Assets/Scenes/PawnRushVictory.unity";
        const string PawnRushLoseScene = "Assets/Scenes/PawnRushLose.unity";
        // Everything a player can reach, in load order. RagdollTest is development only.
        static readonly string[] ShippedScenes = { IntroScene, LobbyScene, "Assets/Scenes/Tutorial.unity", "Assets/Scenes/PracticeYard.unity", PawnRushCourseScene, PawnRushRoundScene, "Assets/Scenes/SwordFight.unity", PawnRushVictoryScene, PawnRushLoseScene };

        const string Steamworks = "com.rlabrecque.steamworks.net";
        const string SteamworksUrl = "https://github.com/rlabrecque/Steamworks.NET.git?path=/com.rlabrecque.steamworks.net#c21a8f0e31c56ae8707130967faf491f7dd7c0d8";
        const string InputSystem = "com.unity.inputsystem";

        static readonly Queue<(string name, string identifier)> queue = new Queue<(string, string)>();
        static AddRequest request;
        static string installing;
        static double started;

        static bool Installed(string package) =>
            UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().Any(p => p.name == package);
        public static bool SteamworksInstalled => Installed(Steamworks);
        public static bool InputSystemInstalled => Installed(InputSystem);

        static NetworkSetup() { EditorApplication.delayCall += AutoInstall; }

        static void AutoInstall()
        {
            if (Application.isBatchMode || SessionState.GetBool("ChessFight.InstallAttempted", false)) return;
            if (Installed(Steamworks)) return;
            Install();
        }

        [MenuItem("ChessFight/Development/Setup/Install dependencies")]
        public static void Install()
        {
            SessionState.SetBool("ChessFight.InstallAttempted", true);
            if (!Installed(Steamworks)) Enqueue(Steamworks, SteamworksUrl);
            // The Input System package is deliberately NOT installed (2026-09-25): the
            // project runs on "Input Manager (Old)" (no uGUI, see InputSettingsGuard),
            // and with the package present Unity nags on every start to enable its
            // backend, and enabling it kills every HUD click. Input/ compiles only
            // when the package exists, so nothing else needs it.
            Next();
        }

        static void Enqueue(string name, string identifier)
        {
            if (installing == name || queue.Any(item => item.name == name)) return;
            queue.Enqueue((name, identifier));
        }

        static void Next()
        {
            if (request != null || queue.Count == 0) return;
            var item = queue.Dequeue();
            installing = item.name;
            Debug.Log("[ChessFight] Installing " + item.name + " through the Unity Package Manager...");
            request = Client.Add(item.identifier);
            started = EditorApplication.timeSinceStartup;
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
        }

        static void Poll()
        {
            if (request == null) return;
            if (!request.IsCompleted && EditorApplication.timeSinceStartup - started < 180) return;
            EditorApplication.update -= Poll;
            bool ok = request.IsCompleted && request.Status == StatusCode.Success;
            string error = request.Error?.message ?? "Timed out";
            if (ok)
                // The resolved version is what pins every other machine to the same
                // build, so it only helps once manifest.json and the lock file are
                // committed. Nothing else in the project records it.
                Debug.Log("[ChessFight] Installed " + installing + " " + (request.Result?.version ?? "") +
                          ". COMMIT Packages/manifest.json and Packages/packages-lock.json so every machine " +
                          "resolves the same version.");
            else Debug.LogError("[ChessFight] Could not install " + installing + ": " + error +
                                ". Check the internet connection (and Git for Windows for Steamworks), " +
                                "then retry with ChessFight > Development > Setup > Install dependencies.");
            request = null; installing = null;
            Next();
            if (request == null) ReportBackends();
        }

        // Which backend the next Play session will use. Without this the only clue
        // is the Input: line in the HUD, which is easy to miss.
        [MenuItem("ChessFight/Development/Setup/Report input backend")]
        public static void ReportBackends()
        {
            if (InputSystemInstalled) Debug.Log("[ChessFight] Input System installed: movement uses ChessFightControls.inputactions.");
            else Debug.Log("[ChessFight] com.unity.inputsystem is not installed (intended): movement uses the legacy Input Manager.");
        }

        // Play from Intro or Lobby to go online. The other scenes played on their own stay offline
        // and spawn the local playtest character (Pawn Rush course 01: ChessFight > Pawn Rush).
        [MenuItem("ChessFight/Development/Scenes/Intro (online flow)", priority = 0)] static void OpenIntro() => Open(IntroScene);
        [MenuItem("ChessFight/Development/Scenes/Lobby (online)", priority = 1)] static void OpenLobby() => Open(LobbyScene);
        [MenuItem("ChessFight/Development/Ragdoll Lab/Open Test Scene", priority = 21)] static void OpenRagdollTest() => Open(RagdollTestScene);
        // The Pawn Rush result scenes, previewed on their own: R replay, H hide the package.
        [MenuItem("ChessFight/Development/Pawn Rush/Result Preview/Victory", priority = 23)] static void OpenPawnRushVictory() => Open(PawnRushVictoryScene);
        [MenuItem("ChessFight/Development/Pawn Rush/Result Preview/Lose", priority = 24)] static void OpenPawnRushLose() => Open(PawnRushLoseScene);

        static void Open(string scene)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(scene);
        }

        // Private PC test artifact only. The shop test key is deliberately absent
        // from regular builds, independently of the user's Steam beta selection.
        public static void BuildJyTest()
        {
            var args = Environment.GetCommandLineArgs();
            int arg = Array.IndexOf(args, "-jyOutput");
            if (arg < 0 || arg + 1 >= args.Length) throw new ArgumentException("Missing -jyOutput <new folder>");
            var folder = Path.GetFullPath(args[arg + 1]);
            if (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any())
                throw new IOException("Use a new output folder for this build.");
            if (!SteamworksInstalled) throw new InvalidOperationException("Steamworks.NET missing.");
            foreach (var scene in ShippedScenes)
                if (!File.Exists(scene)) throw new FileNotFoundException(scene);
            Directory.CreateDirectory(folder);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = ShippedScenes,
                locationPathName = Path.Combine(folder, "ChessFight.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.CompressWithLz4,
                extraScriptingDefines = new[] { "CHESSFIGHT_JY" }
            });
            var s = report.summary;
            Debug.Log($"[JY] {s.result} | {s.totalSize} bytes | {s.totalErrors} errors | {s.totalWarnings} warnings | {s.totalTime}");
            if (s.result != BuildResult.Succeeded || s.totalErrors != 0)
                throw new InvalidOperationException($"JY test build failed ({s.result}, {s.totalErrors} errors).");
            // A full disk can leave an incomplete .tmp even when the tool reports success.
            var data = Path.Combine(folder, "ChessFight_Data");
            var archive = new FileInfo(Path.Combine(data, "data.unity3d"));
            if (!File.Exists(Path.Combine(folder, "ChessFight.exe")) || !archive.Exists || archive.Length == 0 ||
                File.Exists(archive.FullName + ".tmp"))
                throw new IOException("Incomplete JY player data.");
        }

        [MenuItem("ChessFight/Development/Network/Build Windows development test")]
        public static void Build()
        {
            if (!SteamworksInstalled) throw new InvalidOperationException("Install dependencies first from ChessFight > Development > Setup.");
            // Legacy input is the intended path while the Input System package stays out.
            const string path = "Builds/NetworkTest/ChessFight.exe";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = ShippedScenes,
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            });
            if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Network test build failed.");
            // steam_appid.txt is copied next to the exe by SteamAppIdBuildStep, as for every player build (R523).
            Debug.Log("[ChessFight] Development build: " + Path.GetFullPath(path));
        }
    }
}

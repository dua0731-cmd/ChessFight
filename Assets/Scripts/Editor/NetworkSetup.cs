using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChessFight.Network;
using UnityEditor;
using UnityEditor.Build;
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
        const string RagdollTestScene = "Assets/Scenes/RagdollTest.unity";
        const string PawnRushVictoryScene = "Assets/Scenes/PawnRushVictory.unity";
        const string PawnRushLoseScene = "Assets/Scenes/PawnRushLose.unity";
        // A build made here holds what Unity's own Build button would: the scenes ticked in File > Build Profiles
        // (EditorBuildSettings.asset). The list this file kept of its own had missed the tutorial and the practice yard,
        // and a build without a scene does not offer it (PracticeYard.Available).
        static string[] ShippedScenes => EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
        // R1190: ticked there for the test builds, and not for Steam: the old single course and the Sword Fight skill bed.
        internal static readonly string[] TestScenes =
        {
            "Assets/Prototype/PawnRush/Scenes/PawnRush_Course01.unity",
            "Assets/Scenes/SkillTest/SwordFight_ArenaSkillTest/SwordFight_ArenaSkillTest.unity",
        };
        internal static string[] StoreScenes => ShippedScenes.Except(TestScenes).ToArray();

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

        [MenuItem("ChessFight/Development/Network/Build Windows development test")]
        public static void Build() => BuildPlayer("Builds/NetworkTest/ChessFight.exe", BuildOptions.Development);

        // The one to hand to somebody else, and the kind the game ships as: a development build writes this PC's network
        // address into its boot.config, keeps the development keys and runs slower. The two kinds do not meet online
        // (NetworkRuntime.BuildTag), so everyone in a test needs the same one.
        [MenuItem("ChessFight/Development/Network/Build Windows release test")]
        public static void BuildRelease() => BuildPlayer("Builds/ReleaseTest/ChessFight.exe", BuildOptions.None);

        // R1190 (Docs/Project/WORKPLAN_UI_BOTS_STEAM.md 4-2 and 4-3; the user 2026-12-22 on the play records and the log share:
        // "main에는 남기고 스팀 심사 빌드는 넣지 않을 것임"): the one that goes to Steam, from the same code as the others. BuildKind says what
        // is different in it. It comes out in a folder of its own that can be uploaded as it is: no steam_appid.txt, no debug
        // symbols (kept beside it, they read a crash of this very build), and StoreBuildCheck has read it.
        // Batch: -executeMethod ChessFight.Editor.NetworkSetup.BuildStore
        [MenuItem("ChessFight/Development/Network/Build Windows Steam review build")]
        public static void BuildStore()
        {
            string company = PlayerSettings.companyName, product = PlayerSettings.productName;
            var icons = PlayerSettings.GetIcons(NamedBuildTarget.Standalone, IconKind.Application);
            bool hadIcons = IconEntries().property.arraySize > 0;
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(StoreIcon);
            if (icon == null) throw new InvalidOperationException("The build for Steam has no icon: " + StoreIcon);
            // A build made over an older one could keep files the older one had. Nothing but this menu writes there.
            foreach (string old in new[] { StoreFolder, StoreFolder + "_symbols" }) if (Directory.Exists(old)) Directory.Delete(old, true);
            try
            {
                BuildingStore = true;
                PlayerSettings.companyName = StoreCompany;
                PlayerSettings.productName = StoreProduct;
                // The one picture for every size Windows asks for.
                PlayerSettings.SetIcons(NamedBuildTarget.Standalone, PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Application)
                    .Select(_ => icon).ToArray(), IconKind.Application);
                BuildPlayer(Path.Combine(StoreFolder, "ChessFight.exe"), BuildOptions.None, StoreScenes, BuildKind.StoreDefine);
            }
            finally
            {
                BuildingStore = false;
                PlayerSettings.companyName = company;
                PlayerSettings.productName = product;
                PlayerSettings.SetIcons(NamedBuildTarget.Standalone, icons, IconKind.Application);
                if (!hadIcons)
                {
                    // SetIcons cannot take an entry out again: it left "Standalone, no icons" behind in ProjectSettings (12-25).
                    var (settings, entries) = IconEntries();
                    entries.ClearArray();
                    settings.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            foreach (string symbols in Directory.GetDirectories(StoreFolder, "*DoNotShip*"))
            {
                Directory.CreateDirectory(StoreFolder + "_symbols");
                Directory.Move(symbols, Path.Combine(StoreFolder + "_symbols", Path.GetFileName(symbols)));
            }
            WriteNotices();
            var problems = StoreBuildCheck.Problems(StoreFolder, StoreScenes, TestScenes);
            if (problems.Count > 0)
                throw new InvalidOperationException("This build must NOT go to Steam:\n  " + string.Join("\n  ", problems));
            var files = new DirectoryInfo(StoreFolder).GetFiles("*", SearchOption.AllDirectories);
            Debug.Log($"[ChessFight] Steam review build checked: {StoreFolder} ({files.Length} files, {files.Sum(file => file.Length) / 1e9:0.00} GB, " +
                      $"version {PlayerSettings.bundleVersion}, App ID {(BuildKind.StoreAppId == 0 ? "not in the code yet" : BuildKind.StoreAppId.ToString())})");
        }

        // The icons as ProjectSettings.asset keeps them: one entry for each platform that has any.
        static (SerializedObject settings, SerializedProperty property) IconEntries()
        {
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            return (settings, settings.FindProperty("m_BuildTargetIcons"));
        }

        // What the game carries from others under a licence that asks for its text in every copy: the two fonts (SIL OFL 1.1) and
        // Steamworks.NET (MIT). One file beside the exe, until the game has a screen for it.
        internal const string Notices = "ThirdPartyNotices.txt";

        static void WriteNotices()
        {
            var licences = Directory.GetFiles("Assets/Resources/Fonts", "*-OFL.txt").OrderBy(path => path, StringComparer.Ordinal).ToList();
            licences.Add(Path.Combine(UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().First(p => p.name == Steamworks).resolvedPath, "LICENSE.md"));
            string line = new string('-', 72);
            File.WriteAllText(Path.Combine(StoreFolder, Notices), "This game includes the following third-party software and fonts.\n\n" +
                string.Join("\n\n", licences.Select(path => line + "\n" + (path.EndsWith("-OFL.txt") ? Path.GetFileName(path).Replace("-OFL.txt", " (font)") : "Steamworks.NET") +
                                                            "\n" + line + "\n\n" + File.ReadAllText(path).Trim())) + "\n");
        }

        // The names in the build for Steam: the window's title and the folder and registry key a player's settings are kept under
        // (the exe's own properties stay empty: Unity fills in no name there). They must not change after the release, or every
        // player's settings are gone. The test builds keep the project's (ChessFighter), so a tester's settings stay and the two
        // kinds do not mix.
        // NOT DECIDED by the team yet (WORKPLAN_UI_BOTS_STEAM.md 4-4): taken from the logo in the lobby until then.
        const string StoreCompany = "Chess Fight", StoreProduct = "Chess Fight";
        // The exe's picture, for the build for Steam alone: a draft of 12-25 from the game's own pawn, not picked by the user yet.
        const string StoreIcon = "Assets/Art/Store/GameIcon.png";
        internal static string StoreFolder => Path.GetFullPath("Builds/SteamReview");
        /// <summary>The build being made is the one for Steam (SteamAppIdBuildStep leaves its file out of it).</summary>
        internal static bool BuildingStore { get; private set; }

        static void BuildPlayer(string path, BuildOptions options, string[] scenes = null, params string[] defines)
        {
            if (!SteamworksInstalled) throw new InvalidOperationException("Install dependencies first from ChessFight > Development > Setup.");
            // Legacy input is the intended path while the Input System package stays out.
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes ?? ShippedScenes,
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                options = options,
                extraScriptingDefines = defines
            });
            if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Network test build failed.");
            // steam_appid.txt is copied next to the exe by SteamAppIdBuildStep, as for every player build (R523).
            Debug.Log("[ChessFight] " + (options.HasFlag(BuildOptions.Development) ? "Development" : "Release") + " build: " + Path.GetFullPath(path));
        }
    }
}

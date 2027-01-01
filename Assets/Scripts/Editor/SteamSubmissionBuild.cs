using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChessFight.Network;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ChessFight.Editor
{
    // R1226: the build that goes to Steam. Docs/Project/SECURITY.md 4 found that nothing said so when a test switch was left on;
    // this menu refuses to build until what a submission may not go without is in place, says what else is worth a look, and
    // looks through the finished build. It passes only while SteamEdition.ThisBranch is true, which is for the submission alone. The
    // team's own builds are the two menus beside it.
    static class SteamSubmissionBuild
    {
        const string Menu = "ChessFight/Development/Network/";
        // Not before an IL2CPP build (the menu below) has been played through: what Mono finds by name at run time IL2CPP may have
        // stripped, and nobody has seen one of this game yet.
        const bool WithIl2Cpp = false;

        [MenuItem(Menu + "Check Steam submission", priority = 60)]
        static void Check()
        {
            Look(out var missing, out var notes);
            Tell(missing.Count == 0 ? "Steam 제출 빌드를 만들 수 있습니다." : "아직 Steam 제출 빌드를 만들 수 없습니다.", missing, notes);
        }

        [MenuItem(Menu + "Build Steam submission", priority = 61)]
        static void Build()
        {
            Look(out var missing, out var notes);
            if (missing.Count > 0)
            {
                Tell("아직 Steam 제출 빌드를 만들 수 없습니다.", missing, notes);
                return;
            }
            // Its own folder each time, so nothing of an older build is uploaded with it.
            string folder = "Builds/SteamSubmission/" + Application.version + "_" + DateTime.Now.ToString("MMdd-HHmm");
            NetworkSetup.BuildPlayer(folder + "/ChessFight.exe", BuildOptions.None, WithIl2Cpp);
            var wrong = Inspect(folder);
            notes.Insert(0, "끝났으면 SteamEdition.ThisBranch를 false로 되돌리세요. true로 커밋하면 팀 빌드가 모두 제출판이 됩니다.");
            Tell(wrong.Count == 0 ? "Steam 제출 빌드를 만들었습니다: " + Path.GetFullPath(folder)
                                  : "빌드는 만들었지만 이대로 올리면 안 됩니다: " + Path.GetFullPath(folder), wrong, notes);
        }

        // The user 12-25 took IL2CPP for the submission (harder to take apart), to be tested on its own first.
        [MenuItem(Menu + "Build Windows IL2CPP test", priority = 62)]
        static void BuildIl2Cpp()
        {
            if (!NetworkSetup.Il2CppInstalled)
            {
                Tell("이 PC에서는 IL2CPP 빌드를 만들 수 없습니다.",
                     new List<string> { "Unity Hub에서 이 Unity 버전에 Windows Build Support (IL2CPP)를 추가하세요." }, new List<string>());
                return;
            }
            NetworkSetup.BuildPlayer("Builds/Il2CppTest/ChessFight.exe", BuildOptions.None, true);
        }

        static void Look(out List<string> missing, out List<string> notes)
        {
            missing = new List<string>();
            notes = new List<string>();
            if (!SteamEdition.On) missing.Add("지금은 팀 시험용입니다. Core/SteamEdition.cs의 ThisBranch를 true로 바꾸고 다시 여세요. 빌드가 끝나면 false로 되돌리고, true는 커밋하지 마세요.");
            if (TestSwitch.InEveryBuild || TestSwitch.Logs) missing.Add("시험용 스위치가 켜져 있습니다 (TestSwitch).");
            if (SteamEdition.AppId == 0) missing.Add("Steam 앱 번호가 아직 없습니다 (SteamEdition.AppId).");
            if (!NetworkSetup.SteamworksInstalled) missing.Add("Steamworks.NET 패키지가 없습니다.");
            if (PlayerSettings.companyName == "DefaultCompany") missing.Add("회사 이름을 정해야 합니다. 나중에 바꾸면 저장 위치가 바뀝니다 (Player Settings).");

            notes.Add("게임 이름 " + PlayerSettings.productName + ", 버전 " + PlayerSettings.bundleVersion);
            if (!WithIl2Cpp) notes.Add("Mono로 빌드합니다. IL2CPP는 시험 빌드를 끝까지 해 본 뒤에 켭니다.");
            if (!MatchFixes.Shipped) notes.Add("매칭 고침은 꺼져 있습니다. 사람들이 처음 받는 버전에서 켭니다 (MatchFixes.Shipped).");
            if (!MatchReach.Shipped) notes.Add("매칭 거리는 꺼져 있습니다. Steam에서 맞게 도는 것을 본 뒤에 켭니다 (MatchReach.Shipped).");
            if (!SpeechReader.Present(Path.Combine(Application.streamingAssetsPath, "Speech"))) notes.Add("말풍선 글자 파일이 없어 말이 점 세 개로 보입니다 (Setup > Get speech files).");
        }

        // What may not be in the folder that is uploaded.
        static List<string> Inspect(string folder)
        {
            var wrong = new List<string>();
            foreach (var path in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
            {
                string name = Path.GetFileName(path);
                if (name == "steam_appid.txt") wrong.Add("steam_appid.txt가 들어 있습니다.");
                else if (name.StartsWith(SteamEditionAssemblies.DevTool, StringComparison.OrdinalIgnoreCase)) wrong.Add("개발 도구가 들어 있습니다: " + name);
            }
            foreach (var path in Directory.GetDirectories(folder))
                if (path.IndexOf("DoNotShip", StringComparison.OrdinalIgnoreCase) >= 0 || path.IndexOf("DontShip", StringComparison.OrdinalIgnoreCase) >= 0)
                    wrong.Add("올릴 때 이 폴더는 빼세요: " + Path.GetFileName(path));
            return wrong;
        }

        static void Tell(string head, List<string> missing, List<string> notes)
        {
            string text = string.Join("\n", missing.Select(line => "✕ " + line).Concat(notes.Select(line => "· " + line)));
            if (missing.Count > 0) Debug.LogWarning("[ChessFight] " + head + "\n" + text);
            else Debug.Log("[ChessFight] " + head + "\n" + text);
            if (!Application.isBatchMode) EditorUtility.DisplayDialog(head, text, "확인");
            else if (missing.Count > 0) throw new InvalidOperationException(head + "\n" + text);
        }
    }

    // R1226 (38): the submission sends Unity nothing about its players. Both are the project's settings, on by default; they are off
    // for that build alone and put back after it. The team's builds are made as they always were.
    sealed class QuietForUnity : IDisposable
    {
        readonly bool diagnostics, statistics;

        QuietForUnity()
        {
            diagnostics = UnityEditor.EngineDiagnostics.EngineDiagnosticsSettings.enabled;
            statistics = Statistics;
            UnityEditor.EngineDiagnostics.EngineDiagnosticsSettings.enabled = false;
            Statistics = false;
            if (UnityEditor.EngineDiagnostics.EngineDiagnosticsSettings.enabled || Statistics)
                Debug.LogWarning("[ChessFight] Unity로 보내는 통계 설정을 끄지 못했습니다. 상점의 개인정보 안내에 적어야 합니다.");
        }

        internal static IDisposable Start() => SteamEdition.On ? new QuietForUnity() : null;

        public void Dispose()
        {
            UnityEditor.EngineDiagnostics.EngineDiagnosticsSettings.enabled = diagnostics;
            Statistics = statistics;
        }

        // Player Settings' own "Submit HW Statistics", which has no public property.
        static SerializedObject Settings => new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"));
        static bool Statistics
        {
            get => Settings.FindProperty("submitAnalytics")?.boolValue ?? false;
            set
            {
                var settings = Settings;
                var property = settings.FindProperty("submitAnalytics");
                if (property == null || property.boolValue == value) return;
                property.boolValue = value;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }

    // R1226: the Unity connection the team's AI tools use (com.coplaydev.unity-mcp) has a run-time part that every player build
    // carries along. The Steam submission leaves it out; the package itself stays in the project, for the Editor.
    sealed class SteamEditionAssemblies : IFilterBuildAssemblies
    {
        internal const string DevTool = "MCPForUnity";

        public int callbackOrder => 0;

        public string[] OnFilterAssemblies(BuildOptions buildOptions, string[] assemblies) =>
            !SteamEdition.On ? assemblies
                             : assemblies.Where(path => !Path.GetFileName(path).StartsWith(DevTool, StringComparison.OrdinalIgnoreCase)).ToArray();
    }
}

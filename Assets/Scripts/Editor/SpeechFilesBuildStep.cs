using System.Diagnostics;
using System.IO;
using ChessFight.Network;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using Debug = UnityEngine.Debug;

namespace ChessFight.Editor
{
    // R1193: the files that turn speech into words for the speech bubbles (260 MB) are not in git. A PC that has fetched them
    // once (the menu below, or Tools/Get-SpeechFiles.ps1) gives them to every build by itself, since Unity copies StreamingAssets
    // whole. A build made without them runs just the same, but its bubbles only ever show "…": this says so in the Console.
    sealed class SpeechFilesBuildStep : IPostprocessBuildWithReport
    {
        const string Tool = "Tools/Get-SpeechFiles.ps1";

        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.StandaloneWindows64) return;
            string exe = Path.GetFullPath(report.summary.outputPath);
            string folder = Path.Combine(Path.GetDirectoryName(exe), Path.GetFileNameWithoutExtension(exe) + "_Data", "StreamingAssets", "Speech");
            if (SpeechReader.Present(folder)) Debug.Log("[ChessFight] 말풍선 글자 파일이 빌드에 들어 있음: " + folder);
            else Debug.LogWarning("[ChessFight] 이 빌드에는 말풍선 글자 파일이 없어서, 사람들이 한 말이 글자 대신 점 세 개로만 보입니다. " +
                                  "메뉴 ChessFight > Development > Setup > Get speech files를 한 번 누른 뒤(" + Tool + ", 260 MB) 다시 빌드하세요.");
        }

        [MenuItem("ChessFight/Development/Setup/Get speech files")]
        static void Get()
        {
            // In its own window: 260 MB take a minute or more, and the window says how far it is.
            Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + Path.GetFullPath(Tool) + "\" -Pause")
                { UseShellExecute = true });
        }
    }
}

using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    public static class SwordBenchBuild
    {
        public static void Build()
        {
            var s0 = EditorSceneManager.OpenScene("Assets/Scenes/SwordFight.unity", OpenSceneMode.Single);
            var g = Object.FindFirstObjectByType<SwordFightGame>(FindObjectsInactive.Include);
            var prefab = g.pawnPrefab; var tuning = g.tuning;
            var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Bench").AddComponent<SwordBenchRoot>(); root.prefab = prefab; root.tuning = tuning;
            EditorSceneManager.SaveScene(s, "Assets/Scenes/SwordBench.unity");
            string path = "Builds/SwordBench/SwordBench.exe";
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { "Assets/Scenes/SwordBench.unity" }, locationPathName = path, target = BuildTarget.StandaloneWindows64, options = BuildOptions.None });
            Debug.Log("[SwordBench] build " + r.summary.result + " " + r.summary.totalSize / 1000000 + " MB " + r.summary.totalTime);
            EditorApplication.Exit(r.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}

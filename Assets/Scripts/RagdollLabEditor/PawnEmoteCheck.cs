using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// The emote stage from the menu, and the batch check of the pawn emotes (Tools/Run-PawnEmotes.ps1): every emote's
    /// model, clip, bones and sounds load; then the stage plays each one on a white and a black pawn in Play Mode and
    /// saves pictures to Logs/PawnEmoteCheck.
    /// </summary>
    [InitializeOnLoad]
    public static class PawnEmoteCheck
    {
        const string ActiveKey = "PawnEmoteCheck.active", CodeKey = "PawnEmoteCheck.code";
        static double began;

        static PawnEmoteCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        [MenuItem("ChessFight/Development/Emote Stage")]
        public static void OpenStage()
        {
            if (EditorApplication.isPlaying) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            MakeStage(null);
            EditorApplication.isPlaying = true;
        }

        static void MakeStage(string captureTo)
        {
            var stage = new GameObject("Emote stage").AddComponent<PawnEmoteStage>();
            stage.pawnPrefab = Load<GameObject>("Assets/Prefabs/RagdollPawn.prefab").GetComponent<RagdollPawn>();
            stage.tuning = Load<RagdollTuning>("Assets/Settings/RagdollTuning.asset");
            stage.white = Load<Material>("Assets/Materials/Pawn_P1.mat");
            stage.black = Load<Material>("Assets/Materials/Pawn_P2.mat");
            stage.captureTo = captureTo;
        }

        static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new Exception("Missing " + path);
            return asset;
        }

        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/PawnEmoteCheck"));

        public static void RunBatch()
        {
            if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
            Directory.CreateDirectory(Folder);
            var report = new StringBuilder();
            int bad = 0;
            try
            {
                foreach (var id in PawnEmoteCatalog.All)
                {
                    var info = PawnEmoteCatalog.Of(id);
                    string path = $"Assets/Resources/Emotes/Pawn/{info.model}.fbx";
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                    var model = Load<GameObject>(path);
                    var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                        .FirstOrDefault(c => !c.name.StartsWith("__preview"));
                    var names = model.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToList();
                    var missing = new[] { "mixamorig:Head", "mixamorig:LeftHand", "mixamorig:RightHand", "EyeL", "EyeR" }
                        .Where(n => !names.Contains(n)).ToList();
                    float need = PawnEmoteCatalog.ClipLead + (info.length - info.holdFor) * (info.loop ? 2f : 1f);
                    bool ok = clip != null && clip.legacy && missing.Count == 0 && clip.length >= need - 0.05f;
                    if (!ok) bad++;
                    report.AppendLine($"{(ok ? "PASS" : "FAIL")} {info.model}: clip {(clip == null ? "none" : $"{clip.length:F2}s legacy={clip.legacy}")}, " +
                                      $"needs {need:F2}s, missing bones [{string.Join(", ", missing)}], " +
                                      $"renderers {string.Join(" ", model.GetComponentsInChildren<Renderer>(true).Select(r => r.name))}");
                }
                var sounds = Directory.GetFiles(Path.Combine(Application.dataPath, "Resources/Emotes/Sfx"), "*.wav");
                report.AppendLine($"sounds {sounds.Length}");
                if (Resources.Load<Shader>("Emotes/CFEmoteFx") == null) { bad++; report.AppendLine("FAIL the effect shader does not load"); }
            }
            catch (Exception e)
            {
                bad++;
                report.AppendLine("FAIL " + e);
            }
            File.WriteAllText(Path.Combine(Folder, "assets.txt"), report.ToString(), Encoding.UTF8);
            Debug.Log("[PawnEmoteCheck]\n" + report);

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            MakeStage(Folder);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(CodeKey, bad);
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                began = EditorApplication.timeSinceStartup;
                EditorApplication.update += Watch;
            }
            if (change == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.SetBool(ActiveKey, false);
                if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(CodeKey, 1) == 0 ? 0 : 1);
            }
        }

        static void Watch()
        {
            bool late = EditorApplication.timeSinceStartup - began > 600;
            if (!PawnEmoteStage.CaptureDone && !late) return;
            EditorApplication.update -= Watch;
            if (late) File.WriteAllText(Path.Combine(Folder, "timeout.txt"), "the capture did not finish in 10 minutes");
            SessionState.SetInt(CodeKey, SessionState.GetInt(CodeKey, 0) + PawnEmoteStage.CaptureErrors + (late ? 1 : 0));
            EditorApplication.isPlaying = false;
        }
    }
}

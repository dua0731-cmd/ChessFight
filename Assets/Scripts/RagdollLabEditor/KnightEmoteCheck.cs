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
    /// The knight emote stage from the menu, and the batch check of the knight emotes (Tools/Run-KnightEmotes.ps1): every
    /// emote's model, clip, bones and manifest load; then the stage plays each one on a white and a black knight in Play
    /// Mode and saves pictures to Logs/KnightEmoteCheck.
    /// </summary>
    [InitializeOnLoad]
    public static class KnightEmoteCheck
    {
        const string ActiveKey = "KnightEmoteCheck.active", CodeKey = "KnightEmoteCheck.code";
        static double began;

        static KnightEmoteCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        [MenuItem("ChessFight/Development/Emote Stage (Knight)")]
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
            var stage = new GameObject("Knight emote stage").AddComponent<KnightEmoteStage>();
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

        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/KnightEmoteCheck"));

        public static void RunBatch()
        {
            if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
            Directory.CreateDirectory(Folder);
            var report = new StringBuilder();
            int bad = 0;
            try
            {
                foreach (var id in KnightEmoteCatalog.All)
                {
                    var info = KnightEmoteCatalog.Of(id);
                    string path = $"Assets/Resources/Emotes/Knight/{info.model}.fbx";
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                    var model = Load<GameObject>(path);
                    var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                        .FirstOrDefault(c => !c.name.StartsWith("__preview"));
                    var names = model.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToList();
                    var missing = new[] { "mixamorig:Head", "EyeL", "EyeR", "CheekL", "CheekR", "BrowL", "BrowR", "Knight" }
                        .Where(n => !names.Contains(n)).ToList();
                    var text = AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Resources/Emotes/Knight/{info.model}.txt");
                    var data = text != null ? RookEmoteData.Parse(text.text) : null;
                    // every renderer the manifest names must exist in the model
                    var unknown = data == null ? new string[0] : data.Visible.Keys.Concat(data.Materials.Select(m => m.renderer))
                        .Concat(data.Skin).Distinct().Where(n => !names.Contains(n) && data.Polys.All(p => p.name != n)).ToArray();
                    float need = KnightEmoteCatalog.ClipLead + (info.loop ? info.open + info.length * 2f : info.length);
                    bool ok = clip != null && clip.legacy && data != null && missing.Count == 0 && unknown.Length == 0 && clip.length >= need - 0.05f
                              && Mathf.Abs(clip.length - (data.Frames - 1) / 30f) < 0.05f;      // the manifest counts the same frames
                    if (!ok) bad++;
                    var skin = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    report.AppendLine($"{(ok ? "PASS" : "FAIL")} {info.model}: clip {(clip == null ? "none" : $"{clip.length:F2}s legacy={clip.legacy}")}, needs {need:F2}s, " +
                                      $"renderers {model.GetComponentsInChildren<Renderer>(true).Length} (skinned {skin.Length}, blend shapes {skin.Sum(s => s.sharedMesh.blendShapeCount)}), " +
                                      $"fx {data?.Effects.Count}, missing [{string.Join(", ", missing)}], unknown [{string.Join(", ", unknown.Take(8))}]");
                }
                var sounds = Directory.GetFiles(Path.Combine(Application.dataPath, "Resources/Emotes/Sfx"), "knight_*.wav");
                report.AppendLine($"knight sounds {sounds.Length}");
                if (Resources.Load<Shader>("Emotes/CFEmoteFx") == null) { bad++; report.AppendLine("FAIL the effect shader does not load"); }
            }
            catch (Exception e)
            {
                bad++;
                report.AppendLine("FAIL " + e);
            }
            File.WriteAllText(Path.Combine(Folder, "assets.txt"), report.ToString(), Encoding.UTF8);
            Debug.Log("[KnightEmoteCheck]\n" + report);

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
            bool late = EditorApplication.timeSinceStartup - began > 900;
            if (!KnightEmoteStage.CaptureDone && !late) return;
            EditorApplication.update -= Watch;
            if (late) File.WriteAllText(Path.Combine(Folder, "timeout.txt"), "the capture did not finish in 15 minutes");
            SessionState.SetInt(CodeKey, SessionState.GetInt(CodeKey, 0) + KnightEmoteStage.CaptureErrors + (late ? 1 : 0));
            EditorApplication.isPlaying = false;
        }
    }
}

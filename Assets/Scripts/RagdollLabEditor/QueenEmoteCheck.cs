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
    /// The queen emote stage from the menu, and the batch check of the queen emotes (Tools/Run-QueenEmotes.ps1): every
    /// emote's model, clip, bones and manifest load; then the stage plays each one on a white and a black queen in Play
    /// Mode and saves pictures to Logs/QueenEmoteCheck.
    /// </summary>
    [InitializeOnLoad]
    public static class QueenEmoteCheck
    {
        const string ActiveKey = "QueenEmoteCheck.active", CodeKey = "QueenEmoteCheck.code";
        static double began;

        static QueenEmoteCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        [MenuItem("ChessFight/Development/Emote Stage (Queen)")]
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
            var stage = new GameObject("Queen emote stage").AddComponent<QueenEmoteStage>();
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

        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/QueenEmoteCheck"));

        public static void RunBatch()
        {
            if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
            Directory.CreateDirectory(Folder);
            var report = new StringBuilder();
            int bad = 0;
            try
            {
                foreach (var id in QueenEmoteCatalog.All)
                {
                    var info = QueenEmoteCatalog.Of(id);
                    string path = $"Assets/Resources/Emotes/Queen/{info.model}.fbx";
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                    var model = Load<GameObject>(path);
                    var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                        .FirstOrDefault(c => !c.name.StartsWith("__preview"));
                    var all = model.GetComponentsInChildren<Transform>(true);
                    var names = all.Select(t => t.name).ToList();
                    var missing = new[] { "mixamorig:Head", "EyeL", "EyeR", "StarL", "StarR", "LashL", "LashR", "Queen" }
                        .Where(n => !names.Contains(n)).ToList();
                    var text = AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Resources/Emotes/Queen/{info.model}.txt");
                    var data = text != null ? QueenEmoteData.Parse(text.text) : null;
                    // every renderer the manifest names must exist in the model, with the material slot it names
                    var unknown = data == null ? new string[0] : data.Visible.Keys.Concat(data.Materials.Select(m => m.renderer))
                        .Distinct().Where(n => !names.Contains(n) && data.Polys.All(p => p.name != n)).ToArray();
                    var renderers = model.GetComponentsInChildren<Renderer>(true);
                    var slots = data == null ? new string[0] : data.Materials
                        .Where(m => renderers.Any(r => r.name == m.renderer && m.slot >= r.sharedMaterials.Length))
                        .Select(m => $"{m.renderer}[{m.slot}]").ToArray();
                    float need = QueenEmoteCatalog.ClipLead + (info.loop ? info.open + info.length * 2f : info.length);
                    bool ok = clip != null && clip.legacy && data != null && missing.Count == 0 && unknown.Length == 0 && slots.Length == 0
                              && clip.length >= need - 0.05f
                              && Mathf.Abs(clip.length - (data.Frames - 1) / 30f) < 0.05f;      // the manifest counts the same frames
                    if (!ok) bad++;
                    report.AppendLine($"{(ok ? "PASS" : "FAIL")} {info.model}: clip {(clip == null ? "none" : $"{clip.length:F2}s legacy={clip.legacy}")}, " +
                                      $"manifest {data?.Frames} frames, needs {need:F2}s, renderers {renderers.Length}, fx {data?.Effects.Count}, paths {data?.Paths.Count}, " +
                                      $"moving polys {data?.Polys.Count}, missing [{string.Join(", ", missing)}], unknown [{string.Join(", ", unknown.Take(8))}], " +
                                      $"missing slots [{string.Join(", ", slots.Take(8))}]");
                }
                var sounds = Directory.GetFiles(Path.Combine(Application.dataPath, "Resources/Emotes/Sfx"), "queen_*.wav");
                report.AppendLine($"queen sound files {sounds.Length}");
                if (Resources.Load<Shader>("Emotes/CFEmoteFx") == null) { bad++; report.AppendLine("FAIL the effect shader does not load"); }
            }
            catch (Exception e)
            {
                bad++;
                report.AppendLine("FAIL " + e);
            }
            File.WriteAllText(Path.Combine(Folder, "assets.txt"), report.ToString(), Encoding.UTF8);
            Debug.Log("[QueenEmoteCheck]\n" + report);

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
            if (!QueenEmoteStage.CaptureDone && !late) return;
            EditorApplication.update -= Watch;
            if (late) File.WriteAllText(Path.Combine(Folder, "timeout.txt"), "the capture did not finish in 15 minutes");
            SessionState.SetInt(CodeKey, SessionState.GetInt(CodeKey, 0) + QueenEmoteStage.CaptureErrors + (late ? 1 : 0));
            EditorApplication.isPlaying = false;
        }
    }
}

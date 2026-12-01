using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    // R870, the matchmaking practice yard's scene (Docs/Player/PRACTICE_YARD_DESIGN_v0.2.md; user 11-27: "튜토리얼 맵을
    // 불러와서"): a copy of the tutorial's scene (Assets/Scenes/Tutorial.unity - its map, dressing, moat, sky and the
    // playtest pawn) with the tutorial's own parts taken out - the lessons (TutorialCourse), the opening's eagle
    // (TutorialIntro) - and its physics profile (the yard holds the match rate itself and gives it back before the next
    // scene sets its own: PracticeYardCourse), and the yard put in (PracticeYardCourse: the perches and the three eagles
    // made from TU_Eagle.fbx at Play). It goes into the build list after the tutorial (the lobby loads it by name).
    //   Development > Practice Yard > Open Practice Yard Scene      opens Assets/Scenes/PracticeYard.unity (makes it the first time)
    //   Development > Practice Yard > Rebuild Practice Yard Scene   makes it again from the tutorial's scene (hand edits are lost)
    // The tutorial's scene rebuilt (its dressing changed) is followed by rebuilding this one too.
    public static partial class RagdollLabBuilder
    {
        public const string PracticeYardScenePath = SceneDir + "/PracticeYard.unity";

        [MenuItem("ChessFight/Development/Practice Yard/Open Practice Yard Scene", false, 1)]
        public static void OpenPracticeYard()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(PracticeYardScenePath) == null) BuildPracticeYard();
            else EditorSceneManager.OpenScene(PracticeYardScenePath, OpenSceneMode.Single);
        }

        [MenuItem("ChessFight/Development/Practice Yard/Rebuild Practice Yard Scene", false, 2)]
        public static void RebuildPracticeYard()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(PracticeYardScenePath) != null &&
                !EditorUtility.DisplayDialog("매칭 연습장 씬", PracticeYardScenePath + "을(를) 튜토리얼 씬에서 다시 만듭니다. 씬에서 손으로 바꾼 것은 사라집니다.", "다시 만들기", "취소"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildPracticeYard();
        }

        // Batch: Unity -batchmode -executeMethod ChessFight.RagdollLab.Editor.RagdollLabBuilder.BuildPracticeYardBatch
        public static void BuildPracticeYardBatch() => RunBatch(BuildPracticeYard);

        // The automatic check's way in (PracticeYardValidation): no dialogs.
        internal static void BuildPracticeYardForCheck() => BuildPracticeYard();

        static void BuildPracticeYard()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TutorialScenePath) == null) BuildTutorial();
            EnsureFolders();
            // As the tutorial's builder: a rebuild writes over the file and keeps its .meta, so the build list's entry
            // (by GUID) stays good.
            if (System.IO.File.Exists(PracticeYardScenePath))
            {
                System.IO.File.Copy(TutorialScenePath, PracticeYardScenePath, true);
                AssetDatabase.ImportAsset(PracticeYardScenePath, ImportAssetOptions.ForceUpdate);
            }
            else AssetDatabase.CopyAsset(TutorialScenePath, PracticeYardScenePath);
            var scene = EditorSceneManager.OpenScene(PracticeYardScenePath, OpenSceneMode.Single);

            // The tutorial's own parts go: the lessons, the opening's eagle, and the physics profile.
            int removed = 0;
            foreach (var course in Object.FindObjectsByType<TutorialCourse>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            { Object.DestroyImmediate(course.gameObject); removed++; }
            foreach (var intro in Object.FindObjectsByType<TutorialIntro>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            { Object.DestroyImmediate(intro.gameObject); removed++; }
            foreach (var profile in Object.FindObjectsByType<PhysicsProfile>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var go = profile.gameObject;
                Object.DestroyImmediate(profile);
                if (go.GetComponents<Component>().Length <= 1 && go.transform.childCount == 0) Object.DestroyImmediate(go);
                removed++;
            }
            var start = GameObject.Find("Tutorial Start");
            if (start != null) start.name = "Practice Yard Start";

            var spawner = Object.FindFirstObjectByType<PlaytestSpawner>();
            if (spawner == null) throw new System.Exception(TutorialScenePath + "에 PlaytestSpawner가 없습니다.");
            var yard = new GameObject("Practice Yard").AddComponent<PracticeYardCourse>();
            var so = new SerializedObject(yard);
            so.FindProperty("spawner").objectReferenceValue = spawner;
            var eagle = AssetDatabase.LoadAssetAtPath<GameObject>(TutorialEagleModel);
            if (eagle == null) Debug.LogWarning("[PracticeYard] " + TutorialEagleModel + "이 없어 독수리가 없습니다.");
            so.FindProperty("eagleModel").objectReferenceValue = eagle;
            so.FindProperty("stone").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(TutorialMaterialDir + "/TU_MarbleCream.mat");
            so.FindProperty("trim").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(TutorialMaterialDir + "/TU_MarbleWalnut.mat");
            so.FindProperty("gold").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(TutorialMaterialDir + "/TU_Gold.mat");
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddPracticeYardToBuild();
            AssetDatabase.SaveAssets();
            Debug.Log("[PracticeYard] 매칭 연습장 씬을 만들었습니다: " + PracticeYardScenePath + " (튜토리얼 부품 " + removed + "개 뺌)");
        }

        // In the build list right after the tutorial (the lobby's "미니게임 둘러보기" shows only once it is there).
        static void AddPracticeYardToBuild()
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == PracticeYardScenePath)) return;
            int at = scenes.FindIndex(s => s.path == TutorialScenePath);
            var entry = new EditorBuildSettingsScene(PracticeYardScenePath, true);
            if (at >= 0) scenes.Insert(at + 1, entry); else scenes.Add(entry);
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("[PracticeYard] 빌드 목록에 넣었습니다: " + PracticeYardScenePath);
        }
    }
}

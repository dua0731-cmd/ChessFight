using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // Opens one obstacle course in the Editor's own window and plays it, the pawn standing at its entry, for a person to walk
    // through (R1153, 2026-12-24, dy: "룩 성벽길은 너가 띄워줄래?"): the course prefab test (CoursePrefabTest) with the course
    // picked by its prefab's name, because the number keys move whenever a slot gets another prefab.
    //   Unity -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.CourseOpen.Run -course RookRampart
    // Ten seconds in, the Game view's picture goes to Logs/CourseOpen/<course>.png and a line to Logs/CourseOpen/open.txt, so
    // that whoever started it sees whether the course really stands there. Nothing in the project is changed.
    [InitializeOnLoad]
    public static class CourseOpen
    {
        const string CourseKey = "ChessFight.CourseOpen.Course", WaitKey = "ChessFight.CourseOpen.Waiting";
        static double since;
        static int step;

        static string Folder => Path.Combine(Directory.GetCurrentDirectory(), "Logs", "CourseOpen");

        static CourseOpen()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(WaitKey, false)) Wait();   // scripts were compiled in between
        }

        [MenuItem("ChessFight/Pawn Rush/Play the Rook Rampart", false, 3)]
        static void Rampart() => Open("RookRampart");

        public static void Run()
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-course");
            Open(at >= 0 && at + 1 < args.Length ? args[at + 1] : "RookRampart");
        }

        static void Open(string course)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            SessionState.SetString(CourseKey, course);
            SessionState.SetBool(WaitKey, true);
            Wait();
        }

        static void Wait()
        {
            since = EditorApplication.timeSinceStartup;
            EditorApplication.update -= WhenIdle;
            EditorApplication.update += WhenIdle;
        }

        // Played once the Editor has had nothing to import or compile for three seconds.
        static void WhenIdle()
        {
            double now = EditorApplication.timeSinceStartup;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { since = now; return; }
            if (now - since < 3) return;
            EditorApplication.update -= WhenIdle;
            SessionState.EraseBool(WaitKey);
            CoursePrefabMenu.OpenTest();
            EditorSceneManager.playModeStartScene = null;
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            EditorApplication.update -= Stand;
            if (change != PlayModeStateChange.EnteredPlayMode || SessionState.GetString(CourseKey, "") == "") return;
            since = EditorApplication.timeSinceStartup;
            step = 0;
            EditorApplication.update += Stand;
        }

        static void Stand()
        {
            double now = EditorApplication.timeSinceStartup;
            string course = SessionState.GetString(CourseKey, ""), picture = Path.Combine(Folder, course + ".png");
            if (step == 0 && now - since > 1)
            {
                var test = UnityEngine.Object.FindFirstObjectByType<CoursePrefabTest>();
                int number = Number(course);
                if (test == null || number < 0)
                {
                    Say(test == null ? "the course test is not in this scene" : "no course is named " + course);
                    EditorApplication.update -= Stand;
                    return;
                }
                test.Select(number);
                var type = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
                if (type != null)
                {
                    var view = EditorWindow.GetWindow(type);
                    view.maximized = true;
                    view.Focus();
                }
                since = now;
                step = 1;
            }
            else if (step == 1 && now - since > 9)
            {
                Directory.CreateDirectory(Folder);
                if (File.Exists(picture)) File.Delete(picture);
                ScreenCapture.CaptureScreenshot(picture);
                since = now;
                step = 2;
            }
            else if (step == 2 && now - since > 3)
            {
                var test = UnityEngine.Object.FindFirstObjectByType<CoursePrefabTest>();
                var section = test != null ? test.Current : null;
                Say((section != null ? section.Id + " · " + section.DisplayName : "nothing built") + ", picture " + (File.Exists(picture) ? "saved" : "missing")
                    + ", " + (1f / Mathf.Max(Time.smoothDeltaTime, .0001f)).ToString("0") + " frames a second");
                EditorApplication.update -= Stand;
            }
        }

        // The course's place among CoursePrefabTest's number keys (its List): every obstacle slot's prefabs, then its drafts.
        static int Number(string course)
        {
            var set = AssetDatabase.LoadAssetAtPath<PawnRushSectionSet>(SectionPrefabMenu.SectionSet);
            int n = 0;
            for (int s = 0; set != null && s < set.SlotCount; s++)
            {
                if (set[s] == null || set[s].kind != PawnRushSection.SlotKind.Obstacle) continue;
                foreach (var list in new[] { set[s].prefabs, set[s].drafts })
                {
                    if (list == null) continue;
                    foreach (var prefab in list)
                    {
                        if (prefab == null) continue;
                        if (prefab.name.IndexOf(course, StringComparison.OrdinalIgnoreCase) >= 0) return n;
                        n++;
                    }
                }
            }
            return -1;
        }

        static void Say(string text)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, "open.txt"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + text + "\n");
            Debug.Log("[CourseOpen] " + text);
        }
    }
}

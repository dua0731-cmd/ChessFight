using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChessFight.Game;
using ChessFight.Network;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1135: the lobby kept in Play while it is being made - the same stage, menus and made-up player as the pictures, with no
    // Steam - for a tool that is connected to this Editor: it shows a state, waits, takes a picture, changes a number and looks
    // again, without starting Unity each time. Meant for a project copy (it opens an empty scene).
    public static partial class LobbyTabsCapture
    {
        const string LiveKey = "ChessFight.R1135.LobbyTabs.Live";
        const string LiveSpecKey = "ChessFight.R1135.LobbyTabs.LiveSpec";

        sealed class Step { public string Name, Into; public Action Show; public int Hold, Held; public int Frames; }
        static readonly Queue<Step> asked = new Queue<Step>();
        static int taken;

        public static LobbyStage LiveStage => stage;
        public static NetworkHudView LiveHud => hud;

        [InitializeOnLoadMethod]
        static void LiveHook()
        {
            EditorApplication.playModeStateChanged -= LiveMode;
            EditorApplication.playModeStateChanged += LiveMode;
        }

        static void LiveMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(LiveKey, false)) LiveStart();
            if (change == PlayModeStateChange.ExitingPlayMode) { EditorApplication.update -= LiveTick; asked.Clear(); }
        }

        /// <summary>Enters Play with the lobby up: "ko@1920x1080", as the capture's -Language entries.</summary>
        public static string LiveBegin(string spec)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "already in Play";
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.playModeStartScene = null;
            SessionState.SetBool(LiveKey, true);
            SessionState.SetString(LiveSpecKey, spec);
            EditorApplication.isPlaying = true;
            return "starting";
        }

        public static string LiveEnd()
        {
            SessionState.SetBool(LiveKey, false);
            PartyEnd();
            EditorApplication.isPlaying = false;
            return "stopping";
        }

        static void LiveStart()
        {
            errors.Clear();
            lines.Clear();
            asked.Clear();
            taken = 0;
            targets.Clear();
            scene = ui = settings = null;
            Application.runInBackground = true;
            Application.logMessageReceived -= OnLog;
            Application.logMessageReceived += OnLog;
            run = picked = Shots;
            languages.Clear();
            languages.Enqueue(SessionState.GetString(LiveSpecKey, "ko@1920x1080"));
            NextLanguage();
            MatchRecords.Preview(Example());
            stage = new GameObject("Lobby Stage").AddComponent<LobbyStage>();
            stage.Build();
            Targets();
            BuildHud();
            EditorApplication.update -= LiveTick;
            EditorApplication.update += LiveTick;
        }

        /// <summary>The window's shape and the language from now on; the menus are built anew.</summary>
        public static string LiveSpec(string spec)
        {
            languages.Clear();
            languages.Enqueue(spec);
            NextLanguage();
            MatchRecords.Preview(Example());
            LiveMenus();
            return Width + "x" + Height + " " + Loc.Lang;
        }

        /// <summary>The menus built anew (after their layout or looks were changed on disk).</summary>
        public static string LiveMenus()
        {
            if (hud != null) Object.Destroy(hud.gameObject);
            BuildHud();
            return "built";
        }

        /// <summary>Asks for the capture's states by the start of their names ("1_,13_mode"), one after another, a picture of each.</summary>
        public static string LiveShow(string names, string into, int hold)
        {
            int n = 0;
            foreach (var name in names.Split(','))
                foreach (var s in Shots.Where(s => s.name.StartsWith(name.Trim())))
                {
                    asked.Enqueue(new Step { Name = s.name, Show = s.show, Hold = hold, Into = into });
                    n++;
                }
            return n + " asked";
        }

        /// <summary>Does something, waits that many frames, takes a picture called so (no picture without a name). `frames` over
        /// one: that many pictures, a frame each (name_000 ...), to see a movement.</summary>
        public static void LiveDo(Action show, int hold, string into, string name, int frames = 1) =>
            asked.Enqueue(new Step { Name = name, Show = show, Hold = hold, Into = into, Frames = frames });

        /// <summary>What is left to do and what went wrong since last asked.</summary>
        public static string LiveState()
        {
            string wrong = string.Join("\n", errors.Distinct().Take(12));
            string said = string.Join("\n", lines.Skip(Math.Max(0, lines.Count - 30)));
            int n = errors.Count;
            errors.Clear();
            lines.Clear();
            return $"playing {EditorApplication.isPlaying} left {asked.Count} taken {taken} frame {Time.frameCount} fps {1f / Mathf.Max(.001f, Time.smoothDeltaTime):0} errors {n}\n{wrong}\n{said}";
        }

        static void LiveTick()
        {
            if (!EditorApplication.isPlaying || hud == null || asked.Count == 0) return;
            var step = asked.Peek();
            try
            {
                if (step.Held == 0) { DropOver(step.Name); step.Show?.Invoke(); }
                if (step.Held < step.Hold - 2) Lengthen();   // measured only once laid out
                if (++step.Held <= step.Hold) return;
                if (!string.IsNullOrEmpty(step.Name))
                {
                    Directory.CreateDirectory(step.Into);
                    int at = step.Held - step.Hold - 1;
                    if (at == 0) FindMisfits(step.Name);
                    if (SettingsShots.Contains(step.Name)) { folder = step.Into; Save(step.Name); }
                    else Compose(Path.Combine(step.Into, step.Frames > 1 ? $"{step.Name}_{at:000}.png" : step.Name + ".png"), OverShots.Contains(step.Name));
                    taken++;
                    if (at + 1 < step.Frames) return;
                }
            }
            catch (Exception e) { errors.Add(step.Name + ": " + e); }
            asked.Dequeue();
        }
    }
}

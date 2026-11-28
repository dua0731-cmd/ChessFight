using System;
using System.Collections.Generic;
using System.IO;
using ChessFight.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // R918: pictures of the practice yard's Esc menu (GameMenu.DrawYard) for the AI's own look (not a user check): the
    // party leader's with 파티와 나가기 on and off, and a party member's without it. The menu is IMGUI, which only a Game
    // view draws - batch mode has none (R910 could not picture it; an IMGUIContainer is refused in a runtime panel) - so
    // this runs a windowed Unity on the project copy (Tools/Run-YardMenuCapture.ps1): an empty scene in Play, the menu
    // as the yard installs it, a screenshot of the Game view for each, and the Editor quits by itself.
    // Pictures and yard_menu.txt in Logs/YardMenuCapture.
    [InitializeOnLoad]
    public static class YardMenuCapture
    {
        const string ActiveKey = "ChessFight.R918.YardMenu.Capture";
        const string CodeKey = "ChessFight.R918.YardMenu.Code";
        const string Folder = "Logs/YardMenuCapture";
        const int Hold = 40, FileWait = 20;
        const double Limit = 240;

        static readonly (string name, bool lead, bool on)[] Shots =
        {
            ("1_leader_party_on", true, true),
            ("2_leader_party_off", true, false),
            ("3_member", false, true),
        };

        static GameMenu menu;
        static bool lead;
        static int index, waited;
        static bool shot;
        static double began, asked;
        static readonly List<string> lines = new List<string>();
        static readonly List<string> errors = new List<string>();
        const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;

        static YardMenuCapture()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        public static void Run()
        {
            SessionState.SetBool(ActiveKey, true);
            asked = EditorApplication.timeSinceStartup;
            EditorApplication.update -= PlayWhenIdle;
            EditorApplication.update += PlayWhenIdle;
        }

        static void PlayWhenIdle()
        {
            if (EditorApplication.timeSinceStartup - asked > Limit) { EditorApplication.update -= PlayWhenIdle; EditorApplication.Exit(1); return; }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.timeSinceStartup - asked < 3) return;
            EditorApplication.update -= PlayWhenIdle;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (change == PlayModeStateChange.EnteredPlayMode) Begin();
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.SetBool(ActiveKey, false);
                EditorApplication.Exit(SessionState.GetInt(CodeKey, 1));
            }
        }

        static void Begin()
        {
            lines.Clear(); errors.Clear();
            index = waited = 0; shot = false;
            began = EditorApplication.timeSinceStartup;
            Directory.CreateDirectory(Folder);
            Application.logMessageReceived += OnLog;
            try
            {
                // A dark stone colour behind the menu, about the yard's evening.
                var camera = new GameObject("Capture camera").AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.20f, .16f, .12f);
                menu = GameMenu.UseYard(new GameObject("Yard menu (capture)"), _ => { }, () => { }, () => true, () => lead);
                typeof(GameMenu).GetMethod("SetOpen", Hidden).Invoke(menu, new object[] { true });
                lines.Add("R918 yard Esc menu capture: GameMenu.UseYard as PracticeYardBootstrap installs it, open, matching on.");
            }
            catch (Exception e) { errors.Add(e.ToString()); Finish(1); return; }
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        static void OnLog(string condition, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception) errors.Add(condition + "\n" + stack);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying || menu == null) return;
            if (EditorApplication.timeSinceStartup - began > Limit) { errors.Add("capture took too long"); Finish(1); return; }
            if (index >= Shots.Length) { Finish(errors.Count == 0 ? 0 : 1); return; }
            var s = Shots[index];
            if (waited == 0)
            {
                lead = s.lead;
                typeof(GameMenu).GetField("withParty", Hidden).SetValue(menu, s.on);
            }
            waited++;
            if (!shot && waited >= Hold)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(Folder, s.name + ".png"));
                lines.Add($"picture {Folder}/{s.name}.png: party leader {s.lead}, with the party {(s.on ? "on" : "off")}, Game view {Screen.width}x{Screen.height}");
                shot = true;
            }
            if (shot && waited >= Hold + FileWait) { index++; waited = 0; shot = false; }
        }

        static void Finish(int code)
        {
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            foreach (var e in errors) lines.Add("ERROR " + e);
            lines.Add(code == 0 ? "PASS: pictures taken, no errors logged" : "FAIL: see the errors above");
            try { File.WriteAllLines(Path.Combine(Folder, "yard_menu.txt"), lines); } catch (Exception) { }
            menu = null;
            SessionState.SetInt(CodeKey, code);
            EditorApplication.isPlaying = false;
        }
    }
}

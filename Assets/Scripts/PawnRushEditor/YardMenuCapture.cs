using System;
using System.Collections.Generic;
using System.IO;
using ChessFight.Game;
using ChessFight.Network;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // Pictures of the screens that stand over the 3D game, for the AI's own look (not a user check): the Esc menus of a match, the
    // practice yard (with its matching card, PracticeYardHud) and the tutorial, and the result screens of both modes with every state
    // of 다시 매칭. R918 made it for the yard's menu; R1157 widened it. The menu is IMGUI, which only a Game view draws - batch mode
    // has none - so this runs a windowed Unity on the project copy (Tools/Run-YardMenuCapture.ps1): Play, one screen after another
    // set up as the game does it, a screenshot of the Game view for each, and the Editor quits by itself.
    // Pictures and yard_menu.txt in Logs/YardMenuCapture. CHESSFIGHT_SHOTS (letters: m menus, r results; "m" alone skips the results).
    // CHESSFIGHT_ONLY: only the pictures whose names begin with one of these, with commas between.
    [InitializeOnLoad]
    public static class YardMenuCapture
    {
        const string ActiveKey = "ChessFight.R918.YardMenu.Capture";
        const string CodeKey = "ChessFight.R918.YardMenu.Code";
        const string Folder = "Logs/YardMenuCapture";
        const int FileWait = 20;
        const double Limit = 560;

        // One picture: how the screen is set up, how long it then runs, and (Late) what is done just before the picture's last second.
        sealed class Shot
        {
            public string Name;
            public Action Set, Late;
            public float Wait = .8f;
            public int Wide = 1920, Tall = 1080;
        }

        static readonly List<Shot> shots = new List<Shot>();
        static GameMenu menu;
        static PracticeYardHud yardHud;
        static GameObject host;
        static int index, filed;
        static bool set, late, shot;
        static double began, asked, setAt;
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
            lines.Clear(); errors.Clear(); shots.Clear();
            index = filed = 0; set = late = shot = false;
            began = EditorApplication.timeSinceStartup;
            Directory.CreateDirectory(Folder);
            Application.logMessageReceived += OnLog;
            try
            {
                PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "ChessFight capture");
                string which = Environment.GetEnvironmentVariable("CHESSFIGHT_SHOTS");
                if (string.IsNullOrEmpty(which)) which = "mr";
                if (which.Contains("m")) Menus();
                if (which.Contains("r")) Results();
                string only = Environment.GetEnvironmentVariable("CHESSFIGHT_ONLY");
                if (!string.IsNullOrEmpty(only)) shots.RemoveAll(s => !Array.Exists(only.Split(','), o => o != "" && s.Name.StartsWith(o, StringComparison.Ordinal)));
                lines.Add($"Screens over the game: {shots.Count} pictures at 1920 x 1080.");
            }
            catch (Exception e) { errors.Add(e.ToString()); Finish(1); return; }
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        // ---------- the Esc menus ----------

        static void Menus()
        {
            const string rush = "kingrush", sword = "swordfight";
            string cost = "지금 나가면 탈주로 기록되고 5분 동안 매칭할 수 없습니다.";
            Add("m1_match", () => { Match(("폰 러쉬", "5 대 5"), ""); Open(); });
            Add("m2_match_leave", () => { Match(("폰 러쉬", "5 대 5"), cost); Open(); Set("confirm", true); });
            Add("m3_match_leave_free", () => { Match(("소드 파이트", ""), ""); Open(); Set("confirm", true); });
            Add("m1_match_wide", () => { Match(("폰 러쉬", "5 대 5"), ""); Open(); });
            shots[shots.Count - 1].Wide = 2560;
            Add("m4_match_offline", () => { Fresh(); menu = GameMenu.Use(host, () => { }, false); Open(); });
            Add("y1_yard_rush", () => { Yard(1, 5, false, rush, ""); Open(); });
            Add("y2_yard_sword_party", () => { Yard(3, 4, false, sword, ""); Open(); });
            Add("y3_yard_blocked", () => { Yard(2, 5, false, rush, "파티원이 아직 경기 중입니다. 경기가 끝나고 돌아오면 다시 시작하세요."); Open(); });
            Add("y4_yard_member_idle", () => { Yard(-3, 5, false, rush, ""); Open(); });
            Add("y5_yard_matching_alone", () => { Yard(1, 5, true, rush, ""); Open(); });
            Add("y6_yard_matching_lead", () => { Yard(3, 5, true, rush, ""); Open(); });
            Add("y7_yard_matching_sword", () => { Yard(1, 4, true, sword, ""); Open(); });
            // R1230: a minute and a half without a match, for a player alone and for a party's leader.
            Add("y7b_yard_matching_far", () => { Yard(1, 5, true, rush, ""); menu.UseYardFar(() => true, () => { }); Open(); });
            Add("y7c_yard_matching_far_lead", () => { Yard(3, 5, true, rush, ""); menu.UseYardFar(() => true, () => { }); Open(); });
            Add("y8_yard_card_only", () => Yard(1, 5, true, rush, ""));
            Add("y9_yard_card_found", () => { Yard(1, 5, true, rush, ""); Card(rush, "상대를 찾았습니다", "5 대 5", "0:42", true, "곧 경기로 이동합니다"); }, 1.4f);
            Add("y9_yard_card_found_sword", () => { Yard(1, 4, true, sword, ""); Card(sword, "상대를 찾았습니다", "", "0:42", true, "곧 경기로 이동합니다"); }, 1.4f);
            Add("t1_tutorial_locked", () => { Tutorial(false); Open(); });
            Add("t2_tutorial_skip", () => { Tutorial(true); Open(); Set("confirm", true); });
            foreach (string lang in new[] { "en", "ru", "zh-Hans" })
            {
                string code = lang;
                Add("l_" + code + "_match_leave", () => { Loc.Use(code); Match((Loc.T("폰 러쉬"), Loc.F("{0} 대 {1}", 5, 5)), ""); Open(); Set("confirm", true); });
                Add("l_" + code + "_yard", () => { Loc.Use(code); Yard(3, 5, false, rush, ""); Open(); });
                Add("l_" + code + "_yard_found", () => { Loc.Use(code); Yard(1, 5, true, rush, ""); Card(rush, Loc.T("상대를 찾았습니다"), Loc.F("{0} 대 {1}", 5, 5), "0:42", true, Loc.T("곧 경기로 이동합니다")); }, 1.4f);
                Add("l_" + code + "_yard_matching", () => { Loc.Use(code); Yard(3, 5, true, rush, ""); Card(rush, Loc.T("상대를 찾는 중"), Loc.F("{0} 대 {1}", 5, 5), "0:42", false, ""); Open(); });
            }
            Add("l_end", () => { Loc.Use(Loc.Source); Fresh(); });
            // R1237: the same menus with a made-up controller in hand: where the choice begins, and one step from there.
            AddPad("p1_match", () => { Match(("폰 러쉬", "5 대 5"), ""); Open(); }, 0);
            AddPad("p2_match_down", () => { Match(("폰 러쉬", "5 대 5"), ""); Open(); }, GamePad.Down);
            AddPad("p3_leave", () => { Match(("폰 러쉬", "5 대 5"), cost); Open(); Set("confirm", true); }, GamePad.Right);
            AddPad("p4_yard", () => { Yard(3, 5, false, rush, ""); Open(); }, 0);
            AddPad("p5_yard_down", () => { Yard(3, 5, false, rush, ""); Open(); }, GamePad.Down);
            AddPad("p6_yard_matching", () => { Yard(3, 5, true, rush, ""); Open(); }, 0);
            // A on what is chosen: it does what a click does.
            AddPad("p7_press_back", () => { Match(("폰 러쉬", "5 대 5"), ""); Open(); }, GamePad.A);
            Add("p7_pressed", () => { if (GameMenu.IsOpen) errors.Add("p7: A on 게임으로 돌아가기 and the menu is still up"); });
            AddPad("p8_press_stay", () => { Match(("폰 러쉬", "5 대 5"), cost); Open(); Set("confirm", true); }, GamePad.A);
            Add("p8_pressed", () =>
            {
                if (!GameMenu.IsOpen || (bool)typeof(GameMenu).GetField("confirm", Hidden).GetValue(menu)) errors.Add("p8: A on the question's 취소 and it is still asked");
            });
            // B held on the yard's menu calls the matching off; let go before that it only goes back.
            AddPad("p9_hold_cancel", () => { yardCancels = 0; Yard(3, 5, true, rush, ""); Open(); }, 0);
            Add("p9_holding", () => Hold(GamePad.B), .5f);
            Add("p9_held", () => { if (yardCancels != 0) errors.Add("p9: called off before its time"); }, 1.2f);
            AddPad("p9_short", () => { if (yardCancels != 1 || GameMenu.IsOpen) errors.Add($"p9: B held, called off {yardCancels} times, the menu up: {GameMenu.IsOpen}"); yardCancels = 0; Yard(3, 5, true, rush, ""); Open(); }, GamePad.B);
            Add("p9_shut", () => { if (yardCancels != 0 || GameMenu.IsOpen) errors.Add($"p9: a short B, called off {yardCancels} times, the menu up: {GameMenu.IsOpen}"); });
            Add("p9_end", () => { XInputPad.Pretend = null; Fresh(); });
        }

        // The pad taps `button` once the choice stands.
        static void AddPad(string name, Action setup, int button, float wait = 2.2f) =>
            Add(name, () => { Hold(GamePad.X); tapUntil = Time.frameCount + 4; PadFocus.Afresh(); setup(); }, wait, button == 0 ? (Action)null : () => { Hold(button); tapUntil = Time.frameCount + 4; });

        static int tapUntil, yardCancels;
        static void Hold(int buttons) => XInputPad.Pretend = new XInputPad.Pad { connected = true, buttons = (ushort)buttons };

        // What is chosen there, and that the stick comes to everything that can be.
        static void PadAt(string name)
        {
            var missed = new List<string>();
            int all = PadFocus.Reach(missed);
            lines.Add($"pad {name}: {all} to choose, on {PadFocus.ChosenId ?? PadFocus.Chosen?.name ?? "nothing"}");
            if (PadFocus.ChosenId == null && PadFocus.Chosen == null) errors.Add($"pad {name}: nothing is chosen");
            foreach (var one in missed) errors.Add($"pad {name}: the stick never comes to {one}");
        }

        static void Add(string name, Action setup, float wait = .8f, Action before = null) => shots.Add(new Shot { Name = name, Set = setup, Wait = wait, Late = before });

        // A new, empty place for a menu, over about the colour of the yard's evening.
        static void Fresh()
        {
            if (host != null) UnityEngine.Object.DestroyImmediate(host);
            if (yardHud != null) UnityEngine.Object.DestroyImmediate(yardHud.gameObject);   // (its card goes with it at the frame's end)
            yardHud = null;
            menu = null;
            if (Camera.main == null)
            {
                var camera = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.42f, .34f, .26f);
            }
            host = new GameObject("Menu (capture)");
        }

        static void Match((string, string) head, string cost)
        {
            Fresh();
            GameMenu.OnlineHead = () => head;
            GameMenu.OnlineCost = () => cost;
            menu = GameMenu.Use(host, () => { }, true);
        }

        // `party`: how many, below nought for a member's.
        static void Yard(int party, int size, bool matching, string mode, string blocked)
        {
            Fresh();
            bool lead = party > 0;
            yardHud = PracticeYardHud.Ensure(null);
            if (matching) Card(mode, "상대를 찾는 중", MatchFormat.Fixed(mode) > 0 ? "" : "5 대 5", "0:42", false, "상대를 찾으면 자동으로 경기로 이동합니다. 매칭 취소는 Esc 메뉴에서");
            menu = GameMenu.UseYard(host, _ => { }, () => yardCancels++, () => matching, () => party > 1);
            menu.YardParty = () => Mathf.Abs(party);
            menu.UseYardStart(new GameMenu.YardStart
            {
                Shown = () => lead, Mode = () => mode, Size = () => size, Sizes = () => MatchFormat.Fixed(mode) > 0 ? null : MatchFormat.Picks(mode, false),
                Least = () => party, Blocked = () => blocked, PickMode = _ => { }, PickSize = _ => { }, Start = () => { }
            });
        }

        static void Card(string mode, string title, string size, string clock, bool found, string hint) =>
            yardHud.ShowMatch(true, mode, title, size, clock, found, hint);

        static void Tutorial(bool canLeave)
        {
            Fresh();
            menu = GameMenu.UseTutorial(host, () => { }, () => canLeave, () => false, () => "3단계 질주", () => "첫 튜토리얼은 3단계까지 마치면 건너뛸 수 있습니다");
        }

        static void Open() => typeof(GameMenu).GetMethod("SetOpen", Hidden).Invoke(menu, new object[] { true });
        static void Set(string field, object value) => typeof(GameMenu).GetField(field, Hidden).SetValue(menu, value);

        // ---------- the result screens ----------

        static void Results()
        {
            var ready = new RematchView(RematchState.Ready);
            Add("r1_win_word", () => Result(Rush(0, 5, false), 0, ready), 2.6f);
            Add("r2_win", () => Result(Rush(0, 5, false), 0, ready), 8f);
            Add("r3_lose_stopped", () => Result(Rush(0, 5, false), 1, new RematchView(RematchState.Stopped, Loc.F("매칭 정지, {0} 남음", "6:58"))), 8.5f);
            Add("r4_win_member_12", () => Result(Rush(1, 6, true), 1, new RematchView(RematchState.Waiting)), 9f);
            Add("r5_sword_win", () => Result(Sword(0), 0, ready), 8f);
            Add("r6_sword_lose_room", () => Result(Sword(1), 0, default, true), 8.5f);
            Add("r7_hidden", () => Result(Rush(0, 5, false), 0, ready), 8f,
                () => typeof(PawnRushResultDirector).GetMethod("SetBoard", Hidden).Invoke(UnityEngine.Object.FindFirstObjectByType<PawnRushResultDirector>(), new object[] { false }));
            Add("r8_draw", () => Result(Rush(-1, 5, false), 0, ready), 8.5f);
            Add("r8_wide", () => Result(Rush(0, 5, false), 0, ready), 8f);
            shots[shots.Count - 1].Wide = 2560;
            Add("r8_wide_wipe", () => Result(Rush(0, 5, false), 0, ready), .95f);
            shots[shots.Count - 1].Wide = 2560;
            Add("r8_tall", () => Result(Sword(1), 0, ready), 8.5f);
            shots[shots.Count - 1].Wide = 1440;
            Add("r9_going", () => Result(Rush(0, 3, false), 0, new RematchView(RematchState.Going)), 8f);
            // R1262 왕관 길 along the foot: on the way, the crown put on, the next pawn after it, and a match sat through
            Add("rc1_walk", () => Result(Rush(0, 5, false), 0, ready, walk: Walked(3, 3, 1)), 5.65f);
            Add("rc2_crown", () => Result(Rush(0, 6, true), 0, ready, walk: Walked(6, 3, 1)), 6.1f);
            Add("rc3_next", () => Result(Rush(0, 6, true), 0, ready, walk: Walked(6, 3, 1)), 9f);
            Add("rc4_idle", () => Result(Rush(0, 5, false), 1, new RematchView(RematchState.Stopped, Loc.F("매칭 정지, {0} 남음", "6:58")), walk: new CrownWalk { From = 5, To = 5, Finish = 3, Idle = true }), 8.5f);
            AddPad("pr1_win", () => Result(Rush(0, 5, false), 0, ready), 0, 8f);
            AddPad("pr2_sword", () => Result(Sword(0), 0, ready), GamePad.Left, 8f);
            Add("pr9_end", () => XInputPad.Pretend = null);
            foreach (string lang in new[] { "en", "ru", "zh-Hans" })
            {
                string code = lang;
                Add("rl_" + code + "_win", () => { Loc.Use(code); Result(Rush(0, 5, false), 0, new RematchView(RematchState.Waiting)); }, 8f);
                Add("rl_" + code + "_lose", () => { Loc.Use(code); Result(Sword(1), 0, new RematchView(RematchState.Stopped, Loc.F("매칭 정지, {0} 남음", "6:58"))); }, 8.5f);
            }
        }

        // What a match did on 왕관 길 from that square on.
        static CrownWalk Walked(int from, int finish, int win)
        {
            var walk = new CrownWalk { From = from, Finish = finish, Win = win };
            int at = from - CrownRules.FirstSquare + walk.Steps;
            walk.Crowns = at / CrownRules.Steps;
            walk.To = CrownRules.FirstSquare + at % CrownRules.Steps;
            return walk;
        }

        // The scene as a match opens it (its way out does nothing here).
        static void Result(MatchResult result, int team, RematchView view, bool room = false, CrownWalk? walk = null)
        {
            if (host != null) UnityEngine.Object.DestroyImmediate(host);
            PawnRushResultFlow.ToRoom = room;
            PawnRushResultFlow.Leave = () => { };
            PawnRushResultFlow.Rematch = () => view;
            // me: the first of white, the second of black, so 폰돌이 or 갬빗
            int me = team * result.Players.Count / 2 + team;
            for (int i = 0; i < result.Players.Count; i++) result.Players[i].Self = i == me;
            // as if its record had just been written
            const System.Reflection.BindingFlags Kept = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
            typeof(CourtCloset).GetField("lastWalk", Kept).SetValue(null, walk ?? Walked(3, result.Sword ? 1 : 3, result.WinningTeam == team ? 1 : 0));
            typeof(CourtCloset).GetField("lastWalkAt", Kept).SetValue(null, Time.realtimeSinceStartup);
            PawnRushResultFlow.Show(result, team);
        }

        static readonly string[] Names = { "폰돌이", "퀸사이드", "룩앤롤", "앙파상", "블리츠", "오프닝", "캐슬링", "갬빗", "프로모션", "스테일메이트", "포크", "Grandmaster_77" };
        static readonly PieceKind[] Pieces = { PieceKind.Pawn, PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight, PieceKind.King };

        static readonly PieceKind[] Swordsmen = { PieceKind.King, PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight };

        static ResultPlayer Player(int team, int slot) => new ResultPlayer
        {
            Name = Names[team * 6 + slot], Team = team, Piece = Pieces[(slot + team * 2) % 6], MetersLeft = 8 + slot * 6
        };

        static MatchResult Rush(int winner, int size, bool everyone)
        {
            var result = new MatchResult { WinningTeam = winner, Needed = MatchResult.MajorityOf(size), MatchSeconds = 252 };
            for (int team = 0; team < 2; team++)
                for (int slot = 0; slot < size; slot++)
                {
                    var p = Player(team, slot);
                    int home = everyone ? size : team == winner ? result.Needed : 1;
                    if (slot < home) p.FinishSeconds = 212 + slot * 11 + team * 5;
                    result.Players.Add(p);
                }
            return result;
        }

        static MatchResult Sword(int winner)
        {
            var result = new MatchResult { Mode = "소드 파이트", Sword = true, WinningTeam = winner, Needed = 4, MatchSeconds = 300 };
            int[][] falls = { new[] { 5, 3, 3, 0 }, new[] { 4, 2, 1, 1 } };
            for (int team = 0; team < 2; team++)
                for (int slot = 0; slot < 4; slot++)
                {
                    var p = Player(team, slot);
                    p.Knockouts = falls[team == winner ? 0 : 1][slot];
                    p.Falls = falls[team == winner ? 1 : 0][(slot + 1) % 4];
                    // some with a skin, some with the piece's own sword
                    int sword = System.Array.IndexOf(Swordsmen, p.Piece);
                    if (sword >= 0 && slot != 1) p.Skin = CourtInventory.Swords + 5 * ((slot + team) % 3) + sword;
                    result.Score[team] += p.Knockouts;
                    result.Players.Add(p);
                }
            return result;
        }

        static void OnLog(string condition, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception) errors.Add(condition + "\n" + stack);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            double now = EditorApplication.timeSinceStartup;
            if (now - began > Limit) { errors.Add("capture took too long"); Finish(1); return; }
            if (index >= shots.Count) { Finish(errors.Count == 0 ? 0 : 1); return; }
            var s = shots[index];
            if (tapUntil > 0 && Time.frameCount >= tapUntil) { tapUntil = 0; Hold(0); }
            try
            {
                if (!set) { PlayModeWindow.SetCustomRenderingResolution((uint)s.Wide, (uint)s.Tall, "ChessFight capture"); s.Set(); set = true; setAt = Time.realtimeSinceStartupAsDouble; return; }
                double past = Time.realtimeSinceStartupAsDouble - setAt;
                if (!late && past >= s.Wait - 1f) { late = true; s.Late?.Invoke(); }
                if (!shot && past >= s.Wait)
                {
                    if (XInputPad.Pretend != null && !s.Name.Contains("_press")) PadAt(s.Name);
                    ScreenCapture.CaptureScreenshot(Path.Combine(Folder, s.Name + ".png"));
                    lines.Add($"picture {Folder}/{s.Name}.png, {Screen.width}x{Screen.height}");
                    shot = true;
                    filed = Time.frameCount;
                }
            }
            catch (Exception e) { errors.Add(s.Name + ": " + e); shot = true; filed = Time.frameCount; }
            if (shot && Time.frameCount - filed >= FileWait) { index++; set = late = shot = false; }
        }

        static void Finish(int code)
        {
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            foreach (var e in errors) lines.Add("ERROR " + e);
            lines.Add(code == 0 ? "PASS: pictures taken, no errors logged" : "FAIL: see the errors above");
            try { File.WriteAllLines(Path.Combine(Folder, "yard_menu.txt"), lines); } catch (Exception) { }
            menu = null;
            XInputPad.Pretend = null;
            GameMenu.OnlineHead = null;
            GameMenu.OnlineCost = null;
            SessionState.SetInt(CodeKey, code);
            EditorApplication.isPlaying = false;
        }
    }
}

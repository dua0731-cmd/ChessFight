using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using ChessFight.Game;
using ChessFight.Network;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1147: pictures of the entrance screens in the lobby's look - a room a player made (its three settings pages, as its
    // manager and as a guest), Pawn Rush's course reveal and Sword Fight's piece pick - with a made-up roster, no Steam and
    // no scene loaded. LoadingScreenView is built as MatchLoader builds it, drawing into a texture; the presses are the
    // buttons' own, and what each must ask for is checked. Not a play test and not online.
    //
    // Batch (Tools/Run-EntranceScreensCapture.ps1; no -quit, with a graphics device):
    //   -executeMethod ChessFight.PawnRush.Editor.EntranceScreensCapture.RunPlayBatch
    //   [-captureLanguage ko,en@1280x536] [-captureOnly room,pick]   (groups: room, reveal, sword, found, pick)
    // Pictures: Logs/EntranceScreens/<language>/<name>.png, and Logs/EntranceScreens/entrance.txt.
    [InitializeOnLoad]
    public static class EntranceScreensCapture
    {
        const string ActiveKey = "ChessFight.R1147.Entrance.Capture", ExitKey = "ChessFight.R1147.Entrance.Exit", CodeKey = "ChessFight.R1147.Entrance.Code";
        const string Folder = "Logs/EntranceScreens";
        const float RuntimeLimit = 300f;
        const int Settle = 50;
        const double Turning = .35;
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

        internal static LoadingScreenView view;
        internal static LoadingState state;
        static GameModeInfo mode;
        internal static RenderTexture target;
        static readonly List<string> errors = new List<string>(), lines = new List<string>(), asked = new List<string>();
        static readonly Queue<string> languages = new Queue<string>();
        static (string name, int frames, Action show)[] run;
        static string folder;
        static string[] only;
        static int index, held;
        static bool shown;
        static double beganAt, playRequestedAt, editorIdleAt, shownAt;

        // Each picture: what is done before it and how many frames it is held. "room" and "reveal" are Pawn Rush's screen,
        // "sword" Sword Fight's.
        static readonly (string name, int frames, Action show)[] Shots = new (string name, int frames, Action show)[]
        {
            ("room_0_match", Settle, () => { Open(GameModes.KingRush, 5); Room(true); }),
            ("room_1_rules", 40, () => Press("규칙")),
            ("room_2_course", 40, () => { state.Course = PawnRushCoursePicks.With(PawnRushCoursePicks.With(0, 1, 2), 5, 5); Press("코스"); }),
            ("room_3_bots", 40, () => { state.Course = 0; Press("봇 성격"); }),
            ("room_4_guest", 40, () => { Room(false); Press("규칙"); }),
            ("room_5_course_guest", 40, () => { state.Course = PawnRushCoursePicks.With(PawnRushCoursePicks.With(0, 1, 1), 3, 4); Press("코스"); }),
            ("room_6_presses", 40, Presses),
            ("room_7_six", 40, () => { Open(GameModes.KingRush, 6); Fill(6, 6, true); Room(true, false); }),
            // R1185: with its chat, which is a panel of its own over the room's
            ("room_8_chat", Settle, () => { Open(GameModes.KingRush, 5); Fill(4, 5, false); Room(true); Talk(); }),
            ("reveal_05.30", Settle, () => { Open(GameModes.KingRush, 5); Fill(5, 5, false); At(5.3f); }),
            ("reveal_05.60", 4, () => At(5.6f)),
            ("reveal_05.95", 4, () => At(5.95f)),
            ("reveal_06.60", 4, () => At(6.6f)),
            ("reveal_07.90", 4, () => At(7.9f)),
            ("reveal_09.12", 4, () => At(9.12f)),
            ("reveal_10.40", 4, () => At(10.4f)),
            ("reveal_12.60", 4, () => At(12.6f)),
            ("reveal_14.50", 4, () => At(14.5f)),
            ("reveal_17.50", 4, () => At(17.5f)),
            ("sword_1_room", Settle, () => { Open(GameModes.SwordFight, 4); Fill(4, 3, false); Room(true, false); }),
            ("sword_1b_bots", 40, () => Press("봇 성격")),
            ("sword_2_found", 8, () => { state.Room = false; state.Matching = false; state.SwordPick = true; At(3.5f); }),
            ("sword_3_pick", 40, () => At(6.5f)),
            ("sword_4_marked", 60, () => { state.Picks[1] = PieceKind.Rook; At(12f); Ask("MarkPiece", PieceKind.Knight); }),
            ("sword_5_middle", 60, () => { At(13f); Ask("MarkPiece", PieceKind.Queen); }),
            ("sword_6_sent", 10, () => { At(16f); asked.Clear(); Press(Loc.F("{0} 확정", Loc.T(ChessPieces.Name(PieceKind.Queen)))); Asked("확정", "pick Queen"); }),
            ("sword_7_mine", 10, () => { state.Picks[state.Me] = PieceKind.Queen; At(17f); }),
            ("sword_8_team", 10, () => { for (int i = 0; i < state.Picks.Count; i++) if (state.Picks[i] == PieceKind.Pawn) state.Picks[i] = SwordMatchRules.Pickable[i % 4 == 2 ? 3 : 0]; state.SwordAllPicked = true; At(18f); }),
            // (its way in runs from the moment this PC opened it)
            ("sword_8b_team", 10, () => At(18.15f)),
            ("sword_9_team", 10, () => At(19.5f)),
            // The rest of the way from a match found to its first moment (R1148): Pawn Rush's versus scene, Sword Fight's two
            // sides, their turn into the pick and their clash, and the screen of a player who comes back into a match.
            ("found_1_versus_00.45", Settle, () => { Open(GameModes.KingRush, 5); Fill(5, 5, false); At(.45f); }),
            ("found_1_versus_01.20", 6, () => At(1.2f)),
            ("found_1_versus_02.60", 6, () => At(2.6f)),
            ("found_1_versus_03.40", 6, () => At(3.4f)),
            ("found_1_versus_04.80", 6, () => At(4.8f)),
            ("found_2_versus_three", Settle, () => { Open(GameModes.KingRush, 3); Fill(3, 3, false); At(4.8f); }),
            ("found_2_versus_six", Settle, () => { Open(GameModes.KingRush, 6); Fill(6, 6, true); At(4.8f); }),
            ("found_3_reveal_wait", 6, () => At(40f)),
            ("found_4_sword_00.40", Settle, () => { Open(GameModes.SwordFight, 4); Fill(4, 4, false); state.SwordPick = true; At(.4f); }),
            ("found_4_sword_01.20", 6, () => At(1.2f)),
            ("found_4_sword_03.00", 6, () => At(3f)),
            ("found_4_sword_04.60", 6, () => At(4.6f)),
            ("found_4_sword_04.72", 6, () => At(4.72f)),
            ("found_4_sword_04.90", 6, () => At(4.9f)),
            ("found_4_sword_04.99", 6, () => At(4.99f)),
            ("found_4_sword_05.10", 6, () => At(5.1f)),
            // (a black player, the sides uneven)
            ("found_4b_sword_black", Settle, () => { Open(GameModes.SwordFight, 4); Fill(3, 4, false); state.SwordPick = true; state.Me = 4; At(3f); }),
            ("found_5_clash_00", 60, () => { Open(GameModes.SwordFight, 4); Fill(4, 4, false); state.SwordPick = true; for (int i = 0; i < state.Picks.Count; i++) state.Picks[i] = SwordMatchRules.Pickable[(i + 1) % 4]; state.SwordAllPicked = true; At(18f); }),
            ("found_5_clash_00.40", 6, () => At(21.4f)),
            ("found_5_clash_00.80", 6, () => At(21.8f)),
            ("found_5_clash_00.95", 6, () => At(21.95f)),
            ("found_5_clash_01.25", 6, () => At(22.25f)),
            ("found_5_clash_02.40", 6, () => At(23.4f)),
            ("found_5_clash_wait", 6, () => At(40f)),
            ("found_6_back_pawn", Settle, () => { Open(GameModes.KingRush, 5); Fill(5, 5, false); Back(); }),
            ("found_6_back_sword", Settle, () => { Open(GameModes.SwordFight, 4); Fill(4, 4, false); Back(); }),
            ("found_6_back_six", Settle, () => { Open(GameModes.KingRush, 6); Fill(6, 6, true); state.Me = 8; Back(); }),
        }.Concat(Picking()).ToArray();

        // R1185: the pick in motion - each piece's entrance at a few of its frames (30 a second), the choice settled, our team's panels as
        // they fall and the clash; the screen's time runs on between two pictures as in a match.
        static IEnumerable<(string, int, Action)> Picking()
        {
            yield return ("pick_0_open", Settle, () => { Open(GameModes.SwordFight, 3); Fill(3, 3, false); state.SwordPick = true; Run(4.9f, 5.3f); });
            var entrances = new[]
            {
                (PieceKind.Rook, new[] { 5, 10, 19, 31, 54 }), (PieceKind.King, new[] { 8, 22, 40 }), (PieceKind.Queen, new[] { 10, 19, 31 }),
                (PieceKind.Bishop, new[] { 6, 14, 23, 54 }), (PieceKind.Knight, new[] { 8, 15, 25, 54 })
            };
            for (int i = 0; i < entrances.Length; i++)
            {
                var (piece, frames) = entrances[i];
                float from = 7f + 2.2f * i;
                for (int k = 0; k < frames.Length; k++)
                {
                    float until = from + frames[k] / 30f;
                    bool first = k == 0;
                    yield return ($"pick_{i + 1}_{piece}_{frames[k]:00}", 3, () => { if (first) { At(from - .05f); Ask("MarkPiece", piece); } Run(first ? from : state.Reveal, until); });
                }
            }
            yield return ("pick_6_sent_05", 3, () => { Ask("ConfirmPiece", PieceKind.Knight); Run(17.9f, 18.05f); });
            yield return ("pick_6_sent_30", 3, () => { state.Picks[state.Me] = PieceKind.Knight; state.Picks[1] = PieceKind.King; Run(state.Reveal, 19f); });
            yield return ("pick_7_team_04", 3, () =>
            {
                for (int i = 0; i < state.Picks.Count; i++) if (state.Picks[i] == PieceKind.Pawn) state.Picks[i] = SwordMatchRules.Pickable[i % 5];
                state.SwordAllPicked = true;
                Run(19.05f, 19.35f);
            });
            yield return ("pick_7_team_30", 3, () => Run(state.Reveal, 20.4f));
            foreach (float at in new[] { .3f, .5f, .8f, 1f, 1.3f, 1.45f, 3f }) yield return ($"pick_8_clash_{at:0.00}", 3, () => Run(state.Reveal, 22.05f + at));
        }

        // The screen's time from here to there at sixty frames a second; the picture is taken once it is there.
        static void Run(float from, float to)
        {
            At(from);
            flowTo = to;
        }

        static float flowTo = -1f;

        static EntranceScreensCapture()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.delayCall += CompleteExit;
        }

        public static void RunPlayBatch()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(CodeKey, 0);
            playRequestedAt = editorIdleAt = EditorApplication.timeSinceStartup;
            EditorApplication.update -= BeginPlayWhenIdle;
            EditorApplication.update += BeginPlayWhenIdle;
        }

        static void BeginPlayWhenIdle()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now - playRequestedAt > 90f)
            {
                EditorApplication.update -= BeginPlayWhenIdle;
                SessionState.SetBool(ActiveKey, false);
                Debug.LogError("[EntranceScreens] FAIL: Editor startup did not settle before Play Mode");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { editorIdleAt = now; return; }
            if (now - editorIdleAt < 2f) return;
            EditorApplication.update -= BeginPlayWhenIdle;
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false)) Begin();
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) CompleteExit();
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }

        static void Begin()
        {
            errors.Clear();
            lines.Clear();
            languages.Clear();
            beganAt = EditorApplication.timeSinceStartup;
            only = Arg("-captureOnly")?.Split(',');
            run = only == null ? Shots : Whole(only);
            foreach (var entry in (Arg("-captureLanguage") ?? "ko").Split(',')) languages.Enqueue(entry.Trim());
            Application.logMessageReceived += OnLog;
            Next();
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        // The pictures of these groups ("room", "reveal", "sword"): a group is taken whole, each picture follows the last.
        static (string, int, Action)[] Whole(string[] groups) => Shots.Where(s => groups.Any(g => s.name.StartsWith(g, StringComparison.Ordinal))).ToArray();

        static bool Next()
        {
            if (languages.Count == 0) return false;
            var parts = languages.Dequeue().Split('@');
            if (!Loc.Use(parts[0])) errors.Add("the string table has no column '" + parts[0] + "'");
            var size = (parts.Length > 1 ? parts[1] : "1920x1080").Split('x');
            if (target != null) { target.Release(); Object.Destroy(target); }
            target = new RenderTexture(int.Parse(size[0]), int.Parse(size[1]), 24, RenderTextureFormat.ARGB32) { name = "Entrance capture" };
            target.Create();
            folder = Folder + "/" + string.Join("_", parts);
            Directory.CreateDirectory(folder);
            lines.Add("language " + Loc.Lang + ", " + target.width + " x " + target.height);
            index = held = 0;
            shown = false;
            return true;
        }

        // ---------------------------------------------------------------- what a picture shows

        internal static void Open(GameModeInfo of, int size)
        {
            if (view != null) Object.DestroyImmediate(view.gameObject);
            if (talk != null) Object.DestroyImmediate(talk.gameObject);
            mode = of;
            RuntimePanels.CaptureTarget = target;
            try
            {
                view = new GameObject("Loading Screen (capture)").AddComponent<LoadingScreenView>();
                view.Build(LoadingContent.For(of, size));
            }
            finally { RuntimePanels.CaptureTarget = null; }
            state = view.State;
            view.SeatRequested += seat => asked.Add("seat " + seat);
            view.MoveRequested += id => asked.Add("move " + id);
            view.CopyRoomRequested += () => asked.Add("copy");
            view.TeamBotRequested += (team, step) => asked.Add("bot " + team + " " + step);
            view.BotPickRequested += (seat, level, value) => asked.Add("botpick " + level + " " + value);
            view.RulesRequested += rules => asked.Add("rules " + rules);
            view.RoomModeRequested += key => asked.Add("mode " + key);
            view.RoomSizeRequested += size => asked.Add("size " + size);
            view.CourseRequested += course => { asked.Add("course " + course); state.Course = course; };
            view.CancelRequested += () => asked.Add("cancel");
            view.StartRequested += () => asked.Add("start");
            view.GiveRequested += id => asked.Add("give " + id);
            view.KickRequested += id => asked.Add("kick " + id);
            view.SwordPickRequested += piece => asked.Add("pick " + piece);
            Fill(3, 3, false);
        }

        static readonly string[] White = { "나이트메어", "폰마스터", "은하수", "체크메이트", "비숍뷰", "앙파상" }, Black = { "흑기사", "캐슬링", "퀸즈갬빗", "스테일메이트", "룩앤롤", "ProPlayer" };

        internal static void Fill(int white, int black, bool full)
        {
            state.Clear();
            ulong key = 11;
            for (int i = 0; i < white; i++) Add(0, White[i], !full && i == white - 1 && white > 1, key++, i);
            for (int i = 0; i < black; i++) Add(1, Black[i], !full && i == black - 1 && black > 1, key++, i);
            state.Me = state.Host = state.Manager = 0;
            state.CourseKnown = GameModes.PawnRush(mode.Key);
            state.CourseSeed = PawnRushSections.MatchSeed(0x5A11CE0FUL);
            state.Rules = PawnRushRules.Decode(0).Encode();
            state.Step = "";
        }

        static void Add(int team, string name, bool bot, ulong key, int slot)
        {
            state.Keys.Add(key);
            state.Teams.Add(team);
            state.Joined.Add(true);
            state.Ready.Add(false);
            state.Names.Add(bot ? "BOT " + (team + 1) : name);
            state.Bots.Add(bot);
            state.Faces.Add(bot || slot == 2 ? null : Portrait((int)key));
            state.CanGive.Add(key != 11 && !bot);
            state.CanKick.Add(key != 11);
            state.CanMove.Add(key != 11);
            state.Scores.Add(0);
            state.Picks.Add(PieceKind.Pawn);
            state.PickAuto.Add(false);
            state.Away.Add(false);
            if (bot) state.BotSeats.Add(BotSeatPicks.Seat(team, slot));
        }

        // A stand-in for a player's Steam picture: a chess icon on a colour of its own.
        static Texture2D Portrait(int key)
        {
            if (portraits.TryGetValue(key, out var made) && made != null) return made;
            const int size = 128;
            var ground = Color.HSVToRGB(key * .137f % 1f, .45f, .55f);
            string[] pieces = { "Knight", "Queen", "Rook", "Bishop", "King" };
            var icon = Resources.Load<Texture2D>("Loading/ChessIcons/" + pieces[key % pieces.Length] + (key % 2 == 0 ? "_White" : "_Black"));
            var surface = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            RenderTexture.active = surface;
            GL.Clear(true, true, ground);
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, size, size, 0f);
            if (icon != null) Graphics.DrawTexture(new Rect(16f, 14f, 96f, 96f), icon);
            GL.PopMatrix();
            made = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Portrait " + key };
            made.ReadPixels(new Rect(0f, 0f, size, size), 0, 0);
            made.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(surface);
            return portraits[key] = made;
        }

        static readonly Dictionary<int, Texture2D> portraits = new Dictionary<int, Texture2D>();

        // The waiting room, as FillRoom of MatchLoader has it; the manager's or, with someone else's, a guest's.
        static void Room(bool manager, bool watchers = true)
        {
            state.Matching = state.Room = true;
            state.Reveal = -1f;
            state.PawnRushRoom = GameModes.PawnRush(mode.Key);
            state.SwordRoom = GameModes.Sword(mode.Key);
            int size = state.SwordRoom ? 4 : Mathf.Max(5, state.Teams.Count(t => t == 0));
            state.Expected = size * 2;
            state.ModeKey = mode.Key;
            state.CanSetMode = manager;
            for (int n = 0; n < state.CanSetSize.Length; n++) state.CanSetSize[n] = manager && n >= MatchFormat.Smallest && n != size;
            state.RoomCode = "482 193 057";
            state.CanCancel = true;
            state.CanSetRules = state.ShowTeamBots = state.ShowStart = manager;
            state.CanStart = manager;
            state.Me = manager ? 0 : 1;
            for (int team = 0; team < 2; team++) state.CanAddTeamBot[team] = state.CanRemoveTeamBot[team] = manager;
            for (int seat = 0; seat < 3; seat++) state.CanSit[seat] = true;
            for (int i = 0; i < state.Keys.Count; i++) if (!manager) state.CanGive[i] = state.CanKick[i] = state.CanMove[i] = false;
            state.RoomNote = manager ? Loc.T("지금 시작할 수 있어요") : Loc.T("방장이 시작하기를 기다리는 중");
            if (!watchers || state.SpecNames.Count > 0) return;
            state.SpecKeys.Add(91);
            state.SpecNames.Add("구경꾼");
            state.SpecCanMove.Add(manager);
            state.SpecCanKick.Add(manager);
        }

        // The room's chat with a few lines (ChatBox, drawn into the same picture over the room). Gone with the next picture's screen.
        static void Talk()
        {
            RuntimePanels.CaptureTarget = target;
            try { talk = new GameObject("Room chat").AddComponent<ChatBox>(); talk.Build(); }
            finally { RuntimePanels.CaptureTarget = null; }
            foreach (var document in talk.GetComponentsInChildren<UIDocument>()) document.panelSettings.clearColor = false;
            var log = new ChatLog();
            double now = Time.realtimeSinceStartupAsDouble;
            log.Add(ChatChannel.All, 0, "", Loc.F("{0} 님이 방에 들어왔어요", "캐슬링"), true, false, now - 60);
            log.Add(ChatChannel.All, 12, "폰마스터", "저 흑팀 가도 돼요?", false, false, now - 40);
            log.Add(ChatChannel.All, 11, "나이트메어", "네 옮겨 드릴게요", false, true, now - 30);
            log.Add(ChatChannel.All, 14, "흑기사", "코스 정원으로 가요", false, false, now - 10);
            talk.Connect(log, c => c == ChatChannel.All || c == ChatChannel.Team || c == ChatChannel.Party, (_, __) => "");
            talk.Where = ChatBox.Layout.Room;
        }

        static ChatBox talk;

        internal static void At(float reveal)
        {
            state.Matching = state.Room = false;
            state.Reveal = reveal;
            state.Step = Loc.T("경기장을 불러오는 중");
            state.Percent = 64;
        }

        // A player on the way back into a running match: everyone but them, and one more, is in it.
        static void Back()
        {
            At(1e5f);
            state.Returning = true;
            for (int i = 0; i < state.Ready.Count; i++) state.Ready[i] = i != state.Me && i != 3;
            if (GameModes.Sword(mode.Key)) for (int i = 0; i < state.Picks.Count; i++) state.Picks[i] = SwordMatchRules.Pickable[(i + 1) % 4];
        }

        // Every button of the manager's room, pressed once, and what it asks for.
        static void Presses()
        {
            Room(true);
            for (int i = 0; i < state.Keys.Count; i++) { state.CanGive[i] = i != 0 && !state.Bots[i]; state.CanKick[i] = state.CanMove[i] = i != 0; }
            Turn("SyncRoom");
            asked.Clear();
            Press("규칙");
            Press("복사");
            Press("게임 시작");
            Press("방 나가기");
            Press(All("rm-bot-btn")[1]);
            Asked("the room's buttons", "copy|start|cancel|bot 0 1");
            Press("코스");
            Turn("SyncRoom");
            asked.Clear();
            state.Course = 0;
            var next = All("rm-step");
            lines.Add("course steppers on the page: " + next.Count);
            if (next.Count > 1) Press(next[1]);
            Asked("a course's next arrow", "course " + PawnRushCoursePicks.With(0, 0, 1));
            // the ending's arrows pass over the game's own hall, which its first choice already is (R1215)
            asked.Clear();
            state.Course = 0;
            Press(next[next.Count - 1]);
            Press(next[next.Count - 2]);
            Press(next[next.Count - 2]);
            Asked("the ending's arrows", "course " + PawnRushCoursePicks.With(0, 5, 2) + "|course 0|course " + PawnRushCoursePicks.With(0, 5, 9));
            var rows = All("rm-row");
            asked.Clear();
            Press(rows[4]);
            Asked("an empty seat", "seat 0");
            state.Course = 0;
            // the mouse over a player's row (its three buttons) and over an empty seat
            Point(rows[1]);
            Point(rows[4]);
        }

        static List<Button> All(string look) => view.GetComponent<UIDocument>().rootVisualElement.Query<Button>(className: look).Where(b => Up(b)).ToList();

        static void Point(VisualElement e)
        {
            using (var enter = PointerEnterEvent.GetPooled())
            {
                enter.target = e;
                e.SendEvent(enter);
            }
        }

        static void Turn(string method) => view.GetType().GetMethod(method, Hidden)?.Invoke(view, new object[] { Time.unscaledTime });

        static void Ask(string method, params object[] with)
        {
            Turn("SyncSword");
            view.GetType().GetMethod(method, Hidden).Invoke(view, with);
        }

        static void Asked(string what, string want)
        {
            string got = string.Join("|", asked);
            if (got == want) lines.Add("ok: " + what + " asks '" + got + "'");
            else errors.Add($"{what} asked '{got}', not '{want}'");
            asked.Clear();
        }

        static bool Up(VisualElement e)
        {
            for (var p = e; p != null; p = p.parent) if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden) return false;
            return true;
        }

        static void Press(string words)
        {
            string text = Loc.T(words);
            var button = view.GetComponent<UIDocument>().rootVisualElement.Query<Button>().Where(b => b.text == text && Up(b)).ToList().FirstOrDefault();
            if (button == null) errors.Add("no button on the screen: " + words);
            else Press(button);
        }

        static void Press(Button button)
        {
            if (!button.enabledInHierarchy) { errors.Add("off: " + button.text); return; }
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
        }

        // Words that do not fit where they stand: a label cut off, or two that run into each other are for the eye; this only
        // finds a single-line label wider than its own box.
        static void Look(string picture)
        {
            foreach (var label in view.GetComponent<UIDocument>().rootVisualElement.Query<TextElement>().ToList())
            {
                if (string.IsNullOrEmpty(label.text) || !Up(label) || label.resolvedStyle.whiteSpace != WhiteSpace.NoWrap || label.resolvedStyle.opacity < .1f || label.ClassListContains("load-tip-text")) continue;
                float wide = label.MeasureTextSize(label.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x, room = label.contentRect.width;
                if (wide > room + 1.5f && room > 1f) lines.Add($"  {picture}: '{label.text}' is {wide:0} wide in {room:0} ({string.Join(" ", label.GetClasses())})");
            }
        }

        // ---------------------------------------------------------------- the run

        static void OnLog(string condition, string stack, LogType type)
        {
            if (condition != null && condition.StartsWith("Host type is not matching any asset type") && condition.Contains(".urtshader")) return;
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception) errors.Add(condition + "\n" + stack);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;
            try
            {
                if (EditorApplication.timeSinceStartup - beganAt > RuntimeLimit) throw new InvalidOperationException("capture took too long");
                if (index >= run.Length)
                {
                    if (Next()) return;
                    Finish(errors.Count == 0 ? 0 : 1);
                    return;
                }
                if (!shown) { shown = true; held = 0; flowTo = -1f; shownAt = EditorApplication.timeSinceStartup; run[index].show(); return; }
                if (state != null && state.Reveal < flowTo) { state.Reveal = Mathf.Min(flowTo, state.Reveal + 1f / 60f); held = 0; return; }
                // (frames alone are over before a button's colour has turned)
                if (++held < run[index].frames || EditorApplication.timeSinceStartup - shownAt < Turning) return;
                Save(run[index].name);
                Look(run[index].name);
                shown = false;
                index++;
            }
            catch (Exception e)
            {
                errors.Add(e.ToString());
                Finish(1);
            }
        }

        static void Save(string name)
        {
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
            picture.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
        }

        static void Finish(int code)
        {
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            foreach (var e in errors) lines.Add("ERROR " + e);
            lines.Add(code == 0 ? "PASS: pictures taken, no errors logged" : "FAIL: see the errors above");
            lines.Add(string.Format(CultureInfo.InvariantCulture, "{0:0} s", EditorApplication.timeSinceStartup - beganAt));
            try { File.WriteAllLines(Folder + "/entrance.txt", lines); } catch (Exception) { }
            if (view != null) Object.Destroy(view.gameObject);
            view = null;
            if (target != null) { target.Release(); Object.Destroy(target); target = null; }
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetInt(CodeKey, code);
            SessionState.SetBool(ExitKey, true);
            EditorApplication.isPlaying = false;
        }

        static void CompleteExit()
        {
            SessionState.SetBool(ExitKey, false);
            if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(CodeKey, 1));
        }
    }
}

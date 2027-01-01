using System;
using System.Linq;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    /// <summary>
    /// R1260: a plain window to try the public rooms with (SteamSession.Rooms.cs) until their own screen is made: F10, in the lobby and over
    /// a waiting room, and in test builds only (NetworkRuntime.TestRules). Every button is one call of the session, so what does not work
    /// here would not work under that screen either. The screen takes nothing from it; this file and its line in LobbyBootstrap go once
    /// the screen is there. Its words are Korean only and not in the string table: no player ever sees them.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PublicRoomTest : MonoBehaviour
    {
        const KeyCode Key = KeyCode.F10;
        // Over the waiting room's screen (100) and its chat (110), under the settings (200).
        const float SortingOrder = 150f, RefreshSeconds = .2f;
        static readonly Color Paper = new Color(.94f, .96f, 1f), Dim = new Color(.66f, .72f, .82f), Red = new Color(1f, .56f, .47f), Gold = new Color(.98f, .82f, .36f);

        // What the next room is made with; kept while the game runs.
        static string mode = GameModes.KingRush.Key;
        static int size = MatchFormat.Default, page;
        static bool listed = true;

        SteamSession session;
        GameObject host;
        PanelSettings panel;
        VisualElement plate, words, ways, list, foot, away;
        string drawn = "";
        float refreshAt, pressedUntil;

        /// <summary>It is on the screen.</summary>
        public bool IsOpen => plate != null;

        public void Attach(SteamSession of) => session = of;

        void Update()
        {
            if (session == null) return;
            if (LegacyKeys.Down(Key) && !ChatBox.KeysHeld) { if (IsOpen) Close(); else Open(); }
            if (!IsOpen) return;
            float now = Time.unscaledTime;
            // (Never drawn afresh under a button that is held: the press would be lost with it.)
            if (now < refreshAt || now < pressedUntil) return;
            refreshAt = now + RefreshSeconds;
            string look = Look();
            if (look == drawn) return;
            drawn = look;
            Draw();
        }

        void OnDestroy() => Close();

        /// <summary>Opens the window, and the list with it: Steam is asked now and every few seconds from here on.</summary>
        public void Open()
        {
            if (IsOpen || session == null) return;
            // On a root object of its own: a UIDocument under the lobby HUD's would have to share its PanelSettings.
            host = new GameObject("Public Room Test");
            SceneManager.MoveGameObjectToScene(host, gameObject.scene);
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1280, 720);
            panel.match = 1f;
            panel.sortingOrder = SortingOrder;
            if (RuntimePanels.CaptureTarget != null)
            {
                panel.targetTexture = RuntimePanels.CaptureTarget;
                panel.clearColor = true;
                panel.colorClearValue = Color.black;
            }
            panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>("NetworkTheme");
            var document = host.AddComponent<UIDocument>();
            document.panelSettings = panel;
            var root = document.rootVisualElement;
            root.StretchToParentSize();
            root.pickingMode = PickingMode.Ignore;
            root.style.unityFont = RuntimePanels.BodyFont;
            root.style.alignItems = Align.Center;
            root.style.justifyContent = Justify.Center;

            plate = new VisualElement { pickingMode = PickingMode.Position };
            var s = plate.style;
            s.width = 940; s.paddingLeft = s.paddingRight = 18; s.paddingTop = 12; s.paddingBottom = 14;
            s.backgroundColor = new Color(.07f, .09f, .13f, .97f);
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 10;
            root.Add(plate);
            plate.RegisterCallback<PointerDownEvent>(_ => pressedUntil = Time.unscaledTime + 1f, TrickleDown.TrickleDown);
            plate.RegisterCallback<PointerUpEvent>(_ => pressedUntil = 0f, TrickleDown.TrickleDown);

            var head = Line(plate);
            Say(head, "공개방 시험 창", 18, Gold);
            Say(head, "시험 빌드에서만 나옵니다. F10으로 여닫습니다.", 12, Dim).style.flexGrow = 1;
            Press(head, "닫기", Close);
            words = Part();
            ways = Part();
            list = Part();
            // As the real list does (SteamSession.HoldRooms): the rows stand still while the pointer is over them.
            list.RegisterCallback<PointerEnterEvent>(_ => session.HoldRooms = true);
            list.RegisterCallback<PointerLeaveEvent>(_ => session.HoldRooms = false);
            foot = Part();
            away = Part();

            drawn = "";
            refreshAt = pressedUntil = 0f;
            session.OpenRooms();
        }

        public void Close()
        {
            if (!IsOpen) return;
            plate = words = ways = list = foot = away = null;
            if (host != null) Destroy(host);
            if (panel != null) Destroy(panel);
            host = null;
            panel = null;
            session.CloseRooms();
            session.HoldRooms = false;
        }

        // All that is drawn, in one line: the window is made afresh when it has changed.
        string Look() => string.Join("|", session.Online, session.Busy, session.Match, session.Started, session.Leaving, session.Status, session.Error,
            session.NoteShowing ? session.Note : "", session.RoomsVersion, session.RoomsAsking, session.RoomsFailed, session.Booked, (int)session.BookedFor,
            session.RoomTitle, session.RoomListed, session.RoomSize, session.CanSetListed, session.PretendAway, mode, size, listed, page, People());

        // Who else is in the room, and how far Steam's own estimate puts each of them.
        string People() => session.Match == 0 ? "" : string.Join(", ", session.Roster.Keys.Concat(session.Spectators).Distinct()
            .Where(id => id != session.Self && !BotIdentity.IsBot(id)).Select(id => $"{session.Name(id)} {Ms(session.GuessedPing(id))}"));

        static string Ms(int ping) => ping < 0 ? "핑 모름" : ping + " ms";

        void Draw()
        {
            foreach (var part in new[] { words, ways, list, foot, away }) part.Clear();
            Say(words, "지금: " + (session.Status == "" ? "로비" : session.Status), 13, Paper);
            if (session.Error != "") Say(words, "오류: " + session.Error, 13, Red);
            if (session.NoteShowing) Say(words, "알림: " + session.Note, 13, Gold);
            if (session.Match != 0) DrawRoom();
            else if (session.Busy)
            {
                var row = Line(ways);
                Press(row, "취소", session.CancelMatching, !session.Leaving);
            }
            else DrawWays();
            if (session.Match == 0) DrawList();
            DrawAway();
        }

        void DrawRoom()
        {
            string title = session.RoomTitle;
            Say(ways, $"내 방: {(title == "" ? "이름 없는 방" : title)}, {session.MatchMode?.Name} {session.RoomSize} 대 {session.RoomSize}, " +
                      (session.RoomListed ? "공개방(목록에 나옴)" : "비공개 방(목록에 안 나옴)"), 13, Paper);
            string people = People();
            Say(ways, people == "" ? "아직 다른 사람이 없습니다." : "나와 다른 사람 사이의 어림 왕복 지연: " + people, 13, Paper);
            var row = Line(ways);
            Press(row, session.RoomListed ? "비공개로 바꾸기" : "공개로 바꾸기", () => session.SetListed(!session.RoomListed), session.CanSetListed);
            Press(row, "이 방에 머물기", session.KeepRoom, session.RoomListed);
            Press(row, "방 나가기", session.CancelMatching, !session.Started && !session.Leaving);
            Say(row, "빠른 입장으로 연 빈 방은 10초쯤마다 사람이 더 모인 방을 찾아 옮깁니다. 머물기를 누르면 옮기지 않습니다.", 12, Dim);
        }

        void DrawWays()
        {
            bool free = session.Online;
            var row = Line(ways);
            Title(row, "방 만들기");
            foreach (var m in GameModes.All) Press(row, m.Name, () => mode = m.Key, true, mode == m.Key);
            int only = MatchFormat.Fixed(mode);
            for (int n = MatchFormat.Smallest; n <= MatchFormat.Largest; n++)
            {
                int each = n;
                if (only == 0 || only == n) Press(row, $"{n} 대 {n}", () => size = each, true, only == n || size == n);
            }
            Press(row, "공개", () => listed = true, true, listed);
            Press(row, "비공개", () => listed = false, true, !listed);
            Press(row, "만들기", () =>
            {
                session.SetMode(mode);
                session.MakeRoom("시험 방 " + DateTime.Now.ToString("HH:mm:ss"), only > 0 ? only : size, listed);
            }, free);
            row = Line(ways);
            Title(row, "빠른 입장");
            foreach (var m in GameModes.All) Press(row, m.Name, () => session.QuickMatch(m.Key, true), free);
            Press(row, "아무 모드나", () => session.QuickMatch(), free);
            Say(row, "사람이 가장 많은 방으로 들어갑니다. 들어갈 방이 없으면 새 공개방을 엽니다.", 12, Dim);
        }

        void DrawList()
        {
            if (session.Booked != 0)
            {
                var row = Line(list);
                Say(row, $"예약한 방: {TitleOf(session.BookedRoom)}, {(int)session.BookedFor}초째 기다리는 중", 13, Gold);
                Press(row, "예약 취소", session.Unbook);
            }
            var rows = session.Rooms.Page(null, ref page, out int pages);
            int party = Math.Max(1, session.PartyMembers.Length);
            foreach (var r in rows)
            {
                var row = Line(list);
                row.style.backgroundColor = new Color(1f, 1f, 1f, .05f);
                row.style.marginTop = 3; row.style.paddingLeft = 8;
                Cell(row, TitleOf(r), 250);
                Cell(row, GameModes.Find(r.Mode)?.Name ?? r.Mode, 100);
                Cell(row, $"{r.People}/{r.Seats}명" + (r.Bots > 0 ? $", 봇 {r.Bots}" : "") + (r.Watching > 0 ? $", 관전 {r.Watching}" : ""), 150);
                Cell(row, Ms(r.Ping), 76);
                Cell(row, r.Far == 2 ? "아주 멀다" : r.Far == 1 ? "멀다" : "", 76, r.Far == 2 ? Red : Gold);
                Cell(row, r.Gone ? "사라짐" : r.Playing ? $"경기 중 {(int)(r.Seconds / 60)}분" : "모집 중", 100);
                switch (PublicRooms.Door(r, party, session.Booked))
                {
                    case RoomDoor.Enter: Press(row, "들어가기", () => session.JoinListed(r.Id), !session.Busy, true); break;
                    case RoomDoor.Book: Press(row, "다음 판 예약", () => session.Book(r), !session.Busy); break;
                    case RoomDoor.Booked: Press(row, "예약 취소", session.Unbook); break;
                    case RoomDoor.PutOut: Press(row, "내보내짐", null, false); break;
                    default: Press(row, "사라짐", null, false); break;
                }
            }
            if (rows.Count == 0) Say(list, session.RoomsAt < 0 && !session.RoomsFailed ? "방 목록을 읽는 중..." : "지금 열린 공개방이 없습니다.", 13, Dim);

            var end = Line(foot);
            Press(end, "새로고침", session.RefreshRooms, session.Online);
            Press(end, "이전 쪽", () => page--, page > 0);
            Say(end, $"{page + 1}/{Math.Max(1, pages)}쪽", 12, Dim);
            Press(end, "다음 쪽", () => page++, page + 1 < pages);
            Say(end, $"모집 중 {session.Rooms.Count(null, false)}, 경기 중 {session.Rooms.Count(null, true)}. 5초마다 새로 읽습니다." +
                     (session.RoomsAsking ? " 읽는 중..." : "") + (session.RoomsFailed ? " Steam이 답하지 않았습니다." : ""), 12, session.RoomsFailed ? Red : Dim);
        }

        // Playing at being far away (LobbyBootstrap's F11), and what comes of it.
        void DrawAway()
        {
            if (!MatchReach.On) { Say(away, "먼 곳 흉내: 거리 기능이 꺼진 빌드라 쓸 수 없습니다.", 12, Dim); return; }
            var row = Line(away);
            Title(row, "먼 곳 흉내");
            foreach (int ms in LobbyBootstrap.Pretended)
                Press(row, ms == 0 ? "끔" : ms + " ms", () => session.Pretend(ms), session.Online && !session.Busy, session.PretendAway == ms);
            Say(row, "이 PC를 모두에게서 그만큼 먼 곳에 둔 것처럼 합니다. 로비의 F11과 같습니다.", 12, Dim);
            if (session.PretendAway == 0) return;
            foreach (var m in GameModes.All)
            {
                int stage = MatchReach.StageOf(m.Key, session.PretendAway, 0), told = MatchReach.Told(m.Key, session.PretendAway);
                Say(away, $"{m.Name}: 목록에 {(told == 2 ? "\"아주 멀다\"" : told == 1 ? "\"멀다\"" : "표시 없음")}, 빠른 입장은 " +
                          $"{(stage <= MatchReach.Usual ? "그 방으로 들어감" : "새 방을 엶")}, 랜덤 매칭은 {LobbyBootstrap.Matched(m.Key, session.PretendAway)}", 12, Paper);
            }
        }

        static string TitleOf(PublicRoom room) => room == null ? "" : room.Title != "" ? room.Title : room.ManagerName + "의 방";

        // ---------------------------------------------------------------- pieces

        VisualElement Part()
        {
            var part = new VisualElement();
            part.style.marginTop = 8;
            plate.Add(part);
            return part;
        }

        static VisualElement Line(VisualElement into)
        {
            var line = new VisualElement();
            line.style.flexDirection = FlexDirection.Row;
            line.style.alignItems = Align.Center;
            line.style.minHeight = 32;
            into.Add(line);
            return line;
        }

        static void Title(VisualElement into, string text) => Cell(into, text, 82, Gold);

        static void Cell(VisualElement into, string text, int width, Color? colour = null)
        {
            var label = Say(into, text, 13, colour ?? Paper);
            label.style.width = width;
            label.style.flexShrink = 0;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            label.style.overflow = Overflow.Hidden;
        }

        static Label Say(VisualElement into, string text, int points, Color colour)
        {
            // (Other players' words are among them: drawn as they stand.)
            var label = new Label(text) { enableRichText = false, parseEscapeSequences = false, pickingMode = PickingMode.Ignore };
            label.style.fontSize = points;
            label.style.color = colour;
            label.style.marginRight = 10;
            label.style.flexShrink = 1;
            label.style.whiteSpace = WhiteSpace.Normal;
            into.Add(label);
            return label;
        }

        void Press(VisualElement into, string text, Action does, bool on = true, bool lit = false)
        {
            var button = new Button { text = text, focusable = false };
            button.AddToClassList("btn");
            if (lit) button.AddToClassList("go");
            button.SetEnabled(on);
            button.clicked += () =>
            {
                does?.Invoke();
                drawn = "";
                refreshAt = pressedUntil = 0f;
            };
            into.Add(button);
        }
    }
}

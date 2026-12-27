using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R694 (the user 2026-11-17, "방 생성"): the waiting room of a room a player made (State.Room, while State.Matching).
    // R1147 (the user 2026-12-23: "방 생성 구조를 업그레이드를 시킬거야 ... 기존 시스템은 유지를 해주고 UI/UX부분을 업그레이드",
    // then "방 생성은 추천대로 해주고"): a screen of its own in the lobby's look, over the entrance screen - what a room can do
    // is what it was.
    //
    //   - Top: the mode the room was made with (the card picked in 게임 모드 선택), its size, the room's number and "복사".
    //   - Left: the two teams side by side, a row a seat. An empty row is a button: a click moves this PC's player there
    //     (SeatRequested: 0 / 1 a side, 2 a spectator's seat) when State.CanSit says it may. On the manager's screen a
    //     row under the pointer shows 옮기기 (MoveRequested; the session picks where to), 방장 양도 and 강퇴 (both ask
    //     twice), and each team's head puts bots in and out (TeamBotRequested). The spectators' seats are a row below.
    //   - Right: the room's settings, always in view (.RoomSettings.cs, .RoomBots.cs).
    //   - Bottom: 방 나가기, the chat (ChatBox, a panel over this one: RoomChatLeft..), what the start waits for, 봇으로 채우기
    //     (R1212, the manager's while a seat is empty), 게임 시작.
    //
    // It is laid out on a 1280 x 720 stage scaled to fit (FitStage) by the "rm-" rules of NetworkHud.uss. Once the room
    // starts it fades and the entrance screen under it carries on.
    public sealed partial class LoadingScreenView
    {
        public event Action<int> SeatRequested;
        public event Action<ulong> MoveRequested;
        public event Action CopyRoomRequested;
        public event Action<int, int> TeamBotRequested;
        public event Action FillRequested;   // R1212: bots into every empty seat

        // As many as the room has (SteamSession.SpectatorSeats; the Game assembly does not see the session).
        const int SpectatorCards = 4;
        const int SpectatorSeat = 2;
        const float RoomFade = .25f, CopiedSeconds = 1.6f;

        /// <summary>Where the chat stands on the room's stage (ChatBox): beside 방 나가기, this far up from the foot.</summary>
        public const float RoomChatLeft = 162f, RoomChatBottom = 24f;

        // The blurred hall behind the room, the course reveal and the piece pick (Resources/Loading/HallBackdrop.jpg: the
        // lobby's hall as the menus blur it, with their dark top and foot baked in).
        const string HallPicture = "Loading/HallBackdrop";

        sealed class RoomRow
        {
            public VisualElement Root, Box, Icon, Actions, Gap;
            public Label Name, Tag, Note;
            public Button Move, Give, Kick;
            public ulong Key;
            public bool Over;
            public float GiveArmedAt = -10, KickArmedAt = -10;
        }

        VisualElement roomLayer, roomStage, roomLogo;
        Label roomMode, roomSize, roomCode, roomNote, specCount;
        Button roomCopy, roomLeave, roomStart, roomFill;
        readonly Label[] teamCounts = new Label[2], botCounts = new Label[2];
        readonly VisualElement[] botBoxes = new VisualElement[2];
        readonly Button[] botMore = new Button[2], botLess = new Button[2];
        readonly List<RoomRow>[] roomRows = { new List<RoomRow>(), new List<RoomRow>() };
        readonly List<RoomRow> specRows = new List<RoomRow>();
        float roomGoneAt = -1f, copiedAt = -10f;

        bool RoomUp => State.Room && State.Matching;

        void BuildRoom()
        {
            if (screen == null) return;
            roomLayer = new VisualElement { name = "room", pickingMode = PickingMode.Position };
            roomLayer.AddToClassList("rm-layer");
            roomLayer.style.display = DisplayStyle.None;
            HallBehind(roomLayer);
            roomStage = Box("rm-stage");
            roomLayer.Add(roomStage);

            var top = Box("rm-top");
            roomLogo = Box("rm-logo");
            var logo = Resources.Load<Texture2D>("Menu/LobbyLogo");
            if (logo != null) roomLogo.style.backgroundImage = new StyleBackground(logo);
            top.Add(roomLogo);
            roomMode = Text("", "rm-mode");
            top.Add(roomMode);
            top.Add(Box("rm-bar"));
            roomSize = Text("", "rm-size");
            top.Add(roomSize);
            top.Add(Box("grow"));
            top.Add(Text(Loc.T("방 번호"), "rm-code-label"));
            roomCode = Text("", "rm-code");
            top.Add(roomCode);
            roomCopy = Press(Loc.T("복사"), "fb-wood rm-copy", () =>
            {
                copiedAt = Time.unscaledTime;
                CopyRoomRequested?.Invoke();
            });
            top.Add(roomCopy);
            roomStage.Add(top);

            var teams = Box("rm-teams");
            for (int team = 0; team < 2; team++) teams.Add(BuildTeam(team));
            roomStage.Add(teams);

            var spec = Box("rm-spec");
            var head = Box("rm-spec-head");
            head.Add(Text(Loc.T("관전석"), "rm-spec-title"));
            specCount = Text("", "rm-spec-count");
            head.Add(specCount);
            spec.Add(head);
            var row = Box("rm-spec-row");
            for (int i = 0; i < SpectatorCards; i++)
            {
                var seat = NewRoomRow(SpectatorSeat);
                seat.Root.AddToClassList("rm-spec-seat");
                if (i == 0) seat.Root.style.marginLeft = 0;
                specRows.Add(seat);
                row.Add(seat.Root);
            }
            spec.Add(row);
            roomStage.Add(spec);

            BuildRoomSettings();

            roomLeave = Press(Loc.T("방 나가기"), "fb-wood rm-leave", () => { if (State.CanCancel) CancelRequested?.Invoke(); });
            roomStage.Add(roomLeave);
            roomNote = Text("", "rm-note");
            roomStage.Add(roomNote);
            roomFill = Press(Loc.T("봇으로 채우기"), "fb-wood rm-fill", () => { if (State.CanFillRoom) FillRequested?.Invoke(); });
            roomStage.Add(roomFill);
            roomStart = Press(Loc.T("게임 시작"), "fb-gold rm-start", () => { if (State.CanStart) StartRequested?.Invoke(); });
            roomStage.Add(roomStart);

            screen.Add(roomLayer);
            MenuSound.Wire(roomLayer);
        }

        VisualElement BuildTeam(int team)
        {
            var column = Box("rm-team");
            if (team == 1) column.AddToClassList("rm-team-black");
            var head = Box("rm-team-head");
            var name = Text(Loc.T(team == 0 ? "백팀" : "흑팀"), "rm-team-name");
            head.Add(name);
            teamCounts[team] = Text("", "rm-team-count");
            head.Add(teamCounts[team]);
            head.Add(Box("grow"));
            botBoxes[team] = Box("rm-bots");
            botBoxes[team].Add(Text(Loc.T("봇"), "rm-bots-label"));
            int side = team;
            botLess[team] = Stepper(MenuMarks.Icon.Minus, () => TeamBotRequested?.Invoke(side, -1), "rm-bot-btn", "rm-bot-mark");
            botBoxes[team].Add(botLess[team]);
            botCounts[team] = Text("0", "rm-bots-count");
            botBoxes[team].Add(botCounts[team]);
            botMore[team] = Stepper(MenuMarks.Icon.Plus, () => TeamBotRequested?.Invoke(side, 1), "rm-bot-btn", "rm-bot-mark");
            botBoxes[team].Add(botMore[team]);
            head.Add(botBoxes[team]);
            column.Add(head);
            for (int slot = 0; slot < LoadingStudio.PerTeam; slot++)
            {
                var row = NewRoomRow(team);
                roomRows[team].Add(row);
                column.Add(row.Root);
            }
            return column;
        }

        // A seat's row: the piece's picture, who sits there, its tag and, for the manager, what it may do to that player.
        // The whole row is a button while the seat is empty.
        RoomRow NewRoomRow(int seat)
        {
            var row = new RoomRow();
            var root = new Button { text = "", focusable = false };
            root.AddToClassList("rm-row");
            root.clicked += () => { if (row.Key == 0 && State.CanSit[seat]) SeatRequested?.Invoke(seat); };
            row.Root = root;
            row.Box = Box("rm-row-box");
            row.Icon = Box("rm-row-icon");
            row.Box.Add(row.Icon);
            if (seat != SpectatorSeat)
            {
                var icon = Icon(seat == 0 ? "Pawn_White" : "Pawn_Black");
                if (icon != null) row.Icon.style.backgroundImage = new StyleBackground(icon);
                root.Add(row.Box);
            }
            row.Name = Text("", "rm-row-name");
            root.Add(row.Name);
            row.Tag = Text("", "rm-row-tag");
            root.Add(row.Tag);
            row.Gap = Box("grow");
            root.Add(row.Gap);
            row.Note = Text("", "rm-row-note");
            root.Add(row.Note);
            row.Actions = Box("rm-row-actions");
            row.Move = Press(Loc.T("옮기기"), "rm-act", () => { if (row.Key != 0) MoveRequested?.Invoke(row.Key); });
            // R533: the first click arms the button ("확인"), the second within ArmSeconds does it; arming one lets the
            // other go.
            row.Give = Press(Loc.T("방장 양도"), "rm-act", () =>
            {
                if (row.Key == 0) return;
                row.KickArmedAt = -10;
                if (Time.unscaledTime - row.GiveArmedAt < ArmSeconds) { row.GiveArmedAt = -10; GiveRequested?.Invoke(row.Key); }
                else row.GiveArmedAt = Time.unscaledTime;
            });
            row.Kick = Press(Loc.T("강퇴"), "rm-act rm-act-red", () =>
            {
                if (row.Key == 0) return;
                row.GiveArmedAt = -10;
                if (Time.unscaledTime - row.KickArmedAt < ArmSeconds) { row.KickArmedAt = -10; KickRequested?.Invoke(row.Key); }
                else row.KickArmedAt = Time.unscaledTime;
            });
            row.Actions.Add(row.Move);
            row.Actions.Add(row.Give);
            row.Actions.Add(row.Kick);
            root.Add(row.Actions);
            root.RegisterCallback<PointerEnterEvent>(_ => row.Over = true);
            root.RegisterCallback<PointerLeaveEvent>(_ => row.Over = false);
            return row;
        }

        static VisualElement Box(string name)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.AddToClassList(name);
            return box;
        }

        static Label Text(string text, string name)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(name);
            return label;
        }

        // One of the menus' flat buttons (NetworkHud.uss ".fb") with these classes on it.
        static Button Press(string text, string classes, Action clicked)
        {
            var button = new Button { text = text, focusable = false };
            button.AddToClassList("fb");
            foreach (var name in classes.Split(' ')) button.AddToClassList(name);
            button.clicked += clicked;
            return button;
        }

        static void Shown(VisualElement element, bool on)
        {
            if (element != null) element.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        static void Say(TextElement element, string text)
        {
            if (element != null && element.text != text) element.text = text;
        }

        // The hall's picture over the whole of `parent`, cut to cover it at any shape of window.
        static VisualElement HallBehind(VisualElement parent)
        {
            var back = RLayer(parent);
            back.style.backgroundColor = new Color(16 / 255f, 10 / 255f, 7 / 255f);
            var hall = Resources.Load<Texture2D>(HallPicture);
            if (hall != null)
            {
                back.style.backgroundImage = new StyleBackground(hall);
                back.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                back.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
                back.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            }
            return back;
        }

        /// <summary>The 1280 x 720 stage of these screens in a panel of this size: scaled to fit and centred (the chat over
        /// the room stands on it too).</summary>
        public static bool FitStage(float w, float h, out float left, out float top, out float scale)
        {
            left = top = 0f;
            scale = 1f;
            if (float.IsNaN(w) || float.IsNaN(h) || w <= 0f || h <= 0f) return false;
            scale = Mathf.Min(w / StageWide, h / StageTall);
            left = (w - StageWide * scale) / 2f;
            top = (h - StageTall * scale) / 2f;
            return true;
        }

        void SyncRoom(float now)
        {
            if (roomLayer == null) return;
            bool room = RoomUp;
            if (room) roomGoneAt = -1f;
            else if (roomGoneAt < 0f) roomGoneAt = now;
            // it stays up under a screen on its way out (the room was left), and fades when the match starts
            float gone = room ? 0f : Mathf.Clamp01((now - roomGoneAt) / RoomFade);
            bool shown = room || (gone < 1f && roomLayer.resolvedStyle.display == DisplayStyle.Flex);
            Shown(roomLayer, shown);
            roomLayer.style.opacity = 1f - gone;
            roomLayer.pickingMode = room && !Hiding ? PickingMode.Position : PickingMode.Ignore;
            if (!shown) return;
            if (FitStage(screen.layout.width, screen.layout.height, out float left, out float top, out float k))
            {
                roomStage.style.left = left;
                roomStage.style.top = top;
                roomStage.style.scale = new Scale(new Vector2(k, k));
            }
            roomStage.SetEnabled(!Hiding);
            if (!room) return;

            int size = Mathf.Clamp(State.Expected / 2, 1, LoadingStudio.PerTeam);
            Say(roomSize, Loc.F("{0} 대 {1}", size, size));
            Say(roomCode, State.RoomCode);
            Say(roomCopy, now - copiedAt < CopiedSeconds ? Loc.T("복사됨") : Loc.T("복사"));
            SyncTeams(size, now);
            SyncSpectators(now);
            SyncRoomSettings();

            Shown(roomLeave, State.CanCancel);
            Shown(roomStart, State.ShowStart);
            roomStart.SetEnabled(State.CanStart);
            // R1212: beside 게임 시작 while a seat is empty; the note gives it the room
            Shown(roomFill, State.CanFillRoom);
            roomNote.style.right = State.CanFillRoom ? 398f : State.ShowStart ? 234f : 40f;
            roomNote.style.width = State.CanFillRoom ? 256f : 420f;
            // what the session just said (a new manager, a player put out), or what the start waits for
            bool told = !string.IsNullOrEmpty(State.Step);
            Say(roomNote, told ? State.Step : State.RoomNote);
            roomNote.EnableInClassList("rm-note-told", told);
        }

        void SyncTeams(int size, float now)
        {
            int[] seen = { 0, 0 }, bots = { 0, 0 };
            int bot = 0;
            for (int i = 0; i < State.Teams.Count; i++)
            {
                int team = State.Teams[i] == 0 ? 0 : 1;
                bool isBot = i < State.Bots.Count && State.Bots[i];
                // the bots' seats are listed in the players' order (MatchLoader.Matchmaking)
                int seat = isBot && bot < State.BotSeats.Count ? State.BotSeats[bot] : -1;
                if (isBot) { bot++; bots[team]++; }
                int spot = seen[team]++;
                if (spot >= roomRows[team].Count) continue;
                bool away = i < State.Away.Count && State.Away[i];
                int score = i < State.Scores.Count ? State.Scores[i] : 0;
                string note = away ? Loc.T("결과 보는 중") : isBot ? BotWords(seat) : score > 0 ? Loc.F("성능 {0}", score) : "";
                SyncRow(roomRows[team][spot], i < State.Keys.Count ? State.Keys[i] : 0, i < State.Names.Count ? State.Names[i] : "", i == State.Me, Role(i), note,
                        i < State.CanMove.Count && State.CanMove[i], i < State.CanGive.Count && State.CanGive[i], i < State.CanKick.Count && State.CanKick[i], now);
            }
            for (int team = 0; team < 2; team++)
            {
                int rows = Mathf.Min(Mathf.Max(size, seen[team]), roomRows[team].Count);
                for (int k = 0; k < roomRows[team].Count; k++)
                {
                    Shown(roomRows[team][k].Root, k < rows);
                    if (k >= seen[team] && k < rows) SyncEmpty(roomRows[team][k], State.CanSit[team], now);
                }
                Say(teamCounts[team], Loc.F("{1}명 중 {0}명", seen[team], size));
                Shown(botBoxes[team], State.ShowTeamBots);
                Say(botCounts[team], bots[team].ToString());
                botMore[team].SetEnabled(State.CanAddTeamBot[team]);
                botLess[team].SetEnabled(State.CanRemoveTeamBot[team]);
            }
        }

        void SyncSpectators(float now)
        {
            int seated = Mathf.Min(State.SpecNames.Count, specRows.Count);
            Say(specCount, Loc.F("{1}명 중 {0}명", seated, specRows.Count));
            for (int i = 0; i < specRows.Count; i++)
            {
                if (i >= seated) { SyncEmpty(specRows[i], State.CanSit[SpectatorSeat], now); continue; }
                SyncRow(specRows[i], i < State.SpecKeys.Count ? State.SpecKeys[i] : 0, State.SpecNames[i], i == State.SpecMe, "", "",
                        i < State.SpecCanMove.Count && State.SpecCanMove[i], false, i < State.SpecCanKick.Count && State.SpecCanKick[i], now);
            }
        }

        void SyncRow(RoomRow row, ulong key, string name, bool me, string tag, string note, bool move, bool give, bool kick, float now)
        {
            // The row stands for someone else now: a button armed for the player before is not armed for this one.
            if (row.Key != key) row.GiveArmedAt = row.KickArmedAt = -10;
            row.Key = key;
            row.Root.EnableInClassList("rm-row-empty", false);
            row.Root.EnableInClassList("rm-row-sit", false);
            row.Root.EnableInClassList("rm-row-me", me);
            row.Root.EnableInClassList(MenuSound.NoHover, true);
            row.Root.EnableInClassList(MenuSound.SoundClass(MenuSound.Kind.None), true);
            row.Icon.style.visibility = Visibility.Visible;
            Say(row.Name, name);
            Say(row.Tag, tag);
            Shown(row.Tag, tag != "");
            if (!give) row.GiveArmedAt = -10;
            if (!kick) row.KickArmedAt = -10;
            bool giveArmed = now - row.GiveArmedAt < ArmSeconds, kickArmed = now - row.KickArmedAt < ArmSeconds;
            // the manager's buttons come up under the pointer, and stay while one of them waits for its second click
            bool acts = key != 0 && (move || give || kick) && (row.Over || giveArmed || kickArmed);
            Shown(row.Actions, acts);
            // another language's longer words: closer together once they would leave the name no room
            float inRow = row.Actions.layout.width;
            if (acts && inRow > row.Root.layout.width * .6f) row.Actions.AddToClassList("rm-acts-tight");
            Shown(row.Move, move);
            Shown(row.Give, give);
            Shown(row.Kick, kick);
            Arm(row.Give, giveArmed, Loc.T("방장 양도"), "rm-armed");
            Arm(row.Kick, kickArmed, Loc.T("강퇴"), "rm-armed");
            Say(row.Note, note);
            Shown(row.Note, note != "" && !acts);
        }

        void SyncEmpty(RoomRow row, bool canSit, float now)
        {
            row.Key = 0;
            row.GiveArmedAt = row.KickArmedAt = -10;
            row.Root.EnableInClassList("rm-row-empty", true);
            row.Root.EnableInClassList("rm-row-sit", canSit);
            row.Root.EnableInClassList("rm-row-me", false);
            row.Root.EnableInClassList(MenuSound.NoHover, !canSit);
            row.Root.EnableInClassList(MenuSound.SoundClass(MenuSound.Kind.None), !canSit);
            row.Icon.style.visibility = Visibility.Hidden;
            Say(row.Name, canSit && row.Over ? Loc.T("눌러서 이동") : Loc.T("빈자리"));
            Shown(row.Tag, false);
            Shown(row.Note, false);
            Shown(row.Actions, false);
        }
    }
}

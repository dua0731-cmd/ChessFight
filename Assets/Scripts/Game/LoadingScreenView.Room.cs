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
    //   - Top: the mode the room was made with (the card picked in 게임 모드 선택), its size, in the middle the room's number and "복사" on a sign of its own, larger
    //     (R1214, dy: "방 번호도 더 잘 보이게").
    //     R1185 (the user 2026-12-28): the look of 12-20 with new places - ivory rows against ebony ones, VS between the lists, one
    //     background for all; the pieces' faces in gold hexagons.
    //   - Left: the two teams side by side, a row a seat. An empty row is a button: a click moves this PC's player there
    //     (SeatRequested: 0 / 1 a side, 2 a spectator's seat) when State.CanSit says it may. On the manager's screen a
    //     row under the pointer shows 옮기기 (MoveRequested; the session picks where to), 방장 양도 and 강퇴 (both ask
    //     twice), and each team's head puts bots in and out (TeamBotRequested). The spectators' seats are a line below: only
    //     the taken ones and a "+", which opens one more place on this PC's screen (R1185, the user: "플러스 버튼 눌러가지고
    //     필요할 때마다 공간 하나씩 추가"). Under them the chat (ChatBox) and what the room's course is (.RoomSettings.cs).
    //   - Right: the room's settings, always in view (.RoomSettings.cs, .RoomBots.cs).
    //   - Bottom: the chat (ChatBox, a panel over this one: RoomChatLeft..), 방 나가기, what the start waits for, 게임 시작.
    //
    // It is laid out on a 1280 x 720 stage scaled to fit (FitStage) by the "rm-" rules of NetworkHud.uss. Once the room
    // starts it fades and the entrance screen under it carries on.
    public sealed partial class LoadingScreenView
    {
        public event Action<int> SeatRequested;
        public event Action<ulong> MoveRequested;
        public event Action CopyRoomRequested;
        public event Action<int, int> TeamBotRequested;

        // As many as the room has (SteamSession.SpectatorSeats; the Game assembly does not see the session).
        const int SpectatorCards = 4;
        const int SpectatorSeat = 2;
        const float RoomFade = .25f, CopiedSeconds = 1.6f;

        /// <summary>Where the chat stands on the room's stage (ChatBox): under the white team, this far up from the foot.</summary>
        public const float RoomChatLeft = 40f, RoomChatBottom = 28f;

        // What stands behind the room, the course reveal, the piece pick and the way back: R1185, one wall of leaning walnut planks
        // (Tools/Generators/make_walnut_backdrops.py; was the lobby's hall, blurred).
        const string HallPicture = "Backdrops/Walnut";

        sealed class RoomRow
        {
            public VisualElement Root, Actions, Gap;
            public HexFace Face;
            public Label Name, Tag, Note;
            public Button Move, Give, Kick;
            public ulong Key;
            public bool Over, Dark;
            public float GiveArmedAt = -10, KickArmedAt = -10;
        }

        VisualElement roomLayer, roomStage, roomLogo;
        Label roomMode, roomSize, roomCode, roomNote;
        Button roomCopy, roomLeave, roomStart, specAdd;
        // The empty spectators' places opened with "+" on this PC, and how many seats were taken when last looked.
        int specOpen, specTaken;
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
            top.Add(roomLogo);
            roomMode = Text("", "rm-mode");
            top.Add(roomMode);
            roomSize = Text("", "rm-size wn");
            top.Add(roomSize);
            var sign = Box("rm-sign wn");
            sign.Add(Text(Loc.T("방 번호"), "rm-code-label"));
            roomCode = Text("", "rm-code");
            sign.Add(roomCode);
            roomCopy = Press(Loc.T("복사"), "rm-copy", () =>
            {
                copiedAt = Time.unscaledTime;
                CopyRoomRequested?.Invoke();
            });
            sign.Add(roomCopy);
            var middle = Box("rm-code-middle");
            middle.Add(sign);
            top.Add(middle);
            roomStage.Add(top);

            var teams = Box("rm-teams");
            for (int team = 0; team < 2; team++) teams.Add(BuildTeam(team));
            teams.Add(Text("VS", "rm-vs"));
            roomStage.Add(teams);

            var spec = Box("rm-spec");
            spec.Add(Text(Loc.T("관전석"), "rm-spec-title"));
            for (int i = 0; i < SpectatorCards; i++)
            {
                var seat = NewRoomRow(SpectatorSeat);
                seat.Root.AddToClassList("rm-spec-seat");
                specRows.Add(seat);
                spec.Add(seat.Root);
            }
            specAdd = Stepper(MenuMarks.Icon.Plus, () => specOpen++, "rm-spec-add", "rm-spec-add-mark");
            spec.Add(specAdd);
            roomStage.Add(spec);

            BuildRoomSettings();

            roomLeave = Press(Loc.T("방 나가기"), "rm-leave", () => { if (State.CanCancel) CancelRequested?.Invoke(); });
            roomStage.Add(roomLeave);
            roomNote = Text("", "rm-note");
            roomStage.Add(roomNote);
            roomStart = Press(Loc.T("게임 시작"), "fb-gold rm-start", () => { if (State.CanStart) StartRequested?.Invoke(); });
            roomStage.Add(roomStart);

            screen.Add(roomLayer);
            MenuSound.Wire(roomLayer);
        }

        VisualElement BuildTeam(int team)
        {
            var column = Box("rm-team");
            if (team == 1) column.AddToClassList("rm-team-black");
            var head = Box("rm-team-head wn");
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
            root.AddToClassList(seat == SpectatorSeat ? "rm-row-watch" : seat == 0 ? "rm-row-white" : "rm-row-black");
            WalnutPlate.On(root);
            root.clicked += () => { if (row.Key == 0 && State.CanSit[seat]) SeatRequested?.Invoke(seat); };
            row.Root = root;
            row.Dark = seat != 0;
            row.Face = new HexFace();
            row.Face.AddToClassList("rm-row-face");
            root.Add(row.Face);
            row.Name = Text("", "rm-row-name");
            root.Add(row.Name);
            row.Tag = Text("", "rm-row-tag wn");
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
            Class(box, name);
            return box;
        }

        static Label Text(string text, string name)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            Class(label, name);
            return label;
        }

        // Its classes, and a plate for one with "wn" (R1185).
        static void Class(VisualElement element, string names)
        {
            foreach (var name in names.Split(' ')) element.AddToClassList(name);
            if (element.ClassListContains(WalnutPlate.ClassName)) WalnutPlate.On(element);
        }

        // One of the menus' buttons (Walnut.uss ".fb") with these classes on it.
        static Button Press(string text, string classes, Action clicked)
        {
            var button = new Button { text = text, focusable = false };
            button.AddToClassList("fb");
            Class(button, classes);
            WalnutPlate.On(button);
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

        // The backdrop over the whole of `parent`, cut to cover it at any shape of window.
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
            roomNote.style.right = State.ShowStart ? 262f : 40f;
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
            // someone who sat down took one of the opened places
            if (seated > specTaken) specOpen -= seated - specTaken;
            specTaken = seated;
            specOpen = Mathf.Clamp(specOpen, 0, specRows.Count - seated);
            Shown(specAdd, seated + specOpen < specRows.Count && (State.CanSit[SpectatorSeat] || State.CanSetRules));
            for (int i = 0; i < specRows.Count; i++)
            {
                Shown(specRows[i].Root, i < seated + specOpen);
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
            Shown(row.Face, true);
            row.Face.Set(MenuArt.Portrait("room", PieceKind.Pawn, row.Dark ? 1 : 0, new FigurePose { Arm = .3f }, new Vector2(0, 6), true), !row.Dark);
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
            Shown(row.Face, false);
            Say(row.Name, canSit && row.Over ? Loc.T("눌러서 이동") : Loc.T("빈자리"));
            Shown(row.Tag, false);
            Shown(row.Note, false);
            Shown(row.Actions, false);
        }
    }
}

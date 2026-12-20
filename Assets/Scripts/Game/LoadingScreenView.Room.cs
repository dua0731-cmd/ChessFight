using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R694 (the user 2026-11-17, "방 생성"): the entrance screen as the waiting room of a room a player made
    // (State.Room, while State.Matching). The two sides' lists meet in the middle with "VS" between them, the
    // spectators' seats stand in a row below ("관전석 UI만 하단으로 옮겨주고 가운데 빈 공간을 양쪽 팀 UI를 좁혀서
    // 메워줘"), and the room's number with "복사" under the title.
    //
    //   - An empty seat on a side or among the spectators is a button: a click moves this PC's player there
    //     (SeatRequested: 0 / 1 a side, 2 a spectator's seat) when State.CanSit says it may.
    //   - On the manager's screen a player's card has "옮기기" beside "양도" and "강퇴" (MoveRequested with the
    //     player's key; the session picks where to: the other side, or a spectator's seat when that side is full), and
    //     each side's head "봇 −" / "봇 +" (TeamBotRequested).
    //   - "매칭 취소" reads "방 나가기"; a line over the buttons (State.RoomNote) says how many sit where and what the
    //     start waits for.
    //
    // Everything here is built in code and shown by the class "load-room" on the screen's root (NetworkHud.uss, R694);
    // once the room starts the class goes and the same screen carries on as the loading screen.
    public sealed partial class LoadingScreenView
    {
        public event Action<int> SeatRequested;
        public event Action<ulong> MoveRequested;
        public event Action CopyRoomRequested;
        public event Action<int, int> TeamBotRequested;
        // R703: the manager picked a flow rule: the room's rules with that choice (PawnRushRules.Encode).
        public event Action<int> RulesRequested;
        VisualElement rulesBox;
        Label rulesNote;
        readonly List<Button[]> ruleButtons = new List<Button[]>();
        // Some choice is not built yet: the manager's head says what the dim ones are.
        bool rulesUnready;
        // R1117 (the user 2026-12-18: "방생성에서 현재 있는 모든 코스 맵이랑 미니게임을 선택 할 수 있게 해줘서 그게 실제로 나오게
        // 해"): the manager picked a section for a slot: the room's course picks with that one (PawnRushCoursePicks).
        public event Action<int> CourseRequested;
        VisualElement courseBox;
        // Per slot (PawnRushSections' order), its buttons: [0] 무작위, [n] the slot's n-th on the course table's list.
        readonly List<Button[]> courseButtons = new List<Button[]>();
        // The window's words for the slots (PawnRushSections.SlotNames, shorter).
        static readonly string[] CourseSlotNames = { "장애물 1 · 초반", "미니게임 1", "장애물 2 · 중반", "미니게임 2", "장애물 3 · 후반", "엔딩" };

        sealed class SpecCard
        {
            public VisualElement Root;
            public Label Name;
            public Button Sit, Move, Kick;
            public GlassPlate Plate;
            public ulong Key;
            public float KickArmedAt = -10;
        }

        VisualElement roomHead, specBox;
        // R696 (the user 2026-11-17: "폰러시는 흑/백팀으로 나뉘는데 방에서는 블루/레드팀으로 보이는게 어색해"): in the
        // room the sides are white and black - the washes at the screen's sides change from blue and red to ivory and
        // black while the room layout is up, and the cards are drawn by the stylesheet (ivory cards with dark words,
        // black cards with ivory words) instead of the smoked glass.
        VisualElement sideWhite, sideBlack;
        StyleBackground washWhite, washBlack, roomWashWhite, roomWashBlack;
        bool roomLook;
        Label roomCode, roomNote, specCount;
        readonly List<SpecCard> specCards = new List<SpecCard>();
        readonly Button[] botMore = new Button[2], botLess = new Button[2];

        void BuildRoom()
        {
            if (screen == null) return;
            sideWhite = screen.Q<VisualElement>("load-side-white");
            sideBlack = screen.Q<VisualElement>("load-side-black");
            if (sideWhite != null) { washWhite = sideWhite.style.backgroundImage; roomWashWhite = new StyleBackground(Wash(MenuArt.Hex(0xF2E6CC), false, .75f)); }
            if (sideBlack != null) { washBlack = sideBlack.style.backgroundImage; roomWashBlack = new StyleBackground(Wash(Color.black, true, 1.9f)); }
            roomHead = Box("load-room-head");
            roomHead.Add(Text(Loc.T("방 번호"), "load-room-label"));
            roomCode = Text("", "load-room-code");
            roomHead.Add(roomCode);
            var copy = Small(Loc.T("복사"), "load-room-copy");
            copy.clicked += () => CopyRoomRequested?.Invoke();
            roomHead.Add(copy);
            screen.Add(roomHead);

            var versus = Text("VS", "load-room-vs");
            versus.AddToClassList("disp");
            RuntimePanels.Display(versus);
            screen.Add(versus);

            specBox = Box("load-spec");
            var head = Box("load-spec-head");
            specCount = Text("", "load-spec-count");
            head.Add(specCount);
            var gap = new VisualElement { pickingMode = PickingMode.Ignore };
            gap.AddToClassList("grow");
            head.Add(gap);
            head.Add(Text(Loc.T("팀이 꽉 찼으면 여기로 잠시 옮겼다가 조율해요"), "load-spec-hint"));
            specBox.Add(head);
            var row = Box("load-spec-row");
            for (int i = 0; i < SpectatorCards; i++)
            {
                var root = NewSpecCard().Root;
                // R809: the last card has no gap after it. UI Toolkit has no :last-child (the USS rule was dropped
                // with a warning in every build), so it is set here.
                if (i == SpectatorCards - 1) root.style.marginRight = 0;
                row.Add(root);
            }
            specBox.Add(row);
            screen.Add(specBox);

            roomNote = Text("", "load-room-note");
            screen.Add(roomNote);
            BuildRules();

            for (int team = 0; team < 2; team++)
            {
                var rosterHead = rosters[team]?.Q<VisualElement>(className: "load-roster-head");
                if (rosterHead == null) continue;
                int side = team;
                botLess[team] = Small(Loc.T("봇 −"), "load-team-bot");
                botLess[team].clicked += () => TeamBotRequested?.Invoke(side, -1);
                botMore[team] = Small(Loc.T("봇 +"), "load-team-bot");
                botMore[team].clicked += () => TeamBotRequested?.Invoke(side, 1);
                // White's head reads team, (room), count; black's count, (room), team: the buttons go next to the team's name.
                int at = team == 0 ? 1 : rosterHead.childCount - 1;
                rosterHead.Insert(at, botMore[team]);
                rosterHead.Insert(at, botLess[team]);
            }
        }

        // R703: the round's flow rules, bottom right (the chat stands bottom left): a row a setting, a button a choice,
        // the room's choice lit. Only the manager's clicks count; a choice not built yet cannot be picked.
        // QA 19 (2026-12-09: "방 설정의 경우 별도 UI로 따로 만들어서 방 설정 버튼을 누를 시 설정 창이 방장 화면 중앙에서 확인할 수
        // 있도록 해야 함"): the rules are a window of their own in the middle of the screen over a dark shade, opened by
        // "방 설정" bottom right (where the panel stood) and closed by "닫기", a click on the shade, or the room
        // ending. Everyone may open it; only the manager's clicks change anything (as before).
        VisualElement rulesShade;
        Button rulesOpen;
        bool rulesShown;

        void ShowRules(bool on)
        {
            rulesShown = on;
            rulesShade?.EnableInClassList("load-rules-shown", on);
        }

        void BuildRules()
        {
            rulesShade = new VisualElement { pickingMode = PickingMode.Position };
            rulesShade.AddToClassList("load-rules-shade");
            rulesShade.RegisterCallback<PointerDownEvent>(e => { if (e.target == rulesShade) ShowRules(false); });
            rulesOpen = Small(Loc.T("방 설정"), "load-rules-open");
            rulesOpen.clicked += () => ShowRules(!rulesShown);
            screen.Add(rulesOpen);

            rulesBox = Box("load-rules");
            rulesBox.pickingMode = PickingMode.Position;
            var head = Box("load-rules-head");
            head.Add(Text(Loc.T("방 설정"), "load-rules-title"));
            var gap = new VisualElement { pickingMode = PickingMode.Ignore };
            gap.AddToClassList("grow");
            head.Add(gap);
            rulesNote = Text("", "load-rules-note");
            head.Add(rulesNote);
            rulesBox.Add(head);
            // R1124 follow-up: the tabs (rules · course / bot personalities) beside the title, and the rules' own page
            // (.RoomBots.cs).
            BuildRuleTabs(head);
            // (12-05 fun test: PanelSettings adds the promotion rows while the fun test is on; off, the three as before.)
            for (int setting = 0; setting < Network.PawnRushRules.PanelSettings; setting++)
            {
                // R1042: a setting with one choice (the ending map: hall E only) is not shown.
                if (Network.PawnRushRules.ChoiceNames(setting).Length < 2) { ruleButtons.Add(new Button[0]); continue; }
                // R750: the settings' and choices' names are Core data, translated here where they are shown.
                rulesPage.Add(Text(Loc.T(Network.PawnRushRules.SettingName(setting)), "load-rules-label"));
                var row = Box("load-rules-row");
                var names = Network.PawnRushRules.ChoiceNames(setting);
                var buttons = new Button[names.Length];
                for (int choice = 0; choice < names.Length; choice++)
                {
                    int s = setting, c = choice;
                    rulesUnready |= !Network.PawnRushRules.Ready(setting, choice);
                    var button = Small(Loc.T(names[choice]), "load-rule-btn");
                    button.style.display = DisplayStyle.Flex;
                    button.clicked += () =>
                    {
                        if (State.CanSetRules && Network.PawnRushRules.Ready(s, c))
                            RulesRequested?.Invoke(Network.PawnRushRules.Decode(State.Rules).With(s, c).Encode());
                    };
                    buttons[choice] = button;
                    // R809: no gap after the last button (UI Toolkit has no :last-child).
                    if (choice == names.Length - 1) button.style.marginRight = 0;
                    row.Add(button);
                }
                ruleButtons.Add(buttons);
                rulesPage.Add(row);
            }
            BuildCourse();
            BuildBots();
            var close = Small(Loc.T("닫기"), "load-rules-close");
            close.style.display = DisplayStyle.Flex;
            close.clicked += () => ShowRules(false);
            rulesBox.Add(close);
            rulesShade.Add(rulesBox);
            screen.Add(rulesShade);
        }

        // R1117: under the flow rules, the course - a row a slot with "무작위" (drawn from the seed, as before) and every
        // section on the slot's list in the course table (Resources/Loading/PawnRushCourse.txt): the slot's own, then its
        // drafts, the new maps still gray boxes, marked "*". A slot with one section (the ending: hall E only) is not
        // shown. The round and the entrance screen pin the picks alike (PawnRushRound, PawnRushCourseTable.Picks).
        void BuildCourse()
        {
            var table = PawnRushCourseNames.Table;
            courseBox = Box("load-course");
            var head = Box("load-course-head");
            head.Add(Text(Loc.T("코스"), "load-rules-label"));
            var gap = new VisualElement { pickingMode = PickingMode.Ignore };
            gap.AddToClassList("grow");
            head.Add(gap);
            bool drafts = false;
            courseBox.Add(head);
            for (int slot = 0; slot < PawnRushSections.SlotCount; slot++)
            {
                var names = table.Names(slot);
                int count = Math.Min(names.Count, PawnRushCoursePicks.MaxChoice);
                if (count < 2) { courseButtons.Add(new Button[0]); continue; }
                var label = Text(Loc.T(slot < CourseSlotNames.Length ? CourseSlotNames[slot] : PawnRushSections.SlotNames[slot]), "load-rules-label");
                label.AddToClassList("load-course-label");
                courseBox.Add(label);
                var row = Box("load-course-row");
                var buttons = new Button[count + 1];
                for (int choice = 0; choice <= count; choice++)
                {
                    int s = slot, c = choice;
                    bool draft = choice > 0 && choice - 1 >= table.Drawn(slot);
                    drafts |= draft;
                    string words = choice == 0 ? Loc.T("무작위") : Loc.T(names[choice - 1]) + (draft ? " *" : "");
                    var button = Small(words, "load-rule-btn");
                    button.AddToClassList("load-course-btn");
                    if (draft) button.AddToClassList("load-course-draft");
                    button.style.display = DisplayStyle.Flex;
                    button.clicked += () =>
                    {
                        if (State.CanSetRules) CourseRequested?.Invoke(PawnRushCoursePicks.With(State.Course, s, c));
                    };
                    buttons[choice] = button;
                    row.Add(button);
                }
                courseButtons.Add(buttons);
                courseBox.Add(row);
            }
            if (drafts) head.Add(Text(Loc.T("* 표시는 아직 만드는 중인 맵이에요"), "load-rules-note"));
            rulesPage.Add(courseBox);
        }

        void SyncCourse()
        {
            if (courseBox == null) return;
            Shown(courseBox, State.PawnRushRoom);
            rulesBox.EnableInClassList("load-rules-wide", RulesWide);
            if (!State.PawnRushRoom) return;
            for (int slot = 0; slot < courseButtons.Count; slot++)
            {
                int picked = PawnRushCoursePicks.Get(State.Course, slot);
                // a pick past the slot's list (an older table) plays the draw: 무작위 lit
                if (picked >= courseButtons[slot].Length) picked = PawnRushCoursePicks.Random;
                for (int choice = 0; choice < courseButtons[slot].Length; choice++)
                {
                    var button = courseButtons[slot][choice];
                    button.EnableInClassList("load-rule-on", picked == choice);
                    button.SetEnabled(State.CanSetRules || picked == choice);
                }
            }
        }

        void SyncRules()
        {
            if (rulesBox == null) return;
            SyncCourse();
            SyncBots();
            var rules = Network.PawnRushRules.Decode(State.Rules);
            string note = !State.CanSetRules ? Loc.T("방장이 정해요") : rulesUnready ? Loc.T("눌러서 바꾸기 · 흐린 칸은 준비 중") : Loc.T("눌러서 바꾸기");
            if (rulesNote.text != note) rulesNote.text = note;
            for (int setting = 0; setting < ruleButtons.Count; setting++)
                for (int choice = 0; choice < ruleButtons[setting].Length; choice++)
                {
                    var button = ruleButtons[setting][choice];
                    button.EnableInClassList("load-rule-on", rules.Of(setting) == choice);
                    button.SetEnabled(Network.PawnRushRules.Ready(setting, choice) && (State.CanSetRules || rules.Of(setting) == choice));
                }
        }

        // As many as the room has (SteamSession.SpectatorSeats; the Game assembly does not see the session).
        const int SpectatorCards = 4;

        SpecCard NewSpecCard()
        {
            var card = new SpecCard { Root = Box("load-spec-card") };
            card.Plate = GlassPlate.On(card.Root, 10f);
            card.Plate.Set(false, true);
            card.Name = Text(Loc.T("빈 관전석"), "load-spec-name");
            card.Root.Add(card.Name);
            var gap = new VisualElement { pickingMode = PickingMode.Ignore };
            gap.AddToClassList("grow");
            card.Root.Add(gap);
            card.Move = Small(Loc.T("옮기기"), "load-card-btn");
            card.Move.clicked += () => { if (card.Key != 0) MoveRequested?.Invoke(card.Key); };
            card.Root.Add(card.Move);
            card.Kick = Small(Loc.T("강퇴"), "load-card-btn");
            card.Kick.AddToClassList("a-danger");
            card.Kick.clicked += () =>
            {
                if (card.Key == 0) return;
                if (Time.unscaledTime - card.KickArmedAt < ArmSeconds) { card.KickArmedAt = -10; KickRequested?.Invoke(card.Key); }
                else card.KickArmedAt = Time.unscaledTime;
            };
            card.Root.Add(card.Kick);
            card.Sit = SeatButton(SpectatorSeat);
            card.Root.Add(card.Sit);
            specCards.Add(card);
            return card;
        }

        const int SpectatorSeat = 2;

        // The whole of an empty seat as a button.
        Button SeatButton(int seat)
        {
            var button = new Button { text = "", focusable = false };
            button.AddToClassList("load-seat-btn");
            button.style.display = DisplayStyle.None;
            button.clicked += () => SeatRequested?.Invoke(seat);
            return button;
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

        static Button Small(string text, string name)
        {
            var button = new Button { text = text, focusable = false };
            button.AddToClassList("a-btn");
            button.AddToClassList("a-sm");
            button.AddToClassList(name);
            button.style.display = DisplayStyle.None;
            return button;
        }

        static void Shown(VisualElement element, bool on)
        {
            if (element != null) element.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        void SyncRoom(float now)
        {
            if (screen == null || roomHead == null) return;
            bool room = State.Room && State.Matching && !Hiding;
            screen.EnableInClassList("load-room", room);
            if (room != roomLook)
            {
                roomLook = room;
                if (sideWhite != null) sideWhite.style.backgroundImage = room ? roomWashWhite : washWhite;
                if (sideBlack != null) sideBlack.style.backgroundImage = room ? roomWashBlack : washBlack;
            }
            if (cancel != null)
            {
                string leave = State.Room && State.Matching ? Loc.T("방 나가기") : Loc.T("매칭 취소");
                if (cancel.text != leave) cancel.text = leave;
            }
            Shown(roomHead.Q<Button>(className: "load-room-copy"), room);
            for (int team = 0; team < 2; team++)
            {
                Shown(botMore[team], room && State.ShowTeamBots);
                Shown(botLess[team], room && State.ShowTeamBots);
                botMore[team]?.SetEnabled(State.CanAddTeamBot[team]);
                botLess[team]?.SetEnabled(State.CanRemoveTeamBot[team]);
            }
            Shown(rulesOpen, room);
            if (!room) { if (rulesShown) ShowRules(false); return; }

            SyncRules();
            if (roomCode.text != State.RoomCode) roomCode.text = State.RoomCode;
            if (roomNote.text != State.RoomNote) roomNote.text = State.RoomNote;
            int seated = Mathf.Min(State.SpecNames.Count, specCards.Count);
            string count = Loc.F("관전석 {0} / {1}", seated, specCards.Count);
            if (specCount.text != count) specCount.text = count;
            for (int i = 0; i < specCards.Count; i++)
            {
                var card = specCards[i];
                bool present = i < seated;
                ulong key = present && i < State.SpecKeys.Count ? State.SpecKeys[i] : 0;
                if (card.Key != key) card.KickArmedAt = -10;
                card.Key = key;
                string name = present ? State.SpecNames[i] : State.CanSit[SpectatorSeat] ? Loc.T("빈 관전석 · 눌러서 이동") : Loc.T("빈 관전석");
                if (card.Name.text != name) card.Name.text = name;
                bool me = present && i == State.SpecMe;
                card.Root.EnableInClassList("load-spec-on", present);
                card.Root.EnableInClassList("load-me", me);
                card.Plate.Set(me, !present);
                Shown(card.Sit, !present && State.CanSit[SpectatorSeat]);
                Shown(card.Move, present && i < State.SpecCanMove.Count && State.SpecCanMove[i]);
                bool kick = present && i < State.SpecCanKick.Count && State.SpecCanKick[i];
                Shown(card.Kick, kick);
                if (!kick) card.KickArmedAt = -10;
                Arm(card.Kick, kick && now - card.KickArmedAt < ArmSeconds, Loc.T("강퇴"), "load-card-kick-armed");
            }
        }

        // A side's seat in the room: an empty one is a button when this PC's player may sit there.
        void RoomSeat(Card card, bool empty)
        {
            bool room = State.Room && State.Matching && !Hiding;
            // R696: in the room the stylesheet draws the card (white side ivory, black side black).
            card.Plate.Show(!room);
            bool can = room && empty && State.CanSit[card.Team];
            Shown(card.Sit, can);
            if (room && empty) card.Status.text = can ? Loc.T("눌러서 이동") : "";
        }
    }
}
